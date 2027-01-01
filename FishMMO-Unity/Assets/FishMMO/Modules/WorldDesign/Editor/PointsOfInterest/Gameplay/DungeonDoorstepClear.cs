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
	/// Moves the fighters camped round a dungeon's door in a cut world scene out of its sight (<see cref="DungeonDoorstep"/>),
	/// without a re-cut.
	/// </summary>
	/// <remarks>
	/// Only the pack and the elite of the door's own site are moved, and only those that stand too near it: running it twice
	/// changes nothing, and a camp a designer has put further out stays there.
	/// </remarks>
	public static class DungeonDoorstepClear
	{
		/// <summary>The scenes the batch method clears, ';'-separated asset paths; unset clears every world scene.</summary>
		public const string ScenesVariable = "FISHMMO_DOORSTEP_SCENES";

		[DashboardTool(DashboardToolAttribute.Maintenance, "Clear dungeon doorsteps", Section = "World", Order = 26,
			Tooltip = "Moves the creatures camped round the open world scene's dungeon entrances out of sight of their doors. Save the scene after (its spawn table rebakes on save).")]
		public static void ClearOpenScene()
		{
			var notes = new List<string>();
			Clear(SceneManager.GetActiveScene(), notes);
			Debug.Log("[Dungeon doorsteps]\n  " + string.Join("\n  ", notes));
		}

		/// <summary><c>-executeMethod FishMMO.Shared.WorldDesign.DungeonDoorstepClear.ClearBatch</c>: exits 0 unless something failed.</summary>
		public static void ClearBatch()
		{
			var notes = new List<string>();
			bool ok = ClearScenes(notes);
			Debug.Log("[Dungeon doorsteps]\n  " + string.Join("\n  ", notes) + $"\n  ok={ok}");
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(ok ? 0 : 1);
			}
		}

		/// <summary>Clears, saves and rebakes the scenes <see cref="ScenesVariable"/> names, or every world scene.</summary>
		public static bool ClearScenes(List<string> notes)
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
					if (Clear(scene, notes) == 0)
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

		/// <summary>Clears every dungeon doorstep of an open scene. The scene is marked dirty when anything moved, never saved.</summary>
		/// <returns>How many spawners were moved.</returns>
		public static int Clear(Scene scene, List<string> notes)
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

			TownWatchGround ground = null;
			int doors = 0, moved = 0;
			foreach (PointOfInterestRecord record in points.Points)
			{
				if (record == null || !sites.TryGetValue(record.Id, out ScenePointOfInterest site) || site == null
					|| !DungeonDoorstep.TryDoor(site.transform, record, out _))
				{
					continue;
				}
				doors++;
				ground ??= TownWatchGround.Of(scene, points, notes);
				var context = new PointOfInterestSiteContext { Scene = scene, Root = site.transform, Record = record, Points = points, Notes = notes };
				TownWatchGround country = ground;
				PointOfInterestRecord own = record;
				moved += DungeonDoorstep.Clear(context,
					(x, z) =>
					{
						float y = country.GroundAt(x, z);
						return float.IsNaN(y) ? float.PositiveInfinity : y;
					},
					(x, z) => country.Stand(own, x, z) == null);
			}
			if (moved > 0)
			{
				EditorSceneManager.MarkSceneDirty(scene);
			}
			notes.Add($"{scene.name}: {doors} site(s) with a dungeon door in the open, {moved} spawner(s) moved.");
			return moved;
		}
	}
}
#endif
