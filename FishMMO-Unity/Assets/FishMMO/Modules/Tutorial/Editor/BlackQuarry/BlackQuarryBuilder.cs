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
	/// Makes the Orc tutorial's scene, the Black Quarry: the land cut to its plan, the rock and the lava, what the slavers
	/// built, the eruption over it, the places the steps speak of, the people, and its entries in every list a world scene
	/// stands in.
	/// </summary>
	/// <remarks>Made again it is the same scene: files are filled anew, not replaced, wherever something may point at them.</remarks>
	public static class BlackQuarryBuilder
	{
		public const string SceneName = BlackQuarryPlan.SceneName;
		public const string Folder = "Assets/Scenes/WorldScene/Tutorial";
		public const string ScenePath = Folder + "/" + SceneName + ".unity";
		public const string TerrainFolder = Folder + "/" + SceneName + " Terrain";
		public const string BuildingFolder = Folder + "/" + SceneName + " Buildings";
		public const string SmugglerPath = "Assets/FishMMO/Modules/Tutorial/Templates/NPCs/Black Quarry Smuggler.asset";
		public const string ArmourPostPath = "Assets/FishMMO/Modules/Tutorial/Templates/Armour Post.prefab";
		private const string PeopleFolder = "Assets/Prefabs/Shared/Entity/NPCs/Interactables/Human/Merchants/Tutorial/";
		public const string SmugglerPrefabPath = PeopleFolder + "Black Quarry Smuggler.prefab";
		public const string ShamanPrefabPath = PeopleFolder + "Black Quarry Shaman.prefab";

		/// <summary>The root everything built stands under, and the roots of the rest.</summary>
		public const string QuarryRoot = "Quarry", StageRoot = "Tutorial Stage", PeopleRoot = "People";

		/// <summary>Whose planet and coast it lies on.</summary>
		private const string Neighbour = "Moron 2";

		private const string BiomePath = "Assets/FishMMO/Modules/WorldSimulation/Templates/Biomes/Volcanic.asset";
		private const string RacePath = "Assets/FishMMO/Templates/Entity/Races/Humanoid/Orc.asset";
		private const string People = "Assets/Prefabs/Shared/Entity/NPCs/";
		private const string MerchantPath = People + "Interactables/Human/Merchants/GeneralGoods/HumanGeneralMerchant.prefab";
		private const string CrafterPath = People + "Interactables/Human/AbilityCrafter/HumanAbilityCrafter.prefab";
		private const string FreedPath = People + "Generated/Orc/an orc townsperson.prefab";
		private const string PotionPath = "Assets/FishMMO/Modules/Items/Templates/Consumables/Minor Healing Potion.asset";

		/// <summary>A low sun over the terrace the way leaves from, a little to the south, so that the ancestors' faces are lit.</summary>
		private const float Dusk = 0.70f, Heading = 0f, Latitude = 8f;

		/// <summary>The view, spells and bodies all stop at solid things; bodies alone stop at the ends of the way.</summary>
		internal const int SolidLayer = HarrowsEndBuilder.SolidLayer, GuardLayer = HarrowsEndBuilder.GuardLayer;

		/// <summary><c>-executeMethod FishMMO.Tutorials.BlackQuarryBuilder.Build</c>. From the Dashboard it leaves the editor open.</summary>
		[DashboardTool(DashboardToolAttribute.Maintenance, "Build The Black Quarry", Section = "Tutorial", Order = 11,
			Confirm = "Cuts the Orc tutorial's scene again. What was changed by hand in it is lost. Continue?",
			Tooltip = "Makes the Orc tutorial's scene from its plan and checks that it can be walked from end to end.")]
		public static void Build()
		{
			bool sound = Make();
			if (Application.isBatchMode) EditorApplication.Exit(sound ? 0 : 1);
		}

		/// <summary>Builds and then takes the pictures in the same run: <c>-executeMethod FishMMO.Tutorials.BlackQuarryBuilder.BuildAndShoot</c>, without -quit.</summary>
		public static void BuildAndShoot()
		{
			Make();
			if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) EditorApplication.Exit(1);
			else BlackQuarryShots.Run();
		}

		/// <summary>Makes the scene and checks it; false when something is wrong, which the log then says.</summary>
		internal static bool Make()
		{
			var notes = new List<string>();
			bool sound = false;
			try
			{
				Make(notes);
				List<string> problems = BlackQuarryCheck.Problems();
				notes.AddRange(BlackQuarryCheck.Measured);
				foreach (string problem in problems) Debug.LogError($"[Black Quarry] {problem}");
				notes.AddRange(problems.Select(p => "WRONG: " + p));
				notes.Add(problems.Count == 0 ? "Checked: nothing is wrong." : $"Checked: {problems.Count} thing(s) wrong.");
				sound = problems.Count == 0;
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
				notes.Add("FAILED: " + ex.Message);
			}
			Debug.Log("[Black Quarry]\n  " + string.Join("\n  ", notes));
			return sound;
		}

		private static void Make(List<string> notes)
		{
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) throw new OperationCanceledException("Cancelled while saving open scenes.");
			WorldEditorAssets.EnsureFolder(Folder);
			List<(VillageBuilding Building, string Path)> stood = Buildings(notes);
			BlackQuarryArmour.Make(notes);
			Smuggler(notes);
			SceneGenerationResult cut = Cut(stood, notes);

			Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
			Strip(scene);
			BlackQuarryMeshes.Raise(scene, notes);
			Settings(scene);
			BlackQuarryFire.Raise(scene, notes);
			Stage(scene);
			Boundary(scene);
			Inhabitants(scene, notes);
			Navigation(scene, notes);
			EditorSceneManager.SaveScene(scene);

			// The ground's textures, then what grows, which takes its colours from them.
			TerrainArrayBaker.BakeScene(scene, false);
			var terrains = HarrowsEndBuilder.Of<Terrain>(scene).ToList();
			SceneTerrainEvents.RaiseFinished(scene, terrains, notes);
			EditorSceneManager.MarkSceneDirty(scene);
			EditorSceneManager.SaveScene(scene);
			List(scene, cut, notes);
		}

		// ── The buildings' files ──

		private static List<(VillageBuilding, string)> Buildings(List<string> notes)
		{
			StructureKitSet kits = KitGenerator.Ensure((_, what) => Debug.Log("[Black Quarry] Kits: " + what));
			KitGenerator.Register(kits);
			var models = new KitModels(kits);
			var made = new Dictionary<string, string>();
			var all = new List<(VillageBuilding, string)>();
			foreach (VillageBuilding building in BlackQuarrySite.Buildings)
			{
				if (!made.TryGetValue(building.File, out string path))
				{
					StructureBuilt built = StructureGenerator.Make(building.Spec, building.Type, building.Style, kits, models.Model);
					StructureLayout layout = StructureLayout.Of(built, kits, Vector3.zero, models.Model);
					layout.name = building.File;
					// The lava's own light is given off by the works that stand round it: the game lights both from one list.
					var lights = (List<SceneEmitter>)layout.Lights;
					lights.AddRange(Fires(lights));
					if (building.Name == BlackQuarrySite.LavaLit) lights.AddRange(LavaLights());
					layout = StructureAssets.Save(layout, $"{BuildingFolder}/{building.File}.asset");
					made.Add(building.File, path = AssetDatabase.GetAssetPath(layout));
				}
				all.Add((building, path));
			}
			// Buildings the plan no longer has.
			foreach (string guid in AssetDatabase.FindAssets("t:StructureLayout", new[] { BuildingFolder }))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (!made.ContainsValue(path)) AssetDatabase.DeleteAsset(path);
			}
			AssetDatabase.SaveAssets();
			notes.Add($"Buildings: {all.Count} from {made.Count} files.");
			return all;
		}

		/// <summary>
		/// Baskets heaped with coals: the game dims every fire by day, and under this cloud it is never day. Each burns with
		/// the light of its coals besides, which does not dim.
		/// </summary>
		private static List<SceneEmitter> Fires(List<SceneEmitter> lights)
		{
			var coals = new List<SceneEmitter>();
			foreach (SceneEmitter light in lights)
			{
				if (light.Kind != SceneEmitterKind.Fire) continue;
				coals.Add(new SceneEmitter
				{
					Kind = SceneEmitterKind.Magma, Position = light.Position + Vector3.up * 0.35f, Reach = 17f, Seed = SceneMagma.Seed(light.Seed, 1.6f, SceneMagmaBody.River),
				});
			}
			return coals;
		}

		private static IEnumerable<SceneEmitter> LavaLights()
		{
			uint number = 0;
			SceneEmitter Over(float x, float z, float y, float half, SceneMagmaBody body, float reach) => new SceneEmitter
			{
				Kind = SceneEmitterKind.Magma, Position = new Vector3(x, y + SceneMagma.RiseFor(body, half), z), Seed = SceneMagma.Seed(++number * 7919u, half, body), Reach = reach,
			};
			foreach ((float x, float z) in new[] { (-112f, 7f), (-108f, -9f), (-93f, -8f), (-88f, 9f), (-72f, -8.5f), (-65f, 8.5f), (-52f, -7.5f), (-45f, 8f) }) yield return Over(x, z, BlackQuarryLand.Lava, 8.6f, SceneMagmaBody.Lake, 38f);
			// Where the stream comes down into the lake.
			yield return Over(-75f, 25f, BlackQuarryLand.Lava + 5f, 3f, SceneMagmaBody.Fall, 30f);
			// And along both streams on their way down the mountain.
			foreach (Vector2[] stream in BlackQuarryLand.Streams)
			{
				float on = 0f;
				for (int i = 1; i < stream.Length; i++)
				{
					float length = Vector2.Distance(stream[i - 1], stream[i]);
					for (; on < length; on += 24f)
					{
						Vector2 at = Vector2.Lerp(stream[i - 1], stream[i], on / length);
						yield return Over(at.x, at.y, BlackQuarrySite.Ground(at.x, at.y) + 1.6f, 2.6f, SceneMagmaBody.River, 26f);
					}
					on -= length;
				}
			}
		}

		// ── The land ──

		private static SceneGenerationResult Cut(List<(VillageBuilding, string)> stood, List<string> notes)
		{
			WorldAtlasScene beside = WorldAtlasScene.Find(Neighbour);
			if (beside == null || beside.Body == null) throw new InvalidOperationException($"There is no atlas entry for '{Neighbour}' to lay the quarry beside.");
			var volcanic = AssetDatabase.LoadAssetAtPath<BiomeTemplate>(BiomePath);
			if (volcanic == null) throw new FileNotFoundException($"There is no biome at '{BiomePath}'.");

			// The generator cuts into the planet's own folder, and only there replaces what it made: brought back for it, and away again.
			string cutScene = $"{SceneGenerator.WorldFolder(beside.Body)}/{SceneName}.unity", cutFolder = SceneGenerator.TerrainFolder(beside.Body, SceneName);
			if (File.Exists(ScenePath)) Move(ScenePath, cutScene);
			if (AssetDatabase.IsValidFolder(TerrainFolder)) Move(TerrainFolder, cutFolder);
			bool again = File.Exists(cutScene);
			if (!again && AssetDatabase.IsValidFolder(cutFolder)) AssetDatabase.DeleteAsset(cutFolder);

			var request = new SceneGenerationRequest
			{
				SceneName = SceneName, Body = beside.Body, Layer = beside.Layer, Latitude = beside.Latitude, Longitude = beside.Longitude, HeadingDegrees = Heading,
				SizeKm = Vector2.one * (BlackQuarryLand.SizeMetres / 1000f), FineDetail = false, Erosion = false, Rivers = false, ReplaceExisting = again, SceneryOnly = true,
				BiomeOverrides = SceneBiomeOverrides.Of(new List<BiomeOverride> { new BiomeOverride { From = null, To = volcanic } }),
				Reshape = (x, z, _) => BlackQuarrySite.Ground(x, z),
				Ceiling = (x, z) => BlackQuarrySite.Ground(x, z) + 0.02f,
			};
			request.KeepClear.AddRange(BlackQuarryGround.Clear());
			request.Ways.AddRange(BlackQuarryGround.Ways());
			request.Furnish = (scene, result) =>
			{
				Raise(scene, stood);
				var tiles = HarrowsEndBuilder.Of<Terrain>(scene).ToList();
				BlackQuarryGround.Dust(tiles, notes);
				// The scene's list of grounds takes in the new ones, and the tile says again which it wears.
				TerrainTileLayerSync.Compact(scene, tiles, notes);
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

		private static void Move(string from, string to)
		{
			string problem = AssetDatabase.MoveAsset(from, to);
			if (!string.IsNullOrEmpty(problem)) throw new IOException($"'{from}' could not be moved to '{to}': {problem}");
		}

		/// <summary>Stands the buildings, and the boxes nobody sees, in the scene.</summary>
		private static void Raise(Scene scene, List<(VillageBuilding Building, string Path)> stood)
		{
			Transform root = Root(scene, QuarryRoot);
			foreach ((VillageBuilding plan, string path) in stood)
			{
				var home = new GameObject(plan.Name);
				// It must know what it is before it wakes.
				home.SetActive(false);
				home.transform.SetParent(root, false);
				home.transform.SetPositionAndRotation(plan.At, Quaternion.Euler(0f, plan.Yaw, 0f));
				var building = home.AddComponent<StructureBuilding>();
				building.Design = AssetDatabase.LoadAssetAtPath<StructureLayout>(path);
				building.SolidLayer = SolidLayer;
				building.Hollow = plan.Hollow;
				home.SetActive(true);
			}
			var boxes = new GameObject("Boxes").transform;
			boxes.SetParent(root, false);
			foreach (VillageBox box in BlackQuarrySite.Boxes)
			{
				var host = new GameObject(box.Name) { layer = box.Guard ? GuardLayer : SolidLayer };
				host.transform.SetParent(boxes, false);
				host.transform.SetPositionAndRotation(box.Centre, Quaternion.AngleAxis(box.Yaw, Vector3.up) * Quaternion.AngleAxis(box.Tilt, Vector3.right) * Quaternion.AngleAxis(box.Roll, Vector3.forward));
				host.AddComponent<BoxCollider>().size = box.Size;
			}
		}

		// ── In the scene ──

		/// <summary>A root of that name with nothing in it; one that was there goes.</summary>
		internal static Transform Root(Scene scene, string name)
		{
			GameObject root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
			if (root != null) UnityEngine.Object.DestroyImmediate(root);
			root = new GameObject(name);
			SceneManager.MoveGameObjectToScene(root, scene);
			return root.transform;
		}

		/// <summary>Takes out the walker and the camera the generator stands in every scene.</summary>
		private static void Strip(Scene scene)
		{
			var gone = new HashSet<GameObject>();
			foreach (Component part in HarrowsEndBuilder.Of<Component>(scene))
			{
				if (part == null) continue;
				if (part is Camera camera && camera.CompareTag("MainCamera") || part is AudioListener || (part.GetType().Namespace ?? "").StartsWith("FishMMO.TestHarness", StringComparison.Ordinal)) gone.Add(part.gameObject);
			}
			foreach (GameObject one in gone) if (one != null) UnityEngine.Object.DestroyImmediate(one);
		}

		private static void Settings(Scene scene)
		{
			WorldSceneSettings settings = HarrowsEndBuilder.Of<WorldSceneSettings>(scene).FirstOrDefault();
			if (settings == null) throw new InvalidOperationException("The cut has no world scene settings.");
			settings.MaxClients = WorldSceneSettings.MaximumClientsPerScene;
			EditorUtility.SetDirty(settings);
			// A sound between two shores: no tide over the jetty, and short black waves that carry the fire's light.
			WaterEnvironment sea = HarrowsEndBuilder.Of<WaterEnvironment>(scene).FirstOrDefault();
			if (sea == null) throw new InvalidOperationException("The cut has no sea.");
			sea.DriveTide = false;
			sea.DriveStorms = false;
			sea.SwellMetres = 0.08f;
			sea.FallbackFetchKm = 1.2f;
			sea.Fetch = 0.9f;
			sea.WindOverride = 4.5f;
			sea.HeadingOverride = 235f;
			// Black water: what colour it has it mirrors.
			sea.DriveColor = false;
			EditorUtility.SetDirty(sea);
			foreach (WaterSurface surface in HarrowsEndBuilder.Of<WaterSurface>(scene))
			{
				surface.Material = BlackQuarryMeshes.Sea(surface.Material);
				surface.UnderwaterTint = new Color(0.10f, 0.05f, 0.045f);
				var drawn = surface.GetComponent<MeshRenderer>();
				if (drawn != null) drawn.sharedMaterial = surface.Material;
				EditorUtility.SetDirty(surface);
			}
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
			stage.Markers = BlackQuarryPlan.Markers.ConvertAll(spot => Mark(markers, spot));
			stage.Ledges = BlackQuarryPlan.Ledges.ConvertAll(spot => Mark(ledges, spot));
			stage.FallMetres = BlackQuarryPlan.FallMetres;
			for (int i = 0; i < BlackQuarryPlan.Way.Count; i++)
			{
				Vector3 at = BlackQuarryPlan.Way[i], on = i + 1 < BlackQuarryPlan.Way.Count ? BlackQuarryPlan.Way[i + 1] - at : at - BlackQuarryPlan.Way[i - 1];
				on.y = 0f;
				stage.Way.Add(Place(way, "Way " + (i + 1), at, Quaternion.LookRotation(on)));
			}
			List<Transform> Film(Transform under, List<Shot> shots)
			{
				var film = new List<Transform>();
				for (int i = 0; i < shots.Count; i++) film.Add(Place(under, "Shot " + (i + 1), shots[i].Eye, Quaternion.LookRotation(shots[i].At - shots[i].Eye)));
				return film;
			}
			stage.OpeningShots = Film(opening, BlackQuarryPlan.Opening);
			stage.LeavingShots = Film(leaving, BlackQuarryPlan.Leaving);

			StructureBuilding ship = HarrowsEndBuilder.Of<StructureBuilding>(scene).First(b => b.name == BlackQuarrySite.Longship.Name);
			stage.LeavingVessel = ship.transform;
			stage.LeavingVesselTo = Place(leaving, "Longship's Way", BlackQuarryPlan.ShipTo, ship.transform.rotation);
			stage.LeavingSeat = Place(ship.transform, "Seat", ship.transform.TransformPoint(BlackQuarryPlan.Seat), Quaternion.Euler(0f, 90f, 0f));
			EditorUtility.SetDirty(stage);

			Spot start = BlackQuarryPlan.Markers[0];
			var respawn = new GameObject(BlackQuarryPlan.StartName);
			SceneManager.MoveGameObjectToScene(respawn, scene);
			respawn.transform.SetPositionAndRotation(start.At + Vector3.up * 0.1f, Quaternion.Euler(0f, start.Yaw, 0f));
			respawn.AddComponent<CharacterRespawnPosition>();
		}

		private static void Boundary(Scene scene)
		{
			foreach (SceneBoundary old in HarrowsEndBuilder.Of<SceneBoundary>(scene).ToList()) UnityEngine.Object.DestroyImmediate(old.gameObject);
			var host = new GameObject("Scene Boundary");
			SceneManager.MoveGameObjectToScene(host, scene);
			host.transform.position = new Vector3(0f, 100f, 0f);
			host.AddComponent<SceneBoundary>().BoundarySize = new Vector3(BlackQuarryLand.SizeMetres, 900f, BlackQuarryLand.SizeMetres);
		}

		// ── The people ──

		private static void Smuggler(List<string> notes)
		{
			var potion = AssetDatabase.LoadAssetAtPath<BaseItemTemplate>(PotionPath);
			if (potion == null) throw new FileNotFoundException($"There is no potion at '{PotionPath}'.");
			var smuggler = AssetDatabase.LoadAssetAtPath<MerchantTemplate>(SmugglerPath);
			if (smuggler == null)
			{
				WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(SmugglerPath).Replace('\\', '/'));
				smuggler = ScriptableObject.CreateInstance<MerchantTemplate>();
				smuggler.Description = "Sells what fell off a slaver's ship, and asks nothing about what you bring.";
				smuggler.Abilities = new List<AbilityTemplate>();
				smuggler.AbilityEvents = new List<AbilityEvent>();
				smuggler.PremadeAbilities = new List<PremadeAbilityTemplate>();
				smuggler.Items = new List<BaseItemTemplate>();
				AssetDatabase.CreateAsset(smuggler, SmugglerPath);
			}
			// Its stock may have been added to since.
			if (!smuggler.Items.Contains(potion)) smuggler.Items.Add(potion);
			smuggler.BuysItems = true;
			EditorUtility.SetDirty(smuggler);
			AssetDatabase.SaveAssets();
			WorldEditorAssets.RegisterAddressable(smuggler);
			Person(SmugglerPrefabPath, MerchantPath, smuggler);
			Person(ShamanPrefabPath, CrafterPath, null);
			AssetDatabase.SaveAssets();
			notes.Add($"The smuggler sells {smuggler.Items.Count} thing(s).");
		}

		/// <summary>An orc who does what the one at <paramref name="like"/> does.</summary>
		private static void Person(string path, string like, MerchantTemplate stock)
		{
			if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
			var race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(RacePath);
			if (race == null) throw new FileNotFoundException($"There is no race at '{RacePath}'.");
			NPCRecipe recipe = NPCPrefabFactory.RecipeFrom(AssetDatabase.LoadAssetAtPath<GameObject>(like));
			if (recipe == null) throw new InvalidOperationException($"'{like}' is nobody.");
			recipe.Name = Path.GetFileNameWithoutExtension(path);
			recipe.Folder = Path.GetDirectoryName(path).Replace('\\', '/');
			recipe.Race = race;
			if (stock != null) recipe.MerchantTemplate = stock;
			recipe.RegisterAddressable = true;
			WorldEditorAssets.EnsureFolder(recipe.Folder);
			if (NPCPrefabFactory.Create(recipe) == null) throw new InvalidOperationException($"{recipe.Name} could not be made.");
		}

		private static void Inhabitants(Scene scene, List<string> notes)
		{
			Transform root = Root(scene, PeopleRoot);
			Spot Marker(string id) => BlackQuarryPlan.Markers.First(m => m.Id == id);
			Spawner(root, "Black Quarry Smuggler", SmugglerPrefabPath, Marker("Merchant").At, Marker("Merchant").Yaw);
			Spawner(root, "Black Quarry Shaman", ShamanPrefabPath, Marker("Crafter").At, Marker("Crafter").Yaw);
			int freed = 0;
			foreach ((float x, float z, float yaw) in new[] { (57.2f, 7f, 150f), (60.2f, 6.4f, 215f), (68f, 3.2f, 90f) })
			{
				Spawner(root, "Black Quarry Freed " + ++freed, FreedPath, new Vector3(x, BlackQuarrySite.Ground(x, z), z), yaw);
			}
			notes.Add($"People: a smuggler, a shaman and {freed} freed orcs.");
		}

		private static void Spawner(Transform root, string name, string prefabPath, Vector3 at, float yaw)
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
			using (new HarrowsEndBuilder.Standing(scene))
			{
				var area = new Bounds(new Vector3(43f, 5f, 0f), new Vector3(66f, 12f, 25f));
				if (!SceneNavMeshBaker.Bake(scene, notes, true, 0.1f, area: area)) throw new InvalidOperationException("There is no ground to walk on.");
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
			entry.SizeKm = Vector2.one * (BlackQuarryLand.SizeMetres / 1000f);
			entry.CutRadiusKm = (float)cut.RadiusKm;
			entry.BiomeMap = AssetDatabase.FindAssets("t:" + nameof(SceneBiomeMap), new[] { TerrainFolder }).Select(guid => AssetDatabase.LoadAssetAtPath<SceneBiomeMap>(AssetDatabase.GUIDToAssetPath(guid))).FirstOrDefault();
			// The same evening for everybody, whenever they come.
			entry.TimeMode = SceneTimeMode.Fixed;
			entry.FixedTimeOfDay01 = Dusk;
			entry.OverrideSunLatitude = true;
			entry.SunLatitude = Latitude;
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
				.Append(AssetDatabase.GetAssetPath(entry)).Concat(BlackQuarryMeshes.Files).Concat(BlackQuarryFire.Files).ToList();
			int registered = AddressablesDashboard.RegisterSceneAssets(AddressableAssetSettingsDefaultObject.Settings, ScenePath, wrote);
			AssetDatabase.SaveAssets();
			notes.Add($"Registered {registered} asset(s) in Addressables.");
			NetworkedSceneFinish.Verify(scene, notes);
			NetworkedSceneFinish.FinishCut(notes);
			WorldAtlasScene.EditorLookup.Invalidate();
			Details(notes);
		}

		/// <summary>Writes the scene into the world scene details. Every scene is read again for it, and the other ones' entries stay as they were.</summary>
		private static void Details(List<string> notes)
		{
			var cache = AssetDatabase.LoadAssetAtPath<WorldSceneDetailsCache>(WorldSceneDetailsCache.CACHE_FULL_PATH);
			WorldSceneDetailsCache before = cache != null ? UnityEngine.Object.Instantiate(cache) : null;
			if (before != null) before.hideFlags = HideFlags.HideAndDontSave;
			if (!WorldSceneDetailsCacheBuilder.Rebuild()) notes.Add("The world scene details could not be rebuilt completely; see the log.");
			if (before == null) return;
			cache = AssetDatabase.LoadAssetAtPath<WorldSceneDetailsCache>(WorldSceneDetailsCache.CACHE_FULL_PATH);
			if (!cache.Scenes.TryGetValue(SceneName, out WorldSceneDetails mine)) throw new InvalidOperationException("The world scene details did not take the scene.");
			string name = cache.name;
			// Into the copy first: copying back writes over the very objects the cache holds, this entry's among them.
			before.Scenes[SceneName] = mine;
			EditorUtility.CopySerialized(before, cache);
			cache.name = name;
			cache.hideFlags = HideFlags.None;
			EditorUtility.SetDirty(cache);
			AssetDatabase.SaveAssets();
			UnityEngine.Object.DestroyImmediate(before);
		}
	}
}
