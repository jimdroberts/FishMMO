#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A cave in dust packed by nothing but time: slumped, soft all over, with the stones that fell into it sticking out.</summary>
	internal sealed class CaveRegolith : CaveShape
	{
		private const DungeonSurface Stone = DungeonSurface.Rubble;

		public override KitShape Shape => KitShape.Regolith;
		public override string Name => "Dust";
		public override float Crease => 65f;
		public override string[] Walls => new[] { "Packed", "Pitted", "Slumped", "Stones" };
		public override string[] Roofs => new[] { "Packed", "Stones" };
		public override string[] Grounds => new[] { "Craters", "Drifted" };
		public override int WallTriangles(int kind) => 110;

		/// <summary>Craters of all sizes: a bowl, and the rim thrown up round it.</summary>
		private static float Craters(float x, float y, float size, int seed)
		{
			float u = x / size + 20f, v = y / size + 20f, sum = 0f;
			int iu = Mathf.FloorToInt(u), iv = Mathf.FloorToInt(v);
			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					float px = iu + i + 0.25f + 0.5f * CaveRock.Hash(iu + i, iv + j, seed), py = iv + j + 0.25f + 0.5f * CaveRock.Hash(iu + i, iv + j, seed + 1), r = 0.2f + 0.3f * CaveRock.Hash(iu + i, iv + j, seed + 2);
					float d = Mathf.Sqrt((px - u) * (px - u) + (py - v) * (py - v)) / r;
					sum += r * (d < 1f ? d * d * 1.4f - 1f : 0.4f * CaveRock.Smooth(1.6f, 1f, d));
				}
			}
			return sum * 2f;
		}

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float soft = CaveRock.Noise(x * 0.8f + 2f, y * 0.7f, seed) - 0.5f, small = CaveRock.Noise(x * 1.9f, y * 1.9f, seed + 3) - 0.5f;
			switch (kind)
			{
				case 0:
					return 0.4f * soft + 0.12f * small - 0.06f;
				case 1:
					return 0.24f * Craters(x, y, 1.3f, seed) + 0.24f * soft;
				case 2:
					// It came down and lies as steeply as it can.
					float high = 1.7f + 0.8f * (CaveRock.Noise(x * 0.6f, 1f, seed) - 0.5f);
					return 0.3f * soft - 0.2f + (height.Foot ? 0.68f * Mathf.Max(0f, 1f - y / high) : 0f) + 0.2f * CaveRock.Smooth(high + 0.4f, high + 1.2f, y);
				default:
					return 0.4f * soft + 0.1f * small - 0.1f;
			}
		}

		public override float Plain(float x, float y, int seed, in BuiltWalls.Height height) => Wall(0, x, y, seed, height);

		public override float Roof(int kind, float x, float z, int seed)
		{
			return 0.25f + 0.55f * (CaveRock.Noise(x * 0.8f, z * 0.8f, seed) - 0.5f) + 0.16f * Craters(x, z, 1.5f, seed);
		}

		public override float Ground(int kind, float x, float z, int seed)
		{
			return kind == 0 ? 0.09f * Craters(x, z, 1.7f, seed) + 0.01f : 0.16f * (CaveRock.Noise(x * 0.8f, z * 0.8f, seed) - 0.5f);
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			float r = 0.42f + 0.34f * (CavePosts.Round(v => CaveRock.Noise(v * 1.4f, y * 0.8f, seed), u, 3.6f) - 0.4f);
			r += height.Foot ? 0.36f * CaveRock.Smooth(1.3f, 0f, y) : 0f;
			return r + (height.Crown ? 0.34f * CaveRock.Smooth(1.4f, 0.1f, CaveRock.Under - y) : 0f);
		}

		public override void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
			int count = kind == 3 ? 7 : kind == 2 && height.Foot ? 4 : 0;
			for (int i = 0; i < count; i++)
			{
				float x = m.Random.Range(-1.8f, 1.8f), y = kind == 3 ? m.Random.Range(0.5f, 3.6f) : m.Random.Range(0.1f, 0.6f), size = m.Random.Range(0.45f, 0.9f);
				Vector3 at = on(x, y);
				// It lies with its open side to the wall.
				m.Stand(new Vector3(x, y, Mathf.Max(at.z, -1.2f + size * 0.45f)), Vector3.right, Vector3.back, Vector3.up);
				m.Lump(Stone, Vector3.zero, size, 0.8f);
				m.Home();
			}
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			for (int i = 0; i < 5 && kind == 1; i++)
			{
				float x = m.Random.Range(-1.7f, 1.7f), z = m.Random.Range(-1.7f, 1.7f), size = m.Random.Range(0.5f, 0.95f);
				Vector3 at = on(x, z);
				m.Stand(new Vector3(x, Mathf.Clamp(at.y, 3.4f + size * 0.45f, 4.5f), z), Vector3.right, Vector3.down, Vector3.forward);
				m.Lump(Stone, Vector3.zero, size, 0.8f);
				m.Home();
			}
		}
	}
}
#endif
