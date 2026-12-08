using System;
using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>How a <see cref="CopyPass"/> runs the copies' work.</summary>
	public enum CopyPassMode
	{
		/// <summary>One copy after another on the main thread, its posts run at the end as in <see cref="Parallel"/>.</summary>
		Main = 0,
		/// <summary>The copies side by side on the job workers, the main thread helping.</summary>
		Parallel = 1,
	}

	/// <summary>
	/// Runs one piece of tick work for every scene copy, each copy on one thread, then empties the copies' outboxes on the
	/// main thread in copy order.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The work may read and write its own copy's state and read what nothing writes during the pass. It may not call the
	/// engine (transforms, components, physics, object comparison with null through <c>UnityEngine.Object</c>'s operators),
	/// touch FishNet, or write a static. What needs those is posted to the outbox.
	/// </para>
	/// <para>A copy whose work throws is logged; the other copies and what it had already posted still run.</para>
	/// </remarks>
	public static class CopyPass
	{
		private static SceneCopy[] copies = new SceneCopy[16];
		private static Exception[] faults = new Exception[16];
		private static int count;
		private static Action<SceneCopy> work;
		private static bool running;

		/// <summary>Passes run, and copies' work that threw.</summary>
		public static long Passes { get; private set; }
		/// <inheritdoc cref="Passes"/>
		public static long Faults { get; private set; }

		/// <summary>
		/// Runs <paramref name="action"/> once for each copy in <paramref name="over"/> (no copy twice; put the one with the most
		/// work first). Returns when every copy is done and every outbox is empty. Main thread only, and never inside a pass.
		/// </summary>
		public static void Run(List<SceneCopy> over, Action<SceneCopy> action, CopyPassMode mode)
		{
			if (running)
			{
				throw new InvalidOperationException("A copy pass is already running.");
			}
			count = over.Count;
			if (count == 0)
			{
				return;
			}
			if (copies.Length < count)
			{
				Array.Resize(ref copies, Math.Max(count, copies.Length * 2));
				Array.Resize(ref faults, copies.Length);
			}
			over.CopyTo(copies);
			work = action;
			running = true;
			try
			{
				if (mode == CopyPassMode.Parallel && count > 1)
				{
					new Job().Schedule(count, 1).Complete();
				}
				else
				{
					for (int i = 0; i < count; i++)
					{
						WorkOne(i);
					}
				}
			}
			finally
			{
				running = false;
				work = null;
			}
			Passes++;
			// In copy order, whatever order the work ran in.
			Array.Sort(copies, faults, 0, count, ByNumber.Instance);
			for (int i = 0; i < count; i++)
			{
				if (faults[i] != null)
				{
					Faults++;
					Debug.LogException(faults[i]);
					faults[i] = null;
				}
				copies[i].Outbox.Drain();
				copies[i] = null;
			}
			count = 0;
		}

		private static void WorkOne(int index)
		{
			SceneCopy copy = copies[index];
			using (copy.Enter())
			{
				try
				{
					work(copy);
				}
				catch (Exception ex)
				{
					faults[index] = ex;
				}
			}
		}

		private struct Job : IJobParallelFor
		{
			public void Execute(int index) => WorkOne(index);
		}

		private sealed class ByNumber : IComparer<SceneCopy>
		{
			public static readonly ByNumber Instance = new ByNumber();

			public int Compare(SceneCopy a, SceneCopy b) => a.Number.CompareTo(b.Number);
		}
	}
}
