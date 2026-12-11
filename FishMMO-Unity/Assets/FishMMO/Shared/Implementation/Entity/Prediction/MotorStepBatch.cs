using System;
using System.Threading;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Jobs;

namespace FishMMO.Shared
{
	/// <summary>How the server steps its players' character motors (SceneServer.cfg MotorStepMode).</summary>
	public enum MotorStepMode
	{
		/// <summary>Each player's motor inside its own tick, one player after another.</summary>
		Inline = 0,
		/// <summary>Every player's tick up to its motor, then every motor, then the rest of every tick; all on the main thread.</summary>
		Batched = 1,
		/// <summary>As <see cref="Batched"/>, with the motors stepped on the job worker threads.</summary>
		Parallel = 2,
	}

	/// <summary>A character whose motor step was held back from its tick to be stepped with the others.</summary>
	internal interface IDeferredMotorStep
	{
		/// <summary>True between the hold and the step.</summary>
		bool MotorPending { get; }

		/// <summary>Steps the held motor: plain data and collision queries only (it may run off the main thread).</summary>
		void StepDeferredMotor();

		/// <summary>The rest of the character's movement after the step (main thread); steps first if it has not been stepped.</summary>
		void FinishDeferredMotor();

		/// <summary>
		/// Brings what the step will read up to date (main thread); true when the step may then run on a worker thread.
		/// </summary>
		bool PrepareParallel();
	}

	/// <summary>
	/// A held step whose pose the batch can write to its transform together with every other's
	/// (<see cref="MotorStepBatch.BatchPoseWrites"/>, <see cref="MotorPoseWriter"/>).
	/// </summary>
	internal interface IMotorPoseSource
	{
		/// <summary>The character's slot in <see cref="MotorPoseWriter"/>, or -1; moved by the writer when another slot leaves.</summary>
		int PoseSlot { get; set; }

		/// <summary>
		/// Main thread, after the batch has stepped: the slot and the pose of a step the batch itself stepped, that has not
		/// finished and did not throw. False otherwise (the step was taken early, or threw, or the character has no slot).
		/// </summary>
		bool TryGetHeldPose(out int slot, out Vector3 position, out Quaternion rotation);

		/// <summary>The batch has written the held step's pose: the step's finish does not write it again.</summary>
		void NotePoseWritten();
	}

	/// <summary>
	/// The server's players' motor steps, gathered from one pass over the players' ticks and stepped together
	/// (<see cref="PlayerTickSchedule"/>): the shape that lets them run on several threads.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A player's tick is cut in three: everything up to its motor (input, the movement gates, the carry), the motor's
	/// step, and everything after (the transform, then the controllers after the movement controller, then the reconcile).
	/// Each player's own work keeps its order; what changes is the order across players: every motor steps before any
	/// player's ability step, where one player's ability used to run before the next player's motor.
	/// </para>
	/// <para>
	/// Only a live server tick is held back. A client's replay steps the motor where it is, every time, so prediction
	/// keeps the exact order it always had.
	/// </para>
	/// </remarks>
	public static class MotorStepBatch
	{
		/// <summary>How the players' motors step; <see cref="MotorStepMode.Inline"/> unless the server says otherwise.</summary>
		public static MotorStepMode Mode = MotorStepMode.Inline;

		/// <summary>True while the schedule's first pass runs: a player's motor may be held back.</summary>
		internal static bool Collecting;

		/// <summary>True while the character whose replicate is running may hold its motor back (its first input this tick).</summary>
		internal static bool DeferAllowed;

		/// <summary>Set by the controller that just held its motor back; read and cleared by the replicate loop.</summary>
		private static bool requested;

		private static IDeferredMotorStep[] steps = new IDeferredMotorStep[256];
		private static int count;

		/// <summary>Batches stepped and motors stepped in them since the process started, and the batches' total time, ms.</summary>
		public static long Batches, Steps;
		/// <summary>Steps that threw out of <see cref="StepAll"/> (a motor step catches its own; this is the backstop).</summary>
		public static long Faults;
		/// <summary>Parallel mode: motors stepped on the job workers, and motors kept on the main thread (their collision is not thread-safe).</summary>
		public static long ParallelSteps, MainSteps;
		/// <summary>Motors per job batch handed to a worker.</summary>
		public static int JobBatchSize = 4;

		/// <summary>
		/// Above 0, the workers are given the motors this many at a time as they are prepared, instead of all together once the
		/// last one is. Preparing the first motor of a scene copy brings that copy's collision world up to date, so with many
		/// copies the workers stood idle through every copy's turn while the first copy's motors were ready to step.
		/// </summary>
		/// <remarks>
		/// For a server only, where a copy's world is brought up to date once a tick, by its first motor, and belongs to that copy
		/// alone: preparing one copy's motors then changes nothing another copy's steps read. A client streams its world in as
		/// its motors are prepared, so there every motor is prepared before any steps (0).
		/// </remarks>
		public static int StartEvery;

		/// <summary>
		/// True to write the stepped players' poses to their transforms in one transform job right after the batch
		/// (<see cref="MotorPoseWriter"/>), instead of one engine call per player as each finishes. Off unless the server
		/// turns it on, before its players spawn (a player takes a writer slot when it starts on the server).
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>What it changes.</b> Each player's pose reaches its transform at the end of the batch rather than at its own
		/// finish. Its own finishing controllers (orders 80 to 94, the ones before the player-state stage) read its own new
		/// pose either way. What differs is what one player's finishing controllers see of ANOTHER held player whose finish
		/// comes later in the schedule: its new pose with this on, its pose before the step with it off (players earlier in
		/// the schedule show their new pose either way). The one such read today is the attack direction a buff tick's
		/// damage takes from its attacker's transform (BuffDamageMitigation, a guard's or deflect's cone). With this on that
		/// read no longer depends on the schedule's order, but it is not the off setting's answer, so it is opt-in.
		/// </para>
		/// <para>
		/// A direct write to a held player's transform between the batch and that player's finish (nothing does this today)
		/// would also be kept rather than overwritten by the finish, as it is with this off.
		/// </para>
		/// </remarks>
		public static bool BatchPoseWrites;

		/// <summary>
		/// Main-thread work run while the job workers step a parallel pass, instead of waiting on them (the server: FishNet's
		/// timed observer pass). It must not touch what a step reads or writes: the steps' characters' motor state, and the
		/// collision worlds. Transforms are safe: a step's pose reaches its transform only after the pass is over, on the
		/// main thread or in the pose job (<see cref="BatchPoseWrites"/>), which runs after this returns.
		/// </summary>
		public static Action WhileStepping;

		/// <summary><see cref="WhileStepping"/> calls that threw (the pass still completes).</summary>
		public static long WhileSteppingFaults;

		/// <summary>The motors of this tick's parallel pass, read by <see cref="StepJob"/> (a managed job: it holds no references itself).</summary>
		private static IDeferredMotorStep[] parallel = new IDeferredMotorStep[256];
		public static double Milliseconds;

		/// <summary>
		/// Where a parallel pass's time went on the main thread, in Stopwatch ticks: preparing the motors (and stepping those
		/// that cannot leave it before the workers start), <see cref="WhileStepping"/>, waiting for the workers, and stepping
		/// the motors kept on the main thread after them. Only the waiting is time the main thread could give other work.
		/// </summary>
		public static long PrepareTicks, WhileSteppingTicks, WaitTicks, AfterTicks;

		/// <summary>True on a worker thread while it steps a motor: shared lists are read, never trimmed.</summary>
		[ThreadStatic]
		public static bool OffMain;

		/// <summary>Motors held back this tick.</summary>
		public static int Count => count;

		/// <summary>Holds <paramref name="step"/>'s motor back for the batch.</summary>
		internal static void Defer(IDeferredMotorStep step)
		{
			if (count == steps.Length)
			{
				Array.Resize(ref steps, steps.Length * 2);
			}
			steps[count++] = step;
			requested = true;
		}

		/// <summary>Whether the controller that just ran held its motor back; clears the flag.</summary>
		internal static bool TakeRequest()
		{
			bool was = requested;
			requested = false;
			return was;
		}

		/// <summary>The held motor at <paramref name="index"/>.</summary>
		internal static IDeferredMotorStep At(int index) => steps[index];

		/// <summary>
		/// Steps every held motor that is still held (one finished early, a queue drained, is passed over): in order on the
		/// main thread, or in <see cref="MotorStepMode.Parallel"/> on the job workers.
		/// </summary>
		internal static void StepAll()
		{
			long start = System.Diagnostics.Stopwatch.GetTimestamp();
			if (Mode == MotorStepMode.Parallel && count > 1)
			{
				StepParallel();
			}
			else
			{
				for (int i = 0; i < count; ++i)
				{
					IDeferredMotorStep step = steps[i];
					if (step.MotorPending)
					{
						StepOne(step);
					}
				}
			}
			if (BatchPoseWrites && MotorPoseWriter.Count > 0)
			{
				MotorPoseWriter.WriteHeld(steps, count);
			}
			Steps += count;
			Batches++;
			Milliseconds += (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
		}

		private static void StepOne(IDeferredMotorStep step)
		{
			try
			{
				step.StepDeferredMotor();
			}
			catch (Exception)
			{
				// A step keeps its own fault to rethrow when it finishes; one that throws here costs the others nothing.
				Interlocked.Increment(ref Faults);
			}
		}

		/// <summary>
		/// Prepares every held motor on the main thread, steps those that cannot leave it, then the rest as one job over the
		/// workers (the main thread helps while it waits). Each step touches only its own character's data and reads worlds
		/// nothing writes until the pass is over.
		/// </summary>
		private static void StepParallel()
		{
			if (parallel.Length < count)
			{
				Array.Resize(ref parallel, steps.Length);
			}
			long passStart = System.Diagnostics.Stopwatch.GetTimestamp();
			if (MotorKernelBatch.Active)
			{
				MotorKernelBatch.Runner.EnsureCapacity(count);
				if (MotorKernelBatch.Pass.Length < count)
				{
					Array.Resize(ref MotorKernelBatch.Pass, Math.Max(count, MotorKernelBatch.Pass.Length * 2));
				}
			}
			int jobs = 0, started = 0, main = 0;
			int every = StartEvery;
			for (int i = 0; i < count; ++i)
			{
				IDeferredMotorStep step = steps[i];
				if (!step.MotorPending)
				{
					continue;
				}
				bool threadSafe;
				try
				{
					threadSafe = step.PrepareParallel();
				}
				catch (Exception)
				{
					threadSafe = false;
				}
				if (threadSafe)
				{
					parallel[jobs++] = step;
					if (every > 0 && jobs - started >= every)
					{
						Start(ref started, jobs);
						JobHandle.ScheduleBatchedJobs();
					}
				}
				else if (started > 0)
				{
					// Workers are stepping: it waits its turn on the main thread until they are done.
					if (mainThread.Length <= main)
					{
						Array.Resize(ref mainThread, Math.Max(16, mainThread.Length * 2));
					}
					mainThread[main++] = step;
				}
				else
				{
					StepOne(step);
					MainSteps++;
				}
			}
			long mark = System.Diagnostics.Stopwatch.GetTimestamp();
			PrepareTicks += mark - passStart;
			if (jobs > 0)
			{
				if (jobs > started)
				{
					Start(ref started, jobs);
				}
				Action whileStepping = WhileStepping;
				if (whileStepping != null)
				{
					JobHandle.ScheduleBatchedJobs();
					try
					{
						whileStepping();
					}
					catch (Exception ex)
					{
						Interlocked.Increment(ref WhileSteppingFaults);
						UnityEngine.Debug.LogException(ex);
					}
					long ran = System.Diagnostics.Stopwatch.GetTimestamp();
					WhileSteppingTicks += ran - mark;
					mark = ran;
				}
				for (int i = 0; i < handleCount; ++i)
				{
					handles[i].Complete();
					handles[i] = default;
				}
				handleCount = 0;
				ParallelSteps += jobs;
				long waited = System.Diagnostics.Stopwatch.GetTimestamp();
				WaitTicks += waited - mark;
				mark = waited;
			}
			for (int i = 0; i < main; ++i)
			{
				StepOne(mainThread[i]);
				MainSteps++;
			}
			AfterTicks += System.Diagnostics.Stopwatch.GetTimestamp() - mark;
			Array.Clear(mainThread, 0, main);
			Array.Clear(parallel, 0, jobs);
			Array.Clear(MotorKernelBatch.Pass, 0, Math.Min(jobs, MotorKernelBatch.Pass.Length));
		}

		/// <summary>The jobs of the pass under way, and the steps that wait for the main thread while they run.</summary>
		private static JobHandle[] handles = new JobHandle[16];
		private static int handleCount;
		private static IDeferredMotorStep[] mainThread = Array.Empty<IDeferredMotorStep>();

		/// <summary>Gives the prepared motors from <paramref name="started"/> up to <paramref name="end"/> to the workers.</summary>
		private static void Start(ref int started, int end)
		{
			if (handleCount == handles.Length)
			{
				Array.Resize(ref handles, handles.Length * 2);
			}
			handles[handleCount++] = TryScheduleKernel(started, end, out JobHandle kernel)
				? kernel
				: new StepJob { First = started }.Schedule(end - started, Math.Max(1, JobBatchSize));
			started = end;
		}

		/// <summary>
		/// With the compiled motor step on (<see cref="MotorKernelBatch"/>), hands the motors from <paramref name="started"/> up to
		/// <paramref name="end"/> to it; false (nothing scheduled) when it is off or any of them cannot be taken apart.
		/// </summary>
		private static bool TryScheduleKernel(int started, int end, out JobHandle handle)
		{
			handle = default;
			if (!MotorKernelBatch.Active || MotorKernelBatch.Pass.Length < end)
			{
				return false;
			}
			for (int i = started; i < end; ++i)
			{
				if (!(parallel[i] is IKernelMotorStep kernelStep))
				{
					return false;
				}
				MotorKernelBatch.Pass[i] = kernelStep;
			}
			handle = MotorKernelBatch.Runner.Schedule(started, end - started, Math.Max(1, JobBatchSize));
			return true;
		}

		/// <summary>Steps one motor of the parallel pass, marked as off the main thread (even when the main thread runs it while it waits).</summary>
		private struct StepJob : IJobParallelFor
		{
			/// <summary>Where this job's motors begin among the pass's.</summary>
			public int First;

			public void Execute(int index)
			{
				OffMain = true;
				try
				{
					StepOne(parallel[First + index]);
				}
				finally
				{
					OffMain = false;
				}
			}
		}

		/// <summary>Forgets this tick's held motors.</summary>
		internal static void Clear()
		{
			Array.Clear(steps, 0, count);
			count = 0;
			requested = false;
			Collecting = false;
			DeferAllowed = false;
		}

		/// <summary>The mode named in a server setting (case ignored); <see cref="MotorStepMode.Inline"/> for anything else.</summary>
		public static MotorStepMode Parse(string value)
		{
			return Enum.TryParse(value, true, out MotorStepMode mode) && Enum.IsDefined(typeof(MotorStepMode), mode) ? mode : MotorStepMode.Inline;
		}
	}

	/// <summary>
	/// Writes the batch's stepped poses to the players' transforms in one transform job (<see cref="MotorStepBatch.BatchPoseWrites"/>):
	/// one schedule and one wait on the main thread for every player, instead of an engine call per player.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each player takes a slot when it starts on the server and gives it back when it stops. The slots are dense, in the
	/// same order as a <see cref="TransformAccessArray"/> of the players' transforms; a slot that leaves takes the last one's
	/// place, and its owner is told (<see cref="IMotorPoseSource.PoseSlot"/>). The poses are staged on the main thread from
	/// the motors' plain state once every step is done (a copy of two values per player), then the job writes the staged
	/// ones and skips the rest. Nothing is resized while the job runs: it is scheduled and completed inside
	/// <see cref="WriteHeld"/>, and slots are taken and given back only on the main thread.
	/// </para>
	/// <para>
	/// The job writes with <c>TransformAccess.SetPositionAndRotation</c>, the transform's own world-pose write, with the
	/// motor's floats: the same values the per-player <c>Transform.SetPositionAndRotation</c> writes.
	/// </para>
	/// </remarks>
	internal static class MotorPoseWriter
	{
		private static TransformAccessArray access;
		private static IMotorPoseSource[] owners = new IMotorPoseSource[0];
		private static Vector3[] positions = new Vector3[0];
		private static Quaternion[] rotations = new Quaternion[0];
		private static bool[] staged = new bool[0];
		private static int count;

		/// <summary>Pose jobs run, and poses they wrote, since the process started.</summary>
		public static long Jobs, Written;

		/// <summary>Players holding a slot.</summary>
		internal static int Count => count;

		/// <summary>Gives <paramref name="owner"/> a slot for <paramref name="transform"/> (main thread); returns the slot.</summary>
		internal static int Register(IMotorPoseSource owner, Transform transform)
		{
			if (owner == null || transform == null)
			{
				return -1;
			}
			if (count == owners.Length)
			{
				int grown = Math.Max(64, owners.Length * 2);
				Array.Resize(ref owners, grown);
				Array.Resize(ref positions, grown);
				Array.Resize(ref rotations, grown);
				Array.Resize(ref staged, grown);
			}
			if (!access.isCreated)
			{
				access = new TransformAccessArray(owners.Length);
			}
			access.Add(transform);
			owners[count] = owner;
			staged[count] = false;
			owner.PoseSlot = count;
			return count++;
		}

		/// <summary>Gives <paramref name="slot"/> back (main thread); the last slot takes its place.</summary>
		internal static void Unregister(int slot)
		{
			if (slot < 0 || slot >= count)
			{
				return;
			}
			int last = count - 1;
			access.RemoveAtSwapBack(slot);
			if (slot != last)
			{
				owners[slot] = owners[last];
				positions[slot] = positions[last];
				rotations[slot] = rotations[last];
				staged[slot] = staged[last];
				owners[slot].PoseSlot = slot;
			}
			owners[last] = null;
			staged[last] = false;
			count = last;
			if (count == 0 && access.isCreated)
			{
				access.Dispose();
			}
		}

		/// <summary>
		/// Stages the pose of every step in <paramref name="steps"/> the batch stepped, writes them all in one transform job
		/// and marks each written (main thread, after the steps).
		/// </summary>
		internal static void WriteHeld(IDeferredMotorStep[] steps, int stepCount)
		{
			int written = 0;
			for (int i = 0; i < stepCount; ++i)
			{
				if (steps[i] is IMotorPoseSource source &&
					source.TryGetHeldPose(out int slot, out Vector3 position, out Quaternion rotation) &&
					(uint)slot < (uint)count && ReferenceEquals(owners[slot], source))
				{
					positions[slot] = position;
					rotations[slot] = rotation;
					staged[slot] = true;
					source.NotePoseWritten();
					written++;
				}
			}
			if (written == 0)
			{
				return;
			}
			new PoseJob().Schedule(access).Complete();
			Jobs++;
			Written += written;
		}

		/// <summary>Writes each staged pose and clears its mark (a managed job: it reads the writer's arrays, which hold still while it runs).</summary>
		private struct PoseJob : IJobParallelForTransform
		{
			public void Execute(int index, TransformAccess transform)
			{
				if (!staged[index])
				{
					return;
				}
				staged[index] = false;
				if (transform.isValid)
				{
					transform.SetPositionAndRotation(positions[index], rotations[index]);
				}
			}
		}

		/// <summary>Gives every slot back and frees the transform array (tests; a server that stops).</summary>
		internal static void Clear()
		{
			for (int i = 0; i < count; ++i)
			{
				if (owners[i] != null)
				{
					owners[i].PoseSlot = -1;
				}
				owners[i] = null;
				staged[i] = false;
			}
			count = 0;
			if (access.isCreated)
			{
				access.Dispose();
			}
		}
	}
}
