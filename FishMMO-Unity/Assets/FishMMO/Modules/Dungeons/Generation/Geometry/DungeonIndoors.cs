using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Which space of a dungeon is indoors: its cells with a roof as boxes the sky's light does not reach. Cells under the open
	/// sky are in none of them, and the boxes end short of a broken wall, so the day falls in there. Authored and random
	/// dungeons take them from here alike.
	/// </summary>
	public static class DungeonIndoors
	{
		/// <summary>
		/// How much larger than the cells a box is on each side, as a share of its size and in metres of the grid at most: the shaders fade in
		/// over a fifth of its half, and its walls should be dark as well as its middle, but not the rock outside them.
		/// </summary>
		private const float Over = 0.14f, MostOver = 2f;
		/// <summary>How far short of a broken wall the box ends, metres of the grid.</summary>
		private const float ViewShort = 2f;
		/// <summary>How much of a room's box may be solid rock before the room is made of several boxes.</summary>
		private const float RockShare = 0.25f;
		/// <summary>The most cells along a side of a box made of several: the client finds the nearest by their middles.</summary>
		private const int MostJoined = 9;

		/// <summary>The boxes in the plan's own metres: one for a room where its outline allows, one for each straight stretch of corridor.</summary>
		public static List<Bounds> Boxes(DungeonPlan plan)
		{
			var cells = new List<Cell>[plan.Spaces.Count];
			foreach (Cell c in plan.AllCells())
			{
				if (IsIndoors(plan, c))
				{
					(cells[plan[c].Space] ??= new List<Cell>()).Add(c);
				}
			}
			var boxes = new List<BoundsInt>();
			for (int space = 0; space < cells.Length; space++)
			{
				if (cells[space] == null)
				{
					continue;
				}
				BoundsInt whole = Round(cells[space]);
				if (plan.Spaces[space].IsRoom && Fits(plan, whole))
				{
					boxes.Add(whole);
					continue;
				}
				boxes.AddRange(Boxes(cells[space]));
			}
			Join(plan, boxes);
			return boxes.ConvertAll(box => Reach(plan, box));
		}

		/// <summary>Whether a cell is part of the dungeon and has a roof over it.</summary>
		public static bool IsIndoors(DungeonPlan plan, Cell c) => plan[c].Use != CellUse.Empty && plan.FormAt(c) != SpaceForm.Open;

		private static BoundsInt Round(List<Cell> cells)
		{
			Vector3Int low = new Vector3Int(cells[0].X, cells[0].Y, cells[0].Z), high = low;
			foreach (Cell c in cells)
			{
				low = Vector3Int.Min(low, new Vector3Int(c.X, c.Y, c.Z));
				high = Vector3Int.Max(high, new Vector3Int(c.X, c.Y, c.Z));
			}
			return new BoundsInt(low, high - low + Vector3Int.one);
		}

		/// <summary>Every place where the day falls in from the side: the broken walls, and the way in.</summary>
		private static List<(Cell cell, int side)> Lit(DungeonPlan plan)
		{
			var lit = new List<(Cell, int)>();
			foreach (DungeonVista vista in plan.Vistas)
			{
				foreach (Cell c in vista.Cells)
				{
					lit.Add((c, vista.Side));
				}
			}
			DungeonGate? gate = DungeonGate.Of(plan);
			if (gate != null)
			{
				lit.Add((gate.Value.Cell, gate.Value.Side));
			}
			return lit;
		}

		/// <summary>Whether a box can be one: little solid rock in it, nothing under the sky, and not the air in front of a view.</summary>
		private static bool Fits(DungeonPlan plan, BoundsInt box)
		{
			int rock = 0;
			for (int y = box.yMin; y < box.yMax; y++)
			{
				for (int z = box.zMin; z < box.zMax; z++)
				{
					for (int x = box.xMin; x < box.xMax; x++)
					{
						var c = new Cell(x, y, z);
						if (plan[c].Use == CellUse.Empty)
						{
							rock++;
						}
						else if (!IsIndoors(plan, c))
						{
							return false;
						}
					}
				}
			}
			int all = box.size.x * box.size.y * box.size.z;
			if (rock > RockShare * (all - rock))
			{
				return false;
			}
			foreach ((Cell at, int side) in Lit(plan))
			{
				Cell air = at.Step(side);
				if (rock > 0 && box.Contains(new Vector3Int(air.X, air.Y, air.Z)))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>Takes neighbouring boxes together while one box does for both: the client looks at the nearest few only.</summary>
		private static void Join(DungeonPlan plan, List<BoundsInt> boxes)
		{
			for (int i = 0; i < boxes.Count; i++)
			{
				for (int j = i + 1; j < boxes.Count; j++)
				{
					Vector3Int low = Vector3Int.Min(boxes[i].min, boxes[j].min), high = Vector3Int.Max(boxes[i].max, boxes[j].max);
					var both = new BoundsInt(low, high - low);
					bool within = both == boxes[i] || both == boxes[j];
					if (within || both.size.x <= MostJoined && both.size.z <= MostJoined && Fits(plan, both))
					{
						boxes[i] = both;
						boxes.RemoveAt(j);
						// What was too far from it before may join it now.
						j = i;
					}
				}
			}
		}

		/// <summary>
		/// Cells as few boxes: columns as tall as each other are taken together, whichever way a box of them covers more. A nook
		/// one storey high beside a tall cave is a low box of its own.
		/// </summary>
		private static List<BoundsInt> Boxes(List<Cell> cells)
		{
			var left = new HashSet<Cell>(cells);
			// Each column's runs, by the cell they start from.
			var runs = new Dictionary<Cell, int>();
			var starts = new List<Cell>();
			foreach (Cell c in cells)
			{
				if (!left.Contains(c.Up(-1)))
				{
					int height = 1;
					while (left.Contains(c.Up(height)))
					{
						height++;
					}
					runs.Add(c, height);
					starts.Add(c);
				}
			}
			var boxes = new List<BoundsInt>();
			foreach (Cell from in starts)
			{
				if (!runs.TryGetValue(from, out int height))
				{
					continue;
				}
				bool Same(int x, int z) => runs.TryGetValue(new Cell(from.X + x, from.Y, from.Z + z), out int other) && other == height;
				(int x, int z) Grow(bool eastFirst)
				{
					int x = 1, z = 1;
					bool Row(int at)
					{
						for (int i = 0; i < x; i++)
						{
							if (!Same(i, at))
							{
								return false;
							}
						}
						return true;
					}
					bool Column(int at)
					{
						for (int i = 0; i < z; i++)
						{
							if (!Same(at, i))
							{
								return false;
							}
						}
						return true;
					}
					for (int turn = 0; turn < 2; turn++)
					{
						if (turn == 0 == eastFirst)
						{
							while (Column(x))
							{
								x++;
							}
						}
						else
						{
							while (Row(z))
							{
								z++;
							}
						}
					}
					return (x, z);
				}
				(int x, int z) east = Grow(true), north = Grow(false);
				(int sizeX, int sizeZ) = east.x * east.z >= north.x * north.z ? east : north;
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						runs.Remove(new Cell(from.X + x, from.Y, from.Z + z));
					}
				}
				boxes.Add(new BoundsInt(from.X, from.Y, from.Z, sizeX, height, sizeZ));
			}
			return boxes;
		}

		/// <summary>How far a box reaches: a little past its walls, short of a broken one, and never out over open ground.</summary>
		private static Bounds Reach(DungeonPlan plan, BoundsInt box)
		{
			var cell = new Vector3(DungeonPlan.CellSize, DungeonPlan.StoreyHeight, DungeonPlan.CellSize);
			Vector3 low = Vector3.Scale(box.min, cell), high = Vector3.Scale(box.max, cell);
			Vector3 over = Vector3.Min((high - low) * Over, Vector3.one * MostOver);
			Vector3 before = over, after = over;
			foreach ((Cell at, int side) in Lit(plan))
			{
				Cell outside = at.Step(side);
				if (box.Contains(new Vector3Int(at.X, at.Y, at.Z)) && !box.Contains(new Vector3Int(outside.X, outside.Y, outside.Z)))
				{
					int axis = Sides.X[side] != 0 ? 0 : 2;
					if (Sides.X[side] + Sides.Z[side] > 0)
					{
						after[axis] = -ViewShort;
					}
					else
					{
						before[axis] = -ViewShort;
					}
				}
			}
			// Never out over open ground: up to the wall on that side, and no farther.
			for (int y = box.yMin - 1; y <= box.yMax; y++)
			{
				for (int z = box.zMin - 1; z <= box.zMax; z++)
				{
					for (int x = box.xMin - 1; x <= box.xMax; x++)
					{
						var c = new Cell(x, y, z);
						if (plan[c].Use == CellUse.Empty || plan.FormAt(c) != SpaceForm.Open)
						{
							continue;
						}
						Vector3 from = Vector3.Scale(new Vector3(x, y, z), cell), to = from + cell;
						bool apart = false;
						for (int axis = 0; axis < 3; axis++)
						{
							apart |= from[axis] >= high[axis] + after[axis] || to[axis] <= low[axis] - before[axis];
						}
						for (int axis = 0; axis < 3 && !apart; axis++)
						{
							if (from[axis] >= high[axis])
							{
								after[axis] = 0f;
								apart = true;
							}
							else if (to[axis] <= low[axis])
							{
								before[axis] = 0f;
								apart = true;
							}
						}
					}
				}
			}
			var reach = new Bounds();
			reach.SetMinMax(low - before, high + after);
			return reach;
		}
	}
}
