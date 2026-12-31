using System;
using System.Collections.Generic;
using UnityEngine;
using FishMMO.Shared.Structures;

namespace FishMMO.Tutorials
{
	/// <summary>One rock of the scene: what it is made by and where it stands. Rocks of one file are the same mesh.</summary>
	internal sealed class QuarryRock
	{
		public string Name, File;
		public Action<PieceBuilder> Make;
		public int Seed;
		public Vector3 At, Scale = new Vector3(1f, 1f, 1f);
		public float Yaw;

		/// <summary>What shines on it; no alpha where nothing does.</summary>
		public Color Glow;

		/// <summary>The mesh itself stops bodies and the view. Of everything else a box does, or nothing.</summary>
		public bool Solid;
	}

	/// <summary>
	/// The rock of the quarry: lava that cooled into six-sided columns, glass, and what the clans carved out of it. The
	/// structure kit has no such rock, but its tools make it.
	/// </summary>
	internal static class BlackQuarryRocks
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
		private static float Mix(float a, float b, float t) => a + (b - a) * t;
		private static float Clamp(float v, float a, float b) => Math.Min(b, Math.Max(a, v));
		private static float Smooth(float t) => BlackQuarryLand.Smooth(t);

		private const float Root3 = 1.7320508f;

		private static float Chance(int i, int k, int seed)
		{
			uint h = (uint)i * 374761393u + (uint)k * 668265263u + (uint)seed * 2246822519u;
			h = (h ^ (h >> 13)) * 1274126177u;
			return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
		}

		/// <summary>
		/// Columns standing side by side, six-sided and never quite even. <paramref name="top"/> says how high the one at a place
		/// reaches; NaN leaves it out. Only what shows is made.
		/// </summary>
		/// <param name="r">From a column's middle to its corners.</param>
		/// <param name="clip">Where the field ends along x, cut off straight: a gap is as wide as it says.</param>
		/// <param name="chips">How far a column's own top may lie off what is asked, for those that are not to be walked on.</param>
		public static void Columns(PieceBuilder b, float x0, float z0, float x1, float z1, float r, float bottom, Func<float, float, float> top, int seed, Vector2? clip = null, float uneven = 0.16f, bool tops = true)
		{
			float wide = r * Root3, deep = r * 1.5f;
			int k0 = (int)Math.Floor(z0 / deep), k1 = (int)Math.Ceiling(z1 / deep), i0 = (int)Math.Floor(x0 / wide) - 1, i1 = (int)Math.Ceiling(x1 / wide) + 1;
			var high = new Dictionary<(int, int), float>();
			Vector2 Middle(int i, int k) => new Vector2((i + ((k & 1) != 0 ? 0.5f : 0f)) * wide, k * deep);
			for (int k = k0; k <= k1; k++)
			{
				for (int i = i0; i <= i1; i++)
				{
					Vector2 at = Middle(i, k);
					if (clip != null && (at.x - wide * 0.5f >= clip.Value.y - 0.03f || at.x + wide * 0.5f <= clip.Value.x + 0.03f)) continue;
					float y = top(at.x, at.y);
					if (!float.IsNaN(y)) high[(i, k)] = y;
				}
			}
			// A corner belongs to three columns, and each has to find it in the same place.
			Vector2 Corner(int i, int k, int c)
			{
				Vector2 at = Middle(i, k);
				double a = Math.PI / 3.0 * c + Math.PI / 6.0;
				float x = at.x + r * (float)Math.Cos(a), z = at.y + r * (float)Math.Sin(a);
				int u = (int)Math.Round(x / (wide * 0.5f)), v = (int)Math.Round(z / (r * 0.5f));
				x += (Chance(u, v, seed) - 0.5f) * 2f * uneven * r;
				z += (Chance(u, v, seed + 7) - 0.5f) * 2f * uneven * r;
				if (clip != null) x = Clamp(x, clip.Value.x, clip.Value.y);
				return new Vector2(x, z);
			}
			(int, int) Beside(int i, int k, int side)
			{
				// The side between corner c and c + 1 looks along 60 (c + 1) degrees.
				bool odd = (k & 1) != 0;
				switch (side)
				{
					case 0: return (odd ? i + 1 : i, k + 1);
					case 1: return (odd ? i : i - 1, k + 1);
					case 2: return (i - 1, k);
					case 3: return (odd ? i : i - 1, k - 1);
					case 4: return (odd ? i + 1 : i, k - 1);
					default: return (i + 1, k);
				}
			}
			foreach (KeyValuePair<(int, int), float> one in high)
			{
				(int i, int k) = one.Key;
				float y = one.Value;
				var ring = new Vector2[6];
				Vector2 middle = Vector2.zero;
				for (int c = 0; c < 6; c++) { ring[c] = Corner(i, k, c); middle += ring[c] / 6f; }
				// The corners are rubbed off, which draws the crack between two columns; below it their sides are one, and nothing shines through.
				float chamfer = b.Fine ? Math.Min(0.07f, r * 0.12f) : 0f;
				Vector2 In(Vector2 p, float by) { Vector2 d = middle - p; float l = (float)Math.Sqrt(d.x * d.x + d.y * d.y); return l < 1e-4f ? p : p + d * (by / l); }
				float shift = Chance(i, k, seed + 3) * 4f;
				b.Use(Surface.Basalt);
				for (int c = 0; c < 6; c++)
				{
					float low = high.TryGetValue(Beside(i, k, c), out float next) ? Math.Max(bottom, next - 0.12f) : bottom;
					bool shows = low < y - 0.02f;
					Vector2 p = ring[c], q = ring[(c + 1) % 6];
					float along = (float)Math.Sqrt((q.x - p.x) * (q.x - p.x) + (q.y - p.y) * (q.y - p.y));
					if (along < 0.02f) continue;
					float u = shift + c * r;
					if (shows && y - chamfer > low)
					{
						// Seen from outside, clockwise.
						b.Quad(V(p.x, low, p.y), V(p.x, y - chamfer, p.y), V(q.x, y - chamfer, q.y), V(q.x, low, q.y), new Vector2(u, low), new Vector2(u, y - chamfer), new Vector2(u + along, y - chamfer), new Vector2(u + along, low));
					}
					if (chamfer <= 0f || !shows && !tops) continue;
					Vector2 pi = In(ring[c], chamfer), qi = In(ring[(c + 1) % 6], chamfer);
					b.Use(Surface.Flagstone);
					b.Quad(V(p.x, y - chamfer, p.y), V(pi.x, y, pi.y), V(qi.x, y, qi.y), V(q.x, y - chamfer, q.y), new Vector2(p.x + shift, p.y), new Vector2(pi.x + shift, pi.y), new Vector2(qi.x + shift, qi.y), new Vector2(q.x + shift, q.y));
					b.Use(Surface.Basalt);
				}
				b.Use(Surface.Flagstone);
				Vector2 Top(int c) => In(ring[c], chamfer);
				Four(Top(0), Top(5), Top(4), Top(3));
				Four(Top(0), Top(3), Top(2), Top(1));
				void Four(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
				{
					Vector2 T(Vector2 p) => new Vector2(p.x + shift, p.y + shift);
					b.Quad(V(p0.x, y, p0.y), V(p1.x, y, p1.y), V(p2.x, y, p2.y), V(p3.x, y, p3.y), T(p0), T(p1), T(p2), T(p3));
				}
			}
		}

		// ── What the way leads over ──

		/// <summary>
		/// A pillar left standing in the lava: its top level at y = 0 from <paramref name="x0"/> to <paramref name="x1"/> and
		/// <paramref name="wide"/> across, the columns round it broken off lower the further out they stand.
		/// </summary>
		public static void Pillar(PieceBuilder b, float x0, float x1, float wide, float bottom, float spread, int seed)
		{
			float length = x1 - x0, r = length / Root3 / Math.Max(1, (int)Math.Round(length / (0.46f * Root3))), half = wide * 0.5f, deep = r * 1.5f;
			// The three rows that carry the way take its width between them.
			float walk = deep * Math.Max(1, (int)Math.Round((half - r * 0.25f) / deep)) + deep * 0.5f;
			Columns(b, x0 - spread - 1f, -half - spread - 1f, x1 + spread + 1f, half + spread + 1f, r, bottom, (x, z) =>
			{
				float beside = Math.Abs(z) - walk;
				float over = Math.Max(x0 - x, x - x1) + r * 0.9f;
				if (beside <= 0f) return over <= r * 0.9f ? 0f : float.NaN;
				if (over > r * 0.9f) return float.NaN;
				// Piers and bays along its sides.
				float pier = spread * (0.25f + 1.1f * PieceBuilder.Noise(V(x * 0.42f, 0f, z > 0f ? 3f : 9f), seed));
				if (beside > pier) return float.NaN;
				float out01 = beside / Math.Max(0.2f, spread * 1.35f);
				return -1.0f - (-bottom - 2f) * (float)Math.Pow(out01, 0.8) * (0.5f + 0.7f * Chance((int)Math.Round(x / r), (int)Math.Round(z / r), seed + 5));
			}, seed, new Vector2(x0, x1), 0.13f);
		}

		/// <summary>A stump with a level top at y = 0, <paramref name="x"/> by <paramref name="z"/> metres, columns broken off lower round it.</summary>
		public static void Stump(PieceBuilder b, float x, float z, float bottom, float spread, int seed)
		{
			const float r = 0.42f;
			Columns(b, -x - spread, -z - spread, x + spread, z + spread, r, bottom, (px, pz) =>
			{
				float outX = Math.Abs(px) - x + r * 0.4f, outZ = Math.Abs(pz) - z + r * 0.4f, beside = Math.Max(outX, outZ);
				if (beside <= 0f) return 0f;
				if (outX > 0.05f && Math.Abs(pz) < z + 0.4f) return float.NaN;
				float reach = spread * (0.35f + 0.9f * PieceBuilder.Noise(V(px * 0.6f, 5f, pz * 0.6f), seed));
				return beside > reach ? float.NaN : -0.7f - (-bottom - 0.9f) * beside / (spread * 1.25f) * (0.6f + 0.6f * Chance((int)Math.Round(px / r), (int)Math.Round(pz / r), seed + 5));
			}, seed, null, 0.13f);
		}

		/// <summary>A pillar nobody walks on: broken off anywhere, narrow at the top.</summary>
		public static void Needle(PieceBuilder b, float radius, float high, float r, int seed)
		{
			Columns(b, -radius - 1f, -radius - 1f, radius + 1f, radius + 1f, r, 0f, (x, z) =>
			{
				float away = (float)Math.Sqrt(x * x + z * z) / radius + (PieceBuilder.Noise(V(x * 0.8f, 1f, z * 0.8f), seed) - 0.5f) * 0.5f;
				if (away > 1f) return float.NaN;
				return high * (1f - 0.88f * (float)Math.Pow(Math.Max(0f, away), 1.4)) * (0.82f + 0.25f * Chance((int)Math.Round(x / r), (int)Math.Round(z / r), seed));
			}, seed);
		}

		/// <summary>A face of columns, its middle at the origin, looking along +z: highest at the back, its foot broken forward.</summary>
		public static void Cliff(PieceBuilder b, float length, float high, float deep, float r, int seed)
		{
			Columns(b, -length * 0.5f, -deep, length * 0.5f, deep, r, -1.5f, (x, z) =>
			{
				float edge = PieceBuilder.Noise(V(x * 0.35f, 2f, 0.3f), seed), front = deep * (0.1f + 0.9f * edge), t = (z + deep) / (front + deep);
				if (t > 1f) return float.NaN;
				float broken = Chance((int)Math.Round(x / r), (int)Math.Round(z / r), seed + 2);
				float y = high * (1f - 0.75f * (float)Math.Pow(Math.Max(0f, t), 2.6)) + (broken - 0.5f) * 0.12f * high;
				// Here and there a column has come away halfway up.
				return broken > 0.93f ? y * 0.55f : y;
			}, seed, null, 0.18f);
		}

		/// <summary>Splinters of black glass standing out of the ground, leaning away from their middle.</summary>
		public static void Shards(PieceBuilder b, float high, int count, int seed)
		{
			b.Use(Surface.Obsidian);
			for (int i = 0; i < count; i++)
			{
				float turn = 360f * (i + Chance(i, 1, seed) * 0.8f) / count, away = i == 0 ? 0f : high * (0.12f + 0.2f * Chance(i, 2, seed)), tall = high * (i == 0 ? 1f : 0.35f + 0.5f * Chance(i, 3, seed)), wide = tall * (0.13f + 0.07f * Chance(i, 4, seed));
				double a = turn * Math.PI / 180.0;
				b.Push(V((float)Math.Sin(a) * away, -0.3f, (float)Math.Cos(a) * away), V(8f + 20f * Chance(i, 5, seed) * (i == 0 ? 0.4f : 1f), turn, 0f));
				int sides = 5;
				Vector3[] Ring(float y, float w, float slant)
				{
					var ring = new Vector3[sides];
					for (int k = 0; k < sides; k++)
					{
						double c = Math.PI * 2.0 * (k + 0.35 * Chance(i * 7 + k, 6, seed)) / sides;
						ring[k] = V((float)Math.Sin(c) * w, y + (float)Math.Sin(c) * w * slant, (float)Math.Cos(c) * w * 0.62f);
					}
					return ring;
				}
				b.Loft(new List<Vector3[]> { Ring(0f, wide, 0f), Ring(tall * 0.45f, wide * 0.86f, 0.2f), Ring(tall * 0.8f, wide * 0.5f, 0.9f), Ring(tall, wide * 0.05f, 0f) }, false, true, 14f);
				b.Pop();
			}
		}

		/// <summary>A block of the quarry's rock, as it came down.</summary>
		public static void Block(PieceBuilder b, float x, float y, float z, int seed)
		{
			b.Use(Surface.Rock);
			b.Boulder(V(0f, y * 0.35f, 0f), V(x, y, z), 0.42f, 7);
		}

		// ── The smugglers' cave ──

		/// <summary>Where the passage to the cave begins, where its mouth is, and how far to both sides the hill over it reaches.</summary>
		public const float CaveFrom = 45.6f, CaveTo = 72.4f, CaveBeside = 23.5f;

		private static readonly Vector3[] vault =
		{
			// Along the way, half its width, its height over the ground.
			new Vector3(45.6f, 2.5f, 3.9f), new Vector3(48f, 2.6f, 3.6f), new Vector3(50.6f, 3.1f, 3.7f), new Vector3(52.4f, 7.6f, 6f), new Vector3(54.8f, 10.8f, 8.4f), new Vector3(60f, 11.4f, 9.6f),
			new Vector3(65f, 11f, 9.2f), new Vector3(68.6f, 9.6f, 8f), new Vector3(70.8f, 8.9f, 7.2f), new Vector3(72.4f, 9.5f, 7.4f),
		};

		/// <summary>How wide and high the cave is at <paramref name="x"/>.</summary>
		public static Vector2 Vault(float x)
		{
			if (x <= vault[0].x) return new Vector2(vault[0].y, vault[0].z);
			for (int i = 1; i < vault.Length; i++)
			{
				if (x > vault[i].x) continue;
				float t = Smooth((x - vault[i - 1].x) / (vault[i].x - vault[i - 1].x));
				return new Vector2(Mix(vault[i - 1].y, vault[i].y, t), Mix(vault[i - 1].z, vault[i].z, t));
			}
			return new Vector2(vault[vault.Length - 1].y, vault[vault.Length - 1].z);
		}

		/// <summary>A point of the cave's skin: along the way, and round from the north wall's foot (0) over the roof to the south wall's (1).</summary>
		public static Vector3 OnVault(float x, float round, float rough)
		{
			Vector2 size = Vault(x);
			double a = Math.PI * (round * 1.08 - 0.04);
			// Broader than round: walls that stand, under a flat roof.
			float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
			float z = Math.Sign(c) * (float)Math.Pow(Math.Abs(c), 0.72) * size.x, y = Math.Sign(s) * (float)Math.Pow(Math.Abs(s), 0.8) * size.y;
			if (y < 0f) y *= 4f;
			var at = V(x, BlackQuarryLand.Along(x) + y, z);
			if (rough > 0f)
			{
				float n = PieceBuilder.Noise(at * 0.55f, 61) * 0.6f + PieceBuilder.Noise(at * 1.3f + V(9f, 4f, 2f), 62) * 0.4f;
				// Only outwards from the room there has to be.
				Vector3 off = V(0f, s, c);
				at += off * (n * 1.5f * rough * Smooth((size.x - 1.6f) / 3f) + n * 0.5f);
			}
			return at;
		}

		/// <summary>The hill over the cave: its skin inside, the cliff round its mouth, and its back, all one. In the scene's own metres.</summary>
		public static void Cave(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			int round = b.Fine ? 40 : 20, along = b.Fine ? 40 : 20, over = b.Fine ? 18 : 9;
			var inside = new Vector3[along + 1, round + 1];
			for (int i = 0; i <= along; i++) for (int k = 0; k <= round; k++) inside[along - i, k] = OnVault(Mix(CaveFrom, CaveTo, i / (float)along), k / (float)round, 1f);
			b.Net(inside, 34f);
			// The two faces: from the skin's end outwards to where the hill's back begins.
			Vector3 Back(float x, float t)
			{
				// From north to south over the hill; its feet are deep in the ground beside it.
				float z = Mix(CaveBeside, -CaveBeside, t), side = Math.Abs(z) / CaveBeside;
				float y = 19.2f - 1.6f * Smooth((x - 60f) / 14f) - 9.5f * (float)Math.Pow(side, 6) + (PieceBuilder.Noise(V(x * 0.23f, 3f, z * 0.23f), 71) - 0.5f) * 3.4f + (PieceBuilder.Noise(V(x * 0.7f, 3f, z * 0.7f), 72) - 0.5f) * 1.1f;
				return V(x, y, z);
			}
			const float west = 44.4f, east = 74.2f;
			for (int end = 0; end < 2; end++)
			{
				float x = end == 0 ? CaveFrom : CaveTo, far = end == 0 ? west : east;
				int rows = b.Fine ? 7 : 4;
				var face = new Vector3[rows + 1, round + 1];
				for (int k = 0; k <= round; k++)
				{
					float t = k / (float)round;
					Vector3 from = OnVault(x, t, 1f), to;
					// Round the rim of the face: up the north edge, over the top, down the south one.
					const float high = 0.3f;
					if (t < high) { Vector3 top = Back(far, 0f); to = V(far, Mix(BlackQuarryLand.Along(x) - 1.5f, top.y, Smooth(t / high)), top.z); }
					else if (t > 1f - high) { Vector3 top = Back(far, 1f); to = V(far, Mix(BlackQuarryLand.Along(x) - 1.5f, top.y, Smooth((1f - t) / high)), top.z); }
					else to = Back(far, (t - high) / (1f - 2f * high));
					for (int j = 0; j <= rows; j++)
					{
						float s = j / (float)rows;
						Vector3 p = from + (to - from) * s;
						float bulge = (float)Math.Sin(s * Math.PI);
						p.x += (end == 0 ? -1f : 1f) * bulge * (0.2f + 2.2f * PieceBuilder.Noise(p * 0.35f, 81 + end) - 0.9f);
						p += V(0f, 0.7f * bulge * (PieceBuilder.Noise(p * 0.8f, 83) - 0.5f), 0f);
						face[end == 0 ? j : rows - j, k] = p;
					}
				}
				b.Net(face, 26f);
			}
			// It hangs a little over both faces, so that no light comes in between them.
			int spans = along / 2;
			var back = new Vector3[spans + 3, over + 1];
			for (int i = 0; i <= spans; i++) for (int k = 0; k <= over; k++) back[i + 1, k] = Back(Mix(west - 0.3f, east + 0.3f, i / (float)spans), k / (float)over) + V(0f, 0.12f, 0f);
			for (int k = 0; k <= over; k++)
			{
				back[0, k] = back[1, k] + V(0.15f, -1.6f, 0f);
				back[spans + 2, k] = back[spans + 1, k] + V(-0.15f, -1.6f, 0f);
			}
			b.Net(back, 30f);
		}

		/// <summary>Stone teeth hanging from the roof and standing by the walls, in the scene's own metres.</summary>
		public static void Teeth(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			for (int i = 0; i < 26; i++)
			{
				float x = Mix(53.5f, 69f, Chance(i, 1, 5)), t = Mix(0.24f, 0.76f, Chance(i, 2, 5)), tall = Mix(0.7f, 2.3f, Chance(i, 3, 5)), wide = tall * Mix(0.12f, 0.2f, Chance(i, 4, 5));
				Vector3 at = OnVault(x, t, 1f);
				b.Lathe(at - V(0f, tall, 0f), new[] { new Vector2(0.01f, 0f), new Vector2(wide * 0.35f, tall * 0.35f), new Vector2(wide * 0.75f, tall * 0.8f), new Vector2(wide * 1.6f, tall * 1.25f) }, b.Fine ? 7 : 5, 0f, 360f, 50f);
			}
		}

		// ── The ancestors ──

		/// <summary>The nine in the order they stand in, west to east: four of the blade, then five of the spirits.</summary>
		public static readonly (string Name, Color Glow)[] Ancestors =
		{
			("the Axe", new Color(1f, 0.07f, 0.03f, 1f)), ("the Shield", new Color(1f, 0.07f, 0.03f, 1f)), ("the Spear", new Color(1f, 0.07f, 0.03f, 1f)), ("the Bow", new Color(1f, 0.07f, 0.03f, 1f)),
			("Fire", new Color(1f, 0.42f, 0.04f, 1f)), ("Water", new Color(0.08f, 0.45f, 1f, 1f)), ("Earth", new Color(0.35f, 0.85f, 0.12f, 1f)), ("Wind", new Color(0.72f, 0.95f, 1f, 1f)), ("Death", new Color(0.62f, 0.14f, 1f, 1f)),
		};

		private static readonly float[][][] signs =
		{
			new[] { new[] { 0f, -1f, 0f, 1f }, new[] { 0f, 0.8f, 0.55f, 1f, 0.7f, 0.45f, 0.55f, -0.05f, 0f, 0.15f, -0.55f, -0.05f, -0.7f, 0.45f, -0.55f, 1f, 0f, 0.8f } },
			new[] { new[] { -0.7f, 0.8f, 0f, 1f, 0.7f, 0.8f, 0.62f, -0.2f, 0f, -1f, -0.62f, -0.2f, -0.7f, 0.8f }, new[] { 0f, 0.55f, 0f, -0.5f }, new[] { -0.35f, 0.2f, 0.35f, 0.2f } },
			new[] { new[] { 0f, -1f, 0f, 0.35f }, new[] { 0f, 1f, 0.32f, 0.5f, 0f, 0.3f, -0.32f, 0.5f, 0f, 1f }, new[] { -0.35f, 0.1f, 0.35f, 0.1f } },
			new[] { new[] { -0.3f, 1f, 0.35f, 0.6f, 0.5f, 0f, 0.35f, -0.6f, -0.3f, -1f, -0.3f, 1f }, new[] { -0.75f, 0f, 0.95f, 0f }, new[] { 0.65f, 0.25f, 0.95f, 0f, 0.65f, -0.25f } },
			new[] { new[] { 0f, 1f, 0.45f, 0.3f, 0.6f, -0.3f, 0.35f, -0.9f, -0.35f, -0.9f, -0.6f, -0.3f, -0.3f, 0.15f, -0.2f, 0.5f, 0f, 1f }, new[] { 0f, 0.1f, 0.2f, -0.35f, 0f, -0.65f, -0.2f, -0.35f, 0f, 0.1f } },
			new[] { new[] { -0.8f, 0.5f, -0.4f, 0.8f, 0f, 0.5f, 0.4f, 0.2f, 0.8f, 0.5f }, new[] { -0.8f, 0f, -0.4f, 0.3f, 0f, 0f, 0.4f, -0.3f, 0.8f, 0f }, new[] { -0.8f, -0.5f, -0.4f, -0.2f, 0f, -0.5f, 0.4f, -0.8f, 0.8f, -0.5f } },
			new[] { new[] { -0.9f, -0.7f, -0.2f, 0.8f, 0.15f, 0.15f, 0.35f, 0.45f, 0.9f, -0.7f, -0.9f, -0.7f }, new[] { -0.35f, -0.25f, 0.1f, -0.25f } },
			new[] { new[] { 0f, 0f, 0.2f, 0.15f, 0.05f, 0.4f, -0.3f, 0.3f, -0.45f, -0.1f, -0.2f, -0.5f, 0.3f, -0.55f, 0.7f, -0.15f, 0.7f, 0.45f, 0.25f, 0.9f, -0.4f, 0.9f } },
			new[] { new[] { -0.35f, -0.45f, -0.7f, 0.05f, -0.55f, 0.75f, 0f, 1f, 0.55f, 0.75f, 0.7f, 0.05f, 0.35f, -0.45f, 0.3f, -0.95f, -0.3f, -0.95f, -0.35f, -0.45f }, new[] { -0.4f, 0.35f, -0.15f, 0.1f }, new[] { -0.4f, 0.1f, -0.15f, 0.35f }, new[] { 0.4f, 0.35f, 0.15f, 0.1f }, new[] { 0.4f, 0.1f, 0.15f, 0.35f } },
		};

		/// <summary>One ancestor, looking along +z, a little under four metres: an orc's head and shoulders standing out of the columns they were cut from.</summary>
		public static void Ancestor(PieceBuilder b, int kind, int seed)
		{
			// The rock they come out of.
			Columns(b, -1.25f, -1.5f, 1.25f, -0.1f, 0.34f, -0.8f, (x, z) =>
			{
				float side = Math.Abs(x) / 1.2f, back = (z + 1.35f) / 1.2f;
				if (side > 1f || back < 0f || back > 1.1f) return float.NaN;
				return 3.9f - 1.5f * side * side - 0.9f * back + 0.75f * (Chance((int)Math.Round(x / 0.3f), (int)Math.Round(z / 0.3f), seed) - 0.5f);
			}, seed, null, 0.15f);
			Columns(b, -1.3f, -0.6f, 1.3f, 1.1f, 0.34f, -0.8f, (x, z) =>
			{
				float away = (float)Math.Sqrt(x * x / 1.5f + (z - 0.15f) * (z - 0.15f) / 0.95f);
				return away > 1f || z < -0.3f ? float.NaN : away < 0.75f ? 0.42f : 0.2f - 0.18f * Chance((int)Math.Round(x / 0.3f), (int)Math.Round(z / 0.3f), seed + 1);
			}, seed + 9, null, 0.12f);

			b.Use(Surface.Carved);
			int sides = b.Sides(18);
			Vector3[] Ring(float y, float w, float d, float z, float square)
			{
				var ring = new Vector3[sides];
				for (int i = 0; i < sides; i++)
				{
					double a = Math.PI * 2.0 * i / sides;
					float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
					ring[i] = V(Math.Sign(s) * (float)Math.Pow(Math.Abs(s), square) * w, y, z + Math.Sign(c) * (float)Math.Pow(Math.Abs(c), square) * d);
				}
				return ring;
			}
			// Trunk, shoulders and a neck thicker than the head deserves.
			b.Loft(new List<Vector3[]> { Ring(0.3f, 0.64f, 0.5f, 0.05f, 0.7f), Ring(0.8f, 0.62f, 0.5f, 0.05f, 0.7f), Ring(1.2f, 0.74f, 0.55f, 0.06f, 0.72f), Ring(1.65f, 0.95f, 0.58f, 0.04f, 0.75f), Ring(1.95f, 0.86f, 0.5f, 0f, 0.8f), Ring(2.15f, 0.5f, 0.42f, 0.02f, 0.9f), Ring(2.35f, 0.44f, 0.4f, 0.04f, 0.9f) }, false, true, 34f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Limb(new[] { V(k * 0.9f, 1.72f, 0.05f), V(k * 1.0f, 1.12f, 0.2f), V(k * 0.24f, 0.86f, 0.62f) }, new[] { 0.29f, 0.21f, 0.17f }, 9);
				b.Boulder(V(k * 0.17f, 0.86f, 0.66f), V(0.2f, 0.17f, 0.15f), 0.2f, 4);
				// Rings of the clans on the upper arms.
				if (b.Middling) b.Lathe(V(k * 0.955f, 1.36f, 0.13f), new[] { new Vector2(0.24f, 0f), new Vector2(0.285f, 0.03f), new Vector2(0.285f, 0.1f), new Vector2(0.24f, 0.13f) }, b.Sides(10));
			}
			// A belt and a loincloth of stone.
			b.Loft(new List<Vector3[]> { Ring(0.58f, 0.68f, 0.56f, 0.05f, 0.7f), Ring(0.76f, 0.68f, 0.56f, 0.05f, 0.7f) }, true, true, 30f);
			b.Hexa(new[] { V(-0.22f, 0.3f, 0.5f), V(0.22f, 0.3f, 0.5f), V(-0.26f, 0.68f, 0.5f), V(0.26f, 0.68f, 0.5f), V(-0.2f, 0.3f, 0.66f), V(0.2f, 0.3f, 0.66f), V(-0.24f, 0.68f, 0.64f), V(0.24f, 0.68f, 0.64f) }, 0.02f);

			Head(b, kind, seed);

			// Their sign, cut into the chest.
			b.Use(Surface.Glow);
			foreach (float[] line in signs[kind])
			{
				var path = new List<Vector3>();
				for (int i = 0; i + 1 < line.Length; i += 2) path.Add(V(line[i] * 0.3f, 1.5f + line[i + 1] * 0.3f, 0.615f - 0.02f * Math.Abs(line[i]) - 0.045f * Math.Max(0f, line[i + 1])));
				b.Tube(path, 0.026f, b.Fine ? 5 : 3);
			}
			b.SolidBetween(-0.95f, -0.5f, -1.3f, 0.95f, 3.2f, 0.75f);
		}

		private static void Head(PieceBuilder b, int kind, int seed)
		{
			b.Use(Surface.Carved);
			const float y = 2.62f;
			b.Boulder(V(0f, y + 0.12f, 0.04f), V(0.5f, 0.46f, 0.46f), 0.1f, 6);
			// Jaw, brow, cheeks and nose.
			b.Hexa(new[] { V(-0.36f, y - 0.5f, 0.02f), V(0.36f, y - 0.5f, 0.02f), V(-0.48f, y - 0.1f, 0f), V(0.48f, y - 0.1f, 0f), V(-0.27f, y - 0.5f, 0.56f), V(0.27f, y - 0.5f, 0.56f), V(-0.4f, y - 0.12f, 0.5f), V(0.4f, y - 0.12f, 0.5f) }, 0.06f);
			b.Hexa(new[] { V(-0.27f, y - 0.36f, 0.44f), V(0.27f, y - 0.36f, 0.44f), V(-0.25f, y - 0.27f, 0.44f), V(0.25f, y - 0.27f, 0.44f), V(-0.24f, y - 0.36f, 0.64f), V(0.24f, y - 0.36f, 0.64f), V(-0.2f, y - 0.25f, 0.6f), V(0.2f, y - 0.25f, 0.6f) }, 0.03f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Beam(V(k * 0.5f, y + 0.27f, 0.3f), V(k * 0.02f, y + 0.12f, 0.55f), 0.2f, 0.15f, V(0f, 1f, 0f), 0.03f);
				b.Boulder(V(k * 0.33f, y - 0.1f, 0.38f), V(0.15f, 0.12f, 0.13f), 0.15f, 3);
				// Ears that point back.
				b.Loft(new List<Vector3[]> { Tri(V(k * 0.44f, y + 0.02f, -0.02f), 0.15f, 0.07f), Tri(V(k * 0.68f, y + 0.12f, -0.12f), 0.12f, 0.05f), Tri(V(k * 0.95f, y + 0.26f, -0.26f), 0.02f, 0.02f) }, true, true, 30f);
				b.Tube(PieceBuilder.Smooth(new[] { V(k * 0.23f, y - 0.36f, 0.56f), V(k * 0.31f, y - 0.2f, 0.72f), V(k * 0.33f, y + 0.02f, 0.72f), V(k * 0.28f, y + 0.18f, 0.66f) }, 3), 0.075f, 7, new[] { 1f, 1f, 0.95f, 0.9f, 0.8f, 0.7f, 0.55f, 0.4f, 0.22f, 0.08f });
			}
			b.Hexa(new[] { V(-0.15f, y - 0.14f, 0.4f), V(0.15f, y - 0.14f, 0.4f), V(-0.07f, y + 0.18f, 0.4f), V(0.07f, y + 0.18f, 0.4f), V(-0.13f, y - 0.14f, 0.66f), V(0.13f, y - 0.14f, 0.66f), V(-0.05f, y + 0.16f, 0.54f), V(0.05f, y + 0.16f, 0.54f) }, 0.035f);

			Vector3[] Tri(Vector3 at, float high, float deep) => new[] { at + V(0f, -high, 0f), at + V(0f, 0f, deep), at + V(0f, high, 0f), at + V(0f, 0f, -deep) };
			void Horn(float r, params Vector3[] through)
			{
				List<Vector3> path = PieceBuilder.Smooth(through, 3);
				var sizes = new float[path.Count];
				for (int i = 0; i < sizes.Length; i++) sizes[i] = Mix(1f, 0.08f, (float)Math.Pow(i / (float)(sizes.Length - 1), 1.3));
				b.Tube(path, r, b.Fine ? 7 : 5, sizes);
			}
			// What each of them wore.
			switch (kind)
			{
				case 0:
					for (int k = -1; k <= 1; k += 2) Horn(0.13f, V(k * 0.36f, y + 0.36f, 0.05f), V(k * 0.75f, y + 0.5f, 0.05f), V(k * 0.98f, y + 0.95f, 0.16f));
					break;
				case 1:
					for (int i = 0; i < 6; i++) b.Hexa(PieceBuilder.Corners(-0.06f, y + 0.42f, -0.42f + i * 0.13f, 0.06f, y + 0.72f + 0.1f * (i > 1 && i < 5 ? 1f : 0f), -0.31f + i * 0.13f), 0.015f);
					b.Lathe(V(0f, y + 0.3f, 0.02f), new[] { new Vector2(0.5f, 0f), new Vector2(0.55f, 0.04f), new Vector2(0.55f, 0.12f), new Vector2(0.48f, 0.16f) }, b.Sides(14));
					break;
				case 2:
					Horn(0.17f, V(0f, y + 0.48f, -0.1f), V(0f, y + 0.95f, -0.15f), V(0f, y + 1.25f, -0.4f));
					b.Lathe(V(0f, y + 0.62f, -0.12f), new[] { new Vector2(0.16f, 0f), new Vector2(0.2f, 0.03f), new Vector2(0.2f, 0.1f), new Vector2(0.16f, 0.13f) }, b.Sides(10));
					break;
				case 3:
					b.Lathe(V(0f, y - 0.2f, -0.1f), new[] { new Vector2(0.62f, 0f), new Vector2(0.64f, 0.3f), new Vector2(0.55f, 0.6f), new Vector2(0.32f, 0.86f), new Vector2(0.02f, 0.98f) }, b.Sides(12), 60f, 300f, 50f);
					break;
				case 4:
					for (int i = 0; i < 7; i++)
					{
						double a = (i - 3) * 0.52;
						float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
						Horn(0.12f, V(s * 0.38f, y + 0.4f, 0.1f * c), V(s * 0.5f + 0.06f, y + 0.62f + 0.2f * c, 0.05f), V(s * 0.46f - 0.05f, y + 0.82f + 0.45f * c, -0.02f));
					}
					break;
				case 5:
					for (int i = 0; i < 5; i++) Horn(0.11f, V(-0.36f + i * 0.18f, y + 0.45f, 0.25f - 0.1f * i % 0.2f), V(-0.42f + i * 0.2f, y + 0.8f, 0.05f), V(-0.3f + i * 0.2f, y + 0.92f, 0.35f));
					break;
				case 6:
					for (int i = 0; i < 6; i++)
					{
						double a = Math.PI * 2.0 * i / 6.0;
						b.Boulder(V((float)Math.Sin(a) * 0.36f, y + 0.55f, (float)Math.Cos(a) * 0.3f), V(0.2f, 0.22f + 0.1f * (i % 2), 0.2f), 0.5f, 4);
					}
					break;
				case 7:
					for (int i = 0; i < 7; i++) Horn(0.09f, V(-0.3f + i * 0.1f, y + 0.46f, 0.1f), V(-0.4f + i * 0.13f, y + 0.85f, -0.2f), V(-0.62f + i * 0.2f, y + 1.1f - 0.05f * Math.Abs(i - 3), -0.62f));
					break;
				default:
					for (int k = -1; k <= 1; k += 2) Horn(0.14f, V(k * 0.4f, y + 0.36f, -0.05f), V(k * 0.82f, y + 0.42f, -0.2f), V(k * 0.86f, y - 0.06f, 0.05f), V(k * 0.62f, y - 0.12f, 0.35f));
					break;
			}
			b.Use(Surface.Glow);
			for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.2f, y + 0.06f, 0.46f), V(0.105f, 0.06f, 0.07f), 8);
		}

		// ── Iron ──

		/// <summary>The post the prisoner was chained to, and the chain that broke tonight, lying ahead of it along +x.</summary>
		public static void BrokenChain(PieceBuilder b)
		{
			b.Use(Surface.Metal);
			b.Lathe(V(0f, -0.3f, 0f), new[] { new Vector2(0.24f, 0f), new Vector2(0.24f, 0.36f), new Vector2(0.12f, 0.44f), new Vector2(0.11f, 1.02f), new Vector2(0.17f, 1.06f), new Vector2(0.17f, 1.16f), new Vector2(0.02f, 1.24f) }, 10);
			for (int k = -1; k <= 1; k += 2)
			{
				Link(b, V(0.16f, 0.62f, k * 0.12f), V(0f, 90f, 90f), 0.13f, 0.03f);
				var path = new List<Vector3> { V(0.24f, 0.5f, k * 0.14f), V(0.5f, 0.12f, k * 0.24f), V(0.95f, 0.035f, k * 0.42f), V(1.6f, 0.035f, k * 0.5f), V(2.3f, 0.035f, k * 0.62f), V(2.9f, 0.035f, k * 0.52f) };
				List<Vector3> line = PieceBuilder.Smooth(path, 6);
				float walked = 0f, next = 0f;
				int number = 0;
				for (int i = 1; i < line.Count; i++)
				{
					float step = StructureMath.Length(line[i] - line[i - 1]);
					while (walked + step >= next)
					{
						Vector3 at = Vector3.Lerp(line[i - 1], line[i], step < 1e-4f ? 0f : (next - walked) / step), on = StructureMath.Unit(line[i] - line[i - 1]);
						float yaw = (float)(Math.Atan2(on.x, on.z) * 180.0 / Math.PI), pitch = (float)(-Math.Asin(on.y) * 180.0 / Math.PI);
						Link(b, at + V(0f, number % 2 == 0 ? 0f : 0.03f, 0f), V(pitch, yaw, number % 2 == 0 ? 0f : 62f), 0.085f, 0.019f);
						next += 0.125f;
						number++;
					}
					walked += step;
				}
				// The last link is torn open.
				Vector3 end = line[line.Count - 1];
				b.Tube(PieceBuilder.Smooth(new[] { end, end + V(0.1f, 0.02f, k * 0.05f), end + V(0.17f, 0.05f, -k * 0.03f) }, 3), 0.02f, 6);
			}
		}

		/// <summary>A link of a chain, long along z.</summary>
		private static void Link(PieceBuilder b, Vector3 at, Vector3 turn, float half, float thick)
		{
			b.Push(at, turn);
			int steps = b.Fine ? 10 : 6;
			var path = new List<Vector3>();
			for (int i = 0; i <= steps; i++)
			{
				double a = Math.PI * 2.0 * i / steps;
				path.Add(V((float)Math.Sin(a) * half * 0.58f, 0f, (float)Math.Cos(a) * half));
			}
			b.Tube(path, thick, b.Fine ? 5 : 3, null, false);
			b.Pop();
		}

		/// <summary>A row of sharpened logs driven into a wall, pointing out of it and up: the wall is at z = 0, its foot at y = 0.</summary>
		public static void Spikes(PieceBuilder b, float length, float high, int seed)
		{
			b.Use(Surface.Metal);
			b.Beam(V(-length * 0.5f, high, 0.1f), V(length * 0.5f, high, 0.1f), 0.07f, 0.16f, V(0f, 1f, 0f), 0.01f);
			b.Use(Surface.Log);
			int count = (int)Math.Round(length / 0.62f);
			for (int i = 0; i < count; i++)
			{
				float x = -length * 0.5f + (i + 0.5f) * length / count + (Chance(i, 1, seed) - 0.5f) * 0.18f, tall = Mix(1.05f, 1.6f, Chance(i, 2, seed)), up = Mix(0.12f, 0.5f, Chance(i, 3, seed)), aside = (Chance(i, 4, seed) - 0.5f) * 0.4f;
				Vector3 from = V(x, high, -0.3f), to = V(x + aside, high + up * tall, tall);
				b.Tube(new[] { from, from + (to - from) * 0.78f, to }, 0.085f, 6, new[] { 1f, 0.92f, 0.04f });
			}
		}

		/// <summary>Two great tusks set in broken columns that cross over the way, which runs through them along x.</summary>
		public static void TuskGate(PieceBuilder b)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				int side = k;
				Columns(b, -1.3f, side > 0 ? 2.5f : -5.2f, 1.3f, side > 0 ? 5.2f : -2.5f, 0.36f, -0.8f, (x, z) =>
				{
					float away = (float)Math.Sqrt(x * x + (z - side * 3.8f) * (z - side * 3.8f)) / 1.25f;
					return away > 1f ? float.NaN : 1.5f * (1f - 0.75f * away * away) + 0.3f * Chance((int)Math.Round(x * 3f), (int)Math.Round(z * 3f), 4);
				}, 31 + side);
				b.Use(Surface.Bone);
				List<Vector3> path = PieceBuilder.Smooth(new[] { V(0f, 0.6f, side * 3.75f), V(0f, 2.4f, side * 4.25f), V(0.05f * side, 4.3f, side * 3.3f), V(0.18f * side, 5.6f, side * 1.4f), V(0.3f * side, 6.1f, -side * 0.5f) }, 5);
				var sizes = new float[path.Count];
				for (int i = 0; i < sizes.Length; i++) sizes[i] = Mix(1f, 0.1f, (float)Math.Pow(i / (float)(sizes.Length - 1), 1.7));
				b.Tube(path, 0.4f, 12, sizes);
				b.Use(Surface.Metal);
				foreach (int at in new[] { 6, 9 })
				{
					Vector3 on = path[at], to = StructureMath.Unit(path[at + 1] - path[at]);
					b.Tube(new[] { on - to * 0.11f, on + to * 0.11f }, 0.4f * sizes[at] + 0.035f, 12);
				}
				b.SolidBetween(-0.9f, -0.5f, side > 0 ? 2.8f : -4.9f, 0.9f, 3f, side > 0 ? 4.9f : -2.8f);
			}
		}

		/// <summary>A big lantern on a post, its light at the origin and two metres over the ground: made to be seen from over the water.</summary>
		public static void Lamp(PieceBuilder b)
		{
			b.Use(Surface.Log);
			b.Tube(new[] { V(0f, -2.6f, -0.3f), V(0f, 0.75f, -0.3f) }, 0.07f, 6);
			b.Beam(V(0f, 0.62f, -0.4f), V(0f, 0.62f, 0.08f), 0.08f, 0.08f, V(0f, 1f, 0f), 0.01f);
			b.Use(Surface.Metal);
			b.Lathe(V(0f, 0.3f, 0f), new[] { new Vector2(0.3f, 0f), new Vector2(0.16f, 0.16f), new Vector2(0.02f, 0.3f) }, 6);
			b.Lathe(V(0f, -0.36f, 0f), new[] { new Vector2(0.02f, 0f), new Vector2(0.22f, 0.02f), new Vector2(0.24f, 0.07f), new Vector2(0.02f, 0.08f) }, 6);
			b.Use(Surface.Glow);
			b.Lathe(V(0f, -0.28f, 0f), new[] { new Vector2(0.02f, 0f), new Vector2(0.17f, 0.01f), new Vector2(0.2f, 0.3f), new Vector2(0.17f, 0.58f), new Vector2(0.02f, 0.59f) }, 6);
		}
	}
}
