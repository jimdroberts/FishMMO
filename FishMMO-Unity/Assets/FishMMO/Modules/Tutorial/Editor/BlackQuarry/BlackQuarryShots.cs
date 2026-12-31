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
	/// Plays the Black Quarry and takes its pictures: every part from behind a player's shoulder, and both films' cameras. Into
	/// FISHMMO_SHOT_DIR; only those whose names are in FISHMMO_SHOT_ONLY (parted by commas) when that is set; without the objects FISHMMO_SHOT_HIDE names. A few again for each hour or quality level in FISHMMO_SHOT_ALSO. A name of
	/// the form "x y z to x y z" is a view of its own, heights over the ground.
	/// </summary>
	public static class BlackQuarryShots
	{
		private const string Armed = "FishMMO.BlackQuarryShots";

		/// <summary><c>-executeMethod FishMMO.Tutorials.BlackQuarryShots.Run</c>, without -quit.</summary>
		public static void Run()
		{
			EditorSceneManager.OpenScene(BlackQuarryBuilder.ScenePath, OpenSceneMode.Single);
			var camera = new GameObject("Shot Camera") { tag = "MainCamera" }.AddComponent<Camera>();
			camera.fieldOfView = 60f;
			camera.farClipPlane = 3000f;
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
				new GameObject("Black Quarry shots").AddComponent<BlackQuarryShotsPump>();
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
			Behind("1 pillars start", "Start");
			Behind("1 pillars short gaps", "RunEnd");
			Behind("1 pillars wide gaps", "AfterShortGaps");
			Behind("1 pillars down", "AfterWideGaps");
			views.Add(("1 pillars back", new Vector3(-70f, 16.4f, 0.6f), new Vector3(-120f, 12f, -6f)));
			views.Add(("1 lava", On(-47f, 3f, 9f), On(-86f, 6f, -2f)));
			views.Add(("1 shore", On(-33.5f, 2f, 6f), On(-18f, 2.6f, -1f)));
			views.Add(("2 ring gate", On(-25.4f, 2f, 1.4f), On(-12f, 2.4f, 0f)));
			views.Add(("2 ring", On(-14f, 2.1f, -3f), On(4.5f, 1.7f, 4f)));
			views.Add(("2 ancestors", On(2f, 1.9f, -3.4f), On(3.2f, 2f, 9f)));
			views.Add(("2 ancestors west", On(5f, 1.9f, 1.4f), On(-5f, 2f, 4.6f)));
			views.Add(("2 anvil", On(-0.6f, 1.8f, -1.8f), On(2.2f, 0.5f, -6.4f)));
			views.Add(("3 pit gate", On(14.6f, 2.1f, 0f), On(30f, 0.8f, 0f)));
			views.Add(("3 pit", On(21.5f, 2f, 4.4f), On(40f, 0.7f, -2f)));
			views.Add(("3 pit back", On(43f, 2f, 3f), On(24f, 2.4f, -3f)));
			views.Add(("4 cave", On(53.2f, 2.1f, 0f), On(70f, 1.8f, 0f)));
			views.Add(("4 smuggler", On(59.6f, 1.8f, 3.2f), On(64.4f, 1.1f, 8f)));
			views.Add(("4 shaman", On(59.4f, 1.8f, -2f), On(64f, 1f, -7f)));
			views.Add(("4 stone", On(58.6f, 1.8f, 1.4f), On(54f, 1.1f, 6f)));
			views.Add(("4 cave back", On(69f, 2f, 0f), On(54f, 2.4f, 0f)));
			views.Add(("5 cove", On(72f, 2.1f, -1f), On(98f, 2.4f, 1.4f)));
			views.Add(("5 jetty", On(84.4f, 2.6f, -1f), On(103f, 2f, 3f)));
			views.Add(("5 cave mouth", On(84f, 2.2f, 2f), On(64f, 4f, -1f)));
			for (int i = 0; i < stage.LeavingShots.Count; i++) views.Add(($"leaving {i + 1}", stage.LeavingShots[i].position, stage.LeavingShots[i].position + stage.LeavingShots[i].forward * 10f));
			views.Add(("over all", new Vector3(-10f, 95f, -160f), new Vector3(-30f, 10f, 20f)));
			views.Add(("over west", new Vector3(-165f, 48f, -46f), new Vector3(-70f, 6f, 0f)));
			views.Add(("over east", new Vector3(125f, 34f, -60f), new Vector3(60f, 6f, 10f)));
			return views;
		}

		private static Vector3 On(float x, float up, float z) => new Vector3(x, BlackQuarrySite.Ground(x, z) + up, z);
	}

	/// <summary>Takes the pictures, one after the other, once everything stands.</summary>
	public sealed class BlackQuarryShotsPump : MonoBehaviour
	{
		private static readonly string[] Sampled = { "1 pillars start", "2 ring", "3 pit gate", "4 cave", "5 cove", "leaving 3" };
		private const int Width = 1600, Height = 900;
		internal static Action After;
		private RenderTexture picture;
		private Texture2D copy;

		private void Awake()
		{
			// As a player with a good card has it: the lower levels have no mirrored sky, and the sea turns black.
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
			string dir = Environment.GetEnvironmentVariable("FISHMMO_SHOT_DIR") ?? "Temp/Black Quarry";
			string[] only = (Environment.GetEnvironmentVariable("FISHMMO_SHOT_ONLY") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
			Directory.CreateDirectory(dir);
			List<(string Name, Vector3 Eye, Vector3 At)> views = BlackQuarryShots.Views(TutorialStage.In(gameObject.scene) ?? FindAnyObjectByType<TutorialStage>());
			foreach (string hidden in (Environment.GetEnvironmentVariable("FISHMMO_SHOT_HIDE") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				GameObject gone = GameObject.Find(hidden.Trim());
				if (gone != null) gone.SetActive(false);
			}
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
			foreach (ReflectionProbe mirror in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)) Debug.Log($"[Black Quarry] mirrored sky: {mirror.name}, {(mirror.realtimeTexture != null ? mirror.realtimeTexture.width + " wide" : "none")}");
			Light sun = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).FirstOrDefault();
			Debug.Log($"[Black Quarry] ready after {Time.realtimeSinceStartup - began:0.0} s on {SystemInfo.graphicsDeviceName}, {buildings.Count(b => b.Complete)} of {buildings.Length} buildings; sunlight comes from {(sun != null ? (-sun.transform.forward).ToString("0.00") + " at " + sun.intensity.ToString("0.00") + " " + sun.color : "nowhere")}");
			foreach ((string name, Vector3 eye, Vector3 at) in views)
			{
				if (only.Length > 0 && !only.Any(o => name.StartsWith(o.Trim(), StringComparison.OrdinalIgnoreCase))) continue;
				Look(eye, at);
				foreach (StructureBuilding building in buildings) Light(building, eye);
				float since = Time.realtimeSinceStartup;
				int frames = 0;
				// Ash, flames and smoke come up round the camera first.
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
				Debug.Log($"[Black Quarry] {name}: {frames / (Time.realtimeSinceStartup - since):0} frames a second, {UnityStats.triangles:N0} triangles");
			}
			// The same few by another light, and as a plain card or the browser draws them.
			WorldAtlasScene here = WorldAtlasScene.Find(BlackQuarryBuilder.SceneName);
			float hour = here != null ? here.FixedTimeOfDay01 : 0f;
			foreach (string also in (Environment.GetEnvironmentVariable("FISHMMO_SHOT_ALSO") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				bool level = !float.TryParse(also, NumberStyles.Float, CultureInfo.InvariantCulture, out float time);
				if (level) QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, also.Trim()), true);
				if (here != null) here.FixedTimeOfDay01 = level ? hour : time;
				Directory.CreateDirectory(Path.Combine(dir, also.Trim()));
				foreach ((string name, Vector3 eye, Vector3 at) in views.Where(v => Sampled.Contains(v.Name)))
				{
					Look(eye, at);
					foreach (StructureBuilding building in buildings) Light(building, eye);
					for (int i = 0; i < 90; i++)
					{
						yield return null;
						Camera.main.Render();
					}
					RenderTexture.active = picture;
					copy.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
					RenderTexture.active = null;
					File.WriteAllBytes(Path.Combine(dir, also.Trim(), name + ".png"), copy.EncodeToPNG());
				}
			}
			if (here != null) here.FixedTimeOfDay01 = hour;
			if (After != null) After();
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
