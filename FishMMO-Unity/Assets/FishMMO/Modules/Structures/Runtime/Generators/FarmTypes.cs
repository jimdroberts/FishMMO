using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Barns, coops, sheds, ricks, pens.</summary>
	internal static partial class FarmTypes
	{
		internal static void Add(List<StructureType> list)
		{
			Barns(list);
			Keeping(list);
			Corn(list);
			Yards(list);
			Fields(list);
		}

		// ── Barns and stables ──

		private static void Barns(List<StructureType> list)
		{
			list.Add(new StructureType("farm.barn", "Barn", "A great barn: a threshing bay between two cart doors, hay on one side, stalls on the other, a loft above.", Barn)
				.In("temperate", "meadow", "cold", "coast", "mountain", "steppe", "mediterranean", "elven").InPlaceOf("Barn").Size(20f, 17f, 15f).Budget(90000, 16).Walked()
				.Whole("Width", 5, 8, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Whole("Depth", 3, 4, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Choice("Walls", new[] { "Boards", "Stone", "Of the land" }, -1, "What the walls are built of.")
				.Tick("Loft", true, "Walls two storeys high and a hay loft with a stair."));
			list.Add(new StructureType("farm.dutch-barn", "Dutch barn", "An open barn: a roof on tall posts over hay stacked to the eaves, a cart way through the middle.", DutchBarn)
				.In("temperate", "meadow", "coast", "steppe", "swamp", "jungle").Size(15f, 12f, 12f).Budget(60000).Walked()
				.Whole("Length", 4, 6, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Number("Full", 0f, 1f, 0.75f, "How much hay is in."));
			list.Add(new StructureType("farm.stables", "Stables", "A long stable: stalls with racks and troughs, half doors, a roof before them and a dung yard.", Stables)
				.In("temperate", "meadow", "cold", "coast", "mountain", "steppe", "mediterranean", "desert").InPlaceOf("Stables", "StallPartition").Size(21.5f, 12f, 10f).Budget(80000, 16).Walked()
				.Whole("Stalls", 4, 8, 0, "Horses it has room for. 0 lets the seed choose."));
			list.Add(new StructureType("farm.cow-shed", "Cow shed", "A shed open to the yard, mangers along its back, a milking stool and pails, a trodden yard with a fence.", CowShed)
				.In("temperate", "meadow", "coast", "mountain", "swamp", "steppe").Size(15f, 13f, 8f).Budget(60000).Walked()
				.Whole("Bays", 3, 6, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Tick("Yard", true, "The fenced yard before it."));
			list.Add(new StructureType("farm.oast-house", "Oast house", "A round kiln for drying hops under a tall cone, its white cowl turning with the wind, and the store beside it.", OastHouse)
				.In("temperate", "meadow", "coast").Size(20f, 12f, 16f).Budget(80000, 16).Walked()
				.Whole("Length", 3, 5, 0, "Of the store, in steps of 2 m. 0 lets the seed choose."));
		}

		private static void Barn(StructureBuild b)
		{
			int wide = b.Whole("Width"), deep = b.Whole("Depth"), door = (wide - 2) / 2;
			bool loft = b.Tick("Loft");
			string of = b.Choice("Walls");
			Facing walls = of == "Boards" ? b.Boards() : of == "Stone" ? b.Is("ice") ? Facing.Ice : Facing.Stone : b.Ground;
			float x = wide, z = deep;
			string plain = new string('#', wide), front = Line(wide, '#', (door, "WW"));
			string side = b.Chance(0.5f) ? Line(deep, '#', (deep / 2, "s")) : Line(deep, '#');
			int storeys = loft ? 2 : 1;
			b.Room(V(0f, Plinth, 0f), wide, deep, front, side, !loft && b.Chance(0.6f) ? front : plain, Line(deep, '#', (deep / 2, "D")), walls, true);
			b.Entries(wide, deep, front, side, null, Line(deep, '#', (deep / 2, "D")));
			if (loft)
			{
				b.Storey = 1;
				string high = Line(wide, '#', (0, "s"), (wide - 1, "s"));
				b.Room(V(0f, Plinth + High, 0f), wide, deep, high, Line(deep, '#', (deep / 2, "o")), high, Line(deep, '#', (deep / 2, "L")), walls, false, false);
				// Boards over the left end, a rail along the edge, a stair at the back wall.
				b.Floor(-x, -z, 2, deep, Plinth + High, Facing.Board);
				for (int i = 0; i < deep; i++)
				{
					float at = -z + 1f + i * Cell;
					if (i > 0) b.Add(PieceRole.Rail, -x + 4f, Plinth + High, at, 90f);
					b.Add(FarmPart.Plate, -x + 3.88f, Plinth + High - 0.2f, at, 90f);
				}
				for (int i = 1; i < deep; i++) b.Add(FarmPart.Post, -x + 3.88f, Plinth, -z + i * Cell, 90f, Facing.Any, V(1f, (High - 0.2f) / High, 1f));
				b.Storey = 0;
				b.Add(PieceRole.StairOpen, -x + 8f, Plinth, -z + 1.1f, 90f);
				b.Storey = 1;
				for (int i = 1; i < deep; i++) b.Add(FarmPart.HayMow, -x + 0.2f, Plinth + High, -z + 1f + i * Cell, 90f);
				b.Goal("the hay loft", V(-x + 3f, Plinth + High, z - 1f), 1f);
				b.Storey = 0;
			}
			b.Ties(wide, deep, Plinth + storeys * High);
			b.Storey = storeys;
			b.Roof(V(0f, Plinth + storeys * High, 0f), wide, deep, b.Style.RoofForm == RoofForm.Flat ? RoofForm.Any : RoofForm.Gable, 0f, Facing.Any, true, walls);
			b.Storey = 0;

			// Left of the threshing bay the hay, right of it the beasts.
			float bay = -x + door * Cell;
			if (loft)
			{
				b.Against(PieceRole.HayBale, 3, 1.1f - z, wide, deep, Plinth, 0.3f);
				b.Against(PieceRole.HayBale, 3, z - 1f, wide, deep, Plinth, 0.3f);
				b.Against(PieceRole.HayBale, 0, 1.6f - x, wide, deep, Plinth, 0.3f);
			}
			else
			{
				for (int i = 0; i < door; i++) b.Against(FarmPart.HayMow, 2, x - 1f - i * Cell, wide, deep);
				b.Against(FarmPart.HayMow, 0, -x + 1f, wide, deep);
			}
			int stalls = wide - door - 2;
			for (int i = 0; i < stalls; i++)
			{
				// The stair to the loft takes the back wall, so the beasts stand along the front then.
				float at = bay + 5f + i * Cell;
				b.Against(FarmPart.HayRack, loft ? 0 : 2, loft ? at : -at, wide, deep, Plinth, 0.2f);
				b.Against(FarmPart.StallSide, loft ? 0 : 2, loft ? at - 1f : 1f - at, wide, deep, Plinth, 0.17f);
			}
			if (loft) b.Against(PieceRole.Barrel, 1, 0.3f, wide, deep);
			else
			{
				b.Against(PieceRole.Sacks, 0, x - 0.9f, wide, deep);
				b.Against(PieceRole.Barrel, 1, -z + 2.3f, wide, deep);
			}
			b.Add(PieceRole.WallLantern, bay + 3.7f, Plinth + 2.3f, z - 0.16f, 180f);
			b.Goal("the threshing floor", V(bay + 2f, Plinth, 0f));
			b.Goal("the stalls", V(x - 1f, Plinth, loft ? -0.4f : z - 1.9f), 1f);
			// Something always leans or waits outside.
			if (b.Chance(0.5f)) b.Add(FarmPart.WoodStack, x + 0.35f, 0f, -z * 0.35f, 90f);
			else b.Add(FarmPart.Bales, x + 1.1f, 0f, 0f, 90f);
			b.Add(FarmPart.Trough, bay - 1.2f, 0f, z + 0.9f);
		}

		private static void DutchBarn(StructureBuild b)
		{
			int length = b.Whole("Length"), gap = b.Random.Between(1, length - 2);
			float x = length, full = b.Number("Full");
			b.Shed(length, 4, 3.2f, RoofForm.Gable, 0f, Facing.Any, true, true, (side, i) => side % 2 == 1);
			for (int i = 0; i < length; i++)
			{
				if (i == gap) continue;
				for (int row = 0; row < 2; row++)
				{
					if (b.Random.Value() > full * 1.15f) continue;
					float at = -x + 1f + i * Cell;
					// Two mows back to back make a stack that slopes to both long sides; a second lies on the first.
					b.Add(FarmPart.HayMow, at, 0f, 0f, row * 180f, Facing.Any, V(1f, 1.25f, 1.6f));
					if (b.Random.Value() < full) b.Add(FarmPart.HayMow, at, 1.35f, 0f, row * 180f, Facing.Any, V(1f, 0.95f, 0.9f));
				}
			}
			float way = -x + 1f + gap * Cell;
			b.Goal("the cart way", V(way, 0f, 0f), 0.8f);
			if (b.Chance(0.6f)) b.Add(PieceRole.Ladder, way + 0.45f, 0f, 1.6f, 90f, Facing.Any, V(1f, 0.85f, 1f));
			b.Add(FarmPart.Bales, x - 1.4f, 0f, 5f, b.Random.Between(-20f, 20f));
			b.Add(FarmPart.FallenSheaf, way - 1.2f, 0f, 4.7f, b.Random.Between(0f, 360f));
		}

		private static void Stables(StructureBuild b)
		{
			int stalls = b.Whole("Stalls"), wide = stalls + 1;
			const int deep = 3;
			float x = wide, z = deep;
			// The last bay is for tack and feed.
			string front = Line(wide, 'D', (0, "D"));
			var letters = front.ToCharArray();
			for (int i = 0; i < wide; i++) letters[i] = i == wide - 1 ? 'o' : i % 2 == 0 ? 'D' : 's';
			front = new string(letters);
			b.Shell(wide, deep, front, null, null, null, b.Boards(), RoofForm.Any, 0f, true);
			for (int i = 0; i < stalls; i++)
			{
				float at = -x + 1f + i * Cell;
				b.Against(FarmPart.HayRack, 2, -at, wide, deep);
				b.Against(FarmPart.StallSide, 2, -at - 1f, wide, deep, Plinth, 0.17f);
			}
			b.Against(PieceRole.Sacks, 1, 1.6f, wide, deep);
			b.Against(PieceRole.Chest, 1, 0.1f, wide, deep);
			b.Against(PieceRole.Barrel, 2, -x + 0.8f, wide, deep);
			b.Goal("the stalls", V(-x + 1f, Plinth, 1.8f));
			b.Goal("the tack room", V(x - 1.6f, Plinth, 1.6f), 0.8f);
			if (b.Style.RoofForm != RoofForm.Flat) b.Lean(V(-x, 0f, z), V(x, 0f, z), Plinth);
			b.Add(FarmPart.Trough, x - 1.2f, 0f, z + 1.35f);
			b.Add(FarmPart.HayMow, -x - 1.5f, 0f, 1.6f, 0f, Facing.Any, V(0.75f, 0.55f, 0.8f));
			b.Add(FarmPart.Buckets, x - 3f, 0f, z + 2.6f, 20f);
		}

		private static void CowShed(StructureBuild b)
		{
			int bays = b.Whole("Bays");
			float x = bays;
			using (b.At(0f, 0f, -2.5f))
			{
				b.Shed(bays, 2, 2.6f, RoofForm.Gable, 0f, Facing.Any, true);
				// Boards close the back and the ends against the wind.
				b.Siding(-x, -2f, x, 2f, 2.6f, false, true, true, true);
				for (int i = 0; i < bays; i++)
				{
					float at = -x + 1f + i * Cell;
					b.Add(FarmPart.HayRack, at, 0f, -1.85f);
					if (i > 0) b.Add(FarmPart.StallSide, at - 1f, 0f, -1.85f, 0f, Facing.Any, V(1f, 0.85f, 0.95f));
				}
				b.Goal("the mangers", V(0.3f, 0f, 0.6f), 1f);
			}
			b.Add(PieceRole.Stool, x - 1.4f, 0f, 0.6f, 200f);
			b.Add(FarmPart.Buckets, x - 2.3f, 0f, 0.9f, 30f);
			if (!b.Tick("Yard")) return;
			b.Yard(-x - 0.7f, -1.4f, x + 0.7f, 5f, true, false);
			b.Add(FarmPart.Trough, -x + 0.6f, 0f, 3.6f, 90f);
			if (b.Chance(0.6f)) b.Add(FarmPart.HayMow, x - 0.4f, 0f, 3.8f, 180f, Facing.Any, V(0.8f, 0.5f, 0.75f));
		}

		private static void OastHouse(StructureBuild b)
		{
			int length = b.Whole("Length");
			const float r = 3f;
			const float shift = 3f;
			using (b.At(shift, 0f, 0f))
			{
				// The store: its door in the middle, a way through to the kiln at its left end.
				string front = Line(length, '#', (length / 2, "D"), (0, "o"));
				b.Room(V(0f, Plinth, 0f), length, 3, front, "#o#", null, "#.#", Facing.Any, true);
				b.Entries(length, 3, front);
				b.Ties(length, 3, Plinth + High);
				b.Storey = 1;
				b.Roof(V(0f, Plinth + High, 0f), length, 3, RoofForm.Gable, 0f, Facing.Any, true);
				b.Storey = 0;
				b.Against(PieceRole.Sacks, 2, 1.2f - length * 0.5f, length, 3);
				b.Against(PieceRole.Sacks, 2, length * 0.5f, length, 3);
				b.Against(PieceRole.Table, 0, length - 1.2f, length, 3);
				b.Against(PieceRole.Crate, 1, -1.9f, length, 3);
				b.Goal("the hop store", V(0f, Plinth, 0f));
			}
			float kiln = shift - length - r + 0.55f;
			using (b.At(kiln, 0f, 0f))
			{
				var floor = V(0f, Plinth, 0f);
				b.RoundRing(floor, r, PieceRole.RoundFoot);
				b.RoundFloor(floor, r, Facing.Stone);
				b.RoundRing(floor, r, k => k == 3 ? PieceRole.RoundDoor : k == 0 || k == 7 ? PieceRole.RoundSlit : (Enum)PieceRole.RoundWall);
				b.Storey = 1;
				b.RoundRing(floor + V(0f, High, 0f), r, k => k % 4 == 1 ? PieceRole.RoundSlit : (Enum)PieceRole.RoundWall, Facing.Any, 0.55f);
				b.RoundRing(floor + V(0f, High, 0f), r, PieceRole.RoundBand);
				float eaves = Plinth + High * 1.55f;
				b.ConeRoof(V(0f, eaves, 0f), r * 1.12f, 5.2f, Facing.Any, false);
				b.Turning(FarmPart.Cowl, V(0f, eaves + 4.75f, 0f), 0f, V(0f, 1f, 0f), 2.5f);
				b.Smoke(V(0f, eaves + 6.6f, 0f), 0.6f);
				b.Storey = 0;
				b.Add(PieceRole.FirePit, 0f, Plinth, -1.6f);
				b.Goal("the kiln", V(1.4f, Plinth, 0f), 0.6f);
			}
			b.Add(PieceRole.Barrel, shift + length - 0.6f, 0f, 3.3f);
			b.Add(PieceRole.Crate, shift + length - 1.6f, 0f, 3.4f, 12f);
		}
	}
}
