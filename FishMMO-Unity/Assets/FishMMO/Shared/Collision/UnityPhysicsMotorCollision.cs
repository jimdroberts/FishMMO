using System.Collections.Generic;
using KinematicCharacterController;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;
using UnityEngine.SceneManagement;
using PhysicsCollider = Unity.Physics.Collider;
using PhysicsMaterial = Unity.Physics.Material;

namespace FishMMO.Collision
{
	/// <summary>
	/// The Unity Physics worlds every character motor in one loaded copy of a scene queries: the scene asset's world (terrain
	/// with its holes, baked props; shared by every stacked copy of the asset) and the copy's own colliders (doors, boats,
	/// rock), brought up to date on the first query of each tick.
	/// </summary>
	public sealed partial class SceneMotorWorlds
	{
		public readonly Scene Scene;
		public readonly SceneAssetCollisionWorld Asset;
		public readonly SceneCopyCollisionWorld Copy;
		/// <summary>True when <see cref="Asset"/> is this copy's own (streamed) and goes with it.</summary>
		public readonly bool OwnsAsset;
		private uint refreshedTick;
		private int refreshedFrame = -1;
		private int assetVersion = -1;
		private MotorWorldsData data;

		internal SceneMotorWorlds(Scene scene, SceneAssetCollisionWorld asset, SceneCopyCollisionWorld copy, bool ownsAsset)
		{
			Scene = scene;
			Asset = asset;
			Copy = copy;
			OwnsAsset = ownsAsset;
		}

		/// <summary>Makes sure the asset world holds what a query from <paramref name="position"/> can reach (streamed worlds).</summary>
		internal void Cover(float3 position) => Asset.Cover(position);

		/// <summary>The worlds as they stand this tick (the copy's colliders re-read once per tick, or per frame between ticks).</summary>
		internal ref MotorWorldsData Current()
		{
			// On a worker thread the main thread brought the worlds up to date before the step (PrepareForStep).
			if (FishMMO.Shared.MotorStepBatch.OffMain)
			{
				return ref data;
			}
			uint tick = MotorCollisionTick.Current;
			int frame = Time.frameCount;
			bool copyStale = !Copy.Built || tick != refreshedTick || frame != refreshedFrame;
			if (copyStale || assetVersion != Asset.Version)
			{
				if (copyStale)
				{
					refreshedTick = tick;
					refreshedFrame = frame;
					Copy.Rebuild();
					// Streamed: make a few of the shapes the next build will want (nothing to do for a whole world).
					Asset.Pump(MotorCollisionWorlds.PrefetchBudgetMilliseconds);
				}
				assetVersion = Asset.Version;
				data = new MotorWorldsData
				{
					Static = Asset.World.CollisionWorld,
					Holes = Asset.Holes,
					HoleCells = Asset.HoleCells,
					Settled = Copy.Settled.CollisionWorld,
					Moving = Copy.Moving.CollisionWorld,
				};
				dataVersion++;
			}
			return ref data;
		}

		/// <summary>Bumped whenever <see cref="Current"/> made its worlds again (what the compiled step's copy of them is checked against).</summary>
		private int dataVersion;

		/// <summary>What has come into the open copy being gathered a little at a time (<see cref="MotorCollisionWorlds.Gather"/>).</summary>
		internal SteppedWork Gathering;

		/// <summary>The worlds as they stand now, whether or not they were asked for this tick already.</summary>
		internal void Refresh()
		{
			refreshedFrame = -1;
			Current();
		}

		/// <summary>The copy's own colliders being gathered a little at a time (<see cref="MotorCollisionWorlds.Prepare"/>), and whether they all are.</summary>
		internal SteppedWork Preparing;
		internal bool Prepared;

		/// <summary>True while the copy's scene is loaded.</summary>
		public bool Alive => !Copy.Disposed;
	}

	/// <summary>
	/// Puts every character motor on Unity Physics (<see cref="Enable"/>): keeps the worlds of each loaded scene copy and
	/// hands motors a <see cref="UnityPhysicsMotorCollision"/> for their scene.
	/// </summary>
	public static class MotorCollisionWorlds
	{
		/// <summary>True once <see cref="Enable"/> ran.</summary>
		public static bool Enabled { get; private set; }

		/// <summary>
		/// 0: each scene asset's whole static collision, built once and shared by its stacked copies (the server). Above 0:
		/// each copy streams its own, holding what lies within this many metres of where its motors query from (a client,
		/// which steps only the characters near it).
		/// </summary>
		public static float StreamRadius { get; private set; }

		/// <summary>Time a streamed world may spend per tick making shapes ahead of need, ms (<see cref="SceneAssetCollisionWorld.Pump"/>).</summary>
		public static double PrefetchBudgetMilliseconds = 2.0;

		private static readonly Dictionary<string, SceneAssetCollisionWorld> assets = new Dictionary<string, SceneAssetCollisionWorld>();
		private static readonly Dictionary<Scene, SceneMotorWorlds> copies = new Dictionary<Scene, SceneMotorWorlds>();
		/// <summary>Streamed: one set of worlds per physics scene, over every scene loaded into it (a client loads its scenes into one).</summary>
		private static readonly Dictionary<PhysicsScene, SceneMotorWorlds> physicsScenes = new Dictionary<PhysicsScene, SceneMotorWorlds>();
		private static readonly List<Scene> sceneList = new List<Scene>();
		private static readonly List<PhysicsScene> gone = new List<PhysicsScene>();
		private static readonly ShapeCache copyShapes = new ShapeCache();
		private static readonly MotorKernelRunner kernelRunner = new MotorKernelRunner();

		/// <summary>
		/// Every motor made from now on (and every motor given a scene again) answers its queries with Unity Physics; see
		/// <see cref="StreamRadius"/> for <paramref name="streamRadius"/>.
		/// </summary>
		public static void Enable(float streamRadius = 0f)
		{
			if (Enabled)
			{
				return;
			}
			Enabled = true;
			StreamRadius = math.max(0f, streamRadius);
			KinematicCharacterMotor.CollisionFactory = Create;
			if (StreamRadius <= 0f)
			{
				// Whole worlds (the server): the parallel motor pass may step its motors as compiled code (MotorKernelBatch.Mode).
				FishMMO.Shared.MotorKernelBatch.Runner = kernelRunner;
			}
			SceneManager.sceneUnloaded += OnSceneUnloaded;
			SceneManager.sceneLoaded += OnSceneLoaded;
		}

		/// <summary>How the motors' queries were answered since start: from the bodies gathered round each motor, or by walking the worlds.</summary>
		public static string DescribeNearQueries()
		{
			if (UnityPhysicsMotorCollision.ContextOffsets.Found == 0)
			{
				return " Near queries off: Unity Physics' query context was not found, so every query walks the worlds.";
			}
			if (!UnityPhysicsMotorCollision.NearQueries)
			{
				return " Near queries off.";
			}
			long answered = System.Threading.Interlocked.Read(ref UnityPhysicsMotorCollision.NearAnswered);
			long walked = System.Threading.Interlocked.Read(ref UnityPhysicsMotorCollision.NearWalked);
			long gathers = System.Threading.Interlocked.Read(ref UnityPhysicsMotorCollision.NearGathers);
			return $" Near queries: {answered} answered from the bodies gathered round a motor, {walked} walked the worlds (too many bodies near), {gathers} gathers ({(answered + walked > 0 ? 100.0 * gathers / (answered + walked) : 0.0):0.0} per 100 queries; margin {UnityPhysicsMotorCollision.NearMargin:0.0} m).";
		}

		private static IMotorCollision Create(PhysicsScene physicsScene)
		{
			SceneMotorWorlds worlds = For(physicsScene);
			return worlds != null ? new UnityPhysicsMotorCollision(worlds) : null;
		}

		/// <summary>The worlds of the loaded scene copy simulated by <paramref name="physicsScene"/>, built on first use; null if none.</summary>
		public static SceneMotorWorlds For(PhysicsScene physicsScene)
		{
			if (!physicsScene.IsValid())
			{
				return null;
			}
			if (StreamRadius > 0f)
			{
				return ForPhysicsScene(physicsScene);
			}
			foreach (KeyValuePair<Scene, SceneMotorWorlds> copy in copies)
			{
				if (copy.Key.IsValid() && copy.Key.isLoaded && copy.Key.GetPhysicsScene() == physicsScene)
				{
					return copy.Value;
				}
			}
			for (int i = 0; i < SceneManager.sceneCount; ++i)
			{
				Scene scene = SceneManager.GetSceneAt(i);
				if (scene.isLoaded && scene.GetPhysicsScene() == physicsScene)
				{
					return ForScene(scene);
				}
			}
			return null;
		}

		/// <summary>The loaded scenes simulated by a physics scene, in load order.</summary>
		private static List<Scene> ScenesOf(PhysicsScene physicsScene)
		{
			sceneList.Clear();
			for (int i = 0; i < SceneManager.sceneCount; ++i)
			{
				Scene scene = SceneManager.GetSceneAt(i);
				if (scene.isLoaded && scene.GetPhysicsScene() == physicsScene)
				{
					sceneList.Add(scene);
				}
			}
			return sceneList;
		}

		/// <summary>
		/// Streamed: the worlds of a physics scene, over every scene loaded into it. A client simulates its world scene in the
		/// same physics scene as its boot scene, so the scene a physics scene was first found in says nothing about where
		/// its characters stand.
		/// </summary>
		private static SceneMotorWorlds ForPhysicsScene(PhysicsScene physicsScene)
		{
			if (physicsScenes.TryGetValue(physicsScene, out SceneMotorWorlds known))
			{
				return known;
			}
			List<Scene> scenes = ScenesOf(physicsScene);
			if (scenes.Count == 0)
			{
				return null;
			}
			SceneAssetCollisionWorld asset = SceneAssetCollisionWorld.BuildStreamed(scenes, StreamRadius);
			var copy = new SceneCopyCollisionWorld(scenes[0], copyShapes);
			copy.SetScenes(scenes);
			var worlds = new SceneMotorWorlds(scenes[0], asset, copy, true);
			physicsScenes[physicsScene] = worlds;
			return worlds;
		}

		private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			if (physicsScenes.TryGetValue(scene.GetPhysicsScene(), out SceneMotorWorlds worlds))
			{
				List<Scene> scenes = ScenesOf(scene.GetPhysicsScene());
				worlds.Asset.SetScenes(scenes);
				worlds.Copy.SetScenes(scenes);
			}
		}

		/// <summary>An unsaved scene has no path: its own world, never shared.</summary>
		private static string AssetKey(Scene scene) => string.IsNullOrEmpty(scene.path) ? $"handle:{scene.handle}" : scene.path;

		private static void Announce(Scene scene, SceneAssetCollisionWorld asset) =>
			Debug.Log($"[MotorCollisionWorlds] Unity Physics world for '{scene.name}': {asset.Describe()}.");

		/// <summary>Goes on building an asset's world (all of it for an infinite budget); one that fails is forgotten, so the next use starts again.</summary>
		private static void StepAsset(Scene scene, string key, SceneAssetCollisionWorld asset, double budgetMilliseconds)
		{
			try
			{
				if (double.IsPositiveInfinity(budgetMilliseconds))
				{
					asset.Finish();
				}
				else if (!asset.Step(budgetMilliseconds))
				{
					return;
				}
			}
			catch
			{
				assets.Remove(key);
				asset.Dispose();
				throw;
			}
			Announce(scene, asset);
		}

		/// <summary>
		/// Does about <paramref name="budgetMilliseconds"/> of the work the first motor in <paramref name="scene"/> would otherwise
		/// wait for, and returns true once none is left. Call it every frame from when the scene is loaded until it is true,
		/// and let nobody in before: a large scene's world takes hundreds of milliseconds, and built at once it stops the server.
		/// </summary>
		public static bool Prepare(Scene scene, double budgetMilliseconds)
		{
			if (StreamRadius > 0f || !scene.IsValid() || !scene.isLoaded)
			{
				return true;
			}
			string key = AssetKey(scene);
			if (!assets.TryGetValue(key, out SceneAssetCollisionWorld asset))
			{
				asset = SceneAssetCollisionWorld.Begin(scene);
				assets[key] = asset;
			}
			if (!asset.Ready)
			{
				StepAsset(scene, key, asset, budgetMilliseconds);
				return false;
			}
			SceneMotorWorlds worlds = ForScene(scene);
			if (worlds.Copy.Built)
			{
				return true;
			}
			if (!worlds.Prepared)
			{
				worlds.Preparing ??= new SteppedWork(worlds.Copy.PrepareSteps());
				worlds.Prepared = worlds.Preparing.Step(budgetMilliseconds);
				return false;
			}
			worlds.Current();
			return true;
		}

		/// <summary>
		/// Something large was put into a scene that is open already: does about <paramref name="budgetMilliseconds"/> of the
		/// work of taking it in, and returns true once the motors have all of it. Call it every frame until then, and only
		/// after let anybody stand on it or let go of what its meshes were made from: a motor needs their triangles once.
		/// Without this they are found within some seconds, and made into shapes all at once.
		/// </summary>
		public static bool Gather(Scene scene, double budgetMilliseconds) => !Enabled || TakeIn(scene, budgetMilliseconds);

		/// <summary><see cref="Gather"/>, whether or not every motor is on these worlds.</summary>
		public static bool TakeIn(Scene scene, double budgetMilliseconds)
		{
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return true;
			}
			if (!Prepare(scene, budgetMilliseconds))
			{
				return false;
			}
			SceneMotorWorlds worlds = StreamRadius > 0f ? For(scene.GetPhysicsScene()) : ForScene(scene);
			if (worlds == null)
			{
				return true;
			}
			worlds.Gathering ??= new SteppedWork(worlds.Copy.GatherSteps());
			if (!worlds.Gathering.Step(budgetMilliseconds))
			{
				return false;
			}
			worlds.Gathering = null;
			worlds.Refresh();
			List<UnityEngine.Collider> without = worlds.Copy.Unsupported > 0 ? worlds.Copy.WithoutShape() : null;
			if (without != null && without.Count > 0)
			{
				Debug.LogWarning($"[MotorCollisionWorlds] '{scene.name}': characters walk through {without.Count} of its colliders, whose meshes cannot be read; the first is '{without[0].name}'.");
			}
			return true;
		}

		/// <summary>The worlds of a loaded scene copy, built on first use.</summary>
		public static SceneMotorWorlds ForScene(Scene scene)
		{
			if (copies.TryGetValue(scene, out SceneMotorWorlds known))
			{
				return known;
			}
			SceneAssetCollisionWorld asset;
			bool streamed = StreamRadius > 0f;
			if (streamed)
			{
				asset = SceneAssetCollisionWorld.BuildStreamed(scene, StreamRadius);
			}
			else
			{
				string key = AssetKey(scene);
				if (!assets.TryGetValue(key, out asset))
				{
					asset = SceneAssetCollisionWorld.Build(scene);
					assets[key] = asset;
					Announce(scene, asset);
				}
				else if (!asset.Ready)
				{
					// A motor came before it was prepared: the rest is done now.
					StepAsset(scene, key, asset, double.PositiveInfinity);
				}
			}
			var worlds = new SceneMotorWorlds(scene, asset, new SceneCopyCollisionWorld(scene, copyShapes), streamed);
			copies[scene] = worlds;
			return worlds;
		}

		/// <summary>Disposes every world (tests; a server shutting down).</summary>
		public static void DisposeAll()
		{
			kernelRunner.Dispose();
			foreach (SceneMotorWorlds worlds in copies.Values)
			{
				worlds.Preparing?.Dispose();
				worlds.Gathering?.Dispose();
				worlds.DisposeKernel();
				worlds.Copy.Dispose();
				if (worlds.OwnsAsset)
				{
					worlds.Asset.Dispose();
				}
			}
			copies.Clear();
			foreach (SceneMotorWorlds worlds in physicsScenes.Values)
			{
				worlds.Gathering?.Dispose();
				worlds.DisposeKernel();
				worlds.Copy.Dispose();
				worlds.Asset.Dispose();
			}
			physicsScenes.Clear();
			copyShapes.Dispose();
			foreach (SceneAssetCollisionWorld asset in assets.Values)
			{
				asset.Dispose();
			}
			assets.Clear();
		}

		private static void OnSceneUnloaded(Scene scene)
		{
			// Streamed: the unloaded scene's physics scene is not known any more; refresh every set's scene list.
			gone.Clear();
			foreach (KeyValuePair<PhysicsScene, SceneMotorWorlds> pair in physicsScenes)
			{
				List<Scene> scenes = pair.Key.IsValid() ? ScenesOf(pair.Key) : null;
				if (scenes == null || scenes.Count == 0)
				{
					gone.Add(pair.Key);
					continue;
				}
				pair.Value.Asset.SetScenes(scenes);
				pair.Value.Copy.SetScenes(scenes);
			}
			foreach (PhysicsScene physicsScene in gone)
			{
				SceneMotorWorlds streamed = physicsScenes[physicsScene];
				physicsScenes.Remove(physicsScene);
				streamed.Gathering?.Dispose();
				streamed.DisposeKernel();
				streamed.Copy.Dispose();
				streamed.Asset.Dispose();
			}

			// A world half built from the scene that is gone cannot go on; another copy of the scene starts it again.
			string unfinished = null;
			foreach (KeyValuePair<string, SceneAssetCollisionWorld> pair in assets)
			{
				if (pair.Value.IsBuildingFrom(scene))
				{
					unfinished = pair.Key;
				}
			}
			if (unfinished != null)
			{
				assets[unfinished].Dispose();
				assets.Remove(unfinished);
			}

			if (copies.TryGetValue(scene, out SceneMotorWorlds worlds))
			{
				copies.Remove(scene);
				worlds.Preparing?.Dispose();
				worlds.Gathering?.Dispose();
				worlds.DisposeKernel();
				worlds.Copy.Dispose();
				if (worlds.OwnsAsset)
				{
					worlds.Asset.Dispose();
				}
			}
		}

		/// <summary>Shapes held for the copies' own colliders (tests, <see cref="Describe"/>): of single colliders, and of meshes.</summary>
		public static (int primitives, int meshes) CopyShapesHeld => copyShapes.Held;

		/// <summary>One report line: the worlds kept.</summary>
		public static string Describe()
		{
			var text = new System.Text.StringBuilder($"Motor collision on Unity Physics: {assets.Count} scene asset world(s), {copies.Count} copy world(s), {physicsScenes.Count} streamed physics scene(s), {copyShapes.Held.primitives} collider and {copyShapes.Held.meshes} mesh shapes for the copies.");
			text.Append(DescribeNearQueries());
			if (FishMMO.Shared.MotorKernelBatch.Mode != FishMMO.Shared.MotorKernelMode.Off || FishMMO.Shared.MotorKernelBatch.KernelSteps > 0)
			{
				text.Append(' ').Append(FishMMO.Shared.MotorKernelBatch.Describe());
			}
			foreach (SceneMotorWorlds worlds in physicsScenes.Values)
			{
				text.Append($" streamed '{worlds.Scene.name}' and the scenes loaded with it: {worlds.Asset.Describe()}; copy {worlds.Copy.Describe()}.");
			}
			foreach (KeyValuePair<Scene, SceneMotorWorlds> copy in copies)
			{
				text.Append($" '{copy.Key.name}' ({copy.Key.handle}): {copy.Value.Asset.Describe()}; copy {copy.Value.Copy.Describe()}.");
			}
			return text.ToString();
		}
	}

	/// <summary>The worlds one query reads.</summary>
	internal struct MotorWorldsData
	{
		public CollisionWorld Static;
		public NativeArray<TerrainHoles> Holes;
		public NativeArray<byte> HoleCells;
		public CollisionWorld Settled;
		public CollisionWorld Moving;
	}

	/// <summary>A query for <see cref="MotorQueries"/>.</summary>
	internal struct MotorQuery
	{
		/// <summary>0 overlap, 1 capsule cast, 2 raycast.</summary>
		public int Kind;
		public float3 A;
		public float3 B;
		public float3 Direction;
		public float Distance;
		public uint Mask;
		public BlobAssetReference<PhysicsCollider> Shape;
	}

	/// <summary>One body a query found: its world (0 asset, 1 settled, 2 moving), index, and earliest hit.</summary>
	internal struct WorldHit
	{
		public int World;
		public int Body;
		public float Fraction;
		public float3 Position;
		public float3 Normal;
	}

	internal struct WorldHits
	{
		public FixedList4096Bytes<WorldHit> Hits;
		public int Overflow;
	}

	/// <summary>One body near a motor: its world (0 asset, 1 settled, 2 moving), index, and world bounds.</summary>
	internal struct RegionBody
	{
		public int World;
		public int Body;
		public Aabb Box;
	}

	/// <summary>
	/// The bodies of a motor's worlds that touch a box around where it last queried, gathered with one broadphase walk per
	/// world. A query whose bounds lie inside the box is answered from these bodies alone (<see cref="MotorQueries.RunNear"/>):
	/// every body it could meet touches its bounds, so it is among them, and each is asked exactly as the broadphase asks it.
	/// Walking each world's tree for every query was the larger part of a job worker's motor time.
	/// </summary>
	/// <remarks>
	/// Kept between queries and between steps while the worlds stay as they are (<see cref="AssetVersion"/>,
	/// <see cref="CopyVersion"/>) and the motor's queries stay inside <see cref="Bounds"/>; gathered again otherwise.
	/// No bools: it is reached through a pointer from Burst code (see <see cref="MotorQueries.Run"/>).
	/// </remarks>
	internal struct MotorRegion
	{
		public Aabb Bounds;
		public int Gathered;
		public int AssetVersion;
		public int CopyVersion;
		/// <summary>1 when more bodies touched the box than fit: queries inside it walk the worlds as before.</summary>
		public int Overflow;
		/// <summary>Counts since the owner last read them: gathers, queries answered from the region, queries that walked the worlds.</summary>
		public int Gathers, Near, Far;
		public FixedList4096Bytes<RegionBody> Bodies;
	}

	/// <summary>
	/// Where Unity Physics keeps a query's context inside its query inputs, and the three context fields its broadphase sets
	/// before asking a body (Broadphase.BvhLeafProcessor): the body's index (which every hit then carries), "initialised", and
	/// the mesh child to start from (-1: the whole mesh). All internal to the package, so found by reflection once.
	/// </summary>
	/// <remarks>
	/// The public per-body queries (<c>RigidBody.CastRay</c> and the rest) leave the context zeroed: the hits carry no body
	/// index, and a mesh is searched from its first child only (MeshBvhChildIndex 0), so a mesh body misses hits the world
	/// query finds. Setting the three fields as the broadphase does makes a per-body query the broadphase's own.
	/// </remarks>
	internal struct QueryContextOffsets
	{
		/// <summary>1 when every field was found; 0 sends every query through the worlds' trees.</summary>
		public int Found;
		public int Ray;
		public int Cast;
		public int Distance;
		public int RigidBodyIndex;
		public int IsInitialized;
		public int MeshChild;

		public static QueryContextOffsets Find()
		{
			try
			{
				const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
				System.Reflection.FieldInfo ray = typeof(RaycastInput).GetField("QueryContext", any);
				System.Reflection.FieldInfo cast = typeof(ColliderCastInput).GetField("QueryContext", any);
				System.Reflection.FieldInfo distance = typeof(ColliderDistanceInput).GetField("QueryContext", any);
				if (ray == null || cast == null || distance == null || cast.FieldType != ray.FieldType || distance.FieldType != ray.FieldType)
				{
					return default;
				}
				System.Type context = ray.FieldType;
				System.Reflection.FieldInfo body = context.GetField("RigidBodyIndex", any);
				System.Reflection.FieldInfo initialized = context.GetField("IsInitialized", any);
				System.Reflection.FieldInfo child = context.GetField("MeshBvhChildIndex", any);
				if (body == null || initialized == null || child == null ||
					body.FieldType != typeof(int) || initialized.FieldType != typeof(bool) || child.FieldType != typeof(int))
				{
					return default;
				}
				return new QueryContextOffsets
				{
					Found = 1,
					Ray = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.GetFieldOffset(ray),
					Cast = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.GetFieldOffset(cast),
					Distance = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.GetFieldOffset(distance),
					RigidBodyIndex = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.GetFieldOffset(body),
					IsInitialized = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.GetFieldOffset(initialized),
					MeshChild = Unity.Collections.LowLevel.Unsafe.UnsafeUtility.GetFieldOffset(child),
				};
			}
			catch (System.Exception)
			{
				return default;
			}
		}
	}

	/// <summary>The deepest penetration into one body, outside any terrain hole.</summary>
	internal struct PenetrationCollector : ICollector<DistanceHit>
	{
		public int Body;
		public bool CheckHoles;
		[Unity.Collections.ReadOnly] public NativeArray<TerrainHoles> Holes;
		[Unity.Collections.ReadOnly] public NativeArray<byte> HoleCells;
		public bool Found;
		public float Deepest;
		public float3 Normal;
		public bool EarlyOutOnFirstHit => false;
		public float MaxFraction => 0f;
		public int NumHits => Found ? 1 : 0;

		public bool AddHit(DistanceHit hit)
		{
			if (hit.RigidBodyIndex != Body || (CheckHoles && BodyHits.HoleAt(Holes, HoleCells, Body, hit.Position)))
			{
				return false;
			}
			if (!Found || hit.Distance < Deepest)
			{
				Found = true;
				Deepest = hit.Distance;
				Normal = hit.SurfaceNormal;
			}
			return true;
		}
	}

	/// <summary>The motor's collectors: as <see cref="DistanceCollector"/>, <see cref="CastCollector"/> and <see cref="RayCollector"/>, writing through a pointer to the caller's hits.</summary>
	internal unsafe struct MotorDistanceCollector : ICollector<DistanceHit>
	{
		public BodyHits* Hits;
		public bool EarlyOutOnFirstHit => false;
		public float MaxFraction => 0f;
		public int NumHits => Hits->Bodies.Length;
		public bool AddHit(DistanceHit hit) => Hits->Add(hit.RigidBodyIndex, hit.Fraction, hit.Position, hit.SurfaceNormal);
	}

	internal unsafe struct MotorCastCollector : ICollector<ColliderCastHit>
	{
		public BodyHits* Hits;
		public CollisionWorld* World;
		public float3 Direction;
		public bool EarlyOutOnFirstHit => false;
		public float MaxFraction => 1f;
		public int NumHits => Hits->Bodies.Length;
		public bool AddHit(ColliderCastHit hit) =>
			(hit.Fraction <= 0f || !Faces.Back(*World, hit.RigidBodyIndex, hit.ColliderKey, Direction)) &&
			Hits->Add(hit.RigidBodyIndex, hit.Fraction, hit.Position, hit.SurfaceNormal);
	}

	internal unsafe struct MotorRayCollector : ICollector<Unity.Physics.RaycastHit>
	{
		public BodyHits* Hits;
		public CollisionWorld* World;
		public float3 Direction;
		public bool EarlyOutOnFirstHit => false;
		public float MaxFraction => 1f;
		public int NumHits => Hits->Bodies.Length;
		public bool AddHit(Unity.Physics.RaycastHit hit) =>
			!Faces.Back(*World, hit.RigidBodyIndex, hit.ColliderKey, Direction) && Hits->Add(hit.RigidBodyIndex, hit.Fraction, hit.Position, hit.SurfaceNormal);
	}

	/// <summary>
	/// The motor's queries against <see cref="MotorWorldsData"/>, Burst-compiled and called directly from managed code (no job):
	/// the same collectors as the shadow comparison (one-sided mesh faces, terrain holes, each body's earliest hit).
	/// </summary>
	[BurstCompile]
	internal static class MotorQueries
	{
		/// <remarks>
		/// <paramref name="scratch"/> points at the caller's <see cref="BodyHits"/>, kept between queries: the collectors write
		/// through it, and each world only clears its length. Built fresh per world, its 4 KB hit list was zeroed three times
		/// a query and copied into and out of each collector: a quarter of a job worker's motor time went to memset and memcpy.
		/// A pointer, not a ref: Burst refuses a direct call with a ref to a struct holding bools (BC1063, not blittable), and
		/// the editor hides that by running the managed method instead; only the player build fails.
		/// </remarks>
		[BurstCompile]
		public static unsafe void Run(ref MotorWorldsData worlds, ref MotorQuery q, ref WorldHits output, System.IntPtr scratch) =>
			RunWith(ref worlds, ref q, (PhysicsCollider*)q.Shape.GetUnsafePtr(), ref output, (BodyHits*)scratch);

		/// <summary>
		/// <see cref="Run"/> with the query's shape given as a pointer (<paramref name="shape"/>; unused by a raycast): the
		/// compiled motor step builds its query capsules on the stack (<see cref="MotorKernel"/>).
		/// </summary>
		internal static unsafe void RunWith(ref MotorWorldsData worlds, ref MotorQuery q, PhysicsCollider* shape, ref WorldHits output, BodyHits* found)
		{
			output.Hits.Clear();
			output.Overflow = 0;
			float3 middle = (q.A + q.B) * 0.5f;
			for (int world = 0; world < 3; ++world)
			{
				ref CollisionWorld collisionWorld = ref (world == 0 ? ref worlds.Static : ref (world == 1 ? ref worlds.Settled : ref worlds.Moving));
				if (collisionWorld.NumBodies == 0)
				{
					continue;
				}
				found->Bodies.Clear();
				found->Overflow = false;
				found->Holes = worlds.Holes;
				found->HoleCells = worlds.HoleCells;
				found->CheckHoles = world == 0;
				CollisionWorld* worldPointer = (CollisionWorld*)Unity.Collections.LowLevel.Unsafe.UnsafeUtility.AddressOf(ref collisionWorld);
				switch (q.Kind)
				{
					case 0:
					{
						var input = new ColliderDistanceInput(default, 0f, new RigidTransform(quaternion.identity, middle));
						input.Collider = shape;
						var collector = new MotorDistanceCollector { Hits = found };
						collisionWorld.CalculateDistance(input, ref collector);
						break;
					}
					case 1:
					{
						var input = new ColliderCastInput(default, middle, middle + q.Direction * q.Distance, quaternion.identity);
						input.Collider = shape;
						var collector = new MotorCastCollector { Hits = found, World = worldPointer, Direction = q.Direction };
						collisionWorld.CastCollider(input, ref collector);
						break;
					}
					default:
					{
						var input = new RaycastInput
						{
							Start = q.A,
							End = q.A + q.Direction * q.Distance,
							Filter = new CollisionFilter { BelongsTo = ~0u, CollidesWith = q.Mask, GroupIndex = 0 },
						};
						var collector = new MotorRayCollector { Hits = found, World = worldPointer, Direction = q.Direction };
						collisionWorld.CastRay(input, ref collector);
						break;
					}
				}
				Append(ref output, found, world);
			}
		}

		/// <summary>One world's hits (<paramref name="found"/>) onto the query's.</summary>
		private static unsafe void Append(ref WorldHits output, BodyHits* found, int world)
		{
			if (found->Overflow)
			{
				output.Overflow = 1;
			}
			for (int i = 0; i < found->Bodies.Length; ++i)
			{
				if (output.Hits.Length == output.Hits.Capacity)
				{
					output.Overflow = 1;
					break;
				}
				BodyHit hit = found->Bodies[i];
				output.Hits.Add(new WorldHit { World = world, Body = hit.Body, Fraction = hit.Fraction, Position = hit.Position, Normal = hit.Normal });
			}
		}

		/// <summary>
		/// As <see cref="Run"/>, from the bodies gathered round the motor (<see cref="MotorRegion"/>, behind
		/// <paramref name="region"/>), gathering them again first when the worlds changed or the query reaches outside them.
		/// Finds the same bodies at the same distances; only the order they are met in may differ.
		/// </summary>
		[BurstCompile]
		public static unsafe void RunNear(ref MotorWorldsData worlds, ref MotorQuery q, ref WorldHits output, System.IntPtr scratch,
			System.IntPtr region, ref QueryContextOffsets offsets, int assetVersion, int copyVersion, float margin) =>
			RunNearWith(ref worlds, ref q, (PhysicsCollider*)q.Shape.GetUnsafePtr(), ref output, (BodyHits*)scratch, (MotorRegion*)region,
				ref offsets, assetVersion, copyVersion, margin);

		/// <summary>True when <see cref="RunNear"/> would gather the bodies round the motor again before answering the query.</summary>
		internal static unsafe bool WouldGather(ref MotorQuery q, PhysicsCollider* shape, MotorRegion* near, int assetVersion, int copyVersion) =>
			near->Gathered == 0 || near->AssetVersion != assetVersion || near->CopyVersion != copyVersion || !near->Bounds.Contains(QueryBox(ref q, shape));

		/// <summary><see cref="RunNear"/> with the query's shape given as a pointer (see <see cref="RunWith"/>).</summary>
		internal static unsafe void RunNearWith(ref MotorWorldsData worlds, ref MotorQuery q, PhysicsCollider* shape, ref WorldHits output, BodyHits* found,
			MotorRegion* near, ref QueryContextOffsets offsets, int assetVersion, int copyVersion, float margin)
		{
			Aabb box = QueryBox(ref q, shape);
			if (near->Gathered == 0 || near->AssetVersion != assetVersion || near->CopyVersion != copyVersion || !near->Bounds.Contains(box))
			{
				Gather(ref worlds, near, box, margin);
				near->AssetVersion = assetVersion;
				near->CopyVersion = copyVersion;
			}
			if (near->Overflow != 0)
			{
				near->Far++;
				RunWith(ref worlds, ref q, shape, ref output, found);
				return;
			}
			near->Near++;
			output.Hits.Clear();
			output.Overflow = 0;
			float3 middle = (q.A + q.B) * 0.5f;
			for (int world = 0; world < 3; ++world)
			{
				ref CollisionWorld collisionWorld = ref (world == 0 ? ref worlds.Static : ref (world == 1 ? ref worlds.Settled : ref worlds.Moving));
				if (collisionWorld.NumBodies == 0)
				{
					continue;
				}
				found->Bodies.Clear();
				found->Overflow = false;
				found->Holes = worlds.Holes;
				found->HoleCells = worlds.HoleCells;
				found->CheckHoles = world == 0;
				CollisionWorld* worldPointer = (CollisionWorld*)Unity.Collections.LowLevel.Unsafe.UnsafeUtility.AddressOf(ref collisionWorld);
				for (int i = 0; i < near->Bodies.Length; ++i)
				{
					RegionBody candidate = near->Bodies[i];
					if (candidate.World != world || !candidate.Box.Overlaps(box))
					{
						continue;
					}
					RigidBody body = collisionWorld.Bodies[candidate.Body];
					switch (q.Kind)
					{
						case 0:
						{
							var input = new ColliderDistanceInput(default, 0f, new RigidTransform(quaternion.identity, middle));
							input.Collider = shape;
							input.Scale = 1f;
							AsBroadphaseAsks(&input, offsets.Distance, ref offsets, candidate.Body);
							var collector = new MotorDistanceCollector { Hits = found };
							body.CalculateDistance(input, ref collector);
							break;
						}
						case 1:
						{
							var input = new ColliderCastInput(default, middle, middle + q.Direction * q.Distance, quaternion.identity);
							input.Collider = shape;
							input.QueryColliderScale = 1f;
							AsBroadphaseAsks(&input, offsets.Cast, ref offsets, candidate.Body);
							var collector = new MotorCastCollector { Hits = found, World = worldPointer, Direction = q.Direction };
							body.CastCollider(input, ref collector);
							break;
						}
						default:
						{
							var input = new RaycastInput
							{
								Start = q.A,
								End = q.A + q.Direction * q.Distance,
								Filter = new CollisionFilter { BelongsTo = ~0u, CollidesWith = q.Mask, GroupIndex = 0 },
							};
							// The broadphase asks nothing of an empty filter.
							if (input.Filter.IsEmpty)
							{
								break;
							}
							AsBroadphaseAsks(&input, offsets.Ray, ref offsets, candidate.Body);
							var collector = new MotorRayCollector { Hits = found, World = worldPointer, Direction = q.Direction };
							body.CastRay(input, ref collector);
							break;
						}
					}
				}
				Append(ref output, found, world);
			}
		}

		/// <summary>The context a broadphase leaf gives a body before asking it (Broadphase.BvhLeafProcessor): its index, set up, whole mesh.</summary>
		private static unsafe void AsBroadphaseAsks(void* input, int contextOffset, ref QueryContextOffsets offsets, int body)
		{
			byte* context = (byte*)input + contextOffset;
			*(int*)(context + offsets.RigidBodyIndex) = body;
			*(context + offsets.IsInitialized) = 1;
			*(int*)(context + offsets.MeshChild) = -1;
		}

		/// <summary>
		/// Bounds every body the query could meet touches: the ray's segment, or the capsule where it starts and (a sweep)
		/// where it ends, with room for the queries' contact tolerances.
		/// </summary>
		private static unsafe Aabb QueryBox(ref MotorQuery q, PhysicsCollider* shape)
		{
			Aabb box;
			if (q.Kind == 2)
			{
				float3 end = q.A + q.Direction * q.Distance;
				box = new Aabb { Min = math.min(q.A, end), Max = math.max(q.A, end) };
			}
			else
			{
				box = shape->CalculateAabb(new RigidTransform(quaternion.identity, (q.A + q.B) * 0.5f));
				if (q.Kind == 1)
				{
					float3 sweep = q.Direction * q.Distance;
					box.Min = math.min(box.Min, box.Min + sweep);
					box.Max = math.max(box.Max, box.Max + sweep);
				}
			}
			box.Expand(QueryBoxPadding);
			return box;
		}

		/// <summary>Room round a query's bounds for contact tolerances, metres (far more than Unity Physics allows itself).</summary>
		private const float QueryBoxPadding = 0.05f;

		/// <summary>The bodies of each world touching <paramref name="box"/> grown by <paramref name="margin"/>, in world order.</summary>
		private static unsafe void Gather(ref MotorWorldsData worlds, MotorRegion* near, Aabb box, float margin)
		{
			box.Expand(margin);
			near->Bounds = box;
			near->Gathered = 1;
			near->Gathers++;
			near->Overflow = 0;
			near->Bodies.Clear();
			var indices = new NativeList<int>(64, Allocator.Temp);
			for (int world = 0; world < 3 && near->Overflow == 0; ++world)
			{
				ref CollisionWorld collisionWorld = ref (world == 0 ? ref worlds.Static : ref (world == 1 ? ref worlds.Settled : ref worlds.Moving));
				if (collisionWorld.NumBodies == 0)
				{
					continue;
				}
				indices.Clear();
				collisionWorld.OverlapAabb(new OverlapAabbInput { Aabb = box, Filter = CollisionFilter.Default }, ref indices);
				for (int i = 0; i < indices.Length; ++i)
				{
					int index = indices[i];
					Aabb bounds = collisionWorld.Bodies[index].CalculateAabb();
					if (!bounds.Overlaps(box))
					{
						continue;
					}
					if (near->Bodies.Length == near->Bodies.Capacity)
					{
						near->Overflow = 1;
						break;
					}
					near->Bodies.Add(new RegionBody { World = world, Body = index, Box = bounds });
				}
			}
			indices.Dispose();
		}

		/// <summary>1 when the capsule at <paramref name="pose"/> penetrates the body, with the way out and how far.</summary>
		[BurstCompile]
		public static unsafe int Penetrate(ref MotorWorldsData worlds, int world, int body, ref BlobAssetReference<PhysicsCollider> capsule,
			ref RigidTransform pose, ref QueryContextOffsets offsets, out float3 direction, out float distance) =>
			PenetrateWith(ref worlds, world, body, (PhysicsCollider*)capsule.GetUnsafePtr(), ref pose, ref offsets, out direction, out distance);

		/// <summary><see cref="Penetrate"/> with the motor's capsule given as a pointer (the compiled motor step).</summary>
		internal static unsafe int PenetrateWith(ref MotorWorldsData worlds, int world, int body, PhysicsCollider* capsule,
			ref RigidTransform pose, ref QueryContextOffsets offsets, out float3 direction, out float distance)
		{
			direction = float3.zero;
			distance = 0f;
			CollisionWorld collisionWorld = world == 0 ? worlds.Static : world == 1 ? worlds.Settled : worlds.Moving;
			if (body < 0 || body >= collisionWorld.NumBodies)
			{
				return 0;
			}
			var collector = new PenetrationCollector { Body = body, CheckHoles = world == 0, Holes = worlds.Holes, HoleCells = worlds.HoleCells };
			var input = new ColliderDistanceInput(default, 0f, pose);
			input.Collider = capsule;
			if (offsets.Found != 0)
			{
				// The body alone, asked as the broadphase asks it (QueryContextOffsets): the public per-body query leaves the
				// mesh start at its first child, which missed penetrations the world query finds.
				input.Scale = 1f;
				AsBroadphaseAsks(&input, offsets.Distance, ref offsets, body);
				collisionWorld.Bodies[body].CalculateDistance(input, ref collector);
			}
			else
			{
				// Through the world, keeping only this body's hits.
				collisionWorld.CalculateDistance(input, ref collector);
			}
			if (!collector.Found || collector.Deepest >= 0f)
			{
				return 0;
			}
			direction = collector.Normal;
			distance = -collector.Deepest;
			return 1;
		}
	}

	/// <summary>
	/// A character motor's queries answered by the Unity Physics worlds of its scene copy (<see cref="SceneMotorWorlds"/>).
	/// Bodies keep their ids across ticks: the asset world's never change; the copy's colliders hold a slot for life.
	/// Mirrors hold no triggers, so trigger queries find nothing.
	/// </summary>
	public sealed class UnityPhysicsMotorCollision : IMotorCollision
	{
		private const ulong AssetTag = MotorBodyIds.AssetTag;
		private const ulong CopyTag = MotorBodyIds.CopyTag;
		private const ulong TagMask = MotorBodyIds.TagMask;

		public readonly SceneMotorWorlds Worlds;
		private WorldHits hits;
		/// <summary>
		/// Each world's hits during a query (MotorQueries.Run), kept so it is never zeroed or copied whole. Outside the managed
		/// heap, as <see cref="region"/> is, so the compiled motor step (<see cref="MotorKernel"/>) can reach both through
		/// pointers while a job runs; freed with this object.
		/// </summary>
		private readonly unsafe BodyHits* scratch;

		/// <summary>The bodies near this motor (<see cref="MotorRegion"/>), kept between its queries and steps.</summary>
		private readonly unsafe MotorRegion* region;

		/// <summary>
		/// True: queries are answered from the bodies gathered round each motor (<see cref="MotorRegion"/>); false: every query
		/// walks the worlds' trees. Same answers either way; the tests compare them.
		/// </summary>
		public static bool NearQueries = true;

		/// <summary>How far past a query's bounds a motor gathers bodies, metres: room for the step's later queries and the next steps.</summary>
		public static float NearMargin = 1.5f;

		/// <summary>Where Unity Physics keeps the query context its broadphase sets (found once; Found 0 turns near queries off).</summary>
		internal static readonly QueryContextOffsets ContextOffsets = QueryContextOffsets.Find();

		/// <summary>True when Unity Physics' query context was found, so <see cref="NearQueries"/> can be used.</summary>
		public static bool NearQueriesAvailable => ContextOffsets.Found != 0;

		/// <summary>Near-query counts over every motor since start: gathers, queries answered from the gathered bodies, queries that walked the worlds.</summary>
		public static long NearGathers, NearAnswered, NearWalked;

		/// <summary>Queries since this motor last added its counts to the shared ones (added in batches: shared counters are contended).</summary>
		private int unreported;

		/// <summary>
		/// Keys compared field by field: a dictionary keyed by a tuple with no comparer reads EqualityComparer.Default (a full
		/// memory barrier under IL2CPP) and compares each field through its own Default. Same answers.
		/// </summary>
		private sealed class QueryKeyComparer : IEqualityComparer<(float3 axis, float radius, uint mask)>
		{
			public static readonly QueryKeyComparer Instance = new QueryKeyComparer();
			public bool Equals((float3 axis, float radius, uint mask) a, (float3 axis, float radius, uint mask) b) =>
				a.axis.Equals(b.axis) && a.radius.Equals(b.radius) && a.mask == b.mask;
			public int GetHashCode((float3 axis, float radius, uint mask) key) =>
				((key.axis.GetHashCode() * 397) ^ key.radius.GetHashCode()) * 397 ^ (int)key.mask;
		}

		private sealed class MotorKeyComparer : IEqualityComparer<(float radius, float height, float3 center)>
		{
			public static readonly MotorKeyComparer Instance = new MotorKeyComparer();
			public bool Equals((float radius, float height, float3 center) a, (float radius, float height, float3 center) b) =>
				a.radius.Equals(b.radius) && a.height.Equals(b.height) && a.center.Equals(b.center);
			public int GetHashCode((float radius, float height, float3 center) key) =>
				((key.radius.GetHashCode() * 397) ^ key.height.GetHashCode()) * 397 ^ key.center.GetHashCode();
		}

		private static readonly Dictionary<(float3 axis, float radius, uint mask), BlobAssetReference<PhysicsCollider>> queryCapsules =
			new Dictionary<(float3, float, uint), BlobAssetReference<PhysicsCollider>>(QueryKeyComparer.Instance);
		private static readonly Dictionary<(float radius, float height, float3 center), BlobAssetReference<PhysicsCollider>> motorCapsules =
			new Dictionary<(float, float, float3), BlobAssetReference<PhysicsCollider>>(MotorKeyComparer.Instance);

		/// <summary>This motor's own view of the shared capsule shapes (a motor steps on one thread at a time; the shared caches take a lock).</summary>
		private readonly Dictionary<(float3 axis, float radius, uint mask), BlobAssetReference<PhysicsCollider>> ownQueryCapsules =
			new Dictionary<(float3, float, uint), BlobAssetReference<PhysicsCollider>>(QueryKeyComparer.Instance);
		private readonly Dictionary<(float radius, float height, float3 center), BlobAssetReference<PhysicsCollider>> ownMotorCapsules =
			new Dictionary<(float, float, float3), BlobAssetReference<PhysicsCollider>>(MotorKeyComparer.Instance);

		public unsafe UnityPhysicsMotorCollision(SceneMotorWorlds worlds)
		{
			Worlds = worlds;
			scratch = (BodyHits*)Unity.Collections.LowLevel.Unsafe.UnsafeUtility.Malloc(sizeof(BodyHits), 16, Allocator.Persistent);
			Unity.Collections.LowLevel.Unsafe.UnsafeUtility.MemClear(scratch, sizeof(BodyHits));
			region = (MotorRegion*)Unity.Collections.LowLevel.Unsafe.UnsafeUtility.Malloc(sizeof(MotorRegion), 16, Allocator.Persistent);
			Unity.Collections.LowLevel.Unsafe.UnsafeUtility.MemClear(region, sizeof(MotorRegion));
		}

		/// <summary>Frees the query scratch and the near bodies (nothing else holds them once the motor is gone).</summary>
		unsafe ~UnityPhysicsMotorCollision()
		{
			if (scratch != null)
			{
				Unity.Collections.LowLevel.Unsafe.UnsafeUtility.Free(scratch, Allocator.Persistent);
			}
			if (region != null)
			{
				Unity.Collections.LowLevel.Unsafe.UnsafeUtility.Free(region, Allocator.Persistent);
			}
		}

		/// <summary>A whole (unstreamed) world with no interactive bodies: the queries read only data made before the step.</summary>
		public bool ThreadSafe => !Worlds.Asset.Streamed && Worlds.Copy.InteractiveBodies == 0;

		public void PrepareForStep()
		{
			if (Worlds.Alive)
			{
				Worlds.Current();
				if (FishMMO.Shared.MotorKernelBatch.Active && ThreadSafe)
				{
					Worlds.RefreshKernel();
				}
			}
		}


		/// <summary>
		/// What the compiled motor step needs of this motor's collision: the worlds as of this tick's preparation, the bodies
		/// gathered round the motor and the query scratch (the very ones its managed queries use), and the motor's capsule
		/// shape for <paramref name="radius"/>, <paramref name="height"/> and <paramref name="center"/>. False when the step
		/// cannot be compiled here (a streamed world, interactive bodies, worlds gone or not prepared, ids that do not lead
		/// back to their bodies).
		/// </summary>
		internal unsafe bool TryKernelHandles(float radius, float height, Vector3 center, out KernelWorlds* worlds, out MotorRegion* near,
			out BodyHits* found, out PhysicsCollider* motorShape)
		{
			worlds = null;
			near = null;
			found = null;
			motorShape = null;
			if (!Worlds.Alive || !ThreadSafe)
			{
				return false;
			}
			KernelWorlds* kernel = Worlds.Kernel;
			if (kernel == null || kernel->Valid == 0 || kernel->AssetVersion != Worlds.Asset.Version || kernel->CopyVersion != Worlds.Copy.WorldsVersion)
			{
				return false;
			}
			BlobAssetReference<PhysicsCollider> shape = MotorShape(new MotorCapsule { Radius = radius, Height = height, Center = center });
			worlds = kernel;
			near = region;
			found = scratch;
			motorShape = (PhysicsCollider*)shape.GetUnsafePtr();
			return true;
		}

		/// <summary>Counts queries the compiled step answered from this motor's near bodies, as its managed queries count theirs.</summary>
		internal void NoteKernelQueries(int count)
		{
			if (count <= 0)
			{
				return;
			}
			unreported += count;
			if (unreported >= 256)
			{
				ReportNearCounts();
			}
		}

		private BlobAssetReference<PhysicsCollider> QueryCapsule(float3 axis, float radius, uint mask)
		{
			var key = (axis, radius, mask);
			if (ownQueryCapsules.TryGetValue(key, out BlobAssetReference<PhysicsCollider> shape))
			{
				return shape;
			}
			lock (queryCapsules)
			{
				if (!queryCapsules.TryGetValue(key, out shape))
				{
					shape = Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry { Vertex0 = -axis * 0.5f, Vertex1 = axis * 0.5f, Radius = radius },
						new CollisionFilter { BelongsTo = ~0u, CollidesWith = mask, GroupIndex = 0 }, PhysicsMaterial.Default);
					queryCapsules[key] = shape;
				}
			}
			ownQueryCapsules[key] = shape;
			return shape;
		}

		/// <summary>The motor's capsule in the character's frame (Unity's Y-axis capsule: centre, radius, full height).</summary>
		private BlobAssetReference<PhysicsCollider> MotorShape(in MotorCapsule capsule)
		{
			var key = (capsule.Radius, capsule.Height, (float3)capsule.Center);
			if (ownMotorCapsules.TryGetValue(key, out BlobAssetReference<PhysicsCollider> shape))
			{
				return shape;
			}
			lock (motorCapsules)
			{
				if (!motorCapsules.TryGetValue(key, out shape))
				{
					float half = math.max(0f, capsule.Height * 0.5f - capsule.Radius);
					float3 center = capsule.Center;
					shape = Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry
					{
						Vertex0 = center - new float3(0f, half, 0f),
						Vertex1 = center + new float3(0f, half, 0f),
						Radius = capsule.Radius,
					}, new CollisionFilter { BelongsTo = ~0u, CollidesWith = ~0u, GroupIndex = 0 }, PhysicsMaterial.Default);
					motorCapsules[key] = shape;
				}
			}
			ownMotorCapsules[key] = shape;
			return shape;
		}

		private unsafe int Run(ref MotorQuery query)
		{
			if (!Worlds.Alive)
			{
				hits.Hits.Clear();
				return 0;
			}
			Worlds.Cover(query.A);
			ref MotorWorldsData worlds = ref Worlds.Current();
			QueryContextOffsets offsets = ContextOffsets;
			if (NearQueries && offsets.Found != 0)
			{
				MotorQueries.RunNear(ref worlds, ref query, ref hits, (System.IntPtr)scratch, (System.IntPtr)region,
					ref offsets, Worlds.Asset.Version, Worlds.Copy.WorldsVersion, NearMargin);
				if (++unreported >= 256)
				{
					ReportNearCounts();
				}
			}
			else
			{
				MotorQueries.Run(ref worlds, ref query, ref hits, (System.IntPtr)scratch);
			}
			return hits.Hits.Length;
		}

		/// <summary>Adds this motor's near-query counts to the shared ones.</summary>
		private unsafe void ReportNearCounts()
		{
			unreported = 0;
			if (region->Gathers != 0)
			{
				System.Threading.Interlocked.Add(ref NearGathers, region->Gathers);
			}
			if (region->Near != 0)
			{
				System.Threading.Interlocked.Add(ref NearAnswered, region->Near);
			}
			if (region->Far != 0)
			{
				System.Threading.Interlocked.Add(ref NearWalked, region->Far);
			}
			region->Gathers = region->Near = region->Far = 0;
		}

		private MotorBody BodyOf(in WorldHit hit, out MotorBodyFlags flags)
		{
			flags = MotorBodyFlags.None;
			if (hit.World == 0)
			{
				List<int> keys = Worlds.Asset.Keys;
				return hit.Body >= 0 && hit.Body < keys.Count ? new MotorBody(MotorBodyIds.Asset(keys[hit.Body])) : MotorBody.None;
			}
			SceneCopyCollisionWorld copy = Worlds.Copy;
			List<int> slots = hit.World == 1 ? copy.SettledSlots : copy.MovingSlots;
			List<MotorBodyFlags> bodyFlags = hit.World == 1 ? copy.SettledFlags : copy.MovingFlags;
			if (hit.Body < 0 || hit.Body >= slots.Count)
			{
				return MotorBody.None;
			}
			flags = bodyFlags[hit.Body];
			return new MotorBody(MotorBodyIds.Copy(slots[hit.Body]));
		}

		/// <summary>The body's world and index this tick; false when it is not in a world now.</summary>
		private bool Locate(MotorBody body, out int world, out int index)
		{
			world = index = -1;
			ulong tag = body.Id & TagMask;
			int number = (int)(body.Id & 0xFFFFFFFFUL) - 1;
			if (tag == AssetTag)
			{
				world = 0;
				return number >= 0 && Worlds.Asset.TryIndexOf(number, out index);
			}
			if (tag != CopyTag || number < 0)
			{
				return false;
			}
			return Worlds.Copy.TryLocateSlot(number, out world, out index);
		}

		public int OverlapCapsule(Vector3 bottom, Vector3 top, float radius, int layers, QueryTriggerInteraction triggers, MotorOverlap[] results)
		{
			var query = new MotorQuery { Kind = 0, A = bottom, B = top, Mask = (uint)layers, Shape = QueryCapsule((float3)top - (float3)bottom, radius, (uint)layers) };
			int count = Run(ref query);
			int written = 0;
			for (int i = 0; i < count && written < results.Length; ++i)
			{
				WorldHit hit = hits.Hits[i];
				MotorBody body = BodyOf(hit, out MotorBodyFlags flags);
				if (!body.IsNone)
				{
					results[written++] = new MotorOverlap { Body = body, Flags = flags };
				}
			}
			return written;
		}

		public int CapsuleCast(Vector3 bottom, Vector3 top, float radius, Vector3 direction, float distance, int layers, QueryTriggerInteraction triggers, MotorHit[] results)
		{
			var query = new MotorQuery
			{
				Kind = 1,
				A = bottom,
				B = top,
				Direction = direction,
				Distance = distance,
				Mask = (uint)layers,
				Shape = QueryCapsule((float3)top - (float3)bottom, radius, (uint)layers),
			};
			return Hits(Run(ref query), distance, results);
		}

		public int Raycast(Vector3 origin, Vector3 direction, float distance, int layers, QueryTriggerInteraction triggers, MotorHit[] results)
		{
			var query = new MotorQuery { Kind = 2, A = origin, B = origin, Direction = direction, Distance = distance, Mask = (uint)layers };
			return Hits(Run(ref query), distance, results);
		}

		/// <summary>The found bodies as motor hits; when more were found than fit, the nearest are kept.</summary>
		private int Hits(int count, float distance, MotorHit[] results)
		{
			if (count > results.Length)
			{
				// Few enough to sort in place: keep the nearest (PhysX keeps an arbitrary subset).
				for (int i = 1; i < count; ++i)
				{
					WorldHit key = hits.Hits[i];
					int j = i - 1;
					while (j >= 0 && hits.Hits[j].Fraction > key.Fraction)
					{
						hits.Hits[j + 1] = hits.Hits[j];
						j--;
					}
					hits.Hits[j + 1] = key;
				}
			}
			int written = 0;
			for (int i = 0; i < count && written < results.Length; ++i)
			{
				WorldHit hit = hits.Hits[i];
				MotorBody body = BodyOf(hit, out MotorBodyFlags flags);
				if (body.IsNone)
				{
					continue;
				}
				results[written++] = new MotorHit
				{
					Body = body,
					Flags = flags,
					Point = hit.Position,
					Normal = hit.Normal,
					Distance = hit.Fraction * distance,
				};
			}
			return written;
		}

		public bool ComputePenetration(in MotorCapsule capsule, Vector3 position, Quaternion rotation, MotorBody body, out Vector3 direction, out float distance)
		{
			direction = Vector3.zero;
			distance = 0f;
			if (!Worlds.Alive)
			{
				return false;
			}
			Worlds.Cover(position);
			if (!Locate(body, out int world, out int index))
			{
				return false;
			}
			BlobAssetReference<PhysicsCollider> shape = MotorShape(capsule);
			var pose = new RigidTransform(rotation, position);
			QueryContextOffsets offsets = NearQueries ? ContextOffsets : default;
			if (MotorQueries.Penetrate(ref Worlds.Current(), world, index, ref shape, ref pose, ref offsets, out float3 way, out float depth) == 0)
			{
				return false;
			}
			direction = way;
			distance = depth;
			return true;
		}

		public Rigidbody AttachedRigidbody(MotorBody body)
		{
			UnityEngine.Collider collider = ColliderOf(body);
			return collider != null ? collider.attachedRigidbody : null;
		}

		public UnityEngine.Collider ColliderOf(MotorBody body)
		{
			if ((body.Id & TagMask) != CopyTag)
			{
				return null;
			}
			return Worlds.Copy.ColliderAtSlot((int)(body.Id & 0xFFFFFFFFUL) - 1);
		}
	}
}
