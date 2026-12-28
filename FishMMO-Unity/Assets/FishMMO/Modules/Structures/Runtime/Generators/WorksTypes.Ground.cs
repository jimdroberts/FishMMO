using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Timber and stone, what is dug, and where it is stored.</summary>
	internal static partial class WorksTypes
	{
		private static void Ground(List<StructureType> list)
		{
			list.Add(new StructureType("works.saw-pit", "Saw pit", "A log over a pit: one stands on it, one stands in the sawdust, and by evening there are planks.", SawPit)
				.In("temperate", "cold", "forest", "coast", "mountain", "jungle").InPlaceOf("SawPit").Size(12f, 10f, 5f).Budget(26000)
				.Tick("Roof", false, "A roof on posts over the pit."));
			list.Add(new StructureType("works.timber-yard", "Timber yard", "Planks stacked with sticks between them to season, logs waiting behind.", TimberYard)
				.In("temperate", "cold", "forest", "coast", "mountain").InPlaceOf("PlankStack").Size(14f, 10f, 5f).Budget(26000)
				.Whole("Stacks", 1, 4, 0, "0 lets the seed choose."));
			list.Add(new StructureType("works.quarry", "Quarry", "A cut face of rock in steps, squared blocks, and a crane with a wheel people walk in.", Quarry)
				.In("mountain", "mediterranean", "temperate", "desert", "highland", "volcanic").Size(16f, 14f, 8f).Budget(60000)
				.Whole("Face", 4, 7, 0, "Lengths of 2 m of cut rock. 0 lets the seed choose.").Tick("Crane", true, "The tread wheel crane."));
			list.Add(new StructureType("works.mason-yard", "Stone mason's yard", "Half carved stones on their benches in a lodge open to the light, blocks in the yard.", MasonYard)
				.In("temperate", "mountain", "mediterranean", "desert", "highland").Size(14f, 13f, 7f).Budget(60000, 14).Walked());
			list.Add(new StructureType("works.mine", "Mine", "A timbered way into the hill, rails, tubs and a heap that grows a little every day.", Mine)
				.In("mountain", "cold", "volcanic", "temperate", "desert", "blight", "highland").Size(16f, 21f, 6f).Budget(50000).Walked()
				.Whole("Rails", 2, 5, 0, "Lengths of 2 m before the mouth. 0 lets the seed choose.").Tick("Shed", true, "A tool shed beside the mouth."));
			list.Add(new StructureType("works.mine-shaft", "Mine shaft", "A deep shaft under a roof; a horse walks its round and the bucket comes up.", MineShaft)
				.In("mountain", "temperate", "cold", "steppe", "highland").Size(18f, 14f, 9f).Budget(50000).Walked());
			list.Add(new StructureType("works.stamp-mill", "Stamp mill", "Iron-shod timbers fall on the ore all day; a wheel in the race lifts them.", StampMill)
				.In("mountain", "temperate", "cold", "highland", "volcanic").Size(14f, 13f, 8f).Budget(70000, 14).Walked());
			list.Add(new StructureType("works.qanat-shaft", "Channel shafts", "Rings of thrown-up earth in a line across the dry land, a windlass over one: far below runs water.", QanatShaft)
				.In("desert", "steppe", "arid", "mediterranean").InPlaceOf("QanatShaft").Size(20f, 7f, 4f).Budget(16000)
				.Whole("Shafts", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("works.qanat-gallery", "Water gallery", "The vault where an underground channel comes to the light, a ledge to walk on beside the cool water.", QanatGallery)
				.In("desert", "steppe", "arid", "mediterranean").InPlaceOf("QanatGallery").Size(10f, 13f, 5f).Budget(24000).Walked());
			list.Add(new StructureType("works.warehouse", "Warehouse", "Wide doors, a loft with a hoist in the gable, crates and casks to the ties.", Warehouse)
				.In("temperate", "coast", "mediterranean", "cold", "desert", "jungle").InPlaceOf("Warehouse").Size(15f, 20f, 15f).Budget(120000, 17).Walked()
				.Whole("Depth", 5, 7, 0, "In steps of 2 m. 0 lets the seed choose.").Whole("Floors", 1, 2, 0, "0 lets the seed choose."));
		}

		private static void SawPit(StructureBuild b)
		{
			b.Add(WorksPart.SawPit, 0f, 0f, 0f);
			b.Lower(-2.02f, -0.62f, 2.02f, 0.62f, 1.75f);
			if (b.Tick("Roof")) b.Shed(4, 2, 3.4f, RoofForm.Gable, 0f, Facing.Any, true, true, (side, i) => side % 2 == 0);
			b.Add(FarmPart.LogStack, 0.2f, 0f, -3.4f, b.Random.Between(-6f, 6f));
			b.Add(WorksPart.PlankStack, -0.6f, 0f, 3.2f, b.Random.Between(-8f, 8f));
			b.Add(WorksPart.SawHorse, 3.6f, 0f, 2.8f, b.Random.Between(0f, 90f));
			b.Add(FarmPart.ChopBlock, -4.2f, 0f, b.Random.Between(-0.8f, 0.8f), 30f);
		}

		private static void TimberYard(StructureBuild b)
		{
			int stacks = b.Whole("Stacks");
			for (int i = 0; i < stacks; i++)
			{
				b.Add(WorksPart.PlankStack, (i % 2 == 0 ? -1f : 1f) * (stacks == 1 ? 0f : 2.2f), 0f, i / 2 * -1.9f + 1f, b.Random.Between(-4f, 4f), Facing.Any, V(1f, b.Random.Between(0.85f, 1.15f), 1f));
			}
			if (stacks == 1) return;
			b.Add(FarmPart.LogStack, -2f, 0f, -3.3f, b.Random.Between(-4f, 4f));
			if (stacks > 2) b.Add(FarmPart.LogStack, 2.4f, 0f, -3.4f, b.Random.Between(-4f, 4f));
			b.Add(WorksPart.SawHorse, 4.9f, 0f, 2.2f, 60f);
			if (b.Chance(0.6f)) b.Add(MarketPart.Wagon, 0.4f, 0f, 3.4f, b.Random.Between(80f, 100f));
		}

		private static void Quarry(StructureBuild b)
		{
			int face = b.Whole("Face");
			// The face bends round the floor of the quarry.
			float x = face - 2f;
			b.Run(WorksPart.RockFace, V(x, 0f, -4f), V(-x, 0f, -4f), 2f);
			b.Run(WorksPart.RockFace, V(-x - 0.9f, 0f, -4.5f), V(-x - 0.9f, 0f, -0.5f), 2f);
			b.Add(WorksPart.SpoilHeap, x + 0.9f, 0f, -3.8f, 90f, Facing.Any, V(1.1f, 1.2f, 1.1f));
			if (b.Tick("Crane")) b.Add(WorksPart.Crane, 0.2f, 0f, 0.6f, b.Random.Between(30f, 60f));
			b.Add(WorksPart.StoneBlocks, x - 0.8f, 0f, 3.4f, b.Random.Between(-20f, 20f));
			b.Add(WorksPart.StoneBlocks, -x + 0.6f, 0f, 1f, 80f + b.Random.Between(-20f, 20f));
			b.Add(WorksPart.Banker, -x + 0.9f, 0f, 3.6f, 30f);
			b.Add(PieceRole.Ladder, -0.9f, 0f, -2.55f, 180f, Facing.Any, V(1f, 0.38f, 0.9f));
			b.Add(MarketPart.Sled, x + 0.6f, 0f, 0.4f, b.Random.Between(-20f, 20f));
		}

		private static void MasonYard(StructureBuild b)
		{
			using (b.At(0f, 0f, -1.8f))
			{
				b.Shed(5, 2, 2.9f, RoofForm.Gable);
				b.Siding(-5f, -2f, 5f, 2f, 2.9f, false, false, true, true);
				for (int i = 0; i < 3; i++) b.Add(WorksPart.Banker, -3f + i * 2.7f, 0f, -0.3f, b.Random.Between(-15f, 15f));
				b.Add(WorksPart.ToolWall, -1.4f, 0f, -1.88f);
				b.Add(PieceRole.Crate, 4.2f, 0f, -1.2f, 8f);
				b.Goal("the benches", V(1f, 0f, 1.1f), 0.6f);
			}
			b.Add(WorksPart.StoneBlocks, -3.4f, 0f, 2.6f, b.Random.Between(-20f, 20f));
			b.Add(WorksPart.StoneBlocks, 3.6f, 0f, 3.4f, 70f);
			b.Add(MarketPart.Milestone, 0.9f, 0f, 2.6f, b.Random.Between(-30f, 30f));
			b.Add(PieceRole.StepBlock, -0.8f, 0f, 3.6f, 12f, Facing.Stone, V(0.6f, 1f, 0.7f));
			b.Add(MarketPart.HandCart, 5.6f, 0f, 0.8f, 10f);
			b.Add(WorksPart.SpoilHeap, -5.4f, 0f, 1.2f, 100f, Facing.Any, V(0.7f, 0.6f, 0.7f));
		}

		private static void Mine(StructureBuild b)
		{
			int rails = b.Whole("Rails");
			b.Add(WorksPart.MineMouth, 0f, 0f, -4f);
			for (int i = -2; i < rails; i++) b.Add(WorksPart.Rails, 0f, 0.03f, -3f + i * 2f);
			b.Add(WorksPart.OreTub, 0f, 0.1f, -1.2f + b.Random.Between(0f, 1.6f));
			if (rails > 2) b.Add(WorksPart.OreTub, 0f, 0.1f, -4.6f + rails * 2f);
			b.Add(PieceRole.WallLantern, 1.75f, 2.05f, -3.95f);
			b.Goal("the way in", V(0f, 0f, -4.9f), 0.7f);
			b.Add(WorksPart.SpoilHeap, 3.4f, 0f, rails * 1.2f + 0.4f, 60f, Facing.Any, V(1.2f, 1.3f, 1.2f));
			b.Add(FarmPart.LogStack, 4.6f, 0f, -2.4f, 90f, Facing.Any, V(0.8f, 0.7f, 0.8f));
			if (!b.Tick("Shed"))
			{
				b.Add(PieceRole.Crate, -2.2f, 0f, -2.7f, 12f);
				b.Add(PieceRole.Barrel, -2.9f, 0f, -2.5f);
				return;
			}
			using (b.At(-4.4f, 0f, -1.2f, 60f))
			{
				b.Shed(2, 1, 2.5f, RoofForm.Gable, 0f, Facing.Any, true, false);
				b.Siding(-2f, -1f, 2f, 1f, 2.5f, false, true, true, true);
				b.Add(WorksPart.ToolWall, -0.8f, 0f, -0.9f, 0f, Facing.Any, V(1f, 0.95f, 1f));
				b.Add(PieceRole.Barrel, 1.4f, 0f, -0.4f);
				b.Add(PieceRole.Crate, 0.6f, 0f, -0.45f, 5f);
			}
		}

		private static void MineShaft(StructureBuild b)
		{
			using (b.At(-3.4f, 0f, 0f))
			{
				b.Add(WorksPart.ShaftMouth, 0f, 0f, 0f, b.Random.Range(8) * 45f);
				b.Add(WorksPart.Windlass, 0f, 0.38f, 0f, 90f);
				b.Shed(3, 3, 3.4f, RoofForm.Hip, 1.1f);
				b.Goal("the shaft", V(2.3f, 0f, 0.3f), 0.6f);
			}
			b.Add(WorksPart.HorseGin, 4.2f, 0f, 0f, 0f);
			b.Add(WorksPart.SpoilHeap, -2.8f, 0f, -4.6f, 10f, Facing.Any, V(1.2f, 1.3f, 1.2f));
			b.Add(WorksPart.OreTub, -4.4f, 0f, 4.1f, 80f);
			b.Add(PieceRole.Barrel, -1f, 0f, 3.8f);
		}

		private static void StampMill(StructureBuild b)
		{
			b.Shed(3, 3, 3.6f, RoofForm.Gable, 0f, Facing.Any, true, false);
			b.Siding(-3f, -3f, 3f, 3f, 3.6f, false, false, true, true);
			b.Add(WorksPart.StampMill, 0.2f, 0f, -1.4f);
			b.Add(PieceRole.Barrel, -2.4f, 0f, 1.2f);
			b.Add(WorksPart.OreTub, -2f, 0f, 3.8f, 30f);
			b.Goal("the stamps", V(0f, 0f, 0.4f), 0.6f);
			RaceAlongZ(b, 4.6f, -5f, 5f);
			b.Turning(WorksPart.WaterWheel, V(4.6f, 1.15f, -1.4f), 0f, V(1f, 0f, 0f), 26f);
			b.Add(WorksPart.SpoilHeap, -4.6f, 0f, -0.4f, 80f, Facing.Any, V(1f, 0.9f, 1f));
		}

		private static void QanatShaft(StructureBuild b)
		{
			int shafts = b.Whole("Shafts");
			for (int i = 0; i < shafts; i++)
			{
				float at = (i - (shafts - 1) * 0.5f) * 6f, off = shafts == 1 ? 0f : b.Random.Between(-0.4f, 0.4f);
				b.Add(WorksPart.ShaftMouth, at, 0f, off, b.Random.Between(0f, 360f));
				if (i != 0) continue;
				b.Add(WorksPart.Windlass, at, 0.38f, off, b.Random.Between(-20f, 20f));
				b.Add(FarmPart.Buckets, at + 1.2f, 0f, off + 2.4f, 40f);
				b.Add(PieceRole.Sacks, at - 2f, 0f, off + 1.8f, 130f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			}
		}

		private static void QanatGallery(StructureBuild b)
		{
			b.Add(WorksPart.Gallery, 0f, 0f, -1.4f);
			b.Lower(-0.44f, -6f, 0.44f, 0.62f, 0.5f);
			// Past the vault the water stands in a basin people fill their jars at.
			b.Add(FarmPart.Trough, 0f, 0f, 1.6f, 0f, Facing.Stone, V(1.4f, 0.8f, 1.2f));
			b.Add(WorksPart.ShaftMouth, 0f, 3.05f, -4f, 0f, Facing.Any, V(0.6f, 0.6f, 0.6f));
			b.Add(FarmPart.Buckets, 1.9f, 0f, 1.7f, 20f);
			b.Add(PieceRole.Bench, -2.8f, 0f, 0.1f, 20f, Facing.Stone);
			b.Goal("the vault", V(0.8f, 0.02f, -3.6f), 0.5f);
		}

		private static void Warehouse(StructureBuild b)
		{
			int deep = b.Whole("Depth"), floors = b.Whole("Floors");
			const int wide = 5;
			const float x = wide;
			float z = deep, side0 = -z;
			string side = Line(deep, '#');
			for (int i = 1; i < deep; i += 2) side = side.Substring(0, i) + "o" + side.Substring(i + 1);
			const string front = "#WW##";
			b.Room(V(0f, Plinth, 0f), wide, deep, front, side, "#o#o#", side, b.Ground, true, true, false);
			b.Entries(wide, deep, front);
			for (int f = 1; f < floors; f++)
			{
				b.Storey = f;
				b.Room(V(0f, Plinth + f * High, 0f), wide, deep, "o#L#o", side, "#o#o#", side, b.Upper, false, false);
			}
			float top = Plinth + floors * High;
			b.Ties(wide, deep, top);
			b.Storey = floors;
			b.Roof(V(0f, top, 0f), wide, deep, RoofForm.Gable, 0f, Facing.Any, false);
			b.Storey = 0;
			b.Add(WorksPart.Hoist, 0f, floors > 1 ? top - 0.15f : top + 0.6f, z + 0.12f, 0f, Facing.Any, V(1f, floors > 1 ? 1.2f : 0.9f, 1.1f));
			// Goods stand along both walls, a cart's way between them.
			for (int k = 0; k < 2; k++)
			{
				float at = side0 + 1.3f;
				while (at < z - 1.6f)
				{
					float wall = k == 0 ? x - 1.1f : -x + 1.1f, yaw = k == 0 ? 270f : 90f;
					switch (b.Random.Range(5))
					{
						case 0: b.Add(WorksPart.CaskRack, wall - 0.1f * (k == 0 ? -1f : 1f), Plinth, at, yaw); at += 1.55f; break;
						case 1: b.Add(PieceRole.Sacks, wall, Plinth, at, yaw); at += 1.5f; break;
						case 2: b.Add(WorksPart.PlankStack, k == 0 ? x - 0.85f : -x + 0.85f, Plinth, at + 0.7f, 90f, Facing.Any, V(0.85f, 0.7f, 0.9f)); at += 3.4f; break;
						default: b.Add(WorksPart.CrateStack, wall, Plinth, at + 0.2f, yaw + b.Random.Between(-6f, 6f)); at += 2.5f; break;
					}
				}
			}
			b.Goal("the back", V(0f, Plinth, side0 + 1.2f), 0.8f);
			b.Add(PieceRole.WallLantern, -x + 0.95f, 2.7f, z + 0.16f);
			b.Add(PieceRole.WallLantern, 1.55f, 2.7f, z + 0.16f);
			b.Add(WorksPart.CrateStack, x - 1.4f, 0f, z + 0.95f, b.Random.Between(-5f, 5f));
			if (b.Chance(0.6f)) b.Add(MarketPart.Wagon, -x + 0.9f, 0f, z + 2.6f, 90f + b.Random.Between(-8f, 8f), b.Random.Pick(Facing.Any, Facing.Cloth));
		}
	}
}
