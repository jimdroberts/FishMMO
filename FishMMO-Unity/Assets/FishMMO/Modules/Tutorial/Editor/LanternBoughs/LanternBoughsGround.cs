using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>What the forest's own ground is made into for the Lantern Boughs: moss for its dead leaves, and nothing tall in the way.</summary>
	internal static class LanternBoughsGround
	{
		private const string Moss = "Ground_MossCushion";
		private static readonly string[] Litter = { "Ground_ForestFloorBeech", "Ground_NeedleLitterFir", "Ground_SoilRootHumus" };

		/// <summary>Called while the scene is being cut, once its ground is painted and sown.</summary>
		public static void Tend(IEnumerable<Terrain> terrains, List<string> notes)
		{
			foreach (Terrain terrain in terrains)
			{
				Clear(terrain, notes);
				Green(terrain, notes);
				EditorUtility.SetDirty(terrain.terrainData);
			}
		}

		/// <summary>Whether nothing at all may grow here: in the hall, and from the end of the road to the moon gate.</summary>
		private static bool Bare(float x, float z)
		{
			float hall = LanternBoughsPlan.HallHalf + 0.6f, dx = x - LanternBoughsPlan.HallAt;
			return dx * dx + z * z < hall * hall || (x > 94.5f && x < 111f && Mathf.Abs(z) < 5.6f);
		}

		private static void Clear(Terrain terrain, List<string> notes)
		{
			TerrainData data = terrain.terrainData;
			DetailPrototype[] kinds = data.detailPrototypes;
			int wide = data.detailWidth, deep = data.detailHeight;
			Vector3 origin = terrain.transform.position, size = data.size;
			var taken = new List<string>();
			for (int layer = 0; layer < kinds.Length; layer++)
			{
				string name = kinds[layer].prototype != null ? kinds[layer].prototype.name : kinds[layer].prototypeTexture != null ? kinds[layer].prototypeTexture.name : "";
				bool bush = name.Contains("Bush");
				int[,] grown = data.GetDetailLayer(0, 0, wide, deep, layer);
				bool changed = false;
				for (int j = 0; j < deep; j++)
				{
					for (int i = 0; i < wide; i++)
					{
						if (grown[j, i] == 0 || (!bush && !Bare(origin.x + (i + 0.5f) / wide * size.x, origin.z + (j + 0.5f) / deep * size.z))) continue;
						grown[j, i] = 0;
						changed = true;
					}
				}
				if (changed) data.SetDetailLayer(0, 0, layer, grown);
				if (bush) taken.Add(name);
			}
			notes.Add($"Growth: {kinds.Length} kinds; taken out everywhere: {string.Join(", ", taken)}.");
		}

		private static void Green(Terrain terrain, List<string> notes)
		{
			TerrainData data = terrain.terrainData;
			TerrainLayer[] layers = data.terrainLayers;
			int moss = Array.FindIndex(layers, layer => layer != null && layer.name == Moss);
			if (moss < 0)
			{
				notes.Add($"The ground has no {Moss}, so it keeps its leaves: {string.Join(", ", layers.Where(l => l != null).Select(l => l.name))}.");
				return;
			}
			int[] litter = Enumerable.Range(0, layers.Length).Where(k => layers[k] != null && Litter.Contains(layers[k].name)).ToArray();
			int wide = data.alphamapWidth, deep = data.alphamapHeight;
			float[,,] painted = data.GetAlphamaps(0, 0, wide, deep);
			Vector3 origin = terrain.transform.position, size = data.size;
			for (int j = 0; j < deep; j++)
			{
				for (int i = 0; i < wide; i++)
				{
					float x = origin.x + (i + 0.5f) / wide * size.x, z = origin.z + (j + 0.5f) / deep * size.z;
					float share = Mathf.Clamp01(0.86f + 0.35f * BoughDice.Noise(x * 0.16f, 3f, z * 0.16f));
					foreach (int k in litter)
					{
						float moved = painted[j, i, k] * share;
						painted[j, i, k] -= moved;
						painted[j, i, moss] += moved;
					}
				}
			}
			data.SetAlphamaps(0, 0, painted);
			notes.Add($"Moss laid over {litter.Length} kinds of litter.");
		}
	}
}
