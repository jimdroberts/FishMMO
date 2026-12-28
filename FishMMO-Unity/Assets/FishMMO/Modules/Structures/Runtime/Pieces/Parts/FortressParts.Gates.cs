using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>What closes a gate, and the earthworks round one.</summary>
	internal static partial class FortressParts
	{
		private static void Gates(List<BuiltinPiece> list)
		{
			list.Add(FortressPart.Portcullis, Facing.Any, "Portcullis", b =>
			{
				const float half = 1.5f, high = 3.5f;
				b.Use(Surface.Timber);
				for (int i = 0; i < 7; i++)
				{
					float x = -half + 0.08f + i * (half * 2f - 0.16f) / 6f;
					b.Box(x - 0.055f, 0.24f, -0.06f, x + 0.055f, high, 0.02f, b.Fine ? 0.012f : 0f, 1, Faces.None, true);
				}
				for (int i = 0; i < 6; i++)
				{
					float y = 0.42f + i * 0.58f;
					b.Box(-half, y - 0.055f, 0.0f, half, y + 0.055f, 0.075f, b.Fine ? 0.012f : 0f, 0, Faces.None, true);
				}
				b.Use(Surface.Metal);
				for (int i = 0; i < 7; i++)
				{
					float x = -half + 0.08f + i * (half * 2f - 0.16f) / 6f;
					b.Round(V(x, 0.28f, -0.02f), V(x, 0f, -0.02f), 0.06f, 0.004f, b.Sides(6), true, false);
					if (b.Fine) for (int k = 0; k < 6; k++) b.Ball(V(x, 0.42f + k * 0.58f, 0.08f), V(0.028f, 0.028f, 0.018f), 6);
				}
				b.SolidBetween(-half, 0f, -0.07f, half, high, 0.08f);
			});
			list.Add(FortressPart.GrooveGate, Facing.Any, "Grooved Gateway", GrooveGate);
			list.Add(FortressPart.Windlass, Facing.Any, "Windlass", b =>
			{
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.85f, 0f, 0.32f), V(k * 0.85f, 1.12f, 0.02f), 0.12f, 0.12f, V(1f, 0f, 0f));
					b.Beam(V(k * 0.85f, 0f, -0.32f), V(k * 0.85f, 1.12f, -0.02f), 0.12f, 0.12f, V(1f, 0f, 0f));
					b.Box(k * 0.85f - 0.09f, 0f, -0.42f, k * 0.85f + 0.09f, 0.12f, 0.42f, 0.02f, 2);
				}
				b.Box(-0.8f, 0.03f, -0.06f, 0.8f, 0.12f, 0.06f, 0.015f, 0);
				b.Use(Surface.Log);
				b.Round(V(-1.02f, 1f, 0f), V(1.02f, 1f, 0f), 0.13f, 0.13f, b.Sides(10));
				b.Use(Swatch.Iron);
				// Coils of chain, and bars to turn it by.
				for (int i = 0; i < (b.Middling ? 6 : 0); i++) b.Round(V(-0.36f + i * 0.12f, 1f, 0f), V(-0.27f + i * 0.12f, 1f, 0f), 0.17f, 0.17f, b.Sides(9));
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					for (int i = 0; i < 2; i++)
					{
						StructureMath.SinCos(i * 90f + 20f * k, out float s, out float c);
						b.Round(V(k * (0.94f + i * 0.045f), 1f - s * 0.62f, -c * 0.62f), V(k * (0.94f + i * 0.045f), 1f + s * 0.62f, c * 0.62f), 0.03f, 0.03f, b.Sides(6));
					}
				}
				b.SolidBetween(-1f, 0f, -0.4f, 1f, 1.2f, 0.4f);
			});
			list.Add(FortressPart.DrawbridgeDeck, Facing.Any, "Drawbridge", b =>
			{
				const float half = 1.7f, length = 5f;
				b.Use(Surface.Timber);
				foreach (float x in new[] { -1.45f, 0f, 1.45f }) b.Box(x - 0.12f, -0.34f, 0f, x + 0.12f, -0.1f, length, b.Fine ? 0.02f : 0f, 2);
				b.Use(Surface.Planks);
				int boards = b.Fine ? 17 : 1;
				for (int i = 0; i < boards; i++)
				{
					float z0 = length * i / boards, z1 = length * (i + 1) / boards;
					b.Box(-half - (b.Fine ? b.Random.Between(0f, 0.04f) : 0f), -0.1f, z0 + 0.006f, half + (b.Fine ? b.Random.Between(0f, 0.04f) : 0f), 0f, z1 - 0.006f, b.Fine ? 0.012f : 0f, 0, Faces.None, true);
				}
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 1.45f - 0.05f, 0f, 0f, k * 1.45f + 0.05f, 0.014f, length - 0.05f, 0f, 2, Faces.Bottom);
					if (b.Fine) for (int i = 0; i < 8; i++) b.Ball(V(k * 1.45f, 0.014f, 0.3f + i * 0.62f), V(0.03f, 0.014f, 0.03f), 6);
					b.Lathe(V(k * 1.6f, 0.01f, length - 0.3f), new[] { P(0.07f, 0f), P(0.07f, 0.04f), P(0.02f, 0.1f) }, b.Sides(8));
				}
				b.Round(V(-1.75f, -0.2f, 0f), V(1.75f, -0.2f, 0f), 0.09f, 0.09f, b.Sides(8));
				b.SolidBetween(-half, -0.3f, -0.05f, half, 0f, length);
			});
			list.Add(FortressPart.DrawbridgeChain, Facing.Any, "Drawbridge Chain", b =>
			{
				b.Use(Surface.Metal);
				for (int k = -1; k <= 1; k += 2)
				{
					if (b.Fine) b.Chain(V(k * 1.6f, 0.1f, 4.7f), V(k * 1.6f, 4.4f, 0.1f), 0.28f, 0.22f);
					else b.Round(V(k * 1.6f, 0.1f, 4.7f), V(k * 1.6f, 4.4f, 0.1f), 0.03f, 0.03f, 3);
				}
			});
			list.Add(FortressPart.Brattice, Facing.Any, "Brattice", b =>
			{
				// A box of boards hung out over a gate, its floor open to drop things through.
				b.Use(Surface.Planks);
				const float half = 0.98f, high = 2.1f, deep = 1.0f;
				int boards = b.Fine ? 8 : 1;
				for (int i = 0; i < boards; i++)
				{
					float x0 = -half + half * 2f * i / boards, x1 = -half + half * 2f * (i + 1) / boards;
					bool slit = b.Fine && (i == 2 || i == 5);
					b.Box(x0 + 0.004f, 0f, deep - 0.06f, x1 - 0.004f, slit ? 0.95f : high, deep, b.Fine ? 0.01f : 0f, 1, Faces.None, true);
					if (slit) b.Box(x0 + 0.004f, 1.35f, deep - 0.06f, x1 - 0.004f, high, deep, 0.01f, 1, Faces.None, true);
				}
				for (int k = -1; k <= 1; k += 2) b.Box(k > 0 ? half - 0.06f : -half, 0f, 0f, k > 0 ? half : -half + 0.06f, high, deep - 0.06f, 0f, 1);
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.8f - 0.09f, -0.2f, -0.05f, k * 0.8f + 0.09f, 0f, deep + 0.12f, 0.02f, 2, Faces.None, true);
					b.Beam(V(k * 0.8f, -0.95f, 0f), V(k * 0.8f, -0.14f, deep - 0.1f), 0.12f, 0.13f, V(0f, 1f, 0f));
				}
				b.Use(Surface.Shingle);
				const float eave = half + 0.14f;
				Face(b, V(-eave, high - 0.12f, deep + 0.24f), V(eave, high - 0.12f, deep + 0.24f), V(eave, high + 0.6f, 0f), V(-eave, high + 0.6f, 0f), V(0f, 1f, 1f));
				Face(b, V(-eave, high - 0.18f, deep + 0.24f), V(eave, high - 0.18f, deep + 0.24f), V(eave, high + 0.54f, 0f), V(-eave, high + 0.54f, 0f), V(0f, -1f, 0f));
				Face(b, V(-eave, high - 0.18f, deep + 0.24f), V(eave, high - 0.18f, deep + 0.24f), V(eave, high - 0.12f, deep + 0.24f), V(-eave, high - 0.12f, deep + 0.24f), V(0f, 0f, 1f), 0);
				b.Use(Surface.Planks);
				for (int k = -1; k <= 1; k += 2)
				{
					Face(b, V(k * half, high - 0.02f, 0f), V(k * half, high - 0.02f, deep), V(k * half, high + 0.02f, deep), V(k * half, high + 0.56f, 0f), V(k, 0f, 0f));
					Face(b, V(k * eave, high - 0.18f, deep + 0.24f), V(k * eave, high - 0.12f, deep + 0.24f), V(k * eave, high + 0.6f, 0f), V(k * eave, high + 0.54f, 0f), V(k, 0f, 0f));
				}
				b.SolidBetween(-half, 0f, 0f, half, high, deep);
			});

			for (int n = 1; n <= 2; n++) list.Add(FortressPart.MotteSide, Facing.Any, "Motte Side " + n, b =>
			{
				const float top = 8f, foot = 14f, high = 4.8f;
				int around = b.Fine ? 5 : 2, rows = b.Fine ? 6 : 3;
				b.Use(Surface.Moss);
				var net = new Vector3[around + 1, rows + 1];
				for (int i = 0; i <= around; i++)
				{
					float a = -15f + 30f * i / around, free = i == 0 || i == around ? 0f : 1f;
					for (int j = 0; j <= rows; j++)
					{
						// Steep above, easing out into the ground.
						float t = j / (float)rows, y = high * (float)Math.Pow(t, 1.35), r = foot + (top - foot) * t;
						float rough = free * (j == 0 || j == rows ? 0f : 0.5f) * (PieceBuilder.Noise(On(a, r * 0.5f, y), 77) - 0.5f);
						net[i, j] = On(a, r + rough, y - (j == 0 ? 0.35f : 0f) + rough * 0.4f);
					}
				}
				b.Net(net, 70f);
				var crown = new Vector3[around + 1, 2];
				for (int i = 0; i <= around; i++)
				{
					float a = -15f + 30f * i / around;
					crown[i, 0] = On(a, top, high);
					crown[i, 1] = On(a, 0.4f, high);
				}
				b.Net(crown, 70f);
				// Terraces inside the slope, each a step too high to climb.
				for (int j = 0; j < 5; j++)
				{
					float y = high * (j + 1) / 5f, t = (float)Math.Pow(y / high, 1.0 / 1.35), r = foot + (top - foot) * t;
					b.SolidBetween(-r * 0.268f, 0f, j == 4 ? 0f : r * 0.5f, r * 0.268f, y, r * 0.985f);
				}
			});

			for (int n = 1; n <= 2; n++) list.Add(FortressPart.RampartTop, Facing.Any, "Rampart Turf " + n, b =>
			{
				b.Use(Surface.Moss);
				int cuts = b.Fine ? 4 : 1;
				var net = new Vector3[cuts + 1, cuts + 1];
				for (int i = 0; i <= cuts; i++)
				{
					for (int k = 0; k <= cuts; k++)
					{
						bool free = i > 0 && i < cuts && k > 0 && k < cuts;
						net[i, k] = V(-1f + 2f * i / cuts, free ? b.Random.Between(-0.03f, 0.02f) : 0f, -1f + 2f * k / cuts);
					}
				}
				b.Net(net, 70f);
				b.SolidBetween(-1f, -0.3f, -1f, 1f, 0f, 1f);
			});
			Panel(list, FortressPart.ScarpWall, "Scarp", b =>
			{
				b.Use(Surface.Brick);
				Face(b, V(-1f, -0.4f, 0.8f), V(1f, -0.4f, 0.8f), V(1f, 3.2f, 0.12f), V(-1f, 3.2f, 0.12f), V(0f, 0f, 1f));
				b.Box(-1f, 3.2f, -0.5f, 1f, 4.35f, 0.12f, 0f, -1, Faces.Sides | Faces.Ends);
				b.Use(Surface.StoneTrim);
				b.Round(V(-1f, 3.26f, 0.12f), V(1f, 3.26f, 0.12f), 0.13f, 0.13f, b.Sides(8), false, false);
				Face(b, V(-1f, -0.4f, 0.86f), V(1f, -0.4f, 0.86f), V(1f, 0.5f, 0.69f), V(-1f, 0.5f, 0.69f), V(0f, 0f, 1f));
				Face(b, V(-1f, 0.5f, 0.69f), V(1f, 0.5f, 0.69f), V(1f, 0.5f, 0.6f), V(-1f, 0.5f, 0.6f), V(0f, 1f, 0f), 0);
				b.Hexa(new[] { V(-1.012f, 4.33f, -0.56f), V(1.012f, 4.33f, -0.56f), V(-1.012f, 4.52f, -0.56f), V(1.012f, 4.52f, -0.56f), V(-1.012f, 4.33f, 0.18f), V(1.012f, 4.33f, 0.18f), V(-1.012f, 4.42f, 0.18f), V(1.012f, 4.42f, 0.18f) }, 0.012f, 0, Faces.Sides);
				// A sill to stand on while shooting.
				b.Box(-1f, 3.1f, -1f, 1f, 3.4f, -0.5f, 0f, 0, Faces.Sides | Faces.Bottom);
				b.SolidBetween(-1f, 0f, -0.5f, 1f, 4.4f, 0.25f);
				b.SolidBetween(-1f, 0f, -0.2f, 1f, 1.8f, 0.55f);
				b.SolidBetween(-1.002f, 2.9f, -1f, 1.002f, 3.4f, -0.4f);
			});
			list.Add(FortressPart.ScarpQuoin, Facing.Any, "Scarp Quoin", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Lathe(Vector3.zero, new[] { P(1.02f, -0.4f), P(0.36f, 3.2f), P(0.45f, 3.22f), P(0.48f, 3.3f), P(0.42f, 3.4f), P(0.36f, 3.42f), P(0.36f, 4.34f), P(0.46f, 4.36f), P(0.44f, 4.5f), P(0f, 4.6f) }, b.Sides(16), 0f, 360f, 30f);
				b.SolidBetween(-0.4f, 0f, -0.4f, 0.4f, 4.5f, 0.4f);
			}).Breaks = true;
			list.Add(FortressPart.SentryBox, Facing.Any, "Sentry Box", b =>
			{
				// A round box of stone on the point of a bastion, entered from behind.
				b.Use(Surface.StoneTrim);
				b.Lathe(Vector3.zero, new[] { P(0.05f, 1.75f), P(0.3f, 2.1f), P(0.42f, 2.5f), P(0.75f, 2.85f), P(0.8f, 3.0f), P(1.02f, 3.2f), P(1.02f, 3.3f) }, b.Sides(16), 0f, 360f, 30f);
				b.RingSlab(1.02f, 0f, 0f, 360f, 3.2f, 3.32f, 16, 0f);
				b.RingSlab(1.04f, 0.7f, 0f, 360f, 5.36f, 5.5f, b.Sides(16), 0.015f);
				b.Lathe(Vector3.zero, new[] { P(1.0f, 5.5f), P(0.96f, 5.75f), P(0.78f, 6.1f), P(0.46f, 6.38f), P(0.14f, 6.5f), P(0.1f, 6.62f), P(0.17f, 6.74f), P(0.1f, 6.9f), P(0f, 6.94f) }, b.Sides(16));
				for (int k = -1; k <= 1; k += 2)
				{
					b.Push(Vector3.zero, V(0f, k * 145f, 0f));
					b.Box(-0.06f, 3.3f, 0.72f, 0.06f, 5.4f, 0.95f, 0.015f, 1);
					b.Pop();
				}
				b.Use(Surface.Brick);
				b.Lathe(Vector3.zero, new[] { P(0.92f, 3.3f), P(0.92f, 5.4f) }, b.Sides(16), -145f, 145f);
				b.Lathe(Vector3.zero, new[] { P(0.74f, 5.4f), P(0.74f, 3.3f) }, b.Sides(16), -145f, 145f);
				b.Use(Swatch.Soot);
				for (int i = -1; i <= 1 && b.Middling; i++)
				{
					b.Push(Vector3.zero, V(0f, i * 62f, 0f));
					b.Box(-0.07f, 4.3f, 0.9f, 0.07f, 4.95f, 0.925f, 0f, -1, Faces.Back);
					b.Box(-0.07f, 4.3f, 0.73f, 0.07f, 4.95f, 0.75f, 0f, -1, Faces.Front);
					b.Pop();
				}
				b.SolidBetween(-0.85f, 2.4f, -0.5f, 0.85f, 3.32f, 0.85f);
				for (int i = -2; i <= 2; i++) b.Solid(On(i * 52f, 0.84f, 4.4f), V(0.82f, 2.2f, 0.18f), 0f, i * 52f);
			});
		}

		/// <summary>A gateway that stands by itself: two piers with grooves, an arch, and the beam the lattice hangs from.</summary>
		private static void GrooveGate(PieceBuilder b)
		{
			const float half = 1.42f, pier = 1.05f, deep = 0.75f, spring = 2.3f, rise = 1.15f, head = 4.5f, slot = 0.16f;
			for (int k = -1; k <= 1; k += 2)
			{
				float x0 = k > 0 ? half : -half - pier, x1 = x0 + pier;
				b.Use(Surface.Stone);
				b.Box(x0, 0f, -deep, x1, spring, -slot, 0f, -1, Faces.Ends);
				b.Box(x0, 0f, slot, x1, spring, deep, 0f, -1, Faces.Ends);
				// The groove between the two.
				b.Box(k > 0 ? x0 + slot : x0, 0f, -slot, k > 0 ? x1 : x1 - slot, head, slot, 0f, -1, Faces.Ends | Faces.Front | Faces.Back);
				b.Use(Surface.StoneTrim);
				for (int side = -1; side <= 1; side += 2)
				{
					float z0 = side > 0 ? slot + 0.01f : -deep - 0.1f, z1 = side > 0 ? deep + 0.1f : -slot - 0.01f;
					b.Box(k > 0 ? x0 : x0 - 0.08f, -0.4f, z0, k > 0 ? x1 + 0.08f : x1, 0.42f, z1, 0.03f, -1, Faces.Bottom);
				}
				for (int i = 0; i < (b.Fine ? 6 : 0); i++)
				{
					float y0 = 0.45f + i * 0.31f, w = i % 2 == 0 ? 0.5f : 0.32f;
					b.Box(k > 0 ? half - 0.02f : -half - w, y0 + 0.006f, deep - 0.05f, k > 0 ? half + w : -half + 0.02f, y0 + 0.3f, deep + 0.035f, 0.015f, 0, Faces.Back, true);
				}
				b.SolidBetween(x0, 0f, -deep, x1, head, deep);
			}
			b.Use(Surface.Stone);
			b.ArchedWall(-half - pier, half + pier, head, half, spring, rise, slot, deep, false, b.Sides(10), true);
			b.ArchedWall(-half - pier, half + pier, head, half, spring, rise, -deep, -slot, false, b.Sides(10), true);
			b.Use(Surface.StoneTrim);
			b.ArchStones(half, spring, rise, 0.36f, deep - 0.04f, deep + 0.05f, b.Fine ? 13 : 7);
			b.Box(-half - pier - 0.1f, head, -deep - 0.1f, half + pier + 0.1f, head + 0.2f, -slot - 0.01f, 0.03f, 0);
			b.Box(-half - pier - 0.1f, head, slot + 0.01f, half + pier + 0.1f, head + 0.2f, deep + 0.1f, 0.03f, 0);
			b.SolidBetween(-half, spring + rise, -deep, half, head, deep);
			// Two frames carry the roller over the slot.
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				for (int side = -1; side <= 1; side += 2) b.Beam(V(k * 1.75f, head + 0.2f, side * 0.62f), V(k * 1.75f, head + 1.75f, side * 0.06f), 0.16f, 0.16f, V(1f, 0f, 0f));
			}
			b.Use(Surface.Log);
			b.Round(V(-2.05f, head + 1.72f, 0f), V(2.05f, head + 1.72f, 0f), 0.15f, 0.15f, b.Sides(10));
		}
	}
}
