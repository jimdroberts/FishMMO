using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The past of two scene copies asked about turn by turn: each gives what it gives alone, from stand-ins of its own, also
	/// when one is asked between the placing and the asking of the other.
	/// </summary>
	[TestFixture]
	public class RewoundCopiesTests
	{
		private const int Ticks = 15;
		private const uint FirstTick = 1000u;
		private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

		private sealed class Copy
		{
			public Scene Live, StandIns;
			public System.Random Random;
			public readonly List<CharacterPositionHistory> Characters = new List<CharacterPositionHistory>();
			public SphereCollider Projectile;
			public float Range(float min, float max) => min + (float)Random.NextDouble() * (max - min);
		}

		private readonly List<Copy> copies = new List<Copy>();

		[SetUp]
		public void SetUp()
		{
			LagCompensationRegistry.Clear();
			MethodInfo allocate = typeof(CharacterPositionHistory).GetMethod("AllocateBuffer", Hidden), record = typeof(CharacterPositionHistory).GetMethod("Record", Hidden);
			for (int c = 0; c < 2; c++)
			{
				var copy = new Copy { Live = EditorSceneManager.NewPreviewScene(), StandIns = EditorSceneManager.NewPreviewScene(), Random = new System.Random(40 + c) };
				copies.Add(copy);
				for (int i = 0; i < 40; i++)
				{
					// The same ground in both copies, as stacked copies of one scene are.
					var go = new GameObject($"Character {c}.{i}");
					SceneManager.MoveGameObjectToScene(go, copy.Live);
					Vector3 end = new Vector3(copy.Range(-8f, 8f), 0f, copy.Range(-8f, 8f)), step = new Vector3(copy.Range(-0.4f, 0.4f), 0f, copy.Range(-0.4f, 0.4f));
					go.transform.position = end;
					var capsule = go.AddComponent<CapsuleCollider>();
					capsule.radius = copy.Range(0.25f, 0.6f);
					capsule.height = copy.Range(1.4f, 2.4f);
					capsule.center = new Vector3(0f, capsule.height * 0.5f, 0f);
					var history = go.AddComponent<CharacterPositionHistory>();
					allocate.Invoke(history, new object[] { Ticks });
					for (int t = 0; t < Ticks; t++)
					{
						record.Invoke(history, new object[] { FirstTick + (uint)t, end - step * (Ticks - t), Quaternion.identity });
					}
					LagCompensationRegistry.GridFor(copy.Live.handle).Add(history, end - step, true);
					copy.Characters.Add(history);
				}
				var projectile = new GameObject("Projectile");
				SceneManager.MoveGameObjectToScene(projectile, copy.Live);
				copy.Projectile = projectile.AddComponent<SphereCollider>();
				copy.Projectile.radius = 0.3f;
			}
			Physics.SyncTransforms();
			RewoundBodies.Enabled = true;
			RewoundBodies.UseScenes(copies[0].StandIns, copies[1].StandIns);
			Assert.IsTrue(RewoundBodies.Prepare(SceneCopy.For(copies[0].Live)));
			Assert.IsTrue(RewoundBodies.Prepare(SceneCopy.For(copies[1].Live)));
		}

		[TearDown]
		public void TearDown()
		{
			RewoundBodies.UseScene(default);
			LagCompensationRegistry.Clear();
			foreach (Copy copy in copies)
			{
				SceneCopy.Forget(copy.Live);
				EditorSceneManager.ClosePreviewScene(copy.Live);
				EditorSceneManager.ClosePreviewScene(copy.StandIns);
			}
			copies.Clear();
		}

		private static string Describe(Collider collider, float along) => $"{collider.name} at {along:F3}";

		/// <summary>One question of a copy: a projectile's step, or everybody near a place in a view of the past.</summary>
		private static string Ask(Copy copy)
		{
			var target = new RewindTarget(FirstTick + (uint)copy.Random.Next(Ticks));
			var from = new Vector3(copy.Range(-8f, 8f), copy.Range(0.2f, 1.6f), copy.Range(-8f, 8f));
			Vector3 heading = Quaternion.Euler(0f, copy.Range(0f, 360f), 0f) * Vector3.forward;
			CharacterPositionHistory near = copy.Characters[copy.Random.Next(copy.Characters.Count)];
			var caster = new Harness.StubCharacter { Transform = near.transform };
			PhysicsScene physics = copy.Live.GetPhysicsScene();
			if (copy.Random.Next(2) == 0)
			{
				Vector3 to = from + heading * copy.Range(0.2f, 4f);
				copy.Projectile.transform.position = to;
				var hits = new List<AbilitySweepHit>();
				Assert.IsTrue(AbilityObjectSweep.TrySweepRewound(copy.Live, physics, copy.Projectile, copy.Projectile.transform, from, to, ~0, target, caster,
					(from + to) * 0.5f, 3f, 0.3f, hits, out _));
				return "step: " + string.Join(", ", hits.ConvertAll(hit => Describe(hit.Collider, hit.Distance)));
			}
			using (RewoundBodies.OpenView(copy.Live, target, caster, near.gameObject))
			{
				var found = new Collider[64];
				int count = RewoundBodies.OverlapSphere(copy.Live, physics, from, 3f, found, ~0, QueryTriggerInteraction.Ignore);
				var names = new List<string>();
				for (int i = 0; i < count; i++)
				{
					if (found[i] != copy.Projectile)
					{
						names.Add($"{found[i].name} {found[i].transform.position:F3}");
					}
				}
				names.Sort(System.StringComparer.Ordinal);
				return "view: " + string.Join(", ", names);
			}
		}

		[Test]
		public void TwoCopiesTurnByTurn_AnswerAsEachDoesAlone()
		{
			const int questions = 400;
			var alone = new List<string>[2];
			for (int c = 0; c < 2; c++)
			{
				copies[c].Random = new System.Random(90 + c);
				alone[c] = new List<string>();
				for (int i = 0; i < questions; i++)
				{
					alone[c].Add(Ask(copies[c]));
				}
				copies[c].Random = new System.Random(90 + c);
			}
			var order = new System.Random(3);
			var asked = new int[2];
			while (asked[0] < questions || asked[1] < questions)
			{
				int c = asked[0] == questions ? 1 : asked[1] == questions ? 0 : order.Next(2);
				string answer = Ask(copies[c]);
				Assert.AreEqual(alone[c][asked[c]], answer, $"copy {c}, question {asked[c]}");
				StringAssert.DoesNotContain($"Character {1 - c}.", answer);
				asked[c]++;
			}
			Assert.Greater(alone[0].FindAll(answer => answer.Contains("Character")).Count, 100);
		}

		/// <summary>Both placed, and only then asked: neither copy's placing takes the other's stand-ins.</summary>
		[Test]
		public void OneCopysPlacing_LeavesTheOthersStandInsAlone()
		{
			RewoundWorld first = RewoundBodies.Of(copies[0].Live), second = RewoundBodies.Of(copies[1].Live);
			Assert.AreNotSame(first, second);
			Assert.AreNotEqual(first.Physics, second.Physics);
			int met = 0;
			for (int n = 0; n < 300; n++)
			{
				Copy a = copies[0], b = copies[1];
				var origin = new Vector3(a.Range(-12f, 12f), 1f, a.Range(-12f, 12f));
				Vector3 direction = Quaternion.Euler(0f, a.Range(0f, 360f), 0f) * Vector3.forward;
				RewindTarget early = new RewindTarget(FirstTick + (uint)a.Random.Next(Ticks)), late = new RewindTarget(FirstTick + (uint)a.Random.Next(Ticks));
				string One(RewoundWorld world, Copy copy) =>
					world.Raycast(copy.Live.GetPhysicsScene(), origin, direction, 20f, ~0, out Collider collider, out _, out float along) ? Describe(collider, along) : "nothing";

				Assert.IsTrue(first.TryPlaceAlongRay(a.Live, early, null, origin, direction, 20f));
				string firstAlone = One(first, a);
				Assert.IsTrue(second.TryPlaceAlongRay(b.Live, late, null, origin, direction, 20f));
				string secondAlone = One(second, b);

				first.TryPlaceAlongRay(a.Live, early, null, origin, direction, 20f);
				second.TryPlaceAlongRay(b.Live, late, null, origin, direction, 20f);
				Assert.AreEqual(firstAlone, One(first, a), $"ray {n}");
				Assert.AreEqual(secondAlone, One(second, b), $"ray {n}");
				met += firstAlone != "nothing" ? 1 : 0;
			}
			Assert.Greater(met, 100);
		}

		[Test]
		public void CountsAreKept_WhenACopyUnloads()
		{
			long before = RewoundBodies.Queries;
			for (int i = 0; i < 20; i++)
			{
				Ask(copies[0]);
				Ask(copies[1]);
			}
			long asked = RewoundBodies.Queries - before;
			Assert.Greater(asked, 0);
			SceneCopy.Forget(copies[0].Live);
			Assert.AreEqual(asked, RewoundBodies.Queries - before);
		}

		/// <summary>Once filled on the main thread, a layer's mask is a plain read: a worker gets the same one.</summary>
		[Test]
		public void LayerMasksFilledAhead_AreReadOnAnyThread()
		{
			AbilityObjectSweep.ResetLayerMasks();
			AbilityObjectSweep.EnsureLayerMasks();
			var masks = new int[32];
			System.Exception thrown = null;
			var worker = new Thread(() =>
			{
				try
				{
					for (int layer = 0; layer < 32; layer++)
					{
						masks[layer] = AbilityObjectSweep.CollisionMaskForLayer(layer);
					}
				}
				catch (System.Exception ex)
				{
					thrown = ex;
				}
			});
			worker.Start();
			worker.Join();
			Assert.IsNull(thrown, $"{thrown}");
			for (int layer = 0; layer < 32; layer++)
			{
				Assert.AreEqual(AbilityObjectSweep.CollisionMaskForLayer(layer), masks[layer], "layer " + layer);
			}
		}
	}
}
