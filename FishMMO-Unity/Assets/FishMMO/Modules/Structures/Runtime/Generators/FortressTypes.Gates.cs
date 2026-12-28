using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>The ways in. The outside is +z; a wall meets them on the line z = 0.</summary>
	internal static partial class FortressTypes
	{
		private static void Gates(List<StructureType> list)
		{
			list.Add(new StructureType("fort.portcullis", "Portcullis", "An arch with grooves in its piers and a lattice of iron and oak hanging in them.", PortcullisGate)
				.InPlaceOf("Portcullis")
				.Choice("Lattice", new[] { "Down", "Half up", "Raised" }, -1, "How far it is drawn up.")
				.Number("Walls", 0f, 8f, 0f, "Metres of wall on both sides of it. 0 stands alone.")
				.Size(23f, 4.5f, 7.5f).Budget(40000).Walked());
			list.Add(new StructureType("fort.drawbridge", "Drawbridge", "A bridge on chains over a ditch, before an arch with a portcullis.", Drawbridge)
				.Choice("Ditch", new[] { "Water", "Dry" }, -1, "What lies under it.")
				.Tick("Portcullis open", true, "The lattice is drawn up.")
				.Size(15f, 13f, 7.5f).Budget(50000).Walked());
			list.Add(new StructureType("fort.gatehouse-small", "Small gatehouse", "One stout block over the road: a passage with doors and a lattice, the guard's stair beside it, a chamber above.", SmallGatehouse)
				.Choice("Top", new[] { "Battlements", "Hipped roof" }, -1, "What stands on it.")
				.Tick("Furnished", true, "What the guard needs.")
				.Size(16f, 12f, 17f).Budget(110000, 16).Walked());
			list.Add(new StructureType("fort.gatehouse", "Gatehouse", "Two round towers with the road between them, and a chamber over the passage to work the portcullis from.", b => TwinGatehouse(b, false, b.Tick("Wall doors")))
				.InPlaceOf("Gatehouse")
				.Choice("Top", new[] { "Battlements", "Pointed roofs" }, -1, "What stands on the towers.")
				.Tick("Wall doors", false, "Doors to the walks of the walls beside it: two storeys high, on the line through the middle of the towers.")
				.Size(24f, 20f, 27f).Budget(170000, 16).Walked());
			list.Add(new StructureType("fort.barbican", "Barbican", "A gatehouse with a walled yard before it and a second gate: whoever breaks the first stands in a trap.", b => TwinGatehouse(b, true, false))
				.Choice("Top", new[] { "Battlements", "Pointed roofs" }, -1, "What stands on the towers.")
				.Size(24f, 36f, 27f).Budget(240000, 16).Walked());
		}

		private static void PortcullisGate(StructureBuild b)
		{
			string lattice = b.Choice("Lattice");
			b.Add(FortressPart.GrooveGate, Vector3.zero);
			b.Add(FortressPart.Portcullis, V(0f, lattice == "Down" ? 0.02f : lattice == "Half up" ? 1.25f : 2.62f, 0f));
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, k * 1.95f, 1.9f, 0.8f);
			float wall = b.Number("Walls");
			if (wall > 1.5f)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					float from = k * 2.47f, to = k * (2.47f + wall);
					b.Run(WallsPart.MortaredWall, V(from, 0f, 0f), V(to, 0f, 0f), 2f);
					b.Add(WallsPart.MortaredPier, to, 0f, 0f);
				}
			}
			b.Goal("before the gate", V(0f, 0f, 2.4f));
			if (lattice == "Raised") b.Goal("behind the gate", V(0f, 0f, -2.4f));
			b.Street(V(0f, 0f, 4f));
			if (lattice != "Raised") b.Street(V(0f, 0f, -4f));
			else b.Goal("under it", V(0f, 0f, 0f));
		}

		private static void Drawbridge(StructureBuild b)
		{
			const float half = 6f, wide = 5f;
			bool wet = b.Choice("Ditch") == "Water", open = b.Tick("Portcullis open");
			// The ditch runs across between two walls, the castle on the −z side.
			b.Lower(-half, 0f, half, wide, wet ? 2.4f : 2.8f);
			if (wet) b.Water(-0.9f);
			b.Run(WallsPart.CurtainWall, V(-half, -High, -1f), V(half, -High, -1f));
			b.Run(WallsPart.CurtainWalk, V(-half, 0.02f, -1f), V(half, 0.02f, -1f));
			b.Run(WallsPart.CurtainWall, V(half, -High, wide + 1f), V(-half, -High, wide + 1f));
			b.Run(WallsPart.CurtainWalk, V(half, 0.02f, wide + 1f), V(-half, 0.02f, wide + 1f));
			b.Add(FortressPart.GrooveGate, 0f, 0.02f, -0.86f);
			b.Add(FortressPart.Portcullis, 0f, open ? 2.64f : 0.04f, -0.86f);
			b.Add(FortressPart.DrawbridgeDeck, 0f, 0.06f, 0f);
			b.Add(FortressPart.DrawbridgeChain, 0f, 0.06f, 0f);
			for (int k = -1; k <= 1; k += 2)
			{
				b.Run(PieceRole.Battlement, V(k > 0 ? 2.65f : -half, 0.02f, -0.35f), V(k > 0 ? half : -2.65f, 0.02f, -0.35f));
				b.Add(PieceRole.Torch, k * 1.95f, 1.95f, -0.06f);
				b.Add(WallsPart.MortaredPier, k * 2.2f, 0.02f, wide + 0.5f);
			}
			b.Goal("the bridge", V(0f, 0.06f, 2.5f));
			if (open) b.Goal("the gate", V(0f, 0.02f, -0.9f));
			b.Street(V(0f, 0f, wide + 3f));
		}

		/// <summary>Two doors and a lattice in a passage 4 m wide whose outer arch stands on the line z.</summary>
		private static void GateLeaves(StructureBuild b, float x, float y, float z, bool raised = true)
		{
			b.Door(WallsPart.TownGateLeaf, V(x - 1.39f, y + 0.01f, z + 0.12f), 0f, 86f);
			b.Door(WallsPart.TownGateLeaf, V(x + 1.39f, y + 0.01f, z + 0.12f), 180f, -86f);
			b.Add(FortressPart.Portcullis, V(x, y + (raised ? 2.46f : 0f), z - 0.3f));
		}

		// ── One block ──

		private static void SmallGatehouse(StructureBuild b)
		{
			const int wide = 5, deep = 3;
			bool full = b.Tick("Furnished");
			// The road runs through on the ground: this floor lies on it.
			var foot = V(0f, 0.02f, 0f);
			int turn = b.Random.Range(2);
			Vector3 top = b.Stack(foot, wide, deep, 2, (i, side) => i == 0
				? side == 0 ? "#s#GG" : side == 2 ? "GG###" : "###"
				: side == 0 ? turn == 0 ? "#s#ww" : "s#sww" : side == 2 ? "w#s##" : side == 1 ? "#w#" : "##s");
			GateLeaves(b, 3f, foot.y, deep);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, 3f + k * 1.95f, 1.75f, deep + Out + 0.02f);
			b.Goal("the passage", foot + V(3f, 0f, 0f));
			b.Goal("the yard", V(3f, 0f, -deep - 2.4f));
			b.Street(V(3f, 0f, deep + 4f));
			using (b.At(foot))
			{
				b.Walls(V(1f, 0f, deep), V(1f, 0f, -deep), "d||");
				b.Goal("the guard", V(-0.6f, 0f, 2f), 0.7f);
				b.Storey = 1;
				float x = wide, z = deep;
				b.Goal("the chamber", V(2f, High, 0.4f));
				b.Closed(V(2.2f, High + 1.65f, 0.4f));
				b.Add(FortressPart.Windlass, V(3f, High, z - 1.5f));
				if (full)
				{
					b.Add(PieceRole.Bed, V(x - 0.8f, High, -z + 0.18f));
					b.Add(FortressPart.SpearRack, V(-1f, High, z - 0.17f), 180f);
					b.Add(PieceRole.Chest, V(x - 0.17f, High, 0.2f), 270f);
					b.Add(PieceRole.Table, V(1.6f, High, -z + 0.9f));
					b.Add(PieceRole.Stool, V(1.6f, High, -z + 2f));
					b.Storey = 0;
					b.Add(PieceRole.Barrel, V(-x + 0.6f, 0f, z - 0.6f));
					b.Add(PieceRole.Bench, V(-x + 2f, 0f, z - 0.2f), 180f);
				}
			}
			b.Storey = 2;
			if (b.Choice("Top") == "Battlements")
			{
				b.Battlements(top, wide, deep, true);
				b.Goal("the top", top + V(1.6f, 0f, 1f));
				b.FlagAt(top + V(wide - 0.1f, 0f, -deep + 0.1f));
			}
			else
			{
				b.Battlements(top, wide, deep, false);
				b.Goal("the top", top + V(1.6f, 0f, 1f));
				// Posts behind the battlements carry the roof over the walk.
				for (int i = 0; i <= 4; i++)
				{
					for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.DeckPost, top + V(-wide + 0.15f + i * (wide * 2f - 0.3f) / 4f, 0f, side * (deep - 0.1f)), side > 0 ? 0f : 180f, Facing.Any, V(1f, 2.6f / 2.62f, 1f));
				}
				b.Storey = 3;
				b.Roof(top + V(0f, 2.6f, 0f), wide + 1, deep + 1, RoofForm.Hip, Math.Max(0.8f, b.Pitch));
			}
			b.Storey = 0;
		}

		// ── Two towers ──

		/// <summary>
		/// Round towers of 4 m on both sides of a passage 4 m wide and 8 m long. Doors lead from the passage into both, from
		/// their second floors into the chamber over it, from their third on to its roof.
		/// </summary>
		private static void TwinGatehouse(StructureBuild b, bool yard, bool walks)
		{
			const float r = 4f, side = 6f, front = 3f, deep = 4f;
			bool roofs = b.Choice("Top") == "Pointed roofs";
			var foot = V(0f, 0.02f, 0f);
			int turn = b.Random.Range(3);

			for (int k = -1; k <= 1; k += 2)
			{
				int hand = k;
				Vector3 at = foot + V(k * side, 0f, front);
				b.Storey = 0;
				b.RoundRing(at, r, PieceRole.RoundFoot);
				// The twelfth that looks across the passage.
				int door = k > 0 ? 9 : 3;
				TowersMasonry.Climbed climbed;
				using (b.At(at))
				{
					climbed = b.Climb(Vector3.zero, roofs ? 2 : 3, _ => r, (i, floor, _) => Ring(floor, i, door, hand), Facing.Board, null, k > 0 ? 6 : 0);
					Vector3 top = climbed.Top;
					b.RoundFloor(top, r, roofs ? Facing.Board : Facing.Stone, climbed.Open);
					b.Goal(k > 0 ? "the right tower" : "the left tower", top + StructureMath.Turn(V(0f, 0f, 0.27f * r), climbed.Lands));
					if (roofs)
					{
						Ring(top, 2, door, hand);
						b.Closed(top + V(0.3f, 1.65f, 0.4f));
						Vector3 eaves = top + V(0f, High, 0f);
						b.Storey = 3;
						b.RoundRing(eaves, r * 1.02f, PieceRole.RoundBand);
						b.ConeRoof(eaves, r, r * (1.3f + 0.6f * b.Pitch));
					}
					else
					{
						b.RoundRing(top, r, PieceRole.RoundMachicolation);
						b.RoundRing(top, r, PieceRole.RoundParapet);
						b.RoundRing(top - V(0f, StructureMeasures.Slab, 0f), r, PieceRole.RoundBand);
						b.FlagAt(top + StructureMath.Turn(V(0f, 0f, r * 0.84f), climbed.Last * 30f + 150f));
						b.Add(PieceRole.Brazier, top + StructureMath.Turn(V(0f, 0f, 0.9f), climbed.Last * 30f + 150f));
					}
					b.Storey = 0;
					b.Add(PieceRole.Barrel, StructureMath.Turn(V(0f, 0f, 2.75f), door * 30f - 125f), 0f);
					b.Add(PieceRole.WeaponRack, StructureMath.Turn(V(0f, 0f, 3.05f), door * 30f + 65f), door * 30f + 245f);
					b.Storey = 1;
					b.Add(FurniturePart.Bunk, StructureMath.Turn(V(0f, High, 2.95f), door * 30f + 92f), door * 30f + 272f);
				}
			}

			// The passage, the chamber over it, its roof.
			b.Storey = 0;
			b.FootOf(foot, 2, 4);
			b.Floor(-2f, -deep, 2, 4, foot.y, Facing.Stone);
			b.ThickRoom(foot, 2, 4, "GG", "D###", "GG", "###D");
			GateLeaves(b, 0f, foot.y, deep);
			b.Add(FortressPart.Portcullis, V(0f, foot.y + 2.46f, -deep + 0.3f));
			b.Goal("the passage", foot);
			b.Goal("the yard", V(0f, 0f, -deep - 2.6f));
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, V(k * 1.86f, 1.85f, -1.2f), k > 0 ? 270f : 90f);
			Vector3 room = foot + V(0f, High, 0f);
			b.Storey = 1;
			b.Floor(-2f, -deep, 2, 4, room.y, Facing.Board);
			b.BandOf(room, 2, 4);
			b.ThickRoom(room, 2, 4, "ww", "D##s", "ww", "s##D");
			b.Closed(room + V(0.5f, 1.65f, 0.4f));
			b.Goal("the windlass room", room + V(0f, 0f, -0.6f));
			b.Add(FortressPart.Windlass, room + V(0f, 0f, deep - 0.75f), 0f, Facing.Any, V(0.95f, 1f, 1f));
			b.Add(PieceRole.Bench, room + V(-1.8f, 0f, -1.9f), 90f);
			b.Add(FortressPart.StoneShot, room + V(1.2f, 0f, -3.1f));
			b.Storey = 2;
			Vector3 roof = room + V(0f, High, 0f);
			b.Floor(-2f, -deep, 2, 4, roof.y, Facing.Stone);
			// The towers stand where the front corners would be.
			b.Course(TowersPart.KeepCorbels, TowersPart.KeepCorbelsCorner, roof, 2, 4, (s, i) => s == 1 && i < 2 || s == 3 && i > 1);
			float out0 = TowersMasonry.Reach(true), line = deep + out0, across = 2f + out0;
			b.Run(PieceRole.Battlement, roof + V(-2.7f, 0f, line), roof + V(2.7f, 0f, line));
			b.Run(PieceRole.Battlement, roof + V(across, 0f, -0.9f), roof + V(across, 0f, -line));
			b.Run(PieceRole.Battlement, roof + V(across, 0f, -line), roof + V(-across, 0f, -line));
			b.Run(PieceRole.Battlement, roof + V(-across, 0f, -line), roof + V(-across, 0f, -0.9f));
			b.Add(PieceRole.BattlementCorner, roof + V(across, 0f, -line), 180f);
			b.Add(PieceRole.BattlementCorner, roof + V(-across, 0f, -line), 270f);
			b.Goal("over the gate", roof + V(0f, 0f, 1f));
			for (int k = -1; k <= 1; k += 2)
			{
				b.Storey = 0;
				b.Add(PieceRole.Banner, V(k * side, High + 2.6f, front + r * 0.98f));
				// Thresholds under the two walls that meet in each door.
				for (int i = 0; i < 3; i++)
				{
					b.Storey = i;
					for (int n = 0; n < 2; n++) b.Add(TowersPart.FloorPatch, foot + V(k * (2.2f + n * 0.55f), i * High + 0.003f, front), 0f, Facing.Stone, V(0.75f, 0.9f, 1.4f));
				}
			}
			for (int k = -1; k <= 1 && walks; k += 2)
			{
				// The walk beside it lies a step higher than the floor.
				b.Storey = 2;
				b.Add(TowersPart.FloorPatch, foot + V(k * (side + r - 0.38f), 2f * High + 0.19f, front), 0f, Facing.Stone, V(0.75f, 1f, 1.25f));
			}
			b.Storey = 0;
			if (yard) Forecourt(b, r, side, front);
			else b.Street(V(0f, 0f, front + r + 3f));

			void Ring(Vector3 floor, int i, int door, int hand)
			{
				if (i > 0) b.RoundRing(floor, r, PieceRole.RoundBand);
				b.RoundRing(floor, r, n =>
				{
					if (n == door || walks && i == 2 && n == (door + 6) % 12) return PieceRole.RoundDoor;
					// Slits look out over the road, windows only where no engine reaches.
					int from = hand > 0 ? n : (12 - n) % 12;
					if (from == 8 || from == 10) return PieceRole.RoundWall;
					if (i == 0) return from == 0 || from == 11 ? PieceRole.RoundSlit : PieceRole.RoundWall;
					return (from + turn + i) % 3 != 0 ? PieceRole.RoundWall : i == 2 && roofs ? PieceRole.RoundWindow : PieceRole.RoundSlit;
				});
			}
		}

		/// <summary>Two walls run forward from the towers to an outer gate: a yard to be shot into from all sides.</summary>
		private static void Forecourt(StructureBuild b, float r, float side, float front)
		{
			const float half = 5f, reach = 12f;
			float from = front + 2.6f, to = from + reach;
			for (int k = -1; k <= 1; k += 2)
			{
				// Walls 2 m thick, their walks level with nothing: only arrows come from above here.
				Vector3 a = V(k * (half + 1f), 0f, from), c = V(k * (half + 1f), 0f, to);
				b.Run(WallsPart.CurtainWall, k > 0 ? c : a, k > 0 ? a : c);
				b.Run(WallsPart.CurtainBatter, k > 0 ? c : a, k > 0 ? a : c);
				b.Storey = 1;
				b.Run(WallsPart.CurtainWalk, V(a.x, High, a.z), V(c.x, High, c.z));
				b.Run(PieceRole.Battlement, k > 0 ? V(a.x + 0.76f, High, c.z + 1.76f) : V(a.x - 0.76f, High, a.z), k > 0 ? V(a.x + 0.76f, High, a.z) : V(a.x - 0.76f, High, c.z + 1.76f));
				b.Storey = 0;
				b.Add(WallsPart.CurtainCorner, V(k * (half + 1f), 0f, to + 1f), k > 0 ? 0f : 270f);
				b.Add(WallsPart.CurtainBatterCorner, V(k * (half + 1f), 0f, to + 1f), k > 0 ? 0f : 270f);
				b.Storey = 1;
				b.Add(WallsPart.CurtainWalk, V(k * (half + 1f), High, to + 1f));
				b.Add(PieceRole.BattlementCorner, V(k * (half + 1.76f), High, to + 1.76f), k > 0 ? 0f : 270f);
				b.Storey = 0;
				float x0 = k > 0 ? 2f : -half, x1 = k > 0 ? half : -2f;
				b.Run(WallsPart.CurtainWall, V(x0, 0f, to + 1f), V(x1, 0f, to + 1f));
				b.Run(WallsPart.CurtainBatter, V(x0, 0f, to + 1f), V(x1, 0f, to + 1f));
				b.Add(PieceRole.Torch, k * 1.95f, 1.95f, to + 2.06f);
			}
			b.Add(WallsPart.CurtainGate, 0f, 0f, to + 1f);
			b.Door(WallsPart.TownGateLeaf, V(-1.39f, 0.03f, to + 1.35f), 0f, 88f);
			b.Door(WallsPart.TownGateLeaf, V(1.39f, 0.03f, to + 1.35f), 180f, -88f);
			b.Storey = 1;
			b.Run(WallsPart.CurtainWalk, V(-half, High, to + 1f), V(half, High, to + 1f));
			b.Run(PieceRole.Battlement, V(-half - 1.76f, High, to + 1.76f), V(half + 1.76f, High, to + 1.76f));
			b.Storey = 0;
			b.Goal("the trap", V(0f, 0f, from + reach * 0.5f));
			b.Add(WallsPart.StakeHedge, V(-3.6f, 0f, from + reach * 0.5f), 90f);
			b.Add(WallsPart.StakeHedge, V(3.6f, 0f, from + reach * 0.6f), 270f);
			b.Street(V(0f, 0f, to + 5f));
		}
	}
}
