using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Chests, cupboards, shelves, casks and crates: where things are kept.</summary>
	internal static partial class FurnitureParts
	{
		private static void AddStorage(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.Chest, Facing.Timber, "Plank Chest", 1f, 0.56f, 0f, 0.52f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.48f, 0.06f, 0.02f, 0.48f, 0.5f, 0.5f, 0.012f, 0, Faces.None, true);
				b.Box(-0.52f, 0.5f, 0f, 0.52f, 0.555f, 0.53f, 0.014f, 0, Faces.None, true);
				foreach (float x in new[] { -0.44f, 0.37f }) b.Box(x, 0f, 0.03f, x + 0.07f, 0.07f, 0.49f, 0.01f, 2, Faces.None, true);
				Straps(b, 0.505f, 0.556f, 0.5f);
			});
			Indoor(list, FurniturePart.Chest, Facing.Board, "Domed Chest", 1f, 0.68f, 0f, 0.56f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.48f, 0.03f, 0.02f, 0.48f, 0.42f, 0.54f, 0.012f, 0, Faces.None, true);
				b.Push(V(0f, 0.43f, 0.28f), new Vector3(0f, 90f, 0f));
				var lid = new List<Vector2> { P(-0.265f, 0f), P(0.265f, 0f) };
				for (int i = 0; i <= 6; i++) { StructureMath.SinCos(80f - i * 26.7f, out float s, out float c); lid.Add(P(s * 0.265f, 0.05f + c * 0.2f)); }
				b.Extrude(lid, -0.49f, 0.49f, 0.01f, 2);
				b.Use(Swatch.Iron);
				foreach (float x in new[] { -0.36f, 0f, 0.36f })
				{
					var strap = new List<Vector2>();
					foreach (Vector2 p in lid) strap.Add(P(p.x * 1.02f, p.y < 0.01f ? -0.002f : p.y * 1.015f + 0.004f));
					b.Extrude(strap, x - 0.03f, x + 0.03f);
				}
				b.Pop();
				foreach (float x in new[] { -0.36f, 0f, 0.36f }) b.Box(x - 0.03f, 0.03f, 0.535f, x + 0.03f, 0.42f, 0.549f, 0.003f);
				foreach (float x in new[] { -0.49f, 0.45f }) b.Box(x, 0.025f, 0.5f, x + 0.04f, 0.42f, 0.55f, 0.004f);
				b.Use(Swatch.Brass);
				b.Box(-0.055f, 0.34f, 0.545f, 0.055f, 0.47f, 0.563f, 0.006f);
				b.Use(Swatch.Soot);
				b.Box(-0.009f, 0.37f, 0.56f, 0.009f, 0.405f, 0.565f);
			});
			Indoor(list, FurniturePart.Chest, Facing.Cloth, "Dower Chest", 1.2f, 0.62f, 0f, 0.54f, b =>
			{
				Wood(b, -0.6f, 0f, 0.02f, 0.6f, 0.09f, 0.53f, 0);
				Wood(b, -0.57f, 0.09f, 0.03f, 0.57f, 0.56f, 0.485f, 0);
				for (int i = 0; i < 3; i++) Panel(b, -0.57f + 0.38f * i, 0.09f, -0.19f + 0.38f * i, 0.55f, 0.505f);
				Wood(b, -0.62f, 0.56f, 0f, 0.62f, 0.615f, 0.55f, 0);
				if (!b.Fine) return;
				// Painted flowers, a pair of birds would have cost more.
				for (int i = 0; i < 3; i++)
				{
					float x = -0.38f + 0.38f * i;
					b.Use(Swatch.Leaf);
					b.Box(x - 0.006f, 0.19f, 0.499f, x + 0.006f, 0.32f, 0.505f);
					b.Use(i == 1 ? Swatch.Red : Swatch.FlowerYellow);
					for (int k = 0; k < 6; k++) { StructureMath.SinCos(k * 60f, out float s, out float c); b.Ball(V(x + s * 0.045f, 0.36f + c * 0.045f, 0.5f), V(0.024f, 0.024f, 0.007f), 5); }
					b.Use(Swatch.Cream);
					b.Ball(V(x, 0.36f, 0.501f), V(0.02f, 0.02f, 0.01f), 5);
				}
			});
			Indoor(list, FurniturePart.Strongbox, Facing.Timber, "Bound Strongbox", 0.9f, 0.56f, 0f, 0.5f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.44f, 0.02f, 0.02f, 0.44f, 0.4f, 0.48f, 0.01f, 0, Faces.None, true);
				b.Box(-0.45f, 0.41f, 0.01f, 0.45f, 0.55f, 0.49f, 0.02f, 0, Faces.None, true);
				b.Use(Surface.Metal);
				foreach (float x in new[] { -0.45f, -0.24f, -0.03f, 0.18f, 0.39f })
				{
					b.Box(x, 0.01f, 0.012f, x + 0.06f, 0.4f, 0.49f, 0.004f);
					b.Box(x, 0.41f, 0.002f, x + 0.06f, 0.558f, 0.5f, 0.004f);
				}
				if (b.Fine) foreach (float x in new[] { -0.42f, -0.21f, 0f, 0.21f, 0.42f }) foreach (float y in new[] { 0.07f, 0.2f, 0.33f, 0.48f }) b.Ball(V(x, y, y > 0.4f ? 0.5f : 0.49f), V(0.013f, 0.013f, 0.009f), 5);
				Padlock(b, V(0f, 0.33f, 0.52f), 1f);
			});
			Indoor(list, FurniturePart.Strongbox, Facing.Metal, "Iron Safe Chest", 0.9f, 0.6f, 0f, 0.56f, b =>
			{
				b.Use(Surface.Metal);
				b.Box(-0.42f, 0.06f, 0.02f, 0.42f, 0.44f, 0.54f, 0.01f);
				b.Box(-0.44f, 0.44f, 0f, 0.44f, 0.57f, 0.56f, 0.025f);
				foreach (float x in new[] { -0.4f, 0.32f }) foreach (float z in new[] { 0.04f, 0.44f }) b.Box(x, 0f, z, x + 0.08f, 0.07f, z + 0.08f, 0.01f);
				foreach (float x in new[] { -0.425f, 0.365f }) b.Box(x, 0.05f, 0.015f, x + 0.06f, 0.45f, 0.552f, 0.004f);
				b.Box(-0.42f, 0.05f, 0.015f, 0.42f, 0.11f, 0.55f, 0.004f);
				b.Box(-0.42f, 0.38f, 0.015f, 0.42f, 0.44f, 0.55f, 0.004f);
				if (b.Fine)
				{
					for (int i = 0; i < 11; i++) foreach (float y in new[] { 0.08f, 0.41f }) b.Ball(V(-0.4f + 0.08f * i, y, 0.55f), V(0.012f, 0.012f, 0.008f), 5);
					b.Chain(V(-0.45f, 0.3f, 0.3f), V(0f, 0.27f, 0.575f), 0.03f, 0.08f);
					b.Chain(V(0f, 0.27f, 0.575f), V(0.45f, 0.3f, 0.3f), 0.03f, 0.08f);
				}
				Padlock(b, V(0f, 0.22f, 0.585f), 1.35f);
			});
			Indoor(list, FurniturePart.CacheCoffer, Facing.Any, "Hidden Coffer", 0.7f, 0.5f, 0f, 0.45f, b =>
			{
				// Behind a flagstone somebody has already found.
				b.Use(Surface.Carved);
				b.Box(-0.4f, 0f, 0f, -0.3f, 0.52f, 0.4f, 0.02f);
				b.Box(0.3f, 0f, 0f, 0.4f, 0.52f, 0.4f, 0.02f);
				b.Box(-0.44f, 0.52f, 0f, 0.44f, 0.62f, 0.43f, 0.025f);
				b.Box(-0.3f, 0f, 0f, 0.3f, 0.52f, 0.04f);
				b.Push(V(0.42f, 0f, 0.52f), new Vector3(-14f, 38f, 0f));
				b.Box(-0.3f, 0f, -0.04f, 0.3f, 0.48f, 0.03f, 0.02f);
				b.Pop();
				b.Use(Surface.Timber);
				b.Box(-0.25f, 0f, 0.09f, 0.25f, 0.2f, 0.37f, 0.01f, 0, Faces.None, true);
				b.Push(V(0f, 0.2f, 0.09f), new Vector3(-58f, 0f, 0f));
				b.Box(-0.25f, 0f, 0f, 0.25f, 0.05f, 0.28f, 0.01f, 0, Faces.None, true);
				b.Pop();
				b.Use(Swatch.Iron);
				foreach (float x in new[] { -0.18f, 0.14f }) b.Box(x, 0f, 0.085f, x + 0.04f, 0.202f, 0.377f, 0.003f);
				b.Use(Swatch.Gold);
				for (int i = 0; i < (b.Fine ? 14 : 5); i++)
				{
					b.Push(V(b.Random.Between(-0.18f, 0.18f), 0.2f + b.Random.Between(-0.005f, 0.02f), b.Random.Between(0.13f, 0.33f)), new Vector3(b.Random.Between(-30f, 30f), 0f, b.Random.Between(-30f, 30f)));
					b.Round(Vector3.zero, V(0f, 0.006f, 0f), 0.022f, 0.022f, 7);
					b.Pop();
				}
				b.Boulder(V(0f, 0.17f, 0.23f), V(0.2f, 0.05f, 0.11f), 0.2f, 3);
			});

			Indoor(list, FurniturePart.Wardrobe, Facing.Timber, "Wardrobe", 1.2f, 2.05f, 0f, 0.6f, b =>
			{
				Wood(b, -0.62f, 0f, 0f, 0.62f, 0.12f, 0.6f, 0);
				Wood(b, -0.58f, 0.12f, 0.01f, 0.58f, 1.92f, 0.54f, 1);
				for (int k = 0; k < 2; k++) for (int i = 0; i < 2; i++) Panel(b, k == 0 ? -0.565f : 0.006f, 0.14f + 0.9f * i, k == 0 ? -0.006f : 0.565f, 0.14f + (i == 0 ? 0.89f : 1.76f), 0.57f, 0.07f);
				Wood(b, -0.64f, 1.92f, -0.01f, 0.64f, 1.98f, 0.62f, 0);
				b.Use(Surface.Furniture);
				b.Extrude(new[] { P(-0.6f, 1.98f), P(0.6f, 1.98f), P(0.35f, 2.05f), P(0f, 2.14f), P(-0.35f, 2.05f) }, 0.52f, 0.58f, 0.012f);
				b.Use(Swatch.Brass);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.045f, 1.06f, 0.57f), V(k * 0.045f, 1.055f, 0.6f), V(k * 0.045f, 0.94f, 0.6f), V(k * 0.045f, 0.935f, 0.57f) }, 0.008f, 4);
			});
			Indoor(list, FurniturePart.Wardrobe, Facing.Cloth, "Clothes Rail", 1.3f, 1.7f, 0.05f, 0.55f, b =>
			{
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(V(k * 0.65f, 0.05f, 0.3f), V(k * 0.65f, 1.7f, 0.3f), 0.024f, 0.022f, 7);
					b.Beam(V(k * 0.65f, 0.035f, 0.05f), V(k * 0.65f, 0.035f, 0.55f), 0.05f, 0.06f, up, 0.012f);
				}
				b.Round(V(-0.7f, 1.64f, 0.3f), V(0.7f, 1.64f, 0.3f), 0.018f, 0.018f, 7);
				var dyes = new[] { Swatch.Red, Swatch.Leather, Swatch.Blue, Swatch.Cream, Swatch.Green, Swatch.Purple };
				for (int i = 0; i < 6; i++)
				{
					// Tunics and cloaks edge on, as they hang.
					float x = -0.5f + 0.2f * i, low = b.Random.Between(0.35f, 0.8f), wide = b.Random.Between(0.2f, 0.25f);
					b.Use(dyes[i]);
					b.Push(V(x, 0f, 0.3f), new Vector3(0f, 90f + b.Random.Between(-12f, 12f), 0f));
					Garment(b, wide, low);
					b.Pop();
					b.Use(Swatch.Iron);
					b.Tube(new[] { V(x, 1.55f, 0.3f), V(x, 1.665f, 0.3f), V(x, 1.665f, 0.33f) }, 0.004f, 3);
				}
			});
			Indoor(list, FurniturePart.Dresser, Facing.Any, "Dresser", 1.5f, 2f, 0f, 0.5f, b =>
			{
				Wood(b, -0.75f, 0f, 0.01f, 0.75f, 0.86f, 0.44f, 1);
				Wood(b, -0.78f, 0.86f, 0f, 0.78f, 0.91f, 0.5f, 0);
				for (int i = 0; i < 3; i++)
				{
					Panel(b, -0.74f + 0.4933f * i, 0.64f, -0.2467f + 0.4933f * i, 0.85f, 0.465f, 0.03f);
					Panel(b, -0.74f + 0.4933f * i, 0.06f, -0.2467f + 0.4933f * i, 0.62f, 0.465f);
					b.Use(Swatch.Brass);
					b.Ball(V(-0.493f + 0.4933f * i, 0.745f, 0.475f), V(0.017f, 0.017f, 0.014f), 6);
				}
				Wood(b, -0.75f, 0.9f, 0f, 0.75f, 1.95f, 0.025f, 1);
				foreach (float x in new[] { -0.76f, 0.72f }) Wood(b, x, 0.9f, 0f, x + 0.04f, 1.95f, 0.25f, 1);
				Wood(b, -0.8f, 1.94f, -0.01f, 0.8f, 2f, 0.3f, 0);
				foreach (float y in new[] { 1.23f, 1.58f })
				{
					Wood(b, -0.73f, y, 0.02f, 0.73f, y + 0.025f, 0.22f, 0);
					// Plates stand on edge, leaning back.
					for (int i = 0; i < 5; i++)
					{
						b.Push(V(-0.56f + 0.28f * i, y + 0.145f, 0.09f), new Vector3(78f, 0f, 0f));
						Plate(b, Vector3.zero, 0.115f, i % 2 == 0 ? Swatch.FlowerWhite : Swatch.Blue);
						b.Pop();
						if (b.Fine && y < 1.4f) Mug(b, V(-0.42f + 0.28f * i, y + 0.025f, 0.16f), 40f * i);
					}
				}
				Jar(b, V(-0.55f, 0.91f, 0.2f), 0.08f, Swatch.Clay);
				Jar(b, V(-0.35f, 0.91f, 0.22f), 0.06f, Swatch.Cream);
				Bowl(b, V(0.4f, 0.91f, 0.25f), 0.14f, Swatch.Clay, Swatch.Apple);
			});
			Indoor(list, FurniturePart.Drawers, Facing.Any, "Chest Of Drawers", 1f, 0.95f, 0f, 0.5f, b =>
			{
				Wood(b, -0.48f, 0.08f, 0.01f, 0.48f, 0.9f, 0.45f, 1);
				Legs(b, -0.48f, 0.02f, 0.48f, 0.46f, 0.1f, 0.07f);
				Wood(b, -0.52f, 0.9f, 0f, 0.52f, 0.945f, 0.5f, 0);
				for (int i = 0; i < 4; i++)
				{
					Panel(b, -0.465f, 0.1f + 0.2f * i, 0.465f, 0.29f + 0.2f * i, 0.475f, 0.03f);
					b.Use(Swatch.Brass);
					foreach (float x in new[] { -0.25f, 0.25f }) b.Tube(new[] { V(x - 0.04f, 0.205f + 0.2f * i, 0.47f), V(x - 0.035f, 0.18f + 0.2f * i, 0.49f), V(x + 0.035f, 0.18f + 0.2f * i, 0.49f), V(x + 0.04f, 0.205f + 0.2f * i, 0.47f) }, 0.006f, 4);
				}
				Candle(b, V(-0.36f, 0.945f, 0.2f), 0.14f);
				if (!b.Fine) return;
				Book(b, V(0.3f, 0.945f, 0.26f), 12f);
				Bottle(b, V(0.05f, 0.945f, 0.2f), 0.17f, Swatch.Purple);
				Bottle(b, V(0.12f, 0.945f, 0.27f), 0.12f, Swatch.Cream);
			});

			// Shelves on a wall: the board's top is at the pivot's height.
			void Board(PieceBuilder b, float half)
			{
				Wood(b, -half, -0.035f, 0f, half, 0f, 0.26f, 0);
				b.Use(Surface.Furniture);
				foreach (float x in new[] { -half * 0.7f, half * 0.7f })
				{
					b.Push(V(x, 0f, 0f), new Vector3(0f, -90f, 0f));
					b.Extrude(new[] { P(0f, -0.26f), P(0.045f, -0.24f), P(0.07f, -0.13f), P(0.2f, -0.075f), P(0.22f, -0.034f), P(0f, -0.034f) }, -0.015f, 0.015f, 0.005f, 1);
					b.Pop();
				}
			}
			Indoor(list, FurniturePart.WallShelf, Facing.Timber, "Pot Shelf", 0f, 0f, 0f, 0f, b =>
			{
				Board(b, 0.6f);
				Jar(b, V(-0.48f, 0f, 0.13f), 0.07f, Swatch.Clay);
				Jar(b, V(-0.31f, 0f, 0.12f), 0.055f, Swatch.Cream);
				for (int i = 0; i < 4; i++) Plate(b, V(-0.08f, 0.014f * i, 0.13f), 0.105f, Swatch.Clay);
				Mug(b, V(0.13f, 0f, 0.14f), 30f);
				Mug(b, V(0.25f, 0f, 0.12f), 80f);
				Bottle(b, V(0.39f, 0f, 0.12f), 0.27f, Swatch.Green);
				Bottle(b, V(0.5f, 0f, 0.13f), 0.2f, Swatch.Leather);
			});
			Indoor(list, FurniturePart.WallShelf, Facing.Board, "Book Shelf", 0f, 0f, 0f, 0f, b =>
			{
				Board(b, 0.6f);
				Books(b, -0.56f, 0.22f, 0f, 0.04f, 0.2f, 0.27f);
				Candle(b, V(0.35f, 0f, 0.13f));
				Scroll(b, V(0.48f, 0f, 0.12f), 80f, 0.2f);
				Scroll(b, V(0.52f, 0f, 0.12f), 86f, 0.2f);
			});
			Indoor(list, FurniturePart.WallShelf, Facing.Stone, "Potion Shelf", 0f, 0f, 0f, 0f, b =>
			{
				Board(b, 0.6f);
				var inks = new[] { Swatch.Red, Swatch.Green, Swatch.Blue, Swatch.Purple, Swatch.FlowerYellow };
				for (int i = 0; i < 8; i++) Bottle(b, V(-0.52f + 0.115f * i, 0f, 0.13f + 0.03f * (i % 2)), b.Random.Between(0.14f, 0.26f), inks[i % inks.Length]);
				Skull(b, V(0.47f, 0.08f, 0.13f), -15f, 0.95f);
			});

			Indoor(list, FurniturePart.Shelving, Facing.Timber, "Store Shelves", 1.4f, 1.9f, 0f, 0.45f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.7f, 0.63f }) foreach (float z in new[] { 0.01f, 0.37f }) b.Box(x, 0f, z, x + 0.07f, 1.9f, z + 0.07f, 0.01f, 1, Faces.Bottom, true);
				var levels = new[] { 0.18f, 0.7f, 1.2f, 1.68f };
				foreach (float y in levels) b.Box(-0.72f, y - 0.035f, 0.01f, 0.72f, y, 0.45f, 0.008f, 0, Faces.None, true);
				b.Beam(V(-0.66f, 0.22f, 0.02f), V(0.66f, 1.62f, 0.02f), 0.02f, 0.06f, front, 0.005f);
				Goods(b, levels[0], 0.42f, 0);
				Goods(b, levels[1], 0.38f, 1);
				Goods(b, levels[2], 0.36f, 2);
				Goods(b, levels[3], 0.3f, 3);
			});
			Indoor(list, FurniturePart.Bookcase, Facing.Timber, "Bookcase", 1.2f, 2.15f, 0f, 0.36f, b => Case(b, 0.6f, 2.15f, 5, 0.94f));
			Indoor(list, FurniturePart.Bookcase, Facing.Timber, "Bookcase Untidy", 1.2f, 2.15f, 0f, 0.36f, b => Case(b, 0.6f, 2.15f, 5, 0.72f));
			Indoor(list, FurniturePart.Bookcase, Facing.Board, "Low Bookcase", 1.2f, 1.1f, 0f, 0.36f, b =>
			{
				Case(b, 0.6f, 1.1f, 2, 0.88f);
				OpenBook(b, V(-0.2f, 1.1f, 0.18f), 172f);
				Candle(b, V(0.42f, 1.1f, 0.16f), 0.15f);
			});
			Indoor(list, FurniturePart.ScrollRack, Facing.Any, "Scroll Rack", 1.2f, 1.7f, 0f, 0.42f, b =>
			{
				Wood(b, -0.6f, 0f, 0f, 0.6f, 1.7f, 0.025f, 1);
				foreach (float x in new[] { -0.62f, 0.58f }) Wood(b, x, 0f, 0f, x + 0.04f, 1.7f, 0.4f, 1);
				Wood(b, -0.66f, 1.7f, -0.01f, 0.66f, 1.75f, 0.43f, 0);
				Wood(b, -0.6f, 0f, 0f, 0.6f, 0.12f, 0.38f, 0);
				// Boards laid crosswise make diamond-shaped holes.
				const float cell = 0.2633f;
				b.Use(Surface.Furniture);
				for (int i = -3; i <= 3; i++) for (int k = -1; k <= 1; k += 2)
				{
					float at = i * cell * 2f, x0 = Math.Max(-0.58f, at - 0.79f), x1 = Math.Min(0.58f, at + 0.79f);
					if (x1 - x0 < 0.1f) continue;
					b.Beam(V(x0, 0.91f + k * (x0 - at), 0.2f), V(x1, 0.91f + k * (x1 - at), 0.2f), 0.016f, 0.36f, front, 0f);
				}
				for (int c = -2; c <= 2; c++) for (int r = -2; r <= 2; r++)
				{
					if (((c + r) & 1) != 0 || b.Random.Chance(0.12f)) continue;
					int rolls = b.Fine ? 3 : 1;
					for (int s = 0; s < rolls; s++)
					{
						Vector3 at = V(c * cell + (s - 1) * 0.045f * (rolls > 1 ? 1f : 0f), 0.91f + r * cell - 0.14f + (s == 1 ? 0f : 0.045f), 0.05f);
						b.Use(s == 2 ? Swatch.Cream : Swatch.Paper);
						b.Round(at, at + V(0f, 0f, 0.3f + b.Random.Between(0f, 0.07f)), 0.03f, 0.03f, 7);
					}
				}
			});
			Indoor(list, FurniturePart.HerbShelf, Facing.Timber, "Herb Shelf", 1.4f, 1.9f, 0f, 0.45f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.7f, 0.64f }) b.Box(x, 0f, 0f, x + 0.06f, 1.95f, 0.36f, 0.01f, 1, Faces.Bottom, true);
				foreach (float y in new[] { 0.3f, 0.88f, 1.3f }) b.Box(-0.65f, y - 0.03f, 0f, 0.65f, y, y < 0.9f && y > 0.8f ? 0.46f : 0.34f, 0.008f, 0, Faces.None, true);
				var glazes = new[] { Swatch.Clay, Swatch.Cream, Swatch.Green, Swatch.Leather };
				for (int i = 0; i < 6; i++) Jar(b, V(-0.53f + 0.21f * i, 1.3f, 0.17f), 0.062f + 0.012f * (i % 3), glazes[i % 4]);
				for (int i = 0; i < 4; i++) Jar(b, V(-0.48f + 0.32f * i, 0.3f, 0.17f), 0.1f, glazes[(i + 1) % 4]);
				b.Use(Swatch.Clay);
				b.Lathe(V(0.32f, 0.88f, 0.27f), new[] { P(0f, 0f), P(0.05f, 0f), P(0.09f, 0.05f), P(0.1f, 0.1f), P(0.085f, 0.1f), P(0.05f, 0.03f), P(0f, 0.02f) }, 10);
				b.Use(Surface.Furniture);
				b.Tube(new[] { V(0.31f, 0.92f, 0.27f), V(0.4f, 1.06f, 0.3f) }, 0.016f, 6, new[] { 1.5f, 0.8f });
				Paper(b, V(-0.3f, 0.88f, 0.27f), 8f, 0.2f, 0.26f);
				// Bunches hung head down from a rod.
				b.Use(Surface.Timber);
				b.Round(V(-0.66f, 1.88f, 0.22f), V(0.66f, 1.88f, 0.22f), 0.014f, 0.014f, 6);
				for (int i = 0; i < 7; i++) Bunch(b, V(-0.54f + 0.18f * i, 1.87f, 0.22f), i);
			});
			Indoor(list, FurniturePart.WineRack, Facing.Any, "Wine Rack", 1.2f, 1.2f, 0f, 0.4f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.6f, 0.54f }) b.Box(x, 0f, 0.01f, x + 0.06f, 1.2f, 0.36f, 0.01f, 1, Faces.Bottom, true);
				b.Box(-0.64f, 1.2f, 0f, 0.64f, 1.24f, 0.39f, 0.01f, 0, Faces.None, true);
				for (int r = 0; r < 5; r++)
				{
					float y = 0.14f + 0.22f * r;
					b.Use(Surface.Timber);
					foreach (float z in new[] { 0.05f, 0.28f }) b.Box(-0.55f, y - 0.03f, z, 0.55f, y, z + 0.035f, 0.005f, 0, Faces.None, true);
					for (int i = 0; i < 9; i++)
					{
						if (b.Random.Chance(0.2f)) continue;
						b.Push(V(-0.48f + 0.12f * i, y + 0.042f, 0.03f), new Vector3(90f, 0f, 0f));
						Bottle(b, Vector3.zero, 0.33f, i % 4 == 1 ? Swatch.Leather : Swatch.Green);
						b.Pop();
					}
				}
			});
		}

		/// <summary>A tunic on its hanger, across x: narrow at the belt, its skirt in folds that open towards the hem.</summary>
		private static void Garment(PieceBuilder b, float wide, float low)
		{
			int round = b.Sides(18);
			var rings = new List<Vector3[]>();
			// How wide, how deep and how folded it is at each height.
			foreach ((float y, float across, float deep, float fold) in new[] { (low, wide * 1.05f, 0.06f, 0.5f), (low + (1.18f - low) * 0.5f, wide * 0.86f, 0.05f, 0.35f), (1.18f, wide * 0.62f, 0.04f, 0f), (1.4f, wide * 0.82f, 0.05f, 0f), (1.49f, wide * 0.92f, 0.035f, 0f), (1.55f, wide * 0.25f, 0.022f, 0f) })
			{
				var ring = new Vector3[round];
				for (int i = 0; i < round; i++)
				{
					StructureMath.SinCos(360f * i / round, out float s, out float c);
					ring[i] = V(s * across, y, c * deep * (1f + fold * ((i & 1) == 0 ? 1f : -1f)));
				}
				rings.Add(ring);
			}
			b.Loft(rings, true, true, 50f);
		}

		private static void Straps(PieceBuilder b, float z, float top, float below)
		{
			b.Use(Swatch.Iron);
			foreach (float x in new[] { -0.34f, 0.28f })
			{
				b.Box(x, 0.1f, z - 0.01f, x + 0.06f, below, z + 0.004f, 0.003f);
				b.Box(x, top - 0.005f, 0f, x + 0.06f, top + 0.006f, 0.535f, 0.003f);
			}
			b.Box(-0.06f, below - 0.14f, z - 0.01f, 0.06f, below, z + 0.008f, 0.004f);
			b.Box(-0.03f, below - 0.08f, 0.52f, 0.03f, top + 0.004f, 0.545f, 0.004f);
		}

		private static void Padlock(PieceBuilder b, Vector3 at, float size)
		{
			b.Push(at, default, V(size, size, size));
			b.Use(Swatch.Brass);
			b.Box(-0.045f, -0.05f, -0.018f, 0.045f, 0.035f, 0.018f, 0.009f);
			b.Use(Swatch.Iron);
			b.Tube(new[] { V(-0.028f, 0.02f, 0f), V(-0.028f, 0.06f, 0f), V(0f, 0.082f, 0f), V(0.028f, 0.06f, 0f), V(0.028f, 0.02f, 0f) }, 0.008f, 5);
			b.Use(Swatch.Soot);
			b.Box(-0.006f, -0.03f, 0.016f, 0.006f, 0f, 0.0195f);
			b.Pop();
		}

		/// <summary>A bunch of drying herbs that hangs from the point.</summary>
		private static void Bunch(PieceBuilder b, Vector3 at, int kind)
		{
			var heads = new[] { Swatch.Leaf, Swatch.Purple, Swatch.Moss, Swatch.FlowerYellow };
			b.Use(Swatch.Straw);
			b.Tube(new[] { at + V(0f, 0.02f, 0f), at + V(0f, -0.12f, 0f) }, 0.014f, 5);
			b.Use(heads[kind % 4]);
			b.Lathe(at + V(0f, -0.38f, 0f), new[] { P(0f, 0f), P(0.045f, 0.05f), P(0.062f, 0.13f), P(0.03f, 0.25f), P(0.01f, 0.28f) }, 7, 0f, 360f, 10f);
			if (b.Fine) for (int i = 0; i < 5; i++) b.Beam(at + V(0f, -0.14f, 0f), at + Round(i * 72f, 0.07f, -0.36f - 0.03f * (i % 2)), 0.02f, 0.006f, Round(i * 72f, 1f), 0f);
		}

		/// <summary>One shelf's worth of a storeroom, from x = -0.62 to 0.62.</summary>
		private static void Goods(PieceBuilder b, float y, float room, int kind)
		{
			switch (kind)
			{
				case 0:
					for (int i = 0; i < 3; i++) SackOf(b, V(-0.42f + 0.42f * i, y, 0.23f), 0.75f * room / 0.42f, i * 50f);
					break;
				case 1:
					Wood(b, -0.6f, y, 0.06f, -0.2f, y + 0.26f, 0.4f, 0);
					Bowl(b, V(0.02f, y, 0.22f), 0.13f, Swatch.Clay, Swatch.Apple);
					for (int i = 0; i < 3; i++) Jar(b, V(0.28f + 0.15f * i, y, 0.2f + 0.05f * (i % 2)), 0.07f, i % 2 == 0 ? Swatch.Clay : Swatch.Cream);
					break;
				case 2:
					for (int i = 0; i < 4; i++) Bottle(b, V(-0.56f + 0.09f * i, y, 0.2f + 0.05f * (i % 2)), 0.27f, i % 2 == 0 ? Swatch.Green : Swatch.Leather);
					for (int i = 0; i < 5; i++) Plate(b, V(-0.06f, y + 0.014f * i, 0.23f), 0.125f);
					b.Use(Swatch.FlowerYellow);
					for (int i = 0; i < 2; i++) b.Round(V(0.36f, y + 0.09f * i, 0.23f), V(0.36f, y + 0.088f + 0.09f * i, 0.23f), 0.15f, 0.15f, 12);
					break;
				default:
					b.Use(Surface.Cloth);
					for (int i = 0; i < 3; i++) b.Round(V(-0.6f + 0.03f * i, y + 0.055f + (i == 2 ? 0.095f : 0f), i == 2 ? 0.225f : 0.16f + 0.13f * i), V(-0.05f + 0.03f * i, y + 0.055f + (i == 2 ? 0.095f : 0f), i == 2 ? 0.225f : 0.16f + 0.13f * i), 0.06f, 0.06f, 8);
					Jar(b, V(0.22f, y, 0.22f), 0.1f, Swatch.Leather);
					Jar(b, V(0.47f, y, 0.22f), 0.085f, Swatch.Clay);
					break;
			}
		}

		private static void Case(PieceBuilder b, float half, float tall, int shelves, float fill)
		{
			Wood(b, -half, 0f, 0f, half, tall - 0.05f, 0.02f, 1);
			foreach (float x in new[] { -half, half - 0.04f }) Wood(b, x, 0f, 0f, x + 0.04f, tall - 0.04f, 0.33f, 1);
			Wood(b, -half - 0.04f, tall - 0.05f, -0.01f, half + 0.04f, tall, 0.37f, 0);
			Wood(b, -half - 0.01f, 0f, 0f, half + 0.01f, 0.1f, 0.35f, 0);
			float room = (tall - 0.16f) / shelves;
			for (int i = 0; i < shelves; i++)
			{
				float y = 0.1f + room * i;
				if (i > 0) Wood(b, -half + 0.03f, y - 0.025f, 0.01f, half - 0.03f, y, 0.32f, 0);
				Books(b, -half + 0.045f, half - 0.045f, y, 0.08f, 0.29f, room - 0.04f, fill);
			}
		}

		// ── Goods that stand about ──

		/// <summary>A cask along y, its foot at the point.</summary>
		private static void Cask(PieceBuilder b, Vector3 foot, float tall, float r)
		{
			b.Push(foot);
			b.Use(Surface.Planks);
			float rim = b.Middling ? 0.03f : 0f;
			b.Lathe(Vector3.zero, new[] { P(0f, rim), P(r * 0.74f, rim), P(r * 0.76f, 0f), P(r * 0.82f, 0f), P(r * 0.94f, tall * 0.22f), P(r, tall * 0.5f), P(r * 0.94f, tall * 0.78f), P(r * 0.82f, tall), P(r * 0.76f, tall), P(r * 0.74f, tall - rim), P(0f, tall - rim) }, 14, 0f, 360f, 30f);
			b.Use(Surface.Metal);
			foreach (float t in new[] { 0.07f, 0.27f, 0.73f, 0.93f })
			{
				if (!b.Middling && t > 0.1f && t < 0.9f) continue;
				float at = r * (0.82f + 0.18f * (float)Math.Sin(Math.PI * t)) + 0.007f, w = tall * 0.027f;
				b.Lathe(V(0f, tall * t, 0f), new[] { P(at - 0.012f, -w), P(at, -w), P(at, w), P(at - 0.012f, w) }, 14);
			}
			b.Pop();
		}

		/// <summary>A full sack that sits, tied at the neck.</summary>
		private static void SackOf(PieceBuilder b, Vector3 at, float size, float yaw)
		{
			b.Push(at, new Vector3(0f, yaw, 0f), V(size, size, size));
			b.Use(Swatch.Sack);
			b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.17f, 0.005f), P(0.23f, 0.08f), P(0.225f, 0.22f), P(0.16f, 0.36f), P(0.055f, 0.43f), P(0.05f, 0.45f), P(0.1f, 0.52f), P(0f, 0.5f) }, 10, 0f, 360f, 60f);
			b.Use(Swatch.Rope);
			if (b.Fine) Ring(b, V(0f, 0.44f, 0f), 0.054f, 0.011f, 8);
			b.Pop();
		}

		private static void AddGoods(List<BuiltinPiece> list)
		{
			list.Add(FurniturePart.Barrel, Facing.Timber, "Cask Standing", b =>
			{
				b.SolidBetween(-0.27f, 0f, -0.27f, 0.27f, 0.9f, 0.27f);
				Cask(b, Vector3.zero, 0.9f, 0.33f);
			});
			list.Add(FurniturePart.Barrel, Facing.Log, "Cask Tapped", b =>
			{
				// On its side in a cradle, the tap towards +z.
				b.SolidBetween(-0.33f, 0f, -0.42f, 0.33f, 0.85f, 0.45f);
				b.Push(V(0f, 0.5f, -0.45f), new Vector3(90f, 0f, 0f));
				Cask(b, Vector3.zero, 0.9f, 0.34f);
				b.Pop();
				b.Use(Surface.Timber);
				foreach (float z in new[] { -0.3f, 0.24f })
				{
					b.Box(-0.38f, 0f, z, 0.38f, 0.17f, z + 0.08f, 0.012f, 0, Faces.Bottom, true);
					if (!b.Middling) continue;
					for (int k = -1; k <= 1; k += 2) b.Hexa(new[] { V(k * 0.29f - 0.09f, 0.16f, z), V(k * 0.29f + 0.09f, 0.16f, z), V(k * 0.33f - 0.05f, 0.33f, z), V(k * 0.33f + 0.05f, 0.33f, z), V(k * 0.29f - 0.09f, 0.16f, z + 0.08f), V(k * 0.29f + 0.09f, 0.16f, z + 0.08f), V(k * 0.33f - 0.05f, 0.33f, z + 0.08f), V(k * 0.33f + 0.05f, 0.33f, z + 0.08f) }, 0.01f);
				}
				if (!b.Middling) return;
				b.Use(Swatch.Brass);
				b.Round(V(0f, 0.3f, 0.41f), V(0f, 0.3f, 0.53f), 0.02f, 0.016f, 7);
				b.Round(V(0f, 0.31f, 0.51f), V(0f, 0.25f, 0.51f), 0.013f, 0.013f, 6);
				b.Box(-0.035f, 0.33f, 0.475f, 0.035f, 0.345f, 0.495f, 0.004f);
			});

			void Boards(PieceBuilder b, bool top)
			{
				b.Use(Surface.Timber);
				const float h = 0.35f;
				if (!b.Middling)
				{
					b.Box(-h, 0f, -h, h, 0.7f, h, 0f, 0, top ? Faces.Bottom : Faces.Bottom, true);
					return;
				}
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, new Vector3(0f, side * 90f, 0f));
					for (int i = 0; i < 4; i++) b.Box(-h + 0.03f, 0.015f + 0.17f * i, h - 0.05f, h - 0.03f, 0.18f + 0.17f * i, h - 0.025f, 0.006f, 0, Faces.None, true);
					b.Box(-h, 0f, h - 0.03f, -h + 0.08f, 0.7f, h, 0.008f, 1, Faces.Bottom, true);
					b.Box(h - 0.08f, 0f, h - 0.03f, h - 0.03f, 0.7f, h, 0.008f, 1, Faces.Bottom, true);
					if (b.Fine)
					{
						b.Use(Swatch.Iron);
						foreach (float y in new[] { 0.1f, 0.27f, 0.44f, 0.61f }) foreach (float x in new[] { -h + 0.04f, h - 0.055f }) b.Box(x - 0.008f, y - 0.008f, h - 0.002f, x + 0.008f, y + 0.008f, h + 0.004f, 0f, -1, Faces.Back);
						b.Use(Surface.Timber);
					}
					b.Pop();
				}
				if (top) for (int i = 0; i < 4; i++) b.Box(-h, 0.7f - 0.03f, -h + 0.175f * i + 0.002f, h, 0.7f, -h + 0.175f * (i + 1) - 0.002f, 0.006f, 0, Faces.None, true);
			}
			list.Add(FurniturePart.Crate, Facing.Timber, "Crate Nailed", b =>
			{
				b.SolidBetween(-0.35f, 0f, -0.35f, 0.35f, 0.7f, 0.35f);
				Boards(b, true);
			});
			list.Add(FurniturePart.Crate, Facing.Board, "Crate Braced", b =>
			{
				b.SolidBetween(-0.35f, 0f, -0.35f, 0.35f, 0.7f, 0.35f);
				Boards(b, true);
				if (!b.Middling) return;
				b.Use(Surface.Timber);
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, new Vector3(0f, side * 90f, 0f));
					b.Beam(V(-0.25f, 0.09f, 0.335f), V(0.25f, 0.61f, 0.335f), 0.075f, 0.022f, front, 0.006f);
					foreach (float y in new[] { 0f, 0.62f }) b.Box(-0.27f, y, 0.32f, 0.27f, y + 0.08f, 0.348f, 0.006f, 0, Faces.None, true);
					b.Pop();
				}
			});
			list.Add(FurniturePart.Crate, Facing.Log, "Crate Of Apples", b =>
			{
				b.SolidBetween(-0.35f, 0f, -0.35f, 0.35f, 0.6f, 0.35f);
				b.Push(Vector3.zero, default, V(1f, 0.72f, 1f));
				Boards(b, false);
				b.Pop();
				b.Use(Swatch.Straw);
				if (b.Middling) b.Box(-0.295f, 0.3f, -0.295f, 0.295f, 0.41f, 0.295f, 0.02f);
				b.Use(Swatch.Apple);
				if (b.Fine) for (int i = 0; i < 30; i++) b.Ball(V(-0.265f + 0.106f * (i % 6) + 0.02f * (i / 6 % 2), 0.45f + b.Random.Between(-0.012f, 0.03f), -0.25f + 0.125f * (i / 6)), V(0.052f, 0.049f, 0.052f), 6);
				else b.Box(-0.32f, 0.38f, -0.32f, 0.32f, 0.49f, 0.32f, 0.04f);
			});

			list.Add(FurniturePart.Sack, Facing.Any, "Sack Upright", b =>
			{
				b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 0.6f, 0.22f);
				SackOf(b, Vector3.zero, 1.3f, 0f);
			});
			list.Add(FurniturePart.Sack, Facing.Log, "Sacks Heaped", b =>
			{
				b.SolidBetween(-0.55f, 0f, -0.35f, 0.55f, 0.55f, 0.35f);
				b.Use(Swatch.Sack);
				Vector3[] lie = { V(-0.33f, 0.14f, 0f), V(0.33f, 0.14f, 0.02f), V(0f, 0.38f, 0.01f) };
				for (int i = 0; i < 3; i++)
				{
					// Flour sacks lie flat, their corners tied into ears.
					b.Push(lie[i], new Vector3(0f, b.Random.Between(-10f, 10f), 0f));
					b.Ball(Vector3.zero, V(0.33f, 0.145f, 0.3f), 11);
					if (b.Fine) foreach (float x in new[] { -0.28f, 0.28f }) foreach (float z in new[] { -0.18f, 0.18f }) b.Boulder(V(x, 0f, z), V(0.06f, 0.05f, 0.06f), 0.2f, 2);
					b.Pop();
				}
			});
			list.Add(FurniturePart.Sack, Facing.Timber, "Sack Of Grain", b =>
			{
				b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 0.5f, 0.22f);
				b.Use(Swatch.Sack);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.21f, 0.005f), P(0.28f, 0.1f), P(0.27f, 0.32f), P(0.22f, 0.45f), P(0.25f, 0.5f), P(0.27f, 0.47f), P(0.265f, 0.53f), P(0.215f, 0.53f), P(0.2f, 0.43f) }, 12, 0f, 360f, 60f);
				b.Use(Swatch.Straw);
				b.Lathe(V(0f, 0.43f, 0f), new[] { P(0.21f, 0f), P(0.1f, 0.05f), P(0f, 0.065f) }, 10);
			});

			void Weave(PieceBuilder b, float r0, float r1, float tall)
			{
				b.Use(Surface.Wattle);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(r0, 0f), P((r0 + r1) * 0.54f, tall * 0.5f), P(r1, tall), P(r1 * 0.92f, tall), P(r1 * 0.88f, tall * 0.7f) }, 13, 0f, 360f, 50f);
				b.Use(Surface.Rope);
				if (b.Middling) Ring(b, V(0f, tall, 0f), r1 * 0.96f, 0.018f, 14);
			}
			list.Add(FurniturePart.Basket, Facing.Any, "Basket Apples", b =>
			{
				Weave(b, 0.17f, 0.24f, 0.26f);
				b.Use(Swatch.Straw);
				if (b.Middling) b.Lathe(V(0f, 0.22f, 0f), new[] { P(0.215f, 0f), P(0f, 0.03f) }, 10);
				b.Use(Swatch.Apple);
				if (b.Middling) for (int i = 0; i < (b.Fine ? 14 : 6); i++) b.Ball(Round(i * 137.5f, 0.055f * (float)Math.Sqrt(i), 0.27f - 0.004f * i), V(0.046f, 0.044f, 0.046f), 6);
				else b.Ball(V(0f, 0.22f, 0f), V(0.2f, 0.07f, 0.2f), 5);
				b.Use(Surface.Wattle);
				if (b.Middling) b.Tube(Arc(V(0f, 0.25f, 0f), 0.23f, -90f, 90f, 9), 0.014f, 5);
			});
			list.Add(FurniturePart.Basket, Facing.Cloth, "Basket Laundry", b =>
			{
				Weave(b, 0.2f, 0.29f, 0.34f);
				var cloth = new[] { Swatch.Linen, Swatch.Blue, Swatch.Cream, Swatch.Red };
				for (int i = 0; i < (b.Middling ? 5 : 1); i++)
				{
					b.Use(cloth[i % 4]);
					b.Boulder(Round(i * 80f, 0.1f, 0.33f + 0.02f * i), V(0.15f, 0.07f, 0.12f), 0.3f, 3);
				}
			});
			list.Add(FurniturePart.Basket, Facing.Thatch, "Basket Lidded", b =>
			{
				Weave(b, 0.18f, 0.2f, 0.42f);
				b.Use(Surface.Wattle);
				b.Lathe(V(0f, 0.42f, 0f), new[] { P(0.21f, 0f), P(0.215f, 0.03f), P(0.1f, 0.09f), P(0.03f, 0.1f), P(0.035f, 0.14f), P(0f, 0.15f) }, 13, 0f, 360f, 50f);
			});

			list.Add(FurniturePart.Pot, Facing.Adobe, "Storage Jar", b =>
			{
				b.SolidBetween(-0.22f, 0f, -0.22f, 0.22f, 0.75f, 0.22f);
				b.Use(Swatch.Clay);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.12f, 0f), P(0.2f, 0.14f), P(0.29f, 0.42f), P(0.27f, 0.6f), P(0.15f, 0.74f), P(0.14f, 0.8f), P(0.18f, 0.84f), P(0.165f, 0.855f), P(0.11f, 0.8f), P(0f, 0.76f) }, 14, 0f, 360f, 50f);
				if (!b.Middling) return;
				b.Use(Swatch.Cream);
				b.Lathe(V(0f, 0.44f, 0f), new[] { P(0.29f, 0f), P(0.295f, 0.02f), P(0.289f, 0.04f) }, 14);
				b.Lathe(V(0f, 0.5f, 0f), new[] { P(0.287f, 0f), P(0.29f, 0.01f), P(0.284f, 0.02f) }, 14);
				b.Use(Swatch.Clay);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.14f, 0.78f, 0f), V(k * 0.25f, 0.78f, 0f), V(k * 0.27f, 0.66f, 0f), V(k * 0.24f, 0.6f, 0f) }, 0.018f, 5);
			});
			list.Add(FurniturePart.Pot, Facing.Marble, "Painted Vase", b =>
			{
				b.SolidBetween(-0.16f, 0f, -0.16f, 0.16f, 0.7f, 0.16f);
				b.Use(Swatch.FlowerWhite);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.1f, 0f), P(0.09f, 0.03f), P(0.19f, 0.32f), P(0.18f, 0.46f), P(0.075f, 0.58f), P(0.07f, 0.68f), P(0.13f, 0.76f), P(0.115f, 0.765f), P(0.055f, 0.68f) }, 14, 0f, 360f, 50f);
				b.Use(Swatch.Blue);
				foreach (Vector2 band in new[] { P(0.118f, 0.1f), P(0.193f, 0.4f), P(0.08f, 0.6f) }) b.Lathe(V(0f, band.y, 0f), new[] { P(band.x - 0.004f, -0.015f), P(band.x + 0.003f, -0.01f), P(band.x + 0.003f, 0.01f), P(band.x - 0.004f, 0.015f) }, 14);
				if (b.Fine) for (int i = 0; i < 8; i++) b.Beam(Round(i * 45f, 0.146f, 0.2f), Round(i * 45f, 0.183f, 0.31f), 0.035f, 0.005f, Round(i * 45f, 1f), 0f);
			});
			list.Add(FurniturePart.Pot, Facing.Stone, "Stone Urn", b =>
			{
				b.SolidBetween(-0.25f, 0f, -0.25f, 0.25f, 0.8f, 0.25f);
				b.Use(Surface.Carved);
				b.Box(-0.2f, 0f, -0.2f, 0.2f, 0.09f, 0.2f, 0.015f, -1, Faces.Bottom);
				b.Lathe(V(0f, 0.09f, 0f), new[] { P(0.15f, 0f), P(0.07f, 0.06f), P(0.07f, 0.12f), P(0.2f, 0.22f), P(0.3f, 0.45f), P(0.24f, 0.55f), P(0.24f, 0.6f), P(0.33f, 0.68f), P(0.32f, 0.71f), P(0.24f, 0.7f), P(0f, 0.6f) }, 14, 0f, 360f, 40f);
			});
			list.Add(FurniturePart.Pot, Facing.Metal, "Brass Jug", b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.1f, 0f), P(0.14f, 0.1f), P(0.12f, 0.22f), P(0.06f, 0.3f), P(0.075f, 0.38f), P(0.065f, 0.38f), P(0.05f, 0.31f) }, 12, 0f, 360f, 50f);
				if (b.Middling) b.Tube(new[] { V(0.06f, 0.36f, 0f), V(0.15f, 0.36f, 0f), V(0.17f, 0.24f, 0f), V(0.12f, 0.14f, 0f) }, 0.012f, 5);
			});
			list.Add(FurniturePart.Bucket, Facing.Any, "Bucket", b =>
			{
				b.Use(Surface.Planks);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.12f, 0f), P(0.16f, 0.29f), P(0.145f, 0.29f), P(0.13f, 0.2f) }, 12);
				b.Use(Swatch.Water);
				b.Lathe(V(0f, 0.2f, 0f), new[] { P(0.14f, 0f), P(0f, 0.001f) }, 12);
				if (!b.Middling) return;
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0.05f, 0f), new[] { P(0.124f, 0f), P(0.133f, 0.001f), P(0.137f, 0.025f), P(0.124f, 0.026f) }, 12);
				b.Lathe(V(0f, 0.22f, 0f), new[] { P(0.145f, 0f), P(0.156f, 0.001f), P(0.159f, 0.025f), P(0.145f, 0.026f) }, 12);
				b.Tube(new[] { V(-0.16f, 0.27f, 0f), V(-0.13f, 0.38f, 0.05f), V(0f, 0.43f, 0.08f), V(0.13f, 0.38f, 0.05f), V(0.16f, 0.27f, 0f) }, 0.007f, 4);
			});
		}
	}
}
