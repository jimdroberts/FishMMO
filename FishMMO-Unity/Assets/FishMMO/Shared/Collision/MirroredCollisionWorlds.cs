using System;
using System.Collections.Generic;
using FishMMO.Shared;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;
using UnityEngine.Jobs;
using UnityEngine.SceneManagement;
using PhysicsCollider = Unity.Physics.Collider;
using PhysicsMaterial = Unity.Physics.Material;

namespace FishMMO.Collision
{
	/// <summary>What a body of a mirrored world stands for, to match it with the PhysX collider a query found.</summary>
	public enum BodyKind : byte
	{
		/// <summary>A terrain tile's heightfield.</summary>
		Terrain,
		/// <summary>A tree collider of a terrain tile (PhysX reports these as the tile's terrain collider).</summary>
		TerrainTree,
		/// <summary>A baked prop (PhysX holds these merged per streamed chunk).</summary>
		Prop,
		/// <summary>A collider of one loaded copy of the scene.</summary>
		Collider,
	}

	/// <summary>Where a mirrored body came from.</summary>
	public struct BodySource
	{
		public BodyKind Kind;
		/// <summary>Terrain tile index (terrain, tree) or collider index (copy world).</summary>
		public int Index;
	}

	/// <summary>A terrain tile's hole map, for rejecting hits inside holes (Unity Physics terrains have none).</summary>
	public struct TerrainHoles
	{
		/// <summary>Start of the tile's cells in the hole bytes; -1 when the body is not a terrain with holes.</summary>
		public int Offset;
		public int Resolution;
		public float3 Origin;
		public float2 CellSize;

		public static readonly TerrainHoles None = new TerrainHoles { Offset = -1 };
	}

	/// <summary>
	/// Work cut into short pieces, for doing a long build a little each frame. The steps hand back the jobs the next piece
	/// waits for, or none (default) where they may merely be interrupted. Disposing unfinished steps runs their clean-up.
	/// </summary>
	internal sealed class SteppedWork : IDisposable
	{
		private IEnumerator<JobHandle> steps;
		private JobHandle waitingFor;

		public SteppedWork(IEnumerator<JobHandle> steps)
		{
			this.steps = steps;
		}

		/// <summary>Main-thread time spent so far, the longest single call, and the calls that had something to do.</summary>
		public double Milliseconds { get; private set; }
		public double LongestMilliseconds { get; private set; }
		public int Calls { get; private set; }

		/// <summary>Goes on until <paramref name="budgetMilliseconds"/> is spent or jobs are still out; true once all is done.</summary>
		public bool Step(double budgetMilliseconds)
		{
			if (steps == null)
			{
				return true;
			}
			if (Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount == 0)
			{
				// A browser: nobody else would ever do them.
				waitingFor.Complete();
			}
			if (!waitingFor.IsCompleted)
			{
				return false;
			}
			long started = System.Diagnostics.Stopwatch.GetTimestamp();
			try
			{
				while (true)
				{
					waitingFor.Complete();
					waitingFor = default;
					if (!steps.MoveNext())
					{
						steps.Dispose();
						steps = null;
						return true;
					}
					waitingFor = steps.Current;
					if (!waitingFor.IsCompleted)
					{
						JobHandle.ScheduleBatchedJobs();
						return false;
					}
					if (Elapsed(started) >= budgetMilliseconds)
					{
						return false;
					}
				}
			}
			catch
			{
				Dispose();
				throw;
			}
			finally
			{
				double took = Elapsed(started);
				Milliseconds += took;
				LongestMilliseconds = System.Math.Max(LongestMilliseconds, took);
				Calls++;
			}
		}

		/// <summary>Does all that is left now, waiting for its jobs.</summary>
		public void Finish()
		{
			while (steps != null)
			{
				waitingFor.Complete();
				Step(double.PositiveInfinity);
			}
		}

		/// <summary>Runs every step of <paramref name="steps"/> now.</summary>
		public static void Run(IEnumerator<JobHandle> steps)
		{
			using (steps)
			{
				while (steps.MoveNext())
				{
					steps.Current.Complete();
				}
			}
		}

		private static double Elapsed(long started) =>
			(System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

		public void Dispose()
		{
			waitingFor.Complete();
			waitingFor = default;
			steps?.Dispose();
			steps = null;
		}
	}

	/// <summary>Collision shapes, built once and shared by every world that uses them.</summary>
	internal sealed class ShapeCache : IDisposable
	{
		private readonly Dictionary<(UnityEngine.Mesh mesh, int layer, float3 scale), BlobAssetReference<PhysicsCollider>> meshes =
			new Dictionary<(UnityEngine.Mesh, int, float3), BlobAssetReference<PhysicsCollider>>();
		/// <summary>Each single collider's shape, freed by <see cref="Release"/> or with the cache.</summary>
		private readonly Dictionary<UnityEngine.Collider, BlobAssetReference<PhysicsCollider>> primitives =
			new Dictionary<UnityEngine.Collider, BlobAssetReference<PhysicsCollider>>(FishMMO.Core.KeyComparers.For<UnityEngine.Collider>());
		private readonly List<BlobAssetReference<PhysicsCollider>> owned = new List<BlobAssetReference<PhysicsCollider>>();

		/// <summary>Shapes made (cache misses) since the cache was created.</summary>
		public long Created;

		public static CollisionFilter Layer(int layer) => new CollisionFilter { BelongsTo = 1u << layer, CollidesWith = ~0u, GroupIndex = 0 };

		public BlobAssetReference<PhysicsCollider> Own(BlobAssetReference<PhysicsCollider> blob)
		{
			owned.Add(blob);
			return blob;
		}

		/// <summary>True once the shape for this mesh, layer and scale is made (or known unreadable).</summary>
		public bool Has((UnityEngine.Mesh mesh, int layer, float3 scale) key) => meshes.ContainsKey(key);

		/// <summary>A mesh's triangles with <paramref name="scale"/> baked in (one shape per mesh, layer and scale).</summary>
		public BlobAssetReference<PhysicsCollider> MeshShape(UnityEngine.Mesh mesh, int layer, float3 scale)
		{
			if (meshes.TryGetValue((mesh, layer, scale), out BlobAssetReference<PhysicsCollider> blob))
			{
				return blob;
			}
			single.Clear();
			single.Add((mesh, layer, scale));
			BuildMeshShapes(single);
			return meshes[(mesh, layer, scale)];
		}

		private readonly List<(UnityEngine.Mesh mesh, int layer, float3 scale)> single = new List<(UnityEngine.Mesh, int, float3)>(1);
		private readonly List<(UnityEngine.Mesh mesh, int layer, float3 scale)> evict = new List<(UnityEngine.Mesh, int, float3)>();

		/// <summary>
		/// Disposes every mesh shape not in <paramref name="keep"/> (a streamed world's shapes it no longer reaches); the caller
		/// makes sure no world still uses them. Returns how many went.
		/// </summary>
		public int EvictMeshes(HashSet<(UnityEngine.Mesh mesh, int layer, float3 scale)> keep)
		{
			evict.Clear();
			foreach (KeyValuePair<(UnityEngine.Mesh mesh, int layer, float3 scale), BlobAssetReference<PhysicsCollider>> pair in meshes)
			{
				if (!keep.Contains(pair.Key))
				{
					evict.Add(pair.Key);
				}
			}
			if (evict.Count == 0)
			{
				return 0;
			}
			foreach ((UnityEngine.Mesh mesh, int layer, float3 scale) key in evict)
			{
				BlobAssetReference<PhysicsCollider> blob = meshes[key];
				meshes.Remove(key);
				if (blob.IsCreated)
				{
					blob.Dispose();
				}
			}
			return evict.Count;
		}

		/// <summary>Mesh shapes built per batch of jobs: bounds the Temp memory the builders hold at once.</summary>
		private const int MeshJobBatch = 128;

		/// <summary>
		/// Builds every shape in <paramref name="requests"/> not yet cached, in jobs. Unity Physics builds a mesh shape (and our
		/// vertex and triangle copies) in Temp memory; on the main thread that is only given back when the frame ends, so building
		/// thousands of shapes in one frame held all of it at once (the 1.6 GB spike of a scene's first build). A job's Temp
		/// memory goes back when the job ends.
		/// </summary>
		public void BuildMeshShapes(List<(UnityEngine.Mesh mesh, int layer, float3 scale)> requests) =>
			SteppedWork.Run(MeshShapeSteps(requests));

		/// <summary><see cref="BuildMeshShapes"/> in pieces (see <see cref="SteppedWork"/>): each waits for one batch of jobs.</summary>
		public IEnumerator<JobHandle> MeshShapeSteps(List<(UnityEngine.Mesh mesh, int layer, float3 scale)> requests)
		{
			var todo = new List<(UnityEngine.Mesh mesh, int layer, float3 scale)>();
			var todoMesh = new List<int>();
			var meshList = new List<UnityEngine.Mesh>();
			var meshIndex = new Dictionary<UnityEngine.Mesh, int>();
			var asked = new HashSet<(UnityEngine.Mesh mesh, int layer, float3 scale)>();
			for (int r = 0; r < requests.Count; ++r)
			{
				if ((r & 255) == 255)
				{
					yield return default;
				}
				(UnityEngine.Mesh mesh, int layer, float3 scale) request = requests[r];
				if (meshes.ContainsKey(request) || !asked.Add(request))
				{
					continue;
				}
				Created++;
				if (request.mesh == null || !request.mesh.isReadable)
				{
					meshes[request] = default;
					continue;
				}
				if (!meshIndex.TryGetValue(request.mesh, out int index))
				{
					index = meshList.Count;
					meshIndex[request.mesh] = index;
					meshList.Add(request.mesh);
				}
				todo.Add(request);
				todoMesh.Add(index);
			}
			if (todo.Count == 0)
			{
				yield break;
			}

			// Persistent, not TempJob: a build done a little each frame holds these for longer than TempJob memory may live.
			UnityEngine.Mesh.MeshDataArray data = UnityEngine.Mesh.AcquireReadOnlyMeshData(meshList);
			var results = new NativeArray<BlobAssetReference<PhysicsCollider>>(todo.Count, Allocator.Persistent);
			var handles = new NativeArray<JobHandle>(System.Math.Min(MeshJobBatch, todo.Count), Allocator.Persistent);
			JobHandle running = default;
			int stored = 0, scheduled = 0;
			try
			{
				while (scheduled < todo.Count)
				{
					int count = System.Math.Min(MeshJobBatch, todo.Count - scheduled);
					for (int i = 0; i < count; ++i)
					{
						(UnityEngine.Mesh mesh, int layer, float3 scale) request = todo[scheduled + i];
						handles[i] = new MeshShapeJob
						{
							Data = data,
							MeshIndex = todoMesh[scheduled + i],
							Scale = request.scale,
							Filter = Layer(request.layer),
							Results = results,
							Slot = scheduled + i,
						}.Schedule();
					}
					running = JobHandle.CombineDependencies(handles.GetSubArray(0, count));
					scheduled += count;
					yield return running;
					stored = StoreMeshShapes(todo, results, stored, scheduled);
				}
			}
			finally
			{
				// Also when given up half way: what the last jobs made still has to be kept, or nothing would free it.
				running.Complete();
				StoreMeshShapes(todo, results, stored, scheduled);
				handles.Dispose();
				results.Dispose();
				data.Dispose();
			}
		}

		/// <summary>Keeps the shapes made for <paramref name="todo"/> from <paramref name="from"/> up to <paramref name="to"/>; returns <paramref name="to"/>.</summary>
		private int StoreMeshShapes(List<(UnityEngine.Mesh mesh, int layer, float3 scale)> todo, NativeArray<BlobAssetReference<PhysicsCollider>> results, int from, int to)
		{
			for (int i = from; i < to; ++i)
			{
				if (meshes.ContainsKey(todo[i]))
				{
					// Wanted at once by someone else while these jobs were out, and in use since.
					if (results[i].IsCreated)
					{
						results[i].Dispose();
					}
					continue;
				}
				// Held by the mesh table alone (not owned): eviction and Dispose free it from there.
				meshes[todo[i]] = results[i];
			}
			return to;
		}

		/// <summary>One mesh shape, built off the main thread (see <see cref="BuildMeshShapes"/>).</summary>
		private struct MeshShapeJob : Unity.Jobs.IJob
		{
			[Unity.Collections.ReadOnly] public UnityEngine.Mesh.MeshDataArray Data;
			public int MeshIndex;
			public float3 Scale;
			public CollisionFilter Filter;
			/// <summary>Shared by the batch; each job writes its own slot only.</summary>
			[Unity.Collections.LowLevel.Unsafe.NativeDisableContainerSafetyRestriction]
			public NativeArray<BlobAssetReference<PhysicsCollider>> Results;
			public int Slot;

			public void Execute()
			{
				UnityEngine.Mesh.MeshData md = Data[MeshIndex];
				var vertices = new NativeArray<Vector3>(md.vertexCount, Allocator.Temp);
				md.GetVertices(vertices);
				var points = new NativeArray<float3>(vertices.Length, Allocator.Temp);
				for (int i = 0; i < vertices.Length; ++i)
				{
					points[i] = (float3)vertices[i] * Scale;
				}
				// A mirrored scale turns the triangles inside out: flip them back, as PhysX does for a negative scale.
				bool flip = Scale.x * Scale.y * Scale.z < 0f;
				int total = 0;
				for (int sub = 0; sub < md.subMeshCount; ++sub)
				{
					total += md.GetSubMesh(sub).indexCount;
				}
				var triangles = new NativeArray<int3>(total / 3, Allocator.Temp);
				int t = 0;
				for (int sub = 0; sub < md.subMeshCount; ++sub)
				{
					var indices = new NativeArray<int>(md.GetSubMesh(sub).indexCount, Allocator.Temp);
					md.GetIndices(indices, sub);
					for (int i = 0; i + 2 < indices.Length; i += 3)
					{
						triangles[t++] = flip ? new int3(indices[i], indices[i + 2], indices[i + 1]) : new int3(indices[i], indices[i + 1], indices[i + 2]);
					}
				}
				Results[Slot] = t > 0 && points.Length > 0
					? Unity.Physics.MeshCollider.Create(points, triangles.GetSubArray(0, t), Filter, PhysicsMaterial.Default)
					: default;
			}
		}

		/// <summary>Builds a terrain tile's heightfield into <paramref name="result"/>, in a job for the same reason as the mesh shapes (its Temp copy).</summary>
		public static JobHandle ScheduleTerrainShape(NativeArray<float> heights, int2 size, float3 scale, CollisionFilter filter, bool flip,
			NativeArray<BlobAssetReference<PhysicsCollider>> result) =>
			new TerrainShapeJob { Heights = heights, Size = size, Scale = scale, Filter = filter, Flip = flip, Result = result }.Schedule();

		private struct TerrainShapeJob : Unity.Jobs.IJob
		{
			// Not [ReadOnly]: TerrainCollider.Create asks for write access to the heights (safety checks throw otherwise).
			public NativeArray<float> Heights;
			public int2 Size;
			public float3 Scale;
			public CollisionFilter Filter;
			public bool Flip;
			public NativeArray<BlobAssetReference<PhysicsCollider>> Result;

			public void Execute()
			{
				Result[0] = Unity.Physics.TerrainCollider.Create(Heights, Size, Scale, Unity.Physics.TerrainCollider.CollisionMethod.Triangles, Filter,
					PhysicsMaterial.Default, Flip);
			}
		}

		/// <summary>
		/// A box, sphere or capsule collider's shape in its transform's frame, with the transform's scale baked in (the body
		/// then carries position and rotation only). Invalid for other kinds.
		/// </summary>
		public BlobAssetReference<PhysicsCollider> Primitive(UnityEngine.Collider collider)
		{
			if (primitives.TryGetValue(collider, out BlobAssetReference<PhysicsCollider> blob))
			{
				return blob;
			}
			Created++;
			blob = default;
			float3 scale = collider.transform.lossyScale;
			CollisionFilter filter = Layer(collider.gameObject.layer);
			switch (collider)
			{
				case UnityEngine.BoxCollider box:
					blob = Unity.Physics.BoxCollider.Create(new BoxGeometry
					{
						Center = (float3)box.center * scale,
						Orientation = quaternion.identity,
						Size = math.abs((float3)box.size * scale),
						BevelRadius = 0f,
					}, filter, PhysicsMaterial.Default);
					break;
				case UnityEngine.SphereCollider sphere:
					blob = Unity.Physics.SphereCollider.Create(new SphereGeometry
					{
						Center = (float3)sphere.center * scale,
						Radius = sphere.radius * math.cmax(math.abs(scale)),
					}, filter, PhysicsMaterial.Default);
					break;
				case UnityEngine.CapsuleCollider capsule:
					blob = Capsule(capsule.center, capsule.radius, capsule.height, capsule.direction, scale, filter);
					break;
			}
			primitives[collider] = blob;
			return blob;
		}

		/// <summary>A Unity capsule (centre, radius, full height along one axis) under a scale, as PhysX scales it.</summary>
		public static BlobAssetReference<PhysicsCollider> Capsule(Vector3 center, float radius, float height, int direction, float3 scale,
			CollisionFilter filter)
		{
			scale = math.abs(scale);
			float axisScale = scale[direction];
			float radiusScale = math.max(scale[(direction + 1) % 3], scale[(direction + 2) % 3]);
			float r = radius * radiusScale;
			float half = math.max(0f, height * axisScale * 0.5f - r);
			float3 axis = float3.zero;
			axis[direction] = half;
			float3 c = (float3)center * scale;
			return Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry { Vertex0 = c - axis, Vertex1 = c + axis, Radius = r },
				filter, PhysicsMaterial.Default);
		}

		/// <summary>How many worlds use each mesh shape handed out by <see cref="UseMesh"/>.</summary>
		private readonly Dictionary<(UnityEngine.Mesh mesh, int layer, float3 scale), int> meshUsers =
			new Dictionary<(UnityEngine.Mesh, int, float3), int>();

		/// <summary>Counts <paramref name="user"/> among the users of a mesh shape; <see cref="Release"/> lets go of it.</summary>
		public void UseMesh((UnityEngine.Mesh mesh, int layer, float3 scale) key, HashSet<(UnityEngine.Mesh mesh, int layer, float3 scale)> user)
		{
			if (user.Add(key))
			{
				meshUsers.TryGetValue(key, out int users);
				meshUsers[key] = users + 1;
			}
		}

		/// <summary>
		/// Lets go of what a world used, once the world itself is gone: its colliders' own shapes, and the mesh shapes nothing
		/// else uses. A server opens and closes scenes for as long as it runs, and every copy brings its own colliders.
		/// </summary>
		public void Release(HashSet<UnityEngine.Collider> colliders, HashSet<(UnityEngine.Mesh mesh, int layer, float3 scale)> user)
		{
			foreach (UnityEngine.Collider collider in colliders)
			{
				ReleasePrimitive(collider);
			}
			colliders.Clear();
			foreach ((UnityEngine.Mesh mesh, int layer, float3 scale) key in user)
			{
				int users = meshUsers[key] - 1;
				if (users > 0)
				{
					meshUsers[key] = users;
					continue;
				}
				meshUsers.Remove(key);
				if (meshes.TryGetValue(key, out BlobAssetReference<PhysicsCollider> blob))
				{
					meshes.Remove(key);
					if (blob.IsCreated)
					{
						blob.Dispose();
					}
				}
			}
			user.Clear();
		}

		/// <summary>Frees a collider's own shape. No world may hold it any more.</summary>
		public void ReleasePrimitive(UnityEngine.Collider collider)
		{
			// A destroyed collider is still the key it was.
			if (primitives.TryGetValue(collider, out BlobAssetReference<PhysicsCollider> blob))
			{
				primitives.Remove(collider);
				if (blob.IsCreated)
				{
					blob.Dispose();
				}
			}
		}

		/// <summary>Shapes held now: of single colliders, and of meshes.</summary>
		public (int primitives, int meshes) Held => (primitives.Count, meshes.Count);

		public void Dispose()
		{
			foreach (BlobAssetReference<PhysicsCollider> blob in primitives.Values)
			{
				if (blob.IsCreated)
				{
					blob.Dispose();
				}
			}
			meshUsers.Clear();
			foreach (BlobAssetReference<PhysicsCollider> blob in owned)
			{
				if (blob.IsCreated)
				{
					blob.Dispose();
				}
			}
			owned.Clear();
			foreach (BlobAssetReference<PhysicsCollider> blob in meshes.Values)
			{
				if (blob.IsCreated)
				{
					blob.Dispose();
				}
			}
			meshes.Clear();
			primitives.Clear();
		}
	}

	/// <summary>Builds a world of static bodies from a list (Unity Physics worlds built by hand, no Entities world).</summary>
	internal static class WorldBuilder
	{
		public static readonly float3 Gravity = new float3(0f, -9.81f, 0f);

		public static RigidBody Body(BlobAssetReference<PhysicsCollider> shape, float3 position, quaternion rotation, float scale = 1f) =>
			new RigidBody
			{
				Collider = shape,
				WorldFromBody = new RigidTransform(rotation, position),
				Entity = Entity.Null,
				Scale = scale,
				CustomTags = 0,
			};

		public static PhysicsWorld Build(List<RigidBody> bodies)
		{
			var world = new PhysicsWorld(bodies.Count, 0, 0);
			NativeArray<RigidBody> statics = world.StaticBodies;
			for (int i = 0; i < bodies.Count; ++i)
			{
				statics[i] = bodies[i];
			}
			world.CollisionWorld.BuildBroadphase(ref world, 1f / 30f, Gravity);
			return world;
		}

		/// <summary>The same world with its tree built in one job: it may be read once the job is done. <paramref name="buildStaticTree"/> holds 1 until then.</summary>
		public static PhysicsWorld ScheduleBuild(NativeArray<RigidBody> bodies, NativeReference<int> buildStaticTree, out JobHandle job)
		{
			var world = new PhysicsWorld(bodies.Length, 0, 0);
			if (bodies.Length == 0)
			{
				world.CollisionWorld.BuildBroadphase(ref world, 1f / 30f, Gravity);
				job = default;
				return world;
			}
			world.StaticBodies.CopyFrom(bodies);
			job = world.CollisionWorld.ScheduleBuildBroadphaseJobs(ref world, 1f / 30f, Gravity, buildStaticTree.AsReadOnly(), default, multiThreaded: false);
			return world;
		}

		/// <summary>
		/// With Unity's safety checks (the editor), an array a finished job wrote stays marked as that job's until the main
		/// thread next reads it, and a worker that reads it first is refused. One ray through the first body reads them all.
		/// </summary>
		[System.Diagnostics.Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
		public static void LetWorkersRead(in PhysicsWorld world)
		{
			if (world.NumStaticBodies > 0)
			{
				Aabb first = world.StaticBodies[0].CalculateAabb();
				world.CollisionWorld.CastRay(new RaycastInput { Start = first.Min, End = first.Max, Filter = CollisionFilter.Default });
			}
		}
	}

	/// <summary>
	/// The static collision of one scene asset (terrain tiles with their trees and holes, baked props). Whole (<see cref="Build"/>),
	/// it is built once and shared by every loaded copy of that scene: stacked copies sit at the same coordinates. Streamed
	/// (<see cref="BuildStreamed"/>, the client), it holds only what lies near the points motors query from, rebuilt as they
	/// move (<see cref="Cover"/>), and lets go of the shapes it no longer reaches.
	/// </summary>
	/// <remarks>
	/// Each body has a key (<see cref="Keys"/>): its place among all of the scene's terrain tiles, trees and props, the same
	/// whatever part of the scene is built, so a body keeps its identity across rebuilds. Whole and streamed worlds build the
	/// same shapes at the same poses: queries inside the streamed part answer as the whole world does.
	/// </remarks>
	public sealed class SceneAssetCollisionWorld : IDisposable
	{
		/// <summary>Flip the terrain cells' inner diagonals (to match how PhysX splits a heightfield cell).</summary>
		public static bool FlipTerrainDiagonals;

		/// <summary>Rows of a heightmap or hole map read at a time (keeps each managed read to a few megabytes).</summary>
		private const int StripRows = 128;

		/// <summary>A streamed world's grid, metres: focus points snap to its cells, and a query within a cell of a focus's edge moves it.</summary>
		public const float CellMetres = 32f;

		/// <summary>How long a streamed world keeps a focus no query has come near, seconds.</summary>
		public static float FocusSeconds = 5f;

		/// <summary>
		/// How far beyond a streamed world's radius prop shapes are made ahead of need, metres, a few each tick
		/// (<see cref="Pump"/>): a focus moves on once a query is a cell short of the radius, so the next world's props lie
		/// within about the radius, less a cell, plus a cell's diagonal of the old focus.
		/// </summary>
		public static float PrefetchMetres = 96f;

		/// <summary>How far a tree's capsule can reach from its root, metres (for the streamed world's reach test).</summary>
		private const float TreeReach = 16f;

		public PhysicsWorld World;
		public readonly List<BodySource> Sources = new List<BodySource>();
		/// <summary>Each built terrain tile's position: identifies the tile across stacked copies.</summary>
		public readonly List<Vector3> TerrainPositions = new List<Vector3>();
		/// <summary>Each prop body's set and instance (diagnostics); empty for other bodies.</summary>
		public readonly List<(ScenePropCollisionSet set, int instance)> PropOf = new List<(ScenePropCollisionSet, int)>();
		/// <summary>Each body's key (see the remarks).</summary>
		public readonly List<int> Keys = new List<int>();
		public NativeArray<TerrainHoles> Holes;
		public NativeArray<byte> HoleCells;
		public int Terrains, TerrainTrees, TreesSkipped, Props, PropsSkipped, BakedScaleProps;
		public double BuildMilliseconds;

		/// <summary>Bumped by every build: worlds read before it are stale.</summary>
		public int Version { get; private set; }

		/// <summary>True for a world that holds only what is near its focus points.</summary>
		public bool Streamed => radius > 0f;

		/// <summary>Streamed builds so far, their total time, and the shapes and tiles let go.</summary>
		public long StreamBuilds;
		public double StreamMilliseconds;
		public long ShapesEvicted, TilesEvicted;
		/// <summary>The longest streamed build with something to hold, ms (a client's worst hitch from it).</summary>
		public double WorstStreamMilliseconds;
		/// <summary>Terrain tile shapes built (each a heightmap read and a shape), their total time, and the last tile's heightmap resolution.</summary>
		public int TilesBuilt, TileResolution;
		public double TileMilliseconds;
		/// <summary>The first streamed build with something to hold (it makes every near shape itself), ms.</summary>
		public double FirstStreamMilliseconds;
		/// <summary>Streamed builds after the first: count, total and worst, ms (the hitches a walking character meets).</summary>
		public long LaterBuilds;
		public double LaterMilliseconds, WorstLaterMilliseconds;

		/// <summary>The parts of a build, in order (see <see cref="PhaseNames"/>).</summary>
		private const int PhaseCount = 7;
		private static readonly string[] PhaseNames = { "scan", "shapes", "terrain", "props", "world", "index", "evict" };
		/// <summary>Each part's total over the later builds, and its time in the worst later build, ms.</summary>
		private readonly double[] laterPhaseMilliseconds = new double[PhaseCount];
		private readonly double[] worstPhaseMilliseconds = new double[PhaseCount];
		private readonly double[] phaseMilliseconds = new double[PhaseCount];
		private long phaseStarted;

		/// <summary>The build under way (<see cref="Begin"/>), and when it was last left.</summary>
		private SteppedWork stepped;
		private long steppedLeft;

		/// <summary>True once the world may be read.</summary>
		public bool Ready => built && stepped == null;

		/// <summary>The scene it is being built from (<see cref="Begin"/>).</summary>
		internal bool IsBuildingFrom(Scene scene) => stepped != null && scenes.Contains(scene);

		/// <summary>How a build done a little at a time went: its calls, and the longest, ms.</summary>
		public int StepCalls { get; private set; }
		public double LongestStepMilliseconds { get; private set; }

		private void StartPhases()
		{
			System.Array.Clear(phaseMilliseconds, 0, PhaseCount);
			phaseStarted = System.Diagnostics.Stopwatch.GetTimestamp();
		}

		private void EndPhase(int phase)
		{
			long now = System.Diagnostics.Stopwatch.GetTimestamp();
			phaseMilliseconds[phase] += (now - phaseStarted) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
			phaseStarted = now;
		}

		private struct Focus
		{
			public float2 Center;
			public float LastUsed;
		}

		private struct Tile
		{
			public BlobAssetReference<PhysicsCollider> Shape;
			/// <summary>1 per hole cell; null when the tile has no hole.</summary>
			public byte[] HoleCells;
			public int HoleResolution;
		}

		/// <summary>The scenes whose static collision this world holds: one, or (a client's streamed world) every scene loaded into one physics scene.</summary>
		private readonly List<Scene> scenes = new List<Scene>();
		private readonly float radius;
		private readonly List<Focus> focuses = new List<Focus>();
		private readonly ShapeCache shapes = new ShapeCache();
		private readonly Dictionary<int, int> indexOfKey = new Dictionary<int, int>(FishMMO.Core.KeyComparers.Int);
		private readonly Dictionary<int, Tile> tiles = new Dictionary<int, Tile>(FishMMO.Core.KeyComparers.Int);
		private readonly Dictionary<(GameObject prefab, float width, float height, int layer), BlobAssetReference<PhysicsCollider>> treeShapes =
			new Dictionary<(GameObject, float, float, int), BlobAssetReference<PhysicsCollider>>();
		private readonly Dictionary<UnityEngine.Mesh, float> meshReach = new Dictionary<UnityEngine.Mesh, float>();
		private bool built;

		private SceneAssetCollisionWorld(List<Scene> scenes, float radius)
		{
			this.scenes.AddRange(scenes);
			this.radius = radius;
		}

		/// <summary>The whole scene's static collision.</summary>
		public static SceneAssetCollisionWorld Build(Scene scene)
		{
			var result = new SceneAssetCollisionWorld(new List<Scene> { scene }, 0f);
			result.Rebuild();
			return result;
		}

		/// <summary>The whole scene's static collision, to be built a little at a time (<see cref="Step"/>) and read once <see cref="Ready"/>.</summary>
		public static SceneAssetCollisionWorld Begin(Scene scene)
		{
			var result = new SceneAssetCollisionWorld(new List<Scene> { scene }, 0f);
			result.StartPhases();
			result.steppedLeft = System.Diagnostics.Stopwatch.GetTimestamp();
			result.stepped = new SteppedWork(result.BuildSteps());
			return result;
		}

		/// <summary>Goes on with a build begun with <see cref="Begin"/> for about <paramref name="budgetMilliseconds"/>; true once <see cref="Ready"/>.</summary>
		public bool Step(double budgetMilliseconds)
		{
			if (stepped == null)
			{
				return built;
			}
			// The time between two calls belongs to no part of the build.
			phaseStarted += System.Diagnostics.Stopwatch.GetTimestamp() - steppedLeft;
			bool done = stepped.Step(budgetMilliseconds);
			steppedLeft = System.Diagnostics.Stopwatch.GetTimestamp();
			if (done)
			{
				EndStepped();
			}
			return done;
		}

		/// <summary>Builds what is left of it now.</summary>
		public void Finish()
		{
			if (stepped != null)
			{
				phaseStarted += System.Diagnostics.Stopwatch.GetTimestamp() - steppedLeft;
				stepped.Finish();
				EndStepped();
			}
		}

		private void EndStepped()
		{
			BuildMilliseconds = stepped.Milliseconds;
			LongestStepMilliseconds = stepped.LongestMilliseconds;
			StepCalls = stepped.Calls;
			stepped = null;
		}

		/// <summary>A streamed world holding what lies within <paramref name="radius"/> metres of the points queried from; empty until the first <see cref="Cover"/>.</summary>
		public static SceneAssetCollisionWorld BuildStreamed(Scene scene, float radius) => BuildStreamed(new List<Scene> { scene }, radius);

		/// <summary>A streamed world over several scenes (all those one physics scene simulates).</summary>
		public static SceneAssetCollisionWorld BuildStreamed(List<Scene> scenes, float radius)
		{
			var result = new SceneAssetCollisionWorld(scenes, math.max(radius, 2f * CellMetres));
			result.Rebuild();
			return result;
		}

		/// <summary>Changes the scenes held (one loaded or unloaded) and builds again. Keys are only stable while the scenes stay the same.</summary>
		public void SetScenes(List<Scene> list)
		{
			scenes.Clear();
			scenes.AddRange(list);
			rootSources = null;
			Rebuild();
		}

		/// <summary>One root object's terrain colliders and its props, flattened, in hierarchy order.</summary>
		private struct RootSources
		{
			public UnityEngine.TerrainCollider[] Terrains;
			/// <summary>Every prop instance with a valid prototype, in key order.</summary>
			public PropEntry[] Props;
			/// <summary>Keys the root's props take (instances with a bad prototype take one too).</summary>
			public int PropKeys;
		}

		/// <summary>One prop instance as a build reads it: worked out once per set of scenes, so a build's passes are plain arithmetic.</summary>
		private struct PropEntry
		{
			public float3 Position;
			public quaternion Rotation;
			/// <summary>How far its shape reaches from its position, metres.</summary>
			public float Reach;
			public (UnityEngine.Mesh mesh, int layer, float3 scale) ShapeKey;
			/// <summary>The body's scale: the instance's uniform scale, or 1 when the scale is baked into the shape.</summary>
			public float BodyScale;
			public bool Uniform;
			/// <summary>Its key less the first key of the root's props.</summary>
			public int KeyOffset;
			public ScenePropCollisionSet Set;
			public int Instance;
		}

		private List<RootSources> rootSources;

		/// <summary>
		/// The scenes' terrain colliders and prop owners, searched for once per set of scenes: a streamed world builds again as
		/// its characters move, and searching a whole generated scene's hierarchy each time was most of a build.
		/// </summary>
		private IEnumerator<JobHandle> CollisionSourceSteps()
		{
			if (rootSources != null)
			{
				yield break;
			}
			var found = new List<RootSources>();
			foreach (Scene scene in scenes)
			{
				if (!scene.IsValid() || !scene.isLoaded)
				{
					continue;
				}
				foreach (GameObject root in scene.GetRootGameObjects())
				{
					yield return default;
					if (root == null)
					{
						// Gone since the last step: scenery is not removed, so it held none of it.
						continue;
					}
					var props = new List<PropEntry>();
					int keys = 0;
					UnityEngine.TerrainCollider[] terrains = root.GetComponentsInChildren<UnityEngine.TerrainCollider>(true);
					foreach (ScenePropColliders owner in root.GetComponentsInChildren<ScenePropColliders>(true))
					{
						foreach (ScenePropCollisionSet set in owner.Sets)
						{
							if (set == null)
							{
								continue;
							}
							ScenePropCollisionSet.Instance[] instances = set.Instances;
							ScenePropCollisionSet.Prototype[] prototypes = set.Prototypes;
							for (int instanceIndex = 0; instanceIndex < instances.Length; ++instanceIndex)
							{
								int offset = keys++;
								if ((offset & 511) == 511)
								{
									yield return default;
								}
								ScenePropCollisionSet.Instance instance = instances[instanceIndex];
								if (instance.Prototype < 0 || instance.Prototype >= prototypes.Length)
								{
									continue;
								}
								ScenePropCollisionSet.Prototype prototype = prototypes[instance.Prototype];
								float3 scale = instance.Scale;
								bool uniform = scale.x > 0f && scale.x == scale.y && scale.y == scale.z;
								props.Add(new PropEntry
								{
									Position = instance.Position,
									Rotation = instance.Rotation,
									Reach = ReachOf(prototype.Mesh) * math.cmax(math.abs(scale)),
									ShapeKey = (prototype.Mesh, prototype.Layer, uniform ? new float3(1f) : scale),
									BodyScale = uniform ? scale.x : 1f,
									Uniform = uniform,
									KeyOffset = offset,
									Set = set,
									Instance = instanceIndex,
								});
							}
						}
					}
					found.Add(new RootSources
					{
						Terrains = terrains,
						Props = props.ToArray(),
						PropKeys = keys,
					});
				}
			}
			rootSources = found;
		}

		/// <summary>The body with this key in the world as built now; false when it is not built.</summary>
		public bool TryIndexOf(int key, out int index) => indexOfKey.TryGetValue(key, out index);

		/// <summary>
		/// Makes sure a streamed world holds everything within reach of a query from <paramref name="position"/> (at least a
		/// <see cref="CellMetres"/> margin short of its radius); rebuilds round a new focus when it does not. True when it rebuilt.
		/// A whole world always covers.
		/// </summary>
		public bool Cover(float3 position)
		{
			if (!Streamed)
			{
				return false;
			}
			float2 point = position.xz;
			float inner = radius - CellMetres;
			float now = Time.realtimeSinceStartup;
			for (int i = 0; i < focuses.Count; ++i)
			{
				if (math.distancesq(point, focuses[i].Center) <= inner * inner)
				{
					Focus focus = focuses[i];
					focus.LastUsed = now;
					focuses[i] = focus;
					return false;
				}
			}
			for (int i = focuses.Count - 1; i >= 0; --i)
			{
				if (now - focuses[i].LastUsed > FocusSeconds)
				{
					focuses.RemoveAt(i);
				}
			}
			focuses.Add(new Focus { Center = (math.floor(point / CellMetres) + 0.5f) * CellMetres, LastUsed = now });
			Rebuild();
			return true;
		}

		/// <summary>Whether something at <paramref name="position"/> reaching <paramref name="reach"/> metres is near a focus (always, whole).</summary>
		private bool Near(float3 position, float reach)
		{
			if (!Streamed)
			{
				return true;
			}
			float limit = radius + reach;
			for (int i = 0; i < focuses.Count; ++i)
			{
				if (math.distancesq(position.xz, focuses[i].Center) <= limit * limit)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>The distance from <paramref name="position"/> to the nearest focus, metres (0 for a whole world, infinity with no focus).</summary>
		private float FocusDistance(float3 position)
		{
			if (!Streamed)
			{
				return 0f;
			}
			float nearest = float.PositiveInfinity;
			for (int i = 0; i < focuses.Count; ++i)
			{
				nearest = math.min(nearest, math.distancesq(position.xz, focuses[i].Center));
			}
			return math.sqrt(nearest);
		}

		/// <summary>Whether a terrain tile's square is near a focus (always, whole).</summary>
		private bool NearTile(Vector3 origin, Vector3 size)
		{
			if (!Streamed)
			{
				return true;
			}
			float2 min = new float2(origin.x, origin.z);
			float2 max = min + new float2(size.x, size.z);
			for (int i = 0; i < focuses.Count; ++i)
			{
				float2 nearest = math.clamp(focuses[i].Center, min, max);
				if (math.distancesq(nearest, focuses[i].Center) <= radius * radius)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>How far a mesh reaches from its origin, unscaled.</summary>
		private float ReachOf(UnityEngine.Mesh mesh)
		{
			if (mesh == null)
			{
				return 0f;
			}
			if (!meshReach.TryGetValue(mesh, out float reach))
			{
				Bounds bounds = mesh.bounds;
				reach = bounds.center.magnitude + bounds.extents.magnitude;
				meshReach[mesh] = reach;
			}
			return reach;
		}

		private void Rebuild()
		{
			var started = System.Diagnostics.Stopwatch.StartNew();
			StartPhases();
			bool firstWithFocus = Streamed && focuses.Count > 0 && (!built || World.NumBodies == 0);
			SteppedWork.Run(BuildSteps());
			double took = started.Elapsed.TotalMilliseconds;
			BuildMilliseconds = took;
			if (!Streamed)
			{
				return;
			}
			StreamBuilds++;
			StreamMilliseconds += took;
			if (focuses.Count > 0)
			{
				WorstStreamMilliseconds = System.Math.Max(WorstStreamMilliseconds, took);
				if (firstWithFocus)
				{
					FirstStreamMilliseconds = took;
				}
				else
				{
					LaterBuilds++;
					LaterMilliseconds += took;
					for (int i = 0; i < PhaseCount; ++i)
					{
						laterPhaseMilliseconds[i] += phaseMilliseconds[i];
					}
					if (took > WorstLaterMilliseconds)
					{
						WorstLaterMilliseconds = took;
						System.Array.Copy(phaseMilliseconds, worstPhaseMilliseconds, PhaseCount);
					}
				}
			}
		}

		/// <summary>
		/// A build in pieces of a fraction of a millisecond each, with the long parts in jobs. A streamed world runs them all at
		/// once; a whole one may be stepped (<see cref="Begin"/>), as nothing reads it before it is ready.
		/// </summary>
		private IEnumerator<JobHandle> BuildSteps()
		{
			var bodies = new NativeList<RigidBody>(0, Allocator.Persistent);
			var holes = new NativeList<TerrainHoles>(0, Allocator.Persistent);
			var holeCells = new NativeList<byte>(0, Allocator.Persistent);
			var one = new NativeReference<int>(1, Allocator.Persistent);
			PhysicsWorld next = default;
			bool nextUnused = false;
			JobHandle tree = default;
			try
			{
				HashSet<(UnityEngine.Mesh mesh, int layer, float3 scale)> keep = Streamed ? new HashSet<(UnityEngine.Mesh, int, float3)>() : null;
				HashSet<int> keepTiles = Streamed ? new HashSet<int>() : null;
				Sources.Clear();
				TerrainPositions.Clear();
				PropOf.Clear();
				Keys.Clear();
				Terrains = TerrainTrees = TreesSkipped = Props = PropsSkipped = BakedScaleProps = 0;

				using (IEnumerator<JobHandle> sources = CollisionSourceSteps())
				{
					while (sources.MoveNext())
					{
						yield return sources.Current;
					}
				}
				List<RootSources> roots = rootSources;
				// Every prop shape first, in parallel jobs; the loop below then finds each in the cache.
				var propShapes = new List<(UnityEngine.Mesh mesh, int layer, float3 scale)>();
				float prefetch = Streamed ? PrefetchMetres : 0f;
				pending.Clear();
				pendingSet.Clear();
				nearProps.Clear();
				nearPropsEnd.Clear();
				for (int r = 0; r < roots.Count; ++r)
				{
					if (focuses.Count > 0 || !Streamed)
					{
						PropEntry[] props = roots[r].Props;
						for (int i = 0; i < props.Length; ++i)
						{
							if ((i & 2047) == 2047)
							{
								yield return default;
							}
							float beyond = FocusDistance(props[i].Position) - radius - props[i].Reach;
							if (beyond > prefetch)
							{
								continue;
							}
							if (beyond <= 0f)
							{
								nearProps.Add(i);
								propShapes.Add(props[i].ShapeKey);
							}
							else
							{
								// Beyond the world, within the next one's reach: kept, and built a little each tick (Pump).
								var shapeKey = props[i].ShapeKey;
								keep.Add(shapeKey);
								if (!shapes.Has(shapeKey) && pendingSet.Add(shapeKey))
								{
									pending.Enqueue(shapeKey);
								}
							}
						}
					}
					nearPropsEnd.Add(nearProps.Count);
				}
				EndPhase(0);
				if (built && World.NumBodies > 0)
				{
					foreach ((UnityEngine.Mesh mesh, int layer, float3 scale) needed in propShapes)
					{
						if (!shapes.Has(needed))
						{
							ShapesMadeInBuilds++;
						}
					}
				}
				using (IEnumerator<JobHandle> making = shapes.MeshShapeSteps(propShapes))
				{
					while (making.MoveNext())
					{
						yield return making.Current;
					}
				}
				EndPhase(1);

				int key = 0;
				for (int r = 0; r < roots.Count; ++r)
				{
					RootSources root = roots[r];
					foreach (UnityEngine.TerrainCollider terrainCollider in root.Terrains)
					{
						if (terrainCollider == null || !terrainCollider.enabled || !terrainCollider.gameObject.activeInHierarchy || terrainCollider.terrainData == null)
						{
							continue;
						}
						TerrainData data = terrainCollider.terrainData;
						int tileKey = key++;
						Vector3 origin = terrainCollider.transform.position;
						int layer = terrainCollider.gameObject.layer;
						int treeCount = data.treeInstanceCount;
						if (!NearTile(origin, data.size))
						{
							key += treeCount; // its trees keep their keys
							continue;
						}
						keepTiles?.Add(tileKey);
						int terrainIndex = TerrainPositions.Count;
						TerrainPositions.Add(origin);
						if (!tiles.ContainsKey(tileKey))
						{
							using (IEnumerator<JobHandle> making = TileSteps(tileKey, data, layer))
							{
								while (making.MoveNext())
								{
									yield return making.Current;
								}
							}
						}
						Tile tile = tiles[tileKey];
						bodies.Add(WorldBuilder.Body(tile.Shape, origin, quaternion.identity));
						Keys.Add(tileKey);
						Sources.Add(new BodySource { Kind = BodyKind.Terrain, Index = terrainIndex });
						Terrains++;
						TerrainHoles tileHoles = TerrainHoles.None;
						if (tile.HoleCells != null)
						{
							tileHoles = new TerrainHoles
							{
								Offset = holeCells.Length,
								Resolution = tile.HoleResolution,
								Origin = origin,
								CellSize = new float2(data.size.x / tile.HoleResolution, data.size.z / tile.HoleResolution),
							};
							AppendCells(holeCells, tile.HoleCells);
						}
						holes.Add(tileHoles);

						// Tree colliders are on in every scene (m_EnableTreeColliders); the property is not exposed to scripts.
						if (treeCount > 0)
						{
							TreePrototype[] prototypes = data.treePrototypes;
							foreach (TreeInstance instance in data.treeInstances)
							{
								int treeKey = key++;
								if ((treeKey & 255) == 255)
								{
									yield return default;
								}
								GameObject prefab = instance.prototypeIndex >= 0 && instance.prototypeIndex < prototypes.Length ? prototypes[instance.prototypeIndex].prefab : null;
								UnityEngine.CapsuleCollider capsule = prefab != null ? prefab.GetComponent<UnityEngine.CapsuleCollider>() : null;
								if (capsule == null)
								{
									if (prefab != null && prefab.GetComponent<UnityEngine.Collider>() != null)
									{
										TreesSkipped++;
									}
									continue;
								}
								Vector3 position = origin + Vector3.Scale(instance.position, data.size);
								if (!Near(position, TreeReach))
								{
									continue;
								}
								if (!treeShapes.TryGetValue((prefab, instance.widthScale, instance.heightScale, layer), out BlobAssetReference<PhysicsCollider> shape))
								{
									float3 scale = new float3(instance.widthScale, instance.heightScale, instance.widthScale) * (float3)prefab.transform.localScale;
									shape = shapes.Own(ShapeCache.Capsule(capsule.center, capsule.radius, capsule.height, capsule.direction, scale,
										ShapeCache.Layer(layer)));
									treeShapes[(prefab, instance.widthScale, instance.heightScale, layer)] = shape;
								}
								bodies.Add(WorldBuilder.Body(shape, position, quaternion.RotateY(instance.rotation)));
								Keys.Add(treeKey);
								Sources.Add(new BodySource { Kind = BodyKind.TerrainTree, Index = terrainIndex });
								holes.Add(TerrainHoles.None);
								TerrainTrees++;
							}
						}
					}

					EndPhase(2);
					int propKeys = key;
					for (int n = r == 0 ? 0 : nearPropsEnd[r - 1]; n < nearPropsEnd[r]; ++n)
					{
						if ((n & 255) == 255)
						{
							yield return default;
						}
						PropEntry prop = root.Props[nearProps[n]];
						keep?.Add(prop.ShapeKey);
						BlobAssetReference<PhysicsCollider> shape = shapes.MeshShape(prop.ShapeKey.mesh, prop.ShapeKey.layer, prop.ShapeKey.scale);
						if (!shape.IsCreated)
						{
							PropsSkipped++;
							continue;
						}
						if (!prop.Uniform)
						{
							BakedScaleProps++;
						}
						bodies.Add(WorldBuilder.Body(shape, prop.Position, prop.Rotation, prop.BodyScale));
						Keys.Add(propKeys + prop.KeyOffset);
						Sources.Add(new BodySource { Kind = BodyKind.Prop, Index = PropOf.Count });
						PropOf.Add((prop.Set, prop.Instance));
						holes.Add(TerrainHoles.None);
						Props++;
					}
					key = propKeys + root.PropKeys;
					EndPhase(3);
				}

				yield return default;
				next = WorldBuilder.ScheduleBuild(bodies.AsArray(), one, out tree);
				nextUnused = true;
				yield return tree;
				tree.Complete();
				WorldBuilder.LetWorkersRead(in next);
				if (built)
				{
					World.Dispose();
					Holes.Dispose();
					HoleCells.Dispose();
				}
				World = next;
				nextUnused = false;
				EndPhase(4);
				Holes = holes.ToArray(Allocator.Persistent);
				if (holeCells.Length == 0)
				{
					holeCells.Add(0);
				}
				HoleCells = holeCells.ToArray(Allocator.Persistent);
				indexOfKey.Clear();
				indexOfKey.EnsureCapacity(Keys.Count);
				for (int i = 0; i < Keys.Count; ++i)
				{
					indexOfKey[Keys[i]] = i;
				}
				built = true;
				Version++;
				EndPhase(5);

				if (Streamed)
				{
					// What the new world no longer reaches goes (the old world, which still used it, is gone).
					ShapesEvicted += shapes.EvictMeshes(keep);
					evictTiles.Clear();
					foreach (int tileKey in tiles.Keys)
					{
						if (!keepTiles.Contains(tileKey))
						{
							evictTiles.Add(tileKey);
						}
					}
					foreach (int tileKey in evictTiles)
					{
						tiles[tileKey].Shape.Dispose();
						tiles.Remove(tileKey);
						TilesEvicted++;
					}
					EndPhase(6);
				}
				else
				{
					// Never built again: the list of everything in the scene has served its purpose.
					rootSources = null;
				}
			}
			finally
			{
				tree.Complete();
				if (nextUnused)
				{
					next.Dispose();
				}
				one.Dispose();
				holeCells.Dispose();
				holes.Dispose();
				bodies.Dispose();
			}
		}

		private static void AppendCells(NativeList<byte> cells, byte[] more)
		{
			int at = cells.Length;
			cells.ResizeUninitialized(at + more.Length);
			NativeArray<byte>.Copy(more, 0, cells.AsArray(), at, more.Length);
		}

		private readonly List<int> evictTiles = new List<int>();
		/// <summary>A build's props within reach: indices into each root's props, and where each root's run ends.</summary>
		private readonly List<int> nearProps = new List<int>();
		private readonly List<int> nearPropsEnd = new List<int>();
		private readonly Queue<(UnityEngine.Mesh mesh, int layer, float3 scale)> pending = new Queue<(UnityEngine.Mesh, int, float3)>();
		private readonly HashSet<(UnityEngine.Mesh mesh, int layer, float3 scale)> pendingSet = new HashSet<(UnityEngine.Mesh, int, float3)>();
		private readonly List<(UnityEngine.Mesh mesh, int layer, float3 scale)> pumpBatch = new List<(UnityEngine.Mesh, int, float3)>();

		/// <summary>Shapes made ahead of need so far, and still waiting.</summary>
		public long Prefetched;
		/// <summary>Shapes a build after the first had to make itself (the prefetch had not reached them): the hitches.</summary>
		public long ShapesMadeInBuilds;
		public int Pending => pending.Count;

		/// <summary>
		/// Makes prop shapes the next streamed builds will want (see <see cref="PrefetchMetres"/>), until
		/// <paramref name="budgetMilliseconds"/> is spent; a few at a time, so a build finds them made instead of making them
		/// in one hitch. Returns how many it made.
		/// </summary>
		public int Pump(double budgetMilliseconds)
		{
			if (pending.Count == 0)
			{
				return 0;
			}
			var started = System.Diagnostics.Stopwatch.StartNew();
			int made = 0;
			while (pending.Count > 0 && started.Elapsed.TotalMilliseconds < budgetMilliseconds)
			{
				pumpBatch.Clear();
				while (pending.Count > 0 && pumpBatch.Count < 4)
				{
					(UnityEngine.Mesh mesh, int layer, float3 scale) key = pending.Dequeue();
					pendingSet.Remove(key);
					if (!shapes.Has(key))
					{
						pumpBatch.Add(key);
					}
				}
				shapes.BuildMeshShapes(pumpBatch);
				made += pumpBatch.Count;
			}
			Prefetched += made;
			return made;
		}

		/// <summary>Makes a terrain tile's shape and holes, kept in <see cref="tiles"/> while the tile is in the world.</summary>
		private IEnumerator<JobHandle> TileSteps(int tileKey, TerrainData data, int layer)
		{
			long tileStarted = System.Diagnostics.Stopwatch.GetTimestamp();
			int resolution = data.heightmapResolution;
			Tile tile = default;
			// Read in strips of rows: one GetHeights of a whole 4097 tile is a 67 MB managed array, and sixteen of them
			// pushed the process up by a gigabyte until the collector caught up.
			var heights = new NativeArray<float>(resolution * resolution, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			var shape = new NativeArray<BlobAssetReference<PhysicsCollider>>(1, Allocator.Persistent);
			JobHandle making = default;
			bool complete = false;
			try
			{
				for (int z0 = 0; z0 < resolution; z0 += StripRows)
				{
					CopyHeights(data, heights, resolution, z0, System.Math.Min(StripRows, resolution - z0));
					yield return default;
				}
				Vector3 cell = data.heightmapScale;
				making = ShapeCache.ScheduleTerrainShape(heights, new int2(resolution, resolution), new float3(cell.x, data.size.y, cell.z),
					ShapeCache.Layer(layer), FlipTerrainDiagonals, shape);
				yield return making;

				int holeResolution = data.holesResolution;
				if (holeResolution > 0)
				{
					// Strips again; kept only if the tile has a hole.
					var cells = new byte[holeResolution * holeResolution];
					bool any = false;
					for (int z0 = 0; z0 < holeResolution; z0 += StripRows)
					{
						any |= CopyHoles(data, cells, holeResolution, z0, System.Math.Min(StripRows, holeResolution - z0));
						yield return default;
					}
					if (any)
					{
						tile.HoleCells = cells;
						tile.HoleResolution = holeResolution;
					}
				}
				complete = true;
			}
			finally
			{
				making.Complete();
				if (complete)
				{
					tile.Shape = shape[0];
					tiles[tileKey] = tile;
				}
				else if (shape[0].IsCreated)
				{
					// Given up half way: never a tile without its holes.
					shape[0].Dispose();
				}
				shape.Dispose();
				heights.Dispose();
			}
			TilesBuilt++;
			TileMilliseconds += (System.Diagnostics.Stopwatch.GetTimestamp() - tileStarted) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
			TileResolution = resolution;
		}

		private static void CopyHeights(TerrainData data, NativeArray<float> heights, int resolution, int z0, int rows)
		{
			float[,] samples = data.GetHeights(0, z0, resolution, rows);
			for (int z = 0; z < rows; ++z)
			{
				int row = (z0 + z) * resolution;
				for (int x = 0; x < resolution; ++x)
				{
					heights[row + x] = samples[z, x];
				}
			}
		}

		/// <summary>Marks the holes of some rows; true when there is one.</summary>
		private static bool CopyHoles(TerrainData data, byte[] cells, int resolution, int z0, int rows)
		{
			bool any = false;
			bool[,] solid = data.GetHoles(0, z0, resolution, rows);
			for (int z = 0; z < rows; ++z)
			{
				for (int x = 0; x < resolution; ++x)
				{
					bool hole = !solid[z, x];
					any |= hole;
					cells[(z0 + z) * resolution + x] = hole ? (byte)1 : (byte)0;
				}
			}
			return any;
		}

		public string Describe()
		{
			string text = $"{Terrains} terrain tiles, {TerrainTrees} tree colliders ({TreesSkipped} not capsules, left out), {Props} props " +
				$"({BakedScaleProps} with a baked non-uniform scale, {PropsSkipped} without a readable mesh), built in {BuildMilliseconds:0} ms";
			if (Streamed)
			{
				text += $"; streamed {radius:0} m round {focuses.Count} focus point(s): {StreamBuilds} builds, " +
					$"{StreamMilliseconds / System.Math.Max(1, StreamBuilds):0.0} ms each (worst {WorstStreamMilliseconds:0.0}; {TilesBuilt} tile(s) of {TileResolution} built in {TileMilliseconds:0} ms), {Prefetched} shapes made ahead ({Pending} waiting, {ShapesMadeInBuilds} made by builds), {ShapesEvicted} shapes and {TilesEvicted} tiles let go" +
					$"; first build {FirstStreamMilliseconds:0.0} ms, {LaterBuilds} later {LaterMilliseconds / System.Math.Max(1, LaterBuilds):0.0} ms each (worst {WorstLaterMilliseconds:0.0}); later parts" +
					DescribePhases(laterPhaseMilliseconds, System.Math.Max(1, LaterBuilds)) + "; worst later" + DescribePhases(worstPhaseMilliseconds, 1);
			}
			else
			{
				text += $" ({(StepCalls > 0 ? $"over {StepCalls} frames, {LongestStepMilliseconds:0.0} ms in the longest" : "at once")};{DescribePhases(phaseMilliseconds, 1)})";
			}
			return text;
		}

		private static string DescribePhases(double[] milliseconds, long divisor)
		{
			var text = new System.Text.StringBuilder();
			for (int i = 0; i < PhaseCount; ++i)
			{
				text.Append(' ').Append(PhaseNames[i]).Append(' ').Append((milliseconds[i] / divisor).ToString("0.0"));
			}
			return text.ToString();
		}

		public void Dispose()
		{
			stepped?.Dispose();
			stepped = null;
			pending.Clear();
			pendingSet.Clear();
			if (built)
			{
				World.Dispose();
				Holes.Dispose();
				HoleCells.Dispose();
				built = false;
			}
			foreach (Tile tile in tiles.Values)
			{
				if (tile.Shape.IsCreated)
				{
					tile.Shape.Dispose();
				}
			}
			tiles.Clear();
			treeShapes.Clear();
			shapes.Dispose();
		}
	}

	/// <summary>
	/// The colliders of one loaded copy of a scene that are not terrain or baked props (doors, boats, cave rock, posts), as
	/// two worlds: a settled world of the colliders that have stayed put and solid, rebuilt only when that set changes, and
	/// a moving world of the ones that changed lately (doors swinging or turning solid, boats), rebuilt every time it is
	/// asked for. A collider that changes leaves the settled world; one that holds still for <see cref="SettleChecks"/>
	/// rebuilds returns to it.
	/// </summary>
	public sealed class SceneCopyCollisionWorld : IDisposable
	{
		/// <summary>Layers left out: characters (the motor never collides with them) and the preview layer.</summary>
		public static int ExcludedLayers = (1 << 6) | (1 << 9);

		/// <summary>Rebuilds a moved collider must hold still for before it joins the settled world again.</summary>
		public static int SettleChecks = 3;

		public readonly Scene Scene;
		public PhysicsWorld Settled;
		public PhysicsWorld Moving;
		public readonly List<UnityEngine.Collider> SettledColliders = new List<UnityEngine.Collider>();
		public readonly List<UnityEngine.Collider> MovingColliders = new List<UnityEngine.Collider>();
		/// <summary>Each body's slot (<see cref="ColliderAtSlot"/>): the same for a collider while the copy lives, unlike body indices.</summary>
		public readonly List<int> SettledSlots = new List<int>();
		public readonly List<int> MovingSlots = new List<int>();
		/// <summary>Each body's rigidbody facts, read when its world was built.</summary>
		public readonly List<KinematicCharacterController.MotorBodyFlags> SettledFlags = new List<KinematicCharacterController.MotorBodyFlags>();
		public readonly List<KinematicCharacterController.MotorBodyFlags> MovingFlags = new List<KinematicCharacterController.MotorBodyFlags>();
		private readonly Dictionary<UnityEngine.Collider, int> slotOf = new Dictionary<UnityEngine.Collider, int>(FishMMO.Core.KeyComparers.For<UnityEngine.Collider>());
		private readonly List<UnityEngine.Collider> slots = new List<UnityEngine.Collider>();

		/// <summary>The collider in a slot, or null (gone, or no such slot).</summary>
		public UnityEngine.Collider ColliderAtSlot(int slot) => slot >= 0 && slot < slots.Count ? slots[slot] : null;

		/// <summary>Each slot's body index in the settled and the moving world, -1 when it is not in that world.</summary>
		private readonly List<int> settledIndexOfSlot = new List<int>();
		private readonly List<int> movingIndexOfSlot = new List<int>();

		/// <summary>Where a slot's collider is now: world 1 (settled) or 2 (moving) and its body index there; false when in neither.</summary>
		public bool TryLocateSlot(int slot, out int world, out int index)
		{
			world = index = -1;
			if (slot < 0)
			{
				return false;
			}
			if (slot < settledIndexOfSlot.Count && settledIndexOfSlot[slot] >= 0)
			{
				world = 1;
				index = settledIndexOfSlot[slot];
				return true;
			}
			if (slot < movingIndexOfSlot.Count && movingIndexOfSlot[slot] >= 0)
			{
				world = 2;
				index = movingIndexOfSlot[slot];
				return true;
			}
			return false;
		}

		/// <summary>True once both worlds exist.</summary>
		public bool Built => built;

		/// <summary>
		/// Bodies a motor treats as interactive (a dynamic rigidbody or a PhysicsMover) as of the last rebuild: a motor that
		/// meets one reads the Rigidbody itself, so motors in a copy that has any step on the main thread.
		/// </summary>
		public int InteractiveBodies { get; private set; }

		private static int CountInteractive(List<KinematicCharacterController.MotorBodyFlags> flags)
		{
			int count = 0;
			for (int i = 0; i < flags.Count; ++i)
			{
				KinematicCharacterController.MotorBodyFlags f = flags[i];
				if ((f & KinematicCharacterController.MotorBodyFlags.Rigidbody) != 0 &&
					((f & KinematicCharacterController.MotorBodyFlags.Kinematic) == 0 || (f & KinematicCharacterController.MotorBodyFlags.Mover) != 0))
				{
					count++;
				}
			}
			return count;
		}

		/// <summary>Disposed: the copy's scene went away.</summary>
		public bool Disposed { get; private set; }

		private int SlotOf(UnityEngine.Collider collider)
		{
			if (!slotOf.TryGetValue(collider, out int slot))
			{
				slot = slots.Count;
				slots.Add(collider);
				slotOf[collider] = slot;
			}
			return slot;
		}
		public int Unsupported;
		/// <summary>Times the settled world was rebuilt, and rebuilds asked for.</summary>
		public long SettledBuilds, Rebuilds;

		/// <summary>
		/// Changes whenever the settled or moving world is made again (bodies, their indices or their poses may differ): what a
		/// motor's gathered near bodies (<see cref="MotorRegion"/>) are checked against. A check that keeps both worlds keeps it.
		/// </summary>
		public int WorldsVersion { get; private set; }
		/// <summary>Sum of moving bodies over every rebuild.</summary>
		public long MovingBodies;
		public double SettledMilliseconds, MovingMilliseconds, CollectMilliseconds;
		/// <summary>Shapes made while building the moving world (a cache miss per check means a shape that never settles).</summary>
		public long MovingShapesCreated;
		private readonly Dictionary<UnityEngine.Collider, int> movingSeen = new Dictionary<UnityEngine.Collider, int>();

		private struct State
		{
			public Vector3 Position;
			public Quaternion Rotation;
			public Vector3 Scale;
			public bool Solid;
			public bool Moving;
			public bool InSettled;
			public int Still;
			/// <summary>Pose and solidity have been read once: a new collider takes its first reading without counting as a move.</summary>
			public bool Known;
		}

		private readonly List<UnityEngine.Collider> candidates = new List<UnityEngine.Collider>();
		private readonly List<State> states = new List<State>();

		/* Pose change detection off the main thread. Every candidate's pose used to be read through the engine every check:
		 * transform, position, rotation and lossy scale per collider, about 700 colliders per copy, while almost none ever
		 * move. A transform job now compares each world matrix with the last check's, and only a collider whose matrix moved
		 * (or that is new, or has just become solid) has its pose read and compared as before. An unchanged matrix is an
		 * unchanged pose, so the outcome is the same. */
		private TransformAccessArray poseAccess;
		private Unity.Collections.NativeArray<float4x4> lastPose;
		private Unity.Collections.NativeArray<byte> poseChanged;
		/// <summary>Each candidate's GameObject, read once when gathered rather than every check.</summary>
		private readonly List<GameObject> candidateObjects = new List<GameObject>();
		/// <summary>
		/// Each candidate's <see cref="RootColliders.Driven"/>: those are asked every check whether they are solid. The rest are
		/// asked when a switch is announced (<see cref="ColliderSwitches"/>), whenever their pose changes, and once in
		/// <see cref="SceneryEvery"/> checks besides.
		/// </summary>
		private readonly List<bool> candidateDriven = new List<bool>();
		/// <summary>Checks between asking plain scenery whether it is solid (a power of two).</summary>
		private const int SceneryEvery = 8;
		/// <summary>True for each candidate that is asked every check: driven, moving, or not asked yet.</summary>
		private bool[] restless = System.Array.Empty<bool>();
		/// <summary>The announced switches (<see cref="ColliderSwitches.Version"/>) seen by the last check.</summary>
		private int switchesSeen;
		/// <summary>Colliders asked every check, of all held (<see cref="Describe"/>).</summary>
		private int drivenCount;
		/// <summary>True when the candidates changed since <see cref="poseAccess"/> was made.</summary>
		private bool poseAccessStale = true;
		private readonly List<UnityEngine.Collider> previousCandidates = new List<UnityEngine.Collider>();

		/// <summary>Flags each transform whose world matrix differs from the last check's (2: the transform is gone).</summary>
		[Unity.Burst.BurstCompile]
		private struct PoseChangeJob : IJobParallelForTransform
		{
			public Unity.Collections.NativeArray<float4x4> Last;
			[Unity.Collections.WriteOnly] public Unity.Collections.NativeArray<byte> Changed;

			public void Execute(int index, TransformAccess transform)
			{
				if (!transform.isValid)
				{
					Changed[index] = 2;
					return;
				}
				float4x4 matrix = transform.localToWorldMatrix;
				Changed[index] = matrix.Equals(Last[index]) ? (byte)0 : (byte)1;
				Last[index] = matrix;
			}
		}

		/// <summary>
		/// Up to this many poses are read on the calling thread: about 10 us of work, less than waking the job workers costs.
		/// </summary>
		private const int PosesReadHere = 1024;

		/// <summary>Remakes the transform access for the current candidates; every pose is read on the next check.</summary>
		private void RemakePoseAccess()
		{
			DisposePoseAccess();
			var transforms = new Transform[candidates.Count];
			for (int i = 0; i < candidates.Count; ++i)
			{
				transforms[i] = candidates[i] != null ? candidates[i].transform : null;
			}
			poseAccess = new TransformAccessArray(transforms);
			lastPose = new Unity.Collections.NativeArray<float4x4>(candidates.Count, Unity.Collections.Allocator.Persistent);
			poseChanged = new Unity.Collections.NativeArray<byte>(candidates.Count, Unity.Collections.Allocator.Persistent);
			poseAccessStale = false;
		}

		private void DisposePoseAccess()
		{
			if (poseAccess.isCreated)
			{
				poseAccess.Dispose();
			}
			if (lastPose.IsCreated)
			{
				lastPose.Dispose();
			}
			if (poseChanged.IsCreated)
			{
				poseChanged.Dispose();
			}
		}
		private readonly Dictionary<UnityEngine.Collider, State> carried = new Dictionary<UnityEngine.Collider, State>();
		/// <summary>Scratch lists for <see cref="Collect"/>: each scene's roots, and one root's colliders.</summary>
		private readonly List<GameObject> rootBuffer = new List<GameObject>();
		private readonly List<UnityEngine.Collider> colliderBuffer = new List<UnityEngine.Collider>();

		/// <summary>What <see cref="Collect"/> knows of one root object of the copy.</summary>
		private sealed class RootColliders
		{
			/// <summary>Holds no collider the worlds take, whatever is under it (see <see cref="Collect"/>): never searched.</summary>
			public bool Passed;
			/// <summary>Objects under the root when it was last searched.</summary>
			public int Objects = -1;
			/// <summary>Gatherings until it is searched again though nothing seems to have changed.</summary>
			public int SearchIn;
			/// <summary>The colliders the worlds take, in hierarchy order, and the object each is on.</summary>
			public readonly List<UnityEngine.Collider> Colliders = new List<UnityEngine.Collider>();
			public readonly List<GameObject> Owners = new List<GameObject>();
			/// <summary>Whether each may be switched with no announcement (<see cref="ColliderSwitches.MayBeSwitchedSilently"/>).</summary>
			public readonly List<bool> Driven = new List<bool>();

			/// <summary>Keeps the first <paramref name="count"/> colliders.</summary>
			public void CutAt(int count)
			{
				Colliders.RemoveRange(count, Colliders.Count - count);
				Owners.RemoveRange(count, Owners.Count - count);
				Driven.RemoveRange(count, Driven.Count - count);
			}
		}

		/// <summary>
		/// How many gatherings a root that looks unchanged (the same number of objects under it, none of its colliders gone) goes
		/// between searches. Objects coming, going and changing root are seen at once; only a collider component added to, or a
		/// layer changed on, an object already there waits this long, and nothing in the game does either.
		/// </summary>
		private const int SearchEvery = 6;

		/// <summary>
		/// The copy's roots by entity id as of the last gathering; each gathering fills the spare with the ones it met and swaps
		/// the two, so a root that is gone is forgotten.
		/// </summary>
		private Dictionary<ulong, RootColliders> knownRoots = new Dictionary<ulong, RootColliders>(FishMMO.Core.KeyComparers.ULong);
		private Dictionary<ulong, RootColliders> knownRootsSpare = new Dictionary<ulong, RootColliders>(FishMMO.Core.KeyComparers.ULong);
		/// <summary>The roots with colliders, in the order the candidates were listed from; the spare is the gathering's scratch.</summary>
		private List<RootColliders> gatheredRoots = new List<RootColliders>();
		private List<RootColliders> gatheredRootsSpare = new List<RootColliders>();
		private int rootsMet;
		/// <summary>Roots searched for colliders so far (tests and <see cref="Describe"/>).</summary>
		public long RootSearches { get; private set; }
		private readonly ShapeCache shapes;
		private readonly List<RigidBody> bodies = new List<RigidBody>();
		private int refreshIn;
		private int settledUnsupported;
		private int movingUnsupported;
		private bool built;

		internal SceneCopyCollisionWorld(Scene scene, ShapeCache shapes)
		{
			Scene = scene;
			this.shapes = shapes;
			scenes.Add(scene);
		}

		/// <summary>The scenes whose colliders this world holds (see <see cref="SetScenes"/>).</summary>
		private readonly List<Scene> scenes = new List<Scene>();

		/// <summary>Holds the colliders of these scenes from the next rebuild on (a client's physics scene simulates every scene it loads).</summary>
		public void SetScenes(List<Scene> list)
		{
			scenes.Clear();
			scenes.AddRange(list);
			refreshIn = 0;
		}

		/// <summary>The colliders whose own shapes this copy's worlds use, let go of with it or once destroyed (<see cref="goneColliders"/>).</summary>
		private readonly HashSet<UnityEngine.Collider> usedPrimitives = new HashSet<UnityEngine.Collider>(FishMMO.Core.KeyComparers.For<UnityEngine.Collider>());
		/// <summary>Colliders found destroyed by this check: forgotten once the worlds that held them are made again.</summary>
		private readonly List<UnityEngine.Collider> goneColliders = new List<UnityEngine.Collider>();

		/// <summary>Forgets destroyed colliders. A copy may stay open for weeks while objects come and go in it.</summary>
		private void ForgetGone()
		{
			foreach (UnityEngine.Collider collider in goneColliders)
			{
				if (slotOf.TryGetValue(collider, out int slot))
				{
					slotOf.Remove(collider);
					slots[slot] = null;
				}
				movingSeen.Remove(collider);
				if (usedPrimitives.Remove(collider))
				{
					shapes.ReleasePrimitive(collider);
				}
			}
			goneColliders.Clear();
		}

		/// <summary>The mesh shapes this copy's worlds use, let go of with it.</summary>
		private readonly HashSet<(UnityEngine.Mesh mesh, int layer, float3 scale)> usedMeshes = new HashSet<(UnityEngine.Mesh, int, float3)>();

		/// <summary>
		/// Does in pieces what the first <see cref="Rebuild"/> would otherwise do at once: searches the copy's roots and makes the
		/// shapes of their colliders. Whatever changes before the rebuild, the rebuild sees.
		/// </summary>
		internal IEnumerator<JobHandle> PrepareSteps()
		{
			var wanted = new List<(UnityEngine.Mesh mesh, int layer, float3 scale)>();
			foreach (Scene scene in scenes)
			{
				if (!scene.IsValid() || !scene.isLoaded)
				{
					continue;
				}
				foreach (GameObject root in scene.GetRootGameObjects())
				{
					yield return default;
					if (root == null || built)
					{
						continue;
					}
					RootColliders held = Meet(root, unchecked((ulong)root.GetEntityId().GetRawData()), knownRoots);
					if (held.Passed)
					{
						continue;
					}
					held.Objects = root.transform.hierarchyCount;
					// The first gathering finds it searched.
					held.SearchIn++;
					Search(root, held);
					for (int i = 0; i < held.Colliders.Count; ++i)
					{
						if ((i & 63) == 63)
						{
							yield return default;
						}
						UnityEngine.Collider collider = i < held.Colliders.Count ? held.Colliders[i] : null;
						if (collider == null)
						{
							continue;
						}
						if (collider is UnityEngine.MeshCollider meshCollider)
						{
							float3 scale = collider.transform.lossyScale;
							bool uniform = scale.x > 0f && scale.x == scale.y && scale.y == scale.z;
							var key = (meshCollider.sharedMesh, collider.gameObject.layer, uniform ? new float3(1f) : scale);
							// Counted as this copy's at once, so another copy closing meanwhile does not free it.
							shapes.UseMesh(key, usedMeshes);
							wanted.Add(key);
						}
						else
						{
							usedPrimitives.Add(collider);
							shapes.Primitive(collider);
						}
					}
				}
			}
			using (IEnumerator<JobHandle> making = shapes.MeshShapeSteps(wanted))
			{
				while (making.MoveNext())
				{
					yield return making.Current;
				}
			}
		}

		/// <summary>
		/// Makes in pieces the shapes of the colliders that have come into the copy since it was built, and has the next
		/// <see cref="Rebuild"/> look through every root: with it the motors have all that is there now.
		/// </summary>
		internal IEnumerator<JobHandle> GatherSteps()
		{
			var wanted = new List<(UnityEngine.Mesh mesh, int layer, float3 scale)>();
			var found = new List<UnityEngine.Collider>();
			int seen = 0;
			foreach (Scene scene in scenes.ToArray())
			{
				if (!scene.IsValid() || !scene.isLoaded)
				{
					continue;
				}
				foreach (GameObject root in scene.GetRootGameObjects())
				{
					yield return default;
					if (root == null || root.TryGetComponent(out BaseCharacter _) || root.name == PropColliderStreamer.RootName)
					{
						continue;
					}
					root.GetComponentsInChildren(true, found);
					foreach (UnityEngine.Collider each in found)
					{
						if ((++seen & 63) == 0)
						{
							yield return default;
						}
						if (each == null || each is UnityEngine.TerrainCollider || each is CharacterController || each is WheelCollider ||
							((1 << each.gameObject.layer) & ExcludedLayers) != 0)
						{
							continue;
						}
						if (!(each is UnityEngine.MeshCollider collider))
						{
							usedPrimitives.Add(each);
							shapes.Primitive(each);
							continue;
						}
						float3 scale = collider.transform.lossyScale;
						bool uniform = scale.x > 0f && scale.x == scale.y && scale.y == scale.z;
						var key = (collider.sharedMesh, collider.gameObject.layer, uniform ? new float3(1f) : scale);
						if (!shapes.Has(key))
						{
							wanted.Add(key);
						}
						shapes.UseMesh(key, usedMeshes);
					}
				}
			}
			using (IEnumerator<JobHandle> making = shapes.MeshShapeSteps(wanted))
			{
				while (making.MoveNext())
				{
					yield return making.Current;
				}
			}
			refreshIn = 0;
			foreach (RootColliders held in knownRoots.Values)
			{
				held.Objects = -1;
			}
		}

		/// <summary>The solid colliders that are in neither world because no shape could be made of them: motors walk through those.</summary>
		public List<UnityEngine.Collider> WithoutShape()
		{
			var without = new List<UnityEngine.Collider>();
			for (int i = 0; i < candidates.Count; ++i)
			{
				if (states[i].Solid && !TryLocateSlot(slotOf.TryGetValue(candidates[i], out int slot) ? slot : -1, out _, out _))
				{
					without.Add(candidates[i]);
				}
			}
			return without;
		}

		/// <summary>Brings both worlds up to the copy's colliders as they stand.</summary>
		public void Rebuild()
		{
			Rebuilds++;
			bool settledChanged = !built;
			if (refreshIn-- <= 0)
			{
				refreshIn = 10;
				var collecting = System.Diagnostics.Stopwatch.StartNew();
				settledChanged |= Collect();
				CollectMilliseconds += collecting.Elapsed.TotalMilliseconds;
			}
			// Every pose read the first check after the candidates change (the matrices start unknown).
			bool readAll = poseAccessStale;
			if (poseAccessStale)
			{
				RemakePoseAccess();
			}
			if (candidates.Count > 0)
			{
				var poses = new PoseChangeJob { Last = lastPose, Changed = poseChanged };
				if (candidates.Count <= PosesReadHere)
				{
					poses.RunReadOnly(poseAccess);
				}
				else
				{
					poses.ScheduleReadOnly(poseAccess, 64).Complete();
				}
			}
			bool anyMoving = false;
			// A switch announced since the last check: everything is asked whether it is solid.
			bool askAll = readAll || switchesSeen != ColliderSwitches.Version;
			switchesSeen = ColliderSwitches.Version;
			int held = candidates.Count;
			if (restless.Length < held)
			{
				// Only with new candidates, so this check asks them all.
				restless = new bool[held];
			}
			for (int i = 0; i < held; ++i)
			{
				if (!askAll && !restless[i] && poseChanged[i] == 0 && ((i + Rebuilds) & (SceneryEvery - 1)) != 0)
				{
					// As it was at the last check.
					continue;
				}
				State state = states[i];
				UnityEngine.Collider collider = candidates[i];
				bool solid = collider != null && collider.enabled && !collider.isTrigger && candidateObjects[i].activeInHierarchy;
				bool changed = state.Known && solid != state.Solid;
				if (solid && (readAll || !state.Known || !state.Solid || poseChanged[i] != 0))
				{
					Transform transform = collider.transform;
					Vector3 position = transform.position;
					Quaternion rotation = transform.rotation;
					Vector3 scale = transform.lossyScale;
					changed |= state.Known && (position != state.Position || rotation != state.Rotation || scale != state.Scale);
					state.Position = position;
					state.Rotation = rotation;
					state.Scale = scale;
				}
				state.Solid = solid;
				state.Known = true;
				if (changed)
				{
					state.Moving = true;
					state.Still = 0;
				}
				else if (state.Moving && ++state.Still >= SettleChecks)
				{
					state.Moving = false;
				}
				bool inSettled = solid && !state.Moving;
				anyMoving |= solid && !inSettled;
				settledChanged |= inSettled != state.InSettled;
				state.InSettled = inSettled;
				states[i] = state;
				restless[i] = state.Moving || candidateDriven[i];
			}
			if (settledChanged)
			{
				var settling = System.Diagnostics.Stopwatch.StartNew();
				if (built)
				{
					Settled.Dispose();
				}
				Settled = Build(true, SettledColliders, SettledSlots, SettledFlags, out settledUnsupported);
				SettledBuilds++;
				WorldsVersion++;
				SettledMilliseconds += settling.Elapsed.TotalMilliseconds;
			}
			var moving = System.Diagnostics.Stopwatch.StartNew();
			// An empty moving world that stays empty is kept rather than made again (every check made a new empty world).
			if (!built || anyMoving || MovingColliders.Count > 0)
			{
				if (built)
				{
					Moving.Dispose();
				}
				long createdBefore = shapes.Created;
				Moving = Build(false, MovingColliders, MovingSlots, MovingFlags, out movingUnsupported);
				WorldsVersion++;
				MovingShapesCreated += shapes.Created - createdBefore;
			}
			Unsupported = settledUnsupported + movingUnsupported;
			foreach (UnityEngine.Collider collider in MovingColliders)
			{
				movingSeen.TryGetValue(collider, out int seen);
				movingSeen[collider] = seen + 1;
			}
			MovingBodies += MovingColliders.Count;
			MovingMilliseconds += moving.Elapsed.TotalMilliseconds;
			InteractiveBodies = CountInteractive(SettledFlags) + CountInteractive(MovingFlags);
			built = true;
			if (goneColliders.Count > 0)
			{
				ForgetGone();
			}
		}

		private PhysicsWorld Build(bool settled, List<UnityEngine.Collider> colliders, List<int> bodySlots,
			List<KinematicCharacterController.MotorBodyFlags> bodyFlags, out int unsupported)
		{
			unsupported = 0;
			bodies.Clear();
			colliders.Clear();
			List<int> indexOfSlot = settled ? settledIndexOfSlot : movingIndexOfSlot;
			foreach (int slot in bodySlots)
			{
				indexOfSlot[slot] = -1;
			}
			bodySlots.Clear();
			bodyFlags.Clear();
			for (int i = 0; i < candidates.Count; ++i)
			{
				State state = states[i];
				if (!state.Solid || state.InSettled != settled)
				{
					continue;
				}
				UnityEngine.Collider collider = candidates[i];
				BlobAssetReference<PhysicsCollider> shape;
				float bodyScale = 1f;
				if (collider is UnityEngine.MeshCollider meshCollider)
				{
					float3 scale = state.Scale;
					bool uniform = scale.x > 0f && scale.x == scale.y && scale.y == scale.z;
					var shapeKey = (meshCollider.sharedMesh, collider.gameObject.layer, uniform ? new float3(1f) : scale);
					shapes.UseMesh(shapeKey, usedMeshes);
					shape = shapes.MeshShape(shapeKey.sharedMesh, shapeKey.layer, shapeKey.Item3);
					bodyScale = uniform ? scale.x : 1f;
				}
				else
				{
					usedPrimitives.Add(collider);
					shape = shapes.Primitive(collider);
				}
				if (!shape.IsCreated)
				{
					unsupported++;
					continue;
				}
				bodies.Add(WorldBuilder.Body(shape, state.Position, state.Rotation, bodyScale));
				colliders.Add(collider);
				int bodySlot = SlotOf(collider);
				while (indexOfSlot.Count <= bodySlot)
				{
					indexOfSlot.Add(-1);
				}
				indexOfSlot[bodySlot] = bodySlots.Count;
				bodySlots.Add(bodySlot);
				bodyFlags.Add(KinematicCharacterController.PhysXMotorCollision.FlagsOf(collider.attachedRigidbody));
			}
			return WorldBuilder.Build(bodies);
		}

		/// <summary>Gathers the copy's colliders again, keeping what was known of each; true when the settled set changed.</summary>
		/// <remarks>
		/// A root is searched when it is new or its hierarchy changed, and every <see cref="SearchEvery"/> gatherings besides.
		/// With the same roots holding the same colliders nothing else is done: searching every town in ten copies and listing
		/// the thousands of colliders again found the same ones nearly every time.
		/// </remarks>
		private bool Collect()
		{
			bool same = true;
			Dictionary<ulong, RootColliders> known = knownRoots;
			knownRoots = knownRootsSpare;
			knownRootsSpare = known;
			knownRoots.Clear();
			gatheredRootsSpare.Clear();
			foreach (Scene scene in scenes)
			{
				if (!scene.IsValid() || !scene.isLoaded)
				{
					continue;
				}
				scene.GetRootGameObjects(rootBuffer);
				foreach (GameObject root in rootBuffer)
				{
					ulong rootId = unchecked((ulong)root.GetEntityId().GetRawData());
					RootColliders held = Meet(root, rootId, known);
					knownRoots[rootId] = held;
					if (held.Passed)
					{
						continue;
					}
					int objects = root.transform.hierarchyCount;
					if (objects != held.Objects || --held.SearchIn <= 0 || AnyGone(held.Colliders))
					{
						if (objects == held.Objects)
						{
							held.SearchIn = SearchEvery;
						}
						held.Objects = objects;
						same &= !Search(root, held);
					}
					if (held.Colliders.Count > 0)
					{
						int at = gatheredRootsSpare.Count;
						same &= at < gatheredRoots.Count && ReferenceEquals(gatheredRoots[at], held);
						gatheredRootsSpare.Add(held);
					}
				}
			}
			rootBuffer.Clear();
			same &= gatheredRootsSpare.Count == gatheredRoots.Count;
			List<RootColliders> previous = gatheredRoots;
			gatheredRoots = gatheredRootsSpare;
			gatheredRootsSpare = previous;
			gatheredRootsSpare.Clear();
			// Kept only while in use: the spare would hold the objects of roots that are gone.
			knownRootsSpare.Clear();
			if (same)
			{
				return false;
			}

			carried.Clear();
			bool changed = false;
			for (int i = 0; i < candidates.Count; ++i)
			{
				if (candidates[i] != null)
				{
					carried[candidates[i]] = states[i];
				}
				else if (!ReferenceEquals(candidates[i], null))
				{
					changed |= states[i].InSettled;
					goneColliders.Add(candidates[i]);
				}
			}
			previousCandidates.Clear();
			previousCandidates.AddRange(candidates);
			candidates.Clear();
			states.Clear();
			candidateObjects.Clear();
			candidateDriven.Clear();
			drivenCount = 0;
			foreach (RootColliders held in gatheredRoots)
			{
				candidates.AddRange(held.Colliders);
				candidateObjects.AddRange(held.Owners);
				candidateDriven.AddRange(held.Driven);
				foreach (bool driven in held.Driven)
				{
					drivenCount += driven ? 1 : 0;
				}
				foreach (UnityEngine.Collider collider in held.Colliders)
				{
					if (carried.TryGetValue(collider, out State state))
					{
						carried.Remove(collider);
					}
					else
					{
						// New: settled from its first reading (scene colliders mostly never move); a later change moves it.
						state = new State();
					}
					states.Add(state);
				}
			}
			foreach (State gone in carried.Values)
			{
				changed |= gone.InSettled;
			}
			carried.Clear();
			if (!poseAccessStale)
			{
				if (previousCandidates.Count != candidates.Count)
				{
					poseAccessStale = true;
				}
				else
				{
					for (int i = 0; i < candidates.Count; ++i)
					{
						if (!ReferenceEquals(previousCandidates[i], candidates[i]))
						{
							poseAccessStale = true;
							break;
						}
					}
				}
			}
			previousCandidates.Clear();
			return changed;
		}

		/// <summary>What <paramref name="known"/> holds of a root, or a new entry for it (added to <paramref name="known"/>).</summary>
		private RootColliders Meet(GameObject root, ulong rootId, Dictionary<ulong, RootColliders> known)
		{
			if (!known.TryGetValue(rootId, out RootColliders held))
			{
				/* Roots whose hierarchy holds no collider the worlds take are passed by whole, asked once per root:
				 * - a character: its capsule is on the Player layer (BaseCharacter.Awake puts every character there, and
				 *   ExcludedLayers leaves it out), and nothing adds colliders under it. Walking hundreds of players a copy
				 *   (bones and dozens of parts each) found nothing.
				 * - the streamed prop colliders' root: everything under it is a chunk collider, left out by name below,
				 *   active and pooled alike, and with players spread over a copy it holds thousands. */
				held = new RootColliders
				{
					Passed = root.TryGetComponent(out BaseCharacter _) || root.name == PropColliderStreamer.RootName,
					// Spread out, so the roots of a scene are not all searched at the same gathering.
					SearchIn = 1 + rootsMet++ % SearchEvery,
				};
				known[rootId] = held;
			}
			return held;
		}

		private static bool AnyGone(List<UnityEngine.Collider> colliders)
		{
			for (int i = 0; i < colliders.Count; ++i)
			{
				if (colliders[i] == null)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Searches a root for the colliders the worlds take; true when they are not the ones it held.</summary>
		private bool Search(GameObject root, RootColliders held)
		{
			RootSearches++;
			root.GetComponentsInChildren(true, colliderBuffer);
			int kept = 0;
			bool changed = false;
			foreach (UnityEngine.Collider collider in colliderBuffer)
			{
				if (collider is UnityEngine.TerrainCollider || collider is CharacterController || collider is WheelCollider)
				{
					continue;
				}
				GameObject owner = collider.gameObject;
				if (((1 << owner.layer) & ExcludedLayers) != 0)
				{
					continue;
				}
				if (kept < held.Colliders.Count && ReferenceEquals(held.Colliders[kept], collider))
				{
					kept++;
					continue;
				}
				// The streamer names its colliders when it makes them and never again: one already held is not asked its name.
				if (owner.name == PropColliderStreamer.ColliderName)
				{
					continue;
				}
				// From the first difference on, the list is written again.
				held.CutAt(kept);
				held.Colliders.Add(collider);
				held.Owners.Add(owner);
				held.Driven.Add(ColliderSwitches.MayBeSwitchedSilently(collider));
				kept++;
				changed = true;
			}
			if (held.Colliders.Count > kept)
			{
				held.CutAt(kept);
				changed = true;
			}
			colliderBuffer.Clear();
			return changed;
		}

		public string Describe() =>
			$"settled {SettledColliders.Count} bodies rebuilt {SettledBuilds}x of {Rebuilds} ({SettledMilliseconds / System.Math.Max(1, Rebuilds):0.00} ms a check), " +
			$"moving {(double)MovingBodies / System.Math.Max(1, Rebuilds):0.0} bodies ({MovingMilliseconds / System.Math.Max(1, Rebuilds):0.00} ms), " +
			$"collect {CollectMilliseconds / System.Math.Max(1, Rebuilds):0.00} ms ({RootSearches} roots searched), {drivenCount} of {candidates.Count} colliders asked every check, {Unsupported} unsupported, " +
			$"{MovingShapesCreated} shapes made for moving bodies; most often moving: {MostMoving(8)}";

		private string MostMoving(int count)
		{
			var list = new List<KeyValuePair<UnityEngine.Collider, int>>(movingSeen);
			list.Sort((a, b) => b.Value.CompareTo(a.Value));
			var text = new System.Text.StringBuilder();
			for (int i = 0; i < list.Count && i < count; ++i)
			{
				UnityEngine.Collider collider = list[i].Key;
				if (collider == null)
				{
					text.Append($"[gone x{list[i].Value}] ");
					continue;
				}
				Transform transform = collider.transform;
				string mesh = collider is UnityEngine.MeshCollider meshCollider && meshCollider.sharedMesh != null ? $" mesh '{meshCollider.sharedMesh.name}'" : "";
				text.Append($"['{transform.root.name}/{collider.name}' {collider.GetType().Name}{mesh} layer {collider.gameObject.layer} ")
					.Append($"scale {transform.lossyScale.x:R},{transform.lossyScale.y:R},{transform.lossyScale.z:R} x{list[i].Value}] ");
			}
			return text.Length > 0 ? text.ToString() : "none";
		}

		public void Dispose()
		{
			Disposed = true;
			DisposePoseAccess();
			if (built)
			{
				Settled.Dispose();
				Moving.Dispose();
				built = false;
			}
			shapes.Release(usedPrimitives, usedMeshes);
			ForgetColliders();
		}

		/// <summary>Lets go of every collider and object: a pooled character's motor holds the worlds it last moved in until it is used again.</summary>
		private void ForgetColliders()
		{
			SettledColliders.Clear();
			MovingColliders.Clear();
			SettledSlots.Clear();
			MovingSlots.Clear();
			SettledFlags.Clear();
			MovingFlags.Clear();
			slotOf.Clear();
			slots.Clear();
			settledIndexOfSlot.Clear();
			movingIndexOfSlot.Clear();
			movingSeen.Clear();
			candidates.Clear();
			candidateObjects.Clear();
			candidateDriven.Clear();
			states.Clear();
			previousCandidates.Clear();
			carried.Clear();
			goneColliders.Clear();
			knownRoots.Clear();
			knownRootsSpare.Clear();
			gatheredRoots.Clear();
			gatheredRootsSpare.Clear();
			rootBuffer.Clear();
			colliderBuffer.Clear();
			bodies.Clear();
		}
	}
}
