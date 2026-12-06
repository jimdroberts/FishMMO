using System.Collections.Generic;
using FishMMO.Collision;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The motor's Unity Physics collision backend against PhysX on the same colliders: seeded raycasts, capsule sweeps,
	/// overlaps and penetrations must find the same collider at the same distance. Mesh edges are the one known difference
	/// (PhysX widens mesh triangles a little for sweeps and rays), so a small share of mismatches is allowed there only.
	/// </summary>
	[TestFixture]
	public class UnityPhysicsMotorCollisionTests
	{
		private const int Mask = 1;
		private GameObject root;
		private GameObject probe;
		private CapsuleCollider probeCapsule;
		private MeshCollider ramp;
		private PhysXMotorCollision physx;
		private UnityPhysicsMotorCollision unity;
		private readonly MotorHit[] hitsA = new MotorHit[KinematicCharacterMotor.MaxHitsBudget];
		private readonly MotorHit[] hitsB = new MotorHit[KinematicCharacterMotor.MaxHitsBudget];
		private readonly MotorOverlap[] overlapsA = new MotorOverlap[KinematicCharacterMotor.MaxCollisionBudget];
		private readonly MotorOverlap[] overlapsB = new MotorOverlap[KinematicCharacterMotor.MaxCollisionBudget];

		[SetUp]
		public void SetUp()
		{
			MotorCollisionWorlds.DisposeAll();
			root = new GameObject("UnityPhysicsMotorCollisionTests");
			Box("Ground", new Vector3(0f, -0.5f, 0f), Quaternion.identity, Vector3.one, new Vector3(40f, 1f, 40f));
			Box("Wall", new Vector3(3f, 1.5f, 0f), Quaternion.Euler(0f, 20f, 0f), Vector3.one, new Vector3(1f, 3f, 10f));
			Box("Crate", new Vector3(0f, 0.3f, 4f), Quaternion.Euler(0f, 35f, 0f), new Vector3(2f, 0.6f, 1.3f), Vector3.one);
			GameObject ball = Child("Ball", new Vector3(-3f, 0.5f, 2f), Quaternion.identity, Vector3.one);
			ball.AddComponent<SphereCollider>().radius = 0.8f;
			GameObject post = Child("Post", new Vector3(-2f, 1.5f, -3f), Quaternion.identity, Vector3.one);
			CapsuleCollider postCapsule = post.AddComponent<CapsuleCollider>();
			postCapsule.radius = 0.4f;
			postCapsule.height = 3f;
			GameObject rampObject = Child("Ramp", new Vector3(5f, 0.2f, -6f), Quaternion.Euler(0f, 10f, 15f), Vector3.one);
			ramp = rampObject.AddComponent<MeshCollider>();
			ramp.sharedMesh = RampMesh();

			// The query capsule for penetrations: on the character layer, which neither backend's queries see.
			probe = new GameObject("UnityPhysicsMotorCollisionTests Probe") { layer = 6 };
			probeCapsule = probe.AddComponent<CapsuleCollider>();
			probeCapsule.radius = 0.3f;
			probeCapsule.height = 1.8f;
			probeCapsule.center = new Vector3(0f, 0.9f, 0f);

			Physics.SyncTransforms();
			physx = new PhysXMotorCollision(SceneManager.GetActiveScene().GetPhysicsScene());
			unity = new UnityPhysicsMotorCollision(MotorCollisionWorlds.ForScene(SceneManager.GetActiveScene()));
		}

		[TearDown]
		public void TearDown()
		{
			MotorCollisionWorlds.DisposeAll();
			Object.DestroyImmediate(root);
			Object.DestroyImmediate(probe);
		}

		private GameObject Child(string name, Vector3 position, Quaternion rotation, Vector3 scale)
		{
			var child = new GameObject(name);
			child.transform.SetParent(root.transform, false);
			child.transform.SetPositionAndRotation(position, rotation);
			child.transform.localScale = scale;
			return child;
		}

		private void Box(string name, Vector3 position, Quaternion rotation, Vector3 scale, Vector3 size)
		{
			Child(name, position, rotation, scale).AddComponent<BoxCollider>().size = size;
		}

		/// <summary>A 4 x 4 m grid of upward-facing triangles with a bump, as a readable mesh.</summary>
		private static Mesh RampMesh()
		{
			const int cells = 4;
			var vertices = new List<Vector3>();
			for (int z = 0; z <= cells; ++z)
			{
				for (int x = 0; x <= cells; ++x)
				{
					vertices.Add(new Vector3(x, (x == 2 && z == 2) ? 0.4f : 0f, z));
				}
			}
			var triangles = new List<int>();
			for (int z = 0; z < cells; ++z)
			{
				for (int x = 0; x < cells; ++x)
				{
					int a = z * (cells + 1) + x;
					int b = a + 1;
					int c = a + cells + 1;
					int d = c + 1;
					// Unity's front face winds clockwise seen from the front: (a, c, b) faces up.
					triangles.AddRange(new[] { a, c, b, b, c, d });
				}
			}
			var mesh = new Mesh { name = "UnityPhysicsMotorCollisionTests Ramp" };
			mesh.SetVertices(vertices);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Vector3 RandomPoint(System.Random random) =>
			new Vector3((float)(random.NextDouble() * 16.0 - 8.0), (float)(random.NextDouble() * 3.5 + 0.05), (float)(random.NextDouble() * 16.0 - 8.0));

		private static Vector3 RandomDirection(System.Random random)
		{
			Vector3 direction;
			do
			{
				direction = new Vector3((float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0));
			}
			while (direction.sqrMagnitude < 0.01f || direction.sqrMagnitude > 1f);
			return direction.normalized;
		}

		/// <summary>The hit with the smallest distance past 0 (as the motor keeps them), or -1.</summary>
		private static int Nearest(MotorHit[] hits, int count)
		{
			int found = -1;
			for (int i = 0; i < count; ++i)
			{
				if (hits[i].Distance > 0f && (found < 0 || hits[i].Distance < hits[found].Distance))
				{
					found = i;
				}
			}
			return found;
		}

		private sealed class Tally
		{
			public int Compared, Mismatched, MeshMismatched;
			public string FirstMismatch;

			public void Mismatch(bool mesh, string detail)
			{
				if (mesh)
				{
					MeshMismatched++;
				}
				else
				{
					Mismatched++;
				}
				FirstMismatch ??= detail;
			}

			public override string ToString() => $"{Compared} compared, {Mismatched} mismatched off mesh edges, {MeshMismatched} on the mesh; first: {FirstMismatch}";
		}

		private void CompareHits(Tally tally, int countA, int countB, Vector3 direction, string what)
		{
			tally.Compared++;
			int a = Nearest(hitsA, countA);
			int b = Nearest(hitsB, countB);
			if (a < 0 && b < 0)
			{
				return;
			}
			Collider colliderA = a >= 0 ? physx.ColliderOf(hitsA[a].Body) : null;
			Collider colliderB = b >= 0 ? unity.ColliderOf(hitsB[b].Body) : null;
			bool mesh = colliderA == ramp || colliderB == ramp;
			if (a < 0 || b < 0)
			{
				tally.Mismatch(mesh, $"{what}: PhysX {(a >= 0 ? $"{colliderA?.name} at {hitsA[a].Distance:R}" : "nothing")}, Unity Physics {(b >= 0 ? $"{colliderB?.name} at {hitsB[b].Distance:R}" : "nothing")}");
				return;
			}
			// Unity Physics ends a cast once it is within 1 mm of the surface, so compare the gap across the surface:
			// a glancing sweep turns that 1 mm into centimetres along the sweep.
			float gap = Mathf.Abs(hitsA[a].Distance - hitsB[b].Distance) * Mathf.Abs(Vector3.Dot(direction, hitsA[a].Normal));
			if (colliderA != colliderB || gap > 0.0015f)
			{
				tally.Mismatch(mesh, $"{what}: PhysX {colliderA?.name} at {hitsA[a].Distance:R} n {hitsA[a].Normal}, Unity Physics {colliderB?.name} at {hitsB[b].Distance:R} n {hitsB[b].Normal}");
			}
		}

		private static void AssertTally(Tally tally, string kind)
		{
			TestContext.WriteLine($"{kind}: {tally}");
			Assert.That(tally.Mismatched, Is.EqualTo(0), $"{kind}: {tally}");
			Assert.That(tally.MeshMismatched, Is.LessThanOrEqualTo(tally.Compared / 50), $"{kind}: {tally}");
		}

		[Test]
		public void Raycasts_FindTheSameNearestCollider()
		{
			var random = new System.Random(1234);
			var tally = new Tally();
			for (int i = 0; i < 600; ++i)
			{
				Vector3 origin = RandomPoint(random);
				if (Physics.CheckSphere(origin, 0.01f, Mask, QueryTriggerInteraction.Ignore))
				{
					continue; // from inside a collider: neither engine reports the shape it starts in alike
				}
				Vector3 direction = i % 3 == 0 ? Vector3.down : RandomDirection(random);
				int countA = physx.Raycast(origin, direction, 10f, Mask, QueryTriggerInteraction.Ignore, hitsA);
				int countB = unity.Raycast(origin, direction, 10f, Mask, QueryTriggerInteraction.Ignore, hitsB);
				CompareHits(tally, countA, countB, direction, $"ray from {origin} dir {direction}");
			}
			AssertTally(tally, "Raycasts");
			Assert.That(tally.Compared, Is.GreaterThan(300));
		}

		[Test]
		public void CapsuleCasts_FindTheSameNearestCollider()
		{
			var random = new System.Random(4321);
			var tally = new Tally();
			for (int i = 0; i < 600; ++i)
			{
				Vector3 feet = RandomPoint(random);
				Vector3 bottom = feet + Vector3.up * 0.3f;
				Vector3 top = feet + Vector3.up * 1.5f;
				if (Physics.CheckCapsule(bottom, top, 0.3f, Mask, QueryTriggerInteraction.Ignore))
				{
					continue; // touching at the start: the motor drops those hits (distance 0) anyway
				}
				Vector3 direction = i % 3 == 0 ? Vector3.down : RandomDirection(random);
				int countA = physx.CapsuleCast(bottom, top, 0.3f, direction, 3f, Mask, QueryTriggerInteraction.Ignore, hitsA);
				int countB = unity.CapsuleCast(bottom, top, 0.3f, direction, 3f, Mask, QueryTriggerInteraction.Ignore, hitsB);
				CompareHits(tally, countA, countB, direction, $"sweep from {feet} dir {direction}");
			}
			AssertTally(tally, "Capsule casts");
			Assert.That(tally.Compared, Is.GreaterThan(300));
		}

		[Test]
		public void Overlaps_FindTheSameColliders()
		{
			var random = new System.Random(99);
			var tally = new Tally();
			var setA = new HashSet<Collider>();
			var setB = new HashSet<Collider>();
			int touching = 0;
			for (int i = 0; i < 800; ++i)
			{
				Vector3 feet = RandomPoint(random) - Vector3.up * 0.4f;
				Vector3 bottom = feet + Vector3.up * 0.3f;
				Vector3 top = feet + Vector3.up * 1.5f;
				int countA = physx.OverlapCapsule(bottom, top, 0.3f, Mask, QueryTriggerInteraction.Ignore, overlapsA);
				int countB = unity.OverlapCapsule(bottom, top, 0.3f, Mask, QueryTriggerInteraction.Ignore, overlapsB);
				setA.Clear();
				setB.Clear();
				for (int j = 0; j < countA; ++j) setA.Add(physx.ColliderOf(overlapsA[j].Body));
				for (int j = 0; j < countB; ++j) setB.Add(unity.ColliderOf(overlapsB[j].Body));
				tally.Compared++;
				touching += setA.Count > 0 ? 1 : 0;
				if (!setA.SetEquals(setB))
				{
					tally.Mismatch(setA.Contains(ramp) || setB.Contains(ramp),
						$"overlap at {feet}: PhysX [{string.Join(", ", Names(setA))}], Unity Physics [{string.Join(", ", Names(setB))}]");
				}
			}
			AssertTally(tally, "Overlaps");
			Assert.That(touching, Is.GreaterThan(100), "too few overlaps found anything to compare");
		}

		private static IEnumerable<string> Names(HashSet<Collider> set)
		{
			foreach (Collider collider in set)
			{
				yield return collider != null ? collider.name : "null";
			}
		}

		[Test]
		public void Penetrations_PushOutTheSameWay()
		{
			var random = new System.Random(7);
			var capsule = new MotorCapsule { Collider = probeCapsule, Radius = probeCapsule.radius, Height = probeCapsule.height, Center = probeCapsule.center };
			int compared = 0, meshCompared = 0, meshMismatched = 0, meshMissed = 0;
			string firstMesh = null;
			for (int i = 0; i < 800; ++i)
			{
				Vector3 position = RandomPoint(random) - Vector3.up * 0.6f;
				Quaternion rotation = Quaternion.Euler(0f, (float)(random.NextDouble() * 360.0), 0f);
				Vector3 centre = position + rotation * capsule.Center;
				Vector3 half = rotation * Vector3.up * (capsule.Height * 0.5f - capsule.Radius);
				int countA = physx.OverlapCapsule(centre - half, centre + half, capsule.Radius, Mask, QueryTriggerInteraction.Ignore, overlapsA);
				int countB = unity.OverlapCapsule(centre - half, centre + half, capsule.Radius, Mask, QueryTriggerInteraction.Ignore, overlapsB);
				for (int j = 0; j < countA; ++j)
				{
					Collider collider = physx.ColliderOf(overlapsA[j].Body);
					MotorBody bodyB = MotorBody.None;
					for (int k = 0; k < countB; ++k)
					{
						if (unity.ColliderOf(overlapsB[k].Body) == collider)
						{
							bodyB = overlapsB[k].Body;
						}
					}
					bool penetratingA = physx.ComputePenetration(capsule, position, rotation, overlapsA[j].Body, out Vector3 directionA, out float distanceA);
					bool penetratingB = false;
					Vector3 directionB = Vector3.zero;
					float distanceB = 0f;
					if (!bodyB.IsNone)
					{
						penetratingB = unity.ComputePenetration(capsule, position, rotation, bodyB, out directionB, out distanceB);
					}
					string detail = $"capsule at {position} in {collider.name}: PhysX {penetratingA} {directionA} {distanceA:R}, Unity Physics {penetratingB} {directionB} {distanceB:R}";
					bool same = penetratingA == penetratingB &&
						(!penetratingA || (Vector3.Angle(directionA, directionB) < 2f && Mathf.Abs(distanceA - distanceB) < 0.001f));
					// Barely touching: one engine may call it penetration and the other not.
					if (!same && Mathf.Max(penetratingA ? distanceA : 0f, penetratingB ? distanceB : 0f) < 0.001f)
					{
						same = true;
					}
					if (collider == ramp)
					{
						// Where triangles meet, the two may push out of different triangles: a different way is counted, not required,
						// but a clear penetration must never come back as none.
						meshCompared++;
						if (penetratingA && distanceA > 0.01f && !penetratingB)
						{
							meshMissed++;
						}
						if (!same)
						{
							meshMismatched++;
							firstMesh ??= detail;
						}
						continue;
					}
					compared++;
					Assert.That(same, Is.True, detail);
				}
			}
			TestContext.WriteLine($"Penetrations: {compared} compared on primitives (all same); mesh {meshMismatched} of {meshCompared} differ, {meshMissed} missed; first: {firstMesh}");
			Assert.That(meshMissed, Is.EqualTo(0), $"mesh penetrations missed; first: {firstMesh}");
			Assert.That(meshCompared, Is.GreaterThan(5));
			Assert.That(compared, Is.GreaterThan(50));
		}

		/// <summary>Every hit of one query, as "collider at distance", sorted: the order bodies are met in is not compared.</summary>
		private static List<string> HitList(UnityPhysicsMotorCollision collision, MotorHit[] hits, int count)
		{
			var list = new List<string>();
			for (int i = 0; i < count; ++i)
			{
				Collider collider = collision.ColliderOf(hits[i].Body);
				list.Add($"{(collider != null ? collider.name : hits[i].Body.Id.ToString())} at {hits[i].Distance:0.00000}");
			}
			list.Sort(System.StringComparer.Ordinal);
			return list;
		}

		private static List<string> OverlapList(UnityPhysicsMotorCollision collision, MotorOverlap[] overlaps, int count)
		{
			var list = new List<string>();
			for (int i = 0; i < count; ++i)
			{
				Collider collider = collision.ColliderOf(overlaps[i].Body);
				list.Add(collider != null ? collider.name : overlaps[i].Body.Id.ToString());
			}
			list.Sort(System.StringComparer.Ordinal);
			return list;
		}

		/// <summary>
		/// Queries answered from the bodies gathered round a motor (near queries) find exactly what walking the worlds finds:
		/// the same bodies at the same distances, and the same penetrations, on primitives and on the mesh. Scattered queries
		/// gather again almost every time; a walk of small steps keeps one gathering for many queries.
		/// </summary>
		[Test]
		public void NearQueries_FindWhatWalkingTheWorldsFinds()
		{
			Assert.That(UnityPhysicsMotorCollision.NearQueriesAvailable, Is.True,
				"Unity Physics' query context (RaycastInput.QueryContext: RigidBodyIndex, IsInitialized, MeshBvhChildIndex) was not found: the package changed");
			var walked = new UnityPhysicsMotorCollision(MotorCollisionWorlds.ForScene(SceneManager.GetActiveScene()));
			var near = new UnityPhysicsMotorCollision(MotorCollisionWorlds.ForScene(SceneManager.GetActiveScene()));
			var capsule = new MotorCapsule { Collider = probeCapsule, Radius = probeCapsule.radius, Height = probeCapsule.height, Center = probeCapsule.center };
			var random = new System.Random(2024);
			bool saved = UnityPhysicsMotorCollision.NearQueries;
			int compared = 0, withHits = 0, penetrations = 0;
			try
			{
				Vector3 walker = new Vector3(4.5f, 0.05f, -5.5f);
				for (int i = 0; i < 2400; ++i)
				{
					// The first half scattered over the whole yard; the second a walk of small steps over the ramp, wall and crate.
					Vector3 feet;
					if (i < 1200)
					{
						feet = RandomPoint(random) - Vector3.up * 0.5f;
					}
					else
					{
						walker += new Vector3((float)(random.NextDouble() - 0.5) * 0.3f, 0f, (float)(random.NextDouble() - 0.4) * 0.2f);
						walker.x = Mathf.Clamp(walker.x, -7f, 7f);
						walker.z = Mathf.Clamp(walker.z, -7f, 7f);
						feet = walker + Vector3.up * (float)(random.NextDouble() * 0.6 - 0.1);
					}
					Vector3 bottom = feet + Vector3.up * 0.3f;
					Vector3 top = feet + Vector3.up * 1.5f;
					Vector3 direction = i % 4 == 0 ? Vector3.down : RandomDirection(random);
					string what = $"query {i} at {feet} dir {direction}";

					UnityPhysicsMotorCollision.NearQueries = false;
					int raysA = walked.Raycast(bottom, direction, 2.5f, Mask, QueryTriggerInteraction.Ignore, hitsA);
					List<string> rayA = HitList(walked, hitsA, raysA);
					int castsA = walked.CapsuleCast(bottom, top, 0.3f, direction, 1.2f, Mask, QueryTriggerInteraction.Ignore, hitsA);
					List<string> castA = HitList(walked, hitsA, castsA);
					int overlapsCountA = walked.OverlapCapsule(bottom, top, 0.3f, Mask, QueryTriggerInteraction.Ignore, overlapsA);
					List<string> overlapA = OverlapList(walked, overlapsA, overlapsCountA);

					UnityPhysicsMotorCollision.NearQueries = true;
					int raysB = near.Raycast(bottom, direction, 2.5f, Mask, QueryTriggerInteraction.Ignore, hitsB);
					List<string> rayB = HitList(near, hitsB, raysB);
					int castsB = near.CapsuleCast(bottom, top, 0.3f, direction, 1.2f, Mask, QueryTriggerInteraction.Ignore, hitsB);
					List<string> castB = HitList(near, hitsB, castsB);
					int overlapsCountB = near.OverlapCapsule(bottom, top, 0.3f, Mask, QueryTriggerInteraction.Ignore, overlapsB);
					List<string> overlapB = OverlapList(near, overlapsB, overlapsCountB);

					Assert.That(rayB, Is.EqualTo(rayA), $"ray, {what}");
					Assert.That(castB, Is.EqualTo(castA), $"sweep, {what}");
					Assert.That(overlapB, Is.EqualTo(overlapA), $"overlap, {what}");
					compared++;
					withHits += rayA.Count + castA.Count + overlapA.Count > 0 ? 1 : 0;

					// Penetrations against each body the overlap found: the walked worlds and the body asked alone agree.
					Quaternion rotation = Quaternion.Euler(0f, (float)(random.NextDouble() * 360.0), 0f);
					for (int j = 0; j < overlapsCountA; ++j)
					{
						UnityPhysicsMotorCollision.NearQueries = false;
						bool inA = walked.ComputePenetration(capsule, feet, rotation, overlapsA[j].Body, out Vector3 wayA, out float depthA);
						UnityPhysicsMotorCollision.NearQueries = true;
						bool inB = near.ComputePenetration(capsule, feet, rotation, overlapsA[j].Body, out Vector3 wayB, out float depthB);
						string detail = $"penetration into {walked.ColliderOf(overlapsA[j].Body)?.name}, {what}: walked {inA} {wayA} {depthA:R}, near {inB} {wayB} {depthB:R}";
						Assert.That(inB, Is.EqualTo(inA), detail);
						if (inA)
						{
							penetrations++;
							Assert.That(Vector3.Angle(wayA, wayB), Is.LessThan(0.01f), detail);
							Assert.That(Mathf.Abs(depthA - depthB), Is.LessThan(1e-5f), detail);
						}
					}
				}
			}
			finally
			{
				UnityPhysicsMotorCollision.NearQueries = saved;
			}
			TestContext.WriteLine($"Near queries: {compared} compared, {withHits} with hits, {penetrations} penetrations.{MotorCollisionWorlds.DescribeNearQueries()}");
			Assert.That(withHits, Is.GreaterThan(600), "too few queries met anything to compare");
			Assert.That(penetrations, Is.GreaterThan(50), "too few penetrations to compare");
		}

		[Test]
		public void Bodies_KeepTheirIdsAcrossTicks()
		{
			Vector3 origin = new Vector3(3f, 1.5f, -2f);
			int first = unity.Raycast(origin + Vector3.left * 3f, Vector3.right, 6f, Mask, QueryTriggerInteraction.Ignore, hitsB);
			Assert.That(first, Is.GreaterThan(0));
			MotorBody body = hitsB[Nearest(hitsB, first)].Body;
			Assert.That(unity.ColliderOf(body).name, Is.EqualTo("Wall"));

			MotorCollisionTick.Current++;
			int second = unity.Raycast(origin + Vector3.left * 3f, Vector3.right, 6f, Mask, QueryTriggerInteraction.Ignore, hitsB);
			Assert.That(hitsB[Nearest(hitsB, second)].Body, Is.EqualTo(body));
		}
	}
}
