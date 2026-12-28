#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A tube lava ran out of: a ledge at every height it once stood at, ribs, and what dripped before it was cold.</summary>
	internal sealed class CaveLava : CaveShape
	{
		public override KitShape Shape => KitShape.LavaTube;
		public override string Name => "Lava";
		public override float Crease => 52f;
		public override string[] Walls => new[] { "Lines", "Runs", "Bench", "Rib" };
		public override string[] Roofs => new[] { "Smooth", "Dripped", "Ribbed" };
		public override string[] Grounds => new[] { "Ropes", "Crust" };

		/// <summary>The lines the falling flow left, one over the other.</summary>
		private static float Lines(float x, float y, int seed)
		{
			float v = y / 0.62f + 0.35f * CaveRock.Noise(x * 0.4f, 1f, seed), t = v - Mathf.Floor(v);
			return (0.4f + 0.6f * CaveRock.Hash(Mathf.FloorToInt(v), 1, seed)) * CaveRock.Smooth(0f, 0.75f, t) * CaveRock.Smooth(1f, 0.82f, t);
		}

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float broad = CaveRock.Noise(x * 0.5f + 2f, y * 0.4f, seed) - 0.5f;
			// Round like the tube itself.
			float hollow = -0.12f * Mathf.Sin(Mathf.Clamp01(y / 4.5f) * Mathf.PI);
			switch (kind)
			{
				case 0:
					return 0.26f * Lines(x, y, seed) + 0.2f * broad + hollow - 0.04f;
				case 1:
					// What melted once more and ran down.
					float end = 0.6f + 2f * CaveRock.Noise(x * 1.6f, 2f, seed);
					return 0.14f * Lines(x, y, seed) + 0.26f * CaveShapes.Folds(x, y, 0.6f, seed) * CaveRock.Smooth(end - 0.1f, end + 0.25f, y) + 0.18f * broad + hollow - 0.08f;
				case 2:
					// Where it stood longest one could walk along the wall.
					float top = 0.95f + 0.14f * CaveRock.Noise(x * 0.7f, 3f, seed);
					return 0.2f * Lines(x, y, seed) + 0.16f * broad + hollow - 0.12f + (height.Foot ? 0.55f * CaveRock.Smooth(top + 0.1f, top - 0.06f, y) * (0.8f + 0.2f * CaveRock.Smooth(0.1f, 0.7f, y)) : 0f);
				default:
					float off = Mathf.Abs(x - 0.3f - 0.15f * Mathf.Sin(y));
					return 0.2f * Lines(x, y, seed) + 0.16f * broad + hollow - 0.12f + 0.5f * CaveRock.Smooth(0.62f, 0.3f, off);
			}
		}

		public override float Plain(float x, float y, int seed, in BuiltWalls.Height height) => 0.14f * Lines(x, y, seed) + 0.22f * (CaveRock.Noise(x * 0.5f + 2f, y * 0.4f, seed) - 0.5f) - 0.08f;

		public override float Roof(int kind, float x, float z, int seed)
		{
			float broad = CaveRock.Noise(x * 0.6f, z * 0.6f, seed) - 0.5f, dome = Mathf.Clamp01(1f - x * x / 6f);
			float rib = kind == 2 ? Mathf.Abs(Mathf.Repeat(z + 0.3f * Mathf.Sin(x), 1.7f) - 0.85f) : 1f;
			return 0.5f * dome + 0.35f * broad - 0.08f - 0.42f * CaveRock.Smooth(0.42f, 0.12f, rib);
		}

		public override float Ground(int kind, float x, float z, int seed)
		{
			// Ropes, bent the way the crust was dragged.
			float bow = z + 0.35f * x * x * 0.4f + 0.3f * CaveRock.Noise(x * 0.8f, z * 0.8f, seed);
			return kind == 0 ? 0.05f * Mathf.Abs(Mathf.Sin(bow * 3.4f)) - 0.02f : 0.12f * (CaveRock.Broken(x, z, seed, 1.5f) - 0.5f);
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			float r = 0.42f + 0.16f * Lines(u, y, seed) + 0.2f * CavePosts.Round(v => CaveShapes.Folds(v, y, 0.72f, seed), u, 3.6f) - 0.08f;
			r += height.Foot ? 0.3f * CaveRock.Smooth(0.9f, 0f, y) : 0f;
			return r + (height.Crown ? 0.4f * CaveRock.Smooth(1.5f, 0.1f, CaveRock.Under - y) : 0f);
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			int count = kind == 1 ? 14 : kind == 0 ? 3 : 0;
			for (int i = 0; i < count; i++)
			{
				float x = m.Random.Range(-1.9f, 1.9f), z = m.Random.Range(-1.9f, 1.9f), size = m.Random.Range(0.3f, 1f);
				CaveGrowth.Spike(m, DungeonSurface.Ceiling, on(x, z), Vector3.down, 0.12f + 0.34f * size, 0.06f + 0.05f * size, 0.75f);
			}
		}
	}
}
#endif
