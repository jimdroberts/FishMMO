#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FishMMO.Shared.Atlas;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Re-cuts a list of world scenes headless and finishes them for the game, in one editor run: each scene cut again from
	/// the globe, the Moron gates linked, the town watch and Gate Stones placed, the starting locations marked (which rebuilds
	/// the world scene details cache), the network content prepared, and every listed scene's networked objects checked.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <c>-executeMethod FishMMO.Shared.WorldDesign.WorldRecutBatch.RecutFromCommandLine -recutScenes "Moron 1,Moron 2,Moron 3,Galris 1,Belron 1"</c>.
	/// The scene names are atlas entry names (<see cref="WorldAtlasScene.SceneName"/>), separated by commas or semicolons; the
	/// <c>FISHMMO_RECUT_SCENES</c> environment variable is read when the argument is absent.
	/// </para>
	/// <para>
	/// <c>-recutSteps</c> picks the steps, comma-separated, in their fixed order: <c>cut</c>, <c>link</c>, <c>watch</c>,
	/// <c>starts</c>, <c>content</c>, <c>verify</c> (all by default). A run per scene with <c>-recutSteps cut</c> and a last run
	/// with <c>-recutSteps link,watch,starts,content,verify</c> keeps each editor's memory to one cut.
	/// </para>
	/// <para>
	/// The globe of each body is baked once per run, before its first scene is cut. A failed cut stops the run (the generator
	/// has put that scene back from its backup); the network content step still runs for what was cut. The editor exits 0 when
	/// every step worked.
	/// </para>
	/// </remarks>
	public static class WorldRecutBatch
	{
		public const string ScenesArgument = "-recutScenes";
		public const string StepsArgument = "-recutSteps";
		public const string ScenesVariable = "FISHMMO_RECUT_SCENES";

		/// <summary>The steps of a run, in the order they run.</summary>
		[Flags]
		public enum Steps
		{
			None = 0,
			/// <summary>Cut each listed scene again from the globe.</summary>
			Cut = 1 << 0,
			/// <summary>Link Moron 1 with Moron 2 (re-placing both scenes' wildlife) and Moron 2 with Moron 3.</summary>
			Link = 1 << 1,
			/// <summary>Settlement wards, perimeter patrols and Gate Stones in every world scene.</summary>
			Watch = 1 << 2,
			/// <summary>Starting locations in every world scene's capital, then the world scene details cache.</summary>
			Starts = 1 << 3,
			/// <summary>The network prefab collection and scene manifest, as before a content build.</summary>
			Content = 1 << 4,
			/// <summary>Every listed scene's networked objects: their SceneObjectIds and required components.</summary>
			Verify = 1 << 5,
			All = Cut | Link | Watch | Starts | Content | Verify,
		}

		/// <summary>The <c>-executeMethod</c> entry: reads the arguments, runs, and exits 0 on success when in batch mode.</summary>
		public static void RecutFromCommandLine()
		{
			int code = 1;
			try
			{
				List<string> scenes = ReadScenes();
				Steps steps = ReadSteps();
				if ((steps & (Steps.Cut | Steps.Verify)) != 0 && scenes.Count == 0)
				{
					Debug.LogError($"[World re-cut] No scenes: pass {ScenesArgument} \"Moron 1,Moron 2\" or set {ScenesVariable}.");
				}
				else
				{
					code = Run(scenes, steps) ? 0 : 1;
				}
			}
			catch (Exception ex)
			{
				Debug.LogError($"[World re-cut] {ex}");
			}
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(code);
			}
		}

		/// <summary>
		/// Runs <paramref name="steps"/> over <paramref name="sceneNames"/>. True when every step worked.
		/// </summary>
		public static bool Run(IReadOnlyList<string> sceneNames, Steps steps)
		{
			var notes = new List<string>();
			bool ok = true;
			bool deferred = NetworkedSceneFinish.DeferNetworkContent;
			NetworkedSceneFinish.DeferNetworkContent = true;
			var scenePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				if ((steps & Steps.Cut) != 0)
				{
					var bakedBodies = new HashSet<string>();
					foreach (string sceneName in sceneNames)
					{
						string path = Cut(sceneName, bakedBodies, notes);
						if (path == null)
						{
							ok = false;
							break;
						}
						scenePaths[sceneName] = path;
						// One cut's terrain, textures and meshes are not needed by the next.
						EditorUtility.UnloadUnusedAssetsImmediate();
						GC.Collect();
					}
				}

				bool cacheRebuilt = false;
				if (ok && (steps & Steps.Link) != 0)
				{
					ok &= LinkMoron(notes);
					if (ok && (steps & Steps.Starts) == 0)
					{
						ok &= RebuildCache(notes);
						cacheRebuilt = true;
					}
				}
				if (ok && (steps & Steps.Watch) != 0)
				{
					ok &= TownWatchPlacementTool.PlaceInAllWorldScenes(notes);
				}
				if (ok && (steps & Steps.Starts) != 0)
				{
					// Rebuilds the world scene details cache, which carries the gates, stones and starts to the servers.
					bool starts = StartingLocations.PlaceInAllWorldScenes(out int total);
					notes.Add(starts ? $"Starting locations: {total}; world scene details cache rebuilt." : "FAILED: the starting locations or the world scene details cache.");
					ok &= starts;
					cacheRebuilt = true;
				}
				if (!cacheRebuilt && (steps & Steps.Cut) != 0 && scenePaths.Count > 0)
				{
					// A cut scene's teleporters and respawn points reach the servers through the cache.
					ok &= RebuildCache(notes);
				}
				// Whatever was cut, even when a later step failed: the manifest must map the scenes now on disk.
				if ((steps & Steps.Content) != 0)
				{
					ok &= NetworkedSceneFinish.PrepareNetworkContent(notes);
				}
				if (ok && (steps & Steps.Verify) != 0)
				{
					ok &= VerifyScenes(sceneNames, scenePaths, notes);
				}
			}
			catch (Exception ex)
			{
				ok = false;
				notes.Add($"FAILED: {ex}");
			}
			finally
			{
				NetworkedSceneFinish.DeferNetworkContent = deferred;
			}
			Debug.Log($"[World re-cut] {(ok ? "done" : "FAILED")} ({steps}; {string.Join(", ", sceneNames)})\n  " + string.Join("\n  ", notes));
			return ok;
		}

		/// <summary>Cuts one scene again from its atlas entry, baking its body's globe first if this run has not yet. The scene's path, or null.</summary>
		private static string Cut(string sceneName, HashSet<string> bakedBodies, List<string> notes)
		{
			WorldAtlasScene entry = SceneCutSnapshot.FindEntry(sceneName);
			if (entry == null || entry.Body == null)
			{
				notes.Add($"FAILED: no atlas entry named '{sceneName}' placed on a body.");
				return null;
			}
			/* Paths from here on, never the objects: the bake and the cut both end in a refresh, and a ScriptableObject held
			 * across one comes back fake-null. */
			string entryPath = AssetDatabase.GetAssetPath(entry);
			string bodyPath = AssetDatabase.GetAssetPath(entry.Body);
			if (bakedBodies.Add(bodyPath))
			{
				PlanetSurfaceBaker.Bake(entry.Body);
				entry = SceneCutSnapshot.Reload(entryPath, bodyPath);
			}

			SceneGenerationResult result = SceneGenerator.Recut(entry);
			if (result == null || !result.Success)
			{
				notes.Add($"FAILED: the re-cut of '{sceneName}' was refused: {result?.Problem}");
				return null;
			}
			int errors = 0;
			foreach (string note in result.Notes)
			{
				if (note.StartsWith("ERROR", StringComparison.Ordinal))
				{
					notes.Add($"{sceneName}: {note}");
					errors++;
				}
			}
			notes.Add($"{sceneName}: re-cut to '{result.ScenePath}' ({result.Plan}, {result.ReliefMetres:0} m of relief; " +
				$"{errors} error note(s); backup in '{result.BackupFolder}').");
			return result.ScenePath;
		}

		/// <summary>Moron 1 with Moron 2, and Moron 2 with Moron 3, where both scenes of a pair exist.</summary>
		private static bool LinkMoron(List<string> notes)
		{
			bool ok = true;
			if (File.Exists(WorldGateBuilder.Moron1Path) && File.Exists(WorldGateBuilder.Moron2Path))
			{
				ok &= WorldGateBuilder.LinkMoron(notes);
			}
			else
			{
				notes.Add("Moron 1 and Moron 2 not both present: not linked.");
			}
			if (ok && File.Exists(WorldGateBuilder.Moron2Path) && File.Exists(WorldGateBuilder.Moron3Path))
			{
				ok &= WorldGateBuilder.LinkMoron2And3(notes);
			}
			else if (ok)
			{
				notes.Add("Moron 2 and Moron 3 not both present: not linked.");
			}
			if (!ok)
			{
				notes.Add("FAILED: linking the Moron scenes.");
			}
			return ok;
		}

		private static bool RebuildCache(List<string> notes)
		{
			bool cache = WorldSceneDetailsCacheBuilder.Rebuild();
			notes.Add(cache ? "World scene details cache rebuilt." : "FAILED: the world scene details cache rebuild failed.");
			return cache;
		}

		/// <summary>Opens each listed scene (the path its cut wrote, else the world scene of that name) and checks its networked objects.</summary>
		private static bool VerifyScenes(IReadOnlyList<string> sceneNames, Dictionary<string, string> scenePaths, List<string> notes)
		{
			List<string> worldScenes = WorldScenePaths.FindAll();
			bool ok = true;
			foreach (string sceneName in sceneNames)
			{
				if (!scenePaths.TryGetValue(sceneName, out string path))
				{
					path = worldScenes.Find(p => string.Equals(Path.GetFileNameWithoutExtension(p), sceneName, StringComparison.OrdinalIgnoreCase));
				}
				if (string.IsNullOrEmpty(path))
				{
					notes.Add($"FAILED: no world scene named '{sceneName}' to check.");
					ok = false;
					continue;
				}
				Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
				ok &= NetworkedSceneFinish.Verify(scene, notes) == 0;
			}
			return ok;
		}

		private static List<string> ReadScenes()
		{
			string list = ArgumentValue(ScenesArgument) ?? Environment.GetEnvironmentVariable(ScenesVariable);
			var scenes = new List<string>();
			if (string.IsNullOrWhiteSpace(list))
			{
				return scenes;
			}
			foreach (string part in list.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string name = part.Trim();
				if (name.Length > 0 && !scenes.Contains(name))
				{
					scenes.Add(name);
				}
			}
			return scenes;
		}

		private static Steps ReadSteps()
		{
			string list = ArgumentValue(StepsArgument);
			if (string.IsNullOrWhiteSpace(list))
			{
				return Steps.All;
			}
			Steps steps = Steps.None;
			foreach (string part in list.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				if (Enum.TryParse(part.Trim(), true, out Steps step))
				{
					steps |= step;
				}
				else
				{
					Debug.LogWarning($"[World re-cut] Unknown step '{part.Trim()}' (cut, link, watch, starts, content, verify, all).");
				}
			}
			return steps;
		}

		/// <summary>The value after <paramref name="name"/> on the editor's command line, or null.</summary>
		private static string ArgumentValue(string name)
		{
			string[] arguments = Environment.GetCommandLineArgs();
			for (int i = 0; i < arguments.Length - 1; i++)
			{
				if (string.Equals(arguments[i], name, StringComparison.OrdinalIgnoreCase))
				{
					return arguments[i + 1];
				}
			}
			return null;
		}
	}
}
#endif
