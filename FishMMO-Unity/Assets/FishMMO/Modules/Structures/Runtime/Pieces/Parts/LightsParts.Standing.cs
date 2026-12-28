using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>Lamps that stand: on a table, in a niche, on a post. Their foot is at the pivot.</summary>
	internal static partial class LightsParts
	{
		private static void AddStanding(List<BuiltinPiece> list)
		{
			list.Add(LightsPart.OilLamp, Facing.Adobe, "Clay Lamp Spouts", b =>
			{
				// One round body with seven spouts, a wick in each.
				b.Use(Swatch.Clay);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.06f, 0f), P(0.05f, 0.02f), P(0.095f, 0.045f), P(0.105f, 0.07f), P(0.08f, 0.09f), P(0.03f, 0.095f), P(0.022f, 0.08f) }, 12);
				int spouts = b.Middling ? 7 : 3;
				for (int i = 0; i < spouts; i++)
				{
					float a = b.Middling ? -108f + i * 36f : -72f + i * 72f;
					b.Use(Swatch.Clay);
					b.Round(Round(a, 0.08f, 0.055f), Round(a, 0.15f, 0.075f), 0.024f, 0.017f, 6);
					Wick(b, Round(a, 0.148f, 0.085f), 0.9f);
				}
				b.Use(Swatch.Clay);
				if (b.Fine) b.Tube(new[] { V(0f, 0.08f, -0.05f), V(0f, 0.14f, -0.1f), V(0f, 0.07f, -0.105f) }, 0.009f, 5);
				b.Mark(MarkKind.Lantern, V(0f, 0.16f, 0.05f));
			});
			list.Add(LightsPart.OilLamp, Facing.Any, "Saucer Lamp", b =>
			{
				b.Use(Swatch.Clay);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.045f, 0f), P(0.1f, 0.03f), P(0.108f, 0.045f), P(0.095f, 0.042f), P(0f, 0.018f) }, 12);
				Oil(b, V(0f, 0.032f, 0f), 0.078f);
				Wick(b, V(0f, 0.045f, 0.09f), 1.1f);
				b.Mark(MarkKind.Lantern, V(0f, 0.11f, 0.08f), 0.8f);
			});
			list.Add(LightsPart.OilLamp, Facing.Metal, "Lucerna", b =>
			{
				// Bronze, on a turned stem, four beaks and a ring to carry it by.
				b.Use(Swatch.Brass);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.075f, 0f), P(0.07f, 0.02f), P(0.022f, 0.04f), P(0.014f, 0.14f), P(0.028f, 0.16f), P(0.016f, 0.18f), P(0.06f, 0.2f), P(0.075f, 0.23f), P(0.05f, 0.26f), P(0.02f, 0.275f), P(0.012f, 0.34f), P(0f, 0.34f) }, 12);
				for (int i = 0; i < 4; i++)
				{
					b.Use(Swatch.Brass);
					b.Tube(new[] { Round(i * 90f, 0.06f, 0.225f), Round(i * 90f, 0.115f, 0.235f), Round(i * 90f, 0.14f, 0.255f) }, 0.018f, 5, new[] { 1.2f, 1f, 0.75f });
					Wick(b, Round(i * 90f, 0.14f, 0.262f), 1f);
				}
				b.Use(Swatch.Brass);
				if (b.Fine) b.Tube(Arc(V(0f, 0.375f, 0f), 0.033f, 0f, 360f, 10), 0.006f, 4, null, false);
				b.Mark(MarkKind.Lantern, V(0f, 0.32f, 0f), 1.1f);
			});
			list.Add(LightsPart.OilLamp, Facing.Stone, "Chiragh Bowl", b =>
			{
				b.Use(Surface.Rock);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.085f, 0f), P(0.13f, 0.05f), P(0.135f, 0.1f), P(0.105f, 0.1f), P(0.08f, 0.06f), P(0f, 0.05f) }, 9, 0f, 360f, 30f);
				Oil(b, V(0f, 0.082f, 0f), 0.097f);
				if (b.Fine)
				{
					b.Use(Swatch.Soot);
					b.Box(-0.015f, 0.08f, 0.06f, 0.015f, 0.112f, 0.13f, 0.004f);
				}
				Wick(b, V(0f, 0.105f, 0.11f), 1.5f);
				b.Mark(MarkKind.Lantern, V(0f, 0.18f, 0.1f));
			});
			list.Add(LightsPart.OilLamp, Facing.Coral, "Shellwick", b =>
			{
				// A great ribbed shell holding oil, on a stand of driftwood.
				b.Use(Surface.Timber);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.12f), Round(i * 120f, 0.04f, 0.07f), Round(i * 120f + 180f, 0.07f, 0.13f) }, 0.014f, 5);
				b.Use(Swatch.FlowerWhite);
				int ribs = b.Fine ? 16 : 8;
				var rings = new List<Vector3[]>();
				foreach (Vector2 p in new[] { P(0.05f, 0.09f), P(0.16f, 0.13f), P(0.235f, 0.2f), P(0.215f, 0.198f), P(0.14f, 0.15f), P(0.03f, 0.125f) })
				{
					var ring = new Vector3[ribs];
					for (int i = 0; i < ribs; i++)
					{
						float a = 360f * i / ribs, long_ = 1f + 0.22f * (float)Math.Cos(a * Math.PI / 180.0), rib = (i & 1) == 0 ? 1f : 0.9f;
						ring[i] = Round(a, p.x * long_ * rib, p.y + ((i & 1) == 0 ? 0.012f : 0f));
					}
					rings.Add(ring);
				}
				b.Loft(rings, true, true, 25f);
				Oil(b, V(0f, 0.168f, 0f), 0.15f);
				if (b.Fine)
				{
					b.Use(Swatch.Bread);
					b.Round(V(0.02f, 0.166f, 0.03f), V(0.02f, 0.178f, 0.03f), 0.024f, 0.02f, 7);
				}
				Wick(b, V(0.02f, 0.178f, 0.03f), 1.4f);
				b.Mark(MarkKind.Lantern, V(0.02f, 0.27f, 0.03f));
			});
			list.Add(LightsPart.OilLamp, Facing.Crystal, "Salt Lamp", b =>
			{
				// A block of rock salt hollowed for a wick: light comes through it the colour of evening.
				b.Use(Surface.Timber);
				b.Round(Vector3.zero, V(0f, 0.025f, 0f), 0.13f, 0.125f, 10);
				b.Use(Swatch.Ember);
				b.Boulder(V(0f, 0.15f, 0f), V(0.115f, 0.17f, 0.1f), 0.42f, 5, 0.025f);
				b.Use(Swatch.FlowerPink);
				if (b.Middling) for (int i = 0; i < 4; i++) b.Boulder(Round(i * 90f + 30f, 0.085f, 0.07f + 0.05f * (i & 1)), V(0.055f, 0.065f, 0.05f), 0.45f, 3, 0.025f);
				b.Mark(MarkKind.Lantern, V(0f, 0.22f, 0f), 0.9f, new Color32(255, 138, 88, 255));
			});
			list.Add(LightsPart.OilLamp, Facing.Marble, "Crescent Lamp", b =>
			{
				// A half moon of soapstone, its straight edge a low wide flame.
				b.Use(Surface.Rock);
				var low = new List<Vector2>();
				for (int i = 0; i <= 8; i++)
				{
					StructureMath.SinCos(-90f + 180f * i / 8f, out float s, out float c);
					low.Add(P(s * 0.27f, -c * 0.19f));
				}
				var rings = new List<Vector3[]>();
				foreach (Vector3 p in new[] { V(0.72f, 0f, 0f), V(1f, 0.05f, 0f), V(1f, 0.095f, 0f), V(0.9f, 0.095f, 0f), V(0.75f, 0.05f, 0f) })
				{
					var ring = new Vector3[low.Count];
					for (int i = 0; i < low.Count; i++) ring[i] = V(low[low.Count - 1 - i].x * p.x, p.y, 0.09f + low[low.Count - 1 - i].y * p.x);
					rings.Add(ring);
				}
				b.Loft(rings, true, true, 40f);
				Oil(b, V(0f, 0.07f, 0f), 0.09f);
				for (int i = 0; i < (b.Fine ? 7 : 3); i++) Wick(b, V((b.Fine ? -0.18f : -0.12f) + i * (b.Fine ? 0.06f : 0.12f), 0.08f, 0.075f), 0.9f + 0.25f * (i % 3));
				b.Mark(MarkKind.Torch, V(0f, 0.16f, 0.07f), 0.8f);
			});
			list.Add(LightsPart.OilLamp, Facing.Bone, "Skull Lamp", b =>
			{
				// Somebody's skull with a candle run down over the crown.
				b.Use(Surface.Bone);
				b.Ball(V(0f, 0.125f, -0.02f), V(0.078f, 0.075f, 0.098f), 12);
				b.Hexa(new[] { V(-0.045f, 0.012f, 0.01f), V(0.045f, 0.012f, 0.01f), V(-0.06f, 0.11f, 0f), V(0.06f, 0.11f, 0f), V(-0.034f, 0.02f, 0.085f), V(0.034f, 0.02f, 0.085f), V(-0.055f, 0.11f, 0.072f), V(0.055f, 0.11f, 0.072f) }, 0.012f);
				if (b.Middling)
				{
					b.Use(Swatch.Soot);
					for (int k = -1; k <= 1; k += 2) b.Ball(V(k * 0.028f, 0.102f, 0.066f), V(0.019f, 0.021f, 0.018f), 8);
					b.Extrude(new[] { P(-0.011f, 0.06f), P(0.011f, 0.06f), P(0f, 0.085f) }, 0.06f, 0.083f, 0f, -1, false);
				}
				if (b.Fine)
				{
					b.Use(Surface.Bone);
					for (int i = 0; i < 6; i++) b.Box(-0.03f + i * 0.0102f, 0.012f, 0.076f, -0.0212f + i * 0.0102f, 0.035f, 0.091f, 0.003f);
				}
				Candle(b, V(0f, 0.19f, -0.02f), 0.075f, 0.024f);
				if (b.Fine)
				{
					b.Use(Swatch.Wax);
					for (int i = 0; i < 5; i++) b.Tube(new[] { Round(i * 72f, 0.02f, 0.197f) + V(0f, 0f, -0.02f), Round(i * 72f, 0.055f, 0.178f) + V(0f, 0f, -0.02f), Round(i * 72f, 0.075f, 0.135f - 0.01f * i) + V(0f, 0f, -0.02f) }, 0.009f, 4, new[] { 1.2f, 1f, 0.9f });
				}
				b.Mark(MarkKind.Candle, V(0f, 0.31f, -0.02f));
			});
			list.Add(LightsPart.OilLamp, Facing.Brick, "Brim Cup", b =>
			{
				// Sulphur in a clay cup burns low and blue.
				b.Use(Swatch.Clay);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.06f, 0f), P(0.075f, 0.03f), P(0.1f, 0.12f), P(0.11f, 0.14f), P(0.092f, 0.14f), P(0.08f, 0.1f) }, 11);
				b.Use(Swatch.FlowerYellow);
				b.Lathe(V(0f, 0.1f, 0f), new[] { P(0.086f, 0f), P(0.04f, 0.018f), P(0f, 0.022f) }, 9);
				if (b.Middling)
				{
					b.Use(Surface.Glow);
					for (int i = 0; i < 4; i++) b.Lathe(Round(i * 90f, i == 0 ? 0f : 0.04f, 0.115f), new[] { P(0.012f, 0f), P(0.024f, 0.03f), P(0.012f, 0.065f), P(0f, 0.11f - 0.012f * i) }, 6);
				}
				b.Mark(MarkKind.Magic, V(0f, 0.2f, 0f), 0.8f, new Color32(92, 130, 255, 255));
			});

			list.Add(LightsPart.HoodLamp, Facing.Adobe, "Castor Lamp", b =>
			{
				// A saucer of oil under a little hood that keeps the wind off.
				b.Use(Swatch.Clay);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.1f, 0f), P(0.125f, 0.03f), P(0.112f, 0.032f), P(0f, 0.015f) }, 12);
				var outer = new[] { P(0.115f, 0f), P(0.12f, 0.14f), P(0.09f, 0.22f), P(0.03f, 0.265f) };
				var inner = new[] { P(0.105f, 0f), P(0.11f, 0.14f), P(0.082f, 0.212f), P(0f, 0.255f) };
				var hollow = (Vector2[])inner.Clone();
				Array.Reverse(hollow);
				Vector3 foot = V(0f, 0.02f, 0f);
				b.Lathe(foot, outer, 10, 65f, 295f, 70f);
				b.Lathe(foot, hollow, 10, 65f, 295f, 70f);
				Jamb(b, foot, 65f, outer, inner, true);
				Jamb(b, foot, 295f, outer, inner, false);
				b.Lathe(V(0f, 0.2f, 0f), new[] { P(0f, 0.06f), P(0.115f, -0.018f), P(0.128f, -0.01f), P(0.09f, 0.045f), P(0.03f, 0.088f) }, 6, -67f, 67f, 40f);
				b.Lathe(V(0f, 0.275f, 0f), new[] { P(0.034f, 0f), P(0.022f, 0.03f), P(0.03f, 0.045f), P(0f, 0.06f) }, 8);
				Wick(b, V(0f, 0.03f, 0.05f), 1.2f);
				b.Mark(MarkKind.Lantern, V(0f, 0.12f, 0.06f), 0.9f);
			});
			list.Add(LightsPart.HoodLamp, Facing.Stone, "Vigil Hood", b =>
			{
				// One candle in a squat hood cut from a single stone.
				b.Use(Surface.Carved);
				b.Box(-0.17f, 0f, -0.15f, 0.17f, 0.07f, 0.17f, 0.018f);
				b.Push(V(0f, 0.065f, 0f));
				b.ArchedWall(-0.15f, 0.15f, 0.27f, 0.09f, 0.11f, 0.09f, -0.02f, 0.14f, true, 8, true);
				b.Box(-0.15f, 0f, -0.14f, 0.15f, 0.27f, -0.02f, 0.012f);
				b.Pop();
				b.Hexa(new[] { V(-0.19f, 0.33f, -0.17f), V(0.19f, 0.33f, -0.17f), V(-0.04f, 0.47f, -0.05f), V(0.04f, 0.47f, -0.05f), V(-0.19f, 0.33f, 0.18f), V(0.19f, 0.33f, 0.18f), V(-0.04f, 0.47f, 0.05f), V(0.04f, 0.47f, 0.05f) }, 0.018f);
				Candle(b, V(0f, 0.07f, 0.055f), 0.075f, 0.024f);
				b.Mark(MarkKind.Lantern, V(0f, 0.19f, 0.09f), 0.8f);
			});

			list.Add(LightsPart.StandingLantern, Facing.Stone, "Stone Lantern", b =>
			{
				// Foot, shaft, table, fire box with paper windows, a wide cap and a bud.
				b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 1.5f, 0.2f);
				b.Use(Surface.Carved);
				b.Lathe(Vector3.zero, new[] { P(0.33f, 0f), P(0.33f, 0.1f), P(0.24f, 0.16f), P(0.13f, 0.2f), P(0.12f, 0.5f), P(0.145f, 0.53f), P(0.12f, 0.56f), P(0.12f, 0.78f), P(0.26f, 0.9f), P(0.27f, 0.97f), P(0f, 0.97f) }, 12, 0f, 360f, 30f);
				b.Push(Vector3.zero, new Vector3(0f, 30f, 0f));
				b.Lathe(Vector3.zero, new[] { P(0.16f, 0.96f), P(0.165f, 1.24f) }, 6, 0f, 360f, 10f);
				b.Lathe(Vector3.zero, new[] { P(0.13f, 1.23f), P(0.34f, 1.22f), P(0.36f, 1.26f), P(0.2f, 1.36f), P(0.1f, 1.44f), P(0f, 1.45f) }, 6, 0f, 360f, 10f);
				if (b.Fine) for (int i = 0; i < 6; i++) b.Tube(new[] { Round(i * 60f, 0.29f, 1.29f), Round(i * 60f, 0.355f, 1.265f), Round(i * 60f, 0.385f, 1.31f) }, 0.028f, 5, new[] { 1f, 0.95f, 0.6f });
				b.Pop();
				b.Lathe(V(0f, 1.43f, 0f), new[] { P(0.05f, 0f), P(0.075f, 0.03f), P(0.05f, 0.05f), P(0.07f, 0.09f), P(0.045f, 0.15f), P(0f, 0.19f) }, 9);
				b.Use(Swatch.Flame);
				for (int i = 0; i < 6; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 60f, 0f));
					if ((i & 1) == 0) b.Extrude(new[] { P(-0.052f, 1.02f), P(0.052f, 1.02f), P(0.052f, 1.19f), P(-0.052f, 1.19f) }, 0.11f, 0.1465f, 0f, -1, false);
					else if (b.Fine) b.Extrude(RoundPoints(0f, 1.105f, 0.045f, 10), 0.11f, 0.1465f, 0f, -1, false);
					b.Pop();
				}
				if (b.Fine)
				{
					b.Use(Surface.Carved);
					for (int i = 0; i < 6; i += 2)
					{
						b.Push(Vector3.zero, new Vector3(0f, i * 60f, 0f));
						b.Box(-0.006f, 1.02f, 0.14f, 0.006f, 1.19f, 0.151f);
						b.Box(-0.052f, 1.1f, 0.14f, 0.052f, 1.112f, 0.151f);
						b.Pop();
					}
				}
				b.Mark(MarkKind.Lantern, V(0f, 1.1f, 0f), 1.2f);
			});
			list.Add(LightsPart.StandingLantern, Facing.Adobe, "Tuff Lantern", b =>
			{
				// Soft stone pierced with crosses and stars.
				b.Use(Surface.Carved);
				b.Box(-0.18f, 0f, -0.18f, 0.18f, 0.06f, 0.18f, 0.016f);
				b.Hexa(new[] { V(-0.15f, 0.055f, -0.15f), V(0.15f, 0.055f, -0.15f), V(-0.135f, 0.4f, -0.135f), V(0.135f, 0.4f, -0.135f), V(-0.15f, 0.055f, 0.15f), V(0.15f, 0.055f, 0.15f), V(-0.135f, 0.4f, 0.135f), V(0.135f, 0.4f, 0.135f) }, 0.02f);
				b.Box(-0.17f, 0.4f, -0.17f, 0.17f, 0.45f, 0.17f, 0.016f);
				b.Lathe(V(0f, 0.45f, 0f), new[] { P(0.14f, 0f), P(0.13f, 0.06f), P(0.08f, 0.12f), P(0.03f, 0.15f), P(0.035f, 0.2f), P(0f, 0.22f) }, 9, 0f, 360f, 60f);
				b.Use(Swatch.Flame);
				for (int i = 0; i < 4; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 90f, 0f));
					if ((i & 1) == 0) b.Extrude(new[] { P(-0.02f, 0.13f), P(0.02f, 0.13f), P(0.02f, 0.21f), P(0.075f, 0.21f), P(0.075f, 0.25f), P(0.02f, 0.25f), P(0.02f, 0.33f), P(-0.02f, 0.33f), P(-0.02f, 0.25f), P(-0.075f, 0.25f), P(-0.075f, 0.21f), P(-0.02f, 0.21f) }, 0.08f, 0.1465f, 0f, -1, false);
					else b.Extrude(Star(0f, 0.23f, 0.08f, 0.034f, 8), 0.08f, 0.1465f, 0f, -1, false);
					b.Pop();
				}
				b.Mark(MarkKind.Lantern, V(0f, 0.25f, 0f));
			});
			list.Add(LightsPart.StandingLantern, Facing.Metal, "Fanal", b =>
			{
				// A ship's stern lantern come ashore.
				b.Use(Surface.Metal);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.15f, 0f), P(0.12f, 0.03f), P(0.045f, 0.06f), P(0.035f, 0.12f), P(0.14f, 0.2f), P(0.15f, 0.23f), P(0f, 0.23f) }, 12);
				b.Lathe(V(0f, 0.72f, 0f), new[] { P(0.15f, -0.02f), P(0.235f, 0f), P(0.24f, 0.025f), P(0.17f, 0.11f), P(0.09f, 0.14f), P(0.09f, 0.19f), P(0.12f, 0.2f), P(0.07f, 0.26f), P(0.025f, 0.29f), P(0.035f, 0.32f), P(0f, 0.36f) }, 6, 0f, 360f, 25f);
				for (int i = 0; i < 6 && b.Middling; i++)
				{
					b.Beam(Round(i * 60f, 0.137f, 0.22f), Round(i * 60f, 0.2f, 0.73f), 0.018f, 0.018f, Round(i * 60f, 1f), 0.004f);
					if (b.Fine) b.Beam(Round(i * 60f, 0.17f, 0.48f), Round(i * 60f + 60f, 0.17f, 0.48f), 0.009f, 0.009f, up, 0f);
				}
				b.Use(Swatch.Flame);
				b.Lathe(Vector3.zero, new[] { P(0.12f, 0.23f), P(0.18f, 0.71f) }, 6, 0f, 360f, 10f);
				b.Mark(MarkKind.Lantern, V(0f, 0.48f, 0f), 1.3f);
			});
			list.Add(LightsPart.StandingLantern, Facing.Ice, "Ice Lantern", b =>
			{
				// A bucket of water frozen from the outside in, then emptied: a wall of ice round a candle.
				b.Use(Surface.ClearIce);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.17f, 0f), P(0.165f, 0.12f), P(0.18f, 0.34f), P(0.172f, 0.36f), P(0.12f, 0.355f), P(0.105f, 0.2f), P(0.095f, 0.05f), P(0f, 0.04f) }, 9, 0f, 360f, 20f);
				Candle(b, V(0f, 0.04f, 0f), 0.1f, 0.03f);
				b.Use(Swatch.Flame);
				b.Lathe(V(0f, 0.05f, 0f), new[] { P(0.092f, 0f), P(0.098f, 0.12f) }, 9);
				// Where the ice froze thinnest the light comes through.
				for (int i = 0; i < 5; i++)
				{
					b.Push(Vector3.zero, new Vector3(0f, i * 72f, 0f));
					b.Extrude(new[] { P(0f, 0.07f), P(0.032f, 0.13f), P(0.028f, 0.22f), P(0f, 0.28f), P(-0.028f, 0.22f), P(-0.032f, 0.13f) }, 0.14f, 0.175f, 0f, -1, false);
					b.Pop();
				}
				b.Mark(MarkKind.Lantern, V(0f, 0.22f, 0f), 1f, new Color32(255, 206, 150, 255));
				if (!b.Middling) return;
				b.Use(Surface.Snow);
				b.Drift(-0.26f, -0.24f, 0.25f, 0.27f, -0.015f, 0.075f, 5);
			});
			list.Add(LightsPart.StandingLantern, Facing.Reed, "Naphtha Lantern", b =>
			{
				// A clay beehive on a dish of pitch, holes all over it.
				b.Use(Swatch.Clay);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.15f, 0f), P(0.17f, 0.03f), P(0.15f, 0.05f), P(0.16f, 0.16f), P(0.13f, 0.28f), P(0.07f, 0.35f), P(0.055f, 0.4f), P(0.07f, 0.42f), P(0.045f, 0.42f), P(0.035f, 0.36f) }, 12, 0f, 360f, 55f);
				b.Use(Swatch.Flame);
				for (int row = 0; row < (b.Fine ? 3 : 1); row++)
				{
					float y = 0.11f + row * 0.075f, r = row == 0 ? 0.157f : row == 1 ? 0.153f : 0.131f;
					for (int i = 0; i < (b.Fine ? 9 : 5); i++)
					{
						b.Push(Vector3.zero, new Vector3(0f, i * (b.Fine ? 40f : 72f) + row * 20f, 0f));
						b.Extrude(RoundPoints(0f, y, b.Fine ? 0.017f : 0.03f, 6), r - 0.03f, r + 0.002f, 0f, -1, false);
						b.Pop();
					}
				}
				if (b.Middling) BuiltinPieces.Flame(b, V(0f, 0.38f, 0f), 0.035f, 0.2f);
				b.Mark(MarkKind.Torch, V(0f, 0.48f, 0f));
			});
			list.Add(LightsPart.StandingLantern, Facing.Timber, "Shrine Box", b =>
			{
				// A small gabled house for one candle, open towards the road.
				b.Use(Surface.Timber);
				b.Box(-0.2f, 0f, -0.15f, 0.2f, 0.05f, 0.19f, 0.012f, 0, Faces.None, true);
				b.Box(-0.17f, 0.05f, -0.14f, 0.17f, 0.4f, -0.115f, 0.006f, 1, Faces.None, true);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Box(k * 0.155f - 0.014f, 0.05f, -0.14f, k * 0.155f + 0.014f, 0.38f, 0.14f, 0.008f, 1, Faces.None, true);
					b.Use(Surface.Shingle);
					b.Beam(V(k * 0.26f, 0.33f, 0f), V(k * -0.012f, 0.56f, 0f), 0.44f, 0.03f, V(-k * 0.7f, 1f, 0f), 0.006f);
					b.Use(Surface.Timber);
				}
				if (b.Fine)
				{
					foreach (float z in new[] { 0.13f, -0.14f }) b.Extrude(new[] { P(-0.155f, 0.36f), P(0.155f, 0.36f), P(0f, 0.5f) }, z, z + 0.014f, 0f, 0);
					b.Box(-0.006f, 0.43f, 0.143f, 0.006f, 0.5f, 0.152f);
				}
				Candle(b, V(0f, 0.05f, 0.01f), 0.12f, 0.027f);
				b.Mark(MarkKind.Lantern, V(0f, 0.22f, 0.06f), 0.9f);
			});
			list.Add(LightsPart.StandingLantern, Facing.Marble, "Moon Lantern", b =>
			{
				// Three pale stems hold up a globe under a crescent.
				b.Use(Surface.Gilded);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.11f, 0f), P(0.09f, 0.03f), P(0.03f, 0.05f), P(0f, 0.05f) }, 12);
				for (int i = 0; i < 3; i++) b.Tube(new[] { Round(i * 120f, 0.03f, 0.04f), Round(i * 120f, 0.14f, 0.15f), Round(i * 120f, 0.155f, 0.32f), Round(i * 120f, 0.07f, 0.45f), Round(i * 120f, 0.01f, 0.5f) }, 0.01f, 5);
				if (b.Fine) b.Tube(Arc(V(0f, 0.58f, 0f), 0.06f, 40f, 320f, 12), 0.013f, 5, new[] { 0.3f, 0.6f, 0.9f, 1.1f, 1.25f, 1.3f, 1.3f, 1.3f, 1.25f, 1.1f, 0.9f, 0.6f, 0.3f });
				b.Use(Surface.Glow);
				b.Ball(V(0f, 0.25f, 0f), V(0.1f, 0.1f, 0.1f), 12);
				b.Mark(MarkKind.Magic, V(0f, 0.25f, 0f), 1.1f);
			});
			list.Add(LightsPart.StandingLantern, Facing.Bamboo, "Floor Paper Lantern", b =>
			{
				// Paper on a square frame of thin dark laths.
				b.Use(Swatch.Flame);
				b.Hexa(new[] { V(-0.12f, 0.07f, -0.12f), V(0.12f, 0.07f, -0.12f), V(-0.15f, 0.56f, -0.15f), V(0.15f, 0.56f, -0.15f), V(-0.12f, 0.07f, 0.12f), V(0.12f, 0.07f, 0.12f), V(-0.15f, 0.56f, 0.15f), V(0.15f, 0.56f, 0.15f) }, 0f);
				b.Use(Swatch.Soot);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					float x = i % 3 == 0 ? -1f : 1f, z = i < 2 ? -1f : 1f;
					b.Beam(V(x * 0.115f, 0f, z * 0.115f), V(x * 0.158f, 0.6f, z * 0.158f), 0.02f, 0.02f, V(0f, 0f, 1f), 0.004f);
					if (!b.Fine) continue;
					b.Push(Vector3.zero, new Vector3(0f, i * 90f, 0f));
					b.Box(-0.135f, 0.06f, 0.115f, 0.135f, 0.078f, 0.133f, 0.003f);
					b.Box(-0.165f, 0.55f, 0.143f, 0.165f, 0.568f, 0.161f, 0.003f);
					b.Box(-0.14f, 0.3f, 0.132f, 0.14f, 0.308f, 0.142f);
					b.Beam(V(0f, 0.07f, 0.123f), V(0f, 0.56f, 0.152f), 0.008f, 0.008f, V(0f, 0f, 1f), 0f);
					b.Pop();
				}
				b.Mark(MarkKind.Lantern, V(0f, 0.32f, 0f), 1.1f, new Color32(255, 196, 130, 255));
			});

			list.Add(LightsPart.Nodule, Facing.Any, "Nodule Lamp", b =>
			{
				// A nodule split and hollow, a chip of cold light inside.
				b.Use(Surface.Obsidian);
				b.Lathe(V(0f, 0.17f, 0f), new[] { P(0f, -0.16f), P(0.1f, -0.13f), P(0.16f, -0.03f), P(0.155f, 0.06f), P(0.1f, 0.13f), P(0f, 0.16f) }, 10, 55f, 305f, 50f);
				b.Use(Surface.Crystal);
				b.Lathe(V(0f, 0.17f, 0f), new[] { P(0f, 0.14f), P(0.085f, 0.11f), P(0.13f, 0.05f), P(0.135f, -0.03f), P(0.085f, -0.11f), P(0f, -0.14f) }, 10, 55f, 305f, 20f);
				var shell = new[] { P(0f, -0.16f), P(0.1f, -0.13f), P(0.16f, -0.03f), P(0.155f, 0.06f), P(0.1f, 0.13f), P(0f, 0.16f) };
				var hollow = new[] { P(0f, -0.14f), P(0.085f, -0.11f), P(0.135f, -0.03f), P(0.13f, 0.05f), P(0.085f, 0.11f), P(0f, 0.14f) };
				Jamb(b, V(0f, 0.17f, 0f), 55f, shell, hollow, true);
				Jamb(b, V(0f, 0.17f, 0f), 305f, shell, hollow, false);
				b.Use(Surface.Glow);
				b.Boulder(V(0f, 0.14f, 0f), V(0.05f, 0.07f, 0.045f), 0.4f, 3);
				b.Mark(MarkKind.Magic, V(0f, 0.18f, 0.05f), 0.9f, new Color32(130, 255, 170, 255));
			});

			list.Add(LightsPart.HornBole, Facing.Any, "Horn Bole", b =>
			{
				Bole(b, 0f);
				b.Use(Surface.Carved);
				for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.17f, -0.2f, 0.02f), V(k * 0.17f, -0.045f, 0.2f), 0.06f, 0.05f, V(0f, 1f, -1f), 0.01f);
			});
			list.Add(LightsPart.HornBole, Facing.Stone, "Horn Bole Pillar", b =>
			{
				b.SolidBetween(-0.27f, 0f, -0.2f, 0.27f, 1.6f, 0.2f);
				Slabs(b, 0.32f, 0.27f, 0f, 1.06f, b.Fine ? 9 : b.Middling ? 6 : 1, Surface.StoneTrim);
				b.Push(V(0f, 1.1f, -0.14f));
				Bole(b, 0.02f);
				b.Pop();
			});
			list.Add(LightsPart.StreetHead, Facing.Any, "Street Lamp Head", b =>
			{
				// Four tall panes that widen upward under a ventilated roof.
				b.Use(Surface.Metal);
				b.Lathe(Vector3.zero, new[] { P(0f, 0f), P(0.06f, 0f), P(0.05f, 0.05f), P(0.1f, 0.09f), P(0f, 0.09f) }, 10);
				b.Box(-0.115f, 0.085f, -0.115f, 0.115f, 0.115f, 0.115f, 0.008f);
				b.Box(-0.215f, 0.56f, -0.215f, 0.215f, 0.59f, 0.215f, 0.01f);
				b.Hexa(new[] { V(-0.2f, 0.59f, -0.2f), V(0.2f, 0.59f, -0.2f), V(-0.07f, 0.71f, -0.07f), V(0.07f, 0.71f, -0.07f), V(-0.2f, 0.59f, 0.2f), V(0.2f, 0.59f, 0.2f), V(-0.07f, 0.71f, 0.07f), V(0.07f, 0.71f, 0.07f) }, 0.01f);
				b.Lathe(V(0f, 0.7f, 0f), new[] { P(0.06f, 0f), P(0.06f, 0.05f), P(0.09f, 0.055f), P(0.04f, 0.1f), P(0.018f, 0.12f), P(0.03f, 0.15f), P(0f, 0.2f) }, 10);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					float x = i % 3 == 0 ? -1f : 1f, z = i < 2 ? -1f : 1f;
					b.Beam(V(x * 0.1f, 0.11f, z * 0.1f), V(x * 0.19f, 0.57f, z * 0.19f), 0.018f, 0.018f, V(0f, 0f, 1f), 0.004f);
				}
				b.Use(Swatch.Flame);
				b.Hexa(new[] { V(-0.093f, 0.115f, -0.093f), V(0.093f, 0.115f, -0.093f), V(-0.18f, 0.56f, -0.18f), V(0.18f, 0.56f, -0.18f), V(-0.093f, 0.115f, 0.093f), V(0.093f, 0.115f, 0.093f), V(-0.18f, 0.56f, 0.18f), V(0.18f, 0.56f, 0.18f) }, 0f, -1, Faces.Ends);
				b.Mark(MarkKind.Lantern, V(0f, 0.33f, 0f), 1.4f);
			});
		}

		/// <summary>An outline round a point in x and y.</summary>
		private static List<Vector2> RoundPoints(float x, float y, float radius, int count)
		{
			var points = new List<Vector2>();
			for (int i = 0; i < count; i++)
			{
				StructureMath.SinCos(360f * i / count, out float s, out float c);
				points.Add(P(x + s * radius, y + c * radius));
			}
			return points;
		}

		/// <summary>A star's outline.</summary>
		private static List<Vector2> Star(float x, float y, float outer, float inner, int tips)
		{
			var points = new List<Vector2>();
			for (int i = 0; i < tips * 2; i++)
			{
				StructureMath.SinCos(180f * i / tips, out float s, out float c);
				float r = (i & 1) == 0 ? outer : inner;
				points.Add(P(x + s * r, y + c * r));
			}
			return points;
		}

		/// <summary>Flagstones set up as a box, a lamp in it, and a frame with panes scraped from horn before it.</summary>
		private static void Bole(PieceBuilder b, float back)
		{
			b.Use(Surface.Carved);
			b.Box(-0.27f, -0.05f, 0f, 0.27f, 0f, 0.3f, 0.012f, 0);
			b.Box(-0.3f, 0.42f, 0f, 0.3f, 0.48f, 0.33f, 0.015f, 0);
			b.Box(-0.25f, 0f, 0f, -0.195f, 0.42f, 0.27f, 0.01f, 1);
			b.Box(0.195f, 0f, 0f, 0.25f, 0.42f, 0.27f, 0.01f, 1);
			b.Box(-0.2f, 0f, 0f, 0.2f, 0.42f, 0.03f + back, 0f, 1);
			b.Use(Swatch.Flame);
			b.Box(-0.165f, 0.035f, 0.2f, 0.165f, 0.385f, 0.215f);
			b.Mark(MarkKind.Lantern, V(0f, 0.2f, 0.32f));
			if (!b.Middling) return;
			b.Use(Surface.Timber);
			foreach (float x in new[] { -0.18f, 0f, 0.18f }) b.Box(x - 0.016f, 0.005f, 0.205f, x + 0.016f, 0.415f, 0.24f, 0.004f, 1);
			foreach (float y in new[] { 0.02f, 0.21f, 0.4f }) b.Box(-0.18f, y - 0.015f, 0.205f, 0.18f, y + 0.015f, 0.238f, 0.004f, 0);
			if (!b.Fine) return;
			b.Use(Swatch.Iron);
			foreach (float y in new[] { 0.09f, 0.33f }) b.Box(-0.2f, y - 0.013f, 0.238f, -0.1f, y + 0.013f, 0.245f, 0.002f);
			b.Tube(PieceBuilder.Arc(V(0.18f, 0.2f, 0.25f), 0.02f, 0f, 360f, 8), 0.004f, 4, null, false);
		}
	}
}
