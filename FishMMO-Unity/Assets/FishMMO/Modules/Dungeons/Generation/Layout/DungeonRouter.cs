using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One place a corridor may start from or end at.</summary>
	internal struct RouteEnd
	{
		/// <summary>The cell of the room (or corridor) the door is in.</summary>
		public Cell Inside;
		/// <summary>The side of it the door is on; the corridor's end cell is past it.</summary>
		public int Side;
		/// <summary>What starting or ending here costs over a step (<see cref="DungeonCost"/>).</summary>
		public long Cost;
		public Cell Outside => Inside.Step(Side);
	}

	/// <summary>A corridor found but not built yet.</summary>
	internal sealed class Route
	{
		public RouteEnd Start, End;
		/// <summary>The flat cells, in walking order.</summary>
		public readonly List<Cell> Flats = new List<Cell>();
		/// <summary>For each flat cell but the first, how it is come to: 0 level, 1 up a flight, -1 down one.</summary>
		public readonly List<int> Climbs = new List<int>();
		/// <summary>The side each step leaves its flat cell by.</summary>
		public readonly List<int> Steps = new List<int>();
	}

	/// <summary>
	/// Finds corridors through the empty cells of a plan: A* over flat steps and flights of stairs. A flight takes two cells
	/// on its lower floor and the two above them, so nothing is ever built through its headroom.
	/// </summary>
	internal sealed class DungeonRouter
	{
		private static readonly long Turn = DungeonCost.Of(0.8f), Stairs = DungeonCost.Of(4.5f);

		private readonly DungeonPlan plan;
		private readonly int floors;
		private readonly long[] cost;
		private readonly int[] from;
		private readonly byte[] move;
		private readonly int[] stamp;
		private readonly int[] endOf;
		private readonly int[] endStamp;
		private int run;
		private readonly List<(long key, int node)> heap = new List<(long, int)>(1024);

		public DungeonRouter(DungeonPlan plan, int floors)
		{
			this.plan = plan;
			this.floors = floors;
			int cells = plan.SizeX * plan.SizeY * plan.SizeZ;
			cost = new long[cells * 4];
			from = new int[cells * 4];
			move = new byte[cells * 4];
			stamp = new int[cells * 4];
			endOf = new int[cells];
			endStamp = new int[cells];
		}

		private int Index(Cell c) => (c.Y * plan.SizeZ + c.Z) * plan.SizeX + c.X;
		private Cell CellOf(int index) => new Cell(index % plan.SizeX, index / (plan.SizeX * plan.SizeZ), index / plan.SizeX % plan.SizeZ);

		/// <summary>The cheapest corridor from any start to any end that costs no more than <paramref name="most"/> steps, or null.</summary>
		public Route Find(List<RouteEnd> starts, List<RouteEnd> ends, int most)
		{
			long maxCost = most * DungeonCost.One;
			run++;
			heap.Clear();
			int minX = int.MaxValue, maxX = int.MinValue, minZ = int.MaxValue, maxZ = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
			bool any = false;
			for (int i = 0; i < ends.Count; i++)
			{
				Cell c = ends[i].Outside;
				if (!plan.IsEmpty(c) || c.Y >= floors)
				{
					continue;
				}
				int index = Index(c);
				if (endStamp[index] != run)
				{
					endStamp[index] = run;
					endOf[index] = i;
				}
				any = true;
				minX = Math.Min(minX, c.X); maxX = Math.Max(maxX, c.X);
				minZ = Math.Min(minZ, c.Z); maxZ = Math.Max(maxZ, c.Z);
				minY = Math.Min(minY, c.Y); maxY = Math.Max(maxY, c.Y);
			}
			if (!any)
			{
				return null;
			}

			long Heuristic(Cell c)
			{
				int dx = c.X < minX ? minX - c.X : c.X > maxX ? c.X - maxX : 0;
				int dz = c.Z < minZ ? minZ - c.Z : c.Z > maxZ ? c.Z - maxZ : 0;
				int dy = c.Y < minY ? minY - c.Y : c.Y > maxY ? c.Y - maxY : 0;
				return Math.Max((dx + dz) * DungeonCost.One, dy * Stairs);
			}

			void Visit(Cell c, int side, long g, int parent, byte how)
			{
				int node = Index(c) * 4 + side;
				if (stamp[node] == run && cost[node] <= g)
				{
					return;
				}
				long f = DungeonCost.Add(g, Heuristic(c));
				if (f > maxCost)
				{
					return;
				}
				stamp[node] = run;
				cost[node] = g;
				from[node] = parent;
				move[node] = how;
				Push(f, node);
			}

			for (int i = 0; i < starts.Count; i++)
			{
				Cell c = starts[i].Outside;
				if (plan.IsEmpty(c) && c.Y < floors)
				{
					// The parent of a first node names its start: -1 - i.
					Visit(c, starts[i].Side, starts[i].Cost, -1 - i, 0);
				}
			}

			while (heap.Count > 0)
			{
				(long key, int node) = Pop();
				Cell c = CellOf(node >> 2);
				int heading = node & 3;
				long g = cost[node];
				if (key > DungeonCost.Add(g, Heuristic(c)))
				{
					// Come to again since, by a cheaper way.
					continue;
				}
				if (endStamp[node >> 2] == run)
				{
					Route route = Trace(node, starts, ends[endOf[node >> 2]]);
					if (route != null)
					{
						return route;
					}
					continue;
				}
				for (int turn = -1; turn <= 1; turn++)
				{
					int side = (heading + turn) & 3;
					long step = turn == 0 ? 0 : Turn;
					Cell next = c.Step(side);
					if (!plan.IsEmpty(next))
					{
						continue;
					}
					Visit(next, side, DungeonCost.Add(DungeonCost.Add(g, DungeonCost.One), step), node, 0);
					Cell second = c.Step(side, 2), landing = c.Step(side, 3);
					if (c.Y + 1 < floors && plan.IsEmpty(second) && plan.IsEmpty(next.Up()) && plan.IsEmpty(second.Up()) && plan.IsEmpty(landing.Up()))
					{
						Visit(landing.Up(), side, DungeonCost.Add(DungeonCost.Add(g, Stairs), step), node, 1);
					}
					if (c.Y > 0 && plan.IsEmpty(second) && plan.IsEmpty(next.Up(-1)) && plan.IsEmpty(second.Up(-1)) && plan.IsEmpty(landing.Up(-1)))
					{
						Visit(landing.Up(-1), side, DungeonCost.Add(DungeonCost.Add(g, Stairs), step), node, 2);
					}
				}
			}
			return null;
		}

		private Route Trace(int node, List<RouteEnd> starts, RouteEnd end)
		{
			var nodes = new List<int>();
			int at = node;
			while (true)
			{
				nodes.Add(at);
				if (from[at] < 0)
				{
					break;
				}
				at = from[at];
			}
			nodes.Reverse();
			var route = new Route { Start = starts[-1 - from[nodes[0]]], End = end };
			var used = new HashSet<Cell>();
			for (int i = 0; i < nodes.Count; i++)
			{
				Cell c = CellOf(nodes[i] >> 2);
				if (i > 0)
				{
					int side = nodes[i] & 3;
					int climb = move[nodes[i]] == 1 ? 1 : move[nodes[i]] == 2 ? -1 : 0;
					if (climb != 0)
					{
						Cell previous = route.Flats[route.Flats.Count - 1];
						for (int k = 1; k <= 2; k++)
						{
							// A corridor that would cross its own stair is no corridor.
							if (!used.Add(previous.Step(side, k)) || !used.Add(previous.Step(side, k).Up(climb)))
							{
								return null;
							}
						}
					}
					route.Climbs.Add(climb);
					route.Steps.Add(side);
				}
				if (!used.Add(c))
				{
					return null;
				}
				route.Flats.Add(c);
			}
			return route;
		}

		private void Push(long key, int node)
		{
			heap.Add((key, node));
			int i = heap.Count - 1;
			while (i > 0)
			{
				int parent = (i - 1) >> 1;
				if (heap[parent].key <= heap[i].key)
				{
					break;
				}
				(heap[parent], heap[i]) = (heap[i], heap[parent]);
				i = parent;
			}
		}

		private (long key, int node) Pop()
		{
			(long, int) top = heap[0];
			int last = heap.Count - 1;
			heap[0] = heap[last];
			heap.RemoveAt(last);
			int i = 0;
			while (true)
			{
				int l = i * 2 + 1, r = l + 1, best = i;
				if (l < last && heap[l].key < heap[best].key)
				{
					best = l;
				}
				if (r < last && heap[r].key < heap[best].key)
				{
					best = r;
				}
				if (best == i)
				{
					return top;
				}
				(heap[best], heap[i]) = (heap[i], heap[best]);
				i = best;
			}
		}
	}
}
