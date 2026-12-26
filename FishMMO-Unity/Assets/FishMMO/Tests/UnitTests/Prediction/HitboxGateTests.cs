using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The gate for per-bone hits: the humanoid's baked hitbox tracks against its own animated bones, through a scripted
	/// run of everything its body does that the tracks cover; and the server's pose twin against the body it mirrors.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>How it measures.</b> The model is baked here, in memory, by the same baker a build runs. A real
	/// <see cref="CharacterBody"/> is then driven frame by frame (Pose, then its graph evaluated by hand), and every frame
	/// the tracks are evaluated at the pose the body reports it is showing and set against capsules measured off the
	/// animated bones themselves, with the same radii.
	/// </para>
	/// <para>
	/// <b>The tolerance, stated.</b> Every capsule end within <see cref="MaxEndError"/> of its bone on every frame, the
	/// 99th percentile of the frames' worst within <see cref="P99EndError"/>, every frame showing a single clip within
	/// <see cref="SingleClipEndError"/>, the mean within <see cref="MeanEndError"/>; and of <see cref="RaysPerFrame"/> rays a frame aimed through and around the
	/// body, at least <see cref="RayAgreement"/> answer the same (which bone, or a miss) against the tracks as against the
	/// bones. The sources of difference it bounds: the bake's 30 Hz frames, joint rotations blended where the graph blends
	/// muscles, the key keeping three whole-body clips (a fourth's share is dropped), and the arms layer laid on per joint.
	/// </para>
	/// <para>
	/// <b>What it does not settle.</b> That a live observer's body plays the same key the server derives: the twin test
	/// below pins the bookkeeping on identical input, but live input differs (each peer's stride starts where it first saw
	/// the character, until the character stops; the idle's breathing never re-anchors). The debug view
	/// (<c>/gm hitboxes</c>) is how that is judged in play.
	/// </para>
	/// </remarks>
	[TestFixture]
	public class HitboxGateTests
	{
		private const string ModelPrefab = "Assets/Prefabs/Client/Models/HumanoidMale/HumanoidMale.prefab";
		private const float Dt = 1f / 60f;

		/// <summary>
		/// Largest distance, metres, any capsule end may be from its bone on any frame. Reached only in the few frames of a
		/// crossfade between unlike clips (a run taking off into a jump), where the graph blends muscles and the tracks blend
		/// joint rotations; measured at 14.4 cm, a foot at the top of a jump.
		/// </summary>
		public const float MaxEndError = 0.15f;

		/// <summary>The 99th percentile, over frames, of each frame's worst capsule end, metres (measured 10.5 cm).</summary>
		public const float P99EndError = 0.12f;

		/// <summary>
		/// Largest distance, metres, on a frame showing a single clip: what the bake alone answers for (its frames, its foot
		/// IK, the clip time between them); measured 3.25 cm.
		/// </summary>
		public const float SingleClipEndError = 0.04f;

		/// <summary>Largest mean distance, metres, over every capsule end of every frame (measured 0.68 cm).</summary>
		public const float MeanEndError = 0.01f;

		/// <summary>Rays cast per sampled frame for the agreement measure.</summary>
		public const int RaysPerFrame = 48;

		/// <summary>The share of rays that must answer the same against the tracks as against the bones (measured 98.6%).</summary>
		public const float RayAgreement = 0.98f;

		private GameObject root;
		private HitboxTrackSet baked;
		private CharacterBody body;
		private HitboxTrackBaker.Rig rig;
		private CharacterAnimationSet animations;

		[SetUp]
		public void SetUp()
		{
			GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefab);
			LogAssert.IsNotNull(prefab, ModelPrefab);
			baked = HitboxTrackBaker.Bake(prefab, out string problem);
			LogAssert.IsNotNull(baked, "the humanoid bakes: " + problem);

			root = new GameObject("HitboxGateTests");
			Object.Instantiate(prefab, root.transform);
			CharacterModel model = root.GetComponentInChildren<CharacterModel>(true);
			LogAssert.IsNotNull(model, "the humanoid carries its CharacterModel");
			animations = model.Animations;
			Animator animator = model.GetComponent<Animator>();
			/* As the baker does, and as a client does for its own character: the model imports culling its bone updates
			 * while unseen, and nothing is seen in an edit-mode test, so without this the bones never move and the gate
			 * compares a statue with a statue. */
			animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			body = CharacterBody.Create(animator, animations, "HitboxGateTests");
			LogAssert.IsNotNull(body, "the humanoid is animated");
			rig = HitboxTrackBaker.Resolve(animator);
		}

		[TearDown]
		public void TearDown()
		{
			body?.Dispose();
			if (root != null)
			{
				Object.DestroyImmediate(root);
			}
			if (baked != null)
			{
				Object.DestroyImmediate(baked);
			}
		}

		// ── The script: everything the tracks cover ──

		private struct Phase
		{
			public float Seconds;
			public Vector3 Velocity;
			public bool Grounded;
			public HitPoseAction Action;

			public Phase(float seconds, Vector3 velocity, bool grounded = true, HitPoseAction action = HitPoseAction.None)
			{
				Seconds = seconds;
				Velocity = velocity;
				Grounded = grounded;
				Action = action;
			}
		}

		/// <summary>Stand, walk, run, sprint, stop, cast, swing both hands, guard, parry, roll, jump and land.</summary>
		private static readonly Phase[] Script =
		{
			new Phase(0.5f, Vector3.zero),
			new Phase(1.2f, new Vector3(0f, 0f, 1.2f)),
			new Phase(1.2f, new Vector3(0f, 0f, 3f)),
			new Phase(1.0f, new Vector3(0f, 0f, 6f)),
			new Phase(1.0f, Vector3.zero),
			new Phase(0.8f, Vector3.zero, true, HitPoseAction.Cast),
			new Phase(0.6f, new Vector3(0f, 0f, 1.5f), true, HitPoseAction.Attack),
			new Phase(0.6f, new Vector3(0f, 0f, 1.5f), true, HitPoseAction.Attack),
			new Phase(0.8f, Vector3.zero, true, HitPoseAction.Block),
			new Phase(0.4f, Vector3.zero, true, HitPoseAction.Unblock),
			new Phase(0.6f, Vector3.zero, true, HitPoseAction.Deflect),
			new Phase(1.2f, new Vector3(0f, 0f, 4f), true, HitPoseAction.Roll),
			new Phase(0.3f, new Vector3(0f, 3f, 3f), false),
			new Phase(0.3f, new Vector3(0f, 0f, 3f), false),
			new Phase(0.4f, new Vector3(0f, -4f, 3f), false),
			new Phase(0.8f, new Vector3(0f, 0f, 2f)),
			new Phase(1.0f, Vector3.zero),
		};

		private static void ActOn(CharacterBody body, HitPoseAction action)
		{
			switch (action)
			{
				case HitPoseAction.Attack: body.Punch(); break;
				case HitPoseAction.Cast: body.Cast(); break;
				case HitPoseAction.Block: body.SetBlocking(true); break;
				case HitPoseAction.Unblock: body.SetBlocking(false); break;
				case HitPoseAction.Roll: body.Roll(); break;
				case HitPoseAction.Deflect: body.Deflect(); break;
			}
		}

		/// <summary>
		/// Runs the script, calling <paramref name="frame"/> after each evaluated frame with the frame's index, the script
		/// phase it is in, and the twin's key.
		/// </summary>
		private void Run(System.Action<int, int, HitPoseKey> frame)
		{
			var twin = new HitPoseModel { PunchSideKnown = true };
			twin.Configure(baked);
			int index = 0;
			for (int p = 0; p < Script.Length; p++)
			{
				Phase phase = Script[p];
				ActOn(body, phase.Action);
				twin.Act(phase.Action);
				var motion = new CharacterMotion { Velocity = phase.Velocity, Grounded = phase.Grounded, StillWater = float.NaN };
				for (float t = 0f; t < phase.Seconds; t += Dt)
				{
					body.Pose(in motion, Dt);
					body.Evaluate(Dt);
					twin.Step(in motion, false, false, Dt);
					frame(index++, p, twin.Key);
				}
			}
		}

		// ── The tests ──

		[Test]
		public void Bake_HumanoidMale_CoversEverySlotTheBodyPlays()
		{
			LogAssert.IsTrue(baked.IsUsable, "a usable set");
			LogAssert.IsTrue(!string.IsNullOrEmpty(baked.ModelKey), "named by its avatar");
			LogAssert.AreEqual(13, baked.Hitboxes.Length, "the humanoid maps every hitbox bone");
			for (int input = 0; input < CharacterBody.Inputs; input++)
			{
				HitboxClipTrack track = baked.Track(CharacterBody.ClipOfInput(input));
				LogAssert.IsNotNull(track, $"whole-body slot {CharacterBody.ClipOfInput(input)} has a track");
				LogAssert.AreEqual(track.Frames * baked.Stride, track.Data.Length, $"{track.Clip}: every frame is stored");
			}
			for (int input = 0; input < CharacterBody.ArmInputs; input++)
			{
				bool has = CharacterBody.ResolveArmsClip(animations, input) != null;
				LogAssert.AreEqual(has, baked.Track(CharacterBody.ClipOfArmsInput(input)) != null,
					$"arms slot {CharacterBody.ClipOfArmsInput(input)} is baked exactly when the set has its clip");
			}
			foreach (HitboxClipTrack track in baked.Clips)
			{
				TestContext.WriteLine($"[Hitbox gate] motion {track.Clip}: {HitboxTrackBaker.Motion(baked, track) * 100f:F1} cm over {track.Frames} frames.");
			}
			foreach (HitPoseClip moving in new[] { HitPoseClip.Walk, HitPoseClip.Run, HitPoseClip.PunchRight, HitPoseClip.PunchLeft, HitPoseClip.Roll })
			{
				float motion = HitboxTrackBaker.Motion(baked, baked.Track(moving));
				LogAssert.IsTrue(motion >= MinimumPunch, $"{moving}'s baked capsules move ({motion * 100f:F1} cm): a static bake is a failed bake");
			}
			TestContext.WriteLine($"[Hitbox gate] {baked.Clips.Length} tracks, {TotalFloats(baked) * 4 / 1024} KB, walk {baked.WalkSpeed:F2} m/s, run {baked.RunSpeed:F2} m/s.");
		}

		private static int TotalFloats(HitboxTrackSet set)
		{
			int total = 0;
			foreach (HitboxClipTrack track in set.Clips)
			{
				total += track.Data.Length;
			}
			return total;
		}

		[Test]
		public void PoseTwin_NamesTheSamePoseAsTheBody()
		{
			int frames = 0;
			int mismatches = 0;
			string first = null;
			Run((index, phase, twinKey) =>
			{
				frames++;
				HitPoseKey bodyKey = body.CurrentHitPoseKey();
				if (!SameKey(bodyKey, twinKey, out string why))
				{
					mismatches++;
					first ??= $"frame {index}: {why}";
				}
			});
			TestContext.WriteLine($"[Hitbox gate] twin: {frames - mismatches}/{frames} frames name the body's pose.");
			LogAssert.AreEqual(0, mismatches, "the twin names the body's pose on every frame; first difference " + first);
		}

		[Test]
		public void BakedTracks_AgreeWithTheAnimatedBones()
		{
			var capsules = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			var actual = new HitboxCapsule[HitboxPoseEvaluator.MaxCapsules];
			var random = new System.Random(1234);
			float worst = 0f;
			string worstAt = null;
			double sum = 0d;
			int ends = 0;
			int rays = 0;
			int agreed = 0;
			int frames = 0;
			// How far each capsule end travels within each phase, on the bones and on the tracks (non-vacuity).
			int hitboxCount = rig.Definitions.Length;
			var phaseStartBones = new Vector3[hitboxCount * 2];
			var phaseStartTracks = new Vector3[hitboxCount * 2];
			var boneTravel = new float[Script.Length, hitboxCount];
			var trackTravel = new float[Script.Length, hitboxCount];
			int lastPhase = -1;
			var phaseWorst = new float[Script.Length];
			var frameWorst = new System.Collections.Generic.List<float>(1024);
			float singleWorst = 0f, blendWorst = 0f;
			int singleFrames = 0;
			Run((index, phase, twinKey) =>
			{
				HitPoseKey key = body.CurrentHitPoseKey();
				int count = HitboxPoseEvaluator.Evaluate(baked, key, capsules);
				LogAssert.IsTrue(count > 0, $"frame {index}: every pose in the script is covered");
				frames++;
				int n = rig.Definitions.Length;
				float thisFrame = 0f;
				for (int h = 0; h < n; h++)
				{
					rig.Capsule(h, out Vector3 a, out Vector3 b);
					actual[h] = new HitboxCapsule(a, b, rig.Definitions[h].Radius, h);
					float ea = (capsules[h].A - a).magnitude;
					float eb = (capsules[h].B - b).magnitude;
					sum += ea + eb;
					ends += 2;
					if (phase != lastPhase)
					{
						phaseStartBones[h * 2] = a;
						phaseStartBones[h * 2 + 1] = b;
						phaseStartTracks[h * 2] = capsules[h].A;
						phaseStartTracks[h * 2 + 1] = capsules[h].B;
					}
					boneTravel[phase, h] = Mathf.Max(boneTravel[phase, h], Mathf.Max((a - phaseStartBones[h * 2]).magnitude, (b - phaseStartBones[h * 2 + 1]).magnitude));
					trackTravel[phase, h] = Mathf.Max(trackTravel[phase, h], Mathf.Max((capsules[h].A - phaseStartTracks[h * 2]).magnitude, (capsules[h].B - phaseStartTracks[h * 2 + 1]).magnitude));
					float e = Mathf.Max(ea, eb);
					thisFrame = Mathf.Max(thisFrame, e);
					phaseWorst[phase] = Mathf.Max(phaseWorst[phase], e);
					if (e > worst)
					{
						worst = e;
						worstAt = $"frame {index}, {rig.Definitions[h].Name}, key {Describe(key)}";
					}
				}
				lastPhase = phase;
				frameWorst.Add(thisFrame);
				// One clip showing (the others under 1%, no arms): what the bake alone is answerable for.
				if (key.Weight1 < 0.01f && key.Weight2 < 0.01f && key.ArmsWeight < 0.01f)
				{
					singleFrames++;
					singleWorst = Mathf.Max(singleWorst, thisFrame);
				}
				else
				{
					blendWorst = Mathf.Max(blendWorst, thisFrame);
				}
				if (index % 6 != 0)
				{
					return;
				}
				// Rays from a ring 3 m out, aimed at random points in a box round the body: through it, past it, and grazing it.
				for (int r = 0; r < RaysPerFrame; r++)
				{
					float bearing = (float)(random.NextDouble() * Mathf.PI * 2d);
					Vector3 origin = new Vector3(Mathf.Cos(bearing) * 3f, (float)random.NextDouble() * 2f, Mathf.Sin(bearing) * 3f);
					Vector3 aim = new Vector3((float)(random.NextDouble() - 0.5d) * 0.9f, (float)random.NextDouble() * 1.9f, (float)(random.NextDouble() - 0.5d) * 0.9f);
					Vector3 direction = (aim - origin).normalized;
					HitboxTestResult tracks = HitboxQuery.Nearest(baked, capsules, count, origin, direction, 10f, 0f, out HitboxHit tracksHit);
					HitboxTestResult bones = HitboxQuery.Nearest(baked, actual, n, origin, direction, 10f, 0f, out HitboxHit bonesHit);
					rays++;
					if (tracks == bones && (tracks == HitboxTestResult.Miss || tracksHit.Hitbox == bonesHit.Hitbox))
					{
						agreed++;
					}
				}
			});
			float mean = (float)(sum / Mathf.Max(1, ends));
			frameWorst.Sort();
			float p95 = frameWorst[(int)(frameWorst.Count * 0.95f)];
			float p99 = frameWorst[(int)(frameWorst.Count * 0.99f)];
			var perPhase = new System.Text.StringBuilder();
			for (int i = 0; i < Script.Length; i++)
			{
				perPhase.Append(i == 0 ? "" : ", ").Append(i).Append(':').Append((phaseWorst[i] * 100f).ToString("F1"));
			}
			TestContext.WriteLine($"[Hitbox gate] single-clip frames {singleFrames}: worst {singleWorst * 100f:F2} cm; blended frames worst {blendWorst * 100f:F1} cm.");
			TestContext.WriteLine($"[Hitbox gate] worst capsule end per frame: p95 {p95 * 100f:F1} cm, p99 {p99 * 100f:F1} cm; worst per script phase (cm) {perPhase}.");
			float agreement = rays > 0 ? agreed / (float)rays : 0f;
			TestContext.WriteLine($"[Hitbox gate] {frames} frames: capsule ends max {worst * 100f:F1} cm ({worstAt}), mean {mean * 100f:F2} cm; " +
				$"rays {agreed}/{rays} agree ({agreement * 100f:F1}%).");
			// Not vacuous: the bones really move through the script, and the tracks move with them.
			const int RunPhase = 2, FirstPunch = 6;
			int leftFoot = Index(HumanBodyBones.LeftFoot), leftForearm = Index(HumanBodyBones.LeftLowerArm), rightForearm = Index(HumanBodyBones.RightLowerArm);
			float punchBones = Mathf.Max(boneTravel[FirstPunch, leftForearm], boneTravel[FirstPunch, rightForearm]);
			float punchTracks = Mathf.Max(trackTravel[FirstPunch, leftForearm], trackTravel[FirstPunch, rightForearm]);
			TestContext.WriteLine($"[Hitbox gate] travel while running: left foot bones {boneTravel[RunPhase, leftFoot] * 100f:F1} cm, tracks {trackTravel[RunPhase, leftFoot] * 100f:F1} cm; " +
				$"first punch forearm bones {punchBones * 100f:F1} cm, tracks {punchTracks * 100f:F1} cm.");
			LogAssert.IsTrue(boneTravel[RunPhase, leftFoot] >= MinimumStride, $"the animated foot swings at least {MinimumStride * 100f:F0} cm while running (it moved {boneTravel[RunPhase, leftFoot] * 100f:F1} cm): a body that does not animate makes this gate meaningless");
			LogAssert.IsTrue(trackTravel[RunPhase, leftFoot] >= MinimumStride, $"and so does the baked foot (it moved {trackTravel[RunPhase, leftFoot] * 100f:F1} cm)");
			LogAssert.IsTrue(punchBones >= MinimumPunch, $"a punch moves an animated forearm at least {MinimumPunch * 100f:F0} cm (it moved {punchBones * 100f:F1} cm)");
			LogAssert.IsTrue(punchTracks >= MinimumPunch, $"and the baked one (it moved {punchTracks * 100f:F1} cm)");
			LogAssert.IsTrue(worst <= MaxEndError, $"every capsule end within {MaxEndError * 100f:F0} cm of its bone (worst {worst * 100f:F1} cm at {worstAt})");
			LogAssert.IsTrue(p99 <= P99EndError, $"99% of frames have every capsule end within {P99EndError * 100f:F0} cm (was {p99 * 100f:F1} cm)");
			LogAssert.IsTrue(singleFrames > 60, $"the script shows single clips on enough frames to judge the bake ({singleFrames})");
			LogAssert.IsTrue(singleWorst <= SingleClipEndError, $"a frame showing one clip is within {SingleClipEndError * 100f:F0} cm of the bones (worst {singleWorst * 100f:F2} cm)");
			LogAssert.IsTrue(mean <= MeanEndError, $"mean end error within {MeanEndError * 100f:F1} cm (was {mean * 100f:F2} cm)");
			LogAssert.IsTrue(agreement >= RayAgreement, $"at least {RayAgreement * 100f:F0}% of rays agree (was {agreement * 100f:F1}%)");
		}

		/// <summary>The least a foot travels within the running phase, metres, for the gate to count as animated.</summary>
		public const float MinimumStride = 0.2f;

		/// <summary>The least a forearm travels within a punch, metres.</summary>
		public const float MinimumPunch = 0.1f;

		private int Index(HumanBodyBones from)
		{
			for (int i = 0; i < rig.Definitions.Length; i++)
			{
				if (rig.Definitions[i].From == from)
				{
					return i;
				}
			}
			Assert.Fail($"the rig has no hitbox from {from}");
			return -1;
		}

		// ── Comparing keys ──

		private bool SameKey(HitPoseKey a, HitPoseKey b, out string why)
		{
			why = null;
			if (a.Base0 != b.Base0 || a.Base1 != b.Base1 || a.Base2 != b.Base2 || a.Arms != b.Arms || a.ArmsAlternate != b.ArmsAlternate)
			{
				why = $"body {Describe(a)} vs twin {Describe(b)}";
				return false;
			}
			if (!Close(a.Weight1, b.Weight1) || !Close(a.Weight2, b.Weight2) || !Close(a.ArmsWeight, b.ArmsWeight) ||
				!SameTime(a.Base0, a.Time0, b.Time0) || !SameTime(a.Base1, a.Time1, b.Time1) || !SameTime(a.Base2, a.Time2, b.Time2) ||
				!SameTime(a.Arms, a.ArmsTime, b.ArmsTime))
			{
				why = $"body {Describe(a)} vs twin {Describe(b)}";
				return false;
			}
			return true;
		}

		private static bool Close(float a, float b) => Mathf.Abs(a - b) <= 1e-3f;

		/// <summary>Times compared as the sampler reads them: wrapped for a looping clip, clamped otherwise.</summary>
		private bool SameTime(HitPoseClip clip, float a, float b)
		{
			if (clip == HitPoseClip.None)
			{
				return true;
			}
			HitboxClipTrack track = baked.Track(clip);
			if (track == null)
			{
				return Close(a, b);
			}
			if (track.Loop)
			{
				float d = Mathf.Abs(Mathf.Repeat(a, 1f) - Mathf.Repeat(b, 1f));
				return Mathf.Min(d, 1f - d) <= 1e-3f;
			}
			return Close(Mathf.Clamp01(a), Mathf.Clamp01(b));
		}

		private static string Describe(HitPoseKey k)
		{
			return k.IsKnown
				? $"{k.Base0}@{k.Time0:F3}+{k.Base1}@{k.Time1:F3}x{k.Weight1:F3}+{k.Base2}@{k.Time2:F3}x{k.Weight2:F3} arms {k.Arms}@{k.ArmsTime:F3}x{k.ArmsWeight:F3}"
				: "unknown";
		}
	}
}
