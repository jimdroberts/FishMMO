using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What each trade sells, on its counter, its shelf and its sign.</summary>
	internal static partial class MarketParts
	{
		/// <summary>The trades. The facing of a part of goods, a shelf or a sign is a trade's number here plus one.</summary>
		internal static readonly string[] Trades = { "Tailor", "Leatherworker", "Fletcher", "Cobbler", "Jeweller", "Chandler", "Cartographer", "Scribe", "Baker", "Cooper", "Ironmonger", "Apothecary", "Fruiterer", "Fishmonger", "Spicer", "Cheesemonger" };

		internal static Facing Of(int trade) => (Facing)(trade + 1);

		private static void Wares(List<BuiltinPiece> list)
		{
			for (int i = 0; i < Trades.Length; i++)
			{
				int trade = i;
				list.Add(MarketPart.Goods, Of(i), $"Goods {Trades[i]}", b =>
				{
					// A cloth over half the table, the goods in three uneven rows on trays and off them.
					b.Use(trade % 2 == 0 ? Swatch.Linen : Swatch.Green);
					if (b.Middling) b.Sheet((u, v) => V(-0.62f + 1.24f * u, 0.008f - Math.Max(0f, v - 0.92f) * 2.6f, -0.3f + Math.Min(v, 0.94f) * 0.66f), 1, 6);
					bool small = trade == 0 || trade == 2 || trade == 11 || trade == 14 || trade == 15;
					int across = b.Fine ? small ? 9 : 7 : b.Middling ? 5 : 3, deep = b.Middling ? 2 : 1;
					for (int r = 0; r < deep; r++) for (int k = 0; k < across; k++)
					{
						float x = -1.2f + 2.4f * (k + 0.5f) / across + (b.Fine ? b.Random.Between(-0.03f, 0.03f) : 0f), z = deep == 1 ? 0f : -0.16f + r * 0.3f;
						bool tray = k < 2 || k > across - 3;
						if ((k == 0 || k == across - 2) && b.Middling) { float w = 2.4f / across; b.Wood(x - w * 0.45f, 0f, z - 0.13f, x + w * 1.4f, 0.03f, z + 0.13f, 0); }
						Ware(b, trade, k + r * across, V(x, tray ? 0.03f : 0.012f, z), b.Middling ? 1f : 1.7f);
					}
				});
				list.Add(MarketPart.TradeShelf, Of(i), $"Trade Shelf {Trades[i]}", b =>
				{
					for (int k = -1; k <= 1; k += 2) b.Wood(k * 0.585f - 0.018f, 0f, 0.02f, k * 0.585f + 0.018f, 1.85f, 0.36f, 1);
					b.Wood(-0.57f, 0.05f, 0.02f, 0.57f, 1.8f, 0.035f, 0, Surface.Board, 0f);
					foreach (float y in new[] { 0.08f, 0.52f, 0.96f, 1.38f, 1.8f }) b.Wood(-0.57f, y, 0.02f, 0.57f, y + 0.03f, 0.36f, 0);
					for (int r = 0; r < 4; r++)
					{
						int count = b.Fine ? 4 : b.Middling ? 3 : 1;
						for (int k = 0; k < count; k++) if (!b.Fine || !b.Random.Chance(0.1f)) Ware(b, trade, k + r * 3, V(-0.56f + 1.12f * (k + 0.5f) / count, 0.11f + (r == 0 ? 0f : r == 1 ? 0.44f : r == 2 ? 0.88f : 1.3f), 0.2f), b.Fine ? r == 0 ? 1.25f : 1f : 1.6f);
					}
					b.SolidBetween(-0.6f, 0f, 0f, 0.6f, 1.85f, 0.36f);
				});
				list.Add(MarketPart.TradeSign, Of(i), $"Trade Sign {Trades[i]}", b =>
				{
					// A board on two links, the emblem standing out of it on both sides.
					b.Use(Swatch.Iron);
					if (b.Middling) for (int k = -1; k <= 1; k += 2) b.Tube(WorksParts.Ellipse(V(k * 0.2f, -0.055f, 0f), 0.016f, 0.055f, 6), 0.006f, 4, null, false);
					b.Use(Surface.Paint);
					var board = new List<Vector2>();
					int round = b.Middling ? 16 : 8;
					if (trade % 3 == 0) for (int k = 0; k < round; k++) { double a = -Math.PI * 2.0 * k / round + Math.PI / round; board.Add(new Vector2((float)Math.Sin(a) * 0.36f, -0.46f + (float)Math.Cos(a) * 0.36f)); }
					else if (trade % 3 == 1) board.AddRange(new[] { new Vector2(-0.33f, -0.11f), new Vector2(-0.33f, -0.56f), new Vector2(-0.2f, -0.74f), new Vector2(0f, -0.84f), new Vector2(0.2f, -0.74f), new Vector2(0.33f, -0.56f), new Vector2(0.33f, -0.11f) });
					else board.AddRange(new[] { new Vector2(-0.36f, -0.11f), new Vector2(-0.36f, -0.78f), new Vector2(0.36f, -0.78f), new Vector2(0.36f, -0.11f) });
					b.Extrude(board, -0.022f, 0.022f, 0.008f, 0);
					b.Use(Surface.Timber);
					b.Box(-0.3f, -0.13f, -0.03f, 0.3f, -0.085f, 0.03f, 0.008f, 0);
					for (int side = 0; side < 2; side++)
					{
						b.Push(V(0f, -0.46f, 0f), V(0f, side * 180f, 0f));
						Emblem(b, trade);
						b.Pop();
					}
				});
			}
			list.Add(MarketPart.SignArm, Facing.Any, "Sign Arm", b =>
			{
				b.Use(Swatch.Iron);
				b.Box(-0.035f, -0.35f, -0.01f, 0.035f, 0.32f, 0.02f, 0.006f);
				b.Round(V(0f, 0.03f, 0f), V(0f, 0.03f, 1.12f), 0.016f, 0.014f, 6);
				if (!b.Middling) return;
				b.Ball(V(0f, 0.03f, 1.13f), V(0.028f, 0.028f, 0.028f), 7);
				b.Tube(Smooth(new[] { V(0f, -0.3f, 0.02f), V(0f, -0.2f, 0.18f), V(0f, -0.02f, 0.3f), V(0f, 0.02f, 0.5f) }, 3), 0.011f, 5);
				if (b.Fine)
				{
					// A scroll in the corner.
					var scroll = new List<Vector3>();
					for (int k = 0; k <= 14; k++) { double a = k * 0.55; float r = 0.1f - k * 0.006f; scroll.Add(V(0f, 0.15f + (float)Math.Cos(a) * r, 0.16f + (float)Math.Sin(a) * r)); }
					b.Tube(scroll, 0.007f, 4);
				}
			});
			Action<PieceBuilder> arm = list[list.Count - 1].Build;
			// A post of its own in the street, the arm 2.9 m up.
			void Post(PieceBuilder b, bool stands)
			{
				b.Wood(-0.09f, -0.3f, -0.2f, 0.09f, 3.36f, -0.02f, 1, Surface.Timber, 0.025f);
				b.Wood(-0.13f, 3.36f, -0.24f, 0.13f, 3.42f, 0.02f, 0, Surface.Timber, 0.02f);
				for (int k = 0; k < (stands && b.Middling ? 5 : 0); k++) b.Stone(On(k * 72f + 20f, 0.24f, 0f) + V(0f, 0f, -0.11f), 0.1f + 0.012f * k);
				b.Push(V(0f, 2.9f, 0f), Vector3.zero);
				arm(b);
				b.Pop();
				b.SolidBetween(-0.1f, 0f, -0.21f, 0.1f, 3.3f, 0f);
			}
			BuiltinPiece post = list.Add(MarketPart.SignArm, Facing.Board, "Sign Post", b => Post(b, true));
			WorksRuins.Topple(post, 0f, 89f, b => Post(b, false));
		}

		/// <summary>The colour a trade's goods and emblem have from far away.</summary>
		private static readonly Swatch[] FarTones =
		{
			Swatch.Red, Swatch.Leather, Swatch.Bread, Swatch.Leather, Swatch.Gold, Swatch.Cream, Swatch.Paper, Swatch.FlowerWhite,
			Swatch.Bread, Swatch.Clay, Swatch.Iron, Swatch.Leaf, Swatch.Apple, Swatch.Steel, Swatch.Ember, Swatch.FlowerYellow,
		};

		/// <summary>One thing a trade sells, about 0.2 m across, standing on the point.</summary>
		internal static void Ware(PieceBuilder b, int trade, int k, Vector3 at, float size)
		{
			b.Push(at, V(0f, b.Random.Between(-14f, 14f), 0f), V(size, size, size));
			if (!b.Middling)
			{
				// Far off a heap of the right colour is all that is seen.
				b.Use(FarTones[trade % FarTones.Length]);
				b.Box(-0.1f, 0f, -0.07f, 0.1f, 0.13f, 0.07f, 0f, -1, Faces.Bottom);
				b.Pop();
				return;
			}
			int odd = k % 3;
			bool near = b.Fine;
			switch (trade)
			{
				case 0:
					// Folded cloth, and bolts of it.
					Swatch[] dyes = { Swatch.Red, Swatch.BookBlue, Swatch.FlowerYellow, Swatch.Green, Swatch.Purple, Swatch.Cream, Swatch.Leather };
					for (int s = 0; s < (odd == 2 ? 1 : 3); s++)
					{
						b.Use(dyes[(k * 2 + s) % dyes.Length]);
						if (odd == 2) b.Round(V(-0.13f, 0.055f, 0f), V(0.13f, 0.055f, 0f), 0.055f, 0.055f, 9);
						else b.Box(-0.11f + s * 0.004f, s * 0.042f, -0.08f, 0.11f, 0.04f + s * 0.042f, 0.08f - s * 0.006f, 0.014f);
					}
					break;
				case 1:
					// Belts, bags, a saddle bag.
					b.Use(odd == 1 ? Swatch.BookRed : Swatch.Leather);
					if (odd == 0)
					{
						b.Hexa(new[] { V(-0.1f, 0f, -0.05f), V(0.1f, 0f, -0.05f), V(-0.085f, 0.15f, -0.03f), V(0.085f, 0.15f, -0.03f), V(-0.1f, 0f, 0.05f), V(0.1f, 0f, 0.05f), V(-0.085f, 0.15f, 0.035f), V(0.085f, 0.15f, 0.035f) }, 0.015f);
						b.Box(-0.09f, 0.075f, 0.04f, 0.09f, 0.16f, 0.055f, 0.01f);
						b.Tube(new[] { V(-0.08f, 0.14f, 0f), V(-0.05f, 0.23f, 0f), V(0.05f, 0.23f, 0f), V(0.08f, 0.14f, 0f) }, 0.007f, 4);
						b.Use(Swatch.Brass);
						b.Box(-0.015f, 0.07f, 0.055f, 0.015f, 0.1f, 0.062f);
					}
					else
					{
						// A belt rolled up on its edge.
						b.Lathe(Vector3.zero, new[] { new Vector2(0.075f, 0f), new Vector2(0.09f, 0f), new Vector2(0.09f, 0.045f), new Vector2(0.075f, 0.045f), new Vector2(0.075f, 0f) }, 10);
						b.Lathe(Vector3.zero, new[] { new Vector2(0.045f, 0f), new Vector2(0.06f, 0f), new Vector2(0.06f, 0.045f), new Vector2(0.045f, 0.045f), new Vector2(0.045f, 0f) }, 10);
						b.Use(Swatch.Brass);
						b.Box(0.085f, 0.0f, -0.025f, 0.1f, 0.045f, 0.025f, 0.004f);
					}
					break;
				case 2:
					// Bundles of arrows; a bow lies across.
					if (odd == 0)
					{
						b.Use(Surface.Furniture);
						b.Tube(new[] { V(-0.26f, 0.02f, 0.03f), V(-0.13f, 0.025f, -0.045f), V(0f, 0.025f, -0.03f), V(0.13f, 0.025f, -0.045f), V(0.26f, 0.02f, 0.03f) }, 1f, 5, new[] { 0.005f, 0.011f, 0.014f, 0.011f, 0.005f });
						b.Use(Swatch.Linen);
						b.Round(V(-0.26f, 0.02f, 0.03f), V(0.26f, 0.02f, 0.03f), 0.002f, 0.002f, 3, false, false);
						break;
					}
					for (int s = 0; s < (near ? 7 : 3); s++)
					{
						float z = (s % 4 - 1.5f) * 0.022f, y = 0.012f + s / 4 * 0.02f;
						b.Use(Surface.Furniture);
						b.Round(V(-0.2f, y, z), V(0.2f, y, z), 0.005f, 0.005f, 4, false, false);
						b.Use(odd == 1 ? Swatch.FlowerWhite : Swatch.Red);
						b.Box(-0.2f, y - 0.013f, z - 0.0015f, -0.13f, y + 0.013f, z + 0.0015f);
						b.Use(Swatch.Steel);
						b.Round(V(0.2f, y, z), V(0.235f, y, z), 0.009f, 0.001f, 4, false, false);
					}
					b.Use(Swatch.Red);
					b.Box(-0.02f, 0f, -0.05f, 0.0f, 0.045f, 0.05f, 0.006f);
					break;
				case 3:
					for (int s = -1; s <= 1; s += 2)
					{
						// A pair of boots or shoes.
						b.Use(odd == 0 ? Swatch.Leather : odd == 1 ? Swatch.Soot : Swatch.BookRed);
						float x = s * 0.05f, tall = odd == 2 ? 0.06f : 0.17f;
						b.Tube(new[] { V(x, 0.03f, 0.1f), V(x, 0.035f, 0.05f), V(x, 0.045f, 0f), V(x, 0.05f, -0.04f) }, 1f, 7, new[] { 0.022f, 0.034f, 0.036f, 0.034f });
						b.Lathe(V(x, 0.03f, -0.025f), new[] { new Vector2(0.036f, 0f), new Vector2(0.034f, tall * 0.6f), new Vector2(0.042f, tall), new Vector2(0.034f, tall), new Vector2(0.03f, tall * 0.7f) }, 8);
						b.Use(Swatch.Soot);
						b.Box(x - 0.032f, 0f, -0.06f, x + 0.032f, 0.014f, 0.115f, 0.006f);
					}
					break;
				case 4:
					// Rings on a cushion, a cup, a chain round a bust.
					if (odd == 0)
					{
						b.Use(Swatch.BookBlue);
						b.Boulder(V(0f, 0.03f, 0f), V(0.1f, 0.035f, 0.08f), 0.06f, 4);
						for (int s = -1; s <= 1; s++)
						{
							b.Use(Swatch.Gold);
							b.Tube(WorksParts.Ellipse(V(s * 0.05f, 0.075f, 0f), 0.016f, 0.016f, 8), 0.0035f, 4, null, false);
							b.Use(s == 0 ? Surface.Crystal : Surface.Obsidian);
							b.Ball(V(s * 0.05f, 0.095f, 0f), V(0.009f, 0.009f, 0.009f), 5);
						}
					}
					else if (odd == 1)
					{
						b.Use(Swatch.Gold);
						b.Lathe(Vector3.zero, new[] { new Vector2(0.045f, 0f), new Vector2(0.012f, 0.02f), new Vector2(0.012f, 0.08f), new Vector2(0.05f, 0.11f), new Vector2(0.055f, 0.17f), new Vector2(0.048f, 0.17f), new Vector2(0.01f, 0.12f) }, 11);
					}
					else
					{
						b.Use(Swatch.Soot);
						b.Lathe(Vector3.zero, new[] { new Vector2(0.06f, 0f), new Vector2(0.075f, 0.06f), new Vector2(0.03f, 0.13f), new Vector2(0.032f, 0.2f), new Vector2(0f, 0.21f) }, 11);
						b.Use(Swatch.Gold);
						b.Tube(new[] { V(-0.035f, 0.14f, 0.0f), V(-0.04f, 0.1f, 0.04f), V(0f, 0.055f, 0.075f), V(0.04f, 0.1f, 0.04f), V(0.035f, 0.14f, 0f) }, 0.005f, 4);
						b.Use(Swatch.Red);
						b.Ball(V(0f, 0.045f, 0.077f), V(0.012f, 0.015f, 0.008f), 6);
					}
					break;
				case 5:
					for (int s = 0; s < (near ? 5 : 2); s++)
					{
						float h = 0.09f + (s * 7 + k * 3) % 5 * 0.025f;
						Vector3 foot = On(s * 72f, 0.06f);
						b.Use(odd == 1 ? Swatch.Red : odd == 2 ? Swatch.Wax : Swatch.Cream);
						b.Round(foot, foot + V(0f, h, 0f), 0.02f, 0.018f, 7, false);
						b.Use(Swatch.Soot);
						if (near) b.Round(foot + V(0f, h, 0f), foot + V(0.002f, h + 0.014f, 0f), 0.002f, 0.002f, 3, false, false);
					}
					break;
				case 6:
					if (odd == 1)
					{
						// A globe in its ring.
						b.Use(Surface.Furniture);
						b.Lathe(Vector3.zero, new[] { new Vector2(0.06f, 0f), new Vector2(0.05f, 0.02f), new Vector2(0.012f, 0.03f), new Vector2(0.012f, 0.06f) }, 9);
						b.Use(Swatch.BookBlue);
						b.Ball(V(0f, 0.14f, 0f), V(0.075f, 0.075f, 0.075f), 10);
						b.Use(Swatch.Leaf);
						b.Boulder(V(0.03f, 0.15f, 0.045f), V(0.04f, 0.045f, 0.035f), 0.3f, 2);
						b.Use(Swatch.Gold);
						b.Tube(WorksParts.Ellipse(V(0f, 0.14f, 0f), 0.085f, 0.085f, 12), 0.004f, 4, null, false);
						break;
					}
					// Rolled charts, one flattened out.
					b.Use(Swatch.Paper);
					if (odd == 0) for (int s = 0; s < 3; s++) b.Round(V(-0.14f, 0.022f + s / 2 * 0.036f, (s % 2 - 0.5f) * 0.045f + s / 2 * 0.022f), V(0.14f, 0.022f + s / 2 * 0.036f, (s % 2 - 0.5f) * 0.045f + s / 2 * 0.022f), 0.021f, 0.021f, 8);
					else
					{
						b.Box(-0.13f, 0f, -0.09f, 0.13f, 0.006f, 0.09f);
						b.Use(Swatch.BookBlue);
						if (near) b.Tube(new[] { V(-0.1f, 0.008f, -0.05f), V(-0.03f, 0.008f, 0.02f), V(0.03f, 0.008f, -0.02f), V(0.1f, 0.008f, 0.05f) }, 0.004f, 3);
						b.Use(Swatch.Red);
						b.Box(0.02f, 0.006f, 0.02f, 0.045f, 0.009f, 0.045f);
					}
					break;
				case 7:
					if (odd == 2)
					{
						// An ink pot and a quill.
						b.Use(Swatch.Soot);
						b.Lathe(Vector3.zero, new[] { new Vector2(0.04f, 0f), new Vector2(0.045f, 0.035f), new Vector2(0.02f, 0.055f), new Vector2(0.024f, 0.065f), new Vector2(0f, 0.06f) }, 9);
						b.Use(Swatch.FlowerWhite);
						b.Tube(new[] { V(0f, 0.05f, 0f), V(0.03f, 0.13f, 0.01f), V(0.07f, 0.21f, 0.015f), V(0.12f, 0.27f, 0.015f) }, 1f, 4, new[] { 0.003f, 0.012f, 0.018f, 0.002f });
						break;
					}
					for (int s = 0; s < (odd == 0 ? 3 : 1); s++)
					{
						// Books, shut and piled.
						b.Use(new[] { Swatch.BookRed, Swatch.BookBlue, Swatch.BookGreen, Swatch.Leather }[(k + s) % 4]);
						float y = s * 0.047f;
						b.Push(V(0f, y, 0f), V(0f, s * 11f, 0f));
						b.Box(-0.08f, 0f, -0.1f, 0.08f, 0.045f, 0.1f, 0.005f);
						b.Use(Swatch.Paper);
						b.Box(-0.07f, 0.007f, -0.104f, 0.084f, 0.038f, 0.092f);
						b.Pop();
					}
					break;
				case 8:
					b.Use(Swatch.Bread);
					if (odd == 0)
					{
						b.Boulder(V(0f, 0.045f, 0f), V(0.11f, 0.065f, 0.1f), 0.1f, near ? 5 : 3, 0f);
						b.Use(Swatch.Cream);
						if (near) for (int s = -1; s <= 1; s++) b.Box(-0.05f, 0.1f - Math.Abs(s) * 0.01f, s * 0.035f - 0.005f, 0.05f, 0.112f - Math.Abs(s) * 0.01f, s * 0.035f + 0.005f, 0.002f);
					}
					else if (odd == 1) for (int s = 0; s < 3; s++) b.Tube(new[] { V(-0.17f, 0.03f, (s - 1) * 0.065f), V(-0.08f, 0.04f, (s - 1) * 0.06f), V(0.08f, 0.04f, (s - 1) * 0.06f), V(0.17f, 0.03f, (s - 1) * 0.065f) }, 1f, 7, new[] { 0.012f, 0.034f, 0.034f, 0.012f });
					else for (int s = 0; s < 5; s++) b.Ball(On(s * 72f, 0.06f, 0.03f), V(0.042f, 0.034f, 0.042f), 7);
					break;
				case 9:
					if (odd == 0) b.Cask(Vector3.zero, 0.075f, 0.19f, Surface.Furniture, false, Swatch.Water, near ? 10 : 7);
					else if (odd == 1) b.Bucket(Vector3.zero, Swatch.Soot, 0.05f, 0.62f, 40f, true);
					else b.Tub(Vector3.zero, 0.1f, 0.115f, 0.1f, Swatch.Soot, 0.1f, 0.012f, Surface.Furniture, 10);
					break;
				case 10:
					if (odd == 0)
					{
						// Nails in a tray, horseshoes.
						for (int s = 0; s < 3; s++)
						{
							b.Use(Swatch.Iron);
							var shoe = new List<Vector3>();
							for (int n = 0; n <= 8; n++) { double a = -2.4 + 4.8 * n / 8; shoe.Add(V((float)Math.Sin(a) * 0.06f - 0.05f + s * 0.05f, 0.01f + s * 0.012f, (float)Math.Cos(a) * 0.07f)); }
							b.Tube(shoe, 0.012f, 4);
						}
					}
					else if (odd == 1)
					{
						b.Use(Swatch.Iron);
						b.Lathe(Vector3.zero, new[] { new Vector2(0.07f, 0f), new Vector2(0.1f, 0.05f), new Vector2(0.095f, 0.12f), new Vector2(0.1f, 0.13f), new Vector2(0.085f, 0.13f), new Vector2(0.06f, 0.03f), new Vector2(0f, 0.02f) }, 11);
						b.Tube(new[] { V(-0.09f, 0.12f, 0f), V(-0.06f, 0.2f, 0f), V(0.06f, 0.2f, 0f), V(0.09f, 0.12f, 0f) }, 0.005f, 4);
					}
					else
					{
						// A padlock and its key.
						b.Use(Swatch.Iron);
						b.Box(-0.06f, 0f, -0.05f, 0.03f, 0.03f, 0.04f, 0.008f);
						b.Tube(new[] { V(-0.045f, 0.015f, 0.04f), V(-0.045f, 0.015f, 0.09f), V(0.015f, 0.015f, 0.09f), V(0.015f, 0.015f, 0.04f) }, 0.007f, 5);
						b.Use(Swatch.Brass);
						b.Round(V(0.06f, 0.008f, -0.06f), V(0.06f, 0.008f, 0.06f), 0.005f, 0.005f, 5);
						b.Box(0.06f, 0.004f, 0.03f, 0.085f, 0.012f, 0.055f);
						b.Round(V(0.06f, 0.003f, -0.075f), V(0.06f, 0.013f, -0.075f), 0.02f, 0.02f, 8);
					}
					break;
				case 11:
					// Jars with lids, phials, bunches of herbs.
					if (odd == 2)
					{
						b.Use(Swatch.Leaf);
						for (int s = 0; s < 5; s++) b.Tube(new[] { V(0.09f, 0.012f, 0f), V(0f, 0.02f, (s - 2) * 0.012f), V(-0.1f, 0.03f, (s - 2) * 0.035f) }, 1f, 4, new[] { 0.004f, 0.012f, 0.006f });
						b.Use(Swatch.Rope);
						b.Round(V(0.045f, 0.015f, 0f), V(0.06f, 0.015f, 0f), 0.02f, 0.02f, 6);
						break;
					}
					b.Use(odd == 0 ? Swatch.Cream : new[] { Swatch.Purple, Swatch.Leaf, Swatch.Ember }[k % 9 / 3]);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.05f, 0f), new Vector2(0.062f, 0.05f), new Vector2(0.055f, 0.12f), new Vector2(0.035f, 0.14f), new Vector2(0.035f, 0.155f), new Vector2(0f, 0.155f) }, 10);
					b.Use(odd == 0 ? Swatch.BookBlue : Swatch.Bread);
					b.Lathe(V(0f, 0.15f, 0f), new[] { new Vector2(0.042f, 0f), new Vector2(0.042f, 0.015f), new Vector2(0.012f, 0.03f), new Vector2(0.014f, 0.045f), new Vector2(0f, 0.05f) }, 9);
					break;
				case 12:
					b.Heaped(V(0f, 0.01f, 0f), 0.12f, 0.1f, new[] { Swatch.Apple, Swatch.FlowerYellow, Swatch.Purple, Swatch.Leaf, Swatch.Ember }[k % 5], k % 5 == 2 ? 0.024f : 0.036f);
					break;
				case 13:
					b.Use(Swatch.FlowerWhite);
					b.Box(-0.13f, 0f, -0.13f, 0.13f, 0.02f, 0.13f, 0.01f);
					for (int s = -1; s <= 1; s += 2) Fish(b, V(s * 0.055f, 0.045f, 0f), 0.26f, s * 6f, odd == 1 ? Swatch.Apple : Swatch.Steel);
					break;
				case 14:
					b.Use(Swatch.Clay);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.05f, 0f), new Vector2(0.1f, 0.05f), new Vector2(0.105f, 0.065f), new Vector2(0.09f, 0.06f) }, 10);
					b.Use(new[] { Swatch.Ember, Swatch.FlowerYellow, Swatch.BookRed, Swatch.Leaf, Swatch.Leather, Swatch.Soot }[k % 6]);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.095f, 0.055f), new Vector2(0.03f, 0.13f), new Vector2(0f, 0.15f) }, 10);
					break;
				default:
					Swatch rind = new[] { Swatch.Straw, Swatch.Red, Swatch.Cream, Swatch.Wax }[k % 4];
					b.Use(rind);
					if (odd != 1) b.Lathe(Vector3.zero, new[] { new Vector2(0.1f, 0f), new Vector2(0.11f, 0.02f), new Vector2(0.11f, 0.06f), new Vector2(0.1f, 0.08f), new Vector2(0f, 0.08f) }, 12);
					else
					{
						// One cut open: a quarter is gone and the holes show.
						b.Lathe(Vector3.zero, new[] { new Vector2(0.12f, 0f), new Vector2(0.12f, 0.09f), new Vector2(0f, 0.09f) }, 12, 60f, 340f);
						b.Use(Swatch.Straw);
						foreach (float a in new[] { 60f, 340f })
						{
							Vector3 o = On(a, 0.119f), up = V(0f, 0.089f, 0f);
							if (a > 100f) b.Quad(Vector3.zero, up, o + up, o); else b.Quad(o, o + up, up, Vector3.zero);
						}
					}
					break;
			}
			b.Pop();
		}

		/// <summary>A trade's emblem standing out of a sign board, about 0.5 m high, facing +z.</summary>
		private static void Emblem(PieceBuilder b, int trade)
		{
			const float z0 = 0.022f, z1 = 0.05f;
			if (!b.Middling)
			{
				b.Use(FarTones[trade % FarTones.Length]);
				b.Box(-0.14f, -0.18f, z0, 0.14f, 0.18f, z1, 0f, -1, Faces.Back);
				return;
			}
			void Cut(params Vector2[] outline) => b.Extrude(outline, z0, z1, 0.004f, -1, false);
			void Line(float r, params Vector3[] path) => b.Tube(path, r, 5);
			void Disc(float x, float y, float r, float to = z1)
			{
				b.Push(V(x, y, 0f), V(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(r, z0), new Vector2(r, to - 0.006f), new Vector2(r - 0.006f, to), new Vector2(0f, to) }, 14);
				b.Pop();
			}
			Vector2 P(float x, float y) => new Vector2(x, y);
			b.Use(Swatch.Gold);
			switch (trade)
			{
				case 0:
					// Shears, open.
					for (int k = -1; k <= 1; k += 2)
					{
						b.Use(Swatch.Steel);
						if (k > 0) Cut(P(-0.02f, -0.02f), P(0.03f, -0.03f), P(0.12f, 0.26f), P(0.07f, 0.23f));
						else Cut(P(-0.07f, 0.23f), P(-0.12f, 0.26f), P(-0.03f, -0.03f), P(0.02f, -0.02f));
						b.Use(Swatch.Gold);
						Line(0.013f, V(k * 0.01f, 0f, 0.04f), V(-k * 0.06f, -0.12f, 0.04f));
						b.Tube(WorksParts.Ellipse(V(-k * 0.085f, -0.18f, 0.04f), 0.05f, 0.07f, 10), 0.014f, 5, null, false);
					}
					Disc(0f, -0.01f, 0.02f, 0.06f);
					break;
				case 1:
					// A satchel with its flap buckled down.
					b.Use(Swatch.Leather);
					Cut(P(-0.17f, 0.07f), P(-0.2f, -0.18f), P(-0.15f, -0.23f), P(0.15f, -0.23f), P(0.2f, -0.18f), P(0.17f, 0.07f));
					Line(0.014f, V(-0.16f, 0.05f, 0.035f), V(-0.12f, 0.19f, 0.035f), V(0f, 0.25f, 0.035f), V(0.12f, 0.19f, 0.035f), V(0.16f, 0.05f, 0.035f));
					b.Use(Swatch.BookRed);
					b.Extrude(new[] { P(-0.18f, 0.09f), P(-0.17f, -0.05f), P(0f, -0.13f), P(0.17f, -0.05f), P(0.18f, 0.09f) }, z1, 0.064f, 0.004f, -1, false);
					b.Use(Swatch.Gold);
					b.Tube(WorksParts.Ellipse(V(0f, -0.13f, 0.066f), 0.03f, 0.035f, 8), 0.009f, 5, null, false);
					break;
				case 2:
					b.Tube(new[] { V(-0.05f, 0.27f, 0.035f), V(0.08f, 0.18f, 0.035f), V(0.13f, 0.06f, 0.035f), V(0.1f, 0f, 0.035f), V(0.13f, -0.06f, 0.035f), V(0.08f, -0.18f, 0.035f), V(-0.05f, -0.27f, 0.035f) }, 1f, 6, new[] { 0.007f, 0.014f, 0.017f, 0.018f, 0.017f, 0.014f, 0.007f });
					b.Use(Swatch.Linen);
					Line(0.004f, V(-0.05f, 0.27f, 0.035f), V(-0.12f, 0f, 0.035f), V(-0.05f, -0.27f, 0.035f));
					Line(0.008f, V(-0.2f, 0f, 0.045f), V(0.2f, 0f, 0.045f));
					b.Use(Swatch.Steel);
					Cut(P(0.17f, 0.035f), P(0.17f, -0.035f), P(0.26f, 0f));
					b.Use(Swatch.Red);
					Cut(P(-0.25f, 0.035f), P(-0.22f, 0f), P(-0.25f, -0.035f), P(-0.17f, -0.03f), P(-0.14f, 0f), P(-0.17f, 0.03f));
					break;
				case 3:
					b.Use(Swatch.Leather);
					Cut(P(-0.12f, 0.24f), P(-0.11f, -0.02f), P(-0.13f, -0.16f), P(0.18f, -0.16f), P(0.19f, -0.1f), P(0.1f, -0.04f), P(0.03f, 0.02f), P(0.04f, 0.25f));
					b.Use(Swatch.Gold);
					Cut(P(-0.14f, -0.165f), P(-0.14f, -0.23f), P(-0.05f, -0.23f), P(-0.04f, -0.19f), P(0.2f, -0.19f), P(0.2f, -0.165f));
					Cut(P(-0.13f, 0.27f), P(-0.13f, 0.21f), P(0.05f, 0.21f), P(0.05f, 0.28f));
					break;
				case 4:
					b.Tube(WorksParts.Ellipse(V(0f, -0.06f, 0.04f), 0.13f, 0.14f, 16), 0.022f, 6, null, false);
					b.Use(Surface.Crystal);
					Cut(P(-0.1f, 0.2f), P(0f, 0.08f), P(0.1f, 0.2f), P(0.05f, 0.26f), P(-0.05f, 0.26f));
					break;
				case 5:
					for (int k = -1; k <= 1; k++)
					{
						float top = k == 0 ? 0.13f : 0.04f;
						b.Use(Swatch.Cream);
						b.Round(V(k * 0.12f, -0.16f, 0.05f), V(k * 0.12f, top, 0.05f), 0.03f, 0.028f, 9);
						b.Use(Swatch.Flame);
						b.Lathe(V(k * 0.12f, top + 0.01f, 0.05f), new[] { new Vector2(0.008f, 0f), new Vector2(0.02f, 0.03f), new Vector2(0f, 0.09f) }, 6);
					}
					b.Use(Swatch.Gold);
					b.Box(-0.18f, -0.2f, z0, 0.18f, -0.15f, 0.08f, 0.008f);
					break;
				case 6:
					// A compass rose.
					for (int k = 0; k < 8; k++)
					{
						float r = k % 2 == 0 ? 0.27f : 0.16f;
						b.Push(Vector3.zero, V(0f, 0f, k * 45f));
						b.Use(k % 2 == 0 ? Swatch.Gold : Swatch.Red);
						b.Extrude(new[] { P(-0.045f, 0.045f), P(0.045f, 0.045f), P(0f, r) }, z0, k % 2 == 0 ? z1 : 0.04f, 0f, -1, false);
						b.Pop();
					}
					Disc(0f, 0f, 0.05f, 0.06f);
					break;
				case 7:
					b.Use(Swatch.FlowerWhite);
					Cut(P(-0.1f, -0.12f), P(-0.02f, -0.12f), P(0.09f, 0.03f), P(0.15f, 0.2f), P(0.14f, 0.28f), P(0.03f, 0.2f), P(-0.06f, 0.05f));
					b.Use(Swatch.Soot);
					Line(0.007f, V(-0.13f, -0.25f, 0.05f), V(-0.05f, -0.08f, 0.055f), V(0.13f, 0.26f, 0.055f));
					b.Use(Swatch.Gold);
					Cut(P(-0.22f, -0.2f), P(-0.2f, -0.28f), P(-0.06f, -0.28f), P(-0.04f, -0.2f));
					break;
				case 8:
					// A pretzel.
					b.Use(Swatch.Bread);
					Vector3[] half = { V(0.13f, -0.19f, 0.07f), V(0.05f, -0.05f, 0.075f), V(-0.03f, 0.04f, 0.055f), V(-0.12f, 0.16f, 0.045f), V(-0.22f, 0.13f, 0.045f), V(-0.24f, 0f, 0.045f), V(-0.16f, -0.16f, 0.045f), V(0f, -0.22f, 0.045f) };
					var dough = new List<Vector3>(half);
					for (int k = half.Length - 2; k >= 0; k--) dough.Add(V(-half[k].x, half[k].y, half[k].z + (k < 3 ? 0.012f * (k - 1) : 0f)));
					b.Tube(Smooth(dough.ToArray(), 2), 0.03f, 6);
					break;
				case 9:
					b.Use(Surface.Furniture);
					Cut(P(-0.12f, 0.22f), P(-0.17f, 0.08f), P(-0.17f, -0.08f), P(-0.12f, -0.22f), P(0.12f, -0.22f), P(0.17f, -0.08f), P(0.17f, 0.08f), P(0.12f, 0.22f));
					b.Use(Swatch.Iron);
					foreach (float y in new[] { -0.16f, -0.05f, 0.05f, 0.16f }) b.Box(-0.165f, y - 0.013f, z1 - 0.004f, 0.165f, y + 0.013f, z1 + 0.008f, 0.002f);
					break;
				case 10:
					b.Tube(WorksParts.Ellipse(V(0f, 0.16f, 0.04f), 0.075f, 0.08f, 12), 0.02f, 6, null, false);
					b.Round(V(0f, 0.08f, 0.04f), V(0f, -0.26f, 0.04f), 0.018f, 0.018f, 7);
					Cut(P(0.01f, -0.13f), P(0.01f, -0.24f), P(0.11f, -0.24f), P(0.11f, -0.19f), P(0.07f, -0.19f), P(0.07f, -0.17f), P(0.11f, -0.17f), P(0.11f, -0.13f));
					break;
				case 11:
					Cut(P(-0.15f, 0.05f), P(-0.11f, -0.13f), P(-0.05f, -0.17f), P(-0.09f, -0.23f), P(0.09f, -0.23f), P(0.05f, -0.17f), P(0.11f, -0.13f), P(0.15f, 0.05f));
					b.Use(Swatch.Cream);
					Line(0.018f, V(0.02f, 0.04f, 0.035f), V(0.16f, 0.26f, 0.035f));
					b.Use(Swatch.Leaf);
					Cut(P(-0.12f, 0.06f), P(-0.04f, 0.06f), P(-0.03f, 0.16f), P(-0.09f, 0.24f), P(-0.14f, 0.15f));
					break;
				case 12:
					b.Use(Swatch.Apple);
					b.Ball(V(-0.05f, -0.05f, 0.03f), V(0.14f, 0.14f, 0.05f), 14);
					b.Ball(V(0.05f, -0.05f, 0.03f), V(0.14f, 0.14f, 0.05f), 14);
					b.Use(Swatch.Leather);
					Line(0.01f, V(0f, 0.06f, 0.05f), V(0.02f, 0.2f, 0.05f));
					b.Use(Swatch.Leaf);
					Cut(P(0.02f, 0.13f), P(0.09f, 0.12f), P(0.17f, 0.2f), P(0.08f, 0.2f));
					break;
				case 13:
					b.Use(Swatch.Steel);
					Cut(P(-0.25f, 0f), P(-0.16f, -0.08f), P(0f, -0.1f), P(0.13f, -0.04f), P(0.25f, -0.12f), P(0.21f, 0f), P(0.25f, 0.12f), P(0.13f, 0.04f), P(0f, 0.1f), P(-0.16f, 0.08f));
					b.Use(Swatch.Soot);
					Disc(-0.16f, 0.02f, 0.014f, 0.056f);
					break;
				case 14:
					// Peppers on a string.
					for (int k = -1; k <= 1; k++)
					{
						b.Use(k == 0 ? Swatch.Red : Swatch.Ember);
						b.Tube(new[] { V(k * 0.06f, 0.12f, 0.045f), V(k * 0.12f, 0.02f, 0.05f), V(k * 0.15f, -0.12f, 0.045f), V(k * 0.12f, -0.22f, 0.04f) }, 1f, 7, new[] { 0.03f, 0.045f, 0.032f, 0.004f });
						b.Use(Swatch.Leaf);
						Line(0.009f, V(k * 0.06f, 0.12f, 0.045f), V(k * 0.02f, 0.21f, 0.045f), V(0f, 0.26f, 0.045f));
					}
					break;
				default:
					b.Use(Swatch.FlowerYellow);
					Cut(P(-0.24f, -0.12f), P(0.2f, -0.12f), P(0.2f, 0.03f), P(-0.24f, 0.0f));
					b.Use(Swatch.Straw);
					Cut(P(-0.24f, 0.01f), P(0.2f, 0.04f), P(0.1f, 0.16f));
					b.Use(Swatch.Leather);
					foreach (Vector3 h in new[] { V(-0.14f, -0.06f, 0.02f), V(0f, -0.03f, 0.028f), V(0.12f, -0.07f, 0.022f) }) Disc(h.x, h.y, h.z, 0.053f);
					break;
			}
		}
	}
}
