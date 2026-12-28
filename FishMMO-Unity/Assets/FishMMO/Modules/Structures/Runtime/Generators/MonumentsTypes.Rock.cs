using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Monuments that were not built but cut out of a cliff.</summary>
	internal static partial class MonumentsTypes
	{
		private static void RockTypes(List<StructureType> list)
		{
			list.Add(new StructureType("monument.cliff-relief", "Cliff relief", "A ruler ten metres tall who steps out of the living rock, seen by whoever comes up the valley.", b =>
				{
					b.Add(CavePart.CliffNiche, Vector3.zero);
					b.Add(MonumentsPart.ReliefKing, V(0f, 0f, -0.45f));
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(CavePart.Boulder, V(k * 4.4f, -0.1f, 2.4f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.9f, 1.4f)));
						b.Add(CavePart.Boulder, V(k * 5.8f, -0.1f, 1.2f), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(1.1f, 1.6f)));
						if (b.Tick("Fires")) b.Add(PieceRole.Brazier, V(k * 2.9f, 0f, 3.4f), 0f, Facing.Any, V(1.5f));
					}
				}).In("mountain", "desert", "cold").InPlaceOf("CliffRelief").Size(17f, 13f, 17f).Budget(28000, 6)
				.Tick("Fires", true, "Great bowls of fire at the foot."));
			list.Add(new StructureType("monument.rock-facade", "Rock-cut facade", "A temple front with columns, gable and carved figures, cut from the top down into the face of a cliff, and one bare hall behind it.", RockFacade)
				.In("desert", "mountain", "mediterranean").InPlaceOf("RockCutFacade").Size(19f, 22f, 15f).Budget(95000, 9).Walked()
				.Choice("Shaft", Shafts, -1, "What the columns look like.")
				.Choice("Hall", new[] { "Tomb", "Altar", "Bare" }, -1, "What stands in the hall."));
		}

		private static void RockFacade(StructureBuild b)
		{
			const float face = CaveParts.HallFace, inner = face - CaveParts.HallWall, back = inner - CaveParts.HallDeep;
			b.Add(CavePart.CliffHall, Vector3.zero);
			MonumentsPart shaft = ShaftParts[b.Whole("Shaft")], head = b.Random.Pick(MonumentsPart.HeadScroll, MonumentsPart.HeadLeaf, MonumentsPart.HeadLotus);
			// The columns stand half in the rock. The two in the middle flank the door.
			float top = 0f;
			foreach (float x in new[] { 1.55f, 4.7f }) for (int k = -1; k <= 1; k += 2) top = Pillar(b, V(k * x, 0f, face + 0.30f), shaft, head, 3.9f, 1.05f);
			b.Run(MonumentsPart.Entablature, V(-5.1f, top, face + 0.22f), V(5.1f, top, face + 0.22f));
			float upper = top + MonumentsParts.BeamHigh - 0.02f;
			// Above the beam: a panel of carving over the door, short pillars either side, the gable over all.
			b.Add(CavePart.FacadeKing, V(0f, upper, face + 0.10f), 0f, Facing.Any, V(1.15f, 1f, 1.6f));
			foreach (float x in new[] { 2.35f, 4.7f }) for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.PierSquare, V(k * x, upper, face + 0.12f), 0f, Facing.Any, V(0.75f, 2.2f / 3.2f, 0.75f));
			for (int k = -1; k <= 1; k += 2) b.Add(Figure(b), V(k * 3.52f, upper + 0.02f, face + 0.24f), 0f, Facing.Any, V(0.78f));
			b.Add(MonumentsPart.Pediment, V(0f, upper + 2.18f, face + 0.22f), 0f, Facing.Any, V(1.62f, 1.25f, 1.2f));
			// Between the columns below, two who keep watch.
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(MonumentsPart.PlinthSquare, V(k * 3.12f, 0f, face + 0.42f), 0f, Facing.Any, V(0.82f, 0.6f, 0.62f));
				b.Add(MonumentsPart.StatueLionSitting, V(k * 3.12f, MonumentsParts.PlinthHigh * 0.6f, face + 0.42f), 0f, Facing.Any, V(0.78f));
				b.Add(PieceRole.Brazier, V(k * 2.5f, 0f, face + 3.0f), 0f, Facing.Any, V(1.15f));
			}
			for (int i = 0; i < 3; i++) for (int x = 0; x < 2; x++) b.Add(PieceRole.PathStone, V(x - 0.5f, 0f, face + 1.6f + i), 90f * b.Random.Range(4));
			switch (b.Choice("Hall"))
			{
				case "Tomb":
					b.Add(TombsPart.Sarcophagus, V(0f, 0f, back + 1.3f), 0f, Facing.Any, V(1.1f));
					b.Add(TombsPart.LidKnight, V(0f, TombsTypes.ChestHigh * 1.1f, back + 1.3f), 0f, Facing.Any, V(1.1f));
					for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.Urn, V(k * 2.4f, 0f, back + 0.6f), 0f, Facing.Any, V(1.3f));
					break;
				case "Altar":
					b.Add(SacredPart.AltarSun, V(0f, 0f, back + 0.9f));
					for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.Candles, V(k * 1.6f, 0f, back + 0.9f));
					break;
			}
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, V(k * 2.97f, 1.9f, inner - 3f), -k * 90f);
			b.Street(V(0f, 0f, 5.5f));
			b.Goal("the hall", V(0f, 0f, inner - 2.4f), 0.9f);
		}

		private static MonumentsPart Figure(StructureBuild b) => b.Random.Pick(MonumentsPart.StatueGod, MonumentsPart.StatueGoddess, MonumentsPart.StatueKing, MonumentsPart.StatueWarrior, MonumentsPart.StatueSaint);
	}
}
