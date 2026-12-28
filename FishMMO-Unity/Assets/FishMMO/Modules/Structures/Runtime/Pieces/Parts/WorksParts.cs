using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmShapes;
using static FishMMO.Shared.Structures.PieceBuilder;

namespace FishMMO.Shared.Structures
{
	/// <summary>The parts of the Works family, 840 to 919. Numbers are stored in designs: append, never renumber.</summary>
	public enum WorksPart
	{
		// ── In every workshop ──
		/// <summary>Tools on pegs along a wall at z = 0, 1.8 m along x, 1 to 2 m up.</summary>
		ToolWall = 840,
		/// <summary>Upright boards between the posts of a shed, 2 m along x, 2.6 m high, outside towards +z.</summary>
		Siding = 841,
		/// <summary>A round vat of staves 1.2 m out and 1.5 m high, open. Cloth: dye in it.</summary>
		Vat = 842,
		/// <summary>A press with a great wooden screw between two posts.</summary>
		ScrewPress = 843,
		/// <summary>A cask on its side on a cradle, its tap towards +z.</summary>
		CaskRack = 844,
		Workbench = 845,
		GrindStone = 846,

		// ── Mills ──
		/// <summary>Four sails on their cross, 5.6 m out, axle at the pivot, facing +z. Cloth: the canvas is rolled in.</summary>
		Sails = 847,
		/// <summary>The box of a post mill, 2.8 m wide and 3.6 m deep, its floor at the pivot, sails towards +z, door at the back.</summary>
		PostMillBody = 848,
		/// <summary>The post, crossed beams and stone piers a post mill turns on, 3.2 m high.</summary>
		PostMillTrestle = 849,
		/// <summary>What stands on the round ground floor of a mill: a tapering tower 6.4 m high, of stone; eight boarded sides for Board.</summary>
		MillTower = 850,
		/// <summary>The cap that turns the sails into the wind; the shaft comes out at +z, 1 m up and 3 m out.</summary>
		MillCap = 851,
		/// <summary>Mill stones in their case on a frame, the hopper over them, the meal spout towards +z.</summary>
		MillStones = 852,
		/// <summary>A cog wheel 1.1 m out: lying flat for Timber, upright with its axle along x otherwise.</summary>
		Cog = 853,
		/// <summary>A pump's wind wheel of small cloth sails, 2.1 m out, axle at the pivot, facing +z.</summary>
		WindWheel = 854,

		// ── Water ──
		/// <summary>A water wheel 2 m out and 0.9 m wide, axle at the pivot along x.</summary>
		WaterWheel = 855,
		/// <summary>A channel of stone, 2 m along x, 1.3 m wide inside: its rim at the pivot's height, its bed 0.9 m under it.</summary>
		Race = 856,
		/// <summary>A wooden trough with running water, 2 m along x, its underside at the pivot.</summary>
		Flume = 857,
		/// <summary>Legs under a flume, 3 m high.</summary>
		FlumeTrestle = 858,
		/// <summary>A beam and a strut out of a cliff at z = 0 that carry a flume and a walk, 1.9 m out.</summary>
		FlumeBracket = 859,
		/// <summary>A gate in a channel 1.3 m wide: posts, boards, a rack and a winch, the foot 0.9 m under the pivot.</summary>
		Sluice = 860,
		/// <summary>2 m of a weir along x: its crest at the pivot, the water falling 0.8 m towards +z.</summary>
		Weir = 861,
		/// <summary>A hammer on a long beam that a cam lifts, its anvil at +z.</summary>
		TripHammer = 862,

		// ── Fire ──
		/// <summary>A smith's hearth with hood and bellows, its back at z = 0.</summary>
		Forge = 863,
		Anvil = 864,
		/// <summary>A furnace of brick and stone 6 m high with its tapping arch towards +z.</summary>
		BlastFurnace = 865,
		/// <summary>A bed of sand with bars of iron cast in it, some still glowing.</summary>
		PigBed = 866,
		/// <summary>A dome of turf over smouldering wood, 2.5 m out.</summary>
		CharcoalClamp = 867,
		/// <summary>A round kiln of stone against a bank, its draw hole towards +z.</summary>
		LimeKiln = 868,
		/// <summary>A bottle of brick 7.5 m high over a ring of fire mouths.</summary>
		BottleKiln = 869,
		/// <summary>Raw bricks stacked over fire tunnels and daubed with clay.</summary>
		BrickClamp = 870,
		/// <summary>A dome of clay with glowing mouths all round.</summary>
		GlassFurnace = 871,
		/// <summary>A baker's oven, its back at z = 0.</summary>
		Oven = 872,
		/// <summary>A copper on a brick hearth, for beer, dye or soap.</summary>
		Copper = 873,
		/// <summary>A pot still with its swan neck and the worm in a tub.</summary>
		Still = 874,
		/// <summary>A black pot of fat on a hearth of stones.</summary>
		TryPot = 875,
		/// <summary>A pot of burning fat on an iron stand over a ring of stones; for Stone a trough of it on a cairn.</summary>
		FatPyre = 876,

		// ── Trades ──
		/// <summary>Poles with lengths of dyed cloth drying, 3 m along x.</summary>
		ClothRack = 877,
		/// <summary>A pit 1.8 × 1.3 m lined with boards, hides steeping in it.</summary>
		TanPit = 878,
		/// <summary>A half trunk on legs with a hide over it and the scraper.</summary>
		HideBeam = 879,
		Loom = 880,
		SpinningWheel = 881,
		PotterWheel = 882,
		/// <summary>Shelves of pots at a wall at z = 0.</summary>
		PotShelf = 883,
		/// <summary>A table of flasks, retorts and a small still, its back at z = 0.</summary>
		AlchemyBench = 884,
		/// <summary>Staves in a ring over a small fire, hoops, a block: where a cask is made.</summary>
		CooperBlock = 885,
		/// <summary>A boat's ribs on their keel in the stocks, 6 m along z.</summary>
		BoatFrame = 886,
		/// <summary>A sheet of paper or felt hung on lines, and the vat they are lifted from.</summary>
		PaperVat = 887,

		// ── Wood and stone ──
		/// <summary>A saw in an upright frame over a sliding carriage with a log on it.</summary>
		SawFrame = 888,
		/// <summary>A log over a pit with the long saw stuck in it; the pit is 1.7 m deep, 4 m along x.</summary>
		SawPit = 889,
		SawHorse = 890,
		PlankStack = 891,
		/// <summary>A jib crane with a tread wheel, 5 m high, its hook 3.4 m out towards +z.</summary>
		Crane = 892,
		StoneBlocks = 893,
		/// <summary>A mason's bench with a stone half carved.</summary>
		Banker = 894,
		/// <summary>2 m of a cut rock face along x, 3.2 m high, two steps deep.</summary>
		RockFace = 895,
		SpoilHeap = 896,

		// ── Under the ground ──
		/// <summary>Timbers round a way into the hill, 2 m wide inside; the hill over it.</summary>
		MineMouth = 897,
		/// <summary>A tub of ore on wheels.</summary>
		OreTub = 898,
		/// <summary>2 m of wooden rails along z.</summary>
		Rails = 899,
		/// <summary>Iron-shod timbers that a cam shaft lifts and drops on ore, 3 m along x.</summary>
		StampMill = 900,
		/// <summary>A windlass on two crutches over a shaft.</summary>
		Windlass = 901,
		/// <summary>The mouth of a shaft in its ring of thrown-up earth, 1.9 m out.</summary>
		ShaftMouth = 902,
		/// <summary>A vaulted channel under the earth, 4.5 m long towards −z, ledges to both sides of the water.</summary>
		Gallery = 903,
		/// <summary>A pole and drum a horse walks round to wind a rope.</summary>
		HorseGin = 904,

		// ── Stores ──
		/// <summary>A beam out of a gable with a wheel, a rope and a hook: the beam at the pivot, out towards +z.</summary>
		Hoist = 905,
		CrateStack = 906,
		/// <summary>A shallow pan of brine behind low banks, 4 m square, with rakes and small heaps of salt.</summary>
		SaltPan = 907,
		SaltHeap = 908,
		/// <summary>A fire bowl sunk in a round of brick, 0.9 m out.</summary>
		BeaconPit = 909,
		/// <summary>A platform of rammed earth between stones, 2.4 m square, 0.8 m high.</summary>
		Platform = 910,
		CordWood = 911,

		// ── More of them ──
		/// <summary>A lattice of four legs 5.4 m high for a wind wheel, its rod working a pump at the foot, a spout towards +x.</summary>
		PumpTower = 912,
		/// <summary>2 m of three strands along x, 1 m up, resting on a stake with a comb.</summary>
		RopeStrands = 913,
		/// <summary>The wheel and hooks that twist the strands, its back at -x.</summary>
		RopeCrank = 914,
		/// <summary>A mould for a bell in its pit's frame, the bell half freed from the clay.</summary>
		BellMould = 915,
		/// <summary>Raw bricks on edge drying in a low open wall under straw, 2.4 m along x.</summary>
		BrickRow = 916,
		/// <summary>Two bellows as long as a cart in a frame, their nose towards +z.</summary>
		GreatBellows = 917,
		/// <summary>A steep bank of turf, 2 m along x: its top edge at the pivot, falling 1 m while it runs 0.55 m out to +z.</summary>
		Bank = 918,
		/// <summary>The quarter of a cone that turns a bank round a corner, from +z to +x; its top at the pivot.</summary>
		BankCorner = 919,
	}

	internal static partial class WorksParts
	{
		internal static void Add(List<BuiltinPiece> list)
		{
			Workshop(list);
			Mills(list);
			Water(list);
			Fire(list);
			Trades(list);
			WoodAndStone(list);
			Under(list);
			Stores(list);
			More(list);
			WorksRuins.Give(list);
		}

		// ── In every workshop ──

		private static void Workshop(List<BuiltinPiece> list)
		{
			for (int i = 0; i < 3; i++)
			{
				int look = i;
				list.Add(WorksPart.ToolWall, Facing.Any, $"Tool Wall {i + 1}", b =>
				{
					b.Wood(-0.9f, 1.86f, 0f, 0.9f, 1.94f, 0.035f, 0);
					b.Wood(-0.9f, 1.32f, 0f, 0.9f, 1.39f, 0.035f, 0);
					if (!b.Middling) return;
					int tools = b.Fine ? 9 : 5;
					for (int k = 0; k < tools; k++)
					{
						float x = -0.8f + 1.6f * k / (tools - 1f), drop = b.Random.Between(0.24f, 0.4f);
						b.Use(Surface.Furniture);
						b.Round(V(x, 1.88f, 0.03f), V(x, 1.9f, 0.1f), 0.01f, 0.01f, 4);
						int kind = (k * 5 + look * 3) % 6;
						b.Push(V(x, 1.88f, 0.06f), V(0f, 0f, b.Random.Between(-4f, 4f)));
						if (kind == 0)
						{
							// A hammer hangs by its head.
							b.Round(V(0f, -drop, 0f), V(0f, 0.03f, 0f), 0.013f, 0.011f, 5);
							b.Use(Swatch.Iron);
							b.Box(-0.06f, 0f, -0.022f, 0.06f, 0.045f, 0.022f, 0.006f);
						}
						else if (kind == 1)
						{
							// Tongs.
							b.Use(Swatch.Iron);
							for (int s = -1; s <= 1; s += 2) b.Tube(new[] { V(s * 0.01f, 0.02f, 0f), V(s * 0.035f, -0.2f, 0f), V(-s * 0.012f, -0.36f, 0f), V(s * 0.012f, -0.46f, 0f) }, 0.008f, 4);
						}
						else if (kind == 2)
						{
							// A hand saw.
							b.Use(Swatch.Steel);
							b.Extrude(new[] { new Vector2(-0.02f, -0.46f), new Vector2(0.03f, -0.46f), new Vector2(0.07f, -0.08f), new Vector2(-0.04f, -0.08f) }, -0.002f, 0.002f);
							b.Use(Surface.Furniture);
							b.Box(-0.05f, -0.09f, -0.012f, 0.08f, 0.03f, 0.012f, 0.008f);
						}
						else if (kind == 3)
						{
							// Chisels in a strap.
							for (int s = 0; s < 3; s++)
							{
								b.Use(Surface.Furniture);
								b.Round(V(s * 0.04f - 0.04f, -0.12f, 0f), V(s * 0.04f - 0.04f, 0f, 0f), 0.013f, 0.011f, 5);
								b.Use(Swatch.Steel);
								b.Box(s * 0.04f - 0.05f, -0.28f + s * 0.02f, -0.004f, s * 0.04f - 0.03f, -0.12f, 0.004f);
							}
						}
						else if (kind == 4)
						{
							// A coil of rope.
							b.Use(Swatch.Rope);
							for (int s = 0; s < 2; s++) b.Tube(Ellipse(V(0f, -0.15f, 0.01f + s * 0.02f), 0.09f, 0.15f, 10), 0.012f, 4, null, false);
						}
						else
						{
							// An axe.
							b.Round(V(0f, -0.5f, 0f), V(0f, 0.02f, 0f), 0.014f, 0.012f, 5);
							b.Use(Swatch.Steel);
							b.Extrude(new[] { new Vector2(-0.02f, -0.06f), new Vector2(0.05f, -0.05f), new Vector2(0.13f, -0.10f), new Vector2(0.13f, 0.05f), new Vector2(0.05f, 0f), new Vector2(-0.02f, 0.01f) }, -0.012f, 0.012f, 0.004f);
						}
						b.Pop();
					}
				});
			}
			for (int i = 0; i < 2; i++)
			{
				int look = i;
				var siding = list.Add(WorksPart.Siding, Facing.Any, $"Board Siding {i + 1}", b =>
				{
					// Boards nailed to two rails, no two cut to one length.
					int boards = b.Fine ? 9 : b.Middling ? 4 : 1;
					float w = 2f / boards;
					for (int k = 0; k < boards; k++)
					{
						float off = b.Fine ? b.Random.Between(-0.008f, 0.008f) : 0f, foot = b.Fine ? b.Random.Between(-0.02f, 0.07f) : 0.02f;
						b.Wood(-1f + k * w, foot, 0.005f + off, -1f + (k + 1f) * w - (k == boards - 1 || !b.Fine ? 0f : 0.008f), 2.58f, 0.035f + off, 1, Surface.Board, b.Fine ? 0.005f : 0f);
					}
					if (b.Middling) foreach (float y in new[] { 0.45f, 1.9f }) b.Wood(-1f, y, -0.07f, 1f, y + 0.1f, 0.0f, 0, Surface.Timber, 0.01f);
					if (b.Fine && look == 1) b.Wood(-0.95f, 0.95f, 0.03f, 0.4f, 1.12f, 0.055f, 0, Surface.Board, 0.005f);
					b.SolidBetween(-1f, 0f, -0.06f, 1f, 2.58f, 0.05f);
				});
				siding.Joins = siding.Breaks = true;
			}
			for (int i = 0; i < 4; i++)
			{
				int look = i;
				list.Add(WorksPart.Vat, i == 0 ? Facing.Any : Facing.Cloth, i == 0 ? "Vat" : $"Dye Vat {i}", b =>
				{
					Swatch filling = look == 0 ? Swatch.Cream : look == 1 ? Swatch.BookBlue : look == 2 ? Swatch.BookRed : Swatch.FlowerYellow;
					foreach (float z in new[] { -0.6f, 0.6f }) b.Wood(-1f, 0f, z - 0.1f, 1f, 0.16f, z + 0.1f, 0, Surface.Timber, 0.02f);
					b.Tub(V(0f, 0.16f, 0f), 1.16f, 1.04f, 1.3f, filling, 0.82f, 0.06f, Surface.Furniture, 20);
					b.Solid(V(0f, 0.73f, 0f), V(2.2f, 1.46f, 0.95f));
					b.Solid(V(0f, 0.73f, 0f), V(0.95f, 1.46f, 2.2f));
					b.Solid(V(0f, 0.73f, 0f), V(1.6f, 1.46f, 1.6f));
					if (look == 0 || !b.Middling) return;
					// The stirring pole, and a length of cloth over the edge.
					b.Pole(V(0.3f, 0.5f, -0.2f), V(-1.05f, 2.2f, 0.3f), 0.03f, 0.024f, 0.2f, Surface.Furniture, 6);
					b.Use(filling);
					b.Sheet((u, v) =>
					{
						// Over the rim and down outside.
						float t = v * 1.4f, a = (u - 0.5f) * 0.62f + 0.9f, r = 1.06f + 0.02f * (float)Math.Sin(u * 14f);
						float y = t < 0.3f ? 1.2f + t : 1.5f - (t - 0.3f) * 0.85f, o = t < 0.3f ? r - 0.14f + t * 0.4f : r + 0.06f + (t - 0.3f) * 0.12f;
						return V((float)Math.Sin(a) * o, y, (float)Math.Cos(a) * o);
					}, 7, 7);
				});
			}
			list.Add(WorksPart.ScrewPress, Facing.Any, "Screw Press", b =>
			{
				b.Wood(-0.95f, 0f, -0.45f, 0.95f, 0.22f, 0.45f, 0, Surface.Timber, 0.03f);
				b.Wood(-0.7f, 0.22f, -0.42f, 0.7f, 0.42f, 0.42f, 0, Surface.Timber, 0.03f);
				for (int k = -1; k <= 1; k += 2)
				{
					b.Wood(k * 0.75f - 0.11f, 0.2f, -0.14f, k * 0.75f + 0.11f, 2.35f, 0.14f, 1, Surface.Timber, 0.02f);
					b.Use(Surface.Timber);
					b.Beam(V(k * 0.75f, 0.3f, 0.55f), V(k * 0.75f, 1f, 0.1f), 0.12f, 0.12f, V(1f, 0f, 0f), 0.02f);
				}
				b.Wood(-1.02f, 2.0f, -0.18f, 1.02f, 2.32f, 0.18f, 0, Surface.Timber, 0.03f);
				// The screw: a thread wound round a shaft.
				b.Use(Surface.Furniture);
				b.Round(V(0f, 1.15f, 0f), V(0f, 2.75f, 0f), 0.085f, 0.085f, 10);
				if (b.Fine)
				{
					var thread = new List<Vector3>();
					for (int k = 0; k <= 90; k++)
					{
						double a = k * Math.PI / 5.0;
						thread.Add(V((float)Math.Sin(a) * 0.09f, 1.3f + k * 0.016f, (float)Math.Cos(a) * 0.09f));
					}
					b.Tube(thread, 0.018f, 3);
				}
				b.Round(V(-0.75f, 1.35f, 0.14f), V(0.75f, 1.42f, -0.14f), 0.035f, 0.03f, 7);
				b.Wood(-0.5f, 1.02f, -0.36f, 0.5f, 1.17f, 0.36f, 0, Surface.Timber, 0.02f);
				// Cloths of pulp between boards, or a slatted cheese: it all looks the same under the plate.
				for (int k = 0; k < (b.Middling ? 4 : 1); k++)
				{
					float each = b.Middling ? 0.15f : 0.6f;
					b.Use(Swatch.Sack);
					b.Box(-0.42f, 0.42f + k * each, -0.32f, 0.42f, 0.42f + (k + 0.72f) * each, 0.32f, 0.03f);
					if (b.Middling) b.Wood(-0.46f, 0.42f + (k + 0.72f) * each, -0.35f, 0.46f, 0.42f + (k + 1f) * each, 0.35f, 0);
				}
				b.Bucket(V(0f, 0f, 0.62f), Swatch.Bread, 0.5f, 1f, 40f);
				b.SolidBetween(-0.95f, 0f, -0.45f, 0.95f, 2.3f, 0.45f);
			});
			list.Add(WorksPart.CaskRack, Facing.Any, "Cask On Cradle", b =>
			{
				foreach (float z in new[] { -0.45f, 0.35f })
				{
					b.Wood(-0.6f, 0f, z - 0.06f, 0.6f, 0.14f, z + 0.06f, 0, Surface.Timber, 0.02f);
					b.Use(Surface.Timber);
					for (int k = -1; k <= 1; k += 2) b.Hexa(new[] { V(k > 0 ? 0.3f : -0.6f, 0.14f, z - 0.05f), V(k > 0 ? 0.6f : -0.3f, 0.14f, z - 0.05f), V(k > 0 ? 0.52f : -0.6f, 0.36f, z - 0.05f), V(k > 0 ? 0.6f : -0.52f, 0.36f, z - 0.05f), V(k > 0 ? 0.3f : -0.6f, 0.14f, z + 0.05f), V(k > 0 ? 0.6f : -0.3f, 0.14f, z + 0.05f), V(k > 0 ? 0.52f : -0.6f, 0.36f, z + 0.05f), V(k > 0 ? 0.6f : -0.52f, 0.36f, z + 0.05f) }, 0.015f);
				}
				b.Push(V(0f, 0.68f, -0.68f), V(90f, 0f, 0f));
				b.Cask(Vector3.zero, 0.55f, 1.3f, Surface.Furniture, false, Swatch.Water, 16);
				b.Pop();
				b.Use(Surface.Furniture);
				b.Round(V(0f, 0.34f, 0.6f), V(0f, 0.33f, 0.76f), 0.026f, 0.02f, 7);
				b.Round(V(0f, 0.41f, 0.71f), V(0f, 0.27f, 0.71f), 0.013f, 0.013f, 5);
				if (b.Fine) b.Round(V(0f, 1.22f, 0f), V(0f, 1.27f, 0f), 0.04f, 0.035f, 7);
				b.SolidBetween(-0.55f, 0f, -0.66f, 0.55f, 1.2f, 0.64f);
			});
			list.Add(WorksPart.Workbench, Facing.Any, "Workbench", b =>
			{
				b.Wood(-1.1f, 0.78f, 0.02f, 1.1f, 0.9f, 0.72f, 0, Surface.Furniture, 0.02f);
				for (int x = -1; x <= 1; x += 2)
				{
					foreach (float z in new[] { 0.1f, 0.62f }) b.Wood(x * 0.95f - 0.055f, 0f, z - 0.055f, x * 0.95f + 0.055f, 0.78f, z + 0.055f, 1);
					b.Wood(x * 0.95f - 0.03f, 0.22f, 0.1f, x * 0.95f + 0.03f, 0.32f, 0.62f, 2);
				}
				b.Wood(-0.95f, 0.24f, 0.06f, 0.95f, 0.28f, 0.6f, 0);
				b.SolidBetween(-1.1f, 0f, 0.02f, 1.1f, 0.9f, 0.72f);
				if (!b.Middling) return;
				// The leg vice, a plane among its shavings, a mallet, a board being worked.
				b.Wood(-0.9f, 0.3f, 0.72f, -0.72f, 0.94f, 0.79f, 1);
				b.Round(V(-0.81f, 0.66f, 0.72f), V(-0.81f, 0.66f, 0.95f), 0.025f, 0.025f, 7);
				b.Round(V(-0.95f, 0.66f, 0.92f), V(-0.67f, 0.66f, 0.92f), 0.011f, 0.011f, 5);
				b.Wood(-0.3f, 0.9f, 0.2f, 0.95f, 0.93f, 0.44f, 0, Surface.Board);
				b.Wood(0.1f, 0.93f, 0.27f, 0.36f, 1.0f, 0.35f, 0);
				b.Round(V(0.15f, 0.98f, 0.31f), V(0.12f, 1.08f, 0.31f), 0.016f, 0.02f, 6);
				b.Round(V(-0.55f, 0.95f, 0.5f), V(-0.34f, 0.93f, 0.58f), 0.013f, 0.013f, 5);
				b.Box(-0.64f, 0.9f, 0.42f, -0.53f, 1.0f, 0.54f, 0.012f);
				if (!b.Fine) return;
				b.Use(Swatch.Bread);
				for (int k = 0; k < 9; k++)
				{
					Vector3 at = V(b.Random.Between(-0.2f, 0.9f), k < 4 ? 0.95f : 0.02f, k < 4 ? b.Random.Between(0.18f, 0.6f) : b.Random.Between(0.75f, 1.1f));
					b.Tube(Ellipse(at + V(0f, 0.02f, 0f), 0.022f, 0.022f, 6), 0.007f, 3, null, false);
				}
			});
			list.Add(WorksPart.GrindStone, Facing.Any, "Grindstone", b =>
			{
				for (int k = -1; k <= 1; k += 2)
				{
					b.Use(Surface.Timber);
					b.Beam(V(k * 0.14f, 0.72f, -0.5f), V(k * 0.14f, 0.72f, 0.5f), 0.06f, 0.09f, Up, 0.012f);
					for (int z = -1; z <= 1; z += 2) b.Beam(V(k * 0.24f, 0f, z * 0.52f), V(k * 0.14f, 0.72f, z * 0.4f), 0.06f, 0.07f, V(1f, 0f, 0f), 0.012f);
				}
				b.Push(V(0f, 0.8f, 0f), V(0f, 0f, 90f));
				b.Use(Surface.StoneTrim);
				b.Lathe(Vector3.zero, new[] { new Vector2(0f, -0.06f), new Vector2(0.32f, -0.06f), new Vector2(0.34f, -0.045f), new Vector2(0.34f, 0.045f), new Vector2(0.32f, 0.06f), new Vector2(0f, 0.06f) }, 18);
				b.Pop();
				b.Use(Swatch.Iron);
				b.Round(V(-0.26f, 0.8f, 0f), V(0.3f, 0.8f, 0f), 0.018f, 0.018f, 6);
				if (b.Middling) b.Tube(new[] { V(0.3f, 0.8f, 0f), V(0.31f, 0.62f, 0.05f), V(0.42f, 0.61f, 0.05f) }, 0.013f, 5);
				b.Wood(-0.12f, 0.38f, -0.36f, 0.12f, 0.5f, 0.36f, 2);
				b.SolidBetween(-0.24f, 0f, -0.5f, 0.3f, 1.1f, 0.5f);
			});
		}

		/// <summary>A ring of points in the plane x, y; the last is the first again.</summary>
		internal static List<Vector3> Ellipse(Vector3 centre, float x, float y, int steps)
		{
			var points = new List<Vector3>();
			for (int i = 0; i <= steps; i++)
			{
				double a = Math.PI * 2.0 * i / steps;
				points.Add(centre + V((float)Math.Sin(a) * x, (float)Math.Cos(a) * y, 0f));
			}
			return points;
		}
	}
}
