using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Structures
{
	/// <summary>Walls with a walk on them, and banks and palisades to hold a place with.</summary>
	internal static partial class WallsTypes
	{
		private const float High = StructureBuild.High;

		/// <summary>Where the walk of a curtain wall lies: the towers of a castle have their doors at the same height.</summary>
		private static float WalkHeight(int storeys) => StructureMeasures.Plinth + storeys * High;

		private static void Ramparts(List<StructureType> list)
		{
			list.Add(Lined(new StructureType("wall.curtain", "Curtain wall", "A castle's wall, two metres thick, with battlements before its walk.", CurtainWall), 13f, 4f, 48f)
				.InPlaceOf("WallSegment").Budget(90000).Size(52f, 30f, 13f)
				.Whole("Walk", 1, 2, 0, "Storeys under the walk. 0 lets the seed choose.")
				.Choice("Head", new[] { "Flush", "Corbels" }, -1, "Whether the battlements stand over the wall's face or out before it.")
				.Tick("Stairs", true, "Stone stairs up its inside where it is long enough."));
			list.Add(Lined(new StructureType("wall.town", "Town wall", "A town's wall with a roofed gallery of timber along its walk.", TownWall), 11f, 6f, 48f)
				.Budget(110000).Size(52f, 30f, 11f)
				.Tick("Stairs", true, "Stone stairs up its inside where it is long enough."));
			list.Add(Lined(new StructureType("wall.border", "Border wall", "A great brick wall between two countries: six metres broad on top, battlements on both sides, a watch-house over the line.", BorderWall), 16f, 8f, 60f, false)
				.InPlaceOf("LinearBrickBarrier").Budget(130000).Size(64f, 38f, 16f)
				.Tick("Watch-house", true, "A roofed house on the wall's middle.")
				.Tick("Stairs", true, "A stair up its inside where it is long enough."));
			list.Add(new StructureType("wall.border-fort", "Border fort", "A square fort of brick on the line of the border wall: a walk all round, corner turrets, a gate and a yard.", BorderFort)
				.InPlaceOf("LinearBrickFort").Size(26f, 28f, 14f).Budget(170000, 16).Walked()
				.Whole("Breadth", 8, 10, 0, "Cells of 2 m along a side. 0 lets the seed choose."));
			list.Add(Lined(new StructureType("wall.earth-bank", "Earth bank", "A turfed bank with stakes in its slope.", EarthBank), 5f, 6f, 48f, false)
				.InPlaceOf("LinearEarthBank").Budget(70000).Size(54f, 32f, 5f)
				.Choice("Head", new[] { "Bare", "Stakes", "Palisade" }, -1, "What stands on it."));
			list.Add(Lined(new StructureType("wall.palisade", "Palisade", "Logs side by side, sharpened, tied to rails.", b => Lay(b, new Fence { Panel = WallsPart.Palisade, Corner = WallsPart.PalisadePost, End = WallsPart.PalisadePost, GatePost = WallsPart.PalisadePost, Leaf = WallsPart.PalisadeGateLeaf, GateWide = 3.2f, Hinge = 0.22f, Double = true })), 5f)
				.InPlaceOf("PalisadeSegment").Budget(40000));
			list.Add(Lined(new StructureType("wall.palisade-walk", "Palisade with a walk", "Tall logs with a walk of planks behind them, stairs up to it and lookouts at its corners.", PalisadeWalk), 9f, 6f, 48f)
				.Budget(90000).Size(54f, 32f, 10f).Walked());
			list.Add(new StructureType("wall.ruined", "Ruined wall", "What is left of a curtain wall: broken lengths, gaps, heaps of its own stone.", RuinedWall)
				.Number("Length", 6f, 40f, 0f, "How long it was. 0 lets the seed choose.")
				.Number("Standing", 0f, 1f, -1f, "How much of it still stands.")
				.Size(44f, 9f, 10f).Budget(90000));
			list.Add(new StructureType("wall.stair", "Wall stair", "Stone stairs up to a wall's walk, with a landing at their head.", WallStair)
				.InPlaceOf("WallStair").Size(16f, 6f, 9f).Budget(30000).Walked()
				.Whole("Walk", 1, 2, 0, "Storeys under the walk it leads to. 0 lets the seed choose.")
				.Tick("Mirrored", false, "Climbs to the other side."));
		}

		/// <summary>
		/// One leg of a curtain wall in its own space: x along it, outside towards +z. Its masonry runs from −half to half; where
		/// it turns a corner the battlements go on round the corner's block.
		/// </summary>
		private static void CurtainLeg(StructureBuild b, float half, int walk, bool corbels, bool before, bool after, bool gate, bool ends, bool battlements)
		{
			float top = WalkHeight(walk), line = 1f + (corbels ? 0.5f : 0f) - 0.24f;
			int storey = b.Storey;
			for (int i = 0; i <= walk; i++)
			{
				b.Storey = storey + i;
				float y = i * High;
				// A low course makes up the height between the last storey and the walk.
				var scale = new Vector3(1f, i == walk ? StructureMeasures.Plinth / High : 1f, 1f);
				bool way = gate && i == 0;
				if (way)
				{
					Course(-half, -2f);
					Course(2f, half);
					b.Add(WallsPart.CurtainGate, 0f, 0f, 0f);
				}
				else Course(-half, half);
				if (ends)
				{
					if (!before) b.Add(WallsPart.CurtainEnd, new Vector3(-half, y, 0f), 180f, Facing.Any, scale);
					if (!after) b.Add(WallsPart.CurtainEnd, new Vector3(half, y, 0f), 0f, Facing.Any, scale);
				}
				if (i > 0) b.Run(WallsPart.CurtainBand, new Vector3(-half, y, 0f), new Vector3(half, y, 0f));

				void Course(float from, float to)
				{
					float length = to - from;
					if (length < 0.05f) return;
					int count = Math.Max(1, (int)Math.Round(length / 2f));
					for (int n = 0; n < count; n++)
					{
						bool slit = i < walk && n % 3 == 1 && count > 2;
						b.Add(slit ? WallsPart.CurtainSlit : WallsPart.CurtainWall, new Vector3(from + length * (n + 0.5f) / count, y, 0f), 0f, Facing.Any, new Vector3(length / count * 0.5f, scale.y, 1f));
						if (i == 0) b.Add(WallsPart.CurtainBatter, new Vector3(from + length * (n + 0.5f) / count, 0f, 0f), 0f, Facing.Any, new Vector3(length / count * 0.5f, 1f, 1f));
					}
				}
			}
			b.Storey = storey + walk;
			b.Run(WallsPart.CurtainWalk, new Vector3(-half, top, 0f), new Vector3(half, top, 0f));
			if (corbels) b.Run(WallsPart.CurtainCorbels, new Vector3(-half, top, 0f), new Vector3(half, top, 0f));
			if (!battlements) return;
			b.Run(PieceRole.Battlement, new Vector3(-half - (before ? 1f + line : 0f), top, line), new Vector3(half + (after ? 1f + line : 0f), top, line));
			if (after) b.Add(PieceRole.BattlementCorner, half + 1f + line, top, line);
			if (!ends) return;
			if (!before) b.Add(PieceRole.Parapet, new Vector3(-half + 0.2f, top, 0f), 270f, Facing.Stone, new Vector3(0.95f, 1f, 1f));
			if (!after) b.Add(PieceRole.Parapet, new Vector3(half - 0.2f, top, 0f), 90f, Facing.Stone, new Vector3(0.95f, 1f, 1f));
		}

		/// <summary>The square block where two legs meet, its own corner towards the leg's right and front.</summary>
		private static void CurtainTurn(StructureBuild b, Vector3 at, float yaw, int walk, bool corbels)
		{
			using (b.At(at, yaw))
			{
				for (int i = 0; i <= walk; i++)
				{
					b.Storey = i;
					b.Add(WallsPart.CurtainCorner, new Vector3(0f, i * High, 0f), 0f, Facing.Any, new Vector3(1f, i == walk ? StructureMeasures.Plinth / High : 1f, 1f));
				}
				b.Storey = 0;
				b.Add(WallsPart.CurtainBatterCorner, 0f, 0f, 0f);
				b.Storey = walk;
				float top = WalkHeight(walk);
				b.Add(PieceRole.Floor, new Vector3(0f, top, 0f), 0f, Facing.Stone, new Vector3(1.04f, 1f, 1.04f));
				if (corbels)
				{
					b.Add(WallsPart.CurtainCorbels, 0f, top, 0f);
					b.Add(WallsPart.CurtainCorbels, 0f, top, 0f, 90f);
					b.Add(PieceRole.Floor, new Vector3(1.26f, top - 0.004f, 1.26f), 0f, Facing.Stone, new Vector3(0.29f, 1f, 0.29f));
				}
			}
		}

		/// <summary>Both legs, all four, or the one, with their corners; then a stair where one fits.</summary>
		private static void Curtains(StructureBuild b, int walk, bool corbels, bool stairs, bool battlements, Action<Leg, float> over = null)
		{
			List<Leg> legs = Legs(b, true, 14f);
			bool ends = b.Tick("Ends"), climbed = false;
			float run = StructureBuild.StairRun(WalkHeight(walk));
			foreach (Leg leg in legs)
			{
				float from = leg.TurnsBefore ? 1f : 0f, to = leg.TurnsAfter ? 1f : 0f, length = leg.Length - from - to;
				Vector3 along = StructureMath.Unit(leg.To - leg.From), middle = leg.From + along * (from + length * 0.5f);
				bool gate = leg.Gate && length >= 7.9f;
				b.Storey = 0;
				using (b.At(middle, leg.Yaw))
				{
					CurtainLeg(b, length * 0.5f, walk, corbels, leg.TurnsBefore, leg.TurnsAfter, gate, ends, battlements);
					if (gate) TownDoors(b, "inside the gate");
					b.Storey = walk;
					over?.Invoke(leg, length * 0.5f);
					// The stair needs its run, a landing and, beside a gate, a side of its own.
					float room = gate ? length * 0.5f - 2.3f : length;
					if (stairs && !climbed && room > run + 2.4f)
					{
						climbed = true;
						float end = -length * 0.5f + 0.4f + (leg.TurnsBefore ? 1.2f : 0f);
						if (end + run + 2f > (gate ? -2.2f : length * 0.5f)) end = -length * 0.5f + 0.3f;
						InnerStair(b, end, walk);
						b.Goal("the walk", new Vector3(0f, WalkHeight(walk), -0.2f), 1f);
					}
				}
				if (leg.TurnsAfter) CurtainTurn(b, leg.To, leg.Yaw, walk, corbels);
			}
			b.Storey = 0;
		}

		/// <summary>Stairs along the inside of a wall that end at x with a landing beside the walk.</summary>
		private static void InnerStair(StructureBuild b, float end, int walk)
		{
			float top = WalkHeight(walk), run = StructureBuild.StairRun(top);
			const float wide = 1.8f, z = -1.06f - wide * 0.5f;
			b.Storey = 0;
			b.Landing(new Vector3(end, top, z), 90f, wide, 1.6f, top);
			b.Steps(new Vector3(end + 1.6f + run - 1.6f, 0f, z), 90f, top, wide);
			b.Street(new Vector3(end + run + 1.2f, 0f, z));
		}

		private static void TownDoors(StructureBuild b, string goal)
		{
			b.Storey = 0;
			b.Door(WallsPart.TownGateLeaf, new Vector3(-1.39f, 0.03f, 0.35f), 0f, 88f);
			b.Door(WallsPart.TownGateLeaf, new Vector3(1.39f, 0.03f, 0.35f), 180f, -88f);
			for (int k = -1; k <= 1; k += 2) b.Add(PieceRole.Torch, k * 1.95f, 1.95f, 1.06f);
			b.Goal(goal, new Vector3(0f, 0.02f, -2.4f));
		}

		private static void CurtainWall(StructureBuild b)
		{
			Curtains(b, b.Whole("Walk"), b.Choice("Head") == "Corbels", b.Tick("Stairs"), true);
		}

		private static void TownWall(StructureBuild b)
		{
			Facing cover = b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle;
			Curtains(b, 1, true, b.Tick("Stairs"), false, (leg, half) =>
			{
				// The gallery: boards with openings to the outside, posts and a rail to the inside, a roof of its own.
				float top = WalkHeight(1), from = -half, to = half, length = to - from;
				int cells = Math.Max(1, (int)Math.Round(length / 2f));
				float each = length / cells;
				string pattern = "";
				for (int i = 0; i < cells; i++) pattern += i % 2 == 0 ? 'L' : b.Is("cold") ? '#' : 'L';
				b.Walls(new Vector3(from, top, 1.24f), new Vector3(to, top, 1.24f), pattern, Facing.Timber);
				for (int i = 0; i <= cells; i++)
				{
					b.Add(PieceRole.DeckPost, new Vector3(from + each * i, top, -0.95f), 180f, Facing.Any, new Vector3(1f, High / 2.62f, 1f));
				}
				b.Storey = 2;
				var scale = new Vector3(each * 0.5f, 1f, 1f);
				for (int i = 0; i < cells; i++)
				{
					float x = from + each * (i + 0.5f);
					for (int side = -1; side <= 1; side += 2)
					{
						for (int n = 0; n < 2; n++)
						{
							float tx = x + (n - 0.5f) * each * 0.5f;
							b.Add(PieceRole.RoofSlope, new Vector3(tx, top + High + 0.05f, 0.145f + side * 0.75f), side > 0 ? 0f : 180f, cover, new Vector3(each * 0.5f, 1f, 1.5f));
						}
					}
					b.Add(PieceRole.RoofRidge, new Vector3(x - each * 0.25f, top + High + 1.05f, 0.145f), 0f, cover, new Vector3(each, 1f, 1f));
					b.Add(PieceRole.RoofRidge, new Vector3(x + each * 0.25f, top + High + 1.05f, 0.145f), 0f, cover, new Vector3(each, 1f, 1f));
				}
				if (!leg.TurnsAfter) return;
				// Two galleries meet under a pointed roof of the corner's own.
				b.Storey = 1;
				float middle = half + 1f, outer = middle + 1.24f;
				b.Walls(new Vector3(half, top, 1.24f), new Vector3(outer, top, 1.24f), "L", Facing.Timber);
				b.Walls(new Vector3(outer, top, 1.24f), new Vector3(outer, top, -1f), "L", Facing.Timber);
				b.Add(PieceRole.CornerPost, new Vector3(outer, top, 1.24f), 0f, Facing.Timber);
				b.Storey = 2;
				b.Roof(new Vector3(middle + 0.12f, top + High, 0.12f), 2, 2, RoofForm.Hip, 1.35f, cover);
			});
		}

		/// <summary>One leg of the border wall: two faces of brick six metres apart, a paved walk, battlements on both sides.</summary>
		private static void BorderLeg(StructureBuild b, float half, float broad, int storeys, bool closeLeft, bool closeRight, Func<int, bool> inner = null)
		{
			int cells = Math.Max(2, (int)Math.Round(half));
			float each = half / cells * 2f, top = storeys * High;
			string plain = new string('#', cells);
			for (int i = 0; i < storeys; i++)
			{
				b.Storey = i;
				string front = "";
				for (int n = 0; n < cells; n++) front += i == storeys - 1 && n % 3 == 1 ? 's' : '#';
				float y = i * High;
				b.Walls(new Vector3(-half, y, broad), new Vector3(half, y, broad), front, Facing.Brick, false);
				b.Walls(new Vector3(half, y, -broad), new Vector3(-half, y, -broad), plain, Facing.Brick, false);
				string side = new string('#', (int)Math.Round(broad));
				if (closeRight) b.Walls(new Vector3(half, y, broad), new Vector3(half, y, -broad), side, Facing.Brick, false);
				if (closeLeft) b.Walls(new Vector3(-half, y, -broad), new Vector3(-half, y, broad), side, Facing.Brick, false);
			}
			b.Storey = 0;
			b.Run(PieceRole.Foundation, new Vector3(-half, 0.35f, broad), new Vector3(half, 0.35f, broad), StructureBuild.Cell, Facing.Stone);
			b.Run(PieceRole.Foundation, new Vector3(half, 0.35f, -broad), new Vector3(-half, 0.35f, -broad), StructureBuild.Cell, Facing.Stone);
			b.Storey = storeys;
			for (int n = 0; n < cells; n++)
			{
				float x = -half + each * (n + 0.5f);
				for (int k = 0; k < (int)Math.Round(broad); k++) b.Add(PieceRole.Floor, new Vector3(x, top, -broad + 1f + k * 2f), 0f, Facing.Stone, new Vector3(each * 0.5f + 0.001f, 1f, 1f));
			}
			b.Run(PieceRole.Coping, new Vector3(-half, top - 0.05f, broad), new Vector3(half, top - 0.05f, broad));
			b.Run(PieceRole.Battlement, new Vector3(-half, top, broad - 0.08f), new Vector3(half, top, broad - 0.08f));
			for (int n = 0; n < cells; n++)
			{
				if (inner != null && !inner(n)) continue;
				b.Add(PieceRole.Parapet, new Vector3(half - each * (n + 0.5f), top, -broad + 0.08f), 180f, Facing.Stone, new Vector3(each * 0.5f, 1f, 1f));
			}
		}

		private static void BorderWall(StructureBuild b)
		{
			const float broad = 2f;
			const int storeys = 2;
			const float top = storeys * High;
			List<Leg> legs = Legs(b, false, 18f);
			bool ends = b.Tick("Ends"), house = b.Tick("Watch-house"), stairs = b.Tick("Stairs");
			float run = StructureBuild.StairRun(top);
			for (int l = 0; l < legs.Count; l++)
			{
				Leg leg = legs[l];
				// The legs of a corner run on to its outside; their walks cross there.
				float from = leg.TurnsBefore ? broad : 0f, to = leg.TurnsAfter ? broad : 0f, length = leg.Length - from - to;
				Vector3 along = StructureMath.Unit(leg.To - leg.From);
				float half = length * 0.5f, each = length / Math.Max(2, (int)Math.Round(half));
				bool climb = stairs && l == 0 && length > run + 4f;
				float end = -half + 1.5f;
				using (b.At(leg.From + along * (from + half), leg.Yaw))
				{
					BorderLeg(b, half, broad, storeys, ends && !leg.TurnsBefore, ends && !leg.TurnsAfter, n =>
					{
						// Counted from the right as seen from outside: open where the stair arrives.
						float x = half - each * (n + 0.5f);
						return !climb || x + each * 0.5f < end - 0.05f - 1.7f || x - each * 0.5f > end + 0.05f;
					});
					if (climb)
					{
						b.Storey = 0;
						const float wide = 1.8f, z = -broad - 0.2f - wide * 0.5f;
						b.Landing(new Vector3(end, top, z), 90f, wide, 1.7f, top);
						b.Steps(new Vector3(end + run, 0f, z), 90f, top, wide);
						b.Street(new Vector3(end + run + 1.2f, 0f, z));
						b.Goal("the walk", new Vector3(half - 1f, top, 0f), 1f);
					}
					if (house && l == 0 && length > 7f)
					{
						b.Storey = storeys;
						// Two arches let the walk through it.
						b.Room(new Vector3(climb ? Math.Min(half - 2.2f, 2f) : 0f, top, 0f), 2, 2, "LL", "aa", "oo", "aa", Facing.Brick, false, false);
						b.Storey = storeys + 1;
						b.Roof(new Vector3(climb ? Math.Min(half - 2.2f, 2f) : 0f, top + High, 0f), 2, 2, RoofForm.Hip, 0.9f, Facing.Shingle);
					}
				}
				if (!leg.TurnsAfter) continue;
				using (b.At(leg.To, leg.Yaw))
				{
					for (int i = 0; i < storeys; i++)
					{
						b.Storey = i;
						b.Walls(new Vector3(-broad, i * High, broad), new Vector3(broad, i * High, broad), "##", Facing.Brick, false);
						b.Walls(new Vector3(broad, i * High, broad), new Vector3(broad, i * High, -broad), "##", Facing.Brick, false);
						b.Add(PieceRole.CornerPost, new Vector3(broad, i * High, broad), 0f, Facing.Brick);
					}
					b.Storey = storeys;
					b.Cells(PieceRole.Floor, -broad, -broad, 2, 2, top, Facing.Stone);
					b.Run(PieceRole.Battlement, new Vector3(-broad, top, broad - 0.08f), new Vector3(broad, top, broad - 0.08f));
					b.Run(PieceRole.Battlement, new Vector3(broad - 0.08f, top, broad), new Vector3(broad - 0.08f, top, -broad));
					b.Add(PieceRole.BattlementCorner, broad - 0.08f, top, broad - 0.08f);
				}
			}
			b.Storey = 0;
		}

		private static void BorderFort(StructureBuild b)
		{
			int cells = b.Whole("Breadth");
			float outer = cells, top = High;
			const float deep = 2f;
			// A ring of brick rooms two cells deep would be dear: the rampart is solid, its walk 4 m broad.
			for (int side = 0; side < 4; side++)
			{
				using (b.At(Vector3.zero, side * 90f))
				{
					string front = "";
					for (int i = 0; i < cells; i++) front += side == 0 && (i == cells / 2 - 1 || i == cells / 2) ? 'W' : i % 2 == 1 ? 's' : '#';
					b.Storey = 0;
					b.Walls(new Vector3(-outer, 0f, outer), new Vector3(outer, 0f, outer), front, Facing.Brick, false);
					b.Add(PieceRole.CornerPost, new Vector3(outer, 0f, outer), 0f, Facing.Brick);
					float inner = outer - deep;
					string back = "";
					for (int i = 0; i < cells - 2; i++) back += side == 0 && (i == cells / 2 - 2 || i == cells / 2 - 1) ? '.' : '#';
					b.Walls(new Vector3(inner, 0f, inner), new Vector3(-inner, 0f, inner), back, Facing.Brick, false);
					b.Storey = 1;
					for (int i = 0; i < cells - 1; i++) b.Add(PieceRole.Floor, new Vector3(-outer + 1f + i * 2f, top, outer - 1f), 0f, Facing.Stone);
					b.Run(PieceRole.Coping, new Vector3(-outer, top - 0.05f, outer), new Vector3(outer, top - 0.05f, outer));
					b.Run(PieceRole.Battlement, new Vector3(-outer, top, outer - 0.08f), new Vector3(outer, top, outer - 0.08f));
				}
			}
			// The passage of the gate has walls of its own.
			b.Storey = 0;
			b.Walls(new Vector3(2f, 0f, outer), new Vector3(2f, 0f, outer - deep), "#", Facing.Brick, false);
			b.Walls(new Vector3(-2f, 0f, outer - deep), new Vector3(-2f, 0f, outer), "#", Facing.Brick, false);
			b.Goal("the yard", new Vector3(0f, 0f, 0f), 1f);

			// Pavilions on the corners, open towards the walk.
			b.Storey = 1;
			for (int k = 0; k < 4; k++)
			{
				using (b.At(StructureMath.Turn(new Vector3(outer - 1f, 0f, outer - 1f), k * 90f), k * 90f))
				{
					for (int i = 0; i < 4; i++) b.Add(PieceRole.DeckPost, StructureMath.Turn(new Vector3(0.82f, 0f, 0.82f), i * 90f) + new Vector3(0f, top, 0f), i * 90f, Facing.Any, new Vector3(1f, 1.15f, 1f));
					b.Storey = 2;
					b.Roof(new Vector3(0f, top + 3f, 0f), 1, 1, RoofForm.Hip, 1.7f, Facing.Shingle);
					b.Storey = 1;
				}
			}
			// The gate-house over the way in.
			b.Room(new Vector3(0f, top, outer - 1f), 2, 1, "LL", "a", "..", "a", Facing.Brick, false, false);
			b.Add(PieceRole.WallPost, new Vector3(0f, top, outer - 2f), 180f, Facing.Brick);
			b.Storey = 2;
			b.Roof(new Vector3(0f, top + High, outer - 1f), 2, 1, RoofForm.Gable, 1f, Facing.Shingle, true, Facing.Brick);

			// Stairs from the yard, a flag, stores and a cook fire.
			b.Storey = 0;
			float run = StructureBuild.StairRun(top), wall = outer - deep - 0.2f;
			b.Steps(new Vector3(-wall + 0.9f, 0f, wall - 0.8f - 0.2f), 0f, top, 1.8f);
			b.Landing(new Vector3(-wall + 0.9f, top, wall - 1f - run), 0f, 1.8f, 1.5f, top);
			b.Goal("the walk", new Vector3(-outer + 1f, top, wall - 1f - run - 0.7f));
			b.Goal("the far walk", new Vector3(outer - 1f, top, 0f), 1f);
			b.Goal("over the gate", new Vector3(0f, top, outer - 1f), 0.8f);
			b.Add(PieceRole.Flagpole, 1.5f, 0f, -0.5f);
			b.Swaying(PieceRole.Flag, new Vector3(1.5f, 4f, -0.5f), 90f, 7f, new Vector3(0f, 1f, 0f), 0.25f);
			b.Add(PieceRole.FirePit, 0f, 0f, -wall + 2.5f);
			b.Add(PieceRole.Bench, 1.6f, 0f, -wall + 2.5f, 270f);
			b.Add(PieceRole.WeaponRack, wall - 0.05f, 0f, 1.5f, 270f);
			b.Add(PieceRole.WeaponRack, wall - 0.05f, 0f, -1f, 270f);
			b.Add(PieceRole.Barrel, wall - 0.5f, 0f, -wall + 0.6f, 20f);
			b.Add(PieceRole.Barrel, wall - 1.3f, 0f, -wall + 0.55f, 80f);
			b.Add(PieceRole.Crate, wall - 2.4f, 0f, -wall + 0.1f, 0f);
		}

		private static void EarthBank(StructureBuild b)
		{
			string head = b.Choice("Head");
			foreach (Leg leg in Legs(b, false, 12f))
			{
				using (b.At(leg.Middle, leg.Yaw))
				{
					float half = leg.Length * 0.5f;
					b.Run(WallsPart.EarthBank, new Vector3(-half, 0f, 0f), new Vector3(half, 0f, 0f));
					if (leg.TurnsAfter) b.Add(WallsPart.EarthMound, half, 0f, 0f);
					if (b.Tick("Ends"))
					{
						if (!leg.TurnsBefore) b.Add(WallsPart.EarthMound, -half, 0f, 0f);
						if (!leg.TurnsAfter) b.Add(WallsPart.EarthMound, half, 0f, 0f);
					}
					if (head == "Stakes")
					{
						// A row in the slope, leaning out.
						b.Run(WallsPart.StakeHedge, new Vector3(-half, 0.62f, 1.25f), new Vector3(half, 0.62f, 1.25f));
					}
					else if (head == "Palisade")
					{
						int count = Math.Max(1, (int)Math.Round(half));
						for (int i = 0; i < count; i++) b.Add(WallsPart.Palisade, new Vector3(-half + (i + 0.5f) * half * 2f / count, 1.5f, 0.1f), 0f, Facing.Any, new Vector3(half / count, 0.62f, 1f));
						if (leg.TurnsAfter) b.Add(WallsPart.PalisadePost, new Vector3(half, 1.4f, 0.1f), 0f, Facing.Any, new Vector3(1f, 0.62f, 1f));
					}
				}
			}
		}

		private static void PalisadeWalk(StructureBuild b) => LogWalks(b, Legs(b, true, 14f));

		/// <summary>A palisade with a walk round a rectangle, for a fort: a gate in the front, a stair, lookouts on the corners.</summary>
		internal static void PalisadeYard(StructureBuild b, float x, float z)
		{
			var corners = new[] { new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z), new Vector3(-x, 0f, -z) };
			var legs = new List<Leg>();
			for (int i = 0; i < 4; i++) legs.Add(new Leg { From = corners[i], To = corners[(i + 1) % 4], TurnsBefore = true, TurnsAfter = true, Gate = i == 0 });
			LogWalks(b, legs);
		}

		private static void LogWalks(StructureBuild b, List<Leg> legs)
		{
			const float walk = High, tall = 1.34f;
			var scale = new Vector3(1f, tall, 1f);
			bool climbed = false;
			foreach (Leg leg in legs)
			{
				float half = leg.Length * 0.5f;
				bool gate = leg.Gate && leg.Length > 8f;
				using (b.At(leg.Middle, leg.Yaw))
				{
					b.Storey = 0;
					if (gate)
					{
						Logs(-half, -2f);
						Logs(2f, half);
						b.Add(WallsPart.PalisadeGate, 0f, 0f, 0f, 0f, Facing.Any, new Vector3(1f, 1.05f, 1f));
						b.Door(WallsPart.PalisadeGateLeaf, new Vector3(-1.38f, 0f, 0f), 0f, 95f);
						b.Door(WallsPart.PalisadeGateLeaf, new Vector3(1.38f, 0f, 0f), 180f, -95f);
						b.Goal("inside the gate", new Vector3(0f, 0f, -2.6f));
					}
					else Logs(-half, half);
					for (int k = -1; k <= 1; k += 2)
					{
						if (k < 0 ? leg.TurnsBefore : !leg.TurnsAfter && !b.Tick("Ends")) continue;
						b.Add(WallsPart.PalisadePost, new Vector3(k * half, 0f, 0f), 0f, Facing.Any, new Vector3(1.25f, 1.28f, 1.25f));
					}

					// The walk runs the whole length, over the gate too.
					b.Storey = 1;
					b.Run(WallsPart.PalisadeWalk, new Vector3(-half + (leg.TurnsBefore ? 0.2f : 0f), walk, 0f), new Vector3(half - (leg.TurnsAfter ? 0.2f : 0f), walk, 0f));
					int posts = Math.Max(1, (int)Math.Round(half));
					for (int i = 0; i <= posts; i++)
					{
						float x = -half + half * 2f * i / posts;
						if (gate && Math.Abs(x) < 1.9f || leg.TurnsBefore && i == 0 || leg.TurnsAfter && i == posts) continue;
						// The posts go on through the walk and hold its rail.
						b.Storey = 0;
						b.Add(WallsPart.PalisadePost, new Vector3(x, 0f, -1.64f), 0f, Facing.Any, new Vector3(0.5f, 1.16f, 0.5f));
					}
					b.Storey = 0;
					bool climb = !climbed && half * 2f > (gate ? 14f : 7.5f);
					// Beside a corner the landing ends where the other leg's walk begins.
					float broad = leg.TurnsBefore ? 1.14f : 1.96f, end = -half + (leg.TurnsBefore ? 2.8f : 1.95f);
					if (climb)
					{
						climbed = true;
						b.Add(PieceRole.StairOpen, new Vector3(end + 4f, 0f, -2.68f), 90f);
						b.Add(PieceRole.Floor, new Vector3(end - broad * 0.5f, walk, -2.68f), 0f, Facing.Board, new Vector3(broad * 0.5f, 1f, 1f));
						for (int i = 0; i < 2; i++) b.Add(WallsPart.PalisadePost, new Vector3(end - broad + 0.04f + i * (broad - 0.08f), 0f, -3.6f), 0f, Facing.Any, new Vector3(0.5f, 1.16f, 0.5f));
						b.Street(new Vector3(end + 5.2f, 0f, -2.7f));
						b.Goal("the walk", new Vector3(Math.Min(half - 1.2f, 1f), walk, -0.9f), 0.8f);
						b.Storey = 1;
						b.Add(PieceRole.DeckRail, new Vector3(end - broad * 0.5f, walk, -3.62f), 180f, Facing.Any, new Vector3(broad * 0.5f, 1f, 1f));
					}
					b.Storey = 1;
					int rails = Math.Max(1, (int)Math.Round(half));
					for (int i = 0; i < rails; i++)
					{
						float each = half * 2f / rails, x = -half + each * (i + 0.5f);
						if (climb && x - each * 0.5f < end - 0.05f || leg.TurnsBefore && i == 0 || leg.TurnsAfter && i == rails - 1) continue;
						b.Add(PieceRole.DeckRail, new Vector3(x, walk, -1.64f), 180f, Facing.Any, new Vector3(each * 0.5f, 1f, 1f));
					}
					// Where two legs meet, a roofed lookout on tall posts.
					if (leg.TurnsAfter)
					{
						using (b.At(new Vector3(half - 0.95f, 0f, -0.95f)))
						{
							b.Storey = 0;
							for (int i = 1; i < 4; i++) b.Add(PieceRole.DeckPost, StructureMath.Turn(new Vector3(0.7f, 0f, 0.7f), i * 90f), i * 90f, Facing.Any, new Vector3(1.1f, (walk - 0.2f) / 2.62f, 1.1f));
							b.Storey = 1;
							for (int i = 0; i < 4; i++) b.Add(PieceRole.DeckPost, StructureMath.Turn(new Vector3(0.7f, 0f, 0.7f), i * 90f) + new Vector3(0f, walk, 0f), i * 90f, Facing.Any, new Vector3(1f, 1.15f, 1f));
							b.Storey = 2;
							b.Roof(new Vector3(0f, walk + 3f, 0f), 1, 1, RoofForm.Hip, 1.5f, b.Cover == Facing.Thatch ? Facing.Thatch : Facing.Shingle);
						}
					}
				}
			}
			if (!climbed) b.Goal("behind it", new Vector3(b.Choice("Shape") == "Corner" ? -2.5f : 0f, 0f, -3.2f));
			b.Storey = 0;

			void Logs(float from, float to)
			{
				int count = Math.Max(1, (int)Math.Round((to - from) / 2f));
				for (int i = 0; i < count; i++) b.Add(WallsPart.Palisade, new Vector3(from + (to - from) * (i + 0.5f) / count, 0f, 0f), 0f, Facing.Any, new Vector3((to - from) / count * 0.5f, scale.y, 1f));
			}
		}

		private static void RuinedWall(StructureBuild b)
		{
			float length = b.Number("Length"), standing = b.Number("Standing"), half = length * 0.5f;
			int count = Math.Max(3, (int)Math.Round(half));
			float each = length / count, phase = b.Random.Between(0f, 6f);
			PieceRole broken = (PieceRole)((int)WallsPart.CurtainWall + BuiltinPiece.Broken);
			int before = 0;
			for (int i = 0; i < count; i++)
			{
				float x = -half + each * (i + 0.5f), wave = 0.5f + 0.5f * (float)Math.Sin(i * 0.9 + phase) + b.Random.Between(-0.25f, 0.25f);
				float tall = (0.35f + 1.9f * standing) * wave + standing * 0.5f;
				int whole = Math.Min(2, (int)tall);
				var scale = new Vector3(each * 0.5f, 1f, 1f);
				for (int k = 0; k < whole; k++)
				{
					b.Storey = k;
					b.Add(k == 1 && i % 3 == 1 ? WallsPart.CurtainSlit : WallsPart.CurtainWall, new Vector3(x, k * High, 0f), 0f, Facing.Any, scale);
					// Bare ends where the neighbour has fallen.
					if (k >= before) b.Add(WallsPart.CurtainEnd, new Vector3(x - each * 0.5f, k * High, 0f), 180f);
				}
				for (int k = whole; k < before; k++)
				{
					b.Storey = k;
					b.Add(WallsPart.CurtainEnd, new Vector3(x - each * 0.5f, k * High, 0f), 0f);
				}
				if (tall - whole > 0.15f)
				{
					b.Storey = whole;
					b.Add(broken, new Vector3(x, whole * High, 0f), b.Random.Chance(0.5f) ? 0f : 180f, Facing.Any, scale);
				}
				if (whole > 0)
				{
					b.Storey = 0;
					b.Add(WallsPart.CurtainBatter, new Vector3(x, 0f, 0f), 0f, Facing.Any, scale);
				}
				b.Storey = 0;
				if (whole < 2)
				{
					float side = b.Random.Chance(0.6f) ? 1f : -1f;
					b.Add(b.Random.Chance(0.55f) ? PieceRole.RubbleHeap : PieceRole.Rubble, new Vector3(x + b.Random.Between(-0.5f, 0.5f), 0f, side * b.Random.Between(1.7f, 2.7f)), b.Random.Range(360));
				}
				before = whole;
			}
			for (int k = 0; k < before; k++) b.Add(WallsPart.CurtainEnd, new Vector3(half, k * High, 0f), 0f);
		}

		private static void WallStair(StructureBuild b)
		{
			int walk = b.Whole("Walk");
			float top = WalkHeight(walk), run = StructureBuild.StairRun(top), side = b.Tick("Mirrored") ? -1f : 1f;
			const float wide = 1.8f;
			float yaw = side > 0f ? 90f : 270f, end = -(run - 1.6f) * 0.5f * side;
			b.Steps(new Vector3(end + run * side, 0f, 0f), yaw, top, wide);
			b.Landing(new Vector3(end, top, 0f), yaw, wide, 1.6f, top);
			// A low wall on its open side climbs with it.
			int posts = (int)Math.Round(run / 1.2f);
			for (int i = 0; i <= posts; i++)
			{
				float t = i / (float)posts;
				b.Add(PieceRole.ParapetPost, new Vector3(end + run * side * (1f - t) - 0.2f * side, top * t - (i < posts ? 0.25f : 0f), wide * 0.5f + 0.16f), 0f, Facing.Any, new Vector3(0.75f, 1f, 0.75f));
				if (i == posts) continue;
				float reach = run / posts, high = top * (i + 1f) / posts - 0.05f;
				var foot = new Vector3(end + run * side * (1f - t), 0f, wide * 0.5f + 0.16f);
				for (float y = high; y > 0.01f; y -= 0.8f) b.Add(PieceRole.StairFill, foot + new Vector3(0f, y, 0f), yaw, Facing.Any, new Vector3(0.14f, Math.Min(1f, y / 0.8f), reach / 1.2f));
				// A coping, wider than the wall.
				b.Add(TowersPart.FloorPatch, foot + new Vector3(-reach * 0.5f * side, high + 0.1f, 0f), yaw, Facing.Stone, new Vector3(0.38f, 0.55f, reach + 0.06f));
			}
			b.Street(new Vector3(end + (run + 1.2f) * side, 0f, 0f));
			b.Goal("the landing", new Vector3(end - 0.8f * side, top, 0f), 0.6f);
		}
	}
}
