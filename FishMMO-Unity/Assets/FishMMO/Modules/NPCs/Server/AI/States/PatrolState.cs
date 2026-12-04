using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Waypoint patrol. Walks the spawner-supplied waypoint ring in order.
	/// </summary>
	/// <remarks>
	/// <b>Tuning only.</b> The logic is <see cref="PatrolStateLogic"/>, static functions over the brain's own data (states as data,
	/// see the AI README); Enter, Exit and UpdateState here forward to it, and the brain host calls it directly by kind.
	/// Nothing per NPC is kept on this asset, which every NPC using it shares.
	/// </remarks>
	[CreateAssetMenu(fileName = "New AI Patrol State", menuName = "FishMMO/Character/NPC/AI/Patrol State", order = 0)]
	public class PatrolState : BaseAIState
	{
		/// <summary>
		/// How close the NPC must get to a waypoint before moving on to the next one.
		/// </summary>
		[Tooltip("Distance from a waypoint that counts as reaching it.")]
		public float WaypointTolerance = 1.5f;

		/// <summary>
		/// Consecutive unreachable waypoints tolerated before the NPC gives up on patrolling.
		/// </summary>
		/// <remarks>
		/// Guards against a waypoint ring where every entry has drifted off the NavMesh: without a
		/// bound the NPC would advance through the whole ring every tick forever, never moving.
		/// </remarks>
		[Tooltip("Consecutive unreachable waypoints before the NPC abandons its patrol.")]
		public int MaxSkippedWaypoints = 4;

		/// <summary>
		/// Seconds between updates while the NPC patrols with others (<see cref="PatrolFormation"/>): holding a slot beside a
		/// moving leader needs more than the lone patrol's rate.
		/// </summary>
		[Tooltip("Seconds between updates while patrolling in a formation with others.")]
		public float FormationUpdateRate = 0.25f;

		/// <summary>The lone patrol's rate, or <see cref="FormationUpdateRate"/> (if faster) while it rides with others.</summary>
		public override float GetUpdateRate(AIController controller)
		{
			float rate = base.GetUpdateRate(controller);
			PatrolFormation formation = controller != null ? controller.Formation : null;
			if (formation != null && FormationUpdateRate > 0f && FormationUpdateRate < rate && formation.RidingCount > 1)
			{
				return FormationUpdateRate;
			}
			return rate;
		}

		/// <summary>
		/// Starts patrolling from the nearest waypoint.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Enter(AIController controller)
		{
			PatrolStateLogic.Enter(controller, this);
		}

		/// <summary>
		/// Called when exiting the Patrol state.
		/// </summary>
		/// <param name="controller">The AI controller.</param>
		public override void Exit(AIController controller)
		{
			PatrolStateLogic.Exit(controller, this);
		}

		/// <summary>
		/// Advances to the next waypoint on arrival, and recovers when a waypoint cannot be reached.
		/// </summary>
		/// <remarks>
		/// The previous arrival test was <c>!pathPending &amp;&amp; remainingDistance &lt; 1</c>,
		/// which is also exactly what an agent with no path at all reports. A patrol whose first
		/// waypoint failed to sample onto the NavMesh therefore "arrived" at every waypoint in the
		/// ring, once per tick, without taking a single step.
		/// </remarks>
		/// <param name="controller">The AI controller.</param>
		/// <param name="deltaTime">Seconds since the previous AI tick.</param>
		public override void UpdateState(AIController controller, float deltaTime)
		{
			PatrolStateLogic.Update(controller, this, deltaTime);
		}

	}
}
