using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What a building shows to the hall it stands in, windows and buttresses, and what its rooms are furnished with.
	public static partial class AreaPieces
	{
		/// <summary>Whether nobody is at home behind a window: one in four.</summary>
		internal static bool Dark(int seed) => seed % 4 == 3;

		/// <summary>A window of small panes in a carved frame, lit from within; one in four is dark.</summary>
		public static readonly AreaPiece LitWindow = new AreaPiece("Window", PiecePlace.Wall, (s, w, r) =>
		{
			bool far = w.Stone.Far, dark = Dark(s.Seed);
			MonumentKind kind = w.Building;
			bool square = kind == MonumentKind.Temple || kind == MonumentKind.Pyramid;
			// The pane lies just before the blocks of the wall that stand out furthest.
			const float Pane = 0.57f, Front = 0.79f;
			float half = 0.62f * s.Wide, sill = 1.1f, spring = 1.1f + 1.9f * s.Wide, pointed = kind == MonumentKind.Castle ? 0.4f : 0f;
			float rise = square ? 0f : Mathf.Sqrt((half + 2f * half * pointed) * half), crown = spring + rise;
			w.Lit.Colour = dark ? new Vector4(0.035f, 0.045f, 0.06f, 1f) : AreaWorks.Of(Lamplight, 1.25f, 1f);
			w.Lit.Block(w.OnCliff(s, 0f, (sill + spring) * 0.5f, Pane), new Vector3(half, (spring - sill) * 0.5f, 0.02f), s.Turn);
			for (int k = 0; k < (square ? 0 : 3); k++)
			{
				// Up into the arch, by steps as wide as the arch is at their foot: what is too much lies behind the frame.
				float t = (k + 1f) / 3f, foot = rise * k / 3f, off = half * pointed, wide = Mathf.Sqrt((half + off) * (half + off) - foot * foot) - off;
				w.Lit.Block(w.OnCliff(s, 0f, spring + rise * (t - 1f / 6f), Pane), new Vector3(wide, rise / 6f, 0.02f), s.Turn);
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				float a = hand * half, b = hand * (half + 0.3f);
				w.Block(W.Trim, s, Mathf.Min(a, b), Mathf.Max(a, b), sill - 0.05f, spring, 0.2f, Front, 0.04f);
				if (!far)
				{
					w.Block(W.Trim, s, Mathf.Min(hand * (half - 0.04f), hand * (half + 0.36f)), Mathf.Max(hand * (half - 0.04f), hand * (half + 0.36f)), spring - 0.16f, spring + 0.04f, 0.2f, Front + 0.07f, 0.03f);
				}
			}
			if (square)
			{
				w.Block(W.Trim, s, -half - 0.42f, half + 0.42f, spring, spring + 0.42f, 0.2f, Front + 0.05f, 0.05f);
				w.Block(W.Trim, s, -half - 0.52f, half + 0.52f, spring + 0.42f, spring + 0.58f, 0.2f, Front + 0.2f, 0.04f);
			}
			else
			{
				w.Arch(W.Trim, s, 0f, spring, half, 0f, pointed, far ? 5 : 10, V(0f, 0.3f), V(0f, Front), V(0.05f, Front + 0.05f), V(0.17f, Front + 0.05f), V(0.2f, Front), V(0.28f, Front), V(0.32f, Front + 0.12f), V(0.42f, Front + 0.12f), V(0.42f, 0.3f));
			}
			// Its sill on two brackets.
			w.Block(W.Trim, s, -half - 0.45f, half + 0.45f, sill - 0.24f, sill, 0.2f, Front + 0.24f, 0.05f);
			if (far)
			{
				return;
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Block(W.Trim, s, hand * half - 0.12f, hand * half + 0.12f, sill - 0.56f, sill - 0.24f, 0.2f, Front + 0.08f, 0.05f);
			}
			// A mullion, and bars between the panes.
			w.Block(W.Trim, s, -0.055f, 0.055f, sill, crown - 0.04f, Pane, Front - 0.1f, 0.02f);
			for (float y = sill + 0.38f; y < spring + 0.1f; y += 0.38f)
			{
				w.Block(W.Iron, s, -half, half, y - 0.016f, y + 0.016f, Pane, Pane + 0.05f, 0f);
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Block(W.Iron, s, hand * half * 0.52f - 0.014f, hand * half * 0.52f + 0.014f, sill, spring + rise * 0.6f, Pane, Pane + 0.045f, 0f);
			}
		}) { Shines = true };

		/// <summary>A pier against a wall as high as the wall is, less deep above each of its two slopes.</summary>
		public static readonly AreaPiece Buttress = new AreaPiece("Buttress", PiecePlace.Wall, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier), top = floor + s.High, low = floor;
			w.Block(W.Trim, s, -1.12f, 1.12f, floor - 0.05f, floor + 0.62f, 0f, 2.02f, 0.08f);
			w.Block(W.Trim, s, -1.02f, 1.02f, floor + 0.62f, floor + 0.86f, 0f, 1.92f, 0.06f);
			low += 0.86f;
			for (int tier = 0; tier < 3; tier++)
			{
				float high = tier == 2 ? top - 0.4f : floor + s.High * (0.36f + 0.33f * tier), deep = 1.76f - 0.46f * tier, wide = 0.92f - 0.1f * tier;
				int courses = far ? 1 : Mathf.Max(1, Mathf.RoundToInt((high - low) / 0.95f));
				for (int i = 0; i < courses; i++)
				{
					float y0 = Mathf.Lerp(low, high, (float)i / courses), y1 = Mathf.Lerp(low, high, (i + 1f) / courses), in_ = far ? 0f : 0.03f * Hash(i, tier, 3, s.Seed);
					w.Block(W.Trim, s, -wide + in_, wide - in_, y0, y1, 0f, deep - in_, 0.055f);
				}
				// Water runs off its shoulder.
				float next = tier == 2 ? 0.35f : deep - 0.46f;
				w.Block(W.Trim, s, -wide - 0.08f, wide + 0.08f, high, high + 0.16f, 0f, deep + 0.1f, 0.04f);
				if (!far)
				{
					Vector3 inside = w.OnCliff(s, 0f, high, 0f);
					w.Stone.Four(W.Trim, w.OnCliff(s, -wide, high + 0.16f, deep), w.OnCliff(s, wide, high + 0.16f, deep), w.OnCliff(s, wide, high + 0.86f, next - 0.05f), w.OnCliff(s, -wide, high + 0.86f, next - 0.05f), inside);
					for (int hand = -1; hand <= 1; hand += 2)
					{
						w.Stone.Three(W.Trim, w.OnCliff(s, hand * wide, high + 0.16f, deep), w.OnCliff(s, hand * wide, high + 0.86f, next - 0.05f), w.OnCliff(s, hand * wide, high + 0.16f, next - 0.05f), inside);
					}
				}
				low = high + 0.16f;
			}
			w.Stone.Stop(w.OnCliff(s, 0f, floor + Mathf.Min(s.High, 12f) * 0.5f, 0.95f), new Vector3(1f, Mathf.Min(s.High, 12f) * 0.5f, 0.95f), s.Turn.eulerAngles.y);
		}) { Stops = true };

		/// <summary>A hoop of candles on chains from the ceiling: its height is how far down it hangs.</summary>
		public static readonly AreaPiece CandleHoop = new AreaPiece("Candle hoop", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Vector3 up = Vector3.up, hoop = s.At - up * s.High;
			for (int ring = 0; ring < 2; ring++)
			{
				float wide = (ring == 0 ? 1.55f : 0.85f) * s.Wide;
				Vector3 at = hoop + up * (ring * 0.75f);
				w.Stone.Lathe(W.Iron, at, far ? 10 : 24, new[] { V(0f, wide - 0.05f), V(0f, wide + 0.05f), V(0.14f, wide + 0.06f), V(0.14f, wide - 0.05f), V(0f, wide - 0.05f) });
				int candles = ring == 0 ? 10 : 6;
				for (int k = 0; k < candles; k++)
				{
					Vector3 foot = at + s.Turn * Round((k + 0.5f * ring) / candles, wide);
					if (!far)
					{
						w.Stone.Lathe(W.Iron, foot + up * 0.12f, 8, new[] { V(0f, 0.04f), V(0.05f, 0.05f), V(0.09f, 0.13f), V(0.12f, 0.13f), V(0.1f, 0.03f) });
						w.Lit.Colour = new Vector4(0.62f, 0.5f, 0.33f, 1f);
						w.Lit.Rod(new[] { foot + up * 0.2f, foot + up * (0.4f + 0.1f * Hash(k, ring, 1, s.Seed)) }, new[] { 0.045f, 0.04f }, 6);
					}
					w.Flame(foot + up * 0.44f, 0.3f, Fire);
				}
			}
			for (int k = 0; k < 4; k++)
			{
				Vector3 foot = hoop + s.Turn * Round(k / 4f, 1.55f * s.Wide, 0.12f), head = hoop + up * 2.3f;
				w.Stone.Turned(W.Iron, new[] { foot, hoop + s.Turn * Round(k / 4f, 0.85f * s.Wide, 0.85f), head }, new[] { 0.03f, 0.03f, 0.03f }, 4);
			}
			w.Stone.Lathe(W.Iron, hoop + up * 2.2f, 10, new[] { V(0f, 0.03f), V(0.08f, 0.14f), V(0.2f, 0.18f), V(0.32f, 0.1f), V(0.4f, 0.03f) });
			w.Chain(s.At, s.High - 2.55f, 0.34f, false);
		}) { Passes = true, Shines = true, Light = (s, w, add) => add(s.At - Vector3.up * (s.High - 0.4f), Lamplight * 1.7f, 26f) };

		/// <summary>A long table with a bench on either side, set for a meal nobody came to.</summary>
		public static readonly AreaPiece LongTable = new AreaPiece("Long table", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			Vector3 up = Vector3.up;
			float half = 2.7f * s.Wide, yaw = s.Turn.eulerAngles.y;
			Vector3 P(float x, float y, float z) => s.At + s.Turn * new Vector3(x, y, z);
			for (int k = 0; k < 4; k++)
			{
				w.Stone.Block(W.Wood, P(-0.45f + 0.3f * k, 0.98f, 0.02f * Hash(k, 1, 2, s.Seed)), new Vector3(0.145f, 0.045f, half), yaw, 0.015f);
			}
			for (int end = -1; end <= 1; end++)
			{
				float z = end * (half - 0.55f);
				w.Stone.Block(W.Wood, P(0f, 0.86f, z), new Vector3(0.52f, 0.07f, 0.09f), yaw, 0.02f);
				w.Stone.Block(W.Wood, P(0f, 0.45f, z), new Vector3(0.17f, 0.36f, 0.08f), yaw, 0.03f);
				w.Stone.Block(W.Wood, P(0f, 0.07f, z), new Vector3(0.46f, 0.07f, 0.11f), yaw, 0.03f);
			}
			w.Stone.Block(W.Wood, P(0f, 0.36f, 0f), new Vector3(0.05f, 0.07f, half - 0.3f), yaw, 0.02f);
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Stone.Block(W.Wood, P(hand * 1.12f, 0.5f, 0f), new Vector3(0.19f, 0.04f, half - 0.15f), yaw, 0.015f);
				for (int end = -1; end <= 1; end += 2)
				{
					w.Stone.Block(W.Wood, P(hand * 1.12f, 0.23f, end * (half - 0.6f)), new Vector3(0.15f, 0.23f, 0.05f), yaw, 0.02f);
				}
			}
			if (!far)
			{
				for (int k = 0; k < 10; k++)
				{
					// Plates, cups, and here and there a jug.
					float side = (k & 1) == 0 ? -0.36f : 0.36f, z = -half + 0.5f + (k >> 1) * (half * 2f - 1f) / 4f;
					if (Hash(k, 4, 1, s.Seed) < 0.8f)
					{
						w.Stone.Lathe(W.Iron, P(side, 1.027f, z), 12, new[] { V(0f, 0.08f), V(0.012f, 0.1f), V(0.03f, 0.155f), V(0.034f, 0.15f), V(0.016f, 0.09f), V(0.014f, 0.005f) });
					}
					if (Hash(k, 5, 1, s.Seed) < 0.7f)
					{
						w.Stone.Lathe(W.Iron, P(side * 0.55f, 1.027f, z + 0.2f), 8, new[] { V(0f, 0.045f), V(0.02f, 0.02f), V(0.07f, 0.018f), V(0.1f, 0.05f), V(0.17f, 0.055f), V(0.165f, 0.045f), V(0.11f, 0.01f) });
					}
				}
				w.Stone.Lathe(W.Trim, P(0.08f, 1.027f, half * 0.4f), 12, new[] { V(0f, 0.07f), V(0.05f, 0.12f), V(0.15f, 0.13f), V(0.24f, 0.07f), V(0.3f, 0.06f), V(0.33f, 0.075f), V(0.32f, 0.05f) });
			}
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 stick = P(0f, 1.027f, k * half * 0.55f);
				w.Stone.Lathe(W.Iron, stick, 10, new[] { V(0f, 0.1f), V(0.02f, 0.1f), V(0.05f, 0.03f), V(0.2f, 0.022f), V(0.24f, 0.08f), V(0.26f, 0.08f), V(0.25f, 0.02f) });
				w.Lit.Colour = new Vector4(0.62f, 0.5f, 0.33f, 1f);
				w.Lit.Rod(new[] { stick + up * 0.25f, stick + up * 0.42f }, new[] { 0.035f, 0.032f }, 6);
				w.Flame(stick + up * 0.43f, 0.24f, Fire);
			}
			w.Stone.Stop(P(0f, 0.5f, 0f), new Vector3(1.3f, 0.52f, half), yaw);
		}) { Stops = true, Shines = true, Light = (s, w, add) => add(s.At + Vector3.up * 1.9f, Lamplight * 0.7f, 11f) };

		/// <summary>A chest of stone on a stepped foot, with whoever lies in it carved on its lid.</summary>
		public static readonly AreaPiece Sarcophagus = new AreaPiece("Sarcophagus", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float yaw = s.Turn.eulerAngles.y, size = s.Wide;
			Vector3 P(float x, float y, float z) => s.At + s.Turn * new Vector3(x * size, y * size, z * size);
			w.Stone.Block(W.Trim, P(0f, 0.12f, 0f), new Vector3(1.7f, 0.14f, 2.5f) * size, yaw, 0.05f);
			w.Stone.Block(W.Trim, P(0f, 0.36f, 0f), new Vector3(1.35f, 0.12f, 2.15f) * size, yaw, 0.05f);
			w.Stone.Block(W.Trim, P(0f, 0.56f, 0f), new Vector3(0.98f, 0.08f, 1.75f) * size, yaw, 0.04f);
			w.Stone.Block(W.Trim, P(0f, 1.05f, 0f), new Vector3(0.84f, 0.42f, 1.6f) * size, yaw, 0.03f);
			w.Stone.Block(W.Trim, P(0f, 1.53f, 0f), new Vector3(1f, 0.08f, 1.78f) * size, yaw, 0.04f);
			w.Stone.Stop(P(0f, 0.8f, 0f), new Vector3(1.05f, 0.82f, 1.85f) * size, yaw);
			w.Stone.Stop(P(0f, 0.12f, 0f), new Vector3(1.7f, 0.14f, 2.5f) * size, yaw);
			if (far)
			{
				w.Stone.Block(W.Trim, P(0f, 1.75f, 0f), new Vector3(0.45f, 0.18f, 1.35f) * size, yaw, 0.1f);
				return;
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				// Arches along its sides with a shield in each.
				Vector3 out_ = s.Turn * new Vector3(hand, 0f, 0f), along = s.Turn * Vector3.forward;
				for (int k = -2; k <= 2; k++)
				{
					w.Stone.Boss(W.Trim, P(hand * 0.84f, 1.05f, k * 0.62f), along * (0.25f * size), Vector3.up * (0.3f * size), out_ * (0.05f * size), 0.04f);
					w.Stone.Boss(W.Trim, P(hand * 0.89f, 1.05f, k * 0.62f), along * (0.14f * size), Vector3.up * (0.17f * size), out_ * (0.05f * size), 0.05f);
				}
				// The arm, folded over the breast.
				w.Stone.Turned(W.Trim, new[] { P(hand * 0.33f, 1.8f, 0.72f), P(hand * 0.42f, 1.78f, 0.3f), P(hand * 0.12f, 1.98f, 0.28f) }, new[] { 0.12f * size, 0.1f * size, 0.08f * size }, 8);
				w.Stone.Turned(W.Trim, new[] { P(hand * 0.17f, 1.78f, -0.1f), P(hand * 0.17f, 1.8f, -0.75f), P(hand * 0.13f, 1.76f, -1.25f), P(hand * 0.15f, 1.92f, -1.4f) }, new[] { 0.17f * size, 0.14f * size, 0.1f * size, 0.06f * size }, 8);
			}
			w.Stone.Blob(W.Trim, P(0f, 1.76f, 0.42f), s.Turn, 12, v => new Vector3(v.x * 0.36f, v.y * 0.2f, v.z * 0.5f) * size);
			w.Stone.Blob(W.Trim, P(0f, 1.8f, 1.12f), s.Turn, 12, v => new Vector3(v.x * 0.155f, v.y * 0.19f, v.z * 0.2f) * size);
			w.Stone.Block(W.Trim, P(0f, 1.67f, 1.18f), new Vector3(0.42f, 0.07f, 0.24f) * size, yaw, 0.05f);
			// The sword it holds.
			w.Stone.Block(W.Trim, P(0f, 1.99f, -0.25f), new Vector3(0.045f, 0.025f, 0.62f) * size, yaw, 0.015f);
			w.Stone.Block(W.Trim, P(0f, 2f, 0.39f), new Vector3(0.2f, 0.035f, 0.04f) * size, yaw, 0.015f);
		}) { Stops = true };

		/// <summary>Shelves against a wall, full of books and what is kept beside them.</summary>
		public static readonly AreaPiece Bookcase = new AreaPiece("Bookcase", PiecePlace.Wall, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier);
			const float Back = 0.42f, Front = 0.95f, HalfWide = 1.7f, High = 3.3f;
			w.Block(W.Wood, s, -HalfWide, HalfWide, floor, floor + High, Back - 0.1f, Back + 0.06f, 0f);
			for (int k = -1; k <= 1; k++)
			{
				w.Block(W.Wood, s, k * (HalfWide - 0.06f) - 0.06f, k * (HalfWide - 0.06f) + 0.06f, floor, floor + High, Back, Front, 0.02f);
			}
			w.Block(W.Wood, s, -HalfWide - 0.12f, HalfWide + 0.12f, floor + High, floor + High + 0.14f, Back - 0.05f, Front + 0.12f, 0.04f);
			w.Block(W.Wood, s, -HalfWide - 0.06f, HalfWide + 0.06f, floor, floor + 0.16f, Back, Front + 0.06f, 0.03f);
			w.Stone.Stop(w.OnCliff(s, 0f, floor + High * 0.5f, (Back + Front) * 0.5f), new Vector3(HalfWide, High * 0.5f, (Front - Back) * 0.5f), s.Turn.eulerAngles.y);
			for (int row = 0; row < 6; row++)
			{
				float y = floor + 0.16f + row * 0.52f;
				w.Block(W.Wood, s, -HalfWide + 0.1f, HalfWide - 0.1f, y, y + 0.045f, Back, Front - 0.03f, 0.01f);
				if (far)
				{
					w.Paint.Colour = new Vector4(0.12f, 0.06f, 0.035f, 0f);
					w.Paint.Block(w.OnCliff(s, 0f, y + 0.2f, Back + 0.2f), new Vector3(HalfWide - 0.2f, 0.16f, 0.15f), s.Turn);
					continue;
				}
				float x = -HalfWide + 0.15f;
				for (int k = 0; x < HalfWide - 0.2f && k < 70; k++)
				{
					float thick = 0.035f + 0.05f * Hash(k, row, 1, s.Seed), high = 0.27f + 0.15f * Hash(k, row, 2, s.Seed), deep = 0.13f + 0.05f * Hash(k, row, 3, s.Seed), hue = Hash(k, row, 4, s.Seed);
					if (Hash(k >> 2, row, 5, s.Seed) < 0.13f || Mathf.Abs(x + thick) < 0.1f)
					{
						x += 0.11f;
						continue;
					}
					Color cover = hue < 0.3f ? new Color(0.3f, 0.07f, 0.05f) : hue < 0.52f ? new Color(0.08f, 0.17f, 0.11f) : hue < 0.72f ? new Color(0.09f, 0.11f, 0.24f) : hue < 0.9f ? new Color(0.27f, 0.17f, 0.08f) : new Color(0.42f, 0.33f, 0.2f);
					w.Paint.Colour = AreaWorks.Of(cover, 0.7f + 0.5f * Hash(k, row, 6, s.Seed), 0f);
					w.Paint.Block(w.OnCliff(s, x + thick * 0.5f, y + 0.045f + high * 0.5f, Back + 0.1f + deep), new Vector3(thick * 0.5f - 0.002f, high * 0.5f, deep), s.Turn);
					x += thick;
				}
			}
		}) { Stops = true };

		/// <summary>Spears, axes and shields on a rack.</summary>
		public static readonly AreaPiece Armoury = new AreaPiece("Weapon rack", PiecePlace.Wall, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier);
			for (int k = 0; k < 2; k++)
			{
				w.Block(W.Wood, s, -1.8f, 1.8f, floor + 0.35f + 1.05f * k, floor + 0.47f + 1.05f * k, 0.6f, 0.78f - 0.06f * k, 0.02f);
				w.Block(W.Wood, s, -1.8f + 3.45f * k, -1.65f + 3.45f * k, floor, floor + 1.75f, 0.42f, 0.8f, 0.03f);
			}
			w.Stone.Stop(w.OnCliff(s, 0f, floor + 0.85f, 0.62f), new Vector3(1.8f, 0.85f, 0.22f), s.Turn.eulerAngles.y);
			for (int k = 0; k < 7; k++)
			{
				float x = -1.4f + k * 0.47f, high = 2.1f + 0.6f * Hash(k, 1, 1, s.Seed);
				if (Hash(k, 2, 1, s.Seed) < 0.2f)
				{
					continue;
				}
				Vector3 foot = w.OnCliff(s, x, floor, 0.92f), head = w.OnCliff(s, x + 0.05f, floor + high, 0.55f), way = (head - foot).normalized, right = s.Turn * Vector3.right;
				w.Stone.Turned(W.Wood, new[] { foot, head }, new[] { 0.024f, 0.022f }, 6);
				if (Hash(k, 3, 1, s.Seed) < 0.6f)
				{
					w.Stone.Turned(W.Iron, new[] { head - way * 0.04f, head + way * 0.1f, head + way * 0.42f }, new[] { 0.03f, 0.055f, 0.003f }, 4);
				}
				else
				{
					w.Stone.Boss(W.Iron, head - way * 0.16f + right * 0.12f, right * 0.13f, way * 0.2f, s.Way * 0.025f, 0.01f);
					w.Stone.Boss(W.Iron, head - way * 0.16f + right * 0.12f, right * -0.13f, way * 0.2f, s.Way * -0.025f, 0.01f);
				}
			}
			for (int k = -1; k <= 1; k += 2)
			{
				// A round shield over it on either side.
				Vector3 at = w.OnCliff(s, k * 1f, floor + 3.45f, 0.44f), up = Vector3.up, right = s.Turn * Vector3.right;
				const int Parts = 18;
				w.Paint.Colour = AreaWorks.Of(w.Design.Cloth, 0.9f, 0f);
				for (int i = 0; i < Parts; i++)
				{
					Vector3 On(float t, float wide, float out_) => at + (right * Mathf.Cos(t * Mathf.PI * 2f) + up * Mathf.Sin(t * Mathf.PI * 2f)) * wide + s.Way * out_;
					float a = (float)i / Parts, b = (i + 1f) / Parts;
					w.Paint.Four(On(a, 0.5f, 0.07f), On(b, 0.5f, 0.07f), On(b, 0.12f, 0.17f), On(a, 0.12f, 0.17f), at - s.Way, 0.8f, 1f);
					if (!far)
					{
						w.Stone.Four(W.Iron, On(a, 0.56f, 0.1f), On(b, 0.56f, 0.1f), On(b, 0.48f, 0.11f), On(a, 0.48f, 0.11f), at - s.Way);
						w.Stone.Four(W.Iron, On(a, 0.56f, 0.02f), On(b, 0.56f, 0.02f), On(b, 0.56f, 0.1f), On(a, 0.56f, 0.1f), at);
						w.Stone.Four(W.Iron, On(a, 0.48f, 0.11f), On(b, 0.48f, 0.11f), On(b, 0.48f, 0.06f), On(a, 0.48f, 0.06f), On((a + b) * 0.5f, 0.7f, 0.08f));
						w.Stone.Four(W.Iron, On(a, 0.13f, 0.16f), On(b, 0.13f, 0.16f), On(b, 0.02f, 0.26f), On(a, 0.02f, 0.26f), at - s.Way);
					}
				}
			}
		}) { Stops = true };

		/// <summary>A small round tower with a pointed roof on a corner of a wall. Its place is the wall's top, its height how far down it is held up from.</summary>
		public static readonly AreaPiece CornerTower = new AreaPiece("Corner tower", PiecePlace.Open, (s, w, r) =>
		{
			bool far = w.Stone.Far;
			float wide = 1.75f * s.Wide, low = s.High;
			Vector3 up = Vector3.up, foot = s.At - up * low;
			int round = far ? 8 : 20;
			// Rings one over the other widen from the wall's corner to the tower's foot.
			w.Stone.Lathe(W.Trim, foot, round, new[] { V(0f, 0.12f), V(0.35f, 0.42f), V(0.8f, 0.5f), V(0.85f, wide * 0.5f), V(1.3f, wide * 0.58f), V(1.35f, wide * 0.74f), V(1.8f, wide * 0.82f), V(1.85f, wide * 1.02f), V(2.3f, wide * 1.06f), V(2.4f, wide) });
			w.Stone.Lathe(W.Rock, foot + up * 2.35f, round, new[] { V(0f, wide), V(low * 0.5f, wide), V(low + 0.6f, wide) });
			w.Stone.Lathe(W.Trim, foot + up * (low * 0.55f + 2.2f), round, new[] { V(0f, wide), V(0.05f, wide + 0.12f), V(0.3f, wide + 0.12f), V(0.36f, wide) });
			float eaves = low + 2.9f;
			w.Stone.Lathe(W.Trim, foot + up * (eaves - 0.35f), round, new[] { V(0f, wide), V(0.2f, wide + 0.34f), V(0.42f, wide + 0.38f), V(0.5f, wide + 0.2f) });
			w.Stone.Lathe(W.Roof, foot + up * (eaves + 0.05f), round, new[] { V(0f, wide + 0.52f), V(0.9f, wide * 0.92f), V(2.6f, wide * 0.5f), V(4.6f, wide * 0.14f), V(5f, 0.05f) });
			w.Stone.Lathe(W.Iron, foot + up * (eaves + 4.9f), far ? 5 : 9, new[] { V(0f, 0.06f), V(0.2f, 0.2f), V(0.36f, 0.06f), V(1.3f, 0.02f) });
			for (int k = 0; k < 3; k++)
			{
				Quaternion turn = s.Turn * Quaternion.Euler(0f, -72f + 72f * k, 0f);
				Vector3 out_ = turn * Vector3.forward, at = foot + up * (low * 0.42f + 2.35f) + out_ * wide;
				w.Stone.Block(W.Trim, at, new Vector3(0.36f, 0.95f, 0.1f), turn, far ? 0f : 0.05f);
				w.Lit.Colour = AreaWorks.Of(Lamplight, 1.6f);
				w.Lit.Block(at + out_ * 0.05f, new Vector3(0.19f, 0.76f, 0.07f), turn);
			}
			w.Stone.Stop(s.At - up * 0.5f, 3f, wide, 8);
		}) { Stops = true, Shines = true };

		/// <summary>One cell of a ceiling: joists on a beam, or stone ribs with a sunk field between them.</summary>
		public static readonly AreaPiece Ceiling = new AreaPiece("Ceiling", PiecePlace.Open, (s, w, r) =>
		{
			if (w.Stone.Far)
			{
				return;
			}
			Vector3 up = Vector3.up;
			if (s.Wide < 1.5f)
			{
				w.Stone.Block(W.Wood, s.At + new Vector3(0f, -0.3f, 2.5f), new Vector3(2.5f, 0.17f, 0.15f), 0f, 0f);
				for (int k = 0; k < 4; k++)
				{
					w.Stone.Block(W.Wood, s.At + new Vector3(-1.875f + 1.25f * k, -0.08f, 0f), new Vector3(0.1f, 0.12f, 2.5f), 0f, 0f);
				}
				return;
			}
			w.Stone.Block(W.Trim, s.At + new Vector3(0f, -0.12f, 2.5f), new Vector3(2.5f, 0.17f, 0.3f), 0f, 0f);
			w.Stone.Block(W.Trim, s.At + new Vector3(2.5f, -0.12f, 0f), new Vector3(0.3f, 0.17f, 2.2f), 0f, 0f);
			w.Stone.Boss(W.Trim, s.At - up * 0.02f, Vector3.right * 1.3f, Vector3.forward * 1.3f, up * -0.12f, 0.22f);
			w.Stone.Boss(W.Trim, s.At - up * 0.12f, new Vector3(0.45f, 0f, 0.45f), new Vector3(-0.45f, 0f, 0.45f), up * -0.12f, 0.16f);
		}) { Passes = true };

		/// <summary>A runner of woven cloth over a floor, with a border and points: as long as its size.</summary>
		public static readonly AreaPiece Runner = new AreaPiece("Runner", PiecePlace.Walk, (s, w, r) =>
		{
			Vector3 right = s.Turn * Vector3.right, up = Vector3.up;
			float half = s.Wide * 0.5f;
			Color cloth = w.Design.Cloth, gold = new Color(0.5f, 0.35f, 0.12f);
			void Strip(float x0, float x1, Color colour, float bright, float lift)
			{
				w.Paint.Colour = AreaWorks.Of(colour, bright, 0f);
				Vector3 P(float x, float z) => s.At + right * x + s.Way * z + up * lift;
				w.Paint.Four(P(x0, -half), P(x1, -half), P(x1, half), P(x0, half), s.At - up);
			}
			Strip(-1.25f, 1.25f, cloth, 0.8f, 0.135f);
			for (int hand = -1; hand <= 1 && !w.Stone.Far; hand += 2)
			{
				Strip(Mathf.Min(hand * 1.02f, hand * 1.16f), Mathf.Max(hand * 1.02f, hand * 1.16f), gold, 0.9f, 0.14f);
				Strip(Mathf.Min(hand * 0.84f, hand * 0.9f), Mathf.Max(hand * 0.84f, hand * 0.9f), gold, 0.7f, 0.14f);
			}
			// Lozenges point to point down its middle, each with a smaller one of the cloth's colour in it.
			int many = Mathf.Max(1, Mathf.RoundToInt((s.Wide - 0.4f) / 1.1f));
			float apart = (s.Wide - 0.4f) / many;
			for (int k = 0; k < many && !w.Stone.Far; k++)
			{
				for (int inner = 0; inner < 2; inner++)
				{
					Vector3 at = s.At + s.Way * (-half + 0.2f + (k + 0.5f) * apart) + up * (0.14f + 0.004f * inner);
					float a = inner == 0 ? 0.4f : 0.24f, b = apart * (inner == 0 ? 0.5f : 0.3f);
					w.Paint.Colour = AreaWorks.Of(inner == 0 ? gold : cloth, inner == 0 ? 0.75f : 0.55f, 0f);
					w.Paint.Four(at - right * a, at - s.Way * b, at + right * a, at + s.Way * b, s.At - up);
				}
			}
		});
	}
}
