using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Whether a plan can be played, and in plain words what is wrong when it cannot.</summary>
	public sealed class DungeonReport
	{
		public readonly List<string> Errors = new List<string>();
		/// <summary>Steps (cells) from the start to the boss with every key fetched, and back again.</summary>
		public int WayIn, WayBack;
		public int Rooms, Corridors, Stairs, FloorCells, FloorsUsed;
		/// <summary>Spaces hollowed out of rock, spaces under the sky, how many kits build it and how many corridors change from one to another on the way.</summary>
		public int Caves, OpenSpaces, KitsUsed, Seams;
		public bool Ok => Errors.Count == 0;
	}

	/// <summary>
	/// Proves a plan can be played: every room can be come to with the keys found on the way, no step anywhere strands a
	/// player who has not found the next key yet, the boss can be come to without finding a secret, and there is always a way
	/// back to the start on foot. Also checks that every stair, hole and door joins what it says it joins, that kits meet only
	/// where something can be built between them, that open ground has nothing over it, and that raised floors, short flights,
	/// slanting and round walls, piers and statues stand where they can be built and walked round.
	/// </summary>
	public static class DungeonValidator
	{
		public static DungeonReport Check(DungeonPlan plan)
		{
			var report = new DungeonReport();
			if (plan.StartSpace < 0 || plan.BossSpace < 0)
			{
				report.Errors.Add("There is no start or no boss room.");
				return report;
			}
			Pieces(plan, report);
			var walk = new DungeonWalk(plan);
			Heights(plan, walk, report);
			Corners(plan, report);
			Furnishings(plan, walk, report);
			Windows(plan, report);
			Kits(plan, report);
			Skies(plan, report);
			if (!report.Ok)
			{
				// What is broken cannot be walked, and would only be said again in other words.
				return report;
			}
			Cell start = walk.StandIn(plan.Spaces[plan.StartSpace]);

			// Stage by stage: what is reached with the keys in hand, and whether everything reached can be left again.
			var means = new DungeonWalk.Means { Holes = true, Leaps = true, Rides = true };
			int stages = 0;
			HashSet<Cell> reached;
			while (true)
			{
				reached = walk.Reach(start, means);
				HashSet<Cell> home = walk.CanReturn(start, reached, means);
				foreach (Cell c in reached)
				{
					if (!home.Contains(c))
					{
						report.Errors.Add($"A player with {stages} keys can get stuck at {c}.");
						break;
					}
				}
				int keys = means.Keys;
				foreach (DungeonSpace space in plan.Spaces)
				{
					if (space.Key >= 0 && Touches(space, reached))
					{
						keys |= 1 << space.Key;
					}
				}
				if (keys == means.Keys)
				{
					break;
				}
				means.Keys = keys;
				stages++;
			}
			if (!Touches(plan.Spaces[plan.BossSpace], reached))
			{
				report.Errors.Add("The boss cannot be reached.");
			}
			means.Secrets = true;
			reached = walk.Reach(start, means);
			HashSet<Cell> back = walk.CanReturn(start, reached, means);
			var levels = new HashSet<int>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				foreach (Cell c in space.Floors)
				{
					if (plan[c].Use != CellUse.Floor)
					{
						continue;
					}
					report.FloorCells++;
					levels.Add(c.Y);
					if (walk.IsBlocked(c))
					{
						continue;
					}
					if (!reached.Contains(c))
					{
						report.Errors.Add($"{space.Label ?? "A space"} at {c} cannot be reached.");
						break;
					}
					if (!back.Contains(c))
					{
						report.Errors.Add($"There is no way back from {space.Label ?? "a space"} at {c}.");
						break;
					}
				}
				if (space.IsRoom)
				{
					report.Rooms++;
				}
				else
				{
					report.Corridors++;
				}
			}
			report.FloorsUsed = levels.Count;
			report.Stairs = plan.Stairs.Count;

			// The keys must matter: with every key but one, what is behind that one's door stays shut.
			foreach (DungeonDoor door in plan.Doors)
			{
				if (door.Kind != EdgeKind.Locked)
				{
					continue;
				}
				var without = new DungeonWalk.Means { Keys = ~(1 << door.Lock), Secrets = true, Holes = true, Leaps = true, Rides = true };
				if (Touches(plan.Spaces[plan.BossSpace], walk.Reach(start, without)))
				{
					report.Errors.Add($"Locked door {door.Lock + 1} can be walked around.");
				}
			}

			List<Cell> visit = walk.Visit(false, out int bossAt);
			if (visit == null)
			{
				report.Errors.Add("There is no way from the start to the boss and back on foot.");
			}
			else
			{
				report.WayIn = bossAt;
				report.WayBack = visit.Count - 1 - bossAt;
			}
			return report;
		}

		private static bool Touches(DungeonSpace space, HashSet<Cell> reached)
		{
			foreach (Cell c in space.Floors)
			{
				if (reached.Contains(c))
				{
					return true;
				}
			}
			return false;
		}

		private static void Pieces(DungeonPlan plan, DungeonReport report)
		{
			foreach (DungeonStair stair in plan.Stairs)
			{
				bool whole = Level(plan, stair.Foot) && Level(plan, stair.Head);
				for (int i = 0; i < 2; i++)
				{
					CellState run = plan[stair.Run(i)], air = plan[stair.Run(i).Up()];
					whole &= run.Use == CellUse.Stair && run.Stair == stair.Id && air.Use == CellUse.StairAir && air.Stair == stair.Id;
				}
				whole &= plan[stair.Foot][stair.Side] == EdgeKind.Open && plan[stair.Run(0)][stair.Side] == EdgeKind.Open
					&& plan[stair.Run(1).Up()][stair.Side] == EdgeKind.Open;
				if (!whole)
				{
					report.Errors.Add($"The stair at {stair.Foot} is broken.");
				}
			}
			foreach (DungeonHole hole in plan.Holes)
			{
				if (plan[hole.Top].Use != CellUse.Hole || !DungeonPlan.IsFloor(plan[hole.Landing].Use) || plan[hole.Landing].Cut != CellCut.None)
				{
					report.Errors.Add($"The broken floor at {hole.Top} has nothing to land on.");
				}
			}
			foreach (DungeonDoor door in plan.Doors)
			{
				if (!Level(plan, door.From) || !Level(plan, door.To) || plan[door.From].Cut != CellCut.None || plan[door.To].Cut != CellCut.None
					|| plan[door.From][door.Side] != door.Kind || plan[door.To][Sides.Back(door.Side)] != door.Kind)
				{
					report.Errors.Add($"The {door.Kind} door at {door.From} does not join two floors.");
				}
			}
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				for (int side = 0; side < 4; side++)
				{
					EdgeKind mine = s[side];
					Cell n = c.Step(side);
					EdgeKind theirs = plan.Inside(n) ? plan[n][Sides.Back(side)] : mine;
					if (mine != theirs)
					{
						report.Errors.Add($"The two faces of the wall at {c} side {side} differ: {mine} and {theirs}.");
						return;
					}
				}
			}
		}

		/// <summary>A floor at its storey's own height, which is where doors and flights of stairs begin and end.</summary>
		private static bool Level(DungeonPlan plan, Cell c) => plan[c].Use == CellUse.Floor && plan[c].Rise == 0;

		/// <summary>Raised floors, short flights and ledges: whatever is open can be walked over, and whatever is stepped off lands somewhere.</summary>
		private static void Heights(DungeonPlan plan, DungeonWalk walk, DungeonReport report)
		{
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				bool step = s.Use == CellUse.Step, floor = DungeonPlan.IsFloor(s.Use);
				if (!floor)
				{
					if (s.Rise != 0 || s.Climb != 0)
					{
						report.Errors.Add($"The cell at {c} is raised and has no floor.");
						return;
					}
					continue;
				}
				if (step ? s.Climb < 1 || s.Climb > 2 || s.Rise + s.Climb > 4 || s.StepSide > 3 : s.Rise > 3 || s.Climb != 0)
				{
					report.Errors.Add($"The floor at {c} has a height nothing is made for.");
					return;
				}
				if (step || s.Rise > 0)
				{
					CellState over = plan[c.Up()];
					if (over.Use != CellUse.Air || over.Space != s.Space)
					{
						report.Errors.Add($"There is no room over the raised floor at {c}.");
						return;
					}
				}
				for (int side = 0; side < 4; side++)
				{
					EdgeKind kind = plan.Way(c, side);
					bool on = plan.Over(c, side, out Cell to) && plan[to].Space == s.Space;
					if (step && ((side ^ s.StepSide) & 1) == 0 && !(on && kind == EdgeKind.Open))
					{
						report.Errors.Add($"The step at {c} leads nowhere.");
						return;
					}
					Cell n = c.Step(side);
					if (kind == EdgeKind.Open && !on && DungeonPlan.IsFloor(plan[n].Use) && plan[n].Space == s.Space && !DungeonPlan.SameFlight(s, plan[n]))
					{
						report.Errors.Add($"The floors at {c} and {n} are not of one height, and nothing is between them.");
						return;
					}
					// Seen from below it is a wall, whatever stands up there.
					if (kind == EdgeKind.Ledge && (plan[n].Space != s.Space || !plan.Bottomless(n) && (!plan.Under(n, out Cell landing) || walk.IsBlocked(landing) && landing.Y * 4 + plan[landing].Rise < plan.Brink(c, side))))
					{
						report.Errors.Add($"The ledge at {c} side {side} has nowhere under it to land.");
						return;
					}
				}
			}
		}

		/// <summary>Slanting and round walls: each corner is cut off between two walls, all the way up, and each round one is whole.</summary>
		private static void Corners(DungeonPlan plan, DungeonReport report)
		{
			var round = new HashSet<Cell>();
			foreach (DungeonArc arc in plan.Arcs)
			{
				bool whole = (arc.Radius == 2 || arc.Radius == 3) && arc.Corner >= CellCut.NorthEast && arc.Corner <= CellCut.NorthWest && arc.Storeys > 0;
				for (int up = 0; up < arc.Storeys && whole; up++)
				{
					for (int z = 0; z < arc.Radius && whole; z++)
					{
						for (int x = 0; x < arc.Radius && whole; x++)
						{
							Cell c = arc.At(x, z).Up(up);
							CellState s = plan[c];
							bool far = arc.Radius == 3 && x == 2 && z == 2;
							whole = s.Space == plan[arc.Inner].Space && s.Space >= 0;
							if (!whole || (x + 1) * (x + 1) + (z + 1) * (z + 1) <= arc.Radius * arc.Radius)
							{
								// Inside the circle: the wall does not come near it.
								continue;
							}
							whole = s.Cut == CellCut.Arc && round.Add(c)
								&& (far ? s.Use == CellUse.Clipped || up > 0 && s.Use == CellUse.Air : s.Use == CellUse.Floor || up > 0 && s.Use == CellUse.Air)
								&& (x < arc.Radius - 1 || Closed(plan, c, arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.SouthEast ? 1 : 3))
								&& (z < arc.Radius - 1 || Closed(plan, c, arc.Corner == CellCut.NorthEast || arc.Corner == CellCut.NorthWest ? 0 : 2));
						}
					}
				}
				if (!whole)
				{
					report.Errors.Add($"The round wall at {arc.Inner} is broken.");
					return;
				}
			}
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Cut == CellCut.None)
				{
					if (s.Use == CellUse.Clipped)
					{
						report.Errors.Add($"The corner at {c} belongs to no round wall.");
						return;
					}
					continue;
				}
				if (s.Cut == CellCut.Arc ? !round.Contains(c) : !Slants(plan, c))
				{
					report.Errors.Add($"The slanting wall at {c} does not stand between two walls.");
					return;
				}
				CellState over = plan[c.Up()];
				if (over.Space == s.Space && s.Space >= 0 && over.Use == CellUse.Air && over.Cut != s.Cut)
				{
					report.Errors.Add($"The slanting wall at {c} does not go up to the ceiling.");
					return;
				}
			}
		}

		/// <summary>Whether a cell's cut corner lies between its two sides that border on something else, with its own room at the two others.</summary>
		private static bool Slants(DungeonPlan plan, Cell c)
		{
			CellState s = plan[c];
			if (s.Use != CellUse.Floor && s.Use != CellUse.Air)
			{
				return false;
			}
			int along = s.Cut == CellCut.NorthEast || s.Cut == CellCut.SouthEast ? 1 : 3, up = s.Cut == CellCut.NorthEast || s.Cut == CellCut.NorthWest ? 0 : 2;
			return Closed(plan, c, along) && Closed(plan, c, up) && plan[c.Step(Sides.Back(along))].Space == s.Space && plan[c.Step(Sides.Back(up))].Space == s.Space;
		}

		private static bool Closed(DungeonPlan plan, Cell c, int side) => plan[c.Step(side)].Space != plan[c].Space && plan[c][side] == EdgeKind.Wall;

		/// <summary>Piers and statues: in their own rooms, on something, and never in the only way.</summary>
		private static void Furnishings(DungeonPlan plan, DungeonWalk walk, DungeonReport report)
		{
			foreach (DungeonPier pier in plan.Piers)
			{
				if (!CanPier(plan, pier.Corner, pier.Space))
				{
					report.Errors.Add($"The pier at {pier.Corner} stands where there is no room for it.");
				}
			}
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				CellState s = plan[landmark.Cell];
				bool free = s.Space == landmark.Space && s.Use == CellUse.Floor;
				foreach (DungeonStair stair in plan.Stairs)
				{
					free &= stair.Foot != landmark.Cell && stair.Head != landmark.Cell;
				}
				for (int side = 0; side < 4; side++)
				{
					EdgeKind kind = s[side];
					free &= kind != EdgeKind.Arch && kind != EdgeKind.Locked && kind != EdgeKind.OneWay && kind != EdgeKind.Secret;
				}
				if (!free)
				{
					report.Errors.Add($"The {landmark.Piece} at {landmark.Cell} stands in the way.");
				}
			}
			foreach (DungeonHole hole in plan.Holes)
			{
				if (walk.IsBlocked(hole.Landing))
				{
					report.Errors.Add($"The broken floor at {hole.Top} drops onto something.");
				}
			}
			foreach (DungeonRoomMark mark in plan.RoomMarks)
			{
				if (plan[mark.Cell].Space != mark.Space || plan[mark.Cell].Use != CellUse.Floor || walk.IsBlocked(mark.Cell))
				{
					report.Errors.Add($"Nobody can stand at {mark.Cell}, where a {mark.Kind} is wanted.");
				}
			}
		}

		/// <summary>Whether a pier can stand on a cell's low corner: all four cells round it are its room's own floor or air, so no wall touches it and there is a way past.</summary>
		internal static bool CanPier(DungeonPlan plan, Cell corner, int space)
		{
			bool floor = false;
			for (int i = 0; i < 4; i++)
			{
				CellState s = plan[new Cell(corner.X - (i & 1), corner.Y, corner.Z - (i >> 1))];
				if (s.Space != space || s.Use != CellUse.Floor && s.Use != CellUse.Air)
				{
					return false;
				}
				floor |= s.Use == CellUse.Floor;
			}
			foreach (DungeonArc arc in plan.Arcs)
			{
				if (arc.Radius != 2 || corner.Y < arc.Inner.Y || corner.Y >= arc.Inner.Y + arc.Storeys)
				{
					continue;
				}
				// Whoever is in the round corner itself stands right there, away from the wall.
				Cell near = arc.At(0, 0), far = arc.At(1, 1);
				if (corner.X == System.Math.Max(near.X, far.X) && corner.Z == System.Math.Max(near.Z, far.Z))
				{
					return false;
				}
			}
			return floor;
		}

		/// <summary>How many cells long a window is at the most.</summary>
		internal const int LongestWindow = 3;

		/// <summary>Windows between two rooms: whole ones, in built walls, clear of whatever else is in a wall.</summary>
		private static void Windows(DungeonPlan plan, DungeonReport report)
		{
			foreach (Cell c in plan.AllCells())
			{
				for (int side = 0; side < 2; side++)
				{
					if (plan[c][side] != EdgeKind.Window)
					{
						continue;
					}
					int run = 1, along = (side + 1) & 3;
					while (run <= LongestWindow && plan[c.Step(along, run)][side] == EdgeKind.Window)
					{
						run++;
					}
					if (run > LongestWindow || !CanWindow(plan, c, side) && !CanWindow(plan, c.Step(side), Sides.Back(side)))
					{
						report.Errors.Add($"The window at {c} side {side} cannot be there.");
						return;
					}
				}
			}
		}

		/// <summary>
		/// Whether the wall on that side of a floor can have a window in it: two built rooms, a floor on this side and one no
		/// higher on the other, and no door, slanting wall, flight of stairs or other storey's window next to it.
		/// </summary>
		internal static bool CanWindow(DungeonPlan plan, Cell c, int side)
		{
			Cell n = c.Step(side);
			CellState near = plan[c], far = plan[n];
			if (near.Space < 0 || far.Space < 0 || near.Space == far.Space || !plan.Spaces[near.Space].IsRoom || !plan.Spaces[far.Space].IsRoom
				|| plan.FormAt(c) != SpaceForm.Built || plan.FormAt(n) != SpaceForm.Built
				|| near.Use != CellUse.Floor || near.Rise != 0 || far.Use != CellUse.Floor && (far.Use != CellUse.Air || !plan.Under(n, out _)) || far.Rise != 0
				|| plan[c.Up()][side] == EdgeKind.Window || plan[c.Up(-1)][side] == EdgeKind.Window)
			{
				return false;
			}
			int along = (side + 1) & 3;
			for (int k = -1; k <= 1; k++)
			{
				for (int both = 0; both < 2; both++)
				{
					Cell at = (both == 0 ? c : n).Step(along, k);
					CellState s = plan[at];
					int facing = both == 0 ? side : Sides.Back(side);
					// Only this room's own corner may lie beside it: another room's is behind the wall.
					bool own = s.Space == (both == 0 ? near.Space : far.Space);
					if (own && (s.Cut != CellCut.None || s.Use == CellUse.Stair || s.Use == CellUse.StairAir || s.Use == CellUse.Clipped || s.Use == CellUse.Step))
					{
						return false;
					}
					for (int turn = 0; turn < 4; turn++)
					{
						EdgeKind kind = s[turn];
						if ((turn == facing || k == 0) && (kind == EdgeKind.Arch || kind == EdgeKind.Locked || kind == EdgeKind.OneWay || kind == EdgeKind.Secret || kind == EdgeKind.Vista))
						{
							return false;
						}
					}
				}
			}
			foreach (DungeonStair stair in plan.Stairs)
			{
				if (stair.Foot == c || stair.Head == c || stair.Foot == n || stair.Head == n)
				{
					return false;
				}
			}
			return true;
		}

		private static void Kits(DungeonPlan plan, DungeonReport report)
		{
			var used = new HashSet<int>();
			int kits = plan.Settings?.Mix != null && plan.Settings.Mix.Any ? plan.Settings.Mix.Names().Count : 1;
			foreach (DungeonSeam seam in plan.Seams)
			{
				Cell to = seam.Cell.Step(seam.Side);
				DungeonSpace space = plan.SpaceAt(seam.Cell);
				if (space == null || space.IsRoom || plan.SpaceAt(to) != space || plan[seam.Cell].Use != CellUse.Floor || plan[to].Use != CellUse.Floor
					|| plan[seam.Cell][seam.Side] != EdgeKind.Open || !Differ(plan, seam.Cell, to))
				{
					report.Errors.Add($"No kits meet at the seam at {seam.Cell} side {seam.Side}.");
				}
			}
			foreach (Cell c in plan.AllCells())
			{
				if (plan[c].Use == CellUse.Empty)
				{
					continue;
				}
				used.Add(plan.KitAt(c));
				if (plan.KitAt(c) < 0 || plan.KitAt(c) >= kits)
				{
					report.Errors.Add($"The cell at {c} is built from kit {plan.KitAt(c)}, and there are {kits}.");
					return;
				}
				if (plan.OtherKits.ContainsKey(c) && plan.SpaceAt(c).IsRoom)
				{
					report.Errors.Add($"The room at {c} is built from two kits.");
					return;
				}
				// Two kits meet at a wall, at a doorway or at a seam. Nothing covers the joint anywhere else.
				for (int side = 0; side < 2; side++)
				{
					Cell n = c.Step(side);
					if (plan[c][side] == EdgeKind.Open && plan[n].Use != CellUse.Empty && Differ(plan, c, n) && !Seam(plan, c, n, side))
					{
						report.Errors.Add($"Two kits meet at {c} side {side} with no seam between them.");
						return;
					}
				}
			}
			report.KitsUsed = used.Count;
			report.Seams = plan.Seams.Count;
		}

		private static bool Differ(DungeonPlan plan, Cell a, Cell b) => plan.KitAt(a) != plan.KitAt(b) || plan.FormAt(a) != plan.FormAt(b);

		private static bool Seam(DungeonPlan plan, Cell a, Cell b, int side)
		{
			foreach (DungeonSeam seam in plan.Seams)
			{
				if (seam.Cell == a && seam.Side == side || seam.Cell == b && seam.Side == Sides.Back(side))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Open ground is a tall room with its own air over every bit of it and nothing above that, nor on the edge of its cliffs.</summary>
		private static void Skies(DungeonPlan plan, DungeonReport report)
		{
			foreach (DungeonSpace space in plan.Spaces)
			{
				report.Caves += space.Form == SpaceForm.Cave ? 1 : 0;
				if (space.Form != SpaceForm.Open)
				{
					continue;
				}
				report.OpenSpaces++;
				string problem = Sky(plan, space);
				if (problem != null)
				{
					report.Errors.Add($"The open ground of {space.Label ?? "space " + space.Id} {problem}.");
				}
			}
			foreach (DungeonVista vista in plan.Vistas)
			{
				if (plan.Spaces[vista.Space].Form == SpaceForm.Open)
				{
					report.Errors.Add($"The open ground at {vista.Cells[0]} has a view cut in a wall.");
				}
			}
		}

		private static string Sky(DungeonPlan plan, DungeonSpace space)
		{
			if (!space.IsRoom || space.Height < 2)
			{
				return "is not a tall room";
			}
			foreach (Cell floor in space.Floors)
			{
				for (int y = floor.Y + 1; y < plan.SizeY; y++)
				{
					var c = new Cell(floor.X, y, floor.Z);
					bool cliff = y < space.Level + space.Height;
					// A bridge or a wall walk of its own may cross it.
					if (cliff ? plan[c].Space != space.Id || plan[c].Use != CellUse.Air && space.Preset == null : plan[c].Use != CellUse.Empty)
					{
						return $"has something over it at {c}";
					}
					for (int side = 0; side < 4 && !cliff; side++)
					{
						if (plan[c.Step(side)].Use != CellUse.Empty)
						{
							return $"has something on the edge of its cliffs at {c.Step(side)}";
						}
					}
				}
			}
			return null;
		}
	}
}
