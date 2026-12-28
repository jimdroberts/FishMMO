#if UNITY_EDITOR
using System;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What one draws with in the room designer.</summary>
	public enum RoomTool
	{
		Floor, Raised1, Raised2, Raised3, Air, Erase,
		Stair, Step, Cut, Round2, Round3,
		Water, Rubble, Ledge, Hole, Door, Exit,
		Pier, LowPier, LowWall, Landmark, Mark,
	}

	/// <summary>
	/// A tool of the room designer in the hand of somebody: what pressing and pulling it over the map does to a
	/// <see cref="RoomDraft"/>. It knows nothing of the editor.
	/// </summary>
	public sealed class RoomBrush
	{
		public RoomTool Tool = RoomTool.Floor;
		/// <summary>Which way a stair or step climbs, and what a landmark looks to.</summary>
		public int Side;
		public string Piece = "Altar";
		public float Scale = 1.5f;
		public RoomMarkKind Mark = RoomMarkKind.Boss;
		/// <summary>Whether this press took away what stood in a cell: pulling on does not take the floors after it.</summary>
		private bool took;

		/// <summary>Whether the tool goes on drawing while it is pulled over the map; the others put one thing where they are pressed.</summary>
		public static bool Paints(RoomTool tool) => tool <= RoomTool.Erase || tool >= RoomTool.Water && tool <= RoomTool.Exit || tool == RoomTool.Step || tool == RoomTool.Cut;

		/// <summary>Whether it matters which way the tool points.</summary>
		public static bool Turns(RoomTool tool) => tool == RoomTool.Stair || tool == RoomTool.Step || tool == RoomTool.Landmark;

		private char Sign
		{
			get
			{
				switch (Tool)
				{
					case RoomTool.Raised1: return '1';
					case RoomTool.Raised2: return '2';
					case RoomTool.Raised3: return '3';
					case RoomTool.Air: return RoomDraft.Air;
					case RoomTool.Erase: return RoomDraft.Nothing;
					case RoomTool.Step: return RoomDraft.Steps[Side];
					case RoomTool.Water: return RoomDraft.Water;
					case RoomTool.Rubble: return RoomDraft.Rubble;
					case RoomTool.Ledge: return RoomDraft.Open;
					case RoomTool.Hole: return RoomDraft.Hole;
					case RoomTool.Door: return RoomDraft.Door;
					case RoomTool.Exit: return RoomDraft.Exit;
					default: return RoomDraft.Floor;
				}
			}
		}

		/// <summary>Uses the tool on a cell of the map, or beside it: then the map grows.</summary>
		/// <param name="x">Where in the cell it was pressed, 0 at the west to 1 at the east.</param>
		/// <param name="y">The same from the north, 0, to the south.</param>
		/// <param name="first">Whether it was pressed there, and not pulled there.</param>
		/// <param name="right">How many columns the map grew by at the west, and in <paramref name="down"/> rows at the north: everything on it moved by so many.</param>
		/// <returns>Why it could not be done, or null.</returns>
		public string Use(RoomDraft room, int level, int column, int row, float x, float y, bool first, out int right, out int down)
		{
			right = down = 0;
			took &= !first;
			if (!first && (took || !Paints(Tool)))
			{
				return null;
			}
			if (!room.Inside(column, row) && (Tool == RoomTool.Erase || Tool > RoomTool.Exit))
			{
				return Tool == RoomTool.Erase ? null : "There is no floor there. Draw one first.";
			}
			if (Math.Max(room.Columns, column + 1) - Math.Min(0, column) > RoomPreset.MostCells || Math.Max(room.Rows, row + 1) - Math.Min(0, row) > RoomPreset.MostCells)
			{
				return $"A room is {RoomPreset.MostCells} by {RoomPreset.MostCells} cells at the most.";
			}
			room.MakeRoom(column, row, out right, out down);
			column += right;
			row += down;
			switch (Tool)
			{
				case RoomTool.Stair:
				{
					// The flight goes over the edge of the map when it has to.
					int foot = column, footRow = row, head = column, headRow = row;
					RoomDraft.Move(Side, ref foot, ref footRow, -1);
					RoomDraft.Move(Side, ref head, ref headRow, 2);
					if (Math.Max(room.Columns, Math.Max(foot, head) + 1) - Math.Min(0, Math.Min(foot, head)) > RoomPreset.MostCells || Math.Max(room.Rows, Math.Max(footRow, headRow) + 1) - Math.Min(0, Math.Min(footRow, headRow)) > RoomPreset.MostCells)
					{
						return $"There is no room for a stair there: a room is {RoomPreset.MostCells} by {RoomPreset.MostCells} cells at the most.";
					}
					room.MakeRoom(Math.Min(foot, head), Math.Min(footRow, headRow), out int moreRight, out int moreDown);
					room.MakeRoom(Math.Max(foot, head) + moreRight, Math.Max(footRow, headRow) + moreDown, out _, out _);
					right += moreRight;
					down += moreDown;
					return room.PutFlight(level, column + moreRight, row + moreDown, Side);
				}
				case RoomTool.Cut:
					if (first || !RoomDraft.IsCut(room[level, column, row]))
					{
						room.PutCut(level, column, row);
					}
					return null;
				case RoomTool.Round2: return room.PutRound(level, column, row, 2);
				case RoomTool.Round3: return room.PutRound(level, column, row, 3);
				case RoomTool.Pier: return Put(room, RoomDraftThing.Sort.Pier, level, column + (x > 0.5f ? 1 : 0), row + (y > 0.5f ? 1 : 0), 0);
				case RoomTool.LowPier: return Put(room, RoomDraftThing.Sort.LowPier, level, column + (x > 0.5f ? 1 : 0), row + (y > 0.5f ? 1 : 0), 0);
				case RoomTool.LowWall: return Put(room, RoomDraftThing.Sort.LowWall, level, column, row, NearestSide(x, y));
				case RoomTool.Landmark: return Put(room, RoomDraftThing.Sort.Landmark, level, column, row, Side);
				case RoomTool.Mark: return Put(room, RoomDraftThing.Sort.Mark, level, column, row, 0);
				case RoomTool.Erase:
					// What stands in a cell goes first, the cell itself with the next press.
					took = first && TakeThing(room, level, column, row, x, y);
					if (took)
					{
						return null;
					}
					break;
			}
			room.Paint(level, column, row, Sign);
			return null;
		}

		/// <summary>The side of a cell that is nearest to a point in it.</summary>
		public static int NearestSide(float x, float y)
		{
			float across = x - 0.5f, along = y - 0.5f;
			return Math.Abs(across) > Math.Abs(along) ? across > 0f ? 1 : 3 : along > 0f ? 2 : 0;
		}

		private string Put(RoomDraft room, RoomDraftThing.Sort kind, int level, int column, int row, int side)
		{
			var thing = new RoomDraftThing { Kind = kind, Column = column, Row = row, Level = level, Side = side, Piece = kind == RoomDraftThing.Sort.Landmark ? Piece : null, Scale = Scale, Mark = Mark };
			bool floor = false;
			for (int i = 0; i < 4; i++)
			{
				floor |= RoomDraft.IsFloor(room[level, column - (thing.IsPier ? i & 1 : 0), row - (thing.IsPier ? i >> 1 : 0)]);
			}
			if (!floor)
			{
				return "There is no floor there. Draw one first.";
			}
			room.Toggle(thing);
			return null;
		}

		/// <summary>Takes away what stands nearest to a point of a cell, a wall or a pier only from close by.</summary>
		private static bool TakeThing(RoomDraft room, int level, int column, int row, float x, float y)
		{
			int cornerColumn = column + (x > 0.5f ? 1 : 0), cornerRow = row + (y > 0.5f ? 1 : 0), side = NearestSide(x, y);
			bool corner = Math.Abs(x - 0.5f) > 0.2f && Math.Abs(y - 0.5f) > 0.2f, edge = Math.Max(Math.Abs(x - 0.5f), Math.Abs(y - 0.5f)) > 0.25f;
			int at = room.Things.FindLastIndex(thing => room.LevelOf(thing) == level && (thing.IsPier ? corner && thing.Column == cornerColumn && thing.Row == cornerRow
				: thing.Column == column && thing.Row == row && (thing.Kind != RoomDraftThing.Sort.LowWall || edge && thing.Side == side)));
			if (at < 0)
			{
				return false;
			}
			room.Things.RemoveAt(at);
			return true;
		}
	}
}
#endif
