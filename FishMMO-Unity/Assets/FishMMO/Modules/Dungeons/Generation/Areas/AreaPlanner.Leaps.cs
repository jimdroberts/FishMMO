using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// Bridges that are broken, stones to leap from one to the next, and doors one gets to in no other way. All of it besides the
	// ways on foot: who never leaps still comes everywhere the dungeon asks one to go.
	internal sealed partial class AreaPlanner
	{
		/// <summary>Where a way goes over nothing, by column and storey: nothing is laid there afterwards, nor right over or under it.</summary>
		private readonly HashSet<long> gaps = new HashSet<long>();
		/// <summary>From where to where one leaps; the cells' Y is the height in quarters.</summary>
		private readonly List<(Cell from, Cell to)> leaps = new List<(Cell, Cell)>();
		/// <summary>Whether the way being looked for may leap, and whether it may come down as it does, which nobody leaps back up.</summary>
		private bool leaping, dropping;
		/// <summary>How many quarters one leaps down at the most.</summary>
		internal const int Drop = 3;

		private bool Gapped(int x, int z, int y) => gaps.Contains(Key(Column(x, z), y));

		/// <summary>Whether one can leap over a cell: free air at the height one leaps from and over it, down to where one lands.</summary>
		private bool Gap(int x, int z, int from, int to)
		{
			int y = from >> 2;
			if (!Air(x, z, y) || !Air(x, z, y + 1) || !Air(x, z, to >> 2))
			{
				return false;
			}
			foreach (Deck deck in decks[Column(x, z)])
			{
				// Under one of rock there is rock, all the way down.
				if (deck.Level > (to >> 2) - Apart && (deck.Level < y + Apart || deck.Solid))
				{
					return false;
				}
			}
			// Where there is ground, one falls onto it and walks away.
			bool ground = design.Below == AreaBelow.Ground || design.Below == AreaBelow.Water;
			return !ground || walked.Contains(Key(Column(x, z), lowest[Column(x, z)] * 4));
		}

		/// <summary>Adds the leaps over one cell to a search.</summary>
		private void Leap(int at, int here, int x, int z, int high, int side, Place to)
		{
			int nx = x + Sides.X[side], nz = z + Sides.Z[side], mx = nx + Sides.X[side], mz = nz + Sides.Z[side];
			if (!Within(mx, mz) || !Within(nx, nz))
			{
				return;
			}
			for (int down = 0; down <= (dropping ? Drop : 0); down++)
			{
				int next = high - down;
				if (next < Least || !Gap(nx, nz, high, next))
				{
					continue;
				}
				bool flat = Flat(mx, mz, next);
				if (flat || Fits(mx, mz, next))
				{
					// Here one stone after another, there longer pieces with a break between them.
					int whim = SculptNoise.Whole(nx * 16 + high * 3, nz * 16, 60, seed + 9) * 40 >> 16;
					Reach(at, State(mx, mz, next, 0), here + 9 + whim + (flat ? 12 : 0), mx, mz, next, to);
				}
			}
		}

		/// <summary>Takes the railing off a deck one leaps from or to.</summary>
		private void Unrail(Cell at)
		{
			List<Deck> column = decks[Column(at.X, at.Z)];
			for (int i = 0; i < column.Count; i++)
			{
				if (column[i].High == at.Y)
				{
					Deck deck = column[i];
					deck.Bare = true;
					column[i] = deck;
				}
			}
		}

		private void Leaps()
		{
			Walk();
			Break();
			leaping = true;
			foreach (Place place in places)
			{
				if (place.Hard && !walked.Contains(Key(Column(place.At.X, place.At.Z), place.High)))
				{
					Way(place, false, false, 1000);
				}
			}
			Lone();
			dropping = true;
			Short();
			leaping = dropping = false;
			Courses();
			Walk();
		}

		/// <summary>Breaks bridges, wherever there is another way to all one has to get to.</summary>
		private void Break()
		{
			var able = new List<(int x, int z, int high, int side)>();
			for (int z = 1; z < sizeZ - 1; z++)
			{
				for (int x = 1; x < sizeX - 1; x++)
				{
					foreach (Deck deck in decks[Column(x, z)])
					{
						if (Built(Column(x, z)) || deck.Climb != 0 || deck.Gate || deck.Solid || firm.Contains(Key(Column(x, z), deck.High)) || deck.Level <= lowest[Column(x, z)] + 1)
						{
							continue;
						}
						for (int side = 0; side < 2; side++)
						{
							if (Flat(x + Sides.X[side], z + Sides.Z[side], deck.High) && Flat(x - Sides.X[side], z - Sides.Z[side], deck.High)
								&& !Beside(x + Sides.X[side + 1], z + Sides.Z[side + 1], deck.High) && !Beside(x - Sides.X[side + 1], z - Sides.Z[side + 1], deck.High))
							{
								able.Add((x, z, deck.High, side));
							}
						}
					}
				}
			}
			random.Shuffle(able);
			int wanted = Math.Max(2, able.Count * design.Broken / 100), tries = 0;
			var done = new List<Cell>();
			foreach ((int x, int z, int high, int side) in able)
			{
				if (wanted <= 0 || ++tries > 90)
				{
					break;
				}
				if (done.Exists(other => Math.Abs(other.X - x) + Math.Abs(other.Z - z) + Math.Abs(other.Y - high) / 4 < 4) || places.Exists(place => place.At.X == x && place.At.Z == z && place.High == high))
				{
					continue;
				}
				List<Deck> column = decks[Column(x, z)];
				int at = column.FindIndex(deck => deck.High == high);
				Deck was = column[at];
				column.RemoveAt(at);
				bool good = Gap(x, z, high, high);
				if (good)
				{
					Walk();
					foreach (Place place in places)
					{
						good &= !place.Gate && !place.Middle || place.Hard || walked.Contains(Key(Column(place.At.X, place.At.Z), place.High));
					}
				}
				if (!good)
				{
					column.Insert(at, was);
					continue;
				}
				gaps.Add(Key(Column(x, z), high >> 2));
				Cell a = new Cell(x + Sides.X[side], high, z + Sides.Z[side]), b = new Cell(x - Sides.X[side], high, z - Sides.Z[side]);
				leaps.Add((a, b));
				Unrail(a);
				Unrail(b);
				done.Add(new Cell(x, high, z));
				wanted--;
			}
			Walk();
		}

		/// <summary>Whether something one could walk on or off lies in a column at about a height.</summary>
		private bool Beside(int x, int z, int high)
		{
			foreach (Deck deck in decks[Column(x, z)])
			{
				if (deck.High <= high && high <= deck.High + deck.Climb)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Stones that stand alone, with something on them.</summary>
		private void Lone()
		{
			int wanted = 2 + sizeX * sizeZ * (6 + Top) / 6000;
			for (int tries = 0; wanted > 0 && tries < 60; tries++)
			{
				int x = random.Range(1, sizeX - 2), z = random.Range(1, sizeZ - 2), high = random.Range(Math.Max(Least, 6), Math.Max(8, entry.High + 4)), wide = random.Range(0, 1);
				if (Deep(x, z, high >> 2) < 2 || !Fits(x, z, high) || places.Exists(place => Math.Abs(place.At.X - x) + Math.Abs(place.At.Z - z) < 5 && Math.Abs(place.High - high) < 12))
				{
					continue;
				}
				int before = places.Count;
				if (!Disc(x, z, high, wide, false))
				{
					continue;
				}
				places.Add(new Place { At = new Cell(x, high >> 2, z), High = high, Hard = true });
				Way(places[before], false, false, 420);
				wanted--;
			}
		}

		/// <summary>How many leaps a course has at least and at the most.</summary>
		private const int CourseLeast = 4, CourseMost = 8;

		/// <summary>
		/// Courses of stones over the deep, each leap in sight of the next, with something worth it on the last stone. All of one
		/// lies at one height, so who turns back half way can.
		/// </summary>
		private void Courses()
		{
			if (isArena || mazeWall != null)
			{
				return;
			}
			var starts = new List<Cell>();
			for (int i = 0; i < decks.Length; i++)
			{
				foreach (Deck deck in decks[i])
				{
					if (deck.Climb == 0 && !deck.Gate && !Built(i) && deck.High >= Least && deck.Level > lowest[i] + 1 && Deep(i % sizeX, i / sizeX, deck.Level) >= 2 && walked.Contains(Key(i, deck.High)))
					{
						starts.Add(new Cell(i % sizeX, deck.High, i / sizeX));
					}
				}
			}
			var dice = new DungeonRandom(DungeonRandom.Mix((ulong)seed, 0xC0125EUL));
			dice.Shuffle(starts);
			int wanted = 1 + Top / 24, tries = 0;
			foreach (Cell start in starts)
			{
				if (wanted <= 0 || ++tries > 60)
				{
					break;
				}
				List<Cell> way = Course(start, dice.Range(CourseLeast, CourseMost), dice);
				if (way.Count <= CourseLeast)
				{
					continue;
				}
				for (int i = 1; i < way.Count; i++)
				{
					Cell a = way[i - 1], b = way[i];
					Put(b.X, b.Z, new Deck { High = b.Y, Bare = true });
					gaps.Add(Key(Column((a.X + b.X) / 2, (a.Z + b.Z) / 2), b.Y >> 2));
					leaps.Add((a, b));
				}
				Unrail(start);
				Cell last = way[way.Count - 1];
				places.Add(new Place { At = new Cell(last.X, last.Y >> 2, last.Z), High = last.Y, Hard = true });
				wanted--;
			}
		}

		/// <summary>The stones of a course from a floor out over the deep, that floor first; as many leaps as were found, no more than asked. The cells' Y is the height in quarters.</summary>
		private List<Cell> Course(Cell start, int leaps, DungeonRandom dice)
		{
			var way = new List<Cell> { start };
			var best = new List<Cell>(way);
			int high = start.Y, steps = 160;
			// Off every floor there is and off its own earlier stones: neither a step nor another leap cuts it short.
			bool Free(int x, int z)
			{
				if (!Fits(x, z, high) || Deep(x, z, high >> 2) < 2)
				{
					return false;
				}
				for (int side = 0; side < 4; side++)
				{
					for (int far = 1; far < 3; far++)
					{
						int nx = x + Sides.X[side] * far, nz = z + Sides.Z[side] * far;
						if (way.Exists(stone => stone.X == nx && stone.Z == nz && (far == 1 || stone != way[way.Count - 1])) || Within(nx, nz) && (nx != start.X || nz != start.Z) && Beside(nx, nz, high))
						{
							return false;
						}
					}
				}
				return true;
			}
			bool Go()
			{
				if (way.Count > best.Count)
				{
					best = new List<Cell>(way);
				}
				if (way.Count > leaps)
				{
					return true;
				}
				Cell at = way[way.Count - 1];
				int first = dice.Range(0, 3), turn = dice.Chance(0.5f) ? 1 : 3;
				for (int k = 0; k < 4 && steps > 0; k++, steps--)
				{
					int side = first + k * turn & 3, gx = at.X + Sides.X[side], gz = at.Z + Sides.Z[side], x = gx + Sides.X[side], z = gz + Sides.Z[side];
					if (!Within(x, z) || way.Exists(stone => stone.X == gx && stone.Z == gz) || !Gap(gx, gz, high, high) || !Free(x, z))
					{
						continue;
					}
					way.Add(new Cell(x, high, z));
					if (Go())
					{
						return true;
					}
					way.RemoveAt(way.Count - 1);
				}
				return false;
			}
			Go();
			return best;
		}

		/// <summary>Short ways down, from ledge to ledge: quicker than any stair, for who dares.</summary>
		private void Short()
		{
			int wanted = 1 + Top / 4;
			var from = places.FindAll(place => walked.Contains(Key(Column(place.At.X, place.At.Z), place.High)));
			for (int tries = 0; wanted > 0 && tries < 60 && from.Count > 3; tries++)
			{
				Place a = random.Pick(from), b = random.Pick(from);
				int far = Math.Abs(a.At.X - b.At.X) + Math.Abs(a.At.Z - b.At.Z), down = a.High - b.High;
				if (down < 10 || far > 26 || far < 3)
				{
					continue;
				}
				int before = leaps.Count;
				if (Way(b, false, false, far * 14 + down * 14 + 80, (x, z, high) => high == a.High && Math.Abs(x - a.At.X) <= 1 && Math.Abs(z - a.At.Z) <= 1) && leaps.Count > before + 1)
				{
					wanted--;
				}
			}
		}

		/// <summary>All one can get to and back from when one leaps as well as walks.</summary>
		private HashSet<long> Leapt()
		{
			Walk();
			var next = new Dictionary<long, List<long>>();
			var back = new Dictionary<long, List<long>>();
			void Join(long a, long b)
			{
				if (!next.TryGetValue(a, out List<long> to))
				{
					next[a] = to = new List<long>();
				}
				to.Add(b);
				if (!back.TryGetValue(b, out List<long> from))
				{
					back[b] = from = new List<long>();
				}
				from.Add(a);
			}
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					foreach (Deck deck in decks[Column(x, z)])
					{
						for (int side = 0; side < 4; side++)
						{
							int brink = Brink(deck, side), nx = x + Sides.X[side], nz = z + Sides.Z[side];
							if (brink < 0 || !Within(nx, nz))
							{
								continue;
							}
							foreach (Deck other in decks[Column(nx, nz)])
							{
								if (Brink(other, Sides.Back(side)) == brink)
								{
									Join(Key(Column(x, z), deck.High), Key(Column(nx, nz), other.High));
								}
							}
						}
					}
				}
			}
			foreach ((Cell a, Cell b) in leaps)
			{
				if (!Flat(a.X, a.Z, a.Y) || !Flat(b.X, b.Z, b.Y) || !Gap((a.X + b.X) / 2, (a.Z + b.Z) / 2, a.Y, b.Y))
				{
					continue;
				}
				Join(Key(Column(a.X, a.Z), a.Y), Key(Column(b.X, b.Z), b.Y));
				if (a.Y == b.Y)
				{
					Join(Key(Column(b.X, b.Z), b.Y), Key(Column(a.X, a.Z), a.Y));
				}
			}
			HashSet<long> All(Dictionary<long, List<long>> ways)
			{
				var seen = new HashSet<long>(walked);
				var open = new Queue<long>(walked);
				while (open.Count > 0)
				{
					if (ways.TryGetValue(open.Dequeue(), out List<long> to))
					{
						foreach (long one in to)
						{
							if (seen.Add(one))
							{
								open.Enqueue(one);
							}
						}
					}
				}
				return seen;
			}
			HashSet<long> all = All(next);
			all.IntersectWith(All(back));
			return all;
		}
	}
}
