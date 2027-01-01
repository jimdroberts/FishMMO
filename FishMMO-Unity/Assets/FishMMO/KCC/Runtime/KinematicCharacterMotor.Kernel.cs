using System;
using UnityEngine;

namespace KinematicCharacterController
{
	/* FISHMMO EDIT: the motor's state and settings as plain data, for the server's compiled step (MotorKernel, in the
	 * FishMMO.Collision assembly). The motor itself is unchanged: this file only reads its fields into a
	 * MotorKernelState before a step and writes a stepped state back after it, and lets the step's head (the NaN guards and
	 * the controller's BeforeCharacterUpdate) run apart from the rest of UpdatePhase1. */

	/// <summary>Why a motor's step cannot be taken by the compiled step; the motor then steps as it always did.</summary>
	[Flags]
	public enum MotorKernelRefusal
	{
		None = 0,
		/// <summary>A subclass of the motor or of its controller (their virtual methods are not the compiled step's).</summary>
		Subclass = 1 << 0,
		/// <summary>A MoveCharacter or RotateCharacter is waiting.</summary>
		PendingMove = 1 << 1,
		/// <summary>Attached to a rigidbody, or one is forced (AttachedRigidbodyOverride).</summary>
		AttachedRigidbody = 1 << 2,
		/// <summary>A planar constraint.</summary>
		PlanarConstraint = 1 << 3,
		/// <summary>The step's pose was not captured beforehand, or its head did not run apart.</summary>
		NotPrepared = 1 << 4,
		/// <summary>A platform or ship carries the character this step.</summary>
		Platform = 1 << 5,
		/// <summary>The motor's rotation is not the captured pose's (the rotation step would see another start).</summary>
		RotationMoved = 1 << 6,
		/// <summary>Flying, swimming, climbing, an ability rush, a flying mount, or a crouch about to change.</summary>
		MovementMode = 1 << 7,
		/// <summary>Colliders set to be passed through (NonBlockingColliders), or ground-following lean.</summary>
		ControllerSetting = 1 << 8,
		/// <summary>The collision backend cannot be reached from compiled code (PhysX, a streamed world, worlds not ready).</summary>
		Collision = 1 << 9,
		/// <summary>The compiled step met something it leaves to the motor (a rigidbody) and gave the step back.</summary>
		Bailed = 1 << 10,
	}

	/// <summary>
	/// Everything a character motor's step reads and writes, as plain data (<see cref="KinematicCharacterMotor.ExportKernelState"/>,
	/// <see cref="KinematicCharacterMotor.ImportKernelState"/>): its pose and velocities, its grounding, its timers, and the
	/// settings and capsule the step reads. No engine object, so a compiled job can step it.
	/// </summary>
	public struct MotorKernelState
	{
		// The step's state.
		public Vector3 TransientPosition;
		public Quaternion TransientRotation;
		public Vector3 CharacterUp;
		public Vector3 CharacterForward;
		public Vector3 CharacterRight;
		public Vector3 InitialSimulationPosition;
		public Quaternion InitialSimulationRotation;
		public Vector3 StepStartPosition;
		public Quaternion StepStartRotation;
		public bool StepPoseCaptured;
		public Vector3 BaseVelocity;
		public Vector3 AttachedRigidbodyVelocity;
		public CharacterGroundingReport GroundingStatus;
		public CharacterTransientGroundingReport LastGroundingStatus;
		public bool LastMovementIterationFoundAnyGround;
		public bool MustUnground;
		public float MustUngroundTimeCounter;
		public Vector3 PlatformVelocity;
		public float PlatformTurn;
		/// <summary>Overlaps the step solved (their entries travel beside the state, see <see cref="KinematicCharacterMotor.Overlaps"/>).</summary>
		public int OverlapsCount;

		// The settings the step reads.
		public int CollidableLayers;
		public int StableGroundLayers;
		public float MaxStableSlopeAngle;
		public float MaxStableDenivelationAngle;
		public StepHandlingMethod StepHandling;
		public float MaxStepHeight;
		public bool AllowSteppingWithoutStableGrounding;
		public float MinRequiredStepDepth;
		public bool LedgeAndDenivelationHandling;
		public float MaxStableDistanceFromLedge;
		public float MaxVelocityForLedgeSnap;
		public bool InteractiveRigidbodyHandling;
		public RigidbodyInteractionType RigidbodyInteractionType;
		public bool PreserveAttachedRigidbodyMomentum;
		public int MaxMovementIterations;
		public int MaxDecollisionIterations;
		public bool CheckMovementInitialOverlaps;
		public bool KillVelocityWhenExceedMaxMovementIterations;
		public bool KillRemainingMovementWhenExceedMaxMovementIterations;
		public bool DiscreteCollisionEvents;
		public float GroundDetectionExtraDistance;
		public bool SolveMovementCollisions;
		public bool SolveGrounding;

		// The capsule: the authored radius (the ground probe's reach), the queries' capsule, and the offsets to its points.
		public float CapsuleRadius;
		public float QueryRadius;
		public float QueryHeight;
		public Vector3 QueryCenter;
		public Vector3 ToCapsuleCenter;
		public Vector3 ToCapsuleBottom;
		public Vector3 ToCapsuleTop;
		public Vector3 ToCapsuleBottomHemi;
		public Vector3 ToCapsuleTopHemi;
		/// <summary>The character's own capsule as a body (the self filter).</summary>
		public ulong SelfBody;

		/// <summary>
		/// The smallest clamped cosine between the character's up and a normal at which <c>Vector3.Angle</c> is within
		/// <see cref="MaxStableSlopeAngle"/> (<see cref="KinematicCharacterMotor.AngleWithinThreshold"/>); +infinity when none is.
		/// </summary>
		public float StableCosine;
		/// <summary>As <see cref="StableCosine"/>, for <see cref="MaxStableDenivelationAngle"/>.</summary>
		public float DenivelationCosine;
	}

	public partial class KinematicCharacterMotor
	{
		/// <summary>True between <see cref="RunPreStep"/> and the <see cref="UpdatePhase1"/> (or the imported step) it belongs to.</summary>
		private bool _preStepTaken;

		/// <summary>The angle the cached thresholds were worked out for, as bits (below any int's until the first).</summary>
		private long _stableCosineFor = long.MinValue, _denivelationCosineFor = long.MinValue;
		private float _stableCosine, _denivelationCosine;

		/// <summary>
		/// Runs the head of the next <see cref="UpdatePhase1"/> now: the step counter, the NaN guards and the controller's
		/// <c>BeforeCharacterUpdate</c>. That <see cref="UpdatePhase1"/> then starts after them, so a step taken apart this
		/// way does every one of its operations once, in its order.
		/// </summary>
		public void RunPreStep(float deltaTime)
		{
			PreStep(deltaTime);
			_preStepTaken = true;
			/* The rotation the rest of the phase starts from, taken now rather than at its start: the field alone, as the phase
			 * itself takes it (which it then does again, to the same bits). Between here and there nothing reads it but the
			 * compiled step's export, whose early rotation step must see the rotation the second phase will see; the rotation
			 * the last step left and the one read back from the transform can differ in their last bits. */
			if (_stepPoseCaptured)
			{
				_transientRotation = _stepStartRotation;
			}
		}

		/// <summary>The motor's capsule as its queries use it.</summary>
		public MotorCapsule StepCapsule => QueryCapsule;

		/// <summary>
		/// Takes the pose the coming step starts from along by <paramref name="displacement"/> (a platform that pushed the body).
		/// Between <see cref="CaptureStepPose"/> and the step.
		/// </summary>
		public void ShiftStepPose(Vector3 displacement) => _stepStartPosition += displacement;

		/// <summary>True between <see cref="RunPreStep"/> and the step it began.</summary>
		public bool PreStepTaken => _preStepTaken;

		/// <summary>
		/// Why this motor's step, begun with <see cref="RunPreStep"/> on a captured pose, cannot be stepped from its exported state
		/// (<see cref="MotorKernelRefusal.None"/> when it can).
		/// </summary>
		public MotorKernelRefusal KernelRefusal()
		{
			MotorKernelRefusal refusal = MotorKernelRefusal.None;
			if (GetType() != typeof(KinematicCharacterMotor) || CharacterController == null)
			{
				refusal |= MotorKernelRefusal.Subclass;
			}
			if (_movePositionDirty || _moveRotationDirty)
			{
				refusal |= MotorKernelRefusal.PendingMove;
			}
			if (!ReferenceEquals(_attachedRigidbody, null) || !ReferenceEquals(AttachedRigidbodyOverride, null) || _isMovingFromAttachedRigidbody)
			{
				refusal |= MotorKernelRefusal.AttachedRigidbody;
			}
			if (HasPlanarConstraint)
			{
				refusal |= MotorKernelRefusal.PlanarConstraint;
			}
			if (!_stepPoseCaptured || !_preStepTaken)
			{
				refusal |= MotorKernelRefusal.NotPrepared;
			}
			// UpdatePhase1's own test for a carry (Vector3's approximate inequality), and any turn at all.
			if (_platformVelocity != Vector3.zero || _platformTurn != 0f)
			{
				refusal |= MotorKernelRefusal.Platform;
			}
			if (!SameBits(_transientRotation, _stepStartRotation))
			{
				refusal |= MotorKernelRefusal.RotationMoved;
			}
			return refusal;
		}

		private static bool SameBits(Quaternion a, Quaternion b) =>
			BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x) &&
			BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y) &&
			BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z) &&
			BitConverter.SingleToInt32Bits(a.w) == BitConverter.SingleToInt32Bits(b.w);

		/// <summary>The motor's state and settings as they stand (any time; the step's own fields included).</summary>
		public void ExportKernelState(ref MotorKernelState s)
		{
			s.TransientPosition = _transientPosition;
			s.TransientRotation = _transientRotation;
			s.CharacterUp = _characterUp;
			s.CharacterForward = _characterForward;
			s.CharacterRight = _characterRight;
			s.InitialSimulationPosition = _initialSimulationPosition;
			s.InitialSimulationRotation = _initialSimulationRotation;
			s.StepStartPosition = _stepStartPosition;
			s.StepStartRotation = _stepStartRotation;
			s.StepPoseCaptured = _stepPoseCaptured;
			s.BaseVelocity = BaseVelocity;
			s.AttachedRigidbodyVelocity = _attachedRigidbodyVelocity;
			s.GroundingStatus = GroundingStatus;
			s.LastGroundingStatus = LastGroundingStatus;
			s.LastMovementIterationFoundAnyGround = LastMovementIterationFoundAnyGround;
			s.MustUnground = _mustUnground;
			s.MustUngroundTimeCounter = _mustUngroundTimeCounter;
			s.PlatformVelocity = _platformVelocity;
			s.PlatformTurn = _platformTurn;
			s.OverlapsCount = _overlapsCount;

			s.CollidableLayers = CollidableLayers;
			s.StableGroundLayers = StableGroundLayers;
			s.MaxStableSlopeAngle = MaxStableSlopeAngle;
			s.MaxStableDenivelationAngle = MaxStableDenivelationAngle;
			s.StepHandling = StepHandling;
			s.MaxStepHeight = MaxStepHeight;
			s.AllowSteppingWithoutStableGrounding = AllowSteppingWithoutStableGrounding;
			s.MinRequiredStepDepth = MinRequiredStepDepth;
			s.LedgeAndDenivelationHandling = LedgeAndDenivelationHandling;
			s.MaxStableDistanceFromLedge = MaxStableDistanceFromLedge;
			s.MaxVelocityForLedgeSnap = MaxVelocityForLedgeSnap;
			s.InteractiveRigidbodyHandling = InteractiveRigidbodyHandling;
			s.RigidbodyInteractionType = RigidbodyInteractionType;
			s.PreserveAttachedRigidbodyMomentum = PreserveAttachedRigidbodyMomentum;
			s.MaxMovementIterations = MaxMovementIterations;
			s.MaxDecollisionIterations = MaxDecollisionIterations;
			s.CheckMovementInitialOverlaps = CheckMovementInitialOverlaps;
			s.KillVelocityWhenExceedMaxMovementIterations = KillVelocityWhenExceedMaxMovementIterations;
			s.KillRemainingMovementWhenExceedMaxMovementIterations = KillRemainingMovementWhenExceedMaxMovementIterations;
			s.DiscreteCollisionEvents = DiscreteCollisionEvents;
			s.GroundDetectionExtraDistance = GroundDetectionExtraDistance;
			s.SolveMovementCollisions = _solveMovementCollisions;
			s.SolveGrounding = _solveGrounding;

			MotorCapsule capsule = QueryCapsule;
			s.CapsuleRadius = CapsuleRadius;
			s.QueryRadius = capsule.Radius;
			s.QueryHeight = capsule.Height;
			s.QueryCenter = capsule.Center;
			s.ToCapsuleCenter = _characterTransformToCapsuleCenter;
			s.ToCapsuleBottom = _characterTransformToCapsuleBottom;
			s.ToCapsuleTop = _characterTransformToCapsuleTop;
			s.ToCapsuleBottomHemi = _characterTransformToCapsuleBottomHemi;
			s.ToCapsuleTopHemi = _characterTransformToCapsuleTopHemi;
			s.SelfBody = SelfBody.Id;

			s.StableCosine = CachedThreshold(MaxStableSlopeAngle, ref _stableCosineFor, ref _stableCosine);
			s.DenivelationCosine = CachedThreshold(MaxStableDenivelationAngle, ref _denivelationCosineFor, ref _denivelationCosine);
		}

		/// <summary>
		/// Takes a step stepped from <see cref="ExportKernelState"/> as this motor's own: the state the step writes, as
		/// <see cref="UpdatePhase1"/> and <see cref="UpdatePhase2"/> would have left it. <paramref name="overlaps"/> holds the
		/// step's first <see cref="MotorKernelState.OverlapsCount"/> solved overlaps.
		/// </summary>
		public void ImportKernelState(in MotorKernelState s, OverlapResult[] overlaps)
		{
			_transientPosition = s.TransientPosition;
			_transientRotation = s.TransientRotation;
			_characterUp = s.CharacterUp;
			_characterForward = s.CharacterForward;
			_characterRight = s.CharacterRight;
			_initialSimulationPosition = s.InitialSimulationPosition;
			_initialSimulationRotation = s.InitialSimulationRotation;
			_stepPoseCaptured = s.StepPoseCaptured;
			BaseVelocity = s.BaseVelocity;
			_attachedRigidbodyVelocity = s.AttachedRigidbodyVelocity;
			GroundingStatus = s.GroundingStatus;
			LastGroundingStatus = s.LastGroundingStatus;
			LastMovementIterationFoundAnyGround = s.LastMovementIterationFoundAnyGround;
			_mustUnground = s.MustUnground;
			_mustUngroundTimeCounter = s.MustUngroundTimeCounter;
			_platformVelocity = s.PlatformVelocity;
			_platformTurn = s.PlatformTurn;
			int count = Math.Min(s.OverlapsCount, _overlaps.Length);
			for (int i = 0; i < count; ++i)
			{
				_overlaps[i] = overlaps[i];
			}
			_overlapsCount = count;

			// What UpdatePhase1 resets on every step the compiled step takes (it never attaches a rigidbody).
			_rigidbodyProjectionHitCount = 0;
			_lastSolvedOverlapNormalDirty = false;
			if (InteractiveRigidbodyHandling)
			{
				_lastAttachedRigidbody = _attachedRigidbody;
			}
			_preStepTaken = false;
		}

		/// <summary>One of the overlaps the last step solved (the first <see cref="MotorKernelState.OverlapsCount"/>), for a check.</summary>
		public OverlapResult KernelOverlapAt(int index) => _overlaps[index];

		/// <summary>
		/// The smallest float cosine <c>c</c> in [-1, 1] for which <c>Vector3.Angle</c>'s last step,
		/// <c>(float)Math.Acos(c) * 57.29578f</c>, is at most <paramref name="maxDegrees"/>; +infinity when none is (a negative or
		/// NaN limit). That step falls as <c>c</c> rises, so "the angle between <c>a</c> and <c>b</c> is at most the limit" is
		/// exactly "<c>Vector3.Angle</c>'s clamped cosine of them is at least this", with no arc cosine left to evaluate.
		/// </summary>
		/// <remarks>
		/// Found by halving over the floats' order, with this process's own <c>Math.Acos</c>: the same function the managed
		/// <c>Vector3.Angle</c> calls, so the threshold agrees with it on every cosine wherever the arc cosine falls with its
		/// argument, which every C library's does.
		/// </remarks>
		public static float AngleWithinThreshold(float maxDegrees)
		{
			int low = OrderKey(-1f);
			int high = OrderKey(1f);
			if (!Within(1f, maxDegrees))
			{
				return float.PositiveInfinity;
			}
			while (low < high)
			{
				int middle = (int)(((long)low + high) >> 1);
				if (Within(FromOrderKey(middle), maxDegrees))
				{
					high = middle;
				}
				else
				{
					low = middle + 1;
				}
			}
			return FromOrderKey(low);
		}

		private static bool Within(float cosine, float maxDegrees) => (float)Math.Acos(cosine) * 57.29578f <= maxDegrees;

		/// <summary>A float's place among the floats as an int (negative floats below the positive ones; -0 and +0 alike).</summary>
		private static int OrderKey(float value)
		{
			int bits = BitConverter.SingleToInt32Bits(value);
			return bits < 0 ? -(bits & 0x7FFFFFFF) : bits;
		}

		private static float FromOrderKey(int key) =>
			key < 0 ? BitConverter.Int32BitsToSingle((-key) | unchecked((int)0x80000000)) : BitConverter.Int32BitsToSingle(key);

		private static float CachedThreshold(float degrees, ref long forBits, ref float threshold)
		{
			int bits = BitConverter.SingleToInt32Bits(degrees);
			if (bits != forBits)
			{
				threshold = AngleWithinThreshold(degrees);
				forBits = bits;
			}
			return threshold;
		}
	}
}
