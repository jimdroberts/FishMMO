#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A cave the water has built up again: flowstone down its walls, curtains, stalactites, and columns where they met what grew under them.</summary>
	internal sealed class CaveKarst : CaveShape
	{
		public override KitShape Shape => KitShape.Karst;
		public override string Name => "Dripstone";
		public override float Crease => 58f;
		public override string[] Walls => new[] { "Flowstone", "Washed", "Curtain", "Stalagmites", "Organ" };
		public override string[] Roofs => new[] { "Straws", "Stalactites", "Curtains" };
		public override string[] Grounds => new[] { "Pools", "Flowed" };
		public override int Pillars => 2;
		public override int WallTriangles(int kind) => 116;
		public override int RoofTriangles => 76;

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float broad = CaveRock.Noise(x * 0.45f + 2f, y * 0.4f, seed) - 0.5f;
			switch (kind)
			{
				case 0:
					// Shells of it over one another, each hanging a little over the next.
					float step = y / 0.95f + 0.7f * CaveRock.Noise(x * 0.9f, 2f, seed), t = step - Mathf.Floor(step);
					return 0.24f * CaveShapes.Folds(x, y, 0.55f, seed) + 0.17f * Mathf.Min(1f, 1.25f * t) * CaveRock.Smooth(1f, 0.9f, t) + 0.24f * broad - 0.26f;
				case 1:
					return 0.34f * CaveShapes.Dishes(x, y, 1.1f, 1.5f, seed) + 0.36f * broad - 0.2f;
				case 2:
					// It hangs off a ledge and ends in the air, one fold lower than the next.
					float fold = CaveShapes.Folds(x, y, 0.5f, seed), end = 1.5f + 0.9f * CaveRock.Noise(x * 1.3f, 4f, seed) - 0.35f * fold, here = CaveRock.Smooth(end - 0.05f, end + 0.12f, y);
					return Mathf.Lerp(0.2f * broad - 0.24f, 0.42f * fold + 0.12f + 0.1f * CaveRock.Smooth(1.5f, 3.6f, y), here);
				case 3:
					// A bank of it at the foot, with what grew on that.
					return 0.24f * CaveShapes.Folds(x, y, 0.7f, seed) + 0.24f * broad - 0.16f + (height.Foot ? 0.42f * CaveRock.Smooth(0.95f, 0.25f, y) : 0f);
				default:
					// Folds as deep as an organ's pipes, from the roof to the ground.
					return 0.62f * CaveShapes.Folds(x, y * 0.3f, 0.72f, seed) + 0.16f * broad - 0.24f + 0.05f * Mathf.Sin(y * 3.1f + 2f * x);
			}
		}

		public override float Roof(int kind, float x, float z, int seed)
		{
			float dishes = CaveShapes.Dishes(x, z, 1.4f, 1.4f, seed), broad = CaveRock.Noise(x * 0.5f, z * 0.5f, seed) - 0.5f;
			if (kind == 2)
			{
				// Curtains along the cracks the water comes out of.
				float off = x + 0.35f * z + 0.5f * Mathf.Sin(z * 1.6f + 1f), next = off - 1.5f * Mathf.Round(off / 1.5f);
				return 0.28f + 0.2f * broad - 0.3f * CaveRock.Smooth(0.45f, 0.05f, Mathf.Abs(next));
			}
			return 0.36f - 0.34f * dishes + 0.3f * broad;
		}

		public override float Ground(int kind, float x, float z, int seed)
		{
			float level = CaveRock.Noise(x * 0.6f, z * 0.6f, seed);
			if (kind == 0)
			{
				// Basins one a little higher than the next, each with a rim.
				float t = level * 4f, k = Mathf.Floor(t);
				return 0.05f * (k - 1.5f) + 0.05f * CaveRock.Smooth(0.25f, 0f, t - k);
			}
			return 0.15f * (level - 0.5f) + 0.02f * Mathf.Sin(x * 3f + 2f * z);
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			float fold = CavePosts.Round(v => CaveShapes.Folds(v, y * 0.4f, kind == 0 ? 0.51f : 0.72f, seed), u, 3.6f);
			// Thick and thin as wet years and dry ones went by.
			float r = 0.27f + (kind == 0 ? 0.2f : 0.26f) * fold + 0.07f * Mathf.Sin(y * 3.3f) + 0.05f * Mathf.Sin(y * 7.7f + 1f);
			r += height.Foot ? (kind == 0 ? 0.4f : 0.3f) * CaveRock.Smooth(1.7f, 0f, y) : 0f;
			return r + (height.Crown ? 0.42f * CaveRock.Smooth(2.1f, 0.1f, CaveRock.Under - y) : 0f);
		}

		public override void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
			if (kind == 3 && height.Foot)
			{
				for (int i = 0; i < 6; i++)
				{
					float x = Mathf.Lerp(-1.9f, 1.9f, (i + m.Random.Range(0.2f, 0.8f)) / 6f), size = m.Random.Range(0.35f, 1f), z = m.Random.Range(0f, 0.12f);
					float r = 0.12f + 0.12f * size;
					CaveGrowth.Spike(m, DungeonSurface.Wall, new Vector3(x, 0.1f, Mathf.Max(on(x, 0.3f).z + 0.05f + z, -1.2f + r)), new Vector3(0f, 1f, 0.02f), 0.35f + 1.35f * size, r, 0.78f);
				}
			}
			if (kind == 2)
			{
				// Off the ledge, free of the wall behind it.
				float length = m.Random.Range(1.1f, 1.7f);
				CaveGrowth.Drape(m, DungeonSurface.Wall, t => { float x = Mathf.Lerp(-1.9f, 1.9f, t); Vector3 at = on(x, 3.4f); return new Vector3(x, 3.45f, Mathf.Max(at.z + (m.Far ? 0.2f : -0.1f), -1.02f)); }, length, 0.09f, 1.6f, 7);
			}
			if (kind == 2 || kind == 3)
			{
				for (int i = 0; i < 5; i++)
				{
					float x = Mathf.Lerp(-1.9f, 1.9f, (i + m.Random.Range(0.2f, 0.8f)) / 5f), y = m.Random.Range(3f, 3.7f), length = m.Random.Range(0.3f, 0.8f);
					Vector3 at = on(x, y);
					CaveGrowth.Spike(m, DungeonSurface.Wall, new Vector3(x, y, Mathf.Max(at.z - 0.02f, -1.1f)), new Vector3(0f, -1f, -0.04f), length, 0.05f + 0.09f * length, 0.55f);
				}
			}
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			if (kind == 2)
			{
				for (int i = 0; i < 2; i++)
				{
					float at = (i - 0.5f) * 1.7f + m.Random.Range(-0.2f, 0.2f), length = m.Random.Range(0.65f, 0.95f);
					CaveGrowth.Drape(m, DungeonSurface.Ceiling, t => { float z = Mathf.Lerp(-1.8f, 1.8f, t); return on(at - 0.35f * z - 0.25f * Mathf.Sin(z * 1.6f + 1f), z); }, length, 0.09f, 3.36f, i * 5 + 3);
				}
			}
			int count = kind == 0 ? 8 : kind == 1 ? 9 : 2;
			for (int i = 0; i < count; i++)
			{
				float x = m.Random.Range(-1.9f, 1.9f), z = m.Random.Range(-1.9f, 1.9f), size = m.Random.Range(0.25f, 1f);
				bool great = kind == 1 && i < 4;
				Vector3 at = on(x, z);
				float length = Mathf.Min(great ? 0.8f + 0.5f * size : 0.6f * size, at.y - 3.36f);
				if (length > 0.12f)
				{
					CaveGrowth.Spike(m, DungeonSurface.Ceiling, at, Vector3.down, length, great ? 0.17f + 0.08f * size : 0.035f + 0.05f * size, great ? 0.55f : 0.5f);
				}
			}
		}
	}
}
#endif
