#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Triangles in a grid of boxes, to look along lines through them: what the fit check sees with. Built once, then only
	/// read, so several threads may look at the same time.
	/// </summary>
	public sealed class KitRays
	{
		public struct Hit
		{
			/// <summary>Metres along the ray; infinite when nothing was met.</summary>
			public float Distance;
			/// <summary>What was given with the triangle.</summary>
			public int Tag;
			/// <summary>False when the triangle was met from behind, where nothing is drawn.</summary>
			public bool Front;
			public bool Any => Distance < float.PositiveInfinity;
		}

		private const float Box = 1.25f;
		private readonly List<Vector3> corners = new List<Vector3>();
		private readonly List<int> tags = new List<int>();
		private readonly Dictionary<long, List<int>> boxes = new Dictionary<long, List<int>>();
		private Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;

		public Vector3 Low => low;
		public Vector3 High => high;
		public int Count => tags.Count;

		private static long Key(int x, int y, int z) => (long)(x + 0x80000) << 42 | (long)(y + 0x80000) << 21 | (long)(z + 0x80000);
		private static int In(float v) => Mathf.FloorToInt(v / Box);

		public void Add(Vector3 a, Vector3 b, Vector3 c, int tag = 0)
		{
			int index = tags.Count;
			corners.Add(a);
			corners.Add(b);
			corners.Add(c);
			tags.Add(tag);
			Vector3 least = Vector3.Min(a, Vector3.Min(b, c)), most = Vector3.Max(a, Vector3.Max(b, c));
			low = Vector3.Min(low, least);
			high = Vector3.Max(high, most);
			// A face that lies in the plane between two boxes belongs to both.
			const float slack = 0.001f;
			for (int x = In(least.x - slack); x <= In(most.x + slack); x++)
			{
				for (int y = In(least.y - slack); y <= In(most.y + slack); y++)
				{
					for (int z = In(least.z - slack); z <= In(most.z + slack); z++)
					{
						long key = Key(x, y, z);
						if (!boxes.TryGetValue(key, out List<int> list))
						{
							boxes.Add(key, list = new List<int>());
						}
						list.Add(index);
					}
				}
			}
		}

		public void Add(IReadOnlyList<Vector3> positions, IReadOnlyList<int> triangles, int tag = 0)
		{
			for (int i = 0; i + 2 < triangles.Count; i += 3)
			{
				Add(positions[triangles[i]], positions[triangles[i + 1]], positions[triangles[i + 2]], tag);
			}
		}

		/// <summary>An upright box, seen from outside.</summary>
		public void AddBox(Vector3 a, Vector3 b, int tag = 0)
		{
			var box = new DungeonCollision();
			Vector3 P(int x, int y, int z) => new Vector3(x == 0 ? a.x : b.x, y == 0 ? a.y : b.y, z == 0 ? a.z : b.z);
			box.Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), Vector3.down);
			box.Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.up);
			box.Quad(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), Vector3.back);
			box.Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.forward);
			box.Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), Vector3.left);
			box.Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), Vector3.right);
			Add(box.Positions, box.Triangles, tag);
		}

		/// <summary>A piece's faces.</summary>
		public static KitRays Seen(KitPiece piece)
		{
			var rays = new KitRays();
			for (int i = 0; i < piece.Parts.Count; i++)
			{
				rays.Add(piece.Parts[i].Positions, piece.Parts[i].Triangles, (int)piece.Parts[i].Surface);
			}
			return rays;
		}

		/// <summary>What of a piece stops a body.</summary>
		public static KitRays Solid(KitPiece piece)
		{
			var rays = new KitRays();
			foreach ((Vector3 a, Vector3 b) in piece.Boxes)
			{
				rays.AddBox(a, b);
			}
			rays.Add(piece.Shell.Positions, piece.Shell.Triangles);
			return rays;
		}

		/// <summary>The first triangle along a ray of unit length direction; those met from behind only when <paramref name="backs"/>.</summary>
		public Hit Look(Vector3 from, Vector3 way, float far = 1000f, bool backs = false)
		{
			var best = new Hit { Distance = float.PositiveInfinity };
			if (tags.Count == 0)
			{
				return best;
			}
			// Only where the ray is inside the bounds.
			float start = 0f, end = far;
			for (int k = 0; k < 3; k++)
			{
				float a = low[k] - 0.01f, b = high[k] + 0.01f;
				if (Mathf.Abs(way[k]) < 1e-7f)
				{
					if (from[k] < a || from[k] > b)
					{
						return best;
					}
					continue;
				}
				float t0 = (a - from[k]) / way[k], t1 = (b - from[k]) / way[k];
				start = Mathf.Max(start, Mathf.Min(t0, t1));
				end = Mathf.Min(end, Mathf.Max(t0, t1));
			}
			if (start > end)
			{
				return best;
			}
			Vector3 p = from + way * start;
			int x = In(p.x), y = In(p.y), z = In(p.z);
			int sx = way.x < 0f ? -1 : 1, sy = way.y < 0f ? -1 : 1, sz = way.z < 0f ? -1 : 1;
			float Next(float at, float d, int cell) => Mathf.Abs(d) < 1e-7f ? float.PositiveInfinity : start + ((cell + (d < 0f ? 0 : 1)) * Box - at) / d;
			float nx = Next(p.x, way.x, x), ny = Next(p.y, way.y, y), nz = Next(p.z, way.z, z);
			float dx = Box / Mathf.Max(1e-7f, Mathf.Abs(way.x)), dy = Box / Mathf.Max(1e-7f, Mathf.Abs(way.y)), dz = Box / Mathf.Max(1e-7f, Mathf.Abs(way.z));
			while (true)
			{
				float leave = Mathf.Min(nx, Mathf.Min(ny, nz));
				if (boxes.TryGetValue(Key(x, y, z), out List<int> list))
				{
					foreach (int i in list)
					{
						Meet(i, from, way, far, backs, ref best);
					}
				}
				// What was met may lie in a later box: it only counts for sure once the ray is past it.
				if (best.Distance <= leave || leave >= end)
				{
					return best;
				}
				if (nx <= ny && nx <= nz)
				{
					x += sx;
					nx += dx;
				}
				else if (ny <= nz)
				{
					y += sy;
					ny += dy;
				}
				else
				{
					z += sz;
					nz += dz;
				}
			}
		}

		private void Meet(int i, Vector3 from, Vector3 way, float far, bool backs, ref Hit best)
		{
			Vector3 a = corners[i * 3], e1 = corners[i * 3 + 1] - a, e2 = corners[i * 3 + 2] - a, h = Vector3.Cross(way, e2);
			float d = Vector3.Dot(e1, h);
			// Seen from the side its corners run clockwise on, as the engine draws them.
			bool front = d > 0f;
			if (Mathf.Abs(d) < 1e-9f || !front && !backs)
			{
				return;
			}
			float f = 1f / d;
			Vector3 s = from - a, q = Vector3.Cross(s, e1);
			float u = f * Vector3.Dot(s, h), v = f * Vector3.Dot(way, q);
			// A hair over the edges, so a ray between two triangles that share one meets either.
			const float hair = 1e-4f;
			if (u < -hair || v < -hair || u + v > 1f + hair)
			{
				return;
			}
			float t = f * Vector3.Dot(e2, q);
			// Of two faces in the same place, as at the thin end of a ledge, the one turned this way is drawn: it is the one met,
			// whichever comes first in the list.
			const float same = 5e-4f;
			float nearer = best.Any && front != best.Front ? front ? best.Distance + same : best.Distance - same : best.Distance;
			if (t > 1e-5f && t < far && t < nearer)
			{
				best = new Hit { Distance = t, Tag = tags[i], Front = front };
			}
		}
	}
}
#endif
