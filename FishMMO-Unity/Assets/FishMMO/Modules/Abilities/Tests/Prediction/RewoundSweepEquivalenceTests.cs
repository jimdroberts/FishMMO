using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A projectile's step answered by stand-in bodies (<see cref="RewoundBodies"/>) gives what it gave with every character
	/// near it moved into the past and back: the same colliders, in the same order, at the same points.
	/// </summary>
	public partial class RewoundSweepEquivalenceTests
	{
		private const int Ticks = 15;
		private const uint FirstTick = 1000u;

		private static readonly MethodInfo Allocate = typeof(CharacterPositionHistory).GetMethod("AllocateBuffer", BindingFlags.Instance | BindingFlags.NonPublic);
		private static readonly MethodInfo Record = typeof(CharacterPositionHistory).GetMethod("Record", BindingFlags.Instance | BindingFlags.NonPublic);

		private Scene live;
		private Scene standIns;
		private bool perBoneWas;
		private readonly List<CharacterPositionHistory> characters = new List<CharacterPositionHistory>();
		private System.Random random;

		[SetUp]
		public void SetUp()
		{
			Assert.IsNotNull(Allocate);
			Assert.IsNotNull(Record);
			perBoneWas = HitboxQuery.PerBoneHits;
			live = EditorSceneManager.NewPreviewScene();
			standIns = EditorSceneManager.NewPreviewScene();
			LagCompensationRegistry.Clear();
			RewoundBodies.UseScene(standIns);
			RewoundBodies.Enabled = true;
			random = new System.Random(20);
		}

		[TearDown]
		public void TearDown()
		{
			characters.Clear();
			RewoundBodies.UseScene(default);
			RewoundBodies.Enabled = true;
			HitboxQuery.PerBoneHits = perBoneWas;
			LagCompensationRegistry.Clear();
			EditorSceneManager.ClosePreviewScene(live);
			EditorSceneManager.ClosePreviewScene(standIns);
		}

		private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

		private GameObject InLive(string name, Vector3 at, Quaternion turned)
		{
			var go = new GameObject(name);
			SceneManager.MoveGameObjectToScene(go, live);
			go.transform.SetPositionAndRotation(at, turned);
			return go;
		}

		/// <summary>A character that walked to where it stands, recorded on every tick of the window and noted in the scene's grid.</summary>
		private CharacterPositionHistory AddCharacter(Vector3 end, Vector3 step, bool withBody, float scale = 1f)
		{
			GameObject go = InLive($"Character {characters.Count}", end, Quaternion.Euler(0f, Range(0f, 360f), 0f));
			go.transform.localScale = new Vector3(scale, scale, scale);
			var capsule = go.AddComponent<CapsuleCollider>();
			capsule.radius = Range(0.25f, 0.6f);
			capsule.height = Range(1.4f, 2.4f);
			capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
			if (withBody)
			{
				go.AddComponent<Rigidbody>().isKinematic = true;
			}
			var history = go.AddComponent<CharacterPositionHistory>();
			Allocate.Invoke(history, new object[] { Ticks });
			for (int i = 0; i < Ticks; i++)
			{
				// The newest record is one tick before where it stands now.
				Vector3 at = end - step * (Ticks - i);
				Record.Invoke(history, new object[] { FirstTick + (uint)i, at, Quaternion.Euler(0f, i * 11f, 0f) });
			}
			LagCompensationRegistry.GridFor(live.handle).Add(history, end - step, true);
			characters.Add(history);
			return history;
		}

		private Collider Shape(int kind, out GameObject go)
		{
			go = InLive("Projectile", Vector3.zero, Quaternion.Euler(Range(0f, 360f), Range(0f, 360f), Range(0f, 360f)));
			go.layer = 9;
			float scale = Range(0.5f, 2f);
			go.transform.localScale = new Vector3(scale, scale, scale);
			switch (kind)
			{
				case 0:
					var sphere = go.AddComponent<SphereCollider>();
					sphere.radius = Range(0.1f, 1f);
					sphere.center = new Vector3(0f, Range(0f, 0.4f), 0f);
					return sphere;
				case 1:
					var capsule = go.AddComponent<CapsuleCollider>();
					capsule.radius = Range(0.1f, 0.4f);
					capsule.height = Range(0.5f, 2f);
					capsule.direction = random.Next(3);
					return capsule;
				case 2:
					var box = go.AddComponent<BoxCollider>();
					box.size = new Vector3(Range(0.1f, 1f), Range(0.1f, 1f), Range(0.1f, 2f));
					box.center = new Vector3(Range(-0.3f, 0.3f), 0f, Range(-0.3f, 0.3f));
					return box;
				default:
					return null;
			}
		}

		private static List<AbilitySweepHit> Rewound(Scene scene, Collider shape, Transform t, Vector3 from, Vector3 to, RewindTarget target, float radius,
			Harness.StubCharacter caster = null)
		{
			var hits = new List<AbilitySweepHit>();
			using (LagCompensationRegistry.Rewind(scene, target, caster, (from + to) * 0.5f, radius))
			{
				AbilityObjectSweep.Sweep(scene.GetPhysicsScene(), shape, t, from, to, ~0, hits);
				AbilityObjectSweep.RefineByHitboxes(hits, shape, t, from, to, 0.2f, target);
			}
			return hits;
		}

		private static bool StandIns(Scene scene, Collider shape, Transform t, Vector3 from, Vector3 to, RewindTarget target, float radius, List<AbilitySweepHit> hits,
			Harness.StubCharacter caster = null)
		{
			bool answered = AbilityObjectSweep.TrySweepRewound(scene, scene.GetPhysicsScene(), shape, t, from, to, ~0, target, caster,
				(from + to) * 0.5f, radius, 0.2f, hits, out int count);
			Assert.AreEqual(hits.Count, count);
			return answered;
		}

		[Test]
		public void EveryHit_IsTheRewindsHit_InItsOrder()
		{
			for (int i = 0; i < 60; i++)
			{
				var step = new Vector3(Range(-0.4f, 0.4f), Range(-0.05f, 0.05f), Range(-0.4f, 0.4f));
				AddCharacter(new Vector3(Range(-9f, 9f), Range(-0.5f, 0.5f), Range(-9f, 9f)), step, i % 2 == 0, i % 5 == 0 ? 1.4f : 1f);
			}
			for (int i = 0; i < 12; i++)
			{
				GameObject wall = InLive($"Wall {i}", new Vector3(Range(-9f, 9f), 1f, Range(-9f, 9f)), Quaternion.Euler(0f, Range(0f, 90f), 0f));
				wall.AddComponent<BoxCollider>().size = new Vector3(Range(0.5f, 2f), 2f, 0.3f);
			}
			Physics.SyncTransforms();

			int characterHits = 0, sceneryHits = 0, several = 0;
			var hits = new List<AbilitySweepHit>();
			for (int n = 0; n < 3000; n++)
			{
				Collider shape = Shape(n % 4, out GameObject projectile);
				var from = new Vector3(Range(-9f, 9f), Range(0f, 2f), Range(-9f, 9f));
				// Every so often it does not move at all: only the overlap answers then.
				Vector3 to = n % 7 == 0 ? from : from + Quaternion.Euler(Range(-20f, 20f), Range(0f, 360f), 0f) * Vector3.forward * Range(0.2f, 3f);
				projectile.transform.position = to;
				Physics.SyncTransforms();
				var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks));

				Harness.StubCharacter caster = n % 2 == 0 ? null : StepACaster(from);
				Assert.IsTrue(StandIns(live, shape, projectile.transform, from, to, target, 2f, hits, caster), $"Sweep {n} was not answered by stand-ins.");
				Physics.SyncTransforms();
				List<AbilitySweepHit> expected = Rewound(live, shape, projectile.transform, from, to, target, 2f, caster);

				string what = $"Sweep {n} (shape {n % 4})";
				Assert.AreEqual(expected.Count, hits.Count, $"{what}: hits.");
				for (int i = 0; i < hits.Count; i++)
				{
					Assert.AreSame(expected[i].Collider, hits[i].Collider, $"{what}, hit {i}: collider.");
					Assert.AreEqual(expected[i].Distance, hits[i].Distance, 1e-3f, $"{what}, hit {i}: distance.");
					Assert.Less((expected[i].Point - hits[i].Point).magnitude, 1e-2f, $"{what}, hit {i}: point.");
					Assert.Less((expected[i].LocalPoint - hits[i].LocalPoint).magnitude, 1e-2f, $"{what}, hit {i}: point in the body's space.");
					Assert.Less((expected[i].Normal - hits[i].Normal).magnitude, 2e-2f, $"{what}, hit {i}: normal.");
					if (hits[i].Collider.GetComponent<CharacterPositionHistory>() != null)
					{
						characterHits++;
					}
					else
					{
						sceneryHits++;
					}
				}
				several += hits.Count > 1 ? 1 : 0;
				Object.DestroyImmediate(projectile);
			}
			// The run compared something: characters, scenery, and steps that hit more than one.
			Assert.Greater(characterHits, 300);
			Assert.Greater(sceneryHits, 100);
			Assert.Greater(several, 100);
		}

		[Test]
		public void NobodyMoves_AndACharacterIsHitWhereItWas_NotWhereItIs()
		{
			CharacterPositionHistory walker = AddCharacter(new Vector3(6f, 0f, 0f), new Vector3(0.4f, 0f, 0f), false);
			Physics.SyncTransforms();
			Collider shape = Shape(0, out GameObject projectile);
			projectile.transform.position = new Vector3(0f, 1f, 50f);
			Physics.SyncTransforms();
			Vector3 stands = walker.transform.position;
			var hits = new List<AbilitySweepHit>();

			// Its oldest record is six metres back, at the origin.
			var then = new Vector3(0f, 1f, 0f);
			Assert.IsTrue(StandIns(live, shape, projectile.transform, then, then, new RewindTarget(FirstTick), 2f, hits));
			Assert.AreEqual(1, hits.Count, "Hit where it was.");
			Assert.AreSame(walker.GetComponent<Collider>(), hits[0].Collider);

			var now = new Vector3(6f, 1f, 0f);
			Assert.IsTrue(StandIns(live, shape, projectile.transform, now, now, new RewindTarget(FirstTick), 2f, hits));
			Assert.AreEqual(0, hits.Count, "Not hit where it stands now, nor by a stand-in left from the query before.");

			Assert.AreEqual(stands, walker.transform.position);
			Assert.IsFalse(walker.IsRewound);
		}

		[Test]
		public void ACharacterOfSeveralColliders_IsLeftToTheRewind()
		{
			CharacterPositionHistory character = AddCharacter(Vector3.zero, Vector3.zero, false);
			var limb = new GameObject("Limb");
			limb.transform.SetParent(character.transform, false);
			limb.AddComponent<SphereCollider>();
			Physics.SyncTransforms();
			Collider shape = Shape(0, out GameObject projectile);
			Assert.IsFalse(StandIns(live, shape, projectile.transform, Vector3.up, Vector3.up, new RewindTarget(FirstTick), 2f, new List<AbilitySweepHit>()));
		}

		[Test]
		public void InsideAnOpenRewind_TheRewindAnswers()
		{
			AddCharacter(new Vector3(1f, 0f, 0f), new Vector3(0.2f, 0f, 0f), false);
			Physics.SyncTransforms();
			Collider shape = Shape(0, out GameObject projectile);
			using (LagCompensationRegistry.Rewind(live, new RewindTarget(FirstTick)))
			{
				Assert.IsFalse(StandIns(live, shape, projectile.transform, Vector3.up, Vector3.up, new RewindTarget(FirstTick), 2f, new List<AbilitySweepHit>()));
			}
		}

		[Test]
		public void EveryRay_MeetsWhatItMetInTheRewind()
		{
			for (int i = 0; i < 60; i++)
			{
				var step = new Vector3(Range(-0.4f, 0.4f), 0f, Range(-0.4f, 0.4f));
				AddCharacter(new Vector3(Range(-9f, 9f), 0f, Range(-9f, 9f)), step, i % 2 == 0, i % 5 == 0 ? 1.4f : 1f);
			}
			for (int i = 0; i < 12; i++)
			{
				GameObject wall = InLive($"Wall {i}", new Vector3(Range(-9f, 9f), 1f, Range(-9f, 9f)), Quaternion.Euler(0f, Range(0f, 90f), 0f));
				wall.AddComponent<BoxCollider>().size = new Vector3(Range(0.5f, 2f), 2f, 0.3f);
			}
			Physics.SyncTransforms();
			PhysicsScene physics = live.GetPhysicsScene();
			int characterHits = 0, sceneryHits = 0, misses = 0, casterHits = 0;
			for (int n = 0; n < 8000; n++)
			{
				var origin = new Vector3(Range(-14f, 14f), Range(0.2f, 2f), Range(-14f, 14f));
				// Not always a unit vector, and sometimes along an axis.
				Vector3 direction = n % 10 == 0 ? Vector3.right : Quaternion.Euler(Range(-15f, 15f), Range(0f, 360f), 0f) * Vector3.forward;
				float distance = Range(1f, 40f);
				var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks));
				// Every other ray has a caster, who stays where it stands, and starts close enough to meet it, as a camera's does.
				Harness.StubCharacter caster = null;
				if (n % 2 == 0)
				{
					caster = new Harness.StubCharacter { Transform = characters[random.Next(characters.Count)].transform };
					caster = StepACaster(caster.Transform.position);
					origin = caster.Transform.position + Vector3.up - direction * Range(1f, 4f);
				}
				Assert.IsTrue(RewoundBodies.TryPlaceAlongRay(live, target, caster, origin, direction, distance), $"Ray {n} was not answered by stand-ins.");
				bool met = RewoundBodies.Raycast(physics, origin, direction, distance, ~0, out Collider collider, out Vector3 point, out float along);
				Physics.SyncTransforms();
				bool expected;
				RaycastHit hit;
				using (LagCompensationRegistry.Rewind(live, target, caster))
				{
					expected = physics.Raycast(origin, direction, out hit, distance, ~0);
				}
				Assert.AreEqual(expected, met, $"Ray {n}: met anything.");
				if (!met)
				{
					misses++;
					continue;
				}
				Assert.AreSame(hit.collider, collider, $"Ray {n}: what it met.");
				Assert.AreEqual(hit.distance, along, 1e-3f, $"Ray {n}: how far.");
				Assert.Less((hit.point - point).magnitude, 1e-2f, $"Ray {n}: where.");
				if (caster != null && collider.transform == caster.Transform)
				{
					casterHits++;
				}
				else if (collider.GetComponent<CharacterPositionHistory>() != null)
				{
					characterHits++;
				}
				else
				{
					sceneryHits++;
				}
			}
			Assert.Greater(casterHits, 200);
			Assert.Greater(characterHits, 500);
			Assert.Greater(sceneryHits, 200);
			Assert.Greater(misses, 200);
		}

		[Test]
		public void ARayStandsInForWhoItCanMeet_AndNeedsADirection()
		{
			CharacterPositionHistory other = AddCharacter(new Vector3(0f, 0f, 5f), Vector3.zero, false);
			Physics.SyncTransforms();
			Assert.IsTrue(RewoundBodies.TryPlaceAlongRay(live, new RewindTarget(FirstTick), null, Vector3.up, Vector3.forward, 20f));
			Assert.AreEqual(1, RewoundBodies.Count, "The one on its line is stood in for.");
			Assert.IsTrue(RewoundBodies.IsRewoundAway(other.GetComponent<Collider>()));
			Assert.IsFalse(RewoundBodies.TryPlaceAlongRay(live, new RewindTarget(FirstTick), null, Vector3.up, Vector3.zero, 20f), "No direction: left to the old path.");
		}

		[Test]
		public void ARay_PlacesOnlyWhoItCanMeet_AndRewindsAwayEveryoneItAsked()
		{
			CharacterPositionHistory onLine = AddCharacter(new Vector3(0f, 0f, 5f), Vector3.zero, false);
			CharacterPositionHistory aside = AddCharacter(new Vector3(4f, 0f, 8f), Vector3.zero, false);
			Physics.SyncTransforms();
			Assert.IsTrue(RewoundBodies.TryPlaceAlongRay(live, new RewindTarget(FirstTick), null, Vector3.up, Vector3.forward, 20f));
			Assert.AreEqual(1, RewoundBodies.Count, "Only the one the ray can meet gets a stand-in.");
			Assert.IsTrue(RewoundBodies.IsRewoundAway(onLine.GetComponent<Collider>()));
			Assert.IsTrue(RewoundBodies.IsRewoundAway(aside.GetComponent<Collider>()), "One off the line is still taken out of the live scene.");
		}

		[Test]
		public void RayMayMeet_IsNeverFalseWhereTheEngineMeetsTheStandIn()
		{
			GameObject go = InLive("Capsule", Vector3.zero, Quaternion.identity);
			var capsule = go.AddComponent<CapsuleCollider>();
			int met = 0, refused = 0;
			for (int n = 0; n < 20000; n++)
			{
				var position = new Vector3(Range(-5f, 5f), Range(-1f, 2f), Range(-5f, 5f));
				Quaternion rotation = Quaternion.Euler(Range(-30f, 30f), Range(0f, 360f), Range(-30f, 30f));
				var center = new Vector3(Range(-0.3f, 0.3f), Range(0f, 1.5f), Range(-0.3f, 0.3f));
				float radius = Range(0.1f, 0.8f), height = Range(0.1f, 3f);
				int direction = random.Next(3);
				capsule.center = center;
				capsule.radius = radius;
				capsule.height = height;
				capsule.direction = direction;
				go.transform.SetPositionAndRotation(position, rotation);
				Physics.SyncTransforms();
				var origin = new Vector3(Range(-12f, 12f), Range(-1f, 3f), Range(-12f, 12f));
				Vector3 toward = (position + new Vector3(Range(-2f, 2f), Range(-1f, 2f), Range(-2f, 2f)) - origin).normalized;
				Vector3 heading = n % 7 == 0 ? Vector3.forward : toward;
				float length = Range(0.5f, 30f);
				bool engine = live.GetPhysicsScene().Raycast(origin, heading, out _, length, ~0);
				bool mayMeet = RewoundWorld.RayMayMeet(position, rotation, center, radius, height, direction, origin, heading, length);
				if (engine)
				{
					met++;
					Assert.IsTrue(mayMeet, $"Case {n}: the engine met a capsule the test passed over.");
				}
				else if (!mayMeet)
				{
					refused++;
				}
			}
			Assert.Greater(met, 1000, "Enough rays met the capsule.");
			Assert.Greater(refused, 2000, "Enough were passed over.");
		}

		[Test]
		public void ABodysScale_IsTheSameWhicheverWayItFaces()
		{
			Transform body = AddCharacter(Vector3.zero, Vector3.zero, false).transform;
			var own = new Vector3(1.1f, 0.95f, 1.1f);
			body.localScale = own;
			var holder = new GameObject("Holder");
			SceneManager.MoveGameObjectToScene(holder, live);
			holder.transform.localScale = Vector3.one * 2f;
			for (int degrees = 0; degrees < 360; degrees++)
			{
				body.rotation = Quaternion.Euler(0f, degrees, 0f);
				Vector3 scale = RewoundBodies.ScaleOf(body);
				Assert.IsTrue(scale.x.Equals(own.x) && scale.y.Equals(own.y) && scale.z.Equals(own.z), $"{scale:R} at {degrees} degrees");
			}
			body.SetParent(holder.transform, false);
			Assert.AreEqual(own.y * 2f, RewoundBodies.ScaleOf(body).y, 1e-5f, "A parent's scale counts.");
		}
	}
}
