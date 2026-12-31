using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.Biomes;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Tutorials
{
	/// <summary>What the ground of Harrow's End wears: trodden lanes and yards, floors, and the wheat round the village.</summary>
	internal static class HarrowsEndGround
	{
		public const string WheatPath = "Assets/Prefabs/Shared/Biomes/Generated/Prefabs/Detail_GrassWheat.prefab";

		internal const string StrawLayer = "Ground_GrassDry";

		/// <summary>Of a full crop, out of 255.</summary>
		private const int Crop = 240;

		/// <summary>One building's plan on the ground.</summary>
		internal struct Plot
		{
			public Vector2 At, Half;
			public float Yaw;

			/// <summary>How far a point lies outside it, metres.</summary>
			public float Outside(float x, float z)
			{
				Vector2 local = Local(x, z);
				float dx = Mathf.Max(Mathf.Abs(local.x) - Half.x, 0f), dz = Mathf.Max(Mathf.Abs(local.y) - Half.y, 0f);
				return Mathf.Sqrt(dx * dx + dz * dz);
			}

			private Vector2 Local(float x, float z)
			{
				float a = Yaw * Mathf.Deg2Rad, dx = x - At.x, dz = z - At.y;
				return new Vector2(dx * Mathf.Cos(a) - dz * Mathf.Sin(a), dx * Mathf.Sin(a) + dz * Mathf.Cos(a));
			}
		}

		/// <summary>The fields that were reaped before the raiders came: west, south, east, north.</summary>
		private static readonly Rect[] reaped = { Rect.MinMaxRect(-64f, 30f, 2f, 52f), Rect.MinMaxRect(6f, -50f, 47f, -30f) };

		/// <summary>The ways of the village and the ground its people wore bare.</summary>
		public static List<ScenePath> Ways(IReadOnlyList<Plot> plots)
		{
			var ways = new List<ScenePath>();
			void Way(ScenePathSurface surface, float half, float wear, params float[] corners)
			{
				var points = new List<Vector3>();
				for (int i = 0; i + 3 < corners.Length; i += 2)
				{
					var from = new Vector2(corners[i], corners[i + 1]);
					var to = new Vector2(corners[i + 2], corners[i + 3]);
					int steps = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(from, to) / 2.5f));
					for (int k = i == 0 ? 0 : 1; k <= steps; k++) points.Add(Vector2.Lerp(from, to, k / (float)steps));
				}
				for (int i = 0; i < points.Count; i++) points[i] = new Vector3(points[i].x, HarrowsEndVillage.Ground(points[i].x, points[i].y), points[i].y);
				Add(ways, points, surface, half, wear, ScenePathPointFlags.InSite);
			}
			void Bare(float x0, float z0, float x1, float z1, float half, float wear, ScenePathSurface surface = ScenePathSurface.Earth) =>
				Add(ways, new List<Vector3> { At(x0, z0), At(x1, z1) }, surface, half, wear, ScenePathPointFlags.InSite | ScenePathPointFlags.Squared);

			// The road the raiders came by, and the two lanes past the houses.
			Way(ScenePathSurface.Track, 2.1f, 0.85f, -236f, 6f, -205f, 3f, -180f, 0f, -156f, 0f, -140f, 0f, -131f, 0f);
			Way(ScenePathSurface.Earth, 2.3f, 0.95f, -131f, 0f, -128f, 6.6f, -112f, 7.2f, -80f, 7f, -56f, 7.2f, -34f, 7f, -24f, 3f, -20f, 0f);
			Way(ScenePathSurface.Earth, 2.3f, 0.95f, -131f, 0f, -128f, -6.6f, -112f, -7f, -80f, -7.2f, -56f, -7f, -34f, -7f, -24f, -3f, -20f, 0f);
			foreach (float x in new[] { -101.8f, -88.2f, -76.8f, -62.2f, -46.8f }) Way(ScenePathSurface.Earth, 1.5f, 0.8f, x, -7f, x, 7f);
			Way(ScenePathSurface.Earth, 1.4f, 0.85f, -140f, 0f, -146f, -12f, -148f, -17f);
			Way(ScenePathSurface.Track, 1.6f, 0.8f, -128f, 6.6f, -130f, 14f);
			// A line trodden through the standing corn.
			Way(ScenePathSurface.Earth, 0.7f, 0.55f, -170f, 5f, -150f, 40f, -118f, 58f, -84f, 60f, -70f, 28f, -70f, 9f);
			// The chapel's yard, the fold, the wagons, the road to the river.
			Bare(HarrowsEndVillage.ChapelFrom - 6.6f, 0f, HarrowsEndVillage.ChapelFrom, 0f, 3.8f, 0.9f, ScenePathSurface.Stone);
			Bare(HarrowsEndVillage.ChapelTo + 0.4f, 0f, HarrowsEndVillage.YardTo - 0.4f, 0f, HarrowsEndVillage.YardHalf - 0.6f, 0.55f);
			Way(ScenePathSurface.Stone, 1.4f, 0.9f, HarrowsEndVillage.ChapelTo - 0.5f, 0f, HarrowsEndVillage.YardTo, 0f);
			Way(ScenePathSurface.Earth, 1.3f, 0.9f, HarrowsEndVillage.YardTo, 0f, HarrowsEndVillage.FoldFrom, 0f, 26f, -1f, 34f, -0.6f, HarrowsEndVillage.FoldTo, 0f, 51f, 0f);
			Bare(HarrowsEndVillage.FoldFrom + 0.6f, 0f, HarrowsEndVillage.FoldTo - 0.6f, 0f, HarrowsEndVillage.FoldHalf - 0.8f, 0.5f);
			Way(ScenePathSurface.Earth, 6.6f, 0.8f, 56.5f, 0f, 63.5f, 0f);
			Way(ScenePathSurface.Track, 2f, 0.92f, 51f, 0f, 60f, 0f, 69f, 0f, 78f, 0f, HarrowsEndVillage.PierFrom + 1.5f, 0f);
			foreach (Rect field in reaped) Bare(field.xMin + 1f, field.center.y, field.xMax - 1f, field.center.y, field.height * 0.5f - 1f, 0.42f);
			// No grass indoors.
			foreach (Plot plot in plots)
			{
				float a = plot.Yaw * Mathf.Deg2Rad;
				var along = new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * plot.Half.x;
				Add(ways, new List<Vector3> { At(plot.At.x - along.x, plot.At.y - along.y), At(plot.At.x + along.x, plot.At.y + along.y) }, ScenePathSurface.Earth, plot.Half.y, 1f,
					ScenePathPointFlags.InSite | ScenePathPointFlags.Squared | ScenePathPointFlags.Floor);
			}
			return ways;
		}

		private static Vector3 At(float x, float z) => new Vector3(x, HarrowsEndVillage.Ground(x, z), z);

		private static void Add(List<ScenePath> ways, List<Vector3> points, ScenePathSurface surface, float half, float wear, ScenePathPointFlags flags)
		{
			int n = points.Count;
			var way = new ScenePath
			{
				Id = ways.Count + 1, Class = ScenePathClass.Yard, Points = points.ToArray(), HalfWidth = new float[n], Wear = new float[n], Surface = new byte[n], Flags = new byte[n],
			};
			for (int i = 0; i < n; i++)
			{
				way.HalfWidth[i] = half;
				way.Wear[i] = wear;
				way.Surface[i] = (byte)surface;
				way.Flags[i] = (byte)flags;
			}
			ways.Add(way);
		}

		/// <summary>Where no tree or rock may come up: the village and its lanes, and in front of the films' cameras.</summary>
		public static IEnumerable<PointOfInterestKeepOut> Clear(IReadOnlyList<Plot> plots)
		{
			PointOfInterestKeepOut Disc(float x, float z, float radius) => new PointOfInterestKeepOut { Id = -1, X = x, Z = z, Radius = radius };
			for (float x = -236f; x <= 108f; x += 12f) yield return Disc(x, 0f, x < -160f ? 12f : 27f);
			foreach (Plot plot in plots) yield return Disc(plot.At.x, plot.At.y, plot.Half.magnitude + 5f);
			for (float x = 120f; x <= 215f; x += 12f) yield return Disc(x, 0f, 14f);
			yield return Disc(200f, 14f, 36f);
			foreach (Rect field in reaped) for (float x = field.xMin + 10f; x < field.xMax; x += 14f) yield return Disc(x, field.center.y, 16f);
			foreach (List<Shot> film in new[] { HarrowsEndPlan.Opening, HarrowsEndPlan.Leaving })
			{
				for (int i = 0; i < film.Count; i++)
				{
					Vector3 next = i + 1 < film.Count ? film[i + 1].Eye : film[i].Eye;
					for (int k = 0; k < 6; k++)
					{
						Vector3 on = Vector3.Lerp(film[i].Eye, next, k / 6f), seen = Vector3.Lerp(film[i].Eye, film[i].At, k / 6f);
						yield return Disc(on.x, on.z, 9f);
						yield return Disc(seen.x, seen.z, 7f);
					}
				}
			}
		}

		/// <summary>How thick the wheat stands there, 0 to 1.</summary>
		public static float Wheat(float x, float z, IReadOnlyList<Plot> plots)
		{
			float away = Mathf.Abs(z);
			if (x < -245f || away > 165f || HarrowsEndLand.AcrossRiver(x, z) > -52f) return 0f;
			float from = x < -160f ? 7f : x < -122f ? 14f : x < 12f ? 28.6f : x < 58f ? 19.8f : 40f;
			// The edge of a field is never quite straight.
			from += (Mathf.PerlinNoise(x * 0.13f + 7f, z * 0.13f + 40f) - 0.5f) * 1.6f;
			if (away < from) return 0f;
			foreach (Plot plot in plots) if (plot.Outside(x, z) < 3.5f) return 0f;
			foreach (Rect field in reaped) if (field.Contains(new Vector2(x, z))) return 0f;
			// Balks between the fields, and some of them lie under grass this year.
			const float wide = 58f, deep = 46f;
			float u = (x + 300f) / wide, v = (z + 300f) / deep;
			int column = Mathf.FloorToInt(u), row = Mathf.FloorToInt(v);
			float edge = Mathf.Min(Mathf.Min(u - column, column + 1 - u) * wide, Mathf.Min(v - row, row + 1 - v) * deep);
			if (edge < 1f && away > 32f) return 0f;
			if (away > 60f && (column * 7 + row * 13) % 5 == 0) return 0f;
			return Mathf.Clamp01((away - from) * 0.8f + 0.35f) * Mathf.Lerp(0.8f, 1f, Mathf.PerlinNoise(x * 0.05f, z * 0.05f + 9f));
		}

		/// <summary>
		/// Lays straw under the corn: blades take the ground's colour, and from afar, where none are drawn, the field is its
		/// ground. The slopes beyond the last field are parted into gold and pasture the same way.
		/// </summary>
		private static void Gild(Terrain terrain, IReadOnlyList<Plot> plots)
		{
			TerrainData data = terrain.terrainData;
			int straw = Array.FindIndex(data.terrainLayers, layer => layer != null && layer.name == StrawLayer);
			if (straw < 0) throw new InvalidOperationException($"'{terrain.name}' has no {StrawLayer}.");
			int wide = data.alphamapWidth, deep = data.alphamapHeight, layers = data.alphamapLayers;
			float[,,] painted = data.GetAlphamaps(0, 0, wide, deep);
			Vector3 origin = terrain.transform.position, size = data.size;
			for (int j = 0; j < deep; j++)
			{
				for (int i = 0; i < wide; i++)
				{
					float x = origin.x + (i + 0.5f) / wide * size.x, z = origin.z + (j + 0.5f) / deep * size.z;
					float share = Mathf.Max(Wheat(x, z, plots) * 0.94f, Slope(x, z));
					if (share <= 0f) continue;
					for (int layer = 0; layer < layers; layer++) painted[j, i, layer] = painted[j, i, layer] * (1f - share) + (layer == straw ? share : 0f);
				}
			}
			data.SetAlphamaps(0, 0, painted);
		}

		/// <summary>How golden a slope beyond the village's own fields is, 0 to 1; the far land runs on from it.</summary>
		private static float Slope(float x, float z) =>
			HarrowsEndFar.At(x, z, out float edge) == HarrowsEndFar.Land.Corn ? Mathf.Clamp01((edge - 1f) / 2f) * 0.85f : 0f;

		/// <summary>Sows the wheat on every tile, and takes out what else grew where it stands.</summary>
		public static void Sow(IEnumerable<Terrain> terrains, BiomeTemplate biome, IReadOnlyList<Plot> plots, IReadOnlyList<ScenePath> ways, List<string> notes)
		{
			var wheat = AssetDatabase.LoadAssetAtPath<GameObject>(WheatPath);
			if (wheat == null) throw new InvalidOperationException($"There is no wheat at '{WheatPath}'.");
			var trodden = new PathExclusion(new List<ScenePath>(ways));
			long sown = 0;
			foreach (Terrain terrain in terrains)
			{
				TerrainData data = terrain.terrainData;
				int own = PointOfInterestHerbGrove.LayersOf(terrain, wheat, biome).Own;
				if (own < 0) throw new InvalidOperationException($"No wheat can be sown on '{terrain.name}'.");
				int wide = data.detailWidth, deep = data.detailHeight, most = Mathf.Max(1, data.maxDetailScatterPerRes);
				Vector3 origin = terrain.transform.position, size = data.size;
				var crop = data.GetDetailLayer(0, 0, wide, deep, own);
				var bare = new bool[deep, wide];
				for (int j = 0; j < deep; j++)
				{
					for (int i = 0; i < wide; i++)
					{
						float x = origin.x + (i + 0.5f) / wide * size.x, z = origin.z + (j + 0.5f) / deep * size.z, thick = Wheat(x, z, plots);
						if (thick > 0f && trodden.Trees(x, z)) thick = 0f;
						crop[j, i] = Mathf.RoundToInt(thick * Crop / 255f * most);
						bare[j, i] = thick > 0f;
						if (thick > 0f) sown++;
					}
				}
				data.SetDetailLayer(0, 0, own, crop);
				for (int layer = 0; layer < data.detailPrototypes.Length; layer++)
				{
					if (layer == own) continue;
					int[,] grown = data.GetDetailLayer(0, 0, wide, deep, layer);
					bool changed = false;
					for (int j = 0; j < deep; j++) for (int i = 0; i < wide; i++) if (bare[j, i] && grown[j, i] != 0) { grown[j, i] = 0; changed = true; }
					if (changed) data.SetDetailLayer(0, 0, layer, grown);
				}
				Gild(terrain, plots);
				EditorUtility.SetDirty(data);
			}
			notes.Add($"Wheat: {sown:N0} cells sown.");
		}
	}
}
