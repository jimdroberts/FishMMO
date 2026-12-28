using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What people put before a room in the rock.</summary>
	internal static partial class CaveParts
	{
		private static void Fronts(List<BuiltinPiece> list)
		{
			list.Add(CavePart.HallFrame, Facing.Any, "Rock Door Frame", b =>
			{
				// Lines the door of the cliff's hall: posts, a heavy lintel, a sill, the leaf swung back against the inner wall. The face at z = 0.
				b.Use(Surface.Timber);
				float half = HallDoorWide * 0.5f;
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half - 0.13f : -half - 0.12f, -0.05f, -0.30f, k > 0 ? half + 0.12f : -half + 0.13f, HallDoorHigh - 0.1f, 0.12f, 0.02f, 1, Faces.Bottom);
				b.Box(-half - 0.32f, HallDoorHigh - 0.32f, -0.32f, half + 0.32f, HallDoorHigh + 0.05f, 0.17f, 0.03f, 0);
				b.Use(Surface.Planks);
				int boards = b.Middling ? 5 : 1;
				for (int i = 0; i < boards; i++)
				{
					float w = 1.32f / boards, z = -0.34f - w * (i + 0.5f);
					b.Box(-half + 0.13f, 0.03f, z - w * 0.48f, -half + 0.19f, HallDoorHigh - 0.36f, z + w * 0.48f, 0.008f, 1);
				}
				b.Use(Surface.Metal);
				if (b.Middling) foreach (float y in new[] { 0.45f, 2.05f }) b.Box(-half + 0.185f, y, -1.6f, -half + 0.205f, y + 0.09f, -0.34f, 0.004f, 2);
				for (int k = -1; k <= 1; k += 2) b.SolidBetween(k > 0 ? half - 0.13f : -half - 0.12f, 0f, -0.30f, k > 0 ? half + 0.12f : -half + 0.13f, HallDoorHigh, 0.12f);
				b.SolidBetween(-half, 0f, -1.65f, -half + 0.2f, 2.5f, -0.34f);
			});
			list.Add(CavePart.RockWindow, Facing.Any, "Rock Window", b =>
			{
				// A window cut in the rock: a stone frame, leaded glass with light behind it, open shutters. The sill at y = 0, the face at z = 0.
				b.Use(Surface.Carved);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? 0.45f : -0.62f, 0f, -0.1f, k > 0 ? 0.62f : -0.45f, 1.30f, 0.09f, 0.02f, 1, Faces.Back);
				b.Box(-0.70f, 1.28f, -0.1f, 0.70f, 1.48f, 0.13f, 0.025f, 0, Faces.Back);
				b.Box(-0.76f, -0.14f, -0.1f, 0.76f, 0.02f, 0.20f, 0.025f, 0, Faces.Back);
				b.Use(Surface.Glass);
				b.Quad(V(-0.46f, 0f, 0.01f), V(0.46f, 0f, 0.01f), V(0.46f, 1.3f, 0.01f), V(-0.46f, 1.3f, 0.01f));
				if (b.Middling)
				{
					b.Use(Surface.Timber);
					b.Box(-0.025f, 0f, 0f, 0.025f, 1.3f, 0.05f, 0.006f, 1);
					b.Box(-0.46f, 0.62f, 0f, 0.46f, 0.67f, 0.05f, 0.006f, 0);
				}
				b.Use(Surface.Planks);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(V(k * 0.62f, 0f, 0.09f), V(0f, k * -14f, 0f));
					b.Box(k > 0 ? 0.01f : -0.53f, 0.03f, 0f, k > 0 ? 0.53f : -0.01f, 1.27f, 0.035f, 0.008f, 1);
					b.Use(Surface.Timber);
					if (b.Middling) foreach (float y in new[] { 0.2f, 1.02f }) b.Box(k > 0 ? 0.04f : -0.50f, y, 0.03f, k > 0 ? 0.50f : -0.04f, y + 0.08f, 0.06f, 0.006f, 0);
					b.Use(Surface.Planks);
					b.Pop();
				}
				b.Mark(MarkKind.Window, V(0f, 0.7f, 0.05f), 0.8f);
			});
			list.Add(CavePart.PorchLean, Facing.Any, "Rock Porch Roof", b =>
			{
				// Lies on two posts 2.6 m out and in a groove of the rock: 5.4 m wide, its front beam's foot at the pivot's height.
				b.Use(Surface.Timber);
				b.Box(-2.65f, 0f, 2.5f, 2.65f, 0.20f, 2.7f, 0.02f, 0);
				b.Box(-2.65f, 0.86f, -0.12f, 2.65f, 1.06f, 0.10f, 0.02f, 0);
				int rafters = b.Middling ? 7 : 3;
				for (int i = 0; i < rafters; i++)
				{
					float x = -2.45f + 4.9f * i / (rafters - 1);
					b.Beam(V(x, 1.10f, 0f), V(x, 0.13f, 3.0f), 0.10f, 0.14f, V(0f, 1f, 0f), 0.012f);
				}
				b.Use(Surface.Shingle);
				int rows = b.Fine ? 8 : b.Middling ? 5 : 1;
				for (int i = 0; i < rows; i++)
				{
					float t0 = i / (float)rows, t1 = (i + 1.25f) / rows;
					b.Beam(V(0f, 1.24f - 0.99f * t0, -0.05f + 3.2f * t0), V(0f, 1.26f - 0.99f * Math.Min(1f, t1), -0.05f + 3.2f * Math.Min(1f, t1)), 5.4f, 0.05f, V(0f, 1f, 0.3f), 0.01f);
				}
				b.SolidBetween(-2.65f, 0f, 2.5f, 2.65f, 0.3f, 2.7f);
			});
			list.Add(CavePart.CliffStair, Facing.Any, "Cliff Stair", b =>
			{
				// One storey of open steps up along a cliff: 3.2 m high, 4.8 m long, 1.5 m wide, climbing to -z, its own posts under it and a rail on both sides.
				const int steps = 16;
				const float tread = 0.30f, riser = 0.20f;
				b.Use(Surface.Planks);
				for (int i = 0; i < steps && b.Middling; i++) b.Box(-0.72f, (i + 1) * riser - 0.05f, -(i + 1) * tread - 0.03f, 0.72f, (i + 1) * riser, -i * tread, 0.008f, 0);
				b.Use(Surface.Timber);
				if (!b.Middling) b.Quad(V(-0.72f, 0f, 0f), V(0.72f, 0f, 0f), V(0.72f, 3.2f, -4.8f), V(-0.72f, 3.2f, -4.8f), 0);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.75f, -0.08f, 0.05f), V(k * 0.75f, 3.06f, -4.78f), 0.07f, 0.30f, V(0f, 1f, 0f), 0.012f);
					b.Beam(V(k * 0.80f, 1.0f, -0.05f), V(k * 0.80f, 4.15f, -4.78f), 0.07f, 0.08f, V(0f, 1f, 0f), 0.012f);
					b.Beam(V(k * 0.80f, 0.55f, -0.05f), V(k * 0.80f, 3.70f, -4.78f), 0.04f, 0.06f, V(0f, 1f, 0f), 0.008f);
					for (int i = 0; i < 4; i++)
					{
						float t = i / 3f, z = -0.06f - 4.68f * t, y = 3.15f * t;
						b.Box(k * 0.80f - 0.05f, y - 0.1f, z - 0.05f, k * 0.80f + 0.05f, y + 1.08f, z + 0.05f, 0.012f, 1);
					}
					// A rail on a slope: three boxes that climb with it.
					for (int i = 0; i < 6; i++) b.SolidBetween(k * 0.80f - 0.05f, 0.8f * i * 0.667f, -(i + 1) * 0.8f, k * 0.80f + 0.05f, 0.8f * i * 0.667f + 1.55f, -i * 0.8f);
				}
				b.Ramp(0.72f, tread, 0f, -(steps * tread - tread), steps * riser, 0.16f);
				b.SolidBetween(-0.72f, steps * riser - 0.16f, -steps * tread, 0.72f, steps * riser, -(steps * tread - tread));
			});
		}
	}
}
