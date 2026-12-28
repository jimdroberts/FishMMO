using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Corner posts, stone domes, terraces, floors and wheels of the fields.</summary>
	internal static partial class FarmParts
	{
		private static void Ground(List<BuiltinPiece> list)
		{
			list.Add(FarmPart.CornerPost, Facing.Any, "Shed Corner Post", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Worn(-0.24f, -0.2f, -0.24f, 0.24f, 0.14f, 0.24f, 0.03f, 0.03f);
				b.Wood(-0.12f, 0.12f, -0.12f, 0.12f, 3.21f, 0.12f, 1, Surface.Timber, 0.025f);
				b.SolidBetween(-0.14f, 0f, -0.14f, 0.14f, 3.2f, 0.14f);
				if (!b.Middling) return;
				b.Use(Surface.Timber);
				b.Beam(V(-0.07f, 2.3f, 0f), V(-0.72f, 3.02f, 0f), 0.09f, 0.13f, Up, 0.015f);
				b.Beam(V(0f, 2.3f, -0.07f), V(0f, 3.02f, -0.72f), 0.09f, 0.13f, Up, 0.015f);
			}).Ruin = list.Find(p => (int)p.Role == (int)FarmPart.Post).Ruin;
			list.Add(FarmPart.StoneDome, Facing.Any, "Stone Dome", b =>
			{
				// Each course sticks in a little over the one below, until one stone shuts the top.
				int rows = b.Fine ? 10 : b.Middling ? 6 : 4, steps = b.Fine ? 3 : 1;
				float Out(float t) => 3.02f * (float)Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(t, 1.55)), 0.72) + 0.02f;
				b.Use(Surface.Stone);
				for (int r = 0; r < rows; r++)
				{
					float t0 = r / (float)rows, t1 = (r + 1f) / rows, y0 = 3f * t0, y1 = 3f * t1, o0 = Out(t0), o1 = Out(t1);
					var ring = new Vector3[steps + 1, 3];
					for (int s = 0; s <= steps; s++)
					{
						float a = -15f + 30f * s / steps, off = s > 0 && s < steps ? b.Random.Between(-0.03f, 0.03f) : 0f;
						ring[s, 0] = On(a, o0 + off, y0 - 0.02f);
						ring[s, 1] = On(a, o0 - (o0 - o1) * 0.12f + off, y1 - 0.05f);
						ring[s, 2] = On(a, Math.Max(0.02f, o1 - 0.12f), y1);
					}
					b.Net(ring, 30f);
				}
				// Inside it is smooth: one curve up to the top.
				int up = b.Fine ? 6 : 3;
				var inner = new Vector3[2, up + 1];
				for (int i = 0; i <= up; i++)
				{
					float t = i / (float)up * 0.96f, o = Math.Max(0f, Out(t) - 0.48f);
					inner[0, i] = On(15f, o, 3f * t - 0.02f);
					inner[1, i] = On(-15f, o, 3f * t - 0.02f);
				}
				b.Net(inner, 60f);
			});
			list.Add(FarmPart.StoneDome, Facing.Marble, "Dome Closing Stone", b =>
			{
				b.Use(Surface.Stone);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.4f, -0.14f), new Vector2(0.42f, 0.06f), new Vector2(0.2f, 0.16f) }, 10);
				b.Use(Surface.StoneTrim);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.2f, 0.1f), new Vector2(0.13f, 0.3f), new Vector2(0.2f, 0.42f), new Vector2(0.18f, 0.58f), new Vector2(0f, 0.66f) }, 10);
			});
			list.Add(FarmPart.Noria, Facing.Any, "Noria Wheel", b =>
			{
				const float r = 1.8f;
				int arms = b.Fine ? 12 : b.Middling ? 8 : 6;
				for (int side = -1; side <= 1; side += 2)
				{
					float x = side * 0.28f;
					var rim = new List<Vector3>();
					for (int i = 0; i <= arms * 2; i++)
					{
						double a = Math.PI * i / arms;
						rim.Add(V(x, (float)Math.Cos(a) * r, (float)Math.Sin(a) * r));
					}
					b.Use(Surface.Timber);
					for (int i = 0; i < arms * 2; i++) b.Beam(rim[i], rim[i + 1], 0.06f, 0.12f, rim[i] + rim[i + 1], 0.01f);
					for (int i = 0; i < arms; i++) b.Beam(V(x, 0f, 0f), rim[i * 2] * 0.98f + V(x * 0.02f, 0f, 0f), 0.05f, 0.07f, V(1f, 0f, 0f), 0.008f);
				}
				b.Use(Surface.Timber);
				b.Round(V(-0.75f, 0f, 0f), V(0.75f, 0f, 0f), 0.1f, 0.1f, 9);
				for (int i = 0; i < arms; i++)
				{
					double a = Math.PI * 2.0 * i / arms;
					Vector3 o = V(0f, (float)Math.Cos(a), (float)Math.Sin(a)), t = V(0f, -(float)Math.Sin(a), (float)Math.Cos(a));
					b.Use(Surface.Furniture);
					b.Beam(o * (r * 0.86f) + V(-0.3f, 0f, 0f), o * (r * 0.86f) + V(0.3f, 0f, 0f), 0.03f, 0.3f, o, 0.006f);
					if (!b.Middling) continue;
					// A pot lashed to the rim between every pair of paddles.
					Vector3 at = o * (r + 0.02f) + t * 0.2f + V(0.36f, 0f, 0f);
					b.Use(Swatch.Clay);
					b.Tube(new[] { at - t * 0.16f, at - t * 0.1f, at + t * 0.03f, at + t * 0.1f, at + t * 0.15f }, 1f, 8, new[] { 0.03f, 0.085f, 0.095f, 0.05f, 0.065f });
				}
			});
			list.Add(FarmPart.Noria, Facing.Stone, "Noria Frame", b =>
			{
				// Two piers of stone in the channel's banks; a wooden gutter takes what the pots pour out at the top.
				b.Use(Surface.Stone);
				for (int side = -1; side <= 1; side += 2)
				{
					float x = side * 0.78f;
					b.Hexa(new[] { V(x - 0.2f, -0.9f, -0.75f), V(x + 0.2f, -0.9f, -0.75f), V(x - 0.18f, 1.35f, -0.28f), V(x + 0.18f, 1.35f, -0.28f), V(x - 0.2f, -0.9f, 0.75f), V(x + 0.2f, -0.9f, 0.75f), V(x - 0.18f, 1.35f, 0.28f), V(x + 0.18f, 1.35f, 0.28f) }, 0.02f, -1, Faces.Bottom);
					b.SolidBetween(x - 0.2f, -0.9f, -0.6f, x + 0.2f, 1.6f, 0.6f);
					b.Wood(x - 0.16f, 1.33f, -0.3f, x + 0.16f, 1.52f, 0.3f, 2, Surface.Timber, 0.02f);
					b.Use(Surface.Stone);
				}
				b.Use(Surface.Timber);
				float top = 3.02f;
				b.Beam(V(0.98f, -0.3f, 0.85f), V(0.98f, top, 0.05f), 0.12f, 0.12f, V(1f, 0f, 0f), 0.02f);
				b.Beam(V(0.98f, -0.3f, -0.75f), V(0.98f, top, -0.05f), 0.12f, 0.12f, V(1f, 0f, 0f), 0.02f);
				b.Beam(V(4.35f, -0.3f, 0f), V(4.35f, top - 0.2f, 0f), 0.13f, 0.13f, V(1f, 0f, 0f), 0.02f);
				b.Push(V(0.55f, top, 0f), V(0f, 0f, -3f));
				b.Wood(0f, -0.02f, -0.2f, 4f, 0.03f, 0.2f, 0);
				b.Wood(0f, 0.03f, -0.2f, 4f, 0.24f, -0.16f, 0);
				b.Wood(0f, 0.03f, 0.16f, 4f, 0.24f, 0.2f, 0);
				b.Use(Swatch.Water);
				b.Quad(V(0.05f, 0.13f, -0.16f), V(0.05f, 0.13f, 0.16f), V(3.98f, 0.13f, 0.16f), V(3.98f, 0.13f, -0.16f));
				b.Pop();
				b.Mark(MarkKind.Drip, V(4.6f, 2.8f, 0f), 1f);
				b.SolidBetween(4.27f, 0f, -0.1f, 4.43f, 2.8f, 0.1f);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(FarmPart.Terrace, Facing.Any, $"Terrace {i + 1}", b =>
				{
					b.Use(Surface.Stone);
					b.Hexa(new[] { V(-1f, -0.4f, -0.3f), V(1f, -0.4f, -0.3f), V(-1f, 0.97f, -0.3f), V(1f, 0.97f, -0.3f), V(-1f, -0.4f, 0.16f), V(1f, -0.4f, 0.16f), V(-1f, 0.97f, 0.02f), V(1f, 0.97f, 0.02f) }, 0f, -1, Faces.Sides | Faces.Bottom | Faces.Back, false);
					b.Use(Surface.StoneTrim);
					int caps = b.Fine ? 4 : b.Middling ? 3 : 1;
					for (int k = 0; k < caps; k++) b.Worn(-1f + 2f * k / caps + 0.004f, 0.93f, -0.36f, -1f + 2f * (k + 1f) / caps - 0.004f, b.Fine ? b.Random.Between(1f, 1.04f) : 1.02f, 0.09f, 0.02f, 0.02f, -1, Faces.Bottom);
					b.Use(Surface.Earth);
					b.Quad(V(-1f, 1f, -2.32f), V(-1f, 1f, -0.3f), V(1f, 1f, -0.3f), V(1f, 1f, -2.32f));
					b.SolidBetween(-1f, 0f, -2f, 1f, 1f, 0.08f);
					if (!b.Fine) return;
					b.Use(Surface.Stone);
					for (int k = 0; k < 5 + look; k++)
					{
						float sx = b.Random.Between(0.1f, 0.22f), sy = b.Random.Between(0.06f, 0.1f), y = b.Random.Between(0.1f, 0.8f);
						b.Push(V(b.Random.Between(-0.96f + sx, 0.96f - sx), y, 0.16f - 0.14f * (y + 0.4f) / 1.37f), V(-5f, 0f, b.Random.Between(-4f, 4f)));
						b.Worn(-sx, -sy, -0.08f, sx, sy, 0.035f, 0.02f, 0.025f, -1, Faces.Back | Faces.Bottom);
						b.Pop();
					}
					b.Use(Swatch.Leaf);
					for (int k = 0; k < 3; k++)
					{
						// Weeds root in the joints.
						Vector3 at = V(b.Random.Between(-0.84f, 0.84f), b.Random.Between(0.05f, 0.8f), 0.12f);
						for (int s = 0; s < 3; s++) b.Tube(new[] { at, at + V((s - 1) * 0.05f, 0.05f, 0.07f), at + V((s - 1) * 0.1f, -0.03f + 0.03f * s, 0.12f) }, 1f, 3, new[] { 0.006f, 0.012f, 0.002f });
					}
				}).Joins = true;
			}
			list.Add(FarmPart.ThreshingFloor, Facing.Any, "Threshing Floor", b =>
			{
				b.Use(Surface.Flagstone);
				int sides = b.Sides(24);
				for (int i = 0; i < sides; i++)
				{
					float a = i * 360f / sides, c = (i + 1) * 360f / sides;
					b.Triangle(V(0f, 0.10f, 0f), On(a, 3f, 0.10f), On(c, 3f, 0.10f));
				}
				b.Use(Surface.StoneTrim);
				int kerb = b.Fine ? 26 : b.Middling ? 14 : 10;
				for (int i = 0; i < kerb; i++) Kerb(b, i, kerb, 2.94f, 3.22f, -0.15f, 0.2f);
				for (int k = 0; k < 4; k++) b.Solid(V(0f, 0.05f, 0f), V(5.9f, 0.1f, 2.5f), 0f, k * 45f);
				b.Use(Surface.Hay);
				if (b.Middling)
				{
					b.Boulder(V(0.4f, 0.1f, -0.3f), V(1.7f, 0.12f, 1.4f), 0.4f, b.Fine ? 5 : 3, 0.09f);
					b.HayHeap(V(-1.7f, 0.15f, -1.3f), V(0.75f, 0.5f, 0.6f), 4, 12, 0.1f);
				}
				// The fluted stone a beast drags round, still in its frame.
				b.Push(V(1.1f, 0.44f, 1.1f), V(0f, 35f, 0f));
				b.Use(Surface.StoneTrim);
				int flutes = b.Fine ? 16 : 8;
				var star = new List<Vector2>();
				for (int i = 0; i < flutes; i++)
				{
					double a = Math.PI * 2.0 * i / flutes;
					float r = i % 2 == 0 ? 0.32f : 0.27f;
					star.Add(new Vector2((float)Math.Sin(a) * r, (float)Math.Cos(a) * r));
				}
				b.Push(Vector3.zero, V(0f, 90f, 0f));
				b.Extrude(star, -0.55f, 0.55f, 0.015f, 2);
				b.Pop();
				b.Use(Surface.Timber);
				b.Round(V(-0.7f, 0f, 0f), V(0.7f, 0f, 0f), 0.04f, 0.04f, 7);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.66f, 0f, -0.42f), V(k * 0.5f, 0.02f, 1.3f), 0.07f, 0.08f, Up, 0.012f);
				b.Beam(V(-0.66f, 0.01f, 0.5f), V(0.66f, 0.01f, 0.5f), 0.06f, 0.07f, Up, 0.012f);
				b.Beam(V(-0.55f, 0.02f, 1.24f), V(0.55f, 0.02f, 1.24f), 0.06f, 0.07f, Up, 0.012f);
				b.Solid(Vector3.zero, V(1.4f, 0.62f, 0.62f));
				b.Pop();
				b.Hand(Tool.Pitchfork, V(-1.5f, 0.55f, -1.1f), 30f, 28f);
			});
		}
	}
}
