using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Shared;
using NUnit.Framework;
using UnityEngine.SceneManagement;

namespace FishMMO.UnitTests.Server
{
	/// <summary>
	/// The process's fixed-capacity account (<see cref="SceneCapacityLedger"/>): what each scene claims, the room check
	/// placement makes before taking a row, instances setting their population aside, releases, the backstop, and the
	/// configuration keys.
	/// </summary>
	[TestFixture]
	public class SceneCapacityLedgerTests
	{
		private static SceneCapacityLedger Ledger(int slots = 1000, int live = 300, int objects = 500)
		{
			var ledger = new SceneCapacityLedger { SpawnSlotBudget = slots, LiveBudget = live, SceneObjectBudget = objects };
			ledger.SetSceneClaim("Town", 400, 100);
			ledger.SetSceneClaim("Crypt", 120, 20);
			return ledger;
		}

		[Test]
		public void TheSceneObjectBudget_IsWhatTheIdsLeaveAfterEveryOtherReserve()
		{
			Assert.AreEqual(65534 - 5000 - 10000 - 8000 - 30000, SceneCapacityLedger.DefaultSceneObjectBudget);
			Assert.AreEqual(12534, SceneCapacityLedger.DefaultSceneObjectBudget);
			Assert.AreEqual(200000, SceneCapacityLedger.DefaultSpawnSlotBudget);
			Assert.AreEqual(30000, SceneCapacityLedger.DefaultLiveBudget);
		}

		[Test]
		public void TheOpenWorld_SetsNothingAside_AnInstanceItsWholePopulation()
		{
			SceneCapacityLedger ledger = Ledger();
			Assert.AreEqual(0, ledger.ClaimFor("Town", SceneType.OpenWorld).ReservedLive);
			Assert.AreEqual(120, ledger.ClaimFor("Crypt", SceneType.Group).ReservedLive);
			Assert.AreEqual(256, new SceneCapacityLedgerProbe(1000).ClaimFor("Big", SceneType.Group).ReservedLive,
				"an instance sets aside at most the dungeon slot cap");
			Assert.AreEqual(0, ledger.ClaimFor("Unbaked", SceneType.Group).SpawnSlots, "a scene nothing reported claims nothing");
		}

		[Test]
		public void ARoomCheck_AsksForTheLargestScene_AndAdmittingCountsAtOnce()
		{
			SceneCapacityLedger ledger = Ledger(slots: 1000);
			Assert.IsTrue(ledger.HasRoomForAnyScene(out string why), why);
			Assert.IsTrue(ledger.Admit(1, "Town", SceneType.OpenWorld, 0.0));
			Assert.AreEqual(400, ledger.SpawnSlotsUsed);
			Assert.IsTrue(ledger.HasRoomForAnyScene(out _), "600 left: the largest scene (400) still fits");
			Assert.IsTrue(ledger.Admit(2, "Town", SceneType.OpenWorld, 0.0));
			Assert.IsFalse(ledger.HasRoomForAnyScene(out why), "200 left: the largest scene would not fit, so no row is taken");
			Assert.AreEqual("spawn slots", why);
			Assert.AreEqual(1, ledger.PulsesRefused);

			ledger.Release(1);
			Assert.IsTrue(ledger.HasRoomForAnyScene(out _), "the claim came back");
			Assert.AreEqual(400, ledger.SpawnSlotsUsed);
		}

		[Test]
		public void SceneObjectIds_AndInstanceReservations_AreCheckedToo()
		{
			SceneCapacityLedger objects = Ledger(slots: 100000, objects: 250);
			objects.Admit(1, "Town", SceneType.OpenWorld, 0.0);
			Assert.IsTrue(objects.HasRoomForAnyScene(out _), "100 used: the largest scene's 100 more still fit in 250");
			objects.Admit(2, "Town", SceneType.OpenWorld, 0.0);
			Assert.IsFalse(objects.HasRoomForAnyScene(out string why), "200 used: 100 more would not fit");
			Assert.AreEqual("scene object ids", why);

			SceneCapacityLedger live = Ledger(live: 300);
			live.Admit(1, "Crypt", SceneType.Group, 0.0);
			live.Admit(2, "Crypt", SceneType.Group, 0.0);
			Assert.AreEqual(240, live.ReservedLiveTotal);
			Assert.IsFalse(live.HasRoomForAnyScene(out why), "another instance could set aside up to 256 more");
			Assert.AreEqual("live NPCs set aside for instances", why);
		}

		[Test]
		public void AnOverrunningAdmit_IsRecordedAnyway_ButReported()
		{
			SceneCapacityLedger ledger = Ledger(slots: 500);
			Assert.IsTrue(ledger.Admit(1, "Town", SceneType.OpenWorld, 0.0));
			Assert.IsFalse(ledger.Admit(2, "Town", SceneType.OpenWorld, 0.0), "it does not fit");
			Assert.AreEqual(800, ledger.SpawnSlotsUsed, "the scene loads, so its claim counts");
			Assert.IsTrue(ledger.Admit(2, "Town", SceneType.OpenWorld, 0.0), "a second record of the same row is ignored");
			Assert.AreEqual(800, ledger.SpawnSlotsUsed);
		}

		[Test]
		public void AReservation_IsFoundByTheLoadedScene_AndGoesWithIt()
		{
			SceneCapacityLedger ledger = Ledger();
			SceneHandle handle = SceneHandle.FromRawData(4242);
			ledger.Admit(7, "Crypt", SceneType.Group, 0.0);
			Assert.AreEqual(0, ledger.ReservedLiveFor(handle), "not bound to a scene yet");
			ledger.Bind(7, handle);
			Assert.AreEqual(120, ledger.ReservedLiveFor(handle));
			ledger.Release(7);
			Assert.AreEqual(0, ledger.ReservedLiveFor(handle));
			Assert.AreEqual(0, ledger.ReservedLiveTotal);
			Assert.AreEqual(0, ledger.SpawnSlotsUsed);
		}

		[Test]
		public void TheBackstop_ReleasesOnlyClaimsPastTheGraceThatAreGone()
		{
			SceneCapacityLedger ledger = Ledger();
			ledger.Admit(1, "Town", SceneType.OpenWorld, 0.0);
			ledger.Admit(2, "Crypt", SceneType.Group, 0.0);
			ledger.Admit(3, "Crypt", SceneType.Group, 100.0);
			var here = new HashSet<long> { 1 };

			int released = ledger.ReleaseUnconfirmed(here.Contains, 100.0);

			Assert.AreEqual(1, released, "row 2 is gone and old; row 1 is hosted; row 3 is gone but within the grace");
			Assert.AreEqual(3, ledger.AdmittedCount + released);
			Assert.AreEqual(400 + 120, ledger.SpawnSlotsUsed);
		}

		[Test]
		public void TheConfigurationKeys_SetTheBudgets()
		{
			var ledger = new SceneCapacityLedger();
			Assert.IsTrue(ledger.ApplySetting("CapacitySpawnSlots", 123));
			Assert.IsTrue(ledger.ApplySetting("CapacityLiveNpcs", 45));
			Assert.IsTrue(ledger.ApplySetting("CapacitySceneObjects", 67));
			Assert.IsFalse(ledger.ApplySetting("SomethingElse", 1));
			Assert.AreEqual(123, ledger.SpawnSlotBudget);
			Assert.AreEqual(45, ledger.LiveBudget);
			Assert.AreEqual(67, ledger.SceneObjectBudget);
		}

		[Test]
		public void ClearAdmitted_KeepsTheReportedClaims()
		{
			SceneCapacityLedger ledger = Ledger();
			ledger.Admit(1, "Town", SceneType.OpenWorld, 0.0);
			ledger.ClearAdmitted();
			Assert.AreEqual(0, ledger.SpawnSlotsUsed);
			Assert.AreEqual(400, ledger.ClaimFor("Town", SceneType.OpenWorld).SpawnSlots);
		}

		/// <summary>A ledger that knows one large scene, for the reservation cap.</summary>
		private sealed class SceneCapacityLedgerProbe
		{
			private readonly SceneCapacityLedger ledger = new SceneCapacityLedger();

			public SceneCapacityLedgerProbe(int slots)
			{
				ledger.SetSceneClaim("Big", slots, 0);
			}

			public SceneCapacityClaim ClaimFor(string name, SceneType type) => ledger.ClaimFor(name, type);
		}
	}
}
