using System;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// The lie of the land under the Lantern Boughs, metres. A ravine nobody sees the floor of lies under the run; east of
	/// it a hill of roots carries the seed glade, the hollow, the root hall and the moon gate. The way runs along +x.
	/// Nothing here asks the engine for anything, so it can be worked out on any thread and outside it.
	/// </summary>
	internal static class LanternBoughsLand
	{
		/// <summary>How wide and long the scene is.</summary>
		public const float SizeMetres = 512f;

		/// <summary>All of it stands this far over the sea's level, or the sea would lie in the ravine.</summary>
		public const float Up = 40f;

		/// <summary>The ravine's floor, and where the blight's fog over it closes for good.</summary>
		public const float Floor = Up - 32f, Fog = Up - 13f;

		/// <summary>Where the hill begins and ends along the way.</summary>
		public const float HillFrom = -35.5f, HillTo = 109f;

		private static readonly Vector2[] levels =
		{
			new Vector2(-24f, 5.6f), new Vector2(-21f, 5.4f), new Vector2(13f, 5.4f), new Vector2(18f, 5.0f), new Vector2(46f, 4.2f), new Vector2(51f, 3.8f), new Vector2(70f, 3.6f), new Vector2(84f, 1.3f),
		};

		/// <summary>Half the hill's level width along the way.</summary>
		private static readonly Vector2[] widths =
		{
			new Vector2(-36f, 5f), new Vector2(-28f, 7f), new Vector2(-18f, 12f), new Vector2(13f, 13f), new Vector2(19f, 12f), new Vector2(45f, 13f), new Vector2(60f, 16f), new Vector2(72f, 11f), new Vector2(84f, 8f), new Vector2(109f, 8f),
		};

		public static float Smooth(float t)
		{
			t = Math.Min(1f, Math.Max(0f, t));
			return t * t * (3f - 2f * t);
		}

		private static float Read(Vector2[] line, float x)
		{
			if (x <= line[0].x) return line[0].y;
			for (int i = 1; i < line.Length; i++)
			{
				if (x > line[i].x) continue;
				return line[i - 1].y + (line[i].y - line[i - 1].y) * Smooth((x - line[i - 1].x) / (line[i].x - line[i - 1].x));
			}
			return line[line.Length - 1].y;
		}

		/// <summary>The height of the way at <paramref name="x"/>, over the hill's foot.</summary>
		public static float Along(float x) => Up + Read(levels, x);

		public static float HalfWidth(float x) => Read(widths, x);

		private static float Roll(float x, float z) => (float)(Math.Sin(x * 0.043f + 1.3f) * Math.Cos(z * 0.037f - 0.6f) + 0.5 * Math.Sin(x * 0.101f - z * 0.083f + 2.1f));

		/// <summary>The height of the ground.</summary>
		public static float Height(float x, float z)
		{
			float away = Math.Abs(z), along = Along(x), top = along;
			// The hollow is a bowl: its rim rises where the ferns stand.
			float hollow = Smooth((x - 19f) / 5f) * Smooth((46f - x) / 5f);
			top += hollow * (1.0f * Smooth((away - 3.5f) / 5.5f) + 1.6f * Smooth((away - 9.5f) / 3f));
			// Everywhere else the ground swells a little where the walls of roots stand.
			top += (1f - hollow) * 0.9f * Smooth((away - HalfWidth(x) + 3f) / 4f) * Smooth((x + 26f) / 6f) * Smooth((84f - x) / 10f);
			float out1 = away - HalfWidth(x), out2 = HillFrom - x, out3 = x - HillTo;
			float beyond = Math.Max(out1, Math.Max(out2 * 1.6f, out3 * 1.3f));
			float floor = Floor + 3f * Roll(x, z);
			return top + (floor - top) * Smooth(beyond / 19f);
		}
	}
}
