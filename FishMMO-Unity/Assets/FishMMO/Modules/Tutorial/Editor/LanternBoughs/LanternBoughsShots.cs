using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared;

namespace FishMMO.Tutorials
{
	/// <summary>The pictures of the Lantern Boughs: every part from behind a player's shoulder, and both films' cameras. See <see cref="HarrowsEndShots"/>.</summary>
	public static class LanternBoughsShots
	{
		/// <summary><c>-executeMethod FishMMO.Tutorials.LanternBoughsShots.Run</c>, without -quit.</summary>
		public static void Run() => HarrowsEndShots.Run(LanternBoughsBuilder.ScenePath);

		/// <summary><c>-executeMethod FishMMO.Tutorials.LanternBoughsShots.BuildAndRun</c>, without -quit: makes the scene, then its pictures, whatever the check says.</summary>
		public static void BuildAndRun()
		{
			LanternBoughsBuilder.Make();
			if (System.IO.File.Exists(LanternBoughsBuilder.ScenePath)) Run();
			else EditorApplication.Exit(1);
		}

		private static Vector3 V(float x, float y, float z) => new Vector3(x, LanternBoughsLand.Up + y, z);

		private static void Stand(string prefab, TutorialStage stage, params string[] markers)
		{
			var one = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
			foreach (string id in markers) if (one != null) UnityEngine.Object.Instantiate(one, stage.Find(id).Place.position, stage.Find(id).Place.rotation);
		}

		internal static List<(string Name, Vector3 Eye, Vector3 At)> Views(TutorialStage stage)
		{
			var views = new List<(string, Vector3, Vector3)>();
			foreach (string one in (Environment.GetEnvironmentVariable("FISHMMO_SHOT_ONLY") ?? "").Split(',').Where(o => o.Contains(" to ")))
			{
				float[] n = one.Replace(" to ", " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
				views.Add((one, V(n[0], n[1], n[2]), V(n[3], n[4], n[5])));
			}
			void Film(string name, List<Transform> shots)
			{
				for (int i = 0; i < shots.Count; i++) views.Add(($"{name} {i + 1}", shots[i].position, shots[i].position + shots[i].forward * 10f));
			}
			void Behind(string name, string marker, float back = 4f, float up = 2.3f)
			{
				Transform place = stage.Find(marker).Place;
				views.Add((name, place.position - place.forward * back + Vector3.up * up, place.position + place.forward * 6f + Vector3.up * 0.9f));
			}
			void Before(string name, string marker, float off)
			{
				Transform place = stage.Find(marker).Place;
				views.Add((name, place.position + place.forward * off + Vector3.up * 1.9f, place.position + Vector3.up * 1.2f));
			}
			// What the server stands there while somebody plays.
			Stand(LanternBoughsBuilder.GuardianPath, stage, "Dummy", "Dummy2");
			Stand(LanternBoughsArt.BoarPath, stage, "Scout1", "Scout2");
			Film("opening", stage.OpeningShots);
			Behind("1 boughs start", "Start");
			Behind("1 boughs short gaps", "RunEnd");
			Behind("1 boughs wide gaps", "AfterShortGaps");
			Behind("1 boughs down", "AfterWideGaps");
			views.Add(("1 boughs back", V(-62f, 17f, 0f), V(-100f, 13f, -4f)));
			views.Add(("1 boughs under", V(-96f, 13.4f, 1.4f), V(-84f, -6f, 14f)));
			Behind("2 glade gate", "Chapel");
			views.Add(("2 glade", V(-8f, 7.6f, -4.6f), V(5f, 6.6f, 5f)));
			Behind("2 sword", "Sword", 3.4f);
			Behind("2 practice", "Dummy");
			Behind("2 seeds", "Banners");
			Behind("3 hollow gate", "Fold");
			views.Add(("3 hollow", V(23f, 6.4f, 4.4f), V(38f, 5f, -2f)));
			Behind("3 hollow back", "Scout2");
			views.Add(("4 hall", V(51.6f, 6.1f, 0f), V(62f, 5.3f, 0f)));
			Before("4 herbalist", "Merchant", 4.4f);
			Before("4 elder", "Crafter", 4.2f);
			Behind("4 stone", "Bindstone");
			views.Add(("4 hall back", V(68f, 6.2f, -1f), V(56f, 5.4f, 1f)));
			views.Add(("5 road", V(71f, 5.8f, 0f), V(100f, 4f, 0f)));
			Behind("5 gate", "Ferry", 6.5f);
			Film("leaving", stage.LeavingShots);
			Transform boar = stage.Find("Scout2").Place, guardian = stage.Find("Dummy").Place;
			views.Add(("boar", boar.position + boar.forward * 2.2f + boar.right * 1.6f + Vector3.up * 1.2f, boar.position + Vector3.up * 0.5f));
			views.Add(("guardian", guardian.position + guardian.forward * 2.8f + guardian.right * 0.9f + Vector3.up * 1.5f, guardian.position + Vector3.up * 0.9f));
			views.Add(("over all", V(-60f, 95f, -150f), V(-20f, 0f, 0f)));
			views.Add(("over east", V(20f, 40f, -70f), V(70f, 0f, 0f)));
			return views;
		}
	}
}
