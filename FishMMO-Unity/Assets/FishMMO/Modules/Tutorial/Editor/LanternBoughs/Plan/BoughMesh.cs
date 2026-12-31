using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Tutorials
{
	/// <summary>What a surface of the Lantern Boughs is made of: one material each.</summary>
	internal enum BoughLook
	{
		Bark, Silver, Moss, Wood, Leaf, Glow, Stone, Cloth, Blight, Haze, Shaft, Gate,
	}

	/// <summary>What a spot of a surface is made of, and how thick moss lies on it: none below 0, and at 1 as thick as it grows.</summary>
	internal struct BoughSkin
	{
		public BoughLook Look;
		public float Moss;

		public BoughSkin(BoughLook look, float moss)
		{
			Look = look;
			Moss = moss;
		}

		public static implicit operator BoughSkin(BoughLook look) => new BoughSkin(look, -1f);
	}

	/// <summary>The lights' colours: a cell each of the glow's picture. The nine seeds come first, in the order they hang.</summary>
	internal enum BoughGlow
	{
		SeedA, SeedB, SeedC, SeedD, Fire, Water, Earth, Wind, Death, Lantern, Moon, Violet, Window, Teal, Dim, White,
	}

	/// <summary>A mesh being made: points with normals and picture places, and the triangles of each look.</summary>
	/// <remarks>Asks the engine for nothing but its vectors, so it can be drawn and looked at outside it.</remarks>
	internal sealed class BoughMesh
	{
		/// <summary>What a sheet's rule answers for a cell that is left open.</summary>
		public const BoughLook None = (BoughLook)(-1);

		public static readonly int Looks = Enum.GetValues(typeof(BoughLook)).Length;

		public readonly List<Vector3> Points = new List<Vector3>();
		public readonly List<Vector3> Normals = new List<Vector3>();
		public readonly List<Vector2> Places = new List<Vector2>();
		public readonly List<int>[] Triangles = new List<int>[Looks];

		public BoughMesh()
		{
			for (int i = 0; i < Looks; i++) Triangles[i] = new List<int>();
		}

		public int Count
		{
			get
			{
				int sum = 0;
				foreach (List<int> look in Triangles) sum += look.Count / 3;
				return sum;
			}
		}

		public int Add(Vector3 point, Vector3 normal, Vector2 place)
		{
			Points.Add(point);
			Normals.Add(normal);
			Places.Add(place);
			return Points.Count - 1;
		}

		public void Triangle(BoughLook look, int a, int b, int c)
		{
			Triangles[(int)look].Add(a);
			Triangles[(int)look].Add(b);
			Triangles[(int)look].Add(c);
		}

		/// <summary>A sheet of <paramref name="across"/> by <paramref name="along"/> cells over a rule; the look may differ from cell to cell, by the cell's middle and normal.</summary>
		/// <param name="round">The sheet closes on itself across.</param>
		/// <param name="tiles">How often the picture repeats across and along.</param>
		public void Sheet(int across, int along, bool round, Func<float, float, Vector3> at, Vector2 tiles, Func<Vector3, Vector3, BoughSkin> look, bool flip = false, Rect? cell = null)
		{
			var grid = new Vector3[across + 1, along + 1];
			for (int j = 0; j <= along; j++) for (int i = 0; i <= across; i++) grid[i, j] = at(round && i == across ? 0f : i / (float)across, j / (float)along);
			int first = Points.Count;
			for (int j = 0; j <= along; j++)
			{
				for (int i = 0; i <= across; i++)
				{
					Vector3 left = grid[i > 0 ? i - 1 : round ? across - 1 : 0, j], right = grid[i < across ? i + 1 : round ? 1 : across, j], low = grid[i, Math.Max(j - 1, 0)], high = grid[i, Math.Min(j + 1, along)];
					Vector3 normal = Vector3.Cross(high - low, right - left);
					if (normal.sqrMagnitude < 1e-12f)
					{
						// At a point where the sheet draws together: as the next ring has it.
						int near = j == 0 ? 1 : j == along ? along - 1 : j;
						normal = near == j ? Vector3.up : j == 0 ? low - high : high - low;
						if (flip) normal = -normal;
					}
					normal = normal.normalized;
					if (normal.sqrMagnitude < 0.5f) normal = Vector3.up;
					var place = new Vector2(i / (float)across * tiles.x, j / (float)along * tiles.y);
					if (cell.HasValue) place = new Vector2(Mathf.Lerp(cell.Value.xMin, cell.Value.xMax, i / (float)across), Mathf.Lerp(cell.Value.yMin, cell.Value.yMax, j / (float)along));
					Add(grid[i, j], flip ? -normal : normal, place);
				}
			}
			for (int j = 0; j < along; j++)
			{
				for (int i = 0; i < across; i++)
				{
					int a = first + j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
					BoughLook one = look((Points[a] + Points[d]) * 0.5f, (Normals[a] + Normals[b] + Normals[c] + Normals[d]).normalized).Look;
					if (one == None) continue;
					Half(one, a, c, d, flip);
					Half(one, a, d, b, flip);
				}
			}
			Swell(first, across, along, look, flip);
		}

		/// <summary>
		/// The moss of a sheet: the same sheet again, standing out of it where moss lies and sunk under it where none does,
		/// so that its edge is wherever the two cut each other and never a cell's.
		/// </summary>
		private void Swell(int first, int across, int along, Func<Vector3, Vector3, BoughSkin> look, bool flip)
		{
			int count = (across + 1) * (along + 1);
			var thick = new float[count];
			bool any = false;
			for (int i = 0; i < count; i++)
			{
				thick[i] = look(Points[first + i], Normals[first + i]).Moss;
				any |= thick[i] > 0f;
			}
			if (!any) return;
			var made = new int[count];
			int Put(int i)
			{
				if (made[i] == 0) made[i] = 1 + Add(Points[first + i] + Normals[first + i] * (Mathf.Clamp(thick[i], -0.5f, 1f) * 0.07f), Normals[first + i], Places[first + i] * 1.6f);
				return made[i] - 1;
			}
			for (int j = 0; j < along; j++)
			{
				for (int i = 0; i < across; i++)
				{
					int a = j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
					if (thick[a] <= 0f && thick[b] <= 0f && thick[c] <= 0f && thick[d] <= 0f) continue;
					if (look((Points[first + a] + Points[first + d]) * 0.5f, Normals[first + a]).Look == None) continue;
					Half(BoughLook.Moss, Put(a), Put(c), Put(d), flip);
					Half(BoughLook.Moss, Put(a), Put(d), Put(b), flip);
				}
			}
		}

		private void Half(BoughLook look, int a, int b, int c, bool flip)
		{
			if (Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]).sqrMagnitude < 1e-12f) return;
			if (flip) Triangle(look, a, c, b);
			else Triangle(look, a, b, c);
		}

		/// <summary>Puts another mesh into this one, sized, turned and moved.</summary>
		public void Append(BoughMesh other, Vector3 at, Vector3 right, Vector3 up, Vector3 on, float size)
		{
			int first = Points.Count;
			for (int i = 0; i < other.Points.Count; i++)
			{
				Vector3 p = other.Points[i] * size, n = other.Normals[i];
				Add(at + right * p.x + up * p.y + on * p.z, right * n.x + up * n.y + on * n.z, other.Places[i]);
			}
			for (int look = 0; look < Looks; look++) foreach (int i in other.Triangles[look]) Triangles[look].Add(first + i);
		}

		// ── Shapes ──

		/// <summary>A smooth line through points, from 0 to 1.</summary>
		public static Vector3 Along(IReadOnlyList<Vector3> line, float t)
		{
			if (line.Count == 1) return line[0];
			float f = Mathf.Clamp01(t) * (line.Count - 1);
			int i = Math.Min((int)f, line.Count - 2);
			f -= i;
			Vector3 b = line[i], c = line[i + 1], a = i > 0 ? line[i - 1] : b * 2f - c, d = i + 2 < line.Count ? line[i + 2] : c * 2f - b;
			return 0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f);
		}

		/// <summary>A limb along a line: round, its thickness by a rule of how far along and which way round.</summary>
		public void Limb(IReadOnlyList<Vector3> line, Func<float, float, float> radius, int round, int long_, Func<Vector3, Vector3, BoughSkin> look, float metresATile = 2.5f)
		{
			// The frames are carried along the line, so that it never twists.
			var middles = new Vector3[long_ + 1];
			var sides = new Vector3[long_ + 1];
			var ups = new Vector3[long_ + 1];
			float length = 0f, wide = 0f;
			for (int j = 0; j <= long_; j++)
			{
				middles[j] = Along(line, j / (float)long_);
				if (j > 0) length += Vector3.Distance(middles[j], middles[j - 1]);
				wide += radius(j / (float)long_, 0f);
			}
			Vector3 side = Vector3.zero;
			for (int j = 0; j <= long_; j++)
			{
				Vector3 on = (middles[Math.Min(j + 1, long_)] - middles[Math.Max(j - 1, 0)]).normalized;
				if (j == 0) side = Vector3.Cross(on, Mathf.Abs(on.y) > 0.9f ? Vector3.forward : Vector3.up);
				side = (side - on * Vector3.Dot(side, on)).normalized;
				sides[j] = side;
				ups[j] = Vector3.Cross(side, on);
			}
			wide = wide / (long_ + 1) * 6.283f;
			Sheet(round, long_, true, (u, v) =>
			{
				int j = Mathf.RoundToInt(v * long_);
				float a = u * Mathf.PI * 2f, r = radius(v, a);
				return middles[j] + (sides[j] * Mathf.Cos(a) + ups[j] * Mathf.Sin(a)) * r;
			}, new Vector2(Mathf.Max(1f, Mathf.Round(wide / metresATile)), Mathf.Max(0.2f, length / metresATile)), look);
		}

		public void Limb(BoughLook look, float from, float to, int round, int long_, params Vector3[] line) => Limb(line, (v, _) => Mathf.Lerp(from, to, v), round, long_, (_, __) => look);

		/// <summary>A turned body: how wide it is at each height, about an upright axis.</summary>
		public void Turned(Vector3 at, Vector2[] outline, int round, BoughLook look, Vector2 tiles, int steps = 0, Rect? cell = null, Func<float, float> ribs = null)
		{
			int along = steps > 0 ? steps : outline.Length - 1;
			var line = new Vector3[outline.Length];
			for (int i = 0; i < outline.Length; i++) line[i] = outline[i];
			Sheet(round, along, true, (u, v) =>
			{
				Vector3 on = steps > 0 ? Along(line, v) : line[Mathf.RoundToInt(v * along)];
				float a = u * Mathf.PI * 2f, r = Mathf.Max(0f, on.x) * (ribs != null ? ribs(a) : 1f);
				return at + new Vector3(Mathf.Cos(a) * r, on.y, Mathf.Sin(a) * r);
			}, tiles, (_, __) => look, false, cell);
		}

		/// <summary>A box with its own faces, turned about its middle.</summary>
		public void Box(BoughLook look, Vector3 middle, Vector3 right, Vector3 up, Vector3 on, float metresATile = 1.6f)
		{
			void Face(Vector3 normal, Vector3 u, Vector3 v)
			{
				float w = u.magnitude * 2f / metresATile, h = v.magnitude * 2f / metresATile;
				Vector3 n = normal.normalized, c = middle + normal;
				var shift = new Vector2(c.x * 0.37f + c.z * 0.61f, c.y * 0.53f + c.x * 0.19f);
				int a = Add(c - u - v, n, shift), b = Add(c + u - v, n, shift + new Vector2(0f, w)), d = Add(c + u + v, n, shift + new Vector2(h, w)), e = Add(c - u + v, n, shift + new Vector2(h, 0f));
				if (Vector3.Dot(Vector3.Cross(Points[b] - Points[a], Points[d] - Points[a]), n) > 0f)
				{
					Triangle(look, a, b, d);
					Triangle(look, a, d, e);
				}
				else
				{
					Triangle(look, a, d, b);
					Triangle(look, a, e, d);
				}
			}
			Face(right, on, up);
			Face(-right, on, up);
			Face(up, on, right);
			Face(-up, on, right);
			Face(on, right, up);
			Face(-on, right, up);
		}

		/// <summary>A card: a flat picture seen from both sides, its normals as given.</summary>
		public void Card(BoughLook look, Vector3 middle, Vector3 right, Vector3 up, Vector3 normal, Rect cell)
		{
			int a = Add(middle - right - up, normal, new Vector2(cell.xMin, cell.yMin)), b = Add(middle + right - up, normal, new Vector2(cell.xMax, cell.yMin)), c = Add(middle + right + up, normal, new Vector2(cell.xMax, cell.yMax)), d = Add(middle - right + up, normal, new Vector2(cell.xMin, cell.yMax));
			Triangle(look, a, b, c);
			Triangle(look, a, c, d);
		}

		/// <summary>An oval that glows, facing one way, its picture laid over the whole of it.</summary>
		public void Disc(BoughLook look, Vector3 middle, Vector3 right, Vector3 up, Vector3 normal, Rect cell, int round = 14)
		{
			int first = Add(middle, normal, cell.center);
			for (int k = 0; k <= round; k++)
			{
				float a = k / (float)round * 6.28318f, c = Mathf.Cos(a), s = Mathf.Sin(a);
				Add(middle + right * c + up * s, normal, cell.center + new Vector2(c * cell.width, s * cell.height) * 0.48f);
			}
			bool turned = Vector3.Dot(Vector3.Cross(Points[first + 1] - Points[first], Points[first + 2] - Points[first]), normal) < 0f;
			for (int k = 1; k <= round; k++) Triangle(look, first, first + (turned ? k + 1 : k), first + (turned ? k : k + 1));
		}

		/// <summary>Where a colour of light lies in the glow's picture.</summary>
		public static Rect Cell(BoughGlow glow)
		{
			int i = (int)glow;
			return new Rect(i % 4 * 0.25f + 0.008f, i / 4 * 0.25f + 0.008f, 0.234f, 0.234f);
		}

		/// <summary>One of the leaf picture's four sprays.</summary>
		public static Rect Spray(int i) => new Rect((i & 1) * 0.5f, (i >> 1 & 1) * 0.5f, 0.5f, 0.5f);
	}

	internal static class BoughShapes
	{
		public static Vector2[] ScaledBy(this Vector2[] outline, float size)
		{
			for (int i = 0; i < outline.Length; i++) outline[i] *= size;
			return outline;
		}
	}

	/// <summary>The same dice every time, and smooth noise.</summary>
	internal sealed class BoughDice
	{
		private uint state;

		public BoughDice(uint seed) => state = seed * 2654435761u + 0x9E3779B9u;

		public float Next()
		{
			state ^= state << 13;
			state ^= state >> 17;
			state ^= state << 5;
			return (state & 0xFFFFFF) / 16777216f;
		}

		public float Next(float from, float to) => from + (to - from) * Next();

		public int Next(int below) => Math.Min(below - 1, (int)(Next() * below));

		private static float Hash(int x, int y, int z)
		{
			unchecked
			{
				uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647) ^ 0x5bd1e995u;
				h = (h ^ (h >> 13)) * 1274126177u;
				return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
			}
		}

		/// <summary>Noise in −1 to 1.</summary>
		public static float Noise(float x, float y, float z)
		{
			int i = (int)Math.Floor(x), j = (int)Math.Floor(y), k = (int)Math.Floor(z);
			float u = LanternBoughsLand.Smooth(x - i), v = LanternBoughsLand.Smooth(y - j), w = LanternBoughsLand.Smooth(z - k);
			float Row(int b, int c) => Mathf.Lerp(Hash(i, j + b, k + c), Hash(i + 1, j + b, k + c), u);
			return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), v), Mathf.Lerp(Row(0, 1), Row(1, 1), v), w) * 2f - 1f;
		}
	}
}
