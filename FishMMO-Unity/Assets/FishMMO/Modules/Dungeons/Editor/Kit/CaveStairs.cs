#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Steps hacked out of a cave's rock, the rock they are cut in, and the poles beside them.</summary>
	internal static class CaveStairs
	{
		private const DungeonSurface Wall = DungeonSurface.Wall, Steps = DungeonSurface.Steps;
		private const float Half = CaveRock.Half, Storey = CaveRock.Storey, Length = DungeonPlan.CellSize * 2f;
		private const int Count = DungeonMesher.StepsPerFlight;
		private const float Run = Length / Count, Rise = Storey / Count;

		public static IEnumerable<KitPiece> All(bool far)
		{
			yield return Flight(far, 0);
			yield return Flight(far, 1);
			for (int s = -1; s <= 1; s += 2)
			{
				yield return Flank(far, s < 0 ? DungeonRole.StairFlankLeft : DungeonRole.StairFlankRight, s);
				yield return Rail(far, s < 0 ? DungeonRole.StairRailLeft : DungeonRole.StairRailRight, s);
			}
			yield return Back(far);
		}

		/// <summary>No two steps alike: worn hollow where everybody treads, their noses broken.</summary>
		private static KitPiece Flight(bool far, int variant)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.Stair, "Rock Steps " + (variant + 1));
			float[] xs = far ? new[] { -Half, Half } : new[] { -Half, -1.25f, 0.1f, 1.35f, Half };
			int seed = 41 + variant * 3;
			bool Side(int k) => k == 0 || k == xs.Length - 1;
			// Every flight has the same sides: two of them lie beside each other and meet step for step.
			float Chance(int k, int step, int of) => Side(k) ? CaveRock.Hash(0, step, 41 + of) : CaveRock.Hash(k, step, seed + of);
			float X(int k, int step) => Side(k) ? xs[k] : xs[k] + 0.5f * (Chance(k, step, 2) - 0.5f);
			float Nose(int k, int step) => step >= Count ? Length : step * Run + (far ? 0f : 0.09f * (Chance(k, step, 0) - 0.5f));
			float Tread(int k, int step, bool nose) => (step + 1) * Rise - (far || step == Count - 1 ? 0f : (nose ? 0.045f : 0.02f) * Chance(k, step, 1) + (Side(k) ? 0f : 0.015f));
			for (int i = 0; i < Count; i++)
			{
				for (int k = 0; k + 1 < xs.Length; k++)
				{
					float a = X(k, i), b = X(k + 1, i), foot = i == 0 ? -0.05f : i * Rise - 0.07f;
					var p = new Vector3(a, Tread(k, i, true), Nose(k, i));
					var q = new Vector3(b, Tread(k + 1, i, true), Nose(k + 1, i));
					// Under the next step's face a little, which stands wherever it likes.
					float back = Mathf.Min(Length, (i + 1) * Run + (far ? 0f : 0.05f));
					var r = new Vector3(b, Tread(k + 1, i, false), back);
					var s = new Vector3(a, Tread(k, i, false), back);
					m.Facet(Steps, Vector3.up, Vector3.right, p, q, r);
					m.Facet(Steps, Vector3.up, Vector3.right, p, r, s);
					m.Facet(Steps, Vector3.back, Vector3.right, new Vector3(a, foot, p.z + 0.02f), new Vector3(b, foot, q.z + 0.02f), q);
					m.Facet(Steps, Vector3.back, Vector3.right, new Vector3(a, foot, p.z + 0.02f), q, p);
				}
			}
			BuiltPosts.Ramp(m);
			return m.Piece;
		}

		private static float Slope(float z) => Mathf.Clamp(z / Length * Storey, 0f, Storey);

		/// <summary>The rock beside the steps where nothing else closes them off: a rough face with a low rim over their ends.</summary>
		private static KitPiece Flank(bool far, DungeonRole role, float s)
		{
			Mason m = CaveWalls.Begin(far, role, "Rock " + role);
			const int nu = 48, nv = 10, up = 8;
			int seed = s < 0f ? 61 : 67;
			// Its front end stands out as far as the nose of any first step does.
			float Z(int i) => i == 0 ? -0.04f : Length * i / nu;
			float High(float z) => Mathf.Min(Storey + 0.33f, Slope(z) + Rise + 0.1f + 0.12f * CaveRock.Noise(z * 1.9f, 3f, seed));
			new CaveSheet(nu, nv, (i, j) =>
			{
				float z = Z(i), high = High(z);
				if (j > up)
				{
					// Over the rim and down onto the steps.
					return new Vector3(s * (Half - (j == nv ? 0.2f : 0.1f)), j == nv ? Slope(z) - 0.02f : high - 0.01f, z);
				}
				float y = Mathf.Lerp(CaveRock.Sunk, high, j / (float)up), loose = CaveRock.Smooth(0f, 0.5f, Mathf.Min(z, Length - z));
				float bulge = loose * CaveRock.Smooth(0f, 0.3f, y + 0.12f) * 0.45f * CaveRock.Beds(z, y, seed, 0.6f);
				return new Vector3(s * (Half + Mathf.Min(0.36f, bulge)), y, z);
			}, (i, j) => new Vector2(s * Length * i / nu, j > up ? High(Length * i / nu) + (j - up) * 0.12f : Mathf.Lerp(CaveRock.Sunk, High(Length * i / nu), j / (float)up)), (i, j) => i == 0 || i == nu || j == nv && i % 6 == 0 || j == 0 && i % 24 == 0)
				.Thin(far ? 50 : 150, far).Put(m, Wall, new Vector3(s, 0.1f, 0f), CaveWalls.Crease);
			for (int end = 0; end < 2; end++)
			{
				// The rim's ends, looked at along the steps.
				float z = Z(end * nu), high = High(z), low = Slope(z) - 0.02f;
				m.Face(Wall, end == 0 ? Vector3.back : Vector3.forward, Vector3.right, new Vector3(s * Half, low, z), new Vector3(s * (Half - 0.2f), low, z), new Vector3(s * (Half - 0.1f), high - 0.01f, z), new Vector3(s * Half, high, z));
			}
			return m.Piece;
		}

		private static KitPiece Back(bool far)
		{
			Mason m = CaveWalls.Begin(far, DungeonRole.StairBack, "Rock Stair Back");
			float[] xs = CaveRock.Steps(-Half, Half), ys = CaveRock.Steps(-0.05f, Storey);
			int nu = xs.Length - 1, nv = ys.Length - 1;
			new CaveSheet(nu, nv, (i, j) =>
			{
				float x = xs[i], y = ys[j], loose = CaveRock.Smooth(0f, 0.5f, Half - Mathf.Abs(x)) * CaveRock.Smooth(0f, 0.6f, Storey - y);
				return new Vector3(x, y, Length + loose * Mathf.Clamp(CaveWalls.Rock(x, y, 311) - 0.05f, 0f, 0.8f));
			}, (i, j) => new Vector2(-xs[i], ys[j]), (i, j) => false).Thin(far ? 26 : 100, far).Put(m, Wall, Vector3.forward, CaveWalls.Crease);
			return m.Piece;
		}

		private static KitPiece Rail(bool far, DungeonRole role, float s)
		{
			Mason m = CaveWalls.Begin(far, role, "Pole " + role);
			const float slope = Storey / Length, top = DungeonMesher.RailHeight + 0.05f, w = 0.09f;
			float x = s * (Half - 0.15f);
			Vector3 L(float px, float y, float z) => new Vector3(px, y + (z + Half) * slope + Rise * 0.5f, z);
			for (int i = 0; i < 4; i++)
			{
				float z = -Half + (i + 0.5f) * 1.25f, lean = m.Random.Range(-0.05f, 0.05f);
				CaveFloors.Pole(m, L(x, -0.2f, z), L(x, top + m.Random.Range(0.02f, 0.12f), z + lean), 0.06f, 0.046f, true);
			}
			foreach (float y in new[] { 0.55f, top - 0.06f })
			{
				float sag = m.Random.Range(-0.05f, 0.01f);
				CaveFloors.Pole(m, L(x - s * 0.07f, y + sag, 0f), L(x - s * 0.07f, y, -Half), 0.042f, 0.042f, true);
				CaveFloors.Pole(m, L(x - s * 0.07f, y + sag, 0f), L(x - s * 0.07f, y, Half), 0.042f, 0.042f, true);
			}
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
