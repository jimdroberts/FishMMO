#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The kits there are in the project, by address. Listed once, and again after the project changed.</summary>
	[InitializeOnLoad]
	public static class DungeonKitLibrary
	{
		/// <summary>Where kits somebody makes by hand are saved.</summary>
		public const string OwnFolder = "Assets/FishMMO/Modules/Dungeons/Templates/Own Kits";

		private static Dictionary<string, string> paths;

		static DungeonKitLibrary() => EditorApplication.projectChanged += Forget;

		/// <summary>Looks again: something made kits just now.</summary>
		public static void Forget() => paths = null;

		private static Dictionary<string, string> Paths()
		{
			if (paths == null)
			{
				paths = new Dictionary<string, string>(StringComparer.Ordinal);
				foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(DungeonKit)))
				{
					string path = AssetDatabase.GUIDToAssetPath(guid);
					paths[KitRecipe.AddressOf(Path.GetFileNameWithoutExtension(path))] = path;
				}
			}
			return paths;
		}

		/// <summary>The addresses of every kit that has been made.</summary>
		public static ICollection<string> Made() => Paths().Keys;

		/// <summary>The kit at an address, or null while it is not made.</summary>
		public static DungeonKit Kit(string address)
			=> address != null && Paths().TryGetValue(address, out string path) ? AssetDatabase.LoadAssetAtPath<DungeonKit>(path) : null;

		/// <summary>
		/// A new kit that starts as another: it takes every piece and every material from it until it is given its own. Returns
		/// its address.
		/// </summary>
		public static string CreateFrom(DungeonKit from, string name)
		{
			WorldEditorAssets.EnsureFolder(OwnFolder);
			var kit = UnityEngine.ScriptableObject.CreateInstance<DungeonKit>();
			kit.Base = from;
			kit.About = from.About;
			kit.Forms = new List<SpaceForm>(from.Forms);
			kit.Uses = new List<string>(from.Uses);
			kit.Races = new List<string>(from.Races);
			kit.Lands = new List<string>(from.Lands);
			kit.Fire = from.Fire;
			kit.Air = from.Air;
			kit.Shared = from.Shared;
			string path = AssetDatabase.GenerateUniqueAssetPath($"{OwnFolder}/{DungeonDesignLibrary.FileName(name)}.asset");
			AssetDatabase.CreateAsset(kit, path);
			Forget();
			return KitRecipe.AddressOf(Path.GetFileNameWithoutExtension(path));
		}

		/// <summary>The kits of a mix in the order a plan counts them. Null, with what is missing, when it cannot be built.</summary>
		public static List<DungeonKit> Of(DungeonMix mix, Func<string, DungeonKit> kitAt, out string problem)
		{
			problem = null;
			if (mix == null || !mix.Any)
			{
				problem = "It has no kits yet. Add one under \"3 Kits\".";
				return null;
			}
			var kits = new List<DungeonKit>();
			var missing = new List<string>();
			foreach (string address in mix.Names())
			{
				DungeonKit kit = kitAt(address);
				if (kit == null)
				{
					missing.Add(DungeonKitBook.Name(address));
				}
				kits.Add(kit);
			}
			if (missing.Count > 0)
			{
				problem = $"Not made yet: {string.Join(", ", missing)}. Make the kits under \"Set up\".";
				return null;
			}
			return kits;
		}
	}
}
#endif
