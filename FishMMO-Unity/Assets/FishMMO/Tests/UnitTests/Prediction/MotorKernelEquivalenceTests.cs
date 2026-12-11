using System;
using System.Collections.Generic;
using FishMMO.Collision;
using FishMMO.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using KinematicCharacterController;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The compiled motor step (<see cref="MotorKernelBatch"/>) against the managed motor, through the server's own runner and
	/// its check mode: every tick the compiled step steps the motor's exported state, then the managed motor steps the same
	/// start (the one kept), and the two answers are compared field by field. On every other tick the compiled answer is the
	/// one kept instead, so the managed motor goes on from states the compiled step left.
	/// </summary>
	/// <remarks>
	/// A walker on Unity Physics worlds built from boxes, a slope it can stand on and one it cannot, steps it can take and one
	/// it cannot, a raised ledge, a wall, a crate, a ball and a mesh ramp; random sticks, jumps, sprints, crouches, mounts,
	/// gates and platform carries over many seeds, from random starts on the ground and in the air. Steps the compiled code
	/// leaves to the managed motor (a crouch changing, a carry) are counted and must stay a minority. In the editor the
	/// managed motor runs on Mono, which may keep floats in more precision than a float holds, so floats are compared to a
	/// ten-thousandth of their size here (<see cref="MotorKernelRunner.CheckTolerance"/>); every flag, body and count to the bit.
	/// </remarks>
	[TestFixture]
	public class MotorKernelEquivalenceTests
	{
		private const float Dt = 1f / 20f;
		private const float CapsuleHeight = 1.6f;
		private const int Ticks = 240;
		/// <summary>The character layer: the mirrored worlds leave it out, so the walker never meets its own capsule.</summary>
		private const int CharacterLayer = 6;

		private GameObject root;
		private GameObject host;
		private KinematicCharacterMotor motor;
		private KCCController controller;
		private UnityPhysicsMotorCollision collision;
		private StubMount mount;
		private MotorKernelRunner runner;
		private MotorKernelMode modeBefore;
		private IMotorKernelRunner runnerBefore;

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

		/// <summary>One held step, as KCCPlayer holds it for the batch.</summary>
		private sealed class HeldStep : IKernelMotorStep
		{
			public KinematicCharacterMotor Motor;
			public KCCController Controller;
			public KCCMotorStepInput Input;
			public Exception Fault;
			public bool Stepped;

			public KinematicCharacterMotor KernelMotor => Motor;
			public KCCController KernelController => Controller;
			public float KernelDeltaTime => Input.DeltaTime;

			public bool KernelBegin()
			{
				try
				{
					KCCMotorKernel.Begin(Motor, Controller, Input);
					return true;
				}
				catch (Exception ex)
				{
					Fault = ex;
					Stepped = true;
					return false;
				}
			}

			public void KernelFinishManaged()
			{
				try
				{
					KCCMotorKernel.Finish(Motor, Input);
				}
				catch (Exception ex)
				{
					Fault = ex;
				}
				finally
				{
					Stepped = true;
				}
			}

			public void KernelDone() => Stepped = true;
		}

		[SetUp]
		public void SetUp()
		{
			MotorCollisionWorlds.DisposeAll();
			MotorKernelBatch.ResetCounts();
			modeBefore = MotorKernelBatch.Mode;
			runnerBefore = MotorKernelBatch.Runner;
			root = new GameObject("MotorKernelEquivalenceTests");
			Box("Ground", new Vector3(0f, -0.5f, 0f), Quaternion.identity, new Vector3(80f, 1f, 80f));
			Box("Gentle slope", new Vector3(0f, 0f, 7f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(6f, 1f, 6f));
			Box("Steep slope", new Vector3(-8f, 0f, 6f), Quaternion.Euler(-55f, 0f, 0f), new Vector3(5f, 1f, 5f));
			Box("Low step", new Vector3(6f, 0.075f, 0f), Quaternion.identity, new Vector3(3f, 0.15f, 3f));
			Box("Second step", new Vector3(6f, 0.15f, 0f), Quaternion.Euler(0f, 30f, 0f), new Vector3(1.5f, 0.3f, 1.5f));
			Box("Tall step", new Vector3(-6f, 0.2f, -4f), Quaternion.identity, new Vector3(3f, 0.4f, 3f));
			Box("Ledge", new Vector3(4f, 0.5f, -7f), Quaternion.identity, new Vector3(5f, 1f, 4f));
			Box("Wall", new Vector3(-3f, 1.5f, -9f), Quaternion.Euler(0f, 20f, 0f), new Vector3(10f, 3f, 1f));
			Box("Crate", new Vector3(2f, 0.3f, 3f), Quaternion.Euler(0f, 35f, 0f), new Vector3(2f, 0.6f, 1.3f));
			GameObject ball = Child("Ball", new Vector3(-3f, 0.5f, 2f), Quaternion.identity, Vector3.one);
			ball.AddComponent<SphereCollider>().radius = 0.8f;
			GameObject rampObject = Child("Mesh ramp", new Vector3(9f, 0.2f, 8f), Quaternion.Euler(0f, 10f, 15f), Vector3.one);
			rampObject.AddComponent<MeshCollider>().sharedMesh = RampMesh();
			mount = new StubMount { Motion = new MountMotion { GroundSpeedMultiplier = 1.6f, JumpHeightMultiplier = 1.5f } };
			Physics.SyncTransforms();
			runner = new MotorKernelRunner();
			MotorKernelBatch.Runner = runner;
			MotorKernelRunner.CheckTolerance = 1e-4f;
		}

		[TearDown]
		public void TearDown()
		{
			MotorKernelRunner.CheckTolerance = 0f;
			MotorKernelBatch.Mode = modeBefore;
			MotorKernelBatch.Runner = runnerBefore;
			Array.Clear(MotorKernelBatch.Pass, 0, MotorKernelBatch.Pass.Length);
			runner?.Dispose();
			MotorCollisionWorlds.DisposeAll();
			foreach (GameObject go in new[] { host, root })
			{
				if (go != null)
				{
					Object.DestroyImmediate(go);
				}
			}
		}

		private GameObject Child(string name, Vector3 position, Quaternion rotation, Vector3 scale)
		{
			var child = new GameObject(name);
			child.transform.SetParent(root.transform, false);
			child.transform.SetPositionAndRotation(position, rotation);
			child.transform.localScale = scale;
			return child;
		}

		private void Box(string name, Vector3 position, Quaternion rotation, Vector3 size)
		{
			Child(name, position, rotation, Vector3.one).AddComponent<BoxCollider>().size = size;
		}

		private static Mesh RampMesh()
		{
			var mesh = new Mesh { name = "MotorKernelEquivalenceTests Ramp" };
			mesh.vertices = new[]
			{
				new Vector3(-2f, 0f, -2f), new Vector3(2f, 0f, -2f), new Vector3(2f, 1.2f, 2f), new Vector3(-2f, 1.2f, 2f),
				new Vector3(0f, 0.9f, 0f),
			};
			mesh.triangles = new[] { 0, 4, 1, 1, 4, 2, 2, 4, 3, 3, 4, 0 };
			mesh.RecalculateNormals();
			return mesh;
		}

		/// <summary>A walker at <paramref name="start"/>, set up as a playable character's motor, on this scene's Unity Physics worlds.</summary>
		private void Spawn(Vector3 start)
		{
			if (host != null)
			{
				Object.DestroyImmediate(host);
			}
			mount.Riding = false;
			host = new GameObject("MotorKernelEquivalenceTests Walker") { layer = CharacterLayer };
			host.SetActive(false);
			host.AddComponent<CapsuleCollider>();
			Rigidbody body = host.AddComponent<Rigidbody>();
			body.isKinematic = true;
			body.useGravity = false;
			motor = host.AddComponent<KinematicCharacterMotor>();
			motor.MaxStableSlopeAngle = 60f;
			motor.MaxStepHeight = 0.25f;
			motor.MinRequiredStepDepth = 0.1f;
			motor.StepHandling = StepHandlingMethod.Extra;
			motor.LedgeAndDenivelationHandling = true;
			motor.CollidableLayers = ~(1 << CharacterLayer);
			motor.StableGroundLayers = motor.CollidableLayers;
			controller = host.AddComponent<KCCController>();
			controller.Motor = motor;
			controller.StableMovementSharpness = 15f;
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
			collision = new UnityPhysicsMotorCollision(MotorCollisionWorlds.ForScene(SceneManager.GetActiveScene()));
			motor.SetCollision(collision);
			motor.SetPosition(start);
			host.transform.position = start;
			Physics.SyncTransforms();
		}

		private static KCCMotorStepInput DrawInput(Random random, uint tick, ref bool riding)
		{
			float[] axes = { -1f, -0.5f, 0f, 0f, 0.3f, 0.75f, 1f, 1f };
			int flags = 0;
			flags.EnableBit(KCCMoveFlags.IsActualData);
			if (random.Next(10) == 0)
			{
				flags.EnableBit(KCCMoveFlags.Jump);
			}
			if (random.Next(25) == 0)
			{
				flags.EnableBit(KCCMoveFlags.Crouch);
			}
			if (random.Next(3) == 0)
			{
				flags.EnableBit(KCCMoveFlags.Sprint);
			}
			float yaw = (float)(random.NextDouble() * 360.0);
			float pitch = (float)(random.NextDouble() * 140.0 - 70.0);
			if (random.Next(50) == 0)
			{
				riding = !riding;
			}
			return new KCCMotorStepInput
			{
				MoveAxisForward = MoveAxisCompression.Quantize(random.Next(5) == 0 ? (float)(random.NextDouble() * 2.0 - 1.0) : axes[random.Next(axes.Length)]),
				MoveAxisRight = MoveAxisCompression.Quantize(random.Next(5) == 0 ? (float)(random.NextDouble() * 2.0 - 1.0) : axes[random.Next(axes.Length)]),
				MoveFlags = flags,
				AimDirection = AimDirectionCompression.Quantize(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward),
				HeadingOffset = random.Next(3) == 0 ? (short)0 : AimConvergence.EncodeHeadingOffset((float)(random.NextDouble() * 120.0 - 60.0)),
				ControlsSuppressed = random.Next(20) == 0,
				PlatformVelocity = random.Next(30) == 0 ? new Vector3((float)(random.NextDouble() * 4.0 - 2.0), 0f, (float)(random.NextDouble() * 4.0 - 2.0)) : Vector3.zero,
				DeltaTime = Dt,
				Tick = tick,
			};
		}

		/// <summary>One server tick of the walker through the runner: prepare on the main thread, the three jobs, then the finish.</summary>
		private HeldStep StepOnce(in KCCMotorStepInput input, MotorKernelMode mode)
		{
			MotorKernelBatch.Mode = mode;
			MotorCollisionTick.Current++;
			KCCMotorStepInput step = input;
			step.Eye = CharacterAimOrigin.ResolveLive(motor);
			controller.WaterTick = input.Tick;
			controller.PrepareStep(host.scene);
			var held = new HeldStep { Motor = motor, Controller = controller, Input = step };
			try
			{
				collision.PrepareForStep();
				Assert.IsTrue(collision.ThreadSafe, "a whole world with no interactive bodies");
				runner.EnsureCapacity(1);
				MotorKernelBatch.Pass[0] = held;
				runner.Schedule(0, 1, 1).Complete();
				MotorKernelBatch.Pass[0] = null;
			}
			finally
			{
				controller.FinishStep();
			}
			host.transform.SetPositionAndRotation(motor.TransientPosition, motor.TransientRotation);
			if (held.Fault != null)
			{
				throw held.Fault;
			}
			Assert.IsTrue(held.Stepped, "every held step is stepped");
			return held;
		}

		private static string DescribeDifferences()
		{
			var parts = new List<string>();
			for (int i = 0; i < MotorKernelBatch.FieldNames.Length; ++i)
			{
				if (MotorKernelBatch.FieldDifferences[i] != 0)
				{
					parts.Add($"{MotorKernelBatch.FieldNames[i]} {MotorKernelBatch.FieldDifferences[i]}");
				}
			}
			return string.Join(", ", parts);
		}

		[Test]
		public void CompiledStep_MatchesTheManagedMotor_OverManySeeds([NUnit.Framework.Range(1, 12)] int seed)
		{
			var random = new Random(seed * 7919);
			Vector3 start = new Vector3((float)(random.NextDouble() * 16.0 - 8.0), random.Next(3) == 0 ? 2.5f : 0.05f, (float)(random.NextDouble() * 16.0 - 8.0));
			Spawn(start);
			bool riding = false;
			for (int i = 0; i < Ticks; i++)
			{
				KCCMotorStepInput input = DrawInput(random, 1000u + (uint)i, ref riding);
				mount.Riding = riding;
				// Mostly compared; every third tick the compiled answer is kept, so the managed motor goes on from it.
				StepOnce(input, i % 3 == 2 ? MotorKernelMode.On : MotorKernelMode.Check);
				Assert.AreEqual(0L, MotorKernelBatch.Disagreed, $"seed {seed} tick {i}: the two steps differ in {DescribeDifferences()} ({MotorKernelBatch.Describe()})");
			}
			long compiled = MotorKernelBatch.Checked + MotorKernelBatch.KernelSteps;
			TestContext.WriteLine($"seed {seed}: {MotorKernelBatch.Describe()}");
			string counts = MotorKernelBatch.Describe();
			Assert.AreEqual(0L, MotorKernelBatch.Bails, $"nothing here makes the compiled step give its step back ({counts})");
			Assert.Greater(MotorKernelBatch.Checked, Ticks / 3, $"steps compared ({counts})");
			Assert.Greater(MotorKernelBatch.KernelSteps, 0L, $"compiled answers kept ({counts})");
			// Left to the managed motor here: a crouch press and the tick after it, and a platform's carry (about one tick in nine).
			Assert.Greater(compiled, MotorKernelBatch.ManagedSteps * 2, $"the compiled step took most steps ({counts})");
		}

		[Test]
		public void CompiledStep_LeavesUnusualStepsToTheManagedMotor()
		{
			Spawn(new Vector3(0f, 0.05f, 0f));
			var random = new Random(5);
			bool riding = false;
			// Settle on the ground first.
			for (int i = 0; i < 10; i++)
			{
				StepOnce(DrawInput(random, 1000u + (uint)i, ref riding), MotorKernelMode.Check);
			}
			long managedBefore = MotorKernelBatch.ManagedSteps;
			KCCMotorStepInput carried = DrawInput(random, 2000u, ref riding);
			carried.PlatformVelocity = new Vector3(1f, 0f, 0f);
			StepOnce(carried, MotorKernelMode.Check);
			Assert.AreEqual(managedBefore + 1, MotorKernelBatch.ManagedSteps, "a platform's carry is stepped by the managed motor");
			Assert.Greater(MotorKernelBatch.Refusals[BitOf(MotorKernelRefusal.Platform)], 0L);

			controller.NonBlockingColliders.Add(root.GetComponentInChildren<BoxCollider>());
			StepOnce(DrawInput(random, 2001u, ref riding), MotorKernelMode.Check);
			Assert.Greater(MotorKernelBatch.Refusals[BitOf(MotorKernelRefusal.ControllerSetting)], 0L, "colliders passed through are the managed motor's");
			Assert.AreEqual(0L, MotorKernelBatch.Disagreed, DescribeDifferences());
		}

		private static int BitOf(MotorKernelRefusal refusal)
		{
			int bits = (int)refusal;
			int bit = 0;
			while (bits > 1)
			{
				bits >>= 1;
				bit++;
			}
			return bit;
		}

		/// <summary>
		/// The slope tests by cosine threshold (<see cref="KinematicCharacterMotor.AngleWithinThreshold"/>) give
		/// <c>Vector3.Angle</c>'s answer on random and edge-case vectors and limits.
		/// </summary>
		[Test]
		public void AngleThresholds_AgreeWithVectorAngle()
		{
			var random = new Random(42);
			float[] limits = { 0f, 1e-3f, 0.5f, 30f, 45f, 59.999f, 60f, 60.0001f, 89.9f, 90f, 120f, 179.99f, 180f, 200f, -1f, float.NaN };
			int compared = 0;
			foreach (float limit in limits)
			{
				float cosine = KinematicCharacterMotor.AngleWithinThreshold(limit);
				for (int i = 0; i < 4000; i++)
				{
					Vector3 a = RandomVector(random);
					Vector3 b;
					switch (random.Next(5))
					{
						case 0:
							b = a * (float)(random.NextDouble() * 3.0 + 0.01);
							break;
						case 1:
							b = Quaternion.AngleAxis(limit + (float)(random.NextDouble() * 1e-3 - 5e-4), RandomVector(random).normalized) * a;
							break;
						case 2:
							b = Vector3.zero;
							break;
						default:
							b = RandomVector(random);
							break;
					}
					float angle = Vector3.Angle(a, b);
					Assert.AreEqual(angle <= limit, KernelStep.AngleAtMost(a, b, cosine, limit), $"at most {limit}: {a} {b} ({angle})");
					Assert.AreEqual(angle > limit, KernelStep.AngleAbove(a, b, cosine, limit), $"above {limit}: {a} {b} ({angle})");
					compared++;
				}
			}
			Assert.Greater(compared, 60000);
		}

		private static Vector3 RandomVector(Random random)
		{
			if (random.Next(20) == 0)
			{
				return Vector3.up * (float)(random.NextDouble() + 0.5);
			}
			return new Vector3((float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0), (float)(random.NextDouble() * 2.0 - 1.0));
		}
	}
}
