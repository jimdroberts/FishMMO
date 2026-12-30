using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What fills the floors of a building: pillars and the beams they bear, and on its decks kiosks, tents and huts.
	public static partial class AreaPieces
	{
		/// <summary>A pillar from a floor to the ceiling over it.</summary>
		public static readonly AreaPiece HallPillar = new AreaPiece("Pillar", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Vector3 up = Vector3.up, foot = s.At;
			float high = s.High, size = s.Wide * Mathf.Clamp(0.44f + 0.05f * high, 0.62f, 1.25f);
			MonumentKind kind = w.Building;
			bool square = kind == MonumentKind.Pyramid;
			// Its base and the slab on its head.
			w.Stone.Block(W.Trim, foot + up * 0.17f, new Vector3(size * 1.5f, 0.22f, size * 1.5f), 0f, 0.05f);
			w.Stone.Block(W.Trim, foot + up * (high - 0.16f), new Vector3(size * 1.6f, 0.3f, size * 1.6f), 0f, 0.05f);
			float head = high - 0.46f;
			if (far)
			{
				w.Stone.Post(W.Trim, foot + up * 0.39f, head - 0.39f, size, square ? 4 : 8, square ? 45f : 0f, 1f, 0f, 0.9f);
			}
			else if (square)
			{
				w.Stone.Block(W.Trim, foot + up * 0.55f, new Vector3(size * 1.22f, 0.17f, size * 1.22f), 0f, 0.05f);
				w.Stone.Block(W.Trim, foot + up * ((head + 0.7f) * 0.5f), new Vector3(size * 0.92f, (head - 0.7f) * 0.5f, size * 0.92f), 0f, 0.11f);
				for (int k = 0; k < 3; k++)
				{
					// Out by steps to what it bears.
					w.Stone.Block(W.Trim, foot + up * (head - 0.14f - 0.27f * k), new Vector3(size * (1.42f - 0.15f * k), 0.13f, size * (1.42f - 0.15f * k)), 0f, 0.03f);
				}
				for (int side = 0; side < 4; side++)
				{
					Quaternion turn = Quaternion.Euler(0f, 90f * side, 0f);
					Vector3 out_ = turn * Vector3.forward * (size * 0.92f), along = turn * Vector3.right;
					for (float y = 1.15f; y < head - 1.5f; y += 1.05f)
					{
						float wide = size * (0.34f + 0.26f * Hash(side, (int)(y * 4f), 1, s.Seed));
						w.Stone.Boss(W.Trim, foot + out_ + up * (y + 0.36f), along * wide, up * 0.36f, turn * Vector3.forward * 0.07f, 0.04f);
						if (Hash(side, (int)(y * 4f), 2, s.Seed) < 0.6f)
						{
							w.Stone.Boss(W.Trim, foot + out_ + turn * Vector3.forward * 0.07f + up * (y + 0.36f), along * (wide * 0.4f), up * 0.15f, turn * Vector3.forward * 0.06f, 0.03f);
						}
					}
				}
			}
			else
			{
				bool grouped = kind == MonumentKind.Castle;
				float shaft = head - 0.85f;
				w.Stone.Lathe(W.Trim, foot + up * 0.39f, 20, new[] { V(0f, size * 1.38f), V(0.1f, size * 1.42f), V(0.2f, size * 1.36f), V(0.26f, size * 1.16f), V(0.36f, size * 1.12f), V(0.46f, size * 1.22f), V(0.56f, size * 1.14f), V(0.6f, size) });
				if (grouped)
				{
					// A core with eight thin shafts round it, held by rings.
					w.Stone.Lathe(W.Trim, foot + up * 0.95f, 12, new[] { V(0f, size * 0.8f), V(shaft - 0.95f, size * 0.78f) });
					for (int k = 0; k < 8; k++)
					{
						w.Stone.Lathe(W.Trim, foot + Round(k / 8f, size * 0.8f, 0.95f), 7, new[] { V(0f, size * 0.22f), V(shaft - 0.95f, size * 0.22f) });
					}
					for (float y = 3.2f; y < shaft - 1f; y += 3.1f)
					{
						w.Stone.Lathe(W.Trim, foot + up * y, 20, new[] { V(0f, size * 0.98f), V(0.06f, size * 1.12f), V(0.2f, size * 1.12f), V(0.26f, size * 0.98f) });
					}
				}
				else
				{
					// Flutes, and a little less wide the higher it goes.
					int flutes = kind == MonumentKind.Temple ? 14 : 8;
					w.Stone.Lathe(W.Trim, foot + up * 0.95f, flutes * 3, new[] { V(0f, size), V((shaft - 0.95f) * 0.35f, size * 0.99f), V((shaft - 0.95f) * 0.7f, size * 0.93f), V(shaft - 0.95f, size * 0.86f) }, (t, turn) => 1f - 0.075f * Mathf.Pow(Mathf.Abs(Mathf.Sin(turn * flutes * Mathf.PI)), 0.7f));
				}
				w.Stone.Lathe(W.Trim, foot + up * shaft, 20, new[] { V(0f, size * 0.9f), V(0.05f, size * 1.06f), V(0.15f, size * 1.06f), V(0.2f, size * 0.92f), V(0.34f, size * 0.98f), V(0.58f, size * 1.2f), V(0.76f, size * 1.46f), V(0.85f, size * 1.5f) });
				for (int k = 0; k < 8; k++)
				{
					// Leaves that curl out under the slab.
					Vector3 way = Round(k / 8f + 0.0625f);
					w.Stone.Turned(W.Trim, new[] { foot + way * (size * 0.95f) + up * (shaft + 0.22f), foot + way * (size * 1.12f) + up * (shaft + 0.48f), foot + way * (size * 1.42f) + up * (shaft + 0.66f), foot + way * (size * 1.5f) + up * (shaft + 0.55f) }, new[] { size * 0.2f, size * 0.17f, size * 0.12f, size * 0.05f }, 5);
				}
			}
			w.Stone.Stop(foot, Mathf.Min(high, 4f), size * 1.15f, 8);
		}) { Stops = true };

		/// <summary>A beam of stone under a ceiling; its size is its length, and it hangs from its place.</summary>
		public static readonly AreaPiece Beam = new AreaPiece("Beam", PiecePlace.Open, (s, w, r) =>
		{
			float half = s.Wide * 0.5f;
			w.Stone.Block(W.Trim, s.At - Vector3.up * 0.12f, new Vector3(0.55f, 0.24f, half), s.Turn, 0.04f);
			if (w.Stone.Far)
			{
				return;
			}
			w.Stone.Block(W.Trim, s.At - Vector3.up * 0.48f, new Vector3(0.38f, 0.16f, half), s.Turn, 0.05f);
			w.Stone.Block(W.Trim, s.At - Vector3.up * 0.68f, new Vector3(0.24f, 0.07f, half), s.Turn, 0.03f);
			for (float z = -half + 1.25f; z < half - 0.4f; z += 1.25f)
			{
				w.Stone.Boss(W.Trim, s.At - Vector3.up * 0.75f + s.Way * z, s.Right * 0.15f, s.Way * 0.15f, Vector3.down * 0.07f, 0.05f);
			}
		}) { Passes = true };

		/// <summary>A roof on four columns over a figure or a fire, for the broad decks of what was built.</summary>
		public static readonly AreaPiece Kiosk = new AreaPiece("Kiosk", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far, round = w.Building != MonumentKind.Pyramid;
			Vector3 up = Vector3.up;
			float wide = 2.9f * s.Wide, high = 4.3f * s.Wide;
			float yaw = s.Turn.eulerAngles.y;
			for (int k = 0; k < 4; k++)
			{
				Vector3 at = s.At + s.Turn * new Vector3((k & 1) == 0 ? -wide : wide, 0f, (k & 2) == 0 ? -wide : wide);
				w.Stone.Block(W.Trim, at + up * 0.22f, new Vector3(0.52f, 0.24f, 0.52f), yaw, 0.05f);
				if (round)
				{
					w.Stone.Lathe(W.Trim, at + up * 0.44f, far ? 8 : 18, new[] { V(0f, 0.46f), V(0.12f, 0.46f), V(0.2f, 0.34f), V(high * 0.4f, 0.33f), V(high - 0.95f, 0.28f), V(high - 0.85f, 0.36f), V(high - 0.7f, 0.36f), V(high - 0.44f, 0.5f) }, far ? null : (t, turn) => 1f - 0.05f * Mathf.Abs(Mathf.Sin(turn * 9f * Mathf.PI)));
				}
				else
				{
					w.Stone.Block(W.Trim, at + up * (high * 0.5f), new Vector3(0.36f, high * 0.5f - 0.3f, 0.36f), yaw, 0.08f);
				}
				w.Stone.Stop(at, high, 0.5f, 6);
			}
			for (int side = 0; side < 4; side++)
			{
				Quaternion turn = s.Turn * Quaternion.Euler(0f, 90f * side, 0f);
				w.Stone.Block(W.Trim, s.At + turn * new Vector3(0f, high + 0.26f, wide), new Vector3(wide + 0.55f, 0.32f, 0.42f), turn, 0.05f);
				w.Stone.Block(W.Trim, s.At + turn * new Vector3(0f, high + 0.68f, wide + 0.12f), new Vector3(wide + 0.78f, 0.12f, 0.55f), turn, 0.04f);
				for (int k = 0; k < 7 && !far; k++)
				{
					w.Stone.Boss(W.Trim, s.At + turn * new Vector3((k - 3f) * wide / 3.4f, high + 0.26f, wide + 0.42f), turn * Vector3.right * 0.2f, up * 0.2f, turn * Vector3.forward * 0.08f, 0.05f);
				}
				// Its roof: steps for the pyramid, tiles for the rest.
				for (int k = 0; k < (round ? 0 : 5); k++)
				{
					float at = wide + 0.35f - 0.62f * k;
					w.Stone.Block(W.Trim, s.At + turn * new Vector3(0f, high + 1.02f + 0.44f * k, at - 0.4f), new Vector3(at, 0.23f, 0.4f), turn, 0.05f);
				}
				if (round)
				{
					const int Rows = 7;
					for (int k = 0; k < (far ? 1 : Rows); k++)
					{
						float t0 = far ? 0f : (float)k / Rows, t1 = far ? 1f : (k + 1f) / Rows;
						float a = Mathf.Lerp(wide + 0.95f, 0.18f, t0), b = Mathf.Lerp(wide + 0.95f, 0.18f, t1), ya = high + 0.82f + 2.7f * s.Wide * Mathf.Pow(t0, 1.25f), yb = high + 0.82f + 2.7f * s.Wide * Mathf.Pow(t1, 1.25f);
						Vector3 inside = s.At + up * high;
						w.Stone.Four(W.Roof, s.At + turn * new Vector3(-a, ya, a), s.At + turn * new Vector3(a, ya, a), s.At + turn * new Vector3(b + 0.04f, yb + 0.05f, b + 0.04f), s.At + turn * new Vector3(-b - 0.04f, yb + 0.05f, b + 0.04f), inside);
						w.Stone.Four(W.Roof, s.At + turn * new Vector3(-a, ya, a), s.At + turn * new Vector3(a, ya, a), s.At + turn * new Vector3(a, ya - 0.07f, a), s.At + turn * new Vector3(-a, ya - 0.07f, a), inside);
						if (k == 0)
						{
							// The boards under its eaves.
							float inner = wide + 0.5f;
							w.Stone.Four(W.Wood, s.At + turn * new Vector3(-a, ya - 0.07f, a), s.At + turn * new Vector3(a, ya - 0.07f, a), s.At + turn * new Vector3(inner, high + 0.72f, inner), s.At + turn * new Vector3(-inner, high + 0.72f, inner), s.At + up * (high + 3f), 0.7f, 0.7f);
						}
						// The hip.
						w.Stone.Turned(W.Trim, new[] { s.At + turn * new Vector3(a, ya, a), s.At + turn * new Vector3(b, yb, b) }, new[] { 0.12f, 0.12f }, 6);
					}
				}
			}
			// One sees its ceiling from under it.
			w.Stone.Four(W.Trim, s.At + s.Turn * new Vector3(-wide, high + 0.3f, -wide), s.At + s.Turn * new Vector3(wide, high + 0.3f, -wide), s.At + s.Turn * new Vector3(wide, high + 0.3f, wide), s.At + s.Turn * new Vector3(-wide, high + 0.3f, wide), s.At + up * (high + 2f));
			w.Stone.Lathe(round ? W.Iron : W.Trim, s.At + up * (high + (round ? 0.8f + 2.7f * s.Wide : 3.1f)), 10, new[] { V(-0.1f, 0.3f), V(0.12f, 0.3f), V(0.2f, 0.12f), V(0.42f, 0.12f), V(0.6f, 0.26f), V(0.82f, 0.26f), V(1f, 0.1f), V(1.7f, 0.015f) });
			// What it was built for: a bowl of fire on a stepped foot.
			w.Stone.Post(W.Trim, s.At, 0.24f, 1.35f, 8, 22.5f);
			w.Stone.Post(W.Trim, s.At + up * 0.24f, 0.22f, 1.05f, 8, 22.5f);
			w.Stone.Lathe(W.Trim, s.At + up * 0.46f, 16, new[] { V(0f, 0.62f), V(0.12f, 0.48f), V(0.5f, 0.4f), V(0.62f, 0.55f), V(0.7f, 0.56f) });
			w.Stone.Lathe(W.Iron, s.At + up * 1.14f, 20, new[] { V(0f, 0.3f), V(0.08f, 0.55f), V(0.26f, 0.86f), V(0.42f, 0.98f), V(0.47f, 0.98f), V(0.44f, 0.86f), V(0.3f, 0.7f), V(0.26f, 0.02f) });
			w.Lit.Colour = new Vector4(1.7f, 0.42f, 0.07f, 1f);
			for (int k = 0; k < 9; k++)
			{
				w.Lit.Ball(s.At + Round(k / 8f, k == 0 ? 0f : 0.48f, 1.5f), 0.2f, 6);
			}
			w.Flame(s.At + up * 1.45f, 1.7f, Fire);
			w.Stone.Stop(s.At, 1.7f, 1.2f, 8);
		}) { Stops = true, Shines = true, Light = (s, w, add) => add(s.At + Vector3.up * 2.6f, Lamplight * 1.6f, 30f) };

		/// <summary>A tent of striped cloth on poles, with chests and a lamp under it.</summary>
		public static readonly AreaPiece Tent = new AreaPiece("Tent", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Vector3 up = Vector3.up;
			const int Sides_ = 8;
			float wide = 3.5f * s.Wide, eaves = 2.7f, peak = 5.6f * s.Wide;
			Color cloth = w.Design.Cloth, pale = Color.Lerp(cloth, new Color(0.62f, 0.54f, 0.4f), 0.8f);
			w.Stone.Post(W.Wood, s.At, peak + 0.7f, 0.11f, 8, 0f, 0.7f);
			for (int k = 0; k < Sides_; k++)
			{
				float a = (k + 0.5f) / Sides_, b = (k + 1.5f) / Sides_, mid = (k + 1f) / Sides_;
				Vector3 foot = s.At + s.Turn * Round(a, wide);
				w.Stone.Post(W.Wood, foot, eaves + 0.1f, 0.07f, 6, 0f);
				w.Stone.Stop(foot, eaves, 0.1f, 4);
				if (!far)
				{
					w.Stone.Turned(W.Wood, new[] { foot + up * eaves, s.At + s.Turn * Round(a, wide * 1.42f) }, new[] { 0.02f, 0.02f }, 4);
				}
				// Two widths of cloth to a side, in turn dark and pale, that hang a little between the poles.
				const int Rows = 5;
				for (int half = 0; half < 2; half++)
				{
					float from = half == 0 ? a : mid, to = half == 0 ? mid : b;
					Vector3 At(float turn, float t)
					{
						float sag = Mathf.Abs(turn - mid) < 0.001f ? 0.16f * Mathf.Sin(Mathf.PI * (0.25f + t * 0.7f)) : 0f;
						return s.At + s.Turn * Round(turn, Mathf.Lerp(wide * 1.06f, 0.1f, t) * (Mathf.Abs(turn - mid) < 0.001f ? 0.925f : 1f), Mathf.Lerp(eaves, peak, Mathf.Pow(t, 1.5f)) - sag);
					}
					w.Paint.Colour = half == 0 ? AreaWorks.Of(cloth, 1f, 0.03f) : AreaWorks.Of(pale, 1f, 0.03f);
					for (int i = 0; i < (far ? 1 : Rows); i++)
					{
						float t0 = far ? 0f : (float)i / Rows, t1 = far ? 1f : (i + 1f) / Rows;
						Vector3 p = At(from, t0), q = At(to, t0), o = At(from, t1), n = At(to, t1);
						w.Paint.Four(p, q, n, o, s.At, 0.85f, 1f);
						w.Paint.Four(p, q, n, o, s.At + up * 40f, 0.5f, 0.55f);
					}
					// The valance, in points.
					Vector3 low0 = At(from, 0f), low1 = At(to, 0f), tip = (low0 + low1) * 0.5f - up * 0.62f;
					w.Paint.Four(low0, low1, Vector3.Lerp(low1, tip, 0.5f), tip, s.At + up * eaves, 1f, 0.8f);
					w.Paint.Four(low0, low1, tip, Vector3.Lerp(low0, tip, 0.5f), s.At + up * eaves, 1f, 0.8f);
				}
			}
			for (int k = 0; k < 4; k++)
			{
				// What was left under it.
				Vector3 at = s.At + s.Turn * Round(0.56f + 0.11f * k, wide * 0.68f);
				float yaw = 360f * Hash(k, 1, 1, s.Seed), size = 0.36f + 0.16f * Hash(k, 2, 1, s.Seed);
				if ((k + s.Seed & 1) == 0)
				{
					w.Stone.Block(W.Wood, at + up * size, new Vector3(size * 1.3f, size, size * 0.9f), yaw, 0.04f);
					for (int band = -1; band <= 1 && !far; band += 2)
					{
						w.Stone.Block(W.Iron, at + up * size + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (size * 0.8f * band), new Vector3(0.05f, size + 0.02f, size * 0.9f + 0.02f), yaw, 0f);
					}
				}
				else
				{
					w.Stone.Lathe(W.Wood, at, far ? 8 : 14, new[] { V(0f, size * 0.8f), V(size * 1.2f, size), V(size * 2.4f, size * 0.8f), V(size * 2.35f, size * 0.7f), V(size * 2.3f, 0.02f) });
					for (int band = 0; band < 2 && !far; band++)
					{
						w.Stone.Lathe(W.Iron, at + up * (size * (0.55f + 1.15f * band)), 14, new[] { V(0f, size * 0.95f), V(0.02f, size * 1.02f), V(0.12f, size * 1.02f), V(0.14f, size * 0.95f) });
					}
				}
				w.Stone.Stop(at, size * 2f, size * 1.1f, 6);
			}
			Vector3 lamp = s.At + s.Turn * new Vector3(0.45f, eaves + 0.4f, 0f);
			w.Lit.Colour = new Vector4(2.6f, 1.25f, 0.42f, 1f);
			w.Lit.Ball(lamp, 0.13f, 8);
			w.Stone.Lathe(W.Iron, lamp + up * 0.12f, 6, new[] { V(0f, 0.2f), V(0.1f, 0.05f), V(0.5f, 0.015f) });
			w.Stone.Stop(s.At, 3f, 0.2f, 6);
		}) { Stops = true, Shines = true, Light = (s, w, add) => add(s.At + Vector3.up * 2.9f, Lamplight * 1.2f, 22f) };

		/// <summary>A round hut one can go into: staves, a cone of shingles, windows that shine, a lamp within.</summary>
		public static readonly AreaPiece Hut = new AreaPiece("Hut", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Vector3 up = Vector3.up;
			const int Staves = 24, Door = 4;
			float wide = 3.1f * s.Wide, high = 2.9f + 0.3f * Hash(1, 1, 1, s.Seed), peak = high + wide * (0.95f + 0.4f * Hash(2, 1, 1, s.Seed));
			for (int k = 0; k < Staves; k++)
			{
				// A gap of four where its door is.
				float a = 0.25f + (k - Door * 0.5f) / Staves, b = a + 1f / Staves, mid = (a + b) * 0.5f;
				Quaternion turn = s.Turn * Quaternion.Euler(0f, 90f - mid * 360f, 0f);
				Vector3 at = s.At + s.Turn * Round(mid, wide);
				float half = wide * Mathf.PI / Staves;
				if (k < Door)
				{
					w.Stone.Block(W.Wood, at + up * (high - 0.24f), new Vector3(half + 0.02f, 0.26f, 0.1f), turn, 0.02f);
					continue;
				}
				bool window = k % 5 == 2;
				if (window)
				{
					w.Stone.Block(W.Wood, at + up * 0.6f, new Vector3(half - 0.015f, 0.6f, 0.09f), turn, 0.03f);
					w.Stone.Block(W.Wood, at + up * (high * 0.5f + 1f), new Vector3(half - 0.015f, high * 0.5f - 1f, 0.09f), turn, 0.03f);
					w.Lit.Colour = AreaWorks.Of(Lamplight, 1.5f, 1f);
					w.Lit.Block(at + up * 1.6f, new Vector3(half - 0.05f, 0.4f, 0.015f), turn);
					w.Stone.Block(W.Wood, at + up * 1.6f, new Vector3(0.025f, 0.4f, 0.05f), turn, 0f);
					w.Stone.Block(W.Wood, at + up * 1.6f, new Vector3(half, 0.025f, 0.05f), turn, 0f);
					if (!far)
					{
						// A sill with a box of herbs, and shutters turned back against the wall.
						Vector3 out_ = turn * Vector3.forward * (Vector3.Dot(turn * Vector3.forward, at - s.At) > 0f ? 1f : -1f), side = turn * Vector3.right;
						w.Stone.Block(W.Wood, at + up * 1.12f + out_ * 0.2f, new Vector3(half + 0.12f, 0.1f, 0.12f), turn, 0.02f);
						for (int hand = -1; hand <= 1; hand += 2)
						{
							w.Stone.Block(W.Wood, at + up * 1.6f + side * (hand * (half + 0.2f)) + out_ * 0.17f, new Vector3(0.19f, 0.43f, 0.025f), turn, 0.01f);
							w.Stone.Block(W.Iron, at + up * 1.85f + side * (hand * (half + 0.2f)) + out_ * 0.2f, new Vector3(0.18f, 0.02f, 0.012f), turn, 0f);
							w.Stone.Block(W.Iron, at + up * 1.35f + side * (hand * (half + 0.2f)) + out_ * 0.2f, new Vector3(0.18f, 0.02f, 0.012f), turn, 0f);
						}
						for (int leaf = 0; leaf < 5; leaf++)
						{
							w.Stone.Blob(W.Ground, at + up * (1.26f + 0.04f * Hash(leaf, k, 1, s.Seed)) + out_ * 0.2f + side * ((leaf - 2f) * half * 0.42f), turn, 6, way => way * (0.09f + 0.04f * Hash(leaf, k, 2, s.Seed)));
						}
					}
				}
				else
				{
					w.Stone.Block(W.Wood, at + up * (high * 0.5f), new Vector3(half - 0.015f, high * 0.5f, 0.08f + 0.03f * Hash(k, 2, 1, s.Seed)), turn, 0.03f);
				}
				if ((k & 1) == 0)
				{
					w.Stone.Stop(s.At + s.Turn * Round(b, wide) + up * (high * 0.5f), new Vector3(half * 2f, high * 0.5f, 0.14f), turn.eulerAngles.y - 180f / Staves);
				}
			}
			for (int hand = 0; hand < 2; hand++)
			{
				w.Stone.Post(W.Wood, s.At + s.Turn * Round(0.25f + (hand - 0.5f) * Door / Staves, wide * 1.02f), high + 0.1f, 0.15f, 8, 0f);
			}
			// Two hoops hold the staves.
			for (int hoop = 0; hoop < 2 && !far; hoop++)
			{
				var line = new Vector3[Staves - Door + 1];
				for (int k = 0; k < line.Length; k++)
				{
					line[k] = s.At + s.Turn * Round(0.25f + (k + Door * 0.5f) / Staves, wide + 0.12f, 0.45f + hoop * (high - 0.9f));
				}
				w.Stone.Turned(W.Wood, line, AreaWorks.Even(line.Length, 0.05f), 5);
			}
			// Shingles in rows, each over the one below it, and what is under them.
			int rows = far ? 2 : 8, round = far ? 10 : 24;
			for (int i = 0; i < rows; i++)
			{
				float t0 = (float)i / rows, t1 = (i + 1f) / rows;
				float Out(float t) => Mathf.Lerp(wide * 1.36f, 0.12f, Mathf.Pow(t, 0.82f));
				float Up(float t) => Mathf.Lerp(high - 0.35f, peak, t);
				w.Stone.Lathe(W.Roof, s.At, round, new[] { V(Up(t0) - 0.08f, Out(t0) - 0.05f), V(Up(t0), Out(t0) + 0.03f), V(Up(t1) + 0.05f, Out(t1) - 0.02f) }, (t, turn) => 1f + 0.012f * (Hash((int)(turn * round), i, 5, s.Seed) - 0.5f));
			}
			for (int k = 0; k < (far ? 0 : 12); k++)
			{
				w.Stone.Turned(W.Wood, new[] { s.At + s.Turn * Round(k / 12f, wide * 1.3f, high - 0.42f), s.At + s.Turn * Round(k / 12f, wide * 0.6f, high - 0.55f + (peak - high) * 0.45f), s.At + s.Turn * Round(k / 12f, 0.05f, peak - 0.75f) }, new[] { 0.06f, 0.06f, 0.05f }, 5);
			}
			// Reeds hang over the edge of it, and lie along its foot in bundles.
			for (int k = 0; k < (far ? 0 : 64); k++)
			{
				float turn = (k + 0.7f * Hash(k, 6, 1, s.Seed)) / 64f, long_ = 0.2f + 0.24f * Hash(k, 7, 1, s.Seed);
				Vector3 head = s.At + s.Turn * Round(turn, wide * 1.27f, high - 0.27f);
				w.Stone.Block(W.Roof, head + s.Turn * Round(turn, 0.18f, -0.12f), new Vector3(0.1f + 0.06f * Hash(k, 8, 1, s.Seed), 0.045f, long_), s.Turn * Quaternion.Euler(24f + 14f * Hash(k, 9, 1, s.Seed), 90f - turn * 360f, 0f), 0f);
			}
			w.Stone.Lathe(W.Wood, s.At + up * (peak - 0.15f), 8, new[] { V(0f, 0.2f), V(0.15f, 0.22f), V(0.3f, 0.1f), V(1f, 0.02f) });
			// A bench, a table, and the lamp over it.
			w.Stone.Lathe(W.Wood, s.At - s.Way * (wide * 0.35f), 12, new[] { V(0f, 0.3f), V(0.1f, 0.12f), V(0.7f, 0.1f), V(0.76f, 0.62f), V(0.83f, 0.62f), V(0.83f, 0.01f) });
			Vector3 lamp = s.At + up * (high - 0.35f);
			w.Lit.Colour = new Vector4(2.6f, 1.25f, 0.42f, 1f);
			w.Lit.Ball(lamp, 0.14f, 8);
			w.Stone.Lathe(W.Iron, lamp + up * 0.12f, 6, new[] { V(0f, 0.22f), V(0.12f, 0.05f), V(peak - high, 0.015f) });
			w.Stone.Stop(s.At - s.Way * (wide * 0.35f), 0.85f, 0.6f, 8);
		}) { Stops = true, Shines = true, Light = (s, w, add) => add(s.At + Vector3.up * 2.5f, Lamplight * 1.25f, 20f) };
	}
}
