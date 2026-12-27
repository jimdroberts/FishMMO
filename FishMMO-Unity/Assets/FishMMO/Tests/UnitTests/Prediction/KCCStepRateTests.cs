using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Character movement the same in seconds at any tick rate (30 Hz and 20 Hz): a jump's height, the ground velocity's
	/// easing, the climb out of the water, and the ground probe over crests and ledges.
	/// </summary>
	/// <remarks>
	/// A real motor and controller (as <see cref="MountMotorTests"/>: no server and no character, so stamina is unmetered),
	/// with the playable characters' motor settings: a 0.3 m radius, a 0.25 m step, a 0.001 m extra ground distance, slopes
	/// to 60 degrees, ledge handling on.
	/// </remarks>
	[TestFixture]
	public class KCCStepRateTests
	{
		private const float Hz30 = 1f / 30f;
		private const float Hz20 = 1f / 20f;
		private const float CapsuleHeight = 1.6f;
		private const float CapsuleRadius = 0.3f;
		private const float StepHeight = 0.25f;
		private const float ExtraDistance = 0.001f;

		private readonly List<GameObject> scenery = new List<GameObject>();
		private GameObject host;
		private KinematicCharacterMotor motor;
		private KCCController controller;
		private StubMount mount;

		private sealed class StubMount : ICharacterMount
		{
			public MountMotion Motion;
			public bool Riding;
			public bool IsMounted => Riding;
			public bool TryGetMotion(out MountMotion motion)
			{
				motion = Riding ? Motion : default;
				return Riding;
			}
			public void Dismount() => Riding = false;
			public bool IsSheltered() => false;
			public ICharacter Character => null;
			public bool Initialized => true;
			public void InitializeOnce(ICharacter character) { }
			public void OnStartCharacter() { }
			public void OnStopCharacter() { }
		}

		[SetUp]
		public void SetUp()
		{
			mount = new StubMount();
			Physics.SyncTransforms();
			string left = string.Join(", ", System.Linq.Enumerable.Select(Physics.OverlapBox(Vector3.zero, new Vector3(20f, 10f, 60f)), collider => $"{collider.name} at {collider.transform.position}"));
			Assert.IsEmpty(left, "colliders another test left where these characters run");
		}

		[TearDown]
		public void TearDown()
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			foreach (GameObject go in scenery)
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
			scenery.Clear();
		}

		// ── Scenery ───────────────────────────────────────────────────────

		private void Box(string name, Vector3 position, Quaternion rotation, Vector3 scale)
		{
			GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
			box.name = "KCCStepRateTests " + name;
			box.transform.SetPositionAndRotation(position, rotation);
			box.transform.localScale = scale;
			scenery.Add(box);
			Physics.SyncTransforms();
		}

		/// <summary>Level ground, its top at y 0.</summary>
		private void FlatGround()
		{
			Box("Ground", new Vector3(0f, -0.5f, 0f), Quaternion.identity, new Vector3(400f, 1f, 400f));
		}

		/// <summary>A floor (top at y 0) ending in an edge at z 0, with ground <paramref name="drop"/> metres below beyond it.</summary>
		private void Ledge(float drop)
		{
			Box("Upper", new Vector3(0f, -0.5f, -50f), Quaternion.identity, new Vector3(20f, 1f, 100f));
			Box("Lower", new Vector3(0f, -drop - 0.5f, 0f), Quaternion.identity, new Vector3(400f, 1f, 400f));
		}

		/// <summary>A floor (top at y 0) whose edge at z 0 is the crest of a plane falling away at <paramref name="degrees"/>.</summary>
		private void Crest(float degrees)
		{
			Box("Top", new Vector3(0f, -0.5f, -50f), Quaternion.identity, new Vector3(20f, 1f, 100f));
			const float length = 40f;
			Quaternion tilt = Quaternion.Euler(degrees, 0f, 0f);
			// Placed so the near edge of the slope's top face is the crest itself, at the origin.
			Vector3 nearTopEdge = tilt * new Vector3(0f, 0.5f, -length * 0.5f);
			Box("Slope", -nearTopEdge, tilt, new Vector3(20f, 1f, length));
		}

		// ── Rider ─────────────────────────────────────────────────────────

		/// <summary>A character standing at <paramref name="at"/>, settled for ten ticks of <paramref name="dt"/>.</summary>
		private void Spawn(Vector3 at, float dt)
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			host = new GameObject("KCCStepRateTests Character");
			host.SetActive(false);
			int player = LayerMask.NameToLayer("Player");
			if (player >= 0)
			{
				host.layer = player;
			}
			host.AddComponent<CapsuleCollider>();
			Rigidbody body = host.AddComponent<Rigidbody>();
			body.isKinematic = true;
			body.useGravity = false;
			motor = host.AddComponent<KinematicCharacterMotor>();
			motor.MaxStableSlopeAngle = 60f;
			motor.MaxStepHeight = StepHeight;
			motor.MinRequiredStepDepth = 0.1f;
			motor.GroundDetectionExtraDistance = ExtraDistance;
			motor.CollidableLayers = Physics.DefaultRaycastLayers & ~(player >= 0 ? 1 << player : 0);
			motor.StableGroundLayers = motor.CollidableLayers;
			controller = host.AddComponent<KCCController>();
			controller.Motor = motor;
			controller.StableMovementSharpness = 10000f;
			controller.Facing = FacingMode.Movement;
			controller.MaxAirMoveSpeed = 4f;
			controller.AirAccelerationSpeed = 0f;
			controller.AirDrag = 0f;
			controller.JumpBufferTime = 0.1f;
			controller.CoyoteTime = 0.1f;
			controller.FullCapsuleHeight = CapsuleHeight;
			controller.CapsuleBaseOffset = CapsuleHeight * 0.5f;
			controller.MountOverride = mount;
			motor.CharacterController = controller;
			host.SetActive(true);
			// EditMode runs no Awake: the motor caches its transform and capsule there.
			typeof(KinematicCharacterMotor).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
				.Invoke(motor, null);
			motor.SetCapsuleDimensions(CapsuleRadius, CapsuleHeight, CapsuleHeight * 0.5f);
			// Awake clamped this to the default radius; the playable characters stand to their own radius.
			motor.MaxStableDistanceFromLedge = CapsuleRadius;
			motor.SetPhysicsScene(host.scene.GetPhysicsScene());
			motor.SetPosition(at);
			host.transform.position = at;
			Physics.SyncTransforms();
			Step(dt, 10, 0f, 0);
		}

		private void Step(float dt, int ticks, float forward, int flags)
		{
			for (int i = 0; i < ticks; i++)
			{
				int f = flags;
				f.EnableBit(KCCMoveFlags.IsActualData);
				var input = new KCCInputReplicateData(forward, 0f, f, motor.TransientPosition + Vector3.up * CapsuleHeight, Quaternion.identity);
				controller.SetInputs(ref input);
				motor.UpdatePhase1(dt);
				motor.UpdatePhase2(dt);
				host.transform.SetPositionAndRotation(motor.TransientPosition, motor.TransientRotation);
				Physics.SyncTransforms();
			}
		}

		private static int Flag(KCCMoveFlags flag)
		{
			int f = 0;
			f.EnableBit(flag);
			return f;
		}

		/// <summary>A horse at a sprint: 1.7 × the 6 m/s sprint, 10.2 m/s (0.51 m a tick at 20 Hz).</summary>
		private void RideAHorse()
		{
			mount.Motion = new MountMotion { GroundSpeedMultiplier = 1.7f };
			mount.Riding = true;
		}

		// ── Jump height ───────────────────────────────────────────────────

		/// <summary>The highest the feet rise over the floor in one jump straight up, and the vertical speed on landing.</summary>
		private float JumpApex(float dt, float airDrag, out float landingVerticalSpeed)
		{
			Spawn(Vector3.zero, dt);
			controller.AirDrag = airDrag;
			float floor = motor.TransientPosition.y;
			Step(dt, 1, 0f, Flag(KCCMoveFlags.Jump));
			float apex = motor.TransientPosition.y;
			bool landed = false;
			for (int i = 0; i < 200 && !landed; i++)
			{
				Step(dt, 1, 0f, 0);
				apex = Mathf.Max(apex, motor.TransientPosition.y);
				landed = i > 5 && motor.GroundingStatus.IsStableOnGround;
			}
			Assert.IsTrue(landed, $"at {1f / dt:F0} Hz the jump came back down");
			landingVerticalSpeed = motor.BaseVelocity.y;
			return apex - floor;
		}

		static float UngroundLift(float dt)
		{
			int ticks = Mathf.CeilToInt(0.1f / dt - 1e-4f);
			return ticks * KinematicCharacterController.KinematicCharacterMotor.MinimumGroundProbingDistance * 1.5f;
		}

		[Test]
		public void JumpApex_IsVSquaredOverTwoG_AtThirtyAndTwentyHertz()
		{
			FlatGround();
			float v0 = Constants.Character.JumpUpSpeed;
			float g = -Constants.Character.Gravity.y;
			float expected = v0 * v0 / (2f * g);
			float at30 = JumpApex(Hz30, 0f, out float landing30);
			float at20 = JumpApex(Hz20, 0f, out float landing20);
			// Under the old all-gravity-first step: 1.618 m at 30 Hz, 1.675 m at 20 Hz.
			// The motor also lifts the body 1.5 x its minimum ground probe every tick it is
			// forced off the ground (0.1 s of ticks): 3 lifts at 30 Hz, 2 at 20 Hz.
			float lift30 = UngroundLift(Hz30);
			float lift20 = UngroundLift(Hz20);
			TestContext.WriteLine($"apex 30 Hz {at30:F4}, 20 Hz {at20:F4}, v²/2g {expected:F4}, lifts {lift30:F4}/{lift20:F4}");
			Assert.That(at30, Is.EqualTo(expected + lift30).Within(0.005f), $"30 Hz: v²/2g plus the unground lift (20 Hz gave {at20:F4})");
			Assert.That(at20, Is.EqualTo(expected + lift20).Within(0.005f), "20 Hz: v²/2g plus the unground lift");
			Assert.That(at20, Is.EqualTo(at30).Within(0.01f), "the same jump at either rate");
			Assert.That(landing30, Is.EqualTo(0f).Within(1e-4f), "30 Hz: landed, no fall left in the velocity");
			Assert.That(landing20, Is.EqualTo(0f).Within(1e-4f), "20 Hz: landed, no fall left in the velocity");
		}

		[Test]
		public void JumpApex_WithThePrefabsAirDrag_IsTheSameAtThirtyAndTwentyHertz()
		{
			FlatGround();
			float v0 = Constants.Character.JumpUpSpeed;
			float g = -Constants.Character.Gravity.y;
			float at30 = JumpApex(Hz30, 0.1f, out _);
			float at20 = JumpApex(Hz20, 0.1f, out _);
			Assert.That(at20, Is.EqualTo(at30).Within(0.01f), "the same jump at either rate");
			Assert.That(at30, Is.LessThan(v0 * v0 / (2f * g)), "drag takes a little off the top");
			Assert.That(at30, Is.GreaterThan(1.4f), "but only a little");
		}

		/// <summary>
		/// The step that launches solved its ground before it launched, so its report still says it stands: the animation is
		/// told it is leaving, or the figure's feet are held to the ground it is rising from.
		/// </summary>
		[Test]
		public void TheStepThatLaunches_StillReportsGround_ButIsLeavingIt()
		{
			FlatGround();
			Spawn(Vector3.zero, Hz20);
			Assert.IsTrue(motor.GroundingStatus.FoundAnyGround, "standing");
			Assert.IsFalse(controller.IsLeavingGround, "standing still it leaves nothing");
			float floor = motor.TransientPosition.y;

			Step(Hz20, 1, 0f, Flag(KCCMoveFlags.Jump));
			Assert.Greater(motor.TransientPosition.y - floor, 0.2f, "it is already off the ground");
			Assert.IsTrue(motor.GroundingStatus.FoundAnyGround, "by its report it still stands");
			Assert.IsTrue(controller.IsLeavingGround, "but it is leaving");

			bool landed = false;
			for (int i = 0; i < 60 && !landed; i++)
			{
				Step(Hz20, 1, 0f, 0);
				landed = motor.GroundingStatus.FoundAnyGround;
				Assert.IsFalse(landed && controller.IsLeavingGround, "a landing is told as one on its own tick");
			}
			Assert.IsTrue(landed, "it came down");
		}

		// ── Ground velocity ───────────────────────────────────────────────

		[Test]
		public void GroundEasing_IsInstantAtThePrefabSharpness_AndCompoundsInSeconds()
		{
			Assert.AreEqual(1f, KCCController.Ease(10000f, Hz30), "the prefabs' 10000 is instant at 30 Hz");
			Assert.AreEqual(1f, KCCController.Ease(10000f, Hz20), "and at 20 Hz");
			float left30 = Mathf.Pow(1f - KCCController.Ease(20f, Hz30), 3f);
			float left20 = Mathf.Pow(1f - KCCController.Ease(20f, Hz20), 2f);
			Assert.That(left30, Is.EqualTo(Mathf.Exp(-2f)).Within(1e-5f), "a tenth of a second in three ticks");
			Assert.That(left20, Is.EqualTo(Mathf.Exp(-2f)).Within(1e-5f), "a tenth of a second in two ticks");
		}

		private float RunSpeedAfter(float dt, int ticks, float sharpness)
		{
			Spawn(Vector3.zero, dt);
			controller.StableMovementSharpness = sharpness;
			Step(dt, ticks, 1f, 0);
			return Vector3.ProjectOnPlane(motor.BaseVelocity, Vector3.up).magnitude;
		}

		[Test]
		public void GroundVelocity_ReachesTheSameSpeedInTheSameSeconds_AtThirtyAndTwentyHertz()
		{
			FlatGround();
			const float sharpness = 15f;
			// A tenth of a second from standing: 3 ticks at 30 Hz, 2 at 20 Hz. The old linear blend gave 3.5 and 3.75 m/s.
			float at30 = RunSpeedAfter(Hz30, 3, sharpness);
			float at20 = RunSpeedAfter(Hz20, 2, sharpness);
			float expected = Constants.Character.RunSpeed * (1f - Mathf.Exp(-sharpness * 0.1f));
			Assert.That(at30, Is.EqualTo(expected).Within(1e-3f), "30 Hz");
			Assert.That(at20, Is.EqualTo(expected).Within(1e-3f), "20 Hz");
		}

		// ── Climbing out of the water ─────────────────────────────────────

		[Test]
		public void SwimClimbOut_IsTwelveTicksAtThirtyHertz_AndEightAtTwenty()
		{
			Assert.That((int)KCCController.SwimClimbOutTicks(Hz30), Is.EqualTo(12), "0.4 s at 30 Hz, as the old fixed count");
			Assert.That((int)KCCController.SwimClimbOutTicks(Hz20), Is.EqualTo(8), "0.4 s at 20 Hz");
			Assert.That((int)KCCController.SwimClimbOutTicks(0f), Is.EqualTo(12), "no clock yet counts as 30 Hz");
		}

		// ── Ground probe: crests and ledges ───────────────────────────────

		[Test]
		public void CrestProbeExtension_IsWhatTheSteepestSlopeFallsPastTheFixedReach_UpToTheCap()
		{
			float fixedReach = Mathf.Max(CapsuleRadius, StepHeight) + ExtraDistance;
			Assert.AreEqual(0f, KCCController.CrestProbeExtension(Constants.Character.RunSpeed, Hz30, 60f, fixedReach, 0.25f),
				"a run at 30 Hz falls 0.23 m: the fixed 0.301 m covers it");
			Assert.That(KCCController.CrestProbeExtension(Constants.Character.SprintSpeed, Hz20, 60f, fixedReach, 0.25f),
				Is.EqualTo(Constants.Character.SprintSpeed * Hz20 * Mathf.Tan(60f * Mathf.Deg2Rad) - fixedReach).Within(1e-4f),
				"a sprint at 20 Hz falls 0.52 m: the probe reaches the 0.22 m past the fixed reach");
			Assert.AreEqual(0.25f, KCCController.CrestProbeExtension(20f, Hz20, 60f, fixedReach, 0.25f), "a charge: capped");
			Assert.AreEqual(0f, KCCController.CrestProbeExtension(20f, Hz20, 60f, fixedReach, 0f), "no cap: the fixed probe");
			Assert.AreEqual(0f, KCCController.CrestProbeExtension(0f, Hz20, 60f, fixedReach, 0.25f), "standing still");
		}

		[Test]
		public void GroundProbe_IsTheAuthoredDistancePlusTheReach_NeverCompounded()
		{
			FlatGround();
			RideAHorse();
			Spawn(Vector3.zero, Hz20);
			int sprint = Flag(KCCMoveFlags.Sprint);
			Step(Hz20, 30, 1f, sprint);
			Assert.That(motor.GroundDetectionExtraDistance, Is.EqualTo(ExtraDistance + controller.CrestProbeCap).Within(1e-6f),
				"a sprinting horse at 20 Hz reaches the full cap past the authored distance");
			Step(Hz20, 10, 0f, 0);
			Assert.AreEqual(ExtraDistance, motor.GroundDetectionExtraDistance, "standing again: the authored distance, nothing left over");
		}

		/// <summary>
		/// Rides at a sprint from <paramref name="startZ"/> over the crest at z 0 and on down the slope; false at the first tick
		/// the motor's probe found no stable ground.
		/// </summary>
		private bool CrossesCrestGrounded(float dt, float startZ, float? cap)
		{
			Spawn(new Vector3(0f, 0f, startZ), dt);
			if (cap.HasValue)
			{
				controller.CrestProbeCap = cap.Value;
			}
			int sprint = Flag(KCCMoveFlags.Sprint);
			for (int i = 0; i < 30 && motor.TransientPosition.z < 3f; i++)
			{
				Step(dt, 1, 1f, sprint);
				if (!motor.GroundingStatus.IsStableOnGround)
				{
					return false;
				}
			}
			Assert.That(motor.TransientPosition.z, Is.GreaterThanOrEqualTo(3f), "rode past the crest");
			return true;
		}

		[Test]
		public void SprintingHorseOverACrest_AtTwentyHertz_StaysOnTheGround()
		{
			// Level ground breaking into a 50 degree slope. At 0.51 m a tick the move can end up to half a metre past the crest,
			// where the slope lies up to 0.44 m under the capsule: past the motor's fixed 0.301 m probe, within the reach.
			Crest(50f);
			RideAHorse();
			int lostByFixedProbe = 0;
			for (int phase = 0; phase < 6; phase++)
			{
				// Six starts 0.085 m apart: the tick that crosses the crest ends 0.08 to 0.505 m past it.
				float startZ = -4f + phase * 0.085f;
				Assert.IsTrue(CrossesCrestGrounded(Hz20, startZ, null), $"start z {startZ:F3}: the horse kept to the ground over the crest");
				if (!CrossesCrestGrounded(Hz20, startZ, 0f))
				{
					lostByFixedProbe++;
				}
			}
			Assert.That(lostByFixedProbe, Is.GreaterThan(0), "the fixed probe alone loses this crest at 20 Hz: the case the reach is for");
		}

		/// <summary>Moves from <paramref name="startZ"/> off the ledge at z 0; asserts the character fell and landed below.</summary>
		private void AssertFallsOffLedge(float dt, float drop, float startZ, int flags)
		{
			Spawn(new Vector3(0f, 0f, startZ), dt);
			int airborneTicks = 0;
			bool landedBelow = false;
			for (int i = 0; i < 120 && !landedBelow; i++)
			{
				Step(dt, 1, 1f, flags);
				if (motor.TransientPosition.z <= 0f)
				{
					continue;
				}
				if (!motor.GroundingStatus.IsStableOnGround)
				{
					airborneTicks++;
				}
				else if (motor.TransientPosition.y < -drop + 0.05f)
				{
					landedBelow = true;
				}
				else
				{
					Assert.That(airborneTicks, Is.EqualTo(0), $"start z {startZ:F2}: stood again in mid-air at y {motor.TransientPosition.y:F3}");
				}
			}
			Assert.IsTrue(landedBelow, $"start z {startZ:F2}: came down on the ground below");
			// 0.7 m takes about 0.32 s to fall: six ticks at 20 Hz. A snap down the drop would take none.
			Assert.That(airborneTicks, Is.GreaterThanOrEqualTo(3), $"start z {startZ:F2}: fell, rather than being snapped down the drop");
		}

		[Test]
		public void RunningOffALedge_AtTwentyHertz_StillFalls()
		{
			// 0.7 m: deeper than the probe's longest reach (0.301 + 0.25 m).
			Ledge(0.7f);
			for (int phase = 0; phase < 4; phase++)
			{
				AssertFallsOffLedge(Hz20, 0.7f, -2f + phase * 0.05f, 0);
			}
		}

		[Test]
		public void SprintingHorseOffALedge_AtTwentyHertz_StillFalls()
		{
			// Fast enough to clear the edge within one tick, where only the probe's reach decides.
			Ledge(0.7f);
			RideAHorse();
			for (int phase = 0; phase < 6; phase++)
			{
				AssertFallsOffLedge(Hz20, 0.7f, -4f + phase * 0.085f, Flag(KCCMoveFlags.Sprint));
			}
		}
	}
}
