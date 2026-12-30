#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Core;
using FishMMO.Shared.Weather;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What making a random dungeon's scene did, or why it did nothing.</summary>
	public sealed class RandomDungeonBuildResult
	{
		public string Problem;
		public bool Success => Problem == null;
		public string ScenePath;
		public DungeonTemplate Template;
		public WorldAtlasScene Entry;
		public readonly List<string> Notes = new List<string>();
		public readonly List<string> Wrote = new List<string>();
	}

	/// <summary>
	/// Makes a random design ready to be entered: the empty scene its runs happen in, that scene's place in the atlas, the
	/// template entrances and the finder know it by, and what every random dungeon shares. Run it again after changing the
	/// design's name, its biome, its suite, or who lives in it and at what size; its layouts and seed rule need nothing.
	/// </summary>
	public static class RandomDungeonBuilder
	{
		public const string DesignsFolder = "Assets/FishMMO/Modules/Dungeons/Templates/Random";
		private const string HostName = "Random Dungeon";

		/// <summary>
		/// Where a character stands that is in the scene but not yet in the dungeon: over the slots, under height 0, so that no
		/// climate takes it for a mountain.
		/// </summary>
		public static readonly Vector3 Porch = new Vector3(0f, -100f, 0f);

		/// <summary>Everything the random designs of the project are.</summary>
		public static List<RandomDungeonDesign> Designs() => WorldEditorAssets.FindAll<RandomDungeonDesign>();

		/// <summary>Why a design cannot be made, or null when it can.</summary>
		public static string Problem(RandomDungeonDesign design)
		{
			if (design == null)
			{
				return "No design was given.";
			}
			if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(design)))
			{
				return "Save the design as an asset first.";
			}
			if (AddressableAssetSettingsDefaultObject.Settings == null)
			{
				return "Create Addressables settings first, so the scene can be registered.";
			}
			foreach (RandomDungeonDesign other in Designs())
			{
				if (other != design && string.Equals(other.SceneName, design.SceneName, StringComparison.OrdinalIgnoreCase))
				{
					return $"The random dungeon '{other.name}' has the same scene name.";
				}
			}
			string own = SceneWorldSystems.ScenePath(design.SceneName);
			bool made = own != null && HostsRandom(own);
			List<string> taken = SceneGenerator.ExistingSceneNames();
			taken.RemoveAll(name => made && string.Equals(name, design.SceneName, StringComparison.OrdinalIgnoreCase));
			foreach (DungeonDesign authored in DungeonPlaces.Designs())
			{
				if (!string.IsNullOrEmpty(authored.SceneName))
				{
					taken.Add(authored.SceneName);
				}
			}
			return SceneGeneration.NameProblem(design.SceneName, taken);
		}

		/// <summary>Whether a scene file is one this made: nobody's own scene is ever written over.</summary>
		private static bool HostsRandom(string scenePath)
		{
			string script = AssetDatabase.AssetPathToGUID("Assets/FishMMO/Modules/Dungeons/Runtime/Random/RandomDungeonHost.cs");
			return !string.IsNullOrEmpty(script) && File.Exists(scenePath) && File.ReadAllText(scenePath).Contains(script);
		}

		/// <summary>Makes the scene and all that goes with it.</summary>
		/// <param name="rebuildDetails">Reads every world scene into the scene details afterwards, which the servers are built from. Off when several are made in a row.</param>
		public static RandomDungeonBuildResult Build(RandomDungeonDesign design, bool rebuildDetails = true)
		{
			var result = new RandomDungeonBuildResult { Problem = Problem(design) };
			if (!result.Success)
			{
				return result;
			}
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				result.Problem = "Cancelled while saving open scenes; nothing was made.";
				return result;
			}
			if (!string.IsNullOrEmpty(design.SuiteBiome))
			{
				result.Problem = RandomDungeonSuites.Fill(design, result.Notes);
				if (!result.Success)
				{
					return result;
				}
			}
			List<string> wrong = RandomDungeonCheck.Problems(design);
			if (wrong.Count > 0)
			{
				result.Problem = string.Join(" ", wrong);
				return result;
			}
			// Nobody is copied for a race before it is known that they fit.
			RandomDungeonWho.Settle(design, false);
			result.Problem = RandomDungeonCheck.Refusal(design);
			if (!result.Success)
			{
				return result;
			}
			RandomDungeonWho.Settle(design, true, result.Notes);
			design.Fixtures = design.Fixtures != null ? design.Fixtures : RandomDungeonParts.Ensure();
			design.Completed = design.Completed != null ? design.Completed : RandomDungeonParts.Completed();
			design.Chest = design.Chest != null ? design.Chest : RandomDungeonParts.Chest;
			RandomDungeonParts.EnsureSystem();
			EditorUtility.SetDirty(design);
			AssetDatabase.SaveAssets();

			// A change of scenes may unload the asset: found again by path after it.
			string designPath = AssetDatabase.GetAssetPath(design);
			WorldBody body = SceneWorldSystems.HomeWorld();
			result.ScenePath = $"{SceneGenerator.WorldFolder(body)}/{design.SceneName}.unity";
			result.Problem = Stamp(design, result.ScenePath);
			design = design != null ? design : AssetDatabase.LoadAssetAtPath<RandomDungeonDesign>(designPath);
			if (!result.Success)
			{
				return result;
			}
			result.Wrote.Add(result.ScenePath);
			body = body != null ? body : SceneWorldSystems.HomeWorld();
			result.Template = EnsureTemplate(design, result.Wrote);
			result.Entry = EnsureEntry(design, body, result);
			AssetDatabase.SaveAssets();
			WorldAtlasScene.EditorLookup.Invalidate();
			WorldEditorAssets.RegisterAddressable(result.Template);
			WorldEditorAssets.RegisterAddressable(result.Entry);
			var kits = new List<DungeonKit>();
			foreach (RandomDungeonVariant variant in design.Variants)
			{
				kits.AddRange(variant.Kits.FindAll(kit => kit != null && !kits.Contains(kit)));
			}
			DungeonKitBuilder.Register(kits);
			AddressablesDashboard.RegisterSceneAssets(AddressableAssetSettingsDefaultObject.Settings, result.ScenePath, result.Wrote);
			AssetDatabase.SaveAssets();
			NetworkedSceneFinish.FinishCut(result.Notes);
			WorldAtlasScene.EditorLookup.Invalidate();
			if (rebuildDetails && !WorldSceneDetailsCacheBuilder.Rebuild())
			{
				result.Notes.Add("The world scene details could not be rebuilt completely; see the console.");
			}
			return result;
		}

		/// <summary>Writes the scene. Everything in it is made here, so the last one is written over.</summary>
		private static string Stamp(RandomDungeonDesign design, string scenePath)
		{
			WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(scenePath).Replace('\\', '/'));
			for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
			{
				Scene open = SceneManager.GetSceneAt(i);
				if (string.Equals(open.path, scenePath, StringComparison.OrdinalIgnoreCase))
				{
					if (SceneManager.sceneCount == 1)
					{
						EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
						break;
					}
					EditorSceneManager.CloseScene(open, true);
				}
			}
			bool untitled = string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
			try
			{
				Furnish(scene, design);
				return EditorSceneManager.SaveScene(scene, scenePath) ? null : $"'{scenePath}' could not be saved.";
			}
			finally
			{
				if (!untitled)
				{
					EditorSceneManager.CloseScene(scene, true);
				}
			}
		}

		/// <summary>What the scene holds: the world's settings, the host, and a floor with a marker on it.</summary>
		public static void Furnish(Scene scene, RandomDungeonDesign design)
		{
			GameObject systems = SceneWorldSystems.Configure(scene, true);
			systems.GetComponentInChildren<WorldSceneSettings>(true).MaxClients = DungeonSceneBaker.PlayersPerInstance;
			var host = new GameObject(HostName);
			SceneManager.MoveGameObjectToScene(host, scene);
			host.AddComponent<RandomDungeonHost>().Design = design;
			var porch = new GameObject("Porch") { layer = Mathf.Max(0, LayerMask.NameToLayer("Ground")) };
			porch.transform.SetParent(host.transform, false);
			porch.transform.position = Porch;
			BoxCollider floor = porch.AddComponent<BoxCollider>();
			floor.center = new Vector3(0f, -0.5f, 0f);
			floor.size = new Vector3(10f, 1f, 10f);
			var arrival = new GameObject("Arrival");
			arrival.transform.SetParent(host.transform, false);
			arrival.transform.position = Porch + Vector3.up * 0.05f;
			arrival.AddComponent<CharacterRespawnPosition>();
			AddBoundary(scene);
		}

		/// <summary>How far the scene's boundary lies from the outermost dungeon and under the lowest floor, metres.</summary>
		private const float BoundaryMargin = 40f, BoundaryUnder = 60f;

		/// <summary>
		/// One box round every place a dungeon may stand and the scene's own floor. A scene without one is no world scene to the
		/// server, and whoever leaves it is set down at the arrival.
		/// </summary>
		private static void AddBoundary(Scene scene)
		{
			float half = RandomDungeonSlots.Spacing * RandomDungeonSlots.PerSide * 0.5f + BoundaryMargin;
			var box = new Bounds();
			box.SetMinMax(new Vector3(-half, RandomDungeonSlots.FloorHeight - BoundaryUnder, -half), new Vector3(half, Porch.y + BoundaryMargin, half));
			var host = new GameObject("Scene Boundary");
			SceneManager.MoveGameObjectToScene(host, scene);
			host.transform.position = box.center;
			host.AddComponent<SceneBoundary>().BoundarySize = box.size;
		}

		/// <summary>What entrances and the finder know a design by, or null while its scene was never built.</summary>
		public static DungeonTemplate TemplateOf(RandomDungeonDesign design)
			=> string.IsNullOrEmpty(design.SceneName) ? null : WorldEditorAssets.FindAll<DungeonTemplate>().Find(template => template.DungeonSceneName == design.SceneName);

		private static DungeonTemplate EnsureTemplate(RandomDungeonDesign design, List<string> wrote)
		{
			DungeonTemplate template = TemplateOf(design);
			if (template == null)
			{
				template = WorldEditorAssets.Create<DungeonTemplate>(DungeonSceneBaker.TemplatesFolder, design.SceneName);
			}
			wrote.Add(AssetDatabase.GetAssetPath(template));
			template.DungeonSceneName = design.SceneName;
			template.DisplayName = string.IsNullOrWhiteSpace(design.DisplayName) ? design.SceneName : design.DisplayName;
			template.Description = design.Description;
			if (template.Difficulties == null || template.Difficulties.Count == 0)
			{
				// A first set to tune: what a person changes on the template is kept.
				template.Difficulties = DungeonSceneBaker.DefaultDifficulties();
			}
			EditorUtility.SetDirty(template);
			return template;
		}

		private static WorldAtlasScene EnsureEntry(RandomDungeonDesign design, WorldBody body, RandomDungeonBuildResult result)
		{
			WorldAtlasScene entry = WorldAtlasScene.Find(design.SceneName);
			if (entry == null)
			{
				entry = WorldEditorAssets.Create<WorldAtlasScene>(WorldEditorAssets.ScenesFolder, design.SceneName);
			}
			result.Wrote.Add(AssetDatabase.GetAssetPath(entry));
			WorldAtlas atlas = WorldEditorAssets.FindFirst<WorldAtlas>();
			float across = RandomDungeonSlots.Spacing * RandomDungeonSlots.PerSide;
			entry.SceneName = design.SceneName;
			entry.Placed = true;
			entry.Body = body;
			entry.Layer = atlas != null ? atlas.DungeonLayerOf(body) : null;
			entry.SizeKm = new Vector2(across / 1000f, across / 1000f);
			entry.CutRadiusKm = 0f;
			entry.Shelter = null;
			// No rain falls and no storm forms there.
			entry.Weather = WeatherSceneMode.None;
			entry.WeatherDirector = false;
			entry.BiomeMap = BiomeMap(design, body, across, result);
			EditorUtility.SetDirty(entry);
			return entry;
		}

		/// <summary>One biome over all of the scene, so that music, life and temperature are the design's own land's and not whatever lies at its place on the globe.</summary>
		private static SceneBiomeMap BiomeMap(RandomDungeonDesign design, WorldBody body, float across, RandomDungeonBuildResult result)
		{
			if (string.IsNullOrEmpty(design.SuiteBiome))
			{
				return null;
			}
			BiomeTemplate biome = WorldEditorAssets.FindAll<BiomeTemplate>().Find(b => b.name == design.SuiteBiome);
			if (biome == null)
			{
				result.Notes.Add($"There is no biome '{design.SuiteBiome}': the scene has the climate of its place on the globe.");
				return null;
			}
			string folder = SceneGenerator.TerrainFolder(body, design.SceneName);
			string path = $"{folder}/{WorldEditorAssets.Sanitize(design.SceneName)} Biome Map.asset";
			var map = AssetDatabase.LoadAssetAtPath<SceneBiomeMap>(path);
			if (map == null)
			{
				WorldEditorAssets.EnsureFolder(folder);
				map = ScriptableObject.CreateInstance<SceneBiomeMap>();
				AssetDatabase.CreateAsset(map, path);
			}
			map.Width = map.Height = 1;
			map.WorldOrigin = new Vector2(-across * 0.5f, -across * 0.5f);
			map.WorldSize = new Vector2(across, across);
			map.BiomeIDs = new[] { biome.ID };
			EditorUtility.SetDirty(map);
			result.Wrote.Add(path);
			return map;
		}
	}
}
#endif
