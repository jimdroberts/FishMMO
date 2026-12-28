using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Houses, towers and churches that came down.</summary>
	internal static partial class RuinsTypes
	{
		private static void Buildings(List<StructureType> list)
		{
			list.Add(new StructureType("ruin.stone-house", "Ruined stone house", "Four walls that no longer agree on a height, and a floor for the nettles.", b => House(b, b.Random.Pick("house.stone-cottage", "house.stone-cottage", "house.village-cottage"), 6f))
				.InPlaceOf("RuinedStoneHouse").Size(22f, 22f, 12f).Budget(130000, 19).Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.timber-house", "Ruined timber house", "Posts, half a floor and a roof the rain comes through.", b => House(b, b.Random.Pick("house.family-house", "house.log-cabin", "house.town-house"), 6f))
				.InPlaceOf("RuinedTimberHouse").Size(22f, 22f, 14f).Budget(150000, 19).Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.barn", "Ruined barn", "The owls have it now.", b => House(b, "house.barn", 8f))
				.InPlaceOf("RuinedBarn").Size(28f, 28f, 13f).Budget(130000, 18).Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.keep", "Ruined keep", "A lord's keep after the last siege: three floors at one corner, none at the other.", Keep)
				.InPlaceOf("RuinedKeep").Size(30f, 30f, 21f).Budget(330000, 15)
				.Whole("Floors", 2, 4, 0, "Before it fell. 0 lets the seed choose.").Choice("State", States, -1, "How far it has come down.").Tick("Grown over", true, "Ivy and trees."));
			list.Add(new StructureType("ruin.collapsed-tower", "Collapsed tower", "One side stands to the third floor. The other side lies in the field, in the order it fell.", CollapsedTower)
				.InPlaceOf("CollapsedTower").Size(20f, 27f, 22f).Budget(120000, 13)
				.Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.minster", "Ruined minster", "Bays of a great church against the sky, grass in the nave, its last window still whole.", Minster)
				.InPlaceOf("RuinedMinster").Size(28f, 42f, 20f).Budget(200000, 12).Walked()
				.Whole("Bays", 3, 6, 0, "Along the nave, 4 m each. 0 lets the seed choose.").Number("Standing", 0.2f, 0.7f, 0f, "How many bays are whole. 0 lets the seed choose.").Tick("Trees", true, "Trees in the nave."));
			list.Add(new StructureType("ruin.step-pyramid", "Ruined step pyramid", "The forest is taking it back a step at a time.", b =>
				{
					Ruined(b, "monument.step-pyramid", Vector3.zero, 0f, State(b));
					Overgrow(b, 15.5f, 15.5f, 16, 0.3f);
				}).InPlaceOf("RuinedStepPyramid").Size(38f, 40f, 24f).Budget(280000, 16).Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.burnt-house", "Burnt house", "Two chimneys and a row of black posts. It may still be warm.", BurntHouse)
				.Size(16f, 14f, 8f).Budget(60000, 11).Walked()
				.Whole("Long", 3, 5, 0, "Cells of 2 m. 0 lets the seed choose.").Tick("Smoking", true, "Smoke and embers."));
			list.Add(new StructureType("ruin.gatehouse", "Ruined gate", "Two stumps of towers and the arch between them; the wall they guarded has become houses elsewhere.", b =>
				{
					b.Add(RuinsPart.BrokenArch, Vector3.zero, b.Chance(0.5f) ? 180f : 0f, Facing.Any, V(1.15f, 1.25f, 1.6f));
					for (int k = -1; k <= 1; k += 2)
					{
						// A drum of wall to each side, opened by its fall.
						Ruined(b, "tower.round", V(k * 7.2f, 0f, -0.6f), k * 90f, State(b) + 0.1f, s => s.With("Floors", 2f));
						b.Add(RuinsPart.Blocks, V(k * 3.4f, 0f, 2.6f), b.Random.Between(0f, 360f));
					}
					Overgrow(b, 13.5f, 7.5f, 11, 0.15f);
					for (int z = -5; z <= 5; z++) for (int x = 0; x < 2; x++) if (b.Random.Chance(0.6f)) b.Add(PieceRole.PathStone, V(x - 0.5f, 0f, z), 90f * b.Random.Range(4));
				}).Size(34f, 21f, 18f).Budget(180000, 13).Choice("State", States, -1, "How far it has come down."));
		}

		private static void House(StructureBuild b, string type, float half)
		{
			Ruined(b, type, Vector3.zero, 0f, State(b));
			Overgrow(b, half + 1.6f, half + 1.6f, 12);
			if (b.Is("temperate", "jungle", "swamp", "northern", "mountain") && b.Chance(0.6f)) b.Add(RuinsPart.YoungTree, V(b.Random.Between(-1.5f, 1.5f), 0.1f, b.Random.Between(-1.5f, 1.5f)), b.Random.Between(0f, 360f));
		}

		/// <summary>A wall of several storeys whose top runs up and down between two heights; every length is whole, broken or gone.</summary>
		private static void Jagged(StructureBuild b, Vector3 from, Vector3 to, Func<float, float> high, Func<int, int, PieceRole> what, Facing facing)
		{
			Vector3 all = to - from;
			float long_ = StructureMath.Length(all);
			int count = Math.Max(1, (int)Math.Round(long_ / 2f));
			float yaw = StructureMath.YawAlong(all) ;
			for (int i = 0; i < count; i++)
			{
				Vector3 at = from + all * ((i + 0.5f) / count);
				float left = high((i + 0.5f) / count);
				for (int storey = 0; storey < 6; storey++)
				{
					float share = left - storey;
					if (share <= 0.12f) break;
					b.Storey = storey;
					PieceRole role = what(storey, i);
					// A length that is cut through stands on as its broken twin.
					if (share < 0.95f) role = (PieceRole)((int)(role == PieceRole.WallDoor ? PieceRole.Wall : role) + BuiltinPiece.Broken);
					b.Add(role, at + V(0f, storey * StructureBuild.High, 0f), yaw, facing);
					if (share < 0.95f) break;
				}
			}
			b.Storey = 0;
		}

		private static void Keep(StructureBuild b)
		{
			int floors = b.Whole("Floors");
			float loss = new[] { 0.35f, 0.62f, 0.9f }[b.Whole("State")];
			const float half = 7f, up = 0.4f;
			// One corner keeps its whole height; the opposite one lost most of it.
			int best = b.Random.Range(4);
			int[] sx = { 1, 1, -1, -1 }, sz = { 1, -1, -1, 1 };
			Vector3 crest = V(sx[best], 0f, sz[best]);
			float High(Vector3 p)
			{
				float near = 1f - (Math.Abs(p.x - crest.x * half) + Math.Abs(p.z - crest.z * half)) / (4f * half);
				float noise = PieceBuilder.Noise(p * 0.45f, b.Spec.Seed % 997) - 0.5f;
				return Math.Max(0.25f, Math.Min(floors, floors * (1f - loss * (1f - near) * 1.25f) + noise * 1.3f));
			}
			b.Foundation(14, 14);
			using (b.At(0f, up, 0f))
			{
				PieceRole What(int storey, int i) => storey == 0 ? (i % 3 == 1 ? PieceRole.WallSlit : PieceRole.Wall) : i % 2 == 1 ? PieceRole.WallWindow : PieceRole.Wall;
				for (int side = 0; side < 4; side++)
				{
					Vector3 from = StructureMath.Turn(V(-half, 0f, half), side * 90f), to = StructureMath.Turn(V(half, 0f, half), side * 90f);
					int front = side;
					Jagged(b, from, to, t => High(from + (to - from) * t), (storey, i) => front == 0 && storey == 0 && i == 3 ? PieceRole.WallDoor : What(storey, i), Facing.Stone);
				}
				for (int c = 0; c < 4; c++)
				{
					Vector3 at = V(sx[c] * half, 0f, sz[c] * half);
					float left = High(at);
					// Square turrets clasp the corners.
					for (int storey = 0; storey < Math.Max(1, (int)Math.Round(left)); storey++)
					{
						b.Storey = storey;
						b.Add(SacredPart.PierSquare, at + V(0f, storey * StructureBuild.High, 0f), 0f, Facing.Any, V(1.9f, 1f, 1.9f));
					}
				}
				b.Storey = 0;
				b.Cells(PieceRole.Floor, -half, -half, 7, 7, 0f, Facing.Stone);
				// What is left of the upper floors hangs on the best corner.
				for (int storey = 1; storey < floors; storey++)
				{
					b.Storey = storey;
					int reach = Math.Max(1, (int)Math.Round((1f - loss) * 4f) - storey + 2);
					for (int i = 0; i < reach; i++)
					{
						for (int k = 0; k < reach - i; k++)
						{
							Vector3 at = V(crest.x * (half - 1f - i * 2f), storey * StructureBuild.High, crest.z * (half - 1f - k * 2f));
							b.Add(PieceRole.Floor, at, 0f, Facing.Board);
							b.Add(PieceRole.Ceiling, at - V(0f, 0f, 0f), 0f);
						}
					}
				}
				b.Storey = 0;
				b.Add(PieceRole.RubbleHeap, V(-crest.x * 4.4f, 0f, -crest.z * 4.2f), 30f, Facing.Any, V(1.6f));
				b.Add(RuinsPart.FallenWall, V(-crest.x * 1.5f, 0f, -crest.z * 1.2f), b.Random.Between(0f, 360f));
				b.Add(RuinsPart.TimberHeap, V(crest.x * 1.6f, 0f, -crest.z * 4.4f), b.Random.Between(0f, 360f));
				b.Add(RuinsPart.Blocks, V(-crest.x * 4.6f, 0f, crest.z * 1.6f), b.Random.Between(0f, 360f), Facing.Any, V(1.1f));
				if (b.Tick("Grown over"))
				{
					for (int side = 0; side < 4; side++)
					{
						for (int i = 0; i < 4; i++)
						{
							Vector3 at = StructureMath.Turn(V(-5f + i * 3.3f, 0f, half), side * 90f);
							if (High(at) > 1.1f && b.Random.Chance(0.55f)) b.Add(RuinsPart.Ivy, StructureMath.Turn(V(-5f + i * 3.3f, 0f, half + 0.16f), side * 90f), side * 90f, Facing.Any, V(1.2f, b.Random.Between(0.7f, 1.0f), 1.2f));
						}
					}
					if (!b.Is("desert", "ice", "volcanic", "blight")) b.Add(RuinsPart.YoungTree, V(-crest.x * 3f, 0f, crest.z * 4.4f), 0f, Facing.Any, V(1.2f));
				}
			}
			b.Steps(V(0f, 0f, half + 0.2f + StructureBuild.StairRun(up)), 0f, up, 2.4f);
			for (int i = 0; i < 6; i++) b.Add(i % 2 == 0 ? RuinsPart.Blocks : RuinsPart.FallenWall, V(-crest.x * b.Random.Between(8.6f, 10.6f), 0f, -crest.z * (9.5f - i * 3.1f)), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.8f, 1.05f)));
			Overgrow(b, 11.2f, 11.2f, b.Tick("Grown over") ? 14 : 6, b.Tick("Grown over") ? 0.25f : 0f);
		}

		private static void CollapsedTower(StructureBuild b)
		{
			using (b.At(0f, 0f, -4.6f))
			{
				Ruined(b, "tower.round", Vector3.zero, b.Random.Range(4) * 90f, State(b), s => s.With("Floors", 3f + b.Random.Range(2)));
				Overgrow(b, 6.8f, 6.8f, 10, 0.12f);
			}
			// It fell towards the street: great pieces first, then smaller and smaller.
			float x = b.Random.Between(-0.8f, 0.8f);
			for (int i = 0; i < 5; i++)
			{
				float z = 2.6f + i * 1.75f;
				if (i % 2 == 0) b.Add(RuinsPart.FallenWall, V(x + b.Random.Between(-0.8f, 0.8f), 0f, z), 90f + b.Random.Between(-25f, 25f), Facing.Any, V(1.05f - i * 0.10f));
				else
				{
					b.Add(RuinsPart.Blocks, V(x - 1.5f, 0f, z), b.Random.Between(0f, 360f), Facing.Any, V(1f - i * 0.06f));
					b.Add(PieceRole.RubbleHeap, V(x + 1.7f, 0f, z), b.Random.Between(0f, 360f), Facing.Any, V(1.1f - i * 0.1f));
				}
			}
			b.Add(PieceRole.Timbers, V(x + 0.4f, 0f, 11.2f), 70f);
		}

		private static void Minster(StructureBuild b)
		{
			int bays = b.Whole("Bays");
			float standing = b.Number("Standing"), end = -bays * 2f;
			const float half = 5f;
			bool grows = b.Tick("Trees") && !b.Is("desert", "ice", "volcanic", "blight");
			b.Cells(PieceRole.Floor, -4f, end + 1f, 4, bays * 2 - 1, 0.02f, Facing.Stone, null);
			for (int i = 0; i < bays; i++)
			{
				for (int k = -1; k <= 1; k += 2)
				{
					Vector3 at = V(k * half, 0f, -end - 2f - i * 4f);
					bool whole = b.Random.Chance(standing);
					if (whole || b.Random.Chance(0.72f)) b.Add(whole ? (PieceRole)(int)SacredPart.MinsterBay : (PieceRole)((int)SacredPart.MinsterBay + BuiltinPiece.Broken), at, k * 90f);
					else for (int n = -1; n <= 1; n += 2) b.Add(RuinsPart.WallStub, at + V(0f, 0f, n), k * 90f, Facing.Any, V(1f, 1.2f, 1.05f));
					if (whole && b.Random.Chance(0.6f)) b.Add(RuinsPart.Ivy, at + V(k * 0.46f, 0f, 1.3f), k * 90f, Facing.Any, V(1.1f, 1.2f, 1.2f));
					// A buttress stands on whether its wall does or not.
					if (b.Random.Chance(0.8f)) b.Add(SacredPart.MinsterButtress, V(k * (half + 0.35f), 0f, -end - i * 4f), k * 90f, Facing.Any, V(0.9f, b.Random.Between(0.6f, 1f), 0.9f));
					if (b.Random.Chance(0.35f)) b.Add(RuinsPart.Blocks, V(k * b.Random.Between(3.0f, 3.6f), 0.02f, at.z), b.Random.Between(0f, 360f), Facing.Any, V(0.85f));
					if (b.Random.Chance(0.4f)) b.Add(PieceRole.RubbleHeap, V(k * 7.4f, 0f, at.z), b.Random.Between(0f, 360f));
				}
			}
			// The east end: the great window survived everything.
			for (int k = -1; k <= 1; k++) b.Add(k == 0 ? (PieceRole)(int)SacredPart.MinsterBay : (PieceRole)((int)SacredPart.MinsterBay + BuiltinPiece.Broken), V(k * 4f, 0f, end - 0.1f), 180f, Facing.Any, V(k == 0 ? 1.05f : 0.99f, k == 0 ? 1.15f : 1f, 1f));
			// The west front: a door with nothing over it.
			b.Add(SacredPart.MinsterDoor, V(0f, 0f, -end + 0.1f), 0f);
			for (int k = -1; k <= 1; k += 2) b.Add((PieceRole)((int)SacredPart.MinsterBlind + BuiltinPiece.Broken), V(k * 4f, 0f, -end + 0.1f), 0f, Facing.Any, V(0.99f, 1f, 1f));
			SacredTypes.Altar(b, V(0f, 0.02f, end + 1.9f), "Slab");
			b.Add(MonumentsPart.FallenHead, V(1.9f, 0.02f, end + 4f), 30f);
			if (grows)
			{
				b.Add(RuinsPart.YoungTree, V(-2.6f, 0.02f, 0.6f), 0f, Facing.Any, V(1.25f));
				if (bays > 3) b.Add(RuinsPart.YoungTree, V(2.7f, 0.02f, end + 6.4f), 90f, Facing.Any, V(1.0f));
			}
			for (int i = 0; i < 3; i++) b.Add(RuinsPart.Scrub, V((i % 2 == 0 ? 1f : -1f) * 3.2f, 0.02f, -end - 3.5f - i * 3f), i * 70f, Facing.Any, V(0.8f));
			for (int k = -1; k <= 1; k += 2) b.Add(TombsPart.Ledger, V(k * 1.7f, 0.02f, -0.8f));
			b.Street(V(0f, 0f, -end + 4f));
			b.Goal("before the altar", V(0f, 0.02f, end + 3.6f), 0.9f);
		}

		private static void BurntHouse(StructureBuild b)
		{
			int long_ = b.Whole("Long");
			const float half = 3f;
			float x = long_;
			b.Run(RuinsPart.CharredBay, V(-x, 0f, half), V(-1f, 0f, half));
			b.Run(RuinsPart.CharredBay, V(1f, 0f, half), V(x, 0f, half));
			b.Run(RuinsPart.CharredBay, V(x, 0f, half), V(x, 0f, -half));
			b.Run(RuinsPart.CharredBay, V(x, 0f, -half), V(-x, 0f, -half));
			b.Run(RuinsPart.CharredBay, V(-x, 0f, -half), V(-x, 0f, half));
			for (float at = -x + 2f; at <= x - 1.9f; at += 3.2f) for (int k = -1; k <= 1; k += 2) b.Add(RuinsPart.Ash, V(at, 0f, k * 1.2f), k * 90f, Facing.Any, V(0.9f));
			float side = b.Chance(0.5f) ? 1f : -1f;
			b.Add(RuinsPart.ChimneyStack, V(side * (x - 0.95f), 0f, 0f), -side * 90f);
			if (long_ > 3 && b.Chance(0.6f)) b.Add(RuinsPart.ChimneyStack, V(-side * (x - 0.95f), 0f, -0.4f), side * 90f, Facing.Any, V(0.85f, 0.7f, 0.85f));
			b.Add(RuinsPart.CharredHeap, V(-side * 1.5f, 0.02f, -1.5f), b.Random.Between(0f, 360f), Facing.Any, V(0.85f));
			b.Add(RuinsPart.CharredHeap, V(side * 0.7f, 0f, half + 2.2f), 80f, Facing.Any, V(0.75f));
			b.Add(PieceRole.Barrel, V(-x - 0.8f, 0f, half + 0.5f));
			b.Add(TombsPart.Coffer, V(-side * (x - 0.9f), 0.03f, 1.9f), 20f, Facing.Any, V(0.8f));
			if (b.Tick("Smoking"))
			{
				b.Smoke(V(-side * 1.5f, 0.7f, -1.5f), 1.1f);
				b.Light(MarkKind.Embers, V(-side * 1.5f, 0.5f, -1.4f), 1.2f);
				b.Light(MarkKind.Embers, V(side * 1.2f, 0.2f, 0.8f), 0.8f);
			}
			b.Street(V(0f, 0f, 6f));
			b.Goal("on the hearth", V(side * (x - 2.1f), 0.05f, 0.4f), 1.2f);
		}
	}
}
