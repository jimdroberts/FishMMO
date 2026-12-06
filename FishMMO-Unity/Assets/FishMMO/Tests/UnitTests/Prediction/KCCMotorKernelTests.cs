using System;
using System.Collections.Generic;
using System.Threading;
using FishMMO.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;
using StubCharacter = FishMMO.UnitTests.Harness.StubCharacter;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The motor step kernel (<see cref="KCCMotorKernel"/>) against the movement step as the replicate ran it before the
	/// kernel: the input applied to the controller first, then the water tick, the platform's carry and the step's pose
	/// capture, then the motor's two phases. The kernel applies the input after the capture, inside the step (where a held
	/// server step runs it on a job worker); over random inputs every tick's pose, velocity and reconciled state must be the
	/// same bit for bit.
	/// </summary>
	/// <remarks>
	/// A bare motor and controller on a ground plane with a stub mount (as <see cref="MountMotorTests"/>): no server and no
	/// character, so stamina is unmetered. Each path runs on a fresh rider spawned at the same place, one after the other,
	/// so the two never share a physics query.
	/// </remarks>
	[TestFixture]
	public class KCCMotorKernelTests
	{
		private const float Dt = 1f / 30f;
		private const float CapsuleHeight = 1.6f;
		private const int Ticks = 480;

		private GameObject ground;
		private GameObject ramp;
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

		/// <summary>One tick's input, drawn once and fed to both paths.</summary>
		private struct TickInput
		{
			public float Forward, Right;
			public int Flags;
			public Vector3 Aim;
			public short HeadingOffset;
			public bool Suppressed;
			public Vector3 PlatformVelocity;
			public float PlatformTurn;
			public bool Riding;
		}

		/// <summary>What one tick left behind.</summary>
		private struct Snapshot
		{
			public Vector3 Position, BaseVelocity, Velocity, TransformPosition, Eye;
			public Quaternion Rotation, TransformRotation;
			public KinematicCharacterMotorState State;
		}

		[SetUp]
		public void SetUp()
		{
			ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
			ground.name = "KCCMotorKernelTests Ground";
			ground.transform.position = new Vector3(0f, -0.5f, 0f);
			ground.transform.localScale = new Vector3(400f, 1f, 400f);
			// A slope and a step to walk into, so the step's ground solving and sweeps do real work.
			ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
			ramp.name = "KCCMotorKernelTests Ramp";
			ramp.transform.position = new Vector3(0f, 0f, 6f);
			ramp.transform.rotation = Quaternion.Euler(-20f, 0f, 0f);
			ramp.transform.localScale = new Vector3(8f, 1f, 8f);
			mount = new StubMount { Motion = new MountMotion { GroundSpeedMultiplier = 1.6f, JumpHeightMultiplier = 1.5f } };
			Physics.SyncTransforms();
		}

		[TearDown]
		public void TearDown()
		{
			foreach (GameObject go in new[] { host, ground, ramp })
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
		}

		/// <summary>A rider at the origin, set up as a playable character's motor.</summary>
		private void Spawn(FacingMode facing)
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			mount.Riding = false;
			host = new GameObject("KCCMotorKernelTests Rider");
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
			motor.MaxStepHeight = 0.25f;
			motor.MinRequiredStepDepth = 0.1f;
			motor.CollidableLayers = Physics.DefaultRaycastLayers & ~(player >= 0 ? 1 << player : 0);
			motor.StableGroundLayers = motor.CollidableLayers;
			controller = host.AddComponent<KCCController>();
			controller.Motor = motor;
			controller.StableMovementSharpness = 15f;
			controller.Facing = facing;
			controller.MaxAirMoveSpeed = 4f;
			controller.AirAccelerationSpeed = 2.5f;
			controller.AirDrag = 0.1f;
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
			motor.SetCapsuleDimensions(0.4f, CapsuleHeight, CapsuleHeight * 0.5f);
			motor.SetPhysicsScene(host.scene.GetPhysicsScene());
			motor.SetPosition(Vector3.zero);
			host.transform.position = Vector3.zero;
			Physics.SyncTransforms();
		}

		/// <summary>The inputs of a run: sticks, flags, aims and offsets as the wire carries them, gates and carries now and then.</summary>
		private static TickInput[] DrawInputs(int seed)
		{
			var random = new Random(seed);
			float[] axes = { -1f, -0.5f, 0f, 0f, 0.3f, 0.75f, 1f, 1f };
			var inputs = new TickInput[Ticks];
			bool riding = false;
			for (int i = 0; i < inputs.Length; i++)
			{
				int flags = 0;
				flags.EnableBit(KCCMoveFlags.IsActualData);
				if (random.Next(12) == 0)
				{
					flags.EnableBit(KCCMoveFlags.Jump);
				}
				if (random.Next(6) == 0)
				{
					flags.EnableBit(KCCMoveFlags.Crouch);
				}
				if (random.Next(3) == 0)
				{
					flags.EnableBit(KCCMoveFlags.Sprint);
				}
				if (random.Next(10) == 0)
				{
					flags.EnableBit(KCCMoveFlags.Ascend);
				}
				// Look around, now and then nearly straight up or down (the rotation's other branch).
				float yaw = (float)(random.NextDouble() * 360.0);
				float pitch = random.Next(10) == 0 ? (random.Next(2) == 0 ? 89.9f : -89.9f) : (float)(random.NextDouble() * 140.0 - 70.0);
				Vector3 aim = AimDirectionCompression.Quantize(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
				if (random.Next(40) == 0)
				{
					// A default input's aim.
					aim = Vector3.zero;
				}
				if (i % 60 == 0)
				{
					riding = !riding;
				}
				inputs[i] = new TickInput
				{
					Forward = MoveAxisCompression.Quantize(random.Next(5) == 0 ? (float)(random.NextDouble() * 2.0 - 1.0) : axes[random.Next(axes.Length)]),
					Right = MoveAxisCompression.Quantize(random.Next(5) == 0 ? (float)(random.NextDouble() * 2.0 - 1.0) : axes[random.Next(axes.Length)]),
					Flags = flags,
					Aim = aim,
					HeadingOffset = random.Next(3) == 0 ? (short)0 : AimConvergence.EncodeHeadingOffset((float)(random.NextDouble() * 120.0 - 60.0)),
					Suppressed = random.Next(15) == 0,
					PlatformVelocity = random.Next(8) == 0 ? new Vector3((float)(random.NextDouble() * 4.0 - 2.0), 0f, (float)(random.NextDouble() * 4.0 - 2.0)) : Vector3.zero,
					PlatformTurn = random.Next(8) == 0 ? (float)(random.NextDouble() * 6.0 - 3.0) : 0f,
					Riding = riding,
				};
			}
			return inputs;
		}

		/// <summary>The movement step as the replicate ran it before the kernel: input first, then capture, then step.</summary>
		private void StepAsBefore(in TickInput tick, uint inputTick)
		{
			Vector3 eye = CharacterAimOrigin.ResolveLive(motor);
			KCCInputReplicateData kccInput = new KCCInputReplicateData(
				tick.Forward, tick.Right, tick.Flags, eye,
				AimConvergence.MovementRotation(AimDirectionCompression.ToRotation(tick.Aim), tick.HeadingOffset));
			kccInput.SetTick(inputTick);
			controller.SetInputs(ref kccInput, tick.Suppressed);
			controller.WaterTick = inputTick;
			motor.SetPlatformVelocity(tick.PlatformVelocity, tick.PlatformTurn);
			controller.PrepareStep(host.scene);
			try
			{
				motor.UpdatePhase1(Dt);
				motor.UpdatePhase2(Dt);
			}
			finally
			{
				controller.FinishStep();
			}
			host.transform.SetPositionAndRotation(motor.TransientPosition, motor.TransientRotation);
		}

		/// <summary>The movement step through the kernel, in the replicate's order now: capture, then input and step together.</summary>
		private void StepThroughKernel(in TickInput tick, uint inputTick, bool applyOnWorker)
		{
			Vector3 eye = CharacterAimOrigin.ResolveLive(motor);
			controller.WaterTick = inputTick;
			Vector3 transformPosition = host.transform.position;
			controller.PrepareStep(host.scene);
			Assert.IsTrue(motor.TryGetCapturedStepPosition(out Vector3 feet), "the capture is pending before the step");
			AssertSame(transformPosition, feet, "the captured feet are the transform's position, bit for bit");
			var step = new KCCMotorStepInput
			{
				MoveAxisForward = tick.Forward,
				MoveAxisRight = tick.Right,
				MoveFlags = tick.Flags,
				Eye = eye,
				AimDirection = tick.Aim,
				HeadingOffset = tick.HeadingOffset,
				ControlsSuppressed = tick.Suppressed,
				PlatformVelocity = tick.PlatformVelocity,
				PlatformTurn = tick.PlatformTurn,
				DeltaTime = Dt,
				Tick = inputTick,
			};
			try
			{
				if (applyOnWorker)
				{
					/* The whole kernel off the main thread needs a thread-safe collision backend (the batch asks the backend);
					 * the PhysX test bed's is not, so here the input half (the view turn, the rotation's rebuild with the engine's
					 * LookRotation and AngleAxis, the mount read) runs on a worker thread and the motor's phases on this one. */
					Exception fault = null;
					var worker = new Thread(() =>
					{
						try
						{
							KCCMotorKernel.ApplyInput(motor, controller, step);
						}
						catch (Exception ex)
						{
							fault = ex;
						}
					});
					worker.Start();
					worker.Join();
					if (fault != null)
					{
						throw fault;
					}
					motor.UpdatePhase1(step.DeltaTime);
					motor.UpdatePhase2(step.DeltaTime);
				}
				else
				{
					KCCMotorKernel.Step(motor, controller, step);
				}
			}
			finally
			{
				controller.FinishStep();
			}
			host.transform.SetPositionAndRotation(motor.TransientPosition, motor.TransientRotation);
		}

		private Snapshot Take()
		{
			host.transform.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
			return new Snapshot
			{
				Position = motor.TransientPosition,
				Rotation = motor.TransientRotation,
				BaseVelocity = motor.BaseVelocity,
				Velocity = motor.Velocity,
				TransformPosition = position,
				TransformRotation = rotation,
				Eye = CharacterAimOrigin.ResolveLive(motor),
				State = controller.GetState(),
			};
		}

		private enum Path { Before, Kernel, KernelInputOnWorker }

		private List<Snapshot> Run(FacingMode facing, TickInput[] inputs, Path path)
		{
			Spawn(facing);
			var snapshots = new List<Snapshot>(inputs.Length);
			for (int i = 0; i < inputs.Length; i++)
			{
				mount.Riding = inputs[i].Riding;
				uint tick = 1000u + (uint)i;
				switch (path)
				{
					case Path.Before:
						StepAsBefore(inputs[i], tick);
						break;
					case Path.Kernel:
						StepThroughKernel(inputs[i], tick, false);
						break;
					default:
						StepThroughKernel(inputs[i], tick, true);
						break;
				}
				Physics.SyncTransforms();
				snapshots.Add(Take());
			}
			return snapshots;
		}

		private static void Compare(List<Snapshot> expected, List<Snapshot> actual, string label)
		{
			Assert.AreEqual(expected.Count, actual.Count);
			for (int i = 0; i < expected.Count; i++)
			{
				string at = $"{label}, tick {i}";
				Snapshot e = expected[i], a = actual[i];
				AssertSame(e.Position, a.Position, at + ": position");
				AssertSame(e.Rotation, a.Rotation, at + ": rotation");
				AssertSame(e.BaseVelocity, a.BaseVelocity, at + ": base velocity");
				AssertSame(e.Velocity, a.Velocity, at + ": velocity");
				AssertSame(e.TransformPosition, a.TransformPosition, at + ": transform position");
				AssertSame(e.TransformRotation, a.TransformRotation, at + ": transform rotation");
				AssertSame(e.Eye, a.Eye, at + ": eye");
				KinematicCharacterMotorState es = e.State, s = a.State;
				AssertSame(es.Position, s.Position, at + ": state position");
				AssertSame(es.Rotation, s.Rotation, at + ": state rotation");
				AssertSame(es.BaseVelocity, s.BaseVelocity, at + ": state base velocity");
				AssertSame(es.AttachedRigidbodyVelocity, s.AttachedRigidbodyVelocity, at + ": attached velocity");
				Assert.AreEqual(es.GroundingStatus.FoundAnyGround, s.GroundingStatus.FoundAnyGround, at + ": found ground");
				Assert.AreEqual(es.GroundingStatus.IsStableOnGround, s.GroundingStatus.IsStableOnGround, at + ": stable");
				AssertSame(es.GroundingStatus.GroundNormal, s.GroundingStatus.GroundNormal, at + ": ground normal");
				Assert.AreEqual(es.MustUnground, s.MustUnground, at + ": must unground");
				AssertSame(es.MustUngroundTime, s.MustUngroundTime, at + ": must unground time");
				Assert.AreEqual(es.LastMovementIterationFoundAnyGround, s.LastMovementIterationFoundAnyGround, at + ": last found ground");
				Assert.AreEqual(es.IsCrouching, s.IsCrouching, at + ": crouching");
				Assert.AreEqual(es.JumpRequested, s.JumpRequested, at + ": jump requested");
				AssertSame(es.TimeSinceLastAbleToJump, s.TimeSinceLastAbleToJump, at + ": since able to jump");
				AssertSame(es.TimeSinceJumpRequested, s.TimeSinceJumpRequested, at + ": since jump requested");
				Assert.AreEqual(es.IsSwimming, s.IsSwimming, at + ": swimming");
				Assert.AreEqual(es.IsFlying, s.IsFlying, at + ": flying");
				Assert.AreEqual(es.Climbable, s.Climbable, at + ": climbable");
				Assert.AreEqual(es.MotionTicks, s.MotionTicks, at + ": motion ticks");
			}
		}

		private static void AssertSame(float expected, float actual, string message)
		{
			if (BitConverter.SingleToInt32Bits(expected) != BitConverter.SingleToInt32Bits(actual))
			{
				Assert.Fail($"{message}: {expected:R} against {actual:R}");
			}
		}

		private static void AssertSame(Vector3 expected, Vector3 actual, string message)
		{
			AssertSame(expected.x, actual.x, message + ".x");
			AssertSame(expected.y, actual.y, message + ".y");
			AssertSame(expected.z, actual.z, message + ".z");
		}

		private static void AssertSame(Quaternion expected, Quaternion actual, string message)
		{
			AssertSame(expected.x, actual.x, message + ".x");
			AssertSame(expected.y, actual.y, message + ".y");
			AssertSame(expected.z, actual.z, message + ".z");
			AssertSame(expected.w, actual.w, message + ".w");
		}

		[Test]
		public void TheKernel_StepsBitForBit_AsTheReplicateDidBeforeIt(
			[Values(FacingMode.Camera, FacingMode.Movement)] FacingMode facing,
			[Values(11, 4021, 90210)] int seed)
		{
			TickInput[] inputs = DrawInputs(seed);
			List<Snapshot> before = Run(facing, inputs, Path.Before);
			List<Snapshot> kernel = Run(facing, inputs, Path.Kernel);
			Compare(before, kernel, $"{facing}, seed {seed}");

			// The control: the run did move, turn, leave the ground and crouch, so the comparison covered real steps.
			Vector3 start = before[0].Position, end = before[before.Count - 1].Position;
			bool airborne = false, crouched = false;
			foreach (Snapshot snapshot in before)
			{
				airborne |= !snapshot.State.GroundingStatus.IsStableOnGround;
				crouched |= snapshot.State.IsCrouching;
			}
			Assert.Greater((end - start).magnitude + Quaternion.Angle(before[0].Rotation, before[before.Count - 1].Rotation), 1f, "the rider moved");
			Assert.IsTrue(airborne, "the rider left the ground at least once");
			Assert.IsTrue(crouched, "the rider crouched at least once");
		}

		[Test]
		public void TheInputHalf_RunsOnAWorkerThread_WithTheSameResult()
		{
			TickInput[] inputs = DrawInputs(7);
			List<Snapshot> before = Run(FacingMode.Camera, inputs, Path.Before);
			List<Snapshot> worker = Run(FacingMode.Camera, inputs, Path.KernelInputOnWorker);
			Compare(before, worker, "input applied on a worker thread");
		}

		[Test]
		public void TheKernelsRotation_IsTheOneTheReplicateBuilt()
		{
			var random = new Random(99);
			for (int i = 0; i < 20000; i++)
			{
				Vector3 aim = i % 97 == 0
					? Vector3.zero
					: AimDirectionCompression.Quantize(new Vector3((float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0)));
				short offset = (short)random.Next(short.MinValue, short.MaxValue + 1);
				Quaternion expected = AimConvergence.MovementRotation(AimDirectionCompression.ToRotation(aim), offset);
				var step = new KCCMotorStepInput { AimDirection = aim, HeadingOffset = offset };
				AssertSame(expected, KCCMotorKernel.MovementRotation(step), $"aim {aim}, offset {offset}");
			}
			// An observing client's carried rotation is used as it is.
			Quaternion carried = Quaternion.Euler(10f, 20f, 30f);
			AssertSame(carried, KCCMotorKernel.MovementRotation(new KCCMotorStepInput { RotationResolved = true, ResolvedRotation = carried, AimDirection = Vector3.up }),
				"a resolved rotation passes through");
		}

		[Test]
		public void ThePublishedMotorState_IsTheMotorsPose()
		{
			Spawn(FacingMode.Camera);
			TickInput[] inputs = DrawInputs(3);
			for (int i = 0; i < 30; i++)
			{
				StepThroughKernel(inputs[i], (uint)i, false);
			}

			var world = new World();
			Entity entity = world.Create();
			world.Add(entity, new MotorState());
			var character = new StubCharacter { CoreLink = new EntityLink(world, entity) };
			var publisher = new MotorStatePublisher();
			publisher.Publish(character, motor, MotorStateFlags.StableOnGround | MotorStateFlags.Crouching, 77u);

			MotorState state = world.Get<MotorState>(entity);
			AssertSame(motor.TransientPosition, new Vector3(state.PositionX, state.PositionY, state.PositionZ), "position");
			AssertSame(motor.TransientRotation, new Quaternion(state.RotationX, state.RotationY, state.RotationZ, state.RotationW), "rotation");
			AssertSame(motor.Velocity, new Vector3(state.VelocityX, state.VelocityY, state.VelocityZ), "velocity");
			Assert.AreEqual(MotorStateFlags.StableOnGround | MotorStateFlags.Crouching, state.Flags);
			Assert.AreEqual(77u, state.Tick);
			Assert.AreEqual(1u, state.Steps, "one write counted");

			publisher.Publish(character, motor, MotorStateFlags.None, 78u);
			Assert.AreEqual(2u, world.Get<MotorState>(entity).Steps, "a second write counted");

			// No entity, or no component: nothing is written and nothing throws.
			publisher.Publish(new StubCharacter(), motor, MotorStateFlags.None, 79u);
			Entity bare = world.Create();
			publisher.Publish(new StubCharacter { CoreLink = new EntityLink(world, bare) }, motor, MotorStateFlags.None, 80u);
			Assert.IsFalse(world.Has<MotorState>(bare));
		}

		[Test]
		public void TheMotorStateModule_GivesPlayersAMotorState()
		{
			foreach (SimulationSide side in new[] { SimulationSide.Server, SimulationSide.Client })
			{
				var world = new World();
				var scheduler = new SystemScheduler(world);
				var problems = new List<string>();
				List<GameModule> found = ModuleCatalog.Discover(new[] { typeof(MotorStateModule).Assembly }, problems);
				ModuleCatalog.Resolve(found, problems).Install(world, scheduler, side);
				Assert.IsTrue(world.Has<MotorState>(world.Spawn(Archetypes.Player)), $"{side}: a player has a motor state");
				Assert.IsFalse(world.Has<MotorState>(world.Spawn(Archetypes.Npc)), $"{side}: an NPC moves by its own system and has none");
			}
		}
	}
}
