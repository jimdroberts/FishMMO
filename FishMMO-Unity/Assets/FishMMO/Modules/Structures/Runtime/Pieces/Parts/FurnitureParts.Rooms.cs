using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Kitchens, wash rooms, cells, and the ways up that are not stairs.</summary>
	internal static partial class FurnitureParts
	{
		private static void AddRooms(List<BuiltinPiece> list)
		{
			// Every hearth: the breast stands out from the wall, the fire lies in it on an iron grate.
			void FireIn(PieceBuilder b, float half, float z, float size)
			{
				b.Use(Swatch.Soot);
				b.Box(-half, 0.05f, z - 0.24f, half, 0.09f, z + 0.2f, 0.01f);
				b.Use(Surface.Log);
				for (int i = 0; i < 3; i++) b.Round(V(-half * 0.8f + 0.04f * i, 0.17f + 0.035f * i, z - 0.12f + 0.1f * i), V(half * 0.8f - 0.05f * i, 0.18f + 0.03f * (2 - i), z - 0.08f + 0.08f * i), 0.055f, 0.045f, 7);
				b.Use(Swatch.Ember);
				for (int i = 0; i < (b.Fine ? 7 : 3); i++) b.Boulder(V(-half * 0.6f + half * 0.2f * i, 0.11f, z + 0.02f * (i % 3)), V(0.07f, 0.045f, 0.06f), 0.4f, 2);
				b.Use(Swatch.Iron);
				if (b.Fine) for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * half * 0.7f, 0.12f, z - 0.2f), V(k * half * 0.7f, 0.12f, z + 0.16f), 0.025f, 0.025f, up, 0.004f);
					b.Round(V(k * half * 0.7f, 0f, z + 0.17f), V(k * half * 0.7f, 0.38f, z + 0.17f), 0.014f, 0.012f, 6);
					b.Ball(V(k * half * 0.7f, 0.4f, z + 0.17f), V(0.026f, 0.03f, 0.026f), 7);
				}
				for (int i = 0; i < 4; i++) BuiltinPieces.Flame(b, V(-half * 0.45f + half * 0.3f * i, 0.17f, z - 0.03f + 0.03f * (i % 2)), size * (0.8f + 0.2f * (i % 2)), size * (2.8f + 1.1f * (i * 3 % 4)));
				b.Mark(MarkKind.Fire, V(0f, 0.55f, z + 0.25f), 1.4f);
			}
			void Breast(PieceBuilder b, Surface wall, float half, float open, float head, float deep, bool arch)
			{
				b.Use(wall);
				b.Box(-half, 0f, 0f, -open, head, deep, 0.012f, -1, Faces.Bottom);
				b.Box(open, 0f, 0f, half, head, deep, 0.012f, -1, Faces.Bottom);
				b.Use(Swatch.Soot);
				b.Box(-open, 0f, 0f, open, head, 0.05f);
				b.Box(-open - 0.001f, 0.03f, 0.05f, -open + 0.012f, head, deep - 0.05f);
				b.Box(open - 0.012f, 0.03f, 0.05f, open + 0.001f, head, deep - 0.05f);
				b.Use(Surface.Flagstone);
				b.Box(-half - 0.05f, 0f, 0f, half + 0.05f, 0.055f, deep + 0.35f, 0.012f, -1, Faces.Bottom);
			}
			Indoor(list, FurniturePart.Fireplace, Facing.Stone, "Stone Hearth", 2f, 2.7f, 0f, 0.6f, b =>
			{
				Breast(b, Surface.Stone, 1f, 0.6f, 1f, 0.6f, true);
				b.Use(Surface.StoneTrim);
				b.ArchStones(0.6f, 0.75f, 0.27f, 0.2f, 0.5f, 0.64f, b.Fine ? 9 : 5);
				b.Use(Surface.Stone);
				b.ArchedWall(-0.78f, 0.78f, 1.25f, 0.6f, 0.75f, 0.27f, 0.05f, 0.6f);
				b.Box(-1f, 1f, 0f, -0.78f, 1.25f, 0.6f, 0f);
				b.Box(0.78f, 1f, 0f, 1f, 1.25f, 0.6f, 0f);
				b.Use(Surface.Timber);
				b.Box(-1.12f, 1.25f, 0f, 1.12f, 1.4f, 0.74f, 0.02f, 0, Faces.None, true);
				b.Use(Surface.Stone);
				b.Hexa(new[] { V(-0.9f, 1.4f, 0f), V(0.9f, 1.4f, 0f), V(-0.55f, 2.75f, 0f), V(0.55f, 2.75f, 0f), V(-0.9f, 1.4f, 0.55f), V(0.9f, 1.4f, 0.55f), V(-0.55f, 2.75f, 0.34f), V(0.55f, 2.75f, 0.34f) }, 0.012f);
				FireIn(b, 0.55f, 0.32f, 0.11f);
				Candle(b, V(-0.85f, 1.4f, 0.6f), 0.13f);
				Candle(b, V(0.88f, 1.4f, 0.62f), 0.18f);
				Jar(b, V(0.6f, 1.4f, 0.65f), 0.055f, Swatch.Clay);
				b.Use(Swatch.Steel);
				if (b.Fine) b.Lathe(V(-0.35f, 1.42f, 0.66f), new[] { P(0f, 0f), P(0.05f, 0f), P(0.04f, 0.02f), P(0.012f, 0.05f), P(0.05f, 0.1f), P(0.045f, 0.16f), P(0f, 0.12f) }, 9);
			});
			Indoor(list, FurniturePart.Fireplace, Facing.Brick, "Brick Hearth", 1.7f, 2.7f, 0f, 0.5f, b =>
			{
				Breast(b, Surface.Brick, 0.85f, 0.5f, 0.92f, 0.5f, false);
				b.Use(Surface.Timber);
				b.Box(-0.85f, 0.92f, 0f, 0.85f, 1.12f, 0.54f, 0.02f, 0, Faces.None, true);
				b.Use(Surface.Brick);
				b.Box(-0.7f, 1.12f, 0f, 0.7f, 2.75f, 0.4f, 0.01f);
				Wood(b, -0.92f, 1.12f, 0f, 0.92f, 1.17f, 0.62f, 0, 0.015f);
				FireIn(b, 0.45f, 0.27f, 0.09f);
				for (int i = 0; i < 4; i++) Plate(b, V(-0.6f + 0.4f * i, 1.17f, 0.52f), 0.08f, i % 2 == 0 ? Swatch.Cream : Swatch.Blue);
				b.Use(Swatch.Iron);
				b.Round(V(0.92f, 0.03f, 0.6f), V(0.92f, 0.75f, 0.56f), 0.01f, 0.01f, 5);
				b.Round(V(0.98f, 0.03f, 0.55f), V(0.96f, 0.7f, 0.54f), 0.01f, 0.01f, 5);
			});
			Indoor(list, FurniturePart.Fireplace, Facing.Marble, "Marble Chimneypiece", 1.9f, 1.4f, 0f, 0.5f, b =>
			{
				Breast(b, Surface.Marble, 0.85f, 0.52f, 1f, 0.42f, false);
				b.Use(Surface.Marble);
				b.Box(-0.85f, 1f, 0f, 0.85f, 1.22f, 0.42f, 0.01f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Lathe(V(k * 0.69f, 0.06f, 0.47f), new[] { P(0.1f, 0f), P(0.1f, 0.05f), P(0.07f, 0.09f), P(0.062f, 0.82f), P(0.09f, 0.88f), P(0.1f, 0.95f), P(0f, 1.02f) }, 12);
				}
				b.Box(-0.92f, 1.2f, 0f, 0.92f, 1.28f, 0.6f, 0.018f);
				b.Box(-0.97f, 1.28f, 0f, 0.97f, 1.33f, 0.66f, 0.015f);
				b.Use(Swatch.Gold);
				b.Extrude(Disc(0f, 1.1f, 0.075f, 12), 0.42f, 0.445f, 0.008f, -1, false);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.09f, 1.09f, 0.425f), V(k * 0.25f, 1.05f, 0.43f), V(k * 0.42f, 1.13f, 0.425f) }, 0.017f, 5, new[] { 1.2f, 1f, 0.3f });
				FireIn(b, 0.47f, 0.25f, 0.09f);
				Candle(b, V(-0.8f, 1.33f, 0.4f), 0.2f);
				Candle(b, V(0.8f, 1.33f, 0.4f), 0.2f);
				b.Use(Swatch.Brass);
				b.Box(-0.13f, 1.33f, 0.3f, 0.13f, 1.37f, 0.5f, 0.01f);
				b.Box(-0.1f, 1.37f, 0.33f, 0.1f, 1.56f, 0.47f, 0.02f);
				b.Lathe(V(0f, 1.56f, 0.4f), new[] { P(0.09f, 0f), P(0.05f, 0.05f), P(0.02f, 0.06f), P(0f, 0.1f) }, 9);
				b.Use(Swatch.Cream);
				b.Extrude(Disc(0f, 1.465f, 0.065f, 12), 0.46f, 0.474f, 0f, -1, false);
				b.Use(Swatch.Soot);
				b.Beam(V(0f, 1.465f, 0.476f), V(0f, 1.51f, 0.476f), 0.007f, 0.003f, front, 0f);
				b.Beam(V(0f, 1.465f, 0.476f), V(0.03f, 1.45f, 0.476f), 0.007f, 0.003f, front, 0f);
			});
			Indoor(list, FurniturePart.Fireplace, Facing.Adobe, "Corner Kiva", 1.2f, 2.4f, 0f, 0.65f, b =>
			{
				// Clay built up by hand to a bulb and a flue that leans on the wall.
				b.Use(Surface.Adobe);
				var rings = new List<Vector3[]>();
				float[] ys = { 0.32f, 0.8f, 1.02f, 1.25f, 1.6f, 2.1f, 2.75f }, rs = { 0.62f, 0.6f, 0.58f, 0.48f, 0.3f, 0.23f, 0.21f };
				for (int i = 2; i < ys.Length; i++)
				{
					var ring = new Vector3[9];
					for (int k = 0; k < 9; k++) ring[k] = Round(-90f + 22.5f * k, rs[i], ys[i]);
					rings.Add(ring);
				}
				b.Loft(rings, true, true, 60f);
				b.RingSlab(0.62f, 0.42f, -90f, -38f, 0f, 1.03f);
				b.RingSlab(0.62f, 0.42f, 38f, 90f, 0f, 1.03f);
				b.Use(Surface.Adobe);
				for (int i = 0; i < 3; i++) b.RingSlab(0.615f, 0.42f, -38f + 25.34f * i, -12.66f + 25.34f * i, i == 1 ? 0.86f : 0.74f, 1.03f);
				b.Use(Swatch.Soot);
				b.Box(-0.42f, 0.02f, 0f, 0.42f, 1.02f, 0.02f);
				b.Use(Surface.Adobe);
				b.Lathe(Vector3.zero, new[] { P(0.95f, 0f), P(0.92f, 0.09f), P(0f, 0.1f) }, 12, -90f, 90f);
				b.Push(V(0f, 0.05f, 0f));
				b.Use(Surface.Log);
				for (int i = 0; i < 4; i++) b.Round(Round(-60f + 40f * i, 0.3f, 0.06f), V(0f, 0.55f, 0.06f), 0.035f, 0.025f, 6);
				b.Use(Swatch.Ember);
				for (int i = 0; i < 5; i++) b.Boulder(V(-0.16f + 0.08f * i, 0.08f, 0.24f), V(0.06f, 0.04f, 0.05f), 0.4f, 2);
				for (int i = 0; i < 3; i++) BuiltinPieces.Flame(b, V(-0.1f + 0.1f * i, 0.12f, 0.2f), 0.08f, 0.3f + 0.1f * (i % 2));
				b.Mark(MarkKind.Fire, V(0f, 0.45f, 0.4f), 1.2f);
				b.Pop();
			});

			Indoor(list, FurniturePart.Oven, Facing.Brick, "Baker's Oven", 1.8f, 1.9f, 0f, 1.3f, b =>
			{
				b.Use(Surface.Brick);
				b.Box(-0.9f, 0f, 0.02f, -0.35f, 0.85f, 1.25f, 0.01f, -1, Faces.Bottom);
				b.Box(0.35f, 0f, 0.02f, 0.9f, 0.85f, 1.25f, 0.01f, -1, Faces.Bottom);
				b.Box(-0.35f, 0f, 0.02f, 0.35f, 0.85f, 0.5f, 0f, -1, Faces.Bottom);
				b.Use(Surface.Log);
				for (int i = 0; i < 7; i++) b.Round(V(-0.24f + 0.12f * (i % 4) + 0.06f * (i / 4), 0.07f + 0.1f * (i / 4), 0.5f), V(-0.24f + 0.12f * (i % 4) + 0.06f * (i / 4), 0.07f + 0.1f * (i / 4), 1.15f), 0.055f, 0.055f, 7);
				b.Use(Surface.StoneTrim);
				b.Box(-0.95f, 0.85f, 0f, 0.95f, 0.95f, 1.32f, 0.015f);
				b.Use(Surface.Adobe);
				b.Lathe(V(0f, 0.95f, 0.67f), new[] { P(0.64f, 0f), P(0.63f, 0.25f), P(0.5f, 0.52f), P(0.28f, 0.68f), P(0f, 0.73f) }, 18, 0f, 360f, 60f);
				b.Use(Surface.Brick);
				b.ArchStones(0.24f, 1.16f, 0.17f, 0.13f, 1.12f, 1.32f, 9);
				b.Box(-0.37f, 0.95f, 1.1f, -0.24f, 1.18f, 1.32f, 0.006f);
				b.Box(0.24f, 0.95f, 1.1f, 0.37f, 1.18f, 1.32f, 0.006f);
				b.Use(Swatch.Soot);
				b.Extrude(new[] { P(-0.24f, 0.95f), P(0.24f, 0.95f), P(0.24f, 1.16f), P(0.16f, 1.28f), P(0f, 1.33f), P(-0.16f, 1.28f), P(-0.24f, 1.16f) }, 1.0f, 1.24f, 0f, -1, false);
				b.Use(Swatch.Ember);
				b.Extrude(new[] { P(-0.18f, 0.97f), P(0.18f, 0.97f), P(0.15f, 1.1f), P(0.05f, 1.06f), P(-0.06f, 1.13f), P(-0.15f, 1.07f) }, 1.2f, 1.246f, 0f, -1, false);
				b.Use(Surface.Brick);
				b.Box(-0.2f, 1.55f, 0.06f, 0.2f, 2.75f, 0.42f, 0.01f);
				Loaf(b, V(-0.65f, 0.95f, 1.18f), 20f, 1.1f);
				Loaf(b, V(0.62f, 0.95f, 1.2f), 0f, 1.1f);
				// The peel leans at the side.
				b.Use(Surface.Furniture);
				b.Round(V(0.97f, 0.02f, 1.3f), V(0.95f, 1.35f, 0.75f), 0.016f, 0.016f, 6);
				b.Push(V(0.945f, 1.5f, 0.69f), new Vector3(-22f, 90f, 0f));
				b.Box(-0.13f, -0.2f, -0.008f, 0.13f, 0.2f, 0.008f, 0.006f, 1);
				b.Pop();
				b.Mark(MarkKind.Fire, V(0f, 1.15f, 1.45f), 0.9f);
			});
			Indoor(list, FurniturePart.Oven, Facing.Metal, "Iron Range", 1.5f, 0.9f, 0f, 0.7f, b =>
			{
				b.Use(Swatch.Iron);
				b.Box(-0.75f, 0.12f, 0.02f, 0.75f, 0.84f, 0.64f, 0.015f);
				b.Box(-0.79f, 0.84f, 0f, 0.79f, 0.89f, 0.7f, 0.012f);
				foreach (float x in new[] { -0.7f, 0.62f }) foreach (float z in new[] { 0.06f, 0.54f }) b.Box(x, 0f, z, x + 0.08f, 0.13f, z + 0.08f, 0.01f);
				b.Box(-0.7f, 0.2f, 0.63f, -0.22f, 0.76f, 0.665f, 0.012f);
				b.Box(0.22f, 0.2f, 0.63f, 0.7f, 0.76f, 0.665f, 0.012f);
				b.Round(V(0.45f, 0.88f, 0.16f), V(0.45f, 2.75f, 0.16f), 0.075f, 0.075f, 11);
				b.Use(Swatch.Ember);
				b.Box(-0.17f, 0.45f, 0.62f, 0.17f, 0.74f, 0.65f);
				b.Use(Swatch.Iron);
				for (int i = 0; i < 5; i++) b.Beam(V(-0.17f, 0.48f + 0.06f * i, 0.66f), V(0.17f, 0.48f + 0.06f * i, 0.66f), 0.016f, 0.016f, up, 0f);
				b.Use(Swatch.Brass);
				b.Round(V(-0.7f, 0.8f, 0.74f), V(0.7f, 0.8f, 0.74f), 0.013f, 0.013f, 7);
				foreach (float x in new[] { -0.66f, 0.66f }) b.Round(V(x, 0.8f, 0.63f), V(x, 0.8f, 0.74f), 0.01f, 0.01f, 6);
				foreach (float x in new[] { -0.28f, 0.28f }) b.Ball(V(x, 0.48f, 0.68f), V(0.022f, 0.022f, 0.02f), 7);
				// A kettle and a pan.
				b.Lathe(V(-0.42f, 0.89f, 0.32f), new[] { P(0f, 0f), P(0.13f, 0f), P(0.145f, 0.07f), P(0.09f, 0.17f), P(0.03f, 0.19f), P(0.025f, 0.215f), P(0f, 0.225f) }, 13);
				b.Tube(new[] { V(-0.3f, 0.95f, 0.32f), V(-0.22f, 1f, 0.32f), V(-0.19f, 1.07f, 0.32f) }, 0.02f, 6, new[] { 1.3f, 0.9f, 0.6f });
				b.Push(V(-0.42f, 1.02f, 0.32f));
				b.Tube(Arc(Vector3.zero, 0.11f, -80f, 80f, 7), 0.008f, 5);
				b.Pop();
				Bowl(b, V(0.08f, 0.89f, 0.3f), 0.14f, Swatch.Steel, Swatch.Bread);
				b.Use(Swatch.Steel);
				b.Round(V(0.2f, 0.98f, 0.33f), V(0.42f, 1f, 0.45f), 0.012f, 0.014f, 6);
				b.Mark(MarkKind.Fire, V(0f, 0.6f, 0.85f), 0.7f);
			});
			Indoor(list, FurniturePart.PotRack, Facing.Any, "Pot Rack", 0f, 0f, 0f, 0f, b =>
			{
				// On the wall 1.9 m up: pans by their handles, ladles, a string of onions.
				b.Use(Swatch.Iron);
				b.Beam(V(-0.7f, 1.95f, 0.07f), V(0.7f, 1.95f, 0.07f), 0.03f, 0.012f, up, 0.003f);
				foreach (float x in new[] { -0.55f, 0.55f }) b.Beam(V(x, 1.95f, 0f), V(x, 1.95f, 0.07f), 0.025f, 0.02f, up, 0f);
				for (int i = 0; i < 6; i++)
				{
					float x = -0.6f + 0.24f * i;
					b.Use(Swatch.Iron);
					b.Tube(new[] { V(x, 1.96f, 0.075f), V(x, 1.92f, 0.1f), V(x, 1.88f, 0.075f) }, 0.006f, 4);
					if (i < 3)
					{
						float r = 0.13f - 0.022f * i;
						b.Beam(V(x, 1.9f, 0.075f), V(x, 1.66f, 0.06f), 0.025f, 0.008f, front, 0f);
						b.Use(i == 1 ? Swatch.Iron : Swatch.Brass);
						b.Push(V(x, 1.66f - r, 0.02f), new Vector3(90f, 0f, 0f));
						b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(r * 0.85f, 0f), P(r, 0.06f), P(r * 0.94f, 0.06f), P(r * 0.8f, 0.012f), P(0f, 0.012f) }, 14);
						b.Pop();
					}
					else if (i < 5)
					{
						b.Use(Swatch.Steel);
						b.Round(V(x, 1.9f, 0.075f), V(x, 1.58f, 0.06f), 0.007f, 0.007f, 5);
						b.Ball(V(x, 1.55f, 0.075f), V(0.045f, 0.045f, 0.035f), 8);
					}
					else for (int k = 0; k < (b.Fine ? 9 : 4); k++) { b.Use(k % 3 == 0 ? Swatch.FlowerWhite : Swatch.Clay); b.Ball(V(x + 0.03f * (k % 2 * 2 - 1), 1.84f - 0.045f * k, 0.07f + 0.01f * (k % 3)), V(0.036f, 0.036f, 0.034f), 7); }
				}
			});
			Indoor(list, FurniturePart.KitchenBench, Facing.Any, "Kitchen Bench", 1.6f, 0.9f, 0f, 0.65f, b =>
			{
				Wood(b, -0.8f, 0.82f, 0f, 0.8f, 0.88f, 0.68f, 0, 0.015f);
				foreach (float x in new[] { -0.78f, -0.02f, 0.72f }) Wood(b, x, 0f, 0.02f, x + 0.06f, 0.82f, 0.62f, 1);
				Wood(b, -0.72f, 0.4f, 0.02f, 0.72f, 0.43f, 0.6f, 0);
				Wood(b, -0.72f, 0.08f, 0.02f, 0.72f, 0.11f, 0.6f, 0);
				Jar(b, V(-0.55f, 0.11f, 0.3f), 0.13f, Swatch.Clay);
				Jar(b, V(-0.24f, 0.11f, 0.33f), 0.11f, Swatch.Cream);
				for (int i = 0; i < 5; i++) Plate(b, V(0.35f, 0.43f + 0.02f * i, 0.32f), 0.14f, Swatch.Cream);
				Bowl(b, V(-0.4f, 0.43f, 0.32f), 0.16f, Swatch.Clay, Swatch.FlowerWhite);
				b.Use(Swatch.Sack);
				b.Boulder(V(0.4f, 0.26f, 0.32f), V(0.2f, 0.16f, 0.17f), 0.15f, 5);
				Bowl(b, V(-0.55f, 0.88f, 0.3f), 0.13f, Swatch.Cream, Swatch.Bread);
				b.Use(Swatch.FlowerWhite);
				b.Lathe(V(0f, 0.88f, 0.36f), new[] { P(0.22f, 0f), P(0f, 0.004f) }, 11);
				b.Use(Swatch.Bread);
				b.Boulder(V(-0.03f, 0.91f, 0.36f), V(0.12f, 0.045f, 0.1f), 0.2f, 4);
				b.Use(Surface.Furniture);
				b.Round(V(0.14f, 0.915f, 0.22f), V(0.24f, 0.915f, 0.52f), 0.03f, 0.03f, 9);
				b.Use(Swatch.Apple);
				for (int i = 0; i < 3; i++) b.Ball(V(0.5f + 0.09f * i, 0.92f, 0.22f + 0.05f * (i % 2)), V(0.045f, 0.042f, 0.045f), 7);
				b.Use(Swatch.Leaf);
				b.Boulder(V(0.6f, 0.95f, 0.45f), V(0.1f, 0.08f, 0.1f), 0.35f, 4);
			});

			Indoor(list, FurniturePart.Bathtub, Facing.Timber, "Wooden Tub", 1.5f, 0.7f, -0.45f, 0.45f, b =>
			{
				Tub(b, Surface.Planks, 0.75f, 0.45f, 0.66f, true);
				Bucket(b, V(0.62f, 0f, 0.55f));
			});
			Indoor(list, FurniturePart.Bathtub, Facing.Metal, "Copper Tub", 1.6f, 0.75f, -0.42f, 0.42f, b =>
			{
				Tub(b, Surface.Gilded, 0.8f, 0.4f, 0.68f, false);
				b.Use(Swatch.Linen);
				b.Cloth((u, v) => V(-0.35f + 0.4f * u, 0.7f - 0.5f * Math.Abs(v - 0.35f) * 1.3f, 0.3f + 0.17f * v + 0.012f * (float)Math.Sin(u * 14f)), 6, 6);
			});
			Indoor(list, FurniturePart.Bathtub, Facing.Marble, "Marble Bath", 1.9f, 0.7f, -0.55f, 0.55f, b =>
			{
				b.Use(Surface.Marble);
				b.Box(-1.05f, 0f, -0.65f, 1.05f, 0.14f, 0.65f, 0.015f, -1, Faces.Bottom);
				Tub(b, Surface.Marble, 0.92f, 0.52f, 0.72f, false, 0.12f);
				b.Use(Swatch.Gold);
				b.Tube(new[] { V(0.98f, 0.12f, 0f), V(1f, 0.95f, 0f), V(0.9f, 1.05f, 0f), V(0.74f, 0.98f, 0f), V(0.72f, 0.9f, 0f) }, 0.026f, 7);
			});

			Indoor(list, FurniturePart.Washstand, Facing.Any, "Washstand", 0.8f, 0.85f, 0f, 0.45f, b =>
			{
				Legs(b, -0.38f, 0.02f, 0.38f, 0.44f, 0.78f, 0.05f);
				Wood(b, -0.41f, 0.78f, 0f, 0.41f, 0.82f, 0.47f, 0);
				Wood(b, -0.41f, 0.82f, 0f, 0.41f, 1.02f, 0.025f, 0);
				Wood(b, -0.36f, 0.2f, 0.05f, 0.36f, 0.225f, 0.41f, 0);
				Bowl(b, V(-0.08f, 0.82f, 0.25f), 0.18f, Swatch.FlowerWhite, Swatch.Water);
				b.Use(Swatch.FlowerWhite);
				b.Lathe(V(0.25f, 0.82f, 0.2f), new[] { P(0f, 0f), P(0.06f, 0f), P(0.09f, 0.08f), P(0.045f, 0.2f), P(0.065f, 0.26f), P(0.055f, 0.26f), P(0.035f, 0.2f) }, 12);
				b.Tube(new[] { V(0.3f, 1.05f, 0.2f), V(0.38f, 1.04f, 0.2f), V(0.36f, 0.92f, 0.2f) }, 0.01f, 5);
				b.Use(Swatch.Blue);
				b.Lathe(V(0.25f, 0.9f, 0.2f), new[] { P(0.086f, 0f), P(0.093f, 0.01f), P(0.082f, 0.025f) }, 12);
				b.Use(Swatch.Linen);
				b.Box(-0.44f, 0.35f, 0.12f, -0.425f, 0.76f, 0.36f, 0.005f);
				b.Box(-0.44f, 0.75f, 0.12f, -0.36f, 0.77f, 0.36f, 0.005f);
				b.Use(Swatch.Clay);
				b.Lathe(V(0.05f, 0.225f, 0.24f), new[] { P(0f, 0f), P(0.1f, 0f), P(0.15f, 0.14f), P(0.17f, 0.15f), P(0.14f, 0.15f), P(0.1f, 0.03f), P(0f, 0.03f) }, 11);
			});

			// ── Ways up ──

			list.Add(FurniturePart.Ladder, Facing.Any, "Ladder", b =>
			{
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.22f, 0f, 0.75f), V(k * 0.2f, 3.2f, 0.05f), 0.05f, 0.08f, front, 0.012f);
				if (b.Middling) for (int i = 0; i < 10; i++) { float t = 0.07f + 0.095f * i; b.Round(V(-0.24f, 3.2f * t, 0.75f - 0.7f * t), V(0.24f, 3.2f * t, 0.75f - 0.7f * t), 0.02f, 0.02f, 6); }
				b.SolidBetween(-0.25f, 0f, 0.3f, 0.25f, 1.6f, 0.75f);
			});
			list.Add(FurniturePart.Ladder, Facing.Bamboo, "Bamboo Ladder", b =>
			{
				b.Use(Surface.Bamboo);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.24f, 0f, 0.75f), V(k * 0.19f, 3.35f, 0.02f), 0.035f, 0.028f, 7);
				if (b.Middling) for (int i = 0; i < 9; i++)
				{
					float t = 0.08f + 0.1f * i, y = 3.35f * t, z = 0.75f - 0.73f * t;
					b.Use(Surface.Bamboo);
					b.Round(V(-0.3f, y, z + 0.03f), V(0.3f, y, z + 0.03f), 0.018f, 0.018f, 6);
					b.Use(Swatch.Rope);
					if (b.Fine) for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.225f - 0.03f, y, z + 0.015f), V(k * 0.225f + 0.03f, y, z + 0.015f), 0.042f, 0.042f, 6);
				}
				b.SolidBetween(-0.25f, 0f, 0.3f, 0.25f, 1.6f, 0.75f);
			});
			Indoor(list, FurniturePart.RopeLadder, Facing.Any, "Rope Ladder", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Rope);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.17f, 0f, 0f), V(k * 0.19f, -1.2f, 0.02f), V(k * 0.18f, -2.2f, -0.01f), V(k * 0.19f, -3f, 0f) }, 0.015f, 5);
				b.Tube(new[] { V(-0.17f, 0f, 0f), V(0f, 0.09f, 0f), V(0.17f, 0f, 0f) }, 0.015f, 5);
				for (int i = 0; i < 9; i++)
				{
					float y = -0.25f - 0.33f * i, tilt = 0.012f * (i * 5 % 3 - 1);
					b.Use(Surface.Timber);
					b.Round(V(-0.23f, y + tilt, 0.008f), V(0.23f, y - tilt, 0.008f), 0.019f, 0.019f, 6);
					b.Use(Swatch.Rope);
					if (b.Fine) for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.185f, y - 0.03f, 0.01f), V(0.026f, 0.026f, 0.026f), 6);
				}
			});
			Indoor(list, FurniturePart.ClimbRope, Facing.Any, "Climbing Rope", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Rope);
				b.Tube(new[] { V(0f, 0f, 0f), V(0.01f, -1f, 0.005f), V(-0.01f, -2f, 0f), V(0f, -3f, 0.01f) }, 0.021f, 6);
				for (int i = 0; i < 7; i++) b.Ball(V(0f, -0.35f - 0.4f * i, 0f), V(0.045f, 0.05f, 0.045f), 7);
				b.Ball(V(0f, -2.97f, 0.01f), V(0.05f, 0.04f, 0.05f), 7);
			});
			Indoor(list, FurniturePart.ClimbRope, Facing.Cloth, "Rope With Loops", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Rope);
				b.Tube(new[] { V(0f, 0f, 0f), V(-0.01f, -1.5f, 0f), V(0f, -3f, 0.01f) }, 0.021f, 6);
				for (int i = 0; i < 7; i++)
				{
					float y = -0.35f - 0.4f * i, k = i % 2 * 2 - 1;
					b.Ball(V(0f, y, 0f), V(0.034f, 0.034f, 0.034f), 6);
					b.Tube(new[] { V(0f, y, 0f), V(k * 0.09f, y - 0.05f, 0f), V(k * 0.12f, y - 0.17f, 0f), V(k * 0.03f, y - 0.19f, 0f), V(0f, y - 0.02f, 0f) }, 0.013f, 5);
				}
			});

			// ── Doors ──

			void Leaf(PieceBuilder b, bool ends)
			{
				b.SolidBetween(0f, 0f, -0.05f, 1f, 2f, 0.05f);
				b.Use(Surface.Timber);
				if (!b.Middling) { b.Box(0f, 0.01f, -0.025f, 1f, 2f, 0.025f, 0f, 1, Faces.None, true); return; }
				for (int i = 0; i < 6; i++) b.Box(0.004f + i / 6f, 0.01f, -0.025f, (i + 1) / 6f - 0.002f, 2f, 0.025f, 0.006f, 1, Faces.None, true);
				b.Use(Swatch.Iron);
				for (int i = 0; i < 2; i++) for (int k = -1; k <= 1; k += 2)
				{
					float y = 0.32f + 1.3f * i;
					b.Extrude(new[] { P(-0.02f, y), P(0.7f, y + 0.02f), P(0.82f, y + 0.035f), P(0.7f, y + 0.05f), P(-0.02f, y + 0.07f) }, k > 0 ? 0.024f : -0.034f, k > 0 ? 0.034f : -0.024f, 0.003f);
				}
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(0.87f, 0.98f, k * 0.04f));
					Hoop(b, Vector3.zero, 0.06f, 0.011f, 10);
					b.Ball(V(0f, 0.06f, 0f), V(0.025f, 0.025f, 0.02f), 7);
					b.Pop();
				}
			}
			list.Add(FurniturePart.DoorLeaf, Facing.Timber, "Ledged Door Leaf", b =>
			{
				Leaf(b, true);
				if (!b.Middling) return;
				b.Use(Surface.Timber);
				foreach (float y in new[] { 0.2f, 0.94f, 1.72f }) b.Box(0.05f, y, -0.05f, 0.95f, y + 0.12f, -0.024f, 0.008f, 0, Faces.None, true);
				b.Beam(V(0.1f, 0.34f, -0.038f), V(0.88f, 0.92f, -0.038f), 0.1f, 0.024f, front, 0.006f);
				b.Beam(V(0.1f, 1.08f, -0.038f), V(0.88f, 1.7f, -0.038f), 0.1f, 0.024f, front, 0.006f);
			});
			list.Add(FurniturePart.DoorLeaf, Facing.Board, "Studded Door Leaf", b =>
			{
				Leaf(b, true);
				if (!b.Fine) return;
				b.Use(Swatch.Iron);
				for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 5; i++) for (int n = 0; n < 6; n++) b.Stud(V(0.085f + n / 6f, 0.13f + 0.44f * i, k * 0.025f), 0.02f, k);
			});
			list.Add(FurniturePart.DoorLeaf, Facing.Metal, "Iron Door Leaf", b =>
			{
				Leaf(b, true);
				if (!b.Middling) return;
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2)
				{
					float a = k > 0 ? 0.02f : -0.03f, c = k > 0 ? 0.03f : -0.02f;
					foreach (float y in new[] { 0.02f, 0.5f, 1.06f, 1.88f }) b.Box(0f, y, a, 1f, y + 0.1f, c, 0.004f);
					foreach (float x in new[] { 0f, 0.92f }) b.Box(x, 0.02f, a, x + 0.08f, 1.98f, c, 0.004f);
				}
				// A hatch with bars to look through.
				b.Use(Swatch.Soot);
				b.Box(0.34f, 1.42f, -0.028f, 0.66f, 1.66f, 0.028f);
				b.Use(Swatch.Iron);
				for (int i = 0; i < 4; i++) b.Round(V(0.38f + 0.08f * i, 1.4f, 0.032f), V(0.38f + 0.08f * i, 1.68f, 0.032f), 0.01f, 0.01f, 5);
				if (b.Fine) for (int n = 0; n < 7; n++) foreach (float y in new[] { 0.07f, 0.55f, 1.11f, 1.93f }) b.Stud(V(0.05f + 0.15f * n, y, 0.03f), 0.014f, 1);
			});

			// ── Cells ──

			Indoor(list, FurniturePart.Cage, Facing.Metal, "Hanging Cage", 0f, 0f, 0f, 0f, b =>
			{
				// The pivot is its ring; the floor hangs 2 m below.
				b.Use(Swatch.Iron);
				Hoop(b, V(0f, -0.05f, 0f), 0.05f, 0.014f, 10);
				foreach (float y in new[] { -0.45f, -1.15f, -1.95f }) b.Lathe(V(0f, y, 0f), new[] { P(0.385f, 0f), P(0.415f, 0f), P(0.415f, 0.045f), P(0.385f, 0.045f), P(0.385f, 0f) }, 16);
				int bars = b.Fine ? 14 : 8;
				for (int i = 0; i < bars; i++) b.Tube(new[] { V(0f, -0.1f, 0f), Round(i * 360f / bars, 0.25f, -0.22f), Round(i * 360f / bars, 0.4f, -0.45f), Round(i * 360f / bars, 0.4f, -1.95f) }, 0.011f, 4);
				b.Lathe(V(0f, -2f, 0f), new[] { P(0f, 0f), P(0.41f, 0.01f), P(0.41f, 0.05f), P(0f, 0.05f) }, 16);
				b.Use(Swatch.Straw);
				if (b.Fine) for (int i = 0; i < 12; i++) b.Beam(Round(i * 137f, 0.09f * (float)Math.Sqrt(i), -1.945f), Round(i * 137f + 70f, 0.32f, -1.935f), 0.012f, 0.006f, up, 0f);
			});
			Indoor(list, FurniturePart.Cage, Facing.Timber, "Beast Cage", 1.6f, 1.4f, -0.6f, 0.6f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float y in new[] { 0f, 1.3f }) b.Box(-0.8f, y, -0.6f, 0.8f, y + 0.1f, 0.6f, 0.012f, 0, Faces.None, true);
				foreach (float x in new[] { -0.8f, 0.7f }) foreach (float z in new[] { -0.6f, 0.5f }) b.Box(x, 0.1f, z, x + 0.1f, 1.3f, z + 0.1f, 0.01f, 1, Faces.None, true);
				b.Use(Swatch.Iron);
				for (int i = 1; i < (b.Fine ? 13 : 7); i++) foreach (float z in new[] { -0.55f, 0.55f }) { float x = -0.7f + 1.4f * i / (b.Fine ? 13f : 7f); b.Round(V(x, 0.1f, z), V(x, 1.3f, z), 0.012f, 0.012f, 5, false); }
				for (int i = 1; i < (b.Fine ? 9 : 5); i++) foreach (float x in new[] { -0.75f, 0.75f }) { float z = -0.5f + i / (b.Fine ? 9f : 5f); b.Round(V(x, 0.1f, z), V(x, 1.3f, z), 0.012f, 0.012f, 5, false); }
				b.Box(-0.3f, 0.66f, 0.53f, 0.3f, 0.72f, 0.57f, 0.006f);
				Padlock(b, V(0.34f, 0.72f, 0.585f), 1f);
				b.Use(Surface.Hay);
				b.Boulder(V(-0.2f, 0.12f, -0.1f), V(0.45f, 0.09f, 0.35f), 0.35f, 4);
				Bowl(b, V(0.45f, 0.1f, 0.3f), 0.12f, Swatch.Clay, Swatch.Water);
			});
			Indoor(list, FurniturePart.Cage, Facing.Bamboo, "Bird Cage", 0f, 0f, 0f, 0f, b =>
			{
				// On a stand of its own, small enough for a chamber.
				Turned(b, Vector3.zero, 1.05f, 0.03f);
				b.Use(Surface.Furniture);
				for (int i = 0; i < 3; i++) b.Tube(new[] { V(0f, 0.16f, 0f), Round(i * 120f, 0.15f, 0.1f), Round(i * 120f, 0.24f, 0.01f) }, 0.02f, 6);
				b.Lathe(V(0f, 1.05f, 0f), new[] { P(0f, 0f), P(0.2f, 0f), P(0.21f, 0.02f), P(0.2f, 0.05f), P(0f, 0.05f) }, 16);
				b.Use(Swatch.Gold);
				int bars = b.Fine ? 16 : 8;
				for (int i = 0; i < bars; i++) b.Tube(new[] { Round(i * 360f / bars, 0.185f, 1.1f), Round(i * 360f / bars, 0.185f, 1.4f), Round(i * 360f / bars, 0.12f, 1.54f), V(0f, 1.6f, 0f) }, 0.005f, 3);
				Ring(b, V(0f, 1.38f, 0f), 0.187f, 0.007f, 16);
				b.Ball(V(0f, 1.62f, 0f), V(0.025f, 0.03f, 0.025f), 8);
				b.Use(Surface.Furniture);
				b.Round(V(-0.17f, 1.25f, 0f), V(0.17f, 1.25f, 0f), 0.007f, 0.007f, 5);
				b.Use(Swatch.FlowerYellow);
				b.Limb(new[] { V(0.02f, 1.33f, 0.012f), V(0.02f, 1.29f, 0f), V(0.02f, 1.24f, -0.06f) }, new[] { 0.021f, 0.027f, 0.008f }, 7);
				b.Use(Swatch.Clay);
				b.Beam(V(0.02f, 1.335f, 0.025f), V(0.02f, 1.33f, 0.05f), 0.01f, 0.008f, up, 0f);
			});
			list.Add(FurniturePart.Pillory, Facing.Any, "Pillory", b =>
			{
				b.SolidBetween(-0.7f, 0f, -0.12f, 0.7f, 1.6f, 0.12f);
				b.Use(Surface.Timber);
				b.Box(-0.09f, 0f, -0.09f, 0.09f, 1.15f, 0.09f, 0.015f, 1, Faces.Bottom, true);
				if (!b.Middling) { b.Box(-0.65f, 1.1f, -0.05f, 0.65f, 1.58f, 0.05f, 0f, 0, Faces.None, true); return; }
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.5f, 0.02f, 0f), V(k * 0.06f, 0.5f, 0f), 0.07f, 0.07f, front, 0.01f);
					b.Beam(V(0f, 0.02f, k * 0.5f), V(0f, 0.5f, k * 0.06f), 0.07f, 0.07f, V(1f, 0f, 0f), 0.01f);
					b.Box(k * 0.63f - 0.05f, 1.08f, -0.07f, k * 0.63f + 0.05f, 1.68f, 0.07f, 0.012f, 1, Faces.None, true);
				}
				b.Box(-0.58f, 1.1f, -0.045f, 0.58f, 1.34f, 0.045f, 0.01f, 0, Faces.None, true);
				b.Box(-0.58f, 1.345f, -0.045f, 0.58f, 1.6f, 0.045f, 0.01f, 0, Faces.None, true);
				// The holes, worn dark.
				b.Use(Swatch.Soot);
				foreach (float z in new[] { -0.05f, 0.044f }) { b.Extrude(Disc(0f, 1.342f, 0.085f, b.Sides(14)), z, z + 0.006f); for (int k = -1; k <= 1; k += 2) b.Extrude(Disc(k * 0.33f, 1.342f, 0.045f, b.Sides(12)), z, z + 0.006f); }
				b.Use(Swatch.Iron);
				b.Box(-0.63f, 1.32f, 0.045f, -0.5f, 1.37f, 0.075f, 0.006f);
				Padlock(b, V(0.56f, 1.34f, 0.075f), 1f);
			});
			list.Add(FurniturePart.Gallows, Facing.Any, "Gallows", b =>
			{
				// A deck 1.2 m up with steps in front of it, one post, one arm.
				b.SolidBetween(-1.3f, 0f, -1.1f, 1.3f, 1.2f, 1.1f);
				b.SolidBetween(-0.97f, 1.2f, -0.77f, -0.73f, 3.9f, -0.53f);
				b.Use(Surface.Timber);
				foreach (float x in new[] { -1.2f, 1.05f }) foreach (float z in new[] { -1f, 0.85f }) b.Box(x, 0f, z, x + 0.15f, 1.12f, z + 0.15f, 0.015f, 1, Faces.Bottom, true);
				if (b.Middling) for (int i = 0; i < 9; i++) b.Box(-1.3f + 0.289f * i + 0.005f, 1.12f, -1.1f, -1.3f + 0.289f * (i + 1) - 0.005f, 1.2f, 1.1f, 0.01f, 2, Faces.None, true);
				else b.Box(-1.3f, 1.12f, -1.1f, 1.3f, 1.2f, 1.1f, 0f, 2, Faces.None, true);
				b.Box(-0.95f, 0f, -0.75f, -0.75f, 3.9f, -0.55f, 0.02f, 1, Faces.Bottom, true);
				b.Box(-1.1f, 3.7f, -0.74f, 0.75f, 3.9f, -0.56f, 0.02f, 0, Faces.None, true);
				b.Beam(V(-0.8f, 2.95f, -0.65f), V(0f, 3.72f, -0.65f), 0.12f, 0.12f, front, 0.015f);
				// One slope for the feet, as under every stair.
				b.Ramp(0.45f, 2.78f, 0f, 1.1f, 1.2f, 0.2f);
				for (int i = 0; i < 6; i++)
				{
					float y = 0.2f * i;
					if (b.Middling && i > 0) b.Box(-0.45f, y - 0.05f, 1.1f + 0.28f * (5 - i), 0.45f, y, 1.12f + 0.28f * (6 - i), 0.01f, 0, Faces.None, true);
				}
				if (b.Middling) for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.45f, 0.02f, 2.66f), V(k * 0.45f, 1.08f, 1.12f), 0.06f, 0.16f, up, 0.01f);
				else b.Beam(V(0f, 0.02f, 2.7f), V(0f, 1.1f, 1.12f), 0.9f, 0.08f, up, 0f);
				if (!b.Middling) return;
				b.Use(Swatch.Rope);
				b.Round(V(0.45f, 3.72f, -0.65f), V(0.45f, 2.95f, -0.65f), 0.014f, 0.014f, 5);
				b.Round(V(0.45f, 3.2f, -0.65f), V(0.45f, 2.98f, -0.65f), 0.032f, 0.032f, 7);
				Hoop(b, V(0.45f, 2.83f, -0.65f), 0.14f, 0.014f, 12);
				b.Use(Swatch.Iron);
				foreach (float x in new[] { 0.15f, 0.7f }) b.Box(x, 1.2f, -0.35f, x + 0.05f, 1.206f, -0.05f);
			});
			Indoor(list, FurniturePart.Shackles, Facing.Any, "Shackles", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Iron);
				b.Box(-0.16f, 1.68f, 0f, 0.16f, 1.76f, 0.02f, 0.006f);
				for (int k = -1; k <= 1; k += 2)
				{
					Hoop(b, V(k * 0.11f, 1.69f, 0.035f), 0.03f, 0.008f, 8);
					if (b.Fine) b.Chain(V(k * 0.11f, 1.66f, 0.04f), V(k * 0.248f, 1.185f, 0.07f), 0.02f, 0.055f);
					else b.Beam(V(k * 0.11f, 1.66f, 0.04f), V(k * 0.248f, 1.16f, 0.07f), 0.012f, 0.012f, front, 0f);
					b.Use(Swatch.Iron);
					b.Push(V(k * 0.26f, 1.1f, 0.05f), new Vector3(20f, 0f, k * 10f));
					b.Lathe(V(0f, -0.03f, 0f), new[] { P(0.045f, 0f), P(0.056f, 0f), P(0.056f, 0.055f), P(0.045f, 0.055f), P(0.045f, 0f) }, 11);
					b.Tube(new[] { V(-0.05f, 0.015f, 0f), V(-0.035f, 0.055f, 0f), V(0f, 0.07f, 0f), V(0.035f, 0.055f, 0f), V(0.05f, 0.015f, 0f) }, 0.007f, 4);
					b.Pop();
				}
				b.Use(Swatch.Soot);
				if (b.Fine) for (int i = 0; i < 17; i++)
				{
					// Somebody counted days.
					float x = 0.5f + 0.035f * (i % 5) + 0.02f, y = 1.15f - 0.13f * (i / 5);
					if (i % 5 == 4) b.Beam(V(x - 0.15f, y - 0.03f, 0.003f), V(x - 0.02f, y + 0.05f, 0.003f), 0.007f, 0.004f, front, 0f);
					else b.Beam(V(x, y - 0.035f, 0.003f), V(x + 0.004f, y + 0.045f, 0.003f), 0.007f, 0.004f, front, 0f);
				}
			});
		}

		private static void AddStands(List<BuiltinPiece> list)
		{
			list.Add(FurniturePart.Dais, Facing.Any, "Dais", b =>
			{
				b.SolidBetween(-1.5f, 0f, 0f, 1.5f, 0.18f, 2.6f);
				b.SolidBetween(-1.15f, 0.18f, 0f, 1.15f, 0.36f, 2.2f);
				b.Use(Surface.StoneTrim);
				b.Box(-1.5f, -0.02f, 0f, 1.5f, 0.18f, 2.6f, 0.02f, -1, Faces.Bottom);
				b.Box(-1.15f, 0.18f, 0f, 1.15f, 0.36f, 2.2f, 0.02f, -1, Faces.Bottom);
				if (!b.Middling) return;
				b.Use(Surface.Cloth);
				b.Box(-0.5f, 0.355f, 0f, 0.5f, 0.372f, 2.215f, 0.004f);
				b.Box(-0.5f, 0.18f, 2.19f, 0.5f, 0.372f, 2.215f);
				b.Box(-0.5f, 0.175f, 2.19f, 0.5f, 0.192f, 2.615f, 0.004f);
				b.Box(-0.5f, -0.02f, 2.59f, 0.5f, 0.192f, 2.615f);
				b.Use(Surface.ClothTrim);
				foreach (float x in new[] { -0.49f, 0.44f }) { b.Box(x, 0.36f, 0f, x + 0.05f, 0.375f, 2.2f); b.Box(x, 0.18f, 2.21f, x + 0.05f, 0.195f, 2.6f); }
			});
			list.Add(FurniturePart.Pedestal, Facing.Stone, "Square Pedestal", b =>
			{
				b.SolidBetween(-0.25f, 0f, -0.25f, 0.25f, 1f, 0.25f);
				b.Use(Surface.Carved);
				b.Box(-0.25f, -0.02f, -0.25f, 0.25f, 0.14f, 0.25f, 0.018f, -1, Faces.Bottom);
				b.Box(-0.18f, 0.14f, -0.18f, 0.18f, 0.88f, 0.18f, 0.012f);
				b.Box(-0.24f, 0.88f, -0.24f, 0.24f, 1f, 0.24f, 0.022f);
				if (!b.Fine) return;
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, new Vector3(0f, side * 90f, 0f));
					b.Box(-0.12f, 0.22f, 0.175f, 0.12f, 0.25f, 0.192f, 0.004f);
					b.Box(-0.12f, 0.77f, 0.175f, 0.12f, 0.8f, 0.192f, 0.004f);
					foreach (float x in new[] { -0.12f, 0.09f }) b.Box(x, 0.25f, 0.175f, x + 0.03f, 0.77f, 0.192f, 0.004f);
					b.Pop();
				}
			});
			list.Add(FurniturePart.Pedestal, Facing.Marble, "Round Pedestal", b =>
			{
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 1f, 0.2f);
				b.Use(Surface.Carved);
				b.Box(-0.23f, -0.02f, -0.23f, 0.23f, 0.08f, 0.23f, 0.015f, -1, Faces.Bottom);
				b.Lathe(V(0f, 0.08f, 0f), new[] { P(0.2f, 0f), P(0.21f, 0.03f), P(0.16f, 0.08f), P(0.15f, 0.11f), P(0.135f, 0.72f), P(0.16f, 0.75f), P(0.21f, 0.82f), P(0.21f, 0.86f) }, 14);
				b.Box(-0.23f, 0.93f, -0.23f, 0.23f, 1f, 0.23f, 0.015f);
			});
			Indoor(list, FurniturePart.Bust, Facing.Any, "Bust", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.11f, 0f), P(0.11f, 0.03f), P(0.06f, 0.06f), P(0.07f, 0.12f) }, 12);
				b.Body(new[] { V(0f, 0.1f, 0f), V(0f, 0.2f, 0.01f), V(0f, 0.31f, 0f), V(0f, 0.355f, 0f), V(0f, 0.38f, 0f), V(0f, 0.44f, 0.01f) }, new[] { P(0.08f, 0.06f), P(0.2f, 0.11f), P(0.215f, 0.1f), P(0.13f, 0.075f), P(0.062f, 0.06f), P(0.055f, 0.058f) }, 14);
				b.Ball(V(0f, 0.55f, 0.015f), V(0.083f, 0.115f, 0.1f), 14);
				b.Limb(new[] { V(0f, 0.57f, 0.1f), V(0f, 0.535f, 0.128f) }, new[] { 0.012f, 0.019f }, 6);
				b.Ball(V(0f, 0.46f, 0.085f), V(0.035f, 0.03f, 0.03f), 8);
				b.Ball(V(0f, 0.495f, 0.104f), V(0.026f, 0.01f, 0.014f), 7);
				for (int k = -1; k <= 1; k += 2) { b.Ball(V(k * 0.034f, 0.578f, 0.092f), V(0.026f, 0.01f, 0.02f), 7); b.Ball(V(k * 0.086f, 0.545f, 0.005f), V(0.014f, 0.032f, 0.022f), 6); }
				// Hair, or a wreath, by the seed.
				if (b.Random.Chance(0.5f)) b.Boulder(V(0f, 0.605f, -0.01f), V(0.098f, 0.085f, 0.108f), 0.25f, 6);
				else for (int i = 0; i < (b.Fine ? 14 : 7); i++) b.Ball(V(0f, 0.61f, 0.005f) + new Vector3(Round(i * 360f / (b.Fine ? 14f : 7f), 0.088f).x, 0f, Round(i * 360f / (b.Fine ? 14f : 7f), 0.1f).z), V(0.024f, 0.018f, 0.024f), 6);
			});
			Indoor(list, FurniturePart.Hoard, Facing.Any, "Hoard", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Swatch.Gold);
				b.Boulder(V(0f, 0.02f, 0f), V(0.62f, 0.36f, 0.55f), 0.16f, 9, 0f);
				int coins = b.Fine ? 90 : 24;
				for (int i = 0; i < coins; i++)
				{
					// Coins lie on the slope and roll out round its foot.
					float r = 0.076f * (float)Math.Sqrt(i + 0.5f), high = r < 0.6f ? 0.36f * (float)Math.Sqrt(Math.Max(0f, 1f - r * r / 0.36f)) : 0f;
					b.Push(Round(i * 137.5f, r, high + 0.012f), new Vector3(b.Random.Between(-30f, 30f) * (high > 0f ? 1f : 0.1f), b.Random.Between(0f, 360f), b.Random.Between(-30f, 30f) * (high > 0f ? 1f : 0.1f)));
					b.Lathe(V(0f, -0.005f, 0f), new[] { P(0.03f, 0f), P(0.03f, 0.01f), P(0f, 0.01f) }, 6);
					b.Pop();
				}
				b.Push(V(0.1f, 0.36f, 0.12f), new Vector3(28f, 30f, 20f));
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.055f, 0f), P(0.045f, 0.02f), P(0.013f, 0.05f), P(0.013f, 0.1f), P(0.06f, 0.15f), P(0.066f, 0.23f), P(0.058f, 0.23f), P(0.045f, 0.16f), P(0f, 0.14f) }, 11);
				b.Pop();
				b.Push(V(-0.22f, 0.3f, 0.16f), new Vector3(24f, 0f, 24f));
				b.Lathe(Vector3.zero, new[] { P(0.082f, 0f), P(0.09f, 0f), P(0.092f, 0.05f), P(0.084f, 0.05f), P(0.082f, 0f) }, 14);
				for (int i = 0; i < 7; i++) b.Beam(Round(i * 51.4f, 0.087f, 0.045f), Round(i * 51.4f, 0.096f, 0.11f), 0.024f, 0.007f, Round(i * 51.4f, 1f), 0f);
				b.Pop();
				var gems = new[] { Swatch.Red, Swatch.Green, Swatch.Blue, Swatch.Purple };
				for (int i = 0; i < (b.Fine ? 9 : 4); i++) { b.Use(gems[i % 4]); float r = 0.17f * (float)Math.Sqrt(i + 1); b.Ball(Round(i * 77f + 20f, r, r < 0.58f ? 0.36f * (float)Math.Sqrt(1f - r * r / 0.36f) + 0.02f : 0.02f), V(0.026f, 0.026f, 0.026f), 5); }
				b.Push(V(0.3f, 0.02f, -0.12f), new Vector3(-24f, 40f, 18f));
				Sword(b, V(0f, -0.12f, 0f), 0.95f);
				b.Pop();
			});
			list.Add(FurniturePart.Hammock, Facing.Timber, "Hammock Post", b =>
			{
				b.SolidBetween(-0.1f, 0f, -0.1f, 0.1f, 1.7f, 0.1f);
				b.Use(Surface.Timber);
				b.Round(V(0.12f, -0.05f, 0f), V(0f, 1.62f, 0f), 0.065f, 0.055f, 8);
				if (!b.Middling) return;
				b.Beam(V(0.16f, -0.02f, 0f), V(-0.5f, -0.02f, 0f), 0.09f, 0.08f, up, 0.012f);
				b.Beam(V(0.1f, -0.02f, -0.4f), V(0.1f, -0.02f, 0.4f), 0.09f, 0.08f, up, 0.012f);
				b.Beam(V(-0.42f, 0.02f, 0f), V(0.07f, 0.6f, 0f), 0.05f, 0.06f, front, 0.01f);
				b.Use(Swatch.Rope);
				for (int i = 0; i < 3; i++) b.Round(V(0.012f, 1.44f + 0.025f * i, 0f), V(0.012f, 1.465f + 0.025f * i, 0f), 0.072f, 0.072f, 8);
			});
			Indoor(list, FurniturePart.Cage, Facing.Stone, "Cage Chain", 0f, 0f, 0f, 0f, b =>
			{
				// One metre, stretched to what is wanted.
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, -0.02f, 0f), new[] { P(0.03f, -0.03f), P(0.08f, 0f), P(0.08f, 0.02f), P(0f, 0.02f) }, 9);
				if (b.Fine) b.Chain(Vector3.zero, V(0f, -1f, 0f), 0f, 0.11f);
				else b.Beam(Vector3.zero, V(0f, -1f, 0f), 0.02f, 0.02f, front, 0f);
			});
			Indoor(list, FurniturePart.LogBasket, Facing.Any, "Log Basket", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Surface.Wattle);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.2f, 0f), P(0.26f, 0.26f), P(0.24f, 0.26f), P(0.2f, 0.12f) }, 12, 0f, 360f, 50f);
				b.Use(Surface.Rope);
				Ring(b, V(0f, 0.26f, 0f), 0.25f, 0.018f, 13);
				b.Use(Surface.Log);
				for (int i = 0; i < 7; i++) b.Round(Round(i * 137.5f, 0.06f * (float)Math.Sqrt(i), 0.06f), Round(i * 137.5f, 0.09f * (float)Math.Sqrt(i), 0.48f + 0.02f * (i % 3)), 0.05f, 0.045f, 7);
			});
		}

		/// <summary>An oval tub full of water.</summary>
		private static void Tub(PieceBuilder b, Surface of, float half, float deep, float tall, bool hoops, float foot = 0f)
		{
			int round = b.Sides(22);
			Vector3[] Oval(float w, float d, float y, bool raised)
			{
				var ring = new Vector3[round];
				for (int i = 0; i < round; i++)
				{
					StructureMath.SinCos(360f * i / round, out float s, out float c);
					// The back end stands higher, to lean on.
					ring[i] = V(s * w, y + (raised ? 0.14f * Math.Max(0f, -s) * Math.Max(0f, -s) : 0f), c * d);
				}
				return ring;
			}
			bool high = !hoops;
			b.Use(of);
			b.Loft(new List<Vector3[]> { Oval(half * 0.82f, deep * 0.78f, foot, false), Oval(half * 0.92f, deep * 0.9f, foot + tall * 0.35f, false), Oval(half, deep, foot + tall, high), Oval(half - 0.03f, deep - 0.03f, foot + tall + 0.015f, high), Oval(half - 0.06f, deep - 0.06f, foot + tall, high), Oval(half * 0.86f, deep * 0.8f, foot + tall * 0.55f, false) }, true, false, 40f);
			b.Use(Swatch.Water);
			b.Loft(new List<Vector3[]> { Oval(half * 0.5f, deep * 0.5f, foot + tall * 0.6f, false), Oval(half * 0.93f, deep * 0.9f, foot + tall * 0.78f, false) }, false, true, 40f);
			b.Use(Swatch.FlowerWhite);
			if (b.Fine) for (int i = 0; i < 12; i++) { float r = b.Random.Between(0.03f, 0.08f); b.Ball(V(b.Random.Between(-0.45f, 0.45f) * half, foot + tall * 0.78f, b.Random.Between(-0.5f, 0.5f) * deep), V(r, r * 0.55f, r), 7); }
			if (!hoops) return;
			b.Use(Swatch.Iron);
			foreach (float t in new[] { 0.16f, 0.82f })
			{
				float w = half * (0.82f + 0.18f * t) + 0.012f, d = deep * (0.8f + 0.2f * t) + 0.012f;
				b.Loft(new List<Vector3[]> { Oval(w - 0.02f, d - 0.02f, tall * t - 0.026f, false), Oval(w, d, tall * t - 0.025f, false), Oval(w + 0.004f, d + 0.004f, tall * t + 0.025f, false), Oval(w - 0.02f, d - 0.02f, tall * t + 0.026f, false) }, false, false, 40f);
			}
		}

		private static void Bucket(PieceBuilder b, Vector3 at)
		{
			b.Use(Surface.Planks);
			b.Lathe(at, new[] { P(0f, 0f), P(0.12f, 0f), P(0.16f, 0.29f), P(0.145f, 0.29f), P(0.13f, 0.2f) }, 12);
			b.Use(Swatch.Water);
			b.Lathe(at + V(0f, 0.2f, 0f), new[] { P(0.135f, 0f), P(0f, 0.002f) }, 10);
			b.Use(Swatch.Iron);
			foreach (float y in new[] { 0.05f, 0.21f }) b.Lathe(at + V(0f, y, 0f), new[] { P(0.12f + 0.138f * y, 0f), P(0.128f + 0.138f * y, 0.004f), P(0.131f + 0.138f * y, 0.026f), P(0.123f + 0.138f * y, 0.03f) }, 12);
		}

		/// <summary>The head of a stud on a face that looks along z.</summary>
		private static void Stud(this PieceBuilder b, Vector3 at, float r, int side)
		{
			Vector3 tip = at + V(0f, 0f, side * r * 0.7f);
			Vector3 a = at + V(-r, 0f, 0f), c = at + V(0f, r, 0f), d = at + V(r, 0f, 0f), e = at + V(0f, -r, 0f);
			if (side > 0) (a, d) = (d, a);
			b.Triangle(a, c, tip);
			b.Triangle(c, d, tip);
			b.Triangle(d, e, tip);
			b.Triangle(e, a, tip);
		}
	}
}
