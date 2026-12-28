using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Walls that hold out an army: curtain walls two metres thick, mud ramparts, and gates.</summary>
	internal static partial class WallsParts
	{
		private const float Thick = 1f;

		private static void Strong(List<BuiltinPiece> list)
		{
			for (int n = 1; n <= 2; n++)
			{
				int proud = 3 + n;
				Panel(list, WallsPart.CurtainWall, "Curtain Wall " + n, b => Curtain(b, proud));
			}
			Panel(list, WallsPart.CurtainWall, "Curtain Wall Putlogs", b =>
			{
				Curtain(b, 2);
				b.Use(Swatch.Soot);
				for (int k = -1; k <= 1 && b.Fine; k += 2) b.Box(k * 0.55f - 0.06f, 2.3f, Thick - 0.05f, k * 0.55f + 0.06f, 2.43f, Thick + 0.004f, 0f, -1, Faces.Back);
			}, 0.5f);
			Panel(list, WallsPart.CurtainSlit, "Curtain Slit", b =>
			{
				b.Use(Surface.Stone);
				Face(b, new Vector3(-1f, 0f, -Thick), new Vector3(1f, 0f, -Thick), new Vector3(1f, High, -Thick), new Vector3(-1f, High, -Thick), new Vector3(0f, 0f, -1f));
				// The face with a loop in it, splayed towards the shooter.
				const float half = 0.07f, wide = 0.28f, y0 = 1.05f, y1 = 2.35f, deep = 0.45f;
				Face(b, new Vector3(-1f, 0f, Thick), new Vector3(-half, 0f, Thick), new Vector3(-half, High, Thick), new Vector3(-1f, High, Thick), new Vector3(0f, 0f, 1f));
				Face(b, new Vector3(half, 0f, Thick), new Vector3(1f, 0f, Thick), new Vector3(1f, High, Thick), new Vector3(half, High, Thick), new Vector3(0f, 0f, 1f));
				Face(b, new Vector3(-half, 0f, Thick), new Vector3(half, 0f, Thick), new Vector3(half, y0, Thick), new Vector3(-half, y0, Thick), new Vector3(0f, 0f, 1f));
				Face(b, new Vector3(-half, y1, Thick), new Vector3(half, y1, Thick), new Vector3(half, High, Thick), new Vector3(-half, High, Thick), new Vector3(0f, 0f, 1f));
				b.Use(Surface.Carved);
				for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(k * half, y0, Thick), new Vector3(k * half, y1, Thick), new Vector3(k * wide, y1, Thick - deep), new Vector3(k * wide, y0, Thick - deep), new Vector3(-k, 0f, 0f));
				Face(b, new Vector3(-half, y0, Thick), new Vector3(half, y0, Thick), new Vector3(wide, y0 + 0.02f, Thick - deep), new Vector3(-wide, y0 + 0.02f, Thick - deep), new Vector3(0f, 1f, 0f));
				Face(b, new Vector3(-half, y1, Thick), new Vector3(half, y1, Thick), new Vector3(wide, y1, Thick - deep), new Vector3(-wide, y1, Thick - deep), new Vector3(0f, -1f, 0f));
				b.Use(Swatch.Soot);
				Face(b, new Vector3(-wide, y0, Thick - deep), new Vector3(wide, y0, Thick - deep), new Vector3(wide, y1, Thick - deep), new Vector3(-wide, y1, Thick - deep), new Vector3(0f, 0f, 1f));
				b.Use(Surface.StoneTrim);
				if (b.Middling)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						for (int i = 0; i < 4; i++)
						{
							float w = i % 2 == 0 ? 0.34f : 0.22f, y = y0 + (y1 - y0) * i / 4f;
							b.Box(k > 0 ? half : -half - w, y + 0.006f, Thick - 0.02f, k > 0 ? half + w : -half, y + (y1 - y0) / 4f - 0.006f, Thick + 0.02f, 0.01f, 0, Faces.Back, true);
						}
					}
					b.Box(-0.4f, y1, Thick - 0.02f, 0.4f, y1 + 0.22f, Thick + 0.025f, 0.012f, 0, Faces.Back, true);
					b.Box(-0.4f, y0 - 0.16f, Thick - 0.02f, 0.4f, y0, Thick + 0.04f, 0.012f, 0, Faces.Back, true);
				}
				b.SolidBetween(-1f, 0f, -Thick, 1f, High, Thick);
			});
			list.Add(WallsPart.CurtainBatter, Facing.Any, "Curtain Batter", b =>
			{
				b.Use(Surface.Stone);
				const float z = Thick + 0.42f, y = 1.35f;
				b.Quad(new Vector3(1f, -0.6f, z + 0.1f), new Vector3(1f, y, Thick), new Vector3(-1f, y, Thick), new Vector3(-1f, -0.6f, z + 0.1f));
				for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(k, -0.6f, Thick), new Vector3(k, -0.6f, z + 0.1f), new Vector3(k, y, Thick), new Vector3(k, y - 0.01f, Thick), new Vector3(k, 0f, 0f));
				b.Solid(new Vector3(0f, 0.4f, Thick + 0.1f), new Vector3(2f, 0.8f, 0.4f));
			}).Joins = true;
			list.Add(WallsPart.CurtainBatterCorner, Facing.Any, "Curtain Batter Corner", b =>
			{
				b.Use(Surface.Stone);
				const float z = Thick + 0.52f, y = 1.35f;
				b.Triangle(new Vector3(Thick, -0.6f, z), new Vector3(z, -0.6f, z), new Vector3(Thick, y, Thick));
				b.Triangle(new Vector3(z, -0.6f, z), new Vector3(z, -0.6f, Thick), new Vector3(Thick, y, Thick));
				b.Quad(new Vector3(Thick, -0.6f, z), new Vector3(Thick, y, Thick), new Vector3(-Thick, y, Thick), new Vector3(-Thick, -0.6f, z));
				b.Quad(new Vector3(z, -0.6f, -Thick), new Vector3(Thick, y, -Thick), new Vector3(Thick, y, Thick), new Vector3(z, -0.6f, Thick));
			});
			list.Add(WallsPart.CurtainBand, Facing.Any, "Curtain Band", b =>
			{
				b.Use(Surface.StoneTrim);
				for (int side = 0; side < 2; side++)
				{
					b.Push(Vector3.zero, new Vector3(0f, side * 180f, 0f));
					b.Hexa(new[]
					{
						new Vector3(-1.012f, -0.1f, Thick - 0.05f), new Vector3(1.012f, -0.1f, Thick - 0.05f), new Vector3(-1.012f, 0.1f, Thick - 0.05f), new Vector3(1.012f, 0.1f, Thick - 0.05f),
						new Vector3(-1.012f, -0.08f, Thick + 0.09f), new Vector3(1.012f, -0.08f, Thick + 0.09f), new Vector3(-1.012f, 0.02f, Thick + 0.09f), new Vector3(1.012f, 0.02f, Thick + 0.09f),
					}, 0.012f, 0, Faces.Back | Faces.Sides);
					b.Pop();
				}
			}).Joins = true;
			list.Add(WallsPart.CurtainCorbels, Facing.Any, "Curtain Corbels", b =>
			{
				b.Use(Surface.StoneTrim);
				for (int k = -1; k <= 1; k += 2)
				{
					int stones = b.Fine ? 3 : 1;
					for (int i = 0; i < stones; i++)
					{
						float reach = 0.5f * (stones - i) / stones, y1 = -0.2f - i * 0.22f, y0 = i == stones - 1 ? -0.86f : y1 - 0.215f, half = 0.16f - i * 0.012f;
						b.Hexa(new[]
						{
							new Vector3(k * 0.5f - half, y0, Thick - 0.04f), new Vector3(k * 0.5f + half, y0, Thick - 0.04f), new Vector3(k * 0.5f - half, y1, Thick - 0.04f), new Vector3(k * 0.5f + half, y1, Thick - 0.04f),
							new Vector3(k * 0.5f - half, y0, Thick + reach * 0.55f), new Vector3(k * 0.5f + half, y0, Thick + reach * 0.55f), new Vector3(k * 0.5f - half, y1, Thick + reach), new Vector3(k * 0.5f + half, y1, Thick + reach),
						}, 0.02f, 0, Faces.Back);
					}
				}
				b.Box(-1f, -0.2f, Thick - 0.05f, 1f, 0f, Thick + 0.55f, 0f, 0, Faces.Back | Faces.Sides);
				b.SolidBetween(-1f, -0.2f, Thick - 0.1f, 1f, 0f, Thick + 0.5f);
			}).Joins = true;
			Panel(list, WallsPart.CurtainWalk, "Curtain Walk", b =>
			{
				b.Use(Surface.Flagstone);
				b.Box(-1f, -0.2f, -Thick + 0.12f, 1f, 0f, Thick + 0.02f, 0f, 0, Faces.Bottom | Faces.Sides);
				b.Use(Surface.StoneTrim);
				b.Box(-1.012f, -0.22f, -Thick - 0.08f, 1.012f, 0.06f, -Thick + 0.14f, 0.012f, 0, Faces.Sides);
				b.SolidBetween(-1.002f, -0.3f, -Thick - 0.05f, 1.002f, 0f, Thick);
			}).Breaks = false;
			list.Add(WallsPart.CurtainGate, Facing.Any, "Curtain Gateway", CurtainGate);
			list.Add(WallsPart.CurtainEnd, Facing.Any, "Curtain End", b =>
			{
				b.Use(Surface.Stone);
				b.Quad(new Vector3(0f, 0f, -Thick), new Vector3(0f, High, -Thick), new Vector3(0f, High, Thick), new Vector3(0f, 0f, Thick));
				b.Use(Surface.StoneTrim);
				int rows = b.Fine ? 8 : b.Middling ? 4 : 0;
				for (int i = 0; i < rows; i++)
				{
					float y0 = High * i / rows + 0.008f, y1 = High * (i + 1) / rows - 0.008f, x = i % 2 == 0 ? 0.62f : 0.36f, z = i % 2 == 0 ? 0.36f : 0.62f;
					b.Box(-x, y0, Thick + 0.03f - z, 0.03f, y1, Thick + 0.03f, 0.025f, -1, Faces.Left | Faces.Back, true);
					b.Box(-x, y0, -Thick - 0.03f, 0.03f, y1, -Thick - 0.03f + z, 0.025f, -1, Faces.Left | Faces.Front, true);
				}
			}).Breaks = true;
			list.Add(WallsPart.CurtainCorner, Facing.Any, "Curtain Corner", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-Thick, 0f, -Thick, Thick, High, Thick, 0f, -1, Faces.Ends | Faces.Left | Faces.Back);
				b.Use(Surface.StoneTrim);
				int rows = b.Fine ? 8 : b.Middling ? 4 : 0;
				for (int i = 0; i < rows; i++)
				{
					float y0 = High * i / rows + 0.008f, y1 = High * (i + 1) / rows - 0.008f, x = i % 2 == 0 ? 0.62f : 0.36f, z = i % 2 == 0 ? 0.36f : 0.62f, o = Thick + 0.03f;
					b.Box(o - x, y0, o - z, o, y1, o, 0.025f, -1, Faces.Left | Faces.Back, true);
				}
				b.SolidBetween(-Thick, 0f, -Thick, Thick, High, Thick);
			}).Breaks = true;
			list.Add(WallsPart.TownGateLeaf, Facing.Any, "Town Gate", b =>
			{
				const float wide = 1.39f, high = 2.92f;
				b.Use(Surface.Planks);
				for (int i = 0; i < 6; i++) b.Box(0.01f + (wide - 0.01f) * i / 6f + 0.004f, 0.04f, -0.05f, 0.01f + (wide - 0.01f) * (i + 1) / 6f - 0.004f, high, 0.05f, b.Fine ? 0.012f : 0f, 1, Faces.None, true);
				b.Use(Surface.Timber);
				foreach (float y in new[] { 0.3f, 1.4f, 2.5f }) b.Box(0.03f, y, -0.13f, wide - 0.02f, y + 0.2f, -0.05f, 0.015f, 0, Faces.None, true);
				b.Use(Surface.Metal);
				foreach (float y in new[] { 0.36f, 1.46f, 2.56f })
				{
					b.Box(-0.02f, y, 0.05f, wide - 0.12f, y + 0.09f, 0.07f, 0.005f, 0);
					for (int i = 0; i < 5 && b.Fine; i++) b.Ball(new Vector3(0.12f + i * 0.27f, y + 0.045f, 0.075f), new Vector3(0.026f, 0.026f, 0.02f), 6);
				}
				b.Tube(new[] { new Vector3(wide - 0.18f, 1.28f, 0.06f), new Vector3(wide - 0.26f, 1.18f, 0.1f), new Vector3(wide - 0.18f, 1.08f, 0.11f), new Vector3(wide - 0.10f, 1.18f, 0.1f), new Vector3(wide - 0.18f, 1.28f, 0.06f) }, 0.016f, 5);
			});

			for (int n = 1; n <= 2; n++) Panel(list, WallsPart.MudWall, "Mud Wall " + n, b =>
			{
				const float high = 3.1f, foot = 0.62f, head = 0.32f;
				b.Use(Surface.Adobe);
				int up = b.Fine ? 5 : 2, along = b.Fine ? 5 : 1;
				for (int side = -1; side <= 1; side += 2)
				{
					var net = new Vector3[along + 1, up + 1];
					for (int i = 0; i <= along; i++)
					{
						float x = side > 0 ? -1f + 2f * i / along : 1f - 2f * i / along, free = 1f - x * x;
						for (int k = 0; k <= up; k++)
						{
							float t = k / (float)up, y = -0.4f + (high + 0.4f) * t;
							net[i, k] = new Vector3(x, y, side * (foot + (head - foot) * t + free * 0.07f * (Noise(new Vector3(x * 1.5f, y * 1.3f, side), 21) - 0.5f)));
						}
					}
					b.Net(net, 60f);
				}
				// Rounded merlons, pressed by hand.
				for (int i = 0; i < 2; i++)
				{
					float x = -0.5f + i;
					var outline = new List<Vector2> { new Vector2(x - 0.34f, high - 0.05f), new Vector2(x + 0.34f, high - 0.05f), new Vector2(x + 0.34f, high + 0.34f) };
					int arc = b.Fine ? 6 : 2;
					for (int k = 1; k < arc; k++) outline.Add(new Vector2(x + 0.34f * (float)Math.Cos(Math.PI * k / arc), high + 0.34f + 0.36f * (float)Math.Sin(Math.PI * k / arc)));
					outline.Add(new Vector2(x - 0.34f, high + 0.34f));
					b.Extrude(outline, -0.2f, 0.2f, b.Fine ? 0.05f : 0f);
				}
				b.Box(-1f, high - 0.1f, -head - 0.02f, 1f, high + 0.12f, head + 0.02f, b.Fine ? 0.05f : 0f, 0, Faces.Sides);
				b.Use(Surface.Log);
				// Poles left in the wall: a ladder for the people who plaster it anew every year.
				for (int row = 0; row < 2 && b.Middling; row++)
				{
					for (int i = 0; i < 2; i++)
					{
						float x = -0.5f + i + (row == 0 ? 0f : 0.0f), y = 1.45f + row * 1.0f, z = foot + (head - foot) * (y / high);
						b.Round(new Vector3(x, y, z - 0.1f), new Vector3(x, y + 0.02f, z + 0.34f), 0.045f, 0.04f, b.Sides(7), false);
					}
				}
				b.SolidBetween(-1f, 0f, -0.45f, 1f, high + 0.4f, 0.45f);
			});
			list.Add(WallsPart.MudPier, Facing.Any, "Mud Pier", b =>
			{
				b.Use(Surface.Adobe);
				b.Lathe(new Vector3(0f, -0.4f, 0f), new[] { new Vector2(0.86f, 0f), new Vector2(0.80f, 1.2f), new Vector2(0.66f, 2.8f), new Vector2(0.50f, 4.0f), new Vector2(0.30f, 4.7f), new Vector2(0.12f, 5.05f), new Vector2(0f, 5.1f) }, b.Sides(14), 0f, 360f, 60f);
				b.Use(Surface.Log);
				for (int row = 0; row < 3 && b.Middling; row++) for (int i = 0; i < 5; i++) b.Round(On(i * 72f + row * 36f, 0.4f, 1.5f + row * 0.95f), On(i * 72f + row * 36f, 1.0f - row * 0.1f, 1.52f + row * 0.95f), 0.045f, 0.04f, b.Sides(7), false);
				b.SolidBetween(-0.62f, 0f, -0.62f, 0.62f, 4.2f, 0.62f);
			}).Breaks = true;

			Panel(list, WallsPart.RoofedWall, "Roofed Wall", b =>
			{
				const float half = 0.17f, high = 2.15f;
				b.Use(Surface.StoneTrim);
				b.Box(-1f, -0.4f, -half - 0.07f, 1f, 0.42f, half + 0.07f, 0f, -1, Faces.Sides | Faces.Bottom);
				b.Use(Surface.Plaster);
				b.Box(-1f, 0.42f, -half, 1f, high, half, 0f, -1, Faces.Ends | Faces.Sides);
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(-1f, high - 0.22f, k > 0 ? half : -half - 0.05f, 1f, high - 0.08f, k > 0 ? half + 0.05f : -half, 0f, 0, k > 0 ? Faces.Back : Faces.Front);
					if (b.Middling) for (int i = 0; i < 2; i++) b.Box(-0.5f + i - 0.05f, 0.42f, k > 0 ? half : -half - 0.03f, -0.5f + i + 0.05f, high - 0.2f, k > 0 ? half + 0.03f : -half, 0f, 1, k > 0 ? Faces.Back : Faces.Front);
				}
				// Rows of round tiles with a roll along the ridge.
				b.Use(Surface.Shingle);
				const float eaves = 0.62f, rise = 0.42f;
				for (int side = -1; side <= 1; side += 2)
				{
					Face(b, new Vector3(-1f, high, side * eaves), new Vector3(1f, high, side * eaves), new Vector3(1f, high + rise, 0f), new Vector3(-1f, high + rise, 0f), new Vector3(0f, 1f, side));
					Face(b, new Vector3(-1f, high - 0.05f, side * eaves), new Vector3(1f, high - 0.05f, side * eaves), new Vector3(1f, high, side * eaves), new Vector3(-1f, high, side * eaves), new Vector3(0f, 0f, side), 0);
					Face(b, new Vector3(-1f, high - 0.05f, side * eaves), new Vector3(1f, high - 0.05f, side * eaves), new Vector3(1f, high + 0.02f, 0f), new Vector3(-1f, high + 0.02f, 0f), new Vector3(0f, -1f, 0f), 0);
					for (int i = 0; i < 10 && b.Fine; i++) b.Round(new Vector3(-0.9f + i * 0.2f, high + 0.01f, side * (eaves + 0.03f)), new Vector3(-0.9f + i * 0.2f, high + rise, side * 0.03f), 0.04f, 0.04f, 5);
				}
				b.Round(new Vector3(-1f, high + rise + 0.04f, 0f), new Vector3(1f, high + rise + 0.04f, 0f), 0.09f, 0.09f, b.Sides(9));
				b.SolidBetween(-1f, 0f, -half, 1f, high + 0.3f, half);
			});
			list.Add(WallsPart.RoofedPost, Facing.Any, "Roofed Wall Post", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Box(-0.3f, -0.4f, -0.3f, 0.3f, 0.5f, 0.3f, 0.02f, -1, Faces.Bottom);
				b.Use(Surface.Plaster);
				b.Box(-0.25f, 0.5f, -0.25f, 0.25f, 2.45f, 0.25f, 0f, -1, Faces.Ends);
				b.Use(Surface.Timber);
				b.Box(-0.33f, 2.3f, -0.33f, 0.33f, 2.45f, 0.33f, 0.02f, 0);
				b.Use(Surface.Shingle);
				for (int k = 0; k < 4; k++)
				{
					b.Push(new Vector3(0f, 2.45f, 0f), new Vector3(0f, k * 90f, 0f));
					Face(b, new Vector3(-0.72f, 0f, 0.72f), new Vector3(0.72f, 0f, 0.72f), new Vector3(0.05f, 0.62f, 0.05f), new Vector3(-0.05f, 0.62f, 0.05f), new Vector3(0f, 1f, 1f));
					Face(b, new Vector3(-0.72f, -0.05f, 0.72f), new Vector3(0.72f, -0.05f, 0.72f), new Vector3(0.72f, 0f, 0.72f), new Vector3(-0.72f, 0f, 0.72f), new Vector3(0f, 0f, 1f), 0);
					b.Triangle(new Vector3(0.72f, -0.05f, 0.72f), new Vector3(-0.72f, -0.05f, 0.72f), new Vector3(0f, -0.02f, 0f));
					if (b.Middling) b.Round(new Vector3(0.74f, 0.02f, 0.74f), new Vector3(0.03f, 0.64f, 0.03f), 0.045f, 0.045f, b.Sides(7));
					b.Pop();
				}
				b.Use(Surface.Gilded);
				b.Lathe(new Vector3(0f, 3.0f, 0f), new[] { new Vector2(0.09f, 0f), new Vector2(0.12f, 0.1f), new Vector2(0.04f, 0.22f), new Vector2(0f, 0.4f) }, b.Sides(9));
				b.SolidBetween(-0.28f, 0f, -0.28f, 0.28f, 2.6f, 0.28f);
			}).Breaks = true;

			list.Add(WallsPart.GatePier, Facing.Any, "Gate Pier", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.42f, 0.5f, -0.42f, 0.42f, 2.75f, 0.42f, 0.012f, -1, Faces.Ends);
				b.Use(Surface.StoneTrim);
				b.Box(-0.5f, -0.5f, -0.5f, 0.5f, 0.5f, 0.5f, 0.03f, -1, Faces.Bottom);
				b.Box(-0.47f, 2.42f, -0.47f, 0.47f, 2.55f, 0.47f, 0.02f, -1);
				b.Box(-0.56f, 2.75f, -0.56f, 0.56f, 2.92f, 0.56f, 0.03f, -1);
				Cap(b, 0.44f, 2.92f, 0.10f, 0.12f);
				if (b.Middling)
				{
					b.Lathe(new Vector3(0f, 3.05f, 0f), new[] { new Vector2(0.2f, 0f), new Vector2(0.12f, 0.12f), new Vector2(0.12f, 0.18f) }, b.Sides(12));
					b.Ball(new Vector3(0f, 3.46f, 0f), new Vector3(0.27f, 0.27f, 0.27f), 14);
				}
				b.SolidBetween(-0.45f, 0f, -0.45f, 0.45f, 3.2f, 0.45f);
			}).Breaks = true;
			list.Add(WallsPart.FieldGateLeaf, Facing.Any, "Field Gate", b =>
			{
				const float wide = 1.42f;
				b.Use(Surface.Timber);
				b.Box(0f, 0.12f, -0.045f, 0.1f, 1.38f, 0.045f, 0.012f, 1, Faces.None, true);
				b.Box(wide - 0.08f, 0.12f, -0.04f, wide, 1.24f, 0.04f, 0.012f, 1, Faces.None, true);
				for (int i = 0; i < 5; i++) b.Box(0.1f, 0.2f + i * 0.23f, -0.022f, wide - 0.08f, 0.31f + i * 0.23f, 0.022f, b.Fine ? 0.008f : 0f, 0, Faces.Sides, true);
				b.Beam(new Vector3(0.08f, 0.26f, 0.04f), new Vector3(wide - 0.1f, 1.18f, 0.04f), 0.035f, 0.09f, new Vector3(0f, 1f, 0f));
				b.Use(Swatch.Iron);
				foreach (float y in new[] { 0.22f, 1.14f }) b.Box(-0.03f, y, 0.045f, 0.55f, y + 0.06f, 0.06f, 0f, 0);
			});
		}

		private static void Curtain(PieceBuilder b, int proud)
		{
			b.Use(Surface.Stone);
			for (int side = -1; side <= 1; side += 2) Face(b, new Vector3(-1f, 0f, side * Thick), new Vector3(1f, 0f, side * Thick), new Vector3(1f, High, side * Thick), new Vector3(-1f, High, side * Thick), new Vector3(0f, 0f, side));
			b.SolidBetween(-1f, 0f, -Thick, 1f, High, Thick);
			if (!b.Fine) return;
			// Stones that stand proud of the face, and here and there one set back.
			for (int i = 0; i < proud * 2; i++)
			{
				float side = i < proud ? 1f : -1f, w = b.Random.Between(0.15f, 0.27f), x = b.Random.Between(-0.72f, 0.72f), y = b.Random.Between(0.3f, High - 0.3f), out0 = b.Random.Between(0.015f, 0.045f);
				b.Use(b.Random.Chance(0.5f) ? Surface.Carved : Surface.StoneTrim);
				b.Box(x - w, y - 0.1f, side > 0 ? Thick - 0.02f : -Thick - out0, x + w, y + 0.1f, side > 0 ? Thick + out0 : -Thick + 0.02f, 0.018f, 0, side > 0 ? Faces.Back : Faces.Front, true);
			}
		}

		private static void CurtainGate(PieceBuilder b)
		{
			const float half = 1.4f, spring = 1.75f, rise = 1.15f;
			int steps = b.Sides(14);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * Thick;
				var to = new Vector3(0f, 0f, side);
				b.Use(Surface.Stone);
				for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(k * 2f, 0f, z), new Vector3(k * half, 0f, z), new Vector3(k * half, spring, z), new Vector3(k * 2f, spring, z), to);
				for (int i = 0; i < steps; i++)
				{
					Vector2 p = OnArch(i / (float)steps, half, spring, rise, false, out _), q = OnArch((i + 1f) / steps, half, spring, rise, false, out _);
					float px = i == 0 ? -2f : p.x, qx = i == steps - 1 ? 2f : q.x;
					Face(b, new Vector3(p.x, p.y, z), new Vector3(q.x, q.y, z), new Vector3(qx, High, z), new Vector3(px, High, z), to);
					if (i == 0) Face(b, new Vector3(-2f, spring, z), new Vector3(p.x, p.y, z), new Vector3(-2f, High, z), new Vector3(-2f, High - 0.01f, z), to);
					if (i == steps - 1) Face(b, new Vector3(2f, spring, z), new Vector3(q.x, q.y, z), new Vector3(2f, High, z), new Vector3(2f, High - 0.01f, z), to);
				}
				// Two rings of voussoirs round the opening.
				b.Use(Surface.StoneTrim);
				int stones = b.Fine ? 15 : b.Middling ? 9 : 0;
				for (int i = 0; i < stones; i++)
				{
					Vector2 p = OnArch(i / (float)stones, half, spring, rise, false, out Vector2 np), q = OnArch((i + 1f) / stones, half, spring, rise, false, out Vector2 nq);
					float wide = i == stones / 2 ? 0.42f : i % 2 == 0 ? 0.34f : 0.3f, proud = i == stones / 2 ? 0.09f : 0.05f;
					Vector2 a = p + np * wide, c = q + nq * wide;
					a.y = Math.Min(a.y, High - 0.01f);
					c.y = Math.Min(c.y, High - 0.01f);
					var low = side > 0 ? z - 0.05f : z - proud;
					var high = side > 0 ? z + proud : z + 0.05f;
					b.Hexa(new[] { new Vector3(p.x, p.y, low), new Vector3(q.x, q.y, low), new Vector3(a.x, a.y, low), new Vector3(c.x, c.y, low), new Vector3(p.x, p.y, high), new Vector3(q.x, q.y, high), new Vector3(a.x, a.y, high), new Vector3(c.x, c.y, high) }, 0.012f, 0);
				}
				for (int k = -1; k <= 1 && b.Middling; k += 2)
				{
					for (int i = 0; i < 4; i++)
					{
						float w = i % 2 == 0 ? 0.42f : 0.28f;
						b.Box(k > 0 ? half : -half - w, spring * i / 4f + 0.006f, side > 0 ? z - 0.05f : z - 0.05f, k > 0 ? half + w : -half, spring * (i + 1) / 4f - 0.006f, z + 0.05f, 0.015f, 0, Faces.None, true);
					}
				}
			}
			// The way through: walls and a vault, with ribs.
			b.Use(Surface.Stone);
			for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(k * half, 0f, -Thick), new Vector3(k * half, 0f, Thick), new Vector3(k * half, spring, Thick), new Vector3(k * half, spring, -Thick), new Vector3(-k, 0f, 0f));
			var vault = new Vector3[steps + 1, 2];
			for (int i = 0; i <= steps; i++)
			{
				Vector2 p = OnArch(i / (float)steps, half, spring, rise, false, out _);
				vault[i, 0] = new Vector3(p.x, p.y, Thick);
				vault[i, 1] = new Vector3(p.x, p.y, -Thick);
			}
			b.Net(vault, 60f);
			b.Use(Surface.Flagstone);
			b.Quad(new Vector3(half, 0.02f, -Thick - 0.1f), new Vector3(-half, 0.02f, -Thick - 0.1f), new Vector3(-half, 0.02f, Thick + 0.1f), new Vector3(half, 0.02f, Thick + 0.1f));
			for (int k = -1; k <= 1; k += 2)
			{
				b.SolidBetween(k > 0 ? half : -2f, 0f, -Thick, k > 0 ? 2f : -half, High, Thick);
				b.Solid(new Vector3(k * 1.2f, 2.55f, 0f), new Vector3(0.5f, 0.5f, 2f), 0f);
			}
			b.SolidBetween(-half, 2.85f, -Thick, half, High, Thick);
		}
	}
}
