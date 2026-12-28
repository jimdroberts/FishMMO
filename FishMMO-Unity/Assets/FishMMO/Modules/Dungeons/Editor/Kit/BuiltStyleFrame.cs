#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Dungeons.BuiltFrames;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What carries each style of building: its pillars, its beams and what they lie on, its ceilings.</summary>
	internal static partial class BuiltStyleParts
	{
		private static Vector2 V(float r, float y) => new Vector2(r, y);

		/// <summary>A turned shaft; from afar only its foot, its waist and its head.</summary>
		private static void Turned(Mason m, DungeonSurface surface, List<Vector2> line, int sides, bool smooth = true)
		{
			if (!m.Far)
			{
				m.Turn(surface, Vector3.zero, line, sides, smooth: smooth);
				return;
			}
			var few = new List<Vector2> { line[0], line[line.Count - 1] };
			if (line.Count > 4)
			{
				few.Insert(1, line[line.Count / 2]);
			}
			m.Turn(surface, Vector3.zero, few, 6);
		}

		private static KitPiece Pillar(BuiltStyle style, bool far, BuiltWalls.Height height, int kind)
		{
			Mason m = Begin(far, style.Shape, DungeonRole.Pillar, height, $"Pillar {kind + 1}", kind == 0 ? 1f : 0.7f);
			float top = height.Top;
			switch (style.Shape)
			{
				case KitShape.Adobe:
					if (kind == 0)
					{
						Earthen(m, height);
					}
					else
					{
						Trunk(m, height, 0.3f);
					}
					break;
				case KitShape.Regolith:
					Roped(m, height, kind);
					break;
				case KitShape.Rough:
					Stacked(m, height, kind);
					break;
				case KitShape.Temple:
					if (kind == 0)
					{
						Papyrus(m, height);
					}
					else
					{
						Sunk(m, height);
					}
					break;
				case KitShape.Palace:
					Column(m, height, kind);
					break;
				default:
					if (Flows(style.Shape))
					{
						Set(m, height, kind);
					}
					else
					{
						Bundled(m, height, style.Shape, kind);
					}
					break;
			}
			if (height.Foot)
			{
				m.Solid(-0.52f, 0.52f, 0f, 0.3f, -0.52f, 0.52f);
			}
			m.Solid(-0.39f, 0.39f, 0f, top, -0.39f, 0.39f);
			return m.Piece;
		}

		/// <summary>Earth, fat at its foot, under a bracket of timber that carries both ways.</summary>
		private static void Earthen(Mason m, BuiltWalls.Height height)
		{
			float top = height.Top;
			var line = new List<Vector2>();
			line.AddRange(height.Foot ? new[] { V(0.56f, 0f), V(0.53f, 0.3f), V(0.44f, 0.8f), V(0.4f, 1.5f) } : new[] { V(0.4f, 0f) });
			line.Add(V(0.4f, height.Crown ? top - 0.42f : top));
			Turned(m, Wall, line, 12);
			for (int k = 0; k < 2 && height.Crown; k++)
			{
				m.Turned(Vector3.zero, k * 90f);
				m.Block(Wood, new Vector3(-0.94f, top - 0.2f - k * 0.004f, -0.15f), new Vector3(0.94f, top, 0.15f), 0.02f, Mason.Faces.All & ~Mason.Faces.Over);
				m.Block(Wood, new Vector3(-0.62f, top - 0.42f - k * 0.004f, -0.145f), new Vector3(0.62f, top - 0.2f, 0.145f), 0.03f, Mason.Faces.All & ~Mason.Faces.Over);
			}
			m.Home();
		}

		/// <summary>A tree with its bark off, on a stone.</summary>
		private static void Trunk(Mason m, BuiltWalls.Height height, float r)
		{
			float top = height.Top, foot = height.Foot ? 0.3f : 0f;
			if (height.Foot)
			{
				m.Turn(Trim, Vector3.zero, new[] { V(0.52f, 0f), V(0.5f, 0.2f), V(0.38f, 0.3f) }, m.Far ? 5 : 9, head: true);
			}
			var line = new List<Vector2>();
			for (int i = 0; i <= 4; i++)
			{
				line.Add(V(r + (i == 0 || i == 4 ? 0f : m.Random.Range(-0.02f, 0.03f)), Mathf.Lerp(foot, top, i / 4f)));
			}
			Turned(m, Wood, line, 9);
			if (height.Crown)
			{
				m.Block(Wood, new Vector3(-0.94f, top - 0.24f, -0.16f), new Vector3(0.94f, top, 0.16f), 0.03f, Mason.Faces.All & ~Mason.Faces.Over);
			}
		}

		/// <summary>Ropes of dust, one on the other, spreading at both ends.</summary>
		private static void Roped(Mason m, BuiltWalls.Height height, int kind)
		{
			var line = new List<Vector2>();
			int n = Mathf.RoundToInt(height.Top / 0.5f);
			for (int i = 0; i <= n; i++)
			{
				float y = height.Top * i / n, swell = (height.Foot ? Mathf.Max(0f, 0.2f - y * 0.2f) : 0f) + (height.Crown ? Mathf.Max(0f, 0.2f - (height.Top - y) * 0.2f) : 0f);
				line.Add(V(0.37f + swell, y));
				if (i < n)
				{
					line.Add(V(0.42f + swell, y + height.Top / n * 0.5f));
				}
			}
			Turned(m, Wall, line, kind == 0 ? 12 : 8, kind == 0);
		}

		/// <summary>Round stones one on the other, or square ones, each turned a little.</summary>
		private static void Stacked(Mason m, BuiltWalls.Height height, int kind)
		{
			float top = height.Top, y = height.Foot ? 0.24f : 0f, end = height.Crown ? top - 0.26f : top;
			if (height.Foot)
			{
				m.Block(Trim, new Vector3(-0.54f, 0f, -0.52f), new Vector3(0.52f, 0.24f, 0.55f), 0.05f, Mason.Faces.All & ~Mason.Faces.Below);
			}
			if (height.Crown)
			{
				m.Block(Trim, new Vector3(-0.6f, top - 0.26f, -0.55f), new Vector3(0.57f, top, 0.6f), 0.05f, Mason.Faces.All & ~Mason.Faces.Over);
			}
			int sides = kind == 0 ? 9 : 4;
			float wide = kind == 0 ? 0.44f : 0.55f;
			if (m.Far)
			{
				m.Turn(Trim, Vector3.zero, new[] { V(wide, y), V(wide, end) }, kind == 0 ? 6 : 4);
				return;
			}
			while (y < end - 0.01f)
			{
				float next = Mathf.Min(end, y + m.Random.Range(0.36f, 0.72f)), r = wide + m.Random.Range(-0.03f, 0.03f), cut = 0.045f;
				next = end - next < 0.3f ? end : next;
				m.Paint = new Vector2(m.Random.Range(0f, 2f), m.Random.Range(0f, 2f));
				m.Turn(Trim, new Vector3(m.Random.Range(-0.02f, 0.02f), 0f, m.Random.Range(-0.02f, 0.02f)), new[] { V(r - 0.05f, y), V(r, y + cut), V(r, next - cut), V(r - 0.05f, next) }, sides, true, true, twist: 0.5f + m.Random.Range(-0.06f, 0.06f));
				y = next;
			}
			m.Paint = Vector2.zero;
		}

		/// <summary>A stem of papyrus: drawn in at its foot, tied under an open flower.</summary>
		private static void Papyrus(Mason m, BuiltWalls.Height height)
		{
			float top = height.Top;
			var line = new List<Vector2>();
			line.AddRange(height.Foot ? new[] { V(0.58f, 0f), V(0.58f, 0.18f), V(0.33f, 0.19f), V(0.4f, 0.42f), V(0.43f, 0.9f), V(0.41f, 2f) } : new[] { V(0.41f, 0f) });
			if (height.Crown)
			{
				line.AddRange(new[] { V(0.37f, top - 1.3f), V(0.41f, top - 1.28f), V(0.41f, top - 1.2f), V(0.37f, top - 1.18f), V(0.41f, top - 1.16f), V(0.41f, top - 1.08f), V(0.36f, top - 1.06f), V(0.4f, top - 0.75f), V(0.5f, top - 0.45f), V(0.68f, top - 0.26f), V(0.66f, top - 0.2f), V(0.38f, top - 0.19f) });
			}
			else
			{
				line.Add(V(0.41f, top));
			}
			Turned(m, Trim, line, 12);
			if (height.Crown)
			{
				m.Block(Trim, new Vector3(-0.38f, top - 0.2f, -0.38f), new Vector3(0.38f, top, 0.38f), 0f, Upright);
			}
		}

		/// <summary>A square pier with a tall panel of signs sunk in every side.</summary>
		private static void Sunk(Mason m, BuiltWalls.Height height)
		{
			const float r = 0.42f;
			float top = height.Top, low = height.Foot ? 0.7f : 0.25f, high = top - (height.Crown ? 0.9f : 0.25f);
			if (height.Foot)
			{
				m.Block(Trim, new Vector3(-0.54f, 0f, -0.54f), new Vector3(0.54f, 0.3f, 0.54f), 0.03f, Mason.Faces.All & ~Mason.Faces.Below);
			}
			for (int k = 0; k < 4; k++)
			{
				m.Turned(Vector3.zero, k * 90f);
				var hole = Rect.MinMaxRect(-0.24f, low, 0.24f, high);
				m.Plane(Trim, -r, r, height.Foot ? 0.3f : 0f, top - (height.Crown ? 0.3f : 0f), -r, m.Far ? null : new List<Rect> { hole });
				if (!m.Far)
				{
					m.Pocket(Trim, Trim, hole, -r, 0.06f);
					for (float y = low + 0.25f; y < high - 0.3f; y += 0.55f)
					{
						m.Boss(Trim, -0.11f, 0.11f, y, y + 0.22f, -r + 0.06f, 0.05f, 0.07f);
					}
				}
				if (height.Crown)
				{
					// Its cornice, mitred by standing each side a little over the next one's end.
					for (int i = 0; i < 3; i++)
					{
						float a = i == 0 ? 0f : i == 1 ? 0.03f : 0.12f, b = i == 0 ? 0.03f : 0.12f, y0 = i == 0 ? 0.3f : i == 1 ? 0.18f : 0.09f, y1 = i == 0 ? 0.18f : i == 1 ? 0.09f : 0f;
						m.Facet(Trim, new Vector3(0f, i == 2 ? 0f : -0.4f, -1f), Vector3.right, new Vector3(-r - a, top - y0, -r - a), new Vector3(r + a, top - y0, -r - a), new Vector3(r + b, top - y1, -r - b), new Vector3(-r - b, top - y1, -r - b));
					}
				}
			}
			m.Home();
		}

		/// <summary>A column of the old order, fluted or smooth with a ring.</summary>
		private static void Column(Mason m, BuiltWalls.Height height, int kind)
		{
			float top = height.Top, low = height.Foot ? 0.52f : 0f, high = height.Crown ? top - 0.82f : top, waist = height.Crown ? 0.36f : 0.4f;
			// The rings at foot and head end inside the shaft, as deep as its flutes: one would look down behind them.
			if (height.Foot)
			{
				m.Block(Trim, new Vector3(-0.55f, 0f, -0.55f), new Vector3(0.55f, 0.2f, 0.55f), 0.02f, Mason.Faces.All & ~Mason.Faces.Below);
				Turned(m, Trim, new List<Vector2> { V(0.5f, 0.2f), V(0.54f, 0.25f), V(0.5f, 0.31f), V(0.44f, 0.34f), V(0.43f, 0.39f), V(0.48f, 0.43f), V(0.46f, 0.49f), V(0.35f, 0.52f) }, 12);
			}
			if (kind == 0 && !m.Far)
			{
				const int n = 14;
				Vector3 P(int k, float r, float y)
				{
					float a = k * Mathf.PI / n;
					r *= (k & 1) == 0 ? 1f : 0.9f;
					return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
				}
				for (int i = 0; i < n * 2; i++)
				{
					Vector3 a = P(i, 0.4f, low), b = P(i + 1, 0.4f, low);
					m.Facet(Trim, a + b - Vector3.up * low * 2f, Vector3.up, a, b, P(i + 1, waist, high), P(i, waist, high));
				}
			}
			else
			{
				Turned(m, Trim, new List<Vector2> { V(0.4f, low), V(waist, high) }, 14);
				if (!m.Far && height.Foot)
				{
					Turned(m, Trim, new List<Vector2> { V(0.38f, 2.3f), V(0.45f, 2.34f), V(0.45f, 2.44f), V(0.38f, 2.48f) }, 14);
				}
			}
			if (!height.Crown)
			{
				return;
			}
			Turned(m, Trim, new List<Vector2> { V(0.31f, high), V(0.41f, high + 0.03f), V(0.41f, high + 0.08f), V(0.36f, high + 0.11f), V(0.37f, high + 0.35f), V(0.44f, high + 0.58f), V(0.55f, high + 0.7f) }, 12);
			m.Block(Trim, new Vector3(-0.56f, top - 0.12f, -0.56f), new Vector3(0.56f, top, 0.56f), 0.02f, Mason.Faces.All & ~Mason.Faces.Over);
			for (int i = 0; i < 8 && !m.Far; i++)
			{
				// Leaves about the bell, those at the corners taller.
				m.Turned(Vector3.zero, i * 45f);
				float y = high + 0.12f, h = (i & 1) == 0 ? 0.32f : 0.5f, z = -0.36f, curl = (i & 1) == 0 ? 0.17f : 0.24f;
				Vector3 a = new Vector3(-0.1f, y, z - 0.02f), b = new Vector3(0.1f, y, z - 0.02f), c = new Vector3(0.075f, y + h * 0.75f, z - 0.09f), d = new Vector3(-0.075f, y + h * 0.75f, z - 0.09f), tip = new Vector3(0f, y + h, z - curl);
				m.Facet(Trim, Vector3.back, Vector3.up, a, b, c, d);
				// Its curl, closed over and under: one looks down on it from a gallery.
				m.Facet(Trim, Vector3.up, Vector3.right, new Vector3(d.x, d.y, z + 0.02f), new Vector3(c.x, c.y, z + 0.02f), tip);
				m.Facet(Trim, Vector3.down, Vector3.right, d, c, tip);
				m.Facet(Trim, Vector3.down, Vector3.right, a, b, new Vector3(b.x, y, z + 0.06f), new Vector3(a.x, y, z + 0.06f));
				for (int e = -1; e <= 1; e += 2)
				{
					// Its edge back to the bell, so nobody looks behind it.
					Vector3 foot = e < 0 ? a : b, bend = e < 0 ? d : c, back = new Vector3(bend.x, bend.y, z + 0.02f), root = new Vector3(foot.x, foot.y, z + 0.06f);
					m.Facet(Trim, Vector3.right * e, Vector3.up, foot, bend, back, root);
					m.Facet(Trim, new Vector3(e, -0.6f, 0f), Vector3.up, bend, tip, back);
				}
			}
			m.Home();
		}

		/// <summary>What dripped until it met: wide at both ends, thin between, no two sides alike.</summary>
		private static void Set(Mason m, BuiltWalls.Height height, int kind)
		{
			float top = height.Top;
			int nv = m.Far ? 3 : 9, nu = m.Far ? 6 : 12;
			var bulge = new float[nu, nv + 1];
			for (int j = 1; j < nv && !m.Far; j++)
			{
				for (int i = 0; i < nu; i++)
				{
					bulge[i, j] = m.Random.Range(-0.02f, 0.02f);
				}
			}
			Vector3 P(int i, int j)
			{
				float y = j / (float)nv, a = i * Mathf.PI * 2f / nu, r = kind == 0 ? 0.34f : 0.4f;
				r += (height.Foot ? 0.24f * (1f - y) * (1f - y) * (1f - y) * (1f - y) * (1f - y) : 0f) + (height.Crown ? 0.3f * y * y * y * y * y : 0f);
				// Ribs that run all the way, so its sides read as poured.
				r += bulge[i % nu, j] + (i % 3 == 0 && !m.Far ? 0.045f : 0f);
				return new Vector3(Mathf.Cos(a) * r, top * y, Mathf.Sin(a) * r);
			}
			Vector3 Normal(int i, int j)
			{
				Vector3 round = P(i + 1, j) - P(i + nu - 1, j), up = P(i, Mathf.Min(nv, j + 1)) - P(i, Mathf.Max(0, j - 1)), n = Vector3.Cross(up, round).normalized, away = P(i, j);
				return n.x * away.x + n.z * away.z < 0f ? -n : n;
			}
			// Three sheets: each is laid out from the side it looks to.
			int part = nu / 3;
			for (int s = 0; s < 3; s++)
			{
				int from = s * part;
				float mid = (from + part * 0.5f) * Mathf.PI * 2f / nu;
				m.Sheet(Trim, part, nv, (i, j) => P(from + i, j), (i, j) => new Vector2((from + i) * 2.4f / nu, top * j / nv), new Vector3(Mathf.Cos(mid), 0f, Mathf.Sin(mid)), (i, j) => Normal(from + i, j));
			}
			for (int i = 0; i < (kind == 0 ? 6 : 3) && height.Crown; i++)
			{
				float a = m.Random.Range(0f, 6.28f), r = m.Random.Range(0.45f, 0.75f);
				Cone(m, Trim, new Vector3(Mathf.Cos(a) * r, top, Mathf.Sin(a) * r), m.Random.Range(0.3f, 0.95f));
			}
		}

		/// <summary>Seven prisms in a bundle, the outer ones broken off where they liked.</summary>
		private static void Bundled(Mason m, BuiltWalls.Height height, KitShape shape, int kind)
		{
			float top = height.Top, r = shape == KitShape.Salt ? 0.27f : 0.2f;
			int sides = shape == KitShape.Salt ? 4 : 6;
			bool point = shape == KitShape.Crystal;
			m.Turn(Trim, Vector3.zero, new[] { V(r * 1.45f, 0f), V(r * 1.45f, top) }, sides, twist: 0f);
			for (int i = 0; i < 6; i++)
			{
				float a = (i + 0.5f) * Mathf.PI / 3f, low = 0f, high = top, cut = m.Random.Value();
				if (height.Crown && (!height.Foot || (i & 1) == 1))
				{
					low = top - Mathf.Lerp(0.5f, Mathf.Min(2.2f, top - 3.4f + 0.6f), cut);
				}
				else if (height.Foot && (height.Crown || kind == 0))
				{
					high = Mathf.Lerp(0.4f, 3.4f, cut);
				}
				if (m.Far && (i & 1) == 1)
				{
					continue;
				}
				var line = new List<Vector2>();
				if (low > 0f && point)
				{
					line.Add(V(0.01f, low - r * 1.6f));
				}
				line.Add(V(r, low));
				line.Add(V(r, high));
				if (high < top && point)
				{
					line.Add(V(0.01f, high + r * 1.6f));
				}
				m.Turn(Trim, new Vector3(Mathf.Cos(a) * r * 1.35f, 0f, Mathf.Sin(a) * r * 1.35f), line, sides, !point && low > 0f || !height.Foot && low <= 0f, !point && high < top || !height.Crown && high >= top, twist: 0f);
			}
		}

		// ── Overhead ──────────────────────────────────────────────────

		private static IEnumerable<KitPiece> Overhead(KitShape shape, bool far)
		{
			switch (shape)
			{
				case KitShape.Adobe:
					yield return Matting(far, 0);
					yield return Matting(far, 1);
					yield return Log(shape, far);
					yield return Bracket(shape, far, Wood);
					break;
				case KitShape.Rough:
					yield return Slabs(far, 0);
					yield return Slabs(far, 1);
					yield return Log(shape, far);
					yield return Bracket(shape, far, Wood);
					break;
				case KitShape.Temple:
					yield return Stepped(far);
					yield return Stars(far);
					yield return Architrave(shape, far, false, V(0.2f, 0.4f), V(0.2f, 0.14f), V(0.24f, 0.1f), V(0.24f, 0f));
					break;
				case KitShape.Palace:
					yield return Dome(far);
					yield return DeepCoffers(far);
					yield return Architrave(shape, far, false, V(0.15f, 0.42f), V(0.15f, 0.3f), V(0.18f, 0.28f), V(0.18f, 0.14f), V(0.21f, 0.12f), V(0.24f, 0.05f), V(0.24f, 0f));
					yield return Bracket(shape, far, Trim);
					break;
				default:
					if (Grew(shape))
					{
						yield return Hexes(shape, far);
						yield return Architrave(shape, far, false, V(0.12f, 0.42f), V(0.24f, 0.2f), V(0.24f, 0f));
						break;
					}
					yield return Billows(shape, far, 0);
					yield return Billows(shape, far, 1);
					yield return Architrave(shape, far, true, V(0.07f, 0.4f), V(0.17f, 0.34f), V(0.22f, 0.2f), V(0.24f, 0f));
					break;
			}
		}

		/// <summary>A ceiling begun, worked at from below: X stays, Y runs along Z, and what stands out towards the room is -Z. From afar it is one face.</summary>
		private static Mason Roof(KitShape shape, bool far, string name, float weight = 1f, float worn = 0f)
		{
			Mason m = Begin(far, shape, DungeonRole.Ceiling, name, weight, worn);
			m.Solid(-Half, Half, Under, Under + 0.25f, -Half, Half);
			m.Stand(new Vector3(0f, Under, 0f), Vector3.right, Vector3.forward, Vector3.up);
			if (far)
			{
				m.Plane(Ceiling, -Half, Half, -Half, Half, 0f);
				m.Home();
			}
			return m;
		}

		/// <summary>The rim a ceiling is let into: there it meets its neighbours, whatever is in the middle.</summary>
		private static Rect Rim(Mason m, DungeonSurface surface, float wide, float deep)
		{
			var hole = Rect.MinMaxRect(-Half + wide, -Half + wide, Half - wide, Half - wide);
			m.Plane(surface, -Half, Half, -Half, Half, 0f, new List<Rect> { hole });
			m.Pocket(surface, Ceiling, hole, 0f, deep);
			return hole;
		}

		/// <summary>Poles from wall to wall with mats over them.</summary>
		private static KitPiece Matting(bool far, int variant)
		{
			Mason m = Roof(KitShape.Adobe, far, $"Ceiling Poles {variant + 1}", variant == 0 ? 1.2f : 0.8f, variant == 0 ? 0f : 0.5f);
			if (far)
			{
				return m.Piece;
			}
			Rect hole = Rim(m, Ceiling, 0.2f, 0.24f);
			for (int i = 0; i < 6; i++)
			{
				float y = hole.yMin + (i + 0.5f) * hole.height / 6f + m.Random.Range(-0.05f, 0.05f), r = m.Random.Range(0.085f, 0.115f), sag = variant == 1 && i == 3 ? 0.05f : 0f;
				m.Stand(new Vector3(hole.xMin, Under + 0.115f - sag, y), Vector3.forward, Vector3.right, Vector3.up);
				m.Turn(Wood, Vector3.zero, new[] { V(r, 0f), V(r * m.Random.Range(0.86f, 1f), hole.width) }, 8, smooth: true);
			}
			m.Home();
			return m.Piece;
		}

		/// <summary>Unsquared slabs that bear on each other, no two at one height.</summary>
		private static KitPiece Slabs(bool far, int variant)
		{
			Mason m = Roof(KitShape.Rough, far, $"Ceiling Slabs {variant + 1}", 1f, variant == 0 ? -0.2f : 0.4f);
			if (far)
			{
				return m.Piece;
			}
			Rect hole = Rim(m, Ceiling, 0.3f, 0.2f);
			for (float y = hole.yMin; y < hole.yMax - 0.02f;)
			{
				float next = Mathf.Min(hole.yMax, y + m.Random.Range(0.55f, 1.15f)), cut = m.Random.Chance(0.5f) ? hole.xMax : m.Random.Range(-1f, 1f);
				next = hole.yMax - next < 0.4f ? hole.yMax : next;
				for (float x = hole.xMin; x < hole.xMax - 0.01f; x = cut, cut = hole.xMax)
				{
					m.Paint = new Vector2(m.Random.Range(0f, 2f), m.Random.Range(0f, 2f));
					m.Block(Ceiling, new Vector3(x + 0.012f, y + 0.012f, m.Random.Range(0.02f, 0.15f)), new Vector3(cut - 0.012f, next - 0.012f, 0.21f), 0.035f, OnWall);
				}
				y = next;
			}
			m.Paint = Vector2.zero;
			m.Home();
			return m.Piece;
		}

		/// <summary>Frames, each set back and higher than the last, about a disc.</summary>
		private static KitPiece Stepped(bool far)
		{
			Mason m = Roof(KitShape.Temple, far, "Ceiling Stepped", 1f, -0.2f);
			if (far)
			{
				return m.Piece;
			}
			const float deep = 0.09f;
			float half = Half;
			for (int i = 0; i < 4; i++)
			{
				float inner = half - (i == 0 ? 0.55f : 0.42f);
				Rect hole = Rect.MinMaxRect(-inner, -inner, inner, inner);
				m.Plane(i % 2 == 0 ? Ceiling : Trim, -half, half, -half, half, i * deep, i == 3 ? null : new List<Rect> { hole });
				for (int k = 0; k < 4 && i < 3; k++)
				{
					Vector3 o = k == 0 ? Vector3.right : k == 1 ? Vector3.up : k == 2 ? Vector3.left : Vector3.down, s = new Vector3(-o.y, o.x, 0f), z = Vector3.forward * (i * deep), up = Vector3.forward * deep;
					m.Face(Trim, -o, s, (o - s) * inner + z, (o + s) * inner + z, (o + s) * inner + z + up, (o - s) * inner + z + up);
				}
				half = inner;
			}
			m.Stand(new Vector3(0f, Under + deep * 3f, 0f), Vector3.right, Vector3.down, Vector3.forward);
			m.Turn(Trim, Vector3.zero, new[] { V(0.42f, 0f), V(0.42f, 0.05f), V(0.3f, 0.1f), V(0.14f, 0.12f) }, 12, false, true);
			m.Home();
			return m.Piece;
		}

		/// <summary>Flat slabs with stars cut proud of them.</summary>
		private static KitPiece Stars(bool far)
		{
			Mason m = Roof(KitShape.Temple, far, "Ceiling Stars", 0.8f, -0.4f);
			if (far)
			{
				return m.Piece;
			}
			m.Plane(Ceiling, -Half, Half, -Half, Half, 0f);
			for (int n = 0; n < 20; n++)
			{
				float x = -2f + n % 5 * 0.9f + (n / 5 & 1) * 0.4f, y = -1.86f + n / 5 * 1.24f;
				var heart = new Vector3(x, y, -0.03f);
				for (int k = 0; k < 10; k++)
				{
					// Five points, each of two faces that meet along its middle.
					float a = ((k / 2) * 0.4f + 0.5f) * Mathf.PI, b = a + ((k & 1) == 0 ? -0.2f : 0.2f) * Mathf.PI;
					m.Facet(Trim, new Vector3(Mathf.Cos(b), Mathf.Sin(b), -4f), Vector3.right, new Vector3(x + Mathf.Cos(a) * 0.19f, y + Mathf.Sin(a) * 0.19f, 0f), heart, new Vector3(x + Mathf.Cos(b) * 0.08f, y + Mathf.Sin(b) * 0.08f, 0f));
				}
			}
			m.Home();
			return m.Piece;
		}

		/// <summary>A shallow dome in a square frame.</summary>
		private static KitPiece Dome(bool far)
		{
			Mason m = Roof(KitShape.Palace, far, "Ceiling Dome", 0.8f, -0.4f);
			if (far)
			{
				return m.Piece;
			}
			const int n = 16, rows = 3;
			const float r = 1.95f;
			Vector3 On(int i, float d, float z)
			{
				float a = i * Mathf.PI * 2f / n;
				return new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, z);
			}
			// Out to the square: its corners lie on every fourth of the rays.
			Vector3 Square(int i)
			{
				Vector3 p = On(i, 1f, 0f);
				return p * (Half / Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)));
			}
			for (int i = 0; i < n; i++)
			{
				Vector3 along = On(i + 1, 1f, 0f) - On(i, 1f, 0f), inward = -On(i, 1f, 0f);
				m.Face(Ceiling, Vector3.back, Vector3.right, On(i, r + 0.12f, 0f), On(i + 1, r + 0.12f, 0f), Square(i + 1), Square(i));
				m.Facet(Trim, Vector3.back - inward, along, On(i, r + 0.12f, 0f), On(i + 1, r + 0.12f, 0f), On(i + 1, r + 0.05f, -0.06f), On(i, r + 0.05f, -0.06f));
				m.Facet(Trim, Vector3.back + inward, along, On(i, r + 0.05f, -0.06f), On(i + 1, r + 0.05f, -0.06f), On(i + 1, r, 0.02f), On(i, r, 0.02f));
			}
			for (int s = 0; s < 2; s++)
			{
				int from = s * n / 2;
				Vector3 P(int i, int j)
				{
					float a = j * Mathf.PI * 0.5f / rows;
					return On(from + i, r * Mathf.Cos(a), 0.02f + 0.4f * Mathf.Sin(a));
				}
				m.Sheet(Ceiling, n / 2, rows, P, (i, j) => new Vector2(P(i, j).x, P(i, j).y), Vector3.back);
			}
			m.Stand(new Vector3(0f, Under + 0.43f, 0f), Vector3.right, Vector3.down, Vector3.forward);
			m.Turn(Trim, Vector3.zero, new[] { V(0.36f, 0f), V(0.32f, 0.06f), V(0.16f, 0.08f), V(0.02f, 0.2f) }, 10, smooth: true);
			m.Home();
			return m.Piece;
		}

		private static KitPiece DeepCoffers(bool far)
		{
			Mason m = Roof(KitShape.Palace, far, "Ceiling Coffers", 1.2f, -0.3f);
			if (far)
			{
				return m.Piece;
			}
			var holes = new List<Rect>();
			for (int k = 0; k < 9; k++)
			{
				holes.Add(new Rect(-2.3f + k % 3 * 1.6f, -2.3f + k / 3 * 1.6f, 1.4f, 1.4f));
			}
			m.Plane(Trim, -Half, Half, -Half, Half, 0f, holes);
			foreach (Rect hole in holes)
			{
				const float step = 0.2f;
				Rect inner = Rect.MinMaxRect(hole.xMin + step, hole.yMin + step, hole.xMax - step, hole.yMax - step);
				m.Pocket(Trim, Ceiling, hole, 0f, 0.18f);
				Framed(m, inner, 0.16f, 0.05f, 0.18f);
				m.Boss(Trim, inner.center.x - 0.2f, inner.center.x + 0.2f, inner.center.y - 0.2f, inner.center.y + 0.2f, 0.18f, 0.09f, 0.1f);
			}
			m.Home();
			return m.Piece;
		}

		/// <summary>Prisms seen from under, broken off at different heights.</summary>
		private static KitPiece Hexes(KitShape shape, bool far)
		{
			Mason m = Roof(shape, far, "Ceiling Prisms");
			if (far)
			{
				return m.Piece;
			}
			Rim(m, Ceiling, 0.28f, 0.2f);
			bool cubes = shape == KitShape.Salt;
			float r = cubes ? 0.38f : 0.4f, dx = cubes ? r * 1.414f : r * 1.732f, dy = cubes ? dx : r * 1.5f;
			for (int n = 0; n < 49; n++)
			{
				int i = n % 7 - 3, j = n / 7 - 3;
				float x = (i + (cubes ? 0f : (j & 1) * 0.5f)) * dx, y = j * dy, low = m.Random.Range(-0.14f, 0.13f);
				bool point = shape == KitShape.Crystal && m.Random.Chance(0.4f);
				if (Mathf.Abs(x) > 1.86f || Mathf.Abs(y) > 1.86f)
				{
					continue;
				}
				m.Stand(new Vector3(x, Under + 0.21f, y), Vector3.right, Vector3.down, Vector3.forward);
				var line = new List<Vector2> { V(r * 0.97f, 0f), V(r * 0.97f, 0.21f - low) };
				if (point)
				{
					line.Add(V(0.004f, 0.61f - low));
				}
				m.Turn(Ceiling, Vector3.zero, line, cubes ? 4 : 6, false, !point);
			}
			m.Home();
			return m.Piece;
		}

		/// <summary>A ceiling that sags and swells, with what drips from it.</summary>
		private static KitPiece Billows(KitShape shape, bool far, int variant)
		{
			Mason m = Roof(shape, far, $"Ceiling Billows {variant + 1}");
			if (far)
			{
				return m.Piece;
			}
			m.Home();
			const int n = 8;
			var swell = new float[n + 1, n + 1];
			for (int j = 1; j < n; j++)
			{
				for (int i = 1; i < n; i++)
				{
					swell[i, j] = m.Random.Range(-0.03f, 0.3f);
				}
			}
			float X(int i) => -Half + i * 5f / n;
			m.Sheet(Ceiling, n, n, (i, j) => new Vector3(X(i), Under + swell[i, j], X(j)), (i, j) => new Vector2(X(i), X(j)), Vector3.down, (i, j) => i == 0 || j == 0 || i == n || j == n ? Vector3.down : Vector3.zero);
			int count = shape == KitShape.Regolith ? 0 : shape == KitShape.LavaTube ? 5 : variant == 0 ? 7 : 12;
			int cx = m.Random.Range(2, n - 2), cz = m.Random.Range(2, n - 2);
			for (int i = 0; i < count; i++)
			{
				// In a cluster about a long one, each from where the ceiling is known.
				int x = i == 0 ? cx : Mathf.Clamp(cx + m.Random.Range(-2, 2), 1, n - 1), z = i == 0 ? cz : Mathf.Clamp(cz + m.Random.Range(-2, 2), 1, n - 1);
				Cone(m, Trim, new Vector3(X(x), Under + swell[x, z] + 0.02f, X(z)), i == 0 ? 1.1f : m.Random.Range(0.2f, shape == KitShape.LavaTube ? 0.4f : 0.85f));
			}
			return m.Piece;
		}

		/// <summary>A beam by its line from below: (half its width, how far under the ceiling).</summary>
		private static KitPiece Architrave(KitShape shape, bool far, bool soft, params Vector2[] line)
		{
			Mason m = Begin(far, shape, DungeonRole.Beam, "Beam");
			Vector2[] cut = far ? new[] { line[0], line[line.Length - 1] } : line;
			var outline = new Vector2[cut.Length];
			for (int i = 0; i < cut.Length; i++)
			{
				outline[i] = new Vector2(-cut[i].x, Under - cut[i].y);
			}
			for (int s = 0; s < 2; s++)
			{
				m.Turned(Vector3.zero, s * 180f);
				BuiltStyle.Strip(m, Trim, -Half, Half, outline, soft);
			}
			m.Home();
			float half = cut[0].x, low = outline[0].y;
			Ends(m, Trim, outline);
			m.Face(Trim, Vector3.down, Vector3.right, new Vector3(-Half, low, -half), new Vector3(Half, low, -half), new Vector3(Half, low, half), new Vector3(-Half, low, half));
			m.Solid(-Half, Half, low, Under, -0.24f, 0.24f);
			return m.Piece;
		}

		/// <summary>A tree laid across; alike at both ends, for the next one goes on from it.</summary>
		private static KitPiece Log(KitShape shape, bool far)
		{
			Mason m = Begin(far, shape, DungeonRole.Beam, "Beam");
			const float r = 0.21f;
			var line = new List<Vector2>();
			for (int i = 0; i <= 4; i++)
			{
				line.Add(V(r + (i == 0 || i == 4 ? 0f : m.Random.Range(-0.012f, 0.02f)), i * 1.25f));
			}
			m.Stand(new Vector3(-Half, Under - 0.17f, 0f), Vector3.forward, Vector3.right, Vector3.up);
			m.Turn(Wood, Vector3.zero, far ? new List<Vector2> { line[0], line[4] } : line, far ? 5 : 9, true, true, !far);
			m.Home();
			m.Solid(-Half, Half, Under - 0.38f, Under, -r, r);
			return m.Piece;
		}

		/// <summary>Two blocks under a beam's end, the upper one longer.</summary>
		private static KitPiece Bracket(KitShape shape, bool far, DungeonSurface surface)
		{
			Mason m = Begin(far, shape, DungeonRole.BeamBracket, "Bracket");
			for (int i = 0; i < 2; i++)
			{
				float y = Under - 0.38f - i * 0.2f, w = 0.15f - i * 0.012f;
				m.Block(surface, new Vector3(-w, y - 0.2f, 0.4f), new Vector3(w, y, i == 0 ? 1.1f : 0.78f), far ? 0f : 0.04f, Mason.Faces.All & ~Mason.Faces.Front);
			}
			return m.Piece;
		}
	}
}
#endif
