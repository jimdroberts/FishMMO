using System.Collections.Generic;
using FishMMO.Server.Implementation;
using FishMMO.Shared;
using FishMMO.UnitTests.Harness;
using FishNet.Connection;
using FishNet.Serializing;
using FishNet.Utility.Performance;
using NUnit.Framework;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Pins the scene server's per-tick allocation pass: calls the server makes every tick, for every observer or every
	/// message, allocate nothing once warm, so allocation does not grow with players and NPCs. Also pins the arithmetic of
	/// the once-a-minute allocation meter that watches for it live.
	/// </summary>
	[TestFixture]
	public class ServerTickGarbageTests
	{
		// ── The allocation meter ──────────────────────────────────────

		private const long MB = 1024L * 1024L;

		[Test]
		public void Estimator_MeasuresTheRateOverSecondsWithoutACollection()
		{
			var estimator = new AllocationRateEstimator();
			estimator.Sample(0.0, 100 * MB, 10);
			estimator.Sample(1.0, 100 * MB + 200 * 1024, 10);
			estimator.Sample(2.0, 100 * MB + 400 * 1024, 10);
			// A collection completed: this second says nothing about the rate.
			estimator.Sample(3.0, 60 * MB, 11);
			estimator.Sample(4.0, 60 * MB + 200 * 1024, 11);

			AllocationWindow window = estimator.EndWindow();

			LogAssert.AreEqual(4.0, window.Seconds, "the window covers every sampled second");
			LogAssert.AreEqual(1, window.Collections);
			LogAssert.AreEqual(3.0, window.CleanSeconds, "the second with the collection is left out");
			LogAssert.IsTrue(window.HasRate);
			LogAssert.AreEqual(200.0 * 1024.0, window.BytesPerSecond, "three clean seconds of 200 KB each");
			LogAssert.AreEqual(60 * MB + 200 * 1024, window.UsedBytes, "the heap at the last sample");
			LogAssert.AreEqual(100 * MB + 400 * 1024, window.PeakUsedBytes, "the largest heap seen");
		}

		[Test]
		public void Estimator_LeavesOutAShrinkingHeap_AndStartsTheNextWindowFromTheLastSample()
		{
			var estimator = new AllocationRateEstimator();
			estimator.Sample(0.0, 50 * MB, 3);
			// The incremental collector sweeping as it goes: the heap shrank with no completed collection.
			estimator.Sample(1.0, 49 * MB, 3);
			AllocationWindow first = estimator.EndWindow();
			LogAssert.IsFalse(first.HasRate, "a shrinking second is not a rate");
			LogAssert.IsTrue(AllocationRateEstimator.Describe(first).Contains("unknown"), "and the line says so rather than guessing");

			estimator.Sample(2.0, 49 * MB + 1024, 3);
			AllocationWindow second = estimator.EndWindow();
			LogAssert.AreEqual(1.0, second.Seconds, "the next window starts where the last ended");
			LogAssert.AreEqual(1024.0, second.BytesPerSecond);
			LogAssert.AreEqual(0, second.Collections);
		}

		[Test]
		public void Estimator_DescribesTheWindowOnOneLine()
		{
			var estimator = new AllocationRateEstimator();
			estimator.Sample(0.0, 10 * MB, 0);
			estimator.Sample(60.0, 10 * MB + 60 * 1024, 2);
			estimator.Sample(61.0, 10 * MB + 61 * 1024, 2);
			string line = AllocationRateEstimator.Describe(estimator.EndWindow());

			LogAssert.IsTrue(line.StartsWith("GC: 2 collections in 61 s, heap 10.1 MB"), line);
			LogAssert.IsTrue(line.Contains("~1.0 KB/s allocated"), line);
		}

		[Test]
		public void Estimator_Sample_AllocatesNothing()
		{
			var estimator = new AllocationRateEstimator();
			double now = 0.0;
			long used = 10 * MB;
			AllocationAssert.Nothing(() =>
			{
				now += 1.0;
				used += 1024;
				estimator.Sample(now, used, 0);
			}, "AllocationRateEstimator.Sample (once a second on the scene server)");
		}

		// ── Per-tick paths ────────────────────────────────────────────

		[Test]
		public void CollectRecipients_FromAnObserverSet_AllocatesNothing()
		{
			var observers = new HashSet<NetworkConnection>();
			for (int i = 0; i < 16; i++)
			{
				observers.Add(new NetworkConnection() { ClientId = i });
			}
			NetworkConnection owner = new NetworkConnection() { ClientId = 99 };
			observers.Add(owner);
			var into = new HashSet<NetworkConnection>();

			LogAssert.AreEqual(16, ObserverBroadcastScope.CollectRecipients(observers, owner, into), "the owner is still left out");
			AllocationAssert.Nothing(() => ObserverBroadcastScope.CollectRecipients(observers, owner, into),
				"ObserverBroadcastScope.CollectRecipients over NetworkObject.Observers (every observer broadcast)");
		}

		[Test]
		public void ConnectionSceneLookup_AllocatesNothing()
		{
			var connection = new NetworkConnection() { ClientId = 1 };
			Scene scene = default;
			connection.Scenes.Add(scene);

			LogAssert.IsTrue(connection.Scenes.Contains(scene), "a scene is still found by its handle");
			AllocationAssert.Nothing(() => connection.Scenes.Contains(scene),
				"NetworkConnection.Scenes.Contains (SceneCondition, for every observer check)");
		}

		[Test]
		public void LengthWriter_RetrievedAndStoredByLength_AllocatesNothing()
		{
			AllocationAssert.Nothing(() =>
			{
				PooledWriter writer = WriterPool.Retrieve(1500);
				writer.StoreLength();
			}, "WriterPool.Retrieve(length) and StoreLength (an RPC's writer)");
		}

		[Test]
		public void ByteArrayPool_MixedPacketSizes_AllocateNothing()
		{
			AllocationAssert.Nothing(() =>
			{
				byte[] small = ByteArrayPool.Retrieve(64);
				byte[] large = ByteArrayPool.Retrieve(900);
				ByteArrayPool.Store(small);
				ByteArrayPool.Store(large);
			}, "ByteArrayPool with small and MTU-sized packets drawn in turn (every queued transport packet)");
		}
	}
}
