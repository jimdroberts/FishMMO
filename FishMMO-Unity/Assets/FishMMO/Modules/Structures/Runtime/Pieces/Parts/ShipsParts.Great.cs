using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>A decked ship: its lines and where its decks, hatch, cabins and castles are. Parts and layouts both read it.</summary>
	internal sealed class GreatShip
	{
		public ShipLines Lines;

		/// <summary>The heights of the main deck and of the floor of the hold.</summary>
		public float Deck, Lower;

		/// <summary>The fore edge and the height of the raised decks; no such deck when the height is 0.</summary>
		public float QuarterX, QuarterY, PoopX, PoopY, ForeX, ForeY;

		/// <summary>The hatch: x from, x to and half its width.</summary>
		public Vector3 Hatch;

		/// <summary>How much the upper works draw in for every metre they rise.</summary>
		public float Inward = 0.06f;

		public int Strakes = 14;

		/// <summary>How far planks lap; 0 is flush.</summary>
		public float Lap;

		public Func<int, Surface> Wears;

		/// <summary>A knee and rails under the bowsprit, windows and gilding at the stern.</summary>
		public bool Beak, Gallery;

		/// <summary>The bowsprit: how far out and how far up from the bow; none at 0.</summary>
		public Vector2 Sprit;

		/// <summary>How high the sides stand over a raised deck.</summary>
		public float Breast = 0.9f;

		public float SternX => Lines.At(-1f, 1f).x;
		public float BowX => Lines.At(1f, 1f).x;

		/// <summary>Half the width inside the planks at an x and a height, upper works included.</summary>
		public float Half(float x, float y)
		{
			Vector3 sheer = Lines.SheerAt(x);
			return y <= sheer.y ? Lines.HalfAt(x, y) : Math.Max(0.05f, sheer.z - Inward * (y - sheer.y));
		}

		/// <summary>Where a stair to a raised deck stands, to either side of the door.</summary>
		public float StairZ(float x, float y) => Math.Min(Half(x, y), Half(x + (x < 0f ? 1.6f : -1.6f), y)) - 0.68f;
	}

	/// <summary>Decked ships with a hold and cabins.</summary>
	internal static partial class ShipsParts
	{
		internal static readonly GreatShip Cog = new GreatShip
		{
			Lines = new ShipLines
			{
				Length = 20f, Beam = 6.8f, Depth = 5.05f, Draft = 1.65f, BowRise = 0.8f, SternRise = 0.7f, SheerPower = 2.6f, BowRake = 3.2f, SternRake = 1.7f, BowCurve = 1.15f, SternCurve = 1.1f,
				BowFull = 2.8f, SternFull = 3f, Round = 3f, EndRound = 1.3f, Stem = 0.09f,
			},
			Deck = 2.5f, Lower = 0.06f, Hatch = new Vector3(1.0f, 4.3f, 0.65f), Strakes = 15, Lap = 0.05f,
			Wears = k => k < 7 ? Surface.Tarred : k == 14 ? Surface.Paint : Surface.Planks, Sprit = new Vector2(3.2f, 1.6f),
		};

		internal static readonly GreatShip Carrack = new GreatShip
		{
			Lines = new ShipLines
			{
				Length = 25f, Beam = 8.2f, Depth = 5.8f, Draft = 2.3f, BowRise = 1.0f, SternRise = 1.3f, SheerPower = 2.4f, BowRake = 3.0f, SternRake = 0.9f, BowCurve = 2.2f, SternCurve = 1.4f, SternRocker = 0.4f,
				BowFull = 3.2f, SternFull = 3f, Transom = 0.62f, Round = 2.7f, EndRound = 1.35f, Tumble = 0.06f, Stem = 0.1f,
			},
			Deck = 2.5f, Lower = 0.06f, QuarterX = -4.4f, QuarterY = 4.95f, PoopX = -8.6f, PoopY = 7.4f, ForeX = 6.6f, ForeY = 4.95f, Hatch = new Vector3(0.9f, 4.2f, 0.65f),
			Wears = k => k < 7 ? Surface.Tarred : k == 12 ? Surface.Paint : Surface.Planks, Sprit = new Vector2(5.2f, 3.0f), Gallery = true,
		};

		internal static readonly GreatShip Galleon = new GreatShip
		{
			Lines = new ShipLines
			{
				Length = 32f, Beam = 8.6f, Depth = 6.0f, Draft = 2.5f, BowRise = 0.7f, SternRise = 1.9f, SheerPower = 2.6f, BowRake = 2.8f, SternRake = 1.3f, BowCurve = 2.4f, SternCurve = 1.3f, SternRocker = 0.5f,
				BowFull = 3f, SternFull = 2.8f, Transom = 0.6f, Round = 2.9f, EndRound = 1.35f, Tumble = 0.10f, Stem = 0.11f,
			},
			Deck = 2.5f, Lower = 0.06f, QuarterX = -5.6f, QuarterY = 4.95f, PoopX = -11f, PoopY = 7.4f, ForeX = 9.4f, ForeY = 4.95f, Hatch = new Vector3(1.6f, 4.9f, 0.65f), Strakes = 16, Inward = 0.09f,
			Wears = k => k < 8 ? Surface.Tarred : k == 14 ? Surface.Paint : Surface.Planks, Sprit = new Vector2(6.8f, 2.8f), Beak = true, Gallery = true,
		};

		internal static readonly GreatShip Dhow = new GreatShip
		{
			Lines = new ShipLines
			{
				Length = 18.5f, Beam = 5.2f, Depth = 3.0f, Draft = 1.25f, BowRise = 1.3f, SternRise = 1.0f, SheerPower = 2.2f, BowRake = 4.6f, SternRake = 0.9f, BowCurve = 1.05f, SternCurve = 1.2f,
				BowFull = 2.2f, SternFull = 2.8f, BowHollow = 1.05f, Transom = 0.55f, Round = 2.4f, EndRound = 1.2f, Stem = 0.07f,
			},
			Deck = 0.85f, QuarterX = -4.2f, QuarterY = 3.3f, Strakes = 13, Inward = 0.03f, Breast = 0.8f,
			Wears = k => k < 5 ? Surface.Tarred : k == 11 ? Surface.Paint : Surface.Planks, Gallery = true,
		};

		internal static readonly GreatShip Junk = new GreatShip
		{
			Lines = new ShipLines
			{
				Length = 21f, Beam = 6.4f, Depth = 4.65f, Draft = 1.25f, BowRise = 1.5f, SternRise = 1.7f, SheerPower = 2.3f, BowRake = 2.6f, SternRake = 1.4f, BowCurve = 1.3f, SternCurve = 1.2f, BowRocker = 0.5f, SternRocker = 0.5f,
				BowFull = 2.6f, SternFull = 2.6f, Transom = 0.62f, Blunt = 0.36f, Round = 3.2f, EndRound = 2.2f, Stem = 0.08f,
			},
			Deck = 2.5f, Lower = 0.06f, QuarterX = -4.6f, QuarterY = 4.95f, Hatch = new Vector3(1.4f, 4.7f, 0.65f), Strakes = 13, Inward = -0.03f, Breast = 0.85f,
			Wears = k => k < 5 ? Surface.Tarred : k == 11 || k == 9 ? Surface.Paint : Surface.Planks,
		};

		private static void AddGreat(List<BuiltinPiece> list)
		{
			list.Add(ShipsPart.CogHull, Facing.Any, "Cog Hull", b => GreatHull(b, Cog)).Ruin = b => Skeleton(b, Cog.Lines, 14, 23, 1.0f, 17f, Cog.Deck, Surface.Tarred, 0.07f, 0.22f);
			list.Add(ShipsPart.CarrackHull, Facing.Any, "Carrack Hull", b => GreatHull(b, Carrack)).Ruin = b => Skeleton(b, Carrack.Lines, 15, 29, 1.1f, 15f, Carrack.Deck, Surface.Tarred, 0.08f, 0.26f);
			list.Add(ShipsPart.GalleonHull, Facing.Any, "Galleon Hull", b => GreatHull(b, Galleon)).Ruin = b => Skeleton(b, Galleon.Lines, 16, 31, 1.2f, 13f, Galleon.Deck, Surface.Tarred, 0.08f, 0.28f);
			list.Add(ShipsPart.GhostHull, Facing.Any, "Ghost Hull", GhostHull);
			list.Add(ShipsPart.DhowHull, Facing.Any, "Dhow Hull", b => GreatHull(b, Dhow)).Ruin = b => Skeleton(b, Dhow.Lines, 12, 37, 0.95f, 17f, Dhow.Deck, Surface.Tarred, 0.05f, 0.16f);
			list.Add(ShipsPart.JunkHull, Facing.Any, "Junk Hull", b => GreatHull(b, Junk)).Ruin = b => Skeleton(b, Junk.Lines, 13, 41, 1.2f, 12f, Junk.Deck, Surface.Tarred, 0.06f, 0.18f);
			list.Add(ShipsPart.ShipCastle, Facing.Any, "Ship Castle", ShipCastle);
			list.Add(ShipsPart.WreckBow, Facing.Any, "Wrecked Bow", b => WreckPart(b, true));
			list.Add(ShipsPart.WreckStern, Facing.Any, "Wrecked Stern", b => WreckPart(b, false));
			list.Add(ShipsPart.WreckRibs, Facing.Any, "Wrecked Ribs", WreckRibs);
		}

		/// <summary>The galleon after a hundred years below: weed along its sides, rusted plates, holes that glow.</summary>
		private static void GhostHull(PieceBuilder b)
		{
			GreatShip g = Galleon;
			GreatHull(b, new GreatShip
			{
				Lines = g.Lines, Deck = g.Deck, Lower = g.Lower, QuarterX = g.QuarterX, QuarterY = g.QuarterY, PoopX = g.PoopX, PoopY = g.PoopY, ForeX = g.ForeX, ForeY = g.ForeY, Hatch = g.Hatch, Inward = g.Inward,
				Strakes = 16, Wears = k => k < 6 ? Surface.Moss : k == 9 || k == 13 ? Surface.Tarred : Surface.Planks, Sprit = g.Sprit, Gallery = true, Breast = g.Breast,
			});
			ShipLines l = g.Lines;
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < (b.Fine ? 26 : b.Middling ? 13 : 0); i++)
				{
					// Weed hangs from the wales.
					float x = -14f + i * (b.Fine ? 1.05f : 2.1f) + 1.3f * PieceBuilder.Noise(V(i, side), 3), s = l.Girth(l.Station(x, 1f), 1.5f), fall = 0.25f + 2.1f * PieceBuilder.Noise(V(i * 1.7f, side * 2f), 4) * PieceBuilder.Noise(V(i * 0.6f, side * 5f), 9);
					// Thick here, bare there.
					if (fall < 0.55f) continue;
					Vector3 top = l.At(l.Station(x, 1.7f), s) + V(0f, 0.2f, 0.12f);
					var path = new List<Vector3>();
					for (int k = 0; k <= 4; k++)
					{
						float y = top.y - fall * k / 4f, z = l.HalfAt(x, y) + 0.09f;
						path.Add(V(x + 0.05f * (float)Math.Sin(k * 1.9f + i), y, side * z));
					}
					b.Use(Surface.Moss);
					b.Tube(path, 1f, 5, Taper(5, 0.05f + 0.035f * fall, 0.012f));
				}
				for (int i = 0; i < 5; i++)
				{
					// Where planks are gone something shines.
					float x = -9f + i * 4.6f + side, y = 0.7f + 0.5f * PieceBuilder.Noise(V(i * 3f, side), 6);
					for (int k = 0; k < 3; k++)
					{
						// Three strakes stove in, each broken off where it would.
						float up = y + (k - 1) * 0.17f, from = 0.12f + 0.4f * PieceBuilder.Noise(V(i * 2.3f, k * 1.9f, side), 7), to = 0.12f + 0.4f * PieceBuilder.Noise(V(i * 1.3f, k * 2.7f, side), 8), at = l.HalfAt(x, up);
						b.Use(Surface.Tarred);
						b.Box(x - from - 0.07f, up - 0.088f, side > 0 ? at - 0.06f : -at - 0.028f, x + to + 0.07f, up + 0.088f, side > 0 ? at + 0.028f : -at + 0.06f, 0f, 0);
						b.Use(Surface.Glow);
						b.Box(x - from, up - 0.05f, side > 0 ? at - 0.05f : -at - 0.034f, x + to, up + 0.05f, side > 0 ? at + 0.034f : -at + 0.05f, 0f, 0);
					}
				}
			}
		}

		private static void GreatHull(PieceBuilder b, GreatShip g)
		{
			ShipLines l = g.Lines;
			bool hold = g.Hatch.y > g.Hatch.x, flat = l.Transom > 0f;
			Shipwright.Skin(b, l, g.Strakes, g.Lap, 0.1f, g.Wears, Surface.Planks, 26);
			if (flat) Shipwright.Transom(b, l, Surface.Planks, 0.1f);
			if (l.Blunt > 0f) Shipwright.Transom(b, l, Surface.Planks, 0.1f, 8, true);
			Shipwright.Backbone(b, l, l.Stem * 2.4f, 0.2f, g.Sprit.x > 0f || l.Blunt > 0f ? 0.1f : 0.7f, flat ? 0f : 0.2f);
			// Wales: heavy strakes that stand out and hold the ship together.
			Shipwright.Rail(b, l, 0.985f, 0.2f, 0.11f, -0.02f, 0.04f, -1f, 1f, 26);
			Shipwright.Rail(b, l, 0.80f, 0.12f, 0.17f, 0.03f, 0f, -0.995f, 0.985f, 26);
			if (g.Lap <= 0f) Shipwright.Rail(b, l, 0.68f, 0.11f, 0.16f, 0.03f, 0f, -0.995f, 0.985f, 26);
			float x0 = l.At(-1f, l.Girth(-1f, g.Deck)).x + (flat ? 0.05f : 0.5f), x1 = l.At(1f, l.Girth(1f, g.Deck)).x - 0.3f;
			Shipwright.Deck(b, l, x0, x1, g.Deck, 0.07f, Surface.Planks, hold, g.Hatch, 0.05f, 1.3f);
			Shipwright.DeckSolid(b, l, x0, x1, g.Deck, 0.12f, g.Hatch);
			Shipwright.SideSolid(b, l, g.Deck - 0.2f, 1f, l.Sheer(0f), 12, 0.18f, -1f, 1f, t => l.Sheer(t));
			Beams(b, g, x0 + 0.8f, x1 - 0.8f, g.Deck, g.Hatch);
			if (hold) Hold(b, g);
			else b.SolidBetween(-l.Length * 0.4f, -l.Draft, -l.Beam * 0.3f, l.Length * 0.33f, g.Deck - 0.2f, l.Beam * 0.3f);
			if (g.QuarterY > 0f) AfterWorks(b, g);
			if (g.ForeY > 0f) ForeWorks(b, g);
			if (flat)
			{
				float high = g.PoopY > 0f ? g.PoopY + g.Breast : g.QuarterY > 0f ? g.QuarterY + g.Breast : l.Sheer(-1f), half = g.Half(g.SternX, g.Deck);
				b.SolidBetween(g.SternX - 0.08f, g.Deck - 0.2f, -half, g.SternX + 0.12f, high, half);
			}
			if (l.Blunt > 0f)
			{
				float half = l.Half(1f);
				b.SolidBetween(g.BowX - 0.25f, g.Deck - 0.2f, -half, g.BowX, l.Sheer(1f), half);
				Eyes(b, g);
			}
			if (g.Sprit.x > 0f)
			{
				b.Use(Surface.Timber);
				float y = (g.ForeY > 0f ? g.ForeY + 0.35f : l.Sheer(1f) + 0.05f), r = l.Length * 0.0065f;
				Vector3 foot = V(g.BowX - 1.8f, y - 0.35f), tip = V(g.BowX + g.Sprit.x, y + g.Sprit.y);
				b.Round(foot, foot + (tip - foot) * 0.6f, r, r * 0.8f, b.Sides(9));
				b.Round(foot + (tip - foot) * 0.6f, tip, r * 0.8f, r * 0.45f, b.Sides(8));
				b.Use(Surface.Rope);
				Vector3 along = StructureMath.Unit(tip - foot);
				for (int i = 1; i < 5 && b.Fine; i++)
				{
					Vector3 p = foot + (tip - foot) * (0.2f + i * 0.14f);
					b.Round(p, p + along * 0.12f, r * 1.12f, r * 1.12f, 8);
				}
			}
			if (g.Beak) Beak(b, g);
		}

		/// <summary>Deck beams, seen from below.</summary>
		private static void Beams(PieceBuilder b, GreatShip g, float x0, float x1, float y, Vector3 hole)
		{
			if (b.Level > 1) return;
			int count = Math.Max(1, (int)((x1 - x0) / (b.Fine ? 1.25f : 2.5f)));
			b.Use(Surface.Timber);
			for (int i = 0; i <= count; i++)
			{
				float x = x0 + (x1 - x0) * i / count, half = g.Half(x, y - 0.1f) - 0.12f;
				if (half < 0.3f) continue;
				if (hole.y > hole.x && x > hole.x - 0.1f && x < hole.y + 0.1f)
				{
					b.Box(x - 0.07f, y - 0.2f, -half, x + 0.07f, y - 0.07f, -hole.z - 0.05f, 0.015f, 2);
					b.Box(x - 0.07f, y - 0.2f, hole.z + 0.05f, x + 0.07f, y - 0.07f, half, 0.015f, 2);
				}
				else b.Box(x - 0.07f, y - 0.2f, -half, x + 0.07f, y - 0.07f, half, 0.015f, 2);
			}
		}

		/// <summary>The floor of the hold, its frames, and what keeps a body inside the skin.</summary>
		private static void Hold(PieceBuilder b, GreatShip g)
		{
			ShipLines l = g.Lines;
			float x0 = -l.Length * 0.34f, x1 = l.Length * 0.30f;
			Func<float, float> width = x => l.HalfAt(x, g.Lower) - 0.02f;
			Shipwright.Deck(b, l, x0, x1, g.Lower, 0.05f, Surface.Planks, false, default, 0.06f, 1.4f, width);
			Shipwright.DeckSolid(b, l, x0, x1, g.Lower, 0.3f, default, 1.6f, width);
			Shipwright.SideSolid(b, l, g.Lower - 0.1f, g.Deck - 0.1f, (g.Lower + g.Deck) * 0.5f, 10, 0.2f, -0.72f, 0.72f);
			foreach (float x in new[] { x0, x1 })
			{
				float low = g.Half(x, g.Lower) - 0.05f, high = g.Half(x, g.Deck - 0.08f) - 0.1f;
				Shipwright.Bulkhead(b, x, g.Lower, g.Deck - 0.07f, low, high, 0f);
			}
			if (!b.Middling) return;
			b.Use(Surface.Timber);
			for (float x = x0 + 0.7f; x < x1 - 0.3f; x += b.Fine ? 1.4f : 2.8f)
			{
				// Frames stand along the sides from the floor to the deck, with a knee under it.
				for (int side = -1; side <= 1; side += 2)
				{
					Vector3 a = V(x, g.Lower, side * (l.HalfAt(x, g.Lower) - 0.15f)), m = V(x, (g.Lower + g.Deck) * 0.5f, side * (l.HalfAt(x, (g.Lower + g.Deck) * 0.5f) - 0.15f)), c = V(x, g.Deck - 0.1f, side * (l.HalfAt(x, g.Deck - 0.1f) - 0.15f));
					b.Beam(a, m, 0.14f, 0.12f, V(1f, 0f, 0f), 0.015f);
					b.Beam(m, c, 0.14f, 0.12f, V(1f, 0f, 0f), 0.015f);
					if (b.Fine) b.Beam(m + V(0f, 0.35f), V(x, g.Deck - 0.16f, c.z - side * 0.55f), 0.1f, 0.12f, V(1f, 0f, 0f), 0.015f);
				}
			}
		}

		/// <summary>A deck between the upper works at a height, with its beams and its solid.</summary>
		private static void UpperDeck(PieceBuilder b, GreatShip g, float x0, float x1, float y)
		{
			Func<float, float> width = x => g.Half(x, y);
			Shipwright.Deck(b, g.Lines, x0, x1, y, 0.07f, Surface.Planks, true, default, 0.05f, 1.2f, width);
			Shipwright.DeckSolid(b, g.Lines, x0, x1, y, 0.12f, default, 1.4f, width);
			Beams(b, g, x0 + 0.5f, x1 - 0.5f, y, default);
			// The nosing at its open edge.
			bool aft = x1 < 0f;
			float edge = aft ? x1 : x0, half = g.Half(edge, y) - 0.03f;
			b.Use(Surface.Timber);
			b.Box(edge - 0.08f, y - 0.16f, -half, edge + 0.08f, y + 0.02f, half, 0.02f, 2);
		}

		/// <summary>Boxes that follow the upper works between two stations.</summary>
		private static void WorksSolid(PieceBuilder b, GreatShip g, float x0, float x1, float y0, float y1)
		{
			int chords = Math.Max(2, (int)((x1 - x0) / 1.8f));
			float mid = (y0 + y1) * 0.5f;
			for (int i = 0; i < chords; i++)
			{
				float xa = x0 + (x1 - x0) * i / chords, xc = x0 + (x1 - x0) * (i + 1) / chords, za = g.Half(xa, mid), zc = g.Half(xc, mid);
				float yaw = StructureMath.YawAlong(V(xc - xa, 0f, zc - za)), length = (float)Math.Sqrt((xc - xa) * (xc - xa) + (zc - za) * (zc - za)) + 0.05f;
				b.Solid(V((xa + xc) * 0.5f, mid, (za + zc) * 0.5f), V(length, y1 - y0, 0.18f), 0f, yaw);
				b.Solid(V((xa + xc) * 0.5f, mid, -(za + zc) * 0.5f), V(length, y1 - y0, 0.18f), 0f, -yaw);
			}
		}

		/// <summary>The rail across the open edge of a raised deck; it leaves room for a stair on each side.</summary>
		private static void EdgeRail(PieceBuilder b, GreatShip g, float x, float below, float y)
		{
			float z = g.StairZ(x, below) - 0.52f;
			Shipwright.Railing(b, new[] { V(x, y, -z), V(x, y, z) }, 0.92f, 0.7f);
			float half = g.Half(x, y) - 0.05f, outer = g.StairZ(x, below) + 0.52f;
			for (int side = -1; side <= 1; side += 2)
			{
				if (half - outer > 0.12f) Shipwright.Railing(b, new[] { V(x, y, side * outer), V(x, y, side * half) }, 0.92f, 0.7f);
			}
		}

		/// <summary>The high stern: one or two raised decks, the sides that carry them, cabins below with their doors, and the stern itself.</summary>
		private static void AfterWorks(PieceBuilder b, GreatShip g)
		{
			ShipLines l = g.Lines;
			bool poop = g.PoopY > 0f;
			float stern = g.SternX, tq = l.Station(g.QuarterX, l.SheerAt(g.QuarterX).y - 0.02f), tp = poop ? l.Station(g.PoopX, l.SheerAt(g.PoopX).y - 0.02f) : -1f;
			float breast = g.Breast, quarterTop = g.QuarterY + breast, poopTop = g.PoopY + breast;
			// The rail of the sides sweeps down to the waist in a curve instead of a step.
			float SweepDown(float x) => Math.Max(0f, Math.Min(1f, (g.QuarterX - x) / 0.9f));
			Shipwright.Works(b, l, tp, tq, x => quarterTop - (1f - SweepDown(x)) * (1f - SweepDown(x)) * 0.25f, g.Inward, 0.1f, Surface.Planks, Surface.Planks, 8);
			if (poop) Shipwright.Works(b, l, -1f, tp, x => poopTop, g.Inward, 0.1f, Surface.Planks, Surface.Planks, 6);
			WorksCap(b, g, poop ? g.PoopX : stern, g.QuarterX, quarterTop);
			if (poop) WorksCap(b, g, stern, g.PoopX, poopTop);
			WorksBand(b, g, stern, g.QuarterX, g.QuarterY - 0.05f, 0.18f, Surface.Timber);
			if (poop) WorksBand(b, g, stern, g.PoopX, g.PoopY - 0.05f, 0.18f, Surface.Timber);
			if (g.Gallery) WorksBand(b, g, stern, g.QuarterX, g.QuarterY + 0.32f, 0.26f, Surface.Paint, 0.025f);
			UpperDeck(b, g, stern + 0.05f, g.QuarterX, g.QuarterY);
			if (poop) UpperDeck(b, g, stern + 0.05f, g.PoopX, g.PoopY);
			WorksSolid(b, g, stern, g.QuarterX, g.Deck, quarterTop);
			if (poop) WorksSolid(b, g, stern, g.PoopX, quarterTop, poopTop);
			CabinWall(b, g, g.QuarterX - 0.12f, g.Deck, g.QuarterY);
			if (poop) CabinWall(b, g, g.PoopX - 0.12f, g.QuarterY, g.PoopY);
			EdgeRail(b, g, g.QuarterX - 0.05f, g.Deck, g.QuarterY);
			if (poop) EdgeRail(b, g, g.PoopX - 0.05f, g.QuarterY, g.PoopY);
			Stern(b, g, poop ? poopTop : quarterTop);
		}

		private static void CabinWall(PieceBuilder b, GreatShip g, float x, float y0, float y1)
		{
			float low = g.Half(x, y0) - 0.04f, high = g.Half(x, y1) - 0.06f;
			Shipwright.Bulkhead(b, x, y0, y1 - 0.07f, low, high, 2.2f);
			if (!b.Fine) return;
			// Two small windows beside the door.
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 1.05f;
				if (Math.Abs(z) + 0.4f > g.StairZ(x, y0) - 0.4f) continue;
				Pane(b, V(x + (x < 0f ? 0.05f : -0.05f), y0 + 1.35f, z), 0.24f, 0.28f, x < 0f);
				Pane(b, V(x + (x < 0f ? -0.05f : 0.05f), y0 + 1.35f, z), 0.24f, 0.28f, x >= 0f);
			}
		}

		/// <summary>A framed window in a wall across the ship; it looks to +x or to −x.</summary>
		private static void Pane(PieceBuilder b, Vector3 at, float half, float tall, bool fore, bool gilt = false)
		{
			b.Push(at, V(0f, fore ? 90f : -90f));
			b.Use(Surface.Glass);
			b.Quad(V(half, -tall, 0.012f), V(half, tall, 0.012f), V(-half, tall, 0.012f), V(-half, -tall, 0.012f));
			b.Use(gilt ? Surface.Gilded : Surface.Timber);
			b.Box(-half - 0.06f, tall, 0f, half + 0.06f, tall + 0.07f, 0.06f, 0.01f, 0);
			b.Box(-half - 0.08f, -tall - 0.07f, 0f, half + 0.08f, -tall, 0.09f, 0.01f, 0);
			for (int k = -1; k <= 1; k += 2) b.Box(k * (half + 0.03f) - 0.03f, -tall, 0f, k * (half + 0.03f) + 0.03f, tall, 0.05f, 0.008f, 1);
			if (b.Fine)
			{
				b.Box(-0.012f, -tall, 0.005f, 0.012f, tall, 0.03f, 0f, 1);
				b.Box(-half, -0.012f + tall * 0.2f, 0.005f, half, 0.012f + tall * 0.2f, 0.03f, 0f, 0);
			}
			b.Pop();
		}

		/// <summary>The rail on top of the upper works.</summary>
		private static void WorksCap(PieceBuilder b, GreatShip g, float x0, float x1, float y) => WorksBand(b, g, x0, x1, y - 0.03f, 0.1f, Surface.Timber, 0.06f, 0.2f);

		/// <summary>A band along both sides of the upper works at a height.</summary>
		private static void WorksBand(PieceBuilder b, GreatShip g, float x0, float x1, float y, float high, Surface surface, float push = 0.05f, float wide = 0.1f)
		{
			int count = b.Fine ? 8 : b.Middling ? 5 : 3;
			b.Use(surface);
			for (int side = 0; side < 2; side++)
			{
				b.Push(Vector3.zero, default, V(1f, 1f, side == 0 ? 1f : -1f));
				var rings = new List<Vector3[]>();
				for (int i = 0; i <= count; i++)
				{
					float x = x0 + (x1 - x0) * i / count, z = g.Half(x, y) + push;
					rings.Add(new[] { V(x, y, z - wide), V(x, y + high, z - wide), V(x, y + high, z), V(x, y, z) });
				}
				Shipwright.Timber(b, rings);
				b.Pop();
			}
		}

		/// <summary>The face the ship shows to whoever follows it: a panel over the transom, windows, pilasters, a carved top.</summary>
		private static void Stern(PieceBuilder b, GreatShip g, float top)
		{
			ShipLines l = g.Lines;
			float x = g.SternX, sheer = l.Sheer(-1f), low = l.Half(-1f), high = g.Half(x, top);
			b.Use(Surface.Planks);
			b.Quad(V(x, sheer, -low), V(x, top, -high), V(x, top, high), V(x, sheer, low), 0);
			b.Quad(V(x + 0.1f, sheer, low), V(x + 0.1f, top, high), V(x + 0.1f, top, -high), V(x + 0.1f, sheer, -low), 0);

			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2) b.Beam(V(x + 0.02f, sheer - 0.4f, k * (low - 0.02f)), V(x + 0.02f, top + 0.05f, k * (high - 0.02f)), 0.18f, 0.18f, V(1f, 0f, 0f), 0.03f);
			// The top of the stern board rises in a curve.
			int steps = b.Fine ? 10 : 4;
			var arch = new List<Vector2> { V2(-high - 0.05f, top - 0.12f) };
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps * 2f - 1f;
				arch.Add(V2(t * (high + 0.05f), top + 0.42f * (1f - t * t)));
			}
			arch.Add(V2(high + 0.05f, top - 0.12f));
			arch.Reverse();
			b.Push(V(x + 0.03f, 0f), V(0f, 90f));
			b.Use(g.Gallery ? Surface.Paint : Surface.Planks);
			b.Extrude(arch, -0.08f, 0.08f, 0.015f, 0);
			b.Pop();
			if (g.Gallery)
			{
				b.Use(Surface.Gilded);
				var rim = new List<Vector3>();
				for (int i = 0; i <= steps; i++)
				{
					float t = i / (float)steps * 2f - 1f;
					rim.Add(V(x - 0.06f, top + 0.44f * (1f - t * t), t * (high + 0.06f)));
				}
				b.Tube(rim, 0.05f, 6);
				// A sun with rays in the middle of the board.
				float cy = top + 0.08f;
				b.Round(V(x - 0.04f, cy), V(x - 0.16f, cy), 0.2f, 0.12f, b.Sides(12));
				for (int i = 0; i < 12 && b.Fine; i++)
				{
					double a = i * Tau / 12.0;
					Vector3 d = V(0f, (float)Math.Cos(a), (float)Math.Sin(a));
					b.Beam(V(x - 0.08f, cy) + d * 0.2f, V(x - 0.08f, cy) + d * (i % 2 == 0 ? 0.36f : 0.3f), 0.05f, 0.03f, V(1f, 0f, 0f));
				}
			}
			Windows(b, g, g.Deck, g.QuarterY);
			if (g.PoopY > 0f) Windows(b, g, g.QuarterY, g.PoopY);
		}

		/// <summary>One storey of stern windows between two decks, in a shallow gallery when the ship is a proud one.</summary>
		private static void Windows(PieceBuilder b, GreatShip g, float y0, float y1)
		{
			float mid = y0 + 1.3f, x = g.SternX, half = Math.Min(g.Half(x, y0 + 0.9f), g.Half(x, y1)) - 0.35f, back = 0f;
			// Under the sheer the transom leans; windows stand upright before it.
			float lean = x - g.Lines.At(-1f, g.Lines.Girth(-1f, Math.Min(g.Lines.Sheer(-1f), y0 + 0.8f))).x;
			if (g.Gallery)
			{
				back = 0.42f;
				b.Use(Surface.Planks);
				b.Box(x - back, y0 + 0.62f, -half - 0.1f, x + 0.02f, y0 + 0.78f, half + 0.1f, 0.02f, 2);
				b.Box(x - back, y0 + 0.78f, -half, x + 0.02f, y1 - 0.12f, half, 0f, 2, PieceBuilder.Faces.Right);
				b.Box(x - back - 0.08f, y1 - 0.12f, -half - 0.1f, x + 0.02f, y1 + 0.02f, half + 0.1f, 0.03f, 2);
				b.Use(Surface.Gilded);
				b.Box(x - back - 0.05f, y0 + 0.66f, -half - 0.12f, x - back, y0 + 0.74f, half + 0.12f, 0.015f, 2);
				b.Box(x - back - 0.12f, y1 - 0.07f, -half - 0.12f, x - back - 0.07f, y1 - 0.01f, half + 0.12f, 0.012f, 2);
				b.Use(Surface.Timber);
				int brackets = Math.Max(2, (int)(half * 2f / 1.1f));
				for (int i = 0; i <= brackets && b.Middling; i++)
				{
					float z = -half + half * 2f * i / brackets;
					b.Beam(V(x - lean + 0.02f, y0 + 0.1f, z), V(x - back + 0.08f, y0 + 0.62f, z), 0.12f, 0.12f, V(0f, 0f, 1f), 0.03f);
				}
			}
			int windows = Math.Max(2, (int)(half * 2f / 0.95f));
			float each = half * 2f / windows;
			for (int i = 0; i < windows; i++)
			{
				float z = -half + each * (i + 0.5f);
				Pane(b, V(x - back - 0.005f, mid, z), Math.Min(0.3f, each * 0.5f - 0.12f), 0.36f, false, g.Gallery);
				Pane(b, V(x + 0.1f, mid, z), Math.Min(0.3f, each * 0.5f - 0.12f), 0.36f, true);
			}
			b.Mark(MarkKind.Window, V(x - back - 0.1f, mid));
		}

		/// <summary>The forecastle: a raised deck over a small room at the bow.</summary>
		private static void ForeWorks(PieceBuilder b, GreatShip g)
		{
			ShipLines l = g.Lines;
			float tf = l.Station(g.ForeX, l.SheerAt(g.ForeX).y - 0.02f), top = g.ForeY + g.Breast, end = g.BowX - 0.35f;
			Shipwright.Works(b, l, tf, 1f, x => top, g.Inward, 0.1f, Surface.Planks, Surface.Planks, 9);
			WorksCap(b, g, g.ForeX, end, top);
			WorksBand(b, g, g.ForeX, end, g.ForeY - 0.05f, 0.18f, Surface.Timber);
			if (g.Gallery) WorksBand(b, g, g.ForeX, end, g.ForeY + 0.32f, 0.26f, Surface.Paint, 0.025f);
			UpperDeck(b, g, g.ForeX, end, g.ForeY);
			WorksSolid(b, g, g.ForeX, end, g.Deck, top);
			CabinWall(b, g, g.ForeX + 0.12f, g.Deck, g.ForeY);
			EdgeRail(b, g, g.ForeX + 0.05f, g.Deck, g.ForeY);
			b.Use(Surface.Timber);
			// The stem post runs up between both sides.
			b.Box(g.BowX - 0.2f, l.Sheer(1f) - 0.1f, -0.13f, g.BowX + 0.08f, top + 0.12f, 0.13f, 0.03f, 1);
			b.SolidBetween(g.BowX - 0.5f, g.Deck, -0.4f, g.BowX, top, 0.4f);
		}

		/// <summary>The knee of the head: a curved timber under the bowsprit, rails that sweep from it to the bow, a carved beast.</summary>
		private static void Beak(PieceBuilder b, GreatShip g)
		{
			ShipLines l = g.Lines;
			float y = g.Deck + 0.35f;
			Vector3 stem = l.At(1f, l.Girth(1f, y - 0.5f)), tip = V(g.BowX + 3.4f, y + 1.0f);
			b.Use(Surface.Timber);
			var knee = PieceBuilder.Smooth(new[] { V(stem.x - 0.1f, y - 1.2f), V(stem.x + 0.8f, y - 0.4f), V(g.BowX + 1.8f, y + 0.25f), tip }, b.Fine ? 4 : 2);
			b.Sweep(knee, new[] { V2(-0.1f, -0.22f), V2(-0.1f, 0.22f), V2(0.1f, 0.22f), V2(0.1f, -0.22f) }, Up, Taper(knee.Count, 1.2f, 0.7f));
			for (int side = -1; side <= 1; side += 2)
			{
				for (int row = 0; row < 2; row++)
				{
					float up = row * 0.55f, from = g.BowX - 1.1f;
					var rail = PieceBuilder.Smooth(new[] { V(from, y + 0.55f + up, side * (g.Half(from, y + 0.55f) + 0.05f)), V(g.BowX + 0.5f, y + 0.30f + up * 0.9f, side * 0.95f), V(g.BowX + 1.9f, y + 0.45f + up * 0.7f, side * 0.45f), V(tip.x - 0.25f, tip.y + 0.05f + up * 0.25f, side * 0.1f) }, b.Fine ? 4 : 2);
					b.Use(row == 0 ? Surface.Timber : Surface.Gilded);
					b.Sweep(rail, new[] { V2(-0.05f, -0.07f), V2(-0.05f, 0.07f), V2(0.05f, 0.07f), V2(0.05f, -0.07f) }, Up, Taper(rail.Count, 1f, 0.7f));
				}
			}
			b.Use(Surface.Planks);
			for (int i = 0; i < 9 && b.Middling; i++)
			{
				// A grating to stand on.
				float t = i / 8f, x = g.BowX + 0.1f + t * 2.2f, w = 0.95f - t * 0.6f;
				b.Box(x - 0.07f, y + 0.24f + t * 0.12f, -w, x + 0.07f, y + 0.30f + t * 0.12f, w, 0.01f, 2);
			}
			b.Use(Surface.Gilded);
			// A sea lion rears at the end.
			Neck(b, PieceBuilder.Smooth(new[] { tip + V(-0.7f, 0.1f), tip + V(0f, 0.35f), tip + V(0.25f, 0.8f), tip + V(0.55f, 1.0f), tip + V(0.85f, 0.92f) }, b.Fine ? 3 : 1), new[] { 0.16f, 0.24f, 0.20f, 0.17f, 0.07f }, new[] { 0.16f, 0.26f, 0.22f, 0.2f, 0.08f });
		}

		/// <summary>Painted eyes, so that the ship sees its way.</summary>
		private static void Eyes(PieceBuilder b, GreatShip g)
		{
			ShipLines l = g.Lines;
			for (int side = -1; side <= 1; side += 2)
			{
				float t = 0.86f, s = l.Girth(t, l.Sheer(t) - 0.75f);
				Vector3 p = l.At(t, s), n = l.Out(t, s);
				p.z *= side;
				n.z *= side;
				b.Use(Surface.Paint);
				b.Round(p - n * 0.05f, p + n * 0.05f, 0.36f, 0.33f, b.Sides(16));
				b.Use(Swatch.Soot);
				b.Round(p, p + n * 0.075f, 0.17f, 0.15f, b.Sides(12));
			}
		}

		/// <summary>A castle on posts: its floor 2.4 m up, a parapet with battlements, a gap for a stair at the −z end of the +x side.</summary>
		private static void ShipCastle(PieceBuilder b)
		{
			const float x = 2.1f, z = 2.5f, y = 2.4f;
			b.Use(Surface.Timber);
			for (int i = -1; i <= 1; i++)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					b.Box(i * (x - 0.12f) - 0.09f, -0.1f, side * (z - 0.25f) - 0.09f, i * (x - 0.12f) + 0.09f, y - 0.2f, side * (z - 0.25f) + 0.09f, 0.02f, 1);
					b.SolidBetween(i * (x - 0.12f) - 0.09f, -0.1f, side * (z - 0.25f) - 0.09f, i * (x - 0.12f) + 0.09f, y - 0.2f, side * (z - 0.25f) + 0.09f);
					if (b.Middling && i != 0) b.Beam(V(i * (x - 0.15f), y - 0.9f, side * (z - 0.25f)), V(i * (x - 0.85f), y - 0.22f, side * (z - 0.25f)), 0.1f, 0.12f, V(0f, 0f, 1f), 0.02f);
				}
				b.Box(i * (x - 0.12f) - 0.1f, y - 0.22f, -z, i * (x - 0.12f) + 0.1f, y - 0.05f, z, 0.02f, 2);
			}
			b.Use(Surface.Planks);
			int boards = b.Fine ? 14 : 5;
			for (int i = 0; i < boards; i++) b.Box(-x, y - 0.05f, -z + 2f * z * i / boards + 0.006f, x, y, -z + 2f * z * (i + 1) / boards - 0.006f, 0.006f, 0);
			b.SolidBetween(-x, y - 0.15f, -z, x, y, z);
			void Wall(Vector3 a, Vector3 c)
			{
				Vector3 d = c - a;
				float length = StructureMath.Length(d);
				b.Push(a, V(0f, StructureMath.YawAlong(d)));
				b.Use(Surface.Planks);
				b.Box(0f, 0f, -0.04f, length, 0.62f, 0.04f, 0.01f, 0);
				int teeth = Math.Max(1, (int)Math.Round(length / 1.0f));
				for (int i = 0; i < teeth; i++)
				{
					float w = length / teeth;
					b.Use(Surface.Paint);
					b.Box(w * i + w * 0.2f, 0.62f, -0.04f, w * i + w * 0.8f, 1.02f, 0.04f, 0.015f, 1);
				}
				b.Use(Surface.Timber);
				b.Box(-0.05f, 0.56f, -0.07f, length + 0.05f, 0.66f, 0.07f, 0.015f, 0);
				if (b.Fine) b.Box(0f, 0.02f, -0.06f, length, 0.12f, 0.06f, 0.012f, 0);
				b.SolidBetween(0f, 0f, -0.07f, length, 1.0f, 0.07f);
				b.Pop();
			}
			Wall(V(-x, y, -z), V(x, y, -z));
			Wall(V(-x, y, z), V(x, y, z));
			Wall(V(-x, y, -z), V(-x, y, z));
			Wall(V(x, y, -z + 1.35f), V(x, y, z));
		}

		/// <summary>One end of a great ship that broke on a reef: planks torn away towards the break, frames bare, decks open.</summary>
		private static void WreckPart(PieceBuilder b, bool bow)
		{
			GreatShip g = Carrack;
			ShipLines l = g.Lines;
			float sign = bow ? 1f : -1f, edge = bow ? 1.0f : -0.6f;
			float Left(float t) => (sign * t - 0.04f) * 3.2f;
			Shipwright.Torn(b, l, g.Strakes, 0.08f, (t, s, side) => Math.Min(1.1f, Left(t) + 0.25f - s * (side == 0 ? 0.25f : 0.55f)), Surface.Tarred, 28, bow ? 43 : 47);
			b.Use(Surface.Timber);
			// Its half of the backbone.
			var keel = new List<Vector3>();
			for (int i = 0; i <= 6; i++) keel.Add(MiddleOf(l.At(sign * i / 6f, 0f)));
			for (int i = 1; i <= 6; i++) keel.Add(MiddleOf(l.At(sign, i / 6f)));
			b.Sweep(keel, new[] { V2(-0.13f, -0.16f), V2(-0.13f, 0.16f), V2(0.13f, 0.16f), V2(0.13f, -0.16f) }, V(0f, 0f, 1f));
			for (int i = 0; i < 9 && b.Middling; i++)
			{
				float x = edge + sign * i * 1.05f;
				Shipwright.Rib(b, l, l.Station(x, l.SheerAt(x).y - 0.05f), 0.2f, 0.2f, 0.09f, Math.Min(1f, 0.45f + i * 0.12f), Math.Min(1f, 0.62f + i * 0.09f), b.Fine ? 6 : 3);
			}
			float near = edge + sign * 1.6f, far = bow ? l.At(1f, l.Girth(1f, g.Deck)).x - 0.4f : l.At(-1f, l.Girth(-1f, g.Deck)).x + 0.1f;
			TornDeck(b, g, near, far, g.Deck);
			if (bow)
			{
				Vector3 foot = V(g.BowX - 1.8f, l.Sheer(1f) - 0.2f), tip = V(g.BowX + 3.1f, l.Sheer(1f) + 1.4f);
				b.Use(Surface.Timber);
				b.Round(foot, tip, 0.17f, 0.13f, b.Sides(9));
				b.Round(tip, tip + V(0.5f, 0.05f), 0.12f, 0.01f, 5);
				b.SolidBetween(4f, -l.Draft, -2f, g.BowX - 1.2f, g.Deck, 2f);
			}
			else
			{
				float tq = l.Station(g.QuarterX, l.SheerAt(g.QuarterX).y - 0.02f), top = g.QuarterY + 0.7f;
				Shipwright.Transom(b, l, Surface.Planks, 0.1f);
				Shipwright.Works(b, l, -1f, tq, x => top - 1.5f * Math.Max(0f, (x + 8.5f) / 4f), g.Inward, 0.1f, Surface.Planks, Surface.Planks, 8);
				CabinWall(b, g, g.QuarterX - 0.12f, g.Deck, g.QuarterY);
				TornDeck(b, g, g.QuarterX, g.SternX + 0.1f, g.QuarterY);
				Stern(b, new GreatShip { Lines = l, Deck = g.Deck, QuarterY = g.QuarterY, Gallery = true, Inward = g.Inward }, top);
				b.SolidBetween(g.SternX, -l.Draft, -2.2f, -6f, g.Deck, 2.2f);
			}
		}

		private static Vector3 MiddleOf(Vector3 p) => new Vector3(p.x, p.y, 0f);

		/// <summary>Boards that still lie on the beams of a wreck; fewer of them near the break.</summary>
		private static void TornDeck(PieceBuilder b, GreatShip g, float near, float far, float y)
		{
			float dir = far > near ? 1f : -1f, length = Math.Abs(far - near);
			b.Use(Surface.Timber);
			for (float d = 0f; d < length; d += b.Fine ? 1.1f : 2.2f)
			{
				float x = near + dir * d, half = g.Half(x, y - 0.1f) - 0.1f;
				if (half > 0.3f) b.Box(x - 0.08f, y - 0.2f, -half, x + 0.08f, y - 0.05f, half, 0.015f, 2);
			}
			b.Use(Surface.Planks);
			for (int i = 0; i < 14; i++)
			{
				float z = -3.4f + i * 0.52f, start = near + dir * length * Math.Max(0f, PieceBuilder.Noise(V(i * 1.7f, y), 5) * 0.8f - 0.12f), end = far;
				// A board ends where the hull draws in.
				while (dir * (end - start) > 0.4f && g.Half(end, y) < Math.Abs(z) + 0.3f) end -= dir * 0.4f;
				if (dir * (end - start) < 0.6f || g.Half(start, y) < Math.Abs(z) + 0.3f) continue;
				b.Box(Math.Min(start, end), y - 0.05f, z - 0.25f, Math.Max(start, end), y, z + 0.25f, 0.01f, 0);
			}
		}

		/// <summary>The middle of a wreck: a keel in the sand and frames that stand out of it like the ribs of a beast, 9 m long.</summary>
		private static void WreckRibs(PieceBuilder b)
		{
			ShipLines l = Carrack.Lines;
			b.Push(V(0f, 1.1f), V(8f, 0f, 0f));
			b.Use(Surface.Timber);
			b.Box(-4.6f, -l.Draft - 0.2f, -0.15f, 4.6f, -l.Draft + 0.15f, 0.15f, 0.03f, 0);
			for (int i = 0; i < 9; i++)
			{
				float x = -4.2f + i * 1.05f, left = 0.35f + 0.6f * PieceBuilder.Noise(V(i * 2.3f, 0f), 7), right = 0.4f + 0.6f * PieceBuilder.Noise(V(i * 1.9f, 5f), 8);
				if (!b.Middling && i % 2 == 1) continue;
				// Four of them still reach up to the deck and carry what is left of it.
				if (i >= 2 && i <= 5) left = right = Math.Min(1f, l.Girth(l.Station(x, 1f), Carrack.Deck) + 0.06f);
				Shipwright.Rib(b, l, l.Station(x, 1f), 0.2f, 0.22f, 0.08f, left, right, b.Fine ? 7 : 3);
			}
			Shipwright.Torn(b, l, 12, 0.08f, (t, s, side) => Math.Abs(t) > 0.36f ? -1f : 0.95f - s * (side == 0 ? 0.8f : 1.1f), Surface.Tarred, 26, 53);
			// The deck: beams from side to side, boards over them on one half, the rest fallen through.
			b.Use(Surface.Timber);
			for (int i = 2; i <= 5; i++)
			{
				float x = -4.2f + i * 1.05f, half = Carrack.Half(x, Carrack.Deck - 0.2f) - 0.12f;
				// One has broken and hangs by its end.
				if (i == 4) b.Beam(V(x, Carrack.Deck - 0.16f, -half), V(x + 0.25f, 0.2f, 0.7f), 0.2f, 0.2f, V(0f, 1f, 0f), 0.02f);
				else b.Box(x - 0.1f, Carrack.Deck - 0.27f, -half, x + 0.1f, Carrack.Deck - 0.07f, half, 0.02f, 2);
			}
			b.Use(Surface.Planks);
			for (int i = 0; i < 8; i++)
			{
				float z = -3.2f + i * 0.42f, from = -2.3f - 0.9f * PieceBuilder.Noise(V(i * 1.3f, 2f), 12), to = -1.0f + 2.6f * PieceBuilder.Noise(V(i * 1.7f, 9f), 13) - i * 0.12f;
				if (Carrack.Half(from, Carrack.Deck) < Math.Abs(z) + 0.3f || PieceBuilder.Noise(V(i * 2.1f, 4f), 14) < 0.3f) continue;
				b.Box(from, Carrack.Deck - 0.07f, z - 0.2f, to, Carrack.Deck - 0.01f, z + 0.2f, 0.01f, 0);
			}
			for (int i = 0; i < 5 && b.Middling; i++)
			{
				// Boards that slid down into the hold and lean where they stopped.
				float x = -2.6f + i * 1.25f;
				b.Beam(V(x, 1.5f + 0.5f * PieceBuilder.Noise(V(i, 3f), 15), 1.9f - 0.2f * i), V(x + 0.5f - 0.3f * i % 0.7f, -1.5f, -0.5f + 0.3f * i), 0.3f, 0.05f, V(1f, 0f, 0f), 0f);
			}
			b.Pop();
			// What it carried, half drowned in sand and shingle between the ribs.
			b.Use(Surface.Earth);
			var bed = new Vector3[9, 7];
			for (int i = 0; i < 9; i++)
			{
				for (int j = 0; j < 7; j++)
				{
					float u = i / 4f - 1f, w = 1f - j / 3f, high = (1f - u * u) * (1f - w * w);
					bed[i, j] = V(u * 4.4f, -0.42f + high * (0.5f + 0.35f * PieceBuilder.Noise(V(i * 0.9f, j * 0.9f), 16)), w * 2.3f);
				}
			}
			b.Net(bed, 60f);
			for (int i = 0; i < 5 && b.Middling; i++)
			{
				float x = -3.1f + i * 1.45f, z = (i % 2 == 0 ? 1f : -1f) * (0.35f + 0.6f * PieceBuilder.Noise(V(i * 3f, 1f), 17));
				b.Push(V(x, 0.12f, z), V(i % 2 == 0 ? 68f : 14f, i * 67f, i * 9f - 14f));
				b.Use(Surface.Furniture);
				b.Lathe(Vector3.zero, new[] { V2(0f, -0.4f), V2(0.24f, -0.4f), V2(0.31f, -0.12f), V2(0.31f, 0.12f), V2(0.24f, 0.4f), V2(0f, 0.38f) }, b.Sides(12), crease: 40f);
				b.Use(Swatch.Iron);
				foreach (float y in new[] { -0.24f, 0.2f }) b.Lathe(V(0f, y), new[] { V2(0.3f, 0f), V2(0.315f, 0.01f), V2(0.315f, 0.05f), V2(0.3f, 0.06f) }, b.Sides(12));
				b.Pop();
			}
			b.SolidBetween(-4.6f, -1.5f, -1.6f, 4.6f, 1.2f, 1.6f);
		}
	}
}
