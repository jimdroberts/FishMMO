using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Structures;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Tutorials
{
	/// <summary>Writes the practice target the server stands before a player: only to be looked at, for the server's own part of it is what is hit.</summary>
	internal static class BlackQuarryArmour
	{
		private const string Folder = "Assets/FishMMO/Modules/Tutorial/Templates/Armour Post";

		public static void Make(List<string> notes)
		{
			WorldEditorAssets.EnsureFolder(Folder);
			(Mesh[] levels, Surface[][] skins) = BlackQuarryMeshes.Meshes("Armour Post", BlackQuarryArmourPost.Make, 5, Folder);
			GameObject post = BlackQuarryMeshes.Stand(Path.GetFileNameWithoutExtension(BlackQuarryBuilder.ArmourPostPath), levels, skins, default, null, Folder);
			try
			{
				PrefabUtility.SaveAsPrefabAsset(post, BlackQuarryBuilder.ArmourPostPath);
			}
			finally
			{
				Object.DestroyImmediate(post);
			}
			AssetDatabase.SaveAssets();
			Bounds size = levels[0].bounds;
			notes.Add($"Armour post: {size.min.y:0.00} to {size.max.y:0.00} m high, {size.size.x:0.00} m wide.");
		}
	}
}
