using System;
using System.Collections.Generic;
using System.IO;
using FishMMO.Server.Implementation.World.SceneServer.AI;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using Nucleus.Integrations.Unity.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace FishMMO.Shared
{
	/// <summary>
	/// Bakes the <see cref="ObjectSpawner"/> components of every world scene into server-only
	/// <see cref="SceneSpawnTable"/> assets.
	/// </summary>
	/// <remarks>
	/// <para>
	/// World scenes are built into one bundle that clients and servers share, so anything left in
	/// a scene reaches every player. Spawners are therefore authoring-only: tagged
	/// <c>EditorOnly</c> (stripped from every build) and copied out here into tables that only the
	/// scene server loads, through the <see cref="SpawnTableCatalogue"/> its
	/// <see cref="SpawnerSystem"/> references.
	/// </para>
	/// <para>
	/// Runs from the FishMMO Dashboard (World → Spawn Tables), whenever a world scene is saved,
	/// and before every addressables build, so a table cannot fall behind its scene in anything
	/// that ships. The tables are generated but checked in, like the world scene details cache.
	/// </para>
	/// </remarks>
	public static class SpawnTableBaker
	{

		/// <summary>
		/// Where the tables and their catalogue are written.
		/// </summary>
		public const string TableFolder = "Assets/Prefabs/Server/SceneServer/SpawnTables";

		/// <summary>
		/// The catalogue the scene server's <see cref="SpawnerSystem"/> references.
		/// </summary>
		public const string CataloguePath = TableFolder + "/SpawnTableCatalogue.asset";

		/// <summary>
		/// Every world scene path the bake covers.
		/// </summary>
		/// <remarks>
		/// The same set the world scene details cache reads: the world scene folder, plus the local
		/// scene folder when the editor preference enables it.
		/// </remarks>
		public static List<string> FindWorldScenePaths() => FishMMO.Shared.WorldDesign.WorldScenePaths.FindAll();

		/// <summary>
		/// True when <paramref name="scenePath"/> is a world scene the bake covers.
		/// </summary>
		public static bool IsWorldScenePath(string scenePath)
		{
			if (string.IsNullOrEmpty(scenePath))
			{
				return false;
			}
			string normalized = scenePath.Replace('\\', '/');
			bool inWorldFolder = normalized.StartsWith(Constants.Configuration.WorldScenePath.TrimEnd('/') + "/", StringComparison.Ordinal) ||
				(EditorPrefs.GetBool("FishMMOEnableLocalDirectory") &&
				 normalized.StartsWith(Constants.Configuration.LocalScenePath.TrimEnd('/') + "/", StringComparison.Ordinal));
			return inWorldFolder && !FishMMO.Shared.WorldDesign.ClientBackdropScenes.IsBackdropScene(normalized);
		}

		/// <summary>
		/// Bakes every world scene, opening each one that is not already open.
		/// </summary>
		/// <param name="problems">Receives one line per problem found.</param>
		/// <param name="blocking">Receives the problems that would ship spawner data to clients; may be null.</param>
		/// <returns>The total number of spawners baked.</returns>
		public static int BakeAll(List<string> problems, List<string> blocking = null)
		{
			int total = 0;
			List<string> bakedScenes = new List<string>();

			foreach (string path in FindWorldScenePaths())
			{
				Scene scene = SceneManager.GetSceneByPath(path);
				bool opened = false;
				if (!scene.IsValid() || !scene.isLoaded)
				{
					scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
					opened = true;
				}

				try
				{
					SceneSpawnTable table = BakeScene(scene, problems, blocking);
					if (table != null)
					{
						total += table.Spawners.Count;
					}
					bakedScenes.Add(scene.name);
				}
				finally
				{
					if (opened)
					{
						EditorSceneManager.CloseScene(scene, true);
					}
				}
			}

			PruneCatalogue(bakedScenes);
			AssetDatabase.SaveAssets();
			return total;
		}

		/// <summary>
		/// <c>-executeMethod FishMMO.Shared.SpawnTableBaker.BakeFromCommandLine</c>: opens the world scene at
		/// <c>FISHMMO_BAKE_SCENE</c> (a project path), bakes its table and saves the assets, without saving the scene.
		/// Exits 0 on a clean bake in batch mode.
		/// </summary>
		public static void BakeFromCommandLine()
		{
			int code = 1;
			try
			{
				string path = Environment.GetEnvironmentVariable("FISHMMO_BAKE_SCENE");
				Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
				var problems = new List<string>();
				SceneSpawnTable table = BakeScene(scene, problems);
				AssetDatabase.SaveAssets();
				foreach (string problem in problems)
				{
					Debug.LogWarning("[SpawnTableBaker] " + problem);
				}
				Debug.Log($"[SpawnTableBaker] '{path}': {(table != null ? table.Spawners.Count + " spawner(s)" : "no spawners")}, {problems.Count} problem(s).");
				code = 0;
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(code);
			}
		}

		/// <summary>
		/// Bakes one open scene. A scene with no spawners loses its table.
		/// </summary>
		/// <param name="scene">An open world scene.</param>
		/// <param name="problems">Receives one line per problem found; may be null.</param>
		/// <param name="blocking">Receives the problems that would ship spawner data to clients; may be null.</param>
		/// <returns>The table, or null when the scene has no spawners.</returns>
		public static SceneSpawnTable BakeScene(Scene scene, List<string> problems, List<string> blocking = null)
		{
			List<ObjectSpawner> spawners = CollectSpawners(scene);
			string tablePath = TablePathFor(scene.name);
			SceneSpawnTable table = AssetDatabase.LoadAssetAtPath<SceneSpawnTable>(tablePath);

			if (spawners.Count == 0)
			{
				if (table != null)
				{
					RemoveFromCatalogue(table);
					AssetDatabase.DeleteAsset(tablePath);
				}
				return null;
			}

			Dictionary<ObjectSpawner, int> indices = new Dictionary<ObjectSpawner, int>(spawners.Count);
			for (int i = 0; i < spawners.Count; ++i)
			{
				indices[spawners[i]] = i;
			}
			int ResolveIndex(ObjectSpawner spawner) => spawner != null && indices.TryGetValue(spawner, out int index) ? index : -1;

			List<SpawnerDefinition> definitions = new List<SpawnerDefinition>(spawners.Count);
			for (int i = 0; i < spawners.Count; ++i)
			{
				ObjectSpawner spawner = spawners[i];
				Validate(scene, spawner, problems, blocking);
				definitions.Add(ToDefinition(spawner, ResolveIndex));
			}

			// A dungeon instance holds at most SceneSpawnTable.DungeonSlotCap NPC slots; more fails the bake.
			int slots = SceneSpawnTable.CountSlots(definitions);
			if (SceneSpawnTable.ExceedsDungeonCap(IsDungeonScene(scene.name), slots))
			{
				Report(problems, blocking,
					$"{scene.name} is a dungeon whose spawners hold {slots} NPC slots; a dungeon instance holds at most {SceneSpawnTable.DungeonSlotCap}. Lower the spawners' Max Spawn Count.");
			}

			if (table == null)
			{
				EnsureFolder(TableFolder);
				table = ScriptableObject.CreateInstance<SceneSpawnTable>();
				table.name = Path.GetFileNameWithoutExtension(tablePath);
				AssetDatabase.CreateAsset(table, tablePath);
			}

			Write(table, scene.name, scene.path, definitions);
			table.SceneNetworkObjects = CountSceneNetworkObjects(scene);

			// Every bake, not only on creation: a table that predates the rule is fixed by the next build.
			ServerAddressables.Register(tablePath);
			AddToCatalogue(table);
			AssetDatabase.SaveAssetIfDirty(table);
			return table;
		}

		/// <summary>
		/// The network objects a scene server holds for this scene once it loads: every <see cref="NetworkSystemObject"/> placed in
		/// it, nested ones included, except under an <c>EditorOnly</c> object (stripped from builds).
		/// </summary>
		/// <param name="scene">An open world scene.</param>
		/// <returns>The count.</returns>
		public static int CountSceneNetworkObjects(Scene scene)
		{
			int count = 0;
			List<NetworkSystemObject> found = new List<NetworkSystemObject>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				found.Clear();
				root.GetComponentsInChildren(true, found);
				for (int i = 0; i < found.Count; ++i)
				{
					if (found[i] != null && !UnderEditorOnly(found[i].transform))
					{
						count++;
					}
				}
			}
			return count;
		}

		private static bool UnderEditorOnly(Transform transform)
		{
			for (Transform t = transform; t != null; t = t.parent)
			{
				if (t.CompareTag("EditorOnly"))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// Copies one authoring spawner into a definition, detached from the scene.
		/// </summary>
		/// <param name="spawner">The authoring component.</param>
		/// <param name="resolveSpawnerIndex">Maps a sibling spawner to its table index.</param>
		/// <returns>The definition.</returns>
		public static SpawnerDefinition ToDefinition(ObjectSpawner spawner, Func<ObjectSpawner, int> resolveSpawnerIndex)
		{
			Transform transform = spawner.transform;
			SpawnerDefinition definition = new SpawnerDefinition
			{
				Name = spawner.gameObject.name,
				Position = transform.position,
				Rotation = transform.rotation,
				InitialRespawnTime = spawner.InitialRespawnTime,
				InitialSpawnCount = spawner.InitialSpawnCount,
				MaxSpawnCount = spawner.MaxSpawnCount,
				UniqueSpawnables = spawner.UniqueSpawnables,
				SpawnType = spawner.SpawnType,
				PrewarmPool = spawner.PrewarmPool,
				PrewarmHeadroom = spawner.PrewarmHeadroom,
				RandomRespawnTime = spawner.RandomRespawnTime,
				RespawnCheckIntervalMinimum = spawner.RespawnCheckIntervalMinimum,
				RespawnCheckIntervalMaximum = spawner.RespawnCheckIntervalMaximum,
				RandomSpawnPosition = spawner.RandomSpawnPosition,
				SphereRadius = spawner.SphereRadius,
				BoundingBoxSize = spawner.BoundingBoxSize,
				// A copy, like everything else here: the table must not change when the scene does.
				Pack = spawner.Pack != null ? spawner.Pack.Clone() : new NPCPackSettings(),
				KeepOutCircles = spawner.KeepOutCircles != null ? new List<Vector3>(spawner.KeepOutCircles) : new List<Vector3>(),
				Parking = spawner.Parking,
				Ward = CopyWard(spawner.Ward),
				PatrolRoute = spawner.PatrolRoute != null ? new List<Vector3>(spawner.PatrolRoute) : new List<Vector3>(),
			};

			/* Copies, never the scene's own instances. A [SerializeReference] object cannot be
			 * shared between two UnityEngine.Objects, and the table must not change when the scene
			 * is edited afterwards. Empty entries are kept so indices match the authored list. */
			definition.Spawnables = new List<SpawnableSettings>();
			if (spawner.Spawnables != null)
			{
				for (int i = 0; i < spawner.Spawnables.Count; ++i)
				{
					SpawnableSettings copy = CloneManaged(spawner.Spawnables[i]);
					// Computes YOffset from the prefab's collider and drops an unspawnable prefab.
					copy?.OnValidate();
					definition.Spawnables.Add(copy);
				}
			}

			definition.OrConditions = CloneConditions(spawner.OrConditions, resolveSpawnerIndex);
			definition.TrueConditions = CloneConditions(spawner.TrueConditions, resolveSpawnerIndex);
			return definition;
		}

		/// <summary>
		/// Puts a bake's definitions into its table asset, in place and in two saves. The first, emptied, drops the
		/// previous bake's objects and the ids they hold from the table's registry, so the new objects take ids 1, 2, 3…
		/// and an unchanged scene rewrites the table byte for byte (without stable ids every build left every table
		/// modified with nothing but new random rids).
		/// </summary>
		/// <remarks>
		/// It used to be staged on a fresh instance and copied over with CopySerialized, whose read of managed references
		/// into the table (ManagedReferencesTransferState.PerformFixups) crashed the editor natively at random, at the end
		/// of scene cuts and on a lone bake alike. Here Unity only ever writes the table.
		/// </remarks>
		/// <param name="table">A table saved as an asset: the registry is only rebuilt when the asset is written.</param>
		/// <returns>False if Unity refused an id; the table then falls back to random ids.</returns>
		public static bool Write(SceneSpawnTable table, string sceneName, string scenePath, List<SpawnerDefinition> definitions)
		{
			table.SceneName = sceneName;
			table.ScenePath = scenePath;
			table.Spawners = new List<SpawnerDefinition>();
			EditorUtility.SetDirty(table);
			AssetDatabase.SaveAssetIfDirty(table);
			table.Spawners = definitions;
			bool stable = AssignStableReferenceIds(table);
			EditorUtility.SetDirty(table);
			return stable;
		}

		/// <summary>
		/// Numbers a table's <c>[SerializeReference]</c> objects 1, 2, 3… in table order, so the
		/// same content always serializes to the same text.
		/// </summary>
		/// <param name="table">A table whose objects have not been serialized yet.</param>
		/// <returns>False if Unity refused an id; that table falls back to random ids.</returns>
		public static bool AssignStableReferenceIds(SceneSpawnTable table)
		{
			long next = 1;
			bool all = true;

			void Assign<T>(List<T> list) where T : class
			{
				if (list == null)
				{
					return;
				}
				for (int i = 0; i < list.Count; ++i)
				{
					if (list[i] != null)
					{
						all &= ManagedReferenceUtility.SetManagedReferenceIdForObject(table, list[i], next++);
					}
				}
			}

			if (table.Spawners != null)
			{
				for (int i = 0; i < table.Spawners.Count; ++i)
				{
					SpawnerDefinition definition = table.Spawners[i];
					if (definition == null)
					{
						continue;
					}
					Assign(definition.Spawnables);
					Assign(definition.OrConditions);
					Assign(definition.TrueConditions);
				}
			}

			if (!all)
			{
				Debug.LogWarning($"[SpawnTableBaker] {table.name}: could not assign stable reference ids; the table will diff on every bake.");
			}
			return all;
		}

		/// <summary>
		/// The spawners of one scene, in hierarchy order — the order the table keeps.
		/// </summary>
		public static List<ObjectSpawner> CollectSpawners(Scene scene)
		{
			List<ObjectSpawner> spawners = new List<ObjectSpawner>();
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return spawners;
			}

			GameObject[] roots = scene.GetRootGameObjects();
			for (int i = 0; i < roots.Length; ++i)
			{
				spawners.AddRange(roots[i].GetComponentsInChildren<ObjectSpawner>(true));
			}
			return spawners;
		}

		/// <summary>
		/// The spawners of an open scene that would reach a build.
		/// </summary>
		/// <remarks>
		/// A spawner not tagged <c>EditorOnly</c> — or still carrying a <see cref="NetworkSystemObject"/>,
		/// a scene network object held for nothing — ships its configuration to every client. The build
		/// refuses to run while any exist.
		/// </remarks>
		public static void Validate(Scene scene, ObjectSpawner spawner, List<string> problems, List<string> blocking = null)
		{
			if (spawner == null)
			{
				return;
			}

			string where = $"{scene.name}/{spawner.gameObject.name}";
			if (!spawner.CompareTag(ObjectSpawner.EditorOnlyTag))
			{
				Report(problems, blocking, $"{where} is not tagged {ObjectSpawner.EditorOnlyTag}; it would ship to clients. Run FishMMO Dashboard → World → Spawn Tables → Migrate Scene Spawners.");
			}
			if (spawner.GetComponent<NetworkSystemObject>() != null)
			{
				Report(problems, blocking, $"{where} still has a NetworkSystemObject; spawners are not networked any more. Run FishMMO Dashboard → World → Spawn Tables → Migrate Scene Spawners.");
			}
			// A perimeter patrol with no loop has nowhere to ride (the cut never writes one; a hand edit can).
			if (spawner.Ward != null && spawner.Ward.Enabled && spawner.Ward.Duty == NPCWardDuty.Patrol && (spawner.PatrolRoute == null || spawner.PatrolRoute.Count < 2))
			{
				problems?.Add($"{where} is a ward's patrol but has no patrol route (fewer than two points).");
			}
			if (spawner.Spawnables == null || spawner.Spawnables.Count == 0)
			{
				problems?.Add($"{where} has nothing to spawn.");
				return;
			}
			for (int i = 0; i < spawner.Spawnables.Count; ++i)
			{
				SpawnableSettings settings = spawner.Spawnables[i];
				if (settings == null)
				{
					problems?.Add($"{where} has an empty spawnable entry at {i}; it is skipped at runtime.");
				}
				else if (settings.NetworkObject == null)
				{
					problems?.Add($"{where} has a spawnable entry at {i} with no prefab; it is skipped at runtime.");
				}
			}
		}

		/// <summary>True when a dungeon template names <paramref name="sceneName"/> as its scene.</summary>
		public static bool IsDungeonScene(string sceneName)
		{
			if (string.IsNullOrEmpty(sceneName))
			{
				return false;
			}
			foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(DungeonTemplate)))
			{
				DungeonTemplate template = AssetDatabase.LoadAssetAtPath<DungeonTemplate>(AssetDatabase.GUIDToAssetPath(guid));
				if (template != null && template.DungeonSceneName == sceneName)
				{
					return true;
				}
			}
			return false;
		}

		private static void Report(List<string> problems, List<string> blocking, string line)
		{
			problems?.Add(line);
			blocking?.Add(line);
		}

		/// <summary>
		/// The table asset path for a scene.
		/// </summary>
		public static string TablePathFor(string sceneName)
		{
			return $"{TableFolder}/{sceneName}.asset";
		}

		/// <summary>
		/// The project's spawn table catalogue, created at <see cref="CataloguePath"/> when missing.
		/// </summary>
		public static SpawnTableCatalogue GetOrCreateCatalogue()
		{
			SpawnTableCatalogue catalogue = AssetDatabase.LoadAssetAtPath<SpawnTableCatalogue>(CataloguePath);
			if (catalogue == null)
			{
				EnsureFolder(TableFolder);
				catalogue = ScriptableObject.CreateInstance<SpawnTableCatalogue>();
				AssetDatabase.CreateAsset(catalogue, CataloguePath);
			}
			ServerAddressables.Register(CataloguePath);
			return catalogue;
		}

		private static void AddToCatalogue(SceneSpawnTable table)
		{
			SpawnTableCatalogue catalogue = GetOrCreateCatalogue();
			if (!catalogue.Tables.Contains(table))
			{
				catalogue.Tables.Add(table);
			}
			SortAndSave(catalogue);
		}

		private static void RemoveFromCatalogue(SceneSpawnTable table)
		{
			SpawnTableCatalogue catalogue = AssetDatabase.LoadAssetAtPath<SpawnTableCatalogue>(CataloguePath);
			if (catalogue != null && catalogue.Tables.Remove(table))
			{
				SortAndSave(catalogue);
			}
		}

		/// <summary>
		/// Drops tables for scenes that no longer exist or were not part of this bake.
		/// </summary>
		private static void PruneCatalogue(List<string> bakedScenes)
		{
			SpawnTableCatalogue catalogue = AssetDatabase.LoadAssetAtPath<SpawnTableCatalogue>(CataloguePath);
			if (catalogue == null)
			{
				return;
			}

			for (int i = catalogue.Tables.Count - 1; i >= 0; --i)
			{
				SceneSpawnTable table = catalogue.Tables[i];
				if (table == null)
				{
					catalogue.Tables.RemoveAt(i);
					continue;
				}
				if (!bakedScenes.Contains(table.SceneName))
				{
					catalogue.Tables.RemoveAt(i);
					AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(table));
				}
			}
			SortAndSave(catalogue);
		}

		private static void SortAndSave(SpawnTableCatalogue catalogue)
		{
			catalogue.Tables.Sort((a, b) => string.CompareOrdinal(a != null ? a.SceneName : string.Empty, b != null ? b.SceneName : string.Empty));
			catalogue.Invalidate();
			EditorUtility.SetDirty(catalogue);
			AssetDatabase.SaveAssetIfDirty(catalogue);
		}

		/// <summary>
		/// A copy of a spawner's ward (the settlement its NPCs belong to): the table must not change when the scene does. A
		/// spawner with none bakes a disabled one, so its NPCs run as they always did.
		/// </summary>
		public static NPCWardSettings CopyWard(NPCWardSettings ward)
		{
			if (ward == null)
			{
				return new NPCWardSettings();
			}
			return new NPCWardSettings
			{
				Enabled = ward.Enabled,
				WardId = ward.WardId,
				WardName = ward.WardName,
				Centre = ward.Centre,
				Radius = ward.Radius,
				Duty = ward.Duty,
			};
		}

		private static List<RespawnCondition> CloneConditions(List<RespawnCondition> source, Func<ObjectSpawner, int> resolveSpawnerIndex)
		{
			List<RespawnCondition> copies = new List<RespawnCondition>();
			if (source == null)
			{
				return copies;
			}
			for (int i = 0; i < source.Count; ++i)
			{
				RespawnCondition copy = CloneManaged(source[i]);
				if (copy == null)
				{
					continue;
				}
				copy.Bake(source[i], resolveSpawnerIndex);
				copies.Add(copy);
			}
			return copies;
		}

		/// <summary>
		/// Deep-copies a plain serialized object, keeping its concrete type and its asset references.
		/// </summary>
		private static T CloneManaged<T>(T source) where T : class
		{
			if (source == null)
			{
				return null;
			}
			T copy = (T)Activator.CreateInstance(source.GetType());
			EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), copy);
			return copy;
		}

		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
		}
	}

	/// <summary>
	/// Re-bakes a world scene's spawn table every time the scene is saved.
	/// </summary>
	[InitializeOnLoad]
	internal static class SpawnTableBakeOnSave
	{
		static SpawnTableBakeOnSave()
		{
			EditorSceneManager.sceneSaved += OnSceneSaved;
		}

		private static void OnSceneSaved(Scene scene)
		{
			if (!SpawnTableBaker.IsWorldScenePath(scene.path))
			{
				return;
			}

			try
			{
				List<string> problems = new List<string>();
				SpawnTableBaker.BakeScene(scene, problems);
				for (int i = 0; i < problems.Count; ++i)
				{
					Debug.LogWarning("[SpawnTableBaker] " + problems[i]);
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"[SpawnTableBaker] Could not bake the spawn table for '{scene.path}': {ex}");
			}
		}
	}
}
