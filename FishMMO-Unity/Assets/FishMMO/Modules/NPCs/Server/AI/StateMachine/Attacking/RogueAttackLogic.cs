using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIAttackVariant.Rogue"/>: melee that circles into the target's rear arc before opening, and drifts back
	/// round whenever the target turns on it. Tuning from <see cref="RogueAttackingState"/>; the flank budget is the brain's
	/// <see cref="BrainTimers.Flank"/>, burnt on the attacking state's own clock.
	/// </summary>
	/// <remarks>
	/// It degrades gracefully: a rogue that cannot reach the rear arc (cornered target, bad NavMesh) spends its budget at
	/// once and attacks from wherever it is, rather than standing there circling forever.
	/// </remarks>
	public static class RogueAttackLogic
	{
		/// <summary>Spends the flank budget circling into the target's rear arc, then fights as every attacker does.</summary>
		public static void TryAttack(AIController controller, RogueAttackingState settings, ICharacter targetCharacter)
		{
			if (!controller.Character.TryGet(out IAbilityKnowledgeController abilityController))
			{
				controller.TransitionToIdleState();
				return;
			}

			if (AttackingStateLogic.HandleActivationInProgress(controller, abilityController))
				return;

			if (controller.FlankTimer > 0f && !IsFlanking(controller, settings))
			{
				if (MoveBehindTarget(controller, settings))
				{
					return;
				}
			}

			AttackingStateLogic.TryAttackCore(controller, settings, AIAttackVariant.Rogue, targetCharacter);
		}

		/// <summary>
		/// Burns the flank budget on the attacking state's clock; once spent, a rogue standing in the rear arc banks a
		/// fresh one, so it re-flanks the next time the target turns to face it.
		/// </summary>
		public static void StepFlankBudget(AIController controller, RogueAttackingState settings, float deltaTime)
		{
			// Flanking is measured only when the budget is spent, which is the only time it matters.
			bool flanking = controller.FlankTimer <= 0f && IsFlanking(controller, settings);
			controller.FlankTimer = NextFlankBudget(controller.FlankTimer, deltaTime, flanking, settings.MaxFlankSeconds);
		}

		/// <summary>
		/// The flank budget after an update of <paramref name="deltaTime"/>: counted down while any is left; once spent,
		/// refilled to <paramref name="maxSeconds"/> if the rogue is flanking, else left spent.
		/// </summary>
		public static float NextFlankBudget(float budget, float deltaTime, bool flanking, float maxSeconds)
		{
			if (budget > 0f)
			{
				return budget - deltaTime;
			}
			return flanking ? maxSeconds : budget;
		}

		/// <summary>True when the rogue is inside its target's rear arc.</summary>
		public static bool IsFlanking(AIController controller, RogueAttackingState settings)
		{
			if (controller.Target == null)
				return false;

			return InRearArc(controller.Character.Transform.position - controller.Target.position, controller.Target.forward,
				settings.FlankArcDegrees);
		}

		/// <summary>
		/// Whether a rogue at <paramref name="targetToSelf"/> from its target, facing <paramref name="targetForward"/>, is in
		/// the rear arc of half-angle <paramref name="flankArcDegrees"/> (180 = directly behind, measured flat). A rogue on
		/// top of its target, or a target with no flat facing, counts as flanked.
		/// </summary>
		public static bool InRearArc(Vector3 targetToSelf, Vector3 targetForward, float flankArcDegrees)
		{
			targetToSelf.y = 0f;
			if (targetToSelf.sqrMagnitude < 0.0001f)
				return true;

			targetForward.y = 0f;
			if (targetForward.sqrMagnitude < 0.0001f)
				return true;

			// Angle between where the target is looking and where the rogue is standing.
			float angle = Vector3.Angle(targetForward, targetToSelf.normalized);
			return angle >= (180f - flankArcDegrees);
		}

		/// <summary>The point behind a target that a rogue of <paramref name="meleeReach"/> heads for.</summary>
		public static Vector3 FlankPoint(Vector3 targetPosition, Vector3 targetForward, float meleeReach, float standoff)
		{
			return targetPosition - targetForward * (meleeReach + standoff);
		}

		/// <summary>Steers toward the rear arc; true when it took over movement this update.</summary>
		private static bool MoveBehindTarget(AIController controller, RogueAttackingState settings)
		{
			if (controller.Target == null)
				return false;

			Vector3 behind = FlankPoint(controller.Target.position, controller.Target.forward,
				AttackingStateLogic.GetMeleeReach(controller), settings.FlankStandoffDistance);

			controller.Resume();

			/* A partial path counts as failure here, not success. The rear arc of a target backed against a wall is not
			 * reachable, and walking to the closest point to it leaves the rogue circling next to its target without ever
			 * flanking or attacking. */
			AIMovementResult result = controller.TryMoveTo(behind);
			if (result == AIMovementResult.Failed || controller.LastPathWasPartial)
			{
				// Nowhere behind the target to stand: give up on flanking and just fight.
				controller.FlankTimer = 0f;
				return false;
			}

			return true;
		}
	}
}
