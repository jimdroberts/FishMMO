#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// Through a building that stands in a great area: once round it from outside, then in by one of its doors, through the largest
	// of its halls one gets to, and on to the way out.
	public static partial class DungeonFlightPath
	{
		/// <summary>The most cells from the door of a building to the hall that is shown.</summary>
		private const int MostIndoors = 46;

		/// <summary>How many doors and how many halls are tried with one another.</summary>
		private const int DoorsTried = 60, HallsTried = 24;

		/// <summary>The cells one walks through a building, from before a door of it by its best hall to the way on; null for a hall without one, or where no such way is worth it.</summary>
		private static List<Cell> Indoors(DungeonPlan plan, TourHall hall)
		{
			AreaSurface area = AreaSurface.Of(plan).Find(each => each.Space == hall.Space);
			if (area == null)
			{
				return null;
			}
			int id = hall.Space.Id;
			bool Own(Cell c) => plan.Inside(c) && plan[c].Space == id && plan[c].Use != CellUse.Empty;
			bool Under(Cell c)
			{
				for (Cell up = c.Up(); ; up = up.Up())
				{
					if (!Own(up))
					{
						return up.Y <= area.Roof(up.X, up.Z);
					}
					if (plan[up].Use != CellUse.Air)
					{
						return true;
					}
				}
			}
			int High(Cell c)
			{
				int high = 1;
				while (high < 6 && Own(c.Up(high)) && plan[c.Up(high)].Use == CellUse.Air)
				{
					high++;
				}
				return high;
			}
			var within = new HashSet<Cell>();
			var without = new List<Cell>();
			foreach (Cell cell in hall.Space.Floors)
			{
				if (!plan[cell].Made)
				{
					continue;
				}
				if (Under(cell))
				{
					within.Add(cell);
				}
				else
				{
					without.Add(cell);
				}
			}
			// How much room there is round a floor, and over it.
			var worth = new List<(int worth, Cell cell)>();
			foreach (Cell cell in within)
			{
				int round = 0;
				for (int z = -3; z <= 3; z++)
				{
					for (int x = -3; x <= 3; x++)
					{
						round += within.Contains(new Cell(cell.X + x, cell.Y, cell.Z + z)) ? 1 : 0;
					}
				}
				if (round >= 12 && Free(within, cell))
				{
					worth.Add((round + High(cell) * 8, cell));
				}
			}
			int Order(Cell a, Cell b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X);
			worth.Sort((a, b) => a.worth != b.worth ? b.worth.CompareTo(a.worth) : Order(a.cell, b.cell));
			var halls = new List<(int worth, Cell cell)>();
			foreach ((int worth, Cell cell) one in worth)
			{
				if (halls.Count < HallsTried && !halls.Exists(other => other.cell.Y == one.cell.Y && Mathf.Abs(other.cell.X - one.cell.X) + Mathf.Abs(other.cell.Z - one.cell.Z) < 6))
				{
					halls.Add(one);
				}
			}
			var walk = new DungeonWalk(plan);
			var means = new DungeonWalk.Means { Keys = -1, OneWaysOpen = true };
			var outside = new HashSet<Cell>(without);
			List<Cell> best = null;
			float most = float.MinValue;
			foreach ((int room, Cell middle) in halls)
			{
				List<Cell> on = walk.Way(middle, hall.Out, means, id);
				if (on == null || on.Count < 2)
				{
					continue;
				}
				var after = new HashSet<Cell>(on);
				// Where one could stand before a door, the nearest first.
				without.Sort((a, b) =>
				{
					int farA = Mathf.Abs(a.X - middle.X) + Mathf.Abs(a.Z - middle.Z) + 4 * Mathf.Abs(a.Y - middle.Y), farB = Mathf.Abs(b.X - middle.X) + Mathf.Abs(b.Z - middle.Z) + 4 * Mathf.Abs(b.Y - middle.Y);
					return farA != farB ? farA.CompareTo(farB) : Order(a, b);
				});
				int tried = 0;
				foreach (Cell first in without)
				{
					if (!Free(outside, first) || after.Contains(first))
					{
						continue;
					}
					if (++tried > DoorsTried)
					{
						break;
					}
					List<Cell> way = walk.Way(first, middle, means, id);
					if (way == null || way.Count < 5 || way.Count > MostIndoors)
					{
						continue;
					}
					int twice = 0, inside = 0;
					foreach (Cell cell in way)
					{
						twice += after.Contains(cell) ? 1 : 0;
						inside += within.Contains(cell) ? 1 : 0;
					}
					foreach (Cell cell in on)
					{
						inside += within.Contains(cell) ? 1 : 0;
					}
					float value = room * 1.4f + Mathf.Min(inside, 40) * 0.8f - (way.Count + on.Count) * 0.8f - Mathf.Max(0, twice - 2) * 6f;
					if (value > most)
					{
						most = value;
						best = way;
						best.AddRange(on.GetRange(1, on.Count - 1));
					}
				}
			}
			return best;
		}
	}
}
#endif
