using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What lies at the bottom of one great area of a plan, and where: worked out from the plan alone, so that the server's
	/// idea of where one falls to one's death, a browser's lava and the light of both are the same place.
	/// </summary>
	public sealed class AreaSurface
	{
		public readonly DungeonPlan Plan;
		public readonly DungeonSpace Space;
		public readonly AreaDesign Design;
		/// <summary>The columns it spans: the first of them, and how many there are each way.</summary>
		public readonly int FromX, FromZ, CountX, CountZ;
		/// <summary>The lowest storey, and the height of the surface, in the plan's metres.</summary>
		public readonly int Bottom;
		/// <summary>The highest storey it has anywhere.</summary>
		public readonly int Top;
		public readonly float Height;
		private readonly bool[] open;
		private readonly sbyte[] roof;
		private HashSet<Cell> lost;

		private AreaSurface(DungeonPlan plan, DungeonSpace space, AreaDesign design)
		{
			Plan = plan;
			Space = space;
			Design = design;
			int minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue, maxX = -1, maxZ = -1;
			foreach (Cell c in plan.AllCells())
			{
				CellState s = plan[c];
				if (s.Space != space.Id || s.Use == CellUse.Empty)
				{
					continue;
				}
				minX = System.Math.Min(minX, c.X);
				minY = System.Math.Min(minY, c.Y);
				minZ = System.Math.Min(minZ, c.Z);
				maxX = System.Math.Max(maxX, c.X);
				maxZ = System.Math.Max(maxZ, c.Z);
			}
			FromX = maxX < 0 ? 0 : minX;
			FromZ = maxX < 0 ? 0 : minZ;
			CountX = maxX < 0 ? 0 : maxX - minX + 1;
			CountZ = maxX < 0 ? 0 : maxZ - minZ + 1;
			Bottom = maxX < 0 ? 0 : minY;
			Height = Bottom * DungeonPlan.StoreyHeight + design.Surface;
			open = new bool[CountX * CountZ];
			roof = new sbyte[CountX * CountZ];
			for (int i = 0; i < roof.Length; i++)
			{
				var c = new Cell(FromX + i % CountX, Bottom, FromZ + i / CountX);
				roof[i] = -1;
				for (int y = plan.SizeY - 1; y >= Bottom && roof[i] < 0; y--)
				{
					var at = new Cell(c.X, y, c.Z);
					roof[i] = plan[at].Space == space.Id && plan[at].Use != CellUse.Empty ? (sbyte)y : (sbyte)-1;
				}
				Top = System.Math.Max(Top, roof[i]);
				CellState low = plan[c];
				open[i] = low.Space == space.Id && (design.Deadly ? low.Use == CellUse.Air : low.Use != CellUse.Empty);
			}
		}

		/// <summary>Of every great area of a plan.</summary>
		public static List<AreaSurface> Of(DungeonPlan plan) => Of(plan, false);

		/// <summary>Of every space of a plan that things stand in and that has an air of its own: its great areas, and the rooms of bosses and champions.</summary>
		public static List<AreaSurface> Furnished(DungeonPlan plan) => Of(plan, true);

		private static List<AreaSurface> Of(DungeonPlan plan, bool rooms)
		{
			var made = new List<AreaSurface>();
			foreach (DungeonSpace space in plan.Spaces)
			{
				AreaDesign design = rooms ? AreaDesign.Of(plan, space) : AreaDesign.OfPreset(space.Preset);
				if (design != null)
				{
					made.Add(new AreaSurface(plan, space, design));
				}
			}
			return made;
		}

		private int At(int x, int z) => x >= FromX && z >= FromZ && x < FromX + CountX && z < FromZ + CountZ ? (z - FromZ) * CountX + x - FromX : -1;

		/// <summary>Whether the surface lies bare in a column, with nothing of the area standing in it.</summary>
		public bool Open(int x, int z) => At(x, z) is int i && i >= 0 && open[i];

		/// <summary>
		/// Whether a cell is air right over rock: the hollow is narrower below, and a shelf of its wall stands out there. The plan
		/// has no floor on it, for no way leads there.
		/// </summary>
		public static bool IsShelf(DungeonPlan plan, Cell c)
		{
			CellState s = plan[c];
			if (s.Use != CellUse.Air)
			{
				return false;
			}
			CellState low = plan[c.Up(-1)];
			return low.Use == CellUse.Empty || low.Space != s.Space;
		}

		/// <summary>Whether whoever lands in a cell has landed on a shelf with no way back to anywhere one walks.</summary>
		public bool IsLost(Cell c) => (lost ??= Lost()).Contains(c);

		private HashSet<Cell> Lost()
		{
			var shelves = new HashSet<Cell>();
			var known = new Queue<Cell>();
			foreach (Cell c in Plan.AllCells())
			{
				if (Plan[c].Space == Space.Id && c.Y > Bottom && IsShelf(Plan, c))
				{
					shelves.Add(c);
				}
			}
			bool Leads(Cell c)
			{
				for (int side = 0; side < 4; side++)
				{
					Cell to = c.Step(side);
					CellState s = Plan[to];
					if (Plan[c][side] == EdgeKind.Wall || Plan[c][side] == EdgeKind.Window || Plan[c][side] == EdgeKind.Vista || s.Use == CellUse.Empty)
					{
						continue;
					}
					// Up a step no higher than one jumps, or down onto a floor or another shelf that leads on.
					if (DungeonPlan.IsFloor(s.Use) ? s.Rise <= 1 : s.Use != CellUse.Air || Plan.Under(to, out _))
					{
						return true;
					}
					while (Plan[to].Use == CellUse.Air && !IsShelf(Plan, to))
					{
						to = to.Up(-1);
					}
					if (to.Y > Bottom && Plan[to].Space == Space.Id && Plan[to].Use == CellUse.Air && !shelves.Contains(to))
					{
						return true;
					}
				}
				return false;
			}
			// What leads on is taken out of them, and then whatever leads there.
			for (bool found = true; found;)
			{
				found = false;
				foreach (Cell c in shelves)
				{
					if (Leads(c))
					{
						known.Enqueue(c);
					}
				}
				while (known.Count > 0)
				{
					found |= shelves.Remove(known.Dequeue());
				}
			}
			return shelves;
		}

		/// <summary>The highest storey of the area in a column, or -1.</summary>
		public int Roof(int x, int z) => At(x, z) is int i && i >= 0 ? roof[i] : -1;

		/// <summary>How far a place on the surface is from the nearest column where something stands, up to two columns, as a share of that.</summary>
		public float Shore(float x, float z)
		{
			int cx = Mathf.FloorToInt(x / DungeonPlan.CellSize), cz = Mathf.FloorToInt(z / DungeonPlan.CellSize);
			float least = 4f * DungeonPlan.CellSize * DungeonPlan.CellSize;
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -2; i <= 2; i++)
				{
					if (Open(cx + i, cz + j))
					{
						continue;
					}
					float ox = Mathf.Max(0f, Mathf.Max((cx + i) * DungeonPlan.CellSize - x, x - (cx + i + 1) * DungeonPlan.CellSize));
					float oz = Mathf.Max(0f, Mathf.Max((cz + j) * DungeonPlan.CellSize - z, z - (cz + j + 1) * DungeonPlan.CellSize));
					least = Mathf.Min(least, ox * ox + oz * oz);
				}
			}
			return Mathf.Sqrt(least) / (2f * DungeonPlan.CellSize);
		}

		/// <summary>
		/// Adds the light of all that is seen to shine in it: what lies below, if that glows, and what stands in it. There is no
		/// light without something that gives it.
		/// </summary>
		public void Glows(List<DungeonFlame> into)
		{
			if (Design.BelowShines && Design.Air.Under.maxColorComponent > 0f)
			{
				Spread(into, 3, Design.Air.Under, Design.Air.UnderReach);
			}
			AreaWorks.Of(this).Glows(into);
		}

		/// <summary>One light to every block of so many columns, just over the surface where that is freest all round.</summary>
		private void Spread(List<DungeonFlame> into, int block, Color colour, float reach)
		{
			for (int bz = 0; bz < CountZ; bz += block)
			{
				for (int bx = 0; bx < CountX; bx += block)
				{
					int best = -1, bestX = 0, bestZ = 0;
					for (int z = bz; z < System.Math.Min(CountZ, bz + block); z++)
					{
						for (int x = bx; x < System.Math.Min(CountX, bx + block); x++)
						{
							int ox = FromX + x, oz = FromZ + z;
							if (!Open(ox, oz))
							{
								continue;
							}
							int free = 0;
							for (int side = 0; side < 4; side++)
							{
								free += Open(ox + Sides.X[side], oz + Sides.Z[side]) ? 4 : 0;
							}
							int off = System.Math.Abs(2 * (x - bx) - block + 1) + System.Math.Abs(2 * (z - bz) - block + 1);
							int score = 100 + free * 2 - off;
							if (score > best)
							{
								best = score;
								bestX = ox;
								bestZ = oz;
							}
						}
					}
					if (best < 0)
					{
						continue;
					}
					into.Add(new DungeonFlame
					{
						Space = Space.Id, Glow = true, Standing = true, Colour = colour, Reach = reach,
						Position = new Vector3((bestX + 0.5f) * DungeonPlan.CellSize, Height + 2.4f, (bestZ + 0.5f) * DungeonPlan.CellSize),
					});
				}
			}
		}
	}
}
