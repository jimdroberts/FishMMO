using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Caves somebody or something lives in, and rock made into buildings.</summary>
	internal static partial class CaveTypes
	{
		private static void Rooms(List<StructureType> list)
		{
			list.Add(new StructureType("cave.dwelling", "Cave dwelling", "A house cut into the cliff: a dressed front with a door, one square room, a hearth whose smoke comes out of the rock.", Dwelling)
				.Size(19f, 22f, 15f).Budget(70000, 16).Walked()
				.Choice("Used as", new[] { "Home", "Store", "Chapel" }, -1, "What the room is for.")
				.Tick("Porch", true, "A roof on posts before the door."));
			list.Add(new StructureType("cave.hermit", "Hermit's cave", "A hollow in a knoll with a bed of leaves, a fire at its mouth and drawings on a stone.", Hermit)
				.Size(16f, 17f, 7f).Budget(40000, 13).Walked());
			list.Add(new StructureType("cave.den", "Beast's den", "A hollow with a bed trodden into the leaves, and the bones of whoever came too near.", Den)
				.Size(16f, 17f, 7f).Budget(40000, 11).Walked());
			list.Add(new StructureType("cave.spider-lair", "Spider's lair", "A hollow behind curtains of web; cocoons hang from the roof, some of them as long as a person.", SpiderLair)
				.Size(20f, 22f, 8f).Budget(70000, 10).Walked()
				.Whole("Cocoons", 2, 7, 0, "0 lets the seed choose."));
			list.Add(new StructureType("cave.smugglers", "Smugglers' cache", "Barrels, crates and a chest in a hollow behind loose rock, a lamp turned low.", Smugglers)
				.In("coast", "coastal", "temperate").Size(16f, 18f, 7f).Budget(50000, 14).Walked());
			list.Add(new StructureType("cave.crystal-cave", "Crystal cave", "A hollow knoll lined with crystals; the light comes from inside the hill.", CrystalCave)
				.Size(16f, 17f, 7f).Budget(50000, 6).Walked());
		}

		/// <summary>The knoll with a room in it, rock strewn round its foot.</summary>
		private static void Knoll(StructureBuild b, int stones = 6)
		{
			b.Add(CavePart.Hollow, Vector3.zero);
			for (int i = 0; i < stones; i++)
			{
				float yaw = 70f + i * 220f / Math.Max(1, stones - 1);
				b.Add(CavePart.Boulder, StructureMath.Turn(V(0f, -0.1f, 1f), yaw) * b.Random.Between(5.8f, 6.6f) + V(0f, 0f, -2.6f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.5f, 1.15f)));
			}
			for (int k = -1; k <= 1; k += 2) b.Add(CavePart.Boulder, V(k * 2.5f, -0.15f, 3.2f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.6f, 0.9f)));
			b.Street(V(0f, 0f, 6.5f));
			b.Goal("inside the hill", V(0f, 0f, -1.6f), 0.9f);
		}

		private static void Dwelling(StructureBuild b)
		{
			string use = b.Choice("Used as");
			const float face = CaveParts.HallFace, wide = CaveParts.HallWide * 0.5f;
			float inner = face - CaveParts.HallWall, back = inner - CaveParts.HallDeep;
			b.Add(CavePart.CliffHall, Vector3.zero);
			for (int k = -1; k <= 1; k += 2) b.Add(CavePart.Boulder, V(k * b.Random.Between(6.4f, 7.2f), -0.1f, b.Random.Between(1.2f, 2f)), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.8f, 1.2f)));
			// A frame of timber in the rock door.
			b.Add(CavePart.HallFrame, V(0f, 0f, face));
			// Shuttered windows are only niches: the rock is too thick to see through.
			if (use != "Store") for (int k = -1; k <= 1; k += 2) b.Add(CavePart.RockWindow, V(k * 3.1f, 1.0f, face));
			if (b.Tick("Porch"))
			{
				for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.DeckPost, V(k * 2.3f, 0f, face + 2.6f), 0f, Facing.Any, V(1.2f, 1.02f, 1.2f));
				b.Add(CavePart.PorchLean, V(0f, 2.66f, face));
				b.Add(PieceRole.Bench, V(-1.75f, 0f, face + 0.35f), 0f, Facing.Any, V(0.75f, 1f, 1f));
			}
			for (int i = 0; i < 4; i++) for (int x = 0; x < 2; x++) if (b.Random.Chance(0.9f)) b.Add(PieceRole.PathStone, V(x - 0.5f, 0f, face + 1.2f + i), 90f * b.Random.Range(4));
			switch (use)
			{
				case "Home":
					b.Add(PieceRole.Hearth, V(-wide + 0.05f, 0f, inner - 3.0f), 90f);
					b.Smoke(V(-wide - 0.4f, 9.4f, inner - 3f), 0.7f);
					b.Add(PieceRole.Bed, V(wide - 0.75f, 0f, back + 0.12f));
					b.Add(PieceRole.Chest, V(wide - 0.12f, 0f, back + 3.1f), 270f);
					b.Add(PieceRole.Shelf, V(-wide + 0.9f, 0f, back + 0.12f));
					b.Add(PieceRole.Table, V(0.9f, 0f, inner - 1.7f), 20f);
					b.Add(PieceRole.Stool, V(1.7f, 0f, inner - 1.2f), 200f);
					b.Add(PieceRole.Rug, V(0f, 0.01f, back + 2.4f));
					b.Add(PieceRole.Barrel, V(-wide + 0.5f, 0f, inner - 0.6f));
					break;
				case "Store":
					for (int i = 0; i < 4; i++) b.Add(b.Random.Pick(PieceRole.Barrel, PieceRole.Crate, PieceRole.Sacks), V(-wide + 0.6f, 0f, inner - 0.8f - i * 1.25f), 90f + b.Random.Between(-12f, 12f));
					for (int i = 0; i < 4; i++) b.Add(b.Random.Pick(PieceRole.Barrel, PieceRole.Crate, PieceRole.Sacks), V(wide - 0.6f, 0f, inner - 0.8f - i * 1.25f), 270f + b.Random.Between(-12f, 12f));
					b.Add(PieceRole.Shelf, V(0f, 0f, back + 0.12f));
					break;
				default:
					b.Add(SacredPart.AltarStone, V(0f, 0f, back + 0.9f));
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(TombsPart.Candles, V(k * 1.6f, 0f, back + 0.8f));
						b.Add(PieceRole.Bench, V(k * 1.5f, 0f, inner - 2.6f), 180f, Facing.Any, V(0.9f, 1f, 1f));
					}
					b.Add(SacredPart.IdolWood, V(-2.4f, 0f, back + 0.8f), 25f, Facing.Any, V(0.85f));
					break;
			}
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.WallLantern, V(k * (wide - 0.03f), 2.0f, back + 2f), -k * 90f);
			b.Add(PieceRole.WallLantern, V(1.3f, 2.0f, face + 0.02f));
			b.Street(V(0f, 0f, 5.5f));
			b.Goal("the room in the rock", V(0f, 0f, inner - 2.9f), 0.9f);
		}

		private static void Hermit(StructureBuild b)
		{
			Knoll(b);
			b.Add(CavePart.Leaves, V(1.7f, 0f, -3.6f), 20f, Facing.Any, V(0.85f, 1f, 0.85f));
			b.Add(PieceRole.Shelf, V(-1.4f, 0f, -5.1f), 14f, Facing.Any, V(0.75f, 0.8f, 1f));
			b.Add(PieceRole.Stool, V(-0.9f, 0f, -3.6f), 60f);
			b.Add(TombsPart.Candles, V(0.3f, 0f, -4.9f));
			b.Add(PieceRole.FirePit, V(2.6f, 0f, 5.2f));
			b.Add(CavePart.Painting, V(-4.4f, 0f, 4.3f), 38f, Facing.Any, V(0.75f));
			b.Add(PieceRole.Timbers, V(4.6f, 0f, 4.6f), 60f, Facing.Any, V(0.7f));
			if (b.Chance(0.5f)) b.Add(SacredPart.PostShrine, V(-2.4f, 0f, 5.6f), 20f, Facing.Any, V(0.9f));
		}

		private static void Den(StructureBuild b)
		{
			Knoll(b, 8);
			b.Add(CavePart.Leaves, V(0.6f, 0f, -3.9f), b.Random.Between(0f, 360f), Facing.Any, V(1.25f, 1.1f, 1.1f));
			b.Add(TombsPart.BoneHeap, V(-2.2f, 0f, -3.8f), b.Random.Between(0f, 360f), Facing.Any, V(0.6f));
			b.Add(TombsPart.Skeleton, V(1.4f, 0f, 4.6f), b.Random.Between(0f, 360f));
			if (b.Chance(0.7f)) b.Add(TombsPart.DroppedArms, V(-1.6f, 0f, 5.0f), b.Random.Between(0f, 360f));
			if (b.Chance(0.6f)) b.Add(CavePart.DeadTrunk, V(-5.4f, 0f, 3.8f), b.Random.Between(0f, 360f));
		}

		private static void SpiderLair(StructureBuild b)
		{
			Knoll(b);
			int cocoons = b.Whole("Cocoons");
			for (int i = 0; i < cocoons; i++)
			{
				// They hang where the roof is: higher in the middle, never over the way in.
				Vector3 at = StructureMath.Turn(V(0f, 0f, i % 3 == 0 ? 1.0f : 1.9f), 100f + i * 137f);
				if (at.z > 0.4f) at.z = -at.z;
				b.Add(CavePart.Cocoon, V(at.x, 3.25f - 0.10f * (at.x * at.x + at.z * at.z), at.z - 3.0f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.62f, 0.9f)));
			}
			b.Add(CavePart.EggSac, V(-2.4f, 0f, -3.9f), 0f, Facing.Any, V(1.1f));
			b.Add(CavePart.EggSac, V(2.0f, 0f, -4.3f), 100f, Facing.Any, V(0.85f));
			b.Add(TombsPart.BoneHeap, V(0.5f, 0f, -5.2f), 40f, Facing.Any, V(0.45f));
			b.Add(CavePart.WebCurtain, V(5.2f, 0f, 4.4f), -28f, Facing.Any, V(0.85f));
			b.Add(CavePart.WebSheet, V(-4.9f, 0f, 6.3f), 40f, Facing.Any, V(0.72f));
			b.Add(TombsPart.Skeleton, V(2.0f, 0f, 5.6f), 200f);
		}

		private static void Smugglers(StructureBuild b)
		{
			Knoll(b, 8);
			b.Add(PieceRole.Chest, V(0.4f, 0f, -5.0f), 8f);
			b.Add(PieceRole.Barrel, V(-1.9f, 0f, -4.7f));
			b.Add(PieceRole.Barrel, V(-2.6f, 0f, -4.1f), 30f);
			b.Add(PieceRole.Barrel, V(-2.8f, 0f, -3.2f), 80f);
			b.Add(PieceRole.Crate, V(2.0f, 0f, -4.5f), 20f);
			b.Add(PieceRole.Crate, V(2.6f, 0f, -3.4f), 70f);
			b.Add(PieceRole.Sacks, V(2.5f, 0f, -2.1f), 260f);
			b.Add(PieceRole.WallLantern, V(1.72f, 1.5f, 0.35f), -90f, Facing.Any, V(0.75f));
			// Loose rock and a dead tree half hide the mouth from the shore.
			b.Add(CavePart.Boulder, V(-1.9f, -0.1f, 5.2f), 30f, Facing.Any, V(1.2f));
			b.Add(CavePart.Boulder, V(2.9f, -0.1f, 4.9f), 200f, Facing.Any, V(1.05f));
			b.Add(CavePart.DeadTrunk, V(-3.7f, 0f, 5.0f), b.Random.Between(0f, 360f), Facing.Any, V(1f, 0.8f, 1f));
			if (b.Chance(0.6f)) b.Add(PieceRole.Crate, V(1.7f, 0f, 6.1f), 35f);
			if (b.Chance(0.6f)) b.Add(TombsPart.Coffer, V(-0.9f, 0f, -5.0f), -12f);
		}

		private static void CrystalCave(StructureBuild b)
		{
			Knoll(b);
			for (int i = 0; i < 7; i++)
			{
				float yaw = 95f + i * 28f;
				b.Add(CavePart.Crystals, StructureMath.Turn(V(0f, 0f, 2.75f), yaw) + V(0f, 0f, -2.7f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.6f, 1.05f)));
			}
			b.Add(CavePart.GreatCrystal, V(-2.5f, -0.2f, -4.2f), b.Random.Between(0f, 360f), Facing.Any, V(0.62f));
			for (int i = 0; i < 3; i++) b.Add(CavePart.Crystals, V(b.Random.Between(2.6f, 4.4f) * (i % 2 == 0 ? 1f : -1f), 0f, 3.7f + 0.5f * i), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.35f, 0.7f)));
			if (b.Chance(0.6f)) b.Add(CavePart.Geode, V(3.4f, 0f, 5.2f), -25f, Facing.Any, V(0.8f));
		}
	}
}
