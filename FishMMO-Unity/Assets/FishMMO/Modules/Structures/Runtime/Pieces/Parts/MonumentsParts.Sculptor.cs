using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>
	/// Models what no chisel leaves straight: people, beasts, drapery, rock. Balls, limbs and bent sheets are melted into one
	/// skin, the skin is meshed finely and then thinned to the triangles a level may have. The light keeps following the fine
	/// shape, so a thinned statue still shows its folds.
	/// </summary>
	/// <remarks>
	/// It writes straight into the piece's faces: turn and size things with <see cref="At"/> here, not with the piece
	/// builder's own spaces.
	/// </remarks>
	internal sealed class Sculptor
	{
		private enum Kind : byte
		{
			Bone, Egg, Block, Field,
		}

		private struct Form
		{
			public Kind Kind;
			public bool Cut;
			public float Blend, Ra, Rb, Reach, Scale;
			public Vector3 A, B, Centre, Radii;
			public Rotation Turn;
			public Func<Vector3, float> Field;
		}

		private struct Frame
		{
			public Vector3 At;
			public Rotation Turn;
			public float Scale;
		}

		private readonly List<Form> forms = new List<Form>();
		private readonly Stack<Frame> frames = new Stack<Frame>();
		private Frame frame = new Frame { Turn = Rotation.None, Scale = 1f };

		/// <summary>How softly the next forms melt into what is there, metres.</summary>
		public float Blend = 0.03f;

		/// <summary>Nothing is made under this height.</summary>
		public float Floor = float.NegativeInfinity;

		/// <summary>Weathering: how deep, metres, and how many hollows to a metre.</summary>
		public float Wear, WearScale = 6f;

		public int Seed = 1;

		// ── A space of its own ──

		/// <summary>Everything until <see cref="End"/> is sized, turned (degrees, the engine's order) and moved.</summary>
		public Sculptor At(Vector3 at, Vector3 angles = default, float scale = 1f)
		{
			frames.Push(frame);
			frame = new Frame { At = Out(at), Turn = frame.Turn.Of(Rotation.Euler(angles.x, angles.y, angles.z)), Scale = frame.Scale * scale };
			return this;
		}

		public void End() => frame = frames.Pop();

		/// <summary>A point of the present space in the piece's own.</summary>
		public Vector3 Out(Vector3 p) => frame.At + frame.Turn.Apply(p * frame.Scale);

		// ── Forms ──

		public void Ball(Vector3 at, float radius, float blend = -1f, bool cut = false) => Bone(at, at, radius, radius, blend, cut);

		/// <summary>A limb from one point to another, with a radius at each end.</summary>
		public void Bone(Vector3 a, Vector3 b, float ra, float rb, float blend = -1f, bool cut = false)
		{
			a = Out(a);
			b = Out(b);
			ra *= frame.Scale;
			rb *= frame.Scale;
			forms.Add(new Form { Kind = Kind.Bone, Cut = cut, Blend = Soft(blend), A = a, B = b - a, Ra = ra, Rb = rb, Centre = (a + b) * 0.5f, Reach = StructureMath.Length(b - a) * 0.5f + Math.Max(ra, rb) });
		}

		/// <summary>Limbs through several joints with a radius at each.</summary>
		public void Limb(Vector3[] joints, float[] radii, float blend = -1f, bool cut = false)
		{
			for (int i = 1; i < joints.Length; i++) Bone(joints[i - 1], joints[i], radii[i - 1], radii[i], blend, cut);
		}

		/// <summary>A limb along a smooth curve through the joints: tails, necks, horns, snakes.</summary>
		public void Curve(Vector3[] joints, float[] radii, int steps = 4, float blend = -1f, bool cut = false)
		{
			List<Vector3> path = PieceBuilder.Smooth(joints, steps);
			for (int i = 1; i < path.Count; i++)
			{
				float Size(int k)
				{
					float t = k / (float)steps;
					int j = Math.Min(joints.Length - 2, (int)t);
					return radii[j] + (radii[j + 1] - radii[j]) * (t - j);
				}
				Bone(path[i - 1], path[i], Size(i - 1), Size(i), blend, cut);
			}
		}

		/// <summary>An egg with three radii.</summary>
		public void Egg(Vector3 at, Vector3 radii, Vector3 angles = default, float blend = -1f, bool cut = false)
		{
			forms.Add(new Form { Kind = Kind.Egg, Cut = cut, Blend = Soft(blend), Centre = Out(at), Radii = radii * frame.Scale, Turn = frame.Turn.Of(Rotation.Euler(angles.x, angles.y, angles.z)), Reach = Math.Max(radii.x, Math.Max(radii.y, radii.z)) * frame.Scale });
		}

		/// <summary>A block with rounded edges, given by its half sizes.</summary>
		public void Block(Vector3 at, Vector3 half, float round = 0.01f, Vector3 angles = default, float blend = -1f, bool cut = false)
		{
			forms.Add(new Form { Kind = Kind.Block, Cut = cut, Blend = Soft(blend), Centre = Out(at), Radii = half * frame.Scale, Ra = round * frame.Scale, Turn = frame.Turn.Of(Rotation.Euler(angles.x, angles.y, angles.z)), Reach = StructureMath.Length(half) * frame.Scale });
		}

		/// <summary>
		/// A form of its own: how far a point is from its skin, negative inside, in the present space. It may be a little wrong
		/// away from the skin, never much steeper than one metre to a metre.
		/// </summary>
		public void Field(Vector3 centre, float reach, Func<Vector3, float> far, float blend = -1f, bool cut = false)
		{
			forms.Add(new Form { Kind = Kind.Field, Cut = cut, Blend = Soft(blend), Field = far, A = frame.At, Turn = frame.Turn, Scale = frame.Scale, Centre = Out(centre), Reach = reach * frame.Scale });
		}

		private float Soft(float blend) => Math.Max(1e-4f, (blend < 0f ? Blend : blend) * frame.Scale);

		private static float Far(in Form f, Vector3 p)
		{
			switch (f.Kind)
			{
				case Kind.Bone:
				{
					Vector3 v = p - f.A;
					float long_ = Vector3.Dot(f.B, f.B), t = long_ < 1e-10f ? 0f : Math.Min(1f, Math.Max(0f, Vector3.Dot(v, f.B) / long_));
					return StructureMath.Length(v - f.B * t) - (f.Ra + (f.Rb - f.Ra) * t);
				}
				case Kind.Egg:
				{
					Vector3 q = f.Turn.Undo(p - f.Centre), r = f.Radii;
					var a = new Vector3(q.x / r.x, q.y / r.y, q.z / r.z);
					float k = StructureMath.Length(a);
					if (k < 1e-4f) return -Math.Min(r.x, Math.Min(r.y, r.z));
					return k * (k - 1f) / StructureMath.Length(new Vector3(a.x / r.x, a.y / r.y, a.z / r.z));
				}
				case Kind.Block:
				{
					Vector3 q = f.Turn.Undo(p - f.Centre);
					float x = Math.Abs(q.x) - f.Radii.x + f.Ra, y = Math.Abs(q.y) - f.Radii.y + f.Ra, z = Math.Abs(q.z) - f.Radii.z + f.Ra;
					return StructureMath.Length(new Vector3(Math.Max(0f, x), Math.Max(0f, y), Math.Max(0f, z))) + Math.Min(0f, Math.Max(x, Math.Max(y, z))) - f.Ra;
				}
				default: return f.Field(f.Turn.Undo(p - f.A) * (1f / f.Scale)) * f.Scale;
			}
		}

		private float Value(List<int> near, Vector3 p)
		{
			float d = 1e3f;
			foreach (int i in near)
			{
				Form f = forms[i];
				Vector3 gap = p - f.Centre;
				float reach = f.Reach + f.Blend + (f.Cut ? Math.Max(0f, -d) : Math.Min(d, 1e2f));
				if (reach > 0f && Vector3.Dot(gap, gap) > reach * reach) continue;
				float own = Far(f, p);
				if (f.Cut)
				{
					float h = Math.Max(f.Blend - Math.Abs(d + own), 0f) / f.Blend;
					d = Math.Max(d, -own) + h * h * f.Blend * 0.25f;
				}
				else
				{
					float h = Math.Max(f.Blend - Math.Abs(d - own), 0f) / f.Blend;
					d = Math.Min(d, own) - h * h * f.Blend * 0.25f;
				}
			}
			if (Wear > 0f && d < Wear * 3f && d > -Wear * 3f)
			{
				float n = PieceBuilder.Noise(p * WearScale, Seed) * 0.65f + PieceBuilder.Noise(p * (WearScale * 2.7f), Seed + 7) * 0.35f;
				d += (n - 0.42f) * 2f * Wear;
			}
			return Math.Max(d, Floor - p.y);
		}

		// ── What stops a player ──

		/// <summary>
		/// Boxes that fill the mass between two heights, for rock too uneven to fence in by hand. Slices along z, each as wide as
		/// the mass is there; slices that are alike become one box. Where a passage goes through, the boxes stop beside it.
		/// </summary>
		/// <param name="slice">How deep a slice is, metres.</param>
		/// <param name="enough">Of nine samples in a cell, how many inside the rock make it solid: fewer for a boulder, more where a passage is tight.</param>
		public void Fill(PieceBuilder b, Vector3 low, Vector3 high, float slice = 0.6f, int enough = 4)
		{
			var all = new List<int>();
			for (int i = 0; i < forms.Count; i++) all.Add(i);
			const float step = 0.15f;
			int across = (int)Math.Ceiling((high.x - low.x) / step), slices = Math.Max(1, (int)Math.Round((high.z - low.z) / slice));
			slice = (high.z - low.z) / slices;
			var open = new List<(float X0, float X1, float Z0)>();
			void Shut(int index, float z)
			{
				b.SolidBetween(open[index].X0, low.y, open[index].Z0, open[index].X1, high.y, z);
				open.RemoveAt(index);
			}
			for (int k = 0; k <= slices; k++)
			{
				float z0 = low.z + k * slice;
				var here = new List<(float X0, float X1)>();
				if (k < slices)
				{
					int start = -1;
					for (int x = 0; x <= across; x++)
					{
						int inside = 0;
						for (int s = 0; s < 9 && x < across; s++)
						{
							if (Value(all, new Vector3(low.x + (x + 0.5f) * step, low.y + (high.y - low.y) * (0.2f + 0.3f * (s % 3)), z0 + slice * (0.2f + 0.3f * (s / 3)))) < 0f) inside++;
						}
						if (inside >= enough)
						{
							if (start < 0) start = x;
						}
						else if (start >= 0)
						{
							if (x - start > 1) here.Add((low.x + start * step, low.x + x * step));
							start = -1;
						}
					}
				}
				for (int i = open.Count - 1; i >= 0; i--)
				{
					int same = here.FindIndex(h => Math.Abs(h.X0 - open[i].X0) < 0.24f && Math.Abs(h.X1 - open[i].X1) < 0.24f);
					if (same >= 0) here.RemoveAt(same);
					else Shut(i, z0);
				}
				foreach ((float x0, float x1) in here) open.Add((x0, x1, z0));
			}
		}

		// ── The skin ──

		/// <summary>Meshes everything and adds it to the piece.</summary>
		/// <param name="cell">The size of the finest detail on the nearest level, metres.</param>
		/// <param name="near">Triangles on the nearest level, and on the two further off.</param>
		public void Make(PieceBuilder b, Surface surface, float cell, int near, int middle, int far)
		{
			// The middle level is what players see most of the time: nearly as fine as the nearest, and thinned with care.
			cell *= b.Level == 0 ? 1f : b.Level == 1 ? 1.2f : 2.2f;
			int most = b.Level == 0 ? near : b.Level == 1 ? middle * 8 / 5 : far * 3 / 2;
			if (most <= 0) return;
			Vector3 low = new Vector3(1e9f, 1e9f, 1e9f), high = low * -1f;
			foreach (Form f in forms)
			{
				if (f.Cut) continue;
				var r = new Vector3(f.Reach, f.Reach, f.Reach);
				if (f.Kind == Kind.Bone)
				{
					float thick = Math.Max(f.Ra, f.Rb);
					r = new Vector3(Math.Abs(f.B.x) * 0.5f + thick, Math.Abs(f.B.y) * 0.5f + thick, Math.Abs(f.B.z) * 0.5f + thick);
				}
				low = Vector3.Min(low, f.Centre - r);
				high = Vector3.Max(high, f.Centre + r);
			}
			low.y = Math.Max(low.y, Floor);
			low -= new Vector3(2.2f, 2.2f, 2.2f) * cell;
			high += new Vector3(2.2f, 2.2f, 2.2f) * cell;
			int nx = (int)Math.Ceiling((high.x - low.x) / cell) + 1, ny = (int)Math.Ceiling((high.y - low.y) / cell) + 1, nz = (int)Math.Ceiling((high.z - low.z) / cell) + 1;
			var values = new float[nx * ny * nz];
			const int block = 6;
			var close = new List<int>();
			float across = cell * block * 0.8661f + cell;
			for (int bx = 0; bx < nx; bx += block)
			{
				for (int by = 0; by < ny; by += block)
				{
					for (int bz = 0; bz < nz; bz += block)
					{
						Vector3 middleOf = low + new Vector3(bx + block * 0.5f, by + block * 0.5f, bz + block * 0.5f) * cell;
						Close(middleOf, across, close, out bool any);
						for (int x = bx; x < Math.Min(nx, bx + block); x++)
						{
							for (int y = by; y < Math.Min(ny, by + block); y++)
							{
								int at = (x * ny + y) * nz + bz;
								for (int z = bz; z < Math.Min(nz, bz + block); z++, at++) values[at] = any ? Value(close, low + new Vector3(x, y, z) * cell) : 1f;
							}
						}
					}
				}
			}

			// One point in every cell the skin runs through, then a face across every edge it cuts.
			var numbers = new int[values.Length];
			var points = new List<Vector3>();
			var faces = new List<int>();
			int sx = ny * nz, sy = nz;
			for (int x = 0; x < nx - 1; x++)
			{
				for (int y = 0; y < ny - 1; y++)
				{
					for (int z = 0; z < nz - 1; z++)
					{
						int at = x * sx + y * sy + z;
						int mask = 0;
						for (int k = 0; k < 8; k++)
						{
							if (values[at + (k & 1) * sx + (k >> 1 & 1) * sy + (k >> 2)] < 0f) mask |= 1 << k;
						}
						if (mask == 0 || mask == 255) continue;
						Vector3 sum = Vector3.zero;
						int count = 0;
						for (int k = 0; k < 8; k++)
						{
							for (int axis = 0; axis < 3; axis++)
							{
								int other = k | 1 << axis;
								if (other == k || (mask >> k & 1) == (mask >> other & 1)) continue;
								float a = values[at + (k & 1) * sx + (k >> 1 & 1) * sy + (k >> 2)], c = values[at + (other & 1) * sx + (other >> 1 & 1) * sy + (other >> 2)];
								float t = a / (a - c);
								var p = new Vector3(k & 1, k >> 1 & 1, k >> 2);
								p[axis] += t;
								sum += p;
								count++;
							}
						}
						points.Add(low + (new Vector3(x, y, z) + sum * (1f / count)) * cell);
						numbers[at] = points.Count;
					}
				}
			}
			void Face(int at, int u, int v, bool inside)
			{
				int a = numbers[at - u - v] - 1, b0 = numbers[at - v] - 1, c = numbers[at] - 1, d = numbers[at - u] - 1;
				if (a < 0 || b0 < 0 || c < 0 || d < 0) return;
				// Cross(u, v) points along the edge that was cut: out of the solid when its start lies inside.
				bool straight = StructureMath.Length(points[a] - points[c]) <= StructureMath.Length(points[b0] - points[d]);
				if (inside) faces.AddRange(straight ? new[] { a, b0, c, a, c, d } : new[] { a, b0, d, b0, c, d });
				else faces.AddRange(straight ? new[] { a, c, b0, a, d, c } : new[] { a, d, b0, b0, d, c });
			}
			for (int x = 1; x < nx - 1; x++)
			{
				for (int y = 1; y < ny - 1; y++)
				{
					for (int z = 1; z < nz - 1; z++)
					{
						int at = x * sx + y * sy + z;
						bool inside = values[at] < 0f;
						if (inside != values[at + sx] < 0f) Face(at, sy, 1, inside);
						if (inside != values[at + sy] < 0f) Face(at, 1, sx, inside);
						if (inside != values[at + 1] < 0f) Face(at, sx, sy, inside);
					}
				}
			}

			// Onto the skin itself, so edges and folds are as sharp as they were meant.
			Vector3 Slope(Vector3 p, float e)
			{
				return new Vector3(Value(close, p + new Vector3(e, 0f, 0f)) - Value(close, p - new Vector3(e, 0f, 0f)), Value(close, p + new Vector3(0f, e, 0f)) - Value(close, p - new Vector3(0f, e, 0f)), Value(close, p + new Vector3(0f, 0f, e)) - Value(close, p - new Vector3(0f, 0f, e))) * (0.5f / e);
			}
			for (int i = 0; i < points.Count; i++)
			{
				Vector3 p = points[i];
				Close(p, cell * 2f, close, out _);
				for (int step = 0; step < 2; step++)
				{
					Vector3 g = Slope(p, cell * 0.25f);
					float steep = Vector3.Dot(g, g);
					if (steep < 0.02f) break;
					Vector3 move = g * (Value(close, p) / steep);
					float length = StructureMath.Length(move);
					if (length > cell * 0.6f) move *= cell * 0.6f / length;
					p -= move;
				}
				points[i] = p;
			}
			Thin(points, faces, most, cell * (b.Level == 2 ? 0.9f : 0.35f));

			// Into the piece: the picture is laid on from whichever way a face looks most.
			b.Use(surface);
			MeshPart part = b.Model.Parts[surface];
			var normals = new Vector3[points.Count];
			var used = new bool[points.Count];
			var made = new Dictionary<(int, int), int>();
			float size = 1f / PieceBuilder.TileSize(surface);
			for (int t = 0; t < faces.Count; t += 3)
			{
				Vector3 pa = points[faces[t]], pb = points[faces[t + 1]], pc = points[faces[t + 2]], flat = Vector3.Cross(pb - pa, pc - pa);
				if (Vector3.Dot(flat, flat) < 1e-14f) continue;
				flat = StructureMath.Unit(flat);
				// What stands on the ground shows nobody its sole.
				if (flat.y < -0.95f && Math.Max(pa.y, Math.Max(pb.y, pc.y)) < Floor + cell * 0.5f) continue;
				float ax = Math.Abs(flat.x), ay = Math.Abs(flat.y), az = Math.Abs(flat.z);
				int way = ay >= ax && ay >= az ? 1 : ax >= az ? flat.x > 0f ? 0 : 3 : flat.z > 0f ? 2 : 5;
				for (int k = 0; k < 3; k++)
				{
					int i = faces[t + k];
					if (!used[i])
					{
						used[i] = true;
						Close(points[i], cell * 2f, close, out _);
						normals[i] = StructureMath.Unit(Slope(points[i], cell * 0.5f));
					}
					// Where the skin turns sharply a face keeps a light of its own.
					bool own = Vector3.Dot(normals[i], flat) <= 0.35f;
					var key = own ? (i, 100 + t) : (i, way);
					if (!made.TryGetValue(key, out int index))
					{
						made[key] = index = part.Positions.Count;
						Vector3 p = points[i];
						part.Positions.Add(p);
						part.Normals.Add(own ? flat : normals[i]);
						Vector2 uv = way == 1 ? new Vector2(p.x, p.z) : way == 0 ? new Vector2(-p.z, p.y) : way == 3 ? new Vector2(p.z, p.y) : way == 2 ? new Vector2(p.x, p.y) : new Vector2(-p.x, p.y);
						// Wood is carved out of standing trunks: its grain runs up.
						if (surface == Surface.Timber && way != 1) uv = new Vector2(uv.y, uv.x);
						part.Uvs.Add(uv * size);
					}
					part.Triangles.Add(index);
				}
			}
		}

		/// <summary>The forms that can touch anything within a distance of a point.</summary>
		private void Close(Vector3 at, float within, List<int> close, out bool any)
		{
			close.Clear();
			any = false;
			for (int i = 0; i < forms.Count; i++)
			{
				Form f = forms[i];
				float reach = f.Reach + f.Blend + within + Wear * 2f;
				Vector3 gap = at - f.Centre;
				if (Vector3.Dot(gap, gap) > reach * reach) continue;
				close.Add(i);
				if (!f.Cut) any = true;
			}
		}

		// ── Thinning ──

		/// <summary>How far a point lies from a set of planes, squared and summed.</summary>
		private struct Planes
		{
			public double Xx, Xy, Xz, Xw, Yy, Yz, Yw, Zz, Zw, Ww;

			public void Add(double a, double b, double c, double d, double weight)
			{
				Xx += a * a * weight;
				Xy += a * b * weight;
				Xz += a * c * weight;
				Xw += a * d * weight;
				Yy += b * b * weight;
				Yz += b * c * weight;
				Yw += b * d * weight;
				Zz += c * c * weight;
				Zw += c * d * weight;
				Ww += d * d * weight;
			}

			public void Add(in Planes o)
			{
				Xx += o.Xx;
				Xy += o.Xy;
				Xz += o.Xz;
				Xw += o.Xw;
				Yy += o.Yy;
				Yz += o.Yz;
				Yw += o.Yw;
				Zz += o.Zz;
				Zw += o.Zw;
				Ww += o.Ww;
			}

			/// <summary>How much skin these planes stand for.</summary>
			public double Size => Xx + Yy + Zz;

			public double At(Vector3 p)
			{
				double x = p.x, y = p.y, z = p.z;
				return Xx * x * x + 2 * Xy * x * y + 2 * Xz * x * z + 2 * Xw * x + Yy * y * y + 2 * Yz * y * z + 2 * Yw * y + Zz * z * z + 2 * Zw * z + Ww;
			}

			/// <summary>The point nearest all the planes; false when there is no single one.</summary>
			public bool Best(out Vector3 p)
			{
				double a = Yy * Zz - Yz * Yz, b = Xz * Yz - Xy * Zz, c = Xy * Yz - Xz * Yy, all = Xx * a + Xy * b + Xz * c, size = Xx + Yy + Zz;
				p = Vector3.zero;
				if (Math.Abs(all) < 1e-7 * size * size * size) return false;
				double e = Xx * Zz - Xz * Xz, f = Xy * Xz - Xx * Yz, i = Xx * Yy - Xy * Xy;
				p = new Vector3((float)(-(a * Xw + b * Yw + c * Zw) / all), (float)(-(b * Xw + e * Yw + f * Zw) / all), (float)(-(c * Xw + f * Yw + i * Zw) / all));
				return true;
			}
		}

		private struct Fold
		{
			public double Cost;
			public int A, B, Stamp;
			public Vector3 To;
		}

		/// <summary>Folds away the edges that matter least until no more triangles are left than asked for, or until the next would move the skin further than may be lost: a few triangles too many are better than a crumpled face.</summary>
		private static void Thin(List<Vector3> points, List<int> faces, int most, float lose)
		{
			int count = faces.Count / 3, left = count;
			if (left <= most) return;
			var planes = new Planes[points.Count];
			var round = new List<int>[points.Count];
			var stamps = new int[points.Count];
			var gone = new bool[count];
			for (int i = 0; i < points.Count; i++) round[i] = new List<int>(6);
			for (int t = 0; t < count; t++)
			{
				Vector3 a = points[faces[t * 3]], n = Vector3.Cross(points[faces[t * 3 + 1]] - a, points[faces[t * 3 + 2]] - a);
				float area = StructureMath.Length(n);
				if (area > 1e-12f) n *= 1f / area;
				double d = -((double)n.x * a.x + (double)n.y * a.y + (double)n.z * a.z);
				for (int k = 0; k < 3; k++)
				{
					int i = faces[t * 3 + k];
					round[i].Add(t);
					planes[i].Add(n.x, n.y, n.z, d, area);
				}
			}
			var heap = new List<Fold>(count * 2);
			void Push(Fold fold)
			{
				heap.Add(fold);
				int i = heap.Count - 1;
				while (i > 0)
				{
					int up = (i - 1) / 2;
					if (heap[up].Cost <= heap[i].Cost) break;
					(heap[up], heap[i]) = (heap[i], heap[up]);
					i = up;
				}
			}
			Fold Take()
			{
				Fold top = heap[0];
				heap[0] = heap[heap.Count - 1];
				heap.RemoveAt(heap.Count - 1);
				int i = 0;
				while (true)
				{
					int small = i * 2 + 1;
					if (small >= heap.Count) break;
					if (small + 1 < heap.Count && heap[small + 1].Cost < heap[small].Cost) small++;
					if (heap[i].Cost <= heap[small].Cost) break;
					(heap[small], heap[i]) = (heap[i], heap[small]);
					i = small;
				}
				return top;
			}
			void Consider(int a, int b)
			{
				Planes both = planes[a];
				both.Add(planes[b]);
				Vector3 half = (points[a] + points[b]) * 0.5f;
				float length = StructureMath.Length(points[a] - points[b]);
				if (!both.Best(out Vector3 to) || StructureMath.Length(to - half) > length) to = half;
				double off = Math.Max(0.0, both.At(to));
				if (off > (double)lose * lose * both.Size) return;
				// A little for length too: flat parts then thin out evenly instead of in slivers.
				Push(new Fold { Cost = off + 1e-5 * length * length * length * length, A = a, B = b, Stamp = stamps[a] + stamps[b], To = to });
			}
			bool Turns(List<int> those, int moved, int other, Vector3 to)
			{
				foreach (int t in those)
				{
					int i = faces[t * 3], j = faces[t * 3 + 1], k = faces[t * 3 + 2];
					if (i == other || j == other || k == other) continue;
					Vector3 a = points[i], b = points[j], c = points[k], before = Vector3.Cross(b - a, c - a);
					if (i == moved) a = to;
					else if (j == moved) b = to;
					else c = to;
					Vector3 after = Vector3.Cross(b - a, c - a);
					if (Vector3.Dot(before, after) <= 0.15f * StructureMath.Length(before) * StructureMath.Length(after)) return true;
				}
				return false;
			}
			for (int t = 0; t < count; t++)
			{
				for (int k = 0; k < 3; k++)
				{
					int a = faces[t * 3 + k], b = faces[t * 3 + (k + 1) % 3];
					if (a < b) Consider(a, b);
				}
			}
			var beside = new HashSet<int>();
			var next = new List<int>();
			while (left > most && heap.Count > 0)
			{
				Fold fold = Take();
				int a = fold.A, b = fold.B;
				if (round[a] == null || round[b] == null || fold.Stamp != stamps[a] + stamps[b]) continue;
				// Two points may only become one when no more than two others know both, or the skin would be pinched.
				beside.Clear();
				foreach (int t in round[a])
				{
					for (int k = 0; k < 3; k++) beside.Add(faces[t * 3 + k]);
				}
				int shared = 0;
				next.Clear();
				foreach (int t in round[b])
				{
					for (int k = 0; k < 3; k++)
					{
						int i = faces[t * 3 + k];
						if (i == a || i == b || next.Contains(i)) continue;
						next.Add(i);
						if (beside.Contains(i)) shared++;
					}
				}
				if (shared > 2 || Turns(round[a], a, b, fold.To) || Turns(round[b], b, a, fold.To)) continue;
				points[a] = fold.To;
				planes[a].Add(planes[b]);
				stamps[a]++;
				foreach (int t in round[b])
				{
					bool both = false;
					for (int k = 0; k < 3; k++)
					{
						if (faces[t * 3 + k] == a) both = true;
					}
					if (both)
					{
						gone[t] = true;
						left--;
						for (int k = 0; k < 3; k++)
						{
							int i = faces[t * 3 + k];
							if (i != b) round[i].Remove(t);
						}
						continue;
					}
					for (int k = 0; k < 3; k++)
					{
						if (faces[t * 3 + k] == b) faces[t * 3 + k] = a;
					}
					round[a].Add(t);
				}
				round[b] = null;
				next.Clear();
				foreach (int t in round[a])
				{
					for (int k = 0; k < 3; k++)
					{
						int i = faces[t * 3 + k];
						if (i != a && !next.Contains(i)) next.Add(i);
					}
				}
				foreach (int i in next) Consider(a, i);
			}
			var kept = new List<int>(left * 3);
			for (int t = 0; t < count; t++)
			{
				if (gone[t]) continue;
				kept.Add(faces[t * 3]);
				kept.Add(faces[t * 3 + 1]);
				kept.Add(faces[t * 3 + 2]);
			}
			faces.Clear();
			faces.AddRange(kept);
		}

		// ── Helpers for fields ──

		/// <summary>0 below the first value, 1 above the second, smooth between.</summary>
		public static float Ease(float from, float to, float x)
		{
			float t = Math.Min(1f, Math.Max(0f, (x - from) / (to - from)));
			return t * t * (3f - 2f * t);
		}

		/// <summary>A value read smoothly from a row of (place, value) pairs in rising order.</summary>
		public static float Read(float x, params (float At, float Value)[] row)
		{
			if (x <= row[0].At) return row[0].Value;
			for (int i = 1; i < row.Length; i++)
			{
				if (x < row[i].At) return row[i - 1].Value + (row[i].Value - row[i - 1].Value) * Ease(row[i - 1].At, row[i].At, x);
			}
			return row[row.Length - 1].Value;
		}
	}
}
