using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>
	/// Saves a building for the game: a layout, a few kilobytes that name the kits and list the pieces, and a prefab that
	/// stands it up. No mesh is saved. It also keeps the plot structure players would build it from.
	/// </summary>
	public static class StructureBaker
	{
		/// <summary>What a bake left behind.</summary>
		public sealed class Result
		{
			public GameObject Prefab;
			public StructureLayout Layout;
			public PlotStructureTemplate Template;
			public int Pieces, Bytes, Kits, Movers, Lights;

			public override string ToString() => $"{Pieces} pieces in {Bytes:N0} bytes from {Kits} {(Kits == 1 ? "kit" : "kits")}, {Movers} that move and {Lights} lights.";
		}

		/// <summary>Bakes a building into <paramref name="folder"/> under its name, refreshing what an earlier bake left there.</summary>
		public static Result Bake(string name, StructureBuilt built, KitModels models, string folder = StructureAssets.HouseFolder)
		{
			if (built.Pieces.Count == 0) throw new InvalidOperationException("There is nothing to bake.");
			name = StructureAssets.FileName(name);
			StructureAssets.EnsureFolder(folder);
			Bounds size = StructureLayout.Measure(built, models.Model);
			// The middle of the ground it takes: a porch would otherwise push the house over the edge of its plot.
			var centre = new Vector3(size.center.x, 0f, size.center.z);
			StructureLayout layout = StructureAssets.Save(StructureLayout.Of(built, models.Kits, centre, models.Model), $"{folder}/{name} Layout.asset");
			layout.Changed();
			var root = new GameObject(name);
			try
			{
				// Asleep while it is saved: awake it would stand up here, and what it stands up belongs in no prefab.
				root.SetActive(false);
				root.AddComponent<StructureBuilding>().Design = layout;
				GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{name}.prefab");
				prefab.SetActive(true);
				PrefabUtility.SavePrefabAsset(prefab);
				PlotStructureTemplate template = Template(name, folder, prefab, size);
				AssetDatabase.SaveAssets();
				return new Result
				{
					Prefab = prefab, Layout = layout, Template = template, Pieces = built.Pieces.Count, Bytes = layout.PackedSize, Kits = layout.Kits.Count, Movers = layout.Movers.Count, Lights = layout.Lights.Count,
				};
			}
			finally
			{
				Object.DestroyImmediate(root);
			}
		}

		// ── The thing a player builds ──

		private static PlotStructureTemplate Template(string name, string folder, GameObject prefab, Bounds size)
		{
			string path = $"{folder}/{name} Plot Structure.asset";
			var template = AssetDatabase.LoadAssetAtPath<PlotStructureTemplate>(path);
			bool fresh = template == null;
			if (fresh)
			{
				template = ScriptableObject.CreateInstance<PlotStructureTemplate>();
			}
			template.Prefab = prefab;
			template.Footprint = new Vector2(Mathf.Ceil(size.size.x * 10f) / 10f, Mathf.Ceil(size.size.z * 10f) / 10f);
			template.Height = Mathf.Ceil(size.max.y * 10f) / 10f;
			// A price set by hand stays.
			if (fresh)
			{
				template.Price = Mathf.RoundToInt(template.Footprint.x * template.Footprint.y * template.Height / 100f) * 1000;
				AssetDatabase.CreateAsset(template, path);
			}
			EditorUtility.SetDirty(template);
			return template;
		}

		/// <summary>True when the client and the server load the plot structure at start.</summary>
		public static bool IsOffered(PlotStructureTemplate template)
		{
			AddressableAssetEntry entry = Entry(template);
			return entry != null && entry.labels.Contains(Constants.SharedStaticLabel);
		}

		/// <summary>
		/// Adds a plot structure to what the client and the server load at start, or takes it out. Everything offered is part of
		/// the first download, and the kits it uses with it.
		/// </summary>
		public static bool Offer(PlotStructureTemplate template, bool offered)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			AddressableAssetGroup group = settings != null ? settings.FindGroup(Constants.SharedStaticLabel) : null;
			if (group == null)
			{
				Debug.LogError($"There is no Addressables group named {Constants.SharedStaticLabel}, so the building cannot be offered.");
				return false;
			}
			string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(template));
			if (!offered) return settings.RemoveAssetEntry(guid);
			AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group);
			entry.address = "Structure/" + template.name;
			entry.SetLabel(Constants.SharedStaticLabel, true);
			return true;
		}

		private static AddressableAssetEntry Entry(PlotStructureTemplate template)
		{
			AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
			return template == null || settings == null ? null : settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(template)));
		}
	}
}
