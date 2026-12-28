using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Boats one or a few people handle. Each lies with its bow to +x and its waterline at y = 0.</summary>
	internal static partial class ShipsParts
	{
		internal static readonly ShipLines Rowboat = new ShipLines
		{
			Length = 4.5f, Beam = 1.55f, Depth = 0.62f, Draft = 0.17f, BowRise = 0.26f, SternRise = 0.10f, SheerPower = 2.2f, BowRake = 0.45f, SternRake = 0.14f, SternCurve = 1f,
			BowFull = 2.1f, SternFull = 2.8f, Transom = 0.58f, Round = 2.3f, EndRound = 1.25f, Stem = 0.03f,
		};

		internal static readonly ShipLines Canoe = new ShipLines
		{
			Length = 5.2f, Beam = 0.88f, Depth = 0.40f, Draft = 0.10f, BowRise = 0.30f, SternRise = 0.30f, SheerPower = 5f, BowRake = 0.32f, SternRake = 0.32f, BowCurve = 3f, SternCurve = 3f,
			BowFull = 2f, SternFull = 2f, Round = 3f, EndRound = 1.3f, Stem = 0.02f,
		};

		internal static readonly ShipLines Dugout = new ShipLines
		{
			Length = 7.4f, Beam = 0.82f, Depth = 0.58f, Draft = 0.24f, BowRise = 0.42f, SternRise = 0.34f, SheerPower = 4f, BowRake = 0.9f, SternRake = 0.7f, BowCurve = 1.5f, SternCurve = 1.5f,
			BowFull = 2.6f, SternFull = 2.6f, Round = 2.4f, EndRound = 1.6f, Stem = 0.06f,
		};

		internal static readonly ShipLines Punt = new ShipLines
		{
			Length = 7.6f, Beam = 1.3f, Depth = 0.42f, Draft = 0.11f, BowRocker = 0.34f, SternRocker = 0.30f, BowRise = 0.10f, SternRise = 0.08f, SheerPower = 2f, BowRake = 0.35f, SternRake = 0.3f, BowCurve = 1f, SternCurve = 1f,
			BowFull = 3f, SternFull = 3f, Transom = 0.72f, Blunt = 0.62f, Frame = new[] { V2(0f, 0f), V2(0.86f, 0.02f), V2(1f, 1f) },
		};

		internal static readonly ShipLines Fishing = new ShipLines
		{
			Length = 9.8f, Beam = 3.3f, Depth = 1.75f, Draft = 0.72f, BowRise = 0.75f, SternRise = 0.32f, SheerPower = 2.2f, BowRake = 0.55f, SternRake = 0.35f, BowCurve = 1.6f, SternCurve = 1f, SternRocker = 0.2f,
			BowFull = 2.4f, SternFull = 3f, Transom = 0.6f, Round = 2.6f, EndRound = 1.3f, Stem = 0.06f,
		};

		internal static readonly ShipLines Barge = new ShipLines
		{
			Length = 17f, Beam = 4.7f, Depth = 1.75f, Draft = 0.5f, BowRise = 0.35f, SternRise = 0.25f, SheerPower = 3f, BowRocker = 0.7f, SternRocker = 0.6f, BowRake = 1.4f, SternRake = 0.9f, BowCurve = 1.2f, SternCurve = 1.2f,
			BowFull = 5f, SternFull = 5f, Transom = 0.62f, Blunt = 0.5f, Stem = 0.08f, Frame = new[] { V2(0f, 0f), V2(0.88f, 0f), V2(0.98f, 0.2f), V2(1f, 1f) },
		};

		internal const float FishingDeck = 0.32f, FishingFore = 0.92f, BargeDeck = 0.95f, BargeHold = 0.06f, FerryDeck = 0.5f;

		private static void AddBoats(List<BuiltinPiece> list)
		{
			list.Add(ShipsPart.RowboatHull, Facing.Any, "Rowboat Hull", RowboatHull).Ruin = RowboatWreck;
			list.Add(ShipsPart.CanoeHull, Facing.Any, "Canoe Hull", CanoeHull);
			list.Add(ShipsPart.DugoutHull, Facing.Any, "Dugout Hull", DugoutHull);
			list.Add(ShipsPart.Outrigger, Facing.Any, "Outrigger", Outrigger);
			list.Add(ShipsPart.CoracleHull, Facing.Any, "Coracle Hull", CoracleHull);
			list.Add(ShipsPart.PuntHull, Facing.Any, "Punt Hull", PuntHull);
			list.Add(ShipsPart.RaftHull, Facing.Any, "Raft Hull", RaftHull);
			list.Add(ShipsPart.ReedHull, Facing.Any, "Reed Hull", ReedHull);
			list.Add(ShipsPart.FishingHull, Facing.Any, "Fishing Hull", FishingHull).Ruin = b => Skeleton(b, Fishing, 11, 23, 0.75f, 14f, FishingDeck, Surface.Planks);
			list.Add(ShipsPart.BargeHull, Facing.Any, "Barge Hull", BargeHull).Ruin = b => Skeleton(b, Barge, 8, 31, 1.2f, 6f, -0.5f, Surface.Tarred);
			list.Add(ShipsPart.FerryHull, Facing.Any, "Ferry Hull", FerryHull);
			list.Add(ShipsPart.DeckHouse, Facing.Any, "Deck House", DeckHouse);
			list.Add(ShipsPart.Paddle, Facing.Any, "Paddle", Paddle);
			list.Add(ShipsPart.TiltFrame, Facing.Any, "Tilt Frame", TiltFrame);
		}

		private static void RowboatHull(PieceBuilder b)
		{
			ShipLines l = Rowboat;
			Shipwright.Skin(b, l, 7, 0.018f, 0.022f, k => k == 6 ? Surface.Paint : Surface.Planks, Surface.Planks, 16);
			Shipwright.Transom(b, l, Surface.Planks, 0.035f);
			Shipwright.Backbone(b, l, 0.05f, 0.045f, 0.06f, 0f);
			Shipwright.Rail(b, l, 0.985f, 0.055f, 0.045f, 0f, 0.01f, -1f, 1f, 16);
			Shipwright.Ribs(b, l, -1.75f, 1.6f, 0.42f, 0.035f, 0.028f, 0.022f, 0.97f);
			b.Use(Surface.Planks);
			// Bottom boards over the bilge: feet, and the water outside, stay below them.
			Shipwright.Deck(b, l, -2.12f, 1.85f, 0.035f, 0.02f, Surface.Planks, false, default, 0.015f, 0.5f);
			b.Use(Surface.Timber);
			Shipwright.Thwart(b, l, -1.75f, 0.24f, 0.46f, 0.03f);
			Shipwright.Thwart(b, l, -0.45f, 0.24f, 0.24f, 0.035f);
			Shipwright.Thwart(b, l, 0.72f, 0.26f, 0.24f, 0.035f);
			if (b.Fine)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					// Knees that tie the thwarts to the sides, and the rowlocks.
					foreach (float x in new[] { -0.45f, 0.72f })
					{
						b.Use(Surface.Timber);
						float z = l.HalfAt(x, 0.30f) - 0.03f;
						b.Beam(V(x, 0.25f, side * (z - 0.22f)), V(x, 0.42f, side * (l.SheerAt(x).z - 0.04f)), 0.035f, 0.05f, Up, 0.008f);
						b.Use(Swatch.Iron);
						Vector3 rail = l.SheerAt(x - 0.3f);
						b.Round(V(x - 0.3f, rail.y, side * rail.z), V(x - 0.3f, rail.y + 0.07f, side * rail.z), 0.012f, 0.012f, 5);
						for (int k = -1; k <= 1; k += 2) b.Tube(new[] { V(x - 0.3f, rail.y + 0.06f, side * rail.z), V(x - 0.3f + k * 0.045f, rail.y + 0.09f, side * rail.z), V(x - 0.3f + k * 0.045f, rail.y + 0.15f, side * rail.z) }, 0.01f, 4);
					}
				}
				b.Use(Swatch.Iron);
				b.Round(V(2.06f, 0.42f, -0.03f), V(2.06f, 0.42f, 0.03f), 0.04f, 0.04f, 8);
			}
			b.SolidBetween(-1.9f, -0.17f, -0.5f, 1.5f, 0.05f, 0.5f);
			Shipwright.SideSolid(b, l, -0.1f, 0.5f, 0.35f, 5, 0.1f);
		}

		private static void RowboatWreck(PieceBuilder b) => Skeleton(b, Rowboat, 7, 5, 0.42f, 20f, -2f, Surface.Planks, 0.022f, 0.05f);

		/// <summary>
		/// A hull that has lain on the shore for years: heeled over, planks gone from the top down, frames bare, sand inside.
		/// </summary>
		/// <param name="deck">The height of a deck of which some planks are left; below the keel for none.</param>
		private static void Skeleton(PieceBuilder b, ShipLines l, int strakes, int seed, float spacing, float heel, float deck, Surface planks, float thick = 0.05f, float keel = 0.13f)
		{
			// So deep in the sand that the keel is just covered, turned about the keel.
			b.Push(V(0f, 0.02f), V(heel, 0f, 2f));
			Shipwright.Torn(b, l, strakes, thick, (t, s, side) => 1.08f - s * (side == 0 ? 0.62f : 1.05f) - 0.22f * t * t, planks, 20, seed);
			Shipwright.Backbone(b, l, keel, keel * 0.85f, 0f, 0f);
			if (b.Middling)
			{
				b.Use(Surface.Timber);
				float reach = l.Length * 0.5f - Math.Max(l.BowRake, l.SternRake) * 0.8f - 0.1f;
				int ribs = (int)(reach * 2f / spacing);
				for (int i = 0; i <= ribs; i++)
				{
					float left = b.Random.Between(0.4f, 1f), right = b.Random.Between(0.55f, 1f);
					if (b.Random.Chance(0.12f)) continue;
					float x = -reach + i * spacing;
					Shipwright.Rib(b, l, l.Station(x, l.SheerAt(x).y - 0.05f), keel * 0.7f, keel * 0.75f, thick, left, right, b.Fine ? 6 : 3);
				}
				if (deck > -l.Draft)
				{
					int beams = (int)(l.Length / 1.6f);
					for (int i = 1; i < beams; i++)
					{
						float x = -l.Length * 0.5f + i * 1.6f;
						if (b.Random.Chance(0.35f)) continue;
						float half = l.HalfAt(x, deck) - thick;
						if (half < 0.4f) continue;
						b.Use(Surface.Timber);
						b.Box(x - 0.07f, deck - 0.18f, -half, x + 0.07f, deck - 0.04f, half, 0.015f, 2);
						b.Use(Surface.Planks);
						for (int k = 0; k < 3; k++)
						{
							if (b.Random.Chance(0.4f)) continue;
							float z = b.Random.Between(-half + 0.2f, half - 0.2f);
							b.Box(x - 0.1f, deck - 0.04f, z - 0.1f, x + b.Random.Between(0.6f, 1.7f), deck, z + 0.1f, 0.01f, 0);
						}
					}
				}
			}
			float wide = l.Beam * 0.3f;
			b.SolidBetween(-l.Length * 0.38f, -l.Draft, -wide, l.Length * 0.38f, -l.Draft + l.Depth * 0.3f, wide);
			// Whoever comes near walks round its sides.
			Shipwright.SideSolid(b, l, -l.Draft + l.Depth * 0.1f, -l.Draft + l.Depth * 0.95f, -l.Draft + l.Depth * 0.55f, 9, 0.2f);
			Shipwright.SideSolid(b, l, -l.Draft + l.Depth * 0.6f, -l.Draft + l.Depth * 0.95f, -l.Draft + l.Depth * 0.8f, 9, 0.2f);
			if (l.Transom > 0f) b.SolidBetween(l.At(-1f, 0.6f).x - 0.15f, -l.Draft, -l.Half(-1f), l.At(-1f, 0.6f).x + 0.25f, l.Sheer(-1f), l.Half(-1f));
			for (int end = -1; end <= 1; end += 2)
			{
				// The stems stand bare.
				for (int i = 0; i < 4; i++)
				{
					Vector3 low = l.At(end, i * 0.25f), high = l.At(end, i * 0.25f + 0.25f);
					b.SolidBetween(Math.Min(low.x, high.x) - 0.12f, low.y, -0.16f, Math.Max(low.x, high.x) + 0.12f, high.y, 0.16f);
				}
			}
			b.Pop();
			b.Use(Surface.Earth);
			b.Drift(-l.Length * 0.33f, -l.Beam * 0.62f, l.Length * 0.2f, l.Beam * 0.34f, -l.Draft + l.Depth * 0.1f, l.Depth * 0.26f, 7);
			b.Drift(l.Length * 0.05f, -l.Beam * 0.5f, l.Length * 0.48f, l.Beam * 0.6f, -l.Draft + l.Depth * 0.06f, l.Depth * 0.2f, 6);
		}

		/// <summary>Bark or hide sewn over split ribs.</summary>
		private static void CanoeHull(PieceBuilder b)
		{
			ShipLines l = Canoe;
			Shipwright.Skin(b, l, 6, 0f, 0.012f, k => Surface.Hide, Surface.Wattle, 20);
			Shipwright.Rail(b, l, 1f, 0.05f, 0.035f, 0f, 0f, -0.99f, 0.99f, 20);
			Shipwright.Ribs(b, l, -2.1f, 2.1f, 0.26f, 0.05f, 0.012f, 0.012f, 0.98f);
			Shipwright.Deck(b, l, -2.35f, 2.35f, 0.03f, 0.01f, Surface.Wattle, false, default, 0.008f, 0.4f);
			b.Use(Surface.Timber);
			foreach (float x in new[] { -1.6f, -0.55f, 0.55f, 1.6f })
			{
				Vector3 rail = l.SheerAt(x);
				b.Round(V(x, rail.y - 0.02f, -rail.z), V(x, rail.y - 0.02f, rail.z), 0.02f, 0.02f, 5);
			}
			if (b.Fine)
			{
				b.Use(Surface.Rope);
				for (int side = -1; side <= 1; side += 2)
				{
					for (int i = 0; i < 17; i++)
					{
						Vector3 p = l.SheerAt(-2.2f + i * 0.275f);
						b.Box(p.x - 0.03f, p.y - 0.045f, side * p.z - 0.032f, p.x + 0.03f, p.y + 0.024f, side * p.z + 0.032f, 0.006f, 1);
					}
				}
			}
			b.SolidBetween(-1.9f, -0.1f, -0.32f, 1.9f, 0.3f, 0.32f);
		}

		/// <summary>A blade 1.5 m long that lies along x.</summary>
		private static void Paddle(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(V(-0.75f, 0.02f), V(0.3f, 0.02f), 0.017f, 0.015f, 6);
			b.Round(V(-0.75f, 0.02f, -0.05f), V(-0.75f, 0.02f, 0.05f), 0.018f, 0.018f, 6);
			Blade(b, V(0.28f, 0.02f), V(0.78f, 0.02f), V(0f, 0f, 1f), 0.95f);
		}

		/// <summary>One log, hollowed with fire and adze.</summary>
		private static void DugoutHull(PieceBuilder b)
		{
			ShipLines l = Dugout;
			Shipwright.Skin(b, l, 7, 0f, 0.055f, k => Surface.Timber, Surface.Timber, 20);
			Shipwright.Rail(b, l, 1f, 0.085f, 0.04f, -0.025f, 0f, -0.99f, 0.99f, 20);
			b.Use(Surface.Timber);
			foreach (float x in new[] { -2.1f, -0.9f, 0.9f, 2.1f }) Shipwright.Thwart(b, l, x, 0.24f, 0.2f, 0.04f, 0.04f);
			Shipwright.Deck(b, l, -3.0f, 2.9f, 0.03f, 0.02f, Surface.Timber, false, default, 0.05f, 0.5f);
			// The solid ends, one drawn out into a beak.
			for (int k = -1; k <= 1; k += 2)
			{
				Vector3 tip = l.At(k, 1f);
				tip.x = Math.Abs(tip.x);
				b.Push(Vector3.zero, V(0f, k < 0 ? 180f : 0f, 0f));
				b.Hexa(new[] { V(tip.x - 0.75f, tip.y - 0.22f, -0.16f), V(tip.x + 0.22f, tip.y - 0.10f, -0.04f), V(tip.x - 0.75f, tip.y - 0.10f, -0.17f), V(tip.x + 0.22f, tip.y + 0.06f, -0.05f), V(tip.x - 0.75f, tip.y - 0.22f, 0.16f), V(tip.x + 0.22f, tip.y - 0.10f, 0.04f), V(tip.x - 0.75f, tip.y - 0.10f, 0.17f), V(tip.x + 0.22f, tip.y + 0.06f, 0.05f) }, 0.02f, 0);
				b.Pop();
			}
			b.SolidBetween(-3f, -0.24f, -0.34f, 3f, 0.34f, 0.34f);
		}

		/// <summary>A float 2.1 m off on +z and the two poles that hold it, lashed across a dugout's rails.</summary>
		private static void Outrigger(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Tube(PieceBuilder.Smooth(new[] { V(-2.3f, 0.02f, 2.1f), V(-1.2f, -0.04f, 2.1f), V(1.4f, -0.04f, 2.1f), V(2.3f, 0.02f, 2.1f), V(2.7f, 0.16f, 2.1f) }, b.Fine ? 4 : 2), 0.13f, 9, null);
			foreach (float x in new[] { -1.4f, 1.4f })
			{
				b.Use(Surface.Bamboo);
				b.Tube(PieceBuilder.Smooth(new[] { V(x, 0.40f, -0.5f), V(x, 0.42f, 0.4f), V(x, 0.46f, 1.3f), V(x, 0.30f, 1.95f), V(x, 0.12f, 2.12f) }, b.Fine ? 3 : 1), 0.045f, 7);
				if (!b.Middling) continue;
				b.Use(Surface.Rope);
				foreach (float z in new[] { -0.36f, 0.36f }) b.Box(x - 0.07f, 0.33f, z - 0.06f, x + 0.07f, 0.47f, z + 0.06f, 0.02f, 1);
				b.Box(x - 0.06f, -0.06f, 2.0f, x + 0.06f, 0.2f, 2.22f, 0.03f, 1);
			}
		}

		private static void CoracleHull(PieceBuilder b)
		{
			b.Push(Vector3.zero, default, V(1f, 1f, 0.82f));
			b.Use(Surface.Hide);
			b.Lathe(Vector3.zero, new[] { V2(0f, -0.12f), V2(0.45f, -0.10f), V2(0.66f, 0f), V2(0.76f, 0.16f), V2(0.77f, 0.36f) }, 18, 0f, 360f, 70f);
			b.Use(Surface.Wattle);
			b.Lathe(Vector3.zero, new[] { V2(0.73f, 0.36f), V2(0.72f, 0.16f), V2(0.64f, 0.035f), V2(0.42f, 0.03f), V2(0f, 0.03f) }, 18, 0f, 360f, 70f);
			b.Use(Surface.Rope);
			var rim = new List<Vector3>();
			int steps = b.Fine ? 20 : 10;
			for (int i = 0; i <= steps; i++) rim.Add(V((float)Math.Sin(Tau * i / steps) * 0.75f, 0.37f, (float)Math.Cos(Tau * i / steps) * 0.75f));
			b.Tube(rim, 0.032f, 6, null, false);
			b.Use(Surface.Planks);
			b.Box(-0.16f, 0.22f, -0.73f, 0.16f, 0.25f, 0.73f, 0.01f, 2);
			b.Pop();
			b.SolidBetween(-0.6f, -0.12f, -0.5f, 0.6f, 0.36f, 0.5f);
		}

		private static void PuntHull(PieceBuilder b)
		{
			ShipLines l = Punt;
			Shipwright.Skin(b, l, 6, 0f, 0.03f, k => k < 3 ? Surface.Tarred : Surface.Planks, Surface.Planks, 14);
			Shipwright.Transom(b, l, Surface.Planks, 0.05f, 6);
			Shipwright.Transom(b, l, Surface.Planks, 0.05f, 6, true);
			Shipwright.Rail(b, l, 0.985f, 0.07f, 0.05f, 0f, 0.01f, -1f, 1f, 12);
			b.Use(Surface.Planks);
			// The till: a covered end to stand on with the pole.
			for (int k = 0; k < 2; k++)
			{
				float x0 = k == 0 ? -3.6f : 2.9f, x1 = k == 0 ? -2.5f : 3.5f;
				Shipwright.Deck(b, l, x0, x1, 0.27f, 0.03f, Surface.Planks, false, default, 0.03f, 0.6f);
				b.Use(Surface.Planks);
				float x = k == 0 ? x1 : x0, h = l.HalfAt(x, 0.1f) - 0.03f;
				if (k == 0) b.Quad(V(x, 0.03f, -h), V(x, 0.27f, -h), V(x, 0.27f, h), V(x, 0.03f, h), 2);
				else b.Quad(V(x, 0.03f, h), V(x, 0.27f, h), V(x, 0.27f, -h), V(x, 0.03f, -h), 2);
			}
			Shipwright.Deck(b, l, -2.5f, 2.9f, 0.035f, 0.02f, Surface.Planks, false, default, 0.025f, 0.9f);
			b.Use(Surface.Timber);
			foreach (float x in new[] { -1.2f, 0.4f, 1.8f }) Shipwright.Thwart(b, l, x, 0.21f, 0.24f, 0.035f);
			for (int i = 0; i < 9 && b.Fine; i++) b.Box(-2.3f + i * 0.6f, 0.02f, -0.56f, -2.25f + i * 0.6f, 0.06f, 0.56f, 0.008f, 2);
			b.SolidBetween(-3.3f, -0.1f, -0.6f, 3.2f, 0.27f, 0.6f);
		}

		/// <summary>Nine logs lashed to three cross-beams, 5.4 by 3.2 m.</summary>
		private static void RaftHull(PieceBuilder b)
		{
			for (int i = 0; i < 9; i++)
			{
				float z = -1.42f + i * 0.355f, r = b.Random.Between(0.155f, 0.185f), end = b.Random.Between(-0.25f, 0.25f);
				b.Use(Surface.Timber);
				b.Round(V(-2.6f + end, 0.03f, z), V(2.6f + end, 0.03f + b.Random.Between(-0.02f, 0.02f), z), r, r * b.Random.Between(0.85f, 1f), 9);
			}
			foreach (float x in new[] { -1.9f, 0f, 1.9f })
			{
				b.Use(Surface.Timber);
				b.Round(V(x, 0.26f, -1.72f), V(x, 0.26f, 1.72f), 0.075f, 0.07f, 7);
				if (!b.Fine) continue;
				b.Use(Surface.Rope);
				for (int i = 0; i < 9; i++)
				{
					float z = -1.42f + i * 0.355f;
					for (int k = -1; k <= 1; k += 2) b.Beam(V(x + k * 0.10f, 0.14f, z + 0.15f), V(x + k * 0.02f, 0.345f, z), 0.03f, 0.03f, V(1f, 0f, 0f), 0f);
					for (int k = -1; k <= 1; k += 2) b.Beam(V(x + k * 0.02f, 0.345f, z), V(x - k * 0.10f, 0.14f, z - 0.15f), 0.03f, 0.03f, V(1f, 0f, 0f), 0f);
				}
			}
			b.Use(Surface.Planks);
			for (int i = 0; i < 7; i++) b.Worn(-1.65f, 0.33f, -1.1f + i * 0.32f, 1.65f, 0.365f, -0.8f + i * 0.32f, 0.015f, 0.006f, 0);
			b.SolidBetween(-2.6f, -0.15f, -1.6f, 2.6f, 0.2f, 1.6f);
			b.SolidBetween(-1.7f, 0.2f, -1.12f, 1.7f, 0.365f, 1.12f);
		}

		/// <summary>Bundles of reed bound with rope, both ends drawn up into horns.</summary>
		private static void ReedHull(PieceBuilder b)
		{
			int steps = b.Fine ? 5 : 2;
			List<Vector3> Bundle(float z, float y) => PieceBuilder.Smooth(new[] { V(-3.7f, 1.15f + y, z * 0.05f), V(-3.2f, 0.42f + y, z * 0.35f), V(-2.0f, 0.0f + y, z * 0.85f), V(0f, -0.07f + y, z), V(2.0f, 0.0f + y, z * 0.85f), V(3.3f, 0.5f + y, z * 0.35f), V(3.75f, 1.35f + y, z * 0.05f) }, steps);
			void Bound(List<Vector3> path, float r, float ends)
			{
				var sizes = new List<float>();
				for (int i = 0; i < path.Count; i++)
				{
					float t = i / (path.Count - 1f) * 2f - 1f;
					sizes.Add(r * (ends + (1f - ends) * (1f - t * t * t * t)) * (b.Fine && i % 2 == 0 ? 0.965f : 1f));
				}
				b.Use(Surface.Reed);
				b.Tube(path, 1f, 12, sizes);
				if (!b.Fine) return;
				b.Use(Surface.Rope);
				for (int i = 2; i < path.Count - 1; i += 2)
				{
					Vector3 along = StructureMath.Unit(path[i + 1] - path[i - 1]) * 0.03f;
					b.Round(path[i] - along, path[i] + along, sizes[i] + 0.022f, sizes[i] + 0.022f, 10, true, true);
				}
			}
			Bound(Bundle(-0.36f, 0.06f), 0.36f, 0.22f);
			Bound(Bundle(0.36f, 0.06f), 0.36f, 0.22f);
			Bound(Bundle(-0.74f, 0.38f), 0.14f, 0.3f);
			Bound(Bundle(0.74f, 0.38f), 0.14f, 0.3f);
			b.Use(Surface.Wattle);
			b.Box(-1.5f, 0.32f, -0.55f, 1.5f, 0.37f, 0.55f, 0.01f, 0);
			b.SolidBetween(-2.6f, -0.3f, -0.8f, 2.6f, 0.37f, 0.8f);
		}

		private static void FishingHull(PieceBuilder b)
		{
			ShipLines l = Fishing;
			Shipwright.Skin(b, l, 11, 0.03f, 0.05f, k => k == 10 ? Surface.Paint : k < 5 ? Surface.Tarred : Surface.Planks, Surface.Planks, 18);
			Shipwright.Transom(b, l, Surface.Planks);
			Shipwright.Backbone(b, l, 0.11f, 0.09f, 0.18f, 0f);
			Shipwright.Rail(b, l, 0.985f, 0.14f, 0.07f, 0f, 0.03f, -1f, 1f, 18);
			Shipwright.Rail(b, l, 0.82f, 0.07f, 0.09f, 0.04f, 0f, -1f, 1f, 18);
			Shipwright.Ribs(b, l, -4.2f, 2.2f, 0.7f, 0.07f, 0.07f, 0.05f, 0.97f);
			Shipwright.Deck(b, l, -4.6f, 2.5f, FishingDeck, 0.05f, Surface.Planks, false, default, 0.05f, 0.9f);
			Shipwright.Deck(b, l, 2.45f, 4.6f, FishingFore, 0.05f, Surface.Planks, false, default, 0.05f, 0.6f);
			float half = l.HalfAt(2.5f, 0.6f) - 0.05f;
			Shipwright.Bulkhead(b, 2.5f, FishingDeck, FishingFore, l.HalfAt(2.5f, FishingDeck) - 0.05f, l.HalfAt(2.5f, FishingFore) - 0.05f, 0f);
			b.Use(Surface.Timber);
			b.Box(2.38f, FishingFore - 0.06f, -half - 0.05f, 2.55f, FishingFore + 0.03f, half + 0.05f, 0.015f, 2);
			// The hatch to the cuddy under the foredeck, and two steps up to it.
			b.Use(Swatch.Soot);
			b.Box(2.44f, FishingDeck + 0.05f, -0.28f, 2.455f, FishingFore - 0.08f, 0.28f);
			b.Use(Surface.Timber);
			for (int i = 0; i < 2; i++) b.Box(2.5f - 0.36f * (2 - i), FishingDeck, 0.42f, 2.46f - 0.36f * (1 - i), FishingDeck + 0.2f * (i + 1), 1.05f, 0.012f, 2);
			b.SolidBetween(1.78f, FishingDeck - 0.1f, 0.42f, 2.46f, FishingDeck + 0.2f, 1.05f);
			b.SolidBetween(2.14f, FishingDeck, 0.42f, 2.46f, FishingDeck + 0.4f, 1.05f);
			Shipwright.Thwart(b, l, -3.95f, 0.78f, 0.36f, 0.05f, 0.05f);
			// Bitts for the anchor rope.
			for (int k = -1; k <= 1; k += 2) b.Box(3.3f, FishingFore - 0.1f, k * 0.16f - 0.06f, 3.42f, FishingFore + 0.42f, k * 0.16f + 0.06f, 0.02f, 1);
			b.Round(V(3.36f, FishingFore + 0.26f, -0.42f), V(3.36f, FishingFore + 0.26f, 0.42f), 0.055f, 0.055f, 7);
			Shipwright.DeckSolid(b, l, -4.6f, 2.5f, FishingDeck, 0.7f);
			Shipwright.DeckSolid(b, l, 2.5f, 4.5f, FishingFore, 1.1f, default, 0.7f);
			Shipwright.SideSolid(b, l, 0f, 1f, 0.8f, 8, 0.14f, -1f, 1f, t => l.Sheer(t));
			float stern = l.At(-1f, 0.9f).x;
			b.SolidBetween(stern - 0.05f, 0f, -1f, stern + 0.12f, l.Sheer(-1f), 1f);
		}

		private static void BargeHull(PieceBuilder b)
		{
			ShipLines l = Barge;
			var hold = new Vector3(-4.2f, 4.8f, 1.55f);
			Shipwright.Skin(b, l, 8, 0f, 0.07f, k => k == 7 ? Surface.Paint : k < 6 ? Surface.Tarred : Surface.Planks, null, 16);
			Shipwright.Transom(b, l, Surface.Tarred);
			Shipwright.Transom(b, l, Surface.Tarred, 0.06f, 8, true);
			Shipwright.Rail(b, l, 0.97f, 0.12f, 0.16f, 0.02f, 0f, -1f, 1f, 16);
			Shipwright.Rail(b, l, 0.66f, 0.10f, 0.12f, 0.03f, 0f, -0.98f, 0.98f, 16);
			Shipwright.Deck(b, l, -8.0f, 7.9f, BargeDeck, 0.06f, Surface.Planks, false, hold, 0.02f, 1.5f);
			b.Use(Surface.Planks);
			b.Quad(V(hold.x, BargeHold, -hold.z), V(hold.x, BargeHold, hold.z), V(hold.y, BargeHold, hold.z), V(hold.y, BargeHold, -hold.z), 0);
			b.Quad(V(hold.x, BargeHold, hold.z), V(hold.x, BargeDeck, hold.z), V(hold.y, BargeDeck, hold.z), V(hold.y, BargeHold, hold.z), 0);
			b.Quad(V(hold.y, BargeHold, -hold.z), V(hold.y, BargeDeck, -hold.z), V(hold.x, BargeDeck, -hold.z), V(hold.x, BargeHold, -hold.z), 0);
			b.Quad(V(hold.x, BargeHold, -hold.z), V(hold.x, BargeDeck, -hold.z), V(hold.x, BargeDeck, hold.z), V(hold.x, BargeHold, hold.z), 2);
			b.Quad(V(hold.y, BargeHold, hold.z), V(hold.y, BargeDeck, hold.z), V(hold.y, BargeDeck, -hold.z), V(hold.y, BargeHold, -hold.z), 2);
			// Frames stand out from the sides of the hold.
			b.Use(Surface.Timber);
			for (int i = 0; i <= 6 && b.Middling; i++)
			{
				float x = hold.x + 0.1f + i * 1.46f;
				for (int k = -1; k <= 1; k += 2) b.Box(x - 0.07f, BargeHold, k > 0 ? hold.z - 0.09f : -hold.z, x + 0.07f, BargeDeck, k > 0 ? hold.z : -hold.z + 0.09f, 0.015f, 1);
			}
			for (int k = -1; k <= 1; k += 2)
			{
				// Bollards at both ends.
				foreach (float x in new[] { -7.3f, 6.9f }) b.Lathe(V(x, BargeDeck, k * 0.75f), new[] { V2(0.14f, 0f), V2(0.11f, 0.08f), V2(0.09f, 0.32f), V2(0.13f, 0.38f), V2(0.13f, 0.44f), V2(0f, 0.47f) }, 9);
			}
			Shipwright.DeckSolid(b, l, -7.9f, hold.x, BargeDeck, 1f);
			Shipwright.DeckSolid(b, l, hold.y, 7.8f, BargeDeck, 1f);
			for (int k = -1; k <= 1; k += 2) b.SolidBetween(hold.x, -0.6f, k > 0 ? hold.z : -2.33f, hold.y, BargeDeck, k > 0 ? 2.33f : -hold.z);
			b.SolidBetween(hold.x, -0.75f, -hold.z, hold.y, BargeHold, hold.z);
		}

		/// <summary>A flat deck 10.4 by 4.6 m on a shallow box, open at both ends, a rail along each side.</summary>
		private static void FerryHull(PieceBuilder b)
		{
			b.Use(Surface.Tarred);
			b.Extrude(new[] { V2(-5.2f, 0.34f), V2(-3.9f, -0.42f), V2(3.9f, -0.42f), V2(5.2f, 0.34f), V2(5.2f, 0.46f), V2(-5.2f, 0.46f) }, -2.2f, 2.2f, 0.02f, 0);
			b.Use(Surface.Planks);
			int boards = b.Fine ? 34 : b.Middling ? 12 : 1;
			for (int i = 0; i < boards; i++)
			{
				float w = 10.4f / boards;
				b.Box(-5.2f + i * w + 0.006f, 0.455f, -2.25f, -5.2f + (i + 1) * w - 0.006f, FerryDeck + b.Random.Between(-0.004f, 0.004f), 2.25f, 0.008f, 2);
			}
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(-5.2f, 0.36f, k * 2.29f - 0.06f, 5.2f, 0.62f, k * 2.29f + 0.06f, 0.02f, 0);
				Shipwright.Railing(b, new[] { V(-4.6f, FerryDeck, k * 2.15f), V(4.6f, FerryDeck, k * 2.15f) }, 1f, 1.5f, false);
			}
			// The posts the ferry's rope runs over.
			foreach (float x in new[] { -4.3f, 4.3f })
			{
				b.Box(x - 0.09f, 0.4f, -2.42f, x + 0.09f, 1.75f, -2.24f, 0.025f, 1);
				b.Use(Swatch.Iron);
				if (b.Middling) b.Round(V(x - 0.05f, 1.6f, -2.52f), V(x + 0.05f, 1.6f, -2.52f), 0.13f, 0.13f, 10);
				b.Use(Surface.Timber);
				if (b.Middling) b.Beam(V(x, 1.68f, -2.3f), V(x, 1.62f, -2.56f), 0.08f, 0.06f, Up, 0.01f);
			}
			b.SolidBetween(-5.2f, 0f, -2.25f, 5.2f, FerryDeck, 2.25f);
		}

		/// <summary>A cabin 2.4 by 2 m and 2 m high, its door towards +x, a stove pipe through its roof.</summary>
		private static void DeckHouse(PieceBuilder b)
		{
			const float hx = 1.2f, hz = 1f, high = 1.85f;
			b.Use(Surface.Planks);
			b.Box(-hx, 0f, -hz, hx, high, hz, 0.02f, 1, PieceBuilder.Faces.Bottom | PieceBuilder.Faces.Top);
			b.Use(Surface.Timber);
			for (int i = 0; i < 4; i++)
			{
				float x = i % 2 == 0 ? -hx : hx, z = i < 2 ? -hz : hz;
				b.Box(x - 0.06f, 0f, z - 0.06f, x + 0.06f, high, z + 0.06f, 0.015f, 1);
			}
			// A roof bent over cambered beams.
			b.Use(Surface.Tarred);
			int steps = b.Fine ? 8 : 4;
			var ends = new[] { new Vector3[2 * steps + 2], new Vector3[2 * steps + 2] };
			for (int i = 0; i <= steps; i++)
			{
				float z = -hz - 0.14f + (2f * hz + 0.28f) * i / steps, y = high + 0.16f * (1f - z * z / (hz * hz * 1.3f)) + 0.04f;
				for (int k = 0; k < 2; k++)
				{
					float x = (k * 2 - 1) * (hx + 0.18f);
					ends[k][i] = V(x, y, z);
					ends[k][2 * steps + 1 - i] = V(x, y - 0.05f, z);
				}
			}
			b.Loft(ends);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Beam(V(-hx - 0.18f, high + 0.0f, k * (hz + 0.13f)), V(hx + 0.18f, high + 0.0f, k * (hz + 0.13f)), 0.05f, 0.09f, Up, 0.01f);
				b.Push(V(k * hx - 0.02f, 0f), V(0f, 90f, 0f));
				b.Extrude(new[] { V2(-hz - 0.14f, high - 0.03f), V2(hz + 0.14f, high - 0.03f), V2(hz + 0.14f, high + 0.04f), V2(hz * 0.5f, high + 0.155f), V2(0f, high + 0.19f), V2(-hz * 0.5f, high + 0.155f), V2(-hz - 0.14f, high + 0.04f) }, 0f, 0.04f);
				b.Pop();
			}
			// The door, and two windows with their light.
			b.Use(Surface.Paint);
			b.Box(hx, 0.08f, -0.36f, hx + 0.035f, 1.66f, 0.36f, 0.01f, 1);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2) b.Box(hx, 0f, k * 0.41f - 0.05f, hx + 0.06f, 1.74f, k * 0.41f + 0.05f, 0.012f, 1);
			b.Box(hx, 1.66f, -0.5f, hx + 0.07f, 1.76f, 0.5f, 0.012f, 2);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Use(Surface.Glass);
				b.Box(-0.42f, 0.95f, k > 0 ? hz : -hz - 0.012f, 0.42f, 1.42f, k > 0 ? hz + 0.012f : -hz);
				b.Use(Surface.Timber);
				b.Box(-0.5f, 0.87f, k * (hz + 0.02f) - 0.03f, 0.5f, 0.95f, k * (hz + 0.02f) + 0.03f, 0.01f, 0);
				b.Box(-0.5f, 1.42f, k * (hz + 0.02f) - 0.03f, 0.5f, 1.5f, k * (hz + 0.02f) + 0.03f, 0.01f, 0);
				for (int i = -1; i <= 1; i++) b.Box(i * 0.46f - 0.035f, 0.95f, k * (hz + 0.02f) - 0.025f, i * 0.46f + 0.035f, 1.42f, k * (hz + 0.02f) + 0.025f, 0.008f, 1);
				b.Mark(MarkKind.Window, V(0f, 1.18f, k * (hz + 0.05f)), 0.7f);
			}
			b.Use(Swatch.Iron);
			b.Round(V(-0.75f, high, 0.45f), V(-0.75f, high + 0.75f, 0.45f), 0.06f, 0.06f, 8, false);
			b.Lathe(V(-0.75f, high + 0.72f, 0.45f), new[] { V2(0.11f, 0f), V2(0.02f, 0.13f), V2(0f, 0.13f) }, 8);
			b.Mark(MarkKind.Smoke, V(-0.75f, high + 0.9f, 0.45f), 0.5f);
			b.SolidBetween(-hx, 0f, -hz, hx, high + 0.1f, hz);
		}

		/// <summary>Hoops 2 m apart with a cloth over them, 4 m long along x, 2.6 m wide, 1.9 m high inside.</summary>
		private static void TiltFrame(PieceBuilder b)
		{
			const float half = 1.3f, high = 1.95f;
			Vector3 Hoop(float x, float v, float r)
			{
				double a = Math.PI * (v - 0.5);
				float up = (float)Math.Cos(a);
				return V(x, 0.75f + (high - 0.75f) * up * r, (float)Math.Sin(a) * half * r);
			}
			b.Use(Surface.Timber);
			foreach (float x in new[] { -1.95f, -0.65f, 0.65f, 1.95f })
			{
				var path = new List<Vector3> { V(x, 0f, -half) };
				for (int i = 0; i <= (b.Fine ? 8 : 4); i++) path.Add(Hoop(x, i / (b.Fine ? 8f : 4f), 1f));
				path.Add(V(x, 0f, half));
				b.Tube(path, 0.032f, 6);
			}
			for (int k = -1; k <= 1; k++) b.Round(Hoop(-2f, 0.5f + k * 0.42f, 1f), Hoop(2f, 0.5f + k * 0.42f, 1f), 0.025f, 0.025f, 5);
			b.Use(Surface.Canvas);
			b.Cloth((u, v) =>
			{
				Vector3 p = Hoop(-2.05f + u * 4.1f, v, 1.035f);
				float sag = 0.05f * (float)Math.Abs(Math.Sin((u * 4.1f - 0.1f) / 1.3f * Math.PI));
				return V(p.x, p.y - sag * (float)Math.Sin(v * Math.PI), p.z * (1f - sag * 0.6f));
			}, 12, 10);
			foreach (int k in new[] { -1, 1 }) b.SolidBetween(-1.95f, 0f, k * half - 0.05f, 1.95f, 1.1f, k * half + 0.05f);
		}
	}
}
