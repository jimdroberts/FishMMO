#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A cave in a reef: heads of coral grown over and into each other, plates, vases, antlers and fans on them.</summary>
	internal sealed class CaveCoral : CaveShape
	{
		private const DungeonSurface Twigs = DungeonSurface.Trim, Heads = DungeonSurface.Wall;

		public override KitShape Shape => KitShape.Coral;
		public override string Name => "Coral";
		public override float Crease => 85f;
		public override string[] Walls => new[] { "Heads", "Knobs", "Plates", "Garden", "Grotto" };
		public override string[] Roofs => new[] { "Knobs", "Dome", "Hanging" };
		public override string[] Grounds => new[] { "Rippled", "Drifted" };
		public override int Pillars => 2;
		public override int WallTriangles(int kind) => 72;
		public override int RoofTriangles => 74;

		/// <summary>Heads of coral on a wall, and between them how far one looks into the reef.</summary>
		private static float Reef(float x, float y, int seed, float size, float out_)
		{
			return out_ * CaveShapes.Heads(x, y, size, seed) + 0.14f * (CaveRock.Noise(x * 0.5f, y * 0.45f, seed + 7) - 0.5f);
		}

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			switch (kind)
			{
				case 0:
					return Reef(x, y, seed, 1.5f, 0.5f) - 0.3f;
				case 1:
					return Reef(x, y, seed, 1.05f, 0.5f) - 0.3f;
				case 2:
					return Reef(x, y, seed, 1.7f, 0.55f) - 0.3f;
				case 3:
					// A bank at its foot, where most of it grows.
					return Reef(x, y, seed, 1.4f, 0.62f) - 0.32f + (height.Foot ? 0.42f * CaveRock.Smooth(1.1f, 0.35f, y) : 0f);
				default:
					// Holes one could hide in.
					float pit = CaveRock.Smooth(0.5f, 0.62f, CaveRock.Noise(x * 0.85f + 4f, y * 0.85f, seed + 2));
					return Reef(x, y, seed, 1.3f, 0.7f) - 0.1f - 0.5f * pit;
			}
		}

		public override float Roof(int kind, float x, float z, int seed)
		{
			float heads = CaveShapes.Heads(x, z, kind == 0 ? 1.4f : 1.7f, seed), dome = Mathf.Clamp01(1f - (x * x + z * z) / 8f);
			return kind == 1 ? 0.55f * dome - 0.6f * heads : 0.36f - 0.95f * heads;
		}

		public override float Ground(int kind, float x, float z, int seed)
		{
			// Sand as the swell has left it.
			float along = x + 0.4f * z + 0.8f * CaveRock.Noise(x * 0.5f, z * 0.5f, seed);
			return kind == 0 ? 0.045f * Mathf.Sin(along * 5.2f) : 0.17f * (CaveRock.Noise(x * 0.7f, z * 0.7f, seed) - 0.5f);
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			float heads = CavePosts.Round(v => CaveShapes.Heads(v, y, 0.95f, seed), u, 3.6f);
			// One grown up from the ground like a mushroom, one a stack of heads.
			float r = kind == 0 ? 0.3f + 0.36f * heads : 0.3f + 0.55f * heads;
			r += height.Foot ? 0.16f * CaveRock.Smooth(1f, 0f, y) : 0f;
			return r + (height.Crown ? 0.36f * CaveRock.Smooth(1.6f, 0.4f, CaveRock.Under - y) : 0f);
		}

		public override void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
			float side = m.Random.Chance(0.5f) ? 1f : -1f;
			if (kind < 2)
			{
				// Over one's head, and low down at both sides: never where a torch hangs or furniture stands.
				for (int i = 0; i < 5; i++)
				{
					bool low = i > 3;
					float x = low ? side * (i == 4 ? 1.7f : -1.75f) : side * Mathf.Lerp(-1.8f, 1.8f, (i + m.Random.Range(0.2f, 0.8f)) / 4f), y = low ? m.Random.Range(0.1f, 0.9f) : m.Random.Range(2.75f, 3.7f), size = m.Random.Range(0.3f, 0.5f), turn = m.Random.Range(0f, 6f);
					Vector3 at = on(x, y);
					if (i == 1 + kind)
					{
						CaveGrowth.Antlers(m, Twigs, new Vector3(x, y, Mathf.Max(at.z + 0.1f, -0.52f)), new Vector3(0f, 1f, -0.1f), 0.28f, 3, turn);
					}
					else if (i == 0 || i == 3)
					{
						CaveGrowth.Plate(m, Twigs, new Vector3(at.x, at.y, Mathf.Max(at.z, -0.82f + size)), size, turn);
					}
					else
					{
						float room = (low ? 0.68f : 0.82f) - 0.32f;
						CaveGrowth.Dome(m, Heads, new Vector3(x, y, -0.32f), new Vector3(0f, 0.1f, -1f), size, room, turn);
					}
				}
			}
			else
			{
				for (int i = 0; i < 2; i++)
				{
					float x = m.Random.Range(-1.9f, 1.9f), y = i < 1 && height.Foot ? m.Random.Range(0f, 0.7f) : m.Random.Range(1f, 3.7f), size = m.Random.Range(0.32f, 0.6f), turn = m.Random.Range(0f, 6f);
					CaveGrowth.Dome(m, Heads, new Vector3(x, Mathf.Max(y, size * 1.1f - 0.25f), Mathf.Max(on(x, y).z + 0.12f, -1.14f + size)), new Vector3(0f, 0.25f, -1f), size, size, turn);
				}
			}
			if (kind == 2 || kind == 4)
			{
				int stacks = kind == 2 ? 3 : 2;
				for (int i = 0; i < stacks; i++)
				{
					float x = Mathf.Lerp(-1.75f, 1.75f, (i + 0.5f) / stacks) + m.Random.Range(-0.25f, 0.25f), y = (i % 2 == 0 ? 0.5f : 1.5f) + m.Random.Range(0f, 0.5f), r = m.Random.Range(0.55f, 0.8f), turn = m.Random.Range(0f, 6f);
					for (int k = 0; k < 3 - i % 2; k++)
					{
						// One over the other, each smaller. None reaches farther than a wall may.
						r = Mathf.Min(r, 2.45f - Mathf.Abs(x));
						CaveGrowth.Plate(m, Twigs, new Vector3(x, y, Mathf.Max(on(x, y).z - r * 0.35f, -1.2f + r)), r, turn + k);
						x += r * 0.35f * (k % 2 == 0 ? side : -side);
						y += r * 0.75f;
						r *= 0.78f;
					}
				}
			}
			if (kind == 3 && height.Foot)
			{
				for (int i = 0; i < 4; i++)
				{
					float x = side * 1.25f + m.Random.Range(-0.6f, 0.6f), length = m.Random.Range(0.5f, 1.35f), r = m.Random.Range(0.1f, 0.18f), lean = m.Random.Range(-0.25f, 0.25f), out_ = m.Random.Range(-0.1f, 0.1f);
					CaveGrowth.Tube(m, Twigs, new Vector3(x, 0.2f, Mathf.Max(on(x, 0.3f).z, -0.95f) + 0.1f + out_), new Vector3(lean, 1f, -0.06f), length, r);
				}
				for (int i = 0; i < 3; i++)
				{
					float x = side * (-0.1f - i * 0.8f) + m.Random.Range(-0.2f, 0.2f), size = m.Random.Range(0.8f, 1.5f), turn = m.Random.Range(-0.5f, 0.5f), room = 2.4f - size * 0.95f;
					x = Mathf.Clamp(x, -room, room);
					CaveGrowth.Fan(m, Twigs, new Vector3(x, 0.3f, Mathf.Max(on(x, 0.4f).z, -0.9f) + 0.06f), new Vector3(turn * 0.4f, 1f, -0.08f), new Vector3(1f, 0f, turn * 0.5f), size);
				}
			}
			if (kind > 2)
			{
				for (int i = 0; i < 2; i++)
				{
					float x = side * (i * 1.9f - 0.9f) + m.Random.Range(-0.3f, 0.3f), y = m.Random.Range(2.2f, 3.4f), turn = m.Random.Range(0f, 6f);
					CaveGrowth.Antlers(m, Twigs, new Vector3(x, y, Mathf.Max(on(x, y).z + 0.18f, -0.72f)), new Vector3(0f, 0.8f, -0.45f), 0.4f, 3, turn);
				}
			}
		}

		public override void DressPost(Mason m, in BuiltWalls.Height height)
		{
			if (height.Foot)
			{
				float turn = m.Random.Range(0f, 6f);
				CaveGrowth.Plate(m, Twigs, new Vector3(-0.5f, 2.7f, -0.42f), 0.42f, turn);
				CaveGrowth.Dome(m, Heads, new Vector3(-0.34f, 0.14f, -0.34f), new Vector3(-0.6f, 0.25f, -0.6f), 0.42f, 0.44f, turn);
			}
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			int groups = kind == 2 ? 2 : kind == 0 ? 1 : 0;
			for (int i = 0; i < groups; i++)
			{
				float cx = m.Random.Range(-1.4f, 1.4f), cz = m.Random.Range(-1.4f, 1.4f);
				for (int k = 0; k < 3; k++)
				{
					float a = k * 2.1f + i, x = cx + 0.2f * Mathf.Cos(a), z = cz + 0.2f * Mathf.Sin(a), size = m.Random.Range(0.4f, 0.95f), r = m.Random.Range(0.08f, 0.14f);
					Vector3 at = on(x, z);
					float length = Mathf.Min(size, (at.y - 3.42f) * 0.92f);
					if (length > 0.2f)
					{
						CaveGrowth.Tube(m, Twigs, at + Vector3.up * 0.3f, new Vector3(0.4f * Mathf.Cos(a), -1f, 0.4f * Mathf.Sin(a)), length, r);
					}
				}
			}
		}

		public override void DressGround(Mason m, int kind)
		{
			// No higher than the ankle: one walks through it.
			for (int i = 0; i < 2 && kind == 1; i++)
			{
				float x = m.Random.Range(-1.8f, 1.8f), z = m.Random.Range(-1.8f, 1.8f), turn = m.Random.Range(0f, 6f);
				CaveGrowth.Antlers(m, Twigs, new Vector3(x, -0.03f, z), Vector3.up, 0.17f, 3, turn);
			}
		}

		public override void DressPillar(Mason m, int kind, in BuiltWalls.Height height)
		{
			for (int i = 0; i < 4; i++)
			{
				float a = i * 1.9f + m.Random.Range(-0.3f, 0.3f), y = m.Random.Range(2.5f, 3.6f), turn = m.Random.Range(0f, 6f);
				var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
				if (kind == 0)
				{
					CaveGrowth.Plate(m, Twigs, out_ * 0.52f + Vector3.up * y, 0.4f, turn);
				}
				else if (i < 3)
				{
					CaveGrowth.Antlers(m, Twigs, out_ * 0.55f + Vector3.up * y, out_ + Vector3.up, 0.34f, 3, turn);
				}
			}
		}
	}
}
#endif
