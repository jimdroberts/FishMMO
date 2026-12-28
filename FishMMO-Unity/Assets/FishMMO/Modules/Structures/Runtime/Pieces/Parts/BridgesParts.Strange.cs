using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Bridges nobody nailed together: snow, elven stone that flows, the bones of a giant.</summary>
	internal static partial class BridgesParts
	{
		private static void AddStrange(List<BuiltinPiece> list)
		{
			list.Add(BridgesPart.SnowBridge, Facing.Any, "Snow Bridge", SnowBridge);
			list.Add(BridgesPart.ElvenSpan, Facing.Any, "Elven Span", ElvenSpan);
			list.Add(BridgesPart.ElvenPost, Facing.Any, "Elven Post", ElvenPost);
			list.Add(BridgesPart.BoneSpan, Facing.Any, "Bone Span", BoneSpan);
			list.Add(BridgesPart.BoneEnd, Facing.Any, "Bone Gate", BoneEnd);
		}

		/// <summary>10 m of packed snow the wind has left over a chasm: thick at the banks, thin in the middle, icicles below.</summary>
		private static void SnowBridge(PieceBuilder b)
		{
			const float half = 5f;
			Func<float, float> way = x => 0.16f * (1f - x * x / 25f);
			int along = b.Fine ? 26 : b.Middling ? 14 : 7, around = b.Fine ? 16 : b.Middling ? 10 : 6;
			float Under(float x) => way(x) - 0.55f - 2.3f * (float)Math.Pow(Math.Abs(x) / half, 2.6);
			float Wide(float x, float side) => 1.05f + 0.75f * (float)Math.Pow(Math.Abs(x) / half, 2.2) + 0.32f * PieceBuilder.Noise(V(x * 0.55f, side * 4f), 7);
			var net = new Vector3[along + 1, around + 1];
			for (int i = 0; i <= along; i++)
			{
				float x = Mix(-half, half, i / (float)along), top = way(x), low = Under(x);
				for (int j = 0; j <= around; j++)
				{
					// From one lip over the way to the other and back underneath.
					double a = Tau * (j % around) / around;
					float c = (float)Math.Cos(a), s = (float)Math.Sin(a), w = Wide(x, c > 0f ? 1f : -1f);
					float z = Math.Sign(c) * (float)Math.Pow(Math.Abs(c), 0.7) * w;
					float y = s >= 0f ? top + 0.02f + (Math.Abs(z) > 0.72f ? 0.16f * (1f - Math.Abs(c)) * 1.2f : 0f) * (0.5f + PieceBuilder.Noise(V(x, z), 3)) : Mix(top, low, (float)Math.Pow(-s, 0.8));
					if (s < 0f) y += 0.35f * (PieceBuilder.Noise(V(x * 0.8f, y * 1.2f, z), 9) - 0.5f);
					if (j == 0 || j == around / 2) y = top - 0.1f;
					net[i, j] = V(x, y, z);
				}
			}
			b.Use(Surface.Snow);
			b.Net(net, 70f);
			var enda = new Vector3[around];
			for (int e = 0; e < 2; e++)
			{
				int i = e == 0 ? 0 : along;
				Vector3 mid = V(net[i, 0].x, -1f, 0f);
				for (int j = 0; j < around; j++)
				{
					if (e == 0) b.Triangle(mid, net[i, j], net[i, j + 1]);
					else b.Triangle(mid, net[i, j + 1], net[i, j]);
				}
			}
			b.Use(Surface.ClearIce);
			for (int i = 0; i < (b.Fine ? 34 : b.Middling ? 14 : 0); i++)
			{
				float x = b.Random.Between(-4.2f, 4.2f), side = b.Random.Between(-0.75f, 0.75f), fall = b.Random.Between(0.2f, 0.85f), r = 0.035f + fall * 0.05f;
				float y = Under(x) + 0.25f + 0.4f * side * side;
				b.Round(V(x, y, side), V(x + 0.02f, y - 0.25f - fall, side), r, 0.004f, 5);
			}
			for (int k = -1; k <= 1; k += 2)
			{
				// Old blue ice looks out where the snow has fallen away.
				b.Boulder(V(k * 4.3f, -1.5f, k * 0.9f), V(0.9f, 1.1f, 0.8f), 0.35f, b.Fine ? 5 : 3);
				b.Boulder(V(k * 4.5f, -1.9f, -k * 0.8f), V(0.8f, 1.0f, 0.9f), 0.35f, b.Fine ? 5 : 3);
			}
			Way(b, way, -half, half, 0.95f, 0.5f, 2f);
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? 3.4f : -5f, -2.6f, -1.3f, k > 0 ? 5f : -3.4f, -0.2f, 1.3f);
		}

		/// <summary>12 m in one leap: a thin road on two ribs that spring from the banks, tracery like boughs between them, a rail that flows.</summary>
		private static void ElvenSpan(PieceBuilder b)
		{
			const float half = 6f;
			Func<float, float> way = x => 1.15f * (0.5f + 0.5f * (float)Math.Cos(Math.PI * Math.Min(1f, Math.Abs(x) / half)));
			Func<float, float> rib = x => way(0f) - 0.34f - 3.0f * (float)Math.Pow(Math.Abs(x) / half, 2.1);
			int steps = b.Fine ? 28 : b.Middling ? 14 : 8;
			b.Use(Surface.Flagstone);
			Strip(b, Line(way, -half, half, steps), -0.98f, 0.98f, -0.10f, 0f, 60f);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 1.05f;
				b.Use(Surface.Carved);
				Strip(b, Line(way, -half, half, steps), z - 0.13f, z + 0.13f, -0.24f, 0.09f, 60f);
				b.Use(Surface.Marble);
				var bow = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float x = Mix(-half + 0.1f, half - 0.1f, i / (float)steps);
					bow.Add(V(x, rib(x), side * (0.72f + 0.35f * x * x / 36f)));
				}
				var fat = new float[bow.Count];
				for (int i = 0; i < fat.Length; i++) fat[i] = 0.8f + 1.2f * Math.Abs(i / (fat.Length - 1f) * 2f - 1f);
				b.Sweep(bow, new[] { V2(-0.11f, -0.14f), V2(-0.15f, 0f), V2(-0.11f, 0.14f), V2(0.11f, 0.14f), V2(0.15f, 0f), V2(0.11f, -0.14f) }, V(0f, 0f, 1f), fat);
				// Boughs fork from the rib up to the road.
				b.Use(Surface.Carved);
				for (int i = 0; i < 5; i++)
				{
					for (int e = -1; e <= 1; e += 2)
					{
						float x = e * (2.4f + i * 0.72f), y0 = rib(x), y1 = way(x) - 0.15f;
						if (!b.Middling && i % 2 == 1 || y1 - y0 < 0.3f) continue;
						float reach = (y1 - y0) * 0.36f, zr = side * (0.72f + 0.35f * x * x / 36f);
						for (int f = -1; f <= 1; f += 2)
						{
							float tx = Math.Max(-5.9f, Math.Min(5.9f, x + f * reach));
							List<Vector3> bough = PieceBuilder.Smooth(new[] { V(x, y0, zr), V(x + f * reach * 0.12f, Mix(y0, y1, 0.45f), (zr + z) * 0.5f), V(tx, way(tx) - 0.16f, z) }, b.Fine ? 4 : 2);
							b.Tube(bough, 1f, b.Sides(6), Taper(bough.Count, 0.075f, 0.045f));
						}
					}
				}
				// The rail: two waves that cross, a leaf where they part.
				b.Use(Surface.Marble);
				Func<float, float> hand = x => way(x) + 0.98f + 0.05f * (float)Math.Cos(x * Math.PI);
				Line3(b, x => V(x, hand(x), z), -half, half, 0.055f, 26, 7);
				b.Use(Surface.Carved);
				for (int wave = 0; wave < 2; wave++)
				{
					float sign = wave == 0 ? 1f : -1f;
					Line3(b, x => V(x, way(x) + 0.52f + sign * 0.40f * (float)Math.Sin(x * Math.PI * 0.5), z), -half, half, 0.032f, 40, 5);
				}
				b.Use(Surface.Gilded);
				for (int i = 0; i < 6 && b.Middling; i++)
				{
					float x = -5f + i * 2f, y = way(x) + 0.52f;
					b.Hexa(new[] { V(x - 0.02f, y - 0.24f, z - 0.02f), V(x + 0.02f, y - 0.24f, z - 0.02f), V(x - 0.12f, y, z - 0.02f), V(x + 0.12f, y, z - 0.02f), V(x - 0.02f, y - 0.24f, z + 0.02f), V(x + 0.02f, y - 0.24f, z + 0.02f), V(x - 0.12f, y, z + 0.02f), V(x + 0.12f, y, z + 0.02f) }, 0f, 1);
					b.Hexa(new[] { V(x - 0.12f, y, z - 0.02f), V(x + 0.12f, y, z - 0.02f), V(x - 0.01f, y + 0.26f, z - 0.02f), V(x + 0.01f, y + 0.26f, z - 0.02f), V(x - 0.12f, y, z + 0.02f), V(x + 0.12f, y, z + 0.02f), V(x - 0.01f, y + 0.26f, z + 0.02f), V(x + 0.01f, y + 0.26f, z + 0.02f) }, 0f, 1);
				}
				Way(b, way, -half, half, 0.08f, 1.25f, 1.5f, z, 1.02f);
			}
			// Feet in the banks.
			b.Use(Surface.Marble);
			for (int e = -1; e <= 1; e += 2)
			{
				for (int side = -1; side <= 1; side += 2) b.Lathe(V(e * 5.75f, -2.75f, side * 1.05f), new[] { V2(0.62f, 0f), V2(0.62f, 0.3f), V2(0.42f, 0.55f), V2(0.34f, 0.9f), V2(0f, 1.0f) }, b.Sides(12));
				b.SolidBetween(e * 5.3f - 0.7f, -2.7f, -1.25f, e * 5.3f + 0.7f, -0.3f, 1.25f);
			}
			Way(b, way, -half, half, 1.1f, 0.3f, 1f);
		}

		/// <summary>A slender lamp post like a bent stem, a lamp in its curl, looking to +x.</summary>
		private static void ElvenPost(PieceBuilder b)
		{
			b.Use(Surface.Marble);
			b.Lathe(Vector3.zero, new[] { V2(0.26f, 0f), V2(0.26f, 0.12f), V2(0.17f, 0.24f), V2(0.11f, 0.5f), V2(0f, 0.55f) }, b.Sides(12));
			List<Vector3> stem = PieceBuilder.Smooth(new[] { V(0f, 0.2f), V(-0.06f, 1.1f), V(-0.02f, 2.0f), V(0.18f, 2.62f), V(0.52f, 2.82f), V(0.74f, 2.62f), V(0.66f, 2.42f) }, b.Fine ? 4 : 2);
			b.Tube(stem, 1f, b.Sides(8), Taper(stem.Count, 0.085f, 0.03f));
			b.Use(Surface.Gilded);
			for (int i = 0; i < 3 && b.Middling; i++)
			{
				float y = 0.75f + i * 0.62f, s = i % 2 == 0 ? 1f : -1f;
				b.Hexa(new[] { V(-0.03f, y, s * 0.05f - 0.02f), V(0.01f, y, s * 0.05f - 0.02f), V(-0.10f, y + 0.24f, s * 0.24f - 0.01f), V(0.08f, y + 0.24f, s * 0.24f - 0.01f), V(-0.03f, y, s * 0.05f + 0.02f), V(0.01f, y, s * 0.05f + 0.02f), V(-0.02f, y + 0.36f, s * 0.34f), V(0.02f, y + 0.36f, s * 0.34f) }, 0f, 1);
			}
			b.Lathe(V(0.66f, 2.02f, 0f), new[] { V2(0f, 0f), V2(0.09f, 0.03f), V2(0.05f, 0.06f) }, b.Sides(8));
			b.Lathe(V(0.66f, 2.30f, 0f), new[] { V2(0.13f, 0f), V2(0.10f, 0.05f), V2(0f, 0.14f) }, b.Sides(8));
			b.Use(Surface.Glow);
			b.Ball(V(0.66f, 2.19f, 0f), V(0.085f, 0.12f, 0.085f), 8);
			b.Mark(MarkKind.Magic, V(0.66f, 2.18f, 0f), 0.6f, new Color32(255, 240, 200, 255));
			b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 2f, 0.2f);
		}

		/// <summary>10 m over the backbone of something huge: knuckles below, ribs that curl up on both sides, boards tied on top.</summary>
		private static void BoneSpan(PieceBuilder b)
		{
			const float half = 5f;
			Func<float, float> way = x => 0.55f * (1f - x * x / 25f);
			b.Use(Surface.Bone);
			int bones = b.Fine ? 15 : b.Middling ? 11 : 6;
			for (int i = 0; i < bones; i++)
			{
				float x = Mix(-half + 0.35f, half - 0.35f, i / (bones - 1f)), y = way(x) - 0.42f, tilt = -0.22f * x / half * 57f * 0.4f;
				b.Push(V(x, y, 0f), V(0f, 0f, tilt));
				b.Round(V(-0.26f, 0f), V(0.26f, 0f), 0.27f, 0.27f, b.Sides(9));
				if (b.Fine)
				{
					b.Round(V(-0.30f, 0f), V(-0.2f, 0f), 0.32f, 0.29f, 10);
					b.Round(V(0.2f, 0f), V(0.30f, 0f), 0.29f, 0.32f, 10);
				}
				// A spine below and wings to both sides that carry the boards.
				b.Hexa(new[] { V(-0.05f, -0.85f, -0.05f), V(0.02f, -0.85f, -0.05f), V(-0.13f, -0.2f, -0.08f), V(0.13f, -0.2f, -0.08f), V(-0.05f, -0.85f, 0.05f), V(0.02f, -0.85f, 0.05f), V(-0.13f, -0.2f, 0.08f), V(0.13f, -0.2f, 0.08f) }, 0.02f, 1);
				for (int side = -1; side <= 1; side += 2) b.Round(V(0f, 0.05f, side * 0.2f), V(0f, 0.26f, side * 0.92f), 0.13f, 0.08f, b.Sides(7));
				b.Pop();
			}
			int ribs = b.Middling ? 9 : 5;
			for (int i = 0; i < ribs; i++)
			{
				float x = Mix(-4.4f, 4.4f, i / (ribs - 1f)), y = way(x), grow = 1f - 0.25f * Math.Abs(x) / half;
				for (int side = -1; side <= 1; side += 2)
				{
					List<Vector3> rib = PieceBuilder.Smooth(new[] { V(x, y - 0.4f, side * 0.3f), V(x + 0.03f, y - 0.32f, side * 0.95f), V(x + 0.05f, y + 0.35f, side * 1.32f), V(x, y + 1.1f * grow, side * 1.28f), V(x - 0.08f, y + 1.75f * grow, side * 0.98f), V(x - 0.16f, y + 2.1f * grow, side * 0.62f) }, b.Fine ? 4 : 2);
					b.Tube(rib, 1f, b.Sides(8), Taper(rib.Count, 0.13f, 0.035f));
				}
			}
			Boards(b, way, -half, half, 0.86f, 0.24f, 0.05f, 0.12f);
			b.Use(Surface.Rope);
			for (int side = -1; side <= 1; side += 2)
			{
				float s = side;
				for (int row = 0; row < 2; row++)
				{
					float up = row == 0 ? 0.95f : 0.5f, z = row == 0 ? 1.28f : 1.30f;
					for (int i = 0; i < ribs - 1; i++)
					{
						float x = Mix(-4.4f, 4.4f, i / (ribs - 1f)), n = Mix(-4.4f, 4.4f, (i + 1f) / (ribs - 1f));
						b.RopeLine(V(x, way(x) + up, s * z), V(n, way(n) + up, s * z), 0.05f, 0.024f, b.Fine ? 5 : 2);
					}
					if (!b.Middling) break;
				}
				Way(b, way, -half, half, 0.07f, 1.1f, 2f, side * 1.26f, 1f);
			}
			Way(b, way, -half, half, 1.2f, 0.3f, 1.4f);
		}

		/// <summary>Two tusks that cross high over the head of the bridge, a horned skull where they meet, looking towards −x; lashed at their feet with stones.</summary>
		private static void BoneEnd(PieceBuilder b)
		{
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.Bone);
				List<Vector3> tusk = PieceBuilder.Smooth(new[] { V(0f, -0.4f, side * 1.45f), V(-0.12f, 0.8f, side * 1.75f), V(-0.12f, 2.1f, side * 1.45f), V(0.02f, 3.1f, side * 0.62f), V(0.12f, 3.7f, side * -0.35f) }, b.Fine ? 5 : 2);
				b.Tube(tusk, 1f, b.Sides(10), Taper(tusk.Count, 0.25f, 0.04f));
				b.Use(Surface.Rock);
				for (int i = 0; i < 4; i++)
				{
					double a = Tau * i / 4 + side;
					b.Boulder(V((float)Math.Sin(a) * 0.42f, 0.02f, side * 1.5f + (float)Math.Cos(a) * 0.42f), V(0.32f, 0.26f, 0.3f), 0.35f, b.Fine ? 4 : 2);
				}
				b.SolidBetween(-0.45f, -0.4f, side * 1.62f - 0.4f, 0.4f, 0.5f, side * 1.62f + 0.4f);
				b.SolidBetween(-0.35f, 0.5f, side * 1.66f - 0.28f, 0.15f, 2.3f, side * 1.66f + 0.28f);
			}
			b.Use(Surface.Rope);
			b.Round(V(0.05f, 3.32f, -0.18f), V(0.05f, 3.32f, 0.18f), 0.2f, 0.2f, b.Sides(9));
			b.Push(V(-0.18f, 3.12f), V(0f, 0f, 14f));
			b.Use(Surface.Bone);
			b.Ball(V(-0.12f, 0.12f, 0f), V(0.36f, 0.28f, 0.30f), b.Fine ? 12 : 7);
			b.Hexa(new[] { V(-0.85f, -0.30f, -0.12f), V(-0.2f, -0.18f, -0.2f), V(-0.85f, -0.10f, -0.1f), V(-0.2f, 0.22f, -0.22f), V(-0.85f, -0.30f, 0.12f), V(-0.2f, -0.18f, 0.2f), V(-0.85f, -0.10f, 0.1f), V(-0.2f, 0.22f, 0.22f) }, 0.05f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				List<Vector3> horn = PieceBuilder.Smooth(new[] { V(0f, 0.22f, side * 0.2f), V(0.1f, 0.42f, side * 0.6f), V(0.02f, 0.85f, side * 0.85f), V(-0.12f, 1.15f, side * 0.72f) }, b.Fine ? 4 : 2);
				b.Tube(horn, 1f, b.Sides(8), Taper(horn.Count, 0.11f, 0.02f));
				b.Use(Swatch.Soot);
				b.Ball(V(-0.32f, 0.12f, side * 0.2f), V(0.10f, 0.09f, 0.06f), 7);
				b.Use(Surface.Bone);
				for (int i = 0; i < 4 && b.Fine; i++) b.Round(V(-0.78f + i * 0.13f, -0.26f + i * 0.02f, side * 0.12f), V(-0.79f + i * 0.13f, -0.42f + i * 0.02f, side * 0.11f), 0.028f, 0.004f, 5);
			}
			b.Pop();
		}
	}
}
