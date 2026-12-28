#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A cave in a flow of basalt that cooled into columns: six-sided, side by side, broken off at all heights.</summary>
	internal sealed class CaveBasalt : CaveShape
	{
		private const DungeonSurface Stone = DungeonSurface.Wall;
		private const float Half = CaveRock.Half, Storey = CaveRock.Storey;
		/// <summary>From a hexagon's middle to its side, of its radius.</summary>
		private const float Side = 0.866f;

		public override KitShape Shape => KitShape.Basalt;
		public override string Name => "Basalt";
		public override float Crease => 24f;
		public override string[] Walls => new[] { "Columns", "Row", "Steps", "Hanging" };
		public override string[] Roofs => new[] { "Ends", "Dome" };
		public override int Pillars => 2;
		public override int PillarSides => 6;
		public override int RoofTriangles => 48;
		public override int WallTriangles(int kind) => 38;

		// ── Walls ─────────────────────────────────────────────────────

		/// <summary>One column of a wall: a flat side of it looks into the room, <see cref="Front"/> metres out.</summary>
		private struct Column
		{
			public float X, R, Front, Low, High;
			public Vector3 Foot => new Vector3(X, 0f, -(Front - R * Side));
		}

		/// <summary>The widest stands in the middle, where a torch hangs on it.</summary>
		private static readonly (float X, float R)[] Row = { (0f, 0.76f), (-1.06f, 0.4f), (1.02f, 0.38f), (-1.66f, 0.36f), (1.62f, 0.4f), (-2.14f, 0.3f), (2.16f, 0.29f) };
		private const int Rear = 7, All = 13;

		/// <summary>The columns of a wall by number, first those that run its whole height and then what stands or hangs before them.</summary>
		private static bool At(int kind, int i, int seed, in BuiltWalls.Height height, out Column c)
		{
			c = default;
			float a = CaveRock.Hash(i, 1, seed), b = CaveRock.Hash(i, 2, seed);
			if (i < Rear)
			{
				c = new Column { X = Row[i].X, R = Row[i].R, Front = i == 0 ? 0.5f : Mathf.Lerp(0.42f, kind < 2 ? 0.69f : 0.6f, a), Low = height.Foot ? -0.1f : 0.02f, High = height.Crown ? height.Top : Storey - 0.02f };
				return true;
			}
			i -= Rear;
			// Not where a torch hangs, or where the wall ends on its neighbour.
			switch (kind)
			{
				case 1 when i < 4 && height.Foot:
					c = new Column { X = (i % 2 == 0 ? -1f : 1f) * (i < 2 ? 1.36f : 1.96f), R = 0.32f, Front = 0.69f, Low = -0.1f, High = 0.5f + 2.3f * a };
					return true;
				case 2 when height.Foot:
					// As on a coast: one could climb it, column by column.
					c = new Column { X = -1.85f + i * 0.74f, R = 0.42f, Front = Mathf.Lerp(0.85f, 1.18f, b), Low = -0.1f, High = 0.78f + 1.3f * a * a + (i % 3 == 0 ? 0.5f : 0f) };
					return true;
				case 3:
					c = new Column { X = -1.85f + i * 0.74f, R = 0.42f, Front = Mathf.Lerp(0.8f, 1.15f, b), Low = 2.1f + 1.7f * a, High = height.Crown ? height.Top : Storey - 0.02f };
					return true;
				default:
					return false;
			}
		}

		public override float Wall(int kind, float x, float y, int seed, in BuiltWalls.Height height)
		{
			float front = 0.3f;
			for (int i = 0; i < All; i++)
			{
				if (At(kind, i, seed, height, out Column c) && y >= c.Low && y <= c.High && Mathf.Abs(x - c.X) < c.R)
				{
					// Its two sides run back at sixty degrees.
					front = Mathf.Max(front, c.Front - Mathf.Max(0f, Mathf.Abs(x - c.X) - c.R * 0.5f) * 1.73f);
				}
			}
			return front - 0.52f - CaveWalls.Lean(y, height);
		}

		/// <summary>The rock behind them all.</summary>
		public override float Behind(int kind, float x, float y, int seed, in BuiltWalls.Height height) => -0.25f;

		public override float Plain(float x, float y, int seed, in BuiltWalls.Height height) => 0.22f * CaveRock.Broken(x, y, seed) - 0.2f;

		public override void DressWall(Mason m, int kind, int seed, in BuiltWalls.Height height, Func<float, float, Vector3> on)
		{
			for (int i = 0; i < All && !m.Far; i++)
			{
				if (At(kind, i, seed, height, out Column c))
				{
					Prism(m, c.Foot, c.R, c.Low, c.High, new Vector3(0f, 0f, -1f), !height.Foot || i >= Rear && kind > 1, !height.Crown || i >= Rear && kind != 3, i >= Rear);
				}
			}
		}

		public override void DressMouth(Mason m, float half, int seed, in BuiltWalls.Height height)
		{
			for (int s = -1; s <= 1 && !m.Far; s += 2)
			{
				// One wide enough for a lever, and what fits between it and the opening.
				bool lever = half < 1.35f;
				float low = height.Foot ? -0.1f : 0.02f, high = height.Crown ? height.Top : Storey - 0.02f, r = lever ? 0.42f : 0.36f, x = lever ? 1.78f : Mathf.Max(half + 0.42f, 2.06f), front = lever ? 0.52f : 0.66f;
				Prism(m, new Vector3(s * x, 0f, -(front - r * Side)), r, low, high, new Vector3(0f, 0f, -1f), !height.Foot, !height.Crown);
				if (height.Foot)
				{
					Prism(m, new Vector3(s * 2.2f, 0f, -(0.7f - 0.28f * Side)), 0.28f, low, 0.5f + 1.6f * CaveRock.Hash(s + 2, 3, seed), new Vector3(0f, 0f, -1f), false, true);
				}
			}
		}

		public override void DressPost(Mason m, in BuiltWalls.Height height)
		{
			if (m.Far)
			{
				return;
			}
			float low = height.Foot ? -0.1f : 0.02f, high = height.Crown ? height.Top : Storey - 0.02f;
			// One sees round them, so all of their sides are made.
			Prism(m, new Vector3(-0.4f, 0f, -0.4f), 0.4f, low, high, Vector3.zero, !height.Foot, !height.Crown);
			if (height.Foot)
			{
				Prism(m, new Vector3(-0.3f, 0f, -0.74f), 0.25f, low, m.Random.Range(0.7f, 2.6f), Vector3.zero, false, true);
				Prism(m, new Vector3(-0.76f, 0f, -0.3f), 0.25f, low, m.Random.Range(0.3f, 1.4f), Vector3.zero, false, true);
			}
		}

		/// <summary>A six-sided column. Only the sides that look towards <paramref name="seen"/> are made, or all of them where it is zero.
		/// Of one that stands <paramref name="free"/> only the side at its back is left out.</summary>
		private static void Prism(Mason m, Vector3 at, float r, float low, float high, Vector3 seen, bool foot, bool head, bool free = false)
		{
			var ring = new Vector3[6];
			for (int i = 0; i < 6; i++)
			{
				float a = i * Mathf.PI / 3f;
				ring[i] = new Vector3(at.x + Mathf.Cos(a) * r, 0f, at.z + Mathf.Sin(a) * r);
			}
			for (int i = 0; i < 6; i++)
			{
				Vector3 p = ring[i], q = ring[(i + 1) % 6], out_ = (p + q) * 0.5f - new Vector3(at.x, 0f, at.z);
				if (seen == Vector3.zero || Vector3.Dot(out_, seen) > (free ? -0.6f * r : 0.01f))
				{
					m.Facet(Stone, out_, Vector3.up, p + Vector3.up * low, q + Vector3.up * low, q + Vector3.up * high, p + Vector3.up * high);
				}
			}
			for (int end = 0; end < 2; end++)
			{
				if (end == 0 ? foot : head)
				{
					var cap = new Vector3[6];
					for (int i = 0; i < 6; i++)
					{
						// Nothing of it reaches behind the wall it stands in.
						cap[i] = new Vector3(seen.x < 0f ? Mathf.Min(0f, ring[i].x) : ring[i].x, end == 0 ? low : high, seen.z < 0f ? Mathf.Min(0f, ring[i].z) : ring[i].z);
					}
					m.Facet(Stone, end == 0 ? Vector3.down : Vector3.up, Vector3.right, cap);
				}
			}
		}

		// ── Roofs and pillars ─────────────────────────────────────────

		public override float Roof(int kind, float x, float z, int seed)
		{
			float dome = Mathf.Clamp01(1f - (x * x + z * z) / 8f);
			return kind == 0 ? 0.3f : 0.2f + 0.4f * dome;
		}

		public override void DressRoof(Mason m, int kind, Func<float, float, Vector3> on)
		{
			// The ends of those that went up into the roof, side by side as they grew.
			const float r = 0.52f;
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					float x = i * r * 3f + ((j & 1) == 0 ? 0f : r * 1.5f), z = j * r * Side, down = m.Random.Range(0.05f, 0.75f);
					bool ring = kind == 1 && x * x + z * z < 0.6f;
					if (down < 0.22f || ring || Mathf.Abs(x) > 1.85f || m.Far)
					{
						continue;
					}
					float top = on(x, z).y;
					Prism(m, new Vector3(x, 0f, z), r * 0.98f, Mathf.Max(3.38f, top - down), 4.86f, Vector3.zero, true, false);
				}
			}
		}

		public override float Pillar(int kind, float u, float y, int seed, in BuiltWalls.Height height)
		{
			float a = u / 3.6f * 6f, t = (a - Mathf.Floor(a) - 0.5f) * Mathf.PI / 3f;
			return (kind == 0 ? 0.62f : 0.56f) * Side / Mathf.Cos(t);
		}

		public override void DressPillar(Mason m, int kind, in BuiltWalls.Height height)
		{
			// Those beside it, broken off lower, or hanging.
			for (int i = 0; i < 3 + kind; i++)
			{
				float a = (i * (kind == 0 ? 2 : 1.5f) + 0.5f) * Mathf.PI / 3f, long_ = m.Random.Range(0.4f, 2.1f);
				var at = new Vector3(Mathf.Cos(a) * 0.62f, 0f, Mathf.Sin(a) * 0.62f);
				bool hangs = i == 1;
				if ((hangs ? height.Crown : height.Foot) && !m.Far)
				{
					Prism(m, at, 0.32f, hangs ? CaveRock.Under - long_ * 0.7f : -0.05f, hangs ? CaveRock.Under : long_, Vector3.zero, hangs, !hangs);
				}
			}
		}
	}
}
#endif
