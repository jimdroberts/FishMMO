#if UNITY_EDITOR
using System.Collections.Generic;
using FishMMO.Shared.Biomes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// Where a perimeter patrol's loop may stand in a built scene: on the terrain, in from its edge, not in a hole, not steep,
	/// out of the sea, the lakes and the rivers, off every other built site and off the props the sites and cliffs laid.
	/// </summary>
	/// <remarks>
	/// <para>Read from what a built scene keeps (its terrain tiles, its hydrology asset through <see cref="SceneWaterBodies"/>,
	/// its tide, its POI and cliff prop sets, its POI asset), so the cut, which raises
	/// <see cref="PointOfInterestGenerator.Placed"/> once those are written, and the maintenance tool on a scene cut long ago
	/// ask the same questions of the same data and draw the same loops.</para>
	/// <para>Water is kept from as the sites keep from it (PointOfInterestSiteContext.IsWet): the sea at its highest tide and a
	/// clearance, a lake's water and a river's channel with a margin each side.</para>
	/// </remarks>
	public sealed class TownWatchGround
	{
		/// <summary>The steepest ground a loop point stands on, degrees: a rider walks it at a walk.</summary>
		public const float MaxSlopeDegrees = 30.0f;

		/// <summary>How far above the sea's highest tide a point must stand, metres.</summary>
		public const float SeaClearanceMetres = 0.3f;

		/// <summary>How far from a river's bank and a lake's water a point keeps, metres.</summary>
		public const float WaterMarginMetres = 3.0f;

		/// <summary>How far from another site's footprint a point keeps, metres.</summary>
		public const float SiteMarginMetres = 2.0f;

		private const float CellMetres = 16.0f;

		private readonly List<Terrain> terrains = new List<Terrain>();
		private Rect bounds;
		private SceneHydrology hydrology;
		private float seaTop = float.NegativeInfinity;
		private readonly List<(Rect Box, SceneHydrology.River River)> rivers = new List<(Rect, SceneHydrology.River)>();
		private readonly Dictionary<long, List<Vector3>> discs = new Dictionary<long, List<Vector3>>();
		private readonly List<PointOfInterestRecord> structures = new List<PointOfInterestRecord>();

		/// <summary>Reads a built scene's ground, water, props and sites.</summary>
		public static TownWatchGround Of(Scene scene, ScenePointsOfInterest points, List<string> notes)
		{
			var ground = new TownWatchGround();
			bool first = true;
			float tide = FishMMO.Water.WaterEnvironment.DefaultMaximumTideMetres;
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
				{
					if (terrain.terrainData == null)
					{
						continue;
					}
					ground.terrains.Add(terrain);
					Vector3 p = terrain.transform.position, size = terrain.terrainData.size;
					var rect = new Rect(p.x, p.z, size.x, size.z);
					ground.bounds = first ? rect : Rect.MinMaxRect(Mathf.Min(ground.bounds.xMin, rect.xMin), Mathf.Min(ground.bounds.yMin, rect.yMin),
						Mathf.Max(ground.bounds.xMax, rect.xMax), Mathf.Max(ground.bounds.yMax, rect.yMax));
					first = false;
				}
				if (ground.hydrology == null)
				{
					SceneWaterBodies bodies = root.GetComponentInChildren<SceneWaterBodies>(true);
					if (bodies != null)
					{
						ground.hydrology = bodies.Hydrology;
					}
				}
				if (root.TryGetComponent(out FishMMO.Water.WaterEnvironment environment))
				{
					tide = environment.DriveTide ? environment.MaximumTideMetres : 0.0f;
				}
				if (root.name == SceneProps.ObjectName && root.TryGetComponent(out SceneProps props) && props.Sets != null)
				{
					foreach (ScenePropSet set in props.Sets)
					{
						if (set != null && (set.Source == PointOfInterestGenerator.PropSource || set.Source == CliffPlacer.PropSource))
						{
							ground.AddProps(set);
						}
					}
				}
			}
			if (ground.hydrology != null)
			{
				if (!float.IsNegativeInfinity(ground.hydrology.SeaLevel))
				{
					ground.seaTop = ground.hydrology.SeaLevel + tide + SeaClearanceMetres;
				}
				foreach (SceneHydrology.River river in ground.hydrology.Rivers)
				{
					if (river?.Points == null || river.Points.Length < 2)
					{
						continue;
					}
					float widest = 0.0f;
					float xMin = float.PositiveInfinity, zMin = float.PositiveInfinity, xMax = float.NegativeInfinity, zMax = float.NegativeInfinity;
					for (int i = 0; i < river.Points.Length; i++)
					{
						Vector3 at = river.Points[i];
						xMin = Mathf.Min(xMin, at.x); xMax = Mathf.Max(xMax, at.x);
						zMin = Mathf.Min(zMin, at.z); zMax = Mathf.Max(zMax, at.z);
						widest = Mathf.Max(widest, Width(river, i));
					}
					float grow = widest * 0.5f + WaterMarginMetres;
					ground.rivers.Add((Rect.MinMaxRect(xMin - grow, zMin - grow, xMax + grow, zMax + grow), river));
				}
			}
			else
			{
				notes?.Add($"Town watch: '{scene.name}' has no hydrology (SceneWaterBodies): its patrol loops are kept off no water.");
			}
			if (ground.terrains.Count == 0)
			{
				notes?.Add($"Town watch: '{scene.name}' has no terrain: no patrol loop can stand.");
			}
			if (points?.Points != null)
			{
				foreach (PointOfInterestRecord record in points.Points)
				{
					if (record == null)
					{
						continue;
					}
					PointOfInterestKindInfo info = record.Info;
					if (!info.Has(PointOfInterestTraits.Detected) && (info.Has(PointOfInterestTraits.Structure) || info.Has(PointOfInterestTraits.Pad) || info.Has(PointOfInterestTraits.Settlement)))
					{
						ground.structures.Add(record);
					}
				}
			}
			return ground;
		}

		/// <summary>The terrain's height at (x, z), world metres; NaN off every tile.</summary>
		public float GroundAt(float x, float z)
		{
			Terrain terrain = TerrainAt(x, z);
			return terrain != null ? terrain.SampleHeight(new Vector3(x, 0.0f, z)) + terrain.transform.position.y : float.NaN;
		}

		/// <summary>
		/// The point a loop of <paramref name="self"/> stands at over (x, z), on the ground; null where it may not stand
		/// (see the class remarks).
		/// </summary>
		public Vector3? Stand(PointOfInterestRecord self, float x, float z)
		{
			float margin = PointOfInterestSiteContext.SceneEdgeMarginMetres;
			if (terrains.Count == 0 || x < bounds.xMin + margin || x > bounds.xMax - margin || z < bounds.yMin + margin || z > bounds.yMax - margin)
			{
				return null;
			}
			float y = GroundAt(x, z);
			if (float.IsNaN(y) || IsHole(x, z))
			{
				return null;
			}
			float east = GroundAt(x + 1.0f, z) - GroundAt(x - 1.0f, z), north = GroundAt(x, z + 1.0f) - GroundAt(x, z - 1.0f);
			if (float.IsNaN(east) || float.IsNaN(north) || Mathf.Atan(Mathf.Sqrt(east * east + north * north) * 0.5f) * Mathf.Rad2Deg > MaxSlopeDegrees)
			{
				return null;
			}
			if (IsWet(x, y, z) || OnAnotherSite(self, x, z) || OnAProp(x, z))
			{
				return null;
			}
			return new Vector3(x, y, z);
		}

		private Terrain TerrainAt(float x, float z)
		{
			for (int i = 0; i < terrains.Count; i++)
			{
				Terrain terrain = terrains[i];
				Vector3 p = terrain.transform.position, size = terrain.terrainData.size;
				if (x >= p.x && x <= p.x + size.x && z >= p.z && z <= p.z + size.z)
				{
					return terrain;
				}
			}
			return null;
		}

		/// <summary>A hole in the terrain: a cave's mouth, or a cloud world's open sky.</summary>
		private bool IsHole(float x, float z)
		{
			Terrain terrain = TerrainAt(x, z);
			TerrainData data = terrain != null ? terrain.terrainData : null;
			if (data == null || data.holesResolution <= 0)
			{
				return false;
			}
			Vector3 p = terrain.transform.position, size = data.size;
			int res = data.holesResolution;
			int hx = Mathf.Clamp(Mathf.FloorToInt((x - p.x) / size.x * res), 0, res - 1);
			int hz = Mathf.Clamp(Mathf.FloorToInt((z - p.z) / size.z * res), 0, res - 1);
			return data.IsHole(hx, hz);
		}

		private bool IsWet(float x, float y, float z)
		{
			if (y < seaTop)
			{
				return true;
			}
			if (hydrology == null)
			{
				return false;
			}
			foreach (SceneHydrology.Lake lake in hydrology.Lakes)
			{
				if (lake == null)
				{
					continue;
				}
				float m = WaterMarginMetres;
				if (lake.Covers(x, z) || lake.Covers(x + m, z) || lake.Covers(x - m, z) || lake.Covers(x, z + m) || lake.Covers(x, z - m))
				{
					return true;
				}
			}
			foreach ((Rect box, SceneHydrology.River river) in rivers)
			{
				if (!box.Contains(new Vector2(x, z)))
				{
					continue;
				}
				for (int i = 0; i + 1 < river.Points.Length; i++)
				{
					Vector3 a = river.Points[i], b = river.Points[i + 1];
					float reach = Mathf.Max(Width(river, i), Width(river, i + 1)) * 0.5f + WaterMarginMetres;
					if (SegmentDistance(x, z, a.x, a.z, b.x, b.z) < reach)
					{
						return true;
					}
				}
			}
			return false;
		}

		private bool OnAnotherSite(PointOfInterestRecord self, float x, float z)
		{
			foreach (PointOfInterestRecord other in structures)
			{
				if (self != null && other.Id == self.Id)
				{
					continue;
				}
				if (PointOfInterestOutline.Contains(other.Outline, other.Radius, x - other.Position.x, z - other.Position.z, SiteMarginMetres))
				{
					return true;
				}
			}
			return false;
		}

		private bool OnAProp(float x, float z)
		{
			if (!discs.TryGetValue(Cell(x, z), out List<Vector3> near))
			{
				return false;
			}
			foreach (Vector3 disc in near)
			{
				float dx = x - disc.x, dz = z - disc.y;
				if (dx * dx + dz * dz < disc.z * disc.z)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Files each prop of a set as a keep-clear disc (east, north, radius) in every cell it reaches.</summary>
		private void AddProps(ScenePropSet set)
		{
			if (set.Props == null || set.Prototypes == null)
			{
				return;
			}
			var radii = new float[set.Prototypes.Length];
			for (int i = 0; i < radii.Length; i++)
			{
				radii[i] = GatheringFeature.FootprintRadius(set.Prototypes[i].Prefab);
			}
			foreach (ScenePropSet.Prop prop in set.Props)
			{
				if (prop.Prototype < 0 || prop.Prototype >= radii.Length)
				{
					continue;
				}
				float r = radii[prop.Prototype] * Mathf.Max(Mathf.Abs(prop.Scale.x), Mathf.Abs(prop.Scale.z)) + 0.5f;
				var disc = new Vector3(prop.Position.x, prop.Position.z, r);
				int x0 = Mathf.FloorToInt((disc.x - r) / CellMetres), x1 = Mathf.FloorToInt((disc.x + r) / CellMetres);
				int z0 = Mathf.FloorToInt((disc.y - r) / CellMetres), z1 = Mathf.FloorToInt((disc.y + r) / CellMetres);
				for (int cz = z0; cz <= z1; cz++)
				{
					for (int cx = x0; cx <= x1; cx++)
					{
						long key = Key(cx, cz);
						if (!discs.TryGetValue(key, out List<Vector3> list))
						{
							list = new List<Vector3>();
							discs[key] = list;
						}
						list.Add(disc);
					}
				}
			}
		}

		private static long Cell(float x, float z) => Key(Mathf.FloorToInt(x / CellMetres), Mathf.FloorToInt(z / CellMetres));

		private static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

		private static float Width(SceneHydrology.River river, int i)
			=> river.Width != null && i < river.Width.Length ? Mathf.Max(0.0f, river.Width[i]) : 0.0f;

		/// <summary>The distance from (px, pz) to the segment (ax, az)–(bx, bz) on the plane.</summary>
		public static float SegmentDistance(float px, float pz, float ax, float az, float bx, float bz)
		{
			float ex = bx - ax, ez = bz - az;
			float length2 = ex * ex + ez * ez;
			float t = length2 > 1e-8f ? Mathf.Clamp01(((px - ax) * ex + (pz - az) * ez) / length2) : 0.0f;
			float dx = px - (ax + ex * t), dz = pz - (az + ez * t);
			return Mathf.Sqrt(dx * dx + dz * dz);
		}
	}
}
#endif
