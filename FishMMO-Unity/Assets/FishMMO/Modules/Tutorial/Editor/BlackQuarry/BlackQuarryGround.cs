using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FishMMO.Shared;
using FishMMO.Shared.WorldDesign;

namespace FishMMO.Tutorials
{
	/// <summary>What the ground of the Black Quarry wears where people walk, and where nothing the biome grows may stand.</summary>
	internal static class BlackQuarryGround
	{
		public static List<ScenePath> Ways()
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
					for (int k = i == 0 ? 0 : 1; k <= steps; k++) points.Add(At(Vector2.Lerp(from, to, k / (float)steps)));
				}
				Add(ways, points, surface, half, wear, ScenePathPointFlags.InSite);
			}
			void Bare(float x0, float z0, float x1, float z1, float half, float wear, ScenePathSurface surface = ScenePathSurface.Gravel) =>
				Add(ways, new List<Vector3> { At(new Vector2(x0, z0)), At(new Vector2(x1, z1)) }, surface, half, wear, ScenePathPointFlags.InSite | ScenePathPointFlags.Squared);

			Bare(BlackQuarryLand.TerraceFrom + 1f, 0f, BlackQuarryLand.TerraceTo - 0.5f, 0f, BlackQuarryLand.TerraceHalf - 1f, 0.6f);
			Way(ScenePathSurface.Gravel, 1.7f, 0.8f, -31f, 0f, -22f, 0f, BlackQuarrySite.RingFrom, 0f);
			// The ring is paved with what was cut out of the pit; feet have worn a circle in it before the ancestors.
			Bare(BlackQuarrySite.RingFrom + 1f, 0f, BlackQuarrySite.RingTo, 0f, 9f, 0.5f);
			Way(ScenePathSurface.Stone, 1.8f, 0.95f, BlackQuarrySite.RingFrom, 0f, -8f, 0f, 4f, 0f, 13f, 0f, 18f, 0f);
			Way(ScenePathSurface.Stone, 1.5f, 0.8f, -6f, 0f, -3.4f, 3.4f, 2.6f, 5.8f, 7.6f, 4.4f, 9.6f, 0f);
			Bare(BlackQuarrySite.PitFrom, 0f, BlackQuarrySite.PitTo, 0f, BlackQuarrySite.PitHalf, 0.75f, ScenePathSurface.Earth);
			Way(ScenePathSurface.Gravel, 1.7f, 0.9f, 44f, 0f, 52f, 0f);
			Bare(52.6f, 0f, 71f, 0f, 9f, 0.7f, ScenePathSurface.Earth);
			Way(ScenePathSurface.Gravel, 1.8f, 0.9f, 70f, 0f, 78f, 0f, BlackQuarrySite.PierFrom + 1f, 0f);
			return ways;
		}

		private const string Layers = "Assets/Prefabs/Shared/Biomes/Generated/TerrainLayers/";

		/// <summary>
		/// Lays pale ash on everything flat and grey stone on every face. The biome's own ground is as black as coal, and all
		/// the light there is, the fires' and the lava's, would be lost on it.
		/// </summary>
		public static void Dust(IEnumerable<Terrain> terrains, List<string> notes)
		{
			int cells = 0;
			foreach (Terrain terrain in terrains)
			{
				TerrainData data = terrain.terrainData;
				int stone = Layer(data, BlackQuarryMeshes.Stone(Common("Ground_BasaltCaprock"))), ash = Layer(data, Common("Ground_AshLapilliSteppe"));
				int wide = data.alphamapWidth, deep = data.alphamapHeight, layers = data.alphamapLayers;
				float[,,] painted = data.GetAlphamaps(0, 0, wide, deep);
				Vector3 origin = terrain.transform.position, size = data.size;
				for (int j = 0; j < deep; j++)
				{
					for (int i = 0; i < wide; i++)
					{
						float u = (i + 0.5f) / wide, v = (j + 0.5f) / deep, x = origin.x + u * size.x, z = origin.z + v * size.z;
						// The far land takes over at the edge, and wears the biome's own ground.
						float rim = Mathf.SmoothStep(0f, 1f, (BlackQuarryLand.SizeMetres * 0.5f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))) / 30f);
						float steep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 42f, data.GetSteepness(u, v)));
						float drift = Mathf.PerlinNoise(x * 0.11f + 300f, z * 0.11f + 300f) * 0.65f + Mathf.PerlinNoise(x * 0.37f + 90f, z * 0.37f + 510f) * 0.35f;
						float grey = Mathf.Lerp(0.42f, 0.86f, steep) * rim, pale = Mathf.Lerp(0.34f, 0.10f, steep) * Mathf.InverseLerp(0.2f, 0.75f, drift) * rim;
						float left = Mathf.Max(0f, 1f - grey - pale);
						for (int layer = 0; layer < layers; layer++) painted[j, i, layer] = painted[j, i, layer] * left + (layer == stone ? grey : layer == ash ? pale : 0f);
						cells++;
					}
				}
				data.SetAlphamaps(0, 0, painted);
				EditorUtility.SetDirty(data);
			}
			notes.Add($"Ground: ash and grey stone over {cells:N0} cells.");
		}

		private static TerrainLayer Common(string name)
		{
			var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(Layers + name + ".terrainlayer");
			if (layer == null) throw new InvalidOperationException($"There is no ground '{name}'.");
			return layer;
		}

		private static int Layer(TerrainData data, TerrainLayer layer)
		{
			int at = Array.IndexOf(data.terrainLayers, layer);
			if (at >= 0) return at;
			var layers = new List<TerrainLayer>(data.terrainLayers) { layer };
			data.terrainLayers = layers.ToArray();
			return layers.Count - 1;
		}

		private static Vector3 At(Vector2 at) => new Vector3(at.x, BlackQuarrySite.Ground(at.x, at.y), at.y);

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

		/// <summary>Where the biome may put nothing: the whole quarry with its faces, the hill over the cave, the streams, the huts and the films' sight.</summary>
		public static IEnumerable<PointOfInterestKeepOut> Clear()
		{
			PointOfInterestKeepOut Disc(float x, float z, float radius) => new PointOfInterestKeepOut { Id = -1, X = x, Z = z, Radius = radius };
			for (float x = -140f; x <= -30f; x += 10f) yield return Disc(x, 0f, 42f);
			for (float x = -30f; x <= 84f; x += 10f) yield return Disc(x, 0f, 27f);
			foreach (Vector2[] stream in BlackQuarryLand.Streams)
			{
				for (int i = 1; i < stream.Length; i++)
				{
					for (int k = 0; k < 4; k++)
					{
						Vector2 on = Vector2.Lerp(stream[i - 1], stream[i], k / 4f);
						yield return Disc(on.x, on.y, 11f);
					}
				}
			}
			yield return Disc(BlackQuarryLand.PeakX, BlackQuarryLand.PeakZ, 40f);
			for (float z = -56f; z <= 56f; z += 10f) yield return Disc(230f, z, 20f);
			foreach (List<Shot> film in new[] { BlackQuarryPlan.Opening, BlackQuarryPlan.Leaving })
			{
				for (int i = 0; i < film.Count; i++)
				{
					Vector3 next = i + 1 < film.Count ? film[i + 1].Eye : film[i].Eye;
					for (int k = 0; k < 6; k++)
					{
						Vector3 on = Vector3.Lerp(film[i].Eye, next, k / 6f);
						yield return Disc(on.x, on.z, 9f);
					}
				}
			}
		}
	}
}
