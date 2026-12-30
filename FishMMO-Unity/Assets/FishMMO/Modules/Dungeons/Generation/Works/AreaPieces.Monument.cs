using System.Collections.Generic;
using UnityEngine;
using W = FishMMO.Shared.Dungeons.WorkMesh;

namespace FishMMO.Shared.Dungeons
{
	// What the buildings in great areas are dressed in: blocks laid in courses, copings and battlements, flags, treads, doorways,
	// and for what grew instead of being built its bark, its planks and ropes, its cap or its crown.
	public static partial class AreaPieces
	{
		// How far the rock of a building stands out of its line on the plan at most, and the blocks in front of it.
		private const float Skin = 0.3f, Proud = 0.4f;

		private static float Hash(int a, int b, int c, int seed) => SculptNoise.Hash(a, b, c, seed);

		/// <summary>One course from one end of a bay to the other: a smooth face with a joint over and under it, and here and there a block that stands out.</summary>
		private static void Course(PieceSpot s, AreaWorks w, float from, float to, float low, float high, float front, float block, int row, float cut)
		{
			if (w.Stone.Far || to - from < 0.12f)
			{
				return;
			}
			float deep = front + (Hash(s.Wall.X, s.Wall.Z, row, 3) - 0.5f) * 0.05f, joint = deep - cut * 1.3f, tone = 0.92f + 0.08f * Hash(s.Wall.X, s.Wall.Z, row, 5);
			Vector3 On(float x, float y, float out_) => w.OnCliff(s, x, y, out_);
			Vector3 inside = On((from + to) * 0.5f, (low + high) * 0.5f, 0f);
			w.Stone.Four(W.Trim, On(from, low + cut, deep), On(to, low + cut, deep), On(to, high - cut, deep), On(from, high - cut, deep), inside, tone, tone);
			w.Stone.Four(W.Trim, On(from, low, joint), On(to, low, joint), On(to, low + cut, deep), On(from, low + cut, deep), inside + Vector3.up * 0.2f, tone * 0.8f, tone);
			w.Stone.Four(W.Trim, On(from, high - cut, deep), On(to, high - cut, deep), On(to, high, joint), On(from, high, joint), inside - Vector3.up * 0.2f, tone, tone * 0.8f);
			int count = Mathf.Max(1, Mathf.RoundToInt((to - from) / block));
			float wide = (to - from) / count, off = (row & 1) == 0 ? 0f : 0.5f;
			for (int i = 0; i < count; i++)
			{
				float a = from + (i + off) * wide, b = Mathf.Min(to, a + wide * (0.8f + 0.2f * Hash(i, row, 1, s.Seed)));
				if (Hash(i, row, 2, s.Seed) > 0.24f || b - a < 0.4f)
				{
					continue;
				}
				float proud = 0.05f + 0.07f * Hash(i, row, 4, s.Seed);
				w.Stone.Boss(W.Trim, On((a + b) * 0.5f, (low + high) * 0.5f, deep - 0.03f), s.Right * ((b - a) * 0.5f), Vector3.up * ((high - low) * 0.5f - 0.015f), s.Way * (proud + 0.03f), cut, 0.88f + 0.12f * Hash(i, row, 3, s.Seed));
			}
		}

		/// <summary>
		/// A wall of a building, one cell wide and as high as it goes, storey by storey. Its other end says where it stands out into
		/// the open to its left and right, 1 when it ends at an edge over it and 2 when it is indoors.
		/// </summary>
		public static readonly AreaPiece Ashlar = new AreaPiece("Ashlar", PiecePlace.Wall, (s, w, r) =>
		{
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier), top = floor + s.High;
			// The corner is filled by both of its walls.
			float from = -2.5f - (s.To.x > 0.5f ? Proud : 0f), to = 2.5f + (s.To.y > 0.5f ? Proud : 0f);
			bool inside = s.To.z > 1.5f, edge = Mathf.RoundToInt(s.To.z) % 2 == 1;
			int storeys = Mathf.Max(1, Mathf.RoundToInt(top / Tier));
			// One face behind all of its courses, or, from afar, in place of them: the rock there is not the building's, and would show in every joint.
			float behind = w.Stone.Far ? Proud - 0.05f : Skin + 0.02f, tone = w.Stone.Far ? 1f : 0.62f;
			w.Stone.Four(W.Rock, w.OnCliff(s, from, floor, behind), w.OnCliff(s, to, floor, behind), w.OnCliff(s, to, top, behind), w.OnCliff(s, from, top, behind), w.OnCliff(s, (from + to) * 0.5f, (floor + top) * 0.5f, 0f), 0.86f * tone, 0.96f * tone);
			for (int hand = 0; hand < 2; hand++)
			{
				// Its two ends, where no other wall goes on from it.
				float x = hand == 0 ? from : to;
				w.Stone.Four(W.Rock, w.OnCliff(s, x, floor, -0.4f), w.OnCliff(s, x, floor, behind), w.OnCliff(s, x, top, behind), w.OnCliff(s, x, top, -0.4f), w.OnCliff(s, (from + to) * 0.5f, (floor + top) * 0.5f, 0f), 0.86f * tone, 0.96f * tone);
			}
			for (int i = 0; i < storeys; i++)
			{
				float low = Mathf.Max(floor, i * Tier), high = Mathf.Min(top, (i + 1) * Tier);
				if (high - low < 0.6f)
				{
					continue;
				}
				switch (inside ? MonumentKind.None : w.Building)
				{
					case MonumentKind.Pyramid: Terrace(s, w, from, to, low, high, i == 0, i == storeys - 1 && edge, i); break;
					case MonumentKind.Temple: Pilasters(s, w, from, to, low, high, i == 0, i == storeys - 1, i); break;
					case MonumentKind.Castle:
					case MonumentKind.Tower: Rampart(s, w, r, from, to, low, high, i == 0 && s.Walked, i, storeys); break;
					default: Room(s, w, from, to, low, high, i == 0 && s.Walked, i == storeys - 1, i); break;
				}
			}
			if (s.To.y < -0.5f)
			{
				Corner(s, w, floor, Mathf.Min(top, floor + Mathf.RoundToInt(-s.To.y) * 5f));
			}
		}) { Shines = true };

		/// <summary>The pier in a corner where two walls meet: long and short blocks by turns. It covers the rock, which is never quite square there.</summary>
		private static void Corner(PieceSpot s, AreaWorks w, float low, float high)
		{
			const float Out = Proud + 0.36f, Tall = 0.95f;
			Quaternion turn = Quaternion.LookRotation(s.Way, Vector3.up);
			int count = w.Stone.Far ? 1 : Mathf.Max(1, Mathf.RoundToInt((high - low) / Tall));
			float each = (high - low) / count;
			for (int i = 0; i < count; i++)
			{
				float wide = Out + ((i & 1) == 0 ? 0.12f : 0f), deep = Out + ((i & 1) == 0 ? 0f : 0.12f);
				w.Stone.Block(W.Trim, w.OnCliff(s, 2.5f - wide * 0.5f, low + (i + 0.5f) * each, deep * 0.5f), new Vector3(wide * 0.5f, each * 0.5f - 0.008f, deep * 0.5f), turn, 0.035f, 0.9f);
			}
		}

		// A foot that leans back, over it a frame with a carved field, and a cornice where the next terrace begins.
		private static void Terrace(PieceSpot s, AreaWorks w, float from, float to, float low, float high, bool first, bool last, int row)
		{
			if (first)
			{
				w.Moulding(W.Trim, s, from, to, low, 0f, V(0f, 0.95f), V(0.5f, 0.9f), V(0.5f, 0.74f), V(0.62f, 0.7f), V(0.62f, 0f));
				low += 0.62f;
			}
			if (!last)
			{
				int rows = Mathf.Max(1, Mathf.RoundToInt((high - low) / 1.1f));
				for (int i = 0; i < rows; i++)
				{
					float lean = 0.2f * (1f - (i + 0.5f) / rows);
					Course(s, w, from, to, Mathf.Lerp(low, high, (float)i / rows), Mathf.Lerp(low, high, (i + 1f) / rows), Proud + (first ? lean : 0f), 1.7f, row * 7 + i, 0.055f);
				}
				return;
			}
			float crown = high - 0.72f, band = Mathf.Min(1.9f, (crown - low) * 0.55f), sill = crown - band;
			int courses = Mathf.Max(1, Mathf.RoundToInt((sill - low) / 1.05f));
			for (int i = 0; i < courses; i++)
			{
				Course(s, w, from, to, Mathf.Lerp(low, sill, (float)i / courses), Mathf.Lerp(low, sill, (i + 1f) / courses), Proud, 1.7f, row * 7 + i, 0.055f);
			}
			// The field in its frame.
			w.Moulding(W.Trim, s, from, to, sill, 0f, V(0f, 0.3f), V(0f, 0.62f), V(0.2f, 0.62f), V(0.26f, 0.5f), V(0.26f, 0.3f));
			w.Moulding(W.Trim, s, from, to, crown, 0f, V(0f, 0.3f), V(0f, 0.6f), V(0.16f, 0.66f), V(0.16f, 0.86f), V(0.5f, 0.98f), V(0.66f, 0.98f), V(0.72f, 0.9f), V(0.72f, 0f));
			for (int hand = -1; hand <= 1; hand += 2)
			{
				w.Upright(W.Trim, s, hand * 2.5f, sill + 0.2f, crown + 0.05f, 0f, hand < 0 ? new[] { V(0f, 0.6f), V(0.22f, 0.6f), V(0.28f, 0.48f), V(0.28f, 0.28f) } : new[] { V(-0.28f, 0.28f), V(-0.28f, 0.48f), V(-0.22f, 0.6f), V(0f, 0.6f) });
			}
			float middle = (sill + 0.2f + crown) * 0.5f, tall = crown - sill - 0.26f;
			int motif = (s.Wall.X + s.Wall.Z + s.Seed % 8) % 3;
			if (w.Stone.Far)
			{
				return;
			}
			if (motif == 0)
			{
				w.Medallion(s, 0f, middle, tall * 0.46f, 0.32f, s.Seed, true);
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				// Steps that wind into themselves, on both sides of the middle or meeting in it.
				float x = hand * (motif == 0 ? 1.5f : 1.05f), u = tall * 0.105f;
				float turn = motif == 2 ? -hand : hand;
				for (int k = 0; k < 4; k++)
				{
					w.Block(W.Trim, s, x - turn * (3.6f - k) * u - u * 0.5f, x - turn * (3.6f - k) * u + u * 0.5f, middle - tall * 0.44f, middle - tall * 0.44f + (k + 1) * u * 1.9f, 0.28f, 0.44f, 0f);
				}
				w.Block(W.Trim, s, x + turn * u * 0.4f - u * 0.5f, x + turn * u * 0.4f + u * 0.5f, middle - tall * 0.3f, middle + tall * 0.4f, 0.28f, 0.46f, 0f);
				w.Block(W.Trim, s, x + turn * u * 1.7f - u * 1.8f, x + turn * u * 1.7f + u * 1.8f, middle + tall * 0.3f, middle + tall * 0.4f, 0.28f, 0.46f, 0f);
				w.Block(W.Trim, s, x + turn * u * 3f - u * 0.5f, x + turn * u * 3f + u * 0.5f, middle - tall * 0.1f, middle + tall * 0.3f, 0.28f, 0.46f, 0f);
				w.Block(W.Trim, s, x + turn * u * 2.2f - u * 0.6f, x + turn * u * 2.2f + u * 0.6f, middle - tall * 0.1f, middle, 0.28f, 0.46f, 0f);
			}
		}

		// Flat columns at every joint, smooth blocks between them, and three bands with a cornice over all.
		private static void Pilasters(PieceSpot s, AreaWorks w, float from, float to, float low, float high, bool first, bool last, int row)
		{
			if (first)
			{
				w.Moulding(W.Trim, s, from, to, low, 0f, V(0f, 0.86f), V(0.34f, 0.86f), V(0.38f, 0.8f), V(0.38f, 0.7f), V(0.56f, 0.7f), V(0.66f, 0.6f), V(0.7f, 0.5f), V(0.7f, 0f));
				low += 0.7f;
			}
			float crown = last ? high - 1.3f : high;
			int rows = Mathf.Max(1, Mathf.RoundToInt((crown - low) / 1.25f));
			for (int i = 0; i < rows; i++)
			{
				Course(s, w, -2.02f, 2.02f, Mathf.Lerp(low, crown, (float)i / rows), Mathf.Lerp(low, crown, (i + 1f) / rows), Proud - 0.04f, 2f, row * 5 + i, 0.03f);
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				float reach = (hand < 0 ? s.To.x : s.To.y) > 0.5f ? Proud + 0.2f : 0f;
				Vector2[] flutes = w.Stone.Far
					? new[] { V(-reach, 0.6f), V(0.42f, 0.6f), V(0.42f, 0.3f) }
					: new[] { V(-reach, 0.6f), V(0.04f, 0.6f), V(0.07f, 0.54f), V(0.12f, 0.54f), V(0.15f, 0.6f), V(0.19f, 0.6f), V(0.22f, 0.54f), V(0.27f, 0.54f), V(0.3f, 0.6f), V(0.42f, 0.6f), V(0.46f, 0.52f), V(0.46f, 0.3f) };
				if (hand > 0)
				{
					System.Array.Reverse(flutes);
					for (int i = 0; i < flutes.Length; i++)
					{
						flutes[i].x = -flutes[i].x;
					}
				}
				w.Upright(W.Trim, s, hand * 2.5f, low, crown, 0f, flutes);
				if (last)
				{
					float a = hand < 0 ? -2.5f - reach : 2.5f - 0.54f, b = hand < 0 ? -2.5f + 0.54f : 2.5f + reach;
					w.Moulding(W.Trim, s, a, b, crown - 0.5f, 0f, V(0f, 0.5f), V(0f, 0.66f), V(0.06f, 0.7f), V(0.12f, 0.64f), V(0.3f, 0.78f), V(0.5f, 0.84f), V(0.5f, 0.4f));
				}
			}
			if (last)
			{
				w.Moulding(W.Trim, s, from, to, crown, 0f, V(0f, 0.3f), V(0f, 0.58f), V(0.16f, 0.58f), V(0.16f, 0.63f), V(0.32f, 0.63f), V(0.36f, 0.7f), V(0.42f, 0.7f), V(0.42f, 0.52f), V(0.84f, 0.52f), V(0.84f, 0.74f), V(0.92f, 0.78f), V(0.92f, 1.05f), V(1.1f, 1.08f), V(1.22f, 1.2f), V(1.3f, 1.2f), V(1.3f, 0f));
				for (int k = 0; k < 4 && !w.Stone.Far; k++)
				{
					// The frieze: three slots and a boss, in turns.
					float x = -1.9f + k * 1.26f;
					for (int j = -1; j <= 1; j++)
					{
						w.Block(W.Trim, s, x + j * 0.15f - 0.055f, x + j * 0.15f + 0.055f, crown + 0.45f, crown + 0.83f, 0.5f, 0.58f, 0f);
					}
					w.Block(W.Trim, s, x + 0.63f - 0.17f, x + 0.63f + 0.17f, crown + 0.5f, crown + 0.79f, 0.48f, 0.59f, 0.05f);
				}
			}
		}

		// Rough courses on a foot that leans, large blocks at the corners, a string course every other storey, slits with light in them.
		private static void Rampart(PieceSpot s, AreaWorks w, DungeonRandom r, float from, float to, float low, float high, bool first, int row, int storeys)
		{
			if (first)
			{
				w.Moulding(W.Trim, s, from, to, low, 0f, V(0f, 1.05f), V(0.95f, 0.72f), V(1.05f, 0.72f), V(1.15f, 0.6f), V(1.15f, 0f));
				low += 1.15f;
			}
			bool band = (row & 1) == 1 && row < storeys - 1;
			// Under the battlements the wall steps out on brackets.
			bool parapet = row > 0 && row == storeys - 1 && Mathf.RoundToInt(s.To.z) % 2 == 1;
			float crown = band ? high - 0.36f : parapet ? high - 0.42f : high;
			bool window = !s.Walked && row > 0 && Hash(s.Wall.X, s.Wall.Z, row, 7) < 0.26f && high - low > 4f;
			float slit = low + 1.3f, slitTop = slit + 2f;
			int rows = Mathf.Max(1, Mathf.RoundToInt((crown - low) / 0.83f));
			for (int i = 0; i < rows; i++)
			{
				float a = Mathf.Lerp(low, crown, (float)i / rows), b = Mathf.Lerp(low, crown, (i + 1f) / rows);
				float left = from, right = to;
				for (int hand = -1; hand <= 1; hand += 2)
				{
					if ((hand < 0 ? s.To.x : s.To.y) < 0.5f)
					{
						continue;
					}
					float wide = ((i + row * rows + s.Wall.Side) & 1) == 0 ? 1.25f : 0.75f, end = hand < 0 ? from - 0.06f : to + 0.06f;
					w.Stone.Boss(W.Trim, w.OnCliff(s, end - hand * wide * 0.5f, (a + b) * 0.5f, Skin), s.Right * (wide * 0.5f - 0.01f), Vector3.up * ((b - a) * 0.5f - 0.01f), s.Way * (Proud + 0.08f - Skin), 0.05f);
					if (hand < 0)
					{
						left = from + wide - 0.06f;
					}
					else
					{
						right = to - wide + 0.06f;
					}
				}
				if (window && b > slit - 0.1f && a < slitTop + 0.5f)
				{
					Course(s, w, left, -0.62f, a, b, Proud, 1.25f, row * 9 + i, 0.045f);
					Course(s, w, 0.62f, right, a, b, Proud, 1.25f, row * 9 + i + 1, 0.045f);
				}
				else
				{
					Course(s, w, left, right, a, b, Proud, 1.25f, row * 9 + i, 0.045f);
				}
			}
			if (window)
			{
				float spring = slitTop - 0.35f;
				w.Lit.Colour = new Vector4(1.5f, 0.72f, 0.24f, 1f);
				Vector3 behind = w.OnCliff(s, 0f, slit + 1f, 0f);
				w.Lit.Four(w.OnCliff(s, -0.32f, slit, Skin + 0.05f), w.OnCliff(s, 0.32f, slit, Skin + 0.05f), w.OnCliff(s, 0.32f, spring + 0.3f, Skin + 0.05f), w.OnCliff(s, -0.32f, spring + 0.3f, Skin + 0.05f), behind, 0.55f, 1f);
				w.Arch(W.Trim, s, 0f, spring, 0.34f, 0f, 0.8f, w.Stone.Far ? 4 : 8, V(0f, 0.3f), V(0f, 0.52f), V(0.07f, 0.58f), V(0.24f, 0.58f), V(0.3f, 0.46f), V(0.3f, 0.3f));
				for (int hand = -1; hand <= 1; hand += 2)
				{
					w.Upright(W.Trim, s, hand * 0.34f, slit - 0.05f, spring, 0f, hand > 0 ? new[] { V(0f, 0.3f), V(0f, 0.52f), V(0.07f, 0.58f), V(0.24f, 0.58f), V(0.3f, 0.46f), V(0.3f, 0.3f) } : new[] { V(-0.3f, 0.3f), V(-0.3f, 0.46f), V(-0.24f, 0.58f), V(-0.07f, 0.58f), V(0f, 0.52f), V(0f, 0.3f) });
				}
				w.Moulding(W.Trim, s, -0.8f, 0.8f, slit - 0.24f, 0f, V(0f, 0.3f), V(0.06f, 0.56f), V(0.1f, 0.7f), V(0.2f, 0.7f), V(0.24f, 0.3f));
				if (!w.Stone.Far)
				{
					w.Block(W.Iron, s, -0.025f, 0.025f, slit, spring + 0.35f, Skin + 0.06f, Skin + 0.11f, 0f);
					w.Block(W.Iron, s, -0.32f, 0.32f, slit + 0.8f, slit + 0.85f, Skin + 0.06f, Skin + 0.11f, 0f);
				}
			}
			if (band)
			{
				w.Moulding(W.Trim, s, from - 0.02f, to + 0.02f, crown, 0f, V(0f, 0.3f), V(0f, 0.5f), V(0.1f, 0.74f), V(0.22f, 0.74f), V(0.36f, 0.4f), V(0.36f, 0.3f));
			}
			if (parapet)
			{
				const float Out = 1.18f;
				w.Moulding(W.Trim, s, s.To.x > 0.5f ? -2.5f - Out : from, s.To.y > 0.5f ? 2.5f + Out : to, crown, 0f, V(0f, 0.3f), V(0f, Out - 0.12f), V(0.08f, Out), V(0.3f, Out), V(0.42f, Out - 0.16f), V(0.42f, 0f));
				for (int k = 0; k < 4; k++)
				{
					float x = -1.875f + 1.25f * k;
					w.Block(W.Trim, s, x - 0.19f, x + 0.19f, crown - 0.42f, crown + 0.02f, 0.25f, Out - 0.16f, w.Stone.Far ? 0f : 0.05f);
					if (!w.Stone.Far)
					{
						w.Block(W.Trim, s, x - 0.17f, x + 0.17f, crown - 0.86f, crown - 0.42f, 0.25f, Out - 0.44f, 0.05f);
					}
				}
			}
		}

		// Indoors: a skirting, calm courses, and a cornice under the ceiling.
		private static void Room(PieceSpot s, AreaWorks w, float from, float to, float low, float high, bool first, bool last, int row)
		{
			if (first)
			{
				w.Moulding(W.Trim, s, from, to, low, 0f, V(0f, 0.6f), V(0.36f, 0.6f), V(0.42f, 0.52f), V(0.5f, 0.48f), V(0.5f, 0.3f));
				low += 0.5f;
			}
			float crown = last ? high - 0.55f : high;
			int rows = Mathf.Max(1, Mathf.RoundToInt((crown - low) / 1f));
			for (int i = 0; i < rows; i++)
			{
				Course(s, w, from, to, Mathf.Lerp(low, crown, (float)i / rows), Mathf.Lerp(low, crown, (i + 1f) / rows), Proud - 0.03f, 1.6f, row * 7 + i, 0.035f);
			}
			if (last)
			{
				w.Moulding(W.Trim, s, from, to, crown, 0f, V(0f, 0.3f), V(0f, 0.46f), V(0.08f, 0.52f), V(0.18f, 0.5f), V(0.36f, 0.72f), V(0.4f, 0.8f), V(0.55f, 0.8f));
			}
		}

		/// <summary>The edge of a terrace: broad slabs that stand out over the wall below.</summary>
		public static readonly AreaPiece Coping = new AreaPiece("Coping", PiecePlace.Open, (s, w, r) =>
		{
			Quaternion turn = s.Turn;
			Vector3 right = turn * Vector3.right;
			var profile = w.Stone.Far
				? new[] { V(-0.85f, -0.02f), V(-0.85f, 0.12f), V(0.3f, 0.12f), V(0.3f, -0.3f), V(0.06f, -0.3f) }
				: new[] { V(-0.85f, -0.02f), V(-0.85f, 0.1f), V(-0.81f, 0.13f), V(0.24f, 0.13f), V(0.3f, 0.08f), V(0.3f, -0.18f), V(0.24f, -0.24f), V(0.14f, -0.26f), V(0.14f, -0.36f), V(0f, -0.36f) };
			int slabs = w.Stone.Far ? 1 : 3;
			float from = -2.5f, whole = 5f;
			for (int i = 0; i < slabs; i++)
			{
				float to = i == slabs - 1 ? 2.5f : -2.5f + whole * ((i + 1f) / slabs + (Hash(i, 4, 4, s.Seed) - 0.5f) * 0.08f);
				float up = slabs == 1 ? 0f : (Hash(i, 5, 5, s.Seed) - 0.5f) * 0.025f, gap = slabs == 1 ? 0f : 0.012f;
				w.Sweep(W.Trim, new[] { s.At + right * (from + gap) + Vector3.up * up, s.At + right * (to - gap) + Vector3.up * up }, new[] { s.Way, s.Way }, Vector3.up, profile);
				from = to;
			}
		}) { Passes = true };

		/// <summary>A parapet with merlons on brackets.</summary>
		public static readonly AreaPiece Battlement = new AreaPiece("Battlement", PiecePlace.Open, (s, w, r) =>
		{
			Quaternion turn = s.Turn;
			Vector3 right = turn * Vector3.right, up = Vector3.up;
			void Block(int list, float x, float y, float z, float hx, float hy, float hz, float cut) => w.Stone.Block(list, s.At + right * x + up * y + s.Way * z, new Vector3(hx, hy, hz), turn, cut);
			// The wall itself, its foot over the brackets.
			Block(W.Trim, 0f, 0.3f, 0.12f, 2.5f, 0.55f, 0.24f, 0f);
			w.Sweep(W.Trim, new[] { s.At - right * 2.5f, s.At + right * 2.5f }, new[] { s.Way, s.Way }, up, new[] { V(-0.18f, 0.84f), V(-0.18f, 0.94f), V(0.42f, 0.94f), V(0.46f, 0.88f), V(0.46f, 0.8f), V(0.36f, 0.76f) });
			for (int k = 0; k < 2; k++)
			{
				float x = -1.25f + 2.5f * k;
				Block(W.Trim, x, 1.32f, 0.12f, 0.68f, 0.4f, 0.24f, 0.05f);
				Block(W.Trim, x, 1.77f, 0.12f, 0.76f, 0.06f, 0.33f, 0.03f);
				if (!w.Stone.Far)
				{
					w.Stone.Four(W.Trim, s.At + right * (x - 0.76f) + up * 1.83f + s.Way * -0.21f, s.At + right * (x + 0.76f) + up * 1.83f + s.Way * -0.21f, s.At + right * (x + 0.6f) + up * 1.98f + s.Way * 0.12f, s.At + right * (x - 0.6f) + up * 1.98f + s.Way * 0.12f, s.At + right * x + up * 1.5f);
					w.Stone.Four(W.Trim, s.At + right * (x - 0.76f) + up * 1.83f + s.Way * 0.45f, s.At + right * (x + 0.76f) + up * 1.83f + s.Way * 0.45f, s.At + right * (x + 0.6f) + up * 1.98f + s.Way * 0.12f, s.At + right * (x - 0.6f) + up * 1.98f + s.Way * 0.12f, s.At + right * x + up * 1.5f);
				}
			}
			for (int k = 0; k < 3; k++)
			{
				float x = -1.67f + 1.67f * k;
				Block(W.Trim, x, -0.42f, 0.18f, 0.2f, 0.18f, 0.2f, 0.03f);
				if (!w.Stone.Far)
				{
					Block(W.Trim, x, -0.74f, 0.08f, 0.17f, 0.15f, 0.14f, 0.03f);
				}
			}
			w.Stone.Stop(s.At + up * 0.45f + s.Way * 0.12f, new Vector3(2.5f, 0.47f, 0.24f), turn.eulerAngles.y, true);
			for (int k = 0; k < 2; k++)
			{
				w.Stone.Stop(s.At + right * (-1.25f + 2.5f * k) + up * 1.35f + s.Way * 0.12f, new Vector3(0.68f, 0.45f, 0.24f), turn.eulerAngles.y, true);
			}
		}) { Stops = true };

		/// <summary>Flags on a floor. Its size says which part of a pattern two cells wide it is; 0 is laid at random.</summary>
		public static readonly AreaPiece Flags = new AreaPiece("Flags", PiecePlace.Walk, (s, w, r) =>
		{
			Vector3 bed = s.At + Vector3.up * (w.Stone.Far ? 0.03f : 0.012f);
			w.Stone.Four(W.Rock, bed + new Vector3(-2.5f, 0f, -2.5f), bed + new Vector3(2.5f, 0f, -2.5f), bed + new Vector3(2.5f, 0f, 2.5f), bed + new Vector3(-2.5f, 0f, 2.5f), bed + Vector3.down, w.Stone.Far ? 0.9f : 0.55f, w.Stone.Far ? 0.9f : 0.55f);
			if (w.Stone.Far)
			{
				return;
			}
			void Flag(float x0, float x1, float z0, float z1, float high = 0.035f)
			{
				float own = high + 0.012f * (Hash(Mathf.RoundToInt(x0 * 8f), Mathf.RoundToInt(z0 * 8f), 3, s.Seed) - 0.5f);
				w.Stone.Boss(W.Trim, s.At + new Vector3((x0 + x1) * 0.5f, -0.02f, (z0 + z1) * 0.5f), Vector3.right * ((x1 - x0) * 0.5f - 0.02f), Vector3.forward * ((z1 - z0) * 0.5f - 0.02f), Vector3.up * (own + 0.02f), 0.035f, 0.86f + 0.14f * Hash(Mathf.RoundToInt(x0 * 8f), Mathf.RoundToInt(z0 * 8f), 4, s.Seed));
			}
			int part = Mathf.RoundToInt(s.Wide);
			if (part == 0)
			{
				float z = -2.5f;
				for (int i = 0; i < 4; i++)
				{
					float to = i == 3 ? 2.5f : z + 1.25f + (Hash(i, 1, 1, s.Seed) - 0.5f) * 0.3f, x = -2.5f;
					int count = 2 + (int)(Hash(i, 2, 1, s.Seed) * 1.99f);
					for (int k = 0; k <= count; k++)
					{
						float end = k == count ? 2.5f : -2.5f + 5f * (k + 1f + (Hash(k, i, 5, s.Seed) - 0.5f) * 0.4f) / (count + 1f);
						Flag(x, end, z, to);
						x = end;
					}
					z = to;
				}
				return;
			}
			// A quarter of a large figure: bands along the outer edges, and its middle in the corner the four cells share.
			float sx = ((part - 1) & 1) == 0 ? 1f : -1f, sz = ((part - 1) & 2) == 0 ? 1f : -1f;
			void Turned(float a0, float a1, float b0, float b1, float high = 0.035f)
			{
				float x0 = 2.5f * sx - sx * a0, x1 = 2.5f * sx - sx * a1, z0 = 2.5f * sz - sz * b0, z1 = 2.5f * sz - sz * b1;
				Flag(Mathf.Min(x0, x1), Mathf.Max(x0, x1), Mathf.Min(z0, z1), Mathf.Max(z0, z1), high);
			}
			Turned(4.4f, 5f, 0f, 2.2f);
			Turned(4.4f, 5f, 2.2f, 5f);
			Turned(0f, 2.2f, 4.4f, 5f);
			Turned(2.2f, 4.4f, 4.4f, 5f);
			switch (s.Seed % 8 % 3)
			{
				case 0:
					Turned(0f, 1.3f, 0f, 1.3f, 0.05f);
					Turned(1.3f, 2.85f, 0f, 1.3f);
					Turned(2.85f, 4.4f, 0f, 1.3f);
					Turned(0f, 1.3f, 1.3f, 2.85f);
					Turned(0f, 1.3f, 2.85f, 4.4f);
					Turned(1.3f, 4.4f, 1.3f, 2.85f);
					Turned(1.3f, 2.85f, 2.85f, 4.4f);
					Turned(2.85f, 4.4f, 2.85f, 4.4f);
					break;
				case 1:
					for (int i = 0; i < 4; i++)
					{
						for (int k = 0; k < 2; k++)
						{
							Turned(k * 2.2f, k * 2.2f + 2.2f, i * 1.1f, i * 1.1f + 1.1f);
						}
					}
					break;
				default:
					Turned(0f, 2.2f, 0f, 2.2f, 0.05f);
					Turned(2.2f, 4.4f, 0f, 1.1f);
					Turned(2.2f, 4.4f, 1.1f, 2.2f);
					Turned(0f, 1.1f, 2.2f, 4.4f);
					Turned(1.1f, 2.2f, 2.2f, 4.4f);
					Turned(2.2f, 4.4f, 2.2f, 4.4f);
					break;
			}
		});

		/// <summary>The steps of a flight, one cell of it, with a cheek on each side that is open.</summary>
		public static readonly AreaPiece Treads = new AreaPiece("Treads", PiecePlace.Walk, (s, w, r) =>
		{
			Vector3 right = s.Right, up = Vector3.up;
			bool grown = w.Building == MonumentKind.Mushrooms || w.Building == MonumentKind.Trees;
			int list = grown ? W.Wood : W.Trim, steps = Mathf.RoundToInt(s.High / 0.157f);
			float rise = s.High / steps, run = 5f / steps, left = -2.5f, side = 2.5f;
			if (w.Stone.Far)
			{
				steps = 0;
			}
			for (int i = 0; i < steps; i++)
			{
				Vector3 at = s.At + s.Way * (-2.5f + run * i) + up * (rise * i);
				Vector3 a = at + right * left, b = at + right * side, lift = up * (rise - 0.035f), nose = up * rise - s.Way * 0.03f;
				Vector3 inside = at + s.Way - up;
				w.Stone.Four(list, a - up * 0.03f, b - up * 0.03f, b + lift, a + lift, inside, 0.8f, 0.92f);
				w.Stone.Four(list, a + lift - s.Way * 0.03f, b + lift - s.Way * 0.03f, b + nose, a + nose, inside);
				w.Stone.Four(list, a + nose, b + nose, b + up * rise + s.Way * run, a + up * rise + s.Way * run, inside);
			}
			if (grown)
			{
				return;
			}
			for (int hand = -1; hand <= 1; hand += 2)
			{
				if ((hand < 0 ? s.To.x : s.To.y) < 0.5f)
				{
					continue;
				}
				Vector3 line = right * (hand * 2.34f);
				w.Sweep(W.Trim, new[] { s.At + line - s.Way * 2.5f, s.At + line + s.Way * 2.5f + up * s.High }, new[] { right * hand, right * hand }, up, new[] { V(-0.2f, 0f), V(-0.2f, 0.42f), V(-0.26f, 0.46f), V(-0.26f, 0.56f), V(0.26f, 0.56f), V(0.26f, 0.46f), V(0.2f, 0.42f), V(0.2f, -0.6f) });
			}
		});

		/// <summary>A frame round the way into something. Its size is 2 where there is wall over it, its other end says on which sides there is.</summary>
		public static readonly AreaPiece Doorway = new AreaPiece("Doorway", PiecePlace.Wall, (s, w, r) =>
		{
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier), top = floor + s.High;
			bool over = s.Wide > 1.5f, far = w.Stone.Far;
			// It stands out over what its wall wears.
			const float Front = 0.62f, In = -0.75f;
			float crown = Mathf.Min(top - 0.3f, floor + 8.4f), springing;
			for (int hand = -1; hand <= 1; hand += 2)
			{
				bool wall = (hand < 0 ? s.To.x : s.To.y) > 0.5f;
				float inner = hand * 1.84f, outer = hand * (wall ? 2.95f : 2.5f), a = Mathf.Min(inner, outer), b = Mathf.Max(inner, outer);
				w.Block(W.Trim, s, a - (hand < 0 ? 0.08f : 0f), b + (hand > 0 ? 0.08f : 0f), floor - 0.1f, floor + 0.55f, In - 0.06f, Front + 0.12f, 0.05f);
				w.Block(W.Trim, s, a, b, floor + 0.55f, crown + 0.1f, In, Front, 0.06f);
				if (!far)
				{
					w.Block(W.Trim, s, inner + hand * 0.22f - 0.05f, inner + hand * 0.22f + 0.05f, floor + 0.75f, crown - 0.3f, Front, Front + 0.06f, 0f);
					w.Block(W.Trim, s, inner + hand * 0.7f - 0.2f, inner + hand * 0.7f + 0.2f, floor + 0.9f, crown - 0.45f, Front, Front + 0.05f, 0.03f);
				}
				w.Stone.Stop(w.OnCliff(s, (inner + outer) * 0.5f, floor + 1.4f, (Front + In) * 0.5f), new Vector3(Mathf.Abs(outer - inner) * 0.5f, 1.4f, (Front - In) * 0.5f), s.Turn.eulerAngles.y);
			}
			switch (w.Building)
			{
				case MonumentKind.Pyramid:
					// Stones that reach farther in the higher they lie, until one slab closes the gap.
					for (int k = 0; k < 4; k++)
					{
						float low = crown - 1.7f + k * 0.42f, reach = 0.3f * (k + 1);
						for (int hand = -1; hand <= 1; hand += 2)
						{
							w.Block(W.Trim, s, Mathf.Min(hand * 1.9f, hand * (1.84f - reach)), Mathf.Max(hand * 1.9f, hand * (1.84f - reach)), low, low + 0.42f, In + 0.02f, Front - 0.02f, 0.05f);
						}
					}
					springing = crown;
					break;
				case MonumentKind.Castle:
				case MonumentKind.Tower:
					float pointed = w.Building == MonumentKind.Castle ? 0.35f : 0f, high = Mathf.Sqrt((1.84f + 2f * 1.84f * pointed) * 1.84f);
					springing = Mathf.Max(floor + 1.4f, crown - high - 0.05f);
					w.Spandrel(W.Trim, s, 0f, 1.84f, springing, springing + high + 0.05f, 1.84f, Front - 0.12f, pointed, far ? 6 : 14);
					w.Spandrel(W.Trim, s, 0f, 1.84f, springing, springing + high + 0.05f, 1.84f, In + 0.02f, pointed, far ? 6 : 14, true);
					w.Arch(W.Trim, s, 0f, springing, 1.84f, 0f, pointed, far ? 6 : 14, V(0f, In), V(0f, Front - 0.02f), V(0.08f, Front + 0.06f), V(0.2f, Front + 0.06f), V(0.24f, Front), V(0.34f, Front), V(0.4f, Front + 0.08f), V(0.5f, Front + 0.08f), V(0.5f, 0.3f));
					w.Block(W.Trim, s, -0.24f, 0.24f, springing + high - 0.2f, springing + high + 0.62f, 0.2f, Front + 0.2f, 0.05f);
					break;
				default:
					springing = crown;
					break;
			}
			if (!over || crown + 1.2f > (s.Wall.High - s.Wall.Low + 2) * Tier)
			{
				return;
			}
			// The lintel, a band of knots on it, and its cornice.
			w.Block(W.Trim, s, -3.05f, 3.05f, crown, crown + 0.75f, In, Front + 0.06f, 0.06f);
			w.Moulding(W.Trim, s, -3.25f, 3.25f, crown + 0.75f, 0f, V(0f, Front), V(0f, Front + 0.12f), V(0.12f, Front + 0.24f), V(0.2f, Front + 0.24f), V(0.26f, Front + 0.42f), V(0.4f, Front + 0.42f), V(0.4f, 0.2f));
			if (!far)
			{
				w.Braid(W.Trim, s, -2.8f, -0.55f, crown + 0.37f, 0.44f, Front + 0.06f, 2, 0.05f);
				w.Braid(W.Trim, s, 0.55f, 2.8f, crown + 0.37f, 0.44f, Front + 0.06f, 2, 0.05f);
				w.Medallion(s, 0f, crown + 0.4f, 0.42f, Front + 0.06f, s.Seed, true);
			}
		}) { Stops = true };

		/// <summary>The outside of a stem or a trunk: ribs that run up it, and roots where it comes out of the ground.</summary>
		public static readonly AreaPiece Bark = new AreaPiece("Bark", PiecePlace.Wall, (s, w, r) =>
		{
			bool tree = w.Building == MonumentKind.Trees, within = s.To.z > 1.5f;
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier), top = floor + s.High + 0.4f;
			int ribs = w.Stone.Far ? 3 : tree ? 5 : within ? 4 : 6, rings = Mathf.Max(3, Mathf.RoundToInt(s.High / (w.Stone.Far ? 5f : 1.7f)) + 1);
			float left = -2.5f - (s.To.x > 0.5f ? 0.2f : 0f), right = 2.5f + (s.To.y > 0.5f ? 0.2f : 0f);
			// Bark or flesh between the ribs as well, and not the rock of the land.
			float skin = w.Stone.Far ? Proud - 0.05f : Skin + 0.05f;
			w.Stone.Four(W.Rock, w.OnCliff(s, left, floor, skin), w.OnCliff(s, right, floor, skin), w.OnCliff(s, right, top, skin), w.OnCliff(s, left, top, skin), w.OnCliff(s, 0f, (floor + top) * 0.5f, 0f), 0.7f, 0.8f);
			// Its upper edge, where it ends at a floor or a rail.
			w.Stone.Four(W.Rock, w.OnCliff(s, left, top - 0.03f, -0.3f), w.OnCliff(s, right, top - 0.03f, -0.3f), w.OnCliff(s, right, top - 0.03f, skin), w.OnCliff(s, left, top - 0.03f, skin), w.OnCliff(s, 0f, top - 1f, 0f), 0.8f, 0.8f);
			for (int k = 0; k < ribs; k++)
			{
				float x = Mathf.Lerp(left, right, (k + 0.5f) / ribs), thick = (right - left) / ribs * (tree ? 0.68f : 0.6f) * (0.85f + 0.4f * Hash(k, 1, 1, s.Seed));
				var line = new Vector3[rings];
				var wide = new float[rings];
				for (int i = 0; i < rings; i++)
				{
					float t = (float)i / (rings - 1), up = Mathf.Lerp(floor - 0.3f, top, t), sway = tree ? Mathf.Sin(up * 0.5f + k * 2f + s.Seed) * 0.16f : 0f;
					// Bent out over its foot.
					float foot = s.Walked && !within ? Mathf.Exp(-(up - floor) * 0.8f) : 0f;
					line[i] = w.OnCliff(s, x + sway, up, Skin - thick * 0.35f + foot * (tree ? 1f : 0.45f));
					wide[i] = thick * (1f + foot * (tree ? 0.7f : 0.35f)) * (0.92f + 0.16f * Hash(i, k, 2, s.Seed));
				}
				w.Stone.Turned(tree ? W.Rock : W.Trim, line, wide, 8, tree ? (t, turn) => 0.86f + 0.28f * Hash((int)(turn * 8f), 3, k, s.Seed) : null, 0.7f, 1f, !w.Stone.Far);
			}
		});

		/// <summary>The inside of a hollow trunk: boards along it, posts before them, and a rail at every floor.</summary>
		public static readonly AreaPiece Lining = new AreaPiece("Lining", PiecePlace.Wall, (s, w, r) =>
		{
			float floor = Mathf.Max(0f, s.At.y - Mathf.Floor(s.At.y / Tier + 0.01f) * Tier), top = floor + s.High;
			float from = -2.5f - (s.To.x > 0.5f ? Proud : 0f), to = 2.5f + (s.To.y > 0.5f ? Proud : 0f), deep = Proud - 0.04f;
			w.Stone.Four(W.Wood, w.OnCliff(s, from, floor, deep), w.OnCliff(s, to, floor, deep), w.OnCliff(s, to, top, deep), w.OnCliff(s, from, top, deep), w.OnCliff(s, (from + to) * 0.5f, (floor + top) * 0.5f, 0f), 0.76f, 0.9f);
			if (w.Stone.Far)
			{
				return;
			}
			Quaternion turn = Quaternion.LookRotation(s.Way, Vector3.up);
			for (int i = 0; i < 2; i++)
			{
				w.Stone.Block(W.Trim, w.OnCliff(s, -1.25f + 2.5f * i, (floor + top) * 0.5f, Proud + 0.02f), new Vector3(0.14f + 0.04f * Hash(i, 1, 1, s.Seed), s.High * 0.5f, 0.12f), turn, 0.04f, 0.7f + 0.2f * Hash(i, 2, 1, s.Seed));
			}
			int storeys = Mathf.Max(1, Mathf.RoundToInt(top / Tier));
			for (int i = 0; i < storeys; i++)
			{
				foreach (float up in new[] { i * Tier + 0.16f, i * Tier + 3.3f })
				{
					if (up > floor + 0.1f && up < top - 0.2f)
					{
						w.Stone.Block(W.Trim, w.OnCliff(s, (from + to) * 0.5f, up, Proud + 0.03f), new Vector3((to - from) * 0.5f, 0.13f, 0.1f), turn, 0.03f, 0.9f);
					}
				}
			}
			if (s.To.y < -0.5f)
			{
				Corner(s, w, floor, Mathf.Min(top, floor + Mathf.RoundToInt(-s.To.y) * 5f));
			}
		});

		/// <summary>Planks on a deck.</summary>
		public static readonly AreaPiece Planks = new AreaPiece("Planks", PiecePlace.Walk, (s, w, r) =>
		{
			float at = -2.5f;
			if (w.Stone.Far)
			{
				// From afar one board as wide as all of them: what lies under it is the ground of the land.
				w.Stone.Four(W.Wood, s.At + new Vector3(-2.5f, 0.05f, -2.5f), s.At + new Vector3(2.5f, 0.05f, -2.5f), s.At + new Vector3(2.5f, 0.05f, 2.5f), s.At + new Vector3(-2.5f, 0.05f, 2.5f), s.At - Vector3.up, 0.9f, 0.9f);
			}
			for (int i = 0; i < 9 && !w.Stone.Far; i++)
			{
				float to = i == 8 ? 2.5f : -2.5f + 5f * (i + 1f + (Hash(i, 1, 1, s.Seed) - 0.5f) * 0.3f) / 9f, half = (to - at) * 0.5f, end = 2.5f + 0.1f * (Hash(i, 2, 1, s.Seed) - 0.5f);
				w.Stone.Boss(W.Wood, s.At + s.Right * ((at + to) * 0.5f) - Vector3.up * 0.02f, s.Right * (half - 0.012f), s.Way * end, Vector3.up * (0.06f + 0.02f * Hash(i, 3, 1, s.Seed)), 0.02f, 0.8f + 0.2f * Hash(i, 4, 1, s.Seed));
				at = to;
			}
		});

		/// <summary>Posts with two ropes between them along the edge of a deck.</summary>
		public static readonly AreaPiece Ropes = new AreaPiece("Ropes", PiecePlace.Open, (s, w, r) =>
		{
			Vector3 right = s.Right, at = s.At - s.Way * 0.22f;
			// The beam it stands on.
			w.Stone.Block(W.Wood, at - Vector3.up * 0.16f + s.Way * 0.3f, new Vector3(2.55f, 0.17f, 0.14f), s.Turn, 0.04f);
			for (int k = 0; k < 2; k++)
			{
				Vector3 foot = at + right * (-1.25f + 2.5f * k);
				w.Stone.Post(W.Wood, foot - Vector3.up * 0.2f, 1.34f + 0.1f * Hash(k, 1, 1, s.Seed), 0.1f, 7, 0f, 0.8f, 0.2f);
			}
			for (int line = 0; line < 2 && !w.Stone.Far; line++)
			{
				float high = 0.55f + line * 0.48f;
				w.Stone.Turned(W.Wood, AreaWorks.Sagging(at - right * 1.25f + Vector3.up * high, at + right * 1.25f + Vector3.up * high, 0.12f, 6), AreaWorks.Even(7, 0.035f), 5, null, 1f, 1f, false);
				for (int hand = -1; hand <= 1; hand += 2)
				{
					w.Stone.Turned(W.Wood, AreaWorks.Sagging(at + right * (hand * 1.25f) + Vector3.up * high, at + right * (hand * 2.5f) + Vector3.up * (high - 0.06f), 0.03f, 3), AreaWorks.Even(4, 0.035f), 5, null, 1f, 1f, false);
				}
			}
			w.Stone.Stop(at + Vector3.up * 0.55f, new Vector3(2.5f, 0.55f, 0.06f), s.Turn.eulerAngles.y);
		}) { Stops = true };

		/// <summary>A lantern on a crooked post.</summary>
		public static readonly AreaPiece Lantern = new AreaPiece("Lantern", PiecePlace.Corner, (s, w, r) =>
		{
			Vector3 up = Vector3.up, way = new Vector3(s.Way.x, 0f, s.Way.z).normalized, hook = s.At + up * 2.55f + way * 0.55f;
			w.Stone.Turned(W.Wood, new[] { s.At - up * 0.1f, s.At + up * 0.9f - way * 0.05f, s.At + up * 1.9f + way * 0.02f, s.At + up * 2.5f + way * 0.2f, s.At + up * 2.68f + way * 0.58f }, new[] { 0.13f, 0.1f, 0.085f, 0.07f, 0.04f }, 7);
			w.Stone.Lathe(W.Iron, hook - up * 0.34f, 6, new[] { V(0f, 0.02f), V(0.02f, 0.15f), V(0.05f, 0.15f) });
			w.Stone.Lathe(W.Iron, hook - up * 0.02f, 6, new[] { V(0f, 0.19f), V(0.03f, 0.18f), V(0.13f, 0.05f), V(0.2f, 0.02f) });
			for (int k = 0; k < 6 && !w.Stone.Far; k++)
			{
				w.Stone.Block(W.Iron, hook + Round(k / 6f, 0.14f, -0.17f), new Vector3(0.012f, 0.15f, 0.012f), 0f, 0f);
			}
			w.Lit.Colour = new Vector4(2.6f, 1.25f, 0.42f, 1f);
			w.Lit.Ball(hook - up * 0.17f, 0.1f, 8);
			w.Stone.Stop(s.At, 2.2f, 0.16f, 6);
		}) { Stops = true, Shines = true, Light = (s, w, add) => add(s.At + Vector3.up * 2.35f + new Vector3(s.Way.x, 0f, s.Way.z).normalized * 0.55f, Lamplight * 1.05f, 20f) };

		/// <summary>A round skin without ends; smooth all round and over every bend.</summary>
		private static void Hull(AreaWorks w, int list, Vector3 foot, int sides, System.Func<float, float, float> shape, params Vector2[] profile)
		{
			// The line runs out from under the skin and up over it, or outwards beneath it: either way the open side lies to the same hand.
			int rings = profile.Length;
			var at = new Vector3[rings, sides];
			for (int i = 0; i < rings; i++)
			{
				for (int k = 0; k < sides; k++)
				{
					float a = (float)k / sides;
					at[i, k] = foot + Round(a, profile[i].y * shape((float)i / (rings - 1), a), profile[i].x);
				}
			}
			var points = new int[rings, sides];
			for (int i = 0; i < rings; i++)
			{
				for (int k = 0; k < sides; k++)
				{
					Vector3 round = at[i, (k + 1) % sides] - at[i, (k + sides - 1) % sides];
					Vector3 before = i > 0 ? (at[i, k] - at[i - 1, k]).normalized : Vector3.zero, after = i + 1 < rings ? (at[i + 1, k] - at[i, k]).normalized : Vector3.zero;
					Vector3 normal = Vector3.Cross(before + after, round).normalized;
					points[i, k] = w.Stone.Point(at[i, k], normal.sqrMagnitude < 0.5f ? Vector3.up : normal, 1f);
				}
			}
			List<int> into = w.Stone.Triangles[list];
			for (int i = 0; i + 1 < rings; i++)
			{
				for (int k = 0; k < sides; k++)
				{
					int a = points[i, k], b = points[i, (k + 1) % sides], c = points[i + 1, (k + 1) % sides], d = points[i + 1, k];
					into.Add(a);
					into.Add(c);
					into.Add(b);
					into.Add(a);
					into.Add(d);
					into.Add(c);
				}
			}
		}

		/// <summary>The cap of a giant mushroom: a broad dome with warts on it, its rim turned in, and gills with a faint light under it.</summary>
		public static readonly AreaPiece MushroomCap = new AreaPiece("Cap", PiecePlace.Open, (s, w, r) =>
		{
			float wide = s.Wide * 1.18f, high = Mathf.Min(s.High, wide * 0.62f), drop = wide * 0.16f;
			int sides = w.Stone.Far ? 28 : 84, seed = s.Seed;
			// The neck between the stem and the cap.
			w.Stone.Lathe(W.Trim, s.At - Vector3.up * 1f, w.Stone.Far ? 16 : 72, new[] { V(0f, 11.5f), V(1.2f, 10f), V(2.2f, 9.6f), V(3f, 9.4f), V(4f, 9.6f), V(5f, 10f), V(5.8f, 11f), V(6.5f, 12.5f) }, (t, turn) => 1f + 0.03f * Mathf.Cos(turn * Mathf.PI * 2f * 18f));
			// What is left of the veil: a skirt round the stem that hangs in folds.
			w.Stone.Lathe(W.Roof, s.At - Vector3.up * 2.6f, w.Stone.Far ? 20 : 96, new[] { V(0f, 14.6f), V(0.16f, 15f), V(0.5f, 14.4f), V(1.3f, 12.8f), V(2.1f, 11.2f), V(2.7f, 9.6f) }, (t, turn) => 1f + (1f - t) * (0.05f * Mathf.Cos(turn * Mathf.PI * 2f * 16f + seed) + 0.03f * Mathf.Sin(turn * Mathf.PI * 2f * 5f + seed)));
			w.Stone.Lathe(W.Trim, s.At - Vector3.up * 2.6f, w.Stone.Far ? 20 : 96, new[] { V(0.02f, 14.5f), V(1.1f, 12.4f), V(1.6f, 9.6f) }, (t, turn) => 1f + (1f - t) * (0.05f * Mathf.Cos(turn * Mathf.PI * 2f * 16f + seed) + 0.03f * Mathf.Sin(turn * Mathf.PI * 2f * 5f + seed)));
			float Wave(float turn) => 1f + 0.05f * Mathf.Sin(turn * Mathf.PI * 2f * 3f + seed) + 0.03f * Mathf.Sin(turn * Mathf.PI * 2f * 7f + seed * 2f);
			Vector3 foot = s.At + Vector3.up * 3.2f;
			Hull(w, W.Roof, foot - Vector3.up * drop, sides, (t, turn) => Wave(turn),
				V(drop * 0.5f, wide * 0.9f), V(drop * 0.15f, wide * 0.955f), V(0f, wide * 0.985f), V(drop * 0.08f, wide * 0.997f), V(drop * 0.3f, wide * 1.002f), V(drop * 0.8f, wide * 0.985f), V(drop + high * 0.09f, wide * 0.962f), V(drop + high * 0.18f, wide * 0.93f), V(drop + high * 0.28f, wide * 0.882f), V(drop + high * 0.38f, wide * 0.82f), V(drop + high * 0.48f, wide * 0.75f),
				V(drop + high * 0.58f, wide * 0.67f), V(drop + high * 0.67f, wide * 0.585f), V(drop + high * 0.76f, wide * 0.49f), V(drop + high * 0.84f, wide * 0.39f), V(drop + high * 0.9f, wide * 0.29f), V(drop + high * 0.95f, wide * 0.2f), V(drop + high * 0.98f, wide * 0.12f), V(drop + high, 0.02f));
			// What one sees from under it.
			Hull(w, W.Ground, foot, sides, (t, turn) => Mathf.Lerp(1f, Wave(turn), t), V(high * 0.22f, 9f), V(high * 0.2f, wide * 0.34f), V(high * 0.16f, wide * 0.5f), V(high * 0.09f, wide * 0.66f), V(0f, wide * 0.8f), V(-drop * 0.27f, wide * 0.86f), V(-drop * 0.5f, wide * 0.9f));
			int gills = w.Stone.Far ? 72 : 120;
			for (int k = 0; k < gills; k++)
			{
				Vector3 way = Round((float)k / gills, 1f, 0f);
				float rim = Wave((float)k / gills), from = (k & 1) == 0 ? 0.36f : 0.6f;
				Vector3 a = foot + way * (wide * from) + Vector3.up * (high * 0.19f), b = foot + way * (wide * 0.8f * rim), c = foot + way * (wide * 0.9f * rim) - Vector3.up * (drop * 0.55f);
				Vector3 da = Vector3.down * (wide * (w.Stone.Far ? 0.04f : 0.075f)), db = Vector3.down * (wide * (w.Stone.Far ? 0.035f : 0.07f)), side = Vector3.Cross(way, Vector3.up) * 0.5f;
				for (int hand = -1; hand <= 1; hand += 2)
				{
					w.Stone.Four(W.Trim, a, b, b + db, a + da, b + side * -hand, 0.85f, 0.7f);
					w.Stone.Three(W.Trim, b, c, b + db, b + side * -hand, 0.8f);
				}
				if ((k & 1) == 0)
				{
					// Along the lower edge of every other one.
					w.Lit.Colour = AreaWorks.Of(w.Magic, 0.85f, 1f);
					w.Lit.Rod(new[] { a + da, b + db }, new[] { 0.07f, 0.035f }, 4);
				}
			}
			for (int k = 0; k < (w.Stone.Far ? 12 : 64); k++)
			{
				float turn = Hash(k, 1, 1, seed), out_ = 0.15f + 0.75f * Mathf.Sqrt(Hash(k, 2, 1, seed)), size = wide * (0.012f + 0.045f * Hash(k, 3, 1, seed) * Hash(k, 4, 1, seed));
				float up = high * Mathf.Sqrt(Mathf.Max(0f, 1f - out_ * out_)) * 0.97f;
				Vector3 at = foot + Round(turn, wide * out_ * Wave(turn), up), lean = (Round(turn, out_ * 0.8f, 0f) + Vector3.up).normalized;
				w.Stone.Blob(W.Trim, at, Quaternion.FromToRotation(Vector3.up, lean), 14, way => new Vector3(way.x * size, way.y * size * 0.5f, way.z * size) * (1f + 0.09f * Mathf.Sin(way.x * 3f + k) + 0.07f * Mathf.Sin(way.z * 5f + k * 2f)));
			}
		}) { Passes = true, Shines = true, Light = (s, w, add) =>
		{
			for (int k = 0; k < 3; k++)
			{
				add(s.At + Vector3.up * 1.4f + Round(k / 3f + 0.1f, s.Wide * 0.72f, 0f), w.Magic * 1.5f, 34f);
			}
		} };

		/// <summary>The crown of a giant tree: boughs that part again and again, and leaves in clouds round their ends.</summary>
		public static readonly AreaPiece TreeCrown = new AreaPiece("Crown", PiecePlace.Open, (s, w, r) =>
		{
			float wide = s.Wide * 1.15f, high = Mathf.Min(s.High, wide * 0.75f);
			int boughs = r.Range(7, 9);
			w.Stone.Lathe(W.Wood, s.At - Vector3.up * 1f, w.Stone.Far ? 14 : 72, new[] { V(0f, 11.5f), V(0.8f, 10.5f), V(1.6f, 9.6f), V(2.6f, 8.4f), V(3.6f, 7.4f), V(4.8f, 6.3f), V(6f, 5.2f), V(7f, 3.4f), V(7.4f, 0.4f) }, (t, turn) => 1f + 0.06f * Mathf.Sin(turn * Mathf.PI * 2f * 9f + t * 2f + s.Seed) + 0.035f * Mathf.Sin(turn * Mathf.PI * 2f * 23f + t * 5f));
			Color leaf = w.Design.Leaf;
			void Cloud(Vector3 at, float size, int number)
			{
				int leaves = w.Stone.Far ? 60 : 300;
				for (int k = 0; k < leaves; k++)
				{
					// Spread evenly over a ball that is flat below.
					float y = 1f - 2f * (k + 0.5f) / leaves, a = k * 2.39996f + number, ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
					var way = new Vector3(Mathf.Cos(a) * ring, y < 0f ? y * 0.45f : y * 0.8f, Mathf.Sin(a) * ring);
					Vector3 root = at + way * (size * (0.45f + 0.4f * Hash(k, number, 1, s.Seed)));
					float tone = (0.62f + 0.5f * Mathf.Clamp01(way.y + 0.4f)) * (0.8f + 0.4f * Hash(k, number, 2, s.Seed));
					w.Paint.Colour = new Vector4(leaf.r * tone, leaf.g * tone, leaf.b * tone, 0.06f);
					float length = (w.Stone.Far ? 2.5f : 1.15f) * (0.75f + 0.5f * Hash(k, number, 3, s.Seed));
					w.Paint.Leaf(root, (way + new Vector3(Hash(k, number, 4, s.Seed) - 0.5f, 0.25f, Hash(k, number, 5, s.Seed) - 0.5f)).normalized, length, length * 0.46f, 0.9f, 0.06f, w.Stone.Far ? 2 : 3);
				}
			}
			for (int k = 0; k < boughs; k++)
			{
				float turn = (k + 0.3f * r.Value()) / boughs, lift = r.Range(0.15f, 0.75f);
				Vector3 way = (Round(turn, 1f, 0f) + Vector3.up * lift).normalized, from = s.At + Vector3.up * r.Range(2f, 5f) + Round(turn, 5f, 0f);
				w.Branch(W.Wood, from, way, wide * r.Range(0.75f, 0.95f), 1.5f, r, 2, Vector3.up * 0.35f, 0.16f);
				for (int c = 0; c < 4; c++)
				{
					float out_ = wide * (0.45f + 0.17f * c) - 2f;
					Cloud(s.At + Round(turn + (Hash(k, c, 8, s.Seed) - 0.5f) * 0.1f, out_, 4f + high * (0.75f - 0.13f * c) * (0.5f + lift * 0.7f)), wide * (0.24f - 0.02f * c), k * 8 + c);
				}
			}
			Cloud(s.At + Vector3.up * (high * 0.95f), wide * 0.36f, 90);
		}) { Passes = true, Shines = true };
	}
}
