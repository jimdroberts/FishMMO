#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>
	/// Checks the faction assets as they stand, however they were made (the roster builder, the Create menu, the Dashboard,
	/// a duplicate): everything a new faction needs to load and to take its place in the relation table. Returns a list of
	/// problems, empty when there are none; changes nothing.
	/// </summary>
	/// <remarks>
	/// <para>The checks:</para>
	/// <list type="bullet">
	/// <item>every faction is registered in Addressables as <see cref="FactionAddressables"/> says (else it never loads);</item>
	/// <item>no two factions share a name, nor an ID (the hash of type and name the template cache keys on), and no faction
	/// shares its ID with another cached template of any type;</item>
	/// <item>every race in the project has exactly one <see cref="FactionKind.Race"/> faction listing it, a race faction
	/// lists exactly one race, and a faction listing no race is <see cref="FactionKind.NonRace"/>;</item>
	/// <item>every faction has a kin group; affinity is inside -100..100 on each axis, dispositions and bond shifts are in
	/// their ranges;</item>
	/// <item>every bond, race and kin reference points at an asset that exists, no faction bonds with itself, and no pair
	/// declares two different bonds with each other (relations would depend on which side is asked).</item>
	/// </list>
	/// <para>
	/// From the Dashboard's Faction Groups page (<see cref="ValidateWithDialog"/>), or <see cref="Validate()"/> from a test. The rules alone, on objects that
	/// need not be assets, are <see cref="ValidateRoster"/>.
	/// </para>
	/// </remarks>
	public static class FactionRosterValidation
	{
		/// <summary>Where the two tools are, as the advice names them.</summary>
		public const string CheckTool = "Check on the Dashboard's " + FactionGroupsPage.PageName + " page";
		private const string BuildTool = "Build roster on the Dashboard's " + FactionGroupsPage.PageName + " page";

		/// <summary>The furthest an affinity axis goes either way.</summary>
		public const int AffinityLimit = 100;

		/// <summary>The furthest a bond's shift goes either way (the inspector's range).</summary>
		public const int ShiftLimit = 20000;

		/// <summary>The Dashboard's button: checks, and shows what it found.</summary>
		public static void ValidateWithDialog()
		{
			List<FactionTemplate> factions = LoadAll<FactionTemplate>();
			List<string> problems = Validate();
			if (problems.Count == 0)
			{
				string message = $"{factions.Count} factions checked: no problems.";
				Debug.Log("[Factions] " + message);
				EditorUtility.DisplayDialog("Validate Factions", message, "OK");
				return;
			}

			Debug.LogError($"[Factions] {problems.Count} faction problem(s):\n{string.Join("\n", problems)}");
			int unregistered = CountAddressableProblems(factions);
			string shown = string.Join("\n", problems.Take(25)) + (problems.Count > 25 ? $"\n... and {problems.Count - 25} more (see the Console)" : string.Empty);
			if (unregistered > 0)
			{
				if (EditorUtility.DisplayDialog("Validate Factions",
					$"{problems.Count} problem(s):\n\n{shown}\n\n{unregistered} faction(s) are not registered right in Addressables. " +
					"Register them now?", "Register", "Close"))
				{
					FactionAssetGuard.RegisterAll();
				}
				return;
			}
			EditorUtility.DisplayDialog("Validate Factions", $"{problems.Count} problem(s):\n\n{shown}", "OK");
		}

		/// <summary>Every problem with the project's faction assets (see the class remarks); empty when there are none.</summary>
		public static List<string> Validate()
		{
			List<FactionTemplate> factions = LoadAll<FactionTemplate>();
			List<FactionKinTemplate> kins = LoadAll<FactionKinTemplate>();
			List<RaceTemplate> races = LoadAll<RaceTemplate>();
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.SettingsExists ? AddressableAssetSettingsDefaultObject.Settings : null;

			var problems = new List<string>();
			if (factions.Count == 0)
			{
				problems.Add($"No faction assets found (run {BuildTool}).");
				return problems;
			}
			problems.AddRange(ValidateAddressables(factions, settings));
			problems.AddRange(ValidateIdsAgainstOtherTemplates(factions));
			problems.AddRange(ValidateRoster(factions, races, kins, true));
			return problems;
		}

		/// <summary>Every faction whose Addressables entry is missing or wrong (<see cref="FactionAddressables.Problem"/>).</summary>
		public static List<string> ValidateAddressables(IReadOnlyList<FactionTemplate> factions, AddressableAssetSettings settings)
		{
			var problems = new List<string>();
			if (settings == null)
			{
				problems.Add("Addressable Asset Settings not found: no faction can be checked or loaded.");
				return problems;
			}
			if (settings.FindGroup(FactionAddressables.GroupName) == null)
			{
				problems.Add($"Addressables group '{FactionAddressables.GroupName}' not found.");
			}
			foreach (FactionTemplate faction in factions)
			{
				if (faction == null)
				{
					continue;
				}
				string path = AssetDatabase.GetAssetPath(faction);
				string problem = FactionAddressables.Problem(settings, path);
				if (problem != null)
				{
					problems.Add($"Faction '{faction.name}' ({path}) {problem}.");
				}
			}
			return problems;
		}

		/// <summary>
		/// A faction sharing its ID with a cached template of another type: the registry of every template by ID keeps only
		/// one of them, so core code holding that ID may be handed the wrong object. Read from the asset database without
		/// loading the other templates.
		/// </summary>
		public static List<string> ValidateIdsAgainstOtherTemplates(IReadOnlyList<FactionTemplate> factions)
		{
			var problems = new List<string>();
			var factionIds = new Dictionary<int, FactionTemplate>();
			foreach (FactionTemplate faction in factions)
			{
				if (faction != null)
				{
					factionIds[IdOf(faction)] = faction;
				}
			}
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(CachedScriptableObject)))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
				if (type == null || !typeof(CachedScriptableObject).IsAssignableFrom(type) || typeof(FactionTemplate).IsAssignableFrom(type))
				{
					continue;
				}
				string name = FactionAddressables.NameOf(path);
				if (factionIds.TryGetValue(IdOf(type, name), out FactionTemplate faction))
				{
					problems.Add($"Faction '{faction.name}' and the {type.Name} '{name}' ({path}) share the ID {IdOf(type, name)}: " +
						"the template registry keeps only one. Rename the faction.");
				}
			}
			return problems;
		}

		/// <summary>
		/// The roster rules on the given objects (see the class remarks), without Addressables. With
		/// <paramref name="requireAssets"/> every faction, kin and race referenced must be a saved asset; tests pass false to
		/// check objects made in memory.
		/// </summary>
		/// <param name="factions">Every faction.</param>
		/// <param name="races">Every race that needs a faction.</param>
		/// <param name="kins">Kin groups to check besides those the factions reference; may be null.</param>
		/// <param name="requireAssets">Whether references must be saved assets.</param>
		public static List<string> ValidateRoster(IReadOnlyList<FactionTemplate> factions, IReadOnlyList<RaceTemplate> races,
			IReadOnlyList<FactionKinTemplate> kins, bool requireAssets)
		{
			var problems = new List<string>();
			var live = new List<FactionTemplate>(factions.Count);
			foreach (FactionTemplate faction in factions)
			{
				if (faction != null)
				{
					live.Add(faction);
				}
			}

			CheckNamesAndIds(live, problems);

			var allKins = new List<FactionKinTemplate>();
			var kinSet = new HashSet<FactionKinTemplate>();
			if (kins != null)
			{
				foreach (FactionKinTemplate kin in kins)
				{
					if (kin != null && kinSet.Add(kin))
					{
						allKins.Add(kin);
					}
				}
			}
			foreach (FactionTemplate faction in live)
			{
				CheckFaction(faction, requireAssets, problems);
				if (faction.Kin != null && kinSet.Add(faction.Kin))
				{
					allKins.Add(faction.Kin);
				}
			}
			foreach (FactionKinTemplate kin in allKins)
			{
				CheckKin(kin, requireAssets, problems);
			}
			CheckGroupIds(allKins, live, problems);

			CheckRaces(live, races, problems);
			CheckBondSymmetry(live, allKins, problems);
			return problems;
		}

		/// <summary>
		/// The races <paramref name="faction"/> starts that another of <paramref name="others"/> already starts, as problem
		/// lines (the import guard warns of these the moment a faction is made or duplicated).
		/// </summary>
		public static List<string> RaceClaimConflicts(FactionTemplate faction, IEnumerable<FactionTemplate> others)
		{
			var problems = new List<string>();
			if (faction == null || faction.Kind != FactionKind.Race || faction.StartingRaces == null)
			{
				return problems;
			}
			foreach (RaceTemplate race in faction.StartingRaces)
			{
				if (race == null)
				{
					continue;
				}
				foreach (FactionTemplate other in others)
				{
					if (other != null && !ReferenceEquals(other, faction) && other.Kind == FactionKind.Race
						&& other.StartingRaces != null && other.StartingRaces.Contains(race))
					{
						problems.Add($"Faction '{faction.name}' starts the race '{race.name}', which '{other.name}' already starts: " +
							"a race has exactly one faction. Change its race, or make it a non-race faction (Kind NonRace, no " +
							"Starting Races).");
					}
				}
			}
			return problems;
		}

		/// <summary>A cached template's ID, as the template cache works it out: a hash of its type's name and its asset name.</summary>
		public static int IdOf(Type type, string assetName)
		{
			return (type.Name + assetName).GetDeterministicHashCode();
		}

		/// <summary>The faction's ID (<see cref="IdOf(Type, string)"/>), whether or not it is in the cache.</summary>
		public static int IdOf(FactionTemplate faction)
		{
			return IdOf(faction.GetType(), faction.name);
		}

		/// <summary>Every asset of the type in the project, loaded.</summary>
		public static List<T> LoadAll<T>() where T : UnityEngine.Object
		{
			var assets = new List<T>();
			var seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (!seen.Add(path))
				{
					continue;
				}
				T asset = AssetDatabase.LoadAssetAtPath<T>(path);
				if (asset != null)
				{
					assets.Add(asset);
				}
			}
			return assets;
		}

		private static int CountAddressableProblems(IReadOnlyList<FactionTemplate> factions)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.SettingsExists ? AddressableAssetSettingsDefaultObject.Settings : null;
			if (settings == null)
			{
				return 0;
			}
			int count = 0;
			foreach (FactionTemplate faction in factions)
			{
				string path = AssetDatabase.GetAssetPath(faction);
				if (path.StartsWith(FactionAssetGuard.WatchedRoot, StringComparison.Ordinal)
					&& FactionAddressables.IsPathAllowed(path, out _)
					&& FactionAddressables.Problem(settings, path) != null)
				{
					++count;
				}
			}
			return count;
		}

		private static string Describe(UnityEngine.Object asset)
		{
			string path = AssetDatabase.GetAssetPath(asset);
			return string.IsNullOrEmpty(path) ? $"'{asset.name}'" : $"'{asset.name}' ({path})";
		}

		/// <summary>
		/// A character's number with a group is stored beside its standings with factions, under the group's ID, so the IDs of
		/// both must all differ; and a group's place travels in one byte.
		/// </summary>
		private static void CheckGroupIds(List<FactionKinTemplate> kins, List<FactionTemplate> factions, List<string> problems)
		{
			if (kins.Count > byte.MaxValue)
			{
				problems.Add($"{kins.Count} kin groups: at most {byte.MaxValue} can be sent.");
			}
			var byId = new Dictionary<int, UnityEngine.Object>();
			foreach (FactionTemplate faction in factions)
			{
				byId[IdOf(faction)] = faction;
			}
			foreach (FactionKinTemplate kin in kins)
			{
				int id = FactionKinTemplate.IdOf(kin.name);
				if (byId.TryGetValue(id, out UnityEngine.Object other) && !ReferenceEquals(other, kin))
				{
					problems.Add($"Kin group {Describe(kin)} shares the ID {id} with {Describe(other)}: a character's number with one " +
						"would be saved over the other's. Rename one.");
				}
				byId[id] = kin;
			}
		}

		private static void CheckNamesAndIds(List<FactionTemplate> factions, List<string> problems)
		{
			foreach (IGrouping<string, FactionTemplate> same in factions.GroupBy(f => f.name, StringComparer.OrdinalIgnoreCase))
			{
				if (same.Count() > 1)
				{
					problems.Add($"{same.Count()} factions are named '{same.Key}' ({string.Join(", ", same.Select(Describe))}): a " +
						"faction's ID and address come from its name, so names must differ (and not only in case).");
				}
			}
			var byId = new Dictionary<int, FactionTemplate>();
			foreach (FactionTemplate faction in factions)
			{
				int id = IdOf(faction);
				if (id == 0)
				{
					problems.Add($"Faction {Describe(faction)} hashes to ID 0, which the template registry ignores: rename it.");
				}
				if (byId.TryGetValue(id, out FactionTemplate other))
				{
					// Same name is reported above; this is two different names on one hash.
					if (!string.Equals(other.name, faction.name, StringComparison.Ordinal))
					{
						problems.Add($"Factions {Describe(other)} and {Describe(faction)} share the ID {id} (a hash collision): " +
							"only one would load. Rename one.");
					}
				}
				else
				{
					byId[id] = faction;
				}
			}
		}

		private static void CheckFaction(FactionTemplate faction, bool requireAssets, List<string> problems)
		{
			string who = $"Faction {Describe(faction)}";
			if (!Enum.IsDefined(typeof(FactionKind), faction.Kind))
			{
				problems.Add($"{who} has an unknown Kind ({(int)faction.Kind}).");
			}

			var serialized = new SerializedObject(faction);

			// Kin.
			SerializedProperty kin = serialized.FindProperty(nameof(FactionTemplate.Kin));
			if (IsMissing(kin))
			{
				problems.Add($"{who} points at a kin group that no longer exists.");
			}
			else if (faction.Kin == null)
			{
				problems.Add($"{who} has no kin group: its colour, heading and family bonds come from one.");
			}
			else if (requireAssets && !AssetDatabase.Contains(faction.Kin))
			{
				problems.Add($"{who}'s kin '{faction.Kin.name}' is not a saved asset.");
			}

			// Affinity and disposition.
			Vector3Int a = faction.Affinity;
			if (Math.Abs(a.x) > AffinityLimit || Math.Abs(a.y) > AffinityLimit || Math.Abs(a.z) > AffinityLimit)
			{
				problems.Add($"{who} sits outside affinity space at {a} (each axis -{AffinityLimit}..{AffinityLimit}).");
			}
			if (faction.Disposition < FactionTemplate.Minimum || faction.Disposition > FactionTemplate.Maximum)
			{
				problems.Add($"{who} has a disposition of {faction.Disposition}, outside {FactionTemplate.Minimum}..{FactionTemplate.Maximum}.");
			}

			// Races: a race faction lists exactly one, a non-race faction none.
			int listed = 0;
			SerializedProperty races = serialized.FindProperty(nameof(FactionTemplate.StartingRaces));
			if (races != null && races.isArray)
			{
				for (int i = 0; i < races.arraySize; ++i)
				{
					SerializedProperty race = races.GetArrayElementAtIndex(i);
					if (IsMissing(race))
					{
						problems.Add($"{who} lists a race that no longer exists (Starting Races {i}).");
					}
					else if (race.objectReferenceValue != null)
					{
						++listed;
						if (requireAssets && !AssetDatabase.Contains(race.objectReferenceValue))
						{
							problems.Add($"{who} lists the race '{race.objectReferenceValue.name}', which is not a saved asset.");
						}
					}
				}
			}
			if (faction.Kind == FactionKind.Race && listed == 0)
			{
				problems.Add($"{who} is a race faction (Kind Race) but lists no race. A banner of no one race is Kind NonRace; a " +
					"race's own faction lists its race.");
			}
			else if (faction.Kind == FactionKind.Race && listed > 1)
			{
				problems.Add($"{who} lists {listed} races: a race faction lists exactly one.");
			}
			else if (faction.Kind == FactionKind.NonRace && listed > 0)
			{
				problems.Add($"{who} is a non-race faction but lists {listed} race(s): members of a race start with their race's " +
					"own faction, so clear Starting Races (or make it Kind Race).");
			}

			// Bonds.
			SerializedProperty bonds = serialized.FindProperty(nameof(FactionTemplate.Bonds));
			if (bonds != null && bonds.isArray)
			{
				for (int i = 0; i < bonds.arraySize; ++i)
				{
					SerializedProperty bond = bonds.GetArrayElementAtIndex(i);
					SerializedProperty target = bond.FindPropertyRelative(nameof(FactionBond.Faction));
					SerializedProperty targetKin = bond.FindPropertyRelative(nameof(FactionBond.Kin));
					SerializedProperty shift = bond.FindPropertyRelative(nameof(FactionBond.Shift));
					string where = $"{who} bond {i}";
					bool missing = false;
					if (IsMissing(target))
					{
						problems.Add($"{where} points at a faction that no longer exists.");
						missing = true;
					}
					if (IsMissing(targetKin))
					{
						problems.Add($"{where} points at a kin group that no longer exists.");
						missing = true;
					}
					UnityEngine.Object bondFaction = target?.objectReferenceValue;
					UnityEngine.Object bondKin = targetKin?.objectReferenceValue;
					if (!missing && bondFaction == null && bondKin == null)
					{
						problems.Add($"{where} names neither a faction nor a kin group.");
					}
					if (bondFaction != null && bondKin != null)
					{
						problems.Add($"{where} names both a faction and a kin group; the kin group is ignored. Split it in two.");
					}
					if (bondFaction != null && ReferenceEquals(bondFaction, faction))
					{
						problems.Add($"{where} is with the faction itself.");
					}
					if (requireAssets && ((bondFaction != null && !AssetDatabase.Contains(bondFaction)) || (bondKin != null && !AssetDatabase.Contains(bondKin))))
					{
						problems.Add($"{where} points at an object that is not a saved asset.");
					}
					if (shift != null && Math.Abs(shift.intValue) > ShiftLimit)
					{
						problems.Add($"{where} shifts by {shift.intValue}, outside -{ShiftLimit}..{ShiftLimit}.");
					}
				}
			}
		}

		private static void CheckKin(FactionKinTemplate kin, bool requireAssets, List<string> problems)
		{
			string who = $"Kin group {Describe(kin)}";
			Vector3Int c = kin.Centre;
			if (Math.Abs(c.x) > AffinityLimit || Math.Abs(c.y) > AffinityLimit || Math.Abs(c.z) > AffinityLimit)
			{
				problems.Add($"{who} is centred outside affinity space at {c}.");
			}
			if (kin.Disposition < FactionTemplate.Minimum || kin.Disposition > FactionTemplate.Maximum)
			{
				problems.Add($"{who} has a disposition of {kin.Disposition}, outside {FactionTemplate.Minimum}..{FactionTemplate.Maximum}.");
			}
			var serialized = new SerializedObject(kin);
			SerializedProperty bonds = serialized.FindProperty(nameof(FactionKinTemplate.Bonds));
			if (bonds == null || !bonds.isArray)
			{
				return;
			}
			for (int i = 0; i < bonds.arraySize; ++i)
			{
				SerializedProperty bond = bonds.GetArrayElementAtIndex(i);
				SerializedProperty target = bond.FindPropertyRelative(nameof(FactionKinBond.Kin));
				SerializedProperty shift = bond.FindPropertyRelative(nameof(FactionKinBond.Shift));
				string where = $"{who} bond {i}";
				if (IsMissing(target))
				{
					problems.Add($"{where} points at a kin group that no longer exists.");
				}
				else if (target == null || target.objectReferenceValue == null)
				{
					problems.Add($"{where} names no kin group.");
				}
				else if (ReferenceEquals(target.objectReferenceValue, kin))
				{
					problems.Add($"{where} is with the kin group itself (kin bonds apply between different kin only).");
				}
				else if (requireAssets && !AssetDatabase.Contains(target.objectReferenceValue))
				{
					problems.Add($"{where} points at a kin group that is not a saved asset.");
				}
				if (shift != null && Math.Abs(shift.intValue) > ShiftLimit)
				{
					problems.Add($"{where} shifts by {shift.intValue}, outside -{ShiftLimit}..{ShiftLimit}.");
				}
			}
		}

		private static void CheckRaces(List<FactionTemplate> factions, IReadOnlyList<RaceTemplate> races, List<string> problems)
		{
			if (races == null)
			{
				return;
			}
			var byRace = new Dictionary<RaceTemplate, List<FactionTemplate>>();
			foreach (FactionTemplate faction in factions)
			{
				if (faction.Kind != FactionKind.Race || faction.StartingRaces == null)
				{
					continue;
				}
				foreach (RaceTemplate race in faction.StartingRaces.Distinct())
				{
					if (race == null)
					{
						continue;
					}
					if (!byRace.TryGetValue(race, out List<FactionTemplate> owners))
					{
						byRace[race] = owners = new List<FactionTemplate>(1);
					}
					owners.Add(faction);
				}
			}
			foreach (RaceTemplate race in races)
			{
				if (race == null)
				{
					continue;
				}
				int count = byRace.TryGetValue(race, out List<FactionTemplate> owners) ? owners.Count : 0;
				if (count == 0)
				{
					problems.Add($"Race {Describe(race)} has no race faction, so its members start with no standings: add it to " +
						$"a kin in FactionRosterBuilder.Kins and run {BuildTool}.");
				}
				else if (count > 1)
				{
					problems.Add($"Race {Describe(race)} is started by {count} factions ({string.Join(", ", owners.Select(f => f.name))}): " +
						"a race has exactly one faction, and which one wins would depend on load order.");
				}
			}
		}

		/// <summary>
		/// Either side may declare a bond, and the first side asked wins: two different shifts declared on both sides make a
		/// relation depend on the order the pair is asked in.
		/// </summary>
		private static void CheckBondSymmetry(List<FactionTemplate> factions, List<FactionKinTemplate> kins, List<string> problems)
		{
			for (int i = 0; i < kins.Count; ++i)
			{
				for (int j = i + 1; j < kins.Count; ++j)
				{
					int ab = FactionRelations.KinBond(kins[i], kins[j]);
					int ba = FactionRelations.KinBond(kins[j], kins[i]);
					if (ab != ba)
					{
						problems.Add($"Kin groups '{kins[i].name}' and '{kins[j].name}' each declare a bond with the other " +
							$"({ab} and {ba}): keep one, or make them equal.");
					}
				}
			}
			for (int i = 0; i < factions.Count; ++i)
			{
				bool iBonds = factions[i].Bonds != null && factions[i].Bonds.Count > 0;
				for (int j = i + 1; j < factions.Count; ++j)
				{
					if (!iBonds && (factions[j].Bonds == null || factions[j].Bonds.Count == 0))
					{
						continue;
					}
					int ab = FactionRelations.FactionBond(factions[i], factions[j]);
					int ba = FactionRelations.FactionBond(factions[j], factions[i]);
					if (ab != ba)
					{
						problems.Add($"Factions '{factions[i].name}' and '{factions[j].name}' each declare a bond covering the " +
							$"other ({ab} and {ba}, directly or through a kin): keep one, or make them equal.");
					}
				}
			}
		}

		/// <summary>An object reference that names an object which no longer exists (shown as "Missing" in the inspector).</summary>
		private static bool IsMissing(SerializedProperty property)
		{
			return property != null
				&& property.propertyType == SerializedPropertyType.ObjectReference
				&& property.objectReferenceValue == null
				&& property.objectReferenceEntityIdValue != EntityId.None;
		}
	}
}
#endif
