using KinematicCharacterController;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// One tick of a character's movement as plain data: everything the motor step kernel (<see cref="KCCMotorKernel"/>)
	/// needs once the movement gates, the water tick, the carry and the step's pose capture have been worked out on the main
	/// thread. Holds no engine object, so a held step (<see cref="MotorStepBatch"/>) can carry it to a job worker.
	/// </summary>
	public struct KCCMotorStepInput
	{
		/// <summary>The forward stick, as the wire carries it.</summary>
		public float MoveAxisForward;

		/// <summary>The right stick, as the wire carries it.</summary>
		public float MoveAxisRight;

		/// <summary>The movement flags (<see cref="KCCMoveFlags"/>), after the root gate.</summary>
		public int MoveFlags;

		/// <summary>The eye at the start of the tick: the virtual camera's position (<see cref="CharacterAimOrigin"/>).</summary>
		public Vector3 Eye;

		/// <summary>The quantised aim, as the wire carries it (<see cref="AimDirectionCompression"/>).</summary>
		public Vector3 AimDirection;

		/// <summary>The body's heading offset from the aim, as the wire carries it (<see cref="AimConvergence"/>).</summary>
		public short HeadingOffset;

		/// <summary>
		/// True when <see cref="ResolvedRotation"/> is the movement rotation already (an observing client that carries a
		/// previous input's rotation forward); false to rebuild it from <see cref="AimDirection"/> and
		/// <see cref="HeadingOffset"/> in the step.
		/// </summary>
		public bool RotationResolved;

		/// <summary>The movement rotation, when <see cref="RotationResolved"/>.</summary>
		public Quaternion ResolvedRotation;

		/// <summary>True when a gate took the controls away this tick (dead, stunned, frozen, mesmerised).</summary>
		public bool ControlsSuppressed;

		/// <summary>What the platform or ship under the character conveys this tick, metres per second.</summary>
		public Vector3 PlatformVelocity;

		/// <summary>The yaw the ship under the character turned through this tick, degrees.</summary>
		public float PlatformTurn;

		/// <summary>The tick's length, seconds.</summary>
		public float DeltaTime;

		/// <summary>The input's tick.</summary>
		public uint Tick;
	}

	/// <summary>
	/// The motor step kernel: a tick's input applied to the controller and the motor stepped, from plain data
	/// (<see cref="KCCMotorStepInput"/>). The one definition of a movement step: the server runs it on a job worker for a
	/// held step (<see cref="MotorStepBatch"/>) and inline otherwise; a client runs it inline for its prediction and every
	/// replay. The same calls in the same order on the same state, so every peer reaches the same pose.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>What it touches.</b> The controller's input fields and the motor's state, the mount the controller reads
	/// (<see cref="ICharacterMount"/>, buff state, as the step's own <c>BeforeCharacterUpdate</c> already does), and the
	/// collision seam. No transform, no GameObject: the caller has run <see cref="KCCController.PrepareStep()"/>, which took
	/// the step's start pose and holds back every Unity-object write until <see cref="KCCController.FinishStep"/>.
	/// </para>
	/// <para>
	/// <b>Engine math off the main thread.</b> The rotation is rebuilt with <c>Quaternion.LookRotation</c> and
	/// <c>Quaternion.AngleAxis</c>, engine calls the motor step already makes on the workers (the controller's facing, the
	/// motor's platform turn), so they are the engine's own thread-safe math. They are called, not rewritten: a managed copy
	/// would have to be shown equal bit for bit on every input, and calling the same functions makes that true by
	/// construction.
	/// </para>
	/// </remarks>
	public static class KCCMotorKernel
	{
		/// <summary>
		/// The rotation the motor steers by: the aim turned onto the body's heading (<see cref="AimConvergence.MovementRotation"/>
		/// of <see cref="AimDirectionCompression.ToRotation"/>), unless the input carries it already.
		/// </summary>
		public static Quaternion MovementRotation(in KCCMotorStepInput step)
		{
			return step.RotationResolved
				? step.ResolvedRotation
				: AimConvergence.MovementRotation(AimDirectionCompression.ToRotation(step.AimDirection), step.HeadingOffset);
		}

		/// <summary>
		/// The input half of the step: the tick's input applied to <paramref name="characterController"/> (validated, clamped,
		/// turned by the view) and the platform's carry handed to <paramref name="motor"/>. No collision query and no engine
		/// object, so it may run on any thread; <see cref="Step"/> runs it first.
		/// </summary>
		/// <param name="motor">The character's motor.</param>
		/// <param name="characterController">The character's controller (the motor's callbacks).</param>
		/// <param name="step">The tick's input.</param>
		public static void ApplyInput(KinematicCharacterMotor motor, KCCController characterController, in KCCMotorStepInput step)
		{
			KCCInputReplicateData kccInput = new KCCInputReplicateData(
				step.MoveAxisForward, step.MoveAxisRight, step.MoveFlags,
				step.Eye,
				MovementRotation(step));
			kccInput.SetTick(step.Tick);
			bool controlsSuppressed = step.ControlsSuppressed;
			characterController.SetInputs(ref kccInput, controlsSuppressed);

			/* The motor conveys this velocity only when the platform is moving UP into the character (dot > 0.5) or the
			 * character is stably grounded on it; see the FISHMMO EDIT in KinematicCharacterMotor.UpdatePhase1. */
			Vector3 platformVelocity = step.PlatformVelocity;
			float platformTurn = step.PlatformTurn;
			motor.SetPlatformVelocity(platformVelocity, platformTurn);
		}

		/// <summary>
		/// A whole movement step: <see cref="ApplyInput"/>, then the motor's two phases (ground solving, sweeps, the
		/// controller's rotation and velocity callbacks), all through the motor's collision seam.
		/// </summary>
		/// <param name="motor">The character's motor.</param>
		/// <param name="characterController">The character's controller (the motor's callbacks).</param>
		/// <param name="step">The tick's input.</param>
		public static void Step(KinematicCharacterMotor motor, KCCController characterController, in KCCMotorStepInput step)
		{
			ApplyInput(motor, characterController, step);
			motor.UpdatePhase1(step.DeltaTime);
			motor.UpdatePhase2(step.DeltaTime);
		}

		/// <summary>
		/// The first part of <see cref="Step"/> taken apart: <see cref="ApplyInput"/> and the head of the motor's first phase
		/// (<see cref="KinematicCharacterMotor.RunPreStep"/>: the NaN guards and the controller's <c>BeforeCharacterUpdate</c>).
		/// <see cref="Finish"/> after it does the rest: together, every call of <see cref="Step"/> once, in its order.
		/// </summary>
		public static void Begin(KinematicCharacterMotor motor, KCCController characterController, in KCCMotorStepInput step)
		{
			ApplyInput(motor, characterController, step);
			motor.RunPreStep(step.DeltaTime);
		}

		/// <summary>The rest of a step begun with <see cref="Begin"/>: the motor's two phases (the first without its head).</summary>
		public static void Finish(KinematicCharacterMotor motor, in KCCMotorStepInput step)
		{
			motor.UpdatePhase1(step.DeltaTime);
			motor.UpdatePhase2(step.DeltaTime);
		}
	}
}
