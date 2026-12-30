#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The cave kit's ground and roofs, whole and broken through, and what stands where a floor ends.</summary>
	internal static class CaveFloors
	{
		private const DungeonSurface Floor = DungeonSurface.Floor, Ceiling = DungeonSurface.Ceiling, Wall = DungeonSurface.Wall, Rubble = DungeonSurface.Rubble, Wood = DungeonSurface.Wood;
		private const float Half = CaveRock.Half, Storey = CaveRock.Storey, Under = CaveRock.Under;
		/// <summary>How far in from a cell's edge the top of a wall under it may reach: a floor that dips there would let it through.</summary>
		private const float Tops = 0.65f;

		public static IEnumerable<KitPiece> All(bool far)
		{
			for (int v = 0; v < 3; v++)
			{
				yield return Ground(far, v);
			}
			for (int v = 0; v < 4; v++)
			{
				yield return Roof(far, v);
			}
			yield return BrokenGround(far);
			yield return BrokenRoof(far);
			yield return Brink(far, 0);
			yield return Brink(far, 1);
			yield return Fence(far, 0);
			yield return Fence(far, 1);
			yield return Parapet(far);
		}

		private static float Inward(float x, float z) => Half - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));

		// ── Ground ────────────────────────────────────────────────────

		private static KitPiece Ground(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Floor, $"Rock Floor {variant + 1}", variant == 0 ? 1f : 0.7f);
			int seed = 700 + variant * 11;
			Spread(m, (x, z) =>
			{
				float broad = CaveRock.Noise(x * 0.55f, z * 0.55f, seed) - 0.5f;
				switch (variant)
				{
					case 0:
						return 0.13f * broad + 0.05f * (CaveRock.Noise(x * 1.7f, z * 1.7f, seed + 1) - 0.5f);
					case 1:
						// Slabs of bare rock showing through.
						return 0.08f * broad + 0.1f * CaveRock.Smooth(0.45f, 0.62f, RockProfile.Blocks(x * 0.8f + 7f, z * 0.8f, seed)) - 0.045f;
					default:
						// Hollowed out by water that ran here.
						float bed = x + 0.8f * Mathf.Sin(z * 0.9f + 1f);
						return 0.1f * broad - 0.09f * (1f - CaveRock.Smooth(0.2f, 0.85f, Mathf.Abs(bed))) + 0.03f;
				}
			}, 48);
			for (int i = 0; i < 1 + variant; i++)
			{
				float size = m.Random.Range(0.09f, 0.19f);
				m.Lump(Rubble, new Vector3(m.Random.Range(-1.8f, 1.8f), size * 0.1f, m.Random.Range(-1.8f, 1.8f)), size, 0.55f);
			}
			return m.Piece;
		}

		/// <summary>A cell's ground, <paramref name="relief"/> metres above or under the level it is walked on. Of it only the
		/// form is taken: a trap lies a finger high on any floor, and one that the ground swallowed would warn nobody.</summary>
		internal static void Spread(Mason m, Func<float, float, float> relief, int triangles, float crease = 45f, DungeonSurface surface = Floor)
		{
			if (m.Far)
			{
				m.Face(surface, Vector3.up, Vector3.right, new Vector3(-Half, 0f, -Half), new Vector3(Half, 0f, -Half), new Vector3(Half, 0f, Half), new Vector3(-Half, 0f, Half));
			}
			else
			{
				// Quite level along the cell's edges, a frame by itself: thinned out with the rest it would sag.
				const int n = 20;
				const float inner = Half - Tops;
				float X(int i) => -inner + i * inner * 2f / n;
				for (int s = 0; s < 4; s++)
				{
					Vector3 out_ = DungeonJoin.Turn(Vector3.forward, s), along = DungeonJoin.Turn(Vector3.right, s);
					m.Face(surface, Vector3.up, Vector3.right, out_ * inner - along * inner, out_ * inner + along * inner, out_ * Half + along * Half, out_ * Half - along * Half);
				}
				new CaveSheet(n, n, (i, j) => new Vector3(X(i), CaveRock.Smooth(Tops, 1.2f, Inward(X(i), X(j))) * Mathf.Lerp(-0.055f, 0.006f, relief(X(i), X(j)) / 0.18f + 0.5f), X(j)), (i, j) => new Vector2(X(i), X(j)), (i, j) => false, (i, j) => Vector3.up)
					.Thin(triangles - 8, false).Put(m, surface, Vector3.up, crease, false);
			}
			// A built floor beside it lies a joint's depth lower at its edge: one would look in under this one.
			for (int s = 0; s < 4; s++)
			{
				Vector3 out_ = DungeonJoin.Turn(Vector3.forward, s), along = DungeonJoin.Turn(Vector3.right, s), a = out_ * Half - along * Half, b = out_ * Half + along * Half;
				m.Face(surface, out_, along, a + Vector3.down * 0.05f, b + Vector3.down * 0.05f, b, a);
			}
			m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
		}

		// ── Roofs ─────────────────────────────────────────────────────

		/// <summary>The highest a roof may go: it has to close over the top of the walls beside it, and stay under the next floor.</summary>
		private static float Highest(float inward) => Mathf.Lerp(4.42f, 4.87f, CaveRock.Smooth(0.85f, 1.5f, inward));

		private static KitPiece Roof(bool far, int variant)
		{
			string[] names = { "Broken", "Vault", "Hanging", "Cleft" };
			float[] weights = { 1f, 0.9f, 0.6f, 0.5f };
			Mason m = CaveWalls.Begin(far, DungeonRole.Ceiling, "Rock Ceiling " + names[variant], weights[variant]);
			int seed = 900 + variant * 19;
			Vault(m, (x, z) =>
			{
				float beds = CaveRock.Beds(x, z, seed, 1.1f, 0.35f), broad = CaveRock.Noise(x * 0.5f + 2f, z * 0.5f, seed), dome = 1f - (x * x + z * z) / 9f;
				switch (variant)
				{
					case 0:
						return 0.42f - 0.55f * CaveRock.Broken(x, z, seed) - 0.25f * beds - 0.2f * broad;
					case 1:
						return 0.6f * Mathf.Clamp01(dome) - 0.42f * beds - 0.1f;
					case 2:
						// Blocks that have come half loose.
						float b = RockProfile.Blocks(x * 0.62f + 3f, z * 0.62f, seed);
						return 0.2f - 0.95f * Mathf.Max(0f, b - 0.42f) - 0.2f * beds;
					default:
						float off = x + 0.5f * z + 0.7f * (CaveRock.Noise(z * 0.8f, 1f, seed) - 0.5f);
						return 0.75f * (1f - CaveRock.Smooth(0.18f, 0.5f, Mathf.Abs(off))) - 0.45f * beds - 0.02f + 0.16f * CaveRock.Smooth(0f, 0.1f, off);
				}
			}, 110, CaveWalls.Crease);
			return m.Piece;
		}

		/// <summary>How high a roof of a relief is at a place.</summary>
		internal static float Over(Func<float, float, float> relief, float x, float z, bool far)
		{
			float inward = Inward(x, z), even = CaveRock.Arched(x, z, far);
			return inward < 0.001f ? even : Mathf.Clamp(even + CaveRock.Smooth(0f, 0.9f, inward) * relief(x, z), 3.42f, Highest(inward));
		}

		/// <summary>A cell's roof, <paramref name="relief"/> metres above or under the lines of its edges.</summary>
		internal static void Vault(Mason m, Func<float, float, float> relief, int triangles, float crease)
		{
			float[] at = CaveRock.Steps(-Half, Half);
			int n = at.Length - 1;
			Func<float, float, float> seen = m.Far ? CaveWalls.Soft(relief) : relief;
			new CaveSheet(n, n, (i, j) => new Vector3(at[i], Over(seen, at[i], at[j], m.Far), at[j]), (i, j) => new Vector2(at[i], at[j]), (i, j) => CaveRock.Sample(i == 0 || i == n ? at[j] : at[i]), (i, j) => CaveRock.RoofLight(at[i], at[j]))
				.Thin(m.Far ? 20 : triangles, m.Far).Put(m, Ceiling, Vector3.down, crease);
			m.Solid(-Half, Half, Under, Under + 0.25f, -Half, Half);
		}

		// ── Broken through ────────────────────────────────────────────

		private static KitPiece BrokenGround(bool far)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.BrokenFloor, "Rock Broken Floor");
			const int n = KitShapes.HoleSides, wide = 6, deep = 4;
			Vector2 P(int i, int r) => Vector2.Lerp(KitShapes.Hole(i), KitShapes.Rim(i), r / (float)wide);
			// Level out to the cell's edge: see Spread for what lies under it there.
			new CaveSheet(n, wide, (i, r) => new Vector3(P(i, r).x, 0f, P(i, r).y), P, (i, r) => r == 0 || r == wide && i % 6 == 3, (i, r) => Vector3.up).Thin(far ? 44 : 84, far).Put(m, Floor, Vector3.up, 45f, false);
			// The throat, down to the roof under it.
			float run = 0f;
			var along = new float[n + 1];
			for (int i = 1; i <= n; i++)
			{
				along[i] = run += (KitShapes.Hole(i) - KitShapes.Hole(i - 1)).magnitude;
			}
			new CaveSheet(n, deep, (i, r) =>
			{
				Vector2 a = KitShapes.Hole(i);
				float hollow = r == 0 || r == deep || i == 0 || i == n ? 1f : 1f + 0.1f * CaveRock.Hash(i, r, 78);
				return new Vector3(a.x * hollow, Mathf.Lerp(0f, -DungeonMesher.Slab, r / (float)deep), a.y * hollow);
			}, (i, r) => new Vector2(along[i] * 12.5f / run, -r * 0.125f), (i, r) => r == 0 || r == deep, null).Thin(far ? 48 : 90, far).Put(m, Wall, Vector3.zero, CaveWalls.Crease, false, null, default, p => new Vector3(-p.x, 0f, -p.z));
			KitShapes.HoleSolid(m, 0f, -DungeonMesher.Slab, false);
			return m.Piece;
		}

		private static KitPiece BrokenRoof(bool far)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.BrokenCeiling, "Rock Broken Ceiling");
			// The hole has three corners to half a side and the cell's edge four: twelve steps have both among them.
			const int n = 96, wide = 6;
			Vector2 Inner(int i) => Vector2.Lerp(KitShapes.Hole(i / 4), KitShapes.Hole(i / 4 + 1), i % 4 * 0.25f);
			Vector2 Outer(int i)
			{
				float t = (i % n) * RockProfile.Step / 3f;
				return t <= Half ? new Vector2(Half, t) : t <= Half * 3f ? new Vector2(Half * 2f - t, Half) : t <= Half * 5f ? new Vector2(-Half, Half * 4f - t) : t <= Half * 7f ? new Vector2(t - Half * 6f, -Half) : new Vector2(Half, t - Half * 8f);
			}
			new CaveSheet(n, wide, (i, r) =>
			{
				float t = r / (float)wide;
				Vector2 p = Vector2.Lerp(Inner(i), Outer(i), t);
				float even = CaveRock.Arched(Outer(i).x, Outer(i).y, far), y = Mathf.Lerp(Under, even, t);
				bool rim = r == 0 || r == wide || i == 0 || i == n;
				return new Vector3(p.x, rim ? y : y - 0.5f * Mathf.Sin(t * Mathf.PI) * (CaveRock.Beds(p.x, p.y, 931, 1.1f, 0.35f) - 0.2f), p.y);
			}, (i, r) => Vector2.Lerp(Inner(i), Outer(i), r / (float)wide), (i, r) => r == 0 ? i % 4 == 0 : r == wide && i % 6 == 0, (i, r) => r == wide ? CaveRock.RoofLight(Outer(i).x, Outer(i).y) : Vector3.zero)
				.Thin(far ? 48 : 120, far).Put(m, Ceiling, Vector3.down, CaveWalls.Crease);
			KitShapes.HoleSolid(m, Under + 0.25f, Under, true);
			return m.Piece;
		}

		// ── Where a floor ends ────────────────────────────────────────

		/// <summary>The rock under a floor's end, seen from the drop beside it.</summary>
		private static KitPiece Brink(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.SlabEdge, "Rock Brink " + (variant + 1), variant == 0 ? 1f : 0.7f);
			float[] xs = CaveRock.Steps(-Half, Half);
			int nu = xs.Length - 1;
			const int nv = 6;
			new CaveSheet(nu, nv, (i, j) =>
			{
				float t = j / (float)nv, x = xs[i], low = RockProfile.Ceiling(x, far) - Storey, out_ = Mathf.Sin(t * Mathf.PI) * 0.12f;
				out_ += i == 0 || i == nu ? 0f : Mathf.Sin(t * Mathf.PI) * CaveRock.Smooth(0f, 0.4f, Half - Mathf.Abs(x)) * 0.45f * (CaveRock.Beds(x, t * 0.7f, 950 + variant * 3, 0.35f) - 0.25f);
				return new Vector3(x, Mathf.Lerp(low, 0f, t), Mathf.Clamp(out_, 0f, 0.38f));
			}, (i, j) => new Vector2(-xs[i], j * 0.12f - 0.72f), (i, j) => j == 0 ? CaveRock.Sample(xs[i]) : j < nv || CaveRock.Sample(xs[i]), null).Thin(far ? 24 : 80, far).Put(m, Wall, Vector3.forward, CaveWalls.Crease);
			for (int s = -1; s <= 1; s += 2)
			{
				// Round the corner of a floor there is another brink, not the rest of this one: it is closed there.
				var side = new Vector3[nv + 1];
				for (int j = 0; j <= nv; j++)
				{
					float t = j / (float)nv;
					side[j] = new Vector3(s * Half, Mathf.Lerp(RockProfile.Ceiling(s * Half, far) - Storey, 0f, t), Mathf.Sin(t * Mathf.PI) * 0.12f);
				}
				m.Facet(Wall, Vector3.right * s, Vector3.up, side);
			}
			m.Solid(-Half, Half, -DungeonMesher.Slab, 0f, -0.25f, 0f);
			return m.Piece;
		}

		/// <summary>Stakes with two poles tied across them.</summary>
		private static KitPiece Fence(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Railing, variant == 0 ? "Pole Railing" : "Pole Railing Crooked", variant == 0 ? 1f : 0.8f, variant == 0 ? -0.3f : 0.7f);
			const float z = -0.16f, top = DungeonMesher.RailHeight;
			for (int i = 0; i < 5; i++)
			{
				float x = Mathf.Clamp(-Half + i * 1.25f, -Half + 0.07f, Half - 0.07f), lean = variant == 0 ? 0f : m.Random.Range(-0.07f, 0.07f);
				Pole(m, new Vector3(x, -0.05f, z), new Vector3(x + (i == 0 || i == 4 ? 0f : lean), top + (variant == 0 ? 0.06f : m.Random.Range(-0.02f, 0.16f)), z - lean * 0.4f), 0.06f, 0.046f, true);
			}
			foreach (float y in new[] { 0.52f, top - 0.06f })
			{
				float sag = variant == 0 ? -0.015f : m.Random.Range(-0.06f, 0.03f);
				Pole(m, new Vector3(0f, y + sag, z - 0.075f), new Vector3(-Half, y, z - 0.08f), 0.042f, 0.042f, true);
				Pole(m, new Vector3(0f, y + sag, z - 0.075f), new Vector3(Half, y, z - 0.08f), 0.042f, 0.042f, true);
			}
			m.Solid(-Half, Half, 0f, top, z - 0.1f, z + 0.08f);
			return m.Piece;
		}

		/// <summary>A round pole from one place to another, its bark smoothly lit.</summary>
		internal static void Pole(Mason m, Vector3 from, Vector3 to, float r0, float r1, bool head = false)
		{
			int sides = m.Far ? 3 : 6;
			Vector3 way = (to - from).normalized, side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized, over = Vector3.Cross(side, way);
			Vector3 Ring(int i)
			{
				float a = i * Mathf.PI * 2f / sides;
				return side * Mathf.Cos(a) + over * Mathf.Sin(a);
			}
			for (int i = 0; i < sides; i++)
			{
				Vector3 p = Ring(i), q = Ring(i + 1);
				m.Round(Wood, p + q, way, new[] { from + p * r0, from + q * r0, to + q * r1, to + p * r1 }, new[] { p, q, q, p });
			}
			if (head)
			{
				var cut = new Vector3[sides];
				for (int i = 0; i < sides; i++)
				{
					cut[i] = to + Ring(i) * r1;
				}
				m.Facet(Wood, way, side, cut);
			}
		}

		/// <summary>A lip of rock left standing along the edge.</summary>
		private static KitPiece Parapet(bool far)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Railing, "Rock Parapet", 0.7f);
			float[] xs = CaveRock.Steps(-Half, Half);
			int nu = xs.Length - 1;
			const int nv = 12;
			Vector3 P(int i, int j)
			{
				float x = xs[i], end = CaveRock.Smooth(0f, 0.5f, Half - Mathf.Abs(x)), t = j / (float)nv, a = t * Mathf.PI;
				float high = 1.08f + end * (0.42f * CaveRock.Broken(x * 1.4f, 0.3f, 977) - 0.1f), y = Mathf.Lerp(-0.06f, high, Mathf.Clamp01(Mathf.Sin(a) * 1.5f));
				float thick = Mathf.Lerp(0.19f, 0.11f, y / high) + end * (j == 0 || j == nv ? 0f : 0.12f * (CaveRock.Broken(x * 1.4f + (t > 0.5f ? 9f : 0f), y * 1.4f, 979) - 0.4f));
				return new Vector3(x, y, -0.2f - Mathf.Cos(a) * thick);
			}
			// Laid flat by how high each point is, up one side and down the other: laid out by its rows alone, the thinned sheet folds over low down.
			Vector2 Lie(int i, int j)
			{
				float y = P(i, j).y;
				return new Vector2(i, (j <= nv / 2 ? y : 2f * P(i, nv / 2).y - y) / 0.2f + j * 0.05f);
			}
			// Its paint runs on up one side and down the other. With both feet at one height nothing between them would have any height either, and it was all streaks.
			new CaveSheet(nu, nv, P, (i, j) => new Vector2(xs[i], j * 2.4f / nv), (i, j) => i == 0 || i == nu ? j % 2 == 0 : false, null, null, Lie).Thin(far ? 40 : 110, far).Put(m, Wall, Vector3.zero, CaveWalls.Crease, true, null, default, p => new Vector3(0f, p.y - 0.4f, p.z + 0.2f));
			// Broken off square, where another kind of railing goes on.
			for (int s = -1; s <= 1; s += 2)
			{
				var end = new Vector3[nv / 2 + 1];
				for (int j = 0; j <= nv; j += 2)
				{
					end[j / 2] = P(s < 0 ? 0 : nu, j);
				}
				m.Face(Wall, Vector3.right * s, Vector3.forward, end);
			}
			// And its foot, seen from a lower floor beside a step.
			Vector3 front = P(0, 0), back = P(0, nv);
			m.Face(Wall, Vector3.down, Vector3.right, front, new Vector3(Half, front.y, front.z), new Vector3(Half, back.y, back.z), back);
			m.Solid(-Half, Half, 0f, DungeonMesher.RailHeight, -0.36f, -0.04f);
			return m.Piece;
		}
	}
}
#endif
