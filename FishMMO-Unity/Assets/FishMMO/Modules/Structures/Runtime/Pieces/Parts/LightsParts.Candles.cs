using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Candles and what holds them.</summary>
	internal static partial class LightsParts
	{
		private static void AddCandles(List<BuiltinPiece> list)
		{
			list.Add(LightsPart.Candelabrum, Facing.Metal, "Branched Candlestick", b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.09f, 0f), P(0.085f, 0.018f), P(0.03f, 0.035f), P(0.014f, 0.07f), P(0.024f, 0.11f), P(0.012f, 0.14f), P(0.012f, 0.26f), P(0.03f, 0.28f), P(0.032f, 0.295f), P(0f, 0.295f) }, 12);
				Candle(b, V(0f, 0.295f, 0f), 0.12f, 0.015f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Swatch.Brass);
					b.Tube(new[] { V(0f, 0.15f, 0f), V(k * 0.07f, 0.135f, 0f), V(k * 0.125f, 0.175f, 0f), V(k * 0.13f, 0.235f, 0f) }, 0.008f, 5);
					b.Lathe(V(k * 0.13f, 0.23f, 0f), new[] { P(0f, 0f), P(0.028f, 0.008f), P(0.032f, 0.02f), P(0f, 0.02f) }, 9);
					Candle(b, V(k * 0.13f, 0.25f, 0f), b.Random.Between(0.08f, 0.12f), 0.015f);
				}
				b.Mark(MarkKind.Candle, V(0f, 0.45f, 0f), 1.1f);
			});
			list.Add(LightsPart.Candelabrum, Facing.Any, "Chamberstick", b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.075f, 0f), P(0.095f, 0.022f), P(0.088f, 0.022f), P(0.03f, 0.012f), P(0.022f, 0.045f), P(0f, 0.045f) }, 12);
				if (b.Fine) b.Tube(Arc(V(0.115f, 0.02f, 0f), 0.022f, -90f, 270f, 8), 0.005f, 4, null, false);
				Candle(b, V(0f, 0.04f, 0f), 0.11f, 0.018f);
				b.Mark(MarkKind.Candle, V(0f, 0.22f, 0f), 0.8f);
			});
			list.Add(LightsPart.Candelabrum, Facing.Bone, "Antler Candlestick", b =>
			{
				b.Use(Surface.Bone);
				for (int i = 0; i < 3; i++)
				{
					float a = i * 120f + 30f;
					b.Tube(new[] { Round(a, 0.12f, 0.012f), Round(a, 0.05f, 0.06f), Round(a + 40f, 0.03f, 0.15f), Round(a + 60f, 0.085f, 0.23f) }, 0.016f, 5, new[] { 0.7f, 1.1f, 1f, 0.9f });
					Candle(b, Round(a + 60f, 0.085f, 0.225f), 0.07f + 0.02f * i, 0.016f);
					b.Use(Surface.Bone);
				}
				b.Mark(MarkKind.Candle, V(0f, 0.38f, 0f));
			});

			list.Add(LightsPart.FloorCandelabrum, Facing.Any, "Floor Candelabrum", b =>
			{
				// Seven lights on a wrought tree as tall as a child.
				b.SolidBetween(-0.12f, 0f, -0.12f, 0.12f, 1.4f, 0.12f);
				b.Use(Surface.Metal);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.26f, 0.012f), Round(i * 120f, 0.2f, 0.05f), Round(i * 120f, 0.09f, 0.08f), Round(i * 120f, 0.012f, 0.24f) }, 0.014f, 5);
				b.Lathe(Vector3.zero, new[] { P(0.016f, 0.1f), P(0.016f, 0.62f), P(0.035f, 0.66f), P(0.016f, 0.7f), P(0.014f, 1.42f), P(0.04f, 1.45f), P(0.045f, 1.47f), P(0f, 1.47f) }, 8);
				Candle(b, V(0f, 1.47f, 0f), 0.15f, 0.02f);
				for (int i = 0; i < 3; i++)
				{
					float r = 0.13f + 0.12f * i, y = 1.36f - 0.07f * i;
					for (int k = -1; k <= 1; k += 2)
					{
						b.Use(Surface.Metal);
						b.Tube(new[] { V(0f, 1.14f - 0.12f * i, 0f), V(k * r * 0.7f, 1.12f - 0.12f * i, 0f), V(k * r, y - 0.1f, 0f), V(k * r, y, 0f) }, 0.01f, 5);
						if (b.Middling) b.Lathe(V(k * r, y - 0.01f, 0f), new[] { P(0f, 0f), P(0.035f, 0.01f), P(0.04f, 0.022f), P(0f, 0.022f) }, 9);
						Candle(b, V(k * r, y + 0.012f, 0f), b.Random.Between(0.09f, 0.16f), 0.018f);
					}
				}
				b.Mark(MarkKind.Candle, V(0f, 1.62f, 0f), 1.4f);
			});
			list.Add(LightsPart.FloorCandelabrum, Facing.Metal, "Tall Oil Tripod", b =>
			{
				// Bronze, on lion's feet, with a cup of oil at the top of a reeded stem.
				b.SolidBetween(-0.12f, 0f, -0.12f, 0.12f, 1.4f, 0.12f);
				b.Use(Swatch.Brass);
				for (int i = 0; i < 3; i++)
				{
					b.Tube(new[] { Round(i * 120f, 0.27f, 0.03f), Round(i * 120f, 0.2f, 0.1f), Round(i * 120f, 0.08f, 0.13f), Round(i * 120f, 0.01f, 0.2f) }, 0.018f, 5, new[] { 1.3f, 0.9f, 0.9f, 1f });
					if (b.Fine) b.Ball(Round(i * 120f, 0.285f, 0.022f), V(0.03f, 0.022f, 0.035f), 7);
				}
				b.Lathe(Vector3.zero, new[] { P(0.024f, 0.14f), P(0.02f, 1.2f), P(0.05f, 1.25f), P(0.03f, 1.29f), P(0.05f, 1.36f), P(0.14f, 1.42f), P(0.15f, 1.45f), P(0.13f, 1.45f), P(0f, 1.42f) }, 12);
				if (b.Fine) for (int i = 0; i < 6; i++) b.Beam(Round(i * 60f, 0.024f, 0.16f), Round(i * 60f, 0.02f, 1.2f), 0.008f, 0.008f, Round(i * 60f, 1f), 0f);
				for (int i = 0; i < 3; i++) Wick(b, Round(i * 120f + 60f, 0.09f, 1.44f), 1.8f);
				b.Mark(MarkKind.Torch, V(0f, 1.58f, 0f), 0.9f);
			});

			list.Add(LightsPart.Candles, Facing.Any, "Candle Cluster", b => Cluster(b, 7, 0.15f));
			list.Add(LightsPart.Candles, Facing.Any, "Candle Cluster Low", b => Cluster(b, 5, 0.12f));
			list.Add(LightsPart.Candles, Facing.Stone, "Candle Heap", b => Cluster(b, 13, 0.26f));
			list.Add(LightsPart.Candles, Facing.Crystal, "Floating Candles", b =>
			{
				// Nobody holds them. They hang about the pivot, 1.6 m across.
				for (int i = 0; i < (b.Fine ? 9 : 6); i++) Candle(b, Round(i * 137.5f, 0.16f + 0.075f * i, -0.35f + b.Random.Between(0f, 0.7f)), b.Random.Between(0.12f, 0.26f), 0.024f);
				b.Mark(MarkKind.Candle, V(0f, 0.1f, 0f), 1.8f);
			});

			list.Add(LightsPart.CandleRack, Facing.Any, "Dipping Frame", b =>
			{
				// A chandler's frame: candles hung in pairs over the tallow.
				b.SolidBetween(-0.72f, 0f, 0.05f, 0.72f, 1.5f, 0.55f);
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.68f, 0f, 0.05f), V(k * 0.68f, 1.5f, 0.27f), 0.06f, 0.06f, V(1f, 0f, 0f), 0.01f);
					b.Beam(V(k * 0.68f, 0f, 0.55f), V(k * 0.68f, 1.5f, 0.33f), 0.06f, 0.06f, V(1f, 0f, 0f), 0.01f);
					if (b.Middling) b.Beam(V(k * 0.68f, 0.5f, 0.12f), V(k * 0.68f, 0.5f, 0.48f), 0.05f, 0.06f, up, 0.01f);
				}
				foreach (float z in new[] { 0.22f, 0.38f }) b.Beam(V(-0.76f, 1.42f, z), V(0.76f, 1.42f, z), 0.04f, 0.045f, up, 0.008f);
				b.Box(-0.55f, 0f, 0.1f, 0.55f, 0.32f, 0.5f, 0.015f, 0, Faces.Bottom, true);
				b.Use(Swatch.Wax);
				b.Box(-0.52f, 0.3f, 0.13f, 0.52f, 0.325f, 0.47f, 0.004f, 0, Faces.Bottom);
				if (!b.Middling) return;
				for (int i = 0; i < 9; i++)
				{
					float x = -0.56f + i * 0.14f, r = b.Random.Between(0.014f, 0.024f);
					foreach (float z in new[] { 0.22f, 0.38f }) foreach (float side in new[] { -0.045f, 0.045f })
					{
						if (b.Random.Chance(0.1f)) continue;
						float low = 1f + b.Random.Between(-0.02f, 0.02f);
						b.Use(Swatch.Wax);
						b.Round(V(x, low, z + side), V(x, 1.33f, z + side), r, r * 0.6f, 6);
						if (!b.Fine) continue;
						b.Use(Swatch.Linen);
						b.Round(V(x, 1.33f, z + side), V(x, 1.45f, z + side * 0.6f), 0.004f, 0.004f, 3, false, false);
					}
				}
			});
			list.Add(LightsPart.CandleRack, Facing.Metal, "Votive Rack", b =>
			{
				// Steps of iron with a candle for everybody somebody misses.
				b.SolidBetween(-0.6f, 0f, 0.02f, 0.6f, 0.95f, 0.5f);
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.58f, 0f, 0.05f), V(k * 0.58f, 1.02f, 0.05f), 0.03f, 0.03f, V(0f, 0f, 1f), 0.005f);
					b.Beam(V(k * 0.58f, 0f, 0.48f), V(k * 0.58f, 0.76f, 0.48f), 0.03f, 0.03f, V(0f, 0f, 1f), 0.005f);
					b.Beam(V(k * 0.58f, 0.76f, 0.5f), V(k * 0.58f, 1.0f, 0.04f), 0.03f, 0.03f, up, 0.005f);
				}
				for (int row = 0; row < 4; row++)
				{
					float y = 0.76f + 0.08f * row, z = 0.45f - 0.13f * row;
					b.Use(Surface.Metal);
					b.Box(-0.58f, y - 0.012f, z - 0.05f, 0.58f, y, z + 0.05f, 0.003f, 0);
					for (int i = 0; i < 8 && b.Middling; i++)
					{
						if (b.Random.Chance(0.2f)) continue;
						float x = -0.5f + i * 0.143f, tall = b.Random.Between(0.03f, 0.13f);
						b.Use(Swatch.Wax);
						b.Round(V(x, y, z), V(x, y + tall, z), 0.021f, 0.019f, 6, false);
						if (b.Fine && b.Random.Chance(0.8f))
						{
							b.Use(Swatch.Flame);
							b.Lathe(V(x, y + tall, z), new[] { P(0.009f, 0f), P(0.012f, 0.018f), P(0f, 0.055f) }, 4);
						}
					}
				}
				b.Use(Surface.Metal);
				b.Box(-0.58f, 0.2f, 0.05f, 0.58f, 0.215f, 0.48f, 0.003f, 0);
				b.Mark(MarkKind.Candle, V(0f, 1.1f, 0.27f), 1.7f);
			});

			list.Add(LightsPart.Sconce, Facing.Any, "Iron Sconce", b =>
			{
				b.Use(Surface.Metal);
				b.Extrude(new[] { P(0f, 0.2f), P(0.055f, 0.13f), P(0.06f, 0f), P(0.035f, -0.12f), P(0f, -0.19f), P(-0.035f, -0.12f), P(-0.06f, 0f), P(-0.055f, 0.13f) }, 0f, 0.014f, 0.004f, -1, false);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Metal);
					b.Tube(new[] { V(0f, -0.08f, 0.01f), V(k * 0.07f, -0.11f, 0.08f), V(k * 0.115f, -0.06f, 0.13f), V(k * 0.12f, -0.01f, 0.135f) }, 0.009f, 5);
					b.Lathe(V(k * 0.12f, -0.015f, 0.135f), new[] { P(0f, 0f), P(0.035f, 0.01f), P(0.042f, 0.025f), P(0f, 0.022f) }, 9);
					Candle(b, V(k * 0.12f, 0.007f, 0.135f), b.Random.Between(0.09f, 0.14f), 0.018f);
				}
				b.Mark(MarkKind.Candle, V(0f, 0.2f, 0.16f), 1.1f);
			});
			list.Add(LightsPart.Sconce, Facing.Marble, "Mirror Sconce", b =>
			{
				// A polished plate behind the flame gives a room twice the light.
				b.Use(Swatch.Gold);
				b.Lathe(V(0f, 0.08f, 0f), new[] { P(0f, 0f), P(0f, 0.001f) }, 4);
				b.Push(V(0f, 0.08f, 0f));
				b.Extrude(RoundPoints(0f, 0f, 0.17f, b.Sides(18)), 0f, 0.012f, 0f, -1, false);
				b.Use(Swatch.Steel);
				b.Extrude(RoundPoints(0f, 0f, 0.135f, b.Sides(18)), 0.01f, 0.017f, 0f, -1, false);
				if (b.Fine)
				{
					b.Use(Swatch.Gold);
					for (int i = 0; i < 12; i++)
					{
						StructureMath.SinCos(i * 30f, out float s, out float c);
						b.Ball(V(s * 0.17f, c * 0.17f, 0.008f), V(0.02f, 0.02f, 0.014f), 6);
					}
				}
				b.Pop();
				b.Use(Swatch.Gold);
				b.Tube(new[] { V(0f, -0.07f, 0.01f), V(0f, -0.12f, 0.08f), V(0f, -0.06f, 0.13f), V(0f, -0.03f, 0.13f) }, 0.01f, 5);
				b.Lathe(V(0f, -0.035f, 0.13f), new[] { P(0f, 0f), P(0.035f, 0.01f), P(0.045f, 0.03f), P(0f, 0.025f) }, 10);
				Candle(b, V(0f, -0.01f, 0.13f), 0.12f, 0.02f);
				b.Mark(MarkKind.Candle, V(0f, 0.19f, 0.17f), 1.2f);
			});
			list.Add(LightsPart.Sconce, Facing.Timber, "Wooden Sconce", b =>
			{
				b.Use(Surface.Timber);
				b.Extrude(new[] { P(-0.07f, -0.16f), P(0.07f, -0.16f), P(0.07f, 0.22f), P(0f, 0.3f), P(-0.07f, 0.22f) }, 0f, 0.025f, 0.006f, 1, false);
				b.Box(-0.07f, -0.1f, 0.02f, 0.07f, -0.075f, 0.16f, 0.008f, 0, Faces.Back, true);
				b.Beam(V(0f, -0.15f, 0.02f), V(0f, -0.09f, 0.11f), 0.03f, 0.03f, V(0f, 1f, -1f), 0.005f);
				Candle(b, V(0f, -0.075f, 0.1f), 0.12f, 0.024f);
				b.Mark(MarkKind.Candle, V(0f, 0.14f, 0.13f));
			});

			list.Add(LightsPart.Chandelier, Facing.Timber, "Cartwheel Chandelier", b =>
			{
				b.Use(Surface.Timber);
				b.Lathe(V(0f, -0.95f, 0f), new[] { P(0.52f, 0f), P(0.62f, 0f), P(0.62f, 0.09f), P(0.52f, 0.09f), P(0.52f, 0f) }, 20);
				b.Lathe(V(0f, -0.98f, 0f), new[] { P(0f, 0f), P(0.08f, 0f), P(0.1f, 0.07f), P(0.08f, 0.15f), P(0f, 0.15f) }, 10);
				for (int i = 0; i < 6; i++) b.Beam(Round(i * 60f, 0.07f, -0.905f), Round(i * 60f, 0.55f, -0.905f), 0.045f, 0.05f, up, 0.01f);
				b.Use(Surface.Metal);
				if (b.Middling) b.Lathe(V(0f, -0.945f, 0f), new[] { P(0.622f, 0f), P(0.63f, 0f), P(0.63f, 0.08f), P(0.622f, 0.08f) }, 20);
				Chains(b, 3, 0.55f, -0.86f);
				for (int i = 0; i < 6; i++)
				{
					b.Use(Surface.Metal);
					if (b.Middling) b.Lathe(Round(i * 60f + 30f, 0.57f, -0.865f), new[] { P(0.03f, 0f), P(0.05f, 0.02f), P(0f, 0.018f) }, 8);
					Candle(b, Round(i * 60f + 30f, 0.57f, -0.86f), b.Random.Between(0.11f, 0.17f), 0.024f);
				}
				b.Mark(MarkKind.Candle, V(0f, -0.68f, 0f), 2.2f);
			});
			list.Add(LightsPart.Chandelier, Facing.Metal, "Ring Chandelier", b =>
			{
				// Two crowns of iron, one over the other.
				foreach (Vector2 ring in new[] { P(0.68f, -1.25f), P(0.4f, -0.9f) })
				{
					b.Use(Surface.Metal);
					b.Lathe(V(0f, ring.y, 0f), new[] { P(ring.x - 0.012f, 0f), P(ring.x + 0.012f, 0f), P(ring.x + 0.012f, 0.06f), P(ring.x - 0.012f, 0.06f), P(ring.x - 0.012f, 0f) }, 20);
					int count = ring.x > 0.5f ? 10 : 6;
					for (int i = 0; i < count && b.Middling; i++)
					{
						b.Use(Surface.Metal);
						Vector3 at = Round(i * 360f / count, ring.x + 0.04f, ring.y + 0.06f);
						b.Lathe(at, new[] { P(0f, 0f), P(0.035f, 0.005f), P(0.045f, 0.022f), P(0f, 0.02f) }, 8);
						Candle(b, at + V(0f, 0.018f, 0f), b.Random.Between(0.09f, 0.15f), 0.02f);
					}
				}
				Chains(b, 4, 0.67f, -1.2f);
				b.Use(Surface.Metal);
				if (b.Fine) for (int i = 0; i < 4; i++) b.Beam(Round(i * 90f, 0f, -1.22f), Round(i * 90f, 0.67f, -1.22f), 0.02f, 0.02f, up, 0.004f);
				b.Mark(MarkKind.Candle, V(0f, -0.95f, 0f), 2.6f);
			});
			list.Add(LightsPart.Chandelier, Facing.Bone, "Antler Chandelier", b =>
			{
				b.Use(Surface.Bone);
				int antlers = b.Fine ? 6 : 4;
				for (int i = 0; i < antlers; i++)
				{
					b.Push(V(0f, -0.95f, 0f), new Vector3(0f, i * 360f / antlers, 0f));
					b.Tube(new[] { V(-0.1f, 0f, 0.1f), V(0f, -0.09f, 0.32f), V(0.12f, -0.05f, 0.55f), V(0.16f, 0.1f, 0.7f), V(0.12f, 0.26f, 0.74f) }, 0.03f, 6, new[] { 1.3f, 1.1f, 1f, 0.75f, 0.2f });
					if (b.Middling)
					{
						b.Tube(new[] { V(0f, -0.08f, 0.32f), V(-0.12f, 0f, 0.42f), V(-0.16f, 0.14f, 0.44f) }, 0.02f, 5, new[] { 1.2f, 0.9f, 0.25f });
						b.Tube(new[] { V(0.12f, -0.04f, 0.54f), V(0.24f, 0.02f, 0.52f), V(0.3f, 0.15f, 0.5f) }, 0.018f, 5, new[] { 1.2f, 0.9f, 0.25f });
					}
					Candle(b, V(0.05f, -0.045f, 0.45f), 0.13f, 0.024f);
					b.Pop();
					b.Use(Surface.Bone);
				}
				Chains(b, 3, 0.3f, -0.98f);
				b.Mark(MarkKind.Candle, V(0f, -0.72f, 0f), 2.2f);
			});
			list.Add(LightsPart.Chandelier, Facing.Marble, "Gilded Chandelier", b =>
			{
				// Arms that swing out of a turned stem, drops of crystal under every cup.
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, -1.25f, 0f), new[] { P(0f, 0f), P(0.04f, 0.04f), P(0.02f, 0.08f), P(0.12f, 0.16f), P(0.13f, 0.22f), P(0.04f, 0.3f), P(0.025f, 0.5f), P(0.07f, 0.56f), P(0.03f, 0.64f), P(0.02f, 1.2f), P(0f, 1.25f) }, 12);
				int arms = b.Middling ? 8 : 5;
				for (int i = 0; i < arms; i++)
				{
					float a = i * 360f / arms, reach = (i & 1) == 0 ? 0.62f : 0.44f, y = (i & 1) == 0 ? -0.95f : -0.78f;
					b.Use(Surface.Gilded);
					var way = new[] { Round(a, 0.09f, -1.05f), Round(a, reach * 0.55f, -1.16f), Round(a, reach * 0.96f, y - 0.1f), Round(a, reach, y) };
					b.Tube(b.Fine ? Smooth(way, 3) : new List<Vector3>(way), 0.012f, 5);
					if (!b.Middling) continue;
					b.Lathe(Round(a, reach, y - 0.01f), new[] { P(0f, 0f), P(0.04f, 0.01f), P(0.055f, 0.03f), P(0f, 0.025f) }, 9);
					Candle(b, Round(a, reach, y + 0.018f), 0.12f, 0.018f);
					if (!b.Fine) continue;
					b.Use(Surface.Crystal);
					b.Lathe(Round(a, reach, y - 0.12f), new[] { P(0f, 0f), P(0.018f, 0.04f), P(0f, 0.11f) }, 5, 0f, 360f, 10f);
					b.Lathe(Round(a, reach * 0.55f, -1.27f), new[] { P(0f, 0f), P(0.016f, 0.035f), P(0f, 0.1f) }, 5, 0f, 360f, 10f);
				}
				b.Mark(MarkKind.Candle, V(0f, -0.75f, 0f), 2.6f);
			});
			list.Add(LightsPart.Chandelier, Facing.Crystal, "Crystal Chandelier", b =>
			{
				b.Use(Surface.Metal);
				Hoop(b, V(0f, -0.72f, 0f), 0.42f, 0.02f, 18);
				Hoop(b, V(0f, -0.98f, 0f), 0.24f, 0.016f, 14);
				Chains(b, 3, 0.41f, -0.72f);
				b.Use(Surface.Crystal);
				int drops = b.Fine ? 14 : 8;
				for (int i = 0; i < drops; i++)
				{
					bool out_ = i % 3 != 2;
					float tall = b.Random.Between(0.18f, 0.34f);
					b.Lathe(Round(i * 360f / drops, out_ ? 0.42f : 0.24f, (out_ ? -0.72f : -0.98f) - tall), new[] { P(0f, 0f), P(0.035f, tall * 0.65f), P(0.02f, tall * 0.95f), P(0f, tall) }, 6, 0f, 360f, 10f);
				}
				b.Use(Surface.Glow);
				b.Lathe(V(0f, -1.3f, 0f), new[] { P(0f, 0f), P(0.08f, 0.28f), P(0.05f, 0.5f), P(0f, 0.6f) }, 6, 0f, 360f, 10f);
				b.Mark(MarkKind.Magic, V(0f, -0.95f, 0f), 2.2f);
			});
		}

		/// <summary>Chains from the hook to a ring.</summary>
		private static void Chains(PieceBuilder b, int count, float radius, float y)
		{
			for (int i = 0; i < count; i++)
			{
				Vector3 to = Round(i * 360f / count, radius, y);
				if (b.Fine) b.Chain(V(0f, -0.02f, 0f), to, 0f, 0.17f);
				else
				{
					b.Use(Surface.Metal);
					b.Beam(V(0f, -0.02f, 0f), to, 0.018f, 0.018f, up, 0f);
				}
			}
			b.Use(Surface.Metal);
			if (b.Middling) b.Lathe(V(0f, -0.07f, 0f), new[] { P(0f, 0f), P(0.03f, 0.02f), P(0.03f, 0.05f), P(0f, 0.07f) }, 8);
		}

		/// <summary>Candles of every length in a pool of their own wax.</summary>
		private static void Cluster(PieceBuilder b, int count, float radius)
		{
			b.Use(Swatch.Wax);
			b.Lathe(Vector3.zero, new[] { P(radius * 1.15f, 0f), P(radius * 1.05f, 0.01f), P(0f, 0.018f) }, 11, 0f, 360f, 60f);
			for (int i = 0; i < count; i++)
			{
				float r = radius * (float)Math.Sqrt((i + 0.3f) / count) * 0.9f;
				Candle(b, Round(i * 137.5f, r, 0.006f), (0.24f - 0.16f * r / radius) * b.Random.Between(0.7f, 1.15f), b.Random.Between(0.018f, 0.03f));
			}
			b.Mark(MarkKind.Candle, V(0f, 0.3f, 0f), 0.8f + count * 0.06f);
		}
	}
}
