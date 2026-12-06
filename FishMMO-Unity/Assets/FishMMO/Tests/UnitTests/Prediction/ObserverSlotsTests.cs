using System.Collections.Generic;
using FishMMO.Shared;
using FishNet.Connection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Dense observer slots (<see cref="ObserverSlots"/>): per-pair state indexed by a connection's slot in its scene
	/// instance's table. A slot freed and taken again, or a connection gone to another scene instance, must never hand the
	/// new holder what was recorded for the old one.
	/// </summary>
	public class ObserverSlotsTests
	{
		private readonly List<GameObject> created = new List<GameObject>();
		private readonly List<NetworkConnection> connections = new List<NetworkConnection>();

		[TearDown]
		public void TearDown()
		{
			foreach (NetworkConnection connection in connections)
			{
				ObserverSlots.Release(connection);
			}
			connections.Clear();
			foreach (GameObject go in created)
			{
				Object.DestroyImmediate(go);
			}
			created.Clear();
		}

		private NetworkConnection Connection(int clientId)
		{
			var connection = new NetworkConnection { ClientId = clientId };
			connections.Add(connection);
			return connection;
		}

		private NetworkTransformDistanceLod Lod(string name)
		{
			var go = new GameObject(name);
			created.Add(go);
			go.AddComponent<FishNet.Object.NetworkObject>();
			return go.AddComponent<NetworkTransformDistanceLod>();
		}

		private static SceneHandle Here => SceneManager.GetActiveScene().handle;

		[Test]
		public void AFreedSlot_IsTakenAgain_AndItsNewHolderStartsFresh()
		{
			NetworkTransformDistanceLod lod = Lod("SlotReuse");
			NetworkConnection leaving = Connection(501);
			lod.BandObserver(leaving, 100f * 100f);
			LogAssert.IsTrue(lod.GetInterval(leaving) > 1, "The far observer is throttled, or this proves nothing.");
			int slot = leaving.ObserverSlot;
			uint stamp = leaving.ObserverSlotStamp;

			ObserverSlots.Release(leaving);
			LogAssert.AreEqual(-1, leaving.ObserverSlot, "A released connection holds no slot.");
			LogAssert.AreEqual(1, lod.GetInterval(leaving), "...and reads as untracked: full rate.");

			NetworkConnection arriving = Connection(502);
			ObserverSlots.Table table = ObserverSlots.Assign(arriving, Here);
			LogAssert.AreEqual(slot, arriving.ObserverSlot, "The freed slot is taken before the table grows.");
			LogAssert.AreNotEqual(stamp, arriving.ObserverSlotStamp, "...with a stamp of its own.");
			LogAssert.AreEqual(1, lod.GetInterval(arriving), "The new holder does not inherit the old holder's band.");
			LogAssert.AreEqual(-1, lod.GetBand(arriving), "...nor any record at all.");
			LogAssert.IsTrue(table.SlotOf(arriving) == slot && table.SlotOf(leaving) == -1, "The table knows who holds the slot.");
		}

		[Test]
		public void AConnectionMovedToAnotherSceneInstance_ReadsAsUntrackedInTheOldOne()
		{
			NetworkTransformDistanceLod lod = Lod("SlotMove");
			NetworkConnection mover = Connection(511);
			lod.BandObserver(mover, 100f * 100f);
			LogAssert.IsTrue(lod.GetInterval(mover) > 1, "Throttled while it stands here.");

			ObserverSlots.Assign(mover, default(SceneHandle));
			LogAssert.AreEqual(1, lod.GetInterval(mover), "Gone to another scene instance: the object here no longer throttles it.");
			LogAssert.IsFalse(lod.IsEngaged(mover), "...or calls it engaged.");

			ObserverSlots.Assign(mover, Here);
			LogAssert.AreEqual(1, lod.GetInterval(mover), "Back again is a new holding: nothing carried over from before it left.");
		}

		[Test]
		public void AssigningTheSameSceneAgain_KeepsTheSlotAndItsState()
		{
			NetworkTransformDistanceLod lod = Lod("SlotKeep");
			NetworkConnection stayer = Connection(521);
			lod.BandObserver(stayer, 100f * 100f);
			int slot = stayer.ObserverSlot;
			uint stamp = stayer.ObserverSlotStamp;
			byte interval = lod.GetInterval(stayer);

			ObserverSlots.Assign(stayer, Here);
			LogAssert.AreEqual(slot, stayer.ObserverSlot, "Same slot.");
			LogAssert.AreEqual(stamp, stayer.ObserverSlotStamp, "Same stamp: the per-tick refresh must not wipe what it re-files.");
			LogAssert.AreEqual(interval, lod.GetInterval(stayer), "Same band.");
		}

		[Test]
		public void AnEntrysInterval_ClearedForAnEarlierHolder_LeavesTheNewHoldersAlone()
		{
			var go = new GameObject("SlotEntry");
			created.Add(go);
			FishNet.Object.NetworkObject nob = go.AddComponent<FishNet.Object.NetworkObject>();
			var entry = new ObserverStreamingEntry(nob, null);
			{
				NetworkConnection first = Connection(531);
				entry.SetInterval(first, 4, ObserverStreamingEntry.IntervalOrigin.RelevanceCap);
				LogAssert.AreEqual(4, (int)entry.GetInterval(first));
				LogAssert.AreEqual(1, entry.LimitedObserverCount);
				int slot = first.ObserverSlot;
				uint firstStamp = first.ObserverSlotStamp;

				ObserverSlots.Release(first);
				NetworkConnection second = Connection(532);
				entry.SetInterval(second, 3, ObserverStreamingEntry.IntervalOrigin.ByteBudget);
				LogAssert.AreEqual(slot, second.ObserverSlot, "The second takes the first's slot.");
				LogAssert.AreEqual(1, entry.LimitedObserverCount, "Its record replaces the stale one; the count does not double.");

				// The registry clears a departed viewer's limits by the slot and stamp it set them with.
				typeof(ObserverStreamingEntry).GetMethod("ClearInterval", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
					.Invoke(entry, new object[] { slot, firstStamp });
				LogAssert.AreEqual(3, (int)entry.GetInterval(second), "Clearing the departed viewer's interval leaves the new holder's.");
				LogAssert.AreEqual(ObserverStreamingEntry.IntervalOrigin.ByteBudget, entry.GetIntervalOrigin(second));

				entry.SetInterval(second, 1);
				LogAssert.AreEqual(0, entry.LimitedObserverCount, "An interval of 1 removes the limit.");
				LogAssert.AreEqual(1, (int)entry.GetInterval(second));
			}
		}

		[Test]
		public void TheLodPrune_ForgetsAnObserverNoLongerObserving_ByItsSlot()
		{
			NetworkTransformDistanceLod lod = Lod("SlotPrune");
			NetworkConnection gone = Connection(541);
			lod.BandObserver(gone, 100f * 100f);
			LogAssert.AreEqual(1, lod.LimitedObserverCount);
			// The object has no observers, so a pass bands nobody and forgets every record it holds.
			lod.Evaluate();
			LogAssert.AreEqual(0, lod.LimitedObserverCount, "A pass that does not find the observer forgets it.");
			LogAssert.AreEqual(1, lod.GetInterval(gone));
		}
	}
}
