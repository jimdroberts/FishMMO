using System.Collections.Generic;
using System.Text;
using FishMMO.Shared;
using KinematicCharacterController;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;
using UnityEngine.SceneManagement;
using ReadOnlyAttribute = Unity.Collections.ReadOnlyAttribute;
using RaycastHit = UnityEngine.RaycastHit;
using PhysicsCollider = Unity.Physics.Collider;
using PhysicsMaterial = Unity.Physics.Material;

namespace FishMMO.Collision
{
	/// <summary>
	/// Answers the character motor's recorded PhysX queries (<see cref="MotorQueryShadow"/>) a second time against Unity
	/// Physics mirrors of the same scenes, in a Burst job on the job workers, and compares the answers as the motor uses
	/// them: the nearest hit past distance 0 for sweeps and raycasts, the set of colliders for overlaps.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A diagnostic for moving the motor off PhysX: it shows how faithfully the scenes convert (terrain, holes, trees, props,
	/// doors, boats) and what the queries cost as jobs. Nothing the game does reads its answers.
	/// </para>
	/// <para>
	/// Each scene asset's terrain and props are built once into a world every loaded copy of that scene shares (stacked
	/// copies sit at the same coordinates); each copy's other colliders are rebuilt from their current poses on every checked
	/// tick.
	/// </para>
	/// </remarks>
	public static class MotorPhysicsShadow
	{
		/// <summary>True once <see cref="Enable"/> ran.</summary>
		public static bool Enabled { get; private set; }

		private enum Verdict { BothMiss, Match, Near, Off, OtherBody, PhysXOnly, UnityOnly, Overflow, Count }
		private enum OverlapVerdict { Same, PropsOnly, Differ, Overflow, Count }

		private static readonly Dictionary<string, SceneAssetCollisionWorld> assetWorlds = new Dictionary<string, SceneAssetCollisionWorld>();
		private static readonly Dictionary<Scene, SceneCopyCollisionWorld> copyWorlds = new Dictionary<Scene, SceneCopyCollisionWorld>();
		private static readonly ShapeCache copyShapes = new ShapeCache();
		private static readonly Dictionary<(float3 axis, float radius, uint mask), BlobAssetReference<PhysicsCollider>> capsules =
			new Dictionary<(float3, float, uint), BlobAssetReference<PhysicsCollider>>();

		private static readonly long[,] castVerdicts = new long[2, (int)Verdict.Count];
		private static readonly string[,] castExamples = new string[2, (int)Verdict.Count];
		private static readonly long[] overlapVerdicts = new long[(int)OverlapVerdict.Count];
		private static readonly string[] overlapExamples = new string[(int)OverlapVerdict.Count];
		private static long compared, skipped, ticks, matchedWithin01mm, matchedNormalsOff;
		private static double maxMatchedError, jobMilliseconds, prepareMilliseconds;
		private static string worldsDescription;

		/// <summary>Starts answering every checked tick's motor queries against Unity Physics as well.</summary>
		public static void Enable()
		{
			if (Enabled)
			{
				return;
			}
			Enabled = true;
			MotorQueryShadow.Recorded += OnRecorded;
			MotorQueryShadow.DescribeOther = Describe;
		}

		private static Scene SceneOf(PhysicsScene physicsScene)
		{
			for (int i = 0; i < SceneManager.sceneCount; ++i)
			{
				Scene scene = SceneManager.GetSceneAt(i);
				if (scene.isLoaded && scene.GetPhysicsScene() == physicsScene)
				{
					return scene;
				}
			}
			return default;
		}

		private static BlobAssetReference<PhysicsCollider> CapsuleShape(float3 axis, float radius, uint mask)
		{
			if (!capsules.TryGetValue((axis, radius, mask), out BlobAssetReference<PhysicsCollider> shape))
			{
				shape = Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry { Vertex0 = -axis * 0.5f, Vertex1 = axis * 0.5f, Radius = radius },
					new CollisionFilter { BelongsTo = ~0u, CollidesWith = mask, GroupIndex = 0 }, PhysicsMaterial.Default);
				capsules[(axis, radius, mask)] = shape;
			}
			return shape;
		}

		private struct Group
		{
			public SceneAssetCollisionWorld Asset;
			public SceneCopyCollisionWorld Copy;
			public List<int> Indices;
		}

		private static readonly Dictionary<PhysicsScene, Group> groups = new Dictionary<PhysicsScene, Group>();

		private static void OnRecorded()
		{
			IReadOnlyList<MotorQueryShadow.Query> queries = MotorQueryShadow.Queries;
			foreach (Group group in groups.Values)
			{
				group.Indices.Clear();
			}
			for (int i = 0; i < queries.Count; ++i)
			{
				MotorQueryShadow.Query query = queries[i];
				// The mirrors hold no triggers: only queries that ignore them can be answered alike.
				if (query.Triggers != QueryTriggerInteraction.Ignore)
				{
					skipped++;
					continue;
				}
				if (!groups.TryGetValue(query.Scene, out Group group))
				{
					Scene scene = SceneOf(query.Scene);
					if (!scene.IsValid())
					{
						skipped++;
						continue;
					}
					if (!assetWorlds.TryGetValue(scene.path, out SceneAssetCollisionWorld asset))
					{
						asset = SceneAssetCollisionWorld.Build(scene);
						assetWorlds[scene.path] = asset;
						worldsDescription = $"'{scene.name}': {asset.Describe()}";
						Debug.Log($"[MotorPhysicsShadow] Unity Physics world for {worldsDescription}.");
					}
					if (!copyWorlds.TryGetValue(scene, out SceneCopyCollisionWorld copy))
					{
						copy = new SceneCopyCollisionWorld(scene, copyShapes);
						copyWorlds[scene] = copy;
					}
					group = new Group { Asset = asset, Copy = copy, Indices = new List<int>() };
					groups[query.Scene] = group;
				}
				group.Indices.Add(i);
			}

			int total = 0;
			foreach (Group group in groups.Values)
			{
				total += group.Indices.Count;
			}
			if (total == 0)
			{
				return;
			}
			ticks++;

			var shapeList = new List<BlobAssetReference<PhysicsCollider>>();
			var shapeIndex = new Dictionary<BlobAssetReference<PhysicsCollider>, int>();
			var jobs = new List<(Group group, NativeArray<QueryIn> input, NativeArray<QueryOut> output, NativeArray<int2> overlaps, NativeArray<BlobAssetReference<PhysicsCollider>> shapes)>();
			var prepared = new List<QueryJob>();
			var preparing = System.Diagnostics.Stopwatch.StartNew();
			foreach (Group group in groups.Values)
			{
				if (group.Indices.Count == 0)
				{
					continue;
				}
				group.Copy.Rebuild();
				shapeList.Clear();
				shapeIndex.Clear();
				var input = new NativeArray<QueryIn>(group.Indices.Count, Allocator.TempJob);
				for (int j = 0; j < group.Indices.Count; ++j)
				{
					MotorQueryShadow.Query q = queries[group.Indices[j]];
					int shape = -1;
					if (q.Kind != MotorQueryShadow.Kind.Raycast)
					{
						BlobAssetReference<PhysicsCollider> blob = CapsuleShape((float3)q.B - (float3)q.A, q.Radius, (uint)q.Mask);
						if (!shapeIndex.TryGetValue(blob, out shape))
						{
							shape = shapeList.Count;
							shapeIndex[blob] = shape;
							shapeList.Add(blob);
						}
					}
					input[j] = new QueryIn
					{
						Kind = (byte)q.Kind,
						A = q.A,
						B = q.B,
						Direction = q.Direction,
						Distance = q.Distance,
						Mask = (uint)q.Mask,
						Shape = shape,
					};
				}
				var shapes = new NativeArray<BlobAssetReference<PhysicsCollider>>(math.max(1, shapeList.Count), Allocator.TempJob);
				for (int s = 0; s < shapeList.Count; ++s)
				{
					shapes[s] = shapeList[s];
				}
				var output = new NativeArray<QueryOut>(input.Length, Allocator.TempJob);
				var overlaps = new NativeArray<int2>(input.Length * QueryJob.MaxOverlaps, Allocator.TempJob);
				prepared.Add(new QueryJob
				{
					Static = group.Asset.World.CollisionWorld,
					Holes = group.Asset.Holes,
					HoleCells = group.Asset.HoleCells,
					Settled = group.Copy.Settled.CollisionWorld,
					Moving = group.Copy.Moving.CollisionWorld,
					Queries = input,
					Shapes = shapes,
					Results = output,
					Overlaps = overlaps,
				});
				jobs.Add((group, input, output, overlaps, shapes));
			}
			prepareMilliseconds += preparing.Elapsed.TotalMilliseconds;
			var started = System.Diagnostics.Stopwatch.StartNew();
			var handles = new NativeList<JobHandle>(prepared.Count, Allocator.Temp);
			foreach (QueryJob job in prepared)
			{
				handles.Add(job.Schedule(job.Queries.Length, 8));
			}
			JobHandle.CompleteAll(handles.AsArray());
			jobMilliseconds += started.Elapsed.TotalMilliseconds;
			handles.Dispose();

			foreach (var job in jobs)
			{
				for (int j = 0; j < job.group.Indices.Count; ++j)
				{
					MotorQueryShadow.Query q = queries[job.group.Indices[j]];
					compared++;
					if (q.Kind == MotorQueryShadow.Kind.Overlap)
					{
						CompareOverlap(q, job.group, job.output[j], job.overlaps, j * QueryJob.MaxOverlaps);
					}
					else
					{
						CompareHit(q, job.group, job.output[j]);
					}
				}
				job.input.Dispose();
				job.output.Dispose();
				job.overlaps.Dispose();
				job.shapes.Dispose();
			}
		}

		/// <summary>What a body or collider stands for, the same across stacked copies.</summary>
		private struct Identity
		{
			public BodyKind Kind;
			public Vector3 Terrain;
			public UnityEngine.Collider Collider;

			public bool Same(Identity other) =>
				Kind == other.Kind && (Kind == BodyKind.Prop || (Kind == BodyKind.Terrain ? Terrain == other.Terrain : ReferenceEquals(Collider, other.Collider)));

			public override string ToString() =>
				Kind == BodyKind.Terrain ? $"terrain at {Terrain}" : Kind == BodyKind.Prop ? "a prop" : Collider != null ? $"'{Collider.name}'" : "null";
		}

		private static Identity OfPhysX(UnityEngine.Collider collider)
		{
			if (collider is UnityEngine.TerrainCollider)
			{
				return new Identity { Kind = BodyKind.Terrain, Terrain = collider.transform.position };
			}
			if (collider != null && collider.gameObject.name == PropColliderStreamer.ColliderName)
			{
				return new Identity { Kind = BodyKind.Prop };
			}
			return new Identity { Kind = BodyKind.Collider, Collider = collider };
		}

		private static Identity OfBody(Group group, int world, int body)
		{
			if (world > 0)
			{
				return new Identity { Kind = BodyKind.Collider, Collider = (world == 1 ? group.Copy.SettledColliders : group.Copy.MovingColliders)[body] };
			}
			BodySource source = group.Asset.Sources[body];
			if (source.Kind == BodyKind.Prop)
			{
				return new Identity { Kind = BodyKind.Prop };
			}
			return new Identity { Kind = BodyKind.Terrain, Terrain = group.Asset.TerrainPositions[source.Index] };
		}

		private static void CompareHit(MotorQueryShadow.Query q, Group group, QueryOut result)
		{
			int kind = q.Kind == MotorQueryShadow.Kind.Raycast ? 1 : 0;
			IReadOnlyList<RaycastHit> hits = MotorQueryShadow.Hits;
			int nearest = -1;
			for (int i = 0; i < q.HitCount; ++i)
			{
				RaycastHit hit = hits[q.HitStart + i];
				if (hit.distance > 0f && (nearest < 0 || hit.distance < hits[q.HitStart + nearest].distance))
				{
					nearest = i;
				}
			}
			Verdict verdict;
			string detail = null;
			if (result.Overflow)
			{
				verdict = Verdict.Overflow;
			}
			else if (nearest < 0 && result.Body < 0)
			{
				verdict = Verdict.BothMiss;
			}
			else if (nearest < 0)
			{
				verdict = Verdict.UnityOnly;
				detail = $"Unity Physics hit {OfBody(group, result.World, result.Body)} at {result.Distance:R} {result.Point} n {result.Normal}";
			}
			else if (result.Body < 0)
			{
				RaycastHit hit = hits[q.HitStart + nearest];
				verdict = Verdict.PhysXOnly;
				detail = $"PhysX hit {OfPhysX(hit.collider)} at {hit.distance:R} {hit.point} n {hit.normal}";
			}
			else
			{
				RaycastHit hit = hits[q.HitStart + nearest];
				Identity physx = OfPhysX(hit.collider);
				Identity unity = OfBody(group, result.World, result.Body);
				double error = math.abs(hit.distance - result.Distance);
				detail = $"PhysX {physx} at {hit.distance:R} n {hit.normal}, Unity Physics {unity} at {result.Distance:R} n {result.Normal}";
				if (!physx.Same(unity))
				{
					verdict = Verdict.OtherBody;
				}
				else
				{
					verdict = error <= 0.001 ? Verdict.Match : error <= 0.01 ? Verdict.Near : Verdict.Off;
					if (verdict == Verdict.Match)
					{
						maxMatchedError = math.max(maxMatchedError, error);
						if (error <= 0.0001)
						{
							matchedWithin01mm++;
						}
						if (math.dot(math.normalizesafe((float3)hit.normal), math.normalizesafe(result.Normal)) < 0.9998f)
						{
							matchedNormalsOff++;
						}
					}
				}
			}
			castVerdicts[kind, (int)verdict]++;
			if (verdict == Verdict.PhysXOnly || verdict == Verdict.Off || verdict == Verdict.OtherBody)
			{
				RaycastHit physxHit = hits[q.HitStart + nearest];
				if (OfPhysX(physxHit.collider).Kind == BodyKind.Prop)
				{
					string around = PropsAround(group, physxHit.point, out bool any, out bool mirrored);
					propMisses[kind, any ? (mirrored ? 2 : 1) : 0]++;
					propMissSurface[kind, SurfaceBucket(group, physxHit.point)]++;
					if (detail != null && castExamples[kind, (int)verdict] == null)
					{
						detail += $"; props there: {around}";
					}
				}
			}
			if (detail != null && castExamples[kind, (int)verdict] == null && verdict != Verdict.Match)
			{
				castExamples[kind, (int)verdict] = $"{q.Kind} from {q.A} dir {q.Direction} dist {q.Distance} r {q.Radius} mask {q.Mask}: {detail}";
			}
		}

		/// <summary>PhysX prop hits Unity Physics did not match, by kind: no mirrored prop there, one there, a mirrored one there.</summary>
		private static readonly long[,] propMisses = new long[2, 3];

		/// <summary>
		/// Unmatched PhysX prop hits by how far the PhysX contact point lies from the nearest mirrored prop surface:
		/// 0.1 mm, 1 mm, 5 mm, 5 cm, further. On the surface means the same geometry, missed only at an edge
		/// (PhysX widens mesh triangles for rays and sweeps by a tolerance that grows with the triangle).
		/// </summary>
		private static readonly long[,] propMissSurface = new long[2, 5];
		private static readonly float[] surfaceBounds = { 0.0001f, 0.001f, 0.005f, 0.05f };

		private static int SurfaceBucket(Group group, Vector3 point)
		{
			var found = new NativeList<DistanceHit>(8, Allocator.Temp);
			group.Asset.World.CollisionWorld.CalculateDistance(new PointDistanceInput
			{
				Position = point,
				MaxDistance = surfaceBounds[surfaceBounds.Length - 1],
				Filter = CollisionFilter.Default,
			}, ref found);
			float nearest = float.MaxValue;
			foreach (DistanceHit hit in found)
			{
				if (group.Asset.Sources[hit.RigidBodyIndex].Kind == BodyKind.Prop)
				{
					nearest = math.min(nearest, math.abs(hit.Distance));
				}
			}
			found.Dispose();
			int bucket = 0;
			while (bucket < surfaceBounds.Length && nearest > surfaceBounds[bucket])
			{
				bucket++;
			}
			return bucket;
		}

		/// <summary>The mirrored props whose bounds hold <paramref name="point"/>, described.</summary>
		private static string PropsAround(Group group, Vector3 point, out bool any, out bool mirrored)
		{
			any = mirrored = false;
			var found = new NativeList<int>(8, Allocator.Temp);
			var input = new OverlapAabbInput
			{
				Aabb = new Aabb { Min = (float3)point - 0.02f, Max = (float3)point + 0.02f },
				Filter = CollisionFilter.Default,
			};
			group.Asset.World.CollisionWorld.OverlapAabb(input, ref found);
			var text = new StringBuilder();
			foreach (int body in found)
			{
				BodySource source = group.Asset.Sources[body];
				if (source.Kind != BodyKind.Prop)
				{
					continue;
				}
				any = true;
				(ScenePropCollisionSet set, int index) = group.Asset.PropOf[source.Index];
				ScenePropCollisionSet.Instance instance = set.Instances[index];
				Vector3 scale = instance.Scale;
				if (scale.x * scale.y * scale.z < 0f || scale.x < 0f || scale.y < 0f || scale.z < 0f)
				{
					mirrored = true;
				}
				Mesh mesh = set.Prototypes[instance.Prototype].Mesh;
				text.Append(text.Length > 0 ? "; " : "").Append($"{set.Source}#{index} '{(mesh != null ? mesh.name : "null")}' at {instance.Position} ")
					.Append($"rot {instance.Rotation.eulerAngles} (|q| {Mathf.Sqrt(Quaternion.Dot(instance.Rotation, instance.Rotation)):0.0000}) scale {instance.Scale}");
			}
			found.Dispose();
			return any ? text.ToString() : "none";
		}

		private static readonly List<Identity> physxSet = new List<Identity>();
		private static readonly List<Identity> unitySet = new List<Identity>();

		private static void CompareOverlap(MotorQueryShadow.Query q, Group group, QueryOut result, NativeArray<int2> overlaps, int start)
		{
			if (result.Overflow)
			{
				overlapVerdicts[(int)OverlapVerdict.Overflow]++;
				return;
			}
			physxSet.Clear();
			unitySet.Clear();
			bool physxProps = false, unityProps = false;
			IReadOnlyList<UnityEngine.Collider> colliders = MotorQueryShadow.Colliders;
			for (int i = 0; i < q.HitCount; ++i)
			{
				Identity identity = OfPhysX(colliders[q.HitStart + i]);
				if (identity.Kind == BodyKind.Prop) physxProps = true; else physxSet.Add(identity);
			}
			for (int i = 0; i < result.OverlapCount; ++i)
			{
				int2 body = overlaps[start + i];
				Identity identity = OfBody(group, body.x, body.y);
				if (identity.Kind == BodyKind.Prop) unityProps = true; else if (!Contains(unitySet, identity)) unitySet.Add(identity);
			}
			bool sameOthers = physxSet.Count == unitySet.Count;
			for (int i = 0; sameOthers && i < physxSet.Count; ++i)
			{
				sameOthers = Contains(unitySet, physxSet[i]);
			}
			OverlapVerdict verdict = sameOthers ? (physxProps == unityProps ? OverlapVerdict.Same : OverlapVerdict.PropsOnly) : OverlapVerdict.Differ;
			overlapVerdicts[(int)verdict]++;
			if (verdict != OverlapVerdict.Same && overlapExamples[(int)verdict] == null)
			{
				overlapExamples[(int)verdict] = $"Overlap at {q.A}-{q.B} r {q.Radius} mask {q.Mask}: PhysX [{string.Join(", ", physxSet)}{(physxProps ? ", props" : "")}], " +
					$"Unity Physics [{string.Join(", ", unitySet)}{(unityProps ? ", props" : "")}]";
			}
		}

		private static bool Contains(List<Identity> set, Identity identity)
		{
			foreach (Identity other in set)
			{
				if (other.Same(identity))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>One report line; null before the first checked tick.</summary>
		public static string Describe()
		{
			if (ticks == 0)
			{
				return null;
			}
			var text = new StringBuilder();
			text.Append($"Unity Physics shadow: {compared} motor queries over {ticks} ticks ({skipped} skipped: triggers or no scene); {worldsDescription}. ");
			for (int kind = 0; kind < 2; ++kind)
			{
				text.Append(kind == 0 ? "Sweeps" : "Raycasts").Append(" (nearest hit past 0): ")
					.Append($"{castVerdicts[kind, (int)Verdict.Match]} match within 1 mm, {castVerdicts[kind, (int)Verdict.Near]} within 1 cm, ")
					.Append($"{castVerdicts[kind, (int)Verdict.Off]} further off, {castVerdicts[kind, (int)Verdict.OtherBody]} another body, ")
					.Append($"{castVerdicts[kind, (int)Verdict.PhysXOnly]} only PhysX hit, {castVerdicts[kind, (int)Verdict.UnityOnly]} only Unity Physics hit, ")
					.Append($"{castVerdicts[kind, (int)Verdict.BothMiss]} both missed, {castVerdicts[kind, (int)Verdict.Overflow]} overflowed. ");
			}
			text.Append($"Overlaps: {overlapVerdicts[(int)OverlapVerdict.Same]} same, {overlapVerdicts[(int)OverlapVerdict.PropsOnly]} differ in props only, ")
				.Append($"{overlapVerdicts[(int)OverlapVerdict.Differ]} differ, {overlapVerdicts[(int)OverlapVerdict.Overflow]} overflowed. ")
				.Append($"PhysX prop hits not matched (sweeps/raycasts): no mirrored prop there {propMisses[0, 0]}/{propMisses[1, 0]}, ")
				.Append($"a prop there {propMisses[0, 1]}/{propMisses[1, 1]}, a mirrored-scale prop there {propMisses[0, 2]}/{propMisses[1, 2]}; ")
				.Append($"PhysX contact from the mirrored surface (sweeps/raycasts): <=0.1 mm {propMissSurface[0, 0]}/{propMissSurface[1, 0]}, ")
				.Append($"<=1 mm {propMissSurface[0, 1]}/{propMissSurface[1, 1]}, <=5 mm {propMissSurface[0, 2]}/{propMissSurface[1, 2]}, ")
				.Append($"<=5 cm {propMissSurface[0, 3]}/{propMissSurface[1, 3]}, further {propMissSurface[0, 4]}/{propMissSurface[1, 4]}. ")
				.Append($"Matches: {matchedWithin01mm} within 0.1 mm, worst {maxMatchedError * 1000.0:0.000} mm, {matchedNormalsOff} with normals over 1 degree apart. ")
				.Append($"Jobs took {jobMilliseconds / ticks:0.00} ms a tick for {(double)compared / ticks:0} queries ")
				.Append($"({Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount} workers); rebuilding the copies' worlds and the inputs took {prepareMilliseconds / ticks:0.00} ms.");
			foreach (KeyValuePair<Scene, SceneCopyCollisionWorld> copy in copyWorlds)
			{
				text.Append($" Copy '{copy.Key.name}' ({copy.Key.handle}): {copy.Value.Describe()}.");
			}
			for (int kind = 0; kind < 2; ++kind)
			{
				for (int v = 0; v < (int)Verdict.Count; ++v)
				{
					if (castExamples[kind, v] != null)
					{
						text.Append($" First {(Verdict)v}: {castExamples[kind, v]}.");
					}
				}
			}
			for (int v = 0; v < (int)OverlapVerdict.Count; ++v)
			{
				if (overlapExamples[v] != null)
				{
					text.Append($" First overlap {(OverlapVerdict)v}: {overlapExamples[v]}.");
				}
			}
			return text.ToString();
		}
	}

	/// <summary>A motor query for the job.</summary>
	internal struct QueryIn
	{
		public byte Kind;
		public float3 A;
		public float3 B;
		public float3 Direction;
		public float Distance;
		public uint Mask;
		public int Shape;
	}

	/// <summary>A query's answer: the nearest body hit past distance 0 (sweeps, raycasts), or how many bodies overlap.</summary>
	internal struct QueryOut
	{
		public int World;
		public int Body;
		public float Distance;
		public float3 Point;
		public float3 Normal;
		public int OverlapCount;
		public bool Overflow;
	}

	/// <summary>A body's earliest hit within one query.</summary>
	internal struct BodyHit
	{
		public int Body;
		public float Fraction;
		public float3 Position;
		public float3 Normal;
	}

	/// <summary>Keeps each body's earliest hit, and leaves out hits inside terrain holes.</summary>
	internal struct BodyHits
	{
		public FixedList4096Bytes<BodyHit> Bodies;
		public bool Overflow;
		[ReadOnly] public NativeArray<TerrainHoles> Holes;
		[ReadOnly] public NativeArray<byte> HoleCells;
		public bool CheckHoles;

		public bool Add(int body, float fraction, float3 position, float3 normal)
		{
			if (CheckHoles && InHole(body, position))
			{
				return false;
			}
			for (int i = 0; i < Bodies.Length; ++i)
			{
				if (Bodies[i].Body == body)
				{
					if (fraction < Bodies[i].Fraction)
					{
						Bodies[i] = new BodyHit { Body = body, Fraction = fraction, Position = position, Normal = normal };
					}
					return true;
				}
			}
			if (Bodies.Length == Bodies.Capacity)
			{
				Overflow = true;
				return true;
			}
			Bodies.Add(new BodyHit { Body = body, Fraction = fraction, Position = position, Normal = normal });
			return true;
		}

		private bool InHole(int body, float3 position) => HoleAt(Holes, HoleCells, body, position);

		/// <summary>Whether <paramref name="position"/> lies in a hole of the terrain tile that is body <paramref name="body"/>.</summary>
		public static bool HoleAt(in NativeArray<TerrainHoles> Holes, in NativeArray<byte> HoleCells, int body, float3 position)
		{
			if (body < 0 || body >= Holes.Length)
			{
				return false;
			}
			TerrainHoles holes = Holes[body];
			if (holes.Offset < 0)
			{
				return false;
			}
			int x = (int)math.floor((position.x - holes.Origin.x) / holes.CellSize.x);
			int z = (int)math.floor((position.z - holes.Origin.z) / holes.CellSize.y);
			if (x < 0 || z < 0 || x >= holes.Resolution || z >= holes.Resolution)
			{
				return false;
			}
			return HoleCells[holes.Offset + z * holes.Resolution + x] != 0;
		}

		/// <summary>The body with the earliest hit past fraction 0, as the motor keeps them (a body touching at the start has none).</summary>
		public int Nearest(out BodyHit nearest)
		{
			nearest = default;
			int found = -1;
			for (int i = 0; i < Bodies.Length; ++i)
			{
				if (Bodies[i].Fraction > 0f && (found < 0 || Bodies[i].Fraction < nearest.Fraction))
				{
					nearest = Bodies[i];
					found = i;
				}
			}
			return found;
		}
	}

	/// <summary>
	/// Raycast hits, one-sided on meshes as PhysX's are here (Physics.queriesHitBackfaces is off): Unity Physics rays hit
	/// both sides of a triangle and turn the normal toward the ray, so the triangle's own winding decides.
	/// </summary>
	internal struct RayCollector : ICollector<Unity.Physics.RaycastHit>
	{
		public BodyHits Hits;
		public CollisionWorld World;
		public float3 Direction;
		public bool EarlyOutOnFirstHit => false;
		public float MaxFraction => 1f;
		public int NumHits => Hits.Bodies.Length;

		public bool AddHit(Unity.Physics.RaycastHit hit) =>
			!Faces.Back(World, hit.RigidBodyIndex, hit.ColliderKey, Direction) && Hits.Add(hit.RigidBodyIndex, hit.Fraction, hit.Position, hit.SurfaceNormal);
	}

	/// <summary>Mesh triangle facing, for one-sided queries.</summary>
	internal static class Faces
	{
		/// <summary>
		/// Whether the ray met a mesh triangle from behind. Unity's front face winds clockwise, so its outward normal is
		/// cross(b - a, c - a) (left-handed); the ray hits the front when it runs against that normal.
		/// </summary>
		public static unsafe bool Back(in CollisionWorld world, int bodyIndex, ColliderKey key, float3 direction)
		{
			RigidBody body = world.Bodies[bodyIndex];
			if (!body.Collider.IsCreated || body.Collider.Value.Type != ColliderType.Mesh || !body.Collider.Value.GetLeaf(key, out ChildCollider leaf))
			{
				return false;
			}
			if (leaf.Collider->Type != ColliderType.Triangle && leaf.Collider->Type != ColliderType.Quad)
			{
				return false;
			}
			BlobArray.Accessor<float3> vertices = ((PolygonCollider*)leaf.Collider)->Vertices;
			float3 normal = math.cross(vertices[1] - vertices[0], vertices[2] - vertices[0]);
			normal = math.rotate(math.mul(body.WorldFromBody.rot, leaf.TransformFromChild.rot), normal);
			return math.dot(normal, direction) >= 0f;
		}
	}

	/// <summary>Sweep hits, one-sided on meshes like the raycasts (PhysX's back-face setting covers every query).</summary>
	internal struct CastCollector : ICollector<ColliderCastHit>
	{
		public BodyHits Hits;
		public CollisionWorld World;
		public float3 Direction;
		public bool EarlyOutOnFirstHit => false;
		public float MaxFraction => 1f;
		public int NumHits => Hits.Bodies.Length;
		// A shape already touching at the start (fraction 0) counts whichever side it touches: it rules the body out.
		public bool AddHit(ColliderCastHit hit) =>
			(hit.Fraction <= 0f || !Faces.Back(World, hit.RigidBodyIndex, hit.ColliderKey, Direction)) &&
			Hits.Add(hit.RigidBodyIndex, hit.Fraction, hit.Position, hit.SurfaceNormal);
	}

	internal struct DistanceCollector : ICollector<DistanceHit>
	{
		public BodyHits Hits;
		public bool EarlyOutOnFirstHit => false;
		public float MaxFraction => 0f;
		public int NumHits => Hits.Bodies.Length;
		public bool AddHit(DistanceHit hit) => Hits.Add(hit.RigidBodyIndex, hit.Fraction, hit.Position, hit.SurfaceNormal);
	}

	[BurstCompile]
	internal struct QueryJob : IJobParallelFor
	{
		public const int MaxOverlaps = 32;

		[ReadOnly] public CollisionWorld Static;
		[ReadOnly] public NativeArray<TerrainHoles> Holes;
		[ReadOnly] public NativeArray<byte> HoleCells;
		[ReadOnly] public CollisionWorld Settled;
		[ReadOnly] public CollisionWorld Moving;
		[ReadOnly] public NativeArray<QueryIn> Queries;
		[ReadOnly] public NativeArray<BlobAssetReference<PhysicsCollider>> Shapes;
		public NativeArray<QueryOut> Results;
		[NativeDisableParallelForRestriction] public NativeArray<int2> Overlaps;

		private BodyHits NewHits(bool holes) => new BodyHits { Holes = Holes, HoleCells = HoleCells, CheckHoles = holes };

		/// <summary>World 0 = the scene asset's (terrain, props, with holes), 1 = the copy's settled, 2 = the copy's moving.</summary>
		private CollisionWorld WorldAt(int world) => world == 0 ? Static : world == 1 ? Settled : Moving;

		public void Execute(int index)
		{
			QueryIn q = Queries[index];
			var result = new QueryOut { World = -1, Body = -1 };
			float3 middle = (q.A + q.B) * 0.5f;
			int count = 0;
			float bestFraction = float.MaxValue;
			for (int world = 0; world < 3; ++world)
			{
				CollisionWorld collisionWorld = WorldAt(world);
				BodyHits hits;
				switch (q.Kind)
				{
					case 0: // overlap
					{
						var input = new ColliderDistanceInput(Shapes[q.Shape], 0f, new RigidTransform(quaternion.identity, middle));
						var collector = new DistanceCollector { Hits = NewHits(world == 0) };
						collisionWorld.CalculateDistance(input, ref collector);
						hits = collector.Hits;
						for (int i = 0; i < hits.Bodies.Length; ++i)
						{
							if (count < MaxOverlaps)
							{
								Overlaps[index * MaxOverlaps + count] = new int2(world, hits.Bodies[i].Body);
							}
							count++;
						}
						break;
					}
					case 1: // capsule cast
					{
						var input = new ColliderCastInput(Shapes[q.Shape], middle, middle + q.Direction * q.Distance, quaternion.identity);
						var collector = new CastCollector { Hits = NewHits(world == 0), World = collisionWorld, Direction = q.Direction };
						collisionWorld.CastCollider(input, ref collector);
						hits = collector.Hits;
						break;
					}
					default: // raycast
					{
						var input = new RaycastInput
						{
							Start = q.A,
							End = q.A + q.Direction * q.Distance,
							Filter = new CollisionFilter { BelongsTo = ~0u, CollidesWith = q.Mask, GroupIndex = 0 },
						};
						var collector = new RayCollector { Hits = NewHits(world == 0), World = collisionWorld, Direction = q.Direction };
						collisionWorld.CastRay(input, ref collector);
						hits = collector.Hits;
						break;
					}
				}
				result.Overflow |= hits.Overflow;
				if (q.Kind != 0 && hits.Nearest(out BodyHit near) >= 0 && near.Fraction < bestFraction)
				{
					bestFraction = near.Fraction;
					result.World = world;
					result.Body = near.Body;
					result.Distance = near.Fraction * q.Distance;
					result.Point = near.Position;
					result.Normal = near.Normal;
				}
			}
			if (q.Kind == 0)
			{
				result.Overflow |= count > MaxOverlaps;
				result.OverlapCount = math.min(count, MaxOverlaps);
			}
			Results[index] = result;
		}
	}
}
