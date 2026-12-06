using FishMMO.Core;

namespace FishMMO.Abilities
{
	/// <summary>
	/// Expires every batched player's cooldowns in the player-state stage (<see cref="PlayerStepRules.Stage"/>), split across
	/// the job workers: the live server step of the per-character expiry the cooldown controller runs everywhere else.
	/// </summary>
	/// <remarks>
	/// Only entities whose <see cref="PlayerStep"/> marks this tick's batched step are touched, each by one worker, and only
	/// its own <see cref="CooldownSet"/>; removal never grows the set, so nothing allocates. The controller hands the step
	/// over on the main thread first (it skips its own expiry for that tick), and reads the result on its next use: the
	/// snapshot it caches checks the set's version.
	/// </remarks>
	public sealed class CooldownExpirySystem : GameSystem
	{
		/// <summary>Entities per worker range.</summary>
		private const int BatchSize = 64;

		private readonly RangeJob expire;
		private ComponentStore<CooldownSet> sets;
		private ComponentStore<PlayerStep> steps;
		private ComponentStore<NpcStep> npcSteps;
		private TickContext context;

		/// <summary>Creates the system; the range job is made once.</summary>
		public CooldownExpirySystem()
		{
			expire = Expire;
		}

		/// <inheritdoc />
		public override SystemPhase Phase => SystemPhase.Abilities;

		/// <inheritdoc />
		public override int Stage => PlayerStepRules.Stage;

		/// <inheritdoc />
		/// <remarks>And the NPC-state stage: an NPC's staged server step (<see cref="NpcStepRules"/>).</remarks>
		public override int SecondStage => NpcStepRules.Stage;

		/// <summary>Cooldowns removed by the stage, all ticks.</summary>
		public long Removed;

		/// <inheritdoc />
		public override void Update(World world, in TickContext tick)
		{
			sets = world.Store<CooldownSet>();
			steps = world.Store<PlayerStep>();
			npcSteps = world.Store<NpcStep>();
			int marked = tick.Stage == NpcStepRules.Stage ? npcSteps.Count : steps.Count;
			if (sets.Count == 0 || marked == 0)
			{
				return;
			}
			context = tick;
			world.Jobs.For(sets.Count, BatchSize, expire);
			sets = null;
			steps = null;
			npcSteps = null;
		}

		private void Expire(int start, int end)
		{
			ComponentStore<CooldownSet> setStore = sets;
			ComponentStore<PlayerStep> stepStore = steps;
			ComponentStore<NpcStep> npcStore = npcSteps;
			int removed = 0;
			for (int i = start; i < end; i++)
			{
				if (!StateStepRules.TryGetStep(in context, stepStore, npcStore, setStore.EntityAt(i), out PlayerStep step))
				{
					continue;
				}
				removed += CooldownSetRules.RemoveExpired(ref setStore.At(i), step.Tick);
			}
			if (removed != 0)
			{
				System.Threading.Interlocked.Add(ref Removed, removed);
			}
		}
	}
}
