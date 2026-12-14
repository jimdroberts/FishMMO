using System;
using FishMMO.Database.Data;
using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="SettlementOverrideRules"/>, <see cref="SettlementStore.ToState"/> and <see cref="SettlementPollWindow"/>:
	/// what Held, Occupied and Sacked do to a town's spawners, rows as states, revision gating, the capital rule,
	/// and the poll window.
	/// </summary>
	[TestFixture]
	public class SettlementOverrideRulesTests
	{
		private RaceTemplate orc;

		[SetUp]
		public void SetUp()
		{
			orc = ScriptableObject.CreateInstance<RaceTemplate>();
			orc.name = "Orc";
		}

		[TearDown]
		public void TearDown()
		{
			UnityEngine.Object.DestroyImmediate(orc);
		}

		[Test]
		public void HeldChangesNothing()
		{
			Assert.IsTrue(SettlementOverrideRules.ForSpawn(SettlementCondition.Held, orc).IsNone,
				"the spawners were cut as the original race; the holder passed in is ignored");
		}

		[Test]
		public void OccupiedSpawnsTheHolder()
		{
			SiteSpawnOverride spawn = SettlementOverrideRules.ForSpawn(SettlementCondition.Occupied, orc);
			Assert.IsFalse(spawn.Suppressed);
			Assert.AreSame(orc, spawn.Race);
		}

		[Test]
		public void OccupiedByARaceNotLoadedKeepsThePeople()
		{
			Assert.IsTrue(SettlementOverrideRules.ForSpawn(SettlementCondition.Occupied, null).IsNone);
		}

		[Test]
		public void SackedSpawnsNobody()
		{
			SiteSpawnOverride spawn = SettlementOverrideRules.ForSpawn(SettlementCondition.Sacked, orc);
			Assert.IsTrue(spawn.Suppressed);
			Assert.IsNull(spawn.Race);
		}

		[Test]
		public void OnlyANewerRevisionIsApplied()
		{
			Assert.IsTrue(SettlementOverrideRules.IsNewer(false, 0, 1));
			Assert.IsTrue(SettlementOverrideRules.IsNewer(true, 3, 4));
			Assert.IsFalse(SettlementOverrideRules.IsNewer(true, 4, 4), "overlapping poll windows read a row twice");
			Assert.IsFalse(SettlementOverrideRules.IsNewer(true, 5, 4));
		}

		private static SettlementData Row(byte condition, int race, string name, int revision)
		{
			return new SettlementData(1, "Settlement Rules Scene", 42, condition, race, name, revision, DateTime.UtcNow, "tester");
		}

		[Test]
		public void ARowBecomesTheStateItHolds()
		{
			SettlementState restore = SettlementStore.ToState(Row(SettlementData.ConditionHeld, 0, null, 3));
			Assert.AreEqual(SettlementCondition.Held, restore.Condition);
			Assert.IsTrue(restore.IsRestore, "a restore is applied as it is, and reads as no override");
			Assert.AreEqual(3, restore.Revision);

			SettlementState renamed = SettlementStore.ToState(Row(SettlementData.ConditionHeld, 0, "Newford", 4));
			Assert.AreEqual(SettlementCondition.Held, renamed.Condition);
			Assert.AreEqual("Newford", renamed.Name);
			Assert.IsFalse(renamed.IsRestore, "a staff rename of a held town is an override");

			SettlementState occupied = SettlementStore.ToState(Row(SettlementData.ConditionOccupied, 17, "Grukmar", 5));
			Assert.AreEqual(SettlementCondition.Occupied, occupied.Condition);
			Assert.AreEqual(17, occupied.HolderRaceID);
			Assert.AreEqual(42, occupied.SiteId);
			Assert.AreEqual(5, occupied.Revision);

			SettlementState sacked = SettlementStore.ToState(Row(SettlementData.ConditionSacked, 17, string.Empty, 6));
			Assert.AreEqual(17, sacked.HolderRaceID, "a sacked town keeps its squatters' race");
			Assert.AreEqual(0, sacked.HolderFactionID);
			Assert.IsNull(sacked.Name);

			SettlementState sworn = SettlementStore.ToState(new SettlementData(1, "Settlement Rules Scene", 42, SettlementData.ConditionSacked, 17, null, 7, DateTime.UtcNow, "raid", 99));
			Assert.AreEqual(99, sworn.HolderFactionID, "outlaw squatters keep their sworn faction");

			SettlementState occupiedWithFaction = SettlementStore.ToState(new SettlementData(1, "Settlement Rules Scene", 42, SettlementData.ConditionOccupied, 17, "Grukmar", 8, DateTime.UtcNow, "raid", 99));
			Assert.AreEqual(0, occupiedWithFaction.HolderFactionID, "an occupier fights for its race's own faction");
		}

		[Test]
		public void TheRowAChangeIsWrittenAs()
		{
			SettlementData restore = SettlementStore.RowFor(1, "S", 42, SettlementCondition.Held, 17, null, "raid", 0, default, 99);
			Assert.AreEqual(SettlementData.ConditionHeld, restore.Condition);
			Assert.AreEqual(0, restore.HolderRaceID);
			Assert.AreEqual(0, restore.HolderFactionID);

			SettlementData squatted = SettlementStore.RowFor(1, "S", 42, SettlementCondition.Sacked, 17, null, "raid", 3, default, 99);
			Assert.AreEqual(17, squatted.HolderRaceID);
			Assert.AreEqual(99, squatted.HolderFactionID);
			Assert.AreEqual(3, squatted.Revision);

			SettlementData occupied = SettlementStore.RowFor(1, "S", 42, SettlementCondition.Occupied, 17, "Grukmar", "raid", 0, default, 99);
			Assert.AreEqual(17, occupied.HolderRaceID);
			Assert.AreEqual(0, occupied.HolderFactionID, "only squatters swear to a faction");
		}

		private static SettlementSite Site(POIType kind) => new SettlementSite(42, kind, "human", "Ashford", Vector3.zero, 60f);

		[Test]
		public void ACapitalNeverChangesHands()
		{
			SettlementSite capital = Site(POIType.Capital);
			Assert.IsNotNull(SettlementOverrideRules.Refusal(capital, "Ashford", SettlementOverrideRules.StaffChange.Occupy, SettlementCondition.Held));
			Assert.IsNotNull(SettlementOverrideRules.Refusal(capital, "Ashford", SettlementOverrideRules.StaffChange.Sack, SettlementCondition.Held));
			Assert.IsNull(SettlementOverrideRules.Refusal(capital, "Ashford", SettlementOverrideRules.StaffChange.Restore, SettlementCondition.Held));
			Assert.IsNull(SettlementOverrideRules.Refusal(capital, "Ashford", SettlementOverrideRules.StaffChange.Rename, SettlementCondition.Held));
		}

		[Test]
		public void ATownMayBeTakenButNotSackedTwice()
		{
			SettlementSite town = Site(POIType.Town);
			Assert.IsNull(SettlementOverrideRules.Refusal(town, "Ashford", SettlementOverrideRules.StaffChange.Occupy, SettlementCondition.Held));
			Assert.IsNull(SettlementOverrideRules.Refusal(town, "Ashford", SettlementOverrideRules.StaffChange.Sack, SettlementCondition.Occupied));
			Assert.IsNotNull(SettlementOverrideRules.Refusal(town, "Ashford", SettlementOverrideRules.StaffChange.Sack, SettlementCondition.Sacked));
			Assert.IsNotNull(SettlementOverrideRules.Refusal(null, "?", SettlementOverrideRules.StaffChange.Occupy, SettlementCondition.Held));
		}

		[Test]
		public void ThePollWindowStartsAMarginBeforeTheLastPoll()
		{
			DateTime asOf = DateTime.UtcNow;
			Assert.AreEqual(asOf.AddSeconds(-10), SettlementPollWindow.Since(asOf, 10f));
			Assert.AreEqual(DateTime.MinValue, SettlementPollWindow.Since(DateTime.MinValue.AddSeconds(3), 10f), "never below the minimum");
			Assert.AreEqual(asOf, SettlementPollWindow.Since(asOf, -5f));
		}
	}
}
