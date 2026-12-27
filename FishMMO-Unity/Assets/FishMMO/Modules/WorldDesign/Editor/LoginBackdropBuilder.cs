using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishMMO.Shared.Atlas;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.NameGeneration;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Builds the login screen's world: a small temperate woodland cut by the scene generator, with a town in it. The
	/// account's characters stand in the town square between a building's fires; the camera circles in the sky outside the
	/// town and flies down, in at the gate and up the main street to them. Then boots it with the login UI and clears the old
	/// hand-made backdrop out of the login UI scene.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The scene is a world scene in every way the content build cares about (its ground, biome art, sky and weather are
	/// baked and shipped like any other's) and is flagged <see cref="WorldSceneSettings.ClientBackdrop"/>, which keeps it
	/// out of the world scene details cache, so no server hosts it and nothing can send a character there.
	/// </para>
	/// <para>
	/// The rig (the stand, its fires, the circle and the flight) is placed once; a later build keeps it, so hand tuning in
	/// the scene view survives. <see cref="Replace"/> places it again from the town: its streets and fires are read from what
	/// the cut baked. A cut with no such town has the rig at a shrine or the like instead.
	/// </para>
	/// </remarks>
	public static class LoginBackdropBuilder
	{
		public const string SceneName = "LoginBackdrop";
		/// <summary>The world the backdrop is cut from: it stands beside this scene, on its body and layer.</summary>
		public const string NeighbourScene = "Moron 2";
		public const string WoodlandBiomePath = "Assets/FishMMO/Modules/WorldSimulation/Templates/Biomes/Woodland.asset";
		public const string LoginGuiScenePath = "Assets/Scenes/Client/ClientLoginGUI.unity";
		public const string PostbootScenePath = "Assets/Scenes/Client/ClientPostboot.unity";
		public const string RigName = "Login Backdrop";
		public static readonly Vector2 SizeKm = new Vector2(1.5f, 1.5f);

		/// <summary>What the login UI scene held of the old backdrop, removed once this one is in.</summary>
		private static readonly string[] OldBackdropRoots = { "CameraSpline", "WorldSceneSettings", "LoginTerrain", "SunAndMoon", "1" };

		/// <summary>Sites a character could stand at, best first.</summary>
		private static readonly POIType[] StandKinds = { POIType.Shrine, POIType.StoneCircle, POIType.Ruins, POIType.Statue };

		private const string ClientAssembly = "FishMMO.Client";

		[DashboardTool(DashboardToolAttribute.Maintenance, "Build login backdrop", Section = "Login", Order = 1,
			Tooltip = "Cuts the login screen's world if it is missing, places its character stand and fly-in if they are missing, bakes its terrain arrays and boots it with the login UI.")]
		public static void BuildFromDashboard() => Report(Build(false, false));

		[DashboardTool(DashboardToolAttribute.Maintenance, "Re-place login backdrop rig", Section = "Login", Order = 2,
			Confirm = "Places the character stand, its fires, the camera's circle and its flight again in the town, replacing any hand tuning. Continue?",
			Tooltip = "Places the character stand, its fires, the camera's circle and its flight again in the town.")]
		public static void Replace() => Report(PlaceAgain());

		/// <summary>Places the rig again in the cut there is; nothing else in the scene changes, so nothing is baked again.</summary>
		public static List<string> PlaceAgain()
		{
			var notes = new List<string>();
			string scenePath = ExistingScenePath();
			if (scenePath == null)
			{
				notes.Add("FAILED: the backdrop has not been cut.");
				return notes;
			}
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				notes.Add("FAILED: cancelled while saving open scenes.");
				return notes;
			}
			Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
			Dress(scene, true, notes);
			if (!notes.Any(n => n.StartsWith("FAILED", StringComparison.Ordinal)))
			{
				EditorSceneManager.SaveScene(scene);
			}
			return notes;
		}

		[DashboardTool(DashboardToolAttribute.Maintenance, "Place login torches", Section = "Login", Order = 4,
			Tooltip = "Puts the two torches the characters stand between in the login backdrop, replacing those there. Nothing else in the scene changes.")]
		public static void ReplaceTorches() => Report(PlaceTorchesAgain());

		/// <summary>Headless entry for <see cref="ReplaceTorches"/>. Exits 0 on success.</summary>
		public static void TorchesBatch()
		{
			List<string> notes = PlaceTorchesAgain();
			Report(notes);
			EditorApplication.Exit(notes.Any(n => n.StartsWith("FAILED", StringComparison.Ordinal) || n.StartsWith("WARNING", StringComparison.Ordinal)) ? 1 : 0);
		}

		private static List<string> PlaceTorchesAgain()
		{
			var notes = new List<string>();
			string scenePath = ExistingScenePath();
			if (scenePath == null)
			{
				notes.Add("FAILED: the backdrop has not been cut.");
				return notes;
			}
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				notes.Add("FAILED: cancelled while saving open scenes.");
				return notes;
			}
			Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
			GameObject rig = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RigName);
			if (rig == null)
			{
				notes.Add("FAILED: the backdrop has no rig to stand torches at.");
				return notes;
			}
			PlaceTorches(rig, notes);
			EditorSceneManager.MarkSceneDirty(scene);
			EditorSceneManager.SaveScene(scene);
			return notes;
		}

		[DashboardTool(DashboardToolAttribute.Maintenance, "Re-cut login backdrop", Section = "Login", Order = 3,
			Confirm = "Cuts the login backdrop's terrain again and places its rig again. Continue?",
			Tooltip = "Cuts the login screen's world again from the generator, then places its rig.")]
		public static void Recut() => Report(Build(true, true));

		/// <summary>
		/// Headless entry: <c>-executeMethod FishMMO.Shared.WorldDesign.LoginBackdropBuilder.BuildBatch</c>, with
		/// <c>-recut</c> to cut the terrain again and <c>-rerig</c> to place the rig again. Exits 0 on success.
		/// </summary>
		public static void BuildBatch()
		{
			string[] args = Environment.GetCommandLineArgs();
			bool recut = args.Contains("-recut");
			bool rerig = recut || args.Contains("-rerig");
			List<string> notes = null;
			bool ok = false;
			try
			{
				notes = rerig && !recut ? PlaceAgain() : Build(recut, rerig);
				ok = !notes.Any(n => n.StartsWith("FAILED", StringComparison.Ordinal));
			}
			catch (Exception ex)
			{
				Debug.LogError($"[Login backdrop] {ex}");
			}
			if (notes != null)
			{
				Report(notes);
			}
			EditorApplication.Exit(ok ? 0 : 1);
		}

		private static void Report(List<string> notes)
		{
			Debug.Log("[Login backdrop]\n  " + string.Join("\n  ", notes));
		}

		/// <summary>Builds the backdrop; the notes say what was done, and a FAILED note why it stopped.</summary>
		public static List<string> Build(bool recut, bool rerig)
		{
			var notes = new List<string>();
			if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				notes.Add("FAILED: cancelled while saving open scenes.");
				return notes;
			}

			string scenePath = ExistingScenePath();
			if (scenePath == null || recut)
			{
				scenePath = Cut(scenePath != null, notes);
				if (scenePath == null)
				{
					return notes;
				}
				rerig = true;
			}
			else
			{
				notes.Add($"Kept the cut at '{scenePath}'.");
			}

			Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
			Dress(scene, rerig, notes);
			if (notes.Any(n => n.StartsWith("FAILED", StringComparison.Ordinal)))
			{
				return notes;
			}
			EditorSceneManager.SaveScene(scene);

			List<TerrainArrayBakeReport> baked = TerrainArrayBaker.BakeScene(scene, false);
			notes.Add($"Terrain arrays: {baked?.Count ?? 0} report(s).");
			/* The grass, scatter and ground colour bake again, now the arrays exist. The cut bakes them when its terrain is
			 * finished, before any arrays: its colour copies and ground colour came out empty, and the client fell back to
			 * reading the arrays back from the GPU, which WebGPU cannot do (no ground colour, no grass). */
			var terrains = new List<Terrain>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				terrains.AddRange(root.GetComponentsInChildren<Terrain>(true));
			}
			var bakeNotes = new List<string>();
			SceneTerrainEvents.RaiseFinished(scene, terrains, bakeNotes);
			foreach (string note in bakeNotes)
			{
				notes.Add($"Terrain details: {note}");
			}
			EditorSceneManager.MarkSceneDirty(scene);
			EditorSceneManager.SaveScene(scene);

			ClientOnly(scene, notes);

			BootWithLogin(notes);
			ClearOldBackdrop(notes);
			AssetDatabase.SaveAssets();
			return notes;
		}

		/// <summary>The backdrop scene's path when it has been cut, else null.</summary>
		public static string ExistingScenePath()
		{
			return WorldEditorAssets.WorldScenePaths().FirstOrDefault(p =>
				string.Equals(Path.GetFileNameWithoutExtension(p), SceneName, StringComparison.Ordinal));
		}

		// ── The cut ─────────────────────────────────────────────

		private static string Cut(bool replace, List<string> notes)
		{
			WorldAtlasScene neighbour = WorldAtlasScene.Find(NeighbourScene);
			if (neighbour == null || neighbour.Body == null)
			{
				notes.Add($"FAILED: no atlas entry for '{NeighbourScene}' to stand the backdrop beside.");
				return null;
			}
			var woodland = AssetDatabase.LoadAssetAtPath<BiomeTemplate>(WoodlandBiomePath);
			if (woodland == null)
			{
				notes.Add($"FAILED: no woodland biome at '{WoodlandBiomePath}'.");
				return null;
			}

			var request = new SceneGenerationRequest
			{
				SceneName = SceneName,
				Body = neighbour.Body,
				Layer = neighbour.Layer,
				Latitude = neighbour.Latitude,
				Longitude = neighbour.Longitude,
				SizeKm = SizeKm,
				FineDetail = true,
				Erosion = true,
				Rivers = true,
				ReplaceExisting = replace,
				PointsOfInterest = SiteSettings(),
				// Every land biome becomes woodland: the backdrop is temperate wherever on the planet it is cut.
				BiomeOverrides = SceneBiomeOverrides.Of(new List<BiomeOverride> { new BiomeOverride { From = null, To = woodland } }),
			};
			SceneGenerationResult result = SceneGenerator.Generate(request);
			if (result == null || !result.Success)
			{
				notes.Add($"FAILED: the cut failed: {result?.Problem ?? "no result"}");
				return null;
			}
			notes.Add($"Cut '{result.ScenePath}' ({SizeKm.x} × {SizeKm.y} km) beside '{NeighbourScene}'. Biomes: {result.BiomeSummary}");
			return result.ScenePath;
		}

		/// <summary>A few sites, one of them a shrine for the character to stand at.</summary>
		private static PointOfInterestSettings SiteSettings()
		{
			string path = PointOfInterestSettings.PathBeside($"{WorldEditorAssets.ScenesFolder}/{SceneName}.asset", WorldEditorAssets.Sanitize(SceneName));
			var settings = AssetDatabase.LoadAssetAtPath<PointOfInterestSettings>(path);
			if (settings == null)
			{
				WorldEditorAssets.EnsureFolder(WorldEditorAssets.ScenesFolder);
				settings = ScriptableObject.CreateInstance<PointOfInterestSettings>();
				AssetDatabase.CreateAsset(settings, path);
			}
			settings.Density = PointOfInterestDensity.Sparse;
			settings.Overrides = new List<PointOfInterestKindOverride>
			{
				new PointOfInterestKindOverride { Kind = POIType.Shrine, Min = 1, Max = 1 },
				new PointOfInterestKindOverride { Kind = POIType.Ruins, Min = 0, Max = 1 },
				new PointOfInterestKindOverride { Kind = POIType.StoneCircle, Min = 0, Max = 1 },
			};
			EditorUtility.SetDirty(settings);
			AssetDatabase.SaveAssetIfDirty(settings);
			return settings;
		}

		// ── The scene ───────────────────────────────────────────

		private static void Dress(Scene scene, bool rerig, List<string> notes)
		{
			WorldSceneSettings settings = FindIn<WorldSceneSettings>(scene);
			if (settings == null)
			{
				notes.Add("FAILED: the cut has no WorldSceneSettings.");
				return;
			}
			settings.ClientBackdrop = true;
			EditorUtility.SetDirty(settings);

			StripGameplay(scene, notes);
			StripNavMesh(scene, notes);

			GameObject rig = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RigName);
			if (rig != null && !rerig)
			{
				notes.Add("Kept the placed rig (Re-place to place it again).");
				return;
			}
			if (rig != null)
			{
				UnityEngine.Object.DestroyImmediate(rig);
			}
			PlaceRig(scene, notes);
		}

		/// <summary>
		/// Takes out what only makes sense in a hosted world: networked objects, spawners, gathering nodes, teleporters,
		/// and the test harness's walker and camera. The login screen is drawn by the boot scene's camera, and nothing
		/// here is ever spawned by a server.
		/// </summary>
		private static void StripGameplay(Scene scene, List<string> notes)
		{
			var doomed = new HashSet<GameObject>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Component c in root.GetComponentsInChildren<Component>(true))
				{
					if (c == null)
					{
						continue;
					}
					Type t = c.GetType();
					string name = t.Name;
					string ns = t.Namespace ?? string.Empty;
					bool gameplay = c is Nucleus.Integrations.Unity.Systems.NetworkSystemObject
						|| name.Contains("Spawner") || name.Contains("Teleporter") || name == "GatheringNode"
						|| ns.StartsWith("FishMMO.TestHarness", StringComparison.Ordinal)
						|| (c is Camera cam && cam.CompareTag("MainCamera"))
						|| c is AudioListener;
					if (gameplay)
					{
						doomed.Add(c.gameObject);
					}
				}
			}
			int removed = 0;
			foreach (GameObject go in doomed)
			{
				if (go != null)
				{
					UnityEngine.Object.DestroyImmediate(go);
					removed++;
				}
			}
			notes.Add($"Stripped {removed} gameplay object(s) (networked, spawners, nodes, teleporters, harness).");
		}

		/// <summary>The scene's NavMesh surfaces: only a scene server walks a NavMesh, and none hosts this scene.</summary>
		private static void StripNavMesh(Scene scene, List<string> notes)
		{
			int removed = 0;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Unity.AI.Navigation.NavMeshSurface surface in root.GetComponentsInChildren<Unity.AI.Navigation.NavMeshSurface>(true))
				{
					UnityEngine.Object.DestroyImmediate(surface);
					removed++;
				}
			}
			if (removed > 0)
			{
				notes.Add($"Removed {removed} NavMesh surface(s).");
			}
		}

		/// <summary>
		/// Keeps every part of the backdrop out of a server build: no NavMesh in the scene server's catalogue or on disk,
		/// and the scene, its atlas entry and its content in client groups (the Addressables rules know backdrops, so a
		/// later re-sort keeps them there).
		/// </summary>
		private static void ClientOnly(Scene scene, List<string> notes)
		{
			SceneNavMeshCatalogueEditor.Remove(SceneName);
			string navMesh = $"{Path.GetDirectoryName(scene.path)?.Replace('\\', '/')}/{WorldEditorAssets.Sanitize(SceneName)} Terrain/{WorldEditorAssets.Sanitize(SceneName)} NavMesh.asset";
			var settings = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
			if (File.Exists(navMesh))
			{
				string guid = AssetDatabase.AssetPathToGUID(navMesh);
				if (settings != null && !string.IsNullOrEmpty(guid))
				{
					settings.RemoveAssetEntry(guid);
				}
				AssetDatabase.DeleteAsset(navMesh);
				notes.Add($"Deleted the NavMesh '{navMesh}' (no server hosts the backdrop).");
			}
			int moved = AddressablesDashboard.MoveClientBackdropEntries(settings, notes);
			notes.Add(moved > 0 ? $"Addressables: {moved} backdrop entr{(moved == 1 ? "y" : "ies")} made client-only." : "Addressables: the backdrop is already client-only.");
		}

		private static void PlaceRig(Scene scene, List<string> notes)
		{
			Physics.SyncTransforms();
			if (!PlaceInTown(scene, notes))
			{
				PlaceAtSite(scene, notes);
			}
			GameObject rig = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RigName);
			if (rig != null)
			{
				PlaceTorches(rig, notes);
			}
		}

		/// <summary>
		/// The two torches the characters stand between. The stand moves them to the ends of its row
		/// (CharacterSelectLayout.Torch), so where they are here is only where one character has them.
		/// </summary>
		private static void PlaceTorches(GameObject rig, List<string> notes)
		{
			Component stand = rig.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c != null && c.GetType().Name == "CharacterSelectPreview");
			var piece = AssetDatabase.LoadAssetAtPath<GameObject>($"{SharedPieces}/{TorchPiece}.prefab");
			if (stand == null || piece == null)
			{
				notes.Add($"WARNING: no {(stand == null ? "character stand" : $"'{TorchPiece}'")} for the torches.");
				return;
			}
			Transform old = rig.transform.Find("Torches");
			if (old != null)
			{
				UnityEngine.Object.DestroyImmediate(old.gameObject);
			}
			var torches = new GameObject("Torches");
			torches.transform.SetParent(rig.transform, false);
			Component burning = AddClient(torches, "FishMMO.Client.PlacedFires", notes);
			if (burning == null)
			{
				return;
			}
			var fires = new SerializedObject(burning);
			var preview = new SerializedObject(stand);
			SerializedProperty flames = fires.FindProperty("Flames"), posts = preview.FindProperty("Torches");
			fires.FindProperty("Kind").intValue = (int)SceneEmitterKind.Torch;
			flames.arraySize = posts.arraySize = 2;
			Transform spot = stand.transform;
			string looks = $"{Path.GetDirectoryName(rig.scene.path)?.Replace('\\', '/')}/{WorldEditorAssets.Sanitize(SceneName)} Terrain";
			for (int i = 0; i < 2; i++)
			{
				var torch = new GameObject(i == 0 ? "Torch Left" : "Torch Right");
				torch.transform.SetParent(torches.transform, false);
				// The stand faces the viewer: its right is the viewer's left.
				torch.transform.SetPositionAndRotation(spot.position + spot.right * (i == 0 ? 1f : -1f), spot.rotation);
				var post = (GameObject)PrefabUtility.InstantiatePrefab(piece, torch.transform);
				post.transform.SetLocalPositionAndRotation(Vector3.down * TorchSunk, Quaternion.identity);
				foreach (Collider collider in post.GetComponentsInChildren<Collider>(true))
				{
					collider.enabled = false;   // the stand looks for the ground under where it puts one
				}
				foreach (Renderer renderer in post.GetComponentsInChildren<Renderer>(true))
				{
					// The scene's own copies of the materials, which everything else in it is drawn with.
					renderer.sharedMaterials = renderer.sharedMaterials
						.Select(m => m == null ? null : AssetDatabase.LoadAssetAtPath<Material>($"{looks}/{m.name} (scene look).mat") ?? m).ToArray();
				}
				Transform flame = Child(torch.transform, "Flames", torch.transform.position + Vector3.up * (TorchFlameHeight - TorchSunk), Quaternion.identity);
				flames.GetArrayElementAtIndex(i).objectReferenceValue = flame;
				posts.GetArrayElementAtIndex(i).objectReferenceValue = torch.transform;
			}
			preview.FindProperty("TorchFlames").objectReferenceValue = burning;
			fires.ApplyModifiedPropertiesWithoutUndo();
			preview.ApplyModifiedPropertiesWithoutUndo();
			notes.Add("Two torches beside the character stand.");
		}

		// ── The rig in the town ─────────────────────────────────

		/// <summary>How high over the ground the camera flies along the road and the street.</summary>
		private const float FlightHeight = 1.8f;
		/// <summary>How far outside the gate the dive comes down to the ground.</summary>
		private const float ApproachMetres = 72f;
		/// <summary>How far beyond that the circle's middle is, and how high over the highest ground under the circle it is.</summary>
		private const float CircleBeyondMetres = 185f, CircleOverGround = 62f;
		private const float CircleRadius = 65f;
		/// <summary>The most a pair of fires' heights differ, and how far apart they are, to be a building's front.</summary>
		private const float FrontHeight = 0.6f, FrontNear = 4f, FrontFar = 14f;
		/// <summary>How far in front of the fires the characters stand, and the camera from them.</summary>
		private const float StandFromFront = 3.2f, CameraFromStand = 5.2f;
		private const string FirePiece = "Structure_CampfireRing_0";
		/// <summary>A pitch torch on a pole, and how high over its foot it burns (StructurePieces' own flame).</summary>
		private const string TorchPiece = "Structure_TorchPost_0";
		private const float TorchFlameHeight = 2.92f;
		/// <summary>How much of the post is in the ground, so its flame is over the characters' heads and inside the picture.</summary>
		private const float TorchSunk = 0.95f;
		private const string SharedPieces = "Assets/Prefabs/Shared/Biomes/Generated/Prefabs/Structures";

		/// <summary>
		/// The stand between a building's fires on the town square, the flight up the street to it from outside the gate, and
		/// the circle in the sky beyond. False, with a note, when the cut has no town with those.
		/// </summary>
		private static bool PlaceInTown(Scene scene, List<string> notes)
		{
			ScenePointsOfInterest data = FindIn<SceneSiteEmitters>(scene)?.Points;
			PointOfInterestRecord town = null;
			ScenePath street = null, road = null;
			foreach (PointOfInterestRecord record in data != null ? data.Points : new List<PointOfInterestRecord>())
			{
				if (town != null && record.Radius <= town.Radius)
				{
					continue;
				}
				ScenePath main = null, inward = null;
				foreach (ScenePath way in data.Paths.Where(p => p.Class != ScenePathClass.Street && p.Points.Length > 1 && p.FromId != p.ToId && (p.FromId == record.Id || p.ToId == record.Id)))
				{
					// The main street: the longest whose outer end a road comes to.
					foreach (ScenePath s in data.Paths.Where(p => p.Class == ScenePathClass.Street && p.FromId == record.Id && p.Points.Length > 4))
					{
						float onto = way.Points.Min(p => Flat(p, Outer(s, record.Position)));
						if (onto < 8f && (main == null || s.Points.Length > main.Points.Length))
						{
							main = s;
							inward = way;
						}
					}
				}
				if (main != null)
				{
					town = record;
					street = main;
					road = inward;
				}
			}
			if (town == null)
			{
				notes.Add("No town with a road into its main street.");
				return false;
			}

			// Up the street, from its gate end to its square end.
			List<Vector3> up = street.Points.ToList();
			if (Flat(up[0], town.Position) < Flat(up[up.Count - 1], town.Position))
			{
				up.Reverse();
			}
			Vector3 gate = up[0], square = up[up.Count - 1];

			// The pair of fires before one front, nearest the square.
			List<Vector3> fires = data.Emitters.Where(e => e.Kind == SceneEmitterKind.Fire && Flat(e.Position, town.Position) < town.Radius).Select(e => e.Position).ToList();
			Vector3 front = Vector3.zero, facing = Vector3.zero;
			float nearest = float.MaxValue;
			for (int a = 0; a < fires.Count; a++)
			{
				for (int b = a + 1; b < fires.Count; b++)
				{
					Vector3 middle = (fires[a] + fires[b]) * 0.5f;
					float apart = Flat(fires[a], fires[b]), away = Flat(middle, square);
					if (apart < FrontNear || apart > FrontFar || Mathf.Abs(fires[a].y - fires[b].y) > FrontHeight || away >= nearest)
					{
						continue;
					}
					Vector3 along = fires[b] - fires[a];
					Vector3 out1 = new Vector3(along.z, 0f, -along.x).normalized;
					// Out from the front is where there is room.
					facing = Room(middle, out1) >= Room(middle, -out1) ? out1 : -out1;
					front = middle;
					nearest = away;
				}
			}
			if (nearest > 40f)
			{
				notes.Add($"'{town.Name}' has no pair of fires before a building on its square.");
				return false;
			}

			Vector3 stand = Ground(scene, new Vector3(front.x, square.y, front.z) + facing * StandFromFront, square.y + 2f);
			Vector3 perch = Ground(scene, stand + facing * CameraFromStand, square.y + 2f) + Vector3.up * 1.65f;

			var rig = new GameObject(RigName);
			SceneManager.MoveGameObjectToScene(rig, scene);
			Transform spot = Child(rig.transform, "Character Spot", stand, Quaternion.LookRotation(facing, Vector3.up));
			Transform head = Child(spot, "Look At", stand + Vector3.up * 1.0f, Quaternion.identity);

			// The approach: straight out from the gate the way the road goes, or the nearest way to it that is clear.
			Vector3 outward = Outward(road, gate, town.Position);
			Vector3 best = outward;
			for (int i = 0; i < 25; i++)
			{
				float angle = (i + 1) / 2 * 3f * (i % 2 == 0 ? 1f : -1f);
				Vector3 way = Quaternion.AngleAxis(angle, Vector3.up) * outward;
				if (ClearRun(scene, gate, way))
				{
					best = way;
					break;
				}
				if (i == 24)
				{
					notes.Add("WARNING: no clear way in to the gate; look the flight over.");
				}
			}

			var route = new List<Vector3>();
			for (int i = 6; i >= 1; i--)
			{
				route.Add(Ground(scene, gate + best * (ApproachMetres * i / 6f)) + Vector3.up * FlightHeight);
			}
			float gone = float.MaxValue;
			for (int i = 0; i < up.Count; i++)
			{
				gone += i > 0 ? Vector3.Distance(up[i - 1], up[i]) : 0f;
				if (gone >= 14f && Vector3.Distance(up[i], perch) > 14f)
				{
					route.Add(up[i] + Vector3.up * FlightHeight);
					gone = 0f;
				}
			}
			route.Add(perch);

			var flyIn = new GameObject("Fly-in");
			flyIn.transform.SetParent(rig.transform, false);
			var container = flyIn.AddComponent<SplineContainer>();
			var spline = new Spline();
			foreach (Vector3 p in route)
			{
				spline.Add(new BezierKnot((float3)p), TangentMode.AutoSmooth);   // knots are in world space
			}
			container.Spline = spline;

			Vector3 over = route[0] + best * CircleBeyondMetres;
			over.y = HighestGround(scene, over, CircleRadius * 1.15f) + CircleOverGround;
			Transform circle = Child(rig.transform, "Circle", over, Quaternion.identity);

			PlaceFires(scene, rig.transform, stand, facing, square.y, notes);
			Wire(rig, spot, head, flyIn, container, circle, CircleRadius, notes);
			EditorSceneManager.MarkSceneDirty(scene);
			notes.Add($"Rig in '{town.Name}': stand {stand}, facing {facing}, gate {gate}, flight in over {route[0]}, {spline.GetLength():0} m over {route.Count} knots, circle at {over}.");
			return true;
		}

		/// <summary>Two campfires either side of the camera's end of the stand, out of its picture, so the faces are lit at night.</summary>
		private static void PlaceFires(Scene scene, Transform rig, Vector3 stand, Vector3 facing, float floor, List<string> notes)
		{
			string beside = $"{Path.GetDirectoryName(scene.path)?.Replace('\\', '/')}/{WorldEditorAssets.Sanitize(SceneName)} Terrain/{FirePiece}.prefab";
			var piece = AssetDatabase.LoadAssetAtPath<GameObject>(beside) ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{SharedPieces}/{FirePiece}.prefab");
			if (piece == null)
			{
				notes.Add($"WARNING: no '{FirePiece}' to light the stand with.");
				return;
			}
			var fires = new GameObject("Fires");
			fires.transform.SetParent(rig, false);
			Component placed = AddClient(fires, "FishMMO.Client.PlacedFires", notes);
			if (placed == null)
			{
				return;
			}
			var so = new SerializedObject(placed);
			SerializedProperty flames = so.FindProperty("Flames");
			Vector3 right = Vector3.Cross(Vector3.up, facing);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 at = Ground(scene, stand + facing * 2.6f + right * (side * 5.4f), floor + 2f);
				var fire = (GameObject)PrefabUtility.InstantiatePrefab(piece, fires.transform);
				fire.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 40f * side, 0f));
				Transform flame = Child(fires.transform, "Flames", at + Vector3.up * 0.15f, Quaternion.identity);
				flames.InsertArrayElementAtIndex(flames.arraySize);
				flames.GetArrayElementAtIndex(flames.arraySize - 1).objectReferenceValue = flame;
			}
			so.ApplyModifiedPropertiesWithoutUndo();
		}

		private static void Wire(GameObject rig, Transform spot, Transform head, GameObject flyIn, SplineContainer container, Transform circle, float radius, List<string> notes)
		{
			Component cinematic = AddClient(flyIn, "FishMMO.Client.CinematicCamera", notes);
			Set(cinematic, "SplineContainer", container);
			Set(cinematic, "LookAtTarget", head);
			Set(cinematic, "CircleCentre", circle);
			if (cinematic != null)
			{
				var so = new SerializedObject(cinematic);
				so.FindProperty("CircleRadius").floatValue = radius;
				so.ApplyModifiedPropertiesWithoutUndo();
			}
			Component preview = AddClient(spot.gameObject, "FishMMO.Client.CharacterSelectPreview", notes);
			Set(preview, "Spot", spot);
			Component backdrop = AddClient(rig, "FishMMO.Client.LoginBackdrop", notes);
			Set(backdrop, "Cinematic", cinematic);
		}

		private static Transform Child(Transform parent, string name, Vector3 at, Quaternion rotation)
		{
			var child = new GameObject(name).transform;
			child.SetParent(parent, false);
			child.SetPositionAndRotation(at, rotation);
			return child;
		}

		private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

		private static Vector3 Outer(ScenePath way, Vector3 centre) =>
			Flat(way.Points[0], centre) > Flat(way.Points[way.Points.Length - 1], centre) ? way.Points[0] : way.Points[way.Points.Length - 1];

		/// <summary>How much open room there is from <paramref name="from"/> at chest height, metres, up to 20.</summary>
		private static float Room(Vector3 from, Vector3 way) =>
			Physics.Raycast(from + way * 0.8f, way, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 20f;

		/// <summary>The way the road leaves the gate: to where it is about an approach's length out, or straight out of the town.</summary>
		private static Vector3 Outward(ScenePath road, Vector3 gate, Vector3 centre)
		{
			Vector3 far = gate + (gate - centre);
			float off = float.MaxValue;
			foreach (Vector3 p in road.Points)
			{
				float d = Mathf.Abs(Flat(p, gate) - ApproachMetres);
				if (d < off && Flat(p, centre) > Flat(gate, centre))
				{
					off = d;
					far = p;
				}
			}
			Vector3 way = far - gate;
			way.y = 0f;
			return way.normalized;
		}

		/// <summary>Whether nothing stands in a bird's way low over the ground from the gate out along <paramref name="way"/>.</summary>
		private static bool ClearRun(Scene scene, Vector3 gate, Vector3 way)
		{
			Vector3 from = Ground(scene, gate) + Vector3.up * (FlightHeight + 0.4f);
			for (float d = 6f; d <= ApproachMetres; d += 6f)
			{
				Vector3 to = Ground(scene, gate + way * d) + Vector3.up * (FlightHeight + 0.4f);
				if (Mathf.Abs(to.y - from.y) > 4f || Physics.SphereCast(from, 1f, (to - from).normalized, out _, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
				{
					return false;
				}
				from = to;
			}
			return true;
		}

		private static float HighestGround(Scene scene, Vector3 centre, float radius)
		{
			float highest = Ground(scene, centre).y;
			for (int ring = 1; ring <= 3; ring++)
			{
				for (int i = 0; i < 16; i++)
				{
					float a = i * Mathf.PI / 8f;
					highest = Mathf.Max(highest, Ground(scene, centre + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (radius * ring / 3f)).y);
				}
			}
			return highest;
		}

		/// <summary>The surface under <paramref name="at"/> looked for from <paramref name="ceiling"/> down, so no roof or branch over it is taken.</summary>
		private static Vector3 Ground(Scene scene, Vector3 at, float ceiling)
		{
			return Physics.Raycast(new Vector3(at.x, ceiling, at.z), Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : Ground(scene, at);
		}

		// ── The rig at a lone site ──────────────────────────────

		private static void PlaceAtSite(Scene scene, List<string> notes)
		{
			ScenePointOfInterest site = PickSite(scene);
			Vector3 centre = site != null ? site.transform.position : Vector3.zero;
			float radius = site != null ? Mathf.Max(3f, site.Radius) : 6f;
			notes.Add(site != null
				? $"Stand: {site.Kind} '{site.PointName}' at {centre} (radius {radius:0.#} m)."
				: "No shrine, stone circle, ruins or statue was sited; the stand is at the scene's centre.");

			// The way the character faces and the camera comes from: the best clear one of eight.
			float bestScore = float.MinValue;
			Vector3 bestDir = Vector3.forward, bestStand = centre;
			for (int i = 0; i < 8; i++)
			{
				float a = i * Mathf.PI * 0.25f;
				var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
				Vector3 stand = Ground(scene, centre + dir * Mathf.Clamp(radius * 0.35f, 2f, 6f));
				float score = Score(scene, stand, dir, centre);
				if (score > bestScore)
				{
					bestScore = score;
					bestDir = dir;
					bestStand = stand;
				}
			}

			var rig = new GameObject(RigName);
			SceneManager.MoveGameObjectToScene(rig, scene);

			var spot = new GameObject("Character Spot");
			spot.transform.SetParent(rig.transform, false);
			spot.transform.SetPositionAndRotation(bestStand, Quaternion.LookRotation(bestDir, Vector3.up));
			var head = new GameObject("Look At");
			head.transform.SetParent(spot.transform, false);
			head.transform.localPosition = new Vector3(0f, 1.45f, 0f);

			Vector3 close = Clear(scene, bestStand + bestDir * 4.2f + Vector3.up * 1.65f, 1.2f);
			Vector3 wide = Clear(scene, bestStand + bestDir * 70f + Quaternion.AngleAxis(25f, Vector3.up) * bestDir * 10f + Vector3.up * 24f, 14f);

			var flyIn = new GameObject("Fly-in");
			flyIn.transform.SetParent(rig.transform, false);
			flyIn.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // knots are in world space
			var container = flyIn.AddComponent<SplineContainer>();
			var spline = new Spline();
			Vector3 m1 = Clear(scene, Vector3.Lerp(wide, close, 0.45f) + Vector3.up * 6f, 8f);
			Vector3 m2 = Clear(scene, Vector3.Lerp(wide, close, 0.8f) + Vector3.up * 2f, 3f);
			foreach (Vector3 p in new[] { wide, m1, m2, close })
			{
				spline.Add(new BezierKnot((float3)p), TangentMode.AutoSmooth);
			}
			container.Spline = spline;

			Transform circle = Child(rig.transform, "Circle", wide + bestDir * 40f + Vector3.up * 30f, Quaternion.identity);
			Wire(rig, spot.transform, head.transform, flyIn, container, circle, 40f, notes);

			EditorSceneManager.MarkSceneDirty(scene);
			notes.Add($"Rig: stand {bestStand}, facing {bestDir}, flight in over {wide}, fly-in {spline.GetLength():0} m over 4 knots.");
		}

		private static ScenePointOfInterest PickSite(Scene scene)
		{
			List<ScenePointOfInterest> sites = scene.GetRootGameObjects()
				.SelectMany(g => g.GetComponentsInChildren<ScenePointOfInterest>(true)).ToList();
			foreach (POIType kind in StandKinds)
			{
				ScenePointOfInterest hit = sites.Where(s => s.Kind == kind)
					.OrderBy(s => new Vector2(s.transform.position.x, s.transform.position.z).sqrMagnitude).FirstOrDefault();
				if (hit != null)
				{
					return hit;
				}
			}
			return null;
		}

		/// <summary>How good a stand is: the close camera and the wide view both see the head, on level ground.</summary>
		private static float Score(Scene scene, Vector3 stand, Vector3 dir, Vector3 centre)
		{
			Vector3 head = stand + Vector3.up * 1.45f;
			Vector3 close = stand + dir * 4.2f + Vector3.up * 1.65f;
			Vector3 wide = stand + dir * 70f + Vector3.up * 24f;
			float score = 0f;
			if (!Physics.Linecast(close, head))
			{
				score += 3f;
			}
			if (!Physics.Linecast(wide, head))
			{
				score += 2f;
			}
			// The camera's ground should not climb above the eye: facing downhill opens the view.
			float closeGround = Ground(scene, close).y;
			score -= Mathf.Max(0f, closeGround - stand.y) * 0.5f;
			float wideGround = Ground(scene, wide).y;
			score -= Mathf.Max(0f, wideGround - (stand.y + 10f)) * 0.1f;
			return score;
		}

		/// <summary>The top surface under <paramref name="at"/> (props, then the terrain).</summary>
		private static Vector3 Ground(Scene scene, Vector3 at)
		{
			var top = new Vector3(at.x, at.y + 300f, at.z);
			if (Physics.Raycast(top, Vector3.down, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Ignore))
			{
				return hit.point;
			}
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Terrain t in root.GetComponentsInChildren<Terrain>(true))
				{
					Vector3 o = t.transform.position, s = t.terrainData.size;
					if (at.x >= o.x && at.x <= o.x + s.x && at.z >= o.z && at.z <= o.z + s.z)
					{
						return new Vector3(at.x, o.y + t.SampleHeight(at), at.z);
					}
				}
			}
			return at;
		}

		/// <summary><paramref name="at"/>, raised to at least <paramref name="clearance"/> over the ground.</summary>
		private static Vector3 Clear(Scene scene, Vector3 at, float clearance)
		{
			float floor = Ground(scene, at).y + clearance;
			return at.y < floor ? new Vector3(at.x, floor, at.z) : at;
		}

		private static Component AddClient(GameObject go, string typeName, List<string> notes)
		{
			Type type = Type.GetType($"{typeName}, {ClientAssembly}");
			if (type == null)
			{
				notes.Add($"FAILED: '{typeName}' is not in this editor (a server-subtarget editor cannot build the login backdrop).");
				return null;
			}
			return go.AddComponent(type);
		}

		private static void Set(Component target, string field, UnityEngine.Object value)
		{
			if (target == null)
			{
				return;
			}
			var so = new SerializedObject(target);
			SerializedProperty p = so.FindProperty(field);
			if (p == null)
			{
				throw new InvalidOperationException($"{target.GetType().Name} has no field '{field}'.");
			}
			p.objectReferenceValue = value;
			so.ApplyModifiedPropertiesWithoutUndo();
		}

		private static T FindIn<T>(Scene scene) where T : Component
		{
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				T found = root.GetComponentInChildren<T>(true);
				if (found != null)
				{
					return found;
				}
			}
			return null;
		}

		// ── The boot and the login UI ───────────────────────────

		/// <summary>Loads the backdrop with the login UI: after it in each of the boot's lists, so it is the active scene.</summary>
		private static void BootWithLogin(List<string> notes)
		{
			Scene boot = EditorSceneManager.OpenScene(PostbootScenePath, OpenSceneMode.Single);
			int added = 0;
			foreach (GameObject root in boot.GetRootGameObjects())
			{
				foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
				{
					if (mb == null)
					{
						continue;
					}
					var so = new SerializedObject(mb);
					foreach (string list in new[] { "EditorPostloadScenes", "PostloadScenes", "WebGLPostloadScenes" })
					{
						SerializedProperty scenes = so.FindProperty(list);
						if (scenes == null || !scenes.isArray || !Lists(scenes, "ClientLoginGUI") || Lists(scenes, SceneName))
						{
							continue;
						}
						int at = scenes.arraySize;
						scenes.InsertArrayElementAtIndex(at);
						SerializedProperty entry = scenes.GetArrayElementAtIndex(at);
						entry.FindPropertyRelative("SceneName").stringValue = SceneName;
						entry.FindPropertyRelative("ActivateOnLoad").boolValue = true;
						entry.FindPropertyRelative("LoadSceneMode").enumValueIndex = (int)LoadSceneMode.Additive;
						added++;
					}
					so.ApplyModifiedPropertiesWithoutUndo();
				}
			}
			if (added > 0)
			{
				EditorSceneManager.MarkSceneDirty(boot);
				EditorSceneManager.SaveScene(boot);
			}
			notes.Add(added > 0 ? $"Boot: added '{SceneName}' to {added} postload list(s)." : "Boot: already loads the backdrop.");
		}

		private static bool Lists(SerializedProperty scenes, string sceneName)
		{
			for (int i = 0; i < scenes.arraySize; i++)
			{
				SerializedProperty name = scenes.GetArrayElementAtIndex(i).FindPropertyRelative("SceneName");
				if (name != null && name.stringValue == sceneName)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Removes the old hand-made backdrop (terrain, sun and moon, camera path, props) from the login UI scene.</summary>
		private static void ClearOldBackdrop(List<string> notes)
		{
			Scene gui = EditorSceneManager.OpenScene(LoginGuiScenePath, OpenSceneMode.Single);
			var removed = new List<string>();
			foreach (GameObject root in gui.GetRootGameObjects())
			{
				if (OldBackdropRoots.Contains(root.name))
				{
					removed.Add(root.name);
					UnityEngine.Object.DestroyImmediate(root);
				}
			}
			if (removed.Count > 0)
			{
				EditorSceneManager.MarkSceneDirty(gui);
				EditorSceneManager.SaveScene(gui);
			}
			notes.Add(removed.Count > 0 ? $"Login UI: removed {string.Join(", ", removed)}." : "Login UI: no old backdrop left.");
		}
	}
}
