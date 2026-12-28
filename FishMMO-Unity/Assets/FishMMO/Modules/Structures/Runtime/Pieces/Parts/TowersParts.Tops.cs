using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What crowns a tower: belfries, clocks, telescopes, sweeping roofs, rings and crystals; and what some of them stand on.</summary>
	internal static partial class TowersParts
	{
		private static void Tops(List<BuiltinPiece> list)
		{
			list.Add(TowersPart.BelfryArch, Facing.Any, "Belfry Arch", b =>
			{
				const float back = KeepOut - 0.5f, sill = 0.9f, half = 0.62f, spring = 1.9f, rise = 0.62f;
				var hole = new Hole(half, sill, spring, rise);
				b.Use(Surface.Stone);
				Pierced(b, -1f, 1f, 0f, High, back, KeepOut, hole, hole);
				b.SolidBetween(-1f, 0f, back, 1f, 1.1f, KeepOut);
				b.SolidBetween(-1f, 1.1f, back, -half, High, KeepOut);
				b.SolidBetween(half, 1.1f, back, 1f, High, KeepOut);
				b.Opening(-half, sill, half, spring + rise);
				if (b.Level > 1) return;
				b.Use(Surface.StoneTrim);
				b.ArchStones(half, spring, rise, 0.20f, KeepOut - 0.12f, KeepOut + 0.05f, 9);
				b.Box(-1f, sill - 0.12f, KeepOut - 0.55f, 1f, sill, KeepOut + 0.08f, 0.02f, 0, Faces.Sides, true);
				for (int k = -1; k <= 1; k += 2)
				{
					// Half columns in the jambs.
					b.Round(new Vector3(k * (half + 0.02f), sill, KeepOut - 0.02f), new Vector3(k * (half + 0.02f), spring - 0.12f, KeepOut - 0.02f), 0.08f, 0.075f, 8, false, false);
					b.Box(k * (half + 0.02f) - 0.13f, spring - 0.14f, KeepOut - 0.2f, k * (half + 0.02f) + 0.13f, spring, KeepOut + 0.11f, 0.02f, 0, Faces.Back, true);
				}
			}).Breaks = true;
			list.Add(TowersPart.GreatBell, Facing.Any, "Great Bell", b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(new Vector3(0f, -1.35f, 0f), new[]
				{
					new Vector2(0.50f, 0.04f), new Vector2(0.62f, 0f), new Vector2(0.60f, 0.10f), new Vector2(0.48f, 0.28f), new Vector2(0.40f, 0.55f), new Vector2(0.36f, 0.86f), new Vector2(0.27f, 1.03f), new Vector2(0.10f, 1.10f), new Vector2(0f, 1.10f),
				}, 20);
				b.Lathe(new Vector3(0f, -1.35f, 0f), new[] { new Vector2(0f, 1.0f), new Vector2(0.24f, 0.98f), new Vector2(0.33f, 0.8f), new Vector2(0.38f, 0.5f), new Vector2(0.50f, 0.04f) }, 16);
				if (b.Middling)
				{
					b.RingSlab(0.415f, 0.36f, 0f, 360f, -0.86f, -0.82f, 20, 0.008f);
					b.RingSlab(0.375f, 0.30f, 0f, 360f, -0.52f, -0.49f, 20, 0.008f);
					b.Use(Surface.Metal);
					b.Round(new Vector3(0f, -0.4f, 0f), new Vector3(0f, -1.3f, 0f), 0.025f, 0.03f, 6);
					b.Ball(new Vector3(0f, -1.32f, 0f), new Vector3(0.09f, 0.10f, 0.09f), 8);
					for (int k = -1; k <= 1; k += 2) b.Box(k * 0.16f - 0.03f, -0.30f, -0.15f, k * 0.16f + 0.03f, 0.15f, 0.15f, 0.01f, 1);
				}
				b.Use(Surface.Timber);
				b.Box(-0.82f, -0.13f, -0.12f, 0.82f, 0.13f, 0.12f, 0.03f, 0, Faces.None, true);
			});
			list.Add(TowersPart.BellFrame, Facing.Any, "Bell Frame", b =>
			{
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					float x = k * 0.80f;
					b.Box(x - 0.1f, 0f, -0.95f, x + 0.1f, 0.2f, 0.95f, 0.02f, 2, Faces.Bottom, true);
					b.Box(x - 0.1f, 1.72f, -0.24f, x + 0.1f, 1.92f, 0.24f, 0.02f, 2, Faces.None, true);
					for (int z = -1; z <= 1; z += 2) b.Beam(new Vector3(x, 0.15f, z * 0.80f), new Vector3(x, 1.78f, z * 0.12f), 0.15f, 0.15f, new Vector3(1f, 0f, 0f));
					if (b.Middling) b.Box(x - 0.06f, 0.85f, -0.48f, x + 0.06f, 0.98f, 0.48f, 0.015f, 2, Faces.None, true);
				}
				b.Box(-0.8f, 0.02f, -0.92f, 0.8f, 0.18f, -0.76f, 0.02f, 0, Faces.Sides, true);
				b.Box(-0.8f, 0.02f, 0.76f, 0.8f, 0.18f, 0.92f, 0.02f, 0, Faces.Sides, true);
				b.SolidBetween(-0.95f, 0f, -0.6f, 0.95f, 1.9f, 0.6f);
			});

			list.Add(TowersPart.ClockFace, Facing.Any, "Clock Face", b =>
			{
				b.Push(Vector3.zero, new Vector3(90f, 0f, 0f));
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.38f, -0.02f), new Vector2(1.38f, 0.12f), new Vector2(1.28f, 0.20f), new Vector2(1.18f, 0.18f), new Vector2(1.14f, 0.08f) }, 32);
				b.Use(Surface.Plaster);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.16f, 0.08f), new Vector2(0f, 0.08f) }, 32);
				b.Use(Surface.Metal);
				b.RingSlab(1.12f, 1.07f, 0f, 360f, 0.08f, 0.10f, 32, 0f);
				if (b.Middling) b.RingSlab(0.74f, 0.71f, 0f, 360f, 0.08f, 0.10f, 32, 0f);
				b.Pop();
				b.Use(Surface.Gilded);
				for (int i = 0; i < 12; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, 0f, i * 30f));
					bool quarter = i % 3 == 0;
					if (quarter || b.Middling) b.Box(quarter ? -0.05f : -0.025f, 0.77f, 0.08f, quarter ? 0.05f : 0.025f, 1.04f, 0.115f, 0.008f, 1, Faces.Back);
					b.Pop();
				}
			});
			list.Add(TowersPart.ClockHand, Facing.Any, "Clock Hand", b =>
			{
				b.Use(Surface.Metal);
				b.Extrude(new[] { new Vector2(-0.03f, -0.22f), new Vector2(0.03f, -0.22f), new Vector2(0.045f, 0.5f), new Vector2(0.11f, 0.68f), new Vector2(0f, 1f), new Vector2(-0.11f, 0.68f), new Vector2(-0.045f, 0.5f) }, -0.012f, 0.012f, 0.004f);
				b.Push(Vector3.zero, new Vector3(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[] { new Vector2(0.09f, -0.02f), new Vector2(0.09f, 0.02f), new Vector2(0f, 0.035f) }, 12);
				b.Pop();
			});

			list.Add(TowersPart.Telescope, Facing.Any, "Telescope", b =>
			{
				// A round foot, a fork, and the tube looking up over +z.
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.95f, 0f), new Vector2(0.95f, 0.16f), new Vector2(0.80f, 0.24f), new Vector2(0.42f, 0.32f), new Vector2(0.34f, 0.9f), new Vector2(0.44f, 1.02f), new Vector2(0f, 1.02f) }, 20);
				b.Use(Swatch.Brass);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(new Vector3(k * 0.36f, 1.0f, 0f), new Vector3(k * 0.36f, 1.98f, 0f), 0.08f, 0.24f, new Vector3(0f, 0f, 1f), 0.02f);
				}
				b.Push(new Vector3(0f, 1.8f, 0f), new Vector3(-42f, 0f, 0f));
				b.Use(Swatch.Brass);
				b.Push(Vector3.zero, new Vector3(90f, 0f, 0f));
				b.Lathe(Vector3.zero, new[]
				{
					new Vector2(0.05f, -1.75f), new Vector2(0.13f, -1.72f), new Vector2(0.13f, -1.45f), new Vector2(0.18f, -1.42f), new Vector2(0.18f, -0.55f), new Vector2(0.27f, -0.50f), new Vector2(0.27f, 0.70f), new Vector2(0.31f, 0.72f), new Vector2(0.31f, 0.80f), new Vector2(0.25f, 0.82f), new Vector2(0.27f, 2.55f), new Vector2(0.34f, 2.60f), new Vector2(0.34f, 2.85f), new Vector2(0.28f, 2.85f), new Vector2(0.28f, 2.70f),
				}, 18, 0f, 360f, 30f);
				b.Use(Surface.Glass);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.28f, 2.72f), new Vector2(0.15f, 2.78f), new Vector2(0f, 2.80f) }, 14);
				b.Pop();
				b.Use(Surface.Timber);
				b.Round(new Vector3(-0.44f, 0f, 0f), new Vector3(0.44f, 0f, 0f), 0.07f, 0.07f, 10);
				b.Pop();
				if (b.Fine)
				{
					// The wheel that tilts it.
					b.Use(Swatch.Brass);
					b.Push(new Vector3(0.50f, 1.45f, 0f), new Vector3(0f, 0f, 90f));
					b.Lathe(Vector3.zero, new[] { new Vector2(0.24f, -0.02f), new Vector2(0.27f, 0f), new Vector2(0.24f, 0.02f), new Vector2(0.21f, 0f), new Vector2(0.24f, -0.02f) }, 18);
					for (int i = 0; i < 3; i++)
					{
						StructureMath.SinCos(i * 60f, out float s, out float c);
						b.Round(new Vector3(s * 0.23f, 0f, c * 0.23f), new Vector3(-s * 0.23f, 0f, -c * 0.23f), 0.013f, 0.013f, 5);
					}
					b.Pop();
				}
				b.Solid(new Vector3(0f, 1f, 0f), new Vector3(1.1f, 2f, 1.1f));
			});

			list.Add(TowersPart.PagodaRoof, Facing.Any, "Pagoda Roof", b => PagodaRoof(b, 3f, 0.08f, 1.85f, 0.52f));
			list.Add(TowersPart.PagodaSkirt, Facing.Any, "Pagoda Skirt", b => PagodaRoof(b, 4.7f, 3.05f, 0.95f, 0.55f));
			list.Add(TowersPart.PagodaBracket, Facing.Any, "Pagoda Bracket", b =>
			{
				// Blocks and arms that grow out of a post, each reaching further; their back on z = 0, their top at y = 0.
				b.Use(Surface.Paint);
				b.Box(-0.12f, -0.62f, -0.12f, 0.12f, -0.46f, 0.14f, 0.02f, 0, Faces.None, true);
				int rows = b.Middling ? 3 : 1;
				for (int i = 0; i < rows; i++)
				{
					float y = -0.46f + i * 0.155f, half = 0.28f + i * 0.13f, reach = 0.26f + i * 0.22f;
					b.Box(-half, y, -0.06f, half, y + 0.10f, 0.08f, 0.015f, 0, Faces.None, true);
					b.Box(-0.06f, y, -0.1f, 0.06f, y + 0.11f, reach, 0.015f, 2, Faces.None, true);
					if (!b.Fine) continue;
					for (int k = -1; k <= 1; k++) b.Box(k * (half - 0.07f) - 0.07f, y + 0.10f, -0.07f, k * (half - 0.07f) + 0.07f, y + 0.155f, 0.09f, 0.01f, 0, Faces.Bottom, true);
				}
			});

			list.Add(TowersPart.SeaRock, Facing.Any, "Sea Rock", b =>
			{
				b.Use(Surface.Rock);
				// One great mass cut off level for the building, and what broke off it round the foot.
				b.Lathe(Vector3.zero, new[] { new Vector2(3.55f, 0f), new Vector2(0f, 0f) }, 18);
				int around = b.Sides(26), rows = b.Fine ? 9 : b.Middling ? 5 : 3;
				var net = new Vector3[around + 1, rows + 1];
				for (int i = 0; i <= around; i++)
				{
					float a = 360f * (i % around) / around;
					for (int j = 0; j <= rows; j++)
					{
						float t = j / (float)rows, y = -4.2f + 4.2f * t;
						Vector3 way = On(a, 1f, 0f);
						float rough = Noise(way * 2.3f + new Vector3(4f, y * 0.55f, 9f), 17) * 1.5f + Noise(way * 5.1f + new Vector3(1f, y * 1.4f, 3f), 18) * 0.7f;
						float r = 3.5f + (1f - t) * 1.5f + (rough - 1.0f) * (0.25f + (1f - t) * 0.9f);
						// Ledges: the rock steps in where softer beds were washed out.
						r += 0.22f * (float)Math.Floor((1f - t) * 4f);
						net[i, j] = way * (j == rows ? 3.56f : Math.Min(5.35f, Math.Max(3.45f, r))) + new Vector3(0f, y, 0f);
					}
				}
				b.Net(net, 28f, true);
				for (int i = 0; i < (b.Middling ? 9 : 4); i++)
				{
					float a = i * 40f + b.Random.Between(-14f, 14f), size = b.Random.Between(0.5f, 1.15f);
					Vector3 at = On(a, b.Random.Between(4.6f, 5.6f), -3.3f);
					b.Boulder(at, new Vector3(size, size * 0.75f, size * 0.9f), 0.45f, 4, -4.2f);
					b.Solid(at, new Vector3(size * 1.9f, size * 1.4f, size * 1.7f));
				}
				b.SolidBetween(-3.4f, -4.2f, -2.2f, 3.4f, 0f, 2.2f);
				b.SolidBetween(-2.2f, -4.2f, -3.4f, 2.2f, 0f, 3.4f);
				b.Solid(new Vector3(0f, -2.1f, 0f), new Vector3(5.3f, 4.2f, 5.3f), 0f, 45f);
				b.SolidBetween(-3.4f, -4.2f, -3.4f, 3.4f, -2.2f, 3.4f);
				for (int i = 0; i < 4; i++) b.Solid(new Vector3(0f, -3.4f, 0f), new Vector3(4.4f, 1.8f, 10.6f), 0f, i * 45f);
			});

			list.Add(TowersPart.PyreStack, Facing.Any, "Pyre Stack", b =>
			{
				b.Use(Surface.Log);
				int layers = 6;
				for (int i = 0; i < layers; i++)
				{
					bool along = i % 2 == 0;
					float half = 1.2f - i * 0.10f, y = 0.13f + i * 0.235f;
					int logs = b.Middling ? 5 : 3;
					for (int k = 0; k < logs; k++)
					{
						float at = (k / (logs - 1f) - 0.5f) * 2f * (half - 0.16f), r = b.Random.Between(0.105f, 0.13f), over = b.Random.Between(0f, 0.14f);
						if (along) b.Round(new Vector3(-half - over, y, at), new Vector3(half + over, y, at), r, r * 0.92f, 8);
						else b.Round(new Vector3(at, y, -half - over), new Vector3(at, y, half + over), r, r * 0.92f, 8);
					}
				}
				// Kindling leaned up in the middle, to stand higher than the logs and take first.
				b.Use(Surface.Timber);
				for (int i = 0; i < (b.Fine ? 11 : 5); i++)
				{
					Vector3 way = On(i * 360f / (b.Fine ? 11 : 5) + b.Random.Between(-9f, 9f), 1f, 0f);
					b.Round(way * 0.55f + new Vector3(0f, 1.32f, 0f), way * 0.08f + new Vector3(0f, b.Random.Between(2.2f, 2.55f), 0f), 0.05f, 0.03f, 5);
				}
				b.Use(Swatch.Straw);
				b.Boulder(new Vector3(0f, 1.5f, 0f), new Vector3(0.5f, 0.42f, 0.5f), 0.3f, 4, 1.3f);
				b.SolidBetween(-1.15f, 0f, -1.15f, 1.15f, 1.5f, 1.15f);
			});

			list.Add(TowersPart.FireBowl, Facing.Any, "Fire Bowl", b =>
			{
				b.Use(Swatch.Brass);
				b.Lathe(new Vector3(0f, 0.62f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.45f, 0.06f), new Vector2(0.85f, 0.30f), new Vector2(1.02f, 0.62f), new Vector2(1.10f, 0.66f), new Vector2(1.10f, 0.74f), new Vector2(0.98f, 0.74f), new Vector2(0.80f, 0.42f), new Vector2(0f, 0.36f) }, 26);
				for (int i = 0; i < 3; i++)
				{
					Vector3 way = On(i * 120f + 60f, 1f, 0f);
					b.Tube(Smooth(new[] { way * 0.95f + new Vector3(0f, 0.06f, 0f), way * 0.62f + new Vector3(0f, 0.34f, 0f), way * 0.78f + new Vector3(0f, 0.92f, 0f) }, b.Fine ? 4 : 1), 0.085f, 7);
					b.Ball(way * 0.98f + new Vector3(0f, 0.09f, 0f), new Vector3(0.14f, 0.09f, 0.14f), 8);
				}
				BuiltinPieces.Coals(b, new Vector3(0f, 1.12f, 0f), 0.72f, 1.25f);
				b.SolidBetween(-0.75f, 0f, -0.75f, 0.75f, 1.35f, 0.75f);
				b.Mark(MarkKind.Brazier, new Vector3(0f, 1.6f, 0f), 3f);
				b.Mark(MarkKind.Smoke, new Vector3(0f, 2.6f, 0f), 1.5f);
			});

			list.Add(TowersPart.RuneRing, Facing.Any, "Rune Ring", b =>
			{
				const int stones = 9;
				for (int i = 0; i < stones; i++)
				{
					float from = i * 40f + 2.5f, to = from + b.Random.Between(28f, 35f), y = b.Random.Between(-0.06f, 0.06f);
					b.Use(Surface.Carved);
					b.RingSlab(3.1f, 2.72f, from, to, y - 0.17f, y + 0.17f, b.Fine ? 5 : 2, 0.03f);
					Ends(from, true);
					Ends(to, false);
					b.Use(Surface.Glow);
					if (b.Middling) b.RingSlab(3.115f, 3.05f, from + 2.5f, to - 2.5f, y - 0.035f, y + 0.035f, b.Fine ? 4 : 2, 0f);
					if (!b.Fine) continue;
					for (int k = 0; k < 3; k++)
					{
						b.Push(new Vector3(0f, y, 0f), new Vector3(0f, from + (to - from) * (0.2f + 0.3f * k), 0f));
						b.Box(-0.02f, -0.12f, 3.08f, 0.02f, 0.12f, 3.12f, 0f, 1, Faces.Back);
						b.Box(-0.07f, 0.04f * (k - 1) + 0.02f, 3.08f, 0.07f, 0.04f * (k - 1) + 0.055f, 3.12f, 0f, 0, Faces.Back);
						b.Pop();
					}

					void Ends(float at, bool first) => Face(b, On(at, 2.72f, y - 0.17f), On(at, 2.72f, y + 0.17f), On(at, 3.1f, y + 0.17f), On(at, 3.1f, y - 0.17f), On(at + (first ? -90f : 90f), 1f, 0f));
				}
			});
			list.Add(TowersPart.SpireCrystal, Facing.Any, "Spire Crystal", b =>
			{
				b.Use(Surface.Crystal);
				b.Lathe(new Vector3(0f, 0f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.42f, 0.75f), new Vector2(0.34f, 1.75f), new Vector2(0f, 2.6f) }, 6, 0f, 360f, 5f);
				if (b.Middling)
				{
					for (int i = 0; i < 3; i++)
					{
						Vector3 at = On(i * 120f + 40f, 0.62f, 0.5f + i * 0.22f);
						b.Lathe(at, new[] { new Vector2(0f, 0f), new Vector2(0.10f, 0.2f), new Vector2(0.08f, 0.42f), new Vector2(0f, 0.65f) }, 5, 0f, 360f, 5f);
					}
				}
				b.Mark(MarkKind.Magic, new Vector3(0f, 1.2f, 0f), 2.5f);
			});

			list.Add(TowersPart.HangingBay, Facing.Any, "Hanging Bay", b =>
			{
				// A room no bigger than a chair and a candle, on two leaning struts.
				const float half = 0.72f, deep = 0.95f, high = 1.9f;
				b.Use(Surface.Plaster);
				Pierced(b, -half, half, 0f, high, deep - 0.06f, deep, new Hole(0.34f, 0.72f, 1.3f, 0.30f), new Hole(0.34f, 0.72f, 1.3f, 0.30f), true, 8);
				for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(k * half, 0f, -0.3f), new Vector3(k * half, high, -0.3f), new Vector3(k * half, high, deep), new Vector3(k * half, 0f, deep), new Vector3(k, 0f, 0f));
				b.Use(Surface.Planks);
				b.Box(-half - 0.06f, -0.14f, -0.3f, half + 0.06f, 0f, deep + 0.06f, 0.02f, 0, Faces.Back);
				b.Use(Surface.Glass);
				Face(b, new Vector3(-0.36f, 0.7f, deep - 0.05f), new Vector3(-0.36f, 1.62f, deep - 0.05f), new Vector3(0.36f, 1.62f, deep - 0.05f), new Vector3(0.36f, 0.7f, deep - 0.05f), new Vector3(0f, 0f, 1f));
				b.Mark(MarkKind.Window, new Vector3(0f, 1.1f, deep), 0.7f);
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * half - 0.07f, -0.05f, deep - 0.07f, k * half + 0.07f, high, deep + 0.05f, 0.02f, 1, Faces.None, true);
					b.Beam(new Vector3(k * (half - 0.12f), -1.05f, -0.1f), new Vector3(k * (half - 0.12f), -0.12f, deep - 0.05f), 0.12f, 0.12f, new Vector3(0f, 1f, 0f));
					if (b.Middling) b.Box(k > 0 ? 0.34f : -0.42f, 0.66f, deep - 0.03f, k > 0 ? 0.42f : -0.34f, 1.36f, deep + 0.05f, 0.015f, 1, Faces.Back, true);
				}
				b.Box(-half, 0.58f, deep - 0.04f, half, 0.70f, deep + 0.07f, 0.02f, 0, Faces.Back, true);
				b.Box(-half - 0.06f, high - 0.1f, deep - 0.05f, half + 0.06f, high + 0.03f, deep + 0.07f, 0.02f, 0, Faces.Back, true);
				// Its own steep little roof, leaning on the wall.
				b.Use(Surface.Shingle);
				int courses = b.Fine ? 6 : b.Middling ? 3 : 1;
				for (int i = 0; i < courses; i++)
				{
					float t0 = i / (float)courses, t1 = (i + 1f) / courses;
					float x0 = (half + 0.2f) * (1f - t0) + 0.03f, x1 = (half + 0.2f) * (1f - t1), y0 = high + 1.35f * t0 - 0.02f, y1 = high + 1.35f * t1, z0 = deep + 0.22f - 1.1f * t0 + 0.03f, z1 = deep + 0.22f - 1.1f * t1;
					Face(b, new Vector3(-x0, y0, z0), new Vector3(-x1, y1, z1), new Vector3(x1, y1, z1), new Vector3(x0, y0, z0), new Vector3(0f, 1f, 1f));
					for (int k = -1; k <= 1; k += 2) Face(b, new Vector3(k * x0, y0, z0), new Vector3(k * x1, y1, z1), new Vector3(k * x1, y1, -0.35f), new Vector3(k * x0, y0, -0.35f), new Vector3(k, 1f, 0f));
				}
				b.Use(Surface.Planks);
				Face(b, new Vector3(-half - 0.2f, high - 0.02f, deep + 0.22f), new Vector3(half + 0.2f, high - 0.02f, deep + 0.22f), new Vector3(half + 0.2f, high - 0.02f, -0.35f), new Vector3(-half - 0.2f, high - 0.02f, -0.35f), new Vector3(0f, -1f, 0f), 0);
			});
			list.Add(TowersPart.CrowStep, Facing.Any, "Crow Step", b =>
			{
				b.Use(Surface.Stone);
				b.Box(-0.26f, -1f, -0.17f, 0.26f, 0.5f, 0.17f, 0.01f, -1, Faces.Bottom);
				b.Use(Surface.StoneTrim);
				b.Box(-0.31f, 0.5f, -0.23f, 0.31f, 0.6f, 0.23f, 0.03f, 0, Faces.None, true);
			});
		}

		/// <summary>A quarter of a roof that swings up at its corners: tiles over boards, a roll along each edge with a beast at its end.</summary>
		private static void PagodaRoof(PieceBuilder b, float eaves, float inner, float high, float lift)
		{
			int across = b.Fine ? 12 : b.Middling ? 6 : 4, up = b.Fine ? 7 : b.Middling ? 4 : 2;
			// u from −1 to 1 along the side, v from the eaves to the top.
			Vector3 At(float u, float v, float drop = 0f)
			{
				float corner = u * u * u * u * (1f - v) * (1f - v), half = (eaves + (inner - eaves) * v) * (1f + 0.045f * corner);
				return new Vector3(u * half, high * (0.42f * v + 0.58f * v * v) + lift * corner - drop, half);
			}
			var top = new Vector3[across + 1, up + 1];
			var under = new Vector3[across + 1, up + 1];
			for (int i = 0; i <= across; i++)
			{
				float u = -1f + 2f * i / across;
				for (int j = 0; j <= up; j++)
				{
					top[i, j] = At(u, j / (float)up);
					under[across - i, j] = At(u, j / (float)up, 0.13f);
				}
			}
			b.Use(Surface.Shingle);
			b.Net(top, 50f);
			b.Use(Surface.Planks);
			b.Net(under, 50f);
			b.Use(Surface.Paint);
			for (int i = 0; i < across; i++) Face(b, top[i, 0], top[i + 1, 0], under[across - i - 1, 0], under[across - i, 0], new Vector3(0f, 0f, 1f), 0);
			if (!b.Middling) return;
			var ridge = new List<Vector3>();
			var sizes = new List<float>();
			for (int j = 0; j <= up; j++)
			{
				ridge.Add(At(1f, j / (float)up) + new Vector3(0f, 0.05f, 0f));
				sizes.Add(1f);
			}
			b.Use(Surface.Shingle);
			b.Tube(ridge, 0.10f, 6, sizes);
			b.Use(Surface.Gilded);
			Vector3 tip = At(1f, 0f), way = StructureMath.Unit(new Vector3(1f, 0f, 1f));
			b.Tube(Smooth(new[] { tip + new Vector3(0f, 0.05f, 0f), tip + way * 0.22f + new Vector3(0f, 0.16f, 0f), tip + way * 0.26f + new Vector3(0f, 0.42f, 0f) }, 3), 0.06f, 6, new[] { 1.2f, 1.1f, 1f, 0.9f, 0.7f, 0.5f, 0.25f });
			if (!b.Fine) return;
			// Rafter ends in a row under the eaves.
			b.Use(Surface.Timber);
			for (int i = 0; i < 9; i++)
			{
				float u = -0.86f + 1.72f * i / 8f;
				Vector3 a = At(u, 0.02f, 0.18f), c = At(u, 0.45f, 0.18f);
				b.Beam(a, c, 0.07f, 0.09f, new Vector3(0f, 1f, 0f), 0f);
			}
		}

		private static void Timber(List<BuiltinPiece> list)
		{
			list.Add(TowersPart.Strut, Facing.Any, "Strut", b =>
			{
				b.Use(Surface.Timber);
				b.Box(-0.09f, -1.35f, -0.04f, 0.09f, -0.12f, 0.12f, 0.02f, 1, Faces.Back, true);
				b.Beam(new Vector3(0f, -1.2f, 0.06f), new Vector3(0f, -0.14f, 0.92f), 0.15f, 0.16f, new Vector3(0f, 1f, 0f));
				b.Box(-0.09f, -0.18f, -0.04f, 0.09f, 0f, 1.06f, 0.02f, 2, Faces.None, true);
			});
			list.Add(TowersPart.PlankStep, Facing.Any, "Plank Step", b =>
			{
				b.Use(Surface.Planks);
				b.Box(-0.5f, -0.09f, -0.2f, 0.5f, 0f, 0.2f, 0.02f, 0, Faces.None, true);
				b.Use(Surface.Timber);
				b.Beam(new Vector3(-0.62f, -0.16f, 0f), new Vector3(0.42f, -0.13f, 0f), 0.12f, 0.12f, new Vector3(0f, 1f, 0f));
				if (b.Middling) b.Beam(new Vector3(-0.55f, -0.6f, 0f), new Vector3(0.18f, -0.18f, 0f), 0.08f, 0.09f, new Vector3(0f, 1f, 0f));
				b.SolidBetween(-0.5f, -0.2f, -0.2f, 0.5f, 0f, 0.2f);
			});
			list.Add(TowersPart.TimberFrame, Facing.Any, "Timber Frame", b => Frame(b, false));
			// Knees in place of crossed braces: one can walk through.
			list.Add(TowersPart.TimberFrame, Facing.Board, "Timber Frame Open", b => Frame(b, true));

			list.Add(TowersPart.GreatTrunk, Facing.Any, "Great Trunk", b => Trunk(b, false));
			list.Add(TowersPart.GreatTrunkFoot, Facing.Any, "Great Trunk Foot", b => Trunk(b, true));
			list.Add(TowersPart.GreatCrown, Facing.Any, "Great Crown", b =>
			{
				// The trunk divides; every bough ends in cushions of leaves.
				int boughs = 6;
				for (int i = 0; i < boughs; i++)
				{
					float a = i * 60f + b.Random.Between(-14f, 14f), reach = b.Random.Between(2.6f, 4.0f), rise = b.Random.Between(3.2f, 5.6f);
					Vector3 way = On(a, 1f, 0f);
					Vector3 tip = way * reach + new Vector3(0f, rise, 0f);
					b.Use(Surface.Log);
					b.Limb(new[] { way * 0.35f - new Vector3(0f, 0.6f, 0f), way * 0.9f + new Vector3(0f, rise * 0.35f, 0f), way * reach * 0.62f + new Vector3(0f, rise * 0.72f, 0f), tip }, new[] { 0.62f, 0.42f, 0.24f, 0.10f }, 9);
					b.Use(Surface.Leaves);
					float size = b.Random.Between(1.7f, 2.3f);
					b.Boulder(tip + new Vector3(0f, 0.3f, 0f), new Vector3(size, size * 0.66f, size), 0.42f, 6);
					if (b.Middling) b.Boulder(tip + On(a + 55f, 1.7f, -0.5f), new Vector3(size * 0.7f, size * 0.5f, size * 0.7f), 0.45f, 5);
				}
				b.Boulder(new Vector3(0.2f, 6.2f, -0.1f), new Vector3(2.7f, 1.7f, 2.6f), 0.4f, 7);
			});

			list.Add(TowersPart.WaterTank, Facing.Any, "Water Tank", b =>
			{
				const float r = 2f, high = 2.6f;
				b.Use(Surface.Timber);
				int staves = b.Fine ? 28 : b.Middling ? 18 : 10;
				for (int i = 0; i < staves; i++)
				{
					float half = r * (float)Math.Tan(Math.PI / staves) - (b.Fine ? 0.006f : 0f);
					b.Push(Vector3.zero, new Vector3(0f, 360f * i / staves, 0f));
					b.Box(-half, 0f, r - 0.07f, half, high + (b.Fine ? b.Random.Between(-0.02f, 0.03f) : 0f), r, 0.012f, 1, Faces.Back | Faces.Bottom, true);
					b.Pop();
				}
				b.Use(Surface.Planks);
				b.Lathe(Vector3.zero, new[] { new Vector2(0f, 0.02f), new Vector2(r - 0.02f, 0.02f) }, 20);
				b.Use(Surface.Metal);
				for (int i = 0; i < 4 && b.Middling; i++) b.RingSlab(r + 0.02f, r - 0.03f, 0f, 360f, 0.18f + i * 0.72f, 0.25f + i * 0.72f, 24, 0f);
				b.Use(Surface.Shingle);
				int courses = b.Fine ? 5 : 1;
				var profile = new List<Vector2>();
				for (int i = 0; i < courses; i++)
				{
					profile.Add(new Vector2((r + 0.28f) * (1f - i / (float)courses) + 0.04f, high - 0.06f + 1.05f * i / courses));
					profile.Add(new Vector2((r + 0.28f) * (1f - (i + 1f) / courses), high - 0.03f + 1.05f * (i + 1f) / courses));
				}
				b.Lathe(Vector3.zero, profile.ToArray(), 20, 0f, 360f, 30f);
				b.Use(Surface.Planks);
				b.Lathe(new Vector3(0f, high - 0.08f, 0f), new[] { new Vector2(r - 0.05f, 0f), new Vector2(r + 0.33f, 0f) }, 20);
				b.Use(Surface.Metal);
				// The spout with its chain, where the buckets are filled.
				b.Tube(new[] { new Vector3(0f, 0.25f, r - 0.05f), new Vector3(0f, 0.25f, r + 0.42f), new Vector3(0f, 0.02f, r + 0.60f), new Vector3(0f, -0.3f, r + 0.62f) }, 0.07f, 8);
				if (b.Fine) b.Chain(new Vector3(0.12f, 0.4f, r + 0.05f), new Vector3(0.1f, -0.5f, r + 0.45f), 0.1f, 0.09f);
				b.SolidBetween(-1.75f, 0f, -1.75f, 1.75f, high, 1.75f);
				b.Mark(MarkKind.Drip, new Vector3(0f, -0.3f, r + 0.62f), 0.5f);
			});
		}

		/// <summary>A length of a great trunk: furrowed, the same at both ends so lengths stand on one another. The foot spreads into roots.</summary>
		/// <summary>One side of a storey of timber that narrows upward, with the leg at its right end: the next side brings the left one.</summary>
		private static void Frame(PieceBuilder b, bool open)
		{
			const float foot = 2f, head = 1.8f;
			var up = new Vector3(0f, 0f, 1f);
			b.Use(Surface.Timber);
			b.Beam(new Vector3(foot, -0.02f, foot), new Vector3(head, High + 0.02f, head), 0.26f, 0.26f, up, 0.03f);
			b.Beam(new Vector3(-head, High - 0.12f, head), new Vector3(head, High - 0.12f, head), 0.16f, 0.22f, new Vector3(0f, 1f, 0f));
			b.Solid(new Vector3((foot + head) * 0.5f, High * 0.5f, (foot + head) * 0.5f), new Vector3(0.4f, High, 0.4f));
			if (open)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(new Vector3(k * 1.9f, 1.45f, 1.9f), new Vector3(k * 0.72f, High - 0.2f, head + 0.02f), 0.12f, 0.16f, up);
					if (b.Fine) b.Box(k * 1.9f - 0.16f, 1.32f, 1.74f, k * 1.9f + 0.16f, 1.44f, 2.06f, 0.02f, -1, Faces.None, true);
				}
				return;
			}
			b.Beam(new Vector3(-foot, 0.1f, foot - 0.02f), new Vector3(head + 0.05f, High - 0.2f, head + 0.04f), 0.10f, 0.15f, up);
			b.Beam(new Vector3(foot, 0.1f, foot - 0.12f), new Vector3(-head - 0.05f, High - 0.2f, head - 0.08f), 0.10f, 0.15f, up);
			for (int k = -1; k <= 1; k += 2) b.Solid(new Vector3(k * 0.07f, 1.55f, 1.88f), new Vector3(0.24f, 0.14f, 4.8f), 37f, k * 90f);
			if (!b.Fine) return;
			b.Use(Surface.Metal);
			b.Round(new Vector3(0f, High * 0.5f, foot - 0.2f), new Vector3(0f, High * 0.5f, foot - 0.02f), 0.04f, 0.04f, 6);
			for (int k = -1; k <= 1; k += 2) b.Round(new Vector3(k * (head - 0.08f), High - 0.12f, head - 0.1f), new Vector3(k * (head - 0.08f), High - 0.12f, head + 0.14f), 0.03f, 0.03f, 6);
		}

		private static void Trunk(PieceBuilder b, bool foot)
		{
			b.Use(Surface.Log);
			int around = b.Sides(18), rows = b.Fine ? 6 : 3;
			for (int i = 0; i < around; i++)
			{
				// A strip at a time with its grain running up.
				var strip = new Vector3[rows + 1, 2];
				for (int j = 0; j <= rows; j++)
				{
					float t = j / (float)rows;
					strip[j, 0] = At(i + 1, t);
					strip[j, 1] = At(i, t);
				}
				b.Net(strip, 70f);
			}
			for (int i = 0; i < 4; i++) b.Solid(new Vector3(0f, High * 0.5f, 0f), new Vector3(2.2f, High, 0.91f), 0f, i * 45f);
			if (foot)
			{
				for (int i = 0; i < 4; i++) b.Solid(new Vector3(0f, 0.45f, 0f), new Vector3(2.9f, 0.9f, 1.2f), 0f, i * 45f);
				// The five roots.
				for (int i = 0; i < 5; i++) b.Solid(On(11f + i * 72f, 1.55f, 0.35f), new Vector3(0.7f, 0.7f, 1.3f), 0f, 11f + i * 72f);
			}

			Vector3 At(int i, float t)
			{
				float a = 360f * (i % around) / around;
				Vector3 way = On(a, 1f, 0f);
				float waves = 0.06f * (float)Math.Sin(a * Math.PI / 180.0 * 7.0) + 0.04f * (float)Math.Sin(a * Math.PI / 180.0 * 3.0 + 1.0);
				float bend = (float)Math.Sin(t * Math.PI), r = 1.2f + waves + bend * 0.10f * (Noise(way * 2.4f + new Vector3(5f, t * 2f, 2f), 31) - 0.5f) * 2f;
				if (foot)
				{
					float root = Math.Max(0f, (float)Math.Sin(a * Math.PI / 180.0 * 5.0 + 0.6)), low = (1f - t) * (1f - t) * (1f - t);
					r += low * (0.45f + 1.5f * root);
				}
				return way * r + new Vector3(0f, High * t - (foot && t == 0f ? 0.3f : 0f), 0f);
			}
		}
	}
}
