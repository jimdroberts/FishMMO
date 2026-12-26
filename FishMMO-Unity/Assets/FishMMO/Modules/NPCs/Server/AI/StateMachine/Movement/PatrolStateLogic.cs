using UnityEngine;
using UnityEngine.AI;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>What a patrol does with this update's movement progress.</summary>
	public enum PatrolStep : byte
	{
		/// <summary>Still walking: nothing to do.</summary>
		Walk,

		/// <summary>Move on to the next waypoint.</summary>
		Advance,

		/// <summary>Too many waypoints in a row could not be reached: stop patrolling.</summary>
		GiveUp,
	}

	/// <summary>
	/// <see cref="AIStateKind.Patrol"/> as data: the spawner's waypoint ring in order. Tuning from
	/// <see cref="PatrolState"/>; the waypoint index is the brain's (<see cref="BrainMovement.WaypointIndex"/>) and the
	/// count of waypoints skipped in a row is the state timer (<see cref="BrainTimers.SubState"/>).
	/// </summary>
	public static class PatrolStateLogic
	{
		/// <summary>Starts from the nearest waypoint, or idles when there is none it can walk to.</summary>
		public static void Enter(AIController controller, PatrolState settings)
		{
			controller.Resume();
			controller.SubStateTimer = 0f;

			// A follower rides to its slot from its first update; the loop is the leader's.
			if (controller.FollowsInFormation)
			{
				return;
			}

			if (!controller.PickNearestWaypoint())
			{
				// No usable waypoints: patrolling is not possible for this NPC.
				controller.TransitionToIdleState();
			}
		}

		/// <summary>Nothing to undo.</summary>
		public static void Exit(AIController controller, PatrolState settings)
		{
		}

		/// <summary>
		/// Advances on arrival and past an unreachable waypoint, but gives up after too many unreachable ones in a row.
		/// </summary>
		public static void Update(AIController controller, PatrolState settings, float deltaTime)
		{
			if (controller.RandomizeState)
			{
				controller.TransitionToRandomMovementState();
				return;
			}

			PatrolFormation formation = controller.Formation;
			if (formation != null)
			{
				if (formation.TryGetSlot(controller, out Vector3 slot, out Vector3 forward, out AIController leader))
				{
					RideInSlot(controller, leader, slot, forward, deltaTime);
					return;
				}
				LeadFormation(controller, formation);
			}

			switch (Step(controller.GetMovementProgress(deltaTime, settings.WaypointTolerance), ref controller.SubStateTimer, settings.MaxSkippedWaypoints))
			{
				case PatrolStep.Advance:
					if (!controller.TransitionToNextWaypoint())
					{
						controller.TransitionToIdleState();
						return;
					}
					formation?.NoteRoute(controller.CurrentWaypointIndex);
					return;

				case PatrolStep.GiveUp:
					controller.ClearPath();
					controller.TransitionToIdleState();
					return;
			}
		}

		/// <summary>
		/// The leader of a formation: takes over the loop where the last leader was heading when it has just taken the lead,
		/// and rides at a pace that lets a lagging follower catch up (its walk alone).
		/// </summary>
		private static void LeadFormation(AIController controller, PatrolFormation formation)
		{
			if (formation.TakeLead(controller))
			{
				if (formation.RouteIndex >= 0)
				{
					controller.ResumeRouteAt(formation.RouteIndex);
				}
				else
				{
					formation.NoteRoute(controller.CurrentWaypointIndex);
				}
			}
			if (controller.Navigator == null)
			{
				return;
			}
			float pace = formation.RidingCount > 1 ? PatrolFormationRules.LeaderPace(formation.WorstLagMetres) : 1f;
			controller.Navigator.Speed = controller.WalkSpeed * pace;
		}

		/// <summary>
		/// A follower: rides toward a point a moment ahead of its slot (so it rides alongside rather than arriving and
		/// stopping), faster when behind it and slower when ahead; past an unreachable slot it falls in behind the leader.
		/// </summary>
		private static void RideInSlot(AIController controller, AIController leader, Vector3 slot, Vector3 forward, float deltaTime)
		{
			if (controller.Navigator == null || controller.Character == null || leader.Navigator == null)
			{
				return;
			}
			Vector3 at = controller.Character.Transform.position;
			Vector3 toSlot = slot - at;
			toSlot.y = 0f;
			float distance = toSlot.magnitude;
			float behind = Vector3.Dot(toSlot, forward);

			Vector3 leaderVelocity = leader.Navigator.Velocity;
			leaderVelocity.y = 0f;
			float leaderMoving = leaderVelocity.magnitude;

			controller.Navigator.Speed = PatrolFormationRules.FollowerPace(leader.Navigator.Speed, controller.RunSpeed, behind, distance);

			Vector3 aim = slot + forward * (leaderMoving * PatrolFormationRules.LeadSeconds);
			Vector3 behindLeader = leader.Character.Transform.position - forward * PatrolFormationRules.MountedDepthMetres;
			if (controller.MayRepath && !Reaches(leader.Navigator.NextPosition, aim, controller.Navigator.AreaMask, out _))
			{
				// Not in the open beside the leader (a town wall, a bank): the way to it could be all round the town.
				aim = Reaches(leader.Navigator.NextPosition, behindLeader, controller.Navigator.AreaMask, out Vector3 before) ? behindLeader : before;
			}
			if (controller.TryMoveTo(aim) == AIMovementResult.Failed)
			{
				// The slot is off the walkable ground (water, a wall): fall in behind the leader until it is back on it.
				controller.TryMoveTo(behindLeader, throttle: false);
			}

			if (controller.GetMovementProgress(deltaTime) == AIMovementProgress.Stuck)
			{
				controller.TryRecoverFromStuck(behindLeader);
			}
		}

		/// <summary>
		/// Whether the walkable ground runs straight from <paramref name="from"/> to <paramref name="point"/>.
		/// <paramref name="before"/> is the last of it on that line: the point itself when it does.
		/// </summary>
		internal static bool Reaches(Vector3 from, Vector3 point, int areaMask, out Vector3 before)
		{
			before = point;
			if (!NavMesh.Raycast(from, point, out NavMeshHit hit, areaMask))
			{
				return true;
			}
			before = hit.hit ? hit.position : from;
			return false;
		}

		/// <summary>
		/// The step for a movement progress, counting waypoints skipped in a row in <paramref name="skipped"/>: an arrival
		/// resets it; a stuck or pathless update counts one, and gives up at <paramref name="maxSkipped"/> (0: never).
		/// </summary>
		/// <param name="progress">This update's progress.</param>
		/// <param name="skipped">Waypoints skipped in a row.</param>
		/// <param name="maxSkipped">The state's limit.</param>
		/// <returns>The step.</returns>
		public static PatrolStep Step(AIMovementProgress progress, ref float skipped, int maxSkipped)
		{
			switch (progress)
			{
				case AIMovementProgress.Arrived:
					skipped = 0f;
					return PatrolStep.Advance;

				case AIMovementProgress.Stuck:
				case AIMovementProgress.Idle:
					// Unreachable or never started. Skip it, but do not skip forever.
					skipped += 1f;
					return maxSkipped > 0 && skipped >= maxSkipped ? PatrolStep.GiveUp : PatrolStep.Advance;

				default:
					return PatrolStep.Walk;
			}
		}
	}
}
