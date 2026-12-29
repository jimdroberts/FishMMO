#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Takes out of the light version of a piece what nobody sees from as far away as it is drawn: edges fall together as long
	/// as every point there was stays within a few centimetres of what is left and nothing new stands farther off than that,
	/// and what is as thin as a finger goes. Open edges stay where they are, so no crack opens where two pieces meet.
	/// </summary>
	public static class KitThin
	{
		/// <summary>How far a point may end up from the face it was on, in metres: a pixel or two from where the light version begins.</summary>
		private const float Off = 0.03f;
		/// <summary>The same on open edges, where pieces meet.</summary>
		private const float OffSeam = 0.001f;
		/// <summary>How far apart a new face is looked at, in metres.</summary>
		private const float Look = 0.2f;

		private sealed class Work
		{
			public Vector3[] At;
			public bool[] Seam;
			/// <summary>By threes: the place of each corner, and what is painted there.</summary>
			public int[] Place;
			public Paint[] Painted;
			public DungeonMeshPart[] Of;
			public bool[] Gone;
			public List<int>[] Round;
			/// <summary>What was there and is now a part of this place.</summary>
			public List<int>[] Was;
			/// <summary>The faces as they were: the corners of each, and which there were round each place.</summary>
			public int[] OldPlace;
			public int[][] OldRound;
			public int[] Stamp;
		}

		private struct Paint
		{
			public Vector3 Normal;
			public Vector4 Tangent;
			public Vector2 Uv;
		}

		private struct Edge
		{
			public float Cost;
			public int From, To, StampFrom, StampTo;
		}

		/// <summary>Thins a welded piece.</summary>
		public static void Thin(KitPiece piece)
		{
			Work w = Read(piece);
			if (w == null)
			{
				return;
			}
			Drop(w);
			Fall(w);
			Write(piece, w);
		}

		private static Work Read(KitPiece piece)
		{
			var w = new Work();
			var places = new Dictionary<(int, int, int), int>();
			var at = new List<Vector3>();
			var place = new List<int>();
			var painted = new List<Paint>();
			var of = new List<DungeonMeshPart>();
			foreach (DungeonMeshPart part in piece.Parts)
			{
				for (int i = 0; i + 2 < part.Triangles.Count; i += 3)
				{
					var three = new int[3];
					for (int k = 0; k < 3; k++)
					{
						Vector3 p = part.Positions[part.Triangles[i + k]];
						var key = (Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));
						if (!places.TryGetValue(key, out three[k]))
						{
							places.Add(key, three[k] = at.Count);
							at.Add(p);
						}
					}
					if (three[0] == three[1] || three[1] == three[2] || three[2] == three[0])
					{
						continue;
					}
					for (int k = 0; k < 3; k++)
					{
						int v = part.Triangles[i + k];
						place.Add(three[k]);
						painted.Add(new Paint { Normal = part.Normals[v], Tangent = part.Tangents[v], Uv = part.Uv[v] });
					}
					of.Add(part);
				}
			}
			if (of.Count < 12)
			{
				return null;
			}
			w.At = at.ToArray();
			w.Place = place.ToArray();
			w.Painted = painted.ToArray();
			w.Of = of.ToArray();
			w.Gone = new bool[of.Count];
			w.Seam = new bool[at.Count];
			w.Stamp = new int[at.Count];
			w.Round = new List<int>[at.Count];
			w.Was = new List<int>[at.Count];
			for (int i = 0; i < at.Count; i++)
			{
				w.Round[i] = new List<int>(6);
				w.Was[i] = new List<int> { i };
			}
			for (int i = 0; i < w.Place.Length; i++)
			{
				w.Round[w.Place[i]].Add(i / 3);
			}
			return w;
		}

		/// <summary>Leaves out the loose parts that are too small or too thin to see, and finds the open edges other pieces join on.</summary>
		private static void Drop(Work w)
		{
			var body = new int[w.At.Length];
			for (int i = 0; i < body.Length; i++)
			{
				body[i] = -1;
			}
			var line = new Stack<int>();
			var low = new List<Vector3>();
			var high = new List<Vector3>();
			for (int s = 0; s < body.Length; s++)
			{
				if (body[s] >= 0)
				{
					continue;
				}
				int number = low.Count;
				Vector3 a = w.At[s], b = a;
				body[s] = number;
				line.Push(s);
				while (line.Count > 0)
				{
					int v = line.Pop();
					a = Vector3.Min(a, w.At[v]);
					b = Vector3.Max(b, w.At[v]);
					foreach (int f in w.Round[v])
					{
						for (int k = 0; k < 3; k++)
						{
							int o = w.Place[f * 3 + k];
							if (body[o] < 0)
							{
								body[o] = number;
								line.Push(o);
							}
						}
					}
				}
				low.Add(a);
				high.Add(b);
			}
			var out_ = new bool[low.Count];
			for (int i = 0; i < out_.Length; i++)
			{
				Vector3 size = high[i] - low[i];
				float most = Mathf.Max(size.x, Mathf.Max(size.y, size.z)), least = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
				out_[i] = most < 0.22f || size.x + size.y + size.z - most - least < 0.06f;
			}
			if (Array.TrueForAll(out_, o => o))
			{
				// Nothing else to it: then it is what one has to see.
				Array.Clear(out_, 0, out_.Length);
			}
			var sides = new Dictionary<(int, int), int>();
			for (int f = 0; f < w.Of.Length; f++)
			{
				if (out_[body[w.Place[f * 3]]])
				{
					Remove(w, f);
					continue;
				}
				for (int k = 0; k < 3; k++)
				{
					int a = w.Place[f * 3 + k], b = w.Place[f * 3 + (k + 1) % 3];
					var key = a < b ? (a, b) : (b, a);
					sides.TryGetValue(key, out int n);
					sides[key] = n + 1;
				}
			}
			foreach (KeyValuePair<(int A, int B), int> side in sides)
			{
				if (side.Value != 2)
				{
					w.Seam[side.Key.A] = w.Seam[side.Key.B] = true;
				}
			}
			w.OldPlace = (int[])w.Place.Clone();
			w.OldRound = Array.ConvertAll(w.Round, round => round.ToArray());
		}

		private static void Remove(Work w, int face)
		{
			w.Gone[face] = true;
			for (int k = 0; k < 3; k++)
			{
				w.Round[w.Place[face * 3 + k]].Remove(face);
			}
		}

		// ── Edges that fall together ──────────────────────────────────

		private static void Fall(Work w)
		{
			var heap = new List<Edge>();
			void Push(Edge e)
			{
				heap.Add(e);
				int i = heap.Count - 1;
				while (i > 0 && heap[(i - 1) / 2].Cost > heap[i].Cost)
				{
					(heap[(i - 1) / 2], heap[i]) = (heap[i], heap[(i - 1) / 2]);
					i = (i - 1) / 2;
				}
			}
			Edge Pop()
			{
				Edge top = heap[0];
				heap[0] = heap[heap.Count - 1];
				heap.RemoveAt(heap.Count - 1);
				for (int i = 0; ;)
				{
					int l = i * 2 + 1, m = i;
					m = l < heap.Count && heap[l].Cost < heap[m].Cost ? l : m;
					m = l + 1 < heap.Count && heap[l + 1].Cost < heap[m].Cost ? l + 1 : m;
					if (m == i)
					{
						return top;
					}
					(heap[m], heap[i]) = (heap[i], heap[m]);
					i = m;
				}
			}
			var near = new List<int>();
			void All(int from, bool back)
			{
				near.Clear();
				foreach (int f in w.Round[from])
				{
					for (int k = 0; k < 3; k++)
					{
						int o = w.Place[f * 3 + k];
						if (o != from && !near.Contains(o))
						{
							near.Add(o);
						}
					}
				}
				foreach (int o in near)
				{
					float cost = Bends(w, from) * (w.At[o] - w.At[from]).magnitude;
					Push(new Edge { Cost = cost, From = from, To = o, StampFrom = w.Stamp[from], StampTo = w.Stamp[o] });
					if (back)
					{
						Push(new Edge { Cost = Bends(w, o) * (w.At[o] - w.At[from]).magnitude, From = o, To = from, StampFrom = w.Stamp[o], StampTo = w.Stamp[from] });
					}
				}
			}
			for (int i = 0; i < w.At.Length; i++)
			{
				All(i, false);
			}
			while (heap.Count > 0)
			{
				Edge e = Pop();
				if (w.Stamp[e.From] != e.StampFrom || w.Stamp[e.To] != e.StampTo || !May(w, e.From, e.To))
				{
					continue;
				}
				Join(w, e.From, e.To);
				All(e.To, true);
			}
		}

		/// <summary>How far from flat it is round a place: the flattest go first.</summary>
		private static float Bends(Work w, int v)
		{
			Vector3 sum = Vector3.zero;
			float area = 0f;
			foreach (int f in w.Round[v])
			{
				Vector3 cross = Vector3.Cross(w.At[w.Place[f * 3 + 1]] - w.At[w.Place[f * 3]], w.At[w.Place[f * 3 + 2]] - w.At[w.Place[f * 3]]);
				sum += cross;
				area += cross.magnitude;
			}
			return area > 0f ? 1.02f - sum.magnitude / area : 1f;
		}

		/// <summary>Whether a place may fall on another: no face turns over, and nothing that was there ends up too far off.</summary>
		private static bool May(Work w, int from, int to)
		{
			if (w.Seam[from] && !Along(w, from, to))
			{
				return false;
			}
			Vector3 at = w.At[to];
			int stay = 0;
			foreach (int f in w.Round[from])
			{
				int a = w.Place[f * 3], b = w.Place[f * 3 + 1], c = w.Place[f * 3 + 2];
				if (a == to || b == to || c == to)
				{
					continue;
				}
				stay++;
				Vector3 before = Vector3.Cross(w.At[b] - w.At[a], w.At[c] - w.At[a]);
				Vector3 pa = a == from ? at : w.At[a], pb = b == from ? at : w.At[b], pc = c == from ? at : w.At[c], after = Vector3.Cross(pb - pa, pc - pa);
				float long_ = Mathf.Max((pb - pa).sqrMagnitude, Mathf.Max((pc - pb).sqrMagnitude, (pa - pc).sqrMagnitude));
				if (after.magnitude < long_ * 0.004f || Vector3.Dot(before, after) < before.magnitude * after.magnitude * 0.35f)
				{
					return false;
				}
				// Out of a sliver what is painted runs away.
				int own = a == from ? 0 : b == from ? 1 : 2;
				if ((Metres(w, f, own, at) - w.Painted[f * 3 + own].Uv).magnitude > (at - w.At[from]).magnitude * 1.5f + 0.01f)
				{
					return false;
				}
			}
			if (stay == 0)
			{
				return false;
			}
			foreach (int p in w.Was[from])
			{
				float off = w.Seam[p] ? OffSeam : Off, least = float.MaxValue;
				Vector3 was = w.At[p];
				foreach (int f in w.Round[from])
				{
					int a = w.Place[f * 3], b = w.Place[f * 3 + 1], c = w.Place[f * 3 + 2];
					if (a == to || b == to || c == to)
					{
						continue;
					}
					least = Mathf.Min(least, Apart(was, a == from ? at : w.At[a], b == from ? at : w.At[b], c == from ? at : w.At[c]));
					if (least <= off * off)
					{
						break;
					}
				}
				for (int i = 0; least > off * off && i < w.Round[to].Count; i++)
				{
					int f = w.Round[to][i];
					int a = w.Place[f * 3], b = w.Place[f * 3 + 1], c = w.Place[f * 3 + 2];
					if (a != from && b != from && c != from)
					{
						least = Mathf.Min(least, Apart(was, w.At[a], w.At[b], w.At[c]));
					}
				}
				if (least > off * off)
				{
					return false;
				}
			}
			return !Fills(w, from, to);
		}

		/// <summary>Whether a place on an open edge would go along it, where it runs straight: anything else pulls the edge away from what joins it.</summary>
		private static bool Along(Work w, int from, int to)
		{
			int other = -1;
			bool open = false;
			foreach (int f in w.Round[from])
			{
				for (int k = 0; k < 3; k++)
				{
					int o = w.Place[f * 3 + k], faces = 0;
					if (o == from)
					{
						continue;
					}
					foreach (int g in w.Round[from])
					{
						faces += w.Place[g * 3] == o || w.Place[g * 3 + 1] == o || w.Place[g * 3 + 2] == o ? 1 : 0;
					}
					if (faces == 2)
					{
						continue;
					}
					if (faces > 2 || o != to && other >= 0 && o != other)
					{
						return false;
					}
					open |= o == to;
					other = o == to ? other : o;
				}
			}
			return open && other >= 0 && Vector3.Cross(w.At[to] - w.At[from], w.At[other] - w.At[from]).magnitude <= OffSeam * (w.At[to] - w.At[other]).magnitude;
		}

		/// <summary>Whether a face would come to stand where there was nothing: across an arch, or over a hollow.</summary>
		private static bool Fills(Work w, int from, int to)
		{
			foreach (int f in w.Round[from])
			{
				int a = w.Place[f * 3], b = w.Place[f * 3 + 1], c = w.Place[f * 3 + 2];
				if (a == to || b == to || c == to)
				{
					continue;
				}
				a = a == from ? to : a;
				b = b == from ? to : b;
				c = c == from ? to : c;
				Vector3 pa = w.At[a], ab = w.At[b] - pa, ac = w.At[c] - pa, way = Vector3.Cross(ab, ac).normalized;
				int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(ab.magnitude, Mathf.Max(ac.magnitude, (ac - ab).magnitude)) / Look), 2, 12);
				for (int i = 0; i <= steps; i++)
				{
					for (int j = 0; i + j <= steps; j++)
					{
						Vector3 at = pa + ab * ((float)i / steps) + ac * ((float)j / steps);
						if (!Near(w, at, way, a, from) && !Near(w, at, way, b, from) && !Near(w, at, way, c, from))
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		/// <summary>Whether a point is on one of the faces that were round what a place now stands for.</summary>
		private static bool Near(Work w, Vector3 at, Vector3 way, int place, int from)
		{
			for (int pass = 0; pass < 2; pass++)
			{
				foreach (int was in w.Was[pass == 0 ? place : from])
				{
					foreach (int f in w.OldRound[was])
					{
						Vector3 a = w.At[w.OldPlace[f * 3]], b = w.At[w.OldPlace[f * 3 + 1]], c = w.At[w.OldPlace[f * 3 + 2]];
						if (Vector3.Dot(Vector3.Cross(b - a, c - a).normalized, way) > 0.3f && Apart(at, a, b, c) <= Off * Off)
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		private static void Join(Work w, int from, int to)
		{
			foreach (int f in w.Round[from].ToArray())
			{
				int own = w.Place[f * 3] == from ? 0 : w.Place[f * 3 + 1] == from ? 1 : 2;
				if (w.Place[f * 3] == to || w.Place[f * 3 + 1] == to || w.Place[f * 3 + 2] == to)
				{
					Remove(w, f);
					continue;
				}
				w.Painted[f * 3 + own].Uv = Metres(w, f, own, w.At[to]);
				// Lit as what stands there already, if that looks about the same way.
				Vector3 normal = w.Painted[f * 3 + own].Normal;
				float best = 0.7f;
				foreach (int g in w.Round[to])
				{
					int k = w.Place[g * 3] == to ? 0 : w.Place[g * 3 + 1] == to ? 1 : 2;
					float like = Vector3.Dot(w.Painted[g * 3 + k].Normal, w.Painted[f * 3 + own].Normal);
					if (w.Of[g] == w.Of[f] && like > best)
					{
						best = like;
						normal = w.Painted[g * 3 + k].Normal;
					}
				}
				w.Painted[f * 3 + own].Normal = normal;
				w.Place[f * 3 + own] = to;
				w.Round[to].Add(f);
			}
			w.Round[from].Clear();
			w.Was[to].AddRange(w.Was[from]);
			w.Was[from] = null;
			w.Stamp[from]++;
			w.Stamp[to]++;
		}

		/// <summary>The metres painted on a face go on as they ran when one of its corners goes somewhere else.</summary>
		private static Vector2 Metres(Work w, int f, int own, Vector3 to)
		{
			Vector3 a = w.At[w.Place[f * 3]], ab = w.At[w.Place[f * 3 + 1]] - a, ac = w.At[w.Place[f * 3 + 2]] - a, ap = to - a;
			float d00 = Vector3.Dot(ab, ab), d01 = Vector3.Dot(ab, ac), d11 = Vector3.Dot(ac, ac), d20 = Vector3.Dot(ap, ab), d21 = Vector3.Dot(ap, ac), under = d00 * d11 - d01 * d01;
			if (under <= 1e-12f)
			{
				return w.Painted[f * 3 + own].Uv;
			}
			float v = (d11 * d20 - d01 * d21) / under, u = (d00 * d21 - d01 * d20) / under;
			Vector2 ua = w.Painted[f * 3].Uv, ub = w.Painted[f * 3 + 1].Uv, uc = w.Painted[f * 3 + 2].Uv;
			return ua + (ub - ua) * v + (uc - ua) * u;
		}

		/// <summary>The square of how far a point is from a triangle.</summary>
		private static float Apart(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
		{
			Vector3 ab = b - a, ac = c - a, ap = p - a;
			float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
			if (d1 <= 0f && d2 <= 0f)
			{
				return ap.sqrMagnitude;
			}
			Vector3 bp = p - b;
			float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
			if (d3 >= 0f && d4 <= d3)
			{
				return bp.sqrMagnitude;
			}
			float vc = d1 * d4 - d3 * d2;
			if (vc <= 0f && d1 >= 0f && d3 <= 0f)
			{
				return (ap - ab * (d1 / (d1 - d3))).sqrMagnitude;
			}
			Vector3 cp = p - c;
			float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
			if (d6 >= 0f && d5 <= d6)
			{
				return cp.sqrMagnitude;
			}
			float vb = d5 * d2 - d1 * d6;
			if (vb <= 0f && d2 >= 0f && d6 <= 0f)
			{
				return (ap - ac * (d2 / (d2 - d6))).sqrMagnitude;
			}
			float va = d3 * d6 - d5 * d4;
			if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
			{
				return (bp - (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6))).sqrMagnitude;
			}
			float under = 1f / (va + vb + vc);
			return (ap - ab * (vb * under) - ac * (vc * under)).sqrMagnitude;
		}

		// ── Back into the piece ───────────────────────────────────────

		private static void Write(KitPiece piece, Work w)
		{
			var made = new Dictionary<DungeonMeshPart, Dictionary<int, List<int>>>();
			foreach (DungeonMeshPart part in piece.Parts)
			{
				part.Positions.Clear();
				part.Normals.Clear();
				part.Tangents.Clear();
				part.Uv.Clear();
				part.Light.Clear();
				part.LightFrom.Clear();
				part.Triangles.Clear();
				made.Add(part, new Dictionary<int, List<int>>());
			}
			for (int f = 0; f < w.Of.Length; f++)
			{
				if (w.Gone[f])
				{
					continue;
				}
				DungeonMeshPart part = w.Of[f];
				for (int k = 0; k < 3; k++)
				{
					int place = w.Place[f * 3 + k];
					Paint paint = w.Painted[f * 3 + k];
					if (!made[part].TryGetValue(place, out List<int> there))
					{
						made[part].Add(place, there = new List<int>());
					}
					int at = there.FindIndex(i => Vector3.Dot(part.Normals[i], paint.Normal) > 0.99f && (part.Uv[i] - paint.Uv).sqrMagnitude < 4e-4f && part.Tangents[i].w == paint.Tangent.w);
					if (at < 0)
					{
						at = part.Positions.Count;
						there.Add(at);
						part.Positions.Add(w.At[place]);
						part.Normals.Add(paint.Normal);
						part.Tangents.Add(paint.Tangent);
						part.Uv.Add(paint.Uv);
						part.Light.Add(Color.black);
						part.LightFrom.Add(Vector3.zero);
					}
					else
					{
						at = there[at];
					}
					part.Triangles.Add(at);
				}
			}
			piece.Parts.RemoveAll(part => part.Triangles.Count == 0);
		}
	}
}
#endif
