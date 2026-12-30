using KinematicCharacterController;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the motor's callbacks into a <see cref="KCCController"/> read and write during one plain walking, running,
	/// jumping or falling step, as plain data: the input the step applied, the controller's timers and stance, and a
	/// snapshot of everything outside the controller its velocity step asks (attributes, stamina, the mount, the ability,
	/// the cloud world). Filled by <see cref="KCCController.ExportKernelState"/> before a compiled step
	/// (<c>MotorKernel</c>), taken back by <see cref="KCCController.ImportKernelState"/> after it.
	/// </summary>
	/// <remarks>
	/// The rotation step is not stepped from this: it is worked out before the motor moves (<see cref="Rotation"/>), from
	/// exactly what it would read in the motor's second phase (see <see cref="KCCController.ExportKernelState"/>), with
	/// the engine's own quaternion functions.
	/// </remarks>
	public struct KCCKernelState
	{
		// The step's input and the controller's state.
		public Vector3 MoveInputVector;
		public bool JumpRequested;
		public float TimeSinceJumpRequested;
		public float TimeSinceLastAbleToJump;
		public bool CrouchInputDown;
		public bool SprintInputDown;
		public bool IsCrouching;
		public Vector3 GravityAfterMove;
		public byte ClimbTicks;
		public bool ControlsSuppressed;

		// The mount ridden this step.
		public bool Mounted;
		public float MountGroundSpeedMultiplier;
		public float MountJumpSpeedMultiplier;
		public float MountLeapSpeed;

		// Stamina and attributes, as the velocity step would read them.
		public float HeldStamina;
		public bool Unmetered;
		public bool HasAttributes;
		public bool HasStaminaAttribute;
		public float StaminaCurrent;
		public bool SprintAllowed;
		public bool HasMoveSpeed, HasSprintSpeed, HasJumpSpeed, HasGravity, HasFastFall;
		public float MoveSpeedPct, SprintSpeedPct, JumpSpeedPct, GravityPct, FastFallPct;
		public int AbilityType;

		// The controller's settings.
		public bool CanJumpWhileSliding;
		/// <summary><c>Ease(StableMovementSharpness, deltaTime)</c>, worked out with the engine's exponential.</summary>
		public float StableMovementEase;
		public float AirAccelerationSpeed;
		public float MaxAirMoveSpeed;
		public float AirDrag;
		public float JumpBufferTime;
		public float CoyoteTime;
		public float JumpScalableForwardSpeed;
		public Vector3 Gravity;

		/// <summary>True when the step's scene is a cloud world (read only for a character whose controls are taken).</summary>
		public bool CloudWorld;
		public float DeathAltitude;

		/// <summary>The rotation step's answer (<see cref="KCCController.UpdateRotation"/>).</summary>
		public Quaternion Rotation;

		/// <summary>True when the character has an animator to hand the step's parameters to.</summary>
		public bool HasAnimation;
		/// <summary>The step's animator parameters (the stance is <see cref="IsCrouching"/>; swimming and climbing are off).</summary>
		public bool AnimationGrounded;
		public float AnimationSpeed;
	}

	public partial class KCCController
	{
		/// <summary>
		/// Why this controller's step cannot be taken from plain data: a movement mode the compiled step leaves to the motor
		/// (flight, swimming, climbing, an ability rush, a flying mount, a rising wind, a crouch or stand about to resize the capsule), or a
		/// setting it does not cover (colliders passed through, leaning to the ground). <see cref="MotorKernelRefusal.None"/>
		/// when it can. Read after the step's head (<see cref="KinematicCharacterMotor.RunPreStep"/>), which may have started
		/// a swim or a climb.
		/// </summary>
		public MotorKernelRefusal KernelRefusal()
		{
			MotorKernelRefusal refusal = MotorKernelRefusal.None;
			if (GetType() != typeof(KCCController) || Motor == null || !ReferenceEquals(Motor.CharacterController, this))
			{
				return MotorKernelRefusal.Subclass;
			}
			if (!stepPrepared)
			{
				refusal |= MotorKernelRefusal.NotPrepared;
			}
			if (CurrentCharacterState != KCCCharacterState.Default || isFlying || isSwimming || climb.IsClimbing || motionTicks > 0 ||
				(mounted && mountMotion.Flies) || isCrouching != crouchInputDown || Updraft.Near(StepScene, Motor.TransientPosition))
			{
				refusal |= MotorKernelRefusal.MovementMode;
			}
			if (NonBlockingColliders.Count > 0 || AlignUp == UpAlignment.GroundThenGravity)
			{
				refusal |= MotorKernelRefusal.ControllerSetting;
			}
			return refusal;
		}

		/// <summary>
		/// Fills <paramref name="s"/> for a compiled step of <paramref name="deltaTime"/> seconds, after the step's head ran
		/// and <see cref="KernelRefusal"/> and the motor's own said yes.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>The rotation, worked out early.</b> The motor's second phase calls <see cref="UpdateRotation"/> with the rotation
		/// the first phase left. For a step the compiled path takes that is the captured start rotation, untouched (no attached
		/// rigidbody, no platform turn), which the motor's refusal checks is the rotation it holds now; and every other thing the
		/// rotation step reads (the look input, the rush, the climb, the facing settings, the capsule's radius) the first phase
		/// does not change, nor does it read the ground (no ground-following lean). So the call made here, now, is the call the
		/// second phase would make, with the engine's own functions: the same rotation to the bit.
		/// </para>
		/// <para>
		/// <b>The snapshot.</b> Attributes, stamina, the ability and the mount are read here as the velocity step would read
		/// them: nothing changes them between this and the step (the other controllers of the tick run after every motor).
		/// </para>
		/// </remarks>
		public void ExportKernelState(ref KCCKernelState s, float deltaTime)
		{
			// The velocity step's first call; the caches it fills only save lookups.
			EnsureCached();

			s.MoveInputVector = moveInputVector;
			s.JumpRequested = jumpRequested;
			s.TimeSinceJumpRequested = timeSinceJumpRequested;
			s.TimeSinceLastAbleToJump = timeSinceLastAbleToJump;
			s.CrouchInputDown = crouchInputDown;
			s.SprintInputDown = sprintInputDown;
			s.IsCrouching = isCrouching;
			s.GravityAfterMove = gravityAfterMove;
			s.ClimbTicks = climb.Ticks;
			s.ControlsSuppressed = controlsSuppressedThisTick;

			s.Mounted = mounted;
			s.MountGroundSpeedMultiplier = mountMotion.GroundSpeedMultiplier;
			s.MountJumpSpeedMultiplier = mountMotion.JumpSpeedMultiplier;
			s.MountLeapSpeed = mountMotion.LeapSpeed;

			s.HeldStamina = heldStamina;
			s.Unmetered = Unmetered;
			s.HasAttributes = cachedAttributeController != null;
			s.HasStaminaAttribute = false;
			s.StaminaCurrent = 0f;
			if (cachedAttributeController != null && cachedAttributeController.TryGetStaminaAttribute(out CharacterResourceAttribute stamina))
			{
				s.HasStaminaAttribute = true;
				s.StaminaCurrent = stamina.CurrentValue;
			}
			s.SprintAllowed = SprintSpeedTemplate != null || Unmetered;
			ReadAttribute(ref moveSpeedSlot, MoveSpeedTemplate, out s.HasMoveSpeed, out s.MoveSpeedPct);
			ReadAttribute(ref sprintSpeedSlot, SprintSpeedTemplate, out s.HasSprintSpeed, out s.SprintSpeedPct);
			ReadAttribute(ref jumpSpeedSlot, JumpSpeedTemplate, out s.HasJumpSpeed, out s.JumpSpeedPct);
			ReadAttribute(ref gravitySlot, GravityTemplate, out s.HasGravity, out s.GravityPct);
			ReadAttribute(ref fastFallSlot, FastFallSpeedTemplate, out s.HasFastFall, out s.FastFallPct);
			s.AbilityType = cachedAbilityController != null ? (int)cachedAbilityController.GetCurrentAbilityType() : (int)AbilityType.None;

			s.CanJumpWhileSliding = CanJumpWhileSliding;
			s.StableMovementEase = Ease(StableMovementSharpness, deltaTime);
			s.AirAccelerationSpeed = AirAccelerationSpeed;
			s.MaxAirMoveSpeed = MaxAirMoveSpeed;
			s.AirDrag = AirDrag;
			s.JumpBufferTime = JumpBufferTime;
			s.CoyoteTime = CoyoteTime;
			s.JumpScalableForwardSpeed = JumpScalableForwardSpeed;
			s.Gravity = Constants.Character.Gravity;

			s.CloudWorld = false;
			s.DeathAltitude = 0f;
			if (controlsSuppressedThisTick && SceneCloudWorld.TryGet(StepScene, out SceneCloudWorld cloud))
			{
				s.CloudWorld = true;
				s.DeathAltitude = cloud.DeathAltitude;
			}

			Quaternion rotation = Motor.TransientRotation;
			UpdateRotation(ref rotation, deltaTime);
			s.Rotation = rotation;

			s.HasAnimation = cachedAnimationController != null;
			s.AnimationGrounded = false;
			s.AnimationSpeed = 0f;
		}

		/// <summary>An attribute as <see cref="CachedAttribute"/> finds it: whether there is one, and its final value as a share.</summary>
		private void ReadAttribute(ref AttributeSlot slot, CharacterAttributeTemplate template, out bool found, out float pct)
		{
			if (CachedAttribute(ref slot, cachedAttributeController, template) is CharacterAttribute attribute)
			{
				found = true;
				pct = attribute.FinalValueAsPct;
			}
			else
			{
				found = false;
				pct = 0f;
			}
		}

		/// <summary>
		/// Takes a compiled step's answer as this controller's own: the timers and the jump it settled, the stamina it held
		/// back, the gravity it left, the climb's wait, and its animator parameters, handed to the animator's held writes in
		/// the order <see cref="AfterCharacterUpdate"/> makes them.
		/// </summary>
		public void ImportKernelState(in KCCKernelState s)
		{
			jumpRequested = s.JumpRequested;
			timeSinceJumpRequested = s.TimeSinceJumpRequested;
			timeSinceLastAbleToJump = s.TimeSinceLastAbleToJump;
			gravityAfterMove = s.GravityAfterMove;
			climb.Ticks = s.ClimbTicks;
			heldStamina = s.HeldStamina;
			if (s.HasAnimation)
			{
				SetAnimationCrouching(isCrouching);
				SetAnimationGrounded(s.AnimationGrounded);
				SetAnimationSpeed(s.AnimationSpeed);
				SetAnimationSwimming(false, 0f);
				SetAnimationClimbing(false, 0f);
			}
		}

		/// <summary>
		/// The fields a step writes, as they stand now (after a managed step), into <paramref name="s"/>: what a check compares
		/// with a compiled step's answer.
		/// </summary>
		public void ExportKernelResult(ref KCCKernelState s)
		{
			s.JumpRequested = jumpRequested;
			s.TimeSinceJumpRequested = timeSinceJumpRequested;
			s.TimeSinceLastAbleToJump = timeSinceLastAbleToJump;
			s.GravityAfterMove = gravityAfterMove;
			s.ClimbTicks = climb.Ticks;
			s.HeldStamina = heldStamina;
			s.AnimationGrounded = pendingAnimation.Grounded;
			s.AnimationSpeed = pendingAnimation.Speed;
		}
	}
}
