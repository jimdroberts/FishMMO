using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The fishers' places and things, and what floats before a harbour.</summary>
	internal static partial class HarbourTypes
	{
		private static void AddGear(List<StructureType> list)
		{
			list.Add(new StructureType("harbour.stilt-hut", "Fishing hut on stilts", "A hut at the end of a narrow walk over the water, with a great net that is let down from its platform.", StiltHut)
				.In("coast", "sea", "swamp", "jungle", "temperate").Size(16f, 30f, 11f).Budget(150000, 12).Walked()
				.Number("Walk", 3f, 14f, 0f, "How far the walk leads out, metres. 0 lets the seed choose.").Tick("Net", true, "A lift net on a long arm."));
			list.Add(new StructureType("harbour.net-racks", "Net racks", "Nets hung out to dry on posts, floats and heaps of net between them.", NetRacks)
				.Size(20f, 14f, 4f).Budget(110000, 8)
				.Whole("Racks", 1, 6, 0, "How many stretches of 4 m. 0 lets the seed choose.").Tick("Gear", true, "Heaped nets, baskets and floats."));
			list.Add(new StructureType("harbour.fish-racks", "Drying racks", "Split fish on poles in the wind, row behind row.", FishRacks)
				.In("cold", "coast", "sea", "ice", "steppe", "temperate").Size(22f, 14f, 4f).Budget(200000, 8)
				.Whole("Racks", 1, 8, 0, "How many racks of 4 m. 0 lets the seed choose."));
			list.Add(new StructureType("harbour.pots", "Lobster pots", "A stack of pots with their lines and floats.", Pots)
				.In("coast", "sea", "temperate", "cold", "swamp").Size(6f, 5f, 3.5f).Budget(60000, 7)
				.Whole("Pots", 1, 20, 0, "How many. 0 lets the seed choose."));
			list.Add(new StructureType("harbour.buoy", "Buoy", "What marks the channel: a mooring barrel, a bell in a cage, or a painted spar with a basket.", Buoy)
				.Size(4f, 4f, 8f).Budget(9000, 5)
				.Choice("Kind", new[] { "Barrel", "Bell", "Spar" }, -1, "A barrel to moor to, a bell rung by the swell, or a painted pole."));
			list.Add(new StructureType("harbour.moorings", "Mooring dolphins", "Bundles of piles in deep water that ships lie to, a rope from one to the next.", Moorings)
				.Size(34f, 6f, 9f).Budget(26000, 6)
				.Whole("Count", 1, 4, 0, "How many stand in the row. 0 lets the seed choose.").Tick("Rope", true, "Ropes from one to the next."));
		}

		private static void StiltHut(StructureBuild b)
		{
			float walk = Number(b, "Walk", 4f, 9f);
			const float depth = 3f, deck = 0.32f;
			float near = -walk, middle = -walk - 4f, far = -walk - 8f;
			b.Lower(-6.5f, far - 8f, 6.5f, 0f, depth);
			b.Water(-1.0f);
			b.Street(V(0f, 0f, 2.6f));
			// A first plank up from the land, then the walk itself.
			using (b.At(0f, 0.16f, 0.9f)) b.Add(HarbourPart.PierSpan, 0f, 0f, 0f, 0f, scale: V(0.5f, 1f, 0.22f));
			using (b.At(0f, deck, 0.5f)) PierRun(b, walk + 0.5f, 1.5f, depth + 0.2f, false);
			// The platform: three lanes of 8 m.
			for (int i = -1; i <= 1; i++) using (b.At(i * 2.6f, deck, near)) PierRun(b, 8f, 2.6f, depth + 0.2f, true);
			b.Goal("the platform", V(3.1f, deck, middle), 0.6f);
			using (b.At(-0.7f, deck + 0.02f, middle + 0.5f))
			{
				b.Room(V(0f, 0f), 2, 2, b.Chance(0.5f) ? "Do" : "oD", "#o", "o#", "##", b.Upper, false, false, false, true);
				b.Floor(-2f, -2f, 2, 2, 0.17f, Facing.Board);
				b.Goal("the hut", V(0f, 0.17f, 0.2f), 0.8f);
				b.Roof(V(0f, StructureBuild.High), 2, 2, RoofForm.Any, b.Pitch, Facing.Any, b.Chance(0.5f));
				b.Add(PieceRole.Bed, -1.3f, 0.17f, -1.8f);
				b.Add(PieceRole.Table, 1.1f, 0.17f, -1.8f, 0f, scale: V(0.8f, 1f, 0.8f));
				b.Add(PieceRole.Stool, 0.5f, 0.17f, -0.9f);
				b.Add(HarbourPart.Floats, -2.2f, 2.1f, 0.4f, -90f);
				b.Add(PieceRole.WallLantern, 0f, 2.1f, 2.16f);
			}
			if (b.Tick("Net")) b.Add(HarbourPart.LiftNet, 1.6f, deck, far + 0.35f, 180f);
			b.Add(HarbourPart.PierLadder, -3.9f, deck, middle - 2.6f, -90f);
			Goods(b, 3.35f, deck, near - 1.1f, -90f, false);
			b.Add(HarbourPart.FishBasket, 3.3f, deck, far + 1.1f, 20f);
			if (b.Chance(0.7f)) b.Add(ShipsPart.RopeCoil, -3.2f, deck, near - 0.75f, 90f);
			for (int side = -1; side <= 1; side += 2) b.Add(HarbourPart.MooringPile, side * 4.1f, deck, near - 5.2f, 0f, scale: V(1f, 0.82f, 1f));
			if (b.Chance(0.6f)) b.Add(HarbourPart.Gull, Side(b) * 2.4f, deck + 0.17f, near - 0.1f, b.Random.Between(0f, 360f));
		}

		private static float Side(StructureBuild b) => b.Chance(0.5f) ? 1f : -1f;

		private static void NetRacks(StructureBuild b)
		{
			int racks = Whole(b, "Racks", 2, 5), row = racks > 2 ? (racks + 1) / 2 : racks, rows = (racks + row - 1) / row;
			for (int i = 0; i < racks; i++)
			{
				int k = i % row, j = i / row, here = j == rows - 1 ? racks - row * j : row;
				b.Add(HarbourPart.NetRack, (k - (here - 1) * 0.5f) * 4.6f, 0f, (j - (rows - 1) * 0.5f) * 3.6f, b.Random.Between(-5f, 5f) + (b.Chance(0.5f) ? 180f : 0f));
			}
			if (!b.Tick("Gear")) return;
			float end = row * 2.3f;
			b.Add(ShipsPart.HeapedNet, end - 1.2f, 0f, 1.9f + (rows - 1) * 1.8f, b.Random.Between(0f, 360f));
			b.Add(HarbourPart.FishBasket, -end + 1.1f, 0f, 1.5f + (rows - 1) * 1.8f, 0f);
			if (b.Chance(0.7f)) b.Add(ShipsPart.RopeCoil, -end + 2.1f, 0f, 1.7f + (rows - 1) * 1.8f, 0f);
			if (b.Chance(0.6f)) b.Add(PieceRole.Stool, 0.4f, 0f, 1.7f + (rows - 1) * 1.8f, 160f);
			if (rows > 1 && b.Chance(0.7f)) b.Add(HarbourPart.LobsterPot, 0.3f, 0f, 0.1f, 40f);
		}

		private static void FishRacks(StructureBuild b)
		{
			int racks = Whole(b, "Racks", 2, 6), row = racks > 3 ? (racks + 1) / 2 : racks > 1 ? 2 : 1, rows = (racks + row - 1) / row;
			for (int i = 0; i < racks; i++)
			{
				int k = i % row, j = i / row;
				b.Add(HarbourPart.FishRack, (k - (row - 1) * 0.5f) * 4.7f, 0f, (j - (rows - 1) * 0.5f) * 2.9f, b.Random.Between(-3f, 3f));
			}
			b.Add(HarbourPart.FishBasket, row * 2.35f - 0.6f, 0f, rows * 1.45f + 0.4f, 0f);
			b.Add(PieceRole.Barrel, row * 2.35f - 1.5f, 0f, rows * 1.45f + 0.5f, 0f);
			for (int i = 0; i < 2; i++) if (b.Chance(0.5f)) b.Add(HarbourPart.Gull, -row * 1.2f + i * 1.9f, 0f, rows * 1.45f + 0.5f + i * 0.5f, b.Random.Between(120f, 240f));
		}

		private static void Pots(StructureBuild b)
		{
			int pots = Whole(b, "Pots", 6, 14), left = pots;
			const float wide = 0.86f, high = 0.385f, deep = 0.62f;
			int foot = Math.Min(4, Math.Max(1, (int)Math.Ceiling(Math.Sqrt(pots * 0.55f)))), rows = pots > 9 ? 2 : 1;
			for (int layer = 0; left > 0 && layer < 5; layer++)
			{
				int here = Math.Max(1, foot - layer);
				for (int r = 0; r < rows && left > 0; r++)
				{
					for (int i = 0; i < here && left > 0; i++, left--)
					{
						b.Add(HarbourPart.LobsterPot, (i - (here - 1) * 0.5f) * wide + b.Random.Between(-0.04f, 0.04f), layer * high, (r - (rows - 1) * 0.5f) * deep, b.Random.Between(-7f, 7f));
					}
				}
				if (here == 1 && left > 0) break;
			}
			for (int i = 0; i < Math.Min(3, left); i++) b.Add(HarbourPart.LobsterPot, foot * 0.5f * wide + 0.55f, 0f, 0.5f - i * 0.7f, 90f + b.Random.Between(-25f, 25f));
			b.Add(ShipsPart.RopeCoil, -foot * 0.5f * wide - 0.5f, 0f, 0.35f, 0f, scale: V(0.9f, 0.9f, 0.9f));
			if (pots > 3) b.Add(HarbourPart.BuoySpar, -foot * 0.5f * wide - 0.35f, 0.42f, -0.55f, 40f, scale: V(0.5f, 0.42f, 0.5f));
		}

		private static void Buoy(StructureBuild b)
		{
			int kind = b.Whole("Kind");
			if (kind < 0) kind = b.Random.Range(3);
			b.Water(0f);
			b.Afloat();
			b.Swaying(kind == 0 ? HarbourPart.BuoyBarrel : kind == 1 ? HarbourPart.BuoyBell : HarbourPart.BuoySpar, V(0f, 0f), b.Random.Between(0f, 360f), 4f, V(1f, 0f, 0f), 0.22f);
			if (kind == 1 && b.Chance(0.5f)) b.Add(HarbourPart.Gull, 0.68f, 0.36f, 0f, b.Random.Between(0f, 360f));
		}

		private static void Moorings(StructureBuild b)
		{
			int count = Whole(b, "Count", 2, 3);
			const float each = 8.5f, depth = 3f;
			float half = (count - 1) * each * 0.5f;
			b.Lower(-half - 3f, -3f, half + 3f, 3f, depth);
			b.Water(-0.8f);
			for (int i = 0; i < count; i++)
			{
				float x = -half + i * each;
				float tall = b.Random.Between(0.96f, 1.06f);
				b.Add(HarbourPart.Dolphin, x, -depth - 0.2f, 0f, b.Random.Between(0f, 360f), scale: V(1f, tall, 1f));
				// On the head of its middle pile.
				if (b.Chance(0.5f)) b.Add(HarbourPart.Gull, x, 5.04f * tall - depth - 0.2f, 0f, b.Random.Between(0f, 360f));
			}
			if (!b.Tick("Rope")) return;
			for (int i = 0; i + 1 < count; i++)
			{
				// Two halves that hang towards the middle.
				Vector3 a = V(-half + i * each + 0.5f, 1.1f), c = V(-half + (i + 1) * each - 0.5f, 1.1f), low = V(-half + (i + 0.5f) * each, 0.35f);
				Line(b, low, a);
				Line(b, low, c);
			}
		}
	}
}
