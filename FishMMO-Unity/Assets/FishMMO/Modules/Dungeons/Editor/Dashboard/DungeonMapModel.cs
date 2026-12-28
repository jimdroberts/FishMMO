#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What is under the pointer on the map.</summary>
	public struct DungeonMapHit
	{
		/// <summary>In plain words; null over nothing.</summary>
		public string Words;
		public Cell Cell;
		/// <summary>The room or corridor, or -1.</summary>
		public int Space;
		/// <summary>The floor a click leads to (a stair's other end, where a hole lands), or -1.</summary>
		public int GoesTo;

		public bool Any => !string.IsNullOrEmpty(Words);
	}

	/// <summary>
	/// A plan prepared for drawing and pointing at: its lines joined into long runs, its rooms' cells into strips, and the
	/// words for everything on it. Nothing in it draws.
	/// </summary>
	public sealed class DungeonMapModel
	{
		/// <summary>A straight line on a floor, in cells: from (X0, Z0) to (X1, Z1).</summary>
		public struct Line
		{
			public EdgeKind Kind;
			/// <summary>Whether it only stands round the open upper part of a tall room, with no floor beside it.</summary>
			public bool Upper;
			/// <summary>For a <see cref="EdgeKind.Ledge"/>: whether the lower floor lies on the side of greater x or z.</summary>
			public bool DropsForward;
			public float X0, Z0, X1, Z1;
		}

		/// <summary>A strip of cells of one space along X.</summary>
		public struct Strip
		{
			public int Space;
			/// <summary>Which of the dungeon's kits it is built from: a corridor changes halfway along.</summary>
			public int Kit;
			public int X, Z, Length;
			public CellUse Use;
			/// <summary>How high its floor lies over its storey's, in quarters; a step's is its low end's.</summary>
			public byte Rise;
			/// <summary>How many quarters a step climbs; 0 for everything else.</summary>
			public byte Climb;
			public bool Wet;
			/// <summary>A cell with a corner cut off or part of a round corner is a strip by itself.</summary>
			public CellCut Cut;
		}

		/// <summary>One floor.</summary>
		public sealed class Floor
		{
			public readonly List<Line> Lines = new List<Line>();
			public readonly List<Strip> Strips = new List<Strip>();
			/// <summary>The round corners whose wall goes through this floor.</summary>
			public readonly List<DungeonArc> Arcs = new List<DungeonArc>();
			/// <summary>One-cell steps, by their cells.</summary>
			public readonly List<Cell> Steps = new List<Cell>();
		}

		/// <summary>How near a side of a cell the pointer must be to mean the door in it, in cells.</summary>
		public const float DoorReach = 0.24f;

		public readonly DungeonPlan Plan;
		public readonly Floor[] Floors;
		/// <summary>The floors with something to stand on, highest first.</summary>
		public readonly List<int> Levels;
		private List<string> kits;
		private readonly Dictionary<int, DungeonSpace> keyRooms = new Dictionary<int, DungeonSpace>();
		private readonly Dictionary<Cell, DungeonHole> holeAt = new Dictionary<Cell, DungeonHole>(), landingAt = new Dictionary<Cell, DungeonHole>();
		private readonly Dictionary<Cell, DungeonTrap> trapAt = new Dictionary<Cell, DungeonTrap>();
		private readonly Dictionary<Cell, DungeonLandmark> landmarkAt = new Dictionary<Cell, DungeonLandmark>();
		private readonly HashSet<Cell> pierAt = new HashSet<Cell>(), lowPierAt = new HashSet<Cell>();

		public DungeonMapModel(DungeonPlan plan)
		{
			Plan = plan;
			Levels = DungeonFacts.Levels(plan);
			foreach (DungeonSpace space in plan.Spaces)
			{
				if (space.Key >= 0)
				{
					keyRooms[space.Key] = space;
				}
			}
			foreach (DungeonHole hole in plan.Holes)
			{
				holeAt[hole.Top] = hole;
				landingAt[hole.Landing] = hole;
			}
			foreach (DungeonTrap trap in plan.Traps)
			{
				trapAt[trap.Cell] = trap;
			}
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				landmarkAt[landmark.Cell] = landmark;
			}
			foreach (DungeonPier pier in plan.Piers)
			{
				(pier.Low ? lowPierAt : pierAt).Add(pier.Corner);
			}
			Floors = new Floor[plan.SizeY];
			for (int y = 0; y < plan.SizeY; y++)
			{
				Floors[y] = new Floor();
				foreach (DungeonArc arc in plan.Arcs)
				{
					if (y >= arc.Inner.Y && y < arc.Inner.Y + arc.Storeys)
					{
						Floors[y].Arcs.Add(arc);
					}
				}
				Strips(y, Floors[y]);
				Lines(y, Floors[y]);
			}
		}

		private void Strips(int y, Floor floor)
		{
			for (int z = 0; z < Plan.SizeZ; z++)
			{
				var strip = new Strip { Space = -1 };
				for (int x = 0; x <= Plan.SizeX; x++)
				{
					var c = new Cell(x, y, z);
					CellState s = Plan[c];
					int kit = s.Use == CellUse.Empty ? 0 : Plan.KitAt(c);
					if (strip.Length > 0 && s.Use == strip.Use && s.Space == strip.Space && kit == strip.Kit && s.Use != CellUse.Step
						&& s.Rise == strip.Rise && s.Wet == strip.Wet && s.Cut == CellCut.None && strip.Cut == CellCut.None)
					{
						strip.Length++;
						continue;
					}
					if (strip.Length > 0)
					{
						floor.Strips.Add(strip);
					}
					strip = new Strip { Space = s.Space, Kit = kit, Use = s.Use, X = x, Z = z, Length = s.Use == CellUse.Empty ? 0 : 1, Rise = s.Rise, Climb = s.Climb, Wet = s.Wet, Cut = s.Cut };
					if (s.Use == CellUse.Step)
					{
						floor.Steps.Add(c);
					}
				}
			}
		}

		private void Lines(int y, Floor floor)
		{
			// The south side of every row of cells, west to east, then the west side of every column, south to north. A cell's
			// north side is the next row's south side; one row past the grid closes it.
			for (int z = 0; z <= Plan.SizeZ; z++)
			{
				Run(floor, Plan.SizeX, i => Side(new Cell(i, y, z), 2), i => IsUpper(new Cell(i, y, z), 2), (from, to) => new Line { X0 = from, X1 = to, Z0 = z, Z1 = z });
			}
			for (int x = 0; x <= Plan.SizeX; x++)
			{
				Run(floor, Plan.SizeZ, i => Side(new Cell(x, y, i), 3), i => IsUpper(new Cell(x, y, i), 3), (from, to) => new Line { X0 = x, X1 = x, Z0 = from, Z1 = to });
			}
			for (int i = 0; i < floor.Lines.Count; i++)
			{
				Line line = floor.Lines[i];
				if (line.Kind == EdgeKind.Ledge)
				{
					var ahead = new Cell((int)line.X0, y, (int)line.Z0);
					bool along = line.Z0 == line.Z1;
					line.DropsForward = Plan.Brink(ahead, along ? 2 : 3) < Plan.Brink(ahead.Step(along ? 2 : 3), along ? 0 : 1);
					floor.Lines[i] = line;
				}
			}
			// A corner cut off has its wall from corner to corner.
			foreach (Strip strip in floor.Strips)
			{
				if (strip.Cut == CellCut.None || strip.Cut == CellCut.Arc)
				{
					continue;
				}
				bool rising = strip.Cut == CellCut.NorthWest || strip.Cut == CellCut.SouthEast;
				floor.Lines.Add(new Line
				{
					Kind = EdgeKind.Wall, Upper = !IsWalked(strip.Use), X0 = strip.X, X1 = strip.X + 1, Z0 = rising ? strip.Z : strip.Z + 1, Z1 = rising ? strip.Z + 1 : strip.Z,
				});
			}
		}

		/// <summary>What stands on a side, read from whichever of its two cells is in the grid; open rock is open.</summary>
		private EdgeKind Side(Cell c, int side)
		{
			CellState mine = Plan[c];
			Cell n = c.Step(side);
			CellState other = Plan[n];
			if (mine.Use == CellUse.Empty && other.Use == CellUse.Empty)
			{
				return EdgeKind.Open;
			}
			EdgeKind kind = Plan.Inside(c) ? mine[side] : other[Sides.Back(side)];
			// Behind a slanting or round wall nothing is seen: that wall is the outline there. A neighbour keeps its own.
			bool hidden = kind == EdgeKind.Wall && (mine.Use == CellUse.Empty ? IsCutOff(other, Sides.Back(side)) : other.Use == CellUse.Empty && IsCutOff(mine, side));
			return hidden ? EdgeKind.Open : kind;
		}

		/// <summary>Whether a side of a cell lies behind the wall that takes its corner off.</summary>
		private static bool IsCutOff(CellState s, int side)
		{
			switch (s.Cut)
			{
				case CellCut.NorthEast: return side == 0 || side == 1;
				case CellCut.SouthEast: return side == 2 || side == 1;
				case CellCut.SouthWest: return side == 2 || side == 3;
				case CellCut.NorthWest: return side == 0 || side == 3;
				case CellCut.Arc: return true;
				default: return s.Use == CellUse.Clipped;
			}
		}

		private bool IsUpper(Cell c, int side) => !IsWalked(Plan[c].Use) && !IsWalked(Plan[c.Step(side)].Use);

		private static bool IsWalked(CellUse use) => use == CellUse.Floor || use == CellUse.Step || use == CellUse.Stair || use == CellUse.StairAir || use == CellUse.Hole;

		private static void Run(Floor floor, int count, System.Func<int, EdgeKind> kindAt, System.Func<int, bool> upperAt, System.Func<int, int, Line> line)
		{
			int from = 0;
			EdgeKind running = EdgeKind.Open;
			bool runningUpper = false;
			for (int i = 0; i <= count; i++)
			{
				EdgeKind kind = i < count ? kindAt(i) : EdgeKind.Open;
				bool upper = i < count && upperAt(i);
				bool joins = kind == running && upper == runningUpper && (kind == EdgeKind.Wall || kind == EdgeKind.Rail || kind == EdgeKind.Vista || kind == EdgeKind.Low);
				if (joins)
				{
					continue;
				}
				if (running != EdgeKind.Open && running != EdgeKind.Undecided)
				{
					Line made = line(from, i);
					made.Kind = running;
					made.Upper = runningUpper;
					floor.Lines.Add(made);
				}
				running = kind;
				runningUpper = upper;
				from = i;
			}
		}

		/// <summary>The room a key lies in, or null.</summary>
		public DungeonSpace KeyRoom(int key) => keyRooms.TryGetValue(key, out DungeonSpace room) ? room : null;

		/// <summary>Which end of a flight is seen on a floor: it is drawn on both, and leads to the other.</summary>
		public static bool IsLowerEnd(DungeonStair stair, int level) => stair.Foot.Y == level;

		/// <summary>
		/// What is at a place on a floor: <paramref name="x"/> east and <paramref name="z"/> north, in cells. A door is meant when
		/// the pointer is near its side of a cell, else what is in the cell.
		/// </summary>
		public DungeonMapHit Hit(int level, float x, float z)
		{
			var hit = new DungeonMapHit { Space = -1, GoesTo = -1 };
			var c = new Cell(Mathf.FloorToInt(x), level, Mathf.FloorToInt(z));
			hit.Cell = c;
			CellState state = Plan[c];
			if (TryDoor(c, x - c.X, z - c.Z, out string door))
			{
				hit.Words = door;
				hit.Space = state.Space;
				return hit;
			}
			if (state.Use == CellUse.Empty)
			{
				return hit;
			}
			hit.Space = state.Space;
			DungeonSpace space = state.Space >= 0 ? Plan.Spaces[state.Space] : null;
			switch (state.Use)
			{
				case CellUse.Stair:
				case CellUse.StairAir:
				{
					if (state.Stair < 0)
					{
						break;
					}
					DungeonStair stair = Plan.Stairs[state.Stair];
					bool lower = IsLowerEnd(stair, level);
					hit.GoesTo = lower ? stair.Head.Y : stair.Foot.Y;
					hit.Words = $"Stairs {(lower ? "up" : "down")} to {DungeonFacts.FloorWords(Plan, hit.GoesTo)}\nClick to go there";
					return hit;
				}
				case CellUse.Hole:
				{
					hit.Words = "Broken floor: a drop";
					if (holeAt.TryGetValue(c, out DungeonHole hole))
					{
						hit.GoesTo = hole.Landing.Y;
						DungeonSpace below = Plan.SpaceAt(hole.Landing);
						hit.Words = $"Broken floor: drops into {below?.Label ?? "the room below"} on {DungeonFacts.FloorWords(Plan, hole.Landing.Y)}\nClick to go there";
					}
					return hit;
				}
				case CellUse.Air:
					hit.Words = $"{space?.Label ?? "Room"}: the open upper part of a tall room";
					return hit;
				case CellUse.Clipped:
					hit.Space = -1;
					return hit;
				case CellUse.Step:
					hit.Words = $"A step of {Quarters(state.Climb)}, up to the {SideWords(state.StepSide)}\nin {space?.Label}";
					return hit;
			}
			if (landmarkAt.TryGetValue(c, out DungeonLandmark landmark))
			{
				hit.Words = $"{DungeonKitBook.Spaced(landmark.Piece)}\nin {space?.Label}";
				return hit;
			}
			if (OnPier(x, level, z, out bool low))
			{
				hit.Words = low ? "A low pier: cover to crouch behind" : "A pier up to the ceiling: cover";
				return hit;
			}
			string words = (space == null ? "Floor" : SpaceWords(space)) + HeightWords(state) + (space == null ? string.Empty : KitWords(c));
			if (trapAt.TryGetValue(c, out DungeonTrap trap))
			{
				words = $"{TrapWords(trap.Kind)}\nin {space?.Label}";
			}
			else if (landingAt.TryGetValue(c, out DungeonHole from))
			{
				hit.GoesTo = from.Top.Y;
				words = $"You land here from the hole on {DungeonFacts.FloorWords(Plan, from.Top.Y)}\nClick to go there";
			}
			hit.Words = words;
			return hit;
		}

		/// <summary>Whether a pier stands at a place, and whether it is a low one.</summary>
		private bool OnPier(float x, int level, float z, out bool low)
		{
			var corner = new Cell(Mathf.RoundToInt(x), level, Mathf.RoundToInt(z));
			low = lowPierAt.Contains(corner);
			return (low || pierAt.Contains(corner)) && (x - corner.X) * (x - corner.X) + (z - corner.Z) * (z - corner.Z) < 0.05f;
		}

		/// <summary>"\nA floor 2.5 m up, under water", or nothing.</summary>
		private static string HeightWords(CellState state)
			=> (state.Rise > 0 ? $"\nA floor {Quarters(state.Rise)} up" : string.Empty) + (state.Wet ? "\nWater stands on it" : string.Empty);

		/// <summary>Quarters of a storey in metres.</summary>
		public static string Quarters(int quarters) => DungeonSizes.Metres(quarters * DungeonPlan.Quarter) + " m";

		/// <summary>What a cell is built from, where the dungeon has several kits; empty otherwise.</summary>
		public string KitWords(Cell c)
		{
			kits ??= Plan.Settings?.Mix != null ? Plan.Settings.Mix.Names() : new List<string>();
			int kit = Plan.KitAt(c);
			return kits.Count > 1 && kit >= 0 && kit < kits.Count ? "\nBuilt from " + DungeonKitBook.Name(kits[kit]) : string.Empty;
		}

		private bool TryDoor(Cell c, float insideX, float insideZ, out string words)
		{
			words = null;
			float best = DoorReach;
			for (int side = 0; side < 4; side++)
			{
				float away = side == 0 ? 1f - insideZ : side == 1 ? 1f - insideX : side == 2 ? insideZ : insideX;
				if (away >= best)
				{
					continue;
				}
				string found = DoorWords(c, side);
				if (found != null)
				{
					best = away;
					words = found;
				}
			}
			return words != null;
		}

		/// <summary>What is in a side of a cell when it is more than a wall; null otherwise.</summary>
		public string DoorWords(Cell c, int side)
		{
			EdgeKind kind = Side(c, side);
			switch (kind)
			{
				case EdgeKind.Arch:
					return "Doorway";
				case EdgeKind.Secret:
					return "False wall: a hidden way through";
				case EdgeKind.Vista:
					return "Broken wall: looks out over the land";
				case EdgeKind.Rail:
					return "Railing at a drop";
				case EdgeKind.Ledge:
					return "Ledge: one can jump down, and not back up";
				case EdgeKind.Low:
					return "Low wall: cover, and no way through";
				case EdgeKind.Window:
					return "Barred window: one sees through it, and no more";
				case EdgeKind.Locked:
				{
					DungeonDoor door = Plan.DoorAt(c, side);
					if (door == null)
					{
						return "Locked door";
					}
					DungeonSpace room = KeyRoom(door.Lock);
					return room == null
						? $"Locked door {door.Lock + 1}"
						: $"Locked door {door.Lock + 1}\nIts key is in {room.Label} on {DungeonFacts.FloorWords(Plan, room.Level)}";
				}
				case EdgeKind.OneWay:
				{
					DungeonDoor door = Plan.DoorAt(c, side);
					return door == null ? "One-way door" : $"One-way door: opens from the {SideWords(Sides.Back(door.Side))} side only\nA short way back";
				}
				default:
					return null;
			}
		}

		public static string SideWords(int side) => side == 0 ? "north" : side == 1 ? "east" : side == 2 ? "south" : "west";

		public static string TrapWords(TrapKind kind)
		{
			switch (kind)
			{
				case TrapKind.Spikes: return "Trap: spikes in the floor";
				case TrapKind.Darts: return "Trap: darts from the wall";
				case TrapKind.Fire: return "Trap: fire from the wall";
				default: return "Trap: falling stones";
			}
		}

		/// <summary>A room's name, use and size.</summary>
		public string SpaceWords(DungeonSpace space)
		{
			if (!space.IsRoom)
			{
				return "Corridor";
			}
			int cell = Mathf.RoundToInt(DungeonPlan.CellSize);
			string words = space.Label;
			string use = RoleWords(space);
			if (use != null)
			{
				words += ": " + use;
			}
			if (!string.IsNullOrEmpty(space.Preset))
			{
				words += $"\nLaid out as \"{space.Preset}\"";
			}
			words += $"\n{space.SizeX * cell} by {space.SizeZ * cell} metres";
			if (space.Height > 1)
			{
				words += $", {space.Height} floors high";
			}
			return words;
		}

		private static string RoleWords(DungeonSpace space)
		{
			switch (space.Role)
			{
				case RoomRole.Start: return "players come in here";
				case RoomRole.Hub: return "ways part here";
				case RoomRole.Key: return space.Key >= 0 ? $"key {space.Key + 1} is here" : "a key is here";
				case RoomRole.Treasure: return "a chest";
				case RoomRole.MiniBoss: return "a strong enemy";
				case RoomRole.Rest: return "a safe place";
				case RoomRole.Boss: return "the boss";
				case RoomRole.Secret: return "behind a false wall";
				case RoomRole.Passage: return "something to cross on the way";
				default: return space.Key >= 0 ? $"key {space.Key + 1} is here" : null;
			}
		}

		/// <summary>What is under a point of the map: on the floor shown, or in the whole view on the highest floor that has something there.</summary>
		public DungeonMapHit HitAt(in DungeonMapProjection view, int level, Vector2 point)
		{
			if (!view.Whole)
			{
				Vector2 at = view.Unproject(point, level);
				return Hit(level, at.x, at.y);
			}
			foreach (int y in Levels)
			{
				Vector2 at = view.Unproject(point, y);
				DungeonMapHit hit = Hit(y, at.x, at.y);
				if (hit.Any)
				{
					return hit;
				}
			}
			return new DungeonMapHit { Space = -1, GoesTo = -1 };
		}
	}
}
#endif
