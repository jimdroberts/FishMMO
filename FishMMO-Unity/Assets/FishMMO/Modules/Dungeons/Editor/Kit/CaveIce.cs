#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A cave melted into a glacier: hollows of the wind side by side, frozen falls, and icicles under every edge.</summary>
	internal sealed class CaveIce : CaveShape
	{
		public override KitShape Shape => KitShape.Ice;
		public override string Name => "Ice";
		public override float Crease => 105f;
		public override string[] Walls => new[] { "Scalloped", "Blown", "Frozen Fall", "Brow" };
		public override string[] Roofs => new[] { "Scalloped", "Dome", "Icicles" };
		public override int WallTriangles(int kind) => 118;
		public override int RoofTriangles => 80;
		public override string[] Grounds => new[] { "Swept", "Refrozen" };

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float broad = CaveRock.Noise(x * 0.45f + 2f, y * 0.4f, seed) - 0.5f;
			switch (kind)
			{
				case 0:
					return 0.5f * CaveShapes.Dishes(x, y, 1.35f, 1f, seed) + 0.16f * broad - 0.3f;
				case 1:
					// Long hollows, all blown the same way.
					return 0.5f * CaveShapes.Dishes(x + 0.5f * y, y - 0.25f * x, 1.9f, 0.85f, seed) + 0.16f * broad - 0.34f;
				case 2:
					// Water that froze while it ran: folds over folds, spread at the foot.
					float step = y / 1.5f + 0.3f * CaveRock.Noise(x * 0.8f, 2f, seed), t = step - Mathf.Floor(step);
					float swell = height.Foot ? 0.3f * CaveRock.Smooth(1.5f, 0f, y) : 0f;
					return 0.34f * CaveShapes.Folds(x, y, 0.62f, seed) + 0.2f * (1f - t) + swell - 0.12f;
				default:
					float edge = 2.5f + 0.3f * CaveRock.Noise(x * 0.8f, 1f, seed), over = CaveRock.Smooth(edge, edge + 0.22f, y) * (1f - CaveRock.Smooth(edge + 0.5f, edge + 1.6f, y));
					return 0.5f * CaveShapes.Dishes(x, y, 1.5f, 1.05f, seed) - 0.3f + 0.5f * over;
			}
		}

		public override float Plain(float x, float y, int seed, in BuiltWalls.Height height) => 0.32f * CaveShapes.Dishes(x, y, 1.7f, 1.5f, seed) + 0.2f * (CaveRock.Noise(x * 0.45f + 2f, y * 0.4f, seed) - 0.5f) - 0.2f;

		public override float Roof(int kind, float x, float z, int seed)
		{
			float dishes = CaveShapes.Dishes(x, z, 1.5f, 1.25f, seed), dome = Mathf.Clamp01(1f - (x * x + z * z) / 8f);
			return kind == 1 ? 0.6f * dome - 0.55f * dishes : 0.34f - 0.75f * dishes - (kind == 2 ? 0.12f : 0f);
		}

		public override float Ground(int kind, float x, float z, int seed)
		{
			float broad = CaveRock.Noise(x * 0.6f, z * 0.6f, seed) - 0.5f;
			return kind == 0 ? 0.14f * broad : 0.09f * CaveRock.Smooth(0.4f, 0.55f, CaveRock.Noise(x * 0.75f, z * 0.75f, seed + 3)) - 0.045f;
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			// Two frozen falls that met: thin in the middle, and never the same all round.
			float fold = CavePosts.Round(v => CaveShapes.Folds(v, y, 0.6f, seed), u, 3.6f), r = 0.3f + 0.2f * fold + 0.09f * Mathf.Sin(y * 4.1f + fold);
			r += height.Foot ? 0.34f * CaveRock.Smooth(1.5f, 0f, y) : 0f;
			return r + (height.Crown ? 0.4f * CaveRock.Smooth(1.9f, 0.2f, CaveRock.Under - y) : 0f);
		}

		public override void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
			int count = kind == 0 ? 0 : kind == 1 ? 3 : kind == 2 ? 5 : 8;
			for (int i = 0; i < count; i++)
			{
				float x = Mathf.Lerp(-2f, 2f, (i + m.Random.Range(0.2f, 0.8f)) / count), size = m.Random.Range(0f, 1f), y = kind == 1 ? 3.5f : 3f;
				// Down from above to where the face goes back: that is the edge it hangs on.
				float deep = -on(x, y).z;
				while (y > 2.45f && -on(x, y - 0.06f).z > deep - 0.02f)
				{
					y -= 0.06f;
					deep = Mathf.Max(deep, -on(x, y).z);
				}
				float length = kind == 3 ? Mathf.Lerp(0.35f, 1.5f, size * size) : Mathf.Lerp(0.25f, 0.6f, size);
				Vector3 at = on(x, y + 0.04f);
				CaveGrowth.Spike(m, DungeonSurface.Wall, new Vector3(at.x, at.y, Mathf.Max(at.z + 0.05f, -1.16f + 0.05f + 0.1f * length)), new Vector3(0f, -1f, 0.03f), length, 0.05f + 0.1f * length);
			}
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			int groups = kind == 2 ? 2 : kind == 0 ? 1 : 0;
			for (int g = 0; g < groups; g++)
			{
				float cx = m.Random.Range(-1.4f, 1.4f), cz = m.Random.Range(-1.4f, 1.4f);
				for (int i = 0; i < 4; i++)
				{
					float x = cx + m.Random.Range(-0.5f, 0.5f), z = cz + m.Random.Range(-0.5f, 0.5f), size = m.Random.Range(0.2f, 1f) * (i == 0 ? 1f : 0.6f);
					Vector3 at = on(x, z);
					float length = Mathf.Min(size * 1.15f, at.y - 3.36f);
					if (length > 0.12f)
					{
						CaveGrowth.Spike(m, DungeonSurface.Ceiling, at, Vector3.down, length, 0.05f + 0.13f * size);
					}
				}
			}
		}
	}
}
#endif
