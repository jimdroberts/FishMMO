#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The ground of open country, where it has fallen in, the ways up to higher ground and what stands along its edges.</summary>
	/// <remarks>
	/// Ground swells and dips by a hand at most and is walked level: what is solid stays flat, and every piece of it ends on
	/// one line, a hair over the walls and posts of a storey below, whose heads reach half a metre into the cells over them.
	/// </remarks>
	internal static class OpenGround
	{
		private const DungeonSurface Ground = DungeonSurface.Floor, Rubble = DungeonSurface.Rubble, Steps = DungeonSurface.Steps, Wall = DungeonSurface.Wall, Wood = DungeonSurface.Wood;
		private const float Half = DungeonPlan.CellSize * 0.5f, Storey = DungeonPlan.StoreyHeight, Step = RockProfile.Step, Edge = -0.008f, Run = DungeonPlan.CellSize * 2f, Slope = Storey / Run;

		public static IEnumerable<KitPiece> All(bool far)
		{
			yield return Ground_(far, "Ground Even", 1.3f, 0);
			yield return Ground_(far, "Ground Rolling", 1.2f, 1);
			yield return Ground_(far, "Ground Trodden", 0.8f, 2);
			yield return Ground_(far, "Ground Stones", 0.8f, 3);
			yield return Ground_(far, "Ground Outcrop", 0.45f, 4);
			yield return Sunk(far, 0);
			yield return Sunk(far, 1);
			yield return Parapet(far, 0);
			yield return Parapet(far, 1);
			yield return HewnStair(far);
			yield return LogStair(far);
			for (int s = -1; s <= 1; s += 2)
			{
				yield return Flank(far, s);
				yield return SlopeParapet(far, s);
			}
		}

		private static Mason Begin(bool far, DungeonRole role, string name, float weight, out DungeonRandom random)
		{
			var m = new Mason(role, "Open " + name, far);
			m.Piece.Weight = weight;
			random = new DungeonRandom(OpenCliffs.SeedOf(m.Piece.Name));
			return m;
		}

		// ── Ground ────────────────────────────────────────────────────

		private static KitPiece Ground_(bool far, string name, float weight, int kind)
		{
			Mason m = Begin(far, DungeonRole.Floor, name, weight, out DungeonRandom random);
			int salt = (int)(random.NextULong() & 0xFFFF);
			if (m.Far)
			{
				m.Face(Ground, Vector3.up, Vector3.right, new Vector3(-Half, Edge, -Half), new Vector3(Half, Edge, -Half), new Vector3(Half, Edge, Half), new Vector3(-Half, Edge, Half));
			}
			else
			{
				const int n = 8;
				float turn = random.Range(0f, Mathf.PI);
				var lies = new float[n + 1, n + 1];
				var at = new Vector2[n + 1, n + 1];
				for (int j = 0; j <= n; j++)
				{
					for (int i = 0; i <= n; i++)
					{
						bool end = i == 0 || j == 0 || i == n || j == n;
						float x = i * Step - Half + (end ? 0f : random.Range(-0.14f, 0.14f)), z = j * Step - Half + (end ? 0f : random.Range(-0.14f, 0.14f));
						float wide = RockProfile.Noise(x * 0.55f + 7f, z * 0.55f, salt), fine = RockProfile.Noise(x * 1.5f, z * 1.5f, salt + 1), h;
						switch (kind)
						{
							case 1: h = -0.05f + 0.17f * RockProfile.Smooth(0.25f, 0.8f, wide) + 0.04f * (fine - 0.5f); break;
							// A path, worn hollow, wandering through.
							case 2: h = 0.05f * wide + 0.03f * (fine - 0.5f) - 0.075f * RockProfile.Smooth(0.95f, 0.3f, Mathf.Abs(x * Mathf.Cos(turn) + z * Mathf.Sin(turn) + 0.6f * Mathf.Sin(z + x))); break;
							default: h = -0.03f + 0.08f * wide + 0.05f * (fine - 0.5f); break;
						}
						bool near = i == 1 || j == 1 || i == n - 1 || j == n - 1;
						lies[i, j] = end ? Edge : Mathf.Clamp(h, near ? 0.004f : -0.075f, 0.085f);
						at[i, j] = new Vector2(x, z);
					}
				}
				m.Sheet(Ground, n, n, (i, j) => new Vector3(at[i, j].x, lies[i, j], at[i, j].y), (i, j) => at[i, j], Vector3.up, (i, j) => i == 0 || j == 0 || i == n || j == n ? Vector3.up : Vector3.zero);
				int stones = kind == 3 ? 7 : kind == 4 ? 4 : 2;
				for (int k = 0; k < stones; k++)
				{
					float size = kind == 4 ? random.Range(0.55f, 0.95f) : kind == 3 ? random.Range(0.18f, 0.5f) : random.Range(0.08f, 0.2f);
					float reach = 2.35f - size, a = (k + random.Range(0.1f, 0.9f)) / stones * Mathf.PI * 2f, r = random.Range(0.35f, 1f) * reach;
					Flag(m, random, new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r), size, random.Range(0.05f, 0.09f));
				}
			}
			m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
			return m.Piece;
		}

		/// <summary>A stone the ground has grown up round: its worn top, and its edges going down.</summary>
		private static void Flag(Mason m, DungeonRandom random, Vector2 middle, float size, float high)
		{
			const int n = 6;
			var top = new Vector3[n];
			var foot = new Vector3[n];
			float turn = random.Range(0f, 1f), lean = random.Range(-0.02f, 0.02f);
			for (int i = 0; i < n; i++)
			{
				float a = (i + turn + random.Range(-0.25f, 0.25f)) * Mathf.PI * 2f / n, r = size * random.Range(0.75f, 1.05f);
				var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
				top[i] = new Vector3(middle.x, high + lean * way.x, middle.y) + way * (r * 0.84f);
				foot[i] = new Vector3(middle.x, -0.09f, middle.y) + way * (r + 0.07f);
			}
			m.Paint = new Vector2(random.Range(0f, 2f), random.Range(0f, 2f));
			m.Facet(Rubble, Vector3.up, Vector3.right, top);
			for (int i = 0; i < n; i++)
			{
				int j = (i + 1) % n;
				Vector3 away = (foot[i] + foot[j]) * 0.5f - new Vector3(middle.x, 0f, middle.y);
				m.Facet(Rubble, new Vector3(away.x, 0.4f, away.z), Vector3.right, foot[i], foot[j], top[j], top[i]);
			}
			m.Paint = Vector2.zero;
		}

		/// <summary>Ground fallen in over a hollow: it sags to the edge of the hole, and roots hang out of what is left.</summary>
		private static KitPiece Sunk(bool far, int variant)
		{
			Mason m = Begin(far, DungeonRole.BrokenFloor, "Fallen Ground " + (variant + 1), 1f, out DungeonRandom random);
			const int n = KitShapes.HoleSides;
			// All its points from afar too: with fewer one sees past its edge from below, beside the ceiling's hole.
			const int by = 1, wide = n;
			var mid = new float[wide];
			var rim = new float[wide];
			var belly = new float[wide];
			for (int i = 0; i < wide; i++)
			{
				mid[i] = random.Range(0.004f, 0.07f);
				rim[i] = random.Range(-0.075f, -0.035f);
				belly[i] = random.Range(1f, 1.13f);
			}
			m.Sheet(Ground, wide, m.Far ? 1 : 2, (i, j) =>
			{
				Vector2 hole = KitShapes.Hole(i * by), edge = KitShapes.Rim(i * by);
				if (j == (m.Far ? 1 : 2))
				{
					return new Vector3(edge.x, Edge, edge.y);
				}
				Vector2 p = j == 0 ? hole : Vector2.Lerp(hole, edge, 0.4f);
				return new Vector3(p.x, j == 0 ? rim[i % wide] : mid[i % wide], p.y);
			}, (i, j) =>
			{
				Vector2 hole = KitShapes.Hole(i * by), edge = KitShapes.Rim(i * by);
				return j == 0 ? hole : j == 1 && !m.Far ? Vector2.Lerp(hole, edge, 0.4f) : edge;
			}, Vector3.up, (i, j) => j == (m.Far ? 1 : 2) ? Vector3.up : Vector3.zero);
			for (int i = 0; i < wide; i++)
			{
				int k = (i + 1) % wide;
				Vector2 a = KitShapes.Hole(i * by), b = KitShapes.Hole((i + 1) * by), a1 = a * belly[i], b1 = b * belly[k];
				var toward = new Vector3(-a.x - b.x, 0f, -a.y - b.y);
				var along = new Vector3(b.x - a.x, 0f, b.y - a.y);
				Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
				if (m.Far)
				{
					m.Facet(Rubble, toward, along, V(a, rim[i]), V(b, rim[k]), V(b, -DungeonMesher.Slab), V(a, -DungeonMesher.Slab));
					continue;
				}
				m.Facet(Rubble, toward + Vector3.down * 0.3f, along, V(a, rim[i]), V(b, rim[k]), V(b1, -0.24f), V(a1, -0.24f));
				m.Facet(Rubble, toward, along, V(a1, -0.24f), V(b1, -0.24f), V(b, -DungeonMesher.Slab), V(a, -DungeonMesher.Slab));
			}
			for (int i = 0; i < 5 && !m.Far; i++)
			{
				float a = (i + random.Range(0.1f, 0.8f)) * Mathf.PI * 0.4f + variant * 0.5f;
				Vector2 from = KitShapes.Hole(Mathf.RoundToInt(a / (Mathf.PI * 2f) * n)) * 1.04f;
				Vector3 at = new Vector3(from.x, -0.12f, from.y), way = new Vector3(-from.x, 0f, -from.y).normalized, side = new Vector3(-way.z, 0f, way.x);
				float swing = random.Range(-0.1f, 0.1f), length = random.Range(0.2f, 0.39f);
				OpenRoots.Along(m, Wood, new[] { at, at + way * 0.07f + Vector3.down * (length * 0.3f) + side * swing, at + way * 0.02f + Vector3.down * length + side * swing * 2f }, new[] { 0.035f, 0.025f, 0.004f }, 4);
			}
			for (int i = 0; i < (variant == 0 ? 3 : 5); i++)
			{
				float a = random.Range(0f, 6.28f), size = random.Range(0.12f, 0.24f);
				Flag(m, random, new Vector2(Mathf.Cos(a) * 2.22f, Mathf.Sin(a) * 2.22f), size, 0.08f);
			}
			KitShapes.HoleSolid(m, 0f, -DungeonMesher.Slab, false);
			return m.Piece;
		}

		// ── Along edges ───────────────────────────────────────────────

		/// <summary>A rough stone between two corners: every corner of it knocked in a little.</summary>
		internal static void Stone(Mason m, DungeonRandom random, DungeonSurface surface, Vector3 low, Vector3 high, float rough = 0.16f, Func<Vector3, Vector3> bend = null, bool footed = false)
		{
			var p = new Vector3[8];
			Vector3 size = high - low;
			for (int i = 0; i < 8; i++)
			{
				var q = new Vector3((i & 1) == 0 ? low.x : high.x, (i & 2) == 0 ? low.y : high.y, (i & 4) == 0 ? low.z : high.z);
				float more = (i & 2) == 0 ? 0.5f : 1f;
				q.x += ((i & 1) == 0 ? 1f : -1f) * size.x * random.Range(0f, rough) * more;
				q.y -= (i & 2) == 0 ? 0f : size.y * random.Range(0f, rough);
				q.z += ((i & 4) == 0 ? 1f : -1f) * size.z * random.Range(0f, rough) * more;
				p[i] = bend != null ? bend(q) : q;
			}
			Vector3 middle = (p[0] + p[7]) * 0.5f;
			m.Paint = new Vector2(random.Range(0f, 2f), random.Range(0f, 2f));
			if (!m.Far)
			{
				m.Broken(surface, p, middle, Mathf.Min(size.x, Mathf.Min(size.y, size.z)), Mathf.RoundToInt(m.Paint.x * 4096f), 3, 0.42f);
				m.Paint = Vector2.zero;
				return;
			}
			void Side(int a, int b, int c, int d, Vector3 along)
			{
				Vector3 toward = (p[a] + p[b] + p[c] + p[d]) * 0.25f - middle;
				m.Facet(surface, toward, along, p[a], p[b], p[c]);
				m.Facet(surface, toward, along, p[a], p[c], p[d]);
			}
			Side(0, 1, 3, 2, Vector3.right);
			Side(4, 5, 7, 6, Vector3.right);
			Side(0, 4, 6, 2, Vector3.forward);
			Side(1, 5, 7, 3, Vector3.forward);
			Side(2, 3, 7, 6, Vector3.right);
			if (footed)
			{
				Side(0, 1, 5, 4, Vector3.right);
			}
			m.Paint = Vector2.zero;
		}

		/// <summary>Stones piled along a line: two courses, the upper one set over the joints and here and there a gap in it.</summary>
		private static void Pile(Mason m, DungeonRandom random, float z0, float z1, float top, Func<Vector3, Vector3> bend)
		{
			for (int row = 0; row < 2; row++)
			{
				float low = row == 0 ? -0.1f : top * 0.47f, high = row == 0 ? top * 0.52f : top, x = -Half;
				int k = 0;
				while (x < Half - 0.01f)
				{
					float w = m.Far ? 1.25f : random.Range(0.55f, 0.95f);
					w = x + w > Half - 0.4f ? Half - x : w;
					float shift = row == 1 && k == 0 && !m.Far ? 0.3f : 0f, tall = row == 0 ? random.Range(-0.05f, 0.04f) : random.Range(-0.22f, 0.06f), thin = random.Range(0f, 0.05f);
					Stone(m, random, Rubble, new Vector3(x, low, z0 + thin + row * 0.02f), new Vector3(x + w + shift, high + tall, z1 - random.Range(0f, 0.04f)), 0.13f, bend, row == 1);
					x += w + shift;
					k++;
				}
			}
		}

		private static KitPiece Parapet(bool far, int variant)
		{
			Mason m = Begin(far, DungeonRole.Railing, variant == 0 ? "Parapet Piled Stones" : "Parapet Bank", 1f, out DungeonRandom random);
			const float z0 = -0.4f, z1 = -0.01f, top = DungeonMesher.RailHeight;
			if (variant == 0)
			{
				Pile(m, random, z0, z1, top, null);
			}
			else
			{
				// A ridge the ground has crept up, with stones along the top of it.
				int n = m.Far ? 4 : 8;
				var tall = new float[n + 1];
				for (int i = 0; i <= n; i++)
				{
					tall[i] = i == 0 || i == n ? 0.55f : random.Range(0.42f, 0.72f);
				}
				m.Sheet(Ground, n, 3, (i, j) =>
				{
					float x = Mathf.Lerp(-Half, Half, i / (float)n), h = tall[i];
					return j == 0 ? new Vector3(x, Edge, -0.43f) : j == 1 ? new Vector3(x, h * 0.85f, -0.34f) : j == 2 ? new Vector3(x, h, -0.12f) : new Vector3(x, Edge, 0.03f);
				}, (i, j) => new Vector2(Mathf.Lerp(-Half, Half, i / (float)n), j * 0.4f), new Vector3(0f, 1f, -0.4f), crease: 80f);
				// Where a flight comes up the next one is missing.
				for (int e = -1; e <= 1; e += 2)
				{
					m.Face(Ground, Vector3.right * e, Vector3.forward, new Vector3(e * Half, Edge, -0.43f), new Vector3(e * Half, tall[0] * 0.85f, -0.34f), new Vector3(e * Half, tall[0], -0.12f), new Vector3(e * Half, Edge, 0.03f));
				}
				for (int i = 0; i < (m.Far ? 3 : 6); i++)
				{
					float w = m.Far ? 1.5f : random.Range(0.55f, 0.82f), x = -Half + (i + 0.5f) * 5f / (m.Far ? 3 : 6);
					Stone(m, random, Rubble, new Vector3(Mathf.Max(-Half, x - w * 0.5f), 0.3f, -0.36f), new Vector3(Mathf.Min(Half, x + w * 0.5f), random.Range(0.86f, 1.12f), -0.04f), 0.2f);
				}
			}
			m.Solid(-Half, Half, 0f, top, -0.34f, -0.04f);
			return m.Piece;
		}

		// ── Ways up ───────────────────────────────────────────────────

		/// <summary>Steps hewn out of the rock and trodden for ages: one sheet, no two steps alike.</summary>
		internal static KitPiece HewnStair(bool far, bool laid = false)
		{
			Mason m = Begin(far, DungeonRole.Stair, laid ? "Masonry Stair Trodden" : "Stair Hewn", 1f, out DungeonRandom random);
			m.Piece.Shape = laid ? KitShape.Masonry : KitShape.Usual;
			// Laid steps are straight: only feet have worn them.
			float bent = laid ? 0f : 1f;
			int count = DungeonMesher.StepsPerFlight, nu = m.Far ? 1 : 5;
			float run = Run / count, rise = Storey / count;
			var x = new float[nu + 1, count];
			var y = new float[nu + 1, count];
			var z = new float[nu + 1, count];
			for (int k = 0; k < count; k++)
			{
				for (int i = 0; i <= nu; i++)
				{
					bool end = i == 0 || i == nu;
					float u = i / (float)nu * 2f - 1f;
					x[i, k] = u * Half + (end ? 0f : random.Range(-0.2f, 0.2f) * bent);
					// Hollow where the most feet go.
					y[i, k] = (k + 1) * rise + (m.Far ? 0f : random.Range(-0.02f, 0.025f) * bent - 0.03f * (1f - u * u));
					z[i, k] = k * run + (k == 0 || m.Far ? 0f : random.Range(-0.06f, 0.05f) * bent);
				}
			}
			m.Sheet(Steps, nu, count * 2, (i, j) =>
			{
				int k = j / 2;
				if (j == count * 2)
				{
					return new Vector3(x[i, count - 1], Storey + Edge, Run);
				}
				return (j & 1) == 0 ? new Vector3(x[i, k], k == 0 ? -0.05f : y[i, k - 1] - 0.004f, z[i, k]) : new Vector3(x[i, k], y[i, k], z[i, k] + (m.Far ? 0f : 0.025f));
			}, (i, j) => new Vector2(x[i, Mathf.Min(count - 1, j / 2)], j * (run + rise) * 0.5f), new Vector3(0f, 2f, -1f), crease: 30f);
			for (int i = 0; i < 5; i++)
			{
				int k = 2 + i * 5;
				float size = random.Range(0.16f, 0.3f), side = (i & 1) == 0 ? -1f : 1f;
				m.Lump(Rubble, new Vector3(side * random.Range(2f, 2.3f), k * rise + size * 0.1f, k * run - 0.1f), size);
			}
			BuiltPosts.Ramp(m);
			return m.Piece;
		}

		/// <summary>A trodden way up, held by logs laid across it.</summary>
		private static KitPiece LogStair(bool far)
		{
			Mason m = Begin(far, DungeonRole.Stair, "Stair Logs", 0.8f, out DungeonRandom random);
			const int count = 12;
			const float run = Run / count, rise = Storey / count, lift = 0.15f;
			int nu = m.Far ? 1 : 4;
			// Along each piece: behind its log, in its middle, and at the foot of the next log.
			int rows = m.Far ? count : count * 2;
			float Lie(int j)
			{
				if (m.Far)
				{
					return j * rise;
				}
				int k = j / 2;
				return (j & 1) == 0 ? k * rise + (j == rows ? 0f : lift * 0.6f) : k * rise + lift * 0.7f + (rise - lift) * 0.5f;
			}
			var off = new float[nu + 1, rows + 1];
			for (int j = 0; j <= rows; j++)
			{
				for (int i = 0; i <= nu; i++)
				{
					off[i, j] = j == rows || m.Far ? 0f : random.Range(-0.04f, 0.03f) - (i > 0 && i < nu ? 0.03f : 0f);
				}
			}
			m.Sheet(Steps, nu, rows, (i, j) => new Vector3(Mathf.Lerp(-Half, Half, i / (float)nu), j == 0 ? Edge : Lie(j) + off[i, j] + (j == rows ? Edge : 0f), Run * j / rows), (i, j) => new Vector2(Mathf.Lerp(-Half, Half, i / (float)nu), Run * j / rows), new Vector3(0f, 2f, -1f));
			for (int k = 0; k < count && !m.Far; k++)
			{
				float r = random.Range(0.085f, 0.11f), y = k * rise + lift - r * 0.9f, z = k * run + (k == 0 ? 0.1f : 0f), a = random.Range(-0.04f, 0.04f), b = random.Range(-0.03f, 0.03f);
				OpenRoots.Along(m, Wood, new[] { new Vector3(-Half + random.Range(0f, 0.25f), y + b, z - a), new Vector3(0f, y, z), new Vector3(Half - random.Range(0f, 0.25f), y - b, z + a) }, new[] { r, r * 0.96f, r * 0.92f }, 6, true);
			}
			BuiltPosts.Ramp(m);
			return m.Piece;
		}

		/// <summary>The side of a way up: rock from the ground to a rough kerb over the ends of its steps.</summary>
		private static KitPiece Flank(bool far, int s)
		{
			Mason m = Begin(far, s < 0 ? DungeonRole.StairFlankLeft : DungeonRole.StairFlankRight, s < 0 ? "Flank Left" : "Flank Right", 1f, out DungeonRandom random);
			int nu = m.Far ? 4 : 16;
			var bulge = new float[nu + 1, 5];
			var tall = new float[nu + 1];
			for (int i = 0; i <= nu; i++)
			{
				// As high as the steps' front edges stand over the slope, or their open ends show.
				tall[i] = m.Far ? 0.22f : random.Range(0.18f, 0.3f);
				for (int j = 0; j < 5; j++)
				{
					bulge[i, j] = m.Far ? 0.1f : random.Range(0f, 0.2f);
				}
			}
			m.Sheet(Wall, nu, 4, (i, j) =>
			{
				float t = i / (float)nu, z = t * Run, over = Mathf.Min(Storey, z * Slope), h = over + tall[i];
				bool end = i == 0 || i == nu;
				switch (j)
				{
					// From the ground up the outside, over the kerb and down its inner side behind the steps' ends.
					case 0: return new Vector3(s * (Half + (end ? 0.02f : 0.14f + bulge[i, 0])), -0.05f, z);
					case 1: return new Vector3(s * (Half + (end ? 0.02f : 0.05f + bulge[i, 1])), h * 0.5f, z);
					case 2: return new Vector3(s * (Half + (end ? 0.02f : 0.02f + bulge[i, 2] * 0.5f)), h - 0.04f, z);
					case 3: return new Vector3(s * (Half - 0.14f - bulge[i, 3] * 0.5f), h, z);
					default: return new Vector3(s * (Half - 0.24f - bulge[i, 4] * 0.5f), over - 0.25f, z);
				}
			}, (i, j) => new Vector2(s < 0 ? -i / (float)nu * Run : i / (float)nu * Run, j == 0 ? 0f : j == 1 ? (Mathf.Min(Storey, i / (float)nu * Storey) + tall[i]) * 0.5f : i / (float)nu * Storey + (j - 2) * 0.25f), new Vector3(s, 0.3f, 0f), crease: 34f);
			// Its two ends, seen from the ground it leads to and from the ground it comes from.
			float head = Storey + tall[nu];
			m.Facet(Wall, Vector3.back, Vector3.right, new Vector3(s * (Half + 0.02f), -0.05f, 0f), new Vector3(s * (Half + 0.02f), tall[0] - 0.04f, 0f), new Vector3(s * (Half - 0.14f - bulge[0, 3] * 0.5f), tall[0], 0f), new Vector3(s * (Half - 0.24f - bulge[0, 4] * 0.5f), -0.25f, 0f));
			m.Facet(Wall, Vector3.forward, Vector3.right, new Vector3(s * (Half + 0.02f), Storey - 0.25f, Run), new Vector3(s * (Half + 0.02f), head - 0.04f, Run), new Vector3(s * (Half - 0.14f - bulge[nu, 3] * 0.5f), head, Run), new Vector3(s * (Half - 0.24f - bulge[nu, 4] * 0.5f), Storey - 0.25f, Run));
			return m.Piece;
		}

		/// <summary>Stones piled along the side of a way up.</summary>
		private static KitPiece SlopeParapet(bool far, int s)
		{
			Mason m = Begin(far, s < 0 ? DungeonRole.StairRailLeft : DungeonRole.StairRailRight, s < 0 ? "Slope Stones Left" : "Slope Stones Right", 1f, out DungeonRandom random);
			float x = s * (Half - 0.2f), top = DungeonMesher.RailHeight;
			// Along the pile's own X runs the slope's Z.
			Vector3 Bend(Vector3 p) => new Vector3(x + p.z, p.y + (p.x + Half) * Slope, p.x);
			Pile(m, random, -0.2f, 0.18f, top, Bend);
			const float w = 0.12f;
			Vector3 L(float px, float y, float z) => new Vector3(px, y + (z + Half) * Slope, z);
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
