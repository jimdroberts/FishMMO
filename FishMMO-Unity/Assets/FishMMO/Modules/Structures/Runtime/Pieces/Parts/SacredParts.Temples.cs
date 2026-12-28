using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Tiered roofs, domes, wheels and bells, and the big trees elves live in.</summary>
	internal static partial class SacredParts
	{
		private static void Temples(List<BuiltinPiece> list)
		{
			list.Add(SacredPart.PrayerWheel, Facing.Any, "Prayer Wheel", b =>
			{
				// A drum on an axle, 0.9 m tall; its foot at the pivot, so a build can turn it.
				b.Use(Surface.Gilded);
				b.Lathe(Vector3.zero, new[] { new Vector2(0f, 0.04f), new Vector2(0.10f, 0.04f), new Vector2(0.26f, 0.10f), new Vector2(0.28f, 0.16f), new Vector2(0.25f, 0.18f) }, 18);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.25f, 0.72f), new Vector2(0.28f, 0.74f), new Vector2(0.26f, 0.80f), new Vector2(0.10f, 0.86f), new Vector2(0f, 0.86f) }, 18);
				b.Round(V(0f, -0.08f, 0f), V(0f, 0.98f, 0f), 0.022f, 0.022f, 6);
				b.Use(Surface.Copper);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.245f, 0.17f), new Vector2(0.245f, 0.73f) }, 18);
				b.Use(Surface.Gilded);
				for (int i = 0; i < 6 && b.Middling; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 60f, 0f));
					Sign(b, V(0f, 0.45f, 0.232f), i, 0.105f, 0.022f);
					b.Pop();
				}
			});
			list.Add(SacredPart.WheelRail, Facing.Any, "Prayer Wheel Stand", b =>
			{
				// 2 m along x, open to +z and -z: a bench with three seats for wheels and a small roof over them.
				b.Use(Surface.Stone);
				b.Worn(-1.0f, -0.1f, -0.30f, 1.0f, 0.62f, 0.30f, 0.015f, 0.02f, 0, Faces.Bottom);
				b.Use(Swatch.Red);
				for (int k = -1; k <= 1; k += 2) b.Box(k * 0.93f - 0.06f, 0.62f, -0.06f, k * 0.93f + 0.06f, 1.95f, 0.06f, 0.012f, 1, Faces.Bottom);
				b.Box(-1.0f, 1.66f, -0.05f, 1.0f, 1.76f, 0.05f, 0.01f, 0);
				b.Use(Surface.RoofTile);
				b.Hexa(new[] { V(-1.0f, 1.86f, 0f), V(1.0f, 1.86f, 0f), V(-1.0f, 2.20f, -0.02f), V(1.0f, 2.20f, -0.02f), V(-1.0f, 1.80f, 0.55f), V(1.0f, 1.80f, 0.55f), V(-1.0f, 1.86f, 0.55f), V(1.0f, 1.86f, 0.55f) }, 0.01f, 1);
				b.Hexa(new[] { V(-1.0f, 1.80f, -0.55f), V(1.0f, 1.80f, -0.55f), V(-1.0f, 1.86f, -0.55f), V(1.0f, 1.86f, -0.55f), V(-1.0f, 1.86f, 0f), V(1.0f, 1.86f, 0f), V(-1.0f, 2.20f, 0.02f), V(1.0f, 2.20f, 0.02f) }, 0.01f, 1);
				b.Use(Swatch.Red);
				b.Box(-1.0f, 2.17f, -0.07f, 1.0f, 2.28f, 0.07f, 0.02f, 0);
				b.SolidBetween(-1.0f, 0f, -0.30f, 1.0f, 2.2f, 0.30f);
			}).Joining();
			list.Add(SacredPart.BellFrame, Facing.Any, "Bell Frame", b =>
			{
				// Four leaning posts and a small roof; the bell hangs at (0, 2.35, 0).
				b.Use(Surface.Timber);
				for (int x = -1; x <= 1; x += 2)
				{
					for (int z = -1; z <= 1; z += 2) b.Beam(V(x * 1.22f, -0.05f, z * 0.88f), V(x * 1.02f, 2.78f, z * 0.62f), 0.19f, 0.19f, V(0f, 0f, 1f), 0.02f);
					b.Beam(V(x * 1.13f, 1.25f, -0.86f), V(x * 1.13f, 1.25f, 0.86f), 0.12f, 0.16f, V(0f, 1f, 0f), 0.015f);
				}
				for (int z = -1; z <= 1; z += 2)
				{
					b.Beam(V(-1.45f, 2.66f, z * 0.62f), V(1.45f, 2.66f, z * 0.62f), 0.16f, 0.20f, V(0f, 1f, 0f), 0.02f);
					for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 1.10f, 1.95f, z * 0.72f), V(k * 0.55f, 2.60f, z * 0.62f), 0.10f, 0.12f, V(0f, 1f, 0f), 0.012f);
				}
				b.Beam(V(0f, 2.70f, -0.85f), V(0f, 2.70f, 0.85f), 0.24f, 0.26f, V(0f, 1f, 0f), 0.025f);
				for (int z = -1; z <= 1; z += 2) b.Beam(V(z * 1.2f, 2.70f, 0f), V(z * 0.02f, 3.55f, 0f), 0.10f, 0.12f, V(0f, 1f, 0f), 0.01f);
				b.Use(Surface.Shingle);
				int rows = b.Middling ? 4 : 1;
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < rows; i++)
					{
						float t0 = i / (float)rows, t1 = (i + 1.12f) / rows;
						Vector3 At(float t) => V(0f, 3.72f - 0.98f * t, k * 1.32f * t);
						b.Beam(At(t0) + V(0f, 0.02f, 0f), At(t1), 3.3f, 0.05f, V(0f, 1.32f, k * 0.98f), 0.006f);
					}
				}
				b.Use(Surface.Timber);
				b.Box(-1.72f, 3.68f, -0.09f, 1.72f, 3.82f, 0.09f, 0.02f, 0);
				for (int x = -1; x <= 1; x += 2) b.SolidBetween(x * 1.12f - 0.18f, 0f, -0.95f, x * 1.12f + 0.18f, 2.7f, 0.95f);
				b.SolidBetween(-1.65f, 2.6f, -1.3f, 1.65f, 3.7f, 1.3f);
			});
			list.Add(SacredPart.GreatBell, Facing.Any, "Great Bell", b =>
			{
				// Hangs from its pivot; 1.25 m tall.
				b.Use(Surface.Copper);
				b.Lathe(V(0f, -1.30f, 0f), new[] { new Vector2(0.50f, 0f), new Vector2(0.56f, 0.02f), new Vector2(0.55f, 0.10f), new Vector2(0.50f, 0.16f), new Vector2(0.45f, 0.30f), new Vector2(0.455f, 0.33f), new Vector2(0.44f, 0.36f), new Vector2(0.40f, 0.70f), new Vector2(0.405f, 0.74f), new Vector2(0.38f, 0.78f), new Vector2(0.33f, 0.98f), new Vector2(0.20f, 1.08f), new Vector2(0f, 1.11f) }, 24, 0f, 360f, 35f);
				b.Use(Swatch.Soot);
				b.Lathe(V(0f, -1.30f, 0f), new[] { new Vector2(0f, 0.95f), new Vector2(0.28f, 0.85f), new Vector2(0.42f, 0.25f), new Vector2(0.50f, 0f) }, 18);
				b.Use(Swatch.Iron);
				b.Round(V(0f, -0.40f, 0f), V(0f, -1.22f, 0f), 0.028f, 0.028f, 6, false, false);
				b.Ball(V(0f, -1.25f, 0f), V(0.09f, 0.11f, 0.09f), 8);
				b.Tube(new[] { V(-0.10f, -0.20f, 0f), V(-0.10f, -0.03f, 0f), V(0.10f, -0.03f, 0f), V(0.10f, -0.20f, 0f) }, 0.032f, 6);
			});
			list.Add(SacredPart.EaveTier, Facing.Any, "Tiered Roof", b =>
			{
				// A roof whose corners lift: 2 m half at the foot of its slope's top, eaves 3.3 m out at the pivot's height, 1.35 m up to the next wall.
				int across = b.Fine ? 14 : b.Middling ? 8 : 2, up = b.Fine ? 5 : b.Middling ? 3 : 1;
				Vector3 At(float t, float s, float lift)
				{
					float half = 3.3f + (1.75f - 3.3f) * s, corner = (float)Math.Pow(Math.Abs(t), 3.5) * (1f - s) * (1f - s);
					float y = 1.35f * (float)Math.Pow(s, 1.45) + 0.62f * corner + lift;
					float reach = half + 0.22f * corner;
					return V(t * reach, y, reach);
				}
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					var top = new Vector3[across + 1, up + 1];
					var under = new Vector3[across + 1, 2];
					for (int i = 0; i <= across; i++)
					{
						float t = -1f + 2f * i / across;
						for (int k = 0; k <= up; k++) top[i, k] = At(t, k / (float)up, 0f);
						under[across - i, 0] = At(t, 0f, -0.10f);
						Vector3 inner = At(t, 1f, 0f);
						under[across - i, 1] = V(t * 1.75f, 0.15f, 1.75f);
					}
					b.Use(Surface.RoofTile);
					b.Net(top, 50f);
					b.Use(Swatch.Red);
					b.Net(under, 60f);
					// The edge of the eaves, and rafters under it.
					var edge = new Vector3[across + 1, 2];
					for (int i = 0; i <= across; i++)
					{
						float t = -1f + 2f * i / across;
						edge[i, 0] = At(t, 0f, -0.10f);
						edge[i, 1] = At(t, 0f, 0f);
					}
					b.Use(Surface.Timber);
					b.Net(edge, 60f);
					if (b.Fine)
					{
						b.Use(Swatch.Red);
						for (int i = -5; i <= 5; i++)
						{
							Vector3 end = At(i / 5.6f, 0f, -0.15f);
							b.Beam(V(i * 0.30f, 0.08f, 1.75f), end - V(0f, 0f, 0.05f), 0.09f, 0.09f, V(0f, 1f, 0f), 0f, Faces.Back);
						}
					}
					// The hip, thick and turned up at its end.
					b.Use(Surface.RoofTile);
					var hip = new List<Vector3>();
					int steps = b.Fine ? 7 : 3;
					for (int k = 0; k <= steps; k++) hip.Add(At(1f, k / (float)steps, 0.07f));
					hip.Insert(0, hip[0] + V(0.10f, 0.17f, 0.10f));
					b.Tube(hip, 0.10f, 6, null, true);
					if (b.Middling)
					{
						b.Use(Surface.Copper);
						Vector3 tip = At(1f, 0f, -0.10f);
						b.Round(tip, tip - V(0f, 0.16f, 0f), 0.008f, 0.008f, 4, false, false);
						b.Lathe(tip - V(0f, 0.36f, 0f), new[] { new Vector2(0.09f, 0f), new Vector2(0.06f, 0.10f), new Vector2(0.03f, 0.20f), new Vector2(0f, 0.21f) }, 8);
					}
					b.Pop();
				}
				b.SolidBetween(-3.2f, 0f, -3.2f, 3.2f, 0.4f, 3.2f);
				b.SolidBetween(-2.1f, 0.4f, -2.1f, 2.1f, 1.35f, 2.1f);
			});
			list.Add(SacredPart.TierHall, Facing.Any, "Upper Temple Storey", b =>
			{
				// 3.5 m square and 2 m high: red posts, a railed gallery, screens between.
				b.Use(Swatch.Cream);
				b.Box(-1.60f, 0f, -1.60f, 1.60f, 1.86f, 1.60f, 0f, 0, Faces.Ends);
				for (int side = 0; side < 4; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					b.Use(Swatch.Red);
					b.Box(1.52f, 0f, 1.52f, 1.72f, 2f, 1.72f, 0.02f, 1, Faces.Bottom);
					for (int k = -1; k <= 1; k += 2) b.Box(k * 0.60f - 0.08f, 0f, 1.56f, k * 0.60f + 0.08f, 1.86f, 1.68f, 0.015f, 1, Faces.Bottom);
					b.Box(-1.60f, 1.76f, 1.52f, 1.60f, 2f, 1.74f, 0.02f, 0);
					b.Box(-1.95f, 0.02f, 1.62f, 1.95f, 0.12f, 1.95f, 0.012f, 0);
					b.Box(-1.95f, 0.52f, 1.86f, 1.95f, 0.60f, 1.94f, 0.012f, 0);
					if (b.Middling)
					{
						for (int i = -4; i <= 4; i++) b.Box(i * 0.43f - 0.025f, 0.12f, 1.88f, i * 0.43f + 0.025f, 0.52f, 1.92f, 0f, 1, Faces.Ends);
						// Brackets under the roof.
						for (int i = -3; i <= 3; i++) b.Hexa(new[] { V(i * 0.5f - 0.05f, 1.62f, 1.60f), V(i * 0.5f + 0.05f, 1.62f, 1.60f), V(i * 0.5f - 0.05f, 2.02f, 1.60f), V(i * 0.5f + 0.05f, 2.02f, 1.60f), V(i * 0.5f - 0.05f, 1.72f, 1.68f), V(i * 0.5f + 0.05f, 1.72f, 1.68f), V(i * 0.5f - 0.05f, 2.02f, 2.02f), V(i * 0.5f + 0.05f, 2.02f, 2.02f) }, 0.008f, 0, Faces.Back);
						b.Use(Surface.Timber);
						b.Box(-0.52f, 0.12f, 1.60f, 0.52f, 1.70f, 1.63f, 0f, 1, Faces.Back);
						b.Use(Swatch.Gold);
						for (int k = -1; k <= 1; k += 2)
						{
							for (int x = 0; x < 3; x++) b.Box(k * 1.06f - 0.30f + x * 0.28f, 0.60f, 1.60f, k * 1.06f - 0.27f + x * 0.28f, 1.70f, 1.63f, 0f, 1, Faces.Back);
							for (int y = 0; y < 3; y++) b.Box(k * 1.06f - 0.36f, 0.72f + y * 0.36f, 1.60f, k * 1.06f + 0.36f, 0.75f + y * 0.36f, 1.63f, 0f, 0, Faces.Back);
						}
						Sign(b, V(0f, 1.1f, 1.63f), 0, 0.26f, 0.02f);
					}
					b.Pop();
				}
				b.SolidBetween(-1.75f, 0f, -1.75f, 1.75f, 2f, 1.75f);
			});
			list.Add(SacredPart.PavilionPost, Facing.Any, "Temple Post", b =>
			{
				// Round and red on a stone foot, brackets at its head; 3.2 m.
				b.Use(Surface.Stone);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.27f, 0f), new Vector2(0.28f, 0.10f), new Vector2(0.21f, 0.18f), new Vector2(0f, 0.18f) }, 14);
				b.Use(Swatch.Red);
				b.Round(V(0f, 0.16f, 0f), V(0f, 2.95f, 0f), 0.165f, 0.145f, 12, false, false);
				b.Use(Swatch.Gold);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.16f, 2.52f), new Vector2(0.175f, 2.54f), new Vector2(0.175f, 2.66f), new Vector2(0.155f, 2.68f) }, 12);
				b.Use(Swatch.Red);
				for (int i = 0; i < 2; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 90f, 0f));
					b.Box(-0.62f, 3.02f, -0.075f, 0.62f, 3.20f, 0.075f, 0.02f, 0);
					b.Box(-0.36f, 2.86f, -0.07f, 0.36f, 3.02f, 0.07f, 0.02f, 0);
					b.Pop();
				}
				b.SolidBetween(-0.18f, 0f, -0.18f, 0.18f, 3.2f, 0.18f);
			});
			list.Add(SacredPart.PavilionScreen, Facing.Any, "Temple Screen", b =>
			{
				// 2 m between two posts: a lattice of dark timber with paper behind.
				b.Use(Swatch.Paper);
				b.Box(-0.95f, 0.70f, -0.012f, 0.95f, 2.60f, 0.012f, 0f, 1);
				b.Use(Surface.Timber);
				b.Box(-1.0f, 0f, -0.05f, 1.0f, 0.70f, 0.05f, 0.012f, 0, Faces.Bottom);
				b.Box(-1.0f, 2.58f, -0.07f, 1.0f, 2.74f, 0.07f, 0.012f, 0);
				for (int k = -1; k <= 1; k++) b.Box(k * 0.92f - 0.045f, 0.70f, -0.045f, k * 0.92f + 0.045f, 2.58f, 0.045f, 0.008f, 1, Faces.Ends);
				if (b.Middling)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						for (int i = 1; i < 4; i++) b.Box(k * 0.46f - 0.46f + i * 0.23f - 0.01f, 0.70f, -0.03f, k * 0.46f - 0.46f + i * 0.23f + 0.01f, 2.58f, 0.03f, 0f, 1, Faces.Ends);
						for (int i = 1; i < 7; i++) b.Box(k * 0.46f - 0.42f, 0.70f + i * 0.269f - 0.01f, -0.028f, k * 0.46f + 0.42f, 0.70f + i * 0.269f + 0.01f, 0.028f, 0f, 0, Faces.Right | Faces.Left);
					}
				}
				b.SolidBetween(-1.0f, 0f, -0.06f, 1.0f, 2.74f, 0.06f);
			});
			list.Add(SacredPart.StupaDome, Facing.Any, "Stupa Dome", b =>
			{
				// A bell-shaped dome of 3 m radius on three rings, 4.2 m high; a niche with a gold star in each face.
				b.Use(Surface.Plaster);
				b.Lathe(Vector3.zero, new[] { new Vector2(3.35f, 0f), new Vector2(3.35f, 0.32f), new Vector2(3.18f, 0.36f), new Vector2(3.18f, 0.64f), new Vector2(3.02f, 0.68f), new Vector2(3.02f, 0.92f), new Vector2(2.80f, 0.98f), new Vector2(2.90f, 1.35f), new Vector2(2.90f, 2.05f), new Vector2(2.72f, 2.75f), new Vector2(2.28f, 3.40f), new Vector2(1.62f, 3.88f), new Vector2(1.05f, 4.10f), new Vector2(0f, 4.18f) }, b.Fine ? 40 : 20, 0f, 360f, 30f);
				b.Use(Surface.Gilded);
				b.Lathe(Vector3.zero, new[] { new Vector2(2.86f, 1.28f), new Vector2(2.93f, 1.32f), new Vector2(2.93f, 1.44f), new Vector2(2.84f, 1.48f) }, b.Fine ? 40 : 20);
				for (int side = 0; side < 4 && b.Middling; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					b.Use(Surface.Carved);
					for (int k = -1; k <= 1; k += 2) b.Box(k * 0.52f - 0.10f, 0.92f, 2.55f, k * 0.52f + 0.10f, 2.02f, 3.05f, 0.02f, 1, Faces.Bottom);
					b.Extrude(new[] { new Vector2(-0.80f, 2.02f), new Vector2(0.80f, 2.02f), new Vector2(0.46f, 2.32f), new Vector2(0f, 2.62f), new Vector2(-0.46f, 2.32f) }, 2.20f, 3.10f, 0.03f, 0);
					b.Use(Swatch.BookBlue);
					b.Quad(V(-0.44f, 0.92f, 2.90f), V(0.44f, 0.92f, 2.90f), V(0.44f, 2.04f, 2.90f), V(-0.44f, 2.04f, 2.90f));
					b.Use(Surface.Gilded);
					b.Push(V(0f, 1.52f, 2.90f));
					b.Extrude(MonumentsParts.Star(8, 0.34f, 0.15f), 0f, 0.05f, 0.015f, -1, false);
					b.Pop();
					Sign(b, V(0f, 2.28f, 3.10f), side, 0.13f, 0.03f);
					b.Pop();
				}
				b.SolidBetween(-3.0f, 0f, -1.5f, 3.0f, 2f, 1.5f);
				b.SolidBetween(-1.5f, 0f, -3.0f, 1.5f, 2f, 3.0f);
				b.SolidBetween(-2.3f, 0f, -2.3f, 2.3f, 2f, 2.3f);
				b.SolidBetween(-1.9f, 2f, -1.9f, 1.9f, 3.9f, 1.9f);
			});
			list.Add(SacredPart.StupaSpire, Facing.Any, "Stupa Spire", b =>
			{
				// A square box, thirteen rings growing smaller, a parasol, a moon under a sun. 4 m.
				b.Use(Surface.Plaster);
				b.Box(-0.66f, 0f, -0.66f, 0.66f, 0.72f, 0.66f, 0.03f, 0, Faces.Bottom);
				b.Use(Surface.Gilded);
				b.Box(-0.82f, 0.70f, -0.82f, 0.82f, 0.86f, 0.82f, 0.03f, 0);
				for (int side = 0; side < 4 && b.Middling; side++)
				{
					b.Push(Vector3.zero, V(0f, side * 90f, 0f));
					Sign(b, V(0f, 0.36f, 0.66f), 4, 0.24f, 0.03f);
					b.Pop();
				}
				int rings = b.Fine ? 13 : b.Middling ? 8 : 1;
				var profile = new List<Vector2>();
				for (int i = 0; i < rings; i++)
				{
					float y0 = 0.86f + 1.95f * i / rings, y1 = 0.86f + 1.95f * (i + 1) / rings, r0 = 0.62f - 0.44f * i / rings, r1 = 0.62f - 0.44f * (i + 1) / rings;
					profile.Add(new Vector2(r0 * 0.84f, y0));
					profile.Add(new Vector2(r0, y0 + (y1 - y0) * 0.35f));
					profile.Add(new Vector2(r0, y0 + (y1 - y0) * 0.75f));
					profile.Add(new Vector2(r1 * 0.84f, y1));
				}
				b.Lathe(Vector3.zero, profile.ToArray(), 16, 0f, 360f, 35f);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.46f, 2.80f), new Vector2(0.48f, 2.88f), new Vector2(0.30f, 3.02f), new Vector2(0.05f, 3.10f), new Vector2(0.05f, 3.30f), new Vector2(0f, 3.32f) }, 16, 0f, 360f, 35f);
				b.Push(V(0f, 3.52f, 0f), V(0f, 0f, 90f));
				b.Push(V(-0.02f, 0f, -0.03f));
				b.Tube(new[] { V(0.18f, -0.26f, 0.03f), V(-0.02f, -0.19f, 0.03f), V(-0.12f, 0f, 0.03f), V(-0.02f, 0.19f, 0.03f), V(0.18f, 0.26f, 0.03f) }, 0.05f, 6, new[] { 0.2f, 0.9f, 1.2f, 0.9f, 0.2f });
				b.Pop();
				b.Pop();
				b.Ball(V(0f, 3.70f, 0f), V(0.17f, 0.17f, 0.10f), 12);
				b.Tube(new[] { V(0f, 3.84f, 0f), V(0f, 4.10f, 0f) }, 0.04f, 6, new[] { 1f, 0.1f });
				b.SolidBetween(-0.8f, 0f, -0.8f, 0.8f, 0.86f, 0.8f);
				b.SolidBetween(-0.4f, 0.86f, -0.4f, 0.4f, 3f, 0.4f);
			});
			list.Add(SacredPart.TalanTrunk, Facing.Any, "Great Tree Trunk", b =>
			{
				// A tree older than the realm: 14 m to its crown, 1.05 m in radius where the platform sits at 5.3 m.
				b.Use(Surface.Log);
				int sides = b.Fine ? 26 : b.Middling ? 14 : 7;
				var heights = b.Fine ? new[] { -0.4f, 0f, 0.5f, 1.1f, 1.9f, 3f, 4.5f, 6f, 8f, 10f, 12f, 14f } : new[] { -0.4f, 0.4f, 1.5f, 4f, 8f, 14f };
				int first = b.Model.Parts.TryGetValue(Surface.Log, out MeshPart bark) ? bark.Uvs.Count : 0;
				var rings = new List<Vector3[]>();
				foreach (float y in heights)
				{
					float flare = (float)Math.Exp(-Math.Max(0f, y) * 1.15f), r = 1.18f - 0.026f * y;
					var ring = new Vector3[sides];
					for (int i = 0; i < sides; i++)
					{
						float a = i * 360f / sides + y * 3f;
						StructureMath.SinCos(a, out float s, out float c);
						float rib = 0.06f * (float)Math.Sin(a * 0.12217f) + 0.05f * (float)Math.Sin(a * 0.1920f + y);
						float root = flare * (0.32f + 0.32f * (float)Math.Cos(a * 0.10472f));
						float o = r + rib + root + 0.05f * Noise(V(s * 3f, y * 0.7f, c * 3f), 7);
						ring[i] = V(s * o, y, c * o);
					}
					rings.Add(ring);
				}
				b.Loft(rings, false, false, 60f);
				// The bark runs up the trunk, not round it.
				bark = b.Model.Parts[Surface.Log];
				for (int i = first; i < bark.Uvs.Count; i++) bark.Uvs[i] = new Vector2(bark.Uvs[i].y, bark.Uvs[i].x);
				b.SolidBetween(-1.02f, 0f, -1.02f, 1.02f, 13f, 1.02f);
				b.SolidBetween(-1.34f, 0f, -0.5f, 1.34f, 0.8f, 0.5f);
				b.SolidBetween(-0.5f, 0f, -1.34f, 0.5f, 0.8f, 1.34f);
			});
			list.Add(SacredPart.TalanCrown, Facing.Any, "Great Tree Crown", b =>
			{
				// Boughs and leaves, the pivot where the trunk ends.
				b.Use(Surface.Log);
				b.Tube(new[] { V(0f, -0.6f, 0f), V(0.2f, 1.2f, 0.1f), V(-0.1f, 2.8f, 0.2f) }, 0.82f, b.Fine ? 14 : 7, new[] { 1f, 0.8f, 0.3f });
				var masses = new List<Vector3>();
				for (int i = 0; i < 7; i++)
				{
					float a = i * 51.4f + 12f, y = -1.6f + 0.35f * (i % 4);
					StructureMath.SinCos(a, out float s, out float c);
					float reach = 3.4f + 0.5f * (i % 3);
					Vector3 end = V(s * reach, y + 2.7f, c * reach);
					b.Tube(new[] { V(s * 0.4f, y, c * 0.4f), V(s * reach * 0.55f, y + 0.9f, c * reach * 0.55f), end }, 0.34f, b.Fine ? 8 : 5, new[] { 1f, 0.7f, 0.25f });
					masses.Add(end + V(0f, 0.4f, 0f));
				}
				masses.Add(V(0f, 3.6f, 0f));
				masses.Add(V(1.4f, 2.8f, -1.2f));
				masses.Add(V(-1.6f, 2.9f, 1.0f));
				b.Use(Surface.Leaves);
				StructureRandom random = b.Random;
				foreach (Vector3 at in masses)
				{
					float r = random.Between(1.7f, 2.3f);
					b.Boulder(at, V(r, r * 0.68f, r), 0.55f, b.Fine ? 8 : b.Middling ? 5 : 3);
					if (!b.Fine) continue;
					// Sprays that break the outline of the mass.
					for (int i = 0; i < 26; i++)
					{
						Vector3 d = StructureMath.Unit(V(random.Between(-1f, 1f), random.Between(-0.7f, 1f), random.Between(-1f, 1f)));
						Vector3 p = at + V(d.x * r, d.y * r * 0.68f, d.z * r) * 0.92f, side = StructureMath.Unit(Vector3.Cross(d, V(0.3f, 1f, 0.1f))) * 0.24f, tip = p + d * 0.55f + V(0f, -0.10f, 0f);
						b.Plank(new[] { p - side * 0.4f, p + d * 0.28f - side, tip - side * 0.2f }, new[] { p + side * 0.4f, p + d * 0.28f + side, tip + side * 0.2f }, 0.012f);
					}
				}
			});
			list.Add(SacredPart.CliffTimbers, Facing.Any, "Cliff Struts", b =>
			{
				// Beams out of a cliff that carry a hanging floor: the wall at z = 0, the floor above y = 0 reaching to z = 4.
				b.Use(Surface.Timber);
				b.Beam(V(0f, -0.14f, -0.6f), V(0f, -0.14f, 4.1f), 0.24f, 0.28f, V(0f, 1f, 0f), 0.02f);
				b.Beam(V(0f, -3.6f, -0.2f), V(0f, -0.28f, 3.3f), 0.20f, 0.22f, V(0f, 1f, 0f), 0.02f);
				b.Beam(V(0f, -2.0f, -0.2f), V(0f, -0.28f, 1.6f), 0.16f, 0.18f, V(0f, 1f, 0f), 0.02f);
				b.Beam(V(0f, -1.75f, -0.4f), V(0f, -1.75f, 1.72f), 0.16f, 0.16f, V(0f, 1f, 0f), 0.02f);
				b.SolidBetween(-0.12f, -0.28f, 0f, 0.12f, 0f, 4.1f);
			}).Joining();
			list.Add(SacredPart.DragonFinial, Facing.Any, "Dragon Head Finial", b =>
			{
				// The curled dragon at the end of a ridge, looking to +z.
				b.Use(Surface.Timber);
				b.Tube(b.Fine ? Smooth(new[] { V(0f, -0.1f, -0.4f), V(0f, 0.05f, 0.1f), V(0f, 0.45f, 0.5f), V(0f, 1.0f, 0.62f), V(0f, 1.38f, 0.90f), V(0f, 1.30f, 1.22f) }, 3) : new List<Vector3> { V(0f, -0.1f, -0.4f), V(0f, 0.45f, 0.5f), V(0f, 1.38f, 0.90f), V(0f, 1.30f, 1.22f) }, 0.11f, 7);
				b.Extrude(new[] { new Vector2(-0.10f, 0f), new Vector2(0.10f, 0f), new Vector2(0f, 0.22f) }, -0.02f, 0.02f, 0f);
				b.Beam(V(0f, 1.36f, 1.05f), V(0f, 1.22f, 1.52f), 0.13f, 0.11f, V(0f, 1f, 0f), 0.02f);
				b.Beam(V(0f, 1.20f, 1.12f), V(0f, 0.99f, 1.42f), 0.10f, 0.06f, V(0f, 1f, 0f), 0.015f);
				b.Use(Swatch.Red);
				b.Tube(new[] { V(0f, 1.18f, 1.2f), V(0f, 1.12f, 1.58f), V(0f, 1.22f, 1.72f) }, 0.022f, 5, new[] { 1f, 1f, 0.3f });
				b.Use(Surface.Timber);
				for (int i = 0; i < 4 && b.Middling; i++) b.Tube(new[] { V(0f, 0.55f + 0.24f * i, 0.46f + 0.07f * i), V(0f, 0.70f + 0.24f * i, 0.24f + 0.07f * i) }, 0.05f, 5, new[] { 1f, 0.1f });
			});
		}
	}
}
