using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What masons left in the chambers between two rooms: walls in tiers with figures in their niches, knotwork, medallions,
	// clustered shafts, statues that pour, a pavilion over a well of light, stands with fire in them.
	public static partial class AreaPieces
	{
		private static Vector2 V(float x, float y) => new Vector2(x, y);

		/// <summary>How high one tier of a carved wall is: a storey.</summary>
		private const float Tier = DungeonPlan.StoreyHeight;

		/// <summary>One cell of a carved wall, from the floor to the roof. Its size says what is in it: 1 a figure in a niche, 2 knots, 3 a row of arches, 4 only its frame; 0 what is over a door. From 8 on it is carved up to the roof.</summary>
		public static readonly AreaPiece CarvedWall = new AreaPiece("Carved wall", PiecePlace.Wall, (s, w, r) =>
		{
			int kind = Mathf.RoundToInt(s.Wide) & 7, style = s.Seed / 8 % 3;
			// Where the floor is not level with its storey the first tier is shorter.
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier), top = floor + s.High, front = Mathf.Min(1.3f, w.Depth(s, 0f, Mathf.Min(top, 4f), true) + 0.06f), first = Tier - floor;
			if (first < 2.6f)
			{
				first += Tier;
			}
			first = Mathf.Min(first, s.High);
			if (kind != 0)
			{
				Foot(s, w, floor, front);
				Bay(s, w, r, floor, floor + first, front, kind, style);
				w.Stone.Stop(w.OnCliff(s, 0f, floor + 1.2f, front * 0.5f + 0.1f), new Vector3(2.5f, 1.2f, front * 0.5f + 0.1f), s.Turn.eulerAngles.y);
			}
			else
			{
				first = 0f;
			}
			// Higher up it is left to the wall behind it, but for a pier, which is all one piece of work.
			bool whole = Mathf.RoundToInt(s.Wide) >= 8;
			float last = whole ? top : Mathf.Min(top, floor + first + Tier * Mathf.RoundToInt(s.To.x));
			int tier = 0;
			for (float up = floor + first; up < last - 1.6f; up += Tier, tier++)
			{
				Over(s, w, r, up, Mathf.Min(top, up + Tier), Mathf.Min(1.5f, w.Depth(s, up, Mathf.Min(top, up + Tier), true) + 0.06f), tier + style, kind);
			}
		}) { Stops = true };

		private static void Foot(PieceSpot s, AreaWorks w, float floor, float front)
		{
			w.Moulding(W.Trim, s, -2.5f, 2.5f, floor, 0f, V(0f, front + 0.42f), V(0.2f, front + 0.42f), V(0.24f, front + 0.38f), V(0.24f, front + 0.28f), V(0.44f, front + 0.28f), V(0.5f, front + 0.2f), V(0.56f, front + 0.1f), V(0.56f, 0f));
		}

		/// <summary>The upright between two cells, half of it on each side of their border.</summary>
		private static void Shaft(PieceSpot s, AreaWorks w, float from, float to, float front, int style)
		{
			for (int hand = -1; hand <= 1; hand += 2)
			{
				float at = hand * 2.5f, h = -hand;
				if (w.Stone.Far)
				{
					w.Upright(W.Trim, s, at, from, to, front, hand < 0 ? new[] { V(0f, 0.2f), V(0.34f, 0.2f), V(0.34f, -0.2f) } : new[] { V(-0.34f, -0.2f), V(-0.34f, 0.2f), V(0f, 0.2f) });
					continue;
				}
				Vector2[] own = style == 0
					? new[] { V(0f, 0.24f), V(0.08f, 0.24f), V(0.11f, 0.19f), V(0.14f, 0.19f), V(0.17f, 0.24f), V(0.25f, 0.24f), V(0.3f, 0.19f), V(0.34f, 0.08f), V(0.42f, 0.08f), V(0.42f, -0.05f) }
					: style == 1
					? new[] { V(0f, 0.3f), V(0.1f, 0.27f), V(0.17f, 0.18f), V(0.19f, 0.12f), V(0.27f, 0.15f), V(0.33f, 0.12f), V(0.36f, 0.06f), V(0.44f, 0.06f), V(0.44f, -0.05f) }
					: new[] { V(0f, 0.22f), V(0.2f, 0.22f), V(0.24f, 0.16f), V(0.32f, 0.16f), V(0.36f, 0.08f), V(0.4f, 0.08f), V(0.4f, -0.05f) };
				if (hand > 0)
				{
					System.Array.Reverse(own);
					for (int i = 0; i < own.Length; i++)
					{
						own[i].x = -own[i].x;
					}
				}
				w.Upright(W.Trim, s, at, from + 0.42f, to - 0.5f, front, own);
				float a = hand < 0 ? -2.5f : 2.5f - 0.5f, b = a + 0.5f;
				// Its base, and a capital in three steps with a leaf at its corner.
				w.Block(W.Trim, s, a, b, from, from + 0.3f, 0f, front + 0.34f, 0f);
				w.Moulding(W.Trim, s, a, b, from + 0.3f, front, V(0f, 0.34f), V(0.05f, 0.33f), V(0.12f, 0.26f), V(0.12f, 0.2f));
				w.Moulding(W.Trim, s, a, b, to - 0.5f, front, V(0f, 0.1f), V(0f, 0.25f), V(0.05f, 0.28f), V(0.1f, 0.25f), V(0.3f, 0.36f), V(0.3f, 0.42f), V(0.5f, 0.42f), V(0.5f, 0f));
				w.Block(W.Trim, s, at + h * 0.04f - 0.05f * (1f + h) + (h > 0 ? 0.05f : -0.05f), at + h * 0.2f + (h > 0 ? 0f : 0.05f), to - 0.42f, to - 0.16f, front, front + 0.38f, 0f);
			}
		}

		/// <summary>What stands at eye's height: a niche in its frame, a band of knots under it and one over it.</summary>
		private static void Bay(PieceSpot s, AreaWorks w, DungeonRandom r, float from, float to, float front, int kind, int style)
		{
			float high = to - from, crown = to - 0.62f, sill = from + Mathf.Min(1.35f, high * 0.3f), room = crown - sill;
			Shaft(s, w, from + 0.5f, to - 0.3f, front, style);
			// The band under the sill.
			float band = sill - from - 0.56f - 0.14f;
			if (band > 0.3f)
			{
				w.Block(W.Trim, s, -2.08f, 2.08f, from + 0.6f, from + 0.66f, front - 0.1f, front + 0.1f, 0f);
				w.Braid(W.Trim, s, -2.05f, 2.05f, from + 0.62f + band * 0.5f, band * 0.86f, front, 2 + (style & 1), 0.055f, style == 1);
			}
			w.Moulding(W.Trim, s, -2.1f, 2.1f, sill - 0.16f, front, V(0f, 0f), V(0.03f, 0.1f), V(0.08f, 0.13f), V(0.08f, 0.24f), V(0.16f, 0.24f), V(0.16f, 0f));
			float pointed = style == 0 ? 0f : style == 1 ? 0.7f : 0.3f, wide = Mathf.Min(0.95f, room * 0.4f), rise = Mathf.Sqrt((wide + 2f * wide * pointed) * wide), spring = crown - rise - 0.36f;
			int parts = w.Stone.Far ? 6 : 12;
			switch (kind)
			{
				case 4:
					break;
				case 1:
				{
					// One niche, dark behind its figure, between two slender shafts.
					w.Field(W.Rock, s, 0f, sill, spring, wide, front - 0.03f, pointed, parts, 0.55f);
					w.Arch(W.Trim, s, 0f, spring, wide, front, pointed, parts, V(0f, -0.05f), V(0f, 0.3f), V(0.06f, 0.34f), V(0.12f, 0.28f), V(0.16f, 0.36f), V(0.24f, 0.36f), V(0.3f, 0.26f), V(0.3f, 0f));
					for (int hand = -1; hand <= 1; hand += 2)
					{
						Vector3 foot = w.OnCliff(s, hand * (wide + 0.15f), sill, front + 0.16f);
						w.Stone.Lathe(W.Trim, foot, 8, new[] { V(0f, 0.17f), V(0.1f, 0.17f), V(0.14f, 0.11f), V(0.2f, 0.10f), V(spring - sill - 0.24f, 0.09f), V(spring - sill - 0.2f, 0.12f), V(spring - sill - 0.1f, 0.16f), V(spring - sill, 0.18f) }, (t, a) => t > 0.2f && t < 0.85f ? 1f + 0.12f * Mathf.Cos((a * 3f + t * 2.5f) * Mathf.PI * 2f) : 1f, 0.85f);
						if (!w.Stone.Far)
						{
							w.Medallion(s, hand * 1.62f, spring + 0.12f, 0.34f, front, s.Seed + 1, true);
							w.Block(W.Trim, s, hand * 1.62f - 0.3f, hand * 1.62f + 0.3f, sill + 0.12f, spring - 0.42f, front - 0.05f, front + 0.05f, 0.02f);
							w.Braid(W.Trim, s, hand * 1.62f - 0.24f, hand * 1.62f + 0.24f, (sill + spring) * 0.5f - 0.15f, Mathf.Min(0.7f, (spring - sill) * 0.45f), front + 0.05f, 2, 0.04f, true);
						}
					}
					if (r.Chance(0.86f))
					{
						w.Block(W.Trim, s, -0.42f, 0.42f, sill, sill + 0.14f, front, front + 0.44f, 0f);
						w.Saint(w.OnCliff(s, 0f, sill + 0.14f, front + 0.2f), s.Turn, Mathf.Min(2.3f, (spring + rise * 0.6f - sill) * 0.95f), s.Seed);
					}
					else
					{
						// Gone but for its feet.
						w.Stone.Stone(W.Rock, w.OnCliff(s, 0.05f, sill + 0.16f, front + 0.18f), new Vector3(0.28f, 0.22f, 0.2f), s.Turn.eulerAngles.y, s.Seed, 0.5f);
					}
					break;
				}
				case 2:
				{
					// A great knot in a frame, and two small arches beside it.
					float middle = (sill + crown) * 0.5f, large = Mathf.Min(1.02f, room * 0.42f);
					w.Medallion(s, 0f, middle, large, front, s.Seed);
					for (int hand = -1; hand <= 1; hand += 2)
					{
						float at = hand * 1.58f, half = 0.36f, foot = sill + 0.1f, over = crown - 0.75f;
						w.Field(W.Rock, s, at, foot, over, half, front - 0.02f, pointed, parts / 2, 0.6f);
						w.Arch(W.Trim, s, at, over, half, front, pointed, parts / 2 + 1, V(0f, -0.04f), V(0f, 0.12f), V(0.05f, 0.16f), V(0.12f, 0.16f), V(0.14f, 0f));
						w.Block(W.Trim, s, at - half - 0.12f, at - half, foot, over, front - 0.04f, front + 0.14f, 0.02f);
						w.Block(W.Trim, s, at + half, at + half + 0.12f, foot, over, front - 0.04f, front + 0.14f, 0.02f);
						if (!w.Stone.Far)
						{
							w.Stone.Lathe(W.Trim, w.OnCliff(s, at, foot, front + 0.1f), 8, new[] { V(0f, 0.12f), V(0.08f, 0.13f), V(0.12f, 0.07f), V(0.3f, 0.14f), V(0.55f, 0.16f), V(0.72f, 0.09f), V(0.8f, 0.11f), V(0.84f, 0.1f) });
						}
					}
					break;
				}
				default:
				{
					// A row of narrow arches on their own little shafts.
					const int Many = 4;
					float each = 4.2f / Many, half = each * 0.5f - 0.13f, over = crown - half * (1f + pointed) - 0.3f;
					for (int k = 0; k < Many; k++)
					{
						float at = -2.1f + each * (k + 0.5f);
						w.Field(W.Rock, s, at, sill, over, half, front - 0.02f, pointed, parts / 2, 0.6f);
						w.Arch(W.Trim, s, at, over, half, front, pointed, parts / 2 + 1, V(-0.02f, -0.04f), V(-0.02f, 0.1f), V(0.05f, 0.18f), V(0.13f, 0.18f), V(0.13f, 0f));
						if (!w.Stone.Far)
						{
							if (k % 3 == 0 || (s.Seed & 1) == 0)
							{
								w.Medallion(s, at, over + 0.02f, half * 0.55f, front - 0.02f, s.Seed + k, true);
							}
						}
					}
					for (int k = 0; k <= Many; k++)
					{
						float at = -2.1f + each * k;
						w.Stone.Lathe(W.Trim, w.OnCliff(s, at, sill, front + 0.08f), 6, new[] { V(0f, 0.13f), V(0.08f, 0.13f), V(0.12f, 0.08f), V(over - sill - 0.2f, 0.075f), V(over - sill, 0.14f) });
					}
					break;
				}
			}
			Cornice(s, w, to - 0.42f, front, style);
		}

		/// <summary>A band of knots and the steps over it, with a row of teeth.</summary>
		private static void Cornice(PieceSpot s, AreaWorks w, float up, float front, int style)
		{
			w.Moulding(W.Trim, s, -2.5f, 2.5f, up, front, V(0f, 0f), V(0.03f, 0.18f), V(0.08f, 0.22f), V(0.2f, 0.22f), V(0.26f, 0.34f), V(0.32f, 0.44f), V(0.42f, 0.46f), V(0.42f, 0f));
			if (w.Stone.Far)
			{
				return;
			}
			int teeth = style == 1 ? 6 : 8;
			for (int k = 0; k < teeth; k++)
			{
				float at = -2.5f + (k + 0.5f) * 5f / teeth;
				w.Block(W.Trim, s, at - 0.11f, at + 0.11f, up + 0.08f, up + 0.21f, front + 0.15f, front + 0.33f, 0f);
			}
		}

		/// <summary>What is over that: medallions, windows with nothing behind them, or a frieze of figures, by its tier.</summary>
		private static void Over(PieceSpot s, AreaWorks w, DungeonRandom r, float from, float to, float front, int tier, int kind)
		{
			float high = to - from, middle = from + (high - 0.4f) * 0.5f;
			Shaft(s, w, from, to - 0.3f, front, tier % 3);
			if (high > 3f)
			{
				w.Braid(W.Trim, s, -2.05f, 2.05f, from + 0.36f, 0.46f, front, 2, 0.05f, true);
				w.Moulding(W.Trim, s, -2.1f, 2.1f, from + 0.66f, front, V(0f, 0f), V(0.02f, 0.1f), V(0.1f, 0.12f), V(0.12f, 0f));
				middle += 0.35f;
			}
			float room = Mathf.Min(high - 1.3f, 3.2f);
			switch (tier % 3)
			{
				case 0:
				{
					float wide = Mathf.Min(0.66f, room * 0.4f);
					for (int k = -1; k <= 1; k++)
					{
						w.Medallion(s, k * 1.38f, middle, wide, front, s.Seed + k + 1, true);
					}
					break;
				}
				case 1:
				{
					// Two lights and a round one over them, as a window has.
					float half = 0.72f, foot = middle - room * 0.5f, over = middle + room * 0.12f;
					int parts = w.Stone.Far ? 4 : 8;
					for (int hand = -1; hand <= 1; hand += 2)
					{
						w.Field(W.Rock, s, hand * 0.95f, foot, over, half, front - 0.03f, 0.5f, parts, 0.5f);
						w.Arch(W.Trim, s, hand * 0.95f, over, half, front, 0.5f, parts, V(0f, -0.05f), V(0f, 0.2f), V(0.1f, 0.26f), V(0.2f, 0.18f), V(0.2f, 0f));
						w.Block(W.Trim, s, hand * 0.95f - half - 0.16f, hand * 0.95f - half, foot, over, front - 0.05f, front + 0.2f, 0f);
						w.Block(W.Trim, s, hand * 0.95f + half, hand * 0.95f + half + 0.16f, foot, over, front - 0.05f, front + 0.2f, 0f);
						if (!w.Stone.Far)
						{
							w.Block(W.Trim, s, hand * 0.95f - 0.05f, hand * 0.95f + 0.05f, foot, over + half * 0.9f, front - 0.05f, front + 0.12f, 0f);
						}
					}
					break;
				}
				default:
				{
					w.Block(W.Trim, s, -2.02f, 2.02f, middle - room * 0.5f, middle - room * 0.5f + 0.12f, front - 0.05f, front + 0.32f, 0f);
					for (int k = 0; k < 4 && !w.Stone.Far; k++)
					{
						if (r.Chance(0.9f))
						{
							w.Saint(w.OnCliff(s, -1.5f + k, middle - room * 0.5f + 0.12f, front + 0.12f), s.Turn, Mathf.Min(1.7f, room * 0.78f), s.Seed + k * 5, true);
						}
					}
					break;
				}
			}
			Cornice(s, w, to - 0.42f, front, tier % 3);
		}

		/// <summary>The corner of a pier: shafts in a bundle on a foot of eight sides, from the floor to the roof.</summary>
		public static readonly AreaPiece PierShaft = new AreaPiece("Pier shaft", PiecePlace.Open, (s, w, r) =>
		{
			float high = s.High, wide = 0.42f * s.Wide;
			w.Stone.Post(W.Trim, s.At, 0.3f, wide * 2.05f, 8, 22.5f, 1f);
			w.Stone.Post(W.Trim, s.At + Vector3.up * 0.3f, 0.26f, wide * 1.8f, 8, 22.5f, 0.94f);
			w.Stone.Post(W.Trim, s.At + Vector3.up * 0.56f, 0.5f, wide * 1.55f, 8, 22.5f, 1f);
			w.Stone.Post(W.Trim, s.At + Vector3.up * 1.06f, 0.16f, wide * 1.7f, 8, 22.5f, 0.8f);
			w.Stone.Lathe(W.Trim, s.At + Vector3.up * 1.2f, w.Stone.Far ? 8 : 24, new[] { V(0f, wide), V(high - 2.1f, wide), V(high - 1.2f, wide) }, (t, a) => 0.86f + 0.2f * Mathf.Abs(Mathf.Cos(a * Mathf.PI * 6f)), 0.9f);
			for (float up = Tier - 0.4f; up < high - 1.2f; up += Tier)
			{
				w.Stone.Lathe(W.Trim, s.At + Vector3.up * up, 8, new[] { V(0f, wide), V(0.06f, wide * 1.22f), V(0.16f, wide * 1.32f), V(0.3f, wide * 1.32f), V(0.38f, wide) }, null, 0.85f, 1f, 22.5f);
			}
			w.Stone.Lathe(W.Trim, s.At + Vector3.up * (high - 1.1f), 8, new[] { V(0f, wide), V(0.1f, wide * 1.25f), V(0.18f, wide * 1.15f), V(0.6f, wide * 1.8f), V(0.7f, wide * 1.95f), V(1.15f, wide * 1.95f) }, null, 0.8f, 1f, 22.5f);
			w.Stone.Stop(s.At, 2.4f, wide * 1.8f, 8);
		}) { Stops = true };

		/// <summary>A statue on a stepped foot, as large as life and half as much again, that pours water out of a jar where there is a basin for it.</summary>
		public static readonly AreaPiece Pourer = new AreaPiece("Pourer", PiecePlace.Open, (s, w, r) =>
		{
			float foot = Mathf.Min(1.5f, s.High * 0.28f), wide = 0.62f * s.Wide;
			w.Stone.Post(W.Trim, s.At, foot * 0.22f, wide * 1.5f, 8, 22.5f);
			w.Stone.Post(W.Trim, s.At + Vector3.up * (foot * 0.22f), foot * 0.56f, wide * 1.18f, 8, 22.5f, 0.95f);
			w.Stone.Lathe(W.Trim, s.At + Vector3.up * (foot * 0.78f), 8, new[] { V(0f, wide * 1.12f), V(foot * 0.08f, wide * 1.36f), V(foot * 0.22f, wide * 1.36f), V(foot * 0.22f, 0.02f) }, null, 0.9f, 1f, 22.5f);
			w.King(s.At + Vector3.up * foot, s.Way, Mathf.Min(3.1f, s.High - foot - 0.4f), r, s.Seed, false, s.To.y > 0.5f);
			w.Stone.Stop(s.At, foot + 2f, wide * 1.3f, 8);
		}) { Stops = true, Shines = true };

		/// <summary>A stand of eight sides in three steps, and a bowl of fire on it.</summary>
		public static readonly AreaPiece FireStand = new AreaPiece("Fire stand", PiecePlace.Corner, (s, w, r) =>
		{
			float size = 0.9f + 0.2f * r.Value();
			w.Stone.Post(W.Trim, s.At, 0.16f, 0.66f * size, 8, 22.5f);
			w.Stone.Post(W.Trim, s.At + Vector3.up * 0.16f, 0.14f, 0.54f * size, 8, 22.5f, 0.95f);
			w.Stone.Lathe(W.Trim, s.At + Vector3.up * 0.3f, 8, new[] { V(0f, 0.36f * size), V(0.08f, 0.27f * size), V(0.62f, 0.23f * size), V(0.68f, 0.33f * size), V(0.78f, 0.35f * size), V(0.8f, 0.2f * size) }, null, 0.85f, 1f, 22.5f);
			w.Stone.Lathe(W.Iron, s.At + Vector3.up * 1.08f, 14, new[] { V(0f, 0.12f), V(0.04f, 0.26f * size), V(0.16f, 0.46f * size), V(0.27f, 0.54f * size), V(0.31f, 0.55f * size), V(0.29f, 0.47f * size), V(0.2f, 0.36f * size), V(0.18f, 0.02f) }, null, 0.8f);
			for (int k = 0; k < 4; k++)
			{
				w.Stone.Block(W.Iron, s.At + Quaternion.Euler(0f, 45f + 90f * k, 0f) * new Vector3(0f, 1.27f, 0.54f * size), new Vector3(0.035f, 0.11f, 0.05f), Quaternion.Euler(0f, 45f + 90f * k, 0f), 0f);
			}
			w.Lit.Colour = new Vector4(1.7f, 0.42f, 0.07f, 1f);
			for (int k = 0; k < 7; k++)
			{
				w.Lit.Ball(s.At + Round(k / 7f, k == 0 ? 0f : 0.24f * size, 1.3f), 0.12f * size, 6);
			}
			w.Flame(s.At + Vector3.up * 1.28f, 0.95f * size, Fire);
			w.Stone.Stop(s.At, 1.4f, 0.5f * size, 8);
		}) { Stops = true, Shines = true, Share = 0.4f, Apart = 11f, Light = (s, w, add) => add(s.At + Vector3.up * 1.9f, Lamplight * 1.15f, 22f) };

		/// <summary>A low kerb along a drop, with a stepped knob at each end of it: one steps over it, and sees where the way ends.</summary>
		public static readonly AreaPiece Kerb = new AreaPiece("Kerb", PiecePlace.Open, (s, w, r) =>
		{
			Quaternion turn = s.Turn;
			Vector3 right = turn * Vector3.right, up = Vector3.up, at = s.At - s.Way * 0.24f;
			if (w.Stone.Far)
			{
				w.Stone.Block(W.Trim, at + up * 0.1f, new Vector3(2.5f, 0.1f, 0.2f), turn, 0f);
			}
			else
			{
				var line = new[] { at - right * 2.5f, at + right * 2.5f };
				w.Sweep(W.Trim, line, new[] { s.Way, s.Way }, up, new[] { V(-0.24f, -0.05f), V(-0.24f, 0.1f), V(-0.18f, 0.13f), V(-0.13f, 0.22f), V(0.13f, 0.22f), V(0.18f, 0.13f), V(0.24f, 0.1f), V(0.24f, -0.35f) });
			}
			int knobs = s.Seed % 7 == 0 ? 1 : 2;
			for (int k = 0; k < knobs; k++)
			{
				Vector3 foot = at + right * (k == 0 ? -2.24f : 0f);
				w.Stone.Block(W.Trim, foot + up * 0.2f, new Vector3(0.27f, 0.2f, 0.27f), turn, 0.03f);
				w.Stone.Block(W.Trim, foot + up * 0.45f, new Vector3(0.2f, 0.06f, 0.2f), turn, 0.02f);
				w.Stone.Block(W.Trim, foot + up * 0.55f, new Vector3(0.12f, 0.05f, 0.12f), turn, 0.02f);
			}
		}) { Passes = true };

		/// <summary>A rib across a vault, from one wall or pier to the next.</summary>
		public static readonly AreaPiece Rib = new AreaPiece("Rib", PiecePlace.Span, (s, w, r) =>
		{
			Vector3 across = s.To - s.At, out_ = Vector3.Cross(across.normalized, Vector3.up);
			float half = across.magnitude * 0.5f, drop = Mathf.Min(s.High, half * 0.9f), thick = 0.34f * s.Wide;
			int parts = w.Stone.Far ? 6 : Mathf.Clamp(Mathf.RoundToInt(half * 2.2f), 8, 18);
			var line = new Vector3[parts + 1];
			var side = new Vector3[parts + 1];
			for (int i = 0; i <= parts; i++)
			{
				float a = Mathf.PI * i / parts;
				line[i] = s.At + across * 0.5f + across.normalized * (-Mathf.Cos(a) * half) - Vector3.up * (drop * (1f - Mathf.Sin(a)) + 0.1f);
				side[i] = (Vector3.up * (Mathf.Sin(a) * half) - across.normalized * (Mathf.Cos(a) * drop)).normalized;
			}
			w.Sweep(W.Trim, line, side, out_, new[] { V(0.25f, -thick), V(-0.12f, -thick), V(-0.2f, -thick * 0.62f), V(-0.2f, -thick * 0.4f), V(-0.36f, -thick * 0.22f), V(-0.36f, thick * 0.22f), V(-0.2f, thick * 0.4f), V(-0.2f, thick * 0.62f), V(-0.12f, thick), V(0.25f, thick) });
			if (!w.Stone.Far)
			{
				// Its key, and what it rests on.
				Vector3 key = s.At + across * 0.5f - Vector3.up * 0.45f;
				w.Stone.Lathe(W.Trim, key - Vector3.up * 0.32f, 10, new[] { V(0f, 0.02f), V(0.06f, 0.14f), V(0.14f, 0.12f), V(0.2f, 0.38f), V(0.42f, 0.44f), V(0.5f, 0.3f) });
				for (int end = 0; end < 2; end++)
				{
					Vector3 foot = (end == 0 ? s.At : s.To) - Vector3.up * (drop + 1f) + across.normalized * (end == 0 ? 0.42f : -0.42f);
					w.Stone.Lathe(W.Trim, foot, 8, new[] { V(0f, 0.05f), V(0.12f, 0.12f), V(0.3f, 0.2f), V(0.5f, 0.24f), V(0.62f, 0.42f), V(0.8f, 0.46f), V(0.95f, 0.46f) }, null, 0.85f, 1f, 22.5f);
				}
			}
		});

		/// <summary>A well level with the floor, with light in its water.</summary>
		public static readonly AreaPiece LightWell = new AreaPiece("Light well", PiecePlace.Open, (s, w, r) =>
		{
			float wide = 1.05f * s.Wide;
			w.Stone.Lathe(W.Trim, s.At, w.Stone.Far ? 8 : 16, new[] { V(0f, wide * 1.42f), V(0.1f, wide * 1.38f), V(0.1f, wide * 1.18f), V(0.24f, wide * 1.14f), V(0.3f, wide * 1.06f), V(0.3f, wide * 0.94f), V(0.1f, wide * 0.9f) }, null, 0.9f);
			Color own = w.Magic;
			w.Lit.Colour = AreaWorks.Of(own, 1.5f);
			for (int k = 0; k < 16; k++)
			{
				w.Lit.Three(w.Lit.Point(s.At + Vector3.up * 0.17f, Vector3.up, Vector2.zero, 1.3f), w.Lit.Point(s.At + Round((k + 1) / 16f, wide * 0.93f, 0.17f), Vector3.up, Vector2.zero, 0.7f), w.Lit.Point(s.At + Round(k / 16f, wide * 0.93f, 0.17f), Vector3.up, Vector2.zero, 0.7f));
			}
			w.Air.Colour = AreaWorks.Of(own, 0.8f, 0.35f);
			w.Air.Beam(s.At + Vector3.up * 0.2f, s.At + Vector3.up * 3.4f, wide * 0.9f, wide * 0.5f, 4);
		}) { Passes = true, Shines = true, Light = (s, w, add) => add(s.At + Vector3.up * 1.6f, w.Magic * 0.95f, 15f) };

		/// <summary>Eight clustered columns with cusped arches between them, a frieze, and a dome in ribs.</summary>
		public static readonly AreaPiece Pavilion = new AreaPiece("Pavilion", PiecePlace.Open, (s, w, r) =>
		{
			const int Sides = 8;
			float round = 5.35f * s.Wide, column = Mathf.Min(3.6f, s.High * 0.42f), chord = round * Mathf.Sin(Mathf.PI / Sides), apothem = round * Mathf.Cos(Mathf.PI / Sides);
			float turned = s.Turn.eulerAngles.y;
			Vector3 Way(float k) => Quaternion.Euler(0f, turned + 360f * k / Sides, 0f) * Vector3.forward;
			// Two steps, low enough to walk up.
			w.Stone.Lathe(W.Trim, s.At, Sides, new[] { V(0f, round + 1.05f), V(0.12f, round + 1.02f), V(0.12f, round + 0.72f), V(0.24f, round + 0.7f), V(0.24f, 1.6f), V(0.1f, 1.55f) }, null, 0.9f, 1f, 22.5f - turned);
			float top = column + 0.24f, wide = chord - 0.34f, crown = top + wide * 0.98f + 0.5f;
			for (int k = 0; k < Sides; k++)
			{
				Vector3 foot = s.At + Way(k + 0.5f) * round + Vector3.up * 0.24f;
				w.Stone.Post(W.Trim, foot, 0.32f, 0.5f, 8, 22.5f - turned, 0.94f);
				for (int c = 0; c < 4; c++)
				{
					Vector3 at = foot + Quaternion.Euler(0f, turned + 90f * c + 45f * k + 22.5f, 0f) * Vector3.forward * 0.18f;
					w.Stone.Lathe(W.Trim, at, 8, new[] { V(0.3f, 0.17f), V(0.4f, 0.17f), V(0.46f, 0.12f), V(column * 0.5f, 0.115f), V(column * 0.5f + 0.05f, 0.15f), V(column * 0.5f + 0.13f, 0.15f), V(column * 0.5f + 0.18f, 0.115f), V(column - 0.4f, 0.11f), V(column - 0.28f, 0.2f), V(column - 0.1f, 0.25f) });
				}
				w.Stone.Post(W.Trim, foot + Vector3.up * (column - 0.12f), 0.24f, 0.46f, 8, 22.5f - turned, 1.1f);
				w.Stone.Stop(foot, 2.6f, 0.42f, 8);
				// The arch on from it: five cusps, inside and outside.
				Vector3 out_ = Way(k + 1f), right = Vector3.Cross(Vector3.up, out_), middle = s.At + out_ * apothem + Vector3.up * top;
				int parts = w.Stone.Far ? 8 : 20;
				for (int face = -1; face <= 1; face += 2)
				{
					Vector3 front = out_ * face;
					Vector3 At(int i, bool over)
					{
						float a = Mathf.PI * i / parts, cusp = wide * (0.86f + 0.14f * Mathf.Abs(Mathf.Sin(a * 2.5f)));
						float x = -Mathf.Cos(a);
						return over ? middle + right * (x * chord) + Vector3.up * (crown - top) + front * 0.24f : middle + right * (x * cusp) + Vector3.up * (Mathf.Sin(a) * cusp) + front * 0.24f;
					}
					for (int i = 0; i < parts; i++)
					{
						w.Stone.Four(W.Trim, At(i, false), At(i, true), At(i + 1, true), At(i + 1, false), middle + Vector3.up - front);
						if (face > 0)
						{
							Vector3 a = At(i, false), b = At(i + 1, false);
							w.Stone.Four(W.Trim, a, b, b - front * 0.48f, a - front * 0.48f, (a + b) * 0.5f - front * 0.24f + (a - middle).normalized * 0.4f);
						}
					}
					if (face > 0 && !w.Stone.Far)
					{
						for (int hand = -1; hand <= 1; hand += 2)
						{
							w.Stone.Block(W.Trim, middle + right * (hand * chord * 0.74f) + Vector3.up * (crown - top - 0.42f) + front * 0.25f, new Vector3(0.2f, 0.2f, 0.05f), Quaternion.LookRotation(front) * Quaternion.Euler(0f, 0f, 45f), 0.03f);
						}
					}
				}
			}
			// The frieze, the cornice, a low drum, and the dome on it.
			w.Stone.Lathe(W.Trim, s.At + Vector3.up * crown, Sides, new[] { V(0f, round + 0.1f), V(0.06f, round + 0.24f), V(0.5f, round + 0.24f), V(0.58f, round + 0.42f), V(0.72f, round + 0.56f), V(0.86f, round + 0.56f), V(0.9f, round * 0.9f), V(1.1f, round * 0.88f) }, null, 0.9f, 1f, 22.5f - turned);
			for (int k = 0; k < Sides * 4 && !w.Stone.Far; k++)
			{
				int side = k / 4;
				Vector3 out_ = Way(side), right = Vector3.Cross(Vector3.up, out_);
				Vector3 at = s.At + out_ * ((round + 0.24f) * Mathf.Cos(Mathf.PI / Sides) + 0.02f) + right * ((k % 4 - 1.5f) * chord * 0.48f) + Vector3.up * (crown + 0.28f);
				w.Stone.Block(W.Trim, at, new Vector3(0.12f, 0.12f, 0.05f), Quaternion.LookRotation(out_) * Quaternion.Euler(0f, 0f, 45f), 0.03f);
			}
			float dome = Mathf.Min(round * 0.8f, s.High - crown - 1.6f);
			if (dome > 0.8f)
			{
				var profile = new Vector2[w.Stone.Far ? 5 : 9];
				for (int i = 0; i < profile.Length; i++)
				{
					float a = Mathf.PI * 0.5f * i / (profile.Length - 1);
					profile[i] = V(1.1f + Mathf.Sin(a) * dome, round * 0.88f * Mathf.Max(0.05f, Mathf.Pow(Mathf.Cos(a), 0.8f)));
				}
				w.Stone.Lathe(W.Roof, s.At + Vector3.up * crown, w.Stone.Far ? 8 : 32, profile, (t, a) => 1f + 0.03f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * Mathf.PI * 8f)), 6f), 0.9f, 1f, 22.5f - turned);
				w.Stone.Lathe(W.Trim, s.At + Vector3.up * (crown + 1.05f + dome), 8, new[] { V(0f, 0.36f), V(0.12f, 0.4f), V(0.2f, 0.18f), V(0.4f, 0.26f), V(0.55f, 0.24f), V(0.7f, 0.09f), V(1.15f, 0.01f) });
			}
			LightWell.Make(new PieceSpot(s.At + Vector3.up * 0.22f, default, s.Way, 3f, 1.15f, s.Seed, default), w, r);
		}) { Shines = true, Stops = true, Light = (s, w, add) => { add(s.At + Vector3.up * 1.9f, w.Magic * 1.05f, 17f); add(s.At + Vector3.up * 3.6f, w.Magic * 0.5f, 12f); } };
	}
}
