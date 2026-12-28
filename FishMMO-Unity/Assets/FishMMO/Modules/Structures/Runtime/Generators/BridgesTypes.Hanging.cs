using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Bridges that hang, and bridges no carpenter made.</summary>
	internal static partial class BridgesTypes
	{
		private static void AddHanging(List<StructureType> list)
		{
			list.Add(new StructureType("bridge.rope", "Rope bridge", "Planks on ropes between two pairs of posts, slung over a gorge; it sags in the middle.", Rope)
				.InPlaceOf("RopeBridge16", "RopeBridge26", "RopeBridge36", "RopeBridgeEnd", "RopeBridgeSpan", "RopeAnchor", "RopeBeam", "RopeWalk").Size(58f, 10f, 30f).Budget(60000, 7).Crossing(8f, 48f, 3f, 24f, false).Tick("Broken", false, "Its ropes have parted."));
			list.Add(new StructureType("bridge.liana", "Liana bridge", "Slung from living vines, with branches for treads and leaves for company.", Liana)
				.In("jungle", "swamp", "magic").InPlaceOf("LianaBridge").Size(26f, 8f, 20f).Budget(50000, 7).Crossing(7f, 15f, 2.4f, 14f, false));
			list.Add(new StructureType("bridge.root", "Living root bridge", "Roots led across a stream for a hundred years until they became a floor.", Root)
				.In("jungle", "swamp", "magic", "temperate").Size(22f, 9f, 12f).Budget(45000, 7).Crossing(9f, 16f, 2.4f, 8f));
			list.Add(new StructureType("bridge.chain", "Chain bridge", "An iron-hung road between two stone gates; the chains run over their tops into the ground.", ChainBridge)
				.In("mountain", "temperate", "volcanic", "cold").Size(60f, 10f, 30f).Budget(60000, 9).Crossing(14f, 40f, 4f, 22f, false).Tick("Torches", true, "Torches at the gates."));
		}

		private static void Rope(StructureBuild b)
		{
			float length = Length(b, 12f, 38f), depth = Depth(b, 6f, 16f), half = length * 0.5f;
			bool broken = b.Tick("Broken");
			Gap(b, length, depth, 9f, Math.Min(0.3f, 1.2f / depth), 2.6f, !broken);
			BridgesPart part = length < 16.5f ? BridgesPart.RopeSpan12 : length < 28f ? BridgesPart.RopeSpan22 : BridgesPart.RopeSpan36;
			float nominal = part == BridgesPart.RopeSpan12 ? 12f : part == BridgesPart.RopeSpan22 ? 22f : 36f, sag = part == BridgesPart.RopeSpan12 ? BridgesParts.RopeSag12 : part == BridgesPart.RopeSpan22 ? BridgesParts.RopeSag22 : BridgesParts.RopeSag36;
			b.Add(broken ? (Enum)Ruin(part) : part, 0f, 0f, 0f, scale: V(length / nominal, 1f, 1f));
			b.Add(BridgesPart.RopePosts, -half, 0f, 0f);
			b.Add(BridgesPart.RopePosts, half, 0f, 0f, 180f);
			if (!broken) b.Goal("the middle", V(0f, -sag), 0.8f);
			if (b.Chance(0.4f)) b.Add(PieceRole.Barrel, -half - 1.4f, 0f, 2.6f);
		}

		private static void Liana(StructureBuild b)
		{
			float length = Length(b, 8.5f, 13f), depth = Depth(b, 4f, 10f), half = length * 0.5f;
			Gap(b, length, depth, 7f, 0.25f, 2.2f);
			b.Add(BridgesPart.LianaSpan, 0f, 0f, 0f, scale: V(length / 10f, 1f, 1f));
			b.Add(BridgesPart.LianaRoot, -half, 0f, 0f);
			b.Add(BridgesPart.LianaRoot, half, 0f, 0f, 180f);
			b.Goal("the middle", V(0f, -0.75f), 0.8f);
		}

		private static void Root(StructureBuild b)
		{
			float length = Length(b, 10f, 14f), depth = Depth(b, 2.6f, 5f), half = length * 0.5f;
			Gap(b, length, depth, 7f, 0.4f, 1.8f);
			b.Add(BridgesPart.RootBridge, 0f, 0f, 0f, scale: V((length + 0.3f) / 12f, 1f, 1f));
			Abut(b, half, 0f, 1.15f);
			b.Goal("the middle", V(0f, 0.42f), 0.8f);
			Banks(b, half, 1.4f, depth, 0.7f);
		}

		private static void ChainBridge(StructureBuild b)
		{
			float length = Length(b, 16f, 34f), depth = Depth(b, 6f, 16f), half = length * 0.5f;
			Gap(b, length, depth, 9f, 0.15f, 4f);
			bool small = length < 21f;
			b.Add(small ? BridgesPart.ChainSpan16 : BridgesPart.ChainSpan28, 0f, 0f, 0f, scale: V(length / (small ? 16f : 28f), 1f, 1f));
			for (int e = -1; e <= 1; e += 2)
			{
				float yaw = e < 0 ? 0f : 180f;
				b.Add(BridgesPart.ChainTower, e * half, 0f, 0f, yaw);
				if (!b.Tick("Torches")) continue;
				for (int side = -1; side <= 1; side += 2) b.Add(PieceRole.Torch, e * (half + 1.62f), 1.9f, side * 1.68f, e * 90f);
			}
			b.Goal("the middle", V(0f, length * 0.012f), 0.9f);
		}

		private static void AddStrange(List<StructureType> list)
		{
			list.Add(new StructureType("bridge.snow", "Snow bridge", "What the wind has packed over a crevasse; it holds, most days.", Snow)
				.In("ice", "cold", "mountain").InPlaceOf("SnowBridge").Wears("ice").Size(18f, 9f, 20f).Budget(12000, 7).Crossing(6f, 14f, 3f, 14f, false).Tick("Poles", true, "Marker poles with rags show the safe line."));
			list.Add(new StructureType("bridge.elven", "Elven bridge", "Pale stone that leaps the water like something grown; lamps bend over its ends.", Elven)
				.In("magic", "temperate", "jungle", "coast").Size(50f, 9f, 10f).Budget(120000, 8).Crossing(9f, 44f, 2.6f, 6f).Tick("Lamps", true, "Bent lamp posts at the ends."));
			list.Add(new StructureType("bridge.bone", "Bone bridge", "The backbone of something huge, planked over; its ribs are the rail.", Bone)
				.In("death", "cursed", "volcanic", "desert", "ice", "swamp").Size(34f, 9f, 18f).Budget(60000, 7).Crossing(8f, 27f, 2.4f, 12f, false).Tick("Gates", true, "Crossed tusks and a skull at both ends."));
		}

		private static void Snow(StructureBuild b)
		{
			float length = Length(b, 7.5f, 12.5f), depth = Depth(b, 5f, 11f), half = length * 0.5f;
			Gap(b, length, depth, 7f, 0.1f);
			b.Add(BridgesPart.SnowBridge, 0f, -0.02f, 0f, scale: V((length + 0.5f) / 10f, 1f, b.Random.Between(0.95f, 1.15f)));
			// Rocks of the brink it is frozen to.
			for (int e = -1; e <= 1; e += 2) b.Add(BridgesPart.StepStone, e * (half + 0.35f), 0.12f, -e * 0.98f, b.Random.Between(0f, 90f), scale: V(1.1f, 1f, 1.1f));
			b.Goal("the middle", V(0f, 0.14f), 0.8f);
			if (!b.Tick("Poles")) return;
			for (int e = -1; e <= 1; e += 2)
			{
				b.Add(PieceRole.Flagpole, e * (half + 0.6f), -0.3f, e * 1.1f, b.Random.Between(0f, 90f), scale: V(0.5f, 0.45f, 0.5f));
				b.Swaying(PieceRole.Flag, V(e * (half + 0.6f), 1.55f, e * 1.1f), 0f, 12f, V(0f, 1f, 0f), 0.7f, scale: V(0.4f, 0.4f, 0.4f));
			}
		}

		private static void Elven(StructureBuild b)
		{
			float length = Length(b, 10f, 30f), depth = Depth(b, 2.8f, 4.4f), half = length * 0.5f;
			Gap(b, length, depth, 7f, 0.4f);
			int spans = Math.Max(1, (int)Math.Round(length / 12.5f));
			float each = length / spans;
			for (int i = 0; i < spans; i++) b.Add(BridgesPart.ElvenSpan, -half + each * (i + 0.5f), 0f, 0f, scale: V(each / 12f, 1f, 1f));
			for (int i = 1; i < spans; i++) b.Add(BridgesPart.ArchPier, -half + each * i, -2.0f, 0f, 0f, scale: V(0.85f, (depth - 1.7f) / 2f, 0.75f));
			if (b.Tick("Lamps"))
			{
				for (int e = -1; e <= 1; e += 2)
				{
					// They lean towards one another over the way.
					b.Add(BridgesPart.ElvenPost, e * (half + 0.35f), 0f, 1.35f, 90f);
					b.Add(BridgesPart.ElvenPost, e * (half + 0.35f), 0f, -1.35f, -90f);
				}
			}
			b.Goal("the middle", V(spans % 2 == 1 ? 0f : -half + each * 0.5f, 1.15f), 1f);
		}

		private static void Bone(StructureBuild b)
		{
			float length = Length(b, 9f, 22f), depth = Depth(b, 3f, 9f), half = length * 0.5f;
			Gap(b, length, depth, 7f, 0.25f, 2.2f);
			int spans = Math.Max(1, (int)Math.Round(length / 10f));
			float each = length / spans;
			for (int i = 0; i < spans; i++) b.Add(BridgesPart.BoneSpan, -half + each * (i + 0.5f), 0f, 0f, scale: V(each / 10f, 1f, 1f));
			for (int i = 1; i < spans; i++) Stand(b, BridgesPart.ClapperPier, -half + each * i, -0.55f, -depth - 0.2f, 1f, 1.8f, 0f, 0.9f);
			if (b.Tick("Gates"))
			{
				b.Add(BridgesPart.BoneEnd, -half - 0.35f, 0f, 0f);
				b.Add(BridgesPart.BoneEnd, half + 0.35f, 0f, 0f, 180f);
			}
			b.Goal("the middle", V(spans % 2 == 1 ? 0f : -half + each * 0.5f, 0.55f), 1f);
		}
	}
}
