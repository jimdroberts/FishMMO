using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>A holy place on beams, halfway up a cliff.</summary>
	internal static partial class SacredTypes
	{
		private static void Hanging(List<StructureType> list)
		{
			list.Add(new StructureType("sacred.hanging-cloister", "Hanging cloister", "Halls on beams driven into a cliff, six metres over the ground, one long stair along the rock leading up.", HangingCloister)
				.In("mountain", "desert", "cold").InPlaceOf("HangingCloister").Size(31f, 17f, 19f).Budget(110000, 17).Walked()
				.Whole("Halls", 1, 2, 0, "Halls on the ledge. 0 lets the seed choose.")
				.Tick("Flags", true, "Strings of flags down to the ground."));
		}

		private static void HangingCloister(StructureBuild b)
		{
			// The stair makes it lopsided: move it so that the lot's middle is its own.
			using (b.At(-5.4f, 0f, 0f)) Ledge(b);
		}

		private static void Ledge(StructureBuild b)
		{
			// The cliff's face lies about z = 0. A ledge of boards, 14 m by 4, on beams at 6.4 m; the stair comes up from the right.
			const float up = 2f * StructureBuild.High;
			b.Add(CavePart.CliffWall, Vector3.zero);
			for (int i = 0; i < 4; i++) b.Add(CavePart.Boulder, V(-6.4f + i * 3.6f + b.Random.Between(-0.8f, 0.8f), -0.1f, b.Random.Between(0.9f, 1.6f)), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.7f, 1.2f)));
			b.Storey = 1;
			b.Floor(-7f, 0f, 7, 2, up, Facing.Board);
			for (float x = -6.6f; x <= 6.7f; x += 2.2f) b.Add(SacredPart.CliffTimbers, V(x, up - 0.2f, 0.1f));
			b.Run(PieceRole.Rail, V(7f, up, 4f), V(-7f, up, 4f));
			b.Run(PieceRole.Rail, V(-7f, up, 4f), V(-7f, up, 0f));
			b.Run(PieceRole.Rail, V(7f, up, 0f), V(7f, up, 2f));
			// Two flights and a landing on posts between them, the second ending against the ledge.
			const float walk = 3.15f;
			const float landing = 12.8f;
			b.Storey = 0;
			b.Add(CavePart.CliffStair, V(landing + 5.8f, 0f, walk), 90f);
			b.Add(PieceRole.Landing, V(landing, StructureBuild.High, walk));
			for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) b.Add(PieceRole.DeckPost, V(landing + x * 0.85f, 0f, walk + z * 0.88f), 0f, Facing.Any, V(1.5f, (StructureBuild.High - 0.18f) / 2.62f, 1.5f));
			b.Storey = 1;
			for (int z = -1; z <= 1; z += 2) b.Add(PieceRole.Rail, V(landing, StructureBuild.High, walk + z * 0.92f));
			b.Add(CavePart.CliffStair, V(landing - 1f, StructureBuild.High, walk), 90f);
			b.Storey = 1;
			int halls = b.Whole("Halls");
			Facing walls = b.Is("desert") ? Facing.Adobe : Facing.Board;
			// Each hall leans on the rock: three walls, the fourth is the cliff.
			for (int h = 0; h < halls; h++)
			{
				float x = halls == 1 ? -2f : -4.5f + h * 7f;
				int wide = halls == 1 ? 4 : 2;
				using (b.At(x, up, 1.3f))
				{
					b.Walls(V(-wide, 0f, 1f), V(wide, 0f, 1f), wide == 4 ? "oD#o" : h == 0 ? "oD" : "Do", walls);
					b.Walls(V(wide, 0f, 1f), V(wide, 0f, -1f), "#", walls);
					b.Walls(V(-wide, 0f, -1f), V(-wide, 0f, 1f), "#", walls);
					for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.CornerPost, V(k * wide, 0f, 1f), k > 0 ? 0f : 270f, walls);
					b.Storey = 2;
					Lean(b, V(0f, StructureBuild.High, 1f), 0f, wide * 2, 2, 0.9f, b.Cover == Facing.Adobe ? Facing.Shingle : b.Cover);
					b.Storey = 1;
					Altar(b, V(wide == 4 ? 2.4f : 0f, 0f, -0.35f), "Slab");
					b.Add(TombsPart.Candles, V(wide == 4 ? -2.6f : -1.3f, 0f, -0.3f));
					b.Add(PieceRole.Rug, V(0f, 0.01f, 0.2f), 0f, Facing.Any, V(0.8f));
				}
			}
			b.Add(PieceRole.Bench, V(5.9f, up, 0.75f), 0f, Facing.Any, V(0.8f, 1f, 1f));
			b.Swaying(SacredPart.GreatBell, V(5.6f, up + 2.3f, 0.95f), 0f, 3f, V(1f, 0f, 0f), 0.2f, Facing.Any, V(0.55f));
			b.Add(PieceRole.DeckPost, V(5.0f, up, 0.95f), 0f, Facing.Any, V(0.8f, 0.92f, 0.8f));
			b.Add(PieceRole.DeckPost, V(6.2f, up, 0.95f), 0f, Facing.Any, V(0.8f, 0.92f, 0.8f));
			b.Add(MonumentsPart.Architrave, V(5.6f, up + 2.28f, 0.95f), 0f, Facing.Any, V(0.75f, 0.25f, 0.25f));
			if (b.Tick("Flags"))
			{
				for (int i = 0; i < 3; i++)
				{
					float yaw = 38f + i * 52f;
					b.Swaying(SacredPart.PrayerFlags, StructureMath.Turn(V(3.1f, 0f, 0f), yaw - 90f) + V(-1f, up + 0.9f, 4f), yaw - 90f, 1.4f, V(1f, 0f, 0f), 0.3f, Facing.Any, V(1f, 2.6f, 1f));
				}
			}
			b.Storey = 0;
			b.Add(MonumentsPart.PlinthSquare, V(18.4f, 0f, 1.6f), 0f, Facing.Any, V(0.5f, 0.8f, 0.5f));
			b.Add(SacredPart.IncenseBowl, V(18.6f, 0f, 4.9f), 0f, Facing.Any, V(0.8f));
			b.Street(V(20.5f, 0f, walk));
			b.Goal("the ledge", V(5.6f, up, 3.1f), 0.8f);
			b.Goal("the far hall", V(halls == 1 ? -3f : -3.5f, up, 1.35f), 0.9f);
		}
	}
}
