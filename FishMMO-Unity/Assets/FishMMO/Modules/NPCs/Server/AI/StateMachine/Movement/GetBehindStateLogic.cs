using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIStateKind.GetBehind"/> as data: flank to the target's back, then rejoin the fight. Tuning from
	/// <see cref="GetBehindState"/>; the time left is the state timer (<see cref="BrainTimers.SubState"/>).
	/// </summary>
	public static class GetBehindStateLogic
	{
		/// <summary>Heads for the point behind the target; with no target or no room behind it, rejoins at once.</summary>
		public static void Enter(AIController controller, GetBehindState settings)
		{
			Transform target = controller.Target;
			if (target == null)
			{
				Log.Warning("GetBehindState", $"{controller.gameObject.name} entered GetBehindState with no target. " +
					"Enable 'Keeps Combat Target' on this state asset if it is used as a combat sub-state.");
				controller.TransitionToIdleState();
				return;
			}

			controller.Resume();

			// Unthrottled: the whole point of the state, and a dropped request would leave the NPC idling in it.
			if (controller.TryMoveTo(BehindPoint(target.position, target.forward, settings.BehindDistance), throttle: false) == AIMovementResult.Failed)
			{
				// No room behind the target: straight back to fighting.
				BaseAIState.ReturnToCombatOrIdle(controller);
				return;
			}

			controller.SubStateTimer = settings.MaxManoeuvreSeconds;
		}

		/// <summary>Nothing to undo.</summary>
		public static void Exit(AIController controller, GetBehindState settings)
		{
		}

		/// <summary>Faces the target while moving; rejoins on arrival, when stuck or pathless, or when time is up.</summary>
		public static void Update(AIController controller, GetBehindState settings, float deltaTime)
		{
			Transform target = controller.Target;
			if (target == null)
			{
				controller.TransitionToIdleState();
				return;
			}

			controller.TurnToward(target.position, settings.RotationSpeed, deltaTime);

			// Bounded: a flank point that became unreachable mid-move must not hold the NPC here, out of the fight.
			if (TickManoeuvre(ref controller.SubStateTimer, deltaTime, settings.MaxManoeuvreSeconds))
			{
				BaseAIState.ReturnToCombatOrIdle(controller);
				return;
			}

			if (RejoinsOn(controller.GetMovementProgress(deltaTime)))
			{
				BaseAIState.ReturnToCombatOrIdle(controller);
			}
		}

		/// <summary>The point <paramref name="distance"/> behind a target facing <paramref name="forward"/>.</summary>
		public static Vector3 BehindPoint(Vector3 targetPosition, Vector3 forward, float distance) => targetPosition - forward * distance;

		/// <summary>Counts the manoeuvre down and says whether it is over; 0 or less is no limit.</summary>
		public static bool TickManoeuvre(ref float timer, float deltaTime, float maxSeconds)
		{
			if (maxSeconds <= 0f)
			{
				return false;
			}
			timer -= deltaTime;
			return timer <= 0f;
		}

		/// <summary>Arrived, stuck or pathless: the manoeuvre is done or will not be, and the NPC rejoins the fight.</summary>
		public static bool RejoinsOn(AIMovementProgress progress)
		{
			return progress == AIMovementProgress.Arrived || progress == AIMovementProgress.Stuck || progress == AIMovementProgress.Idle;
		}
	}
}
