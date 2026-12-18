#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Server.Implementation.World.SceneServer.Spawner;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Fills the empty boss spawners of a cut world scene with their lair's boss (<see cref="BossSpawnerFeature.Fill"/>), without a
	/// re-cut: a scene cut before the table had a boss keeps its lairs' spawners empty until this runs.
	/// </summary>
	/// <remarks>
	/// Run "Build boss NPCs" first (the table's boss row needs the warlord). A spawner that already spawns something is a designer's
	/// and is left alone, so running it twice changes nothing.
	/// </remarks>
	public static class BossSpawnerFill
	{
		/// <summary>The scenes the batch method fills, ';'-separated asset paths; unset fills every world scene.</summary>
		public const string ScenesVariable = "FISHMMO_BOSS_SCENES";

		[DashboardTool(DashboardToolAttribute.Maintenance, "Fill boss spawners", Section = "World", Order = 25,
			Tooltip = "Fills the open world scene's empty lair boss spawners with their boss from the point-of-interest NPC table (run Build boss NPCs first). Save the scene after (its spawn table rebakes on save).")]
		public static void FillInOpenScene()
		{
			var notes = new List<string>();
			Fill(SceneManager.GetActiveScene(), notes);
			Debug.Log("[Boss spawners]\n  " + string.Join("\n  ", notes));
		}

		/// <summary><c>-executeMethod FishMMO.Shared.WorldDesign.BossSpawnerFill.FillBatch</c>: exits 0 unless something failed.</summary>
		public static void FillBatch()
		{
			var notes = new List<string>();
			bool ok = FillScenes(notes);
			Debug.Log("[Boss spawners]\n  " + string.Join("\n  ", notes) + $"\n  ok={ok}");
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(ok ? 0 : 1);
			}
		}

		/// <summary>Fills, saves and rebakes the scenes <see cref="ScenesVariable"/> names, or every world scene.</summary>
		public static bool FillScenes(List<string> notes)
		{
			bool ok = true;
			try
			{
				string list = Environment.GetEnvironmentVariable(ScenesVariable);
				var paths = new List<string>();
				if (string.IsNullOrWhiteSpace(list))
				{
					paths.AddRange(WorldScenePaths.FindAll());
				}
				else
				{
					foreach (string raw in list.Split(';'))
					{
						if (raw.Trim().Length > 0)
						{
							paths.Add(raw.Trim());
						}
					}
				}
				foreach (string path in paths)
				{
					Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
					int filled = Fill(scene, notes);
					if (filled == 0)
					{
						notes.Add($"{scene.name}: unchanged, not saved.");
						continue;
					}
					if (!EditorSceneManager.SaveScene(scene))
					{
						ok = false;
						notes.Add($"FAILED: {scene.name} did not save.");
						continue;
					}
					var problems = new List<string>();
					SceneSpawnTable table = SpawnTableBaker.BakeScene(scene, problems);
					foreach (string problem in problems)
					{
						notes.Add($"{scene.name}: spawn table: {problem}");
					}
					notes.Add($"{scene.name}: saved; spawn table {(table != null ? table.Spawners.Count + " spawner(s)" : "none")}.");
				}
				AssetDatabase.SaveAssets();
			}
			catch (Exception ex)
			{
				notes.Add($"FAILED: {ex}");
				ok = false;
			}
			return ok;
		}

		/// <summary>
		/// Fills every empty boss spawner of an open scene. The scene is marked dirty when anything changed, never saved.
		/// </summary>
		/// <returns>How many spawners were filled.</returns>
		public static int Fill(Scene scene, List<string> notes)
		{
			notes ??= new List<string>();
			if (!scene.IsValid() || ClientBackdropScenes.IsBackdropScene(scene.path))
			{
				return 0;
			}
			ScenePointsOfInterest points = null;
			var sites = new Dictionary<int, ScenePointOfInterest>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				if (points == null)
				{
					ScenePointOfInterestSettings settings = root.GetComponentInChildren<ScenePointOfInterestSettings>(true);
					if (settings != null)
					{
						points = settings.Points;
					}
				}
				foreach (ScenePointOfInterest site in root.GetComponentsInChildren<ScenePointOfInterest>(true))
				{
					sites[site.Id] = site;
				}
			}
			if (points == null || points.Points == null)
			{
				notes.Add($"{scene.name}: no points-of-interest asset (not cut by the generator); nothing done.");
				return 0;
			}

			int filled = 0, found = 0;
			foreach (PointOfInterestRecord record in points.Points)
			{
				if (record == null || !sites.TryGetValue(record.Id, out ScenePointOfInterest site) || site == null)
				{
					continue;
				}
				var siteNotes = new List<string>();
				var context = new PointOfInterestSiteContext
				{
					Scene = scene,
					Root = site.transform,
					Record = record,
					Points = points,
					GroundAt = (x, z) => record.Position.y,
					Notes = siteNotes,
				};
				string spawnerName = PointOfInterestFeatureKit.UniqueName(context, BossSpawnerFeature.SpawnerWhat);
				foreach (ObjectSpawner spawner in site.GetComponentsInChildren<ObjectSpawner>(true))
				{
					if (spawner.gameObject.name != spawnerName)
					{
						continue;
					}
					found++;
					string boss = BossSpawnerFeature.Fill(context, spawner);
					if (boss != null)
					{
						filled++;
						notes.Add($"{scene.name}: {PointOfInterestFeatureKit.SiteName(context)}: boss spawner filled with {boss}.");
					}
					else
					{
						notes.Add($"{scene.name}: {PointOfInterestFeatureKit.SiteName(context)}: boss spawner left as it was.");
					}
				}
				foreach (string note in siteNotes)
				{
					notes.Add($"{scene.name}: {note}");
				}
			}
			if (filled > 0)
			{
				EditorSceneManager.MarkSceneDirty(scene);
			}
			notes.Add($"{scene.name}: {found} boss spawner(s), {filled} filled.");
			return filled;
		}
	}
}
#endif
