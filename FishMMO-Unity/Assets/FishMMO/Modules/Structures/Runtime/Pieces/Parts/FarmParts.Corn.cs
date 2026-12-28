using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Hay, sheaves and what grain is kept in.</summary>
	internal static partial class FarmParts
	{
		private static void Corn(List<BuiltinPiece> list)
		{
			list.Add(FarmPart.Staddle, Facing.Any, "Staddle Stone", b => StaddleStone(b, Vector3.zero, 0.7f));
			list.Add(FarmPart.RickRound, Facing.Any, "Hay Rick Round", b =>
			{
				// Off the wet ground on staddles and a ring of poles.
				for (int i = 0; i < 6; i++) StaddleStone(b, On(i * 60f, 1.25f), 0.5f);
				StaddleStone(b, Vector3.zero, 0.5f);
				b.Use(Surface.Timber);
				for (int i = 0; i < (b.Middling ? 6 : 0); i++) b.Beam(On(i * 60f, 1.25f, 0.55f), On(i * 60f + 60f, 1.25f, 0.55f), 0.12f, 0.12f, Up, 0.015f);
				b.Lathe(V(0f, 0.6f, 0f), new[] { new Vector2(0f, 0f), new Vector2(1.58f, 0f), new Vector2(1.58f, 0.07f), new Vector2(1.3f, 0.08f) }, 14);
				b.Use(Surface.Hay);
				b.Turned(V(0f, 0.64f, 0f), new[] { new Vector2(1.5f, 0f), new Vector2(1.62f, 0.5f), new Vector2(1.78f, 1.1f), new Vector2(1.92f, 1.75f), new Vector2(1.7f, 1.95f) }, 20, 0.045f);
				b.Use(Surface.Thatch);
				var cap = b.Fine
					? new[] { new Vector2(1.80f, 0.05f), new Vector2(2.05f, -0.1f), new Vector2(2.08f, 0.02f), new Vector2(1.62f, 0.62f), new Vector2(1.66f, 0.68f), new Vector2(1.08f, 1.32f), new Vector2(1.11f, 1.38f), new Vector2(0.5f, 2.0f), new Vector2(0.22f, 2.3f), new Vector2(0.1f, 2.42f), new Vector2(0f, 2.44f) }
					: new[] { new Vector2(2.05f, -0.1f), new Vector2(2.08f, 0.02f), new Vector2(1.1f, 1.35f), new Vector2(0f, 2.44f) };
				b.Turned(V(0f, 2.4f, 0f), cap, 20, 0.02f);
				Weighted(b, V(0f, 4.72f, 0f), i => On(i * 45f + 10f, 2.1f, 2.36f), 8, 0.14f);
				if (b.Fine)
				{
					b.Use(Swatch.Straw);
					for (int i = 0; i < 16; i++)
					{
						Vector3 at = On(b.Random.Between(0f, 360f), 1.68f, b.Random.Between(0.9f, 2.2f)), way = at * 0.1f + V(b.Random.Between(-0.1f, 0.1f), -0.12f, b.Random.Between(-0.1f, 0.1f));
						b.Round(at, at + way, 0.008f, 0.003f, 3, false, false);
					}
				}
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 1.6f, 0f), V(3.3f, 3.2f, 1.4f), 0f, k * 45f);
			});
			list.Add(FarmPart.RickLong, Facing.Any, "Hay Rick Long", b =>
			{
				// A bed of brushwood, a body that widens upward to drip clear of its foot, a hipped thatch.
				b.Use(Surface.Timber);
				for (int i = 0; i < (b.Middling ? 9 : 0); i++) b.Round(V(-2.4f + 0.6f * i, 0.07f, -1.35f), V(-2.4f + 0.6f * i + b.Random.Between(-0.12f, 0.12f), 0.09f, 1.35f), 0.07f, 0.05f, 6);
				int steps = b.Fine ? 14 : b.Middling ? 7 : 3;
				var rings = new List<Vector3[]>();
				int seed = b.Random.Range(9999);
				for (int k = 0; k <= steps; k++)
				{
					float t = -1f + 2f * k / steps, end = 1f - 0.05f * (float)Math.Pow(Math.Abs(t), 8);
					var ring = new[] { V(0f, 0.1f, -1.15f), V(0f, 0.8f, -1.3f), V(0f, 1.5f, -1.42f), V(0f, 2.05f, -1.52f), V(0f, 2.2f, 0f), V(0f, 2.05f, 1.52f), V(0f, 1.5f, 1.42f), V(0f, 0.8f, 1.3f), V(0f, 0.1f, 1.15f), V(0f, 0.08f, 0f) };
					for (int i = 0; i < ring.Length; i++)
					{
						Vector3 p = ring[i];
						float reach = 2.35f + 0.16f * p.y, off = Noise(V(t * 4f + 3f, p.y * 1.4f, p.z + 5f), seed) * 0.16f - 0.08f;
						ring[i] = V(t * reach, p.y, p.z * end + Math.Sign(p.z) * off);
					}
					rings.Add(ring);
				}
				b.Use(Surface.Hay);
				b.Loft(rings, true, true, 55f);
				rings.Clear();
				steps = b.Fine ? 10 : 5;
				for (int k = 0; k <= steps; k++)
				{
					// The ends are hipped: the ridge is shorter than the eaves, so every ring leans.
					float t = -1f + 2f * k / steps;
					Vector3 At(float x, float y, float z) => V(t * x, y, z);
					rings.Add(new[] { At(2.86f, 1.98f, -1.72f), At(2.9f, 2.1f, -1.78f), At(2.35f, 2.75f, -1.18f), At(1.8f, 3.4f, -0.5f), At(1.55f, 3.66f, 0f), At(1.8f, 3.4f, 0.5f), At(2.35f, 2.75f, 1.18f), At(2.9f, 2.1f, 1.78f), At(2.86f, 1.98f, 1.72f), At(2.4f, 2.1f, 0f) });
				}
				b.Use(Surface.Thatch);
				b.Loft(rings, true, true, 60f);
				b.Round(V(-1.65f, 3.68f, 0f), V(1.65f, 3.68f, 0f), 0.13f, 0.13f, 8);
				if (b.Middling)
				{
					for (int i = 0; i < 5; i++)
					{
						float x = -1.5f + 0.75f * i;
						Vector3 a = V(x * 1.7f, 2.12f, -1.84f), c = V(x * 1.7f, 2.12f, 1.84f), top = V(x, 3.82f, 0f);
						b.Use(Swatch.Rope);
						b.Round(a, top, 0.018f, 0.018f, 5, false, false);
						b.Round(top, c, 0.018f, 0.018f, 5, false, false);
						foreach (Vector3 low in new[] { a, c })
						{
							b.Round(low, low + V(0f, -0.35f, 0f), 0.012f, 0.012f, 4, false, false);
							b.Stone(low + V(0f, -0.56f, 0f), 0.13f, Surface.StoneTrim, 2);
						}
					}
				}
				b.SolidBetween(-2.6f, 0f, -1.45f, 2.6f, 2.6f, 1.45f);
			});

			for (int i = 0; i < 4; i++)
			{
				int look = i;
				list.Add(FarmPart.Bales, Facing.Any, $"Hay Bales {i + 1}", b =>
				{
					void Bale(float x, float y, float z, float turn, bool end = false)
					{
						b.Push(V(x, y, z), V(b.Random.Between(-1.5f, 1.5f), turn, b.Random.Between(-1.5f, 1.5f)));
						b.Use(Surface.Hay);
						b.Worn(-0.52f, 0f, -0.25f, 0.52f, 0.44f, 0.25f, 0.04f, 0.05f, 0);
						if (b.Middling)
						{
							b.Use(Swatch.Rope);
							for (int k = -1; k <= 1; k += 2) b.Box(k * 0.24f - 0.012f, -0.002f, -0.253f, k * 0.24f + 0.012f, 0.443f, 0.253f, 0.004f);
						}
						if (b.Fine)
						{
							b.Use(Swatch.Straw);
							for (int w = 0; w < 5; w++)
							{
								Vector3 at = V(b.Random.Between(-0.5f, 0.5f), b.Random.Between(0.05f, 0.44f), w % 2 == 0 ? 0.245f : -0.245f);
								b.Round(at, at + V(b.Random.Between(-0.12f, 0.12f), b.Random.Between(-0.06f, 0.1f), w % 2 == 0 ? 0.09f : -0.09f), 0.006f, 0.003f, 3, false, false);
							}
						}
						b.Pop();
					}
					if (look == 3)
					{
						// Rolls: two on the ground and one across them.
						foreach (Vector3 at in new[] { V(-0.62f, 0.6f, 0f), V(0.62f, 0.6f, 0.05f), V(0f, 1.62f, 0f) })
						{
							b.Use(Surface.Hay);
							b.Push(at, V(90f, 0f, 0f));
							b.Turned(Vector3.zero, new[] { new Vector2(0f, -0.52f), new Vector2(0.3f, -0.55f), new Vector2(0.56f, -0.53f), new Vector2(0.6f, -0.48f), new Vector2(0.6f, 0.48f), new Vector2(0.56f, 0.53f), new Vector2(0.3f, 0.55f), new Vector2(0f, 0.52f) }, 18, 0.02f, 0f, 360f, 35f);
							b.Use(Swatch.Rope);
							if (b.Middling) foreach (float y in new[] { -0.26f, 0.26f }) b.Round(V(0f, y - 0.012f, 0f), V(0f, y + 0.012f, 0f), 0.614f, 0.614f, 16, false, false);
							b.Pop();
						}
						b.SolidBetween(-1.2f, 0f, -0.55f, 1.2f, 1.2f, 0.55f);
						return;
					}
					int[] rows = look == 0 ? new[] { 3, 2, 1 } : look == 1 ? new[] { 2, 1 } : new[] { 3, 3, 2 };
					for (int r = 0; r < rows.Length; r++)
					{
						for (int k = 0; k < rows[r]; k++) Bale((k - (rows[r] - 1) * 0.5f) * 1.07f + b.Random.Between(-0.04f, 0.04f), r * 0.445f, 0.27f, b.Random.Between(-3f, 3f));
						for (int k = 0; k < rows[r] && (look == 2 || r == 0); k++) Bale((k - (rows[r] - 1) * 0.5f) * 1.07f, r * 0.445f, -0.27f, b.Random.Between(-3f, 3f));
					}
					if (look == 1) Bale(0.95f, 0f, 0.95f, 63f);
					float half = rows[0] * 0.54f;
					b.SolidBetween(-half, 0f, look == 2 || rows.Length > 0 ? -0.53f : 0f, half, look == 2 ? 1.33f : 0.89f, 0.53f);
				});
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(FarmPart.Stook, Facing.Any, $"Stook {i + 1}", b =>
				{
					int pairs = 3 + look;
					for (int k = 0; k < pairs; k++)
					{
						float x = (k - (pairs - 1) * 0.5f) * 0.32f;
						for (int s = -1; s <= 1; s += 2) b.Sheaf(V(x + b.Random.Between(-0.04f, 0.04f), 0f, s * 0.36f), V(b.Random.Between(-0.05f, 0.05f), 0f, s * -0.28f), b.Random.Between(1f, 1.15f), 0.14f);
					}
					// One spread over the top like a hat, against the rain.
					if (look == 1) b.Turned(V(0f, 0.92f, 0f), new[] { new Vector2(0.5f, 0f), new Vector2(0.36f, 0.16f), new Vector2(0.12f, 0.3f), new Vector2(0.06f, 0.42f), new Vector2(0.14f, 0.56f), new Vector2(0f, 0.55f) }, 12, 0.12f);
					b.SolidBetween(-pairs * 0.17f, 0f, -0.34f, pairs * 0.17f, 0.95f, 0.34f);
				});
			}
			list.Add(FarmPart.FallenSheaf, Facing.Any, "Fallen Sheaf", b =>
			{
				b.Push(V(-0.5f, 0.13f, 0f), V(0f, 12f, -88f));
				b.Sheaf(Vector3.zero, Vector3.zero, 1.05f, 0.14f);
				b.Pop();
				b.Push(V(0.1f, 0.03f, 0.42f), V(90f, 30f, 0f));
				b.Hand(Tool.Sickle, Vector3.zero, 0f, 0f);
				b.Pop();
			});
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				list.Add(FarmPart.HayMow, Facing.Any, $"Hay Mow {i + 1}", b =>
				{
					b.Use(Surface.Hay);
					int nx = b.Fine ? 10 : 4, nz = b.Fine ? 8 : 3, seed = b.Random.Range(9999);
					var net = new Vector3[nx + 1, nz + 1];
					for (int x = 0; x <= nx; x++)
					{
						for (int z = 0; z <= nz; z++)
						{
							float u = x / (float)nx, v = z / (float)nz, fall = (float)Math.Cos(v * Math.PI * 0.5);
							float side = Math.Min(1f, 7f * Math.Min(u, 1f - u) + 0.55f);
							float y = 1.35f * (float)Math.Pow(fall, 0.6) * side * (0.8f + 0.4f * Noise(V(u * 3f + look * 7f, 0.5f, v * 3f), seed));
							net[x, nz - z] = V(-1f + 2f * u, y - 0.02f, 0.02f + v * (1.5f + 0.25f * Noise(V(u * 4f, 3.5f, look), seed)));
						}
					}
					b.Net(net, 60f);
					b.HayHeap(V(look == 0 ? -0.4f : 0.35f, 0.55f, 1.0f), V(0.4f, 0.22f, 0.3f), 4, 14);
					if (look == 1) b.Hand(Tool.Pitchfork, V(-0.5f, 0.1f, 1.7f), 10f, 24f);
					b.SolidBetween(-1f, 0f, 0f, 1f, 1.1f, 0.9f);
					b.SolidBetween(-1f, 0f, 0.9f, 1f, 0.6f, 1.5f);
				});
			}

			for (int i = 0; i < 2; i++)
			{
				bool ribbed = i == 1;
				list.Add(FarmPart.ClayBin, Facing.Any, ribbed ? "Clay Bin Ribbed" : "Clay Bin", b =>
				{
					// Built up by hand in rings; the ribs are steps for whoever pours in the grain at the top.
					b.Use(Surface.Stone);
					b.Lathe(Vector3.zero, new[] { new Vector2(1.45f, -0.2f), new Vector2(1.42f, 0.32f), new Vector2(1.25f, 0.34f) }, 14);
					b.Use(Surface.Adobe);
					var side = new List<Vector2>();
					int rows = b.Fine ? 14 : 6;
					for (int r = 0; r <= rows; r++)
					{
						double t = r / (double)rows;
						side.Add(new Vector2((float)(1.32 * Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(t, 2.3)), 0.62)) + (t > 0.97 ? 0f : 0.02f), 0.3f + 2.95f * (float)t));
					}
					b.Turned(Vector3.zero, side.ToArray(), 20, 0.025f);
					b.Lathe(V(0f, 3.1f, 0f), new[] { new Vector2(0.36f, 0f), new Vector2(0.36f, 0.14f), new Vector2(0.27f, 0.2f), new Vector2(0f, 0.21f) }, 12);
					if (ribbed && b.Middling)
					{
						for (int r = 0; r < 5; r++)
						{
							double t = 0.16 + r * 0.155;
							float radius = (float)(1.32 * Math.Pow(1.0 - Math.Pow(t, 2.3), 0.62));
							for (int k = 0; k < 10; k++)
							{
								Vector3 at = On(k * 36f + r % 2 * 18f, radius, 0.3f + 2.95f * (float)t);
								b.Round(at, at * 1f + On(k * 36f + r % 2 * 18f, 0.13f), 0.06f, 0.04f, 6, false);
							}
						}
					}
					else if (b.Middling)
					{
						b.Use(Swatch.Rope);
						foreach (float t in new[] { 0.2f, 0.42f, 0.62f })
						{
							float radius = (float)(1.32 * Math.Pow(1.0 - Math.Pow(t, 2.3), 0.62)) + 0.055f, y = 0.3f + 2.95f * t;
							b.Lathe(V(0f, y, 0f), new[] { new Vector2(radius - 0.05f, -0.045f), new Vector2(radius, -0.02f), new Vector2(radius - 0.01f, 0.03f), new Vector2(radius - 0.06f, 0.045f) }, 20);
						}
					}
					// The hatch at the foot, a wooden slide in a clay frame.
					b.Use(Surface.Adobe);
					b.Wood(-0.32f, 0.36f, 1.10f, 0.32f, 1.0f, 1.42f, 1, Surface.Adobe, 0.05f);
					b.Wood(-0.21f, 0.44f, 1.36f, 0.21f, 0.92f, 1.45f, 1);
					b.Use(Swatch.Iron);
					b.Round(V(0f, 0.7f, 1.45f), V(0f, 0.7f, 1.50f), 0.03f, 0.04f, 7);
					b.Solid(V(0f, 1.3f, 0f), V(2.4f, 2.6f, 1.1f));
					b.Solid(V(0f, 1.3f, 0f), V(2.4f, 2.6f, 1.1f), 0f, 45f);
					b.Solid(V(0f, 1.3f, 0f), V(2.4f, 2.6f, 1.1f), 0f, 90f);
					b.Solid(V(0f, 1.3f, 0f), V(2.4f, 2.6f, 1.1f), 0f, 135f);
				});
			}
			list.Add(FarmPart.StaveSilo, Facing.Any, "Stave Silo", b =>
			{
				b.Use(Surface.Stone);
				b.Lathe(Vector3.zero, new[] { new Vector2(1.72f, -0.3f), new Vector2(1.68f, 0.38f), new Vector2(1.4f, 0.4f) }, 18);
				int staves = b.Fine ? 28 : 14;
				b.Use(Surface.Board);
				if (b.Fine)
				{
					for (int k = 0; k < staves; k++)
					{
						b.Push(Vector3.zero, V(0f, k * 360f / staves, 0f));
						float w = (float)(Math.PI * 1.5 / staves) * 0.985f, off = b.Random.Between(-0.008f, 0.008f);
						b.Box(-w, 0.38f, 1.44f + off, w, 4.6f + off * 3f, 1.51f + off, 0.012f, 1, Faces.Back, true);
						b.Pop();
					}
				}
				b.Lathe(Vector3.zero, new[] { new Vector2(1.46f, 0.38f), new Vector2(1.46f, 4.6f), new Vector2(1.36f, 4.6f), new Vector2(1.36f, 0.4f) }, staves);
				b.Use(Swatch.Iron);
				for (int k = 0; k < (b.Middling ? 7 : 0); k++) b.Round(V(0f, 0.7f + k * 0.6f, 0f), V(0f, 0.75f + k * 0.6f, 0f), 1.535f, 1.535f, b.Sides(28), false, false);
				// A door over the other up the front, rungs beside them.
				for (int k = 0; k < 3; k++)
				{
					b.Wood(-0.27f, 0.75f + k * 1.2f, 1.44f, 0.27f, 1.4f + k * 1.2f, 1.56f, 1);
					b.Use(Swatch.Iron);
					if (b.Fine) b.Box(-0.3f, 1.04f + k * 1.2f, 1.555f, 0.3f, 1.09f + k * 1.2f, 1.575f, 0.004f);
				}
				if (b.Middling)
				{
					b.Push(Vector3.zero, V(0f, 16f, 0f));
					for (int k = -1; k <= 1; k += 2) b.Wood(k * 0.19f - 0.025f, 0.05f, 1.56f, k * 0.19f + 0.025f, 4.7f, 1.62f, 1);
					for (int k = 0; k < 14; k++) b.Round(V(-0.19f, 0.4f + k * 0.31f, 1.59f), V(0.19f, 0.4f + k * 0.31f, 1.59f), 0.017f, 0.017f, 5, false, false);
					b.Pop();
				}
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 2.3f, 0f), V(3f, 4.6f, 1.25f), 0f, k * 45f);
			}).Breaks = true;
			Covered(list, FarmPart.CornCrib, "Corn Crib", (b, cover) =>
			{
				for (int x = 0; x < 3; x++)
				{
					float at = -1.4f + 1.4f * x;
					for (int k = -1; k <= 1; k += 2)
					{
						b.Use(Surface.StoneTrim);
						b.Worn(at - 0.16f, -0.1f, k * 0.45f - 0.16f, at + 0.16f, 0.32f, k * 0.45f + 0.16f, 0.03f, 0.03f);
						b.Use(Surface.Timber);
						b.Beam(V(at, 0.42f, k * 0.45f), V(at, 2.35f, k * 0.8f), 0.09f, 0.09f, V(1f, 0f, 0f), 0.012f);
					}
					b.Wood(at - 0.05f, 0.32f, -0.72f, at + 0.05f, 0.45f, 0.72f, 2, Surface.Timber);
				}
				b.Boards(-1.5f, -0.5f, 1.5f, 0.5f, 0.45f, 0.49f, 0.2f);
				// The cobs show between the slats.
				b.Use(Swatch.FlowerYellow);
				b.Hexa(new[] { V(-1.36f, 0.5f, -0.42f), V(1.36f, 0.5f, -0.42f), V(-1.36f, 1.95f, -0.68f), V(1.36f, 1.95f, -0.68f), V(-1.36f, 0.5f, 0.42f), V(1.36f, 0.5f, 0.42f), V(-1.36f, 1.95f, 0.68f), V(1.36f, 1.95f, 0.68f) }, 0.05f);
				if (b.Fine)
				{
					for (int i = 0; i < 46; i++)
					{
						float y = b.Random.Between(0.6f, 1.95f), s = i % 2 == 0 ? 1f : -1f, x = b.Random.Between(-1.3f, 1.3f), z = s * (0.42f + 0.18f * (y - 0.5f));
						b.Use(i % 3 == 0 ? Swatch.Gold : Swatch.FlowerYellow);
						b.Round(V(x, y, z), V(x + b.Random.Between(-0.05f, 0.05f), y + b.Random.Between(-0.04f, 0.04f), z + s * 0.075f), 0.035f, 0.02f, 5, false, true);
					}
				}
				int slats = b.Fine ? 9 : b.Middling ? 5 : 2;
				for (int i = 0; i < slats; i++)
				{
					float y = 0.6f + 1.62f * i / (slats - 1f);
					for (int k = -1; k <= 1; k += 2)
					{
						float z = k * (0.50f + 0.181f * (y - 0.42f));
						b.Wood(-1.5f, y - 0.045f, z - 0.012f, 1.5f, y + 0.045f, z + 0.012f, 0, Surface.Board, 0.006f);
						b.Wood(k * 1.47f - 0.012f, y - 0.045f, -Math.Abs(z), k * 1.47f + 0.012f, y + 0.045f, Math.Abs(z), 2, Surface.Board, 0.006f);
					}
				}
				b.Gabled(-1.72f, 1.72f, 1.05f, 2.3f, 0.75f, cover);
				b.Use(Surface.Board);
				b.Push(Vector3.zero, V(0f, 90f, 0f));
				foreach (float z in new[] { -1.5f, 1.47f }) b.Extrude(new[] { new Vector2(-0.82f, 2.32f), new Vector2(0f, 3.0f), new Vector2(0.82f, 2.32f) }, z, z + 0.03f, 0f, 0);
				b.Pop();
				b.SolidBetween(-1.55f, 0f, -0.75f, 1.55f, 2.4f, 0.75f);
			});
			list.Add(FarmPart.SheafRack, Facing.Any, "Sheaf Rack", b =>
			{
				for (int x = -1; x <= 1; x += 2)
				{
					b.Pole(V(x * 1.4f, -0.3f, 0f), V(x * 1.4f, 2.5f, 0f), 0.06f, 0.045f);
					for (int k = -1; k <= 1; k += 2) b.Pole(V(x * 1.4f, 0f, k * 0.6f), V(x * 1.4f, 1.6f, 0f), 0.035f, 0.03f);
				}
				for (int row = 0; row < 3; row++)
				{
					float y = 0.95f + row * 0.7f;
					b.Pole(V(-1.65f, y, 0.05f), V(1.65f, y, 0.05f), 0.04f, 0.035f, 0.3f);
					// Bundles parted over the pole, half in front and half behind.
					int bundles = b.Fine ? 9 : b.Middling ? 6 : 1;
					for (int i = 0; i < bundles; i++)
					{
						float x = bundles == 1 ? 0f : -1.24f + 2.48f * i / (bundles - 1f), wide = bundles == 1 ? 1.35f : 0.16f, drop = b.Random.Between(0.5f, 0.6f);
						b.Use(Surface.Reed);
						for (int k = -1; k <= 1; k += 2)
						{
							b.Hexa(new[] { V(x - wide, y - drop, 0.05f + k * 0.12f), V(x + wide, y - drop, 0.05f + k * 0.12f), V(x - wide * 0.7f, y + 0.09f, 0.05f + k * 0.01f), V(x + wide * 0.7f, y + 0.09f, 0.05f + k * 0.01f), V(x - wide, y - drop, 0.05f + k * 0.26f), V(x + wide, y - drop, 0.05f + k * 0.26f), V(x - wide * 0.7f, y + 0.05f, 0.05f + k * 0.10f), V(x + wide * 0.7f, y + 0.05f, 0.05f + k * 0.10f) }, 0.04f, 1);
							if (!b.Fine) continue;
							b.Use(Swatch.Straw);
							for (int w = 0; w < 3; w++) b.Round(V(x + (w - 1) * 0.09f, y - drop + 0.06f, 0.05f + k * 0.2f), V(x + (w - 1) * 0.12f, y - drop - 0.13f, 0.05f + k * 0.24f), 0.022f, 0.006f, 4, false, false);
							b.Use(Surface.Reed);
						}
					}
				}
				b.SolidBetween(-1.5f, 0f, -0.2f, 1.5f, 2.5f, 0.3f);
			});
		}

		/// <summary>A leg and a cap of stone in the shape of a mushroom.</summary>
		internal static void StaddleStone(PieceBuilder b, Vector3 foot, float tall)
		{
			b.Use(Surface.StoneTrim);
			b.Turned(foot, new[] { new Vector2(0.21f, -0.15f), new Vector2(0.2f, 0.03f), new Vector2(0.13f, tall * 0.72f), new Vector2(0.27f, tall * 0.74f), new Vector2(0.29f, tall * 0.8f), new Vector2(0.2f, tall * 0.95f), new Vector2(0.1f, tall), new Vector2(0f, tall) }, 10, 0.05f);
			b.Solid(foot + V(0f, tall * 0.5f, 0f), V(0.36f, tall, 0.36f));
		}

		/// <summary>Ropes over a thatch from its tip, each held down by a stone.</summary>
		private static void Weighted(PieceBuilder b, Vector3 tip, Func<int, Vector3> edge, int count, float stone)
		{
			if (!b.Middling) return;
			for (int i = 0; i < count; i++)
			{
				Vector3 low = edge(i);
				b.Use(Swatch.Rope);
				b.Round(tip, low, 0.018f, 0.018f, 5, false, false);
				b.Round(low, low + V(0f, -0.4f, 0f), 0.012f, 0.012f, 4, false, false);
				b.Stone(low + V(0f, -0.4f - stone * 1.2f, 0f), stone, Surface.StoneTrim, 2);
			}
		}
	}
}
