using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// The landmarks of the great areas: each to be seen from everywhere in its own.
	public sealed partial class AreaWorks
	{
		private void Landmark(in Thing thing, DungeonRandom random)
		{
			Vector3 at = thing.At;
			float high = thing.High, wide = thing.Wide;
			Quaternion turn = Quaternion.LookRotation(thing.Way, Vector3.up);
			switch (thing.Mark)
			{
				case AreaMark.Colossus:
					King(at, thing.Way, Mathf.Min(high, wide * 5.4f), random, thing.Seed * 3 + 1);
					break;
				case AreaMark.Crystal:
				{
					float tall = Mathf.Min(high * 0.86f, 34f);
					Color colour = Magic;
					Clear.Colour = Of(colour, 1.05f);
					Clear.Crystal(at - Vector3.up, Vector3.up + new Vector3(0.05f, 0f, -0.03f), tall, Mathf.Min(wide * 0.62f, tall * 0.16f), 11f);
					stone.Stop(at - Vector3.up, tall * 0.7f, Mathf.Min(wide * 0.62f, tall * 0.16f), 6);
					Cluster(at, Vector3.up, tall * 0.55f, 2f, random, 9);
					for (int i = 0; i < 10; i++)
					{
						float a = Mathf.PI * 2f * i / 10f, off = wide * random.Range(0.8f, 1f), y = tall * random.Range(0.35f, 0.95f), size = random.Range(0.9f, 2.4f);
						Clear.Pivot = new Vector4(at.x, y + at.y, at.z, (i & 1) == 0 ? 2f : 3f);
						Clear.Axis = new Vector4(0f, 1f, 0f, 0.5f);
						Clear.Colour = Of(colour, 0.9f);
						Vector3 spot = at + new Vector3(Mathf.Cos(a) * off, y, Mathf.Sin(a) * off);
						Clear.Crystal(spot - Vector3.up * (size * 0.4f), Vector3.up, size * 0.6f, size * 0.17f, 20f);
						Clear.Crystal(spot - Vector3.up * (size * 0.35f), Vector3.down, size * 0.5f, size * 0.17f, 20f);
					}
					Clear.Still();
					break;
				}
				case AreaMark.Skull:
					Skull(at, turn, Mathf.Min(high * 0.72f, wide * 1.5f), random);
					break;
				case AreaMark.Sword:
				{
					float tall = Mathf.Min(high - 1f, 40f), broad = Mathf.Min(wide * 0.3f, tall * 0.05f);
					Quaternion lean = turn * Quaternion.Euler(7f, 0f, 5f);
					Vector3 S(float x, float y, float z) => at - Vector3.up * 2f + lean * new Vector3(x, y, z);
					float blade = tall * 0.74f;
					Vector3 inside = S(0f, blade * 0.5f, 0f);
					for (int side = -1; side <= 1; side += 2)
					{
						for (int hand = -1; hand <= 1; hand += 2)
						{
							// Two flats to each edge, a groove down the middle.
							stone.Four(Iron, S(hand * broad, 0f, 0f), S(hand * broad, blade, 0f), S(hand * broad * 0.36f, blade, side * broad * 0.24f), S(hand * broad * 0.36f, 0f, side * broad * 0.24f), inside, 0.8f);
							stone.Four(Iron, S(hand * broad * 0.36f, 0f, side * broad * 0.24f), S(hand * broad * 0.36f, blade, side * broad * 0.24f), S(0f, blade, side * broad * 0.13f), S(0f, 0f, side * broad * 0.13f), inside, 0.6f);
						}
					}
					stone.Block(Trim, S(0f, blade + broad * 0.3f, 0f), new Vector3(broad * 4.6f, broad * 0.36f, broad * 0.55f), lean, broad * 0.12f);
					for (int hand = -1; hand <= 1; hand += 2)
					{
						stone.Blob(Trim, S(hand * broad * 4.8f, blade + broad * 0.3f, 0f), lean, 12, v => v * (broad * 0.62f));
					}
					stone.Turned(Wood, new[] { S(0f, blade + broad * 0.5f, 0f), S(0f, tall * 0.84f, 0f), S(0f, tall * 0.95f, 0f) }, new[] { broad * 0.36f, broad * 0.42f, broad * 0.34f }, 12, (t, a) => 1f);
					stone.Blob(Trim, S(0f, tall * 0.965f, 0f), lean, 14, v => v * (broad * 0.72f));
					break;
				}
				case AreaMark.Orb:
				{
					float size = Mathf.Min(wide * 0.42f, high * 0.2f);
					Vector3 middle = at + Vector3.up * (high * 0.52f);
					Clear.Pivot = new Vector4(middle.x, middle.y, middle.z, 2f);
					Clear.Axis = new Vector4(0f, 1f, 0f, 0.6f);
					Clear.Colour = Of(Magic, 1.9f);
					Clear.Ball(middle, size, 24);
					Clear.Still();
					Hoops(middle, size * 2.3f, thing.Seed, 1.5f);
					Air.Colour = Of(Magic, 1f, 0.3f);
					Air.Beam(middle, at, size * 0.5f, size * 1.1f, 4);
					break;
				}
				case AreaMark.Tree:
					Tree(at, high, wide, random);
					break;
				case AreaMark.Column:
				{
					// What lies below, all the way up to the roof.
					float top = rock.Roof(at + Vector3.up * high) - at.y + 1.2f;
					for (int k = 0; k < 4; k++)
					{
						float a = Mathf.PI * 0.5f * k;
						var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
						Pour(at + Vector3.up * top - out_ * 0.5f, out_, top, wide * (0.42f + 0.1f * (k & 1)), thing.Seed + k);
					}
					break;
				}
				case AreaMark.Portal:
				{
					float size = Mathf.Min(high * 0.38f, wide * 0.95f);
					Vector3 middle = at + Vector3.up * (size * 1.08f);
					int stones = 26;
					for (int i = 0; i < stones; i++)
					{
						Quaternion round = turn * Quaternion.Euler(0f, 0f, 360f * i / stones);
						bool key = i % 13 == 0;
						stone.Block((i & 1) == 0 ? Rock : Trim, middle + round * new Vector3(0f, size, 0f), new Vector3(size * 0.128f, size * (key ? 0.17f : 0.12f), size * (key ? 0.17f : 0.13f)), round, size * 0.02f);
						Lit.Colour = Of(Magic, 1.6f);
						Vector3 spot = middle + round * new Vector3(0f, size, size * 0.135f), back = middle + round * new Vector3(0f, size, -size * 0.135f);
						Sign(spot, round * Vector3.right * (size * 0.03f), round * Vector3.up * (size * 0.035f), spot - turn * Vector3.forward, SculptNoise.Hash(i, 2, 2, thing.Seed));
						Sign(back, round * Vector3.right * (size * 0.03f), round * Vector3.up * (size * 0.035f), back + turn * Vector3.forward, SculptNoise.Hash(i, 2, 3, thing.Seed));
					}
					stone.Block(Rock, at - Vector3.up * 0.4f, new Vector3(size * 0.62f, size * 0.12f + 0.4f, size * 0.34f), turn, 0.1f);
					// The veil in it.
					Air.Colour = Of(Magic, 1.3f, 0.95f);
					Air.Pivot = new Vector4(middle.x, middle.y, middle.z, 5f);
					Vector3 axis = turn * Vector3.forward;
					Air.Axis = new Vector4(axis.x, axis.y, axis.z, 0f);
					const int Parts = 32;
					int hub = Air.Point(middle, axis, new Vector2(0.5f, 0.5f));
					for (int i = 0; i <= Parts; i++)
					{
						float a = Mathf.PI * 2f * i / Parts;
						Air.Point(middle + turn * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (size * 0.9f), axis, new Vector2(0.5f + 0.32f * Mathf.Cos(a), 0.5f + 0.32f * Mathf.Sin(a)));
						if (i > 0)
						{
							Air.Three(hub, hub + i, hub + i + 1);
						}
					}
					Air.Still();
					break;
				}
				case AreaMark.Pyramid:
				{
					float size = Mathf.Min(wide * 0.95f, high * 0.62f);
					Vector3 middle = at + Vector3.up * (high * 0.56f);
					const int Steps = 9;
					for (int i = 0; i < Steps; i++)
					{
						float t = (float)i / Steps, half = size * (1f - t);
						stone.Block((i & 1) == 0 ? Rock : Trim, middle - Vector3.up * (t * size * 1.25f), new Vector3(half, size * 0.075f, half), turn, 0.08f);
						if (i % 2 == 1)
						{
							Lit.Colour = Of(Magic, 1.3f);
							Lit.Block(middle - Vector3.up * (t * size * 1.25f + size * 0.07f), new Vector3(half * 0.97f, size * 0.012f, half * 0.97f), turn);
						}
					}
					stone.Block(Trim, middle + Vector3.up * (size * 0.12f), new Vector3(size * 0.8f, size * 0.06f, size * 0.8f), turn, 0.08f);
					Clear.Colour = Of(Magic, 1.8f);
					Clear.Crystal(middle - Vector3.up * (size * 1.12f), Vector3.down, size * 0.4f, size * 0.09f, 45f, 4);
					Air.Colour = Of(Magic, 1f, 0.4f);
					Air.Beam(middle - Vector3.up * (size * 1.4f), at, size * 0.05f, size * 0.42f, 4);
					break;
				}
				case AreaMark.Bell:
				{
					float size = Mathf.Min(wide * 0.8f, high * 0.32f);
					Vector3 foot = at + Vector3.up * (high * 0.35f);
					stone.Lathe(Iron, foot, 32, new[] { new Vector2(0f, 0.94f), new Vector2(0.05f, 1f), new Vector2(0.16f, 0.93f), new Vector2(0.4f, 0.74f), new Vector2(0.8f, 0.62f), new Vector2(1.15f, 0.55f), new Vector2(1.35f, 0.42f), new Vector2(1.45f, 0.2f), new Vector2(1.47f, 0.02f) }.Scaled(size), null, 0.7f);
					stone.Lathe(Iron, foot + Vector3.up * (size * 0.3f), 32, new[] { new Vector2(0f, 0.80f), new Vector2(0.03f, 0.86f), new Vector2(0.09f, 0.85f), new Vector2(0.12f, 0.76f) }.Scaled(size));
					stone.Turned(Iron, new[] { foot + Vector3.up * (size * 0.9f), foot + Vector3.up * (size * 0.12f), foot - Vector3.up * (size * 0.05f), foot - Vector3.up * (size * 0.2f) }, new[] { size * 0.04f, size * 0.055f, size * 0.15f, size * 0.08f }, 12);
					for (int k = 0; k < 4; k++)
					{
						float a = Mathf.PI * 0.5f * k + 0.4f;
						Vector3 on = foot + new Vector3(Mathf.Cos(a) * size * 0.3f, size * 1.4f, Mathf.Sin(a) * size * 0.3f);
						Chain(new Vector3(on.x, at.y + high, on.z), at.y + high - on.y, 0.9f, true);
					}
					break;
				}
				case AreaMark.Hourglass:
				{
					float tall = Mathf.Min(high * 0.72f, wide * 3f), size = tall * 0.24f;
					Vector3 foot = at + Vector3.up * (high * 0.1f);
					for (int end = 0; end < 2; end++)
					{
						Vector3 plate = foot + Vector3.up * (end * tall);
						stone.Lathe(Trim, plate - Vector3.up * (tall * 0.03f), 24, new[] { new Vector2(0f, size * 1.25f), new Vector2(tall * 0.012f, size * 1.36f), new Vector2(tall * 0.048f, size * 1.36f), new Vector2(tall * 0.06f, size * 1.25f) });
					}
					for (int k = 0; k < 4; k++)
					{
						float a = Mathf.PI * 0.5f * k + 0.785f;
						stone.Lathe(Iron, foot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (size * 1.18f), 10, new[] { new Vector2(0f, size * 0.1f), new Vector2(tall * 0.1f, size * 0.07f), new Vector2(tall * 0.48f, size * 0.06f), new Vector2(tall * 0.5f, size * 0.11f), new Vector2(tall * 0.52f, size * 0.06f), new Vector2(tall * 0.9f, size * 0.07f), new Vector2(tall, size * 0.1f) });
					}
					// Light in it: a heap below, a funnel above, a thread between.
					Color colour = Magic;
					Clear.Colour = Of(colour, 1.3f);
					Cone(Clear, foot + Vector3.up * (tall * 0.03f), Vector3.up, tall * 0.24f, size);
					Cone(Clear, foot + Vector3.up * (tall * 0.74f), Vector3.down, tall * 0.22f, size * 0.92f);
					Air.Colour = Of(colour, 1.6f, 0.9f);
					Air.Beam(foot + Vector3.up * (tall * 0.54f), foot + Vector3.up * (tall * 0.2f), size * 0.06f, size * 0.1f, 3);
					Air.Colour = Of(colour, 0.5f, 0.16f);
					Air.Beam(foot + Vector3.up * (tall * 0.5f), foot, size * 0.1f, size * 1.05f, 6);
					Air.Beam(foot + Vector3.up * (tall * 0.5f), foot + Vector3.up * tall, size * 0.1f, size * 1.05f, 6);
					break;
				}
				case AreaMark.Anvil:
				{
					float size = Mathf.Min(wide * 0.8f, high * 0.3f);
					Vector3 A(float x, float y, float z) => at + turn * new Vector3(x * size, y * size, z * size);
					stone.Block(Rock, A(0f, 0.15f, 0f), new Vector3(0.8f, 0.35f, 0.55f) * size, turn, size * 0.06f);
					stone.Block(Iron, A(0f, 0.62f, 0f), new Vector3(0.55f, 0.14f, 0.36f) * size, turn, size * 0.05f);
					stone.Block(Iron, A(0f, 0.9f, 0f), new Vector3(0.33f, 0.2f, 0.22f) * size, turn, size * 0.05f);
					stone.Block(Iron, A(0.05f, 1.27f, 0f), new Vector3(0.72f, 0.19f, 0.32f) * size, turn, size * 0.04f);
					stone.Turned(Iron, new[] { A(-0.6f, 1.27f, 0f), A(-0.95f, 1.3f, 0f), A(-1.35f, 1.38f, 0f) }, new[] { size * 0.22f, size * 0.15f, size * 0.015f }, 14);
					// The iron that is being forged, and the hammer over it.
					Lit.Colour = new Vector4(3.4f, 1.1f, 0.2f, 1f);
					Lit.Block(A(0.1f, 1.5f, 0f), new Vector3(0.34f, 0.05f, 0.1f) * size, turn * Quaternion.Euler(0f, 24f, 0f));
					Quaternion lean = turn * Quaternion.Euler(0f, 0f, -24f);
					Vector3 head = A(0.35f, 2.35f, 0f);
					stone.Block(Iron, head, new Vector3(0.24f, 0.4f, 0.24f) * size, lean, size * 0.06f);
					stone.Block(Trim, head, new Vector3(0.27f, 0.1f, 0.27f) * size, lean, size * 0.03f);
					stone.Turned(Wood, new[] { head, head + lean * new Vector3(1.0f, 0f, 0f) * size, head + lean * new Vector3(2.0f, 0.04f, 0f) * size }, new[] { size * 0.075f, size * 0.07f, size * 0.09f }, 10);
					Chain(new Vector3(head.x, at.y + high, head.z), at.y + high - head.y - size * 0.35f, 0.8f, true);
					break;
				}
				case AreaMark.Tower:
				{
					float tall = Mathf.Min(high * 0.72f, wide * 4.2f), size = Mathf.Min(wide * 0.7f, tall * 0.2f);
					Vector3 foot = at + Vector3.up * (high * 0.94f - tall);
					int own = thing.Seed;
					stone.Lathe(Rock, foot, 12, new[] { new Vector2(0f, 0.02f * size), new Vector2(tall * 0.1f, size * 0.42f), new Vector2(tall * 0.2f, size * 1.12f), new Vector2(tall * 0.23f, size * 1.16f) }, (t, a) => 0.9f + 0.2f * SculptNoise.Hash((int)(a * 12f), (int)(t * 4f), 1, own), 0.55f);
					stone.Lathe(Trim, foot + Vector3.up * (tall * 0.23f), 12, new[] { new Vector2(0f, size * 1.2f), new Vector2(tall * 0.02f, size * 1.2f), new Vector2(tall * 0.025f, size) });
					stone.Lathe(Rock, foot + Vector3.up * (tall * 0.25f), 12, new[] { new Vector2(0f, size * 0.98f), new Vector2(tall * 0.42f, size * 0.86f) });
					stone.Lathe(Trim, foot + Vector3.up * (tall * 0.66f), 12, new[] { new Vector2(0f, size * 0.86f), new Vector2(tall * 0.03f, size * 1.14f), new Vector2(tall * 0.07f, size * 1.14f), new Vector2(tall * 0.075f, size * 0.95f) });
					stone.Lathe(Roof, foot + Vector3.up * (tall * 0.735f), 12, new[] { new Vector2(0f, size * 1.2f), new Vector2(tall * 0.05f, size * 0.86f), new Vector2(tall * 0.14f, size * 0.42f), new Vector2(tall * 0.265f, size * 0.03f) });
					for (int k = 0; k < 6; k++)
					{
						Quaternion round = Quaternion.Euler(0f, 60f * k + 15f, 0f);
						Vector3 out_ = round * Vector3.forward;
						for (int level = 0; level < 4; level++)
						{
							float y = tall * (0.31f + 0.09f * level), r = size * (0.985f - 0.045f * level);
							if (SculptNoise.Hash(k, level, 4, thing.Seed) < 0.35f)
							{
								continue;
							}
							Vector3 spot = foot + Vector3.up * y + out_ * (r * 0.985f);
							stone.Block(Trim, spot, new Vector3(size * 0.13f, tall * 0.026f, size * 0.04f), round, 0.02f);
							Lit.Colour = Window;
							Lit.Block(spot + out_ * (size * 0.022f), new Vector3(size * 0.085f, tall * 0.02f, size * 0.025f), round);
						}
						Chain(new Vector3(foot.x + out_.x * size, at.y + high, foot.z + out_.z * size), at.y + high - foot.y - tall * 0.73f, 0.8f, true);
					}
					break;
				}
			}
		}

		/// <summary>A cone of light with a soft edge, for sand that shines.</summary>
		private static void Cone(GlowMesh into, Vector3 foot, Vector3 way, float high, float wide)
		{
			const int Parts = 20;
			for (int i = 0; i < Parts; i++)
			{
				float a = Mathf.PI * 2f * i / Parts, b = Mathf.PI * 2f * (i + 1) / Parts;
				Vector3 p = foot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * wide, q = foot + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * wide, tip = foot + way * high;
				into.Four(p, q, tip + (q - foot) * 0.03f, tip + (p - foot) * 0.03f, foot + way * (high * 0.2f), 0.7f, 1.2f);
			}
		}

		private void Skull(Vector3 at, Quaternion turn, float size, DungeonRandom random)
		{
			Vector3 P(float x, float y, float z) => at + turn * new Vector3(x * size, y * size, z * size);
			// A beast's: long in the snout, horned.
			Vector3 middle = P(0f, 0.62f, -0.25f);
			stone.Blob(Trim, middle, turn, 44, v =>
			{
				float front = Mathf.Clamp01(v.z), snout = Mathf.Pow(front, 2.2f);
				float x = v.x * Mathf.Lerp(0.46f, 0.27f, front), y = v.y * Mathf.Lerp(0.42f, 0.27f, front) - snout * 0.16f, z = v.z * (v.z > 0f ? 1.05f : 0.5f);
				float eye = Mathf.Exp(-((Mathf.Abs(v.x) - 0.62f) * (Mathf.Abs(v.x) - 0.62f) * 34f + (v.y - 0.16f) * (v.y - 0.16f) * 40f)) * (v.z > 0f ? 1f : 0f);
				float brow = Mathf.Exp(-((Mathf.Abs(v.x) - 0.55f) * (Mathf.Abs(v.x) - 0.55f) * 12f + (v.y - 0.44f) * (v.y - 0.44f) * 60f)) * (v.z > 0f ? 1f : 0f);
				float nose = Mathf.Exp(-((Mathf.Abs(v.x) - 0.14f) * (Mathf.Abs(v.x) - 0.14f) * 160f + (v.y - 0.1f) * (v.y - 0.1f) * 60f)) * Mathf.Clamp01((v.z - 0.85f) * 8f);
				float cheek = Mathf.Exp(-((Mathf.Abs(v.x) - 0.85f) * (Mathf.Abs(v.x) - 0.85f) * 20f + (v.y + 0.25f) * (v.y + 0.25f) * 30f));
				x += Mathf.Sign(v.x) * (0.06f * cheek - 0.16f * eye);
				z += 0.09f * brow - 0.30f * eye - 0.18f * nose;
				return new Vector3(x, y + 0.05f * brow, z) * size;
			}, v => v.z > 0f && Mathf.Abs(Mathf.Abs(v.x) - 0.62f) < 0.2f && Mathf.Abs(v.y - 0.16f) < 0.18f ? 0.16f : 0.92f);
			// The jaw under it, open.
			for (int hand = -1; hand <= 1; hand += 2)
			{
				stone.Turned(Trim, new[] { P(hand * 0.40f, 0.42f, -0.4f), P(hand * 0.38f, 0.1f, -0.2f), P(hand * 0.28f, 0.02f, 0.35f), P(hand * 0.05f, 0.03f, 0.72f) }, new[] { 0.07f * size, 0.09f * size, 0.075f * size, 0.06f * size }, 10);
				// Horns, back and up and round.
				var line = new Vector3[9];
				var widths = new float[9];
				for (int k = 0; k < 9; k++)
				{
					float t = k / 8f, a = t * 2.6f;
					line[k] = P(hand * (0.36f + 0.62f * Mathf.Sin(a * 0.8f)), 0.92f + 0.42f * Mathf.Sin(a) + t * 0.15f, -0.42f - 0.34f * (1f - Mathf.Cos(a)) + 0.45f * t * t);
					widths[k] = Mathf.Lerp(0.15f, 0.008f, Mathf.Pow(t, 0.9f)) * size;
				}
				stone.Turned(Iron, line, widths, 14, (t, a) => 1f + 0.07f * Mathf.Sin(t * 70f), 0.8f);
				for (int k = 0; k < 7; k++)
				{
					float t = k / 6f, long_ = k == 5 ? 0.19f : 0.075f + 0.02f * random.Value();
					Vector3 root = P(hand * Mathf.Lerp(0.235f, 0.10f, t * t), 0.40f - 0.10f * t, Mathf.Lerp(-0.05f, 0.68f, t)), low = P(hand * Mathf.Lerp(0.27f, 0.07f, t * t), 0.09f, Mathf.Lerp(0.05f, 0.68f, t));
					stone.Turned(Trim, new[] { root, root - Vector3.up * (long_ * 0.6f * size), root - Vector3.up * (long_ * size) + turn * Vector3.back * (0.02f * size) }, new[] { 0.032f * size, 0.022f * size, 0.002f * size }, 6);
					stone.Turned(Trim, new[] { low, low + Vector3.up * (0.05f * size), low + Vector3.up * (0.09f * size) }, new[] { 0.028f * size, 0.02f * size, 0.002f * size }, 6);
				}
				Clear.Colour = Of(Magic, 2.1f);
				Clear.Ball(P(hand * 0.21f, 0.68f, 0.18f), 0.055f * size, 12);
			}
		}

		private void Tree(Vector3 at, float high, float wide, DungeonRandom random)
		{
			float trunk = Mathf.Min(wide * 0.36f, high * 0.085f), fork = high * 0.46f;
			int seed = random.Range(0, 9999);
			var line = new Vector3[9];
			var widths = new float[9];
			for (int k = 0; k < 9; k++)
			{
				float t = k / 8f;
				line[k] = at + new Vector3(Mathf.Sin(t * 4f + seed) * trunk * 0.4f * t, fork * t - 1.5f, Mathf.Cos(t * 3f + seed) * trunk * 0.4f * t);
				widths[k] = trunk * (1f - 0.25f * t + 1.1f * Mathf.Pow(1f - t, 5f));
			}
			stone.Turned(Wood, line, widths, 22, (t, a) => 1f + 0.10f * Mathf.Sin(a * 6.283f * 7f + t * 3f) + 0.05f * Mathf.Sin(a * 6.283f * 13f - t * 5f), 0.6f);
			for (int k = 0; k < 7; k++)
			{
				float a = Mathf.PI * 2f * (k + random.Range(-0.2f, 0.2f)) / 7f;
				var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
				Branch(Wood, at + Vector3.up * (high * 0.05f) + out_ * (trunk * 0.7f), (out_ + Vector3.down * 0.5f).normalized, wide * 0.8f, trunk * 0.42f, random, 1, Vector3.down);
			}
			Color colour = Magic;
			for (int k = 0; k < 8; k++)
			{
				float a = Mathf.PI * 2f * (k + random.Range(-0.25f, 0.25f)) / 8f, long_ = random.Range(0.75f, 1f) * wide * 1.15f;
				var out_ = new Vector3(Mathf.Cos(a), random.Range(0.5f, 1.3f), Mathf.Sin(a));
				Branch(Wood, line[8] - Vector3.up * (random.Range(0f, 0.25f) * fork), out_.normalized, long_, trunk * 0.4f, random, 2, Vector3.up * 0.5f, 0.1f);
				// The leaves: clouds of them, with fruit that shines.
				for (int c = 0; c < 4; c++)
				{
					float t = random.Range(0.5f, 1.05f), size = random.Range(0.13f, 0.23f) * wide;
					Vector3 spot = line[8] + out_.normalized * (long_ * t) + new Vector3(random.Range(-1f, 1f), random.Range(-0.3f, 0.8f), random.Range(-1f, 1f)) * (wide * 0.15f);
					stone.Stone(Ground, spot, new Vector3(size, size * 0.62f, size), Turn(random), seed + k * 9 + c, 0.45f);
					Lit.Colour = Of(colour, 1.5f);
					for (int f = 0; f < 3; f++)
					{
						Vector3 fruit = spot + new Vector3(random.Range(-0.8f, 0.8f) * size, -size * random.Range(0.5f, 0.9f), random.Range(-0.8f, 0.8f) * size);
						Lit.Ball(fruit, 0.16f, 6);
					}
				}
			}
		}
	}
}
