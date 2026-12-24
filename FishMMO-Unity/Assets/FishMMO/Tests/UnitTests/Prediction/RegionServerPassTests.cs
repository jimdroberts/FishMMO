using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The server works out who stands in a region from the places it recorded instead of asking physics
	/// (<see cref="Region"/>'s server pass). Its answer has to be the one the contact sensor's overlap query gives, which is
	/// still what a client enters and leaves regions by.
	/// </summary>
	[TestFixture]
	public class RegionServerPassTests
	{
		private const int Regions = 60;
		private const int BodiesEach = 120;

		private static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

		private static Vector3 Point(System.Random random, float reach) => new Vector3(Next(random, -reach, reach), Next(random, -reach, reach), Next(random, -reach, reach));

		private static int Overlaps(PhysicsScene physics, Collider region, Collider[] hits)
		{
			// The queries PredictedContactSensor makes for each kind of collider.
			Transform at = region.transform;
			Vector3 scale = at.lossyScale;
			switch (region)
			{
				case BoxCollider box:
					return physics.OverlapBox(at.TransformPoint(box.center), Vector3.Scale(box.size, scale) * 0.5f, hits, at.rotation, ~0, QueryTriggerInteraction.Ignore);
				case SphereCollider sphere:
					return physics.OverlapSphere(at.TransformPoint(sphere.center), sphere.radius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z)), hits, ~0, QueryTriggerInteraction.Ignore);
				case CapsuleCollider capsule:
					float radius = capsule.radius * Mathf.Max(scale.x, scale.z);
					Vector3 offset = at.rotation * Vector3.up * Mathf.Max(0f, capsule.height * scale.y * 0.5f - radius);
					Vector3 center = at.TransformPoint(capsule.center);
					return physics.OverlapCapsule(center + offset, center - offset, radius, hits, ~0, QueryTriggerInteraction.Ignore);
				default:
					return 0;
			}
		}

		/// <summary>Turned and scaled boxes, spheres and capsules against upright and leaning bodies: the same answer as physics for every one.</summary>
		[Test]
		public void TheServersAnswer_IsPhysicsAnswer()
		{
			Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
			try
			{
				PhysicsScene physics = scene.GetPhysicsScene();
				var random = new System.Random(3);
				var hits = new Collider[8];
				var body = new GameObject("body");
				SceneManager.MoveGameObjectToScene(body, scene);
				CapsuleCollider capsule = body.AddComponent<CapsuleCollider>();
				capsule.radius = 0.3f;
				capsule.height = 1.8f;
				capsule.center = new Vector3(0f, 0.9f, 0f);

				int inside = 0, outside = 0, edge = 0, sure = 0;
				for (int r = 0; r < Regions; r++)
				{
					var go = new GameObject("region " + r);
					SceneManager.MoveGameObjectToScene(go, scene);
					Collider region;
					if (r % 3 == 0)
					{
						BoxCollider box = go.AddComponent<BoxCollider>();
						box.size = new Vector3(Next(random, 0.5f, 12f), Next(random, 0.5f, 12f), Next(random, 0.5f, 12f));
						box.center = Point(random, 2f);
						region = box;
					}
					else if (r % 3 == 1)
					{
						SphereCollider sphere = go.AddComponent<SphereCollider>();
						sphere.radius = Next(random, 0.5f, 7f);
						sphere.center = Point(random, 2f);
						region = sphere;
					}
					else
					{
						CapsuleCollider tall = go.AddComponent<CapsuleCollider>();
						tall.radius = Next(random, 0.5f, 3f);
						tall.height = Next(random, 1f, 12f);
						region = tall;
					}
					region.isTrigger = true;
					go.transform.SetPositionAndRotation(Point(random, 30f), Quaternion.Euler(Next(random, 0f, 360f), Next(random, 0f, 360f), Next(random, 0f, 360f)));
					go.transform.localScale = new Vector3(Next(random, 0.5f, 2f), Next(random, 0.5f, 2f), Next(random, 0.5f, 2f));

					Assert.IsTrue(RegionGeometry.Volume.TryRead(region, out RegionGeometry.Volume volume));
					for (int b = 0; b < BodiesEach; b++)
					{
						body.transform.SetPositionAndRotation(go.transform.position + Point(random, 11f),
							b % 4 == 0 ? Quaternion.Euler(Next(random, 0f, 360f), Next(random, 0f, 360f), 0f) : Quaternion.Euler(0f, Next(random, 0f, 360f), 0f));
						Physics.SyncTransforms();
						bool asked = Overlaps(physics, region, hits) > 0;
						Vector3 end0 = body.transform.TransformPoint(new Vector3(0f, 0.3f, 0f)), end1 = body.transform.TransformPoint(new Vector3(0f, 1.5f, 0f));
						bool answered = volume.Touches(end0, end1, 0.3f);
						// Within a millimetre of touching, rounding decides either way.
						bool tight = volume.Touches(end0, end1, 0.299f) != volume.Touches(end0, end1, 0.301f);
						if (tight)
						{
							edge++;
							continue;
						}
						Assert.AreEqual(asked, answered, $"{region.GetType().Name} {r}, body {b}");
						if (volume.SurelyHolds(body.transform.position, 4f))
						{
							sure++;
							Assert.IsTrue(asked, "held for sure, and not there");
						}
						if (asked)
						{
							Vector3 at = body.transform.position;
							Assert.IsTrue(at.x >= volume.Min.x - 4f && at.x <= volume.Max.x + 4f && at.y >= volume.Min.y - 4f && at.y <= volume.Max.y + 4f &&
								at.z >= volume.Min.z - 4f && at.z <= volume.Max.z + 4f, "inside, and outside the box players are gathered from");
							inside++;
						}
						else
						{
							outside++;
						}
					}
					Object.DestroyImmediate(go);
				}
				if (inside == 0)
				{
					Assert.Ignore("This editor scene answers no physics queries.");
				}
				Assert.Greater(inside, 300);
				Assert.Greater(outside, 300);
				Assert.Greater(sure, 5, "the short answer is never taken, so it was not checked");
				Assert.Less(edge, 40);
			}
			finally
			{
				UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
			}
		}

		[Test]
		public void AColliderThatIsNoBoxSphereOrCapsule_IsLeftToTheSensor()
		{
			var go = new GameObject("mesh region");
			try
			{
				MeshCollider mesh = go.AddComponent<MeshCollider>();
				Assert.IsFalse(RegionGeometry.Volume.Supports(mesh));
				Assert.IsFalse(RegionGeometry.Volume.TryRead(mesh, out RegionGeometry.Volume volume));
				Assert.IsFalse(volume.Touches(Vector3.zero, Vector3.up, 1f), "a volume never read holds nobody");
				Assert.IsFalse(volume.SurelyHolds(Vector3.zero, 0f));
			}
			finally
			{
				Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void WhoCameAndWhoLeft_EachOnceAndInOrder()
		{
			var scratch = new HashSet<string>();
			var before = new List<string> { "a", "b", "b", "c" };
			var now = new List<string> { "d", "c", "a", "e", "d" };
			var left = new List<string>();
			var entered = new List<string>();
			Region.AddMissing(before, now, scratch, left);
			Region.AddMissing(now, before, scratch, entered);
			CollectionAssert.AreEqual(new[] { "b" }, left);
			CollectionAssert.AreEqual(new[] { "d", "e" }, entered);
			CollectionAssert.IsEmpty(scratch);
		}

		/// <summary>A pass over a crowd asks its grid only for players near the region, in the order they were recorded.</summary>
		[Test]
		public void TheGridHandsOver_OnlyPlayersInTheBox_InOrder()
		{
			var grid = new LagCompensationRegistry.RecordedGrid();
			grid.Add(null, new Vector3(1f, 0f, 1f), true);
			grid.Add(null, new Vector3(2f, 0f, 2f), false);
			grid.Add(null, new Vector3(50f, 0f, 1f), true);
			grid.Add(null, new Vector3(-1f, 1f, 3f), true);
			grid.Add(null, new Vector3(1f, 20f, 1f), true);
			var near = new List<int>();
			grid.CollectPlayers(new Vector3(-5f, -5f, -5f), new Vector3(5f, 5f, 5f), near);
			CollectionAssert.AreEqual(new[] { 0, 3 }, near);
		}
	}
}
