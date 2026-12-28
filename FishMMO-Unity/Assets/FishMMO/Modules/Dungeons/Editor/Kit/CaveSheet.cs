#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// A face of rock, modelled finely as a sheet of points and then thinned to as few triangles as it is worth, where they
	/// show least. Its outline never moves, so whatever is done inside it the sheet still meets its neighbours.
	/// </summary>
	/// <remarks>
	/// Thinned by drawing edges together, the one that changes the shape least first. An outline keeps the points it is told
	/// to; the points between them have to lie on the straight line, and always go.
	/// </remarks>
	internal sealed class CaveSheet
	{
		private const byte Free = 0, Loose = 1, Fixed = 2;

		private readonly Vector3[] at, light;
		/// <summary>Where a point lies on the sheet laid flat: no triangle may turn over on it, so the sheet never folds.</summary>
		private readonly Vector2[] flat, paint;
		private readonly byte[] hold;
		private readonly bool[] outline;
		private readonly int wide;
		private readonly Quadric[] error;
		private readonly List<Vector3Int> faces = new List<Vector3Int>();
		private readonly List<int>[] round;
		private readonly int[] age;
		private readonly List<Pull> heap = new List<Pull>();
		private int alive;
		private bool steep;
		/// <summary>Which way round the triangles run on the flat sheet, 1 or -1.</summary>
		private readonly float hand = 1f;

		/// <param name="point">A point of the grid, in the frame it will be put up in.</param>
		/// <param name="paint">Its metres. Inside the outline they are only a start: they are spread evenly over the relief.</param>
		/// <param name="keep">Whether a point of the outline stays; its four corners always do.</param>
		/// <param name="light">The normal of a point of the outline where a neighbour has to agree on it, or zero.</param>
		/// <param name="worth">How much a place matters when triangles are thinned out, 1 where it is left out: more keeps it truer, and an endless one keeps the point itself.</param>
		/// <param name="lie">Where a point lies on the sheet laid flat, in steps of the grid, where the grid itself is bent: no triangle ever turns over there.</param>
		public CaveSheet(int nu, int nv, Func<int, int, Vector3> point, Func<int, int, Vector2> paint, Func<int, int, bool> keep, Func<int, int, Vector3> light = null, Func<int, int, float> worth = null, Func<int, int, Vector2> lie = null)
		{
			int count = (nu + 1) * (nv + 1);
			at = new Vector3[count];
			flat = new Vector2[count];
			this.paint = new Vector2[count];
			this.light = new Vector3[count];
			hold = new byte[count];
			outline = new bool[count];
			wide = nu + 1;
			error = new Quadric[count];
			round = new List<int>[count];
			age = new int[count];
			for (int j = 0; j <= nv; j++)
			{
				for (int i = 0; i <= nu; i++)
				{
					int k = j * (nu + 1) + i;
					bool rim = i == 0 || j == 0 || i == nu || j == nv, corner = (i == 0 || i == nu) && (j == 0 || j == nv);
					at[k] = point(i, j);
					outline[k] = rim;
					flat[k] = lie != null ? lie(i, j) : new Vector2(i, j);
					this.paint[k] = paint(i, j);
					this.light[k] = rim && light != null ? light(i, j) : Vector3.zero;
					hold[k] = !rim ? Free : corner || keep(i, j) ? Fixed : Loose;
					round[k] = new List<int>(6);
				}
			}
			for (int j = 0; j < nv; j++)
			{
				for (int i = 0; i < nu; i++)
				{
					int a = j * (nu + 1) + i, b = a + 1, c = b + nu + 1, d = a + nu + 1;
					if ((at[a] - at[c]).sqrMagnitude <= (at[b] - at[d]).sqrMagnitude)
					{
						Add(a, b, c);
						Add(a, c, d);
					}
					else
					{
						Add(a, b, d);
						Add(b, c, d);
					}
				}
			}
			for (int k = 0; k < count && worth != null; k++)
			{
				float w = worth(k % (nu + 1), k / (nu + 1));
				if (float.IsPositiveInfinity(w))
				{
					hold[k] = Fixed;
				}
				else
				{
					error[k].Times(w);
				}
			}
			alive = faces.Count;
			Vector2 p = flat[faces[0].y] - flat[faces[0].x], q = flat[faces[0].z] - flat[faces[0].x];
			hand = p.x * q.y - p.y * q.x < 0f ? -1f : 1f;
		}

		/// <summary>
		/// For the parts of the outline that no neighbour's paint has to meet, as they lie under the floor or over the roof: their
		/// paint begins as many metres away as they really are, or the rock's foot would be nothing but streaks.
		/// </summary>
		public CaveSheet Loosen(Func<int, int, bool> own)
		{
			int last = at.Length - wide;
			for (int i = 1; i < wide - 1; i++)
			{
				foreach ((int rim, int next) in new[] { (i, i + wide), (last + i, last + i - wide) })
				{
					if (own(i, rim / wide))
					{
						paint[rim] = paint[next] + (paint[rim] - paint[next]).normalized * (at[rim] - at[next]).magnitude;
					}
				}
			}
			return this;
		}

		private void Add(int a, int b, int c)
		{
			int f = faces.Count;
			faces.Add(new Vector3Int(a, b, c));
			round[a].Add(f);
			round[b].Add(f);
			round[c].Add(f);
			Vector3 n = Vector3.Cross(at[b] - at[a], at[c] - at[a]);
			float area = n.magnitude;
			if (area < 1e-9f)
			{
				return;
			}
			n /= area;
			for (int k = 0; k < 3; k++)
			{
				int v = k == 0 ? a : k == 1 ? b : c;
				error[v].Plane(n, -Vector3.Dot(n, at[v]), area);
				// A little of its own place as well, so flat stretches keep an even net.
				error[v].Point(at[v], area * 0.004f);
			}
		}

		// ── Thinning ──────────────────────────────────────────────────

		/// <summary>An edge that may be drawn together, as its ends were when it was offered.</summary>
		private struct Pull
		{
			public float Cost;
			public int A, B, AgeA, AgeB;
		}

		private void Push(in Pull p)
		{
			heap.Add(p);
			int i = heap.Count - 1;
			while (i > 0 && heap[(i - 1) / 2].Cost > p.Cost)
			{
				heap[i] = heap[(i - 1) / 2];
				i = (i - 1) / 2;
			}
			heap[i] = p;
		}

		private Pull Pop()
		{
			Pull top = heap[0], moved = heap[heap.Count - 1];
			heap.RemoveAt(heap.Count - 1);
			int count = heap.Count;
			for (int i = 0; count > 0;)
			{
				int next = i * 2 + 1;
				next += next + 1 < count && heap[next + 1].Cost < heap[next].Cost ? 1 : 0;
				if (next >= count || heap[next].Cost >= moved.Cost)
				{
					heap[i] = moved;
					break;
				}
				heap[i] = heap[next];
				i = next;
			}
			return top;
		}

		/// <summary>Draws edges together until no more than so many triangles are left, or none can go; a <paramref name="rough"/> sheet may even fold a little to get there.</summary>
		public CaveSheet Thin(int triangles, bool rough = false)
		{
			// An edge that could not go for the triangle it would have left may go once others have: they are offered again.
			// When none can go any more they may leave steeper triangles than one would wish, which is still better than too many.
			for (int before = int.MaxValue; alive > triangles && (alive < before || rough && !steep);)
			{
				steep = alive >= before;
				before = alive;
				for (int v = 0; v < at.Length; v++)
				{
					if (round[v] != null)
					{
						Offer(v, true);
					}
				}
				while (heap.Count > 0)
				{
					Pull p = Pop();
					// What only straightens the outline goes whatever the count.
					if ((alive > triangles || hold[p.A] == Loose || hold[p.B] == Loose) && age[p.A] == p.AgeA && age[p.B] == p.AgeB && round[p.A] != null && round[p.B] != null)
					{
						Draw(p.A, p.B);
					}
				}
			}
			return this;
		}

		private HashSet<int> Beside(int v)
		{
			var beside = new HashSet<int>();
			foreach (int f in round[v])
			{
				Vector3Int t = faces[f];
				beside.Add(t.x);
				beside.Add(t.y);
				beside.Add(t.z);
			}
			beside.Remove(v);
			return beside;
		}

		private void Offer(int v, bool once)
		{
			foreach (int w in Beside(v))
			{
				if (once && w < v || hold[v] == Fixed && hold[w] == Fixed)
				{
					continue;
				}
				bool rim = hold[v] == Loose || hold[w] == Loose;
				if (!rim || hold[v] != Free && hold[w] != Free && Shared(v, w).Count == 1)
				{
					Push(new Pull { A = v, B = w, AgeA = age[v], AgeB = age[w], Cost = rim ? -1f : Best(v, w, out _, out _, out _) });
				}
			}
		}

		/// <summary>The triangles two points both belong to: one on the outline, two inside it.</summary>
		private List<int> Shared(int a, int b)
		{
			return round[a].FindAll(f => faces[f].x == b || faces[f].y == b || faces[f].z == b);
		}

		private float Best(int a, int b, out Vector3 to, out Vector2 lie, out Vector2 dye)
		{
			Quadric q = error[a];
			q.Add(error[b]);
			if (hold[a] != Free || hold[b] != Free)
			{
				int held = hold[a] != Free ? a : b;
				to = at[held];
				lie = flat[held];
				dye = paint[held];
				return q.At(to);
			}
			float best = float.PositiveInfinity;
			to = default;
			lie = dye = default;
			for (int k = 0; k < 3; k++)
			{
				Vector3 p = Vector3.Lerp(at[a], at[b], k * 0.5f);
				float e = q.At(p);
				if (e < best)
				{
					best = e;
					to = p;
					lie = Vector2.Lerp(flat[a], flat[b], k * 0.5f);
					dye = Vector2.Lerp(paint[a], paint[b], k * 0.5f);
				}
			}
			return best;
		}

		private void Draw(int a, int b)
		{
			bool rim = hold[a] == Loose || hold[b] == Loose;
			// The one that is held stays, and with it its paint and light.
			int gone = rim ? hold[a] == Loose ? a : b : hold[a] != Free ? b : a, stays = gone == a ? b : a;
			Vector3 to = at[stays];
			Vector2 lie = flat[stays], dye = paint[stays];
			if (!rim)
			{
				Best(a, b, out to, out lie, out dye);
			}
			List<int> shared = Shared(gone, stays);
			HashSet<int> near = Beside(gone);
			near.IntersectWith(Beside(stays));
			if (near.Count != shared.Count || Turns(gone, stays, to, lie, !rim) || !rim && Turns(stays, gone, to, lie, true))
			{
				return;
			}
			foreach (int f in shared)
			{
				Vector3Int t = faces[f];
				round[t.x].Remove(f);
				round[t.y].Remove(f);
				round[t.z].Remove(f);
				faces[f] = new Vector3Int(-1, -1, -1);
				alive--;
			}
			foreach (int f in round[gone])
			{
				Vector3Int t = faces[f];
				faces[f] = new Vector3Int(t.x == gone ? stays : t.x, t.y == gone ? stays : t.y, t.z == gone ? stays : t.z);
				round[stays].Add(f);
			}
			round[gone] = null;
			at[stays] = to;
			flat[stays] = lie;
			paint[stays] = dye;
			error[stays].Add(error[gone]);
			age[stays]++;
			Offer(stays, false);
			foreach (int w in Beside(stays))
			{
				if (hold[w] != Fixed)
				{
					age[w]++;
					Offer(w, false);
				}
			}
		}

		/// <summary>Whether a triangle round a point would turn over, or become a splinter, were the point moved.</summary>
		private bool Turns(int v, int but, Vector3 to, Vector2 lie, bool splinters)
		{
			foreach (int f in round[v])
			{
				Vector3Int t = faces[f];
				if (t.x == but || t.y == but || t.z == but)
				{
					continue;
				}
				int p = t.x == v ? t.y : t.y == v ? t.z : t.x, q = t.x == v ? t.z : t.y == v ? t.x : t.y;
				Vector2 u = flat[p] - lie, w = flat[q] - lie;
				if ((u.x * w.y - u.y * w.x) * hand < 0.02f)
				{
					return true;
				}
				if (!splinters)
				{
					continue;
				}
				Vector3 before = Vector3.Cross(at[p] - at[v], at[q] - at[v]), after = Vector3.Cross(at[p] - to, at[q] - to);
				float longest = Mathf.Max((at[p] - to).sqrMagnitude, Mathf.Max((at[q] - to).sqrMagnitude, (at[p] - at[q]).sqrMagnitude));
				if (after.magnitude < longest * (steep ? 0.02f : 0.06f) || Vector3.Dot(before, after) < (steep ? -0.2f : 0.2f) * before.magnitude * after.magnitude)
				{
					return true;
				}
			}
			return false;
		}

		// ── Putting it up ─────────────────────────────────────────────

		public int Triangles => alive;

		/// <summary>
		/// Spreads the metres of the paint evenly over the relief: a ledge gets its share of the texture instead of a streak.
		/// The outline's stay, as the neighbours count on them.
		/// </summary>
		private void Spread()
		{
			// Each point goes to the mean of those round it, weighed by their angles: what is even already stays as it is,
			// whatever the triangles look like.
			var near = new List<(int To, float Pull)>[at.Length];
			foreach (Vector3Int t in faces)
			{
				for (int k = 0; k < 3 && t.x >= 0; k++)
				{
					int v = t[k], p = t[(k + 1) % 3], q = t[(k + 2) % 3];
					Vector3 u = at[p] - at[v], w = at[q] - at[v];
					float a = Mathf.Max(1e-4f, u.magnitude), b = Mathf.Max(1e-4f, w.magnitude), half = Vector3.Cross(u, w).magnitude / Mathf.Max(1e-6f, a * b + Vector3.Dot(u, w));
					half = Mathf.Min(half, 20f);
					near[v] ??= new List<(int, float)>();
					near[v].Add((p, half / a));
					near[v].Add((q, half / b));
				}
			}
			for (int pass = 0; pass < 80; pass++)
			{
				for (int v = 0; v < near.Length; v++)
				{
					if (outline[v] || near[v] == null)
					{
						continue;
					}
					Vector2 sum = Vector2.zero;
					float weight = 0f;
					foreach ((int to, float pull) in near[v])
					{
						sum += paint[to] * pull;
						weight += pull;
					}
					paint[v] = sum / weight;
				}
			}
		}

		/// <param name="crease">Degrees between two faces past which the edge between them stays sharp.</param>
		/// <param name="other">Triangles, by where their middle lies on the grid, that are painted <paramref name="shift"/> metres away: the paint jumps there, and the rock has an edge.</param>
		/// <param name="looks">Which way the face at a place looks, for a sheet that bends round something and has no one side to be seen from.</param>
		public void Put(Mason m, DungeonSurface surface, Vector3 toward, float crease = 40f, bool spread = true, Func<Vector2, bool> other = null, Vector2 shift = default, Func<Vector3, Vector3> looks = null)
		{
			if (spread)
			{
				Spread();
			}
			List<Vector3Int> left = faces.FindAll(t => t.x >= 0);
			float right = 0f;
			foreach (Vector3Int t in left)
			{
				right += Vector3.Dot(Vector3.Cross(at[t.y] - at[t.x], at[t.z] - at[t.x]), looks != null ? looks((at[t.x] + at[t.y] + at[t.z]) / 3f) : toward);
			}
			if (right < 0f)
			{
				left = left.ConvertAll(t => new Vector3Int(t.x, t.z, t.y));
			}
			Vector3[] points = Array.ConvertAll(at, m.At);
			DungeonMeshPart part = m.Piece.Part(surface);
			int first = part.Positions.Count, from = part.Triangles.Count;
			if (other == null)
			{
				m.Skin(surface, points, left, v => paint[v], Vector3.zero, v => light[v], crease);
			}
			else
			{
				bool There(Vector3Int t) => other((flat[t.x] + flat[t.y] + flat[t.z]) / 3f);
				m.Skin(surface, points, left.FindAll(t => !There(t)), v => paint[v], Vector3.zero, v => light[v], crease);
				m.Skin(surface, points, left.FindAll(There), v => paint[v] + shift, Vector3.zero, v => light[v], crease);
			}
			Comb(part, first, from);
		}

		/// <summary>Lays the grain of the light along the paint, however the sheet bends.</summary>
		private static void Comb(DungeonMeshPart part, int first, int from)
		{
			var along = new Vector3[part.Positions.Count - first];
			var over = new Vector3[along.Length];
			for (int i = from; i < part.Triangles.Count; i += 3)
			{
				int a = part.Triangles[i], b = part.Triangles[i + 1], c = part.Triangles[i + 2];
				Vector3 e = part.Positions[b] - part.Positions[a], f = part.Positions[c] - part.Positions[a];
				Vector2 u = part.Uv[b] - part.Uv[a], w = part.Uv[c] - part.Uv[a];
				float turn = u.x * w.y - u.y * w.x;
				if (Mathf.Abs(turn) < 1e-9f)
				{
					continue;
				}
				Vector3 x = (e * w.y - f * u.y) * Mathf.Sign(turn), y = (f * u.x - e * w.x) * Mathf.Sign(turn);
				for (int k = 0; k < 3; k++)
				{
					int v = part.Triangles[i + k] - first;
					along[v] += x;
					over[v] += y;
				}
			}
			for (int v = 0; v < along.Length; v++)
			{
				Vector3 n = part.Normals[first + v], x = along[v] - n * Vector3.Dot(n, along[v]);
				if (x.sqrMagnitude > 1e-12f)
				{
					x = x.normalized;
					part.Tangents[first + v] = new Vector4(x.x, x.y, x.z, Vector3.Dot(Vector3.Cross(n, x), over[v]) < 0f ? -1f : 1f);
				}
			}
		}

		/// <summary>The sum of squared distances from planes and points.</summary>
		private struct Quadric
		{
			private double xx, xy, xz, x, yy, yz, y, zz, z, c;

			public void Plane(Vector3 n, double d, double w)
			{
				double a = n.x, b = n.y, e = n.z;
				xx += w * a * a;
				xy += w * a * b;
				xz += w * a * e;
				x += w * a * d;
				yy += w * b * b;
				yz += w * b * e;
				y += w * b * d;
				zz += w * e * e;
				z += w * e * d;
				c += w * d * d;
			}

			public void Point(Vector3 p, double w)
			{
				xx += w;
				yy += w;
				zz += w;
				x -= w * p.x;
				y -= w * p.y;
				z -= w * p.z;
				c += w * ((double)p.x * p.x + (double)p.y * p.y + (double)p.z * p.z);
			}

			public void Times(double w)
			{
				xx *= w;
				xy *= w;
				xz *= w;
				x *= w;
				yy *= w;
				yz *= w;
				y *= w;
				zz *= w;
				z *= w;
				c *= w;
			}

			public void Add(in Quadric q)
			{
				xx += q.xx;
				xy += q.xy;
				xz += q.xz;
				x += q.x;
				yy += q.yy;
				yz += q.yz;
				y += q.y;
				zz += q.zz;
				z += q.z;
				c += q.c;
			}

			public float At(Vector3 p)
			{
				double a = p.x, b = p.y, e = p.z;
				return (float)(a * a * xx + b * b * yy + e * e * zz + 2.0 * (a * b * xy + a * e * xz + b * e * yz + a * x + b * y + e * z) + c);
			}
		}
	}
}
#endif
