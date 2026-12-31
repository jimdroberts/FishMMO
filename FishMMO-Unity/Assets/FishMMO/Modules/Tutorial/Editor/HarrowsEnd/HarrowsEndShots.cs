using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// Plays Harrow's End and takes its pictures: every part from behind a player's shoulder, and both films' cameras. Into
	/// FISHMMO_SHOT_DIR; only those whose names are in FISHMMO_SHOT_ONLY (parted by commas) when that is set. A name of
	/// the form "x y z to x y z" is a view of its own, heights over the ground.
	/// </summary>
	public static class HarrowsEndShots
	{
		private const string Armed = "FishMMO.HarrowsEndShots";

		/// <summary><c>-executeMethod FishMMO.Tutorials.HarrowsEndShots.Run</c>, without -quit.</summary>
		public static void Run() => Run(HarrowsEndBuilder.ScenePath);

		/// <summary>The pictures of one tutorial's scene; what they show is told by the scene's name.</summary>
		internal static void Run(string scenePath)
		{
			EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
			var camera = new GameObject("Shot Camera") { tag = "MainCamera" }.AddComponent<Camera>();
			camera.fieldOfView = 60f;
			camera.farClipPlane = 6000f;
			SessionState.SetBool(Armed, true);
			EditorApplication.EnterPlaymode();
		}

		[InitializeOnLoadMethod]
		private static void OnLoad()
		{
			EditorApplication.playModeStateChanged += state =>
			{
				if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Armed, false)) return;
				SessionState.SetBool(Armed, false);
				new GameObject("Harrow's End shots").AddComponent<HarrowsEndShotsPump>();
			};
		}

		/// <summary>The pictures by name: where from, and what they look at.</summary>
		internal static List<(string Name, Vector3 Eye, Vector3 At)> Views(TutorialStage stage)
		{
			var views = new List<(string, Vector3, Vector3)>();
			foreach (string one in (Environment.GetEnvironmentVariable("FISHMMO_SHOT_ONLY") ?? "").Split(',').Where(o => o.Contains(" to ")))
			{
				float[] n = one.Replace(" to ", " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
				views.Add((one, On(n[0], n[1], n[2]), On(n[3], n[4], n[5])));
			}
			for (int i = 0; i < stage.OpeningShots.Count; i++) views.Add(($"opening {i + 1}", stage.OpeningShots[i].position, stage.OpeningShots[i].position + stage.OpeningShots[i].forward * 10f));
			void Behind(string name, string marker, float back = 4f, float up = 2.3f)
			{
				Transform place = stage.Find(marker).Place;
				views.Add((name, place.position - place.forward * back + Vector3.up * up, place.position + place.forward * 6f + Vector3.up * 0.9f));
			}
			Behind("1 roofs start", "Start");
			Behind("1 roofs short gaps", "RunEnd");
			Behind("1 roofs wide gaps", "AfterShortGaps");
			Behind("1 roofs down", "AfterWideGaps");
			views.Add(("1 roofs back", On(-70f, 9.2f, 0f), On(-120f, 8f, -8f)));
			views.Add(("1 lane", On(-55.5f, 1.8f, 7.6f), On(-90f, 4.4f, 5f)));
			views.Add(("2 chapel front", On(-25.4f, 2f, 3.2f), On(-15f, 3f, -0.6f)));
			views.Add(("2 chapel inside", On(-16.5f, 2.1f, 1.6f), On(-4f, 1.7f, -0.8f)));
			views.Add(("2 yard", On(-2.2f, 2.1f, -1f), On(10f, 1.4f, -3f)));
			views.Add(("2 sword", On(-0.8f, 1.7f, -2.4f), On(1f, 0.2f, -5f)));
			views.Add(("2 banners", On(4.4f, 1.8f, 0.4f), On(4.5f, 2.7f, 8.5f)));
			views.Add(("3 fold gate", On(14.6f, 2.1f, 0f), On(30f, 0.8f, 0f)));
			views.Add(("3 fold", On(22f, 2f, 3.4f), On(40f, 0.6f, -2f)));
			views.Add(("4 camp", On(51f, 2.1f, 0f), On(62f, 1.1f, 0.6f)));
			views.Add(("4 baker", On(61.6f, 1.8f, 2.4f), On(65.2f, 1.2f, 6.2f)));
			views.Add(("4 mage", On(60.4f, 1.8f, -2.2f), On(64.4f, 0.9f, -6f)));
			views.Add(("4 stone", On(58.6f, 1.8f, 1.6f), On(54.4f, 1f, 5.8f)));
			views.Add(("5 river road", On(70.5f, 2.1f, 0f), On(100f, 3f, 0f)));
			views.Add(("5 ferry", On(89f, 3.2f, 0f), On(108f, 1.5f, 0f)));
			for (int i = 0; i < stage.LeavingShots.Count; i++) views.Add(($"leaving {i + 1}", stage.LeavingShots[i].position, stage.LeavingShots[i].position + stage.LeavingShots[i].forward * 10f));
			views.Add(("over all", On(-60f, 95f, -150f), On(-20f, 0f, 0f)));
			views.Add(("over west", On(-215f, 45f, -40f), On(-90f, 0f, 0f)));
			views.Add(("over east", On(20f, 40f, -70f), On(70f, 0f, 0f)));
			return views;
		}

		private static Vector3 On(float x, float up, float z) => new Vector3(x, HarrowsEndVillage.Ground(x, z) + up, z);
	}

	/// <summary>Takes the pictures, one after the other, once everything stands.</summary>
	public sealed class HarrowsEndShotsPump : MonoBehaviour
	{
		private const int Width = 1600, Height = 900;
		internal static Action After;
		private RenderTexture picture;
		private Texture2D copy;

		private void Awake()
		{
			// As a player with a good card has it: the lower levels have no mirrored sky, and the river turns black.
			QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
			picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
			copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
			Camera.main.targetTexture = picture;
			// What the client's boot loads: the sky's system and the atlas.
			Load<SolarSystemProfile>((asset, called) => asset.AddToCache(called));
			Load<WorldAtlas>((asset, called) => asset.AddToCache(called));
			Load<WorldAtlasScene>((asset, called) => asset.AddToCache(called));
			WeatherPresentation.Ensure().TargetCamera = Camera.main;
			SkySystem.EnablePostProcessing(Camera.main);
		}

		private static void Load<T>(Action<T, string> add) where T : ScriptableObject
		{
			foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
			{
				var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
				if (asset != null) add(asset, asset.name);
			}
		}

		private IEnumerator Start()
		{
			string dir = Environment.GetEnvironmentVariable("FISHMMO_SHOT_DIR") ?? "Temp/Harrow's End";
			string[] only = (Environment.GetEnvironmentVariable("FISHMMO_SHOT_ONLY") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
			Directory.CreateDirectory(dir);
			TutorialStage stage = TutorialStage.In(gameObject.scene) ?? FindAnyObjectByType<TutorialStage>();
			bool boughs = stage.gameObject.scene.name == LanternBoughsPlan.SceneName;
			List<(string Name, Vector3 Eye, Vector3 At)> views = boughs ? LanternBoughsShots.Views(stage) : HarrowsEndShots.Views(stage);
			Look(views[0].Eye, views[0].At);
			SceneContentLoads.Covered = true;
			float began = Time.realtimeSinceStartup;
			StructureBuilding[] buildings = FindObjectsByType<StructureBuilding>(FindObjectsSortMode.None);
			while (Time.realtimeSinceStartup - began < 8f || (SceneContentLoads.Busy || buildings.Any(b => !b.Complete)) && Time.realtimeSinceStartup - began < 120f)
			{
				yield return null;
				Camera.main.Render();
			}
			SceneContentLoads.Covered = false;
			foreach (ReflectionProbe mirror in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)) Debug.Log($"[Harrow's End] mirrored sky: {mirror.name}, {(mirror.realtimeTexture != null ? mirror.realtimeTexture.width + " wide" : "none")}");
			Light sun = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).FirstOrDefault();
			Debug.Log($"[Harrow's End] ready after {Time.realtimeSinceStartup - began:0.0} s on {SystemInfo.graphicsDeviceName}, {buildings.Count(b => b.Complete)} of {buildings.Length} buildings; sunlight comes from {(sun != null ? (-sun.transform.forward).ToString("0.00") + " at " + sun.intensity.ToString("0.00") + " " + sun.color : "nowhere")}");
			foreach ((string name, Vector3 eye, Vector3 at) in views)
			{
				if (only.Length > 0 && !only.Any(o => name.StartsWith(o.Trim(), StringComparison.OrdinalIgnoreCase))) continue;
				Look(eye, at);
				foreach (StructureBuilding building in buildings) Light(building, eye);
				float since = Time.realtimeSinceStartup;
				int frames = 0;
				// Grass, flames and smoke come up round the camera first.
				while (Time.realtimeSinceStartup - since < 3.5f || frames < 40)
				{
					yield return null;
					Camera.main.Render();
					frames++;
				}
				RenderTexture.active = picture;
				copy.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
				RenderTexture.active = null;
				File.WriteAllBytes(Path.Combine(dir, name + ".png"), copy.EncodeToPNG());
				Debug.Log($"[Harrow's End] {name}: {frames / (Time.realtimeSinceStartup - since):0} frames a second, {UnityStats.triangles:N0} triangles");
			}
			if (After != null && !boughs) After();
			else EditorAutomation.Finish(0);
		}

		/// <summary>In batch mode a building does not light its own fires (StructureLife): lit here from as far as it would.</summary>
		private static void Light(StructureBuilding building, Vector3 eye)
		{
			if (!Application.isBatchMode || building.Layout == null) return;
			SceneSiteEmitters.RemoveLights(building);
			Bounds size = building.Layout.Bounds;
			if (building.Layout.Lights.Count == 0 || Vector3.Distance(eye, building.transform.TransformPoint(size.center)) - size.extents.magnitude > 95f) return;
			SceneSiteEmitters.AddLights(building, building.Layout.Lights.Select(light => { light.Position = building.transform.TransformPoint(light.Position); return light; }).ToArray());
		}

		private static void Look(Vector3 eye, Vector3 at) => Camera.main.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
	}
}
