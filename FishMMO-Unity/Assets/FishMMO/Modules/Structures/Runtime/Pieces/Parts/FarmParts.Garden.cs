using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Beds, vines, field gear, and what a farm keeps and presses.</summary>
	internal static partial class FarmParts
	{
		private static void Garden(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 5; i++)
			{
				int look = i;
				list.Add(FarmPart.Bed, Facing.Any, $"Garden Bed {i + 1}", b =>
				{
					foreach (float z in new[] { -0.6f, 0.57f }) b.Wood(-1.2f, -0.05f, z, 1.2f, 0.24f, z + 0.03f, 0);
					foreach (float x in new[] { -1.2f, 1.17f }) b.Wood(x, -0.05f, -0.57f, x + 0.03f, 0.24f, 0.57f, 2);
					for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) b.Wood(x * 1.15f - 0.03f, -0.2f, z * 0.55f - 0.03f, x * 1.15f + 0.03f, 0.29f, z * 0.55f + 0.03f, 1);
					b.Use(Surface.Earth);
					b.Drift(-1.17f, -0.57f, 1.17f, 0.57f, 0.12f, 0.1f, 7);
					if (!b.Middling)
					{
						b.Use(Surface.Leaves);
						b.Box(-1.05f, 0.2f, -0.45f, 1.05f, look == 3 ? 0.62f : 0.36f, 0.45f, 0f, -1, Faces.Bottom);
						b.SolidBetween(-1.2f, 0f, -0.6f, 1.2f, 0.3f, 0.6f);
						return;
					}
					switch (look)
					{
						case 0:
							for (int k = 0; k < 8; k++) Cabbage(b, V(-0.9f + k % 4 * 0.6f, 0.23f, k < 4 ? -0.27f : 0.27f), b.Random.Between(0.17f, 0.22f), k % 4 == 2 ? Swatch.Purple : Swatch.Leaf);
							break;
						case 1:
							// Leeks and onions in rows, straight up.
							for (int k = 0; k < (b.Fine ? 30 : 15); k++)
							{
								Vector3 at = V(-1.05f + k % 10 * 0.233f, 0.2f, -0.36f + k / 10 * 0.36f);
								b.Use(Swatch.FlowerWhite);
								b.Round(at, at + V(0f, 0.12f, 0f), 0.022f, 0.022f, 5, false, false);
								b.Use(Swatch.BookGreen);
								for (int s = -1; s <= 1; s += 2) b.Tube(new[] { at + V(0f, 0.1f, 0f), at + V(s * 0.05f, 0.27f, 0.01f), at + V(s * 0.15f, 0.34f, b.Random.Between(-0.04f, 0.04f)) }, 1f, 4, new[] { 0.02f, 0.016f, 0.003f });
							}
							break;
						case 2:
							// Pumpkins on the run.
							for (int k = 0; k < 4; k++)
							{
								Vector3 at = V(-0.8f + k * 0.52f, 0.34f, k % 2 == 0 ? -0.18f : 0.22f);
								float r = b.Random.Between(0.13f, 0.21f);
								b.Use(Swatch.Clay);
								for (int s = 0; s < (b.Fine ? 8 : 5); s++) b.Ball(at + On(s * 360f / (b.Fine ? 8 : 5), r * 0.45f), V(r * 0.66f, r * 0.78f, r * 0.66f), 7);
								b.Use(Swatch.Leaf);
								b.Tube(new[] { at + V(0f, r * 0.7f, 0f), at + V(0.02f, r * 1.05f, 0f), at + V(0.1f, r * 1.15f, 0.04f) }, 1f, 5, new[] { 0.03f, 0.018f, 0.014f });
							}
							for (int k = 0; k < 11; k++) Leaf(b, V(b.Random.Between(-1.05f, 1.05f), b.Random.Between(0.26f, 0.38f), b.Random.Between(-0.48f, 0.48f)), 0.17f, b.Random.Between(0f, 360f));
							break;
						case 3:
							// Tall greens tied to sticks, red fruit among them.
							for (int k = 0; k < 8; k++)
							{
								Vector3 at = V(-0.93f + k % 4 * 0.62f, 0.2f, k < 4 ? -0.27f : 0.27f);
								b.Pole(at, at + V(0f, 0.95f, 0f), 0.013f, 0.01f, 0f, Surface.Furniture, 5);
								b.Use(Surface.Leaves);
								b.Boulder(at + V(0f, 0.36f, 0f), V(0.17f, 0.3f, 0.17f), 0.5f, 3);
								b.Boulder(at + V(0.02f, 0.68f, 0f), V(0.12f, 0.2f, 0.12f), 0.5f, 2);
								if (b.Fine) for (int s = 0; s < 10; s++) SmallLeaf(b, at + On(s * 137f, 0.17f - 0.006f * s, 0.18f + s * 0.06f), 0.09f, b.Random.Between(0f, 360f), s % 2 == 0 ? 40f : -40f);
								b.Use(Swatch.Red);
								for (int s = 0; s < (b.Fine ? 5 : 0); s++) b.Ball(at + On(b.Random.Between(0f, 360f), 0.17f, b.Random.Between(0.2f, 0.65f)), V(0.034f, 0.031f, 0.034f), 4);
							}
							break;
						default:
							// Roots: feathery tops, orange shoulders showing.
							for (int k = 0; k < (b.Fine ? 24 : 12); k++)
							{
								Vector3 at = V(-1.03f + k % 8 * 0.293f, 0.21f, -0.34f + k / 8 * 0.34f);
								b.Use(Swatch.Ember);
								b.Round(at, at + V(0f, 0.035f, 0f), 0.03f, 0.018f, 6, false);
								b.Use(Swatch.Leaf);
								for (int s = 0; s < 4; s++)
								{
									Vector3 o = On(s * 90f + k * 40f, 0.09f, 0.21f);
									b.Tube(new[] { at + V(0f, 0.03f, 0f), at + V(o.x * 0.4f, 0.14f, o.z * 0.4f), at + o }, 1f, 3, new[] { 0.007f, 0.02f, 0.004f });
								}
							}
							break;
					}
					b.SolidBetween(-1.2f, 0f, -0.6f, 1.2f, 0.3f, 0.6f);
				});
			}
			list.Add(FarmPart.ColdFrame, Facing.Any, "Cold Frame", b =>
			{
				// A glazed lid on a brick box, propped open on a stick.
				b.Use(Surface.Brick);
				b.Box(-0.8f, -0.1f, -0.5f, 0.8f, 0.52f, -0.38f, 0.01f);
				b.Box(-0.8f, -0.1f, 0.38f, 0.8f, 0.3f, 0.5f, 0.01f);
				foreach (float x in new[] { -0.8f, 0.68f }) b.Hexa(new[] { V(x, -0.1f, -0.4f), V(x + 0.12f, -0.1f, -0.4f), V(x, 0.51f, -0.4f), V(x + 0.12f, 0.51f, -0.4f), V(x, -0.1f, 0.4f), V(x + 0.12f, -0.1f, 0.4f), V(x, 0.3f, 0.4f), V(x + 0.12f, 0.3f, 0.4f) }, 0f);
				b.Use(Surface.Earth);
				b.Quad(V(-0.7f, 0.14f, -0.4f), V(-0.7f, 0.14f, 0.4f), V(0.7f, 0.14f, 0.4f), V(0.7f, 0.14f, -0.4f));
				if (b.Middling) for (int k = 0; k < 8; k++) Cabbage(b, V(-0.52f + k % 4 * 0.35f, 0.15f, k < 4 ? -0.18f : 0.17f), 0.1f, Swatch.Leaf);
				foreach (int side in new[] { -1, 1 })
				{
					b.Push(V(side * 0.4f, 0.53f, -0.49f), V(side < 0 ? -12f : 14f, 0f, 0f));
					b.Wood(-0.4f, 0f, 0f, -0.34f, 0.045f, 1.02f, 2, Surface.Paint);
					b.Wood(0.34f, 0f, 0f, 0.4f, 0.045f, 1.02f, 2, Surface.Paint);
					foreach (float z in new[] { 0f, 0.48f, 0.96f }) b.Wood(-0.36f, 0.002f, z, 0.36f, 0.043f, z + 0.06f, 0, Surface.Paint);
					b.Use(Surface.Glass);
					b.Quad(V(-0.35f, 0.03f, 0.04f), V(-0.35f, 0.03f, 0.98f), V(0.35f, 0.03f, 0.98f), V(0.35f, 0.03f, 0.04f));
					b.Quad(V(0.35f, 0.02f, 0.04f), V(0.35f, 0.02f, 0.98f), V(-0.35f, 0.02f, 0.98f), V(-0.35f, 0.02f, 0.04f));
					b.Pop();
				}
				if (b.Fine) b.Pole(V(-0.4f, 0.3f, 0.42f), V(-0.4f, 0.74f, 0.44f), 0.014f, 0.012f, 0f, Surface.Furniture, 5);
				b.SolidBetween(-0.8f, 0f, -0.5f, 0.8f, 0.55f, 0.5f);
			});
			list.Add(FarmPart.BeanPoles, Facing.Any, "Bean Poles", b =>
			{
				// Pairs of canes crossed under a ridge pole, grown over.
				b.Pole(V(-1.35f, 1.95f, 0f), V(1.35f, 1.95f, 0f), 0.02f, 0.018f, 0.3f, Surface.Furniture, 5);
				int pairs = b.Middling ? 6 : 3;
				for (int i = 0; i < pairs; i++)
				{
					float x = -1.2f + 2.4f * i / (pairs - 1f);
					for (int k = -1; k <= 1; k += 2)
					{
						b.Pole(V(x, -0.1f, k * 0.45f), V(x + 0.02f, 2.15f, k * -0.05f), 0.015f, 0.011f, 0f, Surface.Furniture, 5);
						b.Use(Surface.Leaves);
						float top = b.Random.Between(1.2f, 1.9f);
						int lumps = b.Fine ? 5 : 2;
						for (int s = 0; s < lumps; s++)
						{
							float t = (s + 0.4f) / lumps * top / 2.1f;
							b.Boulder(V(x + b.Random.Between(-0.05f, 0.05f), 2.1f * t + 0.08f, k * 0.45f * (1f - t)), V(0.15f, 0.2f, 0.1f) * (b.Fine ? 1f : 1.8f), 0.55f, 2);
						}
						if (!b.Fine) continue;
						b.Use(Swatch.Leaf);
						for (int s = 0; s < 4; s++) Leaf(b, V(x + b.Random.Between(-0.1f, 0.1f), 0.3f + s * 0.4f, k * (0.45f * (1f - (0.3f + s * 0.4f) / 2.2f) + 0.09f)), 0.09f, b.Random.Between(0f, 360f), 60f * k);
						b.Use(i % 2 == 0 ? Swatch.Red : Swatch.FlowerWhite);
						b.Ball(V(x + 0.06f, 1.1f, k * 0.33f), V(0.03f, 0.03f, 0.03f), 5);
					}
				}
				b.SolidBetween(-1.3f, 0f, -0.4f, 1.3f, 1.9f, 0.4f);
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(FarmPart.VineRow, Facing.Any, $"Vine Row {i + 1}", b =>
				{
					b.Pole(V(0f, -0.3f, 0f), V(0f, 1.62f, 0f), 0.04f, 0.034f);
					b.Use(Swatch.Iron);
					if (b.Middling) foreach (float y in new[] { 0.7f, 1.1f, 1.5f }) b.Round(V(-1f, y, 0.02f), V(1f, y, 0.02f), 0.005f, 0.005f, 3, false, false);
					for (int k = -1; k <= 1; k += 2)
					{
						float x = k * 0.5f;
						b.Use(Surface.Timber);
						if (b.Middling) b.Grown(new[] { V(x, -0.05f, 0f), V(x + 0.05f, 0.25f, 0.02f), V(x - 0.03f, 0.5f, -0.01f), V(x + 0.02f * look, 0.75f, 0f) }, new[] { 0.045f, 0.035f, 0.03f, 0.028f }, 5);
						b.Use(Surface.Leaves);
						for (int s = 0; s < (b.Middling ? 3 : 1); s++) b.Boulder(V(b.Middling ? x + (s - 1) * 0.36f : x, 1.12f + (s % 2) * 0.12f, 0f), V(b.Middling ? 0.3f : 0.55f, 0.42f, 0.16f), 0.55f, s == 1 ? 3 : 2);
						if (!b.Fine) continue;
						// A field holds dozens of these rows: many cheap leaves hide the plain lumps under them.
						for (int s = 0; s < 26; s++) SmallLeaf(b, V(x + b.Random.Between(-0.48f, 0.48f), b.Random.Between(0.75f, 1.62f), (s % 2 == 0 ? 1f : -1f) * b.Random.Between(0.11f, 0.2f)), b.Random.Between(0.09f, 0.13f), b.Random.Between(0f, 360f), s % 2 == 0 ? 62f : -62f);
						for (int s = 0; s < 4; s++)
						{
							Vector3 at = V(x + b.Random.Between(-0.42f, 0.42f), b.Random.Between(0.72f, 0.95f), (s % 2 == 0 ? 1f : -1f) * 0.13f);
							b.Use(look == 0 ? Swatch.Purple : Swatch.Moss);
							for (int g = 0; g < 3; g++) b.Ball(at + On(g * 137f, 0.022f, -g * 0.05f), V(0.045f, 0.045f, 0.045f) * (1f - g * 0.22f), 4);
						}
					}
					b.SolidBetween(-1f, 0f, -0.12f, 1f, 1.5f, 0.12f);
				}).Joins = false;
			}
			list.Add(FarmPart.Plough, Facing.Any, "Plough", b =>
			{
				// Two handles, a beam, a coulter, the share and a curved mould board; two wheels under the front.
				b.Use(Surface.Furniture);
				b.Grown(new[] { V(0f, 0.55f, 1.45f), V(0f, 0.6f, 0.7f), V(0f, 0.52f, 0f), V(0f, 0.3f, -0.35f) }, new[] { 0.05f, 0.06f, 0.065f, 0.055f }, 7);
				for (int k = -1; k <= 1; k += 2) b.Grown(Smooth(new[] { V(k * 0.02f, 0.2f, -0.2f), V(k * 0.14f, 0.55f, -0.6f), V(k * 0.28f, 0.86f, -1.05f), V(k * 0.31f, 0.92f, -1.35f) }, 2), new[] { 0.045f, 0.04f, 0.035f, 0.032f, 0.03f, 0.028f, 0.026f }, 6);
				if (b.Middling) b.Round(V(-0.2f, 0.7f, -0.82f), V(0.2f, 0.7f, -0.82f), 0.022f, 0.022f, 6);
				b.Wood(-0.04f, 0.02f, -0.45f, 0.04f, 0.12f, 0.3f, 2);
				b.Wood(-0.03f, 0.1f, -0.1f, 0.03f, 0.55f, 0.02f, 1);
				b.Use(Swatch.Steel);
				b.Hexa(new[] { V(-0.02f, 0.0f, 0.2f), V(0.12f, 0.0f, 0.16f), V(-0.02f, 0.14f, 0.2f), V(0.05f, 0.14f, 0.16f), V(-0.005f, 0.0f, 0.62f), V(0.005f, 0.0f, 0.62f), V(-0.005f, 0.02f, 0.62f), V(0.005f, 0.02f, 0.62f) }, 0.004f);
				b.Beam(V(0f, 0.72f, 0.66f), V(0f, 0.08f, 0.8f), 0.02f, 0.07f, V(0f, 0f, 1f), 0.004f);
				b.Use(Swatch.Iron);
				b.Plank(new[] { V(0.30f, 0.06f, -0.42f), V(0.17f, 0.04f, -0.12f), V(0.05f, 0.03f, 0.16f), V(0.015f, 0.03f, 0.36f) }, new[] { V(0.40f, 0.36f, -0.42f), V(0.19f, 0.36f, -0.12f), V(0.05f, 0.26f, 0.16f), V(0.015f, 0.12f, 0.36f) }, 0.012f);
				b.Wheel(V(-0.3f, 0.3f, 1.35f), 0.3f, 0.05f, 8);
				b.Wheel(V(0.3f, 0.3f, 1.35f), 0.3f, 0.05f, 8, 20f);
				b.Round(V(-0.34f, 0.3f, 1.35f), V(0.34f, 0.3f, 1.35f), 0.022f, 0.022f, 6);
				b.Use(Surface.Furniture);
				b.Beam(V(0f, 0.3f, 1.35f), V(0f, 0.56f, 1.38f), 0.1f, 0.07f, V(0f, 0f, 1f), 0.01f);
				b.Chain(V(0f, 0.5f, 1.45f), V(0f, 0.03f, 2.0f), 0.1f, 0.09f);
				b.SolidBetween(-0.34f, 0f, -1.1f, 0.34f, 0.7f, 1.6f);
			});
			list.Add(FarmPart.Harrow, Facing.Any, "Harrow", b =>
			{
				for (int i = 0; i < 4; i++)
				{
					float z = -0.55f + i * 0.37f;
					b.Wood(-0.72f + i * 0.05f, 0.14f, z - 0.035f, 0.72f - i * 0.05f, 0.21f, z + 0.035f, 0);
					if (!b.Middling) continue;
					b.Use(Swatch.Iron);
					for (int k = 0; k < 6; k++)
					{
						float x = -0.6f + i * 0.05f + k * (0.24f - i * 0.02f);
						b.Round(V(x, 0.24f, z), V(x + 0.02f, 0f, z - 0.03f), 0.012f, 0.004f, 4);
					}
				}
				for (int k = -1; k <= 1; k++) b.Wood(k * 0.5f - 0.03f, 0.2f, -0.6f, k * 0.5f + 0.03f, 0.26f, 0.6f, 2);
				b.Chain(V(-0.45f, 0.2f, 0.6f), V(0f, 0.04f, 1.15f), 0.04f, 0.08f);
				b.Chain(V(0.45f, 0.2f, 0.6f), V(0f, 0.04f, 1.15f), 0.04f, 0.08f);
				b.SolidBetween(-0.7f, 0f, -0.6f, 0.7f, 0.24f, 0.6f);
			});
			list.Add(FarmPart.OrchardLadder, Facing.Any, "Orchard Ladder", b =>
			{
				Vector3 top = V(0f, 2.75f, 0f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Furniture);
					b.Beam(V(k * 0.42f, 0f, 0.62f), top + V(k * 0.07f, 0f, 0f), 0.045f, 0.07f, V(0f, 0f, 1f), 0.01f);
				}
				b.Pole(V(0f, 0f, -0.85f), top + V(0f, 0.02f, 0f), 0.032f, 0.026f, 0.2f, Surface.Furniture);
				for (int i = 1; i < 8; i++)
				{
					float t = i / 8.4f;
					b.Wood(-0.42f + 0.35f * t, 2.75f * t - 0.02f, 0.62f * (1f - t) - 0.05f, 0.42f - 0.35f * t, 2.75f * t + 0.015f, 0.62f * (1f - t) + 0.05f, 0);
				}
				b.Basket(V(0.72f, 0f, 0.45f), 0.27f, 0.28f, Swatch.Apple, 0.05f, true);
				b.Basket(V(0.78f, 0f, -0.18f), 0.25f, 0.26f, Swatch.Moss, 0.048f, true);
				b.Basket(V(-0.72f, 0f, 0.1f), 0.24f, 0.24f, null, 0.05f, true);
				if (b.Fine)
				{
					b.Use(Swatch.Apple);
					for (int i = 0; i < 6; i++) b.Ball(On(b.Random.Between(0f, 360f), b.Random.Between(0.5f, 1f), 0.035f), V(0.045f, 0.04f, 0.045f), 7);
				}
				b.Solid(V(0f, 1.2f, 0.1f), V(0.6f, 2.4f, 0.7f));
			});
		}

		/// <summary>A head of cabbage: a ball in a rosette of outer leaves.</summary>
		private static void Cabbage(PieceBuilder b, Vector3 at, float r, Swatch colour)
		{
			b.Use(colour);
			b.Ball(at + V(0f, r * 0.35f, 0f), V(r * 0.62f, r * 0.56f, r * 0.62f), b.Fine ? 8 : 5);
			int leaves = b.Fine ? 7 : 4;
			for (int i = 0; i < leaves; i++)
			{
				float a = i * 360f / leaves + b.Random.Between(-9f, 9f);
				Vector3 o = On(a, 1f), s = On(a + 90f, 1f);
				Vector3 root = at + o * (r * 0.3f), mid = at + o * (r * 0.85f) + V(0f, r * 0.22f, 0f), tip = at + o * (r * 1.12f) + V(0f, r * 0.5f, 0f);
				var net = new Vector3[3, 3];
				for (int k = 0; k < 3; k++)
				{
					float w = (k - 1) * r;
					net[k, 0] = root + s * (w * 0.25f);
					net[k, 1] = mid + s * (w * 0.6f) + V(0f, k == 1 ? -r * 0.05f : r * 0.08f, 0f);
					net[k, 2] = tip + s * (w * 0.42f) + V(0f, k == 1 ? r * 0.05f : 0f, 0f);
				}
				b.TwoSided(net, 80f, 0.004f);
			}
		}

		/// <summary>A broad leaf, seen from both sides: tipped up by a number of degrees.</summary>
		internal static void Leaf(PieceBuilder b, Vector3 at, float size, float turn, float tip = 12f)
		{
			b.Push(at, V(tip, 0f, 0f));
			b.Push(Vector3.zero, V(0f, turn, 0f));
			b.Use(Swatch.Leaf);
			var net = new Vector3[3, 3];
			for (int k = 0; k < 3; k++)
			{
				float w = (k - 1) * size;
				net[k, 0] = V(w * 0.35f, 0f, size * 0.5f);
				net[k, 1] = V(w * 0.55f, k == 1 ? 0f : size * 0.14f, 0f);
				net[k, 2] = V(w * 0.12f, -size * 0.1f, -size * 0.6f);
			}
			b.TwoSided(net, 80f, 0.003f);
			b.Pop();
			b.Pop();
		}

		/// <summary>A leaf of two folded halves, seen from both sides: for plants that stand in their hundreds.</summary>
		private static void SmallLeaf(PieceBuilder b, Vector3 at, float size, float turn, float tip)
		{
			b.Push(at, V(tip, 0f, 0f));
			b.Push(Vector3.zero, V(0f, turn, 0f));
			b.Use(Swatch.Leaf);
			Vector3 stem = V(0f, 0f, size * 0.6f), end = V(0f, -size * 0.1f, -size * 0.7f);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 edge = V(side * size * 0.6f, size * 0.16f, size * 0.05f);
				b.Triangle(stem, end, edge);
				b.Triangle(stem, edge, end);
			}
			b.Pop();
			b.Pop();
		}

		// ── Making and keeping ──

		private static void Keeping(List<BuiltinPiece> list)
		{
			list.Add(FarmPart.Mound, Facing.Any, "Earth Mound", b =>
			{
				// A barrel vault of stone under a hill of turf; the front wall holds the earth back.
				const float half = 1.2f, spring = 1.35f, rise = 0.95f, front = 2.6f, back = -2.6f;
				b.Use(Surface.Stone);
				b.Vault(half, spring, rise, back, front - 0.4f, 0, false, 12);
				for (int k = -1; k <= 1; k += 2)
				{
					if (k > 0) b.Quad(V(half, 0f, front - 0.4f), V(half, spring, front - 0.4f), V(half, spring, back), V(half, 0f, back));
					else b.Quad(V(-half, 0f, back), V(-half, spring, back), V(-half, spring, front - 0.4f), V(-half, 0f, front - 0.4f));
				}
				b.VaultEnd(half, 0f, spring, rise, back);
				b.Use(Surface.Flagstone);
				b.Quad(V(-half, 0.02f, back), V(-half, 0.02f, front + 0.5f), V(half, 0.02f, front + 0.5f), V(half, 0.02f, back));
				b.Push(V(0f, 0f, front - 0.2f));
				b.Use(Surface.Stone);
				b.ArchedWall(-2.3f, 2.3f, 2.72f, 0.66f, 1.55f, 0.58f, -0.22f, 0.22f, false, 12, true);
				b.Use(Surface.StoneTrim);
				b.ArchStones(0.66f, 1.55f, 0.58f, 0.26f, -0.2f, 0.27f, 9);
				b.Worn(-2.42f, 2.7f, -0.3f, 2.42f, 2.86f, 0.32f, 0.03f, 0.03f, 0);
				b.Opening(-0.66f, 0f, 0.66f, 2.1f);
				b.Pop();
				// The hill: steep at the front wall, running out at the back.
				int across = b.Fine ? 18 : b.Middling ? 10 : 6, deep = b.Fine ? 14 : b.Middling ? 8 : 4, seed = b.Random.Range(9999);
				var hill = new Vector3[across + 1, deep + 1];
				for (int i = 0; i <= across; i++)
				{
					for (int j = 0; j <= deep; j++)
					{
						double a = Math.PI * i / across;
						float t = j / (float)deep, shrink = (float)Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow(t, 3.2)));
						float x = -(float)Math.Cos(a) * 3.3f * (0.35f + 0.65f * shrink), y = (float)Math.Pow(Math.Sin(a), 0.8) * 2.95f * shrink;
						float off = 1f + (Noise(V(x * 0.9f, y * 0.9f, t * 4f), seed) - 0.5f) * 0.22f * Math.Min(1f, t * 5f);
						hill[i, j] = V(x * off, y * off - 0.06f, front - 0.42f - t * 7.2f);
					}
				}
				b.Use(Surface.Moss);
				b.Net(hill, 80f);
				b.Brow(hill, 2.25f, 2.65f, front - 0.42f);
				if (b.Middling)
				{
					for (int i = 0; i < 9; i++)
					{
						float side = i % 2 == 0 ? 1f : -1f;
						b.Stone(V(side * b.Random.Between(2.5f, 3.2f), 0f, front - b.Random.Between(0.1f, 3.6f)), b.Random.Between(0.13f, 0.28f));
					}
					// The vent the damp goes out by.
					b.Use(Surface.Brick);
					b.Box(-0.2f, 2.3f, -1.5f, 0.2f, 3.35f, -1.1f, 0.02f);
					b.Use(Surface.StoneTrim);
					b.Box(-0.27f, 3.35f, -1.57f, 0.27f, 3.42f, -1.03f, 0.015f);
				}
				for (int k = -1; k <= 1; k += 2)
				{
					b.SolidBetween(k > 0 ? half : -2.75f, 0f, back - 0.6f, k > 0 ? 2.75f : -half, 1.9f, front);
					b.SolidBetween(k > 0 ? 0.66f : -2.3f, 0f, front - 0.42f, k > 0 ? 2.3f : -0.66f, 2.8f, front + 0.02f);
				}
				b.SolidBetween(-2.4f, 0f, back - 0.9f, 2.4f, 2.2f, back);
				b.SolidBetween(-1.5f, 2.3f, back, 1.5f, 2.8f, front);
			});
			list.Add(FarmPart.Hams, Facing.Any, "Hams", b =>
			{
				b.Pole(V(-1f, -0.03f, 0f), V(1f, -0.03f, 0f), 0.03f, 0.028f, 0.2f);
				for (int i = 0; i < 7; i++)
				{
					float x = -0.84f + i * 0.28f, drop = b.Random.Between(0.16f, 0.26f), size = b.Random.Between(0.9f, 1.15f);
					b.Use(Swatch.Rope);
					if (b.Middling) b.Round(V(x, -0.03f, 0f), V(x, -drop, 0f), 0.006f, 0.006f, 3, false, false);
					if (i % 3 == 2)
					{
						// A loop of sausages.
						b.Use(Swatch.BookRed);
						if (!b.Middling) b.Ball(V(x, -drop - 0.17f, 0f), V(0.09f, 0.2f, 0.03f), 7);
						else for (int s = 0; s < 6; s++)
						{
							double a = Math.PI * 2.0 * s / 6 + 0.3;
							b.Push(V(x, -drop - 0.17f, 0f) + V((float)Math.Sin(a) * 0.07f, (float)Math.Cos(a) * 0.15f, 0f), V(0f, 0f, -(float)(a * 180.0 / Math.PI) + 90f));
							b.Ball(Vector3.zero, V(0.028f, 0.085f, 0.028f), 7);
							b.Pop();
						}
						continue;
					}
					b.Use(i % 2 == 0 ? Swatch.Leather : Swatch.Clay);
					b.Lathe(V(x, -drop - 0.5f * size, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.09f * size, 0.04f), new Vector2(0.13f * size, 0.17f * size), new Vector2(0.09f * size, 0.32f * size), new Vector2(0.035f, 0.43f * size), new Vector2(0.03f, 0.5f * size), new Vector2(0f, 0.51f * size) }, 9, 0f, 360f, 70f);
				}
			});
			list.Add(FarmPart.CheeseShelf, Facing.Any, "Cheese Shelf", b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(k * 0.92f - 0.035f, 0f, 0.02f, k * 0.92f + 0.035f, 1.95f, 0.09f, 1);
					b.Wood(k * 0.92f - 0.035f, 0f, 0.4f, k * 0.92f + 0.035f, 1.95f, 0.47f, 1);
				}
				for (int r = 0; r < 4; r++)
				{
					float y = 0.3f + r * 0.5f;
					b.Wood(-0.98f, y, 0f, 0.98f, y + 0.035f, 0.5f, 0);
					for (int i = 0; i < (b.Middling ? 5 : 0); i++)
					{
						if (b.Random.Chance(0.12f)) continue;
						float rad = r < 2 ? 0.165f : 0.13f, h = r < 2 ? 0.14f : 0.09f, x = -0.76f + i * 0.38f;
						int high = r == 3 ? 1 : b.Random.Chance(0.35f) ? 2 : 1;
						for (int s = 0; s < high; s++)
						{
							b.Use(b.Random.Pick(Swatch.Wax, Swatch.Straw, Swatch.Cream, r == 1 ? Swatch.Red : Swatch.Bread));
							b.Lathe(V(x + b.Random.Between(-0.01f, 0.01f), y + 0.035f + s * h * 1.01f, 0.25f), new[] { new Vector2(rad * 0.93f, 0f), new Vector2(rad, h * 0.22f), new Vector2(rad, h * 0.78f), new Vector2(rad * 0.93f, h), new Vector2(0f, h) }, 11, 0f, 360f, 50f);
						}
					}
				}
				b.SolidBetween(-0.98f, 0f, 0f, 0.98f, 1.95f, 0.5f);
			});
			list.Add(FarmPart.CheesePress, Facing.Any, "Cheese Press", b =>
			{
				b.Wood(-0.75f, 0.42f, -0.24f, 0.5f, 0.54f, 0.24f, 0, Surface.Timber, 0.02f);
				foreach (float x in new[] { -0.6f, 0.36f }) for (int k = -1; k <= 1; k += 2) b.Wood(x - 0.05f, 0f, k * 0.17f - 0.05f, x + 0.05f, 0.43f, k * 0.17f + 0.05f, 1, Surface.Timber);
				b.Wood(-0.62f, 0.5f, -0.05f, -0.52f, 1.35f, 0.05f, 1, Surface.Timber);
				b.Wood(0.24f, 0.5f, -0.18f, 0.32f, 1.25f, -0.1f, 1, Surface.Timber);
				b.Wood(0.24f, 0.5f, 0.1f, 0.32f, 1.25f, 0.18f, 1, Surface.Timber);
				b.Use(Surface.Timber);
				b.Beam(V(-0.62f, 1.18f, 0f), V(1.35f, 0.96f, 0f), 0.09f, 0.11f, Up, 0.015f);
				b.Tub(V(-0.14f, 0.54f, 0f), 0.19f, 0.19f, 0.22f, Swatch.Cream, 0.85f, 0.02f);
				b.Wood(-0.22f, 0.7f, -0.08f, -0.06f, 1.08f, 0.08f, 1);
				b.Use(Swatch.Rope);
				if (b.Middling) b.Round(V(1.2f, 0.95f, 0f), V(1.2f, 0.56f, 0f), 0.014f, 0.014f, 4, false, false);
				b.Stone(V(1.2f, 0.28f, 0f), 0.2f, Surface.StoneTrim, 3);
				b.Bucket(V(-0.14f, 0f, 0.36f), Swatch.Cream, 0.5f, 0.9f, 60f);
				b.SolidBetween(-0.75f, 0f, -0.24f, 0.5f, 1.2f, 0.24f);
			});
			list.Add(FarmPart.CiderMill, Facing.Any, "Cider Mill", b =>
			{
				// A ring trough and a runner stone; a beast walks the long beam round.
				b.Use(Surface.StoneTrim);
				int stones = b.Fine ? 14 : 8;
				b.Lathe(Vector3.zero, new[] { new Vector2(1.55f, -0.1f), new Vector2(1.58f, 0.48f), new Vector2(1.42f, 0.5f), new Vector2(1.34f, 0.24f), new Vector2(0.98f, 0.24f), new Vector2(0.9f, 0.5f), new Vector2(0.72f, 0.48f), new Vector2(0.7f, 0f) }, 24);
				if (b.Fine)
				{
					b.Use(Swatch.Soot);
					for (int i = 0; i < stones; i++) { b.Push(Vector3.zero, V(0f, i * 360f / stones, 0f)); b.Box(-0.006f, 0.02f, 1.5f, 0.006f, 0.44f, 1.578f); b.Pop(); }
				}
				b.Use(Swatch.Bread);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.36f, 0.27f), new Vector2(1.16f, 0.32f), new Vector2(0.96f, 0.27f) }, 24);
				if (b.Fine)
				{
					b.Use(Swatch.Apple);
					for (int i = 0; i < 20; i++) b.Ball(On(i * 9f + 40f, b.Random.Between(1.04f, 1.3f), 0.33f), V(0.045f, 0.042f, 0.045f), 6);
				}
				b.Pole(V(0f, -0.1f, 0f), V(0f, 1.35f, 0f), 0.12f, 0.1f, 0f);
				b.Push(V(1.15f, 0.86f, 0f));
				b.Use(Surface.StoneTrim);
				b.Push(Vector3.zero, V(0f, 0f, -90f));
				b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.15f), new Vector2(0.55f, -0.15f), new Vector2(0.6f, -0.11f), new Vector2(0.6f, 0.11f), new Vector2(0.55f, 0.15f), new Vector2(0f, 0.15f) }, 20);
				b.Pop();
				b.Pop();
				b.Use(Surface.Timber);
				b.Beam(V(-0.25f, 0.86f, 0f), V(2.9f, 0.92f, 0f), 0.11f, 0.12f, Up, 0.02f);
				b.Use(Swatch.Leather);
				if (b.Middling) b.Round(V(2.72f, 0.92f, 0f), V(2.72f, 0.7f, 0.4f), 0.02f, 0.02f, 4);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 0.3f, 0f), V(3.05f, 0.6f, 1.3f), 0f, k * 45f);
				b.Solid(V(1.15f, 0.86f, 0f), V(0.34f, 1.2f, 1.1f));
			});
			list.Add(FarmPart.Cowl, Facing.Any, "Oast Cowl", b =>
			{
				b.Use(Surface.Paint);
				b.Push(V(0f, 0f, 0f), V(9f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(0.62f, 0f), new Vector2(0.60f, 0.2f), new Vector2(0.16f, 1.9f), new Vector2(0.05f, 1.98f) }, 14, 50f, 310f);
				b.Use(Swatch.Soot);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.045f, 1.95f), new Vector2(0.15f, 1.88f), new Vector2(0.58f, 0.2f), new Vector2(0.60f, 0f) }, 14, 50f, 310f);
				b.Pop();
				b.Use(Surface.Paint);
				b.Lathe(V(0f, -0.25f, 0f), new[] { new Vector2(0.66f, 0f), new Vector2(0.66f, 0.28f), new Vector2(0.56f, 0.3f), new Vector2(0.56f, 0f) }, 16);
				// The vane that turns its back to the wind.
				b.Use(Surface.Furniture);
				b.Beam(V(0f, 0.35f, -0.5f), V(0f, 0.95f, -1.7f), 0.05f, 0.07f, Up, 0.01f);
				b.Push(V(0f, 0.95f, -1.7f), V(0f, 90f, 0f));
				b.Extrude(new[] { new Vector2(-0.02f, -0.12f), new Vector2(0.42f, -0.03f), new Vector2(0.3f, 0.1f), new Vector2(0.45f, 0.24f), new Vector2(0f, 0.16f) }, -0.014f, 0.014f);
				b.Pop();
			});
		}

		/// <summary>The same net seen from its other side.</summary>
		internal static Vector3[,] Backwards(Vector3[,] net)
		{
			int nu = net.GetLength(0), nv = net.GetLength(1);
			var turned = new Vector3[nu, nv];
			for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) turned[nu - 1 - i, j] = net[i, j];
			return turned;
		}
	}
}
