using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What a creature of some size can do in the space it is put in.</summary>
	public enum DungeonStay
	{
		/// <summary>It fits, and can go on to other spaces.</summary>
		Roams,
		/// <summary>It fits, and no way out is large enough for it.</summary>
		KeptIn,
		/// <summary>There is nowhere in the space it could stand.</summary>
		TooBig,
	}

	/// <summary>
	/// Whether bodies of any size fit a plan. Heights and widths are the creature's own, in metres; the scale is how much larger
	/// the dungeon is built (<see cref="DungeonScale.Of"/>). A width of 0 is worked out from the height. A tenth is always left
	/// to spare.
	/// </summary>
	public static class DungeonBodies
	{
		/// <summary>What a creature can do in a space.</summary>
		public static DungeonStay Check(DungeonPlan plan, DungeonSpace space, float height, float width, float scale)
		{
			return !Fits(plan, space, height, width, scale, out _) ? DungeonStay.TooBig : Leaves(plan, space, height, width, scale) ? DungeonStay.Roams : DungeonStay.KeptIn;
		}

		/// <summary>How high it is over a floor cell, metres, up to the beams: without end under the open sky.</summary>
		public static float Ceiling(DungeonPlan plan, Cell c, float scale)
		{
			int storeys = StoreysOver(plan, c);
			return storeys == int.MaxValue ? float.PositiveInfinity : Math.Max(0, storeys * DungeonScale.Storey - DungeonScale.Overhead) / 1000f * scale;
		}

		/// <summary>Whether a body can stand in the middle of a cell, touching no wall, drop or ceiling.</summary>
		public static bool Stands(DungeonPlan plan, Cell c, float height, float width, float scale)
		{
			int space = plan[c].Space, rise = plan[c].Rise, storeys = DungeonScale.Storeys(height, scale), beyond = DungeonScale.Beyond(height, width, scale);
			for (int z = -beyond; z <= beyond; z++)
			{
				for (int x = -beyond; x <= beyond; x++)
				{
					var n = new Cell(c.X + x, c.Y, c.Z + z);
					if (!Clear(plan, n, space, storeys) || plan[n].Rise != rise || beyond > 0 && plan[n].Cut != CellCut.None || Taken(plan, n))
					{
						return false;
					}
				}
			}
			return true;
		}

		/// <summary>Whether a body fits a space, and where: the place nearest the space's middle.</summary>
		public static bool Fits(DungeonPlan plan, DungeonSpace space, float height, float width, float scale, out Cell at)
		{
			at = default;
			int x = space.MinX * 2 + space.SizeX - 1, z = space.MinZ * 2 + space.SizeZ - 1, best = int.MaxValue;
			foreach (Cell c in space.Floors)
			{
				int dx = c.X * 2 - x, dz = c.Z * 2 - z, far = dx * dx + dz * dz + (c.Y - space.Level) * 400;
				if (far < best && Stands(plan, c, height, width, scale))
				{
					best = far;
					at = c;
				}
			}
			return best < int.MaxValue;
		}

		/// <summary>Whether a body can go out of a floor cell by one of its sides.</summary>
		public static bool Passes(DungeonPlan plan, Cell c, int side, float height, float width, float scale)
		{
			if (!plan.Over(c, side, out Cell n))
			{
				return false;
			}
			EdgeKind kind = plan.Way(c, side);
			return kind == EdgeKind.Open && plan[n].Space == plan[c].Space && plan.SpaceAt(c).IsRoom || DungeonScale.Passes(kind, height, width, scale);
		}

		/// <summary>Whether any opening of a space is large enough for a body. Whether a door in it is locked is not asked.</summary>
		public static bool Leaves(DungeonPlan plan, DungeonSpace space, float height, float width, float scale)
		{
			return AddNext(plan, space, height, width, scale, new List<int>());
		}

		/// <summary>Every space a body can come to from one, that one first.</summary>
		public static List<int> Roams(DungeonPlan plan, DungeonSpace space, float height, float width, float scale)
		{
			var found = new List<int> { space.Id };
			for (int i = 0; i < found.Count; i++)
			{
				AddNext(plan, plan.Spaces[found[i]], height, width, scale, found);
			}
			return found;
		}

		/// <summary>Adds the spaces beside one that a body can come to and that are not in the list yet; false when there are none.</summary>
		private static bool AddNext(DungeonPlan plan, DungeonSpace space, float height, float width, float scale, List<int> found)
		{
			int before = found.Count;
			foreach (Cell c in space.Floors)
			{
				for (int side = 0; side < 4; side++)
				{
					int other = plan[c.Step(side)].Space;
					if (other >= 0 && other != space.Id && !found.Contains(other) && Passes(plan, c, side, height, width, scale))
					{
						found.Add(other);
					}
				}
			}
			return found.Count > before;
		}

		/// <summary>
		/// How many cells across a space is, both ways at once, round the best of its floor cells and with so many storeys clear
		/// over them: what a boss has to turn in.
		/// </summary>
		/// <param name="without">A cell to leave out, as if it were rock.</param>
		public static int Across(DungeonPlan plan, DungeonSpace space, int storeys, Cell? without = null)
		{
			int best = 0;
			bool Free(Cell c) => c != without && Clear(plan, c, space.Id, storeys) && plan[c].Cut == CellCut.None && !Taken(plan, c);
			int Run(Cell c, int side)
			{
				int run = 0;
				for (Cell n = c.Step(side); Free(n) && plan[n].Rise == plan[c].Rise; n = n.Step(side))
				{
					run++;
				}
				return run;
			}
			foreach (Cell c in space.Floors)
			{
				if (Free(c))
				{
					best = Math.Max(best, Math.Min(1 + Run(c, 0) + Run(c, 2), 1 + Run(c, 1) + Run(c, 3)));
				}
			}
			return best;
		}

		private static bool Clear(DungeonPlan plan, Cell c, int space, int storeys)
		{
			if (plan[c].Space != space || plan[c].Use != CellUse.Floor)
			{
				return false;
			}
			// A raised floor has that much less over it: it needs a storey more.
			int over = StoreysOver(plan, c);
			return over == int.MaxValue || over - (plan[c].Rise > 0 ? 1 : 0) >= storeys;
		}

		/// <summary>Whether a statue or the like stands in a cell.</summary>
		private static bool Taken(DungeonPlan plan, Cell c)
		{
			foreach (DungeonLandmark landmark in plan.Landmarks)
			{
				if (landmark.Cell == c)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>How many storeys of its own space a floor cell has over it, its own counted; without end in the open.</summary>
		private static int StoreysOver(DungeonPlan plan, Cell c)
		{
			DungeonSpace space = plan.SpaceAt(c);
			if (space == null)
			{
				return 0;
			}
			if (space.Form == SpaceForm.Open)
			{
				return int.MaxValue;
			}
			int storeys = 1;
			while (plan[c.Up(storeys)].Space == space.Id && plan[c.Up(storeys)].Use == CellUse.Air)
			{
				storeys++;
			}
			return storeys;
		}
	}
}
