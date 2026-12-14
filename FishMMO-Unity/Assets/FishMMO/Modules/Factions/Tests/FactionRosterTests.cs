using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using FishMMO.Shared;
using LogAssert = FishMMO.UnitTests.Harness.LogAssert;

namespace FishMMO.UnitTests
{
	/// <summary>
	/// The built faction roster (<c>FactionRosterBuilder</c>), read from the assets: a faction per race, the non-race
	/// banners, a kin for every faction, and relations that still say what the lore says.
	/// </summary>
	/// <remarks>
	/// Relations are worked out with <see cref="FactionRelations.Compute"/> on the loaded assets, so nothing here touches the
	/// template cache. The rules themselves are pinned on synthetic templates in <see cref="FactionRelationsTests"/>.
	/// </remarks>
	public class FactionRosterTests
	{
		private const string TemplateFolder = "Assets/FishMMO/Modules/Factions/Templates";
		private const string RaceFolder = TemplateFolder + "/Races";
		private const string NonRaceFolder = TemplateFolder + "/NonRace";
		private const string KinFolder = TemplateFolder + "/Kin";
		private const string LawlessKin = "Lawless";

		private static readonly string[] NonRaceFactions =
		{
			"Brigands", "Corsairs", "Smugglers' Ring", "Cults", "Thieves' Guild", "Slavers",
			"Assassins' Order", "Free Companies", "Witch Covens", "Reavers", "Poachers", "Grave Robbers",
		};

		private static List<T> LoadAll<T>(params string[] folders) where T : UnityEngine.Object
		{
			var assets = new List<T>();
			foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, folders))
			{
				T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
				if (asset != null)
				{
					assets.Add(asset);
				}
			}
			return assets;
		}

		private static List<FactionTemplate> AllFactions() => LoadAll<FactionTemplate>(TemplateFolder);

		private static FactionTemplate RaceFaction(string race) => Load<FactionTemplate>($"{RaceFolder}/{race}.asset");

		private static FactionTemplate NonRaceFaction(string name) => Load<FactionTemplate>($"{NonRaceFolder}/{name}.asset");

		private static FactionKinTemplate Kin(string name) => Load<FactionKinTemplate>($"{KinFolder}/{name}.asset");

		private static T Load<T>(string path) where T : UnityEngine.Object
		{
			T asset = AssetDatabase.LoadAssetAtPath<T>(path);
			LogAssert.IsNotNull(asset, $"{path} has been built (run the faction roster builder)");
			return asset;
		}

		private static FactionAllianceLevel Between(FactionTemplate a, FactionTemplate b) =>
			FactionRelations.LevelForScore(FactionRelations.Compute(a, b));

		// ── The roster ───────────────────────────────────────────────────────────

		[Test]
		public void EveryRaceHasExactlyOneRaceFaction_WhichListsOnlyThatRace()
		{
			List<RaceTemplate> races = LoadAll<RaceTemplate>("Assets");
			LogAssert.IsTrue(races.Count > 200, $"the race assets were found ({races.Count})");
			List<FactionTemplate> factions = AllFactions();

			var errors = new List<string>();
			var byRace = new Dictionary<RaceTemplate, List<FactionTemplate>>();
			foreach (FactionTemplate faction in factions)
			{
				if (faction.Kind != FactionKind.Race)
				{
					if (faction.StartingRaces != null && faction.StartingRaces.Any(r => r != null))
					{
						errors.Add($"non-race faction '{faction.name}' starts a race");
					}
					continue;
				}
				List<RaceTemplate> listed = faction.StartingRaces?.Where(r => r != null).ToList() ?? new List<RaceTemplate>();
				if (listed.Count != 1)
				{
					errors.Add($"race faction '{faction.name}' lists {listed.Count} races, not one");
					continue;
				}
				if (!byRace.TryGetValue(listed[0], out List<FactionTemplate> owners))
				{
					byRace[listed[0]] = owners = new List<FactionTemplate>();
				}
				owners.Add(faction);
			}
			foreach (RaceTemplate race in races)
			{
				int count = byRace.TryGetValue(race, out List<FactionTemplate> owners) ? owners.Count : 0;
				if (count != 1)
				{
					errors.Add($"race '{race.name}' has {count} race factions" +
						(count > 1 ? $" ({string.Join(", ", owners.Select(f => f.name))})" : string.Empty));
					continue;
				}
				string path = AssetDatabase.GetAssetPath(owners[0]);
				if (path != $"{RaceFolder}/{race.name}.asset")
				{
					errors.Add($"race '{race.name}''s faction is at {path}");
				}
			}
			LogAssert.AreEqual(0, errors.Count, string.Join("\n", errors));
		}

		[Test]
		public void EveryFactionHasAKin_AndSitsInsideAffinitySpace()
		{
			var errors = new List<string>();
			List<FactionTemplate> factions = AllFactions();
			LogAssert.IsTrue(factions.Count > 200, $"the faction assets were found ({factions.Count})");
			foreach (FactionTemplate faction in factions)
			{
				if (faction.Kin == null)
				{
					errors.Add($"'{faction.name}' has no kin");
				}
				else if (!AssetDatabase.GetAssetPath(faction.Kin).StartsWith(KinFolder + "/", System.StringComparison.Ordinal))
				{
					errors.Add($"'{faction.name}''s kin '{faction.Kin.name}' is not in {KinFolder}");
				}
				UnityEngine.Vector3Int a = faction.Affinity;
				if (System.Math.Abs(a.x) > 100 || System.Math.Abs(a.y) > 100 || System.Math.Abs(a.z) > 100)
				{
					errors.Add($"'{faction.name}' sits outside affinity space at {a}");
				}
				if (faction.Bonds != null && faction.Bonds.Any(b => b.Faction == null && b.Kin == null))
				{
					errors.Add($"'{faction.name}' has a bond with nothing");
				}
			}
			LogAssert.AreEqual(0, errors.Count, string.Join("\n", errors));
		}

		[Test]
		public void TheNonRaceFactionsExist_AndAreTheLawless()
		{
			FactionKinTemplate lawless = Kin(LawlessKin);
			LogAssert.IsTrue(lawless.Disposition < 0, "the lawless are ill-disposed to everyone else");
			foreach (string name in NonRaceFactions)
			{
				FactionTemplate faction = NonRaceFaction(name);
				LogAssert.AreEqual(FactionKind.NonRace, faction.Kind, $"'{name}' is a non-race faction");
				LogAssert.AreSame(lawless, faction.Kin, $"'{name}' is of the {LawlessKin} kin");
				LogAssert.IsTrue(faction.StartingRaces == null || faction.StartingRaces.All(r => r == null), $"'{name}' starts no race");
			}
			int nonRace = AllFactions().Count(f => f.Kind == FactionKind.NonRace);
			LogAssert.AreEqual(NonRaceFactions.Length, nonRace, "and they are all the non-race factions");
		}

		/// <summary>
		/// Every peer works the table out for itself, so it must not depend on which side asks: a bond declared on both
		/// sides with different shifts would make the score depend on the order the two were passed in.
		/// </summary>
		[Test]
		public void TheBuiltRelationsAreSymmetric()
		{
			List<FactionTemplate> factions = AllFactions();
			var errors = new List<string>();
			for (int i = 0; i < factions.Count; ++i)
			{
				for (int j = i + 1; j < factions.Count; ++j)
				{
					int ab = FactionRelations.Compute(factions[i], factions[j]);
					int ba = FactionRelations.Compute(factions[j], factions[i]);
					if (ab != ba && errors.Count < 50)
					{
						errors.Add($"{factions[i].name} / {factions[j].name}: {ab} vs {ba}");
					}
				}
			}
			LogAssert.AreEqual(0, errors.Count, string.Join("\n", errors));
		}

		[Test]
		public void EveryFactionIsLoadedWithTheOtherTemplates()
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			LogAssert.IsNotNull(settings, "Addressables settings");
			foreach (FactionTemplate faction in AllFactions())
			{
				string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(faction));
				AddressableAssetEntry entry = settings.FindAssetEntry(guid);
				LogAssert.IsNotNull(entry, $"'{faction.name}' is addressable");
				LogAssert.AreEqual(Constants.SharedStaticLabel, entry.parentGroup.Name, $"'{faction.name}' is in the static group");
				LogAssert.IsTrue(entry.labels.Contains(Constants.SharedStaticLabel), $"'{faction.name}' carries the static label");
			}
		}

		// ── The lore ─────────────────────────────────────────────────────────────

		[Test]
		public void MenAndOrcsAreEnemies()
		{
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between(RaceFaction("Human"), RaceFaction("Orc")));
		}

		[Test]
		public void ElvesAndWoodElvesAreAllies()
		{
			LogAssert.AreEqual(FactionAllianceLevel.Ally, Between(RaceFaction("Elf"), RaceFaction("Wood Elf")));
		}

		[Test]
		public void BrigandsAreHostileToMen()
		{
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between(NonRaceFaction("Brigands"), RaceFaction("Human")));
		}

		[Test]
		public void TheFeyCourtsAndTheUnseelieAreEnemies()
		{
			FactionKinTemplate fey = Kin("Fey Courts");
			FactionKinTemplate unseelie = Kin("Unseelie Court");
			List<FactionTemplate> factions = AllFactions();
			List<FactionTemplate> seelieSide = factions.Where(f => f.Kin == fey).ToList();
			List<FactionTemplate> unseelieSide = factions.Where(f => f.Kin == unseelie).ToList();
			LogAssert.IsTrue(seelieSide.Count > 0 && unseelieSide.Count > 0, "both courts have members");

			var errors = new List<string>();
			foreach (FactionTemplate a in seelieSide)
			{
				foreach (FactionTemplate b in unseelieSide)
				{
					FactionAllianceLevel level = Between(a, b);
					if (level != FactionAllianceLevel.Enemy)
					{
						errors.Add($"{a.name} / {b.name}: {level} ({FactionRelations.Compute(a, b)})");
					}
				}
			}
			LogAssert.AreEqual(0, errors.Count, string.Join("\n", errors));
		}

		[Test]
		public void TheSanctuaryIsNeutralToEveryone()
		{
			FactionKinTemplate sanctuary = Kin("Sanctuary");
			LogAssert.IsTrue(sanctuary.NeutralToOthers, "the Sanctuary keeps no quarrels and no friendships");
			List<FactionTemplate> factions = AllFactions();
			List<FactionTemplate> members = factions.Where(f => f.Kin == sanctuary).ToList();
			LogAssert.IsTrue(members.Count > 0, "the Sanctuary has members");

			var errors = new List<string>();
			foreach (FactionTemplate member in members)
			{
				foreach (FactionTemplate other in factions)
				{
					if (other.Kin != sanctuary && Between(member, other) != FactionAllianceLevel.Neutral)
					{
						errors.Add($"{member.name} / {other.name}: {Between(member, other)}");
					}
				}
			}
			LogAssert.AreEqual(0, errors.Count, string.Join("\n", errors.Take(50)));
		}
	}
}
