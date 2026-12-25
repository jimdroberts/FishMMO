using System;
using System.Threading;
using FishMMO.Core;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;

namespace FishMMO.Shared
{
	/// <summary>
	/// Runs a Core system's ranges (<see cref="IJobRunner"/>) on Unity's job worker threads, the main thread joining in, and
	/// returns once every range has run.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Installed on every Core world by <see cref="CoreWorldHost"/>. With no job workers (the browser client, or
	/// SceneServer.cfg JobWorkerCount 0), one range, or a call from inside a job, the ranges run inline on the calling
	/// thread, exactly as <see cref="InlineJobRunner"/> runs them.
	/// </para>
	/// <para>
	/// The ranges are managed code (the system's cached <see cref="RangeJob"/>), so this is not Burst: it is the worker
	/// threads for systems whose loops are plain C# over table columns. A system that wants Burst schedules its own job over
	/// the pinned columns instead.
	/// </para>
	/// <para>
	/// A range that throws does not stop the others; the first exception is thrown again on the calling thread once all
	/// have finished, so a faulty system fails where the scheduler can report it rather than in a worker's log.
	/// </para>
	/// </remarks>
	public sealed class UnityJobRunner : IJobRunner
	{
		/// <summary>The shared instance.</summary>
		public static readonly UnityJobRunner Instance = new UnityJobRunner();

		/// <summary>The loop body of the call in progress, read by the workers. One call runs at a time.</summary>
		private static RangeJob current;
		private static Exception firstFault;
		private static int running;

		/// <summary>True to run every call on the calling thread: a server with little to do, where waking workers costs more than the work.</summary>
		public static bool AlwaysInline;

		/// <summary>Calls that ran their ranges on workers, and calls that ran inline.</summary>
		public static long ParallelCalls, InlineCalls;

		/// <inheritdoc />
		public void For(int count, int batchSize, RangeJob job)
		{
			if (count <= 0 || job == null)
			{
				return;
			}
			int batch = Math.Max(1, batchSize);
			int ranges = (count + batch - 1) / batch;
			// Inside a job (a nested call) is tested before the worker count, which Unity answers on the main thread only.
			if (ranges == 1 || AlwaysInline || Volatile.Read(ref running) != 0 || JobsUtility.IsExecutingJob ||
				JobsUtility.JobWorkerCount == 0 || Interlocked.CompareExchange(ref running, 1, 0) != 0)
			{
				InlineCalls++;
				job(0, count);
				return;
			}
			current = job;
			firstFault = null;
			try
			{
				new RangesJob { Count = count, Batch = batch }.Schedule(ranges, 1).Complete();
			}
			finally
			{
				current = null;
				Volatile.Write(ref running, 0);
			}
			ParallelCalls++;
			Exception fault = firstFault;
			firstFault = null;
			if (fault != null)
			{
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fault).Throw();
			}
		}

		/// <summary>One range per index.</summary>
		private struct RangesJob : IJobParallelFor
		{
			public int Count;
			public int Batch;

			public void Execute(int index)
			{
				int start = index * Batch;
				int end = Math.Min(Count, start + Batch);
				try
				{
					current(start, end);
				}
				catch (Exception ex)
				{
					Interlocked.CompareExchange(ref firstFault, ex, null);
				}
			}
		}
	}
}
