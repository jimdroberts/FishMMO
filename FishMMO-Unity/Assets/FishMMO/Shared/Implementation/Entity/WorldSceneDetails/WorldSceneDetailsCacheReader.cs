using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Logging;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// ScriptableObject responsible for reading and rebuilding world scene details from Unity scenes.
	/// Scans all configured world scenes, extracts spawn positions, boundaries, teleporters, and validates destinations against the TeleporterCache.
	/// </summary>
	[CreateAssetMenu(fileName = "FishMMO World Scene Details Reader", menuName = "FishMMO/World Scene Details Reader")]
	public class WorldSceneDetailsCacheReader : ScriptableObject
	{
		/// <summary>
		/// Reference to the TeleporterCache used to validate teleporter destination connections during rebuild.
		/// </summary>
		public TeleporterCache TeleporterCache;

		/// <summary>
		/// Scans all world scenes and rebuilds the provided scene details dictionary.
		/// Extracts spawn positions, boundaries, and teleporters from each scene.
		/// Teleporter destinations are validated against the TeleporterCache; missing destinations produce errors.
		/// </summary>
		/// <param name="worldSceneDetailsDictionary">Reference to the dictionary to populate with scene details.</param>
		/// <returns>True if the rebuild process completes; otherwise, false.</returns>
		public virtual bool Rebuild(ref WorldSceneDetailsDictionary worldSceneDetailsDictionary)
		{
#if UNITY_EDITOR
			// Unity only uses forward slash for paths; normalize for consistency.
			string worldScenePath = Constants.Configuration.WorldScenePath.Replace(@"\", @"/");

			Log.Debug("WorldSceneDetailsCacheReader", "Rebuilding");

			// Clear and reinitialize the dictionary to ensure a fresh rebuild.
			worldSceneDetailsDictionary.Clear();
			worldSceneDetailsDictionary = new WorldSceneDetailsDictionary();

			// Get the initial scene so we can return to it after scanning.
			Scene initialScene = EditorSceneManager.GetActiveScene();
			string initialScenePath = initialScene.path;
			if (initialScene.path.Contains(worldScenePath))
			{
				// Load any other scene besides a world scene to avoid issues with additive loading.
				foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
				{
					if (!scene.path.Contains(worldScenePath))
					{
						Scene tmp = EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Additive);
						EditorSceneManager.CloseScene(initialScene, true);
						initialScene = tmp;
						break;
					}
				}
			}

			// Gather all world scene paths.
			HashSet<string> worldScenes = DirectoryExtensions.GetAllFiles(Constants.Configuration.WorldScenePath, ".unity");

			// Optionally include local scenes if enabled in editor preferences.
			if (EditorPrefs.GetBool("FishMMOEnableLocalDirectory"))
			{
				HashSet<string> localScenes = DirectoryExtensions.GetAllFiles(Constants.Configuration.LocalScenePath, ".unity");
				worldScenes.UnionWith(localScenes);
			}

			/* Which file claimed each scene name.
			 *
			 * The cache is keyed by scene NAME, not by path, and so is the world atlas — a scene's
			 * atlas entry finds it by name, and a character's location names a scene. Now that
			 * world scenes live in per-world subdirectories, two worlds can each hold a "Coast",
			 * and the loser used to be skipped without a word: no cache entry, no boundaries, no
			 * spawn points, and nothing anywhere saying why. */
			var claimedBy = new Dictionary<string, string>();

			// Scan each world scene for relevant objects and configuration.
			foreach (string scenePath in worldScenes)
			{
				// Load the scene additively for scanning.
				Scene currentScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
				if (worldSceneDetailsDictionary.ContainsKey(currentScene.name))
				{
					Log.Error("WorldSceneDetailsCacheReader",
						$"Two world scenes are both called '{currentScene.name}': '{claimedBy[currentScene.name]}' and '{scenePath}'. " +
						"Scene names must be unique across every world folder, because the details cache, the world atlas and a character's " +
						$"location all identify a scene by name. '{scenePath}' was skipped; rename one of them.");
					EditorSceneManager.CloseScene(currentScene, true);
					continue;
				}
				if (currentScene.IsValid())
				{
					// A backdrop only the client draws (the login screen's world) is no place to host or send anyone.
					WorldSceneSettings backdropCheck = GameObject.FindAnyObjectByType<WorldSceneSettings>();
					if (backdropCheck != null && backdropCheck.ClientBackdrop)
					{
						Log.Debug("WorldSceneDetailsCacheReader", $"{currentScene.name} is a client backdrop; not a world scene for the cache.");
						EditorSceneManager.CloseScene(currentScene, true);
						continue;
					}
					claimedBy[currentScene.name] = scenePath;
					Log.Debug("WorldSceneDetailsCacheReader", $"Scene Loaded[{currentScene.name}]");

					// Ensure the scene has a boundary for safety.
					IBoundary boundary = GameObject.FindAnyObjectByType<IBoundary>();
					if (boundary == null)
					{
						Log.Error("WorldSceneDetailsCacheReader", $"{currentScene.name} has no IBoundary. Boundaries are required for safety purposes. Try adding a SceneBoundary!");
						// Left open, its objects would be read into every scene after it.
						EditorSceneManager.CloseScene(currentScene, true);
						continue;
					}

					// Add the scene to our world scenes list.
					WorldSceneDetails sceneDetails = new WorldSceneDetails();
					worldSceneDetailsDictionary.Add(currentScene.name, sceneDetails);

					// Search for scene settings.
					WorldSceneSettings worldSceneSettings = GameObject.FindAnyObjectByType<WorldSceneSettings>();
					if (worldSceneSettings != null)
					{
						/* Clamped on read, not trusted. The Range attribute only constrains the
						 * inspector — a value edited into the scene YAML by hand, or authored
						 * before the cap existed, arrives here unchecked. Clamping at the point
						 * the cache is built means every consumer downstream sees a legal number. */
						sceneDetails.MaxClients = Mathf.Clamp(
							worldSceneSettings.MaxClients, 1, WorldSceneSettings.MaximumClientsPerScene);

						if (worldSceneSettings.MaxClients != sceneDetails.MaxClients)
						{
							Log.Warning("WorldSceneDetailsCacheReader",
								$"{currentScene.name} declares MaxClients={worldSceneSettings.MaxClients}, " +
								$"outside [1, {WorldSceneSettings.MaximumClientsPerScene}]. Using {sceneDetails.MaxClients}.");
						}
						/* A hand-assigned definition on the component wins (two scenes sharing one map).
						 * Otherwise, during a client build, the definition baked for this scene: the
						 * build tool bakes what is missing, rebuilds this cache, builds, and rebuilds the
						 * cache again without it. The maps stay on disk, but they are gitignored, so
						 * outside a client build this is null and the world map falls back to a plain
						 * background. */
						sceneDetails.MapDefinition = worldSceneSettings.MapDefinition != null
							? worldSceneSettings.MapDefinition
							: WorldMapDefinition.ReferenceBakedMaps
								? AssetDatabase.LoadAssetAtPath<WorldMapDefinition>(WorldMapDefinition.BakedAssetPath(currentScene.name))
								: null;

						/* A baked definition outlives the bake that copied the loading image into it, and
						 * a build skips a map that is already baked: take the scene's current image. */
						if (worldSceneSettings.MapDefinition == null && sceneDetails.MapDefinition != null
							&& worldSceneSettings.SceneTransitionImage != null)
						{
							sceneDetails.MapDefinition.SceneTransitionImage = worldSceneSettings.SceneTransitionImage;
						}

						/* The component is where the loading image is authored; the bake copies it
						 * into the definition. Preferring the definition keeps a hand-made shared
						 * definition authoritative, and the component covers the un-baked case. */
						sceneDetails.SceneTransitionImage =
							sceneDetails.MapDefinition != null && sceneDetails.MapDefinition.SceneTransitionImage != null
								? sceneDetails.MapDefinition.SceneTransitionImage
								: worldSceneSettings.SceneTransitionImage;
					}

					// Harvest the scene's authored map content into its definition.
					RebuildMapDefinition(sceneDetails.MapDefinition, currentScene);

					// Search for initial spawn positions.
					CharacterInitialSpawnPosition[] characterSpawnPositions = GameObject.FindObjectsByType<CharacterInitialSpawnPosition>();
					foreach (CharacterInitialSpawnPosition obj in characterSpawnPositions)
					{
						Log.Debug("WorldSceneDetailsCacheReader", $"Found new Initial Spawn Position[{obj.name} Pos:{obj.transform.position} Rot:{obj.transform.rotation}]");

						sceneDetails.InitialSpawnPositions.Add(obj.name, new CharacterInitialSpawnPositionDetails()
						{
							SpawnerName = obj.name,
							SceneName = currentScene.name,
							Position = obj.transform.position,
							Rotation = obj.transform.rotation,
							AllowedRaces = obj.AllowedRaces,
						});
					}

					// Search for respawn positions.
					CharacterRespawnPosition[] respawnPositions = GameObject.FindObjectsByType<CharacterRespawnPosition>();
					foreach (CharacterRespawnPosition obj in respawnPositions)
					{
						Log.Debug("WorldSceneDetailsCacheReader", $"Found new Respawn Position[{obj.name} {obj.transform}]");

						sceneDetails.RespawnPositions.Add(obj.name, new CharacterRespawnPositionDetails()
						{
							Position = obj.transform.position,
							Rotation = obj.transform.rotation,
						});
					}

					// Search for world boundaries.
					IBoundary[] sceneBoundaries = GameObject.FindObjectsByType<IBoundary>();
					foreach (IBoundary obj in sceneBoundaries)
					{
						Log.Debug($"WorldSceneDetailsCacheReader", $"Found new Boundary[Name: {obj.name}, Center: {obj.GetBoundaryOffset()}, Size: {obj.GetBoundarySize()}]");

						sceneDetails.Boundaries.Add(obj.name, new SceneBoundaryDetails()
						{
							BoundaryOrigin = obj.GetBoundaryOffset(),
							BoundarySize = obj.GetBoundarySize()
						});
					}

					// Search for scene teleporters and validate against TeleporterCache.
					SceneTeleporter[] teleports = GameObject.FindObjectsByType<SceneTeleporter>();
					foreach (SceneTeleporter obj in teleports)
					{
						// The same spelling the runtime sends — see TeleporterKey.
						obj.name = TeleporterKey.Normalize(obj.name);

						if (sceneDetails.Teleporters.ContainsKey(obj.name))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"Duplicate teleporter name '{obj.name}' in scene '{currentScene.name}'. Teleporter names must be unique within a scene. Skipping duplicate.");
							continue;
						}

						if (string.IsNullOrEmpty(obj.DestinationID))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"SceneTeleporter '{obj.name}' in scene '{currentScene.name}' has no DestinationID assigned. Select a destination in the inspector.");
							continue;
						}

						if (TeleporterCache == null || !TeleporterCache.Destinations.TryGetValue(obj.DestinationID, out TeleporterCacheEntry destinationEntry))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"SceneTeleporter '{obj.name}' in scene '{currentScene.name}' references DestinationID '{obj.DestinationID}' which does not exist in the TeleporterCache. The destination may have been removed. Rebuild the TeleporterCache.");
							continue;
						}

						Log.Debug("WorldSceneDetailsCacheReader", $"Found SceneTeleporter[{obj.name}] -> Destination[{destinationEntry.DisplayName} in {destinationEntry.SceneName}]");

						SceneTeleporterDetails newDetails = new SceneTeleporterDetails()
						{
							From = obj.name,
							ToScene = destinationEntry.SceneName,
							ToPosition = destinationEntry.Position,
							ToRotation = destinationEntry.Rotation,
						};

						sceneDetails.Teleporters.Add(obj.name, newDetails);
					}

					// Harvest waypoints. The index is the bit a character's unlock record stores, so a
					// duplicate is not a cosmetic slip: discovering one would unlock the other.
					Waypoint[] waypoints = GameObject.FindObjectsByType<Waypoint>();
					foreach (Waypoint obj in waypoints)
					{
						if (!WaypointUnlockMask.IsValidIndex(obj.WaypointIndex))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"Waypoint '{obj.name}' in scene '{currentScene.name}' has index {obj.WaypointIndex}, outside [0, {WaypointUnlockMask.MaxIndex}]. Skipping it.");
							continue;
						}

						if (sceneDetails.Waypoints.TryGetValue(obj.WaypointIndex, out SceneWaypointDetails existing))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"Duplicate waypoint index {obj.WaypointIndex} in scene '{currentScene.name}': '{existing.Name}' and '{obj.name}'. Waypoint indices must be unique within a scene. Skipping '{obj.name}'.");
							continue;
						}

						Log.Debug("WorldSceneDetailsCacheReader", $"Found Waypoint[{obj.WaypointIndex}: {obj.ResolvedName}] at {obj.transform.position}");
						sceneDetails.Waypoints.Add(obj.WaypointIndex, obj.ToDetails());
					}

					// Harvest the housing plots, so a character can be sent home from a server without this scene.
					foreach (ScenePlotDetails plot in HarvestPlots(currentScene))
					{
						if (sceneDetails.Plots.ContainsKey(plot.Key))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"Duplicate housing plot key '{plot.Key}' in scene '{currentScene.name}'. Plot keys must be unique within a scene. Skipping duplicate.");
							continue;
						}
						sceneDetails.Plots.Add(plot.Key, plot);
					}
					Log.Debug("WorldSceneDetailsCacheReader", $"Found {sceneDetails.Plots.Count} housing plot(s) in [{currentScene.name}]");

					// Harvest points of interest into the details, whether or not a map is baked; see
					// WorldSceneDetails.PointsOfInterest.
					sceneDetails.PointsOfInterest = HarvestPointsOfInterest(currentScene);
					Log.Debug("WorldSceneDetailsCacheReader", $"Found {sceneDetails.PointsOfInterest.Count} point(s) of interest in [{currentScene.name}]");

					// Search for interactable teleporters and validate against TeleporterCache.
					Teleporter[] interactableTeleporters = GameObject.FindObjectsByType<Teleporter>();
					foreach (Teleporter obj in interactableTeleporters)
					{
						// The same spelling the runtime sends — see TeleporterKey.
						obj.name = TeleporterKey.Normalize(obj.name);

						if (sceneDetails.Teleporters.ContainsKey(obj.name))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"Duplicate teleporter name '{obj.name}' in scene '{currentScene.name}'. Teleporter names must be unique within a scene. Skipping duplicate.");
							continue;
						}

						if (string.IsNullOrEmpty(obj.DestinationID))
						{
							// Interactable teleporters with a direct Target don't need a DestinationID.
							if (obj.Target != null)
							{
								Log.Debug("WorldSceneDetailsCacheReader", $"Teleporter '{obj.name}' in scene '{currentScene.name}' uses a direct Target. Skipping destination validation.");
								continue;
							}

							Log.Error("WorldSceneDetailsCacheReader", $"Teleporter '{obj.name}' in scene '{currentScene.name}' has no DestinationID and no Target assigned. Select a destination in the inspector or assign a Target.");
							continue;
						}

						if (TeleporterCache == null || !TeleporterCache.Destinations.TryGetValue(obj.DestinationID, out TeleporterCacheEntry destinationEntry))
						{
							Log.Error("WorldSceneDetailsCacheReader", $"Teleporter '{obj.name}' in scene '{currentScene.name}' references DestinationID '{obj.DestinationID}' which does not exist in the TeleporterCache. The destination may have been removed. Rebuild the TeleporterCache.");
							continue;
						}

						Log.Debug("WorldSceneDetailsCacheReader", $"Found Teleporter[{obj.name}] -> Destination[{destinationEntry.DisplayName} in {destinationEntry.SceneName}]");

						SceneTeleporterDetails newDetails = new SceneTeleporterDetails()
						{
							From = obj.name,
							ToScene = destinationEntry.SceneName,
							ToPosition = destinationEntry.Position,
							ToRotation = destinationEntry.Rotation,
						};

						sceneDetails.Teleporters.Add(obj.name, newDetails);
					}
				}

				/* Anything else that wants to look at every world scene gets it here, while it is
				 * open, rather than opening all seven again. Read-only: the close below discards
				 * whatever a listener changed. */
				WorldSceneScan.Report(currentScene);

				// Unload the scene after scanning.
				Log.Debug("WorldSceneDetailsCacheReader", $"Scene Unloaded[{currentScene.name}]");
				EditorSceneManager.CloseScene(currentScene, true);
			}

			// Restore the initial scene if it was changed during scanning.
			if (!initialScene.path.Equals(initialScenePath))
			{
				Scene nonWorldScene = EditorSceneManager.OpenScene(initialScenePath, OpenSceneMode.Additive);
				EditorSceneManager.CloseScene(initialScene, true);
			}

			Log.Debug("WorldSceneDetailsCacheReader", "Rebuild Complete");
#endif
			return true;
		}

		/// <summary>
		/// Every point of interest in one scene, as the map draws it: each active generated
		/// <see cref="ScenePointOfInterest"/> and each active hand-placed <see cref="MapPointOfInterest"/>.
		/// </summary>
		/// <param name="scene">The scene to read. Only its own objects are read, never another loaded scene's.</param>
		/// <returns>The details, sorted by type, name and position; never null.</returns>
		/// <remarks>
		/// Read from the scene's roots rather than with <c>FindObjectsByType</c>, which spans every loaded
		/// scene: the rebuild opens scenes additively, and a POI must never be harvested into a neighbour.
		/// Sorted because component order in a scene is not stable across saves, and the cache is a
		/// committed asset whose churn should mean something changed.
		/// </remarks>
		public static List<MapPointOfInterestDetails> HarvestPointsOfInterest(Scene scene)
		{
			var result = new List<MapPointOfInterestDetails>();
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return result;
			}

			var generated = new List<ScenePointOfInterest>();
			var authored = new List<MapPointOfInterest>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				/* GetComponentsInChildren(false) leaves out inactive children but NOT an inactive root's own components, so a
				 * switched-off point standing at the scene root was harvested onto the map (PointOfInterestMapTests). */
				if (!root.activeSelf)
				{
					continue;
				}
				generated.Clear();
				authored.Clear();
				root.GetComponentsInChildren(false, generated);
				root.GetComponentsInChildren(false, authored);
				foreach (ScenePointOfInterest point in generated)
				{
					point.AppendDetails(result);
				}
				foreach (MapPointOfInterest landmark in authored)
				{
					result.Add(landmark.ToDetails());
				}
			}

			result.Sort(ComparePointsOfInterest);
			return result;
		}

		/// <summary>How far above the ground a traveller to a plot is set down, metres: it settles rather than starts in the ground.</summary>
		private const float PlotArrivalLift = 0.1f;

		/// <summary>
		/// Every housing plot in one scene, sorted by key, its arrival point on the scene's own ground.
		/// </summary>
		/// <param name="scene">The scene to read. Only its own objects are read, never another loaded scene's.</param>
		/// <remarks>The same rules as <see cref="HarvestPointsOfInterest"/>, for the same reasons.</remarks>
		public static List<ScenePlotDetails> HarvestPlots(Scene scene)
		{
			var result = new List<ScenePlotDetails>();
			if (!scene.IsValid() || !scene.isLoaded)
			{
				return result;
			}

			var plots = new List<IScenePlot>();
			var terrains = new List<Terrain>();
			var found = new List<Terrain>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (!root.activeSelf)
				{
					continue;
				}
				plots.Clear();
				found.Clear();
				root.GetComponentsInChildren(false, plots);
				root.GetComponentsInChildren(false, found);
				terrains.AddRange(found);
				foreach (IScenePlot plot in plots)
				{
					ScenePlotDetails details = plot.ToPlotDetails();
					if (details != null)
					{
						result.Add(details);
					}
				}
			}

			foreach (ScenePlotDetails details in result)
			{
				Vector3 arrival = details.ArrivalPosition;
				foreach (Terrain terrain in terrains)
				{
					if (terrain.terrainData == null)
					{
						continue;
					}
					Vector3 corner = terrain.GetPosition();
					Vector3 size = terrain.terrainData.size;
					if (arrival.x >= corner.x && arrival.x <= corner.x + size.x && arrival.z >= corner.z && arrival.z <= corner.z + size.z)
					{
						arrival.y = terrain.SampleHeight(arrival) + corner.y;
						break;
					}
				}
				arrival.y += PlotArrivalLift;
				details.ArrivalPosition = arrival;
			}

			result.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
			return result;
		}

		private static int ComparePointsOfInterest(MapPointOfInterestDetails a, MapPointOfInterestDetails b)
		{
			int order = a.Type.CompareTo(b.Type);
			if (order != 0) return order;
			order = string.CompareOrdinal(a.Name, b.Name);
			if (order != 0) return order;
			order = a.Position.x.CompareTo(b.Position.x);
			if (order != 0) return order;
			order = a.Position.z.CompareTo(b.Position.z);
			return order != 0 ? order : a.Position.y.CompareTo(b.Position.y);
		}

#if UNITY_EDITOR
		/// <summary>
		/// Copies the region labels, landmarks and derived bounds out of the open scene and into
		/// its map definition.
		/// </summary>
		/// <param name="definition">The scene's map definition. Null is ignored.</param>
		/// <param name="scene">The scene being scanned; its name is the definition's key.</param>
		/// <remarks>
		/// <para>Runs as part of the scene details rebuild rather than only from the map baker,
		/// because labels and landmarks are cheap to harvest and cost nothing to look at, whereas
		/// baking a map texture needs a graphics device and takes seconds per scene. Somebody who
		/// has moved a town's label wants it in the definition without re-photographing the zone.
		/// </para>
		/// <para>Bounds are written only when none are authored. A definition whose bounds were
		/// set by hand describes a deliberate crop, and silently replacing it with the boundary
		/// union on the next rebuild would undo that choice with nothing to show it happened.</para>
		/// </remarks>
		private static void RebuildMapDefinition(WorldMapDefinition definition, Scene scene)
		{
			string sceneName = scene.name;
			if (definition == null)
			{
				return;
			}

			definition.SceneName = sceneName;

			definition.RegionLabels.Clear();
			MapRegionLabel[] regions = GameObject.FindObjectsByType<MapRegionLabel>();
			foreach (MapRegionLabel region in regions)
			{
				Log.Debug("WorldSceneDetailsCacheReader", $"Found Map Region[{region.ResolvedName} r={region.Radius}]");
				definition.RegionLabels.Add(region.ToDetails());
			}

			definition.PointsOfInterest.Clear();
			MapPointOfInterest[] landmarks = GameObject.FindObjectsByType<MapPointOfInterest>();
			foreach (MapPointOfInterest landmark in landmarks)
			{
				Log.Debug("WorldSceneDetailsCacheReader", $"Found Map Landmark[{landmark.ResolvedName} {landmark.Type}]");
				definition.PointsOfInterest.Add(landmark.ToDetails());
			}

			if (!definition.HasAuthoredBounds)
			{
				Rect derived = MapBoundsResolver.FromOpenScene(scene);
				if (derived.width > 0.0f && derived.height > 0.0f)
				{
					definition.SetDerivedBounds(derived);
					Log.Debug("WorldSceneDetailsCacheReader", $"Derived map bounds for [{sceneName}] {derived}");
				}
				else
				{
					Log.Warning("WorldSceneDetailsCacheReader", $"Scene [{sceneName}] has a map definition but no boundary or terrain to derive map bounds from. The world map will have nothing to scale against.");
				}
			}

			EditorUtility.SetDirty(definition);
			AssetDatabase.SaveAssetIfDirty(definition);
		}
#endif
	}
}