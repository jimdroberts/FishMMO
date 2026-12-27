using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Client;
using FishMMO.Shared;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FishMMO.RenderScratch
{
	/// <summary>
	/// Photographs every playable race and gender on the character select stand, bare and in its starting outfit, from the
	/// front, the side and behind, and as the character select and creation screens show them: pictures in FISHMMO_SHOT_DIR.
	/// </summary>
	public static class CharacterLooksShot
	{
		private const string Armed = "FishMMO.CharacterLooksShot";

		public static void Run()
		{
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
					new GameObject("Character looks shot").AddComponent<CharacterLooksShotPump>();
				}
			};
		}
	}

	public sealed class CharacterLooksShotPump : MonoBehaviour
	{
		private const int Width = 1280, Height = 720;
		private readonly List<RaceTemplate> races = new List<RaceTemplate>();
		private string dir;
		private RenderTexture picture;
		private Texture2D copy;

		private void Awake()
		{
			dir = Environment.GetEnvironmentVariable("FISHMMO_SHOT_DIR") ?? "Temp";
			Directory.CreateDirectory(dir);
			picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
			copy = new Texture2D(Width, Height, TextureFormat.RGB24, false);
			Camera.main.targetTexture = picture;
			Cache<Shared.Celestial.SolarSystemProfile>((a, n) => a.AddToCache(n));
			Cache<Shared.Atlas.WorldAtlas>((a, n) => a.AddToCache(n));
			Cache<Shared.Atlas.WorldAtlasScene>((a, n) => a.AddToCache(n));
			Cache<EquippableItemTemplate>((a, n) => a.AddToCache(n));
			WeatherPresentation.Ensure().TargetCamera = Camera.main;
			SkySystem.EnablePostProcessing(Camera.main);
			Cache<RaceTemplate>((a, n) => { if (a.Playable && a.Prefab != null) { a.AddToCache(n); races.Add(a); } });
			races.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
		}

		private static void Cache<T>(Action<T, string> add) where T : ScriptableObject
		{
			foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
			{
				var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
				if (asset != null) { add(asset, asset.name); }
			}
		}

		private CharacterDetails Who(RaceTemplate race, CharacterGender gender, List<EquippedItemEntry> wearing) =>
			new CharacterDetails { CharacterName = $"{race.name} {gender} {wearing?.Count ?? 0}", SceneName = "Moron 1", RaceTemplateID = race.ID, Gender = gender, EquippedItems = wearing };

		private IEnumerator Start()
		{
			SceneContentLoads.Covered = true;
			float began = Time.realtimeSinceStartup;
			while (Time.realtimeSinceStartup - began < 5f || (SceneContentLoads.Busy && Time.realtimeSinceStartup - began < 60f)) { yield return null; }
			SceneContentLoads.Covered = false;
			string at = Environment.GetEnvironmentVariable("FISHMMO_SHOT_TIME");
			WorldDayNightCycle.PreviewLocalTime01 = string.IsNullOrEmpty(at) ? 0.45 : double.Parse(at, System.Globalization.CultureInfo.InvariantCulture);
			string quality = Environment.GetEnvironmentVariable("FISHMMO_SHOT_QUALITY");
			if (!string.IsNullOrEmpty(quality)) { QualitySettings.SetQualityLevel(int.Parse(quality), true); }
			Debug.Log($"[Looks] quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, local time {WorldDayNightCycle.PreviewLocalTime01}");
			LoginBackdrop.Current.ApplyView();
			// The backdrop circles the camera each frame while it has one to circle; here the pictures aim it.
			LoginBackdrop.Current.Cinematic = null;
			CharacterSelectPreview stand = CharacterSelectPreview.Current;

			var all = new List<CharacterDetails>();
			var genders = new[] { CharacterGender.Male, CharacterGender.Female };
			foreach (RaceTemplate race in races)
			{
				foreach (CharacterGender gender in genders)
				{
					all.Add(Who(race, gender, race.StartingOutfit()));
				}
			}
			stand.Show(all);
			stand.Select(all[2]);
			yield return Settle(stand);
			stand.Frame(Camera.main, 100f);
			yield return Take("together");
			var alone = new List<CharacterDetails> { all[0] };
			stand.Show(alone);
			stand.Select(all[0]);
			yield return Settle(stand);
			stand.Frame(Camera.main, 100f);
			yield return Take("alone");

			if (Environment.GetEnvironmentVariable("FISHMMO_SHOT_SKINS") == "1")
			{
				yield return Skins(stand);
				EditorApplication.Exit(0);
				yield break;
			}
			if (Environment.GetEnvironmentVariable("FISHMMO_SHOT_BUILDS") == "1")
			{
				yield return Builds(stand);
				stand.ShowStandIn(Who(races[1], CharacterGender.Female, races[1].StartingOutfit()), false);
				stand.CoveredRight = 0.4f;
				yield return CreationScreen();
				EditorApplication.Exit(0);
				yield break;
			}
			foreach (RaceTemplate race in Environment.GetEnvironmentVariable("FISHMMO_SHOT_CREATION_ONLY") == "1" ? new List<RaceTemplate>() : races)
			{
				foreach (CharacterGender gender in genders)
				{
					List<EquippedItemEntry> outfit = race.StartingOutfit();
					var wearings = new Dictionary<string, List<EquippedItemEntry>>
					{
						["bare"] = new List<EquippedItemEntry>(),
						["dressed"] = outfit,
						["bareheaded"] = outfit.Where(e => e.Slot != ItemSlot.Head && e.Slot != ItemSlot.Shoulders).ToList(),
					};
					foreach (KeyValuePair<string, List<EquippedItemEntry>> wearing in wearings)
					{
						CharacterDetails who = Who(race, gender, wearing.Value);
						stand.ShowStandIn(who, false);
						yield return Settle(stand);
						stand.TryGetFigure(who, out Vector3 feet, out Vector3 head);
						foreach (int angle in new[] { 0, 90, 180 })
						{
							Vector3 middle = (feet + head) * 0.5f;
							Transform view = Camera.main.transform;
							Vector3 way = Quaternion.Euler(0f, angle + 20f, 0f) * stand.transform.forward;
							view.position = middle + way * 2.1f + Vector3.up * 0.35f;
							view.LookAt(middle);
							yield return Take($"{race.name}{gender}_{wearing.Key}_{angle}");
						}
					}
				}
			}
			// As character creation shows one: beside a panel over the right of the screen.
			stand.ShowStandIn(Who(races[1], CharacterGender.Female, races[1].StartingOutfit()), false);
			yield return Settle(stand);
			stand.CoveredRight = 0.4f;
			stand.Frame(Camera.main, 100f);
			yield return Take("creation");
			yield return CreationScreen();
			WorldDayNightCycle.PreviewLocalTime01 = null;
			EditorAutomation.Finish(0);
		}

		/// <summary>Each race in all its skin colours, lightest first, five to a picture, men and women by turns: "skins_*".</summary>
		private IEnumerator Skins(CharacterSelectPreview stand)
		{
			foreach (RaceTemplate race in races)
			{
				for (int from = 0; from < race.SkinTones.Length; from += 5)
				{
					var row = new List<CharacterDetails>();
					for (int tone = from; tone < Mathf.Min(from + 5, race.SkinTones.Length); tone++)
					{
						CharacterDetails who = Who(race, tone % 2 == 0 ? CharacterGender.Male : CharacterGender.Female, new List<EquippedItemEntry>());
						who.CharacterName += tone;
						who.Features = new CharacterFeatures { [CharacterFeature.Skin] = Mathf.RoundToInt(200f * tone / (race.SkinTones.Length - 1)) - 100 };
						row.Add(who);
					}
					stand.Show(row);
					stand.Select(null);
					yield return Settle(stand);
					stand.Frame(Camera.main, 100f);
					yield return Take($"skins_{race.name}_{from / 5}");
				}
			}
		}

		/// <summary>Each race and gender in several builds side by side, bare and dressed, front and back, and faces: "builds_*", "faces_*".</summary>
		private IEnumerator Builds(CharacterSelectPreview stand)
		{
			var builds = new[]
			{
				new CharacterFeatures(),
				new CharacterFeatures { [CharacterFeature.Weight] = -100, [CharacterFeature.Height] = 100, [CharacterFeature.Skin] = -100 },
				new CharacterFeatures { [CharacterFeature.Weight] = 100, [CharacterFeature.Height] = -100, [CharacterFeature.Skin] = 50 },
				new CharacterFeatures { [CharacterFeature.Muscle] = 100, [CharacterFeature.Skin] = 100 },
				new CharacterFeatures { [CharacterFeature.Weight] = 80, [CharacterFeature.Muscle] = 100, [CharacterFeature.Height] = 100, [CharacterFeature.Skin] = -50 },
			};
			foreach (RaceTemplate race in races)
			{
				foreach (CharacterGender gender in new[] { CharacterGender.Male, CharacterGender.Female })
				{
					foreach (bool dressed in new[] { false, true })
					{
						var row = new List<CharacterDetails>();
						foreach (CharacterFeatures build in builds)
						{
							CharacterDetails who = Who(race, gender, dressed ? race.StartingOutfit().Where(e => e.Slot != ItemSlot.Head).ToList() : new List<EquippedItemEntry>());
							who.CharacterName += row.Count;
							who.Features = build;
							row.Add(who);
						}
						stand.Show(row);
						stand.Select(null);
						yield return Settle(stand);
						stand.Frame(Camera.main, 100f);
						yield return Take($"builds_{race.name}{gender}_{(dressed ? "dressed" : "bare")}_front");
						stand.Turn(180f);
						yield return Take($"builds_{race.name}{gender}_{(dressed ? "dressed" : "bare")}_back");
						stand.Turn(180f);
					}
					// The join of head and body, near, on the builds and skins that would part them.
					foreach (int build in new[] { 1, 4 })
					{
						CharacterDetails who = Who(race, gender, new List<EquippedItemEntry>());
						who.CharacterName += "neck" + build;
						who.Features = builds[build];
						stand.ShowStandIn(who, false);
						yield return Settle(stand);
						stand.TryGetFigure(who, out Vector3 feet, out Vector3 head);
						Vector3 neck = Vector3.Lerp(feet, head, 0.94f);
						foreach (int angle in new[] { 0, 90, 180 })
						{
							Transform view = Camera.main.transform;
							view.position = neck + Quaternion.Euler(0f, angle + 25f, 0f) * stand.transform.forward * 0.85f + Vector3.up * 0.12f;
							view.LookAt(neck);
							yield return Take($"neck_{race.name}{gender}_{build}_{angle}");
						}
					}
					var random = new System.Random(3);
					for (int face = 0; face < 4; face++)
					{
						CharacterDetails who = Who(race, gender, new List<EquippedItemEntry>());
						who.Features = face == 0 ? default : CharacterFeatures.Random(random.NextDouble);
						stand.ShowStandIn(who, false);
						stand.CloseUp = true;
						yield return Settle(stand);
						stand.Frame(Camera.main, 100f);
						yield return Take($"faces_{race.name}{gender}_{face}");
					}
				}
			}
		}

		/// <summary>The login scene's own creation screen over the scene, as each choice is made: "screen_*" and its "_ui" layer.</summary>
		private IEnumerator CreationScreen()
		{
			Cache<BaseItemTemplate>((asset, n) => asset.AddToCache(n));
			UnityEngine.SceneManagement.Scene here = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
			EditorSceneManager.LoadSceneInPlayMode("Assets/Scenes/Client/ClientLoginGUI.unity", new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Additive));
			for (int i = 0; i < 30; i++) { yield return null; }
			UnityEngine.SceneManagement.SceneManager.SetActiveScene(here);
			var screen = FindObjectsByType<UITKCharacterCreate>(FindObjectsInactive.Include, FindObjectsSortMode.None).First();
			foreach (Camera other in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
			{
				if (other.targetTexture != picture) { other.gameObject.SetActive(false); }
			}
			var document = screen.GetComponent<UnityEngine.UIElements.UIDocument>();
			foreach (var other in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
			{
				if (other != document) { other.rootVisualElement?.RemoveFromHierarchy(); }
			}
			var layer = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
			var settings = Instantiate(document.panelSettings);
			settings.targetTexture = layer;
			settings.clearColor = true;
			settings.colorClearValue = Color.clear;
			document.panelSettings = settings;
			for (int i = 0; i < 5; i++) { yield return null; }
			// What the panel reads with a connection: the races, and where each may start.
			const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
			var ids = (Dictionary<string, int>)typeof(UITKCharacterCreate).GetField("raceNameMap", Hidden).GetValue(screen);
			var starts = (Dictionary<string, HashSet<string>>)typeof(UITKCharacterCreate).GetField("raceSpawnPositionMap", Hidden).GetValue(screen);
			foreach (RaceTemplate one in races)
			{
				ids[one.Name] = one.ID;
				screen.InitialRaceNames.Add(one.Name);
				starts[one.Name] = screen.WorldSceneDetailsCache == null ? new HashSet<string>() : new HashSet<string>(screen.WorldSceneDetailsCache.Scenes.Values
					.SelectMany(d => d.InitialSpawnPositions.Values).Where(s => s.AllowedRaces.Any(r => r.Name == one.Name)).Select(s => s.SpawnerName));
			}
			typeof(UITKCharacterCreate).GetField("templateCachesBuilt", Hidden).SetValue(screen, true);
			screen.Show();
			for (int i = 0; i < 5; i++) { yield return null; }
			typeof(UITKCharacterCreate).GetMethod("PopulateDropdowns", Hidden).Invoke(screen, null);
			var pick = document.rootVisualElement;
			var race = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.DropdownField>(pick, "create-race");
			var gender = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.DropdownField>(pick, "create-gender");
			Debug.Log($"[Looks] screen visible {screen.Visible}, races {(race != null ? string.Join(",", race.choices) : "none")}, genders {(gender != null ? string.Join(",", gender.choices) : "none")}");
			IEnumerator Both(string name)
			{
				yield return Take(name);
				var ui = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
				RenderTexture.active = layer;
				ui.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
				RenderTexture.active = null;
				File.WriteAllBytes(Path.Combine(dir, $"{name}_ui.png"), ui.EncodeToPNG());
				Destroy(ui);
			}
			// The screen as it says what is wrong with a name, with pieces switched off, and with each list open.
			screen.CharacterName = "x1";
			typeof(UITKCharacterCreate).GetMethod("SetResult", Hidden).Invoke(screen, new object[] { Authentication.InvalidCharacterNameError });
			foreach (UnityEngine.UIElements.Toggle piece in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Toggle>(pick).ToList())
			{
				if (piece.name == "create-piece-Head" || piece.name == "create-piece-Shoulders") { piece.value = false; }
			}
			for (int f = 0; f < 60; f++) { yield return null; }
			yield return Both("screen_pieces");
			foreach (UnityEngine.UIElements.Toggle piece in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Toggle>(pick).ToList()) { piece.value = false; }
			yield return Both("screen_none");
			foreach (UnityEngine.UIElements.Toggle piece in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Toggle>(pick).ToList()) { piece.value = true; }
			foreach (string list in new[] { "create-race", "create-location" })
			{
				var field = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.DropdownField>(pick, list);
				using (var submit = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { submit.target = field; field.SendEvent(submit); }
				for (int f = 0; f < 10; f++) { yield return null; }
				var open = UnityEngine.UIElements.UQueryExtensions.Q(pick.panel.visualTree, null, "unity-base-dropdown");
				Debug.Log($"[Looks] {list} open {open != null}" + (open == null ? "" : ": " + string.Join(" > ", UnityEngine.UIElements.UQueryExtensions.Query(open).ToList().Select(e => e.GetType().Name + "." + string.Join(".", e.GetClasses())))));
				yield return Both($"screen_list_{list}");
				open?.RemoveFromHierarchy();
				yield return null;
			}
			typeof(UITKCharacterCreate).GetMethod("SetPageFeatures", Hidden).Invoke(screen, new object[] { default(CharacterFeatures) });
			foreach (int tab in new[] { 1, 2 })
			{
				typeof(UITKCharacterCreate).GetMethod("ShowPage", Hidden).Invoke(screen, new object[] { tab });
				typeof(UITKCharacterCreate).GetMethod("SetPageFeatures", Hidden).Invoke(screen, new object[] { CharacterFeatures.Random(new System.Random(tab).NextDouble) });
				for (int f = 0; f < 60; f++) { yield return null; }
				yield return Both($"screen_tab_{tab}");
			}
			typeof(UITKCharacterCreate).GetMethod("ShowPage", Hidden).Invoke(screen, new object[] { 0 });
			for (int i = 0; race != null && i < race.choices.Count; i++)
			{
				race.index = i;
				gender.index = i % 2;
				yield return Settle(CharacterSelectPreview.Current);
				for (int f = 0; f < 60; f++) { yield return null; }
				yield return Take($"screen_{race.choices[i]}");
				var ui = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
				RenderTexture.active = layer;
				ui.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
				RenderTexture.active = null;
				File.WriteAllBytes(Path.Combine(dir, $"screen_{race.choices[i]}_ui.png"), ui.EncodeToPNG());
				Debug.Log($"[Looks] {race.value} {gender.value}: race {screen.RaceIndex}, gender {screen.Gender}, model {screen.ModelIndex}, place {screen.SelectedSpawnPosition}, covered {CharacterSelectPreview.Current.CoveredRight:0.00}, somebody stands {CharacterSelectPreview.Current.HasStandIn}");
			}
		}

		private static IEnumerator Settle(CharacterSelectPreview stand)
		{
			float began = Time.realtimeSinceStartup;
			while (!stand.Settled && Time.realtimeSinceStartup - began < 30f) { yield return null; }
			Debug.Log($"[Looks] settled {stand.Settled} after {Time.realtimeSinceStartup - began:0.0} s");
			for (int i = 0; i < 20; i++) { yield return null; }
		}

		private IEnumerator Take(string name)
		{
			for (int i = 0; i < 6; i++) { yield return null; Camera.main.Render(); }
			RenderTexture.active = picture;
			copy.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
			RenderTexture.active = null;
			File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), copy.EncodeToJPG(90));
		}
	}
}
