using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Wheels, channels, gates, weirs and hammers.</summary>
	internal static partial class WorksParts
	{
		private static void Water(List<BuiltinPiece> list)
		{
			list.Add(WorksPart.WaterWheel, Facing.Any, "Water Wheel", b =>
			{
				const float r = 2f, half = 0.45f;
				int floats = b.Fine ? 20 : b.Middling ? 12 : 8;
				for (int side = -1; side <= 1; side += 2)
				{
					// The rims are rings of boards.
					b.Push(V(side * half, 0f, 0f), V(0f, 0f, 90f));
					b.Use(Surface.Timber);
					b.Lathe(Vector3.zero, new[] { new Vector2(r - 0.38f, -0.035f), new Vector2(r, -0.035f), new Vector2(r, 0.035f), new Vector2(r - 0.38f, 0.035f), new Vector2(r - 0.38f, -0.035f) }, floats);
					b.Pop();
					for (int k = 0; k < 4; k++)
					{
						double a = Math.PI * k / 4.0;
						Vector3 o = V(0f, (float)Math.Cos(a), (float)Math.Sin(a));
						b.Beam(V(side * (half - 0.08f), 0f, 0f) - o * (r - 0.1f), V(side * (half - 0.08f), 0f, 0f) + o * (r - 0.1f), 0.08f, 0.13f, V(1f, 0f, 0f), 0.01f);
					}
				}
				for (int k = 0; k < floats; k++)
				{
					double a = Math.PI * 2.0 * k / floats;
					Vector3 o = V(0f, (float)Math.Cos(a), (float)Math.Sin(a)), t = V(0f, -(float)Math.Sin(a), (float)Math.Cos(a));
					b.Use(Surface.Furniture);
					b.Beam(o * (r - 0.18f) + t * 0.04f + V(-half, 0f, 0f), o * (r - 0.18f) + t * 0.04f + V(half, 0f, 0f), 0.035f, 0.42f, o + t * 0.45f, 0.005f);
				}
				b.Use(Surface.Timber);
				b.Round(V(-1.25f, 0f, 0f), V(1.25f, 0f, 0f), 0.17f, 0.17f, 12);
				b.Use(Swatch.Iron);
				if (b.Middling) foreach (float x in new[] { -1.1f, -0.6f, 0.6f, 1.1f }) b.Round(V(x - 0.03f, 0f, 0f), V(x + 0.03f, 0f, 0f), 0.182f, 0.182f, 12, false, false);
				b.Use(Surface.Moss);
				if (b.Fine) for (int k = 0; k < 9; k++)
				{
					double a = b.Random.Between(0f, 6.28f);
					b.Boulder(V(b.Random.Chance(0.5f) ? half : -half, (float)Math.Cos(a) * (r - 0.08f), (float)Math.Sin(a) * (r - 0.08f)), V(0.05f, 0.1f, 0.1f), 0.5f, 2);
				}
			});
			list.Add(WorksPart.Race, Facing.Any, "Mill Race", b =>
			{
				for (int side = -1; side <= 1; side += 2)
				{
					float z0 = side > 0 ? 0.65f : -0.95f, z1 = side > 0 ? 0.95f : -0.65f;
					b.Use(Surface.Stone);
					b.Box(-1f, -1f, z0, 1f, -0.02f, z1, 0f, 0, Faces.Bottom);
					b.Use(Surface.StoneTrim);
					int caps = b.Fine ? 4 : b.Middling ? 2 : 1;
					for (int k = 0; k < caps; k++) b.Worn(-1f + 2f * k / caps + 0.003f, -0.03f, z0 - 0.04f, -1f + 2f * (k + 1f) / caps - 0.003f, 0.09f, z1 + 0.04f, 0.015f, 0.02f, 0);
					b.SolidBetween(-1f, -0.9f, z0, 1f, 0.09f, z1);
				}
				b.Use(Swatch.Water);
				b.Quad(V(-1f, -0.35f, -0.66f), V(-1f, -0.35f, 0.66f), V(1f, -0.35f, 0.66f), V(1f, -0.35f, -0.66f));
				if (!b.Fine) return;
				b.Use(Swatch.FlowerWhite);
				for (int k = 0; k < 4; k++)
				{
					float x = b.Random.Between(-0.9f, 0.5f), z = b.Random.Between(-0.5f, 0.5f);
					b.Box(x, -0.349f, z, x + b.Random.Between(0.2f, 0.4f), -0.343f, z + 0.018f);
				}
			}).Joins = true;
			list.Add(WorksPart.Flume, Facing.Any, "Flume", b =>
			{
				b.Wood(-1f, 0f, -0.3f, 1f, 0.05f, 0.3f, 0, Surface.Board, 0f);
				b.Wood(-1f, 0.05f, -0.3f, 1f, 0.42f, -0.25f, 0, Surface.Board, 0f);
				b.Wood(-1f, 0.05f, 0.25f, 1f, 0.42f, 0.3f, 0, Surface.Board, 0f);
				foreach (float x in new[] { -0.6f, 0.6f })
				{
					b.Wood(x - 0.04f, -0.08f, -0.42f, x + 0.04f, 0f, 0.42f, 2, Surface.Timber);
					if (!b.Middling) continue;
					for (int k = -1; k <= 1; k += 2) b.Wood(x - 0.035f, -0.08f, k * 0.345f - 0.045f, x + 0.035f, 0.5f, k * 0.345f + 0.045f, 1, Surface.Timber);
					b.Wood(x - 0.03f, 0.46f, -0.42f, x + 0.03f, 0.52f, 0.42f, 2, Surface.Timber);
				}
				b.Use(Swatch.Water);
				b.Quad(V(-1f, 0.29f, -0.25f), V(-1f, 0.29f, 0.25f), V(1f, 0.29f, 0.25f), V(1f, 0.29f, -0.25f));
				if (b.Fine)
				{
					b.Use(Surface.Moss);
					for (int k = 0; k < 4; k++) b.Boulder(V(b.Random.Between(-0.9f, 0.9f), b.Random.Between(0f, 0.12f), b.Random.Chance(0.5f) ? 0.3f : -0.3f), V(0.13f, 0.06f, 0.03f), 0.4f, 2);
				}
				b.SolidBetween(-1f, 0f, -0.32f, 1f, 0.45f, 0.32f);
			}).Joins = true;
			list.Add(WorksPart.FlumeTrestle, Facing.Any, "Flume Trestle", b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.StoneTrim);
					b.Worn(-0.18f, -0.25f, k * 0.72f - 0.18f, 0.18f, 0.1f, k * 0.72f + 0.18f, 0.03f, 0.03f);
					b.Use(Surface.Timber);
					b.Beam(V(0f, 0.05f, k * 0.72f), V(0f, 2.9f, k * 0.3f), 0.13f, 0.13f, V(1f, 0f, 0f), 0.015f);
					if (b.Middling) b.Beam(V(0.07f, 0.55f, k * 0.66f), V(0.07f, 2.1f, -k * 0.42f), 0.04f, 0.1f, V(0f, 0f, 1f), 0.01f);
				}
				b.Wood(-0.08f, 2.84f, -0.52f, 0.08f, 3f, 0.52f, 2, Surface.Timber, 0.015f);
				b.SolidBetween(-0.1f, 0f, -0.75f, 0.1f, 2f, 0.75f);
			});
			list.Add(WorksPart.FlumeBracket, Facing.Any, "Flume Bracket", b =>
			{
				b.Use(Surface.Timber);
				b.Beam(V(0f, -0.09f, -0.35f), V(0f, -0.09f, 1.95f), 0.16f, 0.18f, Up, 0.02f);
				b.Beam(V(0f, -1.55f, -0.3f), V(0f, -0.16f, 1.6f), 0.13f, 0.14f, Up, 0.015f);
				b.Use(Swatch.Iron);
				if (b.Middling) b.Box(-0.1f, -0.2f, 1.4f, 0.1f, 0.01f, 1.46f, 0.005f);
				b.Wood(-0.05f, 0f, 1.82f, 0.05f, 1.0f, 1.92f, 1, Surface.Timber);
			});
			list.Add(WorksPart.Sluice, Facing.Any, "Sluice Gate", b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.StoneTrim);
					b.Worn(k > 0 ? 0.65f : -1.25f, -0.95f, -0.45f, k > 0 ? 1.25f : -0.65f, 0.16f, 0.45f, 0.03f, 0.03f);
					b.SolidBetween(k > 0 ? 0.65f : -1.25f, -0.9f, -0.45f, k > 0 ? 1.25f : -0.65f, 0.16f, 0.45f);
					b.Wood(k * 0.78f - 0.12f, -0.9f, -0.14f, k * 0.78f + 0.12f, 1.75f, 0.14f, 1, Surface.Timber, 0.02f);
				}
				b.Wood(-1.05f, 1.68f, -0.17f, 1.05f, 1.92f, 0.17f, 0, Surface.Timber, 0.025f);
				// The gate, half drawn, and the toothed bars it is wound up by.
				for (int i = 0; i < 4; i++) b.Wood(-0.66f, -0.55f + i * 0.24f, -0.045f, 0.66f, -0.32f + i * 0.24f, 0.045f, 0, Surface.Board, 0.01f);
				b.Use(Swatch.Iron);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.3f - 0.03f, -0.4f, 0.045f, k * 0.3f + 0.03f, 2.35f, 0.075f, 0.005f, 1);
					if (b.Fine) for (int i = 0; i < 14; i++) b.Box(k * 0.3f - 0.03f, 0.75f + i * 0.11f, 0.075f, k * 0.3f + 0.03f, 0.8f + i * 0.11f, 0.105f);
				}
				b.Round(V(-0.7f, 2.05f, 0.14f), V(0.95f, 2.05f, 0.14f), 0.045f, 0.045f, 8);
				foreach (float x in new[] { -0.55f, 0.55f }) b.Wood(x - 0.05f, 1.9f, 0.05f, x + 0.05f, 2.15f, 0.23f, 1, Surface.Timber);
				b.Use(Swatch.Iron);
				for (int k = 0; k < 2; k++)
				{
					b.Push(V(0.9f, 2.05f, 0.14f), V(k * 90f + 20f, 0f, 0f));
					b.Round(V(0f, -0.45f, 0f), V(0f, 0.45f, 0f), 0.016f, 0.016f, 5);
					b.Pop();
				}
				b.Wood(-1.2f, 0.16f, -0.95f, 1.2f, 0.22f, -0.5f, 0, Surface.Board);
				b.Wood(-1.15f, -0.9f, -0.72f, -1.0f, 0.17f, -0.58f, 1, Surface.Timber);
				b.Wood(1.0f, -0.9f, -0.72f, 1.15f, 0.17f, -0.58f, 1, Surface.Timber);
				b.SolidBetween(-1.2f, 0.12f, -0.95f, 1.2f, 0.22f, -0.5f);
				b.SolidBetween(-0.9f, -0.6f, -0.14f, 0.9f, 2f, 0.14f);
				// What gets through under it.
				b.Use(Swatch.FlowerWhite);
				if (b.Middling) b.Boulder(V(0f, -0.38f, 0.32f), V(0.55f, 0.09f, 0.26f), 0.6f, 3);
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(WorksPart.Weir, Facing.Any, $"Weir {i + 1}", b =>
				{
					b.Use(Surface.Stone);
					b.Hexa(new[] { V(-1f, -1.2f, -0.75f), V(1f, -1.2f, -0.75f), V(-1f, 0f, -0.45f), V(1f, 0f, -0.45f), V(-1f, -1.2f, 1.7f), V(1f, -1.2f, 1.7f), V(-1f, -0.06f, 0f), V(1f, -0.06f, 0f) }, 0f, 0, Faces.Bottom);
					b.SolidBetween(-1f, -1.2f, -0.6f, 1f, -0.1f, 0.5f);
					// Water bends over the crest, runs thin down the stones and breaks at the foot.
					int across = b.Fine ? 8 : b.Middling ? 4 : 1, down = b.Fine ? 8 : 4;
					var sheet = new Vector3[across + 1, down + 1];
					for (int s = 0; s <= across; s++)
					{
						float x = -1f + 2f * s / across, wave = s == 0 || s == across ? 0f : b.Random.Between(-0.025f, 0.035f);
						for (int d = 0; d <= down; d++)
						{
							float t = d / (float)down, z = -1.1f + 2.75f * t;
							float y = z < -0.25f ? 0.13f : 0.13f - 0.95f * (float)Math.Pow((z + 0.25f) / 1.9f, 0.9);
							sheet[s, down - d] = V(x, y + wave * Math.Min(1f, t * 2f), z);
						}
					}
					b.Use(Swatch.Water);
					b.Net(sheet, 80f);
					if (!b.Middling) return;
					b.Use(Swatch.FlowerWhite);
					for (int k = 0; k < (b.Fine ? 9 : 4); k++)
					{
						float x = b.Random.Between(-0.85f, 0.85f);
						b.Boulder(V(x, -0.78f, 1.55f + b.Random.Between(-0.12f, 0.2f)), V(b.Random.Between(0.13f, 0.28f), 0.09f, 0.14f), 0.6f, 2);
						if (b.Fine) b.Tube(new[] { V(x, 0.04f, 0.05f), V(x + 0.03f, -0.3f, 0.75f), V(x, -0.66f, 1.42f) }, 1f, 3, new[] { 0.012f, 0.035f, 0.02f });
					}
					if (look == 1) b.Stone(V(0.35f, -0.35f, 0.9f), 0.27f);
				}).Joins = true;
			}
			list.Add(WorksPart.TripHammer, Facing.Any, "Trip Hammer", b =>
			{
				b.Wood(-0.7f, 0f, -0.16f, 0.7f, 0.2f, 0.16f, 0, Surface.Timber, 0.03f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(k * 0.34f - 0.1f, 0.15f, -0.12f, k * 0.34f + 0.1f, 1.45f, 0.12f, 1, Surface.Timber, 0.02f);
					b.Wood(k * 0.9f - 0.1f, 0f, -1.5f, k * 0.9f + 0.1f, 0.88f, -1.22f, 1, Surface.Timber, 0.02f);
				}
				b.Wood(-0.5f, 1.38f, -0.13f, 0.5f, 1.58f, 0.13f, 0, Surface.Timber, 0.02f);
				// The helve rocks on its pin; the cams press its tail down.
				b.Use(Surface.Timber);
				b.Beam(V(0f, 1.18f, -1.15f), V(0f, 0.92f, 1.45f), 0.2f, 0.24f, Up, 0.03f);
				b.Use(Swatch.Iron);
				b.Round(V(-0.42f, 1.06f, 0f), V(0.42f, 1.06f, 0f), 0.05f, 0.05f, 8);
				b.Box(-0.16f, 0.62f, 1.2f, 0.16f, 1.18f, 1.55f, 0.03f);
				b.Use(Surface.Timber);
				b.Round(V(-1.35f, 0.98f, -1.36f), V(1.35f, 0.98f, -1.36f), 0.16f, 0.16f, 10);
				b.Use(Swatch.Iron);
				for (int k = 0; k < 4; k++)
				{
					b.Push(V(0f, 0.98f, -1.36f), V(k * 90f + 25f, 0f, 0f));
					b.Box(-0.07f, 0.1f, -0.05f, 0.07f, 0.32f, 0.05f, 0.012f);
					b.Pop();
				}
				// The anvil on a butt of oak.
				b.LogWithEnds(V(0f, 0f, 1.38f), V(0f, 0.38f, 1.38f), 0.33f, 0.31f, 12);
				b.Use(Swatch.Iron);
				b.Box(-0.2f, 0.36f, 1.18f, 0.2f, 0.6f, 1.58f, 0.03f);
				b.Use(Swatch.Ember);
				b.Box(-0.05f, 0.6f, 1.2f, 0.55f, 0.65f, 1.3f, 0.01f);
				b.SolidBetween(-0.5f, 0f, -1.5f, 0.5f, 1.5f, 1.72f);
				b.SolidBetween(-1.3f, 0f, -1.55f, 1.3f, 1.1f, -1.2f);
			});
		}
	}
}
