#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A finished piece taken apart into its faces, to be sawn, moved and bent into another one. A slanting wall, a pier or a
	/// short flight is made from the straight wall, the post and the long flight of its style, so it has every line, stone and
	/// board of theirs and meets them wherever they meet each other.
	/// </summary>
	internal sealed class KitCast
	{
		internal struct Corner
		{
			public Vector3 At, Normal, Along;
			/// <summary>1 or -1: which way up the paint runs.</summary>
			public float Hand;
			public Vector2 Uv;

			public Vector3 Over => Vector3.Cross(Normal, Along) * Hand;
		}

		/// <summary>One triangle, seen from the side its corners run clockwise on.</summary>
		internal struct Side
		{
			public DungeonSurface Surface;
			public int Variant;
			public Corner A, B, C;

			public Corner this[int i] => i == 0 ? A : i == 1 ? B : C;
			public Vector3 Facing => Vector3.Cross(B.At - A.At, C.At - A.At);

			/// <summary>Whether all three of its corners pass.</summary>
			public bool All(Predicate<Vector3> test) => test(A.At) && test(B.At) && test(C.At);
		}

		/// <summary>How near a plane a corner has to lie to lie on it.</summary>
		private const float On = 3e-4f;

		public List<Side> Seen = new List<Side>(), Solid = new List<Side>();

		public static KitCast Of(KitPiece piece)
		{
			var cast = new KitCast();
			foreach (DungeonMeshPart part in piece.Parts)
			{
				Corner At(int i)
				{
					Vector4 t = part.Tangents[i];
					return new Corner { At = part.Positions[i], Normal = part.Normals[i], Along = new Vector3(t.x, t.y, t.z), Hand = t.w, Uv = part.Uv[i] };
				}
				for (int i = 0; i + 2 < part.Triangles.Count; i += 3)
				{
					cast.Seen.Add(new Side { Surface = part.Surface, Variant = part.Variant, A = At(part.Triangles[i]), B = At(part.Triangles[i + 1]), C = At(part.Triangles[i + 2]) });
				}
			}
			void Hard(DungeonCollision shell)
			{
				for (int i = 0; i + 2 < shell.Triangles.Count; i += 3)
				{
					cast.Solid.Add(new Side { A = new Corner { At = shell.Positions[shell.Triangles[i]] }, B = new Corner { At = shell.Positions[shell.Triangles[i + 1]] }, C = new Corner { At = shell.Positions[shell.Triangles[i + 2]] } });
				}
			}
			Hard(piece.Shell);
			foreach ((Vector3 a, Vector3 b) in piece.Boxes)
			{
				var box = new DungeonCollision();
				Vector3 P(int x, int y, int z) => new Vector3(x == 0 ? a.x : b.x, y == 0 ? a.y : b.y, z == 0 ? a.z : b.z);
				box.Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), Vector3.down);
				box.Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.up);
				box.Quad(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), Vector3.back);
				box.Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.forward);
				box.Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), Vector3.left);
				box.Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), Vector3.right);
				Hard(box);
			}
			return cast;
		}

		public KitCast Add(KitCast other)
		{
			Seen.AddRange(other.Seen);
			Solid.AddRange(other.Solid);
			return this;
		}

		/// <summary>Leaves out the faces that lie wholly where the test says, seen and solid.</summary>
		public KitCast Drop(Predicate<Vector3> where)
		{
			Seen.RemoveAll(s => s.All(where));
			Solid.RemoveAll(s => s.All(where));
			return this;
		}

		/// <summary>Puts all of it into a piece. The light and the paint of its corners stay as they are.</summary>
		public void Put(Mason m)
		{
			foreach (Side side in Seen)
			{
				if (side.Facing.sqrMagnitude < 1e-12f)
				{
					continue;
				}
				DungeonMeshPart part = m.Piece.Part(side.Surface, side.Variant);
				for (int k = 0; k < 3; k++)
				{
					Corner c = side[k];
					int v = part.Vertex(c.At, c.Normal, c.Along, c.Over);
					part.Uv[v] = c.Uv;
					m.Piece.Keep(part, v);
					part.Triangles.Add(v);
				}
			}
			foreach (Side side in Solid)
			{
				if (side.Facing.sqrMagnitude < 1e-10f)
				{
					continue;
				}
				for (int k = 0; k < 3; k++)
				{
					m.Piece.Shell.Triangles.Add(m.Piece.Shell.Positions.Count);
					m.Piece.Shell.Positions.Add(side[k].At);
				}
			}
		}

		// ── The saw ───────────────────────────────────────────────────

		private static Corner Between(in Corner a, in Corner b, float t)
		{
			Vector3 normal = Vector3.Lerp(a.Normal, b.Normal, t), along = Vector3.Lerp(a.Along, b.Along, t);
			normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : a.Normal;
			along -= normal * Vector3.Dot(normal, along);
			return new Corner { At = Vector3.Lerp(a.At, b.At, t), Normal = normal, Along = along.sqrMagnitude > 1e-6f ? along.normalized : a.Along, Hand = a.Hand, Uv = Vector2.Lerp(a.Uv, b.Uv, t) };
		}

		private static void Saw(in Side side, Vector3 way, float at, List<Side> under, List<Side> over)
		{
			var d = new float[3];
			bool below = false, above = false;
			for (int k = 0; k < 3; k++)
			{
				d[k] = Vector3.Dot(side[k].At, way) - at;
				d[k] = Mathf.Abs(d[k]) < 1e-4f ? 0f : d[k];
				below |= d[k] < 0f;
				above |= d[k] > 0f;
			}
			if (!below || !above)
			{
				(above ? over : under)?.Add(side);
				return;
			}
			for (int part = 0; part < 2; part++)
			{
				List<Side> into = part == 0 ? under : over;
				if (into == null)
				{
					continue;
				}
				float sign = part == 0 ? -1f : 1f;
				var left = new List<Corner>(4);
				for (int k = 0; k < 3; k++)
				{
					int n = (k + 1) % 3;
					if (d[k] * sign >= 0f)
					{
						left.Add(side[k]);
					}
					if (d[k] * d[n] < 0f)
					{
						// From below up, whichever way round: both faces of an edge get the same corner to the last digit.
						left.Add(d[k] < 0f ? Between(side[k], side[n], d[k] / (d[k] - d[n])) : Between(side[n], side[k], d[n] / (d[n] - d[k])));
					}
				}
				for (int k = 2; k < left.Count; k++)
				{
					into.Add(new Side { Surface = side.Surface, Variant = side.Variant, A = left[0], B = left[k - 1], C = left[k] });
				}
			}
		}

		private static List<Side> Sawn(List<Side> sides, Vector3 way, float at, bool both)
		{
			var under = new List<Side>(sides.Count);
			foreach (Side side in sides)
			{
				Saw(side, way, at, under, both ? under : null);
			}
			return under;
		}

		/// <summary>Keeps what lies no farther along a way than so many metres.</summary>
		public KitCast Keep(Vector3 way, float at)
		{
			Seen = Sawn(Seen, way, at, false);
			Solid = Sawn(Solid, way, at, false);
			return this;
		}

		/// <summary>Saws it through and leaves both halves, so it can bend there.</summary>
		private void Slice(Vector3 way, float at)
		{
			Seen = Sawn(Seen, way, at, true);
			Solid = Sawn(Solid, way, at, true);
		}

		// ── Moving ────────────────────────────────────────────────────

		private void Each(Func<Corner, Corner> to)
		{
			for (int pass = 0; pass < 2; pass++)
			{
				List<Side> sides = pass == 0 ? Seen : Solid;
				for (int i = 0; i < sides.Count; i++)
				{
					Side s = sides[i];
					s.A = to(s.A);
					s.B = to(s.B);
					s.C = to(s.C);
					sides[i] = s;
				}
			}
		}

		public KitCast Change(Func<Corner, Corner> to)
		{
			Each(to);
			return this;
		}

		/// <summary>Moves every corner. What is painted on it stays with it, or is laid out anew where a face is drawn longer.</summary>
		public KitCast Move(Func<Vector3, Vector3> to, bool paint = false)
		{
			Each(c =>
			{
				Vector3 at = to(c.At), by = at - c.At;
				c.At = at;
				if (paint)
				{
					c.Uv += new Vector2(Vector3.Dot(by, c.Along), Vector3.Dot(by, c.Over));
				}
				return c;
			});
			return this;
		}

		/// <summary>Turns it to the right by quarters.</summary>
		public KitCast Turn(int quarters)
		{
			Each(c =>
			{
				c.At = DungeonJoin.Turn(c.At, quarters);
				c.Normal = DungeonJoin.Turn(c.Normal, quarters);
				c.Along = DungeonJoin.Turn(c.Along, quarters);
				return c;
			});
			return this;
		}

		public KitCast Copy()
		{
			var copy = new KitCast();
			copy.Seen.AddRange(Seen);
			copy.Solid.AddRange(Solid);
			return copy;
		}

		/// <summary>
		/// Bends it along a line on the ground: its X runs along the line, and its -Z looks to the side the line's walls are
		/// seen from.
		/// </summary>
		public KitCast Bend(KitLine line, bool facets)
		{
			for (int i = 1; i + 1 < line.Count; i++)
			{
				Slice(Vector3.right, line.X(i));
			}
			for (int pass = 0; pass < 2; pass++)
			{
				List<Side> sides = pass == 0 ? Seen : Solid;
				for (int i = 0; i < sides.Count; i++)
				{
					Side s = sides[i];
					bool flat = Vector3.Dot(s.A.Normal, s.B.Normal) > 0.9999f && Vector3.Dot(s.A.Normal, s.C.Normal) > 0.9999f;
					// All of a face lies between two of the line's points: the pair its middle is between.
					int part = line.Part((s.A.At.x + s.B.At.x + s.C.At.x) / 3f);
					s.A = line.Lay(s.A, part);
					s.B = line.Lay(s.B, part);
					s.C = line.Lay(s.C, part);
					Vector3 facing = s.Facing;
					if (facets && flat && pass == 0 && facing.sqrMagnitude > 1e-12f)
					{
						facing /= facing.magnitude;
						s.A = Flat(s.A, facing);
						s.B = Flat(s.B, facing);
						s.C = Flat(s.C, facing);
					}
					sides[i] = s;
				}
			}
			return this;
		}

		private static Corner Flat(Corner c, Vector3 normal)
		{
			c.Normal = normal;
			Vector3 along = c.Along - normal * Vector3.Dot(normal, c.Along);
			c.Along = along.sqrMagnitude > 1e-6f ? along.normalized : c.Along;
			return c;
		}

		// ── Closing ───────────────────────────────────────────────────

		/// <summary>A flat face of its own, seen from the side <paramref name="normal"/> points to.</summary>
		private void Quad(DungeonSurface surface, int variant, Vector3 normal, Vector3 along, Vector3 over, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
		{
			float hand = Vector3.Dot(Vector3.Cross(normal, along), over) < 0f ? -1f : 1f;
			Corner P(Vector3 at) => new Corner { At = at, Normal = normal, Along = along, Hand = hand, Uv = new Vector2(Vector3.Dot(at, along), Vector3.Dot(at, over)) };
			if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), normal) < 0f)
			{
				(b, d) = (d, b);
			}
			Seen.Add(new Side { Surface = surface, Variant = variant, A = P(a), B = P(b), C = P(c) });
			Seen.Add(new Side { Surface = surface, Variant = variant, A = P(a), B = P(c), C = P(d) });
		}

		/// <summary>
		/// Closes the end a saw has left open: from the outermost line it cut through back to <paramref name="back"/>, each
		/// stretch in the stuff that was sawn there.
		/// </summary>
		/// <param name="way">The way the end looks, one of the axes, and how far along it the end lies.</param>
		/// <param name="row">The axis the end is closed along, strip by strip.</param>
		/// <param name="outward">The axis across the strips, out of the piece.</param>
		/// <param name="inside">Whether it is closed on to its innermost line where that lies farther in: a kerb seen from both sides.</param>
		public KitCast Close(Vector3 way, float at, Vector3 row, Vector3 outward, float back, bool inside = false)
		{
			var edges = new List<(float Low, float High, float A, float B, DungeonSurface Surface, int Variant)>();
			var rows = new List<float>();
			foreach (Side side in Seen)
			{
				for (int k = 0; k < 3; k++)
				{
					Vector3 p = side[k].At, q = side[(k + 1) % 3].At, r = side[(k + 2) % 3].At;
					if (Mathf.Abs(Vector3.Dot(p, way) - at) > On || Mathf.Abs(Vector3.Dot(q, way) - at) > On || Mathf.Abs(Vector3.Dot(r, way) - at) <= On)
					{
						continue;
					}
					float a = Vector3.Dot(p, row), b = Vector3.Dot(q, row), u = Vector3.Dot(p, outward), v = Vector3.Dot(q, outward);
					if (Mathf.Abs(b - a) < 0.001f)
					{
						continue;
					}
					edges.Add(a < b ? (a, b, u, v, side.Surface, side.Variant) : (b, a, v, u, side.Surface, side.Variant));
					rows.Add(a);
					rows.Add(b);
				}
			}
			// Where one comes out from behind another the outermost changes as well.
			for (int i = 0; i < edges.Count; i++)
			{
				for (int k = i + 1; k < edges.Count; k++)
				{
					var e = edges[i];
					var f = edges[k];
					float low = Mathf.Max(e.Low, f.Low), high = Mathf.Min(e.High, f.High);
					if (high - low < 0.002f)
					{
						continue;
					}
					float Over(float r) => Mathf.Lerp(e.A, e.B, (r - e.Low) / (e.High - e.Low)) - Mathf.Lerp(f.A, f.B, (r - f.Low) / (f.High - f.Low));
					float a = Over(low), b = Over(high);
					if (a * b < 0f && Mathf.Abs(a) + Mathf.Abs(b) > 0.001f)
					{
						rows.Add(Mathf.Lerp(low, high, a / (a - b)));
					}
				}
			}
			rows.Sort();
			Vector3 along = Mathf.Abs(row.y) > 0.5f ? outward : row, over = Mathf.Abs(row.y) > 0.5f ? row : outward;
			int last = -1, first = -1;
			float from = 0f, to = 0f;
			void Strip()
			{
				if (last < 0)
				{
					return;
				}
				var e = edges[last];
				var f = edges[Mathf.Max(first, 0)];
				float Out(float r) => Mathf.Lerp(e.A, e.B, (r - e.Low) / (e.High - e.Low));
				float In(float r) => first < 0 ? back : Mathf.Min(back, Mathf.Lerp(f.A, f.B, (r - f.Low) / (f.High - f.Low)));
				Vector3 P(float r, float o) => way * at + row * r + outward * o;
				Quad(e.Surface, e.Variant, way, along, over, P(from, Mathf.Max(In(from), Out(from))), P(to, Mathf.Max(In(to), Out(to))), P(to, In(to)), P(from, In(from)));
			}
			for (int i = 0; i + 1 < rows.Count; i++)
			{
				float low = rows[i], high = rows[i + 1], middle = (low + high) * 0.5f, most = back + 0.001f, least = back - 0.001f;
				if (high - low < 1e-4f)
				{
					continue;
				}
				int best = -1, inner = -1;
				for (int k = 0; k < edges.Count; k++)
				{
					var e = edges[k];
					if (e.Low > low + 1e-4f || e.High < high - 1e-4f)
					{
						continue;
					}
					float there = Mathf.Lerp(e.A, e.B, (middle - e.Low) / (e.High - e.Low));
					if (there > most + 1e-4f)
					{
						most = there;
						best = k;
					}
					if (inside && there < least - 1e-4f)
					{
						least = there;
						inner = k;
					}
				}
				if (best < 0 && inner >= 0)
				{
					// All of it lies farther in.
					best = inner;
					for (int k = 0; k < edges.Count; k++)
					{
						var e = edges[k];
						if (e.Low <= low + 1e-4f && e.High >= high - 1e-4f && Mathf.Lerp(e.A, e.B, (middle - e.Low) / (e.High - e.Low)) > Mathf.Lerp(edges[best].A, edges[best].B, (middle - edges[best].Low) / (edges[best].High - edges[best].Low)))
						{
							best = k;
						}
					}
				}
				if (best != last || inner != first || best < 0)
				{
					Strip();
					from = low;
				}
				last = best;
				first = inner;
				to = high;
			}
			Strip();
			return this;
		}

		/// <summary>
		/// Draws its upright faces on from the level they end at, straight up or down: over a ceiling that rises behind them, or
		/// under a floor that dips.
		/// </summary>
		public KitCast Stretch(float from, float to, float proud)
		{
			int count = Seen.Count;
			for (int i = 0; i < count; i++)
			{
				Side side = Seen[i];
				for (int k = 0; k < 3; k++)
				{
					Corner p = side[k], q = side[(k + 1) % 3], r = side[(k + 2) % 3];
					if (Mathf.Abs(p.At.y - from) > On || Mathf.Abs(q.At.y - from) > On || Mathf.Abs(r.At.y - from) <= On || Mathf.Min(p.At.z, q.At.z) > -proud || (p.At - q.At).sqrMagnitude < 1e-7f)
					{
						continue;
					}
					Corner On_(Corner c)
					{
						var level = new Vector3(c.Normal.x, 0f, c.Normal.z);
						c.Normal = level.sqrMagnitude > 1e-4f ? level.normalized : c.Normal;
						Vector3 along = c.Along - c.Normal * Vector3.Dot(c.Normal, c.Along);
						c.Along = along.sqrMagnitude > 1e-6f ? along.normalized : c.Along;
						return c;
					}
					Corner Far(Corner c)
					{
						c.At.y = to;
						c.Uv += new Vector2(c.Along.y, c.Over.y) * (to - from);
						return c;
					}
					p = On_(p);
					q = On_(q);
					Seen.Add(new Side { Surface = side.Surface, Variant = side.Variant, A = q, B = p, C = Far(p) });
					Seen.Add(new Side { Surface = side.Surface, Variant = side.Variant, A = q, B = Far(p), C = Far(q) });
				}
			}
			return this;
		}

		/// <summary>Lays the paint on anew, straight from the side each face looks to: for what has been drawn out so far that it shows.</summary>
		public KitCast Painted()
		{
			for (int i = 0; i < Seen.Count; i++)
			{
				Side s = Seen[i];
				Vector3 facing = s.Facing;
				float x = Mathf.Abs(facing.x), y = Mathf.Abs(facing.y), z = Mathf.Abs(facing.z);
				bool level = y > x && y > z;
				Vector3 along = !level && x > z ? Vector3.forward : Vector3.right, over = level ? Vector3.forward : Vector3.up;
				Corner Laid(Corner c)
				{
					Vector3 way = along - c.Normal * Vector3.Dot(along, c.Normal);
					c.Along = way.sqrMagnitude > 1e-4f ? way.normalized : c.Along;
					c.Hand = Vector3.Dot(Vector3.Cross(c.Normal, c.Along), over) < 0f ? -1f : 1f;
					c.Uv = new Vector2(Vector3.Dot(c.At, along), Vector3.Dot(c.At, over));
					return c;
				}
				s.A = Laid(s.A);
				s.B = Laid(s.B);
				s.C = Laid(s.C);
				Seen[i] = s;
			}
			return this;
		}

		/// <summary>The lowest of it.</summary>
		public float Foot()
		{
			float low = float.PositiveInfinity;
			foreach (Side side in Seen)
			{
				low = Mathf.Min(low, Mathf.Min(side.A.At.y, Mathf.Min(side.B.At.y, side.C.At.y)));
			}
			return low;
		}
	}

	/// <summary>A line on the ground that a straight piece is bent along: points with the way a wall faces there, straight in between.</summary>
	internal sealed class KitLine
	{
		private readonly List<(float X, Vector3 At, float Yaw)> points = new List<(float, Vector3, float)>();

		public int Count => points.Count;
		public float X(int i) => points[i].X;

		/// <summary>The next point: so far along the straight piece, where it comes to lie, and how many degrees it is turned there.</summary>
		public KitLine To(float x, Vector3 at, float yaw)
		{
			points.Add((x, at, yaw));
			return this;
		}

		private static Vector3 Out(float yaw) => yaw == 0f ? Vector3.forward : yaw == 90f ? Vector3.right : new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

		/// <summary>Which stretch of it a place along the straight piece belongs to.</summary>
		public int Part(float x)
		{
			int i = 0;
			while (i + 2 < points.Count && x > points[i + 1].X)
			{
				i++;
			}
			return i;
		}

		public KitCast.Corner Lay(KitCast.Corner c, int part)
		{
			(float x0, Vector3 a, float yaw0) = points[part];
			(float x1, Vector3 b, float yaw1) = points[part + 1];
			float t = (c.At.x - x0) / (x1 - x0), yaw = Mathf.Lerp(yaw0, yaw1, t);
			Vector3 near = a + Out(yaw0) * c.At.z, far = b + Out(yaw1) * c.At.z;
			c.At = near + (far - near) * t + Vector3.up * c.At.y;
			Vector3 out_ = Out(yaw), right = new Vector3(out_.z, 0f, -out_.x);
			Vector3 Turned(Vector3 v) => right * v.x + Vector3.up * v.y + out_ * v.z;
			c.Normal = Turned(c.Normal);
			c.Along = Turned(c.Along);
			return c;
		}
	}
}
#endif
