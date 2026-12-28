using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Carts, wagons, a caravan, a sled; signs and marks along the road; shows.</summary>
	internal static partial class MarketParts
	{
		private static void Carts(List<BuiltinPiece> list)
		{
			Facing[] loads = { Facing.Any, Facing.Thatch, Facing.Cloth, Facing.Timber };
			for (int i = 0; i < loads.Length; i++)
			{
				int load = i;
				list.Add(MarketPart.Cart, loads[i], i == 0 ? "Cart" : i == 1 ? "Cart Of Hay" : i == 2 ? "Cart Of Sacks" : "Cart Of Casks", b =>
				{
					// It rests on its shafts, so the whole bed leans forward about the axle.
					const float r = 0.68f;
					b.Wheel(V(-0.85f, r, -0.2f), r, 0.08f, 12, 8f);
					b.Wheel(V(0.85f, r, -0.2f), r, 0.08f, 12, 21f);
					b.Use(Surface.Timber);
					b.Round(V(-0.95f, r, -0.2f), V(0.95f, r, -0.2f), 0.05f, 0.05f, 8);
					b.Push(V(0f, r + 0.08f, -0.2f), V(12f, 0f, 0f));
					foreach (float x in new[] { -0.5f, 0.5f })
					{
						b.Use(Surface.Timber);
						b.Beam(V(x, 0f, -1.1f), V(x, 0f, 1.05f), 0.08f, 0.1f, Up, 0.012f);
						b.Bent(new[] { V(x, 0f, 1f), V(x * 0.98f, 0.03f, 1.7f), V(x * 0.85f, 0.1f, 2.4f), V(x * 0.84f, 0.06f, 2.9f) }, 0.036f);
					}
					b.Boards(-0.66f, -1.15f, 0.66f, 1.05f, 0.05f, 0.085f, 0.19f, false);
					for (int k = -1; k <= 1; k += 2)
					{
						for (int s = 0; s < 4; s++) { b.Use(Surface.Furniture); b.Beam(V(k * 0.65f, 0.05f, -1f + s * 0.63f), V(k * 0.76f, 0.56f, -1f + s * 0.63f), 0.05f, 0.05f, V(0f, 0f, 1f), 0.008f); }
						foreach (float y in new[] { 0.14f, 0.33f, 0.5f }) { b.Use(Surface.Furniture); b.Beam(V(k * (0.66f + y * 0.2f), y, -1.13f), V(k * (0.66f + y * 0.2f), y, 1.04f), 0.03f, 0.13f, Up, 0.008f); }
					}
					for (int y = 0; y < 2; y++) { b.Wood(-0.68f, 0.1f + y * 0.2f, 1.0f, 0.68f, 0.28f + y * 0.2f, 1.035f, 0); if (load != 3) b.Wood(-0.68f, 0.1f + y * 0.2f, -1.14f, 0.68f, 0.28f + y * 0.2f, -1.105f, 0); }
					if (load == 1) b.HayHeap(V(0f, 0.35f, -0.05f), V(0.95f, 0.85f, 1.35f), 7, 34, 0.09f);
					if (load == 2) for (int k = 0; k < 7; k++) b.Sack(V(-0.4f + k % 3 * 0.4f, 0.09f + k / 6 * 0.4f, -0.8f + k / 3 * 0.55f), 0.95f, k * 53f, k % 3 * 5f, k == 4, Swatch.Straw);
					if (load == 3) for (int k = 0; k < 5; k++) b.Cask(V(-0.33f + k % 2 * 0.66f, 0.085f, -0.75f + k / 2 * 0.66f), 0.29f, 0.78f);
					b.Pop();
					b.Solid(V(0f, 0.75f, -0.1f), V(1.7f, 1.2f, 2.3f));
				});
			}
			for (int i = 0; i < 2; i++)
			{
				bool covered = i == 1;
				list.Add(MarketPart.Wagon, covered ? Facing.Cloth : Facing.Any, covered ? "Wagon Covered" : "Wagon", b =>
				{
					foreach (float x in new[] { -0.88f, 0.88f })
					{
						b.Wheel(V(x, 0.62f, -1.1f), 0.62f, 0.08f, 12, 11f);
						b.Wheel(V(x, 0.5f, 1.15f), 0.5f, 0.08f, 10, 4f);
					}
					b.Use(Surface.Timber);
					b.Beam(V(-0.95f, 0.62f, -1.1f), V(0.95f, 0.62f, -1.1f), 0.12f, 0.12f, Up, 0.015f);
					b.Beam(V(-0.95f, 0.5f, 1.15f), V(0.95f, 0.5f, 1.15f), 0.12f, 0.12f, Up, 0.015f);
					b.Wood(-0.42f, 0.66f, -1.18f, 0.42f, 0.9f, -1.02f, 0, Surface.Timber);
					b.Wood(-0.42f, 0.55f, 1.07f, 0.42f, 0.9f, 1.23f, 0, Surface.Timber);
					b.Use(Surface.Timber);
					b.Beam(V(0f, 0.62f, -1.4f), V(0f, 0.52f, 1.3f), 0.1f, 0.12f, Up, 0.015f);
					b.Beam(V(0f, 0.5f, 1.2f), V(0f, 0.18f, 4f), 0.09f, 0.1f, Up, 0.015f);
					b.Beam(V(-0.55f, 0.24f, 3.6f), V(0.55f, 0.24f, 3.6f), 0.06f, 0.07f, Up, 0.01f);
					// The box: sides that flare, a seat across the front.
					b.Boards(-0.62f, -1.75f, 0.62f, 1.6f, 0.9f, 0.95f, 0.21f, false);
					for (int k = -1; k <= 1; k += 2)
					{
						for (int y = 0; y < 3; y++) { b.Use(covered ? Surface.Paint : Surface.Furniture); b.Beam(V(k * (0.64f + y * 0.05f), 1.02f + y * 0.19f, -1.78f), V(k * (0.64f + y * 0.05f), 1.02f + y * 0.19f, 1.62f), 0.035f, 0.18f, V(k * 0.25f, 1f, 0f), 0.008f); }
						for (int s = 0; s < 4; s++) { b.Use(Surface.Timber); b.Beam(V(k * 0.67f, 0.88f, -1.5f + s), V(k * 0.81f, 1.55f, -1.5f + s), 0.06f, 0.06f, V(0f, 0f, 1f), 0.01f); }
						b.Use(Surface.Timber);
						b.Beam(V(k * 0.68f, 0.92f, k * 0f + 1.0f), V(k * 0.9f, 0.55f, 1.15f), 0.03f, 0.03f, V(0f, 0f, 1f), 0f);
					}
					for (int y = 0; y < 3; y++) foreach (float z in new[] { -1.76f, 1.6f }) b.Wood(-0.64f - y * 0.05f, 0.94f + y * 0.19f, z - 0.018f, 0.64f + y * 0.05f, 1.12f + y * 0.19f, z + 0.018f, 0, covered ? Surface.Paint : Surface.Furniture);
					b.Wood(-0.72f, 1.5f, 1.2f, 0.72f, 1.55f, 1.62f, 0);
					b.SolidBetween(-0.92f, 0f, -1.8f, 0.92f, covered ? 2.6f : 1.6f, 1.65f);
					if (covered)
					{
						// Hoops of ash, canvas drawn tight over them and gathered at both ends.
						int along = b.Fine ? 12 : 5, round = b.Fine ? 12 : 6;
						b.Use(Surface.Canvas);
						b.Sheet((u, v) =>
						{
							float z = 1.95f - v * 3.95f, belly = 1f + 0.035f * (float)Math.Abs(Math.Sin(v * Math.PI * 4.0)), end = Math.Abs(v - 0.5f) * 2f;
							double a = Math.PI * u;
							float half = 0.86f * belly * (1f - 0.12f * (float)Math.Pow(end, 6)), high = 1.35f * belly * (1f + 0.06f * end);
							return V((float)Math.Cos(a) * half, 1.42f + (float)Math.Pow(Math.Sin(a), 0.75) * high, z);
						}, round, along);
						b.Use(Surface.Furniture);
						foreach (float z in new[] { 1.9f, -1.95f })
						{
							var hoop = new List<Vector3>();
							for (int k = 0; k <= 10; k++) { double a = Math.PI * k / 10; hoop.Add(V((float)Math.Cos(a) * 0.76f, 1.4f + (float)Math.Pow(Math.Sin(a), 0.75) * 1.4f, z)); }
							b.Tube(hoop, 0.022f, 5);
						}
					}
					else
					{
						b.Sack(V(-0.3f, 0.95f, -1.3f), 1f, 20f);
						b.Sack(V(0.25f, 0.95f, -1.35f), 1f, 80f);
						b.Cask(V(-0.28f, 0.95f, -0.5f), 0.29f, 0.8f);
						b.Cask(V(0.32f, 0.95f, -0.45f), 0.29f, 0.8f);
						b.Wood(-0.5f, 0.95f, 0.1f, 0.35f, 1.45f, 0.7f, 0, Surface.Board, 0.02f);
					}
				});
			}
			list.Add(MarketPart.Caravan, Facing.Any, "Caravan", b =>
			{
				const float x = 0.95f, zf = 1.55f, zb = -1.65f, floor = 0.95f, eave = 2.45f;
				foreach (float side in new[] { -1f, 1f })
				{
					b.Wheel(V(side * 1.02f, 0.58f, -0.95f), 0.58f, 0.08f, 12, 7f, Surface.Paint);
					b.Wheel(V(side * 0.88f, 0.42f, 1.0f), 0.42f, 0.08f, 10, 3f, Surface.Paint);
				}
				b.Use(Surface.Timber);
				b.Beam(V(-1.08f, 0.58f, -0.95f), V(1.08f, 0.58f, -0.95f), 0.1f, 0.1f, Up, 0.015f);
				b.Beam(V(-0.95f, 0.42f, 1f), V(0.95f, 0.42f, 1f), 0.1f, 0.1f, Up, 0.015f);
				foreach (float side in new[] { -0.5f, 0.5f }) b.Beam(V(side, 0.82f, zb), V(side, 0.82f, zf + 0.5f), 0.1f, 0.18f, Up, 0.015f);
				b.Wood(-0.4f, 0.46f, 0.92f, 0.4f, 0.75f, 1.08f, 0, Surface.Timber);
				b.Boards(-x, zb, x, zf + 0.55f, floor - 0.06f, floor, 0.2f, false);
				// Walls lean out a little; ribs and rails are picked out in another colour.
				const float lean = 0.12f;
				b.Use(Surface.Board);
				b.Hexa(new[] { V(-x, floor, zb), V(x, floor, zb), V(-x - lean, eave, zb), V(x + lean, eave, zb), V(-x, floor, zf), V(x, floor, zf), V(-x - lean, eave, zf), V(x + lean, eave, zf) }, 0f, 2, Faces.Top | Faces.Bottom);
				if (b.Middling)
				{
					foreach (float side in new[] { -1f, 1f })
					{
						for (int k = 0; k < 6; k++) { b.Use(Surface.Paint); float z = zb + 0.04f + k * (zf - zb - 0.08f) / 5f; b.Beam(V(side * (x + 0.02f), floor, z), V(side * (x + lean + 0.02f), eave, z), 0.05f, 0.06f, V(0f, 0f, 1f), 0.008f); }
						b.Use(Swatch.Gold);
						b.Beam(V(side * (x + 0.035f), floor + 0.52f, zb), V(side * (x + 0.035f), floor + 0.52f, zf), 0.05f, 0.05f, Up, 0.008f);
						// A window with shutters.
						b.Push(V(side * (x + 0.085f), floor + 0.72f, -0.05f), V(0f, side * 90f, 0f));
						b.Use(Surface.Glass);
						b.Quad(V(0.27f, 0f, 0f), V(0.27f, 0.55f, 0f), V(-0.27f, 0.55f, 0f), V(-0.27f, 0f, 0f));
						foreach (float s in new[] { -0.3f, 0.26f }) b.Wood(s, -0.03f, -0.03f, s + 0.04f, 0.6f, 0.03f, 1, Surface.Paint);
						b.Wood(-0.32f, 0.56f, -0.03f, 0.32f, 0.61f, 0.045f, 0, Surface.Paint);
						b.Wood(-0.32f, -0.05f, -0.03f, 0.32f, 0f, 0.05f, 0, Surface.Paint);
						foreach (float s in new[] { -0.6f, 0.34f }) b.Wood(s, -0.01f, 0f, s + 0.26f, 0.57f, 0.025f, 1, Surface.Paint);
						b.Mark(MarkKind.Window, V(0f, 0.3f, 0.12f), 0.6f);
						b.Pop();
					}
				}
				// A barrel roof on carved brackets, longer than the box at both ends.
				int round = b.Fine ? 12 : 6;
				var outer = new Vector3[round + 1, 2];
				var under = new Vector3[round + 1, 2];
				for (int k = 0; k <= round; k++)
				{
					double a = Math.PI * k / round;
					float px = (float)Math.Cos(a) * (x + lean + 0.16f), py = eave - 0.04f + (float)Math.Pow(Math.Sin(a), 0.85) * 0.72f;
					outer[k, 0] = V(px, py, zf + 0.62f);
					outer[k, 1] = V(px, py, zb - 0.22f);
					under[k, 0] = V(px * 0.965f, py - 0.05f, zb - 0.22f);
					under[k, 1] = V(px * 0.965f, py - 0.05f, zf + 0.62f);
				}
				b.Use(Surface.Cloth);
				b.Net(FarmParts.Backwards(outer), 50f);
				b.Use(Surface.Board);
				b.Net(FarmParts.Backwards(under), 50f);
				for (int k = 0; k < round; k++)
				{
					// The rims of the roof, and the round tops of the end walls.
					b.Use(Swatch.Gold);
					b.Quad(outer[k, 0], outer[k + 1, 0], under[k + 1, 1], under[k, 1]);
					b.Quad(under[k, 0], under[k + 1, 0], outer[k + 1, 1], outer[k, 1]);
					b.Use(Surface.Board);
					Vector3 a = under[k, 1], c = under[k + 1, 1];
					b.Triangle(V(0f, eave - 0.05f, zf), V(c.x, c.y, zf), V(a.x, a.y, zf));
					b.Triangle(V(0f, eave - 0.05f, zb), V(a.x, a.y, zb), V(c.x, c.y, zb));
				}
				// The door in two halves, a porch board and steps.
				b.Wood(-0.38f, floor, zf, 0.38f, floor + 0.78f, zf + 0.04f, 1, Surface.Paint);
				b.Wood(-0.38f, floor + 0.8f, zf, 0.38f, floor + 1.5f, zf + 0.04f, 1, Surface.Paint);
				b.Use(Swatch.Gold);
				if (b.Fine) { b.Ball(V(0.3f, floor + 0.7f, zf + 0.06f), V(0.025f, 0.025f, 0.025f), 6); b.Extrude(new[] { new Vector2(0f, floor + 1.0f), new Vector2(0.1f, floor + 1.15f), new Vector2(0f, floor + 1.3f), new Vector2(-0.1f, floor + 1.15f) }, zf + 0.04f, zf + 0.055f, 0.004f, -1, false); }
				foreach (float side in new[] { -1f, 1f }) b.Beam(V(side * (x + 0.02f), floor, zf + 0.5f), V(side * (x + lean), eave, zf + 0.5f), 0.06f, 0.06f, V(0f, 0f, 1f), 0.01f);
				for (int k = 0; k < 3; k++) b.Wood(-0.36f, 0.2f + k * 0.24f, zf + 1.18f - k * 0.2f, 0.36f, 0.24f + k * 0.24f, zf + 1.42f - k * 0.2f, 0);
				foreach (float side in new[] { -0.38f, 0.38f }) { b.Use(Surface.Furniture); b.Beam(V(side, 0f, zf + 1.42f), V(side, 0.92f, zf + 0.6f), 0.04f, 0.12f, Up, 0.008f); }
				b.Use(Swatch.Iron);
				b.Round(V(-0.5f, eave + 0.4f, -0.9f), V(-0.5f, eave + 1.1f, -0.9f), 0.055f, 0.055f, 8);
				b.Lathe(V(-0.5f, eave + 1.13f, -0.9f), new[] { new Vector2(0.12f, 0f), new Vector2(0f, 0.09f) }, 9);
				b.Mark(MarkKind.Smoke, V(-0.5f, eave + 1.2f, -0.9f), 0.35f);
				b.Mark(MarkKind.Lantern, V(0.62f, floor + 1.15f, zf + 0.3f), 0.8f);
				b.Use(Swatch.Iron);
				b.Box(0.56f, floor + 1.0f, zf + 0.24f, 0.68f, floor + 1.03f, zf + 0.36f, 0.004f);
				b.Lathe(V(0.62f, floor + 1.26f, zf + 0.3f), new[] { new Vector2(0.075f, 0f), new Vector2(0.01f, 0.07f), new Vector2(0f, 0.2f) }, 6);
				b.Use(Swatch.Flame);
				b.Round(V(0.62f, floor + 1.03f, zf + 0.3f), V(0.62f, floor + 1.26f, zf + 0.3f), 0.045f, 0.045f, 6);
				b.SolidBetween(-1.08f, 0f, zb - 0.05f, 1.08f, 3.1f, zf + 0.05f);
				b.SolidBetween(-0.95f, 0.3f, zf, 0.95f, floor, zf + 0.55f);
				b.SolidBetween(-0.38f, 0f, zf + 0.5f, 0.38f, 0.6f, zf + 1.4f);
			});
			list.Add(MarketPart.HandCart, Facing.Any, "Hand Cart", b =>
			{
				b.Wheel(V(-0.52f, 0.4f, -0.1f), 0.4f, 0.06f, 9, 12f);
				b.Wheel(V(0.52f, 0.4f, -0.1f), 0.4f, 0.06f, 9, 30f);
				b.Use(Surface.Timber);
				b.Round(V(-0.6f, 0.4f, -0.1f), V(0.6f, 0.4f, -0.1f), 0.03f, 0.03f, 7);
				b.Boards(-0.42f, -0.8f, 0.42f, 0.6f, 0.5f, 0.54f, 0.17f, false);
				foreach (float x in new[] { -0.4f, 0.4f })
				{
					b.Wood(x - 0.03f, 0.43f, -0.85f, x + 0.03f, 0.5f, 0.65f, 2, Surface.Timber);
					b.Bent(new[] { V(x, 0.46f, 0.6f), V(x * 0.95f, 0.55f, 1.0f), V(x * 0.8f, 0.78f, 1.45f) }, 0.024f);
					b.Wood(x - 0.018f, 0.54f, -0.8f, x + 0.018f, 0.72f, 0.6f, 2);
					b.Wood(x - 0.025f, 0f, 0.42f, x + 0.025f, 0.46f, 0.48f, 1);
				}
				b.Wood(-0.4f, 0.54f, -0.82f, 0.4f, 0.72f, -0.785f, 0);
				b.Use(Surface.Furniture);
				b.Round(V(-0.34f, 0.77f, 1.44f), V(0.34f, 0.77f, 1.44f), 0.02f, 0.02f, 6);
				for (int k = 0; k < 3; k++) b.Basket(V(-0.2f + k % 2 * 0.4f, 0.54f, -0.5f + k * 0.38f), 0.19f, 0.17f, k == 0 ? Swatch.Apple : k == 1 ? Swatch.Leaf : Swatch.Bread, 0.05f);
				b.Solid(V(0f, 0.45f, -0.1f), V(1.1f, 0.85f, 1.4f));
				b.SolidBetween(-0.43f, 0.45f, 0.6f, 0.43f, 0.82f, 1.48f);
			});
			list.Add(MarketPart.Sled, Facing.Any, "Sled", b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Timber);
					b.Bent(Smooth(new[] { V(k * 0.42f, 0.05f, -1.25f), V(k * 0.42f, 0.03f, 0f), V(k * 0.42f, 0.05f, 0.95f), V(k * 0.4f, 0.2f, 1.35f), V(k * 0.38f, 0.5f, 1.5f), V(k * 0.36f, 0.62f, 1.38f) }, 2), 0.035f);
					for (int s = 0; s < 4; s++) b.Wood(k * 0.42f - 0.025f, 0.05f, -1.05f + s * 0.6f, k * 0.42f + 0.025f, 0.36f, -0.99f + s * 0.6f, 1);
					b.Wood(k * 0.42f - 0.03f, 0.34f, -1.25f, k * 0.42f + 0.03f, 0.4f, 1.1f, 2);
				}
				for (int s = 0; s < 6; s++) b.Wood(-0.5f, 0.4f, -1.2f + s * 0.42f, 0.5f, 0.43f, -1.02f + s * 0.42f, 0);
				b.Use(Swatch.Sack);
				b.Boulder(V(0f, 0.6f, -0.35f), V(0.46f, 0.34f, 0.8f), 0.18f, b.Fine ? 6 : 3, 0.43f);
				b.Wood(-0.3f, 0.43f, 0.45f, 0.3f, 0.78f, 0.95f, 0, Surface.Board, 0.015f);
				b.Use(Swatch.Rope);
				if (b.Middling) foreach (float z in new[] { -0.75f, -0.35f, 0.05f })
				{
					double w = Math.Sqrt(Math.Max(0.1, 1.0 - Math.Pow((z + 0.35f) / 0.8f, 2)));
					var over = new List<Vector3>();
					for (int k = 0; k <= 8; k++) { double a = Math.PI * k / 8; over.Add(V((float)(Math.Cos(a) * 0.5 * (0.4 + 0.6 * w)), 0.45f + (float)(Math.Sin(a) * 0.53 * w), z)); }
					b.Tube(over, 0.014f, 4);
				}
				b.Use(Swatch.Rope);
				b.RopeLine(V(-0.36f, 0.5f, 1.48f), V(0f, 0.04f, 2.3f), 0.1f, 0.014f, 5);
				b.RopeLine(V(0.36f, 0.5f, 1.48f), V(0f, 0.04f, 2.3f), 0.1f, 0.014f, 5);
				b.SolidBetween(-0.45f, 0f, -1.25f, 0.45f, 0.85f, 1.2f);
			});
		}

		// ── Signs and marks ──

		private static void Marks(List<BuiltinPiece> list)
		{
			FarmParts.Covered(list, MarketPart.NoticeBoard, "Notice Board", (b, cover) =>
			{
				foreach (float x in new[] { -0.95f, 0.95f })
				{
					b.Wood(x - 0.07f, -0.3f, -0.07f, x + 0.07f, 2.25f, 0.07f, 1, Surface.Timber, 0.015f);
					b.SolidBetween(x - 0.07f, 0f, -0.07f, x + 0.07f, 2.2f, 0.07f);
				}
				for (int k = 0; k < (b.Fine ? 6 : 1); k++) b.Wood(-0.9f, 0.85f + k * 0.2f, -0.03f, 0.9f, b.Fine ? 1.045f + k * 0.2f : 2.05f, 0.02f, 0, Surface.Board, 0.005f);
				b.Wood(-0.98f, 0.76f, -0.05f, 0.98f, 0.85f, 0.06f, 0, Surface.Timber);
				b.Gabled(-1.25f, 1.25f, 0.34f, 2.2f, 0.32f, cover, 0f, false);
				b.SolidBetween(-0.95f, 0.76f, -0.05f, 0.95f, 2.1f, 0.05f);
				if (!b.Middling) return;
				for (int k = 0; k < (b.Fine ? 11 : 5); k++)
				{
					float w = b.Random.Between(0.11f, 0.2f), h = b.Random.Between(0.14f, 0.26f), x = -0.72f + k % 6 * 0.28f + b.Random.Between(-0.04f, 0.04f), y = (k < 6 ? 1.62f : 1.18f) + b.Random.Between(-0.08f, 0.08f);
					b.Push(V(x, y, 0.024f), V(0f, 0f, b.Random.Between(-9f, 9f)));
					b.Use(k % 4 == 2 ? Swatch.Bread : Swatch.Paper);
					// The lower corners curl off the board.
					b.Sheet((u, v) => V((u - 0.5f) * w, (0.5f - v) * h, 0.004f + v * v * (0.012f + 0.02f * Math.Abs(u - 0.45f))), 2, 2);
					if (b.Fine)
					{
						b.Use(Swatch.Leather);
						for (int s = 0; s < 4; s++) b.Box(-w * 0.36f, h * 0.24f - s * h * 0.15f, 0.004f, w * (s == 3 ? 0.05f : 0.36f), h * 0.27f - s * h * 0.15f, 0.0085f + 0.0026f * s);
						b.Use(k % 3 == 0 ? Swatch.Red : Swatch.Iron);
						b.Ball(V(0f, h * 0.42f, 0.008f), V(0.012f, 0.012f, 0.008f), 5);
					}
					b.Pop();
				}
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(MarketPart.Signpost, Facing.Any, $"Signpost {i + 1}", b =>
				{
					b.Pole(V(0f, -0.4f, 0f), V(0.03f, 2.55f, 0f), 0.07f, 0.055f, 0.5f);
					b.Use(Surface.Rock);
					for (int k = 0; k < (b.Middling ? 6 : 3); k++) b.Stone(On(k * 60f, 0.19f), 0.13f);
					for (int k = 0; k < 2 + look; k++)
					{
						float turn = k * 118f + look * 35f, y = 2.3f - k * 0.29f, length = b.Random.Between(0.72f, 0.95f);
						b.Push(V(0.02f, y, 0f), V(0f, turn, 0f));
						b.Push(Vector3.zero, V(0f, 0f, b.Random.Between(-5f, 4f)));
						b.Use(k % 2 == 0 ? Surface.Board : Surface.Furniture);
						b.Extrude(new[] { new Vector2(-0.18f, -0.095f), new Vector2(length, -0.085f), new Vector2(length + 0.13f, 0f), new Vector2(length, 0.095f), new Vector2(-0.18f, 0.085f), new Vector2(-0.14f, 0f) }, 0.055f, 0.085f, 0.006f, 0);
						b.Use(Swatch.Soot);
						// Letters nobody can read from here: strokes cut with a hot iron.
						if (b.Fine) for (int s = 0; s < 6; s++) { float x = 0.08f + s * length * 0.13f; b.Box(x, -0.04f, 0.084f, x + 0.014f, 0.045f, 0.088f); if (s % 2 == 0) b.Box(x, 0.02f - s * 0.006f, 0.084f, x + 0.05f, 0.032f - s * 0.006f, 0.088f); }
						b.Use(Swatch.Iron);
						if (b.Fine) foreach (float yy in new[] { -0.05f, 0.05f }) b.Ball(V(0f, yy, 0.087f), V(0.011f, 0.011f, 0.007f), 5);
						b.Pop();
						b.Pop();
					}
					if (look == 1)
					{
						b.Use(Swatch.Iron);
						b.Tube(new[] { V(0.03f, 1.5f, 0.05f), V(0.03f, 1.52f, 0.2f), V(0.03f, 1.46f, 0.26f) }, 0.009f, 4);
						b.Lathe(V(0.03f, 1.36f, 0.26f), new[] { new Vector2(0.075f, 0f), new Vector2(0.01f, 0.07f), new Vector2(0f, 0.1f) }, 6);
						b.Box(-0.03f, 1.1f, 0.2f, 0.09f, 1.125f, 0.32f, 0.004f);
						b.Use(Swatch.Flame);
						b.Round(V(0.03f, 1.13f, 0.26f), V(0.03f, 1.35f, 0.26f), 0.04f, 0.04f, 6);
						b.Mark(MarkKind.Lantern, V(0.03f, 1.24f, 0.26f), 0.8f);
					}
					b.SolidBetween(-0.08f, 0f, -0.08f, 0.1f, 2.5f, 0.08f);
				});
			}
			list.Add(MarketPart.Milestone, Facing.Any, "Milestone", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Push(Vector3.zero, V(-3f, 0f, 2f));
				b.Extrude(new[] { new Vector2(-0.2f, -0.3f), new Vector2(0.2f, -0.3f), new Vector2(0.19f, 0.62f), new Vector2(0.14f, 0.76f), new Vector2(0f, 0.84f), new Vector2(-0.14f, 0.76f), new Vector2(-0.19f, 0.62f) }, -0.11f, 0.11f, 0.025f, 1);
				b.Use(Swatch.Soot);
				if (b.Fine)
				{
					// Strokes for the miles, a line under them.
					for (int k = 0; k < 3; k++) b.Box(-0.075f + k * 0.055f, 0.38f, 0.108f, -0.053f + k * 0.055f, 0.6f, 0.1125f);
					b.Box(-0.12f, 0.3f, 0.108f, 0.12f, 0.32f, 0.1125f);
					b.Box(-0.08f, 0.16f, 0.108f, 0.08f, 0.18f, 0.1125f);
				}
				b.Pop();
				b.Use(Surface.Moss);
				b.Boulder(V(0.05f, 0f, 0.08f), V(0.32f, 0.09f, 0.2f), 0.5f, 3);
				if (b.Middling) b.Boulder(V(-0.12f, 0.68f, 0f), V(0.1f, 0.07f, 0.1f), 0.5f, 2);
				b.SolidBetween(-0.2f, 0f, -0.12f, 0.2f, 0.8f, 0.12f);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(MarketPart.Cairn, look < 2 ? Facing.Any : Facing.Stone, look < 2 ? $"Cairn {i + 1}" : "Cairn Of Slabs", b =>
				{
					int stones = b.Fine ? 30 : b.Middling ? 16 : 8, rows = 5;
					if (look == 2)
					{
						// Slabs laid flat, each smaller than the one below; a bronze token leans on the top one.
						for (int k = 0; k < (b.Middling ? 12 : 6); k++)
						{
							float t = k / (b.Middling ? 12f : 6f), w = 0.62f * (1f - t * 0.72f), h = b.Middling ? 0.115f : 0.23f;
							b.Use(Surface.StoneTrim);
							b.Push(V(b.Random.Between(-0.05f, 0.05f), k * h - 0.04f, b.Random.Between(-0.05f, 0.05f)), V(b.Random.Between(-3f, 3f), b.Random.Between(0f, 180f), b.Random.Between(-3f, 3f)));
							b.Worn(-w, 0f, -w * b.Random.Between(0.65f, 0.95f), w, h * 0.96f, w * b.Random.Between(0.65f, 0.95f), 0.05f, 0.03f);
							b.Pop();
						}
						b.Use(Swatch.Brass);
						b.Push(V(0f, 1.42f, 0.06f), V(72f, 0f, 0f));
						b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.01f), new Vector2(0.13f, -0.01f), new Vector2(0.13f, 0.01f), new Vector2(0.09f, 0.01f), new Vector2(0.09f, 0.004f), new Vector2(0f, 0.004f) }, 14);
						b.Pop();
						b.Solid(V(0f, 0.65f, 0f), V(0.8f, 1.3f, 0.8f));
						return;
					}
					int left = stones;
					for (int r = 0; r < rows; r++)
					{
						float t = r / (float)rows, radius = 0.72f * (1f - t * 0.86f);
						int count = r == rows - 1 ? 1 : Math.Max(2, (int)(left * 0.42f));
						left -= count;
						for (int k = 0; k < count; k++) b.Stone(On(k * 360f / count + r * 31f, r == rows - 1 ? 0f : radius, 0.02f + r * 0.27f), (look == 0 ? 0.25f : 0.28f) * (1f - t * 0.35f), Surface.Rock, b.Fine ? 3 : 2);
					}
					b.Use(Surface.Rock);
					b.Lathe(Vector3.zero, new[] { new Vector2(0.72f, 0f), new Vector2(0.2f, 1.1f), new Vector2(0f, 1.2f) }, 8);
					if (look == 1)
					{
						b.Pole(V(0.04f, 0.9f, 0f), V(0.12f, 2.1f, 0.05f), 0.022f, 0.014f, 0.8f, Surface.Furniture, 5);
						b.Use(Swatch.Red);
						b.Sheet(V(0.11f, 2.02f, 0.05f), V(0.5f, 1.95f, 0.1f), V(0.44f, 1.78f, 0.12f), V(0.1f, 1.8f, 0.05f), V(0f, 0f, 0.05f), 5, 2, 0.03f, 2);
					}
					b.Solid(V(0f, 0.5f, 0f), V(1.05f, 1f, 1.05f));
				});
			}
			list.Add(MarketPart.MarkerPole, Facing.Any, "Marker Pole", b =>
			{
				b.Pole(V(0f, -0.4f, 0f), V(0.06f, 4.3f, 0f), 0.08f, 0.045f, 0.6f, Surface.Furniture);
				for (int k = 0; k < 4; k++) b.Stone(On(k * 90f + 20f, 0.2f), 0.17f);
				b.Use(Surface.Timber);
				b.Push(V(0.025f, 1.65f, 0.065f));
				b.Extrude(new[] { new Vector2(0f, -0.28f), new Vector2(0.17f, -0.05f), new Vector2(0.14f, 0.22f), new Vector2(0f, 0.3f), new Vector2(-0.14f, 0.22f), new Vector2(-0.17f, -0.05f) }, -0.06f, 0.02f, 0.01f, 1);
				b.Use(Swatch.Red);
				if (b.Middling) { b.Box(-0.015f, -0.15f, 0.018f, 0.015f, 0.2f, 0.028f); b.Box(-0.08f, 0.07f, 0.018f, 0.08f, 0.1f, 0.028f); b.Box(-0.06f, -0.03f, 0.018f, 0.06f, 0f, 0.028f); }
				b.Pop();
				b.Use(Swatch.Red);
				b.Sheet((u, v) => V(0.06f + u * 0.4f, 4.15f - v * 1.35f - u * 0.12f, 0.06f * (float)Math.Sin(v * 5f + u * 3f) * (0.3f + v)), 4, 8);
				b.Use(Swatch.Cream);
				if (b.Fine) b.Sheet((u, v) => V(0.07f + u * 0.39f, 3.4f - v * 0.1f - u * 0.12f, 0.006f + 0.06f * (float)Math.Sin((0.555f + v * 0.075f) * 5f + u * 3f) * 0.86f), 4, 1);
				b.Use(Surface.Bone);
				b.Boulder(V(0.06f, 4.38f, 0.02f), V(0.075f, 0.09f, 0.1f), 0.15f, 3);
				b.SolidBetween(-0.09f, 0f, -0.09f, 0.1f, 4f, 0.09f);
			});
			list.Add(MarketPart.MarkerPost, Facing.Any, "Marker Post", b =>
			{
				b.Use(Surface.Timber);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.13f, -0.3f), new Vector2(0.13f, 0.5f), new Vector2(0.105f, 0.54f), new Vector2(0.13f, 0.6f), new Vector2(0.135f, 1.0f), new Vector2(0.09f, 1.06f), new Vector2(0.09f, 1.12f), new Vector2(0.14f, 1.2f), new Vector2(0.15f, 1.32f), new Vector2(0.1f, 1.44f), new Vector2(0f, 1.5f) }, b.Fine ? 12 : 8);
				b.Use(Swatch.Red);
				b.Round(V(0f, 0.5f, 0f), V(0f, 0.56f, 0f), 0.122f, 0.122f, 10, false, false);
				if (b.Fine) for (int k = 0; k < 8; k++) { b.Push(Vector3.zero, V(0f, k * 45f, 0f)); b.Extrude(new[] { new Vector2(-0.035f, 0.68f), new Vector2(0f, 0.62f), new Vector2(0.035f, 0.68f), new Vector2(0f, 0.92f) }, 0.128f, 0.139f, 0.003f, -1, false); b.Pop(); }
				b.Use(Swatch.Iron);
				// The ring lies against the wood under its staple.
				if (b.Middling) b.Tube(WorksParts.Ellipse(V(0f, 0.89f, 0.145f), 0.06f, 0.06f, 10), 0.012f, 5, null, false);
				b.Box(-0.018f, 0.93f, 0.1f, 0.018f, 0.97f, 0.165f, 0.004f);
				b.Use(Swatch.Leather);
				for (int k = 0; k < (b.Fine ? 9 : b.Middling ? 3 : 1); k++) b.Tube(new[] { V(0.12f, 1.1f, 0f), V(0.2f + 0.01f * k, 1.0f, (k - 4) * 0.012f), V(0.2f + 0.012f * k, 0.62f, (k - 4) * 0.02f) }, 1f, 3, new[] { 0.012f, 0.014f, 0.003f });
				b.SolidBetween(-0.13f, 0f, -0.13f, 0.13f, 1.45f, 0.13f);
			});
			for (int i = 0; i < 2; i++)
			{
				bool cairn = i == 1;
				list.Add(MarketPart.MarkerWand, cairn ? Facing.Stone : Facing.Any, cairn ? "Marker Wand In Stones" : "Marker Wand", b =>
				{
					b.Pole(V(0f, -0.3f, 0f), V(0.1f, 2.05f, 0.03f), 0.022f, 0.011f, 1.2f, Surface.Timber, 6);
					b.Use(Swatch.Soot);
					if (b.Fine) for (int k = 0; k < 7; k++) b.Round(V(0.012f + k * 0.012f, 0.3f + k * 0.23f, 0.004f), V(0.013f + k * 0.012f, 0.32f + k * 0.23f, 0.004f), 0.0225f - k * 0.0014f, 0.0225f - k * 0.0014f, 5, false, false);
					b.Use(Swatch.FlowerYellow);
					b.Sheet((u, v) => V(0.09f + u * 0.5f, 1.95f - v * (0.2f - u * 0.1f) - u * 0.1f, 0.03f + 0.05f * u * (float)Math.Sin(u * 7f)), 7, 2);
					b.Round(V(0.088f, 1.74f, 0.028f), V(0.095f, 1.96f, 0.03f), 0.02f, 0.02f, 6);
					if (cairn && !b.Middling) { b.Use(Surface.Stone); b.Boulder(V(0f, 0.08f, 0f), V(0.32f, 0.22f, 0.32f), 0.4f, 2); }
					else if (cairn) for (int k = 0; k < 8; k++) b.Stone(On(k * 51f, k < 6 ? 0.2f : 0.05f, k < 6 ? 0f : 0.2f), 0.17f);
				});
			}
			list.Add(MarketPart.PishaStake, Facing.Any, "Fire Basket Stake", b =>
			{
				b.Pole(V(0f, -0.4f, 0f), V(0f, 1.55f, 0f), 0.05f, 0.042f, 0.3f);
				b.Use(Swatch.Iron);
				b.Round(V(0f, 1.42f, 0f), V(0f, 1.62f, 0f), 0.056f, 0.056f, 8);
				for (int k = 0; k < 6; k++)
				{
					if (b.Middling) b.Tube(new[] { V(0f, 1.6f, 0f), On(k * 60f, 0.16f, 1.66f), On(k * 60f, 0.2f, 1.82f), On(k * 60f, 0.24f, 1.98f) }, 0.011f, 4);
					else if (k % 2 == 0) b.Round(V(0f, 1.6f, 0f), On(k * 60f, 0.24f, 1.98f), 0.014f, 0.014f, 4, false, false);
				}
				b.Lathe(V(0f, 1.8f, 0f), new[] { new Vector2(0.195f, 0f), new Vector2(0.21f, 0f), new Vector2(0.21f, 0.025f), new Vector2(0.195f, 0.025f), new Vector2(0.195f, 0f) }, 12);
				b.Use(Surface.Furniture);
				for (int k = 0; k < (b.Middling ? 9 : 2); k++) b.Beam(On(k * 40f, 0.1f, 1.68f), On(k * 40f + 160f, 0.13f, 2.02f + k % 3 * 0.04f), 0.03f, 0.018f, Up, 0f);
				BuiltinPieces.Flame(b, V(0f, 1.86f, 0f), 0.13f, 0.5f);
				b.Mark(MarkKind.Torch, V(0f, 2.12f, 0f), 1.3f);
				b.Mark(MarkKind.Embers, V(0f, 2.2f, 0f), 0.4f);
				b.SolidBetween(-0.06f, 0f, -0.06f, 0.06f, 1.8f, 0.06f);
			});
		}

		// ── Shows ──

		private static void Shows(List<BuiltinPiece> list)
		{
			list.Add(MarketPart.Trestle, Facing.Any, "Trestle Table", b =>
			{
				b.Boards(-1.4f, -0.38f, 1.4f, 0.38f, 0.78f, 0.82f, 0.19f);
				foreach (float x in new[] { -0.95f, 0.95f })
				{
					b.Wood(x - 0.04f, 0.7f, -0.35f, x + 0.04f, 0.78f, 0.35f, 2, Surface.Timber);
					for (int s = -1; s <= 1; s += 2) for (int k = -1; k <= 1; k += 2) { b.Use(Surface.Timber); b.Beam(V(x + k * 0.2f, 0f, s * 0.33f), V(x + k * 0.02f, 0.74f, s * 0.24f), 0.05f, 0.05f, V(0f, 0f, 1f), 0.008f); }
				}
				b.SolidBetween(-1.4f, 0f, -0.38f, 1.4f, 0.82f, 0.38f);
			});
			list.Add(MarketPart.Fly, Facing.Any, "Canvas Fly", b =>
			{
				b.Use(Surface.Canvas);
				b.Sheet((u, v) => V(-1.7f + 3.4f * u, 0.2f - 0.4f * v - 0.16f * (float)(Math.Sin(u * Math.PI) * Math.Sin(v * Math.PI)) - 0.05f * (float)(Math.Sin(u * Math.PI) + Math.Sin(v * Math.PI)), 1.7f - 3.4f * v), 10, 10);
				b.Use(Surface.ClothTrim);
				foreach (float v in new[] { 0f, 1f }) b.Sheet((u, w) => V(-1.7f + 3.4f * u, 0.2f - 0.4f * v - 0.05f * (float)Math.Sin(u * Math.PI) - w * (0.12f + 0.07f * (float)Math.Abs(Math.Sin(u * 17f))), 1.7f - 3.4f * v), 24, 1);
				b.Use(Swatch.Rope);
				if (b.Middling) for (int k = -1; k <= 1; k += 2) for (int s = -1; s <= 1; s += 2) b.Round(V(k * 1.68f, 0.2f * s, s * 1.68f), V(k * 2.35f, -2.38f, s * 2.35f), 0.01f, 0.01f, 4, false, false);
			});
			list.Add(MarketPart.StageDeck, Facing.Any, "Stage Deck", b =>
			{
				b.Boards(-1f, -1f, 1f, 1f, 0.55f, 0.6f, 0.2f);
				foreach (float x in new[] { -0.85f, 0.85f })
				{
					b.Wood(x - 0.05f, 0.43f, -0.98f, x + 0.05f, 0.55f, 0.98f, 2, Surface.Timber);
					foreach (float z in new[] { -0.8f, 0.8f }) b.Wood(x - 0.05f, 0f, z - 0.05f, x + 0.05f, 0.44f, z + 0.05f, 1, Surface.Timber);
				}
				b.SolidBetween(-1f, 0.42f, -1f, 1f, 0.6f, 1f);
				b.SolidBetween(-0.95f, 0f, -0.9f, 0.95f, 0.45f, 0.9f);
			});
			list.Add(MarketPart.Backdrop, Facing.Any, "Stage Backdrop", b =>
			{
				foreach (float x in new[] { -2.5f, 2.5f })
				{
					b.Pole(V(x, 0f, 0f), V(x, 3.45f, 0f), 0.055f, 0.045f, 0.2f);
					b.SolidBetween(x - 0.06f, 0f, -0.06f, x + 0.06f, 3.4f, 0.06f);
					b.Use(Swatch.Gold);
					b.Ball(V(x, 3.52f, 0f), V(0.08f, 0.09f, 0.08f), 9);
				}
				b.Pole(V(-2.6f, 3.3f, 0f), V(2.6f, 3.3f, 0f), 0.04f, 0.04f, 0.1f);
				// A painted country: sky, hills, a castle, a sun.
				b.Use(Swatch.Water);
				b.Box(-2.2f, 0.05f, -0.06f, 2.2f, 3.2f, -0.03f);
				b.Use(Swatch.Leaf);
				b.Extrude(new[] { new Vector2(-2.2f, 0.06f), new Vector2(2.2f, 0.06f), new Vector2(2.2f, 1.2f), new Vector2(1.5f, 1.5f), new Vector2(0.7f, 1.1f), new Vector2(-0.2f, 0.9f), new Vector2(-1.1f, 1.35f), new Vector2(-2.2f, 0.95f) }, -0.03f, -0.018f, 0f, 0, false);
				if (b.Middling)
				{
					b.Use(Swatch.Green);
					b.Extrude(new[] { new Vector2(-2.2f, 0.06f), new Vector2(2.2f, 0.06f), new Vector2(2.2f, 0.5f), new Vector2(0.9f, 0.75f), new Vector2(-0.8f, 0.45f), new Vector2(-2.2f, 0.7f) }, -0.018f, -0.008f, 0f, 0, false);
					b.Use(Swatch.Cream);
					b.Extrude(new[] { new Vector2(1f, 1.2f), new Vector2(1.95f, 1.2f), new Vector2(1.95f, 1.9f), new Vector2(1.75f, 1.9f), new Vector2(1.75f, 1.62f), new Vector2(1.2f, 1.62f), new Vector2(1.2f, 2.1f), new Vector2(1f, 2.1f) }, -0.03f, -0.022f, 0f, 0, false);
					b.Use(Swatch.Red);
					b.Extrude(new[] { new Vector2(0.95f, 2.1f), new Vector2(1.25f, 2.1f), new Vector2(1.1f, 2.45f) }, -0.03f, -0.02f, 0f, 0, false);
					b.Extrude(new[] { new Vector2(1.7f, 1.9f), new Vector2(2.0f, 1.9f), new Vector2(1.85f, 2.2f) }, -0.03f, -0.02f, 0f, 0, false);
					b.Use(Swatch.FlowerYellow);
					b.Push(V(-1.2f, 2.45f, -0.03f), V(90f, 0f, 0f));
					b.Lathe(Vector3.zero, new[] { new Vector2(0.3f, 0f), new Vector2(0.3f, 0.01f), new Vector2(0f, 0.012f) }, 16);
					b.Pop();
				}
				b.Use(Surface.Board);
				b.Quad(V(-2.2f, 0.05f, -0.062f), V(-2.2f, 3.2f, -0.062f), V(2.2f, 3.2f, -0.062f), V(2.2f, 0.05f, -0.062f));
				// Curtains drawn to the sides, a swagged valance over them.
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Cloth);
					b.Sheet((u, v) =>
					{
						float tied = (float)Math.Exp(-Math.Pow((v - 0.62f) * 4.5f, 2)), wide = 0.95f * (1f - 0.62f * tied);
						return V(k * (2.45f - u * wide), 3.25f - v * 3.2f, 0.14f + 0.07f * (float)Math.Sin(u * 19f) * (1f - 0.4f * tied));
					}, 14, 10);
					b.Use(Swatch.Gold);
					b.Tube(new[] { V(k * 2.5f, 1.3f, 0.08f), V(k * 2.3f, 1.26f, 0.25f), V(k * 2.05f, 1.28f, 0.16f) }, 0.022f, 5);
				}
				for (int k = 0; k < 4; k++)
				{
					float x0 = -2.4f + k * 1.2f;
					b.Use(k % 2 == 0 ? Surface.ClothTrim : Surface.Cloth);
					b.Sheet((u, v) => V(x0 + u * 1.2f, 3.32f - v * (0.22f + 0.4f * (float)Math.Sin(u * Math.PI)), 0.24f + 0.05f * (float)Math.Sin(v * 9f)), 6, 4);
				}
				b.SolidBetween(-2.4f, 0f, -0.08f, 2.4f, 3.2f, 0f);
			});
			list.Add(MarketPart.PuppetBooth, Facing.Any, "Puppet Booth", b =>
			{
				const float x = 0.75f, z = 0.5f;
				foreach (float px in new[] { -x, x }) foreach (float pz in new[] { -z, z }) b.Pole(V(px, 0f, pz), V(px, 2.3f, pz), 0.03f, 0.026f, 0f, Surface.Timber, 6);
				void Side(Vector3 a, Vector3 c, float low, float high)
				{
					for (int k = 0; k < 5; k++)
					{
						Vector3 l = a + (c - a) * (k / 5f), r = a + (c - a) * ((k + 1f) / 5f);
						b.Use(k % 2 == 0 ? Surface.Cloth : Surface.Canvas);
						b.Sheet((u, v) => l + (r - l) * u + V(0f, high + (low - high) * v, 0f), 1, 1);
					}
				}
				Side(V(-x, 0f, z), V(x, 0f, z), 0.03f, 1.25f);
				Side(V(x, 0f, z), V(x, 0f, -z), 0.03f, 2.2f);
				Side(V(-x, 0f, -z), V(-x, 0f, z), 0.03f, 2.2f);
				b.Wood(-x - 0.08f, 1.24f, z - 0.12f, x + 0.08f, 1.29f, z + 0.16f, 0, Surface.Paint);
				b.Use(Surface.Paint);
				// The arch of the little stage, a star on it.
				b.Extrude(new[] { new Vector2(-x - 0.06f, 1.29f), new Vector2(-x + 0.14f, 1.29f), new Vector2(-x + 0.14f, 1.95f), new Vector2(-0.3f, 2.1f), new Vector2(0.3f, 2.1f), new Vector2(x - 0.14f, 1.95f), new Vector2(x - 0.14f, 1.29f), new Vector2(x + 0.06f, 1.29f), new Vector2(x + 0.06f, 2.28f), new Vector2(0.4f, 2.38f), new Vector2(0f, 2.68f), new Vector2(-0.4f, 2.38f), new Vector2(-x - 0.06f, 2.28f) }, z, z + 0.05f, 0.01f, 0);
				b.Use(Swatch.Gold);
				var star = new List<Vector2>();
				for (int k = 0; k < 10; k++) { double a = Math.PI * k / 5.0; float r = k % 2 == 0 ? 0.12f : 0.05f; star.Add(new Vector2(-(float)Math.Sin(a) * r, 2.4f + (float)Math.Cos(a) * r)); }
				b.Extrude(star, z + 0.05f, z + 0.065f, 0.003f, -1, false);
				b.Use(Swatch.BookBlue);
				b.Box(-x + 0.04f, 1.25f, -0.12f, x - 0.04f, 2.25f, -0.1f);
				Striped(b, V(-x - 0.12f, 2.34f, -z - 0.1f), V(x + 0.12f, 2.34f, -z - 0.1f), V(x + 0.12f, 2.28f, z), V(-x - 0.12f, 2.28f, z), 5, 0f);
				// The players: one in red with a stick, one in green who will get it.
				if (b.Middling) for (int k = -1; k <= 1; k += 2)
				{
					b.Use(k < 0 ? Swatch.Red : Swatch.Green);
					b.Lathe(V(k * 0.26f, 1.27f, z - 0.05f), new[] { new Vector2(0.075f, 0f), new Vector2(0.06f, 0.12f), new Vector2(0.03f, 0.2f) }, 8);
					b.Tube(new[] { V(k * 0.26f, 1.43f, z - 0.05f), V(k * 0.16f, 1.44f, z), V(k * 0.1f, 1.5f, z + 0.02f) }, 0.018f, 5);
					b.Use(Swatch.Cream);
					b.Ball(V(k * 0.26f, 1.52f, z - 0.05f), V(0.055f, 0.062f, 0.055f), 8);
					b.Round(V(k * 0.23f, 1.515f, z - 0.03f), V(k * 0.17f, 1.5f, z + 0.0f), 0.016f, 0.006f, 5);
					b.Use(k < 0 ? Swatch.FlowerYellow : Swatch.Leather);
					b.Lathe(V(k * 0.26f, 1.555f, z - 0.05f), new[] { new Vector2(0.06f, 0f), new Vector2(0.045f, 0.05f), new Vector2(0f, 0.13f) }, 8);
				}
				b.Use(Surface.Furniture);
				b.Round(V(-0.1f, 1.42f, z + 0.02f), V(-0.04f, 1.72f, z + 0.03f), 0.012f, 0.014f, 5);
				b.SolidBetween(-x, 0f, -z, x, 2.3f, z + 0.05f);
			});
			list.Add(MarketPart.BathBooth, Facing.Any, "Bath Booth", b =>
			{
				b.Tub(Vector3.zero, 0.72f, 0.82f, 0.72f, Swatch.Water, 0.86f, 0.045f, Surface.Furniture, 18);
				b.Use(Swatch.FlowerWhite);
				if (b.Fine) for (int k = 0; k < 12; k++) b.Ball(On(b.Random.Between(0f, 360f), b.Random.Between(0.1f, 0.62f), 0.63f), V(1f, 0.6f, 1f) * b.Random.Between(0.05f, 0.1f), 6);
				const float r = 1.15f;
				b.Use(Swatch.Iron);
				b.Tube(Ring(r, 2.35f, 18), 0.018f, 5, null, false);
				b.Use(Surface.Cloth);
				b.Lathe(V(0f, 2.33f, 0f), new[] { new Vector2(r + 0.05f, -0.12f), new Vector2(r + 0.05f, 0.02f), new Vector2(0.45f, 0.42f), new Vector2(0.06f, 0.75f) }, 14, 0f, 360f, 60f);
				b.Lathe(V(0f, 2.33f, 0f), new[] { new Vector2(0.05f, 0.72f), new Vector2(0.44f, 0.4f), new Vector2(r + 0.03f, 0f), new Vector2(r + 0.04f, -0.12f) }, 14, 0f, 360f, 60f);
				b.Use(Swatch.Gold);
				b.Ball(V(0f, 3.14f, 0f), V(0.07f, 0.08f, 0.07f), 8);
				for (int k = 0; k < 4; k++) b.Pole(On(45f + k * 90f, r, 0f), On(45f + k * 90f, r, 2.35f), 0.028f, 0.025f, 0f, Surface.Timber, 6);
				for (int k = 0; k < 9; k++)
				{
					// The curtain leaves the front open, bunched to both sides.
					float a0 = 42f + k * 31f, a1 = a0 + 31f, wave = k;
					b.Use(k % 2 == 0 ? Surface.Canvas : Surface.Cloth);
					b.Sheet((u, v) => On(a0 + (a1 - a0) * u, r + 0.045f * (float)Math.Sin((u + wave) * 9f) * (0.4f + v), 2.33f - v * 2.27f), 5, 3);
				}
				b.Bucket(On(0f, 1.25f) + V(0.75f, 0f, 0f), Swatch.Water, 0.8f, 0.9f, 20f);
				b.Wood(-0.4f, 0f, 1.0f, 0.4f, 0.24f, 1.32f, 0);
				b.Use(Swatch.Linen);
				b.Sheet((u, v) => V(-0.3f + u * 0.4f, v < 0.4f ? 0.74f + 0.02f * u : 0.75f - (v - 0.4f) * 0.8f, 0.74f + (v < 0.4f ? v * 0.3f : 0.13f)), 3, 5);
				b.Mark(MarkKind.Smoke, V(0f, 0.9f, 0f), 0.4f);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 1.1f, 0f), V(2.2f, 2.2f, 0.9f), 0f, k * 45f);
			});
			list.Add(MarketPart.Lectern, Facing.Any, "Crier's Lectern", b =>
			{
				b.Wood(-0.34f, 0f, -0.28f, 0.34f, 0.08f, 0.28f, 0, Surface.Furniture, 0.02f);
				b.Wood(-0.28f, 0.08f, -0.2f, 0.28f, 1.0f, 0.22f, 1, Surface.Furniture, 0.015f);
				b.Wood(-0.2f, 0.2f, 0.22f, 0.2f, 0.88f, 0.24f, 1, Surface.Paint);
				b.Push(V(0f, 1.06f, 0f), V(-16f, 0f, 0f));
				b.Wood(-0.38f, -0.03f, -0.3f, 0.38f, 0.02f, 0.3f, 0);
				b.Wood(-0.38f, 0.02f, -0.3f, 0.38f, 0.05f, -0.27f, 0);
				b.Use(Swatch.Paper);
				b.Box(-0.22f, 0.02f, -0.22f, 0.02f, 0.03f, 0.18f);
				b.Use(Surface.Timber);
				if (b.Middling) b.Round(V(0.14f, 0.05f, -0.05f), V(0.24f, 0.05f, -0.05f), 0.032f, 0.032f, 8);
				if (b.Middling) b.Round(V(0.19f, 0.05f, -0.05f), V(0.16f, 0.04f, 0.2f), 0.011f, 0.01f, 5);
				b.Pop();
				b.Use(Swatch.Brass);
				if (b.Middling) b.Lathe(V(0.3f, 1.13f, 0.16f), new[] { new Vector2(0.055f, 0f), new Vector2(0.045f, 0.03f), new Vector2(0.035f, 0.08f), new Vector2(0.01f, 0.095f), new Vector2(0.01f, 0.15f), new Vector2(0f, 0.155f) }, 9);
				b.SolidBetween(-0.36f, 0f, -0.28f, 0.36f, 1.12f, 0.28f);
			});
			list.Add(MarketPart.Bunting, Facing.Any, "Bunting", b =>
			{
				List<Vector3> line = Hang(V(-2f, 0f, 0f), V(2f, 0f, 0f), 0.35f, 12);
				b.Use(Swatch.Rope);
				if (b.Fine) b.Tube(line, 0.008f, 3);
				else if (b.Middling) b.Tube(Hang(V(-2f, 0f, 0f), V(2f, 0f, 0f), 0.35f, 4), 0.008f, 3);
				Swatch[] colours = { Swatch.Red, Swatch.Cream, Swatch.Blue, Swatch.FlowerYellow, Swatch.Green };
				for (int k = 0; k < 12; k++)
				{
					Vector3 a = line[k] + (line[k + 1] - line[k]) * 0.1f, c = line[k] + (line[k + 1] - line[k]) * 0.9f;
					Vector3 tip = (a + c) * 0.5f + V(0f, -0.34f, 0.05f * (float)Math.Sin(k * 2.1f));
					b.Use(colours[k % 5]);
					b.Triangle(c, a, tip);
					b.Triangle(a - V(0f, 0f, 0.002f), c - V(0f, 0f, 0.002f), tip - V(0f, 0f, 0.002f));
				}
			});
		}

		/// <summary>A level ring of points; the last is the first again.</summary>
		private static List<Vector3> Ring(float r, float y, int steps)
		{
			var points = new List<Vector3>();
			for (int k = 0; k <= steps; k++) points.Add(On(k * 360f / steps, r, y));
			return points;
		}
	}
}
