#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Dungeons.BuiltFrames;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What each style of building has of its own over the lines of <see cref="BuiltStyle"/>: the relief of its walls.</summary>
	internal static partial class BuiltStyleParts
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Trim = DungeonSurface.Trim, Wood = DungeonSurface.Wood, Ceiling = DungeonSurface.Ceiling;
		private const Mason.Faces OnWall = Mason.Faces.All & ~Mason.Faces.Back, Upright = Mason.Faces.Sides | Mason.Faces.Front | Mason.Faces.Back;

		public static IEnumerable<KitPiece> All(bool far)
		{
			foreach (BuiltStyle style in BuiltStyle.All)
			{
				for (int h = 0; h < 4; h++)
				{
					var height = new BuiltWalls.Height(h);
					yield return Bare(style, far, height);
					yield return style.Secret(far, height);
					yield return style.Post(far, height);
					yield return style.Opening(far, height, false, (m, half, top) => Over(style, m, height, half, top));
					yield return style.Opening(far, height, true, (m, half, top) => Over(style, m, height, half, top));
					foreach (KitPiece piece in Walls(style, far, height))
					{
						yield return piece;
					}
					yield return Pillar(style, far, height, 0);
					yield return Pillar(style, far, height, 1);
				}
				foreach (KitPiece piece in Overhead(style.Shape, far))
				{
					yield return piece;
				}
			}
		}

		private static bool Flows(KitShape shape) => shape == KitShape.Ice || shape == KitShape.Coral || shape == KitShape.LavaTube;
		private static bool Grew(KitShape shape) => shape == KitShape.Basalt || shape == KitShape.Crystal || shape == KitShape.Salt;

		private static IEnumerable<KitPiece> Walls(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			switch (style.Shape)
			{
				case KitShape.Adobe:
					yield return Poles(style, far, height);
					yield return Cupboards(style, far, height);
					yield return Pier(style, far, height);
					break;
				case KitShape.Regolith:
					yield return Pier(style, far, height);
					break;
				case KitShape.Rough:
					yield return Boulders(style, far, height, 0);
					yield return Boulders(style, far, height, 1);
					break;
				case KitShape.Temple:
					yield return FalseDoor(style, far, height);
					yield return Signs(style, far, height);
					yield return Bundle(style, far, height);
					break;
				case KitShape.Palace:
					yield return Panelled(style, far, height);
					yield return Pilasters(style, far, height);
					yield return Blind(style, far, height);
					break;
				default:
					for (int variant = 0; variant < 2; variant++)
					{
						yield return Flows(style.Shape) ? Curtain(style, far, height, variant) : Prisms(style, far, height, variant);
					}
					break;
			}
		}

		private static KitPiece Bare(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Bare", 0.8f);
			if (style.Soft && !far)
			{
				Uneven(m, height);
			}
			else
			{
				style.Face(m, height);
			}
			style.Dress(m, height);
			if (style.Shape == KitShape.Rough)
			{
				Found(m, height, 5, 0.3f);
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>A face smoothed by hand: it swells by a finger's breadth, and is flat where it meets its neighbours.</summary>
		private static void Uneven(Mason m, BuiltWalls.Height height)
		{
			const int nu = 5, nv = 4;
			var swell = new float[(nu + 1) * (nv + 1)];
			for (int i = 0; i < swell.Length; i++)
			{
				int x = i % (nu + 1), y = i / (nu + 1);
				// Flat behind a torch as well.
				swell[i] = x != 1 && x != 4 || y == 0 || y == nv ? 0f : m.Random.Range(0f, 0.05f);
			}
			Vector2 P(int i, int j) => new Vector2(-Half + i * 5f / nu, height.Top * j / nv);
			m.Sheet(Wall, nu, nv, (i, j) => new Vector3(P(i, j).x, P(i, j).y, Z - swell[j * (nu + 1) + i]), P, Vector3.back, (i, j) => i == 0 || i == nu ? Vector3.back : Vector3.zero);
		}

		// ── Earth ─────────────────────────────────────────────────────

		/// <summary>The ends of the roof's poles, stuck out through the wall over a painted band.</summary>
		private static KitPiece Poles(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Poles", 0.8f);
			style.Face(m, height);
			style.Dress(m, height);
			float y = height.Crown ? 3.62f : 4.3f;
			for (int i = 0; i < 5 && !far; i++)
			{
				float r = m.Random.Range(0.075f, 0.1f), length = m.Random.Range(0.12f, 0.16f);
				m.Stand(new Vector3(-1.8f + i * 0.9f + m.Random.Range(-0.06f, 0.06f), y + m.Random.Range(-0.03f, 0.03f), Z + 0.02f), Vector3.right, Vector3.back, Vector3.up);
				m.Turn(Wood, Vector3.zero, new[] { new Vector2(r, 0f), new Vector2(r * 0.92f, length) }, 7, false, true, true);
				m.Home();
			}
			if (!far)
			{
				BuiltStyle.Strip(m, Trim, -Half, Half, new[] { new Vector2(Z - 0.001f, y - 0.62f), new Vector2(Z - 0.012f, y - 0.6f), new Vector2(Z - 0.012f, y - 0.42f), new Vector2(Z - 0.001f, y - 0.4f) }, false);
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>Two cupboards hollowed out of the wall, one higher than the other.</summary>
		private static KitPiece Cupboards(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Cupboards", 0.5f, -0.3f);
			var holes = new List<Rect> { new Rect(-1.75f, 1.55f, 0.62f, 0.72f), new Rect(1.05f, 1.9f, 0.7f, 0.55f) };
			style.Face(m, height, holes);
			style.Dress(m, height);
			for (int i = 0; i < holes.Count && !far; i++)
			{
				Rect hole = holes[i];
				m.Pocket(Wall, Wall, hole, Z, 0.2f);
				m.Block(Wood, new Vector3(hole.xMin - 0.1f, hole.yMax, Z - 0.05f), new Vector3(hole.xMax + 0.1f, hole.yMax + 0.11f, Z + 0.02f), 0.015f, OnWall);
				m.Block(Trim, new Vector3(hole.xMin - 0.04f, hole.yMin - 0.06f, Z - 0.06f), new Vector3(hole.xMax + 0.04f, hole.yMin, Z + 0.02f), 0.015f, OnWall);
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>A rounded pier that leans into the wall as it rises.</summary>
		private static KitPiece Pier(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Pier", 0.45f, 0f, false);
			style.Face(m, height);
			style.Dress(m, height);
			float low = height.Foot ? 0.62f : 0.42f, high = height.Crown ? 0.2f : 0.42f, end = height.Crown ? 3.7f : Storey;
			int nu = far ? 3 : 7, nv = far ? 1 : 5;
			Vector3 P(int i, int j)
			{
				float t = j / (float)nv, a = Mathf.PI * (i / (float)nu - 0.5f), r = Mathf.Lerp(low, high, t) * (height.Crown ? Mathf.Sqrt(1.0001f - t * t * t) : 1f);
				return new Vector3(Mathf.Sin(a) * r * 1.05f, end * t, Z + 0.02f - Mathf.Cos(a) * r * 0.62f);
			}
			m.Sheet(Wall, nu, nv, P, (i, j) => new Vector2((i / (float)nu - 0.5f) * 1.6f, end * j / nv), Vector3.back);
			for (int lid = 0; lid < 2; lid++)
			{
				if (lid == 0 ? !height.Foot : !height.Crown)
				{
					// Over a door or under another wall it ends flat.
					var edge = new Vector3[nu + 1];
					for (int i = 0; i <= nu; i++)
					{
						edge[i] = P(i, lid * nv);
					}
					m.Face(Wall, lid == 0 ? Vector3.down : Vector3.up, Vector3.right, edge);
				}
			}
			m.Solid(-0.36f, 0.36f, 0f, height.Crown ? 3.2f : Storey, Z - 0.26f, Z);
			Back(m, height);
			return m.Piece;
		}

		// ── Found stone ───────────────────────────────────────────────

		/// <summary>Stones as they were found, standing out of the face, the largest lowest. None behind a torch.</summary>
		private static void Found(Mason m, BuiltWalls.Height height, int count, float large)
		{
			var taken = new List<Rect>();
			float from = height.Foot ? 0.62f : 0.05f, to = height.Top - (height.Crown ? 0.45f : 0.1f);
			for (int tries = 0; tries < count * 8 && taken.Count < count && !m.Far; tries++)
			{
				float y = Mathf.Lerp(from, to, m.Random.Value() * m.Random.Range(0.6f, 1f)), size = Mathf.Lerp(large * 1.5f, large * 0.8f, (y - from) / (to - from));
				float w = size * m.Random.Range(1f, 1.9f), h = size * m.Random.Range(0.75f, 1.1f), x = m.Random.Range(-2.05f, 2.05f - w);
				var stone = new Rect(x, y, w, h);
				if (y + h > to || taken.Exists(r => r.Overlaps(stone)) || x < 0.6f && x + w > -0.6f && y < 2.9f && y + h > 1.2f)
				{
					continue;
				}
				taken.Add(stone);
				Stone(m, DungeonSurface.Rubble, stone, m.Random.Range(0.04f, 0.1f));
			}
		}

		/// <summary>One of them: seven uneven corners round a face that is not quite flat.</summary>
		private static void Stone(Mason m, DungeonSurface surface, Rect at, float proud)
		{
			const int n = 7;
			var heart = new Vector3(at.center.x + m.Random.Range(-0.1f, 0.1f) * at.width, at.center.y, Z - proud * 1.1f);
			var rim = new Vector3[n];
			var top = new Vector3[n];
			for (int i = 0; i < n; i++)
			{
				float a = (i + m.Random.Range(-0.28f, 0.28f)) * Mathf.PI * 2f / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
				// Nearer a box than a ball.
				float r = 1f / Mathf.Max(0.8f, Mathf.Max(Mathf.Abs(c), Mathf.Abs(s)) * 1.02f);
				rim[i] = new Vector3(at.center.x + c * r * at.width * 0.5f, at.center.y + s * r * at.height * 0.5f, Z + 0.005f);
				top[i] = Vector3.Lerp(rim[i], new Vector3(at.center.x, at.center.y, 0f), 0.16f);
				top[i].z = Z - proud * m.Random.Range(0.7f, 1f);
			}
			for (int i = 0; i < n; i++)
			{
				int j = (i + 1) % n;
				m.Facet(surface, Vector3.back, Vector3.right, heart, top[i], top[j]);
				m.Facet(surface, (rim[i] + rim[j]) * 0.5f - new Vector3(at.center.x, at.center.y, Z) + Vector3.back * 0.1f, rim[j] - rim[i], rim[i], rim[j], top[j], top[i]);
			}
		}

		private static KitPiece Boulders(BuiltStyle style, bool far, BuiltWalls.Height height, int variant)
		{
			Mason m = style.Wall(far, height, $"Wall Boulders {variant + 1}", variant == 0 ? 1.4f : 1f, variant == 0 ? 0f : 0.5f);
			bool own = height.Crown && variant == 1 && !far;
			style.Face(m, height);
			style.Dress(m, height, head: !own);
			for (float x = -Half; own && x < Half - 0.01f;)
			{
				// No course to end it: single long stones.
				float next = x + m.Random.Range(0.7f, 1.5f);
				next = next > Half - 0.5f ? Half : next;
				m.Block(Trim, new Vector3(x, height.Top - m.Random.Range(0.3f, 0.42f), Z - m.Random.Range(0.05f, 0.11f)), new Vector3(next, height.Top, Z), 0.03f, OnWall & ~Mason.Faces.Over);
				x = next;
			}
			Found(m, height, variant == 0 ? 9 : 13, variant == 0 ? 0.42f : 0.3f);
			Back(m, height);
			return m.Piece;
		}

		// ── Temples ───────────────────────────────────────────────────

		/// <summary>A door for the dead: frames within frames, and no way through.</summary>
		private static KitPiece FalseDoor(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall False Door", 0.5f, -0.4f, false);
			if (far)
			{
				style.Face(m, height);
				style.Dress(m, height);
				Back(m, height);
				return m.Piece;
			}
			const float high = 3.35f, half = 1.05f;
			var hole = Rect.MinMaxRect(-half, height.Foot ? 0.1f : 0.4f, half, high);
			style.Face(m, height, new List<Rect> { hole });
			style.Dress(m, height, -Half, -half - 0.02f, head: false);
			style.Dress(m, height, half + 0.02f, Half, head: false);
			style.Dress(m, height, foot: false);
			for (int i = 0; i < 3; i++)
			{
				const float step = 0.27f;
				Rect inner = Rect.MinMaxRect(hole.xMin + step, hole.yMin, hole.xMax - step, hole.yMax - step * 1.2f);
				Sides(m, hole, Z + i * 0.065f, 0.065f);
				m.Plane(Trim, hole.xMin, hole.xMax, hole.yMin, hole.yMax, Z + (i + 1) * 0.065f, i == 2 ? null : new List<Rect> { inner });
				hole = i == 2 ? hole : inner;
			}
			m.Block(Wall, new Vector3(hole.xMin + 0.12f, hole.yMin, Z + 0.15f), new Vector3(hole.xMax - 0.12f, hole.yMax - 0.2f, Z + 0.195f), 0.02f, OnWall);
			m.Block(Trim, new Vector3(-half - 0.18f, high, Z - 0.1f), new Vector3(half + 0.18f, high + 0.2f, Z), 0.03f, OnWall);
			Back(m, height);
			return m.Piece;
		}

		/// <summary>The four sides of a hollow, without its back.</summary>
		private static void Sides(Mason m, Rect hole, float z, float deep)
		{
			for (int k = 0; k < 4; k++)
			{
				float x0 = k == 1 ? hole.xMax : hole.xMin, x1 = k == 3 ? hole.xMin : hole.xMax, y0 = k == 2 ? hole.yMax : hole.yMin, y1 = k == 0 ? hole.yMin : hole.yMax;
				Vector3 a = new Vector3(x0, y0, z), b = new Vector3(x1, y1, z), back = Vector3.forward * deep;
				m.Face(Trim, k == 0 ? Vector3.up : k == 1 ? Vector3.left : k == 2 ? Vector3.down : Vector3.right, b - a, a, b, b + back, a + back);
			}
		}

		/// <summary>Columns of signs nobody reads any more, between two lines.</summary>
		private static KitPiece Signs(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Signs", 0.6f, -0.5f);
			style.Face(m, height);
			style.Dress(m, height);
			for (int column = 0; column < 4 && !far; column++)
			{
				float x = (column < 2 ? -1.75f : 1.15f) + (column & 1) * 0.6f, y = 1.7f;
				for (int e = -1; e <= 1; e += 2)
				{
					m.Block(Trim, new Vector3(x + e * 0.27f - 0.012f, 1.62f, Z - 0.018f), new Vector3(x + e * 0.27f + 0.012f, 3.42f, Z), 0f, Mason.Faces.Front | Mason.Faces.Sides | (height.Foot ? 0 : Mason.Faces.Below));
				}
				while (y < 3.1f)
				{
					// A disc, a bar, three strokes, a figure sitting.
					int kind = m.Random.Range(0, 3);
					float w = m.Random.Range(0.1f, 0.18f), h = kind == 1 ? 0.07f : m.Random.Range(0.16f, 0.22f);
					if (kind == 0)
					{
						m.Boss(Trim, x - 0.11f, x + 0.11f, y, y + 0.22f, Z, 0.035f, 0.07f);
						h = 0.22f;
					}
					else if (kind == 1)
					{
						m.Boss(Trim, x - 0.2f, x + 0.2f, y, y + h, Z, 0.03f, 0.015f);
					}
					else if (kind == 2)
					{
						for (int i = -1; i <= 1; i++)
						{
							m.Boss(Trim, x + i * 0.13f - 0.045f, x + i * 0.13f + 0.045f, y, y + h, Z, 0.03f, 0.02f);
						}
					}
					else
					{
						m.Boss(Trim, x - w, x + w * 0.4f, y, y + h * 0.6f, Z, 0.03f, 0.02f);
						m.Boss(Trim, x - w * 0.2f, x + w * 0.5f, y + h * 0.6f, y + h * 1.3f, Z, 0.03f, 0.02f);
						h *= 1.3f;
					}
					y += h + 0.09f;
				}
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>Half a column like a tied bundle of reeds.</summary>
		private static KitPiece Bundle(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Bundle", 0.45f, -0.1f, false);
			style.Face(m, height);
			style.Dress(m, height);
			float top = height.Top - (height.Crown ? 0.6f : 0f), foot = height.Foot ? 0.2f : 0f;
			for (int i = -1; i <= 1; i++)
			{
				float r = i == 0 ? 0.24f : 0.2f;
				m.Turn(Trim, new Vector3(i * 0.27f, 0f, Z - (i == 0 ? 0.06f : 0f)), new[] { new Vector2(r, foot), new Vector2(r, top) }, far ? 4 : 10, !height.Foot, !height.Crown, !far, 0f);
			}
			if (height.Foot)
			{
				m.Block(Trim, new Vector3(-0.56f, 0f, Z - 0.36f), new Vector3(0.56f, foot, Z), 0.03f, OnWall & ~Mason.Faces.Below);
			}
			float band = height.Crown ? top - 0.42f : 2.4f;
			for (int i = 0; i < 3 && !far; i++)
			{
				m.Block(Trim, new Vector3(-0.5f, band + i * 0.13f, Z - 0.33f), new Vector3(0.5f, band + i * 0.13f + 0.08f, Z), 0.02f, OnWall);
			}
			m.Solid(-0.5f, 0.5f, 0f, height.Crown ? top : Storey, Z - 0.3f, Z);
			Back(m, height);
			return m.Piece;
		}

		// ── Palaces ───────────────────────────────────────────────────

		/// <summary>A picture frame of moulding, mitred at its corners.</summary>
		private static void Framed(Mason m, Rect at, float wide, float proud, float z = Z)
		{
			Vector3 Corner(int k, float inset, float high)
			{
				bool right = k == 1 || k == 2, up = k >= 2;
				return new Vector3(right ? at.xMax - inset : at.xMin + inset, up ? at.yMax - inset : at.yMin + inset, z - high);
			}
			for (int a = 0; a < 4; a++)
			{
				int b = (a + 1) % 4;
				Vector3 along = Corner(b, 0f, 0f) - Corner(a, 0f, 0f), inward = (new Vector3(at.center.x, at.center.y, z) - (Corner(a, 0f, 0f) + Corner(b, 0f, 0f)) * 0.5f).normalized;
				m.Facet(Trim, Vector3.back - inward, along, Corner(a, 0f, 0f), Corner(b, 0f, 0f), Corner(b, wide * 0.35f, proud), Corner(a, wide * 0.35f, proud));
				m.Facet(Trim, Vector3.back + inward * 0.4f, along, Corner(a, wide * 0.35f, proud), Corner(b, wide * 0.35f, proud), Corner(b, wide, 0f), Corner(a, wide, 0f));
			}
		}

		private static void Dado(Mason m)
		{
			BuiltStyle.Strip(m, Trim, -Half, Half, m.Far
				? new[] { new Vector2(Z - 0.05f, 1.02f), new Vector2(Z - 0.05f, 1.14f) }
				: new[] { new Vector2(Z, 1f), new Vector2(Z - 0.03f, 1.04f), new Vector2(Z - 0.03f, 1.08f), new Vector2(Z - 0.07f, 1.11f), new Vector2(Z - 0.07f, 1.15f), new Vector2(Z, 1.17f) }, false);
		}

		private static void Dentils(Mason m, BuiltWalls.Height height)
		{
			for (int i = 0; i < 20 && height.Crown && !m.Far; i++)
			{
				float x = -Half + (i + 0.5f) * 0.25f;
				m.Block(Trim, new Vector3(x - 0.06f, height.Top - 0.35f, Z - 0.135f), new Vector3(x + 0.06f, height.Top - 0.23f, Z - 0.07f), 0f, Mason.Faces.Front | Mason.Faces.Sides | Mason.Faces.Below);
			}
		}

		private static KitPiece Panelled(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Panelled", 1.2f, -0.2f);
			style.Face(m, height);
			style.Dress(m, height);
			Dado(m);
			Dentils(m, height);
			for (int i = -1; i <= 1 && !far; i++)
			{
				float half = i == 0 ? 0.62f : 0.5f;
				Framed(m, Rect.MinMaxRect(i * 1.32f - half, 1.4f, i * 1.32f + half, 3.6f), 0.09f, 0.05f);
				Framed(m, Rect.MinMaxRect(i * 1.32f - half, 0.5f, i * 1.32f + half, 0.92f), 0.06f, 0.035f);
			}
			Back(m, height);
			return m.Piece;
		}

		private static KitPiece Pilasters(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Pilasters", 0.8f, -0.2f);
			style.Face(m, height);
			style.Dress(m, height);
			Dentils(m, height);
			float foot = height.Foot ? 0.4f : 0f, head = height.Top - (height.Crown ? 0.6f : 0f);
			for (int s = -1; s <= 1; s += 2)
			{
				const float half = 0.24f;
				float x = s * 1.25f;
				if (far)
				{
					m.Block(Trim, new Vector3(x - half, foot, Z - 0.1f), new Vector3(x + half, head, Z), 0f, Mason.Faces.Front | Mason.Faces.Sides | (height.Foot ? 0 : Mason.Faces.Below) | (height.Crown ? 0 : Mason.Faces.Over));
					continue;
				}
				float low = height.Foot ? foot + 0.22f : 0f, high = height.Crown ? head - 0.3f : head;
				const int strips = 9;
				for (int i = 0; i < strips; i++)
				{
					// Hollows between fillets.
					float a = x - half + i * half * 2f / strips, b = a + half * 2f / strips, mid = (a + b) * 0.5f, z = Z - 0.09f, deep = Z - 0.055f;
					if ((i & 1) == 0)
					{
						m.Plane(Trim, a, b, low, high, z);
						continue;
					}
					m.Facet(Trim, new Vector3(1f, 0f, -0.5f), Vector3.up, new Vector3(a, low, z), new Vector3(mid, low, deep), new Vector3(mid, high, deep), new Vector3(a, high, z));
					m.Facet(Trim, new Vector3(-1f, 0f, -0.5f), Vector3.up, new Vector3(mid, low, deep), new Vector3(b, low, z), new Vector3(b, high, z), new Vector3(mid, high, deep));
				}
				for (int e = -1; e <= 1; e += 2)
				{
					m.Face(Trim, Vector3.right * e, Vector3.up, new Vector3(x + e * half, low, Z), new Vector3(x + e * half, low, Z - 0.09f), new Vector3(x + e * half, high, Z - 0.09f), new Vector3(x + e * half, high, Z));
				}
				for (int end = 0; end < 2; end++)
				{
					float y = end == 0 ? low : high;
					if (end == 0 ? !height.Foot : !height.Crown)
					{
						// Along the hollows' own line: a plain lid would hang out over them and show its back.
						for (int i = 0; i < strips * 2; i++)
						{
							bool hollow = (i / 2 & 1) == 1;
							float a = x - half + i * half / strips, b = a + half / strips, za = hollow && (i & 1) == 1 ? Z - 0.055f : Z - 0.09f, zb = hollow && (i & 1) == 0 ? Z - 0.055f : Z - 0.09f;
							m.Facet(Trim, end == 0 ? Vector3.down : Vector3.up, Vector3.right, new Vector3(a, y, Z), new Vector3(b, y, Z), new Vector3(b, y, zb), new Vector3(a, y, za));
						}
					}
				}
				if (height.Foot)
				{
					m.Block(Trim, new Vector3(x - half - 0.05f, foot, Z - 0.12f), new Vector3(x + half + 0.05f, low, Z), 0.03f, OnWall & ~Mason.Faces.Below);
				}
				if (height.Crown)
				{
					m.Block(Trim, new Vector3(x - half - 0.02f, high, Z - 0.12f), new Vector3(x + half + 0.02f, high + 0.07f, Z), 0.02f, OnWall);
					m.Block(Trim, new Vector3(x - half - 0.08f, head - 0.1f, Z - 0.16f), new Vector3(x + half + 0.08f, head, Z), 0.02f, OnWall);
					for (int i = -1; i <= 1; i++)
					{
						m.Boss(Trim, x + i * 0.17f - 0.08f, x + i * 0.17f + 0.08f, high + 0.07f, head - 0.1f, Z, 0.14f, 0.045f);
					}
				}
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>An arch that is only drawn on the wall, for a painting or a mirror.</summary>
		private static KitPiece Blind(BuiltStyle style, bool far, BuiltWalls.Height height)
		{
			Mason m = style.Wall(far, height, "Wall Blind Arch", 0.6f, -0.3f);
			style.Face(m, height);
			style.Dress(m, height);
			Dado(m);
			Dentils(m, height);
			if (!far)
			{
				const float half = 1.15f, spring = 2.75f, rise = 0.75f;
				for (int s = -1; s <= 1; s += 2)
				{
					m.Block(Trim, new Vector3(s * half - 0.07f, 1.17f, Z - 0.075f), new Vector3(s * half + 0.07f, spring, Z), 0.025f, Mason.Faces.Front | Mason.Faces.Sides | Mason.Faces.Below);
					m.Block(Trim, new Vector3(s * half - 0.12f, spring, Z - 0.1f), new Vector3(s * half + 0.12f, spring + 0.1f, Z), 0.02f, OnWall);
				}
				for (int i = 0; i < 8; i++)
				{
					BuiltWalls.Wedge(m, Mathf.PI * (1f - i / 8f), Mathf.PI * (1f - (i + 1) / 8f), half - 0.08f, half + 0.1f, spring + 0.1f, rise - 0.15f, rise + 0.03f, 0.075f, i == 0, i == 7);
				}
				m.Boss(Trim, -0.12f, 0.12f, spring + rise - 0.12f, spring + rise + 0.24f, Z, 0.13f, 0.04f);
			}
			Back(m, height);
			return m.Piece;
		}

		// ── What ran, and what grew ───────────────────────────────────

		/// <summary>What ran down over the wall and set: a sheet of it from the ceiling, in tongues.</summary>
		private static KitPiece Curtain(BuiltStyle style, bool far, BuiltWalls.Height height, int variant)
		{
			Mason m = style.Wall(far, height, $"Wall Curtain {variant + 1}", variant == 0 ? 1.2f : 0.8f);
			style.Face(m, height);
			style.Dress(m, height, head: far);
			if (far)
			{
				Back(m, height);
				return m.Piece;
			}
			const int nu = 25, nv = 5;
			var tongue = new float[nu + 1];
			float top = height.Top, at = -Half, next = -Half + m.Random.Range(0.3f, 0.7f), reach = 0.6f;
			for (int i = 0; i <= nu; i++)
			{
				float x = -Half + i * 5f / nu;
				if (x > next)
				{
					at = next;
					next += m.Random.Range(0.45f, 1.1f);
					reach = m.Random.Range(0.5f, variant == 0 ? 1.9f : 3.3f);
				}
				// Each tongue its own length; between two the sheet draws back up.
				float t = Mathf.Clamp01((x - at) / (next - at)), bell = 4f * t * (1f - t);
				tongue[i] = i == 0 || i == nu ? 0.45f : 0.4f + reach * bell * bell;
				if (Mathf.Abs(x) < 0.65f && height.Crown)
				{
					// None behind a torch.
					tongue[i] = Mathf.Min(tongue[i], top - 3f);
				}
			}
			Vector3 P(int i, int j)
			{
				float t = j / (float)nv;
				float spread = height.Crown ? 0.06f * (1f - t) * (1f - t) : 0f;
				return new Vector3(-Half + i * 5f / nu, top - tongue[i] * t, Z + (j == nv ? 0.01f : 0f) - spread - (0.01f + 0.07f * Mathf.Clamp01(tongue[i] * 0.6f)) * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * t)));
			}
			m.Sheet(Trim, nu, nv, P, (i, j) => new Vector2(P(i, j).x, P(i, j).y), Vector3.back);
			for (int i = 0; i < 5 && height.Crown; i++)
			{
				Cone(m, Trim, new Vector3(m.Random.Range(-2.1f, 2.1f), top - 0.05f, Z - m.Random.Range(0.02f, 0.05f)), m.Random.Range(0.25f, 0.8f));
			}
			Back(m, height);
			return m.Piece;
		}

		/// <summary>An icicle or what is like one, never lower than a tall head.</summary>
		private static void Cone(Mason m, DungeonSurface surface, Vector3 from, float length)
		{
			length = Mathf.Min(from.y - 3.35f, length);
			if (length < 0.1f || m.Far)
			{
				return;
			}
			float r = 0.03f + length * 0.055f;
			m.Stand(from, Vector3.right, Vector3.down, Vector3.forward);
			m.Turn(surface, Vector3.zero, new[] { new Vector2(r, -0.03f), new Vector2(r * 0.6f, length * 0.5f), new Vector2(0.004f, length) }, 5, smooth: true);
			m.Home();
		}

		/// <summary>Upright prisms side by side against the wall, broken off at every height; some hang from over it.</summary>
		private static KitPiece Prisms(BuiltStyle style, bool far, BuiltWalls.Height height, int variant)
		{
			Mason m = style.Wall(far, height, $"Wall Prisms {variant + 1}", variant == 0 ? 1.2f : 0.9f);
			bool cubes = style.Shape == KitShape.Salt, hangs = height.Crown && variant == 0 && !far;
			style.Face(m, height);
			style.Dress(m, height, foot: far, head: !hangs);
			int n = cubes ? 8 : 11;
			float wide = 5f / n;
			for (int i = 0; i < n && !far; i++)
			{
				float x = -Half + (i + 0.5f) * wide;
				bool torch = Mathf.Abs(x) < 0.75f;
				if (hangs)
				{
					Prism(m, x, wide * 0.5f, height.Top, height.Top - m.Random.Range(0.35f, 1.1f), m.Random.Range(0.045f, 0.12f), cubes, style.Shape == KitShape.Crystal);
				}
				if (height.Foot || m.Random.Chance(0.5f))
				{
					Prism(m, x, wide * 0.5f, 0f, m.Random.Range(0.25f, torch ? 1.1f : cubes ? 1.5f : 2.6f), m.Random.Range(0.045f, 0.12f), cubes, style.Shape == KitShape.Crystal);
				}
			}
			Back(m, height);
			return m.Piece;
		}

		private static void Prism(Mason m, float x, float half, float from, float to, float proud, bool cube, bool blade)
		{
			float z = Z - proud, c = cube ? half * 0.96f : half * 0.52f, up = Mathf.Sign(to - from), tilt = m.Random.Range(-0.05f, 0.05f), end = to - up * (blade ? half * 1.1f : 0f);
			var tip = new Vector3(x, to, Z);
			Vector3 P(float side, float y, float depth) => new Vector3(x + side, y, depth);
			m.Face(Trim, Vector3.back, Vector3.up, P(-c, from, z), P(c, from, z), P(c, end + tilt, z), P(-c, end - tilt, z));
			for (int s = -1; s <= 1; s += 2)
			{
				m.Facet(Trim, new Vector3(s, 0f, -0.3f), Vector3.up, P(s * c, from, z), P(s * half, from, Z), P(s * half, end + s * tilt, Z), P(s * c, end + s * tilt, z));
				if (blade)
				{
					m.Facet(Trim, new Vector3(s, up, -0.3f), Vector3.up, P(s * c, end + s * tilt, z), P(s * half, end + s * tilt, Z), tip);
				}
			}
			if (from < 0.01f && m.Piece.Role >= DungeonRole.WallMid)
			{
				m.Face(Trim, Vector3.down * up, Vector3.right, P(-half, from, Z), P(-c, from, z), P(c, from, z), P(half, from, Z));
			}
			if (blade)
			{
				m.Facet(Trim, new Vector3(0f, up, -1f), Vector3.up, P(-c, end - tilt, z), P(c, end + tilt, z), tip);
				return;
			}
			m.Facet(Trim, Vector3.up * up, Vector3.right, P(-half, end - tilt, Z), P(-c, end - tilt, z), P(c, end + tilt, z), P(half, end + tilt, Z));
		}

		// ── Over an opening ───────────────────────────────────────────

		private static void Over(BuiltStyle style, Mason m, BuiltWalls.Height height, float half, float top)
		{
			if (m.Far)
			{
				return;
			}
			float side = half + style.RimWide;
			switch (style.Shape)
			{
				case KitShape.Temple:
					// A roll and a flaring hollow over it, as over every great door.
					BuiltStyle.Strip(m, Trim, -side - 0.04f, side + 0.04f, new[] { new Vector2(Z, top + 0.4f), new Vector2(Z - 0.1f, top + 0.43f), new Vector2(Z - 0.06f, top + 0.46f), new Vector2(Z - 0.08f, top + 0.52f), new Vector2(Z - 0.14f, top + 0.6f), new Vector2(Z - 0.14f, top + 0.64f), new Vector2(Z, top + 0.66f) }, false, true);
					break;
				case KitShape.Palace:
					m.Boss(Trim, -0.13f, 0.13f, top + 0.03f, top + 0.4f, Z - 0.11f, 0.04f, 0.03f);
					if (height.Top > top + 1f)
					{
						BuiltStyle.Strip(m, Trim, -half - 0.5f, half + 0.5f, new[] { new Vector2(Z, top + 0.4f), new Vector2(Z - 0.05f, top + 0.44f), new Vector2(Z - 0.145f, top + 0.52f), new Vector2(Z - 0.145f, top + 0.56f), new Vector2(Z, top + 0.58f) }, false, true);
					}
					break;
				case KitShape.Rough:
					// Great stones that were lifted there once.
					Stone(m, Trim, new Rect(-0.55f, top + 0.03f, 1.1f, 0.44f), 0.145f);
					Stone(m, Trim, new Rect(-side - 0.08f, 0.05f, style.RimWide + 0.05f, 0.62f), 0.145f);
					Stone(m, Trim, new Rect(half + 0.03f, 0.9f, style.RimWide + 0.08f, 0.55f), 0.14f);
					break;
				case KitShape.Adobe:
					for (int i = -1; i <= 1; i++)
					{
						float r = i == 0 ? 0.15f : 0.11f;
						m.Boss(Trim, i * 0.62f - r, i * 0.62f + r, top + 0.4f, top + 0.4f + r * 2f, Z, 0.03f, r * 0.6f);
					}
					break;
			}
		}
	}
}
#endif
