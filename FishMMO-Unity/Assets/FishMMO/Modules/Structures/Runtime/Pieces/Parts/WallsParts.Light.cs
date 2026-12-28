using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Fences of wood, reed, iron, rope and bone, and hedges.</summary>
	internal static partial class WallsParts
	{
		private static void Light(List<BuiltinPiece> list)
		{
			Panel(list, WallsPart.SlabFence, "Slab Post Fence", b =>
			{
				b.Use(Surface.Timber);
				for (int i = 0; i < 2; i++)
				{
					float y = 0.52f + i * 0.44f;
					b.Beam(new Vector3(-1f, y + b.Random.Between(-0.02f, 0.02f), 0f), new Vector3(1f, y + b.Random.Between(-0.02f, 0.02f), 0f), 0.07f, 0.13f, new Vector3(0f, 1f, 0f), b.Fine ? 0.02f : 0f);
				}
				b.SolidBetween(-1f, 0.2f, -0.05f, 1f, 1.05f, 0.05f);
			});
			list.Add(WallsPart.SlabFencePost, Facing.Any, "Slab Fence Post", b =>
			{
				b.Use(Surface.Rock);
				b.Hexa(Slab(-0.11f, 0.11f, -0.5f, 1.28f + b.Random.Between(-0.04f, 0.04f), 1.36f, -0.17f, 0.17f, 0.02f), 0.03f, 1, Faces.Bottom);
				b.SolidBetween(-0.11f, 0f, -0.17f, 0.11f, 1.3f, 0.17f);
			}).Breaks = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.Wattle, "Wattle Fence " + n, b =>
			{
				const float high = 1.22f;
				b.Use(Surface.Log);
				int stakes = 6;
				for (int i = 0; i < stakes && b.Middling; i++)
				{
					float x = -1f + 2f * (i + 0.5f) / stakes;
					b.Round(new Vector3(x, -0.3f, 0f), new Vector3(x + b.Random.Between(-0.03f, 0.03f), high + b.Random.Between(0.06f, 0.2f), 0f), 0.035f, 0.026f, b.Sides(7), false);
				}
				b.Use(Surface.Wattle);
				if (!b.Fine) b.Box(-1f, 0.04f, -0.035f, 1f, high, 0.035f, 0f, 0, Faces.Bottom);
				else
				{
					// Rods go in and out between the stakes, each the other way round from the one below it.
					const int rods = 15;
					for (int r = 0; r < rods; r++)
					{
						float y = 0.06f + r * (high - 0.08f) / (rods - 1f), side = r % 2 == 0 ? 1f : -1f;
						var path = new List<Vector3>();
						for (int i = 0; i <= 12; i++)
						{
							float x = -1f + i / 6f, wave = i % 2 == 0 ? 0f : i / 2 % 2 == 0 ? 1f : -1f;
							path.Add(new Vector3(x, y + (i == 0 || i == 12 ? 0f : b.Random.Between(-0.012f, 0.012f)), wave * side * 0.052f));
						}
						b.Tube(path, 0.036f, 5, null, false);
					}
				}
				b.SolidBetween(-1f, 0f, -0.06f, 1f, high, 0.06f);
			});
			list.Add(WallsPart.WattlePost, Facing.Any, "Wattle Post", b =>
			{
				b.Use(Surface.Log);
				b.Round(new Vector3(0f, -0.4f, 0f), new Vector3(0.01f, 1.56f, 0f), 0.075f, 0.062f, b.Sides(9), false);
				b.SolidBetween(-0.07f, 0f, -0.07f, 0.07f, 1.5f, 0.07f);
			});

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.Pickets, "Picket Fence " + n, b =>
			{
				b.Use(Surface.Paint);
				for (int i = 0; i < 2; i++) b.Box(-1f, 0.34f + i * 0.5f, -0.055f, 1f, 0.43f + i * 0.5f, -0.012f, 0f, 0, Faces.None, true);
				int count = b.Middling ? 11 : 6;
				float half = b.Middling ? 0.052f : 0.11f;
				for (int i = 0; i < count; i++)
				{
					float x = -1f + 2f * (i + 0.5f) / count, high = 1.04f + 0.07f * (float)Math.Sin((x + 1f) * Math.PI * 0.5) + b.Random.Between(-0.008f, 0.008f), foot = 0.06f + b.Random.Between(0f, 0.02f);
					if (b.Fine) b.Extrude(new[] { new Vector2(x - half, foot), new Vector2(x + half, foot), new Vector2(x + half, high - 0.1f), new Vector2(x, high), new Vector2(x - half, high - 0.1f) }, -0.014f, 0.016f, 0.005f, 1);
					else b.Box(x - half, foot, -0.014f, x + half, high - 0.03f, 0.016f, 0f, 1, Faces.None, true);
				}
				b.SolidBetween(-1f, 0f, -0.06f, 1f, 1.05f, 0.03f);
			});
			list.Add(WallsPart.PicketPost, Facing.Any, "Picket Post", b =>
			{
				b.Use(Surface.Paint);
				b.Box(-0.065f, -0.4f, -0.085f, 0.065f, 1.17f, 0.045f, 0.008f, 1, Faces.Bottom, true);
				b.Push(new Vector3(0f, 0f, -0.02f));
				Cap(b, 0.09f, 1.17f, 0.03f, 0.09f);
				b.Pop();
				b.SolidBetween(-0.07f, 0f, -0.09f, 0.07f, 1.25f, 0.05f);
			});
			list.Add(WallsPart.PicketGateLeaf, Facing.Any, "Picket Gate", b =>
			{
				const float wide = 1.3f;
				b.Use(Surface.Paint);
				for (int i = 0; i < 2; i++) b.Box(0.02f, 0.34f + i * 0.5f, -0.05f, wide, 0.43f + i * 0.5f, -0.012f, 0f, 0, Faces.None, true);
				b.Beam(new Vector3(0.08f, 0.43f, -0.032f), new Vector3(wide - 0.08f, 0.84f, -0.032f), 0.03f, 0.08f, new Vector3(0f, 1f, 0f), 0f);
				for (int i = 0; i < 7; i++)
				{
					float x = 0.06f + (wide - 0.12f) * i / 6f, high = 0.98f + 0.14f * (float)Math.Sin(Math.PI * i / 6.0);
					b.Extrude(new[] { new Vector2(x - 0.052f, 0.08f), new Vector2(x + 0.052f, 0.08f), new Vector2(x + 0.052f, high - 0.1f), new Vector2(x, high), new Vector2(x - 0.052f, high - 0.1f) }, -0.014f, 0.016f, b.Fine ? 0.005f : 0f, 1);
				}
				b.Use(Swatch.Iron);
				for (int i = 0; i < 2; i++) b.Box(-0.02f, 0.36f + i * 0.5f, 0.012f, 0.34f, 0.41f + i * 0.5f, 0.024f, 0f, 0);
			});

			for (int n = 1; n <= 3; n++) Panel(list, WallsPart.PoleFence, "Pole Fence " + n, b =>
			{
				b.Use(Surface.Log);
				for (int i = 0; i < 3; i++)
				{
					float y = 0.36f + i * 0.36f, thick = b.Random.Between(0.045f, 0.062f), sag = b.Random.Between(-0.03f, 0.03f), way = b.Random.Between(-0.03f, 0.03f);
					b.Tube(new[] { new Vector3(-1f, y, 0f), new Vector3(-0.35f, y + sag, way), new Vector3(0.4f, y - sag, -way), new Vector3(1f, y, 0f) }, thick, b.Sides(8), new[] { 1f, 1f, 0.96f, 1f });
				}
				b.SolidBetween(-1f, 0.2f, -0.07f, 1f, 1.14f, 0.07f);
			});
			for (int n = 1; n <= 2; n++) list.Add(WallsPart.PolePost, Facing.Any, "Pole Fence Post " + n, b =>
			{
				b.Use(Surface.Log);
				float lean = b.Random.Between(-0.03f, 0.03f), top = 1.34f + b.Random.Between(-0.05f, 0.05f);
				b.Round(new Vector3(0f, -0.4f, 0f), new Vector3(lean, top, 0f), 0.1f, 0.085f, b.Sides(10), false, false);
				b.Round(new Vector3(lean, top, 0f), new Vector3(lean, top + 0.05f, 0f), 0.085f, 0.045f, b.Sides(10), false);
				b.Use(Surface.Rope);
				for (int i = 0; i < 3 && b.Fine; i++) b.Lathe(new Vector3(lean * 0.5f, 0.36f + i * 0.36f, 0f), new[] { new Vector2(0.105f, -0.06f), new Vector2(0.125f, -0.03f), new Vector2(0.125f, 0.03f), new Vector2(0.105f, 0.06f) }, 10);
				b.SolidBetween(-0.1f, 0f, -0.1f, 0.1f, top, 0.1f);
			}).Breaks = true;

			Panel(list, WallsPart.IronFence, "Iron Fence", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-1f, -0.4f, -0.15f, 1f, 0.38f, 0.15f, 0f, -1, Faces.Ends);
				b.Use(Surface.StoneTrim);
				Battered(b, -1f, 1f, 0.38f, 0.48f, 0.2f, 0.13f, 0.012f);
				b.Use(Surface.Metal);
				foreach (float y in new[] { 0.58f, 1.62f }) b.Box(-1f, y, -0.018f, 1f, y + 0.045f, 0.018f, 0f, 0);
				int bars = b.Fine ? 14 : 10;
				for (int i = 0; i < bars; i++)
				{
					float x = -1f + 2f * (i + 0.5f) / bars, top = i % 2 == 0 ? 1.92f : 1.78f;
					b.Round(new Vector3(x, 0.46f, 0f), new Vector3(x, top, 0f), 0.011f, 0.011f, b.Fine ? 5 : 3, false);
					if (!b.Middling) continue;
					b.Lathe(new Vector3(x, top - 0.02f, 0f), new[] { new Vector2(0.01f, 0f), new Vector2(0.032f, 0.05f), new Vector2(0f, 0.17f) }, b.Fine ? 5 : 3);
				}
				if (b.Fine)
				{
					// Scrolls under the upper rail.
					for (int i = 0; i < 4; i++)
					{
						float x = -0.75f + i * 0.5f;
						for (int k = -1; k <= 1; k += 2) b.Tube(new[] { new Vector3(x, 1.60f, 0f), new Vector3(x + k * 0.05f, 1.45f, 0f), new Vector3(x + k * 0.15f, 1.38f, 0f), new Vector3(x + k * 0.2f, 1.47f, 0f), new Vector3(x + k * 0.14f, 1.52f, 0f) }, 0.009f, 4);
					}
				}
				b.SolidBetween(-1f, 0f, -0.15f, 1f, 0.48f, 0.15f);
				b.SolidBetween(-1f, 0.48f, -0.04f, 1f, 1.95f, 0.04f);
			});
			list.Add(WallsPart.IronPier, Facing.Any, "Iron Fence Pier", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.26f, 0.2f, -0.26f, 0.26f, 2.02f, 0.26f, 0.012f, -1, Faces.Ends);
				b.Use(Surface.StoneTrim);
				b.Box(-0.31f, -0.4f, -0.31f, 0.31f, 0.5f, 0.31f, 0.02f, -1, Faces.Bottom);
				b.Box(-0.30f, 1.86f, -0.30f, 0.30f, 1.95f, 0.30f, 0.015f, -1);
				Cap(b, 0.35f, 2.02f, 0.10f, 0.18f);
				b.Use(Surface.Gilded);
				if (b.Middling)
				{
					b.Lathe(new Vector3(0f, 2.26f, 0f), new[] { new Vector2(0.07f, 0f), new Vector2(0.13f, 0.12f), new Vector2(0.10f, 0.24f), new Vector2(0.03f, 0.34f), new Vector2(0f, 0.48f) }, 10);
				}
				b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 2.2f, 0.3f);
			}).Breaks = true;
			list.Add(WallsPart.IronGateLeaf, Facing.Any, "Iron Gate", b =>
			{
				const float wide = 1.33f;
				b.Use(Surface.Metal);
				foreach (float y in new[] { 0.14f, 0.92f, 1.72f }) b.Box(0.02f, y, -0.02f, wide, y + 0.05f, 0.02f, 0f, 0);
				b.Box(0.02f, 0.08f, -0.025f, 0.08f, 2.0f, 0.025f, 0f, 1);
				b.Box(wide - 0.06f, 0.08f, -0.025f, wide, 2.3f, 0.025f, 0f, 1);
				for (int i = 1; i < 9; i++)
				{
					float x = 0.05f + (wide - 0.08f) * i / 9f, top = 1.95f + 0.38f * i / 9f;
					b.Round(new Vector3(x, 0.14f, 0f), new Vector3(x, top, 0f), 0.012f, 0.012f, 5, false);
					b.Lathe(new Vector3(x, top - 0.02f, 0f), new[] { new Vector2(0.01f, 0f), new Vector2(0.032f, 0.05f), new Vector2(0f, 0.17f) }, 4);
				}
				b.Tube(Smooth(new[] { new Vector3(0.05f, 1.92f, 0f), new Vector3(0.6f, 2.06f, 0f), new Vector3(wide - 0.03f, 2.32f, 0f) }, 4), 0.02f, 5);
				b.Use(Surface.Gilded);
				b.Lathe(new Vector3(wide * 0.5f, 1.32f, 0f), new[] { new Vector2(0f, -0.16f), new Vector2(0.13f, 0f), new Vector2(0f, 0.16f) }, 8);
			});

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.Bamboo, "Bamboo Fence " + n, b =>
			{
				b.Use(Surface.Bamboo);
				int culms = b.Fine ? 17 : 9;
				for (int i = 0; i < culms; i++)
				{
					float r = 1f / culms * 0.94f, x = -1f + 2f * (i + 0.5f) / culms, high = 1.82f + b.Random.Between(-0.07f, 0.07f);
					b.Round(new Vector3(x, 0.03f, 0f), new Vector3(x, high, 0f), r, r * 0.94f, b.Fine ? 7 : 5, false);
					if (!b.Fine) continue;
					float knot = b.Random.Between(0.1f, 0.4f);
					for (int k = 0; k < 3; k++) if (knot + k * 0.55f < high - 0.05f) b.RingSlabAt(new Vector3(x, knot + k * 0.55f, 0f), r + 0.006f, 0.02f);
				}
				for (int i = 0; i < 3; i++)
				{
					float y = 0.32f + i * 0.62f;
					for (int k = -1; k <= 1; k += 2) b.Round(new Vector3(-1f, y, k * 0.085f), new Vector3(1f, y, k * 0.085f), 0.032f, 0.032f, b.Fine ? 7 : 4);
				}
				b.Use(Surface.Rope);
				for (int i = 0; i < 3 && b.Fine; i++) for (int k = 0; k < 5; k++) b.Box(-0.82f + k * 0.41f - 0.03f, 0.27f + i * 0.62f, -0.125f, -0.82f + k * 0.41f + 0.03f, 0.37f + i * 0.62f, 0.125f, 0.01f, 0);
				b.SolidBetween(-1f, 0f, -0.09f, 1f, 1.8f, 0.09f);
			});
			list.Add(WallsPart.BambooPost, Facing.Any, "Bamboo Post", b =>
			{
				b.Use(Surface.Bamboo);
				b.Round(new Vector3(0f, -0.4f, 0f), new Vector3(0f, 2.18f, 0f), 0.11f, 0.105f, b.Sides(11), false);
				for (int k = 0; k < 6 && b.Middling; k++) b.RingSlabAt(new Vector3(0f, 0.12f + k * 0.39f, 0f), 0.118f, 0.035f);
				b.SolidBetween(-0.11f, 0f, -0.11f, 0.11f, 2.15f, 0.11f);
			}).Breaks = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.PalmRib, "Palm Rib Fence " + n, b =>
			{
				// The ribs of palm leaves, tied upright so close that no sand blows through, their tufts left on.
				b.Use(Surface.Palm);
				if (!b.Fine) b.Box(-1f, 0f, -0.03f, 1f, 1.62f, 0.03f, 0f, 1, Faces.Bottom);
				else
				{
					const int ribs = 30;
					for (int i = 0; i < ribs; i++)
					{
						float x = -1f + 2f * (i + 0.5f) / ribs, high = 1.62f + b.Random.Between(-0.1f, 0.12f), lean = i == 0 || i == ribs - 1 ? 0f : b.Random.Between(-0.05f, 0.05f), z = (i % 2 - 0.5f) * 0.035f;
						b.Round(new Vector3(x, 0f, z), new Vector3(x + lean, high, z), 0.036f, 0.022f, 4, false);
						if (i % 2 != 0) continue;
						for (int k = -1; k <= 1; k += 2) b.Quad(new Vector3(x + lean - 0.015f, high - 0.06f, z), new Vector3(x + lean + 0.015f, high - 0.06f, z), new Vector3(x + lean + k * 0.1f + 0.012f, high + 0.2f, z + 0.03f), new Vector3(x + lean + k * 0.1f, high + 0.2f, z + 0.03f), 1);
					}
				}
				b.Use(Surface.Rope);
				for (int i = 0; i < 3 && b.Middling; i++) for (int k = -1; k <= 1; k += 2) b.Round(new Vector3(-1f, 0.3f + i * 0.5f, k * 0.055f), new Vector3(1f, 0.3f + i * 0.5f, k * 0.055f), 0.026f, 0.026f, 5);
				b.SolidBetween(-1f, 0f, -0.06f, 1f, 1.65f, 0.06f);
			});

			list.Add(WallsPart.RopePost, Facing.Any, "Rope Post", b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.07f, -0.4f, -0.07f, 0.07f, 1.08f, 0.07f, 0.02f, 1, Faces.Bottom, true);
				b.Lathe(new Vector3(0f, 1.08f, 0f), new[] { new Vector2(0.075f, 0f), new Vector2(0.1f, 0.05f), new Vector2(0.085f, 0.12f), new Vector2(0f, 0.16f) }, b.Sides(10));
				b.Use(Surface.Rope);
				foreach (float y in new[] { 0.5f, 0.92f }) b.Lathe(new Vector3(0f, y, 0f), new[] { new Vector2(0.09f, -0.05f), new Vector2(0.115f, -0.02f), new Vector2(0.115f, 0.03f), new Vector2(0.09f, 0.06f) }, b.Sides(9));
				b.SolidBetween(-0.08f, 0f, -0.08f, 0.08f, 1.2f, 0.08f);
			}).Breaks = true;
			list.Add(WallsPart.RopeSpan, Facing.Any, "Rope Span", b =>
			{
				b.Use(Surface.Rope);
				b.RopeLine(new Vector3(-1f, 0.92f, 0f), new Vector3(1f, 0.92f, 0f), 0.15f, 0.032f, b.Fine ? 9 : 4);
				b.RopeLine(new Vector3(-1f, 0.5f, 0f), new Vector3(1f, 0.5f, 0f), 0.11f, 0.024f, b.Fine ? 8 : 3);
				b.SolidBetween(-1f, 0.3f, -0.04f, 1f, 0.95f, 0.04f);
			}).Joins = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.BoneFence, "Bone Fence " + n, b =>
			{
				b.Use(Surface.Bone);
				// The ribs of something big stand in the ground, a backbone lashed along them.
				for (int i = 0; i < 5; i++)
				{
					float x = -0.8f + i * 0.4f, high = 1.55f + b.Random.Between(-0.12f, 0.3f), out0 = b.Random.Between(0.26f, 0.4f);
					b.Limb(new[] { new Vector3(x, -0.3f, -0.05f), new Vector3(x + 0.01f, high * 0.4f, -0.16f), new Vector3(x + 0.03f, high * 0.78f, -0.02f), new Vector3(x + 0.05f, high, out0) }, new[] { 0.075f, 0.068f, 0.05f, 0.012f }, b.Fine ? 8 : 5);
				}
				int bones = b.Fine ? 9 : 5;
				for (int i = 0; i < bones; i++)
				{
					float x = -1f + 2f * (i + 0.5f) / bones, half = 1f / bones;
					b.Round(new Vector3(x - half, 0.62f, -0.06f), new Vector3(x + half, 0.62f, -0.06f), 0.05f, 0.05f, b.Fine ? 7 : 4);
					if (!b.Fine) continue;
					b.Lathe(new Vector3(x, 0.62f, -0.06f), new[] { new Vector2(0f, -0.09f), new Vector2(0.075f, -0.04f), new Vector2(0.075f, 0.04f), new Vector2(0f, 0.09f) }, 7);
					b.Limb(new[] { new Vector3(x, 0.66f, -0.06f), new Vector3(x, 0.82f, -0.10f) }, new[] { 0.03f, 0.012f }, 5);
				}
				b.Use(Surface.Rope);
				for (int i = 0; i < 5 && b.Fine; i++) b.Box(-0.86f + i * 0.4f, 0.54f, -0.19f, -0.74f + i * 0.4f, 0.7f, 0f, 0.015f, 0);
				b.SolidBetween(-1f, 0f, -0.2f, 1f, 1.5f, 0.1f);
			});
			list.Add(WallsPart.BonePost, Facing.Any, "Bone Post", b =>
			{
				b.Use(Surface.Log);
				b.Round(new Vector3(0f, -0.4f, 0f), new Vector3(0f, 1.95f, 0f), 0.09f, 0.06f, b.Sides(9), false);
				b.Use(Surface.Bone);
				// A horned beast's skull looks out from the top.
				b.Limb(new[] { new Vector3(0f, 1.98f, -0.08f), new Vector3(0f, 1.95f, 0.1f), new Vector3(0f, 1.78f, 0.32f), new Vector3(0f, 1.66f, 0.44f) }, new[] { 0.15f, 0.17f, 0.10f, 0.07f }, b.Sides(10));
				for (int k = -1; k <= 1; k += 2)
				{
					b.Limb(new[] { new Vector3(k * 0.1f, 2.04f, 0f), new Vector3(k * 0.36f, 2.12f, 0f), new Vector3(k * 0.52f, 2.34f, 0.06f), new Vector3(k * 0.46f, 2.58f, 0.12f) }, new[] { 0.06f, 0.055f, 0.036f, 0.008f }, b.Sides(8));
				}
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1 && b.Middling; k += 2) b.Ball(new Vector3(k * 0.115f, 1.95f, 0.19f), new Vector3(0.045f, 0.045f, 0.045f), 6);
				b.SolidBetween(-0.15f, 0f, -0.15f, 0.15f, 2.1f, 0.3f);
			}).Breaks = true;

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.Hedge, "Hedge " + n, b =>
			{
				const float half = 0.42f, high = 1.45f;
				b.Use(Surface.Leaves);
				int along = b.Fine ? 9 : 2, around = b.Fine ? 14 : 6;
				var net = new Vector3[around + 1, along + 1];
				for (int i = 0; i <= along; i++)
				{
					float x = -1f + 2f * i / along, free = 1f - x * x * x * x;
					for (int k = 0; k <= around; k++)
					{
						// Up the back, over the shorn top and down the front.
						float t = k / (float)around;
						Vector3 p = t < 0.36f ? new Vector3(x, high * t / 0.36f, -half) : t > 0.64f ? new Vector3(x, high * (1f - t) / 0.36f, half) : new Vector3(x, high, half * (t - 0.5f) / 0.14f);
						float rough = b.Fine ? (Noise(p * 3.1f, 9) - 0.5f) * 0.13f * free : 0f;
						Vector3 way = t < 0.36f ? new Vector3(0f, 0f, -1f) : t > 0.64f ? new Vector3(0f, 0f, 1f) : new Vector3(0f, 1f, 0f);
						if (k == 0 || k == around) p.y = -0.1f;
						net[k, i] = p + way * rough;
					}
				}
				b.Net(net, 65f);
				b.SolidBetween(-1f, 0f, -half, 1f, high, half);
			});
			list.Add(WallsPart.HedgePost, Facing.Any, "Hedge Post", b =>
			{
				b.Use(Surface.Leaves);
				b.Box(-0.5f, -0.1f, -0.5f, 0.5f, 1.62f, 0.5f, b.Middling ? 0.1f : 0f, -1, Faces.Bottom);
				b.Boulder(new Vector3(0f, 1.98f, 0f), new Vector3(0.44f, 0.44f, 0.44f), 0.14f, b.Fine ? 6 : 4);
				b.SolidBetween(-0.5f, 0f, -0.5f, 0.5f, 1.9f, 0.5f);
			});
		}

		/// <summary>A thin ring about an upright: a knot of bamboo.</summary>
		private static void RingSlabAt(this PieceBuilder b, Vector3 at, float radius, float high)
		{
			b.Lathe(at, new[] { new Vector2(radius * 0.9f, -high * 0.5f), new Vector2(radius, 0f), new Vector2(radius * 0.9f, high * 0.5f) }, b.Fine ? 7 : 5);
		}
	}
}
