using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	public static partial class BuiltinPieces
	{
		private static void Outside(List<BuiltinPiece> list)
		{
			// The stack climbs outside the wall, centred on it, its face 0.75 m out.
			Add(list, PieceRole.ChimneyFoot, Facing.Stone, "Chimney Foot", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.78f, -1f, Half, 0.78f, 0.12f, 0.92f, 0.04f, -1, Faces.Bottom | Faces.Back);
				b.SolidBetween(-0.78f, -1f, Half, 0.78f, 0.12f, 0.92f);
			});
			Add(list, PieceRole.ChimneyBase, Facing.Stone, "Chimney Stack", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.65f, 0f, Half - 0.02f, 0.65f, High, 0.8f, 0f, -1, Faces.Ends | Faces.Back);
				b.SolidBetween(-0.65f, 0f, Half - 0.02f, 0.65f, High, 0.8f);
				if (b.Level > 1) return;
				b.Use(Surface.StoneTrim);
				int rows = b.Fine ? 8 : 4;
				for (int i = 0; i < rows; i++)
				{
					float y0 = High * i / rows + 0.008f, y1 = High * (i + 1) / rows - 0.008f;
					float w = i % 2 == 0 ? 0.3f : 0.18f, d = i % 2 == 0 ? 0.16f : 0.28f;
					for (int k = -1; k <= 1; k += 2)
					{
						float edge = k * 0.685f;
						b.Box(Math.Min(edge, edge - k * w), y0, 0.835f - d, Math.Max(edge, edge - k * w), y1, 0.835f, 0.022f, -1, Faces.None, true);
					}
				}
			});
			Add(list, PieceRole.ChimneyShaft, Facing.Stone, "Chimney Shaft", 1f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.5f, 0f, -0.02f, 0.5f, 1f, 0.74f, 0f, -1, Faces.Ends);
				b.SolidBetween(-0.5f, 0f, -0.02f, 0.5f, 1f, 0.74f);
				if (!b.Fine) return;
				b.Box(-0.53f, 0.1f, 0.5f, -0.2f, 0.32f, 0.77f, 0.025f, -1, Faces.None, true);
				b.Box(0.24f, 0.55f, 0.48f, 0.53f, 0.78f, 0.77f, 0.025f, -1, Faces.None, true);
				b.Box(-0.53f, 0.62f, -0.05f, -0.24f, 0.86f, 0.2f, 0.025f, -1, Faces.None, true);
			});
			Add(list, PieceRole.ChimneyTop, Facing.Stone, "Chimney Top", 1f, b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.6f, -0.1f, -0.12f, 0.6f, 0.08f, 0.84f, 0.035f, -1);
				b.Box(-0.54f, 0.08f, -0.06f, 0.54f, 0.2f, 0.78f, 0.03f, -1);
				b.Mark(MarkKind.Smoke, new Vector3(0f, 0.6f, 0.36f));
				if (b.Level > 1) return;
				b.Use(Swatch.Clay);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(new Vector3(k * 0.24f, 0.18f, 0.36f), new Vector3(k * 0.24f, 0.55f, 0.36f), 0.15f, 0.12f, 9);
					b.Use(Swatch.Soot);
					b.Round(new Vector3(k * 0.24f, 0.54f, 0.36f), new Vector3(k * 0.24f, 0.555f, 0.36f), 0.09f, 0.09f, 9);
					b.Use(Swatch.Clay);
				}
			});

			Add(list, PieceRole.Steps, Facing.Stone, "Doorstep", 1f, b =>
			{
				b.Use(Surface.StoneTrim);
				float drop = StructureMeasures.Plinth / 3f;
				b.Box(-0.85f, -1f, 0.2f, 0.85f, -drop, 0.56f, 0.03f, -1, Faces.Bottom | Faces.Back);
				b.Box(-1f, -1f, 0.2f, 1f, -drop * 2f, 0.88f, 0.03f, -1, Faces.Bottom | Faces.Back);
				// The way up runs over the noses and on into the ground, for a lot that falls away a little.
				float slope = drop / 0.32f;
				b.Ramp(1f, 0.24f + 0.75f / slope, -0.75f, 0.24f, 0f, 0.3f);
			});

			Add(list, PieceRole.WoodSteps, Facing.Any, "Doorstep Timber", 1f, b =>
			{
				float drop = StructureMeasures.Plinth / 3f;
				b.Use(Surface.Timber);
				b.Box(-0.85f, -drop - 0.07f, 0.2f, 0.85f, -drop, 0.58f, 0.02f, 0, Faces.Back);
				b.Box(-1f, -drop * 2f - 0.07f, 0.52f, 1f, -drop * 2f, 0.9f, 0.02f, 0, Faces.None);
				for (int side = -1; side <= 1; side += 2)
				{
					b.Box(0.74f * side - 0.05f, -0.4f, 0.2f, 0.74f * side + 0.05f, -drop - 0.07f, 0.5f, 0f, 1, Faces.Bottom | Faces.Back | Faces.Top);
					b.Box(0.86f * side - 0.05f, -0.4f, 0.56f, 0.86f * side + 0.05f, -drop * 2f - 0.07f, 0.84f, 0f, 1, Faces.Bottom | Faces.Top);
				}
				float slope = drop / 0.32f;
				b.Ramp(1f, 0.24f + 0.75f / slope, -0.75f, 0.24f, 0f, 0.3f);
			});
			Add(list, PieceRole.RailPost, Facing.Any, "Rail Post", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.065f, 0f, -0.065f, 0.065f, 1.06f, 0.065f, 0.012f, 1, Faces.Bottom, true);
				b.SolidBetween(-0.06f, 0f, -0.06f, 0.06f, 1.05f, 0.06f);
				if (b.Level > 1) return;
				b.Box(-0.085f, 1.05f, -0.085f, 0.085f, 1.1f, 0.085f, 0.015f, 0, Faces.None, true);
			});
			Add(list, PieceRole.Stilt, Facing.Any, "Platform Pole", 1f, b =>
			{
				b.Use(Surface.Log);
				b.Round(new Vector3(0f, -1.9f, 0f), new Vector3(0f, 0f, 0f), 0.13f, 0.11f, b.Sides(9), false, false);
				b.SolidBetween(-0.12f, -1.9f, -0.12f, 0.12f, 0f, 0.12f);
				if (!b.Middling) return;
				b.Use(Surface.Timber);
				b.Box(-0.42f, -0.16f, -0.08f, 0.42f, -0.02f, 0.08f, 0.02f, 0, Faces.None, true);
				for (int side = -1; side <= 1; side += 2) b.Beam(new Vector3(0.05f * side, -0.72f, 0f), new Vector3(0.36f * side, -0.14f, 0f), 0.08f, 0.08f, new Vector3(0f, 0f, 1f));
				b.Use(Surface.Rope);
				b.Round(new Vector3(0f, -0.8f, 0f), new Vector3(0f, -0.66f, 0f), 0.135f, 0.135f, b.Sides(9), true, true);
			});

			Add(list, PieceRole.Deck, Facing.Any, "Deck", 1f, b =>
			{
				b.Use(Surface.Planks);
				b.Quad(new Vector3(-1f, 0f, -0.86f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -0.86f), 0);
				b.Use(Surface.Timber);
				b.Box(-1f, -0.2f, -0.86f, 1f, 0f, 1.02f, 0.02f, 0, Faces.Top, true);
				b.SolidBetween(-1f, -0.3f, -1f, 1f, 0f, 1f);
				b.Use(Surface.Stone);
				b.Box(-0.97f, -1f, -0.8f, 0.97f, -0.18f, 0.94f, 0f, -1, Faces.Ends);
			});
			Add(list, PieceRole.DeckPost, Facing.Any, "Porch Post", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.09f, 0f, -0.09f, 0.09f, 2.62f, 0.09f, 0.022f, 1, Faces.Bottom, true);
				b.SolidBetween(-0.09f, 0f, -0.09f, 0.09f, 2.6f, 0.09f);
				if (!b.Middling) return;
				b.Box(-0.13f, 0f, -0.13f, 0.13f, 0.2f, 0.13f, 0.02f, 1, Faces.Bottom, true);
				b.Beam(new Vector3(0f, 2.0f, -0.05f), new Vector3(0f, 2.5f, -0.5f), 0.09f, 0.1f, new Vector3(0f, 1f, 0f));
			});
			Add(list, PieceRole.DeckRail, Facing.Any, "Porch Rail", 1f, b =>
			{
				Balustrade(b, -0.98f, 0.98f, 0f, 0.95f, false);
				b.SolidBetween(-1f, 0f, -0.05f, 1f, 1f, 0.05f);
			});

			foreach (Facing facing in RoofCovers)
			{
				Facing f = facing;
				string n = f == Facing.Ice ? "Snow" : facing.ToString();
				Add(list, PieceRole.PorchRoof, f, $"Porch Roof {n}", 1f, b => SmallGable(b, f, 1.28f, 2.3f, 2.62f, 0.72f, true));
				Add(list, PieceRole.Canopy, f, $"Canopy {n}", 1f, b =>
				{
					SmallGable(b, f, 1.12f, 1.15f, 2.62f, 0.62f, false);
					if (b.Level > 1) return;
					b.Use(Surface.Timber);
					for (int k = -1; k <= 1; k += 2)
					{
						b.Beam(new Vector3(k * 0.88f, 2f, Half + 0.05f), new Vector3(k * 0.88f, 2.6f, 0.85f), 0.1f, 0.12f, new Vector3(0f, 1f, 0f));
						b.Box(k * 0.88f - 0.06f, 1.9f, Half - 0.02f, k * 0.88f + 0.06f, 2.7f, Half + 0.1f, 0.02f, 1, Faces.Back, true);
					}
				});
				Add(list, PieceRole.VerandaRoof, f, $"Veranda Roof {n}", 1f, b =>
				{
					Surface top = CoverSurface(f);
					float y0 = 3.1f, y1 = 2.72f, z1 = 2.3f;
					b.Use(top);
					float t = f != Facing.Shingle ? 0.18f : 0.09f;
					int courses = f != Facing.Shingle || b.Level > 1 ? 1 : 6;
					for (int i = 0; i < courses; i++)
					{
						float a = i / (float)courses, c = (i + 1f) / courses;
						float za = 0.1f + (z1 - 0.1f) * a, zc = 0.1f + (z1 - 0.1f) * c;
						float ya = y0 + (y1 - y0) * a, yc = y0 + (y1 - y0) * c;
						float lift = courses > 1 ? 0.045f : 0f;
						b.Quad(new Vector3(1f, yc + t + lift, zc), new Vector3(1f, ya + t, za), new Vector3(-1f, ya + t, za), new Vector3(-1f, yc + t + lift, zc));
						b.Quad(new Vector3(1f, yc + (i == courses - 1 ? 0f : t), zc), new Vector3(1f, yc + t + lift, zc), new Vector3(-1f, yc + t + lift, zc), new Vector3(-1f, yc + (i == courses - 1 ? 0f : t), zc));
					}
					// The ends show at the last bay.
					for (int k = -1; k <= 1; k += 2)
					{
						var a = new Vector3(k, y0, 0.1f);
						var c = new Vector3(k, y0 + t, 0.1f);
						var d = new Vector3(k, y1 + t + 0.03f, z1);
						var e = new Vector3(k, y1, z1);
						if (k > 0) b.Quad(a, c, d, e);
						else b.Quad(e, d, c, a);
					}
					b.Use(Surface.Planks);
					b.Quad(new Vector3(-1f, y1, z1), new Vector3(-1f, y0, 0.1f), new Vector3(1f, y0, 0.1f), new Vector3(1f, y1, z1));
					b.Use(Surface.Timber);
					b.Box(-1f, y1 - 0.16f, 1.8f, 1f, y1 + 0.08f, 1.96f, 0.02f, 0, Faces.Sides, true);
					if (!b.Middling) return;
					for (int k = 0; k < 2; k++)
					{
						float x = -0.5f + k;
						b.Beam(new Vector3(x, y0 - 0.07f, 0.12f), new Vector3(x, y1 - 0.07f, z1 - 0.05f), 0.09f, 0.12f, new Vector3(0f, 1f, 0f), 0.012f, Faces.Top);
					}
				});
			}

			Add(list, PieceRole.Balcony, Facing.Any, "Balcony", 1f, b =>
			{
				const float reach = 1.35f;
				b.Use(Surface.Planks);
				b.Quad(new Vector3(-1f, 0f, Half), new Vector3(-1f, 0f, reach), new Vector3(1f, 0f, reach), new Vector3(1f, 0f, Half), 0);
				b.Use(Surface.Timber);
				b.Box(-1f, -0.14f, Half, 1f, 0f, reach + 0.03f, 0.02f, 0, Faces.Top | Faces.Back, true);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.82f - 0.08f, -0.3f, 0.05f, k * 0.82f + 0.08f, -0.13f, reach + 0.1f, 0.025f, 2, Faces.Back, true);
					if (b.Middling) b.Beam(new Vector3(k * 0.82f, -1.1f, Half + 0.04f), new Vector3(k * 0.82f, -0.26f, 0.95f), 0.13f, 0.14f, new Vector3(0f, 1f, 0f));
				}
				Balustrade(b, -0.95f, 0.95f, reach - 0.05f, 1.02f, true);
				b.SolidBetween(-1f, -0.14f, Half, 1f, 0f, reach);
				b.SolidBetween(-1f, 0f, reach - 0.1f, 1f, 1.05f, reach);
				for (int k = -1; k <= 1; k += 2)
				{
					b.SolidBetween(k * 0.95f - 0.05f, 0f, Half, k * 0.95f + 0.05f, 1.05f, reach);
					b.Use(Surface.Timber);
					b.Box(k * 0.95f - 0.05f, 0.95f, Half, k * 0.95f + 0.05f, 1.02f, reach - 0.05f, 0.018f, 2, Faces.Front | Faces.Back, true);
					if (!b.Middling) continue;
					b.Box(k * 0.95f - 0.03f, 0.08f, Half, k * 0.95f + 0.03f, 0.14f, reach - 0.05f, 0.01f, 2, Faces.Front | Faces.Back, true);
					int bars = b.Fine ? 6 : 3;
					for (int i = 0; i < bars; i++)
					{
						float z = Half + (i + 0.5f) * (reach - 0.1f - Half) / bars;
						b.Box(k * 0.95f - 0.025f, 0.13f, z - 0.025f, k * 0.95f + 0.025f, 0.96f, z + 0.025f, 0f, 1, Faces.Ends, true);
					}
				}
			});

			Add(list, PieceRole.Awning, Facing.Any, "Awning", 1f, b =>
			{
				if (b.Level > 1) return;
				int stripes = 6;
				for (int i = 0; i < stripes; i++)
				{
					b.Use(i % 2 == 0 ? Swatch.Red : Swatch.Cream);
					float x0 = -0.96f + 1.92f * i / stripes, x1 = -0.96f + 1.92f * (i + 1) / stripes;
					var a = new Vector3(x0, 2.85f, Half + 0.02f);
					var c = new Vector3(x1, 2.85f, Half + 0.02f);
					var d = new Vector3(x1, 2.42f, 1.05f);
					var e = new Vector3(x0, 2.42f, 1.05f);
					b.Quad(d, c, a, e);
					b.Quad(e, a, c, d);
					// The hem, cut in a point.
					var tip = new Vector3((x0 + x1) * 0.5f, 2.2f, 1.06f);
					b.Triangle(tip, d, e);
					b.Triangle(e, d, tip);
				}
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(new Vector3(k * 0.92f, 2.4f, Half), new Vector3(k * 0.92f, 2.4f, 1.03f), 0.05f, 0.05f, new Vector3(0f, 1f, 0f), 0.01f);
				}
				b.Box(-0.96f, 2.38f, 1f, 0.96f, 2.43f, 1.05f, 0.01f, 0, Faces.None, true);
			});
			Add(list, PieceRole.HangingSign, Facing.Any, "Hanging Sign", 1f, b =>
			{
				if (b.Level > 1) return;
				b.Use(Swatch.Iron);
				b.Beam(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 0.3f, 0.95f), 0.04f, 0.05f, new Vector3(0f, 1f, 0f), 0.01f);
				b.Beam(new Vector3(0f, -0.05f, 0f), new Vector3(0f, 0.28f, 0.5f), 0.03f, 0.03f, new Vector3(0f, 1f, 0f), 0f);
				b.Box(-0.01f, 0.18f, 0.28f, 0.01f, 0.28f, 0.3f);
				b.Box(-0.01f, 0.18f, 0.78f, 0.01f, 0.28f, 0.8f);
				b.Use(Surface.Furniture);
				b.Box(-0.03f, -0.34f, 0.2f, 0.03f, 0.19f, 0.88f, 0.02f, 2, Faces.None, true);
				b.Use(Swatch.Gold);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(new Vector3(k * 0.028f, -0.07f, 0.54f), new Vector3(k * 0.045f, -0.07f, 0.54f), 0.15f, 0.13f, 10);
				}
			});
			Add(list, PieceRole.FlowerBox, Facing.Any, "Flower Box", 1f, b =>
			{
				if (b.Level > 1) return;
				b.Use(Surface.Furniture);
				b.Box(-0.5f, 0.68f, 0.2f, 0.5f, 0.87f, 0.45f, 0.015f, 0, Faces.Top, true);
				b.Use(Swatch.Earth);
				b.Quad(new Vector3(-0.48f, 0.84f, 0.22f), new Vector3(-0.48f, 0.84f, 0.43f), new Vector3(0.48f, 0.84f, 0.43f), new Vector3(0.48f, 0.84f, 0.22f));
				StructureRandom random = b.Random;
				int bunches = b.Fine ? 9 : 5;
				for (int i = 0; i < bunches; i++)
				{
					float x = -0.42f + 0.84f * i / (bunches - 1f), z = random.Between(0.27f, 0.42f), y = 0.88f + random.Between(0f, 0.05f);
					b.Use(Swatch.Leaf);
					b.Block(new Vector3(x, y, z), new Vector3(0.07f, 0.03f, 0f), new Vector3(-0.03f, 0.07f, 0f), new Vector3(0f, 0.02f, 0.06f), 0.03f, -1, Faces.None, true);
					if (!b.Fine) continue;
					b.Use(random.Pick(Swatch.FlowerPink, Swatch.FlowerWhite, Swatch.FlowerYellow, Swatch.Red));
					b.Block(new Vector3(x + random.Between(-0.03f, 0.03f), y + 0.08f, z + 0.03f), new Vector3(0.035f, 0f, 0f), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 0.035f), 0.015f, -1, Faces.None, true);
					b.Block(new Vector3(x + random.Between(-0.06f, 0.06f), y - 0.03f, 0.46f), new Vector3(0.03f, 0f, 0f), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 0.03f), 0.014f, -1, Faces.None, true);
				}
			});
			Add(list, PieceRole.WallLantern, Facing.Any, "Wall Lantern", 1f, b =>
			{
				if (b.Level > 1) return;
				b.Use(Swatch.Iron);
				b.Beam(new Vector3(0f, 0.2f, -0.02f), new Vector3(0f, 0.2f, 0.24f), 0.03f, 0.04f, new Vector3(0f, 1f, 0f), 0f);
				b.Box(-0.09f, 0.1f, 0.13f, 0.09f, 0.14f, 0.31f, 0.015f);
				b.Box(-0.08f, -0.17f, 0.14f, 0.08f, -0.14f, 0.3f, 0.01f);
				for (int i = 0; i < 4; i++)
				{
					float x = i % 2 == 0 ? -0.07f : 0.07f, z = i < 2 ? 0.15f : 0.29f;
					b.Box(x - 0.01f, -0.15f, z - 0.01f, x + 0.01f, 0.11f, z + 0.01f);
				}
				b.Mark(MarkKind.Lantern, new Vector3(0f, -0.02f, 0.22f));
				b.Use(Swatch.Flame);
				b.Box(-0.055f, -0.14f, 0.165f, 0.055f, 0.08f, 0.275f, 0.02f);
			});

			Add(list, PieceRole.Fence, Facing.Any, "Fence", 1f, b =>
			{
				b.Use(Surface.Furniture);
				b.SolidBetween(-1f, 0f, -0.06f, 1f, 1f, 0.06f);
				b.Box(-1f, 0.28f, -0.03f, 1f, 0.36f, 0.03f, 0.01f, 0, Faces.Sides, true);
				b.Box(-1f, 0.72f, -0.03f, 1f, 0.8f, 0.03f, 0.01f, 0, Faces.Sides, true);
				if (b.Level > 1) return;
				for (int i = 0; i < 7; i++)
				{
					float x = -0.86f + i * 0.285f, top = 0.94f + b.Random.Between(-0.03f, 0.03f);
					b.Box(x - 0.06f, 0.08f, 0.03f, x + 0.06f, top, 0.06f, 0.01f, 1, Faces.None, true);
				}
			});
			Add(list, PieceRole.FencePost, Facing.Any, "Fence Post", 1f, b =>
			{
				b.Use(Surface.Furniture);
				b.Box(-0.08f, -0.4f, -0.08f, 0.08f, 1.05f, 0.08f, 0.025f, 1, Faces.Bottom, true);
			});
			Add(list, PieceRole.FenceGate, Facing.Any, "Fence Gate", 1f, b =>
			{
				if (b.Level > 1) return;
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.92f - 0.07f, 0f, -0.07f, k * 0.92f + 0.07f, 2.35f, 0.07f, 0.02f, 1, Faces.Bottom, true);
					b.SolidBetween(k * 0.92f - 0.08f, 0f, -0.07f, k * 0.92f + 0.08f, 2.3f, 0.07f);
				}
				b.Box(-1.12f, 2.32f, -0.09f, 1.12f, 2.46f, 0.09f, 0.025f, 0, Faces.None, true);
				// The gate stands open into the yard.
				b.SolidBetween(-0.88f, 0.1f, -1.1f, -0.8f, 0.95f, -0.1f);
				for (int i = 0; i < 5; i++)
				{
					float z = -0.18f - i * 0.18f;
					b.Box(-0.87f, 0.1f, z - 0.06f, -0.84f, 0.95f, z + 0.06f, 0.01f, 1, Faces.None, true);
				}
				b.Box(-0.84f, 0.26f, -1.02f, -0.8f, 0.34f, -0.06f, 0.01f, 2, Faces.None, true);
				b.Box(-0.84f, 0.7f, -1.02f, -0.8f, 0.78f, -0.06f, 0.01f, 2, Faces.None, true);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				Add(list, PieceRole.PathStone, Facing.Stone, $"Path Stone {i + 1}", 1f, b =>
				{
					b.Use(Surface.StoneTrim);
					float w = 0.42f + 0.06f * look, d = 0.32f - 0.03f * look;
					b.Box(-w, -0.1f, -d, w, 0.045f, d, 0.04f, -1, Faces.Bottom, true);
				});
			}
			Add(list, PieceRole.Bell, Facing.Any, "Bell", 1f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-1.9f, -0.42f, -0.12f, 1.9f, -0.2f, 0.12f, 0.03f, 0, Faces.Sides, true);
				b.Use(Swatch.Brass);
				b.Round(new Vector3(0f, -0.5f, 0f), new Vector3(0f, -0.62f, 0f), 0.12f, 0.24f, 12);
				b.Round(new Vector3(0f, -0.62f, 0f), new Vector3(0f, -1.05f, 0f), 0.24f, 0.32f, 12, false, false);
				b.Round(new Vector3(0f, -1.05f, 0f), new Vector3(0f, -1.18f, 0f), 0.32f, 0.42f, 12, false);
				b.Use(Swatch.Iron);
				b.Round(new Vector3(0f, -1.1f, 0f), new Vector3(0f, -1.3f, 0f), 0.04f, 0.07f, 7);
				b.Round(new Vector3(0f, -0.3f, 0f), new Vector3(0f, -0.52f, 0f), 0.06f, 0.06f, 6);
			});
		}

		/// <summary>A little gabled roof standing out from a wall over a door.</summary>
		private static void SmallGable(PieceBuilder b, Facing cover, float half, float reach, float eave, float rise, bool beams)
		{
			bool thatch = cover != Facing.Shingle;
			Surface top = CoverSurface(cover);
			float t = thatch ? 0.18f : 0.08f;
			for (int k = -1; k <= 1; k += 2)
			{
				float length = (float)Math.Sqrt(half * half + rise * rise);
				var down = new Vector3(k * half / length, -rise / length, 0f);
				var up = new Vector3(k * rise / length, half / length, 0f);
				int courses = thatch || b.Level > 1 ? 1 : 5;
				b.Use(top);
				for (int i = 0; i < courses; i++)
				{
					float c0 = length * i / courses, c1 = length * (i + 1) / courses + (courses > 1 ? 0.03f : 0f);
					Vector3 middle = new Vector3(0f, eave + rise, (reach + 0.02f) * 0.5f) + down * ((c0 + c1) * 0.5f) + up * (t * 0.5f + (courses > 1 ? 0.012f : 0f));
					Vector3 tilt = courses > 1 ? (down + up * 0.09f) : down;
					Vector3 tiltUp = courses > 1 ? (up - down * 0.09f) : up;
					b.Block(middle, tilt * ((c1 - c0) * 0.5f), tiltUp * (t * 0.5f), new Vector3(0f, 0f, (reach - 0.02f) * 0.5f), thatch ? 0.05f : 0.015f, 2, i == 0 ? Faces.Back : Faces.Back | Faces.Left, true);
				}
				b.Use(Surface.Planks);
				var a0 = new Vector3(0f, eave + rise, 0.05f);
				var a1 = new Vector3(0f, eave + rise, reach);
				Vector3 e0 = a0 + down * length, e1 = a1 + down * length;
				if (k > 0) b.Quad(a0, e0, e1, a1);
				else b.Quad(a1, e1, e0, a0);
				if (b.Level > 1) continue;
				b.Use(Surface.Timber);
				b.Beam(a1 + down * (length + 0.02f) - up * 0.04f + new Vector3(0f, 0f, 0.02f), a1 - up * 0.02f + new Vector3(0f, 0f, 0.02f), 0.06f, 0.18f, up, 0.014f);
			}
			if (b.Middling)
			{
				b.Use(top);
				b.Round(new Vector3(0f, eave + rise + t, 0.03f), new Vector3(0f, eave + rise + t, reach + 0.05f), 0.09f, 0.09f, 8);
				b.Use(Surface.Plaster);
				float z = reach - 0.16f;
				b.Triangle(new Vector3(half * 0.92f, eave + 0.04f, z), new Vector3(0f, eave + rise * 0.98f, z), new Vector3(-half * 0.92f, eave + 0.04f, z));
			}
			if (!beams || b.Level > 1) return;
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(k * 0.9f - 0.08f, eave - 0.18f, 0.02f, k * 0.9f + 0.08f, eave, reach - 0.05f, 0.02f, 2, Faces.Back, true);
			}
			b.Box(-half + 0.12f, eave - 0.14f, reach - 0.5f, half - 0.12f, eave + 0.04f, reach - 0.34f, 0.02f, 0, Faces.None, true);
			b.Box(-0.06f, eave, reach - 0.2f, 0.06f, eave + rise - 0.05f, reach - 0.08f, 0.015f, 1, Faces.Ends, true);
		}
	}
}
