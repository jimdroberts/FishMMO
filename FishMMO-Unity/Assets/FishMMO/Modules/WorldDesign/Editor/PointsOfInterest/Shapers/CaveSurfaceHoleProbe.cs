#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Reports the terrain holes round one point of a generated scene and what cut them: each hole's cave system and mouth,
	/// the void's depth under the ground there, and what a ray down through the hole meets; then every stray hole in the scene,
	/// cut in a mouth's square but not joined to its opening.
	/// <c>-executeMethod FishMMO.Shared.WorldDesign.CaveSurfaceHoleProbe.Run</c>. Environment: <c>FISHMMO_SURFACE_HOLE_SCENE</c>
	/// (default Moron 2), <c>FISHMMO_SURFACE_HOLE_AT</c> ("east,north"), <c>FISHMMO_SURFACE_HOLE_REACH</c> (metres, default 40),
	/// <c>FISHMMO_SURFACE_HOLE_OUT</c> (the report's folder). Opens the scene, changes and saves nothing.
	/// </summary>
	public static class CaveSurfaceHoleProbe
	{
		public static void Run()
		{
			try
			{
				Probe();
			}
			catch (Exception e)
			{
				Debug.LogException(e);
			}
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(0);
			}
		}

		private static string Env(string name, string fallback)
		{
			string v = Environment.GetEnvironmentVariable(name);
			return string.IsNullOrEmpty(v) ? fallback : v;
		}

		private static void Probe()
		{
			// One scene, or several separated by ';' (each its own report, named for the scene).
			string[] paths = Env("FISHMMO_SURFACE_HOLE_SCENE", "Assets/Scenes/WorldScene/Moron/Moron 2.unity").Split(';');
			foreach (string one in paths)
			{
				try
				{
					Probe(one.Trim(), paths.Length > 1 ? Path.GetFileNameWithoutExtension(one.Trim()) + ".txt" : "report.txt");
				}
				catch (Exception e)
				{
					Debug.LogException(e);
				}
			}
		}

		private static void Probe(string path, string reportName)
		{
			string[] at = Env("FISHMMO_SURFACE_HOLE_AT", "618,563").Split(',');
			var centre = new Vector2(float.Parse(at[0]), float.Parse(at[1]));
			float reach = float.Parse(Env("FISHMMO_SURFACE_HOLE_REACH", "40"));
			string output = ProbeOutput.FromEnvironment("FISHMMO_SURFACE_HOLE_OUT", "WorldRenders", "surfaceholes");
			Directory.CreateDirectory(output);
			var log = new List<string>();
			Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
			Terrain[] terrains = Terrain.activeTerrains.Where(t => t.gameObject.scene == scene).ToArray();
			float GroundAt(float x, float z)
			{
				foreach (Terrain t in terrains)
				{
					Vector3 o = t.transform.position, s = t.terrainData.size;
					if (x >= o.x && z >= o.z && x <= o.x + s.x && z <= o.z + s.z)
					{
						return t.SampleHeight(new Vector3(x, 0f, z)) + o.y;
					}
				}
				return float.NaN;
			}

			// The hole cells round the point, by their centres.
			var area = new Rect(centre.x - reach, centre.y - reach, 2f * reach, 2f * reach);
			var holes = new List<Vector3>();
			float cellMetres = 1f;
			foreach (Terrain t in terrains)
			{
				TerrainData data = t.terrainData;
				Vector3 o = t.transform.position;
				if (!new Rect(o.x, o.z, data.size.x, data.size.z).Overlaps(area))
				{
					continue;
				}
				int res = data.holesResolution;
				float step = data.size.x / res;
				cellMetres = step;
				int x0 = Mathf.Clamp(Mathf.FloorToInt((area.xMin - o.x) / step), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((area.xMax - o.x) / step), 0, res - 1);
				int z0 = Mathf.Clamp(Mathf.FloorToInt((area.yMin - o.z) / step), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt((area.yMax - o.z) / step), 0, res - 1);
				bool[,] solid = data.GetHoles(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
				for (int z = 0; z <= z1 - z0; z++)
				{
					for (int x = 0; x <= x1 - x0; x++)
					{
						if (!solid[z, x])
						{
							float e = o.x + (x0 + x + 0.5f) * step, n = o.z + (z0 + z + 0.5f) * step;
							holes.Add(new Vector3(e, GroundAt(e, n), n));
						}
					}
				}
			}
			log.Add($"{path}: {holes.Count} hole cells ({cellMetres:0.###} m) within {reach} m of ({centre.x}, {centre.y}), ground there {GroundAt(centre.x, centre.y):F2}");

			// The caves.
			ScenePointsOfInterest points = PointOfInterestProbe.Asset(scene);
			var systems = new List<(int Site, CaveSystem System)>();
			foreach (PointOfInterestShape shape in points != null ? points.Shapes : new List<PointOfInterestShape>())
			{
				if (shape?.Values == null || shape.Shaper != CaveShaper.ShaperName || CaveShaper.IsLink(shape.Values, out _))
				{
					continue;
				}
				CaveSystem s = CaveSystem.FromValues(shape.Values, shape.Position, shape.Seed);
				if (s != null)
				{
					systems.Add((shape.SiteId, s));
				}
			}
			foreach ((int site, CaveSystem s) in systems)
			{
				log.Add($"site {site} {s.Form} size {s.SizeClass} origin {s.Origin:F1} radius {s.Radius:F2} rim {s.Rim:F2} skin {s.Skin:F2} cell {s.MeshCell:F2} margin {s.HoleMargin:F2}");
				for (int m = 0; m < s.Mouths.Count; m++)
				{
					CaveMouth mo = s.Mouths[m];
					Vector3 w = mo.Floor + s.Origin;
					float d = new Vector2(w.x - centre.x, w.z - centre.y).magnitude;
					log.Add($"   mouth {m} {mo.Kind} floor {w:F1} (ground {GroundAt(w.x, w.z):F1}) radius {mo.Radius:F2} zone {mo.Zone:F2} hole box {CaveSystem.HoleReach(mo):F1}, {d:F1} m from the point"
						+ (mo.Kind == CaveMouthKind.Skylight ? $", landing {(mo.Landing + s.Origin):F1}" : ""));
				}
			}

			// Each cluster of holes: which system's void comes up to it, which mouth's box it lies in, the void down a column, the ray down.
			Physics.SyncTransforms();
			foreach (List<Vector3> cluster in Clusters(holes, 1.6f * cellMetres))
			{
				Vector3 mid = cluster.Aggregate(Vector3.zero, (a, b) => a + b) / cluster.Count;
				Vector3 min = new Vector3(cluster.Min(p => p.x), cluster.Min(p => p.y), cluster.Min(p => p.z));
				Vector3 max = new Vector3(cluster.Max(p => p.x), cluster.Max(p => p.y), cluster.Max(p => p.z));
				log.Add("");
				log.Add($"CLUSTER {cluster.Count} cells, middle {mid:F1}, east {min.x:F1}..{max.x:F1}, north {min.z:F1}..{max.z:F1}, ground {min.y:F1}..{max.y:F1}");
				foreach ((int site, CaveSystem s) in systems)
				{
					float best = float.MaxValue;
					Vector3 bestAt = default;
					foreach (Vector3 p in cluster)
					{
						float v = s.Void(p - s.Origin);
						if (v < best)
						{
							best = v;
							bestAt = p;
						}
					}
					if (best > 20f)
					{
						continue;
					}
					string inBox = "";
					for (int m = 0; m < s.Mouths.Count; m++)
					{
						CaveMouth mo = s.Mouths[m];
						Vector3 w = mo.Floor + s.Origin;
						float box = CaveSystem.HoleReach(mo) + cellMetres;
						if (Mathf.Abs(mid.x - w.x) <= box && Mathf.Abs(mid.z - w.z) <= box)
						{
							inBox += $" mouth {m} ({mo.Kind}, {new Vector2(mid.x - w.x, mid.z - w.z).magnitude:F1} m off)";
						}
					}
					log.Add($"   site {site}: least void at the ground {best:F2} at {bestAt:F1} (margin {s.HoleMargin:F2}); in the hole box of:{(inBox.Length > 0 ? inBox : " none")}");
					// The void down the column under the least-void cell.
					var column = new List<string>();
					for (float dy = 2f; dy >= -20f; dy -= 1f)
					{
						column.Add($"{dy:+0;-0}:{s.Void(bestAt + Vector3.up * dy - s.Origin):F1}");
					}
					log.Add($"      void by height over the ground: {string.Join(" ", column)}");
				}
				// Rays down through a few cells.
				bool backfaces = Physics.queriesHitBackfaces;
				Physics.queriesHitBackfaces = true;
				foreach (Vector3 p in new[] { mid, cluster[0], cluster[cluster.Count / 2], cluster[cluster.Count - 1] })
				{
					Vector3 from = new Vector3(p.x, p.y + 15f, p.z);
					RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).Take(5).ToArray();
					string what = string.Join("; ", hits.Select(h => $"{Name(h.collider.transform)} y {h.point.y:F2} ({h.point.y - p.y:+0.00;-0.00} to ground) normal.y {h.normal.y:F2}"));
					log.Add($"   ray down at ({p.x:F1}, {p.z:F1}), ground {p.y:F2}: {(hits.Length == 0 ? "nothing" : what)}");
				}
				Physics.queriesHitBackfaces = backfaces;
			}
			// What rock renderers stand round the point.
			foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
			{
				if (r.gameObject.scene != scene)
				{
					continue;
				}
				Bounds b = r.bounds;
				if (b.min.x <= centre.x + 6f && b.max.x >= centre.x - 6f && b.min.z <= centre.y + 6f && b.max.z >= centre.y - 6f && b.size.magnitude < 400f)
				{
					log.Add($"renderer {Name(r.transform)} bounds {b.min:F1}..{b.max:F1} mat {(r.sharedMaterial != null ? r.sharedMaterial.name : "none")} enabled {r.enabled && r.gameObject.activeInHierarchy} shadows {r.shadowCastingMode}");
				}
			}
			Strays(terrains, systems, GroundAt, log);
			File.WriteAllLines(Path.Combine(output, reportName), log);
			Debug.Log($"[CaveSurfaceHoleProbe] wrote {Path.Combine(output, reportName)}");
		}

		/// <summary>
		/// Every hole in the scene a mouth's square holds that its bore could have cut (CaveSystem.BoreReaches) but that is not
		/// joined to its opening (CaveSystem.KeepOpening): a breach the cut made in a roof away from the mouth.
		/// </summary>
		private static void Strays(Terrain[] terrains, List<(int Site, CaveSystem System)> systems, Func<float, float, float> groundAt, List<string> log)
		{
			if (terrains.Length == 0)
			{
				return;
			}
			TerrainData any = terrains[0].terrainData;
			float step = any.size.x / any.holesResolution;
			// The hole grid's origin: any tile's corner (the tiles share one grid).
			float gridX = terrains[0].transform.position.x, gridZ = terrains[0].transform.position.z;
			int total = 0;
			log.Add("");
			log.Add("STRAY HOLES (cut in a mouth's square, not joined to its opening):");
			foreach ((int site, CaveSystem s) in systems)
			{
				for (int m = 0; m < s.Mouths.Count; m++)
				{
					CaveMouth mo = s.Mouths[m];
					Vector3 w = mo.Floor + s.Origin;
					float reach = CaveSystem.HoleReach(mo) + step;
					var cells = new List<Vector2Int>();
					foreach (Terrain t in terrains)
					{
						TerrainData data = t.terrainData;
						Vector3 o = t.transform.position;
						var area = new Rect(w.x - reach, w.z - reach, 2f * reach, 2f * reach);
						if (!new Rect(o.x, o.z, data.size.x, data.size.z).Overlaps(area))
						{
							continue;
						}
						int res = data.holesResolution;
						int x0 = Mathf.Clamp(Mathf.FloorToInt((area.xMin - o.x) / step), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((area.xMax - o.x) / step), 0, res - 1);
						int z0 = Mathf.Clamp(Mathf.FloorToInt((area.yMin - o.z) / step), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt((area.yMax - o.z) / step), 0, res - 1);
						bool[,] solid = data.GetHoles(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
						for (int z = 0; z <= z1 - z0; z++)
						{
							for (int x = 0; x <= x1 - x0; x++)
							{
								if (solid[z, x])
								{
									continue;
								}
								int i = Mathf.FloorToInt((o.x + (x0 + x + 0.5f) * step - gridX) / step), k = Mathf.FloorToInt((o.z + (z0 + z + 0.5f) * step - gridZ) / step);
								if (s.BoreReaches(i, k, groundAt, step, gridX, gridZ))
								{
									cells.Add(new Vector2Int(i, k));
								}
							}
						}
					}
					Vector3 opening = (mo.Kind == CaveMouthKind.Skylight ? CaveSystem.SkylightOpening(mo) : mo.Floor) + s.Origin;
					bool[] keep = CaveSystem.KeepOpening(cells, step, gridX, gridZ, new Vector2(opening.x, opening.z), mo.Radius);
					var stray = new List<Vector3>();
					for (int c = 0; c < cells.Count; c++)
					{
						if (!keep[c])
						{
							float e = gridX + (cells[c].x + 0.5f) * step, n = gridZ + (cells[c].y + 0.5f) * step;
							stray.Add(new Vector3(e, groundAt(e, n), n));
						}
					}
					foreach (List<Vector3> cluster in Clusters(stray, 3f * step))
					{
						Vector3 mid = cluster.Aggregate(Vector3.zero, (a, b) => a + b) / cluster.Count;
						log.Add($"   site {site} {s.Form} mouth {m} ({mo.Kind}): {cluster.Count} cell(s) round ({mid.x:F0}, {mid.z:F0}), ground {mid.y:F0}, "
							+ $"{new Vector2(mid.x - w.x, mid.z - w.z).magnitude:F0} m from the mouth (kept {keep.Count(k => k)} at the opening)");
					}
					total += stray.Count;
				}
			}
			log.Add($"   {total} stray hole cell(s)");
		}

		private static string Name(Transform t)
		{
			var parts = new List<string>();
			for (; t != null && parts.Count < 4; t = t.parent)
			{
				parts.Add(t.name);
			}
			parts.Reverse();
			return string.Join("/", parts);
		}

		private static List<List<Vector3>> Clusters(List<Vector3> points, float reach)
		{
			var result = new List<List<Vector3>>();
			var used = new bool[points.Count];
			for (int i = 0; i < points.Count; i++)
			{
				if (used[i])
				{
					continue;
				}
				var members = new List<Vector3>();
				var stack = new Stack<int>();
				stack.Push(i);
				used[i] = true;
				while (stack.Count > 0)
				{
					int k = stack.Pop();
					members.Add(points[k]);
					for (int j = 0; j < points.Count; j++)
					{
						Vector2 d = new Vector2(points[j].x - points[k].x, points[j].z - points[k].z);
						if (!used[j] && d.sqrMagnitude < reach * reach)
						{
							used[j] = true;
							stack.Push(j);
						}
					}
				}
				result.Add(members);
			}
			return result.OrderByDescending(c => c.Count).ToList();
		}
	}
}
#endif
