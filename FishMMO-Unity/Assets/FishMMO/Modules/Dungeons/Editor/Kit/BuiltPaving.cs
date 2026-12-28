#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Dungeons.BuiltFrames;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Built floors for a ground whose flags, cobbles or tiles are painted on it (<see cref="KitShape.Painted"/>): what there
	/// is to cut is where it wore hollow, where stones came up, and a drain.
	/// </summary>
	internal static class BuiltPaving
	{
		private const DungeonSurface Floor = DungeonSurface.Floor, Trim = DungeonSurface.Trim;
		private const float Edge = -BuiltFloors.Joint * 0.5f;

		public static IEnumerable<KitPiece> All(bool far)
		{
			yield return Worn(far, 0);
			yield return Worn(far, 1);
			yield return Drain(far);
			yield return Lifted(far);
		}

		private static Mason Begin(bool far, string name, float weight, float worn)
		{
			Mason m = BuiltFrames.Begin(far, KitShape.Painted, DungeonRole.Floor, name, weight, worn);
			m.Solid(-Half, Half, -0.25f, 0f, -Half, Half);
			if (far)
			{
				Flat(m, -Half, Half, -Half, Half);
			}
			for (int side = 0; side < 4 && !far; side++)
			{
				// Laid slabs beside it end a little lower: its own edge down to them.
				m.Turned(Vector3.zero, side * 90f);
				m.Face(Floor, Vector3.forward, Vector3.right, new Vector3(-Half, -0.035f, Half), new Vector3(Half, -0.035f, Half), new Vector3(Half, Edge, Half), new Vector3(-Half, Edge, Half));
				m.Home();
			}
			return m;
		}

		private static void Flat(Mason m, float x0, float x1, float z0, float z1)
		{
			m.Face(Floor, Vector3.up, Vector3.right, new Vector3(x0, Edge, z0), new Vector3(x1, Edge, z0), new Vector3(x1, Edge, z1), new Vector3(x0, Edge, z1));
		}

		/// <summary>Trodden for longer than anyone remembers: never quite level, but at its edges.</summary>
		private static KitPiece Worn(bool far, int variant)
		{
			Mason m = Begin(far, $"Floor Worn {variant + 1}", variant == 0 ? 1.6f : 1.2f, 0f);
			if (far)
			{
				return m.Piece;
			}
			const int n = 6;
			bool Rim(int i, int j) => i == 0 || j == 0 || i == n || j == n;
			var lies = new float[n + 1, n + 1];
			for (int j = 0; j <= n; j++)
			{
				for (int i = 0; i <= n; i++)
				{
					lies[i, j] = Rim(i, j) ? Edge : m.Random.Range(-0.05f, 0.006f);
				}
			}
			float X(int i) => -Half + i * 5f / n;
			m.Sheet(Floor, n, n, (i, j) => new Vector3(X(i), lies[i, j], X(j)), (i, j) => new Vector2(X(i), X(j)), Vector3.up, (i, j) => Rim(i, j) ? Vector3.up : Vector3.zero);
			return m.Piece;
		}

		/// <summary>A square of cut stone let into it, about a grating.</summary>
		private static KitPiece Drain(bool far)
		{
			Mason m = Begin(far, "Floor Drain", 0.25f, -0.2f);
			if (far)
			{
				return m.Piece;
			}
			const float r = 0.62f, inner = 0.4f, low = -0.09f;
			Flat(m, -Half, -r, -Half, Half);
			Flat(m, r, Half, -Half, Half);
			Flat(m, -r, r, -Half, -r);
			Flat(m, -r, r, r, Half);
			for (int k = 0; k < 4; k++)
			{
				m.Turned(Vector3.zero, k * 90f);
				m.Facet(Trim, Vector3.up, Vector3.right, new Vector3(-r, Edge, -r), new Vector3(r, Edge, -r), new Vector3(inner, Edge - 0.02f, -inner), new Vector3(-inner, Edge - 0.02f, -inner));
				m.Face(Trim, Vector3.forward, Vector3.right, new Vector3(-inner, Edge - 0.02f, -inner), new Vector3(inner, Edge - 0.02f, -inner), new Vector3(inner, low, -inner), new Vector3(-inner, low, -inner));
			}
			m.Home();
			m.Face(Floor, Vector3.up, Vector3.right, new Vector3(-inner, low, -inner), new Vector3(inner, low, -inner), new Vector3(inner, low, inner), new Vector3(-inner, low, inner));
			for (int i = -2; i <= 2; i++)
			{
				m.Block(DungeonSurface.Iron, new Vector3(i * 0.15f - 0.02f, -0.055f, -inner), new Vector3(i * 0.15f + 0.02f, Edge - 0.022f, inner), 0f, Mason.Faces.Over | Mason.Faces.Sides);
			}
			return m.Piece;
		}

		/// <summary>Frost or a root has had some of its stones up.</summary>
		private static KitPiece Lifted(bool far)
		{
			Mason m = Begin(far, "Floor Lifted", 0.7f, 0.9f);
			if (far)
			{
				return m.Piece;
			}
			Flat(m, -Half, Half, -Half, Half);
			for (int i = 0; i < 9; i++)
			{
				float a = m.Random.Range(0f, 6.28f), d = m.Random.Range(0.2f, 1.7f), size = m.Random.Range(0.16f, 0.34f), high = m.Random.Range(0.015f, 0.045f), tip = m.Random.Range(-0.025f, 0.01f);
				m.Turned(new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), m.Random.Range(0f, 90f));
				// Its paint is its own: it no longer lies where it lay.
				m.Paint = new Vector2(m.Random.Range(0f, 2f), m.Random.Range(0f, 2f));
				Vector3[] top = { new Vector3(-size, high, -size * 0.8f), new Vector3(size * 0.9f, high + tip, -size * 0.7f), new Vector3(size, high + tip, size * 0.8f), new Vector3(-size * 0.7f, high, size * 0.7f) };
				m.Facet(Floor, Vector3.up, Vector3.right, top);
				for (int k = 0; k < 4; k++)
				{
					Vector3 p = top[k], q = top[(k + 1) % 4], low = Vector3.down * 0.075f;
					m.Facet(Floor, new Vector3(p.x + q.x, 0f, p.z + q.z), q - p, p, q, q * 1.04f + low, p * 1.04f + low);
				}
			}
			m.Paint = Vector2.zero;
			m.Home();
			return m.Piece;
		}
	}
}
#endif
