using System;
using System.Collections.Generic;
using System.Reflection;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Whole selections in a view of the past (<see cref="RewoundBodies.OpenView"/>) against the same code inside the rewind it
	/// stands for: every selector's own gather, and the area and ray queries the ability actions use.
	/// </summary>
	public partial class RewoundSweepEquivalenceTests
	{
		private delegate void Gather(EventData eventData, GameObject context, List<GameObject> results);

		/// <summary>Passes a candidate by where its transform is, so one read at the wrong moment changes the selection.</summary>
		private sealed class StandsOnAStripe : BaseCondition
		{
			public override bool Evaluate(ICharacter initiator, EventData eventData = null)
			{
				Vector3 at = eventData.Target.transform.position;
				return Mathf.FloorToInt((at.x + at.z) * 2f) % 3 != 0;
			}
		}

		/// <summary>
		/// The nearest character to a place, taken a step from there without a physics sync: its motor has run this tick and its
		/// collider has not followed.
		/// </summary>
		private Harness.StubCharacter StepACaster(Vector3 near)
		{
			CharacterPositionHistory nearest = characters[0];
			foreach (CharacterPositionHistory character in characters)
			{
				if ((character.transform.position - near).sqrMagnitude < (nearest.transform.position - near).sqrMagnitude)
				{
					nearest = character;
				}
			}
			Vector3 stood = nearest.transform.position;
			// Back towards the middle, so a caster chosen often does not walk away from the others.
			Vector3 step = new Vector3(Range(-0.3f, 0.3f) - stood.x * 0.02f, 0f, Range(-0.3f, 0.3f) - stood.z * 0.02f);
			nearest.transform.SetPositionAndRotation(stood + step, Quaternion.Euler(0f, Range(0f, 360f), 0f));
			return new Harness.StubCharacter { Transform = nearest.transform };
		}

		private void Crowd()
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
		}

		/// <summary>Runs <paramref name="ask"/> in the view, then in the rewind, over the same world.</summary>
		private void InBoth(RewindTarget target, ICharacter caster, GameObject context, Action ask)
		{
			long rewinds = LagCompensationRegistry.RewindsOpened;
			using (RewoundBodies.OpenView(live, target, caster, context))
			{
				Assert.IsTrue(RewoundBodies.ViewOpen, "A view was opened.");
				ask();
			}
			Assert.IsFalse(RewoundBodies.ViewOpen);
			Assert.AreEqual(rewinds, LagCompensationRegistry.RewindsOpened, "Nothing was rewound for it.");

			Physics.SyncTransforms();
			RewoundBodies.Enabled = false;
			try
			{
				using (RewoundBodies.OpenView(live, target, caster, context))
				{
					Assert.IsFalse(RewoundBodies.ViewOpen, "The rewind it stands for.");
					ask();
				}
			}
			finally
			{
				RewoundBodies.Enabled = true;
			}
		}

		private static Gather GatherOf(TargetSelector selector, string method = "Gather")
		{
			MethodInfo info = selector.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.IsNotNull(info, $"{selector.GetType().Name}.{method}");
			return (Gather)info.CreateDelegate(typeof(Gather), selector);
		}

		private static IEnumerable<TestCaseData> Selectors()
		{
			yield return new TestCaseData((Func<TargetSelector>)(() => new AreaTargetSelector { Radius = 3f, MaxHits = 6, TargetLayer = ~0 }), "Gather").SetName("Selection_Area");
			yield return new TestCaseData((Func<TargetSelector>)(() => new AreaTargetSelector { Radius = 30f, MaxHits = 0, TargetLayer = ~0 }), "Gather").SetName("Selection_AreaOfEverybody");
			yield return new TestCaseData((Func<TargetSelector>)(() => new ConeTargetSelector { Radius = 5f, Angle = 70f, MaxHits = 4, TargetLayer = ~0 }), "Gather").SetName("Selection_Cone");
			yield return new TestCaseData((Func<TargetSelector>)(() => new LineTargetSelector { Length = 12f, MaxHits = 3, TargetLayer = ~0 }), "Gather").SetName("Selection_Line");
			yield return new TestCaseData((Func<TargetSelector>)(() => new ChainTargetSelector { ChainLength = 5, ChainRadius = 3f, TargetLayer = ~0 }), "BuildChain").SetName("Selection_Chain");
			yield return new TestCaseData((Func<TargetSelector>)(() => new NearestTargetSelector { Radius = 4f, TargetLayer = ~0 }), "Gather").SetName("Selection_Nearest");
			yield return new TestCaseData((Func<TargetSelector>)(() => new FurthestTargetSelector { Radius = 4f, TargetLayer = ~0 }), "Gather").SetName("Selection_Furthest");
			yield return new TestCaseData((Func<TargetSelector>)(() => new RandomTargetSelector { Radius = 4f, MaxHits = 8, TargetLayer = ~0 }), "Gather").SetName("Selection_Random");
		}

		[TestCaseSource(nameof(Selectors))]
		public void EverySelection_IsTheRewindsSelection(Func<TargetSelector> make, string method)
		{
			Crowd();
			var plain = make();
			var conditional = make();
			conditional.Conditions = new List<BaseCondition> { new StandsOnAStripe() };
			// A condition with a selection of its own: asked inside the outer one, and of somebody the outer query may not have met.
			var nested = make();
			nested.Conditions = new List<BaseCondition>
			{
				new StandsOnAStripe { TargetSelector = new FurthestTargetSelector { Radius = 2.5f, TargetLayer = ~0 }, Combine = ConditionTargetCombine.Any },
			};
			Gather[] gathers = { GatherOf(plain, method), GatherOf(conditional, method), GatherOf(nested, method) };

			int selected = 0, empty = 0, fromAnother = 0;
			for (int n = 0; n < 600; n++)
			{
				Harness.StubCharacter caster = StepACaster(new Vector3(Range(-9f, 9f), 0f, Range(-9f, 9f)));
				// From the caster, or from somebody it hit: who stands in the past, and so does the selection's centre.
				GameObject context = n % 3 == 0 ? characters[random.Next(characters.Count)].gameObject : caster.Transform.gameObject;
				var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks));
				var answers = new List<List<GameObject>>();
				var stood = new List<Vector3>();
				foreach (CharacterPositionHistory character in characters)
				{
					stood.Add(character.transform.position);
				}
				InBoth(target, caster, context, () =>
				{
					var results = new List<GameObject>();
					gathers[n % gathers.Length](new EventData(null, context), context, results);
					answers.Add(results);
				});
				Assert.AreEqual(2, answers.Count);
				CollectionAssert.AreEqual(answers[1], answers[0], $"Selection {n}: who, and in what order.");
				for (int i = 0; i < characters.Count; i++)
				{
					Assert.IsFalse(characters[i].IsRewound, $"Selection {n}: everybody was put back.");
					Assert.Less((characters[i].transform.position - stood[i]).magnitude, 1e-5f);
				}
				selected += answers[0].Count;
				empty += answers[0].Count == 0 ? 1 : 0;
				fromAnother += n % 3 == 0 && answers[0].Count > 0 ? 1 : 0;
			}
			Assert.Greater(selected, 100, "The run selected somebody.");
			Assert.Greater(fromAnother, 20, "From somebody in the past, too.");
		}

		[Test]
		public void TheActionsAreaAndRay_AreTheRewinds()
		{
			Crowd();
			const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
			MethodInfo area = typeof(LagCompensatedQuery).GetMethod("GatherNearest", Hidden);
			MethodInfo ray = typeof(LagCompensatedQuery).GetMethod("GatherAlongRay", Hidden);
			Assert.IsNotNull(area);
			Assert.IsNotNull(ray);
			PhysicsScene physics = live.GetPhysicsScene();
			int compared = 0;
			for (int n = 0; n < 2000; n++)
			{
				Harness.StubCharacter caster = StepACaster(new Vector3(Range(-9f, 9f), 0f, Range(-9f, 9f)));
				var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks));
				var from = new Vector3(Range(-9f, 9f), Range(0.2f, 1.6f), Range(-9f, 9f));
				Vector3 direction = Quaternion.Euler(Range(-8f, 8f), Range(0f, 360f), 0f) * Vector3.forward;
				float size = Range(1f, 5f);
				int cap = random.Next(6);
				var answers = new List<List<LagCompensatedQuery.CompensatedHit>>();
				InBoth(target, caster, null, () =>
				{
					var results = new List<LagCompensatedQuery.CompensatedHit>();
					if (n % 2 == 0)
					{
						area.Invoke(null, new object[] { live, physics, from, size, (LayerMask)~0, cap, false, results, null });
					}
					else
					{
						ray.Invoke(null, new object[] { live, physics, from, direction, size * 3f, (LayerMask)~0, cap, false, results, null, target, null });
					}
					answers.Add(results);
				});
				string what = $"{(n % 2 == 0 ? "Area" : "Ray")} {n}";
				Assert.AreEqual(answers[1].Count, answers[0].Count, $"{what}: hits.");
				for (int i = 0; i < answers[0].Count; i++)
				{
					LagCompensatedQuery.CompensatedHit expected = answers[1][i], hit = answers[0][i];
					Assert.AreSame(expected.Collider, hit.Collider, $"{what}, hit {i}: collider.");
					Assert.AreEqual(expected.Distance, hit.Distance, 1e-3f, $"{what}, hit {i}: distance.");
					Assert.Less((expected.Point - hit.Point).magnitude, 1e-2f, $"{what}, hit {i}: point.");
					Assert.Less((expected.LocalPoint - hit.LocalPoint).magnitude, 1e-2f, $"{what}, hit {i}: point in the body's space.");
					Assert.Less((expected.Normal - hit.Normal).magnitude, 5e-2f, $"{what}, hit {i}: normal.");
					compared++;
				}
			}
			Assert.Greater(compared, 1000);
		}

		[Test]
		public void SightIsBlocked_ByWhoStoodThereThen()
		{
			Crowd();
			PhysicsScene physics = live.GetPhysicsScene();
			int blocked = 0, clear = 0;
			for (int n = 0; n < 1500; n++)
			{
				Harness.StubCharacter caster = StepACaster(new Vector3(Range(-9f, 9f), 0f, Range(-9f, 9f)));
				var from = new Vector3(Range(-9f, 9f), 1.4f, Range(-9f, 9f));
				Vector3 direction = Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.forward;
				float distance = Range(0.5f, 8f);
				var answers = new List<bool>();
				InBoth(new RewindTarget(FirstTick + (uint)random.Next(Ticks)), caster, null,
					() => answers.Add(RewoundBodies.IsBlocked(live, physics, from, direction, distance, ~0, QueryTriggerInteraction.Ignore)));
				Assert.AreEqual(answers[1], answers[0], $"Line {n}.");
				blocked += answers[0] ? 1 : 0;
				clear += answers[0] ? 0 : 1;
			}
			Assert.Greater(blocked, 100);
			Assert.Greater(clear, 100);
		}

		[Test]
		public void TheCaster_IsMetWhereItStandsNow()
		{
			CharacterPositionHistory body = AddCharacter(Vector3.zero, new Vector3(0.2f, 0f, 0f), false);
			Physics.SyncTransforms();
			var caster = new Harness.StubCharacter { Transform = body.transform };
			body.transform.position = new Vector3(0f, 0f, 5f);
			PhysicsScene physics = live.GetPhysicsScene();
			var hits = new Collider[8];
			using (RewoundBodies.OpenView(live, new RewindTarget(FirstTick), caster, body.gameObject))
			{
				Assert.AreEqual(0, RewoundBodies.OverlapSphere(live, physics, Vector3.up, 0.5f, hits, ~0, QueryTriggerInteraction.Ignore), "Not where its collider still is.");
				Assert.AreEqual(1, RewoundBodies.OverlapSphere(live, physics, new Vector3(0f, 1f, 5f), 0.5f, hits, ~0, QueryTriggerInteraction.Ignore), "Where it stepped to.");
				Assert.AreSame(body.GetComponent<Collider>(), hits[0]);
				Assert.IsFalse(body.IsRewound, "And it is never posed in the past.");
			}
		}

		/// <summary>The selectors' buffers stop growing at a limit: an area with more in it than that is still the past.</summary>
		[Test]
		public void AnAreaWithMoreInItThanABufferHolds_IsStillThePast()
		{
			// One was at the origin then and is 40 m away now; the other the reverse.
			CharacterPositionHistory left = AddCharacter(new Vector3(40f, 0f, 0f), new Vector3(40f / Ticks, 0f, 0f), false);
			CharacterPositionHistory arrived = AddCharacter(Vector3.zero, new Vector3(0f, 0f, 40f / Ticks), false);
			for (int i = 0; i < TargetOrdering.MaximumQueryBufferSize * 3; i++)
			{
				InLive($"Pebble {i}", new Vector3(Range(-2f, 2f), Range(0f, 2f), Range(-2f, 2f)), Quaternion.identity).AddComponent<BoxCollider>().size = Vector3.one * 0.05f;
			}
			Physics.SyncTransforms();
			var hits = new Collider[TargetOrdering.MaximumQueryBufferSize];
			using (RewoundBodies.OpenView(live, new RewindTarget(FirstTick), null, null))
			{
				int count = RewoundBodies.OverlapSphere(live, live.GetPhysicsScene(), Vector3.up, 5f, hits, ~0, QueryTriggerInteraction.Ignore);
				Assert.AreEqual(hits.Length, count, "Full, so the caller says so.");
				Assert.GreaterOrEqual(Array.IndexOf(hits, left.GetComponent<Collider>()), 0, "Gone now, there then.");
				Assert.Less(Array.IndexOf(hits, arrived.GetComponent<Collider>()), 0, "There now, elsewhere then.");
			}
		}

		[Test]
		public void AViewInsideAView_SeesTheOuterOne_AndAThrowPutsEverybodyBack()
		{
			CharacterPositionHistory walker = AddCharacter(new Vector3(6f, 0f, 0f), new Vector3(0.4f, 0f, 0f), false);
			Physics.SyncTransforms();
			PhysicsScene physics = live.GetPhysicsScene();
			var hits = new Collider[8];
			Vector3 stands = walker.transform.position;
			Assert.Throws<InvalidOperationException>(() =>
			{
				using (RewoundBodies.OpenView(live, new RewindTarget(FirstTick), null, walker.gameObject))
				{
					Assert.Less(walker.transform.position.magnitude, 0.01f, "Its oldest record is at the origin.");
					using (RewoundBodies.OpenView(live, new RewindTarget(FirstTick + Ticks - 1), null, walker.gameObject))
					{
						Assert.AreEqual(1, RewoundBodies.OverlapSphere(live, physics, Vector3.up, 0.5f, hits, ~0, QueryTriggerInteraction.Ignore));
					}
					Assert.IsTrue(RewoundBodies.ViewOpen, "The inner one closed nothing.");
					using (LagCompensationRegistry.RewindScope rewind = LagCompensationRegistry.Rewind(live, new RewindTarget(FirstTick + 3u)))
					{
						Assert.IsFalse(rewind.Active, "A rewind inside a view is refused.");
					}
					throw new InvalidOperationException();
				}
			});
			Assert.IsFalse(RewoundBodies.ViewOpen);
			Assert.AreEqual(stands, walker.transform.position);
		}

		[Test]
		public void ACharacterNoStandInCanSpeakFor_IsRewoundWithEverybody()
		{
			CharacterPositionHistory walker = AddCharacter(new Vector3(6f, 0f, 0f), new Vector3(0.4f, 0f, 0f), false);
			var limb = new GameObject("Limb");
			limb.transform.SetParent(walker.transform, false);
			limb.AddComponent<SphereCollider>().radius = 0.3f;
			Physics.SyncTransforms();
			var hits = new Collider[8];
			using (RewoundBodies.OpenView(live, new RewindTarget(FirstTick), null, null))
			{
				Assert.IsFalse(RewoundBodies.ViewOpen);
				Assert.AreEqual(2, RewoundBodies.OverlapSphere(live, live.GetPhysicsScene(), Vector3.up * 0.3f, 1f, hits, ~0, QueryTriggerInteraction.Ignore), "Both its colliders, where it was.");
			}
			Assert.IsFalse(walker.IsRewound);
		}

		/// <summary>A cast with no range traces a ray of no length; it used to rewind the whole scene to hit nobody.</summary>
		[Test]
		public void ARayOfNoLength_MeetsNobodyInThePast_SoNothingIsRewoundForIt()
		{
			Crowd();
			PhysicsScene physics = live.GetPhysicsScene();
			for (int n = 0; n < 500; n++)
			{
				var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks));
				CharacterPositionHistory near = characters[random.Next(characters.Count)];
				Assert.IsTrue(near.TryResolve(target, out CharacterPositionHistory.Snapshot was));
				// Inside its body, and on the surface of it.
				Vector3 origin = was.Position + new Vector3(n % 2 == 0 ? 0f : near.GetComponent<CapsuleCollider>().radius * near.transform.localScale.x, 1f, 0f);
				using (LagCompensationRegistry.Rewind(live, target))
				{
					Assert.IsFalse(physics.Raycast(origin, Vector3.left, out _, 0f, ~0), $"Ray {n}, no length.");
					Assert.IsFalse(physics.Raycast(origin, Vector3.zero, out _, 5f, ~0), $"Ray {n}, no direction.");
				}
			}
			Assert.IsFalse(TargetController.HasLength(Vector3.forward, 0f));
			Assert.IsFalse(TargetController.HasLength(Vector3.zero, 5f));
			Assert.IsTrue(TargetController.HasLength(Vector3.forward, 0.01f));
			string code = SourceScanPins.ReadCode("Assets/FishMMO/Shared/Implementation/Entity/Target/TargetController.cs");
			StringAssert.Contains("if (HasLength(direction, distance) && base.IsServerInitialized", code);
		}

		/// <summary>A gather that asked the physics scene itself would be asking the present: only <see cref="RewoundBodies"/> shows the view.</summary>
		[Test]
		public void NoSelectorOrConditionAsksThePhysicsSceneItself()
		{
			foreach (string folder in new[] { "Assets/FishMMO/Shared/Implementation/Entity/ECA/Target", "Assets/FishMMO/Shared/Implementation/Entity/ECA/Conditions" })
			{
				foreach (string path in System.IO.Directory.GetFiles(folder, "*.cs", System.IO.SearchOption.AllDirectories))
				{
					string code = SourceScanPins.ReadCode(path.Replace('\\', '/'));
					Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(code, @"\b(physicsScene|Physics)\s*\.\s*(Overlap|Raycast|Linecast|SphereCast|CapsuleCast|BoxCast|Check)"),
						$"{path} queries physics past RewoundBodies.");
				}
			}
		}
	}
}
