using System;
using System.Collections.Generic;
using UnityEngine;
using static FishMMO.Shared.Structures.FarmSites;

namespace FishMMO.Shared.Structures
{
	/// <summary>Mills, forges, kilns, mines and the workshops of every trade.</summary>
	internal static partial class WorksTypes
	{
		internal static void Add(List<StructureType> list)
		{
			Mills(list);
			Water(list);
			Fire(list);
			Trades(list);
			Ground(list);
		}

		// ── Driven by the wind ──

		private static void Mills(List<StructureType> list)
		{
			list.Add(new StructureType("works.post-mill", "Post mill", "A boarded mill house that turns on one great post, a ladder at its back and a tail pole to push it round.", PostMill)
				.In("temperate", "meadow", "coast", "steppe", "swamp", "cold").InPlaceOf("MillSails").Size(13f, 14f, 14f).Budget(40000).Walked()
				.Choice("Sails", new[] { "Set", "Rolled" }, -1, "Canvas on the sails, or rolled in along the arms.")
				.Tick("Yard", true, "Sacks, a cart shed's worth of odds and ends round the foot."));
			list.Add(new StructureType("works.tower-mill", "Tower mill", "A round tower of stone with a cap that turns to the wind, the stones on its ground floor.", b => RoundMill(b, false))
				.In("temperate", "meadow", "mediterranean", "coast", "desert", "steppe").InPlaceOf("TowerMill", "MillCap").Size(16f, 16f, 20f).Budget(60000).Walked()
				.Number("Facing", 0f, 360f, -1f, "Which way the sails look, in degrees. Below 0 lets the seed choose.")
				.Choice("Sails", new[] { "Set", "Rolled" }, -1, "Canvas on the sails, or rolled in along the arms."));
			list.Add(new StructureType("works.smock-mill", "Smock mill", "Eight leaning sides of tarred boards on a stone foot, broad at the hem like a smock.", b => RoundMill(b, true))
				.In("temperate", "coast", "swamp", "cold", "meadow").Size(16f, 16f, 20f).Budget(60000).Walked()
				.Number("Facing", 0f, 360f, -1f, "Which way the sails look, in degrees. Below 0 lets the seed choose.")
				.Choice("Sails", new[] { "Set", "Rolled" }, -1, "Canvas on the sails, or rolled in along the arms."));
			list.Add(new StructureType("works.wind-pump", "Wind pump", "A small wheel of cloth sails on a lattice lifts water into a flume or a trough.", WindPump)
				.In("steppe", "coast", "desert", "mediterranean", "meadow", "swamp").Size(12f, 6f, 9f).Budget(16000)
				.Whole("Flume", 0, 3, -1, "Lengths of flume that carry the water off; 0 ends in a trough. -1 lets the seed choose."));
		}

		private static Facing Canvas(StructureBuild b) => b.Choice("Sails") == "Rolled" ? Facing.Cloth : Facing.Any;

		private static void PostMill(StructureBuild b)
		{
			const float floor = 3.22f;
			b.Add(WorksPart.PostMillTrestle, 0f, 0f, 0f);
			b.Storey = 1;
			b.Add(WorksPart.PostMillBody, 0f, floor, 0f);
			b.Turning(WorksPart.Sails, V(0f, floor + 3.5f, 2.72f), 0f, V(0f, 0f, 1f), -32f, Canvas(b), null, true);
			b.Turning(WorksPart.Cog, V(0f, floor + 3.45f, 0.55f), 90f, V(1f, 0f, 0f), 32f, Facing.Any, V(1f, 0.82f, 0.82f), true);
			b.Add(WorksPart.MillStones, 0.28f, floor, 0.62f, 180f, Facing.Any, V(0.85f, 0.85f, 0.85f));
			b.Add(PieceRole.Sacks, -0.95f, floor, -0.7f, 90f, Facing.Any, V(0.7f, 0.8f, 0.7f));
			b.Goal("the stones", V(0.3f, floor, -0.7f), 0.7f);
			b.Storey = 0;
			// The ladder hangs beside the tail pole.
			b.Add(PieceRole.StairOpen, 0.72f, 0f, -6.56f, 180f, Facing.Any, V(0.56f, 1.006f, 1f));
			if (!b.Tick("Yard")) return;
			b.Add(PieceRole.Sacks, -2.6f, 0f, -3.4f, 130f);
			b.Add(PieceRole.Crate, -2.9f, 0f, -2.3f, 15f);
			b.Add(MarketPart.Cart, 3.9f, 0f, -3.1f, b.Random.Between(140f, 200f), b.Random.Pick(Facing.Cloth, Facing.Any));
			b.Add(FarmPart.FallenSheaf, 3f, 0f, 0.4f, 70f);
		}

		private static void RoundMill(StructureBuild b, bool boards)
		{
			const float r = 3f;
			float yaw = b.Number("Facing"), eave = Plinth + High;
			if (yaw < 0f) yaw = b.Random.Between(0f, 360f);
			var floor = V(0f, Plinth, 0f);
			b.RoundRing(floor, r, PieceRole.RoundFoot);
			b.Steps(V(0f, 0f, r * 1.06f + StructureBuild.StairRun(Plinth)), 0f, Plinth, 1.6f);
			b.Door(PieceRole.DoorLeaf, V(-StructureMeasures.DoorWidth * 0.5f, Plinth, r - 0.25f), 0f, 100f);
			b.RoundFloor(floor, r, Facing.Stone);
			b.RoundRing(floor, r, k => k == 0 ? PieceRole.RoundDoor : k == 4 || k == 9 ? PieceRole.RoundWindow : (Enum)PieceRole.RoundWall);
			b.RoundRing(V(0f, eave, 0f), r, PieceRole.RoundBand);
			b.Storey = 1;
			b.Add(WorksPart.MillTower, V(0f, eave, 0f), boards ? 0f : b.Random.Range(12) * 30f, boards ? Facing.Board : Facing.Any);
			float cap = eave + 6.42f;
			using (b.At(V(0f, cap, 0f), yaw))
			{
				b.Storey = 2;
				b.Add(WorksPart.MillCap, 0f, 0f, 0f);
				b.Turning(WorksPart.Sails, V(0f, 1f, 3.32f), 0f, V(0f, 0f, 1f), -28f, Canvas(b), V(1.18f, 1.18f, 1.1f), true);
			}
			// The great shaft comes down through the tower to the stones.
			b.Storey = 0;
			b.Turning(WorksPart.Cog, V(0f, Plinth + 2.75f, -1.05f), 0f, V(0f, 1f, 0f), 28f, Facing.Timber, null, true);
			b.Add(WorksPart.MillStones, 0f, Plinth, -1.05f, 0f);
			b.Add(PieceRole.Sacks, 1.95f, Plinth, 0.7f, 270f, Facing.Any, V(0.8f, 0.9f, 0.8f));
			b.Add(PieceRole.Barrel, -2f, Plinth, 0.6f, 40f);
			b.Goal("the stones", V(0f, Plinth, 1.1f), 0.7f);
			b.Add(PieceRole.WallLantern, On(24f, r - 0.01f, 2.4f), 24f);
			b.Add(PieceRole.Sacks, 2.7f, 0f, 3f, 30f);
			if (b.Chance(0.6f)) b.Add(MarketPart.Cart, -3.7f, 0f, 3.6f, b.Random.Between(60f, 120f), b.Random.Pick(Facing.Cloth, Facing.Any));
			if (b.Chance(0.5f)) b.Add(FarmPart.Staddle, -2.2f, 0f, 4.2f, 0f, Facing.Any, V(1f, 0.6f, 1f));
		}

		private static void WindPump(StructureBuild b)
		{
			int flume = b.Whole("Flume");
			float way = b.Random.Between(-35f, 35f);
			b.Add(WorksPart.PumpTower, 0f, 0f, 0f);
			b.Turning(WorksPart.WindWheel, V(0f, 5.4f, 0.62f), 0f, V(0f, 0f, 1f), -70f, Facing.Any, null, true);
			if (flume == 0)
			{
				b.Add(FarmPart.Trough, 1.95f, 0f, 0f, 90f, Facing.Any, V(1f, 1f, 1f));
				b.Add(FarmPart.Buckets, 2.9f, 0f, 0.9f, way);
				return;
			}
			// The water runs off along a flume on short legs.
			for (int i = 0; i < flume; i++)
			{
				b.Add(WorksPart.Flume, 2.2f + i * 2f, 0.09f, 0f);
				b.Add(PieceRole.PathStone, 1.6f + i * 2f, 0f, 0f, i * 70f);
				b.Add(PieceRole.PathStone, 2.8f + i * 2f, 0f, 0f, i * 50f + 20f);
			}
			b.Add(FarmPart.Trough, 1.75f + flume * 2f, -0.25f, 0f, 90f, Facing.Stone);
		}
	}
}
