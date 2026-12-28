using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Open and half-decked ships. Each lies with its bow to +x and its waterline at y = 0.</summary>
	internal static partial class ShipsParts
	{
		internal static readonly ShipLines Longship = new ShipLines
		{
			Length = 19f, Beam = 3.7f, Depth = 1.45f, Draft = 0.55f, BowRise = 1.55f, SternRise = 1.4f, SheerPower = 3.4f, BowRake = 2.5f, SternRake = 2.4f,
			BowFull = 2.2f, SternFull = 2.2f, BowHollow = 1.05f, SternHollow = 1.05f, Round = 2.1f, EndRound = 1.15f,
		};

		internal static readonly ShipLines Knarr = new ShipLines
		{
			Length = 15.5f, Beam = 4.9f, Depth = 2.3f, Draft = 0.95f, BowRise = 1.1f, SternRise = 0.95f, SheerPower = 2.8f, BowRake = 2.2f, SternRake = 2.0f,
			BowFull = 2.5f, SternFull = 2.5f, Round = 2.3f, EndRound = 1.25f, Stem = 0.06f,
		};

		internal static readonly ShipLines Galley = new ShipLines
		{
			Length = 33f, Beam = 5.4f, Depth = 2.2f, Draft = 0.95f, BowRise = 0.7f, SternRise = 1.9f, SheerPower = 4f, BowRake = 1.2f, SternRake = 2.6f, BowCurve = 1.4f, SternCurve = 2.2f, SternRocker = 0.5f,
			BowFull = 3f, SternFull = 3f, Round = 2.8f, EndRound = 1.25f, Stem = 0.07f,
		};

		internal static readonly ShipLines Swan = new ShipLines
		{
			Length = 14f, Beam = 3.6f, Depth = 1.5f, Draft = 0.5f, BowRise = 1.3f, SternRise = 1.9f, SheerPower = 3f, BowRake = 1.9f, SternRake = 2.3f, BowCurve = 2.4f, SternCurve = 2.4f,
			BowFull = 2.2f, SternFull = 2f, BowHollow = 1.1f, Round = 2.2f, EndRound = 1.2f, Stem = 0.05f,
		};

		/// <summary>Stands on runners: its keel is a metre over the ice at y = 0.</summary>
		internal static readonly ShipLines Sledge = new ShipLines
		{
			Length = 12.5f, Beam = 3.5f, Depth = 1.35f, Draft = -1f, BowRise = 0.9f, SternRise = 0.5f, SheerPower = 2.8f, BowRake = 1.7f, SternRake = 0.5f, BowRocker = 0.35f,
			BowFull = 2.4f, SternFull = 3f, Transom = 0.6f, Round = 2.8f, EndRound = 1.4f, Stem = 0.05f,
		};

		internal static readonly ShipLines Leviathan = new ShipLines
		{
			Length = 15f, Beam = 4.1f, Depth = 1.7f, Draft = 0.6f, BowRise = 0.9f, SternRise = 1.5f, SheerPower = 3f, BowRake = 1.4f, SternRake = 2.6f,
			BowFull = 2.6f, SternFull = 2f, Round = 2.1f, EndRound = 1.3f, Stem = 0.07f,
		};

		/// <summary>Where a body stands.</summary>
		internal const float LongshipFloor = 0.05f, KnarrFloor = 0.05f, KnarrDeck = 0.95f, GalleyDeck = 0.78f, SwanDeck = 0.22f, SledgeDeck = 1.6f, BoneDeck = 0.2f;

		private static void AddHulls(List<BuiltinPiece> list)
		{
			list.Add(ShipsPart.LongshipHull, Facing.Any, "Longship Hull", LongshipHull).Ruin = b => Skeleton(b, Longship, 10, 11, 1.0f, 15f, -2f, Surface.Tarred);
			list.Add(ShipsPart.KnarrHull, Facing.Any, "Knarr Hull", KnarrHull).Ruin = b => Skeleton(b, Knarr, 12, 13, 0.95f, 14f, KnarrDeck, Surface.Tarred);
			list.Add(ShipsPart.GalleyHull, Facing.Any, "Galley Hull", GalleyHull).Ruin = b => Skeleton(b, Galley, 10, 17, 1.3f, 10f, GalleyDeck, Surface.Tarred, 0.06f, 0.18f);
			list.Add(ShipsPart.SwanHull, Facing.Any, "Swan Hull", SwanHull).Ruin = b => Skeleton(b, Swan, 9, 19, 0.9f, 14f, -2f, Surface.Paint);
			list.Add(ShipsPart.SledgeHull, Facing.Any, "Sledge Hull", SledgeHull);
			list.Add(ShipsPart.BoneHull, Facing.Any, "Bone Hull", BoneHull);
			AddGreat(list);
		}

		private static void LongshipHull(PieceBuilder b)
		{
			ShipLines l = Longship;
			Shipwright.Skin(b, l, 10, 0.035f, 0.05f, k => k == 9 ? Surface.Paint : k < 3 ? Surface.Tarred : Surface.Planks, Surface.Planks, 24);
			Shipwright.Backbone(b, l, 0.13f, 0.11f, 0.1f, 0.1f);
			Shipwright.Rail(b, l, 0.985f, 0.13f, 0.09f, -0.02f, 0.03f);
			Shipwright.Ribs(b, l, -7.6f, 7.6f, 0.95f, 0.09f, 0.10f, 0.05f, 0.97f);
			Shipwright.Deck(b, l, -7.4f, 7.4f, LongshipFloor, 0.04f, Surface.Planks, false, default, 0.08f, 0.95f);
			b.Use(Surface.Timber);
			for (int i = 0; i < 13; i++)
			{
				float x = -5.7f + i * 0.95f;
				if (b.Level > 1 && i % 3 != 0 || Math.Abs(x) < 0.3f) continue;
				Benches(b, l, x, 0.46f, LongshipFloor, 0.38f);
			}
			// The great block the mast stands in.
			b.Hexa(new[] { V(-1.1f, 0.05f, -0.2f), V(1.1f, 0.05f, -0.2f), V(-0.5f, 0.30f, -0.2f), V(0.5f, 0.30f, -0.2f), V(-1.1f, 0.05f, 0.2f), V(1.1f, 0.05f, 0.2f), V(-0.5f, 0.30f, 0.2f), V(0.5f, 0.30f, 0.2f) }, 0.04f, 0);
			EndDeck(b, l, 6.0f, 8.0f, 0.62f, LongshipFloor, true);
			EndDeck(b, l, -8.0f, -6.0f, 0.62f, LongshipFloor, false);
			EndSteps(b, 6.0f, LongshipFloor, 0.62f);
			EndSteps(b, -6.0f, LongshipFloor, 0.62f);
			OarPorts(b, l, -5.22f, 0.95f, 12, 0.62f);
			Shipwright.DeckSolid(b, l, -6f, 6f, LongshipFloor, 0.5f);
			Shipwright.DeckSolid(b, l, 6f, 8.2f, 0.62f, 0.9f, default, 1.1f);
			Shipwright.DeckSolid(b, l, -8.2f, -6f, 0.62f, 0.9f, default, 1.1f);
			Shipwright.SideSolid(b, l, -0.2f, 1f, 0.8f, 10, 0.16f, -1f, 1f, t => l.Sheer(t));
		}

		/// <summary>A pair of rowing benches with a gangway between them.</summary>
		private static void Benches(PieceBuilder b, ShipLines l, float x, float y, float floor, float gap)
		{
			float half = l.HalfAt(x, y - 0.04f) - 0.05f;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Box(x - 0.11f, y - 0.06f, k < 0 ? -half : gap, x + 0.11f, y, k < 0 ? -gap : half, 0.012f, 2);
				b.Box(x - 0.05f, floor, k * (gap + 0.05f) - 0.045f, x + 0.05f, y - 0.06f, k * (gap + 0.05f) + 0.045f, 0.01f, 1);
			}
		}

		/// <summary>A raised deck at one end and the boards that close it off.</summary>
		private static void EndDeck(PieceBuilder b, ShipLines l, float x0, float x1, float y, float floor, bool bow)
		{
			Shipwright.Deck(b, l, x0, x1, y, 0.05f, Surface.Planks, false, default, 0.06f, 0.7f);
			float at = bow ? x0 : x1;
			Shipwright.Bulkhead(b, at, floor, y, l.HalfAt(at, floor) - 0.07f, l.HalfAt(at, y) - 0.06f, 0f, 0f, 0.05f, Surface.Planks, false);
		}

		/// <summary>Chests to step on, from the floor amidships up to a raised deck at one end.</summary>
		private static void EndSteps(PieceBuilder b, float edge, float floor, float deck)
		{
			int count = (int)Math.Ceiling((deck - floor) / 0.21f) - 1;
			float inwards = edge > 0f ? -1f : 1f;
			b.Use(Surface.Planks);
			for (int i = 1; i <= count; i++)
			{
				float y = floor + (deck - floor) * i / (count + 1f), far = edge + inwards * 0.42f * (count + 1 - i), near = edge + inwards * 0.42f * (count - i);
				b.Box(Math.Min(far, near), floor, -0.36f, Math.Max(far, near), y, 0.36f, 0.015f, 2);
				b.SolidBetween(Math.Min(far, near), floor - 0.05f, -0.36f, Math.Max(far, near), y, 0.36f);
			}
		}

		private static void OarPorts(PieceBuilder b, ShipLines l, float x0, float spacing, int count, float y)
		{
			if (!b.Fine) return;
			b.Use(Swatch.Soot);
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < count; i++)
				{
					float x = x0 + i * spacing, z = l.HalfAt(x, y) + 0.018f;
					b.Round(V(x, y, side * (z - 0.05f)), V(x, y, side * (z + 0.012f)), 0.055f, 0.055f, 8, false);
				}
			}
		}

		private static void KnarrHull(PieceBuilder b)
		{
			ShipLines l = Knarr;
			Shipwright.Skin(b, l, 12, 0.04f, 0.06f, k => k == 11 ? Surface.Paint : k < 5 ? Surface.Tarred : Surface.Planks, Surface.Planks, 22);
			Shipwright.Backbone(b, l, 0.16f, 0.13f, 0.35f, 0.3f);
			Shipwright.Rail(b, l, 0.985f, 0.16f, 0.1f, -0.02f, 0.03f);
			Shipwright.Ribs(b, l, -5.8f, 5.8f, 0.9f, 0.1f, 0.11f, 0.06f, 0.97f);
			Shipwright.Deck(b, l, -3.1f, 3.1f, KnarrFloor, 0.05f, Surface.Planks, false, default, 0.08f, 1f);
			EndDeck(b, l, 3f, 6.2f, KnarrDeck, KnarrFloor, true);
			EndDeck(b, l, -6.2f, -3f, KnarrDeck, KnarrFloor, false);
			b.Use(Surface.Timber);
			// Crossbeams that stand out through the planking.
			foreach (float x in new[] { -3f, 3f })
			{
				float half = l.HalfAt(x, 0.86f);
				b.Box(x - 0.1f, 0.74f, -half - 0.14f, x + 0.1f, KnarrDeck + 0.02f, half + 0.14f, 0.02f, 2);
			}
			b.Hexa(new[] { V(-1.2f, KnarrFloor, -0.22f), V(1.2f, KnarrFloor, -0.22f), V(-0.5f, 0.32f, -0.22f), V(0.5f, 0.32f, -0.22f), V(-1.2f, KnarrFloor, 0.22f), V(1.2f, KnarrFloor, 0.22f), V(-0.5f, 0.32f, 0.22f), V(0.5f, 0.32f, 0.22f) }, 0.04f, 0);
			Shipwright.DeckSolid(b, l, -3f, 3f, KnarrFloor, 0.7f);
			Shipwright.DeckSolid(b, l, 3f, 6.3f, KnarrDeck, 1.6f, default, 1.1f);
			Shipwright.DeckSolid(b, l, -6.3f, -3f, KnarrDeck, 1.6f, default, 1.1f);
			Shipwright.SideSolid(b, l, -0.5f, 1f, 1.0f, 10, 0.18f, -1f, 1f, t => l.Sheer(t));
		}

		/// <summary>A long low hull with rowing frames built out on both sides, a ram, and a platform at each end.</summary>
		private static void GalleyHull(PieceBuilder b)
		{
			ShipLines l = Galley;
			Shipwright.Skin(b, l, 12, 0f, 0.06f, k => k < 6 ? Surface.Tarred : k == 10 ? Surface.Paint : Surface.Planks, Surface.Planks, 24);
			Shipwright.Backbone(b, l, 0.18f, 0.15f, 0.1f, 0.9f);
			Shipwright.Rail(b, l, 0.985f, 0.16f, 0.09f, 0f, 0.03f, -1f, 1f, 24);
			Shipwright.Rail(b, l, 0.72f, 0.1f, 0.13f, 0.03f, 0f, -0.99f, 0.99f, 24);
			Shipwright.Deck(b, l, -14.6f, 15.3f, GalleyDeck, 0.06f, Surface.Planks, false, default, 0.05f, 2f);
			b.Use(Surface.Timber);
			for (int i = 0; i < 20; i++)
			{
				if (b.Level > 1 && i % 4 != 0) continue;
				Benches(b, l, -10.6f + i * 1.06f, GalleyDeck + 0.42f, GalleyDeck, 0.55f);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				// The rowing frame: brackets out from the hull, a heavy beam on them, thole pins.
				b.Beam(V(-11.4f, 1.42f, side * 3.05f), V(10.6f, 1.42f, side * 3.05f), 0.16f, 0.18f, Up, 0.03f);
				for (int i = 0; i <= 10 && b.Middling; i++)
				{
					float x = -11.2f + i * 2.16f, z = l.HalfAt(x, 0.8f);
					b.Beam(V(x, 0.85f, side * (z - 0.05f)), V(x, 1.36f, side * 3.05f), 0.12f, 0.14f, Up, 0.02f);
					b.Beam(V(x, 1.34f, side * (l.SheerAt(x).z - 0.1f)), V(x, 1.38f, side * 3.1f), 0.12f, 0.1f, Up, 0.02f);
				}
				for (int i = 0; i < 20 && b.Fine; i++) b.Round(V(-10.2f + i * 1.06f, 1.5f, side * 3.05f), V(-10.2f + i * 1.06f, 1.66f, side * 3.05f), 0.022f, 0.018f, 5);
			}
			// The ram, plated with bronze.
			Vector3 foot = l.At(1f, 0.35f);
			b.Use(Swatch.Brass);
			b.Loft(new List<Vector3[]> { Diamond(foot + V(-0.9f, 0f), 0.42f, 0.3f), Diamond(foot + V(0.5f, 0.08f), 0.30f, 0.22f), Diamond(foot + V(1.9f, 0.16f), 0.14f, 0.12f), Diamond(foot + V(2.15f, 0.17f), 0.03f, 0.05f) }, true, true, 25f);
			for (int k = -1; k <= 1; k += 2)
			{
				// A platform at each end, two steps up.
				float x0 = k > 0 ? 11f : -14.7f, x1 = k > 0 ? 15.4f : -11.6f, edge = k > 0 ? x0 : x1, step = edge - k * 0.38f;
				EndDeck(b, l, x0, x1, GalleyDeck + 0.4f, GalleyDeck, k > 0);
				b.Use(Surface.Timber);
				b.Box(Math.Min(edge, step), GalleyDeck, -0.6f, Math.Max(edge, step), GalleyDeck + 0.2f, 0.6f, 0.015f, 2);
				b.SolidBetween(Math.Min(edge, step), GalleyDeck - 0.1f, -0.6f, Math.Max(edge, step), GalleyDeck + 0.2f, 0.6f);
				Shipwright.DeckSolid(b, l, x0, x1, GalleyDeck + 0.4f, 0.4f, default, 1.4f);
			}
			Shipwright.DeckSolid(b, l, -14.6f, 15.2f, GalleyDeck, 0.9f, default, 2.4f);
			Shipwright.SideSolid(b, l, -0.3f, 1f, 1f, 12, 0.16f, -1f, 1f, t => l.Sheer(t));
		}

		private static Vector3[] Diamond(Vector3 c, float high, float wide) => new[] { c + V(0f, 0f, wide), c + V(0f, -high), c + V(0f, 0f, -wide), c + V(0f, high) };

		/// <summary>White boards with gilded edges, carved wings folded along the after half.</summary>
		private static void SwanHull(PieceBuilder b)
		{
			ShipLines l = Swan;
			Shipwright.Skin(b, l, 9, 0.02f, 0.05f, k => k == 8 ? Surface.Paint : Surface.Board, Surface.Planks, 22);
			Shipwright.Backbone(b, l, 0.13f, 0.12f, 0.1f, 0.25f);
			Shipwright.Rail(b, l, 0.985f, 0.14f, 0.08f, 0f, 0.03f, -1f, 1f, 22, Surface.Gilded);
			Shipwright.Deck(b, l, -5.6f, 5.6f, SwanDeck, 0.05f, Surface.Planks, false, default, 0.06f, 0.9f);
			EndDeck(b, l, 3.9f, 5.9f, 0.62f, SwanDeck, true);
			EndDeck(b, l, -5.9f, -3.9f, 0.62f, SwanDeck, false);
			EndSteps(b, 3.9f, SwanDeck, 0.62f);
			EndSteps(b, -3.9f, SwanDeck, 0.62f);
			for (int side = -1; side <= 1; side += 2)
			{
				// Feathers: long leaves that fan back from a shoulder, each row over the next.
				b.Push(Vector3.zero, default, V(1f, 1f, side));
				for (int row = 0; row < 3; row++)
				{
					int feathers = b.Fine ? 9 : b.Middling ? 5 : 2;
					b.Use(row == 1 ? Surface.Gilded : Surface.Paint);
					for (int i = 0; i < feathers; i++)
					{
						float t = i / (feathers - 0.999f), length = (4.3f - row * 1.15f) * (0.72f + 0.28f * t);
						double turn = -0.06 + 0.60 * t;
						Vector3 root = l.SheerAt(1.9f - 0.3f * row - 0.6f * t) + V(0f, -0.55f + 0.16f * row + 0.35f * t, 0.10f + 0.05f * row);
						Vector3 along = V(-(float)Math.Cos(turn), (float)Math.Sin(turn)), tip = root + along * length;
						// The tip lies against the ship's side, which draws in there.
						tip.z = Math.Max(root.z - 1.1f, l.SheerAt(Math.Max(-6.5f, tip.x)).z) + 0.14f;
						Vector3 across = V(along.y, -along.x) * (0.2f - 0.025f * row), mid = (root + tip) * 0.5f + V(0f, -0.05f, 0.14f);
						var low = new List<Vector3> { tip, mid + across * 1.1f + (tip - root) * 0.2f, mid + across, root + across * 0.7f };
						var high = new List<Vector3> { tip - along * 0.02f, mid - across + (tip - root) * 0.2f, mid - across, root - across * 0.7f };
						b.Plank(low, high, 0.035f);
					}
				}
				b.Pop();
			}
			Shipwright.DeckSolid(b, l, -3.9f, 3.9f, SwanDeck, 0.6f);
			Shipwright.DeckSolid(b, l, 3.9f, 6f, 0.62f, 1f, default, 1f);
			Shipwright.DeckSolid(b, l, -6f, -3.9f, 0.62f, 1f, default, 1f);
			Shipwright.SideSolid(b, l, -0.2f, 1f, 0.9f, 10, 0.16f, -1f, 1f, t => l.Sheer(t));
		}

		/// <summary>A hull that sails on ice: three struts a side down to two iron-shod runners, turned up in front.</summary>
		private static void SledgeHull(PieceBuilder b)
		{
			ShipLines l = Sledge;
			Shipwright.Skin(b, l, 9, 0.03f, 0.05f, k => k == 8 ? Surface.Paint : k < 3 ? Surface.Tarred : Surface.Planks, Surface.Planks, 18);
			Shipwright.Transom(b, l, Surface.Planks);
			Shipwright.Backbone(b, l, 0.13f, 0.1f, 0.15f, 0f);
			Shipwright.Rail(b, l, 0.985f, 0.14f, 0.09f, 0f, 0.03f, -1f, 1f, 18);
			Shipwright.Ribs(b, l, -5.4f, 4.4f, 0.85f, 0.08f, 0.08f, 0.05f, 0.97f);
			Shipwright.Deck(b, l, -5.9f, 5.0f, SledgeDeck, 0.05f, Surface.Planks, false, default, 0.06f, 1f);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 1.75f;
				List<Vector3> runner = PieceBuilder.Smooth(new[] { V(-5.6f, 0.14f, z), V(-2f, 0.12f, z), V(2f, 0.12f, z), V(4.4f, 0.16f, z), V(5.7f, 0.55f, z), V(6.3f, 1.25f, z), V(6.1f, 1.7f, z) }, b.Fine ? 3 : 1);
				b.Use(Surface.Timber);
				b.Sweep(runner, new[] { V2(-0.09f, -0.09f), V2(-0.09f, 0.11f), V2(0.09f, 0.11f), V2(0.09f, -0.09f) }, Up);
				b.Use(Swatch.Iron);
				b.Sweep(runner, new[] { V2(-0.035f, -0.14f), V2(-0.10f, -0.07f), V2(0.10f, -0.07f), V2(0.035f, -0.14f) }, Up);
				foreach (float x in new[] { -4.2f, -0.6f, 3f })
				{
					b.Use(Surface.Timber);
					b.Beam(V(x, 0.2f, z), V(x - 0.15f, 1.4f, side * (l.HalfAt(x, 1.35f) - 0.05f)), 0.16f, 0.14f, V(1f, 0f, 0f), 0.025f);
					if (b.Middling) b.Beam(V(x, 0.2f, z), V(x + 1.1f, 1.25f, side * (l.HalfAt(x + 1.1f, 1.25f) - 0.05f)), 0.09f, 0.08f, V(1f, 0f, 0f), 0.015f);
					b.Use(Swatch.Iron);
					if (b.Fine) b.Box(x - 0.13f, 0.12f, z - 0.105f, x + 0.13f, 0.30f, z + 0.105f, 0.015f, 0);
				}
				b.SolidBetween(-5.6f, 0f, z - 0.12f, 5.6f, 0.3f, z + 0.12f);
				b.SolidBetween(5.5f, 0f, z - 0.12f, 6.4f, 1.8f, z + 0.12f);
				foreach (float x in new[] { -4.2f, -0.6f, 3f }) b.SolidBetween(x - 0.2f, 0f, z - 0.15f, x + 0.12f, 1.5f, z + 0.15f);
			}
			b.Use(Surface.Timber);
			foreach (float x in new[] { -4.2f, -0.6f, 3f }) b.Beam(V(x, 0.45f, -1.72f), V(x, 0.45f, 1.72f), 0.12f, 0.12f, Up, 0.02f);
			Shipwright.DeckSolid(b, l, -5.8f, 5f, SledgeDeck, 0.5f);
			Shipwright.SideSolid(b, l, 1.1f, 1f, 1.8f, 9, 0.16f, -1f, 1f, t => l.Sheer(t));
			float stern = l.At(-1f, 0.9f).x;
			b.SolidBetween(stern - 0.05f, 1.1f, -1f, stern + 0.12f, l.Sheer(-1f), 1f);
		}

		/// <summary>The bones of something that swam: its ribs are the frames, its spine the keel, its skull looks ahead.</summary>
		private static void BoneHull(PieceBuilder b)
		{
			ShipLines l = Leviathan;
			Shipwright.Skin(b, l, 7, 0f, 0.03f, k => Surface.Hide, Surface.Hide, 20, 0f, 0.82f);
			int ribs = b.Middling ? 13 : 7, bends = b.Fine ? 7 : 4;
			b.Use(Surface.Bone);
			for (int i = 0; i < ribs; i++)
			{
				float x = -5.6f + i * 11.2f / (ribs - 1f), t = l.Station(x, 0.6f), grow = 1f - 0.35f * Math.Abs(t);
				for (int side = -1; side <= 1; side += 2)
				{
					// Every rib runs on over the hide and curls in.
					var path = new List<Vector3>();
					for (int k = 0; k <= bends; k++)
					{
						Vector3 p = l.At(t, k / (float)bends) + l.Out(t, k / (float)bends) * 0.05f;
						path.Add(V(p.x, p.y, side * p.z));
					}
					Vector3 last = path[bends];
					path.Add(last + V(-0.05f, 0.35f * grow, side * -0.06f));
					path.Add(last + V(-0.12f, 0.75f * grow, side * -0.30f));
					b.Tube(path, 1f, 7, Taper(path.Count, 0.085f, 0.02f));
				}
			}
			int bones = b.Fine ? 26 : 9;
			for (int i = 0; i < bones; i++)
			{
				// The spine, knuckle by knuckle.
				Vector3 p = l.At(-0.97f + i * 1.94f / (bones - 1f), 0f);
				b.Ball(V(p.x, p.y - 0.06f), V(b.Fine ? 0.24f : 0.7f, 0.17f, 0.16f), 7);
			}
			Vector3 bow = l.At(1f, 0.9f);
			b.Push(V(bow.x - 0.15f, bow.y - 0.05f), V(0f, 0f, -12f), V(1.25f, 1.25f, 1.25f));
			// The skull: a long snout, empty eyes, teeth.
			Neck(b, PieceBuilder.Smooth(new[] { V(-0.5f, 0.2f), V(0.1f, 0.38f), V(0.7f, 0.30f), V(1.5f, 0.14f), V(2.0f, 0.10f) }, b.Fine ? 3 : 1), new[] { 0.26f, 0.38f, 0.26f, 0.14f, 0.06f }, new[] { 0.30f, 0.46f, 0.30f, 0.18f, 0.08f });
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.Bone);
				b.Tube(PieceBuilder.Smooth(new[] { V(-0.2f, 0f, side * 0.36f), V(0.6f, -0.24f, side * 0.24f), V(1.6f, -0.16f, side * 0.07f) }, 3), 1f, 6, Taper(6, 0.10f, 0.05f));
				for (int i = 0; i < 7 && b.Middling; i++)
				{
					float x = 0.75f + i * 0.17f, z = side * (0.21f - i * 0.018f);
					b.Round(V(x, 0.14f - i * 0.008f, z), V(x + 0.03f, -0.06f, z * 0.9f), 0.035f, 0.004f, 5);
				}
				b.Use(Swatch.Soot);
				b.Ball(V(0.30f, 0.44f, side * 0.33f), V(0.14f, 0.12f, 0.09f), 9);
			}
			b.Pop();
			Shipwright.Deck(b, l, -5.4f, 5.4f, BoneDeck, 0.05f, Surface.Wattle, false, default, 0.05f, 0.9f);
			Shipwright.DeckSolid(b, l, -5.2f, 5.2f, BoneDeck, 0.6f);
			Shipwright.SideSolid(b, l, -0.2f, 1f, 0.8f, 9, 0.16f, -1f, 1f, t => l.Sheer(t));
		}
	}
}
