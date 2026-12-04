using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIStateKind.Orbit"/> as data: strafe in a circle around the target for a while, then rejoin the fight.
	/// Tuning from <see cref="OrbitState"/>; the angle and the time left are the brain's
	/// (<see cref="BrainTimers.OrbitAngle"/>, <see cref="BrainTimers.SubState"/>).
	/// </summary>
	public static class OrbitStateLogic
	{
		/// <summary>Starts from the pack slot, or from where the NPC stands relative to its target; idles with no target.</summary>
		public static void Enter(AIController controller, OrbitState settings)
		{
			Transform target = controller.Target;
			if (target == null)
			{
				Log.Warning("OrbitState", "No target set for OrbitState.");
				controller.TransitionToIdleState();
				return;
			}

			/* Not zero: a pack tactic hands every member a distinct slot so a Surround spreads them, and a reset put the whole
			 * pack on one point of the circle. Without a slot, start from the current bearing so the destination does not
			 * jump to the far side. */
			Vector3 offset = controller.Character.Transform.position - target.position;
			controller.OrbitAngle = StartAngle(controller.HasPackSlot, controller.PackSlotAngle, offset);
			controller.SubStateTimer = settings.OrbitDuration;
		}

		/// <summary>Nothing to undo.</summary>
		public static void Exit(AIController controller, OrbitState settings)
		{
		}

		/// <summary>Steps around the ring (or to the pack slot), facing the target; rejoins the fight when time is up.</summary>
		public static void Update(AIController controller, OrbitState settings, float deltaTime)
		{
			if (controller.RandomizeState)
			{
				controller.TransitionToRandomMovementState();
				return;
			}

			Transform target = controller.Target;
			if (target == null)
			{
				controller.TransitionToIdleState();
				return;
			}

			// Manoeuvre complete: rejoin the fight.
			if (TickDuration(ref controller.SubStateTimer, deltaTime, settings.OrbitDuration))
			{
				BaseAIState.ReturnToCombatOrIdle(controller);
				return;
			}

			/* A pack member steers to the slot the pack asked for rather than advancing its own angle: the pack re-fits the
			 * slots twice a second, and an angle advanced here as well was snapped back at every evaluation. */
			bool packSlot = controller.HasPackSlot && controller.Group != null;
			float radius = packSlot
				? (controller.Group.TacticOrbitRadius > 0f ? controller.Group.TacticOrbitRadius : settings.OrbitRadius)
				: settings.OrbitRadius;
			controller.OrbitAngle = NextAngle(controller.OrbitAngle, packSlot, controller.PackSlotAngle, settings.OrbitSpeed, deltaTime);

			/* Orbiting is cosmetic: a ring point off the NavMesh (the target against a wall, on a ledge) abandons the
			 * manoeuvre rather than standing still trying to reach a point that does not exist. */
			if (controller.TryMoveTo(target.position + RingOffset(controller.OrbitAngle, radius)) == AIMovementResult.Failed)
			{
				BaseAIState.ReturnToCombatOrIdle(controller);
				return;
			}

			controller.TurnToward(target.position, settings.RotationSpeed, deltaTime);
		}

		/// <summary>
		/// The angle to start orbiting from: the pack slot when there is one, otherwise the bearing of
		/// <paramref name="offsetFromTarget"/> on the ground (0 when standing on the target).
		/// </summary>
		public static float StartAngle(bool hasPackSlot, float packSlotAngle, Vector3 offsetFromTarget)
		{
			if (hasPackSlot)
			{
				return packSlotAngle;
			}
			if (offsetFromTarget.sqrMagnitude < 0.0001f)
			{
				return 0f;
			}
			return Mathf.Atan2(offsetFromTarget.z, offsetFromTarget.x);
		}

		/// <summary>
		/// Counts the manoeuvre down and says whether it is over; a duration of 0 or less orbits until something else
		/// interrupts and leaves the timer alone.
		/// </summary>
		public static bool TickDuration(ref float timer, float deltaTime, float duration)
		{
			if (duration <= 0f)
			{
				return false;
			}
			timer -= deltaTime;
			return timer <= 0f;
		}

		/// <summary>This update's angle: the pack slot for a pack member, otherwise advanced by the orbit speed.</summary>
		public static float NextAngle(float angle, bool packSlot, float packSlotAngle, float orbitSpeed, float deltaTime)
		{
			return packSlot ? packSlotAngle : angle + orbitSpeed * deltaTime;
		}

		/// <summary>The offset from the target of the ring point at <paramref name="angle"/>.</summary>
		public static Vector3 RingOffset(float angle, float radius)
		{
			return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
		}
	}
}
