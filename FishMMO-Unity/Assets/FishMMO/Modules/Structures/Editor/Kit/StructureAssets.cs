using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Structures.Tools
{
	/// <summary>Where the module keeps what it makes, and the little asset work its tools share.</summary>
	public static class StructureAssets
	{
		public const string Root = "Assets/FishMMO/Modules/Structures/Templates";
		public const string KitFolder = Root + "/Kit";

		/// <summary>The kit every other starts from: all materials, and the parts all buildings share.</summary>
		public const string CommonKitName = "Common Kit";

		public const string KitPath = KitFolder + "/" + CommonKitName + ".asset";
		public const string HouseFolder = Root + "/Houses";
		public const string PresetFolder = Root + "/Presets";

		/// <summary>Makes a folder of the project and every folder above it.</summary>
		public static void EnsureFolder(string path)
		{
			if (AssetDatabase.IsValidFolder(path)) return;
			string parent = Path.GetDirectoryName(path).Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
		}

		/// <summary>Creates an asset, or gives the one already there the new one's contents so that everything pointing at it still does.</summary>
		public static T Save<T>(T fresh, string path) where T : Object
		{
			var old = AssetDatabase.LoadAssetAtPath<T>(path);
			if (old == null)
			{
				EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
				AssetDatabase.CreateAsset(fresh, path);
				return fresh;
			}
			string name = old.name;
			EditorUtility.CopySerialized(fresh, old);
			old.name = name;
			EditorUtility.SetDirty(old);
			Object.DestroyImmediate(fresh);
			return old;
		}

		/// <summary>A name that is safe as a file name.</summary>
		public static string FileName(string name)
		{
			foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, ' ');
			name = name.Replace('/', ' ').Trim();
			return name.Length == 0 ? "House" : name;
		}

		/// <summary>The file name of a family's kit.</summary>
		public static string FamilyKitName(string family) => family + " Kit";

		/// <summary>A kit together with the kits of every family that start from the same one: what a building of any kind needs.</summary>
		public static StructureKitSet Set(StructureKit main)
		{
			if (main == null) return null;
			Modular.ModularKit root = main;
			for (int left = 8; root.Base != null && left > 0; left--) root = root.Base;
			var more = new List<StructureKit>();
			if (root is StructureKit common) more.Add(common);
			string path = AssetDatabase.GetAssetPath(root);
			string folder = string.IsNullOrEmpty(path) ? KitFolder : Path.GetDirectoryName(path).Replace('\\', '/');
			foreach (StructureFamily family in StructureFamilies.All)
			{
				var kit = AssetDatabase.LoadAssetAtPath<StructureKit>($"{folder}/{FamilyKitName(family.Name)}.asset");
				if (kit != null) more.Add(kit);
			}
			return new StructureKitSet(main, more);
		}

		/// <summary>The kits the page starts with, or null when none was made yet.</summary>
		public static StructureKitSet DefaultSet() => Set(DefaultKit());

		/// <summary>The kit the page starts with: the one the module makes, or the first there is.</summary>
		public static StructureKit DefaultKit()
		{
			var kit = AssetDatabase.LoadAssetAtPath<StructureKit>(KitPath);
			if (kit != null) return kit;
			string[] found = AssetDatabase.FindAssets("t:" + nameof(StructureKit));
			return found.Length > 0 ? AssetDatabase.LoadAssetAtPath<StructureKit>(AssetDatabase.GUIDToAssetPath(found[0])) : null;
		}
	}
}
