using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What stands in studies, laboratories and observatories, and what music is made with.</summary>
	internal static partial class FurnitureParts
	{
		/// <summary>A flask with a round belly, what is in it shining a little.</summary>
		private static void Flask(PieceBuilder b, Vector3 at, float r, Swatch brew)
		{
			b.Use(brew);
			b.Lathe(at, new[] { P(0f, 0f), P(r * 0.6f, r * 0.05f), P(r, r * 0.8f), P(r * 0.75f, r * 1.5f) }, 10);
			b.Use(Swatch.Steel);
			b.Lathe(at + V(0f, r * 1.5f, 0f), new[] { P(r * 0.76f, 0f), P(r * 0.24f, r * 0.5f), P(r * 0.22f, r * 1.5f), P(r * 0.34f, r * 1.6f), P(0f, r * 1.55f) }, 9);
		}

		private static void AddLore(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.AlchemyBench, Facing.Any, "Alchemy Bench", 1.8f, 0.9f, 0.05f, 0.75f, b =>
			{
				Bench(b, 1.8f);
				var brews = new[] { Swatch.Green, Swatch.Purple, Swatch.Blue, Swatch.Red, Swatch.FlowerYellow, Swatch.FlowerPink };
				for (int i = 0; i < (b.Fine ? 6 : 3); i++) Flask(b, V(-0.76f + 0.15f * i, 0.85f, 0.18f + 0.05f * (i % 2)), 0.045f + 0.012f * (i * 7 % 3), brews[(i + b.Random.Range(6)) % 6]);
				// An alembic: the pot over its brazier, the beak running to the receiver.
				Vector3 pot = V(0.38f, 1.06f, 0.36f);
				b.Use(Swatch.Iron);
				for (int i = 0; i < 3; i++) b.Beam(V(0.38f, 0.85f, 0.36f) + Round(i * 120f, 0.12f), pot + Round(i * 120f, 0.08f, 0.02f), 0.013f, 0.013f, front, 0f);
				b.Lathe(V(0.38f, 0.86f, 0.36f), new[] { P(0f, 0f), P(0.07f, 0f), P(0.085f, 0.05f), P(0.075f, 0.05f), P(0f, 0.03f) }, 10);
				b.Use(Swatch.Ember);
				b.Lathe(V(0.38f, 0.895f, 0.36f), new[] { P(0.075f, 0f), P(0f, 0.02f) }, 8);
				BuiltinPieces.Flame(b, V(0.38f, 0.905f, 0.36f), 0.035f, 0.12f);
				b.Mark(MarkKind.Fire, V(0.38f, 1f, 0.36f), 0.4f);
				b.Use(Swatch.Brass);
				b.Lathe(pot, new[] { P(0f, 0f), P(0.08f, 0.01f), P(0.12f, 0.08f), P(0.09f, 0.17f), P(0.04f, 0.2f), P(0.06f, 0.25f), P(0.07f, 0.3f), P(0f, 0.37f) }, 13);
				b.Tube(new[] { pot + V(0.04f, 0.3f, 0f), pot + V(0.16f, 0.27f, 0.02f), pot + V(0.31f, 0.05f, 0.05f) }, 0.02f, 7, new[] { 1.3f, 0.9f, 0.5f });
				Flask(b, V(0.71f, 0.85f, 0.42f), 0.075f, brews[b.Random.Range(6)]);
				// The book, the mortar, a skull that is only for show.
				OpenBook(b, V(-0.25f, 0.85f, 0.5f), 184f);
				Bowl(b, V(0.08f, 0.85f, 0.55f), 0.075f, Swatch.Cream, Swatch.Moss);
				b.Use(Swatch.Cream);
				b.Round(V(0.08f, 0.9f, 0.55f), V(0.15f, 1f, 0.52f), 0.016f, 0.011f, 6);
				Skull(b, V(-0.7f, 0.93f, 0.52f), 20f, 0.8f);
				Candle(b, V(0.12f, 0.85f, 0.2f), 0.16f);
				if (b.Fine) b.Mark(MarkKind.Magic, V(-0.4f, 1.05f, 0.25f), 0.4f);
			});
			Indoor(list, FurniturePart.AlchemyBench, Facing.Stone, "Alchemy Furnace", 1.6f, 1.2f, 0f, 0.8f, b =>
			{
				// A brick athanor with a tower for the coal and three doors, glass in its sand bath.
				b.Use(Surface.Brick);
				b.Box(-0.8f, 0f, 0.02f, 0.8f, 0.82f, 0.72f, 0.012f, -1, Faces.Bottom);
				b.Lathe(V(-0.52f, 0.82f, 0.34f), new[] { P(0.26f, 0f), P(0.25f, 0.6f), P(0.27f, 0.62f), P(0.27f, 0.68f), P(0f, 0.86f) }, 12);
				b.Use(Surface.StoneTrim);
				b.Box(-0.84f, 0.8f, 0f, 0.84f, 0.86f, 0.76f, 0.012f);
				b.Use(Swatch.Ember);
				for (int i = 0; i < 3; i++) b.Extrude(new[] { P(-0.62f + 0.5f * i, 0.2f), P(-0.38f + 0.5f * i, 0.2f), P(-0.38f + 0.5f * i, 0.4f), P(-0.43f + 0.5f * i, 0.48f), P(-0.57f + 0.5f * i, 0.48f), P(-0.62f + 0.5f * i, 0.4f) }, 0.7f, 0.725f, 0f, -1, false);
				b.Use(Swatch.Iron);
				for (int i = 0; i < 3; i++) for (int k = 0; k < 4; k++) b.Beam(V(-0.59f + 0.5f * i + 0.06f * k, 0.19f, 0.74f), V(-0.59f + 0.5f * i + 0.06f * k, 0.47f, 0.74f), 0.012f, 0.012f, front, 0f);
				b.Lathe(V(0.32f, 0.86f, 0.36f), new[] { P(0f, 0f), P(0.24f, 0f), P(0.28f, 0.1f), P(0.26f, 0.1f), P(0.24f, 0.07f) }, 14);
				b.Use(Swatch.Straw);
				b.Lathe(V(0.32f, 0.93f, 0.36f), new[] { P(0.25f, 0f), P(0f, 0.015f) }, 12);
				Flask(b, V(0.25f, 0.92f, 0.3f), 0.1f, Swatch.Green);
				Flask(b, V(0.44f, 0.92f, 0.42f), 0.075f, Swatch.Purple);
				Tool(b, V(-0.05f, 0.86f, 0.6f), 15f, 2);
				b.Mark(MarkKind.Fire, V(0f, 0.4f, 0.95f), 0.9f);
			});

			Indoor(list, FurniturePart.Cauldron, Facing.Any, "Cauldron", 0.9f, 0.9f, -0.45f, 0.45f, b =>
			{
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0.3f, 0f), new[] { P(0f, 0f), P(0.22f, 0.04f), P(0.4f, 0.22f), P(0.42f, 0.36f), P(0.36f, 0.52f), P(0.41f, 0.57f), P(0.39f, 0.6f), P(0.33f, 0.53f), P(0.35f, 0.4f) }, 20, 0f, 360f, 50f);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.3f, 0.45f), Round(i * 120f, 0.4f, 0.24f), Round(i * 120f, 0.38f, -0.01f) }, 0.04f, 6, new[] { 1.2f, 0.8f, 1f });
				for (int k = -1; k <= 1; k += 2) { b.Push(V(k * 0.42f, 0.68f, 0f), new Vector3(0f, 90f, 0f)); Hoop(b, Vector3.zero, 0.07f, 0.014f, 10); b.Pop(); }
				b.Use(b.Random.Pick(Swatch.Green, Swatch.Purple, Swatch.Moss));
				b.Lathe(V(0f, 0.78f, 0f), new[] { P(0.35f, 0f), P(0f, 0.015f) }, 16);
				if (b.Fine) for (int i = 0; i < 9; i++) { float r = b.Random.Between(0.02f, 0.05f); b.Ball(Round(i * 137.5f, 0.09f * (float)Math.Sqrt(i), 0.785f), V(r, r * 0.7f, r), 7); }
				b.Use(Surface.Furniture);
				b.Round(V(0.08f, 0.7f, 0.05f), V(0.42f, 1.25f, 0.12f), 0.016f, 0.018f, 6);
				Embers(b, 0.3f);
				b.Mark(MarkKind.Fire, V(0f, 0.2f, 0f), 0.9f);
				b.Mark(MarkKind.Smoke, V(0f, 0.95f, 0f), 0.4f);
			});
			Indoor(list, FurniturePart.Cauldron, Facing.Metal, "Stew Pot", 1.1f, 1.4f, -0.5f, 0.5f, b =>
			{
				// Hung from three poles over a fire.
				b.Use(Surface.Timber);
				for (int i = 0; i < 3; i++) b.Round(Round(i * 120f + 30f, 0.6f, -0.02f), Round(i * 120f + 210f, 0.06f, 1.55f), 0.028f, 0.022f, 6);
				b.Use(Swatch.Rope);
				b.Lathe(V(0f, 1.38f, 0f), new[] { P(0.045f, 0f), P(0.065f, 0.02f), P(0.06f, 0.09f), P(0.04f, 0.1f) }, 9);
				b.Use(Swatch.Iron);
				if (b.Fine) b.Chain(V(0f, 1.4f, 0f), V(0f, 0.92f, 0f), 0f, 0.07f);
				else b.Beam(V(0f, 1.4f, 0f), V(0f, 0.92f, 0f), 0.012f, 0.012f, front, 0f);
				b.Push(V(0f, 0.72f, 0f), new Vector3(0f, 40f, 0f));
				b.Tube(Arc(Vector3.zero, 0.21f, -90f, 90f, 8), 0.009f, 5);
				b.Pop();
				b.Lathe(V(0f, 0.42f, 0f), new[] { P(0f, 0f), P(0.13f, 0.02f), P(0.23f, 0.13f), P(0.2f, 0.28f), P(0.23f, 0.31f), P(0.21f, 0.32f), P(0.18f, 0.28f) }, 15, 0f, 360f, 50f);
				b.Use(Swatch.Bread);
				b.Lathe(V(0f, 0.69f, 0f), new[] { P(0.2f, 0f), P(0f, 0.012f) }, 12);
				Embers(b, 0.32f);
				b.Mark(MarkKind.Fire, V(0f, 0.25f, 0f), 1f);
			});

			Indoor(list, FurniturePart.EnchantingTable, Facing.Stone, "Enchanting Table", 1.3f, 0.95f, -0.45f, 0.45f, b =>
			{
				b.Use(Surface.Carved);
				b.Worn(-0.42f, 0f, -0.3f, 0.42f, 0.12f, 0.3f, 0.01f, 0.02f, -1, Faces.Bottom);
				b.Hexa(new[] { V(-0.32f, 0.12f, -0.22f), V(0.32f, 0.12f, -0.22f), V(-0.24f, 0.5f, -0.15f), V(0.24f, 0.5f, -0.15f), V(-0.32f, 0.12f, 0.22f), V(0.32f, 0.12f, 0.22f), V(-0.24f, 0.5f, 0.15f), V(0.24f, 0.5f, 0.15f) }, 0.02f);
				b.Hexa(new[] { V(-0.24f, 0.5f, -0.15f), V(0.24f, 0.5f, -0.15f), V(-0.5f, 0.82f, -0.34f), V(0.5f, 0.82f, -0.34f), V(-0.24f, 0.5f, 0.15f), V(0.24f, 0.5f, 0.15f), V(-0.5f, 0.82f, 0.34f), V(0.5f, 0.82f, 0.34f) }, 0.02f);
				b.Use(Surface.Obsidian);
				b.Box(-0.65f, 0.82f, -0.45f, 0.65f, 0.92f, 0.45f, 0.025f);
				// The circle is let into the stone and shines.
				b.Use(Surface.Glow);
				foreach (float r in new[] { 0.4f, 0.27f }) b.Lathe(V(0f, 0.915f, 0f), new[] { P(r, 0f), P(r, 0.0085f), P(r - 0.018f, 0.0085f), P(r - 0.018f, 0f) }, 28);
				if (b.Fine)
				{
					for (int i = 0; i < 3; i++) b.Beam(Round(i * 120f, 0.385f, 0.921f), Round(i * 120f + 120f, 0.385f, 0.921f), 0.012f, 0.005f, up, 0f);
					for (int i = 0; i < 12; i++)
					{
						Vector3 at = Round(i * 30f + 15f, 0.335f, 0.921f);
						b.Beam(at + Round(i * 30f, 0.022f), at - Round(i * 30f, 0.022f), 0.008f, 0.005f, up, 0f);
						b.Beam(at, at + Round(i * 47f, 0.024f), 0.008f, 0.005f, up, 0f);
					}
				}
				b.Use(Surface.Crystal);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Lathe(V(k * 0.55f, 0.915f, -0.35f), new[] { P(0.05f, 0f), P(0.055f, 0.13f), P(0f, 0.24f) }, 6, 0f, 360f, 20f);
					b.Lathe(V(k * 0.49f, 0.915f, -0.38f), new[] { P(0.025f, 0f), P(0.028f, 0.07f), P(0f, 0.13f) }, 5, 0f, 360f, 20f);
				}
				b.Mark(MarkKind.Magic, V(0f, 1.15f, 0f), 1f);
			});
			Indoor(list, FurniturePart.EnchantingTable, Facing.Timber, "Rune Desk", 1.4f, 0.9f, -0.4f, 0.4f, b =>
			{
				Wood(b, -0.7f, 0.78f, -0.4f, 0.7f, 0.84f, 0.4f, 0, 0.015f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Furniture);
					b.Push(V(k * 0.55f, 0f, 0f), new Vector3(0f, 90f, 0f));
					b.Extrude(new[] { P(-0.34f, 0f), P(0.34f, 0f), P(0.3f, 0.12f), P(0.13f, 0.2f), P(0.13f, 0.6f), P(0.32f, 0.78f), P(-0.32f, 0.78f), P(-0.13f, 0.6f), P(-0.13f, 0.2f), P(-0.3f, 0.12f) }, -0.035f, 0.035f, 0.01f, 1);
					b.Pop();
				}
				b.Use(Surface.ClothTrim);
				b.Box(-0.3f, 0.838f, -0.41f, 0.3f, 0.848f, 0.41f);
				b.Box(-0.3f, 0.55f, 0.4f, 0.3f, 0.848f, 0.41f);
				OpenBook(b, V(0f, 0.848f, 0.08f), 180f, 0f, 1.35f);
				b.Use(Surface.Glow);
				for (int i = 0; i < (b.Fine ? 7 : 3); i++)
				{
					// Stones with a rune on each, in a half circle.
					Vector3 at = V(0f, 0.848f, 0.05f) + Round(-120f - 40f * i + 60f, 0.33f);
					at.x *= 1.5f;
					b.Beam(at + V(-0.012f, 0.032f, -0.014f), at + V(0.012f, 0.032f, 0.014f), 0.008f, 0.004f, up, 0f);
					b.Beam(at + V(0.014f, 0.032f, -0.012f), at + V(-0.004f, 0.032f, 0.002f), 0.008f, 0.004f, up, 0f);
				}
				b.Use(Surface.StoneTrim);
				for (int i = 0; i < (b.Fine ? 7 : 3); i++)
				{
					Vector3 at = V(0f, 0.848f, 0.05f) + Round(-120f - 40f * i + 60f, 0.33f);
					at.x *= 1.5f;
					b.Ball(at + V(0f, 0.012f, 0f), V(0.038f, 0.02f, 0.032f), 9);
				}
				Candle(b, V(-0.6f, 0.84f, -0.28f), 0.2f);
				Candle(b, V(0.6f, 0.84f, -0.28f), 0.14f);
				b.Mark(MarkKind.Magic, V(0f, 1.05f, 0f), 0.8f);
			});

			Indoor(list, FurniturePart.ChartPress, Facing.Timber, "Chart Press", 1.3f, 0.95f, 0f, 0.8f, b =>
			{
				b.Use(Surface.Furniture);
				b.Box(-0.62f, 0.08f, 0.01f, 0.62f, 0.9f, 0.76f, 0f, 0, Faces.None, true);
				Wood(b, -0.65f, 0f, 0f, 0.65f, 0.09f, 0.79f, 0);
				Wood(b, -0.66f, 0.89f, 0f, 0.66f, 0.94f, 0.81f, 0, 0.015f);
				for (int i = 0; i < 7; i++)
				{
					float y = 0.11f + 0.111f * i;
					bool open = i == 5;
					Wood(b, -0.59f, y, open ? 0.3f : 0.74f, 0.59f, y + 0.1f, open ? 0.98f : 0.78f, 0, 0.007f);
					b.Use(Swatch.Paper);
					if (open) b.Box(-0.52f, y + 0.085f, 0.8f, 0.5f, y + 0.104f, 0.95f);
					b.Use(Swatch.Brass);
					foreach (float x in new[] { -0.32f, 0.32f }) b.Box(x - 0.045f, y + 0.04f, (open ? 0.98f : 0.78f), x + 0.045f, y + 0.062f, (open ? 1f : 0.8f), 0.005f);
				}
				Chart(b, V(-0.18f, 0.941f, 0.42f), 0.75f, 0.55f, true);
				GlobeOn(b, V(0.42f, 0.94f, 0.25f), 0.14f);
			});
			Indoor(list, FurniturePart.Globe, Facing.Any, "Floor Globe", 0.8f, 1.25f, -0.4f, 0.4f, b =>
			{
				for (int i = 0; i < 4; i++) Turned(b, Round(i * 90f + 45f, 0.37f), 0.78f, 0.028f);
				b.Use(Surface.Furniture);
				b.RingSlab(0.46f, 0.36f, 0f, 360f, 0.78f, 0.82f, 28, 0.008f);
				for (int i = 0; i < 2; i++) b.Beam(Round(i * 90f + 45f, 0.37f, 0.18f), Round(i * 90f + 225f, 0.37f, 0.18f), 0.035f, 0.025f, up, 0.005f);
				b.Round(V(0f, 0.18f, 0f), V(0f, 0.46f, 0f), 0.025f, 0.02f, 7);
				Sphere(b, V(0f, 0.8f, 0f), 0.32f);
			});
			Indoor(list, FurniturePart.Globe, Facing.Marble, "Desk Globe", 0f, 0f, 0f, 0f, b => GlobeOn(b, Vector3.zero, 0.16f));

			void Drawer(PieceBuilder b, float x0, float x1, float y0, float y1, float z)
			{
				Wood(b, x0 + 0.01f, y0 + 0.008f, z - 0.02f, x1 - 0.01f, y1 - 0.008f, z + 0.012f, 0, 0.007f);
				b.Use(Swatch.Brass);
				b.Ball(V((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z + 0.024f), V(0.016f, 0.016f, 0.016f), 7);
			}
			Indoor(list, FurniturePart.Desk, Facing.Timber, "Writing Desk", 1.4f, 0.8f, 0f, 0.7f, b =>
			{
				// The sitter's side is +z: a knee hole between two stacks of drawers.
				foreach (float x in new[] { -0.7f, 0.32f })
				{
					Wood(b, x, 0f, 0.04f, x + 0.38f, 0.74f, 0.66f, 1);
					for (int i = 0; i < 3; i++) Drawer(b, x + 0.02f, x + 0.36f, 0.08f + 0.215f * i, 0.29f + 0.215f * i, 0.662f);
				}
				Wood(b, -0.33f, 0.2f, 0.04f, 0.33f, 0.74f, 0.07f, 0);
				Drawer(b, -0.31f, 0.31f, 0.63f, 0.74f, 0.64f);
				Wood(b, -0.74f, 0.74f, 0f, 0.74f, 0.79f, 0.71f, 0, 0.015f);
				b.Use(Swatch.BookGreen);
				b.Box(-0.4f, 0.788f, 0.28f, 0.4f, 0.7935f, 0.67f);
				Paper(b, V(-0.06f, 0.794f, 0.46f), 184f, 0.22f, 0.3f);
				Ink(b, V(0.25f, 0.79f, 0.32f));
				for (int i = 0; i < 3; i++) Book(b, V(-0.55f, 0.79f + 0.041f * i, 0.28f), 90f + b.Random.Between(-14f, 14f));
				Scroll(b, V(0.45f, 0.79f, 0.2f), 12f);
				Candle(b, V(0.58f, 0.79f, 0.36f), 0.14f);
			});
			Indoor(list, FurniturePart.Desk, Facing.Board, "Slant Desk", 1f, 1.3f, 0f, 0.6f, b =>
			{
				// A clerk's high desk, pigeonholes over the slope.
				Legs(b, -0.48f, 0.04f, 0.48f, 0.56f, 0.8f, 0.06f);
				Wood(b, -0.44f, 0.12f, 0.27f, 0.44f, 0.16f, 0.33f, 0);
				b.Use(Surface.Furniture);
				b.Hexa(new[] { V(-0.5f, 0.78f, 0.02f), V(0.5f, 0.78f, 0.02f), V(-0.5f, 1.02f, 0.02f), V(0.5f, 1.02f, 0.02f), V(-0.5f, 0.78f, 0.6f), V(0.5f, 0.78f, 0.6f), V(-0.5f, 0.86f, 0.6f), V(0.5f, 0.86f, 0.6f) }, 0.01f, 0);
				Wood(b, -0.5f, 1.02f, 0.01f, 0.5f, 1.36f, 0.03f, 0, 0f);
				foreach (float x in new[] { -0.5f, 0.47f }) Wood(b, x, 1.02f, 0.03f, x + 0.03f, 1.34f, 0.24f, 1, 0.004f);
				Wood(b, -0.52f, 1.34f, 0f, 0.52f, 1.365f, 0.26f, 0, 0.006f);
				for (int i = 0; i < 3; i++) Wood(b, -0.26f + 0.25f * i, 1.04f, 0.03f, -0.24f + 0.25f * i, 1.34f, 0.23f, 1, 0.003f);
				Wood(b, -0.47f, 1.18f, 0.03f, 0.47f, 1.195f, 0.23f, 0, 0.003f);
				if (b.Fine) for (int i = 0; i < 9; i++) Scroll(b, V(-0.37f + 0.25f * (i % 4) + 0.03f * (i / 4), (i % 3 == 0 ? 1.04f : 1.195f), 0.12f), 88f + b.Random.Between(-6f, 6f), 0.19f);
				b.Push(V(0f, 0.945f, 0.3f), new Vector3(15f, 0f, 0f));
				Paper(b, V(-0.1f, 0f, 0.02f), 180f, 0.24f, 0.3f);
				Paper(b, V(0.18f, 0f, 0.02f), 172f, 0.2f, 0.28f);
				b.Pop();
				Ink(b, V(0.4f, 1.36f, 0.12f));
				Candle(b, V(-0.38f, 1.36f, 0.12f), 0.12f);
			});

			Indoor(list, FurniturePart.Telescope, Facing.Any, "Telescope", 1.2f, 1.7f, -0.6f, 0.6f, b =>
			{
				b.Use(Surface.Furniture);
				for (int i = 0; i < 3; i++) b.Round(Round(i * 120f, 0.52f, -0.01f), Round(i * 120f, 0.05f, 1.2f), 0.022f, 0.03f, 7);
				Ring(b, V(0f, 0.55f, 0f), 0.29f, 0.012f, 12);
				b.Use(Swatch.Brass);
				b.Lathe(V(0f, 1.17f, 0f), new[] { P(0f, 0f), P(0.08f, 0f), P(0.085f, 0.05f), P(0.03f, 0.07f), P(0.03f, 0.16f), P(0f, 0.17f) }, 11);
				b.Push(V(0f, 1.38f, 0f), new Vector3(-32f, 0f, 0f));
				b.Round(V(0f, 0f, -0.55f), V(0f, 0f, -0.2f), 0.04f, 0.04f, 11);
				b.Round(V(0f, 0f, -0.2f), V(0f, 0f, 0.65f), 0.062f, 0.07f, 12);
				b.Round(V(0f, 0f, -0.63f), V(0f, 0f, -0.55f), 0.03f, 0.024f, 9);
				foreach (float z in new[] { -0.2f, 0.2f, 0.62f }) b.Round(V(0f, 0f, z), V(0f, 0f, z + 0.035f), 0.078f, 0.078f, 12);
				b.Use(Swatch.Leather);
				b.Round(V(0f, 0f, -0.1f), V(0f, 0f, 0.15f), 0.07f, 0.071f, 12, false);
				b.Use(Swatch.Water);
				b.Round(V(0f, 0f, 0.64f), V(0f, 0f, 0.659f), 0.062f, 0.062f, 11);
				b.Pop();
			});
			// The rings of the orrery lie round the pivot; the foot carries it 1.45 m up.
			Indoor(list, FurniturePart.Orrery, Facing.Any, "Orrery Foot", 0.9f, 1.2f, -0.45f, 0.45f, b =>
			{
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0f, 0f), new[] { P(0f, 0f), P(0.36f, 0f), P(0.38f, 0.05f), P(0.3f, 0.1f), P(0.09f, 0.18f), P(0.05f, 0.34f), P(0.075f, 0.6f), P(0.045f, 0.72f), P(0.035f, 1.2f), P(0.06f, 1.24f), P(0f, 1.28f) }, 14);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.2f, 0.12f), Round(i * 120f, 0.44f, 0.16f), Round(i * 120f, 0.5f, 0.02f) }, 0.035f, 6);
				b.Use(Swatch.Gold);
				b.Ball(V(0f, 1.45f, 0f), V(0.16f, 0.16f, 0.16f), 16);
				if (b.Fine) for (int i = 0; i < 10; i++) b.Tube(new[] { V(0f, 1.45f, 0f) + Round(i * 36f, 0.15f), V(0f, 1.45f, 0f) + Round(i * 36f + 8f, 0.2f), V(0f, 1.45f, 0f) + Round(i * 36f, 0.26f) }, 0.022f, 4, new[] { 1.3f, 0.8f, 0.1f });
				b.Mark(MarkKind.Magic, V(0f, 1.45f, 0f), 0.6f);
			});
			Indoor(list, FurniturePart.Orrery, Facing.Metal, "Orrery Rings", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(V(0f, -0.02f, 0f), new[] { P(0.62f, 0f), P(0.655f, 0f), P(0.655f, 0.02f), P(0.62f, 0.02f), P(0.62f, 0f) }, 36);
				b.Push(Vector3.zero, new Vector3(23f, 0f, 14f));
				b.Lathe(V(0f, -0.015f, 0f), new[] { P(0.42f, 0f), P(0.445f, 0f), P(0.445f, 0.016f), P(0.42f, 0.016f), P(0.42f, 0f) }, 30);
				b.Use(Swatch.Red);
				b.Ball(Round(200f, 0.43f), V(0.05f, 0.05f, 0.05f), 11);
				b.Pop();
				b.Use(Swatch.Iron);
				for (int i = 0; i < 3; i++) b.Beam(Round(i * 120f, 0.03f, -0.2f), Round(i * 120f, 0.64f, -0.02f), 0.016f, 0.016f, up, 0.003f);
				b.Lathe(V(0f, -0.24f, 0f), new[] { P(0.045f, 0f), P(0.06f, 0.02f), P(0.06f, 0.05f), P(0.045f, 0.06f), P(0.045f, 0f) }, 10);
				b.Use(Swatch.Blue);
				b.Ball(Round(60f, 0.64f), V(0.085f, 0.085f, 0.085f), 13);
				b.Use(Swatch.Cream);
				b.Ball(Round(60f, 0.64f) + V(0.08f, 0.09f, 0.03f), V(0.024f, 0.024f, 0.024f), 7);
				b.Use(Swatch.Straw);
				b.Ball(Round(290f, 0.64f), V(0.11f, 0.11f, 0.11f), 13);
				b.Use(Swatch.Brass);
				b.Push(Round(290f, 0.64f), new Vector3(20f, 0f, 10f));
				b.Lathe(V(0f, -0.004f, 0f), new[] { P(0.14f, 0f), P(0.19f, 0f), P(0.19f, 0.007f), P(0.14f, 0.007f), P(0.14f, 0f) }, 22);
				b.Pop();
			});
			Indoor(list, FurniturePart.Hourglass, Facing.Any, "Great Hourglass", 0.5f, 1f, -0.25f, 0.25f, b =>
			{
				b.Use(Surface.Furniture);
				foreach (float y in new[] { 0f, 0.94f }) b.Lathe(V(0f, y, 0f), new[] { P(0f, 0f), P(0.23f, 0f), P(0.25f, 0.02f), P(0.25f, 0.05f), P(0.22f, 0.07f), P(0f, 0.07f) }, 16);
				for (int i = 0; i < 4; i++) Turned(b, Round(i * 90f + 45f, 0.205f, 0.07f), 0.87f, 0.022f);
				// The glass is drawn as what is in it: sand below, a last cone above, and a rim of glass.
				b.Use(Surface.ClearIce);
				b.Lathe(V(0f, 0.07f, 0f), new[] { P(0.14f, 0f), P(0.165f, 0.1f), P(0.15f, 0.26f), P(0.03f, 0.42f), P(0.03f, 0.45f), P(0.15f, 0.61f), P(0.165f, 0.77f), P(0.14f, 0.87f) }, 14);
				b.Use(Swatch.Straw);
				b.Lathe(V(0f, 0.07f, 0f), new[] { P(0.145f, 0f), P(0.17f, 0.1f), P(0.168f, 0.17f), P(0.08f, 0.19f) }, 14);
				b.Lathe(V(0f, 0.07f, 0f), new[] { P(0.034f, 0.45f), P(0.115f, 0.555f), P(0.1f, 0.56f) }, 14);
				b.Use(Swatch.Gold);
				Ring(b, V(0f, 0.505f, 0f), 0.04f, 0.012f, 10);
			});
			Indoor(list, FurniturePart.BookPile, Facing.Any, "Pile Of Books", 0f, 0f, 0f, 0f, b =>
			{
				for (int i = 0; i < 6; i++) Book(b, V(-0.12f + b.Random.Between(-0.015f, 0.015f), 0.045f * i, 0f), b.Random.Between(-25f, 25f), 0.19f - 0.008f * i, 0.26f - 0.012f * i, 0.045f);
				for (int i = 0; i < 3; i++) Book(b, V(0.16f, 0.04f * i, 0.08f + b.Random.Between(-0.02f, 0.02f)), 70f + b.Random.Between(-20f, 20f));
				b.Push(V(0.13f, 0.13f, -0.16f), new Vector3(0f, 12f, 68f));
				Book(b, Vector3.zero, 0f);
				b.Pop();
			});
		}

		/// <summary>Embers and burnt logs on the ground under a pot.</summary>
		private static void Embers(PieceBuilder b, float r)
		{
			b.Use(Swatch.Soot);
			b.Lathe(Vector3.zero, new[] { P(r * 1.25f, 0f), P(r * 0.9f, 0.03f), P(0f, 0.05f) }, 10);
			b.Use(Swatch.Ember);
			for (int i = 0; i < (b.Fine ? 9 : 4); i++) b.Boulder(Round(i * 137.5f, r * 0.3f * (float)Math.Sqrt(i), 0.05f), V(0.05f, 0.04f, 0.05f), 0.4f, 2);
			b.Use(Surface.Log);
			for (int i = 0; i < 5; i++) b.Round(Round(i * 72f + 20f, r * 1.15f, 0.045f), Round(i * 72f + 20f, r * 0.25f, 0.11f), 0.035f, 0.028f, 6);
			for (int i = 0; i < 3; i++) BuiltinPieces.Flame(b, Round(i * 120f + 50f, r * 0.35f, 0.07f), 0.06f, 0.2f + 0.05f * i);
		}

		/// <summary>The world as far as it's known: seas, lands, ice at the poles, a brass meridian.</summary>
		private static void Sphere(PieceBuilder b, Vector3 at, float r)
		{
			b.Push(at, new Vector3(0f, 20f, 23f));
			b.Use(Swatch.Water);
			b.Ball(Vector3.zero, V(r, r, r), 20);
			var lands = new[] { V(0.1f, 0.5f, 0.85f), V(0.75f, 0.15f, 0.6f), V(-0.8f, 0.3f, 0.45f), V(0.6f, -0.45f, -0.65f), V(-0.3f, -0.3f, 0.9f), V(-0.6f, 0.5f, -0.6f), V(0.35f, 0.4f, -0.85f) };
			for (int i = 0; i < lands.Length; i++)
			{
				Vector3 to = StructureMath.Unit(lands[i]);
				b.Use(i % 3 == 0 ? Swatch.Straw : Swatch.Moss);
				b.Boulder(to * (r * 0.7f), V(r * (0.33f + 0.03f * (i % 3)), r * 0.34f, r * 0.34f), 0.12f, 4);
			}
			b.Use(Swatch.FlowerWhite);
			foreach (float k in new[] { 1f, -1f }) b.Ball(V(0f, k * r * 0.9f, 0f), V(r * 0.42f, r * 0.125f, r * 0.42f), 10);
			b.Use(Swatch.Brass);
			Hoop(b, Vector3.zero, r * 1.09f, r * 0.028f, 26);
			foreach (float k in new[] { 1f, -1f }) b.Ball(V(0f, k * r * 1.08f, 0f), V(r * 0.07f, r * 0.08f, r * 0.07f), 7);
			b.Pop();
		}

		private static void GlobeOn(PieceBuilder b, Vector3 foot, float r)
		{
			b.Use(Surface.Furniture);
			b.Lathe(foot, new[] { P(0f, 0f), P(r * 0.7f, 0f), P(r * 0.72f, r * 0.12f), P(r * 0.2f, r * 0.24f), P(r * 0.12f, r * 0.5f), P(0f, r * 0.5f) }, 12);
			Sphere(b, foot + V(0f, r * 1.52f, 0f), r);
		}

		private static void AddMusic(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.Harp, Facing.Any, "Harp", 0.4f, 1.6f, -0.45f, 0.45f, b =>
			{
				b.Use(Surface.Furniture);
				b.Box(-0.17f, 0f, -0.38f, 0.17f, 0.09f, 0.36f, 0.02f, 2, Faces.Bottom, true);
				// Sound box, neck, pillar.
				b.Hexa(new[] { V(-0.15f, 0.08f, -0.36f), V(0.15f, 0.08f, -0.36f), V(-0.07f, 1.32f, -0.52f), V(0.07f, 1.32f, -0.52f), V(-0.13f, 0.08f, -0.14f), V(0.13f, 0.08f, -0.14f), V(-0.05f, 1.32f, -0.42f), V(0.05f, 1.32f, -0.42f) }, 0.02f, 1);
				b.Tube(Smooth(new[] { V(0f, 1.28f, -0.47f), V(0f, 1.46f, -0.32f), V(0f, 1.36f, -0.05f), V(0f, 1.45f, 0.18f), V(0f, 1.63f, 0.33f) }, 4), 0.045f, 7);
				b.Tube(new[] { V(0f, 0.08f, 0.26f), V(0f, 0.7f, 0.37f), V(0f, 1.3f, 0.38f), V(0f, 1.63f, 0.33f) }, 0.036f, 8, new[] { 1.4f, 1f, 1f, 1.2f });
				b.Use(Swatch.Gold);
				b.Ball(V(0f, 1.68f, 0.33f), V(0.055f, 0.07f, 0.06f), 9);
				Ring(b, V(0f, 0.16f, 0.275f), 0.052f, 0.012f, 9);
				b.Use(Swatch.Linen);
				int strings = b.Fine ? 18 : 7;
				for (int i = 0; i < strings; i++)
				{
					float t = (i + 0.6f) / strings, neck = 1.41f + 0.06f * (float)Math.Sin(t * 7f) + 0.13f * t * t;
					b.Beam(V(0f, 0.95f - 0.78f * t, -0.38f + 0.22f * t), V(0f, neck, -0.36f + 0.66f * t), 0.004f, 0.004f, front, 0f);
				}
			});
			Indoor(list, FurniturePart.Lute, Facing.Any, "Lute On A Stool", 0.45f, 0.9f, -0.2f, 0.25f, b =>
			{
				for (int i = 0; i < 3; i++) { b.Use(Surface.Furniture); b.Round(Round(i * 120f, 0.2f), Round(i * 120f, 0.11f, 0.42f), 0.018f, 0.022f, 6); }
				b.Lathe(V(0f, 0.41f, 0f), new[] { P(0f, 0f), P(0.18f, 0f), P(0.19f, 0.02f), P(0.18f, 0.045f), P(0f, 0.045f) }, 14);
				b.Push(V(0f, 0.66f, -0.02f), new Vector3(-16f, 0f, 9f));
				b.Use(Surface.Furniture);
				b.Loft(LuteRings(b), true, true, 50f);
				b.Use(Swatch.Straw);
				var face = new List<Vector2>();
				for (int i = 0; i < 16; i++) { StructureMath.SinCos(-360f * i / 16f, out float s, out float c); face.Add(P(s * 0.155f * (c > 0f ? 1f - 0.62f * c * c : 1f), c * (c > 0f ? 0.29f : 0.19f))); }
				b.Extrude(face, -0.004f, 0.008f, 0f, 1, false);
				b.Use(Swatch.Soot);
				b.Extrude(Disc(0f, 0.04f, 0.04f, 10), 0f, 0.0095f, 0f, -1, false);
				b.Box(-0.02f, 0.25f, 0f, 0.02f, 0.55f, 0.012f, 0.003f);
				b.Box(-0.05f, -0.11f, 0.004f, 0.05f, -0.095f, 0.016f, 0.003f);
				b.Use(Surface.Furniture);
				b.Beam(V(0f, 0.54f, 0f), V(0f, 0.63f, -0.1f), 0.045f, 0.018f, up, 0.004f);
				if (b.Fine)
				{
					for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 3; i++) b.Round(V(k * 0.02f, 0.56f + 0.025f * i, -0.025f - 0.027f * i), V(k * 0.055f, 0.56f + 0.025f * i, -0.025f - 0.027f * i), 0.005f, 0.008f, 5);
					b.Use(Swatch.Linen);
					for (int i = 0; i < 6; i++) b.Beam(V(-0.03f + 0.012f * i, -0.1f, 0.018f), V(-0.015f + 0.006f * i, 0.55f, 0.015f), 0.002f, 0.002f, front, 0f);
				}
				b.Pop();
			});
			Indoor(list, FurniturePart.Drum, Facing.Any, "Drums", 0.9f, 0.8f, -0.4f, 0.4f, b =>
			{
				void Skin(Vector3 at, float r, float tall, Swatch of)
				{
					b.Use(of);
					b.Lathe(at, new[] { P(0f, 0f), P(r * 0.86f, 0f), P(r, tall * 0.55f), P(r * 0.95f, tall) }, 15);
					b.Use(Surface.Hide);
					b.Lathe(at + V(0f, tall - 0.045f, 0f), new[] { P(r * 0.98f, 0f), P(r, 0.04f), P(r * 0.93f, 0.055f), P(0f, 0.05f) }, 15);
					b.Use(Swatch.Rope);
					int laces = b.Fine ? 10 : 5;
					for (int i = 0; i < laces; i++) for (int k = -1; k <= 1; k += 2) b.Beam(at + Round(i * 360f / laces, r * 1.01f, tall - 0.03f), at + Round((i + 0.5f * k) * 360f / laces, r * 0.93f, tall * 0.08f), 0.007f, 0.007f, Round(i * 360f / laces, 1f), 0f);
				}
				Skin(V(-0.14f, 0f, 0f), 0.29f, 0.74f, Swatch.Red);
				Skin(V(0.33f, 0f, 0.14f), 0.17f, 0.42f, Swatch.Blue);
				b.Use(Surface.Furniture);
				foreach (float x in new[] { -0.2f, -0.1f }) { b.Round(V(x, 0.765f, -0.1f), V(x + 0.05f, 0.765f, 0.2f), 0.01f, 0.01f, 5); b.Ball(V(x + 0.05f, 0.77f, 0.21f), V(0.022f, 0.022f, 0.028f), 7); }
			});
			Indoor(list, FurniturePart.Organ, Facing.Any, "Organ", 2f, 3f, 0f, 0.9f, b =>
			{
				b.Use(Surface.Furniture);
				b.Box(-1f, 0f, 0.02f, 1f, 1.15f, 0.55f, 0.01f, 1, Faces.Bottom, true);
				foreach (float x in new[] { -0.98f, 0.5f }) { Panel(b, x, 0.1f, x + 0.48f, 1.05f, 0.575f, 0.07f); }
				Wood(b, -1.05f, 1.13f, 0f, 1.05f, 1.2f, 0.6f, 0, 0.018f);
				// Keys and stops at the height of the hands, pedals under them.
				Wood(b, -0.5f, 0.68f, 0.5f, 0.5f, 0.75f, 0.86f, 0);
				foreach (float x in new[] { -0.5f, 0.46f }) Wood(b, x, 0f, 0.78f, x + 0.04f, 0.68f, 0.84f, 1);
				b.Use(Swatch.Cream);
				b.Box(-0.44f, 0.75f, 0.62f, 0.44f, 0.775f, 0.84f);
				b.Use(Swatch.Soot);
				if (b.Fine) for (int i = 0; i < 24; i++) { if (i % 7 != 2 && i % 7 != 6) b.Box(-0.42f + 0.036f * i, 0.775f, 0.62f, -0.4f + 0.036f * i, 0.79f, 0.75f); b.Box(-0.4405f + 0.0366f * i, 0.774f, 0.62f, -0.4385f + 0.0366f * i, 0.7755f, 0.841f); }
				b.Use(Swatch.Brass);
				for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 6; i++) b.Round(V(k * (0.3f + 0.07f * (i % 3)), 0.86f + 0.09f * (i / 3), 0.54f), V(k * (0.3f + 0.07f * (i % 3)), 0.86f + 0.09f * (i / 3), 0.6f), 0.013f, 0.018f, 7);
				for (int i = 0; i < 7; i++) Wood(b, -0.36f + 0.105f * i, 0.04f, 0.56f, -0.31f + 0.105f * i, 0.07f, 0.95f, 2, 0.004f);
				// Pipes: a tower in the middle and one at each side, their feet in the chest.
				int pipes = b.Fine ? 19 : 9;
				for (int i = 0; i < pipes; i++)
				{
					float t = (i / (pipes - 1f) - 0.5f) * 2f, away = Math.Abs(t), tall = 0.75f + 0.95f * Math.Max(1f - away * 2.6f, (away - 0.42f) * 1.25f), r = b.Fine ? 0.043f : 0.085f;
					float x = t * 0.9f, z = 0.32f + 0.09f * (float)Math.Cos(t * Math.PI * 3.0);
					b.Use(Swatch.Steel);
					b.Lathe(V(x, 1.19f, z), new[] { P(r * 0.3f, 0f), P(r, 0.16f), P(r, 0.16f + tall), P(r * 0.85f, 0.16f + tall), P(0f, 0.1f + tall) }, 9);
					b.Use(Swatch.Soot);
					if (b.Fine) b.Extrude(new[] { P(x - r * 0.5f, 1.37f), P(x + r * 0.5f, 1.37f), P(x, 1.45f) }, z + r * 0.6f, z + r * 1.02f, 0f, -1, false);
				}
				for (int k = -1; k <= 1; k += 2) Wood(b, k * 1f - 0.045f, 1.2f, 0.06f, k * 1f + 0.045f, 2.75f, 0.5f, 1);
				Wood(b, -1.06f, 2.72f, 0.02f, -0.6f, 2.8f, 0.54f, 0);
				Wood(b, 0.6f, 2.72f, 0.02f, 1.06f, 2.8f, 0.54f, 0);
				b.Use(Swatch.Gold);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 1f, 2.87f, 0.28f), V(0.07f, 0.08f, 0.07f), 9);
			});
			Indoor(list, FurniturePart.Gong, Facing.Any, "Gong", 1.4f, 1.6f, -0.25f, 0.25f, b =>
			{
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.62f - 0.04f, 0.05f, -0.04f, k * 0.62f + 0.04f, 1.55f, 0.04f, 0.012f, 1, Faces.None, true);
					b.Box(k * 0.62f - 0.05f, 0f, -0.26f, k * 0.62f + 0.05f, 0.08f, 0.26f, 0.015f, 2, Faces.Bottom, true);
				}
				b.Extrude(new[] { P(-0.85f, 1.62f), P(-0.7f, 1.5f), P(0.7f, 1.5f), P(0.85f, 1.62f), P(0.8f, 1.66f), P(0.66f, 1.59f), P(-0.66f, 1.59f), P(-0.8f, 1.66f) }, -0.05f, 0.05f, 0.012f, 0);
				Wood(b, -0.6f, 0.2f, -0.025f, 0.6f, 0.27f, 0.025f, 0);
				b.Use(Swatch.Rope);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.2f, 1.51f, 0f), V(k * 0.17f, 1.28f, 0f), 0.012f, 0.012f, front, 0f);
				b.Push(V(0f, 0.92f, 0f), new Vector3(90f, 0f, 0f));
				b.Use(Swatch.Gold);
				b.Lathe(V(0f, -0.03f, 0f), new[] { P(0f, 0f), P(0.38f, 0f), P(0.43f, 0.01f), P(0.43f, 0.05f), P(0.39f, 0.06f), P(0.14f, 0.055f), P(0.1f, 0.085f), P(0f, 0.095f) }, 28);
				b.Pop();
				b.Use(Surface.Furniture);
				b.Round(V(0.5f, 0.24f, 0.05f), V(0.36f, 0.62f, 0.09f), 0.013f, 0.013f, 6);
				b.Use(Swatch.Red);
				b.Ball(V(0.35f, 0.66f, 0.09f), V(0.055f, 0.06f, 0.055f), 9);
			});
		}

		/// <summary>The ribbed belly of a lute, its neck up +y and its face at z = 0.</summary>
		private static List<Vector3[]> LuteRings(PieceBuilder b)
		{
			var rings = new List<Vector3[]>();
			var half = new[] { P(-0.19f, 0.02f), P(-0.16f, 0.09f), P(-0.06f, 0.148f), P(0.05f, 0.14f), P(0.17f, 0.085f), P(0.27f, 0.03f), P(0.55f, 0.02f) };
			foreach (Vector2 h in half)
			{
				var ring = new Vector3[7];
				for (int i = 0; i < 7; i++)
				{
					StructureMath.SinCos(90f + 180f * i / 6f, out float s, out float c);
					ring[i] = V(s * h.y, h.x, c * h.y * 0.95f);
				}
				rings.Add(ring);
			}
			return rings;
		}
	}
}
