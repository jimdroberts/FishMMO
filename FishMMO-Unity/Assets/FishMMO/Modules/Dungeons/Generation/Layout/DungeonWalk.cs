using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Walks a plan as a player would: over floors, through doors they hold the key to, up and down stairs, and off broken
	/// floors and ledges, round whatever stands in the way. The checks and the walk through the built dungeon both follow it.
	/// </summary>
	public sealed class DungeonWalk
	{
		private readonly DungeonPlan plan;
		private readonly Dictionary<Cell, Cell> holes = new Dictionary<Cell, Cell>();
		private readonly Dictionary<Cell, List<Cell>> flights = new Dictionary<Cell, List<Cell>>();
		private readonly Dictionary<(Cell, int), DungeonDoor> doors = new Dictionary<(Cell, int), DungeonDoor>();
		private readonly List<(Cell from, Cell to)> rides = new List<(Cell, Cell)>();
		private readonly HashSet<Cell> blocked = new HashSet<Cell>();

		public DungeonWalk(DungeonPlan plan)
		{
			this.plan = plan;
			foreach (DungeonHole hole in plan.Holes)
			{
				holes[hole.Top] = hole.Landing;
			}
			foreach (DungeonStair stair in plan.Stairs)
			{
				Add(stair.Foot, stair.Head);
				Add(stair.Head, stair.Foot);
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				doors[(door.From, door.Side)] = door;
				doors[(door.To, Sides.Back(door.Side))] = door;
			}
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				blocked.Add(landmark.Cell);
			}
			foreach (DungeonMover mover in plan.Movers)
			{
				Cell to = DungeonMovers.End(plan, mover);
				rides.Add((mover.From, to));
				rides.Add((to, mover.From));
			}
		}

		private void Add(Cell a, Cell b)
		{
			if (!flights.TryGetValue(a, out List<Cell> list))
			{
				flights[a] = list = new List<Cell>();
			}
			list.Add(b);
		}

		/// <summary>Whether a statue or the like takes up a cell: it is walked round, not through.</summary>
		public bool IsBlocked(Cell c) => blocked.Contains(c);

		/// <summary>What the walker may do.</summary>
		public struct Means
		{
			/// <summary>One bit per key held.</summary>
			public int Keys;
			/// <summary>Whether false walls have been found.</summary>
			public bool Secrets;
			/// <summary>Whether the walker drops down broken floors and off ledges.</summary>
			public bool Holes;
			/// <summary>Whether doors that open from one side only have been opened, and now stand open.</summary>
			public bool OneWaysOpen;
			/// <summary>Whether the walker leaps over broken bridges and from stone to stone.</summary>
			public bool Leaps;
			/// <summary>Whether the walker waits for what moves by itself, and rides it.</summary>
			public bool Rides;

			public static Means All => new Means { Keys = -1, Secrets = true, Holes = true };
		}

		/// <summary>Whether the side of a cell can be passed, going out of the cell.</summary>
		public bool CanPass(Cell c, int side, in Means means)
		{
			switch (plan[c][side])
			{
				case EdgeKind.Open:
				case EdgeKind.Arch:
					return true;
				case EdgeKind.Secret:
					return means.Secrets;
				case EdgeKind.Locked:
					return doors.TryGetValue((c, side), out DungeonDoor locked) && (means.Keys & 1 << locked.Lock) != 0;
				case EdgeKind.OneWay:
					return means.OneWaysOpen || doors.TryGetValue((c, side), out DungeonDoor door) && door.From == c && door.Side == side;
				case EdgeKind.Ledge:
					return means.Holes && Drop(c, side, out _);
				default:
					return false;
			}
		}

		/// <summary>Where one lands off a ledge; false from below it.</summary>
		private bool Drop(Cell c, int side, out Cell landing)
		{
			int from = plan.Brink(c, side);
			Cell n = c.Step(side);
			landing = n;
			return from >= 0 && plan.Under(n, out landing) && landing.Y * 4 + plan[landing].Rise < from;
		}

		/// <summary>The cell come to by going out of a floor cell by one of its sides: the next one, or the one fallen to.</summary>
		private bool Go(Cell c, int side, in Means means, out Cell to)
		{
			to = c.Step(side);
			if (plan.Over(c, side, out Cell over) && over.Y > c.Y)
			{
				// Off the top of a short flight that ends a storey up: that floor's own side is what is passed.
				to = over;
				return plan[c.Up()][side] == EdgeKind.Open;
			}
			if (!CanPass(c, side, means))
			{
				return false;
			}
			if (plan[c][side] == EdgeKind.Ledge)
			{
				return Drop(c, side, out to);
			}
			if (plan[to].Use == CellUse.Hole)
			{
				return means.Holes && holes.TryGetValue(to, out to);
			}
			to = over;
			return DungeonPlan.IsFloor(plan[to].Use) && plan.Brink(to, Sides.Back(side)) == plan.Brink(c, side);
		}

		/// <summary>The cells one step from a floor cell.</summary>
		public void Next(Cell c, in Means means, List<Cell> into)
		{
			into.Clear();
			for (int side = 0; side < 4; side++)
			{
				if (Go(c, side, means, out Cell n) && !blocked.Contains(n))
				{
					into.Add(n);
				}
			}
			for (int side = 0; side < 4 && means.Leaps; side++)
			{
				if (plan.Leap(c, side, out Cell n) && !blocked.Contains(n))
				{
					into.Add(n);
				}
			}
			for (int i = 0; i < rides.Count && means.Rides; i++)
			{
				if (rides[i].from == c && !blocked.Contains(rides[i].to))
				{
					into.Add(rides[i].to);
				}
			}
			if (flights.TryGetValue(c, out List<Cell> ends))
			{
				into.AddRange(ends);
			}
		}

		/// <summary>Every floor cell that can be come to from a cell.</summary>
		public HashSet<Cell> Reach(Cell from, in Means means)
		{
			var seen = new HashSet<Cell> { from };
			var queue = new Queue<Cell>();
			var next = new List<Cell>();
			queue.Enqueue(from);
			while (queue.Count > 0)
			{
				Next(queue.Dequeue(), means, next);
				foreach (Cell n in next)
				{
					if (seen.Add(n))
					{
						queue.Enqueue(n);
					}
				}
			}
			return seen;
		}

		/// <summary>Of <paramref name="cells"/>, those that can come to <paramref name="to"/>.</summary>
		public HashSet<Cell> CanReturn(Cell to, HashSet<Cell> cells, in Means means)
		{
			var back = new Dictionary<Cell, List<Cell>>();
			var next = new List<Cell>();
			foreach (Cell c in cells)
			{
				Next(c, means, next);
				foreach (Cell n in next)
				{
					if (!back.TryGetValue(n, out List<Cell> list))
					{
						back[n] = list = new List<Cell>();
					}
					list.Add(c);
				}
			}
			var seen = new HashSet<Cell> { to };
			var queue = new Queue<Cell>();
			queue.Enqueue(to);
			while (queue.Count > 0)
			{
				if (!back.TryGetValue(queue.Dequeue(), out List<Cell> list))
				{
					continue;
				}
				foreach (Cell c in list)
				{
					if (seen.Add(c))
					{
						queue.Enqueue(c);
					}
				}
			}
			return seen;
		}

		/// <summary>The shortest way from one floor cell to another, both included; null when there is none.</summary>
		/// <param name="within">The number of the space it may not leave, or -1 to go anywhere.</param>
		public List<Cell> Way(Cell from, Cell to, in Means means, int within = -1)
		{
			var came = new Dictionary<Cell, Cell> { [from] = from };
			var queue = new Queue<Cell>();
			var next = new List<Cell>();
			queue.Enqueue(from);
			while (queue.Count > 0)
			{
				Cell c = queue.Dequeue();
				if (c == to)
				{
					var way = new List<Cell> { c };
					while (came[c] != c)
					{
						c = came[c];
						way.Add(c);
					}
					way.Reverse();
					return way;
				}
				Next(c, means, next);
				foreach (Cell n in next)
				{
					if ((within < 0 || plan[n].Space == within) && !came.ContainsKey(n))
					{
						came[n] = c;
						queue.Enqueue(n);
					}
				}
			}
			return null;
		}

		/// <summary>
		/// The whole visit, as a player with no key would have to make it: to each key in turn, through its door, on to the
		/// boss, and back to the start. Null when it cannot be made.
		/// </summary>
		public List<Cell> Visit(bool useHoles, out int bossAt)
		{
			bossAt = -1;
			var means = new Means { Holes = useHoles };
			Cell start = StandIn(plan.Spaces[plan.StartSpace]), at = start;
			var way = new List<Cell> { at };
			while (true)
			{
				List<Cell> leg = null;
				DungeonSpace target = plan.Spaces[plan.BossSpace];
				leg = Way(at, StandIn(target), means);
				if (leg == null)
				{
					foreach (DungeonSpace space in plan.Spaces)
					{
						if (space.Key < 0 || (means.Keys & 1 << space.Key) != 0)
						{
							continue;
						}
						List<Cell> toKey = Way(at, StandIn(space), means);
						if (toKey != null && (leg == null || toKey.Count < leg.Count))
						{
							leg = toKey;
							target = space;
						}
					}
				}
				if (leg == null)
				{
					return null;
				}
				way.AddRange(leg.GetRange(1, leg.Count - 1));
				at = StandIn(target);
				if (target.Id == plan.BossSpace)
				{
					break;
				}
				means.Keys |= 1 << target.Key;
			}
			bossAt = way.Count - 1;
			List<Cell> home = Way(at, start, means);
			if (home == null)
			{
				return null;
			}
			way.AddRange(home.GetRange(1, home.Count - 1));
			return way;
		}

		/// <summary>
		/// Where a space's key or strongest dweller is, when its preset says so; else the floor cell nearest its middle, on its
		/// lowest floor, not at the foot of a stair.
		/// </summary>
		public Cell StandIn(DungeonSpace space)
		{
			RoomMarkKind? wanted = space.Key >= 0 ? RoomMarkKind.Key : space.Role == RoomRole.Boss || space.Role == RoomRole.MiniBoss ? RoomMarkKind.Boss : (RoomMarkKind?)null;
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				if (mark.Space == space.Id && mark.Kind == wanted && plan[mark.Cell].Use == CellUse.Floor && !blocked.Contains(mark.Cell))
				{
					return mark.Cell;
				}
			}
			// Twice the middle, so it is a whole number, and four times the squares.
			int x = space.MinX * 2 + space.SizeX - 1, z = space.MinZ * 2 + space.SizeZ - 1;
			Cell best = space.Floors[0];
			int bestDistance = int.MaxValue;
			foreach (Cell c in space.Floors)
			{
				if (plan[c].Use != CellUse.Floor || blocked.Contains(c))
				{
					continue;
				}
				int dx = c.X * 2 - x, dz = c.Z * 2 - z;
				int d = dx * dx + dz * dz + (c.Y - space.Level) * 400 + (flights.ContainsKey(c) ? 20 : 0) + (plan[c].Cut != CellCut.None ? 30 : 0);
				if (d < bestDistance)
				{
					bestDistance = d;
					best = c;
				}
			}
			return best;
		}
	}
}
