using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>What a wander does with this update's movement progress.</summary>
	public enum WanderStep : byte
	{
		/// <summary>Still walking (or still searching): nothing to do.</summary>
		Walk,

		/// <summary>Arrived: roll between pausing and wandering on.</summary>
		Arrive,

		/// <summary>Stuck: drop the path and pick somewhere else.</summary>
		Repick,

		/// <summary>No path (the first sample failed, or something reset it): pick again.</summary>
		Pick,
	}

	/// <summary>
	/// <see cref="AIStateKind.Wander"/> as data: random points around home, pausing at idle now and then. For a pet home
	/// is its owner, so the same state mills about near the player. Tuning from <see cref="WanderState"/>; the path and
	/// its stuck timer are the brain's (<see cref="BrainMovement"/>).
	/// </summary>
	public static class WanderStateLogic
	{
		/// <summary>Sets off toward a first destination.</summary>
		public static void Enter(AIController controller, WanderState settings)
		{
			controller.Resume();
			PickDestination(controller, settings);
		}

		/// <summary>Nothing to undo.</summary>
		public static void Exit(AIController controller, WanderState settings)
		{
		}

		/// <summary>Walks to the destination, then decides whether to idle or wander on.</summary>
		public static void Update(AIController controller, WanderState settings, float deltaTime)
		{
			if (controller.RandomizeState)
			{
				controller.TransitionToRandomMovementState();
				return;
			}

			if (settings.AlwaysPickNewDestination)
			{
				PickDestination(controller, settings);
				return;
			}

			switch (Decide(controller.GetMovementProgress(deltaTime)))
			{
				case WanderStep.Arrive:
					if (IdlesOnArrival((controller.NpcRNG ?? DeterministicRNG.Shared).NextFloat(), settings.IdleChance))
					{
						controller.TransitionToIdleState();
						return;
					}
					PickDestination(controller, settings);
					return;

				case WanderStep.Repick:
					// Wandering has no destination worth fighting for: pick a different one.
					controller.ClearPath();
					PickDestination(controller, settings);
					return;

				case WanderStep.Pick:
					PickDestination(controller, settings);
					return;
			}
		}

		/// <summary>The step for a movement progress.</summary>
		public static WanderStep Decide(AIMovementProgress progress)
		{
			switch (progress)
			{
				case AIMovementProgress.Arrived: return WanderStep.Arrive;
				case AIMovementProgress.Stuck: return WanderStep.Repick;
				case AIMovementProgress.Idle: return WanderStep.Pick;
				default: return WanderStep.Walk;
			}
		}

		/// <summary>Whether an arrival pauses at idle: the roll (0..1) at or under the state's idle chance.</summary>
		public static bool IdlesOnArrival(float roll, float idleChance) => roll <= idleChance;

		/// <summary>
		/// Picks a random reachable point around home and sets off, falling back to home itself and then to idle.
		/// Unthrottled: a one-shot destination, where a dropped request would leave the NPC standing until the next update.
		/// The point is drawn from the NPC's own stream (<see cref="AIRandom"/>).
		/// </summary>
		public static void PickDestination(AIController controller, WanderState settings)
		{
			Vector3 home = controller.Home;
			Vector3 destination = settings.WanderRadius > 0f
				? AIRandom.PointWithinRadius(controller.NpcRNG, home, settings.WanderRadius)
				: home;

			if (controller.TryMoveTo(destination, throttle: false) == AIMovementResult.Failed)
			{
				// Nowhere to wander to from here. Fall back to home itself, then to standing still.
				if (controller.TryMoveTo(home, throttle: false) == AIMovementResult.Failed)
				{
					controller.TransitionToIdleState();
				}
			}
		}
	}
}
