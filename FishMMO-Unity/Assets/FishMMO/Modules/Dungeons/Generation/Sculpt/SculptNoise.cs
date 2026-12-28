using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Smooth noise from a table of whole-number hashes: the same on every machine, and quick enough for a room in a browser.</summary>
	internal static class SculptNoise
	{
		private const int Size = 4096, Mask = Size - 1;
		private static readonly float[] table = Fill();

		private static float[] Fill()
		{
			var made = new float[Size];
			for (int i = 0; i < Size; i++)
			{
				made[i] = (DungeonRandom.Mix(0x5C17UL, (ulong)i) >> 40) / 16777216f;
			}
			return made;
		}

		public static float Hash(int x, int y, int z, int seed)
		{
			unchecked
			{
				int h = x * 1619 + y * 31337 + z * 6971 + seed * 1013;
				h ^= h >> 13;
				h = h * 60493 ^ h >> 9;
				return table[(h ^ h >> 15) & Mask];
			}
		}

		private static int Floor(float v)
		{
			int i = (int)v;
			return v < i ? i - 1 : i;
		}

		/// <summary>0 to 1 over the plane.</summary>
		public static float Flat(float x, float z, int seed)
		{
			int ix = Floor(x), iz = Floor(z);
			float fx = x - ix, fz = z - iz;
			fx = fx * fx * (3f - 2f * fx);
			fz = fz * fz * (3f - 2f * fz);
			float a = Hash(ix, 0, iz, seed), b = Hash(ix + 1, 0, iz, seed), c = Hash(ix, 0, iz + 1, seed), d = Hash(ix + 1, 0, iz + 1, seed);
			float low = a + (b - a) * fx, high = c + (d - c) * fx;
			return low + (high - low) * fz;
		}

		/// <summary>0 to 1 in space.</summary>
		public static float Solid(float x, float y, float z, int seed)
		{
			int ix = Floor(x), iy = Floor(y), iz = Floor(z);
			float fx = x - ix, fy = y - iy, fz = z - iz;
			fx = fx * fx * (3f - 2f * fx);
			fy = fy * fy * (3f - 2f * fy);
			fz = fz * fz * (3f - 2f * fz);
			float a = Hash(ix, iy, iz, seed), b = Hash(ix + 1, iy, iz, seed), c = Hash(ix, iy, iz + 1, seed), d = Hash(ix + 1, iy, iz + 1, seed);
			float low = a + (b - a) * fx, high = c + (d - c) * fx, under = low + (high - low) * fz;
			a = Hash(ix, iy + 1, iz, seed);
			b = Hash(ix + 1, iy + 1, iz, seed);
			c = Hash(ix, iy + 1, iz + 1, seed);
			d = Hash(ix + 1, iy + 1, iz + 1, seed);
			low = a + (b - a) * fx;
			high = c + (d - c) * fx;
			return under + (low + (high - low) * fz - under) * fy;
		}

		/// <summary>Broken blocks, 0 to 1: the plane split into cells of about 1 across, each with a height of its own.</summary>
		public static float Blocks(float x, float z, int seed, out float edge)
		{
			int ix = Floor(x), iz = Floor(z), bx = 0, bz = 0;
			float best = 100f, next = 100f;
			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					float dx = ix + i + 0.15f + 0.7f * Hash(ix + i, 1, iz + j, seed) - x, dz = iz + j + 0.15f + 0.7f * Hash(ix + i, 2, iz + j, seed) - z, d = dx * dx + dz * dz;
					if (d < best)
					{
						next = best;
						best = d;
						bx = ix + i;
						bz = iz + j;
					}
					else if (d < next)
					{
						next = d;
					}
				}
			}
			edge = next - best;
			return Hash(bx, 3, bz, seed);
		}

		/// <summary>
		/// Smooth noise in whole numbers, 0 to 65535, for places counted in units and hills so many units apart: what is walked on
		/// is made of it, so it is the same to the bit on every processor.
		/// </summary>
		public static int Whole(int x, int z, int every, int seed)
		{
			int ix = Down(x, every), iz = Down(z, every);
			long fx = (long)(x - ix * every) * 4096 / every, fz = (long)(z - iz * every) * 4096 / every;
			fx = fx * fx * (12288 - 2 * fx) >> 24;
			fz = fz * fz * (12288 - 2 * fz) >> 24;
			long a = Sixteen(ix, iz, seed), b = Sixteen(ix + 1, iz, seed), c = Sixteen(ix, iz + 1, seed), d = Sixteen(ix + 1, iz + 1, seed);
			long low = a * 4096 + (b - a) * fx, high = c * 4096 + (d - c) * fx;
			return (int)(low * 4096 + (high - low) * fz >> 24);
		}

		private static int Down(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;

		private static long Sixteen(int x, int z, int seed) => (long)(DungeonRandom.Mix((ulong)(uint)seed, (ulong)(uint)x << 32 | (uint)z) >> 48);

		public static float Smooth(float from, float to, float x)
		{
			float t = (x - from) / (to - from);
			t = t < 0f ? 0f : t > 1f ? 1f : t;
			return t * t * (3f - 2f * t);
		}

		/// <summary>The lesser of two, rounded over <paramref name="k"/> metres where they are near each other.</summary>
		public static float Least(float a, float b, float k)
		{
			if (k < 0.001f)
			{
				return a < b ? a : b;
			}
			float h = k - (a > b ? a - b : b - a);
			return (a < b ? a : b) - (h > 0f ? h * h * 0.25f / k : 0f);
		}

		public static float Most(float a, float b, float k) => -Least(-a, -b, k);
	}
}
