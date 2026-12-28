using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands in the shops of dyers, tanners, weavers, potters, coopers and the rest.</summary>
	internal static partial class WorksParts
	{
		private static void Trades(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(WorksPart.ClothRack, Facing.Any, $"Cloth Rack {i + 1}", b =>
				{
					for (int k = -1; k <= 1; k += 2)
					{
						b.Pole(V(k * 1.5f, -0.4f, 0f), V(k * 1.52f, 2.7f, 0f), 0.06f, 0.05f);
						b.Pole(V(k * 1.5f, -0.2f, -0.75f), V(k * 1.5f, 1.7f, 0f), 0.04f, 0.035f);
						b.SolidBetween(k * 1.5f - 0.07f, 0f, -0.1f, k * 1.5f + 0.07f, 2.6f, 0.1f);
						b.SolidBetween(k * 1.5f - 0.06f, 0f, -0.7f, k * 1.5f + 0.06f, 1.4f, -0.1f);
					}
					b.Pole(V(-1.6f, 2.55f, 0f), V(1.6f, 2.55f, 0f), 0.04f, 0.036f, 0.3f);
					Swatch[] dyes = look == 0 ? new[] { Swatch.BookBlue, Swatch.FlowerYellow, Swatch.Red } : look == 1 ? new[] { Swatch.Green, Swatch.Linen, Swatch.Purple } : new[] { Swatch.Ember, Swatch.Blue, Swatch.BookRed };
					for (int k = 0; k < 3; k++)
					{
						// Each length is thrown over the pole and hangs down on both sides.
						float x0 = -1.4f + k * 0.95f, x1 = x0 + b.Random.Between(0.78f, 0.88f), front = b.Random.Between(1.7f, 2.2f), rear = b.Random.Between(0.7f, 1.6f), wave = b.Random.Between(0f, 6f);
						b.Use(dyes[k]);
						b.Sheet((u, v) =>
						{
							float t = v * (front + rear), x = x0 + (x1 - x0) * u, fold = 0.05f * (float)Math.Sin(u * 11f + wave);
							if (t < rear) return V(x, 2.6f - (rear - t), -0.05f - fold * Math.Min(1f, rear - t));
							return V(x, 2.6f - (t - rear), 0.05f + fold * Math.Min(1f, t - rear));
						}, 7, 12);
					}
				});
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(WorksPart.TanPit, Facing.Any, $"Tan Pit {i + 1}", b =>
				{
					const float x = 0.9f, z = 0.65f;
					b.Use(look == 0 ? Surface.StoneTrim : Surface.Timber);
					for (int k = -1; k <= 1; k += 2)
					{
						b.Worn(-x - 0.16f, -0.25f, k > 0 ? z : -z - 0.16f, x + 0.16f, 0.12f, k > 0 ? z + 0.16f : -z, 0.02f, 0.02f, 0);
						b.Worn(k > 0 ? x : -x - 0.16f, -0.25f, -z, k > 0 ? x + 0.16f : -x, 0.115f, z, 0.02f, 0.02f, 2);
					}
					b.Use(look == 0 ? Swatch.Soot : Swatch.Leather);
					b.Quad(V(-x, 0.05f, -z), V(-x, 0.05f, z), V(x, 0.05f, z), V(x, 0.05f, -z));
					// Hides lie in the liquor, one hangs over a pole across the pit.
					b.Pole(V(-x - 0.2f, 0.17f, 0.12f), V(x + 0.2f, 0.17f, 0.05f), 0.035f, 0.03f, 0.2f, Surface.Furniture, 6);
					b.Use(Surface.Hide);
					if (b.Middling) b.Sheet((u, v) => V(-0.5f + u * 0.95f, v < 0.5f ? 0.21f - (0.5f - v) * 0.36f : 0.21f - (v - 0.5f) * 0.4f, 0.09f + (v - 0.5f) * 0.42f + 0.02f * (float)Math.Sin(u * 9f)), 6, 6);
					if (b.Fine) b.Boulder(V(0.55f, 0.06f, -0.35f), V(0.28f, 0.045f, 0.2f), 0.5f, 3);
					b.SolidBetween(-x - 0.16f, 0f, -z - 0.16f, x + 0.16f, 0.2f, z + 0.16f);
				});
			}
			list.Add(WorksPart.HideBeam, Facing.Any, "Hide Beam", b =>
			{
				b.Push(V(0f, 0.86f, -0.42f), V(28f, 0f, 0f));
				var half = new List<Vector2>();
				for (int k = 0; k <= 8; k++)
				{
					double a = Math.PI * (k / 8.0 - 0.5);
					half.Add(new Vector2((float)Math.Sin(a) * 0.24f, (float)Math.Cos(a) * 0.2f));
				}
				b.Use(Surface.Timber);
				b.Extrude(half, -0.25f, 1.45f, 0.012f, 2);
				b.Use(Surface.Hide);
				b.Sheet((u, v) =>
				{
					double a = Math.PI * (u - 0.5) * 1.05;
					float r = 0.225f + 0.02f * (float)Math.Sin(v * 9f + u * 5f), drop = Math.Max(0f, (float)Math.Abs(u - 0.5f) * 2f - 0.8f);
					return V((float)Math.Sin(a) * (r + 0.03f), (float)Math.Cos(a) * r - drop * 0.5f, -0.1f + v * 1.05f);
				}, 8, 6);
				b.Pop();
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.32f, 0f, -0.55f), V(k * 0.1f, 0.88f, -0.42f), 0.08f, 0.08f, V(1f, 0f, 0f), 0.012f);
				b.Use(Swatch.Steel);
				b.Tube(new[] { V(-0.26f, 1.02f, -0.15f), V(0f, 1.0f, -0.05f), V(0.26f, 1.02f, -0.15f) }, 0.012f, 4);
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.24f, 1.02f, -0.14f), V(k * 0.37f, 1.03f, -0.2f), 0.02f, 0.018f, 6);
				b.SolidBetween(-0.3f, 0f, -0.55f, 0.3f, 0.9f, 0.8f);
			});
			list.Add(WorksPart.Loom, Facing.Any, "Loom", b =>
			{
				for (int x = -1; x <= 1; x += 2)
				{
					foreach (float z in new[] { 0.12f, 1.42f }) b.Wood(x * 0.85f - 0.05f, 0f, z - 0.05f, x * 0.85f + 0.05f, z < 1f ? 2.0f : 1.05f, z + 0.05f, 1);
					b.Wood(x * 0.85f - 0.035f, 0.78f, 0.1f, x * 0.85f + 0.035f, 0.9f, 1.45f, 2);
					b.Wood(x * 0.85f - 0.035f, 0.2f, 0.1f, x * 0.85f + 0.035f, 0.3f, 1.45f, 2);
					b.Use(Surface.Furniture);
					b.Beam(V(x * 0.85f, 1.92f, 0.1f), V(x * 0.85f, 1.92f, 0.95f), 0.06f, 0.08f, Up, 0.01f);
				}
				b.Use(Surface.Furniture);
				b.Round(V(-0.9f, 0.95f, 0.1f), V(0.9f, 0.95f, 0.1f), 0.07f, 0.07f, 9);
				b.Round(V(-0.9f, 0.86f, 1.4f), V(0.9f, 0.86f, 1.4f), 0.06f, 0.06f, 9);
				b.Round(V(-0.88f, 0.42f, 1.32f), V(0.88f, 0.42f, 1.32f), 0.09f, 0.09f, 9);
				// The warp from beam to beam, woven cloth on this side of the reed.
				b.Use(Swatch.Linen);
				b.Plank(new[] { V(0.7f, 1.02f, 0.1f), V(0.7f, 0.92f, 1.4f) }, new[] { V(-0.7f, 1.02f, 0.1f), V(-0.7f, 0.92f, 1.4f) }, 0.006f);
				b.Use(Swatch.Red);
				b.Plank(new[] { V(0.68f, 0.965f, 0.92f), V(0.68f, 0.93f, 1.38f), V(0.68f, 0.86f, 1.475f), V(0.68f, 0.45f, 1.42f) }, new[] { V(-0.68f, 0.965f, 0.92f), V(-0.68f, 0.93f, 1.38f), V(-0.68f, 0.86f, 1.475f), V(-0.68f, 0.45f, 1.42f) }, 0.008f);
				if (b.Fine)
				{
					b.Use(Swatch.Cream);
					for (int k = 0; k < 4; k++) b.Box(-0.66f, 0.972f - k * 0.008f, 1.0f + k * 0.1f, 0.66f, 0.98f - k * 0.008f, 1.03f + k * 0.1f);
				}
				foreach (float z in new[] { 0.55f, 0.68f, 0.85f })
				{
					b.Wood(-0.78f, 1.16f, z - 0.015f, 0.78f, 1.2f, z + 0.015f, 0);
					b.Wood(-0.78f, 0.74f, z - 0.015f, 0.78f, 0.78f, z + 0.015f, 0);
					b.Use(Swatch.Sack);
					if (b.Middling) for (int k = 0; k < (b.Fine ? 22 : 8); k++) b.Round(V(-0.7f + 1.4f * k / (b.Fine ? 21f : 7f), 0.78f, z), V(-0.7f + 1.4f * k / (b.Fine ? 21f : 7f), 1.16f, z), 0.005f, 0.005f, 3, false, false);
					b.Use(Swatch.Rope);
					foreach (float x in new[] { -0.6f, 0.6f }) b.Round(V(x, 1.2f, z), V(x, 1.9f, 0.7f), 0.006f, 0.006f, 3, false, false);
				}
				b.Wood(-0.95f, 1.88f, 0.62f, 0.95f, 1.98f, 0.76f, 0);
				b.Wood(-0.55f, 0.48f, 1.62f, 0.55f, 0.54f, 1.9f, 0);
				for (int k = -1; k <= 1; k += 2) b.Wood(k * 0.48f - 0.03f, 0f, 1.65f, k * 0.48f + 0.03f, 0.48f, 1.87f, 1);
				b.SolidBetween(-0.9f, 0f, 0.05f, 0.9f, 1.4f, 1.48f);
			});
			list.Add(WorksPart.SpinningWheel, Facing.Any, "Spinning Wheel", b =>
			{
				b.Push(V(0f, 0f, 0f), V(0f, 90f, 0f));
				b.Wheel(V(0f, 0.72f, -0.18f), 0.42f, 0.035f, 9);
				b.Pop();
				b.Use(Surface.Furniture);
				b.Beam(V(-0.42f, 0.36f, 0f), V(0.6f, 0.46f, 0f), 0.13f, 0.05f, Up, 0.012f);
				b.Round(V(-0.32f, 0.38f, -0.05f), V(-0.45f, 0f, -0.2f), 0.022f, 0.017f, 6);
				b.Round(V(-0.32f, 0.38f, 0.05f), V(-0.45f, 0f, 0.2f), 0.022f, 0.017f, 6);
				b.Round(V(0.45f, 0.44f, 0f), V(0.62f, 0f, 0f), 0.022f, 0.017f, 6);
				foreach (float z in new[] { -0.08f, 0.08f }) b.Round(V(-0.18f, 0.4f, z * 0.8f), V(-0.18f, 0.76f, z), 0.018f, 0.014f, 6);
				b.Round(V(0.5f, 0.45f, 0f), V(0.5f, 0.78f, 0f), 0.02f, 0.016f, 6);
				b.Round(V(0.4f, 0.74f, 0f), V(0.62f, 0.76f, 0f), 0.028f, 0.02f, 7);
				b.Round(V(0.35f, 0.44f, 0.04f), V(0.28f, 1.15f, 0.06f), 0.014f, 0.01f, 5);
				b.Use(Swatch.Cream);
				b.Boulder(V(0.28f, 1.08f, 0.06f), V(0.08f, 0.17f, 0.08f), 0.3f, 3);
				if (b.Middling) b.Basket(V(0.15f, 0f, 0.45f), 0.19f, 0.18f, Swatch.Cream, 0.08f);
				b.SolidBetween(-0.45f, 0f, -0.2f, 0.6f, 1.0f, 0.2f);
			});
			list.Add(WorksPart.PotterWheel, Facing.Any, "Potter's Wheel", b =>
			{
				for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) b.Wood(x * 0.48f - 0.04f, 0f, z * 0.42f - 0.04f, x * 0.48f + 0.04f, 0.8f, z * 0.42f + 0.04f, 1);
				b.Wood(-0.55f, 0.74f, -0.5f, 0.55f, 0.8f, -0.12f, 0);
				b.Wood(-0.55f, 0.74f, 0.32f, 0.55f, 0.8f, 0.5f, 0);
				b.Use(Surface.StoneTrim);
				b.Lathe(V(0f, 0.16f, 0.05f), new[] { new Vector2(0f, 0f), new Vector2(0.42f, 0f), new Vector2(0.42f, 0.08f), new Vector2(0f, 0.08f) }, 16);
				b.Use(Surface.Furniture);
				b.Round(V(0f, 0.02f, 0.05f), V(0f, 0.84f, 0.05f), 0.035f, 0.035f, 7);
				b.Lathe(V(0f, 0.84f, 0.05f), new[] { new Vector2(0f, 0f), new Vector2(0.18f, 0f), new Vector2(0.18f, 0.03f), new Vector2(0f, 0.03f) }, 14);
				b.Pot(V(0f, 0.87f, 0.05f), 0.13f, 0.26f, Swatch.Clay, 0.6f, 12);
				b.Pot(V(-0.38f, 0.8f, -0.3f), 0.08f, 0.13f, Swatch.Clay, 0.8f);
				b.Use(Swatch.Clay);
				b.Boulder(V(0.36f, 0.87f, -0.3f), V(0.13f, 0.09f, 0.11f), 0.3f, 3);
				b.Bucket(V(0.75f, 0f, 0.15f), Swatch.Water, 0.7f, 0.8f, 30f);
				b.SolidBetween(-0.55f, 0f, -0.5f, 0.55f, 0.95f, 0.5f);
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(WorksPart.PotShelf, Facing.Any, $"Pot Shelf {i + 1}", b =>
				{
					for (int k = -1; k <= 1; k += 2) b.Wood(k * 0.92f - 0.03f, 0f, 0.02f, k * 0.92f + 0.03f, 1.9f, 0.42f, 1);
					for (int r = 0; r < 4; r++)
					{
						float y = 0.12f + r * 0.5f;
						b.Wood(-0.95f, y, 0f, 0.95f, y + 0.035f, 0.44f, 0);
						int pots = b.Middling ? r == 0 ? 3 : 5 : 0;
						for (int k = 0; k < pots; k++)
						{
							if (b.Random.Chance(0.12f)) continue;
							float x = -0.76f + 1.52f * k / (pots - 1f), size = r == 0 ? 0.17f : b.Random.Between(0.08f, 0.13f);
							b.Pot(V(x, y + 0.035f, 0.21f), size, size * b.Random.Between(1.5f, 2.5f), b.Random.Pick(Swatch.Clay, Swatch.Clay, look == 0 ? Swatch.Cream : Swatch.Bread, look == 0 ? Swatch.BookBlue : Swatch.Leather), b.Random.Between(0.4f, 0.8f), 9);
						}
					}
					b.SolidBetween(-0.95f, 0f, 0f, 0.95f, 1.9f, 0.44f);
				});
			}
			list.Add(WorksPart.AlchemyBench, Facing.Any, "Alchemy Bench", b =>
			{
				b.Wood(-1.1f, 0.8f, 0.02f, 1.1f, 0.9f, 0.76f, 0, Surface.Furniture, 0.02f);
				for (int x = -1; x <= 1; x += 2) foreach (float z in new[] { 0.1f, 0.66f }) b.Wood(x * 0.98f - 0.05f, 0f, z - 0.05f, x * 0.98f + 0.05f, 0.8f, z + 0.05f, 1);
				b.Wood(-1.0f, 0.2f, 0.08f, 1.0f, 0.24f, 0.7f, 0);
				b.Wood(-0.95f, 1.45f, 0f, 0.95f, 1.49f, 0.24f, 0);
				b.SolidBetween(-1.1f, 0f, 0.02f, 1.1f, 1f, 0.76f);
				if (!b.Middling) return;
				void Flask(Vector3 at, float r, Swatch liquor, bool tall)
				{
					b.Use(liquor);
					b.Lathe(at, tall ? new[] { new Vector2(r * 0.7f, 0f), new Vector2(r * 0.75f, r * 2.6f), new Vector2(0f, r * 2.6f) } : new[] { new Vector2(r * 0.5f, 0f), new Vector2(r, r * 0.8f), new Vector2(r * 0.8f, r * 1.4f), new Vector2(0f, r * 1.45f) }, 10);
					b.Use(Swatch.Steel);
					b.Lathe(at, tall ? new[] { new Vector2(r * 0.76f, r * 2.6f), new Vector2(r * 0.76f, r * 3.2f), new Vector2(r * 0.66f, r * 3.2f), new Vector2(r * 0.66f, r * 2.6f) } : new[] { new Vector2(r * 0.82f, r * 1.4f), new Vector2(r * 0.25f, r * 2f), new Vector2(r * 0.22f, r * 2.9f), new Vector2(r * 0.32f, r * 3f), new Vector2(r * 0.2f, r * 2.9f) }, 10);
				}
				Flask(V(-0.8f, 0.9f, 0.3f), 0.09f, Swatch.Leaf, false);
				Flask(V(-0.55f, 0.9f, 0.52f), 0.06f, Swatch.Purple, true);
				Flask(V(0.7f, 0.9f, 0.55f), 0.07f, Swatch.Red, false);
				Flask(V(0.92f, 0.9f, 0.3f), 0.06f, Swatch.FlowerYellow, true);
				for (int k = 0; k < 7; k++) Flask(V(-0.82f + k * 0.27f, 1.49f, 0.12f), 0.05f, b.Random.Pick(Swatch.Blue, Swatch.Ember, Swatch.Leaf, Swatch.Purple, Swatch.FlowerPink, Swatch.Water), k % 2 == 0);
				// The retort over its lamp, dripping into a phial.
				b.Use(Swatch.Iron);
				for (int k = 0; k < 3; k++) b.Round(On(k * 120f, 0.13f, 0.9f) + V(-0.12f, 0f, 0.42f), On(k * 120f, 0.09f, 1.14f) + V(-0.12f, 0f, 0.42f), 0.008f, 0.008f, 4);
				b.Use(Swatch.Water);
				b.Ball(V(-0.12f, 1.24f, 0.42f), V(0.13f, 0.12f, 0.13f), 11);
				b.Tube(Smooth(new[] { V(-0.12f, 1.32f, 0.42f), V(-0.02f, 1.42f, 0.42f), V(0.2f, 1.3f, 0.44f), V(0.4f, 1.1f, 0.46f) }, 3), 1f, 7, Taper(10, 0.05f, 0.012f));
				BuiltinPieces.Flame(b, V(-0.12f, 0.95f, 0.42f), 0.035f, 0.14f);
				b.Mark(MarkKind.Candle, V(-0.12f, 1.05f, 0.42f), 0.8f);
				Flask(V(0.41f, 0.9f, 0.46f), 0.05f, Swatch.Ember, false);
				// A mortar, an open book, a skull that means business.
				b.Use(Surface.StoneTrim);
				b.Lathe(V(0.25f, 0.9f, 0.22f), new[] { new Vector2(0.06f, 0f), new Vector2(0.1f, 0.12f), new Vector2(0.085f, 0.12f), new Vector2(0.03f, 0.04f) }, 10);
				b.Use(Swatch.Paper);
				b.Box(-0.52f, 0.9f, 0.12f, -0.36f, 0.925f, 0.34f, 0.006f);
				b.Box(-0.35f, 0.9f, 0.12f, -0.19f, 0.925f, 0.34f, 0.006f);
				b.Mark(MarkKind.Magic, V(0f, 1.6f, 0.4f), 0.35f);
			});
			list.Add(WorksPart.CooperBlock, Facing.Any, "Cooper's Cask", b =>
			{
				// Half made: staves held in a hoop above, spread below round a fire that bends them.
				int staves = b.Fine ? 16 : 9;
				for (int k = 0; k < staves; k++)
				{
					float a = k * 360f / staves, w = 0.155f * 16f / staves;
					b.Push(Vector3.zero, V(0f, a, 0f));
					b.Use(Surface.Furniture);
					b.Hexa(new[] { V(-w * 0.62f, 0.02f, 0.46f), V(w * 0.62f, 0.02f, 0.46f), V(-w * 0.42f, 0.95f, 0.28f), V(w * 0.42f, 0.95f, 0.28f), V(-w * 0.62f, 0.02f, 0.49f), V(w * 0.62f, 0.02f, 0.49f), V(-w * 0.42f, 0.95f, 0.31f), V(w * 0.42f, 0.95f, 0.31f) }, 0.006f, 1);
					b.Pop();
				}
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0.8f, 0f), new[] { new Vector2(0.345f, 0f), new Vector2(0.36f, 0f), new Vector2(0.35f, 0.06f), new Vector2(0.335f, 0.06f) }, 16);
				b.Lathe(V(0f, 0.6f, 0f), new[] { new Vector2(0.385f, 0f), new Vector2(0.4f, 0f), new Vector2(0.385f, 0.06f), new Vector2(0.37f, 0.06f) }, 16);
				BuiltinPieces.Flame(b, V(0f, 0.05f, 0f), 0.16f, 0.6f);
				b.Mark(MarkKind.Fire, V(0f, 0.7f, 0f), 0.6f);
				b.LogWithEnds(V(0.95f, 0f, 0.2f), V(0.95f, 0.55f, 0.2f), 0.24f, 0.23f, 10);
				b.Use(Swatch.Iron);
				for (int k = 0; k < 3; k++) b.Lathe(V(0.95f, 0.55f + k * 0.045f, 0.2f), new[] { new Vector2(0.29f, 0f), new Vector2(0.30f, 0f), new Vector2(0.30f, 0.04f), new Vector2(0.29f, 0.04f), new Vector2(0.29f, 0f) }, 14);
				b.Use(Surface.Furniture);
				for (int k = 0; k < (b.Middling ? 9 : 2); k++) b.Beam(V(-1.05f + k % 3 * 0.12f, 0.05f + k / 3 * 0.05f, -0.45f), V(-1.02f + k % 3 * 0.12f, 0.05f + k / 3 * 0.05f, 0.5f), 0.1f, 0.035f, Up, 0.006f);
				b.Solid(V(0f, 0.5f, 0f), V(0.85f, 1f, 0.85f));
				b.Solid(V(0.95f, 0.3f, 0.2f), V(0.5f, 0.65f, 0.5f));
			});
			list.Add(WorksPart.BoatFrame, Facing.Any, "Boat On The Stocks", b =>
			{
				// Keel, stem and stern, ribs, and the first strakes on one side.
				float Half(float t) => 1.25f * (float)Math.Pow(Math.Max(0.0, Math.Sin(Math.PI * (0.06 + 0.88 * t))), 0.7);
				float Sheer(float t) => 1.55f + 0.75f * (float)Math.Pow(Math.Abs(t - 0.48f) * 2f, 2.2);
				float Keel(float t) => 0.55f + 0.18f * (float)Math.Pow(Math.Abs(t - 0.5f) * 2f, 4);
				const float z0 = -3f, length = 6f;
				for (int k = 0; k < 4; k++) b.Wood(-0.45f, 0f, z0 + 0.9f + k * 1.4f, 0.45f, 0.5f, z0 + 1.15f + k * 1.4f, 0, Surface.Timber, 0.025f);
				b.Use(Surface.Timber);
				var keel = new List<Vector3>();
				for (int k = 0; k <= 8; k++) keel.Add(V(0f, Keel(k / 8f), z0 + length * k / 8f));
				keel.Add(V(0f, 1.2f, z0 + length + 0.32f));
				keel.Add(V(0f, 2.15f, z0 + length + 0.5f));
				keel.Insert(0, V(0f, 1.2f, z0 - 0.22f));
				keel.Insert(0, V(0f, 2.0f, z0 - 0.32f));
				for (int k = 0; k + 1 < keel.Count; k++) b.Beam(keel[k], keel[k + 1], 0.13f, 0.17f, k < 2 || k > 9 ? V(0f, 0f, 1f) : Up, 0.012f);
				Vector3 Rib(float t, double a) // 0 at the keel, 1 at the sheer
				{
					float half = Half(t), low = Keel(t) + 0.06f, high = Sheer(t);
					return V(half * (float)Math.Pow(Math.Sin(a * Math.PI * 0.5), 0.75), low + (high - low) * (float)Math.Pow(a, 1.7), z0 + length * t);
				}
				int ribs = b.Fine ? 11 : b.Middling ? 7 : 4, steps = b.Fine ? 6 : 4;
				for (int k = 0; k < ribs; k++) for (int s = -1; s <= 1; s += 2)
				{
					float t = 0.08f + 0.84f * k / (ribs - 1f);
					var path = new List<Vector3>();
					for (int i = 0; i <= steps; i++)
					{
						Vector3 p = Rib(t, i / (double)steps);
						path.Add(V(p.x * s, p.y, p.z));
					}
					b.Use(Surface.Furniture);
					for (int i = 0; i < steps; i++) b.Beam(path[i], path[i + 1], 0.07f, 0.09f, V(0f, 0f, 1f), 0.008f);
				}
				int planks = b.Middling ? 10 : 5;
				for (int row = 0; row < 4; row++)
				{
					var low = new List<Vector3>();
					var high = new List<Vector3>();
					for (int k = 0; k <= planks; k++)
					{
						float t = 0.03f + 0.94f * k / planks;
						Vector3 p = Rib(t, row * 0.14 + 0.02), q = Rib(t, row * 0.14 + 0.17);
						low.Add(V(p.x + 0.045f, p.y - 0.02f, p.z));
						high.Add(V(q.x + 0.05f, q.y - 0.02f, q.z));
					}
					b.Use(Surface.Board);
					low.Reverse();
					high.Reverse();
					b.Plank(low, high, 0.03f);
				}
				// Shores hold it upright.
				for (int k = 0; k < 3; k++) for (int s = -1; s <= 1; s += 2)
				{
					float t = 0.22f + k * 0.28f;
					Vector3 p = Rib(t, 0.75);
					b.Pole(V(s * (p.x + 1f), -0.1f, p.z), V(s * (p.x + 0.07f), p.y, p.z), 0.05f, 0.04f, 0f);
					b.SolidBetween(s > 0 ? 0f : -p.x - 0.8f, 0f, p.z - 0.07f, s > 0 ? p.x + 0.8f : 0f, 1.1f, p.z + 0.07f);
				}
				b.SolidBetween(-0.9f, 0f, z0, 0.9f, 1.7f, z0 + length);
			});
			list.Add(WorksPart.PaperVat, Facing.Any, "Paper Vat", b =>
			{
				b.Tub(V(-0.75f, 0f, 0f), 0.62f, 0.7f, 0.85f, Swatch.Cream, 0.86f, 0.045f, Surface.Furniture, 16);
				b.Use(Surface.Furniture);
				b.Beam(V(-1.35f, 0.88f, 0.1f), V(-0.15f, 0.88f, 0.1f), 0.08f, 0.04f, Up, 0.008f);
				b.Push(V(-0.75f, 0.94f, 0.1f), V(4f, 12f, 0f));
				foreach (float x in new[] { -0.32f, 0.28f }) b.Box(x, 0f, -0.22f, x + 0.04f, 0.035f, 0.22f, 0.004f);
				foreach (float z in new[] { -0.22f, 0.18f }) b.Box(-0.32f, 0f, z, 0.32f, 0.035f, z + 0.04f, 0.004f);
				b.Use(Swatch.Paper);
				b.Box(-0.28f, 0.008f, -0.18f, 0.28f, 0.02f, 0.18f);
				b.Pop();
				for (int k = -1; k <= 1; k += 2) b.Pole(V(1.05f + k * 0.85f, 0f, 0f), V(1.05f + k * 0.85f, 1.95f, 0f), 0.035f, 0.03f, 0.2f, Surface.Furniture, 6);
				foreach (float y in new[] { 1.05f, 1.85f })
				{
					b.Use(Swatch.Rope);
					b.RopeLine(V(0.2f, y, 0f), V(1.9f, y, 0f), 0.04f, 0.008f, 5);
					for (int k = 0; k < 3; k++)
					{
						float x = 0.45f + k * 0.52f;
						b.Use(Swatch.Paper);
						b.Sheet((u, v) => V(x + u * 0.42f, y - 0.01f - Math.Abs(v - 0.5f) * 1.1f, (v - 0.5f) * 0.12f), 2, 4);
					}
				}
				b.Solid(V(-0.75f, 0.45f, 0f), V(1.2f, 0.9f, 1.2f));
				b.SolidBetween(0.14f, 0f, -0.07f, 1.96f, 1.9f, 0.07f);
			});
		}
	}
}
