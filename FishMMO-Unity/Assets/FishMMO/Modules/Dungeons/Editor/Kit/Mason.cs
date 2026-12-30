#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Cuts the pieces of the kits: bevelled stones, mouldings, drums, sheets of rock. Works in a frame that can be moved and
	/// turned; the metres painted on a face are always those of the piece itself, so a texture runs on from stone to stone and
	/// into the next cell.
	/// </summary>
	public sealed class Mason
	{
		/// <summary>The faces of a block, for what is seen of it.</summary>
		[Flags]
		public enum Faces
		{
			Left = 1, Right = 2, Below = 4, Over = 8, Front = 16, Back = 32,
			Sides = Left | Right, All = 63,
		}

		public readonly KitPiece Piece;
		public readonly DungeonRandom Random;
		/// <summary>The light version, for rooms seen from afar: the same outline where pieces meet, and nothing smaller than a hand.</summary>
		public readonly bool Far;
		/// <summary>Metres the paint of the next faces is moved by: a stone cut from another block than the one beside it.</summary>
		public Vector2 Paint = Vector2.zero;
		private Vector3 origin = Vector3.zero, right = Vector3.right, up = Vector3.up, outward = Vector3.forward;

		public Mason(DungeonRole role, string name, bool far = false, KitShape shape = KitShape.Usual)
		{
			Far = far;
			Piece = new KitPiece { Role = role, Name = name, Shape = shape };
			ulong seed = 1469598103934665603UL;
			foreach (char c in name)
			{
				seed = unchecked((seed ^ c) * 1099511628211UL);
			}
			Random = new DungeonRandom(DungeonRandom.Mix(seed, (ulong)role));
		}

		// ── The frame ─────────────────────────────────────────────────

		/// <summary>Works from here on about a point, X along <paramref name="x"/>, Y along <paramref name="y"/>, Z along <paramref name="z"/>.</summary>
		public Mason Stand(Vector3 at, Vector3 x, Vector3 y, Vector3 z)
		{
			origin = at;
			right = x;
			up = y;
			outward = z;
			return this;
		}

		public Mason Stand(Vector3 at) => Stand(at, Vector3.right, Vector3.up, Vector3.forward);

		public Mason Home() => Stand(Vector3.zero);

		/// <summary>The frame turned about the upright axis, degrees.</summary>
		public Mason Turned(Vector3 at, float degrees)
		{
			float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
			return Stand(at, new Vector3(c, 0f, -s), Vector3.up, new Vector3(s, 0f, c));
		}

		public Vector3 At(float x, float y, float z) => origin + right * x + up * y + outward * z;
		public Vector3 At(Vector3 p) => At(p.x, p.y, p.z);
		public Vector3 Way(float x, float y, float z) => right * x + up * y + outward * z;

		// ── Faces ─────────────────────────────────────────────────────

		/// <summary>A flat convex face; the corners in order round it, the normal and the way its courses run in the frame.</summary>
		public void Face(DungeonSurface surface, Vector3 normal, Vector3 along, params Vector3[] corners)
		{
			Vector3 n = Way(normal.x, normal.y, normal.z).normalized, a = Way(along.x, along.y, along.z);
			a = (a - n * Vector3.Dot(a, n)).normalized;
			Vector3 v = Vector3.Cross(n, a);
			// Up the way people expect, so courses and grain are never upside down.
			if (Mathf.Abs(v.y) > 0.01f ? v.y < 0f : v.z < -0.01f || Mathf.Abs(v.z) <= 0.01f && v.x < 0f)
			{
				v = -v;
			}
			DungeonMeshPart part = Piece.Part(surface);
			int first = part.Positions.Count;
			// A slope is painted as the upright or the level face it leads to, so the paint runs on over the edge between them.
			bool level = Mathf.Abs(a.y) < 0.001f && Mathf.Abs(n.y) > 0.001f && Mathf.Abs(n.y) < 0.999f, flat = Mathf.Abs(n.y) > 0.75f;
			foreach (Vector3 corner in corners)
			{
				Vector3 at = At(corner);
				int made = part.Vertex(at, n, a, v);
				if (level)
				{
					Vector3 over = flat ? new Vector3(v.x, 0f, v.z).normalized : Vector3.up;
					part.Uv[made] = new Vector2(part.Uv[made].x, Vector3.Dot(at, over));
				}
				part.Uv[made] += Paint;
			}
			for (int i = 2; i < corners.Length; i++)
			{
				part.Triangle(first, first + i - 1, first + i, n);
			}
		}

		/// <summary>A flat face whose normal is its own, on the side of <paramref name="toward"/>.</summary>
		public void Facet(DungeonSurface surface, Vector3 toward, Vector3 along, params Vector3[] corners)
		{
			Vector3 normal = Vector3.zero;
			for (int i = 2; i < corners.Length && normal.sqrMagnitude < 1e-10f; i++)
			{
				normal = Vector3.Cross(corners[i - 1] - corners[0], corners[i] - corners[0]);
			}
			if (normal.sqrMagnitude < 1e-12f)
			{
				return;
			}
			normal = normal.normalized;
			Face(surface, Vector3.Dot(normal, toward) < 0f ? -normal : normal, along, corners);
		}

		/// <summary>A flat face lit as a part of a round one: a normal for each corner, which welding leaves alone.</summary>
		public void Round(DungeonSurface surface, Vector3 toward, Vector3 along, Vector3[] corners, Vector3[] normals)
		{
			DungeonMeshPart part = Piece.Part(surface);
			int first = part.Positions.Count;
			Facet(surface, toward, along, corners);
			for (int i = first; i < part.Positions.Count; i++)
			{
				Vector3 n = normals[i - first];
				part.Normals[i] = Way(n.x, n.y, n.z).normalized;
				Piece.Keep(part, i);
			}
		}

		/// <summary>An upright face across the frame, seen from -Z.</summary>
		public void Plane(DungeonSurface surface, float x0, float x1, float y0, float y1, float z)
		{
			if (x1 - x0 > 0.001f && y1 - y0 > 0.001f)
			{
				Face(surface, Vector3.back, Vector3.right, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z));
			}
		}

		/// <summary>An upright face with rectangular holes in it, cut so that every corner meets corners.</summary>
		public void Plane(DungeonSurface surface, float x0, float x1, float y0, float y1, float z, List<Rect> holes)
		{
			if (holes == null || holes.Count == 0)
			{
				Plane(surface, x0, x1, y0, y1, z);
				return;
			}
			var xs = new SortedSet<float> { x0, x1 };
			var ys = new SortedSet<float> { y0, y1 };
			foreach (Rect hole in holes)
			{
				xs.Add(Mathf.Clamp(hole.xMin, x0, x1));
				xs.Add(Mathf.Clamp(hole.xMax, x0, x1));
				ys.Add(Mathf.Clamp(hole.yMin, y0, y1));
				ys.Add(Mathf.Clamp(hole.yMax, y0, y1));
			}
			var columns = new List<float>(xs);
			var rows = new List<float>(ys);
			for (int j = 0; j + 1 < rows.Count; j++)
			{
				for (int i = 0; i + 1 < columns.Count; i++)
				{
					var middle = new Vector2((columns[i] + columns[i + 1]) * 0.5f, (rows[j] + rows[j + 1]) * 0.5f);
					if (!holes.Exists(h => h.Contains(middle)))
					{
						Plane(surface, columns[i], columns[i + 1], rows[j], rows[j + 1], z);
					}
				}
			}
		}

		/// <summary>The sides and the back of a hole in an upright face.</summary>
		public void Pocket(DungeonSurface sides, DungeonSurface back, Rect hole, float z, float depth)
		{
			float x0 = hole.xMin, x1 = hole.xMax, y0 = hole.yMin, y1 = hole.yMax, w = z + depth;
			Plane(back, x0, x1, y0, y1, w);
			Face(sides, Vector3.right, Vector3.forward, new Vector3(x0, y0, z), new Vector3(x0, y0, w), new Vector3(x0, y1, w), new Vector3(x0, y1, z));
			Face(sides, Vector3.left, Vector3.forward, new Vector3(x1, y0, z), new Vector3(x1, y0, w), new Vector3(x1, y1, w), new Vector3(x1, y1, z));
			Face(sides, Vector3.up, Vector3.right, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y0, w), new Vector3(x0, y0, w));
			Face(sides, Vector3.down, Vector3.right, new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y1, w), new Vector3(x0, y1, w));
		}

		// ── Stones ────────────────────────────────────────────────────

		/// <summary>Edges shorter than this, in metres, lose no pieces, and how many of the others do.</summary>
		private const float Longest = 0.42f, Knocked = 0.2f;

		/// <summary>Whether pieces break out of it: wood and iron wear another way.</summary>
		private static bool Worn(DungeonSurface surface) => surface == DungeonSurface.Wall || surface == DungeonSurface.Floor || surface == DungeonSurface.Trim || surface == DungeonSurface.Rubble;

		/// <summary>
		/// A block with its seen edges cut off. A face that is not seen (against a wall, under a floor) is left out, and the
		/// faces beside it run square into it.
		/// </summary>
		public void Block(DungeonSurface surface, Vector3 low, Vector3 high, float bevel, Faces seen = Faces.All)
		{
			Vector3 size = high - low;
			if (size.x < 0.004f || size.y < 0.004f || size.z < 0.004f)
			{
				return;
			}
			bevel = Far ? 0f : Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.45f);
			// Pieces knocked out of the long edges, more of them than stone was lost anywhere else. By where the block is: nothing is drawn for it.
			var chips = new Dictionary<int, (float From, float To, float Deep)>();
			if (bevel >= 0.02f && Mathf.Max(size.x, Mathf.Max(size.y, size.z)) >= Longest && Worn(surface))
			{
				Vector3 place = At(low) + At(high);
				for (int e = 0; e < 12; e++)
				{
					// The edges by the way they run, and which of the four that run so.
					float length = size[e >> 2];
					float Own(int which) => RockProfile.Hash(Mathf.RoundToInt(place.x * 64f) + e * 131, Mathf.RoundToInt(place.y * 64f) + which * 977, Mathf.RoundToInt(place.z * 64f) + 5);
					if (length < Longest || Own(0) > Knocked)
					{
						continue;
					}
					// Never past the middle of a thin block, nor into the chip round the corner.
					float wide = Mathf.Min(0.1f + 0.22f * Own(1), length * 0.4f), thin = Mathf.Min(size[((e >> 2) + 1) % 3], size[((e >> 2) + 2) % 3]);
					float gone = Mathf.Min(bevel * (0.7f + 1.1f * Own(3)), Mathf.Min(0.045f, thin * 0.35f - bevel));
					if (gone < 0.008f || length < bevel * 4f + wide * 1.1f)
					{
						continue;
					}
					float at = Mathf.Lerp(bevel * 2f + wide * 0.5f, length - bevel * 2f - wide * 0.5f, Own(2));
					chips.Add(e, (at - wide * 0.5f, at + wide * 0.5f, gone));
				}
			}
			// The chip in the edge between the face at one end of an axis and that at an end of another.
			bool Chip(int axis, int side, int other, int end, out (float From, float To, float Deep) chip)
			{
				int runs = 3 - axis - other, first = (runs + 1) % 3, one = axis == first ? side : end, two = axis == first ? end : side;
				return chips.TryGetValue(runs * 4 + (one < 0 ? 0 : 1) + (two < 0 ? 0 : 2), out chip);
			}
			// What a chip takes out of a face's edge: where it begins, its deepest place and where it ends, along the edge.
			void Chipped(int axis, int side, int other, int end, (float From, float To, float Deep) chip, List<Vector3> into)
			{
				int runs = 3 - axis - other;
				for (int i = 0; i < 3; i++)
				{
					Vector3 q = Vector3.zero;
					q[axis] = side < 0 ? low[axis] : high[axis];
					q[other] = (end < 0 ? low[other] : high[other]) - (bevel + (i == 1 ? chip.Deep : 0f)) * end;
					q[runs] = low[runs] + (i == 0 ? chip.From : i == 2 ? chip.To : Mathf.Lerp(chip.From, chip.To, 0.38f));
					into.Add(q);
				}
			}
			var rim = new List<Vector3>();
			var near = new List<Vector3>();
			var away = new List<Vector3>();
			bool Seen(int axis, int side) => (seen & (Faces)(1 << (axis == 2 ? side < 0 ? 4 : 5 : axis * 2 + (side < 0 ? 0 : 1)))) != 0;
			// A corner of the face at one end of an axis, drawn in from the edges it shares with other seen faces.
			Vector3 P(int axis, int side, int sj, int sk)
			{
				int j = (axis + 1) % 3, k = (axis + 2) % 3;
				Vector3 p = Vector3.zero;
				p[axis] = side < 0 ? low[axis] : high[axis];
				p[j] = (sj < 0 ? low[j] : high[j]) - (Seen(j, sj) ? bevel * sj : 0f);
				p[k] = (sk < 0 ? low[k] : high[k]) - (Seen(k, sk) ? bevel * sk : 0f);
				return p;
			}
			for (int axis = 0; axis < 3; axis++)
			{
				int j = (axis + 1) % 3, k = (axis + 2) % 3;
				for (int side = -1; side <= 1; side += 2)
				{
					if (!Seen(axis, side))
					{
						continue;
					}
					Vector3 normal = Vector3.zero;
					normal[axis] = side;
					Vector3 along = axis == 0 ? Vector3.forward : Vector3.right;
					rim.Clear();
					for (int e = 0; e < 4 && chips.Count > 0; e++)
					{
						// Round the face: along its first way at the low end of the second, up, back, down.
						rim.Add(e == 0 ? P(axis, side, -1, -1) : e == 1 ? P(axis, side, 1, -1) : e == 2 ? P(axis, side, 1, 1) : P(axis, side, -1, 1));
						int other = (e & 1) == 0 ? k : j, end = e == 1 || e == 2 ? 1 : -1;
						if (Seen(other, end) && Chip(axis, side, other, end, out (float From, float To, float Deep) chip))
						{
							int from = rim.Count;
							Chipped(axis, side, other, end, chip, rim);
							if (e > 1)
							{
								rim.Reverse(from, 3);
							}
						}
					}
					if (rim.Count > 4)
					{
						// Cut from its middle: with pieces out of its rim no corner of it sees all the others.
						Vector3 middle = (P(axis, side, -1, -1) + P(axis, side, 1, 1)) * 0.5f;
						for (int e = 0; e < rim.Count; e++)
						{
							Face(surface, normal, along, middle, rim[e], rim[(e + 1) % rim.Count]);
						}
					}
					else
					{
						Face(surface, normal, along, P(axis, side, -1, -1), P(axis, side, 1, -1), P(axis, side, 1, 1), P(axis, side, -1, 1));
					}
					if (bevel <= 0f)
					{
						continue;
					}
					// The cut edge towards the next axis.
					for (int sj = -1; sj <= 1; sj += 2)
					{
						if (!Seen(j, sj))
						{
							continue;
						}
						// The face at the end of j has this axis as its own second one.
						Vector3 a0 = P(axis, side, sj, -1), a1 = P(axis, side, sj, 1), b0 = P(j, sj, -1, side), b1 = P(j, sj, 1, side);
						Vector3 slope = normal;
						slope[j] = sj;
						Vector3 edge = Vector3.zero;
						edge[k] = 1f;
						if (Chip(axis, side, j, sj, out (float From, float To, float Deep) gone))
						{
							near.Clear();
							away.Clear();
							near.Add(a0);
							away.Add(b0);
							Chipped(axis, side, j, sj, gone, near);
							Chipped(j, sj, axis, side, gone, away);
							near.Add(a1);
							away.Add(b1);
							for (int e = 0; e + 1 < near.Count; e++)
							{
								Facet(surface, slope, edge, near[e], near[e + 1], away[e + 1]);
								Facet(surface, slope, edge, near[e], away[e + 1], away[e]);
							}
						}
						else
						{
							Face(surface, slope, edge, a0, a1, b1, b0);
						}
						for (int sk = -1; sk <= 1 && axis == 0; sk += 2)
						{
							if (Seen(k, sk))
							{
								Facet(surface, new Vector3(side, sj, sk), Vector3.right, P(0, side, sj, sk), P(1, sj, sk, side), P(2, sk, side, sj));
							}
						}
					}
				}
			}
		}

		/// <summary>A stone standing out of an upright face that looks to -Z: its front, and four slopes back to the wall.</summary>
		public void Boss(DungeonSurface surface, float x0, float x1, float y0, float y1, float z, float proud, float bevel)
		{
			float w = z - proud;
			var a = new Vector3(x0, y0, z);
			var b = new Vector3(x1, y0, z);
			var c = new Vector3(x1, y1, z);
			var d = new Vector3(x0, y1, z);
			var e = new Vector3(x0 + bevel, y0 + bevel, w);
			var f = new Vector3(x1 - bevel, y0 + bevel, w);
			var g = new Vector3(x1 - bevel, y1 - bevel, w);
			var h = new Vector3(x0 + bevel, y1 - bevel, w);
			Face(surface, Vector3.back, Vector3.right, e, f, g, h);
			Facet(surface, new Vector3(0f, -1f, -0.2f), Vector3.right, a, b, f, e);
			Facet(surface, new Vector3(0f, 1f, -0.2f), Vector3.right, h, g, c, d);
			Facet(surface, new Vector3(-1f, 0f, -0.2f), Vector3.up, a, e, h, d);
			Facet(surface, new Vector3(1f, 0f, -0.2f), Vector3.up, f, b, c, g);
		}

		/// <summary>
		/// A moulding along X: the outline from its foot to its head as (z, y), seen from -Z. Its ends are closed when asked.
		/// </summary>
		public void Moulding(DungeonSurface surface, float x0, float x1, IReadOnlyList<Vector2> outline, bool leftEnd = false, bool rightEnd = false)
		{
			if (x1 - x0 < 0.005f)
			{
				return;
			}
			for (int i = 0; i + 1 < outline.Count; i++)
			{
				Vector2 p = outline[i], q = outline[i + 1], d = (q - p).normalized;
				// To the left of the way up the outline is out of the wall.
				var normal = new Vector3(0f, d.x, -d.y);
				Face(surface, normal, Vector3.right, new Vector3(x0, p.y, p.x), new Vector3(x1, p.y, p.x), new Vector3(x1, q.y, q.x), new Vector3(x0, q.y, q.x));
			}
			for (int end = -1; end <= 1; end += 2)
			{
				if (!(end < 0 ? leftEnd : rightEnd))
				{
					continue;
				}
				float x = end < 0 ? x0 : x1, z = float.MinValue;
				foreach (Vector2 p in outline)
				{
					z = Mathf.Max(z, p.x);
				}
				for (int i = 0; i + 1 < outline.Count; i++)
				{
					Vector2 p = outline[i], q = outline[i + 1];
					Facet(surface, Vector3.right * end, Vector3.forward, new Vector3(x, p.y, z), new Vector3(x, p.y, p.x), new Vector3(x, q.y, q.x), new Vector3(x, q.y, z));
				}
			}
		}

		/// <summary>
		/// A turned piece: rings of (radius, height) from the foot up, with so many sides, closed at both ends when asked. A flat
		/// side looks along each axis when the number is a multiple of four.
		/// </summary>
		public void Turn(DungeonSurface surface, Vector3 foot, IReadOnlyList<Vector2> rings, int sides, bool footed = false, bool head = false, bool smooth = false, float twist = 0.5f)
		{
			Vector3 P(int i, Vector2 ring)
			{
				float a = (i + twist) * Mathf.PI * 2f / sides;
				return foot + new Vector3(Mathf.Cos(a) * ring.x, ring.y, Mathf.Sin(a) * ring.x);
			}
			float widest = 0f;
			foreach (Vector2 ring in rings)
			{
				widest = Mathf.Max(widest, ring.x);
			}
			float per = 2f * widest * Mathf.Sin(Mathf.PI / sides);
			DungeonMeshPart part = Piece.Part(surface);
			// The grain of wood runs along the shaft.
			bool grain = surface == DungeonSurface.Wood;
			for (int r = 0; r + 1 < rings.Count; r++)
			{
				Vector2 low = rings[r], high = rings[r + 1];
				var slope = new Vector2(high.y - low.y, low.x - high.x);
				if (slope.sqrMagnitude < 1e-9f)
				{
					continue;
				}
				slope = slope.normalized;
				for (int i = 0; i < sides; i++)
				{
					Vector3 a = P(i, low), b = P(i + 1, low), c = P(i + 1, high), d = P(i, high);
					float m = (i + 0.5f + twist) * Mathf.PI * 2f / sides;
					if (!smooth)
					{
						var normal = new Vector3(Mathf.Cos(m) * slope.x, slope.y, Mathf.Sin(m) * slope.x);
						Facet(surface, normal, grain ? Vector3.up : new Vector3(-Mathf.Sin(m), 0f, Mathf.Cos(m)), a, b, c, d);
						continue;
					}
					int first = part.Positions.Count;
					for (int k = 0; k < 4; k++)
					{
						bool next = k == 1 || k == 2, over = k > 1;
						float t = (i + twist + (next ? 1f : 0f)) * Mathf.PI * 2f / sides;
						Vector3 normal = Way(Mathf.Cos(t) * slope.x, slope.y, Mathf.Sin(t) * slope.x).normalized, along = Way(-Mathf.Sin(t), 0f, Mathf.Cos(t)).normalized;
						Vector2 ring = over ? high : low;
						Vector3 climb = Vector3.Cross(along, normal);
						int v = grain ? part.Vertex(At(P(i + (next ? 1 : 0), ring)), normal, climb, along) : part.Vertex(At(P(i + (next ? 1 : 0), ring)), normal, along, climb);
						float round = (i + (next ? 1f : 0f)) * per;
						part.Uv[v] = grain ? new Vector2(ring.y, round) : new Vector2(round, ring.y);
						Piece.Keep(part, v);
					}
					Vector3 facing = Way(Mathf.Cos(m) * slope.x, slope.y, Mathf.Sin(m) * slope.x);
					part.Triangle(first, first + 1, first + 2, facing);
					part.Triangle(first, first + 2, first + 3, facing);
				}
			}
			for (int end = 0; end < 2; end++)
			{
				if (!(end == 0 ? footed : head))
				{
					continue;
				}
				Vector2 ring = rings[end == 0 ? 0 : rings.Count - 1];
				var corners = new Vector3[sides];
				for (int i = 0; i < sides; i++)
				{
					corners[i] = P(i, ring);
				}
				Face(surface, end == 0 ? Vector3.down : Vector3.up, Vector3.right, corners);
			}
		}

		/// <summary>A broken stone lying any way, sunk a little into the ground: a box with its corners pulled about.</summary>
		public void Lump(DungeonSurface surface, Vector3 at, float size, float flat = 0.7f)
		{
			if (Far && size < 0.35f)
			{
				return;
			}
			float yaw = Random.Range(0f, 6.28f), tilt = Random.Range(-0.35f, 0.35f);
			Vector3 x = new Vector3(Mathf.Cos(yaw), Mathf.Sin(tilt), Mathf.Sin(yaw)).normalized;
			Vector3 z = Vector3.Cross(x, Vector3.up).normalized, y = Vector3.Cross(z, x).normalized;
			var half = new Vector3(size * Random.Range(0.42f, 0.6f), size * flat * Random.Range(0.35f, 0.5f), size * Random.Range(0.34f, 0.5f));
			var p = new Vector3[8];
			for (int i = 0; i < 8; i++)
			{
				float over = (i & 2) == 0 ? 1f : Random.Range(0.55f, 0.9f);
				Vector3 q = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
				q = new Vector3(q.x * over * Random.Range(0.8f, 1.1f), q.y * Random.Range(0.75f, 1.1f), q.z * over * Random.Range(0.8f, 1.1f));
				p[i] = at + x * q.x + y * q.y + z * q.z;
			}
			// Drawn whether used or not: whatever is cut after it stays as it is.
			int own = 0;
			for (int i = 0; i < 5; i++)
			{
				own = own * 2 + (Random.Chance(0.5f) ? 1 : 0);
			}
			Broken(surface, p, at, size, own + (int)(yaw * 1000f), Far ? 1 : size < 0.16f ? 2 : size < 0.7f ? 3 : 4, 0.8f);
		}

		/// <summary>Noise in space, 0 to 1.</summary>
		private static float Speck(float x, float y, float z, int seed)
		{
			int layer = Mathf.FloorToInt(z);
			return Mathf.Lerp(RockProfile.Noise(x, y, seed + layer * 57), RockProfile.Noise(x, y, seed + (layer + 1) * 57), RockProfile.Smooth(0f, 1f, z - layer));
		}

		/// <summary>
		/// A stone between eight corners as it lies in a scree: a block with its corners and edges broken off along flat faces, and
		/// those a little uneven. The corners run along the first axis, then the second, then the third.
		/// </summary>
		/// <param name="cells">Squares along each side of each of its faces.</param>
		/// <param name="gone">How much of a corner breaks off, from 0 for a hewn block to 1 for a pebble.</param>
		internal void Broken(DungeonSurface surface, Vector3[] p, Vector3 middle, float size, int seed, int cells, float gone = 0.5f, float uneven = 0.05f)
		{
			// The faces it broke along: each takes off one corner or one edge, square to nothing.
			var breaks = new List<(Vector3 N, float H)>();
			for (int i = 0; i < 9; i++)
			{
				float Own(int which) => RockProfile.Hash(i, which, seed);
				int corner = (int)(Own(0) * 7.99f);
				Vector3 way = p[corner] - middle;
				if (i > 4)
				{
					// The middle of an edge: that corner and the next one along an axis.
					way = (way + p[corner ^ (1 << (int)(Own(1) * 2.99f))] - middle) * 0.5f;
				}
				Vector3 n = (way.normalized + new Vector3(Own(2) - 0.5f, Own(3) - 0.5f, Own(4) - 0.5f) * 0.7f).normalized;
				breaks.Add((n, Vector3.Dot(way, n) * Mathf.Lerp(1f, Mathf.Lerp(0.62f, 0.95f, Own(5)), gone)));
			}
			Vector3 Skin(Vector3 c)
			{
				Vector3 q = Vector3.zero;
				for (int i = 0; i < 8; i++)
				{
					q += p[i] * (((i & 1) == 0 ? 1f - c.x : 1f + c.x) * ((i & 2) == 0 ? 1f - c.y : 1f + c.y) * ((i & 4) == 0 ? 1f - c.z : 1f + c.z) * 0.125f);
				}
				Vector3 way = q - middle;
				foreach ((Vector3 n, float h) in breaks)
				{
					float over = Vector3.Dot(way, n);
					way *= over > h ? h / over : 1f;
				}
				float rough = Speck(c.x * 1.7f + 9f, c.y * 1.7f + 5f, c.z * 1.7f + 7f, seed + 11);
				return middle + way - way.normalized * (size * uneven * rough);
			}
			for (int side = 0; side < 6; side++)
			{
				int axis = side >> 1, j = (axis + 1) % 3, k = (axis + 2) % 3;
				float sign = (side & 1) == 0 ? -1f : 1f;
				Vector3 Place(int u, int v)
				{
					Vector3 c = Vector3.zero;
					c[axis] = sign;
					// Closer together towards the edges, where most of it is broken.
					c[j] = Mathf.Sin((u / (float)cells - 0.5f) * Mathf.PI);
					c[k] = Mathf.Sin((v / (float)cells - 0.5f) * Mathf.PI);
					return c;
				}
				Vector3 straight = Vector3.zero;
				straight[axis] = sign;
				Vector3 toward = (Skin(straight) - middle).normalized, facing = Way(toward.x, toward.y, toward.z).normalized;
				bool level = Mathf.Abs(facing.y) > 0.7f;
				Vector3 along = level ? Vector3.right : new Vector3(-facing.z, 0f, facing.x).normalized, up = level ? Vector3.forward : Vector3.up;
				Sheet(surface, cells, cells, (u, v) => Skin(Place(u, v)), (u, v) =>
				{
					Vector3 q = At(Skin(Place(u, v)));
					return new Vector2(Vector3.Dot(q, along), Vector3.Dot(q, up)) + Paint;
				}, toward, crease: 24f);
			}
		}

		// ── Rock ──────────────────────────────────────────────────────

		/// <summary>
		/// A sheet of rock: a grid of points with smooth light over it. <paramref name="point"/> gives a corner in the frame,
		/// <paramref name="uv"/> its metres, <paramref name="normal"/> its normal where a neighbour has to agree on it, or zero.
		/// </summary>
		/// <param name="crease">Degrees between two faces past which the edge between them stays sharp.</param>
		/// <param name="rising">Whether a square of the grid is cut from its low corner to its high one; left out, the shorter way.</param>
		public void Sheet(DungeonSurface surface, int nu, int nv, Func<int, int, Vector3> point, Func<int, int, Vector2> uv, Vector3 toward, Func<int, int, Vector3> normal = null, Func<int, int, bool> hole = null, float crease = 180f, int variant = 0, Func<int, int, bool> rising = null)
		{
			var points = new Vector3[(nu + 1) * (nv + 1)];
			for (int j = 0; j <= nv; j++)
			{
				for (int i = 0; i <= nu; i++)
				{
					points[j * (nu + 1) + i] = At(point(i, j));
				}
			}
			var faces = new List<Vector3Int>();
			for (int j = 0; j < nv; j++)
			{
				for (int i = 0; i < nu; i++)
				{
					if (hole != null && hole(i, j))
					{
						continue;
					}
					int a = j * (nu + 1) + i, b = a + 1, c = b + nu + 1, d = a + nu + 1;
					// Cut along the shorter diagonal: rock breaks into the nearer corners.
					if (rising != null ? rising(i, j) : (points[a] - points[c]).sqrMagnitude <= (points[b] - points[d]).sqrMagnitude)
					{
						faces.Add(new Vector3Int(a, b, c));
						faces.Add(new Vector3Int(a, c, d));
					}
					else
					{
						faces.Add(new Vector3Int(a, b, d));
						faces.Add(new Vector3Int(b, c, d));
					}
				}
			}
			Skin(surface, points, faces, k => uv(k % (nu + 1), k / (nu + 1)), toward, normal != null ? k => normal(k % (nu + 1), k / (nu + 1)) : (Func<int, Vector3>)null, crease, variant);
		}

		/// <summary>
		/// Any sheet of triangles with smooth light over it: <paramref name="points"/> already in the piece's own frame, all of
		/// the triangles running round the same way.
		/// </summary>
		public void Skin(DungeonSurface surface, IReadOnlyList<Vector3> points, IReadOnlyList<Vector3Int> triangles, Func<int, Vector2> uv, Vector3 toward, Func<int, Vector3> normal = null, float crease = 180f, int variant = 0)
		{
			Vector3 facing = Way(toward.x, toward.y, toward.z).normalized;
			var faces = new List<(int A, int B, int C, Vector3 N)>();
			Vector3 all = Vector3.zero;
			foreach (Vector3Int t in triangles)
			{
				Vector3 n = Vector3.Cross(points[t.y] - points[t.x], points[t.z] - points[t.x]);
				if (n.sqrMagnitude > 1e-12f)
				{
					faces.Add((t.x, t.y, t.z, n));
					all += n;
				}
			}
			float sign = Vector3.Dot(all, facing) < 0f ? -1f : 1f, sharp = Mathf.Cos(crease * Mathf.Deg2Rad);
			var round = new List<int>[points.Count];
			for (int f = 0; f < faces.Count; f++)
			{
				(round[faces[f].A] ??= new List<int>()).Add(f);
				(round[faces[f].B] ??= new List<int>()).Add(f);
				(round[faces[f].C] ??= new List<int>()).Add(f);
			}
			DungeonMeshPart part = Piece.Part(surface, variant);
			var made = new List<(Vector3 N, int V)>[points.Count];
			int Corner(int k, int f)
			{
				Vector3 n = Vector3.zero, own = faces[f].N.normalized, agreed = normal != null ? normal(k) : Vector3.zero;
				if (agreed.sqrMagnitude > 0.01f)
				{
					n = Way(agreed.x, agreed.y, agreed.z).normalized;
				}
				else
				{
					foreach (int g in round[k])
					{
						n += Vector3.Dot(faces[g].N.normalized, own) >= sharp ? faces[g].N : Vector3.zero;
					}
					n = n.normalized * sign;
				}
				made[k] ??= new List<(Vector3, int)>();
				foreach ((Vector3 other, int v) in made[k])
				{
					if (Vector3.Dot(other, n) > 0.9995f)
					{
						return v;
					}
				}
				int vertex = Smooth(part, points[k], n, uv(k), facing);
				Piece.Keep(part, vertex);
				made[k].Add((n, vertex));
				return vertex;
			}
			for (int f = 0; f < faces.Count; f++)
			{
				part.Triangle(Corner(faces[f].A, f), Corner(faces[f].B, f), Corner(faces[f].C, f), faces[f].N * sign);
			}
		}

		/// <summary>A vertex of a curved face mapped flat: its metres run right and up as seen from the side it faces.</summary>
		private int Smooth(DungeonMeshPart part, Vector3 at, Vector3 normal, Vector2 uv, Vector3 facing)
		{
			Vector3 along = Mathf.Abs(facing.y) > 0.7f * facing.magnitude ? Vector3.right : new Vector3(-facing.z, 0f, facing.x).normalized;
			Vector3 over = Mathf.Abs(facing.y) > 0.7f * facing.magnitude ? Vector3.forward : Vector3.up;
			along = along - normal * Vector3.Dot(along, normal);
			along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.right;
			int v = part.Vertex(at, normal, along, over);
			part.Uv[v] = uv;
			return v;
		}

		// ── What is solid ─────────────────────────────────────────────

		/// <summary>An upright box that stops a body, in the frame, which may only be turned by quarters.</summary>
		public void Solid(float x0, float x1, float y0, float y1, float z0, float z1)
		{
			Vector3 a = At(x0, y0, z0), b = At(x1, y1, z1);
			Piece.Boxes.Add((Vector3.Min(a, b), Vector3.Max(a, b)));
		}

		public void SolidFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
		{
			Piece.Shell.Quad(At(a), At(b), At(c), At(d), Way(normal.x, normal.y, normal.z));
		}
	}
}
#endif
