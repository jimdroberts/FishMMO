using FishMMO.Server.Implementation.World.SceneServer;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Core;
using NUnit.Framework;
using UnityEngine;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="RaidServerRules"/> and the squatter case of <see cref="SettlementOverrideRules"/>: standings as sides, what a
	/// won raid writes, the aftermath split, who takes part and what they earn, the muster, and the staff text.
	/// </summary>
	[TestFixture]
	public class RaidServerRulesTests
	{
		private RaceTemplate orc;
		private FactionTemplate brigands;

		[SetUp]
		public void SetUp()
		{
			orc = ScriptableObject.CreateInstance<RaceTemplate>();
			orc.name = "Orc";
			brigands = ScriptableObject.CreateInstance<FactionTemplate>();
			brigands.name = "Brigands";
			brigands.Kind = FactionKind.NonRace;
		}

		[TearDown]
		public void TearDown()
		{
			Object.DestroyImmediate(orc);
			Object.DestroyImmediate(brigands);
		}

		// ── Sides ───────────────────────────────────────────────────────

		[Test]
		public void StandingsReadAsTheServiceBands()
		{
			int band = FactionStandingBands.NeutralBand;
			Assert.AreEqual(FactionAllianceLevel.Enemy, RaidServerRules.LevelForStanding(-band - 1));
			Assert.AreEqual(FactionAllianceLevel.Neutral, RaidServerRules.LevelForStanding(-band));
			Assert.AreEqual(FactionAllianceLevel.Neutral, RaidServerRules.LevelForStanding(0));
			Assert.AreEqual(FactionAllianceLevel.Neutral, RaidServerRules.LevelForStanding(band));
			Assert.AreEqual(FactionAllianceLevel.Ally, RaidServerRules.LevelForStanding(band + 1));
		}

		// ── A won raid ──────────────────────────────────────────────────

		[Test]
		public void OutlawsSackAndSquatUnderTheirBanner()
		{
			RaidServerRules.WinChange change = RaidServerRules.ChangeForWin(RaidKind.Raid, false, 17, 99, true, 5);
			Assert.AreEqual(SettlementCondition.Sacked, change.Condition);
			Assert.AreEqual(17, change.HolderRaceID, "the squatters are the raiders' race");
			Assert.AreEqual(99, change.HolderFactionID, "outlaw squatters keep their banner");
			Assert.IsFalse(change.Renames, "a ruin keeps its name");
		}

		[Test]
		public void MonstersSackUnderTheirRacesOwnFaction()
		{
			RaidServerRules.WinChange change = RaidServerRules.ChangeForWin(RaidKind.Raid, false, -17, 42, false, 5);
			Assert.AreEqual(SettlementCondition.Sacked, change.Condition);
			Assert.AreEqual(-17, change.HolderRaceID, "a negative template id is a real race");
			Assert.AreEqual(0, change.HolderFactionID);
		}

		[Test]
		public void SettlersOccupyAndRename()
		{
			RaidServerRules.WinChange change = RaidServerRules.ChangeForWin(RaidKind.Raid, true, 17, 42, false, 5);
			Assert.AreEqual(SettlementCondition.Occupied, change.Condition);
			Assert.AreEqual(17, change.HolderRaceID);
			Assert.AreEqual(0, change.HolderFactionID, "an occupier fights for its race's own faction");
			Assert.IsTrue(change.Renames);
		}

		[Test]
		public void TheOriginalRaceRestoresItsTown()
		{
			RaidServerRules.WinChange raid = RaidServerRules.ChangeForWin(RaidKind.Raid, true, 5, 42, false, 5);
			Assert.IsTrue(raid.IsRestore);
			Assert.AreEqual(0, raid.HolderRaceID);
			Assert.IsFalse(raid.Renames);

			RaidServerRules.WinChange resettled = RaidServerRules.ChangeForWin(RaidKind.Resettle, false, 5, 42, false, 5);
			Assert.IsTrue(resettled.IsRestore, "resettling by the race it was cut for restores it");
		}

		[Test]
		public void AResettlementAlwaysOccupies()
		{
			RaidServerRules.WinChange change = RaidServerRules.ChangeForWin(RaidKind.Resettle, false, 17, 42, false, 5);
			Assert.AreEqual(SettlementCondition.Occupied, change.Condition);
			Assert.AreEqual(17, change.HolderRaceID);
		}

		// ── Aftermath ───────────────────────────────────────────────────

		[Test]
		public void GuardsAndPatrolsFade()
		{
			for (int i = 0; i < 12; ++i)
			{
				Assert.AreEqual(RaidCivilianFate.Fade, RaidServerRules.FateOf(NPCWardDuty.Guard, i));
				Assert.AreEqual(RaidCivilianFate.Fade, RaidServerRules.FateOf(NPCWardDuty.Patrol, i));
			}
		}

		[Test]
		public void CiviliansSplitThreeFleeTwoTakenFiveFade()
		{
			int flee = 0, captive = 0, fade = 0;
			for (int i = 0; i < 20; ++i)
			{
				switch (RaidServerRules.FateOf(NPCWardDuty.Civilian, i))
				{
					case RaidCivilianFate.Flee:
						++flee;
						break;
					case RaidCivilianFate.Captive:
						++captive;
						break;
					default:
						++fade;
						break;
				}
				Assert.AreEqual(RaidRules.CivilianFate(i), RaidServerRules.FateOf(NPCWardDuty.Civilian, i), "the shared split, by index");
			}
			Assert.AreEqual(6, flee);
			Assert.AreEqual(4, captive);
			Assert.AreEqual(10, fade);
		}

		[Test]
		public void AFleeingTownsmanRunsTheFleeDistanceAway()
		{
			Vector3 centre = new Vector3(10f, 3f, 10f);
			Vector3 at = new Vector3(13f, 5f, 14f);
			Vector3 to = RaidServerRules.FleeAway(centre, at);
			Assert.AreEqual(RaidRules.FleeDistance, Vector2.Distance(new Vector2(at.x, at.z), new Vector2(to.x, to.z)), 0.01f);
			Assert.Greater(Vector2.Distance(new Vector2(centre.x, centre.z), new Vector2(to.x, to.z)), RaidRules.FleeDistance, "away from the centre");
			Assert.AreEqual(at.y, to.y);
			Vector3 onCentre = RaidServerRules.FleeAway(centre, centre);
			Assert.AreEqual(RaidRules.FleeDistance, Vector3.Distance(centre, onCentre), 0.01f, "any direction from the centre itself");
		}

		// ── Rewards ─────────────────────────────────────────────────────

		[Test]
		public void ParticipantsKilledARaiderOrStoodNearAndLived()
		{
			Assert.IsTrue(RaidServerRules.IsParticipant(true, false, false), "a raider's killer, alive or not");
			Assert.IsTrue(RaidServerRules.IsParticipant(false, true, true));
			Assert.IsFalse(RaidServerRules.IsParticipant(false, true, false), "near during the hold but dead at the end");
			Assert.IsFalse(RaidServerRules.IsParticipant(false, false, true));
		}

		[Test]
		public void ADefenceRewardsAnyoneNotAnEnemyOfTheHolders()
		{
			foreach (RaidOutcome outcome in new[] { RaidOutcome.Repelled, RaidOutcome.TimedOut })
			{
				Assert.AreEqual(RaidServerRules.Reward.Defence, RaidServerRules.RewardFor(outcome, FactionAllianceLevel.Neutral, FactionAllianceLevel.Enemy, true, true));
				Assert.AreEqual(RaidServerRules.Reward.Defence, RaidServerRules.RewardFor(outcome, FactionAllianceLevel.Ally, FactionAllianceLevel.Ally, true, true));
				Assert.AreEqual(RaidServerRules.Reward.None, RaidServerRules.RewardFor(outcome, FactionAllianceLevel.Enemy, FactionAllianceLevel.Enemy, true, true));
				Assert.AreEqual(RaidServerRules.Reward.None, RaidServerRules.RewardFor(outcome, FactionAllianceLevel.Ally, FactionAllianceLevel.Enemy, false, true), "a ruin nobody held");
			}
		}

		[Test]
		public void AWonRaidRewardsOnlyTheRaidersAllies()
		{
			Assert.AreEqual(RaidServerRules.Reward.Raid, RaidServerRules.RewardFor(RaidOutcome.Won, FactionAllianceLevel.Enemy, FactionAllianceLevel.Ally, true, true));
			Assert.AreEqual(RaidServerRules.Reward.None, RaidServerRules.RewardFor(RaidOutcome.Won, FactionAllianceLevel.Ally, FactionAllianceLevel.Neutral, true, true));
			Assert.AreEqual(RaidServerRules.Reward.None, RaidServerRules.RewardFor(RaidOutcome.Won, FactionAllianceLevel.Ally, FactionAllianceLevel.Ally, true, false));
		}

		[Test]
		public void CancelledAndAbandonedRaidsRewardNobody()
		{
			foreach (RaidOutcome outcome in new[] { RaidOutcome.Cancelled, RaidOutcome.Abandoned, RaidOutcome.Active })
			{
				Assert.AreEqual(RaidServerRules.Reward.None, RaidServerRules.RewardFor(outcome, FactionAllianceLevel.Ally, FactionAllianceLevel.Ally, true, true));
			}
		}

		[Test]
		public void ADefenderIsAliveFriendlyToTheHoldersAndHostileToTheRaiders()
		{
			Assert.IsTrue(RaidServerRules.IsDefender(true, FactionAllianceLevel.Neutral, FactionAllianceLevel.Enemy));
			Assert.IsFalse(RaidServerRules.IsDefender(false, FactionAllianceLevel.Ally, FactionAllianceLevel.Enemy));
			Assert.IsFalse(RaidServerRules.IsDefender(true, FactionAllianceLevel.Enemy, FactionAllianceLevel.Enemy), "an enemy of the town does not defend it");
			Assert.IsFalse(RaidServerRules.IsDefender(true, FactionAllianceLevel.Ally, FactionAllianceLevel.Neutral), "a bystander does not stop the hold");
		}

		// ── Muster ──────────────────────────────────────────────────────

		[Test]
		public void EntriesAreTakenRoundRobin()
		{
			Assert.AreEqual(-1, RaidServerRules.EntryFor(0, 0));
			Assert.AreEqual(0, RaidServerRules.EntryFor(0, 3));
			Assert.AreEqual(2, RaidServerRules.EntryFor(2, 3));
			Assert.AreEqual(0, RaidServerRules.EntryFor(3, 3));
			Assert.AreEqual(1, RaidServerRules.EntryFor(7, 3));
		}

		[Test]
		public void RaidersMusterOnDistinctSlotsAroundThePoint()
		{
			Vector3 muster = new Vector3(100f, 7f, -50f);
			Assert.AreEqual(muster, RaidServerRules.MusterSlot(muster, 0, 12));
			for (int i = 0; i < 12; ++i)
			{
				Vector3 a = RaidServerRules.MusterSlot(muster, i, 12);
				Assert.AreEqual(muster.y, a.y);
				Assert.LessOrEqual(Vector3.Distance(a, muster), 2f * RaidServerRules.MusterSpacing + 0.01f, "two rings hold twelve");
				for (int j = i + 1; j < 12; ++j)
				{
					Assert.Greater(Vector3.Distance(a, RaidServerRules.MusterSlot(muster, j, 12)), 1f, $"slots {i} and {j} overlap");
				}
			}
		}

		[Test]
		public void ACampIsClearedWhenNobodyStands()
		{
			Assert.IsTrue(RaidServerRules.IsCampCleared(0, 0));
			Assert.IsFalse(RaidServerRules.IsCampCleared(1, 0));
			Assert.IsFalse(RaidServerRules.IsCampCleared(0, 2), "parked people still stand");
		}

		// ── Squatters ───────────────────────────────────────────────────

		[Test]
		public void SquattersKeepAGarrisonInTheRuin()
		{
			SiteSpawnOverride spawn = SettlementOverrideRules.ForSpawn(SettlementCondition.Sacked, null, orc, brigands);
			Assert.IsFalse(spawn.Suppressed);
			Assert.AreSame(orc, spawn.Race);
			Assert.AreSame(brigands, spawn.Allegiance);
			Assert.IsTrue(spawn.GarrisonOnly, "only guards and patrols spawn in a ruin");
		}

		[Test]
		public void ARuinNobodySquatsInSpawnsNobody()
		{
			SiteSpawnOverride spawn = SettlementOverrideRules.ForSpawn(SettlementCondition.Sacked, null, null, brigands);
			Assert.IsTrue(spawn.Suppressed);
			Assert.IsFalse(spawn.GarrisonOnly);
		}

		[Test]
		public void SquattersAreReadOnlyWhenSacked()
		{
			Assert.IsTrue(SettlementOverrideRules.ForSpawn(SettlementCondition.Held, null, orc, brigands).IsNone);
			SiteSpawnOverride occupied = SettlementOverrideRules.ForSpawn(SettlementCondition.Occupied, orc, null, brigands);
			Assert.AreSame(orc, occupied.Race);
			Assert.IsNull(occupied.Allegiance);
			Assert.IsFalse(occupied.GarrisonOnly);
		}

		// ── Staff text ──────────────────────────────────────────────────

		[TestCase("0", 0)]
		[TestCase("1000", 1000)]
		[TestCase(" 250 ", 250)]
		public void AStrengthParses(string text, int expected)
		{
			Assert.IsTrue(RaidServerRules.TryParseStrength(text, out int strength, out string error), error);
			Assert.AreEqual(expected, strength);
		}

		[TestCase("-1")]
		[TestCase("1001")]
		[TestCase("full")]
		[TestCase("")]
		[TestCase(null)]
		public void ABadStrengthIsRefused(string text)
		{
			Assert.IsFalse(RaidServerRules.TryParseStrength(text, out _, out string error));
			Assert.IsNotEmpty(error);
		}

		[Test]
		public void TheStrengthIsTheLastWord()
		{
			Assert.IsTrue(RaidServerRules.TrySplitTrailingWord("Redfang Bandit Camp 750", out string camp, out string strength));
			Assert.AreEqual("Redfang Bandit Camp", camp);
			Assert.AreEqual("750", strength);
			Assert.IsTrue(RaidServerRules.TrySplitTrailingWord("Redfang, 750", out camp, out _));
			Assert.AreEqual("Redfang", camp);
			Assert.IsFalse(RaidServerRules.TrySplitTrailingWord("750", out _, out _));
			Assert.IsFalse(RaidServerRules.TrySplitTrailingWord(null, out _, out _));
		}

		[Test]
		public void TheListAndLogLinesSayWhatHappened()
		{
			Assert.AreEqual("7:12", RaidServerRules.Clock(432f));
			Assert.AreEqual("0:00", RaidServerRules.Clock(-3f));
			string list = RaidServerRules.ListLine("Ashford", "Redfang Camp", RaidKind.Raid, RaidPhase.Holding, 40, 432f, 9);
			StringAssert.Contains("Ashford by Redfang Camp", list);
			StringAssert.Contains("holding, 40%", list);
			StringAssert.Contains("7:12 left", list);

			string log = RaidServerRules.LogLine(new System.DateTime(2030, 1, 2, 10, 0, 0, System.DateTimeKind.Utc), "Ashford", RaidKind.Raid,
				"Brigands", RaidOutcome.Repelled, 9, 9, 2, 3, "started by staff");
			StringAssert.StartsWith("2030-01-02 10:00 Ashford raid by Brigands: repelled", log);
			StringAssert.Contains("(started by staff)", log);
			Assert.LessOrEqual(log.Length, 160);

			Assert.AreEqual("Redfang (Brigands, 750/1000 -> Ashford)", RaidServerRules.CampLine("Redfang", "Brigands", 750, true, "Ashford"));
			StringAssert.Contains("strength unread", RaidServerRules.CampLine("Redfang", "Brigands", 0, false, null));
		}
	}
}
