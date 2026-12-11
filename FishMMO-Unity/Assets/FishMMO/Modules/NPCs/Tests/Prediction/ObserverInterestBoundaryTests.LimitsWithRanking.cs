using System.Collections.Generic;
using FishMMO.Shared;
using FishNet.Connection;
using FishNet.Object;
using NUnit.Framework;
using UnityEngine;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Send intervals set by the thread that ranked each viewer (ObserverStreamingRegistry.ApplyLimitsOnWorkers) must be the
	/// intervals the main thread sets when it applies the batch: the same interval and origin for every pair, the same counts
	/// of limited observers on every entry, pass after pass while the crowd moves.
	/// </summary>
	public partial class ObserverInterestBoundaryTests
	{
		[TestCase(true)]
		[TestCase(false)]
		public void LimitsSetWithTheRanking_AreTheLimitsTheMainThreadSets(bool parallel)
		{
			bool applyWas = ObserverStreamingRegistry.ApplyLimitsOnWorkers;
			bool parallelWas = ObserverStreamingPolicy.ParallelRanking;
			int minimumWas = ObserverStreamingPolicy.ParallelRankingMinimumViewers;
			try
			{
				ObserverStreamingPolicy.ParallelRanking = parallel;
				ObserverStreamingPolicy.ParallelRankingMinimumViewers = 1;

				ObserverStreamingRegistry.ApplyLimitsOnWorkers = false;
				string onMain = LimitWorld(out _);
				TearDown();
				ObserverSlots.ResetAll();

				ObserverStreamingRegistry.ApplyLimitsOnWorkers = true;
				long before = ObserverStreamingRegistry.LimitsAppliedWithRanking;
				long faultsBefore = ObserverStreamingRegistry.RankFaults;
				string withRanking = LimitWorld(out int limitedPairs);
				LogAssert.IsTrue(limitedPairs > 0, "The crowd is big enough that ranking limits something.");
				LogAssert.IsTrue(ObserverStreamingRegistry.LimitsAppliedWithRanking > before, "Viewers had their intervals set with their ranking.");
				LogAssert.AreEqual(faultsBefore, ObserverStreamingRegistry.RankFaults, "No ranking threw.");
				LogAssert.AreEqual(onMain, withRanking, "...and they are the intervals the main thread sets, pass after pass.");
			}
			finally
			{
				ObserverStreamingRegistry.ApplyLimitsOnWorkers = applyWas;
				ObserverStreamingPolicy.ParallelRanking = parallelWas;
				ObserverStreamingPolicy.ParallelRankingMinimumViewers = minimumWas;
				ObserverSlots.ResetAll();
			}
		}

		/// <summary>
		/// Sixteen viewers in a crowd of ninety, ranked over several passes while the crowd and two viewers move (one walks off
		/// and back, so its limits are dropped and set again); the decisions and every entry's count of limited observers after
		/// each pass.
		/// </summary>
		private string LimitWorld(out int limitedPairs)
		{
			const int viewerCount = 16;
			List<NetworkConnection> viewers = new List<NetworkConnection>();
			List<ObserverStreamingEntry> entries = new List<ObserverStreamingEntry>();
			List<NetworkObject> objects = new List<NetworkObject>();
			for (int v = 0; v < viewerCount; ++v)
			{
				NetworkConnection connection = new NetworkConnection { ClientId = 700 + v };
				NetworkObject nob = MakeObject($"LimitViewer{v}", new Vector3((v % 4) * 6f, 0f, (v / 4) * 6f), 8500 + v);
				SetField(nob, "_owner", connection);
				ObserverStreamingEntry entry = ObserverStreamingRegistry.Register(nob, new MockCharacter(100 + v));
				MakeViewer(entry);
				viewers.Add(connection);
				entries.Add(entry);
				objects.Add(nob);
			}
			for (int i = 0; i < 90; ++i)
			{
				float angle = i * 0.7f;
				float radius = 3f + (i % 30) * 1.5f;
				NetworkObject nob = MakeObject($"LimitCrowd{i}", new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius), 8600 + i);
				entries.Add(ObserverStreamingRegistry.Register(nob, new MockCharacter(1000 + i)));
				objects.Add(nob);
			}

			System.Text.StringBuilder text = new System.Text.StringBuilder();
			limitedPairs = 0;
			for (int pass = 0; pass < 6; ++pass)
			{
				// The crowd turns about the middle; one viewer walks off on the third pass and back on the fifth.
				for (int i = viewerCount; i < objects.Count; ++i)
				{
					Transform t = objects[i].transform;
					t.position = Quaternion.Euler(0f, 9f * pass, 0f) * t.position;
				}
				if (pass == 2)
				{
					objects[3].transform.position = new Vector3(400f, 0f, 400f);
				}
				if (pass == 4)
				{
					objects[3].transform.position = new Vector3(6f, 0f, 0f);
				}
				objects[viewerCount - 1].transform.position += new Vector3(1.5f, 0f, -1f);

				ObserverStreamingRegistry.RunPass();
				limitedPairs += ObserverStreamingRegistry.LastPassLimitedPairs;
				text.Append($"pass {pass}\n").Append(Decisions(entries, viewers, objects)).Append('\n');
				for (int e = 0; e < entries.Count; ++e)
				{
					text.Append(entries[e].LimitedObserverCount).Append(' ');
				}
				text.Append('\n');
			}
			return text.ToString();
		}
	}
}
