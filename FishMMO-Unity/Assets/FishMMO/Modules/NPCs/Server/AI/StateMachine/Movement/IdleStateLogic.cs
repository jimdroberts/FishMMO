using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIStateKind.Idle"/> as data: stand still, keep watching a look target that stays close, otherwise drift
	/// into a calm movement state. Tuning from <see cref="IdleState"/>; no per-NPC scratch.
	/// </summary>
	public static class IdleStateLogic
	{
		/// <summary>Stops the agent.</summary>
		public static void Enter(AIController controller, IdleState settings)
		{
			controller.Stop();
		}

		/// <summary>Lets go of the look target and lets the agent move again.</summary>
		public static void Exit(AIController controller, IdleState settings)
		{
			controller.LookTarget = null;
			controller.Resume();
		}

		/// <summary>Holds while something close is worth watching; otherwise rolls a calm movement state.</summary>
		public static void Update(AIController controller, IdleState settings, float deltaTime)
		{
			/* A pet idles at its owner's heel rather than drifting into a movement state, and drifting away from a moving
			 * owner is exactly what a wander transition would do. Its own follow state handles staying close. */
			if (HoldsAtHeel(controller.OwningPet != null, controller.IsCharmed))
			{
				return;
			}

			Transform look = controller.LookTarget;
			if (look != null && KeepsWatching(Vector3.Distance(controller.Character.Transform.position, look.position), settings.DetectionRadius))
			{
				// Something nearby is still worth watching; keep standing here.
				return;
			}

			controller.TransitionToRandomMovementState();
		}

		/// <summary>A pet or a charmed NPC never drifts off: it stays at its owner's (or charmer's) heel.</summary>
		public static bool HoldsAtHeel(bool isPet, bool charmed) => isPet || charmed;

		/// <summary>A look target within half the detection radius keeps the NPC standing and watching.</summary>
		/// <param name="distance">Metres to the look target.</param>
		/// <param name="detectionRadius">The state's detection radius.</param>
		public static bool KeepsWatching(float distance, float detectionRadius) => distance <= detectionRadius * 0.5f;
	}
}
