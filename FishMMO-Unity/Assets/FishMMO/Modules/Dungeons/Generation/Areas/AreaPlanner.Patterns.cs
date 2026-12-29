using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// The great ways an area is laid out by. They are only put where there is room for them, and may be broken wherever there is
	// none: Join leads to every place along them afterwards, so that all of it can be walked whatever is missing.
	internal sealed partial class AreaPlanner
	{
		/// <summary>How high above the bottom the great ways start and end, in quarters.</summary>
		private int From => Math.Max(Foot, entry.High - 4 - random.Range(0, 4));
		private int Foot => Math.Max(Least, 2);

		private void Pattern()
		{
			switch (design.Walk)
			{
				case AreaWalk.Spiral: Spiral(); break;
				case AreaWalk.Causeway: Causeway(); break;
				case AreaWalk.Stair: Stair(); break;
				case AreaWalk.Rings: Rings(); break;
				case AreaWalk.Galleries: Galleries(); break;
				case AreaWalk.Terraces: Terraces(); break;
				case AreaWalk.Switchback: Switchback(); break;
				case AreaWalk.Towers: Towers(); break;
				case AreaWalk.Lattice: Lattice(); break;
				case AreaWalk.Ribs: Ribs(); break;
				case AreaWalk.Chain: Chain(); break;
				case AreaWalk.Floors: Floors(); break;
				case AreaWalk.Labyrinth:
				case AreaWalk.Monument: Galleries(); break;
			}
		}

		/// <summary>Notes a place on the great ways, when there is a flat floor there.</summary>
		private void Great(int x, int z, int high)
		{
			if (Flat(x, z, high) && !places.Exists(place => place.High == high && Math.Abs(place.At.X - x) + Math.Abs(place.At.Z - z) < 3))
			{
				places.Add(new Place { At = new Cell(x, high >> 2, z), High = high, Great = true });
			}
		}

		/// <summary>The middle the great ways go round: the landmark's, or where there is the most room. And how near to it one can go, and how far.</summary>
		private bool Heart(out int cx, out int cz, out int near, out int far)
		{
			int y = Math.Max(1, Top / 2);
			if (core.HasValue)
			{
				(cx, near, cz) = (core.Value.X, core.Value.Y + 2, core.Value.Z);
			}
			else if (design.Hollow == AreaHollow.Ring && design.Plan == AreaPlan.Own)
			{
				(cx, near, cz) = (sizeX / 2, 2, sizeZ / 2);
				while (near < sizeX / 3 && !Air(cx + near, cz, y))
				{
					near++;
				}
				near += 1;
			}
			else
			{
				int best = 0;
				cx = cz = near = 0;
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						int room = Deep(x, z, y) * 8 - Math.Abs(2 * x - sizeX) / 4 - Math.Abs(2 * z - sizeZ) / 4 + (Deep(x, z, y) > 0 ? 64 : 0);
						if (room > best)
						{
							(best, cx, cz) = (room, x, z);
						}
					}
				}
				near = 3;
			}
			// As far as three of four sides reach.
			far = near;
			while (far < Math.Max(sizeX, sizeZ))
			{
				int free = 0;
				for (int side = 0; side < 4; side++)
				{
					free += Deep(cx + Sides.X[side] * (far + 1), cz + Sides.Z[side] * (far + 1), y) > 1 ? 1 : 0;
				}
				if (free < 3)
				{
					break;
				}
				far++;
			}
			return Within(cx, cz) && near > 0;
		}

		/// <summary>
		/// Lays a stretch of road, a cell further to a side each time and lower by up to <paramref name="fall"/> quarters, as wide
		/// as it says. Where there is no room a cell is left out, and the road goes on behind it.
		/// </summary>
		private void Road(ref int x, ref int z, ref int high, int side, int cells, int fall, int left, int right, bool solid = false)
		{
			int along = side + 1 & 3;
			for (int i = 0; i < cells; i++)
			{
				x += Sides.X[side];
				z += Sides.Z[side];
				// A step stays within its storey.
				int climb = Math.Min(Math.Min(fall, 2), (high & 3) == 0 ? 4 : high & 3);
				climb = high - climb < Foot ? 0 : climb;
				high -= climb;
				for (int k = -left; k <= right; k++)
				{
					int px = x + Sides.X[along] * k, pz = z + Sides.Z[along] * k;
					if (climb == 0)
					{
						PutFlat(px, pz, high, solid);
					}
					else if (Fits(px, pz, high))
					{
						Put(px, pz, new Deck { High = high, Climb = (byte)climb, Side = (byte)Sides.Back(side), Solid = solid, Bare = !design.Has(AreaWays.Rails) });
					}
				}
			}
		}

		private void Spiral()
		{
			if (!Heart(out int cx, out int cz, out int near, out int far))
			{
				return;
			}
			int reach = Math.Max(near, random.Range(near, Math.Min(far, near + 5))), wide = reach > 4 && random.Chance(0.6f) ? 1 : 0;
			int turn = random.Chance(0.5f) ? 1 : 3, side = random.Range(0, 3), high = From, drop = high - Foot;
			// Steep enough to come down in five turns, and never so flat that it closes on itself.
			int fall = drop > 4 * (2 * reach - 1) * 5 || reach < 3 ? 2 : 1;
			// It starts at a corner: out along what comes before the side it goes to.
			int before = side - turn + 4 & 3;
			int x = cx + (Sides.X[before] - Sides.X[side]) * reach, z = cz + (Sides.Z[before] - Sides.Z[side]) * reach;
			for (int leg = 0; leg < 44 && high > Foot; leg++)
			{
				int outward = Sides.Back(side + turn & 3);
				for (int a = 0; a <= wide; a++)
				{
					for (int b = 0; b <= wide; b++)
					{
						PutFlat(x + Sides.X[outward] * a - Sides.X[side] * b, z + Sides.Z[outward] * a - Sides.Z[side] * b, high, false);
					}
				}
				if ((leg & 1) == 0)
				{
					Great(x, z, high);
				}
				bool right = outward == (side + 1 & 3);
				Road(ref x, ref z, ref high, side, 2 * reach - 1, fall, right ? 0 : wide, right ? wide : 0);
				x += Sides.X[side];
				z += Sides.Z[side];
				side = side + turn & 3;
			}
			PutFlat(x, z, high, false);
			Great(x, z, high);
		}

		/// <summary>How many cells of air there are from a cell to a side on a height.</summary>
		private int Free(int x, int z, int y, int side)
		{
			int cells = 0;
			while (Air(x + Sides.X[side] * (cells + 1), z + Sides.Z[side] * (cells + 1), y))
			{
				cells++;
			}
			return cells;
		}

		/// <summary>A place round the middle, at a height, with what stands in it left out.</summary>
		private void Round(int cx, int cz, int from, int to, int high)
		{
			for (int z = -to; z <= to; z++)
			{
				for (int x = -to; x <= to; x++)
				{
					int far = x * x + z * z;
					if (far >= from * from && far < to * to + 3 * to + 2 - to)
					{
						PutFlat(cx + x, cz + z, high, false);
					}
				}
			}
		}

		private void Causeway()
		{
			if (!Heart(out int cx, out int cz, out int near, out int _))
			{
				return;
			}
			int count = Math.Min(4, 1 + entry.High / 44), first = random.Range(0, 1);
			for (int i = 0; i < count; i++)
			{
				int high = Math.Max(Foot + 2, entry.High * (count == 1 ? random.Range(45, 65) : 82 - 70 * i / count - random.Range(0, 5)) / 100), y = high >> 2;
				int across = Free(cx, cz, y, 1) + Free(cx, cz, y, 3), along = Free(cx, cz, y, 0) + Free(cx, cz, y, 2);
				int side = i == 0 ? across > along ? 1 : 0 : i + first + (across > along ? 1 : 0) & 1;
				Round(cx, cz, 0, near, high);
				int wide = i == 0 && near > 3 ? 2 : 1;
				for (int way = side; way < 4; way += 2)
				{
					int x = cx + Sides.X[way] * near, z = cz + Sides.Z[way] * near, on = high, cells = Free(x, z, y, way);
					Great(x, z, high);
					Road(ref x, ref z, ref on, way, cells / 2, 0, wide, wide);
					Great(x, z, high);
					Road(ref x, ref z, ref on, way, cells - cells / 2, 0, wide, wide);
					Great(x, z, high);
				}
			}
		}

		private void Stair()
		{
			if (!Heart(out int cx, out int cz, out int near, out int _))
			{
				return;
			}
			int y = Top / 2, across = Free(cx, cz, y, 1) + Free(cx, cz, y, 3), along = Free(cx, cz, y, 0) + Free(cx, cz, y, 2), side = across > along ? 1 : 0;
			// Down from where one comes in.
			int toward = side == 1 ? entry.At.X > cx ? 3 : 1 : entry.At.Z > cz ? 2 : 0, high = From, wide = near > 3 ? 2 : 1, off = near > 2 ? near - 1 + wide : wide + 1, lane = random.Chance(0.5f) ? 1 : -1;
			int back = Free(cx, cz, y, Sides.Back(toward)) - 1, on = Free(cx, cz, y, toward) - 1;
			if (back + on < 7)
			{
				return;
			}
			int aside = 1 - side == 1 ? 1 : 0;
			for (int pass = 0; pass < 6 && high > Foot; pass++)
			{
				int x = cx - Sides.X[toward] * back + Sides.X[aside] * off * lane, z = cz - Sides.Z[toward] * back + Sides.Z[aside] * off * lane, cells = back + on;
				int start = high;
				Road(ref x, ref z, ref high, toward, 2, 0, wide, wide);
				Great(x, z, high);
				for (int left = cells - 3; left > 0;)
				{
					int flight = Math.Min(left, random.Range(6, 9));
					Road(ref x, ref z, ref high, toward, flight - 1, 2, wide, wide);
					Road(ref x, ref z, ref high, toward, 1, 0, wide, wide);
					left -= flight;
				}
				Great(x, z, high);
				// Over to the other lane, to come back under where it came from.
				int over = lane > 0 ? Sides.Back(aside) : aside, tx = x, tz = z, level = high;
				Road(ref tx, ref tz, ref level, over, 2 * off, 0, 1, 1);
				lane = -lane;
				toward = Sides.Back(toward);
				(back, on) = (on, back);
				if (start - high < 8)
				{
					break;
				}
			}
		}

		private void Rings()
		{
			if (!Heart(out int cx, out int cz, out int near, out int far))
			{
				return;
			}
			int high = From - 2, gap = Math.Max(11, (high - Foot) / random.Range(4, 6)), turn = random.Range(0, 3);
			for (int i = 0; high > Foot && i < 9; i++, high -= gap + random.Range(-1, 2))
			{
				int reach = (i & 1) == 0 ? Math.Max(near, far - random.Range(1, 2)) : near + random.Range(0, Math.Max(0, (far - near) / 2)), y = high >> 2;
				// A piece of it is gone, and nobody has put it back.
				int gone = random.Range(0, 7);
				for (int z = -reach - 1; z <= reach + 1; z++)
				{
					for (int x = -reach - 1; x <= reach + 1; x++)
					{
						int off = x * x + z * z, eighth = (x > 0 ? 1 : 0) | (z > 0 ? 2 : 0) | (Math.Abs(x) > Math.Abs(z) ? 4 : 0);
						if (off >= reach * reach && off < reach * reach + 3 * reach + 2 && (eighth != gone || reach < 5))
						{
							PutFlat(cx + x, cz + z, high, false);
						}
					}
				}
				int spokes = random.Range(1, 3);
				for (int k = 0; k < 4; k++)
				{
					int side = turn + i + k & 3, x = cx + Sides.X[side] * reach, z = cz + Sides.Z[side] * reach, on = high;
					Great(x, z, high);
					if (k < spokes)
					{
						Road(ref x, ref z, ref on, side, Free(x, z, y, side), 0, 0, 0);
						Great(x, z, high);
					}
				}
			}
		}

		private void Galleries()
		{
			int high = From - 2, gap = Math.Max(10, (high - Foot) / random.Range(5, 7));
			bool solid = design.Has(AreaWays.Shelves) && design.Hollow != AreaHollow.Dome;
			for (int i = 0; high > Foot && i < 9; i++, high -= gap + random.Range(-1, 1))
			{
				int y = high >> 2, wide = random.Range(1, 2);
				var laid = new List<Cell>();
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						int off = Deep(x, z, y);
						if (off > 0 && off <= wide && SculptNoise.Whole(x * 16, z * 16, 130, seed + 20 + i) > 21000 && PutFlat(x, z, high, solid && off == 1 && i % 3 == 0))
						{
							laid.Add(new Cell(x, y, z));
						}
					}
				}
				for (int k = 0; k < 4 && laid.Count > 0; k++)
				{
					Cell at = random.Pick(laid);
					Great(at.X, at.Z, high);
				}
			}
		}

		private void Terraces()
		{
			bool alongX = swapped;
			int all = alongX ? sizeX : sizeZ, count = Math.Max(3, Math.Min(6, all / 6)), top = entry.High * 88 / 100;
			bool down = alongX ? entry.At.X * 2 < sizeX : entry.At.Z * 2 < sizeZ, solid = !design.Has(AreaWays.Isles);
			var laid = new List<Cell>[count];
			for (int i = 0; i < count; i++)
			{
				laid[i] = new List<Cell>();
			}
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int v = alongX ? x : z, u = alongX ? z : x;
					// Their edges are not quite straight, and some stand further out than others.
					int at = v * 8 + (design.Wild < 20 ? 0 : (SculptNoise.Whole(u * 16, 0, 60, seed + 31) - 32768) * 24 >> 16), each = all * 8 / count;
					int stair = Math.Max(0, Math.Min(count - 1, at / each)), order = down ? stair : count - 1 - stair;
					if (at - stair * each >= each - 8 && stair < count - 1 || SculptNoise.Whole(x * 16, z * 16, 50, seed + 32) > 47000)
					{
						continue;
					}
					int high = Math.Max(Foot, Foot + (top - Foot) * (count - 1 - order) / count + 2) & ~1;
					if (PutFlat(x, z, high, solid))
					{
						laid[order].Add(new Cell(x, high, z));
					}
				}
			}
			foreach (List<Cell> one in laid)
			{
				for (int k = 0; k < 4 && one.Count > 0; k++)
				{
					Cell at = random.Pick(one);
					Great(at.X, at.Z, at.Y);
				}
			}
		}

		private void Switchback()
		{
			int high = From;
			for (int cliff = 0; cliff < 3 && high > Foot + 6; cliff++)
			{
				int best = 0, bestX = 0, bestZ = 0, bestSide = 0, bestCells = 0, upper = high >> 2, lower = Math.Max(Foot >> 2, upper - 18);
				for (int tries = 0; tries < 160; tries++)
				{
					int x = random.Range(1, sizeX - 2), z = random.Range(1, sizeZ - 2), side = random.Range(0, 1), aside = 1 - side, cells = 0;
					while (cells < 13 && Open(x + Sides.X[side] * cells, z + Sides.Z[side] * cells, aside, upper, lower))
					{
						cells++;
					}
					int near = Math.Min(Deep(x, z, (upper + lower) / 2), Deep(x + Sides.X[side] * Math.Max(0, cells - 1), z + Sides.Z[side] * Math.Max(0, cells - 1), (upper + lower) / 2));
					int score = cells * 6 - near * 5 + random.Range(0, 5);
					if (cells >= 6 && score > best)
					{
						(best, bestX, bestZ, bestSide, bestCells) = (score, x, z, side, cells);
					}
				}
				if (best == 0)
				{
					return;
				}
				int to = bestSide, over = 1 - bestSide, px = bestX, pz = bestZ;
				bool outer = false;
				PutFlat(px, pz, high, false);
				Great(px, pz, high);
				for (int flight = 0; flight < 14 && high >> 2 > lower && high > Foot; flight++)
				{
					Road(ref px, ref pz, ref high, to, bestCells - 2, 2, 0, 0);
					Road(ref px, ref pz, ref high, to, 1, 0, 0, 0);
					// The landing, and over to the other of its two lanes.
					int across = outer ? Sides.Back(over) : over;
					Great(px, pz, high);
					Road(ref px, ref pz, ref high, across, 1, 0, 0, 0);
					outer = !outer;
					to = Sides.Back(to);
				}
			}
		}

		/// <summary>Whether a column and the two beside it are free between two heights.</summary>
		private bool Open(int x, int z, int aside, int upper, int lower)
		{
			for (int k = 0; k < 2; k++)
			{
				int px = x + Sides.X[aside] * k, pz = z + Sides.Z[aside] * k;
				if (!Air(px, pz, upper + 1) || !Air(px, pz, lower) || kept[Column(px, pz)])
				{
					return false;
				}
				foreach (Deck deck in decks[Column(px, pz)])
				{
					if (deck.Level > lower - Apart && deck.Level < upper + Apart)
					{
						return false;
					}
				}
			}
			return true;
		}

		private void Towers()
		{
			int wanted = random.Range(3, 5) + (sizeX * sizeZ > 1300 ? 1 : 0), start = From, gap = Math.Max(10, (start - Foot) / random.Range(5, 8));
			var feet = new List<(int x, int z, int wide, int top)>();
			for (int tries = 0; tries < 220 && feet.Count < wanted; tries++)
			{
				int x = random.Range(2, sizeX - 3), z = random.Range(2, sizeZ - 3), wide = random.Range(1, 2);
				if (Deep(x, z, Top / 2) < wide + 2 || Near(x, z, wide) || feet.Exists(foot => Math.Abs(foot.x - x) + Math.Abs(foot.z - z) < 7 + foot.wide + wide - tries / 60))
				{
					continue;
				}
				feet.Add((x, z, wide, feet.Count == 0 ? start : start - gap * random.Range(0, 2)));
			}
			for (int level = start, storey = 0; level > Foot; level -= gap, storey++)
			{
				foreach ((int x, int z, int wide, int top) in feet)
				{
					if (level <= top && Disc(x, z, level, wide, !design.Has(AreaWays.Isles)))
					{
						Great(x, z, level);
					}
				}
				for (int a = 0; a < feet.Count; a++)
				{
					// To the nearest, and every other storey to the one after.
					var others = new List<(int far, int at)>();
					for (int b = 0; b < feet.Count; b++)
					{
						if (b != a)
						{
							others.Add((Math.Abs(feet[a].x - feet[b].x) + Math.Abs(feet[a].z - feet[b].z), b));
						}
					}
					others.Sort();
					int next = storey + a & 1;
					if (others.Count > next && level <= feet[a].top && level <= feet[others[next].at].top && random.Chance(0.75f))
					{
						Across(feet[a].x, feet[a].z, feet[others[next].at].x, feet[others[next].at].z, level);
					}
				}
			}
		}

		private bool Near(int x, int z, int wide)
		{
			for (int k = 0; k < 4; k++)
			{
				int px = x + Sides.X[k] * wide, pz = z + Sides.Z[k] * wide;
				if (!Within(px, pz) || kept[Column(px, pz)])
				{
					return true;
				}
			}
			return kept[Column(x, z)];
		}

		/// <summary>A level bridge, straight and once round a corner.</summary>
		private void Across(int x, int z, int toX, int toZ, int high)
		{
			bool first = random.Chance(0.5f);
			for (int part = 0; part < 2; part++)
			{
				bool alongX = part == 0 == first;
				int cells = alongX ? toX - x : toZ - z, side = alongX ? cells > 0 ? 1 : 3 : cells > 0 ? 0 : 2;
				Road(ref x, ref z, ref high, side, Math.Abs(cells), 0, 0, 0);
			}
		}

		/// <summary>A bridge from wall to wall along a line, wherever there is air for it.</summary>
		private void Beam(bool alongX, int line, int high, int wide)
		{
			int all = alongX ? sizeX : sizeZ, from = -1;
			for (int at = 0; at <= all; at++)
			{
				int x = alongX ? at : line, z = alongX ? line : at;
				bool open = at < all && Air(x, z, high >> 2);
				if (open && from < 0)
				{
					from = at;
				}
				if (open || from < 0)
				{
					continue;
				}
				if (at - from >= 5)
				{
					for (int i = from; i < at; i++)
					{
						for (int k = 0; k < wide; k++)
						{
							PutFlat(alongX ? i : line + k, alongX ? line + k : i, high, false);
						}
					}
					Great(alongX ? from : line, alongX ? line : from, high);
					Great(alongX ? (from + at) / 2 : line, alongX ? line : (from + at) / 2, high);
					Great(alongX ? at - 1 : line, alongX ? line : at - 1, high);
				}
				from = -1;
			}
		}

		private void Lattice()
		{
			int high = From - 2, gap = Math.Max(9, (high - Foot) / random.Range(6, 9));
			bool alongX = random.Chance(0.5f);
			for (int i = 0; high > Foot && i < 11; i++, high -= gap, alongX = !alongX)
			{
				int all = alongX ? sizeZ : sizeX, lines = random.Range(1, 2) + (all > 32 ? 1 : 0), wide = random.Chance(0.3f) ? 2 : 1;
				for (int k = 0; k < lines; k++)
				{
					int part = all / lines;
					Beam(alongX, Math.Min(all - 3, Math.Max(1, k * part + random.Range(part / 5, part * 4 / 5))), high, wide);
				}
			}
		}

		private void Ribs()
		{
			// Across the short way, one after another along the long one.
			int all = swapped ? sizeX : sizeZ, each = random.Range(4, 5), count = Math.Max(3, (all - 4) / each), start = From - 2;
			int stacks = Math.Max(1, Math.Min(5, (start - Foot) / (count * 4))), fall = Math.Max(1, (start - Foot) / (count * stacks));
			bool back = swapped ? entry.At.X * 2 > sizeX : entry.At.Z * 2 > sizeZ;
			int high = start;
			for (int stack = 0; stack < stacks; stack++, back = !back)
			{
				for (int i = 0; i < count && high > Foot; i++, high -= fall)
				{
					Beam(!swapped, 2 + (back ? count - 1 - i : i) * each, high, (i & 3) == 1 ? 2 : 1);
				}
			}
		}

		private void Chain()
		{
			int x = entry.At.X, z = entry.At.Z, high = From, y;
			int drop = Math.Max(2, Math.Min(9, (high - Foot) / 26));
			for (int leg = 0; leg < 12 && high > Foot; leg++)
			{
				// The next turn of it: far off, with nothing but air to it.
				int best = -1, toX = x, toZ = z;
				for (int k = 0; k < 24; k++)
				{
					int nx = random.Range(2, sizeX - 3), nz = random.Range(2, sizeZ - 3), far = Math.Abs(nx - x) + Math.Abs(nz - z);
					if (Deep(nx, nz, high >> 2) > 2 && far > best && far < (sizeX + sizeZ) * 2 / 3)
					{
						(best, toX, toZ) = (far, nx, nz);
					}
				}
				if (best < 6)
				{
					return;
				}
				int count = Math.Max(1, best / 5), fromX = x, fromZ = z;
				for (int i = 1; i <= count && high > Foot; i++)
				{
					high = Math.Max(Foot, high - drop - random.Range(-1, 1));
					y = high >> 2;
					x = fromX + (toX - fromX) * i / count + random.Range(-1, 1);
					z = fromZ + (toZ - fromZ) * i / count + random.Range(-1, 1);
					int wide = random.Range(design.PlaceLeast, Math.Max(1, design.PlaceMost)) + (i == count ? 1 : 0);
					if (Deep(x, z, y) > 1 && Fits(x, z, high) && Disc(x, z, high, wide, !design.Has(AreaWays.Isles) && random.Chance(0.4f)))
					{
						Great(x, z, high);
					}
				}
			}
		}

		private void Floors()
		{
			int start = entry.High * random.Range(74, 86) / 100, count = Math.Max(1, Math.Min(5, (start + 18) / 36)), gap = (start - Foot) / count;
			for (int i = 0; i < count; i++)
			{
				int high = Math.Max(Foot + 2, start - gap * i + random.Range(-2, 2)), y = high >> 2;
				var holes = new List<(int x, int z, int wide)>();
				for (int k = random.Range(2, 4); k > 0; k--)
				{
					holes.Add((random.Range(2, sizeX - 3), random.Range(2, sizeZ - 3), random.Range(3, 6)));
				}
				var laid = new List<Cell>();
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						bool hole = Deep(x, z, y) < 2 || SculptNoise.Whole(x * 16, z * 16, 74, seed + 40 + i) > 36500 + (design.Wild < 20 ? 3000 : 0);
						foreach ((int hx, int hz, int wide) in holes)
						{
							hole |= (hx - x) * (hx - x) + (hz - z) * (hz - z) <= wide * wide;
						}
						if (!hole && PutFlat(x, z, high, false))
						{
							laid.Add(new Cell(x, y, z));
						}
					}
				}
				for (int k = 0; k < 6 && laid.Count > 0; k++)
				{
					Cell at = random.Pick(laid);
					Great(at.X, at.Z, high);
				}
			}
		}
	}
}
