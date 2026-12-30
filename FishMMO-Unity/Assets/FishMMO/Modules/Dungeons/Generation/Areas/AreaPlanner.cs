using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What is wanted of one great area: how large it is, in cells and storeys, and where its gates have to be.</summary>
	internal struct AreaWish
	{
		public int SizeX, SizeZ, Levels;
		/// <summary>The storey of its highest gate, and the storeys one comes in and goes on by.</summary>
		public int Top, In, Out;
		/// <summary>How many doors are wanted in its walls, at all heights.</summary>
		public int Gates;
		/// <summary>How much of what moves by itself is wanted, 0 none to 100.</summary>
		public int Moving;
	}

	/// <summary>
	/// Lays one great area as cells: first the hollow, then the places in it one wants to get to (gates in its walls, isles,
	/// pillars, the place of its landmark, its floor), and then a way to every one of them, each found from whatever can be
	/// walked already. So all of it can be reached and left again on foot, whatever the seed.
	/// </summary>
	/// <remarks>
	/// Whole numbers only: a server and a browser lay the same one. Heights are quarters of a storey from the area's lowest
	/// level. What comes out is a <see cref="RoomLayout"/>, as if somebody had drawn a room preset this large.
	/// </remarks>
	internal sealed partial class AreaPlanner
	{
		/// <summary>Something to stand on in a column of cells.</summary>
		private struct Deck
		{
			/// <summary>Its height; a step's is its low end's.</summary>
			public int High;
			/// <summary>For a step: how many quarters it climbs, and to which side. 0 for a flat one.</summary>
			public byte Climb, Side;
			/// <summary>Whether rock is wanted under it down to the bottom, whether its drops are left open, and whether a door may be here.</summary>
			public bool Solid, Bare, Gate;
			public int Level => High >> 2;
		}

		/// <summary>A place one wants to get to.</summary>
		private sealed class Place
		{
			public Cell At;
			public int High;
			/// <summary>A gate goes and its door with it when no way is found; so does an isle.</summary>
			public bool Gate, Middle, Ground;
			/// <summary>One gets there by leaping, and no other way.</summary>
			public bool Hard;
			/// <summary>It lies on the great ways the area is laid out by: these are joined before anything else.</summary>
			public bool Great;
			/// <summary>One stops there to look at the way on.</summary>
			public bool View;
		}

		/// <summary>How many storeys of air there are at least from one floor to the next over it.</summary>
		private const int Apart = 2;
		/// <summary>How many floors lie over one another in a column at the most.</summary>
		private readonly int mostDecks;

		private readonly AreaDesign design;
		private readonly AreaWish wish;
		private readonly int seed, sizeX, sizeZ, levels;
		private DungeonRandom random;
		private readonly bool[] hollow;
		/// <summary>By cell of the hollow: how many cells it is to its nearest wall on the same level; 0 in the rock.</summary>
		private readonly byte[] deep;
		private readonly List<Deck>[] decks;
		private readonly int[] lowest;
		/// <summary>The columns kept free for the landmark, from the bottom to the roof.</summary>
		private readonly bool[] kept;
		private readonly List<Place> places = new List<Place>();
		private readonly List<Cell> stands = new List<Cell>();
		private Place entry;
		private Cell? middle;
		/// <summary>The middle of the shaft kept free, and in its Y how wide that is.</summary>
		private Cell? core;

		/// <summary>The gate one is meant to come in by, in the layout's cells: high up, with all of it before one.</summary>
		public Cell Entry => entry.At;
		/// <summary>Where the landmark stands, when it has a place of its own.</summary>
		public Cell? Middle => middle;

		private AreaPlanner(AreaDesign design, in AreaWish wish, ulong seed, int storeys = 0)
		{
			this.design = design;
			this.wish = wish;
			this.seed = (int)(DungeonRandom.Mix(seed, 0xA4EA) & 0xFFFFF);
			sizeX = wish.SizeX;
			sizeZ = wish.SizeZ;
			levels = storeys > 0 ? storeys : Math.Max(5, wish.Levels);
			random = new DungeonRandom(DungeonRandom.Mix(seed, 0xA4EB));
			hollow = new bool[sizeX * sizeZ * levels];
			deep = new byte[hollow.Length];
			decks = new List<Deck>[sizeX * sizeZ];
			for (int i = 0; i < decks.Length; i++)
			{
				decks[i] = new List<Deck>(3);
			}
			lowest = new int[sizeX * sizeZ];
			kept = new bool[sizeX * sizeZ];
			mostDecks = Math.Max(3, Math.Min(24, levels / 3));
			Top = storeys > 0 ? wish.Top : Math.Max(2, Math.Min(levels - 4, wish.Top));
		}

		/// <summary>
		/// One great area, or null when these numbers leave no room for a way in and one out.
		/// </summary>
		/// <param name="planner">What it was laid by, for what stands where.</param>
		public static RoomLayout Lay(AreaDesign design, in AreaWish wish, ulong seed, out AreaPlanner planner)
		{
			// Every gate has a way of its own to it: with fewer of them the great ways are seen for what they are.
			int gates = design.Walk == AreaWalk.Strewn ? wish.Gates : Math.Max(7, wish.Gates * 7 / 10);
			planner = new AreaPlanner(design, wish, seed);
			RoomLayout layout = planner.Lay(gates);
			// A hall that is there for its building is laid again when that found no room in it, or no way led to it.
			for (int again = 1; again < 4 && !planner.HasItsMonument; again++)
			{
				var other = new AreaPlanner(design, wish, DungeonRandom.Mix(seed, 0xA4ED00UL + (ulong)again));
				RoomLayout another = other.Lay(gates);
				if (another != null && (layout == null || other.HasItsMonument))
				{
					planner = other;
					layout = another;
				}
			}
			return layout;
		}

		private RoomLayout Lay(int gates)
		{
			Hollow();
			Maze();
			Raise();
			Measure();
			MonumentFloors();
			MazeGround();
			if (!Gates(gates))
			{
				return null;
			}
			Shaft();
			Outlook();
			Centre();
			Pattern();
			Scatter();
			Join();
			Ground();
			More();
			Widen();
			Leaps();
			if (!Clear())
			{
				return null;
			}
			Overlook();
			Movers();
			return Finish();
		}

		// ── The hollow ────────────────────────────────────────────────

		private int Column(int x, int z) => z * sizeX + x;

		private bool Within(int x, int z) => x >= 0 && z >= 0 && x < sizeX && z < sizeZ;

		private bool Air(int x, int z, int y) => Within(x, z) && y >= 0 && y < levels && hollow[y * sizeX * sizeZ + Column(x, z)];

		private int Deep(int x, int z, int y) => Within(x, z) && y >= 0 && y < levels ? deep[y * sizeX * sizeZ + Column(x, z)] : 0;

		/// <summary>How wide a hollow is in 256ths of its widest: at eight heights from its bottom to its highest gate, and at the storeys over that.</summary>
		private static readonly (int[] under, int[] over)[] outlines =
		{
			(new[] { 206, 228, 242, 250, 256, 256, 256, 256 }, new[] { 252, 226, 172 }),
			(new[] { 250, 256, 256, 256, 256, 256, 256, 256 }, new[] { 256, 252, 236 }),
			(new[] { 84, 112, 140, 168, 196, 224, 250, 256 }, new[] { 256, 256, 256 }),
			(new[] { 256, 256, 256, 256, 256, 256, 256, 256 }, new[] { 236, 196, 136 }),
			(new[] { 176, 214, 238, 250, 256, 256, 256, 256 }, new[] { 250, 232, 200 }),
			(new[] { 220, 238, 250, 256, 256, 256, 256, 256 }, new[] { 254, 234, 190 }),
			(new[] { 256, 256, 256, 256, 256, 256, 256, 256 }, new[] { 256, 256, 256 }),
		};

		/// <summary>The storey of the highest gate: from there one looks up as well as down.</summary>
		private int Top { get; }

		private void Hollow()
		{
			(int[] outline, int[] above) = outlines[(int)design.Hollow];
			bool square = design.Hollow == AreaHollow.Hall || design.Hollow == AreaHollow.Bowl && design.Wild == 0;
			bool alongZ = sizeZ >= sizeX;
			long rx = sizeX - 1, rz = sizeZ - 1;
			bool drawn = design.Plan != AreaPlan.Own, straight = square || design.Form == SpaceForm.Built;
			Draw(new DungeonRandom(DungeonRandom.Mix((ulong)seed, 0xA4EC)));
			for (int y = 0; y < levels; y++)
			{
				int at = Math.Min(y, Top) * 7 * 256 / Top, k = Math.Min(6, at >> 8), part = at - (k << 8);
				long wide = outline[k] + ((outline[k + 1] - outline[k]) * part >> 8);
				if (y > Top)
				{
					// The vault: from the gate's width through the three over it, however many storeys that takes.
					int up = (y - Top) * 3 * 256 / (levels - 1 - Top), step = Math.Min(2, up >> 8), rest = Math.Min(256, up - (step << 8));
					int low = step == 0 ? outline[7] : above[step - 1];
					wide = low + ((above[step] - low) * rest >> 8);
				}
				if (design.Hollow == AreaHollow.Bowl)
				{
					// In steps two storeys high, each with a walk along it.
					int stage = y / 2 * 2;
					wide = Math.Min(256, 92 + 164L * stage / Math.Max(2, Top / 2 * 2));
				}
				wide = wide * Swell(y) / 256;
				(int leanX, int leanZ) = Lean(y);
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						if (y < Bottom(x, z) || leanX != 0 && !Within(x - leanX, z) || leanZ != 0 && !Within(x, z - leanZ))
						{
							hollow[y * sizeX * sizeZ + Column(x, z)] = false;
							continue;
						}
						long dx = 2 * (x - leanX) - (sizeX - 1), dz = 2 * (z - leanZ) - (sizeZ - 1);
						if (design.Hollow == AreaHollow.Rift)
						{
							// It winds: its middle goes from side to side along its length.
							int bend = SculptNoise.Whole((alongZ ? z : x) * 16, 40, 150, seed + 1) - 32768;
							long off = (long)bend * (alongZ ? sizeX : sizeZ) / 65536 * 7 / 10;
							dx -= alongZ ? off : 0;
							dz -= alongZ ? 0 : off;
						}
						// The share of the way out to the hollow's edge, squared: 65536 is on it.
						long far;
						if (square)
						{
							long ax = Math.Abs(dx) * 256 / rx, az = Math.Abs(dz) * 256 / rz, most = Math.Max(ax, az);
							far = most * most;
						}
						else
						{
							long wx = rx, wz = rz;
							if (design.Hollow == AreaHollow.Rift)
							{
								wx = alongZ ? rx * 13 / 20 : rx;
								wz = alongZ ? rz : rz * 13 / 20;
							}
							far = dx * dx * 65536 / (wx * wx) + dz * dz * 65536 / (wz * wz);
							if (design.Hollow == AreaHollow.Rift)
							{
								// Blunt ends: only its width narrows it until near them.
								long side = alongZ ? dx * dx * 65536 / (wx * wx) : dz * dz * 65536 / (wz * wz), end = alongZ ? dz * dz * 65536 / (wz * wz) : dx * dx * 65536 / (wx * wx);
								far = side + end * end / 65536 * end / 65536;
							}
						}
						int broad = SculptNoise.Whole(x * 16 + y * 5, z * 16 - y * 7, 92, seed + 2) - 32768, fine = SculptNoise.Whole(x * 16 - y * 9, z * 16 + y * 4, 40, seed + 3) - 32768;
						long uneven = 65536 + ((long)broad * 13 / 10 + fine / 2) * design.Wild / 100;
						bool open = drawn ? Drawn(x - leanX, z - leanZ, wide, uneven, straight) : far < wide * wide * uneven / 65536;
						if (open && !drawn && design.Hollow == AreaHollow.Ring)
						{
							// The body in its middle, thicker at its foot and its head.
							int from = Math.Abs(2 * y - (levels - 1));
							long core = 58 + 26L * from / Math.Max(1, levels - 1);
							open = far > core * core * uneven / 65536;
						}
						hollow[y * sizeX * sizeZ + Column(x, z)] = open;
					}
				}
			}
			OnePiece();
		}

		/// <summary>Leaves of it what hangs together, with no rock between the lowest and the highest of a column.</summary>
		private void OnePiece()
		{
			int plane = sizeX * sizeZ;
			for (int i = 0; i < plane; i++)
			{
				int low = -1, high = -1;
				for (int y = 0; y < levels; y++)
				{
					if (hollow[y * plane + i])
					{
						low = low < 0 ? y : low;
						high = y;
					}
				}
				if (high - low < 1)
				{
					// Not even a storey to stand in and one over it.
					low = high = -1;
				}
				for (int y = 0; y < levels; y++)
				{
					hollow[y * plane + i] = low >= 0 && y >= low && y <= high;
				}
			}
			var seen = new bool[hollow.Length];
			var best = new List<int>();
			for (int from = 0; from < hollow.Length; from++)
			{
				if (!hollow[from] || seen[from])
				{
					continue;
				}
				var part = new List<int> { from };
				seen[from] = true;
				for (int i = 0; i < part.Count; i++)
				{
					int y = part[i] / plane, z = part[i] % plane / sizeX, x = part[i] % sizeX;
					for (int way = 0; way < 6; way++)
					{
						int nx = way < 4 ? x + Sides.X[way] : x, nz = way < 4 ? z + Sides.Z[way] : z, ny = way == 4 ? y + 1 : way == 5 ? y - 1 : y;
						int n = ny * plane + Column(nx, nz);
						if (Air(nx, nz, ny) && !seen[n])
						{
							seen[n] = true;
							part.Add(n);
						}
					}
				}
				best = part.Count > best.Count ? part : best;
			}
			Array.Clear(hollow, 0, hollow.Length);
			foreach (int i in best)
			{
				hollow[i] = true;
			}
		}

		private void Measure()
		{
			int plane = sizeX * sizeZ;
			Array.Clear(deep, 0, deep.Length);
			var queue = new Queue<int>();
			for (int i = 0; i < plane; i++)
			{
				lowest[i] = -1;
			}
			for (int y = levels - 1; y >= 0; y--)
			{
				for (int z = 0; z < sizeZ; z++)
				{
					for (int x = 0; x < sizeX; x++)
					{
						if (!Air(x, z, y))
						{
							continue;
						}
						lowest[Column(x, z)] = y;
						for (int side = 0; side < 4; side++)
						{
							if (!Air(x + Sides.X[side], z + Sides.Z[side], y))
							{
								deep[y * plane + Column(x, z)] = 1;
								queue.Enqueue(y * plane + Column(x, z));
								break;
							}
						}
					}
				}
			}
			while (queue.Count > 0)
			{
				int i = queue.Dequeue(), y = i / plane, z = i % plane / sizeX, x = i % sizeX;
				for (int side = 0; side < 4; side++)
				{
					int nx = x + Sides.X[side], nz = z + Sides.Z[side], n = y * plane + Column(nx, nz);
					if (Air(nx, nz, y) && deep[n] == 0)
					{
						deep[n] = (byte)Math.Min(255, deep[i] + 1);
						queue.Enqueue(n);
					}
				}
			}
		}

		// ── What can be laid where ────────────────────────────────────

		/// <summary>The lowest anything lies: over what one must not fall into there is a storey, so that it is seen from everywhere and touched from nowhere.</summary>
		private int Least => design.Deadly ? 4 : 0;

		/// <summary>Whether a deck fits at a height: in the hollow with a storey of air over it, and clear of the others in its column.</summary>
		private bool Fits(int x, int z, int high)
		{
			int y = high >> 2;
			if (high < Least || !Within(x, z) || Built(Column(x, z), y) || alcove != null && alcove[Column(x, z)] || !Air(x, z, y) || !Air(x, z, y + 1) || gaps.Count > 0 && (Gapped(x, z, y - 1) || Gapped(x, z, y) || Gapped(x, z, y + 1)))
			{
				return false;
			}
			if (kept[Column(x, z)] && y > lowest[Column(x, z)] || InSight(Column(x, z), y) || mazeWell != null && mazeWell[Column(x, z)] && y < lowest[Column(x, z)] + Apart)
			{
				return false;
			}
			List<Deck> column = decks[Column(x, z)];
			int spans = 1 + (lowest[Column(x, z)] < y ? 1 : 0);
			foreach (Deck deck in column)
			{
				if (Math.Abs(deck.Level - y) < Apart)
				{
					if (Floored && Covers(x, z, high, deck))
					{
						continue;
					}
					return false;
				}
				spans += deck.Level > lowest[Column(x, z)] ? 1 : 0;
			}
			return spans <= mostDecks;
		}

		/// <summary>Whether there is a flat floor at exactly a height.</summary>
		private bool Flat(int x, int z, int high)
		{
			if (!Within(x, z))
			{
				return false;
			}
			foreach (Deck deck in decks[Column(x, z)])
			{
				if (deck.High == high && deck.Climb == 0)
				{
					return true;
				}
			}
			return false;
		}

		private void Put(int x, int z, Deck deck)
		{
			List<Deck> column = decks[Column(x, z)];
			if (Floored)
			{
				deck.Solid |= column.RemoveAll(low => Covers(x, z, deck.High, low)) > 0;
			}
			deck.Solid &= !SightUnder(Column(x, z), deck.Level) && (mazeWell == null || !mazeWell[Column(x, z)]);
			int at = 0;
			while (at < column.Count && column[at].High < deck.High)
			{
				at++;
			}
			column.Insert(at, deck);
		}

		private bool PutFlat(int x, int z, int high, bool solid)
		{
			if (Flat(x, z, high))
			{
				return true;
			}
			// Nothing wide lies right over the floor of a labyrinth: only steps come down onto it.
			if (!Fits(x, z, high) || mazeWall != null && high < (lowest[Column(x, z)] + Apart) * 4)
			{
				return false;
			}
			Put(x, z, new Deck { High = high, Solid = solid, Bare = !design.Has(AreaWays.Rails) });
			return true;
		}

		// ── Where one wants to get to ─────────────────────────────────

		private bool Gates(int wanted)
		{
			int top = Top;
			// The way in is the highest there is; the others go down from there, the last of them to the bottom.
			var spots = new List<(Cell at, int side)>();
			var chosen = new List<(Cell at, int side)>();
			// And some that only who leaps gets to.
			int hard = 1 + top / 5, feet = 0;
			for (int i = 0, misses = 0; i < wanted + hard && misses < wanted * 2 + 6; i++)
			{
				// Where one comes in from the room before, and where one goes on to the next, there has to be one.
				int pass = i == 1 ? wish.In : i == 2 ? wish.Out : -1;
				if (pass >= 0 && (pass > top || pass < mazeFoot || chosen.Exists(gate => Math.Abs(gate.at.Y - pass) <= 1)))
				{
					continue;
				}
				int level = i == 0 ? top : pass >= 0 ? pass : i < wanted ? top - (i - 2) * (top - mazeFoot) / Math.Max(1, wanted - 3) : random.Range(mazeFoot + 1, top);
				bool found = false;
				for (int off = 0; off < (i == 0 ? top : pass >= 0 ? 3 : 4) && !found; off++)
				{
					int y = i == 0 ? level - off : level + ((off & 1) == 0 ? off / 2 : -(off + 1) / 2);
					if (y < 0 || y > top)
					{
						continue;
					}
					spots.Clear();
					FindGates(y, spots);
					int best = -1;
					(Cell at, int side) pick = default;
					for (int k = 0; k < 14 && spots.Count > 0; k++)
					{
						(Cell at, int side) one = random.Pick(spots);
						int near = 400;
						foreach ((Cell other, int _) in chosen)
						{
							int far = Math.Abs(other.X - one.at.X) + Math.Abs(other.Z - one.at.Z) + Math.Abs(other.Y - one.at.Y) * 2;
							near = Math.Min(near, far);
						}
						near += random.Range(0, 3);
						if (near > best)
						{
							best = near;
							pick = one;
						}
					}
					if (best >= (chosen.Count > 0 ? 6 : 0) && Balcony(pick.at, pick.side))
					{
						chosen.Add(pick);
						found = true;
						places[places.Count - 1].Hard = i >= wanted;
						feet += i < wanted ? 1 : 0;
					}
				}
				if (!found)
				{
					if (i == 0)
					{
						return false;
					}
					misses++;
				}
			}
			return feet >= 2;
		}

		/// <summary>Where on a level a door could be: a cell at a straight bit of wall with solid rock behind it.</summary>
		private void FindGates(int y, List<(Cell, int)> into)
		{
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					if (!Fits(x, z, y * 4))
					{
						continue;
					}
					for (int side = 0; side < 4; side++)
					{
						int back = Sides.Back(side), along = side + 1 & 3;
						bool good = (mazeWall != null && Flat(x, z, y * 4) || Fits(x + Sides.X[back], z + Sides.Z[back], y * 4)) && Air(x + Sides.X[along], z + Sides.Z[along], y) && Air(x - Sides.X[along], z - Sides.Z[along], y);
						for (int k = 1; good; k++)
						{
							int ox = x + Sides.X[side] * k, oz = z + Sides.Z[side] * k;
							if (!Within(ox, oz))
							{
								break;
							}
							// Nothing of the hollow behind it, there or right over or under, all the way out.
							good = !Built(Column(ox, oz)) && !Air(ox, oz, y) && !Air(ox, oz, y + 1) && !Air(ox, oz, y - 1);
						}
						if (good)
						{
							into.Add((new Cell(x, y, z), side));
						}
					}
				}
			}
		}

		/// <summary>The place before a gate, wide enough to stop and look.</summary>
		private bool Balcony(Cell at, int side)
		{
			int high = at.Y * 4, along = side + 1 & 3, back = Sides.Back(side);
			bool first = entry == null, solid = design.Has(AreaWays.Shelves);
			int deepTo = first ? 2 : 1, wide = first ? 2 : 1;
			for (int i = 0; i <= deepTo; i++)
			{
				for (int k = -wide; k <= wide; k++)
				{
					if (first && i == deepTo && Math.Abs(k) == wide)
					{
						continue;
					}
					PutFlat(at.X + Sides.X[back] * i + Sides.X[along] * k, at.Z + Sides.Z[back] * i + Sides.Z[along] * k, high, solid);
				}
			}
			if (!Flat(at.X, at.Z, high))
			{
				return false;
			}
			List<Deck> column = decks[Column(at.X, at.Z)];
			for (int i = 0; i < column.Count; i++)
			{
				if (column[i].High == high)
				{
					Deck gate = column[i];
					gate.Gate = true;
					column[i] = gate;
				}
			}
			var place = new Place { At = at, High = high, Gate = true };
			places.Add(place);
			entry = entry ?? place;
			return true;
		}

		/// <summary>
		/// Keeps a shaft of air for the landmark, as wide as the hollow allows and near its middle: no way goes through it, so that
		/// it can be large and is seen from everywhere.
		/// </summary>
		private void Shaft()
		{
			if (design.Middle < 0 || design.Mark == AreaMark.None && design.Landmark == null)
			{
				return;
			}
			int across = Math.Min(sizeX, sizeZ) - (design.Hollow == AreaHollow.Rift ? 7 : 0), bottom = int.MaxValue;
			for (int i = 0; i < lowest.Length; i++)
			{
				bottom = lowest[i] >= 0 ? Math.Min(bottom, lowest[i]) : bottom;
			}
			for (int wide = across >= 29 ? 3 : across >= 20 ? 2 : 1; wide > 0; wide--)
			{
				int best = int.MaxValue, bestX = 0, bestZ = 0;
				for (int z = wide; z < sizeZ - wide; z++)
				{
					for (int x = wide; x < sizeX - wide; x++)
					{
						// Beside its middle rather than in it, and never close to a wall where the most ways are.
						int score = Math.Abs(2 * x - sizeX + 1) + Math.Abs(2 * z - sizeZ + 1) + random.Range(0, 9) - 3 * Math.Min(wide + 4, Deep(x, z, Math.Max(bottom, Top / 3)));
						if (score < best && Shaft(x, z, wide, bottom))
						{
							best = score;
							bestX = x;
							bestZ = z;
						}
					}
				}
				if (best == int.MaxValue)
				{
					continue;
				}
				for (int z = -wide; z <= wide; z++)
				{
					for (int x = -wide; x <= wide; x++)
					{
						kept[Column(bestX + x, bestZ + z)] |= x * x + z * z <= wide * wide + 1;
					}
				}
				core = new Cell(bestX, wide, bestZ);
				return;
			}
		}

		/// <summary>Whether all of a round shaft is free, from the bottom to over the highest gate or nearly.</summary>
		private bool Shaft(int cx, int cz, int wide, int bottom)
		{
			for (int z = -wide; z <= wide; z++)
			{
				for (int x = -wide; x <= wide; x++)
				{
					if (x * x + z * z <= wide * wide + 1 && (decks[Column(cx + x, cz + z)].Count > (mazeWall != null ? 1 : 0) || lowest[Column(cx + x, cz + z)] != bottom || !Air(cx + x, cz + z, Top * 3 / 4)))
					{
						return false;
					}
				}
			}
			return true;
		}

		private void Centre()
		{
			if (design.Middle < 0)
			{
				return;
			}
			int high = entry.High * design.MiddleHigh / 100;
			Cell best = default;
			int least = int.MaxValue;
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int far = Math.Abs(2 * x - sizeX + 1) + Math.Abs(2 * z - sizeZ + 1);
					int at = Math.Max(high, lowest[Column(x, z)] * 4);
					if (far < least && Fits(x, z, at) && Deep(x, z, at >> 2) > 1)
					{
						least = far;
						best = new Cell(x, at, z);
					}
				}
			}
			if (least == int.MaxValue)
			{
				return;
			}
			if (Disc(best.X, best.Z, best.Y, design.Middle, !design.Has(AreaWays.Isles)))
			{
				places.Add(new Place { At = new Cell(best.X, best.Y >> 2, best.Z), High = best.Y, Middle = true });
				middle = new Cell(best.X, best.Y >> 2, best.Z);
			}
		}

		/// <summary>A round place, with what of it there is room for.</summary>
		private bool Disc(int cx, int cz, int high, int wide, bool solid)
		{
			if (!PutFlat(cx, cz, high, solid))
			{
				return false;
			}
			for (int z = -wide; z <= wide; z++)
			{
				for (int x = -wide; x <= wide; x++)
				{
					if ((x != 0 || z != 0) && x * x + z * z <= wide * wide + (wide > 1 ? 1 : 0) && random.Range(0, 9) < (x * x + z * z < wide * wide ? 10 : 8))
					{
						PutFlat(cx + x, cz + z, high, solid);
					}
				}
			}
			return true;
		}

		/// <summary>Isles and pillars all over the open.</summary>
		private void Scatter()
		{
			if (!design.Has(AreaWays.Isles) && !design.Has(AreaWays.Pillars))
			{
				return;
			}
			// More of them the higher it is, though not as many more: there has to be something to look down through.
			int wanted = sizeX * sizeZ * design.Places / 100 * 7 / 10 * Math.Min(50, 10 + Top) / (design.Walk == AreaWalk.Strewn ? 15 : 110), high = entry.High;
			for (int i = 0, tries = 0; i < wanted && tries < wanted * 12; tries++)
			{
				int x = random.Range(1, sizeX - 2), z = random.Range(1, sizeZ - 2), wide = random.Range(design.PlaceLeast, design.PlaceMost);
				// Most of them in the lower half of what can be looked down on.
				int at = Math.Min(random.Range(2, high), random.Range(2, high + 4));
				if (!Fits(x, z, at) || Deep(x, z, at >> 2) < wide + 2)
				{
					continue;
				}
				bool free = true;
				foreach (Place place in places)
				{
					int far = Math.Max(Math.Abs(place.At.X - x), Math.Abs(place.At.Z - z)), room = wide + (place.Middle ? design.Middle : 1) + 2;
					free &= far >= room || Math.Abs(place.High - at) >= 14 && far >= 2;
				}
				bool solid = design.Has(AreaWays.Pillars) && (!design.Has(AreaWays.Isles) || random.Chance(0.5f));
				if (!free || !Disc(x, z, at, wide, solid))
				{
					continue;
				}
				places.Add(new Place { At = new Cell(x, at >> 2, z), High = at });
				i++;
			}
		}
	}
}
