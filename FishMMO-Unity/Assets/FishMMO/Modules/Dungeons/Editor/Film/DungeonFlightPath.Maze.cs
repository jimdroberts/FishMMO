#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	// Through a labyrinth: seen from above first, then down into one of its open places, and from there between its walls, by
	// the place in the middle, to the way on.
	public static partial class DungeonFlightPath
	{
		/// <summary>How fast it goes between the walls of a labyrinth, metres a second: there is a corner every few steps.</summary>
		private const float MazeSpeed = 6.5f;

		/// <summary>The most cells it goes in a labyrinth before the place in the middle.</summary>
		private const int MostTurnings = 16;

		/// <summary>How far ahead one looks between its walls, metres: round the next corner before one is there.</summary>
		private const float MazeSight = 7f;

		/// <summary>The cells one walks through a labyrinth, from an open place where there is room to come down into it, by its middle, to the way on; null for a hall that is none.</summary>
		public static List<Cell> Turnings(DungeonPlan plan, TourHall hall)
		{
			if (hall.Design != null && hall.Design.Monument != MonumentKind.None)
			{
				return Indoors(plan, hall);
			}
			if (hall.Design == null || hall.Design.Walk != AreaWalk.Labyrinth)
			{
				return null;
			}
			// From the highest of its floors that has a place to come down to from which one gets out.
			List<int> storeys = Storeys(hall.Space);
			for (int i = storeys.Count - 1; i >= 0; i--)
			{
				List<Cell> way = Turnings(plan, hall, storeys[i], true) ?? Turnings(plan, hall, storeys[i], false);
				if (way != null)
				{
					return way;
				}
			}
			return null;
		}

		/// <param name="wide">Whether there must be floor all round the first cell, or only on its four sides.</param>
		private static List<Cell> Turnings(DungeonPlan plan, TourHall hall, int storey, bool wide)
		{
			var floor = new HashSet<Cell>();
			Vector2 middle = Vector2.zero;
			foreach (Cell cell in hall.Space.Floors)
			{
				if (cell.Y == storey && floor.Add(cell))
				{
					middle += new Vector2(cell.X, cell.Z);
				}
			}
			middle /= Mathf.Max(1, floor.Count);
			var broad = new List<Cell>();
			foreach (Cell cell in hall.Space.Floors)
			{
				if (cell.Y == storey && (wide ? Broad(floor, cell) : Free(floor, cell)))
				{
					broad.Add(cell);
				}
			}
			var walk = new DungeonWalk(plan);
			var means = new DungeonWalk.Means { Keys = -1, OneWaysOpen = true };
			broad.Sort((a, b) =>
			{
				float farA = (new Vector2(a.X, a.Z) - middle).sqrMagnitude, farB = (new Vector2(b.X, b.Z) - middle).sqrMagnitude;
				return farA != farB ? farA.CompareTo(farB) : a.Z != b.Z ? a.Z.CompareTo(b.Z) : a.X.CompareTo(b.X);
			});
			foreach (Cell centre in broad)
			{
				List<Cell> on = walk.Way(centre, hall.Out, means, hall.Space.Id);
				if (on == null || on.Count < 2)
				{
					continue;
				}
				// The longest way there that goes over none of what comes after it.
				var after = new HashSet<Cell>(on);
				List<Cell> best = null;
				foreach (Cell first in broad)
				{
					List<Cell> way = first == centre || after.Contains(first) ? null : walk.Way(first, centre, means, hall.Space.Id);
					if (way == null || way.Count > MostTurnings || best != null && way.Count <= best.Count || way.Exists(cell => cell.Y != storey))
					{
						continue;
					}
					int twice = 0;
					foreach (Cell cell in way)
					{
						twice += after.Contains(cell) ? 1 : 0;
					}
					best = twice <= 3 ? way : best;
				}
				if (best == null)
				{
					return on;
				}
				best.AddRange(on.GetRange(1, on.Count - 1));
				return best;
			}
			return null;
		}

		/// <summary>The storey of a labyrinth's highest floor, the one that lies open: those under it have about as much floor, the walks over it far less.</summary>
		private static int Storey(DungeonSpace space)
		{
			List<int> storeys = Storeys(space);
			return storeys[storeys.Count - 1];
		}

		/// <summary>The storeys of a labyrinth's floors, the lowest first. What is as wide high over them is a gallery and none of them.</summary>
		private static List<int> Storeys(DungeonSpace space)
		{
			const int Highest = 9;
			var count = new SortedDictionary<int, int>();
			int lowest = int.MaxValue;
			foreach (Cell cell in space.Floors)
			{
				count.TryGetValue(cell.Y, out int many);
				count[cell.Y] = many + 1;
				lowest = Mathf.Min(lowest, cell.Y);
			}
			int most = 0;
			foreach (KeyValuePair<int, int> each in count)
			{
				most = each.Key <= lowest + Highest ? Mathf.Max(most, each.Value) : most;
			}
			var storeys = new List<int>();
			foreach (KeyValuePair<int, int> each in count)
			{
				if (each.Key <= lowest + Highest && each.Value * 2 > most)
				{
					storeys.Add(each.Key);
				}
			}
			return storeys;
		}

		/// <summary>The middle of the pit through all of a labyrinth's floors, as high as one looks down into it from; null where there is none.</summary>
		private static Vector3? Heart(DungeonPlan plan, DungeonSpace space)
		{
			int top = Storey(space);
			Vector3 sum = Vector3.zero;
			int many = 0;
			for (int z = space.MinZ; z < space.MinZ + space.SizeZ; z++)
			{
				for (int x = space.MinX; x < space.MinX + space.SizeX; x++)
				{
					int down = 0;
					while (top - down >= space.Level && Open(new Cell(x, top - down, z)))
					{
						down++;
					}
					if (down >= 5)
					{
						sum += new Vector3(x + 0.5f, 0f, z + 0.5f) * DungeonPlan.CellSize;
						many++;
					}
				}
			}
			return many > 0 ? sum / many + Vector3.up * ((top + 3.5f) * DungeonPlan.StoreyHeight) : (Vector3?)null;

			bool Open(Cell c) => plan.Inside(c) && plan[c].Space == space.Id && plan[c].Use == CellUse.Air;
		}

		/// <summary>Whether there is floor on all four sides of a cell.</summary>
		private static bool Free(HashSet<Cell> floor, Cell cell) => floor.Contains(cell.Step(0)) && floor.Contains(cell.Step(1)) && floor.Contains(cell.Step(2)) && floor.Contains(cell.Step(3));

		/// <summary>Whether there is floor all round a cell, so that something can come down there.</summary>
		private static bool Broad(HashSet<Cell> floor, Cell cell)
		{
			for (int z = -1; z <= 1; z++)
			{
				for (int x = -1; x <= 1; x++)
				{
					if (!floor.Contains(new Cell(cell.X + x, cell.Y, cell.Z + z)))
					{
						return false;
					}
				}
			}
			return true;
		}
	}
}
#endif
