using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Those who work hides, cloth, rope, paper and wood.</summary>
	internal static partial class WorksTypes
	{
		private static void Trades(List<StructureType> list)
		{
			list.Add(new StructureType("works.tannery", "Tannery", "Rows of pits where hides steep for a year, scraping beams under a roof, skins stretched to dry. Always downwind of the town.", Tannery)
				.In("temperate", "meadow", "desert", "mediterranean", "cold", "steppe").InPlaceOf("TanningYard").Size(18f, 14f, 7f).Budget(70000, 15).Walked()
				.Whole("Pits", 4, 8, 0, "In two rows. 0 lets the seed choose."));
			list.Add(new StructureType("works.dye-works", "Dye works", "Vats of color under an open roof and long cloths dripping on their poles.", DyeWorks)
				.In("mediterranean", "desert", "temperate", "jungle", "coast", "meadow").InPlaceOf("DyeWorks").Size(17f, 15f, 8f).Budget(70000, 14).Walked()
				.Whole("Racks", 2, 4, 0, "Racks of drying cloth. 0 lets the seed choose."));
			list.Add(new StructureType("works.weaver", "Weaver's house", "Looms by the windows for the light, a spinning wheel, bolts of cloth on the shelves.", Weaver)
				.In("temperate", "meadow", "cold", "mediterranean", "coast", "highland").Size(14f, 14f, 13f).Budget(90000, 15).Walked()
				.Whole("Looms", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("works.rope-walk", "Rope walk", "A roof as long as a rope: strands stretched from the wheel to the far post.", RopeWalk)
				.In("coast", "temperate", "mediterranean", "cold").Size(23f, 10f, 6f).Budget(60000).Walked()
				.Whole("Length", 6, 9, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("works.paper-mill", "Paper maker", "Rags go into the vat, sheets come out on a sieve, are pressed and hung on lines under the roof.", PaperMill)
				.In("temperate", "meadow", "mountain", "elven", "mediterranean").Size(15f, 12f, 12f).Budget(90000, 18).Walked());
			list.Add(new StructureType("works.cooper", "Cooperage", "Staves bent over a fire in an open shed, casks of every size waiting for their hoops.", Cooper)
				.In("temperate", "coast", "meadow", "cold", "mediterranean").Size(13f, 12f, 8f).Budget(60000).Walked());
			list.Add(new StructureType("works.carpenter", "Carpenter's workshop", "Bench, saw horse and a wall of tools behind wide doors, planks seasoning in the yard.", Carpenter)
				.In("temperate", "meadow", "cold", "forest", "coast", "mountain", "steppe").InPlaceOf("Workshop").Size(15f, 14f, 11f).Budget(80000, 14).Walked()
				.Whole("Width", 3, 5, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Tick("Yard", true, "Planks, logs and a saw horse outside."));
			list.Add(new StructureType("works.shipwright", "Shipwright's shed", "A tall open roof over a boat in frame, its ribs like those of a whale.", Shipwright)
				.In("coast", "temperate", "cold", "mediterranean", "jungle").Size(14f, 15f, 10f).Budget(80000).Walked());
			list.Add(new StructureType("works.oil-press", "Oil press", "Olives crushed under a rolling stone, pulp squeezed under a great screw, jars along the wall.", OilPress)
				.In("mediterranean", "desert", "coast").Size(16f, 12f, 11f).Budget(80000, 16).Walked());
			list.Add(new StructureType("works.chandler", "Chandlery", "Tallow melts in a copper, candles hang in rows; the shop smells of sheep and honey.", Chandler)
				.In("temperate", "cold", "coast", "meadow", "blight").Size(12f, 12f, 11f).Budget(80000, 17).Walked());
		}

		private static void Tannery(StructureBuild b)
		{
			int rows = (b.Whole("Pits") + 1) / 2;
			float x = -(rows - 1) * 1.25f;
			for (int i = 0; i < rows; i++) for (int k = 0; k < 2; k++)
			{
				b.Add(WorksPart.TanPit, x + i * 2.5f, 0f, 1.2f + k * 2.3f, 90f * (b.Random.Range(2) * 2));
			}

			using (b.At(0f, 0f, -2.9f))
			{
				b.Shed(4, 2, 2.7f, RoofForm.Gable);
				b.Add(WorksPart.HideBeam, -2.7f, 0f, 0.2f, b.Random.Between(-25f, 25f));
				b.Add(WorksPart.HideBeam, -0.7f, 0f, 0.1f, b.Random.Between(-25f, 25f));
				b.Add(WorksPart.Copper, 2.7f, 0f, -0.6f);
				b.Add(PieceRole.Barrel, 1.2f, 0f, -1.4f);
				b.Add(PieceRole.Barrel, 0.5f, 0f, -1.45f);
				b.Goal("the scraping beams", V(-1.7f, 0f, 1.35f), 0.6f);
			}
			for (int k = -1; k <= 1; k += 2) b.Add(CampPart.HideFrame, k * (rows * 1.25f + 1.9f), 0f, 1.1f + b.Random.Between(0f, 0.8f), k * -65f);
			b.Add(CampPart.HideFrame, rows * 1.25f + 2.1f, 0f, 4.1f, -50f);
			b.Add(MarketPart.HandCart, -rows * 1.25f - 2f, 0f, 4.4f, b.Random.Between(-30f, 30f));
			// Bark for the pits is ground from oak.
			b.Add(WorksPart.CordWood, -5f, 0f, -3f, 90f, Facing.Any, V(0.8f, 0.9f, 1f));
		}

		private static void DyeWorks(StructureBuild b)
		{
			int racks = b.Whole("Racks");
			using (b.At(0f, 0f, -3.2f))
			{
				b.Shed(5, 3, 2.9f, b.Random.Pick(RoofForm.Gable, RoofForm.Hip));
				b.Siding(-5f, -3f, 5f, 3f, 2.9f, false, false, true, false);
				b.Add(WorksPart.Copper, -3.6f, 0f, -1.4f);
				for (int i = 0; i < 4; i++) b.Add(WorksPart.Vat, -1.2f + i * 1.75f, 0f, i % 2 == 0 ? -1.6f : -1.45f, i * 90f, Facing.Cloth, V(0.62f, 0.62f, 0.62f));
				for (int i = 0; i < 2; i++) b.Add(WorksPart.Vat, 0.6f + i * 2.4f, 0f, 1.2f, i * 40f, Facing.Cloth, V(0.62f, 0.55f, 0.62f));
				b.Add(MarketPart.Basket, -2f, 0f, 1.4f, 0f, Facing.Cloth);
				b.Add(PieceRole.Sacks, -4.3f, 0f, 0.9f, 90f);
				b.Goal("the vats", V(-0.9f, 0f, 0f), 0.6f);
			}
			// Rows of racks in the sun, a way through between them.
			for (int i = 0; i < racks; i++) b.Add(WorksPart.ClothRack, i % 2 == 0 ? -2.4f : 2.4f, 0f, 2.4f + i / 2 * 2.4f, b.Random.Between(-5f, 5f), Facing.Any, V(1.15f, 1f, 1f));
			b.Add(FarmPart.Trough, -6f, 0f, -1.6f, 90f, Facing.Stone);
		}

		private static void Weaver(StructureBuild b)
		{
			int looms = b.Whole("Looms"), wide = 3 + (looms > 1 ? looms - 1 : 0);
			const int deep = 4;
			float x = wide, z = deep;
			string front = Line(wide, 'T', (0, "D"));
			b.Shell(wide, deep, front, "#oo#", Line(wide, '#', (wide - 1, "o")), "####", b.Upper, RoofForm.Any, 0f, null, true);
			for (int i = 0; i < looms; i++) b.Add(WorksPart.Loom, x - 1.3f - i * 2.15f, Plinth, z - 2.3f + (looms == 1 ? 0f : 0.1f), 0f, Facing.Any, V(0.95f, 1f, 1f));
			b.Against(MarketPart.TradeShelf, 2, x - 1.3f, wide, deep, Plinth, 0.18f, MarketParts.Of(0));
			b.Against(MarketPart.TradeShelf, 2, x - 2.65f, wide, deep, Plinth, 0.18f, MarketParts.Of(0));
			b.Against(PieceRole.Table, 1, 2.2f, wide, deep);
			b.Add(WorksPart.SpinningWheel, -x + 1.5f, Plinth, -1.6f, 70f);
			b.Add(PieceRole.Stool, -x + 1.1f, Plinth, -0.75f);
			b.Add(MarketPart.Basket, -x + 0.7f, Plinth, -1.7f, 0f, Facing.Cloth);
			b.Goal("the looms", V(x - 1.3f, Plinth, 0.7f), 0.7f);
			b.Sign(0, V(-x + 2.05f, 3.1f, z + 0.16f));
			b.Add(WorksPart.ClothRack, x + 1.3f, 0f, -0.8f, 90f, Facing.Any, V(1.1f, 0.95f, 1f));
			b.Add(PieceRole.Bench, x - 1.4f, 0f, z + 0.4f);
		}

		private static void RopeWalk(StructureBuild b)
		{
			int length = b.Whole("Length");
			float x = length;
			b.Shed(length, 2, 2.7f, RoofForm.Gable, 0f, Facing.Any, true, false);
			if (b.Chance(0.6f)) b.Siding(-x, -2f, x, 2f, 2.7f, false, false, true, false);
			// The strands run from the wheel to the sledge, a row of them; the walkers go beside.
			b.Add(WorksPart.RopeCrank, -x + 1.1f, 0f, -0.7f);
			b.Run(WorksPart.RopeStrands, V(-x + 1.7f, 0f, -0.7f), V(x - 1.9f, 0f, -0.7f), 2f);
			b.Add(WorksPart.OreTub, x - 1.1f, 0f, -0.7f, 90f, Facing.Any, V(0.8f, 0.75f, 0.8f));
			b.Add(PieceRole.Barrel, -x + 0.7f, 0f, 1.4f);
			b.Add(PieceRole.Sacks, x - 0.8f, 0f, 1.3f, 270f);
			b.Goal("the wheel", V(-x + 1.7f, 0f, 0.6f), 0.6f);
			b.Goal("the far end", V(x - 2f, 0f, 0.6f), 0.6f);
			b.Add(PieceRole.Crate, x - 2.4f, 0f, 2.9f, 20f);
			b.Add(FarmPart.Bales, -x + 2.4f, 0f, 3.1f, 10f);
			b.Add(MarketPart.HandCart, 0.8f, 0f, 3.7f, b.Random.Between(60f, 120f));
		}

		private static void PaperMill(StructureBuild b)
		{
			const int wide = 5, deep = 4;
			const float x = wide, z = deep;
			b.Shell(wide, deep, "oDo##", "#oo#", "oo#oo", "#o##", b.Ground, RoofForm.Any, 0f, true, true);
			b.Add(WorksPart.PaperVat, 1.6f, Plinth, -1.4f, 0f);
			b.Add(WorksPart.ScrewPress, x - 1.3f, Plinth, 1.6f, 270f);
			b.Against(PieceRole.LongTable, 2, 3f, wide, deep);
			b.Against(MarketPart.TradeShelf, 3, 1.6f, wide, deep, Plinth, 0.18f, MarketParts.Of(7));
			b.Against(PieceRole.Sacks, 1, 2.6f, wide, deep);
			b.Add(MarketPart.Basket, 0.2f, Plinth, z - 0.9f, 0f, Facing.Cloth);
			// Sheets hang over cords from wall to wall to dry.
			for (int i = 0; i < 2; i++)
			{
				float at = -1.6f - i * 1.1f;
				b.Add(FarmPart.Line, at, Plinth + 2.75f, 0f, 90f, Facing.Any, V(1.96f, 0.6f, 1f));
				for (int k = 0; k < 5; k++) b.Swaying(FarmPart.Washing, V(at, Plinth + 2.66f - (k == 0 || k == 4 ? 0f : 0.03f), -2.4f + k * 1.2f), 90f, 3f, null, 0.2f, Facing.Any, V(0.7f, 0.5f, 1f));
			}
			b.Goal("the vat", V(0.6f, Plinth, 0.4f), 0.7f);
			b.Add(FarmPart.Butt, -x - 0.5f, 0f, z - 0.8f, 270f, Facing.Timber);
			b.Add(MarketPart.HandCart, x - 1.6f, 0f, z + 1.4f, 95f);
		}

		private static void Cooper(StructureBuild b)
		{
			b.Shed(4, 3, 3f, RoofForm.Gable);
			b.Siding(-4f, -3f, 4f, 3f, 3f, false, b.Chance(0.5f), true, true);
			b.Add(WorksPart.CooperBlock, -0.6f, 0f, 0.3f, b.Random.Between(-40f, 40f));
			b.Add(WorksPart.Workbench, -2.4f, 0f, -2.8f);
			b.Add(WorksPart.ToolWall, -2.4f, 0f, -2.88f);
			for (int i = 0; i < 2; i++) b.Add(WorksPart.CaskRack, 0.8f + i * 1.45f, 0f, -2f);
			b.Add(PieceRole.Barrel, 3.3f, 0f, 0.2f);
			b.Add(PieceRole.Barrel, 3.25f, 0f, 1f);
			b.Add(PieceRole.Barrel, -3.4f, 0f, -0.2f);
			b.Goal("the block", V(-0.6f, 0f, 1.7f), 0.7f);
			b.Add(WorksPart.PlankStack, -5.2f, 0f, 0.2f, 90f);
			for (int i = 0; i < 3; i++) b.Add(PieceRole.Barrel, 2f + i * 0.75f, 0f, 4f + (i % 2) * 0.12f, i * 70f);
			b.Add(MarketPart.SignArm, -4f, 2.75f, 3.12f);
			b.Swaying(MarketPart.TradeSign, V(-4f, 2.77f, 3.74f), 90f, 5f, null, 0.3f, MarketParts.Of(9));
		}

		private static void Carpenter(StructureBuild b)
		{
			int wide = b.Whole("Width");
			const int deep = 4;
			float x = wide, z = deep;
			string front = Line(wide, 'o', (0, "WW"));
			b.Shell(wide, deep, front, "#oo#", Line(wide, 'o', (wide - 1, "#")), "####", b.Boards(), RoofForm.Any, 0f, true);
			b.Against(WorksPart.ToolWall, 3, -1f, wide, deep, Plinth, 0.16f);
			b.Against(WorksPart.Workbench, 3, -1f, wide, deep);
			b.Against(WorksPart.ToolWall, 3, 1.3f, wide, deep, Plinth, 0.16f);
			b.Against(WorksPart.Workbench, 3, 1.3f, wide, deep);
			b.Add(WorksPart.SawHorse, x - 1.7f, Plinth, 0.4f, b.Random.Between(60f, 120f));
			b.Against(PieceRole.Shelf, 2, x - 1.4f, wide, deep);
			b.Against(PieceRole.Table, 2, -x + 1.4f, wide, deep);
			b.Against(PieceRole.Barrel, 1, 2.8f, wide, deep);
			// What they are making this week.
			b.Against(b.Random.Pick<System.Enum>(PieceRole.Bench, PieceRole.Crate, PieceRole.Stool), 1, -2.6f, wide, deep, Plinth, 0.8f);
			b.Goal("the bench", V(-x + 1.7f, Plinth, 0f), 0.7f);
			if (!b.Tick("Yard")) return;
			b.Add(WorksPart.PlankStack, x + 1f, 0f, 0.8f, 90f);
			b.Add(FarmPart.LogStack, x + 1.2f, 0f, -2.9f, 90f, Facing.Any, V(0.8f, 0.9f, 0.9f));
			b.Add(WorksPart.SawHorse, x - 1.2f, 0f, z + 1.6f, 15f);
			b.Add(FarmPart.ChopBlock, x - 3f, 0f, z + 1.2f, 40f);
		}

		private static void Shipwright(StructureBuild b)
		{
			b.Shed(4, 5, 4.2f, RoofForm.Gable, 0f, Facing.Any, false, true, (side, i) => side == 0 || side == 2);
			b.Add(WorksPart.BoatFrame, 0f, 0f, 0f);
			b.Add(WorksPart.Workbench, -3.75f, 0f, -1.2f, 90f);
			b.Add(PieceRole.Barrel, 3.4f, 0f, -3.2f);
			b.Add(PieceRole.Crate, -3.3f, 0f, -4.2f, 10f);
			b.Add(WorksPart.SawHorse, 2.9f, 0f, 2f, 80f);
			b.Goal("the boat", V(-1.8f, 0f, 1.4f), 0.7f);
			b.Add(WorksPart.PlankStack, 5.3f, 0f, -0.8f, 90f);
			b.Add(WorksPart.TryPot, -5.5f, 0f, 2.6f, 30f, Facing.Any, V(0.75f, 0.75f, 0.75f));
			b.Add(FarmPart.LogStack, -5.6f, 0f, -2.4f, 90f, Facing.Any, V(0.9f, 0.8f, 0.8f));
		}

		private static void OilPress(StructureBuild b)
		{
			const int wide = 5, deep = 4;
			const float x = wide;
			b.Shell(wide, deep, "o#WWo", "#o##", "#o#o#", "##o#", b.Ground, RoofForm.Any, 0f, true);
			b.Add(FarmPart.CiderMill, -2.1f, Plinth, 0f, b.Random.Between(0f, 360f), Facing.Any, V(0.72f, 0.85f, 0.72f));
			b.Add(WorksPart.ScrewPress, 1.6f, Plinth, -2.6f, 0f);
			b.Against(WorksPart.PotShelf, 1, 1.4f, wide, deep);
			b.Against(WorksPart.PotShelf, 1, -0.7f, wide, deep);
			b.Against(PieceRole.Barrel, 2, -4f, wide, deep);
			b.Goal("the press", V(1.6f, Plinth, -0.6f), 0.7f);
			for (int i = 0; i < 3; i++) b.Add(MarketPart.Basket, -x + 0.9f + i * 0.75f, 0f, deep + 0.7f + (i % 2) * 0.15f);
			b.Add(MarketPart.Cart, x + 1.4f, 0f, 1f, b.Random.Between(-20f, 20f), Facing.Any);
		}

		private static void Chandler(StructureBuild b)
		{
			const int wide = 3, deep = 4;
			const float x = wide, z = deep;
			b.Shell(wide, deep, "DSS", "#o##", "o#o", "####", b.Ground, RoofForm.Any, 0f, null, true);
			b.Against(WorksPart.Copper, 2, 0f, wide, deep, Plinth, 1.1f, Facing.Any, V(0.85f, 0.95f, 0.85f));
			b.Chimney(V(0f, Plinth, -z), 180f, b.Clear(deep));
			b.Against(MarketPart.TradeShelf, 3, -0.6f, wide, deep, Plinth, 0.18f, MarketParts.Of(5));
			b.Against(MarketPart.TradeShelf, 3, 0.8f, wide, deep, Plinth, 0.18f, MarketParts.Of(5));
			b.Add(PieceRole.Counter, x - 1.4f, Plinth, z - 1.6f);
			b.Add(MarketPart.Goods, x - 1.4f, Plinth + 1.08f, z - 1.25f, 0f, MarketParts.Of(5), V(0.68f, 1f, 0.9f));
			b.Against(PieceRole.Table, 1, 0.6f, wide, deep);
			b.Against(PieceRole.Barrel, 1, 2.9f, wide, deep);
			b.Goal("the copper", V(0f, Plinth, -1.2f), 0.7f);
			b.Sign(5, V(-x + 2.05f, 3.1f, z + 0.16f));
			b.Add(FarmPart.Skeps, x + 0.9f, 0f, -0.6f, 90f);
		}
	}
}
