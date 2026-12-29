#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The cave kit's walls and openings: rock that leans, juts and breaks as it likes inside its cell and runs into the shared
	/// lines at its edges.
	/// </summary>
	internal static class CaveWalls
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Rubble = DungeonSurface.Rubble;
		private const float Half = CaveRock.Half, Storey = CaveRock.Storey, Under = CaveRock.Under, W = DungeonMesher.HalfWall;
		/// <summary>Degrees past which an edge of rock stays sharp.</summary>
		internal const float Crease = 36f;
		/// <summary>How far the rock over a door stands out, where the sign of its lock is wedged in.</summary>
		internal const float Sign = 0.74f;
		private const float Mount = 0.5f, Stand = 0.7f;

		private static readonly string[] Kinds = { "Rough", "Bedded", "Brow", "Boulders", "Hollow", "Cleft" };
		private static readonly float[] Weights = { 1f, 1f, 0.8f, 0.8f, 0.6f, 0.5f };

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int h = 0; h < 4; h++)
			{
				var height = new BuiltWalls.Height(h);
				for (int k = 0; k < Kinds.Length; k++)
				{
					yield return Face(far, height, k);
				}
				for (int v = 0; v < 2; v++)
				{
					yield return Mouth(far, DungeonRole.Arch, height, v);
					yield return Mouth(far, DungeonRole.Door, height, v);
				}
				yield return Mouth(far, DungeonRole.Secret, height, 0);
			}
			for (int v = 0; v < 2; v++)
			{
				yield return Reveal(far, DungeonRole.ArchReveal, v, DungeonMesher.ArchHalfWidth, DungeonMesher.ArchSpring, DungeonMesher.ArchRise);
				yield return Reveal(far, DungeonRole.DoorReveal, v, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise);
			}
			yield return Hem(far);
		}

		internal static Mason Begin(bool far, DungeonRole role, string name, float weight = 1f, float worn = 0f, KitShape shape = KitShape.Usual)
		{
			var m = new Mason(role, name, far, shape);
			m.Piece.Weight = weight;
			m.Piece.Worn = worn;
			return m;
		}

		// ── The usual rock ────────────────────────────────────────────

		/// <summary>How far out of the even face the rock stands, metres, before it is held at the shared lines.</summary>
		internal static float Rock(float x, float y, int seed)
		{
			float broad = CaveRock.Noise(x * 0.42f + 3f, y * 0.38f, seed + 5);
			return 0.46f * CaveRock.Broken(x, y, seed) + 0.16f * CaveRock.Beds(x, y, seed + 2) + 0.34f * broad;
		}

		/// <summary>The rock closes in over one's head, so a passage is round and not a box.</summary>
		internal static float Lean(float y, in BuiltWalls.Height h) => h.Crown ? 0.24f * CaveRock.Smooth(2.3f, 4.1f, y) : 0.1f * CaveRock.Smooth(3.2f, 4.4f, y);

		private static KitPiece Face(bool far, BuiltWalls.Height height, int kind)
		{
			Mason m = Begin(far, DungeonRole.Wall + height.Index, $"Rock Wall {Kinds[kind]} {height.Name}", Weights[kind]);
			bool flat = m.Piece.Flat = kind < 2;
			int seed = 40 + kind * 17 + height.Index * 5;
			float side = (seed + height.Index & 1) == 0 ? 1f : -1f;
			var boulders = new List<Vector4>();
			if (kind == 3 && height.Foot)
			{
				// One as high as a table, and what broke off it.
				boulders.Add(new Vector4(side * 0.7f, 0.3f, 0.5f, 0.68f));
				boulders.Add(new Vector4(side * -0.55f, 0.12f, 0.55f, 0.48f));
				boulders.Add(new Vector4(side * -1.45f, 0.08f, 0.5f, 0.36f));
				boulders.Add(new Vector4(side * 1.62f, 0.05f, 0.5f, 0.4f));
			}
			float Relief(float x, float y)
			{
				switch (kind)
				{
					case 0:
						return 0.95f * Rock(x, y, seed) - 0.5f;
					case 1:
						return 0.62f * CaveRock.Beds(x, y, seed, 0.7f, side * 0.16f) + 0.2f * CaveRock.Noise(x * 0.5f, y * 0.4f, seed) - 0.5f;
					case 2:
						// A bed that sticks out over one's head, washed out under it.
						float edge = 2.35f + 0.35f * CaveRock.Noise(x * 0.7f, 1f, seed) + 0.1f * x * side, over = CaveRock.Smooth(edge, edge + 0.16f, y) * (1f - CaveRock.Smooth(edge + 0.55f, edge + 1.5f, y));
						return Rock(x, y, seed) - 0.36f + over * (0.4f + 0.2f * CaveRock.Noise(x * 1.1f, 5f, seed)) - 0.12f * CaveRock.Patch(x, y, 0f, 1.5f, 1.2f, 0.5f, 0.8f);
					case 3:
						return Rock(x, y, seed) - 0.3f;
					case 4:
						// A hollow deep enough to look into, its floor a sill.
						float cx = side * 0.4f, dx = (x - cx) / 1.15f, dy = (y - 1.5f) / (y < 1.5f ? 0.62f : 1.05f), r = Mathf.Sqrt(dx * dx + dy * dy);
						return Rock(x, y, seed) - 0.12f - 0.62f * (1f - CaveRock.Smooth(0.45f, 1.05f, r + 0.25f * (CaveRock.Noise(x * 1.7f, y * 1.7f, seed) - 0.5f)));
					default:
						// A cleft from floor to roof, one side of it farther out than the other.
						float at = side * 0.35f + 0.5f * (CaveRock.Noise(1f, y * 0.7f, seed) - 0.5f), off = (x - at) * side;
						return Rock(x, y, seed) - 0.34f + 0.3f * CaveRock.Smooth(0f, 0.12f, off) * (1f - CaveRock.Smooth(0.3f, 1.5f, off)) - Mathf.Lerp(0.34f, 0.6f, CaveRock.Smooth(1.9f, 2.6f, y)) * (1f - CaveRock.Smooth(0.03f, 0.2f, Mathf.Abs(off + 0.09f)));
				}
			}
			float Depth(float x, float y)
			{
				float even = CaveRock.Even(x, y, height, far), loose = CaveRock.Loose(x, y, height), depth = even + loose * (Relief(x, y) + Lean(y, height));
				if (flat)
				{
					float mount = CaveRock.Patch(x, y, 0f, 1.85f, 0.48f, 0.67f, 0.5f);
					depth = Mathf.Lerp(Mathf.Min(depth, Mathf.Lerp(Stand - 0.01f, 0.84f, CaveRock.Smooth(2.2f, 2.8f, y))), Mount, mount);
				}
				foreach (Vector4 b in boulders)
				{
					depth = Mathf.Max(depth, CaveRock.Boulder(x, y, b, b.w, seed));
				}
				return Mathf.Clamp(depth, flat ? 0.24f : 0.13f, 1.22f);
			}
			// Where a torch hangs the face has to stay as true as it is.
			Raise(m, height, Depth, flat ? 130 : 160, Crease, flat ? Hung : (Func<float, float, float>)null);
			if (kind == 3 && height.Foot)
			{
				for (int i = 0; i < 3; i++)
				{
					float size = m.Random.Range(0.16f, 0.3f);
					m.Lump(Rubble, new Vector3(m.Random.Range(-1.9f, 1.9f), size * 0.15f, -0.78f - m.Random.Range(0f, 0.12f)), size);
				}
			}
			return m.Piece;
		}

		/// <summary>How much a place on a flat wall matters: the level field for a torch keeps its four corners.</summary>
		internal static float Hung(float x, float y)
		{
			bool corner = Mathf.Abs(Mathf.Abs(x) - CaveRock.Fine * 3f) < 0.01f && (Mathf.Abs(y - 1.25f) < 0.01f || Mathf.Abs(y - 2.5f) < 0.01f);
			return corner ? float.PositiveInfinity : Mathf.Abs(x) < 0.5f && y > 1.1f && y < 2.6f ? 100f : 1f;
		}

		/// <summary>
		/// Puts up a whole wall of a relief: its face, its lid where it ends under the open, and what is solid of it. What stands
		/// before the face and is as solid goes into <paramref name="solid"/>.
		/// </summary>
		internal static void Raise(Mason m, BuiltWalls.Height height, Func<float, float, float> depth, int triangles, float crease, Func<float, float, float> worth = null, Func<float, float, float> solid = null)
		{
			float[] xs = CaveRock.Steps(-Half, Half), ys = CaveRock.Steps(height.Foot ? CaveRock.Sunk : 0f, height.Top);
			int nu = xs.Length - 1, nv = ys.Length - 1;
			// What two walls share has to stay to the hair, from afar too, and so does the place of a torch.
			Func<float, float, float> soft = Soft(depth), seen = !m.Far ? depth : (x, y) => worth != null && worth(x, y) > 1f ? depth(x, y) : Mathf.Lerp(depth(x, y), soft(x, y), CaveRock.Loose(x, y, height));
			float Deep(int i, int j)
			{
				// Under the floor and over the ceiling it is not seen, and straight.
				bool blind = j == 0 && height.Foot || j == nv && height.Crown;
				return i == 0 || i == nu || blind ? RockProfile.Wall(ys[j], m.Far) : seen(xs[i], ys[j]);
			}
			new CaveSheet(nu, nv, (i, j) => new Vector3(xs[i], ys[j], -Deep(i, j)), (i, j) => new Vector2(xs[i], ys[j]), (i, j) => CaveRock.Keeps(xs[i], ys[j], height) || i > 0 && i < nu && i % (m.Far ? nu / 2 : nu / 4) == 0, (i, j) => CaveRock.Light(xs[i], ys[j], height), worth == null ? (Func<int, int, float>)null : (i, j) => worth(xs[i], ys[j]))
				.Loosen((i, j) => j == 0 ? height.Foot : height.Crown).Thin(m.Far ? triangles / 7 : triangles, m.Far).Put(m, Wall, Vector3.back, crease);
			Lid(m, height);
			Solid(m, height, solid ?? depth);
		}

		/// <summary>A relief without what is too small to be seen from afar, which would only keep triangles from being drawn together.</summary>
		internal static Func<float, float, float> Soft(Func<float, float, float> relief)
		{
			return (x, y) =>
			{
				float sum = 0f;
				for (int k = 0; k < 9; k++)
				{
					sum += relief(x + (k % 3 - 1) * 0.3f, y + (k / 3 - 1) * 0.3f);
				}
				return sum / 9f;
			};
		}

		/// <summary>The top of a wall that ends under the open, seen from the floor beside it.</summary>
		internal static void Lid(Mason m, in BuiltWalls.Height height)
		{
			if (height.Crown)
			{
				return;
			}
			// It falls a little to the back: level, it would shine through a floor that lies over it.
			const float back = Storey - 0.015f;
			var line = new List<Vector3> { new Vector3(-Half, back, 0f) };
			for (float x = -Half; x < Half + 0.01f; x += RockProfile.Step * 2f)
			{
				line.Add(new Vector3(x, Storey, -RockProfile.Joint(x)));
			}
			line.Add(new Vector3(Half, back, 0f));
			m.Face(Wall, Vector3.up, Vector3.right, line.ToArray());
		}

		/// <summary>
		/// What stops a body: a few upright faces along the rock at a body's height, leaning back from what lies at its foot
		/// too steeply to be stood on.
		/// </summary>
		private static void Solid(Mason m, BuiltWalls.Height height, Func<float, float, float> depth)
		{
			const int n = 5;
			const float knee = 0.35f, chest = 1.25f, ends = 0.55f;
			// From afar the rock is drawn with so few faces that it cuts deeper into a hollow than it should.
			// Down past the floor, for who looks or falls up along it out of a hole.
			float foot = height.Foot ? CaveRock.Sunk : 0f, slack = m.Far ? -0.22f : 0.1f;
			var low = new float[n + 1];
			var high = new float[n + 1];
			var even = new float[n + 1];
			for (int i = 0; i <= n; i++)
			{
				float x = -Half + i * DungeonPlan.CellSize / n, sum = 0f;
				low[i] = high[i] = even[i] = ends;
				if (i == 0 || i == n)
				{
					continue;
				}
				for (float y = 0.9f; y < 2.1f; y += 0.15f)
				{
					sum += (depth(x - 0.2f, y) + depth(x, y) + depth(x + 0.2f, y)) / 3f / 8f;
				}
				high[i] = Mathf.Clamp(sum, 0.3f, 0.9f);
				float most = 0f;
				for (float y = 0.1f; y < 0.6f; y += 0.1f)
				{
					most = Mathf.Max(most, depth(x, y));
				}
				low[i] = height.Foot ? Mathf.Clamp(most - 0.05f, high[i], high[i] + 0.45f) : high[i];
				// Never far in front of what is seen, where the rock goes back.
				float shy = 9f, shin = 9f;
				for (float a = x - 0.6f; a < x + 0.65f; a += 0.15f)
				{
					for (float y = 0.05f; y < 2.3f; y += 0.15f)
					{
						float there = Mathf.Max(0.1f, depth(a, y) + slack);
						shy = Mathf.Min(shy, there);
						shin = y < knee ? Mathf.Min(shin, there) : shin;
					}
				}
				high[i] = Mathf.Min(high[i], shy);
				low[i] = height.Foot ? Mathf.Clamp(low[i], high[i], Mathf.Max(high[i], shin)) : high[i];
			}
			Vector3 P2(float x, float deep, float y) => new Vector3(x, y, -deep);
			for (int i = 0; i < n; i++)
			{
				float a = -Half + i * DungeonPlan.CellSize / n, b = a + DungeonPlan.CellSize / n;
				Vector3 P(int k, float[] d, float y) => new Vector3(k == i ? a : b, y, -d[k]);
				bool slope = low[i] > high[i] + 0.01f || low[i + 1] > high[i + 1] + 0.01f;
				if (slope)
				{
					m.SolidFace(P(i, low, foot), P(i + 1, low, foot), P(i + 1, low, knee), P(i, low, knee), Vector3.back);
					m.SolidFace(P(i, low, knee), P(i + 1, low, knee), P(i + 1, high, chest), P(i, high, chest), Vector3.back);
				}
				if (height.Foot)
				{
					// Closed from below: over a hole in the floor the rock's foot reaches out past the brink.
					float[] sole = slope ? low : high;
					m.SolidFace(P(i, sole, foot), P(i + 1, sole, foot), new Vector3(b, foot, 0f), new Vector3(a, foot, 0f), Vector3.down);
				}
				// Where another storey of it stands over or under this one both have to be as deep.
				float from = slope ? chest : foot, to = height.Top;
				if (!height.Foot)
				{
					m.SolidFace(P(i, even, 0f), P(i + 1, even, 0f), P(i + 1, high, knee), P(i, high, knee), Vector3.back);
					from = knee;
				}
				if (!height.Crown)
				{
					to = Storey - knee;
					m.SolidFace(P(i, high, to), P(i + 1, high, to), P(i + 1, even, Storey), P(i, even, Storey), Vector3.back);
				}
				m.SolidFace(P(i, high, from), P(i + 1, high, from), P(i + 1, high, to), P(i, high, to), Vector3.back);
				if (!height.Crown)
				{
					m.SolidFace(P(i, even, Storey), P(i + 1, even, Storey), new Vector3(b, Storey, 0f), new Vector3(a, Storey, 0f), Vector3.up);
					if (i == 0 || i == n - 1)
					{
						// A flight that comes up beside it lies a little under its top: there its end is reached.
						int k = i == 0 ? 0 : n;
						float x = k == 0 ? -Half : Half;
						m.SolidFace(P2(x, high[k], to), P2(x, even[k], Storey), new Vector3(x, Storey, 0f), new Vector3(x, to, 0f), k == 0 ? Vector3.left : Vector3.right);
					}
				}
			}
		}

		// ── Openings ──────────────────────────────────────────────────

		/// <summary>Points along a line of corners, as many as asked for, with every corner among them at the place given.</summary>
		private static Vector2[] Along(IReadOnlyList<(int At, Vector2 P)> corners)
		{
			var line = new Vector2[corners[corners.Count - 1].At + 1];
			for (int k = 0; k + 1 < corners.Count; k++)
			{
				for (int i = corners[k].At; i <= corners[k + 1].At; i++)
				{
					line[i] = Vector2.Lerp(corners[k].P, corners[k + 1].P, (i - corners[k].At) / (float)(corners[k + 1].At - corners[k].At));
				}
			}
			return line;
		}

		/// <summary>The corners an opening's edge has, in every piece of rock round it: its foot, half way up its side, and its arch.</summary>
		private static List<Vector2> Edge(float half, float spring, float rise, float foot)
		{
			var edge = new List<Vector2> { new Vector2(-half, foot), new Vector2(-half, spring * 0.5f) };
			for (int i = 0; i <= KitShapes.ArchSides; i++)
			{
				edge.Add(KitShapes.Arch(i, half, spring, rise));
			}
			edge.Add(new Vector2(half, spring * 0.5f));
			edge.Add(new Vector2(half, foot));
			return edge;
		}

		/// <summary>The rock round an opening, rounded into it.</summary>
		private static KitPiece Mouth(bool far, DungeonRole role, BuiltWalls.Height height, int variant)
		{
			bool arch = role == DungeonRole.Arch, secret = role == DungeonRole.Secret;
			float half = arch ? DungeonMesher.ArchHalfWidth : DungeonMesher.DoorHalfWidth, spring = arch ? DungeonMesher.ArchSpring : DungeonMesher.DoorSpring, rise = arch ? DungeonMesher.ArchRise : DungeonMesher.DoorRise;
			Mason m = Begin(far, role + height.Index, $"Rock {role} {variant + 1} {height.Name}", variant == 0 ? 1f : 0.8f);
			int seed = 300 + (int)role + variant * 31 + height.Index * 7;
			Pierce(m, height, half, spring, rise, (x, y, away) =>
			{
				float even = CaveRock.Even(x, y, height, far), loose = CaveRock.Loose(x, y, height);
				float depth = even + loose * (0.95f * Rock(x, y, seed) - 0.42f + Lean(y, height));
				// A brow over the opening, and rock drawn back into it on both sides.
				depth += secret ? 0f : loose * 0.2f * CaveRock.Patch(x, y, variant * 0.3f, spring + rise + 0.35f, half * 0.6f, 0.05f, 0.5f);
				if (!arch)
				{
					// Where a lever hangs beside a door, and the sign over it.
					depth = Mathf.Lerp(depth, Mount, CaveRock.Patch(Mathf.Abs(x), y, 1.78f, 1.25f, 0.16f, 0.36f, 0.3f));
					depth = secret ? depth : Mathf.Lerp(depth, Sign, CaveRock.Patch(x, y, 0f, 3.86f, 0.3f, 0.26f, 0.5f));
				}
				float round = secret ? CaveRock.Smooth(0f, 0.16f, away) : Mathf.Sqrt(Mathf.Clamp01(1f - (1f - away / 0.42f) * (1f - Mathf.Min(1f, away / 0.42f))));
				return Mathf.Lerp(W, Mathf.Clamp(depth, 0.32f, 1.1f), round);
			}, arch ? 150 : 160, Crease);
			return m.Piece;
		}

		/// <summary>A wall's face with an opening in it. <paramref name="depth"/> also gets the metres from the opening's edge.</summary>
		internal static void Pierce(Mason m, BuiltWalls.Height height, float half, float spring, float rise, Func<float, float, float, float> depth, int triangles, float crease)
		{
			float foot = height.Foot ? CaveRock.Sunk : 0f, top = height.Top;
			float[] ys = CaveRock.Steps(foot, top), xs = CaveRock.Steps(-Half, Half);
			int up = ys.Length - 1, over = xs.Length - 1, nu = up * 2 + over;
			Vector2 Outer(int i) => i <= up ? new Vector2(-Half, ys[i]) : i < up + over ? new Vector2(xs[i - up], top) : new Vector2(Half, ys[nu - i]);
			// The opening's sides lie level with the cell's, its arch under the rest of them.
			int side = Array.FindIndex(ys, y => y > spring + 0.1f), middle = side / 2;
			List<Vector2> edge = Edge(half, spring, rise, foot);
			var corners = new List<(int, Vector2)> { (0, edge[0]), (middle, edge[1]) };
			for (int i = 0; i <= KitShapes.ArchSides; i++)
			{
				corners.Add((side + Mathf.RoundToInt((nu - side * 2) * i / (float)KitShapes.ArchSides), edge[i + 2]));
			}
			corners.Add((nu - middle, edge[edge.Count - 2]));
			corners.Add((nu, edge[edge.Count - 1]));
			Vector2[] inner = Along(corners);
			float[] rings = { 0f, 0.05f, 0.12f, 0.22f, 0.35f, 0.5f, 0.66f, 0.83f, 1f };
			int nv = rings.Length - 1;
			Vector2 P(int i, int r) => Vector2.Lerp(inner[i], Outer(i), rings[r]);
			new CaveSheet(nu, nv, (i, r) =>
			{
				Vector2 p = P(i, r);
				bool blind = height.Crown && p.y > top - 0.001f, rim = r == nv && Mathf.Abs(p.x) > Half - 0.001f;
				float away = (p - inner[i]).magnitude;
				float d = r == 0 ? W : rim || blind ? RockProfile.Wall(p.y, m.Far) : depth(p.x, p.y, away);
				if (height.Foot && (i == 0 || i == nu) && r > 0 && r < nv)
				{
					// Under the floor, and straight.
					d = Mathf.Lerp(W, RockProfile.Wall(p.y, m.Far), rings[r]);
				}
				return new Vector3(p.x, p.y, -d);
			}, P, (i, r) => r == 0 ? corners.Exists(c => c.Item1 == i) : r == nv && (i == up || i == up + over) || r == nv && (CaveRock.Keeps(P(i, r).x, P(i, r).y, height) || i > up && i < up + over && (i - up) % (m.Far ? over / 2 : over / 4) == 0), (i, r) => r == nv ? CaveRock.Light(P(i, r).x, P(i, r).y, height) : Vector3.zero, null, (i, r) => P(i, r) / CaveRock.Fine)
				.Loosen((i, r) => r == nv && height.Crown && i > up && i < up + over).Thin(m.Far ? 34 : triangles, m.Far).Put(m, Wall, Vector3.back, crease);
			Lid(m, height);
			SolidPierced(m, height, half, spring, rise);
		}

		/// <summary>Faces beside an opening and over it: they lean into it as the rock does and are never inside it.</summary>
		private static void SolidPierced(Mason m, BuiltWalls.Height height, float half, float spring, float rise)
		{
			const float deep = 0.55f, lean = 0.22f;
			float top = height.Top;
			for (int s = -1; s <= 1; s += 2)
			{
				Vector3 P(float across, float y, float z) => new Vector3(s * across, y, -z);
				m.SolidFace(P(Half, 0f, deep), P(half + lean, 0f, deep), P(half + lean, top, deep), P(Half, top, deep), Vector3.back);
				m.SolidFace(P(half + lean, 0f, deep), P(half, 0f, W), P(half, spring, W), P(half + lean, spring, deep), new Vector3(-s, 0f, -1f));
				m.SolidFace(P(half, 0f, W), P(half, 0f, 0f), P(half, spring, 0f), P(half, spring, W), Vector3.left * s);
				// Closed towards the other half of the opening, which may be of another kit.
				m.SolidFace(P(half, 0f, 0f), P(half + lean, 0f, 0f), P(half + lean, spring, 0f), P(half, spring, 0f), Vector3.forward);
				if (height.Foot)
				{
					// Closed from below, as there may be a hole in the floor before it.
					m.SolidFace(P(Half, 0f, deep), P(half + lean, 0f, deep), P(half + lean, 0f, 0f), P(Half, 0f, 0f), Vector3.down);
					m.SolidFace(P(half + lean, 0f, deep), P(half, 0f, W), P(half, 0f, 0f), P(half + lean, 0f, 0f), Vector3.down);
				}
				if (!height.Crown)
				{
					m.SolidFace(P(Half, top, deep), P(half + lean, top, deep), P(half + lean, top, 0f), P(Half, top, 0f), Vector3.up);
				}
			}
			for (int i = 0; i < KitShapes.ArchSides; i++)
			{
				Vector2 p = KitShapes.Arch(i, half, spring, rise), q = KitShapes.Arch(i + 1, half, spring, rise);
				Vector2 Out(Vector2 v) => new Vector2(v.x * (half + lean) / half, spring + (v.y - spring) * (rise + lean) / rise);
				Vector2 a = Out(p), b = Out(q);
				var down = new Vector3(-(p.x + q.x) * 0.2f, -1f, 0f);
				m.SolidFace(new Vector3(p.x, p.y, 0f), new Vector3(q.x, q.y, 0f), new Vector3(q.x, q.y, -W), new Vector3(p.x, p.y, -W), down);
				m.SolidFace(new Vector3(p.x, p.y, 0f), new Vector3(q.x, q.y, 0f), new Vector3(b.x, b.y, 0f), new Vector3(a.x, a.y, 0f), Vector3.forward);
				m.SolidFace(new Vector3(p.x, p.y, -W), new Vector3(q.x, q.y, -W), new Vector3(b.x, b.y, -deep), new Vector3(a.x, a.y, -deep), down + Vector3.back);
				m.SolidFace(new Vector3(a.x, a.y, -deep), new Vector3(b.x, b.y, -deep), new Vector3(b.x, top, -deep), new Vector3(a.x, top, -deep), Vector3.back);
				if (!height.Crown)
				{
					m.SolidFace(new Vector3(a.x, top, -deep), new Vector3(b.x, top, -deep), new Vector3(b.x, top, 0f), new Vector3(a.x, top, 0f), Vector3.up);
				}
			}
		}

		/// <summary>The rock inside an opening: hollowed between its two mouths, never narrower than the opening.</summary>
		private static KitPiece Reveal(bool far, DungeonRole role, int variant, float half, float spring, float rise)
		{
			Mason m = Begin(far, role, $"Rock {role} {variant + 1}", variant == 0 ? 1f : 0.7f);
			List<Vector2> edge = Edge(half, spring, rise, CaveRock.Sunk);
			var corners = new List<(int, Vector2)>();
			for (int i = 0; i < edge.Count; i++)
			{
				corners.Add((corners.Count == 0 ? 0 : corners[i - 1].Item1 + Mathf.Max(2, Mathf.RoundToInt((edge[i] - edge[i - 1]).magnitude / 0.2f)), edge[i]));
			}
			Vector2[] line = Along(corners);
			// From afar it is straight through.
			int deep = far ? 1 : 6;
			int seed = 500 + variant * 7 + (int)role;
			var run = new float[line.Length];
			for (int i = 1; i < line.Length; i++)
			{
				run[i] = run[i - 1] + (line[i] - line[i - 1]).magnitude;
			}
			new CaveSheet(line.Length - 1, deep, (i, r) =>
			{
				float t = r / (float)deep, z = Mathf.Lerp(-W, W, t), hollow = Mathf.Sin(t * Mathf.PI);
				Vector2 away = (line[i] - new Vector2(0f, Mathf.Min(line[i].y, spring))).normalized;
				Vector2 p = line[i] + away * (hollow * (0.05f + 0.3f * CaveRock.Noise(run[i] * 1.1f, z * 1.6f + 3f, seed) * CaveRock.Noise(run[i] * 0.6f, 9f, seed + 1)));
				return new Vector3(p.x, p.y, z);
			}, (i, r) => new Vector2(Mathf.Lerp(-W, W, r / (float)deep), run[i]), (i, r) => (r == 0 || r == deep) && corners.Exists(c => c.Item1 == i), null)
				.Thin(m.Far ? 20 : 56, m.Far).Put(m, Wall, Vector3.down, Crease);
			return m.Piece;
		}

		// ── The rock over an opening as wide as the cell ──────────────

		/// <summary>The underside of a wall that starts a storey up: from the ceiling beside it round into the wall's foot.</summary>
		private static KitPiece Hem(bool far)
		{
			Mason m = Begin(far, DungeonRole.WallHem, "Rock Hem");
			float[] xs = CaveRock.Steps(-Half, Half);
			int nu = xs.Length - 1;
			const int nv = 6;
			Vector3 P(int i, int j)
			{
				float x = xs[i], low = RockProfile.Ceiling(x, far) - Storey, deep = RockProfile.Joint(x, far), a = j * Mathf.PI * 0.5f / nv;
				// A quarter round, broken between its ends.
				float rough = i == 0 || i == nu || j == 0 || j == nv ? 0f : CaveRock.Smooth(0f, 0.5f, Half - Mathf.Abs(x)) * Mathf.Sin(a * 2f) * 0.3f * (CaveRock.Beds(x * 1.2f, j * 0.3f, 71) - 0.35f);
				return new Vector3(x, Mathf.Lerp(low, 0f, 1f - Mathf.Cos(a)) - rough, -deep * Mathf.Sin(a) - rough);
			}
			new CaveSheet(nu, nv, P, (i, j) => new Vector2(xs[i], (j - nv) * 0.17f), (i, j) => j == 0 || j == nv ? CaveRock.Sample(xs[i]) : (j & 1) == 0,
				(i, j) => j == nv ? new Vector3(-RockProfile.JointSlope(xs[i]), -RockProfile.WallSlope(0f), -1f) : Vector3.zero).Thin(far ? 20 : 72, far).Put(m, Wall, new Vector3(0f, -0.5f, -1f), Crease);
			// Its ends, where the wall over it turns a corner.
			for (int s = -1; s <= 1; s += 2)
			{
				var end = new List<Vector3> { new Vector3(s * Half, 0f, 0f) };
				for (int j = 0; j <= nv; j += 2)
				{
					end.Add(P(s < 0 ? 0 : nu, j));
				}
				m.Face(Wall, Vector3.right * s, Vector3.forward, end.ToArray());
				m.SolidFace(new Vector3(s * Half, 0f, 0f), new Vector3(s * Half, -0.5f, 0f), new Vector3(s * Half, -0.12f, -0.55f), new Vector3(s * Half, 0f, -0.55f), Vector3.right * s);
			}
			m.SolidFace(new Vector3(-Half, -0.5f, 0f), new Vector3(Half, -0.5f, 0f), new Vector3(Half, -0.12f, -0.55f), new Vector3(-Half, -0.12f, -0.55f), new Vector3(0f, -1f, -1f));
			m.SolidFace(new Vector3(-Half, -0.12f, -0.55f), new Vector3(Half, -0.12f, -0.55f), new Vector3(Half, 0f, -0.55f), new Vector3(-Half, 0f, -0.55f), Vector3.back);
			return m.Piece;
		}
	}
}
#endif
