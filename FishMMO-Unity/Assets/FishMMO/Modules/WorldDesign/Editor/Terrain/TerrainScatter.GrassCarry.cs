using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using FishMMO.Shared.Biomes;

namespace FishMMO.Shared.WorldDesign
{
	/// <summary>
	/// How much grass a ground can carry: the limit on what a cell's carpets add up to, by the ground they stand on
	/// (<see cref="TerrainTextureLayer.GrassCarry"/>).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Each carpet is authored on its own, so three sparse grasses on one ground add up to a lawn, and a carpet's ramp reaches a
	/// little way onto the neighbouring ground. Dune sand came out evenly covered from edge to edge: no bare sand anywhere, which
	/// is what makes a desert read as a meadow drawn in another colour. The limit is the ground's, so it holds for the sum
	/// whatever grows there and wherever it came from.
	/// </para>
	/// <para>
	/// Under <see cref="SparsePatch"/> a ground's grass does not thin evenly: it stands in patches about that thick with nothing
	/// between them, and a lower carry means fewer patches. Dry country looks like that, because the plants take the water from
	/// the ground around them.
	/// </para>
	/// <para>
	/// A function of the scene's seed, the world position and the painted ground, like every other part of a carpet: a tile's
	/// edge does not show and a second run writes the same grass. A scene with no limited ground is written exactly as before.
	/// </para>
	/// </remarks>
	public static partial class TerrainScatter
	{
		/// <summary>The coverage inside a sparse ground's patches, the least a patch is drawn with.</summary>
		public const float SparsePatch = 0.35f;
		/// <summary>The size of a sparse ground's patches and the gaps between them, metres.</summary>
		public const float SparsePatchMetres = 12f;
		/// <summary>Half the soft edge of a patch, in the patch noise's own units.</summary>
		private const float SparseEdge = 0.04f;

		/// <summary>
		/// The patch noise's level that a given share of the world stands above: share, then level. The noise is two value
		/// noises summed, so it bunches around a half and a share cannot be read off as a level directly.
		/// </summary>
		private static readonly float[] SparseShares = { 0f, 0.05f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 0.95f, 1f };
		private static readonly float[] SparseLevels = { 0.86f, 0.774f, 0.721f, 0.651f, 0.596f, 0.547f, 0.5f, 0.453f, 0.404f, 0.35f, 0.279f, 0.226f, 0.007f };

		/// <summary>The seed of a scene's sparse-ground patches.</summary>
		public static uint SparseSeed(uint sceneSeed) => Mix(sceneSeed ^ 0x51A7C0DEu);

		/// <summary>
		/// The most coverage the carpets of one place may add up to: 1 on ground with no limit, the carry itself where it is at
		/// least <see cref="SparsePatch"/>, and patches of that averaging to the carry where it is less.
		/// </summary>
		/// <param name="carry">What the ground carries there, 0..1 (<see cref="MixCarry"/>).</param>
		/// <param name="seed">The scene's <see cref="SparseSeed"/>.</param>
		public static float GrassLimit(float carry, uint seed, float worldX, float worldZ)
		{
			if (carry >= SparsePatch)
			{
				return Mathf.Min(1f, carry);
			}
			if (carry <= 0f)
			{
				return 0f;
			}
			float share = carry / SparsePatch;
			int upper = 1;
			while (upper < SparseShares.Length - 1 && SparseShares[upper] < share)
			{
				upper++;
			}
			float along = (share - SparseShares[upper - 1]) / (SparseShares[upper] - SparseShares[upper - 1]);
			float level = Mathf.Lerp(SparseLevels[upper - 1], SparseLevels[upper], along);
			float x = worldX / SparsePatchMetres;
			float z = worldZ / SparsePatchMetres;
			float noise = 0.65f * ValueNoise(seed, x, z) + 0.35f * ValueNoise(Mix(seed ^ 0x5BD1E995u), x * 2.03f + 0.37f, z * 2.03f + 0.71f);
			float t = Mathf.Clamp01((noise - level + SparseEdge) / (2f * SparseEdge));
			return SparsePatch * t * t * (3f - 2f * t);
		}

		/// <summary>
		/// What a place's mixed grounds carry between them: each one's carry weighted by the square of its painted weight, so the
		/// ground that is seen there decides and a trace of a neighbour's soil does not bring the neighbour's grass.
		/// </summary>
		/// <param name="weightSquares">The sum of the squared weights.</param>
		/// <param name="carried">The sum of each squared weight times its ground's carry.</param>
		public static float MixCarry(float weightSquares, float carried) => weightSquares > 0f ? Mathf.Clamp01(carried / weightSquares) : 1f;

		/// <summary>
		/// What the tile's ground carries at every alphamap texel (<see cref="Workspace.GrassCarry"/>), or null when no ground of
		/// the palette has a limit.
		/// </summary>
		/// <remarks>
		/// Two biomes may share one painted layer and limit it differently. There the limit follows the biomes' own shares of
		/// the place, so it passes smoothly from one to the other, as the layer's rules do.
		/// </remarks>
		private static void ReadGrassCarry(SceneTerrainPalette palette, SceneBiomeField field, TileFrame frame, float[,,] maps, Workspace work)
		{
			work.GrassCarry = null;
			if (maps == null)
			{
				return;
			}
			int biomes = field.Biomes.Count;
			int layers = Mathf.Min(palette.Layers.Count, maps.GetLength(2));
			// Per layer: what each biome on it lets it carry, or one figure where they agree.
			var byLayer = new Dictionary<int, float>[layers];
			bool limited = false;
			foreach (SceneTerrainPalette.Entry entry in palette.Entries)
			{
				if (entry.Source == null || entry.LayerIndex < 0 || entry.LayerIndex >= layers)
				{
					continue;
				}
				Dictionary<int, float> own = byLayer[entry.LayerIndex] ??= new Dictionary<int, float>();
				float carry = entry.Source.GrassCarry;
				// One biome with the ground in two slots: the more generous of them.
				own[entry.BiomeIndex] = own.TryGetValue(entry.BiomeIndex, out float other) ? Mathf.Max(other, carry) : carry;
				limited |= carry < 1f;
			}
			if (!limited)
			{
				return;
			}
			var one = new float[layers];
			var mixed = new KeyValuePair<int, float>[layers][];
			for (int l = 0; l < layers; l++)
			{
				one[l] = 1f;
				if (byLayer[l] == null)
				{
					continue;
				}
				float least = 1f, most = 0f;
				foreach (float carry in byLayer[l].Values)
				{
					least = Mathf.Min(least, carry);
					most = Mathf.Max(most, carry);
				}
				one[l] = most;
				if (least < most)
				{
					mixed[l] = new KeyValuePair<int, float>[byLayer[l].Count];
					((ICollection<KeyValuePair<int, float>>)byLayer[l]).CopyTo(mixed[l], 0);
					System.Array.Sort(mixed[l], (a, b) => a.Key.CompareTo(b.Key));
				}
			}

			int res = frame.AlphaResolution;
			float[] grid = work.GrassCarry = new float[res * res];
			float step = 1f / (res - 1);
			Parallel.For(0, res, Workers, () => new float[Mathf.Max(1, biomes)], (y, _, weights) =>
			{
				float worldZ = frame.Origin.z + y * step * frame.Size.z;
				for (int x = 0; x < res; x++)
				{
					bool read = false;
					float squares = 0f, carried = 0f;
					for (int l = 0; l < layers; l++)
					{
						float w = maps[y, x, l];
						if (w <= 0f)
						{
							continue;
						}
						float carry = one[l];
						if (mixed[l] != null && biomes > 0)
						{
							if (!read)
							{
								field.WeightsAt(frame.Origin.x + x * step * frame.Size.x, worldZ, weights);
								read = true;
							}
							float sum = 0f, part = 0f;
							foreach (KeyValuePair<int, float> biome in mixed[l])
							{
								sum += weights[biome.Key];
								part += weights[biome.Key] * biome.Value;
							}
							if (sum > 0f)
							{
								carry = part / sum;
							}
						}
						squares += w * w;
						carried += w * w * carry;
					}
					grid[y * res + x] = MixCarry(squares, carried);
				}
				return weights;
			}, _ => { });
		}

		/// <summary>
		/// The limit on every detail cell of the tile (<see cref="Workspace.CarpetLimit"/>), or null when its ground has none.
		/// </summary>
		private static void LimitCells(TileFrame frame, Workspace work, int resolution)
		{
			work.CarpetLimit = null;
			float[] grid = work.GrassCarry;
			if (grid == null)
			{
				return;
			}
			var limits = new float[resolution * resolution];
			uint seed = work.SparseSeed;
			Parallel.For(0, resolution, Workers, j =>
			{
				float v = (j + 0.5f) / resolution;
				float worldZ = frame.Origin.z + v * frame.Size.z;
				for (int i = 0; i < resolution; i++)
				{
					float u = (i + 0.5f) / resolution;
					limits[j * resolution + i] = GrassLimit(Bilinear(grid, frame.AlphaResolution, u, v), seed, frame.Origin.x + u * frame.Size.x, worldZ);
				}
			});
			work.CarpetLimit = limits;
		}
	}
}
