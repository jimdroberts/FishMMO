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
	/// A predicted controller's sleep on the server's batched player step: the prediction controller does not call a sleeping
	/// controller at all (not its <see cref="IPredictableController.OnReplicate"/>, not its
	/// <see cref="IPlayerStateStaged.HandOffToStage"/>) until its due tick comes, an input it asked for arrives, or something
	/// <see cref="Wake"/>s it.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why.</b> Handing a quiet tick to the stage still called every controller of every player every tick, and that call
	/// (an interface dispatch, a cache miss, a few property reads) was the cost: the bodies were already quick returns. A
	/// sleeping controller costs one array read.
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
		/// <summary>The tick each controller sleeps until (exclusive); <see cref="Awake"/> when awake. Shared per character.</summary>
		private readonly uint[] until;
		/// <summary>The inputs that wake each controller.</summary>
		private readonly byte[] inputs;
		private readonly int index;

		/// <summary>The value of a controller that is awake.</summary>
		public const uint Awake = 0;

		internal PlayerStateWake(uint[] until, byte[] inputs, int index)
		{
			this.until = until;
			this.inputs = inputs;
			this.index = index;
		}

		/// <summary>True while the controller sleeps.</summary>
		public bool IsAsleep => until[index] != Awake;

		/// <summary>Calls the controller on the next batched step (and on every one after, until it sleeps again).</summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Wake()
		{
			until[index] = Awake;
		}

		/// <summary>
		/// Not called on a batched step before <paramref name="tick"/> (a replicate tick, the numbering the controller is
		/// called with), unless an input in <paramref name="wakeOn"/> arrives or <see cref="Wake"/> is called first.
		/// <see cref="NoDueTick"/> sleeps until woken.
		/// </summary>
		public void SleepUntil(uint tick, PlayerStateInputWake wakeOn = PlayerStateInputWake.None)
		{
			until[index] = tick == Awake ? 1u : tick;
			inputs[index] = (byte)wakeOn;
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
