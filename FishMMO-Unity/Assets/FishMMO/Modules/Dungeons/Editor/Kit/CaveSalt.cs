#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A cave in a bed of salt: cubes grown out of its walls and roof, square to each other however large they are.</summary>
	internal sealed class CaveSalt : CaveShape
	{
		private const DungeonSurface Crust = DungeonSurface.Trim;

		public override KitShape Shape => KitShape.Salt;
		public override string Name => "Salt";
		public override float Crease => 40f;
		public override string[] Walls => new[] { "Beds", "Cubes", "Steps", "Druse" };
		public override string[] Roofs => new[] { "Cubes", "Beds" };
		public override int PillarSides => 8;
		public override int RoofTriangles => 60;
		public override int WallTriangles(int kind) => 74;

		// ── Cubes ─────────────────────────────────────────────────────

		private const int Most = 11;

		/// <summary>The cubes on a wall by number: the middle of the front, half the width of one, and how far it stands out.</summary>
		private static bool At(int kind, int i, int seed, in BuiltWalls.Height height, out Vector2 middle, out Vector2 half, out float front)
		{
			float a = CaveRock.Hash(i, 1, seed), b = CaveRock.Hash(i, 2, seed), c = CaveRock.Hash(i, 3, seed), d = CaveRock.Hash(i, 4, seed);
			middle = half = default;
			front = 0f;
			bool there;
			switch (kind)
			{
				case 0:
				case 1:
					// Over one's head, and at the wall's foot on both sides of where a torch hangs.
					bool low = i % 2 == 0;
					float size = Mathf.Lerp(0.14f, kind == 0 ? 0.3f : 0.46f, a * a);
					middle = low ? new Vector2((c < 0.5f ? -1f : 1f) * Mathf.Lerp(1.05f, 1.95f, b), Mathf.Lerp(0.1f, 1.3f, d)) : new Vector2(Mathf.Lerp(-1.9f, 1.9f, b), Mathf.Lerp(2.95f, 3.7f, d));
					half = Vector2.one * size;
					front = Mathf.Lerp(0.6f, low ? 0.69f : 0.82f, c);
					there = i < (kind == 0 ? 5 : 9);
					break;
				case 2:
					// Stacked like steps that nobody cut.
					middle.x = Mathf.Lerp(-1.9f, 1.9f, (i + 0.3f + 0.4f * b) / 7f);
					half = new Vector2(Mathf.Lerp(0.28f, 0.5f, a), Mathf.Lerp(0.2f, 0.95f, c * c));
					middle.y = half.y - 0.15f;
					front = Mathf.Lerp(0.82f, 1.18f, d) - (half.y > 0.5f ? 0.2f : 0f);
					there = i < 7 && height.Foot;
					break;
				default:
					// Grown into a hollow, small ones round large ones.
					float turn = i * 2.4f, away = 0.35f + 0.28f * Mathf.Sqrt(i) * 1.35f;
					middle = new Vector2(Mathf.Cos(turn) * away * 1.15f, 1.75f + Mathf.Sin(turn) * away * 0.95f);
					half = Vector2.one * Mathf.Lerp(0.2f, 0.48f, a * (1f - i / 14f));
					front = Mathf.Lerp(0.6f, 1.12f, c);
					there = true;
					break;
			}
			return there && middle.y - half.y > (height.Foot ? -0.3f : 0.25f) && middle.y + half.y < (height.Crown ? CaveRock.Under - 0.3f : CaveRock.Storey - 0.25f);
		}

		/// <summary>Beds one after the other, as the sea dried up: straight, and each a little farther out or back.</summary>
		public override float Behind(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float v = y / 0.55f + 0.25f * CaveRock.Noise(x * 0.4f, 1f, seed), k = Mathf.Floor(v);
			float bed = Mathf.Lerp(CaveRock.Hash((int)k + 40, 3, seed), CaveRock.Hash((int)k + 41, 3, seed), CaveRock.Smooth(0.7f, 1f, v - k));
			return 0.28f * bed + 0.14f * (CaveRock.Noise(x * 0.5f, y * 0.3f, seed) - 0.5f) - (kind == 3 ? 0.3f : 0.2f);
		}

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float front = Behind(kind, x, y, seed, height);
			for (int i = 0; i < Most; i++)
			{
				if (At(kind, i, seed, height, out Vector2 middle, out Vector2 half, out float out_) && Mathf.Abs(x - middle.x) < half.x && Mathf.Abs(y - middle.y) < half.y)
				{
					front = Mathf.Max(front, out_ - 0.52f - CaveWalls.Lean(y, height));
				}
			}
			return front;
		}

		public override float Plain(float x, float y, int seed, in BuiltWalls.Height height) => Behind(0, x, y, seed, height);

		public override void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
			for (int i = 0; i < Most && !m.Far; i++)
			{
				if (At(kind, i, seed, height, out Vector2 middle, out Vector2 half, out float front))
				{
					m.Block(Crust, new Vector3(middle.x - half.x, middle.y - half.y, -front), new Vector3(middle.x + half.x, middle.y + half.y, -0.2f), 0f, Mason.Faces.All & ~Mason.Faces.Back);
				}
			}
		}

		public override void DressPost(Mason m, in BuiltWalls.Height height)
		{
			if (height.Foot && !m.Far)
			{
				float size = m.Random.Range(0.55f, 0.75f), high = m.Random.Range(0.4f, 1f);
				m.Block(Crust, new Vector3(-0.9f, -0.1f, -0.9f), new Vector3(-0.9f + size, high, -0.9f + size), 0f, Mason.Faces.All & ~Mason.Faces.Below);
				m.Block(Crust, new Vector3(-0.82f, 2.9f, -0.82f), new Vector3(-0.25f, 3.5f, -0.25f), 0f);
			}
		}

		// ── Roofs and pillars ─────────────────────────────────────────

		public override float Roof(int kind, float x, float z, int seed)
		{
			// Broken out bed by bed, square.
			float step = Mathf.Max(Mathf.Abs(x + 0.2f), Mathf.Abs(z)) / 0.55f, k = Mathf.Floor(step);
			return kind == 0 ? 0.3f - 0.25f * CaveRock.Noise(x * 0.6f, z * 0.6f, seed) : 0.42f - 0.15f * (k + CaveRock.Smooth(0.75f, 1f, step - k));
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			int count = kind == 0 ? 9 : 4;
			for (int i = 0; i < count; i++)
			{
				float x = m.Random.Range(-1.6f, 1.6f), z = m.Random.Range(-1.6f, 1.6f), size = m.Random.Range(0.12f, 0.46f), down = m.Random.Range(0.5f, 1f);
				float low = Mathf.Max(3.38f, on(x, z).y - size * down);
				if (!m.Far)
				{
					m.Block(Crust, new Vector3(x - size, low, z - size), new Vector3(x + size, 4.8f, z + size), 0f, Mason.Faces.All & ~Mason.Faces.Over);
				}
			}
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			// Square, and square to the hall.
			float a = u / 3.6f * Mathf.PI * 2f, r = 0.46f / Mathf.Max(Mathf.Abs(Mathf.Cos(a)), Mathf.Abs(Mathf.Sin(a)));
			return Mathf.Min(0.66f, r);
		}

		public override void DressPillar(Mason m, int kind, in BuiltWalls.Height height)
		{
			float y = height.Foot ? -0.1f : 0.5f;
			for (int i = 0; i < 7 && !m.Far; i++)
			{
				// Cubes through cubes, up its whole height.
				float size = m.Random.Range(0.36f, 0.56f), x = m.Random.Range(-0.14f, 0.14f), z = m.Random.Range(-0.14f, 0.14f), high = y + size * m.Random.Range(0.9f, 1.5f);
				if (high < (height.Crown ? CaveRock.Under - 0.1f : CaveRock.Storey - 0.4f))
				{
					m.Block(Crust, new Vector3(x - size, y, z - size), new Vector3(x + size, high, z + size), 0f);
				}
				y = high + m.Random.Range(0f, 0.35f);
			}
		}
	}
}
#endif
