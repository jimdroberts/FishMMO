namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>The phases of one think, in the order they run.</summary>
	public enum AIThinkPhase : byte
	{
		/// <summary>Push apart from overlapping NPCs (Active, Nearby).</summary>
		Separation = 0,

		/// <summary>Look for enemies around (Active).</summary>
		Sweep = 1,

		/// <summary>Leash home when too far from it (Active, Nearby, Far).</summary>
		Leash = 2,

		/// <summary>A town guard's pursuit of whom its ward wants (Active, Nearby).</summary>
		WardPursuit = 3,

		/// <summary>Go into or out of shelter from the weather (Active, Nearby).</summary>
		Shelter = 4,

		/// <summary>The archetype's behaviour tree, on its own clock (Active).</summary>
		BehaviourTree = 5,

		/// <summary>A boss's phases and timed mechanics (Active).</summary>
		Boss = 6,

		/// <summary>The current state's update, by kind, unless the behaviour tree handled the think (Active, Nearby, Far).</summary>
		StateUpdate = 7,

		/// <summary>Threat decay and the end of the retreat streak (Active, Nearby).</summary>
		Aggression = 8,
	}

	/// <summary>How a think begins (<see cref="AIController.BeginThink"/>).</summary>
	public enum AIThinkStart : byte
	{
		/// <summary>The phases run.</summary>
		Continue,

		/// <summary>Dormant: nothing runs, and the think does not count as a run.</summary>
		Dormant,

		/// <summary>The think ended in its prelude (a Far brain dropping out of a fight): a completed run, no phases.</summary>
		Ended,
	}

	/// <summary>
	/// The think pipeline as data: which phases run, in which order, at which tier. One table for both ways a brain
	/// thinks: the host's phase systems over rows (each phase a loop over the due rows of the tiers it runs at) and a
	/// brain without a row, which runs the same phases in the same order by itself.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The tiers are the ones the brain's three tier pipelines always had. Active runs every phase. Nearby leaves out the
	/// enemy sweep (combat comes from threat events), the behaviour tree and the boss. Far runs only the leash and the
	/// state update, after a prelude that drops a fighting brain to idle (the think ends there) and stops its separation
	/// push. Dormant runs nothing.
	/// </para>
	/// <para>
	/// The prelude (<see cref="AIController.BeginThink"/>) runs first for every due row: the AI tick count, the retreat
	/// budget, the charm, the Far disengage and the repath throttle.
	/// </para>
	/// </remarks>
	public static class AIThinkPipeline
	{
		/// <summary>Every phase, in run order.</summary>
		public static readonly AIThinkPhase[] Order =
		{
			AIThinkPhase.Separation,
			AIThinkPhase.Sweep,
			AIThinkPhase.Leash,
			AIThinkPhase.WardPursuit,
			AIThinkPhase.Shelter,
			AIThinkPhase.BehaviourTree,
			AIThinkPhase.Boss,
			AIThinkPhase.StateUpdate,
			AIThinkPhase.Aggression,
		};

		/// <summary>
		/// The order the state-update phase visits the state kinds in: the ported kinds, then the adapter's. A row whose
		/// state changed earlier in the phase (another brain's pack alert) is updated by its new kind wherever its table
		/// comes, so each due row updates exactly once.
		/// </summary>
		public static readonly AIStateKind[] StateOrder =
		{
			AIStateKind.Idle,
			AIStateKind.Wander,
			AIStateKind.Patrol,
			AIStateKind.ReturnHome,
			AIStateKind.Retreat,
			AIStateKind.Orbit,
			AIStateKind.GetBehind,
			AIStateKind.SeekShelter,
			AIStateKind.Attacking,
			AIStateKind.PetIdle,
			AIStateKind.Custom,
		};

		/// <summary>Whether <paramref name="phase"/> runs for a brain thinking at <paramref name="tier"/>.</summary>
		/// <param name="phase">A phase.</param>
		/// <param name="tier">The brain's tier.</param>
		/// <returns>True when the phase is part of that tier's pipeline.</returns>
		public static bool Runs(AIThinkPhase phase, BrainTier tier)
		{
			switch (tier)
			{
				case BrainTier.Active:
					return true;
				case BrainTier.Nearby:
					return phase != AIThinkPhase.Sweep && phase != AIThinkPhase.BehaviourTree && phase != AIThinkPhase.Boss;
				case BrainTier.Far:
					return phase == AIThinkPhase.Leash || phase == AIThinkPhase.StateUpdate;
				default:
					return false;
			}
		}
	}
}
