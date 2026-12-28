using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Rugs, curtains, pictures, trophies, plants, and what else dresses a room.</summary>
	internal static partial class FurnitureParts
	{
		private static void AddCloth(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.Rug, Facing.Cloth, "Woven Rug", 0f, 0f, 0f, 0f, b =>
			{
				// 2 by 1.3 m, bands and lozenges, a fringe at both ends.
				b.Use(Surface.Cloth);
				b.Box(-1f, 0f, -0.65f, 1f, 0.012f, 0.65f, 0.004f);
				b.Use(Surface.ClothTrim);
				foreach (float z in new[] { -0.56f, 0.52f }) b.Box(-0.95f, 0.01f, z, 0.95f, 0.0145f, z + 0.04f);
				foreach (float x in new[] { -0.92f, 0.88f }) b.Box(x, 0.01f, -0.52f, x + 0.04f, 0.0145f, 0.52f);
				for (int i = 0; i < 3; i++)
				{
					float x = -0.56f + 0.56f * i;
					b.Quad(V(x - 0.24f, 0.0145f, 0f), V(x, 0.0145f, 0.36f), V(x + 0.24f, 0.0145f, 0f), V(x, 0.0145f, -0.36f));
				}
				b.Use(Surface.Cloth);
				for (int i = 0; i < 3; i++)
				{
					float x = -0.56f + 0.56f * i;
					b.Quad(V(x - 0.13f, 0.0165f, 0f), V(x, 0.0165f, 0.2f), V(x + 0.13f, 0.0165f, 0f), V(x, 0.0165f, -0.2f));
				}
				b.Use(Swatch.Cream);
				if (b.Fine) for (int k = -1; k <= 1; k += 2) for (int i = 0; i < 26; i++) b.Beam(V(k * 0.99f, 0.006f, -0.63f + 0.0504f * i), V(k * 1.07f, 0.004f, -0.63f + 0.0504f * i + b.Random.Between(-0.01f, 0.01f)), 0.012f, 0.005f, up, 0f);
			});
			Indoor(list, FurniturePart.Rug, Facing.Board, "Round Rug", 0f, 0f, 0f, 0f, b =>
			{
				// Rags plaited and sewn round and round.
				var rags = new[] { Swatch.Red, Swatch.Cream, Swatch.Blue, Swatch.Leather, Swatch.Cream, Swatch.Green, Swatch.Red };
				for (int i = 0; i < 7; i++)
				{
					float outer = 0.98f - 0.14f * i;
					b.Use(rags[i]);
					b.Lathe(Vector3.zero, new[] { P(outer, 0f), P(outer - 0.02f, 0.016f), P(Math.Max(0f, outer - 0.12f), 0.018f), P(Math.Max(0f, outer - 0.14f), i == 6 ? 0.016f : 0.004f) }, 24, 0f, 360f, 60f);
				}
			});
			Indoor(list, FurniturePart.Rug, Facing.Bone, "Bear Skin", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Surface.Hide);
				b.Boulder(V(0f, 0.012f, -0.05f), V(0.46f, 0.035f, 0.68f), 0.18f, 8);
				for (int k = -1; k <= 1; k += 2)
				{
					// The legs lie out to the sides, thin as the rest.
					b.Push(V(k * 0.42f, 0.01f, 0.42f), new Vector3(0f, k * 58f, 0f));
					b.Boulder(Vector3.zero, V(0.13f, 0.028f, 0.36f), 0.2f, 5);
					b.Pop();
					b.Push(V(k * 0.42f, 0.01f, -0.5f), new Vector3(0f, k * 130f, 0f));
					b.Boulder(Vector3.zero, V(0.15f, 0.028f, 0.36f), 0.2f, 5);
					b.Pop();
				}
				b.Boulder(V(0f, 0.1f, 0.72f), V(0.13f, 0.11f, 0.15f), 0.15f, 5);
				b.Ball(V(0f, 0.075f, 0.87f), V(0.06f, 0.055f, 0.08f), 8);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.1f, 0.2f, 0.68f), V(0.04f, 0.045f, 0.025f), 7);
				b.Use(Swatch.Soot);
				b.Ball(V(0f, 0.095f, 0.945f), V(0.025f, 0.02f, 0.015f), 6);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.055f, 0.14f, 0.83f), V(0.013f, 0.013f, 0.013f), 5);
				b.Use(Surface.Bone);
				if (b.Fine) foreach (Vector2 paw in new[] { P(0.68f, 0.58f), P(-0.68f, 0.58f), P(0.63f, -0.69f), P(-0.63f, -0.69f) }) for (int i = 0; i < 4; i++) b.Tube(new[] { V(paw.x + 0.02f * (i - 1.5f), 0.02f, paw.y), V(paw.x * 1.04f + 0.03f * (i - 1.5f), 0.008f, paw.y * 1.09f) }, 0.007f, 4, new[] { 1f, 0.2f });
			});

			Indoor(list, FurniturePart.Curtain, Facing.Any, "Curtains", 0f, 0f, 0f, 0f, b =>
			{
				// A window's pair, drawn aside: the rod 2.5 m up, 2 m wide.
				b.Use(Surface.Furniture);
				b.Round(V(-1.05f, 2.5f, 0.1f), V(1.05f, 2.5f, 0.1f), 0.02f, 0.02f, 7);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Ball(V(k * 1.08f, 2.5f, 0.1f), V(0.04f, 0.04f, 0.04f), 8);
					b.Use(Swatch.Iron);
					b.Beam(V(k * 0.85f, 2.5f, 0f), V(k * 0.85f, 2.5f, 0.1f), 0.02f, 0.03f, up, 0.004f);
					b.Use(Surface.Cloth);
					int s = k;
					b.Cloth((u, v) =>
					{
						float pinch = 1f - 0.62f * (float)Math.Exp(-Math.Pow((v - 0.6f) * 4f, 2f)), at = s > 0 ? 1f - u : u;
						return V(s * (1f - 0.55f * at * pinch), 2.48f - 2.4f * v, 0.1f + 0.04f * (float)Math.Sin(at * 30f) * (0.6f + 0.4f * v));
					}, b.Fine ? 20 : 8, b.Fine ? 9 : 4);
					b.Use(Surface.ClothTrim);
					b.Box(k > 0 ? 0.77f : -1.01f, 1.02f, 0.04f, k > 0 ? 1.01f : -0.77f, 1.08f, 0.165f, 0.015f);
					b.Use(Surface.Furniture);
				}
			});
			Indoor(list, FurniturePart.Tapestry, Facing.Any, "Tapestry", 0f, 0f, 0f, 0f, b =>
			{
				// 1.6 by 2 m from a rod at 2.6 m: a tree with two beasts under it.
				b.Use(Surface.Furniture);
				b.Round(V(-0.9f, 2.6f, 0.05f), V(0.9f, 2.6f, 0.05f), 0.022f, 0.022f, 7);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.93f, 2.6f, 0.05f), V(0.04f, 0.04f, 0.04f), 7);
				b.Use(Surface.Cloth);
				b.Box(-0.8f, 0.62f, 0.025f, 0.8f, 2.6f, 0.04f, 0.004f);
				b.Use(Surface.ClothTrim);
				foreach (float y in new[] { 0.66f, 2.46f }) b.Box(-0.8f, y, 0.036f, 0.8f, y + 0.07f, 0.045f);
				foreach (float x in new[] { -0.78f, 0.72f }) b.Box(x, 0.73f, 0.036f, x + 0.06f, 2.46f, 0.045f);
				b.Use(Swatch.Gold);
				b.Extrude(new[] { P(-0.05f, 1f), P(0.05f, 1f), P(0.03f, 1.7f), P(-0.03f, 1.7f) }, 0.04f, 0.046f);
				b.Use(Swatch.Green);
				foreach (Vector3 c in new[] { V(0f, 2.05f, 0.24f), V(-0.27f, 1.82f, 0.17f), V(0.27f, 1.82f, 0.17f) }) b.Extrude(Disc(c.x, c.y, c.z, b.Sides(12)), 0.04f, 0.0475f, 0f, -1, false);
				b.Use(Swatch.Gold);
				if (b.Fine) for (int i = 0; i < 9; i++) b.Extrude(Disc(-0.32f + 0.08f * i, 1.85f + 0.16f * (float)Math.Sin(i * 2.2f), 0.024f, 6), 0.046f, 0.05f, 0f, -1, false);
				for (int k = -1; k <= 1; k += 2)
				{
					// A hart standing, head turned back.
					var hart = new[] { P(0.14f, 0.92f), P(0.18f, 0.92f), P(0.2f, 1.14f), P(0.44f, 1.14f), P(0.46f, 0.92f), P(0.5f, 0.92f), P(0.52f, 1.22f), P(0.48f, 1.32f), P(0.26f, 1.31f), P(0.2f, 1.5f), P(0.1f, 1.48f), P(0.13f, 1.42f), P(0.15f, 1.25f) };
					var outline = new List<Vector2>();
					for (int i = 0; i < hart.Length; i++) { Vector2 p = k > 0 ? hart[i] : hart[hart.Length - 1 - i]; outline.Add(P(k * p.x, p.y)); }
					b.Use(Swatch.Cream);
					b.Extrude(outline, 0.04f, 0.046f, 0f, -1, false);
				}
				b.Use(Swatch.Gold);
				if (b.Fine) for (int i = 0; i < 17; i++) b.Round(V(-0.77f + 0.09625f * i, 0.62f, 0.033f), V(-0.77f + 0.09625f * i, 0.54f, 0.033f), 0.01f, 0.014f, 4, false);
			});
			Indoor(list, FurniturePart.Screen, Facing.Any, "Folding Screen", 0f, 0f, 0f, 0f, b =>
			{
				// Three leaves of 0.6 m that stand because they are bent; the pivot is under the middle one.
				b.SolidBetween(-0.85f, 0f, -0.1f, 0.85f, 1.7f, 0.25f);
				for (int i = 0; i < 3; i++)
				{
					b.Push(i == 0 ? V(-0.565f, 0f, 0.14f) : i == 1 ? Vector3.zero : V(0.565f, 0f, 0.14f), new Vector3(0f, i == 0 ? 28f : i == 1 ? 0f : -28f, 0f));
					foreach (float x in new[] { -0.3f, 0.26f }) Wood(b, x, 0f, -0.018f, x + 0.04f, 1.75f, 0.018f, 1, 0.006f);
					foreach (float y in new[] { 0.1f, 0.62f, 1.68f }) Wood(b, -0.26f, y, -0.015f, 0.26f, y + 0.04f, 0.015f, 0, 0.005f);
					Wood(b, -0.26f, 0.14f, -0.007f, 0.26f, 0.62f, 0.007f, 1, 0f);
					b.Use(Swatch.Paper);
					b.Box(-0.26f, 0.66f, -0.005f, 0.26f, 1.68f, 0.005f);
					if (b.Fine)
					{
						// A branch in blossom runs over all three leaves.
						b.Use(Swatch.Leather);
						b.Beam(V(-0.25f, 0.95f + 0.14f * i, 0.006f), V(0.25f, 1.09f + 0.14f * i, 0.006f), 0.022f, 0.006f, front, 0f);
						b.Beam(V(-0.05f, 1.01f + 0.14f * i, 0.006f), V(0.1f, 1.24f + 0.14f * i, 0.006f), 0.012f, 0.006f, front, 0f);
						b.Use(Swatch.FlowerPink);
						for (int k = 0; k < 8; k++) b.Ball(V(b.Random.Between(-0.2f, 0.22f), 1.03f + 0.14f * i + b.Random.Between(-0.04f, 0.2f), 0.006f), V(0.02f, 0.02f, 0.006f), 5);
					}
					b.Pop();
				}
			});

			Indoor(list, FurniturePart.Mirror, Facing.Timber, "Standing Mirror", 0.75f, 1.75f, 0.05f, 0.55f, b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Turned(b, V(k * 0.36f, 0.06f, 0.3f), 1.12f, 0.026f);
					b.Use(Surface.Furniture);
					b.Tube(new[] { V(k * 0.36f, 0.02f, 0.03f), V(k * 0.36f, 0.08f, 0.2f), V(k * 0.36f, 0.08f, 0.4f), V(k * 0.36f, 0.02f, 0.57f) }, 0.03f, 6);
				}
				Wood(b, -0.36f, 0.16f, 0.28f, 0.36f, 0.21f, 0.32f, 0);
				b.Push(V(0f, 1.08f, 0.3f), new Vector3(-9f, 0f, 0f));
				b.Use(Surface.Furniture);
				var frame = new List<Vector2>();
				for (int i = 0; i < b.Sides(20); i++) { StructureMath.SinCos(-360f * i / b.Sides(20), out float s, out float c); frame.Add(P(s * 0.32f, c * 0.72f)); }
				b.Extrude(frame, -0.025f, 0.02f, 0.012f);
				b.Use(Swatch.Steel);
				var glass = new List<Vector2>();
				foreach (Vector2 p in frame) glass.Add(P(p.x * 0.84f, p.y * 0.92f));
				b.Extrude(glass, 0f, 0.025f, 0f, -1, false);
				b.Pop();
			});
			Indoor(list, FurniturePart.Mirror, Facing.Marble, "Gilded Mirror", 0f, 0f, 0f, 0f, b =>
			{
				// Its middle is 1.55 m up.
				b.Use(Swatch.Gold);
				b.Box(-0.42f, 0.95f, 0f, 0.42f, 2.15f, 0.045f, 0.02f);
				b.Use(Swatch.Steel);
				b.Box(-0.34f, 1.03f, 0.03f, 0.34f, 2.07f, 0.048f);
				b.Use(Swatch.Gold);
				b.Extrude(new[] { P(-0.3f, 2.13f), P(0.3f, 2.13f), P(0.2f, 2.24f), P(0.08f, 2.26f), P(0f, 2.36f), P(-0.08f, 2.26f), P(-0.2f, 2.24f) }, 0f, 0.05f, 0.012f);
				if (b.Fine) foreach (float x in new[] { -0.4f, 0.4f }) foreach (float y in new[] { 0.98f, 2.12f }) b.Ball(V(x, y, 0.045f), V(0.05f, 0.05f, 0.025f), 8);
			});

			void Frame(PieceBuilder b, float half, float y0, float y1, Swatch of)
			{
				b.Use(of);
				b.Box(-half - 0.05f, y0 - 0.05f, 0f, -half, y1 + 0.05f, 0.045f, 0.012f, 1);
				b.Box(half, y0 - 0.05f, 0f, half + 0.05f, y1 + 0.05f, 0.045f, 0.012f, 1);
				b.Box(-half, y0 - 0.05f, 0f, half, y0, 0.045f, 0.012f, 0);
				b.Box(-half, y1, 0f, half, y1 + 0.05f, 0.045f, 0.012f, 0);
			}
			void Shape(PieceBuilder b, Swatch of, float z, params Vector2[] outline)
			{
				b.Use(of);
				b.Extrude(outline, 0.01f, z, 0f, -1, false);
			}
			Indoor(list, FurniturePart.Painting, Facing.Timber, "Painting Landscape", 0f, 0f, 0f, 0f, b =>
			{
				Frame(b, 0.5f, 1.35f, 2.05f, Swatch.Leather);
				Shape(b, Swatch.Cream, 0.012f, P(-0.5f, 1.35f), P(0.5f, 1.35f), P(0.5f, 2.05f), P(-0.5f, 2.05f));
				Shape(b, Swatch.FlowerYellow, 0.014f, Disc(0.22f, 1.78f, 0.07f, b.Sides(12)).ToArray());
				Shape(b, Swatch.Blue, 0.016f, P(-0.5f, 1.5f), P(0.5f, 1.5f), P(0.5f, 1.72f), P(0.3f, 1.62f), P(0.12f, 1.74f), P(-0.1f, 1.9f), P(-0.3f, 1.66f), P(-0.5f, 1.78f));
				Shape(b, Swatch.Moss, 0.018f, P(-0.5f, 1.35f), P(0.5f, 1.35f), P(0.5f, 1.55f), P(0.15f, 1.62f), P(-0.2f, 1.52f), P(-0.5f, 1.6f));
				Shape(b, Swatch.Water, 0.02f, P(-0.12f, 1.35f), P(0.2f, 1.35f), P(0.07f, 1.5f), P(0.02f, 1.5f));
				if (b.Fine) for (int i = 0; i < 4; i++) Shape(b, Swatch.Green, 0.021f, P(-0.42f + 0.08f * i, 1.44f + 0.015f * i), P(-0.34f + 0.08f * i, 1.44f + 0.015f * i), P(-0.38f + 0.08f * i, 1.64f + 0.015f * i));
			});
			Indoor(list, FurniturePart.Painting, Facing.Marble, "Painting Portrait", 0f, 0f, 0f, 0f, b =>
			{
				Frame(b, 0.33f, 1.25f, 2.1f, Swatch.Gold);
				Shape(b, Swatch.Earth, 0.012f, P(-0.33f, 1.25f), P(0.33f, 1.25f), P(0.33f, 2.1f), P(-0.33f, 2.1f));
				Shape(b, b.Random.Pick(Swatch.Red, Swatch.Blue, Swatch.Purple), 0.016f, P(-0.27f, 1.25f), P(0.27f, 1.25f), P(0.24f, 1.5f), P(0.1f, 1.58f), P(-0.1f, 1.58f), P(-0.24f, 1.5f));
				Shape(b, Swatch.Soot, 0.018f, Disc(0f, 1.76f, 0.145f, b.Sides(14)).ToArray());
				Shape(b, Swatch.Bread, 0.02f, P(-0.04f, 1.54f), P(0.04f, 1.54f), P(0.045f, 1.62f), P(0.09f, 1.68f), P(0.095f, 1.78f), P(0.05f, 1.86f), P(-0.05f, 1.86f), P(-0.095f, 1.78f), P(-0.09f, 1.68f), P(-0.045f, 1.62f));
				Shape(b, Swatch.Cream, 0.021f, P(-0.1f, 1.54f), P(0.1f, 1.54f), P(0.05f, 1.6f), P(-0.05f, 1.6f));
				if (!b.Fine) return;
				for (int k = -1; k <= 1; k += 2) Shape(b, Swatch.Soot, 0.0225f, Disc(k * 0.035f, 1.755f, 0.01f, 6).ToArray());
				Shape(b, Swatch.Red, 0.0225f, P(-0.025f, 1.675f), P(0.025f, 1.675f), P(0f, 1.688f));
				Shape(b, Swatch.Gold, 0.0225f, P(-0.02f, 1.44f), P(0.02f, 1.44f), P(0f, 1.52f));
			});

			void Plaque(PieceBuilder b)
			{
				b.Use(Surface.Furniture);
				b.Extrude(new[] { P(0f, 1.62f), P(0.17f, 1.74f), P(0.22f, 1.98f), P(0.17f, 2.12f), P(0f, 2.17f), P(-0.17f, 2.12f), P(-0.22f, 1.98f), P(-0.17f, 1.74f) }, 0f, 0.035f, 0.012f, 1);
			}
			Indoor(list, FurniturePart.Trophy, Facing.Timber, "Stag Head", 0f, 0f, 0f, 0f, b =>
			{
				Plaque(b);
				b.Use(Surface.Hide);
				b.Limb(new[] { V(0f, 1.82f, 0.02f), V(0f, 1.93f, 0.17f), V(0f, 2.1f, 0.27f), V(0f, 2.16f, 0.32f) }, new[] { 0.14f, 0.11f, 0.085f, 0.08f }, 9);
				b.Limb(new[] { V(0f, 2.16f, 0.3f), V(0f, 2.12f, 0.43f), V(0f, 2.05f, 0.56f) }, new[] { 0.085f, 0.068f, 0.042f }, 8);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(k * 0.06f, 2.2f, 0.27f), V(k * 0.15f, 2.24f, 0.25f), V(k * 0.23f, 2.22f, 0.25f) }, 0.034f, 5, new[] { 0.6f, 1.2f, 0.1f });
				b.Use(Swatch.Soot);
				b.Ball(V(0f, 2.045f, 0.6f), V(0.028f, 0.022f, 0.02f), 6);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.066f, 2.15f, 0.38f), V(0.014f, 0.016f, 0.016f), 6);
				b.Use(Surface.Bone);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Tube(new[] { V(k * 0.045f, 2.22f, 0.28f), V(k * 0.16f, 2.38f, 0.2f), V(k * 0.33f, 2.5f, 0.2f), V(k * 0.4f, 2.72f, 0.28f) }, 0.02f, 5, new[] { 1.2f, 1f, 0.85f, 0.15f });
					b.Tube(new[] { V(k * 0.08f, 2.27f, 0.25f), V(k * 0.12f, 2.34f, 0.37f), V(k * 0.11f, 2.43f, 0.42f) }, 0.014f, 5, new[] { 1.1f, 0.8f, 0.15f });
					b.Tube(new[] { V(k * 0.2f, 2.41f, 0.2f), V(k * 0.2f, 2.56f, 0.27f), V(k * 0.18f, 2.67f, 0.31f) }, 0.014f, 5, new[] { 1.1f, 0.8f, 0.15f });
					b.Tube(new[] { V(k * 0.33f, 2.5f, 0.2f), V(k * 0.46f, 2.58f, 0.2f), V(k * 0.52f, 2.67f, 0.23f) }, 0.013f, 5, new[] { 1.1f, 0.8f, 0.15f });
				}
			});
			Indoor(list, FurniturePart.Trophy, Facing.Bone, "Beast Skull", 0f, 0f, 0f, 0f, b =>
			{
				Plaque(b);
				b.Use(Surface.Bone);
				b.Limb(new[] { V(0f, 1.98f, 0.06f), V(0f, 1.94f, 0.22f), V(0f, 1.84f, 0.42f) }, new[] { 0.13f, 0.1f, 0.05f }, 9);
				b.Limb(new[] { V(0f, 1.82f, 0.08f), V(0f, 1.74f, 0.24f), V(0f, 1.74f, 0.38f) }, new[] { 0.06f, 0.05f, 0.035f }, 7);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Tube(new[] { V(k * 0.1f, 2.05f, 0.08f), V(k * 0.28f, 2.12f, 0.1f), V(k * 0.4f, 2.28f, 0.16f), V(k * 0.36f, 2.44f, 0.24f) }, 0.042f, 6, new[] { 1.2f, 1f, 0.7f, 0.1f });
					b.Tube(new[] { V(k * 0.045f, 1.76f, 0.38f), V(k * 0.07f, 1.83f, 0.43f), V(k * 0.06f, 1.92f, 0.44f) }, 0.014f, 5, new[] { 1.2f, 0.9f, 0.1f });
				}
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.075f, 1.985f, 0.19f), V(0.035f, 0.03f, 0.035f), 7);
				for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.02f, 1.87f, 0.43f), V(0.014f, 0.016f, 0.014f), 5);
			});
			Indoor(list, FurniturePart.Trophy, Facing.Metal, "Shield And Swords", 0f, 0f, 0f, 0f, b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(0f, 1.95f, 0.02f + 0.012f * k), new Vector3(0f, 0f, k * 42f));
					Sword(b, V(0f, -0.62f, 0f));
					b.Pop();
				}
				b.Use(Swatch.Steel);
				var rim = new[] { P(0f, 1.6f), P(0.17f, 1.74f), P(0.25f, 1.98f), P(0.25f, 2.22f), P(-0.25f, 2.22f), P(-0.25f, 1.98f), P(-0.17f, 1.74f) };
				b.Extrude(rim, 0.05f, 0.085f, 0.012f);
				b.Use(Surface.Cloth);
				var field = new List<Vector2>();
				foreach (Vector2 p in rim) field.Add(P(p.x * 0.88f, 1.95f + (p.y - 1.95f) * 0.88f));
				b.Extrude(field, 0.05f, 0.09f, 0f, -1, false);
				b.Use(Swatch.Gold);
				b.Extrude(new[] { P(-0.22f, 1.93f), P(0f, 2.05f), P(0.22f, 1.93f), P(0.22f, 2.01f), P(0f, 2.13f), P(-0.22f, 2.01f) }, 0.05f, 0.095f, 0f, -1, false);
			});

			list.Add(FurniturePart.Planter, Facing.Any, "Potted Bush", b =>
			{
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 0.4f, 0.2f);
				ClayPot(b, 0.22f, 0.34f);
				b.Use(Surface.Leaves);
				b.Boulder(V(0f, 0.62f, 0f), V(0.32f, 0.34f, 0.32f), 0.3f, 6);
				b.Use(Swatch.FlowerPink);
				if (b.Fine) for (int i = 0; i < 12; i++) b.Ball(V(0f, 0.62f, 0f) + StructureMath.Unit(V(b.Random.Between(-1f, 1f), b.Random.Between(-0.2f, 1f), b.Random.Between(-1f, 1f))) * 0.31f, V(0.028f, 0.028f, 0.028f), 5);
			});
			list.Add(FurniturePart.Planter, Facing.Thatch, "Potted Palm", b =>
			{
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 0.4f, 0.2f);
				ClayPot(b, 0.24f, 0.38f);
				b.Use(Surface.Palm);
				b.Tube(new[] { V(0f, 0.32f, 0f), V(0.03f, 0.7f, 0.01f), V(0f, 1.1f, 0f) }, 0.045f, 6, new[] { 1.2f, 0.9f, 0.7f });
				b.Use(Swatch.Leaf);
				for (int i = 0; i < (b.Fine ? 9 : 6); i++)
				{
					float a = i * 360f / (b.Fine ? 9f : 6f) + b.Random.Between(-12f, 12f), rise = b.Random.Between(0.15f, 0.45f);
					b.Sweep(new[] { V(0f, 1.08f, 0f), V(0f, 1.08f + rise, 0f) + Round(a, 0.22f), V(0f, 1.05f + rise, 0f) + Round(a, 0.48f), V(0f, 0.8f + rise, 0f) + Round(a, 0.66f) }, new[] { P(0f, 0.008f), P(0.075f, -0.012f), P(0f, 0f), P(-0.075f, -0.012f) }, up, new[] { 0.25f, 1f, 0.8f, 0.05f }, true, 20f);
				}
			});
			list.Add(FurniturePart.Planter, Facing.Timber, "Flower Box", b =>
			{
				b.SolidBetween(-0.5f, 0f, -0.15f, 0.5f, 0.35f, 0.15f);
				b.Use(Surface.Timber);
				b.Box(-0.5f, 0f, -0.16f, 0.5f, 0.3f, 0.16f, 0.012f, 0, Faces.Bottom, true);
				b.Use(Swatch.Earth);
				b.Box(-0.47f, 0.28f, -0.13f, 0.47f, 0.31f, 0.13f);
				b.Use(Surface.Leaves);
				for (int i = 0; i < (b.Middling ? 5 : 2); i++) b.Boulder(V(-0.38f + (b.Middling ? 0.19f : 0.6f) * i, 0.36f, 0f), V(b.Middling ? 0.13f : 0.3f, 0.12f, 0.14f), 0.3f, 3);
				var blooms = new[] { Swatch.FlowerWhite, Swatch.FlowerYellow, Swatch.FlowerPink, Swatch.Red };
				if (b.Middling) for (int i = 0; i < (b.Fine ? 22 : 8); i++)
				{
					Vector3 foot = V(b.Random.Between(-0.44f, 0.44f), 0.42f, b.Random.Between(-0.12f, 0.12f)), top = foot + V(0f, b.Random.Between(0.03f, 0.14f), 0f);
					if (b.Fine) { b.Use(Swatch.Leaf); b.Beam(foot, top, 0.006f, 0.006f, front, 0f); }
					b.Use(blooms[i % 4]);
					b.Ball(top, V(0.03f, 0.018f, 0.03f), 6);
				}
			});
		}

		private static void ClayPot(PieceBuilder b, float r, float tall)
		{
			b.Use(Swatch.Clay);
			b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(r * 0.68f, 0f), P(r * 0.92f, tall * 0.82f), P(r * 1.05f, tall * 0.84f), P(r * 1.05f, tall), P(r * 0.93f, tall), P(r * 0.9f, tall * 0.9f) }, 13);
			b.Use(Swatch.Earth);
			b.Lathe(V(0f, tall * 0.9f, 0f), new[] { P(r * 0.93f, 0f), P(0f, 0.02f) }, 12);
		}

		/// <summary>A sword that stands on its point at the place.</summary>
		private static void Sword(PieceBuilder b, Vector3 at, float size = 1f)
		{
			b.Push(at, default, V(size, size, size));
			b.Use(Swatch.Steel);
			b.Extrude(new[] { P(0f, 0f), P(0.025f, 0.09f), P(0.03f, 0.82f), P(-0.03f, 0.82f), P(-0.025f, 0.09f) }, -0.006f, 0.006f, 0.004f);
			b.Use(Swatch.Brass);
			b.Box(-0.115f, 0.81f, -0.014f, 0.115f, 0.845f, 0.014f, 0.007f);
			b.Ball(V(0f, 1.03f, 0f), V(0.028f, 0.028f, 0.02f), 7);
			b.Use(Swatch.Leather);
			b.Round(V(0f, 0.84f, 0f), V(0f, 1.01f, 0f), 0.017f, 0.015f, 6);
			b.Pop();
		}

		private static void Axe(PieceBuilder b, Vector3 at, float tall)
		{
			b.Push(at);
			b.Use(Surface.Furniture);
			b.Round(Vector3.zero, V(0f, tall, 0f), 0.017f, 0.015f, 6);
			b.Use(Swatch.Steel);
			b.Extrude(new[] { P(-0.02f, tall - 0.15f), P(0.05f, tall - 0.15f), P(0.17f, tall - 0.24f), P(0.2f, tall - 0.1f), P(0.17f, tall + 0.03f), P(0.05f, tall - 0.06f), P(-0.02f, tall - 0.06f) }, -0.011f, 0.011f, 0.007f);
			b.Pop();
		}

		private static void Spear(PieceBuilder b, Vector3 foot, Vector3 head)
		{
			Vector3 along = StructureMath.Unit(head - foot);
			b.Use(Surface.Furniture);
			b.Round(foot, head, 0.016f, 0.014f, 6);
			b.Use(Swatch.Steel);
			b.Sweep(new[] { head - along * 0.03f, head + along * 0.09f, head + along * 0.27f }, new[] { P(0f, 0.01f), P(0.035f, 0f), P(0f, -0.01f), P(-0.035f, 0f) }, front, new[] { 0.5f, 1f, 0.05f }, true, 10f);
		}

		private static void Bow(PieceBuilder b, Vector3 middle, float tall, bool strung = true)
		{
			b.Push(middle);
			b.Use(Surface.Furniture);
			b.Tube(new[] { V(-0.12f, -tall * 0.5f, 0f), V(0.02f, -tall * 0.36f, 0f), V(0.09f, -tall * 0.12f, 0f), V(0.09f, tall * 0.12f, 0f), V(0.02f, tall * 0.36f, 0f), V(-0.12f, tall * 0.5f, 0f) }, 0.017f, 5, new[] { 0.4f, 0.9f, 1.1f, 1.1f, 0.9f, 0.4f });
			b.Use(Swatch.Leather);
			b.Round(V(0.09f, -0.06f, 0f), V(0.09f, 0.06f, 0f), 0.022f, 0.022f, 6);
			b.Use(Swatch.Linen);
			if (strung) b.Beam(V(-0.12f, -tall * 0.49f, 0f), V(-0.12f, tall * 0.49f, 0f), 0.005f, 0.005f, front, 0f);
			b.Pop();
		}

		private static void Arrow(PieceBuilder b, Vector3 tail, Vector3 head)
		{
			Vector3 along = StructureMath.Unit(head - tail);
			b.Use(Swatch.Straw);
			b.Beam(tail, head, 0.008f, 0.008f, Math.Abs(along.y) > 0.8f ? front : up, 0f);
			b.Use(Swatch.FlowerWhite);
			b.Beam(tail + along * 0.02f, tail + along * 0.12f, 0.035f, 0.003f, Math.Abs(along.y) > 0.8f ? front : up, 0f);
		}

		private static void AddWalls(List<BuiltinPiece> list)
		{
			Indoor(list, FurniturePart.WeaponRack, Facing.Timber, "Weapon Rack", 1.5f, 1.3f, 0f, 0.5f, b =>
			{
				b.Use(Surface.Timber);
				foreach (float x in new[] { -0.75f, 0.68f })
				{
					b.Box(x, 0f, 0.02f, x + 0.07f, 1.3f, 0.1f, 0.01f, 1, Faces.Bottom, true);
					b.Beam(V(x + 0.035f, 0.05f, 0.5f), V(x + 0.035f, 0.95f, 0.09f), 0.055f, 0.06f, front, 0.01f);
					b.Box(x, 0f, 0.02f, x + 0.07f, 0.07f, 0.55f, 0.01f, 2, Faces.Bottom, true);
				}
				b.Box(-0.76f, 1.08f, 0.09f, 0.76f, 1.16f, 0.16f, 0.01f, 0, Faces.None, true);
				b.Box(-0.76f, 0.09f, 0.34f, 0.76f, 0.16f, 0.46f, 0.01f, 0, Faces.None, true);
				Vector3 foot = V(0f, 0.15f, 0.4f);
				for (int i = 0; i < 6; i++)
				{
					float x = -0.6f + 0.24f * i;
					b.Push(V(x, foot.y, foot.z), new Vector3(-14f, 0f, 0f));
					if (i % 3 == 0) Spear(b, Vector3.zero, V(0f, 1.6f, 0f));
					else if (i % 3 == 1) Sword(b, Vector3.zero, 1.05f);
					else Axe(b, Vector3.zero, 1.15f);
					b.Pop();
				}
			});
			Indoor(list, FurniturePart.WeaponRack, Facing.Board, "Wall Weapons", 0f, 0f, 0f, 0f, b =>
			{
				// Swords lying on pegs, one above the other, from 1 to 2 m up.
				Wood(b, -0.52f, 0.95f, 0f, -0.44f, 2.05f, 0.03f, 1);
				Wood(b, 0.3f, 0.95f, 0f, 0.38f, 2.05f, 0.03f, 1);
				for (int i = 0; i < 4; i++)
				{
					float y = 1.1f + 0.27f * i;
					foreach (float x in new[] { -0.48f, 0.34f }) { b.Use(Surface.Furniture); b.Round(V(x, y - 0.045f, 0.02f), V(x, y - 0.02f, 0.13f), 0.013f, 0.012f, 6); }
					b.Push(V(i % 2 == 0 ? 0.55f : -0.55f, y, 0.075f), new Vector3(0f, 0f, i % 2 == 0 ? 90f : -90f));
					if (i == 1) Axe(b, Vector3.zero, 1.05f);
					else Sword(b, Vector3.zero, 1.05f);
					b.Pop();
				}
			});

			void Stand(PieceBuilder b)
			{
				b.Use(Surface.Timber);
				b.Beam(V(-0.28f, 0.03f, 0f), V(0.28f, 0.03f, 0f), 0.07f, 0.06f, up, 0.01f);
				b.Beam(V(0f, 0.03f, -0.28f), V(0f, 0.03f, 0.28f), 0.07f, 0.06f, up, 0.01f);
				b.Round(V(0f, 0.03f, 0f), V(0f, 1.6f, 0f), 0.032f, 0.028f, 7);
				b.Beam(V(-0.24f, 1.38f, 0f), V(0.24f, 1.38f, 0f), 0.05f, 0.05f, up, 0.01f);
			}
			Indoor(list, FurniturePart.ArmourStand, Facing.Metal, "Plate Armour", 0.6f, 1.8f, -0.25f, 0.25f, b =>
			{
				Stand(b);
				b.Use(Swatch.Steel);
				b.Body(new[] { V(0f, 0.86f, 0f), V(0f, 0.98f, 0f), V(0f, 1.12f, 0.01f), V(0f, 1.28f, 0.02f), V(0f, 1.42f, 0f), V(0f, 1.47f, 0f) }, new[] { P(0.23f, 0.17f), P(0.18f, 0.135f), P(0.175f, 0.14f), P(0.225f, 0.165f), P(0.19f, 0.12f), P(0.1f, 0.09f) }, 14);
				b.Lathe(V(0f, 1.52f, 0.01f), new[] { P(0.1f, 0f), P(0.115f, 0.08f), P(0.118f, 0.18f), P(0.085f, 0.27f), P(0f, 0.31f) }, 12, 0f, 360f, 50f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Ball(V(k * 0.25f, 1.4f, 0f), V(0.1f, 0.09f, 0.1f), 10);
					b.Limb(new[] { V(k * 0.28f, 1.36f, 0f), V(k * 0.31f, 1.14f, 0.01f), V(k * 0.3f, 0.9f, 0.05f) }, new[] { 0.062f, 0.052f, 0.05f }, 8);
					b.Hexa(new[] { V(k * 0.12f - 0.09f, 0.68f, 0.1f), V(k * 0.12f + 0.09f, 0.68f, 0.1f), V(k * 0.11f - 0.1f, 0.9f, 0.11f), V(k * 0.11f + 0.1f, 0.9f, 0.11f), V(k * 0.12f - 0.09f, 0.68f, 0.145f), V(k * 0.12f + 0.09f, 0.68f, 0.145f), V(k * 0.11f - 0.1f, 0.9f, 0.18f), V(k * 0.11f + 0.1f, 0.9f, 0.18f) }, 0.012f);
				}
				b.Use(Swatch.Soot);
				b.Box(-0.075f, 1.665f, 0.1f, 0.075f, 1.68f, 0.133f);
				b.Use(Swatch.Brass);
				if (b.Fine) { b.Box(-0.008f, 1.56f, 0.115f, 0.008f, 1.8f, 0.137f, 0.003f); for (int i = 0; i < 8; i++) b.Ball(V(-0.05f + 0.1f * (i % 2), 1.57f + 0.02f * (i / 2), 0.115f), V(0.007f, 0.007f, 0.007f), 4); }
				b.Use(Swatch.Leather);
				b.Push(V(0f, 0.95f, 0.005f), default, V(1f, 1f, 0.8f));
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.2f, 0f), P(0.21f, 0.01f), P(0.208f, 0.04f), P(0.2f, 0.05f), P(0f, 0.05f) }, 12);
				b.Pop();
			});
			Indoor(list, FurniturePart.ArmourStand, Facing.Cloth, "Mail And Shield", 0.7f, 1.8f, -0.25f, 0.35f, b =>
			{
				Stand(b);
				b.Use(Surface.Metal);
				b.Body(new[] { V(0f, 0.62f, 0f), V(0f, 0.95f, 0f), V(0f, 1.25f, 0f), V(0f, 1.41f, 0f), V(0f, 1.47f, 0f) }, new[] { P(0.27f, 0.2f), P(0.2f, 0.15f), P(0.22f, 0.15f), P(0.19f, 0.11f), P(0.09f, 0.08f) }, 14, 7, 0.02f, 3);
				for (int k = -1; k <= 1; k += 2) b.Limb(new[] { V(k * 0.18f, 1.4f, 0f), V(k * 0.31f, 1.27f, 0f), V(k * 0.35f, 1.08f, 0.01f) }, new[] { 0.08f, 0.085f, 0.075f }, 8);
				b.Use(Swatch.Leather);
				b.Lathe(V(0f, 0.98f, 0f), new[] { P(0.2f, 0f), P(0.218f, 0.008f), P(0.218f, 0.042f), P(0.2f, 0.05f) }, 12);
				b.Use(Swatch.Steel);
				b.Lathe(V(0f, 1.6f, 0f), new[] { P(0.115f, 0f), P(0.12f, 0.02f), P(0.11f, 0.12f), P(0.06f, 0.21f), P(0f, 0.27f) }, 12, 0f, 360f, 50f);
				b.Box(-0.012f, 1.5f, 0.108f, 0.012f, 1.68f, 0.124f, 0.004f);
				// The shield leans on the foot.
				b.Push(V(-0.2f, 0.02f, 0.34f), new Vector3(12f, 0f, 0f));
				b.Use(Surface.Cloth);
				b.Extrude(new[] { P(0f, 0f), P(0.2f, 0.2f), P(0.26f, 0.45f), P(0.26f, 0.68f), P(-0.26f, 0.68f), P(-0.26f, 0.45f), P(-0.2f, 0.2f) }, -0.015f, 0.015f, 0.006f);
				b.Use(Surface.ClothTrim);
				b.Box(-0.035f, 0.05f, 0.012f, 0.035f, 0.67f, 0.0185f);
				b.Box(-0.255f, 0.42f, 0.012f, 0.255f, 0.49f, 0.018f);
				b.Pop();
			});

			Indoor(list, FurniturePart.BowRack, Facing.Timber, "Bow Rack", 1.4f, 1.9f, 0f, 0.35f, b =>
			{
				Wood(b, -0.7f, 0.55f, 0f, 0.7f, 0.66f, 0.04f, 0);
				Wood(b, -0.7f, 1.55f, 0f, 0.7f, 1.66f, 0.04f, 0);
				for (int i = 0; i < 5; i++)
				{
					float x = -0.56f + 0.28f * i;
					b.Use(Surface.Furniture);
					foreach (float y in new[] { 0.6f, 1.6f }) b.Round(V(x + 0.02f, y, 0.03f), V(x + 0.02f, y + 0.02f, 0.16f), 0.014f, 0.012f, 6);
					Bow(b, V(x, 1.12f, 0.1f), 1.45f + 0.06f * (i % 3));
				}
			});
			Indoor(list, FurniturePart.BowRack, Facing.Log, "Arrow Tubs", 0.9f, 0.6f, 0.05f, 0.45f, b =>
			{
				for (int t = 0; t < 2; t++)
				{
					Vector3 at = V(-0.23f + 0.46f * t, 0f, 0.25f);
					Cask(b, at, 0.55f, 0.19f);
					for (int i = 0; i < (b.Fine ? 14 : 6); i++)
					{
						Vector3 lean = Round(i * 137.5f, 0.03f * (float)Math.Sqrt(i));
						Arrow(b, at + lean * 1.7f + V(0f, 0.98f + b.Random.Between(-0.05f, 0.05f), 0f), at + lean + V(0f, 0.4f, 0f));
					}
				}
			});
			Indoor(list, FurniturePart.ToolRack, Facing.Any, "Tool Rack", 0f, 0f, 0f, 0f, b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.7f, 1.05f, 0f, 0.7f, 1.95f, 0.025f, 0.006f, 0, Faces.None, true);
				b.Use(Swatch.Iron);
				for (int i = 0; i < 7; i++) b.Round(V(-0.58f + 0.19f * i, 1.84f, 0.02f), V(-0.58f + 0.19f * i, 1.86f, 0.08f), 0.007f, 0.007f, 4);
				for (int i = 0; i < 7; i++)
				{
					Vector3 at = V(-0.58f + 0.19f * i, 1.8f, 0.05f);
					b.Use(Surface.Furniture);
					if (i == 2)
					{
						// A frame saw.
						b.Beam(at + V(-0.05f, 0f, 0f), at + V(-0.05f, -0.6f, 0f), 0.02f, 0.03f, front, 0.004f);
						b.Beam(at + V(0.08f, 0f, 0f), at + V(0.08f, -0.6f, 0f), 0.02f, 0.03f, front, 0.004f);
						b.Beam(at + V(-0.06f, -0.3f, 0f), at + V(0.09f, -0.3f, 0f), 0.025f, 0.02f, up, 0.004f);
						b.Use(Swatch.Steel);
						b.Beam(at + V(-0.05f, -0.58f, 0f), at + V(0.08f, -0.58f, 0f), 0.004f, 0.045f, up, 0f);
						continue;
					}
					b.Round(at + V(0f, 0.04f, 0f), at + V(0f, -0.3f, 0f), 0.014f, 0.016f, 6);
					b.Use(Swatch.Steel);
					switch (i % 4)
					{
						case 0: b.Box(at.x - 0.065f, at.y - 0.02f, at.z - 0.022f, at.x + 0.065f, at.y + 0.03f, at.z + 0.022f, 0.007f); break;
						case 1: b.Extrude(new[] { P(at.x - 0.02f, at.y - 0.5f), P(at.x + 0.02f, at.y - 0.5f), P(at.x + 0.014f, at.y - 0.29f), P(at.x - 0.014f, at.y - 0.29f) }, at.z - 0.006f, at.z + 0.006f, 0.003f); break;
						case 2: b.Tube(new[] { at + V(-0.05f, -0.44f, 0f), at + V(-0.02f, -0.3f, 0f), at + V(0.02f, -0.3f, 0f), at + V(0.05f, -0.44f, 0f), at + V(0f, -0.5f, 0f) }, 0.011f, 4); break;
						default: b.Extrude(new[] { P(at.x - 0.01f, at.y - 0.08f), P(at.x + 0.1f, at.y - 0.12f), P(at.x + 0.11f, at.y + 0.04f), P(at.x - 0.01f, at.y + 0.01f) }, at.z - 0.01f, at.z + 0.01f, 0.006f); break;
					}
				}
			});
			Indoor(list, FurniturePart.CoatPegs, Facing.Any, "Coat Pegs", 0f, 0f, 0f, 0f, b =>
			{
				Wood(b, -0.6f, 1.68f, 0f, 0.6f, 1.8f, 0.025f, 0);
				for (int i = 0; i < 5; i++) { b.Use(Surface.Furniture); b.Round(V(-0.48f + 0.24f * i, 1.73f, 0.02f), V(-0.48f + 0.24f * i, 1.77f, 0.11f), 0.013f, 0.017f, 6); }
				b.Use(Surface.Cloth);
				b.Cloth((u, v) => V(-0.48f + (u - 0.5f) * (0.1f + 0.42f * (float)Math.Sqrt(v)), 1.76f - 1.05f * v, 0.07f + 0.035f * (float)Math.Sin(u * 22f) * v + 0.03f * v), b.Fine ? 14 : 6, 5);
				b.Use(Swatch.Leather);
				b.Lathe(V(0f, 1.6f, 0.18f), new[] { P(0.17f, 0f), P(0.175f, 0.012f), P(0.09f, 0.03f), P(0.08f, 0.13f), P(0f, 0.16f) }, 11);
				b.Tube(new[] { V(0.24f, 1.77f, 0.09f), V(0.17f, 1.5f, 0.06f), V(0.2f, 1.24f, 0.07f), V(0.3f, 1.24f, 0.07f), V(0.31f, 1.5f, 0.06f), V(0.24f, 1.77f, 0.09f) }, 0.011f, 4);
				b.Box(0.14f, 1.06f, 0.03f, 0.36f, 1.28f, 0.12f, 0.03f);
			});
		}
	}
}
