using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using FishMMO.Shared;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Weather;
using FishMMO.Shared.WorldDesign;
using FishMMO.Water;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// Makes the Elf tutorial's scene, The Lantern Boughs: the ravine and the hill of roots cut to its plan, the great trees and
	/// all that hangs in them drawn from its scenery, the places the steps speak of, the people, and its entries in every list
	/// a world scene stands in.
	/// </summary>
	/// <remarks>Made again it is the same scene: files are filled anew, not replaced, wherever something may point at them.</remarks>
	public static class LanternBoughsBuilder
	{
		public const string SceneName = LanternBoughsPlan.SceneName;
		public const string Folder = HarrowsEndBuilder.Folder;
		public const string ScenePath = Folder + "/" + SceneName + ".unity";
		public const string TerrainFolder = Folder + "/" + SceneName + " Terrain";

		public const string SceneryRoot = "Scenery", SolidRoot = "Solid", StageRoot = "Tutorial Stage", PeopleRoot = "People", VesselName = "Leaf Step";

		private const string Templates = "Assets/FishMMO/Modules/Tutorial/Templates";
		public const string GuardianPath = Templates + "/Carved Guardian.prefab";
		public const string HerbalistPath = Templates + "/NPCs/Lantern Boughs Herbalist.asset";
		private const string People = "Assets/Prefabs/Shared/Entity/NPCs/";
		private const string Own = People + "Interactables/Human/Merchants/Tutorial/";
		public const string HerbalistPrefabPath = Own + "Lantern Boughs Herbalist.prefab", ElderPrefabPath = Own + "Lantern Boughs Elder.prefab", SurvivorPrefabPath = Own + "Lantern Boughs Survivor.prefab";

		/// <summary>Whose planet it lies on.</summary>
		private const string Neighbour = "Moron 2";

		private const string BiomePath = "Assets/FishMMO/Modules/WorldSimulation/Templates/Biomes/Forest.asset";
		private const string RacePath = "Assets/FishMMO/Templates/Entity/Races/Humanoid/Elf.asset";
		private const string PotionPath = "Assets/FishMMO/Modules/Items/Templates/Consumables/Minor Healing Potion.asset";

		/// <summary><c>-executeMethod FishMMO.Tutorials.LanternBoughsBuilder.Build</c>. From the Dashboard it leaves the editor open.</summary>
		[DashboardTool(DashboardToolAttribute.Maintenance, "Build The Lantern Boughs", Section = "Tutorial", Order = 11,
			Confirm = "Cuts the Elf tutorial's scene again. What was changed by hand in it is lost. Continue?",
			Tooltip = "Makes the Elf tutorial's scene from its plan and checks that it can be walked from end to end.")]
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
				List<string> problems = LanternBoughsCheck.Problems();
				notes.AddRange(LanternBoughsCheck.Measured);
				foreach (string problem in problems) Debug.LogError($"[Lantern Boughs] {problem}");
				notes.Add(problems.Count == 0 ? "Checked: nothing is wrong." : $"Checked: {problems.Count} thing(s) wrong.");
				sound = problems.Count == 0;
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
				notes.Add("FAILED: " + ex.Message);
			}
			Debug.Log("[Lantern Boughs]\n  " + string.Join("\n  ", notes));
			return sound;
		}

		/// <summary>
		/// <c>-executeMethod FishMMO.Tutorials.LanternBoughsBuilder.Dress</c>: the art, the sky and the scenery again in the scene
		/// that is there, without cutting its land; for changes that move nothing solid.
		/// </summary>
		public static void Dress()
		{
			var notes = new List<string>();
			bool sound = false;
			try
			{
				LanternBoughsArt.Make(notes);
				Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
				LanternBoughsSky.Night night = LanternBoughsSky.Find(Beside(), notes);
				Settings(scene, night, notes);
				Raise(scene, notes);
				Stage(scene);
				EditorSceneManager.MarkSceneDirty(scene);
				EditorSceneManager.SaveScene(scene);
				List<string> problems = LanternBoughsCheck.Problems();
				foreach (string problem in problems) Debug.LogError($"[Lantern Boughs] {problem}");
				notes.Add($"Checked: {problems.Count} thing(s) wrong.");
				sound = problems.Count == 0;
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}
			Debug.Log("[Lantern Boughs]\n  " + string.Join("\n  ", notes));
			if (Application.isBatchMode) EditorApplication.Exit(sound ? 0 : 1);
		}

		private static void Make(List<string> notes)
		{
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) throw new OperationCanceledException("Cancelled while saving open scenes.");
			WorldEditorAssets.EnsureFolder(Folder);
			LanternBoughsArt.Make(notes);
			Guardian(notes);
			LanternBoughsArt.BlightedBoar(notes);
			Folk(notes);

			WorldAtlasScene beside = Beside();
			LanternBoughsSky.Night night = LanternBoughsSky.Find(beside, notes);
			SceneGenerationResult cut = Cut(beside, night, notes);

			Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
			HarrowsEndBuilder.Strip(scene);
			Settings(scene, night, notes);
			Raise(scene, notes);
			Stage(scene);
			Boundary(scene);
			Inhabitants(scene, notes);
			Physics.SyncTransforms();
			var area = new Bounds(new Vector3(40.5f, LanternBoughsLand.Up + 5f, 0f), new Vector3(60f, 14f, 25f));
			if (!SceneNavMeshBaker.Bake(scene, notes, true, 0.1f, area: area)) throw new InvalidOperationException("There is no ground to walk on.");
			EditorSceneManager.SaveScene(scene);

			// The ground's textures, then what grows, which takes its colours from them.
			TerrainArrayBaker.BakeScene(scene, false);
			SceneTerrainEvents.RaiseFinished(scene, HarrowsEndBuilder.Of<Terrain>(scene).ToList(), notes);
			EditorSceneManager.MarkSceneDirty(scene);
			EditorSceneManager.SaveScene(scene);
			List(scene, beside, night, cut, notes);
		}

		// ── The land ──

		private static WorldAtlasScene Beside()
		{
			// Read anew: the entries may have been looked up before the project was wholly there.
			WorldAtlasScene.EditorLookup.Invalidate();
			WorldAtlasScene beside = WorldAtlasScene.Find(Neighbour);
			if (beside == null) beside = AssetDatabase.LoadAssetAtPath<WorldAtlasScene>($"{WorldEditorAssets.ScenesFolder}/{Neighbour}.asset");
			if (beside == null)
			{
				string path = $"{WorldEditorAssets.ScenesFolder}/{Neighbour}.asset";
				UnityEngine.Object there = AssetDatabase.LoadMainAssetAtPath(path);
				var script = there is ScriptableObject kept ? MonoScript.FromScriptableObject(kept) : null;
				Debug.LogWarning($"[Lantern Boughs] '{path}': {(there == null ? "nothing" : there.GetType().FullName)}, type by path {AssetDatabase.GetMainAssetTypeAtPath(path)}, script {(script == null ? "none" : script.name + " of " + script.GetClass())}; {AssetDatabase.FindAssets("t:" + nameof(WorldAtlasScene)).Length} entries found. Read in again.");
				AssetDatabase.ImportAsset(WorldEditorAssets.ScenesFolder, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
				WorldAtlasScene.EditorLookup.Invalidate();
				beside = WorldAtlasScene.Find(Neighbour);
			}
			if (beside == null) throw new InvalidOperationException($"There is no atlas entry for '{Neighbour}' to lay the village beside.");
			if (beside.Body == null) throw new InvalidOperationException($"'{Neighbour}' lies on no body.");
			return beside;
		}

		private static SceneGenerationResult Cut(WorldAtlasScene beside, LanternBoughsSky.Night night, List<string> notes)
		{
			var forest = AssetDatabase.LoadAssetAtPath<BiomeTemplate>(BiomePath);
			if (forest == null) throw new FileNotFoundException($"There is no biome at '{BiomePath}'.");

			// The generator cuts into the planet's own folder, and only there replaces what it made: brought back for it, and away again.
			string cutScene = $"{SceneGenerator.WorldFolder(beside.Body)}/{SceneName}.unity", cutFolder = SceneGenerator.TerrainFolder(beside.Body, SceneName);
			if (File.Exists(ScenePath)) HarrowsEndBuilder.Move(ScenePath, cutScene);
			if (AssetDatabase.IsValidFolder(TerrainFolder)) HarrowsEndBuilder.Move(TerrainFolder, cutFolder);
			bool again = File.Exists(cutScene);
			if (!again && AssetDatabase.IsValidFolder(cutFolder)) AssetDatabase.DeleteAsset(cutFolder);

			var request = new SceneGenerationRequest
			{
				SceneName = SceneName, Body = beside.Body, Layer = beside.Layer, Latitude = beside.Latitude, Longitude = beside.Longitude, HeadingDegrees = night.Heading,
				SizeKm = Vector2.one * (LanternBoughsLand.SizeMetres / 1000f), FineDetail = false, Erosion = false, Rivers = false, ReplaceExisting = again, SceneryOnly = true,
				BiomeOverrides = SceneBiomeOverrides.Of(new List<BiomeOverride> { new BiomeOverride { From = null, To = forest } }),
				Reshape = (x, z, _) => LanternBoughsLand.Height(x, z),
				Ceiling = (x, z) => LanternBoughsLand.Height(x, z) + 0.02f,
			};
			// Its trees are its own.
			request.KeepClear.Add(new PointOfInterestKeepOut { Id = -1, X = 0f, Z = 0f, Radius = LanternBoughsLand.SizeMetres });
			request.Ways.AddRange(Ways());
			request.Furnish = (scene, _) => LanternBoughsGround.Tend(HarrowsEndBuilder.Of<Terrain>(scene), notes);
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
					HarrowsEndBuilder.Move(cutScene, ScenePath);
					if (AssetDatabase.IsValidFolder(cutFolder)) HarrowsEndBuilder.Move(cutFolder, TerrainFolder);
				}
			}
			notes.AddRange(cut.Notes);
			if (!cut.Success) throw new InvalidOperationException("The land could not be cut: " + cut.Problem);
			return cut;
		}

		/// <summary>The trodden way from the roots to the moon gate, and the hall's floor: no grass comes up there.</summary>
		private static List<ScenePath> Ways()
		{
			var ways = new List<ScenePath>();
			void Add(ScenePathSurface surface, float half, float wear, ScenePathPointFlags flags, params float[] corners)
			{
				var points = new List<Vector3>();
				for (int i = 0; i + 1 < corners.Length; i += 2)
				{
					if (i == 0) { points.Add(LanternBoughsPlan.On(corners[0], corners[1])); continue; }
					int steps = (flags & ScenePathPointFlags.Squared) != 0 ? 1 : Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(new Vector2(corners[i - 2], corners[i - 1]), new Vector2(corners[i], corners[i + 1])) / 2.5f));
					for (int k = 1; k <= steps; k++) points.Add(LanternBoughsPlan.On(Mathf.Lerp(corners[i - 2], corners[i], k / (float)steps), Mathf.Lerp(corners[i - 1], corners[i + 1], k / (float)steps)));
				}
				int n = points.Count;
				ways.Add(new ScenePath
				{
					Id = ways.Count + 1, Class = ScenePathClass.Yard, Points = points.ToArray(), HalfWidth = Enumerable.Repeat(half, n).ToArray(), Wear = Enumerable.Repeat(wear, n).ToArray(),
					Surface = Enumerable.Repeat((byte)surface, n).ToArray(), Flags = Enumerable.Repeat((byte)(ScenePathPointFlags.InSite | flags), n).ToArray(),
				});
			}
			const float hall = LanternBoughsPlan.HallAt, wide = LanternBoughsPlan.HallHalf;
			Add(ScenePathSurface.Earth, 1.3f, 0.72f, ScenePathPointFlags.None, -24f, 0f, LanternBoughsPlan.GladeFrom, 0f, -5f, 0.4f, 5f, 0f, LanternBoughsPlan.GladeTo, 0f, 21f, 0f);
			Add(ScenePathSurface.Earth, 1.2f, 0.55f, ScenePathPointFlags.None, 21f, 0f, 27f, -1.6f, 33f, -1.2f, 40f, 0.6f, 45f, 0f, hall - wide, 0f);
			Add(ScenePathSurface.Earth, 1.7f, 0.5f, ScenePathPointFlags.None, 4.5f, 0.5f, 4.5f, 5.4f);
			Add(ScenePathSurface.Earth, wide * 0.94f, 0.95f, ScenePathPointFlags.Squared | ScenePathPointFlags.Floor, hall - wide * 0.94f, 0f, hall + wide * 0.94f, 0f);
			Add(ScenePathSurface.Stone, 1.6f, 0.7f, ScenePathPointFlags.None, hall + wide, 0f, 78f, 0f, 86f, 0f, LanternBoughsPlan.WayEnd, 0f);
			return ways;
		}

		// ── In the scene ──

		private static void Settings(Scene scene, LanternBoughsSky.Night night, List<string> notes)
		{
			WorldSceneSettings settings = HarrowsEndBuilder.Of<WorldSceneSettings>(scene).FirstOrDefault();
			if (settings == null) throw new InvalidOperationException("The cut has no world scene settings.");
			settings.MaxClients = WorldSceneSettings.MaximumClientsPerScene;
			EditorUtility.SetDirty(settings);
			WorldDayNightCycle cycle = HarrowsEndBuilder.Of<WorldDayNightCycle>(scene).FirstOrDefault();
			if (cycle == null) throw new InvalidOperationException("The cut has no day and night.");
			cycle.SkyOverride = LanternBoughsSky.Paint(night);
			cycle.FixedMomentHours = night.Hours;
			EditorUtility.SetDirty(cycle);
			// No water is seen here: the ravine lies high over the sea.
			foreach (WaterEnvironment sea in HarrowsEndBuilder.Of<WaterEnvironment>(scene).ToList())
			{
				notes.Add($"A sea was taken out: {sea.name}.");
				UnityEngine.Object.DestroyImmediate(sea.gameObject);
			}
		}

		/// <summary>Stands what is seen, under a root no server holds, and what is solid beside it.</summary>
		private static void Raise(Scene scene, List<string> notes)
		{
			LanternBoughsScenery scenery = LanternBoughsScenery.Made;
			Transform root = HarrowsEndBuilder.Root(scene, SceneryRoot);
			root.gameObject.AddComponent<ClientOnlyObject>();
			long triangles = 0;
			foreach (BoughPart part in scenery.Parts)
			{
				Mesh mesh = LanternBoughsArt.Save(part.Name, part.Mesh, out Material[] looks);
				GameObject host = LanternBoughsMist.Host(root, part.Name, mesh, looks);
				for (int k = 0; k < BoughMesh.Looks; k++) triangles += part.Mesh.Triangles[k].Count / 3;
				bool air = part.Mesh.Triangles[(int)BoughLook.Haze].Count + part.Mesh.Triangles[(int)BoughLook.Shaft].Count + part.Mesh.Triangles[(int)BoughLook.Gate].Count > 0;
				var drawn = host.GetComponent<MeshRenderer>();
				drawn.shadowCastingMode = air || part.Far ? ShadowCastingMode.Off : ShadowCastingMode.On;
				drawn.receiveShadows = !air;
				if (!air) drawn.lightProbeUsage = LightProbeUsage.BlendProbes;
			}
			LanternBoughsMist.Raise(root);

			GameObject leaf = LanternBoughsMist.Host(root, VesselName, LanternBoughsArt.Save(VesselName, LanternBoughsScenery.Leaf(), out Material[] leafLooks), leafLooks);
			leaf.transform.position = LanternBoughsPlan.LeafAt;
			leaf.GetComponent<MeshRenderer>().receiveShadows = true;

			var lights = new GameObject("Lights").AddComponent<TutorialLights>();
			lights.transform.SetParent(root, false);
			uint seed = 1u;
			foreach (BoughLight light in scenery.Lights) lights.Lights.Add(Emitter(light, seed++ * 2654435761u));

			Transform solid = HarrowsEndBuilder.Root(scene, SolidRoot);
			foreach (BoughSolid one in LanternBoughsPlan.Solids)
			{
				var host = new GameObject(one.Name) { layer = one.Guard ? HarrowsEndBuilder.GuardLayer : HarrowsEndBuilder.SolidLayer };
				host.transform.SetParent(solid, false);
				host.transform.SetPositionAndRotation(one.Centre, Quaternion.Euler(0f, one.Yaw, 0f));
				if (one.Post && one.Size.y > one.Size.x * 2f)
				{
					var post = host.AddComponent<CapsuleCollider>();
					post.radius = one.Size.x * 0.5f;
					post.height = one.Size.y;
				}
				else host.AddComponent<BoxCollider>().size = one.Post ? new Vector3(one.Size.x * 0.86f, one.Size.y, one.Size.z * 0.86f) : one.Size;
			}
			notes.Add($"Scenery: {scenery.Parts.Count} meshes of {triangles:N0} triangles, {scenery.Lights.Count} lights, {LanternBoughsPlan.Solids.Count} solid things.");
		}

		private static SceneEmitter Emitter(BoughLight light, uint seed)
		{
			SceneEmitter Cold(SceneGlowHue hue) => new SceneEmitter { Position = light.At, Kind = SceneEmitterKind.Glow, Seed = SceneGlow.WithHue(seed, hue), Reach = light.Reach };
			switch (light.Glow)
			{
				case BoughGlow.SeedA: case BoughGlow.SeedB: case BoughGlow.SeedC: case BoughGlow.SeedD: case BoughGlow.Fire: return Cold(SceneGlowHue.Amber);
				case BoughGlow.Water: case BoughGlow.Teal: return Cold(SceneGlowHue.Blue);
				case BoughGlow.Earth: return Cold(SceneGlowHue.Green);
				case BoughGlow.Wind: case BoughGlow.Moon: case BoughGlow.White: return Cold(SceneGlowHue.Rune);
				case BoughGlow.Death: case BoughGlow.Violet: return Cold(SceneGlowHue.Violet);
				default: return new SceneEmitter { Position = light.At, Kind = SceneEmitterKind.Lamp, Seed = seed, Reach = light.Reach };
			}
		}

		private static void Stage(Scene scene)
		{
			Transform root = HarrowsEndBuilder.Root(scene, StageRoot);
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
			stage.Markers = LanternBoughsPlan.Markers.ConvertAll(spot => Mark(markers, spot));
			stage.Ledges = LanternBoughsPlan.Ledges.ConvertAll(spot => Mark(ledges, spot));
			stage.FallMetres = LanternBoughsPlan.FallMetres;
			for (int i = 0; i < LanternBoughsPlan.Way.Count; i++)
			{
				Vector3 at = LanternBoughsPlan.Way[i], on = i + 1 < LanternBoughsPlan.Way.Count ? LanternBoughsPlan.Way[i + 1] - at : at - LanternBoughsPlan.Way[i - 1];
				on.y = 0f;
				stage.Way.Add(Place(way, "Way " + (i + 1), at, Quaternion.LookRotation(on)));
			}
			List<Transform> Film(Transform under, List<Shot> shots)
			{
				var film = new List<Transform>();
				for (int i = 0; i < shots.Count; i++) film.Add(Place(under, "Shot " + (i + 1), shots[i].Eye, Quaternion.LookRotation(shots[i].At - shots[i].Eye)));
				return film;
			}
			stage.OpeningShots = Film(opening, LanternBoughsPlan.Opening);
			stage.LeavingShots = Film(leaving, LanternBoughsPlan.Leaving);

			// The leaf is only seen: a server has none, and asks for none.
			Transform vessel = HarrowsEndBuilder.Of<Transform>(scene).First(t => t.name == VesselName && t.parent != null && t.parent.name == SceneryRoot);
			foreach (Transform old in vessel.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(old.gameObject);
			stage.LeavingVessel = vessel;
			stage.LeavingVesselTo = Place(leaving, "Leaf's End", LanternBoughsPlan.LeafTo, vessel.rotation);
			stage.LeavingSeat = Place(vessel, "Seat", vessel.TransformPoint(LanternBoughsPlan.Seat), Quaternion.Euler(0f, 90f, 0f));
			EditorUtility.SetDirty(stage);

			foreach (CharacterRespawnPosition old in HarrowsEndBuilder.Of<CharacterRespawnPosition>(scene).ToList()) UnityEngine.Object.DestroyImmediate(old.gameObject);
			Spot start = LanternBoughsPlan.Markers[0];
			var respawn = new GameObject(LanternBoughsPlan.StartName);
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
			host.AddComponent<SceneBoundary>().BoundarySize = new Vector3(LanternBoughsLand.SizeMetres, 900f, LanternBoughsLand.SizeMetres);
		}

		// ── The practice target ──

		/// <summary>The wooden guardian the server stands at the practice places: only seen, so it has nothing but what draws it.</summary>
		private static void Guardian(List<string> notes)
		{
			var mesh = new BoughMesh();
			LanternBoughsScenery.Guardian(mesh, new BoughDice(77u), false);
			var host = new GameObject("Carved Guardian");
			try
			{
				host.AddComponent<MeshFilter>().sharedMesh = LanternBoughsArt.Save("Carved Guardian Mesh", mesh, out Material[] looks, Templates);
				host.AddComponent<MeshRenderer>().sharedMaterials = looks;
				if (PrefabUtility.SaveAsPrefabAsset(host, GuardianPath) == null) throw new InvalidOperationException("The guardian could not be saved.");
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(host);
			}
			notes.Add($"Carved Guardian: {mesh.Points.Count:N0} points.");
		}

		// ── The people ──

		private static void Folk(List<string> notes)
		{
			var potion = AssetDatabase.LoadAssetAtPath<BaseItemTemplate>(PotionPath);
			if (potion == null) throw new FileNotFoundException($"There is no potion at '{PotionPath}'.");
			var herbalist = AssetDatabase.LoadAssetAtPath<MerchantTemplate>(HerbalistPath);
			if (herbalist == null)
			{
				WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(HerbalistPath).Replace('\\', '/'));
				herbalist = ScriptableObject.CreateInstance<MerchantTemplate>();
				herbalist.Description = "Sells what the roots still give, and buys what you found.";
				herbalist.Abilities = new List<AbilityTemplate>();
				herbalist.AbilityEvents = new List<AbilityEvent>();
				herbalist.PremadeAbilities = new List<PremadeAbilityTemplate>();
				herbalist.Items = new List<BaseItemTemplate>();
				AssetDatabase.CreateAsset(herbalist, HerbalistPath);
			}
			// Its stock may have been added to since.
			if (!herbalist.Items.Contains(potion)) herbalist.Items.Add(potion);
			herbalist.BuysItems = true;
			EditorUtility.SetDirty(herbalist);
			AssetDatabase.SaveAssets();
			WorldEditorAssets.RegisterAddressable(herbalist);

			Elf(HerbalistPrefabPath, People + "Interactables/Human/Merchants/GeneralGoods/HumanGeneralMerchant.prefab", herbalist);
			Elf(ElderPrefabPath, People + "Interactables/Human/AbilityCrafter/HumanAbilityCrafter.prefab", null);
			Elf(SurvivorPrefabPath, People + "Generated/Human/a human townsperson.prefab", null);
			AssetDatabase.SaveAssets();
			notes.Add($"The herbalist sells {herbalist.Items.Count} thing(s).");
		}

		private static void Elf(string path, string from, MerchantTemplate shop)
		{
			if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
			var race = AssetDatabase.LoadAssetAtPath<RaceTemplate>(RacePath);
			if (race == null) throw new FileNotFoundException($"There is no race at '{RacePath}'.");
			NPCRecipe recipe = NPCPrefabFactory.RecipeFrom(AssetDatabase.LoadAssetAtPath<GameObject>(from));
			if (recipe == null) throw new InvalidOperationException($"'{from}' is nobody to make an elf of.");
			recipe.Name = Path.GetFileNameWithoutExtension(path);
			recipe.Folder = Path.GetDirectoryName(path).Replace('\\', '/');
			recipe.Race = race;
			if (shop != null) recipe.MerchantTemplate = shop;
			recipe.RegisterAddressable = true;
			WorldEditorAssets.EnsureFolder(recipe.Folder);
			var problems = new List<string>();
			if (!NPCPrefabFactory.Validate(recipe, problems) || NPCPrefabFactory.Create(recipe) == null) throw new InvalidOperationException($"{recipe.Name} could not be made: {string.Join("; ", problems)}");
		}

		private static void Inhabitants(Scene scene, List<string> notes)
		{
			Transform root = HarrowsEndBuilder.Root(scene, PeopleRoot);
			Spot Marker(string id) => LanternBoughsPlan.Markers.First(m => m.Id == id);
			HarrowsEndBuilder.Spawner(root, "Lantern Boughs Herbalist", HerbalistPrefabPath, Marker("Merchant").At, Marker("Merchant").Yaw);
			HarrowsEndBuilder.Spawner(root, "Lantern Boughs Elder", ElderPrefabPath, Marker("Crafter").At, Marker("Crafter").Yaw);
			int survivors = 0;
			foreach ((float x, float z, float yaw) in new[] { (59.2f, 5.6f, 160f), (66.2f, 1.9f, 250f), (59.4f, -6.4f, 20f) })
			{
				HarrowsEndBuilder.Spawner(root, "Lantern Boughs Survivor " + ++survivors, SurvivorPrefabPath, LanternBoughsPlan.On(x, z), yaw);
			}
			notes.Add($"People: a herbalist, an elder and {survivors} survivors.");
		}

		// ── The lists a world scene stands in ──

		private static void List(Scene scene, WorldAtlasScene beside, LanternBoughsSky.Night night, SceneGenerationResult cut, List<string> notes)
		{
			WorldAtlasScene entry = WorldAtlasScene.Find(SceneName);
			if (entry == null) entry = WorldEditorAssets.Create<WorldAtlasScene>(WorldEditorAssets.ScenesFolder, SceneName);
			entry.SceneName = SceneName;
			entry.Placed = true;
			entry.Body = beside.Body;
			entry.Layer = beside.Layer;
			entry.Latitude = beside.Latitude;
			entry.Longitude = beside.Longitude;
			entry.HeadingDegrees = night.Heading;
			entry.SizeKm = Vector2.one * (LanternBoughsLand.SizeMetres / 1000f);
			entry.CutRadiusKm = (float)cut.RadiusKm;
			entry.BiomeMap = AssetDatabase.FindAssets("t:" + nameof(SceneBiomeMap), new[] { TerrainFolder }).Select(guid => AssetDatabase.LoadAssetAtPath<SceneBiomeMap>(AssetDatabase.GUIDToAssetPath(guid))).FirstOrDefault();
			// The same night for everybody, whenever they come: the hour here, the day it belongs to in the scene.
			entry.TimeMode = SceneTimeMode.Fixed;
			entry.FixedTimeOfDay01 = night.Time01;
			entry.OverrideSunLatitude = false;
			entry.OverrideTimeZone = false;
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
			var wrote = AssetDatabase.FindAssets("", new[] { TerrainFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Append(AssetDatabase.GetAssetPath(entry)).Concat(LanternBoughsArt.Files).ToList();
			int registered = AddressablesDashboard.RegisterSceneAssets(AddressableAssetSettingsDefaultObject.Settings, ScenePath, wrote);
			AssetDatabase.SaveAssets();
			notes.Add($"Registered {registered} asset(s) in Addressables.");
			NetworkedSceneFinish.Verify(scene, notes);
			NetworkedSceneFinish.FinishCut(notes);
			WorldAtlasScene.EditorLookup.Invalidate();
			HarrowsEndBuilder.Details(notes, SceneName);
		}
	}
}
