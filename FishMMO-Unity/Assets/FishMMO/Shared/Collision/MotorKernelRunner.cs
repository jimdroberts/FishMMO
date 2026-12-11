using System;
using System.Threading;
using FishMMO.Shared;
using KinematicCharacterController;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;

namespace FishMMO.Collision
{
	/// <summary>
	/// The compiled motor step for the server's parallel pass (<see cref="MotorKernelBatch"/>): each run of motors is three
	/// jobs, one after the other. The first (managed) applies each step's input, runs the motor's step head, and either
	/// exports the motor and controller as plain data or, for a step the compiled code does not take, finishes it as managed
	/// code right there. The second is the compiled step over every exported row (<see cref="MotorKernelJob"/>). The third
	/// (managed) takes each answer back into its motor and controller, or finishes a step the compiled code gave back, or in
	/// <see cref="MotorKernelMode.Check"/> steps the managed motor from the same start and compares.
	/// </summary>
	internal sealed unsafe class MotorKernelRunner : IMotorKernelRunner, IDisposable
	{
		/// <summary>
		/// How far a check lets a float differ, as a share of its size: 0 (to the bit) on a server; the editor's tests raise it,
		/// since the editor's Mono may keep the managed step's floats in more precision than the compiled step does.
		/// </summary>
		internal static float CheckTolerance;

		private NativeArray<MotorKernelRow> rows;
		private NativeArray<MotorRegion> savedRegions;

		public void EnsureCapacity(int count)
		{
			if (rows.IsCreated && rows.Length >= count)
			{
				return;
			}
			int capacity = Math.Max(count, Math.Max(64, rows.IsCreated ? rows.Length * 2 : 0));
			Dispose();
			rows = new NativeArray<MotorKernelRow>(capacity, Allocator.Persistent, NativeArrayOptions.ClearMemory);
			savedRegions = new NativeArray<MotorRegion>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
		}

		public JobHandle Schedule(int first, int count, int batchSize)
		{
			EnsureCapacity(first + count);
			bool check = MotorKernelBatch.Mode == MotorKernelMode.Check;
			JobHandle begin = new BeginJob { Rows = rows, First = first }.Schedule(count, batchSize);
			JobHandle step = new MotorKernelJob
			{
				Rows = rows,
				SavedRegions = savedRegions,
				First = first,
				Offsets = UnityPhysicsMotorCollision.ContextOffsets,
				Near = UnityPhysicsMotorCollision.NearQueries ? 1 : 0,
				NearMargin = UnityPhysicsMotorCollision.NearMargin,
				Epsilon = Mathf.Epsilon,
			}.Schedule(count, batchSize, begin);
			return new FinishJob { Rows = rows, SavedRegions = savedRegions, First = first, Check = check }.Schedule(count, batchSize, step);
		}

		/// <summary>Frees the rows (no pass running); the next pass makes them again.</summary>
		public void Dispose()
		{
			if (rows.IsCreated)
			{
				rows.Dispose();
			}
			if (savedRegions.IsCreated)
			{
				savedRegions.Dispose();
			}
		}

		/// <summary>The first part of each step (managed; see the class remarks).</summary>
		private struct BeginJob : IJobParallelFor
		{
			[NativeDisableContainerSafetyRestriction] public NativeArray<MotorKernelRow> Rows;
			public int First;

			public void Execute(int index)
			{
				int i = First + index;
				MotorKernelRow* row = (MotorKernelRow*)NativeArrayUnsafeUtility.GetUnsafePtr(Rows) + i;
				row->Status = MotorKernelStatus.Managed;
				IKernelMotorStep step = MotorKernelBatch.Pass[i];
				if (step == null)
				{
					return;
				}
				MotorStepBatch.OffMain = true;
				try
				{
					Begin(step, row);
				}
				finally
				{
					MotorStepBatch.OffMain = false;
				}
			}

			private static void Begin(IKernelMotorStep step, MotorKernelRow* row)
			{
				if (!step.KernelBegin())
				{
					// It threw: the step keeps the fault for its finish, as a managed step's would.
					return;
				}
				try
				{
					KinematicCharacterMotor motor = step.KernelMotor;
					KCCController controller = step.KernelController;
					MotorKernelRefusal refusal = motor.KernelRefusal();
					if (refusal == MotorKernelRefusal.None)
					{
						refusal |= controller.KernelRefusal();
					}
					if (refusal == MotorKernelRefusal.None)
					{
						motor.ExportKernelState(ref row->Motor);
						if (!(motor.Collision is UnityPhysicsMotorCollision collision) ||
							!collision.TryKernelHandles(row->Motor.QueryRadius, row->Motor.QueryHeight, row->Motor.QueryCenter,
								out row->Worlds, out row->Region, out row->Scratch, out row->MotorShape))
						{
							refusal |= MotorKernelRefusal.Collision;
						}
					}
					if (refusal != MotorKernelRefusal.None)
					{
						MotorKernelBatch.CountRefusal(refusal);
						step.KernelFinishManaged();
						return;
					}
					float deltaTime = step.KernelDeltaTime;
					controller.ExportKernelState(ref row->Controller, deltaTime);
					row->DeltaTime = deltaTime;
					row->Status = MotorKernelStatus.Ready;
				}
				catch (Exception)
				{
					// The step is finished as managed code, which keeps its own fault if it throws again.
					row->Status = MotorKernelStatus.Managed;
					step.KernelFinishManaged();
				}
			}
		}

		/// <summary>The last part of each step (managed; see the class remarks).</summary>
		private struct FinishJob : IJobParallelFor
		{
			[NativeDisableContainerSafetyRestriction] public NativeArray<MotorKernelRow> Rows;
			[NativeDisableContainerSafetyRestriction] public NativeArray<MotorRegion> SavedRegions;
			public int First;
			public bool Check;

			public void Execute(int index)
			{
				int i = First + index;
				MotorKernelRow* row = (MotorKernelRow*)NativeArrayUnsafeUtility.GetUnsafePtr(Rows) + i;
				int status = row->Status;
				if (status != MotorKernelStatus.Done && status != MotorKernelStatus.Bailed && status != MotorKernelStatus.Ready)
				{
					return;
				}
				IKernelMotorStep step = MotorKernelBatch.Pass[i];
				MotorStepBatch.OffMain = true;
				try
				{
					if (status != MotorKernelStatus.Done)
					{
						// Given back (or, never expected, not stepped): the managed step from the state the motor still holds.
						Interlocked.Increment(ref MotorKernelBatch.Bails);
						MotorKernelBatch.CountRefusal(MotorKernelRefusal.Bailed);
						step.KernelFinishManaged();
						return;
					}
					if (Check)
					{
						MotorRegion* saved = (MotorRegion*)NativeArrayUnsafeUtility.GetUnsafePtr(SavedRegions) + i;
						MotorKernel.RestoreRegion(row, saved);
						step.KernelFinishManaged();
						Compare(step, row);
						return;
					}
					Take(step, row);
				}
				catch (Exception)
				{
					Interlocked.Increment(ref MotorStepBatch.Faults);
					step.KernelDone();
				}
				finally
				{
					MotorStepBatch.OffMain = false;
				}
			}

			[ThreadStatic] private static OverlapResult[] overlaps;

			/// <summary>The compiled step's answer as the motor's and controller's own, its query counts added where the managed step adds them.</summary>
			private static void Take(IKernelMotorStep step, MotorKernelRow* row)
			{
				OverlapResult[] taken = overlaps ??= new OverlapResult[KinematicCharacterMotor.MaxRigidbodyOverlapsCount];
				int count = Math.Min(row->Overlaps.Length, taken.Length);
				for (int i = 0; i < count; ++i)
				{
					taken[i] = row->Overlaps[i];
				}
				KinematicCharacterMotor motor = step.KernelMotor;
				motor.ImportKernelState(row->Motor, taken);
				step.KernelController.ImportKernelState(row->Controller);
				if (row->StatOverlaps != 0)
				{
					Interlocked.Add(ref KinematicCharacterMotor.StatOverlaps, row->StatOverlaps);
				}
				if (row->StatSweeps != 0)
				{
					Interlocked.Add(ref KinematicCharacterMotor.StatSweeps, row->StatSweeps);
				}
				if (row->StatGroundSweeps != 0)
				{
					Interlocked.Add(ref KinematicCharacterMotor.StatGroundSweeps, row->StatGroundSweeps);
				}
				if (row->StatRaycasts != 0)
				{
					Interlocked.Add(ref KinematicCharacterMotor.StatRaycasts, row->StatRaycasts);
				}
				if (motor.Collision is UnityPhysicsMotorCollision collision)
				{
					collision.NoteKernelQueries(row->NearQueries);
				}
				Interlocked.Increment(ref MotorKernelBatch.KernelSteps);
				step.KernelDone();
			}

			/// <summary>Check mode: the managed step (kept) against the compiled one's answer, field by field, to the bit.</summary>
			private static void Compare(IKernelMotorStep step, MotorKernelRow* row)
			{
				var managed = new MotorKernelState();
				step.KernelMotor.ExportKernelState(ref managed);
				var controller = row->Controller;
				step.KernelController.ExportKernelResult(ref controller);
				long differing = MotorKernelCheck.Differences(row->Motor, managed, row->Controller, controller, ref row->Overlaps, step.KernelMotor, CheckTolerance);
				Interlocked.Increment(ref MotorKernelBatch.Checked);
				if (differing == 0)
				{
					return;
				}
				Interlocked.Increment(ref MotorKernelBatch.Disagreed);
				for (int field = 0; field < MotorKernelBatch.FieldDifferences.Length; ++field)
				{
					if ((differing & (1L << field)) != 0)
					{
						Interlocked.Increment(ref MotorKernelBatch.FieldDifferences[field]);
					}
				}
			}
		}
	}

	/// <summary>Compares a compiled step's answer with a managed step's, field by field (<see cref="MotorKernelBatch.FieldNames"/>).</summary>
	internal static class MotorKernelCheck
	{
		/// <summary>
		/// A bit per field of <see cref="MotorKernelBatch.FieldNames"/> that differs between the compiled answer
		/// (<paramref name="kernel"/>, <paramref name="kernelController"/>, <paramref name="kernelOverlaps"/>) and the managed one
		/// (<paramref name="managed"/>, <paramref name="managedController"/>, and <paramref name="motor"/>'s own overlaps).
		/// <paramref name="tolerance"/> 0 compares floats to the bit; above 0 (the editor, whose managed floats keep extra
		/// precision) lets them differ by that much of their size.
		/// </summary>
		public static long Differences(in MotorKernelState kernel, in MotorKernelState managed, in KCCKernelState kernelController,
			in KCCKernelState managedController, ref FixedList512Bytes<OverlapResult> kernelOverlaps, KinematicCharacterMotor motor, float tolerance)
		{
			long bits = 0;
			void Mark(int field, bool same)
			{
				if (!same)
				{
					bits |= 1L << field;
				}
			}
			Mark(0, Same(kernel.TransientPosition, managed.TransientPosition, tolerance));
			Mark(1, Same(kernel.TransientRotation, managed.TransientRotation, tolerance));
			Mark(2, Same(kernel.CharacterUp, managed.CharacterUp, tolerance));
			Mark(3, Same(kernel.CharacterForward, managed.CharacterForward, tolerance));
			Mark(4, Same(kernel.CharacterRight, managed.CharacterRight, tolerance));
			Mark(5, Same(kernel.BaseVelocity, managed.BaseVelocity, tolerance));
			Mark(6, Same(kernel.AttachedRigidbodyVelocity, managed.AttachedRigidbodyVelocity, tolerance));
			CharacterGroundingReport a = kernel.GroundingStatus, b = managed.GroundingStatus;
			Mark(7, a.FoundAnyGround == b.FoundAnyGround && a.IsStableOnGround == b.IsStableOnGround && a.SnappingPrevented == b.SnappingPrevented &&
				Same(a.GroundNormal, b.GroundNormal, tolerance) && Same(a.InnerGroundNormal, b.InnerGroundNormal, tolerance) &&
				Same(a.OuterGroundNormal, b.OuterGroundNormal, tolerance) && a.GroundBodyFlags == b.GroundBodyFlags);
			Mark(8, a.GroundBody.Id == b.GroundBody.Id);
			Mark(9, Same(a.GroundPoint, b.GroundPoint, tolerance));
			CharacterTransientGroundingReport la = kernel.LastGroundingStatus, lb = managed.LastGroundingStatus;
			Mark(10, la.FoundAnyGround == lb.FoundAnyGround && la.IsStableOnGround == lb.IsStableOnGround && la.SnappingPrevented == lb.SnappingPrevented &&
				Same(la.GroundNormal, lb.GroundNormal, tolerance) && Same(la.InnerGroundNormal, lb.InnerGroundNormal, tolerance) &&
				Same(la.OuterGroundNormal, lb.OuterGroundNormal, tolerance));
			Mark(11, kernel.LastMovementIterationFoundAnyGround == managed.LastMovementIterationFoundAnyGround);
			Mark(12, kernel.MustUnground == managed.MustUnground);
			Mark(13, Same(kernel.MustUngroundTimeCounter, managed.MustUngroundTimeCounter, tolerance));
			bool overlapsSame = kernel.OverlapsCount == managed.OverlapsCount && kernelOverlaps.Length == managed.OverlapsCount;
			for (int i = 0; overlapsSame && i < managed.OverlapsCount; ++i)
			{
				OverlapResult mine = kernelOverlaps[i], theirs = motor.KernelOverlapAt(i);
				overlapsSame = mine.Body.Id == theirs.Body.Id && Same(mine.Normal, theirs.Normal, tolerance);
			}
			Mark(14, overlapsSame);
			Mark(15, Same(kernel.InitialSimulationPosition, managed.InitialSimulationPosition, tolerance) &&
				Same(kernel.InitialSimulationRotation, managed.InitialSimulationRotation, tolerance));
			Mark(16, kernelController.JumpRequested == managedController.JumpRequested);
			Mark(17, Same(kernelController.TimeSinceJumpRequested, managedController.TimeSinceJumpRequested, tolerance) &&
				Same(kernelController.TimeSinceLastAbleToJump, managedController.TimeSinceLastAbleToJump, tolerance));
			Mark(18, Same(kernelController.GravityAfterMove, managedController.GravityAfterMove, tolerance));
			Mark(19, Same(kernelController.HeldStamina, managedController.HeldStamina, tolerance));
			Mark(20, kernelController.ClimbTicks == managedController.ClimbTicks);
			Mark(21, !kernelController.HasAnimation || (kernelController.AnimationGrounded == managedController.AnimationGrounded &&
				Same(kernelController.AnimationSpeed, managedController.AnimationSpeed, tolerance)));
			Mark(22, kernel.StepPoseCaptured == managed.StepPoseCaptured && Same(kernel.PlatformVelocity, managed.PlatformVelocity, tolerance) &&
				Same(kernel.PlatformTurn, managed.PlatformTurn, tolerance));
			return bits;
		}

		public static bool Same(float a, float b, float tolerance)
		{
			if (BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b))
			{
				return true;
			}
			if (tolerance <= 0f)
			{
				return false;
			}
			float scale = Math.Max(1f, Math.Max(Math.Abs(a), Math.Abs(b)));
			return Math.Abs(a - b) <= tolerance * scale;
		}

		public static bool Same(Vector3 a, Vector3 b, float tolerance) =>
			Same(a.x, b.x, tolerance) && Same(a.y, b.y, tolerance) && Same(a.z, b.z, tolerance);

		public static bool Same(Quaternion a, Quaternion b, float tolerance) =>
			Same(a.x, b.x, tolerance) && Same(a.y, b.y, tolerance) && Same(a.z, b.z, tolerance) && Same(a.w, b.w, tolerance);
	}
}
