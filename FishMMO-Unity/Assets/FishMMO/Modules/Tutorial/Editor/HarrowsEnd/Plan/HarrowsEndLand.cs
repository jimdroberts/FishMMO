using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// The lie of the land at Harrow's End, metres. The way runs along +x, from the roofs in the west down to the river in
	/// the east. Nothing here asks the engine for anything, so it can be worked out on any thread and outside it.
	/// </summary>
	internal static class HarrowsEndLand
	{
		/// <summary>How wide and long the scene is.</summary>
		public const float SizeMetres = 512f;

		/// <summary>The river's surface.</summary>
		public const float Water = 0f;

		/// <summary>Half the river's width, and how deep it is in the middle.</summary>
		private const float RiverHalf = 30f, RiverDeep = 5f;

		/// <summary>The height of the ground along the way: a level for each house, falling between them.</summary>
		private static readonly Vector2[] levels =
		{
			new Vector2(-150f, 9.4f), new Vector2(-133f, 8.0f), new Vector2(-103f, 8.0f), new Vector2(-100.5f, 7.6f), new Vector2(-89.5f, 7.6f), new Vector2(-87f, 7.2f),
			new Vector2(-78f, 7.2f), new Vector2(-75.5f, 6.8f), new Vector2(-64.5f, 6.8f), new Vector2(-60f, 6.3f), new Vector2(-49f, 6.3f), new Vector2(-44.5f, 5.8f),
			new Vector2(-24f, 5.6f), new Vector2(-21f, 5.4f), new Vector2(13f, 5.4f), new Vector2(18f, 5.0f), new Vector2(46f, 4.2f), new Vector2(51f, 3.8f), new Vector2(70f, 3.6f),
			new Vector2(84f, 1.3f), new Vector2(200f, 1.3f),
		};

		/// <summary>A level spot dug or filled for a building that stands off the way.</summary>
		public struct Pad
		{
			public float X, Z, HalfX, HalfZ, Y;
		}

		private static float Smooth(float t)
		{
			t = Math.Min(1f, Math.Max(0f, t));
			return t * t * (3f - 2f * t);
		}

		/// <summary>The height of the way at <paramref name="x"/>.</summary>
		public static float Along(float x)
		{
			if (x <= levels[0].x) return levels[0].y;
			for (int i = 1; i < levels.Length; i++)
			{
				if (x > levels[i].x) continue;
				float t = Smooth((x - levels[i - 1].x) / (levels[i].x - levels[i - 1].x));
				return levels[i - 1].y + (levels[i].y - levels[i - 1].y) * t;
			}
			return levels[levels.Length - 1].y;
		}

		/// <summary>The middle of the river at <paramref name="z"/>: straight before the pier, then winding on out of sight both ways.</summary>
		public static float RiverMiddle(float z)
		{
			float bends = Smooth(Math.Abs(z) / 80f);
			return 127f + bends * (38f * (float)Math.Sin(z * 0.0088f) + 5f * (float)Math.Sin(z * 0.041f + 0.4f));
		}

		/// <summary>How far a point is from the river's middle, across it; negative on the village's side.</summary>
		public static float AcrossRiver(float x, float z)
		{
			float slope = (RiverMiddle(z + 1f) - RiverMiddle(z - 1f)) * 0.5f;
			return (x - RiverMiddle(z)) / (float)Math.Sqrt(1f + slope * slope);
		}

		private static float Roll(float x, float z)
		{
			return (float)(Math.Sin(x * 0.021f + 1.3f) * Math.Cos(z * 0.017f - 0.6f) + 0.45 * Math.Sin(x * 0.049f - z * 0.037f + 2.1f));
		}

		/// <summary>The ground before any level spot is cut into it.</summary>
		private static float Open(float x, float z)
		{
			float away = Math.Abs(z), along = Along(x);
			// The village lies on a low spur: the fields fall a little to both sides, then rise to the hills round about.
			float fields = along + Smooth((away - 20f) / 60f) * (1.6f * Roll(x, z) - 0.8f);
			float far = Math.Max(Math.Max(away - 130f, -x - 150f), 0f), across = AcrossRiver(x, z);
			// The valley stays open where the river comes and goes.
			fields += (34f * Smooth(far / 260f) + 10f * Smooth(far / 120f) * (0.5f + 0.5f * Roll(x * 0.7f, z * 0.7f))) * Smooth((-across - 50f) / 200f);
			if (across > 0f)
			{
				// Beyond the river: a low shore, then the hill the towers stand on.
				float land = across - RiverHalf;
				float knoll = (float)Math.Exp(-z * z / 9800f);
				fields = 1.2f + (4f + 7f * knoll) * Smooth((land - 8f) / 70f) + 24f * (0.6f + 0.3f * Roll(x * 0.4f, z * 0.4f)) * Smooth((land - 90f) / 260f) + 0.8f * Roll(x, z) * Smooth(land / 40f);
			}
			// Far off the country rises in long hills, so that the horizon is no table's edge.
			float beyond = Math.Max(away, Math.Abs(x));
			if (beyond > 420f)
			{
				float ridge = 0.5f + 0.5f * (float)(Math.Sin(x * 0.0051f + 1.1f + 0.8 * Math.Sin(z * 0.0023f)) * Math.Cos(z * 0.0043f - 0.4f));
				fields += (22f + 80f * Smooth((beyond - 800f) / 1800f)) * ridge * Smooth((beyond - 420f) / 700f) * Smooth((Math.Abs(across) - 70f) / 480f);
			}
			// The bed, and a bank that runs out into it.
			float bank = Smooth((RiverHalf + 9f - Math.Abs(across)) / 17f);
			return fields + (-RiverDeep - fields) * bank;
		}

		/// <summary>The height of the ground.</summary>
		public static float Height(float x, float z, IReadOnlyList<Pad> pads)
		{
			float y = Open(x, z);
			if (pads == null) return y;
			for (int i = 0; i < pads.Count; i++)
			{
				Pad pad = pads[i];
				float outside = Math.Max(Math.Max(Math.Abs(x - pad.X) - pad.HalfX, Math.Abs(z - pad.Z) - pad.HalfZ), 0f);
				if (outside < 4f) y += (pad.Y - y) * (1f - Smooth(outside / 4f));
			}
			return y;
		}

		/// <summary>The height where nothing is cut or filled: what a building off the way is set on.</summary>
		public static float Natural(float x, float z) => Open(x, z);
	}
}
