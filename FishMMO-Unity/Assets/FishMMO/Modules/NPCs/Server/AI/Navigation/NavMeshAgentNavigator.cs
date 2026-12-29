using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.AI;
using FishMMO.Server.Core.World.SceneServer;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// <see cref="INpcNavigator"/> over Unity's <see cref="NavMeshAgent"/>: the only place in the server's
	/// runtime code that touches an agent's members.
	/// </summary>
	/// <remarks>
	/// Each member is the one agent call it names, with nothing added, so moving every call site onto
	/// this changed no behaviour. Nothing here allocates: every getter reads a native property straight
	/// through, which is what the per-tick body step relies on.
	/// </remarks>
	public sealed class NavMeshAgentNavigator : INpcNavigator
	{
		private readonly NavMeshAgent agent;

		/// <param name="agent">The agent to drive. Null is allowed and reads as a navigator that does not exist.</param>
		public NavMeshAgentNavigator(NavMeshAgent agent)
		{
			this.agent = agent;
		}

		public bool Exists
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get => agent != null;
		}

		public bool Enabled
		{
			get => agent.enabled;
			set => agent.enabled = value;
		}

		public bool IsActiveAndEnabled => agent.isActiveAndEnabled;

		public bool IsOnNavMesh => agent.isOnNavMesh;

		public bool IsUsable
		{
			[MethodImpl(MethodImplOptions.AggressiveInlining)]
			get => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
		}

		public float Speed
		{
			get => agent.speed;
			set => agent.speed = value;
		}

		public float AngularSpeed => agent.angularSpeed;

		public float Radius
		{
			get => agent.radius;
			set => agent.radius = value;
		}

		public float Height
		{
			get => agent.height;
			set => agent.height = value;
		}

		public float StoppingDistance => agent.stoppingDistance;

		public bool IsStopped
		{
			get => agent.isStopped;
			set => agent.isStopped = value;
		}

		public int AreaMask
		{
			get => agent.areaMask;
			set => agent.areaMask = value;
		}

		public void SetAreaCost(int area, float cost) => agent.SetAreaCost(area, cost);

		public int AvoidancePriority
		{
			get => agent.avoidancePriority;
			set => agent.avoidancePriority = value;
		}

		public void ConfigureForTickStepping()
		{
			/* Why each of these is off is set out where the brain asks for it, AIController.InitializeOnce:
			 * the tick step writes the transform and its facing (issue #220), the crowd is global across
			 * stacked scene instances, and links are walked by AIController.Climbing. */
			agent.updatePosition = false;
			agent.updateRotation = false;
			agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
			agent.autoTraverseOffMeshLink = false;
		}

		public bool SetDestination(Vector3 destination) => agent.SetDestination(destination);

		public void ResetPath() => agent.ResetPath();

		public bool Warp(Vector3 position) => agent.Warp(position);

		public bool PathPending => agent.pathPending;

		public bool HasPath => agent.hasPath;

		public NavMeshPathStatus PathStatus => agent.pathStatus;

		// Moves on the frame, with nothing asked of the doors.
		public bool HeldByDoor => false;

		public float RemainingDistance => agent.remainingDistance;

		public Vector3 Velocity => agent.velocity;

		public Vector3 DesiredVelocity => agent.desiredVelocity;

		public Vector3 NextPosition
		{
			get => agent.nextPosition;
			set => agent.nextPosition = value;
		}

		public bool IsOnOffMeshLink => agent.isOnOffMeshLink;

		public void GetCurrentOffMeshLink(out Vector3 start, out Vector3 end)
		{
			OffMeshLinkData data = agent.currentOffMeshLinkData;
			start = data.startPos;
			end = data.endPos;
		}

		public void CompleteOffMeshLink() => agent.CompleteOffMeshLink();
	}
}
