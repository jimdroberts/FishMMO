using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Nucleus.Integrations.Unity.Systems;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Structures;
using FishMMO.Shared.Structures.Tools;
using FishMMO.Shared.Weather;
using FishMMO.Shared.WorldDesign;
using FishMMO.Water;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// Makes the Human tutorial's scene, Harrow's End: the land cut to its plan, the village built from the structure kit,
	/// the wheat, the places the steps speak of, the people, and its entries in every list a world scene stands in.
	/// </summary>
	/// <remarks>Made again it is the same scene: files are filled anew, not replaced, wherever something may point at them.</remarks>
	public static class HarrowsEndBuilder
	{
		public const string SceneName = HarrowsEndPlan.SceneName;
		public const string Folder = "Assets/Scenes/WorldScene/Tutorial";
		public const string ScenePath = Folder + "/" + SceneName + ".unity";
		public const string TerrainFolder = Folder + "/" + SceneName + " Terrain";
		public const string BuildingFolder = Folder + "/" + SceneName + " Buildings";
		public const string BakerPath = "Assets/FishMMO/Modules/Tutorial/Templates/NPCs/Harrow's End Baker.asset";
		public const string BakerPrefabPath = "Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/Merchants/Tutorial/Harrow's End Baker.prefab";

		/// <summary>The root everything built stands under, and the roots of the rest.</summary>
		public const string VillageRoot = "Village", StageRoot = "Tutorial Stage", PeopleRoot = "People";

		/// <summary>Whose planet and coast it lies on.</summary>
		private const string Neighbour = "Moron 2";

		private const string BiomePath = "Assets/FishMMO/Modules/WorldSimulation/Templates/Biomes/Farmland.asset";
		private const string People = "Assets/Prefabs/Shared/Entity/NPCs/";
		private const string MerchantPath = People + "Interactables/Human/Merchants/GeneralGoods/HumanGeneralMerchant.prefab";
		private const string CrafterPath = People + "Interactables/Human/AbilityCrafter/HumanAbilityCrafter.prefab";
		private const string VillagerPath = People + "Generated/Human/a human townsperson.prefab";
		private const string PotionPath = "Assets/FishMMO/Modules/Items/Templates/Consumables/Minor Healing Potion.asset";

		/// <summary>A little after sunrise; and how the way is turned on the globe, so that the low sun stands ahead and to the right.</summary>
		private const float Dawn = 0.272f, Heading = -35f;

		/// <summary>The view, spells and bodies all stop at solid things; bodies alone stop at the ends of the way.</summary>
		internal const int SolidLayer = 0, GuardLayer = 4;

		/// <summary><c>-executeMethod FishMMO.Tutorials.HarrowsEndBuilder.Build</c>. From the Dashboard it leaves the editor open.</summary>
		[DashboardTool(DashboardToolAttribute.Maintenance, "Build Harrow's End", Section = "Tutorial", Order = 10,
			Confirm = "Cuts the Human tutorial's scene again. What was changed by hand in it is lost. Continue?",
			Tooltip = "Makes the Human tutorial's scene from its plan and checks that it can be walked from end to end.")]
		public static void Build()
		{
			bool sound = Make();
			if (Application.isBatchMode) EditorApplication.Exit(sound ? 0 : 1);
		}

		/// <summary>Makes the scene and checks it; false when something is wrong, which the log then says.</summary>
		internal static bool Make()
		{
			var notes = new List<string>();
			bool sound = false;
			try
			{
				Make(notes);
				List<string> problems = HarrowsEndCheck.Problems();
				notes.AddRange(HarrowsEndCheck.Measured);
				foreach (string problem in problems) Debug.LogError($"[Harrow's End] {problem}");
				notes.Add(problems.Count == 0 ? "Checked: nothing is wrong." : $"Checked: {problems.Count} thing(s) wrong.");
				sound = problems.Count == 0;
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
				notes.Add("FAILED: " + ex.Message);
			}
			Debug.Log("[Harrow's End]\n  " + string.Join("\n  ", notes));
			return sound;
		}

		private static void Make(List<string> notes)
		{
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) throw new OperationCanceledException("Cancelled while saving open scenes.");
			WorldEditorAssets.EnsureFolder(Folder);
			List<Stood> stood = Buildings(notes);
			Baker(notes);

			var plots = stood.Where(s => s.Floored).Select(s => s.Plot).ToList();
			List<ScenePath> ways = HarrowsEndGround.Ways(plots);
			SceneGenerationResult cut = Cut(stood, plots, ways, notes);

			Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
			Strip(scene);
			Settings(scene);
			Stage(scene);
			Boundary(scene);
			HarrowsEndSmoke.Raise(scene);
			HarrowsEndFar.Raise(scene, notes);
			Inhabitants(scene, notes);
			Navigation(scene, notes);
			EditorSceneManager.SaveScene(scene);

			// The ground's textures, then what grows, which takes its colours from them.
			TerrainArrayBaker.BakeScene(scene, false);
			var terrains = Of<Terrain>(scene).ToList();
			SceneTerrainEvents.RaiseFinished(scene, terrains, notes);
			EditorSceneManager.MarkSceneDirty(scene);
			EditorSceneManager.SaveScene(scene);
			List(scene, cut, notes);
		}

		// ── The buildings' files ──

		/// <summary>One building of the plan with its file.</summary>
		private sealed class Stood
		{
			public VillageBuilding Building;
			public string Path;
			public bool Floored;
			public HarrowsEndGround.Plot Plot;
		}

		private static List<Stood> Buildings(List<string> notes)
		{
			StructureKitSet kits = KitGenerator.Ensure((_, what) => Debug.Log("[Harrow's End] Kits: " + what));
			KitGenerator.Register(kits);
			var models = new KitModels(kits);
			var made = new Dictionary<string, StructureLayout>();
			var all = new List<Stood>();
			foreach (VillageBuilding building in HarrowsEndVillage.Buildings)
			{
				if (!made.TryGetValue(building.File, out StructureLayout layout))
				{
					StructureBuilt built = StructureGenerator.Make(building.Spec, building.Type, building.Style, kits, models.Model);
					layout = StructureLayout.Of(built, kits, Vector3.zero, models.Model);
					layout.name = building.File;
					layout = StructureAssets.Save(layout, $"{BuildingFolder}/{building.File}.asset");
					made.Add(building.File, layout);
				}
				Bounds size = layout.Bounds;
				bool floored = building.At != Vector3.zero && (building.Name.Contains("House") || building.Name.Contains("Barn") || building.Name.Contains("Farm") || building.Name == "Militia Chapel" || building.Name == "Burning Mill");
				Vector3 middle = building.At + Quaternion.Euler(0f, building.Yaw, 0f) * size.center;
				all.Add(new Stood
				{
					Building = building, Path = AssetDatabase.GetAssetPath(layout), Floored = floored,
					// Without the eaves; a mill's sails reach far beyond its walls.
					Plot = new HarrowsEndGround.Plot
					{
						At = building.Name == "Burning Mill" ? new Vector2(building.At.x, building.At.z) : new Vector2(middle.x, middle.z), Yaw = building.Yaw,
						Half = building.Name == "Burning Mill" ? new Vector2(4.4f, 4.4f) : new Vector2(Mathf.Max(1f, size.extents.x - 0.8f), Mathf.Max(1f, size.extents.z - 0.8f)),
					},
				});
			}
			// Buildings the plan no longer has.
			foreach (string guid in AssetDatabase.FindAssets("t:StructureLayout", new[] { BuildingFolder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (all.All(s => s.Path != path)) AssetDatabase.DeleteAsset(path);
			}
			AssetDatabase.SaveAssets();
			notes.Add($"Buildings: {all.Count} from {made.Count} files.");
			return all;
		}

		// ── The land ──

		private static SceneGenerationResult Cut(List<Stood> stood, List<HarrowsEndGround.Plot> plots, List<ScenePath> ways, List<string> notes)
		{
			WorldAtlasScene beside = WorldAtlasScene.Find(Neighbour);
			if (beside == null || beside.Body == null) throw new InvalidOperationException($"There is no atlas entry for '{Neighbour}' to lay the village beside.");
			var farmland = AssetDatabase.LoadAssetAtPath<BiomeTemplate>(BiomePath);
			if (farmland == null) throw new FileNotFoundException($"There is no biome at '{BiomePath}'.");

			// The generator cuts into the planet's own folder, and only there replaces what it made: brought back for it, and away again.
			string cutScene = $"{SceneGenerator.WorldFolder(beside.Body)}/{SceneName}.unity", cutFolder = SceneGenerator.TerrainFolder(beside.Body, SceneName);
			if (File.Exists(ScenePath)) Move(ScenePath, cutScene);
			if (AssetDatabase.IsValidFolder(TerrainFolder)) Move(TerrainFolder, cutFolder);
			bool again = File.Exists(cutScene);
			if (!again && AssetDatabase.IsValidFolder(cutFolder)) AssetDatabase.DeleteAsset(cutFolder);

			var request = new SceneGenerationRequest
			{
				SceneName = SceneName, Body = beside.Body, Layer = beside.Layer, Latitude = beside.Latitude, Longitude = beside.Longitude, HeadingDegrees = Heading, RadiusKm = HarrowsEndFar.RadiusKm,
				SizeKm = Vector2.one * (HarrowsEndLand.SizeMetres / 1000f), FineDetail = false, Erosion = false, Rivers = false, ReplaceExisting = again, SceneryOnly = true,
				BiomeOverrides = SceneBiomeOverrides.Of(new List<BiomeOverride> { new BiomeOverride { From = null, To = farmland } }),
				Reshape = (x, z, _) => HarrowsEndVillage.Ground(x, z),
				Ceiling = (x, z) => HarrowsEndVillage.Ground(x, z) + 0.02f,
			};
			request.KeepClear.AddRange(HarrowsEndGround.Clear(plots));
			request.Ways.AddRange(ways);
			request.Furnish = (scene, result) =>
			{
				Raise(scene, stood);
				HarrowsEndGround.Sow(Of<Terrain>(scene), AssetDatabase.LoadAssetAtPath<BiomeTemplate>(BiomePath), plots, ways, notes);
			};
			SceneGenerationResult cut;
			try
			{
				cut = SceneGenerator.Generate(request);
			}
			finally
			{
				if (File.Exists(cutScene))
				{
					// Nothing of it may be open while it moves.
					EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
					Move(cutScene, ScenePath);
					if (AssetDatabase.IsValidFolder(cutFolder)) Move(cutFolder, TerrainFolder);
				}
			}
			notes.AddRange(cut.Notes);
			if (!cut.Success) throw new InvalidOperationException("The land could not be cut: " + cut.Problem);
			return cut;
		}

		internal static void Move(string from, string to)
		{
			string problem = AssetDatabase.MoveAsset(from, to);
			if (!string.IsNullOrEmpty(problem)) throw new IOException($"'{from}' could not be moved to '{to}': {problem}");
		}

		/// <summary>Stands the buildings, and the boxes nobody sees, in the scene.</summary>
		private static void Raise(Scene scene, List<Stood> stood)
		{
			Transform root = Root(scene, VillageRoot);
			foreach (Stood one in stood)
			{
				var layout = AssetDatabase.LoadAssetAtPath<StructureLayout>(one.Path);
				var home = new GameObject(one.Building.Name);
				// It must know what it is before it wakes.
				home.SetActive(false);
				home.transform.SetParent(root, false);
				home.transform.SetPositionAndRotation(one.Building.At, Quaternion.Euler(0f, one.Building.Yaw, 0f));
				var building = home.AddComponent<StructureBuilding>();
				building.Design = layout;
				building.SolidLayer = SolidLayer;
				building.Hollow = one.Building.Hollow;
				home.SetActive(true);
			}
			var boxes = new GameObject("Boxes").transform;
			boxes.SetParent(root, false);
			foreach (VillageBox box in HarrowsEndVillage.Boxes)
			{
				var host = new GameObject(box.Name) { layer = box.Guard ? GuardLayer : SolidLayer };
				host.transform.SetParent(boxes, false);
				host.transform.SetPositionAndRotation(box.Centre, Quaternion.AngleAxis(box.Yaw, Vector3.up) * Quaternion.AngleAxis(box.Tilt, Vector3.right) * Quaternion.AngleAxis(box.Roll, Vector3.forward));
				host.AddComponent<BoxCollider>().size = box.Size;
			}
		}

		// ── In the scene ──

		internal static IEnumerable<T> Of<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

		internal static Transform Root(Scene scene, string name)
		{
			GameObject root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
			if (root != null) UnityEngine.Object.DestroyImmediate(root);
			root = new GameObject(name);
			SceneManager.MoveGameObjectToScene(root, scene);
			return root.transform;
		}

		/// <summary>Takes out the walker and the camera the generator stands in every scene.</summary>
		internal static void Strip(Scene scene)
		{
			var gone = new HashSet<GameObject>();
			foreach (Component part in Of<Component>(scene))
			{
				if (part == null) continue;
				if (part is Camera camera && camera.CompareTag("MainCamera") || part is AudioListener || (part.GetType().Namespace ?? "").StartsWith("FishMMO.TestHarness", StringComparison.Ordinal)) gone.Add(part.gameObject);
			}
			foreach (GameObject one in gone) if (one != null) UnityEngine.Object.DestroyImmediate(one);
		}

		private static void Settings(Scene scene)
		{
			WorldSceneSettings settings = Of<WorldSceneSettings>(scene).FirstOrDefault();
			if (settings == null) throw new InvalidOperationException("The cut has no world scene settings.");
			settings.MaxClients = WorldSceneSettings.MaximumClientsPerScene;
			EditorUtility.SetDirty(settings);
			// A river in its bed, not the sea it is made of: no tide over the pier, and only what a light breeze raises on it.
			WaterEnvironment river = Of<WaterEnvironment>(scene).FirstOrDefault();
			if (river == null) throw new InvalidOperationException("The cut has no river.");
			river.DriveTide = false;
			river.DriveStorms = false;
			river.SwellMetres = 0f;
			river.FallbackFetchKm = 0.5f;
			river.Fetch = 0.35f;
			river.WindOverride = 2.2f;
			river.HeadingOverride = 200f;
			EditorUtility.SetDirty(river);
		}

		private static void Stage(Scene scene)
		{
			Transform root = Root(scene, StageRoot);
			var stage = root.gameObject.AddComponent<TutorialStage>();
			Transform Group(string name)
			{
				var group = new GameObject(name).transform;
				group.SetParent(root, false);
				return group;
			}
			Transform Place(Transform under, string name, Vector3 at, Quaternion turn)
			{
				var place = new GameObject(name).transform;
				place.SetParent(under, false);
				place.SetPositionAndRotation(at, turn);
				return place;
			}
			TutorialMarker Mark(Transform under, Spot spot) => new TutorialMarker { Id = spot.Id, Place = Place(under, spot.Id, spot.At, Quaternion.Euler(0f, spot.Yaw, 0f)), Radius = spot.Radius };

			Transform markers = Group("Markers"), ledges = Group("Ledges"), way = Group("Way"), opening = Group("Opening Film"), leaving = Group("Leaving Film");
			stage.Markers = HarrowsEndPlan.Markers.ConvertAll(spot => Mark(markers, spot));
			stage.Ledges = HarrowsEndPlan.Ledges.ConvertAll(spot => Mark(ledges, spot));
			stage.FallMetres = HarrowsEndPlan.FallMetres;
			for (int i = 0; i < HarrowsEndPlan.Way.Count; i++)
			{
				Vector3 at = HarrowsEndPlan.Way[i], on = i + 1 < HarrowsEndPlan.Way.Count ? HarrowsEndPlan.Way[i + 1] - at : at - HarrowsEndPlan.Way[i - 1];
				on.y = 0f;
				stage.Way.Add(Place(way, "Way " + (i + 1), at, Quaternion.LookRotation(on)));
			}
			List<Transform> Film(Transform under, List<Shot> shots)
			{
				var film = new List<Transform>();
				for (int i = 0; i < shots.Count; i++) film.Add(Place(under, "Shot " + (i + 1), shots[i].Eye, Quaternion.LookRotation(shots[i].At - shots[i].Eye)));
				return film;
			}
			stage.OpeningShots = Film(opening, HarrowsEndPlan.Opening);
			stage.LeavingShots = Film(leaving, HarrowsEndPlan.Leaving);

			StructureBuilding ferry = Of<StructureBuilding>(scene).First(b => b.name == HarrowsEndVillage.Ferry.Name);
			stage.LeavingVessel = ferry.transform;
			stage.LeavingVesselTo = Place(leaving, "Ferry's Landing", HarrowsEndPlan.FerryTo, ferry.transform.rotation);
			stage.LeavingSeat = Place(ferry.transform, "Seat", ferry.transform.TransformPoint(HarrowsEndPlan.Seat), Quaternion.Euler(0f, 90f, 0f));
			EditorUtility.SetDirty(stage);

			Spot start = HarrowsEndPlan.Markers[0];
			var respawn = new GameObject(HarrowsEndPlan.StartName);
			SceneManager.MoveGameObjectToScene(respawn, scene);
			respawn.transform.SetPositionAndRotation(start.At + Vector3.up * 0.1f, Quaternion.Euler(0f, start.Yaw, 0f));
			respawn.AddComponent<CharacterRespawnPosition>();
		}

		private static void Boundary(Scene scene)
		{
			foreach (SceneBoundary old in Of<SceneBoundary>(scene).ToList()) UnityEngine.Object.DestroyImmediate(old.gameObject);
			var host = new GameObject("Scene Boundary");
			SceneManager.MoveGameObjectToScene(host, scene);
			host.transform.position = new Vector3(0f, 100f, 0f);
			host.AddComponent<SceneBoundary>().BoundarySize = new Vector3(HarrowsEndLand.SizeMetres, 900f, HarrowsEndLand.SizeMetres);
		}

		// ── The people ──

		private static void Baker(List<string> notes)
		{
			var potion = AssetDatabase.LoadAssetAtPath<BaseItemTemplate>(PotionPath);
			if (potion == null) throw new FileNotFoundException($"There is no potion at '{PotionPath}'.");
			var baker = AssetDatabase.LoadAssetAtPath<MerchantTemplate>(BakerPath);
			if (baker == null)
			{
				WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(BakerPath).Replace('\\', '/'));
				baker = ScriptableObject.CreateInstance<MerchantTemplate>();
				baker.Description = "Sells what is left, and buys what you found.";
				baker.Abilities = new List<AbilityTemplate>();
				baker.AbilityEvents = new List<AbilityEvent>();
				baker.PremadeAbilities = new List<PremadeAbilityTemplate>();
				baker.Items = new List<BaseItemTemplate>();
				AssetDatabase.CreateAsset(baker, BakerPath);
			}
			// Its stock may have been added to since.
			if (!baker.Items.Contains(potion)) baker.Items.Add(potion);
			baker.BuysItems = true;
			EditorUtility.SetDirty(baker);
			AssetDatabase.SaveAssets();
			WorldEditorAssets.RegisterAddressable(baker);

			if (AssetDatabase.LoadAssetAtPath<GameObject>(BakerPrefabPath) == null)
			{
				NPCRecipe recipe = NPCPrefabFactory.RecipeFrom(AssetDatabase.LoadAssetAtPath<GameObject>(MerchantPath));
				if (recipe == null) throw new InvalidOperationException($"'{MerchantPath}' is no merchant.");
				recipe.Name = Path.GetFileNameWithoutExtension(BakerPrefabPath);
				recipe.Folder = Path.GetDirectoryName(BakerPrefabPath).Replace('\\', '/');
				recipe.MerchantTemplate = baker;
				recipe.RegisterAddressable = true;
				WorldEditorAssets.EnsureFolder(recipe.Folder);
				if (NPCPrefabFactory.Create(recipe) == null) throw new InvalidOperationException("The baker could not be made.");
			}
			AssetDatabase.SaveAssets();
			notes.Add($"The baker sells {baker.Items.Count} thing(s).");
		}

		private static void Inhabitants(Scene scene, List<string> notes)
		{
			Transform root = Root(scene, PeopleRoot);
			Spot Marker(string id) => HarrowsEndPlan.Markers.First(m => m.Id == id);
			Spawner(root, "Harrow's End Baker", BakerPrefabPath, Marker("Merchant").At, Marker("Merchant").Yaw);
			Spawner(root, "Harrow's End Hedge Mage", CrafterPath, Marker("Crafter").At, Marker("Crafter").Yaw);
			int villagers = 0;
			foreach ((float x, float z, float yaw) in new[] { (57.2f, 3.9f, 110f), (61.6f, 3.7f, 250f) })
			{
				Spawner(root, "Harrow's End Villager " + ++villagers, VillagerPath, new Vector3(x, HarrowsEndVillage.Ground(x, z), z), yaw);
			}
			notes.Add($"People: a baker, a hedge mage and {villagers} villagers.");
		}

		internal static void Spawner(Transform root, string name, string prefabPath, Vector3 at, float yaw)
		{
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
			NetworkSystemObject networked = prefab != null ? prefab.GetComponent<NetworkSystemObject>() : null;
			if (networked == null) throw new InvalidOperationException($"'{prefabPath}' is nobody who could be spawned.");
			var host = new GameObject(name) { tag = ObjectSpawner.EditorOnlyTag };
			host.transform.SetParent(root, false);
			host.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
			var spawner = host.AddComponent<ObjectSpawner>();
			spawner.Spawnables = new List<SpawnableSettings> { new NPCSpawnableSettings { NetworkObject = networked, SpawnChance = 1f } };
			spawner.MaxSpawnCount = spawner.InitialSpawnCount = 1;
			spawner.SpawnType = ObjectSpawnType.Linear;
			spawner.RandomSpawnPosition = false;
			spawner.BoundingBoxSize = new Vector3(1f, 8f, 1f);
			EditorUtility.SetDirty(spawner);
		}

		// ── Where the enemies walk ──

		private static void Navigation(Scene scene, List<string> notes)
		{
			using (new Standing(scene))
			{
				var area = new Bounds(new Vector3(40.5f, 4f, 0f), new Vector3(60f, 14f, 23f));
				if (!SceneNavMeshBaker.Bake(scene, notes, true, 0.1f, area: area)) throw new InvalidOperationException("There is no ground to walk on.");
			}
		}

		/// <summary>The scene's buildings stand while this is held: in batch mode they do not by themselves.</summary>
		internal sealed class Standing : IDisposable
		{
			private readonly List<StructureBuilding> raised = new List<StructureBuilding>();

			public Standing(Scene scene)
			{
				foreach (StructureBuilding building in Of<StructureBuilding>(scene))
				{
					building.Raise(true);
					raised.Add(building);
				}
				Physics.SyncTransforms();
			}

			public void Dispose()
			{
				foreach (StructureBuilding building in raised) if (building != null) building.Lower();
			}
		}

		// ── The lists a world scene stands in ──

		private static void List(Scene scene, SceneGenerationResult cut, List<string> notes)
		{
			WorldAtlasScene beside = WorldAtlasScene.Find(Neighbour);
			WorldAtlasScene entry = WorldAtlasScene.Find(SceneName);
			if (entry == null) entry = WorldEditorAssets.Create<WorldAtlasScene>(WorldEditorAssets.ScenesFolder, SceneName);
			entry.SceneName = SceneName;
			entry.Placed = true;
			entry.Body = beside.Body;
			entry.Layer = beside.Layer;
			entry.Latitude = beside.Latitude;
			entry.Longitude = beside.Longitude;
			entry.HeadingDegrees = Heading;
			entry.SizeKm = Vector2.one * (HarrowsEndLand.SizeMetres / 1000f);
			entry.CutRadiusKm = (float)cut.RadiusKm;
			entry.BiomeMap = AssetDatabase.FindAssets("t:" + nameof(SceneBiomeMap), new[] { TerrainFolder }).Select(guid => AssetDatabase.LoadAssetAtPath<SceneBiomeMap>(AssetDatabase.GUIDToAssetPath(guid))).FirstOrDefault();
			// The same morning for everybody, whenever they come.
			entry.TimeMode = SceneTimeMode.Fixed;
			entry.FixedTimeOfDay01 = Dawn;
			entry.OverrideSunLatitude = true;
			entry.SunLatitude = 12f;
			entry.Weather = WeatherSceneMode.None;
			entry.WeatherDirector = false;
			entry.MaxClients = WorldSceneSettings.MaximumClientsPerScene;
			EditorUtility.SetDirty(entry);
			AssetDatabase.SaveAssets();
			WorldAtlasScene.EditorLookup.Invalidate();

			BoundaryGlassAssets.Ensure();
			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
			WorldEditorAssets.RegisterAddressable(entry);
			var wrote = AssetDatabase.FindAssets("", new[] { TerrainFolder, BuildingFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
				.Append(AssetDatabase.GetAssetPath(entry)).Concat(HarrowsEndSmoke.Files).Concat(HarrowsEndFar.Files).ToList();
			int registered = AddressablesDashboard.RegisterSceneAssets(AddressableAssetSettingsDefaultObject.Settings, ScenePath, wrote);
			AssetDatabase.SaveAssets();
			notes.Add($"Registered {registered} asset(s) in Addressables.");
			NetworkedSceneFinish.Verify(scene, notes);
			NetworkedSceneFinish.FinishCut(notes);
			WorldAtlasScene.EditorLookup.Invalidate();
			Details(notes);
		}

		/// <summary>Writes the scene into the world scene details. Every scene is read again for it, and the other ones' entries stay as they were.</summary>
		internal static void Details(List<string> notes, string sceneName = SceneName)
		{
			var cache = AssetDatabase.LoadAssetAtPath<WorldSceneDetailsCache>(WorldSceneDetailsCache.CACHE_FULL_PATH);
			WorldSceneDetailsCache before = cache != null ? UnityEngine.Object.Instantiate(cache) : null;
			if (before != null) before.hideFlags = HideFlags.HideAndDontSave;
			if (!WorldSceneDetailsCacheBuilder.Rebuild()) notes.Add("The world scene details could not be rebuilt completely; see the log.");
			if (before == null) return;
			cache = AssetDatabase.LoadAssetAtPath<WorldSceneDetailsCache>(WorldSceneDetailsCache.CACHE_FULL_PATH);
			if (!cache.Scenes.TryGetValue(sceneName, out WorldSceneDetails mine)) throw new InvalidOperationException("The world scene details did not take the scene.");
			string name = cache.name;
			// Into the copy first: copying back writes over the very objects the cache holds, this entry's among them.
			before.Scenes[sceneName] = mine;
			EditorUtility.CopySerialized(before, cache);
			cache.name = name;
			cache.hideFlags = HideFlags.None;
			EditorUtility.SetDirty(cache);
			AssetDatabase.SaveAssets();
			UnityEngine.Object.DestroyImmediate(before);
		}
	}
}
