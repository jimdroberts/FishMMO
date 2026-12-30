using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What was built in a great area: pillars, streets, halls, books, kings, chains and lamps.
	public sealed partial class AreaWorks
	{
		/// <summary>The light in a window.</summary>
		private static readonly Vector4 Window = new Vector4(1.9f, 0.95f, 0.34f, 1f);

		/// <summary>A block on a cliff between two places along it, two heights and two depths.</summary>
		private void Slab(int list, in Face face, float a0, float a1, float h0, float h1, float d0, float d1, float cut = 0.04f, float low = 0.85f)
		{
			if (stone.Afar)
			{
				// Its back is in the cliff; its sides show if it stands out far enough.
				Vector3 inside = face.At((a0 + a1) * 0.5f, (h0 + h1) * 0.5f, d0 - 0.1f);
				if (Mathf.Min(Mathf.Abs(a1 - a0), h1 - h0) < 0.1f)
				{
					return;
				}
				stone.Four(list, face.At(a0, h0, d1), face.At(a1, h0, d1), face.At(a1, h1, d1), face.At(a0, h1, d1), inside, low);
				if (d1 - d0 < 0.25f)
				{
					return;
				}
				inside = face.At((a0 + a1) * 0.5f, (h0 + h1) * 0.5f, (d0 + d1) * 0.5f);
				foreach (float a in new[] { a0, a1 })
				{
					stone.Four(list, face.At(a, h0, d0), face.At(a, h0, d1), face.At(a, h1, d1), face.At(a, h1, d0), inside, low);
				}
				if (h1 - h0 < 3f)
				{
					foreach (float h in new[] { h0, h1 })
					{
						stone.Four(list, face.At(a0, h, d0), face.At(a0, h, d1), face.At(a1, h, d1), face.At(a1, h, d0), inside, low);
					}
				}
				return;
			}
			stone.Block(list, face.At((a0 + a1) * 0.5f, (h0 + h1) * 0.5f, (d0 + d1) * 0.5f), new Vector3(Mathf.Abs(a1 - a0) * 0.5f, (h1 - h0) * 0.5f, (d1 - d0) * 0.5f), face.Turn, cut, low);
		}

		/// <summary>How far a cliff stands out at most over a stretch of its height.</summary>
		private float Farthest(in Thing thing, float from, float to)
		{
			float most = 0f;
			for (float up = from + 0.3f; up < to; up += 1.3f)
			{
				for (int k = -2; k <= 2; k++)
				{
					most = Mathf.Max(most, rock.Depth(thing.Wall, k * 1.15f, up));
				}
			}
			return most;
		}

		private void Giant(in Thing thing, DungeonRandom random)
		{
			float wide = Mathf.Min(2.35f, 1.9f * thing.Wide);
			bool roof = thing.High > RoofOver(thing.At) - thing.At.y - Design.Surface - 1.5f;
			Vector3 foot = thing.At - Vector3.up * 0.8f;
			if (Design.Form != SpaceForm.Built && !Built)
			{
				// Grown out of the rock: broad at both ends.
				float top = roof ? rock.Roof(thing.At + Vector3.up * thing.High) + 0.8f - foot.y : thing.High;
				int rings = stone.Far ? 7 : Mathf.Clamp((int)(top / 1.6f), 7, 26), seed = thing.Seed;
				var profile = new Vector2[rings];
				for (int i = 0; i < rings; i++)
				{
					float t = (float)i / (rings - 1), ends = Mathf.Pow(Mathf.Abs(t * 2f - 1f), 3f);
					profile[i] = new Vector2(top * t, wide * (0.55f + (roof || t < 0.5f ? 0.75f * ends : -0.12f * ends) + 0.16f * SculptNoise.Hash(i, 8, 1, seed)));
				}
				stone.Lathe(Rock, foot, 14, profile, (t, turn) => 0.86f + 0.30f * SculptNoise.Hash((int)(turn * 14f), (int)(t * rings / 2.5f), 6, seed) + 0.06f * Mathf.Cos(turn * 44f), 0.7f);
				return;
			}
			// Built: drums on a foot, flutes all the way up, a head under the roof, or broken off.
			float high = thing.High + 0.8f, shaft = wide * 0.72f;
			float yaw = 0f;
			stone.Block(Trim, foot + Vector3.up * 1.0f, new Vector3(wide, 1.0f, wide), Quaternion.identity, 0.12f);
			stone.Block(Trim, foot + Vector3.up * 2.3f, new Vector3(wide * 0.88f, 0.3f, wide * 0.88f), Quaternion.identity, 0.1f);
			stone.Lathe(Trim, foot + Vector3.up * 2.6f, 20, new[] { new Vector2(0f, shaft * 1.18f), new Vector2(0.2f, shaft * 1.24f), new Vector2(0.45f, shaft * 1.16f), new Vector2(0.55f, shaft * 1.03f), new Vector2(0.7f, shaft) });
			float from = 3.2f, to = roof ? high - 2.6f : high, at = from;
			int number = 0;
			while (at < to - 0.05f)
			{
				float drum = Mathf.Min(to - at, 3.4f);
				if (to - at - drum < 1f)
				{
					drum = to - at;
				}
				float t0 = (at - from) / (to - from), t1 = (at + drum - from) / (to - from), w0 = shaft * (1f - 0.12f * t0), w1 = shaft * (1f - 0.12f * t1);
				bool broken = !roof && at + drum >= to - 0.06f;
				stone.Lathe(Rock, foot + Vector3.up * at, 32, new[] { new Vector2(0f, w0 * 0.985f), new Vector2(0.06f, w0), new Vector2(drum - 0.06f, w1), new Vector2(drum, broken ? w1 * 0.8f : w1 * 0.985f) }, (t, turn) => 0.955f + 0.045f * Mathf.Abs(Mathf.Cos(turn * Mathf.PI * 16f)) * 2f - 0.045f, 0.85f, 1f, yaw);
				yaw += random.Range(-1.5f, 1.5f);
				at += drum;
				// A band of carving here and there.
				if (++number % 3 == 0 && at < to - 2f)
				{
					stone.Lathe(Trim, foot + Vector3.up * (at - 0.22f), 20, new[] { new Vector2(0f, w1 * 0.98f), new Vector2(0.04f, w1 * 1.07f), new Vector2(0.4f, w1 * 1.07f), new Vector2(0.44f, w1 * 0.98f) });
				}
			}
			if (roof)
			{
				float end = shaft * 0.88f;
				stone.Lathe(Trim, foot + Vector3.up * to, 20, new[] { new Vector2(0f, end), new Vector2(0.12f, end * 1.12f), new Vector2(0.26f, end * 1.02f), new Vector2(0.9f, end * 1.25f), new Vector2(1.5f, end * 1.5f) });
				stone.Block(Trim, foot + Vector3.up * (to + 1.75f), new Vector3(wide * 0.98f, 0.27f, wide * 0.98f), Quaternion.identity, 0.08f);
				stone.Block(Trim, foot + Vector3.up * (to + 3f), new Vector3(wide * 0.8f, 1f, wide * 0.8f), Quaternion.identity, 0.08f);
				return;
			}
			for (int i = 0; i < 4; i++)
			{
				float a = random.Range(0f, 6.28f), off = shaft * random.Range(0.1f, 0.62f), half = shaft * random.Range(0.25f, 0.42f);
				stone.Stone(Rock, foot + new Vector3(Mathf.Cos(a) * off, high - half * 0.1f, Mathf.Sin(a) * off), new Vector3(half, half * random.Range(0.6f, 1.6f), half), Turn(random), thing.Seed + i, 0.35f);
			}
		}

		/// <summary>Whether what stands in this design was built although its walls are rock.</summary>
		private bool Built
		{
			get
			{
				foreach (AreaWork work in Design.Works)
				{
					if (work.Kind == WorkKind.Fronts || work.Kind == WorkKind.Arcades || work.Kind == WorkKind.Shelves || work.Kind == WorkKind.Kings)
					{
						return true;
					}
				}
				return false;
			}
		}

		// ── Streets up a cliff ────────────────────────────────────────

		private void Front(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			bool walk = thing.Wall.Walk;
			float from = walk ? 3.75f : thing.Wall.Foot ? Design.Surface - 0.6f : 0f, most = walk ? 1.9f : 3.7f, last = 0f;
			int most_ = Mathf.FloorToInt((thing.High - 1f - from) / 3.3f), levels = walk ? most_ : Mathf.Max(1, most_ - random.Range(0, Mathf.Max(0, most_ / 2)));
			// The house's own measures: every one has its windows, its cornice and its stone.
			float left = -2.5f + random.Range(0f, 0.14f), right = 2.5f - random.Range(0f, 0.14f), sill = random.Range(0.85f, 1.15f), tall = random.Range(1.25f, 1.75f), broad = random.Range(0.34f, 0.5f);
			int windows = random.Range(2, 3), wall = random.Chance(0.55f) ? Rock : Trim;
			bool round = random.Chance(0.4f), timber = random.Chance(0.3f);
			float y = from;
			int made = 0;
			for (int level = 0; level < levels; level++)
			{
				float high = random.Range(3.1f, 3.5f), front = Farthest(thing, y, y + high) + 0.18f;
				if (front > most)
				{
					// The rock bulges out here: the house goes round it.
					y += high;
					continue;
				}
				// Every storey a little farther out than the one under it, or as far.
				front = Mathf.Min(most, Mathf.Max(front, last > 0f ? last + (random.Chance(0.4f) ? 0.16f : 0f) : front));
				Slab(wall, face, left, right, y, y + high, 0f, front, 0.03f, 0.8f);
				if (made++ == 0 && !stone.Afar)
				{
					for (int k = -1; k <= 1; k++)
					{
						// Brackets under what hangs over the street.
						Slab(walk ? Wood : Trim, face, k * 1.9f - 0.13f, k * 1.9f + 0.13f, y - 0.55f, y, 0f, front * 0.9f);
						Slab(walk ? Wood : Trim, face, k * 1.9f - 0.13f, k * 1.9f + 0.13f, y - 1.05f, y - 0.5f, 0f, front * 0.55f);
					}
				}
				Slab(Trim, face, left - 0.05f, right + 0.05f, y + high - 0.2f, y + high + 0.06f, 0f, front + 0.17f, 0.05f);
				for (int side = 0; side < 2 && !stone.Afar; side++)
				{
					float a = side == 0 ? left : right - 0.3f;
					Slab(Trim, face, a, a + 0.3f, y, y + high - 0.2f, front - 0.1f, front + 0.08f, 0.03f);
				}
				bool balcony = !walk && random.Chance(0.22f);
				for (int w = 0; w < windows; w++)
				{
					float along = Mathf.Lerp(left, right, (w + 0.5f) / windows), h0 = balcony && w == 0 ? 0.1f : sill, h1 = sill + tall;
					Opening(face, along, broad, y + h0, y + h1, front, round, random.Chance(0.3f));
					if (timber && w > 0)
					{
						float beam = Mathf.Lerp(left, right, (float)w / windows);
						Slab(Wood, face, beam - 0.1f, beam + 0.1f, y, y + high - 0.2f, front - 0.05f, front + 0.07f, 0.02f);
					}
				}
				if (timber)
				{
					Slab(Wood, face, left + 0.3f, right - 0.3f, y + sill - 0.32f, y + sill - 0.12f, front - 0.05f, front + 0.07f, 0.02f);
				}
				if (balcony)
				{
					float along = Mathf.Lerp(left, right, 0.5f / windows);
					Slab(Trim, face, along - 0.95f, along + 0.95f, y - 0.05f, y + 0.1f, front, front + 0.95f, 0.03f);
					Slab(Wood, face, along - 0.95f, along + 0.95f, y + 0.98f, y + 1.08f, front + 0.85f, front + 0.95f, 0.02f);
					for (int k = 0; k <= 6 && !stone.Far; k++)
					{
						Slab(Wood, face, along - 0.92f + k * 0.3f, along - 0.86f + k * 0.3f, y + 0.1f, y + 0.98f, front + 0.87f, front + 0.93f, 0f);
					}
				}
				last = front;
				y += high;
			}
			if (made == 0)
			{
				return;
			}
			if (y > thing.High - 2.6f || random.Chance(0.3f))
			{
				// No roof: a parapet with teeth in it, or what time left of the next storey.
				for (float a = left; a < right - 0.3f; a += 0.62f)
				{
					if (random.Chance(0.72f))
					{
						Slab(wall, face, a, a + random.Range(0.36f, 0.6f), y, y + random.Range(0.25f, 0.85f), last - 0.3f, last, 0.03f);
					}
				}
				return;
			}
			// A roof that leans on the cliff.
			float rise = random.Range(1.3f, 2.2f), back = Mathf.Max(0f, Farthest(thing, y, y + rise) - 0.8f), eave = last + 0.38f;
			Vector3 e0 = face.At(left - 0.12f, y - 0.02f, eave), e1 = face.At(right + 0.12f, y - 0.02f, eave), r0 = face.At(left - 0.12f, y + rise, back), r1 = face.At(right + 0.12f, y + rise, back), under = Vector3.down * 0.16f, inside = face.At(0f, y - 1f, 0f);
			int courses = stone.Afar ? 1 : 5;
			for (int k = 0; k < courses; k++)
			{
				// In courses, each a little over the next.
				float t0 = (float)k / courses, t1 = (k + 1f) / courses;
				Vector3 lift = Vector3.up * 0.09f, a = Vector3.Lerp(e0, r0, t0), b = Vector3.Lerp(e1, r1, t0), c = Vector3.Lerp(e1, r1, t1), d = Vector3.Lerp(e0, r0, t1);
				stone.Four(Roof, a + lift, b + lift, c, d, inside);
				stone.Four(Roof, a - (k == 0 ? -under : Vector3.zero), b - (k == 0 ? -under : Vector3.zero), b + lift, a + lift, inside, 0.5f);
			}
			stone.Three(wall, face.At(left, y, 0f), face.At(left, y, last), face.At(left, y + rise * 0.94f, back), face.At(0f, y, 0f));
			stone.Three(wall, face.At(right, y, 0f), face.At(right, y, last), face.At(right, y + rise * 0.94f, back), face.At(0f, y, 0f));
			if (random.Chance(0.5f))
			{
				float a = random.Range(-1.6f, 1.6f);
				Slab(Trim, face, a - 0.32f, a + 0.32f, y, y + rise + 0.7f, back + 0.1f, back + 0.75f);
			}
		}

		/// <summary>A window or a door: a frame that stands out, and in it dark or a light.</summary>
		private void Opening(in Face face, float along, float half, float from, float to, float front, bool round, bool lit)
		{
			if (!stone.Far)
			{
				Slab(Trim, face, along - half - 0.14f, along - half, from, to, front - 0.05f, front + 0.13f, 0.02f);
				Slab(Trim, face, along + half, along + half + 0.14f, from, to, front - 0.05f, front + 0.13f, 0.02f);
				Slab(Trim, face, along - half - 0.24f, along + half + 0.24f, from - 0.14f, from, front - 0.05f, front + 0.24f, 0.02f);
				if (round)
				{
					const int Stones = 5;
					for (int i = 0; i < Stones; i++)
					{
						float a = Mathf.PI * (i + 0.5f) / Stones, r = half + 0.07f;
						stone.Block(Trim, face.At(along + Mathf.Cos(a) * r, to + Mathf.Sin(a) * r, front + 0.04f), new Vector3(0.075f, r * 0.33f, 0.1f), face.Turn * Quaternion.Euler(0f, 0f, 180f - a * Mathf.Rad2Deg), 0.015f);
					}
				}
				else
				{
					Slab(Trim, face, along - half - 0.24f, along + half + 0.24f, to, to + 0.2f, front - 0.05f, front + 0.19f, 0.02f);
				}
				// Bars.
				Slab(Wood, face, along - 0.03f, along + 0.03f, from, to + (round ? half : 0f), front + 0.02f, front + 0.06f, 0f);
				Slab(Wood, face, along - half, along + half, (from + to) * 0.5f - 0.03f, (from + to) * 0.5f + 0.03f, front + 0.02f, front + 0.06f, 0f);
			}
			Vector3 inside = face.At(along, (from + to) * 0.5f, 0f), p0 = face.At(along - half, from, front + 0.015f), p1 = face.At(along + half, from, front + 0.015f), p2 = face.At(along + half, to, front + 0.015f), p3 = face.At(along - half, to, front + 0.015f);
			if (lit)
			{
				Lit.Colour = Window;
				Lit.Four(p0, p1, p2, p3, inside, 0.75f, 1f);
			}
			else
			{
				stone.Four(Roof, p0, p1, p2, p3, inside, 0.10f, 0.03f);
			}
			if (!round || stone.Afar && !lit)
			{
				return;
			}
			for (int i = 0; i < 6; i++)
			{
				float a = Mathf.PI * i / 6f, b = Mathf.PI * (i + 1) / 6f;
				Vector3 q0 = face.At(along + Mathf.Cos(a) * half, to + Mathf.Sin(a) * half, front + 0.015f), q1 = face.At(along + Mathf.Cos(b) * half, to + Mathf.Sin(b) * half, front + 0.015f), q = face.At(along, to, front + 0.015f);
				if (lit)
				{
					Vector3 normal = face.In;
					int first = Lit.Point(q, normal, Vector2.zero);
					bool turned = Vector3.Dot(Vector3.Cross(q0 - q, q1 - q), normal) < 0f;
					Lit.Point(turned ? q1 : q0, normal, Vector2.zero);
					Lit.Point(turned ? q0 : q1, normal, Vector2.zero);
					Lit.Three(first, first + 1, first + 2);
				}
				else
				{
					stone.Three(Roof, q, q0, q1, inside, 0.04f);
				}
			}
		}

		// ── Halls of arches ───────────────────────────────────────────

		private void Arcade(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			int levels = thing.Wall.High - thing.Wall.Low + 1, first = thing.Wall.Walk ? thing.Wall.Lift > 1.3f ? 2 : 1 : 0;
			for (int level = first; level < levels; level++)
			{
				float y = level * Storey, front = Farthest(thing, y, y + Storey) + 0.75f, most = thing.Wall.Walk ? 2f : 4f;
				if (front > most || !Grove(face.Foot.x + level * 9f, face.Foot.z, 0.95f, 5, 0.2f))
				{
					continue;
				}
				if (thing.Wall.Foot && level == 0)
				{
					Slab(Rock, face, -2.5f, 2.5f, -0.3f, 0.3f, 0f, front + 0.12f);
				}
				const float Pier = 0.46f, Spring = 2.35f, Reach = 2.5f - Pier;
				float back = front - 0.7f;
				Slab(Trim, face, -2.5f, -2.5f + Pier, y, y + Spring, back, front);
				Slab(Trim, face, 2.5f - Pier, 2.5f, y, y + Spring, back, front);
				for (int hand = -1; hand <= 1 && !stone.Afar; hand += 2)
				{
					float a = hand * (2.5f - Pier * 0.5f);
					Slab(Trim, face, a - Pier * 0.5f - 0.08f, a + Pier * 0.5f + 0.08f, y + Spring - 0.2f, y + Spring, back, front + 0.09f, 0.03f);
					Slab(Trim, face, a - Pier * 0.5f - 0.08f, a + Pier * 0.5f + 0.08f, y, y + 0.35f, back, front + 0.09f, 0.03f);
				}
				// What is behind it: as good as dark.
				stone.Four(Roof, face.At(-2.5f, y, back), face.At(2.5f, y, back), face.At(2.5f, y + Storey, back), face.At(-2.5f, y + Storey, back), face.At(0f, y + 2f, 0f), 0.14f, 0.04f);
				// Its sides, back to the cliff: the last of a row is seen from beside it, and where the rock falls back one would look in.
				for (int hand = -1; hand <= 1; hand += 2)
				{
					float a = hand * 2.5f;
					Vector3 within = face.At(0f, y + 2f, back * 0.5f);
					stone.Four(Rock, face.At(a, y, -0.4f), face.At(a, y, back), face.At(a, y + Storey, back), face.At(a, y + Storey, -0.4f), within, 0.8f);
					stone.Four(Rock, face.At(a, y + Spring, back), face.At(a, y + Spring, front), face.At(a, y + Storey - 0.42f, front), face.At(a, y + Storey - 0.42f, back), within, 0.85f);
					// The wall on the pier, beside where the arch springs.
					stone.Four(Rock, face.At(hand * Reach, y + Spring, front), face.At(a, y + Spring, front), face.At(a, y + Storey - 0.42f, front), face.At(hand * Reach, y + Storey - 0.42f, front), within, 0.85f);
				}
				if (level > 0 || !thing.Wall.Foot)
				{
					// The floor one would stand on under the arch.
					stone.Four(Trim, face.At(-2.5f, y + 0.02f, back), face.At(2.5f, y + 0.02f, back), face.At(2.5f, y + 0.02f, front), face.At(-2.5f, y + 0.02f, front), face.At(0f, y - 2f, 0f), 0.6f);
					stone.Four(Rock, face.At(-2.5f, y, -0.4f), face.At(2.5f, y, -0.4f), face.At(2.5f, y, front), face.At(-2.5f, y, front), face.At(0f, y + 2f, 0f), 0.6f);
				}
				// Twenty-five metres up, the small stones are too small to see.
				bool small = !stone.Far && level < 5;
				int parts = stone.Afar ? 4 : stone.Far ? 6 : small ? 12 : 8;
				float crown = y + Storey - 0.42f, archHigh = crown - (y + Spring) - 0.35f;
				for (int i = 0; i < parts; i++)
				{
					float a = Mathf.PI * i / parts, b = Mathf.PI * (i + 1) / parts;
					float ax = Mathf.Cos(a) * Reach, ay = y + Spring + Mathf.Sin(a) * archHigh, bx = Mathf.Cos(b) * Reach, by = y + Spring + Mathf.Sin(b) * archHigh;
					// The wall over the arch, the arch's own under face, and a band of stones along it.
					stone.Four(Rock, face.At(ax, ay, front), face.At(ax, crown, front), face.At(bx, crown, front), face.At(bx, by, front), face.At((ax + bx) * 0.5f, crown, 0f), 0.85f);
					stone.Four(Trim, face.At(ax, ay, front), face.At(bx, by, front), face.At(bx, by, back), face.At(ax, ay, back), face.At((ax + bx) * 0.5f, crown + 1f, front - 0.3f), 0.5f, 0.5f);
					if (!stone.Far)
					{
						float m = (a + b) * 0.5f;
						stone.Block(Trim, face.At(Mathf.Cos(m) * (Reach + 0.13f), y + Spring + Mathf.Sin(m) * (archHigh + 0.13f), front + 0.02f), new Vector3(0.14f, 0.24f, 0.07f), face.Turn * Quaternion.Euler(0f, 0f, 180f - m * Mathf.Rad2Deg), 0.02f);
					}
				}
				Slab(Trim, face, -2.5f, 2.5f, crown, y + Storey, 0f, front + 0.16f, 0.05f);
				for (int k = 0; k < 9 && !stone.Far; k++)
				{
					// Dentils under the cornice, balusters along the foot.
					if (small)
					{
						Slab(Trim, face, -2.4f + k * 0.56f, -2.12f + k * 0.56f, crown - 0.17f, crown, front, front + 0.11f, 0f);
					}
					if (k > 0 && k < 8 && level > 0)
					{
						Slab(Trim, face, -2.3f + k * 0.51f, -2.16f + k * 0.51f, y + 0.1f, y + 0.85f, front - 0.28f, front - 0.14f, 0f);
					}
				}
				if (level > 0)
				{
					Slab(Trim, face, -Reach, Reach, y + 0.85f, y + 0.98f, front - 0.32f, front - 0.1f, 0.02f);
				}
				if (random.Chance(0.22f))
				{
					Lit.Colour = Window * 0.8f;
					Lit.Four(face.At(-0.35f, y + 0.3f, back + 0.02f), face.At(0.35f, y + 0.3f, back + 0.02f), face.At(0.35f, y + 1.9f, back + 0.02f), face.At(-0.35f, y + 1.9f, back + 0.02f), face.At(0f, y + 1f, 0f), 1f, 0.35f);
				}
			}
		}

		// ── Books ─────────────────────────────────────────────────────

		private void Shelves(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			float from = thing.Wall.Walk ? 0f : thing.Wall.Foot ? Design.Surface + 0.4f : 0f, most = thing.Wall.Walk ? 1.15f : 3.6f;
			float bottom = from;
			while (bottom < thing.High - 2.4f)
			{
				float high = Mathf.Min(4.8f, thing.High - bottom - 0.3f), front = Farthest(thing, bottom, bottom + high) + 0.42f;
				if (front > (bottom < 3.5f + thing.Wall.Lift ? most : 3.6f))
				{
					bottom += 1.25f;
					continue;
				}
				float back = front - 0.4f;
				stone.Four(Wood, face.At(-2.45f, bottom, back), face.At(2.45f, bottom, back), face.At(2.45f, bottom + high, back), face.At(-2.45f, bottom + high, back), face.At(0f, bottom + 1f, 0f), 0.22f, 0.22f);
				if (bottom > from)
				{
					// Hung on the cliff: a board under it, or whoever stands below looks in behind the books.
					Slab(Wood, face, -2.5f, 2.5f, bottom - 0.12f, bottom, 0f, front + 0.05f, stone.Afar ? 0f : 0.02f);
				}
				if (stone.Afar)
				{
					// Rows of books, and what stands between them.
					for (int k = 0; k < 4; k++)
					{
						float a = -2.45f + k * 4.9f / 3f;
						Slab(Wood, face, a - 0.07f, a + 0.07f, bottom, bottom + high, k == 0 || k == 3 ? 0f : front - 0.1f, front + 0.05f);
					}
					Slab(Wood, face, -2.55f, 2.55f, bottom + high, bottom + high + 0.18f, 0f, front + 0.14f);
					for (float shelf = bottom + 0.1f; shelf < bottom + high - 0.35f; shelf += 0.56f)
					{
						stone.Four(random.Chance(0.5f) ? Trim : Roof, face.At(-2.38f, shelf, front - 0.07f), face.At(2.38f, shelf, front - 0.07f), face.At(2.38f, shelf + 0.4f, front - 0.07f), face.At(-2.38f, shelf + 0.4f, front - 0.07f), face.At(0f, shelf, 0f), 0.75f, 0.75f);
					}
					bottom += high + 0.2f;
					continue;
				}
				for (int k = 0; k < 4; k++)
				{
					float a = -2.45f + k * 4.9f / 3f;
					Slab(Wood, face, a - 0.07f, a + 0.07f, bottom, bottom + high, 0f, front + 0.05f, 0.02f);
				}
				if (thing.Wall.Walk && bottom < 1f)
				{
					stone.Stop(face.At(0f, bottom + 1.2f, front * 0.5f), new Vector3(2.45f, 1.2f, front * 0.5f), face.Turn.eulerAngles.y);
				}
				Slab(Wood, face, -2.55f, 2.55f, bottom + high, bottom + high + 0.18f, 0f, front + 0.14f, 0.03f);
				for (float shelf = bottom + 0.1f; shelf < bottom + high - 0.35f; shelf += 0.56f)
				{
					Slab(Wood, face, -2.4f, 2.4f, shelf - 0.05f, shelf, back, front, 0f);
					for (int bay = 0; bay < 3; bay++)
					{
						float a = -2.38f + bay * 4.9f / 3f, end = a + 1.48f;
						if (random.Chance(0.08f))
						{
							continue;
						}
						if (stone.Far)
						{
							stone.Four(random.Chance(0.5f) ? Trim : Roof, face.At(a, shelf, front - 0.07f), face.At(end, shelf, front - 0.07f), face.At(end, shelf + 0.4f, front - 0.07f), face.At(a, shelf + 0.4f, front - 0.07f), face.At(0f, shelf, 0f), 0.8f, 0.8f);
							continue;
						}
						// Their heads: one strip in the dark behind the lowest of them.
						stone.Four(Trim, face.At(a, shelf + 0.3f, front - 0.1f), face.At(end, shelf + 0.3f, front - 0.1f), face.At(end, shelf + 0.3f, back), face.At(a, shelf + 0.3f, back), face.At(a, shelf, back), 0.4f, 0.4f);
						while (a < end - 0.08f)
						{
							float thick = random.Range(0.06f, 0.16f), tall = random.Range(0.3f, 0.46f), out_ = front - random.Range(0.04f, 0.12f), shade = random.Range(0.45f, 1f);
							int list = random.Range(0, 3);
							list = list == 0 ? Trim : list == 1 ? Roof : list == 2 ? Iron : Ground;
							Vector3 inside = face.At(a + thick * 0.5f, shelf + 0.1f, out_ - 0.2f);
							stone.Four(list, face.At(a, shelf, out_), face.At(a + thick, shelf, out_), face.At(a + thick, shelf + tall, out_), face.At(a, shelf + tall, out_), inside, shade, shade);
							a += thick + (random.Chance(0.07f) ? random.Range(0.1f, 0.3f) : 0.006f);
						}
					}
				}
				bottom += high + 0.2f;
			}
		}

		// ── Kings ─────────────────────────────────────────────────────

		/// <summary>A robed figure on a foot, high as it is said to be, that holds what its seed gives it.</summary>
		public void King(Vector3 at, Vector3 way, float high, DungeonRandom random, int seed, bool pours = true, bool jars = false)
		{
			Quaternion turn = Quaternion.LookRotation(way, Vector3.up);
			Vector3 P(float x, float y, float z) => at + turn * new Vector3(x * high, y * high, z * high);
			float yaw = turn.eulerAngles.y;
			FallKind falls = FallOf(Design);
			bool jar = jars || pours && Design.Under != AreaBelow.Ground && Design.Under != AreaBelow.Abyss && !Design.IsRoom && (seed % 10 < 6 || Design.Under == AreaBelow.Water);
			int holds = jar ? 0 : 1 + seed % 3;
			stone.Block(Rock, P(0f, 0.02f, 0f), new Vector3(0.17f, 0.045f, 0.155f) * high, turn, 0.02f * high);
			stone.Block(Trim, P(0f, 0.075f, 0f), new Vector3(0.148f, 0.018f, 0.135f) * high, turn, 0.008f * high);
			// The robe, its folds deep at the hem and gone at the breast; a cloak over it that hangs from the shoulders.
			int folds = 9 + seed % 5;
			stone.Lathe(Rock, P(0f, 0.09f, 0f), 40, new[]
			{
				new Vector2(0f, 0.135f), new Vector2(0.03f, 0.128f), new Vector2(0.12f, 0.112f), new Vector2(0.24f, 0.10f), new Vector2(0.36f, 0.090f), new Vector2(0.42f, 0.086f),
				new Vector2(0.50f, 0.098f), new Vector2(0.58f, 0.112f), new Vector2(0.635f, 0.112f), new Vector2(0.665f, 0.088f), new Vector2(0.685f, 0.045f), new Vector2(0.74f, 0.036f),
			}.Scaled(high), (t, a) => 1f + 0.085f * Mathf.Clamp01(1f - t * 1.7f) * Mathf.Sin(a * Mathf.PI * 2f * folds) + 0.025f * Mathf.Clamp01(1f - t * 1.2f) * Mathf.Sin(a * Mathf.PI * 2f * (folds * 2 + 1)), 0.6f, 0.78f, yaw);
			// The belt, and its end hanging down before.
			stone.Lathe(Trim, P(0f, 0.495f, 0f), 24, new[] { new Vector2(0f, 0.088f), new Vector2(0.004f, 0.097f), new Vector2(0.026f, 0.097f), new Vector2(0.03f, 0.088f) }.Scaled(high), null, 0.9f, 0.8f, yaw);
			stone.Block(Trim, P(0f, 0.40f, 0.081f), new Vector3(0.016f, 0.10f, 0.006f) * high, turn * Quaternion.Euler(-3.5f, 0f, 0f), 0.003f * high);
			for (int hand = -1; hand <= 1; hand += 2)
			{
				// Shoulder, elbow, wrist; a wide sleeve that hangs from the arm.
				Vector3 shoulder = P(hand * 0.098f, 0.705f, 0f), elbow = P(hand * 0.135f, 0.585f, 0.035f), wrist = P(hand * (holds == 2 ? 0.03f : 0.062f), holds == 1 ? 0.56f : 0.595f, 0.135f);
				var line = new[] { shoulder + Vector3.up * (0.012f * high), shoulder, Vector3.Lerp(shoulder, elbow, 0.5f), elbow, Vector3.Lerp(elbow, wrist, 0.5f) - Vector3.up * (0.01f * high), wrist };
				stone.Turned(Rock, line, new[] { 0.018f * high, 0.04f * high, 0.036f * high, 0.037f * high, 0.041f * high, 0.046f * high }, 14, (t, a) => 1f + 0.08f * Mathf.Sin(a * Mathf.PI * 10f), 0.9f);
				stone.Blob(Trim, shoulder + Vector3.up * (0.004f * high), turn, 14, v => new Vector3(v.x * 0.05f, v.y * 0.036f, v.z * 0.055f) * high);
				// The hand: a palm and four fingers.
				Vector3 palm = wrist + turn * new Vector3(-hand * 0.006f, 0.004f, 0.018f) * high;
				stone.Block(Rock, palm, new Vector3(0.016f, 0.009f, 0.019f) * high, turn, 0.004f * high);
				for (int f = 0; f < 4 && !stone.Far; f++)
				{
					stone.Block(Rock, palm + turn * new Vector3((f - 1.5f) * 0.008f, 0.002f, 0.028f) * high, new Vector3(0.0034f, 0.0045f, 0.012f) * high, turn * Quaternion.Euler(18f, 0f, 0f), 0.001f * high);
				}
			}
			// The head: brow, eyes in their hollows, nose, cheeks, beard.
			Vector3 head = P(0f, 0.865f, 0.008f);
			stone.Blob(Rock, head, turn, 30, v =>
			{
				float wide = 0.045f, tall = 0.062f, deep = 0.052f, front = Mathf.Clamp01(v.z);
				float eye = Mathf.Exp(-((Mathf.Abs(v.x) - 0.36f) * (Mathf.Abs(v.x) - 0.36f) * 26f + (v.y - 0.12f) * (v.y - 0.12f) * 60f)) * front;
				float brow = Mathf.Exp(-((v.y - 0.32f) * (v.y - 0.32f) * 70f + v.x * v.x * 1.5f)) * front;
				float nose = Mathf.Exp(-(v.x * v.x * 90f + (v.y + 0.04f) * (v.y + 0.04f) * 16f)) * front;
				float mouth = Mathf.Exp(-(v.x * v.x * 14f + (v.y + 0.42f) * (v.y + 0.42f) * 240f)) * front;
				float jaw = v.y < 0f ? 1f + v.y * 0.28f : 1f;
				return new Vector3(v.x * wide * jaw, v.y * tall, v.z * deep + 0.008f * brow + 0.017f * nose - 0.014f * eye - 0.004f * mouth) * high;
			}, v => v.z > 0.4f && Mathf.Abs(Mathf.Abs(v.x) - 0.36f) < 0.16f && Mathf.Abs(v.y - 0.12f) < 0.12f ? 0.45f : 0.95f);
			if (seed % 4 != 0)
			{
				// The beard, in locks.
				for (int k = -2; k <= 2; k++)
				{
					float side = k * 0.0135f, down = 0.095f - Mathf.Abs(k) * 0.02f;
					stone.Turned(Rock, new[] { P(side, 0.838f, 0.052f - Mathf.Abs(k) * 0.006f), P(side * 1.05f, 0.838f - down * 0.45f, 0.072f - Mathf.Abs(k) * 0.006f), P(side * 0.8f, 0.838f - down, 0.074f - Mathf.Abs(k) * 0.004f) }, new[] { 0.0125f * high, 0.0115f * high, 0.002f * high }, 6, null, 0.9f);
				}
			}
			if (seed % 3 == 0)
			{
				// A hood in the place of a crown.
				stone.Lathe(Rock, P(0f, 0.80f, -0.008f), 20, new[] { new Vector2(0f, 0.075f), new Vector2(0.05f, 0.071f), new Vector2(0.10f, 0.062f), new Vector2(0.14f, 0.038f), new Vector2(0.16f, 0.004f) }.Scaled(high), (t, a) => Mathf.Cos((a - 0.25f) * Mathf.PI * 2f) > 0.55f ? 0.5f : 1f, 0.8f, 1f, yaw);
			}
			else
			{
				stone.Lathe(Iron, P(0f, 0.90f, 0.006f), 20, new[] { new Vector2(0f, 0.047f), new Vector2(0.002f, 0.053f), new Vector2(0.022f, 0.055f), new Vector2(0.024f, 0.047f) }.Scaled(high), null, 1f, 1.1f, yaw);
				int spikes = 7 + seed % 3;
				for (int k = 0; k < spikes; k++)
				{
					float a = Mathf.PI * 2f * k / spikes;
					Vector3 foot = P(Mathf.Sin(a) * 0.050f, 0.915f, 0.006f + Mathf.Cos(a) * 0.055f);
					stone.Turned(Iron, new[] { foot, foot + Vector3.up * (0.022f * high), foot + turn * new Vector3(Mathf.Sin(a) * 0.012f, k == 0 ? 0.075f : 0.052f, Mathf.Cos(a) * 0.012f) * high }, new[] { 0.009f * high, 0.0085f * high, 0.0005f * high }, 5);
				}
			}
			switch (holds)
			{
				case 0:
				{
					// The jar: its mouth down before him, and what runs out of it.
					Vector3 belly = P(0f, 0.60f, 0.165f), tilt = turn * new Vector3(0f, -0.42f, 0.9f);
					stone.Turned(Trim, new[] { belly - tilt * (0.085f * high), belly - tilt * (0.07f * high), belly - tilt * (0.03f * high), belly + tilt * (0.015f * high), belly + tilt * (0.05f * high), belly + tilt * (0.07f * high), belly + tilt * (0.082f * high) },
						new[] { 0.022f * high, 0.04f * high, 0.056f * high, 0.052f * high, 0.03f * high, 0.026f * high, 0.037f * high }, 18);
					Vector3 lip = belly + tilt * (0.078f * high) - Vector3.up * (0.008f * high);
					Pour(lip, way, lip.y - Bottom, 0.055f * high, seed);
					break;
				}
				case 1:
				{
					// A sword, point down between his hands.
					Vector3 grip = P(0f, 0.585f, 0.155f);
					stone.Block(Iron, grip - Vector3.up * (0.265f * high), new Vector3(0.017f, 0.225f, 0.005f) * high, turn, 0.004f * high);
					stone.Block(Trim, grip - Vector3.up * (0.035f * high), new Vector3(0.062f, 0.008f, 0.010f) * high, turn, 0.003f * high);
					stone.Post(Wood, grip - Vector3.up * (0.03f * high), 0.075f * high, 0.0085f * high, 8, 0f);
					stone.Blob(Trim, grip + Vector3.up * (0.052f * high), turn, 10, v => v * (0.014f * high));
					break;
				}
				case 2:
				{
					// An open book.
					Vector3 spine = P(0f, 0.622f, 0.165f);
					for (int hand = -1; hand <= 1; hand += 2)
					{
						stone.Block(Trim, spine + turn * new Vector3(hand * 0.036f, 0.006f, 0f) * high, new Vector3(0.037f, 0.006f, 0.05f) * high, turn * Quaternion.Euler(-22f, 0f, hand * 14f), 0.002f * high);
					}
					break;
				}
				default:
				{
					// A staff with a light in its head.
					Vector3 foot = P(0.062f, 0.095f, 0.155f);
					stone.Post(Wood, foot, 0.80f * high, 0.0085f * high, 8, 0f, 0.8f);
					Vector3 top = foot + Vector3.up * (0.83f * high);
					for (int k = 0; k < 3; k++)
					{
						float a = Mathf.PI * 2f * k / 3f;
						Vector3 out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.03f * high);
						stone.Turned(Iron, new[] { top - Vector3.up * (0.035f * high), top + out_, top + out_ * 0.8f + Vector3.up * (0.03f * high), top + Vector3.up * (0.055f * high) }, new[] { 0.006f * high, 0.005f * high, 0.004f * high, 0.001f * high }, 5);
					}
					Clear.Colour = Of(Magic, 1.6f);
					Clear.Ball(top + Vector3.up * (0.008f * high), 0.018f * high, 12);
					break;
				}
			}
		}

		// ── Chains, lamps, signs, wheels ──────────────────────────────

		/// <summary>A chain that hangs so far down from a place, up to the roof if it is said to.</summary>
		public void Chain(Vector3 from, float high, float link, bool roof)
		{
			float top = roof ? rock.Roof(from) + 0.4f : from.y;
			float foot = from.y - high;
			if (stone.Far)
			{
				stone.Post(Iron, new Vector3(from.x, foot, from.z), top - foot, link * 0.2f, 4, 0f, 1f, 0f, 0.8f, false);
				return;
			}
			// Whole links as far up as one looks at them; above, a plate for each, every other one turned.
			float full = foot + Mathf.Max(3.5f, link * 24f);
			float bar = link * 0.11f, half = link * 0.5f, step = link * 0.76f;
			if (link < 0.5f && top - foot > 11f)
			{
				// A thin one is only seen to have links near its foot.
				stone.Post(Iron, new Vector3(from.x, foot + 9f, from.z), top - foot - 9f, link * 0.16f, 4, 0f, 1f, 0f, 0.8f, false);
				top = foot + 9f + half;
			}
			int number = 0;
			for (float y = top - half; y > foot; y -= step)
			{
				Quaternion turn = Quaternion.Euler(0f, (number++ & 1) * 90f + from.x * 40f, 0f);
				var middle = new Vector3(from.x, y, from.z);
				if (y > full)
				{
					Vector3 broad = turn * new Vector3(link * 0.3f, 0f, 0f), tall = Vector3.up * (half * 0.98f), back = turn * new Vector3(0f, 0f, 1f);
					stone.Four(Iron, middle - broad, middle - tall, middle + broad, middle + tall, middle - back, 0.8f, 0.8f);
					stone.Four(Iron, middle - broad, middle - tall, middle + broad, middle + tall, middle + back, 0.8f, 0.8f);
					continue;
				}
				for (int hand = -1; hand <= 1; hand += 2)
				{
					stone.Block(Iron, middle + turn * new Vector3(hand * link * 0.24f, 0f, 0f), new Vector3(bar, half * 0.72f, bar), turn, 0f);
					stone.Block(Iron, middle + Vector3.up * (hand * (half - bar)), new Vector3(link * 0.2f, bar, bar), turn, 0f);
				}
			}
			if (roof && foot > Bottom)
			{
				stone.Block(Iron, new Vector3(from.x, foot + 0.12f, from.z), new Vector3(link * 0.5f, 0.12f, link * 0.5f), Quaternion.identity, 0.03f);
			}
		}

		private void Lamp(in Thing thing, DungeonRandom random)
		{
			Chain(thing.At, thing.High, 0.2f, true);
			Vector3 at = thing.At + Vector3.down * (thing.High + 0.55f * thing.Wide);
			float size = 0.42f * thing.Wide, yaw = Turn(random);
			stone.Lathe(Iron, at + Vector3.up * (size * 0.95f), 6, new[] { new Vector2(0f, size * 1.2f), new Vector2(size * 0.12f, size * 1.15f), new Vector2(size * 0.5f, size * 0.35f), new Vector2(size * 0.75f, size * 0.1f) }, null, 0.8f, 1f, yaw);
			stone.Lathe(Iron, at - Vector3.up * (size * 1.25f), 6, new[] { new Vector2(0f, size * 0.12f), new Vector2(size * 0.16f, size * 0.8f), new Vector2(size * 0.28f, size * 0.86f) }, null, 0.8f, 1f, yaw);
			for (int k = 0; k < 6; k++)
			{
				float a = (yaw + 60f * k) * Mathf.Deg2Rad;
				stone.Block(Iron, at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (size * 0.88f), new Vector3(size * 0.05f, size, size * 0.05f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), 0f);
			}
			Lit.Colour = new Vector4(2.3f, 1.15f, 0.36f, 1f);
			Lit.Ball(at - Vector3.up * (size * 0.1f), size * 0.62f, 10);
		}

		private void Obelisk(in Thing thing, DungeonRandom random)
		{
			float high = random.Range(2.7f, 3.7f) * thing.Wide, wide = 0.40f * thing.Wide;
			Vector3 at = thing.At;
			at.y = rock.Ground(at) - 0.1f;
			Quaternion turn = Quaternion.LookRotation(-thing.Way, Vector3.up) * Quaternion.Euler(random.Range(-2.5f, 2.5f), 0f, random.Range(-2.5f, 2.5f));
			stone.Block(Rock, at + Vector3.up * 0.16f, new Vector3(wide * 1.5f, 0.2f, wide * 1.5f), turn, 0.05f);
			stone.Stop(at, high, wide * 1.1f, 4, turn.eulerAngles.y + 45f);
			var under = new Vector3[4];
			var over = new Vector3[4];
			Vector3 middle = at + turn * new Vector3(0f, high * 0.5f, 0f), tip = at + turn * new Vector3(0f, high, 0f);
			for (int k = 0; k < 4; k++)
			{
				float x = k == 0 || k == 3 ? -1f : 1f, z = k < 2 ? -1f : 1f;
				under[k] = at + turn * new Vector3(x * wide, 0.3f, z * wide);
				over[k] = at + turn * new Vector3(x * wide * 0.7f, high * 0.87f, z * wide * 0.7f);
			}
			Lit.Colour = Of(Magic, 1.5f);
			for (int k = 0; k < 4; k++)
			{
				int next = (k + 1) & 3;
				stone.Four(Trim, under[k], under[next], over[next], over[k], middle, 0.75f);
				stone.Three(Trim, over[k], over[next], tip, middle);
				// Signs of light down each face.
				for (int s = 0; s < 6; s++)
				{
					float t = 0.2f + s * 0.12f, half = 0.045f * thing.Wide;
					Vector3 left = Vector3.Lerp(under[k], over[k], t), right = Vector3.Lerp(under[next], over[next], t), spot = (left + right) * 0.5f, side = (right - left).normalized, up = (over[k] - under[k]).normalized, out_ = Vector3.Cross(side, up);
					out_ = Vector3.Dot(out_, spot - middle) < 0f ? -out_ : out_;
					spot += out_ * 0.012f;
					Sign(spot, side * half, up * half, spot - out_, SculptNoise.Hash(s, k, 9, thing.Seed));
				}
			}
		}

		/// <summary>One sign: a few strokes of light on a face.</summary>
		public void Sign(Vector3 at, Vector3 side, Vector3 up, Vector3 inside, float which)
		{
			void Stroke(Vector3 from, Vector3 to, Vector3 wide) => Lit.Four(at + from - wide, at + from + wide, at + to + wide, at + to - wide, inside);
			int strokes = 1 + (int)(which * 6.99f);
			if ((strokes & 1) != 0)
			{
				Stroke(up * -1.8f, up * 1.8f, side * 0.25f);
			}
			if ((strokes & 2) != 0)
			{
				Stroke(side * -1.5f + up * 1.2f, side * 1.5f + up * 1.2f, up * 0.25f);
			}
			if ((strokes & 4) != 0)
			{
				Stroke(side * -1.5f - up * 0.6f, side * 1.5f - up * 0.6f, up * 0.25f);
			}
		}

		private void Wheel(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			float wide = random.Range(1.6f, 2.45f) * thing.Wide, up = random.Range(wide + 1f, Mathf.Max(wide + 1f, thing.High - wide - 1f)), depth = Farthest(thing, up - wide, up + wide) + 0.35f;
			if (thing.Wall.Walk)
			{
				up = Mathf.Max(up, wide + 4f);
			}
			Vector3 middle = face.At(0f, up, depth);
			Quaternion Spoke(float a) => face.Turn * Quaternion.Euler(0f, 0f, a);
			int teeth = Mathf.RoundToInt(wide * 9f), parts = teeth;
			for (int i = 0; i < parts; i++)
			{
				float a = 360f * i / parts;
				Quaternion turn = Spoke(a);
				stone.Block(Iron, middle + turn * new Vector3(0f, wide * 0.86f, 0f), new Vector3(Mathf.PI * wide * 0.9f / parts, wide * 0.09f, 0.17f), turn, 0f);
				stone.Block(Iron, middle + turn * new Vector3(0f, wide, 0f), new Vector3(Mathf.PI * wide * 0.45f / parts, wide * 0.075f, 0.13f), turn, 0.02f);
			}
			for (int i = 0; i < 6; i++)
			{
				Quaternion turn = Spoke(60f * i + thing.Seed % 60);
				stone.Block(Iron, middle + turn * new Vector3(0f, wide * 0.45f, 0f), new Vector3(wide * 0.06f, wide * 0.4f, 0.09f), turn, 0.02f);
			}
			stone.Turned(Iron, new[] { middle - face.In * (depth + 0.2f), middle - face.In * 0.25f, middle + face.In * 0.3f, middle + face.In * 0.42f }, new[] { wide * 0.12f, wide * 0.2f, wide * 0.2f, wide * 0.13f }, 12);
		}
	}

	internal static class WorkProfiles
	{
		/// <summary>The same outline, so many times as large.</summary>
		internal static Vector2[] Scaled(this Vector2[] profile, float size)
		{
			for (int i = 0; i < profile.Length; i++)
			{
				profile[i] *= size;
			}
			return profile;
		}
	}
}
