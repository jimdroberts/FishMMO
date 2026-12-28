using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Saws and planks, cranes and blocks, shafts and stamps, stores.</summary>
	internal static partial class WorksParts
	{
		private static void WoodAndStone(List<BuiltinPiece> list)
		{
			list.Add(WorksPart.SawFrame, Facing.Any, "Saw Frame", b =>
			{
				// The log rides on a carriage along x; the saw goes up and down between two posts.
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(-3f, 0.12f, k * 0.42f - 0.07f, 3f, 0.3f, k * 0.42f + 0.07f, 0, Surface.Timber, 0.015f);
					b.Wood(k * 0f - 0.12f, 0f, k * 0.95f - 0.12f, 0.12f, 3f, k * 0.95f + 0.12f, 1, Surface.Timber, 0.02f);
					b.Wood(-0.05f, 0.75f, k * 0.72f - 0.05f, 0.05f, 2.75f, k * 0.72f + 0.05f, 1);
					b.Use(Surface.Timber);
					b.Beam(V(0.9f, 0.05f, k * 0.95f), V(0.08f, 1.6f, k * 0.95f), 0.1f, 0.12f, V(0f, 0f, 1f), 0.015f);
				}
				for (int k = -2; k <= 2; k++) b.Wood(k * 1.35f - 0.09f, 0f, -0.62f, k * 1.35f + 0.09f, 0.14f, 0.62f, 2, Surface.Timber, 0.015f);
				b.Wood(-0.14f, 2.9f, -1.15f, 0.14f, 3.14f, 1.15f, 2, Surface.Timber, 0.02f);
				b.Wood(-0.06f, 2.62f, -0.78f, 0.06f, 2.8f, 0.78f, 2);
				b.Wood(-0.06f, 0.6f, -0.78f, 0.06f, 0.76f, 0.78f, 2);
				b.Use(Swatch.Steel);
				for (int k = -1; k <= 1; k++) b.Box(-0.09f, 0.76f, k * 0.17f - 0.006f, 0.06f, 2.62f, k * 0.17f + 0.006f);
				// The carriage and a log half way through.
				foreach (float x in new[] { -2.3f, 1.55f }) b.Wood(x, 0.3f, -0.5f, x + 0.24f, 0.5f, 0.5f, 2, Surface.Timber, 0.015f);
				b.LogWithEnds(V(-2.6f, 0.82f, 0f), V(-0.02f, 0.82f, 0f), 0.36f, 0.35f, 12);
				foreach (float z in new[] { -0.265f, -0.09f, 0.085f, 0.26f })
				{
					float h = (float)Math.Sqrt(0.35f * 0.35f - z * z);
					b.Use(Surface.Furniture);
					b.Box(0f, 0.82f - h, z - 0.075f, 2.1f, 0.82f + h, z + 0.075f, 0.01f, 0);
				}
				b.Use(Swatch.Bread);
				b.Boulder(V(0.1f, 0.02f, 0f), V(0.6f, 0.2f, 0.35f), 0.3f, 4, 0f);
				b.SolidBetween(-2.7f, 0f, -0.6f, 2.2f, 1.2f, 0.6f);
				b.SolidBetween(-0.15f, 0f, -1.1f, 0.15f, 3.1f, 1.1f);
				b.SolidBetween(0.1f, 0f, -1.03f, 0.75f, 1.05f, 1.03f);
			});
			list.Add(WorksPart.SawPit, Facing.Any, "Saw Pit", b =>
			{
				const float x = 2f, z = 0.6f, deep = 1.7f;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Board);
					if (k > 0) b.Quad(V(-x, -deep, z), V(-x, 0.02f, z), V(x, 0.02f, z), V(x, -deep, z));
					else b.Quad(V(x, -deep, -z), V(x, 0.02f, -z), V(-x, 0.02f, -z), V(-x, -deep, -z));
					if (k > 0) b.Quad(V(x, -deep, z), V(x, 0.02f, z), V(x, 0.02f, -z), V(x, -deep, -z));
					else b.Quad(V(-x, -deep, -z), V(-x, 0.02f, -z), V(-x, 0.02f, z), V(-x, -deep, z));
					b.Wood(-x - 0.2f, -0.05f, k > 0 ? z : -z - 0.22f, x + 0.2f, 0.14f, k > 0 ? z + 0.22f : -z, 0, Surface.Timber, 0.02f);
					b.Wood(k > 0 ? x : -x - 0.22f, -0.06f, -z - 0.2f, k > 0 ? x + 0.22f : -x, 0.12f, z + 0.2f, 2, Surface.Timber, 0.02f);
				}
				b.Use(Swatch.Bread);
				b.Drift(-x, -z, x, z, -deep + 0.02f, 0.16f, 5);
				foreach (float at in new[] { -1.45f, 1.45f }) b.LogWithEnds(V(at, 0.22f, -1.15f), V(at, 0.22f, 1.15f), 0.11f, 0.105f, 8);
				b.LogWithEnds(V(-2.5f, 0.62f, 0f), V(2.4f, 0.62f, 0.02f), 0.31f, 0.28f, 12);
				b.Use(Swatch.Iron);
				if (b.Middling) foreach (float at in new[] { -1.45f, 1.45f }) b.Tube(new[] { V(at, 0.3f, 0.42f), V(at, 0.62f, 0.44f), V(at, 0.72f, 0.24f) }, 0.014f, 4);
				// The two-handed saw stands in the cut.
				b.Push(V(0.35f, 0.55f, 0f), V(0f, 0f, 9f));
				b.Use(Swatch.Steel);
				b.Extrude(new[] { new Vector2(-0.05f, -1.05f), new Vector2(0.05f, -1.05f), new Vector2(0.11f, 1f), new Vector2(-0.09f, 1f) }, -0.006f, 0.006f);
				b.Use(Surface.Furniture);
				if (b.Middling) b.Round(V(0f, 1.08f, -0.24f), V(0f, 1.08f, 0.24f), 0.022f, 0.022f, 6);
				if (b.Middling) b.Round(V(0f, -1.12f, -0.2f), V(0f, -1.12f, 0.2f), 0.022f, 0.022f, 6);
				b.Wood(-0.03f, 0.96f, -0.03f, 0.03f, 1.1f, 0.03f, 1);
				b.Pop();
				b.SolidBetween(-2.4f, 0f, -0.75f, 2.4f, 0.93f, 0.75f);
			});
			list.Add(WorksPart.SawHorse, Facing.Any, "Saw Horse", b =>
			{
				foreach (float x in new[] { -0.4f, 0.4f })
				{
					b.Use(Surface.Timber);
					b.Beam(V(x, 0f, -0.36f), V(x + 0.02f, 0.98f, 0.24f), 0.07f, 0.07f, V(1f, 0f, 0f), 0.012f);
					b.Beam(V(x + 0.07f, 0f, 0.36f), V(x + 0.09f, 0.98f, -0.24f), 0.07f, 0.07f, V(1f, 0f, 0f), 0.012f);
				}
				b.Beam(V(-0.55f, 0.36f, 0.14f), V(0.6f, 0.36f, 0.14f), 0.05f, 0.07f, Up, 0.01f);
				b.LogWithEnds(V(-0.95f, 0.76f, 0f), V(0.85f, 0.76f, 0f), 0.12f, 0.11f, 9);
				b.Use(Swatch.Steel);
				b.Push(V(0.1f, 0.82f, 0f), V(0f, 90f, 14f));
				b.Extrude(new[] { new Vector2(-0.5f, 0f), new Vector2(0.4f, 0f), new Vector2(0.4f, 0.09f), new Vector2(-0.45f, 0.05f) }, -0.003f, 0.003f);
				b.Use(Surface.Furniture);
				if (b.Middling) b.Tube(new[] { V(-0.46f, 0.03f, 0f), V(-0.44f, 0.36f, 0f) }, 0.014f, 5);
				if (b.Middling) b.Tube(new[] { V(0.38f, 0.06f, 0f), V(0.38f, 0.36f, 0f) }, 0.014f, 5);
				b.Round(V(-0.46f, 0.2f, 0f), V(0.4f, 0.2f, 0f), 0.011f, 0.011f, 5);
				b.Pop();
				b.Use(Swatch.Bread);
				if (b.Middling) b.Boulder(V(0.1f, 0f, 0f), V(0.4f, 0.05f, 0.3f), 0.4f, 3, 0f);
				b.SolidBetween(-0.55f, 0f, -0.32f, 0.6f, 0.9f, 0.32f);
				b.SolidBetween(0f, 0.8f, -0.5f, 0.2f, 1.2f, 0.5f);
				b.SolidBetween(-0.95f, 0.6f, -0.13f, 0.85f, 0.9f, 0.13f);
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(WorksPart.PlankStack, Facing.Any, $"Plank Stack {i + 1}", b =>
				{
					// Laid with laths between the layers so the air dries them.
					int layers = b.Middling ? 6 + look * 2 : 3;
					float each = (0.72f + look * 0.24f) / layers;
					foreach (float x in new[] { -1.3f, 0f, 1.3f }) b.Wood(x - 0.07f, 0f, -0.52f, x + 0.07f, 0.14f, 0.52f, 2, Surface.Timber, 0.015f);
					for (int r = 0; r < layers; r++)
					{
						float y = 0.14f + r * each;
						int boards = b.Fine ? 4 : 1;
						for (int k = 0; k < boards; k++)
						{
							float w = 1f / boards, off = b.Fine ? b.Random.Between(-0.12f, 0.12f) : 0f;
							if (r == layers - 1 && k == boards - 1 && b.Fine) continue;
							b.Wood(-1.75f + off, y, -0.5f + k * w + 0.008f, 1.75f + off, y + each * 0.62f, -0.5f + (k + 1f) * w - 0.008f, 0, k % 2 == 0 ? Surface.Furniture : Surface.Board, b.Fine ? 0.006f : 0f);
						}
						if (b.Fine && r < layers - 1) foreach (float x in new[] { -1.3f, 0f, 1.3f }) b.Box(x - 0.02f, y + each * 0.62f, -0.5f, x + 0.02f, y + each, 0.5f);
					}
					b.SolidBetween(-1.78f, 0f, -0.5f, 1.78f, 0.14f + layers * each, 0.5f);
				});
			}
			list.Add(WorksPart.Crane, Facing.Any, "Tread Wheel Crane", b =>
			{
				// A post on crossed sleepers, a jib with a wheel at its end, and the drum someone walks in.
				for (int k = 0; k < 2; k++)
				{
					b.Push(Vector3.zero, V(0f, k * 90f, 0f));
					b.Wood(-1.5f, k * 0.02f, -0.14f, 1.5f, 0.26f + k * 0.02f, 0.14f, 0, Surface.Timber, 0.025f);
					b.Pop();
				}
				b.Wood(-0.17f, 0.2f, -0.17f, 0.17f, 4.4f, 0.17f, 1, Surface.Timber, 0.025f);
				for (int k = 0; k < 4; k++)
				{
					b.Push(Vector3.zero, V(0f, k * 90f, 0f));
					b.Beam(V(0f, 0.25f, 1.3f), V(0f, 1.75f, 0.15f), 0.13f, 0.14f, V(1f, 0f, 0f), 0.02f);
					b.Pop();
				}
				b.Beam(V(0f, 3.85f, -1.5f), V(0f, 5.0f, 3.4f), 0.2f, 0.24f, Up, 0.025f);
				b.Beam(V(0f, 2.5f, 0.15f), V(0f, 4.5f, 1.85f), 0.14f, 0.16f, V(1f, 0f, 0f), 0.02f);
				b.Push(V(0f, 5.02f, 3.42f), V(0f, 0f, 90f));
				b.Use(Swatch.Iron);
				if (b.Middling) b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.04f), new Vector2(0.2f, -0.04f), new Vector2(0.15f, 0f), new Vector2(0.2f, 0.04f), new Vector2(0f, 0.04f) }, 12);
				b.Pop();
				// The tread wheel behind it.
				b.Push(V(0f, 2.1f, -1.35f));
				const float r = 1.35f;
				int steps = b.Fine ? 18 : b.Middling ? 10 : 8;
				for (int s = -1; s <= 1; s += 2)
				{
					b.Push(V(s * 0.42f, 0f, 0f), V(0f, 0f, 90f));
					b.Use(Surface.Timber);
					b.Lathe(Vector3.zero, new[] { new Vector2(r - 0.13f, -0.03f), new Vector2(r, -0.03f), new Vector2(r, 0.03f), new Vector2(r - 0.13f, 0.03f), new Vector2(r - 0.13f, -0.03f) }, steps);
					b.Pop();
					for (int k = 0; k < 3; k++)
					{
						double a = Math.PI * k / 3.0;
						Vector3 o = V(0f, (float)Math.Cos(a), (float)Math.Sin(a)) * (r - 0.05f);
						b.Beam(V(s * 0.42f, 0f, 0f) - o, V(s * 0.42f, 0f, 0f) + o, 0.05f, 0.09f, V(1f, 0f, 0f), 0.008f);
					}
				}
				b.Use(Surface.Furniture);
				for (int k = 0; k < steps; k++)
				{
					double a = Math.PI * 2.0 * k / steps;
					Vector3 o = V(0f, (float)Math.Cos(a), (float)Math.Sin(a));
					b.Beam(o * (r - 0.05f) + V(-0.42f, 0f, 0f), o * (r - 0.05f) + V(0.42f, 0f, 0f), 0.03f, 0.3f, o, 0f);
				}
				b.Use(Surface.Timber);
				b.Round(V(-0.75f, 0f, 0f), V(0.75f, 0f, 0f), 0.12f, 0.12f, 9);
				b.Pop();
				for (int s = -1; s <= 1; s += 2)
				{
					b.Beam(V(s * 0.68f, 0f, -0.75f), V(s * 0.66f, 2.2f, -1.35f), 0.12f, 0.13f, V(1f, 0f, 0f), 0.02f);
					b.Beam(V(s * 0.68f, 0f, -2.15f), V(s * 0.66f, 2.2f, -1.35f), 0.12f, 0.13f, V(1f, 0f, 0f), 0.02f);
				}
				b.Use(Swatch.Rope);
				b.Round(V(0f, 2.2f, -1.25f), V(0f, 4.15f, -0.4f), 0.025f, 0.025f, 5, false, false);
				b.Round(V(0f, 4.15f, -0.4f), V(0f, 5.2f, 3.3f), 0.025f, 0.025f, 5, false, false);
				b.Round(V(0f, 5.02f, 3.6f), V(0f, 1.95f, 3.6f), 0.025f, 0.025f, 5, false, false);
				b.Use(Swatch.Iron);
				b.Tube(Ellipse(V(0f, 1.83f, 3.6f), 0.08f, 0.13f, 8), 0.02f, 5, null, false);
				// A block hangs in slings.
				b.Use(Swatch.Rope);
				for (int s = -1; s <= 1; s += 2) b.Round(V(0f, 1.75f, 3.6f), V(s * 0.42f, 1.15f, 3.6f), 0.02f, 0.02f, 4, false, false);
				b.Use(Surface.StoneTrim);
				b.Worn(-0.5f, 0.62f, 3.3f, 0.5f, 1.17f, 3.9f, 0.03f, 0.03f);
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 4.4f, 0.3f);
				b.SolidBetween(-0.8f, 0f, -2.7f, 0.8f, 3.4f, -0.3f);
				b.SolidBetween(-0.5f, 0.62f, 3.3f, 0.5f, 1.17f, 3.9f);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(WorksPart.StoneBlocks, Facing.Any, $"Stone Blocks {i + 1}", b =>
				{
					b.Use(Surface.StoneTrim);
					void Block(float x, float y, float z, float w, float h, float d, float turn)
					{
						b.Push(V(x, y, z), V(0f, turn, 0f));
						b.Worn(-w * 0.5f, 0f, -d * 0.5f, w * 0.5f, h, d * 0.5f, 0.025f, 0.03f);
						b.Pop();
						b.Solid(V(x, y + h * 0.5f, z), V(w, h, d), 0f, turn);
					}
					if (look == 0)
					{
						Block(-0.55f, 0f, 0f, 0.95f, 0.55f, 0.7f, 3f);
						Block(0.5f, 0f, 0.05f, 0.95f, 0.55f, 0.7f, -5f);
						Block(-0.05f, 0.55f, 0f, 1.0f, 0.5f, 0.65f, 8f);
					}
					else if (look == 1)
					{
						Block(0f, 0f, 0f, 1.7f, 0.65f, 0.8f, -4f);
						Block(1.25f, 0f, 0.55f, 0.6f, 0.45f, 0.5f, 33f);
					}
					else
					{
						for (int k = 0; k < 3; k++) Block(-0.75f + k * 0.75f, 0f, 0f, 0.7f, 0.42f, 0.95f, b.Random.Between(-3f, 3f));
						for (int k = 0; k < 2; k++) Block(-0.38f + k * 0.75f, 0.42f, 0f, 0.7f, 0.42f, 0.9f, b.Random.Between(-4f, 4f));
						Block(-0.02f, 0.84f, 0.05f, 0.7f, 0.4f, 0.85f, 14f);
					}
				});
			}
			list.Add(WorksPart.Banker, Facing.Any, "Mason's Banker", b =>
			{
				b.LogWithEnds(V(-0.3f, 0f, 0f), V(-0.3f, 0.62f, 0f), 0.2f, 0.19f, 9);
				b.LogWithEnds(V(0.35f, 0f, 0.02f), V(0.35f, 0.62f, 0.02f), 0.2f, 0.19f, 9);
				b.Wood(-0.62f, 0.62f, -0.38f, 0.65f, 0.72f, 0.38f, 0, Surface.Timber, 0.02f);
				// A capital coming out of the block: leaves cut on one half, the other still square.
				b.Use(Surface.Carved);
				b.Box(-0.3f, 0.72f, -0.28f, 0.3f, 0.8f, 0.28f, 0.015f);
				b.Lathe(V(0f, 0.8f, 0f), new[] { new Vector2(0.2f, 0f), new Vector2(0.19f, 0.12f), new Vector2(0.24f, 0.3f), new Vector2(0.31f, 0.36f), new Vector2(0f, 0.36f) }, 14);
				b.Worn(-0.3f, 0.8f, -0.28f, 0.02f, 1.16f, 0.28f, 0.02f, 0.02f);
				b.Box(-0.33f, 1.16f, -0.31f, 0.33f, 1.25f, 0.31f, 0.02f);
				if (b.Fine) for (int k = 0; k < 4; k++)
				{
					Vector3 o = On(20f + k * 45f, 1f);
					b.Tube(new[] { o * 0.19f + V(0f, 0.84f, 0f), o * 0.225f + V(0f, 0.98f, 0f), o * 0.3f + V(0f, 1.1f, 0f), o * 0.35f + V(0f, 1.06f, 0f) }, 1f, 5, new[] { 0.05f, 0.055f, 0.04f, 0.02f });
				}
				b.Use(Surface.Furniture);
				b.Round(V(0.45f, 0.78f, 0.28f), V(0.62f, 0.76f, 0.1f), 0.014f, 0.012f, 5);
				b.Round(V(0.4f, 0.8f, 0.3f), V(0.46f, 0.78f, 0.2f), 0.045f, 0.04f, 8);
				for (int k = 0; k < (b.Fine ? 16 : 4); k++)
				{
					b.Use(Surface.StoneTrim);
					b.Boulder(On(b.Random.Between(0f, 360f), b.Random.Between(0.45f, 1f), 0.02f), V(0.06f, 0.035f, 0.05f), 0.6f, 2);
				}
				b.SolidBetween(-0.62f, 0f, -0.38f, 0.65f, 1.25f, 0.38f);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				var face = list.Add(WorksPart.RockFace, Facing.Any, $"Rock Face {i + 1}", b =>
				{
					// Worked back in benches along the bed of the stone: ends meet the next one's exactly.
					int columns = b.Fine ? 6 : b.Middling ? 4 : 2;
					float[] ys = { -0.4f, 0.02f, 0.55f, 1.06f, 1.1f, 1.7f, 2.3f, 2.72f, 3.2f, 3.2f, 2.5f, 1.3f, -0.4f };
					float[] zs = { 0.98f, 0.92f, 0.86f, 0.8f, 0.42f, 0.36f, 0.3f, 0.26f, 0.12f, -1.1f, -1.75f, -2.2f, -2.5f };
					var net = new Vector3[columns + 1, ys.Length];
					for (int c = 0; c <= columns; c++)
					{
						bool edge = c == 0 || c == columns;
						float push = edge ? 0f : b.Random.Between(-0.14f, 0.16f);
						for (int k = 0; k < ys.Length; k++) net[c, k] = V(-1f + 2f * c / columns + (edge ? 0f : b.Random.Between(-0.1f, 0.1f)), ys[k] + (edge || k == 0 || k > 7 ? 0f : b.Random.Between(-0.06f, 0.06f)), zs[k] + (k > 8 ? 0f : push + (edge ? 0f : b.Random.Between(-0.05f, 0.05f))));
					}
					b.Use(Surface.Rock);
					b.Net(net, 16f);
					// The ends are closed: the last of a row shows its side.
					for (int k = 0; k < ys.Length; k++)
					{
						int next = (k + 1) % ys.Length;
						b.Triangle(V(-1f, 1f, -0.9f), net[0, k], net[0, next]);
						b.Triangle(V(1f, 1f, -0.9f), net[columns, next], net[columns, k]);
					}
					b.SolidBetween(-1f, 0f, -2.2f, 1f, 1.08f, 0.85f);
					b.SolidBetween(-1f, 1.08f, -1.9f, 1f, 2.3f, 0.3f);
					b.SolidBetween(-1f, 2.3f, -1.3f, 1f, 3.2f, 0.3f);
					if (!b.Middling) return;
					for (int k = 0; k < 3 + look; k++) b.Stone(V(b.Random.Between(-0.8f, 0.8f), k == 0 ? 1.12f : 0f, k == 0 ? 0.62f : b.Random.Between(0.95f, 1.35f)), b.Random.Between(0.1f, 0.22f));
					if (!b.Fine) return;
					// Rows of wedge holes where the next block will come away.
					b.Use(Swatch.Soot);
					for (int k = 0; k < 8; k++) b.Box(-0.6f + k * 0.15f, 3.196f, -0.32f, -0.55f + k * 0.15f, 3.205f, -0.27f);
				});
				face.Joins = true;
			}
			list.Add(WorksPart.SpoilHeap, Facing.Any, "Spoil Heap", b =>
			{
				b.Use(Surface.Earth);
				b.Boulder(V(0f, 0f, 0f), V(1.5f, 0.75f, 1.2f), 0.35f, b.Fine ? 6 : 3, -0.05f);
				b.Use(Surface.Rock);
				for (int k = 0; k < (b.Fine ? 26 : b.Middling ? 9 : 0); k++)
				{
					float a = b.Random.Between(0f, 360f), r = (float)Math.Sqrt(b.Random.Value());
					b.Boulder(On(a, 1f, 0f) * (r * 1.45f) + V(0f, 0.74f * (float)Math.Sqrt(Math.Max(0f, 1f - r * r)), 0f), V(1f, 0.8f, 1f) * b.Random.Between(0.07f, 0.2f), 0.6f, 2);
				}
				b.Solid(V(0f, 0.36f, 0f), V(2.75f, 0.72f, 1.3f));
				b.Solid(V(0f, 0.36f, 0f), V(1.8f, 0.72f, 2.1f));
			});
		}

		// ── Under the ground ──

		private static void Under(List<BuiltinPiece> list)
		{
			list.Add(WorksPart.MineMouth, Facing.Any, "Mine Mouth", b =>
			{
				const float half = 1.1f, high = 2.5f, deep = -3.7f;
				// The hillside: rock over and beside the way in, turf on top.
				int across = b.Fine ? 16 : 9, along = b.Fine ? 9 : 5, seed = b.Random.Range(9999);
				var hill = new Vector3[across + 1, along + 1];
				for (int i = 0; i <= across; i++) for (int j = 0; j <= along; j++)
				{
					double a = Math.PI * i / across;
					float t = j / (float)along, shrink = (float)Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow(t, 3.0)));
					float x = -(float)Math.Cos(a) * 3.6f * (0.4f + 0.6f * shrink), y = (float)Math.Pow(Math.Sin(a), 0.7) * 3.9f * shrink;
					float off = 1f + (Noise(V(x * 0.7f, y * 0.7f, t * 5f), seed) - 0.5f) * 0.3f;
					hill[i, j] = V(x * off, y * off - 0.08f, 0.1f - t * 5.6f);
				}
				b.Use(Surface.Rock);
				b.Net(hill, 30f);
				// The face round the mouth.
				b.Brow(hill, half, high, 0.05f);
				b.Use(Surface.Rock);
				b.Quad(V(half, 0f, 0.05f), V(half, high, 0.05f), V(half, high, deep), V(half, 0f, deep));
				b.Quad(V(-half, 0f, deep), V(-half, high, deep), V(-half, high, 0.05f), V(-half, 0f, 0.05f));
				b.Quad(V(-half, high, 0.05f), V(-half, high, deep), V(half, high, deep), V(half, high, 0.05f));
				b.Use(Swatch.Soot);
				b.Quad(V(half, 0f, deep), V(half, high, deep), V(-half, high, deep), V(-half, 0f, deep));
				b.Use(Surface.Earth);
				b.Quad(V(-half, 0.02f, deep), V(-half, 0.02f, 1.2f), V(half, 0.02f, 1.2f), V(half, 0.02f, deep));
				for (int k = 0; k < (b.Middling ? 4 : 2); k++)
				{
					float z = 0.12f - k * 1.35f;
					for (int s = -1; s <= 1; s += 2) b.Pole(V(s * (half - 0.02f), -0.1f, z), V(s * (half - 0.16f), high - 0.12f, z), 0.13f, 0.11f, 0.3f);
					b.Pole(V(-half - 0.3f, high - 0.05f, z), V(half + 0.3f, high - 0.05f, z), 0.14f, 0.13f, 0.3f);
					if (b.Fine && k > 0) for (int p = 0; p < 6; p++) b.Wood(-half + 0.05f + p * 0.36f, high + 0.06f, z - 0.05f, -half + 0.3f + p * 0.36f, high + 0.09f, z + 1.3f, 2, Surface.Board, 0f);
				}
				b.Use(Surface.Moss);
				for (int k = 0; k < (b.Fine ? 12 : 5); k++)
				{
					int i = b.Random.Between(across / 4, across * 3 / 4), j = b.Random.Between(0, along / 2);
					b.Boulder(hill[i, j] + V(0f, 0.02f, -0.1f), V(b.Random.Between(0.35f, 0.7f), 0.12f, b.Random.Between(0.3f, 0.55f)), 0.4f, 3);
				}
				for (int k = 0; k < (b.Middling ? 7 : 0); k++) b.Stone(V((k % 2 == 0 ? 1f : -1f) * b.Random.Between(1.5f, 3.3f), 0f, b.Random.Between(0.1f, 0.6f)), b.Random.Between(0.15f, 0.34f));
				b.SolidBetween(-3.4f, 0f, deep - 0.4f, -half, 2.6f, 0.05f);
				b.SolidBetween(half, 0f, deep - 0.4f, 3.4f, 2.6f, 0.05f);
				b.SolidBetween(-3.2f, 0f, -5.3f, 3.2f, 2.6f, deep);
				b.SolidBetween(-2.6f, high, deep, 2.6f, 3.4f, 0.05f);
			});
			list.Add(WorksPart.OreTub, Facing.Any, "Ore Tub", b =>
			{
				for (int x = -1; x <= 1; x += 2)
				{
					foreach (float z in new[] { -0.34f, 0.34f }) b.DiscWheel(V(x * 0.36f, 0.2f, z), 0.17f, 0.07f, Surface.Timber);
				}
				foreach (float z in new[] { -0.34f, 0.34f }) { b.Use(Swatch.Iron); b.Round(V(-0.4f, 0.2f, z), V(0.4f, 0.2f, z), 0.025f, 0.025f, 6); }
				b.Wood(-0.4f, 0.32f, -0.62f, 0.4f, 0.42f, 0.62f, 2, Surface.Timber, 0.015f);
				b.Use(Surface.Furniture);
				b.Hexa(new[] { V(-0.38f, 0.42f, -0.55f), V(0.38f, 0.42f, -0.55f), V(-0.48f, 0.95f, -0.62f), V(0.48f, 0.95f, -0.62f), V(-0.38f, 0.42f, 0.55f), V(0.38f, 0.42f, 0.55f), V(-0.48f, 0.95f, 0.62f), V(0.48f, 0.95f, 0.62f) }, 0.015f, 2);
				b.Use(Swatch.Iron);
				foreach (float y in new[] { 0.5f, 0.82f })
				{
					float w = 0.39f + (y - 0.42f) * 0.19f, d = 0.56f + (y - 0.42f) * 0.13f;
					b.Box(-w - 0.01f, y, -d - 0.01f, w + 0.01f, y + 0.055f, d + 0.01f, 0.004f, -1, Faces.Ends);
				}
				b.Heaped(V(0f, 0.92f, 0f), 0.42f, 0.24f, Swatch.Soot, 0.1f, Swatch.Clay);
				b.SolidBetween(-0.48f, 0f, -0.62f, 0.48f, 1.1f, 0.62f);
			});
			list.Add(WorksPart.Rails, Facing.Any, "Mine Rails", b =>
			{
				for (int k = 0; k < (b.Middling ? 3 : 0); k++) b.Wood(-0.55f + b.Random.Between(-0.05f, 0.05f), -0.03f, -0.8f + k * 0.68f, 0.55f, 0.05f, -0.64f + k * 0.68f, 0, Surface.Timber, 0.015f);
				for (int s = -1; s <= 1; s += 2) b.Wood(s * 0.36f - 0.045f, 0.04f, -1f, s * 0.36f + 0.045f, 0.12f, 1f, 2, Surface.Timber, 0f);
			});
			list.Add(WorksPart.StampMill, Facing.Any, "Stamp Mill", b =>
			{
				const int stamps = 5;
				b.Wood(-1.6f, 0f, -0.45f, 1.6f, 0.25f, 0.45f, 0, Surface.Timber, 0.03f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(k * 1.4f - 0.13f, 0.2f, -0.13f, k * 1.4f + 0.13f, 3.1f, 0.13f, 1, Surface.Timber, 0.02f);
					b.Use(Surface.Timber);
					b.Beam(V(k * 1.4f, 0.25f, -1f), V(k * 1.4f, 2f, -0.1f), 0.12f, 0.14f, V(1f, 0f, 0f), 0.02f);
				}
				foreach (float y in new[] { 1.35f, 2.7f }) foreach (float z in new[] { -0.15f, 0.15f }) b.Wood(-1.45f, y, z - 0.04f, 1.45f, y + 0.18f, z + 0.04f, 0, Surface.Timber, 0.012f);
				for (int k = 0; k < stamps; k++)
				{
					float x = -1f + k * 0.5f, lift = new[] { 0f, 0.34f, 0.12f, 0.42f, 0.2f }[k];
					b.Wood(x - 0.09f, 0.75f + lift, -0.09f, x + 0.09f, 3.05f + lift, 0.09f, 1, Surface.Furniture, 0.012f);
					b.Use(Swatch.Iron);
					b.Box(x - 0.12f, 0.45f + lift, -0.12f, x + 0.12f, 0.8f + lift, 0.12f, 0.02f);
					b.Wood(x - 0.04f, 1.95f + lift, -0.42f, x + 0.04f, 2.05f + lift, 0f, 2);
				}
				b.Wood(-1.25f, 0.25f, -0.32f, 1.25f, 0.5f, -0.2f, 0, Surface.Timber);
				b.Wood(-1.25f, 0.25f, 0.2f, 1.25f, 0.5f, 0.32f, 0, Surface.Timber);
				b.Use(Swatch.Clay);
				b.Boulder(V(0f, 0.25f, 0f), V(1.15f, 0.18f, 0.2f), 0.5f, 4, 0.25f);
				// The shaft with its cams.
				b.Use(Surface.Timber);
				b.Round(V(-1.85f, 1.85f, -0.62f), V(1.85f, 1.85f, -0.62f), 0.17f, 0.17f, 10);
				for (int k = 0; k < stamps; k++) for (int s = 0; s < 2; s++)
				{
					b.Push(V(-1f + k * 0.5f, 1.85f, -0.62f), V(k * 47f + s * 180f, 0f, 0f));
					b.Wood(-0.05f, 0f, -0.06f, 0.05f, 0.36f, 0.06f, 1);
					b.Pop();
				}
				b.SolidBetween(-1.6f, 0f, -0.85f, 1.6f, 3f, 0.45f);
			});
			list.Add(WorksPart.Windlass, Facing.Any, "Windlass", b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Pole(V(k * 0.85f, -0.3f, -0.4f), V(k * 0.85f, 1.2f, 0.06f), 0.05f, 0.042f, 0.2f);
					b.Pole(V(k * 0.85f, -0.3f, 0.4f), V(k * 0.85f, 1.2f, -0.06f), 0.05f, 0.042f, 0.2f);
				}
				b.Use(Surface.Furniture);
				b.Round(V(-1.05f, 1.08f, 0f), V(1.05f, 1.08f, 0f), 0.1f, 0.1f, 10);
				FarmParts.Winding(b, V(0f, 1.08f, 0f), 0.115f, 0.32f, V(0f, 0.1f, 0.1f));
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(k * 1.03f, 1.08f, 0f), V(k * 40f, 0f, 0f));
					b.Round(V(0f, -0.42f, 0f), V(0f, 0.42f, 0f), 0.022f, 0.02f, 6);
					b.Round(V(0f, 0f, -0.42f), V(0f, 0f, 0.42f), 0.022f, 0.02f, 6);
					b.Pop();
				}
				b.SolidBetween(-1.05f, 0f, -0.35f, 1.05f, 1.3f, 0.35f);
			});
			list.Add(WorksPart.ShaftMouth, Facing.Any, "Shaft Mouth", b =>
			{
				b.Use(Surface.Earth);
				b.Turned(Vector3.zero, new[] { new Vector2(1.95f, -0.05f), new Vector2(1.55f, 0.32f), new Vector2(1.05f, 0.5f), new Vector2(0.72f, 0.42f) }, b.Fine ? 20 : 12, 0.1f);
				b.Use(Surface.Stone);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.66f, 0.5f), new Vector2(0.6f, 0.12f) }, 16);
				b.Use(Swatch.Soot);
				b.Lathe(V(0f, 0.12f, 0f), new[] { new Vector2(0.62f, 0f), new Vector2(0f, 0.01f) }, 12);
				b.Use(Surface.StoneTrim);
				int kerb = b.Fine ? 11 : 6;
				for (int k = 0; k < kerb; k++) FarmParts.Kerb(b, k, kerb, 0.6f, 0.95f, 0.36f, 0.56f);
				for (int k = 0; k < (b.Fine ? 9 : 3); k++) b.Stone(On(b.Random.Between(0f, 360f), b.Random.Between(1.2f, 1.9f), 0.12f), b.Random.Between(0.08f, 0.17f));
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 0.25f, 0f), V(2.6f, 0.5f, 1.1f), 0f, k * 45f);
			});
			list.Add(WorksPart.Gallery, Facing.Any, "Water Gallery", b =>
			{
				const float half = 1.15f, spring = 1.55f, rise = 0.95f, front = 0.4f, back = -3.9f, canal = 0.42f, bed = -0.45f;
				b.Use(Surface.Stone);
				b.Vault(half, spring, rise, back, front - 0.3f, 0, false, 12);
				b.Quad(V(half, 0f, front - 0.3f), V(half, spring, front - 0.3f), V(half, spring, back), V(half, 0f, back));
				b.Quad(V(-half, 0f, back), V(-half, spring, back), V(-half, spring, front - 0.3f), V(-half, 0f, front - 0.3f));
				b.Use(Swatch.Soot);
				b.VaultEnd(half, bed, spring, rise, back);
				for (int s = -1; s <= 1; s += 2)
				{
					b.Use(Surface.Flagstone);
					float x0 = s > 0 ? canal : -half, x1 = s > 0 ? half : -canal;
					b.Box(x0, bed, back, x1, 0.02f, front + 1.6f, 0f, 2, Faces.Bottom);
					b.SolidBetween(x0, bed, back, x1, 0.02f, front + 1.6f);
				}
				b.Use(Swatch.Water);
				b.Quad(V(-canal, -0.2f, back), V(-canal, -0.2f, front + 1.6f), V(canal, -0.2f, front + 1.6f), V(canal, -0.2f, back));
				b.Push(V(0f, 0f, front - 0.1f));
				b.Use(Surface.Stone);
				b.ArchedWall(-2.4f, 2.4f, 3.1f, half, spring, rise, -0.25f, 0.2f, false, 14, true);
				b.Use(Surface.StoneTrim);
				b.ArchStones(half, spring, rise, 0.32f, -0.2f, 0.27f, 11);
				b.Worn(-2.5f, 3.08f, -0.33f, 2.5f, 3.24f, 0.3f, 0.03f, 0.03f, 0);
				b.Opening(-half, 0f, half, spring + rise);
				b.Pop();
				// The hill over it.
				int across = b.Fine ? 14 : 8, along = b.Fine ? 10 : 5, seed = b.Random.Range(9999);
				var hill = new Vector3[across + 1, along + 1];
				for (int i = 0; i <= across; i++) for (int j = 0; j <= along; j++)
				{
					double a = Math.PI * i / across;
					float t = j / (float)along, shrink = (float)Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow(t, 3.2)));
					float x = -(float)Math.Cos(a) * 3.5f * (0.4f + 0.6f * shrink), y = (float)Math.Pow(Math.Sin(a), 0.8) * 3.4f * shrink;
					float off = 1f + (Noise(V(x * 0.8f, y * 0.8f, t * 4f), seed) - 0.5f) * 0.2f * Math.Min(1f, t * 5f);
					hill[i, j] = V(x * off, y * off - 0.06f, front - 0.3f - t * 5.6f);
				}
				b.Use(Surface.Earth);
				b.Net(hill, 80f);
				b.Brow(hill, 2.3f, 3f, front - 0.3f);
				for (int s = -1; s <= 1; s += 2)
				{
					b.SolidBetween(s > 0 ? half : -3f, 0f, back, s > 0 ? 3f : -half, 2.3f, front + 0.1f);
				}
				b.SolidBetween(-2.6f, bed, back - 0.8f, 2.6f, 2.6f, back);
				b.SolidBetween(-2.2f, 2.5f, back, 2.2f, 3.2f, front + 0.1f);
			});
			list.Add(WorksPart.HorseGin, Facing.Any, "Horse Gin", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Worn(-0.35f, -0.2f, -0.35f, 0.35f, 0.18f, 0.35f, 0.03f, 0.03f);
				b.Use(Surface.Timber);
				b.Round(V(0f, 0.15f, 0f), V(0f, 3.05f, 0f), 0.17f, 0.15f, 10);
				// The drum above, wound with rope, and the long arm below it.
				b.Lathe(V(0f, 2.05f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.85f, 0f), new Vector2(0.85f, 0.07f), new Vector2(0.7f, 0.07f), new Vector2(0.7f, 0.6f), new Vector2(0.85f, 0.6f), new Vector2(0.85f, 0.67f), new Vector2(0f, 0.67f) }, 16);
				b.Use(Swatch.Rope);
				for (int k = 0; k < (b.Fine ? 8 : 3); k++) b.Lathe(V(0f, 2.15f + k * (b.Fine ? 0.055f : 0.14f), 0f), new[] { new Vector2(0.69f, -0.028f), new Vector2(0.735f, 0f), new Vector2(0.69f, 0.028f) }, 16);
				b.Use(Surface.Timber);
				b.Beam(V(-0.6f, 1.15f, 0f), V(3.3f, 1.02f, 0f), 0.14f, 0.16f, Up, 0.02f);
				b.Beam(V(0.1f, 1.95f, 0f), V(1.9f, 1.12f, 0f), 0.09f, 0.1f, Up, 0.015f);
				b.Use(Swatch.Leather);
				b.Tube(new[] { V(3.1f, 1.0f, 0f), V(3.12f, 0.8f, 0.22f), V(3.1f, 0.84f, 0.62f), V(3.08f, 1.02f, 0.8f) }, 0.03f, 6);
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Pole(V(0f, -0.3f, k * 3.6f), V(0f, 3.2f, k * 3.5f), 0.11f, 0.1f, 0.2f);
				b.Wood(-0.13f, 3.05f, -3.75f, 0.13f, 3.3f, 3.75f, 2, Surface.Timber, 0.02f);
				b.Solid(V(0f, 1.5f, 0f), V(0.5f, 3f, 0.5f));
				b.SolidBetween(-0.62f, 0.95f, -0.08f, 3.3f, 1.25f, 0.08f);
				for (int k = -1; k <= 1; k += 2) b.Solid(V(0f, 1.5f, k * 3.55f), V(0.24f, 3f, 0.24f));
			});
		}

		/// <summary>A point on a line of corners, 0 at its start and 1 at its end.</summary>

		// ── Stores ──

		private static void Stores(List<BuiltinPiece> list)
		{
			list.Add(WorksPart.Hoist, Facing.Any, "Gable Hoist", b =>
			{
				b.Use(Surface.Timber);
				b.Beam(V(0f, 0f, -0.6f), V(0f, 0.04f, 1.35f), 0.17f, 0.2f, Up, 0.025f);
				b.Beam(V(0f, -0.75f, 0.05f), V(0f, -0.06f, 0.85f), 0.1f, 0.12f, V(1f, 0f, 0f), 0.015f);
				b.Push(V(0f, -0.22f, 1.12f), V(0f, 0f, 90f));
				b.Use(Surface.Furniture);
				b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.045f), new Vector2(0.16f, -0.045f), new Vector2(0.12f, 0f), new Vector2(0.16f, 0.045f), new Vector2(0f, 0.045f) }, 12);
				b.Pop();
				b.Use(Swatch.Iron);
				if (b.Middling) for (int k = -1; k <= 1; k += 2) b.Box(k * 0.06f - 0.01f, -0.26f, 1.09f, k * 0.06f + 0.01f, 0f, 1.15f);
				b.Use(Swatch.Rope);
				b.Round(V(0f, -0.22f, 1.26f), V(0f, -1.7f, 1.26f), 0.018f, 0.018f, 5, false, false);
				b.Round(V(0f, -0.22f, 0.98f), V(0f, -2.3f, 0.3f), 0.018f, 0.018f, 5, false, false);
				b.Use(Swatch.Iron);
				if (b.Middling) b.Tube(new[] { V(0f, -1.68f, 1.26f), V(0f, -1.8f, 1.26f), V(0f, -1.9f, 1.3f), V(0f, -1.92f, 1.38f), V(0f, -1.84f, 1.42f) }, 0.016f, 5);
				// A bale going up.
				b.Use(Swatch.Sack);
				b.Box(-0.28f, -2.5f, 1.02f, 0.28f, -2.05f, 1.5f, 0.07f);
				b.Use(Swatch.Rope);
				if (b.Middling) for (int k = -1; k <= 1; k += 2) b.Round(V(0f, -1.88f, 1.3f), V(k * 0.2f, -2.06f, 1.26f), 0.012f, 0.012f, 4, false, false);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(WorksPart.CrateStack, Facing.Any, $"Crate Stack {i + 1}", b =>
				{
					void Crate(float x, float y, float z, float w, float h, float d, float turn)
					{
						b.Push(V(x, y, z), V(0f, turn, 0f));
						b.Use(Surface.Board);
						b.Box(-w * 0.5f + 0.02f, 0.02f, -d * 0.5f + 0.02f, w * 0.5f - 0.02f, h - 0.02f, d * 0.5f - 0.02f, 0f, 0);
						if (b.Middling)
						{
							for (int sx = -1; sx <= 1; sx += 2)
							{
								for (int sz = -1; sz <= 1; sz += 2) b.Wood(sx * (w * 0.5f - 0.035f) - 0.035f, 0f, sz * (d * 0.5f - 0.035f) - 0.035f, sx * (w * 0.5f - 0.035f) + 0.035f, h, sz * (d * 0.5f - 0.035f) + 0.035f, 1);
								foreach (float e in new[] { 0f, h - 0.07f })
								{
									b.Wood(-w * 0.5f + 0.07f, e, sx * (d * 0.5f - 0.02f) - 0.02f, w * 0.5f - 0.07f, e + 0.07f, sx * (d * 0.5f - 0.02f) + 0.02f, 0);
									b.Wood(sx * (w * 0.5f - 0.02f) - 0.02f, e, -d * 0.5f + 0.07f, sx * (w * 0.5f - 0.02f) + 0.02f, e + 0.07f, d * 0.5f - 0.07f, 2);
								}
							}
						}
						b.Pop();
						b.Solid(V(x, y + h * 0.5f, z), V(w, h, d), 0f, turn);
					}
					if (look == 0)
					{
						Crate(-0.52f, 0f, 0f, 0.95f, 0.85f, 0.85f, 2f);
						Crate(0.5f, 0f, 0.04f, 0.9f, 0.7f, 0.8f, -4f);
						Crate(-0.38f, 0.85f, 0f, 0.7f, 0.6f, 0.65f, 14f);
						b.Sack(V(0.5f, 0.7f, 0f), 0.95f, 20f);
					}
					else if (look == 1)
					{
						Crate(0f, 0f, 0f, 1.3f, 0.95f, 0.95f, 0f);
						b.Cask(V(0.95f, 0f, 0.05f), 0.28f, 0.8f);
						b.Cask(V(-0.96f, 0f, 0.1f), 0.28f, 0.8f);
						Crate(0.1f, 0.95f, 0f, 0.75f, 0.5f, 0.6f, -9f);
						b.Solid(V(0.95f, 0.4f, 0.05f), V(0.5f, 0.8f, 0.5f));
						b.Solid(V(-0.96f, 0.4f, 0.1f), V(0.5f, 0.8f, 0.5f));
					}
					else
					{
						// Sacks piled like bricks.
						for (int r = 0; r < 3; r++) for (int k = 0; k < 4 - r; k++)
						{
							b.Use(k % 2 == 0 ? Swatch.Sack : Swatch.Linen);
							b.Push(V(-0.78f + k * 0.52f + r * 0.26f, 0.13f + r * 0.24f, 0f), V(0f, b.Random.Between(-8f, 8f), 0f));
							b.Boulder(Vector3.zero, V(0.29f, 0.145f, 0.42f), 0.12f, b.Fine ? 4 : 2);
							b.Pop();
						}
						b.SolidBetween(-1.05f, 0f, -0.4f, 1.05f, 0.7f, 0.4f);
					}
				});
			}
			list.Add(WorksPart.SaltPan, Facing.Any, "Salt Pan", b =>
			{
				const float h = 2f;
				for (int k = 0; k < 4; k++)
				{
					b.Push(Vector3.zero, V(0f, k * 90f, 0f));
					b.Use(Surface.Earth);
					b.Hexa(new[] { V(-h - 0.02f, -0.15f, h - 0.32f), V(h + 0.02f, -0.15f, h - 0.32f), V(-h + 0.1f, 0.16f, h - 0.2f), V(h - 0.1f, 0.16f, h - 0.2f), V(-h - 0.02f, -0.15f, h + 0.02f), V(h + 0.02f, -0.15f, h + 0.02f), V(-h + 0.02f, 0.16f, h - 0.06f), V(h - 0.02f, 0.16f, h - 0.06f) }, 0.03f, 0);
					b.Pop();
				}
				b.Use(Swatch.Water);
				b.Quad(V(-h + 0.2f, 0.06f, -h + 0.2f), V(-h + 0.2f, 0.06f, h - 0.2f), V(h - 0.2f, 0.06f, h - 0.2f), V(h - 0.2f, 0.06f, -h + 0.2f));
				b.Use(Swatch.FlowerWhite);
				for (int k = 0; k < (b.Fine ? 5 : 3); k++)
				{
					// Salt drawn up in cones to drain.
					Vector3 at = V(-1.2f + k * 0.62f, 0.05f, k % 2 == 0 ? -0.9f : -0.4f);
					b.Turned(at, new[] { new Vector2(0.3f, 0f), new Vector2(0.17f, 0.17f), new Vector2(0.05f, 0.3f), new Vector2(0f, 0.31f) }, 9, 0.08f);
				}
				if (b.Fine) for (int k = 0; k < 10; k++) b.Boulder(V(b.Random.Between(-1.6f, 1.6f), 0.055f, b.Random.Between(0f, 1.6f)), V(0.25f, 0.012f, 0.18f), 0.5f, 2);
				b.Hand(Tool.Rake, V(0.9f, 0.1f, 0.4f), 30f, 64f);
				b.Solid(V(0f, 0.08f, 0f), V(4f, 0.16f, 4f));
			});
			list.Add(WorksPart.SaltHeap, Facing.Any, "Salt Heap", b =>
			{
				b.Boards(-1.2f, -1f, 1.2f, 1f, 0.02f, 0.08f, 0.24f);
				b.Use(Swatch.FlowerWhite);
				b.Turned(V(0f, 0.07f, 0f), new[] { new Vector2(1.05f, 0f), new Vector2(0.72f, 0.45f), new Vector2(0.32f, 0.85f), new Vector2(0f, 0.98f) }, 16, 0.07f, 0f, 360f, 70f);
				b.Hand(Tool.Shovel, V(0.55f, 0.35f, 0.62f), 200f, 24f);
				b.Basket(V(1.35f, 0f, 0.7f), 0.24f, 0.24f, Swatch.FlowerWhite, 0.04f, true);
				b.Solid(V(0f, 0.4f, 0f), V(1.6f, 0.8f, 1.6f));
			});
			list.Add(WorksPart.BeaconPit, Facing.Any, "Beacon Pit", b =>
			{
				b.Use(Surface.Brick);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.94f, 0f), new Vector2(0.88f, 0.42f), new Vector2(0.7f, 0.46f), new Vector2(0.58f, 0.12f) }, 16);
				b.Use(Swatch.Soot);
				b.Lathe(V(0f, 0.1f, 0f), new[] { new Vector2(0.62f, 0f), new Vector2(0f, 0.04f) }, 12);
				b.Fire(V(0f, 0.14f, 0f), 1.15f);
				b.Mark(MarkKind.Smoke, V(0f, 1.5f, 0f), 1f);
				b.Solid(V(0f, 0.22f, 0f), V(1.7f, 0.45f, 0.9f));
				b.Solid(V(0f, 0.22f, 0f), V(0.9f, 0.45f, 1.7f));
			});
			list.Add(WorksPart.Platform, Facing.Any, "Rammed Platform", b =>
			{
				b.Use(Surface.Adobe);
				b.Hexa(new[] { V(-1.2f, -0.2f, -1.3f), V(1.2f, -0.2f, -1.3f), V(-1.2f, 0.8f, -1.18f), V(1.2f, 0.8f, -1.18f), V(-1.2f, -0.2f, 1.3f), V(1.2f, -0.2f, 1.3f), V(-1.2f, 0.8f, 1.18f), V(1.2f, 0.8f, 1.18f) }, 0f, 0, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				for (int s = -1; s <= 1; s += 2)
				{
					int stones = b.Fine ? 4 : 2;
					for (int k = 0; k < stones; k++) b.Worn(-1.2f + 2.4f * k / stones + 0.005f, 0.74f, s > 0 ? 0.88f : -1.24f, -1.2f + 2.4f * (k + 1f) / stones - 0.005f, 0.9f, s > 0 ? 1.24f : -0.88f, 0.02f, 0.025f);
					b.Worn(-1.2f, -0.2f, s > 0 ? 1.14f : -1.4f, 1.2f, 0.12f, s > 0 ? 1.4f : -1.14f, 0.03f, 0.03f, 0);
				}
				b.SolidBetween(-1.2f, 0f, -1.25f, 1.2f, 0.85f, 1.25f);
			}).Joins = true;
			list.Add(WorksPart.CordWood, Facing.Any, "Cord Wood", b =>
			{
				for (int k = -1; k <= 1; k += 2) foreach (float z in new[] { -0.4f, 0.4f }) b.Pole(V(k * 1.55f, -0.3f, z), V(k * 1.6f, 1.25f, z), 0.04f, 0.032f);
				int rows = b.Fine ? 7 : b.Middling ? 4 : 0;
				if (rows == 0)
				{
					b.Use(Swatch.Bread);
					b.Box(-1.5f, 0f, -0.5f, 1.5f, 1.1f, 0.5f);
				}
				for (int r = 0; r < rows; r++)
				{
					float size = 1.1f / rows;
					int count = (int)(3f / (size * 1.05f));
					for (int k = 0; k < count - r % 2; k++)
					{
						float x = -1.5f + (k + 0.5f + r % 2 * 0.5f) * 3f / count, y = (r + 0.48f) * size;
						b.LogWithEnds(V(x, y, -0.5f + b.Random.Between(-0.04f, 0.04f)), V(x, y, 0.5f + b.Random.Between(-0.04f, 0.04f)), size * 0.5f, size * 0.47f, b.Fine ? 6 : 4);
					}
				}
				b.SolidBetween(-1.55f, 0f, -0.5f, 1.55f, 1.12f, 0.5f);
			});
		}
	}
}
