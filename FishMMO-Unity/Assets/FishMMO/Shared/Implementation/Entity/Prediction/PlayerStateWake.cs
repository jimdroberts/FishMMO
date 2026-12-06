using System;
using System.Runtime.CompilerServices;

namespace FishMMO.Shared
{
	/// <summary>What in a tick's input wakes a sleeping controller (<see cref="PlayerStateWake.SleepUntil"/>).</summary>
	[Flags]
	public enum PlayerStateInputWake : byte
	{
		/// <summary>No input wakes it: only its own due tick or a <see cref="PlayerStateWake.Wake"/>.</summary>
		None = 0,

		/// <summary>An ability request: an activation flag besides <c>IsActualData</c>, or a queued ability.</summary>
		Activation = 1 << 0,

		/// <summary>An equipment request.</summary>
		Equipment = 1 << 1,

		/// <summary>A hit claim.</summary>
		HitClaim = 1 << 2,

		/// <summary>Any request in the input (an ability, equipment or a hit claim).</summary>
		AnyRequest = 0xFF,
	}

	/// <summary>
	/// The sleeps of one character's controllers on the server's batched player step: which sleep, until when, and what in an
	/// input wakes each. Written by the controllers through their <see cref="PlayerStateWake"/>, read by the prediction
	/// controller, which finds the controllers to call from two masks instead of looking at each.
	/// </summary>
	/// <remarks>Main thread only. Bit <c>i</c> of a mask is controller <c>i</c>.</remarks>
	public sealed class PlayerStateSleepSet
	{
		/// <summary>The most controllers a character can have: one bit each.</summary>
		public const int MaxControllers = 32;

		/// <summary>The tick each controller sleeps until (exclusive); <see cref="PlayerStateWake.Awake"/> when awake.</summary>
		private readonly uint[] until;
		/// <summary>The inputs that wake each controller.</summary>
		private readonly byte[] inputs;
		/// <summary>The controllers asleep.</summary>
		private uint asleep;
		/// <summary>Every input that wakes a sleeper, and maybe more (a woken controller's inputs stay until the next full look).</summary>
		private byte anyInputs;
		/// <summary>No sleeper with a due tick is due before this; only read while <see cref="hasDue"/>. May be earlier than the real one.</summary>
		private uint earliestDue;
		private bool hasDue;

		/// <summary>Every controller awake; <paramref name="count"/> of them.</summary>
		public PlayerStateSleepSet(int count) : this(new uint[count], new byte[count])
		{
		}

		/// <summary>Over the caller's arrays, as they stand.</summary>
		internal PlayerStateSleepSet(uint[] until, byte[] inputs)
		{
			if (until.Length > MaxControllers)
			{
				throw new ArgumentException($"A character has at most {MaxControllers} predicted controllers.", nameof(until));
			}
			this.until = until;
			this.inputs = inputs;
			Refresh();
		}

		/// <summary>The controllers asleep, as bits.</summary>
		public uint Asleep
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get => asleep;
		}

		/// <summary>True while controller <paramref name="index"/> sleeps.</summary>
		public bool IsAsleep(int index) => until[index] != PlayerStateWake.Awake;

		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		internal void Wake(int index)
		{
			until[index] = PlayerStateWake.Awake;
			asleep &= ~(1u << index);
		}

		internal void Sleep(int index, uint tick, byte wakeOn)
		{
			until[index] = tick;
			inputs[index] = wakeOn;
			asleep |= 1u << index;
			Include(tick, wakeOn);
		}

		/// <summary>Wakes every controller.</summary>
		public void WakeAll()
		{
			Array.Clear(until, 0, until.Length);
			Array.Clear(inputs, 0, inputs.Length);
			Refresh();
		}

		/// <summary>
		/// The sleepers that must be called for the replicate tick <paramref name="tick"/>, whose input wakes
		/// <paramref name="inputWakes"/>: due, or woken by it. The same answer as <see cref="PlayerStateWake.Sleeps"/> asked of
		/// each; a tick on which none is, the usual one, is two comparisons.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public uint Due(uint tick, byte inputWakes)
		{
			if ((anyInputs & inputWakes) == 0 && (!hasDue || (int)(earliestDue - tick) > 0))
			{
				return 0u;
			}
			return FindDue(tick, inputWakes);
		}

		private uint FindDue(uint tick, byte inputWakes)
		{
			uint due = 0u;
			for (int i = 0; i < until.Length; i++)
			{
				if (until[i] != PlayerStateWake.Awake && !PlayerStateWake.Sleeps(until[i], inputs[i], tick, inputWakes))
				{
					due |= 1u << i;
				}
			}
			// What woken controllers left behind is dropped here, so a stale early due tick costs one look.
			Refresh();
			return due;
		}

		/// <summary>The masks and the earliest due tick, from the arrays.</summary>
		private void Refresh()
		{
			asleep = 0u;
			anyInputs = 0;
			hasDue = false;
			for (int i = 0; i < until.Length; i++)
			{
				if (until[i] != PlayerStateWake.Awake)
				{
					asleep |= 1u << i;
					Include(until[i], inputs[i]);
				}
			}
		}

		private void Include(uint tick, byte wakeOn)
		{
			anyInputs |= wakeOn;
			if (tick != PlayerStateWake.NoDueTick && (!hasDue || (int)(tick - earliestDue) < 0))
			{
				earliestDue = tick;
				hasDue = true;
			}
		}
	}

	/// <summary>
	/// A predicted controller's sleep on the server's batched player step: the prediction controller does not call a sleeping
	/// controller at all (not its <see cref="IPredictableController.OnReplicate"/>, not its
	/// <see cref="IPlayerStateStaged.HandOffToStage"/>) until its due tick comes, an input it asked for arrives, or something
	/// <see cref="Wake"/>s it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> Handing a quiet tick to the stage still called every controller of every player every tick, and that call
	/// (an interface dispatch, a cache miss, a few property reads) was the cost: the bodies were already quick returns. A
	/// sleeping controller costs a bit in a mask (<see cref="PlayerStateSleepSet"/>).
	/// </para>
	/// <para>
	/// <b>Only on a batched step</b> (a dedicated server's live step, <c>PlayerStep</c> marked batched): a client, a replay, a
	/// host's own player, an NPC and every step that was not batched call every controller as before, so prediction is
	/// untouched. A controller that is called after a sleep must treat the ticks it slept through as the ticks its own quiet
	/// path would have run: whatever per-tick bookkeeping it keeps, it brings up to date from the tick it is called with (the
	/// player's <c>PlayerStep</c> holds the last batched tick).
	/// </para>
	/// <para>
	/// <b>The contract.</b> A controller sleeps only on proof that its replicate would change nothing and read nothing until
	/// the tick it names (its own timers decide that tick). Every path that changes what it would do, other than its own
	/// replicate, calls <see cref="Wake"/>: a buff applied by another player's hit, a cooldown started by an ability, an
	/// equipment change, a reconcile, a reset. Main thread only.
	/// </para>
	/// </remarks>
	public sealed class PlayerStateWake
	{
		/// <summary>The character's sleeps, shared by its controllers.</summary>
		private readonly PlayerStateSleepSet sleeps;
		private readonly int index;

		/// <summary>The value of a controller that is awake.</summary>
		public const uint Awake = 0;

		internal PlayerStateWake(PlayerStateSleepSet sleeps, int index)
		{
			this.sleeps = sleeps;
			this.index = index;
		}

		internal PlayerStateWake(uint[] until, byte[] inputs, int index) : this(new PlayerStateSleepSet(until, inputs), index)
		{
		}

		/// <summary>True while the controller sleeps.</summary>
		public bool IsAsleep => sleeps.IsAsleep(index);

		/// <summary>Calls the controller on the next batched step (and on every one after, until it sleeps again).</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Wake()
		{
			sleeps.Wake(index);
		}

		/// <summary>
		/// Not called on a batched step before <paramref name="tick"/> (a replicate tick, the numbering the controller is
		/// called with), unless an input in <paramref name="wakeOn"/> arrives or <see cref="Wake"/> is called first.
		/// <see cref="NoDueTick"/> sleeps until woken.
		/// </summary>
		public void SleepUntil(uint tick, PlayerStateInputWake wakeOn = PlayerStateInputWake.None)
		{
			sleeps.Sleep(index, tick == Awake ? 1u : tick, (byte)wakeOn);
		}

		/// <summary>A due tick that never comes on its own: sleep until woken or an asked-for input arrives.</summary>
		public const uint NoDueTick = uint.MaxValue;

		/// <summary>
		/// True when a controller sleeping until <paramref name="sleepUntil"/>, woken by <paramref name="wakeOn"/>, is not
		/// called for the replicate tick <paramref name="tick"/> whose input wakes <paramref name="inputWakes"/>. Ticks compare
		/// with wrap-around; <see cref="NoDueTick"/> never comes due.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static bool Sleeps(uint sleepUntil, byte wakeOn, uint tick, byte inputWakes)
		{
			if (sleepUntil == Awake || (wakeOn & inputWakes) != 0)
			{
				return false;
			}
			return sleepUntil == NoDueTick || (int)(sleepUntil - tick) > 0;
		}

		/// <summary>What <paramref name="input"/> wakes (<see cref="PlayerStateInputWake"/>).</summary>
		public static byte InputWakes(ref CharacterReplicateData input)
		{
			int wakes = 0;
			// Bit 0 of the activation flags is IsActualData, set on every input that carries data.
			if ((input.ActivationFlags & ~1) != 0 || input.QueuedAbilityID != 0)
			{
				wakes |= (int)PlayerStateInputWake.Activation;
			}
			if (input.EquipmentRequest != 0)
			{
				wakes |= (int)PlayerStateInputWake.Equipment;
			}
			if (input.HitClaimVictim != 0)
			{
				wakes |= (int)PlayerStateInputWake.HitClaim;
			}
			return (byte)wakes;
		}
	}
}
