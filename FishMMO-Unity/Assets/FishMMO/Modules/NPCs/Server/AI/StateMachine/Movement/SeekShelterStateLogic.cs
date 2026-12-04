using FishMMO.Shared;
using FishMMO.Shared.Weather;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>What a shelter seeker does with this update's movement progress.</summary>
	public enum SeekShelterStep : byte
	{
		/// <summary>Still walking: nothing to do.</summary>
		Walk,

		/// <summary>Under cover: stand still until the brain's weather check lets it go.</summary>
		Stand,

		/// <summary>Wedged on the way: drop the path and try once more for a spot.</summary>
		RetryAfterClear,

		/// <summary>No path: try again for a spot.</summary>
		Retry,
	}

	/// <summary>
	/// <see cref="AIStateKind.SeekShelter"/> as data: walk into the nearest cover and wait out the weather. The brain's
	/// shelter check decides when to come in and go out (<see cref="AIShelterSettings"/>); this state does the walking.
	/// Tuning from <see cref="SeekShelterState"/>; no per-NPC scratch.
	/// </summary>
	public static class SeekShelterStateLogic
	{
		/// <summary>Sets off toward cover; with none in reach, hands straight back to calm movement.</summary>
		public static void Enter(AIController controller, SeekShelterState settings)
		{
			controller.Resume();
			if (!Head(controller, settings))
			{
				/* Nothing else drives this state, so standing in the rain here would last as long as the weather. The
				 * brain only enters it when a shelter was found, so it does not immediately come back. */
				controller.TransitionToRandomMovementState();
			}
		}

		/// <summary>Lets the agent move again.</summary>
		public static void Exit(AIController controller, SeekShelterState settings)
		{
			controller.Resume();
		}

		/// <summary>Keeps walking; once there, stands still.</summary>
		public static void Update(AIController controller, SeekShelterState settings, float deltaTime)
		{
			switch (Decide(controller.GetMovementProgress(deltaTime)))
			{
				case SeekShelterStep.Stand:
					controller.Stop();
					return;

				case SeekShelterStep.RetryAfterClear:
					controller.ClearPath();
					if (!Head(controller, settings))
					{
						controller.TransitionToRandomMovementState();
					}
					return;

				case SeekShelterStep.Retry:
					if (!Head(controller, settings))
					{
						controller.TransitionToRandomMovementState();
					}
					return;
			}
		}

		/// <summary>The step for a movement progress.</summary>
		public static SeekShelterStep Decide(AIMovementProgress progress)
		{
			switch (progress)
			{
				case AIMovementProgress.Arrived: return SeekShelterStep.Stand;
				case AIMovementProgress.Stuck: return SeekShelterStep.RetryAfterClear;
				case AIMovementProgress.Idle: return SeekShelterStep.Retry;
				default: return SeekShelterStep.Walk;
			}
		}

		/// <summary>
		/// <paramref name="target"/> scattered by up to <paramref name="spread"/> on each horizontal axis, from two draws in
		/// 0..1, so a group shelters in a huddle rather than on one point.
		/// </summary>
		public static Vector3 Scatter(Vector3 target, float spread, float drawX, float drawZ)
		{
			if (spread <= 0f)
			{
				return target;
			}
			target.x += (drawX * 2f - 1f) * spread;
			target.z += (drawZ * 2f - 1f) * spread;
			return target;
		}

		/// <summary>Picks a spot inside the nearest cover and sets off. False when there is none.</summary>
		private static bool Head(AIController controller, SeekShelterState settings)
		{
			AIShelterSettings shelter = controller.Shelter;
			if (shelter == null || controller.Character?.GameObject == null)
			{
				return false;
			}

			if (!ShelterQuery.TryNearest(
				controller.Character.GameObject.scene,
				controller.Home,
				shelter.SearchRadius,
				shelter.MinimumShelterStrength,
				out Bounds bounds))
			{
				return false;
			}

			Vector3 target = Vector3.Lerp(bounds.ClosestPoint(controller.Character.Transform.position), bounds.center, settings.DepthIntoShelter);

			if (settings.Spread > 0f)
			{
				// The NPC's own stream, so a group scatters the same way on every run.
				DeterministicRNG rng = controller.NpcRNG ?? DeterministicRNG.Shared;
				float drawX = rng.NextFloat();
				float drawZ = rng.NextFloat();
				target = Scatter(target, settings.Spread, drawX, drawZ);
			}

			return controller.SetThrottledDestination(target);
		}
	}
}
