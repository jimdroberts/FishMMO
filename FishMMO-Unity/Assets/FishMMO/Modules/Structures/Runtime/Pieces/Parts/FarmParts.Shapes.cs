using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// The small things country work is full of: poles, tubs, baskets, wheels, tools, hay. The parts of the Farm, Works, Camp
	/// and Market families are put together from these. All stand on the point given, y up.
	/// </summary>
	internal static class FarmShapes
	{
		public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		public static readonly Vector3 Up = new Vector3(0f, 1f, 0f);

		/// <summary>A point on a level circle: 0 degrees is +z, 90 is +x.</summary>
		public static Vector3 On(float degrees, float radius, float y = 0f)
		{
			StructureMath.SinCos(degrees, out float s, out float c);
			return new Vector3(s * radius, y, c * radius);
		}

		// ── Wood ──

		/// <summary>A pole as it grew: a little crooked, thinner at the top. Straight from further off.</summary>
		public static void Pole(this PieceBuilder b, Vector3 from, Vector3 to, float r0, float r1, float crook = 0.4f, Surface wood = Surface.Timber, int sides = 8)
		{
			b.Use(wood);
			if (!b.Fine || crook <= 0f)
			{
				b.Round(from, to, r0, r1, sides);
				return;
			}
			var path = new List<Vector3>();
			var sizes = new List<float>();
			for (int i = 0; i <= 4; i++)
			{
				float t = i / 4f, off = i == 0 || i == 4 ? 0f : crook * r0;
				path.Add(from + (to - from) * t + V(b.Random.Between(-off, off), b.Random.Between(-off, off) * 0.3f, b.Random.Between(-off, off)));
				sizes.Add((r0 + (r1 - r0) * t) * (i == 0 || i == 4 ? 1f : b.Random.Between(0.94f, 1.08f)));
			}
			b.Grown(path, sizes, sides);
		}

		/// <summary>
		/// A round bar along a path whose picture runs lengthwise, for what has a grain: branches, bent wood, ropes.
		/// </summary>
		public static void Grown(this PieceBuilder b, IList<Vector3> path, IList<float> sizes, int sides = 8, bool caps = true)
		{
			sides = Math.Max(3, b.Sides(sides));
			int count = path.Count;
			var net = new Vector3[count, sides + 1];
			Vector3 last = Math.Abs(path[count - 1].y - path[0].y) > StructureMath.Length(path[count - 1] - path[0]) * 0.8f ? V(0f, 0f, 1f) : V(0f, -1f, 0f);
			for (int k = 0; k < count; k++)
			{
				Vector3 along = StructureMath.Unit(path[Math.Min(k + 1, count - 1)] - path[Math.Max(k - 1, 0)]);
				Vector3 high = last - along * Vector3.Dot(last, along);
				if (StructureMath.Length(high) < 0.05f) high = Vector3.Cross(along, V(along.y, along.z, along.x));
				last = high = StructureMath.Unit(high);
				Vector3 right = Vector3.Cross(along, high);
				for (int i = 0; i <= sides; i++)
				{
					double a = -Math.PI * 2.0 * i / sides;
					net[k, i] = path[k] + (right * (float)Math.Sin(a) + high * (float)Math.Cos(a)) * sizes[k];
				}
			}
			b.Net(net, 75f);
			if (!caps) return;
			for (int end = 0; end < 2; end++)
			{
				int k = end == 0 ? 0 : count - 1;
				if (sizes[k] < 0.01f) continue;
				Vector3 out_ = StructureMath.Unit(path[k] - path[end == 0 ? 1 : count - 2]) * (sizes[k] * 0.12f);
				b.Round(path[k], path[k] + out_, sizes[k], sizes[k] * 0.75f, sides, false, true);
			}
		}

		/// <summary>As <see cref="Grown"/>, equally thick all along.</summary>
		public static void Bent(this PieceBuilder b, IList<Vector3> path, float radius, int sides = 6)
		{
			var sizes = new float[path.Count];
			for (int i = 0; i < sizes.Length; i++) sizes[i] = radius;
			b.Grown(path, sizes, sides);
		}

		/// <summary>
		/// A shape turned about the upright axis that no lathe made: every point is off by up to <paramref name="rough"/> of its
		/// distance out. The profile runs from the bottom to the top.
		/// </summary>
		public static void Turned(this PieceBuilder b, Vector3 centre, Vector2[] profile, int sides, float rough, float from = 0f, float to = 360f, float crease = 50f)
		{
			sides = b.Sides(sides);
			int seed = b.Random.Range(100000);
			bool closed = to - from > 359.9f;
			var net = new Vector3[sides + 1, profile.Length];
			for (int i = 0; i <= sides; i++)
			{
				float a = closed && i == sides ? from : from + (to - from) * i / sides;
				for (int j = 0; j < profile.Length; j++)
				{
					Vector3 way = On(a, 1f);
					float off = 1f + rough * (Noise(V(way.x * 2.1f + 9f, profile[j].y * 1.3f, way.z * 2.1f + 9f), seed) * 2f - 1f);
					net[i, j] = centre + On(a, profile[j].x * off, profile[j].y);
				}
			}
			b.Net(net, crease, closed);
		}

		// ── Little roofs ──

		/// <summary>One slope of a small roof between two level lines along x, the higher first: courses that overlap, boards below.</summary>
		public static void Slope(this PieceBuilder b, float x0, float x1, float highY, float highZ, float lowY, float lowZ, Surface cover, float thick = 0f, int courses = 0)
		{
			bool soft = cover == Surface.Thatch || cover == Surface.Hay || cover == Surface.Leaves;
			if (thick <= 0f) thick = soft ? 0.14f : 0.05f;
			var fall = V(0f, lowY - highY, lowZ - highZ);
			float length = StructureMath.Length(fall);
			Vector3 down = fall * (1f / length);
			var up = V(0f, Math.Abs(down.z), Math.Sign(down.z) * -down.y);
			if (courses <= 0) courses = !b.Fine ? 1 : soft ? Math.Max(1, (int)Math.Round(length / 0.55f)) : Math.Max(2, (int)Math.Round(length / 0.24f));
			var half = V((x1 - x0) * 0.5f, 0f, 0f);
			b.Use(cover);
			for (int i = 0; i < courses; i++)
			{
				float c0 = length * i / courses, c1 = Math.Min(length + 0.02f, length * (i + 1) / courses + (courses > 1 ? 0.03f : 0f));
				Vector3 middle = V((x0 + x1) * 0.5f, highY, highZ) + down * ((c0 + c1) * 0.5f) + up * (thick * 0.5f + 0.02f + (courses > 1 ? 0.01f : 0f));
				Vector3 tilt = courses > 1 ? StructureMath.Unit(down + up * (soft ? 0.10f : 0.08f)) : down, tiltUp = courses > 1 ? StructureMath.Unit(up - down * (soft ? 0.10f : 0.08f)) : up;
				b.Block(middle, half, tiltUp * (thick * 0.5f), tilt * ((c1 - c0) * 0.5f), soft ? 0.045f : 0.01f, 0, Faces.None, true);
			}
			if (soft && cover != Surface.Thatch) return;
			b.Use(Surface.Timber);
			Vector3 under = V((x0 + x1) * 0.5f, highY, highZ) + fall * 0.5f + up * 0.01f;
			b.Block(under, half * 0.985f, up * 0.011f, down * (length * 0.5f), 0f, 2, Faces.None, true);
		}

		/// <summary>A small gabled roof whose ridge runs along x, the eaves at <paramref name="half"/> to each side of z.</summary>
		public static void Gabled(this PieceBuilder b, float x0, float x1, float half, float eave, float rise, Surface cover, float z = 0f, bool boards = true)
		{
			bool soft = cover == Surface.Thatch || cover == Surface.Hay || cover == Surface.Leaves;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Slope(x0, x1, eave + rise, z, eave, z + k * half, cover);
				if (!boards || !b.Middling) continue;
				foreach (float x in new[] { x0, x1 })
				{
					b.Use(Surface.Timber);
					b.Beam(V(x, eave - 0.02f, z + k * (half + 0.02f)), V(x, eave + rise - 0.01f, z), 0.045f, soft ? 0.16f : 0.12f, Up, 0.01f);
				}
			}
			b.Use(cover);
			float t = soft ? 0.15f : 0.055f;
			b.Round(V(x0 - 0.02f, eave + rise + t * 0.7f, z), V(x1 + 0.02f, eave + rise + t * 0.7f, z), t * 0.95f, t * 0.95f, 8);
		}

		/// <summary>A sawn piece of wood between two corners.</summary>
		public static void Wood(this PieceBuilder b, float x0, float y0, float z0, float x1, float y1, float z1, int grain = -1, Surface wood = Surface.Furniture, float bevel = 0.012f)
		{
			if (grain < 0)
			{
				float x = x1 - x0, y = y1 - y0, z = z1 - z0;
				grain = x >= y && x >= z ? 0 : y >= z ? 1 : 2;
			}
			b.Use(wood);
			b.Box(x0, y0, z0, x1, y1, z1, bevel, grain, Faces.None, true);
		}

		/// <summary>Boards side by side along x or z, each a hair off its neighbour: decks, table tops, walls lying down.</summary>
		public static void Boards(this PieceBuilder b, float x0, float z0, float x1, float z1, float y0, float y1, float width = 0.2f, bool alongX = true, Surface wood = Surface.Furniture)
		{
			float across = alongX ? z1 - z0 : x1 - x0;
			int count = b.Fine ? Math.Max(1, (int)Math.Round(across / width)) : 1;
			b.Use(wood);
			for (int i = 0; i < count; i++)
			{
				float a = across * i / count + (count > 1 ? 0.004f : 0f), c = across * (i + 1) / count - (count > 1 ? 0.004f : 0f);
				float lift = b.Fine ? b.Random.Between(-0.004f, 0.004f) : 0f, e0 = b.Fine ? b.Random.Between(0f, 0.02f) : 0f, e1 = b.Fine ? b.Random.Between(0f, 0.02f) : 0f;
				if (alongX) b.Box(x0 + e0, y0, z0 + a, x1 - e1, y1 + lift, z0 + c, 0.008f, 0, Faces.None, true);
				else b.Box(x0 + a, y0, z0 + e0, x0 + c, y1 + lift, z1 - e1, 0.008f, 2, Faces.None, true);
			}
		}

		/// <summary>A log with its bark, both cut ends pale.</summary>
		public static void LogWithEnds(this PieceBuilder b, Vector3 from, Vector3 to, float r0, float r1, int sides = 9)
		{
			b.Use(Surface.Timber);
			b.Round(from, to, r0, r1, sides, false, false);
			Vector3 along = StructureMath.Unit(to - from) * 0.004f;
			b.Use(Swatch.Bread);
			b.Round(from - along, from, r0 * 0.96f, r0, sides, true, false);
			b.Round(to, to + along, r1, r1 * 0.96f, sides, false, true);
		}

		/// <summary>A cask or a barrel standing on the point, wide in the middle, hooped.</summary>
		public static void Cask(this PieceBuilder b, Vector3 foot, float r, float h, Surface staves = Surface.Furniture, bool open = false, Swatch filling = Swatch.Water, int sides = 14)
		{
			b.Use(staves);
			float e = r * 0.82f;
			var side = b.Middling
				? new List<Vector2> { new Vector2(e, 0f), new Vector2(r * 0.95f, h * 0.22f), new Vector2(r, h * 0.5f), new Vector2(r * 0.95f, h * 0.78f), new Vector2(e, h) }
				: new List<Vector2> { new Vector2(e, 0f), new Vector2(r, h * 0.5f), new Vector2(e, h) };
			float lid = h - (open ? h * 0.12f : 0.035f);
			side.Add(new Vector2(e - r * 0.09f, h));
			side.Add(new Vector2(e - r * 0.09f, lid));
			if (!open) side.Add(new Vector2(0f, lid));
			b.Lathe(foot, side.ToArray(), sides);
			if (open)
			{
				b.Use(filling);
				b.Lathe(foot, new[] { new Vector2(e, lid), new Vector2(0f, lid + (filling == Swatch.Water ? 0f : r * 0.2f)) }, sides);
			}
			if (!b.Middling) return;
			b.Use(Swatch.Iron);
			foreach (float t in new[] { 0.07f, 0.24f, 0.76f, 0.93f })
			{
				float hoop = Math.Max(Belly(e, r, t - 0.02f), Belly(e, r, t + 0.025f)) + 0.008f;
				b.Hoop(foot, h * (t - 0.02f), h * (t + 0.025f), hoop, sides);
			}
		}

		/// <summary>A flat band round something upright, with the thin edges a bare tube would leave open.</summary>
		public static void Hoop(this PieceBuilder b, Vector3 foot, float y0, float y1, float r, int sides)
		{
			b.Lathe(foot, b.Fine
				? new[] { new Vector2(r - 0.02f, y0), new Vector2(r, y0), new Vector2(r, y1), new Vector2(r - 0.02f, y1) }
				: new[] { new Vector2(r, y0), new Vector2(r, y1) }, sides);
		}

		/// <summary>
		/// Cloth and other thin sheets, both sides drawn. The back is the same net with its two ways swapped, so both sides fold
		/// along the same lines and neither pokes through the other where the sheet twists.
		/// </summary>
		public static void Sheet(this PieceBuilder b, Func<float, float, Vector3> at, int across, int down)
		{
			across = Math.Max(1, b.Level == 0 ? across : b.Level == 1 ? across / 2 : across / 4);
			down = Math.Max(1, b.Level == 0 ? down : b.Level == 1 ? down / 2 : down / 3);
			var net = new Vector3[across + 1, down + 1];
			for (int i = 0; i <= across; i++) for (int j = 0; j <= down; j++) net[i, down - j] = at(i / (float)across, j / (float)down);
			b.TwoSided(net, 80f, 0.003f);
		}

		/// <summary>A sheet between four corners, bellied and folded.</summary>
		public static void Sheet(this PieceBuilder b, Vector3 leftTop, Vector3 rightTop, Vector3 rightBottom, Vector3 leftBottom, Vector3 belly, int across = 8, int down = 6, float folds = 0f, int waves = 4)
		{
			Vector3 n = Vector3.Cross(rightTop - leftTop, leftTop - leftBottom);
			n *= 1f / Math.Max(1e-5f, (float)Math.Sqrt(Vector3.Dot(n, n)));
			b.Sheet((u, v) =>
			{
				Vector3 top = leftTop + (rightTop - leftTop) * u, bottom = leftBottom + (rightBottom - leftBottom) * u;
				return top + (bottom - top) * v + belly * (16f * u * (1f - u) * v * (1f - v)) + n * (folds * v * (float)Math.Sin(u * waves * Math.PI * 2.0));
			}, across, down);
		}

		/// <summary>
		/// The upright front of a hill given as a net from left to right and front to back, round a square way in: without it one
		/// would look into the empty hill beside the wall that holds it back.
		/// </summary>
		public static void Brow(this PieceBuilder b, Vector3[,] hill, float half, float high, float z)
		{
			int across = hill.GetLength(0) - 1;
			Vector3[] frame = { V(-half, 0f, z), V(-half, high, z), V(half, high, z), V(half, 0f, z) };
			Vector3 At(int i)
			{
				float at = i * 3f / across;
				int k = Math.Min(2, (int)at);
				return frame[k] + (frame[k + 1] - frame[k]) * (at - k);
			}
			for (int i = 0; i < across; i++)
			{
				b.Quad(At(i + 1), hill[i + 1, 0], hill[i, 0], At(i));
				// The frame turns its corners between two points of the rim.
				for (int k = 1; k < 3; k++) if (i * 3 < k * across && (i + 1) * 3 > k * across) b.Triangle(At(i + 1), At(i), frame[k]);
			}
		}

		/// <summary>A net with a back of its own a little behind it.</summary>
		public static void TwoSided(this PieceBuilder b, Vector3[,] net, float crease, float thick)
		{
			int nu = net.GetLength(0), nv = net.GetLength(1);
			var back = new Vector3[nv, nu];
			for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
			{
				Vector3 n = Vector3.Cross(net[Math.Min(i + 1, nu - 1), j] - net[Math.Max(i - 1, 0), j], net[i, Math.Min(j + 1, nv - 1)] - net[i, Math.Max(j - 1, 0)]);
				float length = (float)Math.Sqrt(Vector3.Dot(n, n));
				back[j, i] = length < 1e-7f ? net[i, j] : net[i, j] - n * (thick / length);
			}
			b.Net(net, crease);
			b.Net(back, crease);
		}

		/// <summary>How wide a cask is at a part of its height, on the same straight lines its staves are drawn with.</summary>
		private static float Belly(float end, float middle, float t)
		{
			if (t > 0.5f) t = 1f - t;
			return t < 0.22f ? end + (middle * 0.95f - end) * t / 0.22f : middle * (0.95f + 0.05f * (t - 0.22f) / 0.28f);
		}

		/// <summary>An open tub, vat or bucket of staves that widens or narrows upward, with something in it.</summary>
		/// <param name="level">How full it is, 0 to 1; below 0 shows its bottom.</param>
		public static void Tub(this PieceBuilder b, Vector3 foot, float r0, float r1, float h, Swatch filling = Swatch.Water, float level = 0.8f, float wall = 0.03f, Surface staves = Surface.Furniture, int sides = 14, bool hoops = true)
		{
			b.Use(staves);
			float bottom = level >= 0f ? h * level : wall;
			float inner = r0 + (r1 - r0) * (bottom / h) - wall;
			var profile = new List<Vector2> { new Vector2(r0, 0f), new Vector2(r1, h), new Vector2(r1 - wall, h), new Vector2(inner, bottom) };
			if (level < 0f) profile.Add(new Vector2(0f, bottom));
			b.Lathe(foot, profile.ToArray(), sides);
			if (level >= 0f)
			{
				b.Use(filling);
				b.Lathe(foot, new[] { new Vector2(inner + 0.004f, bottom), new Vector2(0f, bottom + (filling == Swatch.Water ? 0f : r1 * 0.12f)) }, sides);
			}
			if (!hoops || !b.Middling) return;
			b.Use(Swatch.Iron);
			foreach (float t in new[] { 0.14f, 0.8f })
			{
				float a = r0 + (r1 - r0) * t, c = r0 + (r1 - r0) * (t + 0.07f);
				b.Round(foot + V(0f, h * t, 0f), foot + V(0f, h * (t + 0.07f), 0f), a + 0.007f, c + 0.007f, b.Sides(sides), false, false);
			}
		}

		/// <summary>A bucket with its handle.</summary>
		public static void Bucket(this PieceBuilder b, Vector3 foot, Swatch filling = Swatch.Water, float level = 0.75f, float size = 1f, float turn = 0f, bool handleUp = false)
		{
			b.Tub(foot, 0.115f * size, 0.15f * size, 0.27f * size, filling, level, 0.018f, Surface.Furniture, 11);
			if (!b.Fine) return;
			b.Use(Swatch.Iron);
			b.Push(foot + V(0f, 0.26f * size, 0f), V(handleUp ? 0f : 78f, turn, 0f));
			b.Tube(Arc(Vector3.zero, 0.15f * size, -90f, 90f, 7), 0.008f, 4);
			b.Pop();
		}

		/// <summary>A cart wheel standing up, its axle along x: hub, spokes, felloes and an iron tyre.</summary>
		public static void Wheel(this PieceBuilder b, Vector3 centre, float radius, float width = 0.07f, int spokes = 10, float turn = 0f, Surface wood = Surface.Furniture)
		{
			b.Push(centre, V(0f, 0f, -90f));
			float w = width * 0.5f, rim = radius * 0.13f + 0.02f;
			b.Use(wood);
			b.Lathe(Vector3.zero, new[] { new Vector2(radius - rim, w), new Vector2(radius - rim, -w), new Vector2(radius - 0.012f, -w), new Vector2(radius - 0.012f, w), new Vector2(radius - rim, w) }, 20);
			b.Lathe(Vector3.zero, new[] { new Vector2(0f, -w * 2.6f), new Vector2(radius * 0.10f, -w * 2.6f), new Vector2(radius * 0.17f, -w), new Vector2(radius * 0.17f, w), new Vector2(radius * 0.10f, w * 2.8f), new Vector2(0f, w * 2.8f) }, 10);
			int count = b.Middling ? spokes : 4;
			for (int i = 0; i < count; i++)
			{
				float a = turn + 360f * i / count;
				b.Beam(On(a, radius * 0.12f), On(a, radius - rim * 0.7f), radius * 0.08f, width * 0.55f, Up, 0.008f, Faces.Front | Faces.Back);
			}
			b.Use(Swatch.Iron);
			b.Lathe(Vector3.zero, new[] { new Vector2(radius - 0.014f, -w * 1.04f), new Vector2(radius, -w * 1.04f), new Vector2(radius, w * 1.04f), new Vector2(radius - 0.014f, w * 1.04f) }, 20);
			b.Pop();
		}

		/// <summary>A wheel cut from one slab, for barrows and poor carts.</summary>
		public static void DiscWheel(this PieceBuilder b, Vector3 centre, float radius, float width = 0.08f, Surface wood = Surface.Furniture)
		{
			b.Push(centre, V(0f, 0f, -90f));
			float w = width * 0.5f;
			b.Use(wood);
			b.Lathe(Vector3.zero, new[] { new Vector2(0f, -w * 1.8f), new Vector2(radius * 0.22f, -w * 1.8f), new Vector2(radius * 0.22f, -w), new Vector2(radius, -w * 0.9f), new Vector2(radius, w * 0.9f), new Vector2(radius * 0.22f, w), new Vector2(radius * 0.22f, w * 1.8f), new Vector2(0f, w * 1.8f) }, 16);
			b.Pop();
		}

		// ── What things are kept in ──

		public static void Sack(this PieceBuilder b, Vector3 foot, float size = 1f, float turn = 0f, float lean = 0f, bool open = false, Swatch filling = Swatch.Straw)
		{
			b.Push(foot, V(lean, turn, 0f), V(size, size, size));
			b.Use(Swatch.Sack);
			if (open)
			{
				b.Lathe(Vector3.zero, new[] { new Vector2(0.17f, 0f), new Vector2(0.235f, 0.08f), new Vector2(0.25f, 0.24f), new Vector2(0.215f, 0.42f), new Vector2(0.24f, 0.47f), new Vector2(0.20f, 0.47f), new Vector2(0.18f, 0.41f) }, 11, 0f, 360f, 70f);
				b.Use(filling);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.20f, 0.42f), new Vector2(0.12f, 0.46f), new Vector2(0f, 0.475f) }, 10, 0f, 360f, 70f);
			}
			else
			{
				b.Lathe(Vector3.zero, new[] { new Vector2(0.17f, 0f), new Vector2(0.24f, 0.08f), new Vector2(0.255f, 0.26f), new Vector2(0.20f, 0.45f), new Vector2(0.075f, 0.56f), new Vector2(0.05f, 0.60f), new Vector2(0.10f, 0.68f), new Vector2(0.02f, 0.66f) }, 11, 0f, 360f, 70f);
				if (b.Fine)
				{
					b.Use(Swatch.Rope);
					b.Round(V(0f, 0.575f, 0f), V(0f, 0.61f, 0f), 0.066f, 0.066f, 8);
				}
			}
			b.Pop();
		}

		/// <summary>A round basket, open, with something heaped in it.</summary>
		public static void Basket(this PieceBuilder b, Vector3 foot, float r = 0.24f, float h = 0.22f, Swatch? filling = null, float lump = 0.05f, bool handle = false)
		{
			b.Use(Surface.Wattle);
			b.Lathe(foot, new[] { new Vector2(r * 0.78f, 0f), new Vector2(r, h), new Vector2(r * 1.05f, h + 0.015f), new Vector2(r * 0.93f, h + 0.012f), new Vector2(r * 0.85f, h * 0.45f), new Vector2(0f, h * 0.42f) }, 12);
			if (handle && b.Middling)
			{
				b.Push(foot + V(0f, h, 0f));
				b.Bent(Arc(Vector3.zero, r * 0.98f, -90f, 90f, 7), 0.013f, 5);
				b.Pop();
			}
			if (filling != null) b.Heaped(foot + V(0f, h * 0.8f, 0f), r * 0.88f, r * 0.45f, filling.Value, lump);
		}

		/// <summary>Round things in a low heap: apples, turnips, coins, eggs. From further off a smooth mound.</summary>
		public static void Heaped(this PieceBuilder b, Vector3 at, float radius, float height, Swatch colour, float lump, Swatch? second = null)
		{
			b.Use(colour);
			b.Lathe(at, new[] { new Vector2(radius, 0f), new Vector2(radius * 0.7f, height * 0.6f), new Vector2(0f, height * 0.95f) }, 9, 0f, 360f, 70f);
			if (!b.Fine) return;
			int count = Math.Min(20, (int)(radius * radius / (lump * lump) * 0.75f));
			for (int i = 0; i < count; i++)
			{
				float t = (float)Math.Sqrt((i + 0.5f) / count), size = lump * b.Random.Between(0.85f, 1.15f);
				b.Use(second != null && i % 3 == 0 ? second.Value : colour);
				b.Ball(at + On(i * 137.5f, radius * t * 0.92f, height * (1f - t * t) * 0.95f + size * 0.15f), V(size, size * 0.92f, size), 6);
			}
		}

		/// <summary>A clay pot or jar, by the shape of its side.</summary>
		public static void Pot(this PieceBuilder b, Vector3 foot, float r, float h, Swatch colour = Swatch.Clay, float neck = 0.55f, int sides = 11, bool open = true)
		{
			b.Use(colour);
			var side = new List<Vector2> { new Vector2(r * 0.55f, 0f), new Vector2(r * 0.93f, h * 0.30f), new Vector2(r, h * 0.52f), new Vector2(r * 0.80f, h * 0.78f), new Vector2(r * neck, h * 0.88f), new Vector2(r * (neck + 0.12f), h) };
			if (open)
			{
				side.Add(new Vector2(r * (neck - 0.06f), h));
				side.Add(new Vector2(r * (neck - 0.08f), h * 0.86f));
				side.Add(new Vector2(0f, h * 0.84f));
			}
			else side.Add(new Vector2(0f, h * 1.03f));
			b.Lathe(foot, side.ToArray(), sides, 0f, 360f, 55f);
		}

		/// <summary>An iron cauldron hanging or standing with its rim at <paramref name="rim"/>.</summary>
		public static void Cauldron(this PieceBuilder b, Vector3 rim, float r, Swatch filling = Swatch.Bread, Swatch metal = Swatch.Iron)
		{
			b.Use(metal);
			b.Lathe(rim, new[] { new Vector2(0f, -r * 1.25f), new Vector2(r * 0.6f, -r * 1.12f), new Vector2(r * 0.98f, -r * 0.66f), new Vector2(r * 1.02f, -r * 0.34f), new Vector2(r * 0.88f, -r * 0.08f), new Vector2(r, 0f), new Vector2(r * 0.86f, 0f), new Vector2(r * 0.84f, -r * 0.2f) }, 14, 0f, 360f, 60f);
			b.Use(filling);
			b.Lathe(rim, new[] { new Vector2(r * 0.85f, -r * 0.2f), new Vector2(0f, -r * 0.17f) }, 14);
		}

		// ── Hay and corn ──

		/// <summary>A bound sheaf standing on its cut end.</summary>
		public static void Sheaf(this PieceBuilder b, Vector3 foot, Vector3 lean, float h = 1.05f, float r = 0.13f)
		{
			Vector3 tip = foot + V(0f, h, 0f) + lean, band = foot + (tip - foot) * 0.55f;
			b.Use(Surface.Reed);
			b.Tube(new[] { foot, foot + (tip - foot) * 0.3f, band, foot + (tip - foot) * 0.8f, tip }, 1f, 8, new[] { r * 1.15f, r * 0.95f, r * 0.62f, r * 1.05f, r * 0.45f });
			if (!b.Fine) return;
			b.Use(Swatch.Straw);
			for (int i = 0; i < 6; i++)
			{
				Vector3 o = On(i * 60f + 20f, r * 0.8f), at = foot + (tip - foot) * 0.86f + o * 0.9f;
				b.Round(at, at + V(o.x * 0.9f, 0.22f, o.z * 0.9f), 0.03f, 0.006f, 4, false, false);
			}
			b.Use(Swatch.Rope);
			Vector3 along = StructureMath.Unit(tip - foot) * 0.02f;
			b.Round(band - along, band + along, r * 0.7f, r * 0.7f, 8);
		}

		/// <summary>A heap of loose hay with stalks standing out of it.</summary>
		public static void HayHeap(this PieceBuilder b, Vector3 centre, Vector3 radii, int detail = 6, int wisps = 14, float floor = float.NegativeInfinity)
		{
			b.Use(Surface.Hay);
			b.Boulder(centre, radii, 0.22f, detail, floor);
			if (!b.Fine) return;
			b.Use(Swatch.Straw);
			for (int i = 0; i < wisps; i++)
			{
				double a = b.Random.Between(0f, 6.28f), u = b.Random.Between(0.1f, 1.2f);
				var d = V((float)(Math.Sin(a) * Math.Cos(u)), (float)Math.Sin(u), (float)(Math.Cos(a) * Math.Cos(u)));
				Vector3 at = centre + Vector3.Scale(d, radii) * 0.9f;
				Vector3 way = StructureMath.Unit(d + V(b.Random.Between(-0.8f, 0.8f), b.Random.Between(-0.3f, 0.5f), b.Random.Between(-0.8f, 0.8f)));
				b.Round(at, at + way * b.Random.Between(0.16f, 0.3f), 0.007f, 0.003f, 3, false, false);
			}
		}

		// ── Stone ──

		/// <summary>Stones in a ring on the ground.</summary>
		public static void StoneRing(this PieceBuilder b, Vector3 centre, float radius, int stones, float size, Surface stone = Surface.Rock, float flat = 0.75f)
		{
			b.Use(stone);
			if (!b.Fine) stones = Math.Max(5, stones * 2 / 3);
			for (int i = 0; i < stones; i++)
			{
				float s = size * b.Random.Between(0.8f, 1.2f), a = 360f * i / stones + b.Random.Between(-4f, 4f);
				float wide = Math.Max(s, (float)(Math.PI * radius / stones) * 1.02f);
				b.Push(centre + On(a, radius * b.Random.Between(0.97f, 1.04f), s * flat * 0.55f), V(b.Random.Between(-8f, 8f), a, b.Random.Between(-8f, 8f)));
				b.Worn(-wide, -s * flat, -s, wide, s * flat, s, s * 0.45f, s * 0.3f);
				b.Pop();
			}
		}

		/// <summary>A lump of rock that sits on the ground.</summary>
		public static void Stone(this PieceBuilder b, Vector3 at, float size, Surface stone = Surface.Rock, int detail = 3)
		{
			b.Use(stone);
			b.Boulder(at + V(0f, size * 0.45f, 0f), V(size, size * 0.8f, size * 0.9f), 0.3f, detail);
		}

		// ── Fire ──

		/// <summary>Sticks leaned together over glowing coals, burning, with the mark that lights it.</summary>
		public static void Fire(this PieceBuilder b, Vector3 at, float size = 1f, bool mark = true)
		{
			b.Use(Swatch.Soot);
			b.Lathe(at, new[] { new Vector2(0.42f * size, 0.005f), new Vector2(0.2f * size, 0.05f * size), new Vector2(0f, 0.06f * size) }, 9);
			for (int i = 0; i < (b.Middling ? 6 : 3); i++)
			{
				float a = i * 60f + b.Random.Between(-14f, 14f);
				b.Use(Surface.Timber);
				b.Round(at + On(a, 0.40f * size, 0.05f * size), at + On(a + 170f, 0.07f * size, 0.36f * size), 0.045f * size, 0.035f * size, 6);
			}
			BuiltinPieces.Coals(b, at + V(0f, 0.08f * size, 0f), 0.26f * size, 0.52f * size);
			if (mark) b.Mark(MarkKind.Fire, at + V(0f, 0.35f * size, 0f), size);
		}

		// ── Tools: along y, the working end down at the point ──

		public enum Tool { Spade, Fork, Pick, Axe, Hammer, Rake, Scythe, Broom, Shovel, Hoe, Pitchfork, Sickle }

		/// <summary>A hand tool leaning somewhere: its foot on the point, tipped back by <paramref name="lean"/> degrees.</summary>
		public static void Hand(this PieceBuilder b, Tool tool, Vector3 foot, float turn = 0f, float lean = 12f, float roll = 0f)
		{
			if (b.Level > 1) return;
			b.Push(foot, V(-lean, turn, roll));
			float h = tool == Tool.Axe || tool == Tool.Hammer ? 0.82f : tool == Tool.Pick ? 0.95f : tool == Tool.Sickle ? 0.2f : tool == Tool.Spade || tool == Tool.Fork ? 1.1f : 1.55f;
			b.Use(Surface.Furniture);
			b.Round(V(0f, tool == Tool.Spade || tool == Tool.Shovel ? 0.26f : 0.04f, 0f), V(0f, h, 0f), 0.017f, 0.015f, 6);
			if (tool == Tool.Spade || tool == Tool.Fork) b.Round(V(-0.07f, h, 0f), V(0.07f, h, 0f), 0.016f, 0.016f, 6);
			b.Use(Swatch.Iron);
			switch (tool)
			{
				case Tool.Spade:
				case Tool.Shovel:
					float w = tool == Tool.Spade ? 0.095f : 0.125f;
					b.Box(-w, 0.03f, -0.008f, w, 0.28f, 0.008f, 0.006f);
					b.Box(-w * 0.7f, 0f, -0.006f, w * 0.7f, 0.04f, 0.006f, 0.004f);
					b.Round(V(0f, 0.24f, 0f), V(0f, 0.42f, 0f), 0.024f, 0.02f, 6);
					break;
				case Tool.Fork:
				case Tool.Pitchfork:
					for (int i = -1; i <= 1; i++) b.Tube(new[] { V(0f, 0.36f, 0f), V(i * 0.07f, 0.29f, 0f), V(i * 0.075f, 0.14f, 0.012f), V(i * 0.07f, 0f, 0f) }, 0.008f, 4);
					break;
				case Tool.Pick:
					b.Push(V(0f, 0.86f, 0f));
					b.Tube(new[] { V(-0.30f, -0.07f, 0f), V(-0.14f, 0f, 0f), V(0f, 0.02f, 0f), V(0.14f, 0f, 0f), V(0.30f, -0.07f, 0f) }, 1f, 5, new[] { 0.006f, 0.018f, 0.028f, 0.018f, 0.006f });
					b.Pop();
					break;
				case Tool.Axe:
					b.Hexa(Corners(-0.02f, 0.67f, -0.018f, 0.05f, 0.785f, 0.018f), 0.004f);
					b.Hexa(new[] { V(0.05f, 0.67f, -0.016f), V(0.17f, 0.59f, -0.002f), V(0.05f, 0.785f, -0.016f), V(0.17f, 0.82f, -0.002f), V(0.05f, 0.67f, 0.016f), V(0.17f, 0.59f, 0.002f), V(0.05f, 0.785f, 0.016f), V(0.17f, 0.82f, 0.002f) }, 0f);
					break;
				case Tool.Hammer:
					b.Box(-0.10f, 0.70f, -0.04f, 0.10f, 0.79f, 0.04f, 0.012f);
					break;
				case Tool.Rake:
					b.Use(Surface.Furniture);
					b.Box(-0.33f, 0.02f, -0.02f, 0.33f, 0.06f, 0.02f, 0.008f, 0);
					for (int i = 0; i < 9 && b.Fine; i++) b.Box(-0.315f + i * 0.077f, 0.02f, 0.01f, -0.30f + i * 0.077f, 0.035f, 0.10f);
					break;
				case Tool.Hoe:
					b.Box(-0.08f, 0f, 0f, 0.08f, 0.012f, 0.14f, 0.003f);
					break;
				case Tool.Scythe:
					b.Plank(new[] { V(0f, 0.01f, 0f), V(0.25f, 0f, 0f), V(0.5f, 0.02f, 0f), V(0.72f, 0.10f, 0f) }, new[] { V(0f, 0.08f, 0f), V(0.25f, 0.08f, 0f), V(0.5f, 0.08f, 0f), V(0.72f, 0.102f, 0f) }, 0.006f);
					break;
				case Tool.Broom:
					b.Use(Swatch.Straw);
					b.Round(V(0f, 0f, 0f), V(0f, 0.38f, 0f), 0.10f, 0.028f, 8);
					break;
				case Tool.Sickle:
					b.Tube(new[] { V(0f, 0.2f, 0f), V(0.12f, 0.3f, 0f), V(0.26f, 0.28f, 0f), V(0.33f, 0.16f, 0f) }, 1f, 4, new[] { 0.012f, 0.014f, 0.012f, 0.004f });
					break;
			}
			b.Pop();
		}

		/// <summary>A hide stretched flat in the middle of a frame that faces +z, its edge scalloped where the thongs pull.</summary>
		public static void Stretched(this PieceBuilder b, Vector3 centre, float half, float tall, Surface skin = Surface.Hide)
		{
			b.Use(skin);
			int points = b.Fine ? 20 : 10;
			var outline = new List<Vector2>();
			for (int i = 0; i < points; i++)
			{
				double a = Math.PI * 2.0 * i / points;
				// A beast's outline: legs at the corners, drawn in between two thongs.
				float reach = (i % 2 == 0 ? 1f : 0.88f) * (1f + 0.16f * (float)Math.Abs(Math.Sin(2.0 * a)));
				outline.Add(new Vector2(centre.x + (float)Math.Sin(a) * half * reach, centre.y + (float)Math.Cos(a) * tall * reach));
			}
			b.Extrude(outline, centre.z - 0.008f, centre.z + 0.008f);
		}

		// ── Bones ──

		/// <summary>The wall that closes the far end of a vault, no wider than the vault itself, seen from +z.</summary>
		public static void VaultEnd(this PieceBuilder b, float half, float low, float spring, float rise, float z)
		{
			b.Quad(new Vector3(half, low, z), new Vector3(half, spring, z), new Vector3(-half, spring, z), new Vector3(-half, low, z));
			for (int k = 0; k < 8; k++)
			{
				double p = Math.PI * k / 8, q = Math.PI * (k + 1) / 8;
				b.Triangle(new Vector3(0f, spring, z), new Vector3(half * (float)Math.Cos(q), spring + rise * (float)Math.Sin(q), z), new Vector3(half * (float)Math.Cos(p), spring + rise * (float)Math.Sin(p), z));
			}
		}

		/// <summary>A skull that looks towards its bearing; horned and long in the face when it was no human's.</summary>
		/// <param name="at">The middle of the head.</param>
		public static void Skull(this PieceBuilder b, Vector3 at, float yaw, float size = 1f, bool beast = false)
		{
			b.Use(Surface.Bone);
			b.Push(at, V(0f, yaw, 0f), Vector3.one * size);
			b.Ball(V(0f, 0.03f, -0.01f), V(0.085f, 0.085f, 0.105f), b.Fine ? 9 : 5);
			if (b.Middling)
			{
				float snout = beast ? 0.19f : 0.1f;
				b.Hexa(new[] { V(-0.055f, -0.1f, 0f), V(0.055f, -0.1f, 0f), V(-0.075f, 0.02f, 0f), V(0.075f, 0.02f, 0f), V(-0.04f, -0.1f, snout), V(0.04f, -0.1f, snout), V(-0.062f, 0.035f, 0.09f), V(0.062f, 0.035f, 0.09f) }, 0.01f);
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.036f, 0.035f, 0.086f), V(0.022f, 0.022f, 0.014f), 6);
				b.Use(Surface.Bone);
				if (beast) for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.07f, 0.06f, -0.01f), V(k * 0.17f, 0.1f, 0f), V(k * 0.22f, 0.21f, 0.04f) }, 1f, 5, new[] { 0.028f, 0.02f, 0.003f });
			}
			b.Pop();
		}

		/// <summary>A bone with its knuckles.</summary>
		public static void Bone(this PieceBuilder b, Vector3 from, Vector3 to, float r = 0.022f)
		{
			b.Use(Surface.Bone);
			b.Round(from, to, r, r * 0.9f, 5, false, false);
			if (!b.Fine) return;
			foreach (Vector3 end in new[] { from, to }) b.Ball(end, V(r * 1.8f, r * 1.6f, r * 1.8f), 5);
		}
	}
}
