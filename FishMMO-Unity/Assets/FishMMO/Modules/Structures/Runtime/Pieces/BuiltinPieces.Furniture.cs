using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	public static partial class BuiltinPieces
	{
		private static void Furniture(List<BuiltinPiece> list)
		{
			void Thing(PieceRole role, string name, float w, float h, float d, Action<PieceBuilder> build, bool solid = true, float weight = 1f)
			{
				Add(list, role, Facing.Any, name, weight, b =>
				{
					if (solid) b.SolidBetween(-w * 0.5f, 0f, 0f, w * 0.5f, h, d);
					// Nobody sees a chair from across the valley.
					if (b.Level < 2) build(b);
				});
			}

			void Wood(PieceBuilder b, float x0, float y0, float z0, float x1, float y1, float z1, int grain = 0, float bevel = 0.015f)
			{
				b.Use(Surface.Furniture);
				b.Box(x0, y0, z0, x1, y1, z1, bevel, grain, Faces.None, true);
			}

			void Legs(PieceBuilder b, float x0, float z0, float x1, float z1, float h, float r)
			{
				Wood(b, x0, 0f, z0, x0 + r, h, z0 + r, 1);
				Wood(b, x1 - r, 0f, z0, x1, h, z0 + r, 1);
				Wood(b, x0, 0f, z1 - r, x0 + r, h, z1, 1);
				Wood(b, x1 - r, 0f, z1 - r, x1, h, z1, 1);
			}

			Thing(PieceRole.Hearth, "Hearth", 1.7f, 2.98f, 0.62f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.85f, 0f, 0f, -0.5f, 1.25f, 0.62f, 0.03f, -1, Faces.Bottom | Faces.Back);
				b.Box(0.5f, 0f, 0f, 0.85f, 1.25f, 0.62f, 0.03f, -1, Faces.Bottom | Faces.Back);
				b.Box(-0.62f, 1.45f, 0f, 0.62f, 2.98f, 0.45f, 0.03f, -1, Faces.Bottom | Faces.Back | Faces.Top);
				b.Use(Swatch.Soot);
				b.Quad(new Vector3(0.5f, 0f, 0.03f), new Vector3(0.5f, 1.25f, 0.03f), new Vector3(-0.5f, 1.25f, 0.03f), new Vector3(-0.5f, 0f, 0.03f));
				b.Use(Surface.StoneTrim);
				b.Box(-0.95f, 0f, 0f, 0.95f, 0.07f, 0.95f, 0.025f, -1, Faces.Bottom);
				b.Use(Surface.Timber);
				b.Box(-0.98f, 1.23f, 0f, 0.98f, 1.46f, 0.72f, 0.03f, 0, Faces.Back, true);
				b.Use(Surface.Log);
				b.Round(new Vector3(-0.32f, 0.16f, 0.2f), new Vector3(0.32f, 0.16f, 0.28f), 0.08f, 0.07f, 7);
				b.Round(new Vector3(-0.28f, 0.16f, 0.42f), new Vector3(0.3f, 0.16f, 0.36f), 0.075f, 0.07f, 7);
				b.Round(new Vector3(-0.24f, 0.29f, 0.36f), new Vector3(0.24f, 0.29f, 0.24f), 0.07f, 0.06f, 7);
				b.Mark(MarkKind.Fire, new Vector3(0f, 0.45f, 0.32f), 0.8f);
				b.Use(Swatch.Ember);
				b.Box(-0.34f, 0.07f, 0.14f, 0.34f, 0.12f, 0.48f, 0.02f);
				b.Use(Swatch.Flame);
				for (int i = 0; i < 4; i++)
				{
					float x = -0.2f + i * 0.13f;
					b.Round(new Vector3(x, 0.3f, 0.3f), new Vector3(x + 0.03f, 0.55f + 0.1f * (i % 2), 0.3f), 0.075f, 0.005f, 5, false, false);
				}
			});

			void BedOf(PieceBuilder b, float w)
			{
				float h = w * 0.5f;
				Wood(b, -h, 0f, 0f, -h + 0.1f, 1.15f, 0.1f, 1);
				Wood(b, h - 0.1f, 0f, 0f, h, 1.15f, 0.1f, 1);
				Wood(b, -h + 0.08f, 0.3f, 0.02f, h - 0.08f, 1.02f, 0.08f);
				Wood(b, -h, 0f, 2.02f, -h + 0.1f, 0.68f, 2.12f, 1);
				Wood(b, h - 0.1f, 0f, 2.02f, h, 0.68f, 2.12f, 1);
				Wood(b, -h + 0.08f, 0.2f, 2.04f, h - 0.08f, 0.6f, 2.1f);
				Wood(b, -h + 0.01f, 0.2f, 0.08f, -h + 0.07f, 0.42f, 2.04f, 2);
				Wood(b, h - 0.07f, 0.2f, 0.08f, h - 0.01f, 0.42f, 2.04f, 2);
				b.Use(Swatch.Linen);
				b.Box(-h + 0.08f, 0.3f, 0.09f, h - 0.08f, 0.54f, 2.03f, 0.06f);
				int pillows = w > 1.3f ? 2 : 1;
				for (int i = 0; i < pillows; i++)
				{
					float x = pillows == 1 ? 0f : -0.36f + 0.72f * i;
					b.Box(x - 0.3f, 0.52f, 0.14f, x + 0.3f, 0.66f, 0.52f, 0.06f);
				}
			}
			Thing(PieceRole.Bed, "Bed", 1.1f, 0.62f, 2.15f, b =>
			{
				BedOf(b, 1.1f);
				b.Use(Swatch.Blue);
				b.Box(-0.52f, 0.42f, 0.72f, 0.52f, 0.6f, 2.035f, 0.05f);
			});
			Thing(PieceRole.Bed, "Bed Green", 1.1f, 0.62f, 2.15f, b =>
			{
				BedOf(b, 1.1f);
				b.Use(Swatch.Green);
				b.Box(-0.52f, 0.42f, 0.72f, 0.52f, 0.6f, 2.035f, 0.05f);
			});
			Thing(PieceRole.DoubleBed, "Double Bed", 1.75f, 0.62f, 2.15f, b =>
			{
				BedOf(b, 1.75f);
				b.Use(Swatch.Red);
				b.Box(-0.84f, 0.42f, 0.72f, 0.84f, 0.61f, 2.035f, 0.05f);
				b.Use(Swatch.Cream);
				b.Box(-0.845f, 0.5f, 0.68f, 0.845f, 0.625f, 0.86f, 0.04f);
			});

			void Plate(PieceBuilder b, float x, float y, float z)
			{
				b.Use(Swatch.Clay);
				b.Round(new Vector3(x, y, z), new Vector3(x, y + 0.025f, z), 0.1f, 0.13f, 9, false);
			}
			void Mug(PieceBuilder b, float x, float y, float z)
			{
				b.Use(Swatch.Steel);
				b.Round(new Vector3(x, y, z), new Vector3(x, y + 0.13f, z), 0.05f, 0.045f, 7);
			}
			void CandleOn(PieceBuilder b, float x, float y, float z)
			{
				b.Use(Swatch.Brass);
				b.Round(new Vector3(x, y, z), new Vector3(x, y + 0.03f, z), 0.07f, 0.05f, 8);
				b.Use(Swatch.Wax);
				b.Round(new Vector3(x, y + 0.03f, z), new Vector3(x, y + 0.18f, z), 0.028f, 0.025f, 7);
				b.Use(Swatch.Flame);
				b.Round(new Vector3(x, y + 0.18f, z), new Vector3(x, y + 0.25f, z), 0.016f, 0.002f, 5);
			}

			Thing(PieceRole.Table, "Table", 1.5f, 0.78f, 0.9f, b =>
			{
				Wood(b, -0.75f, 0.7f, 0f, 0.75f, 0.78f, 0.9f, 0, 0.02f);
				Legs(b, -0.66f, 0.08f, 0.66f, 0.82f, 0.7f, 0.09f);
				Wood(b, -0.62f, 0.58f, 0.1f, 0.62f, 0.7f, 0.15f);
				Wood(b, -0.62f, 0.58f, 0.75f, 0.62f, 0.7f, 0.8f);
				if (!b.Fine) return;
				Plate(b, -0.4f, 0.78f, 0.25f);
				Plate(b, 0.35f, 0.78f, 0.65f);
				Mug(b, -0.18f, 0.78f, 0.22f);
				CandleOn(b, 0f, 0.78f, 0.47f);
				b.Use(Swatch.Bread);
				b.Block(new Vector3(0.38f, 0.83f, 0.27f), new Vector3(0.14f, 0f, 0.03f), new Vector3(0f, 0.06f, 0f), new Vector3(-0.02f, 0f, 0.08f), 0.04f, -1, Faces.Bottom, true);
			});
			Thing(PieceRole.LongTable, "Long Table", 2.8f, 0.78f, 0.95f, b =>
			{
				Wood(b, -1.4f, 0.69f, 0f, 1.4f, 0.78f, 0.95f, 0, 0.02f);
				for (int k = -1; k <= 1; k++)
				{
					Wood(b, k * 1.1f - 0.06f, 0f, 0.14f, k * 1.1f + 0.06f, 0.69f, 0.81f, 1);
					Wood(b, k * 1.1f - 0.08f, 0f, 0.06f, k * 1.1f + 0.08f, 0.09f, 0.89f, 2);
				}
				Wood(b, -1.1f, 0.3f, 0.44f, 1.1f, 0.4f, 0.51f);
				if (!b.Fine) return;
				for (int i = 0; i < 4; i++)
				{
					Plate(b, -1.05f + i * 0.7f, 0.78f, i % 2 == 0 ? 0.22f : 0.72f);
					Mug(b, -0.85f + i * 0.7f, 0.78f, i % 2 == 0 ? 0.26f : 0.68f);
				}
				CandleOn(b, -0.35f, 0.78f, 0.48f);
				CandleOn(b, 0.75f, 0.78f, 0.48f);
			});
			Thing(PieceRole.Chair, "Chair", 0.46f, 0.5f, 0.46f, b =>
			{
				Wood(b, -0.23f, 0.43f, 0f, 0.23f, 0.49f, 0.46f);
				Legs(b, -0.22f, 0.01f, 0.22f, 0.45f, 0.43f, 0.055f);
				Wood(b, -0.22f, 0.45f, 0.01f, -0.165f, 1.02f, 0.06f, 1);
				Wood(b, 0.165f, 0.45f, 0.01f, 0.22f, 1.02f, 0.06f, 1);
				Wood(b, -0.2f, 0.84f, 0.015f, 0.2f, 0.98f, 0.055f);
				Wood(b, -0.2f, 0.62f, 0.02f, 0.2f, 0.7f, 0.05f);
			});
			Thing(PieceRole.Stool, "Stool", 0.4f, 0.48f, 0.4f, b =>
			{
				b.Use(Surface.Furniture);
				b.Round(new Vector3(0f, 0.42f, 0.2f), new Vector3(0f, 0.48f, 0.2f), 0.19f, 0.2f, 10);
				for (int i = 0; i < 3; i++)
				{
					double a = i * Math.PI * 2 / 3;
					var foot = new Vector3((float)Math.Cos(a) * 0.17f, 0f, 0.2f + (float)Math.Sin(a) * 0.17f);
					var head = new Vector3((float)Math.Cos(a) * 0.09f, 0.43f, 0.2f + (float)Math.Sin(a) * 0.09f);
					b.Round(foot, head, 0.028f, 0.034f, 6);
				}
			}, false);
			Thing(PieceRole.Bench, "Bench", 1.6f, 0.46f, 0.36f, b =>
			{
				Wood(b, -0.8f, 0.4f, 0f, 0.8f, 0.47f, 0.36f);
				Wood(b, -0.66f, 0f, 0.03f, -0.58f, 0.4f, 0.33f, 1);
				Wood(b, 0.58f, 0f, 0.03f, 0.66f, 0.4f, 0.33f, 1);
				Wood(b, -0.6f, 0.16f, 0.15f, 0.6f, 0.23f, 0.2f);
			});
			Thing(PieceRole.Chest, "Chest", 1f, 0.62f, 0.55f, b =>
			{
				Wood(b, -0.5f, 0f, 0f, 0.5f, 0.42f, 0.55f, 0, 0.02f);
				Wood(b, -0.52f, 0.42f, -0.01f, 0.52f, 0.54f, 0.57f, 0, 0.03f);
				Wood(b, -0.5f, 0.54f, 0.07f, 0.5f, 0.62f, 0.49f, 0, 0.04f);
				b.Use(Swatch.Iron);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.34f - 0.035f, 0f, -0.015f, k * 0.34f + 0.035f, 0.555f, 0.585f, 0.008f);
				}
				b.Use(Swatch.Brass);
				b.Box(-0.06f, 0.33f, 0.55f, 0.06f, 0.47f, 0.59f, 0.012f);
			});
			Thing(PieceRole.Wardrobe, "Wardrobe", 1.3f, 2.1f, 0.6f, b =>
			{
				Wood(b, -0.62f, 0.08f, 0f, 0.62f, 2f, 0.55f, 1, 0.02f);
				Wood(b, -0.67f, 2f, 0f, 0.67f, 2.12f, 0.62f, 0, 0.03f);
				Wood(b, -0.65f, 0f, 0f, 0.65f, 0.1f, 0.6f, 0, 0.02f);
				Wood(b, -0.57f, 0.16f, 0.54f, -0.015f, 1.92f, 0.59f, 1);
				Wood(b, 0.015f, 0.16f, 0.54f, 0.57f, 1.92f, 0.59f, 1);
				b.Use(Swatch.Brass);
				b.Round(new Vector3(-0.07f, 1f, 0.59f), new Vector3(-0.07f, 1f, 0.63f), 0.015f, 0.03f, 6, false);
				b.Round(new Vector3(0.07f, 1f, 0.59f), new Vector3(0.07f, 1f, 0.63f), 0.015f, 0.03f, 6, false);
			});

			void Frame(PieceBuilder b, float w, float h, float d, int shelves)
			{
				Wood(b, -w * 0.5f, 0f, 0f, -w * 0.5f + 0.06f, h, d, 1);
				Wood(b, w * 0.5f - 0.06f, 0f, 0f, w * 0.5f, h, d, 1);
				Wood(b, -w * 0.5f + 0.05f, 0f, 0f, w * 0.5f - 0.05f, h, 0.03f, 1, 0f);
				for (int i = 0; i <= shelves; i++)
				{
					float y = 0.06f + (h - 0.1f) * i / shelves;
					Wood(b, -w * 0.5f + 0.04f, y, 0.02f, w * 0.5f - 0.04f, y + 0.045f, d - 0.01f);
				}
			}
			Thing(PieceRole.Bookcase, "Bookcase", 1.2f, 2.05f, 0.4f, b =>
			{
				Frame(b, 1.2f, 2.05f, 0.4f, 4);
				if (!b.Fine) return;
				var covers = new[] { Swatch.BookRed, Swatch.BookBlue, Swatch.BookGreen, Swatch.Leather, Swatch.Purple };
				for (int s = 0; s < 4; s++)
				{
					float y = 0.105f + 1.95f * s / 4f, x = -0.52f;
					while (x < 0.46f)
					{
						float w = b.Random.Between(0.045f, 0.085f), h = b.Random.Between(0.26f, 0.36f);
						if (b.Random.Chance(0.14f)) { x += 0.12f; continue; }
						b.Use(covers[b.Random.Range(covers.Length)]);
						b.Box(x, y, 0.08f, x + w - 0.004f, y + h, b.Random.Between(0.28f, 0.33f), 0f, -1, Faces.Bottom | Faces.Back);
						x += w;
					}
				}
			});
			Thing(PieceRole.Shelf, "Shelf", 1.3f, 1.8f, 0.42f, b =>
			{
				Frame(b, 1.3f, 1.8f, 0.42f, 3);
				if (!b.Fine) return;
				for (int s = 0; s < 3; s++)
				{
					float y = 0.105f + 1.7f * s / 3f;
					for (int i = 0; i < 4; i++)
					{
						float x = -0.42f + i * 0.28f;
						switch (b.Random.Range(4))
						{
							case 0:
								b.Use(Swatch.Clay);
								b.Round(new Vector3(x, y, 0.22f), new Vector3(x, y + 0.18f, 0.22f), 0.08f, 0.1f, 8, false);
								b.Round(new Vector3(x, y + 0.18f, 0.22f), new Vector3(x, y + 0.26f, 0.22f), 0.1f, 0.05f, 8, false);
								break;
							case 1:
								b.Use(Swatch.Sack);
								b.Block(new Vector3(x, y + 0.12f, 0.22f), new Vector3(0.1f, 0f, 0f), new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0f, 0.1f), 0.05f, -1, Faces.Bottom, true);
								break;
							case 2:
								b.Use(Swatch.Green);
								b.Round(new Vector3(x, y, 0.22f), new Vector3(x, y + 0.2f, 0.22f), 0.05f, 0.05f, 7, false);
								b.Round(new Vector3(x, y + 0.2f, 0.22f), new Vector3(x, y + 0.29f, 0.22f), 0.03f, 0.02f, 6, false);
								break;
						}
					}
				}
			});
			Thing(PieceRole.Desk, "Desk", 1.4f, 0.8f, 0.7f, b =>
			{
				Wood(b, -0.7f, 0.72f, 0f, 0.7f, 0.79f, 0.7f, 0, 0.02f);
				Wood(b, -0.66f, 0f, 0.04f, -0.26f, 0.72f, 0.64f, 1);
				Wood(b, 0.58f, 0f, 0.05f, 0.66f, 0.72f, 0.13f, 1);
				Wood(b, 0.58f, 0f, 0.56f, 0.66f, 0.72f, 0.64f, 1);
				if (!b.Fine) return;
				b.Use(Swatch.Brass);
				b.Box(-0.5f, 0.52f, 0.64f, -0.42f, 0.56f, 0.67f);
				b.Box(-0.5f, 0.28f, 0.64f, -0.42f, 0.32f, 0.67f);
				b.Use(Swatch.Paper);
				b.Box(-0.02f, 0.79f, 0.2f, 0.3f, 0.8f, 0.6f, 0f, -1, Faces.Bottom);
				b.Use(Swatch.BookBlue);
				b.Box(-0.55f, 0.79f, 0.16f, -0.3f, 0.85f, 0.4f, 0.01f);
				b.Use(Swatch.BookRed);
				b.Box(-0.53f, 0.85f, 0.18f, -0.31f, 0.9f, 0.38f, 0.01f);
				CandleOn(b, 0.5f, 0.79f, 0.18f);
			});
			Thing(PieceRole.Counter, "Counter", 2f, 1.08f, 0.7f, b =>
			{
				Wood(b, -1f, 1f, -0.04f, 1f, 1.08f, 0.74f, 0, 0.02f);
				Wood(b, -0.96f, 0f, 0.04f, 0.96f, 1f, 0.62f, 1, 0.01f);
				for (int i = 0; i < 4; i++)
				{
					float x = -0.93f + i * 0.47f;
					Wood(b, x, 0.12f, 0.61f, x + 0.44f, 0.9f, 0.65f, 1);
				}
				if (!b.Fine) return;
				Mug(b, 0.55f, 1.08f, 0.3f);
				Mug(b, 0.72f, 1.08f, 0.42f);
				b.Use(Swatch.Sack);
				b.Block(new Vector3(-0.55f, 1.2f, 0.32f), new Vector3(0.13f, 0f, 0f), new Vector3(0f, 0.13f, 0f), new Vector3(0f, 0f, 0.12f), 0.06f, -1, Faces.Bottom, true);
			});
			Thing(PieceRole.KitchenBench, "Kitchen Bench", 1.8f, 0.95f, 0.65f, b =>
			{
				Wood(b, -0.9f, 0.86f, 0f, 0.9f, 0.95f, 0.65f, 0, 0.02f);
				Wood(b, -0.86f, 0f, 0.02f, -0.08f, 0.86f, 0.6f, 1);
				Wood(b, 0.76f, 0f, 0.04f, 0.86f, 0.86f, 0.14f, 1);
				Wood(b, 0.76f, 0f, 0.5f, 0.86f, 0.86f, 0.6f, 1);
				Wood(b, -0.06f, 0.25f, 0.04f, 0.8f, 0.31f, 0.58f);
				Wood(b, -0.8f, 0.08f, 0.59f, -0.49f, 0.78f, 0.63f, 1);
				Wood(b, -0.45f, 0.08f, 0.59f, -0.14f, 0.78f, 0.63f, 1);
				if (!b.Fine) return;
				b.Use(Swatch.Bread);
				b.Block(new Vector3(-0.5f, 1.01f, 0.3f), new Vector3(0.17f, 0f, 0f), new Vector3(0f, 0.07f, 0f), new Vector3(0f, 0f, 0.09f), 0.05f, -1, Faces.Bottom, true);
				b.Use(Swatch.Apple);
				for (int i = 0; i < 3; i++) b.Round(new Vector3(0.2f + i * 0.1f, 0.95f, 0.3f + 0.05f * (i % 2)), new Vector3(0.2f + i * 0.1f, 1.03f, 0.3f + 0.05f * (i % 2)), 0.045f, 0.03f, 7);
				b.Use(Swatch.Soot);
				b.Round(new Vector3(0.35f, 0.31f, 0.3f), new Vector3(0.35f, 0.55f, 0.3f), 0.15f, 0.18f, 10);
				b.Use(Swatch.Clay);
				b.Round(new Vector3(0.68f, 0.95f, 0.2f), new Vector3(0.68f, 1.2f, 0.2f), 0.08f, 0.05f, 9);
			});
			Thing(PieceRole.Barrel, "Barrel", 0.6f, 0.9f, 0.6f, b =>
			{
				b.Use(Surface.Furniture);
				b.Round(new Vector3(0f, 0f, 0.3f), new Vector3(0f, 0.45f, 0.3f), 0.24f, 0.3f, 12, false, false);
				b.Round(new Vector3(0f, 0.45f, 0.3f), new Vector3(0f, 0.9f, 0.3f), 0.3f, 0.24f, 12, false);
				b.Use(Swatch.Iron);
				b.Round(new Vector3(0f, 0.16f, 0.3f), new Vector3(0f, 0.23f, 0.3f), 0.268f, 0.28f, 12, false, false);
				b.Round(new Vector3(0f, 0.67f, 0.3f), new Vector3(0f, 0.74f, 0.3f), 0.28f, 0.268f, 12, false, false);
			});
			Thing(PieceRole.Crate, "Crate", 0.7f, 0.68f, 0.7f, b =>
			{
				Wood(b, -0.32f, 0.02f, 0.03f, 0.32f, 0.65f, 0.67f, 0, 0.01f);
				for (int i = 0; i < 4; i++)
				{
					float x = i % 2 == 0 ? -0.35f : 0.27f, z = i < 2 ? 0f : 0.62f;
					Wood(b, x, 0f, z, x + 0.08f, 0.68f, z + 0.08f, 1);
				}
				for (int k = 0; k < 2; k++)
				{
					float y = k * 0.6f;
					Wood(b, -0.34f, y, 0f, 0.34f, y + 0.08f, 0.05f);
					Wood(b, -0.34f, y, 0.65f, 0.34f, y + 0.08f, 0.7f);
					Wood(b, -0.35f, y, 0.02f, -0.3f, y + 0.08f, 0.68f, 2);
					Wood(b, 0.3f, y, 0.02f, 0.35f, y + 0.08f, 0.68f, 2);
				}
			});
			Thing(PieceRole.Sacks, "Sacks", 0.9f, 0.6f, 0.6f, b =>
			{
				b.Use(Swatch.Sack);
				b.Block(new Vector3(-0.22f, 0.26f, 0.26f), new Vector3(0.2f, 0.02f, 0f), new Vector3(-0.02f, 0.26f, -0.03f), new Vector3(0f, 0.03f, 0.2f), 0.09f, -1, Faces.None, true);
				b.Block(new Vector3(0.22f, 0.22f, 0.32f), new Vector3(0.2f, -0.02f, 0.02f), new Vector3(0.02f, 0.22f, 0.04f), new Vector3(-0.02f, -0.03f, 0.19f), 0.09f, -1, Faces.None, true);
				b.Block(new Vector3(0f, 0.12f, 0.46f), new Vector3(0.2f, 0f, -0.03f), new Vector3(0f, 0.12f, 0f), new Vector3(0.02f, 0f, 0.13f), 0.07f, -1, Faces.None, true);
				b.Use(Swatch.Rope);
				b.Round(new Vector3(-0.22f, 0.5f, 0.23f), new Vector3(-0.22f, 0.56f, 0.23f), 0.05f, 0.1f, 7);
			});
			Thing(PieceRole.Rug, "Rug", 2.2f, 0.02f, 1.5f, b =>
			{
				b.Use(Swatch.Red);
				b.Box(-1.1f, 0.002f, 0f, 1.1f, 0.018f, 1.5f, 0f, -1, Faces.Bottom);
				b.Use(Swatch.Cream);
				b.Box(-0.98f, 0.002f, 0.12f, 0.98f, 0.022f, 1.38f, 0f, -1, Faces.Bottom);
				b.Use(Swatch.Blue);
				b.Box(-0.88f, 0.002f, 0.22f, 0.88f, 0.026f, 1.28f, 0f, -1, Faces.Bottom);
				b.Use(Swatch.Red);
				b.Box(-0.4f, 0.002f, 0.45f, 0.4f, 0.03f, 1.05f, 0f, -1, Faces.Bottom);
			}, false);
			Thing(PieceRole.Pew, "Pew", 1.9f, 0.5f, 0.55f, b =>
			{
				Wood(b, -0.95f, 0.42f, 0.04f, 0.95f, 0.48f, 0.5f);
				Wood(b, -0.93f, 0.45f, 0f, 0.93f, 1.02f, 0.06f);
				Wood(b, -0.98f, 0f, 0f, -0.9f, 1.08f, 0.55f, 1, 0.02f);
				Wood(b, 0.9f, 0f, 0f, 0.98f, 1.08f, 0.55f, 1, 0.02f);
			});
			Thing(PieceRole.Altar, "Altar", 2f, 1.05f, 0.9f, b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.95f, 0f, 0.05f, 0.95f, 0.14f, 0.9f, 0.03f, -1, Faces.Bottom);
				b.Use(Surface.Stone);
				b.Box(-0.82f, 0.12f, 0.12f, 0.82f, 0.94f, 0.78f, 0.03f, -1, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				b.Box(-1f, 0.93f, 0.02f, 1f, 1.05f, 0.88f, 0.03f, -1);
				b.Use(Swatch.Purple);
				b.Box(-0.32f, 0.35f, 0.015f, 0.32f, 1.06f, 0.895f, 0.005f);
				b.Use(Swatch.Gold);
				b.Box(-0.32f, 0.35f, 0.012f, 0.32f, 0.4f, 0.9f, 0.005f);
				b.Round(new Vector3(0f, 1.06f, 0.4f), new Vector3(0f, 1.2f, 0.4f), 0.08f, 0.02f, 8);
				b.Round(new Vector3(0f, 1.2f, 0.4f), new Vector3(0f, 1.34f, 0.4f), 0.05f, 0.1f, 8);
				CandleOn(b, -0.7f, 1.05f, 0.4f);
				CandleOn(b, 0.7f, 1.05f, 0.4f);
			});
			Thing(PieceRole.Stall, "Stall Partition", 0.14f, 1.35f, 2.6f, b =>
			{
				Wood(b, -0.07f, 0f, 2.46f, 0.07f, 1.6f, 2.6f, 1, 0.025f);
				Wood(b, -0.07f, 0f, 0f, 0.07f, 1.6f, 0.14f, 1, 0.025f);
				for (int i = 0; i < 4; i++)
				{
					Wood(b, -0.03f, 0.18f + i * 0.31f, 0.1f, 0.03f, 0.45f + i * 0.31f, 2.5f, 2);
				}
			});
			Thing(PieceRole.HayBale, "Hay Bale", 1.2f, 0.75f, 0.8f, b =>
			{
				b.Use(Surface.Thatch);
				b.Box(-0.6f, 0f, 0f, 0.6f, 0.5f, 0.8f, 0.07f, 0, Faces.Bottom, true);
				b.Box(-0.42f, 0.48f, 0.1f, 0.48f, 0.9f, 0.7f, 0.07f, 0, Faces.Bottom, true);
				b.Use(Swatch.Rope);
				b.Box(-0.32f, 0f, -0.012f, -0.27f, 0.512f, 0.812f);
				b.Box(0.27f, 0f, -0.012f, 0.32f, 0.512f, 0.812f);
			});
			Thing(PieceRole.FirePit, "Fire Pit", 1.5f, 0.35f, 1.5f, b =>
			{
				b.Use(Surface.Stone);
				int stones = b.Fine ? 12 : 8;
				for (int i = 0; i < stones; i++)
				{
					double a = Math.PI * 2 * i / stones;
					float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
					var centre = new Vector3(c * 0.64f, 0.13f, 0.75f + s * 0.64f);
					b.Block(centre, new Vector3(c, 0f, s) * 0.12f, new Vector3(0f, b.Random.Between(0.13f, 0.17f), 0f), new Vector3(-s, 0f, c) * 0.17f, 0.045f, -1, Faces.Bottom, true);
				}
				b.Mark(MarkKind.Fire, new Vector3(0f, 0.4f, 0.75f));
				b.Use(Swatch.Ember);
				b.Round(new Vector3(0f, 0f, 0.75f), new Vector3(0f, 0.08f, 0.75f), 0.56f, 0.5f, 10);
				b.Use(Surface.Log);
				for (int i = 0; i < 4; i++)
				{
					double a = Math.PI * i / 4 + 0.3;
					float c = (float)Math.Cos(a) * 0.4f, s = (float)Math.Sin(a) * 0.4f;
					b.Round(new Vector3(c, 0.1f, 0.75f + s), new Vector3(-c * 0.2f, 0.36f, 0.75f - s * 0.2f), 0.07f, 0.055f, 7);
				}
				b.Use(Swatch.Flame);
				for (int i = 0; i < 5; i++)
				{
					double a = Math.PI * 2 * i / 5;
					float c = (float)Math.Cos(a) * 0.16f, s = (float)Math.Sin(a) * 0.16f;
					b.Round(new Vector3(c, 0.2f, 0.75f + s), new Vector3(c * 0.6f, 0.62f + 0.12f * (i % 2), 0.75f + s * 0.6f), 0.11f, 0.005f, 5, false, false);
				}
			});
			Thing(PieceRole.Candle, "Candle Stand", 0.36f, 1.5f, 0.36f, b =>
			{
				b.Use(Swatch.Iron);
				b.Round(new Vector3(0f, 0f, 0.18f), new Vector3(0f, 0.05f, 0.18f), 0.17f, 0.12f, 9);
				b.Round(new Vector3(0f, 0.05f, 0.18f), new Vector3(0f, 1.25f, 0.18f), 0.025f, 0.02f, 6);
				b.Round(new Vector3(0f, 1.25f, 0.18f), new Vector3(0f, 1.3f, 0.18f), 0.04f, 0.13f, 9);
				b.Mark(MarkKind.Candle, new Vector3(0f, 1.55f, 0.18f));
				b.Use(Swatch.Wax);
				for (int i = 0; i < 3; i++)
				{
					double a = Math.PI * 2 * i / 3;
					float x = (float)Math.Cos(a) * 0.075f, z = 0.18f + (float)Math.Sin(a) * 0.075f;
					b.Use(Swatch.Wax);
					b.Round(new Vector3(x, 1.3f, z), new Vector3(x, 1.44f + 0.03f * i, z), 0.028f, 0.025f, 6);
					b.Use(Swatch.Flame);
					b.Round(new Vector3(x, 1.44f + 0.03f * i, z), new Vector3(x, 1.52f + 0.03f * i, z), 0.018f, 0.002f, 5);
				}
			}, false);
			Thing(PieceRole.WeaponRack, "Weapon Rack", 1.5f, 1.6f, 0.4f, b =>
			{
				Wood(b, -0.75f, 0f, 0.02f, -0.67f, 1.4f, 0.14f, 1);
				Wood(b, 0.67f, 0f, 0.02f, 0.75f, 1.4f, 0.14f, 1);
				Wood(b, -0.75f, 1.02f, 0.04f, 0.75f, 1.12f, 0.12f);
				Wood(b, -0.75f, 0.02f, 0.04f, 0.75f, 0.12f, 0.36f);
				for (int i = 0; i < 4; i++)
				{
					float x = -0.48f + i * 0.32f;
					Wood(b, x - 0.02f, 0.1f, 0.2f, x + 0.02f, 1.5f, 0.24f, 1, 0.008f);
					b.Use(Swatch.Steel);
					b.Block(new Vector3(x, 1.68f, 0.22f), new Vector3(0.055f, 0f, 0f), new Vector3(0f, 0.19f, 0f), new Vector3(0f, 0f, 0.012f), 0.01f, -1, Faces.None, false);
				}
			});
			Thing(PieceRole.Washstand, "Washstand", 0.8f, 0.9f, 0.5f, b =>
			{
				Wood(b, -0.4f, 0.74f, 0f, 0.4f, 0.8f, 0.5f);
				Legs(b, -0.36f, 0.03f, 0.36f, 0.46f, 0.74f, 0.06f);
				Wood(b, -0.34f, 0.2f, 0.05f, 0.34f, 0.25f, 0.44f);
				b.Use(Swatch.Cream);
				b.Round(new Vector3(0f, 0.8f, 0.25f), new Vector3(0f, 0.92f, 0.25f), 0.12f, 0.2f, 11, false, false);
				b.Use(Swatch.Water);
				b.Round(new Vector3(0f, 0.88f, 0.25f), new Vector3(0f, 0.885f, 0.25f), 0.16f, 0.17f, 11, false);
			});
		}
	}
}
