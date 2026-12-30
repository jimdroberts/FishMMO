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
		public int Ticks { get; private set; }
		/// <summary>The tick its next step runs at.</summary>
		public uint Tick => tick;

		public DungeonBody(Vector3 start, float radius, float height)
		{
			host = new GameObject("Dungeon Walker") { layer = CharacterLayer };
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
			host.SetActive(true);
			// EditMode runs no Awake: the motor caches its transform and capsule there.
			typeof(KinematicCharacterMotor).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motor, null);
			motor.SetCapsuleDimensions(radius, height, height * 0.5f);
			collision = new UnityPhysicsMotorCollision(MotorCollisionWorlds.ForScene(SceneManager.GetActiveScene()));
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
			int flags = 1 << (int)KCCMoveFlags.IsActualData | (jump ? 1 << (int)KCCMoveFlags.Jump : 0);
			var step = new KCCMotorStepInput
			{
				MoveAxisForward = MoveAxisCompression.Quantize(run ? 1f : 0f),
				MoveAxisRight = MoveAxisCompression.Quantize(0f),
				MoveFlags = flags,
				Eye = CharacterAimOrigin.ResolveLive(motor),
				AimDirection = AimDirectionCompression.Quantize(way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward),
				DeltaTime = TickSeconds,
				PlatformVelocity = platform,
				Tick = tick++,
			};
			MotorCollisionTick.Current++;
			controller.WaterTick = step.Tick;
			controller.PrepareStep(host.scene);
			try
			{
				collision.PrepareForStep();
				KCCMotorKernel.Step(motor, controller, step);
			}
			finally
			{
				controller.FinishStep();
			}
			host.transform.SetPositionAndRotation(motor.TransientPosition, motor.TransientRotation);
			Ticks++;
		}

		public void Remove() => Object.DestroyImmediate(host);
	}
}
