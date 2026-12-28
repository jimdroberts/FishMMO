using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>What is left of the others.</summary>
	internal static partial class RuinsTypes
	{
		private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

		private static Vector3 V(float s) => new Vector3(s, s, s);

		internal static void Add(List<StructureType> list)
		{
			Stones(list);
			Buildings(list);
			Places(list);
		}

		private static readonly string[] States = { "Falling", "Fallen", "Nearly gone" };

		private static float State(StructureBuild b) => new[] { 0.45f, 0.65f, 0.85f }[b.Whole("State")] + b.Random.Between(-0.05f, 0.05f);

		/// <summary>
		/// Builds another type, lets it fall down by itself, and puts what stands into this one. Only that part decays, not
		/// what stands round it.
		/// </summary>
		private static void Ruined(StructureBuild b, string type, Vector3 at, float yaw, float decay, Action<StructureSpec> set = null, bool goals = false)
		{
			var spec = new StructureSpec { Type = type, Style = b.Style.Id, Seed = (int)(b.Random.Next() >> 1), Decay = decay };
			set?.Invoke(spec);
			StructureBuilt built = StructureGenerator.Make(spec, b.Style);
			if (built.Cold) b.Built.Cold = true;
			int storey = b.Storey;
			using (b.At(at, yaw))
			{
				foreach (StructurePiece piece in built.Pieces)
				{
					b.Storey = piece.Storey;
					b.Add(piece.Role, piece.Position, piece.Yaw, piece.Facing, piece.Scale);
				}
				foreach (LoweredGround dug in built.Lowered) b.Lower(dug.X0, dug.Z0, dug.X1, dug.Z1, dug.Depth);
				if (goals) foreach (StructureGoal goal in built.Goals) b.Goal(goal.Name, goal.Point, goal.Reach);
			}
			b.Storey = storey;
		}

		/// <summary>Scrub, drifts, blocks and now and then a tree on a ring round a ruin.</summary>
		private static void Overgrow(StructureBuild b, float x, float z, int count, float trees = 0.2f)
		{
			bool dry = b.Is("desert", "volcanic", "ice", "blight");
			for (int i = 0; i < count; i++)
			{
				float a = i * 360f / count + b.Random.Between(-12f, 12f);
				Vector3 at = StructureMath.Turn(V(0f, 0f, 1f), a);
				// On the edge of a rectangle, not of a circle.
				float reach = 1f / Math.Max(Math.Abs(at.x) / x, Math.Abs(at.z) / z);
				at *= reach;
				float roll = b.Random.Value(), yaw = b.Random.Between(0f, 360f);
				if (roll < trees && !dry) b.Add(RuinsPart.YoungTree, at, yaw, Facing.Any, V(b.Random.Between(0.7f, 1.1f)));
				else if (roll < 0.5f) b.Add(dry ? RuinsPart.Drift : RuinsPart.Scrub, at, yaw, Facing.Any, V(b.Random.Between(0.8f, 1.3f)));
				else if (roll < 0.72f) b.Add(RuinsPart.Blocks, at, yaw, Facing.Any, V(b.Random.Between(0.7f, 1f)));
				else if (roll < 0.86f) b.Add(RuinsPart.Drift, at, yaw, Facing.Any, V(b.Random.Between(0.8f, 1.2f)));
			}
		}

		// ── Stones ──

		private static void Stones(List<StructureType> list)
		{
			list.Add(new StructureType("ruin.broken-column", "Broken column", "A column that lost its upper half, the rest lying beside it or long since carried off.", b =>
				{
					float y = MonumentsTypes.Stage(b, Vector3.zero, 0.75f, 1, 0.35f);
					MonumentsPart shaft = b.Random.Pick(MonumentsPart.ShaftPlain, MonumentsPart.ShaftFluted, MonumentsPart.ShaftEight, MonumentsPart.ShaftTwisted);
					Stump(b, V(0f, y, 0f), shaft, b.Number("Height"));
					if (b.Tick("Pieces"))
					{
						float side = b.Chance(0.5f) ? 1f : -1f;
						b.Add(MonumentsPart.FallenShaft, V(side * 2.3f, 0f, 0.4f), b.Random.Between(-30f, 30f));
						b.Add(MonumentsPart.FallenHead, V(-side * 1.4f, 0f, 1.2f), b.Random.Between(0f, 360f));
					}
					b.Add(RuinsPart.Scrub, V(-0.9f, 0f, -1.1f), 40f, Facing.Any, V(0.7f));
				}).InPlaceOf("BrokenColumn").Size(9f, 6f, 5f).Budget(12000, 6)
				.Number("Height", 0.8f, 3f, 0f, "Of what stands, metres. 0 lets the seed choose.").Tick("Pieces", true, "The rest of it lies round about."));
			list.Add(new StructureType("ruin.fallen-column", "Fallen column", "A whole column in the grass, its drums still in a row as they fell.", b =>
				{
					int count = b.Whole("Columns");
					for (int i = 0; i < count; i++)
					{
						using (b.At(V(0f, 0f, (i - (count - 1) * 0.5f) * 2.1f), b.Random.Between(-9f, 9f)))
						{
							b.Add(MonumentsPart.FallenShaft, V(-1.7f, 0f, 0f), 90f + b.Random.Between(-5f, 5f));
							b.Add(MonumentsPart.FallenShaft, V(1.6f, 0f, 0.1f), 90f + b.Random.Between(-14f, 14f));
							b.Add(MonumentsPart.FallenHead, V(4.1f, 0f, b.Random.Between(-0.4f, 0.4f)), b.Random.Between(0f, 360f));
							b.Add(MonumentsPart.ColumnFoot, V(-4.2f, 0f, 0f), 0f, Facing.Any, V(1.1f));
						}
					}
					b.Add(RuinsPart.Scrub, V(-0.1f, 0f, -count * 1.05f - 0.4f), 0f, Facing.Any, V(0.8f));
				}).InPlaceOf("FallenColumn").Size(12f, 10f, 3f).Budget(20000, 5).Whole("Columns", 1, 3, 0, "0 lets the seed choose."));
			list.Add(new StructureType("ruin.rubble-pile", "Rubble pile", "What a wall, a chimney or a roof looks like afterwards.", b =>
				{
					string kind = b.Choice("Kind");
					Enum heap = kind == "Stone" ? RuinsPart.Blocks : kind == "Bricks" ? RuinsPart.BrickHeap : (Enum)RuinsPart.TimberHeap;
					int count = b.Whole("Heaps");
					for (int i = 0; i < count; i++) b.Add(i % 3 == 2 && kind == "Stone" ? PieceRole.RubbleHeap : heap, i == 0 ? Vector3.zero : StructureMath.Turn(V(0f, 0f, 1.55f + 0.12f * i), i * 137f), b.Random.Between(0f, 360f), Facing.Any, V(i == 0 ? 1.25f : b.Random.Between(0.65f, 1f)));
					if (kind != "Timber") b.Add(RuinsPart.Drift, V(0f, -0.02f, 0f), b.Random.Between(0f, 360f), Facing.Any, V(1.35f, 0.9f, 1.35f));
				}).InPlaceOf("RubblePile").Size(9f, 9f, 2.5f).Budget(18000, 7)
				.Choice("Kind", new[] { "Stone", "Bricks", "Timber" }, -1, "What it was.").Whole("Heaps", 1, 5, 0, "0 lets the seed choose."));
			list.Add(new StructureType("ruin.toppled-statue", "Toppled statue", "The feet still stand on their plinth. The rest lies in the grass before it, looking up.", b =>
				{
					float y = MonumentsTypes.Stage(b, V(0f, 0f, -1.6f), 1.1f, 1 + b.Random.Range(2), 0.4f);
					b.Add(MonumentsPart.PlinthSquare, V(0f, y, -1.6f), 0f, Facing.Any, V(1.25f, 1.1f, 1.25f));
					y += MonumentsParts.PlinthHigh * 1.1f;
					b.Add(RuinsPart.StatueStump, V(0f, y, -1.6f));
					float side = b.Chance(0.5f) ? 0f : 180f;
					b.Add(RuinsPart.FallenStatue, V(0f, 0f, 1.6f), side + b.Random.Between(-20f, 20f));
					b.Add(RuinsPart.Scrub, V(1.9f, 0f, -2.6f), 30f);
					b.Add(RuinsPart.Blocks, V(-2.3f, 0f, -0.5f), b.Random.Between(0f, 360f), Facing.Any, V(0.6f));
				}).InPlaceOf("RuinedStatue").Size(8f, 9f, 5f).Budget(26000, 6));
			list.Add(new StructureType("ruin.colossal-hand", "Colossal hand", "A stone hand as high as a house, reaching out of the ground. Nobody has dug for the rest.", b =>
				{
					b.Add(RuinsPart.FallenHand, Vector3.zero, b.Random.Between(-30f, 30f), Facing.Any, V(b.Number("Size")));
					if (b.Tick("Finger")) b.Add(MonumentsPart.FallenShaft, V(2.7f, 0f, 1.4f), 70f, Facing.Any, V(0.6f));
					b.Add(RuinsPart.Drift, V(-1.6f, 0f, 1.3f), 30f);
					b.Add(RuinsPart.Scrub, V(1.7f, 0f, -1.4f), 0f);
				}).Size(9f, 8f, 5f).Budget(12000, 5).Number("Size", 1f, 1.7f, 0f, "0 lets the seed choose.").Tick("Finger", true, "What broke off lies beside it."));
			list.Add(new StructureType("ruin.column-field", "Field of columns", "Rows of columns, some whole, most not, and one stretch of beam that never came down.", ColumnField)
				.Size(26f, 23f, 7f).Budget(170000, 11).Walked()
				.Whole("Long", 4, 7, 0, "Columns in a row. 0 lets the seed choose.").Whole("Rows", 2, 5, 0, "0 lets the seed choose.").Number("Standing", 0.15f, 0.8f, 0f, "How many are whole. 0 lets the seed choose."));
			list.Add(new StructureType("ruin.wall", "Ruined wall", "A wall that stands in some places, leans in none, and is gone in others.", b => WallLine(b, false))
				.InPlaceOf("RuinedWall").Size(24f, 6f, 5f).Budget(60000, 12)
				.Whole("Long", 3, 10, 0, "Lengths of 2 m. 0 lets the seed choose.").Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.overgrown-wall", "Overgrown wall", "More ivy than wall. Trees have come up where the other side was.", b => WallLine(b, true))
				.In("temperate", "forest", "jungle", "swamp", "elven").Size(24f, 9f, 8f).Budget(130000, 12)
				.Whole("Long", 3, 10, 0, "Lengths of 2 m. 0 lets the seed choose.").Choice("State", States, -1, "How far it has come down."));
			list.Add(new StructureType("ruin.broken-arch", "Broken arch", "Half an arch over an old road; its other half lies under it.", b =>
				{
					b.Add(RuinsPart.BrokenArch, Vector3.zero, b.Chance(0.5f) ? 180f : 0f);
					for (int k = -1; k <= 1; k += 2) b.Add(RuinsPart.WallStub, V(k * 3.7f, 0f, 0f), 0f);
					b.Add(RuinsPart.Blocks, V(b.Random.Between(-1f, 1f), 0f, 1.5f), b.Random.Between(0f, 360f), Facing.Any, V(0.85f));
					b.Add(RuinsPart.Drift, V(2.8f, 0f, -1.4f), 20f);
					for (int z = -3; z <= 3; z++) for (int x = 0; x < 2; x++) if (b.Random.Chance(0.6f)) b.Add(PieceRole.PathStone, V(x - 0.5f, 0f, z), 90f * b.Random.Range(4));
					if (b.Tick("Ivy")) b.Add(RuinsPart.Ivy, V(3.7f, -0.6f, 0.28f), 0f, Facing.Any, V(0.8f, 0.6f, 1f));
				}).Size(11f, 8f, 6f).Budget(14000, 9).Tick("Ivy", true, "Something green on it."));
		}

		/// <summary>The lower part of a column: foot, shaft, and a broken top.</summary>
		private static void Stump(StructureBuild b, Vector3 at, MonumentsPart shaft, float tall, float thick = 1f)
		{
			b.Add(MonumentsPart.ColumnFoot, at, 0f, Facing.Any, V(thick));
			b.Add((PieceRole)((int)shaft + BuiltinPiece.Broken), at + V(0f, MonumentsParts.FootHigh * thick, 0f), b.Random.Range(8) * 45f, Facing.Any, V(thick, tall / 1.8f, thick));
		}

		private static void ColumnField(StructureBuild b)
		{
			int along = b.Whole("Long"), rows = b.Whole("Rows");
			const float step = 3f;
			int wide = ((int)((along - 1) * step + 3f) + 1) / 2 * 2, deep = ((int)((rows - 1) * step + 3f) + 1) / 2 * 2;
			MonumentsTypes.Platform(b, Vector3.zero, wide, deep);
			b.Steps(V(0f, 0f, deep * 0.5f + StructureBuild.StairRun(0.4f)), 0f, 0.4f, 4f);
			MonumentsPart shaft = b.Random.Pick(MonumentsPart.ShaftPlain, MonumentsPart.ShaftFluted, MonumentsPart.ShaftEight), head = b.Random.Pick(MonumentsPart.HeadPlain, MonumentsPart.HeadScroll, MonumentsPart.HeadLotus);
			const float tall = 3.4f;
			var whole = new bool[along, rows];
			float standing = b.Number("Standing"), top = 0f;
			// The beam that stayed up needs its two columns.
			int beamAt = b.Random.Range(along - 1), beamRow = b.Random.Range(rows);
			Vector3 At(int i, int r) => V((i - (along - 1) * 0.5f) * step, 0.4f, (r - (rows - 1) * 0.5f) * step);
			for (int r = 0; r < rows; r++)
			{
				for (int i = 0; i < along; i++)
				{
					Vector3 at = At(i, r);
					whole[i, r] = b.Random.Chance(standing) || r == beamRow && (i == beamAt || i == beamAt + 1);
					if (whole[i, r]) top = MonumentsTypes.Pillar(b, at, shaft, head, tall);
					else if (b.Random.Chance(0.75f)) Stump(b, at, shaft, b.Random.Between(0.5f, 2.6f));
					else b.Add(MonumentsPart.ColumnFoot, at);
				}
			}
			Vector3 a = At(beamAt, beamRow), c = At(beamAt + 1, beamRow);
			b.Run(MonumentsPart.Architrave, V(a.x, top, a.z), V(c.x, top, c.z), step);
			for (int i = 0; i < along - 1; i++)
			{
				// Between the rows, clear of the middle: the way through stays open.
				for (int r = 0; r < rows - 1; r++)
				{
					Vector3 at = At(i, r) + V(step * 0.5f, 0f, step * 0.5f);
					if (Math.Abs(at.x) < 1.6f) continue;
					float roll = b.Random.Value();
					if (roll < 0.25f) b.Add(MonumentsPart.FallenHead, at, b.Random.Between(0f, 360f));
					else if (roll < 0.45f) b.Add(RuinsPart.Blocks, at, b.Random.Between(0f, 360f), Facing.Any, V(0.75f));
					else if (roll < 0.6f) b.Add(RuinsPart.Scrub, at, b.Random.Between(0f, 360f), Facing.Any, V(0.8f));
				}
			}
			for (int k = -1; k <= 1; k += 2)
			{
				b.Add(MonumentsPart.FallenShaft, V(k * (wide * 0.5f - 2.4f), 0f, -k * (deep * 0.5f + 1.3f)), 90f + b.Random.Between(-15f, 15f));
				b.Add(RuinsPart.Drift, V(k * (wide * 0.5f + 0.4f), 0f, b.Random.Between(-1f, 1f) * deep * 0.3f), 90f, Facing.Any, V(1f, 1.2f, 1f));
			}
			b.Street(V(0f, 0f, deep * 0.5f + 3f));
			b.Goal("among the columns", V(0f, 0.4f, 0f), 1.6f);
		}

		private static void WallLine(StructureBuild b, bool green)
		{
			int long_ = b.Whole("Long");
			float gone = new[] { 0.15f, 0.4f, 0.7f }[b.Whole("State")];
			for (int i = 0; i < long_; i++)
			{
				float x = (i - (long_ - 1) * 0.5f) * 2f, roll = b.Random.Value();
				bool stub = roll < gone;
				if (stub) b.Add(RuinsPart.WallStub, V(x, 0f, 0f), b.Random.Chance(0.5f) ? 180f : 0f, Facing.Any, V(1f, 1f, 0.75f));
				else if (roll < gone + (1f - gone) * 0.55f) b.Add((PieceRole)((int)(b.Random.Chance(0.35f) ? PieceRole.WallWindow : PieceRole.Wall) + BuiltinPiece.Broken), V(x, 0f, 0f), 0f, Facing.Stone);
				else b.Add(b.Random.Chance(0.3f) ? PieceRole.WallSlit : PieceRole.Wall, V(x, 0f, 0f), 0f, Facing.Stone);
				if (!stub && b.Random.Chance(green ? 0.9f : 0.15f)) b.Add(RuinsPart.Ivy, V(x + b.Random.Between(-0.3f, 0.3f), 0f, 0.16f), 0f, Facing.Any, V(1f, b.Random.Between(0.55f, 0.85f), 1.2f));
				if (!stub && green && b.Random.Chance(0.6f)) b.Add(RuinsPart.Ivy, V(x + b.Random.Between(-0.3f, 0.3f), 0f, -0.16f), 180f, Facing.Any, V(1f, b.Random.Between(0.5f, 0.8f), 1.2f));
				if (b.Random.Chance(0.35f)) b.Add(RuinsPart.Blocks, V(x, 0f, (b.Random.Chance(0.5f) ? 1f : -1f) * b.Random.Between(1.2f, 1.6f)), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.55f, 0.85f)));
				if (green && b.Random.Chance(0.4f)) b.Add(b.Random.Chance(0.35f) ? RuinsPart.YoungTree : RuinsPart.Scrub, V(x + 0.9f, 0f, b.Random.Between(-2.6f, -1.8f)), b.Random.Between(0f, 360f), Facing.Any, V(b.Random.Between(0.8f, 1.15f)));
			}
			if (b.Chance(0.5f)) b.Add(RuinsPart.FallenWall, V((b.Chance(0.5f) ? 1f : -1f) * Math.Max(0f, long_ - 3f), 0f, 1.2f), b.Random.Between(-20f, 20f), Facing.Any, V(0.75f));
			b.Add(RuinsPart.Drift, V(long_ * 0.5f, 0f, -0.8f), 10f);
		}
	}
}
