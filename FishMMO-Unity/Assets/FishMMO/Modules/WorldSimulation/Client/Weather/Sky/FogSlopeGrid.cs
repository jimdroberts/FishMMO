using UnityEngine;

namespace FishMMO.Client
{
	/// <summary>
	/// How steeply the ground a fog lies on can rise round each block of a terrain map, for the cloud march to leap the
	/// air over the fog's top (<c>_FishFogSlope</c>, read with the map's own rect).
	/// </summary>
	/// <remarks>
	/// <para>
	/// The fog's shell reaches up to the highest a fog's top can stand anywhere in view, so a fog a few metres deep in a
	/// valley is walked through a kilometre of air under a mountain's height. The march leaps that air: the fog's top
	/// cannot stand higher than the ground under a point plus the fog's depth and fade, and the ground cannot rise
	/// faster than the slope here, so the way a ray can go before it could meet the fog is known. One slope for the
	/// whole map was the steepest cliff on it — fifteen metres a metre on the scenes we have — and leapt almost nothing;
	/// one per block answers only to the ground near it.
	/// </para>
	/// <para>
	/// Each block's value holds over the block and one block round it, so a leap that starts in a block and goes no
	/// further across than one block (<see cref="Radius"/>) is covered by it. A bound, never an estimate: between four
	/// texels bilinear rises along each axis by no more than the steepest neighbouring pair on that axis, so across by
	/// no more than √2 times the steepest pair; the higher of the map's two grounds rises no faster than the faster of
	/// them; and where the shaders ease the map to sea level at its edge (<see cref="EdgeEase"/>, FishFogGround) the
	/// highest ground over the ease's width is added.
	/// </para>
	/// </remarks>
	public sealed class FogSlopeGrid
	{
		/// <summary>Texels of the terrain map to a block.</summary>
		public const int BlockTexels = 8;
		/// <summary>How much of the map's width the shaders ease its ground to sea level over at each edge (FishFogGround).</summary>
		public const float EdgeEase = 0.08f;

		private static readonly int SlopeId = Shader.PropertyToID("_FishFogSlope");

		private Texture2D texture;
		private ushort[] pending;
		private int pendingBlocks;

		/// <summary>How far across a leap on a fine block's slope can go, m: one fine block (a coarse one's goes <see cref="CoarseFactor"/> times as far); 0 while there is no grid.</summary>
		public float Radius { get; private set; }

		/// <summary>Fine blocks to a coarse one, across: the coarse tier's blocks, and its reach, are this many times the fine.</summary>
		public const int CoarseFactor = 4;

		/// <summary>
		/// The blocks' slopes, m per m, packed as RGBA halves, one texel a fine block, for a map of <paramref name="n"/>²
		/// texels <paramref name="texel"/> m apart whose two grounds are <paramref name="ground"/> and
		/// <paramref name="pooled"/>: r the fine block's (good for one fine block round it), g the coarse block's it lies in
		/// (good for one coarse block round that), b the whole map's (good anywhere). A leap takes whichever of the three
		/// goes furthest. Safe on a worker.
		/// </summary>
		public static ushort[] Build(float[] ground, float[] pooled, int n, float texel, out int blocks)
		{
			blocks = Mathf.Max(1, (n + BlockTexels - 1) / BlockTexels);
			// The steepest pair each texel is part of.
			var steep = new float[n * n];
			for (int z = 0; z < n; z++)
			{
				for (int x = 0; x < n; x++)
				{
					int i = z * n + x;
					if (x + 1 < n)
					{
						float d = Mathf.Max(Mathf.Abs(ground[i + 1] - ground[i]), Mathf.Abs(pooled[i + 1] - pooled[i]));
						steep[i] = Mathf.Max(steep[i], d);
						steep[i + 1] = Mathf.Max(steep[i + 1], d);
					}
					if (z + 1 < n)
					{
						float d = Mathf.Max(Mathf.Abs(ground[i + n] - ground[i]), Mathf.Abs(pooled[i + n] - pooled[i]));
						steep[i] = Mathf.Max(steep[i], d);
						steep[i + n] = Mathf.Max(steep[i + n], d);
					}
				}
			}
			float[] fine = Blocks(steep, ground, pooled, n, texel, BlockTexels, out _);
			float[] coarse = Blocks(steep, ground, pooled, n, texel, BlockTexels * CoarseFactor, out int coarseBlocks);
			float whole = Blocks(steep, ground, pooled, n, texel, n * 4, out _)[0];
			var halves = new ushort[blocks * blocks * 4];
			for (int bz = 0; bz < blocks; bz++)
			{
				for (int bx = 0; bx < blocks; bx++)
				{
					int i = bz * blocks + bx;
					int c = Mathf.Min(coarseBlocks - 1, bz / CoarseFactor) * coarseBlocks + Mathf.Min(coarseBlocks - 1, bx / CoarseFactor);
					halves[i * 4] = HalfUp(fine[i]);
					halves[i * 4 + 1] = HalfUp(coarse[c]);
					halves[i * 4 + 2] = HalfUp(whole);
					halves[i * 4 + 3] = HalfUp(0f);
				}
			}
			return halves;
		}

		/// <summary>Each block's slope bound, good for one block round it (see the class remarks).</summary>
		private static float[] Blocks(float[] steep, float[] ground, float[] pooled, int n, float texel, int block, out int blocks)
		{
			blocks = Mathf.Max(1, (n + block - 1) / block);
			float ease = Mathf.Max(1f, EdgeEase * n * texel);
			int band = Mathf.CeilToInt(EdgeEase * n) + 1;
			var result = new float[blocks * blocks];
			for (int bz = 0; bz < blocks; bz++)
			{
				for (int bx = 0; bx < blocks; bx++)
				{
					// The block and one round it, and a texel more for the pair a point at its edge lies between.
					int x0 = Mathf.Max(0, (bx - 1) * block - 1), x1 = Mathf.Min(n - 1, (bx + 2) * block);
					int z0 = Mathf.Max(0, (bz - 1) * block - 1), z1 = Mathf.Min(n - 1, (bz + 2) * block);
					float steepest = 0f, highest = 0f;
					for (int z = z0; z <= z1; z++)
					{
						for (int x = x0; x <= x1; x++)
						{
							int i = z * n + x;
							steepest = Mathf.Max(steepest, steep[i]);
							highest = Mathf.Max(highest, Mathf.Max(ground[i], pooled[i]));
						}
					}
					bool eased = x0 < band || z0 < band || x1 >= n - band || z1 >= n - band;
					result[bz * blocks + bx] = 1.4143f * steepest / Mathf.Max(1e-3f, texel) + (eased ? highest / ease : 0f);
				}
			}
			return result;
		}

		/// <summary>A half rounded up, so it never says less than the bound.</summary>
		private static ushort HalfUp(float value)
		{
			ushort half = Mathf.FloatToHalf(value);
			if (Mathf.HalfToFloat(half) < value)
			{
				half++;
			}
			return half;
		}

		/// <summary>Holds built blocks for <see cref="Upload"/> (from a worker's result, on the main thread).</summary>
		public void Hold(ushort[] halves, int blocks, float radius)
		{
			pending = halves;
			pendingBlocks = blocks;
			Radius = radius;
		}

		/// <summary>Uploads what <see cref="Hold"/> was given, if anything.</summary>
		public void Upload()
		{
			if (pending == null)
			{
				return;
			}
			if (texture == null || texture.width != pendingBlocks)
			{
				Release();
				texture = new Texture2D(pendingBlocks, pendingBlocks, TextureFormat.RGBAHalf, false, true)
				{
					name = "Fog Slope Grid",
					filterMode = FilterMode.Point,
					wrapMode = TextureWrapMode.Clamp,
					hideFlags = HideFlags.DontSave,
				};
			}
			texture.SetPixelData(pending, 0);
			texture.Apply(false, false);
			pending = null;
		}

		/// <summary>Binds the grid, with the terrain map it was built from.</summary>
		public void Publish()
		{
			if (texture != null)
			{
				Shader.SetGlobalTexture(SlopeId, texture);
			}
		}

		/// <summary>Whether there is a grid to publish.</summary>
		public bool Ready => texture != null;

		public void Release()
		{
			if (texture != null)
			{
				if (Application.isPlaying) Object.Destroy(texture); else Object.DestroyImmediate(texture);
				texture = null;
			}
		}
	}
}
