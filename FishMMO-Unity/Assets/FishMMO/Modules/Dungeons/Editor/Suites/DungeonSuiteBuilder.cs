#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using FishMMO.Shared.Biomes;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Writes the suites' assets and answers what a biome's suite is.</summary>
	[InitializeOnLoad]
	public static class DungeonSuiteBuilder
	{
		public const string Folder = "Assets/FishMMO/Modules/Dungeons/Templates/Suites";

		static DungeonSuiteBuilder()
		{
			// A biome nobody has given kits by hand takes its suite's.
			BiomeBuildings.SuiteKits = KitsOf;
		}

		public static string PathOf(string biome) => Folder + "/" + biome + ".asset";

		/// <summary>The biome's suite asset, or null while it has none.</summary>
		public static DungeonSuite Load(string biome) => AssetDatabase.LoadAssetAtPath<DungeonSuite>(PathOf(biome));

		/// <summary>
		/// The kits of a biome's suite as the biome lists them: the asset's, with whatever was changed by hand, and the lists' own
		/// before there is one. Null for a biome without a suite.
		/// </summary>
		public static IReadOnlyList<BiomeDungeonKit> KitsOf(string biome)
		{
			DungeonSuite asset = Load(biome);
			List<SuiteKit> kits = asset != null ? asset.Kits : BiomeSuites.Find(biome)?.Kits();
			return kits == null ? null : BiomeKits(kits);
		}

		public static List<BiomeDungeonKit> BiomeKits(List<SuiteKit> kits)
		{
			var made = new List<BiomeDungeonKit>();
			foreach (SuiteKit kit in kits)
			{
				if (kit != null)
				{
					made.Add(new BiomeDungeonKit(kit.Kit, kit.Weight, (BiomeKitPlace)(byte)kit.Where, kit.Share));
				}
			}
			return made;
		}

		/// <summary>Writes every suite. What was edited by hand stays (see <see cref="DungeonSuiteWriter"/>).</summary>
		/// <param name="report">One line for each suite made, changed or left; may be null.</param>
		public static int Build(List<string> report = null)
		{
			EnsureFolder(Folder);
			int wrote = 0;
			var kept = new List<string>();
			var assets = new List<DungeonSuite>();
			foreach (BiomeSuite suite in BiomeSuites.All)
			{
				DungeonSuite asset = Load(suite.Biome);
				bool made = asset == null;
				if (made)
				{
					asset = ScriptableObject.CreateInstance<DungeonSuite>();
				}
				bool changed = DungeonSuiteWriter.Write(suite, asset, kept);
				if (made)
				{
					AssetDatabase.CreateAsset(asset, PathOf(suite.Biome));
				}
				else if (changed)
				{
					EditorUtility.SetDirty(asset);
				}
				if (made || changed)
				{
					wrote++;
					report?.Add($"{suite.Biome}: {(made ? "made" : "brought up to date")}.");
				}
				assets.Add(asset);
			}
			foreach (string line in kept)
			{
				report?.Add($"{line}; left as it is.");
			}
			Register(assets, report);
			DungeonRoomSets.Register();
			AssetDatabase.SaveAssets();
			return wrote;
		}

		/// <summary>
		/// Gives each suite the address it is asked for by. The entry goes where shared assets go, but without the label that
		/// loads them all at the start: a suite is read by who needs it.
		/// </summary>
		private static void Register(List<DungeonSuite> assets, List<string> report)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.SettingsExists ? AddressableAssetSettingsDefaultObject.Settings : null;
			AddressableAssetGroup group = settings != null ? settings.FindGroup(GroupName) ?? settings.DefaultGroup : null;
			if (group == null)
			{
				report?.Add("There are no Addressables settings, so no suite has an address yet.");
				return;
			}
			bool any = false;
			foreach (DungeonSuite asset in assets)
			{
				string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
				AddressableAssetEntry entry = settings.FindAssetEntry(guid);
				if (entry != null && string.Equals(entry.address, asset.Address, StringComparison.Ordinal))
				{
					continue;
				}
				entry ??= settings.CreateOrMoveEntry(guid, group, false, false);
				entry?.SetAddress(asset.Address, false);
				any = true;
			}
			if (any)
			{
				settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true, true);
			}
		}

		private const string GroupName = "Shared_Dynamic";

		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			int slash = folder.LastIndexOf('/');
			EnsureFolder(folder.Substring(0, slash));
			AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
		}
	}
}
#endif
