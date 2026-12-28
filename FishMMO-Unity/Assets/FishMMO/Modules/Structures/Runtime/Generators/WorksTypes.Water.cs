using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>What running water drives, and what leads it there.</summary>
	internal static partial class WorksTypes
	{
		private static void Water(List<StructureType> list)
		{
			list.Add(new StructureType("works.watermill", "Watermill", "A mill house beside its race, the wheel turning in it or under a flume, cogs and stones inside.", Watermill)
				.In("temperate", "meadow", "mountain", "coast", "mediterranean", "cold", "swamp").InPlaceOf("Watermill", "WaterWheel").Size(16f, 18f, 15f).Budget(90000, 17).Walked()
				.Whole("Width", 3, 4, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Choice("Water", new[] { "Race", "Flume" }, -1, "The wheel stands in the stream, or a flume pours on it from above."));
			list.Add(new StructureType("works.sawmill", "Sawmill", "A water wheel drives a frame saw under a long open roof; logs wait on one side, planks on the other.", Sawmill)
				.In("temperate", "cold", "mountain", "meadow", "coast", "swamp", "jungle").InPlaceOf("Sawmill").Size(20f, 16f, 10f).Budget(80000).Walked()
				.Whole("Length", 4, 6, 0, "Of the roof, in steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("works.water-hammer", "Water hammer", "A small wheel in a channel lifts a heavy hammer and lets it drop on the anvil.", WaterHammer)
				.In("mountain", "temperate", "cold", "volcanic", "coast").InPlaceOf("ChannelHammer").Size(12f, 13f, 9f).Budget(50000).Walked()
				.Tick("Roof", true, "A shed over the hammer."));
			list.Add(new StructureType("works.flume", "Flume on trestles", "Running water in a wooden trough on legs, for as far as it is needed.", Flume)
				.In("temperate", "mountain", "mediterranean", "cold", "jungle", "steppe").InPlaceOf("ChannelFlume").Size(27f, 6f, 5f).Budget(20000)
				.Whole("Length", 3, 12, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Number("Height", 1.2f, 3.4f, 0f, "Of the trough over the ground. 0 lets the seed choose.")
				.Tick("Basin", true, "It pours into a stone trough at the end."));
			list.Add(new StructureType("works.cliff-flume", "Flume on a cliff", "A trough of water carried along a rock face on beams let into the stone, a plank to walk beside it.", CliffFlume)
				.In("mountain", "cold", "mediterranean", "highland", "volcanic", "jungle").InPlaceOf("ChannelBracketFlume").Size(18f, 8f, 8f).Budget(24000)
				.Whole("Length", 2, 8, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("works.sluice", "Sluice", "A gate in a stone channel, wound up by a toothed bar to let the water through.", Sluice)
				.In("temperate", "meadow", "swamp", "coast", "jungle", "mediterranean", "desert").InPlaceOf("ChannelSluice").Size(5f, 17f, 4f).Budget(20000)
				.Whole("Length", 2, 8, 0, "Of the channel, in steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("works.weir", "Weir", "A sill of stones that holds a stream back; the water slides over it and breaks white at the foot.", Weir)
				.In("temperate", "mountain", "meadow", "cold", "jungle", "mediterranean").InPlaceOf("ChannelWeir").Size(23f, 6f, 5f).Budget(24000)
				.Whole("Width", 2, 8, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Tick("Gate", true, "A sluice at one end."));
			list.Add(new StructureType("works.salt-pans", "Salt pans", "Shallow pans of brine drying in the sun, white heaps on boards, a wind pump that fills them.", SaltPans)
				.In("coast", "desert", "mediterranean", "steppe", "swamp").Size(24f, 20f, 9f).Budget(60000)
				.Whole("Rows", 1, 3, 0, "0 lets the seed choose.").Whole("Columns", 2, 4, 0, "0 lets the seed choose.")
				.Tick("Pump", true, "The wind pump."));
		}

		/// <summary>A straight race through the ground along z, its bed 0.9 m deep.</summary>
		private static void RaceAlongZ(StructureBuild b, float x, float z0, float z1, float from = float.NaN, float to = float.NaN)
		{
			b.Lower(x - 0.95f, z0, x + 0.95f, z1, 0.95f);
			b.Water(-0.35f);
			int count = (int)Math.Round((z1 - z0) / Cell);
			for (int i = 0; i < count; i++)
			{
				float z = z0 + (i + 0.5f) * Cell;
				if (z > from && z < to) continue;
				b.Add(WorksPart.Race, x, 0f, z, 90f);
			}
		}

		private static void Watermill(StructureBuild b)
		{
			int wide = b.Whole("Width");
			const int deep = 3;
			float x = wide, z = deep, wheel = x + 1.24f;
			bool flume = b.Choice("Water") == "Flume";
			Facing walls = b.Is("temperate", "meadow", "mountain", "mediterranean", "coast") ? Facing.Stone : b.Ground;
			string front = Line(wide, '#', (0, "D"), (wide - 1, "o")), side = "#s#";
			b.Room(V(0f, Plinth, 0f), wide, deep, front, "###", Line(wide, '#', (1, "o")), side, walls, true);
			b.Entries(wide, deep, front);
			// The upper floor keeps the grain: a hatch and a hoist in front.
			b.Storey = 1;
			b.Room(V(0f, Plinth + High, 0f), wide, deep, Line(wide, '#', (wide - 1, "L"), (0, "o")), "###", Line(wide, '#', (wide - 1, "o")), "#o#", b.Upper, false, true);
			b.Ties(wide, deep, Plinth + 2f * High);
			b.Storey = 2;
			b.Roof(V(0f, Plinth + 2f * High, 0f), wide, deep, RoofForm.Any, 0f, Facing.Any, true);
			b.Storey = 0;
			b.Add(WorksPart.Hoist, x - 1f, Plinth + 2f * High - 0.3f, z + 0.1f);

			// Wheel, axle and cog lie on one line, through the wall.
			const float axle = 1.3f;
			float turn = flume ? 26f : -26f;
			b.Turning(WorksPart.WaterWheel, V(wheel, axle, 0f), 0f, V(1f, 0f, 0f), turn);
			b.Turning(WorksPart.Cog, V(x - 0.62f, axle + 0.1f, 0f), 0f, V(1f, 0f, 0f), turn, Facing.Any, V(0.9f, 0.75f, 0.75f));
			b.Add(FarmPart.StallSide, x - 1f, Plinth, 1.3f, 180f, Facing.Any, V(1f, 0.6f, 0.95f));
			b.Add(WorksPart.MillStones, x - 1.15f, Plinth, -1.75f, 270f);
			RaceAlongZ(b, wheel, -8f, 8f);
			if (flume)
			{
				for (int i = 0; i < 4; i++) b.Add(WorksPart.Flume, wheel, 3.42f, -7f + i * 2f, 90f);
				for (int i = 0; i < 3; i++) b.Add(WorksPart.FlumeTrestle, wheel, 0.09f, -7.5f + i * 2.4f, 90f, Facing.Any, V(1.42f, 1.11f, 1f));
			}
			else b.Add(WorksPart.Sluice, wheel, 0f, -5f, 180f);
			b.Against(PieceRole.Sacks, 3, 1.4f, wide, deep);
			b.Against(PieceRole.Sacks, 2, 0.9f - x + 2f * x - 1.8f, wide, deep);
			b.Against(PieceRole.Barrel, 2, 0f, wide, deep);
			b.Against(PieceRole.Table, 3, -1.4f, wide, deep);
			b.Add(PieceRole.WallLantern, -x + 2.2f, Plinth + 2.1f, z + 0.16f);
			b.Goal("the stones", V(x - 2.9f, Plinth, -0.6f), 0.8f);
			b.Add(MarketPart.Cart, -x + 0.9f, 0f, z + 4.3f, b.Random.Between(65f, 115f), Facing.Cloth);
			b.Add(PieceRole.Sacks, x - 0.9f, 0f, z + 1.1f, 10f);
		}

		private static void Sawmill(StructureBuild b)
		{
			int length = b.Whole("Length");
			float x = length, wheel = x + 1.55f;
			b.Shed(length, 4, 3.1f, RoofForm.Gable, 0f, Facing.Any, true, true, (side, i) => side == 0 && i % 2 == 1);
			b.Siding(-x, -4f, x, 4f, 3.1f, false, false, true, false);
			b.Add(WorksPart.SawFrame, x - 3.4f, 0f, -0.4f);
			b.Turning(WorksPart.WaterWheel, V(wheel, 1.3f, -0.4f), 0f, V(1f, 0f, 0f), -28f);
			b.Turning(WorksPart.Cog, V(x - 0.5f, 1.3f, -0.4f), 0f, V(1f, 0f, 0f), -28f, Facing.Any, V(1f, 0.9f, 0.9f));
			RaceAlongZ(b, wheel, -7f, 7f);
			b.Add(WorksPart.Sluice, wheel, 0f, -4f, 180f);
			// Planks stack up against the back wall, logs come in by the open end.
			for (int i = 0; i + 1 < length / 2; i++) b.Add(WorksPart.PlankStack, -x + 2.2f + i * 4f, 0f, -3.1f);
			b.Add(FarmPart.LogStack, -x - 1.8f, 0f, 0.6f, 90f);
			b.Add(WorksPart.SawHorse, -x + 1.6f, 0f, 2.4f, b.Random.Between(-20f, 20f));
			b.Add(WorksPart.ToolWall, -x + 1.4f, 0f, -3.9f + 0.02f);
			b.Add(FarmPart.LogStack, -x + 2f, 0f, 6.1f, b.Random.Between(-8f, 8f));
			b.Add(WorksPart.PlankStack, x - 3f, 0f, 5.6f, b.Random.Between(-6f, 6f));
			b.Goal("the saw", V(x - 3.4f, 0f, 1.8f), 0.8f);
		}

		private static void WaterHammer(StructureBuild b)
		{
			bool roof = b.Tick("Roof");
			const float wheel = 2.42f;
			b.Add(WorksPart.TripHammer, 0f, 0f, 0f);
			b.Turning(WorksPart.WaterWheel, V(wheel, 0.98f, -1.36f), 0f, V(1f, 0f, 0f), -40f, Facing.Any, V(0.86f, 0.8f, 0.8f));
			RaceAlongZ(b, wheel, -6f, 6f);
			b.Add(WorksPart.Sluice, wheel, 0f, -5f, 180f);
			if (roof) using (b.At(-1.35f, 0f, 0f))
			{
				b.Shed(2, 3, 2.9f, RoofForm.Gable, 0f, Facing.Any, false);
				b.Siding(-2f, -3f, 2f, 3f, 2.9f, false, false, true, true);
				b.Add(WorksPart.ToolWall, -1.86f, 0f, 0.4f, 90f);
				b.Add(PieceRole.Barrel, -1.5f, 0f, -2.4f);
				b.Goal("the hammer", V(0.2f, 0f, 2.2f), 0.8f);
			}
			else b.Goal("the hammer", V(-1.6f, 0f, 1.4f), 0.8f);
			b.Add(PieceRole.Crate, roof ? -4.4f : -2.2f, 0f, 2.3f, 12f);
			b.Add(WorksPart.OreTub, roof ? -4.3f : -2.4f, 0f, 0.4f, 8f);
		}

		private static void Flume(StructureBuild b)
		{
			int length = b.Whole("Length");
			float high = b.Number("Height"), x = length;
			for (int i = 0; i < length; i++) b.Add(WorksPart.Flume, -x + 1f + i * 2f, high, 0f);
			// Its legs stand a little inside both ends, never more than 4 m apart.
			int legs = Math.Max(2, (int)Math.Ceiling((2f * x - 1f) / 4f) + 1);
			for (int i = 0; i < legs; i++) b.Add(WorksPart.FlumeTrestle, -x + 0.4f + (2f * x - 0.8f) * i / (legs - 1f), 0f, 0f, 0f, Facing.Any, V(1f, (high - 0.05f) / 3f, 1f));
			if (b.Tick("Basin")) b.Add(FarmPart.Trough, x + 0.35f, 0f, 0f, 90f, Facing.Stone, V(1.3f, 1f, 1.2f));
		}

		private static void CliffFlume(StructureBuild b)
		{
			int length = b.Whole("Length");
			float x = length, high = b.Random.Between(3.5f, 4.1f);
			b.Run(WorksPart.RockFace, V(-x, 0f, -0.9f), V(x, 0f, -0.9f));
			b.Run(WorksPart.RockFace, V(-x + 0.02f, 3.15f, -2.1f), V(x - 0.02f, 3.15f, -2.1f));
			// The upper bench rests on rock at its back too.
			for (int i = 0; i < length; i++) b.Add(WorksPart.RockFace, V((-x + 1f + i * 2f) * 0.99f, 0f, -4f), 180f, Facing.Any, V(0.99f, 1f, 1.3f));
			for (int i = 0; i < length; i++)
			{
				float at = -x + 1f + i * 2f;
				b.Add(WorksPart.FlumeBracket, at, high, -1.1f);
				b.Add(WorksPart.Flume, at, high, -0.55f);
				b.Add(FarmPart.Plate, at, high + 0.06f, 0.42f, 0f, Facing.Any, V(1f, 0.3f, 2.6f));
			}
			b.Run(FarmPart.Plate, V(-x + 0.9f, high + 0.98f, 0.77f), V(x - 0.9f, high + 0.98f, 0.77f), Cell);
		}

		private static void Sluice(StructureBuild b)
		{
			int length = b.Whole("Length");
			float z = length;
			RaceAlongZ(b, 0f, -z, z);
			b.Add(WorksPart.Sluice, 0f, 0f, length % 2 == 0 ? 0f : 0f, 180f);
			if (b.Chance(0.5f)) b.Add(PieceRole.Bench, 2f, 0f, -0.8f, 270f);
		}

		private static void Weir(StructureBuild b)
		{
			int wide = b.Whole("Width");
			bool gate = b.Tick("Gate");
			float x = wide;
			b.Lower(-x - 0.2f, -2.4f, x + (gate ? 2.6f : 0.2f), 2.8f, 1.2f);
			b.Water(-0.78f);
			b.Run(WorksPart.Weir, V(-x, 0f, 0f), V(x, 0f, 0f));
			if (gate) b.Add(WorksPart.Sluice, x + 1.3f, 0.02f, 0f, 180f);
			float right = x + (gate ? 2.65f : 0.1f);
			// Walls of stone hold the banks.
			for (int k = 0; k < 2; k++)
			{
				float at = k == 0 ? -x - 0.1f : right;
				b.Run(FarmPart.DryWall, V(at, -1.2f, k == 0 ? -2.4f : 2.8f), V(at, -1.2f, k == 0 ? 2.8f : -2.4f), Cell);
				b.Add(FarmPart.DryPier, at, -1.2f, 2.8f, 0f, Facing.Any, V(1f, 1.05f, 1f));
				b.Add(FarmPart.DryPier, at, -1.2f, -2.4f, 0f, Facing.Any, V(1f, 1.05f, 1f));
			}
		}

		private static void SaltPans(StructureBuild b)
		{
			int rows = b.Whole("Rows"), columns = b.Whole("Columns");
			const float each = 4.15f;
			for (int r = 0; r < rows; r++) for (int c = 0; c < columns; c++)
			{
				b.Add(WorksPart.SaltPan, (c - (columns - 1) * 0.5f) * each, 0f, -r * each, b.Random.Range(4) * 90f);
			}
			float x = columns * each * 0.5f;
			for (int c = 0; c < columns; c++)
			{
				if (c == 0 || b.Chance(0.75f)) b.Add(WorksPart.SaltHeap, (c - (columns - 1) * 0.5f) * each + b.Random.Between(-0.6f, 0.6f), 0f, 3.9f + b.Random.Between(0f, 0.5f), b.Random.Between(-15f, 15f));
			}
			b.Add(MarketPart.HandCart, x - 0.9f, 0f, 6.4f, b.Random.Between(60f, 120f));
			b.Add(PieceRole.Sacks, -x + 1f, 0f, 5.9f, 20f);
			if (b.Tick("Pump")) b.Nest("works.wind-pump", V(x + 1.6f, 0f, -rows * each * 0.5f + 1f), 180f, 1f, s => s.With("Flume", 0f));
		}
	}
}
