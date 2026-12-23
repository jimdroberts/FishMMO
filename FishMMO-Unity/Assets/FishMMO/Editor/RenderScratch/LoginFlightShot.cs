using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using FishMMO.Client;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishMMO.RenderScratch
{
	/// <summary>
	/// Plays the login backdrop and films it: the camera's circle, its flight down into the town and the characters waiting
	/// there, at the local times in FISHMMO_SHOT_TIMES (0 to 1, midnight to midnight), as numbered pictures in
	/// FISHMMO_SHOT_DIR. First flies it from all round the circle and logs whatever is in the way.
	/// </summary>
	public static class LoginFlightShot
	{
		private const string Armed = "FishMMO.LoginFlightShot";

		public static void Run()
		{
			if (Environment.GetEnvironmentVariable("FISHMMO_SHOT_PLACE") == "1")
			{
				var notes = (List<string>)Type.GetType("FishMMO.Shared.WorldDesign.LoginBackdropBuilder, FishMMO.WorldDesign.Editor").GetMethod("PlaceAgain").Invoke(null, null);
				Debug.Log("[Flight] placed:\n[Flight]   " + string.Join("\n[Flight]   ", notes));
			}
			EditorSceneManager.OpenScene("Assets/Scenes/WorldScene/Moron/LoginBackdrop.unity", OpenSceneMode.Single);
			var camera = new GameObject("Shot Camera") { tag = "MainCamera" };
			camera.AddComponent<Camera>().fieldOfView = 60f;
			camera.GetComponent<Camera>().farClipPlane = 3000f;
			SessionState.SetBool(Armed, true);
			EditorApplication.EnterPlaymode();
		}

		[InitializeOnLoadMethod]
		private static void OnLoad()
		{
			EditorApplication.playModeStateChanged += state =>
			{
				if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Armed, false))
				{
					SessionState.SetBool(Armed, false);
					new GameObject("Login flight shot").AddComponent<LoginFlightShotPump>();
				}
			};
		}
	}

	public sealed class LoginFlightShotPump : MonoBehaviour
	{
		private const int Width = 1280, Height = 720;
		private string dir;
		private RenderTexture picture;
		private Texture2D copy;
		private int race;

		private void Awake()
		{
			dir = Environment.GetEnvironmentVariable("FISHMMO_SHOT_DIR") ?? "Temp";
			picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
			copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
			Camera.main.targetTexture = picture;
			// What the client's boot loads: the sky's system, the atlas and the races.
			Cache<SolarSystemProfile>((a, n) => a.AddToCache(n));
			Cache<WorldAtlas>((a, n) => a.AddToCache(n));
			Cache<WorldAtlasScene>((a, n) => a.AddToCache(n));
			WeatherPresentation.Ensure().TargetCamera = Camera.main;
			SkySystem.EnablePostProcessing(Camera.main);
			Cache<RaceTemplate>((a, n) => { if (a.Playable && a.Prefab != null) { a.AddToCache(n); race = a.ID; } });
		}

		private static void Cache<T>(Action<T, string> add) where T : ScriptableObject
		{
			foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
			{
				var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
				if (asset != null) { add(asset, asset.name); }
			}
		}

		private IEnumerator Start()
		{
			SceneContentLoads.Covered = true;
			float began = Time.realtimeSinceStartup;
			yield return null;
			while (Time.realtimeSinceStartup - began < 5f || (SceneContentLoads.Busy && Time.realtimeSinceStartup - began < 60f))
			{
				yield return null;
			}
			SceneContentLoads.Covered = false;
			CinematicCamera flight = LoginBackdrop.Current.Cinematic;
			Debug.Log($"[Flight] ready after {Time.realtimeSinceStartup - began:0.0} s, soaring {flight.Soaring}");
			Survey(flight);

			string[] times = (Environment.GetEnvironmentVariable("FISHMMO_SHOT_TIMES") ?? "0.95").Split(' ');
			foreach (string time in times)
			{
				WorldDayNightCycle.PreviewLocalTime01 = double.Parse(time, CultureInfo.InvariantCulture);
				LoginBackdrop.Current.ApplyView();
				for (int i = 0; i < 60; i++) { yield return null; Camera.main.Render(); }
				Debug.Log($"[Flight] time {time}: night lights {Shader.GetGlobalFloat("_FishNightLights"):0.00}");
				Directory.CreateDirectory(Path.Combine(dir, time));
				Time.captureFramerate = 24;
				int frame = 0;
				float soar = float.Parse(Environment.GetEnvironmentVariable("FISHMMO_SHOT_SOAR") ?? "6", CultureInfo.InvariantCulture);
				for (; frame < soar * 24; frame++)
				{
					yield return null;
					Save(time, frame);
				}
				Arrive(int.Parse(Environment.GetEnvironmentVariable("FISHMMO_SHOT_COUNT") ?? "5"));
				bool there = false;
				Vector3 last = Camera.main.transform.position;
				StartCoroutine(flight.MoveToNextWaypoint(() => there = true, false));
				int began2 = frame;
				float quickest = 0f;
				while (!there)
				{
					yield return null;
					quickest = Mathf.Max(quickest, Vector3.Distance(last, Camera.main.transform.position) * 24f);
					last = Camera.main.transform.position;
					Bird(frame);
					Save(time, frame++);
				}
				Debug.Log($"[Flight] flew {(frame - began2) / 24f:0.0} s, quickest {quickest:0} m/s, ended at {last}");
				for (int i = 0; i < 72; i++)
				{
					CharacterSelectPreview.Current.Frame(Camera.main, Time.deltaTime);
					yield return null;
					Bird(frame);
					Save(time, frame++);
				}
				Time.captureFramerate = 0;
				Characters(0);
			}
			WorldDayNightCycle.PreviewLocalTime01 = null;
			EditorAutomation.Finish(0);
		}

		private void Arrive(int count) => Characters(count);

		private static void Bird(int frame)
		{
			if (StagedBird.Shown)
			{
				Vector3 seen = Camera.main.WorldToViewportPoint(StagedBird.Position);
				Debug.Log($"[Flight] bird at frame {frame}: {seen.x:0.00}, {seen.y:0.00} of the view, {seen.z:0.0} m ahead");
			}
		}

		private void Characters(int count)
		{
			var characters = new List<CharacterDetails>();
			for (int i = 0; i < count; i++)
			{
				characters.Add(new CharacterDetails { CharacterName = "Character " + i, SceneName = "Moron 1", RaceTemplateID = race });
			}
			CharacterSelectPreview.Current.Show(characters);
			if (count > 0) { CharacterSelectPreview.Current.Select(characters[count / 2]); }
		}

		/// <summary>The flight from all round the circle: its length in time, and what a metre-wide bird would hit.</summary>
		private static void Survey(CinematicCamera flight)
		{
			FieldInfo turn = typeof(CinematicCamera).GetField("turn", BindingFlags.Instance | BindingFlags.NonPublic);
			MethodInfo plan = typeof(CinematicCamera).GetMethod("Plan", BindingFlags.Instance | BindingFlags.NonPublic);
			object before = turn.GetValue(flight);
			for (int i = 0; i < 24; i++)
			{
				turn.SetValue(flight, i * Mathf.PI / 12f);
				var way = (BirdFlight)plan.Invoke(flight, null);
				float lowest = float.MaxValue, highestLow = 0f;
				string hits = "";
				for (float m = 0f; m < way.Length; m += 1f)
				{
					Vector3 a = way.At(m), b = way.At(m + 1f);
					if (Physics.SphereCast(a, 0.45f, (b - a).normalized, out RaycastHit hit, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore) && hits.Length < 200)
					{
						hits += $" [{m:0} m: {hit.collider.name} at {hit.point}]";
					}
					if (Physics.Raycast(a, Vector3.down, out RaycastHit under, 400f, ~0, QueryTriggerInteraction.Ignore))
					{
						lowest = Mathf.Min(lowest, under.distance);
						if (m > way.RouteStart) { highestLow = Mathf.Max(highestLow, under.distance); }
					}
				}
				Debug.Log($"[Flight] from {i * 15} degrees: {way.Seconds:0.0} s, {way.Length:0} m, low from {way.RouteStart:0} m, height {lowest:0.0} at least and {highestLow:0.0} at most on the route; hits:{(hits.Length > 0 ? hits : " none")}");
			}
			for (int i = 0; i < 24; i++)
			{
				flight.GetSoaringView(i / 24f, out Vector3 at, out Quaternion _);
				Physics.Raycast(at, Vector3.down, out RaycastHit under, 1000f);
				if (under.distance < 30f || Physics.CheckSphere(at, 15f)) { Debug.Log($"[Flight] the circle is close to {under.collider?.name} at {i * 15} degrees: {under.distance:0} m up"); }
			}
			turn.SetValue(flight, before);
		}

		private static readonly int Every = int.Parse(Environment.GetEnvironmentVariable("FISHMMO_SHOT_EVERY") ?? "1");

		private void Save(string time, int frame)
		{
			if (frame % Every != 0) { return; }
			// Batch mode draws nothing by itself; a few before the picture let what follows the camera catch up.
			for (int i = 1; i < Mathf.Min(Every, 4); i++) { Camera.main.Render(); }
			Camera.main.Render();
			RenderTexture.active = picture;
			copy.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
			RenderTexture.active = null;
			File.WriteAllBytes(Path.Combine(dir, time, frame.ToString("0000") + ".jpg"), copy.EncodeToJPG(90));
		}
	}
}
