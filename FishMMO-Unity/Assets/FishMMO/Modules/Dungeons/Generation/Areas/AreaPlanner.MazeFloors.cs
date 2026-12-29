using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// The floors of a labyrinth, one under another. In its middle is a pit through all of them; here and there a great room goes
	// up through the floor over it, which goes round it as a gallery; and between two floors there are several stairs, as far
	// from those of the next two as there is room for.
	internal sealed partial class AreaPlanner
	{
		/// <summary>From one floor of a labyrinth to the next, storeys: two that are free in its rooms, and one of rock.</summary>
		private const int MazeStorey = 3;
		/// <summary>How many steps a stair between two of them has, half a storey each.</summary>
		private const int MazeSteps = MazeStorey * 2;

		private sealed class MazeFloor
		{
			/// <summary>By column: whether a passage may be there, whether one walks there, whether there is air through to the floor below, and whether it is two storeys high.</summary>
			public bool[] Can, Open, Hole, High;
			/// <summary>What something was made of already.</summary>
			public bool[] Taken;
			/// <summary>The middles of its rooms and how many cells wide each is; the widest are for what is too large for a passage.</summary>
			public readonly List<(int column, int wide)> Rooms = new List<(int, int)>();
		}

		/// <summary>From the lowest to the highest, which lies open under the hall.</summary>
		private MazeFloor[] mazeFloors;
		/// <summary>The stairs: the floor each comes down to, the column of its head on the floor over that, and which way it goes down.</summary>
		private readonly List<(int floor, int head, int side)> mazeStairs = new List<(int, int, int)>();

		private int MazeLevel(int floor) => mazeFoot - (mazeFloors.Length - 1 - floor) * MazeStorey;

		private int Along(int column, int side, int far)
		{
			int x = column % sizeX + Sides.X[side] * far, z = column / sizeX + Sides.Z[side] * far;
			return Within(x, z) ? Column(x, z) : -1;
		}

		private void MazeFloors(bool[] whole, int under, int nodes, DungeonRandom numbers)
		{
			int plane = whole.Length;
			mazeFloors = new MazeFloor[under + 1];
			for (int f = 0; f <= under; f++)
			{
				mazeFloors[f] = new MazeFloor { Can = (bool[])whole.Clone(), Open = new bool[plane], Hole = new bool[plane], High = new bool[plane], Taken = new bool[plane] };
			}
			Heart(whole);
			for (int f = under - 1; f >= 0; f--)
			{
				MazeStairs(f, Math.Min(5, 2 + nodes / 90), numbers);
			}
			int broadest = Math.Max(7, Math.Min(11, Math.Min(sizeX, sizeZ) / 4 | 1));
			for (int f = under - 1; f >= 0; f--)
			{
				for (int i = 0, tries = 0; i < 1 + nodes / 130 && tries < 60; tries++)
				{
					int x = numbers.Range(0, sizeX / 2) * 2 + 1, z = numbers.Range(0, sizeZ / 2) * 2 + 1;
					i += Great(f, x, z, numbers.Range(3, broadest / 2) * 2 + 1, numbers.Range(3, broadest / 2) * 2 + 1) ? 1 : 0;
				}
			}
			for (int f = 0; f <= under; f++)
			{
				for (int i = nodes / 26 + 1; i > 0; i--)
				{
					Chamber(mazeFloors[f], numbers.Range(0, sizeX / 2) * 2 + 1, numbers.Range(0, sizeZ / 2) * 2 + 1, numbers.Range(1, 3) * 2 + 1, numbers.Range(1, 3) * 2 + 1, numbers.Chance(0.3f));
				}
				Passages(mazeFloors[f], numbers);
			}
		}

		/// <summary>The pit in its middle: a wide floor at the bottom of it, and on every floor over that a walk round it.</summary>
		private void Heart(bool[] whole)
		{
			int across = Math.Min(sizeX, sizeZ), half = Math.Max(2, Math.Min(6, across / 7)), best = -1, least = int.MaxValue;
			// It begins and ends on the lines the passages lie on.
			for (int i = 0; i < whole.Length; i++)
			{
				int x = i % sizeX, z = i / sizeX, far = Math.Abs(2 * x - sizeX + 1) + Math.Abs(2 * z - sizeZ + 1);
				if (((x + half) & (z + half) & 1) == 0 || far >= least)
				{
					continue;
				}
				bool good = true;
				for (int k = 0; k < (2 * half + 1) * (2 * half + 1) && good; k++)
				{
					int nx = x - half + k % (2 * half + 1), nz = z - half + k / (2 * half + 1);
					good = Within(nx, nz) && whole[Column(nx, nz)];
				}
				if (good)
				{
					least = far;
					best = i;
				}
			}
			if (best < 0)
			{
				return;
			}
			for (int dz = -half; dz <= half; dz++)
			{
				for (int dx = -half; dx <= half; dx++)
				{
					int i = Column(best % sizeX + dx, best / sizeX + dz);
					bool pit = dx * dx + dz * dz <= (half - 1) * (half - 1) + 1;
					for (int f = 0; f < mazeFloors.Length; f++)
					{
						MazeFloor floor = mazeFloors[f];
						floor.Taken[i] = floor.High[i] = true;
						floor.Hole[i] = pit && f > 0;
						floor.Can[i] = floor.Open[i] = !floor.Hole[i];
					}
					// Nothing goes over the midst of it: there stands what the place is known for.
					kept[i] |= mazeFloors.Length > 1 && dx * dx + dz * dz <= 5;
				}
			}
			mazeFloors[0].Rooms.Add((best, half * 2 + 1));
		}

		/// <summary>Several stairs down to a floor from the one over it, each far from the others and from where one came down to that one.</summary>
		private void MazeStairs(int f, int wanted, DungeonRandom numbers)
		{
			MazeFloor low = mazeFloors[f], high = mazeFloors[f + 1];
			bool Runs(int head, int side)
			{
				for (int k = 0; k <= MazeSteps + 2; k++)
				{
					int at = Along(head, side, k);
					if (at < 0 || !low.Can[at] || !high.Can[at] || low.Taken[at] || high.Taken[at])
					{
						return false;
					}
					for (int turn = 1; turn <= 3; turn += 2)
					{
						int by = Along(at, side + turn & 3, 1);
						if (by >= 0 && (low.Taken[by] || high.Taken[by]))
						{
							return false;
						}
					}
				}
				return true;
			}
			for (int i = 0; i < wanted; i++)
			{
				int best = -1, bestSide = 0, most = -1;
				for (int tries = 0; tries < 260; tries++)
				{
					int head = Column(Math.Min(sizeX - 1, numbers.Range(0, sizeX / 2) * 2 + 1), Math.Min(sizeZ - 1, numbers.Range(0, sizeZ / 2) * 2 + 1)), side = numbers.Range(0, 3);
					if (!Runs(head, side))
					{
						continue;
					}
					int near = 1000;
					foreach ((int floor, int other, int otherSide) in mazeStairs)
					{
						// Those beside it by their heads; those one came down by to the floor it begins on by their feet.
						int foot = floor == f ? other : floor == f + 1 ? Along(other, otherSide, MazeSteps + 2) : -1;
						near = foot < 0 ? near : Math.Min(near, Math.Abs(foot % sizeX - head % sizeX) + Math.Abs(foot / sizeX - head / sizeX));
					}
					if (near > most)
					{
						(most, best, bestSide) = (near, head, side);
					}
				}
				if (best < 0)
				{
					return;
				}
				mazeStairs.Add((f, best, bestSide));
				for (int k = 0; k <= MazeSteps + 2; k++)
				{
					int at = Along(best, bestSide, k);
					bool step = k > 0 && k <= MazeSteps, cut = k > 0 && k <= 4;
					low.Taken[at] = high.Taken[at] = true;
					low.Can[at] = k > MazeSteps;
					low.Open[at] = k > MazeSteps;
					high.Can[at] = !cut;
					high.Open[at] = k == 0;
					high.Hole[at] = k == 1 || k == 2;
					for (int turn = 1; turn <= 3; turn += 2)
					{
						// Rock on both sides of it.
						int by = Along(at, bestSide + turn & 3, 1);
						if (by >= 0)
						{
							low.Can[by] &= !step;
							low.Taken[by] |= step;
							high.Can[by] &= !cut;
							high.Taken[by] |= cut;
						}
					}
				}
			}
		}

		/// <summary>A room up through the floor over it, where one walks round it and looks down.</summary>
		private bool Great(int f, int fromX, int fromZ, int wideX, int wideZ)
		{
			MazeFloor low = mazeFloors[f], high = mazeFloors[f + 1];
			for (int k = 0; k < wideX * wideZ; k++)
			{
				int x = fromX + k % wideX, z = fromZ + k / wideX, i = Within(x, z) ? Column(x, z) : -1;
				if (i < 0 || !low.Can[i] || !high.Can[i] || low.Taken[i] || high.Taken[i])
				{
					return false;
				}
			}
			for (int k = 0; k < wideX * wideZ; k++)
			{
				int dx = k % wideX, dz = k / wideX, i = Column(fromX + dx, fromZ + dz);
				bool rim = dx == 0 || dz == 0 || dx == wideX - 1 || dz == wideZ - 1;
				low.Taken[i] = low.Open[i] = low.High[i] = high.Taken[i] = high.High[i] = true;
				high.Open[i] = high.Can[i] = rim;
				high.Hole[i] = !rim;
			}
			low.Rooms.Add((Column(fromX + wideX / 2, fromZ + wideZ / 2), Math.Min(wideX, wideZ)));
			return true;
		}

		/// <summary>A room on one floor, with what of it there is room for.</summary>
		private void Chamber(MazeFloor floor, int fromX, int fromZ, int wideX, int wideZ, bool round)
		{
			int laid = 0;
			for (int k = 0; k < wideX * wideZ; k++)
			{
				int dx = k % wideX, dz = k / wideX, x = fromX + dx, z = fromZ + dz;
				bool corner = round && (dx == 0 || dx == wideX - 1) && (dz == 0 || dz == wideZ - 1);
				if (corner || !Within(x, z) || !floor.Can[Column(x, z)] || floor.Taken[Column(x, z)])
				{
					continue;
				}
				floor.Open[Column(x, z)] = floor.High[Column(x, z)] = true;
				laid++;
			}
			int middle = Within(fromX + wideX / 2, fromZ + wideZ / 2) ? Column(fromX + wideX / 2, fromZ + wideZ / 2) : -1;
			if (laid * 10 >= wideX * wideZ * 8 && middle >= 0 && floor.Open[middle])
			{
				floor.Rooms.Add((middle, Math.Min(wideX, wideZ)));
			}
		}

		/// <summary>The passages of one floor: to every place on it that can be reached, and a few through the walls between them, so that there is never one way only.</summary>
		private void Passages(MazeFloor floor, DungeonRandom numbers)
		{
			var nodes = new List<int>();
			for (int z = 1; z < sizeZ - 1; z += 2)
			{
				for (int x = 1; x < sizeX - 1; x += 2)
				{
					if (floor.Can[Column(x, z)])
					{
						nodes.Add(Column(x, z));
					}
				}
			}
			bool Joins(int at, int side, out int next)
			{
				next = Along(at, side, 2);
				return next >= 0 && floor.Can[next] && floor.Can[Along(at, side, 1)];
			}
			var seen = new HashSet<int>();
			var way = new List<int>();
			foreach (int first in nodes)
			{
				if (!seen.Add(first))
				{
					continue;
				}
				way.Add(first);
				int last = numbers.Range(0, 3);
				while (way.Count > 0)
				{
					int at = way[way.Count - 1], from = numbers.Range(0, 3);
					floor.Open[at] = true;
					bool on = false;
					for (int k = -1; k < 4 && !on; k++)
					{
						// Straight on as often as not: passages one can run in.
						int side = k < 0 ? last : from + k & 3;
						if (k < 0 && numbers.Chance(0.5f) || !Joins(at, side, out int next) || !seen.Add(next))
						{
							continue;
						}
						floor.Open[Along(at, side, 1)] = true;
						way.Add(next);
						last = side;
						on = true;
					}
					if (!on)
					{
						way.RemoveAt(way.Count - 1);
					}
				}
			}
			for (int i = nodes.Count / 6; i > 0; i--)
			{
				int at = numbers.Pick(nodes), side = numbers.Range(0, 3);
				if (Joins(at, side, out int _))
				{
					floor.Open[Along(at, side, 1)] = true;
				}
			}
		}

		// ── Into the layout ───────────────────────────────────────────

		/// <summary>
		/// Lays the floors under the highest: what one gets to from there, their stairs, and doors out of them. False when no
		/// stair leads down to them.
		/// </summary>
		private bool LayFloors(RoomLayout layout, int fromX, int fromZ)
		{
			if (mazeFloors == null || mazeFloors.Length < 2)
			{
				return true;
			}
			int top = mazeFloors.Length - 1;
			bool bare = !design.Has(AreaWays.Rails);
			ref RoomCell At(int column, int y) => ref layout.At(column % sizeX - fromX, y, column / sizeX - fromZ);
			// A stair from a place on the highest floor that nobody got to is none.
			mazeStairs.RemoveAll(stair => stair.floor == top - 1 && !Flat(stair.head % sizeX, stair.head / sizeX, mazeFoot * 4));
			var reached = new bool[top][];
			var far = new int[top][];
			for (int f = 0; f < top; f++)
			{
				reached[f] = new bool[sizeX * sizeZ];
				far[f] = new int[sizeX * sizeZ];
			}
			var open = new Queue<(int floor, int column)>();
			void Come(int f, int column, int steps)
			{
				if (f < top && mazeFloors[f].Open[column] && !reached[f][column])
				{
					reached[f][column] = true;
					far[f][column] = steps;
					open.Enqueue((f, column));
				}
			}
			foreach ((int floor, int head, int side) in mazeStairs)
			{
				if (floor == top - 1)
				{
					Come(floor, Along(head, side, MazeSteps + 1), 0);
				}
			}
			while (open.Count > 0)
			{
				(int f, int column) = open.Dequeue();
				int steps = far[f][column] + 1;
				for (int side = 0; side < 4; side++)
				{
					int next = Along(column, side, 1);
					if (next >= 0)
					{
						Come(f, next, steps);
					}
				}
				foreach ((int floor, int head, int side) in mazeStairs)
				{
					int foot = Along(head, side, MazeSteps + 1);
					if (floor == f - 1 && head == column)
					{
						Come(floor, foot, steps + MazeSteps);
					}
					else if (floor == f && foot == column)
					{
						Come(f + 1, head, steps + MazeSteps);
					}
				}
			}
			int lowest = -1;
			for (int f = top - 1; f >= 0; f--)
			{
				lowest = Array.IndexOf(reached[f], true) >= 0 ? f : lowest;
			}
			if (lowest != 0)
			{
				return false;
			}
			for (int f = 0; f <= top; f++)
			{
				int y = MazeLevel(f);
				MazeFloor floor = mazeFloors[f];
				for (int i = 0; i < floor.Open.Length; i++)
				{
					if (f < top && reached[f][i])
					{
						ref RoomCell cell = ref At(i, y);
						cell.Use = CellUse.Floor;
						cell.Open = bare;
						if (floor.High[i])
						{
							At(i, y + 1).Use = CellUse.Air;
						}
					}
					else if (floor.Hole[i])
					{
						At(i, y - 1).Use = CellUse.Air;
						if (f < top)
						{
							At(i, y).Use = At(i, y + 1).Use = CellUse.Air;
						}
					}
				}
			}
			foreach ((int floor, int head, int side) in mazeStairs)
			{
				if (!reached[floor][Along(head, side, MazeSteps + 1)])
				{
					continue;
				}
				for (int k = 1; k <= MazeSteps; k++)
				{
					int at = Along(head, side, k), high = (MazeLevel(floor) + MazeStorey) * 4 - k * 2;
					ref RoomCell step = ref At(at, high >> 2);
					step = new RoomCell { Use = CellUse.Step, Rise = (byte)(high & 3), Climb = 2, StepSide = (byte)Sides.Back(side), Open = bare };
					At(at, (high >> 2) + 1).Use = CellUse.Air;
				}
			}
			for (int f = 0; f < top; f++)
			{
				int y = MazeLevel(f);
				foreach ((int column, int wide) in mazeFloors[f].Rooms)
				{
					if (reached[f][column] && !kept[column])
					{
						layout.Marks.Add(new RoomMark { Kind = RoomMarkKind.Foe, Cell = new Cell(column % sizeX - fromX, y, column / sizeX - fromZ) });
					}
				}
				MazeDoors(layout, fromX, fromZ, f, reached[f], far[f]);
			}
			return true;
		}

		/// <summary>Doors out of a floor under the highest, as far as there are from where one comes down to it.</summary>
		private void MazeDoors(RoomLayout layout, int fromX, int fromZ, int f, bool[] reached, int[] far)
		{
			int y = MazeLevel(f);
			bool Nearest(int storey) => storey < mazeFoot && Math.Abs(storey - y) * 2 <= MazeStorey || storey < y && f == 0;
			var chosen = new List<int>();
			for (int i = Nearest(wish.In) || Nearest(wish.Out) ? 3 : 2; i > 0; i--)
			{
				int best = -1, most = -1;
				for (int column = 0; column < reached.Length; column++)
				{
					if (!reached[column] || mazeFloors[f].Taken[column])
					{
						continue;
					}
					int x = column % sizeX - fromX, z = column / sizeX - fromZ, score = far[column] + 400;
					foreach (int other in chosen)
					{
						score = Math.Min(score, (Math.Abs(other % sizeX - column % sizeX) + Math.Abs(other / sizeX - column / sizeX)) * 4);
					}
					if (score <= most || chosen.Count > 0 && score < 24)
					{
						continue;
					}
					for (int side = 0; side < 4; side++)
					{
						bool good = true;
						int nx = x + Sides.X[side], nz = z + Sides.Z[side];
						for (; good && nx >= 0 && nz >= 0 && nx < layout.SizeX && nz < layout.SizeZ; nx += Sides.X[side], nz += Sides.Z[side])
						{
							for (int over = Math.Max(0, y - 1); over <= y + 1 && good; over++)
							{
								good = layout.At(nx, over, nz).Use == CellUse.Empty;
							}
						}
						if (good)
						{
							most = score;
							best = column;
							break;
						}
					}
				}
				if (best < 0)
				{
					return;
				}
				chosen.Add(best);
				layout.At(best % sizeX - fromX, y, best / sizeX - fromZ).Door = true;
			}
		}
	}
}
