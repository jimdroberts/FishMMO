using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The floors of a room preset and the ways between them on foot, by the same rules as <see cref="DungeonWalk"/>.</summary>
	internal sealed class RoomGround
	{
		private static readonly Cell Nowhere = new Cell(-1, 0, 0);

		public readonly RoomLayout Layout;
		/// <summary>Every floor cell one can stand on; landmarks take up theirs.</summary>
		public readonly List<Cell> Floors = new List<Cell>();
		/// <summary>For each floor, where one can go from it; a way that only leads down has none back in the other's list.</summary>
		public readonly List<int>[] Ways;
		/// <summary>Where each floor leads by each of its four sides, in one row; -1 where there is no way.</summary>
		private readonly int[] sides;
		private readonly int[] index;

		public RoomGround(RoomLayout layout)
		{
			Layout = layout;
			index = new int[layout.SizeX * layout.SizeZ * layout.Levels];
			for (int i = 0; i < index.Length; i++)
			{
				var c = new Cell(i % layout.SizeX, i / (layout.SizeX * layout.SizeZ), i / layout.SizeX % layout.SizeZ);
				index[i] = -1;
				if (DungeonPlan.IsFloor(layout.At(c).Use) && !layout.Landmarks.Exists(land => land.Cell == c))
				{
					index[i] = Floors.Count;
					Floors.Add(c);
				}
			}
			Ways = new List<int>[Floors.Count];
			sides = new int[Floors.Count * 4];
			for (int i = 0; i < Ways.Length; i++)
			{
				var ways = Ways[i] = new List<int>(5);
				for (int side = 0; side < 4; side++)
				{
					int to = sides[i * 4 + side] = Of(Go(Floors[i], side));
					if (to >= 0)
					{
						ways.Add(to);
					}
				}
			}
			foreach (RoomStair stair in layout.Stairs)
			{
				int foot = Of(stair.Foot), head = Of(stair.Head);
				if (foot >= 0 && head >= 0)
				{
					Ways[foot].Add(head);
					Ways[head].Add(foot);
				}
			}
		}

		/// <summary>A cell's number among <see cref="Floors"/>, or -1.</summary>
		public int Of(Cell c) => Layout.Inside(c) ? index[(c.Y * Layout.SizeZ + c.Z) * Layout.SizeX + c.X] : -1;

		/// <summary>The floor beside one that can be walked to and back from, without stairs; -1 when there is none.</summary>
		public int Beside(int floor, int side)
		{
			int to = floor < 0 ? -1 : sides[floor * 4 + side];
			return to >= 0 && sides[to * 4 + Sides.Back(side)] == floor ? to : -1;
		}

		/// <summary>As <see cref="DungeonPlan.Brink"/>.</summary>
		public int Brink(Cell c, int side)
		{
			if (!Layout.Inside(c))
			{
				return -1;
			}
			RoomCell s = Layout.At(c);
			if (s.Use == CellUse.Floor)
			{
				return c.Y * 4 + s.Rise;
			}
			return s.Use != CellUse.Step || ((side ^ s.StepSide) & 1) != 0 ? -1 : c.Y * 4 + s.Rise + (side == s.StepSide ? s.Climb : 0);
		}

		/// <summary>Whether two neighbouring cells are parts of one wide step.</summary>
		private static bool SameFlight(in RoomCell a, in RoomCell b) =>
			a.Use == CellUse.Step && b.Use == CellUse.Step && a.StepSide == b.StepSide && a.Rise == b.Rise && a.Climb == b.Climb;

		/// <summary>The cell one comes to by leaving a floor by one of its sides, stairs aside.</summary>
		private Cell Go(Cell c, int side)
		{
			Cell n = c.Step(side);
			int back = Sides.Back(side);
			foreach (RoomLow low in Layout.Lows)
			{
				if (low.Cell == c && low.Side == side || low.Cell == n && low.Side == back)
				{
					return Nowhere;
				}
			}
			CellUse use = Layout.Use(n);
			if (use == CellUse.Step && ((side ^ Layout.At(n).StepSide) & 1) != 0 && SameFlight(Layout.At(c), Layout.At(n)))
			{
				return n;
			}
			int here = Brink(c, side);
			if (here < 0)
			{
				return Nowhere;
			}
			// Along a level, or over the end of a short flight between two storeys.
			Cell over = here == c.Y * 4 + 4 ? n.Up() : here == c.Y * 4 && use == CellUse.Air ? n.Up(-1) : n;
			if (Brink(over, back) == here)
			{
				return over;
			}
			if (DungeonPlan.IsFloor(use))
			{
				int there = Brink(n, back);
				return there >= 0 && there < here ? n : Nowhere;
			}
			if (use == CellUse.Hole)
			{
				return Layout.Holes.Find(hole => hole.Top == n).Landing;
			}
			if (use == CellUse.Air && Layout.At(c).Open)
			{
				while (n.Y >= 0 && Layout.Use(n) == CellUse.Air)
				{
					n = n.Up(-1);
				}
				return DungeonPlan.IsFloor(Layout.Use(n)) ? n : Nowhere;
			}
			return Nowhere;
		}

		/// <summary>The floors that can be come to from one; or, <paramref name="against"/> the ways, those it can be come to from.</summary>
		public bool[] Reach(int from, bool against)
		{
			List<int>[] ways = Ways;
			if (against)
			{
				ways = new List<int>[Ways.Length];
				for (int i = 0; i < ways.Length; i++)
				{
					ways[i] = new List<int>(5);
				}
				for (int i = 0; i < ways.Length; i++)
				{
					foreach (int to in Ways[i])
					{
						ways[to].Add(i);
					}
				}
			}
			var seen = new bool[Floors.Count];
			var queue = new int[Floors.Count];
			int count = 1;
			queue[0] = from;
			seen[from] = true;
			for (int at = 0; at < count; at++)
			{
				foreach (int to in ways[queue[at]])
				{
					if (!seen[to])
					{
						seen[to] = true;
						queue[count++] = to;
					}
				}
			}
			return seen;
		}

		/// <summary>A floor that cannot be come to from a door, or not left again; -1 when there is none.</summary>
		public int Stray(out bool noWayBack)
		{
			noWayBack = false;
			int door = Floors.FindIndex(c => Layout.At(c).Door);
			if (door < 0)
			{
				return -1;
			}
			int stray = Array.IndexOf(Reach(door, false), false);
			if (stray < 0)
			{
				stray = Array.IndexOf(Reach(door, true), false);
				noWayBack = stray >= 0;
			}
			return stray;
		}
	}
}
