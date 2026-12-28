using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The dressed stone of a palace and its garden, and the earth walls of a kasbah.</summary>
	/// <remarks>Palace and kasbah walls have their inside at z = −0.14 as every house wall does, and are thicker outward.</remarks>
	internal static partial class FortressParts
	{
		private const float PalaceOut = 0.24f, Inside = -0.14f;

		private static void Palace(List<BuiltinPiece> list)
		{
			Panel(list, FortressPart.PalaceWall, "Palace Wall", b =>
			{
				Dressed(b, 0f, 0f, 0f);
				if (b.Middling)
				{
					// A sunk panel framed by a moulding.
					b.Use(Surface.Carved);
					Frame(b, -0.62f, 0.8f, 0.62f, 2.5f, 0.07f, 0.03f);
				}
				b.SolidBetween(-1f, 0f, Inside, 1f, High, PalaceOut);
			});
			Panel(list, FortressPart.PalaceWindow, "Palace Window", b =>
			{
				const float half = 0.52f, foot = 0.55f, spring = 2.15f, rise = 0.5f;
				Dressed(b, half, foot, spring, rise);
				b.Use(Surface.Carved);
				b.ArchStones(half, spring, rise, 0.17f, PalaceOut - 0.03f, PalaceOut + 0.05f, b.Fine ? 9 : 5);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half : -half - 0.15f, foot, PalaceOut - 0.03f, k > 0 ? half + 0.15f : -half, spring, PalaceOut + 0.05f, 0.015f, 1, Faces.Back);
				b.Box(-half - 0.24f, foot - 0.13f, PalaceOut - 0.03f, half + 0.24f, foot, PalaceOut + 0.13f, 0.02f, 0, Faces.Back);
				b.Box(-0.1f, spring + rise - 0.02f, PalaceOut, 0.1f, spring + rise + 0.3f, PalaceOut + 0.11f, 0.02f, 1, Faces.Back);
				b.Use(Surface.Paint);
				b.Box(-half, foot, -0.03f, half, foot + 0.06f, 0.05f, 0.008f, 0);
				b.Box(-half, spring - 0.05f, -0.03f, half, spring + 0.02f, 0.05f, 0.008f, 0);
				b.Box(-0.035f, foot, -0.02f, 0.035f, spring + rise - 0.02f, 0.05f, 0.008f, 1);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half - 0.05f : -half, foot, -0.03f, k > 0 ? half : -half + 0.05f, spring, 0.05f, 0.008f, 1);
				if (b.Fine) for (int i = 1; i < 4; i++) b.Box(-half, foot + i * 0.4f - 0.012f, -0.005f, half, foot + i * 0.4f + 0.012f, 0.03f, 0f, 0);
				b.Use(Surface.Glass);
				int cuts = b.Sides(8);
				var pane = new List<Vector2> { P(-half, foot), P(half, foot), P(half, spring) };
				for (int i = 1; i < cuts; i++) pane.Add(P(half * (float)Math.Cos(Math.PI * i / cuts), spring + rise * (float)Math.Sin(Math.PI * i / cuts)));
				pane.Add(P(-half, spring));
				b.Extrude(pane, 0.005f, 0.015f);
				b.SolidBetween(-1f, 0f, Inside, 1f, High, PalaceOut);
				b.Opening(-half, foot, half, spring + rise);
			});
			list.Add(FortressPart.PalaceDoor, Facing.Any, "Palace Door", b =>
			{
				const float half = StructureMeasures.DoorWidth * 0.5f, high = StructureMeasures.DoorHeight;
				Dressed(b, half, 0f, high);
				b.Use(Surface.Carved);
				// Half columns with a pediment over them.
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.83f - 0.13f, 0f, PalaceOut - 0.02f, k * 0.83f + 0.13f, 0.32f, PalaceOut + 0.2f, 0.015f, -1, Faces.Back);
					b.Lathe(V(k * 0.83f, 0.32f, PalaceOut + 0.02f), new[] { P(0.125f, 0f), P(0.105f, 0.05f), P(0.095f, 1.8f), P(0.12f, 1.86f), P(0.14f, 1.98f) }, b.Sides(12));
					b.Box(k > 0 ? half : -half - 0.05f, 0f, PalaceOut - 0.02f, k > 0 ? half + 0.05f : -half, high, PalaceOut + 0.04f, 0.01f, 1, Faces.Back);
				}
				b.Box(-1f, 2.3f + 0.15f, PalaceOut - 0.02f, 1f, 2.68f, PalaceOut + 0.2f, 0.015f, 0, Faces.Back);
				b.Extrude(new[] { P(-1f, 2.68f), P(1f, 2.68f), P(0f, 3.14f) }, PalaceOut - 0.02f, PalaceOut + 0.16f, 0.02f, 0);
				b.Use(Surface.Gilded);
				if (b.Middling) b.Lathe(V(0f, 2.8f, PalaceOut + 0.17f), new[] { P(0f, -0.09f), P(0.08f, 0f), P(0f, 0.09f) }, 8);
				b.SolidBetween(-1f, 0f, Inside, -half, High, PalaceOut);
				b.SolidBetween(half, 0f, Inside, 1f, High, PalaceOut);
				b.SolidBetween(-half, high, Inside, half, High, PalaceOut);
				b.Opening(-half, 0f, half, high);
			}).Joins = true;
			list.Add(FortressPart.PalaceCorner, Facing.Any, "Palace Corner", b =>
			{
				b.Use(Surface.Stone);
				b.Box(Inside, 0f, Inside, PalaceOut, High, PalaceOut, 0f, -1, Faces.Ends);
				b.Use(Surface.Carved);
				int rows = b.Fine ? 8 : b.Middling ? 4 : 1;
				for (int i = 0; i < rows; i++) b.Box(-0.22f, High * i / rows + 0.012f, -0.22f, PalaceOut + 0.05f, High * (i + 1) / rows - 0.012f, PalaceOut + 0.05f, b.Fine ? 0.025f : 0f, -1, Faces.Left | Faces.Back, true);
				b.SolidBetween(Inside, 0f, Inside, PalaceOut, High, PalaceOut);
			}).Breaks = true;
			Panel(list, FortressPart.PalaceCornice, "Palace Cornice", b =>
			{
				b.Use(Surface.Carved);
				b.Sweep(new[] { V(-1f, 0f, PalaceOut), V(1f, 0f, PalaceOut) }, new[] { P(-0.4f, 0f), P(0.02f, 0f), P(0.05f, 0.14f), P(0.14f, 0.2f), P(0.3f, 0.3f), P(0.3f, 0.38f), P(-0.4f, 0.42f) }, V(0f, 1f, 0f), null, false, 20f);
				for (int i = 0; i < (b.Fine ? 5 : 0); i++) b.Box(-0.87f + i * 0.4f, 0.12f, PalaceOut + 0.03f, -0.73f + i * 0.4f, 0.28f, PalaceOut + 0.22f, 0.01f, -1, Faces.Back | Faces.Top);
				Rail(b, 0.4f, 0f);
				b.SolidBetween(-1f, 0f, -0.16f, 1f, 1.4f, 0.24f);
			});
			list.Add(FortressPart.PalaceCorniceCorner, Facing.Any, "Palace Cornice Corner", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-0.16f, 0f, -0.16f, PalaceOut + 0.05f, 0.2f, PalaceOut + 0.05f, 0f, -1);
				b.Box(-0.16f, 0.2f, -0.16f, PalaceOut + 0.3f, 0.41f, PalaceOut + 0.3f, 0.02f, -1);
				Pier(b, 0.4f);
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.24f, 1.6f, 0.24f);
			}).Breaks = true;
			Panel(list, FortressPart.Arcade, "Arcade", b =>
			{
				const float half = 0.72f, spring = 2.05f, rise = 0.72f;
				b.Use(Surface.Stone);
				b.ArchedWall(-1f, 1f, High, half, spring, rise, -0.2f, 0.2f, false, b.Sides(12));
				b.Use(Surface.Carved);
				b.ArchStones(half, spring, rise, 0.16f, 0.17f, 0.25f, b.Fine ? 11 : 5);
				b.Box(-1f, High - 0.16f, -0.24f, 1f, High, 0.26f, 0.02f, 0, Faces.Sides);
				for (int k = -1; k <= 1; k += 2)
				{
					float x = k * 0.86f;
					b.Box(x - 0.14f, 0f, -0.2f, x + 0.14f, 0.3f, 0.2f, 0.015f, -1, k > 0 ? Faces.Right : Faces.Left);
					b.Lathe(V(x, 0.3f, 0f), new[] { P(0.17f, 0f), P(0.135f, 0.07f), P(0.12f, 1.5f), P(0.14f, 1.54f), P(0.19f, 1.62f) }, b.Sides(12));
					b.Box(x - 0.14f, 1.92f, -0.22f, x + 0.14f, spring, 0.22f, 0.015f, -1, k > 0 ? Faces.Right : Faces.Left);
					b.SolidBetween(x - 0.14f, 0f, -0.2f, x + 0.14f, High, 0.2f);
				}
				b.SolidBetween(-half, spring + rise, -0.2f, half, High, 0.2f);
				b.Opening(-half, 0f, half, spring + rise);
			});
			list.Add(FortressPart.ArcadeCorner, Facing.Any, "Arcade Corner", b =>
			{
				b.Use(Surface.Carved);
				b.Box(-0.24f, 0f, -0.24f, 0.24f, 0.3f, 0.24f, 0.02f, -1);
				b.Use(Surface.Stone);
				b.Box(-0.2f, 0.3f, -0.2f, 0.2f, High, 0.2f, 0.02f, -1, Faces.Ends);
				b.Use(Surface.Carved);
				b.Box(-0.23f, 1.92f, -0.23f, 0.23f, 2.05f, 0.23f, 0.015f, -1);
				b.Box(-0.26f, High - 0.16f, -0.26f, 0.26f, High, 0.26f, 0.02f, -1);
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, High, 0.2f);
			}).Breaks = true;
			list.Add(FortressPart.PalaceDome, Facing.Any, "Palace Dome", b =>
			{
				// Two metres out at its foot; stretch it.
				int sides = b.Sides(24);
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(2f, 0f), P(2f, 0.2f), P(1.86f, 0.24f), P(1.86f, 0.95f), P(2.02f, 1.0f), P(2.06f, 1.12f), P(1.9f, 1.16f) }, sides, 0f, 360f, 30f);
				b.Use(Swatch.Soot);
				for (int i = 0; i < 12 && b.Middling; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 30f, 0f));
					b.Box(-0.16f, 0.34f, 1.8f, 0.16f, 0.88f, 1.868f, 0f, -1, Faces.Back);
					b.Pop();
				}
				b.Use(Surface.Copper);
				var profile = new List<Vector2>();
				int up = b.Fine ? 9 : 5;
				for (int i = 0; i <= up; i++) profile.Add(P(1.9f * (float)Math.Cos(Math.PI * 0.5 * i / up * 0.94), 1.16f + 1.9f * (float)Math.Sin(Math.PI * 0.5 * i / up)));
				b.Lathe(Vector3.zero, profile.ToArray(), sides);
				if (b.Fine) for (int i = 0; i < 12; i++) b.Tube(Curve(i * 30f + 15f), 0.035f, 5);
				b.Use(Surface.Gilded);
				b.Lathe(V(0f, 3.0f, 0f), new[] { P(0.24f, 0f), P(0.24f, 0.1f), P(0.1f, 0.18f), P(0.09f, 0.34f), P(0.2f, 0.48f), P(0.2f, 0.58f), P(0.05f, 0.72f), P(0f, 1.25f) }, b.Sides(12));
				b.SolidBetween(-1.4f, 0f, -1.4f, 1.4f, 2.6f, 1.4f);

				Vector3[] Curve(float a)
				{
					var way = new Vector3[7];
					for (int i = 0; i < 7; i++) way[i] = On(a, 1.92f * (float)Math.Cos(Math.PI * 0.5 * i / 6 * 0.94), 1.16f + 1.92f * (float)Math.Sin(Math.PI * 0.5 * i / 6));
					return way;
				}
			});

			// ── Its garden ──
			list.Add(FortressPart.Fountain, Facing.Any, "Fountain", b =>
			{
				int sides = b.Sides(24);
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(2.35f, -0.2f), P(2.35f, 0.08f), P(2.15f, 0.12f), P(2.1f, 0.5f), P(2.22f, 0.56f), P(2.22f, 0.66f), P(1.86f, 0.66f), P(1.82f, 0.3f), P(0f, 0.3f) }, sides, 0f, 360f, 30f);
				b.Lathe(V(0f, 0.3f, 0f), new[] { P(0.46f, 0f), P(0.42f, 0.18f), P(0.2f, 0.32f), P(0.17f, 0.75f), P(0.28f, 0.95f), P(0.95f, 1.12f), P(1.05f, 1.26f), P(0.98f, 1.26f), P(0.3f, 1.12f), P(0f, 1.1f) }, sides);
				b.Lathe(V(0f, 1.4f, 0f), new[] { P(0.2f, 0f), P(0.11f, 0.12f), P(0.1f, 0.5f), P(0.18f, 0.62f), P(0.5f, 0.74f), P(0.55f, 0.84f), P(0.5f, 0.84f), P(0.15f, 0.76f), P(0.09f, 0.95f), P(0.14f, 1.08f), P(0.05f, 1.22f), P(0f, 1.24f) }, b.Sides(16));
				b.Use(Swatch.Water);
				b.Lathe(Vector3.zero, new[] { P(1.86f, 0.52f), P(0f, 0.52f) }, sides);
				b.Lathe(Vector3.zero, new[] { P(1.0f, 1.52f), P(0f, 1.52f) }, sides);
				b.Lathe(Vector3.zero, new[] { P(0.52f, 2.22f), P(0f, 2.22f) }, b.Sides(16));
				for (int i = 0; i < 4; i++) b.Solid(V(0f, 0.33f, 0f), V(1.7f, 0.66f, 4.1f), 0f, i * 45f);
				b.SolidBetween(-0.6f, 0f, -0.6f, 0.6f, 2f, 0.6f);
			});
			list.Add(FortressPart.FountainJet, Facing.Any, "Fountain Water", b =>
			{
				b.Use(Swatch.Water);
				for (int i = 0; i < 8; i++)
				{
					b.Tube(new[] { On(i * 45f, 1.02f, 1.55f), On(i * 45f, 1.18f, 1.46f), On(i * 45f, 1.32f, 1.1f), On(i * 45f, 1.4f, 0.5f) }, 0.03f, 4);
					if (b.Middling) b.Tube(new[] { On(i * 45f + 22f, 0.5f, 2.24f), On(i * 45f + 22f, 0.62f, 2.2f), On(i * 45f + 22f, 0.7f, 1.9f), On(i * 45f + 22f, 0.74f, 1.5f) }, 0.018f, 4);
				}
				b.Round(V(0f, 2.6f, 0f), V(0f, 3.1f, 0f), 0.025f, 0.05f, 5);
			});
			for (int n = 0; n < 2; n++)
			{
				bool rose = n == 1;
				list.Add(FortressPart.Urn, Facing.Any, rose ? "Urn With Roses" : "Urn", b =>
				{
					b.Use(Surface.Carved);
					b.Box(-0.26f, 0f, -0.26f, 0.26f, 0.12f, 0.26f, 0.015f);
					b.Box(-0.21f, 0.12f, -0.21f, 0.21f, 0.62f, 0.21f, 0.01f);
					b.Box(-0.26f, 0.62f, -0.26f, 0.26f, 0.7f, 0.26f, 0.015f);
					b.Lathe(V(0f, 0.7f, 0f), new[] { P(0.15f, 0f), P(0.07f, 0.08f), P(0.08f, 0.14f), P(0.25f, 0.28f), P(0.29f, 0.45f), P(0.26f, 0.52f), P(0.33f, 0.58f), P(0.28f, 0.58f), P(0f, 0.52f) }, b.Sides(14));
					b.Use(Surface.Leaves);
					b.Ball(V(0f, 1.36f, 0f), V(0.3f, 0.2f, 0.3f), b.Fine ? 9 : 5);
					if (!b.Middling) { b.SolidBetween(-0.25f, 0f, -0.25f, 0.25f, 1.25f, 0.25f); return; }
					for (int i = 0; i < 9; i++)
					{
						b.Use(rose ? i % 2 == 0 ? Swatch.Red : Swatch.FlowerPink : i % 2 == 0 ? Swatch.FlowerWhite : Swatch.FlowerYellow);
						b.Ball(On(i * 137f, 0.1f + i * 0.022f, 1.56f - i * 0.022f), V(0.055f, 0.045f, 0.055f), 5);
					}
					b.SolidBetween(-0.25f, 0f, -0.25f, 0.25f, 1.25f, 0.25f);
				});
			}
			for (int n = 1; n <= 2; n++)
			{
				int kind = n;
				list.Add(FortressPart.Parterre, Facing.Any, "Parterre " + n, b =>
				{
					// Four metres square: low hedges in a pattern, flowers between them.
					const float half = 1.95f, wide = 0.17f, high = 0.42f;
					b.Use(Surface.Earth);
					b.Box(-half, -0.1f, -half, half, 0.05f, half, 0f, -1, Faces.Bottom);
					b.Use(Surface.Leaves);
					for (int k = 0; k < 4; k++)
					{
						b.Push(Vector3.zero, V(0f, k * 90f, 0f));
						b.Box(-half, 0f, half - wide * 2f, half - wide * 2f, high, half, 0.05f, -1, Faces.Bottom);
						if (kind == 1) b.Box(-wide, 0f, 0.62f, wide, high * 0.9f, half - wide * 2f, 0.05f, -1, Faces.Bottom);
						b.Pop();
						if (kind == 2)
						{
							b.Push(Vector3.zero, V(0f, k * 90f + 45f, 0f));
							b.Box(-wide, 0f, 0.72f, wide, high * 0.9f, 2.15f, 0.05f, -1, Faces.Bottom);
							b.Pop();
						}
					}
					b.Lathe(Vector3.zero, new[] { P(0.8f, 0f), P(0.82f, high * 0.85f), P(0.74f, high * 0.95f), P(0.5f, high * 0.95f), P(0.44f, high * 0.8f), P(0.44f, 0f) }, b.Sides(18));
					b.Ball(V(0f, 0.75f, 0f), V(0.36f, 0.5f, 0.36f), b.Fine ? 10 : 6);
					int flowers = b.Fine ? 22 : b.Middling ? 10 : 0;
					for (int k = 0; k < 4; k++)
					{
						b.Push(Vector3.zero, V(0f, k * 90f + (kind == 1 ? 45f : 0f), 0f));
						for (int i = 0; i < flowers; i++)
						{
							float a = b.Random.Between(-0.62f, 0.62f), z = b.Random.Between(1.0f, kind == 1 ? 1.75f : 1.42f);
							if (Math.Abs(a) > (z - 0.7f) * 1.1f) a *= 0.4f;
							b.Use(k % 2 == 0 ? Swatch.FlowerPink : Swatch.FlowerYellow);
							b.Ball(V(a, b.Random.Between(0.2f, 0.3f), z), V(0.07f, 0.06f, 0.07f), 5);
						}
						b.Pop();
					}
					for (int k = 0; k < 4; k++) b.Solid(On(k * 90f, half - wide, high * 0.5f), V(half * 2f, high, wide * 2f), 0f, k * 90f);
					b.SolidBetween(-0.8f, 0f, -0.8f, 0.8f, 1f, 0.8f);
				});
			}
			for (int n = 0; n < 2; n++)
			{
				bool spiral = n == 1;
				list.Add(FortressPart.Topiary, Facing.Any, spiral ? "Topiary Tiers" : "Topiary Cone", b =>
				{
					b.Use(Surface.Log);
					b.Round(V(0f, -0.1f, 0f), V(0f, 0.6f, 0f), 0.07f, 0.06f, b.Sides(7));
					b.Use(Surface.Leaves);
					if (!spiral) b.Lathe(V(0f, 0.4f, 0f), new[] { P(0f, 0f), P(0.5f, 0.04f), P(0.56f, 0.2f), P(0.42f, 0.95f), P(0.2f, 1.75f), P(0f, 2.15f) }, b.Sides(12), 0f, 360f, 70f);
					else for (int i = 0; i < 3; i++) b.Lathe(V(0f, 0.42f + i * 0.72f, 0f), new[] { P(0f, 0f), P(0.52f - i * 0.12f, 0.06f), P(0.56f - i * 0.12f, 0.2f), P(0.46f - i * 0.12f, 0.4f), P(0.08f, 0.52f), P(0.05f, 0.74f) }, b.Sides(12), 0f, 360f, 70f);
					b.SolidBetween(-0.35f, 0f, -0.35f, 0.35f, 2f, 0.35f);
				});
			}
			Panel(list, FortressPart.Balustrade, "Garden Balustrade", b =>
			{
				b.Use(Surface.Carved);
				Rail(b, 0f, 0f);
				b.SolidBetween(-1f, 0f, -0.16f, 1f, 1.05f, 0.16f);
			});
			list.Add(FortressPart.BalustradePier, Facing.Any, "Garden Balustrade Pier", b =>
			{
				b.Use(Surface.Carved);
				Pier(b, 0f);
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 1.2f, 0.2f);
			}).Breaks = true;
		}

		/// <summary>Two metres of palace wall round a hole, plastered inside, with a plinth and a string course outside.</summary>
		private static void Dressed(PieceBuilder b, float half, float foot, float spring, float rise = 0f)
		{
			for (int side = 0; side < 2; side++)
			{
				bool outside = side == 0;
				float z = outside ? PalaceOut : Inside, to = outside ? 1f : -1f;
				b.Use(Surface.Plaster);
				if (half <= 0f)
				{
					Face(b, V(-1f, 0f, z), V(1f, 0f, z), V(1f, High, z), V(-1f, High, z), V(0f, 0f, to));
					continue;
				}
				for (int k = -1; k <= 1; k += 2) Face(b, V(k * half, 0f, z), V(k, 0f, z), V(k, High, z), V(k * half, High, z), V(0f, 0f, to));
				if (foot > 0f) Face(b, V(-half, 0f, z), V(half, 0f, z), V(half, foot, z), V(-half, foot, z), V(0f, 0f, to));
				int cuts = rise > 0f ? b.Sides(8) : 1;
				for (int i = 0; i < cuts; i++)
				{
					float x0 = -half * (float)Math.Cos(Math.PI * i / cuts), x1 = -half * (float)Math.Cos(Math.PI * (i + 1) / cuts);
					if (cuts == 1) { x0 = -half; x1 = half; }
					float y0 = spring + rise * (float)Math.Sin(Math.PI * i / cuts), y1 = spring + rise * (float)Math.Sin(Math.PI * (i + 1) / cuts);
					Face(b, V(x0, y0, z), V(x1, y1, z), V(x1, High, z), V(x0, High, z), V(0f, 0f, to));
					if (outside) Face(b, V(x0, y0, z), V(x1, y1, z), V(x1, y1, Inside), V(x0, y0, Inside), V(-(x0 + x1) * 0.5f, -1f, 0f));
				}
				if (!outside) continue;
				for (int k = -1; k <= 1; k += 2) Face(b, V(k * half, foot, z), V(k * half, spring, z), V(k * half, spring, Inside), V(k * half, foot, Inside), V(-k, 0f, 0f));
				if (foot > 0f) Face(b, V(-half, foot, z), V(half, foot, z), V(half, foot, Inside), V(-half, foot, Inside), V(0f, 1f, 0f));
			}
			if (!b.Middling) return;
			b.Use(Surface.Carved);
			if (foot > 0f || half <= 0f) b.Box(-1f, 0f, PalaceOut - 0.02f, 1f, 0.3f, PalaceOut + 0.06f, 0f, 0, Faces.Back | Faces.Sides);
			else for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half + 0.05f : -1f, 0f, PalaceOut - 0.02f, k > 0 ? 1f : -half - 0.05f, 0.3f, PalaceOut + 0.06f, 0f, 0, Faces.Back | Faces.Sides);
			b.Box(-1f, High - 0.14f, PalaceOut - 0.02f, 1f, High, PalaceOut + 0.08f, 0.012f, 0, Faces.Back | Faces.Sides);
			b.Use(Surface.Timber);
			if (half <= 0f) b.Box(-1f, 0f, Inside - 0.025f, 1f, 0.95f, Inside + 0.01f, 0f, 1, Faces.Front | Faces.Sides);
		}

		private static void Frame(PieceBuilder b, float x0, float y0, float x1, float y1, float wide, float proud)
		{
			float z0 = PalaceOut - 0.02f, z1 = PalaceOut + proud;
			b.Box(x0, y0, z0, x1, y0 + wide, z1, 0.01f, 0, Faces.Back);
			b.Box(x0, y1 - wide, z0, x1, y1, z1, 0.01f, 0, Faces.Back);
			b.Box(x0, y0 + wide, z0, x0 + wide, y1 - wide, z1, 0.01f, 1, Faces.Back);
			b.Box(x1 - wide, y0 + wide, z0, x1, y1 - wide, z1, 0.01f, 1, Faces.Back);
		}

		/// <summary>Turned balusters under a broad rail, 2 m long.</summary>
		private static void Rail(PieceBuilder b, float y, float z)
		{
			b.Box(-1.012f, y, z - 0.15f, 1.012f, y + 0.12f, z + 0.15f, 0.012f, 0, Faces.Sides);
			b.Box(-1.02f, y + 0.86f, z - 0.17f, 1.02f, y + 1.0f, z + 0.17f, 0.02f, 0, Faces.Sides);
			int count = b.Middling ? 7 : 4;
			for (int i = 0; i < count; i++)
			{
				float x = -1f + 2f * (i + 0.5f) / count;
				if (b.Middling) b.Lathe(V(x, y + 0.12f, z), new[] { P(0.08f, 0f), P(0.05f, 0.06f), P(0.09f, 0.24f), P(0.045f, 0.5f), P(0.075f, 0.7f), P(0.08f, 0.74f) }, b.Fine ? 8 : 5);
				else b.Box(x - 0.07f, y + 0.12f, z - 0.07f, x + 0.07f, y + 0.86f, z + 0.07f, 0f, 1, Faces.Ends);
			}
		}

		private static void Pier(PieceBuilder b, float y)
		{
			b.Box(-0.2f, y, -0.2f, 0.2f, y + 1.02f, 0.2f, 0.015f, 1, Faces.Bottom);
			b.Box(-0.24f, y + 1.02f, -0.24f, 0.24f, y + 1.12f, 0.24f, 0.02f);
			b.Lathe(V(0f, y + 1.12f, 0f), new[] { P(0.13f, 0f), P(0.07f, 0.08f), P(0.17f, 0.22f), P(0.18f, 0.32f), P(0.1f, 0.46f), P(0f, 0.5f) }, b.Sides(12));
		}

		// ── The kasbah: earth walls that lean in, 3.2 m to a storey ──

		private static void Kasbah(List<BuiltinPiece> list)
		{
			for (int n = 1; n <= 2; n++)
			{
				int seed = n;
				Panel(list, FortressPart.KasbahWall, "Kasbah Wall " + n, b =>
				{
					Rammed(b, 0f, 0f, 0f, seed);
					b.SolidBetween(-1f, 0f, Inside, 1f, High, 0.36f);
				});
			}
			Panel(list, FortressPart.KasbahWindow, "Kasbah Window", b =>
			{
				const float half = 0.34f, foot = 1.05f, head = 2.05f;
				Rammed(b, half, foot, head, 3);
				b.Use(Surface.Plaster);
				// A whitened frame, stepped, and a lattice of cedar.
				for (int i = 0; i < 2; i++) b.Box(-half - 0.2f + i * 0.08f, head + i * 0.1f, 0.34f, half + 0.2f - i * 0.08f, head + 0.1f + i * 0.1f, 0.4f, 0.01f, 0, Faces.Back);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half : -half - 0.13f, foot, 0.34f, k > 0 ? half + 0.13f : -half, head, 0.385f, 0.01f, 1, Faces.Back);
				b.Box(-half - 0.18f, foot - 0.1f, 0.34f, half + 0.18f, foot, 0.42f, 0.01f, 0, Faces.Back);
				b.Use(Surface.Timber);
				int bars = b.Fine ? 6 : 3;
				for (int i = 1; i < bars; i++)
				{
					float t = i / (float)bars;
					b.Box(-half + half * 2f * t - 0.015f, foot, 0.2f, -half + half * 2f * t + 0.015f, head, 0.24f, 0f, 1);
					b.Box(-half, foot + (head - foot) * t - 0.015f, 0.19f, half, foot + (head - foot) * t + 0.015f, 0.23f, 0f, 0);
				}
				b.SolidBetween(-1f, 0f, Inside, 1f, High, 0.36f);
				b.Opening(-half, foot, half, head);
			});
			list.Add(FortressPart.KasbahDoor, Facing.Any, "Kasbah Door", b =>
			{
				const float half = StructureMeasures.DoorWidth * 0.5f, high = StructureMeasures.DoorHeight;
				Rammed(b, half, 0f, high, 4);
				b.Use(Surface.Plaster);
				for (int i = 0; i < 3; i++) b.Box(-half - 0.3f + i * 0.13f, high + i * 0.13f, 0.35f, half + 0.3f - i * 0.13f, high + 0.13f + i * 0.13f, 0.44f, 0.012f, 0, Faces.Back);
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half : -half - 0.24f, 0f, 0.35f, k > 0 ? half + 0.24f : -half, high, 0.42f, 0.012f, 1, Faces.Back);
				b.Use(Surface.Timber);
				b.Box(-half - 0.1f, high - 0.12f, 0.1f, half + 0.1f, high, 0.36f, 0.02f, 0);
				b.SolidBetween(-1f, 0f, Inside, -half, High, 0.36f);
				b.SolidBetween(half, 0f, Inside, 1f, High, 0.36f);
				b.SolidBetween(-half, high, Inside, half, High, 0.36f);
				b.Opening(-half, 0f, half, high);
			}).Joins = true;
			list.Add(FortressPart.KasbahCorner, Facing.Any, "Kasbah Corner", b =>
			{
				b.Use(Surface.Adobe);
				b.Box(Inside, 0f, Inside, 0.36f, High, 0.36f, b.Fine ? 0.05f : 0f, -1, Faces.Ends | Faces.Left | Faces.Back);
				b.SolidBetween(Inside, 0f, Inside, 0.36f, High, 0.36f);
			}).Breaks = true;
			Panel(list, FortressPart.KasbahCrown, "Kasbah Crown", b =>
			{
				// A band of blind lozenges under a parapet of stepped teeth.
				b.Use(Surface.Adobe);
				b.Box(-1f, 0f, Inside, 1f, 1.15f, 0.34f, 0f, 0, Faces.Sides | Faces.Bottom);
				b.Use(Surface.Plaster);
				b.Box(-1f, 0f, 0.3f, 1f, 0.09f, 0.4f, 0f, 0, Faces.Back | Faces.Sides);
				b.Box(-1f, 1.0f, 0.3f, 1f, 1.09f, 0.4f, 0f, 0, Faces.Back | Faces.Sides);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					float x = -0.75f + i * 0.5f;
					b.Extrude(new[] { P(x - 0.2f, 0.545f), P(x, 0.2f), P(x + 0.2f, 0.545f), P(x, 0.89f) }, 0.3f, 0.375f, 0.012f, -1, false);
					b.Use(Swatch.Clay);
					b.Extrude(new[] { P(x - 0.09f, 0.545f), P(x, 0.39f), P(x + 0.09f, 0.545f), P(x, 0.70f) }, 0.33f, 0.385f, 0f, -1, false);
					b.Use(Surface.Plaster);
				}
				b.Use(Surface.Adobe);
				for (int i = 0; i < 2; i++)
				{
					float x = -0.5f + i;
					b.Extrude(new[] { P(x - 0.4f, 1.13f), P(x + 0.4f, 1.13f), P(x + 0.4f, 1.42f), P(x + 0.25f, 1.42f), P(x + 0.25f, 1.66f), P(x + 0.11f, 1.66f), P(x + 0.11f, 1.9f), P(x - 0.11f, 1.9f), P(x - 0.11f, 1.66f), P(x - 0.25f, 1.66f), P(x - 0.25f, 1.42f), P(x - 0.4f, 1.42f) }, 0f, 0.28f, b.Fine ? 0.03f : 0f);
				}
				b.SolidBetween(-1f, 0f, Inside, 1f, 1.5f, 0.36f);
			});
			list.Add(FortressPart.KasbahHorn, Facing.Any, "Kasbah Horn", b =>
			{
				// The corner over the crown: a stepped horn drawn up to a point.
				b.Use(Surface.Adobe);
				b.Box(Inside, 0f, Inside, 0.38f, 1.15f, 0.38f, b.Fine ? 0.04f : 0f);
				for (int i = 0; i < 4; i++)
				{
					float half = 0.3f - i * 0.065f, y = 1.12f + i * 0.36f;
					b.Box(0.1f - half, y, 0.1f - half, 0.1f + half, y + 0.4f, 0.1f + half, b.Fine ? 0.04f : 0f, -1, Faces.Bottom);
				}
				b.Use(Surface.Plaster);
				b.Ball(V(0.1f, 2.66f, 0.1f), V(0.12f, 0.14f, 0.12f), b.Fine ? 9 : 5);
				b.SolidBetween(Inside, 0f, Inside, 0.38f, 2.2f, 0.38f);
			}).Breaks = true;
		}

		/// <summary>Rammed earth round a hole: the lifts of the shutters show as faint ridges, with a row of put-log holes.</summary>
		private static void Rammed(PieceBuilder b, float half, float foot, float head, int seed)
		{
			const float outer = 0.36f;
			for (int side = 0; side < 2; side++)
			{
				bool outside = side == 0;
				float z = outside ? outer : Inside, to = outside ? 1f : -1f;
				b.Use(outside ? Surface.Adobe : Surface.Plaster);
				if (half <= 0f)
				{
					if (outside && b.Fine)
					{
						var net = new Vector3[7, 7];
						for (int i = 0; i <= 6; i++) for (int j = 0; j <= 6; j++)
						{
							bool edge = i == 0 || i == 6 || j == 0 || j == 6;
							net[i, j] = V(-1f + i / 3f, High * j / 6f, z + (edge ? 0f : 0.05f * (PieceBuilder.Noise(V(i * 0.8f, j * 0.8f, seed), 13) - 0.4f)));
						}
						b.Net(net, 60f);
					}
					else Face(b, V(-1f, 0f, z), V(1f, 0f, z), V(1f, High, z), V(-1f, High, z), V(0f, 0f, to));
					continue;
				}
				for (int k = -1; k <= 1; k += 2) Face(b, V(k * half, 0f, z), V(k, 0f, z), V(k, High, z), V(k * half, High, z), V(0f, 0f, to));
				if (foot > 0f) Face(b, V(-half, 0f, z), V(half, 0f, z), V(half, foot, z), V(-half, foot, z), V(0f, 0f, to));
				Face(b, V(-half, head, z), V(half, head, z), V(half, High, z), V(-half, High, z), V(0f, 0f, to));
				if (!outside) continue;
				for (int k = -1; k <= 1; k += 2) Face(b, V(k * half, foot, z), V(k * half, head, z), V(k * half, head, Inside), V(k * half, foot, Inside), V(-k, 0f, 0f));
				Face(b, V(-half, head, z), V(half, head, z), V(half, head, Inside), V(-half, head, Inside), V(0f, -1f, 0f));
				if (foot > 0f) Face(b, V(-half, foot, z), V(half, foot, z), V(half, foot, Inside), V(-half, foot, Inside), V(0f, 1f, 0f));
			}
			b.Use(Swatch.Soot);
			for (int k = -1; k <= 1 && b.Fine && half <= 0f; k += 2) b.Box(k * 0.5f - 0.04f, 2.72f, outer - 0.02f, k * 0.5f + 0.04f, 2.8f, outer + 0.012f, 0f, -1, Faces.Back);
		}
	}
}
