using System;
using System.Collections.Generic;
using Unity.AI.Navigation.LowLevel;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Jobs;
using FishMMO.Logging;

namespace FishMMO.Server.Implementation.World.SceneServer.AI
{
	/// <summary>
	/// Moves every NPC of one scene server across the NavMesh on the network tick, in batches, on Unity's low-level
	/// navigation API: path searches sliced under a per-tick node budget, steering and corner pulling in Burst jobs, one
	/// batched NavMesh move, one batched ground probe and one parallel transform write. It replaces Unity's NavMeshAgent
	/// crowd, which simulated every enabled agent on every frame whether it moved or not.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Owner and order.</b> <see cref="AIBrainHost"/> owns one and runs <see cref="Tick"/> once per network tick after
	/// the tier walk. During the walk a brain's body step does not move its transform: it hands this system its inputs
	/// for the tick (<see cref="Submit"/>: separation and knockback push, rooted or stunned, who owns the facing, a
	/// swimmer's floor), and the system steps every submitted agent at once afterwards. A brain therefore reads its body
	/// one tick behind its own step, which the NetworkTransform (sampled on the tick) cannot tell apart.
	/// </para>
	/// <para>
	/// <b>Per tick.</b> (1) path searches advance under <see cref="NodesPerTick"/>, reusing a few query buffers; the long ones
	/// go on in jobs, side by side within the tick and then between this tick and the next (<see cref="ParallelSearches"/>);
	/// (2) <see cref="NpcSteerJob"/> (Burst, parallel) keeps each corridor in step with the polygon underfoot, pulls the
	/// next corners from portals stored when the path arrived, and steers; (3) one <c>NavWorld.MoveLocations</c> call moves
	/// every body that moves along the NavMesh surface, on the main thread (the low-level world's calls are internal calls
	/// Burst cannot be relied on to reach); (4) a batched <see cref="RaycastCommand"/> finds the ground under each, the
	/// rule of <see cref="NpcGround"/>; (5) <see cref="NpcSettleJob"/> settles heights and measures speed and
	/// <see cref="NpcWriteBodiesJob"/> writes positions and headings to the transforms. Both sync points complete before
	/// the call returns.
	/// </para>
	/// <para>
	/// <b>Storage.</b> Agent data is struct-of-arrays in persistent native memory, packed densely (<see cref="NpcAgentSlots"/>)
	/// and in the same order as a <see cref="TransformAccessArray"/> of the bodies. It grows by doubling when a slot is
	/// handed out (at an NPC's preparation), up to <see cref="MaxAgents"/>, never on a tick: a tick allocates nothing.
	/// </para>
	/// </remarks>
	public sealed class NpcMovementSystem : IDisposable
	{
		/// <summary>Corridor nodes kept per agent. A longer way is cut short and searched on before the body reaches the cut.</summary>
		public const int MaxCorridor = 64;

		/// <summary>NavMesh areas, and so area costs per agent.</summary>
		public const int AreaCount = 32;

		/// <summary>Searches that may be in flight at once, each holding one query buffer.</summary>
		public const int QueryBufferCount = 4;

		/// <summary>Nodes one query buffer can hold: how far one search can look before it settles for a partial path.</summary>
		public const int QueryBufferNodes = 8192;

		/// <summary>Corridor nodes left ahead of the body when a truncated corridor is searched on.</summary>
		public const int ReplanAheadNodes = 8;

		/// <summary>Seconds between the automatic re-searches of one agent (pushed off its corridor, or near a truncated end).</summary>
		public const float ReplanIntervalSeconds = 0.5f;

		/// <summary>Slots made at first; the arrays double from here as NPCs are prepared.</summary>
		public const int InitialCapacity = 64;

		/// <summary>The most agents one process moves: its live NPC cap.</summary>
		public const int MaxAgents = 30000;

		private const int ParallelBatch = 32;

		/// <summary>Nodes all path searches together may visit per tick.</summary>
		public int NodesPerTick { get; set; }

		/// <summary>Seconds per network tick.</summary>
		public float TickDelta { get; }

		/// <summary><see cref="ReplanIntervalSeconds"/> in network ticks: 15 at 30 ticks a second, 10 at 20.</summary>
		public int ReplanIntervalTicks { get; }

		/// <summary><see cref="ReplanIntervalSeconds"/> in network ticks of <paramref name="tickDelta"/> seconds.</summary>
		public static int ReplanIntervalTicksAt(float tickDelta) => FishMMO.Shared.TickTime.SecondsToTicks(ReplanIntervalSeconds, tickDelta);

		/// <summary>True once disposed: every navigator over it then reads as gone.</summary>
		public bool IsDisposed { get; private set; }

		/// <summary>Agents holding a slot.</summary>
		public int Count => slots.Count;

		/// <summary>Agents the arrays have room for.</summary>
		public int Capacity => capacity;

		/// <summary>Agents stepped on the last tick. Diagnostics.</summary>
		public int LastSteppedCount { get; private set; }

		/// <summary>Agents moved on the last tick. Diagnostics.</summary>
		public int LastMovedCount { get; private set; }

		/// <summary>Path requests waiting for a query buffer.</summary>
		public int QueuedPaths => queueCount;

		private NavWorld world;
		private bool worldReady;
		private readonly NavQueryBuffer[] queryBuffers = new NavQueryBuffer[QueryBufferCount];
		private readonly PathFlight[] flights = new PathFlight[QueryBufferCount];

		/// <summary>
		/// Long searches run in jobs: those begun on the same tick side by side, and one that outlives its tick on the workers
		/// until the next. Off, every search runs on the main thread, one after the other.
		/// </summary>
		/// <remarks>
		/// A search visits the same nodes in the same order whoever runs it and however it is sliced, so it finds the same
		/// path. It is never allowed fewer nodes by any tick than it was with the searches run in turn, so it never ends
		/// later. The engine marks these calls thread-safe, and holds back changes to the NavMesh for the jobs it is told of
		/// (<c>NavWorld.AddDependency</c>).
		/// </remarks>
		public bool ParallelSearches { get; set; } = true;

		/// <summary>Nodes a new search visits on the main thread before it counts as long: most end within them.</summary>
		public const int InlineSearchNodes = 256;

		/// <summary>Long searches run beside another within a tick, and slices run between two ticks. Diagnostics.</summary>
		public long SideBySideSearches { get; private set; }

		/// <inheritdoc cref="SideBySideSearches"/>
		public long BetweenTickSlices { get; private set; }

		/// <summary>What the path searches did since it was last taken (<see cref="TakePathCounts"/>).</summary>
		internal struct PathCounts
		{
			/// <summary>Searches that ended, by what they found: the whole way, as near as the ground allows, or nothing.</summary>
			public int Complete, Partial, Failed;
			/// <summary>Searches that went past <see cref="InlineSearchNodes"/>.</summary>
			public int Long;
			/// <summary>Nodes visited while the main thread searched or waited, and on the workers between ticks.</summary>
			public long NodesInTick, NodesBetweenTicks;
			/// <summary>Of all nodes, those of searches that found no whole way: they look everywhere before they settle.</summary>
			public long NodesUnreached;
			/// <summary>Who asked for most of the long ones, in words; null when nothing was noted.</summary>
			public string Longest;
		}

		private PathCounts pathCounts;

		/// <summary>A search past this many nodes is noted by name for the server's minute line (<see cref="PathCounts.Longest"/>).</summary>
		private const int NotedSearchNodes = 1024;

		/// <summary>Who asked for the dearest searches since the counts were last taken.</summary>
		private readonly Dictionary<string, (int Count, long Nodes, float Metres)> notedSearches = new Dictionary<string, (int, long, float)>();

		/// <summary>Nodes a finished search must have visited for its path to be kept through small moves of its goal.</summary>
		public int LongRouteNodes { get; set; } = InlineSearchNodes;

		/// <summary>A long route is kept a second for every this many nodes its search visited.</summary>
		public int NodesPerKeptSecond { get; set; } = 1024;

		/// <summary>The longest a long route is kept while its goal moves, in seconds.</summary>
		public const float LongestKeptSeconds = 3f;

		/// <summary>How far a goal may move from where it was searched for before a long route is given up at once, in metres.</summary>
		public const float KeptGoalMetres = 6f;

		/// <summary>Long routes kept while their goal moved a little, instead of being searched again. Diagnostics.</summary>
		public long KeptRoutes { get; private set; }

		/// <summary>The counts so far, begun again from nothing.</summary>
		internal PathCounts TakePathCounts()
		{
			PathCounts taken = pathCounts;
			pathCounts = default;
			taken.Longest = TakeNotedSearches();
			return taken;
		}

		/// <summary>Counts a dear search against the NPC that asked and what it was doing.</summary>
		private void NoteSearch(in PathFlight flight, int d)
		{
			Transform body = bodies[d];
			AIController brain = body != null ? body.GetComponentInParent<AIController>() : null;
			string who = brain != null && brain.CurrentState != null ? brain.name + ", " + brain.CurrentState.name
				: body != null ? body.name : "a body gone";
			notedSearches.TryGetValue(who, out (int Count, long Nodes, float Metres) noted);
			noted.Count++;
			noted.Nodes += flight.Visited;
			noted.Metres += NpcSteering.GroundDistance(states[d].Location.position, flight.End.position);
			notedSearches[who] = noted;
		}

		private string TakeNotedSearches()
		{
			if (notedSearches.Count == 0)
			{
				return null;
			}
			var all = new List<KeyValuePair<string, (int Count, long Nodes, float Metres)>>(notedSearches);
			notedSearches.Clear();
			all.Sort((a, b) => b.Value.Nodes.CompareTo(a.Value.Nodes));
			var line = new System.Text.StringBuilder();
			for (int i = 0; i < all.Count && i < 3; i++)
			{
				(int count, long nodes, float metres) = all[i].Value;
				line.Append(i > 0 ? "; " : string.Empty).Append(all[i].Key).Append(": ").Append(count).Append(" of ").Append(nodes / count)
					.Append(" nodes for a goal ").Append((metres / count).ToString("F0")).Append(" m off");
			}
			return line.ToString();
		}

		private struct PathFlight
		{
			/// <summary>Nodes visited so far.</summary>
			public int Visited;
			public bool Busy;
			/// <summary>A job is searching on: its buffer is not to be touched until that is complete.</summary>
			public bool Searching;
			/// <summary>Nodes a search begun on this tick may still visit on it.</summary>
			public int Owed;
			public NpcAgentHandle Owner;
			public int Seq;
			public NavLocation End;
		}

		private readonly JobHandle[] searches = new JobHandle[QueryBufferCount];
		/// <summary>What each flight's job reports: the search's status, then the nodes it visited.</summary>
		private readonly NativeArray<int>[] searchResults = new NativeArray<int>[QueryBufferCount];

		/// <summary>One slice of a path search, on a worker. Not Burst: the calls into the NavMesh are engine internal calls.</summary>
		private struct SearchJob : IJob
		{
			[ReadOnly]
			public NavWorld World;
			public NavQueryBuffer Buffer;
			public int Nodes;
			public NativeArray<int> Result;

			public void Execute()
			{
				NavQueryStatus status = World.ContinueFindPath(Buffer, Nodes, out int visited);
				Result[0] = (int)status;
				Result[1] = visited;
			}
		}

		private readonly NpcAgentSlots slots;
		private int capacity;
		private TransformAccessArray bodies;

		private NativeArray<NpcAgentState> states;
		private NativeArray<NpcAgentInput> inputs;
		private NativeArray<NpcAgentOutput> outputs;
		private NativeArray<NavNode> corridor;
		private NativeArray<float3> portalLeft;
		private NativeArray<float3> portalRight;
		private NativeArray<byte> nodeIsLink;
		private NativeArray<float3> corners;
		private NativeArray<float> areaCosts;

		// Per-tick work, indexed by position in the tick's lists.
		private NativeArray<int> active;
		private NativeArray<float3> stepTargets;
		private NativeArray<byte> moving;
		private NativeArray<byte> replan;
		private NativeArray<int> moveAgents;
		private NativeArray<NavLocation> moveLocations;
		private NativeArray<Vector3> moveTargets;
		private NativeArray<int> moveMasks;
		private NativeArray<int> replanAgents;
		private NativeArray<int> counts;
		private NativeArray<RaycastCommand> rays;
		private NativeArray<RaycastHit> hits;

		// Scratch for reading a link's vertices when the NavMesh gives no portal across it.
		private NativeArray<Vector3> linkVertices;
		private NativeArray<NavNode> linkNeighbours;
		private NativeArray<byte> linkEdges;

		private NpcAgentHandle[] submitted;
		private int submittedCount;
		private NpcAgentHandle[] queue;
		private int queueHead;
		private int queueCount;

		/// <summary>The tick inputs are being gathered for; <see cref="Tick"/> runs it and moves on.</summary>
		private int stepTick = 1;

		/// <summary>The last job of the tick's chain scheduled so far; completed before the tick returns.</summary>
		private JobHandle inFlight;
		private int lastTick;
		private bool capWarned;

		/// <param name="tickDelta">Seconds per network tick.</param>
		/// <param name="nodesPerTick">Nodes all path searches together may visit per tick.</param>
		public NpcMovementSystem(float tickDelta, int nodesPerTick)
		{
			TickDelta = tickDelta > 0f ? tickDelta : 1f / 30f;
			NodesPerTick = nodesPerTick > 0 ? nodesPerTick : NpcNavigation.PathNodesPerTickFor(NpcNavigation.DefaultPathNodesPerSecond, TickDelta);
			ReplanIntervalTicks = ReplanIntervalTicksAt(TickDelta);
			slots = new NpcAgentSlots(InitialCapacity);
			bodies = new TransformAccessArray(InitialCapacity);
			counts = new NativeArray<int>(2, Allocator.Persistent);
			linkVertices = new NativeArray<Vector3>(8, Allocator.Persistent);
			linkNeighbours = new NativeArray<NavNode>(8, Allocator.Persistent);
			linkEdges = new NativeArray<byte>(8, Allocator.Persistent);
			for (int i = 0; i < QueryBufferCount; i++)
			{
				searchResults[i] = new NativeArray<int>(2, Allocator.Persistent);
			}
			Grow(InitialCapacity);
			EnsureWorld();
		}

		/// <summary>The search box for placing a point on the NavMesh, from an agent's size.</summary>
		public static Vector3 MapExtents(float radius, float height)
		{
			float across = Mathf.Max(1f, radius * 2f);
			return new Vector3(across, Mathf.Max(2f, height), across);
		}

		// --- Slots ---------------------------------------------------------------------------------

		/// <summary>
		/// Hands an NPC a slot: its body joins the transform array and its settings the agent arrays. Called when its
		/// brain is prepared for a spawn.
		/// </summary>
		/// <returns>The slot, or the default (invalid) handle past <see cref="MaxAgents"/>.</returns>
		internal NpcAgentHandle Acquire(Transform body, PhysicsScene physics, in NpcAgentConfig config, float[] costs)
		{
			if (IsDisposed || body == null)
			{
				return default;
			}
			if (slots.Count >= MaxAgents)
			{
				if (!capWarned)
				{
					capWarned = true;
					Log.Warning("NpcMovementSystem", $"{MaxAgents} NPCs are already moving in this process; further NPCs stand still.");
				}
				return default;
			}
			if (slots.Count >= capacity)
			{
				Grow(Math.Min(MaxAgents, capacity * 2));
			}

			NpcAgentHandle handle = slots.Allocate(out int d);
			bodies.Add(body);

			bool probe = physics.IsValid();
			NpcAgentState state = new NpcAgentState
			{
				Speed = config.Speed,
				AngularSpeed = config.AngularSpeed,
				Acceleration = config.Acceleration,
				StoppingDistance = config.StoppingDistance,
				Radius = config.Radius,
				Height = config.Height,
				AgentTypeId = config.AgentTypeId,
				AreaMask = config.AreaMask,
				LinkIndex = -1,
				Physics = probe ? physics : Physics.defaultPhysicsScene,
				PathStatus = (byte)NavMeshPathStatus.PathComplete,
			};
			state.Set(NpcAgentFlags.Enabled, config.Enabled);
			state.Set(NpcAgentFlags.Stopped, config.Stopped);
			state.Set(NpcAgentFlags.GroundProbe, probe);
			states[d] = state;
			inputs[d] = default;
			outputs[d] = default;
			int costBase = d * AreaCount;
			for (int i = 0; i < AreaCount; i++)
			{
				areaCosts[costBase + i] = costs != null && i < costs.Length ? costs[i] : 1f;
			}
			return handle;
		}

		/// <summary>Gives a slot back: its NPC left the world, or its brain was destroyed. Safe for a stale handle.</summary>
		internal void Release(NpcAgentHandle handle)
		{
			if (IsDisposed || !slots.Free(handle, out int removed, out int moved))
			{
				return;
			}
			bodies.RemoveAtSwapBack(removed);
			if (moved < 0)
			{
				return;
			}
			states[removed] = states[moved];
			inputs[removed] = inputs[moved];
			outputs[removed] = outputs[moved];
			NativeArray<NavNode>.Copy(corridor, moved * MaxCorridor, corridor, removed * MaxCorridor, MaxCorridor);
			NativeArray<float3>.Copy(portalLeft, moved * MaxCorridor, portalLeft, removed * MaxCorridor, MaxCorridor);
			NativeArray<float3>.Copy(portalRight, moved * MaxCorridor, portalRight, removed * MaxCorridor, MaxCorridor);
			NativeArray<byte>.Copy(nodeIsLink, moved * MaxCorridor, nodeIsLink, removed * MaxCorridor, MaxCorridor);
			NativeArray<float3>.Copy(corners, moved * NpcSteering.MaxCorners, corners, removed * NpcSteering.MaxCorners, NpcSteering.MaxCorners);
			NativeArray<float>.Copy(areaCosts, moved * AreaCount, areaCosts, removed * AreaCount, AreaCount);
		}

		/// <summary>The dense index of a live slot.</summary>
		internal bool TryGetIndex(NpcAgentHandle handle, out int dense)
		{
			dense = -1;
			return !IsDisposed && slots.TryGetDense(handle, out dense);
		}

		/// <summary>An agent's state by dense index (from <see cref="TryGetIndex"/>).</summary>
		internal NpcAgentState GetState(int dense) => states[dense];

		/// <summary>The <paramref name="index"/>th node of an agent's corridor.</summary>
		internal NavNode GetCorridorNode(int dense, int index) => corridor[dense * MaxCorridor + index];

		/// <summary>Replaces an agent's state by dense index.</summary>
		internal void SetState(int dense, in NpcAgentState state) => states[dense] = state;

		/// <summary>Prices one NavMesh area for an agent's path searches.</summary>
		internal void SetAreaCost(int dense, int area, float cost)
		{
			if ((uint)area < AreaCount)
			{
				areaCosts[dense * AreaCount + area] = cost;
			}
		}

		private void Grow(int newCapacity)
		{
			if (newCapacity <= capacity)
			{
				return;
			}
			Resize(ref states, newCapacity);
			Resize(ref inputs, newCapacity);
			Resize(ref outputs, newCapacity);
			Resize(ref corridor, newCapacity * MaxCorridor);
			Resize(ref portalLeft, newCapacity * MaxCorridor);
			Resize(ref portalRight, newCapacity * MaxCorridor);
			Resize(ref nodeIsLink, newCapacity * MaxCorridor);
			Resize(ref corners, newCapacity * NpcSteering.MaxCorners);
			Resize(ref areaCosts, newCapacity * AreaCount);
			Resize(ref active, newCapacity);
			Resize(ref stepTargets, newCapacity);
			Resize(ref moving, newCapacity);
			Resize(ref replan, newCapacity);
			Resize(ref moveAgents, newCapacity);
			Resize(ref moveLocations, newCapacity);
			Resize(ref moveTargets, newCapacity);
			Resize(ref moveMasks, newCapacity);
			Resize(ref replanAgents, newCapacity);
			Resize(ref rays, newCapacity);
			Resize(ref hits, newCapacity);

			NpcAgentHandle[] grownSubmitted = new NpcAgentHandle[newCapacity];
			if (submitted != null)
			{
				Array.Copy(submitted, grownSubmitted, submittedCount);
			}
			submitted = grownSubmitted;

			// The ring is laid out again from its head, so its order survives.
			NpcAgentHandle[] grownQueue = new NpcAgentHandle[newCapacity];
			for (int i = 0; i < queueCount; i++)
			{
				grownQueue[i] = queue[(queueHead + i) % queue.Length];
			}
			queue = grownQueue;
			queueHead = 0;
			capacity = newCapacity;
		}

		private static void Resize<T>(ref NativeArray<T> array, int length) where T : struct
		{
			NativeArray<T> grown = new NativeArray<T>(length, Allocator.Persistent, NativeArrayOptions.ClearMemory);
			if (array.IsCreated)
			{
				NativeArray<T>.Copy(array, grown, Math.Min(array.Length, length));
				array.Dispose();
			}
			array = grown;
		}

		// --- The NavMesh ---------------------------------------------------------------------------

		/// <summary>The default NavMesh world and the query buffers over it, made again if the world was replaced.</summary>
		private bool EnsureWorld()
		{
			if (worldReady && world.IsValid())
			{
				return true;
			}
			DisposeQueries();
			try
			{
				world = NavWorld.GetDefaultWorld();
			}
			catch (Exception ex)
			{
				Log.Error("NpcMovementSystem", $"No NavMesh world: {ex.Message}");
				return false;
			}
			if (!world.IsValid())
			{
				return false;
			}
			for (int i = 0; i < QueryBufferCount; i++)
			{
				queryBuffers[i] = new NavQueryBuffer(world, Allocator.Persistent, QueryBufferNodes);
				flights[i] = default;
			}
			worldReady = true;
			return true;
		}

		private void DisposeQueries()
		{
			if (!worldReady)
			{
				return;
			}
			worldReady = false;
			for (int i = 0; i < QueryBufferCount; i++)
			{
				if (flights[i].Searching)
				{
					searches[i].Complete();
				}
				if (flights[i].Busy && slots.TryGetDense(flights[i].Owner, out int d))
				{
					// Its search died with the buffer: ask again on the new one.
					NpcAgentState s = states[d];
					if (s.Has(NpcAgentFlags.PathPending) && !s.Has(NpcAgentFlags.Queued))
					{
						s.Set(NpcAgentFlags.Queued, true);
						states[d] = s;
						Enqueue(flights[i].Owner);
					}
				}
				flights[i] = default;
				try
				{
					queryBuffers[i].Dispose();
				}
				catch (Exception ex)
				{
					// A buffer over a world that has gone may refuse; its memory went with the world.
					Log.Warning("NpcMovementSystem", $"Releasing a path query buffer: {ex.Message}");
				}
				queryBuffers[i] = default;
			}
			try
			{
				world.Dispose();
			}
			catch (Exception ex)
			{
				Log.Warning("NpcMovementSystem", $"Releasing the NavMesh world: {ex.Message}");
			}
			world = default;
		}

		/// <summary>Places an agent on the NavMesh at a point, dropping its path and speed: a warp, or a parked agent woken.</summary>
		/// <returns>False when there is no NavMesh near the point; the agent is then off the mesh.</returns>
		internal bool Warp(int d, Vector3 position)
		{
			NpcAgentState s = states[d];
			ClearPath(ref s);
			s.Set(NpcAgentFlags.OnLink, false);
			s.Velocity = float3.zero;
			s.DesiredVelocity = float3.zero;
			bool placed = false;
			if (EnsureWorld())
			{
				NavLocation location = world.MapLocation(position, MapExtents(s.Radius, s.Height), s.AgentTypeId, s.AreaMask);
				if (world.IsValid(location))
				{
					s.Location = location;
					placed = true;
				}
			}
			s.Set(NpcAgentFlags.OnMesh, placed);
			states[d] = s;
			return placed;
		}

		/// <summary>
		/// Re-seats an agent at a point along the NavMesh surface from where it stands (the agent's <c>nextPosition</c>), or
		/// places it there when it is not on the mesh.
		/// </summary>
		internal void MoveTo(int d, Vector3 position)
		{
			NpcAgentState s = states[d];
			if (!EnsureWorld())
			{
				return;
			}
			NavLocation location = s.Has(NpcAgentFlags.OnMesh) && world.IsValid(s.Location)
				? world.MoveLocation(s.Location, position, s.AreaMask)
				: world.MapLocation(position, MapExtents(s.Radius, s.Height), s.AgentTypeId, s.AreaMask);
			bool placed = world.IsValid(location);
			if (placed)
			{
				s.Location = location;
			}
			s.Set(NpcAgentFlags.OnMesh, placed);
			states[d] = s;
		}

		// --- Paths ---------------------------------------------------------------------------------

		/// <summary>
		/// Asks for a path to a point. The search runs on the coming ticks; until it ends the old path is followed. On a long
		/// route a goal that moved only a little is noted and searched for later (<see cref="KeepsLongRoute"/>).
		/// </summary>
		internal void RequestPath(NpcAgentHandle handle, int d, Vector3 destination)
		{
			NpcAgentState s = states[d];
			if (KeepsLongRoute(s, destination))
			{
				s.Destination = destination;
				s.Set(NpcAgentFlags.GoalMoved, true);
				states[d] = s;
				KeptRoutes++;
				return;
			}
			SearchPath(handle, d, destination);
		}

		/// <summary>
		/// Whether an agent asked to go to <paramref name="destination"/> keeps the path it follows for now. Its search visited
		/// many nodes, so the goal is far along the ground, and the first part of the way is the same whichever side of the old
		/// goal the new one lies: a chaser asks twice a second, and each answer would cost as much as the first. The new goal is
		/// searched for once the route has been kept its time, the goal has moved <see cref="KeptGoalMetres"/>, or the body
		/// nears the end of its corridor, whichever comes first.
		/// </summary>
		private bool KeepsLongRoute(in NpcAgentState s, Vector3 destination) =>
			stepTick < s.KeepRouteUntilTick &&
			s.Has(NpcAgentFlags.HasPath) && !s.Has(NpcAgentFlags.PathPending) &&
			s.PathStatus == (byte)NavMeshPathStatus.PathComplete &&
			s.CorridorCount - s.CorridorHead > ReplanAheadNodes &&
			math.distancesq(s.SearchedGoal, destination) <= KeptGoalMetres * KeptGoalMetres;

		/// <summary>Queues a search for the way to a point.</summary>
		private void SearchPath(NpcAgentHandle handle, int d, Vector3 destination)
		{
			NpcAgentState s = states[d];
			s.Destination = destination;
			s.Set(NpcAgentFlags.GoalMoved, false);
			s.RequestSeq++;
			s.Set(NpcAgentFlags.PathPending, true);
			if (!s.Has(NpcAgentFlags.Queued))
			{
				s.Set(NpcAgentFlags.Queued, true);
				Enqueue(handle);
			}
			states[d] = s;
		}

		/// <summary>Drops an agent's path and any search for one, without moving it.</summary>
		internal void ResetPath(int d)
		{
			NpcAgentState s = states[d];
			ClearPath(ref s);
			s.PathStatus = (byte)NavMeshPathStatus.PathComplete;
			states[d] = s;
		}

		private static void ClearPath(ref NpcAgentState s)
		{
			// A search still in flight finishes against an older sequence number and is dropped.
			s.RequestSeq++;
			s.Flags &= ~(NpcAgentFlags.HasPath | NpcAgentFlags.PathPending | NpcAgentFlags.Truncated |
				NpcAgentFlags.CornersReachEnd | NpcAgentFlags.CornersEndAtLink | NpcAgentFlags.GoalMoved);
			s.CorridorHead = 0;
			s.CorridorCount = 0;
			s.CornerCount = 0;
			s.LinkIndex = -1;
		}

		private static void FailPath(ref NpcAgentState s)
		{
			s.Flags &= ~(NpcAgentFlags.HasPath | NpcAgentFlags.PathPending | NpcAgentFlags.Truncated |
				NpcAgentFlags.CornersReachEnd | NpcAgentFlags.CornersEndAtLink | NpcAgentFlags.GoalMoved);
			s.PathStatus = (byte)NavMeshPathStatus.PathInvalid;
			s.CorridorHead = 0;
			s.CorridorCount = 0;
			s.CornerCount = 0;
			s.LinkIndex = -1;
		}

		private void Enqueue(NpcAgentHandle handle)
		{
			if (queueCount >= queue.Length)
			{
				// Cannot happen while each agent is queued at most once; refuse rather than overwrite.
				return;
			}
			queue[(queueHead + queueCount) % queue.Length] = handle;
			queueCount++;
		}

		private NpcAgentHandle Dequeue()
		{
			NpcAgentHandle handle = queue[queueHead];
			queue[queueHead] = default;
			queueHead = (queueHead + 1) % queue.Length;
			queueCount--;
			return handle;
		}

		private int FreeFlight()
		{
			for (int i = 0; i < QueryBufferCount; i++)
			{
				if (!flights[i].Busy)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>Advances the searches in flight, then starts queued ones, until the tick's node budget is spent.</summary>
		private void ProcessPaths()
		{
			if (!EnsureWorld())
			{
				return;
			}
			NpcPathBudget budget = NpcPathBudget.ForTick(NodesPerTick);
			CollectSearches();
			for (int b = 0; b < QueryBufferCount && !ParallelSearches && !budget.Exhausted; b++)
			{
				if (flights[b].Busy)
				{
					Advance(b, ref budget);
				}
			}

			// Each queued agent is looked at once at most per tick: one walking a link goes back to the end of the queue.
			int tries = queueCount;
			while (tries-- > 0 && queueCount > 0 && !budget.Exhausted)
			{
				int b = FreeFlight();
				if (b < 0)
				{
					// The long ones begun so far are searched on; those that end make room for the rest of the queue.
					RunLongSearches(ref budget);
					b = FreeFlight();
					if (b < 0 || budget.Exhausted)
					{
						break;
					}
				}
				NpcAgentHandle handle = Dequeue();
				if (!slots.TryGetDense(handle, out int d))
				{
					continue;
				}
				NpcAgentState s = states[d];
				s.Set(NpcAgentFlags.Queued, false);
				if (!s.Has(NpcAgentFlags.PathPending))
				{
					states[d] = s;
					continue;
				}
				if (s.Has(NpcAgentFlags.OnLink))
				{
					// A path from the polygon behind the link would lead back over it; search once the brain has walked it.
					s.Set(NpcAgentFlags.Queued, true);
					states[d] = s;
					Enqueue(handle);
					continue;
				}
				states[d] = s;
				Begin(b, handle, d, ref budget);
			}
			RunLongSearches(ref budget);
		}

		/// <summary>Takes in what the searches reached between the last tick and this one. Waits for any still running.</summary>
		private void CollectSearches()
		{
			for (int b = 0; b < QueryBufferCount; b++)
			{
				if (flights[b].Searching)
				{
					pathCounts.NodesBetweenTicks += CompleteSearch(b);
				}
			}
		}

		/// <summary>Sends flight <paramref name="b"/>'s search to a worker for up to <paramref name="nodes"/> more nodes.</summary>
		private void StartSearch(int b, int nodes)
		{
			// What stands if the job throws: the path fails, rather than being searched for ever.
			NativeArray<int> result = searchResults[b];
			result[0] = (int)NavQueryStatus.Failure;
			result[1] = 0;
			searches[b] = new SearchJob { World = world, Buffer = queryBuffers[b], Nodes = nodes, Result = result }.Schedule();
			flights[b].Searching = true;
			world.AddDependency(searches[b]);
		}

		/// <summary>Waits for flight <paramref name="b"/>'s job and finishes the path if its search ended. Returns the nodes visited.</summary>
		private int CompleteSearch(int b)
		{
			searches[b].Complete();
			flights[b].Searching = false;
			int visited = searchResults[b][1];
			flights[b].Visited += visited;
			var status = (NavQueryStatus)searchResults[b][0];
			if (Ended(status))
			{
				Finish(b, status);
			}
			return visited;
		}

		/// <summary>
		/// Searches on, side by side, the searches begun on this tick that were not short (<see cref="InlineSearchNodes"/>): the
		/// last of them here and the others on the workers. The tick is charged for the longest, since that is what it waits for.
		/// </summary>
		private void RunLongSearches(ref NpcPathBudget budget)
		{
			int here = -1, owed = 0;
			for (int b = 0; b < QueryBufferCount; b++)
			{
				if (flights[b].Owed <= 0)
				{
					continue;
				}
				if (here >= 0)
				{
					StartSearch(here, owed);
					SideBySideSearches++;
				}
				pathCounts.Long++;
				here = b;
				owed = flights[b].Owed;
				flights[b].Owed = 0;
			}
			if (here < 0)
			{
				return;
			}
			JobHandle.ScheduleBatchedJobs();
			NavQueryStatus status = world.ContinueFindPath(queryBuffers[here], owed, out int longest);
			flights[here].Visited += longest;
			if (Ended(status))
			{
				Finish(here, status);
			}
			for (int b = 0; b < QueryBufferCount; b++)
			{
				if (flights[b].Searching)
				{
					longest = math.max(longest, CompleteSearch(b));
				}
			}
			pathCounts.NodesInTick += longest;
			budget.Spend(longest);
		}

		/// <summary>Searches that outlive the tick go on while the rest of the server works, and are taken in by the next one.</summary>
		private void SearchBetweenTicks()
		{
			if (!ParallelSearches || !worldReady)
			{
				return;
			}
			bool any = false;
			for (int b = 0; b < QueryBufferCount; b++)
			{
				if (flights[b].Busy && !flights[b].Searching)
				{
					StartSearch(b, math.max(NodesPerTick, QueryBufferNodes));
					BetweenTickSlices++;
					any = true;
				}
			}
			if (any)
			{
				JobHandle.ScheduleBatchedJobs();
			}
		}

		private static bool Ended(NavQueryStatus status) =>
			(status & NavQueryStatus.InProgress) == 0 || (status & (NavQueryStatus.Success | NavQueryStatus.Failure)) != 0;

		private void Begin(int b, NpcAgentHandle handle, int d, ref NpcPathBudget budget)
		{
			NpcAgentState s = states[d];
			if (!s.Has(NpcAgentFlags.OnMesh) || !world.IsValid(s.Location))
			{
				s.Set(NpcAgentFlags.OnMesh, false);
				FailPath(ref s);
				states[d] = s;
				return;
			}
			NavLocation end = world.MapLocation(s.Destination, MapExtents(s.Radius, s.Height), s.AgentTypeId, s.AreaMask);
			if (!world.IsValid(end))
			{
				FailPath(ref s);
				states[d] = s;
				return;
			}
			NavQueryStatus status = world.BeginFindPath(queryBuffers[b], s.Location, end, s.AreaMask,
				areaCosts.GetSubArray(d * AreaCount, AreaCount));
			if ((status & NavQueryStatus.Failure) != 0)
			{
				FailPath(ref s);
				states[d] = s;
				return;
			}
			flights[b] = new PathFlight { Busy = true, Owner = handle, Seq = s.RequestSeq, End = end };
			Advance(b, ref budget);
		}

		private void Advance(int b, ref NpcPathBudget budget)
		{
			int granted = budget.Grant();
			int slice = ParallelSearches ? math.min(granted, InlineSearchNodes) : granted;
			NavQueryStatus status = world.ContinueFindPath(queryBuffers[b], slice, out int visited);
			flights[b].Visited += visited;
			pathCounts.NodesInTick += visited;
			budget.Spend(visited);
			if (Ended(status))
			{
				Finish(b, status);
				return;
			}
			// A long one: whatever else it was granted is searched with the other long ones of this tick.
			flights[b].Owed = granted - slice;
		}

		private void Finish(int b, NavQueryStatus status)
		{
			PathFlight flight = flights[b];
			flights[b] = default;
			if ((status & NavQueryStatus.Failure) != 0)
			{
				pathCounts.Failed++;
				pathCounts.NodesUnreached += flight.Visited;
			}
			else if ((status & NavQueryStatus.PartialResult) != 0)
			{
				pathCounts.Partial++;
				pathCounts.NodesUnreached += flight.Visited;
			}
			else
			{
				pathCounts.Complete++;
			}
			if (!slots.TryGetDense(flight.Owner, out int d))
			{
				return;
			}
			if (flight.Visited > NotedSearchNodes)
			{
				NoteSearch(flight, d);
			}
			NpcAgentState s = states[d];
			if (s.RequestSeq != flight.Seq)
			{
				// A newer request or a reset came in while it searched; that one decides.
				return;
			}
			if ((status & NavQueryStatus.Failure) != 0)
			{
				FailPath(ref s);
				states[d] = s;
				return;
			}
			NavQueryStatus ended = world.EndFindPath(queryBuffers[b], out int pathSize);
			if ((ended & NavQueryStatus.Failure) != 0 || pathSize <= 0)
			{
				FailPath(ref s);
				states[d] = s;
				return;
			}
			int nodeBase = d * MaxCorridor;
			int n = world.GetResultFromFindPath(queryBuffers[b], new NativeSlice<NavNode>(corridor, nodeBase, MaxCorridor));
			if (n <= 0)
			{
				FailPath(ref s);
				states[d] = s;
				return;
			}
			bool truncated = pathSize > n;
			bool partial = ((status | ended) & NavQueryStatus.PartialResult) != 0 ||
				(!truncated && corridor[nodeBase + n - 1] != flight.End.node);

			n = FixPathStart(s.Location.node, nodeBase, n, ref truncated);
			n = BuildPortals(s.Location.position, nodeBase, n, ref truncated);

			float3 pathEnd;
			if (truncated)
			{
				pathEnd = n >= 2
					? NpcSteering.Midpoint(portalLeft[nodeBase + n - 2], portalRight[nodeBase + n - 2])
					: (float3)s.Location.position;
			}
			else if (partial)
			{
				NavNode last = corridor[nodeBase + n - 1];
				pathEnd = world.GetNodeType(last) == NavNodeType.Polygon
					? (float3)world.CreateLocation(s.Destination, last).position
					: n >= 2 ? NpcSteering.Midpoint(portalLeft[nodeBase + n - 2], portalRight[nodeBase + n - 2]) : (float3)s.Location.position;
			}
			else
			{
				pathEnd = flight.End.position;
			}

			s.CorridorHead = 0;
			s.CorridorCount = n;
			s.PathEnd = pathEnd;
			s.SearchedGoal = s.Destination;
			s.KeepRouteUntilTick = flight.Visited > LongRouteNodes
				? stepTick + FishMMO.Shared.TickTime.SecondsToTicks(math.min(LongestKeptSeconds, (float)flight.Visited / NodesPerKeptSecond), TickDelta)
				: 0;
			s.LinkIndex = -1;
			s.PathStatus = (byte)(partial ? NavMeshPathStatus.PathPartial : NavMeshPathStatus.PathComplete);
			s.Set(NpcAgentFlags.HasPath, true);
			s.Set(NpcAgentFlags.PathPending, false);
			s.Set(NpcAgentFlags.Truncated, truncated);
			PullCorners(d, ref s);
			states[d] = s;
		}

		/// <summary>
		/// Starts the corridor on the polygon the body stands on now. A search can take a few ticks, and a body still walking
		/// its old path has usually crossed into the next polygon by then: that one is put in front when it borders the
		/// corridor's first, rather than throwing the search away.
		/// </summary>
		private int FixPathStart(NavNode standing, int nodeBase, int n, ref bool truncated)
		{
			if (standing.IsNull() || corridor[nodeBase] == standing)
			{
				return n;
			}
			for (int i = 1; i < n; i++)
			{
				if (corridor[nodeBase + i] == standing)
				{
					// Already along it: the steering trims to it.
					return n;
				}
			}
			if (!world.GetPortalPoints(standing, corridor[nodeBase], out _, out _))
			{
				// Not next to it; the steering asks for a new search if the body never joins the corridor.
				return n;
			}
			int keep = n < MaxCorridor ? n : MaxCorridor - 1;
			if (keep < n)
			{
				truncated = true;
			}
			for (int i = keep; i > 0; i--)
			{
				corridor[nodeBase + i] = corridor[nodeBase + i - 1];
			}
			corridor[nodeBase] = standing;
			return keep + 1;
		}

		/// <summary>
		/// Stores the corridor's portals and which of its nodes are links, once per path, so the jobs pull corners from
		/// arrays without asking the NavMesh. A pair the NavMesh reports no portal for ends the corridor there.
		/// </summary>
		/// <remarks>
		/// The portal into a link is its start and the portal out of it its end, each a single point for a link of no width.
		/// Should the NavMesh give no portal across a link, the link's own two vertices stand in: the one nearer the way
		/// so far is its start.
		/// </remarks>
		/// <param name="start">Where the corridor starts: the body's NavMesh point.</param>
		/// <returns>The corridor's length, cut at a missing portal.</returns>
		private int BuildPortals(float3 start, int nodeBase, int n, ref bool truncated)
		{
			for (int k = 0; k < n; k++)
			{
				nodeIsLink[nodeBase + k] = world.GetNodeType(corridor[nodeBase + k]) == NavNodeType.Link ? (byte)1 : (byte)0;
			}
			for (int k = 0; k + 1 < n; k++)
			{
				if (!world.GetPortalPoints(corridor[nodeBase + k], corridor[nodeBase + k + 1], out Vector3 left, out Vector3 right))
				{
					float3 previous = k > 0 ? NpcSteering.Midpoint(portalLeft[nodeBase + k - 1], portalRight[nodeBase + k - 1]) : start;
					bool intoLink = nodeIsLink[nodeBase + k + 1] != 0;
					bool outOfLink = nodeIsLink[nodeBase + k] != 0;
					if ((intoLink || outOfLink) && TryLinkVertices(corridor[nodeBase + (intoLink ? k + 1 : k)], out float3 a, out float3 b))
					{
						bool aIsNearer = math.distancesq(a, previous) <= math.distancesq(b, previous);
						// Into the link: its nearer end. Out of it: its far end (the portal before was its start).
						float3 point = intoLink == aIsNearer ? a : b;
						portalLeft[nodeBase + k] = point;
						portalRight[nodeBase + k] = point;
						continue;
					}
					truncated = true;
					return k + 1;
				}
				portalLeft[nodeBase + k] = left;
				portalRight[nodeBase + k] = right;
			}
			return n;
		}

		/// <summary>A link node's two ends, from its vertices.</summary>
		private bool TryLinkVertices(NavNode link, out float3 a, out float3 b)
		{
			a = float3.zero;
			b = float3.zero;
			NavQueryStatus status = world.GetEdgesAndNeighbors(link, linkVertices, linkNeighbours, linkEdges, out int vertices, out _);
			if ((status & NavQueryStatus.Failure) != 0 || vertices < 2)
			{
				return false;
			}
			a = linkVertices[0];
			b = linkVertices[1];
			return true;
		}

		/// <summary>Corners from where the agent stands, on the main thread: when a path arrives or a link is completed.</summary>
		private void PullCorners(int d, ref NpcAgentState s)
		{
			NpcSteering.PullCorners(ref s, d, MaxCorridor, portalLeft, portalRight, nodeIsLink, corners, out _, out _);
		}

		/// <summary>Searches again toward the agent's destination, keeping its corridor meanwhile.</summary>
		private void Replan(int d, int tick)
		{
			NpcAgentState s = states[d];
			if (s.Has(NpcAgentFlags.PathPending) || !s.Has(NpcAgentFlags.HasPath) || tick < s.NextReplanTick)
			{
				return;
			}
			s.NextReplanTick = tick + ReplanIntervalTicks;
			states[d] = s;
			SearchPath(slots.HandleAt(d), d, s.Destination);
		}

		/// <summary>Distance left along the corners; infinity while the corners stop short of the goal or end at a link.</summary>
		internal float RemainingDistance(int d)
		{
			NpcAgentState s = states[d];
			if (!s.Has(NpcAgentFlags.HasPath))
			{
				return 0f;
			}
			if (!s.Has(NpcAgentFlags.CornersReachEnd) || s.Has(NpcAgentFlags.CornersEndAtLink) || s.Has(NpcAgentFlags.Truncated))
			{
				return float.PositiveInfinity;
			}
			return NpcSteering.CornerPathLength(s.Location.position, corners, d * NpcSteering.MaxCorners, s.CornerCount);
		}

		// --- Links ---------------------------------------------------------------------------------

		/// <summary>Finishes the link an agent stands on: it is placed on the link's far end and goes on along its corridor.</summary>
		internal void CompleteLink(int d)
		{
			NpcAgentState s = states[d];
			if (!s.Has(NpcAgentFlags.OnLink))
			{
				return;
			}
			s.Set(NpcAgentFlags.OnLink, false);
			s.Velocity = float3.zero;
			s.DesiredVelocity = float3.zero;
			if (EnsureWorld())
			{
				int next = s.LinkIndex + 1;
				NavLocation location = default;
				if (s.LinkIndex >= 0 && next < s.CorridorCount)
				{
					NavNode node = corridor[d * MaxCorridor + next];
					if (world.IsValid(node))
					{
						location = world.CreateLocation(s.LinkEnd, node);
					}
				}
				if (!world.IsValid(location))
				{
					location = world.MapLocation(s.LinkEnd, MapExtents(s.Radius, s.Height), s.AgentTypeId, s.AreaMask);
				}
				bool placed = world.IsValid(location);
				if (placed)
				{
					s.Location = location;
					if (s.LinkIndex >= 0 && next < s.CorridorCount)
					{
						s.CorridorHead = next;
					}
				}
				s.Set(NpcAgentFlags.OnMesh, placed);
			}
			s.LinkIndex = -1;
			if (s.Has(NpcAgentFlags.HasPath))
			{
				PullCorners(d, ref s);
			}
			states[d] = s;
		}

		// --- The tick --------------------------------------------------------------------------------

		/// <summary>
		/// Hands the system one agent's inputs for the coming tick. Called by the brain's body step instead of moving its
		/// transform; the agent is stepped when <see cref="Tick"/> runs.
		/// </summary>
		internal void Submit(int d, NpcAgentHandle handle, Vector3 bodyPosition, Vector3 extraVelocity, bool holdOwn, bool mayTurn, float minBodyY, bool passesDoors = false)
		{
			bool first = inputs[d].Tick != stepTick;
			inputs[d] = new NpcAgentInput
			{
				Tick = stepTick,
				BodyPosition = bodyPosition,
				ExtraVelocity = extraVelocity,
				MinBodyY = minBodyY,
				Control = (byte)((holdOwn ? NpcAgentInput.HoldOwn : 0) | (mayTurn ? NpcAgentInput.MayTurn : 0) |
					(passesDoors ? NpcAgentInput.PassesDoors : 0)),
			};
			if (first && submittedCount < submitted.Length)
			{
				submitted[submittedCount++] = handle;
			}
		}

		/// <summary>
		/// Squared speed the agent's body moved at on the last tick, (m/s)²; zero when it did not step or did not move.
		/// </summary>
		internal float MeasuredSpeedSqr(int d)
		{
			NpcAgentOutput output = outputs[d];
			return output.Tick == lastTick && lastTick != 0 && (output.Write & NpcAgentOutput.WritePosition) != 0 ? output.MeasuredSpeedSqr : 0f;
		}

		/// <summary>
		/// One network tick of movement: path searches, then every agent submitted since the last call is steered, moved
		/// along the NavMesh, put on the ground and written to its transform. Allocates nothing.
		/// </summary>
		public void Tick()
		{
			if (IsDisposed)
			{
				return;
			}
			int tick = stepTick++;
			ProcessPaths();
			StepAgents(tick);
			lastTick = tick;
			SearchBetweenTicks();
		}

		/// <summary>Steers, moves, grounds and writes every agent submitted for <paramref name="tick"/>.</summary>
		private void StepAgents(int tick)
		{
			int activeCount = 0;
			for (int i = 0; i < submittedCount; i++)
			{
				if (!slots.TryGetDense(submitted[i], out int d) || inputs[d].Tick != tick)
				{
					continue;
				}
				NpcAgentFlags flags = states[d].Flags;
				if ((flags & NpcAgentFlags.Enabled) == 0 || (flags & NpcAgentFlags.OnMesh) == 0)
				{
					continue;
				}
				active[activeCount++] = d;
			}
			submittedCount = 0;
			LastSteppedCount = activeCount;
			LastMovedCount = 0;
			if (activeCount == 0 || !worldReady)
			{
				return;
			}

			// Whatever is in flight is finished before the tick returns, even if a step below throws: the next tick reuses the arrays.
			inFlight = default;
			try
			{
				JobHandle steer = new NpcSteerJob
				{
					TickDelta = TickDelta,
					Tick = tick,
					MaxCorridor = MaxCorridor,
					ReplanAheadNodes = ReplanAheadNodes,
					Active = active,
					Inputs = inputs,
					Corridor = corridor,
					PortalLeft = portalLeft,
					PortalRight = portalRight,
					NodeIsLink = nodeIsLink,
					States = states,
					Corners = corners,
					Outputs = outputs,
					StepTargets = stepTargets,
					Moving = moving,
					Replan = replan,
				}.Schedule(activeCount, ParallelBatch);
				inFlight = steer;
				inFlight = new NpcCompactMovesJob
				{
					ActiveCount = activeCount,
					Active = active,
					Moving = moving,
					Replan = replan,
					StepTargets = stepTargets,
					States = states,
					MoveAgents = moveAgents,
					MoveLocations = moveLocations,
					MoveTargets = moveTargets,
					MoveMasks = moveMasks,
					ReplanAgents = replanAgents,
					Counts = counts,
				}.Schedule(steer);
				inFlight.Complete();

				int moves = counts[0];
				int replans = counts[1];
				for (int r = 0; r < replans; r++)
				{
					Replan(replanAgents[r], tick);
				}

				// A body whose polygon has gone (its scene's NavMesh unloaded) is off the mesh: the brain re-seats it.
				for (int j = 0; j < moves; j++)
				{
					if (world.IsValid(moveLocations[j]))
					{
						continue;
					}
					int d = moveAgents[j];
					NpcAgentState s = states[d];
					s.Set(NpcAgentFlags.OnMesh, false);
					states[d] = s;
					moves--;
					moveAgents[j] = moveAgents[moves];
					moveLocations[j] = moveLocations[moves];
					moveTargets[j] = moveTargets[moves];
					moveMasks[j] = moveMasks[moves];
					j--;
				}
				LastMovedCount = moves;

				JobHandle settled = default;
				if (moves > 0)
				{
					StopAtDoors(moves);
					world.MoveLocations(new NativeSlice<NavLocation>(moveLocations, 0, moves),
						new NativeSlice<Vector3>(moveTargets, 0, moves),
						new NativeSlice<int>(moveMasks, 0, moves));

					JobHandle probes = new NpcGroundRayJob
					{
						GroundMask = NpcGround.Mask,
						MoveAgents = moveAgents,
						MoveLocations = moveLocations,
						States = states,
						Commands = rays,
					}.Schedule(moves, ParallelBatch);
					inFlight = probes;
					JobHandle cast = RaycastCommand.ScheduleBatch(rays.GetSubArray(0, moves), hits.GetSubArray(0, moves), ParallelBatch, 1, probes);
					inFlight = cast;
					settled = new NpcSettleJob
					{
						TickDelta = TickDelta,
						MoveAgents = moveAgents,
						Hits = hits,
						States = states,
						Inputs = inputs,
						Outputs = outputs,
					}.Schedule(moves, ParallelBatch, cast);
					inFlight = settled;
				}

				inFlight = new NpcWriteBodiesJob
				{
					Tick = tick,
					TickDelta = TickDelta,
					Outputs = outputs,
					States = states,
				}.Schedule(bodies, settled);
			}
			finally
			{
				inFlight.Complete();
				inFlight = default;
			}
		}

		/// <summary>The shut doors as the jobs read them, and the <see cref="FishMMO.Shared.ShutDoors.Version"/> they were read at.</summary>
		private NativeArray<FishMMO.Shared.DoorLeaf> doorLeaves;
		private NativeArray<int2> doorScenes;
		private int doorSceneCount;
		private int doorVersion = -1;

		/// <summary>Brings this tick's steps back to this side of every shut door.</summary>
		private void StopAtDoors(int moves)
		{
			if (doorVersion != FishMMO.Shared.ShutDoors.Version)
			{
				IReadOnlyList<FishMMO.Shared.DoorLeaf> shut = FishMMO.Shared.ShutDoors.Leaves;
				IReadOnlyList<(PhysicsScene Scene, int Start, int Count)> copies = FishMMO.Shared.ShutDoors.Scenes;
				doorVersion = FishMMO.Shared.ShutDoors.Version;
				doorSceneCount = copies.Count;
				Fit(ref doorLeaves, shut.Count);
				Fit(ref doorScenes, copies.Count);
				for (int i = 0; i < shut.Count; i++)
				{
					doorLeaves[i] = shut[i];
				}
				for (int i = 0; i < copies.Count; i++)
				{
					doorScenes[i] = new int2(copies[i].Start, copies[i].Count);
				}
			}
			if (!doorLeaves.IsCreated)
			{
				// No door has ever shut here.
				return;
			}
			inFlight = new NpcDoorJob
			{
				Leaves = doorLeaves,
				Scenes = doorScenes,
				SceneCount = doorSceneCount,
				MoveAgents = moveAgents,
				MoveLocations = moveLocations,
				Inputs = inputs,
				MoveTargets = moveTargets,
				States = states,
			}.Schedule(moves, ParallelBatch);
			inFlight.Complete();
		}

		/// <summary>Makes room for a number of entries, twice as many as asked for.</summary>
		private static void Fit<T>(ref NativeArray<T> array, int count) where T : struct
		{
			if (count > (array.IsCreated ? array.Length : 0))
			{
				DisposeArray(ref array);
				array = new NativeArray<T>(count * 2, Allocator.Persistent);
			}
		}

		/// <summary>Frees every native array, the transform array and the query buffers.</summary>
		public void Dispose()
		{
			if (IsDisposed)
			{
				return;
			}
			inFlight.Complete();
			DisposeQueries();
			IsDisposed = true;
			if (bodies.isCreated)
			{
				bodies.Dispose();
			}
			DisposeArray(ref states);
			DisposeArray(ref inputs);
			DisposeArray(ref outputs);
			DisposeArray(ref corridor);
			DisposeArray(ref portalLeft);
			DisposeArray(ref portalRight);
			DisposeArray(ref nodeIsLink);
			DisposeArray(ref corners);
			DisposeArray(ref areaCosts);
			DisposeArray(ref active);
			DisposeArray(ref stepTargets);
			DisposeArray(ref moving);
			DisposeArray(ref replan);
			DisposeArray(ref moveAgents);
			DisposeArray(ref moveLocations);
			DisposeArray(ref moveTargets);
			DisposeArray(ref moveMasks);
			DisposeArray(ref replanAgents);
			DisposeArray(ref counts);
			DisposeArray(ref doorLeaves);
			DisposeArray(ref doorScenes);
			DisposeArray(ref rays);
			DisposeArray(ref hits);
			DisposeArray(ref linkVertices);
			DisposeArray(ref linkNeighbours);
			DisposeArray(ref linkEdges);
			for (int i = 0; i < QueryBufferCount; i++)
			{
				DisposeArray(ref searchResults[i]);
			}
		}

		private static void DisposeArray<T>(ref NativeArray<T> array) where T : struct
		{
			if (array.IsCreated)
			{
				array.Dispose();
			}
			array = default;
		}
	}
}
