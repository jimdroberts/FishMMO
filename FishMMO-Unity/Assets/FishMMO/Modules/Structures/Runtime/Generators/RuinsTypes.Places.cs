using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Whole places nobody lives in any more.</summary>
	internal static partial class RuinsTypes
	{
		private static void Places(List<StructureType> list)
		{
			list.Add(new StructureType("ruin.village-square", "Abandoned square", "Four houses round a dry well. The doors stand open; nobody came back for the cart.", b =>
				{
					string[] kinds = { "house.village-cottage", "house.stone-cottage", "house.log-cabin" };
					int count = b.Whole("Houses");
					for (int i = 0; i < count; i++)
					{
						// Three sides of the square; the fourth is the road.
						Vector3 at = i == 0 ? V(0f, 0f, -14f) : i == 1 ? V(-14.5f, 0f, 1f) : i == 2 ? V(14.5f, 0f, 1f) : V(-14f, 0f, -14.5f);
						Ruined(b, b.Random.Pick(kinds), at, i == 0 ? 0f : i == 1 ? 90f : i == 2 ? 270f : 45f, State(b));
					}
					b.Add(RuinsPart.DryWell, Vector3.zero, b.Random.Between(0f, 360f));
					b.Add(SacredPart.RagTree, V(4.6f, 0f, -3.6f), 40f, Facing.Any, V(1.5f));
					b.Add(PieceRole.Barrel, V(3.4f, 0f, 3.6f));
					b.Add(PieceRole.Bench, V(-3.4f, 0f, -2.4f), 40f);
					b.Add(RuinsPart.TimberHeap, V(-4.2f, 0f, 4.6f), 20f, Facing.Any, V(0.8f));
					for (int i = 0; i < 46; i++)
					{
						Vector3 at = StructureMath.Turn(V(0f, 0f, 1.8f + 3.6f * (float)Math.Sqrt(b.Random.Value())), i * 137.5f);
						b.Add(PieceRole.PathStone, at, 90f * b.Random.Range(4));
					}
					for (int i = 0; i < 7; i++) b.Add(RuinsPart.Scrub, StructureMath.Turn(V(0f, 0f, b.Random.Between(6f, 7.6f)), 20f + i * 51f), i * 60f, Facing.Any, V(b.Random.Between(0.7f, 1.2f)));
				}).Size(48f, 42f, 13f).Budget(330000, 18)
				.Whole("Houses", 2, 4, 0, "0 lets the seed choose.").Choice("State", States, -1, "How far the houses have come down."));
			list.Add(new StructureType("ruin.buried-city", "Buried city", "Roofs, tops of arches and the heads of columns: a street, four metres further down.", BuriedCity)
				.In("desert", "volcanic", "steppe", "ice").Size(39f, 35f, 12f).Budget(260000, 22)
				.Number("Buried", 2.2f, 4.2f, 0f, "How deep it lies, metres. 0 lets the seed choose."));
			list.Add(new StructureType("ruin.sunken-temple", "Sunken temple", "The lake came up to its third step, then further. Fish swim between the columns.", b =>
				{
					const float deep = 1.4f;
					b.Lower(-16f, -19f, 16f, 19f, deep);
					b.Water(-0.25f);
					Ruined(b, "sacred.temple", V(0f, -deep, 0f), 0f, State(b) * 0.85f);
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(MonumentsPart.FallenShaft, V(k * 11.5f, -deep, b.Random.Between(-6f, 6f)), b.Random.Between(0f, 180f), Facing.Any, V(1.5f));
						b.Add(CavePart.Boulder, V(k * 12f, -deep, b.Random.Between(7f, 12f)), b.Random.Between(0f, 360f), Facing.Any, V(1.1f));
					}
					// Stepping stones from the shore, tops just out of the water.
					for (int i = 0; i < 3; i++) b.Add(MonumentsPart.StepSquare, V(b.Random.Between(-0.3f, 0.3f), -0.24f - 0.0f, 17.6f - i * 1.5f), i * 90f, Facing.Any, V(0.5f, 1f, 0.5f));
				}).Size(34f, 40f, 16f).Budget(280000, 16).Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.villa", "Laid-open villa", "Walls to the knee, a floor of coloured stones with a sun in it, columns round a garden that is now a field.", Villa)
				.Size(24f, 20f, 6f).Budget(110000, 12).Walked()
				.Whole("Rooms", 1, 3, 0, "On each side of the court. 0 lets the seed choose.").Tick("Diggers", false, "Buckets and barrows of people who came to look."));
			list.Add(new StructureType("ruin.aqueduct", "Broken aqueduct", "It brought water to a city; now it brings shade to sheep.", b =>
				{
					int bays = b.Whole("Bays"), gap = b.Tick("Gap") ? 1 + b.Random.Range(Math.Max(1, bays - 2)) : -1;
					for (int i = 0; i < bays; i++)
					{
						float x = (i - (bays - 1) * 0.5f) * 5f;
						if (i == gap)
						{
							b.Add(RuinsPart.FallenWall, V(x - 0.9f, 0f, 0.4f), 80f);
							b.Add(RuinsPart.Blocks, V(x + 1.3f, 0f, -0.9f), 20f);
							b.Add(RuinsPart.Blocks, V(x + 0.9f, 0f, 1.6f), 140f, Facing.Any, V(0.8f));
							continue;
						}
						bool broken = i == gap - 1 || i == gap + 1 || i == 0 && b.Chance(0.5f) || i == bays - 1;
						b.Add(broken ? (PieceRole)((int)RuinsPart.AqueductBay + BuiltinPiece.Broken) : (PieceRole)(int)RuinsPart.AqueductBay, V(x, 0f, 0f), 0f);
						if (b.Random.Chance(0.5f)) b.Add(RuinsPart.Ivy, V(x + 2.2f, 0f, 0.75f), 0f, Facing.Any, V(0.7f, 0.85f, 1f));
						if (b.Random.Chance(0.4f)) b.Add(RuinsPart.Scrub, V(x + b.Random.Between(-1f, 1f), 0f, 2.0f), i * 60f);
					}
				}).Size(41f, 7f, 10f).Budget(60000, 8)
				.Whole("Bays", 3, 8, 0, "5 m each. 0 lets the seed choose.").Tick("Gap", true, "One bay came down."));
			list.Add(new StructureType("ruin.theatre", "Ruined theatre", "Seats of stone in half a circle, a floor for the actors, and the voice still carries.", Theatre)
				.Size(26f, 22f, 7f).Budget(90000, 9).Walked()
				.Number("Broken", 0.1f, 0.6f, 0f, "How many seats are gone. 0 lets the seed choose.").Tick("Stage wall", true, "Columns and stumps behind the floor."));
		}

		private static void BuriedCity(StructureBuild b)
		{
			float down = b.Number("Buried");
			using (b.At(0f, -down, 0f))
			{
				Ruined(b, "sacred.stupa", V(-9f, 0f, -7.5f), 0f, 0.2f);
				b.Nest("monument.arch", V(4.5f, 0f, -6f), 12f, 0.9f, s => s.With("On top", 0f), false);
				Ruined(b, "house.stone-manor", V(8f, 0f, 6f), 270f, 0.5f);
			}
			// A row of columns along the old street, only their upper parts showing.
			for (int i = 0; i < 5; i++)
			{
				Vector3 at = V(-12.5f + i * 3f, 0f, 1.6f);
				if (b.Random.Chance(0.6f)) MonumentsTypes.Pillar(b, at + V(0f, -down * 0.75f, 0f), MonumentsPart.ShaftPlain, MonumentsPart.HeadLeaf, 4f, 1.15f);
				else b.Add(MonumentsPart.FallenHead, at + V(0.2f, 0f, 0.6f), b.Random.Between(0f, 360f));
			}
			b.Add(MonumentsPart.GiantHead, V(-7.5f, -0.9f, 8f), 25f, Facing.Any, V(0.9f));
			for (int i = 0; i < 9; i++)
			{
				float a = i * 40f + b.Random.Between(-9f, 9f), r = b.Random.Between(5f, 12f);
				b.Add(RuinsPart.GreatDrift, StructureMath.Turn(V(0f, -0.1f, r), a), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.7f, 1.1f), b.Random.Between(0.5f, 0.8f), b.Random.Between(0.7f, 1.1f)));
			}
			for (int i = 0; i < 9; i++) b.Add(RuinsPart.Drift, StructureMath.Turn(V(0f, 0f, 3f + i * 1.1f), i * 137f), i * 50f, Facing.Any, V(b.Random.Between(0.9f, 1.5f)));
		}

		private static void Villa(StructureBuild b)
		{
			int rooms = b.Whole("Rooms");
			float x = 4f + rooms * 2f;
			// The court in the middle: a ring of columns, whole ones and stumps.
			for (int i = 0; i < 4; i++)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					// Their feet lie a hand deep in the ground: low enough to step on, so nobody catches on them.
					Vector3 at = V((i < 2 ? -1f : 1f) * (i % 3 == 0 ? 3.2f : 1.15f), -0.1f, k * 3.2f);
					if (b.Random.Chance(0.3f)) MonumentsTypes.Pillar(b, at, MonumentsPart.ShaftPlain, MonumentsPart.HeadPlain, 2.3f, 0.75f);
					else Stump(b, at, MonumentsPart.ShaftPlain, b.Random.Between(0.4f, 1.6f), 0.75f);
				}
			}
			b.Add(RuinsPart.Mosaic, V(0f, 0f, -6.4f));
			// A low rim: a pool a step high is walked over, one a finger higher is stumbled on.
			b.Add(MonumentsPart.FountainBasin, V(0f, 0f, 0f), 0f, Facing.Any, V(0.5f, 0.4f, 0.5f));
			// Walls of the rooms round it, a gap in each for the door.
			void Line(Vector3 from, Vector3 to, int gap, int also = -1)
			{
				Vector3 all = to - from;
				int count = (int)Math.Round(StructureMath.Length(all) / 2f);
				for (int i = 0; i < count; i++)
				{
					if (i == gap || i == also) continue;
					b.Add(RuinsPart.WallStub, from + all * ((i + 0.5f) / count), StructureMath.YawAlong(all) + (b.Random.Chance(0.5f) ? 180f : 0f));
				}
			}
			Line(V(-x, 0f, 5f), V(x, 0f, 5f), rooms + 1, rooms + 2);
			Line(V(x, 0f, -9f), V(-x, 0f, -9f), -1);
			for (int k = -1; k <= 1; k += 2)
			{
				Line(V(k * x, 0f, 5f), V(k * x, 0f, -9f), -1);
				Line(V(k * 4f, 0f, 5f), V(k * 4f, 0f, -9f), 2 + (k > 0 ? 1 : 0));
				if (rooms > 1) Line(V(k * 4f, 0f, -2f), V(k * x, 0f, -2f), rooms - 1);
				b.Add(RuinsPart.Scrub, V(k * (x - 1.2f), 0f, -7.6f), 20f);
				b.Add(RuinsPart.Drift, V(k * (x + 0.4f), 0f, 1f), 90f);
			}
			// Along the court itself nothing lies about: it is the way in.
			b.Add(RuinsPart.StatueStump, V(x - 1.0f, 0f, -3.4f), 270f, Facing.Any, V(0.7f));
			b.Add(MonumentsPart.FallenHead, V(-x + 1.0f, 0f, 0.6f), 0f, Facing.Any, V(0.8f));
			if (b.Tick("Diggers"))
			{
				b.Add(CavePart.Bucket, V(1.9f, 0.04f, -4.9f));
				b.Add(CavePart.Tools, V(-x + 1.2f, 0f, 3.6f), 60f);
				b.Add(CavePart.Spoil, V(x - 1.4f, 0f, 3.4f), 0f, Facing.Any, V(0.6f));
			}
			b.Street(V(0f, 0f, 9f));
			b.Goal("the sun floor", V(0f, 0.04f, -6f), 1.2f);
		}

		private static void Theatre(StructureBuild b)
		{
			float broken = b.Number("Broken");
			using (b.At(0f, 0f, 1.5f, 180f))
			{
				// Half a ring behind the street side; the audience looks towards the street, a stair in every third wedge.
				for (int i = 0; i < 6; i++)
				{
					float a = -75f + i * 30f;
					bool stair = i == 1 || i == 4;
					int part = (int)(stair ? RuinsPart.SeatStair : RuinsPart.SeatWedge);
					if (!stair && b.Random.Chance(broken)) part += BuiltinPiece.Broken;
					b.Add((PieceRole)part, Vector3.zero, a);
				}
			}
			for (int i = 0; i < 22; i++) if (b.Random.Chance(0.8f)) b.Add(PieceRole.PathStone, StructureMath.Turn(V(0f, 0f, 1.1f + 0.95f * (float)Math.Sqrt(i)), i * 137.5f) + V(0f, 0f, 0f), 90f * b.Random.Range(4));
			b.Add(SacredPart.AltarStone, V(0f, 0f, -0.6f), 0f, Facing.Any, V(0.75f));
			if (b.Tick("Stage wall"))
			{
				for (int i = 0; i < 6; i++)
				{
					float x = -8f + i * 3.2f;
					if (b.Random.Chance(0.45f)) MonumentsTypes.Pillar(b, V(x, 0f, 6.6f), MonumentsPart.ShaftFluted, MonumentsPart.HeadScroll, 3.2f);
					else Stump(b, V(x, 0f, 6.6f), MonumentsPart.ShaftFluted, b.Random.Between(0.5f, 2.2f));
				}
				for (int k = -1; k <= 1; k += 2) b.Add(MonumentsPart.FallenShaft, V(k * 5.5f, 0f, 4.6f), 70f);
			}
			b.Add(RuinsPart.YoungTree, V(-10.8f, 0f, 3.4f), 0f);
			b.Add(RuinsPart.Scrub, V(10.4f, 0f, 3f), 0f, Facing.Any, V(1.3f));
			b.Street(V(0f, 0f, 9.5f));
			b.Goal("the stage", V(0f, 0f, 1.2f), 1.2f);
			// Up the stair to the last row: 30 degrees off the middle, the same place seen from the ring's own middle.
			b.Goal("the upper row", V(0f, 0f, 1.5f) + StructureMath.Turn(V(0f, 2.0f, 9.75f), 180f - 45f), 0.9f);
		}
	}
}
