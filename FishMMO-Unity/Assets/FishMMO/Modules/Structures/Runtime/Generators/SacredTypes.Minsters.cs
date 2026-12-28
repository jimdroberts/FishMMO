using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Churches of stone: a town's own, a cathedral, a cloister.</summary>
	internal static partial class SacredTypes
	{
		private static void Minsters(List<StructureType> list)
		{
			list.Add(new StructureType("sacred.church", "Church", "One tall room under a steep roof, coloured windows, a tower with a bell over the door.", Church)
				.InPlaceOf("Church").Size(16f, 34f, 30f).Budget(240000, 17).Walked()
				.Whole("Bays", 3, 5, 0, "Windows along a side, 4 m each. 0 lets the seed choose.")
				.Choice("Tower", new[] { "Stone spire", "Low roof", "Battlements" }, -1, "What the tower ends in.")
				.Tick("Furnished", true, "Pews, altar, font."));
			list.Add(new StructureType("sacred.cathedral", "Cathedral", "Two towers, a rose of coloured glass, flying buttresses, a vault so high that voices come back late.", Cathedral)
				.InPlaceOf("Cathedral").Size(28f, 44f, 36f).Budget(520000, 17).Walked()
				.Whole("Bays", 5, 8, 0, "Along the nave, 4 m each. 0 lets the seed choose.")
				.Tick("Spires", true, "Spires on the towers; without them they end in battlements.")
				.Tick("Furnished", true, "Pews, altar, statues."));
			list.Add(new StructureType("sacred.cloister", "Cloister", "Four covered walks round a garden, for people who think while walking.", Cloister)
				.Size(24f, 24f, 8f).Budget(260000, 17).Walked()
				.Choice("Garden", new[] { "Fountain", "Statue", "Tree", "Well stones" }, -1, "What stands in its middle."));
		}

		private const float Aisle = SacredParts.AisleScale, Eaves = SacredParts.DoorHigh;

		/// <summary>The four walls and corners of a tower's stage, 4 m to a side.</summary>
		private static void Stage(StructureBuild b, Vector3 middle, SacredPart part, float tall, float own, Func<int, bool> skip = null)
		{
			for (int side = 0; side < 4; side++)
			{
				if (skip == null || !skip(side)) b.Add(part, middle + StructureMath.Turn(V(0f, 0f, 2f), side * 90f), side * 90f, Facing.Any, V(1f, tall / own, 1f));
				b.Add(SacredPart.PierSquare, middle + StructureMath.Turn(V(2f, 0f, 2f), side * 90f), side * 90f, Facing.Any, V(1.02f, tall / 3.2f, 1.02f));
			}
		}

		private static void TowerTop(StructureBuild b, Vector3 at, string kind)
		{
			switch (kind)
			{
				case "Stone spire":
					b.Add(SacredPart.Spire, at, 0f, Facing.Any, V(0.96f, 0.9f, 0.96f));
					for (int i = 0; i < 4; i++) b.Add(SacredPart.Pinnacle, at + StructureMath.Turn(V(2.1f, 0f, 2.1f), i * 90f), i * 90f, Facing.Any, V(0.8f));
					break;
				case "Low roof":
					b.Roof(at, 2, 2, RoofForm.Hip, 1.3f, b.Cover == Facing.Adobe ? Facing.Shingle : b.Cover);
					break;
				default:
					b.FlatRoof(at, 2, 2, true);
					for (int i = 0; i < 4; i++) b.Add(SacredPart.Pinnacle, at + StructureMath.Turn(V(2.15f, 0.2f, 2.15f), i * 90f), i * 90f, Facing.Any, V(0.85f));
					break;
			}
		}

		private static void Pews(StructureBuild b, float y, float from, float to, float x, float scale = 1f)
		{
			for (float z = from; z > to; z -= 1.25f) for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Pew, V(k * x, y, z), 180f, Facing.Any, V(scale, 1f, 1f));
		}

		private static void Church(StructureBuild b)
		{
			const float up = 0.4f;
			int bays = b.Whole("Bays");
			float half = bays * 2f;
			Facing cover = b.Cover == Facing.Adobe ? Facing.Shingle : b.Cover;
			// The nave, 8 m wide.
			using (b.At(0f, up, 0f))
			{
				b.Foundation(4, bays * 2);
				b.Floor(-4f, -half, 4, bays * 2, 0f, Facing.Stone);
				for (int i = 0; i < bays; i++)
				{
					float z = half - 2f - i * 4f;
					for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.MinsterBay, V(k * 4f, 0f, z), k * 90f, Facing.Any, V(1f, Aisle, 1f));
				}
				for (int i = 0; i <= bays; i++) for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.MinsterButtress, V(k * 4f, 0f, half - i * 4f), k * 90f, Facing.Any, V(1f, Aisle * 0.97f, 0.9f));
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(SacredPart.MinsterBlind, V(k * 3f, 0f, half), 0f, Facing.Any, V(0.5f, Aisle, 1f));
					b.Add(SacredPart.MinsterBlind, V(k * 3f, 0f, -half), 180f, Facing.Any, V(0.5f, Aisle, 1f));
					b.Add(SacredPart.PierSquare, V(k * 4f, 0f, half), 0f, Facing.Any, V(1.02f, Eaves / 3.2f, 1.02f));
					b.Add(SacredPart.PierSquare, V(k * 4f, 0f, -half), 0f, Facing.Any, V(1.02f, Eaves / 3.2f, 1.02f));
				}
				b.Storey = 1;
				b.Roof(V(0f, Eaves, 0f), 4, bays * 2, RoofForm.Gable, 1.35f, cover, false, Facing.Stone);
				b.Storey = 0;
				// The tower stands before the nave and opens into it.
				Vector3 tower = V(0f, 0f, half + 2f);
				using (b.At(tower + V(0f, -0.004f, 0.03f))) { b.Foundation(2, 2); b.Floor(-2f, -2f, 2, 2, 0f, Facing.Stone); }
				b.Add(SacredPart.MinsterDoor, tower + V(0f, 0f, 2f), 0f);
				Stage(b, tower, SacredPart.MinsterBlind, Eaves, 8f, side => side == 0 || side == 2);
				for (int k = -1; k <= 1; k += 2) for (int s = 0; s < 2; s++) b.Add(SacredPart.MinsterButtress, tower + V(k * 2f, 0f, s == 0 ? 1.55f : 2f), s == 0 ? k * 90f : 0f, Facing.Any, V(0.8f, 1.1f, 0.62f));
				float y = Eaves, belfry = 5.2f, middle = b.Random.Pick(3.2f, 4.4f, 5.6f);
				Stage(b, tower + V(0f, y, 0f), SacredPart.MinsterBlind, middle, 8f);
				y += middle;
				Stage(b, tower + V(0f, y, 0f), SacredPart.MinsterBelfry, belfry, 6f);
				y += belfry;
				b.Storey = 2;
				b.Add(MonumentsPart.Architrave, tower + V(0f, y - 0.52f, 0f), 0f, Facing.Any, V(1.95f, 0.5f, 0.45f));
				b.Swaying(SacredPart.GreatBell, tower + V(0f, y - 0.5f, 0f), 0f, 4f, V(1f, 0f, 0f), 0.2f);
				TowerTop(b, tower + V(0f, y, 0f), b.Choice("Tower"));
				b.Storey = 0;
				// The choir: one bay narrower and lower.
				Vector3 choir = V(0f, 0f, -half - 2f);
				using (b.At(choir - V(0f, 0.004f, 0.03f))) { b.Foundation(2, 2); b.Floor(-2f, -2f, 2, 2, 0f, Facing.Stone); }
				for (int side = 1; side < 4; side++) b.Add(SacredPart.MinsterBay, choir + StructureMath.Turn(V(0f, 0f, 2f), side * 90f), side * 90f, Facing.Any, V(1f, 0.62f, 1f));
				for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.PierSquare, choir + V(k * 2f, 0f, -2f), 0f, Facing.Any, V(1.02f, 8f * 0.62f / 3.2f, 1.02f));
				for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.MinsterButtress, choir + V(k * 2f, 0f, -2f), k > 0 ? 135f : 225f, Facing.Any, V(0.8f, 0.6f, 0.7f));
				b.Storey = 1;
				b.Roof(choir + V(0f, 8f * 0.62f, 0f), 2, 2, RoofForm.Gable, 1.35f, cover, false, Facing.Stone);
				b.Storey = 0;
				b.Walls(V(-2f, Eaves - 0.8f, -half), V(2f, Eaves - 0.8f, -half), "..");
				if (b.Tick("Furnished"))
				{
					Altar(b, choir + V(0f, 0f, -0.9f), "Sun");
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(SacredPart.Rail, V(k * 2.9f, 0f, -half + 1.5f));
						b.Add(TombsPart.Candles, choir + V(k * 1.45f, 0f, -1.2f));
						b.Add(b.Random.Pick(MonumentsPart.StatueSaint, MonumentsPart.StatueGoddess), V(k * 3.0f, 0.02f, -half + 0.85f), 0f, Facing.Any, V(0.72f));
					}
					Pews(b, 0f, half - 2.4f, -half + 3.4f, 1.85f);
					b.Add(SacredPart.Lectern, V(1.55f, 0f, -half + 2.4f), 0f);
					b.Add(SacredPart.HolyFont, V(-3.0f, 0f, half - 1.1f), 0f, Facing.Any, V(0.9f));
				}
			}
			float front = half + 4f + 0.85f;
			// A doorstep as deep as the porch's jambs.
			b.Add(MonumentsPart.StepSquare, V(0f, 0f, front - 0.55f), 0f, Facing.Any, V(2.6f, up / 0.2f, 0.55f));
			b.Steps(V(0f, 0f, front + StructureBuild.StairRun(up)), 0f, up, 2.6f);
			b.Street(V(0f, 0f, front + 3f));
			b.Goal("Before the altar", V(0f, up, -half + 0.4f));
			b.Goal("In the nave", V(0f, up, 0f));
		}

		private static void Cathedral(StructureBuild b)
		{
			const float up = 0.4f, clear = 11.4f;
			int bays = b.Whole("Bays");
			float half = bays * 2f;
			Facing cover = b.Cover == Facing.Adobe || b.Cover == Facing.Thatch ? Facing.Shingle : b.Cover;
			using (b.At(0f, up, 0f))
			{
				b.Foundation(8, bays * 2);
				b.Floor(-8f, -half, 8, bays * 2, 0f, Facing.Stone);
				for (int i = 0; i < bays; i++)
				{
					float z = half - 2f - i * 4f;
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(SacredPart.MinsterArcade, V(k * 4f, 0f, z), k * 90f);
						b.Add(SacredPart.MinsterBay, V(k * 8f, 0f, z), k * 90f, Facing.Any, V(1f, Aisle, 1f));
					}
					b.Add(SacredPart.MinsterVault, V(0f, 7.75f, z), 90f);
				}
				for (int i = 0; i <= bays; i++)
				{
					float z = half - i * 4f;
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(SacredPart.MinsterButtress, V(k * 8f, 0f, z), k * 90f, Facing.Any, V(1f, Aisle, 1f));
						if (i < 2 || i == bays) continue;
						b.Add(SacredPart.FlyingButtress, V(k * 8.72f, 5.15f, z), k * 90f);
						b.Add(SacredPart.Pinnacle, V(k * 8.72f, 8.15f, z), 0f, Facing.Any, V(1.1f));
					}
				}
				// Both ends of the nave: the portal and its rose; at the far end tall windows.
				b.Add(SacredPart.MinsterDoor, V(0f, 0f, half));
				b.Add(SacredPart.MinsterBay, V(0f, 0f, -half), 180f, Facing.Any, V(1f, Aisle, 1f));
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(SacredPart.MinsterBlind, V(k * 3f, 0f, half), 0f, Facing.Any, V(0.5f, Aisle, 1f));
					b.Add(SacredPart.MinsterBlind, V(k * 3f, 0f, -half), 180f, Facing.Any, V(0.5f, Aisle, 1f));
					b.Add(SacredPart.MinsterBlind, V(k * 6f, 0f, -half), 180f, Facing.Any, V(1f, 0.98f, 1f));
					b.Add(SacredPart.PierSquare, V(k * 8f, 0f, -half), 0f, Facing.Any, V(1.02f, 7.84f / 3.2f, 1.02f));
					b.Add(SacredPart.Pinnacle, V(k * 8f, 7.84f, -half), 0f, Facing.Any, V(1.1f));
					b.Add(SacredPart.PierSquare, V(k * 4f, 0f, -half), 0f, Facing.Any, V(1.05f, clear / 3.2f, 1.05f));
					b.Add(SacredPart.Pinnacle, V(k * 4f, clear, -half), 0f, Facing.Any, V(1.2f));
				}
				b.Add(SacredPart.MinsterGable, V(0f, Eaves, half));
				b.Add(SacredPart.MinsterGable, V(0f, Eaves, -half), 180f);
				b.Storey = 1;
				b.Roof(V(0f, clear, 0f), 4, bays * 2, RoofForm.Gable, 1.55f, cover, false, Facing.Stone);
				for (int k = -1; k <= 1; k += 2) Lean(b, V(k * 8f, Eaves, -2f), k * 90f, (bays - 1) * 4, 4, 0.48f, cover);
				b.Storey = 0;
				// The towers over the first bay of the aisles.
				bool spires = b.Tick("Spires");
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 tower = V(k * 6f, 0f, half - 2f);
					b.Add(SacredPart.MinsterBay, tower + V(0f, 0f, 2f), 0f, Facing.Any, V(1f, Aisle, 1f));
					for (int c = -1; c <= 1; c += 2) b.Add(SacredPart.PierSquare, tower + V(c * 2f, 0f, 2f), 0f, Facing.Any, V(1.04f, Eaves / 3.2f, 1.04f));
					for (int c = -1; c <= 1; c += 2) b.Add(SacredPart.MinsterButtress, tower + V(c * 1.95f, 0f, 2f), 0f, Facing.Any, V(0.85f, 1.35f, 0.8f));
					int inner = k > 0 ? 3 : 1;
					float y = Eaves, tall = 7.4f;
					Stage(b, tower + V(0f, y, 0f), SacredPart.MinsterBay, tall, 8f, side => side == inner || side == 2);
					b.Add(SacredPart.MinsterBlind, tower + V(0f, y, -2f), 180f, Facing.Any, V(1f, tall / 8f, 1f));
					b.Add(SacredPart.MinsterBlind, tower + V(-k * 2f, clear, 0f), -k * 90f, Facing.Any, V(1f, (y + tall - clear) / 8f, 1f));
					y += tall;
					b.Storey = 2;
					Stage(b, tower + V(0f, y, 0f), SacredPart.MinsterBelfry, 6f, 6f);
					y += 6f;
					b.Add(MonumentsPart.Architrave, tower + V(0f, y - 0.62f, 0f), 0f, Facing.Any, V(1.95f, 0.6f, 0.5f));
					b.Swaying(SacredPart.GreatBell, tower + V(0f, y - 0.6f, 0f), 0f, 4f, V(1f, 0f, 0f), 0.2f, Facing.Any, V(1.2f));
					TowerTop(b, tower + V(0f, y, 0f), spires ? "Stone spire" : "Battlements");
					b.Storey = 0;
				}
				if (b.Tick("Furnished"))
				{
					MonumentsTypes.Stage(b, V(0f, 0f, -half + 2.7f), 1.5f, 2, 0.4f);
					Altar(b, V(0f, 0.4f, -half + 2.5f), "Sun");
					for (int k = -1; k <= 1; k += 2)
					{
						b.Add(SacredPart.Rail, V(k * 2.6f, 0f, -half + 5.4f));
						b.Add(TombsPart.Candles, V(k * 1.7f, 0f, -half + 4.9f));
						b.Add(PieceRole.Brazier, V(k * 2.6f, 0f, -half + 2.2f));
						for (int i = 1; i < bays - 1; i += 2)
						{
							float z = half - 2f - i * 4f;
							b.Add(MonumentsPart.PlinthSquare, V(k * 7.0f, 0f, z), -k * 90f, Facing.Any, V(0.62f, 0.5f, 0.62f));
							b.Add(Holy(b), V(k * 7.0f, MonumentsParts.PlinthHigh * 0.5f, z), -k * 90f, Facing.Any, V(0.85f));
						}
						b.Add(SacredPart.Confessional, V(k * 7.1f, 0f, -half + 6f), -k * 90f);
						b.Add(TombsPart.Sarcophagus, V(k * 6.2f, 0f, -half + 1.6f), 90f);
						b.Add(k > 0 ? TombsPart.LidLady : TombsPart.LidKnight, V(k * 6.2f, TombsTypes.ChestHigh, -half + 1.6f), 90f);
					}
					Pews(b, 0f, half - 4.2f, -half + 6.6f, 1.95f);
					b.Add(SacredPart.Lectern, V(2.2f, 0f, -half + 6.2f), 0f);
					b.Add(SacredPart.HolyFont, V(0f, 0f, half - 2.4f), 0f);
				}
			}
			float front = half + 0.86f;
			b.Add(MonumentsPart.StepSquare, V(0f, 0f, front - 0.55f), 0f, Facing.Any, V(2.9f, up / 0.2f, 0.55f));
			b.Steps(V(0f, 0f, front + StructureBuild.StairRun(up)), 0f, up, 4f);
			b.Street(V(0f, 0f, front + 4f));
			b.Goal("Before the altar", V(0f, up, -half + 5.6f));
			b.Goal("In the aisle", V(-5.6f, up, 0f));
			b.Goal("Under the tower", V(5.6f, up, half - 1.4f));
		}

		private static void Cloister(StructureBuild b)
		{
			const float up = 0.4f;
			// A garden of 7 cells, a walk of 2 cells round it.
			const int garden = 7, all = 11;
			using (b.At(0f, up, 0f))
			{
				b.Foundation(all, all);
				b.Floor(-all, -all, all, all, 0f, Facing.Stone, (i, k) => i > 1 && k > 1 && i < all - 2 && k < all - 2);
				b.Room(Vector3.zero, all, all, "#o#o#D#o#o#", "###########", "#o#o#D#o#o#", "###########", b.Ground, false, false);
				for (int side = 0; side < 4; side++)
				{
					using (b.At(Vector3.zero, side * 90f))
					{
						for (int i = 0; i < garden; i++)
						{
							if (i == garden / 2) continue;
							b.Add(SacredPart.CloisterArch, V(-garden + 1f + i * 2f, 0f, -garden), 0f);
						}
						b.Add(PieceRole.InnerArch, V(0f, 0f, -garden), 0f);
						b.Add(SacredPart.CloisterPost, V(-garden, 0f, -garden));
						for (int k = -1; k <= 1; k += 2) b.Add(SacredPart.CloisterPost, V(k * 1f, 0f, -garden), 0f, Facing.Any, V(0.8f, 1f, 1f));
						b.Steps(V(0f, -up, -garden + 0.05f + StructureBuild.StairRun(up)), 0f, up, 1.6f);
						// The edge of the walk towards the garden.
						b.Run(MonumentsPart.PlatformEdge, V(-garden, -up, -garden + 0.05f), V(garden, -up, -garden + 0.05f));
					}
				}
				b.Storey = 1;
				b.Cells(PieceRole.Ceiling, -all, -all, all, 2, StructureBuild.High);
				b.Cells(PieceRole.Ceiling, -all, garden, all, 2, StructureBuild.High);
				b.Cells(PieceRole.Ceiling, -all, -garden, 2, garden, StructureBuild.High);
				b.Cells(PieceRole.Ceiling, garden, -garden, 2, garden, StructureBuild.High);
				float pitch = Math.Min(0.8f, b.Pitch);
				Facing cover = b.Cover == Facing.Adobe ? Facing.Shingle : b.Cover;
				b.Roofs(V(0f, StructureBuild.High, 0f), all, all, cover, b.Ground,
					new WingPlan { X = 0, Z = 0, Width = all, Depth = 2, Roof = RoofForm.Gable, Pitch = pitch, RidgeAlongX = true },
					new WingPlan { X = 0, Z = all - 2, Width = all, Depth = 2, Roof = RoofForm.Gable, Pitch = pitch, RidgeAlongX = true },
					new WingPlan { X = 0, Z = 0, Width = 2, Depth = all, Roof = RoofForm.Gable, Pitch = pitch, RidgeAlongX = false },
					new WingPlan { X = all - 2, Z = 0, Width = 2, Depth = all, Roof = RoofForm.Gable, Pitch = pitch, RidgeAlongX = false });
				b.Storey = 0;
				for (int k = -1; k <= 1; k += 2)
				{
					b.Add(PieceRole.Bench, V(k * (all - 0.4f), 0f, 3f), -k * 90f);
					b.Add(PieceRole.Bench, V(k * (all - 0.4f), 0f, -3f), -k * 90f);
					b.Add(PieceRole.WallLantern, V(k * 4f, 2.1f, all - 0.14f), 180f);
					b.Add(PieceRole.WallLantern, V(k * 4f, 2.1f, -all + 0.14f), 0f);
				}
				b.Add(SacredPart.Lectern, V(-all + 1.2f, 0f, all - 1.4f), 120f);
			}
			switch (b.Choice("Garden"))
			{
				case "Fountain":
					b.Add(MonumentsPart.FountainBasin, Vector3.zero);
					b.Add(MonumentsPart.FountainBowl, V(0f, 0.1f, 0f));
					break;
				case "Statue":
					b.Add(MonumentsPart.PlinthSquare, Vector3.zero);
					b.Add(Holy(b), V(0f, MonumentsParts.PlinthHigh, 0f));
					break;
				case "Tree":
					b.Add(SacredPart.RagTree, Vector3.zero, 40f, Facing.Any, V(1.5f));
					break;
				default:
					for (int i = 0; i < 3; i++) b.Add(SacredPart.RuneStone, StructureMath.Turn(V(0f, 0f, 1.2f), i * 120f), i * 120f);
					break;
			}
			for (int i = -6; i <= 6; i++)
			{
				if (Math.Abs(i) < 3) continue;
				b.Add(PieceRole.PathStone, V(0f, 0f, i), 90f * b.Random.Range(4));
				b.Add(PieceRole.PathStone, V(i, 0f, 0f), 90f * b.Random.Range(4));
			}
			for (int c = 0; c < 4; c++) for (int i = 0; i < 3; i++) b.Add(PieceRole.FlowerBox, StructureMath.Turn(V(3.2f + 0.9f * i, -0.66f, 5.2f), c * 90f), c * 90f);
			b.Steps(V(0f, 0f, all + 0.2f + StructureBuild.StairRun(up)), 0f, up, 2f);
			b.Street(V(0f, 0f, all + 4f));
			b.Goal("In the garden", V(0f, 0f, 3.6f));
			b.Goal("In the far walk", V(0f, up, -9f));
		}
	}
}
