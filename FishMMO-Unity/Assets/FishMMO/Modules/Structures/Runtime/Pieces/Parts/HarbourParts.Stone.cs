using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What the sea beats against: quays, moles, dock sides, piled rocks.</summary>
	internal static partial class HarbourParts
	{
		private static void AddStone(List<BuiltinPiece> list)
		{
			list.Add(HarbourPart.QuayWall, Facing.Any, "Quay Wall 1", b => QuayWall(b, true)).Joins = true;
			list.Add(HarbourPart.QuayWall, Facing.Any, "Quay Wall 2", b => QuayWall(b, false)).Joins = true;
			list.Add(HarbourPart.QuayBlock, Facing.Any, "Quay Block", QuayBlock);
			list.Add(HarbourPart.MoleSpan, Facing.Any, "Mole Span", MoleSpan);
			list.Add(HarbourPart.MoleHead, Facing.Any, "Mole Head", MoleHead);
			for (int i = 0; i < 3; i++) list.Add(HarbourPart.ArmourRocks, Facing.Any, "Armour Rocks " + (i + 1), ArmourRocks);
			list.Add(HarbourPart.HarbourLight, Facing.Any, "Harbour Light", HarbourLight);
			list.Add(HarbourPart.DockSide, Facing.Any, "Dock Side", DockSide).Joins = true;
			list.Add(HarbourPart.SeaRock, Facing.Any, "Sea Rock 1", SeaRock);
			list.Add(HarbourPart.SeaRock, Facing.Any, "Sea Rock 2", SeaRock);
			list.Add(HarbourPart.CraneBase, Facing.Any, "Crane Base", CraneBase);
			list.Add(HarbourPart.SlipWays, Facing.Any, "Slip Ways", SlipWays);
		}

		/// <summary>Courses of big blocks from x0 to x1 between two heights, the face at z leaning back by a batter.</summary>
		private static void Courses(PieceBuilder b, float x0, float x1, float y0, float y1, float z, float deep, float batter, float tall = 0.5f, float stone = 1.1f)
		{
			int rows = b.Fine ? Math.Max(1, (int)Math.Round((y1 - y0) / tall)) : 1;
			b.Use(Surface.Stone);
			for (int i = 0; i < rows; i++)
			{
				float a = Mix(y0, y1, i / (float)rows), c = Mix(y0, y1, (i + 1f) / rows), za = z + batter * (y1 - a), zc = z + batter * (y1 - c);
				int count = b.Fine ? Math.Max(1, (int)Math.Round((x1 - x0) / stone)) : 1;
				float shift = i % 2 == 0 ? 0f : 0.5f;
				for (int k = 0; k <= count; k++)
				{
					float p = x0 + (x1 - x0) * Math.Max(0f, k - shift) / count, q = x0 + (x1 - x0) * Math.Min(count, k + 1 - shift) / count;
					if (q - p < 0.02f) continue;
					float o = b.Fine ? b.Random.Between(-0.03f, 0.02f) : 0f, j = b.Fine ? 0.006f : 0f;
					b.Hexa(new[] { V(p + j, a, z - deep), V(q - j, a, z - deep), V(p + j, c, z - deep), V(q - j, c, z - deep), V(p + j, a, za + o), V(q - j, a, za + o), V(p + j, c - j, zc + o), V(q - j, c - j, zc + o) }, b.Fine ? 0.03f : 0f, 0, PieceBuilder.Faces.None, true);
				}
			}
		}

		/// <summary>A row of worn cap stones along x.</summary>
		private static void Cap(PieceBuilder b, float x0, float x1, float z0, float z1, float top, float high, float stone = 1f)
		{
			b.Use(Surface.StoneTrim);
			int count = b.Fine ? Math.Max(1, (int)Math.Round((x1 - x0) / stone)) : 1;
			for (int i = 0; i < count; i++)
			{
				float a = Mix(x0, x1, i / (float)count), c = Mix(x0, x1, (i + 1f) / count);
				b.Box(a + (i == 0 ? 0f : 0.006f), top - high, z0, c - (i == count - 1 ? 0f : 0.006f), top - (b.Fine ? b.Random.Between(0f, 0.012f) : 0f), z1 + (b.Fine ? b.Random.Between(-0.015f, 0.01f) : 0f), 0.03f, 0);
			}
		}

		/// <summary>Weed that hangs on the stones along the line of the tide.</summary>
		private static void Weed(PieceBuilder b, float x0, float x1, float y, Func<float, float> face, int tufts)
		{
			if (!b.Middling) return;
			if (!b.Fine) tufts = tufts / 2;
			b.Use(Swatch.Moss);
			for (int i = 0; i < tufts; i++)
			{
				float x = Mix(x0 + 0.1f, x1 - 0.1f, (i + b.Random.Value()) / tufts), top = y + b.Random.Between(-0.12f, 0.15f), low = top - b.Random.Between(0.2f, 0.55f), wide = b.Random.Between(0.05f, 0.13f), lean = b.Random.Between(-0.06f, 0.06f);
				Vector3 a = V(x - wide, top, face(top) + 0.012f), c = V(x + wide, top, face(top) + 0.012f), m = V(x + lean, low, face(low) + 0.02f), up = V(x, top + 0.07f, face(top + 0.07f) + 0.004f), mid = V(x + lean * 0.5f, (top + low) * 0.5f, face((top + low) * 0.5f) + 0.05f);
				b.Triangle(a, mid, up);
				b.Triangle(mid, c, up);
				b.Triangle(a, m, mid);
				b.Triangle(mid, m, c);
			}
		}

		private static void QuayWall(PieceBuilder b, bool ring)
		{
			const float batter = 0.05f;
			Courses(b, -2f, 2f, -3f, -0.3f, -0.02f, 0.9f, batter);
			Cap(b, -2f, 2f, -0.72f, 0.05f, 0f, 0.3f);
			Weed(b, -2f, 2f, -1.05f, y => -0.02f + batter * (-0.3f - y), 11);
			b.Use(Surface.Timber);
			// Rubbing posts keep the hulls off the stone.
			for (int side = -1; side <= 1; side += 2) b.Box(side * 1f - 0.11f, -2.2f, 0.02f, side * 1f + 0.11f, -0.12f, 0.24f, 0.03f, 1);
			if (ring && b.Middling)
			{
				b.Use(Swatch.Iron);
				b.Box(-0.07f, -0.62f, 0f, 0.07f, -0.48f, 0.06f, 0.012f, 0);
				var loop = new List<Vector3>();
				int n = b.Fine ? 14 : 8;
				for (int i = 0; i <= n; i++) loop.Add(V(Sin(i / (double)n) * 0.13f, -0.68f + Cos(i / (double)n) * 0.13f, 0.09f));
				b.Tube(loop, 0.018f, 5, null, false);
			}
			b.SolidBetween(-2f, -3f, -0.72f, 2f, 0f, 0.05f);
		}

		private static void QuayBlock(PieceBuilder b)
		{
			for (int k = 0; k < 4; k++)
			{
				b.Push(Vector3.zero, V(0f, k * 90f, 0f));
				Courses(b, -0.98f, 0.98f, -3f, -0.22f, 0.94f, 0.5f, 0.0f);
				Weed(b, -0.9f, 0.9f, -0.75f, y => 0.95f, 5);
				b.Pop();
			}
			b.Use(Surface.StoneTrim);
			b.Box(-1f, -0.24f, -1f, 1f, 0f, 1f, 0.03f, 0);
			b.SolidBetween(-1f, -3f, -1f, 1f, 0f, 1f);
		}

		private static void MoleSpan(PieceBuilder b)
		{
			b.Push(Vector3.zero, V(0f, 90f, 0f));
			b.Use(Surface.Flagstone);
			b.Box(-2f, -0.3f, -1.35f, 2f, -0.015f, 1.35f, 0f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Push(Vector3.zero, V(0f, side > 0 ? 0f : 180f, 0f));
				Courses(b, -2f, 2f, -3f, -0.28f, 1.62f, 0.8f, 0.22f, 0.55f, 1.3f);
				Cap(b, -2f, 2f, 1.3f, 1.72f, 0.03f, 0.31f, 1.3f);
				Weed(b, -2f, 2f, -1.05f, y => 1.62f + 0.22f * (-0.28f - y), 12);
				b.Pop();
			}
			b.Pop();
			b.SolidBetween(-1.72f, -3f, -2f, 1.72f, 0f, 2f);
		}

		private static void MoleHead(PieceBuilder b)
		{
			int sides = b.Fine ? 24 : b.Middling ? 16 : 10;
			b.Use(Surface.Stone);
			var profile = new List<Vector2> { V2(3.55f, -3f) };
			for (int i = 1; i < 6; i++)
			{
				float y = -3f + i * 0.545f, r = 2.95f + 0.22f * (-0.28f - y);
				profile.Add(V2(r + 0.02f, y - 0.02f));
				if (b.Fine) { profile.Add(V2(r - 0.02f, y)); profile.Add(V2(r + 0.012f, y + 0.02f)); }
			}
			b.Lathe(Vector3.zero, profile.ToArray(), sides);
			b.Use(Surface.StoneTrim);
			b.Lathe(Vector3.zero, new[] { V2(2.9f, -0.3f), V2(3.05f, -0.28f), V2(3.07f, 0f), V2(3.03f, 0.03f), V2(2.62f, 0.03f), V2(2.6f, -0.02f) }, sides, crease: 30f);
			b.Use(Surface.Flagstone);
			b.Lathe(Vector3.zero, new[] { V2(2.65f, -0.015f), V2(0f, 0.0f) }, sides);
			for (int i = 0; i < (b.Middling ? 26 : 0); i++)
			{
				b.Push(Vector3.zero, V(0f, i * 360f / 26f + b.Random.Between(-5f, 5f), 0f));
				Weed(b, -0.3f, 0.3f, -1.05f, y => 2.95f + 0.22f * (-0.28f - y), b.Fine ? 1 : 2);
				b.Pop();
			}
			for (int k = 0; k < 4; k++) b.Solid(V(0f, -1.5f, 0f), V(5.7f, 3f, 2.35f), 0f, k * 45f);
		}

		private static void ArmourRocks(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			int rows = b.Middling ? 4 : 2, across = b.Middling ? 4 : 2;
			for (int j = 0; j < rows; j++)
			{
				for (int i = 0; i < across; i++)
				{
					float t = (j + 0.35f) / rows, big = b.Middling ? 1f : 1.7f, r = b.Random.Between(0.5f, 0.78f) * big * (0.85f + 0.3f * t);
					float x = Mix(-1.9f, 1.9f, (i + (j % 2 == 0 ? 0.3f : 0.7f) + b.Random.Between(-0.15f, 0.15f)) / across);
					b.Push(V(x, -0.55f - 2.3f * t + b.Random.Between(-0.12f, 0.12f), 0.15f + 2.5f * t), V(b.Random.Between(-25f, 25f), b.Random.Between(0f, 360f), b.Random.Between(-20f, 20f)));
					// Quarried, so nearly blocks: broad flat faces, broken edges.
					b.Boulder(Vector3.zero, V(r * 1.15f, r * 0.8f, r * 0.95f), 0.42f, 3);
					b.Pop();
				}
			}
			b.SolidBetween(-2f, -3f, -0.4f, 2f, -0.55f, 0.6f);
			b.SolidBetween(-2f, -3f, 0.6f, 2f, -1.4f, 1.7f);
			b.SolidBetween(-2f, -3f, 1.7f, 2f, -2.1f, 2.8f);
		}

		/// <summary>A small tapering tower of dressed stone with a lantern under a cap, 6.3 m tall.</summary>
		private static void HarbourLight(PieceBuilder b)
		{
			int sides = b.Fine ? 16 : b.Middling ? 12 : 8;
			b.Use(Surface.StoneTrim);
			b.Lathe(Vector3.zero, new[] { V2(1.3f, -0.1f), V2(1.3f, 0.28f), V2(1.24f, 0.33f), V2(1.08f, 0.35f) }, sides, crease: 30f);
			b.Use(Surface.Stone);
			b.Lathe(Vector3.zero, new[] { V2(1.08f, 0.33f), V2(0.98f, 1.6f), V2(0.84f, 3.95f) }, sides);
			b.Use(Surface.Paint);
			b.Lathe(Vector3.zero, new[] { V2(1.005f, 1.75f), V2(1.0f, 1.76f), V2(0.93f, 2.78f), V2(0.92f, 2.79f) }, sides);
			b.Use(Surface.StoneTrim);
			b.Lathe(Vector3.zero, new[] { V2(0.84f, 3.9f), V2(1.12f, 4.08f), V2(1.14f, 4.2f), V2(1.1f, 4.24f), V2(0f, 4.24f) }, sides, crease: 30f);
			// Door and a slit, the door towards the land.
			b.Use(Surface.Timber);
			b.Box(-0.42f, 0.34f, 0.7f, 0.42f, 2.05f, 1.12f, 0.02f, 1);
			b.Use(Surface.Tarred);
			b.Box(-0.33f, 0.36f, 0.8f, 0.33f, 1.96f, 1.14f, 0.015f, 1);
			b.Use(Swatch.Iron);
			if (b.Middling) for (int i = 0; i < 2; i++) b.Box(-0.32f, 0.65f + i * 0.85f, 1.13f, 0.22f, 0.73f + i * 0.85f, 1.155f, 0.004f, 0);
			// The lantern room: iron posts, glass, a copper cap.
			for (int i = 0; i < 6; i++) b.Round(V(Sin(i / 6.0) * 0.52f, 4.24f, Cos(i / 6.0) * 0.52f), V(Sin(i / 6.0) * 0.52f, 5.2f, Cos(i / 6.0) * 0.52f), 0.03f, 0.03f, 5, false, false);
			for (int i = 0; i < 12 && b.Middling; i++) b.Round(V(Sin(i / 12.0) * 1.02f, 4.22f, Cos(i / 12.0) * 1.02f), V(Sin(i / 12.0) * 1.02f, 4.85f, Cos(i / 12.0) * 1.02f), 0.014f, 0.014f, 4, false, false);
			var rail = new List<Vector3>();
			for (int i = 0; i <= 12; i++) rail.Add(V(Sin(i / 12.0) * 1.02f, 4.85f, Cos(i / 12.0) * 1.02f));
			b.Tube(rail, 0.022f, 4, null, false);
			b.Lathe(V(0f, 4.24f), new[] { V2(0.3f, 0f), V2(0.26f, 0.1f), V2(0.1f, 0.14f), V2(0.1f, 0.3f), V2(0.3f, 0.42f), V2(0.24f, 0.42f), V2(0f, 0.36f) }, b.Sides(10));
			b.Use(Swatch.Flame);
			b.Lathe(V(0f, 4.62f), new[] { V2(0.14f, 0f), V2(0.16f, 0.1f), V2(0.07f, 0.28f), V2(0f, 0.42f) }, 7);
			b.Mark(MarkKind.Fire, V(0f, 4.8f), 0.6f);
			b.Use(Surface.Copper);
			b.Lathe(V(0f, 5.18f), new[] { V2(0f, 0f), V2(0.66f, 0f), V2(0.7f, 0.05f), V2(0.5f, 0.3f), V2(0.2f, 0.55f), V2(0.07f, 0.62f), V2(0.1f, 0.72f), V2(0.05f, 0.82f), V2(0.015f, 1.1f), V2(0f, 1.12f) }, sides, crease: 35f);
			b.SolidBetween(-1.05f, -0.1f, -1.05f, 1.05f, 4.24f, 1.05f);
		}

		private static void DockSide(PieceBuilder b)
		{
			for (int i = 0; i < 3; i++)
			{
				float top = -1.2f * i, z = i * 0.75f;
				Courses(b, -2f, 2f, top - 1.2f, top - 0.22f, z, 0.75f, 0.03f, 0.5f, 1.2f);
				Cap(b, -2f, 2f, z - 0.75f, z + 0.03f, top, 0.22f, 1.3f);
				b.SolidBetween(-2f, -3.6f, z - 0.75f, 2f, top, z + 0.03f);
			}
			Weed(b, -2f, 2f, -2.6f, y => 1.5f + 0.03f * (-2.6f - y), 6);
		}

		private static void SeaRock(PieceBuilder b)
		{
			// The top is cut level; the face stays as the sea made it.
			b.Use(Surface.Rock);
			int n = b.Fine ? 10 : b.Middling ? 7 : 4, m = b.Fine ? 7 : b.Middling ? 5 : 3;
			int seed = b.Random.Range(100000);
			var net = new Vector3[n + 1, m + 1];
			for (int i = 0; i <= n; i++)
			{
				float x = Mix(-2f, 2f, i / (float)n), edge = 1f - (float)Math.Pow(Math.Abs(x) / 2f, 6);
				for (int j = 0; j <= m; j++)
				{
					float t = j / (float)m, bump = PieceBuilder.Noise(V(x * 0.9f + 5f, t * 2.6f, 2f), seed) - 0.5f;
					net[i, j] = V(x, -3f * (1f - t), 0.15f + (1f - t) * 0.9f + bump * 1.5f * edge * (1.1f - 0.75f * t));
				}
			}
			b.Net(net, 24f);
			// Closed at both ends: the last rock of a row shows its side.
			for (int j = 0; j < m; j++)
			{
				Vector3 a = net[0, j], c = net[0, j + 1], d = net[n, j], e = net[n, j + 1];
				b.Quad(a, c, V(c.x, c.y, -0.3f), V(a.x, a.y, -0.3f), 0);
				b.Quad(e, d, V(d.x, d.y, -0.3f), V(e.x, e.y, -0.3f), 0);
			}
			b.Use(Surface.Flagstone);
			for (int i = 0; i < n; i++) b.Quad(net[i, m], net[i + 1, m], V(net[i + 1, m].x, 0f, -1.2f), V(net[i, m].x, 0f, -1.2f), 0);
			b.Use(Surface.Rock);
			for (int k = 0; k < (b.Middling ? 7 : 3); k++)
			{
				// Broken off the face: big ones in the water, smaller ones still caught on it.
				float t = (k * 3 % 7) / 7f, r = Mix(0.75f, 0.4f, t) * b.Random.Between(0.85f, 1.15f);
				b.Boulder(V(Mix(-1.7f, 1.7f, (k + b.Random.Value()) / 7f), Mix(-1.9f, -0.75f, t), Mix(1.05f, 0.35f, t)), V(r * 1.2f, r, r * 0.9f), 0.42f, 4);
			}
			b.SolidBetween(-2f, -3f, -1.2f, 2f, 0f, 0.3f);
			b.SolidBetween(-2f, -3f, 0.3f, 2f, -0.9f, 0.85f);
		}

		/// <summary>A round drum of masonry 0.8 m high that a crane's post turns in.</summary>
		private static void CraneBase(PieceBuilder b)
		{
			int sides = b.Fine ? 18 : b.Middling ? 12 : 8;
			b.Use(Surface.Stone);
			b.Lathe(Vector3.zero, new[] { V2(1.12f, -0.1f), V2(1.05f, 0.62f) }, sides);
			b.Use(Surface.StoneTrim);
			b.Lathe(Vector3.zero, new[] { V2(1.04f, 0.6f), V2(1.13f, 0.62f), V2(1.13f, 0.77f), V2(1.09f, 0.8f), V2(0f, 0.8f) }, sides, crease: 30f);
			b.Use(Swatch.Iron);
			b.Lathe(Vector3.zero, new[] { V2(0.42f, 0.79f), V2(0.42f, 0.86f), V2(0.24f, 0.87f) }, b.Sides(14), crease: 30f);
			b.SolidBetween(-0.85f, -0.1f, -0.85f, 0.85f, 0.8f, 0.85f);
			b.Solid(V(0f, 0.35f), V(1.7f, 0.9f, 1.7f), 0f, 45f);
		}

		private static void SlipWays(PieceBuilder b)
		{
			// Everything lies on a slope that a player can walk: 1.5 m down in 6 m.
			Vector3 At(float x, float lift, float t) => V(x, -1.5f * t + lift, -6f * t);
			void Slab(float x0, float x1, float low, float high, float t0, float t1, float bevel, int grain)
			{
				b.Hexa(new[] { At(x0, low, t1), At(x1, low, t1), At(x0, high, t1), At(x1, high, t1), At(x0, low, t0), At(x1, low, t0), At(x0, high, t0), At(x1, high, t0) }, bevel, grain);
			}
			b.Use(Surface.Stone);
			Slab(-1.9f, 1.9f, -0.35f, -0.02f, 0f, 1f, 0f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.StoneTrim);
				int kerbs = b.Fine ? 5 : 1;
				for (int i = 0; i < kerbs; i++) Slab(side > 0 ? 1.75f : -2.05f, side > 0 ? 2.05f : -1.75f, -1.7f, 0.1f, i / (float)kerbs + (i == 0 ? 0f : 0.001f), (i + 1f) / kerbs, 0.025f, 2);
				b.Use(Surface.Timber);
				Slab(side * 0.62f - 0.11f, side * 0.62f + 0.11f, -0.04f, 0.12f, 0f, 1f, 0.02f, 2);
			}
			b.Use(Surface.Timber);
			int sleepers = b.Middling ? 7 : 3;
			for (int i = 0; i < sleepers; i++)
			{
				float t = (i + 0.5f) / sleepers;
				Slab(-1.25f, 1.25f, -0.06f, 0.055f, t - 0.018f, t + 0.018f, 0.015f, 0);
			}
			// −z is down here, and a ramp counts from its far, lower end.
			b.Push(Vector3.zero, V(0f, 180f, 0f));
			b.Ramp(2.05f, 6f, -1.5f, 0f, 0f, 0.4f);
			b.Pop();
			for (int side = -1; side <= 1; side += 2)
			{
				b.Push(V(side * 0.62f, 0f), V(0f, 180f, 0f));
				b.Ramp(0.11f, 6f, -1.38f, 0f, 0.12f, 0.2f);
				b.Pop();
			}
		}
	}
}
