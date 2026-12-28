#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The lines on which pieces of rock meet: every cave and cliff piece, whatever its shape, runs into them at its cell's
	/// edges, so any two lie together without a gap and with the same light on both sides.
	/// </summary>
	/// <remarks>
	/// Between every second of its samples, <see cref="Step"/> apart, every line is straight, as the triangles are: so no corner
	/// of one piece lies beside the middle of another's edge. Light pieces have the same line, as one room may be drawn whole
	/// beside a light one.
	/// </remarks>
	internal static class RockProfile
	{
		public const float Step = 0.625f, Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Under = Storey - DungeonMesher.Slab;
		private const float Turn = Mathf.PI * 2f / 5f;

		private static float Straight(Func<float, float> line, float at, bool far)
		{
			float step = Step * 2f, from = Mathf.Floor(at / step) * step;
			return Mathf.Lerp(line(from), line(from + step), (at - from) / step);
		}

		/// <summary>How far a wall stands into its cell at the cell's edge, by height. The same again every storey.</summary>
		public static float Wall(float y, bool far = false) => Straight(v => 0.52f + 0.04f * Mathf.Cos(Turn * v) + 0.05f * Mathf.Sin(Turn * 2f * v), y, far);

		public static float WallSlope(float y) => Turn * -0.04f * Mathf.Sin(Turn * y);

		/// <summary>How far a wall stands in where one storey of it ends and the next begins.</summary>
		public static float Joint(float x, bool far = false) => Straight(v => 0.56f + 0.04f * (1f + Mathf.Cos(Turn * v)), x, far);

		public static float JointSlope(float x) => -0.04f * Turn * Mathf.Sin(Turn * x);

		/// <summary>The height of a ceiling along its cell's edge. The same from both ends, as a wall may see it from either.</summary>
		public static float Ceiling(float t, bool far = false) => Straight(v => 4.28f + 0.09f * Mathf.Cos(Turn * 2f * v) + 0.05f * Mathf.Cos(Turn * 3f * v), t, far);

		public static float CeilingSlope(float t) => Turn * (-0.18f * Mathf.Sin(Turn * 2f * t) - 0.15f * Mathf.Sin(Turn * 3f * t));

		// ── Noise ─────────────────────────────────────────────────────

		public static float Hash(int x, int y, int seed)
		{
			unchecked
			{
				uint h = (uint)(x * 374761393 + y * 668265263) + (uint)seed * 2246822519u;
				h = (h ^ h >> 13) * 1274126177u;
				return ((h ^ h >> 16) & 0xFFFF) / 65535f;
			}
		}

		/// <summary>Smooth noise, 0 to 1.</summary>
		public static float Noise(float x, float y, int seed)
		{
			int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
			float fx = x - ix, fy = y - iy;
			fx = fx * fx * (3f - 2f * fx);
			fy = fy * fy * (3f - 2f * fy);
			return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx), Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx), fy);
		}

		/// <summary>Broken blocks, 0 to 1: every block a face of its own, a little tilted.</summary>
		public static float Blocks(float x, float y, int seed)
		{
			int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), bx = 0, by = 0;
			float best = 100f, cx = 0f, cy = 0f;
			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					float px = ix + i + 0.15f + 0.7f * Hash(ix + i, iy + j, seed), py = iy + j + 0.15f + 0.7f * Hash(ix + i, iy + j, seed + 1);
					float d = (px - x) * (px - x) + (py - y) * (py - y);
					if (d < best)
					{
						best = d;
						bx = ix + i;
						by = iy + j;
						cx = px;
						cy = py;
					}
				}
			}
			float tilt = (x - cx) * (Hash(bx, by, seed + 2) - 0.5f) + (y - cy) * (Hash(bx, by, seed + 3) - 0.5f);
			return Mathf.Clamp01(0.15f + 0.7f * Hash(bx, by, seed + 4) + tilt * 0.9f);
		}

		public static float Smooth(float from, float to, float x)
		{
			float t = Mathf.Clamp01((x - from) / (to - from));
			return t * t * (3f - 2f * t);
		}
	}
}
#endif
