using FishMMO.Shared;
using FishMMO.Shared.Core;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The per-bone hitbox pieces on data whose answers are known by hand: the baked format's sampling and its round trip
	/// through Unity's serializer, the three-clip blend and the arms layer, the pose ring beside the position ring, the
	/// ray–capsule test, a query against a known pose, the fallback to the whole body, and the query's allocation.
	/// </summary>
	/// <remarks>
	/// None of it needs a model or an animation: the set is built here, two hitboxes and five clips, so every expected
	/// number is arithmetic. The tracks a real model bakes, and whether they agree with its animated bones, are
	/// <see cref="HitboxGateTests"/>.
	/// </remarks>
	[TestFixture]
	public class HitboxTrackTests
	{
		private const float Tolerance = 1e-4f;

		private HitboxTrackSet set;
		private GameObject body;
		private bool perBoneWas;

		[SetUp]
		public void SetUp()
		{
			set = BuildSet();
			perBoneWas = HitboxQuery.PerBoneHits;
		}

		[TearDown]
		public void TearDown()
		{
			HitboxQuery.PerBoneHits = perBoneWas;
			if (set != null)
			{
				Object.DestroyImmediate(set);
			}
			if (body != null)
			{
				Object.DestroyImmediate(body);
			}
		}

		// ── The synthetic set ──

		/// <summary>
		/// Five joints (hips, spine, upper chest, right upper arm, right forearm) and two hitboxes: a torso from the spine
		/// (0,1,0) to the chest (0,1.5,0), radius 0.2, and an arm from the shoulder (0.3,1.4,0) to the elbow (0.6,1.4,0),
		/// radius 0.05. Idle moves the hips 0.1 along x over its two frames; Walk carries them 0.4 along z over three; Run
		/// (not looping) lifts them 1 m; PunchRight turns the upper arm a quarter to point forward, from a body crouched
		/// 0.4 m lower; PunchLeft turns it to point back.
		/// </summary>
		private static HitboxTrackSet BuildSet()
		{
			HitboxTrackSet s = ScriptableObject.CreateInstance<HitboxTrackSet>();
			s.ModelKey = "Synthetic";
			s.Joints = new[]
			{
				new HitboxJoint { Bone = HumanBodyBones.Hips, Parent = -1 },
				new HitboxJoint { Bone = HumanBodyBones.Spine, Parent = 0 },
				new HitboxJoint { Bone = HumanBodyBones.UpperChest, Parent = 1 },
				new HitboxJoint { Bone = HumanBodyBones.RightUpperArm, Parent = 2, Arm = true },
				new HitboxJoint { Bone = HumanBodyBones.RightLowerArm, Parent = 3, Arm = true },
			};
			s.Hitboxes = new[]
			{
				new HitboxDefinition { Name = "Torso", From = HumanBodyBones.Spine, To = HumanBodyBones.UpperChest, Radius = 0.2f, FromJoint = 1, ToJoint = 2 },
				new HitboxDefinition { Name = "Arm", From = HumanBodyBones.RightUpperArm, To = HumanBodyBones.RightLowerArm, Radius = 0.05f, Arm = true, FromJoint = 3, ToJoint = 4 },
			};
			Quaternion forward = Quaternion.Euler(0f, -90f, 0f);
			Quaternion back = Quaternion.Euler(0f, 90f, 0f);
			s.Clips = new[]
			{
				Track(HitPoseClip.Idle, true, Frame(new Vector3(0f, 0.9f, 0f)), Frame(new Vector3(0.1f, 0.9f, 0f))),
				Track(HitPoseClip.Walk, true, Frame(new Vector3(0f, 0.9f, 0f)), Frame(new Vector3(0f, 0.9f, 0.2f)), Frame(new Vector3(0f, 0.9f, 0.4f))),
				Track(HitPoseClip.Run, false, Frame(new Vector3(0f, 0.9f, 0f)), Frame(new Vector3(0f, 1.9f, 0f))),
				Track(HitPoseClip.PunchRight, false, Frame(new Vector3(0f, 0.5f, 0f), forward), Frame(new Vector3(0f, 0.5f, 0f), forward)),
				Track(HitPoseClip.PunchLeft, false, Frame(new Vector3(0f, 0.5f, 0f), back), Frame(new Vector3(0f, 0.5f, 0f), back)),
			};
			s.Invalidate();
			return s;
		}

		/// <summary>One frame: the hips where given, the upper arm turned by <paramref name="arm"/>, everything else at rest.</summary>
		private static float[] Frame(Vector3 hips, Quaternion? arm = null)
		{
			Quaternion a = arm ?? Quaternion.identity;
			return new[]
			{
				hips.x, hips.y, hips.z, 0f, 0f, 0f, 1f,
				0f, 0.1f, 0f, 0f, 0f, 0f, 1f,
				0f, 0.5f, 0f, 0f, 0f, 0f, 1f,
				0.3f, -0.1f, 0f, a.x, a.y, a.z, a.w,
				0.3f, 0f, 0f, 0f, 0f, 0f, 1f,
				0f, 0f, 0f,
				0f, 0f, 0f,
			};
		}

		private static HitboxClipTrack Track(HitPoseClip clip, bool loop, params float[][] frames)
		{
			int stride = frames[0].Length;
			float[] data = new float[frames.Length * stride];
			for (int f = 0; f < frames.Length; f++)
			{
				frames[f].CopyTo(data, f * stride);
			}
			return new HitboxClipTrack { Clip = clip, Own = true, Length = 1f, Loop = loop, Frames = frames.Length, Data = data };
		}

		private static void Near(Vector3 expected, Vector3 actual, string message)
		{
			LogAssert.IsTrue((expected - actual).sqrMagnitude < Tolerance * Tolerance, $"{message} (expected {expected:F4}, got {actual:F4})");
		}

		private int Evaluate(in HitPoseKey key, HitboxCapsule[] into) => HitboxPoseEvaluator.Evaluate(set, key, into);

		// ── Sampling ──

		[Test]
		public void Sampling_InterpolatesBetweenBakedFrames()
		{
			var capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			int count = Evaluate(new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = 0.5f }, capsules);
			LogAssert.AreEqual(2, count, "one capsule per hitbox");
			Near(new Vector3(0.05f, 1f, 0f), capsules[0].A, "halfway through a two-frame clip is halfway between its frames");
			LogAssert.AreEqual(0.2f, capsules[0].Radius, "the radius is the definition's");
			LogAssert.AreEqual(1, capsules[1].Hitbox, "each capsule names its hitbox");
		}

		[Test]
		public void Sampling_LoopingClipsWrap_OthersHoldTheirEnds()
		{
			var a = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			var b = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			Evaluate(new HitPoseKey { Base0 = HitPoseClip.Walk, Time0 = 1.25f }, a);
			Evaluate(new HitPoseKey { Base0 = HitPoseClip.Walk, Time0 = 0.25f }, b);
			Near(b[0].A, a[0].A, "a looping clip a quarter past its end is a quarter in");
			Near(new Vector3(0f, 1f, 0.1f), b[0].A, "a quarter through three frames is halfway to the second");

			Evaluate(new HitPoseKey { Base0 = HitPoseClip.Run, Time0 = 1.5f }, a);
			Near(new Vector3(0f, 2f, 0f), a[0].A, "a clip that does not loop holds its last frame past its end");
			Evaluate(new HitPoseKey { Base0 = HitPoseClip.Run, Time0 = -0.5f }, a);
			Near(new Vector3(0f, 1f, 0f), a[0].A, "and its first before its start");
		}

		[Test]
		public void Evaluate_BlendsTheTwoWholeBodyClipsByWeight()
		{
			var capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			Evaluate(new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = 0f, Base1 = HitPoseClip.Walk, Time1 = 0.5f, Weight1 = 0.25f }, capsules);
			Near(new Vector3(0f, 1f, 0.05f), capsules[0].A, "a quarter of the walk's 0.2 m");

			// A third clip, as a run into a jump crossfades three: a quarter of the walk's 0.2 m and a quarter of the run's 1 m lift.
			Evaluate(new HitPoseKey
			{
				Base0 = HitPoseClip.Idle, Time0 = 0f, Base1 = HitPoseClip.Walk, Time1 = 0.5f, Weight1 = 0.25f,
				Base2 = HitPoseClip.Run, Time2 = 1f, Weight2 = 0.25f,
			}, capsules);
			Near(new Vector3(0f, 1.25f, 0.05f), capsules[0].A, "each clip moves the pose by its own share");
		}

		[Test]
		public void Evaluate_LaysTheArmsClipOverTheBase_HungFromTheBaseChest()
		{
			var capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			Evaluate(new HitPoseKey { Base0 = HitPoseClip.Idle, Arms = HitPoseClip.PunchRight, ArmsTime = 0f, ArmsWeight = 1f }, capsules);
			// The punch's body stands 0.4 m lower, but only its arm joints are laid on: the arm hangs from the base's chest.
			Near(new Vector3(0.3f, 1.4f, 0f), capsules[1].A, "the shoulder stays where the base pose's chest holds it");
			Near(new Vector3(0.3f, 1.4f, 0.3f), capsules[1].B, "and the arm points where the punch points");
			Near(new Vector3(0f, 1f, 0f), capsules[0].A, "the arms layer leaves the torso alone");

			Evaluate(new HitPoseKey { Base0 = HitPoseClip.Idle, Arms = HitPoseClip.PunchRight, ArmsTime = 0f, ArmsWeight = 0.5f }, capsules);
			float half = 0.3f * Mathf.Sqrt(0.5f);
			Near(new Vector3(0.3f + half, 1.4f, half), capsules[1].B, "half weight turns the arm half way, along the arc rather than across it");
		}

		[Test]
		public void Evaluate_APunchOfUnknownSide_TestsBothArmsPoses()
		{
			var capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			int count = Evaluate(new HitPoseKey
			{
				Base0 = HitPoseClip.Idle, Arms = HitPoseClip.PunchRight, ArmsTime = 0f, ArmsWeight = 1f, ArmsAlternate = HitPoseClip.PunchLeft,
			}, capsules);
			LogAssert.AreEqual(3, count, "both hitboxes, and the arm again in the other punch");
			LogAssert.AreEqual(1, capsules[2].Hitbox, "the extra capsule is still the arm");
			Near(new Vector3(0.3f, 1.4f, -0.3f), capsules[2].B, "in the other punch's pose");
		}

		[Test]
		public void Evaluate_AnUncoveredPose_AnswersNothing()
		{
			var capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			LogAssert.AreEqual(0, Evaluate(HitPoseKey.Unknown, capsules), "an unknown key leaves the whole body to decide");
			LogAssert.AreEqual(0, Evaluate(new HitPoseKey { Base0 = HitPoseClip.Climb }, capsules), "a slot with no track as well");
		}

		[Test]
		public void BakedFormat_SurvivesUnitysSerializer()
		{
			string json = JsonUtility.ToJson(set);
			HitboxTrackSet copy = ScriptableObject.CreateInstance<HitboxTrackSet>();
			try
			{
				JsonUtility.FromJsonOverwrite(json, copy);
				copy.Invalidate();
				LogAssert.IsTrue(copy.IsUsable, "the copy reads as a usable set");
				LogAssert.AreEqual(set.Clips.Length, copy.Clips.Length, "every track is kept");
				var a = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
				var b = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
				var key = new HitPoseKey { Base0 = HitPoseClip.Walk, Time0 = 0.4f, Base1 = HitPoseClip.Idle, Time1 = 0.7f, Weight1 = 0.3f,
					Arms = HitPoseClip.PunchRight, ArmsTime = 0.5f, ArmsWeight = 0.6f };
				int countA = HitboxPoseEvaluator.Evaluate(set, key, a);
				int countB = HitboxPoseEvaluator.Evaluate(copy, key, b);
				LogAssert.AreEqual(countA, countB, "the same capsules");
				for (int i = 0; i < countA; i++)
				{
					Near(a[i].A, b[i].A, $"capsule {i} start");
					Near(a[i].B, b[i].B, $"capsule {i} end");
					LogAssert.AreEqual(a[i].Radius, b[i].Radius, $"capsule {i} radius");
				}
			}
			finally
			{
				Object.DestroyImmediate(copy);
			}
		}

		// ── The pose ring ──

		[Test]
		public void PoseRing_HoldsTheWindow_AndResolvesAsThePositionRingDoes()
		{
			var ring = new HitPoseHistory();
			ring.Allocate(15);
			// Ticks 1001 to 1020 recorded (the key's time carries its tick, to read back); 1006 to 1020 are held.
			for (uint tick = 1001; tick <= 1020; tick++)
			{
				ring.Record(tick, new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = tick });
			}
			LogAssert.AreEqual(15, ring.Count, "bounded by its capacity");

			LogAssert.IsTrue(ring.TryResolve(1025u, out HitPoseKey key) && key.Time0 == 1020f, "the future resolves to the newest");
			LogAssert.IsTrue(ring.TryResolve(1012u, out key) && key.Time0 == 1012f, "a held tick resolves to itself");
			LogAssert.IsTrue(ring.TryResolve(1003u, out key) && key.Time0 == 1006f, "a little older than the window clamps to the oldest held");
			LogAssert.IsFalse(ring.TryResolve(1020u - LagCompensationTick.MaximumCompensationTicks * 2u - 1u, out _),
				"a tick far past any latency is a tick-domain error, refused as the position ring refuses it");

			LogAssert.IsTrue(ring.TryResolve(new RewindTarget(1012u, 0.25f), out HitPoseKey older, out HitPoseKey newer, out float alpha),
				"a sub-tick target resolves");
			LogAssert.AreEqual(1011f, older.Time0, "between the tick before");
			LogAssert.AreEqual(1012f, newer.Time0, "and the tick itself");
			LogAssert.AreEqual(0.75f, alpha, "three quarters of the way, as RewindTarget.GetBounds says");

			ring.Clear();
			LogAssert.IsFalse(ring.TryLatest(out _), "cleared, nothing resolves");
			LogAssert.AreEqual(15, ring.Capacity, "and the arrays are kept");
		}

		// ── The ray ──

		[Test]
		public void RayCapsule_SideEndsInsideAndMiss()
		{
			Vector3 a = new Vector3(0f, 0f, 0f), b = new Vector3(0f, 2f, 0f);
			LogAssert.IsTrue(HitboxQuery.RayCapsule(new Vector3(-5f, 1f, 0f), Vector3.right, a, b, 0.5f, out float t), "through the side");
			LogAssert.IsTrue(Mathf.Abs(t - 4.5f) < Tolerance, $"at the surface, 4.5 m (got {t})");
			LogAssert.IsTrue(HitboxQuery.RayCapsule(new Vector3(0f, 5f, 0f), Vector3.down, a, b, 0.5f, out t), "down the axis onto the top");
			LogAssert.IsTrue(Mathf.Abs(t - 2.5f) < Tolerance, $"at the top cap, 2.5 m (got {t})");
			LogAssert.IsTrue(HitboxQuery.RayCapsule(new Vector3(-5f, 2.3f, 0f), Vector3.right, a, b, 0.5f, out t), "over the shoulder of the top cap");
			LogAssert.IsTrue(Mathf.Abs(t - (5f - Mathf.Sqrt(0.25f - 0.09f))) < Tolerance, $"on the cap's sphere (got {t})");
			LogAssert.IsTrue(HitboxQuery.RayCapsule(new Vector3(0.1f, 1f, 0f), Vector3.right, a, b, 0.5f, out t) && t == 0f, "from inside, at once");
			LogAssert.IsFalse(HitboxQuery.RayCapsule(new Vector3(-5f, 3f, 0f), Vector3.right, a, b, 0.5f, out _), "over the top: a miss");
			LogAssert.IsFalse(HitboxQuery.RayCapsule(new Vector3(-5f, 1f, 0f), Vector3.left, a, b, 0.5f, out _), "pointing away: a miss");
		}

		// ── A query against a known pose ──

		/// <summary>A body at (10,0,0) turned a quarter right, bound to the synthetic set, with its pose recorded.</summary>
		private CharacterHitboxTracker BoundBody()
		{
			body = new GameObject("HitboxBody");
			body.transform.SetPositionAndRotation(new Vector3(10f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
			var tracker = new CharacterHitboxTracker();
			tracker.Bind(set, body.transform, null, Vector3.zero, Quaternion.identity, 1f, null, 15);
			tracker.Poses.Record(100u, new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = 0f });
			tracker.Poses.Record(101u, new HitPoseKey { Base0 = HitPoseClip.Idle, Time0 = 0.5f });
			return tracker;
		}

		[Test]
		public void Query_AgainstAKnownPose_FindsTheBoneWhereItStands()
		{
			CharacterHitboxTracker tracker = BoundBody();
			HitboxTestResult result = HitboxQuery.Raycast(tracker, new RewindTarget(100u), new Vector3(10f, 1.25f, -5f), Vector3.forward, 20f, 0f, out HitboxHit hit);
			LogAssert.AreEqual(HitboxTestResult.Hit, result, "a ray through the torso hits");
			LogAssert.AreEqual(HumanBodyBones.Spine, hit.Bone, "the torso's bone");
			LogAssert.IsTrue(Mathf.Abs(hit.Distance - 4.8f) < 1e-3f, $"at its surface, 4.8 m (got {hit.Distance})");
			Near(new Vector3(0f, 0f, -1f), hit.Normal, "facing the shooter");

			LogAssert.AreEqual(HitboxTestResult.Miss,
				HitboxQuery.Raycast(tracker, new RewindTarget(100u), new Vector3(10f, 0.5f, -5f), Vector3.forward, 20f, 0f, out _),
				"a ray under the torso crosses no bone");
			LogAssert.AreEqual(HitboxTestResult.Hit,
				HitboxQuery.Raycast(tracker, new RewindTarget(100u), new Vector3(10f, 0.5f, -5f), Vector3.forward, 20f, 0.35f, out _),
				"the same line swept with a sphere wide enough to reach it hits");
		}

		[Test]
		public void Query_BetweenTwoTicks_BlendsTheirPoses()
		{
			CharacterHitboxTracker tracker = BoundBody();
			// Idle halfway through has the torso 0.05 along the model's x, which a quarter turn right lays along the world's -z.
			// Halfway between the two ticks it is 0.025 m nearer a shooter standing at -z.
			HitboxQuery.Raycast(tracker, new RewindTarget(101u, 0.5f), new Vector3(10f, 1.25f, -5f), Vector3.forward, 20f, 0f, out HitboxHit hit);
			LogAssert.IsTrue(Mathf.Abs(hit.Distance - 4.775f) < 1e-3f, $"halfway between the poses of ticks 100 and 101 (got {hit.Distance})");
		}

		[Test]
		public void Query_FallsBackToTheWholeBody_WhenItCannotAnswer()
		{
			CharacterHitboxTracker tracker = BoundBody();
			tracker.Poses.Record(102u, HitPoseKey.Unknown);
			LogAssert.AreEqual(HitboxTestResult.NoTracks,
				HitboxQuery.Raycast(tracker, new RewindTarget(102u), new Vector3(10f, 1.25f, -5f), Vector3.forward, 20f, 0f, out _),
				"a pose the tracks do not cover (swimming, riding, dead) leaves the hit to the whole body");
			LogAssert.AreEqual(HitboxTestResult.NoTracks,
				HitboxQuery.Raycast((CharacterHitboxTracker)null, new RewindTarget(100u), Vector3.zero, Vector3.forward, 20f, 0f, out _),
				"a character with no tracks is hit whole");

			HitboxQuery.PerBoneHits = true;
			LogAssert.AreEqual(HitboxTestResult.NoTracks,
				HitboxQuery.Raycast(new StubCharacter(), new RewindTarget(100u), Vector3.zero, Vector3.forward, 20f, 0f, out _),
				"a character whose body carries no history is hit whole");
			HitboxQuery.PerBoneHits = false;
			LogAssert.AreEqual(HitboxTestResult.NoTracks,
				HitboxQuery.Raycast((ICharacter)null, new RewindTarget(100u), Vector3.zero, Vector3.forward, 20f, 0f, out _),
				"switched off, nothing is asked of the bones");
		}

		[Test]
		public void Query_AllocatesNothing()
		{
			CharacterHitboxTracker tracker = BoundBody();
			var target = new RewindTarget(101u, 0.5f);
			AllocationAssert.Nothing(() =>
			{
				HitboxQuery.Raycast(tracker, target, new Vector3(10f, 1.25f, -5f), Vector3.forward, 20f, 0f, out _);
				HitboxQuery.Raycast(tracker, target, new Vector3(10f, 0.5f, -5f), Vector3.forward, 20f, 0.1f, out _);
			}, "a per-bone ray against a rewound pose");
		}

		/// <summary>Poses worked out on several threads at once are those worked out on one: each thread works in arrays of its own.</summary>
		[Test]
		public void Evaluating_OnSeveralThreads_GivesWhatOneGives()
		{
			const int poses = 400;
			set.EnsureIndex();
			HitPoseKey KeyOf(int thread, int i) => new HitPoseKey
			{
				Base0 = (thread + i) % 2 == 0 ? HitPoseClip.Idle : HitPoseClip.Walk,
				Time0 = (i * 37 + thread * 11) % 100 / 100f,
			};
			HitboxCapsule[] Work(int thread)
			{
				var results = new HitboxCapsule[poses * 2];
				var capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
				for (int i = 0; i < poses; i++)
				{
					HitPoseKey key = KeyOf(thread, i);
					HitboxPoseEvaluator.Evaluate(set, key, capsules);
					results[i * 2] = capsules[0];
					results[i * 2 + 1] = capsules[1];
				}
				return results;
			}
			var together = new HitboxCapsule[4][];
			var thrown = new System.Exception[4];
			var threads = new System.Threading.Thread[4];
			for (int t = 0; t < 4; t++)
			{
				int thread = t;
				threads[t] = new System.Threading.Thread(() =>
				{
					try
					{
						together[thread] = Work(thread);
					}
					catch (System.Exception ex)
					{
						thrown[thread] = ex;
					}
				});
			}
			foreach (System.Threading.Thread thread in threads)
			{
				thread.Start();
			}
			foreach (System.Threading.Thread thread in threads)
			{
				thread.Join();
			}
			for (int t = 0; t < 4; t++)
			{
				LogAssert.IsNull(thrown[t], $"off the main thread: {thrown[t]}");
				HitboxCapsule[] alone = Work(t);
				for (int i = 0; i < alone.Length; i++)
				{
					LogAssert.IsTrue(alone[i].A.Equals(together[t][i].A) && alone[i].B.Equals(together[t][i].B) && alone[i].Hitbox == together[t][i].Hitbox,
						$"thread {t}, capsule {i}");
				}
			}
		}

		[Test]
		public void PoseModel_Step_AllocatesNothing()
		{
			var model = new HitPoseModel();
			model.Configure(set);
			var motion = new CharacterMotion { Velocity = new Vector3(0f, 0f, 3f), Grounded = true, StillWater = float.NaN };
			AllocationAssert.Nothing(() =>
			{
				model.Act(HitPoseAction.Attack);
				model.Step(in motion, false, false, 1f / 30f);
			}, "one tick of the server's pose twin");
		}
	}
}
