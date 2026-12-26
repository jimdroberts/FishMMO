#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared
{
	/// <summary>A race's own head on one of the humanoid bodies, found by its files' names (see <see cref="HumanoidModelBuilder"/>).</summary>
	internal sealed class RaceLook
	{
		/// <summary>Where the races' folders are.</summary>
		public const string RacesFolder = "Assets/Prefabs/Client/Models/Races";

		public readonly string RacePath;
		public readonly HumanoidModel Body;
		public readonly string Name;
		private readonly string folder;

		private RaceLook(string racePath, string race, HumanoidModel body)
		{
			RacePath = racePath;
			Body = body;
			Name = race + body.Gender;
			folder = $"{RacesFolder}/{race}";
		}

		public string HeadModelPath => $"{folder}/{Name}_Head.fbx";
		public string HeadMapPath => $"{folder}/{Name}_Head_BaseColor.jpg";
		public string HeadMaterialPath => $"{folder}/{Name}_Head.mat";
		public string SkinMaterialPath => $"{folder}/{Name}_Body.mat";
		public string PrefabPath => $"{folder}/{Name}.prefab";

		/// <summary>Every look there are files for.</summary>
		public static List<RaceLook> Find()
		{
			var looks = new List<RaceLook>();
			if (!AssetDatabase.IsValidFolder(RacesFolder))
			{
				return looks;
			}
			ILookup<string, string> races = AssetDatabase.FindAssets("t:RaceTemplate").Select(AssetDatabase.GUIDToAssetPath).ToLookup(Path.GetFileNameWithoutExtension);
			foreach (string race in AssetDatabase.GetSubFolders(RacesFolder).Select(Path.GetFileName))
			{
				string path = races[race].FirstOrDefault();
				if (path == null)
				{
					Debug.LogError($"[Humanoid models] {RacesFolder}/{race} is named after no race template.");
					continue;
				}
				looks.AddRange(HumanoidModel.All.Select(body => new RaceLook(path, race, body)).Where(look => File.Exists(look.HeadModelPath)));
			}
			return looks;
		}
	}
}
#endif
