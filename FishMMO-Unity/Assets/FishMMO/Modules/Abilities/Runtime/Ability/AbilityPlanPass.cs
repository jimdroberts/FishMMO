using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// Works out the counting of every caster's ability step ahead of the steps, one scene copy at a time
	/// (<see cref="AbilityController.PlanSteps"/>). Each step checks its plan before taking it, so this changes what the main
	/// thread has left to do and nothing else.
	/// </summary>
	/// <remarks>Does something only while <see cref="AbilityController.StepSplit"/> is not off and the motors are batched.</remarks>
	public sealed class AbilityPlanPass : IPlayerCopyPass
	{
		private static readonly AbilityPlanPass pass = new AbilityPlanPass();

		private AbilityPlanPass()
		{
		}

		/// <summary>Whether the pass runs; off unless the server says otherwise. Main thread, outside a tick.</summary>
		public static bool Enabled
		{
			get => PlayerCopyPasses.IsRegistered(pass);
			set
			{
				if (value)
				{
					PlayerCopyPasses.Register(pass);
				}
				else
				{
					PlayerCopyPasses.Unregister(pass);
				}
			}
		}

		/// <inheritdoc/>
		public int Order => 0;

		/// <inheritdoc/>
		public bool Begin(List<PlayerCopy> copies) => AbilityController.StepSplit != AbilityStepSplit.Off;

		/// <inheritdoc/>
		public void StepCopy(PlayerCopy players)
		{
			List<AbilityStepRequest> steps = CopyScratch<List<AbilityStepRequest>>.Value;
			steps.Clear();
			for (int i = 0; i < players.Count; ++i)
			{
				CharacterPredictionController player = players[i];
				// Only casters: everyone else's step is a few comparisons, or asleep.
				if (player is not null && player.IsTickHeld && AbilityController.TryGetStepped(player, out AbilityController abilities) &&
					abilities.IsActivating)
				{
					steps.Add(new AbilityStepRequest(abilities, in player.HeldInput));
				}
			}
			AbilityController.PlanSteps(steps);
			steps.Clear();
		}
	}
}
