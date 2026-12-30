#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The built kit's posts, pillars and stairs.</summary>
	/// <remarks>
	/// A post is made of up to four quarters, each cell's own. All of them have the same outline on the two planes where
	/// quarters meet, and differ only on the corner between.
	/// </remarks>
	internal static class BuiltPosts
	{
		private const DungeonSurface Trim = DungeonSurface.Trim, Steps = DungeonSurface.Steps, Wall = DungeonSurface.Wall, Rubble = DungeonSurface.Rubble;
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, D = DungeonMesher.HalfPost, Course = 0.3125f;

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int h = 0; h < 4; h++)
			{
				var height = new BuiltWalls.Height(h);
				yield return Post(far, height, 0, "Post Square", 1f, 0f);
				yield return Post(far, height, 1, "Post Round", 0.35f, -0.4f);
				yield return Post(far, height, 2, "Post Chipped", 0.7f, 0.9f);
				yield return Pillar(far, height, 0, "Pillar Octagon");
				yield return Pillar(far, height, 1, "Pillar Clustered");
				yield return Pillar(far, height, 2, "Pillar Square");
			}
			yield return Stump(far, 0);
			yield return Stump(far, 1);
			yield return Stair(far, false);
			yield return Stair(far, true);
			yield return Flank(far, DungeonRole.StairFlankLeft, -1f);
			yield return Flank(far, DungeonRole.StairFlankRight, 1f);
			yield return StairBack(far);
			yield return StairRail(far, DungeonRole.StairRailLeft, -1f);
			yield return StairRail(far, DungeonRole.StairRailRight, 1f);
		}

		// ── Posts ─────────────────────────────────────────────────────

		/// <summary>The outline of a post's quarter at a depth, from the plane x = 0 to the plane z = 0.</summary>
		private static List<Vector2> Outline(int kind, float depth, float cut)
		{
			var line = new List<Vector2> { new Vector2(0f, -depth) };
			if (kind == 1)
			{
				// A round shaft that meets the planes square on.
				for (int i = 1; i < RoundSides; i++)
				{
					float a = i * Mathf.PI * 0.5f / RoundSides;
					line.Add(new Vector2(-Mathf.Sin(a) * depth, -Mathf.Cos(a) * depth));
				}
			}
			else if (cut > 0f)
			{
				line.Add(new Vector2(-depth + cut, -depth));
				line.Add(new Vector2(-depth, -depth + cut));
			}
			else
			{
				line.Add(new Vector2(-depth, -depth));
			}
			line.Add(new Vector2(-depth, 0f));
			return line;
		}

		private const int RoundSides = 4;

		internal static void Quarter(Mason m, DungeonSurface surface, int k, float cut, IReadOnlyList<Vector2> rings)
		{
			for (int r = 0; r + 1 < rings.Count; r++)
			{
				List<Vector2> low = Outline(k, rings[r].x, cut), high = Outline(k, rings[r + 1].x, cut);
				for (int i = 0; i + 1 < low.Count; i++)
				{
					Vector3 a = new Vector3(low[i].x, rings[r].y, low[i].y), b = new Vector3(low[i + 1].x, rings[r].y, low[i + 1].y);
					Vector3 c = new Vector3(high[i + 1].x, rings[r + 1].y, high[i + 1].y), d = new Vector3(high[i].x, rings[r + 1].y, high[i].y);
					Vector3 along = b - a;
					along.y = 0f;
					var away = new Vector3(along.z, 0f, -along.x);
					away = Vector3.Dot(away, a + b) < 0f ? -away : away;
					// Ledges look up or down: the ring they run to is nearer or farther.
					float lean = rings[r + 1].x - rings[r].x;
					Vector3 toward = away.normalized * 0.2f + Vector3.down * lean * 10f;
					if (k == 1)
					{
						m.Round(surface, toward, along, new[] { a, b, c, d }, new[] { Flat(a), Flat(b), Flat(c), Flat(d) });
						continue;
					}
					m.Facet(surface, toward, along, a, b, c, d);
				}
			}
		}

		/// <summary>
		/// Closes what stands out past the shaft on the two planes a quarter shares: the cell beside it may have a higher ceiling
		/// or a lower floor, and its own quarter then goes on where this one's head or foot is.
		/// </summary>
		internal static void Flare(Mason m, DungeonSurface surface, IReadOnlyList<Vector2> rings)
		{
			for (int r = 0; r + 1 < rings.Count; r++)
			{
				float a = Mathf.Max(D, rings[r].x), b = Mathf.Max(D, rings[r + 1].x), y0 = rings[r].y, y1 = rings[r + 1].y;
				if (y1 - y0 < 0.001f || a + b < D * 2f + 0.004f)
				{
					continue;
				}
				m.Facet(surface, Vector3.right, Vector3.forward, new Vector3(0f, y0, -a), new Vector3(0f, y0, -D), new Vector3(0f, y1, -D), new Vector3(0f, y1, -b));
				m.Facet(surface, Vector3.forward, Vector3.right, new Vector3(-a, y0, 0f), new Vector3(-D, y0, 0f), new Vector3(-D, y1, 0f), new Vector3(-b, y1, 0f));
			}
		}

		private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

		private static KitPiece Post(bool far, BuiltWalls.Height height, int kind, string name, float weight, float worn)
		{
			var m = new Mason(DungeonRole.Post + height.Index, $"{name} {height.Name}", far);
			m.Piece.Weight = weight;
			m.Piece.Worn = worn;
			float top = height.Top, foot = height.Foot ? m.Far ? 0.4f : 0.44f : 0f, head = height.Crown ? top - 0.5f : top, cut = m.Far ? 0f : 0.05f;
			if (height.Foot)
			{
				Vector2[] toe = m.Far
					? new[] { new Vector2(D + 0.09f, 0f), new Vector2(D, 0.4f) }
					: new[] { new Vector2(D + 0.09f, 0f), new Vector2(D + 0.09f, 0.3f), new Vector2(D, foot) };
				Quarter(m, Trim, 0, 0f, toe);
				Flare(m, Trim, toe);
			}
			if (kind == 2 && !m.Far)
			{
				// Every stone has its own corner; some have lost it.
				int courses = Mathf.RoundToInt((head - foot) / 0.625f);
				float from = foot, whole = foot;
				int last = 0, lostOnes = 0;
				for (int i = 0; i < courses; i++)
				{
					int now = i > 0 && i < courses - 1 && last == 0 && lostOnes < 2 && m.Random.Chance(0.6f) ? 1 : 0;
					lostOnes += now;
					float to = i == courses - 1 ? head : Course * Mathf.Round((foot + (head - foot) * (i + 1f) / courses) / Course);
					if (now == 1)
					{
						float lost = m.Random.Range(0.14f, 0.24f);
						Quarter(m, Wall, 0, cut, new[] { new Vector2(D, whole), new Vector2(D, from + 0.04f) });
						Chip(m, from, to, cut, lost);
						whole = to;
					}
					last = now;
					from = to;
				}
				Quarter(m, Wall, 0, cut, new[] { new Vector2(D, whole), new Vector2(D, head) });
			}
			else
			{
				Quarter(m, kind == 1 ? Trim : Wall, m.Far ? 0 : kind, cut, new[] { new Vector2(D, foot), new Vector2(D, head) });
			}
			if (height.Crown)
			{
				Vector2[] rings = m.Far
					? new[] { new Vector2(D, head), new Vector2(D + 0.12f, top) }
					: new[] { new Vector2(D, head), new Vector2(D + 0.045f, head + 0.1f), new Vector2(D + 0.12f, head + 0.3f), new Vector2(D + 0.12f, top) };
				Quarter(m, Trim, 0, 0f, rings);
				Flare(m, Trim, rings);
			}
			for (int end = 0; end < 2 && kind != 1 && !m.Far; end++)
			{
				if (end == 0 ? height.Foot : height.Crown)
				{
					// The shaft's cut corner over its square foot and under its square head.
					float y = end == 0 ? foot : head;
					m.Face(Trim, end == 0 ? Vector3.up : Vector3.down, Vector3.right, new Vector3(-D, y, -D), new Vector3(-D + cut, y, -D), new Vector3(-D, y, -D + cut));
				}
			}
			if (kind == 1 && !m.Far)
			{
				// Where the round shaft leaves its square foot and head: the corner between lies open.
				if (height.Foot)
				{
					Cap(m, foot, D, Vector3.up, 0f);
				}
				if (height.Crown)
				{
					Cap(m, head, D, Vector3.down, 0f);
				}
			}
			if (!height.Crown)
			{
				Dish(m, D, cut, kind == 1 && !m.Far ? 1 : 0);
			}
			if (!height.Foot)
			{
				// It begins a storey up, and the one under it may be open.
				Cap(m, 0f, D, Vector3.down, cut, kind == 1 && !m.Far ? 1 : 0);
			}
			m.Solid(-D, 0f, 0f, top, -D, 0f);
			return m.Piece;
		}

		/// <summary>A course whose corner is knocked off: a slope into it from over and under.</summary>
		private static void Chip(Mason m, float y0, float y1, float cut, float lost)
		{
			float low = y0 + 0.04f;
			Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
			// The two faces, ragged towards the corner, and the break between them.
			float a = m.Random.Range(0.3f, 0.7f), mid = Mathf.Lerp(low, y1, a);
			m.Face(Wall, Vector3.back, Vector3.right, P(-D + lost, mid, -D), P(-D + cut, low, -D), P(0f, low, -D), P(0f, y1, -D), P(-D + cut, y1, -D));
			m.Face(Wall, Vector3.left, Vector3.forward, P(-D, mid, -D + lost), P(-D, low, -D + cut), P(-D, low, 0f), P(-D, y1, 0f), P(-D, y1, -D + cut));
			var way = new Vector3(-1f, 0f, -1f);
			var along = new Vector3(1f, 0f, -1f);
			m.Facet(Rubble, way + Vector3.up * 0.3f, along, P(-D + cut, low, -D), P(-D, low, -D + cut), P(-D, mid, -D + lost), P(-D + lost, mid, -D));
			m.Facet(Rubble, way + Vector3.down * 0.3f, along, P(-D + cut, y1, -D), P(-D, y1, -D + cut), P(-D, mid, -D + lost), P(-D + lost, mid, -D));
		}

		/// <summary>
		/// The top of a quarter that goes on in the storey over it, where that one may be open: from its rim down to its axis,
		/// so that the stones of a floor laid over it lie clear and nobody looks into the rim.
		/// </summary>
		internal static void Dish(Mason m, float depth, float cut, int kind)
		{
			List<Vector2> line = Outline(kind, depth, cut);
			for (int i = 0; i + 1 < line.Count; i++)
			{
				m.Facet(Trim, Vector3.up, Vector3.right, new Vector3(line[i].x, Storey, line[i].y), new Vector3(line[i + 1].x, Storey, line[i + 1].y), new Vector3(0f, Storey - 0.03f, 0f));
			}
		}

		internal static void Cap(Mason m, float y, float depth, Vector3 normal, float cut, int kind = 0)
		{
			List<Vector2> line = Outline(kind, depth, cut);
			var corners = new Vector3[line.Count + 1];
			for (int i = 0; i < line.Count; i++)
			{
				corners[i] = new Vector3(line[i].x, y, line[i].y);
			}
			corners[line.Count] = new Vector3(0f, y, 0f);
			m.Face(Trim, normal, Vector3.right, corners);
		}

		// ── Pillars ───────────────────────────────────────────────────

		private static KitPiece Pillar(bool far, BuiltWalls.Height height, int kind, string name)
		{
			var m = new Mason(DungeonRole.Pillar + height.Index, $"{name} {height.Name}", far);
			m.Piece.Weight = kind == 0 ? 1f : 0.7f;
			float top = height.Top, foot = height.Foot ? 0.6f : 0f, head = height.Crown ? top - 0.7f : top;
			if (height.Foot)
			{
				m.Block(Trim, new Vector3(-0.56f, 0f, -0.56f), new Vector3(0.56f, 0.28f, 0.56f), 0f, Mason.Faces.All & ~Mason.Faces.Below);
				if (m.Far)
				{
					m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.55f, 0.28f), new Vector2(0.4f, 0.6f) }, 6);
				}
				else if (kind == 2)
				{
					Square(m, new[] { new Vector2(0.52f, 0.28f), new Vector2(0.52f, 0.38f), new Vector2(0.34f, 0.6f) });
				}
				else
				{
					m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.55f, 0.28f), new Vector2(0.55f, 0.38f), new Vector2(0.42f, 0.6f) }, 8, head: true);
				}
				m.Solid(-0.56f, 0.56f, 0f, 0.36f, -0.56f, 0.56f);
			}
			if (m.Far)
			{
				float r = kind == 1 ? 0.42f : 0.4f;
				m.Turn(Trim, Vector3.zero, new[] { new Vector2(r, foot), new Vector2(r, head) }, 6);
				if (height.Crown)
				{
					m.Turn(Trim, Vector3.zero, new[] { new Vector2(r, head), new Vector2(0.6f, top) }, 6);
				}
				if (height.Crown)
				{
					m.Solid(-0.54f, 0.54f, head + 0.35f, top, -0.54f, 0.54f);
				}
				m.Solid(-0.38f, 0.38f, 0f, top, -0.38f, 0.38f);
				return m.Piece;
			}
			int drums = Mathf.Max(1, Mathf.RoundToInt((head - foot) / 2.2f));
			float step = (head - foot) / drums;
			for (int i = 0; i < drums; i++)
			{
				float y = foot + i * step, y1 = y + step;
				if (kind == 0)
				{
					m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.395f, y), new Vector2(0.415f, y + 0.02f), new Vector2(0.415f, y1 - 0.02f), new Vector2(0.395f, y1) }, 8);
				}
				else if (kind == 2)
				{
					Square(m, new[] { new Vector2(0.34f, y), new Vector2(0.36f, y + 0.02f), new Vector2(0.36f, y1 - 0.02f), new Vector2(0.34f, y1) });
				}
			}
			if (kind == 1)
			{
				// A thick shaft with four slender ones about it, ringed half way.
				m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.31f, foot), new Vector2(0.31f, head) }, 8);
				float ring = (foot + head) * 0.5f;
				for (int k = 0; k < 4; k++)
				{
					var at = new Vector3(k == 0 ? 0.3f : k == 2 ? -0.3f : 0f, 0f, k == 1 ? 0.3f : k == 3 ? -0.3f : 0f);
					m.Turn(Trim, at, new[] { new Vector2(0.13f, height.Foot ? foot - 0.14f : foot), new Vector2(0.13f, height.Crown ? head + 0.14f : head) }, 6, smooth: true);
				}
				m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.45f, ring - 0.08f), new Vector2(0.45f, ring + 0.08f) }, 8, true, true);
			}
			if (height.Crown)
			{
				if (kind == 2)
				{
					Square(m, new[] { new Vector2(0.34f, head), new Vector2(0.42f, head + 0.06f), new Vector2(0.42f, head + 0.14f), new Vector2(0.38f, head + 0.18f), new Vector2(0.5f, head + 0.5f) });
				}
				else
				{
					m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.47f, head), new Vector2(0.47f, head + 0.1f), new Vector2(0.41f, head + 0.15f), new Vector2(0.53f, head + 0.5f) }, 8, true);
				}
				m.Block(Trim, new Vector3(-0.54f, head + 0.5f, -0.54f), new Vector3(0.54f, top, 0.54f), 0f, Mason.Faces.All & ~Mason.Faces.Over);
				m.Solid(-0.54f, 0.54f, head + 0.35f, top, -0.54f, 0.54f);
			}
			m.Solid(-0.38f, 0.38f, 0f, top, -0.38f, 0.38f);
			return m.Piece;
		}

		/// <summary>Rings of a square shaft with cut corners: (half its width, height).</summary>
		internal static void Square(Mason m, IReadOnlyList<Vector2> rings)
		{
			for (int r = 0; r + 1 < rings.Count; r++)
			{
				float a = rings[r].x, b = rings[r + 1].x, y0 = rings[r].y, y1 = rings[r + 1].y, ca = a * 0.2f, cb = b * 0.2f;
				for (int k = 0; k < 4; k++)
				{
					Vector3 o = k == 0 ? Vector3.forward : k == 1 ? Vector3.right : k == 2 ? Vector3.back : Vector3.left, s = new Vector3(o.z, 0f, -o.x);
					Vector3 lean = o * 0.2f + Vector3.down * (b - a) * 10f;
					m.Facet(Trim, lean, s, o * a - s * (a - ca) + Vector3.up * y0, o * a + s * (a - ca) + Vector3.up * y0, o * b + s * (b - cb) + Vector3.up * y1, o * b - s * (b - cb) + Vector3.up * y1);
					m.Facet(Trim, (o + s) * 0.2f + Vector3.down * (b - a) * 10f, s - o, o * a + s * (a - ca) + Vector3.up * y0, s * a + o * (a - ca) + Vector3.up * y0, s * b + o * (b - cb) + Vector3.up * y1, o * b + s * (b - cb) + Vector3.up * y1);
				}
			}
		}

		/// <summary>Where a pillar of eight sides snapped: askew, in steps, and rough, from its last whole height up.</summary>
		private static void Snapped(Mason m, float from, float radius, int seed)
		{
			const int Along = 3, Round = 8 * Along, Rings = 4;
			float lean = RockProfile.Hash(seed, 3, 71) * 6.28f;
			float Height(float x, float z)
			{
				float askew = (x * Mathf.Cos(lean) + z * Mathf.Sin(lean)) / radius, slab = askew * 1.6f + RockProfile.Noise(x * 5f + 7f, z * 5f + 3f, seed + 5) * 1.5f + 2f;
				float step = Mathf.Floor(slab) + RockProfile.Smooth(0.55f, 1f, slab - Mathf.Floor(slab));
				return from + 0.03f + Mathf.Clamp(step * 0.075f, 0f, 0.42f) + 0.035f * RockProfile.Noise(x * 16f, z * 16f, seed + 9);
			}
			var points = new List<Vector3>();
			for (int ring = 0; ring <= Rings; ring++)
			{
				for (int i = 0; i < Round; i++)
				{
					float a = (i / Along + 0.5f) * Mathf.PI * 0.25f, b = a + Mathf.PI * 0.25f, t = i % Along / (float)Along, reach = radius * ring / Rings;
					float x = Mathf.Lerp(Mathf.Cos(a), Mathf.Cos(b), t) * reach, z = Mathf.Lerp(Mathf.Sin(a), Mathf.Sin(b), t) * reach;
					points.Add(new Vector3(x, Height(x, z), z));
				}
			}
			var faces = new List<Vector3Int>();
			for (int ring = 0; ring < Rings; ring++)
			{
				for (int i = 0; i < Round; i++)
				{
					int a = ring * Round + i, b = ring * Round + (i + 1) % Round;
					if (ring > 0)
					{
						faces.Add(new Vector3Int(a, a + Round, b));
					}
					faces.Add(new Vector3Int(b, a + Round, b + Round));
				}
			}
			var placed = points.ConvertAll(p => m.At(p));
			m.Skin(Rubble, placed, faces, k => new Vector2(points[k].x, points[k].z), Vector3.up, crease: 32f);
			for (int i = 0; i < Round; i++)
			{
				Vector3 p = points[Rings * Round + i], q = points[Rings * Round + (i + 1) % Round];
				m.Facet(Trim, new Vector3(p.x + q.x, 0f, p.z + q.z), new Vector3(q.x - p.x, 0f, q.z - p.z), new Vector3(p.x, from, p.z), new Vector3(q.x, from, q.z), q, p);
			}
		}

		/// <summary>What is left of a pillar, and a drum of it lying by.</summary>
		private static KitPiece Stump(bool far, int variant)
		{
			var m = new Mason(DungeonRole.PillarBroken, "Pillar Broken " + (variant + 1), far);
			float high = variant == 0 ? 1.35f : 2.3f;
			m.Block(Trim, new Vector3(-0.56f, 0f, -0.56f), new Vector3(0.56f, 0.28f, 0.56f), 0f, Mason.Faces.All & ~Mason.Faces.Below);
			m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.52f, 0.28f), new Vector2(0.56f, 0.33f), new Vector2(0.56f, 0.38f), new Vector2(0.48f, 0.44f), new Vector2(0.42f, 0.6f) }, 8);
			m.Turn(Trim, Vector3.zero, new[] { new Vector2(0.415f, 0.6f), new Vector2(0.415f, high - 0.35f) }, 8);
			// The break: a rim that rises and falls about a rough heart.
			var rim = new Vector3[8];
			for (int i = 0; i < 8; i++)
			{
				float a = (i + 0.5f) * Mathf.PI * 0.25f;
				rim[i] = new Vector3(Mathf.Cos(a) * 0.415f, high - 0.35f + m.Random.Range(0.03f, 0.4f), Mathf.Sin(a) * 0.415f);
			}
			var heart = new Vector3(m.Random.Range(-0.1f, 0.1f), high - 0.15f, m.Random.Range(-0.1f, 0.1f));
			if (!m.Far)
			{
				Snapped(m, high - 0.35f, 0.415f, variant);
			}
			for (int i = 0; i < 8 && m.Far; i++)
			{
				Vector3 p = rim[i], q = rim[(i + 1) % 8], away = new Vector3(p.x + q.x, 0f, p.z + q.z);
				m.Facet(Trim, away, new Vector3(q.x - p.x, 0f, q.z - p.z), new Vector3(p.x, high - 0.35f, p.z), new Vector3(q.x, high - 0.35f, q.z), q, p);
				m.Facet(Rubble, Vector3.up, Vector3.right, p, q, heart);
			}
			// A drum on its side, half in the floor's dust.
			m.Stand(new Vector3(variant == 0 ? 0.35f : -0.4f, 0.36f, variant == 0 ? -1.05f : 1.0f), Vector3.up, new Vector3(0.94f, 0f, variant == 0 ? 0.34f : -0.34f), new Vector3(-0.34f, 0f, 0.94f));
			m.Turn(Trim, Vector3.down * 0.4f, new[] { new Vector2(0.39f, 0f), new Vector2(0.41f, 0.02f), new Vector2(0.41f, 0.72f), new Vector2(0.36f, 0.8f) }, 8, true, true);
			m.Home();
			for (int i = 0; i < 4; i++)
			{
				float size = m.Random.Range(0.12f, 0.28f), a = m.Random.Range(0f, 6.28f);
				m.Lump(Rubble, new Vector3(Mathf.Cos(a) * 0.85f, size * 0.2f, Mathf.Sin(a) * 0.85f), size);
			}
			m.Solid(-0.56f, 0.56f, 0f, 0.36f, -0.56f, 0.56f);
			m.Solid(-0.4f, 0.4f, 0f, high, -0.4f, 0.4f);
			return m.Piece;
		}

		// ── Stairs ────────────────────────────────────────────────────

		private const int Count = DungeonMesher.StepsPerFlight;
		private const float Run = DungeonPlan.CellSize * 2f / Count, Rise = Storey / Count;

		/// <summary>The slope a body walks up: through the middle of each step.</summary>
		internal static void Ramp(Mason m)
		{
			const float low = -Run * 0.5f, high = DungeonPlan.CellSize * 2f - Run * 0.5f, end = DungeonPlan.CellSize * 2f;
			Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
			m.SolidFace(P(-Half, 0f, low), P(Half, 0f, low), P(Half, Storey, high), P(-Half, Storey, high), new Vector3(0f, 2f, -1f));
			m.SolidFace(P(-Half, Storey, high), P(Half, Storey, high), P(Half, Storey, end), P(-Half, Storey, end), Vector3.up);
			m.SolidFace(P(-Half, 0f, end), P(Half, 0f, end), P(Half, Storey, end), P(-Half, Storey, end), Vector3.forward);
			for (int s = -1; s <= 1; s += 2)
			{
				m.SolidFace(P(s * Half, 0f, low), P(s * Half, 0f, end), P(s * Half, Storey, end), P(s * Half, Storey, high), Vector3.right * s);
			}
		}

		private static KitPiece Stair(bool far, bool worn)
		{
			var m = new Mason(DungeonRole.Stair, worn ? "Stair Worn" : "Stair", far);
			m.Piece.Worn = worn ? 0.9f : -0.4f;
			for (int i = 0; i < Count; i++)
			{
				float z0 = i * Run, y = (i + 1) * Rise, z1 = z0 + Run, nose = 0.03f, cut = 0.022f;
				if (m.Far)
				{
					m.Face(Steps, Vector3.up, Vector3.right, new Vector3(-Half, y, z0), new Vector3(Half, y, z0), new Vector3(Half, y, z1), new Vector3(-Half, y, z1));
					m.Face(Steps, Vector3.back, Vector3.right, new Vector3(-Half, y - Rise, z0), new Vector3(Half, y - Rise, z0), new Vector3(Half, y, z0), new Vector3(-Half, y, z0));
					continue;
				}
				// Trodden hollow along the middle when it is old.
				float joint = (i % 3 == 0 ? 0f : i % 3 == 1 ? -0.7f : 0.7f) + m.Random.Range(-0.12f, 0.12f);
				var xs = worn ? new[] { -Half, -0.9f + joint * 0.3f, 0.9f + joint * 0.3f, Half } : new[] { -Half, Half };
				float Dip(float x) => worn && Mathf.Abs(x) < 2f ? 0.028f : 0f;
				for (int k = 0; k + 1 < xs.Length; k++)
				{
					float a = xs[k], b = xs[k + 1], da = Dip(a), db = Dip(b);
					bool chip = worn && m.Random.Chance(0.06f);
					float c = chip ? 0.07f : cut;
					m.Facet(Steps, Vector3.up, Vector3.right, new Vector3(a, y - da, z0 - nose + c), new Vector3(b, y - db, z0 - nose + c), new Vector3(b, y - db * 0.4f, z1), new Vector3(a, y - da * 0.4f, z1));
					m.Facet(Steps, new Vector3(0f, 1f, -1f), Vector3.right, new Vector3(a, y - da - c, z0 - nose), new Vector3(b, y - db - c, z0 - nose), new Vector3(b, y - db, z0 - nose + c), new Vector3(a, y - da, z0 - nose + c));
					m.Facet(Steps, Vector3.back, Vector3.right, new Vector3(a, y - Rise - 0.03f, z0), new Vector3(b, y - Rise - 0.03f, z0), new Vector3(b, y - db - c, z0 - nose), new Vector3(a, y - da - c, z0 - nose));
					for (int s = -1; s <= 1; s += 2)
					{
						// The side of its nose, which stands out before the wall under it.
						float x = s < 0 ? a : b;
						if (Mathf.Abs(x) < Half)
						{
							continue;
						}
						Vector3 foot = new Vector3(x, y - Rise, z0), front = new Vector3(x, y - c, z0 - nose);
						if (c < nose)
						{
							m.Facet(Steps, Vector3.right * s, Vector3.forward, foot, front, new Vector3(x, y, z0 - nose + c), new Vector3(x, y, z0));
						}
						else
						{
							m.Facet(Steps, Vector3.right * s, Vector3.forward, foot, front, new Vector3(x, y - c + nose, z0));
						}
					}
				}
			}
			// A floor's edge lies a joint lower than the last step ends: from the landing one would look in under it.
			m.Face(Steps, Vector3.forward, Vector3.right, new Vector3(-Half, Storey - 0.08f, Run * Count), new Vector3(Half, Storey - 0.08f, Run * Count), new Vector3(Half, Storey, Run * Count), new Vector3(-Half, Storey, Run * Count));
			Ramp(m);
			return m.Piece;
		}

		/// <summary>The side of a flight, seen from the room beside it.</summary>
		private static KitPiece Flank(bool far, DungeonRole role, float s)
		{
			var m = new Mason(role, role.ToString(), far);
			float x = s * Half, deep = Run;
			// Under every step a strip of wall, so nothing of the flight is seen past its side.
			for (int i = 0; i < Count; i++)
			{
				float z0 = i * Run, y = (i + 1) * Rise;
				m.Face(Wall, Vector3.right * s, Vector3.forward, new Vector3(x, BuiltFrames.Sunk, z0), new Vector3(x, BuiltFrames.Sunk, z0 + deep), new Vector3(x, y, z0 + deep), new Vector3(x, y, z0));
			}
			// A string along the slope, standing out.
			float o = x + s * 0.07f, low = 0.34f, high = 0.02f;
			Vector3 P(float z, float drop, float at) => new Vector3(at, Mathf.Max(0f, (z + Run) * Storey / (Run * Count) - drop), z);
			float from = -0.02f, to = Run * Count - Run;
			for (int i = 0; i < 2; i++)
			{
				float a = Mathf.Lerp(from, to, i / 2f), b = Mathf.Lerp(from, to, (i + 1) / 2f);
				var along = new Vector3(0f, 1f, 2f);
				m.Facet(Trim, Vector3.right * s, along, P(a, low, o), P(b, low, o), P(b, high, o), P(a, high, o));
				m.Facet(Trim, Vector3.up, along, P(a, high, x), P(b, high, x), P(b, high, o), P(a, high, o));
				// It stands over the backs of the steps, and is seen from the flight as well.
				m.Facet(Trim, Vector3.left * s, along, P(a, low, x), P(b, low, x), P(b, high, x), P(a, high, x));
				m.Facet(Trim, Vector3.down, along, P(a, low, x), P(b, low, x), P(b, low, o), P(a, low, o));
			}
			m.Facet(Trim, Vector3.back, Vector3.right, P(from, low, x), P(from, high, x), P(from, high, o), P(from, low, o));
			m.Facet(Trim, Vector3.forward, Vector3.right, P(to, low, x), P(to, high, x), P(to, high, o), P(to, low, o));
			return m.Piece;
		}

		private static KitPiece StairBack(bool far)
		{
			var m = new Mason(DungeonRole.StairBack, "Stair Back", far);
			float z = Run * Count;
			// Seen from beyond the flight's high end, under the landing.
			m.Stand(new Vector3(0f, 0f, z), Vector3.left, Vector3.up, Vector3.back);
			m.Plane(Wall, -Half, Half, 0f, Storey, 0f);
			m.Moulding(Trim, -Half, Half, new[] { new Vector2(-0.1f, 0f), new Vector2(-0.1f, 0.24f), new Vector2(-0.05f, 0.3f), new Vector2(-0.05f, 0.34f), new Vector2(0f, 0.4f) }, true, true);
			m.Moulding(Trim, -Half, Half, new[] { new Vector2(0f, 4.2f), new Vector2(-0.09f, 4.32f), new Vector2(-0.09f, 4.5f) }, true, true);
			m.Home();
			return m.Piece;
		}

		private static KitPiece StairRail(bool far, DungeonRole role, float s)
		{
			var m = new Mason(role, role.ToString(), far);
			// Its own frame leans with the flight: Y stays upright, Z climbs.
			const float slope = Storey / (DungeonPlan.CellSize * 2f);
			float x = s * (Half - 0.15f), w = 0.11f, top = DungeonMesher.RailHeight + 0.1f;
			Vector3 L(float px, float y, float z) => new Vector3(px, y + (z + Half) * slope + Rise * 0.5f, z);
			void Bar(float y0, float y1, float half, float bevel, bool over)
			{
				var way = new Vector3(0f, slope, 1f);
				float a = -Half, b = Half;
				for (int e = -1; e <= 1; e += 2)
				{
					m.Facet(Trim, Vector3.right * e, way, L(x + e * half, y0, a), L(x + e * half, y0, b), L(x + e * half, y1 - bevel, b), L(x + e * half, y1 - bevel, a));
					m.Facet(Trim, new Vector3(e, 1f, 0f), way, L(x + e * half, y1 - bevel, a), L(x + e * half, y1 - bevel, b), L(x + e * (half - bevel), y1, b), L(x + e * (half - bevel), y1, a));
					float z = e < 0 ? a : b;
					m.Facet(Trim, Vector3.forward * e, Vector3.right, L(x - half, y0, z), L(x + half, y0, z), L(x + half, y1 - bevel, z), L(x + half - bevel, y1, z), L(x - half + bevel, y1, z), L(x - half, y1 - bevel, z));
				}
				m.Facet(Trim, Vector3.up, way, L(x - half + bevel, y1, a), L(x + half - bevel, y1, a), L(x + half - bevel, y1, b), L(x - half + bevel, y1, b));
				if (over)
				{
					m.Facet(Trim, Vector3.down, way, L(x - half, y0, a), L(x + half, y0, a), L(x + half, y0, b), L(x - half, y0, b));
				}
			}
			Bar(-0.35f, 0.2f, w, 0.02f, false);
			Bar(top - 0.14f, top, w + 0.02f, 0.03f, true);
			for (int i = 0; i < 10; i++)
			{
				float z = -Half + (i + 0.5f) * DungeonPlan.CellSize / 10f;
				BuiltFloors.Baluster(m, L(x, 0.12f, z), top - 0.2f);
			}
			// A thin slope of its own: steep enough on top that nobody stands on it.
			for (int e = -1; e <= 1; e += 2)
			{
				m.SolidFace(L(x + e * w, -0.3f, -Half), L(x + e * w, -0.3f, Half), L(x + e * w, top, Half), L(x + e * w, top, -Half), Vector3.right * e);
				float z = e * Half;
				m.SolidFace(L(x - w, -0.3f, z), L(x + w, -0.3f, z), L(x + w, top, z), L(x - w, top, z), Vector3.forward * e);
			}
			m.SolidFace(L(x - w, top, -Half), L(x + w, top, -Half), L(x + w, top, Half), L(x - w, top, Half), Vector3.up);
			return m.Piece;
		}
	}
}
#endif
