using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What lies, hangs and stands on a ship besides its sails: anchors, oars, rudders, lanterns, carved heads.</summary>
	internal static partial class ShipsParts
	{
		private static void AddGear(List<BuiltinPiece> list)
		{
			list.Add(ShipsPart.Anchor, Facing.Any, "Ship Anchor", Anchor);
			list.Add(ShipsPart.Oar, Facing.Any, "Ship Oar", Oar);
			list.Add(ShipsPart.OarPair, Facing.Any, "Shipped Oars", ShippedOars);
			list.Add(ShipsPart.SteeringOar, Facing.Any, "Steering Oar", SteeringOar);
			list.Add(ShipsPart.Rudder, Facing.Any, "Ship Rudder", Rudder);
			list.Add(ShipsPart.Wheel, Facing.Any, "Ships Wheel", WheelStand);
			list.Add(ShipsPart.Capstan, Facing.Any, "Capstan", Capstan);
			list.Add(ShipsPart.RopeCoil, Facing.Any, "Rope Coil", RopeCoil);
			list.Add(ShipsPart.Shield, Facing.Any, "Ship Shield Halved", b => Shield(b, 4));
			list.Add(ShipsPart.Shield, Facing.Any, "Ship Shield Eighths", b => Shield(b, 8));
			list.Add(ShipsPart.Shield, Facing.Any, "Ship Shield Ringed", b => Shield(b, 1));
			list.Add(ShipsPart.SternLantern, Facing.Any, "Stern Lantern", SternLantern);
			list.Add(ShipsPart.Gangplank, Facing.Any, "Gangplank", Gangplank);
			list.Add(ShipsPart.ShipStair, Facing.Any, "Ship Stair", ShipStair);
			list.Add(ShipsPart.Shore, Facing.Any, "Hull Shore", HullShore);
			list.Add(ShipsPart.KeelBlock, Facing.Any, "Keel Block", KeelBlock);
			list.Add(ShipsPart.DragonHead, Facing.Any, "Dragon Head", DragonHead);
			list.Add(ShipsPart.SpiralHead, Facing.Any, "Spiral Head", SpiralHead);
			list.Add(ShipsPart.SwanHead, Facing.Any, "Swan Head", SwanHead);
			list.Add(ShipsPart.Ballista, Facing.Any, "Deck Ballista", Ballista);
			list.Add(ShipsPart.HatchCover, Facing.Any, "Hatch Cover", HatchCover);
			list.Add(ShipsPart.HeapedNet, Facing.Any, "Heaped Net", HeapedNet);
		}

		/// <summary>Hangs from its ring at the pivot, flukes along x, 1.5 m down.</summary>
		private static void Anchor(PieceBuilder b)
		{
			b.Use(Swatch.Iron);
			b.Round(V(0f, -0.12f), V(0f, -1.45f), 0.035f, 0.055f, 7);
			var arms = new List<Vector3>();
			int steps = b.Fine ? 10 : 4;
			for (int i = 0; i <= steps; i++)
			{
				double a = Math.PI * (0.10 + 0.80 * i / steps);
				arms.Add(V((float)Math.Cos(a) * 0.62f, -0.86f - (float)Math.Sin(a) * 0.62f));
			}
			b.Tube(arms, 0.045f, 6);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Push(k > 0 ? arms[0] : arms[steps], V(0f, 0f, k * -20f), new Vector3(k, 1f, 1f));
				b.Hexa(new[] { V(-0.05f, -0.18f, -0.12f), V(-0.01f, -0.18f, -0.12f), V(-0.02f, 0.16f, -0.02f), V(0.01f, 0.16f, -0.02f), V(-0.05f, -0.18f, 0.12f), V(-0.01f, -0.18f, 0.12f), V(-0.02f, 0.16f, 0.02f), V(0.01f, 0.16f, 0.02f) }, 0.008f, 1);
				b.Pop();
			}
			b.Use(Surface.Timber);
			b.Beam(V(0f, -0.24f, -0.55f), V(0f, -0.24f, 0.55f), 0.09f, 0.10f, Up, 0.02f);
			if (!b.Fine) return;
			b.Use(Swatch.Iron);
			var ring = new List<Vector3>();
			for (int i = 0; i <= 8; i++) ring.Add(V((float)Math.Sin(Tau * i / 8) * 0.09f, -0.06f + (float)Math.Cos(Tau * i / 8) * 0.09f));
			b.Tube(ring, 0.014f, 4, null, false);
		}

		/// <summary>Pivots in its port at the origin: 1.2 m inboard (−z), 3.6 m outboard and down to the water 0.9 m below.</summary>
		private static void Oar(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			Vector3 hand = V(0f, 0.36f, -1.25f), grip = V(0f, 0.27f, -0.95f), neck = V(0f, -0.72f, 2.5f), tip = V(0f, -1.04f, 3.6f);
			b.Round(hand, grip, 0.02f, 0.022f, 6);
			b.Round(grip, neck, 0.036f, 0.028f, 6, true, false);
			Blade(b, neck, tip, V(1f, 0f, 0f));
			b.SolidBetween(-0.06f, 0f, -0.85f, 0.06f, 0.4f, 0f);
		}

		/// <summary>The blade of an oar or paddle, widest two thirds down.</summary>
		private static void Blade(PieceBuilder b, Vector3 neck, Vector3 tip, Vector3 across, float size = 1f)
		{
			Vector3 flat = Vector3.Cross(StructureMath.Unit(tip - neck), across);
			var rings = new List<Vector3[]>();
			float[] wide = { 0.03f, 0.075f, 0.095f, 0.085f };
			for (int i = 0; i < 4; i++)
			{
				Vector3 p = neck + (tip - neck) * (i / 3f), w = across * (wide[i] * size), h = flat * (i == 0 ? 0.025f : 0.012f);
				rings.Add(new[] { p - w + h, p - w - h, p + w - h, p + w + h });
			}
			Shipwright.Timber(b, rings);
		}

		/// <summary>Two oars laid along the thwarts, 3 m along x.</summary>
		private static void ShippedOars(PieceBuilder b)
		{
			for (int k = 0; k < 2; k++)
			{
				float z = -0.12f + 0.26f * k, skew = 0.09f * (k * 2 - 1);
				b.Use(Surface.Timber);
				b.Round(V(-1.45f, 0.035f + 0.02f * k, z + skew), V(0.7f, 0.035f, z - skew * 0.6f), 0.026f, 0.024f, 6);
				b.Box(0.68f, 0.022f, z - skew * 0.6f - 0.07f, 1.45f, 0.045f, z - skew * 0.6f + 0.07f, 0.01f, 0);
			}
		}

		/// <summary>Hung on the ship's side at the pivot, the blade in the water below; its tiller points inboard (−z).</summary>
		private static void SteeringOar(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(V(0.12f, 0.75f, 0.12f), V(-0.1f, -0.65f, 0.16f), 0.05f, 0.055f, 8);
			b.Hexa(new[] { V(-0.42f, -1.95f, 0.14f), V(-0.02f, -1.95f, 0.14f), V(-0.17f, -0.55f, 0.11f), V(-0.03f, -0.55f, 0.11f), V(-0.42f, -1.95f, 0.18f), V(-0.02f, -1.95f, 0.18f), V(-0.17f, -0.55f, 0.21f), V(-0.03f, -0.55f, 0.21f) }, 0.015f, 1);
			b.Beam(V(0.10f, 0.68f, 0.14f), V(0.02f, 0.72f, -0.75f), 0.05f, 0.05f, Up, 0.012f);
			b.SolidBetween(-0.03f, 0.4f, -0.77f, 0.13f, 0.78f, 0.1f);
			b.Box(-0.10f, -0.14f, -0.02f, 0.12f, 0.14f, 0.09f, 0.03f, 1);
			if (!b.Middling) return;
			b.Use(Surface.Rope);
			b.Round(V(0.03f, 0.02f, 0.13f), V(0.0f, -0.12f, 0.135f), 0.075f, 0.075f, 7);
		}

		/// <summary>Hung on a sternpost at the pivot, 2.4 m down and 0.8 m aft (−x), with a tiller forward over the deck.</summary>
		private static void Rudder(PieceBuilder b)
		{
			b.Use(Surface.Tarred);
			b.Hexa(new[] { V(-0.85f, -2.4f, -0.05f), V(0f, -2.4f, -0.06f), V(-0.42f, -0.2f, -0.05f), V(0f, -0.2f, -0.07f), V(-0.85f, -2.4f, 0.05f), V(0f, -2.4f, 0.06f), V(-0.42f, -0.2f, 0.05f), V(0f, -0.2f, 0.07f) }, 0.02f, 1);
			b.Use(Surface.Timber);
			b.Box(-0.30f, -0.25f, -0.08f, 0f, 0.32f, 0.08f, 0.02f, 1);
			b.Beam(V(-0.2f, 0.2f), V(1.5f, 0.34f), 0.075f, 0.075f, Up, 0.02f);
			b.SolidBetween(0f, 0.1f, -0.07f, 1.52f, 0.4f, 0.07f);
			b.SolidBetween(-0.85f, -2.4f, -0.1f, 0f, 0.32f, 0.1f);
			if (!b.Middling) return;
			b.Use(Swatch.Iron);
			for (int i = 0; i < 3; i++) b.Box(-0.52f - 0.10f * i, -0.55f - i * 0.75f, -0.078f, 0.1f, -0.47f - i * 0.75f, 0.078f, 0.006f, 0);
		}

		/// <summary>A wheel on a stand: the helmsman stands at −x and looks to +x.</summary>
		private static void WheelStand(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Push(Vector3.zero, V(0f, 90f));
			for (int k = 0; k < 2; k++) b.Extrude(new[] { V2(-0.22f, 0f), V2(0.22f, 0f), V2(0.15f, 0.5f), V2(0.11f, 0.98f), V2(0f, 1.06f), V2(-0.11f, 0.98f), V2(-0.15f, 0.5f) }, -0.18f + k * 0.4f, -0.11f + k * 0.4f, 0.012f, 1);
			b.Round(V(0f, 0.9f, -0.36f), V(0f, 0.9f, 0.34f), 0.08f, 0.08f, 9);
			const int spokes = 8;
			int around = b.Fine ? 16 : 8;
			var rim = new List<Vector3>();
			for (int i = 0; i <= around; i++) rim.Add(V((float)Math.Sin(Tau * i / around) * 0.48f, 0.9f + (float)Math.Cos(Tau * i / around) * 0.48f, -0.34f));
			b.Sweep(rim, new[] { V2(-0.035f, -0.03f), V2(-0.035f, 0.03f), V2(0.035f, 0.03f), V2(0.035f, -0.03f) }, V(0f, 0f, 1f), null, false, 60f);
			for (int i = 0; i < spokes && b.Middling; i++)
			{
				float s = (float)Math.Sin(Tau * i / spokes), c = (float)Math.Cos(Tau * i / spokes);
				b.Round(V(s * 0.06f, 0.9f + c * 0.06f, -0.34f), V(s * 0.66f, 0.9f + c * 0.66f, -0.34f), 0.022f, 0.026f, 6);
			}
			b.Use(Swatch.Iron);
			b.Ball(V(0f, 0.9f, -0.38f), V(0.07f, 0.07f, 0.04f), 8);
			b.Pop();
			b.SolidBetween(-0.4f, 0f, -0.3f, 0.3f, 1.3f, 0.3f);
		}

		private static void Capstan(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Lathe(Vector3.zero, new[] { V2(0.42f, 0f), V2(0.42f, 0.08f), V2(0.30f, 0.10f), V2(0.22f, 0.36f), V2(0.27f, 0.62f), V2(0.36f, 0.66f), V2(0.37f, 0.86f), V2(0.30f, 0.94f), V2(0f, 0.97f) }, 12);
			for (int i = 0; i < 4; i++)
			{
				b.Push(V(0f, 0.76f), V(0f, i * 90f + 20f));
				b.Round(V(0f, 0f, 0.3f), V(0f, 0f, 1.25f), 0.035f, 0.028f, 6);
				b.Pop();
			}
			b.Use(Surface.Rope);
			for (int i = 0; i < 3 && b.Middling; i++) b.Lathe(V(0f, 0.24f + i * 0.055f), new[] { V2(0.22f, 0f), V2(0.27f, 0.027f), V2(0.22f, 0.055f) }, 12);
			b.SolidBetween(-0.35f, 0f, -0.35f, 0.35f, 0.95f, 0.35f);
		}

		private static void RopeCoil(PieceBuilder b)
		{
			b.Use(Surface.Rope);
			int turns = b.Fine ? 4 : b.Middling ? 2 : 1, steps = b.Fine ? 14 : 8;
			for (int k = 0; k < turns; k++)
			{
				float thick = 0.042f * (b.Fine ? 1f : 3.2f / turns), y = 0.045f + k * 0.075f * 4f / turns, r = 0.30f - k * 0.015f + b.Random.Between(-0.015f, 0.015f);
				var loop = new List<Vector3>();
				for (int i = 0; i <= steps; i++) loop.Add(V((float)Math.Sin(Tau * i / steps) * r, y, (float)Math.Cos(Tau * i / steps) * r));
				b.Tube(loop, thick, 5, null, false);
			}
			if (b.Fine) b.Tube(PieceBuilder.Smooth(new[] { V(0.29f, 0.3f, 0f), V(0.35f, 0.18f, 0.1f), V(0.42f, 0.04f, 0.22f), V(0.38f, 0.03f, 0.48f), V(0.55f, 0.03f, 0.62f) }, 3), 0.036f, 5);
		}

		/// <summary>A round shield 0.9 m across that hangs with its back at z = 0, its middle at the pivot.</summary>
		private static void Shield(PieceBuilder b, int fields)
		{
			b.Push(Vector3.zero, V(90f, 0f, 0f));
			for (int i = 0; i < fields; i++)
			{
				b.Use(i % 2 == 0 ? Surface.Cloth : Surface.ClothTrim);
				b.Lathe(Vector3.zero, new[] { V2(0.44f, 0.03f), V2(0.30f, 0.055f), V2(0.10f, 0.07f) }, fields == 1 ? 18 : 20 / fields, i * 360f / fields, (i + 1) * 360f / fields);
			}
			if (fields == 1)
			{
				b.Use(Surface.ClothTrim);
				b.Lathe(Vector3.zero, new[] { V2(0.31f, 0.056f), V2(0.24f, 0.068f), V2(0.18f, 0.066f) }, 18);
			}
			b.Use(Surface.Planks);
			b.Lathe(Vector3.zero, new[] { V2(0f, 0f), V2(0.44f, 0f) }, 14);
			b.Use(Swatch.Iron);
			b.Lathe(Vector3.zero, new[] { V2(0.44f, 0f), V2(0.47f, 0.01f), V2(0.47f, 0.035f), V2(0.43f, 0.042f) }, 18);
			b.Lathe(Vector3.zero, new[] { V2(0.13f, 0.065f), V2(0.13f, 0.08f), V2(0.095f, 0.09f), V2(0.07f, 0.135f), V2(0f, 0.155f) }, 10);
			b.Pop();
		}

		/// <summary>A great lantern on a stem, its foot at the pivot.</summary>
		private static void SternLantern(PieceBuilder b)
		{
			b.Use(Swatch.Iron);
			b.Tube(new[] { V(0f, 0f), V(0f, 0.32f), V(0f, 0.52f) }, 0.032f, 6);
			b.Lathe(V(0f, 0.5f), new[] { V2(0.03f, 0f), V2(0.18f, 0.07f), V2(0.18f, 0.11f), V2(0f, 0.11f) }, 8);
			b.Lathe(V(0f, 1.05f), new[] { V2(0f, 0f), V2(0.27f, 0f), V2(0.24f, 0.05f), V2(0.12f, 0.17f), V2(0.05f, 0.22f), V2(0.055f, 0.28f), V2(0f, 0.36f) }, 8);
			for (int i = 0; i < 8 && b.Middling; i++)
			{
				float s = (float)Math.Sin(Tau * i / 8), c = (float)Math.Cos(Tau * i / 8);
				b.Round(V(s * 0.175f, 0.6f, c * 0.175f), V(s * 0.235f, 1.06f, c * 0.235f), 0.012f, 0.012f, 4, false, false);
			}
			b.Use(Swatch.Wax);
			b.Lathe(V(0f, 0.61f), new[] { V2(0.165f, 0f), V2(0.22f, 0.44f) }, 8);
			b.Mark(MarkKind.Lantern, V(0f, 0.85f), 1.3f);
		}

		/// <summary>
		/// A plank with battens to walk aboard: its foot at the pivot, 3 m long towards −z and 1 m up there. Stretch it to the
		/// ship; it reaches 0.3 m past the top.
		/// </summary>
		private static void Gangplank(PieceBuilder b)
		{
			const float half = 0.45f;
			b.Use(Surface.Planks);
			// Rises to the ship's rail, then lies level on it.
			b.Hexa(new[] { V(-half, 0.95f, -3f), V(half, 0.95f, -3f), V(-half, 1f, -3f), V(half, 1f, -3f), V(-half, -0.05f, 0f), V(half, -0.05f, 0f), V(-half, 0f, 0f), V(half, 0f, 0f) }, 0.008f, 2);
			b.Box(-half, 0.95f, -3.3f, half, 1f, -3f, 0.008f, 2, PieceBuilder.Faces.Front);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2) b.Beam(V(k * (half - 0.05f), -0.1f, 0f), V(k * (half - 0.05f), 0.9f, -3f), 0.06f, 0.1f, Up, 0.01f);
			for (int i = 0; i < 9 && b.Middling; i++)
			{
				float t = (i + 0.7f) / 9f;
				b.Beam(V(-half, t, -3f * t), V(half, t, -3f * t), 0.06f, 0.05f, Up, 0.01f);
			}
			b.Ramp(half, 0f, 0f, -3f, 1f, 0.1f);
			b.SolidBetween(-half, 0.9f, -3.3f, half, 1f, -2.98f);
		}

		/// <summary>Steep open steps: 1 m up and 1.1 m towards −z from the foot at the pivot, 0.9 m wide.</summary>
		private static void ShipStair(PieceBuilder b)
		{
			const float half = 0.45f;
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k += 2) b.Beam(V(k * (half + 0.02f), -0.02f, 0.12f), V(k * (half + 0.02f), 0.96f, -1.08f), 0.05f, 0.2f, Up, 0.01f);
			b.Use(Surface.Planks);
			for (int i = 1; i <= 5; i++)
			{
				float y = i * 0.2f, z = -(i - 1) * 0.22f;
				if (b.Middling) b.Box(-half, y - 0.045f, z - 0.25f, half, y, z + 0.02f, 0.008f, 0);
			}
			if (!b.Middling) b.Quad(V(half, 0f, 0.1f), V(half, 1f, -1.1f), V(-half, 1f, -1.1f), V(-half, 0f, 0.1f));
			b.Ramp(half + 0.04f, 0.22f, 0f, -0.88f, 1f, 0.1f);
			b.SolidBetween(-half - 0.04f, 0.9f, -1.12f, half + 0.04f, 1f, -0.86f);
		}

		/// <summary>A prop from the ground 0.75 m out (+z) up to a hull 1 m high at the pivot.</summary>
		private static void HullShore(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Round(V(0f, 0f, 0.75f), V(0f, 1.02f, 0f), 0.075f, 0.065f, 7);
			b.Box(-0.22f, -0.02f, 0.55f, 0.22f, 0.07f, 0.98f, 0.02f, 0);
			b.Hexa(new[] { V(-0.16f, 0.9f, -0.05f), V(0.16f, 0.9f, -0.05f), V(-0.16f, 1.12f, -0.02f), V(0.16f, 1.12f, -0.02f), V(-0.16f, 0.92f, 0.03f), V(0.16f, 0.92f, 0.03f), V(-0.16f, 1.13f, 0.06f), V(0.16f, 1.13f, 0.06f) }, 0.015f, 0);
			b.Solid(V(0f, 0.5f, 0.38f), V(0.14f, 1f, 0.2f));
		}

		/// <summary>Crossed baulks under a keel, 0.3 m high.</summary>
		private static void KeelBlock(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Push(V(0f, 0.08f), V(0f, 4f, 0f));
			b.Box(-0.13f, -0.08f, -0.65f, 0.13f, 0.08f, 0.65f, 0.02f, 2, PieceBuilder.Faces.None, true);
			b.Pop();
			b.Push(V(0.03f, 0.23f), V(0f, -5f, 0f));
			b.Box(-0.16f, -0.07f, -0.45f, 0.16f, 0.07f, 0.45f, 0.02f, 2, PieceBuilder.Faces.None, true);
			b.Pop();
			b.SolidBetween(-0.15f, 0f, -0.6f, 0.15f, 0.3f, 0.6f);
		}

		// ── Heads for stems: they grow straight up out of the pivot and look towards +x ──

		/// <summary>A carved limb in the ship's own plane: how far it reaches fore and aft of its path, and to each side.</summary>
		private static void Neck(PieceBuilder b, List<Vector3> path, float[] deep, float[] wide)
		{
			var rings = new List<Vector3[]>();
			int count = path.Count;
			for (int k = 0; k < count; k++)
			{
				Vector3 along = StructureMath.Unit(path[Math.Min(k + 1, count - 1)] - path[Math.Max(k - 1, 0)]);
				var fore = new Vector3(along.y, -along.x, 0f);
				float at = k / (count - 1f) * (deep.Length - 1);
				int i = Math.Min(deep.Length - 2, (int)at);
				float d = deep[i] + (deep[i + 1] - deep[i]) * (at - i), w = wide[i] + (wide[i + 1] - wide[i]) * (at - i);
				Vector3 side = V(0f, 0f, w), p = path[k];
				rings.Add(new[] { p + fore * d - side * 0.45f, p + fore * (d * 0.35f) - side, p - fore * (d * 0.7f) - side * 0.8f, p - fore * d, p - fore * (d * 0.7f) + side * 0.8f, p + fore * (d * 0.35f) + side, p + fore * d + side * 0.45f });
			}
			Shipwright.Timber(b, rings, 48f);
		}

		private static void DragonHead(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			List<Vector3> neck = PieceBuilder.Smooth(new[] { V(0f, -0.25f), V(0.02f, 0.25f), V(-0.06f, 0.75f), V(0.02f, 1.15f), V(0.26f, 1.36f) }, b.Fine ? 4 : 2);
			Neck(b, neck, new[] { 0.12f, 0.15f, 0.15f, 0.14f, 0.17f }, new[] { 0.06f, 0.08f, 0.09f, 0.10f, 0.12f });
			// Skull and snout, the upper jaw curling up, the lower one open.
			Neck(b, PieceBuilder.Smooth(new[] { V(0.14f, 1.40f), V(0.38f, 1.44f), V(0.64f, 1.40f), V(0.84f, 1.47f), V(0.90f, 1.58f) }, b.Fine ? 3 : 1), new[] { 0.17f, 0.15f, 0.085f, 0.075f, 0.03f }, new[] { 0.12f, 0.13f, 0.085f, 0.075f, 0.03f });
			Neck(b, PieceBuilder.Smooth(new[] { V(0.22f, 1.26f), V(0.44f, 1.19f), V(0.62f, 1.13f), V(0.74f, 1.15f) }, b.Fine ? 3 : 1), new[] { 0.09f, 0.055f, 0.04f, 0.02f }, new[] { 0.09f, 0.07f, 0.05f, 0.02f });
			for (int side = -1; side <= 1; side += 2)
			{
				b.Use(Surface.Timber);
				b.Tube(PieceBuilder.Smooth(new[] { V(0.18f, 1.52f, side * 0.09f), V(0.02f, 1.68f, side * 0.14f), V(-0.20f, 1.72f, side * 0.13f), V(-0.28f, 1.64f, side * 0.11f) }, 3), 1f, 6, Taper(9, 0.05f, 0.012f));
				if (!b.Middling) continue;
				b.Use(Swatch.Gold);
				b.Ball(V(0.36f, 1.50f, side * 0.115f), V(0.035f, 0.03f, 0.022f), 7);
				b.Use(Swatch.Cream);
				for (int i = 0; i < 4 && b.Fine; i++)
				{
					float x = 0.46f + i * 0.08f, z = side * (0.065f - i * 0.006f);
					b.Round(V(x, 1.35f + 0.01f * i, z), V(x + 0.01f, 1.27f + 0.01f * i, z), 0.014f, 0.002f, 4);
				}
			}
			b.Use(Swatch.Red);
			b.Tube(PieceBuilder.Smooth(new[] { V(0.36f, 1.27f), V(0.60f, 1.24f), V(0.80f, 1.30f), V(0.90f, 1.24f) }, 2), 1f, 5, Taper(6, 0.03f, 0.008f));
			if (!b.Fine) return;
			b.Use(Surface.Paint);
			// A mane of scales down the back of the neck.
			for (int i = 0; i < 9; i++)
			{
				Vector3 p = neck[Math.Min(neck.Count - 1, 2 + i * (neck.Count - 3) / 8)];
				b.Push(p + V(-0.12f, 0.02f), V(0f, 0f, 24f + i * 3f));
				b.Hexa(new[] { V(-0.12f, 0.02f, -0.012f), V(0.03f, -0.07f, -0.02f), V(-0.13f, 0.04f, -0.012f), V(0.03f, 0.07f, -0.02f), V(-0.12f, 0.02f, 0.012f), V(0.03f, -0.07f, 0.02f), V(-0.13f, 0.04f, 0.012f), V(0.03f, 0.07f, 0.02f) }, 0.004f, 0);
				b.Pop();
			}
		}

		private static void SpiralHead(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			var path = new List<Vector3> { V(0f, -0.25f), V(0f, 0.1f), V(0f, 0.4f) };
			int steps = b.Fine ? 26 : b.Middling ? 14 : 8;
			var deep = new List<float> { 0.12f, 0.12f, 0.12f };
			for (int i = 1; i <= steps; i++)
			{
				// Winds in over the ship's bow, one turn and a half.
				double a = Math.PI * (1.0 - 3.1 * i / steps);
				float r = 0.40f * (1f - 0.80f * i / steps);
				path.Add(V(0.40f + (float)Math.Cos(a) * r, 0.55f + (float)Math.Sin(a) * r));
				deep.Add(0.115f * (1f - 0.62f * i / steps));
			}
			Neck(b, path, deep.ToArray(), deep.ConvertAll(d => d * 0.62f).ToArray());
			b.Ball(V(0.40f, 0.55f), V(0.075f, 0.075f, 0.085f), 9);
		}

		private static void SwanHead(PieceBuilder b)
		{
			b.Use(Surface.Paint);
			List<Vector3> neck = PieceBuilder.Smooth(new[] { V(0f, -0.3f), V(0.10f, 0.35f), V(-0.12f, 1.0f), V(-0.20f, 1.55f), V(0.06f, 1.92f), V(0.34f, 1.82f) }, b.Fine ? 4 : 2);
			Neck(b, neck, new[] { 0.17f, 0.17f, 0.13f, 0.11f, 0.11f, 0.13f }, new[] { 0.08f, 0.12f, 0.10f, 0.085f, 0.085f, 0.095f });
			Neck(b, new List<Vector3> { V(0.26f, 1.86f), V(0.40f, 1.79f), V(0.52f, 1.72f) }, new[] { 0.10f, 0.12f, 0.06f }, new[] { 0.07f, 0.09f, 0.05f });
			b.Use(Surface.Gilded);
			Neck(b, new List<Vector3> { V(0.46f, 1.75f), V(0.62f, 1.66f), V(0.78f, 1.60f) }, new[] { 0.07f, 0.045f, 0.018f }, new[] { 0.055f, 0.045f, 0.03f });
			b.Lathe(V(-0.04f, 0.62f), new[] { V2(0.17f, 0f), V2(0.19f, 0.03f), V2(0.19f, 0.09f), V2(0.16f, 0.12f) }, 10);
			b.Use(Swatch.Soot);
			for (int side = -1; side <= 1 && b.Fine; side += 2) b.Ball(V(0.40f, 1.83f, side * 0.075f), V(0.022f, 0.022f, 0.014f), 6);
		}

		/// <summary>A great crossbow on a swivel, shooting to +z.</summary>
		private static void Ballista(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Lathe(Vector3.zero, new[] { V2(0.42f, 0f), V2(0.42f, 0.07f), V2(0.16f, 0.14f), V2(0.12f, 0.62f), V2(0.17f, 0.70f), V2(0f, 0.72f) }, 10);
			for (int k = -1; k <= 1; k += 2) b.Beam(V(k * 0.10f, 0.80f, -0.95f), V(k * 0.10f, 0.94f, 1.05f), 0.07f, 0.13f, Up, 0.015f);
			b.Beam(V(0f, 0.80f, -0.8f), V(0f, 0.92f, 0.9f), 0.14f, 0.06f, Up, 0.01f);
			b.Box(-0.30f, 0.76f, 0.62f, 0.30f, 1.10f, 0.78f, 0.02f, 0);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Use(Surface.Timber);
				b.Tube(PieceBuilder.Smooth(new[] { V(k * 0.22f, 0.95f, 0.74f), V(k * 0.62f, 0.95f, 0.72f), V(k * 1.05f, 0.96f, 0.42f) }, 3), 1f, 6, Taper(6, 0.055f, 0.025f));
				b.Use(Surface.Rope);
				b.Round(V(k * 0.22f, 0.70f, 0.70f), V(k * 0.22f, 1.18f, 0.70f), 0.055f, 0.055f, 7);
				b.Round(V(k * 1.03f, 0.96f, 0.42f), V(0f, 0.93f, -0.35f), 0.013f, 0.013f, 4);
			}
			b.Use(Swatch.Iron);
			b.Round(V(0f, 0.965f, 0.9f), V(0f, 0.985f, 1.22f), 0.035f, 0.004f, 5);
			b.Use(Surface.Timber);
			b.Round(V(0f, 0.93f, -0.35f), V(0f, 0.97f, 0.95f), 0.018f, 0.018f, 5);
			b.Round(V(-0.34f, 0.80f, -0.72f), V(0.34f, 0.80f, -0.72f), 0.03f, 0.03f, 6);
			for (int k = -1; k <= 1 && b.Fine; k += 2)
			{
				for (int i = 0; i < 4; i++)
				{
					float s = (float)Math.Sin(Tau * i / 8) * 0.2f, c = (float)Math.Cos(Tau * i / 8) * 0.2f;
					b.Round(V(k * 0.3f, 0.80f - c, -0.72f - s), V(k * 0.3f, 0.80f + c, -0.72f + s), 0.012f, 0.012f, 4);
				}
			}
			b.SolidBetween(-0.35f, 0f, -0.95f, 0.35f, 1.1f, 1.05f);
			b.SolidBetween(-1.08f, 0.2f, 0.38f, 1.08f, 1.15f, 0.8f);
		}

		/// <summary>1.7 by 1.3 m: a coaming with a grating.</summary>
		private static void HatchCover(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Box(-0.85f, 0f, -0.65f, 0.85f, 0.18f, -0.55f, 0.015f, 0);
			b.Box(-0.85f, 0f, 0.55f, 0.85f, 0.18f, 0.65f, 0.015f, 0);
			b.Box(-0.85f, 0f, -0.55f, -0.75f, 0.18f, 0.55f, 0.015f, 2);
			b.Box(0.75f, 0f, -0.55f, 0.85f, 0.18f, 0.55f, 0.015f, 2);
			b.Use(Swatch.Soot);
			b.Quad(V(-0.75f, 0.05f, -0.55f), V(-0.75f, 0.05f, 0.55f), V(0.75f, 0.05f, 0.55f), V(0.75f, 0.05f, -0.55f));
			b.Use(Surface.Timber);
			for (int i = 0; i < 9; i++) if (b.Fine || i % 2 == 0) b.Box(-0.70f + i * 0.165f, 0.10f, -0.55f, -0.63f + i * 0.165f, 0.165f, 0.55f, 0f, 2);
			for (int i = 0; i < 6 && b.Fine; i++) b.Box(-0.75f, 0.11f, -0.49f + i * 0.18f, 0.75f, 0.155f, -0.43f + i * 0.18f, 0f, 0);
			b.SolidBetween(-0.85f, 0f, -0.65f, 0.85f, 0.18f, 0.65f);
		}

		/// <summary>A heap of net with its floats, about 1.6 m across.</summary>
		private static void HeapedNet(PieceBuilder b)
		{
			Vector3 Heap(float u, float v)
			{
				double a = Tau * u;
				float s = (float)Math.Sin(a), c = (float)Math.Cos(a), r = 0.12f + 0.66f * v, bump = PieceBuilder.Noise(V(s * 1.9f + 4f, v * 2.2f, c * 1.9f + 4f), 5);
				return V(s * r * 1.15f, 0.42f * (1f - v * v) * (0.6f + 0.75f * bump) + 0.02f, c * r * 0.85f);
			}
			// The dark inside of the heap, and strands over it.
			int around = b.Fine ? 14 : 8;
			var net = new Vector3[around + 1, 5];
			for (int i = 0; i <= around; i++)
			{
				for (int j = 0; j < 5; j++) net[i, 4 - j] = Heap(i / (float)around, j / 4f) * 0.95f;
			}
			b.Use(Swatch.Earth);
			b.Net(net, 70f, true);
			b.Use(Surface.Rope);
			int strands = b.Fine ? 20 : b.Middling ? 8 : 0;
			for (int k = 0; k < strands; k++)
			{
				var path = new List<Vector3>();
				float twist = k % 2 == 0 ? 0.22f : -0.22f;
				for (int i = 0; i <= 5; i++) path.Add(Heap(k / (float)strands + twist * i / 5f, i / 5f));
				b.Tube(path, 0.012f, 3, null, false);
			}
			for (int i = 0; i < (b.Middling ? 9 : 4); i++)
			{
				Vector3 p = Heap(i * 0.231f, 0.35f + 0.6f * b.Random.Value());
				b.Use(i % 3 == 0 ? Swatch.Red : Swatch.Straw);
				b.Ball(p + V(0f, 0.03f), V(0.075f, 0.055f, 0.075f), 7);
			}
		}
	}
}
