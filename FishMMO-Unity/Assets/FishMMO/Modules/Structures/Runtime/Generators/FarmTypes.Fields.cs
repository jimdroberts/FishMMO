using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Corn and hay, wells and yards, gardens and terraces.</summary>
	internal static partial class FarmTypes
	{
		private static readonly string[] kindsOfWell = { "Roofed", "Sweep", "Dome", "Fountain" };

		private static void Corn(List<StructureType> list)
		{
			list.Add(new StructureType("farm.granary", "Granary", "A small house for grain on stone mushrooms no rat gets past; its steps stop a hand below the sill.", Granary)
				.In("temperate", "meadow", "mountain", "coast", "cold", "steppe").InPlaceOf("Granary").Size(9f, 12f, 9f).Budget(50000, 14).Walked()
				.Whole("Width", 2, 3, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("farm.silo", "Silo", "Tall round stores for grain: hooped staves under a pointed roof, or beehives of clay.", Silo)
				.In("temperate", "desert", "steppe", "savanna", "meadow", "jungle").Size(14f, 8f, 10f).Budget(40000)
				.Whole("Silos", 1, 3, 0, "In a row. 0 lets the seed choose.").Choice("Form", new[] { "Staves", "Clay" }, -1, "What they are built of."));
			list.Add(new StructureType("farm.corn-crib", "Corn crib", "Slatted cribs that lean out to both sides, so the wind dries the cobs.", CornCrib)
				.In("temperate", "meadow", "steppe", "swamp", "jungle").Size(10f, 9f, 5f).Budget(30000).Whole("Cribs", 1, 2, 0, "0 lets the seed choose."));
			list.Add(new StructureType("farm.hay-rick", "Hay rick", "A stack of hay built to last the winter, thatched and weighted, a ladder against it.", HayRick)
				.In("temperate", "meadow", "coast", "steppe", "cold", "mountain").InPlaceOf("HayRick").Size(9f, 8f, 6f).Budget(20000)
				.Choice("Form", new[] { "Round", "Long" }, -1, "Seen from above."));
			list.Add(new StructureType("farm.hay-bales", "Hay bales", "Bales tied and stacked, one always a little off.", b =>
			{
				int stacks = b.Whole("Stacks");
				for (int i = 0; i < stacks; i++) b.Add(FarmPart.Bales, (i - (stacks - 1) * 0.5f) * 3.6f, 0f, b.Random.Between(-0.3f, 0.3f), b.Random.Between(-14f, 14f));
				if (stacks > 1) b.Add(FarmPart.HayMow, 0.3f, 0f, -2.2f, b.Random.Between(-20f, 20f), Facing.Any, V(1.1f, 0.4f, 0.9f));
			}).In("temperate", "meadow", "steppe", "coast").InPlaceOf("HayBales").Size(12f, 6f, 4f).Budget(12000).Whole("Stacks", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("farm.stooks", "Stooks", "A cut field: sheaves leaned together in rows to dry, a few still lying.", Stooks)
				.In("temperate", "meadow", "steppe", "coast", "mediterranean").InPlaceOf("Stooks").Size(20f, 16f, 3f).Budget(60000)
				.Whole("Rows", 1, 4, 0, "0 lets the seed choose.").Whole("Each", 3, 6, 0, "Stooks to a row. 0 lets the seed choose."));
			list.Add(new StructureType("farm.sheaf-racks", "Drying racks", "Poles in tiers with sheaves of rice or barley hung over them.", b =>
			{
				int racks = b.Whole("Racks");
				for (int i = 0; i < racks; i++) b.Add(FarmPart.SheafRack, b.Random.Between(-0.3f, 0.3f), 0f, (i - (racks - 1) * 0.5f) * -1.9f, b.Random.Between(-3f, 3f));
				b.Add(FarmPart.FallenSheaf, 1.9f, 0f, racks * 0.95f + 0.4f, b.Random.Between(0f, 360f));
			}).In("jungle", "swamp", "mountain", "temperate", "cold").Size(8f, 9f, 4f).Budget(24000).Whole("Racks", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("farm.threshing-floor", "Threshing floor", "A round floor of flags on a windy rise, a fluted stone to drag over the corn, chaff blown to one side.", b =>
			{
				b.Add(FarmPart.ThreshingFloor, 0f, 0f, 0f, b.Random.Between(0f, 360f));
				for (int i = 0; i < 4; i++) b.Add(FarmPart.Stook, On(150f + i * 24f, 4.3f), b.Random.Between(0f, 360f));
				b.Add(FarmPart.FallenSheaf, On(60f, 3.9f), 20f);
				b.Add(PieceRole.Sacks, On(300f, 3.9f), 120f);
			}).In("mediterranean", "desert", "steppe", "arid", "mountain").Size(12f, 12f, 3f).Budget(16000));
		}

		private static void Granary(StructureBuild b)
		{
			int wide = b.Whole("Width");
			const int deep = 2;
			const float y = 1f;
			float x = wide, z = deep;
			for (int i = 0; i <= wide; i++) for (int k = 0; k <= deep; k++) b.Add(FarmPart.Staddle, -x + i * Cell, 0f, -z + k * Cell, b.Random.Between(0f, 360f), Facing.Any, V(1f, 0.93f, 1f));
			for (int i = 0; i <= deep; i++) for (int k = 0; k < wide; k++) b.Add(FarmPart.Plate, -x + 1f + k * Cell, y - 0.17f, -z + i * Cell, 0f, Facing.Any, V(1f, 0.95f, 1.1f));
			string front = Line(wide, '#', (wide / 2, "D"));
			Facing walls = b.Is("cold", "mountain") ? Facing.Log : b.Boards();
			b.Room(V(0f, y, 0f), wide, deep, front, "#s", null, "s#", walls, false, false, false, true);
			b.Floor(-x, -z, wide, deep, y, Facing.Board);
			b.Storey = 1;
			b.Roof(V(0f, y + High, 0f), wide, deep, RoofForm.Gable, 0f, Facing.Any, null, walls);
			b.Storey = 0;
			float door = -x + (wide / 2 + 0.5f) * Cell;
			// The steps stop a hand below the sill: a person steps up, a rat has a smooth board above it.
			b.Steps(V(door, 0f, z - 0.03f + StructureBuild.StairRun(0.8f)), 0f, 0.8f, 1.3f);
			b.Against(PieceRole.Sacks, 2, 0.8f - x, wide, deep, y);
			b.Against(PieceRole.Sacks, 2, x - 0.8f, wide, deep, y);
			b.Against(PieceRole.Barrel, 3, 0.8f, wide, deep, y);
			b.Goal("the grain", V(0f, y, 0f), 0.7f);
			b.Add(PieceRole.Sacks, x + 0.9f, 0f, z + 0.3f, -30f);
		}

		private static void Silo(StructureBuild b)
		{
			int silos = b.Whole("Silos");
			bool clay = b.Choice("Form") == "Clay";
			float each = clay ? 3.6f : 4f;
			for (int i = 0; i < silos; i++)
			{
				var at = V((i - (silos - 1) * 0.5f) * each, 0f, clay && i % 2 == 1 ? -1.2f : 0f);
				float size = b.Random.Between(0.9f, 1.05f);
				if (clay)
				{
					b.Add(FarmPart.ClayBin, at, b.Random.Between(-25f, 25f), Facing.Any, V(size, size * b.Random.Between(0.95f, 1.1f), size));
					continue;
				}
				b.Add(FarmPart.StaveSilo, at, b.Random.Between(-20f, 20f), Facing.Any, V(1f, size, 1f));
				b.ConeRoof(at + V(0f, 4.55f * size, 0f), 1.85f, 1.3f + 0.7f * b.Pitch);
			}
			b.Add(PieceRole.Sacks, silos * each * 0.5f - 0.6f, 0f, 2.1f, 10f);
			if (clay) b.Add(PieceRole.Ladder, -(silos - 1) * 0.5f * each + 0.95f, 0f, 1.25f, 35f, Facing.Any, V(0.9f, 0.8f, 0.9f));
		}

		private static void CornCrib(StructureBuild b)
		{
			int cribs = b.Whole("Cribs");
			for (int i = 0; i < cribs; i++) b.Add(FarmPart.CornCrib, b.Random.Between(-0.3f, 0.3f), 0f, -i * 3.2f + 0.6f, b.Random.Between(-3f, 3f), b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle);
			b.Add(PieceRole.Sacks, 2.6f, 0f, 0.6f, 30f);
			b.Add(MarketPart.Basket, -2.5f, 0f, 1.5f, 0f);
			b.Add(MarketPart.Basket, -2.1f, 0f, 2.1f, 70f);
		}

		private static void HayRick(StructureBuild b)
		{
			bool round = b.Choice("Form") == "Round";
			b.Add(round ? FarmPart.RickRound : FarmPart.RickLong, 0f, 0f, 0f, b.Random.Between(-20f, 20f));
			b.Add(PieceRole.Ladder, round ? 0.9f : 1.2f, 0f, round ? 2.0f : 1.9f, 10f, Facing.Any, V(0.9f, 0.85f, 1f));
			b.Add(FarmPart.HayMow, round ? -2.6f : -3.1f, 0f, 1.2f, 120f, Facing.Any, V(0.8f, 0.3f, 0.7f));
		}

		private static void Stooks(StructureBuild b)
		{
			int rows = b.Whole("Rows"), each = b.Whole("Each");
			for (int r = 0; r < rows; r++)
			{
				for (int i = 0; i < each; i++)
				{
					var at = V((i - (each - 1) * 0.5f) * 2.9f + b.Random.Between(-0.3f, 0.3f), 0f, (r - (rows - 1) * 0.5f) * 3.3f + b.Random.Between(-0.25f, 0.25f));
					if (b.Chance(0.12f)) for (int k = 0; k < 3; k++) b.Add(FarmPart.FallenSheaf, at + V(k * 0.45f - 0.45f, 0f, 0.2f * k), 75f + b.Random.Between(-20f, 20f));
					else b.Add(FarmPart.Stook, at, b.Random.Between(0f, 360f), Facing.Any, V(1f, 1f, 1f) * b.Random.Between(0.92f, 1.08f));
				}
			}
		}

		// ── Round the yard ──

		private static void Yards(List<StructureType> list)
		{
			list.Add(new StructureType("farm.well", "Well", "Water from the ground: under a little roof with a windlass, with a long sweep, under a clay dome, or a dressed basin.", Well)
				.InPlaceOf("Well").Size(9f, 10f, 5f).Budget(16000).Walked()
				.Choice("Form", kindsOfWell, -1, "How the water is lifted, and by whom.").Tick("Paving", true, "Flat stones round it."));
			list.Add(new StructureType("farm.pump", "Yard pump", "An iron pump over a stone basin, a bucket under its spout.", b =>
			{
				b.Add(FarmPart.Pump, 0f, 0f, 0f);
				b.Add(FarmPart.Buckets, 1.1f, 0f, 0.4f, 60f, Facing.Any, V(0.9f, 0.9f, 0.9f));
				for (int i = 0; i < 3; i++) b.Add(PieceRole.PathStone, -0.95f + b.Random.Between(-0.1f, 0.1f), 0f, 1f - i * 0.75f, b.Random.Between(0f, 40f));
			}).In("temperate", "meadow", "coast", "mountain", "mediterranean").Size(4f, 4f, 2f).Budget(4000));
			list.Add(new StructureType("farm.trough", "Trough", "A drinking trough for beasts: cut stone, a hollowed trunk or planks.", b =>
			{
				string of = b.Choice("Of");
				b.Add(FarmPart.Trough, 0f, 0f, 0f, 0f, of == "Stone" ? Facing.Stone : of == "Log" ? Facing.Log : Facing.Board);
			}).InPlaceOf("Trough").Size(3f, 2f, 1f).Budget(2000, 4).Choice("Of", new[] { "Stone", "Log", "Planks" }, -1, "What it is made of."));
			list.Add(new StructureType("farm.water-butt", "Water butt", "A cask that catches the rain, with a tap and a bucket.", b => b.Add(FarmPart.Butt, 0f, 0f, 0f))
				.In("temperate", "meadow", "coast", "mountain", "swamp", "mediterranean").InPlaceOf("WaterButt").Size(2f, 3f, 3f).Budget(2000, 4));
			list.Add(new StructureType("farm.water-buckets", "Water buckets", "Two full buckets and the yoke they were carried on.", b => b.Add(FarmPart.Buckets, 0f, 0f, 0f, b.Random.Between(-30f, 30f)))
				.InPlaceOf("WaterBucket").Size(2f, 2f, 1f).Budget(2000, 4));
			list.Add(new StructureType("farm.wood-pile", "Wood pile", "Split billets stacked between posts, the block with the axe in it before them.", b =>
			{
				int bays = b.Whole("Bays");
				for (int i = 0; i < bays; i++) b.Add(FarmPart.WoodStack, (i - (bays - 1) * 0.5f) * 2.5f, 0f, -0.6f);
				if (b.Tick("Block")) b.Add(FarmPart.ChopBlock, b.Random.Between(-0.6f, 0.6f), 0f, 1.4f, b.Random.Between(0f, 360f));
			}).In("temperate", "cold", "mountain", "meadow", "swamp", "coast").InPlaceOf("Woodpile").Size(9f, 5f, 2f).Budget(20000).Whole("Bays", 1, 3, 0, "0 lets the seed choose.").Tick("Block", true, "The chopping block."));
			list.Add(new StructureType("farm.log-pile", "Log pile", "Trunks chained up between stakes, a saw horse beside them.", b =>
			{
				b.Add(FarmPart.LogStack, 0f, 0f, 0f, b.Random.Between(-4f, 4f));
				if (b.Tick("Saw horse")) b.Add(WorksPart.SawHorse, 0.4f, 0f, 2.4f, b.Random.Between(-25f, 25f));
			}).In("temperate", "cold", "mountain", "forest", "swamp", "jungle").InPlaceOf("LogPile").Size(5f, 6f, 2f).Budget(4500, 6).Tick("Saw horse", true, "With a log on it."));
			list.Add(new StructureType("farm.privy", "Privy", "A board hut with a moon in the door, a path of stones to it.", b =>
			{
				b.Add(FarmPart.Privy, 0f, 0f, 0f, 0f, b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle);
				for (int i = 0; i < 3; i++) b.Add(PieceRole.PathStone, b.Random.Between(-0.2f, 0.2f), 0f, 1.4f + i * 0.75f, b.Random.Between(-15f, 15f));
				b.Add(MarketPart.Flowers, 0.95f, 0f, 0.1f, 90f, Facing.Any, V(0.6f, 1f, 0.7f));
			}).In("temperate", "meadow", "cold", "coast", "swamp", "mountain").Size(4f, 6f, 3f).Budget(6000, 8));
			list.Add(new StructureType("farm.washing-line", "Washing line", "Posts, a rope and the week's washing moving in the wind.", Washing)
				.In("temperate", "meadow", "coast", "mediterranean", "steppe").InPlaceOf("WashingLine").Size(14f, 4f, 3f).Budget(9000, 6)
				.Whole("Spans", 1, 3, 0, "Of 4 m. 0 lets the seed choose."));
			list.Add(new StructureType("farm.scarecrow", "Scarecrow", "An old coat on a cross of poles, stuffed with straw; the crows know better.", b => b.Add(FarmPart.Scarecrow, 0f, 0f, 0f, b.Random.Between(-20f, 20f)))
				.In("temperate", "meadow", "steppe", "coast", "swamp").InPlaceOf("Scarecrow").Size(3f, 3f, 3f).Budget(2000, 4));
			list.Add(new StructureType("farm.plough", "Plough and harrow", "A wheeled plough and a harrow left at the edge of a field.", b =>
			{
				b.Add(FarmPart.Plough, -0.9f, 0f, 0f, b.Random.Between(-20f, 20f));
				if (b.Tick("Harrow")) b.Add(FarmPart.Harrow, 1.2f, 0f, -0.2f, b.Random.Between(-15f, 15f));
			}).In("temperate", "meadow", "steppe", "coast", "mediterranean").Size(6f, 6f, 2f).Budget(5000, 5).Tick("Harrow", true, "Beside the plough."));
		}

		private static void Well(StructureBuild b)
		{
			string form = b.Choice("Form");
			b.Add(FarmPart.WellRing, 0f, 0f, 0f, 0f, form == "Fountain" ? Facing.Marble : Facing.Any);
			Facing cover = b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			if (form == "Roofed") b.Add(FarmPart.WellFrame, 0f, 0f, 0f, 0f, cover);
			if (form == "Sweep") b.Add(FarmPart.WellSweep, 0f, 0f, 0f, b.Random.Between(-20f, 20f));
			if (form == "Dome")
			{
				b.Add(FarmPart.WellDome, 0f, 0f, 0f);
				b.Add(FarmPart.WellFrame, 0f, 0f, 0f, 0f, Facing.Metal);
			}
			if (form == "Fountain")
			{
				b.Ring(PieceRole.Bench, Vector3.zero, 1.9f, 3, 90f, 180f);
				b.Add(FarmPart.WellFrame, 0f, 0f, 0f, 0f, Facing.Metal);
			}
			if (b.Tick("Paving")) for (int i = 0; i < 9; i++) if (form != "Fountain" || i < 2 || i > 7) b.Add(PieceRole.PathStone, On(i * 40f, form == "Dome" ? 2.2f : 1.45f), i * 40f + b.Random.Between(-12f, 12f));
			b.Add(FarmPart.Buckets, On(b.Random.Between(35f, 55f), 2f), b.Random.Between(0f, 90f), Facing.Any, V(0.85f, 0.85f, 0.85f));
			b.Goal("the rim", V(0f, 0f, form == "Fountain" ? 1.7f : 1.4f), 0.6f);
		}

		private static void Washing(StructureBuild b)
		{
			int spans = b.Whole("Spans");
			float x = -spans * 2f;
			for (int i = 0; i <= spans; i++) b.Add(FarmPart.LinePost, x + i * 4f, 0f, 0f, 90f);
			for (int i = 0; i < spans; i++)
			{
				b.Add(FarmPart.Line, x + 2f + i * 4f, 2f, 0f);
				for (int k = 0; k < 4; k++)
				{
					if (b.Chance(0.12f)) continue;
					float t = 0.16f + k * 0.227f;
					b.Swaying(FarmPart.Washing, V(x + (i + t) * 4f, 2f - 0.8f * t * (1f - t), 0f), 0f, b.Random.Between(5f, 11f), null, b.Random.Between(0.3f, 0.5f), Facing.Any, V(0.8f, 0.95f, 1f));
				}
			}
			b.Add(MarketPart.Basket, 0.8f, 0f, 0.8f, 30f, Facing.Cloth);
		}

		// ── Fields and gardens ──

		private static void Fields(List<StructureType> list)
		{
			list.Add(new StructureType("farm.kitchen-garden", "Kitchen garden", "Raised beds in rows with paths between, bean poles, a cold frame, a fence and someone's old coat on a pole.", Garden)
				.In("temperate", "meadow", "coast", "mediterranean", "elven", "mountain", "swamp").Size(16f, 15f, 4f).Budget(60000).Walked()
				.Whole("Columns", 2, 4, 0, "Beds side by side. 0 lets the seed choose.").Whole("Rows", 2, 4, 0, "Beds behind each other. 0 lets the seed choose.").Tick("Fence", true, "Round the garden, with a gate."));
			list.Add(new StructureType("farm.vineyard", "Vineyard", "Rows of vines on posts and wires, heavy with grapes.", Vineyard)
				.In("mediterranean", "temperate", "coast", "elven", "scrub").Size(18f, 16f, 3f).Budget(60000, 8).Walked()
				.Whole("Rows", 2, 6, 0, "0 lets the seed choose.").Whole("Length", 3, 7, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("farm.orchard-gear", "Apple picking", "A three-legged ladder, full baskets, a cart's load of windfalls.", b =>
			{
				b.Add(FarmPart.OrchardLadder, 0f, 0f, 0f, b.Random.Between(-40f, 40f));
				b.Add(PieceRole.Crate, 1.7f, 0f, -0.9f, 20f);
				b.Add(MarketPart.Basket, -1.5f, 0f, 1f, 40f, Facing.Any);
			}).In("temperate", "meadow", "elven", "coast", "mediterranean").Size(6f, 5f, 4f).Budget(6000, 6));
			list.Add(new StructureType("farm.terraces", "Terraces", "A hillside cut into steps: walls without mortar, beds or vines on every one, stairs up through them.", Terraces)
				.In("mediterranean", "mountain", "jungle", "highland", "elven").Size(24f, 21f, 7f).Budget(60000).Walked()
				.Whole("Steps", 2, 4, 0, "0 lets the seed choose.").Whole("Width", 5, 9, 0, "In steps of 2 m. 0 lets the seed choose.").Choice("Grown", new[] { "Vines", "Beds" }, -1, "What grows there."));
			list.Add(new StructureType("farm.noria", "Water-lifting wheel", "A tall wheel of pots the stream itself turns; they pour into a trough that feeds the fields.", Noria)
				.In("desert", "arid", "mediterranean", "steppe", "jungle", "savanna").Size(14f, 14f, 6f).Budget(30000));
		}

		private static void Garden(StructureBuild b)
		{
			int columns = b.Whole("Columns"), rows = b.Whole("Rows");
			const float dx = 3.4f, dz = 2.3f;
			float x = (columns - 1) * dx * 0.5f, z = (rows - 1) * dz * 0.5f;
			for (int r = 0; r < rows; r++)
			{
				for (int c = 0; c < columns; c++)
				{
					var at = V(-x + c * dx, 0f, z - r * dz);
					// The last row holds what grows tall, so it shades nothing.
					if (r == rows - 1 && c % 2 == 0) b.Add(FarmPart.BeanPoles, at);
					else if (r == rows - 1 && c == 1) b.Add(FarmPart.ColdFrame, at);
					else b.Add(FarmPart.Bed, at, b.Chance(0.5f) ? 180f : 0f);
				}
			}
			if (columns % 2 == 0) for (int r = 0; r <= rows; r++) b.Add(PieceRole.PathStone, b.Random.Between(-0.1f, 0.1f), 0f, z + 0.9f - r * dz * 0.85f, b.Random.Between(0f, 90f));
			b.Goal("the beds", V(columns % 2 == 0 ? 0f : dx * 0.5f, 0f, z - dz * 0.5f), 0.7f);
			b.Add(FarmPart.Scarecrow, -x - 1.6f + (b.Tick("Fence") ? 0f : -0.3f), 0f, -0.4f, 20f);
			b.Add(FarmPart.Buckets, x + 1.65f, 0f, z + 0.5f, 70f, Facing.Any, V(0.7f, 0.8f, 0.8f));
			if (!b.Tick("Fence")) return;
			b.Yard(-x - 2.4f, -z - 1.6f, x + 2.4f, z + 2.2f);
			b.Street(V(0f, 0f, z + 4f));
		}

		private static void Vineyard(StructureBuild b)
		{
			int rows = b.Whole("Rows"), length = b.Whole("Length");
			for (int r = 0; r < rows; r++)
			{
				float z = (r - (rows - 1) * 0.5f) * -2.2f;
				b.Run(FarmPart.VineRow, V(-length, 0f, z), V(length, 0f, z));
			}
			b.Goal("between the rows", V(0f, 0f, rows % 2 == 0 ? 0f : 1.1f), 0.5f);
			b.Add(MarketPart.Basket, length - 0.4f, 0f, rows * 1.1f + 0.2f, 0f, Facing.Any);
			b.Add(MarketPart.Basket, length - 1.2f, 0f, rows * 1.1f + 0.35f, 70f, Facing.Any);
		}

		private static void Terraces(StructureBuild b)
		{
			int steps = b.Whole("Steps"), wide = b.Whole("Width");
			bool vines = b.Choice("Grown") == "Vines";
			const float tread = 3.4f, rise = 1f;
			float x = wide, front = steps * tread * 0.5f + 1f;
			// Where the stairs cut through.
			int gap = b.Random.Between(1, wide - 2);
			float way = -x + 1f + gap * Cell;
			for (int s = 0; s < steps; s++)
			{
				float z = front - s * tread, y = s * rise;
				for (int i = 0; i < wide; i++)
				{
					if (i == gap) continue;
					b.Add(FarmPart.Terrace, -x + 1f + i * Cell, y, z, 0f, Facing.Any, V(1f, 1f, tread / 2f));
				}
				// The stair is let into the bank: its top lies at the back of the cut.
				Vector3 top = b.Steps(V(way, y, z + 0.1f), 0f, rise, 2f);
				b.Add(FarmPart.Terrace, way, y, top.z + 0.05f, 0f, Facing.Any, V(1f, 1f, (tread - (z - top.z)) / 2f));
				for (int side = -1; side <= 1; side += 2) b.Add(FarmPart.DryPier, way + side * 1.2f, y + 0.12f, z - 0.1f, 0f, Facing.Any, V(0.7f, 1f, 0.7f));
				for (int i = 0; i < wide; i++)
				{
					if (i == gap) continue;
					float at = -x + 1f + i * Cell;
					if (vines) b.Add(FarmPart.VineRow, at, y + rise, z - 1.55f);
					else if (i % 2 == 0 && i + 1 < wide && i + 1 != gap) b.Add(FarmPart.Bed, at + 1f, y + rise - 0.04f, z - 1.4f, b.Chance(0.5f) ? 180f : 0f);
				}
				b.Goal(s == steps - 1 ? "the top step" : $"step {s + 1}", V(way, y + rise, z - 2.7f), 0.6f);
			}
			// Turf closes the ends and the back.
			for (int s = 0; s < steps; s++)
			{
				float z = front - s * tread, y = (s + 1) * rise;
				for (int k = 0; k <= s; k++)
				{
					float o = (s - k) * 0.55f;
					for (int side = -1; side <= 1; side += 2) b.Add(WorksPart.Bank, V(side * (x + o), (k + 1) * rise, z - tread * 0.5f - 0.13f), side * 90f, Facing.Any, V(tread / 2f + 0.12f, 1f, 1f));
					if (s == steps - 1) for (int i = 0; i < wide; i++) b.Add(WorksPart.Bank, V(-x + 1f + i * Cell, (k + 1) * rise, z - tread - 0.2f - o), 180f);
				}
				if (s < steps - 1) continue;
				b.Add(WorksPart.BankCorner, V(x, y, z - tread - 0.2f), 90f, Facing.Any, V(y, y, y));
				b.Add(WorksPart.BankCorner, V(-x, y, z - tread - 0.2f), 180f, Facing.Any, V(y, y, y));
			}
			b.Street(V(way, 0f, front + 2.5f));
		}

		private static void Noria(StructureBuild b)
		{
			const float half = 6f;
			b.Lower(-0.95f, -half, 0.95f, half, 0.9f);
			b.Water(-0.35f);
			for (int i = 0; i < 6; i++) b.Add(WorksPart.Race, 0f, 0f, -half + 1f + i * 2f, 90f);
			b.Add(FarmPart.Noria, 0f, 0f, 0f, 0f, Facing.Stone, V(1f, 1f, 1f));
			b.Turning(FarmPart.Noria, V(0f, 1.42f, 0f), 0f, V(1f, 0f, 0f), 14f);
			// The trough hands the water to a ditch.
			b.Add(FarmPart.Trough, 5.2f, 0f, 0f, 90f, Facing.Stone);
			b.Add(FarmPart.Bed, 3f, 0f, 3.4f, 90f);
			b.Add(FarmPart.Bed, 4.8f, 0f, 3.4f, 90f);
			b.Add(FarmPart.Bed, 3f, 0f, -3.4f, 90f);
		}
	}
}
