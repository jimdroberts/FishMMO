using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Which spaces of a dungeon can be seen from a cell of its grid: through doorways, open doors, holes and broken walls, and
	/// across the open air. Never too few: whatever a straight line from any point of the cell can reach is among them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A cell is seen when a way of cells leads to it that only ever goes towards it, and every opening on that way touches the
	/// shaft between the two cells (all the straight lines from one to the other). A real line of sight always goes such a way.
	/// The other way round is not certain, so a space may be drawn that is hidden after all.
	/// </para>
	/// <para>
	/// Asked for when the eye enters another cell, not listed beforehand for every cell: that takes a fraction of a millisecond,
	/// keeps nothing, and a door that was shut meanwhile already counts. Reuses its arrays: asking makes no garbage.
	/// </para>
	/// </remarks>
	public sealed class DungeonSight
	{
		private const float Size = DungeonPlan.CellSize;
		// Openings in parts of a cell, a little larger than they are.
		private const float ArchHalf = DungeonMesher.ArchHalfWidth / Size + Slack, ArchTop = (DungeonMesher.ArchSpring + DungeonMesher.ArchRise) / Size + Slack;
		private const float DoorHalf = DungeonMesher.DoorHalfWidth / Size + Slack, DoorTop = (DungeonMesher.DoorSpring + DungeonMesher.DoorRise) / Size + Slack;
		private const float WindowHalf = DungeonMesher.WindowHalfWidth / Size + Slack, WindowLow = DungeonMesher.WindowLow / Size - Slack, WindowTop = DungeonMesher.WindowTop / Size + Slack;
		private const float HoleHalf = 1.8f / Size, Slack = 0.004f;
		/// <summary>Cells the sun's light or a shadow goes sideways for each storey it comes down: with the sun a quarter of the way up the sky.</summary>
		private const int SunSlant = 2;

		private enum Way : byte
		{
			Shut,
			Open,
			Arch,
			Door,
			/// <summary>A barred opening, from the waist up.</summary>
			Window,
			/// <summary>Out into the open air.</summary>
			Air,
			Hole,
		}

		/// <summary>North, east, south, west, up, down.</summary>
		private const int Ways = 6, Up = 4, Down = 5;

		private readonly DungeonPlan plan;
		private readonly Way[] ways;
		private readonly bool[] shut;
		/// <summary>For every cell of the grid its number among those in use, or -1; and the other way about. All that follows is kept for the first only.</summary>
		private readonly int[] numbers, places;
		private readonly int[] exits;
		private int exitCount;

		private readonly bool[] accepted;
		private readonly int[] stamps, stack, order, distances;
		private readonly int[] counts;
		private int stamp;

		private readonly bool[] spaces, shades;
		// For every space that opens on the air a row of all the spaces: those the sun can fall into through it, and those that can stand in that sun's way.
		private readonly int[] airy;
		private readonly bool[] sunlit, casters;

		// The two ends of the shaft in hand, in cells, and the way from the one to the other.
		private int ax, ay, az, bx, by, bz, from;

		/// <param name="numbers">The cells in use where somebody has numbered them already, in the order of the grid (<see cref="DungeonLightField"/>).</param>
		public DungeonSight(DungeonPlan plan, int[] numbers = null, int[] places = null)
		{
			this.plan = plan;
			int longest = plan.SizeX + plan.SizeY + plan.SizeZ;
			if (numbers == null || places == null)
			{
				numbers = new int[plan.SizeX * plan.SizeY * plan.SizeZ];
				Array.Fill(numbers, -1);
				var list = new List<int>();
				foreach (Cell c in plan.AllCells())
				{
					if (plan[c].Use != CellUse.Empty)
					{
						list.Add((c.Y * plan.SizeZ + c.Z) * plan.SizeX + c.X);
					}
				}
				list.Sort();
				places = list.ToArray();
				for (int i = 0; i < places.Length; i++)
				{
					numbers[places[i]] = i;
				}
			}
			this.numbers = numbers;
			this.places = places;
			int used = places.Length;
			ways = new Way[used * Ways];
			shut = new bool[used * 4];
			accepted = new bool[used];
			stamps = new int[used];
			int openings = 0;
			var open = new List<int>();
			for (int i = 0; i < used; i++)
			{
				Cell c = CellAt(i);
				for (int way = 0; way < Ways; way++)
				{
					ways[i * Ways + way] = WayOf(c, way);
					if (ways[i * Ways + way] == Way.Air)
					{
						openings++;
						if (!open.Contains(plan[c].Space))
						{
							open.Add(plan[c].Space);
						}
					}
				}
			}
			order = new int[used];
			distances = new int[used];
			stack = new int[used + 1];
			exits = new int[openings];
			// For an eye outside the grid as well (Near).
			counts = new int[longest + 8];
			spaces = new bool[plan.Spaces.Count];
			shades = new bool[plan.Spaces.Count];
			airy = open.ToArray();
			sunlit = new bool[airy.Length * spaces.Length];
			casters = new bool[airy.Length * spaces.Length];
		}

		/// <summary>How much memory its tables take.</summary>
		public long Bytes => ways.Length + shut.Length + accepted.Length + stamps.Length * 4L + (order.Length + distances.Length + stack.Length + exits.Length + counts.Length) * 4L + sunlit.Length + casters.Length;

		/// <summary>Whether a space was seen since <see cref="Forget"/>.</summary>
		public bool Sees(int space) => space < 0 || space >= spaces.Length || spaces[space];

		/// <summary>Whether what stands in a space can keep the sun off a space that is seen (<see cref="Settle"/>).</summary>
		public bool Shades(int space) => space >= 0 && space < shades.Length && shades[space];

		/// <summary>After the last <see cref="Look"/>: finds the spaces that are wanted for their shadows, seen or not.</summary>
		public void Settle()
		{
			Array.Clear(shades, 0, shades.Length);
			for (int i = 0; i < airy.Length; i++)
			{
				int row = i * spaces.Length;
				bool wanted = false;
				for (int k = 0; k < spaces.Length && !wanted; k++)
				{
					wanted = spaces[k] && sunlit[row + k];
				}
				for (int k = 0; k < spaces.Length && wanted; k++)
				{
					shades[k] |= casters[row + k];
				}
			}
		}

		/// <summary>Whether a cell was seen by the last <see cref="Look"/>. For tests.</summary>
		public bool Saw(Cell c) => Holds(c) && accepted[Index(c)];

		/// <summary>Whether a cell is in one of the dungeon's spaces.</summary>
		public bool Holds(Cell c) => plan.Inside(c) && plan[c].Use != CellUse.Empty;

		/// <summary>Whether a cell is in the grid or right beside it: from further off <see cref="Look"/> is of no use.</summary>
		public bool Near(Cell c) => c.X >= -2 && c.Y >= -2 && c.Z >= -2 && c.X < plan.SizeX + 2 && c.Y < plan.SizeY + 2 && c.Z < plan.SizeZ + 2;

		public void Forget() => Array.Clear(spaces, 0, spaces.Length);

		/// <summary>Shuts a door of the plan or opens it; false when it was so already. A door nobody has spoken of is open.</summary>
		public bool SetDoor(Cell cell, int side, bool open)
		{
			if (!Holds(cell) || !Holds(cell.Step(side)))
			{
				return false;
			}
			int here = Index(cell) * 4 + side, there = Index(cell.Step(side)) * 4 + Sides.Back(side);
			if (shut[here] == !open)
			{
				return false;
			}
			shut[here] = shut[there] = !open;
			return true;
		}

		// ── The plan ──────────────────────────────────────────────────

		/// <summary>The number of a cell in use.</summary>
		private int Index(Cell c) => numbers[(c.Y * plan.SizeZ + c.Z) * plan.SizeX + c.X];

		private Way WayOf(Cell c, int way)
		{
			if (way == Up)
			{
				CellUse over = plan[c.Up()].Use;
				return over == CellUse.Empty ? plan.FormAt(c) == SpaceForm.Open ? Way.Air : Way.Shut : over == CellUse.Hole ? Way.Hole : over == CellUse.Air || over == CellUse.StairAir ? Way.Open : Way.Shut;
			}
			if (way == Down)
			{
				CellUse here = plan[c].Use;
				return plan[c.Up(-1)].Use == CellUse.Empty ? Way.Shut : here == CellUse.Hole ? Way.Hole : here == CellUse.Air || here == CellUse.StairAir ? Way.Open : Way.Shut;
			}
			bool alone = plan[c.Step(way)].Use == CellUse.Empty;
			switch (plan[c][way])
			{
				case EdgeKind.Open:
				case EdgeKind.Rail:
				case EdgeKind.Ledge:
				case EdgeKind.Low:
					// One looks over a railing, a ledge and a low wall. Piers, slanting corners and raised floors are not reckoned with: they only hide.
					return alone ? Way.Air : Way.Open;
				case EdgeKind.Vista:
					return Way.Air;
				case EdgeKind.Arch:
					return alone ? Way.Air : Way.Arch;
				case EdgeKind.Window:
					return alone ? Way.Shut : Way.Window;
				case EdgeKind.Locked:
				case EdgeKind.OneWay:
				case EdgeKind.Secret:
					return alone ? Way.Shut : Way.Door;
				default:
					return Way.Shut;
			}
		}

		/// <summary>
		/// Finds, for each space that opens on the air, where the sun can fall through it and what can stand in its way: a space a
		/// step, for a caller to spread over frames. Run it to its end once, before the first <see cref="Settle"/>.
		/// </summary>
		public IEnumerator<int> FollowSun()
		{
			for (int row = 0; row < airy.Length; row++)
			{
				for (int i = 0; i < places.Length; i++)
				{
					Cell c = CellAt(i);
					if (plan[c].Space != airy[row] || !Airy(i))
					{
						continue;
					}
					for (int k = 0; k < places.Length; k++)
					{
						Cell o = CellAt(k);
						int aside = Math.Max(Math.Abs(o.X - c.X), Math.Abs(o.Z - c.Z)), at = row * spaces.Length + plan[o].Space;
						sunlit[at] |= o.Y <= c.Y && aside <= SunSlant * (c.Y - o.Y + 1);
						casters[at] |= o.Y >= c.Y && aside <= SunSlant * (o.Y - c.Y + 1);
					}
				}
				yield return airy.Length - row;
			}
		}

		private bool Airy(int cell)
		{
			for (int way = 0; way < Ways; way++)
			{
				if (ways[cell * Ways + way] == Way.Air)
				{
					return true;
				}
			}
			return false;
		}

		private Cell CellAt(int number)
		{
			int index = places[number];
			return new Cell(index % plan.SizeX, index / (plan.SizeX * plan.SizeZ), index / plan.SizeX % plan.SizeZ);
		}

		// ── Looking ───────────────────────────────────────────────────

		/// <summary>
		/// Adds the spaces seen from anywhere in a cell. From an empty cell it looks through the air: in at broken walls and down
		/// into what has no roof.
		/// </summary>
		public void Look(Cell eye)
		{
			Array.Clear(accepted, 0, accepted.Length);
			exitCount = 0;
			ax = eye.X;
			ay = eye.Y;
			az = eye.Z;
			from = Holds(eye) ? Index(eye) : -1;
			if (from >= 0)
			{
				Accept(eye, from);
			}
			// The nearer cells first: the last cell before one on a line of sight is always nearer.
			Array.Clear(counts, 0, counts.Length);
			for (int i = 0; i < places.Length; i++)
			{
				Cell c = CellAt(i);
				int distance = Math.Min(counts.Length - 2, Math.Abs(c.X - ax) + Math.Abs(c.Y - ay) + Math.Abs(c.Z - az));
				distances[i] = distance;
				counts[distance + 1]++;
			}
			for (int i = 1; i < counts.Length; i++)
			{
				counts[i] += counts[i - 1];
			}
			for (int i = 0; i < places.Length; i++)
			{
				order[counts[distances[i]]++] = i;
			}
			for (int i = 0; i < order.Length; i++)
			{
				if (order[i] != from && Reached(order[i]))
				{
					Accept(CellAt(order[i]), order[i]);
				}
			}
		}

		private void Accept(Cell c, int index)
		{
			accepted[index] = true;
			spaces[plan[c].Space] = true;
			for (int way = 0; way < Ways; way++)
			{
				Way kind = ways[index * Ways + way];
				if (kind == Way.Air)
				{
					exits[exitCount++] = index * Ways + way;
				}
				else if (kind != Way.Shut)
				{
					// A doorway's sides, a floor's edge and a railing belong to one of the two spaces only, and are seen from both.
					Cell beyond = way == Up ? c.Up() : way == Down ? c.Up(-1) : c.Step(way);
					spaces[plan[beyond].Space] = true;
				}
			}
		}

		/// <summary>Whether a way of seen cells leads from the eye to a cell, looked for from the cell back.</summary>
		private bool Reached(int target)
		{
			Cell b = CellAt(target);
			bx = b.X;
			by = b.Y;
			bz = b.Z;
			stamp++;
			int left = 0;
			stack[left++] = target;
			stamps[target] = stamp;
			while (left > 0)
			{
				int at = stack[--left];
				Cell c = CellAt(at);
				for (int axis = 0; axis < 3; axis++)
				{
					int gap = axis == 0 ? ax - c.X : axis == 1 ? ay - c.Y : az - c.Z;
					if (gap == 0)
					{
						continue;
					}
					int way = axis == 0 ? gap > 0 ? 1 : 3 : axis == 1 ? gap > 0 ? Up : Down : gap > 0 ? 0 : 2;
					Way kind = ways[at * Ways + way];
					if (kind == Way.Shut || kind == Way.Door && shut[at * 4 + way])
					{
						continue;
					}
					if (kind == Way.Air)
					{
						if (!Touches(c, axis, gap > 0, Way.Open))
						{
							continue;
						}
						if (from < 0)
						{
							return true;
						}
						// In from the air: out into it from any seen cell on the way.
						for (int i = 0; i < exitCount; i++)
						{
							int exit = exits[i] / Ways, by = exits[i] % Ways;
							if (stamps[exit] == stamp || !Between(CellAt(exit), c) || !Towards(by) || !Touches(CellAt(exit), by >= Up ? 1 : (by & 1) == 1 ? 0 : 2, by == Up || by < 2, Way.Open))
							{
								continue;
							}
							if (exit == from)
							{
								return true;
							}
							stamps[exit] = stamp;
							stack[left++] = exit;
						}
						continue;
					}
					Cell n = way == Up ? c.Up() : way == Down ? c.Up(-1) : c.Step(way);
					int next = Index(n);
					if (!accepted[next] || stamps[next] == stamp || !Touches(c, axis, gap > 0, kind))
					{
						continue;
					}
					if (next == from)
					{
						return true;
					}
					stamps[next] = stamp;
					stack[left++] = next;
				}
			}
			return false;
		}

		/// <summary>Whether a cell is on some way from the eye's cell to <paramref name="c"/>.</summary>
		private bool Between(Cell e, Cell c) => Within(e.X, ax, c.X) && Within(e.Y, ay, c.Y) && Within(e.Z, az, c.Z);

		private static bool Within(int v, int a, int b) => a <= b ? v >= a && v <= b : v >= b && v <= a;

		/// <summary>Whether a way leads towards the cell looked for.</summary>
		private bool Towards(int way) => way == 0 ? bz > az : way == 1 ? bx > ax : way == 2 ? bz < az : way == 3 ? bx < ax : way == Up ? by > ay : by < ay;

		/// <summary>
		/// Whether the shaft between the two cells touches the opening on one side of a cell. <paramref name="high"/>: its higher
		/// side along the axis.
		/// </summary>
		private bool Touches(Cell c, int axis, bool high, Way kind)
		{
			int plane = (axis == 0 ? c.X : axis == 1 ? c.Y : c.Z) + (high ? 1 : 0);
			int start = axis == 0 ? ax : axis == 1 ? ay : az, end = axis == 0 ? bx : axis == 1 ? by : bz;
			int cells = Math.Abs(end - start), passed = end > start ? plane - start - 1 : start - plane;
			// The parts of the way at which a line from one cell to the other can cross that plane.
			float first = passed / (float)cells, last = (passed + 1) / (float)cells;
			if (axis == 1)
			{
				float half = kind == Way.Hole ? HoleHalf : 0.5f;
				return Meets(ax, bx, first, last, c.X + 0.5f - half, c.X + 0.5f + half) && Meets(az, bz, first, last, c.Z + 0.5f - half, c.Z + 0.5f + half);
			}
			float wide = kind == Way.Arch ? ArchHalf : kind == Way.Door ? DoorHalf : kind == Way.Window ? WindowHalf : 0.5f, tall = kind == Way.Arch ? ArchTop : kind == Way.Door ? DoorTop : kind == Way.Window ? WindowTop : 1f;
			return Meets(ay, by, first, last, c.Y + (kind == Way.Window ? WindowLow : 0f), c.Y + tall) && (axis == 0 ? Meets(az, bz, first, last, c.Z + 0.5f - wide, c.Z + 0.5f + wide) : Meets(ax, bx, first, last, c.X + 0.5f - wide, c.X + 0.5f + wide));
		}

		private static bool Meets(int a, int b, float first, float last, float low, float high)
		{
			float p = a + (b - a) * first, q = a + (b - a) * last;
			return Math.Min(p, q) <= high && Math.Max(p, q) + 1f >= low;
		}
	}
}
