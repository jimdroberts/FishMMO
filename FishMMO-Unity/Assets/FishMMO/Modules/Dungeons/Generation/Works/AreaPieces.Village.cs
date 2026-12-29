using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What the decks of a village in the trees or on great caps have besides its huts.
	public static partial class AreaPieces
	{
		private static readonly Vector4[] Papers =
		{
			new Vector4(2.3f, 1.2f, 0.45f, 1f), new Vector4(2.1f, 0.62f, 0.3f, 1f), new Vector4(2.2f, 1.6f, 0.75f, 1f), new Vector4(1.5f, 1.55f, 0.6f, 1f)
		};

		/// <summary>A line with small lanterns and pennants, from where it stands to its other end.</summary>
		public static readonly AreaPiece Garland = new AreaPiece("Garland", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float long_ = s.To.magnitude, sag = 0.045f * long_ + 0.35f;
			Vector3 On(float t) => s.At + s.To * t - Vector3.up * (sag * 4f * t * (1f - t));
			int parts = far ? 5 : Mathf.Clamp(Mathf.RoundToInt(long_ * 1.1f), 8, 30);
			var line = new Vector3[parts + 1];
			for (int k = 0; k <= parts; k++)
			{
				line[k] = On((float)k / parts);
			}
			w.Stone.Turned(W.Wood, line, AreaWorks.Even(line.Length, 0.022f), far ? 3 : 5);
			int hung = Mathf.Max(3, Mathf.RoundToInt(long_ / 1.15f));
			Vector3 along = new Vector3(s.To.x, 0f, s.To.z).normalized, out_ = Vector3.Cross(Vector3.up, along);
			for (int k = 1; k < hung; k++)
			{
				Vector3 at = On((float)k / hung);
				if (k % 3 == 1)
				{
					float size = 0.13f + 0.05f * Hash(k, 1, 1, s.Seed);
					w.Lit.Colour = Papers[Mathf.Min(3, (int)(Hash(k, 2, 1, s.Seed) * 4f))];
					w.Lit.Ball(at - Vector3.up * (0.2f + size), size, far ? 4 : 8);
					if (!far)
					{
						w.Stone.Lathe(W.Wood, at - Vector3.up * 0.22f, 6, new[] { V(0f, size * 0.55f), V(0.05f, size * 0.4f), V(0.06f, 0.012f), V(0.22f, 0.012f) });
					}
				}
				else if (!far)
				{
					w.Paint.Colour = AreaWorks.Of(Color.Lerp(w.Design.Cloth, new Color(0.72f, 0.56f, 0.28f), k % 3 == 0 ? 0.75f : 0.1f), 1f, 0.03f);
					Vector3 a = at - along * 0.17f, b = at + along * 0.17f, c = at - Vector3.up * (0.42f + 0.08f * Hash(k, 3, 1, s.Seed));
					w.Paint.Four(a, b, c, c, at - out_ * 5f, 1f, 1f);
					w.Paint.Four(b, a, c, c, at + out_ * 5f, 1f, 1f);
				}
			}
		}) { Passes = true, Shines = true };

		/// <summary>A stall under a striped awning, its goods in trays and jars, a lamp over them.</summary>
		public static readonly AreaPiece Stall = new AreaPiece("Stall", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float half = 1.75f * s.Wide, yaw = s.Turn.eulerAngles.y;
			Vector3 up = Vector3.up;
			Vector3 P(float x, float y, float z) => s.At + s.Turn * new Vector3(x, y, z);
			for (int k = 0; k < 4; k++)
			{
				float x = (k & 1) == 0 ? -half : half, z = k < 2 ? 0.95f : -0.85f;
				w.Stone.Post(W.Wood, P(x, 0f, z), k < 2 ? 2.35f : 2.95f, 0.075f, far ? 4 : 8, 0f);
			}
			// The counter: planks on a front of boards.
			w.Stone.Block(W.Wood, P(0f, 0.97f, 0.55f), new Vector3(half + 0.1f, 0.05f, 0.42f), yaw, 0.02f);
			int boards = far ? 1 : 9;
			for (int k = 0; k < boards; k++)
			{
				w.Stone.Block(W.Wood, P(Mathf.Lerp(-half, half, (k + 0.5f) / boards), 0.46f, 0.8f + (far ? 0f : 0.02f * Hash(k, 1, 1, s.Seed))), new Vector3(half / boards - 0.01f, 0.46f, 0.035f), yaw, 0.012f);
			}
			w.Stone.Block(W.Wood, P(0f, 0.06f, 0.8f), new Vector3(half + 0.05f, 0.06f, 0.07f), yaw, 0.02f);
			w.Stone.Stop(P(0f, 0.5f, 0.55f), new Vector3(half + 0.1f, 0.5f, 0.42f), yaw);
			// The awning hangs a little between its poles and ends in tongues.
			int strips = far ? 2 : 10, rows = far ? 1 : 6;
			Color cloth = Color.Lerp(w.Design.Cloth, new Color(0.24f, 0.4f, 0.36f), Hash(5, 1, 1, s.Seed) * 0.8f), pale = new Color(0.74f, 0.66f, 0.48f);
			Vector3 Roof(float x, float t) => P(x * (half + 0.28f), Mathf.Lerp(3f, 2.32f, t) - 0.16f * 4f * t * (1f - t) * (1f - 0.4f * x * x), Mathf.Lerp(-1.1f, 1.45f, t));
			for (int k = 0; k < strips; k++)
			{
				float x0 = Mathf.Lerp(-1f, 1f, (float)k / strips), x1 = Mathf.Lerp(-1f, 1f, (k + 1f) / strips);
				w.Paint.Colour = AreaWorks.Of((k & 1) == 0 ? cloth : pale, 1f, 0.02f);
				for (int i = 0; i < rows; i++)
				{
					float t0 = (float)i / rows, t1 = (i + 1f) / rows;
					Vector3 a = Roof(x0, t0), b = Roof(x1, t0), c = Roof(x1, t1), d = Roof(x0, t1);
					w.Paint.Four(a, b, c, d, a - up * 5f, 1f, 1f);
					w.Paint.Four(a - up * 0.02f, b - up * 0.02f, c - up * 0.02f, d - up * 0.02f, a + up * 5f, 0.7f, 0.7f);
				}
				Vector3 e = Roof(x0, 1f), f = Roof(x1, 1f), g = (e + f) * 0.5f - up * 0.4f, h = f - up * 0.24f, j = e - up * 0.24f, back = P(0f, 2f, -5f);
				w.Paint.Four(e, f, h, j, back, 1f, 1f);
				w.Paint.Four(j, h, g, g, back, 1f, 1f);
			}
			w.Stone.Turned(W.Wood, new[] { P(-half - 0.3f, 2.33f, 0.95f), P(half + 0.3f, 2.33f, 0.95f) }, new[] { 0.045f, 0.045f }, far ? 4 : 7);
			w.Lit.Colour = Papers[0];
			w.Lit.Ball(P(half * 0.3f, 1.95f, 0.2f), 0.13f, far ? 4 : 8);
			if (far)
			{
				return;
			}
			w.Stone.Lathe(W.Iron, P(half * 0.3f, 2.05f, 0.2f), 6, new[] { V(0f, 0.12f), V(0.07f, 0.04f), V(0.5f, 0.01f) });
			// Trays with fruit, and jars beside them.
			var fruits = new[] { new Color(0.62f, 0.12f, 0.08f), new Color(0.74f, 0.42f, 0.08f), new Color(0.3f, 0.42f, 0.1f), new Color(0.36f, 0.12f, 0.3f) };
			for (int tray = 0; tray < 3; tray++)
			{
				float x = Mathf.Lerp(-half + 0.45f, half * 0.35f, tray / 2f);
				w.Stone.Block(W.Wood, P(x, 1.05f, 0.55f), new Vector3(0.36f, 0.035f, 0.3f), yaw, 0.01f);
				for (int hand = -1; hand <= 1; hand += 2)
				{
					w.Stone.Block(W.Wood, P(x + hand * 0.35f, 1.11f, 0.55f), new Vector3(0.02f, 0.07f, 0.3f), yaw, 0f);
					w.Stone.Block(W.Wood, P(x, 1.11f, 0.55f + hand * 0.29f), new Vector3(0.36f, 0.07f, 0.02f), yaw, 0f);
				}
				w.Paint.Colour = AreaWorks.Of(fruits[(tray + s.Seed) % 4], 1f, 0f);
				for (int k = 0; k < 14; k++)
				{
					bool top = k >= 12;
					w.Paint.Ball(P(x + (top ? (k - 12.5f) * 0.18f : (k % 4 - 1.5f) * 0.165f), top ? 1.27f : 1.15f, 0.55f + (top ? 0.02f : (k / 4 - 1f) * 0.18f)), 0.08f + 0.015f * Hash(k, tray, 2, s.Seed), 6);
				}
			}
			for (int k = 0; k < 3; k++)
			{
				float size = 0.8f + 0.35f * Hash(k, 4, 1, s.Seed);
				w.Stone.Lathe(W.Trim, P(half * 0.62f + 0.24f * (k - 1), 1.02f, 0.6f - 0.14f * (k & 1)), 12, new[] { V(0f, 0.07f * size), V(0.1f * size, 0.13f * size), V(0.24f * size, 0.12f * size), V(0.33f * size, 0.06f * size), V(0.38f * size, 0.085f * size), V(0.4f * size, 0.07f * size), V(0.36f * size, 0.01f) });
			}
			// Sacks and a cask behind it.
			for (int k = 0; k < 3; k++)
			{
				w.Stone.Blob(W.Wood, P(-half * 0.6f + 0.62f * k, 0.3f, -0.62f), s.Turn * Quaternion.Euler(0f, 60f * k, 0f), 12, way => new Vector3(way.x * 0.32f, way.y * (0.34f + 0.1f * Mathf.Clamp01(way.y)), way.z * 0.27f));
			}
		}) { Stops = true, Shines = true };
	}
}
