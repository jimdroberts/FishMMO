using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Counters, and the bench of every trade with its work lying on it.</summary>
	internal static partial class FurnitureParts
	{
		/// <summary>A heavy bench on splayed legs, its top at 0.85 m, its middle at z = 0.4.</summary>
		private static void Bench(PieceBuilder b, float wide = 1.6f, float deep = 0.7f, float high = 0.85f)
		{
			float h = wide * 0.5f;
			b.Use(Surface.Timber);
			b.Box(-h, high - 0.08f, 0.05f, h, high, 0.05f + deep, 0.012f, 0, Faces.None, true);
			for (int k = -1; k <= 1; k += 2)
			{
				foreach (float z in new[] { 0.12f, deep - 0.09f }) b.Box(k * (h - 0.17f) - 0.045f, 0f, z, k * (h - 0.17f) + 0.045f, high - 0.08f, z + 0.09f, 0.01f, 1, Faces.Bottom, true);
				b.Box(k * (h - 0.17f) - 0.03f, 0.18f, 0.2f, k * (h - 0.17f) + 0.03f, 0.26f, deep - 0.08f, 0.008f, 2, Faces.None, true);
			}
			b.Box(-h + 0.12f, 0.26f, deep * 0.5f - 0.1f, h - 0.12f, 0.29f, deep * 0.5f + 0.2f, 0.006f, 0, Faces.None, true);
		}

		/// <summary>Curls of wood under a bench.</summary>
		private static void Shavings(PieceBuilder b, float x0, float z0, float x1, float z1, int count)
		{
			if (!b.Fine) return;
			b.Use(Swatch.Straw);
			for (int i = 0; i < count; i++)
			{
				Vector3 at = V(b.Random.Between(x0, x1), 0.006f, b.Random.Between(z0, z1)), along = Round(b.Random.Between(0f, 360f), b.Random.Between(0.025f, 0.05f));
				b.Beam(at - along, at + V(0f, 0.014f, 0f), 0.022f, 0.004f, up, 0f);
				b.Beam(at + V(0f, 0.014f, 0f), at + along, 0.022f, 0.004f, up, 0f);
			}
		}

		private static void AddTrades(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.BarCounter, Facing.Timber, "Bar Counter", 2f, 1.1f, -0.3f, 0.3f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.99f, 0f, -0.2f, 0.99f, 1.03f, 0.2f, 0f, 1, Faces.Bottom, true);
				for (int i = 0; i < 3; i++) Panel(b, -0.97f + 0.647f * i, 0.12f, -0.34f + 0.647f * i, 0.98f, 0.225f, 0.07f);
				Wood(b, -1f, 0f, 0.19f, 1f, 0.12f, 0.24f, 0);
				Wood(b, -1f, 1.02f, -0.3f, 1f, 1.08f, 0.32f, 0, 0.018f);
				b.Use(Swatch.Brass);
				b.Round(V(-1f, 0.17f, 0.36f), V(1f, 0.17f, 0.36f), 0.018f, 0.018f, 7);
				foreach (float x in new[] { -0.65f, 0.65f }) b.Beam(V(x, 0.17f, 0.2f), V(x, 0.17f, 0.36f), 0.02f, 0.02f, up, 0f);
			});
			Indoor(list, FurniturePart.BarCounter, Facing.Log, "Plank Bar", 2f, 1.1f, -0.3f, 0.3f, b =>
			{
				// Two casks with a slab across.
				Cask(b, V(-0.62f, 0f, 0f), 0.98f, 0.3f);
				Cask(b, V(0.62f, 0f, 0f), 0.98f, 0.3f);
				b.Use(Surface.Timber);
				b.Worn(-1f, 0.98f, -0.3f, 1f, 1.07f, 0.3f, 0.012f, 0.02f, 0);
			});
			Indoor(list, FurniturePart.BarCounter, Facing.Stone, "Stone Counter", 2f, 1.1f, -0.3f, 0.3f, b =>
			{
				b.Use(Surface.Stone);
				b.Box(-1f, 0f, -0.24f, 1f, 0.98f, 0.24f, 0.01f, -1, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				b.Box(-1f, 0.98f, -0.3f, 1f, 1.07f, 0.31f, 0.02f);
				b.Box(-1f, 0f, 0.2f, 1f, 0.12f, 0.29f, 0.012f);
				// Jars are sunk in it to the lip, as in a cookshop.
				foreach (float x in new[] { -0.55f, 0.1f })
				{
					b.Use(Swatch.Clay);
					b.Lathe(V(x, 1.06f, -0.02f), new[] { P(0.19f, 0f), P(0.2f, 0.025f), P(0.155f, 0.03f), P(0.15f, 0.012f) }, 14);
					b.Use(x < 0f ? Swatch.Bread : Swatch.Leaf);
					b.Lathe(V(x, 1.072f, -0.02f), new[] { P(0.152f, 0f), P(0f, 0.006f) }, 12);
				}
			});

			void Till(PieceBuilder b, bool grille)
			{
				b.Use(Surface.Furniture);
				b.Box(-0.8f, 0f, -0.28f, 0.8f, 0.95f, 0.2f, 0f, 1, Faces.Bottom, true);
				for (int i = 0; i < 3; i++) Panel(b, -0.78f + 0.52f * i, 0.1f, -0.26f + 0.52f * i, 0.92f, 0.222f, 0.06f);
				Wood(b, -0.84f, 0.94f, -0.33f, 0.84f, 0.99f, 0.29f, 0, 0.015f);
				if (grille)
				{
					foreach (float x in new[] { -0.8f, -0.24f, 0.18f, 0.74f }) Wood(b, x, 0.99f, 0.12f, x + 0.06f, 1.95f, 0.18f, 1);
					Wood(b, -0.84f, 1.95f, 0.09f, 0.84f, 2.03f, 0.21f, 0, 0.015f);
					Wood(b, -0.18f, 1.36f, 0.13f, 0.18f, 1.41f, 0.17f, 0);
					b.Use(Swatch.Iron);
					for (int side = -1; side <= 1; side += 2) for (int i = 0; i < (b.Fine ? 6 : 3); i++)
					{
						float x = side * 0.49f + (i - (b.Fine ? 2.5f : 1f)) * (b.Fine ? 0.085f : 0.17f);
						b.Round(V(x, 0.99f, 0.15f), V(x, 1.95f, 0.15f), 0.008f, 0.008f, 4, false);
					}
					for (int i = 0; i < 4; i++) b.Round(V(-0.13f + 0.087f * i, 1.41f, 0.15f), V(-0.13f + 0.087f * i, 1.95f, 0.15f), 0.008f, 0.008f, 4, false);
				}
				else
				{
					b.Use(Surface.Cloth);
					b.Box(-0.6f, 0.985f, -0.24f, 0.6f, 0.996f, 0.2f);
					b.Use(Swatch.Brass);
					b.Round(V(-0.8f, 1.14f, 0.24f), V(0.8f, 1.14f, 0.24f), 0.012f, 0.012f, 7);
					for (int i = 0; i < 5; i++) b.Round(V(-0.78f + 0.39f * i, 0.99f, 0.24f), V(-0.78f + 0.39f * i, 1.14f, 0.24f), 0.01f, 0.01f, 6, false);
				}
				// A balance, stacks of coin, the day's book.
				Balance(b, V(-0.5f, 0.996f, -0.08f));
				for (int i = 0; i < (b.Fine ? 9 : 4); i++) Coins(b, V(0.02f + 0.045f * (i % 3), 0.996f, -0.14f + 0.05f * (i / 3)), 3 + b.Random.Range(9));
				OpenBook(b, V(0.46f, 0.996f, -0.1f), 180f + 8f, 0f, 1f);
				Ink(b, V(0.7f, 0.996f, -0.02f));
			}
			Indoor(list, FurniturePart.CountingTable, Facing.Timber, "Counting House", 1.68f, 2f, -0.3f, 0.28f, b => Till(b, true));
			Indoor(list, FurniturePart.CountingTable, Facing.Cloth, "Money Changer", 1.68f, 1.1f, -0.3f, 0.28f, b => Till(b, false));

			Indoor(list, FurniturePart.DisplayCase, Facing.Any, "Display Case", 1.4f, 1.05f, -0.3f, 0.3f, b =>
			{
				b.Use(Surface.Furniture);
				b.Box(-0.7f, 0f, -0.28f, 0.7f, 0.82f, 0.24f, 0f, 1, Faces.Bottom, true);
				for (int i = 0; i < 2; i++) Panel(b, -0.68f + 0.69f * i, 0.08f, -0.01f + 0.69f * i, 0.78f, 0.265f, 0.07f);
				Wood(b, -0.72f, 0.8f, -0.31f, 0.72f, 0.84f, 0.29f, 0);
				b.Use(Surface.ClothTrim);
				b.Box(-0.66f, 0.835f, -0.25f, 0.66f, 0.85f, 0.23f);
				Goods(b, -0.6f);
				// Bars over it: no glass pane is that large.
				b.Use(Swatch.Brass);
				foreach (float x in new[] { -0.69f, 0.69f }) foreach (float z in new[] { -0.27f, 0.25f }) b.Round(V(x, 0.84f, z), V(x, 1.05f, z), 0.012f, 0.012f, 6);
				foreach (float z in new[] { -0.27f, 0.25f }) b.Beam(V(-0.69f, 1.05f, z), V(0.69f, 1.05f, z), 0.022f, 0.018f, up, 0.004f);
				foreach (float x in new[] { -0.69f, 0.69f }) b.Beam(V(x, 1.05f, -0.27f), V(x, 1.05f, 0.25f), 0.022f, 0.018f, up, 0.004f);
				if (b.Fine) for (int i = 1; i < 12; i++) b.Beam(V(-0.69f + 0.115f * i, 1.05f, -0.27f), V(-0.69f + 0.115f * i, 1.05f, 0.25f), 0.006f, 0.006f, up, 0f);
				if (b.Fine) for (int i = 1; i < 12; i++) b.Beam(V(-0.69f + 0.115f * i, 0.84f, 0.25f), V(-0.69f + 0.115f * i, 1.05f, 0.25f), 0.006f, 0.006f, front, 0f);
			});

			// ── Wood, leather, cloth ──

			Indoor(list, FurniturePart.Workbench, Facing.Any, "Joiner's Bench", 1.8f, 0.86f, 0.05f, 0.75f, b =>
			{
				Bench(b, 1.8f);
				// The leg vice and its screw.
				Wood(b, -0.8f, 0.1f, 0.76f, -0.66f, 0.84f, 0.82f, 1);
				b.Use(Surface.Furniture);
				b.Round(V(-0.73f, 0.62f, 0.7f), V(-0.73f, 0.62f, 0.9f), 0.028f, 0.028f, 7);
				b.Round(V(-0.88f, 0.62f, 0.88f), V(-0.58f, 0.62f, 0.88f), 0.012f, 0.012f, 6);
				// A plane, a mallet, chisels, a board half planed.
				Wood(b, -0.2f, 0.85f, 0.42f, 0.72f, 0.885f, 0.6f, 0, 0.004f);
				Wood(b, 0.1f, 0.886f, 0.46f, 0.36f, 0.945f, 0.53f, 0);
				b.Use(Swatch.Steel);
				b.Beam(V(0.23f, 0.93f, 0.495f), V(0.2f, 1f, 0.495f), 0.045f, 0.006f, V(1f, 0f, 0f), 0f);
				for (int i = 0; i < 4; i++) Tool(b, V(-0.52f + 0.11f * i, 0.85f, 0.24f), 80f + b.Random.Between(-6f, 6f), 1);
				b.Use(Surface.Timber);
				b.Round(V(0.42f, 0.885f, 0.2f), V(0.7f, 0.885f, 0.26f), 0.016f, 0.016f, 6);
				b.Box(0.66f, 0.85f, 0.19f, 0.76f, 0.95f, 0.35f, 0.012f);
				Shavings(b, -0.7f, 0.5f, 0.8f, 1.05f, 24);
			});
			Indoor(list, FurniturePart.Workbench, Facing.Metal, "Smith's Bench", 1.8f, 0.86f, 0.05f, 0.75f, b =>
			{
				Bench(b, 1.8f);
				b.Use(Swatch.Iron);
				// A post vice, and work in every state.
				b.Box(-0.72f, 0.05f, 0.76f, -0.65f, 0.9f, 0.8f, 0.008f);
				b.Box(-0.76f, 0.85f, 0.68f, -0.61f, 0.97f, 0.75f, 0.012f);
				b.Box(-0.76f, 0.85f, 0.77f, -0.61f, 0.97f, 0.83f, 0.012f);
				b.Round(V(-0.685f, 0.78f, 0.72f), V(-0.685f, 0.78f, 0.95f), 0.014f, 0.014f, 6);
				b.Round(V(-0.8f, 0.78f, 0.94f), V(-0.57f, 0.78f, 0.94f), 0.008f, 0.008f, 5);
				for (int i = 0; i < 3; i++) b.Tube(new[] { V(-0.3f + 0.2f * i, 0.86f, 0.2f), V(-0.36f + 0.2f * i, 0.86f, 0.32f), V(-0.3f + 0.2f * i, 0.86f, 0.42f), V(-0.22f + 0.2f * i, 0.86f, 0.32f), V(-0.26f + 0.2f * i, 0.86f, 0.2f) }, 0.011f, 4);
				Tool(b, V(0.35f, 0.85f, 0.55f), 25f, 0);
				Tool(b, V(-0.1f, 0.85f, 0.58f), -14f, 0);
				b.Push(V(0.68f, 0.862f, 0.12f), new Vector3(90f, 0f, 0f), V(0.6f, 0.55f, 0.6f));
				Sword(b, Vector3.zero);
				b.Pop();
			});

			Indoor(list, FurniturePart.ShavingHorse, Facing.Any, "Shaving Horse", 0.4f, 0.75f, -0.75f, 0.75f, b =>
			{
				b.Use(Surface.Timber);
				b.Worn(-0.13f, 0.42f, -0.75f, 0.13f, 0.5f, 0.75f, 0.01f, 0.015f, 2);
				foreach (float z in new[] { -0.6f, 0.6f }) for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.24f, 0f, z * 1.12f), V(k * 0.07f, 0.44f, z), 0.026f, 0.03f, 6);
				b.Hexa(new[] { V(-0.1f, 0.5f, 0.05f), V(0.1f, 0.5f, 0.05f), V(-0.1f, 0.66f, 0.05f), V(0.1f, 0.66f, 0.05f), V(-0.1f, 0.5f, 0.72f), V(0.1f, 0.5f, 0.72f), V(-0.1f, 0.76f, 0.1f), V(0.1f, 0.76f, 0.1f) }, 0.006f, 2);
				b.Beam(V(0f, 0.14f, 0.42f), V(0f, 0.86f, 0.26f), 0.05f, 0.05f, front, 0.008f);
				b.Box(-0.11f, 0.8f, 0.19f, 0.11f, 0.9f, 0.31f, 0.012f, 0);
				b.Beam(V(-0.17f, 0.16f, 0.41f), V(0.17f, 0.16f, 0.41f), 0.05f, 0.03f, up, 0.006f);
				b.Use(Swatch.Straw);
				b.Beam(V(0.02f, 0.79f, -0.1f), V(-0.02f, 0.72f, 0.5f), 0.07f, 0.02f, up, 0.003f);
				b.Use(Swatch.Steel);
				b.Beam(V(-0.15f, 0.835f, -0.12f), V(0.15f, 0.835f, -0.12f), 0.004f, 0.035f, up, 0f);
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.15f, 0.835f, -0.12f), V(k * 0.16f, 0.83f, -0.22f), 0.014f, 0.016f, 6);
				Shavings(b, -0.5f, -0.4f, 0.5f, 0.4f, 26);
			});

			Indoor(list, FurniturePart.CuttingTable, Facing.Any, "Cutting Table", 1.8f, 0.88f, 0.05f, 0.85f, b =>
			{
				Wood(b, -0.9f, 0.82f, 0.05f, 0.9f, 0.88f, 0.9f, 0, 0.012f);
				Legs(b, -0.84f, 0.11f, 0.84f, 0.84f, 0.82f, 0.08f);
				Wood(b, -0.8f, 0.24f, 0.13f, 0.8f, 0.27f, 0.82f, 0);
				// Bolts lie under it, the piece in hand on it.
				var dyes = new[] { Swatch.Red, Swatch.Blue, Swatch.Green, Swatch.Cream, Swatch.Purple };
				for (int i = 0; i < 5; i++)
				{
					b.Use(dyes[(i + b.Random.Range(2)) % 5]);
					b.Round(V(-0.7f, 0.34f + 0.12f * (i / 3), 0.25f + 0.17f * (i % 3) + 0.08f * (i / 3)), V(0.68f, 0.34f + 0.12f * (i / 3), 0.25f + 0.17f * (i % 3) + 0.08f * (i / 3)), 0.07f, 0.07f, 9);
				}
				b.Use(Surface.Cloth);
				b.Box(-0.72f, 0.88f, 0.14f, 0.3f, 0.889f, 0.9f);
				b.Box(-0.72f, 0.45f, 0.9f, 0.3f, 0.889f, 0.911f);
				b.Round(V(-0.72f, 0.94f, 0.14f), V(0.3f, 0.94f, 0.14f), 0.06f, 0.06f, 10);
				Wood(b, -0.55f, 0.889f, 0.5f, 0.55f, 0.899f, 0.535f, 0, 0.002f);
				b.Use(Swatch.Steel);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(0.44f, 0.89f, 0.4f), V(0.44f + 0.05f * k, 0.89f, 0.2f), 0.02f, 0.006f, up, 0f);
					b.Tube(new[] { V(0.44f, 0.89f, 0.4f), V(0.44f + 0.05f * k, 0.89f, 0.47f), V(0.44f + 0.04f * k, 0.89f, 0.54f), V(0.44f, 0.89f, 0.5f) }, 0.006f, 4);
				}
				b.Use(Swatch.Leather);
				b.Ball(V(0.7f, 0.9f, 0.3f), V(0.05f, 0.035f, 0.05f), 8);
				b.Use(Swatch.Steel);
				if (b.Fine) for (int i = 0; i < 7; i++) b.Beam(V(0.7f, 0.92f, 0.3f), V(0.7f, 0.955f, 0.3f) + Round(i * 51f, 0.03f), 0.003f, 0.003f, front, 0f);
			});

			Indoor(list, FurniturePart.DressForm, Facing.Timber, "Dress Form Doublet", 0.5f, 1.6f, -0.2f, 0.2f, b =>
			{
				Turned(b, V(0f, 0.3f, 0f), 0.65f, 0.035f);
				b.Use(Surface.Furniture);
				for (int i = 0; i < 3; i++) b.Tube(new[] { V(0f, 0.36f, 0f), Round(i * 120f, 0.14f, 0.24f), Round(i * 120f, 0.25f, 0.02f) }, 0.022f, 6);
				b.Use(Surface.Cloth);
				b.Body(new[] { V(0f, 0.84f, 0f), V(0f, 0.93f, 0f), V(0f, 1.05f, 0f), V(0f, 1.25f, 0.01f), V(0f, 1.4f, 0f), V(0f, 1.47f, 0f) }, new[] { P(0.2f, 0.16f), P(0.19f, 0.145f), P(0.16f, 0.12f), P(0.2f, 0.135f), P(0.18f, 0.1f), P(0.07f, 0.065f) }, 14);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.19f, 1.37f, 0f), V(0.07f, 0.08f, 0.08f), 9);
				b.Use(Surface.ClothTrim);
				b.Lathe(V(0f, 1.44f, 0f), new[] { P(0.07f, 0f), P(0.085f, 0.06f), P(0.07f, 0.065f), P(0.055f, 0.03f) }, 11);
				b.Use(Swatch.Brass);
				if (b.Fine) for (int i = 0; i < 9; i++) b.Ball(V(0f, 0.94f + 0.055f * i, 0.128f + (i > 1 && i < 7 ? 0.014f : 0.002f) - (i > 7 ? 0.018f : 0f)), V(0.011f, 0.011f, 0.011f), 5);
				b.Use(Surface.Furniture);
				b.Ball(V(0f, 1.51f, 0f), V(0.045f, 0.05f, 0.045f), 8);
			});
			Indoor(list, FurniturePart.DressForm, Facing.Cloth, "Dress Form Gown", 0.7f, 1.6f, -0.35f, 0.35f, b =>
			{
				b.Use(Surface.Cloth);
				b.Body(new[] { V(0f, 0.02f, 0f), V(0f, 0.5f, 0f), V(0f, 0.9f, 0f), V(0f, 1.05f, 0f) }, new[] { P(0.42f, 0.42f), P(0.3f, 0.29f), P(0.18f, 0.15f), P(0.135f, 0.105f) }, 20, 9, 0.035f, 5);
				b.Use(Surface.ClothTrim);
				b.Body(new[] { V(0f, 1.03f, 0f), V(0f, 1.1f, 0f), V(0f, 1.27f, 0.015f), V(0f, 1.36f, 0f) }, new[] { P(0.142f, 0.112f), P(0.14f, 0.11f), P(0.175f, 0.135f), P(0.165f, 0.09f) }, 14);
				for (int k = -1; k <= 1; k += 2) b.Limb(new[] { V(k * 0.17f, 1.34f, 0f), V(k * 0.24f, 1.2f, 0.02f), V(k * 0.27f, 0.98f, 0.07f), V(k * 0.28f, 0.82f, 0.1f) }, new[] { 0.055f, 0.05f, 0.055f, 0.085f }, 8);
				b.Use(Swatch.Linen);
				b.Ball(V(0f, 1.37f, 0f), V(0.13f, 0.05f, 0.07f), 9);
				b.Use(Surface.Furniture);
				b.Round(V(0f, 1.38f, 0f), V(0f, 1.5f, 0f), 0.035f, 0.03f, 8);
				b.Use(Swatch.Gold);
				b.Lathe(V(0f, 1.0f, 0f), new[] { P(0.13f, 0f), P(0.15f, 0.01f), P(0.15f, 0.03f), P(0.13f, 0.04f) }, 14);
			});

			Indoor(list, FurniturePart.StitchingBench, Facing.Any, "Leather Bench", 1.6f, 0.86f, 0.05f, 0.75f, b =>
			{
				Bench(b);
				b.Use(Surface.Hide);
				b.Quad(V(-0.66f, 0.861f, 0.12f), V(-0.64f, 0.861f, 0.68f), V(-0.2f, 0.863f, 0.6f), V(-0.2f, 0.863f, 0.18f));
				b.Quad(V(-0.2f, 0.863f, 0.18f), V(-0.2f, 0.863f, 0.6f), V(0.16f, 0.861f, 0.66f), V(0.2f, 0.861f, 0.12f));
				b.Use(Surface.Furniture);
				b.Round(V(0.32f, 0.9f, 0.5f), V(0.52f, 0.9f, 0.62f), 0.013f, 0.013f, 6);
				b.Round(V(0.29f, 0.9f, 0.44f), V(0.35f, 0.9f, 0.53f), 0.045f, 0.045f, 8);
				for (int i = 0; i < 5; i++) Tool(b, V(0.42f + 0.07f * i, 0.85f, 0.22f), 86f, 1);
				b.Use(Swatch.Leather);
				b.Box(-0.3f, 0.866f, 0.3f, -0.02f, 0.93f, 0.48f, 0.02f);
				b.Use(Swatch.Linen);
				b.Round(V(0.3f, 0.85f, 0.32f), V(0.3f, 0.94f, 0.32f), 0.03f, 0.03f, 8);
				// Rolled hides wait under it.
				b.Use(Surface.Hide);
				for (int i = 0; i < 3; i++) b.Round(V(-0.55f, 0.36f + 0.1f * (i / 2), 0.33f + 0.15f * i - 0.22f * (i / 2)), V(0.5f, 0.36f + 0.1f * (i / 2), 0.33f + 0.15f * i - 0.22f * (i / 2)), 0.065f, 0.065f, 9);
			});
			Indoor(list, FurniturePart.StitchingBench, Facing.Board, "Stitching Horse", 0.45f, 1.2f, -0.55f, 0.6f, b =>
			{
				// The rider sits astride; the jaws hold a strap at the height of the hands.
				b.Use(Surface.Timber);
				b.Worn(-0.14f, 0.46f, -0.55f, 0.14f, 0.53f, 0.45f, 0.01f, 0.015f, 2);
				foreach (float z in new[] { -0.45f, 0.38f }) for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.25f, 0f, z * 1.15f), V(k * 0.08f, 0.48f, z), 0.026f, 0.03f, 6);
				b.Use(Surface.Hide);
				b.Ball(V(0f, 0.54f, -0.3f), V(0.17f, 0.05f, 0.2f), 11);
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.045f, 0.45f, 0.3f), V(k * 0.07f, 0.72f, 0.28f), V(k * 0.045f, 0.95f, 0.22f), V(k * 0.014f, 1.08f, 0.17f) }, 0.03f, 6, new[] { 1f, 1.1f, 1f, 0.7f });
				b.Beam(V(-0.03f, 1.09f, 0.165f), V(0.03f, 1.09f, 0.165f), 0.1f, 0.05f, up, 0.01f);
				b.Use(Swatch.Leather);
				b.Tube(new[] { V(-0.02f, 0.75f, 0.42f), V(0f, 1.0f, 0.3f), V(0f, 1.13f, 0.17f), V(0f, 1.02f, 0.02f), V(0.05f, 0.7f, -0.02f) }, 0.022f, 4);
				b.Use(Swatch.Linen);
				if (b.Fine) for (int k = -1; k <= 1; k += 2) b.Beam(V(0f, 1.13f, 0.16f), V(k * 0.25f, 1.0f, 0.05f), 0.004f, 0.004f, up, 0f);
			});

			Indoor(list, FurniturePart.FletchingBench, Facing.Any, "Fletching Bench", 1.6f, 0.86f, 0.05f, 0.75f, b =>
			{
				Bench(b);
				for (int i = 0; i < (b.Fine ? 12 : 5); i++)
				{
					float z = 0.16f + 0.022f * i;
					Arrow(b, V(-0.68f + b.Random.Between(-0.03f, 0.03f), 0.858f, z), V(0.02f, 0.858f, z));
				}
				// Shafts in a tub, feathers in a bowl, a glue pot over its candle.
				Cask(b, V(-0.62f, 0.85f, 0.6f), 0.24f, 0.075f);
				b.Use(Swatch.Straw);
				for (int i = 0; i < 7; i++) b.Beam(V(-0.62f, 0.98f, 0.6f), V(-0.62f, 1.55f, 0.6f) + Round(i * 51f, 0.07f), 0.009f, 0.009f, front, 0f);
				Bowl(b, V(0.25f, 0.85f, 0.28f), 0.13f, Swatch.Leather, Swatch.FlowerWhite);
				b.Use(Swatch.FlowerWhite);
				if (b.Fine) for (int i = 0; i < 9; i++) b.Tube(new[] { V(0.25f, 0.94f, 0.28f) + Round(i * 40f, 0.03f), V(0.25f, 1f, 0.28f) + Round(i * 40f, 0.09f), V(0.25f, 1.02f, 0.28f) + Round(i * 40f, 0.17f) }, 0.014f, 3, new[] { 0.4f, 1f, 0.1f });
				b.Use(Swatch.Iron);
				for (int i = 0; i < 3; i++) b.Beam(V(0.58f, 0.85f, 0.28f) + Round(i * 120f, 0.08f), V(0.58f, 0.97f, 0.28f) + Round(i * 120f, 0.05f), 0.01f, 0.01f, front, 0f);
				Bowl(b, V(0.58f, 0.95f, 0.28f), 0.07f, Swatch.Iron, Swatch.Bread);
				Candle(b, V(0.58f, 0.85f, 0.28f), 0.05f, false);
				Tool(b, V(0.4f, 0.85f, 0.58f), 12f, 2);
				Shavings(b, -0.7f, 0.5f, 0.7f, 1.05f, 18);
			});
			Indoor(list, FurniturePart.FletchingBench, Facing.Timber, "Tillering Post", 0.7f, 1.6f, -0.3f, 0.35f, b =>
			{
				// A bow half drawn on the notched post, to see how it bends.
				b.Use(Surface.Timber);
				b.Box(-0.3f, 0f, -0.05f, 0.3f, 0.09f, 0.05f, 0.012f, 0, Faces.Bottom, true);
				b.Box(-0.05f, 0f, -0.3f, 0.05f, 0.09f, 0.3f, 0.012f, 2, Faces.Bottom, true);
				b.Box(-0.045f, 0.09f, -0.045f, 0.045f, 1.62f, 0.045f, 0.01f, 1, Faces.None, true);
				if (b.Fine) for (int i = 0; i < 7; i++) b.Beam(V(0f, 0.75f + 0.1f * i, 0.04f), V(0f, 0.78f + 0.1f * i, 0.075f), 0.05f, 0.02f, front, 0.004f);
				b.Use(Surface.Furniture);
				b.Tube(new[] { V(-0.62f, 1.28f, 0.07f), V(-0.42f, 1.5f, 0.07f), V(-0.12f, 1.63f, 0.07f), V(0.12f, 1.63f, 0.07f), V(0.42f, 1.5f, 0.07f), V(0.62f, 1.28f, 0.07f) }, 0.018f, 6, new[] { 0.4f, 0.8f, 1.1f, 1.1f, 0.8f, 0.4f });
				b.Use(Swatch.Linen);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.61f, 1.28f, 0.07f), V(0f, 0.98f, 0.075f), 0.006f, 0.006f, front, 0f);
				Shavings(b, -0.4f, -0.3f, 0.4f, 0.5f, 20);
			});

			void Boot(PieceBuilder b, Vector3 at, float yaw, Swatch of, int sides = 8)
			{
				b.Push(at, new Vector3(0f, yaw, 0f));
				b.Use(of);
				b.Limb(new[] { V(0f, 0.045f, -0.04f), V(0f, 0.16f, -0.045f), V(0f, 0.32f, -0.05f) }, new[] { 0.045f, 0.045f, 0.06f }, sides);
				b.Limb(new[] { V(0f, 0.045f, -0.04f), V(0f, 0.045f, 0.06f), V(0f, 0.032f, 0.15f) }, new[] { 0.048f, 0.042f, 0.032f }, sides);
				b.Use(Swatch.Soot);
				b.Box(-0.04f, 0f, -0.09f, 0.04f, 0.018f, 0.17f);
				b.Pop();
			}
			Indoor(list, FurniturePart.CobblerBench, Facing.Any, "Cobbler's Bench", 1.3f, 0.6f, 0.05f, 0.6f, b =>
			{
				// Seat and work in one low bench, a tray of nails at the end.
				b.Use(Surface.Timber);
				b.Box(-0.65f, 0.38f, 0.08f, 0.65f, 0.45f, 0.55f, 0.012f, 0, Faces.None, true);
				foreach (float x in new[] { -0.55f, 0.55f }) foreach (float z in new[] { 0.14f, 0.49f }) b.Round(V(x * 1.08f, 0f, z), V(x, 0.39f, z), 0.028f, 0.032f, 7);
				b.Use(Swatch.Leather);
				b.Ball(V(-0.38f, 0.455f, 0.31f), V(0.2f, 0.03f, 0.19f), 11);
				foreach (float x in new[] { 0.02f, 0.62f }) Wood(b, x, 0.45f, 0.08f, x + 0.03f, 0.52f, 0.55f, 2, 0.004f);
				foreach (float z in new[] { 0.08f, 0.3f, 0.52f }) Wood(b, 0.05f, 0.45f, z, 0.62f, 0.52f, z + 0.03f, 0, 0.004f);
				b.Use(Swatch.Iron);
				if (b.Fine) for (int i = 0; i < 16; i++) b.Beam(V(b.Random.Between(0.08f, 0.3f), 0.455f, b.Random.Between(0.13f, 0.28f)), V(b.Random.Between(0.08f, 0.3f), 0.46f, b.Random.Between(0.13f, 0.28f)), 0.005f, 0.005f, up, 0f);
				b.Round(V(0.18f, 0.45f, 0.43f), V(0.18f, 0.72f, 0.43f), 0.016f, 0.014f, 6);
				Boot(b, V(0.18f, 0.72f, 0.42f), 35f, Swatch.Leather);
				Tool(b, V(0.48f, 0.46f, 0.42f), 70f, 0);
				Tool(b, V(0.46f, 0.46f, 0.2f), 0f, 1);
				Boot(b, V(-0.15f, 0f, 0.35f), 20f, Swatch.Soot);
			});
			Indoor(list, FurniturePart.CobblerBench, Facing.Timber, "Rack Of Boots", 1.2f, 1.35f, 0f, 0.35f, b =>
			{
				foreach (float x in new[] { -0.6f, 0.56f }) Wood(b, x, 0f, 0f, x + 0.04f, 1.35f, 0.34f, 1);
				for (int row = 0; row < 3; row++)
				{
					float y = 0.12f + 0.42f * row;
					Wood(b, -0.56f, y, 0f, 0.56f, y + 0.03f, 0.34f, 0);
					for (int i = 0; i < 4; i++)
					{
						Swatch of = b.Random.Pick(Swatch.Leather, Swatch.Soot, Swatch.BookRed, Swatch.Earth);
						if (row == 1 && i == 2 || !b.Fine && i % 2 == 1) continue;
						for (int k = -1; k <= 1; k += 2) Boot(b, V(-0.41f + 0.275f * i + k * 0.052f, y + 0.03f, 0.14f), 0f, of, 5);
					}
				}
				Wood(b, -0.6f, 1.33f, 0f, 0.6f, 1.37f, 0.35f, 0);
			});

			Indoor(list, FurniturePart.JewellerBench, Facing.Any, "Jeweller's Bench", 1.3f, 0.95f, 0.05f, 0.8f, b =>
			{
				// The top is cut out in a bay for the body; a skin under it catches the filings.
				b.Use(Surface.Furniture);
				b.Box(-0.65f, 0.9f, 0.08f, 0.65f, 0.96f, 0.46f, 0.01f, 0, Faces.None, true);
				b.Box(-0.65f, 0.9f, 0.46f, -0.32f, 0.96f, 0.8f, 0.01f, 0, Faces.None, true);
				b.Box(0.32f, 0.9f, 0.46f, 0.65f, 0.96f, 0.8f, 0.01f, 0, Faces.None, true);
				Legs(b, -0.62f, 0.1f, 0.62f, 0.77f, 0.9f, 0.07f);
				b.Use(Swatch.Leather);
				b.Cloth((u, v) => V(-0.33f + 0.66f * u, 0.9f - 0.62f * (float)(Math.Sin(u * Math.PI) * Math.Sin(v * Math.PI * 0.5 + 0.35)) * 0.45f, 0.78f - 0.32f * v), 8, 5);
				Wood(b, -0.04f, 0.9f, 0.44f, 0.04f, 0.94f, 0.58f, 2, 0.004f);
				// A little furnace, its bellows, stones on black cloth.
				b.Use(Swatch.Clay);
				b.Lathe(V(-0.45f, 0.96f, 0.28f), new[] { P(0.09f, 0f), P(0.11f, 0.06f), P(0.1f, 0.15f), P(0.06f, 0.2f), P(0.045f, 0.2f), P(0.05f, 0.14f) }, 11);
				b.Use(Swatch.Ember);
				b.Lathe(V(-0.45f, 1.1f, 0.28f), new[] { P(0.055f, 0f), P(0f, 0.015f) }, 8);
				b.Mark(MarkKind.Fire, V(-0.45f, 1.18f, 0.28f), 0.5f);
				b.Use(Swatch.Soot);
				b.Box(0.1f, 0.96f, 0.14f, 0.55f, 0.966f, 0.38f);
				var gems = new[] { Swatch.Red, Swatch.Blue, Swatch.Green, Swatch.Purple, Swatch.Gold, Swatch.FlowerWhite };
				for (int i = 0; i < (b.Fine ? 11 : 4); i++) { b.Use(gems[i % 6]); b.Ball(V(0.16f + 0.066f * (i % 6), 0.972f, 0.2f + 0.1f * (i / 6)), V(0.012f, 0.012f, 0.012f), 5); }
				b.Use(Swatch.Gold);
				Ring(b, V(0.48f, 0.972f, 0.56f), 0.04f, 0.007f, 12);
				Tool(b, V(0.5f, 0.96f, 0.68f), 10f, 1);
				Tool(b, V(-0.5f, 0.96f, 0.62f), -20f, 0);
			});

			Indoor(list, FurniturePart.PotterWheel, Facing.Any, "Potter's Wheel", 0.9f, 0.75f, -0.45f, 0.45f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.45f, 0.37f }) foreach (float z in new[] { -0.42f, 0.34f }) b.Box(x, 0f, z, x + 0.08f, 0.7f, z + 0.08f, 0.01f, 1, Faces.Bottom, true);
				foreach (float z in new[] { -0.42f, 0.34f }) b.Box(-0.45f, 0.6f, z + 0.01f, 0.45f, 0.7f, z + 0.07f, 0.008f, 0, Faces.None, true);
				b.Box(-0.46f, 0.66f, -0.45f, 0.46f, 0.7f, -0.16f, 0.008f, 0, Faces.None, true);
				b.Round(V(0f, 0.02f, 0.1f), V(0f, 0.78f, 0.1f), 0.022f, 0.022f, 7);
				b.Use(Surface.StoneTrim);
				b.Lathe(V(0f, 0.1f, 0.1f), new[] { P(0f, 0f), P(0.36f, 0f), P(0.37f, 0.03f), P(0.36f, 0.07f), P(0f, 0.07f) }, 20);
				b.Use(Surface.Furniture);
				b.Lathe(V(0f, 0.76f, 0.1f), new[] { P(0f, 0f), P(0.15f, 0f), P(0.15f, 0.03f), P(0f, 0.03f) }, 16);
				b.Use(Swatch.Clay);
				b.Lathe(V(0f, 0.79f, 0.1f), new[] { P(0f, 0f), P(0.07f, 0f), P(0.115f, 0.09f), P(0.1f, 0.18f), P(0.062f, 0.23f), P(0.075f, 0.26f), P(0.06f, 0.255f), P(0.05f, 0.22f) }, 16);
				Jar(b, V(-0.3f, 0.7f, -0.3f), 0.06f, Swatch.Clay);
				Bowl(b, V(-0.08f, 0.7f, -0.3f), 0.08f, Swatch.Leather, Swatch.Water);
				b.Use(Swatch.Clay);
				b.Boulder(V(0.24f, 0.75f, -0.3f), V(0.13f, 0.08f, 0.11f), 0.3f, 4);
				if (b.Fine) for (int i = 0; i < 6; i++) b.Lathe(Round(i * 137f, 0.32f + 0.03f * i, 0.001f), new[] { P(0.035f, 0f), P(0f, 0.006f) }, 6);
			});
			Indoor(list, FurniturePart.Grindstone, Facing.Any, "Grindstone", 0.6f, 1.05f, -0.5f, 0.5f, b =>
			{
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.16f, 0f, -0.42f), V(k * 0.14f, 0.72f, -0.1f), 0.07f, 0.08f, V(1f, 0f, 0f), 0.01f);
					b.Beam(V(k * 0.16f, 0f, 0.42f), V(k * 0.14f, 0.72f, 0.1f), 0.07f, 0.08f, V(1f, 0f, 0f), 0.01f);
					b.Box(k * 0.14f - 0.04f, 0.66f, -0.42f, k * 0.14f + 0.04f, 0.74f, 0.42f, 0.01f, 2, Faces.None, true);
				}
				b.Use(Surface.Stone);
				b.Push(V(0f, 0.72f, 0f), new Vector3(0f, 0f, 90f));
				b.Lathe(V(0f, -0.06f, 0f), new[] { P(0f, 0f), P(0.33f, 0f), P(0.345f, 0.015f), P(0.345f, 0.105f), P(0.33f, 0.12f), P(0f, 0.12f) }, 24);
				b.Pop();
				b.Use(Swatch.Iron);
				b.Round(V(-0.24f, 0.72f, 0f), V(0.3f, 0.72f, 0f), 0.016f, 0.016f, 7);
				b.Beam(V(0.29f, 0.72f, 0f), V(0.29f, 0.5f, 0.1f), 0.02f, 0.03f, V(1f, 0f, 0f), 0.004f);
				b.Use(Surface.Furniture);
				b.Round(V(0.28f, 0.5f, 0.1f), V(0.42f, 0.5f, 0.1f), 0.018f, 0.016f, 7);
				// The trough under it, half full.
				b.Use(Surface.Timber);
				b.Box(-0.09f, 0.3f, -0.34f, 0.09f, 0.33f, 0.34f, 0f, 2);
				foreach (float x in new[] { -0.11f, 0.09f }) b.Box(x, 0.3f, -0.36f, x + 0.02f, 0.46f, 0.36f, 0.004f, 2);
				foreach (float z in new[] { -0.36f, 0.34f }) b.Box(-0.09f, 0.3f, z, 0.09f, 0.46f, z + 0.02f, 0.004f, 0);
				b.Use(Swatch.Water);
				b.Box(-0.09f, 0.39f, -0.34f, 0.09f, 0.405f, 0.34f);
			});
			Indoor(list, FurniturePart.Anvil, Facing.Any, "Anvil On Its Block", 0.6f, 0.85f, -0.25f, 0.25f, b =>
			{
				b.Use(Surface.Log);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.27f, 0f), P(0.26f, 0.25f), P(0.27f, 0.5f), P(0.25f, 0.52f), P(0f, 0.52f) }, 12);
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, 0.38f, 0f), new[] { P(0.26f, 0f), P(0.275f, 0f), P(0.275f, 0.05f), P(0.26f, 0.05f) }, 12);
				b.Hexa(new[] { V(-0.16f, 0.52f, -0.13f), V(0.16f, 0.52f, -0.13f), V(-0.09f, 0.62f, -0.06f), V(0.09f, 0.62f, -0.06f), V(-0.16f, 0.52f, 0.13f), V(0.16f, 0.52f, 0.13f), V(-0.09f, 0.62f, 0.06f), V(0.09f, 0.62f, 0.06f) }, 0.012f);
				b.Box(-0.09f, 0.62f, -0.06f, 0.09f, 0.7f, 0.06f, 0f, -1, Faces.Bottom | Faces.Top);
				b.Use(Swatch.Steel);
				b.Box(-0.24f, 0.7f, -0.075f, 0.18f, 0.82f, 0.075f, 0.012f);
				b.Limb(new[] { V(0.16f, 0.765f, 0f), V(0.3f, 0.775f, 0f), V(0.42f, 0.8f, 0f) }, new[] { 0.06f, 0.045f, 0.012f }, 8);
				b.Push(V(-0.1f, 0.82f, 0.01f), new Vector3(0f, 65f, 0f), V(1.4f, 1.4f, 1.4f));
				Tool(b, Vector3.zero, 0f, 0);
				b.Pop();
			});
			Indoor(list, FurniturePart.ButcherBlock, Facing.Any, "Butcher's Block", 0.9f, 0.85f, -0.35f, 0.35f, b =>
			{
				foreach (float x in new[] { -0.4f, 0.3f }) foreach (float z in new[] { -0.3f, 0.2f }) Wood(b, x, 0f, z, x + 0.1f, 0.6f, z + 0.1f, 1);
				b.Use(Surface.Timber);
				b.Worn(-0.45f, 0.58f, -0.35f, 0.45f, 0.84f, 0.35f, 0.015f, 0.025f, 1);
				b.Use(Swatch.Steel);
				b.Beam(V(0.2f, 0.8f, 0.1f), V(0.26f, 0.97f, 0.1f), 0.008f, 0.2f, front, 0.002f);
				b.Use(Surface.Furniture);
				b.Round(V(0.235f, 0.955f, 0.19f), V(0.25f, 0.98f, 0.34f), 0.016f, 0.016f, 6);
				// A ham, a string of sausages.
				b.Use(Swatch.Red);
				b.Limb(new[] { V(-0.28f, 0.92f, -0.1f), V(-0.14f, 0.92f, -0.05f), V(0.02f, 0.88f, 0.02f) }, new[] { 0.09f, 0.075f, 0.025f }, 9);
				b.Use(Surface.Bone);
				b.Round(V(0.02f, 0.88f, 0.02f), V(0.09f, 0.87f, 0.05f), 0.014f, 0.018f, 6);
				b.Use(Swatch.Clay);
				for (int i = 0; i < (b.Fine ? 6 : 3); i++) b.Ball(V(-0.33f + 0.09f * i, 0.86f, 0.24f + 0.03f * (i % 2)), V(0.045f, 0.02f, 0.02f), 7);
			});

			Indoor(list, FurniturePart.Loom, Facing.Any, "Loom", 1.7f, 1.8f, -0.75f, 0.75f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.85f, 0.75f })
				{
					foreach (float z in new[] { -0.75f, 0.65f }) b.Box(x, 0f, z, x + 0.1f, z < 0f ? 1.75f : 0.95f, z + 0.1f, 0.012f, 1, Faces.Bottom, true);
					b.Box(x, 0f, -0.05f, x + 0.1f, 1.8f, 0.05f, 0.012f, 1, Faces.Bottom, true);
					b.Box(x + 0.01f, 0.32f, -0.65f, x + 0.09f, 0.42f, 0.65f, 0.01f, 2, Faces.None, true);
					b.Box(x + 0.01f, 0.86f, -0.65f, x + 0.09f, 0.95f, 0.65f, 0.01f, 2, Faces.None, true);
					b.Box(x + 0.01f, 1.66f, -0.65f, x + 0.09f, 1.75f, 0.06f, 0.01f, 2, Faces.None, true);
				}
				b.Box(-0.85f, 1.72f, -0.06f, 0.85f, 1.82f, 0.06f, 0.012f, 0, Faces.None, true);
				b.Use(Surface.Furniture);
				b.Round(V(-0.8f, 0.9f, 0.7f), V(0.8f, 0.9f, 0.7f), 0.045f, 0.045f, 9);
				b.Round(V(-0.8f, 0.9f, -0.7f), V(0.8f, 0.9f, -0.7f), 0.07f, 0.07f, 9);
				b.Round(V(-0.8f, 0.5f, 0.45f), V(0.8f, 0.5f, 0.45f), 0.06f, 0.06f, 9);
				// The web in front of the reed, bare warp behind it.
				b.Use(Surface.Cloth);
				b.Box(-0.6f, 0.94f, 0.22f, 0.6f, 0.95f, 0.7f);
				b.Hexa(new[] { V(-0.6f, 0.5f, 0.505f), V(0.6f, 0.5f, 0.505f), V(-0.6f, 0.93f, 0.735f), V(0.6f, 0.93f, 0.735f), V(-0.6f, 0.5f, 0.515f), V(0.6f, 0.5f, 0.515f), V(-0.6f, 0.93f, 0.75f), V(0.6f, 0.93f, 0.75f) }, 0f);
				b.Use(Surface.ClothTrim);
				for (int i = 0; i < 3; i++) b.Box(-0.6f, 0.9505f, 0.3f + 0.13f * i, 0.6f, 0.9525f, 0.34f + 0.13f * i);
				b.Use(Swatch.Linen);
				int threads = b.Fine ? 30 : 10;
				for (int i = 0; i <= threads; i++)
				{
					float x = -0.59f + 1.18f * i / threads, open = i % 2 == 0 ? 0.05f : -0.05f;
					b.Beam(V(x, 0.945f, 0.22f), V(x, 0.95f + open, -0.12f), 0.004f, 0.004f, up, 0f);
					b.Beam(V(x, 0.95f + open, -0.12f), V(x, 0.96f, -0.68f), 0.004f, 0.004f, up, 0f);
				}
				// Two shafts with their heddles, the batten, treadles and cords.
				for (int s = 0; s < 2; s++)
				{
					float z = -0.1f - 0.1f * s, y = s == 0 ? 0.05f : -0.05f;
					Wood(b, -0.66f, 1.14f + y, z, 0.66f, 1.17f + y, z + 0.02f, 0, 0.003f);
					Wood(b, -0.66f, 0.74f + y, z, 0.66f, 0.77f + y, z + 0.02f, 0, 0.003f);
					b.Use(Swatch.Rope);
					for (int k = -1; k <= 1; k += 2) { b.Beam(V(k * 0.5f, 1.17f + y, z), V(k * 0.5f, 1.74f, -0.03f), 0.008f, 0.008f, front, 0f); b.Beam(V(k * 0.2f, 0.74f + y, z), V(0.12f * (s * 2 - 1), 0.14f, 0.1f), 0.006f, 0.006f, front, 0f); }
					if (b.Fine) for (int i = 0; i < 16; i++) b.Beam(V(-0.58f + 0.077f * i, 0.77f + y, z + 0.01f), V(-0.58f + 0.077f * i, 1.14f + y, z + 0.01f), 0.003f, 0.003f, front, 0f);
					Wood(b, 0.12f * (s * 2 - 1) - 0.035f, 0.1f, -0.5f, 0.12f * (s * 2 - 1) + 0.035f, 0.14f, 0.5f, 2, 0.006f);
				}
				foreach (float x in new[] { -0.7f, 0.66f }) Wood(b, x, 0.84f, 0.12f, x + 0.04f, 1.72f, 0.15f, 1, 0.005f);
				Wood(b, -0.7f, 0.82f, 0.1f, 0.7f, 0.9f, 0.17f, 0);
				Wood(b, -0.7f, 1.02f, 0.11f, 0.7f, 1.08f, 0.16f, 0);
				b.Use(Swatch.Straw);
				if (b.Fine) for (int i = 0; i < 24; i++) b.Beam(V(-0.6f + 0.052f * i, 0.9f, 0.135f), V(-0.6f + 0.052f * i, 1.02f, 0.135f), 0.004f, 0.01f, front, 0f);
				b.Use(Surface.Furniture);
				b.Tube(new[] { V(0.1f, 0.965f, 0.5f), V(0.22f, 0.968f, 0.48f), V(0.34f, 0.965f, 0.46f) }, 0.022f, 6, new[] { 0.2f, 1f, 0.2f });
			});
			Indoor(list, FurniturePart.SpinningWheel, Facing.Any, "Spinning Wheel", 1.1f, 1.15f, -0.25f, 0.25f, b =>
			{
				b.Use(Surface.Furniture);
				b.Hexa(new[] { V(-0.5f, 0.36f, -0.09f), V(0.45f, 0.46f, -0.09f), V(-0.5f, 0.42f, -0.09f), V(0.45f, 0.52f, -0.09f), V(-0.5f, 0.36f, 0.09f), V(0.45f, 0.46f, 0.09f), V(-0.5f, 0.42f, 0.09f), V(0.45f, 0.52f, 0.09f) }, 0.01f, 0);
				Turned(b, V(-0.46f, 0f, 0f), 0.38f, 0.025f);
				foreach (float z in new[] { -0.17f, 0.17f }) b.Round(V(0.45f, 0f, z), V(0.38f, 0.46f, z * 0.35f), 0.018f, 0.024f, 7);
				foreach (float z in new[] { -0.07f, 0.07f }) b.Round(V(0.18f, 0.47f, z), V(0.24f, 0.86f, z), 0.02f, 0.016f, 7);
				Vector3 hub = V(0.24f, 0.8f, 0f);
				var rim = new List<Vector3>();
				int round = b.Sides(24);
				for (int i = 0; i <= round; i++) { StructureMath.SinCos(360f * i / round, out float s, out float c); rim.Add(hub + V(s * 0.34f, c * 0.34f, 0f)); }
				b.Tube(rim, 0.024f, 5);
				b.Round(hub + V(0f, 0f, -0.1f), hub + V(0f, 0f, 0.1f), 0.03f, 0.03f, 8);
				for (int i = 0; i < (b.Fine ? 10 : 6); i++)
				{
					StructureMath.SinCos(360f * i / (b.Fine ? 10f : 6f), out float s, out float c);
					b.Round(hub + V(s * 0.03f, c * 0.03f, 0f), hub + V(s * 0.33f, c * 0.33f, 0f), 0.009f, 0.009f, 5, false);
				}
				// The flyer and its bobbin, the band, wool on the distaff, the treadle.
				foreach (float z in new[] { -0.08f, 0.08f }) b.Round(V(-0.34f, 0.42f, z), V(-0.34f, 0.78f, z), 0.014f, 0.012f, 6);
				b.Use(Swatch.Linen);
				b.Round(V(-0.34f, 0.7f, -0.05f), V(-0.34f, 0.7f, 0.05f), 0.035f, 0.035f, 8);
				b.Beam(V(-0.34f, 0.735f, 0f), hub + V(-0.02f, 0.36f, 0f), 0.005f, 0.005f, front, 0f);
				b.Beam(V(-0.34f, 0.665f, 0f), hub + V(-0.08f, -0.355f, 0f), 0.005f, 0.005f, front, 0f);
				b.Use(Surface.Furniture);
				b.Round(V(-0.46f, 0.4f, -0.05f), V(-0.5f, 1.02f, -0.05f), 0.013f, 0.011f, 6);
				b.Use(Swatch.Cream);
				b.Boulder(V(-0.5f, 1.08f, -0.05f), V(0.085f, 0.14f, 0.085f), 0.25f, 5);
				Wood(b, -0.2f, 0.09f, -0.13f, 0.3f, 0.12f, 0.1f, 0, 0.005f);
				b.Use(Swatch.Iron);
				b.Beam(V(0.05f, 0.12f, 0.1f), hub + V(0.02f, -0.05f, 0.11f), 0.008f, 0.008f, front, 0f);
			});
		}

		/// <summary>A balance with its two pans.</summary>
		private static void Balance(PieceBuilder b, Vector3 at)
		{
			b.Use(Swatch.Brass);
			b.Lathe(at, new[] { P(0f, 0f), P(0.07f, 0f), P(0.065f, 0.015f), P(0.015f, 0.03f), P(0.01f, 0.28f), P(0.018f, 0.3f), P(0f, 0.32f) }, 9);
			b.Beam(at + V(-0.15f, 0.3f, 0f), at + V(0.15f, 0.27f, 0f), 0.01f, 0.014f, up, 0.002f);
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 hook = at + V(k * 0.15f, 0.285f - 0.015f * k, 0f);
				for (int i = 0; i < 3; i++) b.Beam(hook, hook + V(0f, -0.17f, 0f) + Round(i * 120f, 0.055f), 0.003f, 0.003f, front, 0f);
				b.Lathe(hook + V(0f, -0.19f, 0f), new[] { P(0f, 0f), P(0.035f, 0.004f), P(0.06f, 0.02f), P(0.055f, 0.02f), P(0f, 0.008f) }, 10);
			}
		}

		/// <summary>What a jeweller lays out, from x to the right, on cloth at 0.85 m.</summary>
		private static void Goods(PieceBuilder b, float x)
		{
			b.Use(Swatch.Gold);
			Ring(b, V(x + 0.12f, 0.86f, 0f), 0.09f, 0.008f, 14);
			b.Use(Swatch.Red);
			b.Ball(V(x + 0.12f, 0.862f, 0.1f), V(0.016f, 0.016f, 0.016f), 6);
			b.Use(Swatch.Gold);
			for (int i = 0; i < 4; i++) Ring(b, V(x + 0.32f + 0.07f * (i % 2), 0.856f, -0.08f + 0.11f * (i / 2)), 0.018f, 0.005f, 8);
			b.Lathe(V(x + 0.62f, 0.85f, 0f), new[] { P(0.075f, 0f), P(0.08f, 0.05f), P(0.072f, 0.05f), P(0.068f, 0f) }, 14);
			for (int i = 0; i < 6; i++) b.Beam(V(x + 0.62f, 0.9f, 0f) + Round(i * 60f, 0.076f), V(x + 0.62f, 0.95f, 0f) + Round(i * 60f, 0.084f), 0.02f, 0.006f, Round(i * 60f, 1f), 0f);
			b.Use(Swatch.Steel);
			b.Beam(V(x + 0.86f, 0.856f, -0.16f), V(x + 0.9f, 0.856f, 0.14f), 0.03f, 0.008f, up, 0.002f);
			b.Use(Swatch.Gold);
			b.Beam(V(x + 0.83f, 0.857f, 0.06f), V(x + 0.96f, 0.857f, 0.04f), 0.014f, 0.012f, up, 0.002f);
			var gems = new[] { Swatch.Green, Swatch.Blue, Swatch.Red, Swatch.Purple };
			for (int i = 0; i < 6; i++) { b.Use(gems[i % 4]); b.Ball(V(x + 1.06f + 0.05f * (i % 3), 0.86f, -0.08f + 0.1f * (i / 3)), V(0.014f, 0.014f, 0.014f), 5); }
		}
	}
}
