using System.Collections.Generic;
using System.IO;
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
	/// The faction roster (<see cref="FactionRosterBuilder"/>): every race in one faction, and the built assets and matrix
	/// still saying what the tables say.
	/// </summary>
	/// <remarks>
	/// Only three of the races started in any faction, and an NPC of any other race was one side with nobody: an
	/// aggressive pack of them fought itself, and the NPC-versus-NPC rules had nothing to go on.
	/// </remarks>
	public class FactionRosterTests
	{
		private static FactionRosterBuilder.FactionSpec Spec(string name) =>
			FactionRosterBuilder.Factions.First(f => f.Name == name);

		private static FactionAllianceLevel Between(string a, string b) =>
			FactionRosterBuilder.RelationBetween(Spec(a), Spec(b));

		[Test]
		public void EveryRaceIsInExactlyOneFaction()
		{
			var errors = new List<string>();
			Dictionary<string, RaceTemplate> races = FactionRosterBuilder.LoadRaces(errors);
			errors.AddRange(FactionRosterBuilder.Validate(races));
			LogAssert.IsTrue(races.Count > 200, $"the race assets were found ({races.Count})");
			LogAssert.AreEqual(0, errors.Count, string.Join("\n", errors));
		}

		[Test]
		public void TheBuiltAssetsSayWhatTheTablesSay()
		{
			var owner = new Dictionary<RaceTemplate, string>();
			foreach (FactionRosterBuilder.FactionSpec spec in FactionRosterBuilder.Factions)
			{
				var faction = AssetDatabase.LoadAssetAtPath<FactionTemplate>($"{FactionRosterBuilder.TemplateFolder}/{spec.Name}.asset");
				LogAssert.IsNotNull(faction, $"'{spec.Name}' has been built (run FishMMO/Factions/Build Faction Roster)");
				LogAssert.AreEqual(spec.Alignment, faction.Alignment, $"'{spec.Name}' has its alignment");
				var built = new HashSet<string>(faction.StartingRaces.Where(r => r != null).Select(r => r.name));
				LogAssert.IsTrue(built.SetEquals(spec.Races), $"'{spec.Name}' starts the races its table lists");
				foreach (RaceTemplate race in faction.StartingRaces)
				{
					LogAssert.IsFalse(owner.ContainsKey(race), $"'{race.name}' starts in one faction only");
					owner[race] = spec.Name;
				}
				LogAssert.IsTrue(faction.DefaultAllied.Contains(faction), $"'{spec.Name}' is its own ally");
			}
		}

		[Test]
		public void TheMatrixIsTheTablesAndEveryFactionsDefaultsFollowIt()
		{
			var matrix = AssetDatabase.LoadAssetAtPath<FactionMatrixTemplate>(FactionRosterBuilder.MatrixPath);
			FactionRosterBuilder.FactionSpec[] specs = FactionRosterBuilder.Factions;
			int n = specs.Length;
			LogAssert.AreEqual(n, matrix.Factions.Count, "the matrix holds every faction");
			for (int y = 0; y < n; ++y)
			{
				LogAssert.AreEqual(specs[y].Name, matrix.Factions[y].name, "in table order");
				for (int x = 0; x < n; ++x)
				{
					FactionAllianceLevel level = matrix.Matrix.AllianceLevels[x + y * n];
					FactionAllianceLevel expected = x == y ? FactionAllianceLevel.Ally : FactionRosterBuilder.RelationBetween(specs[x], specs[y]);
					LogAssert.AreEqual(expected, level, $"{specs[x].Name} / {specs[y].Name}");
					LogAssert.AreEqual(level, matrix.Matrix.AllianceLevels[y + x * n], "the matrix is symmetric");

					FactionTemplate a = matrix.Factions[x];
					FactionTemplate b = matrix.Factions[y];
					FactionTemplate.FactionHashSet set = level == FactionAllianceLevel.Ally ? a.DefaultAllied
						: level == FactionAllianceLevel.Enemy ? a.DefaultHostile : a.DefaultNeutral;
					LogAssert.IsTrue(set.Contains(b), $"{a.name}'s defaults file {b.name} as {level}");
				}
			}
		}

		/// <summary>Alignment is the start; lore sets the pairs that matter.</summary>
		[Test]
		public void RelationsFollowAlignmentAndLore()
		{
			// Good and evil are enemies.
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between("Kingdom of Men", "Orc Horde"));
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between("Celestial Host", "Infernal Pact"));
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between("Highborn Nations", "Underdark Dominion"));
			// Named alliances, good and evil.
			LogAssert.AreEqual(FactionAllianceLevel.Ally, Between("Kingdom of Men", "Highborn Nations"));
			LogAssert.AreEqual(FactionAllianceLevel.Ally, Between("Highborn Nations", "Fey Courts"));
			LogAssert.AreEqual(FactionAllianceLevel.Ally, Between("Orc Horde", "Chaos Warbands"));
			// Named enmities, neutral factions included.
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between("Fey Courts", "Unseelie Court"));
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between("Dragonflights", "Giant Kin"));
			LogAssert.AreEqual(FactionAllianceLevel.Enemy, Between("Underdark Dominion", "Aberrant Deep"));
			// Otherwise neutral: evil with evil, neutral with anyone.
			LogAssert.AreEqual(FactionAllianceLevel.Neutral, Between("Orc Horde", "Undead Legion"));
			LogAssert.AreEqual(FactionAllianceLevel.Neutral, Between("Wild Beasts", "Kingdom of Men"));
			// Sanctuary is neutral to all.
			foreach (FactionRosterBuilder.FactionSpec spec in FactionRosterBuilder.Factions)
			{
				if (spec.Name != FactionRosterBuilder.NeutralToAll)
				{
					LogAssert.AreEqual(FactionAllianceLevel.Neutral, Between(FactionRosterBuilder.NeutralToAll, spec.Name),
						$"Sanctuary and {spec.Name}");
				}
			}
		}

		[Test]
		public void EveryFactionIsLoadedWithTheOtherTemplates()
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			LogAssert.IsNotNull(settings, "Addressables settings");
			foreach (FactionRosterBuilder.FactionSpec spec in FactionRosterBuilder.Factions)
			{
				string guid = AssetDatabase.AssetPathToGUID($"{FactionRosterBuilder.TemplateFolder}/{spec.Name}.asset");
				AddressableAssetEntry entry = settings.FindAssetEntry(guid);
				LogAssert.IsNotNull(entry, $"'{spec.Name}' is addressable");
				LogAssert.AreEqual(Constants.SharedStaticLabel, entry.parentGroup.Name, $"'{spec.Name}' is in the static group");
				LogAssert.IsTrue(entry.labels.Contains(Constants.SharedStaticLabel), $"'{spec.Name}' carries the static label");
			}
		}

		/// <summary>
		/// A character carries the standings it was created with; factions added since must be filled in at load, or an
		/// NPC of a new enemy faction sees the player as its enemy while the player sees it as neutral.
		/// </summary>
		[Test]
		public void LoadFillsInStandingsForFactionsAddedSinceCreation()
		{
			string persistence = ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Modules/Factions/Server/FactionPersistence.cs"));
			int restore = persistence.IndexOf("fac.MarkPersisted(faction.Version);", System.StringComparison.Ordinal);
			int fill = persistence.IndexOf("controller.FillMissingStartingStandings();", System.StringComparison.Ordinal);
			LogAssert.IsTrue(restore > 0 && fill > restore, "the stored standings are restored first, then the missing ones filled");

			string controller = ProjectFiles.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
				"Assets/FishMMO/Modules/Factions/Runtime/FactionController.cs"));
			int method = controller.IndexOf("public int FillMissingStartingStandings()", System.StringComparison.Ordinal);
			string body = controller.Substring(method, controller.IndexOf("Seeds an NPC's derived roster", method, System.StringComparison.Ordinal) - method);
			LogAssert.IsTrue(body.Contains("!factions.ContainsKey(faction.ID) && ApplyFactionValue(faction.ID, value)"),
				"only missing standings are added, through the restore path (nothing marked for saving)");
			LogAssert.IsFalse(body.Contains("MarkChanged"), "an untouched default is not written to the database");
		}
	}
}
