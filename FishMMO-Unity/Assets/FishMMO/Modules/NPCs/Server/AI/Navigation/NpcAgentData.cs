using System;
using Unity.AI.Navigation.LowLevel;
using Unity.Mathematics;
using UnityEngine;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>What an agent in <see cref="NpcMovementSystem"/> is doing, as bits.</summary>
	[Flags]
	public enum NpcAgentFlags : ushort
	{
		None = 0,
		/// <summary>Takes part at all (off while a resting NPC is parked).</summary>
		Enabled = 1 << 0,
		/// <summary>Its location is on the NavMesh.</summary>
		OnMesh = 1 << 1,
		/// <summary>A corridor is held.</summary>
		HasPath = 1 << 2,
		/// <summary>A path request has not finished yet.</summary>
		PathPending = 1 << 3,
		/// <summary>Held in place with its path kept.</summary>
		Stopped = 1 << 4,
		/// <summary>Standing on an off-mesh link, for the brain to walk.</summary>
		OnLink = 1 << 5,
		/// <summary>The corridor was cut short of the goal; a new search continues it before the body gets there.</summary>
		Truncated = 1 << 6,
		/// <summary>The corners run to the end of the corridor (or to a link), so the distance left is known.</summary>
		CornersReachEnd = 1 << 7,
		/// <summary>The corners end at the start of a link rather than at the goal.</summary>
		CornersEndAtLink = 1 << 8,
		/// <summary>In the path request queue.</summary>
		Queued = 1 << 9,
		/// <summary>Its physics scene is valid, so the body is put on the ground under it.</summary>
		GroundProbe = 1 << 10,
		/// <summary>Its goal moved a little while it follows a long route: the way to the new goal is searched later.</summary>
		GoalMoved = 1 << 11,
		/// <summary>A shut door stopped its last step.</summary>
		HeldByDoor = 1 << 12,
	}

	/// <summary>
	/// One agent's movement state, packed for the jobs. Its corridor, portals, corners and area costs live in the system's
	/// per-agent blocks at the same dense index.
	/// </summary>
	public struct NpcAgentState
	{
		/// <summary>Where it stands on the NavMesh.</summary>
		public NavLocation Location;
		/// <summary>Its own velocity: the walk, after the acceleration limit.</summary>
		public float3 Velocity;
		/// <summary>The velocity it wants, before the acceleration limit.</summary>
		public float3 DesiredVelocity;
		/// <summary>Where it was last asked to go.</summary>
		public float3 Destination;
		/// <summary>Where its corridor ends: the goal, the nearest point to it on a partial path, or a truncated corridor's end.</summary>
		public float3 PathEnd;
		/// <summary>The start of the link its corners end at, or of the one it stands on.</summary>
		public float3 LinkStart;
		/// <summary>The far end of that link.</summary>
		public float3 LinkEnd;
		public float Speed;
		public float AngularSpeed;
		public float Acceleration;
		public float StoppingDistance;
		public float Radius;
		public float Height;
		public int AgentTypeId;
		public int AreaMask;
		/// <summary>The corridor node it stands on; nodes before it are behind it.</summary>
		public int CorridorHead;
		/// <summary>Nodes in the corridor.</summary>
		public int CorridorCount;
		/// <summary>The corridor index of the link its corners end at, or -1.</summary>
		public int LinkIndex;
		/// <summary>Corners held.</summary>
		public int CornerCount;
		/// <summary>Bumped by every path request and reset, so a search that finishes after a newer request is dropped.</summary>
		public int RequestSeq;
		/// <summary>The first tick an automatic re-search of this agent may start on.</summary>
		public int NextReplanTick;
		/// <summary>The goal its path was searched for; <see cref="Destination"/> may have moved on since.</summary>
		public float3 SearchedGoal;
		/// <summary>Until this tick a goal that moved only a little keeps the path (a long route: its search was dear).</summary>
		public int KeepRouteUntilTick;
		/// <summary>The scene whose ground the body stands on.</summary>
		public PhysicsScene Physics;
		public NpcAgentFlags Flags;
		/// <summary>A <see cref="UnityEngine.AI.NavMeshPathStatus"/> value.</summary>
		public byte PathStatus;

		public bool Has(NpcAgentFlags flag) => (Flags & flag) != 0;

		public void Set(NpcAgentFlags flag, bool on)
		{
			Flags = on ? Flags | flag : Flags & ~flag;
		}
	}

	/// <summary>What the brain hands the movement system for one tick of an agent: everything the step needs that is not movement.</summary>
	public struct NpcAgentInput
	{
		/// <summary>The system tick this was written for.</summary>
		public int Tick;
		/// <summary>Where the body stands now.</summary>
		public float3 BodyPosition;
		/// <summary>Velocity added to the walk this tick: separation and a knockback's push. Never turns the body.</summary>
		public float3 ExtraVelocity;
		/// <summary>The lowest the body may stand (a surface swimmer floats here); negative infinity for no floor.</summary>
		public float MinBodyY;
		/// <summary><see cref="HoldOwn"/>, <see cref="MayTurn"/> and <see cref="PassesDoors"/>.</summary>
		public byte Control;

		/// <summary>Rooted, stunned or knocked back: the walk is set aside this tick (the path is kept).</summary>
		public const byte HoldOwn = 1;

		/// <summary>The heading follows the walk (no look target owns it, and the body is not stunned).</summary>
		public const byte MayTurn = 2;

		/// <summary>Shut doors do not stop it: it opens them, or breaks through them.</summary>
		public const byte PassesDoors = 4;
	}

	/// <summary>What one tick did to an agent's body, for the transform write and for the brain to read back.</summary>
	public struct NpcAgentOutput
	{
		/// <summary>The system tick this was written on.</summary>
		public int Tick;
		/// <summary><see cref="WritePosition"/> and <see cref="WriteRotation"/>.</summary>
		public byte Write;
		/// <summary>Where the body goes.</summary>
		public float3 Position;
		/// <summary>The walk the heading turns toward.</summary>
		public float3 HeadingVelocity;
		/// <summary>Squared speed the body actually moved at, (m/s)²: the stuck detector's input.</summary>
		public float MeasuredSpeedSqr;

		public const byte WritePosition = 1;
		public const byte WriteRotation = 2;
	}

	/// <summary>An agent's fixed settings, read once from the NavMeshAgent its prefab is given and then kept by the navigator.</summary>
	public struct NpcAgentConfig
	{
		public float Speed;
		public float AngularSpeed;
		public float Acceleration;
		public float StoppingDistance;
		public float Radius;
		public float Height;
		public int AgentTypeId;
		public int AreaMask;
		public bool Stopped;
		public bool Enabled;
	}
}
