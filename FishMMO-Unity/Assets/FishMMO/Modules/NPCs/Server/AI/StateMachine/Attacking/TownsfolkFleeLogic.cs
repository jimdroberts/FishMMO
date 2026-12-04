using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="AIAttackVariant.TownsfolkFlee"/>: a townsperson's "attack" is a flight to the nearest guard of its ward
	/// (or the middle of town, or simply away), and when the trouble has passed it calms down and walks home. Tuning from
	/// <see cref="TownsfolkFleeState"/>; the flight's clock is the state timer (<see cref="BrainTimers.SubState"/>), and
	/// "beside a guard" the controller's <see cref="AIController.FleeSheltered"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The same trick prey uses: everything that would start a fight starts a flight instead. Unlike prey it never goes
	/// looking for trouble (<see cref="AttackingStateLogic.SweepsForEnemies"/> is false for it), so a townsperson only runs
	/// when somebody actually hurts it.
	/// </para>
	/// <para>
	/// The hit has already raised its ward's alarm (<see cref="AIController.NoteWardHarm"/>); reaching the guard sounds it
	/// again, which sends more guards if the attacker is still under-answered. Once beside a guard it stays there rather
	/// than following the guard into the fight. The rules are <see cref="TownWatchRules.ChooseFleeGoal"/> and
	/// <see cref="TownWatchRules.CivilianCalms"/>.
	/// </para>
	/// </remarks>
	public static class TownsfolkFleeLogic
	{
		/// <summary>Turns and runs: keeps the target to run from, drops the look target, sets off.</summary>
		public static void Enter(AIController controller, TownsfolkFleeState settings)
		{
			AttackingStateLogic.EnterCore(controller, settings);
			// Turn and run rather than backpedal: keep the target to run from, drop the look target.
			controller.LookTarget = null;
			controller.SubStateTimer = 0f;
			controller.FleeSheltered = false;
			controller.Resume();
			Run(controller, settings, 0f);
		}

		/// <summary>The nearest valid threat is the one to run from; the look target stays clear.</summary>
		public static void PickTarget(AIController controller, List<ICharacter> targets)
		{
			ICharacter nearest = null;
			float bestSqr = float.PositiveInfinity;
			Vector3 position = controller.Character.Transform.position;
			for (int i = 0; targets != null && i < targets.Count; ++i)
			{
				ICharacter candidate = targets[i];
				if (candidate == null || candidate.Transform == null || !AITargetSelection.IsValidTarget(candidate))
				{
					continue;
				}
				float sqr = (candidate.Transform.position - position).sqrMagnitude;
				if (sqr < bestSqr)
				{
					bestSqr = sqr;
					nearest = candidate;
				}
			}
			if (nearest != null)
			{
				controller.Target = nearest.Transform;
				controller.LookTarget = null;
			}
		}

		/// <summary>Keeps running toward the watch until calm; a dead townsperson idles.</summary>
		public static void Update(AIController controller, TownsfolkFleeState settings, float deltaTime)
		{
			if (!controller.Character.TryGet(out ICharacterDamageController damage) || !damage.IsAlive)
			{
				controller.TransitionToIdleState();
				return;
			}

			controller.SubStateTimer += deltaTime;
			ICharacter threat = controller.TargetCharacter;
			bool valid = threat != null && threat.Transform != null && AITargetSelection.IsValidTarget(threat);
			float sqr = valid ? (threat.Transform.position - controller.Character.Transform.position).sqrMagnitude : float.PositiveInfinity;
			if (TownWatchRules.CivilianCalms(valid, sqr, settings.SafeMetres, controller.SubStateTimer, settings.MinFleeSeconds, settings.MaxFleeSeconds))
			{
				Calm(controller);
				return;
			}

			// Every update, not only on arrival: the guard it is running to moves.
			Run(controller, settings, deltaTime);
		}

		/// <summary>
		/// Whether a leg away from the attacker is still under way and must be finished first: only for the "away" goal
		/// (a guard or the town centre is re-aimed every update), while the agent is moving or still finding its path.
		/// </summary>
		public static bool FinishesLegFirst(TownFleeGoal goal, AIMovementProgress progress)
		{
			return goal == TownFleeGoal.Away && (progress == AIMovementProgress.Moving || progress == AIMovementProgress.Computing);
		}

		/// <summary>
		/// Whether the goal's destination is throttled: toward a guard (who moves) or the middle of town it is re-aimed every
		/// update, so the controller's repath throttle applies; a leg away is set once and unthrottled.
		/// </summary>
		public static bool ThrottlesRepath(TownFleeGoal goal) => goal != TownFleeGoal.Away;

		/// <summary>Sets off (or carries on) toward the nearest guard, the middle of town, or away.</summary>
		/// <param name="controller">The AI controller.</param>
		/// <param name="settings">The flight's tuning.</param>
		/// <param name="deltaTime">Seconds since the previous update (0 on entry).</param>
		private static void Run(AIController controller, TownsfolkFleeState settings, float deltaTime)
		{
			if (controller.FleeSheltered)
			{
				return;
			}

			Vector3 position = controller.Character.Transform.position;
			ICharacter threat = controller.TargetCharacter;
			Vector3 threatPosition = threat != null && threat.Transform != null
				? threat.Transform.position
				: position - controller.Character.Transform.forward;

			TownWard ward = controller.Ward;
			AIController guard = ward != null ? ward.NearestGuard(position, ward.Radius * 2f + TownWatchRules.AlarmMargin) : null;
			Vector3 guardPosition = guard != null ? guard.Character.Transform.position : Vector3.zero;

			TownFleeGoal kind = TownWatchRules.ChooseFleeGoal(position, threatPosition, guard != null, guardPosition,
				ward != null, ward != null ? ward.Centre : Vector3.zero, settings.ShelterMetres, settings.LegMetres, out Vector3 goal);

			if (kind == TownFleeGoal.Sheltered)
			{
				controller.FleeSheltered = true;
				controller.ClearPath();
				controller.Stop();
				// Reaching the watch sounds the alarm again: more guards if the attacker is still under-answered.
				if (threat != null && ward.IsWanted(threat.ID))
				{
					ward.RaiseAlarm(threat, offence: false);
				}
				return;
			}

			AIMovementProgress progress = deltaTime > 0f ? controller.GetMovementProgress(deltaTime) : AIMovementProgress.Idle;
			if (progress == AIMovementProgress.Stuck)
			{
				controller.TryRecoverFromStuck(goal);
				return;
			}

			// Away from the attacker one leg at a time, like prey: a new leg only once the last one is done.
			if (FinishesLegFirst(kind, progress))
			{
				return;
			}

			if (controller.TryMoveTo(goal, throttle: ThrottlesRepath(kind)) == AIMovementResult.Failed)
			{
				controller.TryRecoverFromStuck(goal);
			}
		}

		/// <summary>The trouble has passed: forget it and walk home.</summary>
		private static void Calm(AIController controller)
		{
			controller.AggressionState?.Clear();
			controller.Target = null;
			controller.LookTarget = null;
			controller.ClearPath();
			if (controller.ReturnHomeState != null)
			{
				controller.ChangeState(controller.ReturnHomeState);
			}
			else
			{
				AttackingStateLogic.EndCombat(controller);
			}
		}
	}
}
