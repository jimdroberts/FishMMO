#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Tells the client which space is indoors: the boxes of <see cref="DungeonIndoors"/> as the rooms of the dungeon's scene.
	/// </summary>
	public static class DungeonRooms
	{
		/// <summary>The boxes where the dungeon stands (<see cref="DungeonIndoors"/>).</summary>
		public static List<SceneRoom> Of(DungeonOutlook outlook)
		{
			return DungeonIndoors.Boxes(outlook.Plan).ConvertAll(box =>
			{
				Vector3 low = outlook.World(box.min), high = outlook.World(box.max);
				return new SceneRoom { Centre = (low + high) * 0.5f, HalfSize = (high - low) * 0.5f };
			});
		}

		/// <summary>Writes the boxes beside the scene and puts the object that offers them to the client in it. Replaces the scene's earlier ones.</summary>
		public static void Write(Scene scene, DungeonOutlook outlook, string folder, string sceneName, List<string> wrote)
		{
			string path = ScenePointsOfInterest.AssetPath(folder, WorldEditorAssets.Sanitize(sceneName));
			var points = AssetDatabase.LoadAssetAtPath<ScenePointsOfInterest>(path);
			if (points == null)
			{
				points = ScriptableObject.CreateInstance<ScenePointsOfInterest>();
				AssetDatabase.CreateAsset(points, path);
				wrote?.Add(path);
			}
			points.SceneName = sceneName;
			points.Rooms = Of(outlook);
			EditorUtility.SetDirty(points);
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.name == SceneSiteEmitters.ObjectName)
				{
					Object.DestroyImmediate(root);
				}
			}
			var host = new GameObject(SceneSiteEmitters.ObjectName);
			SceneManager.MoveGameObjectToScene(host, scene);
			host.AddComponent<ClientOnlyObject>();
			host.AddComponent<SceneSiteEmitters>().Points = points;
		}
	}
}
#endif
