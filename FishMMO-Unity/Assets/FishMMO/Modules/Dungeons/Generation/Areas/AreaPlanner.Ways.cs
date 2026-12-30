using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// The ways from place to place, and what is left of the area when they are laid.
	internal sealed partial class AreaPlanner
	{
		/// <summary>Where one can walk to on level and up and down steps, by column and height, from the way in.</summary>
		private readonly HashSet<long> walked = new HashSet<long>();

		// A search goes over places on the map, heights, and whether a step is being climbed and which way.
		private const int Turns = 5;
		/// <summary>How many places a search looks at before it gives up: what is not found by then is not worth the wait.</summary>
		private const int MostLooked = 150000;
		/// <summary>How many times more may be spent on one: through the one hole in a floor there is only one way, and all that lies under it hangs on that.</summary>
		private int patience = 5;
		/// <summary>
		/// How many states one hall looks at in all before it stops trying again: a crowded one would go on for half a minute,
		/// for a way or two more. Most halls never look at half as many.
		/// </summary>
		private const int Enough = 6000000;
		private int looks;
		private bool Weary => looks > Enough;
		private bool eager, gaveUp;
		private int heights;
		/// <summary>What the search of that round knows of a state: the least it costs to get there, and from where.</summary>
		private struct Known
		{
			public int Cost, Came, Round;
		}

		private Known[] known;
		/// <summary>How a way winds at each place and height, and one, once somebody asked.</summary>
		private byte[] winding;
		private int round;
		private readonly List<(int cost, int at)> heap = new List<(int, int)>();

		private int State(int x, int z, int high, int turn) => ((high * sizeZ + z) * sizeX + x) * Turns + turn;

		private static long Key(int column, int high) => (long)column << 16 | (uint)high;

		private void Push(int value, int at)
		{
			heap.Add((value, at));
			for (int i = heap.Count - 1; i > 0;)
			{
				int up = (i - 1) / 2;
				if (heap[up].cost < heap[i].cost || heap[up].cost == heap[i].cost && heap[up].at <= heap[i].at)
				{
					break;
				}
				(heap[up], heap[i]) = (heap[i], heap[up]);
				i = up;
			}
		}

		private (int cost, int at) Pop()
		{
			(int cost, int at) least = heap[0];
			heap[0] = heap[heap.Count - 1];
			heap.RemoveAt(heap.Count - 1);
			for (int i = 0; ;)
			{
				int a = i * 2 + 1, best = i;
				for (int k = a; k <= a + 1 && k < heap.Count; k++)
				{
					if (heap[k].cost < heap[best].cost || heap[k].cost == heap[best].cost && heap[k].at < heap[best].at)
					{
						best = k;
					}
				}
				if (best == i)
				{
					return least;
				}
				(heap[best], heap[i]) = (heap[i], heap[best]);
				i = best;
			}
		}

		private const int LeastGround = 10;

		/// <summary>What it costs to lay a way through a cell: along the walls or away from them, and never quite straight.</summary>
		private int Ground(int x, int z, int high, bool hug)
		{
			int far = Deep(x, z, high >> 2), at = (high * sizeZ + z) * sizeX + x;
			if (winding[at] == 0)
			{
				winding[at] = (byte)(1 + (SculptNoise.Whole(x * 16 + high * 3, z * 16, 44, seed + 5) * 9 >> 16));
			}
			int winds = winding[at] - 1;
			// In a labyrinth nothing but what has to climb goes over its floor.
			int over = mazeWall != null && high > lowest[Column(x, z)] * 4 && high < lowest[Column(x, z)] * 4 + 8 ? 40 : 0;
			return LeastGround + over + winds + (hug ? Math.Min(5, Math.Max(0, far - 1)) * 7 : far <= 1 ? 9 : 0);
		}

		/// <summary>
		/// Finds and lays the cheapest way from what can be walked already to a place, or to any of the ground. False, and nothing
		/// laid, when there is none for the cost.
		/// </summary>
		private bool Way(Place to, bool hug, bool solid, int most, Func<int, int, int, bool> from = null)
		{
			most += Math.Max(0, levels - 9) * 70;
			heights = levels * 4;
			known ??= new Known[sizeX * sizeZ * heights * Turns];
			winding ??= new byte[sizeX * sizeZ * heights];
			bool part = (from == null || taken != null) && !leaping;
			// Found hugging the walls, and found away from them, and neither could be laid: a third look would find one of the two again.
			// Not so in a labyrinth, whose floor is laid anew under a way that failed.
			bool along = false, away = false;
			for (int attempt = 0; attempt < (Weary ? 2 : part ? 9 : 3); attempt++)
			{
				int end = Search(to, hug, most, from);
				if (end < 0)
				{
					return false;
				}
				if (Dig(end, solid, part, out bool some))
				{
					return true;
				}
				if (some)
				{
					// It crossed over itself too low, a long way down. What there is of it stays, and the rest is looked for from its end.
					Walk();
					along = away = false;
					continue;
				}
				along |= hug;
				away |= !hug;
				if (along && away && mazeWall == null)
				{
					return false;
				}
				// Another day, another way.
				most += 40;
				hug = !hug;
			}
			return false;
		}

		private int Search(Place to, bool hug, int most, Func<int, int, int, bool> from)
		{
			round++;
			heap.Clear();
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					foreach (Deck deck in decks[Column(x, z)])
					{
						if (deck.Climb == 0 && walked.Contains(Key(Column(x, z), deck.High)) && (from == null || from(x, z, deck.High)))
						{
							int s = State(x, z, deck.High, 0);
							known[s] = new Known { Came = -1, Round = round };
							Push(Guess(x, z, deck.High, to), s);
						}
					}
				}
			}
			// Of short ways down there are many to be tried, and none that has to be found.
			int bound = dropping ? MostLooked / 10 : eager ? MostLooked * 6 : Weary ? MostLooked / 3 : MostLooked;
			for (int looked = 0; heap.Count > 0; looked++, looks++)
			{
				if (looked >= bound)
				{
					gaveUp = true;
					break;
				}
				(int value, int at) = Pop();
				int turn = at % Turns, rest = at / Turns, x = rest % sizeX, z = rest / sizeX % sizeZ, high = rest / (sizeX * sizeZ);
				int here = known[at].Cost;
				if (value > here + Guess(x, z, high, to))
				{
					continue;
				}
				if (turn == 0 && (aims != null ? aims.Contains(Key(Column(x, z), high)) : to.Ground ? Grounded(x, z, high) : x == to.At.X && z == to.At.Z && high == to.High))
				{
					return at;
				}
				if (here > most)
				{
					return -1;
				}
				for (int side = 0; side < 4; side++)
				{
					if (turn > 0 && turn - 1 != side)
					{
						continue;
					}
					int nx = x + Sides.X[side], nz = z + Sides.Z[side];
					if (!Within(nx, nz))
					{
						continue;
					}
					if (leaping && turn == 0)
					{
						Leap(at, here, x, z, high, side, to);
					}
					if (Flat(nx, nz, high))
					{
						if (taken != null && taken.ContainsKey(Key(Column(nx, nz), high)))
						{
							Meet(at, here, Key(Column(nx, nz), high), to);
							continue;
						}
						Reach(at, State(nx, nz, high, 0), here + (leaping ? 9 : 3), nx, nz, high, to);
						continue;
					}
					if (taken != null)
					{
						// Up and down the steps there are.
						foreach (Deck deck in decks[Column(nx, nz)])
						{
							if (deck.Climb > 0 && Brink(deck, Sides.Back(side)) == high && !taken.ContainsKey(Key(Column(nx, nz), deck.High)))
							{
								int beyond = Brink(deck, side);
								Reach(at, State(nx, nz, beyond, 1 + side), here + 4, nx, nz, beyond, to);
							}
						}
					}
					// What is known already at no more than the least it could cost from here needs no second look.
					if (!Better(State(nx, nz, high, 0), here + LeastGround) && Fits(nx, nz, high))
					{
						Reach(at, State(nx, nz, high, 0), here + Ground(nx, nz, high, hug) + (taken != null ? Close(nx, nz, high) : 0), nx, nz, high, to);
					}
					for (int climb = -2; climb <= 2; climb++)
					{
						int next = high + climb, low = Math.Min(high, next);
						if (climb == 0 || low < 0 || next >= heights - 4 || (low & 3) + Math.Abs(climb) > 4 || Better(State(nx, nz, next, 1 + side), here + LeastGround) || !Fits(nx, nz, low))
						{
							continue;
						}
						Reach(at, State(nx, nz, next, 1 + side), here + Ground(nx, nz, low, hug) + (Math.Abs(climb) == 2 ? 6 : 1), nx, nz, next, to);
					}
				}
			}
			return -1;
		}

		private bool Grounded(int x, int z, int high) => Flat(x, z, high) && high == lowest[Column(x, z)] * 4 && !walked.Contains(Key(Column(x, z), high));

		/// <summary>How far it is at a guess. In haste it guesses too much: what it finds then is not the cheapest, but it finds it a long way down.</summary>
		private int Guess(int x, int z, int high, Place to) => to.Ground ? high * 7 : haste * Afar(x, z, high, to) / 4;

		private int haste = 4;

		private static int Afar(int x, int z, int high, Place to) => Math.Max((Math.Abs(x - to.At.X) + Math.Abs(z - to.At.Z)) * 6, Math.Abs(high - to.High) * 7) + Math.Min(Math.Abs(x - to.At.X) + Math.Abs(z - to.At.Z), Math.Abs(high - to.High));

		/// <summary>Whether this search got to a state for no more than that already.</summary>
		private bool Better(int at, int value) => known[at].Round == round && known[at].Cost <= value;

		private void Reach(int from, int at, int value, int x, int z, int high, Place to)
		{
			if (Better(at, value))
			{
				return;
			}
			known[at] = new Known { Cost = value, Came = from, Round = round };
			Push(value + Guess(x, z, high, to), at);
		}

		/// <summary>Lays what a search found. All of it, or nothing, or when a part will do all of it up to where it cannot go on.</summary>
		private bool Dig(int end, bool solid, bool part, out bool some)
		{
			some = false;
			var way = new List<int>();
			for (int at = end; at >= 0; at = known[at].Came)
			{
				way.Add(at);
			}
			way.Reverse();
			var laid = new List<(int column, int high)>();
			// How much of it was laid when it last came to a flat place.
			int good = 0;
			var opened = new List<long>();
			var leapt = new List<(Cell from, Cell to)>();
			bool whole = true;
			for (int i = 1; i < way.Count && whole; i++)
			{
				int turn = way[i] % Turns, rest = way[i] / Turns, x = rest % sizeX, z = rest / sizeX % sizeZ, high = rest / (sizeX * sizeZ), before = way[i - 1] / Turns / (sizeX * sizeZ);
				int last = way[i - 1] / Turns, lastX = last % sizeX, lastZ = last / sizeX % sizeZ;
				if (taken != null && (taken.ContainsKey(Key(Column(x, z), high)) || turn > 0 && decks[Column(x, z)].Exists(deck => deck.High == Math.Min(high, before) && deck.Climb == Math.Abs(high - before))))
				{
					// On a way that is there, or a step that is.
					continue;
				}
				if (Math.Abs(x - lastX) + Math.Abs(z - lastZ) == 2)
				{
					// Over nothing.
					int gx = (x + lastX) / 2, gz = (z + lastZ) / 2;
					whole = Gap(gx, gz, before, high) && (Flat(x, z, high) || Fits(x, z, high));
					if (!whole)
					{
						break;
					}
					if (!Flat(x, z, high))
					{
						Put(x, z, new Deck { High = high, Bare = true });
						laid.Add((Column(x, z), high));
					}
					opened.Add(Key(Column(gx, gz), before >> 2));
					gaps.Add(Key(Column(gx, gz), before >> 2));
					leapt.Add((new Cell(lastX, before, lastZ), new Cell(x, high, z)));
					continue;
				}
				if (turn == 0 && Flat(x, z, high))
				{
					good = laid.Count;
					continue;
				}
				int low = Math.Min(high, before);
				whole = Fits(x, z, low);
				if (!whole)
				{
					break;
				}
				bool pier = design.Has(AreaWays.Piers) && (x + z) % 4 == 0;
				var deck = new Deck { High = low, Solid = solid && Deep(x, z, low >> 2) <= 2 || pier, Bare = !design.Has(AreaWays.Rails) };
				if (turn > 0)
				{
					deck.Climb = (byte)Math.Abs(high - before);
					deck.Side = (byte)(high > before ? turn - 1 : Sides.Back(turn - 1));
				}
				Put(x, z, deck);
				laid.Add((Column(x, z), low));
				good = turn == 0 ? laid.Count : good;
			}
			if (!whole)
			{
				some = part && good > 5;
				for (int i = some ? good : 0; i < laid.Count; i++)
				{
					(int column, int high) = laid[i];
					decks[column].RemoveAll(deck => deck.High == high);
					if (Floored && (decks[column].Count == 0 || decks[column][0].Level > lowest[column] + Apart))
					{
						if (isArena)
						{
							ArenaGround(column % sizeX, column / sizeX);
						}
						else
						{
							MazeGround(column);
						}
					}
				}
				foreach (long gap in opened)
				{
					gaps.Remove(gap);
				}
				return false;
			}
			foreach ((Cell a, Cell b) in leapt)
			{
				leaps.Add((a, b));
				Unrail(a);
				Unrail(b);
			}
			return true;
		}

		/// <summary>Walks from the way in over everything that joins.</summary>
		private void Walk()
		{
			walked.Clear();
			var open = new Queue<(int x, int z, int high)>();
			void Stand(int x, int z, int high)
			{
				if (walked.Add(Key(Column(x, z), high)))
				{
					open.Enqueue((x, z, high));
				}
			}
			Stand(entry.At.X, entry.At.Z, entry.High);
			while (open.Count > 0)
			{
				(int x, int z, int high) = open.Dequeue();
				Deck here = decks[Column(x, z)].Find(deck => deck.High == high);
				for (int side = 0; side < 4; side++)
				{
					int brink = Brink(here, side), nx = x + Sides.X[side], nz = z + Sides.Z[side];
					if (brink < 0 || !Within(nx, nz))
					{
						continue;
					}
					foreach (Deck next in decks[Column(nx, nz)])
					{
						if (Brink(next, Sides.Back(side)) == brink)
						{
							Stand(nx, nz, next.High);
						}
					}
				}
			}
		}

		private static int Brink(in Deck deck, int side) => deck.Climb == 0 ? deck.High : ((side ^ deck.Side) & 1) != 0 ? -1 : side == deck.Side ? deck.High + deck.Climb : deck.High;

		// ── Joining it all ────────────────────────────────────────────

		private void Join()
		{
			// Round the walls only where nothing greater leads through the middle.
			bool shelves = design.Has(AreaWays.Shelves) && (design.Walk == AreaWalk.Strewn || design.Walk == AreaWalk.Galleries || design.Walk == AreaWalk.Switchback || design.Walk == AreaWalk.Labyrinth);
			Walk();
			var great = places.FindAll(place => place.Great);
			great.Sort((a, b) => a.High != b.High ? b.High.CompareTo(a.High) : a.At.X != b.At.X ? a.At.X.CompareTo(b.At.X) : a.At.Z.CompareTo(b.At.Z));
			foreach (Place place in great)
			{
				Lead(place, false, false);
			}
			// Gates first, from the highest down and each from the last: that is the long way round the walls.
			var gates = places.FindAll(place => place.Gate && !place.Hard && place != entry);
			gates.Sort((a, b) => a.High != b.High ? b.High.CompareTo(a.High) : a.At.X != b.At.X ? a.At.X.CompareTo(b.At.X) : a.At.Z.CompareTo(b.At.Z));
			foreach (Place gate in gates)
			{
				Lead(gate, shelves, shelves);
			}
			// While there is still room for it.
			Twice();
			foreach (Place place in places)
			{
				if (!place.Gate)
				{
					Lead(place, false, false);
				}
			}
			foreach (Place place in places)
			{
				// Whoever was not reached at first may be now.
				if (!place.Hard)
				{
					Lead(place, false, false);
				}
			}
		}

		private void Lead(Place place, bool hug, bool solid)
		{
			if (walked.Contains(Key(Column(place.At.X, place.At.Z), place.High)))
			{
				return;
			}
			gaveUp = false;
			haste = place.Great ? 6 : 4;
			bool led = Way(place, hug, solid, 1400);
			if (!led && gaveUp && patience > 0 && !Weary)
			{
				patience--;
				eager = true;
				haste = 8;
				led = Way(place, hug, solid, 1400);
				eager = false;
			}
			haste = 4;
			if (led)
			{
				Walk();
			}
		}

		/// <summary>The bottom, where it is one to walk on.</summary>
		private void Ground()
		{
			if (design.Below != AreaBelow.Ground && design.Below != AreaBelow.Water)
			{
				return;
			}
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int low = lowest[Column(x, z)];
					if (low >= 0 && !Walled(Column(x, z)) && (mazeWall == null || decks[Column(x, z)].Count == 0 || decks[Column(x, z)][0].Level > low + Apart))
					{
						PutFlat(x, z, low * 4, false);
					}
				}
			}
			Walk();
			// As long as there is a wide piece of it nobody can walk to, a way to the nearest.
			for (int i = 0; i < 14 && Left(out int widest) && widest >= 5; i++)
			{
				if (!Way(new Place { Ground = true }, false, false, 1400 + Top * 60))
				{
					break;
				}
				Walk();
			}
		}

		/// <summary>Whether there is ground nobody can walk to, and how wide the widest piece of it is.</summary>
		private bool Left(out int widest)
		{
			widest = 0;
			var seen = new HashSet<int>();
			for (int i = 0; i < decks.Length; i++)
			{
				if (!Alone(i) || !seen.Add(i))
				{
					continue;
				}
				var part = new List<int> { i };
				for (int k = 0; k < part.Count; k++)
				{
					for (int side = 0; side < 4; side++)
					{
						int x = part[k] % sizeX + Sides.X[side], z = part[k] / sizeX + Sides.Z[side];
						if (Within(x, z) && Alone(Column(x, z)) && lowest[Column(x, z)] == lowest[i] && seen.Add(Column(x, z)))
						{
							part.Add(Column(x, z));
						}
					}
				}
				widest = Math.Max(widest, part.Count);
			}
			return widest > 0;
		}

		private bool Alone(int column) => lowest[column] >= 0 && Flat(column % sizeX, column / sizeX, lowest[column] * 4) && !walked.Contains(Key(column, lowest[column] * 4));

		/// <summary>Ways between places that are joined the long way round already.</summary>
		private void More()
		{
			int wanted = 1 + sizeX * sizeZ * design.Loops * (6 + Top) / (design.Walk == AreaWalk.Strewn ? 2800 : 14000);
			for (int tries = 0; wanted > 0 && tries < 24 + Top * 3 && places.Count > 3; tries++)
			{
				Place a = random.Pick(places), b = random.Pick(places);
				int far = Math.Abs(a.At.X - b.At.X) + Math.Abs(a.At.Z - b.At.Z);
				if (a == b || far > (sizeX + sizeZ) / 3 || far < 3 || Math.Abs(a.High - b.High) > far * 2 || !walked.Contains(Key(Column(b.At.X, b.At.Z), b.High)) || !walked.Contains(Key(Column(a.At.X, a.At.Z), a.High)))
				{
					continue;
				}
				// As if nothing were laid but the two: only what is right round the first counts as walked.
				int before = Laid();
				if (Way(b, false, false, far * 34 + 60, (x, z, high) => high == a.High && Math.Abs(x - a.At.X) <= 1 && Math.Abs(z - a.At.Z) <= 1))
				{
					wanted -= Laid() > before + 2 ? 1 : 0;
					Walk();
				}
			}
		}

		private int Laid()
		{
			int count = 0;
			foreach (List<Deck> column in decks)
			{
				count += column.Count;
			}
			return count;
		}

		/// <summary>Broadens the ways here and there, and out to the wall where there is only a crack between.</summary>
		private void Widen()
		{
			bool bridges = !design.Has(AreaWays.Shelves);
			var add = new List<(int x, int z, Deck deck)>();
			for (int pass = 0; pass < 2; pass++)
			{
				add.Clear();
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						foreach (Deck deck in decks[Column(x, z)])
						{
							if (deck.Climb != 0 || deck.Level == lowest[Column(x, z)] || !walked.Contains(Key(Column(x, z), deck.High)))
							{
								continue;
							}
							int here = Deep(x, z, deck.Level);
							for (int side = 0; side < 4; side++)
							{
								int nx = x + Sides.X[side], nz = z + Sides.Z[side], there = Deep(nx, nz, deck.Level);
								bool crack = there == 1 && here <= 2;
								bool broad = pass == 0 && !bridges && here <= 2 && there <= 3 && SculptNoise.Whole(nx * 16, nz * 16 + deck.High * 5, 58, seed + 6) > 30000;
								if (crack || broad)
								{
									add.Add((nx, nz, new Deck { High = deck.High, Solid = deck.Solid, Bare = deck.Bare }));
								}
							}
						}
					}
				}
				foreach ((int x, int z, Deck deck) in add)
				{
					if (!Flat(x, z, deck.High) && Fits(x, z, deck.High))
					{
						Put(x, z, deck);
					}
				}
				Walk();
			}
		}

		/// <summary>Takes away the steps that lead nowhere, where a road broke off half way up.</summary>
		private void Ends()
		{
			var open = new Queue<int>();
			for (int i = 0; i < decks.Length; i++)
			{
				open.Enqueue(i);
			}
			while (open.Count > 0)
			{
				int i = open.Dequeue(), x = i % sizeX, z = i / sizeX;
				if (decks[i].RemoveAll(deck => deck.Climb > 0 && (!Meets(x, z, deck, deck.Side) || !Meets(x, z, deck, Sides.Back(deck.Side)))) == 0)
				{
					continue;
				}
				for (int side = 0; side < 4; side++)
				{
					if (Within(x + Sides.X[side], z + Sides.Z[side]))
					{
						open.Enqueue(Column(x + Sides.X[side], z + Sides.Z[side]));
					}
				}
			}
			Walk();
		}

		/// <summary>Whether something joins a deck on a side.</summary>
		private bool Meets(int x, int z, in Deck deck, int side)
		{
			int brink = Brink(deck, side), nx = x + Sides.X[side], nz = z + Sides.Z[side];
			if (!Within(nx, nz))
			{
				return false;
			}
			foreach (Deck next in decks[Column(nx, nz)])
			{
				if (Brink(next, Sides.Back(side)) == brink)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Takes away what nobody can get to. False when too little is left to go through.</summary>
		private bool Clear()
		{
			Ends();
			HashSet<long> stays = Leapt();
			int plane = sizeX * sizeZ;
			bool ground = design.Below == AreaBelow.Ground || design.Below == AreaBelow.Water;
			for (int i = 0; i < plane; i++)
			{
				int column = i;
				decks[i].RemoveAll(deck => !stays.Contains(Key(column, deck.High)));
				if (!ground || lowest[i] < 0 || Walled(i) || Built(i) || alcove != null && alcove[i])
				{
					continue;
				}
				// Where the ground is no ground, rock stands on it up to whatever lies over it, or to the roof.
				if (decks[i].Count == 0)
				{
					for (int y = 0; y < levels; y++)
					{
						hollow[y * plane + i] = false;
					}
				}
				else if (decks[i][0].Level > lowest[i])
				{
					Deck low = decks[i][0];
					low.Solid = true;
					decks[i][0] = low;
				}
			}
			int gates = 0;
			foreach (Place place in places)
			{
				gates += place.Gate && walked.Contains(Key(Column(place.At.X, place.At.Z), place.High)) ? 1 : 0;
			}
			return gates >= 2;
		}

		// ── The layout ────────────────────────────────────────────────

		private RoomLayout Finish()
		{
			// Only as wide as it is: a plan is cut to what is in it.
			int fromX = sizeX, fromZ = sizeZ, toX = 0, toZ = 0;
			for (int i = 0; i < hollow.Length; i++)
			{
				if (hollow[i])
				{
					int x = i % sizeX, z = i % (sizeX * sizeZ) / sizeX;
					fromX = Math.Min(fromX, x);
					fromZ = Math.Min(fromZ, z);
					toX = Math.Max(toX, x);
					toZ = Math.Max(toZ, z);
				}
			}
			(cutX, cutZ) = (fromX, fromZ);
			Cell Own(Cell c) => new Cell(c.X - fromX, c.Y, c.Z - fromZ);
			var layout = new RoomLayout(toX - fromX + 1, toZ - fromZ + 1, levels) { NamedDoors = true };
			for (int z = fromZ; z <= toZ; z++)
			{
				for (int x = fromX; x <= toX; x++)
				{
					List<Deck> column = decks[Column(x, z)];
					for (int y = 0; y < levels; y++)
					{
						layout.At(x - fromX, y, z - fromZ).Use = Air(x, z, y) ? CellUse.Air : CellUse.Empty;
					}
					for (int i = 0; i < column.Count; i++)
					{
						Deck deck = column[i];
						ref RoomCell cell = ref layout.At(x - fromX, deck.Level, z - fromZ);
						cell.Use = deck.Climb > 0 ? CellUse.Step : CellUse.Floor;
						cell.Rise = (byte)(deck.High & 3);
						cell.Climb = deck.Climb;
						cell.StepSide = deck.Side;
						cell.Open = deck.Bare;
						cell.Wet = isArena && i == 0 && wet[Column(x, z)];
						if (Built(Column(x, z)) || !deck.Solid && !(deck.Level - lowest[Column(x, z)] == 1 && i == 0))
						{
							continue;
						}
						for (int y = deck.Level - 1; y >= 0 && (i == 0 || y > column[i - 1].Level + 1); y--)
						{
							if (i == 0)
							{
								layout.At(x - fromX, y, z - fromZ).Use = CellUse.Empty;
							}
						}
					}
				}
			}
			if (!LayFloors(layout, fromX, fromZ))
			{
				return null;
			}
			Dress(layout, fromX, fromZ);
			layout.FindCores();
			foreach (Place place in places)
			{
				bool foot = walked.Contains(Key(Column(place.At.X, place.At.Z), place.High));
				if (place.Gate && (foot || Flat(place.At.X, place.At.Z, place.High)))
				{
					layout.At(Own(place.At)).Door = true;
					layout.At(Own(place.At)).Far = !foot;
				}
				else if (!foot && !place.Gate && Flat(place.At.X, place.At.Z, place.High))
				{
					// Worth the leap.
					layout.Marks.Add(new RoomMark { Kind = RoomMarkKind.Chest, Cell = Own(place.At) });
				}
				else if (place.View && foot)
				{
					layout.Marks.Add(new RoomMark { Kind = RoomMarkKind.View, Cell = Own(place.At) });
				}
				else if (!place.Middle && !place.Gate && walked.Contains(Key(Column(place.At.X, place.At.Z), place.High)))
				{
					layout.Marks.Add(new RoomMark { Kind = place.At.Y * 2 > entry.At.Y ? RoomMarkKind.Lookout : RoomMarkKind.Foe, Cell = Own(place.At) });
				}
			}
			foreach (DungeonMover mover in movers)
			{
				DungeonMover own = mover;
				own.Space = -1;
				own.From = Own(mover.From);
				layout.Movers.Add(own);
			}
			entry.At = Own(entry.At);
			middle = middle.HasValue ? Own(middle.Value) : middle;
			return layout;
		}
	}
}
