using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Houses for small beasts, and for what a farm keeps and makes.</summary>
	internal static partial class FarmTypes
	{
		private static void Keeping(List<StructureType> list)
		{
			list.Add(new StructureType("farm.pigsty", "Pigsty", "A low sty of stone with a roof for every sow, a walled yard, troughs and a gate.", Pigsty)
				.In("temperate", "meadow", "coast", "cold", "mountain", "swamp", "mediterranean").InPlaceOf("Pigsty").Size(15f, 9f, 5f).Budget(60000)
				.Whole("Pens", 1, 3, 0, "Sties side by side. 0 lets the seed choose."));
			list.Add(new StructureType("farm.hen-house", "Hen house", "A coop on legs in a run of woven hurdles, nest boxes under a little roof, a perch and grain.", HenHouse)
				.In("temperate", "meadow", "coast", "swamp", "steppe", "jungle", "cold").InPlaceOf("HenHouse").Size(9f, 9f, 4f).Budget(50000)
				.Whole("Coops", 1, 2, 0, "0 lets the seed choose.").Tick("Run", true, "Hurdles round it."));
			list.Add(new StructureType("farm.dovecote", "Dovecote", "Homes for pigeons: a round tower lined with nest holes, or a house on a post.", Dovecote)
				.In("temperate", "meadow", "mediterranean", "elven", "coast", "desert").InPlaceOf("Dovecote").Size(9f, 10f, 14f).Budget(50000).Walked()
				.Choice("Form", new[] { "Tower", "Post" }, 0, "Which of the two."));
			list.Add(new StructureType("farm.sheepfold", "Sheepfold", "A fold on the hill: walls without mortar or woven hurdles, a gate, a rack of hay and a shelter in a corner.", Sheepfold)
				.In("mountain", "highland", "meadow", "temperate", "cold", "steppe", "coast").InPlaceOf("Sheepfold").Size(18f, 18f, 6f).Budget(80000).Walked()
				.Choice("Walls", new[] { "Drystone", "Hurdles" }, -1, "What the beasts are kept in by.")
				.Choice("Outline", new[] { "Round", "Square" }, -1, "Seen from above.")
				.Tick("Shelter", true, "A roofed corner."));
			list.Add(new StructureType("farm.root-cellar", "Root cellar", "A vault under a hill of turf: barrels, crates of roots, sacks, cool all year.", RootCellar)
				.In("cold", "temperate", "mountain", "steppe", "meadow").Size(8f, 9f, 5f).Budget(20000).Walked());
			list.Add(new StructureType("farm.smoke-house", "Smoke house", "A tight little house with hams and sausages on rods over a smouldering fire; smoke seeps out under the ridge.", SmokeHouse)
				.In("temperate", "cold", "coast", "mountain", "steppe", "meadow").Size(8f, 8f, 9f).Budget(40000, 14).Walked()
				.Tick("Chopping", true, "The wood pile and the block beside it."));
			list.Add(new StructureType("farm.dairy", "Dairy", "Where milk becomes cheese: a press with a stone on its beam, vats, shelves of ripening wheels.", Dairy)
				.In("temperate", "meadow", "mountain", "coast", "cold", "mediterranean").Size(11f, 11f, 10f).Budget(60000, 14).Walked()
				.Whole("Width", 3, 4, 0, "In steps of 2 m. 0 lets the seed choose."));
			list.Add(new StructureType("farm.cider-press", "Cider press", "A ring of stone with a runner that crushes apples, a press and casks under an open roof.", CiderPress)
				.In("temperate", "meadow", "coast", "mediterranean", "elven").Size(14f, 11f, 8f).Budget(50000).Walked());
			list.Add(new StructureType("farm.apiary", "Apiary", "Rows of straw skeps on benches or in a wall with a hole for each, flowers before them.", Apiary)
				.In("temperate", "meadow", "mediterranean", "elven", "coast").InPlaceOf("Apiary").Size(12f, 9f, 4f).Budget(40000)
				.Whole("Rows", 1, 3, 0, "0 lets the seed choose.").Choice("Keep", new[] { "Benches", "Wall" }, -1, "What the skeps stand in."));
			list.Add(new StructureType("farm.beehive-hut", "Stone hut", "A shepherd's hut laid of flat stones without mortar, each course closer until one stone shuts the top.", StoneHut)
				.In("mediterranean", "mountain", "highland", "desert", "coast", "scrub").Size(9f, 10f, 9f).Budget(40000).Walked()
				.Whole("Huts", 1, 2, 0, "A second, smaller one leans on the first. 0 lets the seed choose."));
		}

		private static void Pigsty(StructureBuild b)
		{
			int pens = b.Whole("Pens");
			const float w = 4f;
			for (int i = 0; i < pens; i++)
			{
				float x = (i - (pens - 1) * 0.5f) * w;
				using (b.At(x, 0f, 0f))
				{
					// The sleeping house at the back, low enough to step over almost.
					using (b.At(0f, 0f, -1.9f))
					{
						b.Run(FarmPart.DryWall, V(2f, 0f, -1f), V(-2f, 0f, -1f));
						b.Run(FarmPart.DryWall, V(-2f, 0f, 1f), V(0f, 0f, 1f));
						b.Add(FarmPart.DryPier, 0.36f, 0f, 1f);
						b.Add(FarmPart.DryPier, 1.68f, 0f, 1f);
						b.Run(FarmPart.Plate, V(-2f, 1.28f, 1f), V(2f, 1.28f, 1f));
						b.Run(FarmPart.Plate, V(-2f, 1.28f, -1f), V(2f, 1.28f, -1f));
						b.Add(FarmPart.HayMow, -0.6f, 0f, -0.7f, 0f, Facing.Any, V(1.1f, 0.35f, 0.6f));
					}
					b.Run(FarmPart.DryWall, V(-2f, 0f, 2.6f), V(0.05f, 0f, 2.6f));
					b.Add(FarmPart.BarGate, 1.05f, 0f, 2.6f, 0f, Facing.Any, V(0.86f, 0.85f, 0.86f));
					b.Add(FarmPart.Trough, -1.5f, 0f, 1.2f, 90f, b.Random.Pick(Facing.Stone, Facing.Log), V(0.75f, 0.6f, 0.9f));
				}
			}
			// One roof over all the sleeping houses.
			b.Storey = 1;
			b.Roof(V(0f, 1.27f, -1.9f), pens * 2, 1, RoofForm.Gable, Math.Min(0.8f, b.Pitch), Facing.Any, true, Facing.Board);
			b.Storey = 0;
			for (int i = 0; i <= pens; i++)
			{
				float x = (i - pens * 0.5f) * w;
				b.Run(FarmPart.DryWall, V(x, 0f, 2.6f), V(x, 0f, -2.9f));
				b.Add(FarmPart.DryPier, x, 0f, 2.6f);
				b.Add(FarmPart.DryPier, x, 0f, -2.9f);
			}
			float end = pens * w * 0.5f;
			b.Add(FarmPart.Buckets, end - 1.2f, 0f, 3.6f, 15f);
			if (b.Chance(0.6f)) b.Add(PieceRole.Sacks, -end + 1f, 0f, 3.0f);
		}

		private static void HenHouse(StructureBuild b)
		{
			int coops = b.Whole("Coops");
			for (int i = 0; i < coops; i++) b.Add(FarmPart.Coop, (i - (coops - 1) * 0.5f) * 2.7f, 0f, -1.4f, b.Random.Between(-5f, 5f));
			b.Add(FarmPart.NestBoxes, coops > 1 ? -2.9f : -2.6f, 0f, 1.1f, 90f);
			b.Add(FarmPart.Trough, 1.2f, 0f, 1.9f, b.Random.Between(-10f, 10f), Facing.Board, V(0.6f, 0.45f, 0.65f));
			b.Add(PieceRole.Sacks, coops > 1 ? 2.5f : 2.2f, 0f, -0.2f, 250f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			if (!b.Tick("Run")) return;
			const float r = 3.4f;
			b.Run(FarmPart.Hurdle, V(-r, 0f, r), V(-1.05f, 0f, r));
			b.Run(FarmPart.Hurdle, V(1.05f, 0f, r), V(r, 0f, r));
			b.Run(FarmPart.Hurdle, V(r, 0f, r), V(r, 0f, -r));
			b.Run(FarmPart.Hurdle, V(r, 0f, -r), V(-r, 0f, -r));
			b.Run(FarmPart.Hurdle, V(-r, 0f, -r), V(-r, 0f, r));
			b.Add(FarmPart.BarGate, 0f, 0f, r, 0f, Facing.Any, V(1.03f, 1f, 1f));
		}

		private static void Dovecote(StructureBuild b)
		{
			if (b.Choice("Form") == "Post")
			{
				b.Add(FarmPart.DovePost, 0f, 0f, 0f, b.Random.Range(8) * 45f);
				b.Ring(PieceRole.PathStone, Vector3.zero, 1.3f, 7);
				b.Add(PieceRole.Bench, 0f, 0f, -2.2f);
				b.Goal("the foot of the post", V(0f, 0f, 1.4f));
				return;
			}
			const float r = 3f;
			var floor = V(0f, Plinth, 0f);
			b.RoundRing(V(0f, Plinth, 0f), r, PieceRole.RoundFoot);
			b.Steps(V(0f, 0f, r * 1.06f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.6f);
			b.Door(PieceRole.DoorLeaf, V(-StructureMeasures.DoorWidth * 0.5f, Plinth, r - 0.25f), 0f, 100f);
			b.RoundFloor(floor, r, Facing.Stone);
			b.RoundRing(floor, r, k => k == 0 ? PieceRole.RoundDoor : (Enum)FarmPart.RoundNests);
			b.Storey = 1;
			int upper = b.Random.Range(4);
			b.RoundRing(floor + V(0f, High, 0f), r, k => k % 4 == upper ? PieceRole.RoundSlit : (Enum)FarmPart.RoundNests);
			b.RoundRing(floor + V(0f, High, 0f), r, PieceRole.RoundBand);
			float eaves = Plinth + 2f * High, rise = r * (0.7f + 0.5f * b.Pitch);
			b.Storey = 2;
			b.ConeRoof(V(0f, eaves, 0f), r * 1.16f, rise, Facing.Any, false);
			// The birds come in by the open turret on the point.
			b.Add(FarmPart.DoveLantern, 0f, eaves + rise - 0.55f, 0f, 0f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.ConeRoof(V(0f, eaves + rise + 0.28f, 0f), 1.05f, 1.1f, Facing.Any, false);
			b.Storey = 0;
			// A pole with rungs that turns, to reach every nest.
			b.Add(PieceRole.Ladder, 0f, Plinth, -1.2f, 180f + b.Random.Between(-30f, 30f));
			b.Add(PieceRole.Crate, -1.7f, Plinth, 0.5f, 100f);
			b.Goal("the floor", V(0.5f, Plinth, 0.8f));
		}

		private static void Sheepfold(StructureBuild b)
		{
			bool stone = b.Choice("Walls") == "Drystone", round = b.Choice("Outline") == "Round";
			Enum wall = stone ? FarmPart.DryWall : FarmPart.Hurdle;
			float r;
			if (round)
			{
				int sides = b.Random.Between(9, 13);
				r = 2.06f / (2f * (float)Math.Sin(Math.PI / sides)) * 2f;
				// Two walls to a side; the gate stands where a side is missing.
				float half = 180f / sides, inner = r * (float)Math.Cos(Math.PI / sides);
				for (int i = 1; i < sides; i++) b.Run(wall, On(i * 360f / sides - half, r), On(i * 360f / sides + half, r));
				if (stone) for (int i = 1; i <= sides; i++) b.Add(FarmPart.DryPier, On(i * 360f / sides - half, r), i * 360f / sides - half);
				float gap = r * (float)Math.Sin(Math.PI / sides);
				b.Run(wall, V(-gap, 0f, inner), V(-1.05f, 0f, inner));
				b.Run(wall, V(1.05f, 0f, inner), V(gap, 0f, inner));
				b.Add(FarmPart.BarGate, 0f, 0f, inner, 0f, Facing.Any, V(1.04f, 1f, 1f));
				if (stone) for (int k = -1; k <= 1; k += 2) b.Add(FarmPart.DryPier, k * 1.4f, 0f, inner);
				r = inner;
			}
			else
			{
				r = b.Random.Between(2, 3) * 2f + 1.05f;
				b.Run(wall, V(-r, 0f, r), V(-1.05f, 0f, r));
				b.Run(wall, V(1.05f, 0f, r), V(r, 0f, r));
				b.Run(wall, V(r, 0f, r), V(r, 0f, -r));
				b.Run(wall, V(r, 0f, -r), V(-r, 0f, -r));
				b.Run(wall, V(-r, 0f, -r), V(-r, 0f, r));
				b.Add(FarmPart.BarGate, 0f, 0f, r, 0f, Facing.Any, V(1.04f, 1f, 1f));
				if (stone)
				{
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(FarmPart.DryPier, k * 1.4f, 0f, r);
						b.Add(FarmPart.DryPier, k * r, 0f, r);
						b.Add(FarmPart.DryPier, k * r, 0f, -r);
					}
				}
			}
			if (b.Tick("Shelter"))
			{
				using (b.At(0f, 0f, -r + (round ? 2.2f : 1.4f)))
				{
					b.Shed(2, 1, 2.2f, RoofForm.Gable, Math.Min(0.8f, b.Pitch), Facing.Any, true, false);
					b.Siding(-2f, -1f, 2f, 1f, 2.2f, false, false, true, b.Chance(0.5f));
					b.Add(FarmPart.HayMow, -0.9f, 0f, -0.85f, 0f, Facing.Any, V(0.9f, 0.5f, 0.7f));
				}
			}
			b.Add(FarmPart.HayRack, -r * 0.62f, 0f, 0.6f, 90f);
			b.Add(FarmPart.Trough, r * 0.55f, 0f, 0.9f, 80f);
			b.Goal("the fold", V(0f, 0f, 0.6f), 0.8f);
		}

		private static void RootCellar(StructureBuild b)
		{
			b.Add(FarmPart.Mound, 0f, 0f, 0f);
			b.Add(PieceRole.Shelf, -1.12f, 0.02f, 0.9f, 90f, Facing.Any, V(1f, 0.85f, 0.8f));
			b.Add(PieceRole.Crate, -1.12f, 0.02f, -0.6f, 90f);
			b.Add(PieceRole.Crate, -1.1f, 0.02f, -1.5f, 80f);
			b.Add(PieceRole.Barrel, 0.55f, 0.02f, -2.5f);
			b.Add(PieceRole.Barrel, -0.15f, 0.02f, -2.5f, 8f);
			b.Add(PieceRole.Sacks, -0.9f, 0.02f, -2.5f, 0f, Facing.Any, V(0.7f, 0.8f, 0.8f));
			b.Add(PieceRole.WallLantern, -1.1f, 1.5f, 1.9f, 90f);
			b.Add(FarmPart.WoodStack, -2.9f, 0f, 2.75f, 0f, Facing.Any, V(0.5f, 0.75f, 0.8f));
			b.Goal("the back of the vault", V(0.3f, 0.02f, -1.4f), 0.7f);
		}

		private static void SmokeHouse(StructureBuild b)
		{
			b.Shell(2, 2, b.Chance(0.5f) ? "#D" : "D#", null, null, null, b.Is("temperate", "mountain") ? Facing.Stone : b.Boards(), RoofForm.Gable, Math.Max(1f, b.Pitch), false, false, false);
			for (int i = 0; i < 3; i++)
			{
				b.Add(PieceRole.Truss, -1f, Plinth + High - 0.02f, -1.2f + i * 1.1f);
				b.Add(PieceRole.Truss, 1f, Plinth + High - 0.02f, -1.2f + i * 1.1f);
				if (i < 2) b.Add(FarmPart.Hams, b.Random.Between(-0.6f, 0.6f), Plinth + High - 0.26f, -1.2f + i * 1.1f);
			}
			b.Add(PieceRole.FirePit, -0.7f, Plinth, -1.7f, 0f, Facing.Any, V(0.75f, 0.8f, 0.75f));
			b.Add(PieceRole.Barrel, 1.5f, Plinth, -1.75f);
			b.Goal("the fire", V(0.9f, Plinth, 0.3f), 0.5f);
			b.Storey = 1;
			b.Smoke(V(0f, Plinth + High + 1.6f, 1.9f), 0.7f);
			b.Smoke(V(0f, Plinth + High + 1.6f, -1.9f), 0.7f);
			b.Storey = 0;
			if (!b.Tick("Chopping")) return;
			b.Add(FarmPart.WoodStack, -2.3f, 0f, 0f, 270f);
			b.Add(FarmPart.ChopBlock, 2.9f, 0f, 2.6f, b.Random.Between(0f, 360f), Facing.Any, V(0.8f, 0.8f, 0.8f));
		}

		private static void Dairy(StructureBuild b)
		{
			int wide = b.Whole("Width");
			const int deep = 3;
			float x = wide;
			b.Shell(wide, deep, Line(wide, 'o', (wide / 2, "D")), "#o#", null, "#o#", Facing.Any, RoofForm.Any, 0f, null, true);
			b.Against(FarmPart.CheeseShelf, 2, x - 1.2f, wide, deep);
			b.Against(FarmPart.CheeseShelf, 2, x - 3.3f, wide, deep);
			b.Add(FarmPart.CheesePress, x - 1.5f, Plinth, -2.2f, 200f);
			b.Against(PieceRole.KitchenBench, 1, -0.2f, wide, deep);
			b.Against(PieceRole.Barrel, 3, 0.6f, wide, deep);
			b.Add(WorksPart.Vat, -x + 0.95f, Plinth, 1.9f, 0f, Facing.Any, V(0.6f, 0.75f, 0.6f));
			b.Goal("the dairy", V(0f, Plinth, 0.6f), 0.8f);
			b.Add(FarmPart.Buckets, x * 0.5f + 0.6f, 0f, deep + 0.9f, 10f);
			b.Add(PieceRole.Bench, -x + 1.1f, 0f, deep + 0.3f);
		}

		private static void CiderPress(StructureBuild b)
		{
			using (b.At(-2f, 0f, 0f))
			{
				b.Shed(4, 3, 3f, RoofForm.Hip, 0f, Facing.Any, true);
				b.Add(FarmPart.CiderMill, -1.7f, 0f, 0f, b.Random.Range(8) * 45f, Facing.Any, V(0.72f, 0.9f, 0.72f));
				b.Add(WorksPart.ScrewPress, 2f, 0f, -1.2f);
				b.Goal("the press", V(1.9f, 0f, 0.6f), 0.7f);
			}
			for (int i = 0; i < 3; i++) b.Add(WorksPart.CaskRack, 3.5f, 0f, -2f + i * 1.75f, 90f, Facing.Any, V(0.85f, 0.85f, 0.85f));
			b.Add(FarmPart.OrchardLadder, 0.8f, 0f, 4.1f, b.Random.Between(-30f, 30f));
		}

		private static void Apiary(StructureBuild b)
		{
			int rows = b.Whole("Rows");
			Facing keep = b.Choice("Keep") == "Wall" ? Facing.Stone : b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			for (int i = 0; i < rows; i++)
			{
				float z = 1.6f - i * 2.7f - (3 - rows) * 1.2f;
				if (keep == Facing.Stone)
				{
					b.Add(FarmPart.Skeps, -1.56f, 0f, z, 0f, keep);
					b.Add(FarmPart.Skeps, 1.56f, 0f, z, 0f, keep);
				}
				else
				{
					b.Add(FarmPart.Skeps, (i % 2 == 0 ? -1.5f : -1.2f), 0f, z, b.Random.Between(-3f, 3f), keep);
					b.Add(FarmPart.Skeps, (i % 2 == 0 ? 1.6f : 1.9f), 0f, z, b.Random.Between(-3f, 3f), keep);
				}
				b.Add(MarketPart.Flowers, -1.4f, 0f, z + 1.5f);
				b.Add(MarketPart.Flowers, 1.5f, 0f, z + 1.4f, 180f);
			}
			b.Add(PieceRole.Stool, 3.9f, 0f, 0.4f, 240f);
			b.Add(FarmPart.Buckets, 4.2f, 0f, 1.4f, 70f, Facing.Any, V(0.8f, 0.8f, 0.8f));
		}

		private static void StoneHut(StructureBuild b)
		{
			void Hut(float r, bool door)
			{
				const float tall = 1f;
				b.RoundRing(Vector3.zero, r, k => k == 0 && door ? PieceRole.RoundDoor : (Enum)PieceRole.RoundWall, Facing.Any, tall);
				for (int i = 0; i < 12; i++) b.Add(FarmPart.StoneDome, V(0f, High * tall, 0f), i * 30f, Facing.Any, V(r / 3f, r / 3.6f, r / 3f));
				b.Add(FarmPart.StoneDome, 0f, High * tall + r * 0.81f, 0f, 0f, Facing.Marble);
			}
			float main = b.Random.Between(2.6f, 3f);
			b.RoundFloor(V(0f, 0.1f, 0f), main, Facing.Stone);
			Hut(main, true);
			b.Add(PieceRole.FirePit, 0f, 0.1f, -main + 0.75f, 0f, Facing.Any, V(0.7f, 0.7f, 0.7f));
			b.Add(PieceRole.Bench, -main + 0.62f, 0.1f, 0.1f, 90f);
			b.Add(PieceRole.Sacks, main - 0.7f, 0.1f, -0.4f, 270f, Facing.Any, V(0.8f, 0.8f, 0.8f));
			b.Goal("the hearth", V(0f, 0.1f, 0f));
			b.Closed(V(0.3f, 1.5f, 0.2f));
			if (b.Whole("Huts") > 1) using (b.At(On(b.Random.Pick(110f, 250f), main * 0.55f + 1.6f))) Hut(1.75f, false);
			b.Add(FarmPart.DryPier, 1.5f, 0f, main + 0.6f, 12f, Facing.Any, V(0.8f, 0.45f, 0.8f));
		}
	}
}
