using System.Collections.Generic;
using FishMMO.Collision;
using FishMMO.Shared;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The client's streamed mirror of a scene's static collision against the whole one: walking a focus across a field of
	/// terrain and props, every ray near the focus must meet the same body (by key) at the same distance, bodies keep their
	/// keys across rebuilds, and shapes out of reach are let go.
	/// </summary>
	[TestFixture]
	public class UnityPhysicsStreamedWorldTests
	{
		private const float Field = 640f;
		private const float Spacing = 16f;
		private const float Radius = 96f;

		private GameObject terrainObject;
		private GameObject propsObject;
		private TerrainData terrainData;
		private ScenePropCollisionSet set;
		private Mesh rock;
		private SceneAssetCollisionWorld whole;
		private SceneAssetCollisionWorld streamed;

		[SetUp]
		public void SetUp()
		{
			terrainData = new TerrainData { heightmapResolution = 129 };
			terrainData.size = new Vector3(Field, 20f, Field);
			int resolution = terrainData.heightmapResolution;
			var heights = new float[resolution, resolution];
			for (int z = 0; z < resolution; ++z)
			{
				for (int x = 0; x < resolution; ++x)
				{
					heights[z, x] = 0.25f + 0.2f * Mathf.Sin(x * 0.21f) * Mathf.Cos(z * 0.17f);
				}
			}
			terrainData.SetHeights(0, 0, heights);
			terrainObject = new GameObject("UnityPhysicsStreamedWorldTests Terrain");
			terrainObject.AddComponent<UnityEngine.TerrainCollider>().terrainData = terrainData;

			rock = RockMesh();
			set = ScriptableObject.CreateInstance<ScenePropCollisionSet>();
			set.Prototypes = new[] { new ScenePropCollisionSet.Prototype { Mesh = rock, Layer = 0 } };
			var random = new System.Random(5);
			var instances = new List<ScenePropCollisionSet.Instance>();
			for (float z = Spacing * 0.5f; z < Field; z += Spacing)
			{
				for (float x = Spacing * 0.5f; x < Field; x += Spacing)
				{
					// Every third prop a uniform scale (shared shape), the rest their own baked scale.
					float s = 1f + (float)random.NextDouble() * 2f;
					Vector3 scale = instances.Count % 3 == 0 ? Vector3.one * s : new Vector3(s, 0.5f + (float)random.NextDouble(), 1f + (float)random.NextDouble());
					instances.Add(new ScenePropCollisionSet.Instance
					{
						Prototype = 0,
						Position = new Vector3(x + (float)random.NextDouble() * 4f, 4f, z + (float)random.NextDouble() * 4f),
						Rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f),
						Scale = scale,
					});
				}
			}
			set.Instances = instances.ToArray();
			propsObject = new GameObject("UnityPhysicsStreamedWorldTests Props");
			propsObject.AddComponent<ScenePropColliders>().Sets.Add(set);

			Scene scene = SceneManager.GetActiveScene();
			whole = SceneAssetCollisionWorld.Build(scene);
			streamed = SceneAssetCollisionWorld.BuildStreamed(scene, Radius);
		}

		[TearDown]
		public void TearDown()
		{
			// The scene objects go whatever the worlds do: a leftover field doubles every prop for the next test.
			Object.DestroyImmediate(terrainObject);
			Object.DestroyImmediate(propsObject);
			try
			{
				whole?.Dispose();
				streamed?.Dispose();
			}
			finally
			{
				Object.DestroyImmediate(terrainData);
				Object.DestroyImmediate(set);
				Object.DestroyImmediate(rock);
			}
		}

		/// <summary>A lumpy closed box, readable, as baked props are.</summary>
		private static Mesh RockMesh()
		{
			var mesh = new Mesh { name = "UnityPhysicsStreamedWorldTests Rock" };
			mesh.SetVertices(new List<Vector3>
			{
				new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), new Vector3(1.2f, 0f, 1f), new Vector3(-1f, 0f, 1.1f),
				new Vector3(-0.8f, 1.5f, -0.7f), new Vector3(0.9f, 1.3f, -0.8f), new Vector3(0.7f, 1.6f, 0.9f), new Vector3(-0.9f, 1.2f, 0.8f),
			});
			mesh.SetTriangles(new[]
			{
				0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7,
			}, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// <summary>
		/// The server builds a scene's world a little each frame before it lets anyone in. Cut as finely as it can be, it must
		/// be the world built at once: the same bodies in the same order, answering every ray the same.
		/// </summary>
		[Test]
		public void BuiltALittleAtATime_IsTheWorldBuiltAtOnce()
		{
			using (SceneAssetCollisionWorld stepped = SceneAssetCollisionWorld.Begin(SceneManager.GetActiveScene()))
			{
				Assert.IsFalse(stepped.Ready);
				int calls = 1;
				while (!stepped.Step(0.0))
				{
					Assert.IsFalse(stepped.Ready, "not to be read before it is done");
					Assert.Less(++calls, 1_000_000);
					System.Threading.Thread.Yield();
				}
				Assert.IsTrue(stepped.Ready);
				Assert.Greater(stepped.StepCalls, 10, "cut into pieces");
				AssertSameWorld(stepped);
			}
		}

		/// <summary>Someone may need the world before it is done: the rest is then built at once.</summary>
		[Test]
		public void FinishedEarly_IsTheWorldBuiltAtOnce()
		{
			using (SceneAssetCollisionWorld stepped = SceneAssetCollisionWorld.Begin(SceneManager.GetActiveScene()))
			{
				for (int i = 0; i < 8; ++i)
				{
					stepped.Step(0.0);
				}
				stepped.Finish();
				Assert.IsTrue(stepped.Ready);
				AssertSameWorld(stepped);
			}
		}

		/// <summary>A scene can be unloaded at any point of the build: giving up must not throw, wherever it stands.</summary>
		[Test]
		public void GivenUpAtAnyPoint_LeavesNothingRunning()
		{
			for (int steps = 0; steps < 40; ++steps)
			{
				SceneAssetCollisionWorld stepped = SceneAssetCollisionWorld.Begin(SceneManager.GetActiveScene());
				for (int i = 0; i < steps; ++i)
				{
					stepped.Step(0.0);
				}
				Assert.DoesNotThrow(() => stepped.Dispose(), $"given up after {steps} steps");
			}
		}

		private void AssertSameWorld(SceneAssetCollisionWorld other)
		{
			CollectionAssert.AreEqual(whole.Keys, other.Keys);
			Assert.AreEqual(whole.World.NumBodies, other.World.NumBodies);
			Assert.AreEqual(whole.Props, other.Props);
			Assert.AreEqual(whole.Terrains, other.Terrains);
			var random = new System.Random(11);
			int hits = 0;
			for (int i = 0; i < 2000; ++i)
			{
				var from = new float3((float)random.NextDouble() * Field, 30f, (float)random.NextDouble() * Field);
				float3 to = from + new float3((float)random.NextDouble() * 20f - 10f, -40f, (float)random.NextDouble() * 20f - 10f);
				bool expected = Ray(whole, from, to, out float fraction, out int key);
				Assert.AreEqual(expected, Ray(other, from, to, out float otherFraction, out int otherKey));
				if (expected)
				{
					hits++;
					Assert.AreEqual(key, otherKey);
					Assert.AreEqual(fraction, otherFraction);
				}
			}
			Assert.Greater(hits, 1500, "the rays meet the world");
		}

		/// <summary>Getting a scene ready ahead of its first character leaves that character nothing to wait for.</summary>
		[Test]
		public void APreparedScene_HasBothWorlds_AndClosingItFreesItsShapes()
		{
			MotorCollisionWorlds.DisposeAll();
			var post = new GameObject("UnityPhysicsStreamedWorldTests Post", typeof(UnityEngine.BoxCollider));
			var brief = new GameObject("UnityPhysicsStreamedWorldTests Brief", typeof(UnityEngine.SphereCollider));
			var rockObject = new GameObject("UnityPhysicsStreamedWorldTests Boulder");
			rockObject.AddComponent<UnityEngine.MeshCollider>().sharedMesh = rock;
			try
			{
				Scene scene = SceneManager.GetActiveScene();
				int calls = 0;
				while (!MotorCollisionWorlds.Prepare(scene, 0.0))
				{
					Assert.Less(++calls, 1_000_000);
					System.Threading.Thread.Yield();
				}
				SceneCopyCollisionWorld copy = MotorCollisionWorlds.ForScene(scene).Copy;
				Assert.IsTrue(copy.Built);
				CollectionAssert.Contains(copy.SettledColliders, post.GetComponent<UnityEngine.Collider>());
				CollectionAssert.Contains(copy.SettledColliders, brief.GetComponent<UnityEngine.Collider>());
				CollectionAssert.Contains(copy.SettledColliders, rockObject.GetComponent<UnityEngine.Collider>());
				(int primitives, int meshes) held = MotorCollisionWorlds.CopyShapesHeld;
				Assert.GreaterOrEqual(held.primitives, 2);
				Assert.GreaterOrEqual(held.meshes, 1);

				Object.DestroyImmediate(brief);
				for (int i = 0; i < 12; ++i)
				{
					copy.Rebuild();
				}
				Assert.AreEqual(held.primitives - 1, MotorCollisionWorlds.CopyShapesHeld.primitives, "a destroyed collider's shape goes while the scene stays open");
				CollectionAssert.Contains(copy.SettledColliders, post.GetComponent<UnityEngine.Collider>());
				Assert.AreEqual(copy.SettledColliders.Count, copy.Settled.NumBodies);

				copy.Dispose();
				Assert.AreEqual((0, 0), MotorCollisionWorlds.CopyShapesHeld, "a closed copy keeps no shape");
			}
			finally
			{
				Object.DestroyImmediate(post);
				Object.DestroyImmediate(rockObject);
				if (brief != null)
				{
					Object.DestroyImmediate(brief);
				}
				MotorCollisionWorlds.DisposeAll();
			}
		}

		private static bool Ray(SceneAssetCollisionWorld world, float3 from, float3 to, out float fraction, out int key)
		{
			var input = new RaycastInput { Start = from, End = to, Filter = CollisionFilter.Default };
			if (world.World.CollisionWorld.CastRay(input, out Unity.Physics.RaycastHit hit))
			{
				fraction = hit.Fraction;
				key = world.Keys[hit.RigidBodyIndex];
				return true;
			}
			fraction = 0f;
			key = -1;
			return false;
		}

		[Test]
		public void RaysNearTheFocus_MeetWhatTheWholeWorldMeets()
		{
			Assert.That(streamed.World.NumBodies, Is.EqualTo(0), "streamed world before any focus");
			// The walk takes no time: let each focus lapse at once, as a character's would once it walked on.
			float focusSeconds = SceneAssetCollisionWorld.FocusSeconds;
			SceneAssetCollisionWorld.FocusSeconds = 0f;
			try
			{
				Walk();
			}
			finally
			{
				SceneAssetCollisionWorld.FocusSeconds = focusSeconds;
			}
		}

		private void Walk()
		{
			var random = new System.Random(11);
			int compared = 0, hitsCompared = 0;
			// A walk across the field and back, as a character would go.
			for (float t = 0f; t <= 2f; t += 0.01f)
			{
				float along = t <= 1f ? t : 2f - t;
				var focus = new float3(40f + along * (Field - 80f), 10f, 60f + along * (Field - 160f));
				streamed.Cover(focus);
				// A character walking gives the prefetch many ticks between builds: drain it.
				streamed.Pump(10000.0);
				Assert.That(streamed.World.NumBodies, Is.LessThan(whole.World.NumBodies / 4), "streamed world holds only what is near");
				for (int i = 0; i < 6; ++i)
				{
					var from = focus + new float3((float)random.NextDouble() * 40f - 20f, 6f, (float)random.NextDouble() * 40f - 20f);
					var direction = math.normalize(new float3((float)random.NextDouble() * 2f - 1f, -(float)random.NextDouble() - 0.2f, (float)random.NextDouble() * 2f - 1f));
					float3 to = from + direction * 20f;
					bool hitWhole = Ray(whole, from, to, out float fractionWhole, out int keyWhole);
					bool hitStreamed = Ray(streamed, from, to, out float fractionStreamed, out int keyStreamed);
					compared++;
					Assert.That(hitStreamed, Is.EqualTo(hitWhole), $"ray from {from} to {to}");
					if (hitWhole)
					{
						hitsCompared++;
						Assert.That(fractionStreamed, Is.EqualTo(fractionWhole).Within(1e-6f), $"ray from {from} to {to}");
						Assert.That(keyStreamed, Is.EqualTo(keyWhole), $"ray from {from} to {to}: same body");
					}
				}
			}
			TestContext.WriteLine($"{compared} rays, {hitsCompared} hits; whole {whole.Describe()}; streamed {streamed.Describe()}");
			Assert.That(hitsCompared, Is.GreaterThan(compared / 2));
			Assert.That(streamed.StreamBuilds, Is.GreaterThan(4), "the walk moved the focus");
			Assert.That(streamed.ShapesEvicted, Is.GreaterThan(0), "shapes out of reach were let go");
			Assert.That(streamed.Prefetched, Is.GreaterThan(0), "shapes were made ahead of need");
			Assert.That(streamed.ShapesMadeInBuilds, Is.EqualTo(0), "with the prefetch drained, no build after the first made a shape");
		}

		[Test]
		public void Bodies_KeepTheirKeysAcrossRebuilds()
		{
			var start = new float3(100f, 10f, 100f);
			streamed.Cover(start);
			var known = new Dictionary<int, float3>();
			for (int i = 0; i < streamed.Keys.Count; ++i)
			{
				known[streamed.Keys[i]] = streamed.World.Bodies[i].WorldFromBody.pos;
			}
			Assert.That(known.Count, Is.GreaterThan(10));

			// Far away (the start's focus goes stale and is dropped), then back.
			float focusSeconds = SceneAssetCollisionWorld.FocusSeconds;
			SceneAssetCollisionWorld.FocusSeconds = 0f;
			try
			{
				streamed.Cover(new float3(Field - 60f, 10f, Field - 60f));
				int stillHeld = 0;
				foreach (int key in known.Keys)
				{
					if (streamed.TryIndexOf(key, out _))
					{
						stillHeld++;
					}
				}
				Assert.That(stillHeld, Is.LessThanOrEqualTo(1), "only the terrain tile reaches both places");
				streamed.Cover(start);
			}
			finally
			{
				SceneAssetCollisionWorld.FocusSeconds = focusSeconds;
			}
			foreach (KeyValuePair<int, float3> body in known)
			{
				Assert.That(streamed.TryIndexOf(body.Key, out int index), Is.True, $"key {body.Key} back");
				Assert.That(math.distance(streamed.World.Bodies[index].WorldFromBody.pos, body.Value), Is.LessThan(1e-5f), $"key {body.Key} is the same body");
			}
		}
	}
}
