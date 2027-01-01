#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Celestial;
using FishMMO.Shared.Weather;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a bake did, or why it did nothing.</summary>
	public sealed class DungeonBakeResult
	{
		public bool Success;
		/// <summary>Why nothing was baked. Null on success.</summary>
		public string Problem;
		public string ScenePath;
		public DungeonPlan Plan;
		public WorldAtlasScene Entry;
		public DungeonTemplate Template;
		/// <summary>Things a person should know about the dungeon that did not stop the bake.</summary>
		public readonly List<string> Notes = new List<string>();
		/// <summary>Every asset written.</summary>
		public readonly List<string> Wrote = new List<string>();
		public double Seconds;

		public static DungeonBakeResult Failed(string problem) => new DungeonBakeResult { Problem = problem };
	}

	/// <summary>What a bake may leave out.</summary>
	public sealed class DungeonBakeOptions
	{
		/// <summary>
		/// Reads every world scene into the scene details afterwards, which the servers and the maps are built from. It opens
		/// them all, so several dungeons are baked with it off and <see cref="WorldSceneDetailsCacheBuilder.Rebuild()"/> run once at the end.
		/// </summary>
		public bool RebuildSceneDetails = true;
		/// <summary>Opens the host scene and points its entrance at the dungeon. Off leaves it to the next cut of that scene.</summary>
		public bool LinkEntrance = true;
	}

	/// <summary>
	/// Makes a design's dungeon into a world scene that is ready to play: the plan, the land its broken walls look out on, the
	/// dungeon itself, its NavMesh, its place in the atlas's dungeon layer, its template, and the entrance that leads to it.
	/// Baking a design again replaces what the last bake made and keeps what a person did: what was laid under
	/// <see cref="DungeonLand.YoursName"/>, the pieces changed by hand (<see cref="DungeonHandBook"/>), and the doors, traps, spawners
	/// and other things changed in or added to its scene (<see cref="DungeonHandThings"/>).
	/// </summary>
	public static class DungeonSceneBaker
	{
		/// <summary>Where the designs are kept.</summary>
		public const string DesignsFolder = "Assets/FishMMO/Modules/Dungeons/Templates/Designs";
		/// <summary>Where the dungeons' templates are kept.</summary>
		public const string TemplatesFolder = "Assets/FishMMO/Modules/Dungeons/Templates/Dungeons";
		/// <summary>How far the boundary stands off the outermost rooms: out of reach of its warning, near enough to catch a leap from a view, metres.</summary>
		public const float BoundaryMargin = 25f;
		/// <summary>How far under the lowest floor the boundary ends, metres: nobody falls longer than that.</summary>
		public const float BoundaryUnder = 16f;
		/// <summary>The NavMesh's voxel in a dungeon of the usual size, metres: fine enough for doorways and stairs. In a larger one it grows with them, up to the coarsest.</summary>
		public const float NavMeshVoxel = 1f / 6f, CoarsestVoxel = 0.3f;
		/// <summary>How many a dungeon's instance holds unless its scene or a difficulty says otherwise.</summary>
		public const int PlayersPerInstance = 6;

		/// <summary>
		/// Bakes a design. Checks first, and changes nothing when anything is wrong. <paramref name="progress"/> is told what is
		/// being done and how far along it is, 0 to 1.
		/// </summary>
		public static DungeonBakeResult Bake(DungeonDesign design, Action<string, float> progress = null, DungeonBakeOptions options = null)
		{
			return Bake(design, () => DungeonPlaces.Plan(design), progress, options);
		}

		/// <summary>The same with the plan from elsewhere than the design's own numbers.</summary>
		internal static DungeonBakeResult Bake(DungeonDesign design, Func<DungeonPlan> plan, Action<string, float> progress, DungeonBakeOptions options)
		{
			options ??= new DungeonBakeOptions();
			var clock = System.Diagnostics.Stopwatch.StartNew();
			string problem = Problem(design);
			if (problem != null)
			{
				return DungeonBakeResult.Failed(problem);
			}
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				return DungeonBakeResult.Failed("Cancelled while saving open scenes; nothing was baked.");
			}

			// The assets a scene change may unload, found again by path after it.
			string designPath = AssetDatabase.GetAssetPath(design);
			var packed = new List<string>();
			DungeonLayout stood = DungeonHandwork.LayoutOf(design);
			if (stood != null && stood.Unpacked && File.Exists(design.ScenePath))
			{
				progress?.Invoke("Packing what you changed by hand", 0.01f);
				problem = DungeonHandwork.Pack(design, packed, false);
				design = Revive(design, designPath);
				if (problem != null)
				{
					return DungeonBakeResult.Failed($"Its pieces stand unpacked in its scene, and they could not be packed. Put this right, or forget what was changed by hand, and build it again. {problem}");
				}
				stood = DungeonHandwork.LayoutOf(design);
			}
			// Whoever started this has asked; it is only said once more.
			bool lost = stood != null && stood.ByHand && design.Hand.Pieces.Count == 0;
			progress?.Invoke("Planning", 0.02f);
			design.Body = design.Body != null ? design.Body : SceneWorldSystems.HomeWorld();
			WorldAtlas atlas = WorldEditorAssets.FindFirst<WorldAtlas>();
			design.Layer = design.Layer != null ? design.Layer : atlas != null ? atlas.DungeonLayerOf(design.Body) : null;
			EditorUtility.SetDirty(design);
			AssetDatabase.SaveAssetIfDirty(design);

			var result = new DungeonBakeResult { Plan = plan() };
			DungeonWayIn.Open(design, result.Plan, result.Notes);
			AssetDatabase.SaveAssetIfDirty(design);
			problem = DungeonAssembler.Refusal(design, result.Plan) ?? DungeonDwellers.Refusal(design, result.Plan);
			if (problem != null)
			{
				return DungeonBakeResult.Failed(problem);
			}
			result.Notes.AddRange(result.Plan.Notes);
			if (lost)
			{
				result.Notes.Add("What was changed by hand on its pieces before such changes were kept with a design is gone: it was built anew.");
			}
			string scenePath = $"{SceneGenerator.WorldFolder(design.Body)}/{design.SceneName}.unity";
			string folder = SceneGenerator.TerrainFolder(design.Body, design.SceneName);
			bool again = !string.IsNullOrEmpty(design.ScenePath) && File.Exists(design.ScenePath);
			string kept = null;
			var things = new DungeonHandThings(design.Hand);
			try
			{
				if (again)
				{
					problem = MoveMade(design, scenePath, folder);
					if (problem != null)
					{
						return DungeonBakeResult.Failed(problem);
					}
					progress?.Invoke("Keeping what you laid by hand", 0.04f);
					kept = KeepYours(design.SceneName, scenePath, folder, result.Notes, things);
					design = Revive(design, designPath);
				}
				else if (AssetDatabase.IsValidFolder(folder))
				{
					// A bake that failed half way: no scene was saved, so nothing refers to it.
					AssetDatabase.DeleteAsset(folder);
				}

				progress?.Invoke("Placing the dungeon", 0.06f);
				DungeonOutlook outlook = DungeonLand.Place(design, result.Plan);
				SceneBiomeMapHolder map;
				if (DungeonLand.IsCut(design.Exterior))
				{
					var shape = new DungeonLandShape(outlook, design.Exterior, DungeonLand.SeedOf(design));
					progress?.Invoke("Cutting the land outside", 0.08f);
					SceneGenerationRequest request = DungeonLand.Request(design, outlook, shape, again, (scene, cut) =>
					{
						progress?.Invoke("Building the dungeon", 0.65f);
						design = Revive(design, designPath);
						Furnish(scene, design, outlook, shape, folder, kept, things, result);
					});
					SceneGenerationResult land = SceneGenerator.Generate(request);
					design = Revive(design, designPath);
					result.Notes.AddRange(land.Notes);
					result.Wrote.AddRange(land.Wrote);
					if (!land.Success)
					{
						result.Problem = land.Problem ?? "The land could not be cut.";
						return result;
					}
					map = new SceneBiomeMapHolder { Map = land.BiomeMap, RadiusKm = (float)land.RadiusKm };
				}
				else
				{
					map = default;
					problem = WithoutLand(design, designPath, outlook, scenePath, folder, kept, things, again, progress, result);
					design = Revive(design, designPath);
					if (problem != null)
					{
						result.Problem = problem;
						return result;
					}
				}

				progress?.Invoke("Placing it in the atlas", 0.82f);
				map.Shelter = DungeonOutside.WriteShelter(outlook, $"{folder}/{WorldEditorAssets.Sanitize(design.SceneName)} Shelter.asset", result.Wrote);
				result.ScenePath = scenePath;
				design.ScenePath = scenePath;
				result.Template = design.Template = EnsureTemplate(design, result.Wrote);
				result.Entry = design.Entry = EnsureEntry(design, outlook, map, result.Wrote);
				EditorUtility.SetDirty(design);
				AssetDatabase.SaveAssets();
				WorldAtlasScene.EditorLookup.Invalidate();

				if (options.LinkEntrance)
				{
					progress?.Invoke("Linking the entrance", 0.85f);
					string unlinked = DungeonPlaces.Link(design, result.Notes);
					design = Revive(design, designPath);
					if (unlinked != null)
					{
						result.Notes.Add(unlinked);
					}
				}

				progress?.Invoke("Registering its assets", 0.9f);
				BoundaryGlassAssets.Ensure();
				AssetDatabase.SaveAssets();
				AssetDatabase.Refresh();
				WorldEditorAssets.RegisterAddressable(design.Template);
				WorldEditorAssets.RegisterAddressable(design.Entry);
				RegisterKits(folder);
				int registered = AddressablesDashboard.RegisterSceneAssets(AddressableAssetSettingsDefaultObject.Settings, scenePath, result.Wrote);
				AssetDatabase.SaveAssets();
				result.Notes.Add($"Registered {registered} scene asset(s) in Addressables.");
				NetworkedSceneFinish.FinishCut(result.Notes);
				WorldAtlasScene.EditorLookup.Invalidate();
				if (options.RebuildSceneDetails)
				{
					progress?.Invoke("Reading every world scene", 0.95f);
					if (!WorldSceneDetailsCacheBuilder.Rebuild())
					{
						result.Notes.Add("The world scene details could not be rebuilt completely; see the console.");
					}
					design = Revive(design, designPath);
				}
				progress?.Invoke("Writing down what it is like", 0.99f);
				things.Remember(design.Hand, scenePath);
				design = Revive(design, designPath);
				EditorUtility.SetDirty(design);
				AssetDatabase.SaveAssetIfDirty(design);
				// Handed back live, whatever the scenes opened on the way unloaded.
				result.Template = design.Template;
				result.Entry = design.Entry;
				result.Success = true;
				return result;
			}
			finally
			{
				if (result.Success || kept != null && File.Exists(scenePath))
				{
					// Either in the new scene, or still in the old one the generator put back.
					DropKept(kept);
				}
				result.Seconds = clock.Elapsed.TotalSeconds;
				progress?.Invoke(result.Success ? "Done" : "Stopped", 1f);
			}
		}

		/// <summary>Whether a design's built dungeon was changed by hand, or is being changed. Asked without opening its scene.</summary>
		public static bool HasHandwork(DungeonDesign design)
		{
			DungeonLayout layout = DungeonHandwork.LayoutOf(design);
			return layout != null && (layout.ByHand || layout.Unpacked || design.Hand.Any);
		}

		/// <summary>Why a design cannot be baked, or null when it can.</summary>
		public static string Problem(DungeonDesign design)
		{
			if (design == null)
			{
				return "No design was given.";
			}
			if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(design)))
			{
				return "Save the design as an asset first: a re-cut of its host scene links the entrance from it.";
			}
			if (AddressableAssetSettingsDefaultObject.Settings == null)
			{
				return "Create Addressables settings first, so the scene and its assets can be registered.";
			}
			return DungeonPlaces.NameProblem(design);
		}

		/// <summary>
		/// Lists the kits a built dungeon uses in Addressables, each by itself: its scene then brings only those, and two
		/// dungeons of one kit share it.
		/// </summary>
		private static void RegisterKits(string folder)
		{
			var layout = AssetDatabase.LoadAssetAtPath<DungeonLayout>($"{folder}/{DungeonAssembler.LayoutName}.asset");
			if (layout != null)
			{
				DungeonKitBuilder.Register(layout.DungeonKits);
			}
		}

		internal struct SceneBiomeMapHolder
		{
			public Biomes.SceneBiomeMap Map;
			public float RadiusKm;
			/// <summary>Where the rain is kept off; null for a dungeon that is indoors from end to end.</summary>
			public SceneShelterMap Shelter;
		}

		private static DungeonDesign Revive(DungeonDesign design, string path) => design != null ? design : AssetDatabase.LoadAssetAtPath<DungeonDesign>(path);

		// ── The scene ────────────────────────────────────────────────

		/// <summary>Builds everything but the land into the open, unsaved scene.</summary>
		private static void Furnish(Scene scene, DungeonDesign design, DungeonOutlook outlook, DungeonLandShape shape, string folder, string kept, DungeonHandThings things, DungeonBakeResult result)
		{
			GameObject host = SceneWorldSystems.Configure(scene, true);
			host.transform.position = Vector3.zero;
			host.GetComponentInChildren<WorldSceneSettings>(true).MaxClients = PlayersPerInstance;

			// Whatever the generator and its dressing put there: the view's own camera and test bed are not land.
			var keep = new HashSet<GameObject> { host };
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (root.GetComponentInChildren<Camera>(true) != null)
				{
					keep.Add(root);
					root.transform.SetPositionAndRotation(DungeonLand.StartFloor(outlook) + Vector3.up * 1.7f, Quaternion.identity);
				}
				else if (root.GetComponent<UnityEngine.UIElements.UIDocument>() != null)
				{
					keep.Add(root);
				}
			}
			if (shape != null)
			{
				DungeonLand.Settle(scene, outlook, shape, keep, result.Notes);
			}
			DungeonLand.LayPrefabs(scene, design, outlook, result.Notes);
			TakeYours(scene, kept);
			DungeonLand.EnsureYours(scene);

			var building = DungeonAssembler.Assemble(scene, design, outlook, folder, result.Wrote, result.Notes).GetComponent<DungeonBuilding>();
			TakeThings(building, kept, things, result.Notes);
			DungeonPlaces.SetWaysOut(scene, DungeonPlaces.WayBack(design));
			DungeonOutside.Build(scene, design, outlook, DungeonPlaces.BiomeOf(design), outlook.Plan.Settings?.Mix?.Names() ?? new List<string>(), DungeonLand.GroundIn(scene, outlook),
				folder, result.Wrote, result.Notes);
			DungeonRooms.Write(scene, outlook, folder, design.SceneName, result.Wrote);
			float top = AddBoundary(scene, outlook);

			Bounds area = outlook.Bounds;
			area.Expand(new Vector3(2f, 0f, 2f));
			area.SetMinMax(area.min - Vector3.up * 2f, area.max + Vector3.up * 2f);
			Physics.SyncTransforms();
			(float radius, float height, float voxel) = Walker(outlook.Plan.Settings);
			SceneNavMeshBaker.Bake(scene, result.Notes, voxelMetres: voxel, area: area, throughDoors: true, walker: (radius, height));
			DungeonOutside.AddFences(scene, outlook, top);
			Walkable(outlook, result.Notes);
			DungeonWayIn.StandFace(scene, design, outlook, folder, result.Wrote, result.Notes);
			things.Know(scene);
			// Its rooms are made anew wherever the scene is opened. Standing here they would only have their materials packed with
			// the land's, for nobody.
			building.Lower();
		}

		/// <summary>Looks whether creatures can walk from the start to every room on the ground just baked, and says which they cannot come to.</summary>
		private static void Walkable(DungeonOutlook outlook, List<string> notes)
		{
			DungeonPlan plan = outlook.Plan;
			var walk = new DungeonWalk(plan);
			float reach = 2f * outlook.Scale;
			bool On(DungeonSpace space, out Vector3 at)
			{
				bool found = NavMesh.SamplePosition(outlook.World(plan.Stand(walk.StandIn(space))), out NavMeshHit hit, reach, NavMesh.AllAreas);
				at = hit.position;
				return found;
			}
			if (!On(plan.Spaces[plan.StartSpace], out Vector3 start))
			{
				notes.Add("NavMesh: there is no walkable ground in the start room. No creature will move in this dungeon; bake it again and look at the console.");
				return;
			}
			int rooms = 0;
			var cut = new List<string>();
			var path = new NavMeshPath();
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (!space.IsRoom)
				{
					continue;
				}
				rooms++;
				if (!On(space, out Vector3 at) || !NavMesh.CalculatePath(start, at, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
				{
					cut.Add(DungeonAssembler.NameOf(plan, space.Id));
				}
			}
			notes.Add(cut.Count == 0 ? $"NavMesh: every one of {rooms} rooms can be walked to from the start." : $"NavMesh: {cut.Count} of {rooms} rooms cannot be walked to from the start: {string.Join(", ", cut)}.");
		}

		/// <summary>
		/// The body the NavMesh is baked for: the largest that has to walk everywhere, so that it keeps off the walls and does
		/// not cut corners through them. Nothing for a dungeon of the usual size, whose agent does.
		/// </summary>
		/// <remarks>
		/// Its doorways, and the lanes between rock, have to stay open, whatever the voxels round away: a strip of a few voxels is
		/// left in the middle of the narrowest. For the same reason the height ends under the spring of the arches. Any higher and the sides of every
		/// doorway would count as blocked, and the radius would close what is left between them.
		/// </remarks>
		internal static (float radius, float height, float voxel) Walker(DungeonSettings settings)
		{
			float scale = DungeonScale.Of(settings), voxel = Mathf.Min(CoarsestVoxel, NavMeshVoxel * scale);
			if (settings == null || settings.Fits <= 0f && settings.FitsWide <= 0f)
			{
				return (0f, 0f, voxel);
			}
			float radius = Mathf.Min(DungeonScale.WidthOf(settings.Fits, settings.FitsWide) * 0.5f, DungeonMesher.WayHalfWidth * scale - 3f * voxel);
			return (radius, Mathf.Min(settings.Fits, DungeonMesher.DoorSpring * scale - 2f * voxel), voxel);
		}

		/// <summary>The scene of a dungeon with no cut land: sealed, or looking out on what a person made.</summary>
		private static string WithoutLand(DungeonDesign design, string designPath, DungeonOutlook outlook, string scenePath, string folder, string kept, DungeonHandThings things, bool again,
			Action<string, float> progress, DungeonBakeResult result)
		{
			if (again && AssetDatabase.IsValidFolder(folder))
			{
				AssetDatabase.DeleteAsset(folder);
			}
			WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(scenePath).Replace('\\', '/'));
			WorldEditorAssets.EnsureFolder(folder);
			bool untitled = string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
			NewSceneMode mode = untitled ? NewSceneMode.Single : NewSceneMode.Additive;
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
			design = Revive(design, designPath);
			SceneBakeAssets.BakeFolder = folder;
			try
			{
				progress?.Invoke("Building the dungeon", 0.3f);
				SceneWorldSystems.Configure(scene, true);
				foreach (Action<Scene, SceneGenerationRequest, SceneGenerationResult> dress in SceneGenerator.Dress)
				{
					dress?.Invoke(scene, DungeonLand.Ground(design), new SceneGenerationResult());
				}
				Furnish(scene, design, outlook, null, folder, kept, things, result);
				// As the end of a cut: only the look array slices the dungeon shows go with it.
				SceneLookArrayBaker.Bake(scene, folder, result.Wrote);
				if (!EditorSceneManager.SaveScene(scene, scenePath))
				{
					return $"'{scenePath}' could not be saved.";
				}
				result.Wrote.Add(scenePath);
				NetworkedSceneFinish.Verify(scene, result.Notes);
				return null;
			}
			finally
			{
				SceneBakeAssets.BakeFolder = null;
				if (mode == NewSceneMode.Additive)
				{
					EditorSceneManager.CloseScene(scene, true);
				}
			}
		}

		/// <summary>One box round every room, wide enough that no view stands at its glass, ending not far under the lowest floor. Returns its top, world Y.</summary>
		private static float AddBoundary(Scene scene, DungeonOutlook outlook)
		{
			Bounds box = outlook.Bounds;
			box.SetMinMax(box.min - new Vector3(BoundaryMargin, BoundaryUnder, BoundaryMargin), box.max + new Vector3(BoundaryMargin, BoundaryMargin, BoundaryMargin));
			var host = new GameObject("Scene Boundary");
			SceneManager.MoveGameObjectToScene(host, scene);
			host.transform.position = box.center;
			host.AddComponent<SceneBoundary>().BoundarySize = box.size;
			return box.max.y;
		}

		// ── What the last bake made ──────────────────────────────────

		/// <summary>
		/// Brings the last bake's scene, folder, template and atlas entry to the design's name and world when either has changed
		/// since. Returns why it could not, or null.
		/// </summary>
		private static string MoveMade(DungeonDesign design, string scenePath, string folder)
		{
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				if (string.Equals(SceneManager.GetSceneAt(i).path, design.ScenePath, StringComparison.OrdinalIgnoreCase))
				{
					if (SceneManager.sceneCount > 1)
					{
						EditorSceneManager.CloseScene(SceneManager.GetSceneAt(i), true);
					}
					else
					{
						EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
					}
					break;
				}
			}
			if (string.Equals(design.ScenePath, scenePath, StringComparison.Ordinal))
			{
				return null;
			}
			string oldName = Path.GetFileNameWithoutExtension(design.ScenePath);
			string oldFolder = $"{Path.GetDirectoryName(design.ScenePath).Replace('\\', '/')}/{WorldEditorAssets.Sanitize(oldName)} Terrain";
			WorldEditorAssets.EnsureFolder(Path.GetDirectoryName(scenePath).Replace('\\', '/'));
			string refused = AssetDatabase.MoveAsset(design.ScenePath, scenePath);
			if (!string.IsNullOrEmpty(refused))
			{
				return $"The dungeon's scene could not be moved to its new name: {refused}";
			}
			if (AssetDatabase.IsValidFolder(oldFolder) && oldFolder != folder)
			{
				// Cut afresh in a moment; only its old name must go.
				AssetDatabase.DeleteAsset(oldFolder);
			}
			design.ScenePath = scenePath;
			foreach (UnityEngine.Object named in new UnityEngine.Object[] { design.Template, design.Entry })
			{
				if (named != null && named.name == oldName)
				{
					AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(named), WorldEditorAssets.Sanitize(design.SceneName));
				}
			}
			EditorUtility.SetDirty(design);
			return null;
		}

		private const string KeptFolder = "Assets/Scenes";

		/// <summary>
		/// Puts what a person laid by hand in the last bake's scene into a scene of its own while that one is replaced, with any
		/// of its assets out of the folder that is about to be cleared. Returns that scene's path, or null when there is nothing.
		/// </summary>
		/// <param name="things">Finds the doors, traps, spawners and other things that were changed or added; null leaves those.</param>
		internal static string KeepYours(string sceneName, string scenePath, string folder, List<string> notes, DungeonHandThings things = null)
		{
			List<DungeonHandThings.Seen> seen = things != null ? DungeonHandThings.Look(scenePath) : null;
			bool untitled = string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
			Scene old = EditorSceneManager.OpenScene(scenePath, untitled ? OpenSceneMode.Single : OpenSceneMode.Additive);
			string path = null;
			Scene holder = default;
			Scene Holder() => holder = holder.IsValid() ? holder : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			void SaveAssetsOf(UnityEngine.Object[] of)
			{
				string ownFolder = $"{folder.Substring(0, folder.Length - " Terrain".Length)} Exterior";
				foreach (UnityEngine.Object used in EditorUtility.CollectDependencies(of))
				{
					string asset = AssetDatabase.GetAssetPath(used);
					// The dungeon's own list of pieces is written anew; whatever points at it is linked to the new one.
					if (!string.IsNullOrEmpty(asset) && asset.StartsWith(folder + "/", StringComparison.Ordinal) && !(AssetDatabase.LoadMainAssetAtPath(asset) is DungeonLayout))
					{
						WorldEditorAssets.EnsureFolder(ownFolder);
						AssetDatabase.MoveAsset(asset, AssetDatabase.GenerateUniqueAssetPath($"{ownFolder}/{Path.GetFileName(asset)}"));
					}
				}
			}
			GameObject yours = DungeonLand.FindYours(old);
			int laid = yours != null ? yours.transform.childCount : 0;
			// First, while everything they point at still stands there.
			things?.Collect(old, seen, Holder, SaveAssetsOf);
			if (laid > 0)
			{
				SaveAssetsOf(new UnityEngine.Object[] { yours });
				SceneManager.MoveGameObjectToScene(yours, Holder());
				notes.Add($"Kept: {laid} object(s) under \"{DungeonLand.YoursName}\".");
			}
			if (holder.IsValid())
			{
				path = $"{KeptFolder}/Kept exterior of {WorldEditorAssets.Sanitize(sceneName)}.unity";
				EditorSceneManager.SaveScene(holder, path);
				EditorSceneManager.CloseScene(holder, true);
			}
			if (SceneManager.sceneCount > 1)
			{
				EditorSceneManager.CloseScene(old, true);
			}
			else
			{
				EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			}
			return path;
		}

		/// <summary>Moves what <see cref="KeepYours"/> kept into the new scene.</summary>
		internal static void TakeYours(Scene scene, string kept)
		{
			if (kept == null)
			{
				return;
			}
			Scene active = SceneManager.GetActiveScene();
			Scene holder = OpenBeside(kept);
			GameObject yours = DungeonLand.FindYours(holder);
			if (yours != null)
			{
				SceneManager.MoveGameObjectToScene(yours, scene);
			}
			EditorSceneManager.CloseScene(holder, true);
			if (active.IsValid() && active.isLoaded)
			{
				SceneManager.SetActiveScene(active);
			}
		}

		/// <summary>Stands the doors, traps, spawners and other things that <see cref="KeepYours"/> kept in the new dungeon.</summary>
		internal static void TakeThings(DungeonBuilding building, string kept, DungeonHandThings things, List<string> notes)
		{
			Scene active = SceneManager.GetActiveScene();
			Scene? holder = kept != null ? OpenBeside(kept) : (Scene?)null;
			things.Put(building.transform, holder, notes);
			if (holder.HasValue)
			{
				EditorSceneManager.CloseScene(holder.Value, true);
			}
			if (active.IsValid() && active.isLoaded)
			{
				SceneManager.SetActiveScene(active);
			}
		}

		/// <summary>Opens a scene beside the one being made, which is untitled: loaded as a prefab stage's preview would be, since nothing opens additively beside an untitled scene.</summary>
		private static Scene OpenBeside(string path) => EditorSceneManager.OpenPreviewScene(path);

		internal static void DropKept(string kept)
		{
			if (kept != null && File.Exists(kept))
			{
				AssetDatabase.DeleteAsset(kept);
			}
		}

		// ── Its place, its template ──────────────────────────────────

		internal static WorldAtlasScene EnsureEntry(DungeonDesign design, DungeonOutlook outlook, SceneBiomeMapHolder land, List<string> wrote)
		{
			WorldAtlasScene entry = design.Entry != null ? design.Entry : WorldAtlasScene.Find(design.SceneName);
			if (entry == null)
			{
				entry = WorldEditorAssets.Create<WorldAtlasScene>(WorldEditorAssets.ScenesFolder, design.SceneName);
			}
			wrote.Add(AssetDatabase.GetAssetPath(entry));
			Vector3 size = outlook.Bounds.size;
			entry.SceneName = design.SceneName;
			entry.Placed = true;
			entry.Body = design.Body;
			entry.Layer = design.Layer;
			entry.Latitude = design.Latitude;
			entry.Longitude = design.Longitude;
			entry.HeadingDegrees = design.HeadingDegrees;
			entry.SizeKm = new Vector2(size.x / 1000f, size.z / 1000f);
			// Its land is the planet's only when it was cut from it.
			entry.CutRadiusKm = design.Exterior == DungeonExterior.Planet ? land.RadiusKm : 0f;
			entry.BiomeMap = land.Map;
			// No rain falls and no storm forms indoors; the sky over the land is still the planet's. Open ground has the weather of
			// the land it lies in, and the rooms beside it their roofs.
			bool open = DungeonOutside.HasOpenGround(outlook.Plan);
			entry.Shelter = open ? land.Shelter : null;
			entry.Weather = open ? WeatherSceneMode.Own : WeatherSceneMode.None;
			entry.WeatherDirector = open;
			EditorUtility.SetDirty(entry);
			return entry;
		}

		private static DungeonTemplate EnsureTemplate(DungeonDesign design, List<string> wrote)
		{
			DungeonTemplate template = design.Template;
			if (template == null)
			{
				template = WorldEditorAssets.FindAll<DungeonTemplate>().Find(t => t.DungeonSceneName == design.SceneName);
			}
			if (template == null)
			{
				template = WorldEditorAssets.Create<DungeonTemplate>(TemplatesFolder, design.SceneName);
			}
			wrote.Add(AssetDatabase.GetAssetPath(template));
			template.DungeonSceneName = design.SceneName;
			template.DisplayName = string.IsNullOrWhiteSpace(design.DisplayName) ? design.SceneName : design.DisplayName;
			template.Description = design.Description;
			if (template.Difficulties == null || template.Difficulties.Count == 0)
			{
				// A first set to tune: what a person changes on the template is kept by every later bake.
				template.Difficulties = DefaultDifficulties();
			}
			EditorUtility.SetDirty(template);
			return template;
		}

		/// <summary>Normal, Hard and Nightmare: the enemies' health, the lives and what is found go up together.</summary>
		public static List<DungeonDifficultyDefinition> DefaultDifficulties() => new List<DungeonDifficultyDefinition>
		{
			new DungeonDifficultyDefinition { Name = "Normal" },
			new DungeonDifficultyDefinition
			{
				Name = "Hard",
				EnemyResourceMultiplier = 1.75f,
				LivesPerCharacter = 5,
				LootQuantityMultiplier = 1.4f,
				CurrencyMultiplier = 1.5f,
			},
			new DungeonDifficultyDefinition
			{
				Name = "Nightmare",
				MinimumPartySize = 2,
				EnemyResourceMultiplier = 3f,
				LivesPerCharacter = 2,
				LootQuantityMultiplier = 2f,
				CurrencyMultiplier = 2.25f,
			},
		};
	}
}
#endif
