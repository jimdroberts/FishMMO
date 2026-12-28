#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A pier, a low wall, a landmark or a mark of a room that is being drawn.</summary>
	public struct RoomDraftThing
	{
		public enum Sort : byte
		{
			/// <summary>On a corner of the grid: the top left one of its cell.</summary>
			Pier,
			LowPier,
			LowWall,
			Landmark,
			Mark,
		}

		public Sort Kind;
		public int Column, Row;
		/// <summary>-1 where the text names none: then it stands on the lowest floor there.</summary>
		public int Level;
		/// <summary>The side a low wall is on, or a landmark looks to.</summary>
		public int Side;
		/// <summary>A landmark's piece.</summary>
		public string Piece;
		public float Scale;
		public RoomMarkKind Mark;

		public bool IsPier => Kind <= Sort.LowPier;
	}

	/// <summary>
	/// A room as it is being drawn: the same maps as a <see cref="RoomPreset"/>'s text, but it takes whatever has been drawn so
	/// far, right or wrong, so that one can go on from it. Rows are counted from the north, columns from the west, levels from
	/// the lowest. Nothing in it knows of the editor.
	/// </summary>
	public sealed class RoomDraft
	{
		public const char Nothing = ' ', Floor = '.', Air = ':', Water = '~', Door = 'D', Exit = 'E', Hole = '!', Open = '_', Rubble = '#', Round = 'o', RoundFar = 'x';
		/// <summary>Flights and one-cell steps by the side they climb to: north, east, south, west.</summary>
		public const string Flights = "^>v<", Steps = "nesw";

		public string Name = "My room", About = string.Empty;
		public float Weight = 1f;
		public readonly List<RoomRole> Roles = new List<RoomRole>();
		public readonly List<DungeonStyle> Styles = new List<DungeonStyle>();
		public readonly List<SpaceForm> Forms = new List<SpaceForm>();
		public readonly List<RoomStretch> StretchX = new List<RoomStretch>(), StretchZ = new List<RoomStretch>();
		public readonly List<RoomDraftThing> Things = new List<RoomDraftThing>();

		private readonly List<char[]> levels = new List<char[]>();

		public int Columns { get; private set; }
		public int Rows { get; private set; }
		public int Levels => levels.Count;

		public RoomDraft(int columns = 1, int rows = 1)
		{
			Columns = Math.Max(1, columns);
			Rows = Math.Max(1, rows);
			levels.Add(Blank());
		}

		private char[] Blank()
		{
			var map = new char[Columns * Rows];
			for (int i = 0; i < map.Length; i++)
			{
				map[i] = Nothing;
			}
			return map;
		}

		/// <summary>A plain room to start from: a floor with its corners cut off, and air over it.</summary>
		public static RoomDraft Plain(int columns = 8, int rows = 7)
		{
			var draft = new RoomDraft(columns, rows);
			draft.Roles.Add(RoomRole.Normal);
			draft.Styles.Add(DungeonStyle.Any);
			draft.Forms.Add(SpaceForm.Built);
			for (int r = 0; r < rows; r++)
			{
				for (int c = 0; c < columns; c++)
				{
					draft.Set(0, c, r, Floor);
				}
			}
			draft.Set(0, 0, 0, '/');
			draft.Set(0, columns - 1, 0, '\\');
			draft.Set(0, 0, rows - 1, '\\');
			draft.Set(0, columns - 1, rows - 1, '/');
			draft.AddLevel();
			return draft;
		}

		// ── The maps ──────────────────────────────────────────────────

		public bool Inside(int column, int row) => column >= 0 && row >= 0 && column < Columns && row < Rows;

		/// <summary>What is drawn in a cell; nothing outside the map.</summary>
		public char this[int level, int column, int row] => level >= 0 && level < levels.Count && Inside(column, row) ? levels[level][row * Columns + column] : Nothing;

		public void Set(int level, int column, int row, char what) => levels[level][row * Columns + column] = what;

		public static bool IsFlight(char c) => Flights.IndexOf(c) >= 0;
		public static bool IsStep(char c) => Steps.IndexOf(c) >= 0;
		public static bool IsCut(char c) => c == '/' || c == '\\';
		public static bool IsRound(char c) => c == Round || c == RoundFar;
		/// <summary>Whether there is something to stand on, a step included.</summary>
		public static bool IsFloor(char c) => c != Nothing && c != Air && c != Hole && c != RoundFar && !IsFlight(c);
		/// <summary>How many quarters of a storey a floor is raised.</summary>
		public static int Rise(char c) => c >= '1' && c <= '3' ? c - '0' : 0;

		/// <summary>One step to a side on the map: the first row is the northmost.</summary>
		public static void Move(int side, ref int column, ref int row, int count = 1)
		{
			column += side == 1 ? count : side == 3 ? -count : 0;
			row += side == 2 ? count : side == 0 ? -count : 0;
		}

		/// <summary>What is drawn beside a cell.</summary>
		public char Beside(int level, int column, int row, int side)
		{
			Move(side, ref column, ref row);
			return this[level, column, row];
		}

		/// <summary>The level whose drawing says what wall is round a cell: walls go on up through air, so it is the one under it.</summary>
		private int Ground(int level, int column, int row)
		{
			while (level > 0 && this[level, column, row] == Air)
			{
				level--;
			}
			return level;
		}

		/// <summary>The corner a slanting wall takes off a cell: the one between its two sides that border on nothing.</summary>
		public CellCut CutOf(int level, int column, int row)
		{
			level = Ground(level, column, row);
			char c = this[level, column, row];
			if (!IsCut(c))
			{
				return CellCut.None;
			}
			bool Off(int a, int b) => Beside(level, column, row, a) == Nothing && Beside(level, column, row, b) == Nothing;
			return c == '\\' ? Off(0, 1) || !Off(2, 3) ? CellCut.NorthEast : CellCut.SouthWest : Off(0, 3) || !Off(2, 1) ? CellCut.NorthWest : CellCut.SouthEast;
		}

		/// <summary>Whether the wall of a round corner goes through a cell or cuts it off, on this level or up from one below.</summary>
		public bool IsRoundAt(int level, int column, int row) => IsRound(this[Ground(level, column, row), column, row]);

		private static readonly (CellCut cut, int right, int down)[] Corners =
		{
			(CellCut.NorthWest, -1, -1), (CellCut.NorthEast, 1, -1), (CellCut.SouthEast, 1, 1), (CellCut.SouthWest, -1, 1),
		};

		/// <summary>
		/// The round corners of a level: for each the cell at its circle's middle, its radius and the way it bulges. Only the cells
		/// the wall runs through have to be drawn as one; what lies inside it may be any floor.
		/// </summary>
		public List<(int column, int row, int radius, CellCut corner)> Arcs(int level)
		{
			var arcs = new List<(int, int, int, CellCut)>();
			var taken = new bool[Columns * Rows];
			for (int radius = 3; radius >= 2; radius--)
			{
				for (int i = 0; i < taken.Length; i++)
				{
					int column = i % Columns, row = i / Columns;
					char far = this[Ground(level, column, row), column, row];
					if (taken[i] || far != (radius == 3 ? RoundFar : Round))
					{
						continue;
					}
					foreach ((CellCut cut, int right, int down) in Corners)
					{
						bool good = radius == 3 || this[level, column + right, row] == Nothing && this[level, column, row + down] == Nothing;
						for (int n = 1; n < radius && good; n++)
						{
							good = IsRoundAt(level, column - right * n, row) && IsRoundAt(level, column, row - down * n);
						}
						if (!good)
						{
							continue;
						}
						for (int n = 0; n < radius; n++)
						{
							taken[row * Columns + column - right * n] = taken[(row - down * n) * Columns + column] = true;
						}
						arcs.Add((column - right * (radius - 1), row - down * (radius - 1), radius, cut));
						break;
					}
				}
			}
			return arcs;
		}

		/// <summary>Whether a side of a cell lies behind the wall that takes its corner off.</summary>
		public bool IsCutOff(int level, int column, int row, int side)
		{
			switch (CutOf(level, column, row))
			{
				case CellCut.NorthEast: return side == 0 || side == 1;
				case CellCut.SouthEast: return side == 2 || side == 1;
				case CellCut.SouthWest: return side == 2 || side == 3;
				case CellCut.NorthWest: return side == 0 || side == 3;
				default: return IsRoundAt(level, column, row);
			}
		}

		// ── Changing its size ─────────────────────────────────────────

		/// <summary>Draws every level anew, each cell taken from where <paramref name="from"/> says.</summary>
		private void Redraw(int columns, int rows, Func<int, int, (int column, int row)> from, Func<char, char> change = null)
		{
			var made = new List<char[]>();
			for (int y = 0; y < levels.Count; y++)
			{
				var map = new char[columns * rows];
				for (int r = 0; r < rows; r++)
				{
					for (int c = 0; c < columns; c++)
					{
						(int column, int row) = from(c, r);
						char what = this[y, column, row];
						map[r * columns + c] = change != null ? change(what) : what;
					}
				}
				made.Add(map);
			}
			levels.Clear();
			levels.AddRange(made);
			Columns = columns;
			Rows = rows;
		}

		/// <summary>Makes room at the edges, so that a cell beside the map is on it. Says how far everything moved.</summary>
		public void MakeRoom(int column, int row, out int right, out int down)
		{
			int left = Math.Max(0, -column), top = Math.Max(0, -row);
			right = left;
			down = top;
			int columns = Math.Max(Columns, column + 1) + left, rows = Math.Max(Rows, row + 1) + top;
			if (columns != Columns || rows != Rows)
			{
				Redraw(columns, rows, (c, r) => (c - left, r - top));
				Shift(left, top);
			}
		}

		private void Shift(int right, int down)
		{
			for (int i = 0; i < Things.Count; i++)
			{
				RoomDraftThing thing = Things[i];
				thing.Column += right;
				thing.Row += down;
				Things[i] = thing;
			}
			ShiftAfter(StretchX, -1, right);
			ShiftAfter(StretchZ, -1, down);
		}

		private static void ShiftAfter(List<RoomStretch> lines, int after, int by)
		{
			for (int i = 0; i < lines.Count; i++)
			{
				RoomStretch line = lines[i];
				line.Line += line.Line > after ? by : 0;
				lines[i] = line;
			}
		}

		/// <summary>Takes off the empty columns and rows round the room.</summary>
		public void Trim()
		{
			int left = Columns, right = -1, top = Rows, bottom = -1;
			for (int y = 0; y < levels.Count; y++)
			{
				for (int i = 0; i < Columns * Rows; i++)
				{
					if (levels[y][i] != Nothing)
					{
						left = Math.Min(left, i % Columns);
						right = Math.Max(right, i % Columns);
						top = Math.Min(top, i / Columns);
						bottom = Math.Max(bottom, i / Columns);
					}
				}
			}
			if (right < 0 || left == 0 && top == 0 && right == Columns - 1 && bottom == Rows - 1)
			{
				return;
			}
			Redraw(right - left + 1, bottom - top + 1, (c, r) => (c + left, r + top));
			for (int i = 0; i < Things.Count; i++)
			{
				RoomDraftThing thing = Things[i];
				thing.Column -= left;
				thing.Row -= top;
				Things[i] = thing;
			}
			ShiftAfter(StretchX, -1, -left);
			ShiftAfter(StretchZ, -1, -top);
			Things.RemoveAll(t => !Inside(t.Column, t.Row));
			StretchX.RemoveAll(s => s.Line < 0 || s.Line >= Columns);
			StretchZ.RemoveAll(s => s.Line < 0 || s.Line >= Rows);
		}

		/// <summary>Lays a column or a row twice.</summary>
		public void Double(bool column, int line)
		{
			if (column)
			{
				Redraw(Columns + 1, Rows, (c, r) => (c <= line ? c : c - 1, r));
			}
			else
			{
				Redraw(Columns, Rows + 1, (c, r) => (c, r <= line ? r : r - 1));
			}
			MoveAfter(column, line, 1);
		}

		/// <summary>Takes a column or a row out.</summary>
		public void Remove(bool column, int line)
		{
			if ((column ? Columns : Rows) < 2)
			{
				return;
			}
			if (column)
			{
				Redraw(Columns - 1, Rows, (c, r) => (c < line ? c : c + 1, r));
			}
			else
			{
				Redraw(Columns, Rows - 1, (c, r) => (c, r < line ? r : r + 1));
			}
			Things.RemoveAll(t => (column ? t.Column : t.Row) == line);
			(column ? StretchX : StretchZ).RemoveAll(s => s.Line == line);
			MoveAfter(column, line, -1);
		}

		private void MoveAfter(bool column, int line, int by)
		{
			for (int i = 0; i < Things.Count; i++)
			{
				RoomDraftThing thing = Things[i];
				thing.Column += column && thing.Column > line ? by : 0;
				thing.Row += !column && thing.Row > line ? by : 0;
				Things[i] = thing;
			}
			ShiftAfter(column ? StretchX : StretchZ, line, by);
		}

		/// <summary>How many more times a column or row may be laid.</summary>
		public int StretchOf(bool column, int line)
		{
			foreach (RoomStretch stretch in column ? StretchX : StretchZ)
			{
				if (stretch.Line == line)
				{
					return stretch.Most;
				}
			}
			return 0;
		}

		public void SetStretch(bool column, int line, int most)
		{
			List<RoomStretch> lines = column ? StretchX : StretchZ;
			lines.RemoveAll(s => s.Line == line);
			if (most > 0)
			{
				lines.Add(new RoomStretch { Line = line, Least = 0, Most = most });
			}
		}

		// ── Levels ────────────────────────────────────────────────────

		/// <summary>A level more on top: air over whatever the room has under it.</summary>
		public void AddLevel()
		{
			char[] under = levels[levels.Count - 1], over = Blank();
			for (int i = 0; i < over.Length; i++)
			{
				over[i] = under[i] == Nothing ? Nothing : Air;
			}
			levels.Add(over);
		}

		/// <summary>A level less, from the top or any other; the room keeps one.</summary>
		public void RemoveLevel(int level)
		{
			if (levels.Count < 2 || level < 0 || level >= levels.Count)
			{
				return;
			}
			levels.RemoveAt(level);
			Things.RemoveAll(t => t.Level == level);
			for (int i = 0; i < Things.Count; i++)
			{
				RoomDraftThing thing = Things[i];
				thing.Level -= thing.Level > level ? 1 : 0;
				Things[i] = thing;
			}
		}

		// ── Painting ──────────────────────────────────────────────────

		/// <summary>
		/// Draws one cell. What needs air over it gets it, with a level more where there is none, and a new floor has the room go
		/// on over it as high as it is beside it. Says whether anything changed.
		/// </summary>
		public bool Paint(int level, int column, int row, char what)
		{
			char had = this[level, column, row];
			if (!Inside(column, row) || had == what)
			{
				return false;
			}
			if (IsRound(had))
			{
				// Half a round corner is none: the rest of it becomes plain floor.
				Unround(level, column, row);
			}
			if (IsFlight(had))
			{
				EraseFlight(level, column, row, had);
			}
			Set(level, column, row, what);
			if (what == Nothing)
			{
				// Nothing of the room hangs over a place it no longer has.
				for (int y = level + 1; y < levels.Count && this[y, column, row] == Air; y++)
				{
					Set(y, column, row, Nothing);
				}
				Things.RemoveAll(t => !t.IsPier && t.Column == column && t.Row == row && (t.Level == level || t.Level < 0));
				return true;
			}
			if (Rise(what) > 0 || IsStep(what))
			{
				if (level + 1 >= levels.Count && levels.Count < RoomPreset.MostLevels)
				{
					// The whole room goes up, not a chimney over one cell.
					AddLevel();
				}
				if (level + 1 < levels.Count)
				{
					Set(level + 1, column, row, Air);
				}
			}
			else if (had == Nothing)
			{
				Fill(level, column, row);
			}
			return true;
		}

		/// <summary>Opens the room upwards over a new cell as far as it is open beside it.</summary>
		private void Fill(int level, int column, int row)
		{
			for (int y = level + 1; y < levels.Count && this[y, column, row] == Nothing; y++)
			{
				bool beside = false;
				for (int side = 0; side < 4; side++)
				{
					beside |= Beside(y, column, row, side) != Nothing && Beside(level, column, row, side) != Nothing;
				}
				if (!beside)
				{
					return;
				}
				Set(y, column, row, Air);
			}
		}

		/// <summary>
		/// A flight of stairs, its lower cell first, climbing to a side: with a floor before its foot and one a level up after its
		/// head, where there is none yet.
		/// </summary>
		/// <returns>Why there is no room for it, or null.</returns>
		public string PutFlight(int level, int column, int row, int side)
		{
			int footC = column, footR = row, overC = column, overR = row, headC = column, headR = row;
			Move(side, ref footC, ref footR, -1);
			Move(side, ref overC, ref overR);
			Move(side, ref headC, ref headR, 2);
			if (!Inside(footC, footR) || !Inside(headC, headR))
			{
				return "A stair is two cells long, and needs a cell before it and one after it, a level up.";
			}
			if (level + 1 >= RoomPreset.MostLevels)
			{
				return $"A room has {RoomPreset.MostLevels} levels at most.";
			}
			if (level + 1 >= levels.Count)
			{
				AddLevel();
			}
			Paint(level, column, row, Floor);
			Paint(level, overC, overR, Floor);
			Set(level, column, row, Flights[side]);
			Set(level, overC, overR, Flights[side]);
			Set(level + 1, column, row, Air);
			Set(level + 1, overC, overR, Air);
			if (!IsFloor(this[level, footC, footR]))
			{
				Paint(level, footC, footR, Floor);
			}
			if (!IsFloor(this[level + 1, headC, headR]))
			{
				Paint(level + 1, headC, headR, Floor);
			}
			return null;
		}

		/// <summary>The other cell of a flight goes with the one that is drawn over.</summary>
		private void EraseFlight(int level, int column, int row, char flight)
		{
			int side = Flights.IndexOf(flight), before = 0, c = column, r = row;
			Move(side, ref c, ref r, -1);
			for (; this[level, c, r] == flight; before++)
			{
				Move(side, ref c, ref r, -1);
			}
			c = column;
			r = row;
			Move(side, ref c, ref r, (before & 1) == 0 ? 1 : -1);
			if (this[level, c, r] == flight)
			{
				Set(level, c, r, Floor);
			}
		}

		/// <summary>Draws a slanting wall across a cell, off the corner that borders on nothing; the other way when there is none and one is there.</summary>
		public bool PutCut(int level, int column, int row)
		{
			bool n = Beside(level, column, row, 0) == Nothing, e = Beside(level, column, row, 1) == Nothing, s = Beside(level, column, row, 2) == Nothing, w = Beside(level, column, row, 3) == Nothing;
			char what = n && e || s && w ? '\\' : n && w || s && e ? '/' : this[level, column, row] == '/' ? '\\' : '/';
			return Paint(level, column, row, what);
		}

		/// <summary>
		/// A round corner with its outermost cell where one points: the square goes into the room from there. Where the room has no
		/// corner it goes to the south-east.
		/// </summary>
		/// <returns>Why there is no room for it, or null.</returns>
		public string PutRound(int level, int column, int row, int radius)
		{
			bool east = Beside(level, column, row, 1) == Nothing && Beside(level, column, row, 3) != Nothing, south = Beside(level, column, row, 2) == Nothing && Beside(level, column, row, 0) != Nothing;
			int left = east ? column - radius + 1 : column, top = south ? row - radius + 1 : row;
			if (!Inside(left, top) || !Inside(left + radius - 1, top + radius - 1))
			{
				return $"A round corner takes {radius} by {radius} cells, and the map ends before that.";
			}
			for (int i = 0; i < radius * radius; i++)
			{
				Paint(level, left + i % radius, top + i / radius, Floor);
			}
			for (int i = 0; i < radius * radius; i++)
			{
				int c = left + i % radius, r = top + i / radius;
				Set(level, c, r, radius == 3 && c == column && r == row ? RoundFar : Round);
			}
			return null;
		}

		private void Unround(int level, int column, int row)
		{
			foreach ((int c, int r, int radius, CellCut corner) in Arcs(level))
			{
				bool east = corner == CellCut.NorthEast || corner == CellCut.SouthEast, north = corner == CellCut.NorthEast || corner == CellCut.NorthWest;
				int left = east ? c : c - radius + 1, top = north ? r - radius + 1 : r;
				if (column < left || row < top || column >= left + radius || row >= top + radius)
				{
					continue;
				}
				for (int i = 0; i < radius * radius; i++)
				{
					if (IsRound(this[level, left + i % radius, top + i / radius]))
					{
						Set(level, left + i % radius, top + i / radius, Floor);
					}
				}
				return;
			}
		}

		/// <summary>Puts a thing where none of its sort is, or takes the one there away. Says whether it stands there now.</summary>
		public bool Toggle(RoomDraftThing thing)
		{
			int at = Things.FindIndex(other => other.Column == thing.Column && other.Row == thing.Row && LevelOf(other) == LevelOf(thing) && (thing.IsPier ? other.IsPier : other.Kind == thing.Kind)
				&& (thing.Kind != RoomDraftThing.Sort.LowWall || other.Side == thing.Side));
			if (at < 0)
			{
				Things.Add(thing);
				return true;
			}
			RoomDraftThing had = Things[at];
			Things.RemoveAt(at);
			// Another one than the one there takes its place.
			if (had.Kind != thing.Kind || had.Mark != thing.Mark || had.Piece != thing.Piece || had.Side != thing.Side || thing.Kind == RoomDraftThing.Sort.Landmark && had.Scale != thing.Scale)
			{
				Things.Add(thing);
				return true;
			}
			return false;
		}

		/// <summary>The level a thing stands on: the one it names, else the lowest that has a floor there.</summary>
		public int LevelOf(RoomDraftThing thing)
		{
			for (int y = 0; thing.Level < 0 && y < levels.Count; y++)
			{
				if (IsFloor(this[y, thing.Column, thing.Row])
					|| thing.IsPier && (IsFloor(this[y, thing.Column - 1, thing.Row]) || IsFloor(this[y, thing.Column, thing.Row - 1]) || IsFloor(this[y, thing.Column - 1, thing.Row - 1])))
				{
					return y;
				}
			}
			return Math.Max(0, thing.Level);
		}

		// ── Turning ───────────────────────────────────────────────────

		/// <summary>A quarter turn to the right.</summary>
		public void TurnRight()
		{
			int rows = Rows;
			Redraw(rows, Columns, (c, r) => (r, rows - 1 - c), what =>
			{
				int flight = Flights.IndexOf(what), step = Steps.IndexOf(what);
				return flight >= 0 ? Flights[(flight + 1) & 3] : step >= 0 ? Steps[(step + 1) & 3] : what == '/' ? '\\' : what == '\\' ? '/' : what;
			});
			for (int i = 0; i < Things.Count; i++)
			{
				RoomDraftThing thing = Things[i];
				(thing.Column, thing.Row) = (thing.IsPier ? rows - thing.Row : rows - 1 - thing.Row, thing.Column);
				thing.Side = (thing.Side + 1) & 3;
				Things[i] = thing;
			}
			var across = new List<RoomStretch>(StretchZ);
			StretchZ.Clear();
			StretchZ.AddRange(StretchX);
			StretchX.Clear();
			foreach (RoomStretch line in across)
			{
				StretchX.Add(new RoomStretch { Line = rows - 1 - line.Line, Least = line.Least, Most = line.Most });
			}
		}

		/// <summary>East for west.</summary>
		public void Mirror()
		{
			int columns = Columns;
			int Other(int side) => (side & 1) == 0 ? side : side ^ 2;
			Redraw(columns, Rows, (c, r) => (columns - 1 - c, r), what =>
			{
				int flight = Flights.IndexOf(what), step = Steps.IndexOf(what);
				return flight >= 0 ? Flights[Other(flight)] : step >= 0 ? Steps[Other(step)] : what == '/' ? '\\' : what == '\\' ? '/' : what;
			});
			for (int i = 0; i < Things.Count; i++)
			{
				RoomDraftThing thing = Things[i];
				thing.Column = thing.IsPier ? columns - thing.Column : columns - 1 - thing.Column;
				thing.Side = Other(thing.Side);
				Things[i] = thing;
			}
			for (int i = 0; i < StretchX.Count; i++)
			{
				RoomStretch line = StretchX[i];
				line.Line = columns - 1 - line.Line;
				StretchX[i] = line;
			}
		}

		// ── As text ───────────────────────────────────────────────────

		/// <summary>The room as a preset's text. What is drawn right is read back by <see cref="RoomPreset.TryParse"/>.</summary>
		public string Write()
		{
			var text = new StringBuilder();
			text.Append("room ").Append(OneLine(Name)).Append('\n');
			Append(text, "role", Roles);
			Append(text, "style", Styles);
			Append(text, "form", Forms);
			if (Weight != 1f)
			{
				text.Append("weight ").Append(Number(Weight)).Append('\n');
			}
			if (About.Trim().Length > 0)
			{
				text.Append("about ").Append(OneLine(About)).Append('\n');
			}
			for (int y = levels.Count - 1; y >= 0; y--)
			{
				bool air = y > 0;
				for (int i = 0; i < Columns * Rows && air; i++)
				{
					air = levels[y][i] == (levels[y - 1][i] == Nothing ? Nothing : Air);
				}
				text.Append("level ").Append(y).Append(air ? " air\n" : "\n");
				for (int r = 0; r < Rows && !air; r++)
				{
					text.Append(new string(levels[y], r * Columns, Columns).TrimEnd(Nothing)).Append('\n');
				}
			}
			foreach (RoomStretch line in StretchX)
			{
				text.Append($"stretch x {line.Line} {line.Least}-{line.Most}\n");
			}
			foreach (RoomStretch line in StretchZ)
			{
				text.Append($"stretch z {line.Line} {line.Least}-{line.Most}\n");
			}
			foreach (RoomDraftThing thing in Things)
			{
				string at = $"{thing.Column},{thing.Row}", level = thing.Level < 0 ? string.Empty : "," + thing.Level;
				switch (thing.Kind)
				{
					case RoomDraftThing.Sort.Pier: text.Append($"pier {at}{level}\n"); break;
					case RoomDraftThing.Sort.LowPier: text.Append($"pier {at}{level} low\n"); break;
					case RoomDraftThing.Sort.LowWall: text.Append($"low {at},{Steps[thing.Side]}{level}\n"); break;
					case RoomDraftThing.Sort.Landmark: text.Append($"land {thing.Piece} {at}{level} {Steps[thing.Side]} {Number(thing.Scale)}\n"); break;
					default: text.Append($"mark {thing.Mark.ToString().ToLowerInvariant()} {at}{level}\n"); break;
				}
			}
			return text.ToString();
		}

		private static void Append<T>(StringBuilder text, string word, List<T> values)
		{
			if (values.Count > 0)
			{
				text.Append(word).Append(' ').Append(string.Join(" ", values)).Append('\n');
			}
		}

		private static string OneLine(string text) => (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();

		private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

		private static float Number(string text, float otherwise) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : otherwise;

		private static readonly string[] Words = { "room", "role", "style", "form", "weight", "about", "level", "stretch", "pier", "low", "land", "mark" };
		private static readonly char[] Blanks = { ' ' };

		/// <summary>Reads a preset's text, taking whatever can be read and passing over the rest.</summary>
		public static RoomDraft Read(string text)
		{
			var draft = new RoomDraft { Name = string.Empty };
			var maps = new List<List<string>>();
			var airy = new List<bool>();
			List<string> drawing = null;
			foreach (string line in (text ?? string.Empty).Replace("\r", string.Empty).Split('\n'))
			{
				string word = Array.Find(Words, w => line.StartsWith(w, StringComparison.Ordinal) && (line.Length == w.Length || line[w.Length] == ' '));
				if (word == null)
				{
					drawing?.Add(line);
					continue;
				}
				string rest = line.Substring(word.Length).Trim();
				string[] parts = rest.Split(Blanks, StringSplitOptions.RemoveEmptyEntries);
				drawing = null;
				switch (word)
				{
					case "room": draft.Name = rest; break;
					case "about": draft.About = draft.About.Length > 0 ? draft.About + " " + rest : rest; break;
					case "weight": draft.Weight = Number(rest, 1f); break;
					case "role": Take(parts, draft.Roles); break;
					case "style": Take(parts, draft.Styles); break;
					case "form": Take(parts, draft.Forms); break;
					case "stretch": draft.ReadStretch(parts); break;
					case "level":
						if (parts.Length > 0 && int.TryParse(parts[0], out int level) && level >= 0 && level < RoomPreset.MostLevels)
						{
							while (maps.Count <= level)
							{
								maps.Add(new List<string>());
								airy.Add(true);
							}
							drawing = maps[level];
							airy[level] = parts.Length > 1;
						}
						break;
					default: draft.ReadThings(word, parts); break;
				}
			}
			draft.TakeMaps(maps, airy);
			return draft;
		}

		private void TakeMaps(List<List<string>> maps, List<bool> airy)
		{
			int columns = 1, rows = 1;
			foreach (List<string> map in maps)
			{
				while (map.Count > 0 && map[map.Count - 1].Trim().Length == 0)
				{
					map.RemoveAt(map.Count - 1);
				}
				rows = Math.Max(rows, map.Count);
				foreach (string row in map)
				{
					columns = Math.Max(columns, row.TrimEnd().Length);
				}
			}
			Columns = columns;
			Rows = rows;
			levels.Clear();
			for (int y = 0; y < Math.Max(1, maps.Count); y++)
			{
				if (y > 0 && airy[y])
				{
					AddLevel();
					continue;
				}
				levels.Add(Blank());
				for (int r = 0; y < maps.Count && r < maps[y].Count; r++)
				{
					for (int c = 0; c < Math.Min(columns, maps[y][r].Length); c++)
					{
						Set(y, c, r, maps[y][r][c]);
					}
				}
			}
			Things.RemoveAll(t => t.Column > Columns || t.Row > Rows || t.Level >= levels.Count);
		}

		private static void Take<T>(string[] parts, List<T> into) where T : struct, Enum
		{
			foreach (string part in parts)
			{
				if (Enum.TryParse(part, true, out T value) && Enum.IsDefined(typeof(T), value) && !into.Contains(value))
				{
					into.Add(value);
				}
			}
		}

		private void ReadStretch(string[] parts)
		{
			if (parts.Length < 3 || !int.TryParse(parts[1], out int line))
			{
				return;
			}
			string[] range = parts[2].Split('-');
			if (int.TryParse(range[0], out int least) && int.TryParse(range[range.Length - 1], out int most))
			{
				(parts[0] == "x" ? StretchX : StretchZ).Add(new RoomStretch { Line = line, Least = least, Most = most });
			}
		}

		private void ReadThings(string word, string[] parts)
		{
			if (word == "land")
			{
				if (parts.Length > 1 && Spot(parts[1], false, out RoomDraftThing land))
				{
					land.Kind = RoomDraftThing.Sort.Landmark;
					land.Piece = parts[0];
					land.Side = parts.Length > 2 ? Math.Max(0, Steps.IndexOf(parts[2][0])) : 2;
					land.Scale = parts.Length > 3 ? Number(parts[3], 1f) : 1f;
					Things.Add(land);
				}
				return;
			}
			bool low = word == "pier" && Array.IndexOf(parts, "low") >= 0;
			var mark = RoomMarkKind.Foe;
			if (word == "mark" && (parts.Length == 0 || !Enum.TryParse(parts[0], true, out mark)))
			{
				return;
			}
			foreach (string part in parts)
			{
				if (Spot(part, word == "low", out RoomDraftThing thing))
				{
					thing.Kind = word == "low" ? RoomDraftThing.Sort.LowWall : word == "mark" ? RoomDraftThing.Sort.Mark : low ? RoomDraftThing.Sort.LowPier : RoomDraftThing.Sort.Pier;
					thing.Mark = mark;
					Things.Add(thing);
				}
			}
		}

		/// <summary>"3,2", "3,2,1" with a level, and with a side "3,2,n" or "3,2,n,1".</summary>
		private static bool Spot(string text, bool sided, out RoomDraftThing thing)
		{
			thing = new RoomDraftThing { Level = -1, Scale = 1f };
			string[] parts = text.Split(',');
			int level = sided ? 3 : 2;
			if (parts.Length < level || !int.TryParse(parts[0], out thing.Column) || !int.TryParse(parts[1], out thing.Row))
			{
				return false;
			}
			if (sided)
			{
				thing.Side = parts[2].Length == 1 ? Steps.IndexOf(parts[2][0]) : -1;
				if (thing.Side < 0)
				{
					return false;
				}
			}
			if (parts.Length > level && !int.TryParse(parts[level], out thing.Level))
			{
				thing.Level = -1;
			}
			return true;
		}
	}
}
#endif
