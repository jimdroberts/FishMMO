using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a room is for.</summary>
	public enum RoomRole
	{
		Start,
		Hub,
		Normal,
		Key,
		Treasure,
		MiniBoss,
		Rest,
		Boss,
		Secret,
		/// <summary>Something worth crossing between two rooms: a bridge, a winding stair, a stepped hall.</summary>
		Passage,
	}

	/// <summary>The plan of a room's floor.</summary>
	public enum RoomShape
	{
		Hall,
		Corner,
		Cross,
		Round,
		/// <summary>Two storeys high, with a gallery along one side and a stair up to it.</summary>
		Gallery,
		/// <summary>As its preset draws it (<see cref="DungeonSpace.Preset"/>).</summary>
		Preset,
	}

	/// <summary>How a space is made.</summary>
	public enum SpaceForm : byte
	{
		/// <summary>Floors, walls and ceilings somebody built.</summary>
		Built,
		/// <summary>Hollowed out of the rock.</summary>
		Cave,
		/// <summary>Under the open sky, between cliffs or ruined walls.</summary>
		Open,
	}

	/// <summary>What is in a cell of the grid.</summary>
	public enum CellUse : byte
	{
		/// <summary>Rock, or the open air outside.</summary>
		Empty,
		/// <summary>A floor to stand on.</summary>
		Floor,
		/// <summary>The upper part of a tall room: air, no floor.</summary>
		Air,
		/// <summary>One of the two cells a flight of stairs climbs through.</summary>
		Stair,
		/// <summary>The air over a flight of stairs, on the floor above.</summary>
		StairAir,
		/// <summary>A broken floor over the room below, or over the air of a tall room.</summary>
		Hole,
		/// <summary>A short flight inside a room, one cell long: it climbs one or two quarters of a storey (<see cref="CellState.Climb"/>).</summary>
		Step,
		/// <summary>The far corner of a round wall, which only clips it: a floor and a ceiling are laid there and nobody stands on them.</summary>
		Clipped,
	}

	/// <summary>What stands on the side of a cell.</summary>
	public enum EdgeKind : byte
	{
		/// <summary>Not decided yet; none after <see cref="DungeonPlan.Resolve"/>.</summary>
		Undecided,
		Open,
		Wall,
		/// <summary>An open doorway.</summary>
		Arch,
		/// <summary>A locked door; <see cref="DungeonDoor.Lock"/> says which key.</summary>
		Locked,
		/// <summary>A door that opens from one side only.</summary>
		OneWay,
		/// <summary>A false wall.</summary>
		Secret,
		/// <summary>A broken outer wall that looks out over the land.</summary>
		Vista,
		/// <summary>A railing at the edge of a drop inside a room.</summary>
		Rail,
		/// <summary>The edge of a drop inside a room with nothing before it: down it goes, and not up again.</summary>
		Ledge,
		/// <summary>A wall as high as one's waist inside a room: cover, to be seen over and not walked through.</summary>
		Low,
		/// <summary>A barred opening in the wall between two built rooms: to be looked through, and nothing else goes through it.</summary>
		Window,
	}

	/// <summary>Which corner of its cell a wall cuts off, from corner to corner of the grid.</summary>
	public enum CellCut : byte
	{
		None,
		NorthEast,
		SouthEast,
		SouthWest,
		NorthWest,
		/// <summary>Part of a round corner (<see cref="DungeonPlan.Arcs"/>).</summary>
		Arc,
	}

	/// <summary>How the rooms of a dungeon are laid out, whatever they are built of. Every biome's presets name one.</summary>
	public enum DungeonStyle : byte
	{
		/// <summary>Any room that suits.</summary>
		Any,
		/// <summary>Crypts, cellars, barrows, warrens: small rooms close together, on and under one another.</summary>
		Undercroft,
		/// <summary>Pyramids, temples, tombs cut in rock: an axis, steps, chambers one inside another.</summary>
		Monument,
		/// <summary>Towers, wells, cliff towns: everything round one deep room.</summary>
		Shaft,
		/// <summary>Natural caves: chambers, ledges, squeezes, chasms.</summary>
		Cavern,
		/// <summary>Lava tubes, rifts, gorges, pipes of ice: long, bent, with rooms where they swell.</summary>
		Rift,
		/// <summary>Trenches, reefs, sunk halls: ledges down to a deep floor, pools, bells of air.</summary>
		Drowned,
		/// <summary>Castles, casemates: wards one within another, gates, wall walks.</summary>
		Fortress,
		/// <summary>Palaces and ruined towns: courtyards, colonnades, broken halls.</summary>
		Court,
		/// <summary>Mines, mills, sluices, slag works: galleries, pits, bridges over machines.</summary>
		Works,
		/// <summary>Sealed domes and stores: round rooms on spokes behind heavy doors.</summary>
		Vault,
	}

	/// <summary>A cell of the grid: X east, Y up (floors), Z north.</summary>
	public readonly struct Cell : IEquatable<Cell>
	{
		public readonly int X, Y, Z;

		public Cell(int x, int y, int z)
		{
			X = x;
			Y = y;
			Z = z;
		}

		public Cell Step(int side, int count = 1) => new Cell(X + Sides.X[side] * count, Y, Z + Sides.Z[side] * count);
		public Cell Up(int count = 1) => new Cell(X, Y + count, Z);
		public Cell Offset(int x, int y, int z) => new Cell(X + x, Y + y, Z + z);
		public bool Equals(Cell other) => X == other.X && Y == other.Y && Z == other.Z;
		public override bool Equals(object obj) => obj is Cell other && Equals(other);
		public override int GetHashCode() => X * 73856093 ^ Y * 19349663 ^ Z * 83492791;
		public static bool operator ==(Cell a, Cell b) => a.Equals(b);
		public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
		public override string ToString() => $"({X},{Y},{Z})";
	}

	/// <summary>The four sides of a cell: 0 north (+Z), 1 east (+X), 2 south, 3 west.</summary>
	public static class Sides
	{
		public static readonly int[] X = { 0, 1, 0, -1 };
		public static readonly int[] Z = { 1, 0, -1, 0 };
		public static int Back(int side) => (side + 2) & 3;
		public static Vector3 Out(int side) => new Vector3(X[side], 0f, Z[side]);
		/// <summary>To the right when facing out of <paramref name="side"/>.</summary>
		public static Vector3 Right(int side) => Out((side + 1) & 3);
	}

	/// <summary>A room or a corridor.</summary>
	public sealed class DungeonSpace
	{
		public int Id;
		public bool IsRoom;
		public RoomRole Role = RoomRole.Normal;
		public RoomShape Shape;
		/// <summary>The stretch of the dungeon it is in: 0 before the first lock, 1 behind it, and so on.</summary>
		public int Zone;
		/// <summary>Its place on the way from the entrance (0) to the boss; -1 off that way.</summary>
		public int MainIndex = -1;
		/// <summary>Its lowest floor.</summary>
		public int Level;
		/// <summary>How many storeys high it is.</summary>
		public int Height = 1;
		/// <summary>Bounds in cells: a room's rectangle.</summary>
		public int MinX, MinZ, SizeX, SizeZ;
		/// <summary>Every floor cell, for corridors in walking order.</summary>
		public readonly List<Cell> Floors = new List<Cell>();
		/// <summary>The key found here, or -1.</summary>
		public int Key = -1;
		/// <summary>A room's name for its use, drawn from its role.</summary>
		public string Label;
		public SpaceForm Form;
		/// <summary>Which of the dungeon's kits it is built from.</summary>
		public int Kit;
		/// <summary>For a corridor from one kit to another: how the cells in <see cref="DungeonPlan.OtherKits"/> are made.</summary>
		public SpaceForm OtherForm;
		/// <summary>How far from the start it is, in rooms and corridors.</summary>
		public int Depth;
		/// <summary>The room preset it was made from (<see cref="RoomPreset.Id"/>), or null.</summary>
		public string Preset;
		/// <summary>How the preset is turned: quarter turns to the right, plus 4 when it is mirrored first.</summary>
		public int Turn;

		public Vector3 CentreCells => new Vector3(MinX + SizeX * 0.5f, Level, MinZ + SizeZ * 0.5f);
	}

	/// <summary>One flight of stairs: two cells long, one floor up.</summary>
	public sealed class DungeonStair
	{
		public int Id;
		public int Space;
		/// <summary>The flat cell before the lowest step.</summary>
		public Cell Foot;
		/// <summary>Which way it climbs.</summary>
		public int Side;

		public Cell Run(int index) => Foot.Step(Side, 1 + index);
		/// <summary>The flat cell after the highest step, one floor up.</summary>
		public Cell Head => Foot.Step(Side, 3).Up();
	}

	/// <summary>Anything on the side between two cells that is more than a wall.</summary>
	public sealed class DungeonDoor
	{
		public EdgeKind Kind;
		public Cell From;
		public int Side;
		/// <summary>For a locked door, which key opens it; -1 otherwise.</summary>
		public int Lock = -1;
		public Cell To => From.Step(Side);
	}

	/// <summary>A broken floor, and where it lands.</summary>
	public sealed class DungeonHole
	{
		public Cell Top;
		public Cell Landing;
	}

	public enum TrapKind
	{
		Spikes,
		Darts,
		Fire,
		Falling,
	}

	public sealed class DungeonTrap
	{
		public TrapKind Kind;
		public Cell Cell;
		public int Side;
	}

	/// <summary>A run of broken outer wall.</summary>
	public sealed class DungeonVista
	{
		public int Space;
		public int Side;
		/// <summary>Its cells, left to right when looking out.</summary>
		public readonly List<Cell> Cells = new List<Cell>();
	}

	/// <summary>A side inside a corridor where one kit's stonework ends and another's begins.</summary>
	public struct DungeonSeam
	{
		public Cell Cell;
		public int Side;
	}

	/// <summary>A round corner: a quarter of a circle, two or three cells in radius, in a square of as many cells.</summary>
	public struct DungeonArc
	{
		/// <summary>The cell of the square at the circle's middle.</summary>
		public Cell Inner;
		/// <summary>In cells: 2 or 3.</summary>
		public int Radius;
		/// <summary>Which way the wall bulges from the middle.</summary>
		public CellCut Corner;
		/// <summary>How many storeys the wall goes up, from <see cref="Inner"/>'s.</summary>
		public int Storeys;

		/// <summary>The square's cell so many cells from the middle along x and z.</summary>
		public Cell At(int alongX, int alongZ) => new Cell(
			Inner.X + (Corner == CellCut.NorthEast || Corner == CellCut.SouthEast ? alongX : -alongX), Inner.Y,
			Inner.Z + (Corner == CellCut.NorthEast || Corner == CellCut.NorthWest ? alongZ : -alongZ));
	}

	/// <summary>A thick pier on a corner of the grid inside a room: something to stand behind.</summary>
	public struct DungeonPier
	{
		/// <summary>The cell whose low corner (least x and z) it stands on.</summary>
		public Cell Corner;
		public int Space;
		/// <summary>As high as one's chest, or up to the ceiling.</summary>
		public bool Low;
	}

	/// <summary>Something large that makes a room known again: a statue, an altar, a well.</summary>
	public sealed class DungeonLandmark
	{
		public int Space;
		public Cell Cell;
		/// <summary>The side it looks to.</summary>
		public int Side;
		/// <summary>The furnishing's name, as <see cref="DungeonDressing"/> knows it.</summary>
		public string Piece;
		/// <summary>Over its usual size.</summary>
		public float Scale = 1f;
	}

	/// <summary>What a room's preset wants to stand in a place.</summary>
	public enum RoomMarkKind : byte
	{
		Boss,
		/// <summary>Whoever lives there.</summary>
		Foe,
		/// <summary>Somebody who holds a way: at a door, on a stair.</summary>
		Guard,
		/// <summary>Somebody with a bow, on a height.</summary>
		Lookout,
		Key,
		Chest,
		/// <summary>A place to stop and look out over the room: a seat and a fire.</summary>
		View,
	}

	/// <summary>A place a room's preset names for somebody or something.</summary>
	public struct DungeonRoomMark
	{
		public int Space;
		public Cell Cell;
		public RoomMarkKind Kind;
	}

	/// <summary>One cell of a plan.</summary>
	public struct CellState
	{
		public CellUse Use;
		// A great dungeon has some hundred thousand cells: kept in 16 bytes each.
		private short space, stair;
		/// <summary>The space it belongs to, or -1.</summary>
		public int Space
		{
			get => space;
			set => space = checked((short)value);
		}
		/// <summary>The flight it is part of, or -1.</summary>
		public int Stair
		{
			get => stair;
			set => stair = checked((short)value);
		}
		public EdgeKind North, East, South, West;
		/// <summary>How high its floor lies over its storey's, in quarters of a storey (0 to 3). A <see cref="CellUse.Step"/>'s is its low end's.</summary>
		public byte Rise;
		/// <summary>For a <see cref="CellUse.Step"/>: how many quarters it climbs (1 or 2), and to which side.</summary>
		public byte Climb, StepSide;
		/// <summary>The corner a slanting or round wall takes off it, the same in every storey of the room there.</summary>
		public CellCut Cut;
		/// <summary>Whether water, or what the place has instead, stands on its floor, ankle deep.</summary>
		public bool Wet;
		/// <summary>Whether a pile of rubble lies on its floor, beside its middle: cover, and no hindrance.</summary>
		public bool Rubble;
		/// <summary>Whether hands made it, in a place that is rock all round: its floor is level and its walls are straight, for the masonry on them.</summary>
		public bool Made;

		public EdgeKind this[int side]
		{
			get => side == 0 ? North : side == 1 ? East : side == 2 ? South : West;
			set
			{
				switch (side)
				{
					case 0: North = value; break;
					case 1: East = value; break;
					case 2: South = value; break;
					default: West = value; break;
				}
			}
		}
	}

	/// <summary>
	/// A whole dungeon as cells on a grid, before anything is built from it: what is in each cell, what stands between
	/// cells, and the lists of rooms, stairs, doors, holes, traps and views. Everything else (the map, the meshes, the
	/// checks, the scene) is read from this.
	/// </summary>
	public sealed class DungeonPlan
	{
		/// <summary>A cell's width and a storey's height, in metres.</summary>
		public const float CellSize = 5f, StoreyHeight = 5f;
		/// <summary>One quarter of a storey, metres: what floors inside a room are raised by.</summary>
		public const float Quarter = StoreyHeight * 0.25f;

		public readonly int SizeX, SizeY, SizeZ;
		private readonly CellState[] cells;

		public ulong Seed;
		public DungeonSettings Settings;
		public readonly List<DungeonSpace> Spaces = new List<DungeonSpace>();
		public readonly List<DungeonStair> Stairs = new List<DungeonStair>();
		public readonly List<DungeonDoor> Doors = new List<DungeonDoor>();
		public readonly List<DungeonHole> Holes = new List<DungeonHole>();
		public readonly List<DungeonTrap> Traps = new List<DungeonTrap>();
		public readonly List<DungeonVista> Vistas = new List<DungeonVista>();
		public readonly List<DungeonSeam> Seams = new List<DungeonSeam>();
		public readonly List<DungeonArc> Arcs = new List<DungeonArc>();
		public readonly List<DungeonPier> Piers = new List<DungeonPier>();
		public readonly List<DungeonLandmark> Landmarks = new List<DungeonLandmark>();
		/// <summary>What moves by itself in its great areas.</summary>
		public readonly List<DungeonMover> Movers = new List<DungeonMover>();
		/// <summary>What the rooms' presets want where; rooms without a preset have none.</summary>
		public readonly List<DungeonRoomMark> RoomMarks = new List<DungeonRoomMark>();
		/// <summary>
		/// Cells built from another kit than their space's: the far ends of corridors that join two. Look cells up in it; the
		/// order it lists them in is not the same everywhere.
		/// </summary>
		public readonly Dictionary<Cell, int> OtherKits = new Dictionary<Cell, int>();
		public int StartSpace = -1, BossSpace = -1;
		/// <summary>Wishes the generator could not meet, in plain words.</summary>
		public readonly List<string> Notes = new List<string>();

		public DungeonPlan(int sizeX, int sizeY, int sizeZ)
		{
			SizeX = sizeX;
			SizeY = sizeY;
			SizeZ = sizeZ;
			cells = new CellState[sizeX * sizeY * sizeZ];
			for (int i = 0; i < cells.Length; i++)
			{
				cells[i].Space = -1;
				cells[i].Stair = -1;
			}
		}

		public bool Inside(Cell c) => c.X >= 0 && c.Y >= 0 && c.Z >= 0 && c.X < SizeX && c.Y < SizeY && c.Z < SizeZ;
		private int Index(Cell c) => (c.Y * SizeZ + c.Z) * SizeX + c.X;

		/// <summary>The cell's state; an empty one outside the grid.</summary>
		public CellState this[Cell c] => Inside(c) ? cells[Index(c)] : new CellState { Space = -1, Stair = -1 };

		public ref CellState At(Cell c) => ref cells[Index(c)];

		/// <summary>Whether a cell has something to stand on.</summary>
		public static bool IsFloor(CellUse use) => use == CellUse.Floor || use == CellUse.Step;

		/// <summary>How high the floor of a cell is along one of its sides, in quarters of a storey from the grid's bottom; -1 where there is none to walk over: a step's flanks are no way on or off it.</summary>
		public int Brink(Cell c, int side)
		{
			CellState s = this[c];
			if (s.Use == CellUse.Floor)
			{
				return c.Y * 4 + s.Rise;
			}
			if (s.Use != CellUse.Step || ((side ^ s.StepSide) & 1) != 0)
			{
				return -1;
			}
			return c.Y * 4 + s.Rise + (side == s.StepSide ? s.Climb : 0);
		}

		/// <summary>
		/// The floor cell over a side of a floor cell when walking on level, or up or down a short flight: one whose top is a
		/// storey's end leads to the floor above. What stands on the side is not asked; false when the two floors do not join.
		/// </summary>
		public bool Over(Cell c, int side, out Cell to)
		{
			int brink = Brink(c, side), back = Sides.Back(side);
			to = c.Step(side);
			if (brink < 0)
			{
				return false;
			}
			if (brink == c.Y * 4 + 4)
			{
				to = to.Up();
			}
			else if (brink == c.Y * 4 && this[to].Use == CellUse.Air)
			{
				to = to.Up(-1);
			}
			return Brink(to, back) == brink;
		}

		/// <summary>The side one goes through to leave a floor cell: a storey up at the top of a short flight that ends there.</summary>
		public EdgeKind Way(Cell c, int side)
		{
			CellState s = this[c];
			return s.Use == CellUse.Step && s.StepSide == side && s.Rise + s.Climb == 4 ? this[c.Up()][side] : s[side];
		}

		/// <summary>The floor cell one lands on when stepping off into a cell of air, or a cell of no use when there is nothing under it.</summary>
		public bool Under(Cell air, out Cell landing)
		{
			for (landing = air; landing.Y >= 0; landing = landing.Up(-1))
			{
				CellUse use = this[landing].Use;
				if (IsFloor(use))
				{
					return true;
				}
				if (use != CellUse.Air)
				{
					return false;
				}
			}
			return false;
		}

		/// <summary>
		/// Whether one can leap from an open edge over one cell of nothing to the floor beyond it: as high as this one, or a
		/// little lower. Only in great areas, where the broken ends are built out towards each other for it.
		/// </summary>
		public bool Leap(Cell c, int side, out Cell to)
		{
			CellState s = this[c];
			Cell gap = c.Step(side);
			to = gap.Step(side);
			if (s.Use != CellUse.Floor || s[side] != EdgeKind.Ledge || this[gap].Use != CellUse.Air || this[gap].Space != s.Space || AreaDesign.OfPreset(Spaces[s.Space].Preset) == null)
			{
				return false;
			}
			for (int down = 0; down <= 1; down++)
			{
				Cell low = to.Up(-down);
				CellState there = this[low];
				if (there.Use == CellUse.Floor)
				{
					int drop = c.Y * 4 + s.Rise - low.Y * 4 - there.Rise;
					to = low;
					return drop >= 0 && drop <= AreaPlanner.Drop && there.Space == s.Space && there[Sides.Back(side)] == EdgeKind.Ledge && this[gap.Up(-down)].Use == CellUse.Air;
				}
				if (there.Use != CellUse.Air)
				{
					return false;
				}
			}
			return false;
		}

		/// <summary>Whether there is nothing under a cell of air as far down as its space goes, nor anything after that: whoever falls there lands on nothing.</summary>
		public bool Bottomless(Cell air)
		{
			for (int space = this[air].Space; this[air].Use == CellUse.Air && this[air].Space == space; air = air.Up(-1))
			{
				Cell below = air.Up(-1);
				// Rock, or the rock over some other room.
				if (this[below].Use == CellUse.Empty || this[below].Space != space)
				{
					return true;
				}
			}
			return false;
		}

		public bool IsEmpty(Cell c) => Inside(c) && cells[Index(c)].Use == CellUse.Empty;

		public DungeonSpace SpaceAt(Cell c)
		{
			int id = this[c].Space;
			return id >= 0 ? Spaces[id] : null;
		}

		/// <summary>Which of the dungeon's kits a cell is built from.</summary>
		public int KitAt(Cell c)
		{
			if (OtherKits.TryGetValue(c, out int other))
			{
				return other;
			}
			int id = this[c].Space;
			return id >= 0 ? Spaces[id].Kit : 0;
		}

		/// <summary>How a cell is made: built, hollowed out, or under the sky.</summary>
		public SpaceForm FormAt(Cell c)
		{
			int id = this[c].Space;
			return id < 0 ? SpaceForm.Built : OtherKits.ContainsKey(c) ? Spaces[id].OtherForm : Spaces[id].Form;
		}

		/// <summary>Sets both faces of the side between two cells.</summary>
		public void SetEdge(Cell c, int side, EdgeKind kind)
		{
			if (Inside(c))
			{
				At(c)[side] = kind;
			}
			Cell n = c.Step(side);
			if (Inside(n))
			{
				At(n)[Sides.Back(side)] = kind;
			}
		}

		/// <summary>The door on a side, whichever cell it was made from.</summary>
		public DungeonDoor DoorAt(Cell c, int side)
		{
			Cell n = c.Step(side);
			int back = Sides.Back(side);
			foreach (DungeonDoor door in Doors)
			{
				if (door.From == c && door.Side == side || door.From == n && door.Side == back)
				{
					return door;
				}
			}
			return null;
		}

		/// <summary>Every cell of the grid.</summary>
		public IEnumerable<Cell> AllCells()
		{
			for (int y = 0; y < SizeY; y++)
			{
				for (int z = 0; z < SizeZ; z++)
				{
					for (int x = 0; x < SizeX; x++)
					{
						yield return new Cell(x, y, z);
					}
				}
			}
		}

		/// <summary>Decides every side the generator left open: walls between spaces, railings at drops, nothing inside a room.</summary>
		public void Resolve()
		{
			foreach (Cell c in AllCells())
			{
				for (int side = 0; side < 4; side++)
				{
					if (this[c][side] != EdgeKind.Undecided)
					{
						continue;
					}
					At(c)[side] = Decide(c, side);
				}
			}
		}

		/// <summary>What stands on a side when nobody has put anything there.</summary>
		internal EdgeKind Decide(Cell c, int side)
		{
			Cell n = c.Step(side);
			CellState a = this[c], b = this[n];
			bool emptyA = a.Use == CellUse.Empty, emptyB = b.Use == CellUse.Empty;
			if (emptyA && emptyB)
			{
				return EdgeKind.Open;
			}
			if (emptyA || emptyB || a.Space != b.Space || !Spaces[a.Space].IsRoom)
			{
				return EdgeKind.Wall;
			}
			// Inside one room.
			if (IsStairWay(c, n))
			{
				return EdgeKind.Open;
			}
			bool stairA = a.Use == CellUse.Stair, stairB = b.Use == CellUse.Stair;
			if (stairA || stairB)
			{
				// The flight's own two cells join; its flanks and its high end are closed off.
				return stairA && stairB && a.Stair == b.Stair ? EdgeKind.Open : EdgeKind.Rail;
			}
			bool floorA = IsFloor(a.Use), floorB = IsFloor(b.Use);
			if (floorA && floorB)
			{
				if (SameFlight(a, b) && ((side ^ a.StepSide) & 1) != 0)
				{
					return EdgeKind.Open;
				}
				int here = Brink(c, side), there = Brink(n, Sides.Back(side));
				// A tier's edge can be stepped off. A step's flank is no way on or off it.
				return here >= 0 && here == there ? EdgeKind.Open : here >= 0 && there >= 0 ? EdgeKind.Ledge : EdgeKind.Rail;
			}
			if (a.Use == CellUse.Clipped || b.Use == CellUse.Clipped)
			{
				return EdgeKind.Open;
			}
			if (floorA != floorB)
			{
				if (floorA ? Over(c, side, out _) : Over(n, Sides.Back(side), out _))
				{
					// A short flight ends there, coming up from below.
					return EdgeKind.Open;
				}
				// A hole is a way down, so nothing keeps anyone from it; a gallery's edge has a railing.
				bool hole = a.Use == CellUse.Hole || b.Use == CellUse.Hole;
				return hole ? EdgeKind.Open : EdgeKind.Rail;
			}
			return EdgeKind.Open;
		}

		/// <summary>Whether two steps side by side are one wide flight: the same climb, the same way, from the same height.</summary>
		public static bool SameFlight(CellState a, CellState b)
		{
			return a.Use == CellUse.Step && b.Use == CellUse.Step && a.StepSide == b.StepSide && a.Rise == b.Rise && a.Climb == b.Climb;
		}

		/// <summary>Whether two neighbouring cells are the bottom or the top of one flight and the floor it starts or ends on.</summary>
		public bool IsStairWay(Cell a, Cell b)
		{
			return IsStairWayFrom(a, b) || IsStairWayFrom(b, a);
		}

		private bool IsStairWayFrom(Cell floor, Cell stair)
		{
			CellState s = this[stair];
			if (s.Stair < 0)
			{
				return false;
			}
			DungeonStair flight = Stairs[s.Stair];
			return s.Use == CellUse.Stair && flight.Foot == floor && flight.Run(0) == stair
				|| s.Use == CellUse.StairAir && flight.Head == floor && flight.Run(1).Up() == stair;
		}

		/// <summary>The rooms' names, from what they are for and how many of a kind there are.</summary>
		internal string[] Labels()
		{
			var labels = new string[Spaces.Count];
			var counts = new int[(int)RoomRole.Passage + 2];
			for (int i = 0; i < labels.Length; i++)
			{
				DungeonSpace space = Spaces[i];
				AreaDesign area = AreaDesign.OfPreset(space.Preset);
				if (area != null)
				{
					labels[i] = area.Name;
					continue;
				}
				int count = ++counts[space.IsRoom ? (int)space.Role : counts.Length - 1];
				bool only = space.IsRoom && (space.Role == RoomRole.Start || space.Role == RoomRole.Boss || space.Role == RoomRole.Hub);
				labels[i] = (space.IsRoom ? Name(space.Role) : "Corridor") + (only ? "" : " " + count);
			}
			return labels;
		}

		private static string Name(RoomRole role)
		{
			switch (role)
			{
				case RoomRole.Start: return "Entrance";
				case RoomRole.Hub: return "Great hall";
				case RoomRole.Key: return "Key room";
				case RoomRole.Treasure: return "Treasure room";
				case RoomRole.MiniBoss: return "Champion's room";
				case RoomRole.Rest: return "Shrine";
				case RoomRole.Boss: return "Boss room";
				case RoomRole.Secret: return "Hidden room";
				case RoomRole.Passage: return "Passage";
				default: return "Room";
			}
		}

		/// <summary>Metres: where somebody stands in a cell: its middle, on its own floor, or away from the wall that cuts its corner off.</summary>
		public Vector3 Stand(Cell c)
		{
			CellState s = this[c];
			Vector3 at = World(c);
			at.y += s.Rise * Quarter + (s.Use == CellUse.Step ? s.Climb * Quarter * 0.5f : 0f);
			if (s.Cut == CellCut.None)
			{
				return at;
			}
			if (s.Cut != CellCut.Arc)
			{
				// A little nearer the wall than halfway: the largest body needs room to the pier behind it as well.
				const float off = 1f;
				at.x += s.Cut == CellCut.NorthEast || s.Cut == CellCut.SouthEast ? -off : off;
				at.z += s.Cut == CellCut.NorthEast || s.Cut == CellCut.NorthWest ? -off : off;
				return at;
			}
			foreach (DungeonArc arc in Arcs)
			{
				int alongX = Math.Abs(c.X - arc.Inner.X), alongZ = Math.Abs(c.Z - arc.Inner.Z);
				if (c.Y < arc.Inner.Y || c.Y >= arc.Inner.Y + arc.Storeys || alongX >= arc.Radius || alongZ >= arc.Radius || !(arc.At(alongX, alongZ) is Cell own && own.X == c.X && own.Z == c.Z))
				{
					continue;
				}
				// Towards the middle of the circle, until two metres are left to the wall.
				float farX = (alongX + 0.5f) * CellSize, farZ = (alongZ + 0.5f) * CellSize;
				float far = Mathf.Sqrt((float)((float)(farX * farX) + (float)(farZ * farZ))), most = arc.Radius * CellSize - 2f;
				if (far > most)
				{
					float share = (float)(most / far);
					float x = Mathf.Max((float)(farX * share), alongX * CellSize + 0.6f), z = Mathf.Max((float)(farZ * share), alongZ * CellSize + 0.6f);
					at.x += (x - farX) * (arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.SouthEast ? 1f : -1f);
					at.z += (z - farZ) * (arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.NorthWest ? 1f : -1f);
				}
				return at;
			}
			return at;
		}

		/// <summary>Metres: the middle of a cell's floor.</summary>
		public static Vector3 World(Cell c) => new Vector3((c.X + 0.5f) * CellSize, c.Y * StoreyHeight, (c.Z + 0.5f) * CellSize);
	}
}
