using System;
using System.Threading;
using Unity.Jobs;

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
		/// Main-thread work run while the job workers step a parallel pass, instead of waiting on them (the server: FishNet's
		/// timed observer pass). It must not touch what a step reads or writes: the steps' characters' motor state, and the
		/// collision worlds. Transforms are safe: a step writes its pose back only when it finishes, on the main thread.
		/// </summary>
		public static Action WhileStepping;

		/// <summary><see cref="WhileStepping"/> calls that threw (the pass still completes).</summary>
		public static long WhileSteppingFaults;

		/// <summary>The motors of this tick's parallel pass, read by <see cref="StepJob"/> (a managed job: it holds no references itself).</summary>
		private static IDeferredMotorStep[] parallel = new IDeferredMotorStep[256];
		public static double Milliseconds;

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
			int jobs = 0;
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
				}
				else
				{
					StepOne(step);
					MainSteps++;
				}
			}
			if (jobs > 0)
			{
				JobHandle handle = new StepJob().Schedule(jobs, Math.Max(1, JobBatchSize));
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
				}
				handle.Complete();
				ParallelSteps += jobs;
			}
			Array.Clear(parallel, 0, jobs);
		}

		/// <summary>Steps one motor of the parallel pass, marked as off the main thread (even when the main thread runs it while it waits).</summary>
		private struct StepJob : IJobParallelFor
		{
			public void Execute(int index)
			{
				OffMain = true;
				try
				{
					StepOne(parallel[index]);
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
}
