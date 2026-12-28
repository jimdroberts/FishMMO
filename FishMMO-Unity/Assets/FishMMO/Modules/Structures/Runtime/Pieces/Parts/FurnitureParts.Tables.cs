using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Tables and what lies on them.</summary>
	internal static partial class FurnitureParts
	{
		/// <summary>How high a table's top is.</summary>
		internal const float TableTop = 0.76f;

		private static void AddTables(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.Table, Facing.Timber, "Trestle Table", 1.8f, TableTop, -0.4f, 0.4f, b =>
			{
				b.Use(Surface.Timber);
				for (int i = 0; i < 4; i++) b.Box(-0.9f + b.Random.Between(-0.015f, 0.01f), TableTop - 0.045f, -0.4f + i * 0.2f + 0.002f, 0.9f + b.Random.Between(-0.01f, 0.015f), TableTop - b.Random.Between(0f, 0.003f), -0.2f + i * 0.2f - 0.002f, 0.008f, 0, Faces.None, true);
				for (int k = -1; k <= 1; k += 2)
				{
					float x = k * 0.62f;
					b.Box(x - 0.045f, 0f, -0.34f, x + 0.045f, 0.07f, 0.34f, 0.015f, 2, Faces.Bottom, true);
					b.Box(x - 0.04f, 0.65f, -0.35f, x + 0.04f, 0.72f, 0.35f, 0.012f, 2, Faces.None, true);
					for (int s = -1; s <= 1; s += 2) b.Beam(V(x, 0.05f, s * 0.24f), V(x, 0.67f, -s * 0.18f), 0.05f, 0.075f, V(1f, 0f, 0f), 0.01f);
				}
				b.Beam(V(-0.72f, 0.36f, 0.03f), V(0.72f, 0.36f, 0.03f), 0.04f, 0.09f, up, 0.01f);
				if (b.Fine) for (int k = -1; k <= 1; k += 2) b.Box(k * 0.7f - 0.012f, 0.28f, 0.01f, k * 0.7f + 0.012f, 0.44f, 0.05f, 0.004f);
			});
			Indoor(list, FurniturePart.Table, Facing.Board, "Turned Table", 1.8f, TableTop, -0.4f, 0.4f, b =>
			{
				Wood(b, -0.9f, TableTop - 0.04f, -0.42f, 0.9f, TableTop, 0.42f, 0, 0.015f);
				Wood(b, -0.8f, TableTop - 0.14f, -0.33f, 0.8f, TableTop - 0.035f, 0.33f, 0);
				foreach (float x in new[] { -0.74f, 0.74f }) foreach (float z in new[] { -0.28f, 0.28f }) Turned(b, V(x, 0f, z), TableTop - 0.05f, 0.045f);
				foreach (float x in new[] { -0.74f, 0.74f }) Wood(b, x - 0.03f, 0.08f, -0.28f, x + 0.03f, 0.13f, 0.28f, 2);
				Wood(b, -0.74f, 0.085f, -0.03f, 0.74f, 0.125f, 0.03f, 0);
			});
			Indoor(list, FurniturePart.Table, Facing.Marble, "Round Table", 1.1f, TableTop, -0.55f, 0.55f, b =>
			{
				b.Use(Surface.Furniture);
				b.Lathe(V(0f, TableTop - 0.045f, 0f), new[] { P(0f, 0f), P(0.52f, 0f), P(0.56f, 0.015f), P(0.56f, 0.033f), P(0.545f, 0.045f), P(0f, 0.045f) }, 20);
				b.Lathe(V(0f, 0.13f, 0f), new[] { P(0.06f, 0f), P(0.11f, 0.08f), P(0.05f, 0.2f), P(0.075f, 0.34f), P(0.045f, 0.46f), P(0.13f, 0.59f) }, 10);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.04f, 0.24f), Round(i * 120f, 0.2f, 0.17f), Round(i * 120f, 0.36f, 0.035f), Round(i * 120f, 0.43f, 0.03f) }, 0.034f, 6, new[] { 1.4f, 1.1f, 0.8f, 1f });
			});
			Indoor(list, FurniturePart.Table, Facing.Stone, "Stone Table", 1.8f, TableTop, -0.45f, 0.45f, b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.92f, TableTop - 0.12f, -0.46f, 0.92f, TableTop, 0.46f, 0.02f, 0.03f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.58f - 0.13f, 0f, -0.33f, k * 0.58f + 0.13f, TableTop - 0.1f, 0.33f, 0.035f, 1, Faces.Bottom);
					b.Box(k * 0.58f - 0.18f, 0f, -0.38f, k * 0.58f + 0.18f, 0.1f, 0.38f, 0.02f, 0, Faces.Bottom);
				}
			});
			Indoor(list, FurniturePart.Table, Facing.Log, "Half Log Table", 1.8f, TableTop, -0.4f, 0.4f, b =>
			{
				b.Use(Surface.Log);
				for (int i = 0; i < 2; i++) b.Round(V(-0.9f, TableTop - 0.15f, -0.2f + 0.4f * i), V(0.92f, TableTop - 0.15f, -0.2f + 0.4f * i), 0.2f, 0.18f, 10);
				b.Use(Surface.Timber);
				for (int i = 0; i < 2; i++) b.Box(-0.89f, TableTop - 0.06f, -0.385f + 0.4f * i, 0.91f, TableTop, -0.02f + 0.4f * i, 0.015f, 0, Faces.Bottom, true);
				b.Use(Surface.Log);
				foreach (float x in new[] { -0.6f, 0.6f }) for (int s = -1; s <= 1; s += 2) b.Round(V(x + 0.05f, 0f, s * 0.36f), V(x, 0.6f, s * 0.16f), 0.055f, 0.05f, 7);
			});
			Indoor(list, FurniturePart.Table, Facing.Cloth, "Low Table", 1.1f, 0.34f, -0.4f, 0.4f, b =>
			{
				Wood(b, -0.55f, 0.29f, -0.4f, 0.55f, 0.335f, 0.4f, 0, 0.015f);
				Wood(b, -0.49f, 0.23f, -0.34f, 0.49f, 0.295f, 0.34f, 0);
				foreach (float x in new[] { -0.46f, 0.46f }) foreach (float z in new[] { -0.31f, 0.31f })
				{
					b.Use(Surface.Furniture);
					b.Tube(new[] { V(x * 1.06f, 0.02f, z * 1.08f), V(x * 0.96f, 0.1f, z * 0.94f), V(x, 0.25f, z) }, 0.034f, 6, new[] { 1.2f, 0.7f, 1.2f });
				}
				if (!b.Fine) return;
				b.Use(Swatch.Gold);
				foreach (float x in new[] { -0.52f, 0.52f }) foreach (float z in new[] { -0.37f, 0.37f }) b.Box(x - 0.035f, 0.286f, z - 0.035f, x + 0.035f, 0.338f, z + 0.035f, 0.004f);
			});

			// Sets for the top of a table; several of one kind, so two tables in a room differ.
			Indoor(list, FurniturePart.TopSet, Facing.Timber, "Meal For Two", 0f, 0f, 0f, 0f, b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Plate(b, V(k * 0.24f, 0f, k * 0.12f));
					Mug(b, V(k * 0.24f + 0.13f, 0f, k * 0.03f), b.Random.Between(0f, 360f));
					b.Use(Swatch.Bread);
					b.Boulder(V(k * 0.24f, 0.03f, k * 0.12f), V(0.05f, 0.025f, 0.035f), 0.3f, 2);
				}
				Loaf(b, V(0.02f, 0f, 0.05f), 0f);
				b.Use(Swatch.FlowerYellow);
				b.Lathe(V(-0.03f, 0f, -0.19f), new[] { P(0f, 0f), P(0.07f, 0f), P(0.075f, 0.03f), P(0.07f, 0.06f), P(0f, 0.062f) }, 10);
				b.Hexa(new[] { V(0.06f, 0f, -0.15f), V(0.075f, 0f, -0.155f), V(0.06f, 0.06f, -0.15f), V(0.075f, 0.06f, -0.155f), V(0.075f, 0f, -0.08f), V(0.12f, 0f, -0.1f), V(0.075f, 0.06f, -0.08f), V(0.12f, 0.06f, -0.1f) }, 0.003f);
				Candle(b, V(-0.2f, 0f, 0.17f));
			});
			Indoor(list, FurniturePart.TopSet, Facing.Timber, "Meal Stew", 0f, 0f, 0f, 0f, b =>
			{
				Bowl(b, V(0f, 0f, 0f), 0.14f, Swatch.Iron, Swatch.Leather);
				Bowl(b, V(-0.26f, 0f, 0.13f), 0.075f, Swatch.Leather, Swatch.Bread);
				Bowl(b, V(0.25f, 0f, -0.11f), 0.075f, Swatch.Leather, Swatch.Bread);
				Mug(b, V(-0.3f, 0f, -0.04f), 200f);
				Loaf(b, V(0.27f, 0f, 0.13f), 30f, 0.9f);
				b.Use(Surface.Furniture);
				b.Tube(new[] { V(0.05f, 0.09f, 0.02f), V(0.13f, 0.17f, 0.05f), V(0.24f, 0.22f, 0.1f) }, 0.008f, 4);
			});
			Indoor(list, FurniturePart.TopSet, Facing.Cloth, "Feast Roast", 0f, 0f, 0f, 0f, b =>
			{
				// A roast bird on a dish with apples round it.
				Plate(b, V(0f, 0f, 0f), 0.24f, Swatch.Steel);
				b.Use(Swatch.Bread);
				b.Ball(V(0f, 0.09f, 0f), V(0.14f, 0.075f, 0.1f), 10);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Limb(new[] { V(-0.04f, 0.09f, k * 0.08f), V(-0.13f, 0.12f, k * 0.08f), V(-0.19f, 0.1f, k * 0.06f) }, new[] { 0.04f, 0.03f, 0.012f }, 6);
					b.Ball(V(0.03f, 0.1f, k * 0.09f), V(0.05f, 0.025f, 0.03f), 6);
				}
				b.Use(Swatch.Apple);
				for (int i = 0; i < 6; i++) b.Ball(Round(i * 60f + 20f, 0.19f, 0.04f), V(0.032f, 0.03f, 0.032f), 6);
				b.Use(Swatch.Gold);
				for (int k = -1; k <= 1; k += 2) b.Lathe(V(k * 0.32f, 0f, -k * 0.12f), new[] { P(0f, 0f), P(0.04f, 0f), P(0.012f, 0.03f), P(0.012f, 0.07f), P(0.045f, 0.11f), P(0.045f, 0.16f), P(0.037f, 0.16f), P(0f, 0.12f) }, 9);
				Plate(b, V(0.32f, 0f, 0.14f), 0.1f, Swatch.Steel);
				Plate(b, V(-0.32f, 0f, -0.14f), 0.1f, Swatch.Steel);
			});
			Indoor(list, FurniturePart.TopSet, Facing.Cloth, "Feast Fruit", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Gold);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.08f, 0f), P(0.025f, 0.04f), P(0.025f, 0.12f), P(0.2f, 0.17f), P(0.21f, 0.19f), P(0f, 0.165f) }, 12);
				for (int i = 0; i < 10; i++)
				{
					b.Use(i % 3 == 0 ? Swatch.Apple : i % 3 == 1 ? Swatch.FlowerYellow : Swatch.Purple);
					float r = i < 7 ? 0.12f : 0.045f;
					b.Ball(Round(i * 51.4f, r, i < 7 ? 0.21f : 0.265f), V(0.037f, 0.036f, 0.037f), 6);
				}
				Loaf(b, V(-0.31f, 0f, 0.05f), 0f);
				Loaf(b, V(-0.27f, 0f, -0.15f), 40f, 0.7f);
				Bottle(b, V(0.3f, 0f, 0.1f), 0.28f, Swatch.Green);
				Mug(b, V(0.32f, 0f, -0.1f), 90f);
				Candle(b, V(0.18f, 0f, -0.2f), 0.18f);
			});
			Indoor(list, FurniturePart.TopSet, Facing.Board, "Study Papers", 0f, 0f, 0f, 0f, b =>
			{
				OpenBook(b, V(-0.02f, 0f, 0.06f), 180f);
				Paper(b, V(0.27f, 0f, 0.09f), 12f, 0.2f, 0.28f);
				Paper(b, V(0.25f, 0.003f, 0.05f), -9f, 0.2f, 0.28f);
				for (int i = 0; i < 3; i++) Book(b, V(-0.29f, 0.04f * i, -0.1f), b.Random.Between(-15f, 15f));
				Ink(b, V(0.13f, 0f, -0.13f));
				Candle(b, V(-0.1f, 0f, -0.2f));
				Scroll(b, V(0.28f, 0f, -0.18f), 15f);
			});
			Indoor(list, FurniturePart.TopSet, Facing.Metal, "Cards And Dice", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Paper);
				for (int i = 0; i < 9; i++)
				{
					Vector3 at = i < 5 ? V(-0.2f + 0.035f * i, 0.001f * i, 0.16f - 0.006f * i) : V(b.Random.Between(-0.1f, 0.12f), 0.001f * i, b.Random.Between(-0.1f, 0.05f));
					b.Push(at, new Vector3(0f, i < 5 ? 8f * (i - 2) : b.Random.Between(0f, 180f), 0f));
					b.Box(-0.027f, 0f, -0.04f, 0.027f, 0.002f, 0.04f);
					b.Pop();
				}
				b.Use(Swatch.Cream);
				for (int i = 0; i < 3; i++) b.Box(0.17f + 0.045f * i, 0f, 0.05f + 0.02f * (i & 1), 0.192f + 0.045f * i, 0.022f, 0.072f + 0.02f * (i & 1), 0.004f);
				for (int i = 0; i < 6; i++) Coins(b, V(0.08f + 0.045f * (i % 3), 0f, -0.14f - 0.045f * (i / 3)), b.Random.Range(5) + 1);
				Mug(b, V(-0.28f, 0f, -0.1f), 150f);
				Mug(b, V(0.3f, 0f, 0.17f), 20f);
				Candle(b, V(-0.12f, 0f, -0.2f));
			});
			Indoor(list, FurniturePart.TopSet, Facing.Stone, "Kitchen Things", 0f, 0f, 0f, 0f, b =>
			{
				Wood(b, -0.2f, 0f, -0.13f, 0.12f, 0.022f, 0.12f, 0);
				b.Use(Swatch.Leaf);
				b.Boulder(V(-0.09f, 0.075f, 0.01f), V(0.065f, 0.06f, 0.065f), 0.3f, 4);
				b.Use(Swatch.Ember);
				for (int i = 0; i < 4; i++) b.Round(V(0f + 0.028f * i, 0.036f, -0.08f), V(0.005f + 0.028f * i, 0.036f, 0.06f), 0.015f, 0.004f, 5);
				Tool(b, V(0.03f, 0.022f, 0.1f), 10f, 2);
				Jar(b, V(0.27f, 0f, -0.13f), 0.06f, Swatch.Clay);
				Jar(b, V(0.32f, 0f, 0.03f), 0.045f, Swatch.Cream);
				Bowl(b, V(-0.31f, 0f, 0.05f), 0.095f, Swatch.Clay, Swatch.Cream);
			});

			Indoor(list, FurniturePart.GamesTable, Facing.Any, "Games Table", 0.72f, 0.74f, -0.36f, 0.36f, b =>
			{
				Wood(b, -0.37f, 0.7f, -0.37f, 0.37f, 0.74f, 0.37f, 0, 0.015f);
				Wood(b, -0.31f, 0.62f, -0.31f, 0.31f, 0.7f, 0.31f, 0);
				foreach (float x in new[] { -0.28f, 0.28f }) foreach (float z in new[] { -0.28f, 0.28f }) Turned(b, V(x, 0f, z), 0.64f, 0.034f);
				b.Use(Swatch.Cream);
				b.Box(-0.245f, 0.738f, -0.245f, 0.245f, 0.744f, 0.245f);
				b.Use(Swatch.Leather);
				for (int i = 0; i < 64; i++)
				{
					int c = i % 8, r = i / 8;
					if (((c + r) & 1) == 0 || !b.Fine) continue;
					float x = -0.24f + 0.06f * c, z = -0.24f + 0.06f * r;
					b.Quad(V(x, 0.7448f, z), V(x, 0.7448f, z + 0.06f), V(x + 0.06f, 0.7448f, z + 0.06f), V(x + 0.06f, 0.7448f, z));
				}
				// A game somebody left half played.
				int[] squares = { 0, 3, 4, 7, 9, 13, 18, 27, 36, 42, 45, 50, 54, 58, 60, 63 };
				for (int i = 0; i < squares.Length; i += b.Fine ? 1 : 2)
				{
					bool king = squares[i] % 8 == 3 || squares[i] % 8 == 4;
					b.Use(squares[i] < 32 ? Swatch.FlowerWhite : Swatch.Soot);
					b.Lathe(V(-0.21f + 0.06f * (squares[i] % 8), 0.7445f, -0.21f + 0.06f * (squares[i] / 8)), new[] { P(0.02f, 0f), P(0.019f, 0.01f), P(0.009f, 0.02f), P(0.009f, king ? 0.055f : 0.03f), P(0.015f, king ? 0.065f : 0.038f), P(0f, king ? 0.085f : 0.052f) }, 6);
				}
			});
			Indoor(list, FurniturePart.NightStand, Facing.Any, "Night Stand", 0.44f, 0.62f, 0f, 0.38f, b =>
			{
				Wood(b, -0.2f, 0.22f, 0.02f, 0.2f, 0.58f, 0.35f, 1);
				Legs(b, -0.2f, 0.02f, 0.2f, 0.36f, 0.24f, 0.045f);
				Wood(b, -0.23f, 0.58f, 0f, 0.23f, 0.615f, 0.39f, 0);
				Panel(b, -0.19f, 0.43f, 0.19f, 0.57f, 0.365f, 0.025f);
				Panel(b, -0.19f, 0.235f, 0.19f, 0.42f, 0.365f, 0.03f);
				b.Use(Swatch.Brass);
				b.Ball(V(0f, 0.5f, 0.375f), V(0.016f, 0.016f, 0.014f), 7);
				b.Ball(V(0.13f, 0.33f, 0.375f), V(0.013f, 0.013f, 0.012f), 7);
				Candle(b, V(-0.1f, 0.615f, 0.14f));
				if (b.Fine) Book(b, V(0.08f, 0.615f, 0.2f), 18f, 0.13f, 0.18f, 0.03f);
			});

			Indoor(list, FurniturePart.MapTable, Facing.Timber, "Map Table", 1.8f, 0.84f, -0.5f, 0.5f, b =>
			{
				WideTable(b, 0.84f);
				Chart(b, V(0f, 0.842f, 0f), 1.4f, 0.8f, false);
				b.Use(Surface.Rock);
				foreach (Vector3 at in new[] { V(-0.66f, 0.86f, -0.36f), V(0.67f, 0.86f, -0.35f), V(-0.65f, 0.86f, 0.35f) }) b.Boulder(at, V(0.045f, 0.03f, 0.04f), 0.35f, 3);
				Dividers(b, V(0.2f, 0.845f, 0.1f), 30f);
				// Troops: small blocks of red and blue facing each other over a river.
				for (int i = 0; i < 7; i++)
				{
					b.Use(i < 4 ? Swatch.Red : Swatch.Blue);
					b.Box(-0.3f + 0.12f * i, 0.845f, i < 4 ? 0.12f : -0.18f, -0.25f + 0.12f * i, 0.87f, i < 4 ? 0.16f : -0.14f, 0.004f);
				}
				Ink(b, V(0.76f, 0.84f, 0.2f));
				Candle(b, V(0.76f, 0.84f, 0.36f), 0.16f);
			});
			Indoor(list, FurniturePart.MapTable, Facing.Coral, "Sea Chart Table", 1.8f, 0.84f, -0.5f, 0.5f, b =>
			{
				WideTable(b, 0.84f);
				Chart(b, V(-0.1f, 0.842f, 0f), 1.25f, 0.8f, true);
				b.Use(Swatch.Brass);
				b.Push(V(0.66f, 0.845f, -0.2f));
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.11f, 0f), P(0.115f, 0.008f), P(0.1f, 0.012f), P(0f, 0.012f) }, 14);
				Ring(b, V(0f, 0.016f, 0f), 0.09f, 0.005f);
				b.Beam(V(-0.085f, 0.018f, -0.03f), V(0.085f, 0.018f, 0.03f), 0.014f, 0.006f, up, 0f);
				b.Pop();
				Dividers(b, V(-0.1f, 0.845f, 0.12f), -20f);
				for (int i = 0; i < 3; i++) Book(b, V(0.68f, 0.84f + 0.045f * i, 0.24f), 80f + b.Random.Between(-12f, 12f), 0.18f, 0.25f, 0.045f);
				Candle(b, V(-0.78f, 0.84f, -0.36f), 0.16f);
			});
			Indoor(list, FurniturePart.StarDesk, Facing.Timber, "Star Chart Table", 1.8f, 0.84f, -0.5f, 0.5f, b =>
			{
				WideTable(b, 0.84f);
				StarChart(b, V(-0.16f, 0.843f, 0f), 0.42f);
				Scroll(b, V(0.52f, 0.84f, 0.3f), 20f, 0.34f);
				Scroll(b, V(0.6f, 0.84f, 0.2f), 5f, 0.3f);
				Astrolabe(b, V(0.52f, 0.84f, -0.18f));
				Candle(b, V(-0.76f, 0.84f, 0.32f), 0.17f);
				Candle(b, V(0.8f, 0.84f, -0.36f), 0.12f);
				for (int i = 0; i < 2; i++) Book(b, V(-0.76f, 0.84f + 0.05f * i, -0.24f), 90f + 14f * i, 0.18f, 0.25f, 0.05f);
			});
			Indoor(list, FurniturePart.StarDesk, Facing.Board, "Star Desk", 1.3f, 1.05f, -0.4f, 0.4f, b =>
			{
				foreach (float x in new[] { -0.6f, 0.6f }) foreach (float z in new[] { -0.32f, 0.32f }) Turned(b, V(x, 0f, z), 0.86f, 0.04f);
				Wood(b, -0.64f, 0.1f, -0.03f, 0.64f, 0.15f, 0.03f, 0);
				b.Use(Surface.Furniture);
				b.Hexa(new[] { V(-0.66f, 0.84f, -0.4f), V(0.66f, 0.84f, -0.4f), V(-0.66f, 1.13f, -0.4f), V(0.66f, 1.13f, -0.4f), V(-0.66f, 0.84f, 0.4f), V(0.66f, 0.84f, 0.4f), V(-0.66f, 0.89f, 0.4f), V(0.66f, 0.89f, 0.4f) }, 0.015f, 0);
				Wood(b, -0.66f, 0.88f, 0.38f, 0.66f, 0.925f, 0.42f, 0);
				b.Push(V(-0.18f, 1.016f, 0f), new Vector3(16.7f, 0f, 0f));
				StarChart(b, V(0f, 0.003f, 0f), 0.36f);
				Dividers(b, V(0.46f, 0.004f, 0.12f), 15f);
				Paper(b, V(0.46f, 0.004f, -0.12f), 6f, 0.24f, 0.3f);
				b.Pop();
			});
		}

		private static void WideTable(PieceBuilder b, float top)
		{
			Wood(b, -0.9f, top - 0.05f, -0.52f, 0.9f, top, 0.52f, 0, 0.015f);
			Wood(b, -0.82f, top - 0.17f, -0.44f, 0.82f, top - 0.04f, 0.44f, 0);
			foreach (float x in new[] { -0.75f, 0.75f }) foreach (float z in new[] { -0.37f, 0.37f }) Turned(b, V(x, 0f, z), top - 0.06f, 0.055f);
			foreach (float x in new[] { -0.75f, 0.75f }) Wood(b, x - 0.035f, 0.1f, -0.37f, x + 0.035f, 0.16f, 0.37f, 2);
			Wood(b, -0.75f, 0.105f, -0.035f, 0.75f, 0.155f, 0.035f, 0);
		}

		/// <summary>A parchment map drawn in ink: coasts and roads, or a sea with its courses.</summary>
		private static void Chart(PieceBuilder b, Vector3 at, float wide, float deep, bool sea)
		{
			b.Push(at);
			b.Use(sea ? Swatch.Cream : Swatch.Paper);
			b.Box(-wide * 0.5f, 0f, -deep * 0.5f, wide * 0.5f, 0.003f, deep * 0.5f);
			b.Round(V(-wide * 0.5f, 0.012f, -deep * 0.5f), V(-wide * 0.5f, 0.012f, deep * 0.5f), 0.014f, 0.014f, 6);
			if (!b.Fine)
			{
				b.Pop();
				return;
			}
			void Line(Swatch ink, float width, params Vector2[] through)
			{
				b.Use(ink);
				for (int i = 0; i + 1 < through.Length; i++)
				{
					Vector3 p = V(through[i].x * wide, 0.004f, through[i].y * deep), q = V(through[i + 1].x * wide, 0.004f, through[i + 1].y * deep), side = Vector3.Cross(up, StructureMath.Unit(q - p)) * (width * 0.5f);
					b.Quad(p - side, q - side, q + side, p + side);
				}
			}
			void Land(Swatch of, float x, float z, float r)
			{
				b.Use(of);
				Vector3 c = V(x * wide, 0.0036f, z * deep);
				int n = 11;
				for (int i = 0; i < n; i++)
				{
					float r0 = r * (0.75f + 0.5f * Noise(Round(i * 360f / n, 2.3f, x * 9f), 3)), r1 = r * (0.75f + 0.5f * Noise(Round((i + 1) % n * 360f / n, 2.3f, x * 9f), 3));
					b.Triangle(c, c + Round(i * 360f / n, r0), c + Round((i + 1) * 360f / n, r1));
				}
			}
			if (sea)
			{
				Land(Swatch.Bread, -0.3f, 0.22f, 0.14f);
				Land(Swatch.Bread, 0.28f, -0.2f, 0.18f);
				Land(Swatch.Bread, 0.05f, 0.33f, 0.07f);
				Line(Swatch.Red, 0.006f, P(-0.25f, 0.1f), P(-0.05f, 0f), P(0.08f, 0.05f), P(0.2f, -0.08f));
				for (int i = 0; i < 8; i++) { StructureMath.SinCos(i * 45f, out float s, out float c); Line(Swatch.Blue, 0.003f, P(-0.22f, -0.22f), P(-0.22f + s * 0.17f * deep / wide, -0.22f + c * 0.17f)); }
			}
			else
			{
				Land(Swatch.Leaf, -0.28f, -0.2f, 0.13f);
				Land(Swatch.Moss, 0.3f, 0.18f, 0.16f);
				Line(Swatch.Blue, 0.016f, P(-0.48f, 0.05f), P(-0.25f, 0.02f), P(-0.08f, -0.06f), P(0.14f, 0f), P(0.3f, -0.12f), P(0.48f, -0.1f));
				Line(Swatch.Leather, 0.006f, P(-0.4f, 0.4f), P(-0.15f, 0.18f), P(-0.05f, -0.12f), P(0.05f, -0.4f));
				Line(Swatch.Leather, 0.006f, P(-0.15f, 0.18f), P(0.15f, 0.25f), P(0.45f, 0.4f));
				b.Use(Swatch.Soot);
				for (int i = 0; i < 6; i++) b.Lathe(V((0.02f + 0.05f * i) * wide, 0.003f, (-0.3f + 0.03f * (i % 2)) * deep), new[] { P(0.02f, 0f), P(0f, 0.012f) }, 3);
				b.Use(Swatch.Red);
				foreach (Vector2 town in new[] { P(-0.15f, 0.18f), P(0.05f, -0.4f), P(0.45f, 0.4f) }) b.Box(town.x * wide - 0.012f, 0.003f, town.y * deep - 0.012f, town.x * wide + 0.012f, 0.007f, town.y * deep + 0.012f);
			}
			b.Pop();
		}

		private static void Dividers(PieceBuilder b, Vector3 at, float yaw)
		{
			b.Push(at, new Vector3(0f, yaw, 0f));
			b.Use(Swatch.Brass);
			b.Beam(V(0f, 0.006f, -0.07f), V(-0.035f, 0.005f, 0.07f), 0.008f, 0.006f, up, 0f);
			b.Beam(V(0f, 0.006f, -0.07f), V(0.035f, 0.005f, 0.07f), 0.008f, 0.006f, up, 0f);
			b.Round(V(0f, 0f, -0.07f), V(0f, 0.013f, -0.07f), 0.01f, 0.01f, 7);
			b.Pop();
		}

		/// <summary>A round chart of the sky: rings, stars, and lines that make beasts of them.</summary>
		private static void StarChart(PieceBuilder b, Vector3 at, float radius)
		{
			b.Push(at);
			b.Use(Swatch.Blue);
			b.Lathe(Vector3.zero, new[] { P(radius, 0f), P(radius, 0.003f), P(0f, 0.003f) }, 22);
			b.Use(Swatch.Gold);
			foreach (float r in new[] { 0.94f, 0.64f, 0.34f }) b.Lathe(V(0f, 0.0036f, 0f), new[] { P(radius * r, 0f), P(radius * r - 0.006f, 0.0002f) }, 22);
			if (b.Fine)
			{
				b.Use(Swatch.FlowerWhite);
				Vector3 last = Vector3.zero;
				for (int i = 0; i < 22; i++)
				{
					Vector3 star = Round(i * 137.5f, radius * 0.88f * (float)Math.Sqrt((i + 0.5f) / 22f), 0.004f);
					float size = b.Random.Between(0.006f, 0.012f);
					b.Quad(star + V(-size, 0f, 0f), star + V(0f, 0f, size), star + V(size, 0f, 0f), star + V(0f, 0f, -size));
					if (i % 5 != 0)
					{
						Vector3 side = Vector3.Cross(up, StructureMath.Unit(star - last)) * 0.0012f;
						if (StructureMath.Length(star - last) < radius * 0.8f) b.Quad(last - side, star - side, star + side, last + side);
					}
					last = star;
				}
			}
			b.Pop();
		}

		/// <summary>A brass astrolabe on its little stand.</summary>
		private static void Astrolabe(PieceBuilder b, Vector3 at)
		{
			b.Push(at);
			b.Use(Swatch.Brass);
			b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.06f, 0f), P(0.05f, 0.015f), P(0.012f, 0.03f), P(0.01f, 0.08f), P(0f, 0.08f) }, 10);
			Hoop(b, V(0f, 0.19f, 0f), 0.115f, 0.009f, 16);
			Hoop(b, V(0f, 0.17f, 0f), 0.065f, 0.006f, 12);
			b.Extrude(Disc(0f, 0.19f, 0.105f, b.Sides(16)), -0.004f, 0.004f);
			b.Beam(V(-0.075f, 0.13f, 0.01f), V(0.075f, 0.25f, 0.01f), 0.014f, 0.005f, front, 0f);
			b.Pop();
		}
	}
}
