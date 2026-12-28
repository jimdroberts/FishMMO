using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Farm family, 780 to 839. Numbers are stored in designs: append, never renumber.</summary>
	public enum FarmPart
	{
		// ── Building ──
		/// <summary>A post 3.2 m high on a pad stone, braced to both sides along x.</summary>
		Post = 780,
		/// <summary>A beam 2 m along x, its top at the pivot.</summary>
		Plate = 781,
		/// <summary>Cobbled earth up to a cart door: 0.4 m high at z = 0, level with the ground 2 m before it, 2.9 m wide.</summary>
		Ramp = 782,
		/// <summary>A drystone wall, 2 m along x, 1.1 m high.</summary>
		DryWall = 783,
		/// <summary>The end or corner of a drystone wall.</summary>
		DryPier = 784,
		/// <summary>A panel of woven withies on stakes, 2 m along x, 1.1 m high.</summary>
		Hurdle = 785,
		/// <summary>A gate of bars standing open towards −z, hinged at x = −0.9, its posts to both sides.</summary>
		BarGate = 786,

		/// <summary>The post at the corner of an open shed, braced towards −x and −z.</summary>
		CornerPost = 787,
		/// <summary>A twelfth of a dome of stones laid ever closer, 3 m out at the foot, 3 m high. Marble: the stone that shuts its top.</summary>
		StoneDome = 788,
		/// <summary>A wheel of pots that lifts water, 1.9 m out, axle at the pivot along x. Stone: the frame it turns in and its channel, foot at the pivot.</summary>
		Noria = 789,
		/// <summary>A step of a terraced field: a wall 1 m high along x, its foot at the pivot, 2 m of earth behind it.</summary>
		Terrace = 798,
		/// <summary>A round floor of flags for threshing, 3.2 m out, with its roller.</summary>
		ThreshingFloor = 799,

		// ── For the beasts ──
		/// <summary>A hay rack on a wall at z = 0, a trough below it, 2 m along x.</summary>
		HayRack = 790,
		/// <summary>The board wall between two stalls, 2.6 m from its foot at z = 0 to its post.</summary>
		StallSide = 791,
		/// <summary>A drinking trough 1.8 m along x: stone, a hollowed log or planks by its facing.</summary>
		Trough = 792,
		/// <summary>A hen coop on legs with its ramp.</summary>
		Coop = 793,
		/// <summary>A row of nest boxes along a wall at z = 0.</summary>
		NestBoxes = 794,
		/// <summary>A pigeon house on a post, 3.6 m high.</summary>
		DovePost = 795,
		/// <summary>A twelfth of a round wall with nest holes and ledges, in the measures of the round tower.</summary>
		RoundNests = 796,
		/// <summary>An open turret for the birds to come in by: 1.1 m out, 1 m high.</summary>
		DoveLantern = 797,

		// ── Hay and corn ──
		RickRound = 800,
		RickLong = 801,
		Bales = 802,
		Stook = 803,
		FallenSheaf = 804,
		/// <summary>Loose hay 2 m along x against a wall at z = 0, 1.3 m high: what fills a loft or a bay.</summary>
		HayMow = 805,
		/// <summary>A mushroom of stone 0.7 m high that no rat gets past.</summary>
		Staddle = 806,
		/// <summary>A beehive of clay for grain, 3.4 m high, 1.35 m out.</summary>
		ClayBin = 807,
		/// <summary>Staves and hoops for grain, 4.6 m high, 1.5 m out; its roof is separate.</summary>
		StaveSilo = 808,
		/// <summary>A slatted crib that leans out to both sides, 3 m along x.</summary>
		CornCrib = 809,
		/// <summary>Poles with sheaves hung over them, 3 m along x.</summary>
		SheafRack = 810,

		// ── Round the yard ──
		/// <summary>The stone ring of a well, 0.85 m out: rough by itself, cut in eight sides for Marble.</summary>
		WellRing = 811,
		/// <summary>Posts, roller, crank and a little roof over a well. Metal: an iron hoop with a pulley.</summary>
		WellFrame = 812,
		/// <summary>A forked post and a weighted beam that dips a bucket; the bucket hangs over the pivot.</summary>
		WellSweep = 813,
		/// <summary>A clay dome on four arches over a well.</summary>
		WellDome = 814,
		/// <summary>An iron hand pump over a stone basin.</summary>
		Pump = 815,
		/// <summary>A water butt on its stand under a spout.</summary>
		Butt = 816,
		/// <summary>Two buckets and the yoke to carry them.</summary>
		Buckets = 817,
		WoodStack = 818,
		LogStack = 819,
		ChopBlock = 820,
		/// <summary>A post of a washing line, its hook 2 m up.</summary>
		LinePost = 821,
		/// <summary>The line between two posts 4 m apart along x, lowest 0.2 under the pivot.</summary>
		Line = 822,
		/// <summary>One thing pegged to a line at the pivot: a sheet, a shirt, stockings. Moves in the wind.</summary>
		Washing = 823,
		Privy = 824,
		Scarecrow = 825,
		/// <summary>Bee skeps: on a bench under a roof, or in the holes of a wall for Stone.</summary>
		Skeps = 826,

		// ── Fields and gardens ──
		/// <summary>A garden bed 2.4 × 1.2 m with a row of something in it.</summary>
		Bed = 827,
		ColdFrame = 828,
		BeanPoles = 829,
		/// <summary>Vines on wires, 2 m along x.</summary>
		VineRow = 830,
		Plough = 831,
		Harrow = 832,
		/// <summary>A tall ladder on three legs, baskets of apples below.</summary>
		OrchardLadder = 833,

		// ── Making and keeping ──
		/// <summary>An earth mound over a stone vault: its door faces +z; 2.4 m wide inside, 5 m deep.</summary>
		Mound = 834,
		/// <summary>Rods across a hut with hams and sausages, 2 m along x, hanging from the pivot.</summary>
		Hams = 835,
		/// <summary>Shelves with cheeses along a wall at z = 0.</summary>
		CheeseShelf = 836,
		/// <summary>A lever press with a stone on its beam.</summary>
		CheesePress = 837,
		/// <summary>A round trough of stone with a wheel that is walked round in it, 2.4 m out.</summary>
		CiderMill = 838,
		/// <summary>The turning cowl of an oast: a leaning cone open on one side.</summary>
		Cowl = 839,
	}

	internal static partial class FarmParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			Building(list);
			Ground(list);
			Beasts(list);
			Corn(list);
			Yard(list);
			Garden(list);
			Keeping(list);
			WorksRuins.Give(list);
		}

		/// <summary>Adds a part once for each kind of cover, so its little roof matches the big ones round it.</summary>
		internal static void Covered(List<BuiltinPiece> list, Enum part, string name, Action<PieceBuilder, Surface> build)
		{
			list.Add(part, Facing.Shingle, name, b => build(b, Surface.Shingle));
			list.Add(part, Facing.Thatch, name + " Thatch", b => build(b, Surface.Thatch));
		}

		// ── Building ──

		private static void Building(List<BuiltinPiece> list)
		{
			list.Add(FarmPart.Post, Facing.Any, "Shed Post", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Worn(-0.22f, -0.2f, -0.22f, 0.22f, 0.14f, 0.22f, 0.03f, 0.03f);
				b.Wood(-0.1f, 0.12f, -0.1f, 0.1f, 3.2f, 0.1f, 1, Surface.Timber, 0.025f);
				b.SolidBetween(-0.13f, 0f, -0.13f, 0.13f, 3.2f, 0.13f);
				if (!b.Middling) return;
				b.Use(Surface.Timber);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Beam(V(k * 0.07f, 2.3f, 0f), V(k * 0.72f, 3.02f, 0f), 0.09f, 0.13f, Up, 0.015f);
					if (b.Fine) b.Round(V(k * 0.12f, 2.36f, -0.08f), V(k * 0.12f, 2.36f, 0.08f), 0.014f, 0.014f, 5);
				}
			}).Ruin = b =>
			{
				b.Use(Surface.StoneTrim);
				b.Worn(-0.22f, -0.2f, -0.22f, 0.22f, 0.14f, 0.22f, 0.03f, 0.03f);
				float snapped = b.Random.Between(0.7f, 2.2f);
				b.Push(V(0f, 0.12f, 0f), V(b.Random.Between(-6f, 6f), 0f, b.Random.Between(-6f, 6f)));
				b.Use(Surface.Timber);
				b.Hexa(new[] { V(-0.1f, 0f, -0.1f), V(0.1f, 0f, -0.1f), V(-0.1f, snapped, -0.1f), V(0.1f, snapped - 0.3f, -0.1f), V(-0.1f, 0f, 0.1f), V(0.1f, 0f, 0.1f), V(-0.1f, snapped + 0.22f, 0.1f), V(0.1f, snapped - 0.12f, 0.1f) }, 0.015f, 1);
				b.Pop();
				b.SolidBetween(-0.13f, 0f, -0.13f, 0.13f, snapped, 0.13f);
			};
			list.Add(FarmPart.Plate, Facing.Any, "Wall Plate", b =>
			{
				b.Use(Surface.Timber);
				b.Box(-1f, -0.2f, -0.1f, 1f, 0f, 0.1f, 0f, 0, Faces.None, true);
			}).Joins = true;
			list.Add(FarmPart.Ramp, Facing.Any, "Cart Ramp", b =>
			{
				// Rough paving between two kerbs that hold the earth.
				b.Use(Surface.Flagstone);
				b.Quad(V(1.45f, 0f, 2.05f), V(1.45f, 0.4f, 0f), V(-1.45f, 0.4f, 0f), V(-1.45f, 0f, 2.05f));
				b.Use(Surface.StoneTrim);
				for (int k = -1; k <= 1; k += 2)
				{
					float x = k * 1.45f;
					b.Hexa(new[] { V(x - 0.13f, -0.3f, -0.02f), V(x + 0.13f, -0.3f, -0.02f), V(x - 0.13f, 0.43f, -0.02f), V(x + 0.13f, 0.43f, -0.02f), V(x - 0.13f, -0.3f, 1.98f), V(x + 0.13f, -0.3f, 1.98f), V(x - 0.13f, 0.07f, 1.98f), V(x + 0.13f, 0.07f, 1.98f) }, 0.025f, 2);
				}
				b.Ramp(1.55f, 2.6f, -0.12f, 0f, 0.4f, 0.3f);
			});
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				var wall = list.Add(FarmPart.DryWall, Facing.Any, $"Dry Wall {i + 1}", b => DryWall(b, 1f, look));
				wall.Joins = wall.Breaks = true;
			}
			list.Add(FarmPart.DryPier, Facing.Any, "Dry Wall Pier", b =>
			{
				for (int i = 0; i < 4; i++)
				{
					float w = 0.36f - i * 0.015f, y = i * 0.29f;
					b.Use(Surface.StoneTrim);
					b.Push(V(0f, 0f, 0f), V(0f, b.Random.Between(-5f, 5f), 0f));
					b.Worn(-w, y - (i == 0 ? 0.3f : 0f), -w, w, y + 0.285f, w, 0.035f, 0.035f);
					b.Pop();
				}
				b.SolidBetween(-0.34f, 0f, -0.34f, 0.34f, 1.15f, 0.34f);
			}).Breaks = true;
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				var hurdle = list.Add(FarmPart.Hurdle, Facing.Any, $"Hurdle {i + 1}", b =>
				{
					// The weave goes in front of one stake and behind the next.
					int steps = b.Fine ? 20 : b.Middling ? 10 : 1;
					Vector3 At(float t, float y, float side) => V(-1f + 2f * t, y, (b.Level > 1 ? 0f : 0.035f * (float)Math.Sin(t * Math.PI * 5.0)) + side);
					b.Use(Surface.Wattle);
					int rows = b.Fine ? 3 : 1;
					for (int r = 0; r < rows; r++)
					{
						float y0 = 0.05f + 0.93f * r / rows, y1 = 0.05f + 0.93f * (r + 1) / rows, flip = r % 2 == 0 ? 1f : -1f;
						var front = new Vector3[2, 2];
						var low = new List<Vector3>();
						var high = new List<Vector3>();
						for (int s = 0; s <= steps; s++)
						{
							Vector3 a = At(s / (float)steps, y0, 0f), c = At(s / (float)steps, y1, 0f);
							a.z = a.z * flip + 0.02f;
							c.z = c.z * flip + 0.02f;
							if (s > 0 && s < steps && r == rows - 1 && b.Fine) c.y += b.Random.Between(-0.02f, 0.03f);
							low.Add(a);
							high.Add(c);
						}
						low.Reverse();
						high.Reverse();
						b.Plank(low, high, 0.04f);
					}
					for (int k = 0; k < (b.Middling ? 5 : 2); k++)
					{
						float x = b.Middling ? -0.8f + 0.4f * k : -0.8f + 1.6f * k;
						b.Pole(V(x, -0.3f, 0f), V(x + b.Random.Between(-0.02f, 0.02f), 1.05f + b.Random.Between(0f, 0.12f) * (1 + look), 0f), 0.028f, 0.02f, 0.3f, Surface.Timber, 6);
					}
					b.SolidBetween(-1f, 0f, -0.06f, 1f, 1.05f, 0.06f);
				});
				hurdle.Joins = hurdle.Breaks = true;
			}
			list.Add(FarmPart.BarGate, Facing.Any, "Bar Gate", b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Pole(V(k * 0.95f, -0.4f, 0f), V(k * 0.95f, 1.35f, 0f), 0.085f, 0.075f, 0.3f);
					b.SolidBetween(k * 0.95f - 0.08f, 0f, -0.08f, k * 0.95f + 0.08f, 1.35f, 0.08f);
				}
				// It stands open, back against the fence.
				b.Push(V(-0.87f, 0f, -0.05f), V(0f, 98f, 0f));
				b.SolidBetween(0f, 0.1f, -0.04f, 1.65f, 1.15f, 0.04f);
				b.Wood(0f, 0.12f, -0.03f, 0.08f, 1.2f, 0.03f, 1);
				b.Wood(1.57f, 0.12f, -0.03f, 1.65f, 1.12f, 0.03f, 1);
				for (int i = 0; i < 5; i++) b.Wood(0.04f, 0.18f + i * 0.2f, -0.018f, 1.6f, 0.26f + i * 0.2f, 0.018f, 0);
				b.Use(Surface.Furniture);
				if (b.Middling) b.Beam(V(0.06f, 0.24f, 0.03f), V(1.58f, 1.02f, 0.03f), 0.03f, 0.07f, Up, 0.008f);
				b.Pop();
			});
		}

		/// <summary>Stones fitted without mortar: a core with a batter, some stones standing proud, a row on edge along the top.</summary>
		private static void DryWall(PieceBuilder b, float half, int look)
		{
			b.Use(Surface.Stone);
			b.Hexa(new[] { V(-half, -0.3f, -0.29f), V(half, -0.3f, -0.29f), V(-half, 0.9f, -0.2f), V(half, 0.9f, -0.2f), V(-half, -0.3f, 0.29f), V(half, -0.3f, 0.29f), V(-half, 0.9f, 0.2f), V(half, 0.9f, 0.2f) }, 0f, -1, Faces.Sides | Faces.Bottom, false);
			b.SolidBetween(-half, 0f, -0.27f, half, 1.1f, 0.27f);
			b.Use(Surface.StoneTrim);
			int caps = b.Fine ? 9 : b.Middling ? 5 : 1;
			float x = -half;
			for (int i = 0; i < caps; i++)
			{
				float end = i == caps - 1 ? half : -half + 2f * half * (i + 1 + (b.Level > 1 ? 0f : b.Random.Between(-0.25f, 0.25f))) / caps;
				float top = b.Fine ? b.Random.Between(1.02f, 1.17f) : 1.1f, lean = b.Fine && i > 0 && i < caps - 1 ? b.Random.Between(0f, 0.05f) : 0f;
				b.Hexa(new[] { V(x + 0.004f, 0.88f, -0.22f), V(end - 0.004f, 0.88f, -0.22f), V(x + 0.012f + lean, top, -0.16f), V(end - 0.012f + lean * 0.5f, top, -0.17f), V(x + 0.004f, 0.88f, 0.22f), V(end - 0.004f, 0.88f, 0.22f), V(x + 0.012f + lean, top, 0.17f), V(end - 0.012f + lean * 0.5f, top, 0.16f) }, 0.03f, 1);
				x = end;
			}
			if (!b.Fine) return;
			b.Use(Surface.Stone);
			for (int i = 0; i < 9 + look * 2; i++)
			{
				float sx = b.Random.Between(0.10f, 0.22f), sy = b.Random.Between(0.06f, 0.10f), at = b.Random.Between(-half + sx, half - sx), y = b.Random.Between(0.05f, 0.78f);
				float z = 0.29f - 0.09f * (y + 0.3f) / 1.2f;
				b.Push(V(at, y, i % 2 == 0 ? z : -z), V(i % 2 == 0 ? -4f : 4f, i % 2 == 0 ? 0f : 180f, b.Random.Between(-4f, 4f)));
				b.Worn(-sx, -sy, -0.08f, sx, sy, 0.035f, 0.02f, 0.025f, -1, Faces.Back);
				b.Pop();
			}
		}

		// ── For the beasts ──

		private static void Beasts(List<BuiltinPiece> list)
		{
			list.Add(FarmPart.HayRack, Facing.Any, "Hay Rack", b =>
			{
				// The rack leans out from the wall; what falls out of it lands in the trough.
				b.Boards(-1f, 0.04f, 1f, 0.56f, 0.42f, 0.46f, 0.26f);
				b.Wood(-1f, 0.42f, 0.52f, 1f, 0.72f, 0.57f, 0);
				b.Wood(-1f, 0.42f, 0.02f, 1f, 0.72f, 0.06f, 0);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(k * 0.97f - 0.03f, 0.42f, 0.04f, k * 0.97f + 0.03f, 0.72f, 0.55f, 2);
					b.Wood(k * 0.78f - 0.05f, 0f, 0.06f, k * 0.78f + 0.05f, 0.42f, 0.16f, 1);
					b.Wood(k * 0.78f - 0.05f, 0f, 0.42f, k * 0.78f + 0.05f, 0.42f, 0.52f, 1);
				}
				b.Pole(V(-1f, 1.12f, 0.06f), V(1f, 1.12f, 0.06f), 0.03f, 0.03f, 0f, Surface.Furniture);
				b.Pole(V(-1f, 1.78f, 0.42f), V(1f, 1.78f, 0.42f), 0.03f, 0.03f, 0f, Surface.Furniture);
				if (b.Middling)
				{
					b.Use(Surface.Furniture);
					for (int i = 0; i < 11; i++) b.Round(V(-0.92f + 0.184f * i, 1.12f, 0.06f), V(-0.92f + 0.184f * i, 1.78f, 0.42f), 0.014f, 0.014f, 5, false, false);
				}
				b.HayHeap(V(0f, 1.62f, 0.18f), V(0.9f, 0.3f, 0.19f), 5, 12);
				b.HayHeap(V(0.1f, 0.6f, 0.28f), V(0.8f, 0.2f, 0.2f), 4, 8);
				b.SolidBetween(-1f, 0f, 0f, 1f, 0.72f, 0.57f);
			});
			list.Add(FarmPart.StallSide, Facing.Any, "Stall Side", b =>
			{
				b.Wood(-0.075f, 0f, 2.46f, 0.075f, 1.5f, 2.61f, 1, Surface.Furniture, 0.02f);
				b.Use(Surface.Furniture);
				b.Ball(V(0f, 1.57f, 2.535f), V(0.09f, 0.1f, 0.09f), 10);
				b.Wood(-0.05f, 0f, 0.02f, 0.05f, 2.05f, 0.12f, 1);
				// The top sweeps down from the wall, so a horse can't reach over at the manger.
				float Top(float z) => 1.42f + 0.58f * (1f - Math.Min(1f, z / 1.7f)) * (1f - Math.Min(1f, z / 1.7f));
				int boards = b.Fine ? 13 : b.Middling ? 6 : 2;
				for (int i = 0; i < boards; i++)
				{
					float z0 = 0.12f + 2.34f * i / boards, z1 = 0.12f + 2.34f * (i + 1) / boards;
					b.Use(Surface.Furniture);
					b.Hexa(new[] { V(-0.022f, 0.06f, z0 + 0.003f), V(0.022f, 0.06f, z0 + 0.003f), V(-0.022f, Top(z0), z0 + 0.003f), V(0.022f, Top(z0), z0 + 0.003f), V(-0.022f, 0.06f, z1 - 0.003f), V(0.022f, 0.06f, z1 - 0.003f), V(-0.022f, Top(z1), z1 - 0.003f), V(0.022f, Top(z1), z1 - 0.003f) }, 0.006f, 1);
				}
				var rail = new List<Vector3>();
				for (int i = 0; i <= (b.Fine ? 8 : 3); i++)
				{
					float z = 0.1f + 2.38f * i / (b.Fine ? 8f : 3f);
					rail.Add(V(0f, Top(z) + 0.02f, z));
				}
				b.Bent(rail, 0.045f, 6);
				b.Wood(-0.04f, 0.5f, 0.1f, 0.04f, 0.62f, 2.48f, 2);
				b.SolidBetween(-0.08f, 0f, 0f, 0.08f, 1.5f, 2.61f);
			}).Breaks = true;

			list.Add(FarmPart.Trough, Facing.Stone, "Trough Stone", b =>
			{
				b.Use(Surface.StoneTrim);
				b.Hexa(new[] { V(-0.84f, 0f, -0.26f), V(0.84f, 0f, -0.26f), V(-0.9f, 0.52f, -0.32f), V(0.9f, 0.52f, -0.32f), V(-0.84f, 0f, 0.26f), V(0.84f, 0f, 0.26f), V(-0.9f, 0.52f, 0.32f), V(0.9f, 0.52f, 0.32f) }, 0.03f, 0, Faces.Top | Faces.Bottom);
				Rim(b, 0.9f, 0.32f, 0.79f, 0.21f, 0.52f, 0.40f);
				b.SolidBetween(-0.88f, 0f, -0.31f, 0.88f, 0.52f, 0.31f);
			});
			list.Add(FarmPart.Trough, Facing.Log, "Trough Log", b =>
			{
				// Half a trunk, hollowed, on two crossed logs.
				var outer = new List<Vector2>();
				int round = b.Middling ? 10 : 4, hollow = b.Middling ? 8 : 2;
				for (int i = 0; i <= round; i++)
				{
					double a = Math.PI * (0.5 + i / (double)round);
					outer.Add(new Vector2((float)Math.Sin(a) * 0.33f, (float)Math.Cos(a) * 0.33f + 0.03f));
				}
				for (int i = 0; i <= hollow; i++)
				{
					double a = Math.PI * (1.5 - i / (double)hollow);
					outer.Add(new Vector2((float)Math.Sin(a) * 0.255f, (float)Math.Cos(a) * 0.24f + 0.03f));
				}
				b.Push(V(0f, 0.52f, 0f), V(0f, 90f, 0f));
				b.Use(Surface.Timber);
				b.Extrude(outer, -0.95f, 0.95f, 0.01f, 2);
				b.Use(Surface.Furniture);
				foreach (float z in new[] { -0.86f, 0.80f })
				{
					var plug = new List<Vector2>();
					for (int i = 0; i <= hollow; i++)
					{
						double a = Math.PI * (0.5 + i / (double)hollow);
						plug.Add(new Vector2((float)Math.Sin(a) * 0.258f, (float)Math.Cos(a) * 0.243f + 0.03f));
					}
					b.Extrude(plug, z, z + 0.06f);
				}
				b.Use(Swatch.Water);
				b.Quad(V(-0.235f, -0.03f, -0.81f), V(-0.235f, -0.03f, 0.81f), V(0.235f, -0.03f, 0.81f), V(0.235f, -0.03f, -0.81f));
				b.Pop();
				foreach (float x in new[] { -0.6f, 0.6f })
				{
					b.LogWithEnds(V(x, 0.1f, -0.4f), V(x, 0.1f, 0.4f), 0.11f, 0.1f);
				}
				b.SolidBetween(-0.95f, 0f, -0.32f, 0.95f, 0.55f, 0.32f);
			});
			list.Add(FarmPart.Trough, Facing.Board, "Trough Planks", b =>
			{
				b.Boards(-0.84f, -0.15f, 0.84f, 0.15f, 0.17f, 0.21f, 0.15f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Furniture);
					b.Beam(V(-0.9f, 0.36f, k * 0.225f), V(0.9f, 0.36f, k * 0.225f), 0.036f, 0.34f, V(0f, 1f, k * 0.45f), 0.01f);
					b.Wood(k * 0.80f - 0.025f, 0.12f, -0.30f, k * 0.80f + 0.025f, 0.52f, 0.30f, 2);
					for (int s = -1; s <= 1; s += 2) b.Beam(V(k * 0.7f, 0f, s * 0.36f), V(k * 0.7f, 0.42f, s * 0.24f), 0.07f, 0.07f, V(1f, 0f, 0f), 0.012f);
					b.Wood(k * 0.7f - 0.035f, 0.10f, -0.32f, k * 0.7f + 0.035f, 0.17f, 0.32f, 2);
				}
				b.Use(Swatch.Water);
				b.Quad(V(-0.78f, 0.42f, -0.24f), V(-0.78f, 0.42f, 0.24f), V(0.78f, 0.42f, 0.24f), V(0.78f, 0.42f, -0.24f));
				b.SolidBetween(-0.9f, 0f, -0.32f, 0.9f, 0.54f, 0.32f);
			});

			Covered(list, FarmPart.Coop, "Hen Coop", (b, cover) =>
			{
				for (int x = -1; x <= 1; x += 2)
				{
					for (int z = -1; z <= 1; z += 2) b.Wood(x * 0.82f - 0.045f, 0f, z * 0.52f - 0.045f, x * 0.82f + 0.045f, 1.62f, z * 0.52f + 0.045f, 1, Surface.Timber);
				}
				b.Boards(-0.86f, -0.56f, 0.86f, 0.56f, 0.55f, 0.6f, 0.2f);
				// Boards laid like clinker, a hole for the hens in front, a hatch for the eggs at the side.
				int rows = b.Fine ? 6 : 1;
				float high = 1.0f / rows;
				for (int i = 0; i < rows; i++)
				{
					float y0 = 0.6f + i * high, y1 = y0 + high + (rows > 1 ? 0.02f : 0f);
					bool door = y0 < 1.05f && b.Fine;
					b.Wood(-0.80f, y0, -0.545f, 0.80f, y1, -0.515f, 0, Surface.Board, 0.006f);
					if (door)
					{
						b.Wood(-0.80f, y0, 0.515f, -0.16f, y1, 0.545f, 0, Surface.Board, 0.006f);
						b.Wood(0.16f, y0, 0.515f, 0.80f, y1, 0.545f, 0, Surface.Board, 0.006f);
					}
					else b.Wood(-0.80f, y0, 0.515f, 0.80f, y1, 0.545f, 0, Surface.Board, 0.006f);
					b.Wood(-0.85f, y0, -0.5f, -0.82f, y1, 0.5f, 2, Surface.Board, 0.006f);
					b.Wood(0.82f, y0, -0.5f, 0.85f, y1, 0.5f, 2, Surface.Board, 0.006f);
				}
				if (b.Fine)
				{
					b.Use(Swatch.Soot);
					b.Box(-0.17f, 0.6f, 0.30f, 0.17f, 1.12f, 0.505f);
					b.Wood(-0.21f, 0.6f, 0.545f, -0.16f, 1.14f, 0.565f, 1);
					b.Wood(0.16f, 0.6f, 0.545f, 0.21f, 1.14f, 0.565f, 1);
					b.Wood(-0.23f, 1.12f, 0.545f, 0.23f, 1.18f, 0.575f, 0);
					b.Wood(0.85f, 0.72f, -0.36f, 0.89f, 1.05f, 0.36f, 2);
					b.Use(Swatch.Straw);
					for (int i = 0; i < 7; i++) b.Round(V(b.Random.Between(-0.13f, 0.13f), 0.61f, 0.45f), V(b.Random.Between(-0.2f, 0.2f), b.Random.Between(0.5f, 0.64f), 0.66f), 0.006f, 0.003f, 3, false, false);
				}
				// The gable ends above the walls, then the roof.
				b.Use(Surface.Board);
				b.Push(Vector3.zero, V(0f, 90f, 0f));
				foreach (float z in new[] { -0.85f, 0.82f }) b.Extrude(new[] { new Vector2(-0.52f, 1.58f), new Vector2(0f, 2.06f), new Vector2(0.52f, 1.58f) }, z, z + 0.03f, 0f, 0);
				b.Pop();
				b.Gabled(-0.98f, 0.98f, 0.74f, 1.44f, 0.66f, cover);
				// Hens walk up a plank with cleats.
				b.Use(Surface.Furniture);
				b.Beam(V(0f, 0.02f, 1.55f), V(0f, 0.6f, 0.56f), 0.26f, 0.025f, Up, 0.006f);
				if (b.Fine)
				{
					for (int i = 1; i < 7; i++) b.Beam(V(-0.13f, 0.045f + 0.58f * i / 7f, 1.55f - 0.99f * i / 7f), V(0.13f, 0.045f + 0.58f * i / 7f, 1.55f - 0.99f * i / 7f), 0.025f, 0.02f, Up, 0.004f);
				}
				b.SolidBetween(-0.86f, 0f, -0.56f, 0.86f, 2f, 0.56f);
			});
			list.Add(FarmPart.NestBoxes, Facing.Any, "Nest Boxes", b =>
			{
				for (int row = 0; row < 2; row++)
				{
					float y = 0.5f + row * 0.46f;
					b.Wood(-0.95f, y, 0.02f, 0.95f, y + 0.03f, 0.42f, 0);
					b.Wood(-0.95f, y, 0.40f, 0.95f, y + 0.12f, 0.43f, 0);
					for (int i = 0; i <= 5; i++) b.Wood(-0.95f + i * 0.375f, y, 0.02f, -0.925f + i * 0.375f, y + 0.44f, 0.40f, 1);
					for (int i = 0; i < 5 && b.Middling; i++)
					{
						b.HayHeap(V(-0.75f + i * 0.375f, y + 0.05f, 0.22f), V(0.16f, 0.08f, 0.16f), 3, 3);
						if (!b.Fine || (i + row) % 2 != 0) continue;
						b.Use(Swatch.Wax);
						for (int e = 0; e < 3; e++) b.Ball(V(-0.79f + i * 0.375f + e * 0.045f, y + 0.14f, 0.22f + (e % 2) * 0.05f), V(0.024f, 0.024f, 0.031f), 6);
					}
				}
				b.Wood(-0.97f, 1.4f, 0f, 0.97f, 1.44f, 0.46f, 0);
				b.Wood(-0.93f, 0f, 0.05f, -0.87f, 0.5f, 0.38f, 1);
				b.Wood(0.87f, 0f, 0.05f, 0.93f, 0.5f, 0.38f, 1);
				b.SolidBetween(-0.97f, 0f, 0f, 0.97f, 1.44f, 0.46f);
			});

			Covered(list, FarmPart.DovePost, "Dove Post", (b, cover) =>
			{
				b.Wood(-0.09f, -0.4f, -0.09f, 0.09f, 2.25f, 0.09f, 1, Surface.Timber, 0.02f);
				b.Use(Surface.Timber);
				for (int i = 0; i < 4 && b.Middling; i++)
				{
					Vector3 d = On(i * 90f, 1f);
					b.Beam(d * 0.08f + V(0f, 1.75f, 0f), d * 0.42f + V(0f, 2.2f, 0f), 0.06f, 0.08f, Up, 0.01f);
				}
				for (int level = 0; level < 2; level++)
				{
					float y = 2.22f + level * 0.5f, r = 0.5f - level * 0.05f;
					b.Use(Surface.Furniture);
					b.Lathe(V(0f, y, 0f), new[] { new Vector2(0f, 0f), new Vector2(r + 0.17f, 0f), new Vector2(r + 0.17f, 0.04f), new Vector2(r, 0.04f) }, 8);
					b.Use(Surface.Paint);
					b.Lathe(V(0f, y, 0f), new[] { new Vector2(r, 0.04f), new Vector2(r - 0.02f, 0.5f) }, 8, 0f, 360f, 20f);
					for (int i = 0; i < 8 && b.Middling; i++)
					{
						b.Push(V(0f, y, 0f), V(0f, 22.5f + i * 45f, 0f));
						float z = (r - 0.01f) * 0.924f;
						b.Use(Swatch.Soot);
						b.Extrude(new[] { new Vector2(-0.075f, 0.05f), new Vector2(-0.075f, 0.24f), new Vector2(-0.045f, 0.3f), new Vector2(0f, 0.325f), new Vector2(0.045f, 0.3f), new Vector2(0.075f, 0.24f), new Vector2(0.075f, 0.05f) }, z, z + 0.012f, 0f, -1, false);
						b.Pop();
					}
				}
				b.Use(cover);
				var cone = new List<Vector2>();
				int courses = b.Fine ? 5 : 1;
				for (int i = 0; i < courses; i++)
				{
					cone.Add(new Vector2(0.72f * (1f - i / (float)courses) + 0.02f, 0.75f * i / courses - 0.03f));
					cone.Add(new Vector2(0.72f * (1f - (i + 1f) / courses) + 0.001f, 0.75f * (i + 1) / courses));
				}
				b.Lathe(V(0f, 3.22f, 0f), new[] { new Vector2(0.02f, 0.02f), new Vector2(0.72f, -0.04f) }, 8);
				b.Lathe(V(0f, 3.22f, 0f), cone.ToArray(), 8, 0f, 360f, 25f);
				b.Use(Swatch.Iron);
				b.Round(V(0f, 3.95f, 0f), V(0f, 4.2f, 0f), 0.02f, 0.008f, 6);
				if (b.Fine)
				{
					Dove(b, V(0.05f, 2.76f, 0.60f), 100f);
					Dove(b, V(-0.52f, 2.26f, 0.32f), 240f);
					Dove(b, V(0.32f, 3.56f, 0.28f), 30f);
				}
				b.SolidBetween(-0.1f, 0f, -0.1f, 0.1f, 2.2f, 0.1f);
			});
			list.Add(FarmPart.RoundNests, Facing.Any, "Round Nests", b =>
			{
				b.RoundWall(3f, 2.5f, -15f, 15f, 0f, 3.2f, Surface.Stone, Surface.Stone);
				for (int row = 0; row < (b.Middling ? 4 : 0); row++)
				{
					float y = 0.7f + row * 0.62f;
					b.Use(Surface.StoneTrim);
					b.RingSlab(3.2f, 2.95f, -13.5f, 13.5f, y - 0.07f, y, 2, 0.015f);
					for (int i = 0; i < 2; i++)
					{
						b.Push(Vector3.zero, V(0f, -7f + 14f * i, 0f));
						b.Use(Swatch.Soot);
						b.Extrude(new[] { new Vector2(-0.10f, y), new Vector2(-0.10f, y + 0.18f), new Vector2(-0.06f, y + 0.25f), new Vector2(0f, y + 0.28f), new Vector2(0.06f, y + 0.25f), new Vector2(0.10f, y + 0.18f), new Vector2(0.10f, y) }, 2.95f, 3.012f, 0f, -1, false);
						b.Pop();
					}
				}
			}).Breaks = true;
			list.Add(FarmPart.DoveLantern, Facing.Any, "Dove Lantern", b =>
			{
				b.Use(Surface.Timber);
				b.Lathe(Vector3.zero, new[] { new Vector2(0.95f, -0.35f), new Vector2(0.95f, 0.08f), new Vector2(0f, 0.08f) }, 8);
				for (int i = 0; i < 8; i++)
				{
					Vector3 at = On(i * 45f, 0.86f);
					b.Use(Surface.Timber);
					b.Beam(at + V(0f, 0.05f, 0f), at + V(0f, 1f, 0f), 0.09f, 0.09f, at, 0.012f);
					if (!b.Middling) continue;
					// Slats that keep the hawk out and let the doves in.
					Vector3 next = On((i + 1) * 45f, 0.84f);
					for (int s = 0; s < 2; s++) b.Beam(at * 0.97f + V(0f, 0.35f + s * 0.34f, 0f), next + V(0f, 0.35f + s * 0.34f, 0f), 0.02f, 0.12f, V(0f, 1f, 0f) + at * 0.5f, 0.005f);
				}
				b.Lathe(V(0f, 0.96f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.98f, 0f), new Vector2(0.98f, 0.08f), new Vector2(0f, 0.08f) }, 8);
			});
		}

		/// <summary>A dove at rest: something for the eye to find.</summary>
		private static void Dove(PieceBuilder b, Vector3 at, float turn)
		{
			b.Push(at, V(0f, turn, 0f));
			b.Use(Swatch.FlowerWhite);
			b.Tube(new[] { V(0f, 0.10f, -0.20f), V(0f, 0.085f, -0.07f), V(0f, 0.09f, 0.03f), V(0f, 0.15f, 0.07f), V(0f, 0.17f, 0.10f) }, 1f, 7, new[] { 0.012f, 0.045f, 0.055f, 0.028f, 0.022f });
			b.Use(Swatch.Clay);
			b.Round(V(0f, 0.168f, 0.115f), V(0f, 0.16f, 0.145f), 0.009f, 0.002f, 4);
			b.Round(V(0f, 0f, 0.01f), V(0f, 0.06f, 0.01f), 0.006f, 0.006f, 4);
			b.Pop();
		}

		/// <summary>The rim of a square basin, its inside, and the water in it.</summary>
		internal static void Rim(PieceBuilder b, float x, float z, float ix, float iz, float top, float water)
		{
			// The rim stands a little proud, like a lip.
			x += 0.014f;
			z += 0.014f;
			Vector3[] o = { V(-x, top, z), V(x, top, z), V(x, top, -z), V(-x, top, -z) }, n = { V(-ix, top, iz), V(ix, top, iz), V(ix, top, -iz), V(-ix, top, -iz) };
			for (int i = 0; i < 4; i++)
			{
				int k = (i + 1) % 4;
				b.Quad(o[k], n[k], n[i], o[i]);
				b.Quad(o[k] + V(0f, -0.05f, 0f), o[k], o[i], o[i] + V(0f, -0.05f, 0f));
				b.Quad(n[k], n[k] + V(0f, water - top - 0.02f, 0f), n[i] + V(0f, water - top - 0.02f, 0f), n[i]);
			}
			b.Use(Swatch.Water);
			b.Quad(V(-ix, water, -iz), V(-ix, water, iz), V(ix, water, iz), V(ix, water, -iz));
		}
	}
}
