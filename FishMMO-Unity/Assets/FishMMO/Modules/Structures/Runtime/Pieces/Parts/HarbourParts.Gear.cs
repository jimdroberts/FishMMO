using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What fishers and sailors leave standing about: racks, pots, floats, buoys, baskets, and the gull that watches them.</summary>
	internal static partial class HarbourParts
	{
		private static void AddGear(List<BuiltinPiece> list)
		{
			list.Add(HarbourPart.IronBollard, Facing.Any, "Iron Bollard", IronBollard);
			list.Add(HarbourPart.FishRack, Facing.Any, "Fish Rack 1", FishRack);
			list.Add(HarbourPart.FishRack, Facing.Any, "Fish Rack 2", FishRack);
			list.Add(HarbourPart.NetRack, Facing.Any, "Net Rack 1", NetRack);
			list.Add(HarbourPart.NetRack, Facing.Any, "Net Rack 2", NetRack);
			list.Add(HarbourPart.LobsterPot, Facing.Any, "Lobster Pot Hooped", HoopedPot);
			list.Add(HarbourPart.LobsterPot, Facing.Any, "Lobster Pot Withy", WithyPot);
			list.Add(HarbourPart.Floats, Facing.Any, "Net Floats", Floats);
			list.Add(HarbourPart.BuoyBarrel, Facing.Any, "Buoy Barrel", BuoyBarrel);
			list.Add(HarbourPart.BuoyBell, Facing.Any, "Buoy Bell", BuoyBell);
			list.Add(HarbourPart.BuoySpar, Facing.Any, "Buoy Spar", BuoySpar);
			list.Add(HarbourPart.LiftNet, Facing.Any, "Lift Net", LiftNet);
			list.Add(HarbourPart.Gull, Facing.Any, "Gull Standing", b => Gull(b, false));
			list.Add(HarbourPart.Gull, Facing.Any, "Gull Looking Back", b => Gull(b, true));
			list.Add(HarbourPart.FishBasket, Facing.Any, "Fish Basket", FishBasket);
		}

		private static void IronBollard(PieceBuilder b)
		{
			b.Use(Surface.StoneTrim);
			b.Box(-0.32f, -0.1f, -0.32f, 0.32f, 0.08f, 0.32f, 0.03f, 0);
			b.Use(Swatch.Iron);
			b.Lathe(V(0f, 0.08f), new[] { V2(0.24f, 0f), V2(0.24f, 0.04f), V2(0.16f, 0.08f), V2(0.14f, 0.3f), V2(0.17f, 0.4f), V2(0.25f, 0.46f), V2(0.25f, 0.53f), V2(0.17f, 0.59f), V2(0f, 0.61f) }, b.Sides(14));
			Lashing(b, V(0f, 0.3f), 0.145f, 3, 0.024f);
			b.SolidBetween(-0.24f, -0.1f, -0.24f, 0.24f, 0.67f, 0.24f);
		}

		/// <summary>A fish from its tail at the origin to its nose 1 along +y: a body of flat rings, tail and fins.</summary>
		private static void Fish(PieceBuilder b, Vector3 at, Vector3 angles, float size, Swatch colour, bool split = false)
		{
			b.Push(at, angles, V(size, size, size));
			b.Use(colour);
			float[] y = { 0.12f, 0.22f, 0.45f, 0.68f, 0.86f, 1f }, deep = { 0.025f, 0.05f, 0.115f, 0.135f, 0.1f, 0.02f };
			int sides = b.Fine ? 6 : 4;
			var rings = new List<Vector3[]>();
			for (int i = 0; i < y.Length; i++)
			{
				if (!b.Fine && (i == 1 || i == 3)) continue;
				var ring = new Vector3[sides];
				for (int k = 0; k < sides; k++) ring[k] = V(Sin(k / (double)sides) * deep[i] * (split ? 1.5f : 1f), y[i], Cos(k / (double)sides) * deep[i] * (split ? 0.18f : 0.42f));
				rings.Add(ring);
			}
			b.Loft(rings);
			b.Hexa(new[] { V(-0.10f, -0.02f, -0.008f), V(0.10f, -0.02f, -0.008f), V(-0.025f, 0.15f, -0.008f), V(0.025f, 0.15f, -0.008f), V(-0.10f, -0.02f, 0.008f), V(0.10f, -0.02f, 0.008f), V(-0.025f, 0.15f, 0.008f), V(0.025f, 0.15f, 0.008f) }, 0f, 1);
			b.Pop();
		}

		/// <summary>Poles over crossed legs, 4 m along x, split fish hung over them in pairs by the tail.</summary>
		private static void FishRack(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int e = -1; e <= 1; e += 2)
			{
				for (int side = -1; side <= 1; side += 2) b.Round(V(e * 1.75f + side * 0.05f, 0f, side * 0.8f), V(e * 1.75f - side * 0.03f, 2.45f, side * -0.14f), 0.055f, 0.045f, b.Sides(8));
				b.Round(V(e * 1.75f, 1.25f, -0.62f), V(e * 1.75f, 1.25f, 0.62f), 0.035f, 0.035f, b.Sides(6));
			}
			float[] pole = { 2.24f, 1.31f, 1.31f }, z = { 0f, -0.42f, 0.42f };
			for (int p = 0; p < 3; p++) b.Round(V(-2f, pole[p], z[p]), V(2f, pole[p] + b.Random.Between(-0.02f, 0.02f), z[p]), 0.036f, 0.03f, b.Sides(6));
			for (int e = -1; e <= 1; e += 2) Lashing(b, V(e * 1.75f, 2.22f), 0.09f, 3, 0.016f);
			for (int p = 0; p < 3; p++)
			{
				int count = b.Fine ? 13 : b.Middling ? 9 : 5;
				for (int i = 0; i < count; i++)
				{
					if (b.Random.Chance(0.1f)) continue;
					float x = Mix(-1.55f, 1.55f, (i + 0.5f) / count) + b.Random.Between(-0.03f, 0.03f), size = b.Random.Between(0.62f, 0.86f) * (p == 0 ? 1f : 0.92f);
					for (int side = -1; side <= 1; side += 2) Fish(b, V(x, pole[p] + 0.03f, z[p] + side * 0.045f), V(180f + side * b.Random.Between(3f, 7f), b.Random.Between(-20f, 20f), b.Random.Between(-4f, 4f)), size, i % 4 == 1 ? Swatch.Sack : Swatch.Linen, true);
				}
			}
			b.SolidBetween(-1.95f, 0f, -0.55f, 1.95f, 2.3f, 0.55f);
		}

		/// <summary>A net hung over a rail between posts to dry, 4 m along x, its floats along the hem.</summary>
		private static void NetRack(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int e = -1; e <= 1; e++)
			{
				b.Round(V(e * 1.9f, -0.2f), V(e * 1.9f, 2.02f + b.Random.Between(0f, 0.12f)), 0.06f, 0.05f, b.Sides(8));
				if (e != 0 && b.Middling) b.Round(V(e * 1.9f, 1.2f), V(e * 1.9f - e * 0.6f, 1.92f), 0.03f, 0.03f, 5);
			}
			b.Round(V(-2.1f, 1.92f, 0.06f), V(2.1f, 1.95f, 0.06f), 0.045f, 0.038f, b.Sides(8));
			float phase = b.Random.Between(0f, 9f), low = b.Random.Between(0.35f, 0.6f);
			Vector3 Front(float u, float v)
			{
				float x = Mix(-1.75f, 1.75f, u), hem = low + 0.16f * (float)Math.Sin(u * 11f + phase), y = Mix(1.99f, hem, v);
				return V(x + 0.05f * (float)Math.Sin(v * 5f + phase), y, 0.12f + 0.24f * v * (0.7f + 0.5f * (float)Math.Sin(u * 17f + phase)) + 0.02f);
			}
			Vector3 Back(float u, float v)
			{
				float x = Mix(-1.75f, 1.75f, u), hem = low + 0.45f + 0.14f * (float)Math.Sin(u * 9f - phase), y = Mix(1.99f, hem, v);
				return V(x, y, 0.0f - 0.2f * v * (0.7f + 0.5f * (float)Math.Sin(u * 15f - phase)));
			}
			Netting(b, Front, 22, 9);
			Netting(b, Back, 22, 7);
			foreach (Func<float, float, Vector3> at in new Func<float, float, Vector3>[] { Front, Back })
			{
				var hem = new List<Vector3>();
				int n = b.Fine ? 16 : 8;
				for (int i = 0; i <= n; i++) hem.Add(at(i / (float)n, 1f));
				b.Use(Surface.Rope);
				if (b.Middling) b.Tube(hem, 0.018f, 4, null, false);
				for (int i = 1; i < 9; i++)
				{
					b.Use(i % 3 == 0 ? Swatch.Red : Swatch.Straw);
					b.Ball(at(i / 9f, 1f), V(0.085f, 0.05f, 0.05f), b.Sides(8));
				}
			}
			if (!b.Middling)
			{
				// From afar a net is a thin brown veil.
				b.Use(Swatch.Rope);
				for (int i = 0; i < 12; i++) b.Tube(new[] { Front(i / 11f, 0f), Front(i / 11f, 1f) }, 0.015f, 3, null, false);
			}
			b.SolidBetween(-2f, -0.2f, -0.15f, 2f, 2f, 0.28f);
		}

		/// <summary>Half a drum of slats and net on a flat board: 0.75 m along x.</summary>
		private static void HoopedPot(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int k = 0; k < 4; k++) b.Box(-0.37f, 0f, -0.24f + k * 0.135f, 0.37f, 0.03f, -0.165f + k * 0.135f, 0.006f, 0);
			for (int e = -1; e <= 1; e++)
			{
				var hoop = new List<Vector3>();
				int n = b.Fine ? 9 : 5;
				for (int i = 0; i <= n; i++) hoop.Add(V(e * 0.34f, 0.02f + (float)Math.Sin(Math.PI * i / n) * 0.36f, -(float)Math.Cos(Math.PI * i / n) * 0.24f));
				b.Tube(hoop, 0.016f, 5);
			}
			int slats = b.Middling ? 7 : 3;
			for (int i = 0; i < slats; i++)
			{
				double a = Math.PI * (i + 0.5) / slats;
				float y = 0.02f + (float)Math.Sin(a) * 0.375f, z = -(float)Math.Cos(a) * 0.255f;
				b.Beam(V(-0.37f, y, z), V(0.37f, y, z), 0.035f, 0.012f, V(0f, (float)Math.Sin(a), -(float)Math.Cos(a)), 0f);
			}
			Netting(b, (u, v) => V(Mix(-0.35f, 0.35f, v), 0.02f + (float)Math.Sin(Math.PI * u) * 0.35f, -(float)Math.Cos(Math.PI * u) * 0.235f), 10, 6, 0.004f);
			b.Use(Swatch.Rope);
			if (b.Fine) b.Tube(new[] { V(0.36f, 0.3f, 0f), V(0.5f, 0.12f, 0.06f), V(0.55f, 0.02f, 0.2f), V(0.4f, 0.015f, 0.35f) }, 0.012f, 4);
			b.SolidBetween(-0.37f, 0f, -0.25f, 0.37f, 0.38f, 0.25f);
		}

		/// <summary>A round pot of withies with a neck on top.</summary>
		private static void WithyPot(PieceBuilder b)
		{
			b.Use(Surface.Wattle);
			b.Lathe(Vector3.zero, new[] { V2(0.0f, 0f), V2(0.32f, 0f), V2(0.36f, 0.14f), V2(0.33f, 0.3f), V2(0.18f, 0.43f), V2(0.12f, 0.46f), V2(0.13f, 0.54f), V2(0.1f, 0.54f), V2(0.09f, 0.42f), V2(0f, 0.36f) }, b.Sides(12), crease: 50f);
			b.Use(Surface.Timber);
			for (int i = 0; i < 12 && b.Fine; i++)
			{
				float s = Sin(i / 12.0), c = Cos(i / 12.0);
				b.Tube(new[] { V(s * 0.325f, 0.0f, c * 0.325f), V(s * 0.37f, 0.14f, c * 0.37f), V(s * 0.34f, 0.3f, c * 0.34f), V(s * 0.19f, 0.44f, c * 0.19f), V(s * 0.14f, 0.58f, c * 0.14f) }, 0.011f, 4);
			}
			b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 0.5f, 0.3f);
		}

		/// <summary>A bunch of floats of wood and glass on a line, to hang from a peg at the pivot: 0.9 m down.</summary>
		private static void Floats(PieceBuilder b)
		{
			b.Use(Swatch.Rope);
			b.Tube(new[] { V(0f, 0.02f, 0.02f), V(0.02f, -0.3f, 0.06f), V(-0.01f, -0.8f, 0.08f) }, 0.014f, 4);
			Swatch[] colours = { Swatch.Red, Swatch.Cream, Swatch.Green, Swatch.Straw, Swatch.Blue, Swatch.Red };
			for (int i = 0; i < 6; i++)
			{
				float a = i * 0.38f;
				b.Use(colours[i]);
				b.Ball(V(Sin(a) * 0.1f, -0.22f - i * 0.12f, 0.12f + Cos(a) * 0.05f), V(0.085f, 0.1f, 0.085f), b.Sides(9));
			}
		}

		/// <summary>A tarred barrel on its side with a ring and a chain down to its stone; the water at the pivot.</summary>
		private static void BuoyBarrel(PieceBuilder b)
		{
			b.Push(V(0f, 0.12f), V(0f, 0f, 78f));
			b.Use(Surface.Tarred);
			b.Lathe(V(0f, -0.62f), new[] { V2(0f, 0.02f), V2(0.31f, 0.02f), V2(0.33f, 0f), V2(0.43f, 0.35f), V2(0.45f, 0.62f), V2(0.43f, 0.9f), V2(0.33f, 1.24f), V2(0.31f, 1.22f), V2(0f, 1.22f) }, b.Sides(16), crease: 35f);
			b.Use(Swatch.Red);
			b.Lathe(V(0f, -0.62f), new[] { V2(0.45f, 0.5f), V2(0.462f, 0.52f), V2(0.462f, 0.72f), V2(0.45f, 0.74f) }, b.Sides(16));
			b.Use(Swatch.Iron);
			foreach (float y in new[] { 0.16f, 1.02f }) b.Lathe(V(0f, -0.62f), new[] { V2(0.375f, y), V2(0.395f, y + 0.005f), V2(0.4f, y + 0.055f), V2(0.385f, y + 0.06f) }, b.Sides(16));
			b.Pop();
			b.Use(Swatch.Iron);
			b.Round(V(0f, 0.5f), V(0f, 0.66f), 0.03f, 0.03f, 6);
			var ring = new List<Vector3>();
			for (int i = 0; i <= 10; i++) ring.Add(V(Sin(i / 10.0) * 0.12f, 0.76f + Cos(i / 10.0) * 0.12f));
			b.Tube(ring, 0.022f, 5, null, false);
			b.Chain(V(0f, -0.25f), V(0.25f, -2.4f, 0.1f), 0.02f, 0.16f);
			b.SolidBetween(-0.6f, -0.3f, -0.42f, 0.6f, 0.55f, 0.42f);
		}

		/// <summary>A float with a cage of iron on it and a bell inside that the swell rings.</summary>
		private static void BuoyBell(PieceBuilder b)
		{
			int sides = b.Sides(16);
			b.Use(Surface.Tarred);
			b.Lathe(Vector3.zero, new[] { V2(0f, -0.9f), V2(0.35f, -0.85f), V2(0.95f, -0.3f), V2(1.05f, 0.05f), V2(1.02f, 0.28f), V2(0.9f, 0.34f), V2(0f, 0.36f) }, sides, crease: 35f);
			b.Use(Swatch.Red);
			b.Lathe(Vector3.zero, new[] { V2(1.045f, 0.1f), V2(1.065f, 0.11f), V2(1.045f, 0.25f), V2(1.02f, 0.26f) }, sides);
			b.Use(Swatch.Iron);
			for (int i = 0; i < 4; i++)
			{
				double a = (i + 0.5) / 4.0, n = (i + 1.5) / 4.0;
				b.Round(V(Sin(a) * 0.82f, 0.32f, Cos(a) * 0.82f), V(Sin(a) * 0.22f, 2.35f, Cos(a) * 0.22f), 0.04f, 0.032f, 6);
				foreach (float t in new[] { 0.45f, 0.98f })
				{
					float r = Mix(0.82f, 0.22f, t), y = Mix(0.32f, 2.35f, t);
					b.Round(V(Sin(a) * r, y, Cos(a) * r), V(Sin(n) * r, y, Cos(n) * r), 0.024f, 0.024f, 5);
				}
			}
			b.Round(V(0f, 2.33f), V(0f, 2.75f), 0.03f, 0.03f, 6);
			b.Use(Swatch.Red);
			b.Ball(V(0f, 2.86f), V(0.17f, 0.17f, 0.17f), b.Sides(10));
			b.Use(Swatch.Brass);
			b.Lathe(V(0f, 1.42f), new[] { V2(0.3f, 0f), V2(0.27f, 0.03f), V2(0.2f, 0.16f), V2(0.17f, 0.34f), V2(0.1f, 0.42f), V2(0f, 0.44f) }, b.Sides(14));
			b.Lathe(V(0f, 1.42f), new[] { V2(0f, 0.38f), V2(0.15f, 0.3f), V2(0.18f, 0.14f), V2(0.27f, 0.0f), V2(0.3f, 0f) }, b.Sides(14));
			b.Use(Swatch.Iron);
			b.Round(V(0f, 1.85f), V(0f, 2.32f), 0.025f, 0.025f, 5);
			b.Round(V(0f, 1.75f), V(0.05f, 1.36f), 0.012f, 0.03f, 6);
			b.Chain(V(0f, -0.85f), V(0.2f, -2.4f, 0.1f), 0.02f, 0.16f);
			b.SolidBetween(-0.8f, -0.9f, -0.8f, 0.8f, 0.36f, 0.8f);
			b.SolidBetween(-0.4f, 0.3f, -0.4f, 0.4f, 2.4f, 0.4f);
		}

		/// <summary>A pole that floats upright, ringed in colours, a basket for a top mark.</summary>
		private static void BuoySpar(PieceBuilder b)
		{
			int sides = b.Sides(10);
			b.Push(V(0f, 0f), V(5f, 0f, -7f));
			for (int i = 0; i < 5; i++)
			{
				b.Use(i % 2 == 0 ? Swatch.Red : Swatch.Cream);
				b.Round(V(0f, -0.2f + i * 0.62f), V(0f, 0.42f + i * 0.62f), 0.13f - i * 0.012f, 0.118f - i * 0.012f, sides, false, false);
			}
			b.Use(Surface.Tarred);
			b.Round(V(0f, -1.4f), V(0f, -0.2f), 0.11f, 0.13f, sides, true, false);
			b.Lathe(Vector3.zero, new[] { V2(0.13f, -0.32f), V2(0.34f, -0.25f), V2(0.38f, 0f), V2(0.33f, 0.2f), V2(0.13f, 0.26f) }, sides);
			b.Use(Swatch.Straw);
			b.Lathe(V(0f, 2.86f), new[] { V2(0.05f, 0f), V2(0.13f, 0f), V2(0.3f, 0.42f), V2(0.27f, 0.42f), V2(0.05f, 0.05f) }, sides);
			b.Pop();
			b.Chain(V(0f, -1.35f), V(0.15f, -2.4f, 0.1f), 0.02f, 0.16f);
			b.SolidBetween(-0.3f, -0.4f, -0.3f, 0.3f, 1.2f, 0.3f);
		}

		/// <summary>The arm turns on a trestle at the pivot, 5 m out; four bent canes spread a net of 4 m just over the water 1.6 m down.</summary>
		private static void LiftNet(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2) b.Round(V(side * 0.55f, -0.3f), V(side * 0.08f, 1.75f), 0.06f, 0.05f, b.Sides(8));
			b.Round(V(-0.32f, 0.9f), V(0.32f, 0.9f), 0.04f, 0.04f, b.Sides(6));
			Vector3 tip = V(0f, 3.1f, 4.4f), heel = V(0f, 1.0f, -1.5f);
			b.Round(heel, tip, 0.075f, 0.045f, b.Sides(8));
			Lashing(b, V(0f, 1.62f, 0f), 0.11f, 4, 0.018f);
			b.Use(Surface.StoneTrim);
			b.Boulder(heel + V(0f, -0.32f), V(0.26f, 0.2f, 0.24f), 0.3f, 4);
			b.RopeLine(heel, heel + V(0f, -0.2f), 0f, 0.02f, 1);
			b.RopeLine(tip, tip + V(0f, -1.55f), 0f, 0.02f, 1);
			Vector3 hub = tip + V(0f, -1.55f);
			b.Use(Surface.Timber);
			for (int k = 0; k < 4; k++)
			{
				float x = k % 2 == 0 ? -1.9f : 1.9f, z = k < 2 ? -1.9f : 1.9f;
				b.Tube(PieceBuilder.Smooth(new[] { hub, hub + V(x * 0.5f, 0.02f, z * 0.5f), hub + V(x * 0.9f, -0.75f, z * 0.9f), hub + V(x, -1.5f, z) }, b.Fine ? 4 : 2), 0.03f, 6);
			}
			Vector3 At(float u, float v)
			{
				float s = u * 2f - 1f, t = v * 2f - 1f, pull = 1f - 0.12f * (1f - Math.Max(s * s, t * t));
				return hub + V(s * 1.9f * pull, -1.5f - 0.55f * (1f - s * s) * (1f - t * t), t * 1.9f * pull);
			}
			Netting(b, At, 16, 16);
			b.Use(Swatch.Rope);
			for (int k = 0; k < 4; k++)
			{
				var hem = new List<Vector3>();
				for (int i = 0; i <= 6; i++) hem.Add(k == 0 ? At(i / 6f, 0f) : k == 1 ? At(i / 6f, 1f) : k == 2 ? At(0f, i / 6f) : At(1f, i / 6f));
				b.Tube(hem, 0.014f, 4, null, false);
			}
			b.SolidBetween(-0.5f, -0.3f, -0.1f, 0.5f, 1.6f, 0.1f);
			b.SolidBetween(-0.25f, 0.45f, -1.75f, 0.25f, 1.1f, -1.2f);
		}

		/// <summary>0.36 m tall, looking along +z.</summary>
		private static void Gull(PieceBuilder b, bool back)
		{
			int sides = b.Sides(10);
			b.Use(Swatch.Cream);
			// Body from breast to tail, neck and head.
			Vector3[] m = { V(0f, 0.19f, 0.15f), V(0f, 0.2f, 0.08f), V(0f, 0.2f, -0.04f), V(0f, 0.21f, -0.16f), V(0f, 0.22f, -0.27f) };
			float[] r = { 0.02f, 0.072f, 0.082f, 0.05f, 0.012f };
			var rings = new List<Vector3[]>();
			for (int i = 0; i < 5; i++)
			{
				var ring = new Vector3[sides];
				for (int k = 0; k < sides; k++) ring[k] = m[i] + V(Sin(k / (double)sides) * r[i], Cos(k / (double)sides) * r[i] * 0.95f);
				rings.Add(ring);
			}
			b.Loft(rings, crease: 70f);
			Vector3 head = back ? V(0.025f, 0.355f, 0.085f) : V(0f, 0.36f, 0.135f);
			b.Tube(new[] { V(0f, 0.21f, 0.09f), V(0f, 0.29f, 0.12f), head }, 0.045f, sides, new[] { 1.3f, 0.85f, 0.8f });
			b.Ball(head, V(0.044f, 0.042f, 0.052f), sides);
			b.Use(Swatch.FlowerYellow);
			Vector3 beak = back ? V(0.075f, -0.008f, -0.045f) : V(0f, -0.012f, 0.1f);
			b.Round(head + beak * 0.4f, head + beak, 0.014f, 0.004f, 5);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Swatch.Steel);
				b.Push(V(side * 0.066f, 0.225f, -0.06f), V(0f, side * 4f, side * -14f));
				b.Hexa(new[] { V(-0.012f, -0.03f, -0.28f), V(0.012f, -0.03f, -0.28f), V(-0.012f, 0.0f, -0.28f), V(0.012f, 0.0f, -0.28f), V(-0.014f, -0.06f, 0.12f), V(0.014f, -0.06f, 0.12f), V(-0.014f, 0.05f, 0.12f), V(0.014f, 0.05f, 0.12f) }, 0.01f, 2);
				b.Pop();
				b.Use(Swatch.FlowerYellow);
				b.Round(V(side * 0.03f, 0.13f, 0.0f), V(side * 0.03f, 0.005f, 0.015f), 0.006f, 0.006f, 4);
				b.Box(side * 0.03f - 0.018f, 0f, 0.0f, side * 0.03f + 0.018f, 0.008f, 0.05f, 0f, 2);
			}
		}

		private static void FishBasket(PieceBuilder b)
		{
			b.Use(Swatch.Straw);
			b.Lathe(Vector3.zero, new[] { V2(0f, 0f), V2(0.26f, 0f), V2(0.34f, 0.3f), V2(0.36f, 0.32f), V2(0.33f, 0.33f), V2(0.3f, 0.28f), V2(0f, 0.22f) }, b.Sides(14), crease: 45f);
			// The weave: bands that go round, stakes that stand up.
			for (int k = 0; k < 5 && b.Fine; k++)
			{
				var band = new List<Vector3>();
				for (int i = 0; i <= 14; i++) band.Add(V(Sin(i / 14.0) * (0.272f + k * 0.0185f), 0.035f + k * 0.062f, Cos(i / 14.0) * (0.272f + k * 0.0185f)));
				b.Use(k == 2 ? Swatch.Sack : Swatch.Rope);
				b.Tube(band, 0.013f, 4, null, false);
			}
			for (int i = 0; i < 14 && b.Fine; i++) b.Round(V(Sin((i + 0.5) / 14.0) * 0.27f, 0.01f, Cos((i + 0.5) / 14.0) * 0.27f), V(Sin((i + 0.5) / 14.0) * 0.355f, 0.325f, Cos((i + 0.5) / 14.0) * 0.355f), 0.012f, 0.012f, 4, false, false);
			int count = b.Fine ? 11 : b.Middling ? 6 : 3;
			for (int i = 0; i < count; i++) Fish(b, V(b.Random.Between(-0.14f, 0.06f), 0.27f + 0.012f * i, b.Random.Between(-0.14f, 0.14f)), V(0f, b.Random.Between(0f, 360f), -84f), b.Random.Between(0.3f, 0.42f), i % 3 == 0 ? Swatch.Water : Swatch.Steel);
			b.SolidBetween(-0.3f, 0f, -0.3f, 0.3f, 0.36f, 0.3f);
		}
	}
}
