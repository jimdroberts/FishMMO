using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Sky family, 560 to 599. Numbers are stored in designs: append, never renumber.</summary>
	public enum SkyPart
	{
		/// <summary>A long gasbag, 20 m along x and 6.4 m across, its middle at the pivot.</summary>
		Envelope = 560,
		/// <summary>A round gasbag 8 m across; its mouth at the pivot, its crown 9.6 m up.</summary>
		Balloon = 561,
		/// <summary>The same with its air let out, lying along −x from the mouth at the pivot.</summary>
		BalloonFlat = 562,
		Basket = 563,
		/// <summary>A fan of battens and sailcloth, 4.6 m out along +z from its root at the pivot.</summary>
		Wing = 564,
		/// <summary>An upright fan behind a stern, 3.4 m towards −x.</summary>
		TailFan = 565,
		/// <summary>Four blades 2.6 m across about an axle along x.</summary>
		Airscrew = 566,
		SkiffHull = 567,
		/// <summary>A crystal in a cradle of brass that pulls upward; the cradle's foot at the pivot.</summary>
		LiftStone = 568,
		/// <summary>The gondola of an airship: 13 m along x, its deck at the pivot, a cabin amidships.</summary>
		Gondola = 569,
		/// <summary>4 m of a square timber tower, 6 m wide, its foot at the pivot.</summary>
		TowerTier = 570,
		/// <summary>2 × 2 m of planks on joists, its top at the pivot.</summary>
		SkyDeck = 571,
		/// <summary>A railed walk 6 m out along +z, on struts that go back to a tower.</summary>
		MooringArm = 572,
		/// <summary>3 m up and 3.75 m towards −z, with rails on both sides.</summary>
		SkyStair = 573,
		/// <summary>1.5 m along x and 2.4 m along z with rails on +x and +z, its top at the pivot.</summary>
		StairLanding = 574,
		/// <summary>Two posts with braces under a landing: 3 m down from the pivot.</summary>
		LandingPosts = 575,
		/// <summary>An island of rock in the air, 12 m across, its green top at the pivot.</summary>
		Isle = 576,
		IsleRock = 577,
		GroundAnchor = 578,
		/// <summary>4 m of a slender mast of lattice, its foot at the pivot.</summary>
		MastTier = 579,
		MastHead = 580,
		WindVane = 581,
		WindSock = 582,
		/// <summary>A burner of brass under a balloon's mouth.</summary>
		Burner = 583,
		/// <summary>4 m of chain straight up from the pivot.</summary>
		RockChain = 584,
	}

	internal static partial class SkyParts
	{
		private const double Tau = Math.PI * 2.0;
		private static readonly Vector3 Up = new Vector3(0f, 1f, 0f), Right = new Vector3(1f, 0f, 0f), Ahead = new Vector3(0f, 0f, 1f);

		internal static void Add(List<BuiltinPiece> list)
		{
			AddShips(list);
			AddDocks(list);
		}

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);
		private static Vector2 V2(float x, float y) => new Vector2(x, y);
		private static float Mix(float a, float b, float t) => a + (b - a) * t;
		private static float Sin(double turn) => (float)Math.Sin(turn * Tau);
		private static float Cos(double turn) => (float)Math.Cos(turn * Tau);

		/// <summary>
		/// A bag of gores: panels that swell between their seams. The point is given by the length along the bag (0 to 1) and
		/// the turn round it (0 to 1); outward has to be Cross(along, round).
		/// </summary>
		private static void Gores(PieceBuilder b, Func<float, float, float, Vector3> at, int gores, int along, Func<int, Surface> wears, float swell)
		{
			int across = b.Fine ? 4 : b.Middling ? 2 : 1;
			if (!b.Fine) along = Math.Max(6, along * 2 / 3);
			for (int g = 0; g < gores; g++)
			{
				var net = new Vector3[across + 1, along + 1];
				for (int i = 0; i <= across; i++)
				{
					float s = i / (float)across, out_ = swell * (1f - (2f * s - 1f) * (2f * s - 1f));
					// Counted backwards round the bag, so that its faces look out.
					for (int k = 0; k <= along; k++) net[across - i, k] = at(k / (float)along, (g + s) / gores, out_);
				}
				b.Use(wears(g));
				b.Net(net, 60f);
			}
		}

		// ── What flies ──

		/// <summary>The radius of a long gasbag at a place from −1 (stern) to 1 (bow).</summary>
		internal static float BagRadius(float t)
		{
			float full = t > 0f ? 2.4f : 1.9f;
			return 3.2f * (float)Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(Math.Abs(t), full)), t > 0f ? 0.55 : 0.75);
		}

		private static void AddShips(List<BuiltinPiece> list)
		{
			list.Add(SkyPart.Envelope, Facing.Any, "Envelope Plain", b => Envelope(b, 0)).Ruin = EnvelopeRibs;
			list.Add(SkyPart.Envelope, Facing.Any, "Envelope Striped", b => Envelope(b, 1)).Ruin = EnvelopeRibs;
			list.Add(SkyPart.Envelope, Facing.Any, "Envelope Banded", b => Envelope(b, 2)).Ruin = EnvelopeRibs;
			list.Add(SkyPart.Balloon, Facing.Any, "Balloon Striped", b => Balloon(b, 0));
			list.Add(SkyPart.Balloon, Facing.Any, "Balloon Quartered", b => Balloon(b, 1));
			list.Add(SkyPart.Balloon, Facing.Any, "Balloon Plain", b => Balloon(b, 2));
			list.Add(SkyPart.BalloonFlat, Facing.Any, "Balloon Flat", BalloonFlat);
			list.Add(SkyPart.Basket, Facing.Any, "Balloon Basket", Basket);
			list.Add(SkyPart.Burner, Facing.Any, "Balloon Burner", Burner);
			list.Add(SkyPart.Wing, Facing.Any, "Sky Wing", Wing);
			list.Add(SkyPart.TailFan, Facing.Any, "Tail Fan", TailFan);
			list.Add(SkyPart.Airscrew, Facing.Any, "Airscrew", Airscrew);
			list.Add(SkyPart.SkiffHull, Facing.Any, "Sky Skiff Hull", SkiffHull);
			list.Add(SkyPart.LiftStone, Facing.Any, "Lift Stone 1", LiftStone);
			list.Add(SkyPart.LiftStone, Facing.Any, "Lift Stone 2", LiftStone);
			list.Add(SkyPart.Gondola, Facing.Any, "Gondola", Gondola);
		}

		private static void Envelope(PieceBuilder b, int kind)
		{
			Vector3 At(float along, float turn, float swell)
			{
				float t = 1f - 2f * along, r = BagRadius(t);
				r += swell * Math.Min(1f, r / 1.6f);
				return V(t * 10f, Cos(turn) * r, Sin(turn) * r);
			}
			Gores(b, At, 12, 20, g => kind == 0 ? Surface.Canvas : kind == 1 ? (g % 3 == 0 ? Surface.Cloth : Surface.Canvas) : (g == 3 || g == 8 || g == 2 || g == 9 ? Surface.ClothTrim : Surface.Canvas), 0.13f);
			// Hoops of rope over the bag, and the belt they are made fast to.
			float[] hoops = { -0.72f, -0.48f, -0.22f, 0.04f, 0.3f, 0.55f, 0.78f };
			b.Use(Surface.Rope);
			int steps = b.Fine ? 30 : b.Middling ? 18 : 10;
			foreach (float t in hoops)
			{
				if (!b.Middling) break;
				var path = new List<Vector3>();
				float r = BagRadius(t) + 0.12f;
				// From belt to belt over the top.
				for (int i = 0; i <= steps; i++)
				{
					double a = Mix(-0.36f, 0.36f, i / (float)steps);
					path.Add(V(t * 10f, Cos(a) * r, Sin(a) * r));
				}
				b.Tube(path, 0.035f, b.Fine ? 5 : 3);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				var belt = new List<Vector3>();
				int n = b.Fine ? 18 : 10;
				for (int i = 0; i <= n; i++)
				{
					float t = Mix(-0.8f, 0.84f, i / (float)n), r = BagRadius(t) + 0.1f;
					belt.Add(V(t * 10f, Cos(0.36) * r, side * Sin(0.36) * r));
				}
				b.Tube(belt, 0.055f, b.Fine ? 6 : 3);
			}
			// Caps of brass at both ends.
			b.Use(Swatch.Brass);
			b.Push(V(9.88f, 0f), V(0f, 0f, -90f));
			b.Lathe(Vector3.zero, new[] { V2(0.95f, -0.22f), V2(0.99f, -0.2f), V2(0.72f, 0.1f), V2(0.34f, 0.24f), V2(0.12f, 0.3f), V2(0.09f, 0.62f), V2(0f, 0.72f) }, b.Sides(16));
			b.Pop();
			b.Push(V(-9.9f, 0f), V(0f, 0f, 90f));
			b.Lathe(Vector3.zero, new[] { V2(0.52f, -0.2f), V2(0.55f, -0.17f), V2(0.3f, 0.12f), V2(0f, 0.2f) }, b.Sides(14));
			b.Pop();
			b.SolidBetween(-7f, -2f, -2f, 7f, 2f, 2f);
			b.SolidBetween(-9f, -1.2f, -1.2f, 9f, 1.2f, 1.2f);
		}

		/// <summary>What is left when the cloth has gone: hoops of cane, a spine, some rags.</summary>
		private static void EnvelopeRibs(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			int steps = b.Fine ? 20 : 10;
			for (int i = 0; i < 9; i++)
			{
				float t = Mix(-0.86f, 0.86f, i / 8f), r = BagRadius(t);
				var hoop = new List<Vector3>();
				double end = b.Random.Between(0.55f, 1f);
				for (int k = 0; k <= steps; k++) hoop.Add(V(t * 10f, Cos(end * k / steps) * r, Sin(end * k / steps) * r));
				b.Tube(hoop, 0.05f, 5);
			}
			for (int k = 0; k < 6; k++)
			{
				var spine = new List<Vector3>();
				for (int i = 0; i <= 12; i++)
				{
					float t = Mix(-0.99f, 0.99f, i / 12f), r = Math.Max(0.02f, BagRadius(t) - 0.03f);
					spine.Add(V(t * 10f, Cos(k / 6.0) * r, Sin(k / 6.0) * r));
				}
				b.Tube(spine, 0.045f, 5);
			}
			for (int i = 0; i < 9; i++)
			{
				float t0 = b.Random.Between(-0.8f, 0.6f), t1 = t0 + b.Random.Between(0.12f, 0.3f);
				double a0 = b.Random.Value(), a1 = a0 + b.Random.Between(0.08f, 0.16f);
				Vector3 P(float t, double a) => V(t * 10f, Cos(a) * BagRadius(t) * 1.01f, Sin(a) * BagRadius(t) * 1.01f);
				b.Use(i % 3 == 0 ? Surface.Cloth : Surface.Canvas);
				b.Cloth(P(t0, a0), P(t1, a0), P(t1, a1) + V(0f, -0.5f), P(t0, a1) + V(0f, -0.2f), V(0f, -0.35f), 6, 4);
			}
			b.SolidBetween(-9f, -0.2f, -0.2f, 9f, 0.2f, 0.2f);
		}

		/// <summary>The half width and height of a round bag at a place from its mouth (0) to its crown (1).</summary>
		private static Vector2 Pear(float t)
		{
			double a = Math.PI * (0.115 + 0.885 * t);
			float r = 4f * (float)Math.Sin(a), y = 5.6f - 4f * (float)Math.Cos(a);
			// Below its widest place it runs straight down to the mouth.
			if (y < 5.6f)
			{
				float d = (5.6f - y) / 5.6f;
				y = 5.6f - (5.6f - y) * 1.49f;
				r = Mix(4f, 0.62f, (float)Math.Pow(Math.Min(1f, (5.6f - y) / 5.6f), 1.75));
				if (d < 0f) r = 4f;
			}
			return V2(Math.Max(0.02f, r), Math.Max(0f, y));
		}

		private static void Balloon(PieceBuilder b, int kind)
		{
			Vector3 At(float along, float turn, float swell)
			{
				Vector2 p = Pear(along);
				float r = p.x + swell * Math.Min(1f, p.x / 2f);
				return V(Cos(turn) * r, p.y, Sin(turn) * r);
			}
			Gores(b, At, 16, 18, g => kind == 0 ? (g % 2 == 0 ? Surface.Cloth : Surface.Canvas) : kind == 1 ? (g / 4 % 2 == 0 ? Surface.Cloth : Surface.ClothTrim) : Surface.Canvas, 0.12f);
			// A trimmed belt round the widest place and a hoop at the mouth.
			b.Use(Surface.ClothTrim);
			if (b.Middling) b.Lathe(V(0f, 5.6f), new[] { V2(4.02f, -0.55f), V2(4.15f, -0.5f), V2(4.18f, 0f), V2(4.15f, 0.4f), V2(4.02f, 0.45f) }, b.Sides(32), crease: 60f);
			b.Use(Surface.Rope);
			var hoop = new List<Vector3>();
			for (int i = 0; i <= 14; i++) hoop.Add(V(Cos(i / 14.0) * 0.66f, 0.03f, Sin(i / 14.0) * 0.66f));
			b.Tube(hoop, 0.05f, 5, null, false);
			// Ropes over the crown, gathered above the basket.
			for (int k = 0; k < 8 && b.Middling; k++)
			{
				var rope = new List<Vector3>();
				int n = b.Fine ? 14 : 8;
				for (int i = 0; i <= n; i++)
				{
					Vector2 p = Pear(Mix(0.995f, 0.42f, i / (float)n));
					rope.Add(V(Cos(k / 8.0) * (p.x + 0.09f), p.y + 0.02f, Sin(k / 8.0) * (p.x + 0.09f)));
				}
				rope.Add(V(Cos(k / 8.0) * 0.85f, -1.0f, Sin(k / 8.0) * 0.85f));
				b.Tube(rope, 0.024f, 4);
			}
			b.Use(Swatch.Brass);
			b.Lathe(V(0f, 9.5f), new[] { V2(0.4f, 0f), V2(0.42f, 0.06f), V2(0.2f, 0.16f), V2(0f, 0.2f) }, b.Sides(12));
		}

		private static void BalloonFlat(PieceBuilder b)
		{
			int n = b.Fine ? 26 : b.Middling ? 16 : 8;
			int seed = b.Random.Range(100000);
			for (int g = 0; g < 8; g++)
			{
				// Strips along x, stripes as the gores fell.
				int m = b.Fine ? 3 : 1;
				var net = new Vector3[n + 1, m + 1];
				for (int i = 0; i <= n; i++)
				{
					float u = i / (float)n, half = 0.5f + 3.6f * (float)Math.Sin(Math.PI * Math.Pow(u, 0.75) * 0.93);
					for (int j = 0; j <= m; j++)
					{
						float w = (g + j / (float)m) / 8f * 2f - 1f, x = -0.4f - 8.6f * u, z = w * half;
						float fold = PieceBuilder.Noise(V(x * 0.8f, z * 1.5f, 4f), seed), edge = 1f - w * w * w * w;
						net[i, j] = V(x + 0.3f * (fold - 0.5f), 0.03f + edge * (0.12f + 0.75f * fold * fold * (float)Math.Sin(Math.PI * Math.Min(1f, u * 1.05f))), z);
					}
				}
				b.Use(g % 2 == 0 ? Surface.Cloth : Surface.Canvas);
				b.Net(net, 50f);
			}
			b.Use(Surface.Rope);
			for (int k = 0; k < 4 && b.Middling; k++)
			{
				var rope = new List<Vector3>();
				for (int i = 0; i <= 8; i++) rope.Add(V(0.5f - i * 1.1f, i < 1 ? 0.6f : 0.04f, (k - 1.5f) * (0.35f + i * 0.33f) + 0.25f * (float)Math.Sin(i * 1.7f + k)));
				b.Tube(rope, 0.024f, 4);
			}
			b.SolidBetween(-8f, 0f, -2.6f, -1.5f, 0.3f, 2.6f);
		}

		/// <summary>1.5 m square and 1.1 m high, of woven withies with a padded rim; its floor on the ground.</summary>
		private static void Basket(PieceBuilder b)
		{
			for (int k = 0; k < 4; k++)
			{
				b.Push(Vector3.zero, V(0f, k * 90f, 0f));
				b.Use(Surface.Wattle);
				b.Hexa(new[] { V(-0.68f, 0.05f, 0.62f), V(0.68f, 0.05f, 0.62f), V(-0.75f, 1.08f, 0.69f), V(0.75f, 1.08f, 0.69f), V(-0.68f, 0.05f, 0.68f), V(0.68f, 0.05f, 0.68f), V(-0.75f, 1.08f, 0.75f), V(0.75f, 1.08f, 0.75f) }, 0.01f, 0);
				b.Use(Swatch.Leather);
				b.Round(V(-0.75f, 1.1f, 0.72f), V(0.75f, 1.1f, 0.72f), 0.06f, 0.06f, b.Sides(8));
				b.Use(Surface.Timber);
				b.Round(V(0.68f, 0.02f, 0.68f), V(0.74f, 1.12f, 0.74f), 0.04f, 0.04f, b.Sides(7));
				b.Pop();
			}
			b.Use(Surface.Timber);
			b.Box(-0.68f, 0f, -0.68f, 0.68f, 0.07f, 0.68f, 0.01f, 0);
			for (int k = 0; k < 4; k++) b.Round(V(k % 2 == 0 ? -0.72f : 0.72f, 1.1f, k < 2 ? -0.72f : 0.72f), V(k % 2 == 0 ? -0.6f : 0.6f, 2.35f, k < 2 ? -0.6f : 0.6f), 0.03f, 0.028f, b.Sides(6));
			b.Use(Surface.Rope);
			for (int k = 0; k < 4; k++)
			{
				Vector3 a = V(k == 0 || k == 3 ? -0.6f : 0.6f, 2.35f, k < 2 ? -0.6f : 0.6f), c = V(k < 2 ? 0.6f : -0.6f, 2.35f, k == 0 || k == 3 ? -0.6f : 0.6f);
				b.Tube(new[] { a, c }, 0.035f, 5);
			}
			// Sandbags along the outside.
			b.Use(Swatch.Sack);
			for (int k = 0; k < 4; k++)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					b.Push(Vector3.zero, V(0f, k * 90f, 0f));
					b.Ball(V(side * 0.34f, 0.62f, 0.83f), V(0.13f, 0.19f, 0.1f), b.Sides(8));
					if (b.Fine) b.Round(V(side * 0.34f, 0.8f, 0.82f), V(side * 0.34f, 1.12f, 0.78f), 0.012f, 0.012f, 4);
					b.Pop();
				}
			}
			for (int k = 0; k < 4; k++) b.Solid(k % 2 == 0 ? V(0f, 0.55f, k == 0 ? 0.7f : -0.7f) : V(k == 1 ? 0.7f : -0.7f, 0.55f, 0f), k % 2 == 0 ? V(1.5f, 1.15f, 0.14f) : V(0.14f, 1.15f, 1.5f));
			b.SolidBetween(-0.68f, 0f, -0.68f, 0.68f, 0.07f, 0.68f);
		}

		private static void Burner(PieceBuilder b)
		{
			b.Use(Swatch.Brass);
			b.Lathe(Vector3.zero, new[] { V2(0f, -0.1f), V2(0.1f, -0.08f), V2(0.22f, 0.04f), V2(0.27f, 0.2f), V2(0.24f, 0.2f), V2(0.16f, 0.08f), V2(0f, 0.04f) }, b.Sides(14));
			b.Use(Swatch.Iron);
			for (int i = 0; i < 4; i++) b.Round(V(Cos((i + 0.5) / 4.0) * 0.24f, 0.12f, Sin((i + 0.5) / 4.0) * 0.24f), V(Cos((i + 0.5) / 4.0) * 0.86f, 0.0f, Sin((i + 0.5) / 4.0) * 0.86f), 0.022f, 0.022f, 5);
			b.Use(Swatch.Flame);
			b.Lathe(V(0f, 0.1f), new[] { V2(0.12f, 0f), V2(0.15f, 0.12f), V2(0.07f, 0.42f), V2(0f, 0.62f) }, 7);
			b.Mark(MarkKind.Fire, V(0f, 0.35f), 0.55f);
		}

		/// <summary>Sailcloth between battens that spread from one root: like a bat's wing, a little cupped.</summary>
		private static void Fan(PieceBuilder b, Vector3 root, Vector3[] tips, Vector3 cup, Surface cloth, float stout)
		{
			b.Use(Surface.Timber);
			for (int i = 0; i < tips.Length; i++)
			{
				Vector3 mid = root + (tips[i] - root) * 0.5f + cup * 0.6f;
				b.Tube(PieceBuilder.Smooth(new[] { root, mid, tips[i] }, b.Fine ? 5 : 2), stout, b.Sides(7), null, true);
			}
			b.Use(cloth);
			for (int i = 0; i + 1 < tips.Length; i++)
			{
				Vector3 p = tips[i], q = tips[i + 1];
				b.Cloth((u, v) =>
				{
					// Out along the battens by v, from one to the next by u; the hem is cut in a curve.
					float t = 0.07f + 0.93f * v * (1f - 0.16f * 4f * u * (1f - u) * v);
					Vector3 end = p + (q - p) * u;
					return root + (end - root) * t + cup * (2.4f * t * (1f - t)) - cup * (0.55f * 4f * u * (1f - u) * t);
				}, b.Fine ? 5 : 2, b.Fine ? 7 : 3);
			}
			if (!b.Fine) return;
			b.Use(Surface.Rope);
			b.Tube(tips, 0.012f, 4);
		}

		private static void Wing(PieceBuilder b)
		{
			Vector3[] tips = { V(1.9f, 0.55f, 4.1f), V(0.75f, 0.42f, 4.6f), V(-0.5f, 0.28f, 4.45f), V(-1.6f, 0.12f, 3.7f), V(-2.3f, 0f, 2.5f) };
			Fan(b, V(0f, 0f, 0.05f), tips, V(0f, 0.42f), Surface.Canvas, 0.045f);
			b.Use(Swatch.Brass);
			b.Ball(V(0f, 0f, 0.05f), V(0.13f, 0.13f, 0.13f), b.Sides(10));
			b.Use(Surface.Timber);
			b.Round(V(0f, 0f, -0.6f), V(0f, 0f, 0.05f), 0.06f, 0.06f, b.Sides(8));
		}

		private static void TailFan(PieceBuilder b)
		{
			Vector3[] tips = { V(-1.6f, 2.5f), V(-2.7f, 1.7f), V(-3.35f, 0.6f), V(-3.2f, -0.55f), V(-2.4f, -1.4f) };
			Fan(b, Vector3.zero, tips, V(0f, 0f, 0.22f), Surface.ClothTrim, 0.045f);
			b.Use(Swatch.Brass);
			b.Ball(Vector3.zero, V(0.12f, 0.12f, 0.12f), b.Sides(10));
			b.Use(Surface.Timber);
			b.Round(V(0f, 0f), V(0.7f, 0f), 0.06f, 0.06f, b.Sides(8));
		}

		private static void Airscrew(PieceBuilder b)
		{
			b.Use(Swatch.Brass);
			b.Push(Vector3.zero, V(0f, 0f, 90f));
			b.Lathe(Vector3.zero, new[] { V2(0.17f, -0.2f), V2(0.19f, -0.16f), V2(0.19f, 0.1f), V2(0.12f, 0.26f), V2(0f, 0.34f) }, b.Sides(12));
			b.Pop();
			for (int k = 0; k < 4; k++)
			{
				b.Push(Vector3.zero, V(k * 90f, 0f, 0f));
				b.Use(Surface.Timber);
				b.Round(V(0f, 0.1f), V(0f, 1.28f), 0.035f, 0.02f, b.Sides(7));
				// A twisted blade.
				var net = new Vector3[5, 3];
				for (int i = 0; i < 5; i++)
				{
					float t = i / 4f, y = 0.26f + t * 1.04f, wide = 0.10f + 0.17f * (float)Math.Sin(Math.PI * Math.Min(1f, 0.2f + 0.72f * t));
					double a = 0.75 - 0.4 * t;
					for (int j = 0; j < 3; j++) net[i, j] = V((float)Math.Cos(a) * wide * (j - 1), y, (float)Math.Sin(a) * wide * (j - 1));
				}
				b.Use(Surface.Planks);
				b.Net(net, 60f, false, true);
				b.Pop();
			}
		}

		internal static readonly ShipLines Skiff = new ShipLines
		{
			Length = 6.6f, Beam = 1.9f, Depth = 0.95f, Draft = 0.5f, BowRise = 0.75f, SternRise = 0.6f, SheerPower = 2.6f, BowRake = 1.2f, SternRake = 0.5f, BowCurve = 2.2f, SternCurve = 1.4f, BowRocker = 0.22f, SternRocker = 0.14f,
			BowFull = 2.1f, SternFull = 2.6f, Transom = 0.45f, Round = 2.3f, EndRound = 1.25f, Stem = 0.035f,
		};

		/// <summary>Its boards at y = 0.</summary>
		private static void SkiffHull(PieceBuilder b)
		{
			ShipLines l = Skiff;
			Shipwright.Skin(b, l, 8, 0.02f, 0.024f, k => k == 7 ? Surface.Paint : Surface.Planks, Surface.Planks, 18);
			Shipwright.Transom(b, l, Surface.Planks, 0.04f);
			List<Vector3> stem = Shipwright.Backbone(b, l, 0.06f, 0.06f, 0.3f, 0f);
			Shipwright.Rail(b, l, 0.985f, 0.06f, 0.05f, 0f, 0.01f, -1f, 1f, 18);
			Shipwright.Ribs(b, l, -2.5f, 2.3f, 0.5f, 0.04f, 0.032f, 0.026f, 0.97f);
			Shipwright.Deck(b, l, -2.9f, 2.4f, 0f, 0.025f, Surface.Planks, false, default, 0.02f, 0.5f);
			b.Use(Surface.Timber);
			foreach (float x in new[] { -2.2f, -0.95f, 1.1f }) Shipwright.Thwart(b, l, x, 0.3f, 0.28f, 0.04f);
			// A curl of gilding at the bow.
			b.Use(Swatch.Brass);
			Vector3 tip = stem[stem.Count - 1].x > stem[0].x ? stem[stem.Count - 1] : stem[0];
			b.Ball(tip + V(0.02f, 0.04f), V(0.085f, 0.085f, 0.085f), b.Sides(10));
			b.SolidBetween(-2.8f, -0.5f, -0.55f, 2.2f, 0f, 0.55f);
			Shipwright.SideSolid(b, l, -0.1f, 0.62f, 0.35f, 6, 0.1f);
			foreach (float x in new[] { -2.2f, -0.95f, 1.1f }) b.SolidBetween(x - 0.14f, 0f, -0.75f, x + 0.14f, 0.3f, 0.75f);
		}

		private static void LiftStone(PieceBuilder b)
		{
			b.Use(Swatch.Brass);
			b.Lathe(Vector3.zero, new[] { V2(0.2f, 0f), V2(0.22f, 0.05f), V2(0.13f, 0.1f), V2(0.1f, 0.18f), V2(0.2f, 0.3f), V2(0.17f, 0.31f), V2(0f, 0.26f) }, b.Sides(12));
			for (int i = 0; i < 4; i++)
			{
				float s = Sin(i / 4.0), c = Cos(i / 4.0);
				b.Tube(PieceBuilder.Smooth(new[] { V(s * 0.17f, 0.3f, c * 0.17f), V(s * 0.3f, 0.55f, c * 0.3f), V(s * 0.24f, 0.9f, c * 0.24f), V(s * 0.1f, 1.06f, c * 0.1f) }, b.Fine ? 4 : 2), 0.02f, 5);
			}
			b.Use(Surface.Crystal);
			for (int i = 0; i < 4; i++)
			{
				float lean = i == 0 ? 0f : 0.09f, r = i == 0 ? 0.15f : 0.075f, high = i == 0 ? 0.86f : b.Random.Between(0.45f, 0.6f), a = i * 0.37f;
				Vector3 foot = V(Sin(a) * lean, 0.27f, Cos(a) * lean), top = V(Sin(a) * lean * 2.6f, 0.27f + high, Cos(a) * lean * 2.6f), neck = foot + (top - foot) * 0.74f;
				b.Round(foot, neck, r * 0.8f, r, 6, false, false);
				b.Round(neck, top, r, 0.006f, 6, false, false);
			}
			b.Mark(MarkKind.Magic, V(0f, 0.7f), 0.5f);
		}

		internal static readonly ShipLines GondolaLines = new ShipLines
		{
			Length = 13f, Beam = 3.5f, Depth = 1.5f, Draft = 1.5f, BowRise = 0.35f, SternRise = 0.25f, SheerPower = 3f, BowRake = 1.9f, SternRake = 1.0f, BowCurve = 1.8f, SternCurve = 1.3f, BowRocker = 0.5f, SternRocker = 0.35f,
			BowFull = 2.8f, SternFull = 3.4f, Transom = 0.6f, Round = 2.6f, EndRound = 1.3f, Stem = 0.06f,
		};

		private static void Gondola(PieceBuilder b)
		{
			ShipLines l = GondolaLines;
			const float cab0 = -2.9f, cab1 = 2.1f, head = 2.55f, gate0 = 2.75f, gate1 = 3.75f;
			Shipwright.Skin(b, l, 9, 0f, 0.04f, k => k == 8 ? Surface.Paint : Surface.Planks, Surface.Planks, 22);
			Shipwright.Transom(b, l, Surface.Planks, 0.05f);
			Shipwright.Backbone(b, l, 0.09f, 0.1f, 0.45f, 0f);
			Shipwright.Rail(b, l, 0.99f, 0.09f, 0.09f, 0.01f, 0f, -1f, 1f, 22);
			Shipwright.Rail(b, l, 0.62f, 0.05f, 0.12f, 0.02f, 0f, -0.96f, 0.96f, 18);
			Shipwright.Deck(b, l, -6.2f, 5.4f, 0f, 0.05f, Surface.Planks, true, default, 0.02f, 0.9f);
			// Rails that follow the sheer, open where the gangway comes in on the +z side.
			float Edge(float x) => l.SheerAt(x).z - 0.08f;
			List<Vector3> Side(float x0, float x1, int side)
			{
				var path = new List<Vector3>();
				int n = Math.Max(1, (int)((x1 - x0) / 0.8f));
				for (int i = 0; i <= n; i++)
				{
					float x = Mix(x0, x1, i / (float)n);
					path.Add(V(x, Math.Max(0f, l.SheerAt(x).y), side * Edge(x)));
				}
				return path;
			}
			Shipwright.Railing(b, Side(cab1 + 0.05f, 5.3f, -1), 0.95f, 0.8f);
			Shipwright.Railing(b, Side(cab1 + 0.05f, gate0, 1), 0.95f, 0.8f);
			Shipwright.Railing(b, Side(gate1, 5.3f, 1), 0.95f, 0.8f);
			for (int side = -1; side <= 1; side += 2) Shipwright.Railing(b, Side(-5.9f, cab0 - 0.05f, side), 0.95f, 0.8f);
			Shipwright.Railing(b, new[] { V(-5.95f, 0.18f, -Edge(-5.9f)), V(-5.95f, 0.18f, Edge(-5.9f)) }, 0.95f, 0.8f);
			// The cabin: panels below, windows between posts above, a door at each end.
			float half0 = Edge(cab0) - 0.02f, half1 = Edge(cab1) - 0.02f, half = Math.Min(half0, half1);
			Shipwright.Bulkhead(b, cab0, 0f, head, half, half, 2.27f);
			Shipwright.Bulkhead(b, cab1, 0f, head, half, half, 2.27f);
			const int bays = 5;
			float each = (cab1 - cab0) / bays;
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * half;
				b.Use(Surface.Paint);
				b.Box(cab0, 0f, z - 0.045f, cab1, 0.85f, z + 0.045f, 0f, 0);
				b.Use(Surface.Timber);
				b.Box(cab0 - 0.05f, 0.85f, z - 0.08f, cab1 + 0.05f, 0.95f, z + 0.08f, 0.015f, 0);
				b.Box(cab0 - 0.05f, head - 0.16f, z - 0.07f, cab1 + 0.05f, head, z + 0.07f, 0.015f, 0);
				for (int i = 0; i <= bays; i++) b.Box(cab0 + each * i - 0.055f, 0f, z - 0.075f, cab0 + each * i + 0.055f, head, z + 0.075f, 0.015f, 1);
				for (int i = 0; i < bays; i++)
				{
					float x0 = cab0 + each * i + 0.055f, x1 = x0 + each - 0.11f;
					b.Use(Surface.Glass);
					b.Quad(V(x0, 0.95f, z + 0.012f), V(x1, 0.95f, z + 0.012f), V(x1, head - 0.16f, z + 0.012f), V(x0, head - 0.16f, z + 0.012f));
					b.Quad(V(x1, 0.95f, z - 0.012f), V(x0, 0.95f, z - 0.012f), V(x0, head - 0.16f, z - 0.012f), V(x1, head - 0.16f, z - 0.012f));
					b.Use(Surface.Timber);
					if (b.Fine) b.Box((x0 + x1) * 0.5f - 0.02f, 0.95f, z - 0.03f, (x0 + x1) * 0.5f + 0.02f, head - 0.16f, z + 0.03f, 0f, 1);
				}
				b.SolidBetween(cab0, 0f, z - 0.08f, cab1, head, z + 0.08f);
			}
			// A roof bent over beams.
			b.Use(Surface.Tarred);
			int arc = b.Fine ? 10 : 5;
			var top = new Vector3[2, arc + 1];
			var under = new Vector3[2, arc + 1];
			for (int i = 0; i <= arc; i++)
			{
				float w = 1f - 2f * i / arc, y = head + 0.3f * (1f - w * w);
				top[0, i] = V(cab0 - 0.35f, y + 0.05f, w * (half + 0.2f));
				top[1, i] = V(cab1 + 0.35f, y + 0.05f, w * (half + 0.2f));
				under[1, i] = V(cab0 - 0.35f, y, w * (half + 0.2f));
				under[0, i] = V(cab1 + 0.35f, y, w * (half + 0.2f));
			}
			b.Net(top, 50f);
			b.Use(Surface.Planks);
			b.Net(under, 50f);
			b.Use(Surface.Timber);
			for (int e = 0; e < 2; e++)
			{
				float x = e == 0 ? cab0 - 0.35f : cab1 + 0.35f;
				var bow = new List<Vector2>();
				for (int i = 0; i <= arc; i++) bow.Add(V2(-(half + 0.2f) + (half + 0.2f) * 2f * i / arc, head + 0.3f * (1f - (1f - 2f * i / arc) * (1f - 2f * i / arc))));
				b.Push(V(x, 0f), V(0f, 90f, 0f));
				BridgesParts.Strip(b, bow, -0.04f, 0.04f, -0.06f, 0.09f);
				b.Pop();
				// The boards of the gable above the wall.
				b.Use(Surface.Planks);
				float at = e == 0 ? cab0 : cab1;
				for (int i = 0; i < arc; i++)
				{
					float w0 = -1f + 2f * i / arc, w1 = -1f + 2f * (i + 1) / arc, y0 = head + 0.3f * (1f - w0 * w0), y1 = head + 0.3f * (1f - w1 * w1);
					b.Quad(V(at, head - 0.02f, w0 * half), V(at, head - 0.02f, w1 * half), V(at, y1, w1 * half), V(at, y0, w0 * half));
					b.Quad(V(at, head - 0.02f, w1 * half), V(at, head - 0.02f, w0 * half), V(at, y0, w0 * half), V(at, y1, w1 * half));
				}
				b.Use(Surface.Timber);
			}
			b.SolidBetween(cab0 - 0.35f, head, -half - 0.2f, cab1 + 0.35f, head + 0.25f, half + 0.2f);
			Shipwright.DeckSolid(b, l, -6.2f, 5.4f, 0f, 0.3f);
		}
	}
}
