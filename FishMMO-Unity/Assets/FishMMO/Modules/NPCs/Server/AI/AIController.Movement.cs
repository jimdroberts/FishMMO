using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.AI;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Navigation half of <see cref="AIController"/>: destination requests that actually verify
	/// they landed, an arrival test that is not fooled by a missing path, and stuck detection with
	/// escalating recovery.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Every AI state previously drove the NavMeshAgent with the same three-line pattern:
	/// <c>NavMesh.SamplePosition</c>, <c>SetDestination</c>, and then
	/// <c>!pathPending &amp;&amp; remainingDistance &lt; 1</c> to decide it had arrived. All three
	/// steps have failure modes that the pattern silently swallows:
	/// </para>
	/// <list type="bullet">
	///   <item>
	///     <c>SamplePosition</c> returns false when the sampled point has no NavMesh near it, and
	///     the caller then simply did not move — with no retry and no fallback.
	///   </item>
	///   <item>
	///     An unreachable destination does not fail. Unity returns a <em>partial</em> path to the
	///     closest reachable point, so the agent walks to the near side of the obstacle and stops.
	///   </item>
	///   <item>
	///     <c>remainingDistance</c> is 0 when there is no path at all, and <c>pathPending</c> is
	///     false at the same moment — so "no path" and "arrived" are indistinguishable. A patrol
	///     whose first waypoint failed to sample cycled through every waypoint once per tick
	///     without walking anywhere.
	///   </item>
	/// </list>
	/// <para>
	/// These helpers collapse that pattern into calls that report what actually happened.
	/// </para>
	/// </remarks>
	public partial class AIController
	{
		/// <summary>
		/// Distance from the destination at which an NPC counts as arrived, in world units.
		/// </summary>
		public const float ARRIVAL_TOLERANCE = 1.0f;

		/// <summary>
		/// How far from the requested point the NavMesh may be sampled on the first attempt.
		/// </summary>
		private const float SAMPLE_RADIUS = 2.0f;

		/// <summary>
		/// Multiplier applied to the sample radius on each retry.
		/// </summary>
		private const float SAMPLE_RADIUS_GROWTH = 4.0f;

		/// <summary>
		/// How many times to widen the sample radius before giving up on a destination.
		/// </summary>
		private const int SAMPLE_ATTEMPTS = 3;

		/// <summary>
		/// Speed below which an agent that is supposed to be moving counts as not moving.
		/// </summary>
		public const float STUCK_SPEED_THRESHOLD = 0.05f;

		/// <summary>
		/// Seconds of no progress before the NPC is considered stuck.
		/// </summary>
		[Header("Navigation Recovery")]
		[Tooltip("Seconds of no movement, while trying to move, before the NPC is considered stuck.")]
		public float StuckTimeout = 2.5f;

		/// <summary>
		/// Seconds of continued no progress after the first recovery attempt before the NPC is
		/// teleported to its destination. 0 disables teleport recovery.
		/// </summary>
		[Tooltip("Seconds stuck before the NPC is warped free. 0 = never warp.")]
		public float StuckWarpTimeout = 8.0f;

		/// <summary>
		/// True when the last accepted destination request produced only a partial path.
		/// </summary>
		/// <remarks>
		/// <para>
		/// Consumed by <see cref="GetMovementProgress"/>: an agent that has run out of a partial
		/// path has stopped somewhere it was not asked to go, which is a stuck condition rather
		/// than an arrival.
		/// </para>
		/// <para>
		/// A request still being searched when it was made (always, on the batched movement system,
		/// whose searches run on the tick) is judged the first time this is read after its search ends,
		/// so a state that reads it on a later tick sees the verdict rather than a standing false.
		/// </para>
		/// </remarks>
		public bool LastPathWasPartial
		{
			get
			{
				ref BrainMovement move = ref MoveData;
				if (move.AwaitingPathVerdict != 0 && HasNavigator && Navigator.IsUsable && !Navigator.PathPending)
				{
					move.AwaitingPathVerdict = 0;
					move.LastPathPartial = Navigator.HasPath && Navigator.PathStatus == NavMeshPathStatus.PathPartial ? (byte)1 : (byte)0;
				}
				return move.LastPathPartial != 0;
			}
			private set
			{
				ref BrainMovement move = ref MoveData;
				move.LastPathPartial = value ? (byte)1 : (byte)0;
				move.AwaitingPathVerdict = 0;
			}
		}

		/// <summary>
		/// Whether shut doors do not stop it: a town's own people open them, and raiders break in. Everything else stays on its
		/// side (<see cref="ShutDoors"/>).
		/// </summary>
		public bool PassesDoors => (Ward != null && !IsCharmed) || raidOrder != RaidOrder.None;

		/// <summary>Whether a shut door stands between it and a character: neither can be seen or struck by the other.</summary>
		public bool IsShutOffFrom(ICharacter other) => other != null && other.Transform != null &&
			ShutDoors.Between(PhysicsScene, AimOrigin, AIAimSolver.ResolveAimPoint(other.Transform.position, other.Collider, AIAimPoint.Center));

		/// <summary>
		/// Resets the navigation recovery state. Called from <see cref="AIController.ResetForPool"/>.
		/// </summary>
		private void ResetMovementState()
		{
			MoveData.StuckTimer = 0f;
			MoveData.StuckRecoveryAttempts = 0;
			RequestedDestination = Vector3.zero;
			LastPathWasPartial = false;
			measuredTickSpeedSqr = 0f;
		}

		/// <summary>The name of the NavMesh area the bake gives water too deep to wade (SceneNavMeshBaker).</summary>
		public const string DeepWaterAreaName = "Deep Water";

		private static int deepWaterArea = -2;

		/// <summary>The deep-water NavMesh area's index; -1 when the project has none.</summary>
		public static int DeepWaterArea => deepWaterArea != -2 ? deepWaterArea : (deepWaterArea = NavMesh.GetAreaFromName(DeepWaterAreaName));

		/// <summary>The name of the NavMesh area the bake gives molten lava (swimmable only by the fire-immune).</summary>
		public const string LavaAreaName = "Lava";

		private static int lavaArea = -2;

		/// <summary>The lava NavMesh area's index; -1 when the project has none.</summary>
		public static int LavaArea => lavaArea != -2 ? lavaArea : (lavaArea = NavMesh.GetAreaFromName(LavaAreaName));

		/// <summary>Every NavMesh area but deep water and lava: where an NPC that can swim in neither may go.</summary>
		public static int LandAreas
		{
			get
			{
				int mask = NavMesh.AllAreas;
				if (DeepWaterArea >= 0)
				{
					mask &= ~(1 << DeepWaterArea);
				}
				if (LavaArea >= 0)
				{
					mask &= ~(1 << LavaArea);
				}
				return mask;
			}
		}

		/// <summary>
		/// Places a world position onto the NavMesh, widening the search until it lands or the
		/// attempts run out.
		/// </summary>
		/// <remarks>
		/// A single fixed-radius sample is the difference between "the NPC walks to a slightly
		/// different spot" and "the NPC does not move at all", and the old call sites all took the
		/// second outcome silently.
		/// </remarks>
		/// <param name="position">The desired world position.</param>
		/// <param name="result">The nearest position actually on the NavMesh.</param>
		/// <param name="initialRadius">Radius for the first attempt.</param>
		/// <returns>True if a NavMesh position was found.</returns>
		/// <param name="areaMask">
		/// The areas to sample; land only (<see cref="LandAreas"/>) when 0, so nothing is put on a sea floor. Not -1 for
		/// that: -1 is <see cref="NavMesh.AllAreas"/>, which a swimmer immune to lava really does walk.
		/// </param>
		public static bool TrySampleNavMesh(Vector3 position, out Vector3 result, float initialRadius = SAMPLE_RADIUS, int areaMask = 0)
		{
			float radius = initialRadius > 0f ? initialRadius : SAMPLE_RADIUS;
			int mask = areaMask == 0 ? LandAreas : areaMask;

			for (int attempt = 0; attempt < SAMPLE_ATTEMPTS; ++attempt)
			{
				if (NavMesh.SamplePosition(position, out NavMeshHit hit, radius, mask))
				{
					result = hit.position;
					return true;
				}
				radius *= SAMPLE_RADIUS_GROWTH;
			}

			result = position;
			return false;
		}

		/// <summary>Whether a throttled <see cref="TryMoveTo"/> would be taken now: <see cref="RepathInterval"/> has passed since the last.</summary>
		public bool MayRepath => Timers.RepathCooldown <= 0f;

		/// <summary>
		/// The box this NPC may not leave, or null for one that goes where its path leads: one too large for the doors of the
		/// room it stands in, which its path knows nothing of (<see cref="Spawner.NPCSpawnableSettings.StaysIn"/>). Set for each life by
		/// <see cref="AIBrainHost.Prepare"/>.
		/// </summary>
		public Bounds? StaysIn { get; internal set; }

		/// <summary>Brings a destination into <see cref="StaysIn"/>. True when it was outside.</summary>
		private bool KeepIn(ref Vector3 destination)
		{
			if (!StaysIn.HasValue)
			{
				return false;
			}
			Vector3 within = StaysIn.Value.ClosestPoint(destination);
			bool outside = (within - destination).sqrMagnitude > ARRIVAL_TOLERANCE * ARRIVAL_TOLERANCE;
			destination = within;
			return outside;
		}

		/// <summary>
		/// Asks the agent to move to a world position, reporting whether the path actually reaches it.
		/// </summary>
		/// <param name="destination">Desired world position.</param>
		/// <param name="throttle">
		/// True to respect <see cref="RepathInterval"/>. Use for ongoing movement toward something
		/// that moves; pass false for one-shot destinations such as a waypoint or a spawn point,
		/// where a silently dropped request means the NPC never sets off at all.
		/// </param>
		/// <param name="sampleRadius">Initial NavMesh sample radius.</param>
		/// <returns>What happened.</returns>
		public AIMovementResult TryMoveTo(Vector3 destination, bool throttle = true, float sampleRadius = SAMPLE_RADIUS)
		{
			if (!AgentIsUsable())
			{
				return AIMovementResult.Failed;
			}

			if (throttle && Timers.RepathCooldown > 0f)
			{
				return AIMovementResult.Throttled;
			}

			bool beyond = KeepIn(ref destination);

			// Onto the areas this agent may walk: a swimmer chasing into the water is given a point on the sea floor.
			if (!TrySampleNavMesh(destination, out Vector3 sampled, sampleRadius, Navigator.AreaMask))
			{
				return AIMovementResult.Failed;
			}

			if (!Navigator.SetDestination(sampled))
			{
				return AIMovementResult.Failed;
			}

			Timers.RepathCooldown = RepathInterval;
			RequestedDestination = sampled;
			Navigator.IsStopped = false;

			/* pathStatus is only meaningful once the path is computed. SetDestination usually
			 * resolves synchronously for short paths and defers for long ones, so a Pending result
			 * here is not an error — GetMovementProgress re-checks it every tick. */
			if (beyond || !Navigator.PathPending && Navigator.PathStatus == NavMeshPathStatus.PathPartial)
			{
				// Out of the room it is kept in is out of reach, as the far side of a gap is.
				LastPathWasPartial = true;
				return AIMovementResult.Partial;
			}

			LastPathWasPartial = false;
			// Still searching: judged when its search ends (LastPathWasPartial).
			MoveData.AwaitingPathVerdict = Navigator.PathPending ? (byte)1 : (byte)0;
			return AIMovementResult.Complete;
		}

		/// <summary>
		/// True when the agent has arrived at its destination.
		/// </summary>
		/// <remarks>
		/// Requires an actual path to exist. Without that check, an agent whose destination never
		/// took reports <c>remainingDistance == 0</c> and <c>pathPending == false</c> — which the
		/// naive test reads as "arrived" on the very first tick.
		/// </remarks>
		/// <param name="tolerance">Distance from the destination that counts as arrived.</param>
		/// <returns>True if arrived.</returns>
		public bool HasArrived(float tolerance = ARRIVAL_TOLERANCE)
		{
			if (!AgentIsUsable() || Navigator.PathPending)
			{
				return false;
			}

			// No path means the NPC never set off; that is not arrival.
			if (!Navigator.HasPath && Navigator.RemainingDistance <= 0f)
			{
				return false;
			}

			// A partial path ends short of where the NPC was asked to go.
			if (Navigator.PathStatus != NavMeshPathStatus.PathComplete)
			{
				return false;
			}

			return Navigator.RemainingDistance <= Mathf.Max(tolerance, Navigator.StoppingDistance);
		}

		/// <summary>
		/// Classifies how the agent is doing against its destination, and accumulates the stuck timer.
		/// </summary>
		/// <remarks>
		/// Call once per AI tick from a state that is trying to move. States that are deliberately
		/// standing still must not call it, or a stationary NPC would be reported stuck.
		/// </remarks>
		/// <param name="deltaTime">Seconds since the previous AI tick.</param>
		/// <param name="tolerance">Arrival tolerance.</param>
		/// <returns>The current progress classification.</returns>
		public AIMovementProgress GetMovementProgress(float deltaTime, float tolerance = ARRIVAL_TOLERANCE)
		{
			if (!AgentIsUsable() || Navigator.IsStopped)
			{
				MoveData.StuckTimer = 0f;
				return AIMovementProgress.Idle;
			}

			if (Navigator.PathPending)
			{
				return AIMovementProgress.Computing;
			}

			if (HasArrived(tolerance))
			{
				MoveData.StuckTimer = 0f;
				MoveData.StuckRecoveryAttempts = 0;
				return AIMovementProgress.Arrived;
			}

			if (!Navigator.HasPath)
			{
				MoveData.StuckTimer = 0f;
				return AIMovementProgress.Idle;
			}

			/* Wanting to move but not moving. desiredVelocity is what the agent would like to do;
			 * measuredTickSpeedSqr is how fast the transform actually went last tick. The agent's own
			 * velocity is not the second half of that comparison any more: with crowd avoidance off
			 * and no physics on an NPC, nothing ever blocks the simulated velocity, so it reported
			 * "moving" for an NPC whose every step the NavMesh projection clamped back to the same
			 * point (a separation push into a mesh edge, a mesh that changed under it). The applied
			 * displacement is what an observer sees, so it is what counts. */
			bool wantsToMove = Navigator.DesiredVelocity.sqrMagnitude > (STUCK_SPEED_THRESHOLD * STUCK_SPEED_THRESHOLD);
			bool isMoving = measuredTickSpeedSqr > (STUCK_SPEED_THRESHOLD * STUCK_SPEED_THRESHOLD);

			// A partial path that has been walked out is also stuck: the agent stopped somewhere
			// it was not sent, and standing there produces neither movement nor arrival.
			bool strandedOnPartialPath = Navigator.PathStatus == NavMeshPathStatus.PathPartial &&
										 Navigator.RemainingDistance <= Mathf.Max(tolerance, Navigator.StoppingDistance);

			if ((wantsToMove && !isMoving) || strandedOnPartialPath || Navigator.HeldByDoor)
			{
				MoveData.StuckTimer += deltaTime;
				if (StuckTimeout > 0f && MoveData.StuckTimer >= StuckTimeout)
				{
					return AIMovementProgress.Stuck;
				}
			}
			else
			{
				MoveData.StuckTimer = 0f;
				MoveData.StuckRecoveryAttempts = 0;
			}

			return AIMovementProgress.Moving;
		}

		/// <summary>
		/// Attempts to free a stuck NPC, escalating with each call within the same episode.
		/// </summary>
		/// <remarks>
		/// <para>
		/// First a nudge: re-sample the destination from a wider radius and repath, which clears
		/// the common case of two agents wedged against each other or a destination that sampled
		/// onto the wrong side of a wall. Then, once <see cref="StuckWarpTimeout"/> has elapsed,
		/// a warp — the only remedy for genuinely unreachable geometry.
		/// </para>
		/// <para>
		/// Warping is a last resort rather than the first move on purpose: it is visible to
		/// players, so an NPC should be seen to try to walk before it blinks.
		/// </para>
		/// </remarks>
		/// <param name="fallback">
		/// Where to go if the original destination cannot be recovered — a pet's owner, an NPC's
		/// home. Pass the NPC's own position to mean "just get unstuck where you are".
		/// </param>
		/// <returns>True if a recovery action was taken.</returns>
		public bool TryRecoverFromStuck(Vector3 fallback)
		{
			if (!AgentIsUsable())
			{
				return false;
			}

			MoveData.StuckRecoveryAttempts++;

			// Escalate to a warp only after the NPC has visibly failed to walk out of it. Never past a shut door, except home:
			// what the door shut out of its own room has no other way back.
			bool shouldWarp = StuckWarpTimeout > 0f && MoveData.StuckTimer >= StuckWarpTimeout &&
				(!Navigator.HeldByDoor || (RequestedDestination - Home).sqrMagnitude < 4f);

			if (shouldWarp)
			{
				Vector3 warpTarget = RequestedDestination != Vector3.zero ? RequestedDestination : fallback;
				if (TrySampleNavMesh(warpTarget, out Vector3 sampled, SAMPLE_RADIUS * SAMPLE_RADIUS_GROWTH) &&
					Navigator.Warp(sampled))
				{
					SyncTransformToAgent();
					MoveData.StuckTimer = 0f;
					MoveData.StuckRecoveryAttempts = 0;
					LastPathWasPartial = false;
					return true;
				}
			}

			// Nudge: clear the current path and repath from a wider sample.
			Timers.RepathCooldown = 0f;
			Navigator.ResetPath();

			Vector3 retryTarget = MoveData.StuckRecoveryAttempts > 1 ? fallback : RequestedDestination;
			if (retryTarget == Vector3.zero)
			{
				retryTarget = fallback;
			}

			AIMovementResult result = TryMoveTo(retryTarget, throttle: false, sampleRadius: SAMPLE_RADIUS * SAMPLE_RADIUS_GROWTH);

			// Give the nudge time to take effect before the timer trips again.
			MoveData.StuckTimer = 0f;

			return result != AIMovementResult.Failed;
		}

		/// <summary>
		/// Places the agent at a world position, using <see cref="INpcNavigator.Warp"/> so the
		/// agent's internal NavMesh position is updated rather than only its transform.
		/// </summary>
		/// <remarks>
		/// Required for object pooling. A recycled NPC is reactivated at a new position, and
		/// assigning <c>transform.position</c> alone leaves the agent believing it is still where
		/// the previous occupant died — it then either refuses to path or walks back toward the
		/// old location.
		/// </remarks>
		/// <param name="position">The world position to place the agent at.</param>
		/// <returns>True if the agent was placed on the NavMesh.</returns>
		public bool WarpTo(Vector3 position)
		{
			// A parked agent is switched off: moved like that, the body would go without it and never be put on the ground.
			if (agentParked)
			{
				WakeAgent();
			}

			if (!HasNavigator || !Navigator.IsActiveAndEnabled)
			{
				Character.Transform.position = position;
				return false;
			}

			if (TrySampleNavMesh(position, out Vector3 sampled) && Navigator.Warp(sampled))
			{
				SyncTransformToAgent();
				ResetMovementState();
				return true;
			}

			// Off-mesh spawn point: place the transform and let the agent recover on its own.
			Character.Transform.position = position;
			ResetMovementState();
			return false;
		}

		/// <summary>
		/// Copies the agent's simulated position onto the transform after a warp.
		/// </summary>
		/// <remarks>
		/// The transform is no longer driven by the agent (<c>updatePosition</c> is off, see
		/// <see cref="StepAgent"/>), so a warp that re-seats the simulation must be mirrored here
		/// or the NetworkTransform keeps sending the old spot until the next tick's step.
		/// </remarks>
		private void SyncTransformToAgent()
		{
			if (HasNavigator && Navigator.IsActiveAndEnabled && Navigator.IsOnNavMesh)
			{
				// On the real ground under the agent, as every tick step puts it (NpcGround).
				Character.Transform.position = NpcGround.Settle(PhysicsScene, Navigator.NextPosition);
			}
		}

		/// <summary>
		/// Clears the agent's path without moving it.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void ClearPath()
		{
			if (!AgentIsUsable())
			{
				return;
			}
			Navigator.ResetPath();
			RequestedDestination = Vector3.zero;
			LastPathWasPartial = false;
			MoveData.StuckTimer = 0f;
		}
	}
}
