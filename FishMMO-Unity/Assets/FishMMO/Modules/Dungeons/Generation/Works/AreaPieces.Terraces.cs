using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What stands under the open cavern on the terraces and in the courts of a great building: carved slabs, stone beasts,
	// standards, and troughs with something green in them.
	public static partial class AreaPieces
	{
		/// <summary>An upright slab in a frame with rows of signs, a figure among them, and a low altar before it.</summary>
		public static readonly AreaPiece Stela = new AreaPiece("Stela", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Quaternion turn = s.Turn;
			Vector3 up = Vector3.up, right = turn * Vector3.right;
			float wide = 0.82f * s.Wide, high = 3.3f * s.Wide, thick = 0.24f * s.Wide;
			Vector3 On(float x, float y, float z) => s.At + right * x + up * y + s.Way * z;
			w.Stone.Block(W.Trim, On(0f, 0.16f, 0.1f), new Vector3(wide + 0.42f, 0.18f, thick + 0.5f), turn, 0.05f);
			w.Stone.Block(W.Trim, On(0f, 0.44f, 0f), new Vector3(wide + 0.22f, 0.13f, thick + 0.2f), turn, 0.04f);
			w.Stone.Block(W.Trim, On(0f, 0.55f + high * 0.5f, 0f), new Vector3(wide, high * 0.5f, thick), turn, 0.05f);
			// Its head: two steps and a round boss.
			w.Stone.Block(W.Trim, On(0f, 0.6f + high, 0f), new Vector3(wide + 0.1f, 0.1f, thick + 0.1f), turn, 0.03f);
			w.Stone.Block(W.Trim, On(0f, 0.86f + high, 0f), new Vector3(wide * 0.68f, 0.18f, thick * 0.9f), turn, 0.05f);
			w.Stone.Stop(On(0f, 0.55f + high * 0.5f, 0f), new Vector3(wide + 0.15f, high * 0.5f + 0.5f, thick + 0.2f), turn.eulerAngles.y);
			// The altar.
			Vector3 altar = On(0f, 0f, thick + 1.25f);
			w.Stone.Lathe(W.Trim, altar, far ? 8 : 24, new[] { V(0f, 0.62f), V(0.1f, 0.62f), V(0.14f, 0.52f), V(0.36f, 0.5f), V(0.4f, 0.6f), V(0.52f, 0.62f), V(0.56f, 0.56f), V(0.56f, 0.02f) });
			w.Stone.Stop(altar, 0.56f, 0.56f, 6);
			if (far)
			{
				return;
			}
			float front = thick, foot = 0.62f, head = 0.48f + high;
			// The frame.
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Stone.Block(W.Trim, On(hand * (wide - 0.07f), (foot + head) * 0.5f, front + 0.015f), new Vector3(0.06f, (head - foot) * 0.5f, 0.045f), turn, 0.02f);
				w.Stone.Block(W.Trim, On(0f, hand < 0 ? foot + 0.05f : head - 0.05f, front + 0.015f), new Vector3(wide - 0.13f, 0.055f, 0.045f), turn, 0.02f);
			}
			float inner = wide - 0.17f, tall = head - foot - 0.24f;
			// Signs: in the outer columns and under and over the figure.
			const int Columns = 6, Rows = 13;
			for (int row = 0; row < Rows; row++)
			{
				for (int column = 0; column < Columns; column++)
				{
					bool middle = column > 0 && column < Columns - 1 && row > 2 && row < 10;
					if (middle || Hash(row, column, 1, s.Seed) < 0.08f)
					{
						continue;
					}
					float hx = inner / Columns, hy = tall / Rows * 0.5f, x = -inner + (column + 0.5f) * hx * 2f, y = foot + 0.12f + (row + 0.5f) * hy * 2f;
					float kind = Hash(row, column, 2, s.Seed);
					float bx = hx * (0.55f + 0.28f * Hash(row, column, 3, s.Seed)), by = hy * (0.55f + 0.28f * Hash(row, column, 4, s.Seed));
					w.Stone.Boss(W.Trim, On(x, y, front), right * bx, up * by, s.Way * 0.035f, 0.02f, 0.95f);
					if (kind > 0.45f)
					{
						w.Stone.Boss(W.Trim, On(x + (kind - 0.7f) * bx, y, front + 0.03f), right * (bx * 0.4f), up * (by * 0.45f), s.Way * 0.03f, 0.012f, 1f);
					}
				}
			}
			// The figure: seen from before, arms on its chest, a high crown on its head.
			float at = foot + 0.12f + tall * 3f / Rows, size = tall * 7f / Rows;
			void Part(float x, float y, float hx, float hy, float out_, float cut) => w.Stone.Boss(W.Trim, On(x * size, at + y * size, front), right * (hx * size), up * (hy * size), s.Way * out_, cut, 0.97f);
			for (int hand = -1; hand <= 1; hand += 2)
			{
				Part(hand * 0.085f, 0.14f, 0.06f, 0.14f, 0.09f, 0.03f);
				Part(hand * 0.1f, 0.02f, 0.085f, 0.025f, 0.12f, 0.02f);
				Part(hand * 0.17f, 0.45f, 0.04f, 0.1f, 0.1f, 0.03f);
				Part(hand * 0.08f, 0.42f, 0.07f, 0.03f, 0.15f, 0.02f);
				Part(hand * 0.135f, 0.66f, 0.03f, 0.05f, 0.09f, 0.02f);
				Part(hand * 0.17f, 0.85f, 0.03f, 0.1f, 0.05f, 0.02f);
			}
			Part(0f, 0.42f, 0.14f, 0.15f, 0.1f, 0.04f);
			Part(0f, 0.29f, 0.15f, 0.025f, 0.13f, 0.02f);
			Part(0f, 0.65f, 0.1f, 0.085f, 0.14f, 0.04f);
			Part(0f, 0.77f, 0.13f, 0.03f, 0.13f, 0.02f);
			Part(0f, 0.87f, 0.09f, 0.075f, 0.1f, 0.03f);
			Part(0f, 0.97f, 0.05f, 0.03f, 0.08f, 0.02f);
		}) { Stops = true };

		/// <summary>The head of a great beast in stone, a ring of plumes round its neck, its jaws open.</summary>
		public static readonly AreaPiece StoneBeast = new AreaPiece("StoneBeast", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float size = s.Wide;
			Quaternion turn = s.Turn;
			Vector3 up = Vector3.up, right = turn * Vector3.right;
			Vector3 On(float x, float y, float z) => s.At + (right * x + up * y + s.Way * z) * size;
			w.Stone.Block(W.Trim, On(0f, 0.2f, 0f), new Vector3(0.82f, 0.21f, 1.15f) * size, turn, 0.06f);
			w.Stone.Block(W.Trim, On(0f, 0.46f, -0.12f), new Vector3(0.68f, 0.09f, 0.92f) * size, turn, 0.04f);
			Serpent(w, On, turn, size, far);
			w.Stone.Stop(On(0f, 0.95f, 0.05f), new Vector3(0.7f, 0.95f, 1.1f) * size, turn.eulerAngles.y);
		}) { Stops = true };

		/// <summary>A long cloth on a crossbar, on a pole in a stone foot.</summary>
		public static readonly AreaPiece Standard = new AreaPiece("Standard", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Quaternion turn = s.Turn;
			Vector3 up = Vector3.up, right = turn * Vector3.right;
			float high = 5.3f * s.Wide, half = 0.62f * s.Wide;
			Vector3 On(float x, float y, float z) => s.At + right * x + up * y + s.Way * z;
			w.Stone.Block(W.Trim, On(0f, 0.16f, 0f), new Vector3(0.42f, 0.17f, 0.42f), turn, 0.05f);
			w.Stone.Lathe(W.Trim, On(0f, 0.32f, 0f), far ? 8 : 16, new[] { V(0f, 0.32f), V(0.06f, 0.32f), V(0.12f, 0.24f), V(0.34f, 0.18f), V(0.4f, 0.2f), V(0.44f, 0.18f), V(0.46f, 0.02f) });
			w.Stone.Post(W.Wood, On(0f, 0.6f, 0f), high - 0.6f, 0.07f, 9, 0f, 0.75f);
			w.Stone.Lathe(W.Iron, On(0f, high, 0f), far ? 5 : 12, new[] { V(0f, 0.05f), V(0.04f, 0.11f), V(0.1f, 0.11f), V(0.14f, 0.06f), V(0.24f, 0.09f), V(0.42f, 0.05f), V(0.66f, 0.004f) });
			w.Stone.Turned(W.Wood, new[] { On(-half - 0.16f, high - 0.42f, 0.09f), On(half + 0.16f, high - 0.42f, 0.09f) }, new[] { 0.045f, 0.045f }, 7);
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Stone.Blob(W.Iron, On(hand * (half + 0.2f), high - 0.42f, 0.09f), turn, 8, way => way * 0.075f);
			}
			w.Stone.Stop(s.At, high, 0.34f, 6);
			Color cloth = w.Design.Cloth, pale = Color.Lerp(cloth, new Color(0.66f, 0.54f, 0.3f), 0.85f);
			int rows = far ? 2 : 12, columns = far ? 1 : 8;
			float length = 3.1f * s.Wide;
			Vector3 At(float x, float t)
			{
				float fold = far ? 0f : 0.055f * (0.4f + t) * Mathf.Sin(x * 7f + s.Seed + t * 2.2f) + 0.05f * t * Mathf.Sin(t * 5f + s.Seed);
				// A tail in two points.
				float end = length + 0.5f * Mathf.Abs(x) - 0.25f;
				return On(x * half, high - 0.46f - t * end, 0.14f + fold);
			}
			for (int row = 0; row < rows; row++)
			{
				for (int column = 0; column < columns; column++)
				{
					float x0 = Mathf.Lerp(-1f, 1f, (float)column / columns), x1 = Mathf.Lerp(-1f, 1f, (column + 1f) / columns), t0 = (float)row / rows, t1 = (row + 1f) / rows;
					float x = (x0 + x1) * 0.5f, t = (t0 + t1) * 0.5f, sign = Mathf.Abs(x) * 0.8f + Mathf.Abs(t - 0.4f) * 2.4f;
					bool border = !far && (column == 0 || column == columns - 1 || row == rows - 1), emblem = !far && sign < 0.62f && sign > 0.34f || !far && sign < 0.14f;
					w.Paint.Colour = AreaWorks.Of(border || emblem ? pale : cloth, 1f, 0.05f * t);
					Vector3 a = At(x0, t0), b = At(x1, t0), c = At(x1, t1), d = At(x0, t1);
					w.Paint.Four(a, b, c, d, a - s.Way * 5f, 1f, 1f);
					w.Paint.Four(a, b, c, d, a + s.Way * 5f, 0.8f, 0.8f);
				}
			}
		}) { Stops = true };

		/// <summary>A stone trough with ferns and flowers in it.</summary>
		public static readonly AreaPiece Trough = new AreaPiece("Trough", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Quaternion turn = s.Turn;
			Vector3 up = Vector3.up, right = turn * Vector3.right;
			float wide = 1.35f * s.Wide, deep = 0.55f, high = 0.62f;
			Vector3 On(float x, float y, float z) => s.At + right * x + up * y + s.Way * z;
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Stone.Block(W.Trim, On(0f, high * 0.5f, hand * (deep - 0.09f)), new Vector3(wide, high * 0.5f, 0.09f), turn, 0.02f);
				w.Stone.Block(W.Trim, On(hand * (wide - 0.09f), high * 0.5f, 0f), new Vector3(0.09f, high * 0.5f, deep - 0.18f), turn, 0.02f);
				w.Stone.Block(W.Trim, On(0f, high + 0.05f, hand * (deep - 0.07f)), new Vector3(wide + 0.08f, 0.06f, 0.15f), turn, 0.025f);
				w.Stone.Block(W.Trim, On(hand * (wide - 0.07f), high + 0.05f, 0f), new Vector3(0.15f, 0.06f, deep - 0.22f), turn, 0.025f);
				w.Stone.Block(W.Trim, On(hand * (wide - 0.25f), 0.08f, 0f), new Vector3(0.2f, 0.08f, deep + 0.08f), turn, 0.03f);
			}
			w.Stone.Block(W.Ground, On(0f, high - 0.16f, 0f), new Vector3(wide - 0.16f, 0.1f, deep - 0.16f), turn, 0f);
			w.Stone.Stop(On(0f, high * 0.5f, 0f), new Vector3(wide + 0.05f, high * 0.5f + 0.1f, deep + 0.05f), turn.eulerAngles.y);
			for (int k = 0; k < 5 && !far; k++)
			{
				float x = Mathf.Lerp(-wide + 0.35f, wide - 0.35f, k / 4f);
				w.Stone.Boss(W.Trim, On(x, high * 0.52f, deep), right * 0.17f, up * 0.17f, s.Way * 0.035f, 0.05f, 0.97f);
			}
			Color leaf = w.Design.Leaf;
			int tufts = far ? 3 : 7;
			for (int k = 0; k < tufts; k++)
			{
				Vector3 root = On(Mathf.Lerp(-wide + 0.35f, wide - 0.35f, (k + 0.5f) / tufts), high - 0.08f, (Hash(k, 1, 1, s.Seed) - 0.5f) * 0.4f);
				float size = 0.75f + 0.5f * Hash(k, 2, 1, s.Seed);
				int blades = far ? 5 : 15;
				for (int i = 0; i < blades; i++)
				{
					float tone = 0.65f + 0.5f * Hash(i, k, 3, s.Seed);
					w.Paint.Colour = new Vector4(leaf.r * tone, leaf.g * tone, leaf.b * tone, 0.05f);
					Vector3 way = (Round((i + Hash(i, k, 4, s.Seed)) / blades, 0.45f + 0.5f * Hash(i, k, 5, s.Seed), 1f)).normalized;
					w.Paint.Leaf(root, way, size, 0.09f + 0.05f * Hash(i, k, 6, s.Seed), 1.3f, 0.05f, 4);
				}
				if (!far && Hash(k, 7, 1, s.Seed) < 0.6f)
				{
					Color bloom = Color.Lerp(w.Design.Cloth, new Color(0.85f, 0.8f, 0.68f), Hash(k, 8, 1, s.Seed));
					w.Paint.Colour = new Vector4(bloom.r, bloom.g, bloom.b, 0.05f);
					for (int flower = 0; flower < 3; flower++)
					{
						Vector3 at = root + Round(Hash(k, flower, 9, s.Seed), 0.28f * size, size * (0.6f + 0.2f * flower * 0.5f));
						for (int petal = 0; petal < 6; petal++)
						{
							w.Paint.Leaf(at, (Round(petal / 6f, 1f, 0.55f)).normalized, 0.13f, 0.075f, 0.6f, 0.05f, 2);
						}
					}
				}
			}
		}) { Stops = true };
	}
}
