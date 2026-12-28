using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What the ships of the air come home to: towers, arms, masts, and rock that never came down.</summary>
	internal static partial class SkyParts
	{
		private static void AddDocks(List<BuiltinPiece> list)
		{
			list.Add(SkyPart.TowerTier, Facing.Any, "Sky Tower Tier", TowerTier);
			list.Add(SkyPart.SkyDeck, Facing.Any, "Sky Deck 1", SkyDeck);
			list.Add(SkyPart.SkyDeck, Facing.Any, "Sky Deck 2", SkyDeck);
			list.Add(SkyPart.MooringArm, Facing.Any, "Mooring Arm", MooringArm);
			list.Add(SkyPart.SkyStair, Facing.Any, "Sky Stair", SkyStair);
			list.Add(SkyPart.StairLanding, Facing.Any, "Sky Landing", StairLanding);
			list.Add(SkyPart.LandingPosts, Facing.Any, "Landing Posts", LandingPosts);
			list.Add(SkyPart.Isle, Facing.Any, "Floating Isle", Isle);
			for (int i = 0; i < 3; i++) list.Add(SkyPart.IsleRock, Facing.Any, "Floating Rock " + (i + 1), IsleRock);
			list.Add(SkyPart.GroundAnchor, Facing.Any, "Ground Anchor", GroundAnchor);
			list.Add(SkyPart.MastTier, Facing.Any, "Mast Tier", MastTier);
			list.Add(SkyPart.MastHead, Facing.Any, "Mast Head", MastHead);
			list.Add(SkyPart.RockChain, Facing.Any, "Rock Chain", b =>
			{
				b.Use(Swatch.Iron);
				if (b.Middling) b.Chain(V(0f, 0f), V(0.02f, 4f), 0.0f, b.Fine ? 0.2f : 0.4f);
				else b.Round(V(0f, 0f), V(0f, 4f), 0.03f, 0.03f, 4);
				b.SolidBetween(-0.05f, 0f, -0.05f, 0.05f, 4f, 0.05f);
			});
			list.Add(SkyPart.WindVane, Facing.Any, "Wind Vane", WindVane);
			list.Add(SkyPart.WindSock, Facing.Any, "Wind Sock", WindSock);
		}

		private static void TowerTier(PieceBuilder b)
		{
			const float half = 2.85f;
			for (int k = 0; k < 4; k++)
			{
				b.Push(Vector3.zero, V(0f, k * 90f, 0f));
				b.Use(Surface.Timber);
				b.Box(half - 0.17f, 0f, half - 0.17f, half + 0.17f, 4f, half + 0.17f, 0.03f, 1);
				b.Box(-half, 3.66f, half - 0.13f, half, 3.94f, half + 0.13f, 0.025f, 0);
				// Saint Andrew's crosses, one plank before the other.
				b.Beam(V(-half + 0.1f, 0.15f, half + 0.09f), V(half - 0.1f, 3.6f, half + 0.09f), 0.1f, 0.22f, Up, 0.02f);
				b.Beam(V(half - 0.1f, 0.15f, half - 0.03f), V(-half + 0.1f, 3.6f, half - 0.03f), 0.1f, 0.22f, Up, 0.02f);
				if (b.Fine)
				{
					b.Use(Swatch.Iron);
					b.Round(V(0f, 1.87f, half + 0.1f), V(0f, 1.87f, half + 0.18f), 0.07f, 0.05f, 6);
					foreach (float y in new[] { 0.1f, 3.8f }) b.Box(half - 0.19f, y - 0.05f, half - 0.19f, half + 0.19f, y + 0.05f, half + 0.19f, 0.008f, 0);
				}
				b.Pop();
				b.Solid(V(k < 2 ? half : -half, 2f, k == 0 || k == 3 ? half : -half), V(0.36f, 4f, 0.36f));
				b.Solid(k % 2 == 0 ? V(0f, 0.75f, k == 0 ? half : -half) : V(k == 1 ? half : -half, 0.75f, 0f), k % 2 == 0 ? V(5.4f, 1.5f, 0.2f) : V(0.2f, 1.5f, 5.4f));
			}
		}

		private static void SkyDeck(PieceBuilder b)
		{
			BridgesParts.Boards(b, BridgesParts.Flat, -1f, 1f, 1f, 0.22f, 0.06f, 0f);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k++) b.Box(-1f, -0.28f, k * 0.85f - 0.08f, 1f, -0.06f, k * 0.85f + 0.08f, 0.015f, 0);
			b.SolidBetween(-1f, -0.28f, -1f, 1f, 0f, 1f);
		}

		private static void MooringArm(PieceBuilder b)
		{
			const float half = 0.85f;
			b.Push(Vector3.zero, V(0f, -90f, 0f));
			BridgesParts.Boards(b, BridgesParts.Flat, 0f, 6f, half, 0.22f, 0.06f, 0.03f);
			b.Pop();
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * 0.68f - 0.09f, -0.34f, -0.8f, side * 0.68f + 0.09f, -0.06f, 6f, 0.02f, 2);
				b.Beam(V(side * 0.68f, -0.3f, 4.6f), V(side * 0.68f, -3.3f, -1.05f), 0.18f, 0.22f, Up, 0.025f);
				if (b.Middling) b.Beam(V(side * 0.68f, -0.3f, 2.2f), V(side * 0.68f, -2.05f, 1.3f), 0.12f, 0.14f, Up, 0.02f);
				Shipwright.Railing(b, new[] { V(side * (half - 0.05f), 0f, 0.05f), V(side * (half - 0.05f), 0f, 4.7f) }, 1f, 0.9f, false);
				// Fenders of rope where a ship's side comes to lie.
				if (!b.Middling) continue;
				b.Use(Surface.Rope);
				b.Lathe(V(side * 0.62f, -0.62f, 6.1f), new[] { V2(0f, 0f), V2(0.13f, 0.04f), V2(0.17f, 0.3f), V2(0.13f, 0.56f), V2(0f, 0.6f) }, b.Sides(10));
				b.Use(Surface.Timber);
			}
			b.Box(-half, -0.34f, 5.86f, half, 0f, 6.02f, 0.02f, 0);
			if (b.Middling) b.Beam(V(-0.68f, -1.75f, 1.9f), V(0.68f, -1.75f, 1.9f), 0.12f, 0.14f, Up, 0.02f);
			// Bollards at the end.
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.Timber);
				b.Round(V(side * 0.68f, -0.2f, 5.45f), V(side * 0.68f, 0.62f, 5.45f), 0.11f, 0.1f, b.Sides(9));
				b.Use(Swatch.Iron);
				b.Lathe(V(side * 0.68f, 0.56f, 5.45f), new[] { V2(0.12f, 0f), V2(0.125f, 0.07f), V2(0.07f, 0.13f), V2(0f, 0.15f) }, b.Sides(9));
				b.SolidBetween(side * 0.68f - 0.12f, 0f, 5.33f, side * 0.68f + 0.12f, 0.7f, 5.57f);
			}
			b.SolidBetween(-half, -0.34f, 0f, half, 0f, 6.02f);
		}

		private static void SkyStair(PieceBuilder b)
		{
			const float rise = 3f, run = 3.75f, half = 0.52f;
			const int steps = 15;
			b.Use(Surface.Planks);
			for (int i = 1; i <= steps; i++)
			{
				float y = rise * i / steps, z = -run * (i - 1) / steps;
				b.Box(-half + 0.05f, y - 0.05f, z - run / steps - 0.03f, half - 0.05f, y, z, 0.008f, 0);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				float x = side * half;
				b.Use(Surface.Timber);
				b.Beam(V(x, -0.02f, 0.06f), V(x, rise - 0.12f, -run + 0.02f), 0.07f, 0.28f, Up, 0.015f);
				Shipwright.Railing(b, new[] { V(x, 0.16f, -0.1f), V(x, rise + 0.06f, -run + 0.05f) }, 0.92f, 1.0f, false, false);
				b.Solid(V(x, rise * 0.5f + 0.5f, -run * 0.5f), V(0.08f, 0.95f, (float)Math.Sqrt(rise * rise + run * run) - 0.35f), (float)(Math.Atan2(rise, run) * 180.0 / Math.PI));
			}
			b.Ramp(half, 0.18f, 0.02f, -run, rise, 0.2f);
		}

		private static void StairLanding(PieceBuilder b)
		{
			const float x = 0.75f, z = 1.2f;
			b.Push(Vector3.zero, V(0f, 90f, 0f));
			BridgesParts.Boards(b, BridgesParts.Flat, -z, z, x, 0.22f, 0.06f, 0f);
			b.Pop();
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2) b.Box(k * (x - 0.09f) - 0.08f, -0.26f, -z, k * (x - 0.09f) + 0.08f, -0.06f, z, 0.015f, 2);
			Shipwright.Railing(b, new[] { V(x - 0.05f, 0f, -z + 0.05f), V(x - 0.05f, 0f, z - 0.05f), V(-x, 0f, z - 0.05f) }, 0.98f, 0.9f, false);
			b.SolidBetween(-x, -0.26f, -z, x, 0f, z);
		}

		private static void LandingPosts(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int k = 0; k < 4; k++)
			{
				float x = k % 2 == 0 ? -0.66f : 0.66f, z = k < 2 ? -1.06f : 1.06f;
				if (k < 2) continue;
				b.Box(x - 0.08f, -3f, z - 0.08f, x + 0.08f, 0f, z + 0.08f, 0.015f, 1);
				b.SolidBetween(x - 0.08f, -3f, z - 0.08f, x + 0.08f, 0f, z + 0.08f);
			}
			if (b.Middling) b.Beam(V(-0.62f, -2.8f, 1.16f), V(0.62f, -0.3f, 1.16f), 0.06f, 0.14f, Up, 0.012f);
			b.Box(-0.66f, -0.42f, 1.0f, 0.66f, -0.26f, 1.12f, 0.012f, 0);
			b.SolidBetween(-0.62f, -3f, 1.08f, 0.62f, -0.26f, 1.24f);
			// A bearer back to the tower.
			for (int side = -1; side <= 1; side += 2) b.Box(side * 0.66f - 0.07f, -0.42f, -2.2f, side * 0.66f + 0.07f, -0.26f, 1.1f, 0.012f, 2);
		}

		/// <summary>The rim of an isle at a turn: how far out, before it falls away.</summary>
		private static float Rim(float turn, int seed, float size) => size * (0.86f + 0.26f * PieceBuilder.Noise(V(Sin(turn) * 1.7f + 3f, 2f, Cos(turn) * 1.7f + 3f), seed));

		private static void Isle(PieceBuilder b)
		{
			int seed = 41, around = b.Fine ? 40 : b.Middling ? 24 : 12, down = b.Fine ? 14 : b.Middling ? 9 : 5;
			// The green top: level enough to build on. Both nets are counted backwards round the isle, so that their faces look out.
			var top = new Vector3[around + 1, 5];
			for (int i = 0; i <= around; i++)
			{
				float t = i % around / (float)around, rim = Rim(t, seed, 6f);
				for (int j = 0; j < 5; j++)
				{
					float r = rim * (j == 0 ? 0.001f : j == 1 ? 0.4f : j == 2 ? 0.75f : j == 3 ? 0.93f : 1f);
					top[around - i, j] = V(Sin(t) * r, j < 3 ? 0f : j == 3 ? -0.03f : -0.28f, Cos(t) * r);
				}
			}
			b.Use(Surface.Moss);
			b.Net(top, 50f);
			var net = new Vector3[around + 1, down + 1];
			for (int i = 0; i <= around; i++)
			{
				float t = i % around / (float)around, rim = Rim(t, seed, 6f);
				for (int j = 0; j <= down; j++)
				{
					float d = j / (float)down, y = -0.22f - 6.6f * (float)Math.Pow(d, 1.15);
					// Shelves and buttresses, narrowing to a few broken points.
					float n = PieceBuilder.Noise(V(Sin(t) * 2.3f + 5f, d * 3.4f, Cos(t) * 2.3f + 5f), seed + 1), m = PieceBuilder.Noise(V(Sin(t) * 5.1f + 9f, d * 6.5f, Cos(t) * 5.1f + 9f), seed + 2);
					float r = rim * (float)Math.Pow(1f - d, 0.72) * (0.78f + 0.5f * n + 0.16f * m) * (j == 0 ? 1.0f / (0.78f + 0.5f * n + 0.16f * m) : 1f);
					if (j == 1) r = Math.Max(r, rim * 0.93f);
					net[around - i, j] = V(Sin(t) * Math.Max(0.01f, r), y - (d > 0.35f ? 1.6f * (m - 0.4f) * (1f - d) : 0f), Cos(t) * Math.Max(0.01f, r));
				}
			}
			b.Use(Surface.Rock);
			b.Net(net, 26f);
			for (int k = 0; k < (b.Middling ? 7 : 3); k++)
			{
				float t = k / 7f + 0.05f, r = 3.4f * (0.4f + 0.6f * PieceBuilder.Noise(V(k, 1f, 2f), seed));
				float h = b.Random.Between(1.0f, 2.2f);
				b.Round(V(Sin(t) * r, -2.4f, Cos(t) * r), V(Sin(t) * r * 0.8f, -4.2f - h, Cos(t) * r * 0.8f), 0.75f, 0.03f, b.Sides(8), false, true);
			}
			// Crystals in its keel are what holds it up.
			b.Use(Surface.Crystal);
			for (int k = 0; k < (b.Middling ? 9 : 4); k++)
			{
				float t = k * 0.381f, r = 0.5f + 0.25f * (k % 4), l = b.Random.Between(0.9f, 1.9f), w = b.Random.Between(0.16f, 0.3f);
				Vector3 foot = V(Sin(t) * r, -4.9f + r * 0.6f, Cos(t) * r), d = StructureMath.Unit(V(Sin(t) * 0.55f, -1f, Cos(t) * 0.55f));
				b.Round(foot, foot + d * (l + 0.8f), w, w * 0.85f, 6, false, false);
				b.Round(foot + d * (l + 0.8f), foot + d * (l + 1.4f), w * 0.85f, 0.01f, 6, false, false);
			}
			b.Mark(MarkKind.Magic, V(0f, -6.6f), 1.6f);
			// Roots and vines over the brink.
			b.Use(Swatch.Leaf);
			for (int k = 0; k < (b.Fine ? 26 : b.Middling ? 12 : 0); k++)
			{
				float t = (k + 0.7f * b.Random.Value()) / (b.Fine ? 26f : 12f), rim = Rim(t, seed, 6f), h = b.Random.Between(0.6f, 2.4f);
				Vector3 o = V(Sin(t), 0f, Cos(t)), side = V(Cos(t), 0f, -Sin(t));
				Vector3 p = o * (rim + 0.06f) + V(0f, -0.2f), q = o * (rim + 0.12f) + V(0f, -0.2f - h * 0.5f) + side * 0.12f, e = o * (rim + 0.02f) + V(0f, -0.2f - h) - side * 0.08f;
				float w = b.Random.Between(0.08f, 0.2f);
				b.Quad(q - side * w, q + side * w, p + side * w * 0.7f, p - side * w * 0.7f);
				b.Triangle(e, q + side * w, q - side * w);
			}
			for (int k = 0; k < 6; k++) b.Solid(V(0f, -0.5f, 0f), V(9.6f, 1f, 3.2f), 0f, k * 30f);
			b.SolidBetween(-3f, -4f, -3f, 3f, -0.9f, 3f);
		}

		/// <summary>A rock about 2.4 m across that floats, its middle at the pivot, an iron ring under it.</summary>
		private static void IsleRock(PieceBuilder b)
		{
			b.Use(Surface.Rock);
			b.Boulder(V(0f, 0.1f), V(1.25f, 0.75f, 1.1f), 0.42f, 6);
			b.Boulder(V(0.1f, -0.65f, 0.05f), V(0.75f, 0.85f, 0.7f), 0.45f, 5);
			b.Use(Surface.Moss);
			b.Lathe(V(0f, 0.62f), new[] { V2(0.95f, -0.22f), V2(0.78f, 0.02f), V2(0.4f, 0.12f), V2(0f, 0.15f) }, b.Sides(14), crease: 60f);
			b.Use(Surface.Crystal);
			for (int k = 0; k < 5; k++)
			{
				float t = k * 0.381f, l = b.Random.Between(0.35f, 0.75f);
				Vector3 foot = V(Sin(t) * 0.5f, -0.75f, Cos(t) * 0.5f), d = StructureMath.Unit(V(Sin(t) * 0.7f, -0.8f, Cos(t) * 0.7f));
				b.Round(foot, foot + d * l, 0.11f, 0.09f, 6, false, false);
				b.Round(foot + d * l, foot + d * (l + 0.25f), 0.09f, 0.005f, 6, false, false);
			}
			b.Use(Swatch.Iron);
			var ring = new List<Vector3>();
			for (int i = 0; i <= 10; i++) ring.Add(V(Sin(i / 10.0) * 0.16f + 0.1f, -1.5f + Cos(i / 10.0) * 0.16f, 0.05f));
			b.Tube(ring, 0.03f, 5, null, false);
			b.Mark(MarkKind.Magic, V(0f, -1.3f), 0.5f);
			b.SolidBetween(-0.9f, -1.1f, -0.8f, 0.9f, 0.72f, 0.8f);
		}

		private static void GroundAnchor(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Worn(-0.5f, -0.25f, -0.5f, 0.5f, 0.28f, 0.5f, 0.03f, 0.05f);
			b.Worn(-0.34f, 0.27f, -0.34f, 0.34f, 0.46f, 0.34f, 0.03f, 0.04f);
			b.Use(Swatch.Iron);
			var ring = new List<Vector3>();
			for (int i = 0; i <= 12; i++) ring.Add(V(Sin(i / 12.0) * 0.16f, 0.6f + Cos(i / 12.0) * 0.16f));
			b.Tube(ring, 0.032f, 6, null, false);
			b.SolidBetween(-0.5f, -0.25f, -0.5f, 0.5f, 0.46f, 0.5f);
		}

		private static void MastTier(PieceBuilder b)
		{
			const float half = 0.6f;
			for (int k = 0; k < 4; k++)
			{
				b.Push(Vector3.zero, V(0f, k * 90f, 0f));
				b.Use(Surface.Timber);
				b.Box(half - 0.08f, 0f, half - 0.08f, half + 0.08f, 4f, half + 0.08f, 0.018f, 1);
				for (int i = 0; i < 2; i++)
				{
					b.Box(-half, i * 2f + 1.88f, half - 0.05f, half, i * 2f + 2f, half + 0.05f, 0.012f, 0);
					if (b.Middling) b.Beam(V((i == 0 ? -1f : 1f) * half, i * 2f + 0.05f, half + 0.02f), V((i == 0 ? 1f : -1f) * half, i * 2f + 1.86f, half + 0.02f), 0.05f, 0.1f, Up, 0.01f);
				}
				b.Pop();
			}
			// Rungs up one side.
			b.Use(Swatch.Iron);
			for (int i = 0; i < 13 && b.Middling; i++) b.Round(V(-0.24f, 0.18f + i * 0.3f, half + 0.14f), V(0.24f, 0.18f + i * 0.3f, half + 0.14f), 0.018f, 0.018f, 5);
			for (int side = -1; side <= 1; side += 2) b.Box(side * 0.24f - 0.02f, 0f, half + 0.12f, side * 0.24f + 0.02f, 4f, half + 0.16f, 0f, 1);
			b.SolidBetween(-half - 0.08f, 0f, -half - 0.08f, half + 0.08f, 4f, half + 0.16f);
		}

		/// <summary>The crown of a mooring mast: a gallery, a cup of brass on a swivel for a ship's nose, a lamp. 3.6 m tall.</summary>
		private static void MastHead(PieceBuilder b)
		{
			b.Use(Surface.Planks);
			b.Box(-1.25f, -0.06f, -1.25f, 1.25f, 0f, 1.25f, 0.01f, 0);
			b.Use(Surface.Timber);
			for (int k = 0; k < 4; k++)
			{
				b.Push(Vector3.zero, V(0f, k * 90f, 0f));
				b.Box(-1.28f, -0.22f, 1.14f, 1.28f, -0.05f, 1.28f, 0.015f, 0);
				b.Beam(V(0.6f, -1.3f, 0.6f), V(1.16f, -0.2f, 1.16f), 0.1f, 0.1f, Up, 0.015f);
				if (k != 0) Shipwright.Railing(b, new[] { V(-1.2f, 0f, 1.2f), V(1.2f, 0f, 1.2f) }, 0.95f, 0.8f, false, false);
				b.Pop();
			}
			b.Round(V(0f, -0.4f), V(0f, 2.3f), 0.17f, 0.13f, b.Sides(10));
			b.Use(Swatch.Brass);
			b.Lathe(V(0f, 1.9f), new[] { V2(0.2f, 0f), V2(0.24f, 0.05f), V2(0.24f, 0.24f), V2(0.18f, 0.3f), V2(0f, 0.3f) }, b.Sides(12));
			b.Round(V(0f, 2.05f), V(1.0f, 2.2f), 0.07f, 0.06f, b.Sides(8));
			b.Push(V(1.0f, 2.2f), V(0f, 0f, -81f));
			b.Lathe(Vector3.zero, new[] { V2(0f, -0.1f), V2(0.14f, -0.08f), V2(0.42f, 0.4f), V2(0.45f, 0.42f), V2(0.45f, 0.46f), V2(0.4f, 0.46f), V2(0.12f, 0.02f), V2(0f, 0f) }, b.Sides(14));
			b.Pop();
			b.Round(V(-0.15f, 2.05f), V(-0.75f, 1.98f), 0.05f, 0.05f, b.Sides(8));
			b.Ball(V(-0.85f, 1.97f), V(0.19f, 0.19f, 0.19f), b.Sides(10));
			b.Use(Swatch.Iron);
			for (int i = 0; i < 4; i++) b.Round(V(Sin(i / 4.0) * 0.15f, 2.18f, Cos(i / 4.0) * 0.15f), V(Sin(i / 4.0) * 0.17f, 2.66f, Cos(i / 4.0) * 0.17f), 0.014f, 0.014f, 4);
			b.Lathe(V(0f, 2.64f), new[] { V2(0f, 0f), V2(0.25f, 0f), V2(0.08f, 0.2f), V2(0.025f, 0.26f), V2(0.02f, 0.95f), V2(0f, 0.96f) }, b.Sides(10));
			b.Use(Swatch.Flame);
			b.Ball(V(0f, 2.4f), V(0.09f, 0.14f, 0.09f), 8);
			b.Mark(MarkKind.Lantern, V(0f, 2.42f), 1.2f);
			b.SolidBetween(-1.28f, -0.22f, -1.28f, 1.28f, 0f, 1.28f);
			b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 2.6f, 0.2f);
		}

		/// <summary>An arrow with a ship on it, turning about the pivot; 1.6 m along x.</summary>
		private static void WindVane(PieceBuilder b)
		{
			b.Use(Swatch.Brass);
			b.Round(V(-0.75f, 0.12f), V(0.75f, 0.12f), 0.018f, 0.018f, 6);
			b.Extrude(new[] { V2(0.7f, 0.0f), V2(1.0f, 0.12f), V2(0.7f, 0.24f) }, -0.012f, 0.012f);
			b.Extrude(new[] { V2(-0.95f, -0.08f), V2(-0.55f, 0.04f), V2(-0.55f, 0.2f), V2(-0.95f, 0.32f), V2(-0.82f, 0.12f) }, -0.012f, 0.012f);
			b.Extrude(new[] { V2(-0.3f, 0.2f), V2(0.25f, 0.2f), V2(0.42f, 0.36f), V2(-0.42f, 0.38f) }, -0.014f, 0.014f);
			b.Extrude(new[] { V2(-0.03f, 0.42f), V2(0.3f, 0.45f), V2(0.24f, 0.66f), V2(-0.03f, 0.86f) }, -0.01f, 0.01f);
			b.Round(V(-0.04f, 0.36f), V(-0.04f, 0.92f), 0.012f, 0.012f, 5);
			b.Round(V(0f, -0.1f), V(0f, 0.14f), 0.035f, 0.03f, 7);
		}

		/// <summary>A sleeve of striped cloth on a hoop, 2.2 m out along +x from the pole at the pivot.</summary>
		private static void WindSock(PieceBuilder b)
		{
			b.Use(Swatch.Iron);
			var hoop = new List<Vector3>();
			int n = b.Sides(14);
			for (int i = 0; i <= n; i++) hoop.Add(V(0.12f, Cos(i / (double)n) * 0.3f, Sin(i / (double)n) * 0.3f));
			b.Tube(hoop, 0.018f, 5, null, false);
			b.Round(V(0f, 0.3f), V(0.12f, 0.3f), 0.018f, 0.018f, 5);
			b.Round(V(0f, -0.3f), V(0.12f, -0.3f), 0.018f, 0.018f, 5);
			for (int k = 0; k < 5; k++)
			{
				b.Use(k % 2 == 0 ? Surface.Cloth : Surface.Canvas);
				float a = k / 5f, c = (k + 1) / 5f;
				b.Cloth((u, v) =>
				{
					float t = Mix(a, c, v), r = 0.3f - 0.13f * t, sway = 0.1f * (float)Math.Sin(t * 5f);
					return V(0.12f + t * 2.1f, Cos(u) * r - 0.55f * t * t + sway * 0.4f, Sin(u) * r + sway);
				}, b.Fine ? 12 : 6, 2);
			}
		}
	}
}
