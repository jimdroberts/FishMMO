using System.Collections.Generic;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine;
using static FishMMO.UnitTests.CopyProbes;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A projectile's step that places only the stand-ins its shape can meet (<see cref="RewoundBodies.SweepStandIns"/>) against the
	/// same step placing everybody near its past: the same hits, to the last bit; and the test before a sweep never passes over a
	/// step whose sweep would pose somebody in the past.
	/// </summary>
	public partial class RewoundSweepEquivalenceTests
	{
		private static bool Same(Vector3 a, Vector3 b) => a.x.Equals(b.x) && a.y.Equals(b.y) && a.z.Equals(b.z);

		private TerrainData MakeGround(Vector3 corner, float size)
		{
			const int resolution = 33;
			var data = new TerrainData { heightmapResolution = resolution };
			data.size = new Vector3(size, 3f, size);
			var heights = new float[resolution, resolution];
			for (int z = 0; z < resolution; z++)
			{
				for (int x = 0; x < resolution; x++)
				{
					// Low hills a projectile at body height grazes now and then.
					heights[z, x] = 0.2f + 0.15f * Mathf.Sin(x * 0.7f) * Mathf.Cos(z * 0.5f);
				}
			}
			data.SetHeights(0, 0, heights);
			GameObject ground = InLive("Ground", corner, Quaternion.identity);
			ground.AddComponent<TerrainCollider>().terrainData = data;
			return data;
		}

		/// <summary>
		/// The engine meets a capsule placed as a stand-in is, by any of the shapes a step sweeps, only where
		/// <see cref="RewoundWorld.SweepMayMeet"/> says it may: random poses, sizes and axes, every shape turned and scaled every way,
		/// moving steps and standing ones, close by and far off.
		/// </summary>
		[Test]
		public void SweepMayMeet_IsNeverFalseWhereTheEngineMeetsTheStandIn()
		{
			GameObject body = InLive("StandIn", Vector3.zero, Quaternion.identity);
			body.AddComponent<Rigidbody>().isKinematic = true;
			var capsule = body.AddComponent<CapsuleCollider>();
			PhysicsScene physics = live.GetPhysicsScene();
			var hits = new List<AbilitySweepHit>();
			int met = 0, refused = 0, standing = 0;
			var metByShape = new int[4];
			for (int n = 0; n < 12000; n++)
			{
				var position = new Vector3(Range(-3f, 3f), Range(-1f, 2f), Range(-3f, 3f));
				Quaternion rotation = Quaternion.Euler(Range(-30f, 30f), Range(0f, 360f), Range(-30f, 30f));
				var center = new Vector3(Range(-0.3f, 0.3f), Range(0f, 1.5f), Range(-0.3f, 0.3f));
				float radius = Range(0.1f, 0.8f), height = Range(0.1f, 3f);
				int direction = random.Next(3);
				capsule.center = center;
				capsule.radius = radius;
				capsule.height = height;
				capsule.direction = direction;
				body.transform.SetPositionAndRotation(position, rotation);

				int kind = n % 4;
				Collider shape = Shape(kind, out GameObject projectile);
				// Half of them aimed at the capsule, where the answer is close.
				Vector3 from = n % 2 == 0
					? position + new Vector3(Range(-2.5f, 2.5f), Range(-0.5f, 2.5f), Range(-2.5f, 2.5f))
					: new Vector3(Range(-8f, 8f), Range(-1f, 3f), Range(-8f, 8f));
				Vector3 aim = position + new Vector3(Range(-1f, 1f), Range(-0.5f, 2f), Range(-1f, 1f)) - from;
				Vector3 to = n % 6 == 0 ? from : from + aim.normalized * Range(0.0002f, n % 5 == 0 ? 10f : 4f);
				projectile.transform.position = to;
				Physics.SyncTransforms();

				AbilityObjectSweep.Sweep(physics, shape, projectile.transform, from, to, ~0, hits);
				bool engine = false;
				foreach (AbilitySweepHit hit in hits)
				{
					engine |= ReferenceEquals(hit.Collider, capsule);
				}
				Transform t = projectile.transform;
				Vector3 offset = AbilityObjectSweep.CenterOffset(shape, t);
				bool mayMeet = RewoundWorld.SweepMayMeet(position, rotation, center, radius, height, direction, from + offset, to + offset,
					AbilityObjectSweep.ShapeReach(shape, t));
				if (engine)
				{
					met++;
					metByShape[kind]++;
					standing += from == to ? 1 : 0;
					Assert.IsTrue(mayMeet, $"Case {n} (shape {kind}): the engine met a stand-in the test left out.");
				}
				else if (!mayMeet)
				{
					refused++;
				}
				Object.DestroyImmediate(projectile);
			}
			Assert.Greater(met, 800, "Enough steps met the stand-in.");
			Assert.Greater(refused, 3000, "Enough were left out.");
			Assert.Greater(standing, 50, "Steps standing still met it too.");
			for (int kind = 0; kind < metByShape.Length; kind++)
			{
				Assert.Greater(metByShape[kind], 50, $"shape {kind} met it often enough");
			}
		}

		/// <summary>
		/// Crowds and open fields, every shape, moving and standing, with and without a caster who stepped this tick; scenery of
		/// boxes, spheres, open meshes, hilly ground and triggers; shapes big enough to fill the query buffers. Between one step
		/// and the next somebody is moved, resized or taken away, as an earlier object's hit does. The step is answered placing
		/// every stand-in, only those it can meet, and checking: the same colliders, points, normals, distances and points in the
		/// body's space, in the same order, to the last bit.
		/// </summary>
		[Test]
		public void EveryStep_HitsTheSame_WhicheverStandInsArePlaced()
		{
			TerrainData ground = null;
			SweepStandInMode was = RewoundBodies.SweepStandIns;
			int characterHits = 0, sceneryHits = 0, standInsSkipped = 0, standInsNone = 0, crowded = 0;
			var everyone = new List<AbilitySweepHit>();
			var meetOnly = new List<AbilitySweepHit>();
			var checking = new List<AbilitySweepHit>();
			try
			{
				for (int round = 0; round < 12; round++)
				{
					bool crowd = round % 2 == 0;
					float half = crowd ? 8f : 25f;
					LagCompensationRegistry.Clear();
					foreach (GameObject root in live.GetRootGameObjects())
					{
						Object.DestroyImmediate(root);
					}
					if (ground != null)
					{
						Object.DestroyImmediate(ground);
					}
					characters.Clear();
					ground = MakeGround(new Vector3(-half, -0.6f, -half), half * 2f);
					for (int i = 0; i < (crowd ? 70 : 40); i++)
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
					for (int i = 0; i < 6; i++)
					{
						// Triggers: no query of a step finds them, whichever stand-ins are placed.
						GameObject trigger = InLive($"Trigger {i}", new Vector3(Range(-half, half), 1f, Range(-half, half)), Quaternion.identity);
						var box = trigger.AddComponent<BoxCollider>();
						box.size = new Vector3(Range(1f, 4f), 2f, Range(1f, 4f));
						box.isTrigger = true;
					}
					Physics.SyncTransforms();
					PhysicsScene physics = live.GetPhysicsScene();

					for (int n = 0; n < 200; n++)
					{
						CharacterPositionHistory someone = characters[random.Next(characters.Count)];
						switch (random.Next(8))
						{
							case 0:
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
						}

						int kind = n % 4;
						Collider shape = Shape(kind, out GameObject projectile);
						bool big = n % 9 == 4 && kind == 2;
						if (big)
						{
							// Wide enough to take in most of a crowd: the buffers grow and are asked again.
							projectile.transform.localScale = Vector3.one * Range(6f, 10f);
						}
						Vector3 from = n % 2 == 0
							? new Vector3(Range(-half, half), Range(0f, 2.5f), Range(-half, half))
							: someone.transform.position + new Vector3(Range(-3f, 3f), Range(0f, 2.5f), Range(-3f, 3f));
						Vector3 to = n % 7 == 0 ? from : from + Quaternion.Euler(Range(-20f, 20f), Range(0f, 360f), 0f) * Vector3.forward * Range(0.00005f, n % 5 == 0 ? 10f : 1.5f);
						projectile.transform.position = to;

						CopyProbeCharacter caster = n % 3 == 0 ? null : characters[random.Next(characters.Count)].GetComponent<CopyProbeCharacter>();
						if (caster != null && n % 4 == 1)
						{
							// The caster stepped this tick, and fires from where it is.
							caster.transform.position += new Vector3(Range(-0.3f, 0.3f), 0f, Range(-0.3f, 0.3f));
							from = caster.transform.position + Vector3.up;
							to = from + caster.transform.forward * Range(0.3f, 1.5f);
							projectile.transform.position = to;
						}
						var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks), n % 3 == 0 ? Range(0f, 0.9f) : 0f);
						float rewindRadius = Range(2f, 10f);
						Vector3 middle = (from + to) * 0.5f;
						Transform t = projectile.transform;

						// In turn first and last, so each meets the stand-ins the other left behind.
						SweepStandInMode[] order = n % 2 == 0
							? new[] { SweepStandInMode.All, SweepStandInMode.MeetOnly, SweepStandInMode.Check }
							: new[] { SweepStandInMode.MeetOnly, SweepStandInMode.Check, SweepStandInMode.All };
						long checkedBefore = RewoundBodies.SweepStandInsChecked, wrongBefore = RewoundBodies.SweepStandInsWrong;
						int placedEveryone = 0, placedMeetOnly = 0;
						foreach (SweepStandInMode mode in order)
						{
							RewoundBodies.SweepStandIns = mode;
							List<AbilitySweepHit> into = mode == SweepStandInMode.All ? everyone : mode == SweepStandInMode.MeetOnly ? meetOnly : checking;
							long placementsBefore = RewoundBodies.Placements;
							Assert.IsTrue(AbilityObjectSweep.TrySweepRewound(live, physics, shape, t, from, to, ~0, target, caster, middle, rewindRadius, 0.2f, into, out int count),
								$"Round {round}, step {n}: not answered by stand-ins ({mode}).");
							Assert.AreEqual(into.Count, count);
							int placed = (int)(RewoundBodies.Placements - placementsBefore);
							if (mode == SweepStandInMode.All)
							{
								placedEveryone = placed;
							}
							else if (mode == SweepStandInMode.MeetOnly)
							{
								placedMeetOnly = placed;
							}
						}
						Assert.AreEqual(0L, RewoundBodies.SweepStandInsWrong - wrongBefore, $"Round {round}, step {n}: a stand-in left out was met.");
						Assert.AreEqual((long)(placedEveryone - placedMeetOnly), RewoundBodies.SweepStandInsChecked - checkedBefore, $"Round {round}, step {n}: checking notes those left out.");

						string what = $"Round {round}, step {n} (shape {kind}{(big ? ", big" : "")})";
						foreach (List<AbilitySweepHit> other in new[] { meetOnly, checking })
						{
							Assert.AreEqual(everyone.Count, other.Count, $"{what}: hits.");
							for (int i = 0; i < everyone.Count; i++)
							{
								AbilitySweepHit a = everyone[i], b = other[i];
								Assert.AreSame(a.Collider, b.Collider, $"{what}, hit {i}: collider.");
								Assert.IsTrue(a.Distance.Equals(b.Distance), $"{what}, hit {i}: distance {a.Distance:R} and {b.Distance:R}.");
								Assert.IsTrue(Same(a.Point, b.Point), $"{what}, hit {i}: point.");
								Assert.IsTrue(Same(a.Normal, b.Normal), $"{what}, hit {i}: normal.");
								Assert.IsTrue(Same(a.LocalPoint, b.LocalPoint), $"{what}, hit {i}: point in the body's space.");
							}
						}
						foreach (AbilitySweepHit hit in everyone)
						{
							if (hit.Collider.GetComponent<CharacterPositionHistory>() != null)
							{
								characterHits++;
							}
							else
							{
								sceneryHits++;
							}
						}
						standInsSkipped += placedEveryone - placedMeetOnly;
						standInsNone += placedEveryone > 0 && placedMeetOnly == 0 ? 1 : 0;
						crowded += everyone.Count > 8 ? 1 : 0;
						Object.DestroyImmediate(projectile);
					}
				}
			}
			finally
			{
				RewoundBodies.SweepStandIns = was;
				if (ground != null)
				{
					Object.DestroyImmediate(ground);
				}
			}
			// The run compared something: characters and scenery hit, stand-ins left out, steps left with none, big hit sets.
			Assert.Greater(characterHits, 200);
			Assert.Greater(sceneryHits, 100);
			Assert.Greater(standInsSkipped, 500);
			Assert.Greater(standInsNone, 100);
			Assert.Greater(crowded, 5);
		}

		/// <summary>Whether every recorded body can be stood in for is asked of each body, whenever it is first asked in a pass.</summary>
		[Test]
		public void EveryBodyStandsIn_AsksEveryBodyRecorded()
		{
			AddCharacter(Vector3.zero, Vector3.zero, false);
			CharacterPositionHistory trigger = AddCharacter(new Vector3(3f, 0f, 0f), Vector3.zero, true);
			LagCompensationRegistry.RecordedGrid grid = LagCompensationRegistry.GridFor(live.handle);
			grid.EnsureReaches();
			Assert.IsTrue(grid.EveryBodyStandsIn);
			trigger.GetComponent<CapsuleCollider>().isTrigger = true;
			// A new pass: somebody else recorded.
			AddCharacter(new Vector3(-3f, 0f, 0f), Vector3.zero, false);
			Assert.IsFalse(grid.EveryBodyStandsIn, "a trigger body cannot be stood in for");
			trigger.GetComponent<CapsuleCollider>().isTrigger = false;
			CharacterPositionHistory limbed = AddCharacter(new Vector3(0f, 0f, 3f), Vector3.zero, false);
			var limb = new GameObject("Limb");
			limb.transform.SetParent(limbed.transform, false);
			limb.AddComponent<SphereCollider>();
			Assert.IsFalse(grid.EveryBodyStandsIn, "nor a body of more than one collider");
			Object.DestroyImmediate(limbed.gameObject);
			AddCharacter(new Vector3(0f, 0f, -3f), Vector3.zero, false);
			Assert.IsTrue(grid.EveryBodyStandsIn, "one that is gone is not asked");
		}

		/// <summary>A step left alone places everybody near its past, as always: the switch is off unless turned on.</summary>
		[Test]
		public void StandInsAreAllPlaced_UnlessTurnedOn()
		{
			Assert.AreEqual(SweepStandInMode.All, RewoundBodies.SweepStandIns);
			CharacterPositionHistory aside = AddCharacter(new Vector3(2.5f, 0f, 0f), Vector3.zero, false);
			var body = aside.GetComponent<CapsuleCollider>();
			body.radius = 0.5f;
			body.height = 2f;
			body.center = Vector3.up;
			aside.ForgetBodyReach();
			Physics.SyncTransforms();
			GameObject projectile = InLive("Projectile", Vector3.zero, Quaternion.identity);
			var shape = projectile.AddComponent<SphereCollider>();
			shape.radius = 0.25f;
			Vector3 from = new Vector3(0f, 1f, -1f), to = new Vector3(0f, 1f, 1f);
			projectile.transform.position = to;
			var hits = new List<AbilitySweepHit>();
			Assert.IsTrue(StandIns(live, shape, projectile.transform, from, to, new RewindTarget(FirstTick), 6f, hits));
			Assert.AreEqual(1, RewoundBodies.Count, "the one near the step's past is stood in for");
			Assert.AreEqual(0, hits.Count);
			try
			{
				RewoundBodies.SweepStandIns = SweepStandInMode.MeetOnly;
				Assert.IsTrue(StandIns(live, shape, projectile.transform, from, to, new RewindTarget(FirstTick), 6f, hits));
				Assert.AreEqual(0, RewoundBodies.Count, "one the shape cannot meet is not");
				Assert.IsTrue(RewoundBodies.IsRewoundAway(aside.GetComponent<Collider>()), "and is still taken out of the live scene");
			}
			finally
			{
				RewoundBodies.SweepStandIns = SweepStandInMode.All;
			}
		}

		/// <summary>
		/// A body already hit whose past the step crosses: its hit counts for nothing, but the sweep poses it in the past and puts
		/// it back, so the test before the sweep does not pass the step over.
		/// </summary>
		[Test]
		public void ABodyAlreadyHit_WhoseStandInTheStepMeets_IsNotPassedOver()
		{
			// It walked from (-3, 0, 0) to where it stands now; the step crosses where it was at the first tick.
			CharacterPositionHistory walker = AddCharacter(new Vector3(3f, 0f, 0f), new Vector3(0.4f, 0f, 0f), false);
			var capsule = walker.GetComponent<CapsuleCollider>();
			capsule.radius = 0.5f;
			capsule.height = 2f;
			capsule.center = Vector3.up;
			walker.ForgetBodyReach();
			Physics.SyncTransforms();
			GameObject go = InLive("Projectile", Vector3.zero, Quaternion.identity);
			var sphere = go.AddComponent<SphereCollider>();
			sphere.radius = 0.25f;
			Vector3 from = new Vector3(-3f, 1f, -1f), to = new Vector3(-3f, 1f, 1f);
			go.transform.position = to;
			PhysicsScene physics = live.GetPhysicsScene();
			var spent = new HashSet<GameObject> { walker.gameObject };
			var target = new RewindTarget(FirstTick);
			Vector3 stands = walker.transform.position;

			Assert.IsFalse(AbilityObjectSweep.TouchesNothing(live, physics, sphere, go.transform, from, to, ~0, null, true, target, (from + to) * 0.5f, 8f, spent, false),
				"its past is crossed: the sweep is run");
			walker.transform.hasChanged = false;
			var hits = new List<AbilitySweepHit>();
			Assert.IsTrue(AbilityObjectSweep.TrySweepRewound(live, physics, sphere, go.transform, from, to, ~0, target, null, (from + to) * 0.5f, 8f, 0.2f, hits, out _));
			Assert.AreEqual(1, hits.Count);
			Assert.AreSame(capsule, hits[0].Collider);
			Assert.IsFalse(AbilityObjectSweep.AnyCounts(hits, null, spent, false), "the hit counts for nothing");
			Assert.IsTrue(walker.transform.hasChanged, "but the sweep posed it in the past and back");
			Assert.AreEqual(stands, walker.transform.position);
		}

		/// <summary>
		/// The same crowds and steps as <see cref="NoStepWhoseSweepHitsSomething_IsPassedOver"/>, with bodies already hit near the
		/// steps: whenever the sweep poses anybody in the past and back, the test before it did not pass the step over.
		/// </summary>
		[Test]
		public void NoStepThatPosesAnybody_IsPassedOver()
		{
			int posedSpentOnly = 0, passed = 0;
			var hits = new List<AbilitySweepHit>();
			for (int round = 0; round < 8; round++)
			{
				LagCompensationRegistry.Clear();
				foreach (GameObject root in live.GetRootGameObjects())
				{
					Object.DestroyImmediate(root);
				}
				characters.Clear();
				for (int i = 0; i < 50; i++)
				{
					var step = new Vector3(Range(-0.4f, 0.4f), Range(-0.05f, 0.05f), Range(-0.4f, 0.4f));
					CharacterPositionHistory character = AddCharacter(new Vector3(Range(-10f, 10f), Range(-0.5f, 0.5f), Range(-10f, 10f)), step, i % 2 == 0);
					character.gameObject.AddComponent<CopyProbeCharacter>();
				}
				Physics.SyncTransforms();
				PhysicsScene physics = live.GetPhysicsScene();
				for (int n = 0; n < 300; n++)
				{
					CharacterPositionHistory someone = characters[random.Next(characters.Count)];
					Collider shape = Shape(n % 4, out GameObject projectile);
					var target = new RewindTarget(FirstTick + (uint)random.Next(Ticks));
					// Through where somebody was at the moment the step is seen in, mostly.
					Assert.IsTrue(someone.TryResolve(target, out CharacterPositionHistory.Snapshot then));
					Vector3 from = n % 4 == 0
						? new Vector3(Range(-10f, 10f), Range(0f, 2.5f), Range(-10f, 10f))
						: then.Position + new Vector3(Range(-1f, 1f), Range(0.3f, 2f), Range(-1f, 1f));
					Vector3 to = n % 7 == 0 ? from : from + Quaternion.Euler(Range(-20f, 20f), Range(0f, 360f), 0f) * Vector3.forward * Range(0.2f, 2f);
					projectile.transform.position = to;
					CopyProbeCharacter caster = n % 3 == 0 ? null : characters[random.Next(characters.Count)].GetComponent<CopyProbeCharacter>();
					// Everybody near is already hit, now and then: then nothing the sweep finds counts.
					var spent = new HashSet<GameObject>();
					if (n % 2 == 0)
					{
						foreach (CharacterPositionHistory character in characters)
						{
							if ((character.transform.position - from).sqrMagnitude < 100f)
							{
								spent.Add(character.gameObject);
							}
						}
					}
					Vector3 middle = (from + to) * 0.5f;
					Transform t = projectile.transform;
					bool nothing = AbilityObjectSweep.TouchesNothing(live, physics, shape, t, from, to, ~0, caster, true, target, middle, 8f, spent, false);
					foreach (CharacterPositionHistory character in characters)
					{
						character.transform.hasChanged = false;
					}
					Assert.IsTrue(AbilityObjectSweep.TrySweepRewound(live, physics, shape, t, from, to, ~0, target, caster, middle, 8f, 0.2f, hits, out _));
					bool posed = false;
					foreach (CharacterPositionHistory character in characters)
					{
						posed |= character.transform.hasChanged;
					}
					Assert.IsFalse(nothing && posed, $"Round {round}, step {n}: passed over, and its sweep posed somebody.");
					passed += nothing ? 1 : 0;
					posedSpentOnly += posed && !AbilityObjectSweep.AnyCounts(hits, caster, spent, false) ? 1 : 0;
					Object.DestroyImmediate(projectile);
				}
			}
			// The steps the test used to pass over (all they meet is already hit, and they pose it), and steps still passed over.
			Assert.Greater(posedSpentOnly, 50);
			Assert.Greater(passed, 50);
		}
	}
}
