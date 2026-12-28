using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What a camp carries with it, and what a dig leaves lying about.</summary>
	internal static partial class CampParts
	{
		private static void Gear(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.HideFrame, Facing.Any, $"Hide Frame {i + 1}", b =>
				{
					b.Push(Vector3.zero, V(-9f, 0f, 0f));
					const float x = 0.92f, high = 2.05f;
					for (int k = -1; k <= 1; k += 2)
					{
						b.Pole(V(k * x, -0.08f, 0f), V(k * (x - 0.04f), high + 0.15f, 0f), 0.045f, 0.035f, 0.4f, Surface.Timber, 6);
						b.Pole(V(-x - 0.16f, k > 0 ? high : 0.3f, 0.03f), V(x + 0.16f, k > 0 ? high - 0.03f : 0.33f, 0.03f), 0.035f, 0.03f, 0.4f, Surface.Timber, 6);
					}
					b.Stretched(V(0f, 1.16f, 0.02f), 0.6f, 0.64f, Surface.Hide);
					if (look == 1) { b.Use(Swatch.Leather); b.Stretched(V(0f, 1.16f, 0.024f), 0.34f, 0.4f, Surface.Hide); }
					b.Use(Swatch.Rope);
					for (int k = 0; k < (b.Fine ? 16 : b.Middling ? 8 : 0); k++)
					{
						double a = Math.PI * 2.0 * k / (b.Fine ? 16 : 8);
						float sx = (float)Math.Sin(a), cy = (float)Math.Cos(a), reach = 1f + 0.16f * (float)Math.Abs(Math.Sin(2.0 * a));
						float far = 1f / Math.Max(Math.Abs(sx) / (x - 0.02f), Math.Abs(cy) / 0.85f);
						b.Round(V(sx * 0.58f * reach, 1.16f + cy * 0.62f * reach, 0.02f), V(sx * far, 1.16f + cy * far, 0.02f), 0.008f, 0.008f, 3, false, false);
					}
					b.Pop();
					for (int k = -1; k <= 1; k += 2) b.Pole(V(k * 0.55f, 1.9f, -0.28f), V(k * 0.7f, 0f, -1.05f), 0.032f, 0.036f, 0.4f, Surface.Timber, 5);
					b.SolidBetween(-1f, 0f, -0.5f, 1f, 1.9f, 0.08f);
					for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 0.65f - 0.07f, 0f, -1.05f, k * 0.65f + 0.07f, 1.2f, -0.5f);
				});
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.DryingRack, look == 0 ? Facing.Any : Facing.Stone, look == 0 ? "Meat Rack" : "Fish Rack", b =>
				{
					const float x = 1.2f, high = 1.85f, wide = 0.48f;
					for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Pole(V(k * x, -0.05f, s * wide), V(k * (x - 0.03f), high + 0.22f, -s * 0.07f), 0.04f, 0.028f, 0.4f, Surface.Timber, 6);
					b.Pole(V(-x - 0.22f, high + 0.08f, 0f), V(x + 0.22f, high + 0.06f, 0f), 0.034f, 0.03f, 0.4f, Surface.Timber, 6);
					foreach (float z in new[] { -0.29f, 0.29f })
					{
						b.Pole(V(-x - 0.12f, 1.05f, z), V(x + 0.12f, 1.07f, z), 0.024f, 0.022f, 0.4f, Surface.Timber, 5);
						b.Pole(V(-x - 0.12f, 1.5f, z * 0.58f), V(x + 0.12f, 1.52f, z * 0.58f), 0.024f, 0.022f, 0.4f, Surface.Timber, 5);
					}
					for (int row = 0; row < 3; row++) for (int side = -1; side <= 1; side += 2)
					{
						if (row == 0 && side > 0) continue;
						float y = row == 0 ? high + 0.05f : row == 1 ? 1.5f : 1.06f, z = row == 0 ? 0f : side * (row == 1 ? 0.17f : 0.29f);
						int count = b.Fine ? 9 : 4;
						for (int k = 0; k < count; k++)
						{
							if (b.Fine && b.Random.Chance(0.12f)) continue;
							float at = -x + 0.16f + (2f * x - 0.32f) * k / (count - 1f) + b.Random.Between(-0.02f, 0.02f), drop = b.Random.Between(0.24f, 0.34f), w = 0.045f * (b.Fine ? 1f : 2f);
							if (look == 0)
							{
								b.Use(k % 3 == 0 ? Swatch.Red : k % 3 == 1 ? Swatch.Leather : Swatch.BookRed);
								b.Hexa(new[] { V(at - w * 0.7f, y - drop, z - 0.012f), V(at + w * 0.5f, y - drop, z - 0.012f), V(at - w, y + 0.03f, z - 0.02f), V(at + w, y + 0.03f, z - 0.02f), V(at - w * 0.7f, y - drop, z + 0.012f), V(at + w * 0.5f, y - drop, z + 0.012f), V(at - w, y + 0.03f, z + 0.02f), V(at + w, y + 0.03f, z + 0.02f) }, 0f);
								continue;
							}
							// Split to the tail and hung over the pole by it.
							b.Use(k % 2 == 0 ? Swatch.Cream : Swatch.Bread);
							b.Hexa(new[] { V(at - w * 0.6f, y - drop - 0.06f, z - 0.01f), V(at + w * 0.6f, y - drop - 0.06f, z - 0.01f), V(at - w * 0.35f, y - 0.05f, z - 0.02f), V(at + w * 0.35f, y - 0.05f, z - 0.02f), V(at - w * 1.2f, y - drop, z + 0.02f), V(at + w * 1.2f, y - drop, z + 0.02f), V(at - w * 0.35f, y - 0.05f, z + 0.02f), V(at + w * 0.35f, y - 0.05f, z + 0.02f) }, 0f);
							b.Use(Swatch.Steel);
							if (b.Fine) b.Hexa(new[] { V(at - 0.012f, y - 0.05f, z - 0.01f), V(at + 0.012f, y - 0.05f, z - 0.01f), V(at - 0.05f, y + 0.05f, z - 0.004f), V(at + 0.05f, y + 0.05f, z - 0.004f), V(at - 0.012f, y - 0.05f, z + 0.01f), V(at + 0.012f, y - 0.05f, z + 0.01f), V(at - 0.05f, y + 0.05f, z + 0.004f), V(at + 0.05f, y + 0.05f, z + 0.004f) }, 0f);
						}
					}
					b.SolidBetween(-x - 0.1f, 0f, -0.42f, x + 0.1f, 1.85f, 0.42f);
				});
			}
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(CampPart.Bedroll, Facing.Any, $"Bedroll {i + 1}", b =>
				{
					b.Use(look == 1 ? Surface.Hide : Surface.Hay);
					b.Box(-0.42f, 0f, -0.95f, 0.42f, 0.07f, 0.95f, 0.03f);
					b.Use(look == 0 ? Swatch.BookGreen : look == 1 ? Swatch.Sack : Swatch.BookBlue);
					// A blanket thrown back from where somebody slept.
					b.Sheet((u, v) => V(-0.45f + 0.9f * u, 0.09f + 0.07f * (float)Math.Sin(u * Math.PI) + 0.02f * (float)Math.Sin(v * 11f + u * 5f), -0.3f + 1.27f * v), 6, 7);
					b.Use(look == 2 ? Surface.Hide : Surface.ClothTrim);
					b.Tube(new[] { V(-0.47f, 0.13f, -0.3f), V(-0.2f, 0.19f, -0.33f), V(0.15f, 0.2f, -0.28f), V(0.47f, 0.13f, -0.31f) }, 0.065f, 6);
					b.Use(Swatch.Linen);
					b.Ball(V(0.02f, 0.13f, -0.74f), V(0.28f, 0.08f, 0.15f), 8);
					if (!b.Middling) return;
					// Boots, or a pack, at hand.
					if (look != 1) for (int k = 0; k < 2; k++) { b.Use(Swatch.Leather); b.Round(V(0.62f + k * 0.13f, 0f, 0.62f), V(0.62f + k * 0.13f, 0.27f, 0.62f), 0.05f, 0.058f, 7); b.Ball(V(0.62f + k * 0.13f, 0.045f, 0.71f), V(0.048f, 0.045f, 0.11f), 6); }
					else { b.Sack(V(0.68f, 0f, -0.6f), 0.55f, 20f); b.Use(Swatch.Rope); b.Round(V(0.52f, 0.075f, -0.22f), V(0.96f, 0.075f, -0.16f), 0.075f, 0.075f, 7); }
				});
			}
			list.Add(CampPart.Cage, Facing.Any, "Prisoner Cage", b =>
			{
				const float x = 1.05f, high = 2.15f;
				for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Pole(V(k * x, -0.1f, s * x), V(k * x, high + 0.1f, s * x), 0.07f, 0.06f, 0.2f);
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					foreach (float y in new[] { 0.12f, high }) b.Pole(V(-x - 0.12f, y, x), V(x + 0.12f, y, x), 0.055f, 0.05f, 0f);
					int bars = b.Fine ? 8 : 4;
					for (int k = 1; k < bars; k++)
					{
						float at = -x + 2f * x * k / bars;
						if (side == 0 && Math.Abs(at) < 0.4f) continue;
						b.Pole(V(at, 0.08f, x), V(at + b.Random.Between(-0.03f, 0.03f), high, x), 0.034f, 0.028f, k % 3 == 0 ? 0.4f : 0f, Surface.Timber, 5);
					}
					b.Pole(V(-x, 1.15f, x + 0.04f), V(side == 0 ? -0.45f : x, 1.13f, x + 0.04f), 0.03f, 0.028f, 0.3f, Surface.Timber, 5);
					b.Use(Swatch.Rope);
					if (b.Fine) foreach (float y in new[] { 0.12f, high }) b.Round(V(x, y - 0.07f, x), V(x, y + 0.07f, x), 0.085f, 0.085f, 7);
					b.Pop();
				}
				// The door, chained.
				for (int k = 0; k < 4; k++) b.Pole(V(-0.42f + k * 0.28f, 0.2f, x + 0.03f), V(-0.42f + k * 0.28f, 1.98f, x + 0.03f), 0.032f, 0.03f, 0.2f, Surface.Timber, 5);
				foreach (float y in new[] { 0.4f, 1.1f, 1.8f }) b.Pole(V(-0.47f, y, x + 0.08f), V(0.48f, y, x + 0.08f), 0.03f, 0.028f, 0.2f, Surface.Timber, 5);
				b.Use(Swatch.Iron);
				b.Box(0.44f, 1.0f, x + 0.06f, 0.56f, 1.15f, x + 0.14f, 0.02f);
				if (b.Fine) b.Chain(V(0.38f, 1.2f, x + 0.12f), V(0.62f, 1.18f, x + 0.12f), 0.12f, 0.07f);
				for (int k = 0; k < (b.Middling ? 9 : 5); k++) { float at = -x + 2f * x * k / (b.Middling ? 8f : 4f); b.Pole(V(at, high + 0.06f, -x - 0.14f), V(at, high + 0.06f, x + 0.14f), 0.034f, 0.03f, 0f, Surface.Timber, 5); }
				b.Use(Surface.Hay);
				b.Boulder(V(-0.3f, 0.02f, -0.45f), V(0.62f, 0.1f, 0.4f), 0.3f, 4, 0f);
				b.Bucket(V(0.72f, 0f, -0.7f), Swatch.Water, 0.5f, 0.8f);
				b.SolidBetween(-x - 0.08f, 0f, -x - 0.08f, x + 0.08f, high + 0.1f, x + 0.12f);
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.SupplyPile, Facing.Any, $"Supply Pile {i + 1}", b =>
				{
					// Chests below, sacks above, the canvas thrown over two thirds of it.
					b.Wood(-1.25f, 0f, -0.55f, -0.35f, 0.62f, 0.5f, 0, Surface.Furniture);
					b.Wood(-0.3f, 0f, -0.5f, 0.55f, 0.55f, 0.45f, 0, Surface.Board);
					b.Wood(-0.95f, 0.62f, -0.45f, -0.1f, 1.12f, 0.35f, 2, Surface.Furniture);
					b.Use(Swatch.Iron);
					if (b.Middling) foreach (float x in new[] { -1.08f, -0.55f }) b.Box(x, 0f, -0.56f, x + 0.05f, 0.63f, 0.51f, 0.004f);
					if (look == 0) { b.Sack(V(0.82f, 0f, 0.05f), 1f, 20f); b.Sack(V(0.95f, 0f, -0.4f), 1f, 100f); b.Sack(V(0.42f, 0.55f, 0.05f), 0.9f, 80f, 20f); }
					else { b.Cask(V(0.95f, 0f, -0.1f), 0.29f, 0.8f); b.Cask(V(0.85f, 0f, 0.55f), 0.22f, 0.55f); }
					b.Use(Surface.Canvas);
					b.Sheet((u, v) =>
					{
						float x = -1.36f + 1.75f * u, z = -0.72f + 1.32f * v;
						float y = x < -1.0f ? 0.7f + (x + 1.36f) * 1.4f : x < 0f ? 1.17f : 1.17f - x * 1.35f;
						if (v < 0.15f) y *= 0.25f; else if (v > 0.85f) y *= 0.55f;
						return V(x, Math.Max(0.04f, y + 0.02f * (float)Math.Sin(u * 13f + v * 7f)), z);
					}, 10, 7);
					b.Use(Swatch.Rope);
					if (b.Middling) foreach (float x in new[] { -0.85f, -0.2f }) b.Tube(new[] { V(x, 0.05f, 0.66f), V(x, 0.7f, 0.64f), V(x, 1.21f, 0.4f), V(x, 1.21f, -0.5f), V(x, 0.3f, -0.76f), V(x, 0.02f, -0.8f) }, 0.014f, 4);
					b.SolidBetween(-1.35f, 0f, -0.65f, 0.6f, 1.15f, 0.55f);
					b.SolidBetween(0.6f, 0f, -0.45f, 1.2f, 0.85f, 0.55f);
				});
			}
			for (int i = 0; i < 2; i++)
			{
				list.Add(CampPart.ArrowTarget, Facing.Any, $"Arrow Target {i + 1}", b =>
				{
					for (int k = -1; k <= 1; k += 2) b.Pole(V(k * 0.55f, -0.03f, 0.18f), V(k * 0.12f, 1.95f, -0.1f), 0.036f, 0.03f, 0.2f, Surface.Furniture, 6);
					b.Pole(V(0f, -0.03f, -0.85f), V(0f, 1.9f, -0.13f), 0.036f, 0.03f, 0.2f, Surface.Furniture, 6);
					b.Wood(-0.5f, 0.52f, 0.05f, 0.5f, 0.6f, 0.32f, 0);
					b.Push(V(0f, 1.15f, 0.13f), V(82f, 0f, 0f));
					b.Use(Surface.Hay);
					b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.1f), new Vector2(0.53f, -0.09f), new Vector2(0.57f, 0f), new Vector2(0.53f, 0.09f), new Vector2(0.5f, 0.095f) }, 18, 0f, 360f, 50f);
					var rings = new[] { Swatch.Cream, Swatch.Soot, Swatch.BookBlue, Swatch.Red, Swatch.Gold };
					for (int k = 0; k < rings.Length; k++)
					{
						b.Use(rings[k]);
						float outer = 0.5f - k * 0.1f, inner = k == rings.Length - 1 ? 0f : outer - 0.1f;
						b.Lathe(V(0f, 0.095f, 0f), new[] { new Vector2(outer, 0f), new Vector2(inner, 0f) }, 18);
					}
					for (int k = 0; k < (b.Middling ? 5 : 0); k++)
					{
						Vector3 at = On(b.Random.Between(0f, 360f), b.Random.Between(0.04f, 0.42f), 0.05f), end = at + V(b.Random.Between(-0.06f, 0.06f), 0.62f, b.Random.Between(-0.02f, 0.1f));
						b.Use(Surface.Furniture);
						b.Round(at, end, 0.007f, 0.007f, 4);
						b.Use(k % 2 == 0 ? Swatch.Red : Swatch.FlowerWhite);
						b.Round(end + (at - end) * 0.2f, end + (at - end) * 0.03f, 0.026f, 0.026f, 3);
					}
					b.Pop();
					b.SolidBetween(-0.55f, 0f, -0.4f, 0.55f, 1.7f, 0.3f);
				});
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.LogSeat, Facing.Any, $"Log Seat {i + 1}", b =>
				{
					b.LogWithEnds(V(-0.92f, look == 0 ? 0.21f : 0.4f, 0f), V(0.92f, look == 0 ? 0.22f : 0.4f, 0.03f), look == 0 ? 0.23f : 0.12f, look == 0 ? 0.21f : 0.115f, 12);
					if (look == 1) for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Pole(V(k * 0.75f, -0.02f, s * 0.2f), V(k * 0.62f, 0.38f, 0f), 0.035f, 0.03f, 0.2f, Surface.Timber, 5);
					else { b.Use(Surface.Moss); if (b.Middling) b.Boulder(V(0.35f, 0.33f, -0.12f), V(0.35f, 0.07f, 0.12f), 0.4f, 3); }
					if (look == 0) { b.Use(Surface.Timber); b.Round(V(-0.4f, 0.3f, -0.1f), V(-0.45f, 0.62f, -0.3f), 0.05f, 0.035f, 6); }
					b.SolidBetween(-0.92f, 0f, -0.2f, 0.92f, 0.44f, 0.2f);
				});
			}
			list.Add(CampPart.SpearStack, Facing.Any, "Spear Stack", b =>
			{
				for (int k = 0; k < 6; k++)
				{
					float a = k * 60f + 10f;
					Vector3 foot = On(a, 0.48f, 0f), tip = On(a + 180f, 0.16f + (k % 2) * 0.05f, 2.12f);
					b.Use(Surface.Furniture);
					b.Round(foot, tip, 0.018f, 0.016f, 5);
					b.Use(Swatch.Steel);
					Vector3 way = StructureMath.Unit(tip - foot);
					if (b.Middling) b.Tube(new[] { tip - way * 0.03f, tip + way * 0.08f, tip + way * 0.3f }, 1f, 4, new[] { 0.02f, 0.042f, 0.002f });
					else b.Round(tip, tip + way * 0.3f, 0.035f, 0.002f, 4, false, false);
				}
				b.Use(Swatch.Rope);
				b.Round(V(0f, 1.48f, 0f), V(0f, 1.58f, 0f), 0.09f, 0.09f, 8);
				for (int k = 0; k < 3; k++)
				{
					// Round shields lean at the feet.
					float a = k * 120f + 40f;
					b.Push(On(a, 0.66f, 0.36f), V(72f, a, 0f));
					b.Use(k == 0 ? Swatch.BookRed : k == 1 ? Swatch.BookBlue : Swatch.Cream);
					b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.04f), new Vector2(0.36f, -0.05f), new Vector2(0.36f, 0f), new Vector2(0.3f, 0.03f), new Vector2(0.1f, 0.05f) }, 14);
					b.Use(Swatch.Steel);
					if (b.Middling) b.Lathe(V(0f, 0.045f, 0f), new[] { new Vector2(0.1f, 0f), new Vector2(0.07f, 0.05f), new Vector2(0f, 0.07f) }, 9);
					if (b.Middling) b.Lathe(Vector3.zero, new[] { new Vector2(0.37f, -0.055f), new Vector2(0.38f, 0.01f), new Vector2(0.35f, 0.012f) }, 14);
					b.Pop();
				}
				b.Solid(V(0f, 0.8f, 0f), V(0.95f, 1.6f, 0.95f));
			});
			list.Add(CampPart.MapTable, Facing.Any, "Map Table", b =>
			{
				b.Wood(-0.95f, 0.76f, -0.55f, 0.95f, 0.82f, 0.55f, 0, Surface.Furniture, 0.015f);
				for (int k = -1; k <= 1; k += 2) { for (int s = -1; s <= 1; s += 2) { b.Use(Surface.Furniture); b.Beam(V(k * 0.7f, 0f, s * 0.48f), V(k * 0.7f, 0.77f, -s * 0.4f), 0.055f, 0.06f, V(1f, 0f, 0f), 0.01f); } }
				b.Wood(-0.72f, 0.34f, -0.03f, 0.72f, 0.4f, 0.03f, 0);
				b.Use(Swatch.Paper);
				b.Sheet((u, v) => V(-0.72f + 1.2f * u, 0.828f + (u < 0.08f ? 0.05f * (0.08f - u) / 0.08f : 0.003f), -0.42f + 0.8f * v), b.Middling ? 12 : 4, b.Middling ? 2 : 1);
				b.Use(Swatch.Leaf);
				b.Push(V(0f, 0.8345f, 0f));
				if (b.Middling) foreach (var land in new[] { V(-0.42f, 0f, -0.15f), V(-0.1f, 0f, 0.13f), V(0.22f, 0f, -0.12f) }) { b.Push(land); b.Lathe(Vector3.zero, new[] { new Vector2(b.Random.Between(0.09f, 0.16f), 0f), new Vector2(0f, 0.001f) }, 7, 0f, 360f); b.Pop(); }
				b.Use(Swatch.Red);
				if (b.Middling) foreach (var pin in new[] { V(-0.42f, 0f, -0.15f), V(0.22f, 0f, -0.1f), V(-0.05f, 0f, 0.16f) }) { b.Round(pin, pin + V(0f, 0.07f, 0f), 0.004f, 0.004f, 3); b.Ball(pin + V(0f, 0.075f, 0f), V(0.016f, 0.016f, 0.016f), 5); }
				b.Pop();
				b.Use(Swatch.Brass);
				b.Lathe(V(0.66f, 0.825f, 0.2f), new[] { new Vector2(0.08f, 0f), new Vector2(0.08f, 0.035f), new Vector2(0.065f, 0.035f), new Vector2(0f, 0.03f) }, 12);
				b.Use(Swatch.Paper);
				for (int k = 0; k < (b.Middling ? 3 : 1); k++) b.Round(V(0.55f, 0.85f + k / 2 * 0.045f, -0.4f + (k % 2) * 0.065f), V(0.9f, 0.85f + k / 2 * 0.045f, -0.36f + (k % 2) * 0.065f), 0.028f, 0.028f, 7);
				b.Use(Swatch.Wax);
				b.Round(V(-0.83f, 0.82f, 0.4f), V(-0.83f, 0.98f, 0.4f), 0.028f, 0.026f, 7);
				BuiltinPieces.Flame(b, V(-0.83f, 0.98f, 0.4f), 0.014f, 0.06f);
				b.Mark(MarkKind.Candle, V(-0.83f, 1.05f, 0.4f), 0.5f);
				b.SolidBetween(-0.95f, 0f, -0.55f, 0.95f, 0.85f, 0.55f);
			});
			Digs(list);
		}

		// ── A dig ──

		private static void Digs(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(CampPart.DigTrench, look == 0 ? Facing.Any : Facing.Bone, look == 0 ? "Dig With A Mosaic" : "Dig With Great Bones", b =>
				{
					const float x = 1.3f, deep = 0.5f;
					// Straight sides cut through layers of older and older ground.
					Swatch[] layers = { Swatch.Earth, Swatch.Clay, Swatch.Sack };
					for (int side = 0; side < 4; side++)
					{
						b.Push(Vector3.zero, V(0f, side * 90f, 0f));
						for (int k = 0; k < 3; k++)
						{
							b.Use(layers[k]);
							float y0 = -deep * (k + 1f) / 3f, y1 = -deep * k / 3f + (k == 0 ? 0.015f : 0f);
							b.Quad(V(-x, y0, x), V(-x, y1, x), V(x, y1, x), V(x, y0, x));
						}
						b.Use(Swatch.Earth);
						b.Quad(V(-x - 0.18f, 0f, x + 0.18f), V(x + 0.18f, 0f, x + 0.18f), V(x, 0.016f, x), V(-x, 0.016f, x));
						b.Use(Surface.Furniture);
						b.Round(V(x + 0.08f, -0.1f, x + 0.08f), V(x + 0.08f, 0.36f, x + 0.08f), 0.022f, 0.018f, 5);
						b.Use(Swatch.Linen);
						b.Round(V(-x - 0.08f, 0.27f, x + 0.08f), V(x + 0.08f, 0.27f, x + 0.08f), 0.006f, 0.006f, 3, false, false);
						b.Pop();
					}
					b.Use(Swatch.Sack);
					b.Quad(V(-x, -deep, -x), V(-x, -deep, x), V(x, -deep, x), V(x, -deep, -x));
					if (look == 0)
					{
						// Tesserae come up from under the earth: a sun in a border.
						b.Push(V(0.1f, -deep + 0.006f, 0f), V(0f, 12f, 0f));
						Swatch[] tones = { Swatch.Cream, Swatch.BookBlue, Swatch.Cream, Swatch.BookRed, Swatch.Gold };
						float[] radii = { 0.92f, 0.78f, 0.66f, 0.42f, 0.2f };
						for (int k = 0; k < 5; k++) { b.Use(tones[k]); b.Lathe(V(0f, k * 0.003f, 0f), new[] { new Vector2(radii[k], 0f), new Vector2(0f, 0.001f) }, k < 3 ? 20 : 12); }
						b.Use(Swatch.Gold);
						for (int k = 0; k < (b.Fine ? 8 : 0); k++) b.Triangle(On(k * 45f - 8f, 0.42f, 0.016f), On(k * 45f, 0.63f, 0.016f), On(k * 45f + 8f, 0.42f, 0.016f));
						b.Pop();
						b.Use(Swatch.Earth);
						b.Boulder(V(-0.75f, -deep, 0.7f), V(0.6f, 0.13f, 0.5f), 0.4f, 4);
						b.Boulder(V(0.95f, -deep, -0.85f), V(0.4f, 0.17f, 0.4f), 0.4f, 4);
					}
					else
					{
						// The back and ribs of something that was no cow.
						b.Skull(V(-0.85f, -deep + 0.12f, 0.35f), -60f, 2.7f, true);
						for (int k = 0; k < 8; k++)
						{
							float at = -0.45f + k * 0.2f, bow = 0.05f + 0.2f * (float)Math.Sin(k * 0.45f);
							Vector3 spine = V(at, -deep + 0.05f, -0.05f - bow);
							b.Use(Surface.Bone);
							b.Ball(spine, V(0.075f, 0.06f, 0.075f), 6);
							if (k < 1 || k > 6 || !b.Middling) continue;
							for (int s = -1; s <= 1; s += 2) b.Tube(new[] { spine, spine + V(0.03f, 0.13f, s * 0.22f), spine + V(0.08f, 0.09f, s * 0.46f), spine + V(0.12f, 0f, s * 0.6f) }, 1f, 5, new[] { 0.035f, 0.032f, 0.026f, 0.012f });
						}
						b.Bone(V(0.4f, -deep + 0.03f, 0.75f), V(0.95f, -deep + 0.03f, 0.92f), 0.04f);
					}
					b.Hand(Tool.Shovel, V(-1.05f, -deep, -1.18f), 180f, 14f);
					b.Bucket(V(0.95f, -deep, 0.95f), Swatch.Earth, 0.8f, 0.85f);
					b.SolidBetween(-x, -deep - 0.1f, -x, x, -deep, x);
				});
			}
			list.Add(CampPart.Sieve, Facing.Any, "Finds Sieve", b =>
			{
				for (int k = 0; k < 3; k++) b.Pole(On(k * 120f, 0.95f, -0.05f), On(k * 120f + 180f, 0.08f, 2.15f), 0.034f, 0.024f, 0.3f, Surface.Timber, 6);
				b.Use(Swatch.Rope);
				b.Round(V(0f, 1.92f, 0f), V(0f, 2.03f, 0f), 0.085f, 0.08f, 8);
				const float w = 0.42f, d = 0.32f, y = 1.02f;
				for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Round(V(k * w, y + 0.14f, s * d), V(0f, 1.95f, 0f), 0.008f, 0.008f, 3, false, false);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(-w - 0.02f, y, k > 0 ? d : -d - 0.03f, w + 0.02f, y + 0.15f, k > 0 ? d + 0.03f : -d, 0);
					b.Wood(k > 0 ? w : -w - 0.03f, y, -d, k > 0 ? w + 0.03f : -w, y + 0.15f, d, 2);
				}
				b.Use(Swatch.Iron);
				b.Box(-w, y + 0.01f, -d, w, y + 0.02f, d);
				b.Use(Swatch.Earth);
				b.Boulder(V(0.06f, y + 0.04f, 0f), V(0.27f, 0.09f, 0.2f), 0.4f, 4);
				b.Boulder(V(0f, 0f, 0f), V(0.55f, 0.32f, 0.5f), 0.25f, 5, 0f);
				b.Solid(V(0f, 0.6f, 0f), V(0.95f, 1.2f, 0.8f));
			});
			list.Add(CampPart.FindsTable, Facing.Any, "Finds Table", b =>
			{
				b.Boards(-1.1f, -0.42f, 1.1f, 0.42f, 0.78f, 0.82f, 0.21f);
				for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) { b.Use(Surface.Furniture); b.Beam(V(k * 0.8f + s * 0.18f, 0f, s * 0.33f), V(k * 0.8f, 0.78f, s * 0.3f), 0.05f, 0.05f, V(0f, 0f, 1f), 0.008f); }
				b.Use(Swatch.Linen);
				b.Box(-1.0f, 0.822f, -0.36f, 0.75f, 0.828f, 0.38f);
				const float y = 0.83f;
				b.Pot(V(-0.8f, y, -0.12f), 0.12f, 0.28f, Swatch.Clay);
				b.Pot(V(-0.52f, y, -0.18f), 0.075f, 0.17f, Swatch.BookRed);
				b.Use(Swatch.Clay);
				for (int k = 0; k < (b.Fine ? 6 : 2); k++) b.Boulder(V(-0.75f + (k % 3) * 0.15f, y + 0.01f, 0.13f + k / 3 * 0.13f), V(0.055f, 0.016f, 0.045f), 0.5f, 2);
				b.Skull(V(-0.12f, y + 0.09f, -0.12f), 15f, 0.9f);
				b.Use(Swatch.Brass);
				b.Lathe(V(0.2f, y, -0.12f), new[] { new Vector2(0.1f, 0f), new Vector2(0.09f, 0.012f), new Vector2(0.05f, 0.012f), new Vector2(0.045f, 0f) }, 12);
				b.Box(0.36f, y, -0.18f, 0.4f, y + 0.02f, 0.18f, 0.004f);
				b.Box(0.3f, y, -0.08f, 0.46f, y + 0.022f, -0.05f, 0.004f);
				b.Use(Surface.Marble);
				b.Ball(V(0.62f, y + 0.12f, -0.1f), V(0.085f, 0.12f, 0.095f), 8);
				b.Round(V(0.62f, y, -0.1f), V(0.62f, y + 0.05f, -0.1f), 0.06f, 0.05f, 8);
				b.Use(Swatch.Paper);
				if (b.Fine) foreach (var tag in new[] { V(-0.8f, 0f, 0.05f), V(-0.12f, 0f, 0.14f), V(0.2f, 0f, 0.1f), V(0.38f, 0f, 0.27f), V(0.62f, 0f, 0.12f) }) { b.Push(tag + V(0f, y + 0.002f, 0f), V(0f, b.Random.Between(-20f, 20f), 0f)); b.Box(-0.05f, 0f, -0.028f, 0.05f, 0.003f, 0.028f); b.Pop(); }
				b.Use(Swatch.BookBlue);
				b.Box(0.82f, 0.82f, -0.25f, 1.04f, 0.87f, 0.05f, 0.008f);
				b.Use(Surface.Furniture);
				b.Round(V(0.88f, 0.83f, 0.2f), V(1.02f, 0.84f, 0.32f), 0.012f, 0.012f, 5);
				b.SolidBetween(-1.1f, 0f, -0.42f, 1.1f, 0.85f, 0.42f);
			});
		}
	}
}
