using FishMMO.Core;

namespace FishMMO.Buffs
{
	/// <summary>
	/// Proves every batched player's buff timers in the player-state stage (<see cref="PlayerStepRules.Stage"/>), split across
	/// the job workers: for each player whose step this tick changed its buffs, from which next tick nothing is due, as plain
	/// data the controller reads on the main thread.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The effects stay where they were: a buff that is due fires, expires and is removed by its controller, on the main
	/// thread, at its place in the character's step (order 85, before the stage). After such a step the controller writes its
	/// buffs' timers as rows (<see cref="BuffTimerSet"/>) instead of looking at them again; this system makes the proof
	/// (<see cref="BuffDue"/>) from those rows for the tick after the step, and the controller, at the end of the server tick,
	/// sleeps through every tick the proof covers (it is not called at all until a buff comes due or something wakes it).
	/// </para>
	/// <para>
	/// Only entities whose <see cref="PlayerStep"/> marks this tick's batched step, whose rows are written, and whose proof is
	/// not already the rows' are touched, each by one worker, and only its own <see cref="BuffDue"/>; nothing allocates. The
	/// proof carries the rows' change count, so the controller uses it only while its buffs are still the ones the rows
	/// describe.
	/// </para>
	/// </remarks>
	public sealed class BuffDueSystem : GameSystem
	{
		/// <summary>Entities per worker range.</summary>
		private const int BatchSize = 64;

		private readonly RangeJob prove;
		private ComponentStore<BuffTimerSet> sets;
		private ComponentStore<BuffDue> dues;
		private ComponentStore<PlayerStep> steps;
		private uint serverTick;

		/// <summary>Creates the system; the range job is made once.</summary>
		public BuffDueSystem()
		{
			prove = Prove;
		}

		/// <inheritdoc />
		public override SystemPhase Phase => SystemPhase.Effects;

		/// <inheritdoc />
		public override int Stage => PlayerStepRules.Stage;

		/// <summary>Proofs made by the stage, all ticks.</summary>
		public long Proved;

		/// <inheritdoc />
		public override void Update(World world, in TickContext tick)
		{
			sets = world.Store<BuffTimerSet>();
			dues = world.Store<BuffDue>();
			steps = world.Store<PlayerStep>();
			if (sets.Count == 0 || dues.Count == 0 || steps.Count == 0)
			{
				sets = null;
				dues = null;
				steps = null;
				return;
			}
			serverTick = tick.Tick;
			world.Jobs.For(sets.Count, BatchSize, prove);
			sets = null;
			dues = null;
			steps = null;
		}

		private void Prove(int start, int end)
		{
			ComponentStore<BuffTimerSet> setStore = sets;
			ComponentStore<BuffDue> dueStore = dues;
			ComponentStore<PlayerStep> stepStore = steps;
			int proved = 0;
			for (int i = start; i < end; i++)
			{
				ref BuffTimerSet set = ref setStore.At(i);
				if (set.Valid == 0)
				{
					continue;
				}
				Entity entity = setStore.EntityAt(i);
				if (!stepStore.TryGetIndex(entity, out int stepIndex) ||
					!PlayerStepRules.IsBatched(in stepStore.At(stepIndex), serverTick) ||
					!dueStore.TryGetIndex(entity, out int dueIndex))
				{
					continue;
				}
				ref BuffDue due = ref dueStore.At(dueIndex);
				if (BuffDueRules.IsCurrent(in due, set.Version, set.Count))
				{
					continue;
				}
				BuffTimerSetRules.Prove(ref due, in set, unchecked(stepStore.At(stepIndex).Tick + 1u));
				proved++;
			}
			if (proved != 0)
			{
				System.Threading.Interlocked.Add(ref Proved, proved);
			}
		}
	}
}
