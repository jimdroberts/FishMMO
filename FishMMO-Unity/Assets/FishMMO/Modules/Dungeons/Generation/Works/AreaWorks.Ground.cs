using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// What lies and stands on the walks of a great area, and what hangs beside them: small things, seen from near by.
	public sealed partial class AreaWorks
	{
		/// <summary>Colours of what is painted.</summary>
		public static readonly Color Ivory = new Color(0.62f, 0.55f, 0.41f), Wax = new Color(0.78f, 0.70f, 0.52f), Golden = new Color(0.86f, 0.55f, 0.13f), Steel = new Color(0.33f, 0.34f, 0.36f), Leather = new Color(0.17f, 0.09f, 0.05f);

		/// <summary>The ground beside a place, as it really lies.</summary>
		public Vector3 Lies(Vector3 at)
		{
			at.y = rock.Ground(at);
			return at;
		}

		/// <summary>The colour of what is painted next: under 0 for <paramref name="sway"/> it is metal, over 0 it moves so many metres in the air.</summary>
		public void Dye(Color colour, float bright = 1f, float sway = 0f) => Paint.Colour = Of(colour, bright, sway);

		// ── Loose ─────────────────────────────────────────────────────

		private void Rubble(in Thing thing, DungeonRandom random)
		{
			if (stone.Far)
			{
				return;
			}
			for (int i = Mathf.RoundToInt(random.Range(3f, 9f) * thing.High); i > 0; i--)
			{
				// Kicked aside from where one goes.
				float x = random.Range(-1f, 1f), z = random.Range(-1f, 1f), much = random.Value();
				bool across = random.Chance(0.5f);
				if (across)
				{
					x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.4f);
				}
				else
				{
					z = Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), 0.4f);
				}
				float wide = 0.035f + 0.17f * much * much * much;
				Vector3 at = Lies(thing.At + new Vector3(x * 2.4f, 0f, z * 2.4f));
				stone.Stone(Rock, at + Vector3.up * (wide * 0.35f), new Vector3(wide, wide * 0.7f, wide * random.Range(0.8f, 1.5f)), Turn(random), thing.Seed + i, 0.36f, false, true);
			}
		}

		private void Slabs(in Thing thing, DungeonRandom random)
		{
			Vector3 at = Lies(thing.At);
			float size = thing.Wide, yaw = Turn(random);
			switch (thing.Seed % 3)
			{
				case 0:
				{
					// A drum of a pillar on its side, its flutes round it.
					float wide = random.Range(0.42f, 0.62f) * size, half = random.Range(0.5f, 0.85f) * size;
					Vector3 way = Quaternion.Euler(random.Range(-6f, 6f), yaw, 0f) * Vector3.forward, middle = at + Vector3.up * (wide * 0.82f);
					stone.Turned(Rock, new[] { middle - way * half, middle - way * (half - 0.05f), middle + way * (half - 0.05f), middle + way * half }, new[] { wide * 0.94f, wide, wide * 0.98f, wide * 0.9f }, 24, (t, a) => 1f + 0.035f * Mathf.Cos(a * Mathf.PI * 24f));
					stone.Stop(middle, new Vector3(wide * 0.8f, wide * 0.85f, half), yaw);
					break;
				}
				case 1:
				{
					// A block that broke in two.
					var half = new Vector3(random.Range(0.4f, 0.65f), random.Range(0.24f, 0.36f), random.Range(0.32f, 0.45f)) * size;
					stone.Block(Rock, at + Vector3.up * (half.y * 0.8f), half, Quaternion.Euler(random.Range(-9f, 9f), yaw, random.Range(-12f, 12f)), 0.05f);
					stone.Block(Trim, at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(half.x * 1.1f, half.y * 0.7f, half.z * 0.5f), half * 0.55f, Quaternion.Euler(random.Range(-30f, 30f), yaw + 40f, 24f), 0.04f);
					stone.Stop(at + Vector3.up * (half.y * 0.8f), half * 0.95f, yaw);
					break;
				}
				default:
				{
					// The foot of a pillar that still stands.
					float wide = random.Range(0.4f, 0.55f) * size, high = random.Range(0.5f, 1.7f) * size;
					stone.Block(Trim, at + Vector3.up * 0.1f, new Vector3(wide * 1.3f, 0.16f, wide * 1.3f), yaw);
					stone.Lathe(Rock, at + Vector3.up * 0.24f, 20, new[] { new Vector2(0f, wide * 1.12f), new Vector2(0.1f, wide * 1.12f), new Vector2(0.16f, wide), new Vector2(high, wide * 0.96f) }, (t, a) => 1f + 0.03f * Mathf.Cos(a * Mathf.PI * 20f));
					stone.Stone(Rock, at + Vector3.up * (0.24f + high), new Vector3(wide * 0.8f, wide * 0.34f, wide * 0.7f), yaw, thing.Seed, 0.4f, false, true);
					stone.Stop(at, high + 0.4f, wide, 8);
					break;
				}
			}
			for (int i = stone.Far ? 0 : random.Range(3, 7); i > 0; i--)
			{
				float a = random.Range(0f, 6.28f), off = size * random.Range(0.6f, 1.3f), small = size * random.Range(0.06f, 0.19f);
				stone.Stone(Rock, Lies(at + new Vector3(Mathf.Cos(a) * off, 0f, Mathf.Sin(a) * off)) + Vector3.up * (small * 0.4f), new Vector3(small, small * 0.7f, small), Turn(random), thing.Seed + i, 0.36f, false, true);
			}
		}

		private void Tufts(in Thing thing, DungeonRandom random)
		{
			for (int i = Mathf.RoundToInt(random.Range(2f, 6f) * thing.High); i > 0; i--)
			{
				Vector3 at = Lies(thing.At + new Vector3(random.Range(-2.4f, 2.4f), 0f, random.Range(-2.4f, 2.4f)));
				int kind = SculptNoise.Hash((int)(at.x * 0.4f), (int)(at.z * 0.4f), 6, salt) < 0.62f ? 0 : random.Range(1, 2);
				float size = random.Range(0.55f, 1.25f) * thing.Wide;
				Color own = Color.Lerp(Design.Leaf, new Color(Design.Leaf.g, Design.Leaf.g * 0.85f, Design.Leaf.b), random.Range(0f, 0.5f)) * random.Range(0.75f, 1.2f);
				int blades = kind == 0 ? random.Range(7, 11) : random.Range(5, 7);
				for (int k = 0; k < blades; k++)
				{
					float a = Mathf.PI * 2f * (k + random.Range(-0.4f, 0.4f)) / blades;
					var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
					Dye(own, random.Range(0.8f, 1.15f));
					switch (kind)
					{
						case 0:
							Paint.Leaf(at + out_ * (0.05f * size), (Vector3.up * random.Range(1.4f, 2.6f) + out_).normalized, random.Range(0.28f, 0.62f) * size, 0.045f * size, 0.8f, 0.035f, 2);
							break;
						case 1:
							// A fern: a rib with leaves down both its sides.
							Vector3 way = (Vector3.up * 1.2f + out_).normalized, on = at;
							for (int n = 0; n < 6; n++)
							{
								float t = n / 5f;
								Vector3 side = Vector3.Cross(way, Vector3.up).normalized;
								float leaf = (0.24f - 0.15f * t) * size;
								Paint.Leaf(on, (side + way * 0.5f).normalized, leaf, 0.09f * size, 0.5f, 0.02f * t, 2);
								Paint.Leaf(on, (way * 0.5f - side).normalized, leaf, 0.09f * size, 0.5f, 0.02f * t, 2);
								on += way * (0.13f * size);
								way = (way + Vector3.down * 0.26f).normalized;
							}
							break;
						default:
							Paint.Leaf(at, (Vector3.up * 0.9f + out_).normalized, random.Range(0.35f, 0.6f) * size, 0.2f * size, 1.3f, 0.025f);
							break;
					}
				}
			}
		}

		private void Bones(in Thing thing, DungeonRandom random)
		{
			Vector3 near = thing.At + new Vector3(random.Range(-1.5f, 1.5f), 0f, random.Range(-1.5f, 1.5f));
			float size = thing.Wide * random.Range(0.85f, 1.25f);
			int what = thing.Seed % 4;
			if (what != 3)
			{
				Skull(Lies(near), Turn(random), 0.17f * size, random);
			}
			for (int i = random.Range(3, 7); i > 0; i--)
			{
				// Long bones, thick at both ends.
				Vector3 at = Lies(near + new Vector3(random.Range(-0.9f, 0.9f), 0f, random.Range(-0.9f, 0.9f))) + Vector3.up * (0.03f * size), way = Quaternion.Euler(random.Range(-7f, 7f), Turn(random), 0f) * Vector3.forward;
				float half = random.Range(0.13f, 0.26f) * size, wide = 0.022f * size;
				Dye(Ivory, random.Range(0.7f, 1.05f));
				Paint.Rod(new[] { at - way * half, at - way * (half * 0.8f), at + way * (half * 0.8f), at + way * half }, new[] { wide * 1.9f, wide, wide, wide * 1.8f });
			}
			if (what >= 2)
			{
				// Ribs that still stand.
				Quaternion turn = Quaternion.Euler(0f, Turn(random), 0f);
				Vector3 on = Lies(near);
				Dye(Ivory, 0.9f);
				Paint.Rod(new[] { on + turn * new Vector3(0f, 0.05f, -0.7f) * size, on + turn * new Vector3(0f, 0.09f, 0f) * size, on + turn * new Vector3(0f, 0.05f, 0.75f) * size }, new[] { 0.05f * size, 0.06f * size, 0.03f * size });
				for (int k = 0; k < 6; k++)
				{
					for (int hand = -1; hand <= 1; hand += 2)
					{
						float z = -0.5f + k * 0.19f, tall = (0.52f - 0.03f * k) * size * random.Range(0.6f, 1f);
						Paint.Rod(new[] { on + turn * new Vector3(0f, 0.07f, z) * size, on + turn * new Vector3(hand * 0.28f * size, tall * 0.35f, z * size), on + turn * new Vector3(hand * 0.31f * size, tall * 0.75f, (z + 0.03f) * size), on + turn * new Vector3(hand * 0.17f * size, tall, (z + 0.06f) * size) },
							new[] { 0.025f * size, 0.024f * size, 0.02f * size, 0.007f * size }, 4);
					}
				}
			}
		}

		/// <summary>A skull of one like us, on the ground.</summary>
		public void Skull(Vector3 at, float yaw, float size, DungeonRandom random)
		{
			Quaternion turn = Quaternion.Euler(random.Range(-14f, 10f), yaw, random.Range(-16f, 16f));
			Vector3 middle = at + Vector3.up * (size * 0.72f);
			Vector3 P(float x, float y, float z) => middle + turn * new Vector3(x, y, z) * size;
			Dye(Ivory);
			Paint.Rod(new[] { P(0f, 0.1f, -0.98f), P(0f, 0.2f, -0.8f), P(0f, 0.26f, -0.4f), P(0f, 0.24f, 0.1f), P(0f, 0.12f, 0.55f), P(0f, 0f, 0.78f), P(0f, -0.04f, 0.8f) }, new[] { 0.02f * size, 0.45f * size, 0.72f * size, 0.76f * size, 0.6f * size, 0.36f * size, 0.02f * size }, 10);
			Paint.Block(P(0f, -0.42f, 0.5f), new Vector3(0.3f, 0.26f, 0.26f) * size, turn);
			Dye(Ivory, 0.07f);
			Paint.Ball(P(-0.29f, 0.02f, 0.62f), 0.17f * size, 6);
			Paint.Ball(P(0.29f, 0.02f, 0.62f), 0.17f * size, 6);
			Paint.Block(P(0f, -0.2f, 0.72f), new Vector3(0.07f, 0.1f, 0.06f) * size, turn);
			for (int k = -2; k <= 2; k++)
			{
				Paint.Block(P(k * 0.11f, -0.5f, 0.755f), new Vector3(0.012f, 0.12f, 0.015f) * size, turn);
			}
		}

		// ── Set down ──────────────────────────────────────────────────

		private void Candles(in Thing thing, DungeonRandom random)
		{
			for (int i = random.Range(5, 9); i > 0; i--)
			{
				float a = random.Range(0f, 6.28f), off = random.Range(0.02f, 0.5f) * thing.Wide, high = random.Range(0.08f, 0.42f) * thing.Wide, wide = random.Range(0.03f, 0.06f) * thing.Wide;
				Vector3 at = Lies(thing.At + new Vector3(Mathf.Cos(a) * off, 0f, Mathf.Sin(a) * off));
				Dye(Wax, random.Range(0.8f, 1.1f));
				Paint.Rod(new[] { at, at + Vector3.up * 0.02f, at + Vector3.up * high, at + Vector3.up * (high - 0.005f) }, new[] { wide * 1.9f, wide * 1.1f, wide * 0.95f, 0.004f }, 7);
				Lit.Colour = new Vector4(3.2f, 1.7f, 0.5f, 1f);
				Lit.Crystal(at + Vector3.up * (high + 0.005f), Vector3.up, 0.085f, 0.016f, 0f, 4);
			}
		}

		private void Urns(in Thing thing, DungeonRandom random)
		{
			for (int i = random.Range(1, 4), made = 0; i > 0; i--, made++)
			{
				float a = random.Range(0f, 6.28f), off = made == 0 ? 0f : 0.75f * thing.Wide, high = random.Range(0.45f, 1.05f) * thing.Wide, wide = high * random.Range(0.27f, 0.4f);
				Vector3 at = Lies(thing.At + new Vector3(Mathf.Cos(a) * off, 0f, Mathf.Sin(a) * off));
				stone.Lathe((thing.Seed + i) % 2 == 0 ? Trim : Ground, at, 14, new[]
				{
					new Vector2(0f, wide * 0.5f), new Vector2(high * 0.05f, wide * 0.54f), new Vector2(high * 0.25f, wide * 0.86f), new Vector2(high * 0.5f, wide), new Vector2(high * 0.7f, wide * 0.84f),
					new Vector2(high * 0.82f, wide * 0.5f), new Vector2(high * 0.9f, wide * 0.44f), new Vector2(high * 0.97f, wide * 0.6f), new Vector2(high, wide * 0.6f), new Vector2(high * 0.98f, wide * 0.4f), new Vector2(high * 0.8f, wide * 0.36f),
				});
				if (made == 0)
				{
					stone.Stop(at, high, wide * 0.9f, 6);
				}
			}
		}

		private void Statue(in Thing thing, DungeonRandom random)
		{
			Vector3 at = Lies(thing.At);
			float high = random.Range(2.6f, 3.6f) * thing.Wide;
			var way = new Vector3(thing.Way.x, 0f, thing.Way.z);
			// It looks in over the walk.
			// The foot is as large as the figure asks for: two steps, a block with a sunk panel on each side, and a cap that the figure's own slab stands on.
			Quaternion turn = Quaternion.LookRotation(way);
			float half = high * 0.205f, foot = Mathf.Min(high * 0.2f, 0.95f);
			stone.Block(Trim, at + Vector3.up * (foot * 0.04f), new Vector3(half * 1.3f, foot * 0.14f, half * 1.3f), turn, 0.03f);
			stone.Block(Rock, at + Vector3.up * (foot * 0.22f), new Vector3(half * 1.14f, foot * 0.1f, half * 1.14f), turn, 0.03f);
			stone.Block(Rock, at + Vector3.up * (foot * 0.58f), new Vector3(half * 0.94f, foot * 0.32f, half * 0.94f), turn, 0.02f);
			for (int side = 0; side < 4 && !stone.Far; side++)
			{
				Quaternion face = turn * Quaternion.Euler(0f, side * 90f, 0f);
				stone.Block(Trim, at + Vector3.up * (foot * 0.58f) + face * new Vector3(0f, 0f, half * 0.94f), new Vector3(half * 0.66f, foot * 0.17f, half * 0.03f), face, half * 0.02f);
			}
			stone.Block(Trim, at + Vector3.up * (foot * 0.94f), new Vector3(half * 1.06f, foot * 0.07f, half * 1.06f), turn, 0.02f);
			King(at + Vector3.up * (foot - high * 0.02f), -way, high, random, thing.Seed, false);
			stone.Stop(at, high, half * 1.1f, 8);
		}

		private void Weapons(in Thing thing, DungeonRandom random)
		{
			for (int i = random.Range(1, 3); i > 0; i--)
			{
				Vector3 at = Lies(thing.At + new Vector3(random.Range(-0.7f, 0.7f), 0f, random.Range(-0.7f, 0.7f)));
				Quaternion turn = Quaternion.Euler(random.Range(-24f, 24f), Turn(random), random.Range(-16f, 16f));
				float size = thing.Wide;
				Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
				if (random.Chance(0.6f))
				{
					Dye(Steel, 1f, -1f);
					Paint.Block(P(0f, 0.36f, 0f), new Vector3(0.032f, 0.5f, 0.007f) * size, turn);
					Dye(Golden, 0.5f, -1f);
					Paint.Block(P(0f, 0.88f, 0f), new Vector3(0.14f, 0.017f, 0.02f) * size, turn);
					Paint.Ball(P(0f, 1.10f, 0f), 0.03f * size, 6);
					Dye(Leather);
					Paint.Rod(new[] { P(0f, 0.88f, 0f), P(0f, 1.08f, 0f) }, new[] { 0.017f * size, 0.017f * size });
				}
				else
				{
					Dye(Leather, 1.6f);
					Paint.Rod(new[] { P(0f, -0.1f, 0f), P(0f, 1.9f, 0f) }, new[] { 0.019f * size, 0.016f * size });
					Dye(Steel, 1f, -1f);
					Paint.Crystal(P(0f, 1.88f, 0f), turn * Vector3.up, 0.32f * size, 0.034f * size, 0f, 4);
				}
			}
		}

		private void Books(in Thing thing, DungeonRandom random)
		{
			for (int pile = random.Range(1, 3); pile > 0; pile--)
			{
				Vector3 at = Lies(thing.At + new Vector3(random.Range(-0.6f, 0.6f), 0f, random.Range(-0.6f, 0.6f)) * thing.Wide);
				float y = 0f;
				for (int i = random.Range(2, 8); i > 0; i--)
				{
					var half = new Vector3(random.Range(0.10f, 0.16f), random.Range(0.02f, 0.045f), random.Range(0.14f, 0.21f)) * thing.Wide;
					Quaternion turn = Quaternion.Euler(0f, Turn(random), 0f);
					Vector3 middle = at + Vector3.up * (y + half.y);
					float hue = random.Value();
					Dye(hue < 0.3f ? new Color(0.36f, 0.06f, 0.05f) : hue < 0.55f ? new Color(0.06f, 0.13f, 0.30f) : hue < 0.8f ? Leather * 1.8f : new Color(0.08f, 0.22f, 0.10f), random.Range(0.7f, 1.2f));
					Paint.Block(middle, half, turn);
					Dye(Wax, 0.9f);
					Paint.Block(middle + turn * new Vector3(half.x * 0.06f, 0f, 0f), new Vector3(half.x * 0.98f, half.y * 0.72f, half.z * 0.97f), turn);
					y += half.y * 2f;
				}
			}
		}

		private void Gold(in Thing thing, DungeonRandom random)
		{
			Vector3 at = Lies(thing.At);
			float wide = random.Range(0.5f, 1.25f) * thing.Wide, high = wide * random.Range(0.32f, 0.5f);
			int seed = thing.Seed;
			Dye(Golden, 0.85f, -1f);
			const int Round = 12, Rings = 4;
			int first = Paint.Positions.Count;
			for (int r = 0; r <= Rings; r++)
			{
				for (int i = 0; i < Round; i++)
				{
					float t = (float)r / Rings, a = Mathf.PI * 2f * i / Round, off = wide * t * (0.85f + 0.3f * SculptNoise.Hash(i, r, 1, seed));
					Vector3 spot = at + new Vector3(Mathf.Cos(a) * off, 0f, Mathf.Sin(a) * off);
					spot.y = Mathf.Max(rock.Ground(spot) - 0.03f, at.y + high * (1f - t) * (1f - t * 0.3f) * (0.86f + 0.28f * SculptNoise.Hash(i, r, 2, seed)));
					Paint.Point(spot, new Vector3(Mathf.Cos(a) * 0.5f, 1f, Mathf.Sin(a) * 0.5f).normalized, new Vector2(a, t), 0.8f + 0.4f * SculptNoise.Hash(i, r, 3, seed));
				}
			}
			for (int r = 0; r < Rings; r++)
			{
				for (int i = 0; i < Round; i++)
				{
					int a = first + r * Round + i, b = first + r * Round + (i + 1) % Round;
					Paint.Three(a, b, b + Round);
					Paint.Three(a, b + Round, a + Round);
				}
			}
			// Coins on it and round it, each caught at another angle by the light.
			for (int i = Mathf.RoundToInt(34f * wide); i > 0; i--)
			{
				float a = random.Range(0f, 6.28f), t = Mathf.Sqrt(random.Value()) * 1.35f, coin = random.Range(0.025f, 0.05f) * thing.Wide;
				Vector3 spot = Lies(at + new Vector3(Mathf.Cos(a) * wide * t, 0f, Mathf.Sin(a) * wide * t));
				spot.y = Mathf.Max(spot.y, at.y + high * Mathf.Max(0f, 1f - t) * (1f - t * 0.3f)) + 0.012f;
				Quaternion turn = Quaternion.Euler(random.Range(-32f, 32f), Turn(random), random.Range(-32f, 32f));
				Dye(Golden, random.Range(0.8f, 1.3f), -1f);
				Paint.Rod(new[] { spot - turn * Vector3.up * 0.004f, spot, spot + turn * Vector3.up * 0.006f, spot + turn * Vector3.up * 0.0061f }, new[] { coin, coin, coin, 0.001f }, 7);
			}
			if (seed % 3 == 0)
			{
				// Something finer in it: a cup.
				Dye(Golden, 1.2f, -1f);
				Vector3 cup = at + new Vector3(wide * 0.3f, high * 0.62f, wide * 0.1f);
				Paint.Rod(new[] { cup, cup + new Vector3(0f, 0.02f, 0f), cup + new Vector3(0f, 0.12f, 0f), cup + new Vector3(0f, 0.15f, 0f), cup + new Vector3(0.01f, 0.2f, 0f), cup + new Vector3(0.01f, 0.28f, 0f) }, new[] { 0.06f, 0.055f, 0.012f, 0.03f, 0.07f, 0.075f }, 10);
			}
		}

		private void Tomb(in Thing thing, DungeonRandom random)
		{
			// Along one of the two sides its corner lies between.
			bool along = random.Chance(0.5f);
			var way = along ? new Vector3(Mathf.Sign(thing.Way.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(thing.Way.z));
			float size = thing.Wide;
			Vector3 at = Lies(thing.At - way * 0.35f);
			Quaternion turn = Quaternion.LookRotation(way);
			Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
			stone.Block(Trim, P(0f, 0.08f, 0f), new Vector3(0.62f, 0.12f, 1.22f) * size, turn, 0.04f);
			stone.Block(Rock, P(0f, 0.5f, 0f), new Vector3(0.48f, 0.34f, 1.08f) * size, turn, 0.03f);
			for (int k = -2; k <= 2; k++)
			{
				for (int hand = -1; hand <= 1; hand += 2)
				{
					stone.Block(Trim, P(hand * 0.49f, 0.5f, k * 0.5f), new Vector3(0.045f, 0.33f, 0.05f) * size, turn, 0.015f);
				}
			}
			// The lid, pushed aside on some.
			bool open = random.Chance(0.35f);
			Quaternion lid = turn * Quaternion.Euler(0f, open ? random.Range(-16f, 16f) : 0f, 0f);
			Vector3 off = open ? new Vector3(0.24f, 0f, 0f) : Vector3.zero;
			stone.Block(Trim, at + turn * ((new Vector3(0f, 0.9f, 0f) + off) * size), new Vector3(0.56f, 0.07f, 1.16f) * size, lid, 0.03f);
			if (!open)
			{
				// Who lies in it, in stone on top.
				stone.Turned(Rock, new[] { P(0f, 1.02f, -0.85f), P(0f, 1.05f, -0.6f), P(0f, 1.08f, 0f), P(0f, 1.1f, 0.4f), P(0f, 1.05f, 0.56f) }, new[] { 0.10f * size, 0.17f * size, 0.21f * size, 0.24f * size, 0.08f * size }, 12);
				stone.Blob(Rock, P(0f, 1.12f, 0.72f), turn, 12, v => v * (0.13f * size));
			}
			stone.Stop(P(0f, 0.5f, 0f), new Vector3(0.6f, 0.52f, 1.2f) * size, turn.eulerAngles.y);
		}

		// ── Hung up ───────────────────────────────────────────────────

		private void Banner(in Thing thing, DungeonRandom random)
		{
			var face = new Face(thing.Wall);
			float high = Mathf.Min(thing.High * 0.72f, random.Range(5.5f, 10f) * thing.Wide), top = thing.High - random.Range(0.8f, 1.8f), wide = random.Range(0.75f, 1.05f) * thing.Wide;
			if (thing.Wall.Walk)
			{
				high = Mathf.Min(high, top - 2.4f);
			}
			float front = Farthest(thing, Mathf.Max(0f, top - high), top) + 0.28f;
			if (high < 2f || front > (thing.Wall.Walk ? 2f : 3.6f))
			{
				return;
			}
			Vector3 pole = face.At(0f, top, front);
			Dye(Golden, 0.45f, -1f);
			Paint.Rod(new[] { pole - face.Right * (wide * 1.2f), pole + face.Right * (wide * 1.2f) }, new[] { 0.05f, 0.05f }, 6);
			Paint.Ball(pole - face.Right * (wide * 1.24f), 0.1f, 8);
			Paint.Ball(pole + face.Right * (wide * 1.24f), 0.1f, 8);
			Cloth(pole, face.Right, face.In, high, wide, Design.Cloth, Golden * 0.7f, thing.Seed, 0.09f);
		}

		private void Drape(in Thing thing, DungeonRandom random)
		{
			float a = random.Range(0f, 6.28f), top = rock.Roof(thing.At);
			var right = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
			Vector3 at = thing.At;
			at.y = Mathf.Abs(top - at.y) < 8f ? top + 0.1f : at.y;
			Cloth(at, right, Vector3.Cross(Vector3.up, right), thing.High, random.Range(1.2f, 2.1f) * thing.Wide, Design.Cloth * random.Range(0.75f, 1.2f), Design.Cloth * 1.5f, thing.Seed, 0.28f);
		}

		/// <summary>A length of cloth that hangs from a line: folds down it, a hem in another colour, its foot torn or pointed.</summary>
		public void Cloth(Vector3 top, Vector3 right, Vector3 out_, float high, float wide, Color colour, Color hem, int seed, float sway)
		{
			const int Across = 10;
			int rows = Mathf.Clamp(Mathf.CeilToInt(high / 0.8f), 5, 24), first = Paint.Positions.Count;
			for (int r = 0; r <= rows; r++)
			{
				float t = (float)r / rows;
				for (int i = 0; i <= Across; i++)
				{
					float u = (float)i / Across * 2f - 1f, fold = Mathf.Sin(u * 7.5f + seed % 7 + t * 0.9f) * (0.05f + 0.05f * t), point = seed % 2 == 0 ? (1f - Mathf.Abs(u)) * 0.1f : SculptNoise.Hash(i, 2, 2, seed) * 0.09f;
					bool edge = i == 0 || i == Across || r == rows || (r == rows - 1 && rows > 8);
					Vector3 at = top + right * (u * wide * (1f - 0.05f * t)) + out_ * fold + Vector3.down * (high * t * (0.9f + point));
					Paint.Colour = Of(edge ? hem : colour, 0.72f + 0.35f * Mathf.Cos(u * 7.5f + seed % 7 + t * 0.9f), sway * t * t);
					Paint.Point(at, (out_ - right * (Mathf.Cos(u * 7.5f + seed % 7 + t * 0.9f) * 0.42f)).normalized, new Vector2(u, t));
				}
			}
			for (int r = 0; r < rows; r++)
			{
				for (int i = 0; i < Across; i++)
				{
					int a = first + r * (Across + 1) + i;
					Paint.Three(a, a + 1, a + Across + 2);
					Paint.Three(a, a + Across + 2, a + Across + 1);
				}
			}
		}

		private void Cage(in Thing thing, DungeonRandom random)
		{
			Chain(thing.At, thing.High, 0.36f, true);
			float wide = random.Range(0.75f, 1.05f) * thing.Wide, high = wide * 2.1f;
			Vector3 foot = thing.At + Vector3.down * (thing.High + high * 1.2f);
			stone.Lathe(Iron, foot - Vector3.up * 0.08f, 12, new[] { new Vector2(0f, wide * 0.96f), new Vector2(0.02f, wide * 1.04f), new Vector2(0.12f, wide * 1.04f), new Vector2(0.14f, wide * 0.96f) });
			stone.Lathe(Iron, foot + Vector3.up * (high * 0.55f), 12, new[] { new Vector2(0f, wide * 1.0f), new Vector2(0.01f, wide * 1.05f), new Vector2(0.09f, wide * 1.05f), new Vector2(0.1f, wide * 1.0f) }, null, 0.8f);
			for (int k = 0; k < 10; k++)
			{
				float a = Mathf.PI * 2f * k / 10f;
				var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
				stone.Turned(Iron, new[] { foot + out_ * wide, foot + out_ * wide + Vector3.up * high * 0.75f, foot + out_ * (wide * 0.62f) + Vector3.up * high * 1.03f, foot + Vector3.up * high * 1.16f }, new[] { 0.035f, 0.035f, 0.035f, 0.035f }, 5);
			}
			stone.Lathe(Iron, foot + Vector3.up * (high * 1.1f), 8, new[] { new Vector2(0f, 0.16f), new Vector2(0.12f, 0.2f), new Vector2(0.24f, 0.06f) });
			if (thing.Seed % 2 == 0)
			{
				Skull(foot + new Vector3(0.1f, 0.05f, 0.2f), Turn(random), 0.17f, random);
			}
		}
	}
}
