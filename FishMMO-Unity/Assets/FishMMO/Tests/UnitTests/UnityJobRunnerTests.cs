using System;
using System.Threading;
using FishMMO.Core;
using FishMMO.Shared;
using NUnit.Framework;
using Unity.Jobs.LowLevel.Unsafe;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="UnityJobRunner"/>: a Core system's ranges run on the job workers, cover every row exactly once, and a
	/// range's exception comes back on the calling thread.
	/// </summary>
	public class UnityJobRunnerTests
	{
		[Test]
		public void EveryRow_RunsExactlyOnce_AcrossTheWorkers()
		{
			const int rows = 10000;
			int[] hits = new int[rows];
			int mainThread = Thread.CurrentThread.ManagedThreadId;
			int offMain = 0;
			RangeJob job = (start, end) =>
			{
				if (Thread.CurrentThread.ManagedThreadId != mainThread)
				{
					Interlocked.Increment(ref offMain);
				}
				for (int i = start; i < end; i++)
				{
					Interlocked.Increment(ref hits[i]);
				}
			};

			UnityJobRunner.Instance.For(rows, 64, job);

			for (int i = 0; i < rows; i++)
			{
				Assert.AreEqual(1, hits[i], $"row {i}");
			}
			if (JobsUtility.JobWorkerCount > 0)
			{
				Assert.Greater(offMain, 0, "with job workers, some ranges run off the main thread");
			}
		}

		[Test]
		public void ARangesException_IsThrownOnTheCallingThread_AfterTheOthersRan()
		{
			int ran = 0;
			RangeJob job = (start, end) =>
			{
				Interlocked.Add(ref ran, end - start);
				if (start == 0)
				{
					throw new InvalidOperationException("range fault");
				}
			};
			var thrown = Assert.Throws<InvalidOperationException>(() => UnityJobRunner.Instance.For(1000, 10, job));
			Assert.AreEqual("range fault", thrown.Message);
			Assert.AreEqual(1000, ran, "the other ranges still ran");

			// The runner is usable again after a fault.
			int after = 0;
			UnityJobRunner.Instance.For(100, 10, (s, e) => Interlocked.Add(ref after, e - s));
			Assert.AreEqual(100, after);
		}

		[Test]
		public void ANestedCall_RunsInline()
		{
			int inner = 0;
			UnityJobRunner.Instance.For(8, 1, (s, e) =>
			{
				UnityJobRunner.Instance.For(10, 2, (a, b) => Interlocked.Add(ref inner, b - a));
			});
			Assert.AreEqual(80, inner);
		}

		[Test]
		public void NoRows_RunsNothing()
		{
			bool called = false;
			UnityJobRunner.Instance.For(0, 8, (s, e) => called = true);
			Assert.IsFalse(called);
		}
	}
}
