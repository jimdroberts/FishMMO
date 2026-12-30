using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One cell of a room preset, turned and stretched as it was asked for.</summary>
	public struct RoomCell
	{
		/// <summary><see cref="CellUse.Empty"/> where the room is not.</summary>
		public CellUse Use;
		/// <summary>As in <see cref="CellState"/>: quarters of a storey its floor is raised by, and for a step what it climbs and where to.</summary>
		public byte Rise, Climb, StepSide;
		/// <summary>The corner a wall takes off it, in the air over a floor as well.</summary>
		public CellCut Cut;
		/// <summary>Water stands on its floor.</summary>
		public bool Wet;
		/// <summary>Made by hands, in an area that is not: its rock is dressed, floor and walls.</summary>
		public bool Made;
		/// <summary>Its drops have no railing: they are <see cref="EdgeKind.Ledge"/>.</summary>
		public bool Open;
		/// <summary>Whether a door may be on its outer sides (<see cref="RoomLayout.DoorSide"/>). Already worked out for presets that name no places for doors.</summary>
		public bool Door;
		/// <summary>That door is come to by leaping, and no other way: never one of the way to the boss.</summary>
		public bool Far;
		/// <summary>Whether the way out after the boss goes through its outer side. Such a cell is not a <see cref="Door"/> as well: nobody should come in there.</summary>
		public bool Exit;
		/// <summary>A pile of rubble lies on it.</summary>
		public bool Rubble;
	}

	/// <summary>One flight of a room preset: two cells long, one storey up. As <see cref="DungeonStair"/>, in the layout's cells.</summary>
	public struct RoomStair
	{
		/// <summary>The flat cell before the lowest step.</summary>
		public Cell Foot;
		/// <summary>Which way it climbs.</summary>
		public int Side;

		public Cell Run(int index) => Foot.Step(Side, 1 + index);
		public Cell Head => Foot.Step(Side, 3).Up();
	}

	/// <summary>A waist-high wall on one side of a cell.</summary>
	public struct RoomLow
	{
		public Cell Cell;
		public int Side;
	}

	/// <summary>A place in a room preset that is meant for somebody or something.</summary>
	public struct RoomMark
	{
		public RoomMarkKind Kind;
		public Cell Cell;
	}

	/// <summary>
	/// A room preset as cells, turned, mirrored and stretched: ready to be copied into a plan. Everything in it counts in its
	/// own cells: x east and z north from its low corner, y up from its lowest level.
	/// </summary>
	public sealed class RoomLayout
	{
		public readonly int SizeX, SizeZ, Levels;
		private readonly RoomCell[] cells;
		/// <summary>Rock with the room all round it, a column or a stair's core: no corridor ever comes to it.</summary>
		private bool[] core;
		/// <summary>Whether the preset says where its doors may be; else they may be wherever one fits.</summary>
		public bool NamedDoors;

		public readonly List<RoomStair> Stairs = new List<RoomStair>();
		public readonly List<DungeonArc> Arcs = new List<DungeonArc>();
		/// <summary>Their <see cref="DungeonPier.Space"/> is -1.</summary>
		public readonly List<DungeonPier> Piers = new List<DungeonPier>();
		public readonly List<RoomLow> Lows = new List<RoomLow>();
		/// <summary>Their <see cref="DungeonLandmark.Space"/> is -1. A layout's own: nobody else has them.</summary>
		public readonly List<DungeonLandmark> Landmarks = new List<DungeonLandmark>();
		public readonly List<RoomMark> Marks = new List<RoomMark>();
		/// <summary>Their <see cref="DungeonMover.Space"/> is -1.</summary>
		public readonly List<DungeonMover> Movers = new List<DungeonMover>();
		/// <summary>Where one lands; a <see cref="DungeonHole.Landing"/> at y -1 is in whatever lies below the room.</summary>
		public readonly List<DungeonHole> Holes = new List<DungeonHole>();

		public RoomLayout(int sizeX, int sizeZ, int levels)
		{
			SizeX = sizeX;
			SizeZ = sizeZ;
			Levels = levels;
			cells = new RoomCell[sizeX * sizeZ * levels];
		}

		public ref RoomCell At(int x, int y, int z) => ref cells[(y * SizeZ + z) * SizeX + x];
		public ref RoomCell At(Cell c) => ref cells[(c.Y * SizeZ + c.Z) * SizeX + c.X];

		public bool Inside(Cell c) => c.X >= 0 && c.Y >= 0 && c.Z >= 0 && c.X < SizeX && c.Y < Levels && c.Z < SizeZ;

		/// <summary>What is in a cell; <see cref="CellUse.Empty"/> outside the layout.</summary>
		public CellUse Use(Cell c) => Inside(c) ? At(c).Use : CellUse.Empty;

		/// <summary>Whether the room ends on that side of a cell.</summary>
		public bool Outer(Cell c, int side) => Use(c.Step(side)) == CellUse.Empty;

		/// <summary>Whether a corridor can come to that side of a cell: the room ends there, and not at rock the room goes round.</summary>
		public bool Reached(Cell c, int side) => Outer(c, side) && !Core(c.Step(side));

		/// <summary>Whether a door can be on that side of a cell.</summary>
		public bool DoorSide(Cell c, int side) => Inside(c) && At(c).Door && Reached(c, side);

		/// <summary>Whether the way out after the boss can be on that side of a cell.</summary>
		public bool ExitSide(Cell c, int side) => Inside(c) && At(c).Exit && Reached(c, side);

		private bool Core(Cell c) => core != null && Inside(c) && core[(c.Y * SizeZ + c.Z) * SizeX + c.X];

		/// <summary>Finds the rock the room goes round, storey by storey. Once, when every cell is what it stays.</summary>
		internal void FindCores()
		{
			core = new bool[cells.Length];
			for (int i = 0; i < cells.Length; i++)
			{
				core[i] = cells[i].Use == CellUse.Empty;
			}
			var open = new Stack<Cell>();
			for (int y = 0; y < Levels; y++)
			{
				for (int x = 0; x < SizeX; x++)
				{
					Clear(new Cell(x, y, 0));
					Clear(new Cell(x, y, SizeZ - 1));
				}
				for (int z = 0; z < SizeZ; z++)
				{
					Clear(new Cell(0, y, z));
					Clear(new Cell(SizeX - 1, y, z));
				}
				while (open.Count > 0)
				{
					Cell c = open.Pop();
					for (int side = 0; side < 4; side++)
					{
						Clear(c.Step(side));
					}
				}
			}

			void Clear(Cell c)
			{
				if (Core(c))
				{
					core[(c.Y * SizeZ + c.Z) * SizeX + c.X] = false;
					open.Push(c);
				}
			}
		}
	}
}
