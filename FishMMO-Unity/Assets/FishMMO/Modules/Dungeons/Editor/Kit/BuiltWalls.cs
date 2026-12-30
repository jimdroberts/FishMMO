#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The built kit's walls and openings. A wall is a painted face of courses with a plinth, a string course at half its height
	/// and a cornice, and in it what makes one stretch differ from the next: stones standing out, stones gone, buttresses,
	/// niches, blind arches, carving.
	/// </summary>
	/// <remarks>
	/// Level lines keep to the quarter metres most of the kit's textures lay their courses on, so relief and paint agree.
	/// Every wall ends inside a post, which covers <see cref="DungeonMesher.HalfPost"/> either way.
	/// </remarks>
	internal static class BuiltWalls
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Trim = DungeonSurface.Trim, Rubble = DungeonSurface.Rubble;
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Course = 0.3125f, Z = -DungeonMesher.HalfWall;
		private const Mason.Faces OnWall = Mason.Faces.All & ~Mason.Faces.Back;

		/// <summary>One of the four heights of a wall, as the roles count them.</summary>
		internal readonly struct Height
		{
			public readonly int Index;
			public Height(int index) => Index = index;
			public bool Foot => Index < 2;
			public bool Crown => Index == 0 || Index == 3;
			public float Top => Crown ? Storey - DungeonMesher.Slab : Storey;
			public string Name => Index == 0 ? "Whole" : Index == 1 ? "Low" : Index == 2 ? "Mid" : "High";
		}

		private static Vector2[] Plinth(bool far) => far
			? new[] { new Vector2(Z - 0.11f, 0f), new Vector2(Z - 0.11f, 0.28f), new Vector2(Z, 0.4f) }
			: new[] { new Vector2(Z - 0.11f, 0f), new Vector2(Z - 0.11f, 0.26f), new Vector2(Z - 0.05f, 0.34f), new Vector2(Z, 0.4f) };

		private static Vector2[] Cornice(float top, bool far) => far
			? new[] { new Vector2(Z, top - 0.34f), new Vector2(Z - 0.13f, top - 0.16f), new Vector2(Z - 0.13f, top) }
			: new[] { new Vector2(Z, top - 0.36f), new Vector2(Z - 0.05f, top - 0.27f), new Vector2(Z - 0.13f, top - 0.16f), new Vector2(Z - 0.13f, top) };

		private static Vector2[] Band(float y, bool far) => far
			? new[] { new Vector2(Z - 0.02f, y - 0.06f), new Vector2(Z - 0.02f, y + 0.06f) }
			: new[] { new Vector2(Z, y - 0.08f), new Vector2(Z - 0.05f, y - 0.04f), new Vector2(Z - 0.05f, y + 0.03f), new Vector2(Z, y + 0.07f) };

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int h = 0; h < 4; h++)
			{
				var height = new Height(h);
				yield return Plain(far, height, 0, 1.5f, -0.5f);
				yield return Plain(far, height, 1, 1.2f, 0f);
				yield return Panels(far, height);
				yield return Frieze(far, height);
				yield return Cracked(far, height);
				yield return Buttress(far, height);
				yield return Niche(far, height);
				for (int v = 0; v < 3; v++)
				{
					yield return Opening(far, height, v, false);
				}
				for (int v = 0; v < 2; v++)
				{
					yield return Opening(far, height, v, true);
				}
				yield return Secret(far, height);
				for (int v = 0; v < 2; v++)
				{
					yield return Breach(far, height, v);
				}
			}
			for (int v = 0; v < 2; v++)
			{
				yield return Reveal(far, DungeonRole.ArchReveal, v, DungeonMesher.ArchHalfWidth, DungeonMesher.ArchSpring, DungeonMesher.ArchRise);
				yield return Reveal(far, DungeonRole.DoorReveal, v, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
			}
		}

		// ── Walls ─────────────────────────────────────────────────────

		private static Mason Begin(bool far, DungeonRole role, Height height, string name, float weight, float worn)
		{
			var m = new Mason(role + height.Index, $"{name} {height.Name}", far);
			m.Piece.Weight = weight;
			m.Piece.Worn = worn;
			return m;
		}

		/// <summary>The solid of a whole wall, and the lid that shows from the floor above where a wall ends under its edge.</summary>
		private static void Back(Mason m, Height height)
		{
			m.Solid(-Half, Half, 0f, height.Top, Z, 0f);
			Lid(m, height);
		}

		private static void Lid(Mason m, Height height)
		{
			if (!height.Crown)
			{
				// From the top of its face down to its back, under the stones of a floor laid over it.
				m.Facet(Trim, Vector3.up, Vector3.right, new Vector3(-Half, Storey, Z), new Vector3(Half, Storey, Z), new Vector3(Half, Storey - 0.02f, 0f), new Vector3(-Half, Storey - 0.02f, 0f));
			}
		}

		private static void Dress(Mason m, Height height, float x0 = -Half, float x1 = Half, bool band = true, bool ends = false)
		{
			if (height.Foot)
			{
				m.Moulding(Trim, x0, x1, Plinth(m.Far), ends && x0 > -Half, ends && x1 < Half);
			}
			if (height.Crown)
			{
				m.Moulding(Trim, x0, x1, Cornice(height.Top, m.Far), ends && x0 > -Half, ends && x1 < Half);
			}
			if (band)
			{
				m.Moulding(Trim, x0, x1, Band(2.5f, m.Far));
			}
		}

		/// <summary>Stones a finger's breadth out of the face, on its courses.</summary>
		private static List<Rect> Proud(Mason m, Height height, int count, Func<float, float, bool> keep)
		{
			var set = new List<Rect>();
			if (m.Far)
			{
				return set;
			}
			float from = height.Foot ? 2f : 0f, to = Mathf.Floor((height.Top - (height.Crown ? 0.4f : 0.02f)) / Course) - 1f;
			var taken = new HashSet<(int, int)>();
			for (int tries = 0; tries < count * 6 && count > 0; tries++)
			{
				int row = m.Random.Range((int)from, (int)to), column = m.Random.Range(-7, 6);
				if (row == 7 || row == 8 || taken.Contains((row, column)) || taken.Contains((row, column + 1)) || taken.Contains((row, column - 1)))
				{
					continue;
				}
				float x = (column + (row & 1) * 0.5f) * Course, w = m.Random.Chance(0.4f) ? Course * 2f : Course * 1.5f, y = row * Course;
				if (x < -2f || x + w > 2f || !keep(x + w * 0.5f, y + Course * 0.5f))
				{
					continue;
				}
				taken.Add((row, column));
				m.Boss(Wall, x + 0.01f, x + w - 0.01f, y + 0.01f, y + Course - 0.01f, Z, m.Random.Range(0.025f, 0.055f), 0.022f);
				set.Add(new Rect(x, y, w, Course));
				count--;
			}
			return set;
		}

		/// <summary>
		/// The face of a wall that has stood for ages: it sags and leans back by up to a hand's thickness, never out into the room.
		/// Along its edges, where another piece goes on, at every band and stone set out of it and where a torch hangs it is true.
		/// </summary>
		private static void Settled(Mason m, Height height, int seed, List<Rect> held, params (float From, float To)[] bands)
		{
			if (m.Far)
			{
				m.Plane(Wall, -Half, Half, 0f, height.Top, Z);
				return;
			}
			const int Cells = 8;
			const float Deepest = 0.075f, Soft = 0.7f, Cell = 5f / Cells;
			held.Add(Rect.MinMaxRect(-0.7f, 1.2f, 0.7f, 2.7f));
			float low = height.Foot ? 0.62f : 0f, high = height.Crown ? height.Top - 0.36f : height.Top;
			Vector3 Point(int i, int j)
			{
				float x = Mathf.Lerp(-Half, Half, i / (float)Cells), y = height.Top * j / Cells;
				float free = Mathf.Min(Mathf.Min(x + Half, Half - x), Mathf.Min(y - low, high - y));
				foreach (Rect rect in held)
				{
					// A square of the sheet reaches as far as its next point.
					free = Mathf.Min(free, Mathf.Max(Mathf.Max(rect.xMin - x, x - rect.xMax), Mathf.Max(rect.yMin - y, y - rect.yMax)) - Cell);
				}
				foreach ((float from, float to) in bands)
				{
					free = Mathf.Min(free, Mathf.Max(from - y, y - to) - Cell);
				}
				float sag = RockProfile.Noise(x * 0.75f + 11f, y * 0.75f + 7f, seed) * 0.7f + RockProfile.Noise(x * 1.9f + 5f, y * 1.9f + 3f, seed + 1) * 0.3f;
				return new Vector3(x, y, Z + Deepest * RockProfile.Smooth(0.25f, 0.8f, sag) * RockProfile.Smooth(0f, Soft, free));
			}
			m.Sheet(Wall, Cells, Cells, Point, (i, j) => new Vector2(Mathf.Lerp(-Half, Half, i / (float)Cells), height.Top * j / Cells), Vector3.back, (i, j) =>
			{
				if (i == 0 || j == 0 || i == Cells || j == Cells)
				{
					return Vector3.back;
				}
				return Vector3.Cross(Point(i + 1, j) - Point(i - 1, j), Point(i, j - 1) - Point(i, j + 1)).normalized;
			});
		}

		/// <summary>Where a torch or a lever hangs stays bare.</summary>
		private static bool OffMount(float x, float y) => Mathf.Abs(x) > 0.7f || y < 1.2f || y > 2.7f;

		private static KitPiece Plain(bool far, Height height, int variant, float weight, float worn)
		{
			Mason m = Begin(far, DungeonRole.Wall, height, $"Wall Plain {variant + 1}", weight, worn);
			List<Rect> set = Proud(m, height, variant == 0 ? 2 : 4, OffMount);
			Settled(m, height, height.Index * 7 + variant * 31 + 3, set, variant == 0 ? (2.42f, 2.57f) : (10 * Course, 11 * Course));
			Dress(m, height, band: variant == 0);
			if (variant == 1)
			{
				// A course set out all along, as where a later hand built it up.
				float y = 10 * Course;
				m.Moulding(Trim, -Half, Half, m.Far
					? new[] { new Vector2(Z - 0.025f, y), new Vector2(Z - 0.025f, y + Course) }
					: new[] { new Vector2(Z, y), new Vector2(Z - 0.03f, y + 0.02f), new Vector2(Z - 0.03f, y + Course - 0.02f), new Vector2(Z, y + Course) });
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>Two shallow panels under round heads, with a strip of wall between.</summary>
		private static KitPiece Panels(bool far, Height height)
		{
			Mason m = Begin(far, DungeonRole.Wall, height, "Wall Panels", 0.6f, -0.6f);
			const float depth = 0.09f;
			float foot = 0.625f, head = 3.4375f;
			if (m.Far)
			{
				m.Plane(Wall, -Half, Half, 0f, height.Top, Z);
				Dress(m, height, band: false);
				Back(m, height);
				return m.Piece;
			}
			var holes = new List<Rect> { Rect.MinMaxRect(-1.875f, foot, -0.46f, head), Rect.MinMaxRect(0.46f, foot, 1.875f, head) };
			m.Plane(Wall, -Half, Half, 0f, height.Top, Z, holes);
			foreach (Rect hole in holes)
			{
				m.Pocket(Trim, Wall, hole, Z, depth);
				// The arch in its head: two corners filled in.
				float r = hole.width * 0.5f, cx = hole.center.x;
				for (int s = -1; s <= 1; s += 2)
				{
					var corner = new Vector3(cx + s * r, hole.yMax, Z + 0.02f);
					Vector3 last = new Vector3(cx + s * r, hole.yMax - 0.5f, Z + 0.02f);
					for (int i = 1; i <= 3; i++)
					{
						float a = i * Mathf.PI / 6f;
						var next = new Vector3(cx + s * r * Mathf.Cos(a), hole.yMax - 0.5f + 0.5f * Mathf.Sin(a), Z + 0.02f);
						m.Facet(Trim, Vector3.back, Vector3.right, corner, last, next);
						m.Facet(Trim, new Vector3(-s, -1f, 0f), Vector3.forward, last, next, next + Vector3.forward * (depth - 0.02f), last + Vector3.forward * (depth - 0.02f));
						last = next;
					}
				}
			}
			Dress(m, height, band: false);
			Back(m, height);
			return m.Piece;
		}

		/// <summary>A band of cut squares above head height.</summary>
		private static KitPiece Frieze(bool far, Height height)
		{
			Mason m = Begin(far, DungeonRole.Wall, height, "Wall Frieze", 0.5f, -0.7f);
			const float y0 = 2.8125f, y1 = 3.4375f;
			Settled(m, height, height.Index * 7 + 65, new List<Rect>(), (y0 - 0.12f, y1 + 0.12f));
			Dress(m, height, band: false);
			// Dressed stone between two mouldings, with points like cut gems along it.
			m.Moulding(Trim, -Half, Half, m.Far
				? new[] { new Vector2(Z - 0.04f, y0 - 0.1f), new Vector2(Z - 0.04f, y1 + 0.1f) }
				: new[] { new Vector2(Z, y0 - 0.12f), new Vector2(Z - 0.07f, y0 - 0.07f), new Vector2(Z - 0.07f, y0), new Vector2(Z - 0.02f, y0 + 0.02f), new Vector2(Z - 0.02f, y1 - 0.02f), new Vector2(Z - 0.07f, y1), new Vector2(Z - 0.07f, y1 + 0.07f), new Vector2(Z, y1 + 0.12f) });
			for (int i = 0; i < 6 && !m.Far; i++)
			{
				float c = -1.5625f + i * 0.625f, y = (y0 + y1) * 0.5f;
				m.Boss(Trim, c - 0.26f, c + 0.26f, y - 0.26f, y + 0.26f, Z - 0.02f, 0.09f, 0.24f);
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>Stones gone from the face, and what fell lying at its foot.</summary>
		private static KitPiece Cracked(bool far, Height height)
		{
			Mason m = Begin(far, DungeonRole.Wall, height, "Wall Cracked", 0.7f, 0.9f);
			m.Piece.Flat = false;
			float side = m.Random.Chance(0.5f) ? 1f : -1f, x = side * 0.55f;
			// A stair of missing stones, wider at its head, on lines of their own that they share.
			var holes = new List<Rect>
			{
				Rect.MinMaxRect(x - 0.25f, Course * 5f, x + 0.25f, Course * 6f),
				Rect.MinMaxRect(x - 0.6f, Course * 6f, x + 0.25f, Course * 8f),
				Rect.MinMaxRect(x - 0.6f, Course * 8f, x + 0.6f, Course * 9f),
			};
			if (m.Far)
			{
				m.Plane(Wall, -Half, Half, 0f, height.Top, Z);
				// The dark of the hole.
				m.Plane(Rubble, x - 0.45f, x + 0.3f, Course * 5f, Course * 9f, Z - 0.004f);
			}
			else
			{
				m.Plane(Wall, -Half, Half, 0f, height.Top, Z, holes);
				Hollow(m, Rubble, holes, Z, 0.18f);
			}
			Dress(m, height, band: false);
			Proud(m, height, 2, (px, py) => Mathf.Abs(px - x) > 1f);
			if (height.Foot)
			{
				for (int i = 0; i < 3; i++)
				{
					float size = i == 0 ? 0.36f : m.Random.Range(0.18f, 0.26f);
					m.Lump(Rubble, new Vector3(side * 0.7f + (i - 1) * 0.5f, size * 0.2f, Z - 0.12f - m.Random.Range(0.08f, 0.24f)), size);
				}
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>One hollow of several rectangles that share lines: no side is made where one goes on into the next.</summary>
		private static void Hollow(Mason m, DungeonSurface surface, List<Rect> parts, float z, float deep)
		{
			for (int p = 0; p < parts.Count; p++)
			{
				Rect hole = parts[p];
				m.Plane(surface, hole.xMin, hole.xMax, hole.yMin, hole.yMax, z + deep);
				for (int side = 0; side < 4; side++)
				{
					bool upright = (side & 1) == 1;
					float at = side == 0 ? hole.yMin : side == 1 ? hole.xMax : side == 2 ? hole.yMax : hole.xMin;
					var cuts = new List<float> { upright ? hole.yMin : hole.xMin, upright ? hole.yMax : hole.xMax };
					foreach (Rect other in parts)
					{
						cuts.Add(Mathf.Clamp(upright ? other.yMin : other.xMin, cuts[0], cuts[1]));
						cuts.Add(Mathf.Clamp(upright ? other.yMax : other.xMax, cuts[0], cuts[1]));
					}
					cuts.Sort();
					Vector3 inward = side == 0 ? Vector3.up : side == 1 ? Vector3.left : side == 2 ? Vector3.down : Vector3.right;
					for (int i = 0; i + 1 < cuts.Count; i++)
					{
						float a = cuts[i], b = cuts[i + 1], mid = (a + b) * 0.5f;
						Vector2 beyond = (upright ? new Vector2(at, mid) : new Vector2(mid, at)) - new Vector2(inward.x, inward.y) * 0.01f;
						if (b - a < 0.002f || parts.Exists(r => r.Contains(beyond)))
						{
							continue;
						}
						Vector3 P(float along, float depth) => upright ? new Vector3(at, along, depth) : new Vector3(along, at, depth);
						m.Face(surface, inward, upright ? Vector3.up : Vector3.right, P(a, z), P(b, z), P(b, z + deep), P(a, z + deep));
					}
				}
			}
		}

		/// <summary>A stepped buttress with a weathered head.</summary>
		private static KitPiece Buttress(bool far, Height height)
		{
			Mason m = Begin(far, DungeonRole.Wall, height, "Wall Buttress", 0.45f, 0f);
			m.Piece.Flat = false;
			m.Plane(Wall, -Half, Half, 0f, height.Top, Z);
			Dress(m, height, -Half, -0.5f, false);
			Dress(m, height, 0.5f, Half, false);
			float head = height.Crown ? 3.4375f : Storey, foot = height.Foot ? 0.625f : 0f;
			if (height.Foot)
			{
				m.Block(Trim, new Vector3(-0.6f, 0f, Z - 0.34f), new Vector3(0.6f, 0.625f, Z), 0.04f, OnWall & ~Mason.Faces.Below);
			}
			// Dressed stones, long and short.
			int courses = m.Far ? 1 : 3;
			float step = (head - foot) / courses;
			for (int i = 0; i < courses; i++)
			{
				float w = 0.48f + (i & 1) * 0.05f, out_ = 0.24f + (i & 1) * 0.02f;
				m.Block(Trim, new Vector3(-w, foot + i * step, Z - out_), new Vector3(w, foot + (i + 1) * step, Z), 0.025f, (i & 1) == 1 ? OnWall : OnWall & ~((i > 0 || height.Foot ? Mason.Faces.Below : 0) | (i < courses - 1 || height.Crown ? Mason.Faces.Over : 0)));
			}
			if (height.Crown)
			{
				m.Moulding(Trim, -0.54f, 0.54f, new[] { new Vector2(Z - 0.24f, head), new Vector2(Z - 0.3f, head + 0.06f), new Vector2(Z, head + 0.6f) }, true, true);
				m.Face(Trim, Vector3.down, Vector3.right, new Vector3(-0.54f, head, Z - 0.24f), new Vector3(0.54f, head, Z - 0.24f), new Vector3(0.54f, head, Z), new Vector3(-0.54f, head, Z));
				m.Moulding(Trim, -0.5f, 0.5f, Cornice(height.Top, m.Far));
			}
			m.Solid(-0.5f, 0.5f, 0f, height.Crown ? head + 0.1f : Storey, Z - 0.24f, Z);
			Back(m, height);
			return m.Piece;
		}

		/// <summary>A round-headed niche with a sill, for a statue long gone or a lamp.</summary>
		private static KitPiece Niche(bool far, Height height)
		{
			Mason m = Begin(far, DungeonRole.Wall, height, "Wall Niche", 0.4f, -0.3f);
			m.Piece.Flat = false;
			const float w = 0.6f, sill = 0.9375f, spring = 2.35f, rise = 0.6f, depth = 0.24f;
			float top = height.Top;
			int n = m.Far ? 4 : 6;
			m.Plane(Wall, -Half, -w, 0f, top, Z);
			m.Plane(Wall, w, Half, 0f, top, Z);
			m.Plane(Wall, -w, w, 0f, sill, Z);
			var outline = new List<Vector2> { new Vector2(-w, sill) };
			for (int i = 0; i <= n; i++)
			{
				float a = Mathf.PI - i * Mathf.PI / n;
				outline.Add(new Vector2(Mathf.Cos(a) * w, spring + Mathf.Sin(a) * rise));
			}
			outline.Add(new Vector2(w, sill));
			Vector3 Deep(Vector2 p) => new Vector3(p.x * 0.8f, sill + (p.y - sill) * 0.97f, Z + depth);
			for (int i = 0; i + 1 < outline.Count; i++)
			{
				Vector2 p = outline[i], q = outline[i + 1];
				if (i > 0 && i < n + 1)
				{
					m.Face(Wall, Vector3.back, Vector3.right, new Vector3(p.x, p.y, Z), new Vector3(q.x, q.y, Z), new Vector3(q.x, top, Z), new Vector3(p.x, top, Z));
					if (!m.Far)
					{
						float a0 = Mathf.PI - (i - 1) * Mathf.PI / n, a1 = Mathf.PI - i * Mathf.PI / n;
						Wedge(m, a0, a1, w, w + 0.22f, spring, rise, rise + 0.22f, 0.05f, i == 1, i == n);
					}
				}
				m.Facet(Trim, new Vector3(-(p.x + q.x), spring - (p.y + q.y) * 0.5f, 0f), Vector3.forward, new Vector3(p.x, p.y, Z), new Vector3(q.x, q.y, Z), Deep(q), Deep(p));
				m.Facet(Trim, Vector3.back, Vector3.right, new Vector3(0f, sill, Z + depth), Deep(p), Deep(q));
			}
			m.Face(Trim, Vector3.up, Vector3.right, new Vector3(-w, sill, Z), new Vector3(w, sill, Z), new Vector3(w * 0.8f, sill, Z + depth), new Vector3(-w * 0.8f, sill, Z + depth));
			for (int s = -1; s <= 1 && !m.Far; s += 2)
			{
				m.Boss(Trim, s < 0 ? -w - 0.26f : w, s < 0 ? -w : w + 0.26f, sill, spring, Z, 0.045f, 0.018f);
			}
			m.Block(Trim, new Vector3(-0.92f, sill - 0.16f, Z - 0.13f), new Vector3(0.92f, sill, Z), 0f, OnWall);
			Dress(m, height, band: false);
			Back(m, height);
			return m.Piece;
		}

		// ── Openings ──────────────────────────────────────────────────

		internal static float ArchHeight(float x, float half, float spring, float rise)
		{
			float t = Mathf.Clamp(x / half, -1f, 1f);
			return spring + rise * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
		}

		/// <summary>One cut stone of an arch's ring, between two angles, standing out of the wall. Its inner edge lies on the opening's line.</summary>
		internal static void Wedge(Mason m, float a0, float a1, float inner, float outer, float spring, float riseIn, float riseOut, float proud, bool start, bool end)
		{
			Vector3 P(float a, float r, float h, float z) => new Vector3(Mathf.Cos(a) * r, spring + Mathf.Sin(a) * h, z);
			float w = Z - proud, am = (a0 + a1) * 0.5f;
			Vector3 i0 = P(a0, inner, riseIn, w), i1 = P(a1, inner, riseIn, w), o0 = P(a0, outer, riseOut, w), o1 = P(a1, outer, riseOut, w), back = Vector3.forward * proud;
			var away = new Vector3(Mathf.Cos(am), Mathf.Sin(am), 0f);
			var round = new Vector3(-away.y, away.x, 0f);
			m.Face(Trim, Vector3.back, round, i0, i1, o1, o0);
			m.Facet(Trim, away, round, o0, o1, o1 + back, o0 + back);
			m.Facet(Trim, -away, round, i0, i1, i1 + back, i0 + back);
			if (start)
			{
				m.Facet(Trim, round, away, i0, o0, o0 + back, i0 + back);
			}
			if (end)
			{
				m.Facet(Trim, -round, away, i1, o1, o1 + back, i1 + back);
			}
		}

		/// <summary>The face over and beside an opening, exactly round its edge, and its solid.</summary>
		private static void Pierced(Mason m, Height height, float half, float spring, float rise)
		{
			float top = height.Top;
			m.Plane(Wall, -Half, -half, 0f, top, Z);
			m.Plane(Wall, half, Half, 0f, top, Z);
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				Vector2 p = KitShapes.Arch(i, half, spring, rise), q = KitShapes.Arch(i + 1, half, spring, rise);
				m.Face(Wall, Vector3.back, Vector3.right, new Vector3(p.x, p.y, Z), new Vector3(q.x, q.y, Z), new Vector3(q.x, top, Z), new Vector3(p.x, top, Z));
			}
			PiercedSolid(m, top, half, spring, rise);
			Lid(m, height);
		}

		/// <summary>Boxes beside an opening and over it, stepped along the arch and never inside it.</summary>
		internal static void PiercedSolid(Mason m, float top, float half, float spring, float rise)
		{
			m.Solid(-Half, -half, 0f, top, Z, 0f);
			m.Solid(half, Half, 0f, top, Z, 0f);
			float x = half;
			foreach (float to in new[] { 0.9f, 0.72f, 0.45f, 0f })
			{
				float next = half * to, y = ArchHeight(next, half, spring, rise);
				if (next > 0f)
				{
					m.Solid(-x, -next, y, top, Z, 0f);
					m.Solid(next, x, y, top, Z, 0f);
				}
				else
				{
					m.Solid(-x, x, y, top, Z, 0f);
				}
				x = next;
			}
		}

		private static KitPiece Opening(bool far, Height height, int variant, bool door)
		{
			float half = door ? DungeonMesher.DoorHalfWidth : DungeonMesher.ArchHalfWidth, spring = door ? DungeonMesher.DoorSpring : DungeonMesher.ArchSpring, rise = door ? DungeonMesher.DoorRise : DungeonMesher.ArchRise;
			string name = door ? variant == 0 ? "Door Framed" : "Door Hooded" : variant == 0 ? "Arch Dressed" : variant == 1 ? "Arch Hooded" : "Arch Worn";
			Mason m = Begin(far, door ? DungeonRole.Door : DungeonRole.Arch, height, name, 1f, variant == 2 ? 0.9f : 0f);
			Pierced(m, height, half, spring, rise);
			float ring = door ? 0.36f : 0.34f, proud = m.Far ? 0.05f : door ? 0.1f : 0.085f, widest = ring + 0.1f, w = Z - proud;
			// Jambs: long and short stones, flush with the opening.
			int courses = m.Far ? 1 : 3;
			float step = spring / courses;
			for (int s = -1; s <= 1; s += 2)
			{
				float Wide(int i) => m.Far ? ring : i < 0 || i >= courses ? 0f : (i & 1) == 0 ? widest : ring - 0.03f;
				Vector3 X(float across, float y, float z) => new Vector3(s * (half + across), y, z);
				for (int i = 0; i < courses; i++)
				{
					float a = i * step, b = a + step, wide = Wide(i), next = i == courses - 1 ? ring : Wide(i + 1);
					m.Face(Trim, Vector3.back, Vector3.up, X(0f, a, w), X(wide, a, w), X(wide, b, w), X(0f, b, w));
					m.Face(Trim, Vector3.right * s, Vector3.up, X(wide, a, w), X(wide, b, w), X(wide, b, Z), X(wide, a, Z));
					if (Mathf.Abs(next - wide) > 0.01f)
					{
						m.Face(Trim, next < wide ? Vector3.up : Vector3.down, Vector3.right, X(wide, b, w), X(next, b, w), X(next, b, Z), X(wide, b, Z));
					}
				}
				m.Face(Trim, Vector3.left * s, Vector3.up, X(0f, 0f, w), X(0f, spring, w), X(0f, spring, Z), X(0f, 0f, Z));
			}
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				if (variant == 2 && i == 2)
				{
					continue;   // fallen out
				}
				float a0 = Mathf.PI - i * Mathf.PI / KitShapes.ArchSides, a1 = Mathf.PI - (i + 1) * Mathf.PI / KitShapes.ArchSides;
				bool set = !m.Far && (i & 1) == 1, gap = variant == 2 && (i == 1 || i == 3);
				float more = set ? 0.05f : 0f;
				Wedge(m, a0, a1, half, half + ring + more, spring, rise, rise + ring + more, proud + (set ? 0.018f : 0f), set || gap, set || gap);
			}
			if (!m.Far)
			{
				// The keystone, over the joint in the middle.
				float key = spring + rise + 0.012f, wide = 0.15f, deep = Z - proud - 0.06f;
				var line = new[] { new Vector3(-wide, key, deep), new Vector3(wide, key, deep), new Vector3(wide * 1.5f, key + ring + 0.12f, deep), new Vector3(-wide * 1.5f, key + ring + 0.12f, deep) };
				m.Face(Trim, Vector3.back, Vector3.up, line);
				for (int i = 0; i < 4; i++)
				{
					Vector3 p = line[i], q = line[(i + 1) % 4], back = Vector3.forward * (Z - deep);
					m.Facet(Trim, (p + q) * 0.5f - new Vector3(0f, key + 0.2f, deep), Vector3.forward, p, q, q + back, p + back);
				}
			}
			if (variant == 1 && !m.Far)
			{
				// A hood over the ring, that throws the drip off it.
				float r0 = half + ring, h0 = rise + ring;
				for (int i = 0; i < KitShapes.ArchSides; i++)
				{
					Wedge(m, Mathf.PI - i * Mathf.PI / KitShapes.ArchSides, Mathf.PI - (i + 1) * Mathf.PI / KitShapes.ArchSides, r0, r0 + 0.1f, spring, h0, h0 + 0.1f, 0.14f, i == 0, i == KitShapes.ArchSides - 1);
				}
			}
			Dress(m, height, -Half, -half - widest, false, true);
			Dress(m, height, half + widest, Half, false, true);
			if (height.Crown)
			{
				m.Moulding(Trim, -half - widest, half + widest, Cornice(height.Top, m.Far));
			}
			if (variant == 2 && height.Foot)
			{
				for (int i = 0; i < 2; i++)
				{
					float size = 0.2f + i * 0.08f;
					m.Lump(Rubble, new Vector3((i * 2 - 1) * (half + 0.3f), size * 0.2f, Z - 0.35f), size);
				}
			}
			return m.Piece;
		}

		/// <summary>
		/// A wall broken through: stones gone from course to course round the opening, the rough heart of the wall seen in the
		/// break down to the doorway's own line at its back, and what fell lying to both sides of the way.
		/// </summary>
		private static KitPiece Breach(bool far, Height height, int variant)
		{
			const float half = DungeonMesher.ArchHalfWidth, spring = DungeonMesher.ArchSpring, rise = DungeonMesher.ArchRise, back = DungeonMesher.HalfWall, most = 0.5f, least = 0.08f;
			Mason m = Begin(far, DungeonRole.Breach, height, $"Breach {variant + 1}", 1f, 0.9f);
			float top = height.Top;
			const int rows = 10;
			float Gone(float before)
			{
				float next = m.Random.Range(least, most);
				return Mathf.Abs(next - before) < 0.09f ? Mathf.Clamp(before + (before > 0.3f ? -0.2f : 0.2f), least, most) : next;
			}
			// The line it broke along, from the left foot over the head to the right one: upright beside a stone, level over it.
			var line = new List<Vector2>();
			var left = new List<Vector2>();
			var right = new List<Vector2>();
			foreach (List<Vector2> upright in new[] { left, right })
			{
				float s = upright == left ? -1f : 1f, gone = 0.3f;
				for (int i = 0; i < rows; i++)
				{
					// Stones two courses high here and there, and a corner off every other.
					gone = i > 0 && m.Random.Chance(0.3f) ? gone : Gone(gone);
					float x = s * (half + gone), lean = m.Random.Chance(0.5f) ? 0.05f * s : 0f;
					m.Plane(Wall, s < 0f ? -Half : half + most + 0.1f, s < 0f ? -half - most - 0.1f : Half, i * Course, (i + 1) * Course, Z);
					Vector2 low = new Vector2(x, i * Course), high = new Vector2(x + lean, (i + 1) * Course);
					float edge = s * (half + most + 0.1f);
					m.Face(Wall, Vector3.back, Vector3.right, new Vector3(edge, low.y, Z), new Vector3(low.x, low.y, Z), new Vector3(high.x, high.y, Z), new Vector3(edge, high.y, Z));
					upright.Add(low);
					upright.Add(high);
				}
			}
			line.AddRange(left);
			// Over it: the same on its side, clear of the doorway's line.
			float from = left[left.Count - 1].x, to = right[right.Count - 1].x, foot = rows * Course;
			m.Plane(Wall, -Half, from, foot, top, Z);
			m.Plane(Wall, to, Half, foot, top, Z);
			const int columns = 7;
			float was = 0f;
			for (int i = 0; i < columns; i++)
			{
				float a = Mathf.Lerp(from, to, i / (float)columns), b = Mathf.Lerp(from, to, (i + 1) / (float)columns);
				float clear = Mathf.Max(ArchHeight(a, half, spring, rise), Mathf.Max(ArchHeight(b, half, spring, rise), a < 0f && b > 0f ? spring + rise : 0f)) + 0.05f;
				float y = Mathf.Ceil(clear / (Course * 0.5f)) * Course * 0.5f + (m.Random.Chance(0.5f) ? Course * 0.5f : 0f);
				y = Mathf.Min(Mathf.Abs(y - was) < 0.02f ? y + 0.08f : y, 4.08f);
				was = y;
				float sag = m.Random.Range(-0.03f, 0.03f);
				m.Face(Wall, Vector3.back, Vector3.right, new Vector3(a, y, Z), new Vector3(b, y + sag, Z), new Vector3(b, top, Z), new Vector3(a, top, Z));
				line.Add(new Vector2(a, y));
				line.Add(new Vector2(b, y + sag));
			}
			right.Reverse();
			line.AddRange(right);
			// From it back to the doorway's line, as far along the one as along the other, with a point at every corner of that line.
			float Turn(Vector2 p) => p.y <= spring ? p.x < 0f ? 0f : KitShapes.ArchSides : Mathf.Clamp(Mathf.Atan2((p.y - spring) / rise, -p.x / half) / Mathf.PI * KitShapes.ArchSides, 0f, KitShapes.ArchSides);
			Vector2 Behind(Vector2 p, float turn)
			{
				if (p.y <= spring)
				{
					return new Vector2(p.x < 0f ? -half : half, p.y);
				}
				int corner = Mathf.Min((int)turn, KitShapes.ArchSides - 1);
				return Vector2.Lerp(KitShapes.Arch(corner, half, spring, rise), KitShapes.Arch(corner + 1, half, spring, rise), turn - corner);
			}
			var whole = new List<Vector2>();
			var behind = new List<Vector2>();
			int headFrom = 0, headTo = 0;
			for (int i = 0; i < line.Count; i++)
			{
				headFrom = i == left.Count ? whole.Count - 1 : headFrom;
				whole.Add(line[i]);
				behind.Add(Behind(line[i], Turn(line[i])));
				headTo = i == line.Count - right.Count ? whole.Count - 1 : headTo;
				if (i + 1 == line.Count)
				{
					break;
				}
				float t0 = Turn(line[i]), t1 = Turn(line[i + 1]);
				for (int k = Mathf.FloorToInt(t0) + 1; k < t1 - 0.001f; k++)
				{
					if (k > t0 + 0.001f)
					{
						whole.Add(Vector2.Lerp(line[i], line[i + 1], (k - t0) / (t1 - t0)));
						behind.Add(KitShapes.Arch(k, half, spring, rise));
					}
				}
				if (line[i].y < spring && line[i + 1].y > spring || line[i].y > spring && line[i + 1].y < spring)
				{
					// The springing, where the upright ends.
					float share = (spring - line[i].y) / (line[i + 1].y - line[i].y);
					whole.Add(Vector2.Lerp(line[i], line[i + 1], share));
					behind.Add(new Vector2(line[i].x < 0f ? -half : half, spring));
				}
			}
			line = whole;
			int n = line.Count - 1, deep = m.Far ? 1 : 3;
			var rough = new Vector2[n + 1, deep + 1];
			for (int i = 0; i <= n; i++)
			{
				for (int k = 0; k <= deep; k++)
				{
					Vector2 p = Vector2.Lerp(line[i], behind[i], Mathf.Pow(k / (float)deep, 1.6f));
					// Never past the doorway's line, and level at the foot.
					Vector2 away = (line[i] - behind[i]).normalized;
					rough[i, k] = k == 0 || k == deep || i == 0 || i == n ? p : p + away * m.Random.Range(0f, 0.07f);
				}
			}
			var run = new float[n + 1];
			for (int i = 1; i <= n; i++)
			{
				run[i] = run[i - 1] + (line[i] - line[i - 1]).magnitude;
			}
			float Depth(int k) => Mathf.Lerp(Z, back, k / (float)deep);
			for (int part = 0; part < 3; part++)
			{
				// The two sides and the head, each seen from the way.
				int first = part == 0 ? 0 : part == 1 ? headFrom : headTo, last = part == 0 ? headFrom : part == 1 ? headTo : n;
				m.Sheet(Rubble, last - first, deep, (i, k) => new Vector3(rough[first + i, k].x, rough[first + i, k].y, Depth(k)), (i, k) => new Vector2(run[first + i], Depth(k)), part == 0 ? Vector3.right : part == 1 ? Vector3.down : Vector3.left, crease: 24f);
			}
			for (int e = -1; e <= 1; e += 2)
			{
				// As in every doorway: the joint of two kits' floors.
				m.Face(Trim, Vector3.forward * e, Vector3.right, new Vector3(-half, -0.03f, 0.002f * e), new Vector3(half, -0.03f, 0.002f * e), new Vector3(half, -0.006f, 0.002f * e), new Vector3(-half, -0.006f, 0.002f * e));
			}
			if (height.Foot)
			{
				for (int i = 0; i < 6; i++)
				{
					float s = (i & 1) * 2f - 1f, size = i < 2 ? m.Random.Range(0.3f, 0.4f) : m.Random.Range(0.14f, 0.26f);
					m.Lump(Rubble, new Vector3(s * (half + size * 0.75f + m.Random.Range(0.02f, 0.2f)), size * 0.2f, Z - size * 0.5f - m.Random.Range(0f, 0.45f)), size);
				}
			}
			// Beside the way the wall is gone in front and stands behind.
			foreach (float e in new[] { -1f, 1f })
			{
				float x = half + 0.3f;
				m.Solid(e < 0f ? -Half : x, e < 0f ? -x : Half, 0f, top, Z, 0f);
				m.Solid(e < 0f ? -x : half, e < 0f ? -half : x, 0f, top, 0f, back);
			}
			m.Solid(-half, half, spring + rise, top, Z, 0f);
			Lid(m, height);
			Dress(m, height, -Half, -half - most - 0.05f, false, true);
			Dress(m, height, half + most + 0.05f, Half, false, true);
			if (height.Crown)
			{
				m.Moulding(Trim, -half - most - 0.05f, half + most + 0.05f, Cornice(top, m.Far));
			}
			return m.Piece;
		}

		/// <summary>A wall like any other but for the thin line round a part of it.</summary>
		private static KitPiece Secret(bool far, Height height)
		{
			Mason m = Begin(far, DungeonRole.Secret, height, "Secret", 1f, 0f);
			Pierced(m, height, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
			Dress(m, height, -Half, -DungeonMesher.DoorHalfWidth, false, true);
			Dress(m, height, DungeonMesher.DoorHalfWidth, Half, false, true);
			if (height.Crown)
			{
				m.Moulding(Trim, -DungeonMesher.DoorHalfWidth, DungeonMesher.DoorHalfWidth, Cornice(height.Top, m.Far));
			}
			Proud(m, height, 3, (x, y) => Mathf.Abs(x) > 1.5f || y > 3.3f);
			return m.Piece;
		}

		/// <summary>The thickness of the wall inside an opening: the sides and the vault of its stones, nothing inside its line.</summary>
		private static KitPiece Reveal(bool far, DungeonRole role, int variant, float half, float spring, float rise)
		{
			var m = new Mason(role, $"{role} {variant + 1}", far);
			m.Piece.Weight = variant == 0 ? 1f : 0.6f;
			// The ends of its joints stand clear of the faces of the walls on both sides.
			const float w = DungeonMesher.HalfWall, groove = 0.02f, cut = 0.025f, ends = w - 0.002f;
			for (int s = -1; s <= 1; s += 2)
			{
				Vector3 inward = Vector3.left * s;
				Vector3 P(float deep, float y, float z) => new Vector3(s * (half + deep), y, z);
				// A joint or two across it, cut back into the stone.
				float[] joints = m.Far ? new float[0] : variant == 0 ? new[] { spring * 0.4f } : new[] { spring * 0.2f, spring * 0.6f };
				float from = 0f;
				for (int i = 0; i <= joints.Length; i++)
				{
					float to = i < joints.Length ? joints[i] - cut : spring;
					m.Face(Trim, inward, Vector3.forward, P(0f, from, -w), P(0f, from, w), P(0f, to, w), P(0f, to, -w));
					if (i < joints.Length)
					{
						m.Facet(Trim, inward, Vector3.forward, P(0f, to, -w), P(0f, to, w), P(groove, joints[i], w), P(groove, joints[i], -w));
						m.Facet(Trim, inward, Vector3.forward, P(groove, joints[i], -w), P(groove, joints[i], w), P(0f, joints[i] + cut, w), P(0f, joints[i] + cut, -w));
						for (int e = -1; e <= 1; e += 2)
						{
							// Its ends: along it one would look in behind the wall's own face.
							m.Facet(Trim, Vector3.back * e, Vector3.up, P(0f, to, ends * e), P(groove, joints[i], ends * e), P(0f, joints[i] + cut, ends * e));
						}
						from = joints[i] + cut;
					}
				}
			}
			for (int e = -1; e <= 1; e += 2)
			{
				// Where the floors of two kits meet: slabs end lower, in their joints, than earth and rock do, and one would look in under those.
				m.Face(Trim, Vector3.forward * e, Vector3.right, new Vector3(-half, -0.03f, 0.002f * e), new Vector3(half, -0.03f, 0.002f * e), new Vector3(half, -0.006f, 0.002f * e), new Vector3(-half, -0.006f, 0.002f * e));
			}
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				Vector2 p = KitShapes.Arch(i, half, spring, rise), q = KitShapes.Arch(i + 1, half, spring, rise);
				m.Facet(Trim, new Vector3(-(p.x + q.x) * 0.5f, spring - (p.y + q.y) * 0.5f - 0.1f, 0f), Vector3.forward, new Vector3(p.x, p.y, -w), new Vector3(q.x, q.y, -w), new Vector3(q.x, q.y, w), new Vector3(p.x, p.y, w));
			}
			return m.Piece;
		}
	}
}
#endif
