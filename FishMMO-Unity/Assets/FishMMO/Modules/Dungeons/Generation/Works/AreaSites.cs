using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Where in a great area there is a cliff, a roof, an edge or free air for something to be put: read from the plan alone.</summary>
	internal sealed class AreaSites
	{
		private const float Size = DungeonPlan.CellSize;

		/// <summary>A cliff one cell wide, from a storey to a storey.</summary>
		internal struct Wall
		{
			public int X, Z, Side, Low, High;
			/// <summary>Whether one walks along its foot, whether it goes up to the roof, and whether its foot is in the depth.</summary>
			public bool Walk, Roof, Foot;
			/// <summary>Whether there is a door in it or right beside it.</summary>
			public bool Door;
			/// <summary>Whether it is a building's.</summary>
			public bool Made;
			/// <summary>How far the ground one walks on there lies over its storey: what hangs over heads hangs that much higher.</summary>
			public float Lift;
		}

		/// <summary>A column of air under the roof.</summary>
		internal struct Head
		{
			public int X, Z, Storey;
			/// <summary>How many storeys of nothing are under it.</summary>
			public int Clear;
			/// <summary>Whether a building stands under it.</summary>
			public bool Built;
		}

		internal readonly DungeonPlan Plan;
		internal readonly AreaSurface Surface;
		internal readonly int Space;
		internal readonly List<Wall> Walls = new List<Wall>();
		internal readonly List<Head> Heads = new List<Head>();
		/// <summary>Level floors, and those with nothing under them.</summary>
		internal readonly List<Cell> Decks = new List<Cell>(), Isles = new List<Cell>();
		/// <summary>The same of a building that stands in it, and its flights: what grows or falls down elsewhere keeps off them.</summary>
		internal readonly List<Wall> MadeWalls = new List<Wall>();
		internal readonly List<Cell> MadeDecks = new List<Cell>(), MadeSteps = new List<Cell>();
		/// <summary>The middle of it, at its bottom.</summary>
		internal readonly Vector3 Middle;
		/// <summary>Where something moves by itself.</summary>
		private readonly HashSet<Cell> moving = new HashSet<Cell>();
		private readonly int[] free;
		private readonly bool[] taken;
		/// <summary>By column: whether something stands on the ground there that nobody walks through.</summary>
		private readonly bool[] stood;

		internal AreaSites(AreaSurface surface)
		{
			Surface = surface;
			Plan = surface.Plan;
			Space = surface.Space.Id;
			free = new int[surface.CountX * surface.CountZ];
			taken = new bool[free.Length];
			stood = new bool[free.Length];
			foreach (DungeonMover mover in Plan.Movers)
			{
				if (mover.Space == Space)
				{
					DungeonMovers.Fill(Plan, mover, moving);
				}
			}
			long sumX = 0, sumZ = 0, count = 0;
			for (int z = surface.FromZ; z < surface.FromZ + surface.CountZ; z++)
			{
				for (int x = surface.FromX; x < surface.FromX + surface.CountX; x++)
				{
					int roof = surface.Roof(x, z);
					if (roof < 0)
					{
						continue;
					}
					sumX += x;
					sumZ += z;
					count++;
					bool built = false;
					for (int y = surface.Bottom; y <= roof && !built; y++)
					{
						built = Mine(new Cell(x, y, z)) && Plan[new Cell(x, y, z)].Made;
					}
					// Under its roof, and under every ceiling below that.
					for (int from = roof; from >= surface.Bottom; from--)
					{
						int clear = 0;
						while (!Mine(new Cell(x, from + 1, z)) && from - clear >= surface.Bottom && Mine(new Cell(x, from - clear, z)) && Clear(new Cell(x, from - clear, z)))
						{
							clear++;
						}
						if (clear > 0)
						{
							Heads.Add(new Head { X = x, Z = z, Storey = from, Clear = clear, Built = built });
							from -= clear;
						}
					}
					if (surface.Open(x, z))
					{
						int y = surface.Bottom + 1;
						while (Mine(new Cell(x, y, z)) && Clear(new Cell(x, y, z)))
						{
							y++;
						}
						// Not where something comes up out of the bottom.
						free[At(x, z)] = moving.Contains(new Cell(x, surface.Bottom, z)) ? 0 : y - surface.Bottom;
					}
					Column(x, z, roof);
				}
			}
			Middle = count == 0 ? Vector3.zero : new Vector3((sumX / (float)count + 0.5f) * Size, surface.Height, (sumZ / (float)count + 0.5f) * Size);
		}

		/// <summary>Air that nothing passes through.</summary>
		private bool Clear(Cell c) => Plan[c].Use == CellUse.Air && !moving.Contains(c);

		internal bool Mine(Cell c) => Plan[c].Space == Space && Plan[c].Use != CellUse.Empty;

		private int At(int x, int z) => (z - Surface.FromZ) * Surface.CountX + x - Surface.FromX;

		/// <summary>How many storeys are free over the bottom of a column; 0 where something stands on it.</summary>
		internal int Free(int x, int z) => x < Surface.FromX || z < Surface.FromZ || x >= Surface.FromX + Surface.CountX || z >= Surface.FromZ + Surface.CountZ ? 0 : free[At(x, z)];

		internal static bool Way(EdgeKind kind) => kind == EdgeKind.Arch || kind == EdgeKind.Locked || kind == EdgeKind.OneWay || kind == EdgeKind.Secret || kind == EdgeKind.Vista || kind == EdgeKind.Window;

		private void Column(int x, int z, int roof)
		{
			for (int y = Surface.Bottom; y <= roof; y++)
			{
				var c = new Cell(x, y, z);
				if (Mine(c) && Plan[c].Made)
				{
					if (Plan[c].Use == CellUse.Floor)
					{
						MadeDecks.Add(c);
					}
					else if (Plan[c].Use == CellUse.Step)
					{
						MadeSteps.Add(c);
					}
				}
				else if (Mine(c) && Plan[c].Use == CellUse.Floor)
				{
					Decks.Add(c);
					if (Mine(c.Up(-1)) && Plan[c.Up(-1)].Use == CellUse.Air)
					{
						Isles.Add(c);
					}
				}
			}
			for (int side = 0; side < 4; side++)
			{
				var wall = new Wall();
				bool on = false;
				void End()
				{
					if (on)
					{
						(wall.Made ? MadeWalls : Walls).Add(wall);
					}
					on = false;
				}
				for (int y = Surface.Bottom; y <= roof; y++)
				{
					var c = new Cell(x, y, z);
					Cell n = c.Step(side);
					bool closed = Mine(c) && !Mine(n), way = closed && Way(Plan[c][side]);
					if (!closed || Plan[c].Cut != CellCut.None)
					{
						End();
						continue;
					}
					CellUse use = Plan[c].Use;
					if (on && (use != CellUse.Air || wall.Made != Plan[c].Made))
					{
						End();
					}
					if (!on)
					{
						bool door = way;
						for (int k = -1; k <= 1 && !door; k += 2)
						{
							Cell beside = c.Step(side + 1 & 3, k);
							door = Mine(beside) && Way(Plan[beside][side]);
						}
						wall = new Wall { X = x, Z = z, Side = side, Low = y, High = y, Walk = use != CellUse.Air && use != CellUse.Step, Lift = use == CellUse.Floor ? Plan[c].Rise * DungeonPlan.Quarter : 0f, Foot = y == Surface.Bottom && Surface.Open(x, z), Door = door, Made = Plan[c].Made };
						// Beside a short flight there is wall as well, but of a building only: rock needs none.
						on = use != CellUse.Step || Plan[c].Made;
						if (!on)
						{
							// Beside a slope only what is over it.
							y++;
							if (y <= roof && Mine(new Cell(x, y, z)) && !Mine(new Cell(x, y, z).Step(side)))
							{
								wall.Low = wall.High = y;
								wall.Walk = false;
								on = true;
							}
						}
					}
					wall.High = y;
					wall.Roof = y == roof;
				}
				End();
			}
		}

		/// <summary>Free air over the depth, wide and high enough, as near to a place as there is; nothing else gets it afterwards.</summary>
		/// <param name="stands">Whether nobody walks through it: then no ground is cut off from the rest by it.</param>
		internal bool Take(int storeys, int round, Vector3 near, DungeonRandom random, float loose, out Vector3 at, out int high, bool stands = false)
		{
			at = default;
			high = 0;
			float best = float.MaxValue;
			int bestX = 0, bestZ = 0;
			for (int z = Surface.FromZ; z < Surface.FromZ + Surface.CountZ; z++)
			{
				for (int x = Surface.FromX; x < Surface.FromX + Surface.CountX; x++)
				{
					float score = new Vector2((x + 0.5f) * Size - near.x, (z + 0.5f) * Size - near.z).magnitude + random.Value() * loose;
					if (score >= best)
					{
						continue;
					}
					bool good = true;
					for (int j = -round; j <= round && good; j++)
					{
						for (int i = -round; i <= round && good; i++)
						{
							good = i * i + j * j > round * round + 1 || Free(x + i, z + j) >= storeys && !taken[At(x + i, z + j)];
						}
					}
					if (good && (!stands || PassedBy(x, z, round)))
					{
						best = score;
						bestX = x;
						bestZ = z;
					}
				}
			}
			if (best == float.MaxValue)
			{
				return false;
			}
			high = int.MaxValue;
			for (int j = -round; j <= round; j++)
			{
				for (int i = -round; i <= round; i++)
				{
					if (i * i + j * j <= round * round + 1)
					{
						taken[At(bestX + i, bestZ + j)] = true;
						high = Math.Min(high, Free(bestX + i, bestZ + j));
					}
				}
			}
			if (stands)
			{
				Stand(bestX, bestZ, round);
			}
			at = new Vector3((bestX + 0.5f) * Size, Surface.Bottom * DungeonPlan.StoreyHeight, (bestZ + 0.5f) * Size);
			return true;
		}

		/// <summary>Remembers that something stands at a place: nothing else closes the way round it.</summary>
		internal void Stand(int x, int z, int round)
		{
			for (int j = -round - 1; j <= round + 1; j++)
			{
				for (int i = -round - 1; i <= round + 1; i++)
				{
					if (Reached(i, j, round) && Free(x + i, z + j) > 0)
					{
						stood[At(x + i, z + j)] = true;
					}
				}
			}
		}

		// A foot is wider than its own cells: it reaches into those at its sides.
		private static bool Reached(int i, int j, int round) => i * i + j * j <= (round + 1) * (round + 1);

		/// <summary>
		/// Whether the ground next to a place still hangs together when something stands there: one gets from every side of it to
		/// every other without going farther than two cells from it.
		/// </summary>
		private bool PassedBy(int x, int z, int round)
		{
			int reach = round + 2, wide = reach * 2 + 1, first = -1, sides = 0;
			// 1: ground to walk on; 2: that too, and beside what would stand there; 0: neither, or seen already.
			var ground = new byte[wide * wide];
			bool Ground(int i, int j) => Free(x + i, z + j) > 0 && !stood[At(x + i, z + j)];
			bool Joined(int i, int j, int side)
			{
				EdgeKind way = Plan.Way(new Cell(x + i, Surface.Bottom, z + j), side);
				return way == EdgeKind.Open || Way(way);
			}
			for (int j = -reach; j <= reach; j++)
			{
				for (int i = -reach; i <= reach; i++)
				{
					if (Free(x + i, z + j) == 0)
					{
						continue;
					}
					if (Reached(i, j, round))
					{
						if (stood[At(x + i, z + j)])
						{
							return false;
						}
						// What is left of a cell it only reaches into is not shut in between it and a wall.
						bool joins = i * i + j * j <= round * round + 1 && Math.Abs(i) <= round && Math.Abs(j) <= round;
						for (int side = 0; side < 4 && !joins; side++)
						{
							int toX = i + Sides.X[side], toZ = j + Sides.Z[side];
							joins = !Reached(toX, toZ, round) && Ground(toX, toZ) && Joined(i, j, side);
						}
						if (!joins)
						{
							return false;
						}
						continue;
					}
					if (stood[At(x + i, z + j)])
					{
						continue;
					}
					bool beside = Reached(i - 1, j, round) || Reached(i + 1, j, round) || Reached(i, j - 1, round) || Reached(i, j + 1, round);
					int at = (j + reach) * wide + i + reach;
					ground[at] = (byte)(beside ? 2 : 1);
					if (beside)
					{
						sides++;
						first = at;
					}
				}
			}
			if (sides < 2)
			{
				return true;
			}
			var open = new Stack<int>();
			open.Push(first);
			ground[first] = 0;
			sides--;
			while (open.Count > 0 && sides > 0)
			{
				int from = open.Pop();
				for (int side = 0; side < 4; side++)
				{
					int i = from % wide + Sides.X[side], j = from / wide + Sides.Z[side], to = j * wide + i;
					if (i < 0 || j < 0 || i >= wide || j >= wide || ground[to] == 0)
					{
						continue;
					}
					if (!Joined(from % wide - reach, from / wide - reach, side))
					{
						continue;
					}
					sides -= ground[to] == 2 ? 1 : 0;
					ground[to] = 0;
					open.Push(to);
				}
			}
			return sides == 0;
		}

		/// <summary>
		/// A corner of a deck nobody has to pass: where something may stand on it. The way goes from middle to middle, and the
		/// corners are farthest from it.
		/// </summary>
		internal bool Corner(Cell deck, int corner, out Vector3 at, out Vector3 out_)
		{
			int a = corner & 3, b = a + 1 & 3;
			out_ = (Sides.Out(a) + Sides.Out(b)).normalized;
			at = DungeonPlan.World(deck) + Vector3.up * (Plan[deck].Rise * DungeonPlan.Quarter) + (Sides.Out(a) + Sides.Out(b)) * (Size * 0.5f - 0.85f);
			for (int k = 0; k < 2; k++)
			{
				int side = k == 0 ? a : b;
				Cell n = deck.Step(side);
				if (Way(Plan[deck][side]) || Mine(n) && Plan[n].Use == CellUse.Step)
				{
					return false;
				}
			}
			// Where one fights nothing stands but along the walls.
			return Plan[deck].Stair < 0 && Plan[deck].Use == CellUse.Floor && (!Surface.Design.IsRoom || !Mine(deck.Step(a)) || !Mine(deck.Step(b)));
		}

		/// <summary>Whether a deck's corner lies out over a drop: on the far side of it is nothing.</summary>
		internal bool Rim(Cell deck, int corner)
		{
			int a = corner & 3, b = a + 1 & 3;
			return !Level(deck, a) && !Level(deck, b) && Mine(deck.Step(a)) && Mine(deck.Step(b));
		}

		private bool Level(Cell deck, int side)
		{
			Cell n = deck.Step(side);
			return Mine(n) && DungeonPlan.IsFloor(Plan[n].Use);
		}
	}
}
