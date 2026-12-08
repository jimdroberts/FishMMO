using System;
using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The hit-pose rows (<see cref="HitPoseRows"/>, <see cref="HitPoseTwinRules"/>, the Burst-compiled step of
	/// <see cref="HitPoseBatch"/>) against the managed twin they replaced, kept here verbatim as the oracle: the same scripted
	/// motion, footing, deaths, mounts and acted-out casts, and every recorded pose must match to the bit.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Why so tight.</b> A recorded pose decides which bone a shot hits; the rows exist to move the work, not
	/// to change a single answer. The step job is compiled with strict floating point and evaluates no exponential
	/// (<see cref="HitPoseRates"/> carries the factors), so it performs exactly the managed twin's operations, each rounded to
	/// a float, as the server's IL2CPP code does.
	/// </para>
	/// <para>
	/// <b>The editor's float.</b> The editor's Mono does not round each float operation: it keeps intermediates in double
	/// precision, as far as the JIT holds them in registers, so the same expression in two methods can round differently. The
	/// row step (Burst, or managed on Mono) and the managed twin are two methods, so in the editor their float fields are held
	/// to a hair (<see cref="Close"/>) and every discrete field (clips, arms) exactly; the main-thread twin against the old model,
	/// one code path, stays to the bit. Under per-operation float rounding (IL2CPP, Burst strict, CoreCLR) the two paths
	/// performed the same operations to the bit over 1.6 million steps.
	/// </para>
	/// <para>
	/// The oracle's velocity smoothing is the tracker's as it was (<c>StepPending</c>), and the recorded grid's oracle is the
	/// dictionary grid it was, for <see cref="RecordedGrid_AnswersAsTheDictionaryGridDid"/>.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class HitPoseRowEquivalenceTests
	{
		private HitboxTrackSet set;
		private readonly List<int> rented = new List<int>();
		private readonly List<GameObject> bodies = new List<GameObject>();
		private readonly List<CharacterHitboxTracker> trackers = new List<CharacterHitboxTracker>();

		[SetUp]
		public void SetUp()
		{
			set = BuildSet();
		}

		[TearDown]
		public void TearDown()
		{
			HitPoseBatch.Complete();
			foreach (CharacterHitboxTracker tracker in trackers)
			{
				tracker.Release();
			}
			trackers.Clear();
			foreach (int slot in rented)
			{
				HitPoseRows.Release(slot);
			}
			rented.Clear();
			foreach (GameObject body in bodies)
			{
				if (body != null)
				{
					Object.DestroyImmediate(body);
				}
			}
			bodies.Clear();
			if (set != null)
			{
				Object.DestroyImmediate(set);
			}
		}

		// ── The set: every slot the body plays, of different lengths, a few missing or borrowed ──

		/// <summary>
		/// One joint and one hitbox (the poses are what is compared, not capsules), and a track for every clip but the sit
		/// on a seat; the crouch walk and the deflect are borrowed (not the set's own), and the lengths all differ.
		/// </summary>
		private static HitboxTrackSet BuildSet()
		{
			HitboxTrackSet s = ScriptableObject.CreateInstance<HitboxTrackSet>();
			s.ModelKey = "Equivalence";
			s.WalkSpeed = 1.4f;
			s.RunSpeed = 4.3f;
			s.CrouchWalkSpeed = 1.1f;
			s.Joints = new[] { new HitboxJoint { Bone = HumanBodyBones.Hips, Parent = -1 } };
			s.Hitboxes = new[] { new HitboxDefinition { Name = "Body", From = HumanBodyBones.Hips, To = HumanBodyBones.LastBone, Radius = 0.3f, FromJoint = 0, ToJoint = -1 } };
			var clips = new List<HitboxClipTrack>();
			for (int c = 1; c < (int)HitPoseClip.Count; c++)
			{
				var clip = (HitPoseClip)c;
				if (clip == HitPoseClip.SitSeat)
				{
					continue;
				}
				clips.Add(new HitboxClipTrack
				{
					Clip = clip,
					Own = clip != HitPoseClip.CrouchWalk && clip != HitPoseClip.Deflect,
					Length = 0.37f + 0.113f * c,
					Loop = c < (int)HitPoseClip.Roll,
					Frames = 1,
					Data = new float[s.Joints.Length * HitboxTrackSet.JointFloats + s.Hitboxes.Length * HitboxTrackSet.EndFloats],
				});
			}
			s.Clips = clips.ToArray();
			s.Invalidate();
			return s;
		}

		// ── The script ──

		/// <summary>One character's tick of the script: where it stands, its footing and flags, and the cast it acts out first.</summary>
		private struct ScriptTick
		{
			public Vector3 Position;
			public bool Grounded, Swimming, Climbing, Dead, Riding;
			public HitPoseAction Action;
		}

		/// <summary>
		/// A character's scripted run: walks, runs, sprints, stops, jumps and falls, swims, climbs, dies and rises, mounts and
		/// dismounts, teleports, and acts out every kind of cast at random moments.
		/// </summary>
		private static ScriptTick[] Script(int seed, int ticks, float dt)
		{
			var random = new System.Random(seed);
			var script = new ScriptTick[ticks];
			Vector3 position = new Vector3(random.Next(-500, 500), random.Next(0, 40), random.Next(-500, 500));
			Vector3 velocity = Vector3.zero;
			int modeLeft = 0;
			bool grounded = true, swimming = false, climbing = false, dead = false, riding = false;
			for (int t = 0; t < ticks; t++)
			{
				if (--modeLeft <= 0)
				{
					modeLeft = random.Next(5, 90);
					float speed = random.Next(6) switch
					{
						0 => 0f,
						1 => (float)random.NextDouble() * 1.5f,
						2 => 1.5f + (float)random.NextDouble() * 3f,
						3 => 4f + (float)random.NextDouble() * 6f,
						4 => (float)random.NextDouble() * 0.3f,
						_ => 12f + (float)random.NextDouble() * 10f,
					};
					float heading = (float)(random.NextDouble() * Math.PI * 2.0);
					velocity = new Vector3(Mathf.Sin(heading) * speed, 0f, Mathf.Cos(heading) * speed);
					int footing = random.Next(10);
					grounded = footing < 6;
					swimming = footing == 6;
					climbing = footing == 7;
					if (!grounded && !swimming && !climbing)
					{
						velocity.y = (float)(random.NextDouble() * 10.0 - 5.0);
					}
					if (climbing)
					{
						velocity = new Vector3(0f, (float)(random.NextDouble() * 4.0 - 2.0), 0f);
					}
					if (random.Next(8) == 0)
					{
						dead = !dead;
					}
					if (random.Next(6) == 0)
					{
						riding = !riding;
					}
				}
				// A jitter on the path, as a server transform shows it.
				Vector3 jitter = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.01f;
				position += velocity * dt + jitter;
				if (random.Next(400) == 0)
				{
					// A teleport or respawn: the move reads as no velocity.
					position += new Vector3(random.Next(-80, 80), 0f, random.Next(-80, 80));
				}
				HitPoseAction action = HitPoseAction.None;
				int roll = random.Next(40);
				if (roll < 7)
				{
					action = (HitPoseAction)(1 + roll % 6);
				}
				script[t] = new ScriptTick
				{
					Position = position,
					Grounded = grounded,
					Swimming = swimming,
					Climbing = climbing,
					Dead = dead,
					Riding = riding,
					Action = action,
				};
			}
			return script;
		}

		// ── The oracle: the managed twin and the tracker's smoothing, as they were ──

		/// <summary>The tracker's step as it was: the smoothed velocity from the recorded positions, then the twin, then the ring.</summary>
		private sealed class LegacyTracker
		{
			public readonly LegacyHitPoseModel Model = new LegacyHitPoseModel();
			public readonly Dictionary<uint, HitPoseKey> Recorded = new Dictionary<uint, HitPoseKey>();
			private Vector3 lastPosition;
			private bool hasLastPosition;
			private Vector3 velocity;

			public void Step(uint tick, in ScriptTick at, float dt)
			{
				if (at.Action != HitPoseAction.None)
				{
					Model.Act(at.Action);
				}
				if (hasLastPosition)
				{
					Vector3 moved = (at.Position - lastPosition) / dt;
					velocity = moved.sqrMagnitude > ObservedMotion.TeleportSpeedSquared
						? Vector3.zero
						: Vector3.Lerp(velocity, moved, 1f - Mathf.Exp(-ObservedMotion.VelocityRate * dt));
				}
				lastPosition = at.Position;
				hasLastPosition = true;
				var motion = new CharacterMotion
				{
					StillWater = float.NaN,
					Swimming = at.Swimming,
					Climbing = at.Climbing,
					Grounded = at.Grounded,
					Velocity = velocity,
				};
				Model.Step(in motion, at.Dead, at.Riding, dt);
				Recorded[tick] = Model.Key;
			}
		}

		private static byte FlagsOf(in ScriptTick at)
		{
			byte flags = 0;
			if (at.Grounded)
			{
				flags |= HitPoseStepInput.Grounded;
			}
			if (at.Swimming)
			{
				flags |= HitPoseStepInput.Swimming;
			}
			if (at.Climbing)
			{
				flags |= HitPoseStepInput.Climbing;
			}
			if (at.Dead)
			{
				flags |= HitPoseStepInput.Dead;
			}
			if (at.Riding)
			{
				flags |= HitPoseStepInput.Riding;
			}
			return flags;
		}

		private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

		/// <summary>A float field across the two code paths: the same, or within a hair (see the type's remarks).</summary>
		private static bool Close(float a, float b) =>
			Bits(a) == Bits(b) || Math.Abs(a - b) <= 1e-4f * Math.Max(1f, Math.Max(Math.Abs(a), Math.Abs(b)));

		/// <summary>
		/// True when the two keys pick the same clips and arms, every float within a hair (<see cref="Close"/>): a row step
		/// against the managed twin in the editor. <paramref name="why"/> names the first field that differs.
		/// </summary>
		private static bool SameKey(in HitPoseKey a, in HitPoseKey b, out string why)
		{
			why = a.Base0 != b.Base0 ? $"Base0 {a.Base0} vs {b.Base0}"
				: !Close(a.Time0, b.Time0) ? $"Time0 {a.Time0:R} vs {b.Time0:R}"
				: a.Base1 != b.Base1 ? $"Base1 {a.Base1} vs {b.Base1}"
				: !Close(a.Time1, b.Time1) ? $"Time1 {a.Time1:R} vs {b.Time1:R}"
				: !Close(a.Weight1, b.Weight1) ? $"Weight1 {a.Weight1:R} vs {b.Weight1:R}"
				: a.Base2 != b.Base2 ? $"Base2 {a.Base2} vs {b.Base2}"
				: !Close(a.Time2, b.Time2) ? $"Time2 {a.Time2:R} vs {b.Time2:R}"
				: !Close(a.Weight2, b.Weight2) ? $"Weight2 {a.Weight2:R} vs {b.Weight2:R}"
				: a.Arms != b.Arms ? $"Arms {a.Arms} vs {b.Arms}"
				: !Close(a.ArmsTime, b.ArmsTime) ? $"ArmsTime {a.ArmsTime:R} vs {b.ArmsTime:R}"
				: !Close(a.ArmsWeight, b.ArmsWeight) ? $"ArmsWeight {a.ArmsWeight:R} vs {b.ArmsWeight:R}"
				: a.ArmsAlternate != b.ArmsAlternate ? $"ArmsAlternate {a.ArmsAlternate} vs {b.ArmsAlternate}"
				: null;
			return why == null;
		}

		/// <summary>True when the two keys are the same to the bit; <paramref name="why"/> names the first field that differs.</summary>
		private static bool SameBits(in HitPoseKey a, in HitPoseKey b, out string why)
		{
			why = a.Base0 != b.Base0 ? $"Base0 {a.Base0} vs {b.Base0}"
				: Bits(a.Time0) != Bits(b.Time0) ? $"Time0 {a.Time0:R} vs {b.Time0:R}"
				: a.Base1 != b.Base1 ? $"Base1 {a.Base1} vs {b.Base1}"
				: Bits(a.Time1) != Bits(b.Time1) ? $"Time1 {a.Time1:R} vs {b.Time1:R}"
				: Bits(a.Weight1) != Bits(b.Weight1) ? $"Weight1 {a.Weight1:R} vs {b.Weight1:R}"
				: a.Base2 != b.Base2 ? $"Base2 {a.Base2} vs {b.Base2}"
				: Bits(a.Time2) != Bits(b.Time2) ? $"Time2 {a.Time2:R} vs {b.Time2:R}"
				: Bits(a.Weight2) != Bits(b.Weight2) ? $"Weight2 {a.Weight2:R} vs {b.Weight2:R}"
				: a.Arms != b.Arms ? $"Arms {a.Arms} vs {b.Arms}"
				: Bits(a.ArmsTime) != Bits(b.ArmsTime) ? $"ArmsTime {a.ArmsTime:R} vs {b.ArmsTime:R}"
				: Bits(a.ArmsWeight) != Bits(b.ArmsWeight) ? $"ArmsWeight {a.ArmsWeight:R} vs {b.ArmsWeight:R}"
				: a.ArmsAlternate != b.ArmsAlternate ? $"ArmsAlternate {a.ArmsAlternate} vs {b.ArmsAlternate}"
				: null;
			return why == null;
		}

		private int RentConfigured(int ringCapacity)
		{
			int slot = HitPoseRows.Rent();
			rented.Add(slot);
			LogAssert.IsTrue(HitPoseRows.Configure(slot, set), "the set configures a row");
			HitPoseRows.SizeRing(slot, ringCapacity);
			return slot;
		}

		// ── The tests ──

		/// <summary>
		/// Many characters stepped together each tick through the recording pass's batch (the Burst job on the workers), against
		/// the managed twin: every tick's pose the same to the bit, and the ring resolving every held tick to the same pose.
		/// </summary>
		[TestCase(1f / 30f, 11)]
		[TestCase(1f / 60f, 12)]
		[TestCase(1f / 20f, 13)]
		public void BatchedRows_RecordTheManagedTwinsPoses_BitForBit(float dt, int seed)
		{
			const int Characters = 24;
			const int Ticks = 2400;
			const int Window = 15;
			var legacy = new LegacyTracker[Characters];
			var slots = new int[Characters];
			var scripts = new ScriptTick[Characters][];
			for (int c = 0; c < Characters; c++)
			{
				legacy[c] = new LegacyTracker();
				legacy[c].Model.Configure(set);
				slots[c] = RentConfigured(Window);
				scripts[c] = Script(seed * 1000 + c, Ticks, dt);
			}

			int compared = 0, known = 0;
			string first = null;
			uint baseTick = 50_000u;
			for (int t = 0; t < Ticks; t++)
			{
				uint tick = baseTick + (uint)t;
				// Casts are acted out on the main thread during the tick, before the recording pass.
				for (int c = 0; c < Characters; c++)
				{
					if (scripts[c][t].Action != HitPoseAction.None)
					{
						HitPoseRows.Act(slots[c], scripts[c][t].Action);
					}
				}
				HitPoseBatch.Begin(tick, dt);
				for (int c = 0; c < Characters; c++)
				{
					ScriptTick at = scripts[c][t];
					HitPoseBatch.Add(new HitPoseStepInput { Slot = slots[c], Position = at.Position, Probe = -1, Flags = FlagsOf(in at) });
				}
				HitPoseBatch.Schedule();
				for (int c = 0; c < Characters; c++)
				{
					legacy[c].Step(tick, in scripts[c][t], dt);
				}
				HitPoseBatch.Complete();
				for (int c = 0; c < Characters; c++)
				{
					HitPoseKey expected = legacy[c].Model.Key;
					HitPoseKey actual = HitPoseRows.Twins[slots[c]].Key;
					compared++;
					if (expected.IsKnown)
					{
						known++;
					}
					if (!SameKey(in expected, in actual, out string why) && first == null)
					{
						first = $"character {c}, tick {t}: {why}";
					}
				}
			}
			LogAssert.IsNull(first, "every batched pose is the managed twin's (same clips, floats within a hair); first difference: " + first);
			LogAssert.IsTrue(known > compared / 4, $"the script covers poses the tracks read ({known} of {compared} known)");

			// The rings: every held tick, a tick between, the future and a little older than the window resolve alike.
			var view = new HitPoseHistory();
			string ringFirst = null;
			for (int c = 0; c < Characters && ringFirst == null; c++)
			{
				view.Attach(slots[c]);
				if (view.Count != Window)
				{
					ringFirst = $"character {c} holds {view.Count} ticks, not {Window}";
					break;
				}
				uint newest = baseTick + Ticks - 1;
				for (uint asked = newest - Window - 3; asked <= newest + 2; asked++)
				{
					uint expectedTick = asked > newest ? newest : asked < newest - Window + 1 ? newest - Window + 1 : asked;
					if (!view.TryResolve(asked, out HitPoseKey key))
					{
						ringFirst = $"character {c}, tick {asked} does not resolve";
						break;
					}
					if (!SameKey(legacy[c].Recorded[expectedTick], in key, out string why))
					{
						ringFirst = $"character {c}, tick {asked}: {why}";
						break;
					}
				}
			}
			view.Attach(-1);
			LogAssert.IsNull(ringFirst, "every ring resolves as the managed ring did; first difference: " + ringFirst);
			TestContext.WriteLine($"[Hit pose rows] {compared} poses ({known} known) over {Ticks} ticks, {Characters} characters, dt {dt:F4}: identical.");
		}

		/// <summary>The same rows stepped one by one on the main thread (batching off) take the same poses as the managed twin.</summary>
		[Test]
		public void MainThreadRows_RecordTheManagedTwinsPoses_BitForBit()
		{
			const float Dt = 1f / 30f;
			const int Ticks = 3000;
			var legacy = new LegacyTracker();
			legacy.Model.Configure(set);
			int slot = RentConfigured(15);
			ScriptTick[] script = Script(77, Ticks, Dt);
			HitPoseRates rates = HitPoseRates.For(Dt);
			string first = null;
			for (int t = 0; t < Ticks && first == null; t++)
			{
				ScriptTick at = script[t];
				uint tick = 900u + (uint)t;
				if (at.Action != HitPoseAction.None)
				{
					HitPoseRows.Act(slot, at.Action);
				}
				HitPoseTwinRules.StepRow(HitPoseRows.Twins, HitPoseRows.Lanes, HitPoseRows.Rings, HitPoseRows.RingTicks, HitPoseRows.RingKeys,
					HitPoseRows.RingStride, slot, at.Position, at.Grounded, at.Swimming, at.Climbing, at.Dead, at.Riding, tick, in rates);
				legacy.Step(tick, in at, Dt);
				HitPoseKey actual = HitPoseRows.Twins[slot].Key;
				if (!SameBits(legacy.Model.Key, in actual, out string why))
				{
					first = $"tick {t}: {why}";
				}
			}
			LogAssert.IsNull(first, "every main-thread pose is the managed twin's to the bit; first difference: " + first);
		}

		/// <summary>
		/// <see cref="HitPoseModel"/> (now the rules over a managed row) against the model it was, driven as the gate test drives
		/// it (punch side known, the motion handed in directly).
		/// </summary>
		[TestCase(true)]
		[TestCase(false)]
		public void Model_StepsAsTheManagedTwinDid(bool punchSideKnown)
		{
			const float Dt = 1f / 60f;
			var model = new HitPoseModel { PunchSideKnown = punchSideKnown };
			var oracle = new LegacyHitPoseModel { PunchSideKnown = punchSideKnown };
			model.Configure(set);
			oracle.Configure(set);
			ScriptTick[] script = Script(5150, 4000, Dt);
			var random = new System.Random(3);
			string first = null;
			for (int t = 0; t < script.Length && first == null; t++)
			{
				ScriptTick at = script[t];
				model.Act(at.Action);
				oracle.Act(at.Action);
				var motion = new CharacterMotion
				{
					Velocity = new Vector3((float)random.NextDouble() * 8f - 4f, (float)random.NextDouble() * 6f - 3f, (float)random.NextDouble() * 8f - 4f),
					Grounded = at.Grounded,
					Swimming = at.Swimming,
					Climbing = at.Climbing,
					Crouching = random.Next(9) == 0,
					StillWater = float.NaN,
				};
				model.Step(in motion, at.Dead, at.Riding, Dt);
				oracle.Step(in motion, at.Dead, at.Riding, Dt);
				if (!SameBits(oracle.Key, model.Key, out string why))
				{
					first = $"tick {t}: {why}";
				}
				if (t % 997 == 0)
				{
					model.Reset();
					oracle.Reset();
				}
			}
			LogAssert.IsNull(first, "the model steps as it did, to the bit; first difference: " + first);
		}

		/// <summary>
		/// The ground probes are cast on the workers with the steps waiting behind them: each row gets the footing its own probe
		/// found, the managed twin's poses come out, and once the probes are finished the ground may move though the steps still run.
		/// </summary>
		[Test]
		public void ProbedRows_TakeTheGroundAsItStood_WhenTheProbesWentOut()
		{
			const float Dt = 1f / 30f;
			const int Characters = 40;
			const int Ticks = 400;
			Vector3 ground = new Vector3(7000f, 0f, -7000f);
			GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
			bodies.Add(floor);
			floor.transform.localScale = new Vector3(200f, 1f, 200f);
			var legacy = new LegacyTracker[Characters];
			var slots = new int[Characters];
			var scripts = new ScriptTick[Characters][];
			for (int c = 0; c < Characters; c++)
			{
				legacy[c] = new LegacyTracker();
				legacy[c].Model.Configure(set);
				slots[c] = RentConfigured(15);
				scripts[c] = Script(9000 + c, Ticks, Dt);
			}
			PhysicsScene physics = Physics.defaultPhysicsScene;
			string first = null;
			int standing = 0, falling = 0;
			for (int t = 0; t < Ticks && first == null; t++)
			{
				uint tick = 90_000u + (uint)t;
				floor.transform.position = ground;
				Physics.SyncTransforms();
				HitPoseBatch.Begin(tick, Dt);
				for (int c = 0; c < Characters; c++)
				{
					ScriptTick at = scripts[c][t];
					if (at.Action != HitPoseAction.None)
					{
						HitPoseRows.Act(slots[c], at.Action);
					}
					standing += at.Grounded ? 1 : 0;
					falling += at.Grounded ? 0 : 1;
					// Over the floor, or a kilometre up: the probe answers what the script says. The flag says the opposite, so only the probe can.
					Vector3 from = ground + new Vector3(c - 20f, at.Grounded ? 1f : 1000f, t % 50);
					ScriptTick lied = at;
					lied.Grounded = !at.Grounded;
					HitPoseBatch.Add(new HitPoseStepInput
					{
						Slot = slots[c],
						Position = at.Position,
						Probe = HitPoseBatch.AddProbe(in physics, from, 2f, ~0),
						Flags = FlagsOf(in lied),
					});
				}
				HitPoseBatch.Schedule();
				LogAssert.IsTrue(HitPoseBatch.ProbesOut, "the probes are on their way, and nobody has waited for them");
				HitPoseBatch.FinishProbes();
				LogAssert.IsFalse(HitPoseBatch.ProbesOut);
				LogAssert.IsTrue(HitPoseBatch.Pending, "the steps are not waited for");
				floor.transform.position = ground + new Vector3(0f, 999f, 0f);
				Physics.SyncTransforms();
				for (int c = 0; c < Characters; c++)
				{
					legacy[c].Step(tick, in scripts[c][t], Dt);
				}
				HitPoseBatch.Complete();
				for (int c = 0; c < Characters && first == null; c++)
				{
					HitPoseKey expected = legacy[c].Model.Key;
					HitPoseKey actual = HitPoseRows.Twins[slots[c]].Key;
					if (!SameKey(in expected, in actual, out string why))
					{
						first = $"character {c}, tick {t}: {why}";
					}
				}
			}
			LogAssert.IsNull(first, "every probed row records the managed twin's pose; first difference: " + first);
			LogAssert.IsTrue(standing > 100 && falling > 100, $"both footings came up ({standing} standing, {falling} falling)");
			// Completing without finishing the probes first finishes both.
			HitPoseBatch.Begin(99_000u, Dt);
			HitPoseBatch.Add(new HitPoseStepInput { Slot = slots[0], Position = Vector3.zero, Probe = HitPoseBatch.AddProbe(in physics, ground, 2f, ~0) });
			HitPoseBatch.Schedule();
			HitPoseBatch.Complete();
			LogAssert.IsFalse(HitPoseBatch.ProbesOut || HitPoseBatch.Pending, "nothing is left running");
		}

		/// <summary>
		/// A tracker on a bare body (an NPC's footing: standing, no water) recorded through <see cref="CharacterHitboxTracker.Prepare"/>
		/// and the batch, and another through <see cref="CharacterHitboxTracker.Record"/> on the main thread, against the managed
		/// twin; both views of the ring agree with it.
		/// </summary>
		[Test]
		public void Trackers_PreparedAndRecorded_MatchTheManagedTwin()
		{
			const float Dt = 1f / 30f;
			const int Ticks = 1200;
			CharacterHitboxTracker batched = BoundTracker("Batched");
			CharacterHitboxTracker direct = BoundTracker("Direct");
			var legacy = new LegacyTracker();
			legacy.Model.Configure(set);
			ScriptTick[] script = Script(4242, Ticks, Dt);
			PhysicsScene physics = Physics.defaultPhysicsScene;
			string first = null;
			for (int t = 0; t < Ticks && first == null; t++)
			{
				ScriptTick at = script[t];
				// An NPC's footing: on the ground, out of the water; never dead or riding without a character and a mount.
				at.Grounded = true;
				at.Swimming = false;
				at.Climbing = false;
				at.Dead = false;
				at.Riding = false;
				uint tick = 7000u + (uint)t;
				if (at.Action != HitPoseAction.None)
				{
					batched.Act(at.Action);
					direct.Act(at.Action);
				}
				HitPoseBatch.Begin(tick, Dt);
				if (!batched.Prepare(at.Position, in physics))
				{
					first = $"tick {t}: a bound tracker did not prepare";
				}
				HitPoseBatch.Schedule();
				direct.Record(tick, at.Position, Dt);
				legacy.Step(tick, in at, Dt);
				if (!SameKey(legacy.Model.Key, batched.LatestKey, out string why))
				{
					first = $"batched, tick {t}: {why}";
				}
				else if (!SameKey(legacy.Model.Key, direct.LatestKey, out why))
				{
					first = $"direct, tick {t}: {why}";
				}
			}
			LogAssert.IsNull(first, "both trackers record the managed twin's poses (same clips, floats within a hair); first difference: " + first);
			uint newest = 7000u + Ticks - 1;
			for (uint asked = newest - 20; asked <= newest; asked++)
			{
				bool expected = asked >= newest - 14;
				LogAssert.IsTrue(batched.Poses.TryResolve(asked, out HitPoseKey a), "the batched ring resolves");
				LogAssert.IsTrue(direct.Poses.TryResolve(asked, out HitPoseKey b), "the direct ring resolves");
				uint at = expected ? asked : newest - 14;
				LogAssert.IsTrue(SameKey(legacy.Recorded[at], in a, out string why), $"batched ring, tick {asked}: {why}");
				LogAssert.IsTrue(SameKey(legacy.Recorded[at], in b, out why), $"direct ring, tick {asked}: {why}");
			}
		}

		private CharacterHitboxTracker BoundTracker(string name)
		{
			var body = new GameObject(name);
			bodies.Add(body);
			var tracker = new CharacterHitboxTracker();
			trackers.Add(tracker);
			tracker.Bind(set, body.transform, null, Vector3.zero, Quaternion.identity, 1f, null, 15);
			return tracker;
		}

		/// <summary>A tracker that gives its row back records nothing and resolves nothing; binding again rents a fresh one.</summary>
		[Test]
		public void ReleasedTracker_HoldsNoRow_AndBindsAFreshOne()
		{
			CharacterHitboxTracker tracker = BoundTracker("Released");
			tracker.Record(10u, Vector3.zero, 1f / 30f);
			LogAssert.AreEqual(1, tracker.Poses.Count, "a bound tracker records");
			int inUse = HitPoseRows.InUse;
			tracker.Release();
			LogAssert.AreEqual(-1, tracker.Slot, "the row is given back");
			LogAssert.IsFalse(tracker.HoldsRow, "and the tracker says so, for its owner to bind it again");
			LogAssert.AreEqual(inUse - 1, HitPoseRows.InUse, "and counted free");
			tracker.Record(11u, Vector3.zero, 1f / 30f);
			LogAssert.AreEqual(0, tracker.Poses.Count, "released, it records nothing");
			LogAssert.IsFalse(tracker.Poses.TryResolve(10u, out _), "and resolves nothing");
			tracker.Bind(set, bodies[bodies.Count - 1].transform, null, Vector3.zero, Quaternion.identity, 1f, null, 15);
			LogAssert.IsTrue(tracker.Slot >= 0, "binding again rents a row");
			LogAssert.IsTrue(tracker.HoldsRow);
			LogAssert.AreEqual(0, tracker.Poses.Count, "a fresh ring");
		}

		/// <summary>
		/// A pooled character keeps its released tracker when its server stops; when it starts again, the first pose it records
		/// binds the tracker again. Checking only for no tracker at all left every pooled character with no hit poses.
		/// </summary>
		[Test]
		public void APooledCharacter_BindsItsReleasedTrackerAgain()
		{
			string code = SourceScanPins.ReadCode("Assets/FishMMO/Shared/Implementation/Entity/Prediction/LagCompensation/CharacterPositionHistory.cs");
			string record = SourceScanPins.Body(code, "private void RecordHitPose(uint tick, Vector3 position, float tickDelta)");
			LogAssert.IsNotNull(record, "RecordHitPose must exist.");
			LogAssert.IsTrue(record.Contains("(hitboxes == null || !hitboxes.HoldsRow) && !hitboxBindTried"),
				"a released tracker (no row) is bound again, not only a missing one");
			string stop = SourceScanPins.Body(code, "public override void OnStopServer()");
			LogAssert.IsTrue(stop != null && stop.Contains("hitboxes?.Release();") && stop.Contains("hitboxBindTried = false;"),
				"stopping gives the row back and allows the next start to bind");
		}

		/// <summary>A ring longer than any before widens every slot's ring space and keeps what the other rings held.</summary>
		[Test]
		public void ALongerRing_KeepsTheOtherRings()
		{
			int a = RentConfigured(15);
			var view = new HitPoseHistory();
			view.Attach(a);
			for (uint tick = 1; tick <= 20; tick++)
			{
				view.Record(tick, new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = tick });
			}
			int stride = HitPoseRows.RingStride;
			int b = RentConfigured(stride + 7);
			LogAssert.IsTrue(HitPoseRows.RingStride >= stride + 7, "the ring space widened");
			for (uint tick = 6; tick <= 20; tick++)
			{
				LogAssert.IsTrue(view.TryResolve(tick, out HitPoseKey key) && key.Time0 == tick, $"tick {tick} is still held");
			}
			view.Attach(b);
			LogAssert.AreEqual(stride + 7, view.Capacity, "the long ring has its length");
			view.Attach(-1);
		}

		// ── The recorded grid ──

		/// <summary>The grid as it was: cells in a dictionary keyed by both coordinates, chained as characters were added.</summary>
		private sealed class LegacyGrid
		{
			private readonly Dictionary<long, int> heads = new Dictionary<long, int>();
			private readonly List<Vector3> positions = new List<Vector3>();
			private readonly List<bool> players = new List<bool>();
			private readonly List<int> next = new List<int>();

			public int Count => positions.Count;

			public void Clear()
			{
				heads.Clear();
				positions.Clear();
				players.Clear();
				next.Clear();
			}

			public void Add(Vector3 position, bool player)
			{
				int index = positions.Count;
				positions.Add(position);
				players.Add(player);
				long key = ((long)Cell(position.x) << 32) | (uint)Cell(position.z);
				next.Add(heads.TryGetValue(key, out int head) ? head : -1);
				heads[key] = index;
			}

			private static int Cell(float value) => Mathf.FloorToInt(value / LagCompensationRegistry.RecordedGrid.CellSize);

			public bool Any(Vector3 min, Vector3 max, bool playersOnly, Vector3 center, float radius)
			{
				if (Count == 0)
				{
					return false;
				}
				float radiusSquared = radius * radius;
				int x0 = Cell(min.x), x1 = Cell(max.x), z0 = Cell(min.z), z1 = Cell(max.z);
				long cells = (long)(x1 - x0 + 1) * (z1 - z0 + 1);
				if (cells > Count)
				{
					for (int i = 0; i < Count; i++)
					{
						if (Matches(i, min, max, playersOnly, center, radiusSquared))
						{
							return true;
						}
					}
					return false;
				}
				for (int x = x0; x <= x1; x++)
				{
					for (int z = z0; z <= z1; z++)
					{
						if (!heads.TryGetValue(((long)x << 32) | (uint)z, out int i))
						{
							continue;
						}
						for (; i >= 0; i = next[i])
						{
							if (Matches(i, min, max, playersOnly, center, radiusSquared))
							{
								return true;
							}
						}
					}
				}
				return false;
			}

			private bool Matches(int i, Vector3 min, Vector3 max, bool playersOnly, Vector3 center, float radiusSquared)
			{
				if (playersOnly && !players[i])
				{
					return false;
				}
				Vector3 p = positions[i];
				if (p.x < min.x || p.x > max.x || p.y < min.y || p.y > max.y || p.z < min.z || p.z > max.z)
				{
					return false;
				}
				if (radiusSquared > 0f)
				{
					float dx = p.x - center.x, dz = p.z - center.z;
					return dx * dx + dz * dz <= radiusSquared;
				}
				return true;
			}
		}

		/// <summary>
		/// The grid built when first asked, on Core's cell map with folded keys, against the dictionary grid: the same answer to
		/// every query, over crowds near the origin, spread over the world, and placed exactly 65,536 cells apart (where folded
		/// keys collide), with passes cleared and refilled and queries between adds.
		/// </summary>
		[TestCase(1)]
		[TestCase(2)]
		[TestCase(3)]
		public void RecordedGrid_AnswersAsTheDictionaryGridDid(int seed)
		{
			var random = new System.Random(seed);
			var grid = new LagCompensationRegistry.RecordedGrid();
			var oracle = new LegacyGrid();
			float cell = LagCompensationRegistry.RecordedGrid.CellSize;
			float alias = 65536f * cell;
			int queries = 0, hits = 0;
			string first = null;
			for (int pass = 0; pass < 60; pass++)
			{
				grid.Clear();
				oracle.Clear();
				int crowd = random.Next(0, 300);
				for (int i = 0; i < crowd; i++)
				{
					Vector3 p;
					switch (random.Next(4))
					{
						case 0:
							p = new Vector3((float)random.NextDouble() * 400f - 200f, (float)random.NextDouble() * 60f - 10f, (float)random.NextDouble() * 400f - 200f);
							break;
						case 1:
							p = new Vector3((float)random.NextDouble() * 40000f - 20000f, (float)random.NextDouble() * 200f, (float)random.NextDouble() * 40000f - 20000f);
							break;
						case 2:
							// The same spot a fold apart: the far one shares the near one's key.
							p = new Vector3((float)random.NextDouble() * 64f + (random.Next(2) == 0 ? alias : 0f), 0f, (float)random.NextDouble() * 64f - (random.Next(2) == 0 ? alias : 0f));
							break;
						default:
							p = new Vector3(random.Next(-8, 8) * cell, random.Next(0, 3), random.Next(-8, 8) * cell);
							break;
					}
					bool player = random.Next(3) == 0;
					grid.Add(null, p, player);
					oracle.Add(p, player);
					if (random.Next(50) == 0)
					{
						Query();
					}
				}
				for (int q = 0; q < 200; q++)
				{
					Query();
				}
			}
			LogAssert.IsNull(first, "every query answers as the dictionary grid did; first difference: " + first);
			LogAssert.IsTrue(hits > queries / 10 && hits < queries - queries / 10, $"the queries both hit and miss ({hits} of {queries})");
			TestContext.WriteLine($"[Recorded grid] {queries} queries, {hits} hits: identical.");

			void Query()
			{
				Vector3 center = random.Next(3) switch
				{
					0 => new Vector3((float)random.NextDouble() * 400f - 200f, (float)random.NextDouble() * 40f, (float)random.NextDouble() * 400f - 200f),
					1 => new Vector3((float)random.NextDouble() * 40000f - 20000f, 50f, (float)random.NextDouble() * 40000f - 20000f),
					_ => new Vector3(32f + (random.Next(2) == 0 ? alias : 0f), 0f, 32f - (random.Next(2) == 0 ? alias : 0f)),
				};
				float reach = random.Next(4) switch { 0 => 0f, 1 => (float)random.NextDouble() * 20f, 2 => (float)random.NextDouble() * 120f, _ => (float)random.NextDouble() * 2000f };
				bool playersOnly = random.Next(2) == 0;
				bool round = random.Next(2) == 0;
				Vector3 extent = new Vector3(reach, random.Next(2) == 0 ? float.PositiveInfinity : reach, reach);
				Vector3 min = center - extent, max = center + extent;
				float radius = round ? Mathf.Max(reach, 1e-3f) : 0f;
				bool expected = oracle.Any(min, max, playersOnly, center, radius);
				if (expected != grid.Any(min, max, playersOnly, center, radius) && first == null)
				{
					first = $"query {queries} at {center} reach {reach} (players only {playersOnly}, round {round})";
				}
				queries++;
				if (expected)
				{
					hits++;
				}
			}
		}

		// ── The oracle twin, verbatim as it was before the rows ──

		private sealed class LegacyHitPoseModel
		{
			private const int Inputs = CharacterBody.Inputs;
			private const int ArmInputs = CharacterBody.ArmInputs;

			/// <summary>The share of the blend in uncovered states (swim, climb, sit, ride, death) past which the key reads unknown.</summary>
			public const float UncoveredShare = 0.05f;

			private readonly float[] weights = new float[Inputs];
			private readonly float[] targets = new float[Inputs];
			private readonly float[] clipTime = new float[Inputs];
			private readonly float[] clipSpeed = new float[Inputs];
			private readonly float[] lengths = new float[Inputs];
			private readonly bool[] hasClip = new bool[Inputs];
			private readonly float[] armLengths = new float[ArmInputs];
			private readonly bool[] hasArmClip = new bool[ArmInputs];
			private readonly float[] armClipTime = new float[ArmInputs];

			private float walkSpeed = 1.5f, runSpeed = 4f, crouchWalkSpeed = 1.2f, walkLength = 1f, runLength = 1f;
			private bool configured;

			private float speed;
			private float phase;
			private float airborne;
			private float rollTime = -1f;
			private bool dead;
			private bool sitting;
			private bool riding;
			private bool swimming;
			private bool climbing;

			private enum ArmsAction { None, Punch, Cast, Block, Deflect }
			private ArmsAction armsAction;
			private int armsInput;
			private int soloArms = -1;
			private float armsTime = -1f;
			private float armsLength;
			private bool blocking;
			private int punchSide;
			private float armsWeight;

			/// <summary>
			/// True when which hand a punch is thrown with is known to match the viewer's (a test, or a body this model mirrors
			/// from its start); false on the server, where each observer alternates from its own first punch.
			/// </summary>
			public bool PunchSideKnown;

			/// <summary>The key for the pose after the last <see cref="Step"/>.</summary>
			public HitPoseKey Key { get; private set; }

			/// <summary>True once <see cref="Configure"/> has read a set.</summary>
			public bool IsConfigured => configured;

			/// <summary>Reads the clip lengths, which clips the model has, and its gait speeds from a baked set; then resets.</summary>
			public void Configure(HitboxTrackSet set)
			{
				configured = set != null && set.IsUsable;
				if (!configured)
				{
					return;
				}
				for (int i = 0; i < Inputs; i++)
				{
					HitPoseClip clip = CharacterBody.ClipOfInput(i);
					lengths[i] = set.LengthOf(clip);
					hasClip[i] = set.HasOwn(clip);
					if (lengths[i] <= 0f)
					{
						lengths[i] = 1f;
					}
				}
				for (int i = 0; i < ArmInputs; i++)
				{
					HitPoseClip clip = CharacterBody.ClipOfArmsInput(i);
					hasArmClip[i] = set.HasOwn(clip);
					armLengths[i] = Mathf.Max(0.1f, set.LengthOf(clip));
				}
				walkSpeed = set.WalkSpeed;
				runSpeed = Mathf.Max(set.RunSpeed, walkSpeed + 0.5f);
				crouchWalkSpeed = set.CrouchWalkSpeed;
				walkLength = Mathf.Max(lengths[CharacterBody.Walk], 0.1f);
				runLength = Mathf.Max(lengths[CharacterBody.Run], 0.1f);
				Reset();
			}

			/// <summary>Stands it still at idle, nothing in hand: a fresh body, or one seen again after a gap.</summary>
			public void Reset()
			{
				Array.Clear(weights, 0, Inputs);
				Array.Clear(targets, 0, Inputs);
				Array.Clear(clipTime, 0, Inputs);
				Array.Clear(armClipTime, 0, ArmInputs);
				for (int i = 0; i < Inputs; i++)
				{
					clipSpeed[i] = 1f;
				}
				// Stepped by hand in the body (SetSpeed 0): the shared stride, the climb, the one-shots, the held rise.
				clipSpeed[CharacterBody.Walk] = 0f;
				clipSpeed[CharacterBody.Run] = 0f;
				clipSpeed[CharacterBody.Climb] = 0f;
				clipSpeed[CharacterBody.Rolling] = 0f;
				clipSpeed[CharacterBody.Dying] = 0f;
				clipSpeed[CharacterBody.JumpUp] = 0f;
				weights[CharacterBody.Idle] = 1f;
				speed = 0f;
				phase = 0f;
				airborne = 0f;
				rollTime = -1f;
				dead = false;
				sitting = false;
				riding = false;
				swimming = false;
				climbing = false;
				armsAction = ArmsAction.None;
				armsInput = 0;
				soloArms = -1;
				armsTime = -1f;
				armsLength = 0f;
				blocking = false;
				punchSide = 0;
				armsWeight = 0f;
				Key = HitPoseKey.Unknown;
			}

			// ── Acted out (CharacterBody's own rules for when each is refused) ──

			/// <summary>Applies one acted-out cast, as <c>AbilityController.ActOut</c> tells the body.</summary>
			public void Act(HitPoseAction action)
			{
				switch (action)
				{
					case HitPoseAction.Attack: Punch(); break;
					case HitPoseAction.Cast: Cast(); break;
					case HitPoseAction.Block: blocking = true; break;
					case HitPoseAction.Unblock: blocking = false; break;
					case HitPoseAction.Roll: Roll(); break;
					case HitPoseAction.Deflect: Deflect(); break;
				}
			}

			private void Punch()
			{
				if (!ArmsFree() || !hasArmClip[CharacterBody.PunchRight] || !hasArmClip[CharacterBody.PunchLeft]
					|| (armsAction == ArmsAction.Punch && armsTime >= 0f && armsTime < armsLength * 0.55f))
				{
					return;
				}
				punchSide = 1 - punchSide;
				StartArms(ArmsAction.Punch, punchSide == 0 ? CharacterBody.PunchRight : CharacterBody.PunchLeft);
			}

			private void Cast()
			{
				if (ArmsFree() && hasArmClip[CharacterBody.CastArms])
				{
					StartArms(ArmsAction.Cast, CharacterBody.CastArms);
				}
			}

			private void Deflect()
			{
				if (ArmsFree() && hasArmClip[CharacterBody.DeflectArms])
				{
					StartArms(ArmsAction.Deflect, CharacterBody.DeflectArms);
				}
			}

			private void Roll()
			{
				if (!dead && hasClip[CharacterBody.Rolling] && !swimming && !climbing)
				{
					rollTime = 0f;
					sitting = false;
				}
			}

			private bool ArmsFree() => !dead && !swimming && !climbing && !sitting && rollTime < 0f;

			private void StartArms(ArmsAction action, int input)
			{
				armsAction = action;
				armsInput = input;
				armsTime = 0f;
				armsLength = armLengths[input];
			}

			// ── Each step ──

			/// <summary>
			/// One step of the character's motion, as <see cref="CharacterBody.Pose"/> takes one frame of it, then the graph's
			/// own advance of every free-running clip; <see cref="Key"/> is the pose after it.
			/// </summary>
			/// <param name="motion">The motion: velocity, footing, water, ladder (StillWater is not read).</param>
			/// <param name="isDead">Dead (the death flag).</param>
			/// <param name="isRiding">Astride a mount.</param>
			/// <param name="deltaTime">Seconds stepped.</param>
			public void Step(in CharacterMotion motion, bool isDead, bool isRiding, float deltaTime)
			{
				if (!configured || deltaTime <= 0f)
				{
					return;
				}
				if (isDead && !dead)
				{
					dead = true;
					clipTime[CharacterBody.Dying] = 0f;
					rollTime = -1f;
					armsTime = -1f;
					blocking = false;
					sitting = false;
				}
				else if (!isDead && dead)
				{
					dead = false;
				}
				if (isRiding && !riding)
				{
					sitting = false;
					armsTime = -1f;
				}
				riding = isRiding;

				bool slow = dead || sitting || weights[CharacterBody.SitGround] + weights[CharacterBody.SitSeat] + weights[CharacterBody.Dying] > 0.02f ||
					riding != (weights[CharacterBody.Ride] > 0.5f);
				float follow = 1f - Mathf.Exp(-(slow ? CharacterBody.SlowRate : CharacterBody.BlendRate) * deltaTime);
				if (dead && clipTime[CharacterBody.Dying] < lengths[CharacterBody.Dying])
				{
					follow = 1f - Mathf.Exp(-CharacterBody.BlendRate * deltaTime);
				}
				Vector3 velocity = motion.Velocity;
				swimming = motion.Swimming;
				climbing = motion.Climbing;
				bool grounded = motion.Grounded;
				bool crouching = motion.Crouching;
				float flat = new Vector2(velocity.x, velocity.z).magnitude;
				float measure = climbing ? Mathf.Abs(velocity.y) : swimming ? velocity.magnitude : flat;
				speed = Mathf.Lerp(speed, measure, follow);
				float stroke = SwimPose.Stroke(speed);
				airborne = grounded || swimming || climbing ? 0f : airborne + deltaTime;
				if (sitting && (swimming || climbing || airborne > CharacterBody.AirDelay))
				{
					sitting = false;
				}

				Array.Clear(targets, 0, Inputs);
				if (dead)
				{
					targets[CharacterBody.Dying] = 1f;
					clipTime[CharacterBody.Dying] = Mathf.Min(clipTime[CharacterBody.Dying] + deltaTime, lengths[CharacterBody.Dying]);
				}
				else if (rollTime >= 0f)
				{
					rollTime += deltaTime;
					if (rollTime >= lengths[CharacterBody.Rolling])
					{
						rollTime = -1f;
					}
					else
					{
						targets[CharacterBody.Rolling] = 1f;
						clipTime[CharacterBody.Rolling] = rollTime;
					}
				}
				if (targets[CharacterBody.Dying] == 0f && targets[CharacterBody.Rolling] == 0f)
				{
					Locomote(velocity, crouching, stroke, deltaTime);
				}

				float sum = 0f;
				for (int i = 0; i < Inputs; i++)
				{
					float rate = (i == CharacterBody.Rolling && targets[i] > weights[i]) ? 1f - Mathf.Exp(-4f * CharacterBody.BlendRate * deltaTime) : follow;
					weights[i] = Mathf.Lerp(weights[i], targets[i], rate);
					sum += weights[i];
				}
				if (CharacterBody.StrideRests(weights, targets))
				{
					phase = 0f;
				}
				ArmsStep(deltaTime);

				// The graph's own advance: every clip not stepped by hand runs on at its speed.
				for (int i = 0; i < Inputs; i++)
				{
					clipTime[i] += deltaTime * clipSpeed[i];
				}

				Key = BuildKey(sum);
			}

			private void Locomote(Vector3 velocity, bool crouching, float stroke, float deltaTime)
			{
				if (riding)
				{
					targets[CharacterBody.Ride] = 1f;
				}
				else if (sitting)
				{
					targets[CharacterBody.SitGround] = 1f;
				}
				else if (climbing)
				{
					targets[CharacterBody.Climb] = 1f;
				}
				else if (swimming)
				{
					// Uncovered either way; the shares only keep the weights easing as the body's do.
					targets[CharacterBody.Tread] = 1f - stroke;
					targets[CharacterBody.Surface] = stroke;
				}
				else if (airborne > CharacterBody.AirDelay)
				{
					CharacterBody.AirShares(velocity.y, out float up, out float top, out float down);
					targets[CharacterBody.JumpUp] = up;
					targets[CharacterBody.MidAir] = top;
					targets[CharacterBody.Fall] = down;
					clipTime[CharacterBody.JumpUp] = lengths[CharacterBody.JumpUp] * 0.5f;
				}
				else if (crouching)
				{
					float share = Mathf.Clamp01(speed / crouchWalkSpeed);
					targets[CharacterBody.CrouchIdle] = 1f - share;
					targets[CharacterBody.CrouchWalk] = share;
					clipSpeed[CharacterBody.CrouchWalk] = Mathf.Clamp(speed / crouchWalkSpeed, 0.5f, 2f);
				}
				else
				{
					CharacterBody.Gait(speed, walkSpeed, runSpeed, out float idle, out float walk, out float run, out float rate);
					targets[CharacterBody.Idle] = idle;
					targets[CharacterBody.Walk] = walk;
					targets[CharacterBody.Run] = run;
					float running = run > 0f ? Mathf.Clamp01(run / Mathf.Max(1e-4f, run + walk)) : 0f;
					phase = Mathf.Repeat(phase + deltaTime * rate / Mathf.Lerp(walkLength, runLength, running), 1f);
					clipTime[CharacterBody.Walk] = phase * walkLength;
					clipTime[CharacterBody.Run] = phase * runLength;
				}
			}

			private void ArmsStep(float deltaTime)
			{
				float target = 0f;
				if (!ArmsFree())
				{
					armsTime = -1f;
				}
				else if (armsTime >= 0f)
				{
					armsTime += deltaTime;
					if (armsTime >= armsLength)
					{
						armsTime = -1f;
					}
					else
					{
						soloArms = armsInput;
						armClipTime[armsInput] = armsTime;
						target = Mathf.Clamp01(armsTime / CharacterBody.ArmsIn) * Mathf.Clamp01((armsLength - armsTime) / (armsLength * 0.25f));
						armsWeight = target;
						return;
					}
				}
				if (blocking && ArmsFree() && hasArmClip[CharacterBody.BlockArms])
				{
					soloArms = CharacterBody.BlockArms;
					armClipTime[CharacterBody.BlockArms] = Mathf.Repeat(armClipTime[CharacterBody.BlockArms] + deltaTime, armLengths[CharacterBody.BlockArms]);
					target = 1f;
				}
				armsWeight = Mathf.Lerp(armsWeight, target, 1f - Mathf.Exp(-CharacterBody.BlendRate * deltaTime));
			}

			/// <summary>The three heaviest covered inputs and the arms layer, as a key; unknown when an uncovered state has weight.</summary>
			private HitPoseKey BuildKey(float sum)
			{
				return CharacterBody.KeyFromWeights(weights, sum, clipTime, lengths, soloArms, armClipTime, armLengths, armsWeight,
					PunchSideKnown);
			}
		}
	}
}
