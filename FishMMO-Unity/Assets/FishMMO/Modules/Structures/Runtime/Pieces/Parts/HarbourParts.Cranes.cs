using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What lifts and hauls: cranes, treadwheels, winches, cradles, hoists.</summary>
	internal static partial class HarbourParts
	{
		/// <summary>The height of a great crane's axle and how far out its wheels run, from the foot of its house.</summary>
		internal const float TreadAxle = 2.35f, TreadSide = 2.35f;

		/// <summary>Where the ropes of the cranes end, in their own space.</summary>
		internal static readonly Vector3 CraneHook = V(0f, 2.95f, 3.57f), TreadHook = V(0f, 3.6f, 7.14f), HoistHook = V(0f, -2.3f, 1.67f);

		private static void AddCranes(List<BuiltinPiece> list)
		{
			list.Add(HarbourPart.SlipCradle, Facing.Any, "Slip Cradle", SlipCradle);
			list.Add(HarbourPart.StocksHull, Facing.Any, "Stocks Hull Frames", b => StocksHull(b, 0.3f));
			list.Add(HarbourPart.StocksHullPlanked, Facing.Any, "Stocks Hull Planked", b => StocksHull(b, 0.74f));
			list.Add(HarbourPart.Windlass, Facing.Any, "Windlass", Windlass);
			list.Add(HarbourPart.CraneJib, Facing.Any, "Crane Jib", CraneJib);
			list.Add(ShipsPart.SlingCrate, Facing.Any, "Sling Crate", b => Load(b, Vector3.zero, 0));
			list.Add(ShipsPart.SlingSacks, Facing.Any, "Sling Sacks", b => Load(b, Vector3.zero, 1));
			list.Add(ShipsPart.SlingBarrel, Facing.Any, "Sling Barrel", b => Load(b, Vector3.zero, 2));
			list.Add(HarbourPart.TreadCrane, Facing.Any, "Tread Crane", b => TreadCrane(b, false)).Ruin = b => TreadCrane(b, true);
			list.Add(HarbourPart.TreadWheel, Facing.Any, "Tread Wheel", TreadWheel);
			list.Add(HarbourPart.HoistBeam, Facing.Any, "Hoist Beam", HoistBeam);
		}

		/// <summary>A hook with its block, and what hangs from it: 0 a crate in slings, 1 sacks in a net, 2 a barrel.</summary>
		private static void Load(PieceBuilder b, Vector3 at, int load)
		{
			b.Use(Surface.Timber);
			b.Box(at.x - 0.07f, at.y - 0.34f, at.z - 0.11f, at.x + 0.07f, at.y - 0.04f, at.z + 0.11f, 0.03f, 1);
			b.Use(Swatch.Iron);
			b.Box(at.x - 0.085f, at.y - 0.36f, at.z - 0.03f, at.x + 0.085f, at.y, at.z + 0.03f, 0.006f, 1);
			Vector3 h = at + V(0f, -0.36f);
			b.Tube(PieceBuilder.Smooth(new[] { h, h + V(0f, -0.1f), h + V(0f, -0.17f, 0.07f), h + V(0f, -0.25f, 0.03f), h + V(0f, -0.24f, -0.06f), h + V(0f, -0.17f, -0.08f) }, b.Fine ? 3 : 1), 0.022f, 5);
			h += V(0f, -0.23f);
			if (load == 0)
			{
				b.Use(Surface.Timber);
				b.Box(h.x - 0.42f, h.y - 1.35f, h.z - 0.42f, h.x + 0.42f, h.y - 0.6f, h.z + 0.42f, 0.02f, 0);
				if (b.Middling)
				{
					for (int s = -1; s <= 1; s += 2)
					{
						b.Box(h.x - 0.45f, h.y - 1.38f, h.z + s * 0.36f - 0.06f, h.x + 0.45f, h.y - 0.57f, h.z + s * 0.36f + 0.06f, 0.012f, 1);
						b.Box(h.x + s * 0.36f - 0.06f, h.y - 1.375f, h.z - 0.45f, h.x + s * 0.36f + 0.06f, h.y - 0.575f, h.z + 0.45f, 0.012f, 1);
					}
				}
				b.Use(Swatch.Rope);
				for (int k = 0; k < 4; k++) b.Tube(new[] { h, h + V(k % 2 == 0 ? -0.45f : 0.45f, -0.57f, k < 2 ? -0.36f : 0.36f) }, 0.016f, 4);
			}
			else if (load == 1)
			{
				b.Use(Swatch.Sack);
				for (int i = 0; i < 5; i++) b.Ball(h + V(Sin(i / 4.0) * (i < 4 ? 0.25f : 0f), i < 4 ? -0.95f : -0.72f, Cos(i / 4.0) * (i < 4 ? 0.25f : 0f)), V(0.27f, 0.25f, 0.24f), b.Sides(9));
				Vector3 Bag(float u, float v)
				{
					float r = 0.04f + 0.55f * (float)Math.Sin(Math.PI * Math.Min(0.96f, 0.05f + v * 0.9f)), y = -0.02f - 1.25f * v;
					return h + V(Sin(u) * r, y, Cos(u) * r);
				}
				Netting(b, Bag, 14, 9, 0.011f);
			}
			else if (load == 2)
			{
				b.Use(Surface.Timber);
				b.Lathe(h + V(0f, -1.45f), new[] { V2(0f, 0.03f), V2(0.27f, 0.03f), V2(0.29f, 0f), V2(0.36f, 0.42f), V2(0.29f, 0.85f), V2(0.27f, 0.82f), V2(0f, 0.82f) }, b.Sides(14), crease: 35f);
				b.Use(Swatch.Iron);
				foreach (float y in new[] { 0.12f, 0.67f }) b.Lathe(h + V(0f, -1.45f), new[] { V2(0.315f, y), V2(0.33f, y + 0.005f), V2(0.335f, y + 0.05f), V2(0.32f, y + 0.055f) }, b.Sides(14));
				b.Use(Swatch.Rope);
				for (int k = -1; k <= 1; k += 2) b.Tube(new[] { h, h + V(k * 0.33f, -0.62f), h + V(k * 0.37f, -1.05f), h + V(k * 0.2f, -1.47f) }, 0.016f, 4);
			}
		}

		/// <summary>A sheave in its cheeks, turning about x.</summary>
		private static void Sheave(PieceBuilder b, Vector3 at, float radius)
		{
			b.Use(Surface.Timber);
			b.Round(at - V(0.045f, 0f), at + V(0.045f, 0f), radius, radius, b.Sides(12));
			b.Use(Swatch.Iron);
			b.Round(at - V(0.09f, 0f), at + V(0.09f, 0f), 0.03f, 0.03f, 6);
		}

		private static void SlipCradle(PieceBuilder b)
		{
			// Runners on ways that fall 1 in 4 towards −z; the bunks above them lie level, so the boat does too.
			b.Push(Vector3.zero, V(-14.04f, 0f, 0f));
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2) b.Box(side * 0.62f - 0.1f, 0.11f, -1.8f, side * 0.62f + 0.1f, 0.3f, 1.8f, 0.03f, 2);
			b.Pop();
			for (int i = -1; i <= 1; i++)
			{
				float z = i * 1.25f, foot = z * 0.25f + 0.24f;
				for (int side = -1; side <= 1; side += 2)
				{
					b.Box(side * 0.62f - 0.08f, foot, z - 0.08f, side * 0.62f + 0.08f, 0.66f, z + 0.08f, 0.015f, 1);
					// The cheeks that keep a hull from rolling.
					b.Hexa(new[] { V(side * 0.62f - 0.14f, 0.8f, z - 0.07f), V(side * 0.62f + 0.14f, 0.8f, z - 0.07f), V(side * 0.84f - 0.05f, 1.12f, z - 0.07f), V(side * 0.84f + 0.05f, 1.12f, z - 0.07f), V(side * 0.62f - 0.14f, 0.8f, z + 0.07f), V(side * 0.62f + 0.14f, 0.8f, z + 0.07f), V(side * 0.84f - 0.05f, 1.12f, z + 0.07f), V(side * 0.84f + 0.05f, 1.12f, z + 0.07f) }, 0.015f, 1);
				}
				b.Box(-1f, 0.64f, z - 0.09f, 1f, 0.82f, z + 0.09f, 0.02f, 0);
			}
			for (int side = -1; side <= 1 && b.Middling; side += 2) b.Beam(V(side * 0.7f, 0.0f, -1.3f), V(side * 0.7f, 0.68f, 0.05f), 0.06f, 0.12f, Up, 0.01f);
			b.Use(Swatch.Iron);
			if (b.Middling) b.Box(-0.05f, 0.6f, 1.3f, 0.05f, 0.7f, 1.6f, 0.01f, 2);
			b.SolidBetween(-0.95f, -0.2f, -1.6f, 0.95f, 1.0f, 1.5f);
		}

		/// <summary>A hull as the shipwrights leave it at the end of a day.</summary>
		/// <param name="planked">How far up the planks have come.</param>
		private static void StocksHull(PieceBuilder b, float planked)
		{
			ShipLines l = ShipsParts.Knarr;
			b.Push(V(0f, l.Draft));
			Shipwright.Backbone(b, l, 0.16f, 0.16f, 0.5f, 0.45f);
			float reach = l.Length * 0.5f - 1.75f;
			int ribs = b.Fine ? 23 : b.Middling ? 23 : 11;
			for (int i = 0; i < ribs; i++)
			{
				float x = Mix(-reach, reach, i / (ribs - 1f));
				Shipwright.Rib(b, l, l.Station(x, l.SheerAt(x).y - 0.1f), 0.12f, 0.13f, 0.06f, 1f + b.Random.Between(0f, 0.05f), 1f + b.Random.Between(0f, 0.05f), b.Fine ? 7 : 4);
			}
			// Each strake ends a little short of the one below it.
			Shipwright.Torn(b, l, 12, 0.05f, (t, s, side) => s < planked - 0.10f * (float)Math.Abs(t) && (s < planked - 0.17f || t < 0.25f - (planked - s) * 0.5f) ? 2f : -1f, Surface.Planks, 22, 3);
			b.Use(Surface.Timber);
			// Ribbands hold the bare frames to their shape until the planks do.
			foreach (float s in new[] { 0.72f, 0.93f }) if (s > planked) Shipwright.Rail(b, l, s, 0.05f, 0.09f, 0.03f, 0f, -0.86f, 0.86f, 18);
			for (int i = 0; i < 5 && b.Middling; i++)
			{
				float x = Mix(-reach * 0.75f, reach * 0.75f, i / 4f), y = 0.55f, half = l.HalfAt(x, y) - 0.12f;
				b.Box(x - 0.09f, y - 0.16f, -half, x + 0.09f, y, half, 0.02f, 2);
			}
			b.Pop();
			b.SolidBetween(-5.4f, 0f, -0.7f, 5.4f, 0.6f, 0.7f);
			b.SolidBetween(-4.4f, 0.4f, -1.9f, 4.4f, 1.3f, 1.9f);
			b.SolidBetween(-5.0f, 1.2f, -2.3f, 5.0f, 2.3f, 2.3f);
			b.SolidBetween(-7.2f, 0.6f, -0.9f, 7.2f, 3f, 0.9f);
		}

		/// <summary>A drum on two posts with bars to turn it, its axle along x, the rope leaving towards −z.</summary>
		private static void Windlass(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * 0.85f - 0.1f, -0.3f, -0.12f, side * 0.85f + 0.1f, 1.05f, 0.12f, 0.025f, 1);
				b.Beam(V(side * 0.85f, 0.62f, -0.08f), V(side * 0.85f, 0.03f, -0.85f), 0.14f, 0.14f, Right, 0.02f);
				b.Box(side * 0.85f - 0.09f, 0f, -0.95f, side * 0.85f + 0.09f, 0.14f, 0.55f, 0.02f, 2);
			}
			b.Round(V(-0.74f, 0.78f), V(0.74f, 0.78f), 0.17f, 0.17f, b.Sides(12));
			b.Use(Swatch.Iron);
			b.Round(V(-1.02f, 0.78f), V(1.02f, 0.78f), 0.035f, 0.035f, 6);
			b.Use(Swatch.Rope);
			int turns = b.Fine ? 9 : 1;
			for (int i = 0; i < turns; i++)
			{
				if (!b.Fine) { b.Round(V(-0.25f, 0.78f), V(0.25f, 0.78f), 0.21f, 0.21f, 8); break; }
				var loop = new List<Vector3>();
				for (int k = 0; k <= 12; k++) loop.Add(V(-0.25f + (i + k / 12f) * 0.055f, 0.78f + Sin(k / 12.0) * 0.195f, Cos(k / 12.0) * 0.195f));
				b.Tube(loop, 0.027f, 5, null, false);
			}
			b.Use(Surface.Timber);
			for (int k = 0; k < 4; k++)
			{
				float a = 0.06f + k * 0.25f, x = k % 2 == 0 ? 0.52f : 0.6f;
				Vector3 d = V(0f, Sin(a), Cos(a));
				b.Round(V(x, 0.78f) + d * 0.1f, V(x, 0.78f) + d * 0.82f, 0.032f, 0.026f, 6);
			}
			b.SolidBetween(-0.95f, 0f, -0.3f, 0.95f, 1.05f, 0.3f);
			b.SolidBetween(-0.95f, 0f, -0.9f, -0.75f, 0.5f, 0.5f);
			b.SolidBetween(0.75f, 0f, -0.9f, 0.95f, 0.5f, 0.5f);
		}

		/// <summary>5 m tall from the pivot, its hook 3.4 m out.</summary>
		private static void CraneJib(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Box(-0.17f, 0f, -0.17f, 0.17f, 4.3f, 0.17f, 0.035f, 1);
			b.Hexa(new[] { V(-0.17f, 4.29f, -0.17f), V(0.17f, 4.29f, -0.17f), V(-0.06f, 4.5f, -0.06f), V(0.06f, 4.5f, -0.06f), V(-0.17f, 4.29f, 0.17f), V(0.17f, 4.29f, 0.17f), V(-0.06f, 4.5f, 0.06f), V(0.06f, 4.5f, 0.06f) }, 0.02f, 1);
			b.Beam(V(0f, 3.62f, -0.75f), V(0f, 4.55f, 3.6f), 0.2f, 0.24f, Up, 0.03f);
			b.Beam(V(0f, 1.35f, 0.1f), V(0f, 4.1f, 2.15f), 0.16f, 0.2f, Up, 0.025f);
			if (b.Middling) for (int side = -1; side <= 1; side += 2) b.Beam(V(side * 0.16f, 2.6f, 0f), V(side * 0.16f, 4.0f, 0.9f), 0.06f, 0.14f, Up, 0.012f);
			b.Use(Swatch.Iron);
			if (b.Middling)
			{
				b.Box(-0.19f, 3.4f, -0.19f, 0.19f, 3.48f, 0.19f, 0.008f, 1);
				b.Box(-0.19f, 0.25f, -0.19f, 0.19f, 0.33f, 0.19f, 0.008f, 1);
				b.Beam(V(0f, 4.42f, 0f), V(0f, 4.7f, 3.4f), 0.05f, 0.02f, Up, 0f);
			}
			Sheave(b, V(0f, 4.36f, 3.42f), 0.15f);
			Sheave(b, V(0.0f, 3.98f, -0.35f), 0.12f);
			// The winch on the back of the post: a drum, a cogwheel and a crank.
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2) b.Box(side * 0.36f - 0.05f, 0.72f, -0.75f, side * 0.36f + 0.05f, 1.02f, 0.15f, 0.015f, 2);
			b.Round(V(-0.33f, 1.02f, -0.5f), V(0.33f, 1.02f, -0.5f), 0.13f, 0.13f, b.Sides(12));
			b.Use(Surface.Rope);
			b.Round(V(-0.2f, 1.02f, -0.5f), V(0.12f, 1.02f, -0.5f), 0.16f, 0.16f, b.Sides(10));
			b.Use(Swatch.Iron);
			b.Round(V(0.43f, 1.02f, -0.5f), V(0.47f, 1.02f, -0.5f), 0.3f, 0.3f, b.Sides(18));
			if (b.Fine) for (int i = 0; i < 18; i++) b.Box(0.43f, 1.02f + Cos(i / 18.0) * 0.31f - 0.022f, -0.5f + Sin(i / 18.0) * 0.31f - 0.022f, 0.47f, 1.02f + Cos(i / 18.0) * 0.31f + 0.022f, -0.5f + Sin(i / 18.0) * 0.31f + 0.022f);
			for (int side = -1; side <= 1; side += 2)
			{
				b.Tube(new[] { V(side * 0.33f, 1.02f, -0.5f), V(side * 0.6f, 1.02f, -0.5f), V(side * 0.6f, 1.02f + side * 0.3f, -0.55f), V(side * 0.86f, 1.02f + side * 0.3f, -0.55f) }, 0.022f, 5);
			}
			Vector3 hook = CraneHook;
			b.RopeLine(V(0f, 1.16f, -0.56f), V(0f, 4.0f, -0.47f), 0f, 0.022f, 1);
			b.RopeLine(V(0f, 4.09f, -0.3f), V(0f, 4.5f, 3.38f), 0.05f, 0.022f, 4);
			b.RopeLine(V(0f, 4.36f, 3.57f), hook, 0f, 0.022f, 1);
			b.SolidBetween(-0.2f, 0f, -0.2f, 0.2f, 4.3f, 0.2f);
			b.SolidBetween(-0.42f, 0.7f, -0.8f, 0.48f, 1.32f, -0.17f);
		}

		/// <summary>
		/// A house of posts and boards 3.2 m wide, 4 m deep and 5 m to the eaves, that turns on a stone foot; the jib leans
		/// out over the water, and the rope comes down 7 m out.
		/// </summary>
		/// <param name="ruin">The posts still stand and the axle lies in them; the roof, the jib and most of the boards are gone.</param>
		private static void TreadCrane(PieceBuilder b, bool ruin)
		{
			const float x1 = 1.55f, z0 = -2.1f, z1 = 1.7f, floor = 0.35f, eave = 5f;
			b.Use(Surface.Timber);
			// The turning ring of beams it all stands on.
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * 1.4f - 0.16f, 0.02f, z0 - 0.2f, side * 1.4f + 0.16f, floor, z1 + 0.2f, 0.03f, 2);
				b.Box(-x1 - 0.1f, 0.05f, side * 1.1f - 0.16f, x1 + 0.1f, floor - 0.04f, side * 1.1f + 0.16f, 0.03f, 0);
			}
			b.Use(Surface.Planks);
			b.Box(-x1, floor - 0.02f, z0, x1, floor + 0.05f, z1, 0f, 2);
			b.Use(Surface.Timber);
			foreach (float z in new[] { z0, -0.35f, z1 })
			{
				for (int side = -1; side <= 1; side += 2) b.Box(side * x1 - 0.12f, floor, z - 0.12f, side * x1 + 0.12f, ruin && z == z1 && side > 0 ? 2.7f : eave, z + 0.12f, 0.02f, 1);
				if (!ruin || z != z1) b.Box(-x1 - 0.2f, eave - 0.24f, z - 0.11f, x1 + 0.2f, eave, z + 0.11f, 0.02f, 0);
			}
			for (int side = -1; side <= 1; side += 2)
			{
				b.Box(side * x1 - 0.13f, eave - 0.02f, z0 - 0.35f, side * x1 + 0.13f, eave + 0.2f, ruin && side > 0 ? 0.1f : z1 + 0.35f, 0.02f, 2);
				b.Box(side * x1 - 0.1f, 3.7f, z0, side * x1 + 0.1f, 3.9f, ruin && side > 0 ? 0.3f : z1, 0.02f, 2);
				if (b.Middling)
				{
					b.Beam(V(side * (x1 + 0.02f), 3.9f, -0.3f), V(side * (x1 + 0.02f), eave - 0.05f, 0.9f), 0.08f, 0.16f, Up, 0.012f);
					b.Beam(V(side * (x1 + 0.02f), 3.9f, -0.4f), V(side * (x1 + 0.02f), eave - 0.05f, -1.6f), 0.08f, 0.16f, Up, 0.012f);
				}
			}
			// Boarded over the wheels and at the back; the front stays open for the one who gives the signs.
			void Boarded(Vector3 a, Vector3 c, float y0, float y1)
			{
				b.Use(Surface.Planks);
				int n = b.Fine ? Math.Max(1, (int)(StructureMath.Length(c - a) / 0.24f)) : 1;
				Vector3 d = (c - a) * (1f / n), o = Vector3.Cross(Up, StructureMath.Unit(c - a)) * 0.022f;
				for (int i = 0; i < n; i++)
				{
					if (ruin && (!b.Fine || PieceBuilder.Noise(V(i * 0.55f, a.x * 2f, a.z), 31) < 0.55f)) continue;
					Vector3 p = a + d * (i + 0.02f), q = a + d * (i + 0.98f), lift = o * (1f + (i % 2) * 0.4f);
					float low = y0 - (b.Fine ? b.Random.Between(0f, 0.07f) : 0f);
					b.Hexa(new[] { p - lift + V(0f, low), q - lift + V(0f, low), p - lift + V(0f, y1), q - lift + V(0f, y1), p + lift + V(0f, low), q + lift + V(0f, low), p + lift + V(0f, y1), q + lift + V(0f, y1) }, 0f, 1);
				}
			}
			for (int side = -1; side <= 1; side += 2) Boarded(V(side * (x1 + 0.13f), 0f, z0), V(side * (x1 + 0.13f), 0f, z1), 3.85f, eave);
			Boarded(V(x1, 0f, z0 - 0.13f), V(-x1, 0f, z0 - 0.13f), floor, eave);
			Boarded(V(-x1, 0f, z1 + 0.13f), V(x1, 0f, z1 + 0.13f), 4.35f, eave);
			// Axle and drum between the wheels.
			b.Use(Surface.Timber);
			b.Round(V(-TreadSide - 0.75f, TreadAxle, -0.35f), V(TreadSide + 0.75f, TreadAxle, -0.35f), 0.15f, 0.15f, b.Sides(12));
			b.Round(V(-0.9f, TreadAxle, -0.35f), V(0.9f, TreadAxle, -0.35f), 0.3f, 0.3f, b.Sides(14));
			b.Use(Surface.Rope);
			b.Round(V(-0.6f, TreadAxle, -0.35f), V(0.35f, TreadAxle, -0.35f), 0.345f, 0.345f, b.Sides(12));
			for (int side = -1; side <= 1; side += 2)
			{
				// Outer bearings of the axle.
				b.Use(Surface.Timber);
				b.Beam(V(side * (TreadSide + 0.66f), 0.2f, -1.3f), V(side * (TreadSide + 0.66f), TreadAxle + 0.1f, -0.4f), 0.13f, 0.16f, Right, 0.02f);
				b.Beam(V(side * (TreadSide + 0.66f), 0.2f, 0.6f), V(side * (TreadSide + 0.66f), TreadAxle + 0.1f, -0.3f), 0.13f, 0.16f, Right, 0.02f);
				b.Box(side * (TreadSide + 0.66f) - 0.1f, 0.05f, -1.5f, side * (TreadSide + 0.66f) + 0.1f, 0.24f, 0.8f, 0.02f, 2);
				foreach (float z in new[] { -1.25f, 0.55f }) b.Box(side > 0 ? x1 : -TreadSide - 0.75f, 0.07f, z - 0.1f, side > 0 ? TreadSide + 0.75f : -x1, 0.22f, z + 0.1f, 0.02f, 0);
				b.Use(Swatch.Iron);
				b.Round(V(side * (TreadSide + 0.72f), TreadAxle, -0.35f), V(side * (TreadSide + 0.8f), TreadAxle, -0.35f), 0.2f, 0.18f, 8);
			}
			// The jib: two long timbers that meet over the water, propped from the house.
			Vector3 tip = V(0f, 8.2f, 6.9f);
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2)
			{
				if (ruin)
				{
					// One prop still leans where the jib was; the jib itself is a stump.
					if (side < 0) b.Beam(V(-0.7f, 1.0f, z1), V(-0.5f, 3.9f, 2.65f), 0.17f, 0.22f, Up, 0.025f);
					else b.Beam(V(0.62f, 3.8f, -1.9f), V(0.58f, 4.45f, -0.6f), 0.2f, 0.3f, Up, 0.03f);
					continue;
				}
				b.Beam(V(side * 0.62f, 3.8f, -1.9f), tip + V(side * 0.13f, 0f), 0.2f, 0.3f, Up, 0.03f);
				b.Beam(V(side * 0.7f, 1.0f, z1), V(side * 0.36f, 6.05f, 3.35f), 0.17f, 0.22f, Up, 0.025f);
			}
			if (ruin)
			{
				b.Use(Surface.Timber);
				// A few rafters, one of them down.
				foreach (float z in new[] { z0 - 0.1f, -0.9f }) for (int side = -1; side <= 1; side += 2) if (z < -1f || side < 0) b.Beam(V(side * (x1 + 0.3f), eave + 0.05f, z), V(0f, 6.8f, z), 0.09f, 0.16f, Up, 0.012f);
				b.Beam(V(1.2f, floor + 0.1f, 1.2f), V(0.2f, 3.3f, -0.1f), 0.09f, 0.16f, Up, 0.012f);
				b.SolidBetween(-x1 - 0.1f, 0f, z0 - 0.15f, x1 + 0.1f, 3.2f, z1 + 0.15f);
				for (int side = -1; side <= 1; side += 2) b.SolidBetween(side > 0 ? x1 : -TreadSide - 0.8f, 0f, -1.6f, side > 0 ? TreadSide + 0.8f : -x1, 2.2f, 0.9f);
				return;
			}
			for (int i = 0; i < 3 && b.Middling; i++)
			{
				float t = 0.45f + i * 0.2f;
				b.Box(-Mix(0.62f, 0.13f, t) - 0.05f, Mix(3.8f, 8.2f, t) - 0.07f, Mix(-1.9f, 6.9f, t) - 0.07f, Mix(0.62f, 0.13f, t) + 0.05f, Mix(3.8f, 8.2f, t) + 0.07f, Mix(-1.9f, 6.9f, t) + 0.07f, 0.015f, 0);
			}
			Sheave(b, tip, 0.24f);
			Sheave(b, V(0f, 5.1f, 0.9f), 0.2f);
			b.RopeLine(V(0f, TreadAxle + 0.35f, -0.35f), V(0f, 5.1f, 0.7f), 0f, 0.03f, 1);
			b.RopeLine(V(0f, 5.32f, 0.9f), tip + V(0f, 0.24f), 0.08f, 0.03f, 4);
			Vector3 hook = TreadHook;
			b.RopeLine(tip + V(0f, 0f, 0.24f), hook, 0f, 0.03f, 1);
			// A steep roof over it, pierced by the jib.
			b.Use(Surface.Shingle);
			const float ridge = 6.9f;
			int rows = b.Fine ? 9 : 1;
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < rows; i++)
				{
					float a = i / (float)rows, c = (i + 1f) / rows, xa = Mix(x1 + 0.45f, 0f, a), xc = Mix(x1 + 0.45f, 0f, c), ya = Mix(eave - 0.02f, ridge, a), yc = Mix(eave - 0.02f, ridge, c), lap = b.Fine ? 0.045f : 0.02f;
					var p = new[] { V(side * xa, ya, z0 - 0.4f), V(side * xa, ya, z1 + 0.4f), V(side * xc, yc, z0 - 0.4f), V(side * xc, yc, z1 + 0.4f) };
					Vector3 o = V(side * lap * 0.77f, lap * 0.64f);
					if (side > 0)
					{
						b.Quad(p[1] + o, p[0] + o, p[2], p[3], 2);
						b.Quad(p[0] + o, p[1] + o, p[1] - o, p[0] - o, 2);
						b.Quad(p[0] - o, p[1] - o, p[3] - o, p[2] - o, 2);
					}
					else
					{
						b.Quad(p[0] + o, p[1] + o, p[3], p[2], 2);
						b.Quad(p[1] + o, p[0] + o, p[0] - o, p[1] - o, 2);
						b.Quad(p[1] - o, p[0] - o, p[2] - o, p[3] - o, 2);
					}
				}
				b.Use(Surface.Timber);
				foreach (float z in new[] { z0 - 0.4f, z1 + 0.4f }) b.Beam(V(side * (x1 + 0.5f), eave - 0.1f, z), V(0f, ridge, z), 0.05f, 0.18f, Up, 0.01f);
				b.Use(Surface.Shingle);
			}
			b.Use(Surface.Planks);
			foreach (float z in new[] { z0 - 0.1f, z1 + 0.1f })
			{
				b.Triangle(V(-x1, eave, z), V(x1, eave, z), V(0f, ridge - 0.15f, z), 1);
				b.Triangle(V(x1, eave, z), V(-x1, eave, z), V(0f, ridge - 0.15f, z), 1);
			}
			b.Use(Surface.Timber);
			b.Box(-0.1f, ridge - 0.08f, z0 - 0.45f, 0.1f, ridge + 0.08f, z1 + 0.45f, 0.03f, 2);
			b.SolidBetween(-x1 - 0.1f, 0f, z0 - 0.15f, x1 + 0.1f, eave, z1 + 0.15f);
			for (int side = -1; side <= 1; side += 2) b.SolidBetween(side > 0 ? x1 : -TreadSide - 0.8f, 0f, -2.2f, side > 0 ? TreadSide + 0.8f : -x1, 4.3f, 1.5f);
		}

		/// <summary>3.8 m across and 1.1 m wide about an axle along x at the pivot: two rims, spokes, treads inside.</summary>
		private static void TreadWheel(PieceBuilder b)
		{
			const float outer = 1.9f;
			int sides = b.Fine ? 28 : b.Middling ? 18 : 12;
			for (int side = -1; side <= 1; side += 2)
			{
				b.Push(V(side * 0.55f, 0f), V(0f, 0f, -90f));
				b.Use(Surface.Timber);
				b.Lathe(Vector3.zero, new[] { V2(outer - 0.22f, -0.05f), V2(outer, -0.05f), V2(outer, 0.05f), V2(outer - 0.22f, 0.05f), V2(outer - 0.22f, -0.05f) }, sides, crease: 30f);
				b.Pop();
				for (int i = 0; i < 4; i++)
				{
					Vector3 d = V(0f, Cos(i / 8.0), Sin(i / 8.0)), o = V(0f, -d.z, d.y) * 0.2f;
					b.Beam(V(side * 0.55f, 0f) + o + d * -1.72f, V(side * 0.55f, 0f) + o + d * 1.72f, 0.08f, 0.11f, V(0f, -d.z, d.y), 0.012f);
				}
			}
			b.Use(Surface.Planks);
			int treads = b.Fine ? 36 : sides;
			for (int i = 0; i < treads; i++)
			{
				double a = i / (double)treads, n = (i + 0.93) / treads;
				float r0 = outer - 0.1f, r1 = outer - 0.045f;
				Vector3 p = V(0f, Cos(a), Sin(a)), q = V(0f, Cos(n), Sin(n));
				b.Hexa(new[] { V(-0.52f, 0f) + q * r0, V(0.52f, 0f) + q * r0, V(-0.52f, 0f) + q * r1, V(0.52f, 0f) + q * r1, V(-0.52f, 0f) + p * r0, V(0.52f, 0f) + p * r0, V(-0.52f, 0f) + p * r1, V(0.52f, 0f) + p * r1 }, 0f, 0);
			}
		}

		private static void HoistBeam(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Box(-0.13f, -0.16f, -0.6f, 0.13f, 0.14f, 1.75f, 0.03f, 2);
			b.Beam(V(0f, -1.05f, 0.05f), V(0f, -0.12f, 1.05f), 0.12f, 0.14f, Up, 0.02f);
			// A little roof keeps the rain off the wheel.
			for (int side = -1; side <= 1; side += 2) b.Hexa(new[] { V(side > 0 ? 0f : -0.36f, side > 0 ? 0.38f : 0.13f, 0.1f), V(side > 0 ? 0.36f : 0f, side > 0 ? 0.13f : 0.38f, 0.1f), V(side > 0 ? 0f : -0.36f, side > 0 ? 0.43f : 0.18f, 0.1f), V(side > 0 ? 0.36f : 0f, side > 0 ? 0.18f : 0.43f, 0.1f), V(side > 0 ? 0f : -0.36f, side > 0 ? 0.38f : 0.13f, 1.95f), V(side > 0 ? 0.36f : 0f, side > 0 ? 0.13f : 0.38f, 1.95f), V(side > 0 ? 0f : -0.36f, side > 0 ? 0.43f : 0.18f, 1.95f), V(side > 0 ? 0.36f : 0f, side > 0 ? 0.18f : 0.43f, 1.95f) }, 0.01f, 2);
			b.Box(-0.03f, 0.1f, 0.1f, 0.03f, 0.4f, 0.2f, 0f, 1);
			b.Box(-0.03f, 0.1f, 1.62f, 0.03f, 0.4f, 1.72f, 0f, 1);
			Sheave(b, V(0f, -0.3f, 1.5f), 0.17f);
			b.Use(Swatch.Iron);
			for (int side = -1; side <= 1; side += 2) b.Box(side * 0.08f - 0.012f, -0.42f, 1.45f, side * 0.08f + 0.012f, 0.0f, 1.55f, 0f, 1);
			Vector3 hook = HoistHook;
			b.Use(Swatch.Rope);
			b.Tube(new[] { V(0f, -0.3f, 1.67f), hook }, 0.02f, 5);
			b.Tube(PieceBuilder.Hang(V(0f, -0.3f, 1.33f), V(0f, -1.6f, 0.2f), 0.05f, 3), 0.02f, 5);
		}
	}
}
