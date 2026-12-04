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
	/// Brings the town watch to world scenes that are already cut, without a re-cut: every settlement's spawners get their ward,
	/// every settlement its mounted perimeter patrol (<see cref="PointOfInterestTownWatch.Apply"/>, exactly what a cut does),
	/// and every stone site its Gate Stone (<see cref="GateStonePlacementTool.PlaceInScene"/>).
	/// </summary>
	/// <remarks>
	/// <para>Idempotent: a scene already done is left as it is, and only a scene something changed in is saved. Saving a world
	/// scene rebakes its spawn table (SpawnTableBakeOnSave); the batch bakes it again explicitly so its log says what the table
	/// holds. When a Gate Stone was added anywhere the world scene details cache is rebuilt, which is what puts the stones on
	/// the map and lets a Gate reach them from another scene server.</para>
	/// </remarks>
	public static class TownWatchPlacementTool
	{
		[DashboardTool(DashboardToolAttribute.Maintenance, "Place Town Watch", Section = "World", Order = 24,
			Tooltip = "Writes the open world scene's settlement wards onto their guard, townsfolk and service spawners, adds each settlement's mounted perimeter patrol, and adds any missing Gate Stones. Save the scene after (its spawn table rebakes on save); rebuild World Scene Details if stones were added.")]
		public static void PlaceInOpenScene()
		{
			var notes = new List<string>();
			Scene scene = SceneManager.GetActiveScene();
			PointOfInterestTownWatch.Apply(scene, null, notes);
			GateStonePlacementTool.PlaceInScene(scene, notes);
			Debug.Log("[Town Watch]\n  " + string.Join("\n  ", notes));
		}

		/// <summary>
		/// <c>-executeMethod FishMMO.Shared.WorldDesign.TownWatchPlacementTool.PlaceInAllWorldScenesBatch</c>: every world scene
		/// (<see cref="WorldScenePaths.FindAll"/>) gets its wards, patrols and Gate Stones; a changed scene is saved and its spawn
		/// table rebaked; the world scene details cache is rebuilt when a stone was added. Exits 0 unless something failed.
		/// </summary>
		public static void PlaceInAllWorldScenesBatch()
		{
			var notes = new List<string>();
			bool ok = PlaceInAllWorldScenes(notes);
			Debug.Log("[Town Watch]\n  " + string.Join("\n  ", notes) + $"\n  ok={ok}");
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(ok ? 0 : 1);
			}
		}

		/// <summary>The batch's work, without exiting; whether every step succeeded.</summary>
		public static bool PlaceInAllWorldScenes(List<string> notes)
		{
			bool ok = true;
			int stones = 0;
			var total = new PointOfInterestTownWatch.Outcome();
			try
			{
				foreach (string path in WorldScenePaths.FindAll())
				{
					Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
					PointOfInterestTownWatch.Outcome outcome = PointOfInterestTownWatch.Apply(scene, null, notes);
					total.Add(outcome);
					int added = GateStonePlacementTool.PlaceInScene(scene, notes);
					stones += added;
					if (!outcome.Changed && added == 0)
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
				if (stones > 0)
				{
					bool cache = WorldSceneDetailsCacheBuilder.Rebuild();
					notes.Add(cache ? "World scene details cache rebuilt (Gate Stones added)." : "FAILED: the world scene details cache rebuild failed.");
					ok &= cache;
				}
				notes.Add($"All scenes: {total}; {stones} Gate Stone(s) added.");
			}
			catch (Exception ex)
			{
				notes.Add($"FAILED: {ex}");
				ok = false;
			}
			return ok;
		}
	}
}
#endif
