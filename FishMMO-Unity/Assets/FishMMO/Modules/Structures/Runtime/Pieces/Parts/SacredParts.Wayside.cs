using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Small holy things along roads and shores.</summary>
	internal static partial class SacredParts
	{
		private static void Wayside(List<BuiltinPiece> list)
		{
			list.Add(SacredPart.WaysidePillar, Facing.Any, "Wayside Pillar Shrine", b =>
			{
				// A pillar with a gabled niche: a painted board of the sun over a tree, a candle before it. 2.1 m.
				b.Use(Surface.Carved);
				b.Worn(-0.42f, 0f, -0.34f, 0.42f, 0.18f, 0.34f, 0.012f, 0.025f, 0, Faces.Bottom);
				b.Box(-0.20f, 0.18f, -0.18f, 0.20f, 1.12f, 0.16f, 0.025f, 1, Faces.Bottom, true);
				b.Box(-0.30f, 1.10f, -0.24f, 0.30f, 1.20f, 0.26f, 0.025f, 0, Faces.None, true);
				b.Box(-0.27f, 1.20f, -0.22f, 0.27f, 1.74f, -0.10f, 0.01f, 1, Faces.Bottom);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.235f - 0.045f, 1.20f, -0.20f, k * 0.235f + 0.045f, 1.76f, 0.17f, 0.012f, 1, Faces.Bottom, true);
				b.Extrude(new[] { new Vector2(-0.36f, 1.74f), new Vector2(0.36f, 1.74f), new Vector2(0f, 2.10f) }, -0.24f, 0.22f, 0.02f, 0);
				b.Use(Swatch.BookBlue);
				b.Quad(V(-0.19f, 1.22f, -0.098f), V(0.19f, 1.22f, -0.098f), V(0.19f, 1.72f, -0.098f), V(-0.19f, 1.72f, -0.098f));
				b.Use(Swatch.Gold);
				Sign(b, V(0f, 1.59f, -0.098f), 0, 0.10f, 0.012f);
				b.Use(Swatch.Green);
				Sign(b, V(0f, 1.36f, -0.098f), 2, 0.11f, 0.012f);
				b.Use(Surface.Carved);
				Sign(b, V(0f, 1.89f, 0.22f), 4, 0.09f, 0.02f);
				TombsParts.Candle(b, V(0.08f, 1.20f, 0.08f), 0.11f);
				if (b.Middling) TombsParts.Flowers(b, V(-0.06f, 1.20f, 0.13f), 0.10f, 0.02f, b.Fine ? 5 : 2);
				b.SolidBetween(-0.34f, 0f, -0.28f, 0.34f, 2.05f, 0.26f);
			});
			list.Add(SacredPart.PostShrine, Facing.Any, "Post Shrine", b =>
			{
				// A little house on a post, its door open.
				b.Use(Surface.Timber);
				b.Box(-0.09f, -0.1f, -0.09f, 0.09f, 1.10f, 0.09f, 0.018f, 1, Faces.Bottom);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.05f, 0.78f, 0f), V(k * 0.28f, 1.09f, 0f), 0.07f, 0.06f, V(0f, 1f, 0f), 0.01f);
				b.Box(-0.36f, 1.08f, -0.28f, 0.36f, 1.14f, 0.32f, 0.012f, 0);
				b.Use(Surface.Planks);
				b.Box(-0.29f, 1.14f, -0.24f, 0.29f, 1.66f, -0.20f, 0f, 1);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? 0.25f : -0.29f, 1.14f, -0.20f, k > 0 ? 0.29f : -0.25f, 1.66f, 0.16f, 0.006f, 1);
				b.Use(Surface.Shingle);
				for (int k = -1; k <= 1; k += 2) b.Hexa(new[] { V(k > 0 ? 0f : -0.45f, k > 0 ? 2.0f : 1.56f, -0.32f), V(k > 0 ? 0.45f : 0f, k > 0 ? 1.56f : 2.0f, -0.32f), V(k > 0 ? 0f : -0.45f, k > 0 ? 2.05f : 1.61f, -0.32f), V(k > 0 ? 0.45f : 0f, k > 0 ? 1.61f : 2.05f, -0.32f), V(k > 0 ? 0f : -0.45f, k > 0 ? 2.0f : 1.56f, 0.30f), V(k > 0 ? 0.45f : 0f, k > 0 ? 1.56f : 2.0f, 0.30f), V(k > 0 ? 0f : -0.45f, k > 0 ? 2.05f : 1.61f, 0.30f), V(k > 0 ? 0.45f : 0f, k > 0 ? 1.61f : 2.05f, 0.30f) }, 0.008f, 0);
				b.Use(Surface.Planks);
				b.Extrude(new[] { new Vector2(-0.29f, 1.64f), new Vector2(0.29f, 1.64f), new Vector2(0f, 1.95f) }, -0.24f, -0.21f, 0f, 1);
				b.Extrude(new[] { new Vector2(-0.36f, 1.64f), new Vector2(0.36f, 1.64f), new Vector2(0f, 1.98f) }, 0.12f, 0.15f, 0f, 1);
				b.Use(Swatch.Gold);
				Sign(b, V(0f, 1.44f, -0.198f), 0, 0.14f, 0.015f);
				TombsParts.Candle(b, V(-0.10f, 1.14f, 0.05f), 0.10f);
				TombsParts.Candle(b, V(0.05f, 1.14f, 0f), 0.15f, false);
				b.SolidBetween(-0.12f, 0f, -0.12f, 0.12f, 1.1f, 0.12f);
				b.SolidBetween(-0.36f, 1.1f, -0.28f, 0.36f, 2.0f, 0.3f);
			});
			list.Add(SacredPart.SunPost, Facing.Any, "Sun Disc Shaft", b =>
			{
				// A tapering shaft that ends in a pierced ring with a sun in it; plaits run up its face. 2.9 m.
				b.Use(Surface.Carved);
				b.Worn(-0.50f, 0f, -0.38f, 0.50f, 0.32f, 0.38f, 0.015f, 0.03f, 0, Faces.Bottom);
				b.Hexa(new[] { V(-0.22f, 0.32f, -0.13f), V(0.22f, 0.32f, -0.13f), V(-0.155f, 1.95f, -0.095f), V(0.155f, 1.95f, -0.095f), V(-0.22f, 0.32f, 0.13f), V(0.22f, 0.32f, 0.13f), V(-0.155f, 1.95f, 0.095f), V(0.155f, 1.95f, 0.095f) }, 0.018f, 1, Faces.Bottom);
				b.Push(V(0f, 2.38f, 0f), V(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(0.36f, -0.085f), new Vector2(0.50f, -0.085f), new Vector2(0.52f, -0.06f), new Vector2(0.52f, 0.06f), new Vector2(0.50f, 0.085f), new Vector2(0.36f, 0.085f), new Vector2(0.34f, 0.06f), new Vector2(0.34f, -0.06f), new Vector2(0.36f, -0.085f) }, 24, 0f, 360f, 40f);
				b.Pop();
				b.Ball(V(0f, 2.38f, 0f), V(0.16f, 0.16f, 0.11f), 12);
				for (int i = 0; i < 8; i++)
				{
					StructureMath.SinCos(i * 45f, out float s, out float c);
					b.Beam(V(s * 0.13f, 2.38f + c * 0.13f, 0f), V(s * 0.37f, 2.38f + c * 0.37f, 0f), 0.10f, i % 2 == 0 ? 0.085f : 0.055f, V(-c, s, 0f), 0.012f);
				}
				if (b.Fine)
				{
					for (int face = 0; face < 2; face++)
					{
						b.Push(Vector3.zero, V(0f, face * 180f, 0f));
						for (int strand = 0; strand < 2; strand++)
						{
							var path = new List<Vector3>();
							for (int i = 0; i <= 24; i++)
							{
								float t = i / 24f, y = 0.42f + 1.42f * t, z = 0.128f - 0.034f * (y - 0.32f) / 1.63f;
								path.Add(V(0.085f * (float)Math.Sin(t * 25.1f + strand * 3.1416f), y, z + 0.012f * (float)Math.Cos(t * 25.1f + strand * 3.1416f)));
							}
							b.Tube(path, 0.022f, 5);
						}
						b.Pop();
					}
				}
				b.SolidBetween(-0.45f, 0f, -0.34f, 0.45f, 0.3f, 0.34f);
				b.SolidBetween(-0.25f, 0.3f, -0.15f, 0.25f, 2.85f, 0.15f);
			});
			list.Add(SacredPart.GablePost, Facing.Any, "Gabled Wayside Figure", b =>
			{
				// Timber: a carved figure stands on a bracket under a gable of shingles. 3.1 m.
				b.Use(Surface.Timber);
				b.Box(-0.10f, -0.1f, -0.16f, 0.10f, 2.95f, -0.02f, 0.02f, 1, Faces.Bottom);
				b.Box(-0.22f, 1.42f, -0.10f, 0.22f, 1.48f, 0.24f, 0.012f, 0);
				b.Beam(V(0f, 1.05f, -0.02f), V(0f, 1.42f, 0.20f), 0.07f, 0.07f, V(1f, 0f, 0f), 0.01f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(0f, 2.98f, 0.06f), V(k * 0.62f, 2.46f, 0.06f), 0.56f, 0.05f, V(k * 0.64f, 0.77f, 0f), 0.01f);
					b.Beam(V(0f, 2.36f, -0.06f), V(k * 0.46f, 2.56f, -0.06f), 0.06f, 0.06f, V(0f, 1f, 0f), 0.01f);
				}
				b.Use(Surface.Shingle);
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < (b.Fine ? 4 : 2); i++)
					{
						float n = b.Fine ? 4f : 2f, t0 = i / n, t1 = (i + 1.15f) / n;
						b.Beam(V(k * 0.68f * t0, 3.05f - 0.57f * t0, 0.06f), V(k * 0.68f * t1, 3.04f - 0.57f * t1, 0.06f), 0.64f, 0.025f, V(k * 0.64f, 0.77f, 0f), 0f);
					}
				}
				b.Use(Swatch.Gold);
				Sign(b, V(0f, 2.62f, 0.33f), 0, 0.16f, 0.02f);
				Statues.Person(b, Surface.Timber, new StatueLook { Pose = StatuePose.Praying, Hat = StatueHat.Hood, WideSleeves = true, Seed = 161, Detail = 0.42f }, V(0f, 1.48f, 0.08f), 0f, 0.46f);
				b.Use(Swatch.Clay);
				b.Lathe(V(0.32f, 0f, 0.22f), new[] { new Vector2(0.07f, 0f), new Vector2(0.10f, 0.14f), new Vector2(0.08f, 0.15f) }, 10);
				TombsParts.Flowers(b, V(0.32f, 0.12f, 0.22f), 0.05f, 0.05f, b.Fine ? 6 : 2);
				b.Model.Solids.Clear();
				b.SolidBetween(-0.12f, 0f, -0.16f, 0.12f, 2.9f, 0.05f);
			});
			list.Add(SacredPart.MarketLantern, Facing.Any, "Market Shaft Lantern", b =>
			{
				// Eight-sided shaft with a stone lantern on it: four gabled niches, each with a small figure. 4.4 m.
				b.Use(Surface.Carved);
				Vector3[] Eight(float r, float y)
				{
					var ring = new Vector3[8];
					for (int i = 0; i < 8; i++)
					{
						StructureMath.SinCos(i * 45f + 22.5f, out float s, out float c);
						ring[i] = V(s * r, y, c * r);
					}
					return ring;
				}
				b.Loft(new List<Vector3[]> { Eight(0.36f, 0f), Eight(0.36f, 0.30f), Eight(0.23f, 0.44f), Eight(0.19f, 2.55f), Eight(0.27f, 2.66f), Eight(0.40f, 2.80f), Eight(0.40f, 2.90f), Eight(0f, 2.90f) }, false, false, 15f);
				b.Box(-0.17f, 2.9f, -0.17f, 0.17f, 3.70f, 0.17f, 0.01f, 1, Faces.Bottom);
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					for (int k = -1; k <= 1; k += 2) b.Box(k * 0.27f - 0.055f, 2.9f, 0.20f, k * 0.27f + 0.055f, 3.62f, 0.33f, 0.012f, 1, Faces.Bottom, true);
					b.Extrude(new[] { new Vector2(-0.34f, 3.56f), new Vector2(0.34f, 3.56f), new Vector2(0f, 4.02f) }, 0.12f, 0.34f, 0.015f, 1);
					if (b.Middling)
					{
						b.Lathe(V(0f, 2.92f, 0.235f), new[] { new Vector2(0.085f, 0f), new Vector2(0.075f, 0.12f), new Vector2(0.055f, 0.30f), new Vector2(0.085f, 0.38f), new Vector2(0.03f, 0.44f) }, 8);
						b.Ball(V(0f, 3.40f, 0.24f), V(0.045f, 0.055f, 0.045f), 7);
						Sign(b, V(0f, 3.72f, 0.34f), side, 0.09f, 0.02f);
					}
					b.Pop();
				}
				b.Loft(new List<Vector3[]> { Eight(0.24f, 3.70f), Eight(0.10f, 4.15f), Eight(0.04f, 4.42f) }, false, true, 15f);
				b.Ball(V(0f, 4.46f, 0f), V(0.09f, 0.09f, 0.09f), 8);
				b.SolidBetween(-0.33f, 0f, -0.33f, 0.33f, 4.2f, 0.33f);
			});
			list.Add(SacredPart.LychPost, Facing.Any, "Lychgate Frame", b =>
			{
				// One truss of a timber gate, 2.6 m clear between the posts and 2.4 high under the tie; it stands along x.
				b.Use(Surface.Stone);
				for (int k = -1; k <= 1; k += 2) b.Worn(k * 1.48f - 0.24f, -0.1f, -0.24f, k * 1.48f + 0.24f, 0.42f, 0.24f, 0.02f, 0.04f, 0, Faces.Bottom);
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 1.45f - 0.11f, 0.42f, -0.11f, k * 1.45f + 0.11f, 2.62f, 0.11f, 0.02f, 1, Faces.Bottom);
					// The brace is cut from a bent bough.
					b.Tube(b.Fine ? Smooth(new[] { V(k * 1.40f, 1.75f, 0f), V(k * 1.24f, 2.20f, 0f), V(k * 0.80f, 2.52f, 0f) }, 4) : new List<Vector3> { V(k * 1.40f, 1.75f, 0f), V(k * 0.80f, 2.52f, 0f) }, 0.065f, 6);
				}
				b.Box(-1.85f, 2.50f, -0.09f, 1.85f, 2.70f, 0.09f, 0.02f, 0);
				b.Box(-0.09f, 2.70f, -0.08f, 0.09f, 3.70f, 0.08f, 0.015f, 1);
				b.SolidBetween(-1.72f, 0f, -0.24f, -1.24f, 2.6f, 0.24f);
				b.SolidBetween(1.24f, 0f, -0.24f, 1.72f, 2.6f, 0.24f);
				b.SolidBetween(-1.85f, 2.5f, -0.1f, 1.85f, 2.72f, 0.1f);
			});
			list.Add(SacredPart.SpiritGate, Facing.Any, "Spirit Gate", b =>
			{
				// Two leaning red posts, a tie through them and a lintel that lifts at its ends; a sun hangs between. 3.2 m clear, 3.4 high.
				b.Use(Surface.Stone);
				for (int k = -1; k <= 1; k += 2) b.Lathe(V(k * 1.95f, -0.1f, 0f), new[] { new Vector2(0.42f, 0f), new Vector2(0.42f, 0.22f), new Vector2(0.32f, 0.34f), new Vector2(0.24f, 0.36f) }, 14);
				b.Use(Swatch.Red);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 1.95f, 0.1f, 0f), V(k * 1.78f, 4.15f, 0f), 0.21f, 0.175f, 14);
				b.Box(-2.35f, 3.38f, -0.09f, 2.35f, 3.64f, 0.09f, 0.02f, 0);
				b.Box(-0.10f, 3.62f, -0.08f, 0.10f, 4.12f, 0.08f, 0.015f, 1);
				int steps = b.Fine ? 12 : 6;
				void Lift(float low, float tall, float half, float deep, float rise, Action use)
				{
					use();
					var path = new List<Vector3>();
					for (int i = 0; i <= steps; i++)
					{
						float t = -1f + 2f * i / steps;
						path.Add(V(t * half, low + rise * t * t * t * t, 0f));
					}
					b.Sweep(path, new[] { new Vector2(-deep, 0f), new Vector2(deep, 0f), new Vector2(deep * 1.12f, tall), new Vector2(-deep * 1.12f, tall) }, V(0f, 1f, 0f), null, true, 30f);
				}
				Lift(4.10f, 0.24f, 2.75f, 0.13f, 0.30f, () => b.Use(Swatch.Red));
				Lift(4.34f, 0.16f, 3.05f, 0.22f, 0.36f, () => b.Use(Swatch.Soot));
				b.Use(Surface.Gilded);
				Sun(b, V(0f, 2.96f, 0f), 0.34f);
				b.Use(Surface.Rope);
				b.Round(V(0f, 3.25f, 0f), V(0f, 3.40f, 0f), 0.02f, 0.02f, 5, false, false);
				// A thick straw rope with paper slips.
				b.RopeLine(V(-1.80f, 3.30f, 0.16f), V(1.80f, 3.30f, 0.16f), 0.22f, 0.055f, 12);
				b.Use(Swatch.Paper);
				for (int i = 0; i < 6 && b.Middling; i++)
				{
					float x = -1.25f + 0.5f * i, y = 3.30f - 0.22f * (1f - x * x / 3.24f) - 0.05f;
					b.Plank(new[] { V(x - 0.04f, y, 0.17f), V(x - 0.01f, y - 0.14f, 0.20f), V(x - 0.05f, y - 0.28f, 0.16f) }, new[] { V(x + 0.05f, y, 0.17f), V(x + 0.08f, y - 0.14f, 0.20f), V(x + 0.04f, y - 0.28f, 0.16f) }, 0.006f);
				}
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k * 1.9f - 0.28f, 0f, -0.25f, k * 1.9f + 0.28f, 4.1f, 0.25f);
				b.SolidBetween(-2.8f, 3.4f, -0.2f, 2.8f, 4.5f, 0.2f);
			});
			list.Add(SacredPart.Mirror, Facing.Any, "Seer Mirror", b =>
			{
				// A tilted disc of polished metal in a frame of bent wood on a carved post; feathers and bones hang from it. 2.4 m.
				b.Use(Surface.Timber);
				b.Round(V(0f, -0.1f, 0f), V(0f, 1.42f, 0f), 0.085f, 0.060f, 9);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(0f, 1.36f, 0f), V(k * 0.32f, 1.48f, 0f), V(k * 0.50f, 1.80f, 0f), V(k * 0.46f, 1.95f, 0f) }, 0.040f, 6);
				if (b.Fine)
				{
					b.Use(Swatch.Red);
					b.Push(V(0f, 0f, 0.078f));
					MonumentsParts.Runes(b, 0f, 0.3f, 1.2f, 0.17f, 6, false, 0.016f);
					b.Pop();
				}
				b.Push(V(0f, 1.90f, 0f), V(-24f, 0f, 0f));
				b.Push(Vector3.zero, V(90f, 0f, 0f));
				b.Use(Surface.Copper);
				b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.03f), new Vector2(0.44f, -0.025f), new Vector2(0.48f, 0f), new Vector2(0.47f, 0.035f), new Vector2(0.41f, 0.035f) }, 26);
				b.Use(Swatch.Steel);
				b.Lathe(V(0f, 0.022f, 0f), new[] { new Vector2(0.42f, 0f), new Vector2(0.25f, -0.008f), new Vector2(0f, -0.012f) }, 26, 0f, 360f, 70f);
				b.Pop();
				b.Pop();
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Rope);
					b.Round(V(k * 0.44f, 1.66f, 0.02f), V(k * 0.46f, 1.32f, 0.03f), 0.007f, 0.007f, 4, false, false);
					b.Use(Swatch.Cream);
					b.Plank(new[] { V(k * 0.46f - 0.01f, 1.33f, 0.03f), V(k * 0.46f - 0.035f, 1.20f, 0.04f), V(k * 0.46f - 0.005f, 1.04f, 0.03f) }, new[] { V(k * 0.46f + 0.01f, 1.33f, 0.03f), V(k * 0.46f + 0.035f, 1.20f, 0.04f), V(k * 0.46f + 0.005f, 1.04f, 0.03f) }, 0.008f);
				}
				b.SolidBetween(-0.12f, 0f, -0.12f, 0.12f, 2.2f, 0.12f);
			});
			list.Add(SacredPart.RagTree, Facing.Any, "Rag Tree", b =>
			{
				// A dead tree people tie wishes to.
				b.Use(Surface.Timber);
				StructureRandom random = b.Random;
				b.Tube(b.Fine ? Smooth(new[] { V(0f, -0.2f, 0f), V(0.05f, 0.7f, 0.03f), V(-0.10f, 1.6f, -0.05f), V(0.06f, 2.5f, 0f), V(0.16f, 3.2f, 0.06f) }, 4) : new List<Vector3> { V(0f, -0.2f, 0f), V(-0.10f, 1.6f, -0.05f), V(0.16f, 3.2f, 0.06f) }, 0.20f, 9, b.Fine ? new[] { 1.5f, 1.25f, 1.1f, 1.02f, 0.98f, 0.95f, 0.92f, 0.88f, 0.84f, 0.78f, 0.72f, 0.64f, 0.56f, 0.46f, 0.36f, 0.26f, 0.16f } : new[] { 1.4f, 0.85f, 0.2f });
				var ends = new List<Vector3>();
				for (int i = 0; i < 9; i++)
				{
					float a = i * 137f, y = 1.25f + 0.21f * i, reach = 1.35f - 0.09f * i;
					StructureMath.SinCos(a, out float s, out float c);
					Vector3 foot = V(-0.06f + 0.02f * i, y, 0f), knee = foot + V(s * reach * 0.55f, 0.22f, c * reach * 0.55f), tip = foot + V(s * reach + c * 0.2f, 0.62f + 0.05f * (i % 3), c * reach - s * 0.2f);
					b.Tube(new[] { foot, knee, tip }, 0.075f - 0.004f * i, 6, new[] { 1f, 0.6f, 0.15f });
					ends.Add(knee);
					ends.Add((knee + tip) * 0.5f);
				}
				foreach (Vector3 at in ends)
				{
					for (int i = 0; i < (b.Fine ? 3 : 1); i++)
					{
						b.Use(random.Pick(Swatch.Red, Swatch.Blue, Swatch.Cream, Swatch.FlowerYellow, Swatch.Purple, Swatch.Linen));
						Vector3 p = at + V(random.Between(-0.12f, 0.12f), 0.02f, random.Between(-0.12f, 0.12f));
						float long_ = random.Between(0.22f, 0.46f), sway = random.Between(-0.06f, 0.06f);
						b.Plank(new[] { p - V(0.02f, 0f, 0f), p + V(sway - 0.025f, -long_ * 0.5f, 0.02f), p + V(sway * 0.4f - 0.02f, -long_, 0f) }, new[] { p + V(0.02f, 0f, 0f), p + V(sway + 0.025f, -long_ * 0.5f, 0.02f), p + V(sway * 0.4f + 0.02f, -long_, 0f) }, 0.004f);
					}
				}
				b.SolidBetween(-0.24f, 0f, -0.24f, 0.24f, 2.5f, 0.24f);
			});
			list.Add(SacredPart.IdolWood, Facing.Any, "Wooden Idol Bearded", b => Idol(b, true));
			list.Add(SacredPart.IdolWood, Facing.Any, "Wooden Idol Slender", b => Idol(b, false));
			list.Add(SacredPart.SeaShrine, Facing.Any, "Sea Shrine", b =>
			{
				// The bow of a small boat set upright, a shelf in it with shells and a lamp for those at sea.
				b.Use(Surface.Tarred);
				int steps = b.Fine ? 9 : 4;
				for (int k = -1; k <= 1; k += 2)
				{
					for (int row = 0; row < (b.Middling ? 4 : 1); row++)
					{
						float n = b.Middling ? 4f : 1f, a0 = row / n, a1 = (row + 1.1f) / n;
						Vector3 At(float t, float a)
						{
							float half = 0.62f * (float)Math.Pow(Math.Max(0f, 1f - t * t * t), 0.6), bend = Math.Min(1f, a) * 90f;
							StructureMath.SinCos(bend, out float s, out float c);
							return V(k * half * c, 2.45f * t - 0.1f, 0.12f - s * 0.52f * (0.35f + 0.65f * (1f - t)));
						}
						var low = new List<Vector3>();
						var high = new List<Vector3>();
						for (int i = 0; i <= steps; i++)
						{
							float t = i / (float)steps * 0.985f;
							low.Add(At(t, a0));
							high.Add(At(t, a1));
						}
						if (k > 0) b.Plank(low, high, 0.03f);
						else b.Plank(high, low, 0.03f);
					}
				}
				b.Use(Surface.Timber);
				b.Box(-0.52f, 0.92f, -0.34f, 0.52f, 0.97f, 0.16f, 0.01f, 0);
				b.Tube(new[] { V(0f, 2.30f, 0.10f), V(0f, 2.50f, 0.16f), V(0f, 2.66f, 0.10f) }, 0.05f, 6, new[] { 1f, 0.9f, 0.5f });
				b.Use(Swatch.Gold);
				Sign(b, V(0f, 1.80f, -0.10f), 1, 0.16f, 0.03f);
				b.Use(Surface.Coral);
				StructureRandom random = b.Random;
				for (int i = 0; i < 7 && b.Middling; i++)
				{
					float x = -0.42f + 0.14f * i;
					b.Lathe(V(x, 0.97f, 0.05f + 0.03f * (i % 2)), new[] { new Vector2(0.045f, 0f), new Vector2(0.035f, 0.03f), new Vector2(0f, 0.09f) }, 7);
				}
				b.Use(Swatch.Brass);
				b.Lathe(V(0f, 0.97f, -0.08f), new[] { new Vector2(0.09f, 0f), new Vector2(0.09f, 0.03f), new Vector2(0.06f, 0.05f), new Vector2(0.075f, 0.22f), new Vector2(0.03f, 0.28f), new Vector2(0f, 0.30f) }, 10);
				b.Mark(MarkKind.Lantern, V(0f, 1.12f, -0.02f), 0.9f);
				b.Use(Surface.Rope);
				if (b.Fine) b.RopeLine(V(-0.55f, 0.80f, 0.14f), V(0.55f, 0.80f, 0.14f), 0.16f, 0.018f, 8);
				b.SolidBetween(-0.6f, 0f, -0.45f, 0.6f, 2.3f, 0.12f);
			});
			list.Add(SacredPart.PrayerFlags, Facing.Any, "Prayer Flags", b =>
			{
				// A line of small flags 6 m long, from a mast at -x (3.6 m up at the pivot's height 0) down to a peg at +x.
				b.Use(Surface.Rope);
				List<Vector3> line = Hang(V(-3f, 0f, 0f), V(3f, -2.4f, 0f), 0.55f, b.Fine ? 14 : 7);
				b.Tube(line, 0.010f, 4);
				var dyes = new[] { Swatch.Blue, Swatch.Cream, Swatch.Red, Swatch.Green, Swatch.FlowerYellow };
				int flags = b.Middling ? 13 : 6;
				for (int i = 0; i < flags; i++)
				{
					float t = (i + 0.7f) / (flags + 0.4f) * (line.Count - 1);
					int k = Math.Min(line.Count - 2, (int)t);
					Vector3 p = line[k] + (line[k + 1] - line[k]) * (t - k), way = StructureMath.Unit(line[k + 1] - line[k]) * (b.Middling ? 0.17f : 0.36f);
					b.Use(dyes[i % 5]);
					float sway = 0.05f * (i % 3 - 1);
					b.Cloth(p - way, p + way, p + way + V(0.02f, -0.38f, sway), p - way + V(0.02f, -0.36f, sway), V(0f, 0f, 0.05f), 3, 3);
				}
			});
		}

		private static void Idol(PieceBuilder b, bool beard)
		{
			// A trunk with a face, hardly more: 2.5 m.
			var s = new Sculptor { Blend = 0.035f, Floor = -0.2f, Wear = 0.006f, Seed = beard ? 171 : 172 };
			float r = beard ? 0.25f : 0.17f;
			s.Bone(V(0f, 0f, 0f), V(0f, 1.75f, 0f), r, r * 0.92f, 0.03f);
			s.Egg(V(0f, 2.05f, 0f), V(r * 0.98f, 0.38f, r * 1.02f), default, 0.05f);
			s.Limb(new[] { V(0f, 2.18f, r * 0.80f), V(0f, 1.98f, r * 1.12f) }, new[] { 0.030f, 0.052f }, 0.02f);
			s.Curve(new[] { V(-r * 0.75f, 2.20f, r * 0.62f), V(0f, 2.235f, r * 1.02f), V(r * 0.75f, 2.20f, r * 0.62f) }, new[] { 0.032f, 0.040f, 0.032f }, 4, 0.02f);
			for (int k = -1; k <= 1; k += 2)
			{
				s.Egg(V(k * r * 0.40f, 2.125f, r * 0.98f), V(0.050f, 0.034f, 0.05f), default, 0.012f, true);
				if (beard) s.Curve(new[] { V(k * 0.03f, 1.93f, r * 1.05f), V(k * 0.13f, 1.86f, r * 0.95f), V(k * 0.16f, 1.70f, r * 0.92f) }, new[] { 0.028f, 0.034f, 0.010f }, 3, 0.012f);
				s.Limb(new[] { V(k * r * 0.98f, 1.50f, 0.02f), V(k * r * 1.02f, 1.12f, 0.09f), V(k * r * 0.25f, 1.05f, r * 1.0f) }, new[] { 0.055f, 0.050f, 0.038f }, 0.02f);
			}
			s.Curve(new[] { V(-0.07f, 1.885f, r * 0.96f), V(0f, 1.875f, r * 1.06f), V(0.07f, 1.885f, r * 0.96f) }, new[] { 0.012f, 0.016f, 0.012f }, 3, 0.008f, true);
			if (beard) for (int i = -2; i <= 2; i++) s.Curve(new[] { V(i * 0.045f, 1.83f, r * 0.98f), V(i * 0.050f, 1.62f, r * 1.12f), V(i * 0.030f, 1.38f, r * 1.02f) }, new[] { 0.036f, 0.036f, 0.010f }, 3, 0.010f);
			else s.Curve(new[] { V(-r * 1.0f, 2.30f, 0f), V(0f, 2.42f, r * 0.2f), V(r * 1.0f, 2.30f, 0f) }, new[] { 0.05f, 0.06f, 0.05f }, 4, 0.02f);
			for (int ring = 0; ring < 2; ring++) s.Field(V(0f, 0.55f + 0.18f * ring, 0f), 0.4f, p => Math.Max(Math.Abs(p.y - 0.55f - 0.18f * ring) - 0.018f, Math.Abs((float)Math.Sqrt(p.x * p.x + p.z * p.z) - r - 0.005f) - 0.022f), 0.006f, true);
			s.Make(b, Surface.Timber, 0.030f, 2300, 720, 140);
			b.Use(Surface.Stone);
			StructureRandom random = b.Random;
			for (int i = 0; i < (b.Middling ? 8 : 4); i++)
			{
				StructureMath.SinCos(i * (b.Middling ? 45f : 90f), out float si, out float co);
				b.Boulder(V(si * (r + 0.14f), 0.05f, co * (r + 0.14f)), V(0.17f, 0.13f, 0.15f) * random.Between(0.8f, 1.15f), 0.3f, 4);
			}
			b.SolidBetween(-r, 0f, -r, r, 2.4f, r);
		}
	}
}
