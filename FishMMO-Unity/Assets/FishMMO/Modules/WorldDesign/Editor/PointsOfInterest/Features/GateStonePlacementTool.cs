#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;
using FishMMO.Shared.NameGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Adds Gate Stones (issue #241) to world scenes that are already cut, without a re-cut: at every site of a Gate Stone kind
	/// (<see cref="GateStoneKinds"/>) that has no waypoint yet, <see cref="GateStoneFeature"/> is built as the cut would.
	/// </summary>
	/// <remarks>
	/// <para>The stone takes the site's own unlock index, as the cut gives it, so a later re-cut builds the same stone at the
	/// same index and every character keeps its discovery. A site that already has a waypoint gets no stone, so running it
	/// twice adds nothing.</para>
	/// <para>A stone stands clear of the pieces laid at its site (<see cref="GateStoneFeature.Spot"/>), read here from the
	/// scene's POI prop set. A stone already placed where a piece stands (a ley nexus's obelisk, at the site's middle) is moved
	/// to the nearest clear spot; one already clear is left where it is.</para>
	/// <para>Only the stone is added: the ground under it is the site's as cut (sampled from the terrain), nothing is levelled
	/// or cleared. Rebuild the world scene details cache afterwards; it is what puts the stones on the map and lets a Gate reach
	/// them from another scene server.</para>
	/// </remarks>
	public static class GateStonePlacementTool
	{
		/// <summary>The site kinds that carry a Gate Stone (the defaults' <see cref="GateStoneFeature"/> kinds).</summary>
		public static readonly POIType[] GateStoneKinds =
		{
			POIType.StoneCircle, POIType.LeyNexus, POIType.Henge, POIType.ElfWaystone, POIType.RuneStone,
		};

		[DashboardTool(DashboardToolAttribute.Maintenance, "Place Gate Stones", Section = "World", Order = 23,
			Tooltip = "Adds a Gate Stone at every stone circle, ley nexus, henge, elf waystone and rune stone of the open world scene that has no waypoint yet, at the site's unlock index, clear of the site's pieces, and moves an existing stone out of a piece it stands inside. Save the scene and rebuild World Scene Details after.")]
		public static void PlaceInOpenScene()
		{
			var notes = new List<string>();
			PlaceInScene(SceneManager.GetActiveScene(), notes);
			Debug.Log("[Gate Stones]\n  " + string.Join("\n  ", notes));
		}

		/// <summary>Batch: every world scene (<see cref="WorldScenePaths.FindAll"/>), saved where stones were added or moved.</summary>
		public static void PlaceInAllWorldScenesBatch()
		{
			var notes = new List<string>();
			bool ok = true;
			try
			{
				foreach (string path in WorldScenePaths.FindAll())
				{
					Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
					int changed = PlaceInScene(scene, notes);
					if (changed > 0)
					{
						ok &= EditorSceneManager.SaveScene(scene);
						notes.Add($"{scene.name}: saved.");
					}
				}
				AssetDatabase.SaveAssets();
			}
			catch (Exception ex)
			{
				notes.Add($"FAILED: {ex}");
				ok = false;
			}
			Debug.Log("[Gate Stones]\n  " + string.Join("\n  ", notes));
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(ok ? 0 : 1);
			}
		}

		/// <summary>Adds the scene's missing Gate Stones and moves any standing inside a piece; how many were added or moved.</summary>
		public static int PlaceInScene(Scene scene, List<string> notes)
		{
			ScenePointsOfInterest points = null;
			var sites = new Dictionary<int, ScenePointOfInterest>();
			var usedIndices = new HashSet<int>();
			var terrains = new List<Terrain>();
			var propSets = new List<ScenePropSet>();
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (SceneProps props in root.GetComponentsInChildren<SceneProps>(true))
				{
					foreach (ScenePropSet set in props.Sets)
					{
						if (set != null && set.Source == PointOfInterestGenerator.PropSource && !propSets.Contains(set))
						{
							propSets.Add(set);
						}
					}
				}
				ScenePointOfInterestSettings settings = root.GetComponentInChildren<ScenePointOfInterestSettings>(true);
				if (points == null && settings != null)
				{
					points = settings.Points;
				}
				foreach (ScenePointOfInterest site in root.GetComponentsInChildren<ScenePointOfInterest>(true))
				{
					sites[site.Id] = site;
				}
				foreach (Waypoint waypoint in root.GetComponentsInChildren<Waypoint>(true))
				{
					usedIndices.Add(waypoint.WaypointIndex);
				}
				terrains.AddRange(root.GetComponentsInChildren<Terrain>(true));
			}
			if (points == null || points.Points == null)
			{
				notes.Add($"{scene.name}: no points-of-interest asset (not cut by the generator); nothing placed.");
				return 0;
			}

			float GroundAt(float x, float z)
			{
				foreach (Terrain terrain in terrains)
				{
					Vector3 p = terrain.transform.position, size = terrain.terrainData.size;
					if (x >= p.x && x <= p.x + size.x && z >= p.z && z <= p.z + size.z)
					{
						return terrain.SampleHeight(new Vector3(x, 0f, z)) + p.y;
					}
				}
				return float.NaN;
			}

			int candidates = 0, added = 0, moved = 0;
			foreach (PointOfInterestRecord record in points.Points)
			{
				if (record == null || Array.IndexOf(GateStoneKinds, record.Kind) < 0)
				{
					continue;
				}
				++candidates;
				string label = $"{record.Name} ({record.Kind}, site {record.Id})";
				if (!sites.TryGetValue(record.Id, out ScenePointOfInterest site) || site == null)
				{
					notes.Add($"{scene.name}: {label} has no site object; skipped.");
					continue;
				}
				Waypoint existing = site.GetComponentInChildren<Waypoint>(true);
				if (existing != null && existing.Kind != WaypointKind.GateStone)
				{
					// A waypoint holds the site's one unlock index: no stone here.
					continue;
				}

				var context = new PointOfInterestSiteContext
				{
					Scene = scene,
					Root = site.transform,
					Record = record,
					Points = points,
					GroundAt = (x, z) =>
					{
						float y = GroundAt(x, z);
						return float.IsNaN(y) ? record.Position.y : y;
					},
					Notes = new List<string>(),
					Laid = LaidAt(propSets, record),
				};

				if (existing != null)
				{
					if (Reseat(existing, context))
					{
						++moved;
						notes.Add($"{scene.name}: {label}: Gate Stone moved clear of the site's pieces, to {existing.transform.position}.");
					}
					foreach (string note in context.Notes)
					{
						notes.Add($"{scene.name}: {label}: {note}");
					}
					continue;
				}

				if (!WaypointUnlockMask.IsValidIndex(record.UnlockIndex) || usedIndices.Contains(record.UnlockIndex))
				{
					notes.Add($"{scene.name}: {label} has no free unlock index ({record.UnlockIndex}); skipped.");
					continue;
				}

				new GateStoneFeature().Build(context);
				foreach (string note in context.Notes)
				{
					notes.Add($"{scene.name}: {label}: {note}");
				}
				Waypoint stone = site.GetComponentInChildren<Waypoint>(true);
				if (stone != null && stone.Kind == WaypointKind.GateStone)
				{
					usedIndices.Add(stone.WaypointIndex);
					++added;
					notes.Add($"{scene.name}: Gate Stone at {label}, index {stone.WaypointIndex}, {stone.transform.position}.");
				}
			}
			if (added + moved > 0)
			{
				EditorSceneManager.MarkSceneDirty(scene);
			}
			notes.Add($"{scene.name}: {candidates} Gate Stone site(s), {added} stone(s) added, {moved} moved.");
			return added + moved;
		}

		/// <summary>Metres past a site's radius whose pieces still count as the site's.</summary>
		private const float LaidMarginMetres = 6.0f;

		/// <summary>The pieces of the scene's POI prop sets that stand at the site, as the cut laid them.</summary>
		private static List<PointOfInterestSiteContext.PlacedProp> LaidAt(List<ScenePropSet> sets, PointOfInterestRecord record)
		{
			var laid = new List<PointOfInterestSiteContext.PlacedProp>();
			float reach = record.Radius + LaidMarginMetres;
			Vector2 centre = new Vector2(record.Position.x, record.Position.z);
			foreach (ScenePropSet set in sets)
			{
				foreach (ScenePropSet.Prop prop in set.Props)
				{
					if (prop.Prototype < 0 || prop.Prototype >= set.Prototypes.Length ||
						(new Vector2(prop.Position.x, prop.Position.z) - centre).sqrMagnitude > reach * reach)
					{
						continue;
					}
					laid.Add(new PointOfInterestSiteContext.PlacedProp
					{
						Prefab = set.Prototypes[prop.Prototype].Prefab,
						Position = prop.Position,
						Rotation = prop.Rotation,
						Scale = prop.Scale,
					});
				}
			}
			return laid;
		}

		/// <summary>Moves a placed Gate Stone that stands inside a site piece to its clear spot; whether it moved.</summary>
		private static bool Reseat(Waypoint stone, PointOfInterestSiteContext context)
		{
			Vector3 world = stone.transform.position;
			Vector3 local3 = Quaternion.Inverse(Quaternion.Euler(0.0f, context.Record.Yaw, 0.0f)) * (world - context.Record.Position);
			Vector2 current = new Vector2(local3.x, local3.z);
			Vector2 spot = GateStoneFeature.Spot(context, current);
			if ((spot - current).sqrMagnitude < 0.01f)
			{
				return false;
			}
			stone.transform.position = context.OnGround(spot);
			EditorUtility.SetDirty(stone.transform);
			return true;
		}
	}
}
#endif
