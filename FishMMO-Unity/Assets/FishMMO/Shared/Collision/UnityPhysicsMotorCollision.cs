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
	public sealed class SceneMotorWorlds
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
			}
			return ref data;
		}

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
			SceneManager.sceneUnloaded += OnSceneUnloaded;
			SceneManager.sceneLoaded += OnSceneLoaded;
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
				// An unsaved scene has no path: its own world, never shared.
				string key = string.IsNullOrEmpty(scene.path) ? $"handle:{scene.handle}" : scene.path;
				if (!assets.TryGetValue(key, out asset))
				{
					asset = SceneAssetCollisionWorld.Build(scene);
					assets[key] = asset;
					Debug.Log($"[MotorCollisionWorlds] Unity Physics world for '{scene.name}': {asset.Describe()}.");
				}
			}
			var worlds = new SceneMotorWorlds(scene, asset, new SceneCopyCollisionWorld(scene, copyShapes), streamed);
			copies[scene] = worlds;
			return worlds;
		}

		/// <summary>Disposes every world (tests; a server shutting down).</summary>
		public static void DisposeAll()
		{
			foreach (SceneMotorWorlds worlds in copies.Values)
			{
				worlds.Copy.Dispose();
				if (worlds.OwnsAsset)
				{
					worlds.Asset.Dispose();
				}
			}
			copies.Clear();
			foreach (SceneMotorWorlds worlds in physicsScenes.Values)
			{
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
				streamed.Copy.Dispose();
				streamed.Asset.Dispose();
			}

			if (copies.TryGetValue(scene, out SceneMotorWorlds worlds))
			{
				copies.Remove(scene);
				worlds.Copy.Dispose();
				if (worlds.OwnsAsset)
				{
					worlds.Asset.Dispose();
				}
			}
		}

		/// <summary>One report line: the worlds kept.</summary>
		public static string Describe()
		{
			var text = new System.Text.StringBuilder($"Motor collision on Unity Physics: {assets.Count} scene asset world(s), {copies.Count} copy world(s), {physicsScenes.Count} streamed physics scene(s).");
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

	/// <summary>
	/// The motor's queries against <see cref="MotorWorldsData"/>, Burst-compiled and called directly from managed code (no job):
	/// the same collectors as the shadow comparison (one-sided mesh faces, terrain holes, each body's earliest hit).
	/// </summary>
	[BurstCompile]
	internal static class MotorQueries
	{
		[BurstCompile]
		public static void Run(ref MotorWorldsData worlds, ref MotorQuery q, ref WorldHits output)
		{
			output.Hits.Clear();
			output.Overflow = 0;
			float3 middle = (q.A + q.B) * 0.5f;
			for (int world = 0; world < 3; ++world)
			{
				CollisionWorld collisionWorld = world == 0 ? worlds.Static : world == 1 ? worlds.Settled : worlds.Moving;
				if (collisionWorld.NumBodies == 0)
				{
					continue;
				}
				var found = new BodyHits { Holes = worlds.Holes, HoleCells = worlds.HoleCells, CheckHoles = world == 0 };
				switch (q.Kind)
				{
					case 0:
					{
						var input = new ColliderDistanceInput(q.Shape, 0f, new RigidTransform(quaternion.identity, middle));
						var collector = new DistanceCollector { Hits = found };
						collisionWorld.CalculateDistance(input, ref collector);
						found = collector.Hits;
						break;
					}
					case 1:
					{
						var input = new ColliderCastInput(q.Shape, middle, middle + q.Direction * q.Distance, quaternion.identity);
						var collector = new CastCollector { Hits = found, World = collisionWorld, Direction = q.Direction };
						collisionWorld.CastCollider(input, ref collector);
						found = collector.Hits;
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
						var collector = new RayCollector { Hits = found, World = collisionWorld, Direction = q.Direction };
						collisionWorld.CastRay(input, ref collector);
						found = collector.Hits;
						break;
					}
				}
				if (found.Overflow)
				{
					output.Overflow = 1;
				}
				for (int i = 0; i < found.Bodies.Length; ++i)
				{
					if (output.Hits.Length == output.Hits.Capacity)
					{
						output.Overflow = 1;
						break;
					}
					BodyHit hit = found.Bodies[i];
					output.Hits.Add(new WorldHit { World = world, Body = hit.Body, Fraction = hit.Fraction, Position = hit.Position, Normal = hit.Normal });
				}
			}
		}

		/// <summary>1 when the capsule at <paramref name="pose"/> penetrates the body, with the way out and how far.</summary>
		[BurstCompile]
		public static int Penetrate(ref MotorWorldsData worlds, int world, int body, ref BlobAssetReference<PhysicsCollider> capsule,
			ref RigidTransform pose, out float3 direction, out float distance)
		{
			direction = float3.zero;
			distance = 0f;
			CollisionWorld collisionWorld = world == 0 ? worlds.Static : world == 1 ? worlds.Settled : worlds.Moving;
			if (body < 0 || body >= collisionWorld.NumBodies)
			{
				return 0;
			}
			// Through the world, keeping only this body's hits: RigidBody.CalculateDistance on a mesh body finds no hits
			// where the world query finds the penetration (primitives answer either way).
			var collector = new PenetrationCollector { Body = body, CheckHoles = world == 0, Holes = worlds.Holes, HoleCells = worlds.HoleCells };
			collisionWorld.CalculateDistance(new ColliderDistanceInput(capsule, 0f, pose), ref collector);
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
		private const ulong AssetTag = 1UL << 62;
		private const ulong CopyTag = 2UL << 62;
		private const ulong TagMask = 3UL << 62;

		public readonly SceneMotorWorlds Worlds;
		private WorldHits hits;

		private static readonly Dictionary<(float3 axis, float radius, uint mask), BlobAssetReference<PhysicsCollider>> queryCapsules =
			new Dictionary<(float3, float, uint), BlobAssetReference<PhysicsCollider>>();
		private static readonly Dictionary<(float radius, float height, float3 center), BlobAssetReference<PhysicsCollider>> motorCapsules =
			new Dictionary<(float, float, float3), BlobAssetReference<PhysicsCollider>>();

		/// <summary>This motor's own view of the shared capsule shapes (a motor steps on one thread at a time; the shared caches take a lock).</summary>
		private readonly Dictionary<(float3 axis, float radius, uint mask), BlobAssetReference<PhysicsCollider>> ownQueryCapsules =
			new Dictionary<(float3, float, uint), BlobAssetReference<PhysicsCollider>>();
		private readonly Dictionary<(float radius, float height, float3 center), BlobAssetReference<PhysicsCollider>> ownMotorCapsules =
			new Dictionary<(float, float, float3), BlobAssetReference<PhysicsCollider>>();

		public UnityPhysicsMotorCollision(SceneMotorWorlds worlds)
		{
			Worlds = worlds;
		}

		/// <summary>A whole (unstreamed) world with no interactive bodies: the queries read only data made before the step.</summary>
		public bool ThreadSafe => !Worlds.Asset.Streamed && Worlds.Copy.InteractiveBodies == 0;

		public void PrepareForStep()
		{
			if (Worlds.Alive)
			{
				Worlds.Current();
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

		private int Run(ref MotorQuery query)
		{
			if (!Worlds.Alive)
			{
				hits.Hits.Clear();
				return 0;
			}
			Worlds.Cover(query.A);
			MotorQueries.Run(ref Worlds.Current(), ref query, ref hits);
			return hits.Hits.Length;
		}

		private MotorBody BodyOf(in WorldHit hit, out MotorBodyFlags flags)
		{
			flags = MotorBodyFlags.None;
			if (hit.World == 0)
			{
				List<int> keys = Worlds.Asset.Keys;
				return hit.Body >= 0 && hit.Body < keys.Count ? new MotorBody(AssetTag | (uint)(keys[hit.Body] + 1)) : MotorBody.None;
			}
			SceneCopyCollisionWorld copy = Worlds.Copy;
			List<int> slots = hit.World == 1 ? copy.SettledSlots : copy.MovingSlots;
			List<MotorBodyFlags> bodyFlags = hit.World == 1 ? copy.SettledFlags : copy.MovingFlags;
			if (hit.Body < 0 || hit.Body >= slots.Count)
			{
				return MotorBody.None;
			}
			flags = bodyFlags[hit.Body];
			return new MotorBody(CopyTag | (uint)(slots[hit.Body] + 1));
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
			if (MotorQueries.Penetrate(ref Worlds.Current(), world, index, ref shape, ref pose, out float3 way, out float depth) == 0)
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
