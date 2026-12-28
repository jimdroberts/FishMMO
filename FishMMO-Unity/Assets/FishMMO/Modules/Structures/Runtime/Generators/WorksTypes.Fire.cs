using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Forges, furnaces and kilns, and what is baked, brewed and boiled.</summary>
	internal static partial class WorksTypes
	{
		private static void Fire(List<StructureType> list)
		{
			list.Add(new StructureType("works.smithy", "Smithy", "A village smithy open to the street: hearth and bellows, anvil on its log, tools along the wall, a grindstone under the lean roof.", Smithy)
				.In("temperate", "meadow", "cold", "mountain", "coast", "steppe", "mediterranean", "desert").InPlaceOf("Smithy").Size(16f, 14f, 10f).Budget(80000, 16).Walked()
				.Whole("Width", 3, 4, 0, "In steps of 2 m. 0 lets the seed choose.")
				.Tick("Lean", true, "A roof on posts at the side for shoeing horses."));
			list.Add(new StructureType("works.great-forge", "Great forge", "A long hall of stone with a hearth at each end, a row of anvils, a cask of oil and racks of finished arms.", GreatForge)
				.In("mountain", "volcanic", "cold", "temperate", "blight").Size(18f, 14f, 13f).Budget(110000, 14).Walked()
				.Whole("Length", 5, 7, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("works.foundry", "Iron works", "A furnace as tall as a house that never goes out, iron running into sand under a high roof, ore and charcoal waiting.", Foundry)
				.In("mountain", "volcanic", "cold", "temperate", "blight").Size(18f, 19f, 11f).Budget(90000, 14).Walked()
				.Tick("Roof", true, "The casting shed before the furnace."));
			list.Add(new StructureType("works.bell-foundry", "Bell foundry", "A bell half out of its clay under a hoist, moulds and copper about it.", BellFoundry)
				.In("temperate", "meadow", "mediterranean", "mountain", "cold").Size(13f, 12f, 10f).Budget(60000, 14).Walked());
			list.Add(new StructureType("works.charcoal-clamp", "Charcoal burning", "Domes of turf smoking in a clearing, stacks of cordwood and the burner's pole hut, for they must be watched day and night.", CharcoalBurning)
				.In("temperate", "cold", "forest", "mountain", "swamp").InPlaceOf("CharcoalClamp").Size(21f, 17f, 7f).Budget(60000)
				.Whole("Clamps", 1, 3, 0, "0 lets the seed choose.").Tick("Hut", true, "The burner's hut."));
			list.Add(new StructureType("works.lime-kiln", "Lime kiln", "A squat tower of stone against a ramp the carts tip into, fire at its foot, quicklime raked out white.", LimeKiln)
				.In("temperate", "mountain", "mediterranean", "coast", "highland").InPlaceOf("LimeKiln").Size(13f, 18f, 7f).Budget(50000));
			list.Add(new StructureType("works.pottery", "Pottery", "A bottle kiln over a ring of fires, a shed with the wheel and shelves of pots drying.", Pottery)
				.In("temperate", "mediterranean", "desert", "meadow", "coast", "jungle").InPlaceOf("PotteryKiln").Size(18f, 14f, 10f).Budget(80000, 14).Walked()
				.Tick("Shed", true, "The potter's shed."));
			list.Add(new StructureType("works.brick-yard", "Brick yard", "Raw bricks burn in a stack that is its own kiln; others dry in rows, clay is dug beside them.", BrickYard)
				.In("temperate", "desert", "mediterranean", "swamp", "meadow", "jungle").Size(16f, 14f, 5f).Budget(60000));
			list.Add(new StructureType("works.glass-works", "Glass works", "A clay dome with white hot mouths under a high open roof, blowpipes, a marver and shelves of glass.", GlassWorks)
				.In("temperate", "coast", "desert", "mediterranean", "forest").Size(14f, 14f, 12f).Budget(70000).Walked());
			list.Add(new StructureType("works.bakery", "Bakery", "The oven at the back, the counter at the street window, warm bread on the shelves and sacks of flour.", Bakery)
				.In("temperate", "meadow", "mediterranean", "coast", "cold", "desert").InPlaceOf("Bakery").Size(12f, 12f, 13f).Budget(90000, 16).Walked()
				.Whole("Width", 3, 4, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("works.brewhouse", "Brewhouse", "Copper, mash vats and casks in a tall house with a hoist and a vent on the roof that breathes steam.", Brewhouse)
				.In("temperate", "meadow", "cold", "coast", "mountain").InPlaceOf("Brewhouse").Size(16f, 15f, 15f).Budget(100000, 16).Walked()
				.Whole("Length", 4, 6, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("works.distillery", "Distillery", "Copper stills with swan necks, worm tubs and rows of casks laid down to age.", Distillery)
				.In("cold", "highland", "mountain", "coast", "temperate").Size(16f, 12f, 11f).Budget(80000, 16).Walked()
				.Whole("Stills", 1, 2, 0, "0 lets the seed choose."));
			list.Add(new StructureType("works.still-house", "Alchemist's still house", "A narrow house full of glass: retorts, jars, a small still, books; the smoke is seldom grey.", StillHouse)
				.In("temperate", "elven", "blight", "volcanic", "mediterranean", "swamp").Size(11f, 11f, 15f).Budget(80000, 18).Walked());
			list.Add(new StructureType("works.blubber-works", "Blubber works", "Try pots on hearths of stone along the shore, casks of oil, a flensing bench under a roof of poles.", BlubberWorks)
				.In("coast", "ice", "cold", "tundra").Size(15f, 12f, 7f).Budget(50000)
				.Whole("Pots", 2, 4, 0, "0 lets the seed choose."));
			list.Add(new StructureType("works.fat-pyre", "Fat pyre", "A pot or a trough of burning fat on stones: light and warmth where no tree grows.", FatPyre)
				.In("ice", "cold", "tundra", "coast").InPlaceOf("BlubberPyre").Size(4f, 4f, 4f).Budget(5000)
				.Choice("Form", new[] { "Pot", "Trough" }, -1, "What the fat burns in."));
			list.Add(new StructureType("works.beacon-row", "Row of beacons", "Fires in a row on platforms of rammed earth: one for a few riders, all of them for an army.", BeaconRow)
				.In("steppe", "desert", "mountain", "cold", "arid").InPlaceOf("FivePits").Size(21f, 7f, 4f).Budget(24000).Walked()
				.Whole("Fires", 3, 5, 5, "0 lets the seed choose."));
		}

		private static void Smithy(StructureBuild b)
		{
			int wide = b.Whole("Width");
			const int deep = 3;
			float x = wide, z = deep;
			bool lean = b.Tick("Lean");
			string front = Line(wide, '#', (wide == 3 ? 1 : 1, "WW")), side = b.Chance(0.5f) ? "#o#" : "#s#";
			b.Shell(wide, deep, front, side, null, lean ? "#D#" : "###", b.Is("temperate", "meadow", "mountain", "coast") ? Facing.Stone : Facing.Any, RoofForm.Any, 0f, true);
			// The hearth stands on the back wall, its flue up the outside.
			float hearth = b.Random.Pick(-0.2f, 0.4f) + x - 2.6f;
			b.Against(WorksPart.Forge, 2, -hearth, wide, deep, Plinth, 0.16f);
			b.Chimney(V(hearth, Plinth, -z), 180f, b.Clear(deep) * 0.75f);
			b.Add(WorksPart.Anvil, hearth - 0.3f, Plinth, 0.35f, b.Random.Between(-30f, 30f));
			b.Against(PieceRole.Barrel, 1, -0.9f, wide, deep);
			b.Against(WorksPart.ToolWall, 2, x - 1.3f, wide, deep, Plinth, 0.16f);
			b.Against(WorksPart.Workbench, 2, x - 1.35f, wide, deep, Plinth, 0.18f, Facing.Any, V(0.85f, 1f, 1f));
			b.Against(MarketPart.TradeShelf, 0, -x + 0.95f, wide, deep, Plinth, 0.18f, MarketParts.Of(10));
			b.Goal("the anvil", V(hearth - 1.4f, Plinth, 0.6f), 0.7f);
			b.Sign(10, V(x - 0.6f, 3.1f, z + 0.16f));
			if (!lean)
			{
				b.Add(WorksPart.GrindStone, -x - 1f, 0f, 0.6f, 20f);
				return;
			}
			// A roof on posts at the side: horses are shod there, irons lean on the wall.
			b.Lean(V(-x, 0f, -z), V(-x, 0f, z), Plinth);
			b.Add(WorksPart.GrindStone, -x - 1.2f, 0f, 1.7f, b.Random.Between(-15f, 15f));
			b.Add(PieceRole.Crate, -x - 0.75f, 0f, -2.2f);
			b.Add(MarketPart.MarkerPost, -x - 2.9f, 0f, 3.6f, 0f, Facing.Any, V(1f, 0.85f, 1f));
			b.Add(FarmPart.Trough, x - 0.8f, 0f, z + 1.1f, 0f, Facing.Any, V(0.8f, 1f, 1f));
			b.Goal("the shoeing floor", V(-x - 1.2f, 0f, 0f), 0.7f);
		}

		private static void GreatForge(StructureBuild b)
		{
			int wide = b.Whole("Length");
			const int deep = 4;
			float x = wide, z = deep;
			int door = (wide - 2) / 2;
			string front = Line(wide, '#', (door, "WW"));
			for (int i = 0; i < wide; i++) if (i != door && i != door + 1 && i % 2 == door % 2) front = Line(wide, '#', (door, "WW"), (0, "T"), (wide - 1, "T"));
			b.Shell(wide, deep, front, "#TT#", Line(wide, 'T', (0, "#"), (wide - 1, "#")), "#TT#", Facing.Stone, RoofForm.Gable, 0f, true);
			for (int k = -1; k <= 1; k += 2)
			{
				// A hearth at each end, bellows towards the back, two anvils before it.
				b.Against(WorksPart.Forge, k > 0 ? 1 : 3, k > 0 ? 0.9f : 0.2f, wide, deep, Plinth, 0.16f);
				b.Chimney(V(k * x, Plinth, k > 0 ? -0.9f : 0.2f), k * 90f, b.Clear(deep));
				b.Add(WorksPart.Anvil, k * (x - 2.6f), Plinth, 0.7f, k * 90f + b.Random.Between(-15f, 15f));
				b.Add(WorksPart.Anvil, k * (x - 2.7f), Plinth, -1.1f, k * 90f + b.Random.Between(-15f, 15f));
				b.Against(PieceRole.WeaponRack, 0, k * (x - 1.2f), wide, deep);
			}
			b.Against(WorksPart.ToolWall, 2, 1.5f, wide, deep, Plinth, 0.16f);
			b.Against(WorksPart.Workbench, 2, 1.5f, wide, deep);
			b.Against(WorksPart.Workbench, 2, -1.2f, wide, deep);
			b.Add(WorksPart.OreTub, x - 1f, Plinth, z - 2.4f, 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Add(PieceRole.Barrel, 0.45f, Plinth, 0.1f);
			b.Add(PieceRole.Barrel, -0.35f, Plinth, 0.25f);
			b.Goal("the hearths", V(x - 3.6f, Plinth, -0.2f), 0.8f);
			b.Goal("the far hearth", V(-x + 3.6f, Plinth, -0.2f), 0.8f);
			b.Add(WorksPart.CordWood, -x + 1.7f, 0f, -z - 0.8f, 180f, Facing.Any, V(0.9f, 1.1f, 1f));
			b.Add(WorksPart.GrindStone, x - 1.2f, 0f, z + 1.4f, 80f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.WallLantern, k * 2.4f + (wide % 2 == 0 ? 0f : -1f), 3f, z + 0.16f);
		}

		private static void Foundry(StructureBuild b)
		{
			b.Add(WorksPart.BlastFurnace, 0f, 0f, -3.4f);
			b.Add(WorksPart.PigBed, 0f, 0f, -0.9f, 0f, Facing.Any, V(1.1f, 1f, 1.45f));
			if (b.Tick("Roof")) using (b.At(0f, 0f, 1.3f))
			{
				b.Shed(4, 3, 3.6f, RoofForm.Gable, 0f, Facing.Any, false, true, (side, i) => side == 2);
			}
			// Bellows as big as a cart, driven at the side arch.
			b.Add(WorksPart.GreatBellows, 3.2f, 0f, -3.4f, 270f);
			b.Add(WorksPart.CordWood, -4.6f, 0f, -4.4f, 90f, Facing.Any, V(1f, 1.2f, 1f));
			b.Add(WorksPart.SpoilHeap, 5.6f, 0f, -0.4f, 40f);
			b.Add(WorksPart.SpoilHeap, -5.8f, 0f, 0.4f, 200f, Facing.Any, V(0.9f, 0.8f, 0.9f));
			for (int i = 0; i < 5; i++) b.Add(WorksPart.Rails, 5.9f, 0f, 2.6f + i * 2f - 0.6f);
			b.Add(WorksPart.OreTub, 5.9f, 0.06f, 3f);
			if (b.Chance(0.6f)) b.Add(WorksPart.OreTub, 5.9f, 0.06f, 4.6f);
			b.Add(WorksPart.Anvil, -2.7f, 0f, 1.6f, 60f);
			b.Add(PieceRole.Barrel, -3f, 0f, 3f);
			b.Goal("the casting floor", V(2.4f, 0f, 1.6f), 0.7f);
		}

		private static void BellFoundry(StructureBuild b)
		{
			b.Shed(4, 3, 3.6f, RoofForm.Gable, 0f, Facing.Any, true);
			b.Siding(-4f, -3f, 4f, 3f, 3.6f, false, true, true, true);
			b.Add(WorksPart.BellMould, -0.6f, 0f, -0.3f, b.Random.Between(-20f, 20f));
			b.Add(WorksPart.Hoist, 0.02f - 0.6f, 3.55f, -1.4f, 0f, Facing.Any, V(1f, 0.55f, 0.85f));
			b.Add(WorksPart.Copper, 2.3f, 0f, -1.5f, 0f);
			b.Add(PieceRole.Bell, -3f, 0f, 1.9f, 30f, Facing.Any, V(1f, 1f, 1f));
			b.Add(WorksPart.Workbench, -2.6f, 0f, -2.85f);
			b.Add(WorksPart.ToolWall, -2.6f, 0f, -2.9f);
			b.Add(PieceRole.Crate, 3.3f, 0f, 1.4f, 10f);
			b.Add(WorksPart.OreTub, 1.4f, 0f, 3.9f, 70f);
			b.Goal("the mould", V(-0.3f, 0f, 1.7f), 0.7f);
		}

		private static void CharcoalBurning(StructureBuild b)
		{
			int clamps = b.Whole("Clamps");
			for (int i = 0; i < clamps; i++)
			{
				float size = b.Random.Between(0.85f, 1.05f);
				b.Add(WorksPart.CharcoalClamp, clamps == 1 ? 0f : (i - (clamps - 1) * 0.5f) * 5.9f, 0f, i == 1 ? -1.9f : 0f, b.Random.Between(0f, 360f), Facing.Any, V(size, size * b.Random.Between(0.9f, 1.1f), size));
			}
			float x = clamps == 1 ? 3.6f : clamps * 2.7f;
			b.Add(WorksPart.CordWood, -x + 0.6f, 0f, 4.3f, b.Random.Between(-15f, 15f));
			b.Add(PieceRole.Ladder, 0.5f, 0f, clamps == 3 ? 1.1f : 2.6f, 0f, Facing.Any, V(0.9f, 0.5f, 1.2f));
			b.Add(FarmPart.ChopBlock, -0.3f, 0f, 5f, 60f);
			b.Add(WorksPart.OreTub, x - 0.4f, 0f, 3.6f, 110f);
			if (b.Tick("Hut")) b.Add(CampPart.PoleHut, clamps == 1 ? 4.7f : x - 3.4f, 0f, clamps == 1 ? -1.6f : -6.2f, clamps == 1 ? -60f : -10f);
		}

		private static void LimeKiln(StructureBuild b)
		{
			b.Add(WorksPart.LimeKiln, 0f, 0f, 0f);
			// Stairs up to the kiln's lip behind it, and a landing of planks from where the stone is tipped in.
			b.Steps(V(0f, 0f, -8.4f), 180f, 3.4f, 3.2f);
			for (float top = 3.4f; top > 0.01f; top -= 0.8f) b.Add(PieceRole.StairFill, V(0f, top, -3.3f), 180f, Facing.Any, V(1.6f, Math.Min(1f, top / 0.8f), 1.3f));
			b.Add(PieceRole.Floor, V(0f, 3.43f, -2.55f), 0f, Facing.Board, V(1.62f, 1f, 0.75f));
			b.Add(PieceRole.Barrel, V(1.2f, 3.43f, -2.9f), 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Add(MarketPart.HandCart, 2.9f, 0f, 3.6f, b.Random.Between(100f, 160f));
			b.Add(WorksPart.StoneBlocks, -3.4f, 0f, -0.8f, 80f);
			b.Add(WorksPart.SpoilHeap, -3.6f, 0f, 2.3f, 30f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Add(WorksPart.CordWood, 4f, 0f, -0.6f, 90f, Facing.Any, V(0.8f, 0.8f, 1f));
		}

		private static void Pottery(StructureBuild b)
		{
			bool shed = b.Tick("Shed");
			b.Add(WorksPart.BottleKiln, shed ? 4f : 0f, 0f, -0.6f, 0f);
			float x = shed ? 4f : 0f;
			b.Add(WorksPart.CordWood, x + 0.4f, 0f, -4.4f, 180f, Facing.Any, V(1f, 0.9f, 1f));
			b.Add(MarketPart.HandCart, x + 2.4f, 0f, 3.9f, b.Random.Between(60f, 130f));
			b.Goal("the kiln door", V(x, 0f, 2.9f), 0.8f);
			if (!shed) { b.Add(WorksPart.PotShelf, -3.6f, 0f, 0f, 60f); return; }
			using (b.At(-3.4f, 0f, 0f))
			{
				b.Shed(3, 3, 2.8f, RoofForm.Gable, 0f, Facing.Any, false);
				b.Siding(-3f, -3f, 3f, 3f, 2.8f, false, false, true, true);
				b.Add(WorksPart.PotShelf, -1.6f, 0f, -2.85f);
				b.Add(WorksPart.PotShelf, 0.9f, 0f, -2.85f);
				b.Add(WorksPart.PotShelf, -2.85f, 0f, 0.6f, 90f);
				b.Add(WorksPart.PotterWheel, 0.5f, 0f, -0.3f, 200f);
				b.Add(PieceRole.Stool, 0.4f, 0f, -1.15f);
				b.Add(PieceRole.Barrel, 2.2f, 0f, -2.4f);
				b.Goal("the wheel", V(-0.8f, 0f, 0.2f), 0.7f);
			}
			b.Add(WorksPart.SpoilHeap, -1.2f, 0f, 4.7f, 20f, Facing.Any, V(0.8f, 0.7f, 0.7f));
		}

		private static void BrickYard(StructureBuild b)
		{
			b.Add(WorksPart.BrickClamp, -2f, 0f, -2.6f);
			// Raw bricks dry on edge in low walls with straw laid on them.
			for (int i = 0; i < 3; i++) b.Add(WorksPart.BrickRow, 2.4f, 0f, 1.2f + i * 1.3f);
			b.Add(WorksPart.BrickRow, -1.4f, 0f, 1.2f + b.Random.Range(3) * 1.3f);
			b.Add(PieceRole.LongTable, -4.2f, 0f, 3.4f, 80f);
			b.Add(WorksPart.SpoilHeap, 4.4f, 0f, -2.6f, 100f);
			b.Add(MarketPart.HandCart, 0.2f, 0f, 5.4f, 80f + b.Random.Between(-20f, 20f));
			b.Add(WorksPart.CordWood, -5.6f, 0f, -2.6f, 90f, Facing.Any, V(0.8f, 0.8f, 1f));
		}

		private static void GlassWorks(StructureBuild b)
		{
			b.Shed(5, 5, 3.6f, RoofForm.Hip, 0f, Facing.Any, null, true, (side, i) => side == 0 && (i == 2 || i == 3));
			b.Siding(-5f, -5f, 5f, 5f, 3.6f, false, true, true, true);
			b.Add(WorksPart.GlassFurnace, 0f, 0f, -0.6f, b.Random.Range(6) * 60f);
			b.Add(WorksPart.Workbench, -3.2f, 0f, -4.8f);
			b.Add(MarketPart.TradeShelf, 3.9f, 0f, -4.8f, 0f, MarketParts.Of(11));
			b.Add(MarketPart.TradeShelf, 2.4f, 0f, -4.8f, 0f, MarketParts.Of(11));
			b.Add(PieceRole.Table, -4.8f, 0f, 1.2f, 90f);
			b.Add(PieceRole.Bench, -2.9f, 0f, 1.4f, 250f);
			b.Add(PieceRole.Barrel, 4.2f, 0f, 1f);
			b.Add(PieceRole.Sacks, 4.3f, 0f, 2.6f, 270f);
			b.Add(WorksPart.CordWood, 0f, 0f, -5.8f, 180f, Facing.Any, V(1.2f, 1f, 1f));
			b.Goal("the furnace", V(1.2f, 0f, 2.2f), 0.8f);
		}

		private static void Bakery(StructureBuild b)
		{
			int wide = b.Whole("Width");
			const int deep = 4;
			float x = wide, z = deep;
			string front = Line(wide, 'S', (0, "D"));
			b.Shell(wide, deep, front, "##o#", Line(wide, '#', (0, "o")), "#o##", b.Ground, RoofForm.Any, 0f, null, true, true, Facing.Any);
			b.Against(WorksPart.Oven, 2, 1.3f - x + 2f * x - 2.6f, wide, deep, Plinth, 0.16f);
			float oven = -(1.3f - x + 2f * x - 2.6f);
			b.Chimney(V(oven, Plinth, -z), 180f, b.Clear(deep));
			// The counter runs along the window; bread cools on it and on the shelves.
			b.Add(PieceRole.Counter, x - 1.4f, Plinth, z - 1.6f, 0f);
			b.Add(MarketPart.Goods, x - 1.4f, Plinth + 1.08f, z - 1.25f, 0f, MarketParts.Of(8), V(0.68f, 1f, 0.9f));
			b.Against(MarketPart.TradeShelf, 1, 0.4f, wide, deep, Plinth, 0.18f, MarketParts.Of(8));
			b.Against(MarketPart.TradeShelf, 1, 1.75f, wide, deep, Plinth, 0.18f, MarketParts.Of(8));
			b.Add(PieceRole.LongTable, x - 2.1f, Plinth, -1.5f, 0f, Facing.Any, V(0.8f, 1.05f, 0.85f));
			b.Against(PieceRole.Sacks, 3, 0.2f, wide, deep);
			b.Against(PieceRole.Sacks, 3, 1.5f, wide, deep);
			b.Against(PieceRole.Barrel, 2, x - 0.8f - (2f * x - 1.6f), wide, deep);
			b.Goal("the shop", V(-x + 1.3f, Plinth, 1.6f), 0.6f);
			b.Goal("the oven", V(oven + 0.2f, Plinth, -1.75f), 0.7f);
			b.Closed(V(0f, 1.8f, 0f));
			b.Sign(8, V(-x + 1.85f, 3.1f, z + 0.16f));
			b.Add(PieceRole.Bench, x - 1.2f, 0f, z + 0.35f);
			b.Add(FarmPart.WoodStack, x + 0.35f, 0f, -1.6f, 90f, Facing.Any, V(0.9f, 0.9f, 0.9f));
		}

		private static void Brewhouse(StructureBuild b)
		{
			int wide = b.Whole("Length");
			const int deep = 4;
			float x = wide, z = deep;
			string front = Line(wide, '#', (1, "WW"), (wide - 1, "o"));
			b.Room(V(0f, Plinth, 0f), wide, deep, front, "#oo#", Line(wide, '#', (0, "o"), (wide - 1, "o")), "#oo#", b.Ground, true);
			b.Entries(wide, deep, front);
			b.Storey = 1;
			b.Room(V(0f, Plinth + High, 0f), wide, deep, Line(wide, 'o', (wide - 2, "L")), "#oo#", Line(wide, 'o'), "#oo#", b.Upper, false, false);
			b.Ties(wide, deep, Plinth + 2f * High);
			b.Storey = 2;
			b.Roof(V(0f, Plinth + 2f * High, 0f), wide, deep, RoofForm.Gable, 0f, Facing.Any, true);
			b.Storey = 0;
			b.Add(WorksPart.Hoist, x - 3f, Plinth + 2f * High - 0.3f, z + 0.1f, 0f, Facing.Any, V(1f, 1.3f, 1f));
			float copper = -x + 1.5f;
			b.Add(WorksPart.Copper, copper, Plinth, -z + 1.45f);
			b.Chimney(V(copper, Plinth, -z), 180f, b.Clear(deep), 2);
			b.Add(WorksPart.Vat, copper + 2.7f, Plinth, -z + 1.5f);
			if (wide > 4) b.Add(WorksPart.Vat, copper + 5.2f, Plinth, -z + 1.5f);
			for (int i = 0; i < (wide > 5 ? 3 : 2); i++) b.Against(WorksPart.CaskRack, 1, -1.9f + i * 1.45f + (wide > 5 ? 0f : 1f), wide, deep, Plinth, 0.9f);
			b.Against(PieceRole.Sacks, 3, 1.2f, wide, deep);
			b.Against(PieceRole.Barrel, 3, 0f, wide, deep);
			b.Against(PieceRole.Barrel, 0, x - 2f, wide, deep);
			b.Goal("the copper", V(copper + 1.1f, Plinth, -0.4f), 0.7f);
			b.Goal("the casks", V(x - 2.6f, Plinth, -0.2f), 0.7f);
			b.Add(MarketPart.Cart, x - 1.3f, 0f, z + 4f, b.Random.Between(70f, 110f), Facing.Timber);
			b.Add(PieceRole.Barrel, x - 0.6f, 0f, z + 0.7f);
			b.Add(PieceRole.Barrel, x - 1.3f, 0f, z + 0.75f);
		}

		private static void Distillery(StructureBuild b)
		{
			int stills = b.Whole("Stills"), wide = 3 + stills;
			const int deep = 3;
			float x = wide, z = deep;
			string front = Line(wide, '#', (0, "o"), (wide / 2, "D"));
			b.Shell(wide, deep, front, "#o#", Line(wide, '#', (wide / 2, "o")), "###", Facing.Stone, RoofForm.Gable, 0f, true);
			for (int i = 0; i < stills; i++) b.Against(WorksPart.Still, 2, x - 2f - i * 3.3f, wide, deep, Plinth, 0.95f);
			b.Chimney(V(-x, Plinth, -0.6f), 270f, b.Clear(deep));
			for (int i = 0; i < 3; i++) b.Against(WorksPart.CaskRack, 1, -1.9f + i * 1.45f, wide, deep, Plinth, 0.9f);
			b.Against(PieceRole.Table, 3, 1.2f, wide, deep);
			b.Against(PieceRole.Barrel, 0, 0.9f - x, wide, deep);
			b.Goal("the stills", V(-x + 2.6f, Plinth, 0.4f), 0.7f);
			b.Add(PieceRole.WallLantern, -x + 2f * (wide / 2) + 2.2f, 2.5f, z + 0.16f);
			// Casks lie outside along the wall until there is room.
			for (int i = 0; i < 2; i++) b.Add(WorksPart.CaskRack, x - 0.9f - i * 1.3f, 0f, z + 1f);
			b.Add(WorksPart.CordWood, -x + 1.8f, 0f, -z - 0.8f, 180f, Facing.Any, V(0.9f, 0.9f, 0.9f));
		}

		private static void StillHouse(StructureBuild b)
		{
			const int wide = 3, deep = 3;
			b.Room(V(0f, Plinth, 0f), wide, deep, "oD#", "#o#", "###", "#o#", b.Ground, true);
			b.Entries(wide, deep, "oD#");
			b.Storey = 1;
			b.Room(V(0f, Plinth + High, 0f), wide, deep, "#T#", "#o#", "#o#", "#T#", b.Upper, false, false);
			b.Ties(wide, deep, Plinth + 2f * High);
			b.Storey = 2;
			b.Roof(V(0f, Plinth + 2f * High, 0f), wide, deep, RoofForm.Hip, Math.Max(1.1f, b.Pitch));
			b.Storey = 0;
			b.Against(WorksPart.AlchemyBench, 2, 1.7f, wide, deep);
			b.Add(WorksPart.Still, 0.95f, Plinth, -2f, 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Against(MarketPart.TradeShelf, 3, 1.5f, wide, deep, Plinth, 0.18f, MarketParts.Of(11));
			b.Against(MarketPart.TradeShelf, 1, 0.1f, wide, deep, Plinth, 0.18f, MarketParts.Of(11));
			b.Against(MarketPart.TradeShelf, 1, -1.3f, wide, deep, Plinth, 0.18f, MarketParts.Of(7));
			b.Against(WorksPart.AlchemyBench, 3, -1.2f, wide, deep, Plinth, 0.2f, Facing.Any, V(0.9f, 1f, 1f));
			b.Against(PieceRole.Bookcase, 0, 2.1f, wide, deep);
			b.Goal("the still", V(0.4f, Plinth, -0.4f), 0.7f);
			b.Chimney(V(0.4f, Plinth, -3f), 180f, 3.2f, 2);
			b.Light(MarkKind.Magic, V(0f, 2.3f, -1.4f), 1.1f, new Color32(120, 220, 160, 255));
			b.Sign(11, V(1f, 3.1f, 3.16f));
			b.Add(FarmPart.Bed, 4.1f, 0f, 0f, 90f, Facing.Any, V(0.9f, 1f, 0.8f));
			b.Add(PieceRole.Barrel, 2.5f, 0f, 3.6f);
		}

		private static void BlubberWorks(StructureBuild b)
		{
			int pots = b.Whole("Pots");
			float x = pots * 1.25f;
			for (int i = 0; i < pots; i++) b.Add(WorksPart.TryPot, -x + 1.25f + i * 2.5f, 0f, -1f, b.Random.Between(-12f, 12f));
			// The blanket is cut up on a bench under a roof of poles; oil is casked beside it.
			using (b.At(-1.6f, 0f, 2.9f))
			{
				b.Shed(2, 1, 2.6f, RoofForm.Gable, 0f, Facing.Any, true, false);
				b.Add(WorksPart.Workbench, 0f, 0f, -0.5f);
			}
			for (int i = 0; i < 2; i++) b.Add(WorksPart.CaskRack, 2f + i * 1.5f, 0f, 2.9f, 0f);
			b.Add(PieceRole.Barrel, 4.6f, 0f, 1.2f);
			b.Add(PieceRole.Barrel, 5.2f, 0f, 1.6f);
			b.Add(MarketPart.HandCart, -4.9f, 0f, 2.6f, 200f);
			b.Add(WorksPart.CordWood, -x - 0.9f, 0f, -1.4f, 90f, Facing.Any, V(0.7f, 0.8f, 1f));
		}

		private static void FatPyre(StructureBuild b) => b.Add(WorksPart.FatPyre, 0f, 0f, 0f, b.Random.Between(-20f, 20f), b.Choice("Form") == "Trough" ? Facing.Stone : Facing.Any);

		private static void BeaconRow(StructureBuild b)
		{
			int fires = b.Whole("Fires");
			const float each = 3.6f, high = 0.87f;
			for (int i = 0; i < fires; i++)
			{
				float at = (i - (fires - 1) * 0.5f) * each;
				b.Add(WorksPart.Platform, at, 0f, 0f);
				b.Add(WorksPart.BeaconPit, at, high, -0.15f, 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
				b.Steps(V(at, 0f, 1.2f + StructureBuild.StairRun(0.8f)), 0f, 0.8f, 1f);
				if (i == fires / 2) b.Goal("a fire", V(at, 0.8f, 1f), 0.6f);
			}
			b.Add(WorksPart.CordWood, -(fires * each * 0.5f) + 0.9f, 0f, -2.2f, 180f, Facing.Any, V(0.8f, 0.7f, 0.9f));
		}
	}
}
