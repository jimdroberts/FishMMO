using System;
using System.Collections.Generic;
using FishMMO.Shared;
using FishMMO.Shared.NameGeneration;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// <see cref="RaidRules"/>: camp strength over time, party size, who raids and who settles, the town a camp marches on,
	/// the town that resettles a ruin, the hold, the muster point and the aftermath split. Built on synthetic races and
	/// factions (never cached), so the tests pin the rules and not the roster's data.
	/// </summary>
	[TestFixture]
	public class RaidRulesTests
	{
		private readonly List<Object> created = new List<Object>();

		[TearDown]
		public void TearDown()
		{
			foreach (Object asset in created)
			{
				if (asset != null)
				{
					Object.DestroyImmediate(asset);
				}
			}
			created.Clear();
		}

		// ── Fixtures ─────────────────────────────────────────────────────────────

		private RaceTemplate Race(string name, string category)
		{
			RaceTemplate race = ScriptableObject.CreateInstance<RaceTemplate>();
			race.name = name;
			race.Category = category;
			created.Add(race);
			return race;
		}

		/// <summary>A faction at a point in affinity space; no kin, so relations follow the distance alone.</summary>
		private FactionTemplate Faction(string name, Vector3Int affinity, FactionKind kind = FactionKind.Race)
		{
			FactionTemplate faction = ScriptableObject.CreateInstance<FactionTemplate>();
			faction.name = name;
			faction.Affinity = affinity;
			faction.Kind = kind;
			created.Add(faction);
			return faction;
		}

		private static readonly Vector3Int Dark = new Vector3Int(-100, -100, -100);
		private static readonly Vector3Int Light = new Vector3Int(100, 100, 100);

		private static SettlementSite Town(int id, float x, POIType kind = POIType.Town, float radius = 40f, string race = "dwarf")
			=> new SettlementSite(id, kind, race, "Town " + id, new Vector3(x, 0f, 0f), radius);

		private static readonly CampSite Camp = new CampSite(900, POIType.BanditCamp, "human", "Redhand Camp", Vector3.zero, 20f);

		// ── Pressure ─────────────────────────────────────────────────────────────

		[Test]
		public void StrengthGrowsFromWhenItWasStoredAndStopsAtFull()
		{
			var at = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			Assert.AreEqual(500, RaidRules.CurrentStrength(500, at, at));
			Assert.AreEqual(500 + 2 * RaidRules.GrowthPerHour, RaidRules.CurrentStrength(500, at, at.AddHours(2)));
			Assert.AreEqual(500 + RaidRules.GrowthPerHour / 2, RaidRules.CurrentStrength(500, at, at.AddMinutes(30)), "whole points, rounded down");
			Assert.AreEqual(RaidRules.MaxStrength, RaidRules.CurrentStrength(500, at, at.AddHours(10)));
			Assert.AreEqual(RaidRules.MaxStrength, RaidRules.CurrentStrength(0, at, at.AddHours(8)), "empty to full in eight hours");
			Assert.AreEqual(RaidRules.MaxStrength, RaidRules.CurrentStrength(0, at, at.AddYears(50)), "a very old row is full, not overflowed");
			Assert.AreEqual(500, RaidRules.CurrentStrength(500, at, at.AddHours(-3)), "a clock behind the row grows nothing");
			Assert.AreEqual(0, RaidRules.CurrentStrength(-40, at, at), "never below empty");
			Assert.AreEqual(RaidRules.MaxStrength, RaidRules.CurrentStrength(5000, at, at), "never above full");
			Assert.IsTrue(RaidRules.IsReadyToRaid(RaidRules.MaxStrength));
			Assert.IsFalse(RaidRules.IsReadyToRaid(RaidRules.MaxStrength - 1));
		}

		[Test]
		public void PartySizeFollowsStrengthWithinItsBounds()
		{
			Assert.AreEqual(4, RaidRules.PartySize(0));
			Assert.AreEqual(4, RaidRules.PartySize(-500));
			Assert.AreEqual(4, RaidRules.PartySize(124));
			Assert.AreEqual(5, RaidRules.PartySize(125));
			Assert.AreEqual(8, RaidRules.PartySize(500));
			Assert.AreEqual(12, RaidRules.PartySize(1000));
			Assert.AreEqual(12, RaidRules.PartySize(100000));
		}

		// ── Who ──────────────────────────────────────────────────────────────────

		[Test]
		public void OnlyRaiderCategoriesOrSwornNpcsRaid()
		{
			FactionTemplate brigands = Faction("Brigands", Dark, FactionKind.NonRace);
			Assert.IsTrue(RaidRules.IsRaiderCapable(Race("Human", "Humanoid"), null));
			Assert.IsTrue(RaidRules.IsRaiderCapable(Race("Ghoul", "undead"), null), "case ignored");
			Assert.IsTrue(RaidRules.IsRaiderCapable(Race("Ogre", " Giant "), null), "spaces ignored");
			Assert.IsFalse(RaidRules.IsRaiderCapable(Race("Wolf", "Beast"), null), "beasts defend their dens");
			Assert.IsFalse(RaidRules.IsRaiderCapable(Race("Shark", "Aquatic"), null));
			Assert.IsFalse(RaidRules.IsRaiderCapable(Race("Golem", "Construct"), null));
			Assert.IsFalse(RaidRules.IsRaiderCapable(Race("Nameless", ""), null));
			Assert.IsFalse(RaidRules.IsRaiderCapable(null, null));
			Assert.IsTrue(RaidRules.IsRaiderCapable(Race("Wolf", "Beast"), brigands), "a sworn NPC raids whatever its race");
		}

		[Test]
		public void SettlersOccupyAndOutlawsAndMonstersSack()
		{
			FactionTemplate orcs = Faction("Orcs", Dark);
			FactionTemplate brigands = Faction("Brigands", Dark, FactionKind.NonRace);
			RaceTemplate orc = Race("Orc", "Humanoid");

			Assert.IsTrue(RaidRules.Settles(orcs, orc));
			Assert.IsTrue(RaidRules.Settles(orcs, Race("Satyr", "fey")));
			Assert.IsFalse(RaidRules.Settles(brigands, orc), "outlaws sack");
			Assert.IsFalse(RaidRules.Settles(orcs, Race("Lich", "Undead")), "undead raid but do not settle");
			Assert.IsFalse(RaidRules.Settles(orcs, Race("Wyrm", "Draconic")));
			Assert.IsFalse(RaidRules.Settles(orcs, null), "nobody to move in");
			Assert.IsTrue(RaidRules.IsOutlaw(brigands));
			Assert.IsFalse(RaidRules.IsOutlaw(orcs));
			Assert.IsFalse(RaidRules.IsOutlaw(null));
		}

		[Test]
		public void TheSwornFactionIsTheRaidingFaction()
		{
			FactionTemplate brigands = Faction("Brigands", Dark, FactionKind.NonRace);
			Assert.AreSame(brigands, RaidRules.RaidingFactionOf(brigands, Race("Human", "Humanoid")));
			Assert.IsNull(RaidRules.RaidingFactionOf(null, null));
		}

		// ── Targets ──────────────────────────────────────────────────────────────

		[Test]
		public void ACampRaidsTheNearestEnemyTownInReach()
		{
			FactionTemplate raiders = Faction("Raiders", Dark);
			FactionTemplate enemy = Faction("Enemy", Light);
			FactionTemplate friend = Faction("Friend", Dark);
			FactionTemplate neutral = Faction("Neutral", new Vector3Int(0, -100, -100));
			Assume.That(FactionRelations.Level(raiders, enemy) == FactionAllianceLevel.Enemy);
			Assume.That(FactionRelations.Level(raiders, friend) == FactionAllianceLevel.Ally);
			Assume.That(FactionRelations.Level(raiders, neutral) == FactionAllianceLevel.Neutral);

			SettlementSite capital = Town(1, 100f, POIType.Capital);
			SettlementSite ruin = Town(2, 150f);
			SettlementSite allied = Town(3, 200f);
			SettlementSite neutralTown = Town(4, 250f);
			SettlementSite near = Town(5, 300f);
			SettlementSite far = Town(6, 500f);
			SettlementSite outOfReach = Town(7, RaidRules.MaxRaidDistance + 1f);
			var sites = new List<SettlementSite> { outOfReach, far, near, neutralTown, allied, ruin, capital };
			var conditions = new Dictionary<SettlementSite, SettlementCondition> { [ruin] = SettlementCondition.Sacked };
			var holders = new Dictionary<SettlementSite, FactionTemplate>
			{
				[capital] = enemy, [ruin] = enemy, [allied] = friend, [neutralTown] = neutral, [near] = enemy, [far] = enemy, [outOfReach] = enemy,
			};
			Func<SettlementSite, SettlementCondition> conditionOf = s => conditions.TryGetValue(s, out SettlementCondition c) ? c : SettlementCondition.Held;
			Func<SettlementSite, FactionTemplate> holderOf = s => holders.TryGetValue(s, out FactionTemplate f) ? f : null;

			Assert.IsTrue(RaidRules.TryPickTarget(Camp, raiders, sites, conditionOf, holderOf, out SettlementSite target));
			Assert.AreSame(near, target, "not the capital, the ruin, the ally or the neutral town");

			sites.Remove(near);
			Assert.IsTrue(RaidRules.TryPickTarget(Camp, raiders, sites, conditionOf, holderOf, out target));
			Assert.AreSame(far, target);

			conditions[far] = SettlementCondition.Occupied;
			Assert.IsTrue(RaidRules.TryPickTarget(Camp, raiders, sites, conditionOf, holderOf, out target));
			Assert.AreSame(far, target, "an occupied town is raidable too");

			sites.Remove(far);
			Assert.IsFalse(RaidRules.TryPickTarget(Camp, raiders, sites, conditionOf, holderOf, out target), "the last enemy town is out of reach");
			Assert.IsNull(target);
		}

		[Test]
		public void ATownAtTheEdgeOfReachIsInReachAndTiesGoToListOrder()
		{
			FactionTemplate raiders = Faction("Raiders", Dark);
			FactionTemplate enemy = Faction("Enemy", Light);
			SettlementSite edge = Town(1, RaidRules.MaxRaidDistance);
			SettlementSite twin = Town(2, RaidRules.MaxRaidDistance);
			var sites = new List<SettlementSite> { edge, twin };
			Assert.IsTrue(RaidRules.TryPickTarget(Camp, raiders, sites, _ => SettlementCondition.Held, _ => enemy, out SettlementSite target));
			Assert.AreSame(edge, target);
		}

		[Test]
		public void NoFactionMeansNoTarget()
		{
			FactionTemplate enemy = Faction("Enemy", Light);
			var sites = new List<SettlementSite> { Town(1, 100f) };
			Assert.IsFalse(RaidRules.TryPickTarget(Camp, null, sites, _ => SettlementCondition.Held, _ => enemy, out _), "a camp without a faction");
			Assert.IsFalse(RaidRules.TryPickTarget(Camp, Faction("Raiders", Dark), sites, _ => SettlementCondition.Held, _ => null, out _),
				"a town without a faction");
			Assert.IsTrue(RaidRules.IsRaidable(Town(1, 0f), SettlementCondition.Held));
			Assert.IsFalse(RaidRules.IsRaidable(Town(1, 0f, POIType.Capital), SettlementCondition.Held));
			Assert.IsFalse(RaidRules.IsRaidable(Town(1, 0f), SettlementCondition.Sacked));
		}

		[Test]
		public void TheNearestSettlingTownNotAlliedToTheSquattersResettlesARuin()
		{
			FactionTemplate squatters = Faction("Brigands", Dark, FactionKind.NonRace);
			FactionTemplate dwarves = Faction("Dwarves", Light);
			FactionTemplate kin = Faction("Kin of brigands", Dark);
			FactionTemplate wolves = Faction("Wolves", Light);
			RaceTemplate dwarf = Race("Dwarf", "Humanoid");
			RaceTemplate wolf = Race("Wolf", "Beast");

			SettlementSite ruin = Town(1, 0f);
			SettlementSite otherRuin = Town(2, 50f);
			SettlementSite beasts = Town(3, 100f);
			SettlementSite allied = Town(4, 150f);
			SettlementSite capital = Town(5, 400f, POIType.Capital);
			SettlementSite farTown = Town(6, 2000f);
			var sites = new List<SettlementSite> { ruin, otherRuin, beasts, allied, farTown, capital };
			var conditions = new Dictionary<SettlementSite, SettlementCondition>
			{
				[ruin] = SettlementCondition.Sacked, [otherRuin] = SettlementCondition.Sacked,
			};
			var races = new Dictionary<SettlementSite, RaceTemplate>
			{
				[otherRuin] = dwarf, [beasts] = wolf, [allied] = dwarf, [capital] = dwarf, [farTown] = dwarf,
			};
			var factions = new Dictionary<SettlementSite, FactionTemplate>
			{
				[otherRuin] = dwarves, [beasts] = wolves, [allied] = kin, [capital] = dwarves, [farTown] = dwarves,
			};
			Func<SettlementSite, SettlementCondition> conditionOf = s => conditions.TryGetValue(s, out SettlementCondition c) ? c : SettlementCondition.Held;
			Func<SettlementSite, RaceTemplate> raceOf = s => races.TryGetValue(s, out RaceTemplate r) ? r : null;
			Func<SettlementSite, FactionTemplate> factionOf = s => factions.TryGetValue(s, out FactionTemplate f) ? f : null;
			Assume.That(FactionRelations.Level(kin, squatters) == FactionAllianceLevel.Ally);

			Assert.IsTrue(RaidRules.TryPickResettler(ruin, squatters, sites, conditionOf, raceOf, factionOf, out SettlementSite source));
			Assert.AreSame(capital, source, "not itself, another ruin, beasts or the squatters' allies; a capital may send");

			Assert.IsTrue(RaidRules.TryPickResettler(ruin, null, sites, conditionOf, raceOf, factionOf, out source));
			Assert.AreSame(allied, source, "with no squatters any settling town will do");

			sites.Remove(capital);
			Assert.IsTrue(RaidRules.TryPickResettler(ruin, squatters, sites, conditionOf, raceOf, factionOf, out source));
			Assert.AreSame(farTown, source, "no distance limit");

			sites.Remove(farTown);
			Assert.IsFalse(RaidRules.TryPickResettler(ruin, squatters, sites, conditionOf, raceOf, factionOf, out source));
		}

		[Test]
		public void ARuinIsResettledAfterItsWait()
		{
			var at = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
			Assert.IsFalse(RaidRules.IsResettleDue(at, at.AddHours(RaidRules.ResettleAfterHours).AddSeconds(-1)));
			Assert.IsTrue(RaidRules.IsResettleDue(at, at.AddHours(RaidRules.ResettleAfterHours)));
		}

		// ── Hold ─────────────────────────────────────────────────────────────────

		[Test]
		public void TheHoldAdvancesPausesAndWins()
		{
			float held = RaidRules.HoldStep(3, 0, 0f, 0.5f, out bool won);
			Assert.AreEqual(0.5f, held, 1e-5f, "raiders in, nobody defending: advances");
			Assert.IsFalse(won);

			held = RaidRules.HoldStep(3, 1, held, 0.5f, out won);
			Assert.AreEqual(0.5f, held, 1e-5f, "a defender in the centre pauses it");
			held = RaidRules.HoldStep(0, 0, held, 0.5f, out won);
			Assert.AreEqual(0.5f, held, 1e-5f, "no raider in the centre pauses it; nothing resets");

			held = RaidRules.HoldStep(1, 0, RaidRules.HoldSeconds - 0.25f, 0.5f, out won);
			Assert.AreEqual(RaidRules.HoldSeconds, held, 1e-5f, "never past the hold time");
			Assert.IsTrue(won);

			Assert.AreEqual(0, RaidRules.HoldPercent(0f));
			Assert.AreEqual(50, RaidRules.HoldPercent(RaidRules.HoldSeconds / 2f));
			Assert.AreEqual(100, RaidRules.HoldPercent(RaidRules.HoldSeconds * 3f));
			Assert.IsFalse(RaidRules.IsPastDeadline(RaidRules.DeadlineSeconds - 1f));
			Assert.IsTrue(RaidRules.IsPastDeadline(RaidRules.DeadlineSeconds));
		}

		[Test]
		public void TheHoldRadiusIsAShareOfTheTownWithAFloor()
		{
			Assert.AreEqual(RaidRules.MinHoldRadius, RaidRules.HoldRadius(Town(1, 0f, radius: 20f)), 1e-4f);
			Assert.AreEqual(30f, RaidRules.HoldRadius(Town(1, 0f, radius: 100f)), 1e-4f);
			Assert.AreEqual(90f, RaidRules.ParticipantRadius(Town(1, 0f, radius: 100f)), 1e-4f);
			Assert.AreEqual(100f + RaidRules.WatchMargin, RaidRules.WatchRadius(Town(1, 0f, radius: 100f)), 1e-4f);
		}

		// ── Muster ───────────────────────────────────────────────────────────────

		[Test]
		public void AFarCampMustersOnTheWayAndANearOneAtHome()
		{
			SettlementSite town = new SettlementSite(1, POIType.Town, "dwarf", "Kharum", new Vector3(1000f, 20f, 0f), 50f);

			Vector3 muster = RaidRules.MusterPoint(Vector3.zero, town);
			Assert.AreEqual(1000f - 50f - RaidRules.MaxMarchDistance, muster.x, 1e-3f, "the march distance from the town's edge");
			Assert.AreEqual(0f, muster.z, 1e-3f);
			Assert.AreEqual(20f * muster.x / 1000f, muster.y, 1e-3f, "height along the line");

			var near = new Vector3(800f, 5f, 0f);
			Assert.AreEqual(near, RaidRules.MusterPoint(near, town), "within the march distance of the edge: musters at the camp");
			Assert.AreEqual(near, RaidRules.MusterPoint(near, null));
		}

		// ── Aftermath ────────────────────────────────────────────────────────────

		[Test]
		public void TenCiviliansSplitThreeFleeTwoCaptiveFiveFade()
		{
			int flee = 0, captive = 0, fade = 0;
			for (int i = 0; i < 10; i++)
			{
				switch (RaidRules.CivilianFate(i))
				{
					case RaidCivilianFate.Flee: flee++; break;
					case RaidCivilianFate.Captive: captive++; break;
					default: fade++; break;
				}
			}
			Assert.AreEqual(3, flee);
			Assert.AreEqual(2, captive);
			Assert.AreEqual(5, fade);
			Assert.AreEqual(RaidCivilianFate.Flee, RaidRules.CivilianFate(0), "a lone townsperson flees");
			Assert.AreEqual(RaidCivilianFate.Captive, RaidRules.CivilianFate(1), "two: one is taken");
			Assert.AreEqual(RaidRules.CivilianFate(3), RaidRules.CivilianFate(13), "the pattern repeats");
			Assert.AreEqual(RaidRules.CivilianFate(9), RaidRules.CivilianFate(-1), "a bad index still answers");
		}

		[Test]
		public void RewardsAndCaptiveCoins()
		{
			Assert.AreEqual(5 * RaidRules.FreeCaptiveCoinsPerLevel, RaidRules.FreeCaptiveCoins(5));
			Assert.AreEqual(RaidRules.FreeCaptiveCoinsFlat, RaidRules.FreeCaptiveCoins(0));
			Assert.IsTrue(RaidRules.EarnsDefenceReward(FactionAllianceLevel.Neutral));
			Assert.IsFalse(RaidRules.EarnsDefenceReward(FactionAllianceLevel.Enemy));
			Assert.IsTrue(RaidRules.EarnsRaidReward(FactionAllianceLevel.Ally));
			Assert.IsFalse(RaidRules.EarnsRaidReward(FactionAllianceLevel.Neutral));
			Assert.AreEqual(TimeSpan.FromMinutes(17), RaidRules.StaleClaimAfter);
		}
	}
}
