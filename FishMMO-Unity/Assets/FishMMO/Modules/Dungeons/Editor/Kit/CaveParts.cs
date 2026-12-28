#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The rest of the cave kit: mouths to the outside, the throat between two caves, fallen rock, signs and false walls.</summary>
	internal static class CaveParts
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Trim = DungeonSurface.Trim, Rubble = DungeonSurface.Rubble, Iron = DungeonSurface.Iron;
		private const float Half = CaveRock.Half, Storey = CaveRock.Storey, Under = CaveRock.Under, W = DungeonMesher.HalfWall;

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int v = 0; v < 3; v++)
			{
				yield return Sill(far, v);
				yield return Brow(far, v);
				yield return Heap(far, v);
			}
			for (int s = -1; s <= 1; s += 2)
			{
				yield return Cheek(far, s < 0 ? DungeonRole.VistaEndLeft : DungeonRole.VistaEndRight, s, 0);
				yield return Cheek(far, s < 0 ? DungeonRole.VistaEndLeft : DungeonRole.VistaEndRight, s, 1);
				yield return Cheek(far, s < 0 ? DungeonRole.VistaEndLeftMid : DungeonRole.VistaEndRightMid, s, 0);
			}
			yield return Throat(far, 0);
			yield return Throat(far, 1);
			for (int i = 0; i < 6; i++)
			{
				yield return LockSign(far, i);
			}
			yield return FalseRock(far);
			yield return DartMouths(far);
		}

		// ── Mouths to the outside ─────────────────────────────────────

		/// <summary>A long back of rock along X, both its faces seen; <paramref name="outline"/> gives (z, y) by x and the way round it, 0 to 1.</summary>
		private static void Back(Mason m, Func<float, float, Vector2> outline, bool hangs, int triangles)
		{
			float[] xs = CaveRock.Steps(-Half, Half);
			int nu = xs.Length - 1;
			const int nv = 12;
			new CaveSheet(nu, nv, (i, j) =>
			{
				Vector2 p = outline(xs[i], j / (float)nv);
				return new Vector3(xs[i], p.y, p.x);
			}, (i, j) => new Vector2(xs[i], j * 0.16f), (i, j) => i == 0 || i == nu ? j % 2 == 0 : !m.Far && CaveRock.Sample(xs[i])).Thin(m.Far ? 34 : triangles, m.Far).Put(m, Wall, hangs ? Vector3.down : Vector3.up, CaveWalls.Crease);
			// Its neighbour may be lower than it, or there may be none.
			for (int s = -1; s <= 1; s += 2)
			{
				var end = new Vector3[nv / 2 + 1];
				for (int j = 0; j <= nv; j += 2)
				{
					Vector2 p = outline(s * Half, j / (float)nv);
					end[j / 2] = new Vector3(s * Half, p.y, p.x);
				}
				m.Face(Wall, Vector3.right * s, Vector3.forward, end);
			}
			if (hangs)
			{
				float back = outline(Half, 0f).x, front = outline(Half, 1f).x;
				m.Face(Wall, Vector3.up, Vector3.right, new Vector3(-Half, Storey, back), new Vector3(Half, Storey, back), new Vector3(Half, Storey, front), new Vector3(-Half, Storey, front));
			}
		}

		/// <summary>Straight between every other point of an outline at a cell's edge, so any two lie on each other there.</summary>
		private static Vector2 Joined(Func<float, Vector2> even, float t)
		{
			float low = Mathf.Min(5f, Mathf.Floor(t * 6f + 0.001f));
			return Vector2.Lerp(even(low / 6f), even((low + 1f) / 6f), t * 6f - low);
		}

		/// <summary>What is left of the wall at the foot of a hole in it.</summary>
		private static KitPiece Sill(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.VistaFoot, "Rock Sill " + (variant + 1));
			int seed = 810 + variant * 7;
			Vector2 Even(float t) => new Vector2(-0.52f * Mathf.Cos(t * Mathf.PI), 0.5f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.7f));
			Back(m, (x, t) =>
			{
				float loose = CaveRock.Smooth(0f, 0.5f, Half - Mathf.Abs(x));
				if (loose <= 0f)
				{
					return Joined(Even, t);
				}
				float high = 0.2f + 0.85f * CaveRock.Beds(x * 1.1f, 0.4f, seed) + 0.35f * (CaveRock.Noise(x * 0.7f, 2f, seed) - 0.3f), side = Mathf.Sin(t * Mathf.PI);
				Vector2 p = Even(t);
				p.y = Mathf.Lerp(p.y, Mathf.Min(1.1f, high) * Mathf.Pow(Mathf.Max(0f, side), 0.45f), loose);
				p.x *= 1f - 0.24f * loose * CaveRock.Beds(x + (t > 0.5f ? 7f : 0f), p.y, seed + 1, 0.4f);
				return p;
			}, false, 110);
			m.Solid(-Half, Half, 0f, 0.45f, -W, W);
			return m.Piece;
		}

		/// <summary>The torn roof over it.</summary>
		private static KitPiece Brow(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.VistaCrown, "Rock Brow " + (variant + 1));
			int seed = 830 + variant * 7;
			Vector2 Even(float t) => new Vector2(-0.55f * Mathf.Cos(t * Mathf.PI), Storey - 1f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.6f));
			Back(m, (x, t) =>
			{
				float loose = CaveRock.Smooth(0f, 0.5f, Half - Mathf.Abs(x));
				if (loose <= 0f)
				{
					return Joined(Even, t);
				}
				float drop = 0.72f + 0.85f * CaveRock.Beds(x * 1.1f, 0.4f, seed) + 0.3f * CaveRock.Noise(x * 0.8f, 1f, seed), side = Mathf.Sin(t * Mathf.PI);
				Vector2 p = Even(t);
				p.y = Mathf.Lerp(p.y, Storey - Mathf.Clamp(drop, 0.75f, 1.6f) * Mathf.Pow(Mathf.Max(0f, side), 0.4f), loose);
				p.x *= 1f - 0.24f * loose * CaveRock.Beds(x + (t > 0.5f ? 7f : 0f), p.y, seed + 1, 0.4f);
				return p;
			}, true, 110);
			m.Solid(-Half, Half, Under - 0.4f, Under + 0.25f, -W, W);
			return m.Piece;
		}

		/// <summary>The rock beside the hole, out of the wall that still stands there.</summary>
		private static KitPiece Cheek(bool far, DungeonRole role, int s, int variant)
		{
			Mason m = CaveWalls.Begin(far, role, $"Rock {role} {variant + 1}");
			float top = role == DungeonRole.VistaEndLeft || role == DungeonRole.VistaEndRight ? Under : Storey;
			float[] ys = CaveRock.Steps(-0.05f, top);
			int nv = ys.Length - 1, seed = 850 + variant * 5 + (s < 0 ? 0 : 3) + (int)role;
			const int nu = 14;
			Vector3 P(int i, int j)
			{
				float t = i / (float)nu, a = t * Mathf.PI, y = ys[j], root = RockProfile.Wall(y, far);
				if (i == 0 || i == nu)
				{
					return new Vector3(s * Half, y, i == 0 ? -root : 0.5f);
				}
				float round = Mathf.Sin(a), loose = CaveRock.Smooth(0f, 0.3f, Mathf.Min(y + 0.04f, top - y));
				float reach = 1.06f + loose * (0.62f * CaveRock.Beds(y * 0.8f + t * 0.6f, t * 1.3f, seed, 0.5f, 0.5f) + 0.42f * CaveRock.Noise(y * 0.7f, t, seed) - 0.5f);
				return new Vector3(s * (Half - Mathf.Clamp(reach, 0.72f, 1.62f) * Mathf.Pow(round, 0.45f)), y, Mathf.Lerp(-root, 0.5f, 0.5f - 0.5f * Mathf.Cos(a)));
			}
			new CaveSheet(nu, nv, P, (i, j) => new Vector2(s * (Half - i * 2.6f / nu), ys[j]), (i, j) => i == 0 || i == nu ? CaveRock.Sample(ys[j]) : i % 7 == 0, (i, j) => i == 0 ? new Vector3(0f, -RockProfile.WallSlope(ys[j]), -1f) : Vector3.zero)
				.Thin(far ? 40 : 120, far).Put(m, Wall, new Vector3(-s, 0f, 0f), CaveWalls.Crease);
			// Under it and over it there may be nothing but the open.
			m.Face(Wall, Vector3.down, Vector3.right, P(0, 0), P(nu / 2, 0), P(nu, 0));
			m.Face(Wall, Vector3.up, Vector3.right, P(0, nv), P(nu / 2, nv), P(nu, nv));
			m.Solid(s < 0 ? -Half : Half - 0.8f, s < 0 ? -Half + 0.8f : Half, 0f, top, -0.45f, 0.35f);
			return m.Piece;
		}

		private static KitPiece Heap(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Rubble, "Rock Rubble " + (variant + 1));
			for (int i = 0; i < 9; i++)
			{
				float a = m.Random.Range(0f, 6.28f), r = i < 2 ? 0.2f : m.Random.Range(0.35f, 0.85f), size = i < 2 ? m.Random.Range(0.45f, 0.68f) : m.Random.Range(0.12f, 0.34f);
				m.Lump(Rubble, new Vector3(Mathf.Cos(a) * r, size * 0.18f, Mathf.Sin(a) * r * 0.75f), size, 0.8f);
			}
			return m.Piece;
		}

		// ── Where one cave turns into another ─────────────────────────

		/// <summary>A throat of rock over the ends of both caves' walls: it swells out of the one and back into the other.</summary>
		private static KitPiece Throat(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Seam, "Rock Throat " + (variant + 1));
			const int up = 18, over = 20, nu = up * 2 + over, nv = 9;
			// No longer than the corners beside it are thick: in a room there is no wall for its ends to lie in.
			const float from = -0.58f, to = 0.62f;
			int seed = 870 + variant * 7;
			new CaveSheet(nu, nv, (i, k) =>
			{
				float t = k / (float)nv, z = Mathf.Lerp(from, to, t), grow = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.PI)), 0.6f);
				// Out of the rock at both ends, and never nearer the way through than a body needs.
				bool left = i <= up, right = i >= up + over;
				float rough = 0.3f * CaveRock.Beds(i * 0.3f, z, seed, 0.55f) + 0.2f * CaveRock.Noise(i * 0.12f, z * 0.8f, seed);
				float x = Mathf.Lerp(Half, Mathf.Min(1.97f, 1.76f + rough), grow), y = Mathf.Lerp(Under, 3.84f + rough, grow);
				int j = left ? i : nu - i;
				Vector3 p = left || right ? new Vector3(left ? -x : x, Mathf.Lerp(CaveRock.Sunk, y, j / (float)up), z) : new Vector3(Mathf.Lerp(-x, x, (i - up) / (float)over), y, z);
				// Its corners under the roof are cut off.
				float corner = Mathf.Max(0f, Mathf.Abs(p.x) + p.y - (1.72f + 3.98f));
				p.x -= Mathf.Sign(p.x) * corner * 0.5f * grow;
				p.y -= corner * 0.5f * grow;
				return p;
			}, (i, k) => new Vector2(k * 0.2f, i * 0.23f), (i, k) => i == 0 || i == nu ? k % 3 == 0 : i % 6 == 0 || i == up || i == up + over)
				.Thin(far ? 70 : 190, far).Put(m, Wall, Vector3.zero, CaveWalls.Crease, true, null, default, p => new Vector3(-p.x, 2f - p.y, 0f));
			for (int s = -1; s <= 1; s += 2)
			{
				Vector3 P(float x, float y, float z) => new Vector3(s * x, y, z);
				m.SolidFace(P(Half, 0f, from), P(1.9f, 0f, -0.3f), P(1.9f, Under, -0.3f), P(Half, Under, from), new Vector3(-s, 0f, -1f));
				m.SolidFace(P(1.9f, 0f, -0.3f), P(1.9f, 0f, 0.3f), P(1.9f, Under, 0.3f), P(1.9f, Under, -0.3f), Vector3.left * s);
				m.SolidFace(P(1.9f, 0f, 0.3f), P(Half, 0f, to), P(Half, Under, to), P(1.9f, Under, 0.3f), new Vector3(-s, 0f, 1f));
				m.SolidFace(P(Half, 0f, from), P(1.9f, 0f, -0.3f), P(1.9f, 0f, 0.3f), P(Half, 0f, to), Vector3.down);
				// Its back, for who comes round the corner.
				m.SolidFace(P(Half, 0f, from), P(Half, 0f, to), P(Half, Under, to), P(Half, Under, from), Vector3.right * s);
				m.Face(Wall, Vector3.right * s, Vector3.forward, P(Half, CaveRock.Sunk, from), P(Half, CaveRock.Sunk, to), P(Half, Under, to), P(Half, Under, from));
			}
			m.Solid(-1.9f, 1.9f, 4f, Under, -0.4f, 0.42f);
			return m.Piece;
		}

		// ── Signs, false walls and traps ──────────────────────────────

		/// <summary>The stone of a lock's colour in a rough block, wedged into the rock over its door.</summary>
		private static KitPiece LockSign(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.LockSign, "Rock Lock Sign " + (variant + 1));
			const float y = 3.86f, front = -CaveWalls.Sign - 0.1f;
			m.Block(Trim, new Vector3(-0.31f, y - 0.25f, front), new Vector3(0.29f, y + 0.27f, -W), 0.07f, Mason.Faces.All & ~Mason.Faces.Back);
			BuiltParts.Gem(m, new Vector3(0f, y, front), 0.17f, 0.09f, variant);
			return m.Piece;
		}

		/// <summary>Rock that is a door: as rough as the wall round it, and as thick as the opening is deep.</summary>
		private static KitPiece FalseRock(bool far)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.LeafSecret, "Rock Leaf Secret");
			const float half = DungeonMesher.DoorHalfWidth - 0.02f, middle = (DungeonMesher.DoorSpring + DungeonMesher.DoorRise) * 0.5f, foot = 0.015f, z = W - 0.02f;
			float Top(float x) => BuiltWalls.ArchHeight(x, DungeonMesher.DoorHalfWidth, DungeonMesher.DoorSpring, DungeonMesher.DoorRise) - 0.03f;
			const int nu = 16, nv = 20;
			float X(int i) => -half * Mathf.Cos(i * Mathf.PI / nu);
			m.Stand(Vector3.down * middle);
			for (int s = -1; s <= 1; s += 2)
			{
				new CaveSheet(nu, nv, (i, j) =>
				{
					float x = X(i), y = Mathf.Lerp(foot, Top(x), j / (float)nv), in_ = Mathf.Min(half - Mathf.Abs(x), Mathf.Min(y - foot, Top(x) - y));
					return new Vector3(x, y, s * (z + CaveRock.Smooth(0f, 0.3f, in_) * Mathf.Clamp(0.24f * CaveWalls.Rock(x * s + 5f, y, 88), 0f, 0.15f)));
				}, (i, j) => new Vector2(-s * X(i), Mathf.Lerp(foot, Top(X(i)), j / (float)nv)), (i, j) => i % 2 == 0 && j % 5 == 0 || i != 0 && i != nu && i % 2 == 0)
					.Thin(far ? 26 : 90, far).Put(m, Wall, Vector3.forward * s, CaveWalls.Crease);
				m.Face(Wall, Vector3.right * s, Vector3.forward, new Vector3(s * half, foot, -z), new Vector3(s * half, foot, z), new Vector3(s * half, Top(half), z), new Vector3(s * half, Top(half), -z));
			}
			for (int i = 0; i < nu; i += 2)
			{
				float a = X(i), b = X(i + 2);
				m.Facet(Wall, new Vector3((a + b) * 0.5f, 1f, 0f), Vector3.right, new Vector3(a, Top(a), -z), new Vector3(b, Top(b), -z), new Vector3(b, Top(b), z), new Vector3(a, Top(a), z));
			}
			m.Home();
			m.Solid(-half, half, -middle, middle, -0.25f, 0.25f);
			return m.Piece;
		}

		/// <summary>Three rough stones with a hole in each, a hand above the knee.</summary>
		private static KitPiece DartMouths(bool far)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.TrapDartMouths, "Rock Dart Mouths");
			for (int i = -1; i <= 1; i++)
			{
				float x = i * 0.62f, y = 1.05f + (i == 0 ? 0.18f : 0f), front = i == 0 ? -0.66f : -0.76f;
				m.Block(Trim, new Vector3(x - 0.16f, y - 0.18f, front), new Vector3(x + 0.18f, y + 0.16f, -W), 0.05f, Mason.Faces.All & ~Mason.Faces.Back);
				m.Boss(Iron, x - 0.075f, x + 0.075f, y - 0.075f, y + 0.075f, front, 0.015f, 0.04f);
			}
			return m.Piece;
		}
	}
}
#endif
