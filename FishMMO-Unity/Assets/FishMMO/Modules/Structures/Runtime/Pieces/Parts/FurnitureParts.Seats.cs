using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Chairs, stools, benches, thrones and beds.</summary>
	internal static partial class FurnitureParts
	{
		private static void AddSeats(List<BuiltinPiece> list)
		{
			// Chairs: the sitter looks to +z.
			Indoor(list, FurniturePart.Chair, Facing.Timber, "Ladderback Chair", 0.46f, 0.46f, 0f, 0.46f, b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Furniture);
					b.Tube(new[] { V(k * 0.2f, 0f, 0.05f), V(k * 0.195f, 0.46f, 0.04f), V(k * 0.185f, 1.04f, -0.015f) }, 0.021f, 6);
					b.Ball(V(k * 0.185f, 1.06f, -0.017f), V(0.027f, 0.032f, 0.027f), 7);
					b.Round(V(k * 0.2f, 0f, 0.42f), V(k * 0.2f, 0.45f, 0.42f), 0.022f, 0.022f, 7);
					if (!b.Fine) continue;
					foreach (float y in new[] { 0.14f, 0.29f }) b.Round(V(k * 0.2f, y, 0.05f), V(k * 0.2f, y, 0.42f), 0.011f, 0.011f, 5, false, false);
				}
				if (b.Fine) foreach (float y in new[] { 0.18f, 0.32f }) b.Round(V(-0.2f, y, 0.42f), V(0.2f, y, 0.42f), 0.012f, 0.012f, 5, false, false);
				for (int i = 0; i < 4; i++) b.Beam(V(-0.185f, 0.6f + i * 0.12f, 0.025f - i * 0.011f), V(0.185f, 0.6f + i * 0.12f, 0.025f - i * 0.011f), 0.014f, 0.06f, up, 0.005f);
				b.Use(Surface.Reed);
				b.Box(-0.22f, 0.43f, 0.02f, 0.22f, 0.475f, 0.45f, 0.018f, 0);
			});
			Indoor(list, FurniturePart.Chair, Facing.Board, "Panelled Armchair", 0.62f, 0.5f, 0f, 0.56f, b =>
			{
				Wood(b, -0.29f, 0f, 0f, -0.23f, 1.12f, 0.06f, 1);
				Wood(b, 0.23f, 0f, 0f, 0.29f, 1.12f, 0.06f, 1);
				Wood(b, -0.31f, 1.1f, -0.01f, 0.31f, 1.17f, 0.075f, 0);
				b.Use(Surface.Furniture);
				b.Extrude(new[] { P(-0.29f, 1.17f), P(0.29f, 1.17f), P(0.16f, 1.27f), P(0f, 1.33f), P(-0.16f, 1.27f) }, 0.005f, 0.055f, 0.01f);
				Panel(b, -0.23f, 0.5f, 0.23f, 1.1f, 0.05f);
				b.Box(-0.23f, 0.5f, 0.008f, 0.23f, 1.1f, 0.02f, 0f, 1, Faces.None, true);
				for (int k = -1; k <= 1; k += 2)
				{
					Turned(b, V(k * 0.26f, 0f, 0.52f), 0.72f, 0.032f);
					b.Use(Surface.Furniture);
					b.Tube(new[] { V(k * 0.26f, 0.76f, 0.03f), V(k * 0.265f, 0.75f, 0.3f), V(k * 0.27f, 0.73f, 0.56f), V(k * 0.27f, 0.69f, 0.58f) }, 0.026f, 6);
				}
				Wood(b, -0.29f, 0.4f, 0.03f, 0.29f, 0.46f, 0.55f, 0);
				Wood(b, -0.26f, 0.1f, 0.5f, 0.26f, 0.15f, 0.54f, 0);
				Soft(b, -0.24f, 0.45f, 0.07f, 0.24f, 0.52f, 0.52f);
			});
			Indoor(list, FurniturePart.Chair, Facing.Cloth, "Wing Chair", 0.78f, 0.5f, 0f, 0.76f, b =>
			{
				Legs(b, -0.33f, 0.05f, 0.33f, 0.68f, 0.18f, 0.055f);
				Soft(b, -0.36f, 0.16f, 0.03f, 0.36f, 0.36f, 0.7f);
				Soft(b, -0.27f, 0.34f, 0.12f, 0.27f, 0.48f, 0.73f, Surface.ClothTrim);
				b.Use(Surface.Cloth);
				b.Hexa(new[] { V(-0.32f, 0.3f, 0.05f), V(0.32f, 0.3f, 0.05f), V(-0.33f, 1.12f, -0.06f), V(0.33f, 1.12f, -0.06f), V(-0.32f, 0.3f, 0.2f), V(0.32f, 0.3f, 0.2f), V(-0.33f, 1.12f, 0.08f), V(0.33f, 1.12f, 0.08f) }, 0.045f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(V(k * 0.335f, 0.62f, 0.1f), V(k * 0.335f, 0.58f, 0.72f), 0.065f, 0.065f, 8);
					b.Box(k * 0.335f - 0.05f, 0.3f, 0.1f, k * 0.335f + 0.05f, 0.6f, 0.69f, 0.03f);
					b.Hexa(new[] { V(k * 0.34f - 0.04f, 0.6f, 0.06f), V(k * 0.34f + 0.04f, 0.6f, 0.06f), V(k * 0.34f - 0.04f, 1.1f, 0f), V(k * 0.34f + 0.04f, 1.1f, 0f), V(k * 0.35f - 0.04f, 0.62f, 0.34f), V(k * 0.35f + 0.04f, 0.62f, 0.34f), V(k * 0.35f - 0.04f, 1.02f, 0.2f), V(k * 0.35f + 0.04f, 1.02f, 0.2f) }, 0.03f);
				}
				if (!b.Fine) return;
				b.Use(Swatch.Brass);
				for (int i = 0; i < 6; i++) b.Ball(V(-0.2f + 0.2f * (i % 3), 0.72f + 0.2f * (i / 3), 0.135f - 0.05f * (i / 3)), V(0.012f, 0.012f, 0.008f), 5);
			});
			Indoor(list, FurniturePart.Chair, Facing.Metal, "Folding Chair", 0.62f, 0.48f, 0.02f, 0.58f, b =>
			{
				// Crossed ribs that shut like scissors, a strap of leather for a back.
				int ribs = b.Fine ? 4 : 2;
				b.Use(Surface.Furniture);
				for (int i = 0; i < ribs; i++)
				{
					float z = 0.08f + 0.44f * i / (ribs - 1f);
					for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.27f, 0f, z), V(k * 0.13f, 0.16f, z + 0.012f * k), V(-k * 0.14f, 0.34f, z + 0.012f * k), V(-k * 0.28f, 0.52f, z), V(-k * 0.27f, 0.7f, z) }, 0.019f, 5);
				}
				for (int k = -1; k <= 1; k += 2)
				{
					Wood(b, k * 0.27f - 0.03f, 0.69f, 0.02f, k * 0.27f + 0.03f, 0.73f, 0.6f, 2);
					Wood(b, k * 0.27f - 0.03f, 0f, 0.03f, k * 0.27f + 0.03f, 0.04f, 0.57f, 2);
					Wood(b, k * 0.27f - 0.022f, 0.7f, 0.03f, k * 0.27f + 0.022f, 1.02f, 0.075f, 1);
				}
				b.Use(Surface.Hide);
				b.Box(-0.29f, 0.78f, 0.03f, 0.29f, 1f, 0.05f, 0.008f);
				b.Box(-0.25f, 0.47f, 0.06f, 0.25f, 0.5f, 0.54f, 0.012f);
			});
			Indoor(list, FurniturePart.Chair, Facing.Log, "Stump Chair", 0.56f, 0.45f, 0f, 0.52f, b =>
			{
				// One piece of a trunk with a back left standing.
				b.Use(Surface.Log);
				b.Lathe(V(0f, 0f, 0.27f), new[] { P(0.3f, 0f), P(0.255f, 0.1f), P(0.25f, 0.43f), P(0.235f, 0.45f), P(0f, 0.45f) }, 10, 0f, 360f, 50f);
				b.Push(V(0f, 0f, 0.27f));
				b.RingSlab(0.258f, 0.205f, 118f, 242f, 0.3f, 0.92f, 5, 0.012f);
				b.RingSlab(0.256f, 0.21f, 140f, 226f, 0.9f, 1.04f, 4, 0.02f);
				b.Pop();
				b.Use(Surface.Hide);
				b.Lathe(V(0f, 0.45f, 0.29f), new[] { P(0.2f, 0f), P(0.19f, 0.025f), P(0f, 0.035f) }, 9);
			});

			Indoor(list, FurniturePart.Stool, Facing.Timber, "Milking Stool", 0.36f, 0.42f, -0.18f, 0.18f, b =>
			{
				b.Use(Surface.Furniture);
				for (int i = 0; i < 3; i++) b.Round(Round(i * 120f, 0.19f), Round(i * 120f, 0.1f, 0.4f), 0.019f, 0.024f, 6);
				b.Lathe(V(0f, 0.385f, 0f), new[] { P(0f, 0f), P(0.17f, 0f), P(0.18f, 0.015f), P(0.18f, 0.035f), P(0.165f, 0.05f), P(0f, 0.04f) }, 12);
			});
			Indoor(list, FurniturePart.Stool, Facing.Board, "Joint Stool", 0.42f, 0.48f, -0.16f, 0.16f, b =>
			{
				foreach (float x in new[] { -0.16f, 0.16f }) foreach (float z in new[] { -0.11f, 0.11f }) Turned(b, V(x, 0f, z), 0.44f, 0.026f);
				Wood(b, -0.17f, 0.06f, -0.12f, 0.17f, 0.09f, -0.095f, 0);
				Wood(b, -0.17f, 0.06f, 0.095f, 0.17f, 0.09f, 0.12f, 0);
				Wood(b, -0.18f, 0.37f, -0.13f, 0.18f, 0.44f, 0.13f, 0);
				Wood(b, -0.22f, 0.44f, -0.16f, 0.22f, 0.475f, 0.16f, 0);
			});
			Indoor(list, FurniturePart.Stool, Facing.Cloth, "Drum Stool", 0.48f, 0.42f, -0.24f, 0.24f, b =>
			{
				b.Use(Surface.Cloth);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.2f, 0.01f), P(0.24f, 0.1f), P(0.24f, 0.32f), P(0.2f, 0.4f), P(0f, 0.42f) }, 14, 0f, 360f, 60f);
				b.Use(Surface.ClothTrim);
				foreach (float y in new[] { 0.1f, 0.32f }) Ring(b, V(0f, y, 0f), 0.242f, 0.012f, 14);
			});
			Indoor(list, FurniturePart.Stool, Facing.Log, "Stump Stool", 0.4f, 0.44f, -0.2f, 0.2f, b =>
			{
				b.Use(Surface.Log);
				b.Lathe(Vector3.zero, new[] { P(0.24f, 0f), P(0.2f, 0.08f), P(0.195f, 0.42f), P(0.18f, 0.44f), P(0f, 0.44f) }, 10, 0f, 360f, 50f);
			});
			Indoor(list, FurniturePart.Stool, Facing.Metal, "Bar Stool", 0.36f, 0.74f, -0.18f, 0.18f, b =>
			{
				b.Use(Surface.Furniture);
				for (int i = 0; i < 4; i++) b.Round(Round(i * 90f + 45f, 0.21f), Round(i * 90f + 45f, 0.12f, 0.71f), 0.018f, 0.021f, 6);
				b.Use(Swatch.Iron);
				Ring(b, V(0f, 0.24f, 0f), 0.185f, 0.01f);
				b.Use(Surface.Furniture);
				b.Lathe(V(0f, 0.7f, 0f), new[] { P(0f, 0f), P(0.17f, 0f), P(0.18f, 0.02f), P(0.165f, 0.045f), P(0f, 0.035f) }, 12);
			});

			// Benches, 1.8 m along x, pivot under the middle; the settle has its back at z = 0.
			Indoor(list, FurniturePart.Bench, Facing.Timber, "Plank Bench", 1.8f, 0.47f, -0.17f, 0.17f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.9f, 0.42f, -0.16f, 0.9f, 0.475f, 0.16f, 0.014f, 0, Faces.None, true);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(k * 0.68f, 0f, 0f), new Vector3(0f, 90f, 0f));
					b.Extrude(new[] { P(-0.16f, 0f), P(-0.05f, 0f), P(0f, 0.1f), P(0.05f, 0f), P(0.16f, 0f), P(0.13f, 0.42f), P(-0.13f, 0.42f) }, -0.025f, 0.025f, 0.007f, 1);
					b.Pop();
				}
				b.Beam(V(-0.76f, 0.22f, 0f), V(0.76f, 0.22f, 0f), 0.03f, 0.07f, up, 0.007f);
			});
			Indoor(list, FurniturePart.Bench, Facing.Board, "High Settle", 1.6f, 0.48f, 0f, 0.5f, b =>
			{
				Wood(b, -0.74f, 0.05f, 0.02f, 0.74f, 0.42f, 0.44f, 0);
				for (int i = 0; i < 3; i++)
				{
					Panel(b, -0.74f + i * 0.4933f, 0.06f, -0.2467f + i * 0.4933f, 0.4f, 0.462f);
					Panel(b, -0.74f + i * 0.4933f, 0.5f, -0.2467f + i * 0.4933f, 1.38f, 0.075f);
				}
				Wood(b, -0.74f, 0.42f, 0.02f, 0.74f, 1.4f, 0.047f, 1);
				Wood(b, -0.75f, 0.42f, 0.02f, 0.75f, 0.465f, 0.5f, 0);
				Wood(b, -0.82f, 1.38f, -0.01f, 0.82f, 1.44f, 0.12f, 0);
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(k * 0.77f, 0f, 0f), new Vector3(0f, 90f, 0f));
					b.Extrude(new[] { P(-0.5f, 0f), P(0f, 0f), P(0f, 1.38f), P(-0.16f, 1.38f), P(-0.2f, 1.1f), P(-0.16f, 0.82f), P(-0.42f, 0.74f), P(-0.5f, 0.66f) }, -0.027f, 0.027f, 0.01f, 1);
					b.Pop();
				}
				Soft(b, -0.7f, 0.46f, 0.08f, 0.7f, 0.52f, 0.48f);
			});
			list.Add(FurniturePart.Bench, Facing.Stone, "Stone Bench", b =>
			{
				b.SolidBetween(-0.9f, 0f, -0.23f, 0.9f, 0.47f, 0.23f);
				b.Use(Surface.Carved);
				b.Box(-0.9f, 0.36f, -0.23f, 0.9f, 0.47f, 0.23f, 0.025f, 0);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.62f - 0.09f, 0f, -0.18f, k * 0.62f + 0.09f, 0.36f, 0.18f, 0.02f, 1, Faces.Ends);
					if (b.Fine) b.Box(k * 0.62f - 0.12f, 0.29f, -0.2f, k * 0.62f + 0.12f, 0.36f, 0.2f, 0.02f, 0);
					b.Box(k * 0.62f - 0.13f, 0f, -0.21f, k * 0.62f + 0.13f, 0.07f, 0.21f, 0.015f, 0, Faces.Bottom);
				}
			});

			Indoor(list, FurniturePart.Throne, Facing.Timber, "Oak Throne", 0.95f, 0.62f, 0.02f, 0.85f, b =>
			{
				Wood(b, -0.55f, 0f, 0f, 0.55f, 0.14f, 1.05f, 0);
				for (int k = -1; k <= 1; k += 2)
				{
					Wood(b, k * 0.41f - 0.055f, 0.14f, 0.04f, k * 0.41f + 0.055f, 1.72f, 0.15f, 1);
					b.Use(Swatch.Gold);
					b.Lathe(V(k * 0.41f, 1.72f, 0.095f), new[] { P(0.03f, 0f), P(0.06f, 0.03f), P(0.068f, 0.08f), P(0.03f, 0.14f), P(0f, 0.2f) }, 9);
					Wood(b, k * 0.41f - 0.05f, 0.14f, 0.7f, k * 0.41f + 0.05f, 0.86f, 0.8f, 1);
					Wood(b, k * 0.41f - 0.065f, 0.86f, 0.12f, k * 0.41f + 0.065f, 0.92f, 0.78f, 2);
					// The arms end in heads that have been stroked by nine generations of hands.
					b.Use(Surface.Furniture);
					b.Ball(V(k * 0.41f, 0.9f, 0.82f), V(0.072f, 0.075f, 0.09f), 9);
					b.Ball(V(k * 0.41f, 0.875f, 0.9f), V(0.045f, 0.042f, 0.055f), 8);
					Panel(b, k * 0.41f - 0.05f, 0.16f, k * 0.41f + 0.05f, 0.84f, 0.812f, 0.02f);
				}
				Wood(b, -0.36f, 0.14f, 0.1f, 0.36f, 0.5f, 0.74f, 0);
				Panel(b, -0.35f, 0.16f, 0.35f, 0.5f, 0.765f);
				Wood(b, -0.36f, 0.56f, 0.06f, 0.36f, 1.66f, 0.1f, 1);
				Panel(b, -0.35f, 0.62f, 0.35f, 1.2f, 0.135f);
				b.Use(Surface.Furniture);
				b.Extrude(new[] { P(-0.42f, 1.62f), P(0.42f, 1.62f), P(0.34f, 1.86f), P(0.17f, 1.96f), P(0f, 2.14f), P(-0.17f, 1.96f), P(-0.34f, 1.86f) }, 0.05f, 0.13f, 0.015f);
				b.Use(Swatch.Gold);
				b.Extrude(Disc(0f, 1.82f, 0.1f, b.Sides(14)), 0.13f, 0.15f, 0.008f, -1, false);
				if (b.Fine) for (int i = 0; i < 8; i++) { StructureMath.SinCos(i * 45f, out float s, out float c); b.Ball(V(s * 0.14f, 1.82f + c * 0.14f, 0.135f), V(0.016f, 0.016f, 0.012f), 5); }
				Soft(b, -0.34f, 0.5f, 0.13f, 0.34f, 0.63f, 0.79f);
				Soft(b, -0.27f, 0.72f, 0.12f, 0.27f, 1.52f, 0.17f);
			});
			Indoor(list, FurniturePart.Throne, Facing.Stone, "Stone Throne", 1.3f, 0.56f, 0f, 0.95f, b =>
			{
				b.Use(Surface.Carved);
				b.Box(-0.95f, 0f, -0.05f, 0.95f, 0.16f, 1.25f, 0.025f, 0, Faces.Bottom);
				b.Box(-0.65f, 0.16f, 0f, 0.65f, 0.55f, 0.95f, 0.025f);
				b.Box(-0.65f, 0.55f, 0f, -0.42f, 0.92f, 0.88f, 0.03f);
				b.Box(0.42f, 0.55f, 0f, 0.65f, 0.92f, 0.88f, 0.03f);
				b.Extrude(new[] { P(-0.62f, 0.5f), P(0.62f, 0.5f), P(0.55f, 1.75f), P(0.3f, 2.02f), P(0f, 2.15f), P(-0.3f, 2.02f), P(-0.55f, 1.75f) }, 0f, 0.22f, 0.03f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Lathe(V(k * 0.8f, 0.16f, 0.12f), new[] { P(0.16f, 0f), P(0.16f, 0.08f), P(0.11f, 0.13f), P(0.1f, 1.85f), P(0.15f, 1.95f), P(0.15f, 2.02f), P(0f, 2.02f) }, 10);
					b.Boulder(V(k * 0.8f, 2.3f, 0.12f), V(0.13f, 0.15f, 0.13f), 0.25f, 4);
				}
				b.Use(Surface.Glow);
				for (int i = 0; i < 5; i++)
				{
					float y = 0.86f + 0.21f * i, w = i % 2 == 0 ? 0.07f : 0.045f;
					b.Box(-0.012f, y - 0.07f, 0.218f, 0.012f, y + 0.07f, 0.224f);
					b.Beam(V(-w, y + 0.03f * (i % 3 - 1), 0.221f), V(w, y + 0.05f, 0.221f), 0.016f, 0.008f, front, 0f);
				}
				b.Mark(MarkKind.Magic, V(0f, 1.3f, 0.5f), 1.2f);
				Soft(b, -0.38f, 0.55f, 0.24f, 0.38f, 0.62f, 0.9f, Surface.Hide);
			});
			Indoor(list, FurniturePart.Throne, Facing.Bone, "Bone Throne", 1.1f, 0.55f, 0.02f, 0.9f, b =>
			{
				b.Use(Surface.Bone);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Tube(new[] { V(k * 0.4f, 0f, 0.8f), V(k * 0.44f, 0.4f, 0.74f), V(k * 0.45f, 0.82f, 0.72f), V(k * 0.42f, 0.88f, 0.5f), V(k * 0.42f, 0.86f, 0.14f) }, 0.05f, 7, new[] { 1.5f, 1f, 1.1f, 1f, 1.1f });
					for (int i = 0; i < (b.Fine ? 5 : 3); i++)
					{
						float t = i / (b.Fine ? 4f : 2f);
						b.Tube(new[] { V(k * (0.06f + 0.36f * t), 0.45f, 0.1f), V(k * (0.1f + 0.44f * t), 1.1f, 0.04f - 0.06f * t), V(k * (0.08f + 0.62f * t), 1.95f - 0.45f * t, -0.02f + 0.1f * t) }, 0.036f, 6, new[] { 1.2f, 1f, 0.12f });
					}
				}
				b.Box(-0.42f, 0.36f, 0.08f, 0.42f, 0.46f, 0.82f, 0.04f);
				for (int i = 0; i < (b.Fine ? 7 : 4); i++) Skull(b, V(-0.36f + 0.72f * i / (b.Fine ? 6f : 3f), 0.12f + 0.04f * (i & 1), 0.72f + 0.05f * (i & 1)), b.Random.Between(-20f, 20f), 1f);
				Skull(b, V(0f, 1.32f, 0.12f), 0f, 1.5f);
				Soft(b, -0.36f, 0.45f, 0.14f, 0.36f, 0.52f, 0.8f, Surface.Hide);
			});
			Indoor(list, FurniturePart.Throne, Facing.Marble, "Marble Throne", 1f, 0.55f, 0.02f, 0.9f, b =>
			{
				b.Use(Surface.Marble);
				b.Box(-0.7f, 0f, -0.04f, 0.7f, 0.16f, 1.2f, 0.02f, 0, Faces.Bottom);
				b.Box(-0.5f, 0.16f, 0f, 0.5f, 0.5f, 0.85f, 0.03f);
				// A back like a shell, ribs running to its rim.
				var rim = new List<Vector2> { P(-0.4f, 0.5f), P(0.4f, 0.5f) };
				for (int i = 0; i <= 8; i++) { StructureMath.SinCos(100f - i * 25f, out float s, out float c); rim.Add(P(s * 0.6f, 1.3f + c * 0.65f)); }
				b.Extrude(rim, 0.02f, 0.14f, 0.02f);
				b.Use(Surface.Gilded);
				for (int i = 0; i < (b.Fine ? 7 : 5); i++) { StructureMath.SinCos(-72f + i * (b.Fine ? 24f : 36f), out float s, out float c); b.Tube(new[] { V(0f, 0.75f, 0.14f), V(s * 0.3f, 1.12f + c * 0.2f, 0.16f), V(s * 0.55f, 1.3f + c * 0.58f, 0.15f) }, 0.02f, 5, new[] { 0.6f, 1f, 1.3f }); }
				b.Ball(V(0f, 0.76f, 0.16f), V(0.07f, 0.07f, 0.05f), 9);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Tube(new[] { V(k * 0.44f, 0.9f, 0.1f), V(k * 0.46f, 0.86f, 0.5f), V(k * 0.46f, 0.82f, 0.84f), V(k * 0.46f, 0.72f, 0.88f), V(k * 0.46f, 0.7f, 0.8f) }, 0.036f, 6);
					b.Use(Surface.Marble);
					b.Lathe(V(k * 0.46f, 0.5f, 0.74f), new[] { P(0.05f, 0f), P(0.03f, 0.1f), P(0.045f, 0.34f) }, 8);
					b.Use(Surface.Gilded);
				}
				Soft(b, -0.4f, 0.5f, 0.14f, 0.4f, 0.6f, 0.84f);
			});

			Indoor(list, FurniturePart.Divan, Facing.Any, "Divan", 1.9f, 0.45f, 0f, 0.8f, b =>
			{
				foreach (float x in new[] { -0.85f, 0.85f }) foreach (float z in new[] { 0.1f, 0.7f }) Turned(b, V(x, 0f, z), 0.18f, 0.035f);
				Wood(b, -0.95f, 0.16f, 0.02f, 0.95f, 0.24f, 0.8f, 0);
				Soft(b, -0.93f, 0.24f, 0.04f, 0.93f, 0.42f, 0.79f);
				b.Use(Surface.Cloth);
				b.Round(V(-0.86f, 0.5f, 0.04f), V(-0.86f, 0.5f, 0.78f), 0.11f, 0.11f, 9);
				b.Tube(new[] { V(-0.9f, 0.4f, 0.04f), V(-0.98f, 0.66f, 0.04f) }, 0.03f, 5);
				b.Hexa(new[] { V(-0.93f, 0.36f, 0f), V(0.6f, 0.36f, 0f), V(-0.93f, 0.92f, -0.05f), V(0.1f, 0.86f, -0.05f), V(-0.93f, 0.36f, 0.14f), V(0.6f, 0.36f, 0.14f), V(-0.93f, 0.92f, 0.06f), V(0.1f, 0.86f, 0.06f) }, 0.035f);
				b.Use(Surface.ClothTrim);
				b.Push(V(-0.55f, 0.57f, 0.24f), new Vector3(-18f, 20f, 0f));
				b.Box(-0.19f, -0.17f, -0.06f, 0.19f, 0.17f, 0.06f, 0.055f);
				b.Pop();
				if (!b.Fine) return;
				b.Use(Swatch.Brass);
				for (int i = 0; i < 18; i++) b.Ball(V(-0.9f + 0.106f * i, 0.26f, 0.803f), V(0.009f, 0.009f, 0.006f), 4);
			});
			Indoor(list, FurniturePart.Cushions, Facing.Any, "Floor Cushions", 0f, 0f, 0f, 0f, b =>
			{
				for (int i = 0; i < 4; i++)
				{
					float r = i == 3 ? 0.1f : 0.42f;
					b.Push(Round(i * 120f + b.Random.Between(-12f, 12f), r, i == 3 ? 0.16f : 0f), new Vector3(0f, b.Random.Between(0f, 90f), 0f));
					Soft(b, -0.29f, 0f, -0.29f, 0.29f, 0.17f, 0.29f, i % 2 == 0 ? Surface.Cloth : Surface.ClothTrim);
					if (b.Fine)
					{
						b.Use(Swatch.Gold);
						foreach (float x in new[] { -0.28f, 0.28f }) foreach (float z in new[] { -0.28f, 0.28f }) b.Ball(V(x, 0.085f, z), V(0.022f, 0.022f, 0.022f), 5);
					}
					b.Pop();
				}
			});
		}

		/// <summary>Somebody's skull, about its middle, looking to +z.</summary>
		private static void Skull(PieceBuilder b, Vector3 at, float yaw, float size)
		{
			b.Push(at, new Vector3(0f, yaw, 0f), V(size, size, size));
			b.Use(Surface.Bone);
			b.Ball(V(0f, 0.02f, -0.01f), V(0.07f, 0.075f, 0.085f), 9);
			b.Box(-0.038f, -0.08f, 0.0f, 0.038f, -0.015f, 0.075f, 0.014f);
			b.Use(Swatch.Soot);
			for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.029f, 0.005f, 0.064f), V(0.018f, 0.018f, 0.014f), 6);
			if (b.Fine) b.Hexa(new[] { V(-0.009f, -0.034f, 0.06f), V(0.009f, -0.034f, 0.06f), V(-0.002f, -0.012f, 0.06f), V(0.002f, -0.012f, 0.06f), V(-0.009f, -0.034f, 0.079f), V(0.009f, -0.034f, 0.079f), V(-0.002f, -0.012f, 0.079f), V(0.002f, -0.012f, 0.079f) }, 0f);
			b.Use(Surface.Bone);
			b.Pop();
		}

		// ── Beds: the head at the wall z = 0, the feet towards +z ──

		/// <summary>Mattress, sheet turned down, a blanket hanging over the sides, pillows.</summary>
		private static void Bedding(PieceBuilder b, float half, float y, float z0, float z1, int pillows, Surface cover = Surface.Cloth)
		{
			b.Use(Swatch.Linen);
			b.Box(-half, y, z0, half, y + 0.16f, z1, 0.05f);
			for (int i = 0; i < pillows; i++)
			{
				float x = pillows == 1 ? 0f : (i - 0.5f) * half;
				b.Push(V(x, y + 0.2f, z0 + 0.22f), new Vector3(-14f, b.Random.Between(-6f, 6f), 0f));
				b.Box(-0.29f, -0.06f, -0.17f, 0.29f, 0.06f, 0.17f, 0.055f);
				b.Pop();
			}
			// The sheet folded back over the blanket's edge.
			float edge = z0 + 0.62f;
			b.Box(-half - 0.012f, y + 0.08f, edge - 0.13f, half + 0.012f, y + 0.19f, edge + 0.08f, 0.02f);
			b.Use(cover);
			int across = b.Fine ? 10 : 5, down = b.Fine ? 8 : 4;
			b.Cloth((u, v) =>
			{
				float x = (u - 0.5f) * 2f, side = Math.Max(0f, Math.Abs(x) - 0.8f) * 5f;
				float rumple = Noise(V(x * 3f, 0.3f, v * 5f), 7) * 0.025f;
				return V(Math.Sign(x) * Math.Min(Math.Abs(x) / 0.8f, 1f) * (half + 0.012f) + Math.Sign(x) * side * 0.02f, y + 0.185f + rumple - side * (0.2f + 0.03f * (float)Math.Sin(v * 17f)), edge + (z1 + 0.01f - edge) * v);
			}, across, down);
		}

		private static void AddBeds(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.Bed, Facing.Timber, "Plain Bed", 0.96f, 0.5f, 0f, 2.1f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.48f, 0.4f })
				{
					b.Box(x, 0f, 0f, x + 0.08f, 0.92f, 0.08f, 0.012f, 1, Faces.Bottom, true);
					b.Box(x, 0f, 2.02f, x + 0.08f, 0.55f, 2.1f, 0.012f, 1, Faces.Bottom, true);
					b.Box(x + 0.015f, 0.22f, 0.07f, x + 0.065f, 0.36f, 2.03f, 0.01f, 2, Faces.Ends, true);
				}
				for (int i = 0; i < 3; i++) b.Box(-0.41f, 0.4f + i * 0.155f, 0.02f, 0.41f, 0.54f + i * 0.155f, 0.055f, 0.01f, 0, Faces.None, true);
				b.Box(-0.41f, 0.2f, 2.04f, 0.41f, 0.46f, 2.075f, 0.01f, 0, Faces.None, true);
				Bedding(b, 0.41f, 0.28f, 0.07f, 2.02f, 1);
			});
			Indoor(list, FurniturePart.Bed, Facing.Board, "Carved Bed", 1.06f, 0.55f, 0f, 2.16f, b => Carved(b, 0.53f, 1));
			Indoor(list, FurniturePart.DoubleBed, Facing.Timber, "Plain Double Bed", 1.56f, 0.5f, 0f, 2.1f, b =>
			{
				b.Use(Surface.Log);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Round(V(k * 0.73f, 0f, 0.05f), V(k * 0.73f, 1.12f, 0.05f), 0.062f, 0.052f, 8);
					b.Round(V(k * 0.73f, 0f, 2.05f), V(k * 0.73f, 0.68f, 2.05f), 0.062f, 0.055f, 8);
					b.Round(V(k * 0.72f, 0.3f, 0.04f), V(k * 0.72f, 0.3f, 2.05f), 0.055f, 0.055f, 7, false, false);
				}
				b.Round(V(-0.72f, 1f, 0.05f), V(0.72f, 1f, 0.05f), 0.045f, 0.042f, 7, false, false);
				b.Round(V(-0.72f, 0.58f, 2.05f), V(0.72f, 0.58f, 2.05f), 0.042f, 0.042f, 7, false, false);
				b.Round(V(-0.72f, 0.3f, 2.05f), V(0.72f, 0.3f, 2.05f), 0.045f, 0.042f, 7, false, false);
				for (int i = 0; i < 7; i++) b.Round(V(-0.54f + i * 0.18f, 0.4f, 0.05f), V(-0.54f + i * 0.18f, 1f, 0.05f), 0.02f, 0.02f, 5, false, false);
				Bedding(b, 0.67f, 0.32f, 0.08f, 2f, 2);
				b.Use(Surface.Hide);
				b.Cloth((u, v) => V(-0.62f + 1.24f * u + 0.05f * (float)Math.Sin(v * 9f), 0.53f + 0.015f * Noise(V(u * 5f, 0f, v * 5f), 3), 1.45f + 0.5f * v), 5, 3);
			});
			Indoor(list, FurniturePart.DoubleBed, Facing.Board, "Carved Double Bed", 1.66f, 0.55f, 0f, 2.16f, b => Carved(b, 0.83f, 2));
			Indoor(list, FurniturePart.DoubleBed, Facing.Cloth, "Four Poster", 1.86f, 0.55f, 0f, 2.24f, b =>
			{
				Carved(b, 0.83f, 2, false);
				for (int k = -1; k <= 1; k += 2) foreach (float z in new[] { 0.06f, 2.12f })
				{
					Turned(b, V(k * 0.85f, 0f, z), 2.2f, 0.055f);
					if (!b.Fine && z > 1f) continue;
					// Curtains gathered to the posts with a cord.
					b.Use(Surface.Cloth);
					float at = k * 0.83f, into = z < 1f ? 1f : -1f;
					b.Cloth((u, v) =>
					{
						float pinch = 1f - 0.72f * (float)Math.Exp(-Math.Pow((v - 0.62f) * 4.5f, 2f));
						return V(at + 0.035f * (float)Math.Sin(u * 19f) * pinch, 2.12f - 1.86f * v, z + into * (0.03f + 0.46f * u * pinch));
					}, b.Fine ? 12 : 5, b.Fine ? 8 : 4);
				}
				Wood(b, -0.92f, 2.18f, 0f, 0.92f, 2.26f, 2.2f, 0);
				b.Use(Surface.ClothTrim);
				for (int side = 0; side < 3; side++)
				{
					float length = side == 0 ? 1.84f : 2.18f;
					b.Push(side == 0 ? V(0f, 2.2f, 2.215f) : V(side == 1 ? 0.935f : -0.935f, 2.2f, 1.1f), new Vector3(0f, side == 0 ? 0f : side == 1 ? 90f : -90f, 0f));
					b.Cloth((u, v) => V((u - 0.5f) * length, 0.04f - v * (0.2f + 0.05f * Math.Abs((float)Math.Sin(u * Math.PI * 7f))), 0.008f * (float)Math.Sin(u * 40f)), b.Fine ? 21 : 7, 2);
					b.Pop();
				}
			});

			Indoor(list, FurniturePart.Bunk, Facing.Any, "Bunk Bed", 0.96f, 1.6f, 0f, 2.06f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.48f, 0.4f }) foreach (float z in new[] { 0f, 1.98f }) b.Box(x, 0f, z, x + 0.08f, 1.9f, z + 0.08f, 0.012f, 1, Faces.Bottom, true);
				foreach (float y in new[] { 0.25f, 1.25f })
				{
					b.Use(Surface.Timber);
					foreach (float x in new[] { -0.47f, 0.42f }) b.Box(x, y, 0.07f, x + 0.05f, y + 0.13f, 1.99f, 0.01f, 2, Faces.Ends, true);
					foreach (float z in new[] { 0.02f, 2f })
					{
						b.Box(-0.41f, y, z, 0.41f, y + 0.13f, z + 0.04f, 0.01f, 0, Faces.None, true);
						b.Box(-0.41f, y + 0.36f, z, 0.41f, y + 0.46f, z + 0.035f, 0.01f, 0, Faces.None, true);
					}
					Bedding(b, 0.41f, y + 0.06f, 0.07f, 1.98f, 1, y > 1f ? Surface.Cloth : Surface.ClothTrim);
				}
				// The ladder, on the open side.
				b.Use(Surface.Timber);
				foreach (float z in new[] { 1.38f, 1.74f }) b.Beam(V(0.7f, 0f, z), V(0.5f, 1.62f, z), 0.035f, 0.055f, front, 0.008f);
				for (int i = 0; i < 5; i++) b.Round(V(0.665f - 0.036f * i, 0.28f + 0.29f * i, 1.38f), V(0.665f - 0.036f * i, 0.28f + 0.29f * i, 1.74f), 0.016f, 0.016f, 6, false, false);
			});
			Indoor(list, FurniturePart.Cot, Facing.Cloth, "Camp Cot", 0.8f, 0.4f, 0f, 1.95f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float z in new[] { 0.15f, 0.97f, 1.8f }) for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.36f, 0f, z), V(-k * 0.36f, 0.4f, z + k * 0.02f), 0.035f, 0.03f, front, 0.006f);
				for (int k = -1; k <= 1; k += 2) b.Round(V(k * 0.37f, 0.4f, 0f), V(k * 0.37f, 0.4f, 1.95f), 0.024f, 0.024f, 7);
				b.Use(Surface.Canvas);
				b.Cloth((u, v) => V(-0.385f + 0.77f * u, 0.425f - 0.055f * (float)Math.Sin(Math.PI * u), 0.05f + 1.85f * v), 6, 4);
				b.Use(Surface.Cloth);
				b.Box(-0.33f, 0.39f, 1.15f, 0.33f, 0.47f, 1.75f, 0.035f);
				b.Use(Swatch.Linen);
				b.Box(-0.22f, 0.38f, 0.1f, 0.22f, 0.48f, 0.38f, 0.045f);
			});
			Indoor(list, FurniturePart.Cot, Facing.Thatch, "Straw Bed", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Surface.Hay);
				b.Boulder(V(0f, 0.02f, 1f), V(0.52f, 0.2f, 1.02f), 0.22f, 6, 0f);
				if (b.Fine) for (int i = 0; i < 26; i++) { Vector3 at = V(b.Random.Between(-0.6f, 0.6f), 0.012f, b.Random.Between(0f, 2f)); b.Beam(at, at + Round(b.Random.Between(0f, 360f), 0.17f), 0.008f, 0.006f, up, 0f); }
				b.Use(Surface.Cloth);
				b.Cloth((u, v) => V(-0.46f + 0.92f * u, 0.215f - 0.6f * (u - 0.5f) * (u - 0.5f) + 0.02f * Noise(V(u * 4f, 1f, v * 6f), 5), 0.75f + 1.1f * v + 0.06f * u), b.Fine ? 8 : 4, b.Fine ? 8 : 4);
				b.Use(Swatch.Sack);
				b.Round(V(-0.27f, 0.24f, 0.24f), V(0.27f, 0.25f, 0.28f), 0.1f, 0.095f, 9);
			});
			Indoor(list, FurniturePart.Cot, Facing.Bone, "Fur Bed", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Surface.Hay);
				b.Boulder(V(0f, 0f, 1f), V(0.56f, 0.15f, 1.02f), 0.2f, 5, 0f);
				b.Use(Surface.Hide);
				for (int i = 0; i < 3; i++)
				{
					float turn = i * 0.35f;
					b.Cloth((u, v) => V((u - 0.5f) * (1.15f - 0.25f * (float)Math.Sin(v * 9f + turn)), 0.165f + 0.012f * i - 0.42f * (u - 0.5f) * (u - 0.5f), 0.1f + 0.55f * i + 0.72f * v + 0.09f * (float)Math.Sin(u * 7f + turn)), b.Fine ? 8 : 4, 5);
				}
				b.Use(Swatch.Leather);
				b.Box(-0.23f, 0.13f, 0.05f, 0.21f, 0.27f, 0.33f, 0.05f);
			});
			Indoor(list, FurniturePart.Crib, Facing.Any, "Crib", 0.6f, 0.8f, -0.4f, 0.4f, b =>
			{
				b.Use(Surface.Furniture);
				for (int k = -1; k <= 1; k += 2)
				{
					// Rockers, then the ends with a heart cut out of nothing but patience.
					b.Tube(new[] { V(-0.34f, 0.07f, k * 0.36f), V(-0.17f, 0.012f, k * 0.36f), V(0.17f, 0.012f, k * 0.36f), V(0.34f, 0.07f, k * 0.36f) }, 0.022f, 5);
					b.Extrude(new[] { P(-0.2f, 0.03f), P(0.2f, 0.03f), P(0.29f, 0.66f), P(0.16f, 0.78f), P(0f, 0.84f), P(-0.16f, 0.78f), P(-0.29f, 0.66f) }, k * 0.36f - 0.014f, k * 0.36f + 0.014f, 0.008f, 1);
					for (int i = 0; i < (b.Fine ? 9 : 5); i++)
					{
						float z = -0.32f + 0.64f * i / (b.Fine ? 8f : 4f);
						b.Round(V(k * 0.215f, 0.2f, z), V(k * 0.275f, 0.62f, z), 0.011f, 0.011f, 5, false, false);
					}
					b.Beam(V(k * 0.28f, 0.63f, -0.36f), V(k * 0.28f, 0.63f, 0.36f), 0.035f, 0.035f, up, 0.008f);
					b.Beam(V(k * 0.215f, 0.2f, -0.36f), V(k * 0.215f, 0.2f, 0.36f), 0.035f, 0.05f, up, 0.008f);
				}
				b.Use(Swatch.Linen);
				b.Box(-0.21f, 0.19f, -0.34f, 0.21f, 0.33f, 0.34f, 0.04f);
				b.Use(Surface.ClothTrim);
				b.Box(-0.22f, 0.28f, -0.1f, 0.22f, 0.37f, 0.345f, 0.03f);
			});
			Indoor(list, FurniturePart.Hammock, Facing.Cloth, "Hammock", 0f, 0f, 0f, 0f, b =>
			{
				// Between hooks 1.5 m up, 2.6 m apart along x.
				b.Use(Surface.Canvas);
				b.Cloth((u, v) =>
				{
					float t = u * 2f - 1f, wide = 0.36f * (float)Math.Sqrt(Math.Max(0f, 1f - t * t * 0.94f)), s = v * 2f - 1f;
					return V(t * 1.05f, 0.78f + 0.36f * t * t + 0.16f * s * s * (1f - t * t), s * wide);
				}, b.Fine ? 12 : 6, b.Fine ? 6 : 4);
				b.Use(Surface.Rope);
				for (int k = -1; k <= 1; k += 2) for (int i = 0; i < (b.Fine ? 5 : 2); i++) b.Tube(new[] { V(k * 1.3f, 1.5f, 0f), V(k * 1.04f, 1.17f, (i / (b.Fine ? 4f : 1f) - 0.5f) * 0.18f) }, 0.007f, 3);
				b.Use(Swatch.Linen);
				b.Box(-0.78f, 0.93f, -0.16f, -0.48f, 1.02f, 0.16f, 0.045f);
			});
		}

		/// <summary>A joiner's bed with panelled head and foot.</summary>
		private static void Carved(PieceBuilder b, float half, int pillows, bool posts = true)
		{
			for (int k = -1; k <= 1; k += 2)
			{
				if (posts)
				{
					Turned(b, V(k * (half - 0.05f), 0f, 0.05f), 1.3f, 0.05f);
					Turned(b, V(k * (half - 0.05f), 0f, 2.1f), 0.8f, 0.05f);
					b.Use(Surface.Furniture);
					b.Ball(V(k * (half - 0.05f), 1.34f, 0.05f), V(0.055f, 0.06f, 0.055f), 9);
					b.Ball(V(k * (half - 0.05f), 0.84f, 2.1f), V(0.055f, 0.06f, 0.055f), 9);
				}
				Wood(b, k * (half - 0.05f) - 0.025f, 0.2f, 0.05f, k * (half - 0.05f) + 0.025f, 0.4f, 2.1f, 2);
			}
			int panels = pillows + 1;
			float width = (half * 2f - 0.14f) / panels;
			Wood(b, -half + 0.06f, 0.3f, 0.03f, half - 0.06f, 1.2f, 0.05f, 0);
			Wood(b, -half + 0.06f, 0.2f, 2.09f, half - 0.06f, 0.7f, 2.11f, 0);
			for (int i = 0; i < panels; i++)
			{
				Panel(b, -half + 0.07f + width * i, 0.55f, -half + 0.07f + width * (i + 1), 1.18f, 0.076f);
				Panel(b, -half + 0.07f + width * i, 0.22f, -half + 0.07f + width * (i + 1), 0.7f, 2.136f);
			}
			b.Use(Surface.Furniture);
			b.Extrude(new[] { P(-half + 0.06f, 1.18f), P(half - 0.06f, 1.18f), P(half * 0.6f, 1.3f), P(half * 0.3f, 1.32f), P(0f, 1.46f), P(-half * 0.3f, 1.32f), P(-half * 0.6f, 1.3f) }, 0.025f, 0.075f, 0.012f);
			b.Use(Swatch.Gold);
			if (b.Fine) b.Ball(V(0f, 1.31f, 0.075f), V(0.05f, 0.05f, 0.02f), 9);
			Bedding(b, half - 0.09f, 0.32f, 0.09f, 2.08f, pillows);
		}
	}
}
