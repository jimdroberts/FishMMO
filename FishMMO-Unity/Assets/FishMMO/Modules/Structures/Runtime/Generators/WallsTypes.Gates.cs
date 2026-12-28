using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Gates that stand by themselves or between two stretches.</summary>
	internal static partial class WallsTypes
	{
		private static void Gates(List<StructureType> list)
		{
			list.Add(new StructureType("wall.gate", "Gateway", "Two dressed piers with a gate between them and a few metres of wall to each side.", Gateway)
				.InPlaceOf("LinearGate").Size(18f, 7f, 6f).Budget(30000).Walked()
				.Choice("Leaves", new[] { "Iron", "Timber", "Field gate" }, -1, "What closes it.")
				.Choice("Beside", new[] { "Mortared wall", "Brick wall", "Drystone wall", "Hedge" }, -1, "What it stands in.")
				.Number("Length", 6f, 16f, 0f, "From end to end. 0 lets the seed choose."));
			list.Add(new StructureType("wall.palisade-gate", "Palisade gate", "A gateway of logs in a palisade, with a roofed guard walk over it.", PalisadeGateway)
				.InPlaceOf("PalisadeGate").Size(14f, 9f, 11f).Budget(40000).Walked()
				.Number("Length", 8f, 12f, 0f, "From end to end. 0 lets the seed choose.")
				.Tick("Guard walk", true, "A platform with a roof over the gate, and a stair up to it."));
			list.Add(new StructureType("wall.town-gate", "Town gate", "A vaulted way through a town's wall under a steep-roofed guard room.", TownGate)
				.Size(16f, 12f, 17f).Budget(80000, 15).Walked()
				.Number("Length", 10f, 14f, 0f, "From end to end. 0 lets the seed choose.")
				.Whole("Storeys", 1, 2, 0, "Rooms over the arch. 0 lets the seed choose."));
			list.Add(new StructureType("wall.moon-gate", "Garden gate", "A roofed gateway in a plastered garden wall.", GardenGate)
				.In("jungle", "temperate", "coast", "forest").Size(16f, 7f, 7f).Budget(50000).Walked()
				.Number("Length", 8f, 14f, 0f, "From end to end. 0 lets the seed choose."));
			list.Add(new StructureType("wall.bone-gate", "Skull gate", "Horned skulls on tall posts beside a way through a fence of ribs.", TuskGate)
				.In("blight", "wasteland", "volcanic", "desert", "cold").Size(16f, 6f, 8f).Budget(50000).Walked()
				.Number("Length", 8f, 14f, 0f, "From end to end. 0 lets the seed choose."));
		}

		private static void Gateway(StructureBuild b)
		{
			float half = b.Number("Length") * 0.5f;
			string leaves = b.Choice("Leaves"), beside = b.Choice("Beside");
			Enum panel = beside == "Mortared wall" ? WallsPart.MortaredWall : beside == "Brick wall" ? WallsPart.BrickWall : beside == "Drystone wall" ? WallsPart.DrystoneWall : WallsPart.Hedge;
			Enum end = beside == "Mortared wall" ? WallsPart.MortaredPier : beside == "Brick wall" ? WallsPart.BrickPier : beside == "Drystone wall" ? WallsPart.DrystoneCheek : WallsPart.HedgePost;
			const float gate = 1.86f, hinge = 0.47f;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(WallsPart.GatePier, k * gate, 0f, 0f);
				b.Run(panel, new Vector3(k < 0 ? -half : gate, 0f, 0f), new Vector3(k < 0 ? -gate : half, 0f, 0f));
				b.Add(end, k * half, 0f, 0f);
			}
			Enum leaf = leaves == "Iron" ? WallsPart.IronGateLeaf : leaves == "Timber" ? WallsPart.TownGateLeaf : WallsPart.FieldGateLeaf;
			var scale = new Vector3(leaves == "Iron" ? 1.03f : 0.985f, leaves == "Timber" ? 0.8f : 1f, 1f);
			b.Door(leaf, new Vector3(-gate + hinge, 0f, 0f), 0f, 95f, scale);
			b.Door(leaf, new Vector3(gate - hinge, 0f, 0f), 180f, -95f, scale);
			b.Goal("inside", new Vector3(0f, 0f, -2f));
		}

		private static void PalisadeGateway(StructureBuild b)
		{
			float half = b.Number("Length") * 0.5f;
			bool guard = b.Tick("Guard walk");
			for (int k = -1; k <= 1; k += 2)
			{
				b.Run(WallsPart.Palisade, new Vector3(k < 0 ? -half : 2f, 0f, 0f), new Vector3(k < 0 ? -2f : half, 0f, 0f));
				b.Add(WallsPart.PalisadePost, k * half, 0f, 0f);
				b.Add(PieceRole.Torch, k * 1.62f, 1.9f, 0.24f);
			}
			b.Add(WallsPart.PalisadeGate, 0f, 0f, 0f);
			b.Door(WallsPart.PalisadeGateLeaf, new Vector3(-1.38f, 0f, 0f), 0f, 95f);
			b.Door(WallsPart.PalisadeGateLeaf, new Vector3(1.38f, 0f, 0f), 180f, -95f);
			b.Goal("inside the gate", new Vector3(0f, 0f, -4.4f));
			if (!guard) return;
			// Behind the gate a platform on posts, high enough to ride under.
			const float walk = High;
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < 2; i++) b.Add(PieceRole.DeckPost, new Vector3(side * 1.86f, 0f, -0.5f - i * 1.7f), 180f, Facing.Any, new Vector3(1.2f, (walk - 0.3f) / 2.62f, 1.2f));
			}
			b.Storey = 1;
			b.Cells(PieceRole.Floor, -2f, -2.35f, 2, 1, walk, Facing.Board);
			for (int i = 0; i < 2; i++)
			{
				b.Add(PieceRole.DeckRail, new Vector3(-1f + 2f * i, walk, -2.28f), 180f);
				b.Add(PieceRole.WallLookout, new Vector3(-1f + 2f * i, walk, -0.32f), 0f, Facing.Board);
			}
			b.Add(PieceRole.DeckRail, new Vector3(-1.93f, walk, -1.35f), 270f);
			for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.DeckPost, new Vector3(side * 1.85f, walk, -2.2f), 180f, Facing.Any, new Vector3(1f, High / 2.62f, 1f));
			b.Storey = 2;
			b.Roof(new Vector3(0f, walk + High, -1.32f), 2, 1, RoofForm.Hip, 1f, b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle);
			b.Storey = 0;
			// The stair climbs along the palisade to its side.
			b.Add(PieceRole.StairOpen, new Vector3(6f, 0f, -1.35f), 90f);
			b.Street(new Vector3(7.2f, 0f, -1.4f));
			b.Goal("the guard walk", new Vector3(0f, walk, -1.35f));
		}

		private static void TownGate(StructureBuild b)
		{
			float half = b.Number("Length") * 0.5f;
			int storeys = b.Whole("Storeys");
			CurtainLeg(b, half, 1, false, false, false, true, true, false);
			TownDoors(b, "inside the gate");
			float top = WalkHeight(1);
			// Battlements to both sides of the guard room.
			b.Storey = 1;
			for (int k = -1; k <= 1; k += 2) b.Run(PieceRole.Battlement, new Vector3(k < 0 ? -half : 2.2f, top, 0.76f), new Vector3(k < 0 ? -2.2f : half, top, 0.76f));
			// The room stands on corbels over the wall's two faces.
			for (int side = 0; side < 2; side++) for (int i = 0; i < 2; i++) b.Add(WallsPart.CurtainCorbels, StructureMath.Turn(new Vector3(-1f + 2f * i, top, 0f), side * 180f), side * 180f);
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = 1 + i;
				Vector3 floor = new Vector3(0f, top + i * High, 0f);
				if (i > 0) b.Cells(PieceRole.Floor, -2f, -1.4f, 2, 1, floor.y, Facing.Board);
				Facing walls = i == 0 && storeys == 2 ? Facing.Stone : Facing.Timber;
				b.Walls(floor + new Vector3(-2f, 0f, 1.4f), floor + new Vector3(2f, 0f, 1.4f), i == 0 ? "ss" : "oo", walls);
				b.Walls(floor + new Vector3(2f, 0f, 1.4f), floor + new Vector3(2f, 0f, -1.4f), i == 0 ? "D" : "#", walls);
				b.Walls(floor + new Vector3(2f, 0f, -1.4f), floor + new Vector3(-2f, 0f, -1.4f), "oo", walls);
				b.Walls(floor + new Vector3(-2f, 0f, -1.4f), floor + new Vector3(-2f, 0f, 1.4f), i == 0 ? "D" : "#", walls);
				for (int k = 0; k < 4; k++) b.Add(PieceRole.CornerPost, floor + new Vector3(k < 2 ? 2f : -2f, 0f, k == 0 || k == 3 ? 1.4f : -1.4f), k * 90f, walls);
			}
			b.Storey = 1 + storeys;
			float eaves = top + storeys * High;
			b.Cells(PieceRole.Ceiling, -2f, -1f, 2, 1, eaves);
			using (b.At(new Vector3(0f, eaves, 0f))) b.Roof(Vector3.zero, 2, 2, RoofForm.Hip, Math.Max(1.2f, b.Pitch), b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle);
			b.Storey = 0;
			b.Goal("inside the gate", new Vector3(0f, 0f, -3f));
			b.Add(PieceRole.Banner, new Vector3(0f, top + High - 0.3f, 1.62f), 0f);
		}

		private static void GardenGate(StructureBuild b)
		{
			float half = b.Number("Length") * 0.5f;
			const float gate = 1.75f;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Run(WallsPart.RoofedWall, new Vector3(k < 0 ? -half : gate, 0f, 0f), new Vector3(k < 0 ? -gate : half, 0f, 0f));
				b.Add(WallsPart.RoofedPost, k * half, 0f, 0f);
				for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.DeckPost, new Vector3(k * 1.72f, 0f, side * 0.85f), side > 0 ? 0f : 180f, Facing.Any, new Vector3(1.4f, 1.25f, 1.2f));
				b.Add(PieceRole.WallLantern, new Vector3(k * 1.72f, 2.35f, 1.0f), 0f);
			}
			b.Door(WallsPart.TownGateLeaf, new Vector3(-1.45f, 0f, 0f), 0f, 95f, new Vector3(1.04f, 0.92f, 1f));
			b.Door(WallsPart.TownGateLeaf, new Vector3(1.45f, 0f, 0f), 180f, -95f, new Vector3(1.04f, 0.92f, 1f));
			b.Storey = 1;
			b.Roof(new Vector3(0f, 3.3f, 0f), 2, 1, RoofForm.Gable, 0.9f, Facing.Shingle, true, Facing.Timber);
			b.Storey = 0;
			b.Goal("the garden", new Vector3(0f, 0f, -2.4f));
		}

		private static void TuskGate(StructureBuild b)
		{
			float half = b.Number("Length") * 0.5f;
			const float gate = 1.8f;
			for (int k = -1; k <= 1; k += 2)
			{
				b.Run(WallsPart.BoneFence, new Vector3(k < 0 ? -half : gate, 0f, 0f), new Vector3(k < 0 ? -gate : half, 0f, 0f));
				b.Add(WallsPart.BonePost, k * half, 0f, 0f);
				b.Add(WallsPart.BonePost, new Vector3(k * gate, 0f, 0f), 0f, Facing.Any, new Vector3(1.5f, 1.55f, 1.5f));
				b.Add(PieceRole.Brazier, k * 2.6f, 0f, 1.5f);
			}
			b.Goal("behind the gate", new Vector3(0f, 0f, -2f));
		}
	}
}
