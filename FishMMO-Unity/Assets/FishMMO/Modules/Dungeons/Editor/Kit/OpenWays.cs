#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The ways in through a cliff, and its corners.
	internal static partial class OpenCliffs
	{
		private const float W = DungeonMesher.HalfWall;
		/// <summary>The squares of the net a way in takes up: so far to either side of the middle, and so many rows.</summary>
		private const int HoleColumns = 3, HoleRows = 7;

		/// <summary>
		/// The points of an opening's line from its left foot over its head to its right foot, on the plane its reveal ends on:
		/// so many pieces up each jamb, and the arch's own.
		/// </summary>
		private static Vector2[] Line(float half, float spring, float rise, int jamb)
		{
			var line = new Vector2[jamb * 2 + KitShapes.ArchSides + 1];
			for (int i = 0; i < jamb; i++)
			{
				line[i] = new Vector2(-half, spring * i / jamb);
				line[line.Length - 1 - i] = new Vector2(half, spring * i / jamb);
			}
			for (int i = 0; i <= KitShapes.ArchSides; i++)
			{
				line[jamb + i] = KitShapes.Arch(i, half, spring, rise);
			}
			return line;
		}

		/// <summary>A way in: a mouth broken through the rock, or a door of dressed stone set in it. In a bank it is a storey high.</summary>
		private static KitPiece Mouth(bool far, KitShape shape, int variant, bool door, bool bank)
		{
			float half = door ? DungeonMesher.DoorHalfWidth : DungeonMesher.ArchHalfWidth, spring = door ? DungeonMesher.DoorSpring : DungeonMesher.ArchSpring, rise = door ? DungeonMesher.DoorRise : DungeonMesher.ArchRise;
			bool dressed = door || variant == 1;
			Mason m = Begin(far, bank ? door ? DungeonRole.OpenBankDoor : DungeonRole.OpenBankArch : door ? DungeonRole.OpenDoor : DungeonRole.OpenArch, shape, (bank ? "Bank " : "Cliff ") + (door ? "Door" : dressed ? "Portal" : "Mouth"));
			m.Piece.Flat = false;
			ulong seed = SeedOf(m.Piece.Name);
			var random = new DungeonRandom(seed);
			var relief = new OpenRelief(shape, 5 + variant, bank ? Storey : Storey * 2f, false, seed);
			int mid = OpenRelief.Columns / 2;
			// Round the hole the net lies even, so what is set in it meets it everywhere.
			for (int j = 1; j <= HoleRows + 1 && j < relief.Rows; j++)
			{
				for (int i = 1; i < OpenRelief.Columns; i++)
				{
					relief.At[i, j] = new Vector3(i * Step - Half, j * Step, -Mathf.Lerp(0.56f, -relief.At[i, j].z, j > HoleRows ? 0.7f : 0.25f));
				}
			}
			bool Open(int i, int j) => i >= mid - HoleColumns - (m.Far ? 1 : 0) && i < mid + HoleColumns && j < HoleRows;
			Lay(m, relief, shape, Open);
			Head(m, relief);
			List<Vector3> outer = Round(m, relief);
			int jamb = m.Far ? 2 : (outer.Count - 1 - KitShapes.ArchSides) / 2;
			Vector2[] line = Line(half, spring, rise, jamb);
			if (dressed)
			{
				Portal(m, line, jamb, half, spring, rise);
				for (int s = -1; s <= 1 && bank; s += 2)
				{
					// The feet of the frame, over a hole in the ground or a cliff's edge.
					m.Face(Trim, Vector3.down, Vector3.right, new Vector3(s * half, 0f, -0.76f), new Vector3(s * (half + 0.5f), 0f, -0.76f), new Vector3(s * (half + 0.5f), 0f, -W), new Vector3(s * half, 0f, -W));
				}
			}
			Throat(m, random, outer, line, shape, half, spring, rise, dressed);
			Drift(m, random, relief, Ground, 0.26f, 0.4f, 1.2f, x => Mathf.Abs(x) > half + 0.55f);
			float a = random.Range(-2.2f, -1.4f), b = random.Range(0.6f, 2.3f);
			Brow(m, random, relief, a, b, relief.Top, 0.3f, 0.5f, 1.2f);
			Crest(m, random, relief.Top, 2, 0.45f, 0.8f, shape == KitShape.Usual ? 1 : 0);
			// What hangs over a way in stays clear of it, and nothing stands in it.
			Shape(new Face { M = m, Random = random, Relief = relief, Shape = shape, Variant = 2, Room = 1.15f, Over = x => Mathf.Abs(x) < 2.05f ? 4.7f : 0f });
			Pierced(m, relief.Top, half, spring, rise);
			return m.Piece;
		}

		/// <summary>The solid of a cliff round a way in: nothing inside the opening's line.</summary>
		private static void Pierced(Mason m, float top, float half, float spring, float rise)
		{
			m.Solid(-Half, -half, 0f, top, -Stop, 0f);
			m.Solid(half, Half, 0f, top, -Stop, 0f);
			float x = half;
			foreach (float to in new[] { 0.9f, 0.72f, 0.45f, 0f })
			{
				float next = half * to, y = BuiltWalls.ArchHeight(next, half, spring, rise);
				if (next > 0f)
				{
					m.Solid(-x, -next, y, top, -Stop, 0f);
					m.Solid(next, x, y, top, -Stop, 0f);
				}
				else
				{
					m.Solid(-x, x, y, top, -Stop, 0f);
				}
				x = next;
			}
		}

		/// <summary>The net's own points round the hole, from its left foot over its head to its right foot.</summary>
		private static List<Vector3> Round(Mason m, OpenRelief relief)
		{
			int by = m.Far ? 2 : 1, mid = OpenRelief.Columns / 2, wide = HoleColumns + (m.Far ? 1 : 0), rows = HoleRows + (m.Far ? 1 : 0);
			var round = new List<Vector3>();
			for (int j = 0; j < rows; j += by)
			{
				round.Add(relief.At[mid - wide, j]);
			}
			for (int i = mid - wide; i <= mid + wide; i += by)
			{
				round.Add(relief.At[i, rows]);
			}
			for (int j = rows - by; j >= 0; j -= by)
			{
				round.Add(relief.At[mid + wide, j]);
			}
			return round;
		}

		/// <summary>Rock running in from the cliff's face to the line of the opening; behind a frame only up to where the frame hides it.</summary>
		private static void Throat(Mason m, DungeonRandom random, List<Vector3> outer, Vector2[] line, KitShape shape, float half, float spring, float rise, bool framed)
		{
			int n = line.Length, last = outer.Count - 1;
			var points = new List<Vector3>();
			for (int i = 0; i < n; i++)
			{
				points.Add(new Vector3(line[i].x, line[i].y, -W));
			}
			for (int i = 0; i < n; i++)
			{
				Vector2 p = line[i];
				var away = new Vector2(p.x / half, Mathf.Max(0f, p.y - spring) / rise * 0.8f);
				away = away.sqrMagnitude > 0.01f ? away.normalized : Vector2.up;
				float wide = framed ? 0.2f : random.Range(0.07f, 0.24f), deep = framed ? 0.6f : random.Range(0.6f, 0.82f);
				points.Add(new Vector3(p.x + away.x * wide, i == 0 || i == n - 1 ? 0f : p.y + away.y * wide, -deep));
			}
			points.AddRange(outer);
			var faces = new List<Vector3Int>();
			void Put(int a, int b, int c) => faces.Add(new Vector3Int(a, b, c));
			for (int i = 0; i + 1 < n && !framed; i++)
			{
				int a = i, b = a + 1, c = b + n, d = a + n;
				bool cut = (points[a] - points[c]).sqrMagnitude <= (points[b] - points[d]).sqrMagnitude;
				Put(a, b, cut ? c : d);
				Put(cut ? a : b, c, d);
			}
			// The two rings need not have as many points: whichever is behind goes on.
			for (int i = 0, k = 0; i < n - 1 || k < last;)
			{
				if (k >= last || i < n - 1 && (i + 1f) / (n - 1f) <= (k + 1f) / last)
				{
					Put(n + i, n + i + 1, n * 2 + k);
					i++;
				}
				else
				{
					Put(n + i, n * 2 + k + 1, n * 2 + k);
					k++;
				}
			}
			m.Skin(Wall, points, faces, k => new Vector2(points[k].x + (k < n ? Mathf.Sign(points[k].x) * -0.4f : 0f), points[k].y), Vector3.back, crease: Crease(shape));
		}

		/// <summary>A frame of dressed blocks before the hole, long and short.</summary>
		private static void Portal(Mason m, Vector2[] line, int jamb, float half, float spring, float rise)
		{
			const float face = 0.76f;
			int n = line.Length;
			float cut = m.Far ? 0f : 0.03f;
			for (int i = 0; i + 1 < n; i++)
			{
				Vector2 p = line[i], q = line[i + 1];
				bool side = i < jamb || i >= n - 1 - jamb;
				float hand = Mathf.Sign(p.x + q.x), wide = m.Far ? 0.54f : (i & 1) == 0 ? 0.64f : 0.5f, proud = face - (side || m.Far ? 0f : (i & 1) * 0.03f);
				Vector2 way = side ? new Vector2(hand, 0f) : new Vector2(p.x / half, (p.y - spring) / rise).normalized, on = side ? way : new Vector2(q.x / half, (q.y - spring) / rise).normalized;
				Vector2 r = q + on * wide, s = p + way * wide, middle = (p + q + r + s) * 0.25f;
				Vector3 along = side ? Vector3.up : new Vector3(q.x - p.x, q.y - p.y, 0f);
				Vector3 V(Vector2 v, float z) => new Vector3(v.x, v.y, -z);
				Vector2 In(Vector2 v) => Vector2.MoveTowards(v, middle, cut * 1.4f);
				// Its front; the part of the way in that is its own; and its outer sides back into the rock.
				m.Facet(Trim, Vector3.back, along, V(p, proud), V(q, proud), V(In(r), proud), V(In(s), proud));
				m.Facet(Trim, new Vector3(middle.x - (r + s).x * 0.5f, middle.y - (r + s).y * 0.5f, 0f), Vector3.forward, V(p, W), V(q, W), V(q, proud), V(p, proud));
				void Edge(Vector2 a, Vector2 b, Vector2 a1, Vector2 b1)
				{
					Vector2 o = (a + b) * 0.5f - middle;
					var away = new Vector3(o.x, o.y, 0f);
					m.Facet(Trim, away, Vector3.forward, V(a, 0.45f), V(b, 0.45f), V(b, proud - cut), V(a, proud - cut));
					if (cut > 0f)
					{
						m.Facet(Trim, away + Vector3.back * o.magnitude, V(b, 0f) - V(a, 0f), V(a, proud - cut), V(b, proud - cut), V(b1, proud), V(a1, proud));
					}
				}
				Edge(s, r, In(s), In(r));
				if (!m.Far)
				{
					Edge(s, p, In(s), p);
					Edge(q, r, q, In(r));
				}
			}
			if (!m.Far)
			{
				m.Block(Trim, new Vector3(-0.17f, spring + rise + 0.03f, -face - 0.09f), new Vector3(0.17f, spring + rise + 0.76f, -W), 0.035f, All & ~Mason.Faces.Back);
			}
		}

		// ── Corners ───────────────────────────────────────────────────

		/// <summary>
		/// A quarter of a crag standing out into open ground, or what fills the corner between two cliffs. Its two edges are the
		/// line the cliffs beside it end on.
		/// </summary>
		private static KitPiece Corner(bool far, KitShape shape, int variant, bool bank)
		{
			float top = bank ? Storey : Storey * 2f;
			Mason m = Begin(far, bank ? DungeonRole.OpenBankPost : DungeonRole.OpenPost, shape, (bank ? "Bank Corner " : "Cliff Corner ") + (variant == 0 ? "Round" : "Broken"));
			ulong seed = SeedOf(m.Piece.Name);
			var random = new DungeonRandom(seed);
			int salt = (int)(random.NextULong() & 0xFFFF), rows = Mathf.RoundToInt(top / Step), by = m.Far ? 2 : 1, n = m.Far ? 2 : 4, nv = rows / by;
			bool sharp = shape == KitShape.Usual || shape == KitShape.Salt || shape == KitShape.Metal || shape == KitShape.Crystal;
			Vector3 P(int i, int j)
			{
				float y = j * by * Step, d = RockProfile.Wall(y), t = i / (float)n * Mathf.PI * 0.5f;
				if (i == 0 || i == n)
				{
					return i == 0 ? new Vector3(0f, y, -d) : new Vector3(-d, y, 0f);
				}
				bool end = j == 0 || j == nv;
				float bed = RockProfile.Noise(j * by * 0.37f, 0.5f, salt) - 0.4f, own = RockProfile.Noise(t * 2.4f, y * (sharp ? 0.9f : 0.5f), salt + 1) - 0.4f;
				float r = d * 1.12f + (end ? 0.05f : Mathf.Max(-0.1f, bed * (variant == 0 ? 0.22f : 0.4f) + own * 0.42f));
				// Drawn together over and under a ledge, as the cliffs' are.
				float shift = end || !sharp || m.Far ? 0f : j % 3 == 1 ? 0.24f : j % 3 == 2 ? -0.24f : 0f;
				return new Vector3(-Mathf.Sin(t) * r, y + shift, -Mathf.Cos(t) * r);
			}
			Vector3 Light(int i, int j)
			{
				float s = -RockProfile.WallSlope(j * by * Step);
				return i == 0 ? new Vector3(0f, s, -1f).normalized : i == n ? new Vector3(-1f, s, 0f).normalized : Vector3.zero;
			}
			m.Sheet(Wall, n, nv, P, (i, j) =>
			{
				Vector3 p = P(i, j);
				return new Vector2(p.x - p.z - 0.55f, p.y);
			}, new Vector3(-1f, 0f, -1f), Light, null, Crease(shape));
			var head = new Vector3[n + 2];
			for (int i = 0; i <= n; i++)
			{
				head[i] = P(i, nv);
			}
			head[n + 1] = new Vector3(0f, top, 0f);
			m.Face(Ground, Vector3.up, Vector3.right, head);
			if (shape == KitShape.Basalt)
			{
				CornerColumns(m, random, top);
			}
			float stone = random.Range(0.4f, 0.7f);
			if (!m.Far)
			{
				m.Lump(Rubble, new Vector3(-0.1f, top + stone * 0.1f, -0.1f), stone, 0.8f);
			}
			m.Solid(-0.5f, 0f, 0f, top, -0.5f, 0f);
			return m.Piece;
		}
	}
}
#endif
