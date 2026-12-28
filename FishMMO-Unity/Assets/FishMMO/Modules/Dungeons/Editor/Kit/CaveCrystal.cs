#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A hollow in the rock lined with crystal: blades as long as a person out of its walls, roof and corners.</summary>
	internal sealed class CaveCrystal : CaveShape
	{
		private const DungeonSurface Glass = DungeonSurface.Trim;

		public override KitShape Shape => KitShape.Crystal;
		public override string Name => "Crystal";
		public override float Crease => 28f;
		public override string[] Walls => new[] { "Studded", "Veined", "Blades", "Hung", "Geode" };
		public override string[] Roofs => new[] { "Studded", "Geode" };
		public override int Pillars => 2;
		public override int WallTriangles(int kind) => kind == 0 ? 84 : 74;
		public override int RoofTriangles => 62;
		public override int PillarSides => 6;
		public override DungeonSurface PillarSurface => Glass;

		/// <summary>Over the crack crystals grow out of, 1 in it.</summary>
		private static float Vein(float x, float y, int seed)
		{
			float at = y - 0.55f * x - 1.9f - 0.6f * (CaveRock.Noise(x * 0.8f, 1f, seed) - 0.5f);
			return 1f - CaveRock.Smooth(0.12f, 0.4f, Mathf.Abs(at));
		}

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float rock = CaveWalls.Rock(x, y, seed);
			switch (kind)
			{
				case 0:
					return rock - 0.5f;
				case 1:
					return rock - 0.42f - 0.2f * Vein(x, y, seed);
				case 4:
					float dx = x / 1.7f, dy = (y - 1.9f) / 1.35f;
					return rock - 0.1f - 0.6f * (1f - CaveRock.Smooth(0.55f, 1f, Mathf.Sqrt(dx * dx + dy * dy)));
				default:
					return rock - 0.42f;
			}
		}

		public override float Plain(float x, float y, int seed, in BuiltWalls.Height height) => 1.1f * CaveWalls.Rock(x, y, seed) - 0.5f;

		public override float Roof(int kind, float x, float z, int seed)
		{
			float dome = Mathf.Clamp01(1f - (x * x + z * z) / 7f);
			return kind == 1 ? 0.7f * dome - 0.35f * CaveRock.Broken(x, z, seed) - 0.05f : 0.36f - 0.6f * CaveRock.Broken(x, z, seed) - 0.2f * CaveRock.Beds(x, z, seed, 1.1f, 0.35f);
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			// Six-sided from floor to roof.
			float a = u / 3.6f * 6f, t = (a - Mathf.Floor(a) - 0.5f) * Mathf.PI / 3f;
			return (kind == 0 ? 0.52f : 0.44f) * Mathf.Cos(Mathf.PI / 6f) / Mathf.Cos(t);
		}

		/// <summary>Out of the wall, up and to a side as chance has it.</summary>
		private static Vector3 Out(Mason m, float up) => new Vector3(m.Random.Range(-0.7f, 0.7f), up + m.Random.Range(-0.3f, 0.3f), -1f);

		public override void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
			float side = m.Random.Chance(0.5f) ? 1f : -1f;
			void Grow(float x, float y, Vector3 way, float length, float r, int count, float spread)
			{
				// A point never stands farther out than a wall may, nor where furniture stands.
				Vector3 at = on(x, y);
				float turn = m.Random.Range(0f, 6f), room = (kind < 2 ? y < 2.4f ? 0.68f : 0.83f : 1.1f) + at.z, reach = length * -way.normalized.z + r;
				float fit = reach > room ? Mathf.Max(0.25f, room / reach) : 1f;
				// Those over one's head are seen from under their roots, which lie deeper in the rock.
				CaveGrowth.Cluster(m, Glass, at + new Vector3(0f, 0f, kind == 2 && y > 2f ? 0.11f : 0.04f), way, length * fit, r * Mathf.Max(0.6f, fit), count, spread, turn);
			}
			switch (kind)
			{
				case 0:
					for (int i = 0; i < 3; i++)
					{
						float x = (i - 1) * 1.45f + m.Random.Range(-0.3f, 0.3f), y = m.Random.Range(2.9f, 3.6f);
						Grow(x, y, Out(m, 1.2f), 0.5f, 0.07f, 3, 0.5f);
					}
					break;
				case 1:
					// All along the crack, but not where a torch hangs.
					for (int i = 0; i < 7; i++)
					{
						float x = Mathf.Lerp(-2f, 2f, (i + 0.5f) / 7f), y = Mathf.Clamp(1.9f + 0.55f * x + m.Random.Range(-0.12f, 0.12f), 0.2f, 3.7f);
						Vector3 way = Out(m, 0.6f);
						if (Mathf.Abs(x) > 0.75f)
						{
							Grow(x, y, way, 0.34f, 0.06f, 2, 0.6f);
						}
					}
					break;
				case 2:
					if (height.Foot)
					{
						Grow(side * 1.05f, 0.1f, new Vector3(side * 0.1f, 1f, -0.24f), 2.7f, 0.24f, 5, 0.5f);
						Grow(side * -0.85f, 0.1f, new Vector3(side * -0.3f, 1f, -0.3f), 1.6f, 0.17f, 4, 0.6f);
					}
					Grow(side * -1.5f, 3f, new Vector3(side * 0.3f, 0.7f, -0.8f), 0.9f, 0.12f, 3, 0.6f);
					break;
				case 3:
					Grow(side * 0.8f, 3.7f, new Vector3(side * -0.2f, -1f, -0.35f), 1.9f, 0.2f, 5, 0.55f);
					Grow(side * -1.2f, 3.3f, new Vector3(side * -0.3f, -0.8f, -0.7f), 0.9f, 0.11f, 4, 0.6f);
					break;
				default:
					// All of them point into the hollow's middle.
					for (int i = 0; i < 6; i++)
					{
						float a = i * 1.05f + m.Random.Range(-0.2f, 0.2f), x = Mathf.Cos(a) * 1.35f, y = 1.9f + Mathf.Sin(a) * 1.1f, length = m.Random.Range(0.4f, 0.75f), r = m.Random.Range(0.07f, 0.12f);
						Grow(x, y, new Vector3(-0.5f * Mathf.Cos(a), -0.4f * Mathf.Sin(a) + 0.15f, -1f), length, r, 2, 0.5f);
					}
					break;
			}
		}

		public override void DressPost(Mason m, in BuiltWalls.Height height)
		{
			if (height.Foot)
			{
				CaveGrowth.Cluster(m, Glass, new Vector3(-0.44f, 0f, -0.44f), new Vector3(-0.16f, 1f, -0.16f), 1.7f, 0.14f, 3, 0.2f, m.Random.Range(0f, 6f));
			}
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			int groups = kind == 0 ? 2 : 4;
			for (int i = 0; i < groups; i++)
			{
				float a = i * 1.57f + m.Random.Range(-0.3f, 0.3f), away = kind == 0 ? m.Random.Range(0.3f, 1.5f) : m.Random.Range(0.9f, 1.5f), size = m.Random.Range(0.8f, 1.25f), turn = m.Random.Range(0f, 6f);
				Vector3 at = on(Mathf.Cos(a) * away, Mathf.Sin(a) * away);
				float length = Mathf.Min(size, at.y - 3.4f);
				if (length > 0.2f)
				{
					CaveGrowth.Cluster(m, Glass, at, new Vector3(-0.35f * Mathf.Cos(a), -1f, -0.35f * Mathf.Sin(a)), length, 0.03f + 0.07f * size, 3, 0.5f, turn);
				}
			}
		}

		public override void DressPillar(Mason m, int kind, in BuiltWalls.Height height)
		{
			for (int end = 0; end < 2; end++)
			{
				if (end == 0 ? !height.Foot : !height.Crown)
				{
					continue;
				}
				for (int i = 0; i < 5; i++)
				{
					float a = i * 1.256f + m.Random.Range(-0.3f, 0.3f), length = m.Random.Range(0.6f, 1.5f), r = m.Random.Range(0.09f, 0.16f), turn = m.Random.Range(0f, 6f);
					var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
					CaveGrowth.Blade(m, Glass, out_ * 0.42f + Vector3.up * (end == 0 ? -0.05f : CaveRock.Under), out_ * 0.24f + (end == 0 ? Vector3.up : Vector3.down), end == 0 ? length : Mathf.Min(length, 1.1f), r, turn);
				}
			}
		}
	}
}
#endif
