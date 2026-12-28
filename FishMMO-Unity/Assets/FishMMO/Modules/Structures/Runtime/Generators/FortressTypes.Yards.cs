using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Where a garrison trains, and what it keeps outdoors.</summary>
	internal static partial class FortressTypes
	{
		private static void Yards(List<StructureType> list)
		{
			list.Add(new StructureType("fort.training-yard", "Training yard", "Straw men to hit, a quintain that hits back, a ring to spar in and racks of blunted arms under a roof.", TrainingYard)
				.InPlaceOf("TrainingYard")
				.Number("Width", 14f, 24f, 0f, "Metres from side to side. 0 lets the seed choose.")
				.Tick("Fence", true, "Poles round it.")
				.Size(26f, 18f, 6f).Budget(110000, 15).Walked());
			list.Add(new StructureType("fort.archery-range", "Archery range", "A roofed stand to shoot from, lanes, straw targets and an earth bank that stops what misses.", ArcheryRange)
				.InPlaceOf("ArcheryRange")
				.Whole("Lanes", 2, 6, 0, "Targets side by side. 0 lets the seed choose.")
				.Number("Distance", 10f, 26f, 0f, "Metres to the targets. 0 lets the seed choose.")
				.Tick("Roof", true, "A roof over the stand.")
				.Size(23f, 38f, 7f).Budget(90000, 14).Walked());
			list.Add(new StructureType("fort.kennels", "Kennels", "A row of dog huts inside a fence, with troughs and a shelter for whoever feeds them.", Kennels)
				.Whole("Dogs", 3, 8, 0, "How many huts. 0 lets the seed choose.")
				.Size(20f, 11f, 6f).Budget(60000).Walked());
		}

		private static void TrainingYard(StructureBuild b)
		{
			float x = b.Number("Width") * 0.5f, z = 6.5f;
			bool fence = b.Tick("Fence");
			if (fence) PoleRing(b, x, z, 3f);
			b.Goal("the yard", V(0f, 0f, 2.6f));

			// Along the back the roof for arms and for those who wait.
			int cells = x > 9f ? 5 : 4;
			float shed = -z + 1.5f + (fence ? 0.5f : 0f);
			Shelter(b, V(0f, 0f, shed), cells, 1, 2.5f, RoofForm.Gable, 0.7f);
			float rack = shed - 0.75f, left = -cells + 1f;
			b.Add(FortressPart.SpearRack, left, 0f, rack);
			b.Add(PieceRole.WeaponRack, left + 2.2f, 0f, rack);
			b.Add(PieceRole.Bench, left + 4.4f, 0f, rack + 0.1f);
			b.Add(cells > 4 || b.Chance(0.5f) ? FortressPart.SpearRack : (Enum)PieceRole.WeaponRack, left + 6.4f, 0f, rack);
			if (cells > 4) b.Add(PieceRole.Barrel, left + 8.1f, 0f, rack + 0.4f);
			b.Goal("the racks", V(0.3f, 0f, shed + 0.6f));

			// Straw men on one side, the quintain on the other, the ring between.
			float side = b.Chance(0.5f) ? 1f : -1f;
			int pells = x > 9.5f ? 6 : 4;
			for (int i = 0; i < pells; i++)
			{
				int row = i / 2;
				b.Add(FortressPart.Pell, side * (-x + 1.6f + row * 2.3f), 0f, i % 2 == 0 ? 0.2f : 3.6f, b.Random.Between(-25f, 25f) + side * 20f);
			}
			var post = V(side * (x - 2.5f), 0f, -0.6f);
			b.Add(FortressPart.QuintainPost, post);
			b.Swaying(FortressPart.QuintainArm, post + V(0f, 2.34f, 0f), side * 70f + b.Random.Between(-20f, 20f), 35f, V(0f, 1f, 0f), 0.12f);
			if (x > 9f || b.Chance(0.5f)) b.Add(FortressPart.ArcheryTarget, side * (x - 1.6f), 0f, 4.4f, side * -75f);

			// The sparring ring, roped off.
			const float ring = 2.2f;
			float turn = b.Random.Range(8) * 7.5f;
			var mid = V(side * (x - 7.2f) * 0.35f, 0f, 1.2f);
			for (int i = 0; i < 6; i++)
			{
				float at = turn + i * 60f + 90f;
				b.Add(WallsPart.RopePost, mid + StructureMath.Turn(V(0f, 0f, ring), at), at);
				if (i == 0) continue;
				Vector3 from = mid + StructureMath.Turn(V(0f, 0f, ring), at - 60f), to = mid + StructureMath.Turn(V(0f, 0f, ring), at);
				b.Add(WallsPart.RopeSpan, (from + to) * 0.5f, StructureMath.YawAlong(to - from), Facing.Any, V(ring * 0.5f, 1f, 1f));
			}
			for (int k = -1; k <= 1; k += 2) b.Add(FortressPart.Standard, k * (fence ? 2.1f : 3.2f), 0f, z - 0.6f, 0f);
		}

		private static void ArcheryRange(StructureBuild b)
		{
			int lanes = b.Whole("Lanes");
			const float lane = 2.6f;
			float half = lanes * lane * 0.5f, far = b.Number("Distance"), z = far * 0.5f;
			// The archers stand at the back and shoot towards +z.
			for (int i = 0; i < lanes; i++)
			{
				float x = -half + (i + 0.5f) * lane;
				b.Add(FortressPart.ArcheryTarget, x + b.Random.Between(-0.12f, 0.12f), 0f, z + b.Random.Between(-0.4f, 0.4f), 180f + b.Random.Between(-4f, 4f));
				b.Add(FortressPart.ArrowBin, x + 0.75f, 0f, -z + 0.55f, b.Random.Range(360));
				if (i > 0)
				{
					for (float at = -z + 2.4f; at < z - 1f; at += 3.4f) b.Add(WallsPart.RopePost, -half + i * lane, 0f, at, 90f);
				}
			}
			// The line nobody steps over.
			b.Run(PieceRole.DeckRail, V(-half, 0f, -z + 1f), V(half, 0f, -z + 1f), 2f, Facing.Any, PieceRole.RailPost, PieceRole.RailPost);
			// What misses ends in the bank.
			b.Run(WallsPart.EarthBank, V(-half - 0.6f, 0f, z + 2.7f), V(half + 0.6f, 0f, z + 2.7f));
			for (int k = -1; k <= 1; k += 2) b.Add(WallsPart.EarthMound, k * (half + 0.6f), 0f, z + 2.7f, k * 90f);

			int cells = Math.Max(3, (int)Math.Ceiling(half) + 1);
			float back = -z - 1.7f;
			if (b.Tick("Roof")) Shelter(b, V(0f, 0f, -z - 0.9f), cells, 2, 2.7f, RoofForm.Gable, 0.75f);
			b.Add(PieceRole.Bench, -half * 0.5f, 0f, back);
			b.Add(FurniturePart.BowRack, half * 0.45f, 0f, back - 0.4f, 0f, Facing.Log);
			b.Add(PieceRole.Barrel, -cells + 0.7f, 0f, back - 0.2f);
			b.FlagAt(V(half + 1.4f, 0f, z), 0.7f);
			b.Goal("the stand", V(0f, 0f, -z - 0.2f));
			b.Goal("the targets", V(-half + lane, 0f, z - 1.6f));
			b.Street(V(0f, 0f, -z - 4f));
		}

		private static void Kennels(StructureBuild b)
		{
			int dogs = b.Whole("Dogs");
			const float each = 1.9f;
			float half = Math.Max(4f, dogs * each * 0.5f + 0.6f), z = 4f;
			PoleRing(b, half, z, 1.5f);
			b.Door(WallsPart.PicketGateLeaf, V(-0.65f, 0f, z), 0f, 95f);
			for (int i = 0; i < dogs; i++) b.Add(FortressPart.Kennel, (i - (dogs - 1) * 0.5f) * each, 0f, -z + 1.2f + b.Random.Between(-0.1f, 0.1f), b.Random.Between(-9f, 9f));
			float side = b.Chance(0.5f) ? 1f : -1f;
			// A lean-to for the food, and bones about the yard.
			Shelter(b, V(side * (half - 1.6f), 0f, z - 1.7f), 1, 1, 2.4f, RoofForm.Hip, 0.7f);
			b.Add(PieceRole.Barrel, side * (half - 2.1f), 0f, z - 1.4f);
			b.Add(PieceRole.Sacks, side * (half - 1.2f), 0f, z - 2.1f, 200f);
			b.Add(FurniturePart.Bucket, side * (half - 1.3f), 0f, z - 1.2f);
			b.Add(FurniturePart.Bucket, side * -(half - 1f), 0f, 0.6f);
			if (dogs > 4) b.Add(FurniturePart.Bucket, side * 0.8f, 0f, -0.4f);
			b.Add(PieceRole.HayBale, side * -(half - 0.9f), 0f, z - 1f, 90f);
			b.Goal("the kennels", V(0f, 0f, -0.8f));
		}
	}
}
