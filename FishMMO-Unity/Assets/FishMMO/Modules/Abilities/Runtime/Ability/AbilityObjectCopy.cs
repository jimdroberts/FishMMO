using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// What the ability objects of one scene copy share: the buffers objects that ended leave for the next, and the copy's
	/// part of the counts the load report reads.
	/// </summary>
	/// <remarks>
	/// Per copy and not per thread: a buffer is taken in an object's step and handed back from its OnDestroy, which the engine
	/// runs on the main thread whatever thread stepped it.
	/// </remarks>
	internal sealed class AbilityObjectCopy : IDisposable
	{
		private static readonly List<AbilityObjectCopy> all = new List<AbilityObjectCopy>();
		private static long goneSteps, goneSpawned, goneTimestamps;
		private static long gonePassedOver, goneSwept, goneDisagreed;
		private static AbilityObjectCopy nowhere;

		private readonly Stack<AbilityObject.RecordedSweep[]> spareSweeps = new Stack<AbilityObject.RecordedSweep[]>();
		private readonly Stack<List<AbilitySweepHit>> spareHits = new Stack<List<AbilitySweepHit>>();

		/// <summary>Server ticks of this copy's objects.</summary>
		public long Steps;

		/// <summary>Server objects made in this copy.</summary>
		public long Spawned;

		/// <summary>The time <see cref="Steps"/> took, in <see cref="System.Diagnostics.Stopwatch"/> ticks.</summary>
		public long Timestamps;

		/// <summary>Steps <see cref="AbilityObjectSweep.Pretest"/> said touch nothing, and steps it left to the sweep.</summary>
		public long PassedOver, Swept;

		/// <summary>Steps it said touch nothing whose sweep hit something that counts: never, or the test is wrong.</summary>
		public long Disagreed;

		public AbilityObjectCopy()
		{
			lock (all)
			{
				all.Add(this);
			}
		}

		/// <summary>The share of the copy an object is in. Main thread only: it reads the object's scene.</summary>
		public static AbilityObjectCopy Of(GameObject abilityObject)
		{
			UnityEngine.SceneManagement.Scene scene = abilityObject.scene;
			return scene.IsValid() ? SceneCopy.For(scene).Part<AbilityObjectCopy>() : nowhere ??= new AbilityObjectCopy();
		}

		public AbilityObject.RecordedSweep[] RentSweeps(int length)
		{
			if (spareSweeps.Count == 0)
			{
				return new AbilityObject.RecordedSweep[length];
			}
			AbilityObject.RecordedSweep[] sweeps = spareSweeps.Pop();
			Array.Clear(sweeps, 0, sweeps.Length);
			return sweeps;
		}

		public void Return(AbilityObject.RecordedSweep[] sweeps) => spareSweeps.Push(sweeps);

		public List<AbilitySweepHit> RentHits() => spareHits.Count > 0 ? spareHits.Pop() : new List<AbilitySweepHit>(16);

		public void Return(List<AbilitySweepHit> hits)
		{
			hits.Clear();
			spareHits.Push(hits);
		}

		/// <summary>Every copy's counts together, those that unloaded included.</summary>
		public static void Total(out long steps, out long spawned, out long timestamps)
		{
			lock (all)
			{
				steps = goneSteps;
				spawned = goneSpawned;
				timestamps = goneTimestamps;
				for (int i = 0; i < all.Count; i++)
				{
					steps += all[i].Steps;
					spawned += all[i].Spawned;
					timestamps += all[i].Timestamps;
				}
			}
		}

		/// <summary>What <see cref="AbilityObjectSweep.Pretest"/> did in every copy together, those that unloaded included.</summary>
		public static void TotalPretest(out long passedOver, out long swept, out long disagreed)
		{
			lock (all)
			{
				passedOver = gonePassedOver;
				swept = goneSwept;
				disagreed = goneDisagreed;
				for (int i = 0; i < all.Count; i++)
				{
					passedOver += all[i].PassedOver;
					swept += all[i].Swept;
					disagreed += all[i].Disagreed;
				}
			}
		}

		public void Dispose()
		{
			lock (all)
			{
				if (!all.Remove(this))
				{
					return;
				}
				goneSteps += Steps;
				goneSpawned += Spawned;
				goneTimestamps += Timestamps;
				gonePassedOver += PassedOver;
				goneSwept += Swept;
				goneDisagreed += Disagreed;
			}
		}
	}
}
