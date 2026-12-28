using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The lines a skin has to end on, to the hair: the same as the kit's pieces are cut to. As numbers and not worked out, as
	/// a sine is not the same on every machine.
	/// </summary>
	internal static class SculptLines
	{
		/// <summary>How far a wall of rock stands in at a cell's edge, by height, every quarter of a storey.</summary>
		private static readonly float[] wall = { 0.56f, 0.52f, 0.48f, 0.52f, 0.56f };
		/// <summary>The height of a roof of rock along a cell's edge, from its middle out, every quarter of a cell.</summary>
		private static readonly float[] roof = { 4.42f, 4.19f, 4.32f };
		/// <summary>Where those two meet: out from the middle, and up.</summary>
		private const float CornerOut = 1.9636f, CornerUp = 4.2642f;

		// The cosines of every eighth of a half circle, and of every 15 degrees.
		private static readonly float[] eighths = { 1f, 0.9238795f, 0.7071068f, 0.3826834f, 0f, -0.3826834f, -0.7071068f, -0.9238795f, -1f };
		private static readonly float[] fifteens = { 1f, 0.9659258f, 0.8660254f, 0.7071068f, 0.5f, 0.258819f, 0f };
		private static readonly float[] radii =
		{
			1.68f, 1.74f, 1.9f, 1.96f, 1.82f, 1.7f, 1.66f, 1.78f, 1.98f, 2.06f, 1.88f, 1.72f,
			1.64f, 1.69f, 1.86f, 2.02f, 1.94f, 1.76f, 1.67f, 1.73f, 1.8f, 1.99f, 1.84f, 1.65f,
		};

		public static float Wall(float up)
		{
			float at = up / 1.25f;
			at -= 4f * Mathf.Floor(at * 0.25f);
			int i = Mathf.Clamp((int)at, 0, 3);
			return wall[i] + (wall[i + 1] - wall[i]) * (at - i);
		}

		public static float Roof(float out_)
		{
			float at = Mathf.Min(1.9999f, Mathf.Abs(out_) / 1.25f);
			int i = (int)at;
			return roof[i] + (roof[i + 1] - roof[i]) * (at - i);
		}

		/// <summary>How high an arch is so far out from its middle.</summary>
		public static float Arch(float out_, float half, float spring, float rise)
		{
			float t = out_ / half, left = 1f - t * t;
			return left <= 0f ? spring : spring + rise * Mathf.Sqrt(left);
		}

		/// <summary>
		/// A way through a wall as points (across, up), round from its left foot over its arch to its right foot, and back along
		/// the floor.
		/// </summary>
		public static List<Vector2> Opening(float half, float spring, float rise)
		{
			var line = new List<Vector2> { new Vector2(-half, 0f), new Vector2(-half, spring * 0.25f), new Vector2(-half, spring * 0.5f), new Vector2(-half, spring * 0.75f) };
			for (int i = 0; i <= 8; i++)
			{
				float up = i <= 4 ? eighths[4 - i] : eighths[i - 4];
				line.Add(new Vector2(-half * eighths[i], spring + rise * up));
			}
			line.Add(new Vector2(half, spring * 0.75f));
			line.Add(new Vector2(half, spring * 0.5f));
			line.Add(new Vector2(half, spring * 0.25f));
			line.Add(new Vector2(half, 0f));
			for (int i = 3; i > 0; i--)
			{
				line.Add(new Vector2(-half + half * 2f * i / 4f, 0f));
			}
			return line;
		}

		/// <summary>The hollow of a corridor of rock at its cell's edge, the same way round.</summary>
		public static List<Vector2> Throat()
		{
			var line = new List<Vector2>();
			for (int i = 0; i <= 6; i++)
			{
				line.Add(new Vector2(-DungeonPlan.CellSize * 0.5f + Wall(i * 0.625f), i * 0.625f));
			}
			line.Add(new Vector2(-CornerOut, CornerUp));
			for (int i = -2; i <= 2; i++)
			{
				line.Add(new Vector2(i * 0.625f, Roof(i * 0.625f)));
			}
			line.Add(new Vector2(CornerOut, CornerUp));
			for (int i = 6; i >= 0; i--)
			{
				line.Add(new Vector2(DungeonPlan.CellSize * 0.5f - Wall(i * 0.625f), i * 0.625f));
			}
			for (int i = 2; i >= -2; i--)
			{
				line.Add(new Vector2(i * 0.625f, 0f));
			}
			return line;
		}

		/// <summary>The round of a broken floor as points (x, z) from its cell's middle.</summary>
		public static List<Vector2> Hole()
		{
			var line = new List<Vector2>();
			for (int i = 0; i < radii.Length; i++)
			{
				int q = i / 6, k = i % 6;
				float c = fifteens[k], s = fifteens[6 - k], r = radii[i];
				line.Add(q == 0 ? new Vector2(c * r, s * r) : q == 1 ? new Vector2(-s * r, c * r) : q == 2 ? new Vector2(-c * r, -s * r) : new Vector2(s * r, -c * r));
			}
			return line;
		}
	}
}
