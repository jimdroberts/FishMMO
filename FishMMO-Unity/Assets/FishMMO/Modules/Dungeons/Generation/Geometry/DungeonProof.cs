using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Whether a dungeon can be finished as it was built. <see cref="DungeonValidator"/> proves the plan; this proves that
	/// what the plan promises was really put down: a seal for every lock where a player comes to it before the door, a lever for
	/// every barred door, one boss, a place to arrive and a way out.
	/// </summary>
	public static class DungeonProof
	{
		/// <summary>What is missing or out of reach, in plain words; empty for a dungeon that can be finished.</summary>
		public static List<string> Check(DungeonBuild build) => Check(build.Plan, build.Marks, build.Leaves);

		public static List<string> Check(DungeonPlan plan, IReadOnlyList<DungeonMark> marks, IReadOnlyList<DungeonLeaf> leaves)
		{
			var problems = new List<string>();
			if (plan.StartSpace < 0 || plan.BossSpace < 0)
			{
				problems.Add("There is no start or no boss room.");
				return problems;
			}
			int starts = 0, bosses = 0;
			foreach (DungeonSpace space in plan.Spaces)
			{
				starts += space.Role == RoomRole.Start ? 1 : 0;
				bosses += space.Role == RoomRole.Boss ? 1 : 0;
			}
			if (starts != 1)
			{
				problems.Add($"There are {starts} entrance rooms instead of one.");
			}
			if (bosses != 1)
			{
				problems.Add($"There are {bosses} boss rooms instead of one.");
			}
			List<DungeonMark> arrivals = Of(marks, DungeonMarkKind.Arrive), boss = Of(marks, DungeonMarkKind.Boss), ways = Of(marks, DungeonMarkKind.WayOut), seals = Of(marks, DungeonMarkKind.Key), levers = Of(marks, DungeonMarkKind.Lever);
			if (arrivals.Count == 0 || arrivals.Exists(m => m.Space != plan.StartSpace))
			{
				problems.Add(arrivals.Count == 0 ? "Nobody can arrive: the entrance has no arrival place." : "An arrival place is outside the entrance room.");
			}
			if (boss.Count != 1 || boss[0].Space != plan.BossSpace)
			{
				problems.Add(boss.Count == 1 ? "The boss stands outside the boss room." : $"There are {boss.Count} bosses instead of one.");
			}
			if (ways.Count == 0)
			{
				problems.Add("There is no way out.");
			}
			Doors(plan, seals, levers, leaves, problems);
			Reach(plan, boss, ways, seals, levers, problems);
			return problems;
		}

		/// <summary>How far a boss may be kept off the walls by what stands along them, plan metres.</summary>
		private const float Lined = 1.6f;

		/// <summary>Whether a boss of a dungeon that asks for one walks over a cell of its room, however it turns: nothing may lie there.</summary>
		internal static bool Trodden(DungeonPlan plan, Cell c)
		{
			float tall = plan.Settings != null ? plan.Settings.BossFits : 0f;
			float scale = DungeonScale.Of(plan.Settings);
			return tall > 0f && plan[c].Space == plan.BossSpace && DungeonBodies.Stands(plan, c, tall, DungeonScale.WidthOf(tall) + Lined * 2f * scale, scale);
		}

		/// <summary>
		/// Whether a boss larger than the doors (<see cref="DungeonSettings.BossFits"/>) can stand where it waits and move about
		/// its whole room among everything solid there. Null when it can, or for a boss of the usual size.
		/// </summary>
		/// <param name="solid">The dungeon joined from its pieces; the solid parts are enough.</param>
		public static string Boss(DungeonBuild build, DungeonMesh solid)
		{
			DungeonPlan plan = build.Plan;
			float tall = plan.Settings != null ? plan.Settings.BossFits : 0f;
			int at = build.Marks.FindIndex(m => m.Kind == DungeonMarkKind.Boss);
			if (tall <= 0f || at < 0 || plan.BossSpace < 0)
			{
				return null;
			}
			float scale = DungeonScale.Of(plan.Settings), wide = DungeonScale.WidthOf(tall);
			DungeonSpace room = plan.Spaces[plan.BossSpace];
			if (!DungeonBodies.Fits(plan, room, tall, wide, scale, out _))
			{
				// The plan had no room for it and has said so.
				return null;
			}
			Vector3 from = build.Marks[at].Position;
			// The level it stands on, as far as that goes: a body this large does not climb the short flights between tiers.
			var cells = new List<Cell> { Around(plan, from)[0] };
			for (int i = 0; i < cells.Count; i++)
			{
				for (int side = 0; side < 4; side++)
				{
					Cell n = cells[i].Step(side);
					if (plan[cells[i]][side] == EdgeKind.Open && plan[n].Use == CellUse.Floor && plan[n].Rise == plan[cells[i]].Rise && Trodden(plan, n) && !cells.Contains(n))
					{
						cells.Add(n);
					}
				}
			}
			string stuck = new DungeonFooting(solid, wide * 0.5f / scale, tall / scale, DungeonFooting.StepHeight / scale).Roam(plan, from, cells);
			return stuck == null ? null : "The boss cannot move about its room. " + stuck;
		}

		private static List<DungeonMark> Of(IReadOnlyList<DungeonMark> marks, DungeonMarkKind kind)
		{
			var found = new List<DungeonMark>();
			foreach (DungeonMark mark in marks)
			{
				if (mark.Kind == kind)
				{
					found.Add(mark);
				}
			}
			return found;
		}

		/// <summary>That doors, leaves, seals and levers belong together one to one.</summary>
		private static void Doors(DungeonPlan plan, List<DungeonMark> seals, List<DungeonMark> levers, IReadOnlyList<DungeonLeaf> leaves, List<string> problems)
		{
			for (int i = 0; i < plan.Doors.Count; i++)
			{
				DungeonDoor door = plan.Doors[i];
				if (door.Kind == EdgeKind.Arch)
				{
					continue;
				}
				int hung = 0;
				foreach (DungeonLeaf leaf in leaves)
				{
					hung += leaf.Door == door ? 1 : 0;
				}
				if (hung != 1)
				{
					problems.Add($"The {door.Kind} door at {door.From} has {hung} leaves instead of one.");
				}
				if (door.Kind == EdgeKind.Locked)
				{
					int count = seals.FindAll(m => m.Index == door.Lock).Count;
					if (count != 1)
					{
						problems.Add($"Lock {door.Lock + 1} at {door.From} has {count} seals instead of one.");
					}
				}
				else if (door.Kind == EdgeKind.OneWay)
				{
					List<DungeonMark> mine = levers.FindAll(m => m.Index == i);
					if (mine.Count != 1)
					{
						problems.Add($"The barred door at {door.From} has {mine.Count} levers instead of one.");
					}
					else if (!Around(plan, mine[0].Position).Contains(door.From))
					{
						problems.Add($"The lever of the barred door at {door.From} is not on the side it opens from.");
					}
				}
			}
			foreach (DungeonMark seal in seals)
			{
				if (!plan.Doors.Exists(d => d.Kind == EdgeKind.Locked && d.Lock == seal.Index))
				{
					problems.Add($"Seal {seal.Index + 1} has no door to open.");
				}
				foreach (DungeonTrap trap in plan.Traps)
				{
					Bounds zone = DungeonTraps.Zone(trap, DungeonShapes.Ground(plan, trap.Cell));
					if (Mathf.Abs(seal.Position.x - zone.center.x) < zone.extents.x && Mathf.Abs(seal.Position.z - zone.center.z) < zone.extents.z && seal.Position.y >= zone.min.y - 0.1f && seal.Position.y < zone.min.y + DungeonPlan.StoreyHeight)
					{
						problems.Add($"Seal {seal.Index + 1} is inside the trap at {trap.Cell}.");
					}
				}
			}
			foreach (DungeonMark lever in levers)
			{
				if (lever.Index < 0 || lever.Index >= plan.Doors.Count || plan.Doors[lever.Index].Kind != EdgeKind.OneWay)
				{
					problems.Add($"Lever {lever.Index + 1} has no door to open.");
				}
			}
		}

		/// <summary>Walks as a player with nothing in hand: only seals come to open their doors, so none can lie behind its own.</summary>
		private static void Reach(DungeonPlan plan, List<DungeonMark> boss, List<DungeonMark> ways, List<DungeonMark> seals, List<DungeonMark> levers, List<string> problems)
		{
			var walk = new DungeonWalk(plan);
			Cell start = walk.StandIn(plan.Spaces[plan.StartSpace]);
			var means = new DungeonWalk.Means { Holes = true };
			HashSet<Cell> reached;
			// What lies on a statue or an altar is taken from beside it.
			bool Touches(DungeonMark mark, HashSet<Cell> cells) => Around(plan, mark.Position).Exists(c => cells.Contains(c) || walk.IsBlocked(c) && Beside(plan, c, cells));
			while (true)
			{
				reached = walk.Reach(start, means);
				int keys = means.Keys;
				foreach (DungeonMark seal in seals)
				{
					keys |= Touches(seal, reached) ? 1 << seal.Index : 0;
				}
				if (keys == means.Keys)
				{
					break;
				}
				means.Keys = keys;
			}
			foreach (DungeonMark seal in seals)
			{
				if (!Touches(seal, reached))
				{
					problems.Add($"Seal {seal.Index + 1} cannot be reached without passing its own door.");
				}
			}
			if (boss.Count == 1 && !Touches(boss[0], reached))
			{
				problems.Add("The boss cannot be reached.");
			}
			if (ways.Count > 0 && !ways.Exists(m => Touches(m, reached)))
			{
				problems.Add("No way out can be reached.");
			}
			// Behind a false wall is fair for a short cut.
			means.Secrets = true;
			reached = walk.Reach(start, means);
			foreach (DungeonMark lever in levers)
			{
				if (!Touches(lever, reached))
				{
					problems.Add($"Lever {lever.Index + 1} cannot be reached.");
				}
			}
		}

		private static bool Beside(DungeonPlan plan, Cell c, HashSet<Cell> reached)
		{
			for (int side = 0; side < 4; side++)
			{
				if (plan[c][side] == EdgeKind.Open && plan[c.Step(side)].Rise == plan[c].Rise && reached.Contains(c.Step(side)))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>The cells a place is in: up to four, for one where cells meet. A place in the air over a floor is on that floor.</summary>
		private static List<Cell> Around(DungeonPlan plan, Vector3 at)
		{
			var cells = new List<Cell>(4);
			for (int k = 0; k < 4; k++)
			{
				var c = new Cell(Mathf.FloorToInt((at.x + ((k & 1) == 0 ? -0.05f : 0.05f)) / DungeonPlan.CellSize), Mathf.FloorToInt((at.y + 0.1f) / DungeonPlan.StoreyHeight), Mathf.FloorToInt((at.z + (k < 2 ? -0.05f : 0.05f)) / DungeonPlan.CellSize));
				if (plan[c].Use == CellUse.Air && plan.Under(c, out Cell floor))
				{
					c = floor;
				}
				if (!cells.Contains(c))
				{
					cells.Add(c);
				}
			}
			return cells;
		}
	}
}
