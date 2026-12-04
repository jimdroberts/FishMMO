using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIStateKind.Retreat"/> as data: back away from the target until safe, cornered or out of patience, with
	/// a re-engagement roll that climbs with every retreat of the fight. Tuning from <see cref="RetreatState"/>; the leg's
	/// patience is the state timer (<see cref="BrainTimers.SubState"/>) and the fight's budget the brain's
	/// <see cref="AIRetreatBudget"/>. Nothing is kept on the asset: "cornered" is measured from this update.
	/// </summary>
	public static class RetreatStateLogic
	{
		/// <summary>Arms the leg's patience and takes the first leg away; with nothing to run from, idles.</summary>
		public static void Enter(AIController controller, RetreatState settings)
		{
			controller.SubStateTimer = settings.MaxRetreatSeconds;

			if (controller.Target == null)
			{
				// Nothing to run from.
				controller.TransitionToIdleState();
				return;
			}

			/* Drop the look target so the NPC turns and runs rather than backpedalling at its pursuer: facing yaws the body
			 * at the look target every tick and the step only resolves its own heading without one. The target stays (the
			 * asset keeps the combat target): the direction is computed from it. */
			controller.LookTarget = null;

			controller.Retreat.NoteRetreatStart(settings.ReengageCheckInterval);

			controller.Resume();
			MoveAway(controller, settings);
		}

		/// <summary>Nothing to undo.</summary>
		public static void Exit(AIController controller, RetreatState settings)
		{
		}

		/// <summary>Keeps backing away until safe, cornered, or out of patience; may turn and fight on a roll.</summary>
		public static void Update(AIController controller, RetreatState settings, float deltaTime)
		{
			if (controller.Target == null)
			{
				Disengage(controller);
				return;
			}

			bool outOfPatience = TickPatience(ref controller.SubStateTimer, deltaTime, settings.MaxRetreatSeconds);

			AIMovementProgress progress = controller.GetMovementProgress(deltaTime);

			AIRetreatContext context = new AIRetreatContext
			{
				SqrDistanceToTarget = controller.GetSqrDistanceToTarget(),
				SafeDistance = settings.SafeDistance,
				TargetClosingSpeed = controller.TargetClosingSpeed,
				// Cornered, measured from this update: a stuck step is "no room behind me".
				PathBlocked = progress == AIMovementProgress.Stuck,
				OutOfPatience = outOfPatience,
				CumulativeCapSpent = controller.Retreat.RecoveryTimer > 0f,
				SecondsRetreating = SecondsRetreating(controller.SubStateTimer, settings.MaxRetreatSeconds),
				MinRetreatSeconds = settings.MinRetreatSeconds,
				ConsecutiveRetreats = controller.Retreat.ConsecutiveRetreats,
				ReengageChance = settings.ReengageChance,
				ReengageChanceRamp = settings.ReengageChanceRamp,
				ReengageRoll = float.PositiveInfinity,
			};

			/* The roll is drawn only when it can matter, and once per check interval: the NPC's stream also feeds cooldown
			 * jitter, targeting and movement variety, and a roll redrawn every update would fire almost at once on any
			 * chance above zero instead of testing it once per decision. */
			if (MayRoll(context))
			{
				if (controller.Retreat.DecisionTimer <= 0f)
				{
					context.ReengageRoll = (controller.NpcRNG ?? DeterministicRNG.Shared).NextFloat();
					controller.Retreat.DecisionTimer = settings.ReengageCheckInterval;
				}
			}

			switch (AIRetreatDecision.Decide(context))
			{
				case AIRetreatOutcome.TurnAndFight:
					/* The hold is what makes the decision stick: without it the attacking state finds the same health
					 * threshold still violated next update and hands straight back here. */
					controller.Retreat.NoteReengage(settings.ReengageCooldownSeconds);
					BaseAIState.ReturnToCombatOrIdle(controller);
					return;

				case AIRetreatOutcome.Disengage:
					Disengage(controller);
					return;
			}

			// Keep retreating.
			switch (progress)
			{
				case AIMovementProgress.Arrived:
				case AIMovementProgress.Idle:
					// Reached this leg but still not safe (or never set off): take another one.
					MoveAway(controller, settings);
					return;

				case AIMovementProgress.Stuck:
					// Backed into geometry. Try to slide out; the decision above is the backstop.
					controller.TryRecoverFromStuck(controller.Home);
					return;
			}
		}

		/// <summary>
		/// Counts the leg's patience down by <paramref name="deltaTime"/> and says whether it ran out; with no limit
		/// (<paramref name="maxSeconds"/> 0 or less) it never does and the timer is left alone.
		/// </summary>
		public static bool TickPatience(ref float timer, float deltaTime, float maxSeconds)
		{
			if (maxSeconds <= 0f)
			{
				return false;
			}
			timer -= deltaTime;
			return timer <= 0f;
		}

		/// <summary>Seconds into the leg, from the patience left; unbounded legs count as long ago.</summary>
		public static float SecondsRetreating(float timer, float maxSeconds)
		{
			return maxSeconds > 0f ? maxSeconds - timer : float.PositiveInfinity;
		}

		/// <summary>
		/// Whether the re-engagement roll may be drawn at all: not out of patience, not over the fight's budget, not
		/// cornered, and past the minimum time running.
		/// </summary>
		public static bool MayRoll(in AIRetreatContext context)
		{
			return !context.OutOfPatience &&
				!context.CumulativeCapSpent &&
				!context.PathBlocked &&
				context.SecondsRetreating >= context.MinRetreatSeconds;
		}

		/// <summary>The point a leg heads for: <paramref name="distance"/> along <paramref name="direction"/>.</summary>
		public static Vector3 LegPoint(Vector3 from, Vector3 direction, float distance) => from + direction * distance;

		/// <summary>
		/// Sets a destination straight away from the target, trying the two rear diagonals when straight back is off the
		/// NavMesh.
		/// </summary>
		private static void MoveAway(AIController controller, RetreatState settings)
		{
			Transform target = controller.Target;
			if (target == null)
			{
				return;
			}

			Vector3 position = controller.Character.Transform.position;
			Vector3 away = position - target.position;
			away.y = 0f;

			// Standing exactly on the target: any direction is away. A stable one, so the NPC does not vibrate in place.
			if (away.sqrMagnitude < 0.0001f)
			{
				away = -controller.Character.Transform.forward;
			}
			away.Normalize();

			if (controller.TryMoveTo(LegPoint(position, away, settings.RetreatDistance), throttle: false) != AIMovementResult.Failed)
			{
				return;
			}

			Vector3 right = Vector3.Cross(Vector3.up, away);
			if (controller.TryMoveTo(LegPoint(position, (away + right).normalized, settings.RetreatDistance), throttle: false) != AIMovementResult.Failed)
			{
				return;
			}
			controller.TryMoveTo(LegPoint(position, (away - right).normalized, settings.RetreatDistance), throttle: false);
		}

		/// <summary>
		/// Stops fleeing and drops the target, so the out-of-combat sweep does not re-acquire what the NPC just fled from.
		/// </summary>
		private static void Disengage(AIController controller)
		{
			controller.Target = null;
			controller.LookTarget = null;
			controller.ClearPath();
			controller.TransitionToIdleState();
		}
	}
}
