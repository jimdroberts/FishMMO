using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Wells, wood, water, washing.</summary>
	internal static partial class FarmParts
	{
		private static void Yard(List<BuiltinPiece> list)
		{
			list.Add(FarmPart.WellRing, Facing.Any, "Well Ring", b =>
			{
				b.Use(Surface.Stone);
				b.Turned(Vector3.zero, new[] { new Vector2(0.9f, -0.2f), new Vector2(0.84f, 0.74f) }, 18, 0.02f);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.60f, 0.76f), new Vector2(0.60f, 0.1f) }, 18);
				Mouth(b, 0.6f, 0.12f);
				b.Use(Surface.StoneTrim);
				int stones = b.Fine ? 11 : 6;
				for (int i = 0; i < stones; i++) Kerb(b, i, stones, 0.57f, 0.91f, 0.73f, 0.87f);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 0.43f, 0f), V(1.68f, 0.86f, 0.70f), 0f, k * 45f);
			});
			list.Add(FarmPart.WellRing, Facing.Marble, "Well Ring Dressed", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.12f, -0.2f), new Vector2(1.12f, 0.14f), new Vector2(1.07f, 0.18f), new Vector2(0.86f, 0.18f), new Vector2(0.80f, 0.28f), new Vector2(0.80f, 0.70f), new Vector2(0.92f, 0.78f), new Vector2(0.94f, 0.90f), new Vector2(0.56f, 0.90f), new Vector2(0.56f, 0.1f) }, 8, 22.5f, 382.5f, 20f);
				Mouth(b, 0.56f, 0.12f);
				if (b.Fine)
				{
					for (int i = 0; i < 8; i++)
					{
						b.Push(Vector3.zero, V(0f, i * 45f, 0f));
						b.Box(-0.2f, 0.36f, 0.72f, 0.2f, 0.62f, 0.755f, 0.012f, 0, Faces.Back);
						b.Pop();
					}
				}
				b.Solid(V(0f, 0.45f, 0f), V(1.64f, 0.9f, 1.64f));
				b.SolidBetween(-1.02f, 0f, -1.02f, 1.02f, 0.18f, 1.02f);
			});
			Covered(list, FarmPart.WellFrame, "Well Frame", (b, cover) =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(k * 1.02f - 0.075f, -0.3f, -0.075f, k * 1.02f + 0.075f, 2.3f, 0.075f, 1, Surface.Timber, 0.02f);
					b.SolidBetween(k * 1.02f - 0.1f, 0f, -0.1f, k * 1.02f + 0.1f, 2.3f, 0.1f);
					b.Use(Surface.Timber);
					if (b.Middling) for (int s = -1; s <= 1; s += 2) b.Beam(V(k * 1.02f, 1.75f, s * 0.05f), V(k * 1.02f, 2.27f, s * 0.5f), 0.07f, 0.09f, Up, 0.012f);
					b.Wood(k * 1.02f - 0.06f, 2.24f, -0.66f, k * 1.02f + 0.06f, 2.36f, 0.66f, 2, Surface.Timber, 0.015f);
					b.Use(Surface.Board);
					b.Push(V(k * 1.02f, 0f, 0f), V(0f, 90f, 0f));
					b.Extrude(new[] { new Vector2(-0.62f, 2.34f), new Vector2(0f, 2.92f), new Vector2(0.62f, 2.34f) }, -0.02f, 0.02f, 0f, 0);
					b.Pop();
				}
				b.Pole(V(-1.1f, 1.42f, 0f), V(1.2f, 1.42f, 0f), 0.085f, 0.085f, 0f);
				Winding(b, V(0f, 1.42f, 0f), 0.085f, 0.36f, V(0f, 0.92f, 0f));
				b.Use(Swatch.Iron);
				b.Bent(new[] { V(1.18f, 1.42f, 0f), V(1.32f, 1.42f, 0f), V(1.34f, 1.42f, 0f), V(1.34f, 1.16f, 0.12f), V(1.36f, 1.12f, 0.14f), V(1.56f, 1.12f, 0.14f) }, 0.018f, 6);
				b.Bucket(V(0f, 0.64f, 0f), Swatch.Water, 0.7f, 1f, 0f, true);
				b.Gabled(-1.32f, 1.32f, 0.82f, 2.26f, 0.74f, cover);
			});
			list.Add(FarmPart.WellFrame, Facing.Metal, "Well Hoop", b =>
			{
				// An iron arch with a wheel, a rope and a bucket at the rim.
				b.Use(Swatch.Iron);
				var arch = new List<Vector3> { V(-0.76f, 0.8f, 0f), V(-0.76f, 1.5f, 0f) };
				int bows = b.Middling ? 8 : 4;
				for (int i = 1; i < bows; i++)
				{
					double a = Math.PI * (1.0 - i / (double)bows);
					arch.Add(V((float)Math.Cos(a) * 0.76f, 1.5f + (float)Math.Sin(a) * 0.7f, 0f));
				}
				arch.Add(V(0.76f, 1.5f, 0f));
				arch.Add(V(0.76f, 0.8f, 0f));
				b.Tube(arch, 0.028f, 6);
				b.Push(V(0f, 1.98f, 0f), V(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.03f), new Vector2(0.13f, -0.03f), new Vector2(0.1f, 0f), new Vector2(0.13f, 0.03f), new Vector2(0f, 0.03f) }, 12);
				b.Pop();
				b.Round(V(0f, 1.98f, 0f), V(0f, 2.22f, 0f), 0.014f, 0.014f, 5);
				b.Use(Swatch.Rope);
				b.Round(V(0.12f, 1.98f, 0f), V(0.12f, 1.28f, 0f), 0.012f, 0.012f, 4, false, false);
				b.Round(V(-0.12f, 1.98f, 0f), V(-0.66f, 0.95f, 0.1f), 0.012f, 0.012f, 4, false, false);
				b.Bucket(V(0.12f, 0.92f, 0f), Swatch.Water, 0.4f, 0.85f, 90f, true);
			});
			list.Add(FarmPart.WellSweep, Facing.Any, "Well Sweep", b =>
			{
				// The fork stands 2.2 m behind the well; a stone on the short arm lifts the full bucket.
				Vector3 fork = V(0f, 2.35f, -2.2f);
				b.Pole(V(0f, -0.5f, -2.2f), V(0f, 1.95f, -2.2f), 0.13f, 0.1f);
				for (int k = -1; k <= 1; k += 2) b.Pole(V(0f, 1.9f, -2.2f), V(k * 0.2f, 2.6f, -2.2f), 0.085f, 0.05f);
				b.Pole(V(-0.24f, 2.36f, -2.2f), V(0.24f, 2.36f, -2.2f), 0.025f, 0.025f, 0f);
				Vector3 tip = V(0f, 3.5f, 0f), tail = fork + (fork - tip) * 0.62f;
				b.Pole(tail, tip, 0.085f, 0.035f, 0.5f);
				b.Push(tail + V(0f, -0.02f, 0.12f));
				b.Stone(V(0f, -0.3f, 0f), 0.26f, Surface.StoneTrim, 3);
				b.Use(Swatch.Rope);
				if (b.Middling) b.Round(V(0f, 0.12f, -0.09f), V(0f, 0.14f, 0.05f), 0.13f, 0.12f, 8, false, false);
				b.Pop();
				b.Use(Swatch.Rope);
				b.Round(V(0f, 3.48f, 0f), V(0f, 1.36f, 0f), 0.013f, 0.013f, 5, false, false);
				b.Bucket(V(0f, 0.95f, 0f), Swatch.Water, 0.7f, 1f, 90f, true);
				b.SolidBetween(-0.14f, 0f, -2.34f, 0.14f, 2.3f, -2.06f);
			});
			list.Add(FarmPart.WellDome, Facing.Any, "Well Dome", b =>
			{
				b.Use(Surface.Adobe);
				for (int k = 0; k < 4; k++)
				{
					b.Push(Vector3.zero, V(0f, k * 90f, 0f));
					b.Push(V(0f, 0f, 1.28f));
					b.ArchedWall(-1.42f, 1.42f, 2.45f, 0.85f, 1.35f, 0.8f, -0.14f, 0.14f, true, 12);
					b.Pop();
					b.Box(1.12f, -0.2f, 1.12f, 1.52f, 2.55f, 1.52f, 0.05f, 1);
					b.Solid(V(1.3f, 1.2f, 1.3f), V(0.44f, 2.5f, 0.44f));
					b.Use(Surface.StoneTrim);
					b.Box(1.08f, -0.2f, 1.08f, 1.56f, 0.34f, 1.56f, 0.03f);
					b.Use(Surface.Adobe);
					b.Pop();
				}
				b.Box(-1.5f, 2.42f, -1.5f, 1.5f, 2.56f, 1.5f, 0.04f);
				var dome = new List<Vector2>();
				int rows = b.Fine ? 9 : 4;
				for (int i = 0; i <= rows; i++)
				{
					double a = Math.PI * 0.5 * i / rows;
					dome.Add(new Vector2((float)Math.Cos(a) * 1.3f, 2.56f + (float)Math.Pow(Math.Sin(a), 0.86) * 1.15f));
				}
				b.Lathe(Vector3.zero, dome.ToArray(), 20);
				b.Use(Swatch.Brass);
				b.Lathe(V(0f, 3.68f, 0f), new[] { new Vector2(0.07f, 0f), new Vector2(0.03f, 0.1f), new Vector2(0.08f, 0.2f), new Vector2(0.03f, 0.29f), new Vector2(0.005f, 0.5f) }, 8);
				b.Use(Swatch.Rope);
				b.Round(V(0f, 2.45f, 0f), V(0f, 1.2f, 0f), 0.013f, 0.013f, 5, false, false);
				b.Bucket(V(0f, 0.9f, 0f), Swatch.Water, 0.7f, 1f, 0f, true);
			});
			list.Add(FarmPart.Pump, Facing.Any, "Yard Pump", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.42f, -0.1f, -0.3f, 0.42f, 0.12f, 1.02f, 0.03f);
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0.1f, -0.02f), new[] { new Vector2(0.17f, 0f), new Vector2(0.17f, 0.05f), new Vector2(0.09f, 0.1f), new Vector2(0.085f, 0.78f), new Vector2(0.12f, 0.82f), new Vector2(0.12f, 1.08f), new Vector2(0.10f, 1.14f), new Vector2(0.03f, 1.22f), new Vector2(0.025f, 1.32f), new Vector2(0f, 1.33f) }, 12);
				b.Tube(new[] { V(0f, 0.86f, 0.06f), V(0f, 0.88f, 0.24f), V(0f, 0.84f, 0.32f), V(0f, 0.72f, 0.34f) }, 0.035f, 8);
				if (b.Middling) b.Beam(V(0f, 1.24f, -0.02f), V(0f, 1.30f, -0.18f), 0.03f, 0.04f, Up, 0.006f);
				if (b.Middling) b.Tube(Smooth(new[] { V(0f, 1.38f, 0.02f), V(0f, 1.34f, -0.24f), V(0f, 1.0f, -0.46f), V(0f, 0.72f, -0.5f) }, 3), 0.018f, 6);
				else b.Tube(new[] { V(0f, 1.38f, 0.02f), V(0f, 1.24f, -0.36f), V(0f, 0.72f, -0.5f) }, 0.02f, 6);
				b.Push(V(0f, 0.1f, 0.62f));
				b.Use(Surface.StoneTrim);
				b.Box(-0.38f, 0f, -0.3f, 0.38f, 0.42f, 0.3f, 0.03f, -1, Faces.Top);
				Rim(b, 0.38f, 0.3f, 0.29f, 0.21f, 0.42f, 0.33f);
				b.Pop();
				b.Mark(MarkKind.Drip, V(0f, 0.7f, 0.34f), 0.5f);
				b.SolidBetween(-0.38f, 0f, -0.15f, 0.38f, 0.52f, 0.92f);
				b.SolidBetween(-0.14f, 0f, -0.16f, 0.14f, 1.4f, 0.12f);
			});
			// By itself, or against a wall where a gutter's end fills it.
			for (int i = 0; i < 2; i++)
			{
				bool spout = i == 1;
				list.Add(FarmPart.Butt, spout ? Facing.Timber : Facing.Any, spout ? "Water Butt Under A Gutter" : "Water Butt", b =>
				{
					for (int k = -1; k <= 1; k += 2) b.Wood(k * 0.24f - 0.06f, 0f, 0.02f, k * 0.24f + 0.06f, 0.3f, 0.74f, 2, Surface.Timber, 0.02f);
					b.Cask(V(0f, 0.3f, 0.38f), 0.36f, 1.0f, Surface.Furniture, true);
					b.Use(Surface.Furniture);
					b.Round(V(0f, 0.46f, 0.70f), V(0f, 0.45f, 0.82f), 0.025f, 0.02f, 7);
					b.Round(V(0f, 0.52f, 0.78f), V(0f, 0.38f, 0.78f), 0.012f, 0.012f, 5);
					if (spout) b.Pole(V(0f, 2.55f, 0.02f), V(0f, 1.62f, 0.26f), 0.05f, 0.045f, 0f, Surface.Timber, 7);
					b.Bucket(V(0.02f, 0f, 0.92f), Swatch.Water, 0.4f, 0.85f, 40f);
					b.SolidBetween(-0.36f, 0f, 0.02f, 0.36f, 1.3f, 0.74f);
				});
			}
			list.Add(FarmPart.Buckets, Facing.Any, "Yoke And Buckets", b =>
			{
				b.Bucket(V(-0.3f, 0f, 0.05f), Swatch.Water, 0.8f, 1.15f, 20f);
				b.Bucket(V(0.28f, 0f, -0.05f), Swatch.Water, 0.72f, 1.15f, -50f);
				b.Push(V(0f, 0.31f, 0f), V(4f, 12f, 3f));
				b.Use(Surface.Furniture);
				b.Grown(new[] { V(-0.62f, 0.02f, 0f), V(-0.4f, 0.05f, 0f), V(-0.14f, 0.0f, -0.02f), V(0.14f, 0.0f, -0.02f), V(0.4f, 0.05f, 0f), V(0.62f, 0.02f, 0f) }, new[] { 0.02f, 0.035f, 0.05f, 0.05f, 0.035f, 0.02f }, 7);
				b.Pop();
			});

			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(FarmPart.WoodStack, Facing.Any, $"Wood Stack {i + 1}", b =>
				{
					// Split billets end on between two posts, a few boards or bark over them.
					for (int k = -1; k <= 1; k += 2)
					{
						foreach (float z in new[] { 0.08f, 0.5f }) b.Pole(V(k * 1.12f, -0.25f, z), V(k * 1.16f, 1.38f, z), 0.045f, 0.035f);
					}
					foreach (float z in new[] { 0.1f, 0.48f }) b.Pole(V(-1.15f, 0.05f, z), V(1.15f, 0.05f, z), 0.05f, 0.045f, 0.2f);
					int rows = b.Fine ? 9 : b.Middling ? 5 : 0;
					if (rows == 0)
					{
						b.Use(Swatch.Bread);
						b.Box(-1.08f, 0.1f, 0.02f, 1.08f, 1.22f, 0.56f);
					}
					float size = rows > 0 ? 1.12f / rows : 0f;
					for (int r = 0; r < rows; r++)
					{
						int count = (int)(2.14f / (size * 1.12f));
						for (int k = 0; k < count - r % 2; k++)
						{
							float x = -1.07f + (k + 0.5f + r % 2 * 0.5f) * 2.14f / count, y = 0.1f + (r + 0.45f) * size, z0 = b.Random.Between(-0.02f, 0.05f), z1 = b.Random.Between(0.52f, 0.6f), h = size * 0.53f;
							int sides = b.Fine ? b.Random.Chance(0.35f) ? 6 : 3 : 4;
							b.Push(V(x, y, 0f), V(0f, 0f, b.Random.Between(0f, 360f)));
							b.Use(Surface.Timber);
							b.Round(V(0f, 0f, z0), V(0f, 0f, z1), h * 1.08f, h * 1.02f, sides, false, false);
							b.Use(k % 4 == 1 ? Swatch.Paper : Swatch.Bread);
							b.Round(V(0f, 0f, z1), V(0f, 0f, z1 + 0.004f), h * 1.02f, h, sides, false, true);
							b.Round(V(0f, 0f, z0 - 0.004f), V(0f, 0f, z0), h, h * 1.08f, sides, true, false);
							b.Pop();
						}
					}
					if (look == 0) b.Slope(-1.3f, 1.3f, 1.5f, -0.02f, 1.3f, 0.76f, Surface.Board, 0.035f, 3);
					else
					{
						for (int k = 0; k < (b.Middling ? 5 : 0); k++) b.LogWithEnds(V(-0.9f + k * 0.44f, 1.28f, 0.0f), V(-0.88f + k * 0.44f, 1.27f, 0.56f), 0.07f, 0.065f, 7);
					}
					b.SolidBetween(-1.2f, 0f, 0f, 1.2f, 1.3f, 0.6f);
				});
				list.Add(FarmPart.LogStack, Facing.Any, $"Log Stack {i + 1}", b =>
				{
					// Whole trunks, wedged so they don't roll.
					int[] rows = look == 0 ? new[] { 5, 4, 3 } : new[] { 4, 3, 1 };
					float r = look == 0 ? 0.19f : 0.23f;
					for (int row = 0; row < rows.Length; row++)
					{
						for (int k = 0; k < rows[row]; k++)
						{
							float z = (k - (rows[0] - 1) * 0.5f + row * 0.5f) * r * 2.04f, y = r + row * r * 1.76f, off = b.Random.Between(-0.2f, 0.2f), thick = r * b.Random.Between(0.92f, 1f);
							b.LogWithEnds(V(-1.75f + off, y, z), V(1.75f + off, y, z), thick, thick * 0.9f, 10);
							if (!b.Fine || !b.Random.Chance(0.5f)) continue;
							b.Use(Surface.Timber);
							float x = b.Random.Between(-1f, 1f);
							b.Round(V(x, y + thick * 0.7f, z), V(x + 0.05f, y + thick * 1.25f, z + 0.03f), 0.035f, 0.025f, 5);
						}
					}
					float half = rows[0] * r * 1.02f;
					foreach (float x in new[] { -1.1f, 1.1f })
					{
						for (int k = -1; k <= 1; k += 2) b.Pole(V(x, -0.3f, k * (half + 0.06f)), V(x, look == 0 ? 0.62f : 0.5f, k * (half + 0.08f)), 0.05f, 0.045f);
					}
					b.SolidBetween(-1.8f, 0f, -half, 1.8f, r * 2f + r * 1.76f, half);
				});
			}
			list.Add(FarmPart.ChopBlock, Facing.Any, "Chopping Block", b =>
			{
				b.Use(Surface.Timber);
				b.Turned(Vector3.zero, new[] { new Vector2(0.34f, -0.05f), new Vector2(0.29f, 0.1f), new Vector2(0.275f, 0.5f) }, 12, 0.05f);
				b.Use(Swatch.Bread);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.28f, 0.498f), new Vector2(0f, 0.505f) }, 12);
				// The axe is left standing in it.
				b.Push(V(0.03f, 0.44f, 0f), V(0f, 25f, 148f));
				b.Hand(Tool.Axe, V(-0.14f, -0.74f, 0f), 0f, 0f);
				b.Pop();
				for (int i = 0; i < (b.Fine ? 11 : b.Middling ? 5 : 0); i++)
				{
					Vector3 at = On(b.Random.Between(0f, 360f), b.Random.Between(0.5f, 1f), 0.05f), way = On(b.Random.Between(0f, 360f), 0.2f, 0.02f);
					b.Use(i % 3 == 0 ? Swatch.Paper : Swatch.Bread);
					b.Round(at - way, at + way, 0.06f, 0.06f, 3);
				}
				b.SolidBetween(-0.26f, 0f, -0.26f, 0.26f, 0.5f, 0.26f);
			});

			list.Add(FarmPart.LinePost, Facing.Any, "Washing Post", b =>
			{
				b.Pole(V(0f, -0.4f, 0f), V(0f, 2.15f, 0f), 0.055f, 0.045f);
				b.Wood(-0.03f, 1.97f, -0.38f, 0.03f, 2.04f, 0.38f, 2, Surface.Timber);
				b.Use(Surface.Timber);
				if (b.Middling) for (int k = -1; k <= 1; k += 2) b.Beam(V(0f, 1.72f, k * 0.03f), V(0f, 1.99f, k * 0.28f), 0.035f, 0.04f, Up, 0.006f);
				b.SolidBetween(-0.06f, 0f, -0.06f, 0.06f, 2.1f, 0.06f);
			});
			list.Add(FarmPart.Line, Facing.Any, "Washing Line", b =>
			{
				if (b.Level > 1) return;
				b.Use(Swatch.Rope);
				b.Tube(Hang(V(-2f, 0f, 0f), V(2f, 0f, 0f), 0.2f, 10), 0.008f, 4);
			});
			for (int i = 0; i < 6; i++)
			{
				int look = i;
				list.Add(FarmPart.Washing, Facing.Any, $"Washing {i + 1}", b =>
				{
					float half = look == 0 ? 0.62f : look == 1 ? 0.34f : look == 4 ? 0.42f : 0.3f;
					Vector3 At(float x, float y) => V(x, y, 0.05f * -y * (float)Math.Sin(x * 6f + look));
					void Sheet(float x0, float x1, float y1, Func<float, float> edge = null) => b.Sheet((u, v) =>
					{
						float y = y1 * v, squeeze = edge == null ? 1f : edge(v), mid = (x0 + x1) * 0.5f;
						return At(mid + (x0 - mid + (x1 - x0) * u) * squeeze, y);
					}, 7, 6);
					switch (look)
					{
						case 0: b.Use(Swatch.Linen); Sheet(-half, half, -1.25f); break;
						case 1:
							// A shirt pegged at its hem, the sleeves hanging.
							b.Use(Swatch.FlowerWhite);
							Sheet(-half, half, -0.78f, v => 1f - 0.12f * v);
							for (int k = -1; k <= 1; k += 2) b.Tube(new[] { At(k * 0.28f, -0.68f), At(k * 0.42f, -0.86f), At(k * 0.44f, -1.22f) }, 1f, 6, new[] { 0.10f, 0.08f, 0.06f });
							break;
						case 2: b.Use(Swatch.Blue); Sheet(-half, half, -0.95f, v => 0.72f + 0.75f * v); break;
						case 3:
							b.Use(Swatch.Red);
							for (int k = -1; k <= 1; k += 2)
							{
								b.Tube(new[] { At(k * 0.14f, 0f), At(k * 0.14f, -0.28f), At(k * 0.15f, -0.52f), At(k * 0.17f + 0.09f, -0.6f) }, 1f, 6, new[] { 0.055f, 0.05f, 0.04f, 0.035f });
							}
							break;
						case 4: b.Use(Swatch.Green); Sheet(-half, half, -0.7f); b.Use(Swatch.Cream); b.Sheet((u, v) => At(-half + 2f * half * u, -0.7f - 0.08f * v), 7, 1); break;
						default:
							b.Use(Swatch.Leather);
							Sheet(-0.24f, 0.24f, -0.25f);
							for (int k = -1; k <= 1; k += 2) b.Sheet((u, v) => At(k * 0.13f + (u - 0.5f) * 0.22f, -0.24f - 0.6f * v), 4, 4);
							break;
					}
					if (!b.Fine) return;
					b.Use(Surface.Furniture);
					for (int k = -1; k <= 1; k += 2) b.Box(k * half * 0.8f - 0.012f, -0.05f, -0.02f, k * half * 0.8f + 0.012f, 0.05f, 0.02f, 0.004f, 1);
				});
			}
			Covered(list, FarmPart.Privy, "Privy", (b, cover) =>
			{
				for (int x = -1; x <= 1; x += 2)
				{
					for (int z = -1; z <= 1; z += 2) b.Wood(x * 0.6f - 0.05f, -0.1f, z * 0.6f - 0.05f, x * 0.6f + 0.05f, 2.2f - z * 0.14f, z * 0.6f + 0.05f, 1, Surface.Timber, 0.015f);
				}
				int boards = b.Fine ? 7 : 1;
				float w = 1.12f / boards;
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					for (int i = 0; i < boards; i++)
					{
						float x0 = -0.56f + i * w, foot = b.Random.Between(0.04f, 0.09f);
						float top = side == 0 ? 2.05f : side == 2 ? 2.33f : 2.2f + (side == 1 ? 0.14f : -0.14f) * (x0 + w * 0.5f) / 0.6f;
						// The front is a door left ajar: only its frame closes that side.
						if (side == 0 && x0 > -0.42f && x0 + w < 0.42f && b.Fine) { b.Wood(x0 + 0.003f, 1.92f, 0.585f, x0 + w - 0.003f, top, 0.615f, 1, Surface.Board, 0.006f); continue; }
						b.Wood(x0 + 0.003f, foot, 0.585f, x0 + w - 0.003f, top, 0.615f, 1, Surface.Board, 0.006f);
					}
					b.Pop();
				}
				// Half darkness and a seat with a lid behind the door.
				b.Wood(-0.55f, 0.02f, -0.56f, 0.55f, 0.5f, -0.06f, 0);
				b.Use(Swatch.Soot);
				if (b.Fine) b.Round(V(0f, 0.5f, -0.3f), V(0f, 0.506f, -0.3f), 0.14f, 0.14f, 12);
				b.Push(V(-0.42f, 0f, 0.62f), V(0f, b.Fine ? 28f : 0f, 0f));
				if (b.Fine)
				{
					for (int i = 0; i < 4; i++)
					{
						b.Wood(0.01f + i * 0.21f, 0.08f, -0.015f, 0.215f + i * 0.21f, 1.88f, 0.015f, 1, Surface.Paint, 0.006f);
					}
					b.Wood(0.05f, 0.35f, 0.015f, 0.8f, 0.45f, 0.035f, 0, Surface.Paint);
					b.Wood(0.05f, 1.5f, 0.015f, 0.8f, 1.6f, 0.035f, 0, Surface.Paint);
					// The moon cut in every such door.
					b.Use(Swatch.Soot);
					var moon = new List<Vector2>();
					for (int i = 0; i <= 8; i++) moon.Add(new Vector2(0.42f + (float)Math.Sin(i * Math.PI / 8.0) * 0.1f, 1.74f + (float)Math.Cos(i * Math.PI / 8.0) * 0.1f));
					for (int i = 7; i > 0; i--) moon.Add(new Vector2(0.42f + (float)Math.Sin(i * Math.PI / 8.0) * 0.045f, 1.74f + (float)Math.Cos(i * Math.PI / 8.0) * 0.1f));
					b.Extrude(moon, 0.0145f, 0.0165f, 0f, -1, false);
				}
				b.Pop();
				b.Slope(-0.8f, 0.8f, 2.42f, -0.82f, 2.0f, 0.86f, cover);
				b.Use(Surface.StoneTrim);
				b.Worn(-0.45f, -0.1f, 0.62f, 0.45f, 0.08f, 1.0f, 0.03f, 0.03f);
				b.SolidBetween(-0.66f, 0f, -0.66f, 0.66f, 2.3f, 0.66f);
			});

			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(FarmPart.Scarecrow, Facing.Any, $"Scarecrow {i + 1}", b => ScarecrowOf(b, look));
			}
			Covered(list, FarmPart.Skeps, "Skep Bench", (b, cover) =>
			{
				b.Boards(-1.2f, 0.08f, 1.2f, 0.62f, 0.5f, 0.55f, 0.27f);
				for (int k = -1; k <= 1; k++)
				{
					b.Wood(k * 1.1f - 0.05f, -0.2f, 0.06f, k * 1.1f + 0.05f, 1.72f, 0.16f, 1, Surface.Timber);
					b.Wood(k * 1.1f - 0.05f, -0.2f, 0.54f, k * 1.1f + 0.05f, 1.45f, 0.64f, 1, Surface.Timber);
					b.Wood(k * 1.1f - 0.04f, 0.42f, 0.1f, k * 1.1f + 0.04f, 0.5f, 0.6f, 2, Surface.Timber);
				}
				b.Slope(-1.42f, 1.42f, 1.76f, -0.08f, 1.36f, 0.94f, cover);
				b.Boards(-1.15f, 0.04f, 1.15f, 0.07f, 0.55f, 1.6f, 0.03f);
				for (int k = 0; k < 4; k++) Skep(b, V(-0.84f + k * 0.56f + b.Random.Between(-0.03f, 0.03f), 0.55f, 0.36f), b.Random.Between(0.9f, 1.05f));
				b.SolidBetween(-1.2f, 0f, 0f, 1.2f, 1.5f, 0.68f);
			});
			list.Add(FarmPart.Skeps, Facing.Stone, "Bee Boles", b =>
			{
				// A wall with a hole for each skep, out of the wind and the rain.
				b.Use(Surface.Stone);
				b.Box(-1.5f, -0.2f, 0f, 1.5f, 0.55f, 0.55f, 0f, -1, Faces.Bottom);
				b.Box(-1.5f, 0.55f, 0f, 1.5f, 1.5f, 0.12f, 0f, -1, Faces.Bottom);
				for (int k = 0; k < 4; k++) b.Box(-1.5f + k * 0.93f, 0.55f, 0.1f, -1.29f + k * 0.93f, 1.3f, 0.55f, 0f, -1, Faces.Ends);
				b.Use(Surface.StoneTrim);
				b.Worn(-1.56f, 1.28f, -0.05f, 1.56f, 1.42f, 0.62f, 0.03f, 0.03f, 0);
				b.Use(Surface.Stone);
				b.Box(-1.5f, 1.42f, 0.02f, 1.5f, 1.66f, 0.5f, 0f, -1, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				b.Worn(-1.58f, 1.64f, -0.06f, 1.58f, 1.76f, 0.6f, 0.04f, 0.03f, 0);
				for (int k = 0; k < 3; k++) Skep(b, V(-0.925f + k * 0.93f, 0.55f, 0.33f), 1f);
				b.SolidBetween(-1.5f, 0f, 0f, 1.5f, 1.75f, 0.58f);
			});
		}

		/// <summary>A hive of straw rope wound into a dome.</summary>
		private static void Skep(PieceBuilder b, Vector3 foot, float size)
		{
			var side = new List<Vector2>();
			int coils = b.Fine ? 8 : 4;
			for (int i = 0; i < coils; i++)
			{
				double t0 = i / (double)coils, t1 = (i + 1.0) / coils, tm = (t0 + t1) * 0.5;
				float R(double t) => 0.225f * (float)Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(t, 2.6)), 0.55);
				side.Add(new Vector2((R(t0) + 0.002f) * size, (float)t0 * 0.44f * size));
				if (b.Fine) side.Add(new Vector2((R(tm) + 0.018f) * size, (float)tm * 0.44f * size));
			}
			side.Add(new Vector2(0f, 0.44f * size));
			b.Use(Swatch.Straw);
			b.Lathe(foot, side.ToArray(), 14, 0f, 360f, 30f);
			b.Use(Swatch.Soot);
			if (b.Middling) b.Box(foot.x - 0.045f, foot.y, foot.z + 0.15f, foot.x + 0.045f, foot.y + 0.045f, foot.z + 0.235f * size, 0.01f);
		}

		private static void ScarecrowOf(PieceBuilder b, int look)
		{
			b.Pole(V(0f, -0.4f, 0f), V(0f, 1.5f, 0f), 0.04f, 0.035f);
			b.Pole(V(-0.78f, look == 1 ? 1.22f : 1.36f, 0f), V(0.78f, look == 1 ? 1.42f : 1.33f, 0f), 0.028f, 0.024f);
			float tilt = look == 1 ? 0.1f : 0f;
			// A coat or a dress stuffed with straw, open sleeves on the cross pole.
			Swatch coat = look == 0 ? Swatch.Blue : look == 1 ? Swatch.Sack : Swatch.Red;
			b.Use(coat);
			float hem = look == 2 ? 0.55f : 0.72f;
			b.Turned(Vector3.zero, new[] { new Vector2(look == 2 ? 0.40f : 0.25f, hem), new Vector2(look == 2 ? 0.27f : 0.22f, hem + 0.22f), new Vector2(0.17f, 0.98f), new Vector2(0.24f, 1.2f), new Vector2(0.22f, 1.36f), new Vector2(0.09f, 1.46f) }, 12, 0.10f, 0f, 360f, 70f);
			for (int k = -1; k <= 1; k += 2)
			{
				float y = 1.34f + k * tilt;
				b.Tube(new[] { V(k * 0.12f, 1.34f, 0f), V(k * 0.34f, y - 0.01f, 0.01f), V(k * 0.52f, y - 0.05f, 0f), V(k * 0.62f, y - 0.05f, 0f) }, 1f, 9, new[] { 0.11f, 0.095f, 0.09f, 0.115f });
			}
			if (b.Middling)
			{
				b.Use(Swatch.Straw);
				for (int i = 0; i < (b.Fine ? 26 : 8); i++)
				{
					// Straw sticks out of cuffs, collar and hem.
					int where = i % 4;
					float k = where < 2 ? where * 2f - 1f : 0f, a = b.Random.Between(0f, 360f);
					Vector3 at = where < 2 ? V(k * 0.58f, 1.31f + k * tilt, 0f) : where == 2 ? V(0f, 1.44f, 0f) : On(a, 0.2f, hem + 0.05f);
					Vector3 way = where < 2 ? V(k * 0.2f, b.Random.Between(-0.12f, 0.08f), b.Random.Between(-0.09f, 0.09f)) : where == 2 ? On(a, 0.15f, 0.05f) : On(a, 0.06f, -0.18f);
					b.Round(at, at + way, 0.02f, 0.004f, 4, false, false);
				}
				b.Use(look == 0 ? Swatch.Red : Swatch.Cream);
				b.Beam(V(-0.09f, 1.05f, 0.20f), V(0.05f, 1.06f, 0.215f), 0.02f, 0.13f, Up, 0.004f);
				b.Use(Swatch.Rope);
				b.Round(V(0f, 0.97f, 0f), V(0f, 1.0f, 0f), 0.2f, 0.2f, 10, false, false);
			}
			// The head.
			b.Push(V(0f, 1.66f, 0f), V(6f, look * 17f - 12f, look == 1 ? 9f : -4f));
			if (look == 1)
			{
				b.Use(Swatch.Clay);
				for (int i = 0; i < (b.Middling ? 8 : 1); i++)
				{
					Vector3 o = b.Middling ? On(i * 45f, 0.075f) : Vector3.zero;
					b.Ball(o, b.Middling ? V(0.12f, 0.155f, 0.12f) : V(0.19f, 0.16f, 0.19f), 8);
				}
				b.Use(Swatch.Moss);
				b.Round(V(0f, 0.13f, 0f), V(0.03f, 0.25f, 0.01f), 0.03f, 0.018f, 6);
			}
			else
			{
				b.Use(Swatch.Sack);
				b.Ball(Vector3.zero, V(0.155f, 0.19f, 0.16f), 12);
				b.Use(Swatch.Rope);
				b.Round(V(0f, -0.18f, 0f), V(0f, -0.14f, 0f), 0.09f, 0.1f, 8, false, false);
			}
			if (b.Fine)
			{
				float z = look == 1 ? 0.175f : 0.145f;
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.06f, 0.035f, z), V(0.024f, 0.03f, 0.014f), 6);
				for (int i = -3; i <= 3; i++) b.Box(i * 0.022f - 0.004f, -0.085f + i * i * 0.004f, z - 0.02f, i * 0.022f + 0.004f, -0.055f + i * i * 0.004f, z + 0.008f);
			}
			if (look != 1)
			{
				b.Use(look == 0 ? Swatch.Straw : Swatch.Leather);
				b.Push(V(0f, 0.09f, 0f), V(-8f, 0f, 5f));
				b.Turned(Vector3.zero, new[] { new Vector2(0.16f, -0.02f), new Vector2(0.34f, -0.05f), new Vector2(0.345f, -0.035f), new Vector2(0.17f, 0.02f), new Vector2(0.145f, 0.12f), new Vector2(0.08f, look == 0 ? 0.2f : 0.3f), new Vector2(0f, look == 0 ? 0.21f : 0.36f) }, 12, 0.06f, 0f, 360f, 60f);
				b.Use(look == 0 ? Swatch.BookRed : Swatch.Straw);
				if (b.Middling) b.Round(V(0f, 0.025f, 0f), V(0f, 0.06f, 0f), 0.172f, 0.166f, 12, false, false);
				b.Pop();
			}
			b.Pop();
			if (look == 0 && b.Fine)
			{
				// A crow that has seen through it.
				b.Push(V(0.69f, 1.37f, 0f), V(0f, 200f, 0f));
				b.Use(Swatch.Soot);
				b.Tube(new[] { V(0f, 0.05f, -0.22f), V(0f, 0.07f, -0.08f), V(0f, 0.09f, 0.02f), V(0f, 0.15f, 0.06f), V(0f, 0.165f, 0.1f) }, 1f, 7, new[] { 0.014f, 0.045f, 0.055f, 0.032f, 0.026f });
				b.Use(Swatch.Iron);
				b.Round(V(0f, 0.162f, 0.115f), V(0f, 0.15f, 0.165f), 0.014f, 0.003f, 5);
				b.Pop();
			}
			b.SolidBetween(-0.12f, 0f, -0.12f, 0.12f, 1.8f, 0.12f);
		}

		/// <summary>One kerb stone of a ring.</summary>
		internal static void Kerb(PieceBuilder b, int i, int count, float inner, float outer, float y0, float y1)
		{
			float a = 360f * i / count + 0.6f, c = 360f * (i + 1) / count - 0.6f, lift = b.Fine ? b.Random.Between(-0.012f, 0.012f) : 0f, o = outer + (b.Fine ? b.Random.Between(-0.02f, 0.02f) : 0f);
			b.Hexa(new[] { On(a, inner, y0), On(c, inner, y0), On(a, inner, y1 + lift), On(c, inner, y1 + lift), On(a, o, y0), On(c, o, y0), On(a, o, y1 + lift), On(c, o, y1 + lift) }, 0.022f, 0);
		}

		/// <summary>The dark and the water in a well.</summary>
		private static void Mouth(PieceBuilder b, float radius, float y)
		{
			b.Use(Swatch.Water);
			b.Lathe(Vector3.zero, new[] { new Vector2(radius + 0.01f, y), new Vector2(0f, y) }, 14);
		}

		/// <summary>Turns of rope on a roller along x, and its end hanging down.</summary>
		internal static void Winding(PieceBuilder b, Vector3 roller, float radius, float half, Vector3 end)
		{
			b.Use(Swatch.Rope);
			int turns = b.Fine ? 7 : 1;
			for (int i = 0; i < turns; i++)
			{
				float x0 = roller.x - half * 0.5f + half * i / turns, x1 = x0 + half / turns * 0.94f;
				b.Round(V(x0, roller.y, roller.z), V(x1, roller.y, roller.z), radius + 0.018f, radius + 0.018f, 10);
			}
			b.Round(V(roller.x, roller.y, roller.z + radius), end, 0.013f, 0.013f, 5, false, false);
		}
	}
}
