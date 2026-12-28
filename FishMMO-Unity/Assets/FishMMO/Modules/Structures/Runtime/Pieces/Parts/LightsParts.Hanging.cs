using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Lamps that hang: the ring they hang by is at the pivot.</summary>
	internal static partial class LightsParts
	{
		private static void AddHanging(List<BuiltinPiece> list)
		{
			list.Add(LightsPart.Lantern, Facing.Metal, "Lantern Four Panes", b => IronLantern(b, 4, 0.095f));
			list.Add(LightsPart.Lantern, Facing.Metal, "Lantern Six Panes", b => IronLantern(b, 6, 0.1f));
			list.Add(LightsPart.Lantern, Facing.Metal, "Lantern Tin", b =>
			{
				b.Use(Surface.Metal);
				// A round tin with a cone lid, light through rows of punched holes.
				Eye(b, Vector3.zero, 0.04f);
				b.Use(Surface.Metal);
				b.Lathe(V(0f, -0.5f, 0f), new[] { P(0f, 0f), P(0.1f, 0f), P(0.1f, 0.025f), P(0.088f, 0.035f), P(0.088f, 0.27f), P(0.1f, 0.28f), P(0.1f, 0.3f), P(0.03f, 0.4f), P(0.03f, 0.425f), P(0f, 0.43f) }, 12);
				b.Mark(MarkKind.Lantern, V(0f, -0.34f, 0f));
				b.Use(Swatch.Flame);
				for (int row = 0; row < (b.Fine ? 4 : 2); row++)
				{
					for (int i = 0; i < (b.Fine ? 8 : 4); i++)
					{
						b.Push(V(0f, -0.43f + row * (b.Fine ? 0.055f : 0.12f), 0f), new Vector3(0f, i * (b.Fine ? 45f : 90f) + row * 22.5f, 0f));
						b.Extrude(new[] { P(0f, -0.02f), P(0.013f, 0f), P(0f, 0.02f), P(-0.013f, 0f) }, 0.07f, 0.0895f, 0f, -1, false);
						b.Pop();
					}
				}
			}, 0.6f);
			list.Add(LightsPart.Lantern, Facing.Bone, "Lantern Horn", b =>
			{
				b.Use(Swatch.Iron);
				// Amber panes of scraped horn, each a little different, in a frame of driftwood pegs.
				Eye(b, Vector3.zero, 0.035f);
				b.Mark(MarkKind.Lantern, V(0f, -0.28f, 0f), 1f, new Color32(255, 176, 74, 255));
				b.Use(Swatch.Flame);
				b.Lathe(V(0f, -0.43f, 0f), new[] { P(0.085f, 0f), P(0.1f, 0.13f), P(0.075f, 0.28f) }, 6, 0f, 360f, 20f);
				b.Use(Surface.Bone);
				b.Lathe(V(0f, -0.47f, 0f), new[] { P(0f, 0f), P(0.1f, 0f), P(0.115f, 0.03f), P(0.1f, 0.05f), P(0f, 0.05f) }, 6, 0f, 360f, 20f);
				b.Lathe(V(0f, -0.16f, 0f), new[] { P(0.1f, 0f), P(0.105f, 0.03f), P(0.05f, 0.1f), P(0.02f, 0.13f), P(0f, 0.14f) }, 6, 0f, 360f, 20f);
				if (!b.Middling) return;
				b.Use(Surface.Timber);
				for (int i = 0; i < 6; i++) b.Tube(new[] { Round(i * 60f, 0.092f, -0.44f), Round(i * 60f, 0.108f, -0.3f), Round(i * 60f, 0.082f, -0.13f) }, 0.009f, 4);
			});
			list.Add(LightsPart.Lantern, Facing.Bamboo, "Paper Lantern Round", b => PaperLantern(b, 0.21f, 0.17f, 0.21f));
			list.Add(LightsPart.Lantern, Facing.Bamboo, "Paper Lantern Long", b => PaperLantern(b, 0.15f, 0.26f, 0.15f), 0.8f);
			list.Add(LightsPart.Lantern, Facing.Bamboo, "Paper Lantern Onion", b => PaperLantern(b, 0.19f, 0.2f, 0.11f), 0.6f);
			list.Add(LightsPart.Lantern, Facing.Cloth, "Silk Lantern", b =>
			{
				// A six-sided frame of dark wood, silk between, a tassel at every corner.
				b.Use(Surface.Rope);
				b.Tube(new[] { Vector3.zero, V(0f, -0.1f, 0f) }, 0.007f, 4);
				b.Mark(MarkKind.Lantern, V(0f, -0.34f, 0f), 1f, new Color32(255, 170, 110, 255));
				b.Use(Swatch.Flame);
				b.Lathe(V(0f, -0.5f, 0f), new[] { P(0.125f, 0f), P(0.145f, 0.28f) }, 6, 0f, 360f, 20f);
				b.Use(Swatch.Red);
				b.Lathe(V(0f, -0.21f, 0f), new[] { P(0.2f, -0.01f), P(0.17f, 0.03f), P(0.05f, 0.1f), P(0.03f, 0.13f), P(0f, 0.13f) }, 6, 0f, 360f, 20f);
				b.Lathe(V(0f, -0.54f, 0f), new[] { P(0f, 0f), P(0.1f, 0f), P(0.145f, 0.035f), P(0.13f, 0.05f) }, 6, 0f, 360f, 20f);
				if (!b.Middling) return;
				b.Use(Swatch.Soot);
				for (int i = 0; i < 6; i++)
				{
					b.Beam(Round(i * 60f, 0.13f, -0.5f), Round(i * 60f, 0.15f, -0.21f), 0.014f, 0.014f, Round(i * 60f, 1f), 0.003f);
					if (b.Fine) b.Beam(Round(i * 60f, 0.139f, -0.36f), Round(i * 60f + 60f, 0.139f, -0.36f), 0.008f, 0.008f, up, 0f);
				}
				if (!b.Fine) return;
				b.Use(Swatch.Gold);
				for (int i = 0; i < 6; i++) b.Round(Round(i * 60f, 0.198f, -0.22f), Round(i * 60f, 0.198f, -0.36f), 0.004f, 0.016f, 5);
				b.Use(Swatch.Red);
				b.Round(V(0f, -0.54f, 0f), V(0f, -0.74f, 0f), 0.012f, 0.032f, 7);
			});
			list.Add(LightsPart.Lantern, Facing.Adobe, "Pierced Jar", b =>
			{
				// A terracotta jar cut through with triangles.
				Cords(b, -0.17f, 0.075f, 3);
				b.Use(Swatch.Clay);
				b.Lathe(V(0f, -0.46f, 0f), new[] { P(0f, 0f), P(0.07f, 0f), P(0.12f, 0.06f), P(0.145f, 0.14f), P(0.125f, 0.22f), P(0.075f, 0.27f), P(0.085f, 0.3f), P(0.065f, 0.3f), P(0.05f, 0.24f) }, 12, 0f, 360f, 60f);
				b.Mark(MarkKind.Lantern, V(0f, -0.32f, 0f), 1f, new Color32(255, 160, 80, 255));
				b.Use(Swatch.Flame);
				for (int row = 0; row < 3; row++)
				{
					for (int i = 0; i < (b.Fine ? 9 : 4); i++)
					{
						b.Push(V(0f, -0.385f + row * 0.055f, 0f), new Vector3(0f, i * (b.Fine ? 40f : 90f) + row * 20f, 0f));
						float r = row == 1 ? 0.1475f : 0.137f, flip = (row & 1) == 0 ? 1f : -1f;
						b.Extrude(new[] { P(-0.02f, -0.016f * flip), P(0.02f, -0.016f * flip), P(0f, 0.02f * flip) }, r - 0.03f, r, 0f, -1, false);
						b.Pop();
					}
				}
			});
			list.Add(LightsPart.Lantern, Facing.Thatch, "Gourd Lantern Round", b => Gourd(b, false));
			list.Add(LightsPart.Lantern, Facing.Thatch, "Gourd Lantern Waisted", b => Gourd(b, true));
			list.Add(LightsPart.Lantern, Facing.Crystal, "Glowjar", b =>
			{
				// Faerie light under a cork.
				Cords(b, -0.16f, 0.05f, 2);
				b.Use(Surface.Glow);
				b.Lathe(V(0f, -0.43f, 0f), new[] { P(0f, 0f), P(0.075f, 0.005f), P(0.093f, 0.03f), P(0.093f, 0.13f), P(0f, 0.15f) }, 10, 0f, 360f, 60f);
				b.Mark(MarkKind.Magic, V(0f, -0.3f, 0f), 0.8f);
				b.Use(Surface.ClearIce);
				b.Lathe(V(0f, -0.44f, 0f), new[] { P(0f, 0f), P(0.08f, 0f), P(0.097f, 0.025f), P(0.09f, 0.035f) }, 10);
				b.Lathe(V(0f, -0.44f, 0f), new[] { P(0.09f, 0.135f), P(0.096f, 0.15f), P(0.094f, 0.2f), P(0.055f, 0.25f), P(0.058f, 0.27f), P(0.045f, 0.28f) }, 10, 0f, 360f, 60f);
				b.Use(Swatch.Bread);
				b.Round(V(0f, -0.18f, 0f), V(0f, -0.12f, 0f), 0.05f, 0.058f, 8);
			});
			list.Add(LightsPart.Lantern, Facing.Marble, "Lantern Leaf", b =>
			{
				b.Use(Surface.Gilded);
				// Gilded leaves closed round a light like a bud.
				Eye(b, Vector3.zero, 0.03f);
				b.Use(Surface.Glow);
				b.Ball(V(0f, -0.33f, 0f), V(0.055f, 0.1f, 0.055f), 8);
				b.Mark(MarkKind.Magic, V(0f, -0.33f, 0f));
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, -0.17f, 0f), new[] { P(0.075f, 0f), P(0.05f, 0.05f), P(0.015f, 0.08f), P(0.012f, 0.12f), P(0f, 0.12f) }, 8);
				b.Lathe(V(0f, -0.56f, 0f), new[] { P(0f, 0f), P(0.012f, 0.03f), P(0.03f, 0.08f), P(0.01f, 0.1f) }, 8);
				int leaves = b.Fine ? 6 : 4;
				for (int i = 0; i < leaves; i++)
				{
					float a = i * 360f / leaves;
					if (b.Middling) b.Tube(new[] { Round(a, 0.07f, -0.17f), Round(a, 0.115f, -0.28f), Round(a, 0.095f, -0.4f), Round(a, 0.015f, -0.51f) }, 0.007f, 4);
					if (!b.Fine) continue;
					b.Push(Vector3.zero, new Vector3(0f, a, 0f));
					b.Cloth((u, v) =>
					{
						float wide = 0.034f * (float)Math.Sin(Math.PI * (0.06f + 0.94f * v)), out_ = 0.112f - 0.05f * (v - 0.45f) * (v - 0.45f) * 4f;
						return V((u - 0.5f) * 2f * wide, -0.47f + 0.2f * v, out_ + 0.006f * Math.Abs(u - 0.5f));
					}, 2, 4);
					b.Pop();
				}
			});
			list.Add(LightsPart.Lantern, Facing.Coral, "Float Lantern", b =>
			{
				// A fisher's glass float in its net.
				b.Use(Surface.Rope);
				b.Tube(new[] { Vector3.zero, V(0f, -0.16f, 0f) }, 0.009f, 4);
				b.Mark(MarkKind.Magic, V(0f, -0.31f, 0f));
				b.Use(Surface.Glow);
				b.Ball(V(0f, -0.31f, 0f), V(0.14f, 0.14f, 0.14f), 12);
				if (!b.Middling) return;
				b.Use(Surface.Rope);
				int strands = b.Fine ? 6 : 3;
				for (int i = 0; i < strands; i++)
				{
					for (int way = -1; way <= 1; way += 2)
					{
						var path = new List<Vector3>();
						for (int k = 0; k <= 6; k++)
						{
							double t = Math.PI * k / 6.0;
							path.Add(Round(i * 360f / strands + way * k * 15f, (float)Math.Sin(t) * 0.147f, -0.31f + (float)Math.Cos(t) * 0.147f));
						}
						b.Tube(path, 0.005f, 3, null, false);
					}
				}
			});

			list.Add(LightsPart.Cruse, Facing.Any, "Double Cruse", b =>
			{
				// Two leaf-shaped iron pans, the lower one catching what the upper one drips.
				b.Use(Surface.Metal);
				b.Tube(new[] { V(0f, 0f, 0f), V(0f, -0.04f, -0.02f), V(0f, -0.28f, -0.075f), V(0f, -0.4f, -0.08f) }, 0.009f, 4);
				Pan(b, V(0f, -0.4f, 0.02f), 0.085f, 0.05f);
				if (b.Middling) Pan(b, V(0f, -0.3f, 0.02f), 0.07f, 0.04f);
				Oil(b, V(0f, -0.275f, 0.015f), 0.055f);
				Wick(b, V(0f, -0.262f, 0.125f));
				b.Mark(MarkKind.Lantern, V(0f, -0.22f, 0.13f), 0.8f);
			});
			list.Add(LightsPart.FatCup, Facing.Any, "Fat Cup", b =>
			{
				b.Use(Surface.Metal);
				b.Tube(new[] { V(0f, 0f, 0f), V(0f, -0.05f, -0.015f), V(0f, -0.2f, -0.06f), V(0f, -0.3f, -0.075f) }, 0.01f, 4);
				b.Lathe(V(0f, -0.36f, 0f), new[] { P(0f, 0f), P(0.05f, 0.005f), P(0.08f, 0.04f), P(0.088f, 0.1f), P(0.078f, 0.1f), P(0.06f, 0.05f) }, 10);
				Oil(b, V(0f, -0.285f, 0f), 0.076f);
				Wick(b, V(0f, -0.28f, 0.02f), 1.5f);
				b.Mark(MarkKind.Torch, V(0f, -0.2f, 0.02f), 0.7f);
			});
			list.Add(LightsPart.DishLamp, Facing.Any, "Kriseilu Dish", b =>
			{
				// A flat dish with a spout, on a twisted hook.
				b.Use(Surface.Metal);
				var twist = new List<Vector3>();
				int steps = b.Fine ? 16 : 3;
				for (int i = 0; i <= steps; i++) twist.Add(Round(i * 100f, b.Fine && i > 2 && i < 13 ? 0.01f : 0f, -0.3f * i / steps) + V(0f, 0f, -0.09f * i / steps));
				b.Tube(twist, 0.008f, 4);
				Pan(b, V(0f, -0.32f, 0.015f), 0.11f, 0.028f);
				Oil(b, V(0f, -0.302f, 0.01f), 0.09f);
				Wick(b, V(0f, -0.292f, 0.185f), 1.2f);
				b.Mark(MarkKind.Torch, V(0f, -0.24f, 0.18f), 0.7f);
			});
			list.Add(LightsPart.FrogLamp, Facing.Any, "Frog Lamp", b =>
			{
				// The miner's lamp: a closed lens of iron with a wick at its nose and a hook as long as it is wide.
				b.Use(Surface.Metal);
				b.Tube(new[] { V(0f, 0f, 0f), V(0f, -0.03f, 0.02f), V(0f, -0.09f, 0f), V(0f, -0.22f, -0.03f), V(0f, -0.27f, -0.085f), V(0f, -0.305f, -0.085f) }, 0.009f, 4);
				b.Push(V(0f, -0.31f, 0f), default, V(1f, 0.42f, 1.25f));
				b.Ball(Vector3.zero, V(0.09f, 0.09f, 0.09f), 10);
				b.Pop();
				b.Lathe(V(0f, -0.285f, 0.02f), new[] { P(0.035f, 0f), P(0.03f, 0.02f), P(0f, 0.025f) }, 8);
				b.Round(V(0f, -0.31f, 0.1f), V(0f, -0.285f, 0.16f), 0.02f, 0.013f, 6);
				if (b.Fine) b.Tube(new[] { V(0f, -0.25f, -0.095f), V(0f, -0.21f, -0.03f), V(0f, -0.26f, 0.07f) }, 0.006f, 4);
				Wick(b, V(0f, -0.285f, 0.162f));
				b.Mark(MarkKind.Lantern, V(0f, -0.24f, 0.165f), 0.8f);
			});
			list.Add(LightsPart.EmberPan, Facing.Any, "Gledpan", b =>
			{
				b.Use(Surface.Metal);
				Hoop(b, V(0f, -0.3f, 0f), 0.13f, 0.01f);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Vector3.zero, Round(i * 120f, 0.06f, -0.12f), Round(i * 120f, 0.13f, -0.3f) }, 0.007f, 4);
				b.Lathe(V(0f, -0.4f, 0f), new[] { P(0f, 0f), P(0.07f, 0.01f), P(0.115f, 0.05f), P(0.135f, 0.1f), P(0.12f, 0.1f), P(0.09f, 0.05f) }, 10);
				b.Use(Swatch.Ember);
				b.Boulder(V(0f, -0.3f, 0f), V(0.085f, 0.075f, 0.08f), 0.3f, 4);
				if (b.Fine)
				{
					b.Use(Swatch.Soot);
					for (int i = 0; i < 5; i++) b.Boulder(Round(i * 72f, 0.088f, -0.32f), V(0.034f, 0.028f, 0.03f), 0.3f, 2);
				}
				b.Mark(MarkKind.Magic, V(0f, -0.27f, 0f), 0.8f, new Color32(255, 150, 60, 255));
			});
			list.Add(LightsPart.WheelLamp, Facing.Any, "Wheel Lamp", b =>
			{
				// An iron wheel lies level on four chains, a lamp hung inside its spokes.
				b.Use(Surface.Metal);
				b.Lathe(V(0f, -0.36f, 0f), new[] { P(0.3f, 0f), P(0.33f, 0f), P(0.33f, 0.045f), P(0.3f, 0.045f), P(0.3f, 0f) }, 18);
				for (int i = 0; i < (b.Fine ? 6 : 3); i++) b.Beam(Round(i * 60f, 0.05f, -0.34f), Round(i * 60f, 0.31f, -0.34f), 0.018f, 0.018f, up, 0.003f);
				Hoop(b, V(0f, -0.34f, 0f), 0.055f, 0.01f, 10);
				for (int i = 0; i < 4; i++)
				{
					if (b.Fine) b.Chain(V(0f, -0.03f, 0f), Round(i * 90f + 45f, 0.31f, -0.32f), 0f, 0.17f);
					else b.Beam(V(0f, -0.03f, 0f), Round(i * 90f + 45f, 0.31f, -0.32f), 0.012f, 0.012f, up, 0f);
				}
				b.Use(Surface.Metal);
				b.Tube(new[] { V(0f, -0.03f, 0f), V(0f, -0.38f, 0f) }, 0.006f, 4);
				b.Lathe(V(0f, -0.47f, 0f), new[] { P(0f, 0f), P(0.05f, 0.01f), P(0.085f, 0.06f), P(0.075f, 0.06f), P(0f, 0.03f) }, 10);
				Oil(b, V(0f, -0.42f, 0f), 0.07f);
				for (int i = 0; i < 3; i++) Wick(b, Round(i * 120f, 0.055f, -0.415f), 1.1f);
				if (b.Fine) for (int i = 0; i < 6; i++) Candle(b, Round(i * 60f + 30f, 0.315f, -0.32f), 0.09f, 0.015f);
				b.Mark(MarkKind.Lantern, V(0f, -0.34f, 0f), 1.2f);
			});
			list.Add(LightsPart.Polycandelon, Facing.Any, "Polycandelon", b =>
			{
				// A bronze disc cut through like lace, glass cups of oil in its rim.
				b.Use(Swatch.Brass);
				b.Lathe(V(0f, -0.42f, 0f), new[] { P(0.2f, 0f), P(0.255f, 0f), P(0.255f, 0.012f), P(0.2f, 0.012f), P(0.2f, 0f) }, 18);
				Hoop(b, V(0f, -0.414f, 0f), 0.09f, 0.012f, 12);
				for (int i = 0; i < (b.Fine ? 6 : 3); i++) b.Beam(Round(i * 60f, 0f, -0.414f), Round(i * 60f, 0.21f, -0.414f), 0.022f, 0.01f, up, 0.002f);
				for (int i = 0; i < 3; i++)
				{
					if (b.Fine) b.Chain(V(0f, -0.04f, 0f), Round(i * 120f, 0.23f, -0.41f), 0f, 0.08f);
					else b.Beam(V(0f, -0.04f, 0f), Round(i * 120f, 0.23f, -0.41f), 0.01f, 0.01f, up, 0f);
				}
				int cups = b.Middling ? 6 : 3;
				for (int i = 0; i < cups; i++)
				{
					Vector3 at = Round(i * 360f / cups + 30f, 0.228f, -0.52f);
					b.Use(Swatch.Leaf);
					b.Lathe(at, new[] { P(0f, 0f), P(0.012f, 0f), P(0.022f, 0.05f), P(0.036f, 0.13f), P(0.03f, 0.13f), P(0f, 0.1f) }, 8);
					Wick(b, at + V(0f, 0.115f, 0f));
				}
				b.Mark(MarkKind.Lantern, V(0f, -0.33f, 0f), 1.2f);
			});
			list.Add(LightsPart.Kandil, Facing.Any, "Copper Kandil", b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(V(0f, -0.44f, 0f), new[] { P(0f, 0f), P(0.02f, 0.01f), P(0.03f, 0.035f), P(0.1f, 0.08f), P(0.12f, 0.12f), P(0.09f, 0.16f), P(0.04f, 0.185f), P(0.045f, 0.23f), P(0.06f, 0.25f), P(0.02f, 0.29f), P(0.01f, 0.31f), P(0f, 0.31f) }, 12);
				for (int i = 0; i < 3; i++)
				{
					float a = i * 120f;
					b.Use(Swatch.Brass);
					b.Tube(new[] { Round(a, 0.09f, -0.33f), Round(a, 0.16f, -0.31f), Round(a, 0.195f, -0.275f) }, 0.022f, 6, new[] { 1.2f, 1f, 0.8f });
					Wick(b, Round(a, 0.197f, -0.268f), 1.1f);
					b.Use(Swatch.Brass);
					if (b.Middling) b.Tube(new[] { V(0f, -0.02f, 0f), Round(a + 60f, 0.105f, -0.3f) }, 0.004f, 3);
				}
				b.Tube(new[] { Vector3.zero, V(0f, -0.14f, 0f) }, 0.006f, 4);
				b.Mark(MarkKind.Lantern, V(0f, -0.22f, 0f), 1.1f);
			});
			list.Add(LightsPart.Plummet, Facing.Any, "Plummet", b =>
			{
				b.Use(Surface.Metal);
				b.Tube(new[] { Vector3.zero, V(0f, -0.62f, 0f) }, 0.004f, 3);
				b.Lathe(V(0f, -0.68f, 0f), new[] { P(0.04f, 0f), P(0.05f, 0.02f), P(0.03f, 0.05f), P(0.01f, 0.07f) }, 8);
				b.Use(Surface.Glow);
				b.Lathe(V(0f, -0.95f, 0f), new[] { P(0f, 0f), P(0.075f, 0.16f), P(0.085f, 0.21f), P(0.07f, 0.25f), P(0.035f, 0.275f) }, 8, 0f, 360f, 20f);
				b.Mark(MarkKind.Magic, V(0f, -0.76f, 0f), 0.9f, new Color32(225, 236, 255, 255));
			});
			list.Add(LightsPart.Bellglow, Facing.Any, "Bellglow", b =>
			{
				b.Use(Surface.Copper);
				b.Tube(new[] { V(-0.03f, -0.07f, 0f), V(-0.025f, -0.02f, 0f), V(0f, 0f, 0f), V(0.025f, -0.02f, 0f), V(0.03f, -0.07f, 0f) }, 0.01f, 5);
				b.Lathe(V(0f, -0.38f, 0f), new[] { P(0.15f, 0f), P(0.175f, 0f), P(0.165f, 0.03f), P(0.12f, 0.1f), P(0.1f, 0.2f), P(0.085f, 0.28f), P(0.04f, 0.315f), P(0f, 0.32f) }, 14);
				b.Use(Surface.Glow);
				b.Lathe(V(0f, -0.38f, 0f), new[] { P(0f, 0.05f), P(0.15f, 0.004f) }, 14);
				b.Ball(V(0f, -0.4f, 0f), V(0.045f, 0.05f, 0.045f), 8);
				b.Mark(MarkKind.Magic, V(0f, -0.44f, 0f));
				if (!b.Fine) return;
				b.Use(Surface.Moss);
				for (int i = 0; i < 5; i++) b.Ball(Round(i * 75f, 0.1f, -0.16f - 0.02f * i), V(0.04f, 0.025f, 0.03f), 5);
			});
			list.Add(LightsPart.SunkenCage, Facing.Any, "Drowned Lamp", b =>
			{
				// A jar of green light in a cage the weed has taken.
				b.Use(Surface.Glow);
				b.Lathe(V(0f, -0.42f, 0f), new[] { P(0f, 0f), P(0.075f, 0.01f), P(0.09f, 0.1f), P(0.06f, 0.19f), P(0.035f, 0.21f), P(0f, 0.215f) }, 9, 0f, 360f, 60f);
				b.Mark(MarkKind.Magic, V(0f, -0.31f, 0f), 1f, new Color32(110, 255, 150, 255));
				Cage(b, V(0f, -0.45f, 0f), 0.13f, 0.34f, b.Fine ? 8 : 4, 2);
				if (!b.Fine) return;
				b.Use(Swatch.Moss);
				for (int i = 0; i < 7; i++)
				{
					float a = i * 53f, drop = b.Random.Between(0.12f, 0.34f);
					b.Tube(new[] { Round(a, 0.13f, -0.2f - 0.03f * i), Round(a + 8f, 0.15f, -0.3f - drop * 0.4f), Round(a - 5f, 0.14f, -0.32f - drop) }, 0.013f, 3, new[] { 1f, 0.8f, 0.2f });
				}
			});
			list.Add(LightsPart.OrbCage, Facing.Metal, "Lurelight", b =>
			{
				b.Use(Surface.Glow);
				b.Ball(V(0f, -0.3f, 0f), V(0.075f, 0.075f, 0.075f), 10);
				b.Mark(MarkKind.Magic, V(0f, -0.3f, 0f), 1f);
				Cage(b, V(0f, -0.45f, 0f), 0.14f, 0.3f, b.Fine ? 7 : 4, 1, true);
			});
			list.Add(LightsPart.OrbCage, Facing.Log, "Wisp Basket", b =>
			{
				// Bog iron and withies, crooked as whoever wove it.
				b.Use(Surface.Glow);
				b.Ball(V(0.01f, -0.29f, 0f), V(0.055f, 0.055f, 0.055f), 8);
				if (b.Middling) b.Tube(new[] { V(0.01f, -0.27f, 0f), V(-0.02f, -0.2f, 0.02f), V(0.02f, -0.14f, 0f) }, 0.03f, 5, new[] { 1f, 0.55f, 0.05f });
				b.Mark(MarkKind.Magic, V(0f, -0.28f, 0f), 0.9f, new Color32(200, 255, 214, 255));
				b.Use(Surface.Log);
				int bars = b.Fine ? 9 : 5;
				for (int i = 0; i < bars; i++)
				{
					float a = i * 360f / bars + b.Random.Between(-9f, 9f), r = b.Random.Between(0.11f, 0.15f);
					b.Tube(new[] { Round(a, 0.03f, -0.46f), Round(a, r, -0.36f), Round(a + 12f, r * 0.95f, -0.22f), Round(a + 20f, 0.02f, -0.08f) }, 0.009f, 4);
				}
				b.Tube(new[] { V(0f, -0.09f, 0f), Vector3.zero }, 0.012f, 4);
				if (b.Fine) foreach (float y in new[] { -0.38f, -0.33f, -0.2f }) b.Tube(Circle(V(0f, y, 0f), y < -0.35f ? 0.12f : 0.14f, 10), 0.008f, 4, null, false);
			});
		}

		/// <summary>An iron lantern: a base, a bar at every corner, a hipped lid with a vent, a candle inside.</summary>
		private static void IronLantern(PieceBuilder b, int panes, float half)
		{
			float r = half / (float)Math.Cos(Math.PI / panes);
			b.Use(Surface.Metal);
			Eye(b, Vector3.zero, 0.04f);
			b.Mark(MarkKind.Lantern, V(0f, -0.32f, 0f));
			// As many sides as there are panes, on every level.
			void Turned(float y, params Vector2[] profile)
			{
				var rings = new List<Vector3[]>();
				foreach (Vector2 p in profile)
				{
					var ring = new Vector3[panes];
					for (int i = 0; i < panes; i++) ring[i] = Round(360f * i / panes, Math.Max(0.002f, p.x), y + p.y);
					rings.Add(ring);
				}
				b.Loft(rings, true, true, 10f);
			}
			b.Push(Vector3.zero, new Vector3(0f, 180f / panes, 0f));
			b.Use(Surface.Metal);
			Turned(-0.47f, P(r * 0.9f, 0f), P(r * 1.12f, 0.012f), P(r * 1.12f, 0.03f), P(r * 0.98f, 0.045f));
			Turned(-0.21f, P(r * 1.02f, 0f), P(r * 1.24f, 0.015f), P(r * 1.24f, 0.028f), P(r * 0.42f, 0.1f), P(r * 0.42f, 0.13f));
			if (b.Fine) Turned(-0.085f, P(r * 0.55f, 0f), P(r * 0.2f, 0.035f), P(0.012f, 0.05f));
			for (int i = 0; i < panes && b.Middling; i++) b.Beam(Round(360f * i / panes, r * 0.97f, -0.43f), Round(360f * i / panes, r * 0.97f, -0.2f), 0.014f, 0.014f, Round(360f * i / panes, 1f), 0.003f);
			for (int i = 0; i < panes && b.Fine; i++) b.Beam(Round(360f * i / panes, r * 0.97f, -0.32f), Round(360f * (i + 1f) / panes, r * 0.97f, -0.32f), 0.007f, 0.007f, up, 0f);
			// Close by one sees the candle; from farther off the whole inside is light.
			if (!b.Fine)
			{
				b.Use(Swatch.Flame);
				Turned(-0.425f, P(r * 0.74f, 0f), P(r * 0.74f, 0.18f));
			}
			b.Pop();
			if (b.Fine) Candle(b, V(0f, -0.425f, 0f), 0.085f, 0.034f);
		}

		/// <summary>Paper over hoops of split cane, lit from inside, with a dark rim above and below and a tassel.</summary>
		private static void PaperLantern(PieceBuilder b, float middle, float half, float foot)
		{
			b.Use(Surface.Rope);
			b.Tube(new[] { Vector3.zero, V(0f, -0.12f, 0f) }, 0.006f, 4);
			float y = -0.12f - half;
			b.Mark(MarkKind.Lantern, V(0f, y, 0f), 1.1f, new Color32(255, 186, 112, 255));
			b.Use(Swatch.Flame);
			int hoops = b.Fine ? 7 : b.Middling ? 4 : 2;
			// How far out the paper lies at a height, 0 at the foot to 1 at the top.
			Vector2 Paper(float t)
			{
				double a = Math.PI * (t - 0.5) * 0.86;
				float wide = t < 0.5f ? foot + (middle - foot) * 2f * t : middle;
				return P(wide * (float)Math.Cos(a), half * (float)Math.Sin(a) / 0.976f);
			}
			var profile = new List<Vector2>();
			for (int i = 0; i <= hoops; i++)
			{
				profile.Add(Paper(i / (float)hoops));
				if (!b.Fine || i == hoops) continue;
				Vector2 between = Paper((i + 0.5f) / hoops);
				profile.Add(P(between.x * 1.015f, between.y));
			}
			b.Lathe(V(0f, y, 0f), profile.ToArray(), 14, 0f, 360f, 60f);
			if (b.Fine)
			{
				b.Use(Swatch.Red);
				for (int i = 1; i < hoops; i++)
				{
					Vector2 rim = Paper(i / (float)hoops);
					Hoop(b, V(0f, y + rim.y, 0f), rim.x + 0.002f, 0.0045f, 14);
				}
			}
			b.Use(Swatch.Soot);
			float top = Paper(1f).x, bottom = Paper(0f).x;
			b.Lathe(V(0f, y + half - 0.02f, 0f), new[] { P(top * 0.7f, 0f), P(top + 0.012f, 0f), P(top + 0.012f, 0.035f), P(0f, 0.04f) }, 12);
			b.Lathe(V(0f, y - half - 0.015f, 0f), new[] { P(0f, 0f), P(bottom + 0.012f, 0.005f), P(bottom + 0.012f, 0.035f), P(bottom * 0.7f, 0.035f) }, 12);
			if (!b.Fine) return;
			b.Use(Swatch.Red);
			b.Round(V(0f, y - half - 0.01f, 0f), V(0f, y - half - 0.05f, 0f), 0.006f, 0.02f, 6);
			b.Round(V(0f, y - half - 0.05f, 0f), V(0f, y - half - 0.19f, 0f), 0.02f, 0.026f, 6);
		}

		/// <summary>A dried gourd with a burning mouth of cut stars.</summary>
		private static void Gourd(PieceBuilder b, bool waisted)
		{
			Cords(b, -0.13f, 0.03f, 2);
			b.Use(Swatch.Straw);
			Vector2[] profile = waisted
				? new[] { P(0f, 0f), P(0.08f, 0.015f), P(0.13f, 0.08f), P(0.125f, 0.15f), P(0.06f, 0.215f), P(0.075f, 0.27f), P(0.055f, 0.32f), P(0.018f, 0.345f), P(0.014f, 0.38f), P(0f, 0.385f) }
				: new[] { P(0f, 0f), P(0.08f, 0.01f), P(0.14f, 0.07f), P(0.15f, 0.14f), P(0.11f, 0.21f), P(0.05f, 0.26f), P(0.022f, 0.31f), P(0.016f, 0.37f), P(0f, 0.375f) };
			b.Lathe(V(0f, -0.5f, 0f), profile, 12, 0f, 360f, 70f);
			float widest = waisted ? 0.131f : 0.15f;
			b.Mark(MarkKind.Lantern, V(0f, -0.38f, 0f), 0.9f, new Color32(255, 172, 80, 255));
			b.Use(Swatch.Flame);
			for (int i = 0; i < (b.Fine ? 5 : 3); i++)
			{
				b.Push(V(0f, -0.385f, 0f), new Vector3(0f, i * (b.Fine ? 72f : 120f), 0f));
				var star = new List<Vector2>();
				for (int k = 0; k < 10; k++)
				{
					double a = Math.PI * k / 5;
					float r = (k & 1) == 0 ? 0.036f : 0.016f;
					star.Add(P((float)Math.Sin(a) * r, (float)Math.Cos(a) * r));
				}
				b.Extrude(star, widest - 0.03f, widest + 0.001f, 0f, -1, false);
				b.Pop();
				if (!b.Fine) continue;
				foreach (float turn in new[] { 24f, 48f })
				{
					b.Push(V(0f, -0.42f + (turn > 30f ? 0.05f : 0f), 0f), new Vector3(0f, i * 72f + turn, 0f));
					b.Extrude(new[] { P(0f, -0.01f), P(0.01f, 0f), P(0f, 0.01f), P(-0.01f, 0f) }, widest - 0.03f, widest + 0.001f, 0f, -1, false);
					b.Pop();
				}
			}
			if (!b.Fine) return;
			b.Use(Swatch.Leather);
			Hoop(b, V(0f, waisted ? -0.285f : -0.27f, 0f), waisted ? 0.064f : 0.083f, 0.006f, 10);
		}

		/// <summary>Cords from the hook to the neck of something.</summary>
		private static void Cords(PieceBuilder b, float y, float radius, int count)
		{
			b.Use(Surface.Rope);
			if (!b.Middling) count = 1;
			for (int i = 0; i < count; i++) b.Tube(new[] { Vector3.zero, count == 1 ? V(0f, y, 0f) : Round(i * 360f / count + 90f, radius, y) }, 0.005f, 3);
			if (b.Fine) Hoop(b, V(0f, y, 0f), radius + 0.004f, 0.006f, 10);
		}

		/// <summary>An open pan of beaten iron drawn out into a spout towards +z.</summary>
		private static void Pan(PieceBuilder b, Vector3 at, float radius, float deep)
		{
			b.Use(Surface.Metal);
			int sides = b.Fine ? 12 : b.Middling ? 8 : 4;
			var low = new Vector3[sides];
			var high = new Vector3[sides];
			var inner = new Vector3[sides];
			var floor = new Vector3[sides];
			for (int i = 0; i < sides; i++)
			{
				float a = 360f * i / sides, reach = i == 0 ? 1.7f : 1f;
				low[i] = at + Round(a, radius * 0.6f * (i == 0 ? 1.3f : 1f));
				high[i] = at + Round(a, radius * reach, deep * (i == 0 ? 0.85f : 1f));
				inner[i] = at + Round(a, radius * reach * 0.9f, deep * (i == 0 ? 0.8f : 0.94f));
				floor[i] = at + Round(a, radius * 0.55f, deep * 0.25f);
			}
			b.Loft(new List<Vector3[]> { low, high, inner, floor }, true, true, 50f);
		}

		/// <summary>The dark mirror of oil in a lamp.</summary>
		private static void Oil(PieceBuilder b, Vector3 at, float radius)
		{
			if (!b.Fine) return;
			b.Use(Swatch.Bread);
			b.Lathe(at, new[] { P(radius, 0f), P(0f, 0.001f) }, 10);
		}

		/// <summary>Bars from a plate to a crown, bellied, with hoops round them.</summary>
		private static void Cage(PieceBuilder b, Vector3 foot, float radius, float tall, int bars, int hoops, bool scrolls = false)
		{
			b.Use(Surface.Metal);
			b.Lathe(foot, new[] { P(0f, 0f), P(radius * 0.7f, 0f), P(radius * 0.75f, 0.018f), P(0f, 0.02f) }, 10);
			for (int i = 0; i < bars; i++)
			{
				float a = i * 360f / bars;
				b.Tube(new[] { foot + Round(a, radius * 0.68f, 0.015f), foot + Round(a, radius, tall * 0.35f), foot + Round(a, radius * 0.95f, tall * 0.7f), foot + Round(a, 0.02f, tall + 0.04f) }, 0.007f, 4);
				if (!scrolls || !b.Fine) continue;
				b.Push(foot, new Vector3(0f, a, 0f));
				Scroll(b, V(0f, 0f, radius * 0.95f), 0.035f, 180f, -1.1f, 0.006f);
				b.Pop();
			}
			for (int i = 0; i < hoops && b.Middling; i++) Hoop(b, foot + V(0f, tall * (hoops == 1 ? 0.5f : 0.35f + 0.38f * i), 0f), radius * 1.01f, 0.007f, 12);
			b.Tube(new[] { foot + V(0f, tall + 0.03f, 0f), V(0f, 0f, 0f) }, 0.01f, 4);
			Eye(b, V(0f, 0.01f, 0f), 0.025f);
		}
	}
}
