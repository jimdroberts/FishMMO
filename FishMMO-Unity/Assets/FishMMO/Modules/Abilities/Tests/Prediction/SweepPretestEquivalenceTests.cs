using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using static FishMMO.UnitTests.CopyProbes;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The test before a sweep (<see cref="AbilityObjectSweep.Pretest"/>) against the sweep it can save: it never passes over a
	/// step whose sweep finds anything that counts, and it does pass over steps in the open.
	/// </summary>
	public partial class RewoundSweepEquivalenceTests
	{
		private const BindingFlags HiddenMember = BindingFlags.Instance | BindingFlags.NonPublic;

		private GameObject Scenery(int kind, Vector3 at)
		{
			GameObject go = InLive($"Scenery {kind}", at, Quaternion.Euler(Range(0f, 360f), Range(0f, 360f), 0f));
			switch (kind)
			{
				case 0:
					go.AddComponent<BoxCollider>().size = new Vector3(Range(0.5f, 3f), Range(0.5f, 3f), 0.3f);
					break;
				case 1:
					go.AddComponent<SphereCollider>().radius = Range(0.2f, 1.2f);
					break;
				default:
					// Open on one side and without thickness, as ground and walls built of triangles are.
					var mesh = new Mesh
					{
						vertices = new[] { new Vector3(-2f, 0f, -2f), new Vector3(2f, 0f, -2f), new Vector3(2f, 0f, 2f), new Vector3(-2f, 0f, 2f) },
						triangles = new[] { 0, 2, 1, 0, 3, 2 },
					};
					go.AddComponent<MeshCollider>().sharedMesh = mesh;
					break;
			}
			return go;
		}

		/// <summary>
		/// Crowds and near-empty fields; every shape; moving and standing; seen in the past and in the present; with and without a
		/// caster, bodies already hit, and objects that pass through scenery. Between one step and the next somebody is moved,
		/// resized or taken away, as an earlier object's hit does.
		/// </summary>
		[Test]
		public void NoStepWhoseSweepHitsSomething_IsPassedOver()
		{
			int passed = 0, struck = 0, left = 0, passedPast = 0, passedInCrowd = 0, struckCharacters = 0;
			var hits = new List<AbilitySweepHit>();
			for (int round = 0; round < 24; round++)
			{
				bool crowd = round % 2 == 0;
				float half = crowd ? 10f : 30f;
				LagCompensationRegistry.Clear();
				foreach (GameObject root in live.GetRootGameObjects())
				{
					Object.DestroyImmediate(root);
				}
				characters.Clear();
				for (int i = 0; i < 50; i++)
				{
					var step = new Vector3(Range(-0.4f, 0.4f), Range(-0.05f, 0.05f), Range(-0.4f, 0.4f));
					CharacterPositionHistory character = AddCharacter(new Vector3(Range(-half, half), Range(-0.5f, 0.5f), Range(-half, half)), step, i % 2 == 0, i % 5 == 0 ? 1.4f : 1f);
					if (i % 6 != 0)
					{
						character.gameObject.AddComponent<CopyProbeCharacter>();
					}
				}
				var scenery = new List<GameObject>();
				for (int i = 0; i < 15; i++)
				{
					scenery.Add(Scenery(i % 3, new Vector3(Range(-half, half), Range(0f, 2f), Range(-half, half))));
				}
				Physics.SyncTransforms();
				PhysicsScene physics = live.GetPhysicsScene();

				for (int n = 0; n < 250; n++)
				{
					CharacterPositionHistory someone = characters[random.Next(characters.Count)];
					switch (random.Next(8))
					{
						case 0:
							// Knocked back or teleported: its collider follows at once, or only at the next sync.
							someone.transform.position += new Vector3(Range(-3f, 3f), 0f, Range(-3f, 3f));
							if (n % 2 == 0)
							{
								Physics.SyncTransforms();
							}
							break;
						case 1:
							var body = someone.GetComponent<CapsuleCollider>();
							body.height = Range(1f, 2.4f);
							body.radius = Range(0.25f, 0.6f);
							body.center = new Vector3(0f, body.height * 0.5f, 0f);
							someone.ForgetBodyReach();
							break;
						case 2:
							someone.GetComponent<CapsuleCollider>().enabled = random.Next(3) != 0;
							break;
						case 3:
							scenery[random.Next(scenery.Count)].transform.position = new Vector3(Range(-half, half), Range(0f, 2f), Range(-half, half));
							break;
					}

					Collider shape = Shape(n % 4, out GameObject projectile);
					// Half of them close by somebody, where the answer is hard.
					Vector3 from = n % 2 == 0
						? new Vector3(Range(-half, half), Range(0f, 2.5f), Range(-half, half))
						: someone.transform.position + new Vector3(Range(-4f, 4f), Range(0f, 2.5f), Range(-4f, 4f));
					Vector3 to = n % 7 == 0 ? from : from + Quaternion.Euler(Range(-20f, 20f), Range(0f, 360f), 0f) * Vector3.forward * Range(0.00005f, n % 5 == 0 ? 12f : 1.2f);
					projectile.transform.position = to;

					CopyProbeCharacter caster = n % 3 == 0 ? null : characters[random.Next(characters.Count)].GetComponent<CopyProbeCharacter>();
					if (caster != null && n % 4 == 1)
					{
						// The caster stepped this tick, and fires from where it is.
						from = caster.transform.position + Vector3.up;
						to = from + (to - projectile.transform.position) + caster.transform.forward * 0.8f;
						projectile.transform.position = to;
					}
					HashSet<GameObject> spent = null;
					if (n % 3 == 1)
					{
						spent = new HashSet<GameObject> { someone.gameObject, scenery[random.Next(scenery.Count)] };
					}
					bool charactersOnly = n % 5 == 2, past = n % 3 != 2;
					var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks));
					const float rewindRadius = 8f;
					Vector3 middle = (from + to) * 0.5f;
					Transform t = projectile.transform;

					bool nothing = AbilityObjectSweep.TouchesNothing(live, physics, shape, t, from, to, ~0, caster, past, target, middle, rewindRadius, spent, charactersOnly);
					if (past)
					{
						Assert.IsTrue(AbilityObjectSweep.TrySweepRewound(live, physics, shape, t, from, to, ~0, target, caster, middle, rewindRadius, 0.2f, hits, out _));
					}
					else
					{
						AbilityObjectSweep.Sweep(physics, shape, t, from, to, ~0, hits);
					}
					bool counts = AbilityObjectSweep.AnyCounts(hits, caster, spent, charactersOnly);
					Assert.IsFalse(nothing && counts, $"Round {round}, step {n} (shape {n % 4}, {(past ? "past" : "present")}): passed over, and it hits {(hits.Count > 0 ? hits[0].Collider.name : "nothing")}.");

					if (nothing)
					{
						passed++;
						passedPast += past ? 1 : 0;
						passedInCrowd += crowd ? 1 : 0;
					}
					else if (counts)
					{
						struck++;
						struckCharacters += hits.Any(hit => hit.Collider.GetComponent<CharacterPositionHistory>() != null) ? 1 : 0;
					}
					else
					{
						left++;
					}
					Object.DestroyImmediate(projectile);
				}
			}
			// The run compared something: steps passed over in the past and among people, steps that hit, and doubtful ones swept.
			Assert.Greater(passed, 1000);
			Assert.Greater(passedPast, 500);
			Assert.Greater(passedInCrowd, 200);
			Assert.Greater(struck, 500);
			Assert.Greater(struckCharacters, 300);
			Assert.Greater(left, 20);
		}

		/// <summary>The rule <see cref="AbilityObjectSweep.AnyCounts"/> checks by is the one hits are dispatched by.</summary>
		[Test]
		public void WhatCounts_IsWhatAHitIsSpentOn()
		{
			MethodInfo dispatch = typeof(AbilityObject).GetMethod("DispatchSweptHit", HiddenMember);
			FieldInfo spentField = typeof(AbilityObject).GetField("hitTargets", HiddenMember);
			CopyProbeCharacter caster = AddCharacter(Vector3.zero, Vector3.zero, true).gameObject.AddComponent<CopyProbeCharacter>();
			CopyProbeCharacter other = AddCharacter(new Vector3(3f, 0f, 0f), Vector3.zero, true).gameObject.AddComponent<CopyProbeCharacter>();
			GameObject wall = Scenery(0, new Vector3(6f, 0f, 0f));
			int counted = 0;
			foreach (Collider struck in new[] { caster.GetComponent<Collider>(), other.GetComponent<Collider>(), wall.GetComponent<Collider>() })
			{
				foreach (bool charactersOnly in new[] { false, true })
				{
					foreach (bool already in new[] { false, true })
					{
						GameObject go = InLive("Object", Vector3.zero, Quaternion.identity);
						AbilityObject o = go.AddComponent<AbilityObject>();
						o.HitCount = 5;
						o.Caster = caster;
						o.StrikesCharactersOnly = charactersOnly;
						typeof(AbilityObject).GetField("isServer", HiddenMember).SetValue(o, true);
						var spent = already ? new HashSet<GameObject> { struck.gameObject } : null;
						spentField.SetValue(o, spent);
						var hit = new AbilitySweepHit(struck, Vector3.zero, Vector3.up, 1f, new Vector3(0f, 0f, -1000f));
						bool counts = AbilityObjectSweep.AnyCounts(new List<AbilitySweepHit> { hit }, caster, spent, charactersOnly);
						dispatch.Invoke(o, new object[] { hit });
						Assert.AreEqual(counts, o.HitCount < 5, $"{struck.name}, characters only {charactersOnly}, already hit {already}");
						counted += counts ? 1 : 0;
						Object.DestroyImmediate(go);
					}
				}
			}
			Assert.AreEqual(3, counted, "the other character either way, the wall for an object that strikes scenery");
		}

		[Test]
		public void ABodyTouched_IsNeverPassedOver_AndOneOutOfReachIs()
		{
			CharacterPositionHistory stands = AddCharacter(new Vector3(0f, 0f, 0f), Vector3.zero, false);
			var body = stands.GetComponent<CapsuleCollider>();
			body.radius = 0.5f;
			body.height = 2f;
			body.center = Vector3.up;
			stands.ForgetBodyReach();
			// It stands far off now, so only its past is near.
			stands.transform.position = new Vector3(15f, 0f, 0f);
			Physics.SyncTransforms();
			GameObject go = InLive("Projectile", Vector3.zero, Quaternion.identity);
			var sphere = go.AddComponent<SphereCollider>();
			sphere.radius = 0.25f;
			PhysicsScene physics = live.GetPhysicsScene();
			bool Passed(float aside)
			{
				Vector3 from = new Vector3(0.75f + aside, 1f, -0.5f), to = new Vector3(0.75f + aside, 1f, 0.5f);
				go.transform.position = to;
				return AbilityObjectSweep.TouchesNothing(live, physics, sphere, go.transform, from, to, ~0, null, true, new RewindTarget(FirstTick), (from + to) * 0.5f, 8f, null, false);
			}
			Assert.IsFalse(Passed(-0.2f));
			Assert.IsFalse(Passed(0f), "just touching");
			Assert.IsFalse(Passed(0.02f), "a doubtful distance is swept");
			Assert.IsTrue(Passed(0.1f));
			// Out of everybody's way where it stands now: it was not there yet.
			Vector3 now = stands.transform.position + Vector3.up;
			go.transform.position = now;
			Assert.IsTrue(AbilityObjectSweep.TouchesNothing(live, physics, sphere, go.transform, now, now, ~0, null, true, new RewindTarget(FirstTick), now, 8f, null, false));
			Assert.IsFalse(AbilityObjectSweep.TouchesNothing(live, physics, sphere, go.transform, now, now, ~0, null, false, default, default, 0f, null, false), "in the present it is there");
		}

		/// <summary>A step that would fall back on a rewind is always swept: the rewind's sync is something the rest of the tick sees.</summary>
		[Test]
		public void AStepTheStandInsCannotAnswer_IsNeverPassedOver()
		{
			AddCharacter(new Vector3(1f, 0f, 0f), new Vector3(0.2f, 0f, 0f), false);
			Physics.SyncTransforms();
			Collider shape = Shape(0, out GameObject projectile);
			var away = new Vector3(0f, 1f, 60f);
			projectile.transform.position = away;
			bool Passed() => AbilityObjectSweep.TouchesNothing(live, live.GetPhysicsScene(), shape, projectile.transform, away, away, ~0, null, true, new RewindTarget(FirstTick), away, 2f, null, false);
			Assert.IsTrue(Passed(), "nobody near");
			RewoundBodies.Enabled = false;
			Assert.IsFalse(Passed(), "stand-ins off");
			RewoundBodies.Enabled = true;
			using (LagCompensationRegistry.Rewind(live, new RewindTarget(FirstTick)))
			{
				Assert.IsFalse(Passed(), "inside a rewind");
			}
			using (RewoundBodies.OpenView(live, new RewindTarget(FirstTick), null, null))
			{
				Assert.IsFalse(Passed(), "inside a view");
			}
			Assert.IsTrue(Passed(), "and after both");
			Assert.IsFalse(AbilityObjectSweep.TouchesNothing(live, live.GetPhysicsScene(), shape, projectile.transform, away, new Vector3(float.NaN, 0f, 0f), ~0, null, true, new RewindTarget(FirstTick), away, 2f, null, false), "not a place");

			// Somebody no stand-in can speak for, however far from the step.
			var limb = new GameObject("Limb");
			limb.transform.SetParent(AddCharacter(new Vector3(-30f, 0f, 0f), Vector3.zero, false).transform, false);
			limb.AddComponent<SphereCollider>();
			Assert.IsFalse(Passed());
		}

		/// <summary>The distance the past is compared by, against the least of many pairs of points.</summary>
		[Test]
		public void SegmentDistance_IsTheLeastThereIs()
		{
			for (int n = 0; n < 4000; n++)
			{
				Vector3 Point(float span) => new Vector3(Range(-span, span), Range(-span, span), Range(-span, span));
				Vector3 a0 = Point(4f), b0 = Point(4f);
				Vector3 a1 = n % 9 == 0 ? a0 : a0 + Point(3f);
				Vector3 b1 = n % 11 == 0 ? b0 : n % 4 == 0 ? b0 + (a1 - a0) * Range(-2f, 2f) + Point(n % 8 == 0 ? 0f : 1e-4f) : b0 + Point(1f);
				float found = Mathf.Sqrt(RewoundWorld.SegmentDistanceSquared(a0, a1, b0, b1));
				float least = float.PositiveInfinity;
				const int parts = 40;
				for (int i = 0; i <= parts; i++)
				{
					// The nearest point of the other segment to each of many points of this one.
					Vector3 p = Vector3.Lerp(a0, a1, i / (float)parts);
					Vector3 along = b1 - b0;
					float length = along.sqrMagnitude;
					float t = length > 0f ? Mathf.Clamp01(Vector3.Dot(p - b0, along) / length) : 0f;
					least = Mathf.Min(least, (p - (b0 + along * t)).magnitude);
				}
				Assert.LessOrEqual(found, least + 0.005f, $"pair {n}: never farther than it is");
				Assert.GreaterOrEqual(found, least - (a1 - a0).magnitude / parts - 1e-3f, $"pair {n}: nor nearer");
			}
		}

		/// <summary>A body's capsule as plain numbers is the one its stand-in is given, whatever the body's size, scale and heading.</summary>
		[Test]
		public void TheCapsuleHeld_IsTheBodys()
		{
			for (int n = 0; n < 200; n++)
			{
				CharacterPositionHistory character = AddCharacter(new Vector3(Range(-5f, 5f), 0f, Range(-5f, 5f)), Vector3.zero, false, Range(0.6f, 1.8f));
				var body = character.GetComponent<CapsuleCollider>();
				body.direction = n % 3;
				body.center = new Vector3(Range(-0.3f, 0.3f), Range(0f, 1f), Range(-0.3f, 0.3f));
				character.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f);
				character.ForgetBodyReach();
				var pose = new CharacterPositionHistory.Snapshot(FirstTick, character.transform.position, character.transform.rotation);
				Assert.IsTrue(character.TryGetCapsuleAt(pose, out Vector3 end0, out Vector3 end1, out float radius));
				AbilityObjectSweep.ResolveCapsule(body, body.transform, body.transform.TransformPoint(body.center), out Vector3 point0, out Vector3 point1, out float expected);
				Assert.AreEqual(expected, radius, 1e-4f);
				Assert.Less(Mathf.Min((end0 - point0).magnitude + (end1 - point1).magnitude, (end0 - point1).magnitude + (end1 - point0).magnitude), 1e-3f, $"body {n}");
			}
		}

		/// <summary>The same flight through scenery with the test off, on and checking: the same things hit, in the same order.</summary>
		[Test]
		public void AFlight_HitsTheSame_WhateverTheSwitchSays()
		{
			// About the middle and at the height it flies, where it spends its time.
			for (int i = 0; i < 40; i++)
			{
				Scenery(i % 3, new Vector3(Range(-8f, 8f), Range(-0.5f, 1.5f), Range(-8f, 8f))).name = "Scenery " + i;
			}
			Physics.SyncTransforms();
			var path = new List<Vector3> { new Vector3(-20f, 1f, -20f) };
			for (int i = 0; i < 400; i++)
			{
				Vector3 last = path[path.Count - 1];
				// Back towards the middle when it strays; every so often it hangs still.
				Vector3 heading = Quaternion.Euler(Range(-10f, 10f), Range(0f, 360f), 0f) * Vector3.forward - last * 0.04f;
				path.Add(i % 9 == 0 ? last : last + heading * Range(0.2f, 1.5f));
			}
			MethodInfo resolve = typeof(AbilityObject).GetMethod("ResolveSweptHits", HiddenMember);
			Assert.AreEqual(AbilitySweepPretest.Off, AbilityObjectSweep.Pretest, "off unless turned on");
			var flights = new List<List<string>>();
			try
			{
				foreach (AbilitySweepPretest mode in new[] { AbilitySweepPretest.Off, AbilitySweepPretest.On, AbilitySweepPretest.Check })
				{
					AbilityObjectSweep.Pretest = mode;
					AbilityObject.PretestCounts(out long passedBefore, out long sweptBefore, out long wrongBefore);
					GameObject go = InLive("Flight", path[0], Quaternion.identity);
					var sphere = go.AddComponent<SphereCollider>();
					sphere.radius = 0.2f;
					AbilityObject o = go.AddComponent<AbilityObject>();
					o.HitCount = 1000;
					typeof(AbilityObject).GetField("isServer", HiddenMember).SetValue(o, true);
					typeof(AbilityObject).GetField("sweepShape", HiddenMember).SetValue(o, sphere);
					typeof(AbilityObject).GetField("lastSweepPosition", HiddenMember).SetValue(o, path[0]);
					var flight = new List<string>();
					for (int i = 1; i < path.Count; i++)
					{
						go.transform.position = path[i];
						int hitsBefore = o.HitCount;
						resolve.Invoke(o, null);
						if (o.HitCount != hitsBefore)
						{
							flight.Add($"{i}: {hitsBefore - o.HitCount}");
						}
					}
					var struck = (HashSet<GameObject>)typeof(AbilityObject).GetField("hitTargets", HiddenMember).GetValue(o);
					// Only ever added to, so it is walked in the order things were hit.
					flight.AddRange(struck.Select(thing => thing.name));
					flights.Add(flight);
					AbilityObject.PretestCounts(out long passed, out long swept, out long wrong);
					Assert.AreEqual(0, wrong - wrongBefore, mode.ToString());
					if (mode == AbilitySweepPretest.Off)
					{
						Assert.AreEqual(0, passed - passedBefore + swept - sweptBefore, "off: nothing is asked");
					}
					else
					{
						Assert.AreEqual(path.Count - 1, passed - passedBefore + swept - sweptBefore, mode.ToString());
						Assert.Greater(passed - passedBefore, 100, mode.ToString());
					}
					Object.DestroyImmediate(go);
				}
			}
			finally
			{
				AbilityObjectSweep.Pretest = AbilitySweepPretest.Off;
			}
			Assert.Greater(flights[0].Count, 6, "it hit something");
			CollectionAssert.AreEqual(flights[0], flights[1]);
			CollectionAssert.AreEqual(flights[0], flights[2]);
		}
	}
}
