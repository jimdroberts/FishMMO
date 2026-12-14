using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Raid orders: an errand a raid or its aftermath gives an NPC over what its archetype would do by itself (march on a
	/// town and hold it, retreat, flee, stand captive). Server only; the raid director (Settlements) gives and clears them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>One funnel.</b> While an order stands every transition into a calm state (idle, wander, patrol, return home,
	/// shelter, a behaviour tree's pick) becomes the order's own raid state (<see cref="RaidOrderRules.KeepsTransition"/>,
	/// in <see cref="ChangeState"/>), so a fight that ends, a leash, a ward or a tree can never drop the NPC out of its
	/// errand. An order that may fight keeps the fight states: a marcher fights what it meets and, when the fight ends
	/// (its target dead or gone), the attacking state's own way out (idle) brings it back to the march, which resumes from
	/// the route point nearest it.
	/// </para>
	/// <para>
	/// <b>No leash, no warp, no heal.</b> A fighting NPC with an order breaks off by the order's chase rule
	/// (<see cref="RaidOrderRules.ChaseRange"/>, from where the fight began, or from a hold's centre) back to its errand;
	/// the archetype's leash never runs. Home follows the goal.
	/// </para>
	/// <para>
	/// <b>Never Far, never Dormant.</b> An order holds the brain at the Nearby tier at least (<see cref="RaidOrderRules.ClampTier"/>,
	/// written into its row's LOD bands by the host): it keeps thinking and walking wherever the players are, the Far and
	/// Dormant resets (heal, threat cleared, idle) never touch it, and the dormant walk limit never cuts its path. At Nearby
	/// the pipeline has no sweep, so a march or hold sweeps from its own update (still gated on a player within the Nearby
	/// band). A raid has at most a dozen such brains.
	/// </para>
	/// <para>
	/// <b>Pool.</b> The order and its data are cleared with the brain (<see cref="ResetForPool"/>), so a pooled NPC never
	/// carries one into its next life.
	/// </para>
	/// </remarks>
	public partial class AIController
	{
		private RaidOrder raidOrder;

		/// <summary>The route of a march or a retreat; made on the first order that needs one and reused for the brain's life.</summary>
		private List<Vector3> raidRoute;

		/// <summary>The route point the march or retreat walks toward.</summary>
		private int raidLeg;

		/// <summary>Where the march started, the start of its first leg.</summary>
		private Vector3 raidMarchStart;

		/// <summary>The march's end: the centre of the ground it holds.</summary>
		private Vector3 raidEnd;

		/// <summary>The hold radius around <see cref="raidEnd"/>.</summary>
		private float raidHoldRadius;

		/// <summary>A flight's destination.</summary>
		private Vector3 raidFleeGoal;

		/// <summary>The marching column's file this NPC walks in.</summary>
		private int raidSlot;

		/// <summary>Failed requests for the current leg.</summary>
		private int raidLegFailures;

		/// <summary>Seconds waited for the party at the current leg; a hold's pause left.</summary>
		private float raidTimer;

		/// <summary>The (unsampled) point the last accepted request was for, and whether there is one.</summary>
		private Vector3 raidRequested;

		private bool raidHasRequest;

		/// <summary>True once the order's goal is reached: the march's end, the retreat's start, the flight's destination.</summary>
		private bool raidReachedGoal;

		/// <summary>The raid order this NPC carries out; <c>None</c> for its archetype's own behaviour.</summary>
		public RaidOrder RaidOrder => raidOrder;

		/// <summary>
		/// True once the order's goal is reached: for a march, its end (the order is <c>Hold</c> from
		/// then on); for a retreat or a flight, its destination. False with no order and for a captive.
		/// </summary>
		public bool HasReachedRaidGoal
		{
			get
			{
				switch (raidOrder)
				{
					case RaidOrder.Hold:
					case RaidOrder.Retreat:
					case RaidOrder.Flee:
						return raidReachedGoal;
					default:
						return false;
				}
			}
		}

		/// <summary>
		/// Marches along <paramref name="route"/> to <paramref name="end"/> in a loose column with its pack
		/// (<see cref="Group"/>), fighting the enemies it meets and resuming the route after each fight, then holds the ground
		/// within <paramref name="holdRadius"/> of <paramref name="end"/> (wandering it, fighting there, chasing no further than
		/// <see cref="RaidOrderRules.HoldChaseMarginMetres"/> past it). Ignored for a brain that is not running (a corpse).
		/// </summary>
		/// <param name="route">The route's points in walking order (<see cref="RaidRoute.TryBuild"/>); copied. <paramref name="end"/> is appended when it is not the last.</param>
		/// <param name="end">The centre of the ground to hold.</param>
		/// <param name="holdRadius">The held ground's radius, metres.</param>
		public void BeginMarch(IReadOnlyList<Vector3> route, Vector3 end, float holdRadius)
		{
			if (!IsRunning || Character == null)
			{
				return;
			}
			CopyRaidRoute(route);
			if (raidRoute.Count == 0 || RaidOrderRules.FlatSqr(raidRoute[raidRoute.Count - 1], end) > 1f)
			{
				raidRoute.Add(end);
			}
			raidEnd = end;
			raidHoldRadius = Mathf.Max(1f, holdRadius);
			raidMarchStart = Character.Transform.position;
			raidLeg = 0;
			raidSlot = ColumnSlot();
			ResetRaidProgress();
			SetRaidOrder(RaidOrder.March);
			EnterRaidState();
		}

		/// <summary>
		/// Walks <paramref name="route"/> backwards (a march's route: back to where the march started) from the point nearest
		/// it, at a run, sweeping for nobody but fighting what attacks it (breaking off after
		/// <see cref="RaidOrderRules.RetreatChaseMetres"/>). Stands at the route's first point once there
		/// (<see cref="HasReachedRaidGoal"/>). Leaves any fight it is in. Ignored for a brain that is not running.
		/// </summary>
		/// <param name="route">The route, in the order it was marched; copied. Empty: it has arrived where it stands.</param>
		public void BeginRetreat(IReadOnlyList<Vector3> route)
		{
			if (!IsRunning || Character == null)
			{
				return;
			}
			CopyRaidRoute(route);
			ResetRaidProgress();
			raidLeg = RaidOrderRules.NearestIndex(raidRoute, Character.Transform.position);
			AggressionState?.Clear();
			SetRaidOrder(RaidOrder.Retreat);
			EnterRaidState();
		}

		/// <summary>
		/// Runs to <paramref name="destination"/> and stands there (<see cref="HasReachedRaidGoal"/>): never fights, never
		/// sweeps, answers no hit, pack alert or taunt. Off its ward and its pack. Ignored for a brain that is not running.
		/// </summary>
		/// <param name="destination">Where to run.</param>
		public void BeginFlee(Vector3 destination)
		{
			if (!IsRunning || Character == null)
			{
				return;
			}
			LeaveRaidTies();
			raidFleeGoal = destination;
			ResetRaidProgress();
			HaltMovement();
			SetRaidOrder(RaidOrder.Flee);
			EnterRaidState();
		}

		/// <summary>
		/// Stands bound where it is: no movement, no fight, no sweep, answers no hit; no NPC's sweep picks it
		/// (<see cref="BaseAIState.SweepForEnemies"/>). It can still be killed. Off its ward and its pack. Ignored for a brain
		/// that is not running.
		/// </summary>
		public void BeginCaptive()
		{
			if (!IsRunning || Character == null)
			{
				return;
			}
			LeaveRaidTies();
			ResetRaidProgress();
			SetRaidOrder(RaidOrder.Captive);
			EnterRaidState();
		}

		/// <summary>
		/// Ends the order: the NPC is its archetype's again, at home where it stands (so nothing walks it back to its muster
		/// point), at its normal LOD. A fight under way goes on; otherwise it idles.
		/// </summary>
		public void ClearRaidOrder()
		{
			if (raidOrder == RaidOrder.None)
			{
				return;
			}
			SetRaidOrder(RaidOrder.None);
			ResetRaidProgress();
			raidRoute?.Clear();
			if (Character != null && Character.Transform != null)
			{
				Home = Character.Transform.position;
			}
			if (IsRunning && !IsInCombatState)
			{
				Resume();
				TransitionToIdleState();
			}
		}

		/// <summary>Forgets the order and its data without any transition: the pool reset, and every new life (<see cref="AIBrainHost.Prepare"/>).</summary>
		internal void ResetRaidOrderForPool()
		{
			SetRaidOrder(RaidOrder.None);
			ResetRaidProgress();
			raidRoute?.Clear();
			raidLeg = 0;
			raidSlot = 0;
			raidEnd = Vector3.zero;
			raidHoldRadius = 0f;
			raidFleeGoal = Vector3.zero;
			raidMarchStart = Vector3.zero;
		}

		private void SetRaidOrder(RaidOrder order)
		{
			RaidOrder previous = raidOrder;
			raidOrder = order;
			// The LOD floor is the bands in the brain's row: only a change between none and some moves them.
			if ((previous == RaidOrder.None) != (order == RaidOrder.None))
			{
				Host?.NoteRaidOrderChanged(this);
			}
		}

		private void ResetRaidProgress()
		{
			raidLegFailures = 0;
			raidTimer = 0f;
			raidHasRequest = false;
			raidReachedGoal = false;
		}

		private void CopyRaidRoute(IReadOnlyList<Vector3> route)
		{
			int count = route != null ? route.Count : 0;
			raidRoute ??= new List<Vector3>(Mathf.Max(8, count + 1));
			raidRoute.Clear();
			for (int i = 0; i < count; i++)
			{
				raidRoute.Add(route[i]);
			}
		}

		/// <summary>A captive or a fugitive belongs to no town watch, pack or patrol any more.</summary>
		private void LeaveRaidTies()
		{
			LeaveWard();
			LeavePack();
			LeaveFormation();
		}

		/// <summary>Into the order's state, or through its Enter again when it is already the current one (a new order of the same kind).</summary>
		private void EnterRaidState()
		{
			RaidAIState state = RaidStates.For(raidOrder);
			if (state == null)
			{
				return;
			}
			if (ReferenceEquals(CurrentState, state))
			{
				state.Enter(this);
				return;
			}
			ChangeState(state);
		}

		/// <summary>
		/// The state a transition really goes to under the order (see the class remarks): <paramref name="newState"/> itself,
		/// or the order's own raid state in place of a calm one.
		/// </summary>
		private BaseAIState ResolveRaidTransition(BaseAIState newState)
		{
			bool isRaidState = newState is RaidAIState;
			bool isCombatState = newState is BaseAttackingState || newState.KeepsCombatTarget;
			if (RaidOrderRules.KeepsTransition(raidOrder, isRaidState, isCombatState))
			{
				return newState;
			}
			RaidAIState own = RaidStates.For(raidOrder);
			return own != null ? own : newState;
		}

		/// <summary>The marching file: its place in its pack when it has one, else drawn from its identity.</summary>
		private int ColumnSlot()
		{
			NPCGroup group = Group;
			if (group != null)
			{
				IReadOnlyList<NPCGroupMember> members = group.Members;
				for (int i = 0; i < members.Count; i++)
				{
					if (ReferenceEquals(members[i].Controller, this))
					{
						return i;
					}
				}
			}
			return (int)(IdentityKey % (uint)RaidOrderRules.ColumnFiles);
		}

		/// <summary>
		/// The order's chase rule, in place of the leash for a brain with an order: a fight carried too far from its anchor
		/// is broken off back to the errand. No warp, no heal, no evade.
		/// </summary>
		private void CheckRaidLeash(float deltaTime)
		{
			if (!IsInCombatState || Character == null)
			{
				return;
			}
			Timers.NextLeash -= deltaTime;
			if (Timers.NextLeash > 0f)
			{
				return;
			}
			Timers.NextLeash = RaidOrderRules.ChaseCheckSeconds;

			float range = RaidOrderRules.ChaseRange(raidOrder, raidHoldRadius);
			if (float.IsPositiveInfinity(range))
			{
				return;
			}
			Vector3 anchor = raidOrder == RaidOrder.Hold ? raidEnd : Home;
			if (RaidOrderRules.FlatSqr(anchor, Character.Transform.position) <= range * range)
			{
				return;
			}
			AggressionState?.Clear();
			EnterRaidState();
		}

		/// <summary>
		/// The enemy sweep of a march or a hold at a tier whose pipeline has none (Nearby): the same sweep, on the state's
		/// clock. At Active the pipeline's sweep phase runs it already.
		/// </summary>
		/// <returns>True when the sweep started a fight (the state is no longer the raid state).</returns>
		private bool RaidSweep(float elapsed, RaidAIState state)
		{
			if (currentLodTier != AILodTier.Active)
			{
				SweepForEnemies(elapsed);
			}
			return !ReferenceEquals(CurrentState, state);
		}

		/// <summary>Asks for a path to <paramref name="target"/>, remembering what it asked for; counts a refusal.</summary>
		private bool RequestRaidMove(Vector3 target, float sampleRadius)
		{
			if (TryMoveTo(target, throttle: false, sampleRadius: sampleRadius) == AIMovementResult.Failed)
			{
				raidLegFailures++;
				return false;
			}
			raidRequested = target;
			raidHasRequest = true;
			return true;
		}

		/// <summary>True when no request stands for <paramref name="target"/> (a fight or a wait replaced it).</summary>
		private bool NeedsRaidRequest(Vector3 target)
		{
			return !raidHasRequest || RaidOrderRules.FlatSqr(raidRequested, target) > 1f;
		}

		private void StandStill()
		{
			if (AgentIsUsable() && Navigator.HasPath)
			{
				ClearPath();
			}
			raidHasRequest = false;
		}

		// --- March ---------------------------------------------------------------------------------------------

		private Vector3 RaidLegTarget()
		{
			Vector3 previous = raidLeg > 0 ? raidRoute[raidLeg - 1] : raidMarchStart;
			return RaidOrderRules.FileTarget(previous, raidRoute[raidLeg], raidSlot, raidLeg == raidRoute.Count - 1);
		}

		/// <summary>The route point the slowest of its marching packmates walks toward (fighters and the dead left out).</summary>
		private int SlowestMarchLeg()
		{
			int slowest = raidLeg;
			NPCGroup group = Group;
			if (group == null)
			{
				return slowest;
			}
			IReadOnlyList<NPCGroupMember> members = group.Members;
			for (int i = 0; i < members.Count; i++)
			{
				AIController member = members[i].Controller;
				if (member == null || ReferenceEquals(member, this) || member.raidOrder != RaidOrder.March || !member.IsRunning || member.IsInCombatState)
				{
					continue;
				}
				if (member.raidLeg < slowest)
				{
					slowest = member.raidLeg;
				}
			}
			return slowest;
		}

		internal void EnterRaidMarch()
		{
			Resume();
			raidHasRequest = false;
			if (raidRoute == null || raidRoute.Count == 0)
			{
				ArriveAtRaidEnd();
				return;
			}
			// After a fight: on from the route point nearest it, not back to the one it left.
			raidLeg = RaidOrderRules.ResumeIndex(raidRoute, raidLeg, Character.Transform.position);
			RequestRaidMove(RaidLegTarget(), 3f);
		}

		internal void UpdateRaidMarch(float deltaTime)
		{
			if (Character == null)
			{
				return;
			}
			RaidAIState state = RaidStates.For(RaidOrder.March);
			Vector3 position = Character.Transform.position;
			// Home walks with it: a fight is anchored where it began (the chase rule), and no leash pulls it back to the muster.
			Home = position;
			if (RaidSweep(deltaTime, state))
			{
				return;
			}
			if (raidRoute == null || raidLeg >= raidRoute.Count)
			{
				ArriveAtRaidEnd();
				return;
			}

			if (RaidOrderRules.WaitsForParty(raidLeg, SlowestMarchLeg(), raidTimer))
			{
				raidTimer += deltaTime;
				StandStill();
				return;
			}

			Vector3 target = RaidLegTarget();
			float arrival = RaidOrderRules.WaypointArrivalMetres;
			if (RaidOrderRules.FlatSqr(position, target) <= arrival * arrival)
			{
				AdvanceRaidLeg();
				return;
			}

			switch (GetMovementProgress(deltaTime))
			{
				case AIMovementProgress.Arrived:
					AdvanceRaidLeg();
					return;
				case AIMovementProgress.Stuck:
					TryRecoverFromStuck(target);
					return;
				case AIMovementProgress.Idle:
					if (!RequestRaidMove(target, 3f) && raidLegFailures >= RaidOrderRules.MaxLegFailures)
					{
						AdvanceRaidLeg();
					}
					return;
				default:
					if (NeedsRaidRequest(target))
					{
						RequestRaidMove(target, 3f);
					}
					return;
			}
		}

		private void AdvanceRaidLeg()
		{
			raidLeg++;
			raidLegFailures = 0;
			raidTimer = 0f;
			raidHasRequest = false;
			if (raidLeg >= raidRoute.Count)
			{
				ArriveAtRaidEnd();
				return;
			}
			RequestRaidMove(RaidLegTarget(), 3f);
		}

		private void ArriveAtRaidEnd()
		{
			raidReachedGoal = true;
			Home = raidEnd;
			SetRaidOrder(RaidOrder.Hold);
			EnterRaidState();
		}

		// --- Hold ----------------------------------------------------------------------------------------------

		internal void EnterRaidHold()
		{
			Resume();
			Home = raidEnd;
			PickRaidHoldPoint();
		}

		internal void UpdateRaidHold(float deltaTime)
		{
			if (Character == null)
			{
				return;
			}
			Home = raidEnd;
			if (RaidSweep(deltaTime, RaidStates.For(RaidOrder.Hold)))
			{
				return;
			}
			switch (GetMovementProgress(deltaTime))
			{
				case AIMovementProgress.Stuck:
					ClearPath();
					PickRaidHoldPoint();
					return;
				case AIMovementProgress.Arrived:
				case AIMovementProgress.Idle:
					// Back inside at once when a fight left it outside; otherwise a pause, then another spot.
					float outside = raidHoldRadius + 2f;
					raidTimer -= deltaTime;
					if (raidTimer <= 0f || RaidOrderRules.FlatSqr(Character.Transform.position, raidEnd) > outside * outside)
					{
						PickRaidHoldPoint();
					}
					return;
			}
		}

		private void PickRaidHoldPoint()
		{
			DeterministicRNG rng = NpcRNG ?? DeterministicRNG.Shared;
			raidTimer = rng.Range(RaidOrderRules.HoldPauseMinSeconds, RaidOrderRules.HoldPauseMaxSeconds);
			Vector3 point = AIRandom.PointWithinRadius(NpcRNG, raidEnd, raidHoldRadius * RaidOrderRules.HoldWanderFraction);
			if (!RequestRaidMove(point, 3f))
			{
				RequestRaidMove(raidEnd, 6f);
			}
		}

		// --- Retreat -------------------------------------------------------------------------------------------

		internal void EnterRaidRetreat()
		{
			Resume();
			raidHasRequest = false;
			if (HasNavigator)
			{
				Navigator.Speed = RunSpeed;
			}
			if (raidReachedGoal || raidRoute == null || raidRoute.Count == 0)
			{
				raidReachedGoal = true;
				StandStill();
				return;
			}
			raidLeg = RaidOrderRules.ResumeIndexBackward(raidRoute, raidLeg, Character.Transform.position);
			RequestRaidMove(raidRoute[raidLeg], 3f);
		}

		internal void UpdateRaidRetreat(float deltaTime)
		{
			if (Character == null)
			{
				return;
			}
			Vector3 position = Character.Transform.position;
			Home = position;
			if (raidReachedGoal || raidRoute == null || raidRoute.Count == 0)
			{
				raidReachedGoal = true;
				return;
			}

			Vector3 target = raidRoute[raidLeg];
			float arrival = raidLeg == 0 ? RaidOrderRules.GoalArrivalMetres : RaidOrderRules.WaypointArrivalMetres;
			AIMovementProgress progress = GetMovementProgress(deltaTime);
			if (RaidOrderRules.FlatSqr(position, target) <= arrival * arrival || progress == AIMovementProgress.Arrived ||
				(progress == AIMovementProgress.Idle && raidLegFailures >= RaidOrderRules.MaxLegFailures))
			{
				if (raidLeg == 0)
				{
					raidReachedGoal = true;
					StandStill();
					return;
				}
				raidLeg--;
				raidLegFailures = 0;
				RequestRaidMove(raidRoute[raidLeg], 3f);
				return;
			}
			switch (progress)
			{
				case AIMovementProgress.Stuck:
					TryRecoverFromStuck(target);
					return;
				case AIMovementProgress.Idle:
					RequestRaidMove(target, 3f);
					return;
				default:
					if (NeedsRaidRequest(target))
					{
						RequestRaidMove(target, 3f);
					}
					return;
			}
		}

		// --- Flee ----------------------------------------------------------------------------------------------

		internal void EnterRaidFlee()
		{
			Resume();
			raidHasRequest = false;
			if (HasNavigator)
			{
				Navigator.Speed = RunSpeed;
			}
			if (!raidReachedGoal)
			{
				RequestRaidFlight();
			}
		}

		internal void UpdateRaidFlee(float deltaTime)
		{
			if (Character == null || raidReachedGoal)
			{
				return;
			}
			float arrival = RaidOrderRules.GoalArrivalMetres;
			AIMovementProgress progress = GetMovementProgress(deltaTime);
			if (RaidOrderRules.FlatSqr(Character.Transform.position, raidFleeGoal) <= arrival * arrival ||
				progress == AIMovementProgress.Arrived ||
				raidLegFailures >= RaidOrderRules.MaxLegFailures)
			{
				// There, or as near as it can get: it stands, and whoever sent it decides the rest.
				raidReachedGoal = true;
				StandStill();
				return;
			}
			switch (progress)
			{
				case AIMovementProgress.Stuck:
					TryRecoverFromStuck(raidFleeGoal);
					return;
				case AIMovementProgress.Idle:
					RequestRaidFlight();
					return;
			}
		}

		/// <summary>Runs for the goal, or, when it cannot be pathed to, a stretch toward it.</summary>
		private void RequestRaidFlight()
		{
			if (RequestRaidMove(raidFleeGoal, 4f))
			{
				return;
			}
			Vector3 position = Character.Transform.position;
			Vector3 toward = raidFleeGoal - position;
			toward.y = 0f;
			float distance = toward.magnitude;
			if (distance > 0.01f)
			{
				RequestRaidMove(position + toward * (Mathf.Min(30f, distance) / distance), 8f);
			}
		}

		// --- Captive -------------------------------------------------------------------------------------------

		internal void EnterRaidCaptive()
		{
			// Bound where it stands: no path, no target, no grudge.
			HaltMovement();
			raidHasRequest = false;
		}

		internal void UpdateRaidCaptive(float deltaTime)
		{
			// Nothing to do; a stray path (a shove, a nudge) is dropped.
			if (AgentIsUsable() && Navigator.HasPath)
			{
				ClearPath();
				Stop();
			}
		}
	}
}
