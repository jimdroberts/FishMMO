using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// From the drawn maps to cells: stretched, checked and turned.
	public sealed partial class RoomPreset
	{
		/// <summary>
		/// The room as cells. <paramref name="turn"/>: quarter turns to the right, plus 4 to mirror it first (east for west). The
		/// extra columns and rows are counted as it is drawn, before it is turned, and brought inside what it can be stretched by.
		/// </summary>
		public RoomLayout Lay(int turn, int extraX, int extraZ)
		{
			RoomLayout layout = whole ?? Build(Math.Max(0, Math.Min(extraX, MostX)), Math.Max(0, Math.Min(extraZ, MostZ)), out _);
			return (turn & 7) == 0 ? layout : Turned(layout, turn & 7);
		}

		/// <summary>Checks the room as it is drawn and at its largest; what is wrong with it, or null.</summary>
		private string CheckAll()
		{
			for (int way = 0; way < 4; way++)
			{
				int x = (way & 1) != 0 ? MostX : 0, z = (way & 2) != 0 ? MostZ : 0;
				if (way > 0 && x == 0 && z == 0 || way == 3 && (x == 0 || z == 0))
				{
					continue;
				}
				RoomLayout layout = Build(x, z, out string why);
				why = why ?? CheckWays(layout, x, z) ?? CheckLifts(layout, x, z);
				if (why != null)
				{
					return way == 0 ? why : $"stretched by {x} columns and {z} rows: {why}";
				}
			}
			return null;
		}

		/// <summary>Which drawn line each laid one is, and where each drawn one is laid first.</summary>
		private static int[] Lay(List<RoomStretch> lines, int count, int extra, out int[] first)
		{
			var times = new int[count];
			int all = count + extra;
			for (int i = 0; i < count; i++)
			{
				times[i] = 1;
			}
			foreach (RoomStretch line in lines)
			{
				times[line.Line] += line.Least;
				all += line.Least;
			}
			// One to each in turn, so a room with two of them grows evenly.
			for (int round = 1; extra > 0; round++)
			{
				foreach (RoomStretch line in lines)
				{
					if (extra > 0 && line.Most - line.Least >= round)
					{
						times[line.Line]++;
						extra--;
					}
				}
			}
			var from = new int[all];
			first = new int[count + 1];
			for (int i = 0, at = 0; i < count; i++)
			{
				first[i] = at;
				for (int n = 0; n < times[i]; n++)
				{
					from[at++] = i;
				}
				first[i + 1] = at;
			}
			return from;
		}

		/// <summary>What a room is being made from: its drawing, laid out line by line, and where each cell is in the text.</summary>
		private sealed class Drawing
		{
			public RoomPreset Room;
			public RoomLayout Layout;
			public int[] Columns, Rows, FirstColumn, FirstRow;

			public char this[Cell c] => Layout.Inside(c) ? Room.maps[c.Y][Rows[Layout.SizeZ - 1 - c.Z]][Columns[c.X]] : ' ';

			public string Name(Cell c) => Layout.Inside(c)
				? RoomPreset.Place(Columns[c.X] + Room.cutColumns, Rows[Layout.SizeZ - 1 - c.Z] + Room.cutRows, c.Y)
				: $"level {c.Y}, off the map";

			/// <summary>The cell of a place in the drawing: the middle one where its line is laid more than once.</summary>
			public Cell At(Spot at) => new Cell((FirstColumn[at.Column] + FirstColumn[at.Column + 1] - 1) / 2, Math.Max(at.Level, 0),
				Layout.SizeZ - 1 - (FirstRow[at.Row] + FirstRow[at.Row + 1] - 1) / 2);

			/// <summary>The lowest level at which a cell is a floor, when none is named; -1 when there is none.</summary>
			public int Level(Cell c, int named)
			{
				for (int y = named < 0 ? 0 : named; y < (named < 0 ? Layout.Levels : named + 1); y++)
				{
					if (Layout.Use(new Cell(c.X, y, c.Z)) == CellUse.Floor)
					{
						return y;
					}
				}
				return -1;
			}
		}

		private Drawing Draw(int extraX, int extraZ)
		{
			var drawing = new Drawing { Room = this };
			drawing.Columns = Lay(stretchX, maps[0][0].Length, extraX, out drawing.FirstColumn);
			drawing.Rows = Lay(stretchZ, maps[0].Length, extraZ, out drawing.FirstRow);
			return drawing;
		}

		private RoomLayout Build(int extraX, int extraZ, out string why)
		{
			Drawing drawing = Draw(extraX, extraZ);
			var layout = drawing.Layout = new RoomLayout(drawing.Columns.Length, drawing.Rows.Length, Levels);
			Cells(drawing);
			why = Flights(drawing) ?? Steps(drawing) ?? Air(drawing) ?? Cuts(drawing) ?? Rounds(drawing) ?? Drops(drawing) ?? Things(drawing) ?? Doors(drawing);
			return layout;
		}

		private static void Cells(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						ref RoomCell cell = ref layout.At(x, y, z);
						char c = drawing[new Cell(x, y, z)];
						switch (c)
						{
							case ' ': break;
							case ':': cell.Use = CellUse.Air; break;
							case 'x': cell.Use = CellUse.Clipped; break;
							case '!': cell.Use = CellUse.Hole; break;
							case '>': case '<': case '^': case 'v': cell.Use = CellUse.Stair; break;
							case 'n': case 'e': case 's': case 'w':
								cell.Use = CellUse.Step;
								cell.StepSide = (byte)SideLetters.IndexOf(c);
								break;
							default:
								cell.Use = CellUse.Floor;
								cell.Rise = c >= '1' && c <= '3' ? (byte)(c - '0') : (byte)0;
								cell.Wet = c == '~';
								cell.Open = c == '_';
								cell.Rubble = c == '#';
								cell.Door = c == 'D';
								cell.Exit = c == 'E';
								break;
						}
					}
				}
			}
		}

		/// <summary>Whether a wall takes something off a floor as it is drawn.</summary>
		private static bool IsCut(char drawn) => drawn == 'o' || drawn == '/' || drawn == '\\';

		/// <summary>A floor at its storey's own height, square: where a flight can begin or end.</summary>
		private static bool Flat(Drawing drawing, Cell c) => drawing.Layout.Use(c) == CellUse.Floor && drawing.Layout.At(c).Rise == 0 && !IsCut(drawing[c]);

		private static string Flights(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			const string ways = "^>v<";
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						var at = new Cell(x, y, z);
						char c = drawing[at];
						int side = ways.IndexOf(c);
						if (side < 0 || drawing[at.Step(side, -1)] == c)
						{
							continue;
						}
						if (drawing[at.Step(side)] != c || drawing[at.Step(side, 2)] == c)
						{
							return $"{drawing.Name(at)}: a flight of stairs is two cells long, two \"{c}\" in a row, with a flat floor before and after.";
						}
						var stair = new RoomStair { Foot = at.Step(side, -1), Side = side };
						if (!Flat(drawing, stair.Foot))
						{
							return $"{drawing.Name(at)}: the stairs have no foot: the cell before them must be a floor that is neither raised nor cut.";
						}
						if (!Flat(drawing, stair.Head))
						{
							return $"{drawing.Name(at.Step(side))}: the stairs have no head: the cell after them must be a floor one level up, neither raised nor cut.";
						}
						for (int i = 0; i < 2; i++)
						{
							Cell over = stair.Run(i).Up();
							char drawn = drawing[over];
							if (drawn != ' ' && drawn != ':')
							{
								return $"{drawing.Name(over)}: there are stairs under this cell, so it can only be air.";
							}
							layout.At(over).Use = CellUse.StairAir;
						}
						layout.Stairs.Add(stair);
					}
				}
			}
			return null;
		}

		private static string Steps(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						var at = new Cell(x, y, z);
						char c = drawing[at];
						int side = SideLetters.IndexOf(c);
						if (side < 0 || drawing[at.Step(side, -1)] == c)
						{
							continue;
						}
						Cell before = at.Step(side, -1), after = at;
						int count = 0;
						for (; drawing[after] == c; after = after.Step(side))
						{
							count++;
						}
						if (layout.Use(before) != CellUse.Floor || IsCut(drawing[before]))
						{
							return $"{drawing.Name(at)}: the step has no foot: the cell before it must be a floor that is not cut.";
						}
						if (layout.Use(after) == CellUse.Empty)
						{
							after = after.Up();
						}
						if (layout.Use(after) != CellUse.Floor || IsCut(drawing[after]))
						{
							return $"{drawing.Name(at)}: the step has no head: the cell after it must be a higher floor that is not cut, or one of the next level with nothing under it.";
						}
						int low = layout.At(before).Rise, climb = (after.Y - y) * 4 + layout.At(after).Rise - low;
						if (climb < count || climb > count * 2)
						{
							return climb <= 0
								? $"{drawing.Name(at)}: the step leads nowhere: the floor after it is no higher than the one before."
								: $"{drawing.Name(at)}: {(count > 1 ? count + " steps climb" : "the step climbs")} {climb} quarters of a storey; each climbs one or two.";
						}
						for (int i = 0; i < count; i++)
						{
							// What is left, shared among the steps that are left: the lower ones take what is over.
							int own = (climb + count - i - 1) / (count - i);
							Cell step = at.Step(side, i);
							if (low + own > 4)
							{
								return $"{drawing.Name(step)}: the steps climb past the next storey; end them at its floor.";
							}
							layout.At(step).Rise = (byte)low;
							layout.At(step).Climb = (byte)own;
							low += own;
							climb -= own;
						}
					}
				}
			}
			return null;
		}

		private static string Air(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						var at = new Cell(x, y, z);
						RoomCell cell = layout.At(at);
						if (cell.Use == CellUse.Air && layout.Use(at.Up(-1)) == CellUse.Empty)
						{
							return $"{drawing.Name(at)}: air with nothing of the room under it.";
						}
						if ((cell.Rise > 0 || cell.Use == CellUse.Step) && layout.Use(at.Up()) != CellUse.Air)
						{
							return $"{drawing.Name(at)}: {(cell.Use == CellUse.Step ? "a step" : "a raised floor")} needs open air of the room over it (\":\" on the next level).";
						}
					}
				}
			}
			return null;
		}

		/// <summary>Which corner of a cell lies between two sides where the room ends, when those are the only two; none otherwise.</summary>
		private static CellCut Corner(RoomLayout layout, Cell at)
		{
			int open = 0;
			for (int side = 0; side < 4; side++)
			{
				open |= layout.Outer(at, side) ? 1 << side : 0;
			}
			return open == 3 ? CellCut.NorthEast : open == 6 ? CellCut.SouthEast : open == 12 ? CellCut.SouthWest : open == 9 ? CellCut.NorthWest : CellCut.None;
		}

		private static string Cuts(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						var at = new Cell(x, y, z);
						char c = drawing[at];
						ref RoomCell cell = ref layout.At(at);
						if (c == '/' || c == '\\')
						{
							cell.Cut = Corner(layout, at);
							bool rising = cell.Cut == CellCut.NorthWest || cell.Cut == CellCut.SouthEast;
							if (cell.Cut == CellCut.None || rising != (c == '/'))
							{
								return $"{drawing.Name(at)}: a cut corner \"{c}\" lies between exactly two sides where the room ends, {(c == '/' ? "north and west or south and east" : "north and east or south and west")}, and has the room on the other two.";
							}
						}
						else if (cell.Use == CellUse.Air && y > 0 && layout.At(x, y - 1, z).Cut != CellCut.None)
						{
							// The wall goes on up.
							cell.Cut = layout.At(x, y - 1, z).Cut;
							int first = (int)cell.Cut - 1;
							if (!layout.Outer(at, first) || !layout.Outer(at, first + 1 & 3))
							{
								return $"{drawing.Name(at)}: this air is over a cut corner, so the room must end on the same two sides here; or draw a floor over the corner.";
							}
						}
					}
				}
			}
			return null;
		}

		/// <summary>Whether a round wall of that radius runs through a cell so far from its middle, or cuts it off altogether.</summary>
		private static bool Crossed(int radius, int alongX, int alongZ) => (alongX + 1) * (alongX + 1) + (alongZ + 1) * (alongZ + 1) > radius * radius;

		private static string Rounds(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			var done = new bool[layout.SizeX * layout.SizeZ];
			for (int y = 0; y < layout.Levels; y++)
			{
				Array.Clear(done, 0, done.Length);
				string why = RoundsUp(drawing, y, done) ?? NewRounds(drawing, y, 3, done) ?? NewRounds(drawing, y, 2, done);
				if (why != null)
				{
					return why;
				}
				for (int i = 0; i < done.Length; i++)
				{
					var at = new Cell(i % layout.SizeX, y, i / layout.SizeX);
					// The cells inside a circle may be drawn as part of its square as well.
					if (!done[i] && drawing[at] == 'o' && !layout.Arcs.Exists(arc => Within(arc, at)))
					{
						return $"{drawing.Name(at)}: this \"o\" is part of no round corner: they are squares of two by two, or three by three with an \"x\" at the far corner, at a corner of the room.";
					}
				}
			}
			return null;
		}

		/// <summary>The round walls of the level below go on where the room has air over them.</summary>
		private static string RoundsUp(Drawing drawing, int y, bool[] done)
		{
			RoomLayout layout = drawing.Layout;
			int known = layout.Arcs.Count;
			for (int i = 0; i < known; i++)
			{
				DungeonArc arc = layout.Arcs[i];
				if (arc.Inner.Y + arc.Storeys != y)
				{
					continue;
				}
				int air = 0, round = 0, other = 0;
				for (int a = 0; a < arc.Radius * arc.Radius; a++)
				{
					if (Crossed(arc.Radius, a % arc.Radius, a / arc.Radius))
					{
						char c = drawing[arc.At(a % arc.Radius, a / arc.Radius).Up(arc.Storeys)];
						air += c == ':' ? 1 : 0;
						round += c == 'o' || c == 'x' ? 1 : 0;
						other += c != ':' && c != 'o' && c != 'x' ? 1 : 0;
					}
				}
				if (air == 0)
				{
					continue;
				}
				var up = new Cell(arc.Inner.X, y, arc.Inner.Z);
				if (other > 0)
				{
					return $"{drawing.Name(up)}: the round wall from the level below goes on up beside this cell, so all the cells it runs through must be \":\" or \"o\" here.";
				}
				if (round == 0)
				{
					arc.Storeys++;
					layout.Arcs[i] = arc;
				}
				else
				{
					// A gallery along the wall: a wall of its own from this floor up.
					layout.Arcs.Add(new DungeonArc { Inner = up, Radius = arc.Radius, Corner = arc.Corner, Storeys = 1 });
				}
				arc.Inner = up;
				string why = Round(drawing, arc, done);
				if (why != null)
				{
					return why;
				}
			}
			return null;
		}

		private static string NewRounds(Drawing drawing, int y, int radius, bool[] done)
		{
			RoomLayout layout = drawing.Layout;
			for (int i = 0; i < done.Length; i++)
			{
				var at = new Cell(i % layout.SizeX, y, i / layout.SizeX);
				if (done[i] || drawing[at] != (radius == 3 ? 'x' : 'o'))
				{
					continue;
				}
				CellCut corner = Corner(layout, at);
				if (corner == CellCut.None)
				{
					if (radius == 2)
					{
						continue;
					}
					return $"{drawing.Name(at)}: the far corner \"x\" of a round wall lies between exactly two sides where the room ends.";
				}
				var arc = new DungeonArc { Inner = at, Radius = radius, Corner = corner, Storeys = 1 };
				// From the far corner back to the middle.
				arc.Inner = arc.At(1 - radius, 1 - radius);
				bool whole = true;
				for (int a = 0; a < radius * radius; a++)
				{
					int alongX = a % radius, alongZ = a / radius;
					Cell own = arc.At(alongX, alongZ);
					bool far = radius == 3 && alongX == 2 && alongZ == 2;
					whole &= layout.Use(own) != CellUse.Empty && (!Crossed(radius, alongX, alongZ) || !done[own.Z * layout.SizeX + own.X] && drawing[own] == (far ? 'x' : 'o'));
				}
				if (!whole)
				{
					if (radius == 2)
					{
						continue;
					}
					return $"{drawing.Name(at)}: a round corner with an \"x\" is a square of three by three cells, with \"o\" along both outer sides of it.";
				}
				layout.Arcs.Add(arc);
				string why = Round(drawing, arc, done);
				if (why != null)
				{
					return why;
				}
			}
			return null;
		}

		private static bool Within(in DungeonArc arc, Cell c)
		{
			int alongX = Math.Abs(c.X - arc.Inner.X), alongZ = Math.Abs(c.Z - arc.Inner.Z);
			return alongX < arc.Radius && alongZ < arc.Radius && c.Y >= arc.Inner.Y && c.Y < arc.Inner.Y + arc.Storeys && arc.At(alongX, alongZ).Up(c.Y - arc.Inner.Y) == c;
		}

		/// <summary>Marks the cells one storey of a round wall runs through, and checks that the room ends behind it.</summary>
		private static string Round(Drawing drawing, in DungeonArc arc, bool[] done)
		{
			int sideX = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.SouthEast ? 1 : 3, sideZ = arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.NorthWest ? 0 : 2;
			for (int a = 0; a < arc.Radius * arc.Radius; a++)
			{
				int alongX = a % arc.Radius, alongZ = a / arc.Radius;
				if (!Crossed(arc.Radius, alongX, alongZ))
				{
					continue;
				}
				Cell own = arc.At(alongX, alongZ);
				if (alongX == arc.Radius - 1 && !drawing.Layout.Outer(own, sideX) || alongZ == arc.Radius - 1 && !drawing.Layout.Outer(own, sideZ))
				{
					return $"{drawing.Name(own)}: the room goes on behind the round wall here; it must end along both outer sides of the round corner.";
				}
				drawing.Layout.At(own).Cut = CellCut.Arc;
				done[own.Z * drawing.Layout.SizeX + own.X] = true;
			}
			return null;
		}

		private static string Drops(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						var at = new Cell(x, y, z);
						if (layout.At(at).Use != CellUse.Hole)
						{
							continue;
						}
						Cell landing = at.Up(-1);
						while (landing.Y >= 0 && layout.Use(landing) == CellUse.Air)
						{
							landing = landing.Up(-1);
						}
						if (landing.Y >= 0 && layout.Use(landing) != CellUse.Floor)
						{
							return $"{drawing.Name(at)}: the hole has no floor of the room under it.";
						}
						layout.Holes.Add(new DungeonHole { Top = at, Landing = landing });
					}
				}
			}
			return null;
		}

		/// <summary>Piers, low walls, landmarks and marks.</summary>
		private string Things(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			foreach (PierLine line in piers)
			{
				int x = drawing.FirstColumn[line.At.Column], z = layout.SizeZ - drawing.FirstRow[line.At.Row], stands = -1;
				for (int y = Math.Max(line.At.Level, 0); y < (line.At.Level < 0 ? layout.Levels : line.At.Level + 1) && stands < 0; y++)
				{
					bool all = true;
					for (int i = 0; i < 4; i++)
					{
						all &= layout.Use(new Cell(x - (i & 1), y, z - (i >> 1))) == CellUse.Floor;
					}
					stands = all ? y : -1;
				}
				if (stands < 0)
				{
					return $"the pier at {Given(line.At)} must have a floor on all four sides of that corner.";
				}
				foreach (DungeonArc arc in layout.Arcs)
				{
					// Whoever is in so small a round corner stands right there, away from the wall. As the validator has it.
					Cell near = arc.At(0, 0), far = arc.At(1, 1);
					if (arc.Radius == 2 && stands >= arc.Inner.Y && stands < arc.Inner.Y + arc.Storeys && x == Math.Max(near.X, far.X) && z == Math.Max(near.Z, far.Z))
					{
						return $"the pier at {Given(line.At)} stands in the middle of a round corner two cells wide and leaves nobody room there.";
					}
				}
				layout.Piers.Add(new DungeonPier { Corner = new Cell(x, stands, z), Space = -1, Low = line.Low });
			}
			foreach (LowLine line in lows)
			{
				int side = line.Side;
				// Where its line is laid more than once: along all of them, or on the outermost.
				int left = drawing.FirstColumn[line.At.Column], right = drawing.FirstColumn[line.At.Column + 1] - 1;
				int top = drawing.FirstRow[line.At.Row], bottom = drawing.FirstRow[line.At.Row + 1] - 1;
				left = side == 1 ? right : left;
				right = side == 3 ? left : right;
				top = side == 2 ? bottom : top;
				bottom = side == 0 ? top : bottom;
				for (int row = top; row <= bottom; row++)
				{
					for (int x = left; x <= right; x++)
					{
						var at = new Cell(x, 0, layout.SizeZ - 1 - row);
						at = at.Up(drawing.Level(at, line.At.Level));
						if (at.Y < 0 || layout.Use(at.Step(side)) != CellUse.Floor || layout.At(at.Step(side)).Rise != layout.At(at).Rise)
						{
							return $"the low wall at {Given(line.At)} must have a floor of the same height on both sides.";
						}
						layout.Lows.Add(new RoomLow { Cell = at, Side = side });
					}
				}
			}
			foreach (LandLine line in lands)
			{
				Cell at = drawing.At(line.At);
				at = new Cell(at.X, drawing.Level(at, line.At.Level), at.Z);
				if (at.Y < 0 || layout.At(at).Cut != CellCut.None)
				{
					return $"the {line.Piece} at {Given(line.At)} must stand on a floor that is not cut.";
				}
				if (layout.Stairs.Exists(stair => stair.Foot == at || stair.Head == at))
				{
					return $"the {line.Piece} at {Given(line.At)} stands in the way of the stairs.";
				}
				if (layout.At(at).Door || layout.At(at).Exit)
				{
					return $"the {line.Piece} at {Given(line.At)} stands in a doorway.";
				}
				layout.Landmarks.Add(new DungeonLandmark { Space = -1, Cell = at, Side = line.Side, Piece = line.Piece, Scale = line.Scale });
			}
			foreach (MarkLine line in marks)
			{
				Cell at = drawing.At(line.At);
				at = new Cell(at.X, drawing.Level(at, line.At.Level), at.Z);
				if (at.Y < 0)
				{
					return $"the mark \"{line.Kind.ToString().ToLowerInvariant()}\" at {Given(line.At)} is on no floor.";
				}
				layout.Marks.Add(new RoomMark { Kind = line.Kind, Cell = at });
			}
			return null;
		}

		/// <summary>A place as the text gives it.</summary>
		private string Given(Spot at) => Name(new Spot { Column = at.Column + cutColumns, Row = at.Row + cutRows, Level = at.Level });

		private string Doors(Drawing drawing)
		{
			RoomLayout layout = drawing.Layout;
			bool named = Array.Exists(maps, map => Array.Exists(map, row => row.IndexOf('D') >= 0)), any = false;
			layout.NamedDoors = named;
			layout.FindCores();
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						var at = new Cell(x, y, z);
						ref RoomCell cell = ref layout.At(at);
						if (cell.Use != CellUse.Floor)
						{
							continue;
						}
						bool outer = layout.Reached(at, 0) || layout.Reached(at, 1) || layout.Reached(at, 2) || layout.Reached(at, 3);
						if ((cell.Door || cell.Exit) && !outer)
						{
							return $"{drawing.Name(at)}: a door is drawn here (\"{drawing[at]}\") and no corridor can come to it: the room goes on on every side, or round the rock beside it.";
						}
						if (!named && outer && !cell.Exit && cell.Rise == 0 && cell.Cut == CellCut.None && !cell.Rubble)
						{
							cell.Door = !layout.Landmarks.Exists(land => land.Cell == at);
						}
						any |= cell.Door;
					}
				}
			}
			return any ? null : "no door can be put anywhere: it needs a floor at the edge of the room that is neither raised nor cut.";
		}

		/// <summary>Whether every floor can be come to from the doors and left again on foot.</summary>
		private string CheckWays(RoomLayout layout, int extraX, int extraZ)
		{
			var ground = new RoomGround(layout);
			int stray = ground.Stray(out bool noWayBack);
			if (stray < 0)
			{
				return null;
			}
			Drawing drawing = Draw(extraX, extraZ);
			drawing.Layout = layout;
			string at = drawing.Name(ground.Floors[stray]);
			return noWayBack ? $"{at}: there is a way to this floor and none back on foot." : $"{at}: this floor cannot be come to on foot from the doors.";
		}

		/// <summary>Whether each lift that is drawn has a gallery to rise to. What it is built of is only known in a dungeon (<see cref="DungeonLifts.TryRead"/>).</summary>
		private string CheckLifts(RoomLayout layout, int extraX, int extraZ)
		{
			foreach (DungeonLandmark landmark in layout.Landmarks)
			{
				if (!DungeonLifts.Is(landmark))
				{
					continue;
				}
				string why = null;
				RoomCell foot = layout.At(landmark.Cell);
				if (foot.Use != CellUse.Floor || foot.Rise != 0 || foot.Cut != CellCut.None)
				{
					why = "a lift rises from a level floor that is neither raised nor cut";
				}
				bool gallery = false;
				for (int up = 1; up <= DungeonLifts.MostStoreys && !gallery && layout.Use(landmark.Cell.Up(up)) == CellUse.Air; up++)
				{
					Cell at = landmark.Cell.Up(up).Step(landmark.Side & 3);
					gallery = layout.Use(at) == CellUse.Floor && layout.At(at).Rise == 0 && !layout.At(landmark.Cell.Up(up)).Open;
				}
				why = why ?? (gallery ? null : "there is no floor with a railing on the side it looks to, one to four storeys up, for the lift to rise to");
				if (why != null)
				{
					Drawing drawing = Draw(extraX, extraZ);
					drawing.Layout = layout;
					return $"{drawing.Name(landmark.Cell)}: {why}.";
				}
			}
			return null;
		}

		/// <summary>The layout mirrored first when <paramref name="turn"/> has 4 in it, then turned so many quarters to the right.</summary>
		private static RoomLayout Turned(RoomLayout from, int turn)
		{
			bool mirror = (turn & 4) != 0;
			int quarters = turn & 3;
			var to = new RoomLayout((quarters & 1) == 0 ? from.SizeX : from.SizeZ, (quarters & 1) == 0 ? from.SizeZ : from.SizeX, from.Levels) { NamedDoors = from.NamedDoors };
			for (int y = 0; y < from.Levels; y++)
			{
				for (int z = 0; z < from.SizeZ; z++)
				{
					for (int x = 0; x < from.SizeX; x++)
					{
						var at = new Cell(x, y, z);
						RoomCell cell = from.At(at);
						if (cell.Use == CellUse.Step)
						{
							cell.StepSide = (byte)Side(cell.StepSide);
						}
						cell.Cut = CutOf(cell.Cut);
						to.At(Put(at, 1)) = cell;
					}
				}
			}
			foreach (RoomStair stair in from.Stairs)
			{
				to.Stairs.Add(new RoomStair { Foot = Put(stair.Foot, 1), Side = Side(stair.Side) });
			}
			foreach (DungeonArc arc in from.Arcs)
			{
				to.Arcs.Add(new DungeonArc { Inner = Put(arc.Inner, 1), Radius = arc.Radius, Corner = CutOf(arc.Corner), Storeys = arc.Storeys });
			}
			foreach (DungeonPier pier in from.Piers)
			{
				to.Piers.Add(new DungeonPier { Corner = Put(pier.Corner, 0), Space = -1, Low = pier.Low });
			}
			foreach (RoomLow low in from.Lows)
			{
				to.Lows.Add(new RoomLow { Cell = Put(low.Cell, 1), Side = Side(low.Side) });
			}
			foreach (DungeonLandmark land in from.Landmarks)
			{
				to.Landmarks.Add(new DungeonLandmark { Space = -1, Cell = Put(land.Cell, 1), Side = Side(land.Side), Piece = land.Piece, Scale = land.Scale });
			}
			foreach (DungeonMover mover in from.Movers)
			{
				DungeonMover own = mover;
				own.From = Put(mover.From, 1);
				own.Side = Side(mover.Side);
				own.Off = Side(mover.Off);
				to.Movers.Add(own);
			}
			foreach (RoomMark mark in from.Marks)
			{
				to.Marks.Add(new RoomMark { Kind = mark.Kind, Cell = Put(mark.Cell, 1) });
			}
			foreach (DungeonHole hole in from.Holes)
			{
				to.Holes.Add(new DungeonHole { Top = Put(hole.Top, 1), Landing = Put(hole.Landing, 1) });
			}
			to.FindCores();
			return to;

			int Side(int side) => (mirror ? 4 - side : side) + quarters & 3;

			// Each corner lies between its own number's side and the next: mirrored, north-east is north-west.
			CellCut CutOf(CellCut cut) => cut == CellCut.None || cut == CellCut.Arc ? cut : (CellCut)(((mirror ? 4 - (int)cut : (int)cut - 1) + quarters & 3) + 1);

			// A cell takes up one of its line; a corner of the grid none, for there is one more of those.
			Cell Put(Cell c, int own)
			{
				int x = mirror ? from.SizeX - own - c.X : c.X, z = c.Z, wide = from.SizeX, deep = from.SizeZ;
				for (int i = 0; i < quarters; i++)
				{
					int down = wide - own - x;
					x = z;
					z = down;
					int other = wide;
					wide = deep;
					deep = other;
				}
				return new Cell(x, c.Y, z);
			}
		}
	}
}
