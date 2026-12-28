#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>How a design's scene stands to the design.</summary>
	public enum DungeonBuildState
	{
		/// <summary>There is no scene yet.</summary>
		NotBuilt,
		/// <summary>The scene is what the design says.</summary>
		Built,
		/// <summary>The design was changed after its scene was built.</summary>
		Changed,
		/// <summary>A scene was built, and its file is gone.</summary>
		SceneGone,
	}

	/// <summary>
	/// Tells whether a design was changed since its scene was built: a mark of everything a scene is built from is kept in the
	/// design's asset settings (its .meta) with each build, and compared.
	/// </summary>
	public static class DungeonBuildStates
	{
		/// <summary>From whether a scene was ever built, whether it is there, and the marks at the build and now.</summary>
		public static DungeonBuildState Of(string scenePath, bool sceneExists, string builtMark, string markNow)
		{
			if (string.IsNullOrEmpty(scenePath))
			{
				return DungeonBuildState.NotBuilt;
			}
			if (!sceneExists)
			{
				return DungeonBuildState.SceneGone;
			}
			// Built by something that leaves no mark: nothing says it is out of date.
			return string.IsNullOrEmpty(builtMark) || builtMark == markNow ? DungeonBuildState.Built : DungeonBuildState.Changed;
		}

		public static DungeonBuildState Of(DungeonDesign design)
		{
			AssetImporter importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(design));
			bool exists = !string.IsNullOrEmpty(design.ScenePath) && System.IO.File.Exists(design.ScenePath);
			return Of(design.ScenePath, exists, importer != null ? importer.userData : null, Mark(design));
		}

		public static string Words(DungeonBuildState state)
		{
			switch (state)
			{
				case DungeonBuildState.Built: return "Built";
				case DungeonBuildState.Changed: return "Changed since it was built";
				case DungeonBuildState.SceneGone: return "Its scene file is gone";
				default: return "Not built yet";
			}
		}

		/// <summary>Notes that the scene now is what the design says.</summary>
		public static void Remember(DungeonDesign design)
		{
			string path = AssetDatabase.GetAssetPath(design);
			AssetImporter importer = AssetImporter.GetAtPath(path);
			if (importer == null)
			{
				return;
			}
			importer.userData = Mark(design);
			EditorUtility.SetDirty(importer);
			AssetDatabase.WriteImportSettingsIfDirty(path);
		}

		/// <summary>A mark of everything a scene is built from: the same for the same dungeon, whatever else is written on the design.</summary>
		public static string Mark(DungeonDesign design)
		{
			var all = new StringBuilder();
			all.Append(JsonUtility.ToJson(design.Settings)).Append('|').Append(design.Seed).Append('|').Append(design.SceneName).Append('|')
				.Append(design.DisplayName).Append('|').Append(design.Description).Append('|').Append(design.Theme).Append('|').Append((int)design.Exterior);
			if (design.SaveSkins)
			{
				// Only then, so dungeons built before there was a choice are not taken for changed ones.
				all.Append("|skins");
			}
			Objects(all, design.ExteriorPrefabs);
			all.Append('|').Append(design.HostScene).Append('|').Append(design.HostSite).Append('|')
				.Append(design.Latitude.ToString("R", CultureInfo.InvariantCulture)).Append('|')
				.Append(design.Longitude.ToString("R", CultureInfo.InvariantCulture)).Append('|')
				.Append(design.HeadingDegrees.ToString("R", CultureInfo.InvariantCulture));
			One(all, design.Body);
			Objects(all, design.Enemies);
			Objects(all, design.StrongEnemies);
			One(all, design.Boss);
			all.Append('[');
			foreach (RaceTemplate race in design.Races)
			{
				One(all, race);
			}
			all.Append(']');
			One(all, design.BossRace);
			all.Append('|').Append(design.EntranceFace).Append('|').Append(design.EntranceSeed);
			return "dungeon-" + Hash128.Compute(all.ToString());
		}

		private static void Objects(StringBuilder all, List<GameObject> objects)
		{
			all.Append('[');
			if (objects != null)
			{
				foreach (GameObject o in objects)
				{
					One(all, o);
				}
			}
			all.Append(']');
		}

		private static void One(StringBuilder all, Object o)
		{
			all.Append('|');
			if (o != null)
			{
				all.Append(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long _) ? guid : o.name);
			}
		}
	}
}
#endif
