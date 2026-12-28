using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The shapes that are no boxes: turned, swept, lofted, cut out, arched, curved, hung and broken.</summary>
	public sealed partial class PieceBuilder
	{
		private const double Tau = Math.PI * 2.0;

		/// <summary>Sides for something round on this level: all, two thirds, or a third.</summary>
		public int Sides(int near) => Level == 0 ? near : Math.Max(4, Level == 1 ? near * 2 / 3 : near / 3);

		/// <summary>Repeatable noise, 0 to 1, that changes over about a metre; stretch the point for finer or coarser.</summary>
		public static float Noise(Vector3 p, int seed = 0)
		{
			int x = (int)Math.Floor(p.x), y = (int)Math.Floor(p.y), z = (int)Math.Floor(p.z);
			float fx = p.x - x, fy = p.y - y, fz = p.z - z;
			fx = fx * fx * (3f - 2f * fx);
			fy = fy * fy * (3f - 2f * fy);
			fz = fz * fz * (3f - 2f * fz);
			float At(int i, int k, int m) => (StructureRandom.Mix((uint)((x + i) * 73856093) ^ (uint)((y + k) * 19349663) ^ (uint)((z + m) * 83492791) ^ (uint)(seed * 2654435)) >> 8) / 16777216f;
			float Line(int k, int m) => At(0, k, m) + (At(1, k, m) - At(0, k, m)) * fx;
			float a = Line(0, 0) + (Line(1, 0) - Line(0, 0)) * fy, b = Line(0, 1) + (Line(1, 1) - Line(0, 1)) * fy;
			return a + (b - a) * fz;
		}

		// ── A skin over a net of points: what the round and bent shapes are made of ──

		/// <summary>
		/// True while the back of a net is made. It runs the other way across, so its faces are cut along the other corners: then
		/// both sides fold along the same line, and the back never comes through the front of an uneven cloth.
		/// </summary>
		private bool behind;

		/// <summary>
		/// Faces over a net of points, <c>net[u, v]</c>, seen from the side that Cross(along u, along v) points to. Neighbouring
		/// faces that meet at less than <paramref name="crease"/> degrees are lit as one smooth surface.
		/// </summary>
		/// <param name="closed">True when the last column of u is the first again, so the light runs smoothly over the seam.</param>
		/// <param name="scale">Stretches the picture: metres along u and v are multiplied by it.</param>
		public void Net(Vector3[,] net, float crease = 40f, bool closed = false, bool bothSides = false, Vector2? scale = null)
		{
			int nu = net.GetLength(0), nv = net.GetLength(1);
			if (nu < 2 || nv < 2) return;
			Vector2 stretch = scale ?? new Vector2(1f, 1f);
			var normals = new Vector3[nu - 1, nv - 1];
			for (int i = 0; i < nu - 1; i++)
			{
				for (int j = 0; j < nv - 1; j++)
				{
					normals[i, j] = StructureMath.Unit(Vector3.Cross(net[i + 1, j + 1] - net[i, j], net[i, j + 1] - net[i + 1, j]));
				}
			}
			// Metres along the net: measured on its widest row and column, so the picture neither swims nor shrinks at a waist.
			var us = new float[nu];
			var vs = new float[nv];
			for (int i = 1; i < nu; i++)
			{
				float widest = 0f;
				for (int j = 0; j < nv; j++) widest = Math.Max(widest, StructureMath.Length(net[i, j] - net[i - 1, j]));
				us[i] = us[i - 1] + widest * stretch.x;
			}
			for (int j = 1; j < nv; j++)
			{
				float widest = 0f;
				for (int i = 0; i < nu; i++) widest = Math.Max(widest, StructureMath.Length(net[i, j] - net[i, j - 1]));
				vs[j] = vs[j - 1] + widest * stretch.y;
			}
			var shift = new Vector2(random.Range(16) * 0.125f, random.Range(16) * 0.125f);
			float limit = (float)Math.Cos(crease * Math.PI / 180.0);
			var made = new Dictionary<(int, int, int), int>();
			int Corner(int i, int j, int fi, int fj)
			{
				Vector3 own = normals[fi, fj], sum = own;
				for (int di = -1; di <= 0; di++)
				{
					for (int dj = -1; dj <= 0; dj++)
					{
						int gi = i + di, gj = j + dj;
						if (closed) gi = (gi + nu - 1) % (nu - 1);
						if (gi < 0 || gj < 0 || gi >= nu - 1 || gj >= nv - 1 || (gi == fi && gj == fj)) continue;
						if (Vector3.Dot(own, normals[gi, gj]) >= limit) sum += normals[gi, gj];
					}
				}
				Vector3 n = StructureMath.Unit(sum);
				int key = ((int)Math.Round(n.x * 60f) + 64) << 16 | ((int)Math.Round(n.y * 60f) + 64) << 8 | ((int)Math.Round(n.z * 60f) + 64);
				if (!made.TryGetValue((i, j, key), out int index))
				{
					made.Add((i, j, key), index = part.Positions.Count);
					Vertex(net[i, j], n, new Vector2(us[i], vs[j]) + shift);
				}
				return index;
			}
			for (int i = 0; i < nu - 1; i++)
			{
				for (int j = 0; j < nv - 1; j++)
				{
					if (normals[i, j] == Vector3.zero) continue;
					int a = Corner(i, j, i, j), b = Corner(i + 1, j, i, j), c = Corner(i + 1, j + 1, i, j), d = Corner(i, j + 1, i, j);
					if (behind)
					{
						Tri(a, b, d);
						Tri(b, c, d);
						continue;
					}
					Tri(a, b, c);
					Tri(a, c, d);
				}
			}
			if (!bothSides) return;
			var back = new Vector3[nu, nv];
			for (int i = 0; i < nu; i++)
			{
				for (int j = 0; j < nv; j++)
				{
					// The other side lies a thread's breadth behind this one: on the very same points each would shade the other.
					Vector3 front = normals[Math.Min(i, nu - 2), Math.Min(j, nv - 2)] + normals[Math.Max(i - 1, 0), Math.Max(j - 1, 0)];
					back[nu - 1 - i, j] = net[i, j] - StructureMath.Unit(front) * 0.002f;
				}
			}
			behind = true;
			Net(back, crease, closed, false, scale);
			behind = false;
		}

		/// <summary>
		/// Turns a profile about the upright axis through <paramref name="centre"/>. The profile runs from the bottom to the top:
		/// x is how far out, y how high. Corners sharper than 40 degrees stay sharp.
		/// </summary>
		public void Lathe(Vector3 centre, Vector2[] profile, int sides, float fromDegrees = 0f, float toDegrees = 360f, float crease = 40f)
		{
			sides = Sides(sides);
			bool closed = Math.Abs(toDegrees - fromDegrees - 360f) < 0.01f;
			var net = new Vector3[sides + 1, profile.Length];
			for (int i = 0; i <= sides; i++)
			{
				StructureMath.SinCos(fromDegrees + (toDegrees - fromDegrees) * i / sides, out float sin, out float cos);
				for (int j = 0; j < profile.Length; j++) net[i, j] = centre + new Vector3(sin * profile[j].x, profile[j].y, cos * profile[j].x);
			}
			Net(net, crease, closed);
		}

		/// <summary>
		/// Skins a row of outlines that all have the same number of points, clockwise seen from the end they grow towards. Good
		/// for hulls, limbs, tapering and twisting things.
		/// </summary>
		public void Loft(IList<Vector3[]> rings, bool capFrom = true, bool capTo = true, float crease = 40f, bool closed = true)
		{
			int around = rings[0].Length, count = rings.Count;
			var net = new Vector3[closed ? around + 1 : around, count];
			for (int k = 0; k < count; k++)
			{
				for (int i = 0; i < around; i++) net[i, k] = rings[k][i];
				if (closed) net[around, k] = rings[k][0];
			}
			Net(net, crease, closed);
			if (!closed) return;
			if (capFrom) Fan(rings[0], true);
			if (capTo) Fan(rings[count - 1], false);
		}

		/// <summary>A flat lid over an outline that has a middle every point of it can see.</summary>
		private void Fan(Vector3[] ring, bool under)
		{
			Vector3 middle = Vector3.zero, normal = Vector3.zero;
			foreach (Vector3 p in ring) middle += p;
			middle *= 1f / ring.Length;
			for (int i = 0; i < ring.Length; i++) normal += Vector3.Cross(ring[i] - middle, ring[(i + 1) % ring.Length] - middle);
			normal = StructureMath.Unit(under ? normal * -1f : normal);
			if (normal == Vector3.zero) return;
			int start = part.Positions.Count;
			Vertex(middle, normal, Map(middle, normal, Vector3.zero, -1));
			foreach (Vector3 p in ring) Vertex(p, normal, Map(p, normal, Vector3.zero, -1));
			for (int i = 0; i < ring.Length; i++)
			{
				int a = start + 1 + i, b = start + 1 + (i + 1) % ring.Length;
				if (under) Tri(start, b, a);
				else Tri(start, a, b);
			}
		}

		/// <summary>
		/// Pulls an outline (x to the right, y along <paramref name="up"/>, any direction round) along a path.
		/// </summary>
		/// <param name="sizes">How large the outline is at each point of the path; null is 1 everywhere.</param>
		public void Sweep(IList<Vector3> path, Vector2[] outline, Vector3 up, IList<float> sizes = null, bool caps = true, float crease = 40f)
		{
			float area = 0f;
			for (int i = 0; i < outline.Length; i++)
			{
				Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
				area += a.x * b.y - b.x * a.y;
			}
			var rings = new List<Vector3[]>();
			Vector3 last = up;
			for (int k = 0; k < path.Count; k++)
			{
				Vector3 along = StructureMath.Unit(path[Math.Min(k + 1, path.Count - 1)] - path[Math.Max(k - 1, 0)]);
				Vector3 high = last - along * Vector3.Dot(last, along);
				if (StructureMath.Length(high) < 0.05f) high = Vector3.Cross(along, new Vector3(along.y, along.z, along.x));
				high = StructureMath.Unit(high);
				last = high;
				Vector3 right = Vector3.Cross(along, high);
				float size = sizes != null ? sizes[k] : 1f;
				var ring = new Vector3[outline.Length];
				for (int i = 0; i < outline.Length; i++)
				{
					Vector2 p = outline[area > 0f ? outline.Length - 1 - i : i] * size;
					ring[i] = path[k] + right * p.x + high * p.y;
				}
				rings.Add(ring);
			}
			Loft(rings, caps, caps, crease);
		}

		/// <summary>A round bar or branch along a path.</summary>
		public void Tube(IList<Vector3> path, float radius, int sides = 6, IList<float> sizes = null, bool caps = true)
		{
			sides = Math.Max(3, Sides(sides));
			var outline = new Vector2[sides];
			for (int i = 0; i < sides; i++) outline[i] = new Vector2((float)Math.Sin(Tau * i / sides), (float)Math.Cos(Tau * i / sides)) * radius;
			Vector3 along = path[path.Count - 1] - path[0];
			Sweep(path, outline, Math.Abs(along.y) > StructureMath.Length(along) * 0.9f ? new Vector3(0f, 0f, 1f) : new Vector3(0f, 1f, 0f), sizes, caps, 75f);
		}

		/// <summary>Points on a smooth curve through the given ones.</summary>
		public static List<Vector3> Smooth(IList<Vector3> through, int steps)
		{
			var points = new List<Vector3>();
			for (int i = 0; i < through.Count - 1; i++)
			{
				Vector3 a = through[Math.Max(0, i - 1)], b = through[i], c = through[i + 1], d = through[Math.Min(through.Count - 1, i + 2)];
				for (int k = 0; k < steps; k++)
				{
					float t = k / (float)steps, t2 = t * t, t3 = t2 * t;
					points.Add((b * 2f + (c - a) * t + (a * 2f - b * 5f + c * 4f - d) * t2 + (b * 3f - a - c * 3f + d) * t3) * 0.5f);
				}
			}
			points.Add(through[through.Count - 1]);
			return points;
		}

		/// <summary>Points on part of an upright circle that faces +z: 0 degrees is up, 90 is +x.</summary>
		public static List<Vector3> Arc(Vector3 centre, float radius, float fromDegrees, float toDegrees, int steps)
		{
			var points = new List<Vector3>();
			for (int i = 0; i <= steps; i++)
			{
				StructureMath.SinCos(fromDegrees + (toDegrees - fromDegrees) * i / steps, out float sin, out float cos);
				points.Add(centre + new Vector3(sin * radius, cos * radius, 0f));
			}
			return points;
		}

		// ── Cut out ──

		/// <summary>
		/// A flat shape with an outline in x and y, from <paramref name="z0"/> to <paramref name="z1"/>, its edges softened. The
		/// outline may be hollow (a letter, a cog) but must not cross itself.
		/// </summary>
		public void Extrude(IList<Vector2> outline, float z0, float z1, float bevel = 0f, int grain = -1, bool back = true)
		{
			if (!Fine) bevel = 0f;
			var points = new List<Vector2>(outline);
			float area = 0f;
			for (int i = 0; i < points.Count; i++)
			{
				Vector2 a = points[i], b = points[(i + 1) % points.Count];
				area += a.x * b.y - b.x * a.y;
			}
			if (area > 0f) points.Reverse();
			// Clockwise from here on, seen from +z with x to the left as the engine shows it: walk it and the inside is on one hand.
			int count = points.Count;
			var inner = new Vector2[count];
			for (int i = 0; i < count; i++)
			{
				Vector2 before = points[(i + count - 1) % count], at = points[i], after = points[(i + 1) % count];
				Vector2 e0 = Unit(at - before), e1 = Unit(after - at);
				var n0 = new Vector2(e0.y, -e0.x);
				var n1 = new Vector2(e1.y, -e1.x);
				Vector2 miter = n0 + n1;
				float length = Math.Max(0.35f, miter.x * miter.x + miter.y * miter.y);
				inner[i] = at + miter * (2f * bevel / length);
			}
			List<int> triangles = Ears(points);
			for (int face = 0; face < (back ? 2 : 1); face++)
			{
				float z = face == 0 ? z1 : z0;
				var normal = new Vector3(0f, 0f, face == 0 ? 1f : -1f);
				int start = part.Positions.Count;
				for (int i = 0; i < count; i++)
				{
					var p = new Vector3(inner[i].x, inner[i].y, z);
					Vertex(p, normal, Map(p, normal, Vector3.zero, grain));
				}
				for (int i = 0; i < triangles.Count; i += 3)
				{
					if (face == 0) Tri(start + triangles[i], start + triangles[i + 2], start + triangles[i + 1]);
					else Tri(start + triangles[i], start + triangles[i + 1], start + triangles[i + 2]);
				}
			}
			float run = 0f;
			for (int i = 0; i < count; i++)
			{
				Vector2 a = points[i], b = points[(i + 1) % count];
				float length = (float)Math.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y));
				Vector2 uv(float along, float across) => grain < 0 ? new Vector2(across, along) : new Vector2(along, across);
				Quad(new Vector3(a.x, a.y, z0 + bevel), new Vector3(a.x, a.y, z1 - bevel), new Vector3(b.x, b.y, z1 - bevel), new Vector3(b.x, b.y, z0 + bevel),
					uv(run, z0), uv(run, z1), uv(run + length, z1), uv(run + length, z0));
				if (bevel > 0f)
				{
					Vector2 ia = inner[i], ib = inner[(i + 1) % count];
					Quad(new Vector3(a.x, a.y, z1 - bevel), new Vector3(ia.x, ia.y, z1), new Vector3(ib.x, ib.y, z1), new Vector3(b.x, b.y, z1 - bevel),
						uv(run, z1), uv(run, z1 + bevel), uv(run + length, z1 + bevel), uv(run + length, z1));
					if (back) Quad(new Vector3(ia.x, ia.y, z0), new Vector3(a.x, a.y, z0 + bevel), new Vector3(b.x, b.y, z0 + bevel), new Vector3(ib.x, ib.y, z0),
						uv(run, z0 - bevel), uv(run, z0), uv(run + length, z0), uv(run + length, z0 - bevel));
				}
				run += length;
			}
		}

		private static Vector2 Unit(Vector2 v)
		{
			float length = (float)Math.Sqrt(v.x * v.x + v.y * v.y);
			return length < 1e-9f ? Vector2.zero : v * (1f / length);
		}

		/// <summary>Cuts an outline into triangles, an ear at a time.</summary>
		private static List<int> Ears(List<Vector2> points)
		{
			var left = new List<int>();
			for (int i = 0; i < points.Count; i++) left.Add(i);
			var triangles = new List<int>();
			float Side(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
			int guard = points.Count * points.Count;
			while (left.Count > 3 && guard-- > 0)
			{
				bool cut = false;
				for (int i = 0; i < left.Count && !cut; i++)
				{
					int ia = left[(i + left.Count - 1) % left.Count], ib = left[i], ic = left[(i + 1) % left.Count];
					Vector2 a = points[ia], b = points[ib], c = points[ic];
					if (Side(a, b, c) >= -1e-9f) continue;
					bool clear = true;
					foreach (int other in left)
					{
						if (other == ia || other == ib || other == ic) continue;
						Vector2 p = points[other];
						if (Side(a, b, p) <= 0f && Side(b, c, p) <= 0f && Side(c, a, p) <= 0f)
						{
							clear = false;
							break;
						}
					}
					if (!clear) continue;
					triangles.Add(ia);
					triangles.Add(ib);
					triangles.Add(ic);
					left.RemoveAt(i);
					cut = true;
				}
				if (!cut) left.RemoveAt(0);
			}
			if (left.Count == 3) triangles.AddRange(left);
			return triangles;
		}

		// ── Cut stone ──

		/// <summary>
		/// A solid with eight corners of its own and soft edges: wedges, leaning blocks, voussoirs, chipped stones. A corner's
		/// place in the array is x + 2y + 4z, each 0 on the low side and 1 on the high one.
		/// </summary>
		public void Hexa(Vector3[] corners, float bevel = 0.02f, int grain = -1, Faces skip = Faces.None, bool own = true)
		{
			if (!Fine) bevel = 0f;
			Vector2 shift = own ? new Vector2(random.Range(16) * 0.125f, random.Range(16) * 0.125f) : Vector2.zero;
			Vector3 middle = Vector3.zero;
			foreach (Vector3 c in corners) middle += c;
			middle *= 0.125f;
			int Bit(int axis) => 1 << axis;
			float shortest = float.MaxValue;
			for (int i = 0; i < 8; i++)
			{
				for (int axis = 0; axis < 3; axis++)
				{
					if ((i & Bit(axis)) == 0) shortest = Math.Min(shortest, StructureMath.Length(corners[i | Bit(axis)] - corners[i]));
				}
			}
			bevel = Math.Min(bevel, shortest * 0.3f);
			// The corner of a face: drawn in along the face's two edges.
			Vector3 P(int corner, int axis)
			{
				Vector3 p = corners[corner];
				for (int other = 0; other < 3; other++)
				{
					if (other != axis) p += StructureMath.Unit(corners[corner ^ Bit(other)] - corners[corner]) * bevel;
				}
				return p;
			}
			var normals = new Vector3[6];
			for (int axis = 0; axis < 3; axis++)
			{
				int u = Bit((axis + 1) % 3), v = Bit((axis + 2) % 3);
				for (int high = 0; high < 2; high++)
				{
					int o = high * Bit(axis);
					Vector3 n = StructureMath.Unit(Vector3.Cross(corners[o | u | v] - corners[o], corners[o | v] - corners[o | u]));
					Vector3 out_ = (corners[o] + corners[o | u] + corners[o | v] + corners[o | u | v]) * 0.25f - middle;
					normals[axis * 2 + high] = Vector3.Dot(n, out_) < 0f ? n * -1f : n;
				}
			}
			bool Skips(int axis, int high) => (skip & (Faces)(1 << (axis * 2 + (high > 0 ? 0 : 1)))) != 0;
			void Out(int a, int b, int c, Vector3 n)
			{
				Vector3 cross = Vector3.Cross(part.Positions[b] - part.Positions[a], part.Positions[c] - part.Positions[a]);
				if (Vector3.Dot(cross, moved ? Lean(n) : n) >= 0f) Raw(a, b, c);
				else Raw(a, c, b);
			}
			for (int axis = 0; axis < 3; axis++)
			{
				int u = Bit((axis + 1) % 3), v = Bit((axis + 2) % 3);
				for (int high = 0; high < 2; high++)
				{
					if (Skips(axis, high)) continue;
					int o = high * Bit(axis);
					Vector3 n = normals[axis * 2 + high];
					int i = part.Positions.Count;
					foreach (int corner in new[] { o, o | u, o | u | v, o | v })
					{
						Vector3 p = P(corner, axis);
						Vertex(p, n, Map(p, n, middle, grain) + shift);
					}
					Out(i, i + 1, i + 2, n);
					Out(i, i + 2, i + 3, n);
				}
			}
			if (bevel < 1e-4f) return;
			for (int axis = 0; axis < 3; axis++)
			{
				int u = (axis + 1) % 3, v = (axis + 2) % 3;
				for (int hu = 0; hu < 2; hu++)
				{
					for (int hv = 0; hv < 2; hv++)
					{
						if (Skips(u, hu) || Skips(v, hv)) continue;
						int low = hu * Bit(u) | hv * Bit(v), top = low | Bit(axis);
						Vector3 nu = normals[u * 2 + hu], nv = normals[v * 2 + hv];
						int i = part.Positions.Count;
						Vector3 a = P(low, u), b = P(top, u), c = P(top, v), d = P(low, v);
						Vertex(a, nu, Map(a, nu, middle, grain) + shift);
						Vertex(b, nu, Map(b, nu, middle, grain) + shift);
						Vertex(c, nv, Map(c, nu, middle, grain) + shift);
						Vertex(d, nv, Map(d, nu, middle, grain) + shift);
						Out(i, i + 1, i + 2, nu + nv);
						Out(i, i + 2, i + 3, nu + nv);
					}
				}
			}
			for (int corner = 0; corner < 8; corner++)
			{
				int x = corner & 1, y = corner >> 1 & 1, z = corner >> 2;
				if (Skips(0, x) || Skips(1, y) || Skips(2, z)) continue;
				int i = part.Positions.Count;
				Vector3 n = normals[x] + normals[2 + y] + normals[4 + z];
				for (int axis = 0; axis < 3; axis++)
				{
					Vector3 p = P(corner, axis), own_ = normals[axis * 2 + (axis == 0 ? x : axis == 1 ? y : z)];
					Vertex(p, own_, Map(p, normals[x], middle, grain) + shift);
				}
				Out(i, i + 1, i + 2, n);
			}
		}

		/// <summary>The corners of an upright box, for <see cref="Hexa"/>.</summary>
		public static Vector3[] Corners(float x0, float y0, float z0, float x1, float y1, float z1)
		{
			var corners = new Vector3[8];
			for (int i = 0; i < 8; i++) corners[i] = new Vector3((i & 1) == 0 ? x0 : x1, (i & 2) == 0 ? y0 : y1, (i & 4) == 0 ? z0 : z1);
			return corners;
		}

		/// <summary>A box whose corners hands have cut: each is off by up to <paramref name="wear"/> metres.</summary>
		public void Worn(float x0, float y0, float z0, float x1, float y1, float z1, float wear = 0.03f, float bevel = 0.03f, int grain = -1, Faces skip = Faces.None)
		{
			Vector3[] corners = Corners(x0, y0, z0, x1, y1, z1);
			if (Level < 2)
			{
				for (int i = 0; i < 8; i++) corners[i] -= new Vector3(((i & 1) * 2 - 1) * random.Value(), ((i >> 1 & 1) * 2 - 1) * random.Value(), ((i >> 2) * 2 - 1) * random.Value()) * wear;
			}
			Hexa(corners, bevel, grain, skip);
		}

		/// <summary>
		/// The wedge stones of a round or pointed arch that faces +z: its opening is <paramref name="half"/> to each side of x = 0
		/// and springs from height <paramref name="spring"/>, <paramref name="rise"/> up to the crown.
		/// </summary>
		public void ArchStones(float half, float spring, float rise, float reach, float z0, float z1, int stones, bool pointed = false, float bevel = 0.02f)
		{
			if (!Fine) stones = Math.Max(3, stones / 2 | 1);
			for (int i = 0; i < stones; i++)
			{
				Vector2 a = OnArch(i / (float)stones, half, spring, rise, pointed, out Vector2 na), b = OnArch((i + 1) / (float)stones, half, spring, rise, pointed, out Vector2 nb);
				float more = i == stones / 2 && !pointed ? reach * 1.2f : reach;
				var corners = new Vector3[8];
				for (int z = 0; z < 2; z++)
				{
					float at = z == 0 ? z0 : z1;
					corners[z * 4] = new Vector3(a.x, a.y, at);
					corners[z * 4 + 1] = new Vector3(b.x, b.y, at);
					corners[z * 4 + 2] = new Vector3(a.x + na.x * more, a.y + na.y * more, at);
					corners[z * 4 + 3] = new Vector3(b.x + nb.x * more, b.y + nb.y * more, at);
				}
				Hexa(corners, bevel, 0);
			}
		}

		/// <summary>A point of an arch, t from 0 on the left foot to 1 on the right one, and the way out of the opening there.</summary>
		public static Vector2 OnArch(float t, float half, float spring, float rise, bool pointed, out Vector2 outward)
		{
			Vector2 At(float s)
			{
				s = Math.Max(0f, Math.Min(1f, s));
				if (!pointed)
				{
					double angle = Math.PI * (1.0 - s);
					return new Vector2((float)Math.Cos(angle) * half, spring + (float)Math.Sin(angle) * rise);
				}
				// Two arcs that lean on each other.
				float k = s < 0.5f ? s * 2f : (1f - s) * 2f;
				float radius = (half * half + rise * rise) / (2f * half);
				double full = Math.Asin(Math.Min(1f, rise / radius)), a = full * k;
				if (rise > radius) a = (Math.PI - full) * k;
				float x = -half + radius - radius * (float)Math.Cos(a), y = radius * (float)Math.Sin(a);
				return new Vector2(s < 0.5f ? x : -x, spring + y);
			}
			Vector2 p = At(t), along = At(t + 0.01f) - At(t - 0.01f);
			if (pointed && Math.Abs(t - 0.5f) < 0.011f) along = new Vector2(1f, 0f);
			along = Unit(along);
			outward = new Vector2(-along.y, along.x);
			return p;
		}

		/// <summary>
		/// A wall that faces +z with an arched way through it, the faces and the inside of the arch, without edges of its own:
		/// put <see cref="ArchStones"/> round it.
		/// </summary>
		public void ArchedWall(float x0, float x1, float y1, float half, float spring, float rise, float z0, float z1, bool pointed = false, int steps = 12, bool ends = false)
		{
			steps = Sides(steps);
			var points = new Vector2[steps + 1];
			for (int i = 0; i <= steps; i++) points[i] = OnArch(i / (float)steps, half, spring, rise, pointed, out _);
			for (int face = 0; face < 2; face++)
			{
				float z = face == 0 ? z1 : z0;
				void Rect(float l, float b, float r, float t, float lt = 0f, float rt = 0f)
				{
					// lt and rt lift the lower corners to follow the arch.
					var a = new Vector3(r, b + rt, z);
					var c = new Vector3(l, b + lt, z);
					if (face == 0) Quad(a, new Vector3(r, t, z), new Vector3(l, t, z), c);
					else Quad(c, new Vector3(l, t, z), new Vector3(r, t, z), a);
				}
				Rect(x0, 0f, -half, y1);
				Rect(half, 0f, x1, y1);
				for (int i = 0; i < steps; i++) Rect(points[i].x, 0f, points[i + 1].x, y1, points[i].y, points[i + 1].y);
			}
			Quad(new Vector3(-half, 0f, z0), new Vector3(-half, spring, z0), new Vector3(-half, spring, z1), new Vector3(-half, 0f, z1));
			Quad(new Vector3(half, 0f, z1), new Vector3(half, spring, z1), new Vector3(half, spring, z0), new Vector3(half, 0f, z0));
			var net = new Vector3[2, steps + 1];
			for (int i = 0; i <= steps; i++)
			{
				net[0, i] = new Vector3(points[i].x, points[i].y, z1);
				net[1, i] = new Vector3(points[i].x, points[i].y, z0);
			}
			Net(net);
			if (!ends) return;
			Quad(new Vector3(x0, 0f, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, 0f, z0));
			Quad(new Vector3(x1, 0f, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, 0f, z1));
			Quad(new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0));
		}

		/// <summary>
		/// The inside of a barrel vault along z, seen from below, and the ribs under it when <paramref name="ribs"/> is not 0.
		/// </summary>
		public void Vault(float half, float spring, float rise, float z0, float z1, int ribs = 0, bool pointed = false, int steps = 12)
		{
			steps = Sides(steps);
			var net = new Vector3[2, steps + 1];
			for (int i = 0; i <= steps; i++)
			{
				Vector2 p = OnArch(i / (float)steps, half, spring, rise, pointed, out _);
				net[0, i] = new Vector3(p.x, p.y, z1);
				net[1, i] = new Vector3(p.x, p.y, z0);
			}
			Net(net);
			for (int k = 0; k < ribs; k++)
			{
				float z = ribs == 1 ? (z0 + z1) * 0.5f : z0 + (z1 - z0) * k / (ribs - 1);
				ArchStones(half - 0.14f, spring, rise - 0.14f, 0.16f, z - 0.11f, z + 0.11f, 9, pointed);
			}
		}

		/// <summary>A hole in a curved wall: metres along the outside from its middle, with a head that drops towards the sides.</summary>
		public struct ArcHole
		{
			public float Left, Right, Bottom, Top, Arch;
		}

		/// <summary>
		/// Part of a round wall about the origin: the faces inside and out, the edges of the hole, and solid blocks a body can
		/// stand against. 0 degrees is +z, 90 is +x. The light runs smoothly on to the next piece of the same ring.
		/// </summary>
		public void RoundWall(float outer, float inner, float fromDegrees, float toDegrees, float y0, float y1, Surface outside, Surface inside, ArcHole? hole = null, bool passage = false, int steps = 4)
		{
			steps = Math.Max(1, Level == 0 ? steps : Level == 1 ? steps / 2 : 1);
			float middle = (fromDegrees + toDegrees) * 0.5f;
			var angles = new List<float>();
			for (int i = 0; i <= steps; i++) angles.Add(fromDegrees + (toDegrees - fromDegrees) * i / steps);
			float Along(float degrees) => (float)((degrees - middle) * Math.PI / 180.0) * outer;
			float Degrees(float along) => middle + (float)(along / outer * 180.0 / Math.PI);
			ArcHole h = hole ?? default;
			if (hole != null)
			{
				int cuts = h.Arch > 0f ? Sides(6) : 1;
				angles.RemoveAll(a => Along(a) > h.Left - 0.05f && Along(a) < h.Right + 0.05f);
				for (int i = 0; i <= cuts; i++) angles.Add(Degrees(h.Left + (h.Right - h.Left) * i / cuts));
				angles.Sort();
			}
			float Head(float along)
			{
				float t = Math.Min(1f, Math.Abs((along - (h.Left + h.Right) * 0.5f) / ((h.Right - h.Left) * 0.5f)));
				return h.Top - h.Arch * (1f - (float)Math.Sqrt(Math.Max(0f, 1f - t * t)));
			}
			Vector3 At(float degrees, float r, float y)
			{
				StructureMath.SinCos(degrees, out float sin, out float cos);
				return new Vector3(sin * r, y, cos * r);
			}
			void Patch(float a, float b, float r, float la, float lb, float ta, float tb, bool face)
			{
				if (ta - la < 1e-3f && tb - lb < 1e-3f) return;
				StructureMath.SinCos(a, out float sa, out float ca);
				StructureMath.SinCos(b, out float sb, out float cb);
				Vector3 na = new Vector3(sa, 0f, ca) * (face ? 1f : -1f), nb = new Vector3(sb, 0f, cb) * (face ? 1f : -1f);
				int i = part.Positions.Count;
				float ua = Along(a) * (r / outer), ub = Along(b) * (r / outer);
				Vertex(At(a, r, la), na, new Vector2(ua, la));
				Vertex(At(b, r, lb), nb, new Vector2(ub, lb));
				Vertex(At(b, r, tb), nb, new Vector2(ub, tb));
				Vertex(At(a, r, ta), na, new Vector2(ua, ta));
				if (face)
				{
					Tri(i, i + 1, i + 2);
					Tri(i, i + 2, i + 3);
				}
				else
				{
					Tri(i, i + 2, i + 1);
					Tri(i, i + 3, i + 2);
				}
			}
			for (int side = 0; side < 2; side++)
			{
				Use(side == 0 ? outside : inside);
				float r = side == 0 ? outer : inner;
				for (int i = 0; i < angles.Count - 1; i++)
				{
					float a = angles[i], b = angles[i + 1], at = (Along(a) + Along(b)) * 0.5f;
					if (hole != null && at > h.Left && at < h.Right)
					{
						Patch(a, b, r, y0, y0, h.Bottom, h.Bottom, side == 0);
						Patch(a, b, r, Head(Along(a)), Head(Along(b)), y1, y1, side == 0);
						if (side == 0)
						{
							float ha = Head(Along(a)), hb = Head(Along(b));
							Quad(At(a, outer, ha), At(a, inner, ha), At(b, inner, hb), At(b, outer, hb));
							if (h.Bottom > y0 + 0.01f) Quad(At(a, inner, h.Bottom), At(a, outer, h.Bottom), At(b, outer, h.Bottom), At(b, inner, h.Bottom));
						}
					}
					else Patch(a, b, r, y0, y0, y1, y1, side == 0);
				}
			}
			if (hole != null)
			{
				Use(outside);
				float l = Degrees(h.Left), r = Degrees(h.Right), hl = Head(h.Left), hr = Head(h.Right);
				Quad(At(l, inner, h.Bottom), At(l, inner, hl), At(l, outer, hl), At(l, outer, h.Bottom));
				Quad(At(r, outer, h.Bottom), At(r, outer, hr), At(r, inner, hr), At(r, inner, h.Bottom));
			}
			// Solid chords, short enough that nobody notices the wall is not quite round to walk along.
			void Chord(float a, float b, float bottom, float top)
			{
				if (b - a < 0.5f || top - bottom < 0.02f) return;
				int parts = Math.Max(1, (int)Math.Ceiling((b - a) / 16f));
				for (int i = 0; i < parts; i++)
				{
					float from = a + (b - a) * i / parts, to = a + (b - a) * (i + 1) / parts, mid = (from + to) * 0.5f;
					double halfAngle = (to - from) * Math.PI / 360.0;
					float width = 2f * outer * (float)Math.Tan(halfAngle), near = inner;
					Solid(At(mid, (outer + near) * 0.5f, (bottom + top) * 0.5f), new Vector3(width, top - bottom, outer - near), 0f, mid);
				}
			}
			if (hole != null && passage)
			{
				Chord(fromDegrees, Degrees(h.Left), y0, y1);
				Chord(Degrees(h.Right), toDegrees, y0, y1);
				Chord(Degrees(h.Left), Degrees(h.Right), h.Top, y1);
				Push(new Vector3(0f, 0f, outer), Vector3.zero);
				Opening(h.Left, h.Bottom, h.Right, h.Top);
				Pop();
			}
			else Chord(fromDegrees, toDegrees, y0, y1);
		}

		/// <summary>A flat slice of a ring, top and bottom and the rim: floors, bands and copings of round things.</summary>
		public void RingSlab(float outer, float inner, float fromDegrees, float toDegrees, float y0, float y1, int steps = 4, float bevel = 0.02f)
		{
			var profile = new List<Vector2>();
			if (inner > 0.01f) profile.Add(new Vector2(inner, y1));
			if (inner > 0.01f) profile.Add(new Vector2(inner, y0));
			else profile.Add(new Vector2(0f, y0));
			profile.Add(new Vector2(outer - bevel, y0));
			profile.Add(new Vector2(outer, y0 + bevel));
			profile.Add(new Vector2(outer, y1 - bevel));
			profile.Add(new Vector2(outer - bevel, y1));
			profile.Add(inner > 0.01f ? new Vector2(inner, y1) : new Vector2(0f, y1));
			steps = Math.Max(1, Level == 0 ? steps : steps / 2);
			// Level faces are mapped from above, so a floor's boards run straight on into the next piece.
			var net = new Vector3[steps + 1, 2];
			for (int k = 0; k < profile.Count - 1; k++)
			{
				Vector2 a = profile[k], b = profile[k + 1];
				if (Math.Abs(a.y - b.y) < 1e-5f)
				{
					for (int i = 0; i < steps; i++)
					{
						StructureMath.SinCos(fromDegrees + (toDegrees - fromDegrees) * i / steps, out float s0, out float c0);
						StructureMath.SinCos(fromDegrees + (toDegrees - fromDegrees) * (i + 1) / steps, out float s1, out float c1);
						Quad(new Vector3(s0 * a.x, a.y, c0 * a.x), new Vector3(s1 * a.x, a.y, c1 * a.x), new Vector3(s1 * b.x, b.y, c1 * b.x), new Vector3(s0 * b.x, b.y, c0 * b.x));
					}
					continue;
				}
				for (int i = 0; i <= steps; i++)
				{
					StructureMath.SinCos(fromDegrees + (toDegrees - fromDegrees) * i / steps, out float s, out float c);
					net[i, 0] = new Vector3(s * a.x, a.y, c * a.x);
					net[i, 1] = new Vector3(s * b.x, b.y, c * b.x);
				}
				Net(net);
			}
		}

		// ── Bent wood, cloth, rope and chain ──

		/// <summary>
		/// A plank with thickness between two bent edges with the same number of points, seen from the side Cross(along, from
		/// lower to upper) points to.
		/// </summary>
		public void Plank(IList<Vector3> lower, IList<Vector3> upper, float thickness, bool back = true)
		{
			int count = lower.Count;
			var net = new Vector3[count, 2];
			var behind = new Vector3[count, 2];
			for (int i = 0; i < count; i++)
			{
				Vector3 along = lower[Math.Min(i + 1, count - 1)] - lower[Math.Max(i - 1, 0)];
				Vector3 normal = StructureMath.Unit(Vector3.Cross(along, upper[i] - lower[i])) * thickness;
				net[i, 0] = lower[i];
				net[i, 1] = upper[i];
				behind[count - 1 - i, 0] = lower[i] - normal;
				behind[count - 1 - i, 1] = upper[i] - normal;
			}
			Net(net, 60f);
			if (back) Net(behind, 60f);
			if (!Middling) return;
			for (int i = 0; i < count - 1; i++)
			{
				int k = count - 1 - i;
				Quad(net[i, 1], net[i + 1, 1], behind[k - 1, 1], behind[k, 1], 0);
				Quad(net[i + 1, 0], net[i, 0], behind[k, 0], behind[k - 1, 0], 0);
			}
			Quad(behind[count - 1, 0], net[0, 0], net[0, 1], behind[count - 1, 1], 0);
			Quad(net[count - 1, 0], behind[0, 0], behind[0, 1], net[count - 1, 1], 0);
		}

		/// <summary>
		/// Cloth hung between four corners, bellied out by <paramref name="belly"/> in its middle, with folds that deepen towards
		/// the bottom.
		/// </summary>
		public void Cloth(Vector3 leftTop, Vector3 rightTop, Vector3 rightBottom, Vector3 leftBottom, Vector3 belly, int across = 8, int down = 6, float folds = 0f, int waves = 4)
		{
			Vector3 outward = StructureMath.Unit(Vector3.Cross(rightTop - leftTop, leftTop - leftBottom));
			Cloth((u, v) =>
			{
				Vector3 top = leftTop + (rightTop - leftTop) * u, bottom = leftBottom + (rightBottom - leftBottom) * u;
				Vector3 p = top + (bottom - top) * v;
				float swell = 4f * u * (1f - u) * 4f * v * (1f - v);
				return p + belly * swell + outward * (folds * v * (float)Math.Sin(u * waves * Tau));
			}, across, down);
		}

		/// <summary>Cloth given as a surface: u from left to right, v from the top down, both 0 to 1. Both sides are drawn.</summary>
		public void Cloth(Func<float, float, Vector3> at, int across, int down)
		{
			across = Math.Max(1, Level == 0 ? across : Level == 1 ? across / 2 : across / 4);
			down = Math.Max(1, Level == 0 ? down : Level == 1 ? down / 2 : down / 3);
			var net = new Vector3[across + 1, down + 1];
			for (int i = 0; i <= across; i++)
			{
				for (int j = 0; j <= down; j++) net[i, down - j] = at(i / (float)across, j / (float)down);
			}
			Net(net, 80f, false, true);
		}

		/// <summary>Points along something that hangs between two others, lowest <paramref name="sag"/> under the middle.</summary>
		public static List<Vector3> Hang(Vector3 from, Vector3 to, float sag, int steps)
		{
			var points = new List<Vector3>();
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps;
				points.Add(from + (to - from) * t + new Vector3(0f, -4f * sag * t * (1f - t), 0f));
			}
			return points;
		}

		/// <summary>A rope hanging from one point to another.</summary>
		public void RopeLine(Vector3 from, Vector3 to, float sag, float radius = 0.025f, int steps = 8)
		{
			if (Level > 1 && radius < 0.04f) return;
			Use(Surface.Rope);
			Tube(Hang(from, to, sag, sag < 0.01f ? 1 : Sides(steps)), radius, Fine ? 6 : 3);
		}

		/// <summary>A chain hanging from one point to another: links near by, a bar further off.</summary>
		public void Chain(Vector3 from, Vector3 to, float sag, float link = 0.12f)
		{
			if (Level > 1) return;
			Use(Surface.Metal);
			List<Vector3> path = Hang(from, to, sag, 16);
			if (!Fine)
			{
				Tube(path, link * 0.22f, 3);
				return;
			}
			float length = 0f;
			for (int i = 1; i < path.Count; i++) length += StructureMath.Length(path[i] - path[i - 1]);
			int links = Math.Max(1, (int)(length / (link * 0.72f)));
			for (int k = 0; k < links; k++)
			{
				float t = (k + 0.5f) / links * (path.Count - 1);
				int i = Math.Min(path.Count - 2, (int)t);
				Vector3 at = path[i] + (path[i + 1] - path[i]) * (t - i), along = StructureMath.Unit(path[i + 1] - path[i]);
				Vector3 side = Math.Abs(along.y) > 0.9f ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 1f, 0f);
				side = StructureMath.Unit(side - along * Vector3.Dot(side, along));
				if ((k & 1) == 1) side = Vector3.Cross(along, side);
				var loop = new List<Vector3>();
				for (int a = 0; a <= 6; a++)
				{
					double angle = Tau * a / 6;
					loop.Add(at + along * ((float)Math.Cos(angle) * link * 0.5f) + side * ((float)Math.Sin(angle) * link * 0.3f));
				}
				var outline = new[] { new Vector2(-1f, -1f) * (link * 0.08f), new Vector2(-1f, 1f) * (link * 0.08f), new Vector2(1f, 1f) * (link * 0.08f), new Vector2(1f, -1f) * (link * 0.08f) };
				Sweep(loop, outline, Vector3.Cross(along, side), null, false, 95f);
			}
		}

		// ── What no hand made ──

		/// <summary>A ball or an egg.</summary>
		public void Ball(Vector3 centre, Vector3 radii, int sides = 12)
		{
			sides = Sides(sides);
			int rows = Math.Max(3, sides / 2);
			var net = new Vector3[sides + 1, rows + 1];
			for (int i = 0; i <= sides; i++)
			{
				double a = Tau * i / sides;
				for (int j = 0; j <= rows; j++)
				{
					double b = Math.PI * j / rows - Math.PI * 0.5;
					net[i, j] = centre + new Vector3((float)(Math.Sin(a) * Math.Cos(b)) * radii.x, (float)Math.Sin(b) * radii.y, (float)(Math.Cos(a) * Math.Cos(b)) * radii.z);
				}
			}
			Net(net, 80f, true);
		}

		/// <summary>
		/// A boulder or a lump: a ball knocked out of shape, with flat faces where it is <paramref name="rough"/>. Its underside
		/// is cut off level at <paramref name="floor"/>.
		/// </summary>
		public void Boulder(Vector3 centre, Vector3 radii, float rough = 0.35f, int detail = 6, float floor = float.NegativeInfinity)
		{
			detail = Math.Max(2, Level == 0 ? detail : Level == 1 ? detail * 2 / 3 : 2);
			int seed = random.Range(100000);
			Vector3 Shape(Vector3 d)
			{
				float n = Noise(d * 1.4f + new Vector3(7.3f, 1.1f, 3.7f), seed) * 0.62f + Noise(d * 3.1f + new Vector3(1.9f, 8.2f, 5.5f), seed + 1) * 0.38f;
				Vector3 p = centre + Vector3.Scale(d, radii) * (1f + rough * (n * 2f - 1.1f));
				if (p.y < floor) p.y = floor;
				return p;
			}
			for (int face = 0; face < 6; face++)
			{
				var net = new Vector3[detail + 1, detail + 1];
				int axis = face / 2;
				float sign = (face & 1) == 0 ? 1f : -1f;
				for (int i = 0; i <= detail; i++)
				{
					for (int j = 0; j <= detail; j++)
					{
						float a = (float)Math.Tan((i / (float)detail - 0.5f) * Math.PI * 0.5), b = (float)Math.Tan((j / (float)detail - 0.5f) * Math.PI * 0.5) * sign;
						Vector3 d = axis == 0 ? new Vector3(sign, a, b) : axis == 1 ? new Vector3(b, sign, a) : new Vector3(a, b, sign);
						net[i, j] = Shape(StructureMath.Unit(d));
					}
				}
				Net(net, 32f);
			}
		}

		/// <summary>A cushion of moss, snow or ash lying on something level: soft, uneven, open below.</summary>
		public void Drift(float x0, float z0, float x1, float z1, float y, float depth, int cells = 6)
		{
			int nx = Math.Max(2, Level == 0 ? cells : cells / 2), nz = Math.Max(2, Level == 0 ? cells : cells / 2);
			int seed = random.Range(100000);
			var net = new Vector3[nx + 1, nz + 1];
			for (int i = 0; i <= nx; i++)
			{
				for (int j = 0; j <= nz; j++)
				{
					float u = i / (float)nx, v = j / (float)nz;
					float swell = Math.Min(1f, 4.5f * Math.Min(Math.Min(u, 1f - u), Math.Min(v, 1f - v)));
					swell = (float)Math.Sqrt(swell);
					float x = x0 + (x1 - x0) * u, z = z0 + (z1 - z0) * v;
					float edge = Noise(new Vector3(x * 2.2f, z * 2.2f, 0.5f), seed) - 0.5f;
					bool rim = i == 0 || j == 0 || i == nx || j == nz;
					net[i, j] = new Vector3(x + (rim ? edge * 0.12f : 0f), y + depth * swell * (0.65f + 0.6f * Noise(new Vector3(x * 1.3f, 0.5f, z * 1.3f), seed + 1)), z + (rim ? edge * 0.12f : 0f));
				}
			}
			// Cross(x, z) points down: walk z the other way.
			var up = new Vector3[nx + 1, nz + 1];
			for (int i = 0; i <= nx; i++)
			{
				for (int j = 0; j <= nz; j++) up[i, j] = net[i, nz - j];
			}
			Net(up, 80f);
		}
	}
}
