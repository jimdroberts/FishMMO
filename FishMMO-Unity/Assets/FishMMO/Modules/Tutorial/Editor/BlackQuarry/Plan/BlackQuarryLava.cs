using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>One sheet of lava: its points, and what the lava's shader asks of each.</summary>
	internal sealed class LavaSheet
	{
		public string Name;
		public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();

		/// <summary>Metres across the world for a lake; metres along and across for a stream. And the current, metres a second.</summary>
		public readonly List<Vector2> Frames = new List<Vector2>(), Currents = new List<Vector2>();

		/// <summary>How much of the open sky reaches it and how large its plates are; what it is and how fast it runs.</summary>
		public readonly List<Vector2> Skies = new List<Vector2>(), Kinds = new List<Vector2>();
		public readonly List<int> Triangles = new List<int>();
	}

	/// <summary>
	/// The lava of the quarry: the lake in the pit, the one in the crater, and the two streams between them and the sea. It is
	/// only drawn. A hydrology lava body would burn whoever falls in and hold them like water, and here a fall has to end on
	/// the pillar it began at.
	/// </summary>
	internal static class BlackQuarryLava
	{
		private const float LakeKind = 0f, StreamKind = 1f, PourKind = 2f;

		public static IEnumerable<LavaSheet> Pieces()
		{
			yield return Lake();
			yield return Crater();
			for (int i = 0; i < BlackQuarryLand.Streams.Length; i++) yield return Stream(i);
		}

		private static void Quad(LavaSheet sheet, int a, int b, int c, int d)
		{
			sheet.Triangles.AddRange(new[] { a, b, c, b, d, c });
		}

		private static void Add(LavaSheet sheet, Vector3 at, Vector3 normal, Vector2 frame, Vector2 current, float plates, float kind, float speed)
		{
			sheet.Points.Add(at);
			sheet.Normals.Add(normal);
			sheet.Frames.Add(frame);
			sheet.Currents.Add(current);
			sheet.Skies.Add(new Vector2(1f, plates));
			sheet.Kinds.Add(new Vector2(kind, speed));
		}

		/// <summary>The lake under the pillars. It turns slowly, away from where the stream falls in.</summary>
		private static LavaSheet Lake()
		{
			var sheet = new LavaSheet { Name = "Lava Lake" };
			const float each = 2f;
			const int x0 = -64, x1 = -14, z0 = -17, z1 = 17;
			var at = new Dictionary<(int, int), int>();
			int Corner(int i, int k)
			{
				if (at.TryGetValue((i, k), out int index)) return index;
				float x = i * each, z = k * each, dx = x + 75f, dz = z - 21f, away = (float)Math.Sqrt(dx * dx + dz * dz) + 2f;
				var current = new Vector2(0.16f + 1.5f * dx / (away * away) * 2f, 1.5f * dz / (away * away) * 2f + 0.06f * (float)Math.Sin(x * 0.08f));
				at.Add((i, k), index = sheet.Points.Count);
				Add(sheet, new Vector3(x, BlackQuarryLand.Lava, z), Vector3.up, new Vector2(x, z), current, 1.6f, LakeKind, 0.2f);
				return index;
			}
			for (int i = x0; i < x1; i++)
			{
				for (int k = z0; k < z1; k++)
				{
					// Wherever the rock lies under it, and one cell on into the wall.
					bool wet = false;
					for (int c = 0; c < 9 && !wet; c++) wet = BlackQuarryLand.Height((i + (c % 3) * 0.5f) * each, (k + (c / 3) * 0.5f) * each) < BlackQuarryLand.Lava + 0.2f;
					if (wet && i * each > BlackQuarryLand.TerraceTo - 3f) Quad(sheet, Corner(i, k), Corner(i, k + 1), Corner(i + 1, k), Corner(i + 1, k + 1));
				}
			}
			return sheet;
		}

		private static LavaSheet Crater()
		{
			var sheet = new LavaSheet { Name = "Crater Lava" };
			const int turns = 28, rings = 5;
			const float wide = BlackQuarryLand.CraterWide;
			for (int ring = 0; ring <= rings; ring++)
			{
				for (int i = 0; i < turns; i++)
				{
					double a = Math.PI * 2.0 * i / turns;
					float r = wide * ring / rings, x = BlackQuarryLand.PeakX + (float)Math.Sin(a) * r, z = BlackQuarryLand.PeakZ + (float)Math.Cos(a) * r;
					Add(sheet, new Vector3(x, BlackQuarryLand.CraterLava, z), Vector3.up, new Vector2(x, z), new Vector2(0.25f * (float)Math.Sin(a), 0.25f * (float)Math.Cos(a)), 1.4f, LakeKind, 0.3f);
				}
			}
			for (int ring = 0; ring < rings; ring++) for (int i = 0; i < turns; i++) Quad(sheet, ring * turns + i, (ring + 1) * turns + i, ring * turns + (i + 1) % turns, (ring + 1) * turns + (i + 1) % turns);
			return sheet;
		}

		/// <summary>A stream down the mountain in its bed, plunging where the quarry's ledges are cut under it.</summary>
		private static LavaSheet Stream(int number)
		{
			var sheet = new LavaSheet { Name = "Lava Stream " + (number + 1) };
			Vector3[] bed = BlackQuarryLand.CourseOf(number).Bed;
			const int across = 4;
			int steps = bed.Length - 1;
			var middles = new Vector3[steps + 1];
			// Lava lies level across its bed, and ends under the lake's and the sea's surface.
			float floor = number == 0 ? BlackQuarryLand.Lava - 0.3f : BlackQuarryLand.Water - 0.6f, run = 0f;
			for (int s = 0; s <= steps; s++) middles[s] = new Vector3(bed[s].x, Math.Max(floor, bed[s].y + 0.8f), bed[s].z);
			middles[0].y = Math.Max(middles[0].y, BlackQuarryLand.CraterLava - 0.1f);
			for (int s = 0; s <= steps; s++)
			{
				Vector3 ahead = middles[Math.Min(s + 1, steps)] - middles[Math.Max(s - 1, 0)], flat = new Vector3(ahead.x, 0f, ahead.z).normalized, side = new Vector3(flat.z, 0f, -flat.x);
				if (s > 0) run += Vector3.Distance(middles[s], middles[s - 1]);
				float steep = -ahead.normalized.y, speed = 0.8f + 3f * steep;
				Vector3 normal = Vector3.Cross(ahead.normalized, side).normalized;
				if (normal.y < 0f) normal = -normal;
				// Off the face where it falls, so that the rock never comes through it.
				Vector3 off = flat * (steep > 0.6f ? 0.5f : 0f);
				for (int k = 0; k <= across; k++)
				{
					float t = k / (float)across * 2f - 1f, wide = BlackQuarryLand.StreamHalf * (0.85f + 0.3f * BlackQuarryLand.Noise(run * 0.13f, number * 9f + (t > 0f ? 4f : 0f)));
					Vector3 at = middles[s] + side * (t * wide) + off + Vector3.up * (0.12f * (1f - t * t));
					Vector2 current = new Vector2(ahead.normalized.x, ahead.normalized.z) * speed;
					Add(sheet, at, normal, new Vector2(run, t * wide), current, 0.9f, StreamKind, speed);
				}
				if (s == 0) continue;
				int now = s * (across + 1), before = now - across - 1;
				for (int k = 0; k < across; k++) Quad(sheet, before + k + 1, before + k, now + k + 1, now + k);
			}
			return sheet;
		}
	}
}
