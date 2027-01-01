using System.Reflection;
using FishMMO.Collision;
using FishMMO.Core;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using KinematicCharacterController;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// A player's body, stepped by the game's own movement on the same collision worlds the server uses: a capsule, the motor and
	/// its controller, given a forward stick and a way to look, tick by tick.
	/// </summary>
	internal sealed class DungeonBody
	{
		/// <summary>Twenty ticks a second, as the servers run.</summary>
		private const float TickSeconds = 1f / 20f;
		private const int CharacterLayer = 6;

		private readonly GameObject host;
		private readonly KinematicCharacterMotor motor;
		private readonly KCCController controller;
		private readonly UnityPhysicsMotorCollision collision;
		private uint tick = 1000u;

		public Vector3 Feet => motor.TransientPosition;
		public bool Grounded => motor.GroundingStatus.IsStableOnGround;
		public bool Swimming => controller.IsSwimming;
		/// <summary>Whether it touches anything it could stand on: without it the figure is shown falling.</summary>
		public bool Touches => motor.GroundingStatus.FoundAnyGround;
		internal KinematicCharacterMotor Motor => motor;
		/// <summary>Held down, it sprints.</summary>
		public bool Sprints;
		public int Ticks { get; private set; }
		/// <summary>The tick its next step runs at.</summary>
		public uint Tick => tick;

		/// <param name="asPlayer">With the very settings the playable characters' prefabs have, instead of the more forgiving ones.</param>
		/// <param name="scene">The scene it is put into, or none for the active one.</param>
		public DungeonBody(Vector3 start, float radius, float height, bool asPlayer = false, Scene scene = default)
		{
			host = new GameObject("Dungeon Walker") { layer = CharacterLayer };
			if (scene.IsValid())
			{
				SceneManager.MoveGameObjectToScene(host, scene);
			}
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
			controller.FullCapsuleHeight = height;
			controller.CapsuleBaseOffset = height * 0.5f;
			motor.CharacterController = controller;
			if (asPlayer)
			{
				motor.StepHandling = StepHandlingMethod.Standard;
				motor.GroundDetectionExtraDistance = 0.001f;
				motor.MaxStableDistanceFromLedge = 0.3f;
				motor.MaxDecollisionIterations = 1;
				controller.StableMovementSharpness = 10000f;
			}
			host.SetActive(true);
			// EditMode runs no Awake: the motor caches its transform and capsule there.
			typeof(KinematicCharacterMotor).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motor, null);
			motor.SetCapsuleDimensions(radius, height, height * 0.5f);
			collision = new UnityPhysicsMotorCollision(MotorCollisionWorlds.ForScene(host.scene));
			motor.SetCollision(collision);
			motor.SetPosition(start);
			host.transform.position = start;
			Physics.SyncTransforms();
			// Colliders made since the last look are taken up at every tenth: what a test has just built is there from the first step.
			for (int i = 0; i < 12; i++)
			{
				MotorCollisionTick.Current++;
				collision.PrepareForStep();
			}
		}

		/// <summary>One tick, running toward a point on the ground or standing still.</summary>
		public void Step(Vector3 toward, bool run = true, Vector3 platform = default, bool jump = false)
		{
			Vector3 way = toward - motor.TransientPosition;
			way.y = 0f;
			int flags = 1 << (int)KCCMoveFlags.IsActualData | (jump ? 1 << (int)KCCMoveFlags.Jump : 0) | (Sprints ? 1 << (int)KCCMoveFlags.Sprint : 0);
			Run(new KCCMotorStepInput
			{
				MoveAxisForward = MoveAxisCompression.Quantize(run ? 1f : 0f),
				MoveAxisRight = MoveAxisCompression.Quantize(0f),
				MoveFlags = flags,
				Eye = CharacterAimOrigin.ResolveLive(motor),
				AimDirection = AimDirectionCompression.Quantize(way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward),
				DeltaTime = TickSeconds,
				PlatformVelocity = platform,
				Tick = tick,
			}, tick);
			tick++;
		}

		/// <summary>One tick of the movement as it is given, in a world that stands as it does at a server tick.</summary>
		/// <param name="compiled">Stepped by it, as the servers step their players, where it can; or none.</param>
		public void Run(in KCCMotorStepInput step, uint serverTick, MotorKernelRunner compiled = null)
		{
			MotorCollisionTick.Current++;
			controller.WaterTick = serverTick;
			controller.PrepareStep(host.scene);
			try
			{
				collision.PrepareForStep();
				if (compiled == null)
				{
					KCCMotorKernel.Step(motor, controller, step);
				}
				else
				{
					compiled.EnsureCapacity(1);
					MotorKernelBatch.Pass[0] = new HeldStep { KernelMotor = motor, KernelController = controller, Input = step };
					compiled.Schedule(0, 1, 1).Complete();
					MotorKernelBatch.Pass[0] = null;
				}
			}
			finally
			{
				controller.FinishStep();
			}
			host.transform.SetPositionAndRotation(motor.TransientPosition, motor.TransientRotation);
			Ticks++;
		}

		/// <summary>A step held for the batch.</summary>
		private sealed class HeldStep : IKernelMotorStep
		{
			public KinematicCharacterMotor KernelMotor { get; set; }
			public KCCController KernelController { get; set; }
			public KCCMotorStepInput Input;
			public float KernelDeltaTime => Input.DeltaTime;

			public bool KernelBegin()
			{
				KCCMotorKernel.Begin(KernelMotor, KernelController, Input);
				return true;
			}

			public void KernelFinishManaged() => KCCMotorKernel.Finish(KernelMotor, Input);

			public void KernelDone() { }
		}

		/// <summary>Puts the body somewhere before its step.</summary>
		public void Move(Vector3 to)
		{
			motor.SetPosition(to);
			host.transform.position = to;
		}

		internal KCCController Controller => controller;

		public void Remove() => Object.DestroyImmediate(host);
	}
}
