using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// Lays the chambers that lead from one room to the next as cells: what one crosses on the way and remembers. Every floor of
	/// one can be walked to from every gate and left again, or it is not laid at all.
	/// </summary>
	/// <remarks>
	/// Whole numbers only, as everything a server and a browser lay on their own. Heights are quarters of a storey. What comes out
	/// is a <see cref="RoomLayout"/>, as if somebody had drawn it, and is turned, mirrored and placed like one.
	/// </remarks>
	internal sealed class LinkPlanner
	{
		/// <summary>Something to stand on. A step's height is its low end's.</summary>
		private struct Tile
		{
			public int High, Climb, Side;
			public bool Wet, Bare, Rubble;
			public int Level => High >> 2;
		}

		private readonly LinkWish wish;
		private readonly DungeonRandom random;
		private int sizeX, sizeZ, middle;
		private List<Tile>[] tiles;
		/// <summary>By column: the first storey that is rock again.</summary>
		private int[] roof;
		private readonly List<Cell> gates = new List<Cell>();
		private readonly List<RoomMark> marks = new List<RoomMark>();

		private LinkPlanner(in LinkWish wish, ulong seed)
		{
			this.wish = wish;
			random = new DungeonRandom(DungeonRandom.Mix(seed, 0x117C));
		}

		/// <summary>One of them, or null when these numbers give none that can be walked all over.</summary>
		public static RoomLayout Lay(in LinkWish wish, ulong seed) => new LinkPlanner(wish, seed).Lay();

		private RoomLayout Lay()
		{
			switch (wish.Kind)
			{
				case LinkKind.Causeway: Causeway(); break;
				case LinkKind.Piers: Piers(); break;
				case LinkKind.Climb: Climb(false); break;
				case LinkKind.Cascade: Climb(true); break;
				case LinkKind.Cloister: Cloister(); break;
				case LinkKind.Galleries: Galleries(); break;
				case LinkKind.Span: Span(); break;
				case LinkKind.Shrine: Shrine(); break;
				case LinkKind.Descent: Descent(); break;
				default: Crooked(); break;
			}
			return Mend() ? Finish() : null;
		}

		// ── Tools ─────────────────────────────────────────────────────

		private void Ground(int wide, int deep)
		{
			(sizeX, sizeZ, middle) = (wide, deep, wide / 2);
			tiles = new List<Tile>[wide * deep];
			for (int i = 0; i < tiles.Length; i++)
			{
				tiles[i] = new List<Tile>(2);
			}
			roof = new int[tiles.Length];
		}

		private bool Within(int x, int z) => x >= 0 && z >= 0 && x < sizeX && z < sizeZ;

		/// <summary>A floor in a column, over what is there already; <paramref name="top"/> is the first storey of rock over it.</summary>
		private void Floor(int x, int z, int high, int top, bool wet = false, bool bare = false)
		{
			if (Within(x, z))
			{
				Add(z * sizeX + x, new Tile { High = high, Wet = wet, Bare = bare }, top);
			}
		}

		private void Step(int x, int z, int high, int side, int top)
		{
			if (Within(x, z))
			{
				tiles[z * sizeX + x].Clear();
				Add(z * sizeX + x, new Tile { High = high, Climb = 2, Side = side }, top);
			}
		}

		private void Add(int column, Tile tile, int top)
		{
			// The same floor laid again is laid as it was last wanted.
			tiles[column].RemoveAll(other => Math.Abs(other.Level - tile.Level) < 2);
			tiles[column].Add(tile);
			tiles[column].Sort((a, b) => a.High.CompareTo(b.High));
			roof[column] = Math.Max(roof[column], Math.Max(top, tile.Level + 2));
		}

		private void Rock(int x, int z)
		{
			tiles[z * sizeX + x].Clear();
			roof[z * sizeX + x] = 0;
		}

		private void Gate(int x, int z, int storey) => gates.Add(new Cell(x, storey, z));

		private void Mark(RoomMarkKind kind, int x, int z, int storey) => marks.Add(new RoomMark { Kind = kind, Cell = new Cell(x, storey, z) });

		// ── The kinds ─────────────────────────────────────────────────

		private void Causeway()
		{
			int half = wish.Half, deep = wish.Long, high = wish.High, isle = Math.Min(half, 1 + (wish.Way & 1)), broad = half > 2 && (wish.Way & 2) != 0 ? 1 : 0;
			Ground(half * 2 + 1, deep);
			int centre = deep / 2;
			for (int z = 0; z < deep; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int dx = Math.Abs(x - middle), dz = Math.Abs(z - centre), end = Math.Min(z, deep - 1 - z);
					bool round = dx * dx + dz * dz <= isle * isle + (isle > 1 ? 1 : 0) || isle == 1 && dx < 2 && dz < 2;
					// Rounded ends, and the roof goes up over the isle.
					if (end == 0 && dx == half && half > 2)
					{
						continue;
					}
					int top = high + (dx <= isle + 1 && dz <= isle + 1 ? 1 : 0);
					Floor(x, z, end < 2 || dx <= broad || round ? 2 : 0, top, !(end < 2 || dx <= broad || round), end >= 2);
				}
			}
			if (half - broad > 1)
			{
				Mark(RoomMarkKind.Foe, middle + half, deep - 4, 0);
				Mark(RoomMarkKind.Foe, middle - half, 3, 0);
			}
			Gate(middle, 0, 0);
			Gate(middle, deep - 1, 0);
			if ((wish.Way & 4) != 0)
			{
				// A landing half way as well.
				for (int x = middle + 1; x < sizeX; x++)
				{
					Floor(x, centre, 2, high, false, true);
				}
				Gate(sizeX - 1, centre, 0);
			}
		}

		private void Piers()
		{
			int deep = wish.Long, high = wish.High, aisle = Math.Max(2, high - 2), raised = wish.Rise > 0 ? deep / 2 | 1 : deep;
			// The niches are a cell outside the aisles.
			Ground(9, deep);
			for (int z = 0; z < deep; z++)
			{
				bool pier = (z & 1) == 1;
				int floor = z > raised ? 4 : 0, over = floor >> 2;
				for (int x = 1; x < 8; x++)
				{
					int dx = Math.Abs(x - middle);
					if (dx == 2 && pier && z != raised)
					{
						continue;
					}
					int top = over + (dx < 2 ? high : dx == 2 ? Math.Max(aisle, high - 1) : aisle);
					if (z == raised || z == raised + 1)
					{
						// A storey up, between the piers as well.
						Step(x, z, (z - raised) * 2, 0, top);
						continue;
					}
					Floor(x, z, floor, top);
				}
				if (pier && z != raised && z > 0 && z < deep - 1)
				{
					Floor(0, z, floor, over + 2);
					Floor(8, z, floor, over + 2);
				}
			}
			Gate(middle, 0, 0);
			Gate(middle, deep - 1, wish.Rise);
			int side = (wish.Way & 2) != 0 ? 0 : 8, at = 1 + 2 * random.Range(0, (deep - 3) / 2);
			if (at != raised && at > 0 && at < deep - 1)
			{
				Gate(side, at, at > raised ? 1 : 0);
			}
			int chest = 1 + 2 * random.Range(0, (deep - 3) / 2);
			if (chest != raised)
			{
				Mark(RoomMarkKind.Chest, 8 - side, chest, chest > raised ? 1 : 0);
			}
			Mark(RoomMarkKind.Foe, middle, deep / 2 - 1, 0);
		}

		/// <summary>From landing to landing. Beside each flight lies a terrace as high as the landing over it, or a basin.</summary>
		private void Climb(bool water)
		{
			int half = wish.Half, flights = wish.Rise * 2, wide = half > 2 && (wish.Way & 1) != 0 ? 1 : 0;
			// Two flights of a step each to a storey, or both in one: a long landing between.
			var steps = new List<bool> { false, false };
			for (int i = 0; i < flights; i++)
			{
				steps.Add(true);
				if ((wish.Way & 2) == 0 || (i & 1) == 1)
				{
					steps.Add(false);
					if ((i & 1) == 1)
					{
						steps.Add(false);
					}
				}
			}
			if (steps[steps.Count - 1])
			{
				steps.Add(false);
			}
			steps.Add(false);
			Ground(half * 2 + 1, steps.Count);
			int total = wish.Rise + wish.High, floor = 0;
			for (int z = 0; z < sizeZ; z++)
			{
				int next = steps[z] ? floor + 2 : floor;
				// The terrace beside a flight belongs to the landing it leads to.
				int beside = next;
				for (int k = z; k < sizeZ && steps[k] && k > z; k++)
				{
					beside += 2;
				}
				int top = Math.Min(total, (next >> 2) + wish.High);
				for (int x = 0; x < sizeX; x++)
				{
					int dx = Math.Abs(x - middle);
					if (steps[z] && dx <= wide)
					{
						Step(x, z, floor, 0, top);
					}
					else if (steps[z])
					{
						Floor(x, z, floor + 2, top, water && dx > wide + (half > 2 ? 1 : 0) - 1, true);
					}
					else
					{
						Floor(x, z, floor, top, water && dx > wide && z > 0 && z < sizeZ - 1 && !steps[z - 1], false);
					}
				}
				floor = next;
			}
			Gate(middle, 0, 0);
			Gate(middle, sizeZ - 1, wish.Rise);
			Mark(RoomMarkKind.Guard, middle + (half > 1 ? 1 : 0), sizeZ - 1, wish.Rise);
		}

		private void Cloister()
		{
			int half = wish.Half, deepIn = (wish.Way & 1) != 0 ? 0 : 2, high = wish.High;
			Ground(half * 2 + 1, half * 2 + 1);
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int dx = Math.Abs(x - middle), dz = Math.Abs(z - middle), far = Math.Max(dx, dz), aside = Math.Min(dx, dz);
					if (far == half)
					{
						Floor(x, z, 2, Math.Max(2, high - 2));
						continue;
					}
					if (far == half - 1 && (aside == half - 1 || half > 3 && aside == 1))
					{
						// What carries the roof of the walk.
						continue;
					}
					if (far == half - 1 && aside == 0)
					{
						int inward = dz > dx ? z > middle ? 2 : 0 : x > middle ? 3 : 1;
						if (deepIn == 0)
						{
							Step(x, z, 0, Sides.Back(inward), high);
							continue;
						}
					}
					if (dx == 0 && dz == 0 && (wish.Way & 2) != 0)
					{
						continue;
					}
					Floor(x, z, deepIn, high, (wish.Way & 4) != 0 && far < half - 1);
				}
			}
			Gate(middle, 0, 0);
			Gate(middle, sizeZ - 1, 0);
			Gate(random.Chance(0.5f) ? 0 : sizeX - 1, middle, 0);
			Mark(RoomMarkKind.Foe, middle + 1, middle, 0);
		}

		private void Galleries()
		{
			int half = wish.Half, deep = wish.Long, high = wish.High, over = 2;
			Ground(half * 2 + 1, deep);
			int foot = deep - 7, bridge = random.Range(2, Math.Max(2, foot - 1));
			for (int z = 0; z < deep; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int dx = Math.Abs(x - middle);
					Floor(x, z, 0, high);
					if (dx == half || z >= deep - 2 || z == bridge)
					{
						Floor(x, z, over * 4, high);
					}
				}
			}
			for (int i = 0; i < 4; i++)
			{
				Step(middle, foot + 1 + i, i * 2, 0, high);
			}
			Gate(middle, 0, 0);
			Gate(middle, deep - 1, over);
			Gate(half > 1 && (wish.Way & 1) != 0 ? 0 : sizeX - 1, Math.Min(bridge + 1, deep - 4), (wish.Way & 2) != 0 ? 0 : over);
			if ((wish.Way & 4) != 0)
			{
				Gate(middle + 1, deep - 1, 0);
			}
			Mark(RoomMarkKind.Lookout, middle, bridge, over);
			Mark(RoomMarkKind.Foe, middle, 1, 0);
			Mark(RoomMarkKind.Chest, middle, deep - 1, 0);
		}

		private void Span()
		{
			int half = wish.Half, deep = wish.Long, over = wish.Rise, high = wish.Rise + wish.High, away = half - 1;
			Ground(half * 2 + 1, deep);
			int broken = random.Range(4, deep - 5), whole = (wish.Way & 1) != 0 ? -1 : 1, steps = over * 2;
			bool one = (wish.Way & 2) != 0, wet = (wish.Way & 4) != 0;
			for (int z = 0; z < deep; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int dx = x - middle, end = Math.Min(z, deep - 1 - z);
					if (end < 2)
					{
						Floor(x, z, over * 4, high);
						continue;
					}
					Floor(x, z, 0, high, wet && Math.Abs(dx) < half);
					// One of them is whole; of the other the middle has fallen.
					if (one ? dx == 0 : dx == whole * (away - 1) || dx == -whole * (away - 1) && Math.Abs(z - broken) > 0)
					{
						Floor(x, z, over * 4, high, false, !one && dx == -whole * (away - 1));
					}
				}
			}
			// Up again from the bottom, along a wall.
			int at = steps <= deep - 5 ? (whole > 0 ? 0 : sizeX - 1) : -1;
			for (int i = 0; i < steps && at >= 0; i++)
			{
				Step(at, deep - 2 - steps + i, i * 2, 0, high);
			}
			Gate(middle, 0, over);
			Gate(middle, deep - 1, over);
			Gate(at == 0 ? sizeX - 1 : 0, random.Range(3, deep - 4), 0);
			Mark(RoomMarkKind.Foe, middle + (half - 1) * whole, deep / 2, 0);
			Mark(RoomMarkKind.Lookout, middle + 1, deep - 1, over);
		}

		/// <summary>The pier stands on four corners, and one goes through under it.</summary>
		private void Shrine()
		{
			int half = wish.Half, high = wish.High, under = 2;
			Ground(half * 2 + 1, half * 2 + 1);
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int dx = Math.Abs(x - middle), dz = Math.Abs(z - middle), far = Math.Max(dx, dz), aside = Math.Min(dx, dz);
					if (dx + dz > half * 3 / 2 + 1)
					{
						continue;
					}
					if (far <= 1)
					{
						if (aside == 0)
						{
							Floor(x, z, 2, under);
						}
						continue;
					}
					bool way = aside == 0, walk = far >= half - 1 || dx + dz >= half * 3 / 2;
					Floor(x, z, way || walk ? 2 : 0, high, !way && !walk, true);
				}
			}
			Gate(middle, 0, 0);
			Gate(middle, sizeZ - 1, 0);
			if ((wish.Way & 3) != 0)
			{
				Gate((wish.Way & 1) != 0 ? 0 : sizeX - 1, middle, 0);
			}
			Mark(RoomMarkKind.Foe, middle, 1, 0);
		}

		private void Descent()
		{
			int half = wish.Half, deep = half * 2 + 1, round = half * 8, total = wish.Rise * 4;
			Ground(deep, deep);
			int high = wish.Rise + wish.High;
			for (int z = 0; z < deep; z++)
			{
				for (int x = 0; x < deep; x++)
				{
					Floor(x, z, 0, high, (wish.Way & 1) != 0 && Math.Max(Math.Abs(x - middle), Math.Abs(z - middle)) < half);
				}
			}
			// Along the walls, from the bottom up: a corner is flat, and so is the last cell before one.
			int at = 0, up = 0, first = half;
			while (up < total && at < round)
			{
				(int x, int z, int side) = Rim(first + at, half);
				bool corner = (first + at) % (half * 2) == 0;
				if (corner)
				{
					Raise(x, z, up, high);
				}
				else
				{
					Step(x, z, up, side, high);
					up += 2;
				}
				at++;
			}
			if (up < total)
			{
				return;
			}
			// A landing at the top, and the way out of it.
			for (int k = 0; k < 2; k++)
			{
				(int x, int z, int _) = Rim(first + at + k, half);
				Raise(x, z, up, high);
				if ((first + at + k) % (half * 2) != 0)
				{
					Gate(x, z, up >> 2);
					break;
				}
			}
			(int gx, int gz, int _) = Rim(first + round - 2 - (first + round - 2) % (half * 2) + (half > 2 ? 2 : 1), half);
			bool free = tiles[gz * sizeX + gx].Count == 1 && tiles[gz * sizeX + gx][0].High == 0 && tiles[gz * sizeX + gx][0].Climb == 0;
			for (int k = 0; k < round && !free; k++)
			{
				(gx, gz, _) = Rim(first + round - 1 - k, half);
				free = (first + round - 1 - k) % (half * 2) != 0 && tiles[gz * sizeX + gx].Exists(tile => tile.High == 0 && tile.Climb == 0);
			}
			if (free)
			{
				Gate(gx, gz, 0);
			}
			Mark(RoomMarkKind.Foe, middle, middle, 0);
		}

		/// <summary>Lays a floor in the place of a lower one.</summary>
		private void Raise(int x, int z, int high, int top)
		{
			tiles[z * sizeX + x].Clear();
			Floor(x, z, high, top);
		}

		/// <summary>The cells along the walls of a square, one after another, and the way on from each.</summary>
		private static (int x, int z, int side) Rim(int at, int half)
		{
			int edge = half * 2, i = at % (edge * 4), k = i % edge;
			switch (i / edge)
			{
				case 0: return (k, 0, 1);
				case 1: return (edge, k, 0);
				case 2: return (edge - k, edge, 3);
				default: return (0, edge - k, 2);
			}
		}

		private void Crooked()
		{
			int half = wish.Half, deep = wish.Long, high = wish.High, shift = half * 2 + 1 + random.Range(1, 3), raised = wish.Rise * 4;
			Ground(half * 2 + 1 + shift, deep);
			int turn = deep / 2, from = half, to = half + shift;
			for (int z = 0; z < deep; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					bool first = Math.Abs(x - from) <= half && z <= turn + half, across = Math.Abs(z - turn) <= half, last = Math.Abs(x - to) <= half && z >= turn - half;
					if (!first && !across && !last)
					{
						continue;
					}
					// A bay at each turn, with a higher roof.
					bool bay = across && (Math.Abs(x - from) <= half || Math.Abs(x - to) <= half);
					Floor(x, z, z > turn + half ? raised : 0, high + (bay ? 1 : 0) + (z > turn + half ? wish.Rise : 0));
				}
			}
			if (raised > 0)
			{
				for (int x = to - half; x <= to + half; x++)
				{
					Step(x, turn + half + 1, 0, 0, high + 1);
					Step(x, turn + half + 2, 2, 0, high + 1);
				}
			}
			Gate(from, 0, 0);
			Gate(to, deep - 1, wish.Rise);
			if ((wish.Way & 2) != 0)
			{
				Gate(0, turn, 0);
			}
			if ((wish.Way & 4) != 0)
			{
				Gate(sizeX - 1, turn, 0);
			}
			Mark(RoomMarkKind.Foe, (from + to) / 2, turn, 0);
		}

		// ── What comes of it ──────────────────────────────────────────

		private static int Brink(in Tile tile, int side) => tile.Climb == 0 ? tile.High : ((side ^ tile.Side) & 1) != 0 ? -1 : side == tile.Side ? tile.High + tile.Climb : tile.High;

		private HashSet<(int column, int high)> Reached(int column, int high)
		{
			var seen = new HashSet<(int column, int high)> { (column, high) };
			var open = new Queue<(int column, int high)>();
			open.Enqueue((column, high));
			while (open.Count > 0)
			{
				(int from, int at) = open.Dequeue();
				Tile here = tiles[from].Find(tile => tile.High == at);
				for (int side = 0; side < 4; side++)
				{
					int x = from % sizeX + Sides.X[side], z = from / sizeX + Sides.Z[side], brink = Brink(here, side);
					if (brink < 0 || !Within(x, z))
					{
						continue;
					}
					foreach (Tile next in tiles[z * sizeX + x])
					{
						if (Brink(next, Sides.Back(side)) == brink && seen.Add((z * sizeX + x, next.High)))
						{
							open.Enqueue((z * sizeX + x, next.High));
						}
					}
				}
			}
			return seen;
		}

		/// <summary>
		/// Leads a way out of every basin: a step where one of its cells lies before higher ground, or, where a basin is too small
		/// for one, no basin at all. False when all of it still does not hang together, or there are no two gates.
		/// </summary>
		private bool Mend()
		{
			gates.RemoveAll(gate => !Within(gate.X, gate.Z) || !tiles[gate.Z * sizeX + gate.X].Exists(tile => tile.Climb == 0 && tile.Level == gate.Y));
			if (gates.Count < 2)
			{
				return false;
			}
			int start = gates[0].Z * sizeX + gates[0].X;
			for (int round = 0; round < 40; round++)
			{
				HashSet<(int column, int high)> seen = Reached(start, tiles[start].Find(tile => tile.Level == gates[0].Y).High);
				(int column, int high) lost = (-1, 0);
				for (int i = 0; i < tiles.Length && lost.column < 0; i++)
				{
					foreach (Tile tile in tiles[i])
					{
						if (!seen.Contains((i, tile.High)))
						{
							lost = (i, tile.High);
							break;
						}
					}
				}
				if (lost.column < 0)
				{
					return true;
				}
				HashSet<(int column, int high)> basin = Reached(lost.column, lost.high);
				var ways = new List<(int column, int side)>();
				for (int i = 0; i < tiles.Length; i++)
				{
					if (!basin.Contains((i, lost.high)) || tiles[i].Find(tile => tile.High == lost.high).Climb > 0)
					{
						continue;
					}
					for (int side = 0; side < 4; side++)
					{
						int x = i % sizeX, z = i / sizeX, up = (z + Sides.Z[side]) * sizeX + x + Sides.X[side], back = (z - Sides.Z[side]) * sizeX + x - Sides.X[side];
						if (Within(x + Sides.X[side], z + Sides.Z[side]) && Within(x - Sides.X[side], z - Sides.Z[side]) && basin.Contains((back, lost.high))
							&& seen.Contains((up, lost.high + 2)) && tiles[up].Exists(tile => tile.High == lost.high + 2 && tile.Climb == 0) && tiles[back].Exists(tile => tile.High == lost.high && tile.Climb == 0))
						{
							ways.Add((i, side));
						}
					}
				}
				if (ways.Count > 0)
				{
					(int column, int side) = ways[random.Range(0, ways.Count - 1)];
					int at = tiles[column].FindIndex(tile => tile.High == lost.high);
					tiles[column][at] = new Tile { High = lost.high, Climb = 2, Side = side };
					continue;
				}
				foreach ((int column, int high) in basin)
				{
					int at = tiles[column].FindIndex(tile => tile.High == high);
					Tile tile = tiles[column][at];
					if (tile.Climb > 0 || high != lost.high || tiles[column].Count > at + 1 && tiles[column][at + 1].Level < (high + 2 >> 2) + 2)
					{
						return false;
					}
					tile.High += 2;
					tile.Wet = false;
					tiles[column][at] = tile;
				}
			}
			return false;
		}

		/// <summary>Lifts all of it so that its first gate lies level with a storey: no door is anywhere else.</summary>
		private void Level()
		{
			int up = 4 - (tiles[gates[0].Z * sizeX + gates[0].X].Find(tile => tile.Level == gates[0].Y).High & 3) & 3;
			for (int i = 0; i < tiles.Length && up > 0; i++)
			{
				for (int k = 0; k < tiles[i].Count; k++)
				{
					Tile tile = tiles[i][k];
					tile.High += up;
					tiles[i][k] = tile;
				}
				roof[i] += tiles[i].Count > 0 ? 1 : 0;
			}
			for (int i = 0; i < gates.Count && up > 0; i++)
			{
				gates[i] = gates[i].Up();
			}
			gates.RemoveAll(gate => !tiles[gate.Z * sizeX + gate.X].Exists(tile => tile.Climb == 0 && tile.High == gate.Y * 4));
			for (int i = 0; i < marks.Count && up > 0; i++)
			{
				Cell at = marks[i].Cell;
				if (!tiles[at.Z * sizeX + at.X].Exists(tile => tile.Climb == 0 && tile.Level == at.Y))
				{
					marks[i] = new RoomMark { Kind = marks[i].Kind, Cell = at.Up() };
				}
			}
		}

		private RoomLayout Finish()
		{
			Level();
			if (gates.Count < 2)
			{
				return null;
			}
			int levels = 0;
			foreach (int top in roof)
			{
				levels = Math.Max(levels, top);
			}
			var layout = new RoomLayout(sizeX, sizeZ, levels) { NamedDoors = true };
			for (int i = 0; i < tiles.Length; i++)
			{
				if (tiles[i].Count == 0)
				{
					continue;
				}
				int x = i % sizeX, z = i / sizeX;
				for (int y = tiles[i][0].Level; y < roof[i]; y++)
				{
					layout.At(x, y, z).Use = CellUse.Air;
				}
				foreach (Tile tile in tiles[i])
				{
					ref RoomCell cell = ref layout.At(x, tile.Level, z);
					cell.Use = tile.Climb > 0 ? CellUse.Step : CellUse.Floor;
					cell.Rise = (byte)(tile.High & 3);
					cell.Climb = (byte)tile.Climb;
					cell.StepSide = (byte)tile.Side;
					cell.Wet = tile.Wet;
					cell.Open = tile.Bare;
				}
			}
			layout.FindCores();
			foreach (Cell gate in gates)
			{
				layout.At(gate).Door = layout.At(gate).Use == CellUse.Floor;
			}
			foreach (RoomMark mark in marks)
			{
				if (layout.Inside(mark.Cell) && layout.At(mark.Cell).Use == CellUse.Floor && !layout.At(mark.Cell).Door)
				{
					layout.Marks.Add(mark);
				}
			}
			return layout;
		}
	}
}
