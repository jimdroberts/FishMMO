using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// Adding a faction: the project's faction assets pass <see cref="FactionRosterValidation"/> (registered in Addressables,
	/// unique names and IDs, one race faction per race, a kin each, references that exist), and the validation itself
	/// catches the mistakes a hand-made or duplicated faction brings.
	/// </summary>
	/// <remarks>
	/// The first test reads the real assets, so it fails until the roster has been built
	/// (Build roster on the Dashboard's Faction Groups page) and whenever a faction is added without what it needs. The others run the
	/// rules on templates made in memory, so they pin the validation and not the roster's data.
	/// </remarks>
	[TestFixture]
	public class FactionAssetValidationTests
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

		// ── The project's assets ─────────────────────────────────────────────────

		[Test]
		public void TheProjectsFactions_PassValidation()
		{
			List<string> problems = FactionRosterValidation.Validate();
			LogAssert.AreEqual(0, problems.Count, string.Join("\n", problems.Take(100)) +
				(problems.Count > 100 ? $"\n... and {problems.Count - 100} more" : string.Empty));
		}

		// ── Addressables rules ───────────────────────────────────────────────────

		[Test]
		public void AFactionsAddress_IsItsNamePrefixed()
		{
			LogAssert.AreEqual("Faction/Human", FactionAddressables.AddressFor("Human"));
			LogAssert.AreEqual("Smugglers' Ring", FactionAddressables.NameOf("Assets/FishMMO/Modules/Factions/Templates/NonRace/Smugglers' Ring.asset"));
			LogAssert.AreEqual(Constants.SharedStaticLabel, FactionAddressables.GroupName);
			LogAssert.AreEqual(Constants.SharedStaticLabel, FactionAddressables.Label);
		}

		[Test]
		public void AFactionInAResourcesOrEditorFolder_CannotBeRegistered()
		{
			LogAssert.IsTrue(FactionAddressables.IsPathAllowed("Assets/FishMMO/Modules/Factions/Templates/NonRace/Brigands.asset", out _));
			LogAssert.IsFalse(FactionAddressables.IsPathAllowed("Assets/FishMMO/Modules/Factions/Templates/Resources/Brigands.asset", out _),
				"Addressables drops the entry of anything in a Resources folder");
			LogAssert.IsFalse(FactionAddressables.IsPathAllowed("Assets/FishMMO/Modules/Factions/Editor/Brigands.asset", out _),
				"no build contains an Editor folder");
		}

		[Test]
		public void TheValidationsID_IsTheCachesID()
		{
			FactionTemplate faction = NewFaction("CacheId", NewKin("CacheIdKin"), FactionKind.NonRace);
			faction.AddToCache(faction.name);
			try
			{
				LogAssert.AreEqual(faction.ID, FactionRosterValidation.IdOf(faction));
			}
			finally
			{
				faction.RemoveFromCache();
				FactionTemplate.InvalidateStartingRaces();
				FactionRelations.Invalidate();
			}
		}

		// ── Roster rules ─────────────────────────────────────────────────────────

		[Test]
		public void AWellFormedRoster_HasNoProblems()
		{
			FactionKinTemplate men = NewKin("Men");
			FactionKinTemplate lawless = NewKin("Lawless");
			RaceTemplate human = NewRace("Human");
			FactionTemplate humans = NewFaction("Human", men, FactionKind.Race, human);
			FactionTemplate brigands = NewFaction("Brigands", lawless, FactionKind.NonRace);
			brigands.Bonds.Add(new FactionBond(men, -3000));
			humans.Bonds.Add(new FactionBond(brigands, -3000));
			brigands.Bonds.Add(new FactionBond(humans, -3000));

			List<string> problems = Validate(new[] { humans, brigands }, new[] { human });
			LogAssert.AreEqual(0, problems.Count, string.Join("\n", problems));
		}

		[Test]
		public void AHandMadeFactionLeftAsKindRace_IsReported()
		{
			// The Create menu's default: Kind Race, no race, no kin.
			FactionTemplate made = NewFaction("HandMade", null, FactionKind.Race);
			List<string> problems = Validate(new[] { made }, new RaceTemplate[0]);
			LogAssert.IsTrue(problems.Any(p => p.Contains("lists no race")), Joined("a race faction with no race", problems));
			LogAssert.IsTrue(problems.Any(p => p.Contains("no kin group")), Joined("a faction with no kin", problems));
		}

		[Test]
		public void ANonRaceFactionListingARace_IsReported()
		{
			RaceTemplate human = NewRace("Human");
			FactionKinTemplate lawless = NewKin("Lawless");
			FactionTemplate humans = NewFaction("Human", NewKin("Men"), FactionKind.Race, human);
			FactionTemplate brigands = NewFaction("Brigands", lawless, FactionKind.NonRace, human);
			List<string> problems = Validate(new[] { humans, brigands }, new[] { human });
			LogAssert.IsTrue(problems.Any(p => p.Contains("non-race faction but lists")), Joined("a banner starting a race", problems));
		}

		[Test]
		public void ADuplicatedRaceFaction_IsReported()
		{
			FactionKinTemplate men = NewKin("Men");
			RaceTemplate human = NewRace("Human");
			FactionTemplate humans = NewFaction("Human", men, FactionKind.Race, human);
			FactionTemplate copy = NewFaction("Human Copy", men, FactionKind.Race, human);

			List<string> problems = Validate(new[] { humans, copy }, new[] { human });
			LogAssert.IsTrue(problems.Any(p => p.Contains("is started by 2 factions")), Joined("two factions starting one race", problems));
			LogAssert.AreEqual(1, FactionRosterValidation.RaceClaimConflicts(copy, new[] { humans, copy }).Count,
				"the import guard's warning for the copy");
		}

		[Test]
		public void ARaceWithNoFaction_IsReported()
		{
			RaceTemplate human = NewRace("Human");
			RaceTemplate orc = NewRace("Orc");
			FactionTemplate humans = NewFaction("Human", NewKin("Men"), FactionKind.Race, human);
			List<string> problems = Validate(new[] { humans }, new[] { human, orc });
			LogAssert.AreEqual(1, problems.Count, Joined("only the orcs lack a faction", problems));
			LogAssert.IsTrue(problems[0].Contains(orc.name) && problems[0].Contains("has no race faction"), problems[0]);
		}

		[Test]
		public void NamesDifferingOnlyInCase_AreReported()
		{
			FactionKinTemplate lawless = NewKin("Lawless");
			FactionTemplate a = NewFaction("Brigands", lawless, FactionKind.NonRace);
			FactionTemplate b = NewFaction("brigands", lawless, FactionKind.NonRace);
			List<string> problems = Validate(new[] { a, b }, new RaceTemplate[0]);
			LogAssert.IsTrue(problems.Any(p => p.Contains("factions are named")), Joined("two factions of one name", problems));
		}

		[Test]
		public void OutOfRangeAffinityAndBondsWithNothing_AreReported()
		{
			FactionTemplate faction = NewFaction("Stray", NewKin("Lawless"), FactionKind.NonRace);
			faction.Affinity = new Vector3Int(0, 101, 0);
			faction.Bonds.Add(new FactionBond((FactionTemplate)null, 1000));
			faction.Bonds.Add(new FactionBond(faction, 1000));
			List<string> problems = Validate(new[] { faction }, new RaceTemplate[0]);
			LogAssert.IsTrue(problems.Any(p => p.Contains("outside affinity space")), Joined("affinity past 100", problems));
			LogAssert.IsTrue(problems.Any(p => p.Contains("names neither a faction nor a kin group")), Joined("a bond with nothing", problems));
			LogAssert.IsTrue(problems.Any(p => p.Contains("with the faction itself")), Joined("a bond with itself", problems));
		}

		[Test]
		public void BondsDeclaredOnBothSidesThatDisagree_AreReported()
		{
			FactionKinTemplate lawless = NewKin("Lawless");
			FactionTemplate a = NewFaction("Smugglers", lawless, FactionKind.NonRace);
			FactionTemplate b = NewFaction("Corsairs", lawless, FactionKind.NonRace);
			a.Bonds.Add(new FactionBond(b, 4000));
			b.Bonds.Add(new FactionBond(a, -2000));
			List<string> problems = Validate(new[] { a, b }, new RaceTemplate[0]);
			LogAssert.IsTrue(problems.Any(p => p.Contains("each declare a bond")), Joined("a relation that depends on who asks", problems));
		}

		// ── Helpers ──────────────────────────────────────────────────────────────

		private static List<string> Validate(FactionTemplate[] factions, RaceTemplate[] races)
		{
			return FactionRosterValidation.ValidateRoster(factions, races, null, false);
		}

		private static string Joined(string what, List<string> problems)
		{
			return $"{what} is reported; got:\n{string.Join("\n", problems)}";
		}

		private FactionKinTemplate NewKin(string name)
		{
			FactionKinTemplate kin = ScriptableObject.CreateInstance<FactionKinTemplate>();
			kin.name = "ValidationTest_" + name;
			created.Add(kin);
			return kin;
		}

		private RaceTemplate NewRace(string name)
		{
			RaceTemplate race = ScriptableObject.CreateInstance<RaceTemplate>();
			race.name = "ValidationTest_" + name + "Race";
			created.Add(race);
			return race;
		}

		private FactionTemplate NewFaction(string name, FactionKinTemplate kin, FactionKind kind, RaceTemplate race = null)
		{
			FactionTemplate faction = ScriptableObject.CreateInstance<FactionTemplate>();
			faction.name = "ValidationTest_" + name;
			faction.Kind = kind;
			faction.Kin = kin;
			faction.Bonds = new List<FactionBond>();
			faction.StartingRaces = race != null ? new List<RaceTemplate> { race } : new List<RaceTemplate>();
			created.Add(faction);
			return faction;
		}
	}
}
