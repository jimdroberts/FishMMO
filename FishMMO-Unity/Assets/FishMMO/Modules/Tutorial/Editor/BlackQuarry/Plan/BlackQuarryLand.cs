using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>
	/// The lie of the land at the Black Quarry, metres. The way runs along +x: from the slaves' terrace in the west over the
	/// lava that has filled the pit, through the ancestors' ring, the fighting pit and the smugglers' cave down to the sea in
	/// the east. The mountain stands north of it. Nothing here asks the engine for anything, so it can be worked out on any
	/// thread and outside it.
	/// </summary>
	internal static class BlackQuarryLand
	{
		/// <summary>How wide and long the scene is.</summary>
		public const float SizeMetres = 512f;

		/// <summary>The sea's surface, the lava's, and the rock under the lava.</summary>
		public const float Water = 0f, Lava = 4.2f, Bed = 3.1f;

		/// <summary>The terrace the first pillar leaves from: its height, its edge over the lava and its other sides.</summary>
		public const float TerraceHigh = 14.7f, TerraceTo = -121f, TerraceFrom = -145f, TerraceHalf = 13f;

		/// <summary>The middle of the mountain, how far its foot reaches, how high it is, and its crater's lip.</summary>
		public const float PeakX = -46f, PeakZ = 148f, PeakFoot = 128f, PeakHigh = 112f, CraterWide = 17f;

		/// <summary>The height of the ground along the way, east of the lava.</summary>
		private static readonly Vector2[] levels =
		{
			new Vector2(-39f, 3.1f), new Vector2(-32f, 5.6f), new Vector2(-24f, 5.6f), new Vector2(-21f, 5.4f), new Vector2(13f, 5.4f), new Vector2(18f, 5.0f), new Vector2(46f, 4.2f),
			new Vector2(51f, 3.8f), new Vector2(70f, 3.6f), new Vector2(83f, 1.3f), new Vector2(87f, 1.22f), new Vector2(90f, 0.1f), new Vector2(96f, -2.4f), new Vector2(110f, -6f), new Vector2(130f, -9f),
		};

		/// <summary>Half the width of the open ground along the way.</summary>
		private static readonly Vector2[] widths =
		{
			new Vector2(-44f, 25f), new Vector2(-33f, 14f), new Vector2(-24f, 11.4f), new Vector2(-18f, 11.4f), new Vector2(13f, 11.4f), new Vector2(16f, 4f), new Vector2(18.6f, 4f), new Vector2(20f, 10.4f),
			new Vector2(44f, 10.4f), new Vector2(46f, 4.6f), new Vector2(50.6f, 5.4f), new Vector2(53f, 14.8f), new Vector2(69f, 14.8f), new Vector2(74f, 12.4f), new Vector2(84f, 17f), new Vector2(94f, 60f), new Vector2(112f, 400f),
		};

		/// <summary>The lava's two ways down from the crater, seen from above, and half their width.</summary>
		public static readonly Vector2[][] Streams =
		{
			new[] { new Vector2(-52f, 132f), new Vector2(-58f, 116f), new Vector2(-55f, 100f), new Vector2(-64f, 82f), new Vector2(-74f, 66f), new Vector2(-71f, 50f), new Vector2(-76f, 36f), new Vector2(-75f, 21f) },
			new[] { new Vector2(-38f, 133f), new Vector2(-28f, 114f), new Vector2(-14f, 100f), new Vector2(-6f, 82f), new Vector2(12f, 68f), new Vector2(34f, 62f), new Vector2(58f, 58f), new Vector2(84f, 54f), new Vector2(101f, 50f) },
		};
		public const float StreamHalf = 2.6f;

		/// <summary>The far shore's huts: how far in from the water, the way their doors look, and where along the shore.</summary>
		private static readonly Vector3[] homesteads =
		{
			new Vector3(9f, 262f, 27f), new Vector3(8.5f, 275f, 8f), new Vector3(21f, 270f, 17f), new Vector3(9.5f, 280f, -9f), new Vector3(22f, 280f, -18f), new Vector3(9f, 290f, -28f), new Vector3(10f, 250f, 49f), new Vector3(10f, 300f, -52f),
		};

		/// <summary>Where a hut of the far shore stands, and the way its door looks.</summary>
		public static int Huts => homesteads.Length;
		public static Vector3 Hut(int number, out float yaw)
		{
			Vector3 home = homesteads[number];
			yaw = home.y;
			float x = Edge(home.z) + home.x;
			return new Vector3(x, Height(x, home.z), home.z);
		}

		/// <summary>Where the far shore's water ends.</summary>
		private static float Edge(float z) => 216f + 9f * (Rough(z * 0.025f + 77f, 3f) - 0.5f) + 5f * (float)Math.Sin(z * 0.03f);

		public static float Smooth(float t)
		{
			t = Math.Min(1f, Math.Max(0f, t));
			return t * t * (3f - 2f * t);
		}

		private static float Table(Vector2[] table, float x, bool eased)
		{
			if (x <= table[0].x) return table[0].y;
			for (int i = 1; i < table.Length; i++)
			{
				if (x > table[i].x) continue;
				float t = (x - table[i - 1].x) / (table[i].x - table[i - 1].x);
				return table[i - 1].y + (table[i].y - table[i - 1].y) * (eased ? Smooth(t) : t);
			}
			return table[table.Length - 1].y;
		}

		/// <summary>The height of the way at <paramref name="x"/>.</summary>
		public static float Along(float x) => Table(levels, x, true);

		/// <summary>Half the width of the open ground at <paramref name="x"/>.</summary>
		public static float Half(float x) => Table(widths, x, false);

		private static float Hash(int x, int z)
		{
			uint h = (uint)x * 374761393u + (uint)z * 668265263u;
			h = (h ^ (h >> 13)) * 1274126177u;
			return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
		}

		/// <summary>Repeatable noise, 0 to 1, that changes over about a metre.</summary>
		public static float Noise(float x, float z)
		{
			int i = (int)Math.Floor(x), k = (int)Math.Floor(z);
			float u = Smooth(x - i), v = Smooth(z - k);
			float a = Hash(i, k) + (Hash(i + 1, k) - Hash(i, k)) * u, b = Hash(i, k + 1) + (Hash(i + 1, k + 1) - Hash(i, k + 1)) * u;
			return a + (b - a) * v;
		}

		/// <summary>Noise of several sizes at once, 0 to 1.</summary>
		private static float Rough(float x, float z)
		{
			return 0.55f * Noise(x, z) + 0.28f * Noise(x * 2.1f + 17f, z * 2.1f - 9f) + 0.17f * Noise(x * 4.3f - 31f, z * 4.3f + 5f);
		}

		/// <summary>How far a point lies outside the pit the lava fills, metres; negative inside it.</summary>
		public static float OutsideLake(float x, float z)
		{
			const float middle = -78.5f, halfX = 44.5f, halfZ = 25f, round = 13f;
			float dx = Math.Abs(x - middle) - halfX + round, dz = Math.Abs(z) - halfZ + round;
			float away = (float)Math.Sqrt(Math.Max(dx, 0f) * Math.Max(dx, 0f) + Math.Max(dz, 0f) * Math.Max(dz, 0f)) + Math.Min(Math.Max(dx, dz), 0f) - round;
			// The terrace's edge is where the plan says; the rest was dug as the rock came.
			return away + (Rough(x * 0.09f + 3f, z * 0.09f) - 0.5f) * 9f * Smooth((Math.Abs(z) - 9f) / 9f);
		}

		/// <summary>How far a point lies beside the open ground east of the lava; negative on it.</summary>
		public static float OutsideWay(float x, float z)
		{
			float beside = Math.Abs(z) - Half(x) + (Rough(x * 0.13f, z * 0.13f + 40f) - 0.5f) * 1.2f * Smooth((x + 34f) / 8f);
			return x > -44f ? beside : Math.Max(beside, -44f - x);
		}

		/// <summary>The quarry's faces: a steep step, a ledge, a steep step, going up from the floor the further out.</summary>
		private static float Faces(float outside, float step, float bench)
		{
			if (outside <= 0f) return 0f;
			float each = bench + 1.3f, on = outside / each;
			int whole = (int)Math.Floor(on);
			return step * (whole + Smooth((on - whole) * each / 1.3f)) + 0.05f * outside;
		}

		private static float Terrace(float x, float z)
		{
			float dx = Math.Max(x - TerraceTo, TerraceFrom - x), dz = Math.Abs(z) - TerraceHalf;
			return Math.Max(dx, dz);
		}

		/// <summary>The mountain by itself.</summary>
		private static float Mountain(float x, float z)
		{
			float dx = x - PeakX, dz = z - PeakZ, away = (float)Math.Sqrt(dx * dx + dz * dz);
			double turn = Math.Atan2(dz, dx);
			// Gullies run down from the lip, wider and shallower the lower they come.
			float gully = (float)(Math.Sin(turn * 11.0 + away * 0.02) * 0.5 + Math.Sin(turn * 23.0 - away * 0.045) * 0.3) * 4.2f * Smooth((away - CraterWide) / 22f) * Smooth((PeakFoot - away) / 50f);
			float up = Math.Max(0f, 1f - away / PeakFoot), high = PeakHigh * (float)Math.Pow(up, 1.55) / (float)Math.Pow(1f - CraterWide / PeakFoot, 1.55);
			high += (Rough(x * 0.07f, z * 0.07f) - 0.5f) * 9f * Smooth(up * 6f) + gully;
			if (away >= CraterWide) return high;
			// The crater: a broken lip and a bowl with the lava standing in it.
			float bowl = Smooth(away / CraterWide);
			return PeakHigh * (0.82f + 0.18f * bowl) + (Rough(x * 0.2f, z * 0.2f) - 0.5f) * 5f * bowl;
		}

		/// <summary>The lava's surface in the crater.</summary>
		public const float CraterLava = PeakHigh * 0.82f + 5.5f;

		/// <summary>The upland before anybody dug in it.</summary>
		private static float Upland(float x, float z)
		{
			float land = 21f + 15f * Rough(x * 0.018f + 9f, z * 0.018f + 2f) + 6f * (Rough(x * 0.07f, z * 0.07f) - 0.5f);
			// Broken spines of old flows.
			float ridge = 1f - Math.Abs(2f * Rough(x * 0.024f + 50f, z * 0.024f + 21f) - 1f);
			land += 26f * Smooth((ridge - 0.72f) / 0.28f) * Smooth((Math.Abs(z) - 34f) / 40f);
			// To the sea in cliffs.
			float coast = 86f + 16f * (Rough(z * 0.03f + 4f, 7f) - 0.5f) * Smooth((Math.Abs(z) - 14f) / 20f) - 26f * Smooth((Math.Abs(z) - 60f) / 90f), off = x - coast;
			if (off > -40f)
			{
				float cliff = land * (0.42f + 0.58f * Smooth((-off) / 40f));
				land = off < 0f ? cliff : cliff + (-7f - cliff) * Smooth(off / 5f);
				if (off > 5f) land -= 6f * Smooth((off - 5f) / 60f);
			}
			return land;
		}

		/// <summary>The shore over the water: low black hills with people's lights on them.</summary>
		private static float FarShore(float x, float z)
		{
			float land = Slope(x - Edge(z), x, z);
			foreach (Vector3 home in homesteads)
			{
				// Levelled for each house, and a yard before it.
				float hutEdge = Edge(home.z), dx = x - hutEdge - home.x, dz = z - home.z, away = (float)Math.Sqrt(dx * dx + dz * dz);
				if (away < 12f) land += (Slope(home.x - 1f, hutEdge + home.x, home.z) - land) * (1f - Smooth((away - 5.5f) / 6f));
			}
			return land;
		}

		/// <summary>The far shore's rise, a distance in from its edge.</summary>
		private static float Slope(float on, float x, float z)
		{
			return -13f + 14.6f * Smooth((on + 9f) / 13f) + 15f * Smooth((on - 14f) / 38f) * (0.45f + 0.9f * Rough(x * 0.02f + 11f, z * 0.02f));
		}

		/// <summary>A stream's bed from its spring to its end, a point every metre: where it runs, and how high the rock under it is, which never rises again.</summary>
		public sealed class Course
		{
			public Vector3[] Bed;
			public float West, East, South, North;
		}

		/// <summary>Worked out when the first is asked for.</summary>
		private static class Courses
		{
			public static readonly Course[] All = { Run(Streams[0], Bed), Run(Streams[1], Water - 2f) };

			private static Course Run(Vector2[] through, float floor)
			{
				var points = new List<Vector2>();
				for (int i = 1; i < through.Length; i++)
				{
					// Bends, not corners.
					Vector2 a = through[Math.Max(0, i - 2)], b = through[i - 1], c = through[i], d = through[Math.Min(through.Length - 1, i + 1)];
					int steps = (int)Math.Ceiling(Vector2.Distance(b, c));
					for (int k = i == 1 ? 0 : 1; k <= steps; k++)
					{
						float t = k / (float)steps;
						points.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
					}
				}
				var course = new Course { Bed = new Vector3[points.Count], West = float.MaxValue, East = float.MinValue, South = float.MaxValue, North = float.MinValue };
				float high = float.MaxValue;
				for (int i = 0; i < points.Count; i++)
				{
					Vector2 at = points[i];
					high = Math.Max(floor, Math.Min(high - 0.03f, Dry(at.x, at.y) - 1.5f));
					course.Bed[i] = new Vector3(at.x, high, at.y);
					course.West = Math.Min(course.West, at.x);
					course.East = Math.Max(course.East, at.x);
					course.South = Math.Min(course.South, at.y);
					course.North = Math.Max(course.North, at.y);
				}
				return course;
			}
		}

		public static Course CourseOf(int number) => Courses.All[number];

		/// <summary>How far a point lies from a stream's middle, no further than <paramref name="most"/>, and how high its bed is there.</summary>
		public static float FromStream(int number, float x, float z, float most, out float bed)
		{
			Course course = Courses.All[number];
			bed = 0f;
			if (x < course.West - most || x > course.East + most || z < course.South - most || z > course.North + most) return most;
			float best = most * most;
			for (int i = 1; i < course.Bed.Length; i++)
			{
				Vector3 a = course.Bed[i - 1], b = course.Bed[i];
				float ax = x - a.x, az = z - a.z;
				if (ax * ax + az * az > best + 3f * most + 3f) continue;
				float bx = b.x - a.x, bz = b.z - a.z, t = Math.Min(1f, Math.Max(0f, (ax * bx + az * bz) / Math.Max(1e-6f, bx * bx + bz * bz)));
				float dx = ax - bx * t, dz = az - bz * t, away = dx * dx + dz * dz;
				if (away >= best) continue;
				best = away;
				bed = a.y + (b.y - a.y) * t;
			}
			return (float)Math.Sqrt(best);
		}

		/// <summary>The ground without the beds the streams have cut.</summary>
		public static float Dry(float x, float z)
		{
			float up = Math.Max(Upland(x, z), Mountain(x, z));
			float lake = OutsideLake(x, z), way = OutsideWay(x, z);
			float dug = Math.Min(Bed + Faces(lake, 7.4f, 6.4f), x > -44f ? Along(x) + Faces(way, 6.8f, 4.6f) : float.MaxValue);
			float y = Math.Min(up, dug);
			// Under the lava the rock is a little uneven, and never in anybody's way.
			if (lake < 0f && x < -40f) y += (Noise(x * 0.4f, z * 0.4f) - 0.5f) * 0.3f;
			float terrace = Terrace(x, z);
			if (terrace < 9f)
			{
				float level = TerraceHigh + Faces(terrace + (terrace > 0f ? 3f * (Rough(x * 0.16f + 5f, z * 0.16f) - 0.5f) * Smooth(terrace / 1.5f) : 0f), 7.4f, 5f) + (terrace > 5f ? 5f * Noise(x * 0.22f, z * 0.22f) * Smooth((terrace - 5f) / 2f) : 0f);
				if (terrace <= 0f) y = level;
				else if (x < TerraceTo) y = Math.Min(up + 2f, level);
			}
			if (x > 150f) y = Math.Max(y, FarShore(x, z));
			return y;
		}

		/// <summary>The height of the ground.</summary>
		public static float Height(float x, float z)
		{
			float y = Dry(x, z);
			if (z < 18f) return y;
			for (int i = 0; i < 2; i++)
			{
				// What a stream comes to in its way it has cut through: a gorge over the quarry, a valley open to the sea.
				float reach = i == 0 ? 26f : 48f, off = FromStream(i, x, z, reach, out float bed);
				if (off < reach) y = Math.Min(y, bed + Math.Max(0f, off - StreamHalf * 1.1f) * (i == 0 ? 2.3f : 0.85f));
			}
			return y;
		}
	}
}
