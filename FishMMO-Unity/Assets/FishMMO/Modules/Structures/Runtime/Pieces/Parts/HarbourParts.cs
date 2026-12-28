using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Harbour family, 440 to 479. Numbers are stored in designs: append, never renumber.</summary>
	public enum HarbourPart
	{
		/// <summary>4 m of deck along z, 3 m wide, its top at the pivot.</summary>
		PierSpan = 440,
		/// <summary>Two piles, a cap across x and crossed braces: 4 m down from the pivot.</summary>
		PierBent = 441,
		/// <summary>A pile that stands 1 m above the pivot and reaches 4 m below it.</summary>
		MooringPile = 442,
		/// <summary>3 m down from the edge at the pivot, on the side the +z of the part looks to.</summary>
		PierLadder = 443,
		/// <summary>4 m along x, 3 m high, its top at the pivot, the water on +z.</summary>
		QuayWall = 444,
		/// <summary>A block of masonry 2 × 2 m and 3 m high, its top at the pivot.</summary>
		QuayBlock = 445,
		IronBollard = 446,
		/// <summary>4 m of a stone mole along z, 3.4 m wide on top, 3 m high, its top at the pivot.</summary>
		MoleSpan = 447,
		/// <summary>The round end of a mole, 3 m in radius.</summary>
		MoleHead = 448,
		/// <summary>4 m of piled boulders along x that slope down towards +z, 3 m from the pivot down.</summary>
		ArmourRocks = 449,
		HarbourLight = 450,
		/// <summary>A paved ramp with timber ways: from the pivot 6 m towards −z and 1.5 m down.</summary>
		SlipWays = 451,
		SlipCradle = 452,
		Windlass = 453,
		CraneBase = 454,
		/// <summary>A post, its jib towards +z and the rope with its hook.</summary>
		CraneJib = 455,
		/// <summary>The turning house of a great crane on its post, two treadwheels at its sides, the jib towards +z.</summary>
		TreadCrane = 456,
		TreadWheel = 457,
		FishRack = 458,
		NetRack = 459,
		LobsterPot = 460,
		Floats = 461,
		BuoyBarrel = 462,
		BuoyBell = 463,
		BuoySpar = 464,
		/// <summary>One leaf 3.4 m along x from its hinge at the pivot, 4 m down from the walk on its top, with its beam behind.</summary>
		LockGate = 465,
		/// <summary>A square net on a cross of poles under a long arm towards +z.</summary>
		LiftNet = 466,
		Dolphin = 467,
		/// <summary>A beam out of a gable towards +z with a pulley, a rope and a load 4 m down.</summary>
		HoistBeam = 468,
		/// <summary>4 m of scaffold along x: two storeys of 2 m, 1.1 m deep.</summary>
		Scaffold = 469,
		/// <summary>4 m of a dock's side along x: three great steps of 1.2 m down towards +z.</summary>
		DockSide = 470,
		/// <summary>The gate that keeps the sea out of a dock, 8 m along x, 3.6 m high.</summary>
		DockGate = 471,
		Gull = 472,
		FishBasket = 473,
		/// <summary>One of the arms a stilt hut's roof and floor rest on: a pile 3.4 m down from the pivot, raking out.</summary>
		HutPile = 474,
		/// <summary>4 m of rock along x cut into a landing: natural face towards +z, 3 m high, its flat top at the pivot.</summary>
		SeaRock = 475,
		/// <summary>A ship of 15 m on the stocks, the keel at the pivot's height: frames up, planks on as far as they have come.</summary>
		StocksHull = 476,
		StocksHullPlanked = 477,
		/// <summary>The open end of a boat shed, 8 m along x and 3.2 m high, its water gates folded back; outside towards +z.</summary>
		ShedFront = 478,
		/// <summary>A timber post with a lantern on an arm towards +z.</summary>
		PierLamp = 479,
	}

	internal static partial class HarbourParts
	{
		private const double Tau = Math.PI * 2.0;
		private static readonly Vector3 Up = new Vector3(0f, 1f, 0f), Right = new Vector3(1f, 0f, 0f), Ahead = new Vector3(0f, 0f, 1f);

		internal static void Add(List<BuiltinPiece> list)
		{
			AddTimber(list);
			AddStone(list);
			AddGear(list);
			AddCranes(list);
		}

		private static Vector3 V(float x, float y, float z = 0f) => new Vector3(x, y, z);
		private static Vector2 V2(float x, float y) => new Vector2(x, y);
		private static float Mix(float a, float b, float t) => a + (b - a) * t;
		private static float Sin(double turn) => (float)Math.Sin(turn * Tau);
		private static float Cos(double turn) => (float)Math.Cos(turn * Tau);

		/// <summary>A driven pile: dark and slimy where the tide reaches, a worn head on top.</summary>
		private static void Pile(PieceBuilder b, Vector3 top, Vector3 foot, float radius, float tide)
		{
			int sides = b.Sides(10);
			Vector3 d = foot - top;
			float t = Math.Max(0.05f, Math.Min(0.95f, tide / Math.Max(0.1f, top.y - foot.y)));
			Vector3 mark = top + d * t;
			b.Use(Surface.Timber);
			b.Round(top, mark, radius * 0.94f, radius, sides, true, false);
			b.Use(Surface.Tarred);
			b.Round(mark, foot, radius * 1.015f, radius * 1.03f, sides, true, false);
		}

		/// <summary>Turns of rope round a post.</summary>
		private static void Lashing(PieceBuilder b, Vector3 at, float radius, int turns = 3, float thick = 0.022f)
		{
			if (!b.Middling) return;
			b.Use(Surface.Rope);
			if (!b.Fine)
			{
				b.Round(at - V(0f, thick * turns), at + V(0f, thick * turns), radius + thick, radius + thick, 8, true, true);
				return;
			}
			var path = new List<Vector3>();
			for (int i = 0; i <= turns * 10; i++) path.Add(at + V(Sin(i / 10.0) * (radius + thick * 0.7f), (i / 10f / turns - 0.5f) * turns * thick * 2f, Cos(i / 10.0) * (radius + thick * 0.7f)));
			b.Tube(path, thick, 5);
		}

		/// <summary>Strands of a net over a surface given by two numbers from 0 to 1, crossing on the slant.</summary>
		private static void Netting(PieceBuilder b, Func<float, float, Vector3> at, int across, int down, float thick = 0.007f)
		{
			if (!b.Middling) return;
			if (!b.Fine) across = across * 2 / 3;
			b.Use(Swatch.Rope);
			float slant = down / (float)across;
			for (int way = 0; way < 2; way++)
			{
				for (int i = -down; i < across; i++)
				{
					var path = new List<Vector3>();
					int steps = b.Fine ? 5 : 3;
					// Where the slanting strand enters and leaves the square.
					float u0 = i / (float)across, v0 = 0f, u1 = u0 + slant, v1 = 1f;
					if (u0 < 0f) { v0 = -u0 / slant; u0 = 0f; }
					if (u1 > 1f) { v1 = 1f - (u1 - 1f) / slant; u1 = 1f; }
					if (v1 - v0 < 0.02f) continue;
					for (int k = 0; k <= steps; k++)
					{
						float u = Mix(u0, u1, k / (float)steps), v = Mix(v0, v1, k / (float)steps);
						path.Add(at(way == 0 ? u : 1f - u, v));
					}
					b.Tube(path, thick, 3, null, false);
				}
			}
		}

		// ── Timber ──

		private static void AddTimber(List<BuiltinPiece> list)
		{
			list.Add(HarbourPart.PierSpan, Facing.Any, "Pier Span 1", b => PierSpan(b, 0));
			list.Add(HarbourPart.PierSpan, Facing.Any, "Pier Span 2", b => PierSpan(b, 1));
			list.Add(HarbourPart.PierBent, Facing.Any, "Pier Bent", PierBent);
			list.Add(HarbourPart.MooringPile, Facing.Any, "Mooring Pile 1", b => MooringPile(b, false));
			list.Add(HarbourPart.MooringPile, Facing.Any, "Mooring Pile 2", b => MooringPile(b, true));
			list.Add(HarbourPart.PierLadder, Facing.Any, "Pier Ladder", PierLadder);
			list.Add(HarbourPart.Dolphin, Facing.Any, "Dolphin", Dolphin);
			list.Add(HarbourPart.LockGate, Facing.Any, "Lock Gate", LockGate);
			list.Add(HarbourPart.DockGate, Facing.Any, "Dock Gate", DockGate);
			list.Add(HarbourPart.Scaffold, Facing.Any, "Dock Scaffold", Scaffold);
			list.Add(HarbourPart.PierLamp, Facing.Any, "Pier Lamp", b => BridgesParts.LampPost(b, false));
			list.Add(HarbourPart.ShedFront, Facing.Any, "Shed Front", ShedFront);
			list.Add(HarbourPart.HutPile, Facing.Any, "Hut Pile", HutPile);
		}

		/// <summary>Planks across the pier on three bearers, a kerb of squared timber along both edges.</summary>
		private static void PierSpan(PieceBuilder b, int kind)
		{
			b.Push(Vector3.zero, V(0f, 90f, 0f));
			BridgesParts.Boards(b, BridgesParts.Flat, -2f, 2f, 1.5f, 0.22f, 0.07f, 0.05f);
			b.Use(Surface.Timber);
			for (int k = -1; k <= 1; k++) b.Box(-2f, -0.32f, k * 1.15f - 0.11f, 2f, -0.07f, k * 1.15f + 0.11f, 0.02f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 1.4f, gap = kind == 0 ? -0.6f : 0.7f;
				// Laid on blocks, so that water runs off below it.
				b.Box(-2f, 0.05f, z - 0.08f, 2f, 0.17f, z + 0.08f, 0.02f, 0);
				if (b.Middling) for (int i = 0; i < 3; i++) b.Box(-1.5f + i * 1.5f - 0.12f, 0f, z - 0.07f, -1.5f + i * 1.5f + 0.12f, 0.055f, z + 0.07f, 0f, 0);
				if (!b.Fine) continue;
				b.Use(Swatch.Iron);
				b.Box(gap - 0.03f, 0.03f, z - 0.088f, gap + 0.03f, 0.178f, z + 0.088f, 0.004f, 1);
				b.Use(Surface.Timber);
			}
			b.Pop();
			b.SolidBetween(-1.5f, -0.3f, -2f, 1.5f, 0f, 2f);
			b.SolidBetween(-1.48f, 0f, -2f, -1.32f, 0.17f, 2f);
			b.SolidBetween(1.32f, 0f, -2f, 1.48f, 0.17f, 2f);
		}

		private static void PierBent(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			b.Box(-1.62f, -0.6f, -0.14f, 1.62f, -0.32f, 0.14f, 0.025f, 0);
			for (int side = -1; side <= 1; side += 2)
			{
				float r = b.Random.Between(0.155f, 0.175f);
				Pile(b, V(side * 1.22f, -0.58f), V(side * 1.36f, -4f, b.Random.Between(-0.06f, 0.06f)), r, 0.95f);
				if (!b.Middling) continue;
				b.Use(Surface.Tarred);
				b.Beam(V(side * 1.42f, -0.85f, side * 0.2f), V(-side * 1.42f, -2.5f, side * 0.2f), 0.07f, 0.2f, Up, 0.015f);
				if (!b.Fine) continue;
				b.Use(Swatch.Iron);
				b.Round(V(side * 1.27f, -0.95f, side * 0.23f), V(side * 1.27f, -0.95f, side * 0.27f), 0.045f, 0.035f, 6);
				b.Round(V(-side * 1.29f, -2.42f, side * 0.23f), V(-side * 1.29f, -2.42f, side * 0.27f), 0.045f, 0.035f, 6);
			}
			for (int side = -1; side <= 1; side += 2) b.SolidBetween(side * 1.28f - 0.2f, -4f, -0.2f, side * 1.28f + 0.2f, -0.4f, 0.2f);
		}

		private static void MooringPile(PieceBuilder b, bool capped)
		{
			float r = 0.17f, high = capped ? 0.92f : 1.02f;
			Pile(b, V(0f, high), V(b.Random.Between(-0.05f, 0.05f), -4f), r, high + 1.1f);
			if (capped)
			{
				b.Use(Swatch.Iron);
				b.Lathe(V(0f, high - 0.1f), new[] { V2(r + 0.02f, 0f), V2(r + 0.02f, 0.1f), V2(r * 0.7f, 0.16f), V2(0f, 0.19f) }, b.Sides(10));
			}
			else
			{
				b.Use(Surface.Timber);
				b.Lathe(V(0f, high - 0.005f), new[] { V2(r * 0.94f, 0f), V2(r * 0.6f, 0.05f), V2(0f, 0.07f) }, b.Sides(10));
			}
			Lashing(b, V(0f, 0.5f), r * 0.96f, 3);
			if (b.Fine)
			{
				// The end of the line hangs down and lies on the deck.
				b.Use(Surface.Rope);
				b.Tube(PieceBuilder.Smooth(new[] { V(r, 0.44f, 0.05f), V(r + 0.06f, 0.2f, 0.08f), V(r + 0.1f, 0.03f, 0.13f), V(r + 0.25f, 0.025f, 0.02f), V(r + 0.12f, 0.025f, -0.18f) }, 3), 0.022f, 5);
			}
			b.SolidBetween(-r, -4f, -r, r, high, r);
		}

		private static void PierLadder(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int side = -1; side <= 1; side += 2) b.Box(side * 0.26f - 0.04f, -3f, 0.03f, side * 0.26f + 0.04f, 0.75f, 0.12f, 0.012f, 1);
			for (int i = 0; i < 11; i++) if (b.Middling || i % 2 == 0) b.Box(-0.24f, -2.85f + i * 0.28f, 0.045f, 0.24f, -2.80f + i * 0.28f, 0.105f, 0.008f, 0);
			if (b.Fine)
			{
				b.Use(Swatch.Iron);
				for (int side = -1; side <= 1; side += 2) b.Box(side * 0.26f - 0.05f, -0.2f, -0.02f, side * 0.26f + 0.05f, -0.12f, 0.13f, 0.005f, 2);
			}
			b.SolidBetween(-0.3f, -3f, 0.02f, 0.3f, 0.7f, 0.13f);
		}

		/// <summary>Piles driven together and bound: ships lie to them away from the quay. Its foot at the pivot, 5 m tall.</summary>
		private static void Dolphin(PieceBuilder b)
		{
			for (int i = 0; i < 5; i++)
			{
				float s = Sin(i / 5.0), c = Cos(i / 5.0);
				Pile(b, V(s * 0.25f, 4.7f + b.Random.Between(-0.15f, 0.1f), c * 0.25f), V(s * 0.85f, 0f, c * 0.85f), 0.17f, 2.0f);
			}
			Pile(b, V(0f, 5.05f), V(0f, 0f), 0.19f, 2.2f);
			b.Use(Swatch.Iron);
			b.Lathe(V(0f, 4.0f), new[] { V2(0.54f, 0f), V2(0.56f, 0.01f), V2(0.56f, 0.09f), V2(0.53f, 0.1f) }, b.Sides(15));
			Lashing(b, V(0f, 4.45f), 0.45f, 4, 0.03f);
			b.SolidBetween(-0.55f, 0f, -0.55f, 0.55f, 4.7f, 0.55f);
		}

		/// <summary>Planks on a frame of heavy timbers, a walk with a rail along its top, and the beam people push it with.</summary>
		private static void LockGate(PieceBuilder b)
		{
			const float wide = 3.4f, low = -4f;
			b.Use(Surface.Tarred);
			int boards = b.Fine ? 14 : 1;
			for (int i = 0; i < boards; i++)
			{
				float a = 0.1f + (wide - 0.2f) * i / boards, c = 0.1f + (wide - 0.2f) * (i + 1) / boards;
				b.Box(a + 0.004f, low + 0.05f, -0.05f + (i % 2) * 0.008f, c - 0.004f, -0.12f, 0.02f, 0f, 1);
			}
			b.Use(Surface.Timber);
			b.Round(V(0f, low), V(0f, 1.0f), 0.17f, 0.17f, b.Sides(10));
			b.Box(wide - 0.16f, low, -0.1f, wide, 0.35f, 0.1f, 0.025f, 1);
			for (int i = 0; i < 5; i++) b.Box(0.1f, low + 0.12f + i * 0.86f, 0.0f, wide - 0.1f, low + 0.32f + i * 0.86f, 0.13f, 0.02f, 0);
			if (b.Middling) b.Beam(V(0.15f, low + 0.3f, 0.08f), V(wide - 0.2f, -0.5f, 0.08f), 0.08f, 0.18f, Up, 0.015f);
			// The walk hangs on the inner side, so that the beam above it stays free.
			b.Use(Surface.Planks);
			b.Box(0.12f, -0.08f, -0.42f, wide, 0f, 0.24f, 0.015f, 0);
			b.Use(Surface.Timber);
			for (int i = 0; i < 3; i++)
			{
				float x = 0.4f + i * 1.3f;
				b.Box(x - 0.05f, -0.3f, -0.42f, x + 0.05f, -0.08f, 0.2f, 0.01f, 2);
				b.Box(x - 0.04f, 0f, 0.17f, x + 0.04f, 0.98f, 0.24f, 0.012f, 1);
			}
			b.Box(0.2f, 0.94f, 0.16f, wide - 0.1f, 1.02f, 0.25f, 0.015f, 0);
			// The balance beam goes back over the land.
			b.Hexa(new[] { V(-4.2f, 0.72f, -0.2f), V(0.7f, 0.74f, -0.13f), V(-4.2f, 1.1f, -0.2f), V(0.7f, 1.0f, -0.13f), V(-4.2f, 0.72f, 0.2f), V(0.7f, 0.74f, 0.13f), V(-4.2f, 1.1f, 0.2f), V(0.7f, 1.0f, 0.13f) }, 0.035f, 0);
			if (b.Middling)
			{
				b.Use(Swatch.Iron);
				b.Box(-0.2f, 0.7f, -0.19f, -0.12f, 1.08f, 0.19f, 0.006f, 1);
				b.Box(0.02f, -0.75f, 0.11f, 1.1f, -0.65f, 0.145f, 0.005f, 0);
				b.Box(0.02f, -3.3f, 0.11f, 1.1f, -3.2f, 0.145f, 0.005f, 0);
				// The rack that opens the sluice below.
				b.Box(2.35f, -0.6f, -0.16f, 2.43f, 1.25f, -0.1f, 0.006f, 1);
				b.Round(V(2.3f, 0.7f, -0.12f), V(2.3f, 0.7f, -0.3f), 0.03f, 0.03f, 6);
				b.Beam(V(2.3f, 0.7f, -0.29f), V(2.3f, 1.05f, -0.29f), 0.03f, 0.03f, Right, 0.004f);
			}
			b.SolidBetween(0f, low, -0.1f, wide, -0.08f, 0.14f);
			b.SolidBetween(0.1f, -0.1f, -0.42f, wide, 0f, 0.24f);
			b.SolidBetween(0.2f, 0f, 0.15f, wide - 0.1f, 1.02f, 0.26f);
			b.SolidBetween(-4.2f, 0.7f, -0.2f, 0.4f, 1.08f, 0.2f);
			b.SolidBetween(-0.17f, low, -0.17f, 0.17f, 1f, 0.17f);
		}

		private static void DockGate(PieceBuilder b)
		{
			b.Use(Surface.Tarred);
			int rows = b.Fine ? 11 : 1;
			for (int i = 0; i < rows; i++) b.Box(-4f, i * 3.6f / rows + 0.004f, -0.12f, 4f, (i + 1) * 3.6f / rows - 0.004f, 0.02f + (i % 2) * 0.01f, 0f, 0);
			b.Use(Surface.Timber);
			for (int i = 0; i < 6; i++)
			{
				float x = -3.8f + i * 1.52f;
				b.Box(x - 0.12f, 0f, 0f, x + 0.12f, 3.75f, 0.28f, 0.025f, 1);
				if (b.Middling) b.Beam(V(x, 2.7f, 0.2f), V(x, 0.05f, 1.6f), 0.2f, 0.2f, Right, 0.025f);
			}
			b.Box(-4.05f, 3.6f, -0.45f, 4.05f, 3.72f, 0.5f, 0.02f, 0);
			b.Box(-4f, 0.02f, 1.4f, 4f, 0.2f, 1.62f, 0.02f, 0);
			b.SolidBetween(-4f, 0f, -0.2f, 4f, 3.72f, 0.3f);
			b.SolidBetween(-4f, 0f, 0.3f, 4f, 1.4f, 1.62f);
			b.SolidBetween(-4.05f, 3.5f, -0.45f, 4.05f, 3.72f, 0.5f);
		}

		private static void Scaffold(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			for (int side = 0; side < 2; side++)
			{
				float z = side * 1.05f;
				for (int i = -1; i <= 1; i += 2)
				{
					float x = i * 1.9f + (side == 0 ? 0.05f : 0f);
					b.Use(Surface.Timber);
					b.Round(V(x, 0f, z), V(x + b.Random.Between(-0.04f, 0.04f), 4.6f + b.Random.Between(-0.2f, 0.3f), z), 0.065f, 0.05f, b.Sides(8));
					for (int k = 1; k <= 2; k++) Lashing(b, V(x, k * 2f - 0.12f, z), 0.06f, 3, 0.014f);
				}
				b.Use(Surface.Timber);
				for (int k = 1; k <= 2; k++) b.Round(V(-2.1f, k * 2f - 0.11f, z), V(2.1f, k * 2f - 0.11f, z), 0.05f, 0.045f, b.Sides(8));
			}
			if (b.Middling) b.Round(V(-1.9f, 0.1f, 1.12f), V(1.9f, 3.9f, 1.12f), 0.045f, 0.04f, b.Sides(8));
			for (int k = 1; k <= 2; k++)
			{
				b.Use(Surface.Planks);
				for (int i = 0; i < 4; i++)
				{
					float z = 0.08f + i * 0.235f, off = b.Random.Between(-0.15f, 0.15f);
					b.Box(-2.05f + off, k * 2f - 0.06f, z, 2.05f + off, k * 2f, z + 0.215f, 0.008f, 0);
				}
				b.SolidBetween(-2f, k * 2f - 0.16f, 0f, 2f, k * 2f, 1.08f);
			}
			for (int side = 0; side < 2; side++) for (int i = -1; i <= 1; i += 2) b.SolidBetween(i * 1.9f - 0.08f, 0f, side * 1.05f - 0.08f, i * 1.9f + 0.08f, 4.5f, side * 1.05f + 0.08f);
		}

		private static void ShedFront(PieceBuilder b)
		{
			b.Use(Surface.Timber);
			foreach (float x in new[] { -4f, -2.15f, 2.15f, 4f }) b.Box(x - 0.13f, -0.3f, -0.13f, x + 0.13f, 2.95f, 0.13f, 0.025f, 1);
			b.Box(-4.15f, 2.92f, -0.15f, 4.15f, 3.2f, 0.15f, 0.025f, 0);
			if (b.Middling)
			{
				for (int side = -1; side <= 1; side += 2)
				{
					b.Beam(V(side * 2.15f, 2.1f), V(side * 1.35f, 2.95f), 0.12f, 0.14f, Ahead, 0.02f);
					b.Beam(V(side * 2.15f, 2.1f), V(side * 2.95f, 2.95f), 0.12f, 0.14f, Ahead, 0.02f);
					b.Beam(V(side * 4f, 2.1f), V(side * 3.2f, 2.95f), 0.12f, 0.14f, Ahead, 0.02f);
				}
			}
			for (int side = -1; side <= 1; side += 2)
			{
				// Boards up to the hip beside the slip, and the gates folded back over them.
				b.Use(Surface.Planks);
				int n = b.Fine ? 7 : 1;
				for (int i = 0; i < n; i++)
				{
					float a = 2.28f + 1.59f * i / n, c = 2.28f + 1.59f * (i + 1) / n;
					b.Box(side > 0 ? a + 0.005f : -c + 0.005f, 0.02f, -0.03f, side > 0 ? c - 0.005f : -a - 0.005f, 2.92f, 0.03f, 0.005f, 1);
				}
				b.Push(V(side * 2.3f, 0f, 0.16f), V(0f, side > 0 ? -7f : 7f, 0f), V(side, 1f, 1f));
				b.Use(Surface.Planks);
				int m = b.Fine ? 8 : 1;
				for (int i = 0; i < m; i++) b.Box(1.85f * i / m + 0.004f, -0.35f - (b.Fine ? b.Random.Between(0f, 0.08f) : 0f), 0f, 1.85f * (i + 1) / m - 0.004f, 2.75f, 0.045f, 0.004f, 1);
				b.Use(Surface.Timber);
				b.Box(0f, 0.15f, 0.045f, 1.85f, 0.33f, 0.09f, 0.01f, 0);
				b.Box(0f, 2.3f, 0.045f, 1.85f, 2.48f, 0.09f, 0.01f, 0);
				if (b.Middling) b.Beam(V(0.08f, 0.4f, 0.067f), V(1.75f, 2.25f, 0.067f), 0.045f, 0.15f, Up, 0.008f);
				b.Pop();
				b.SolidBetween(side > 0 ? 2.15f : -4.13f, -0.3f, -0.13f, side > 0 ? 4.13f : -2.15f, 2.95f, 0.4f);
			}
		}

		private static void HutPile(PieceBuilder b)
		{
			Pile(b, V(0f, 0f), V(b.Random.Between(-0.08f, 0.08f), -3.4f, 0.28f), 0.13f, 1.6f);
			b.SolidBetween(-0.15f, -3.4f, -0.12f, 0.15f, 0f, 0.4f);
		}
	}
}
