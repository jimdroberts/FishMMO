using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// The rooms of bosses and champions: a place to fight in, laid by numbers, and round it the ways the planner finds from its
	// gallery to its floor. Not a great area: it lies anywhere, and is built and lit as any other room.
	internal sealed partial class AreaPlanner
	{
		private ArenaWish arena;
		private bool isArena;

		/// <summary>Whether its floor is there before anything else is laid.</summary>
		private bool Floored => isArena || mazeWall != null;
		private bool[] wet;

		private static readonly AreaDesign arenas = new AreaDesign(0, "Arena", string.Empty)
		{
			Hollow = AreaHollow.Shaft, Walk = AreaWalk.Galleries, Below = AreaBelow.Ground, Ways = AreaWays.Shelves | AreaWays.Bridges | AreaWays.Rails, Middle = -1, Places = 0, Wild = 0, Loops = 0, Broken = 0,
		};

		private AreaPlanner(in ArenaWish wish, ulong seed) : this(arenas, new AreaWish { SizeX = wish.Reach * 2 + 3, SizeZ = (wish.Reach + (wish.Boss ? 4 : 3)) * 2 + 3, Levels = wish.Levels, Top = wish.Gallery, In = wish.Gallery > 0 ? wish.Gallery : wish.Foot >> 2, Out = wish.Foot >> 2 }, seed, wish.Levels)
		{
			arena = wish;
			isArena = true;
			wet = new bool[sizeX * sizeZ];
		}

		/// <summary>One of them, or null when these numbers leave no two ways into it.</summary>
		public static RoomLayout Lay(in ArenaWish wish, ulong seed) => new AreaPlanner(wish, seed).LayArena();

		private RoomLayout LayArena()
		{
			ArenaHollow();
			Measure();
			ArenaGround();
			if (!ArenaGates())
			{
				return null;
			}
			ArenaGallery();
			Join();
			if (!Clear())
			{
				return null;
			}
			int middleX = sizeX / 2, middleZ = SeatRow();
			if (decks[Column(middleX, middleZ)].Count == 0)
			{
				return null;
			}
			Cell seat = new Cell(middleX, decks[Column(middleX, middleZ)][0].Level, middleZ);
			RoomLayout layout = Finish();
			// Finish counts from the first cell there is.
			layout.Marks.Clear();
			layout.Marks.Add(new RoomMark { Kind = RoomMarkKind.Boss, Cell = new Cell(seat.X - cutX, seat.Y, seat.Z - cutZ) });
			ArenaExit(layout);
			return layout;
		}

		private int cutX, cutZ;

		/// <summary>The row whoever waits stands in: the middle, or near the far end where one climbs to him.</summary>
		private int SeatRow() => arena.Floor == ArenaFloor.Throne ? sizeZ / 2 + arena.Reach - Math.Max(2, arena.Room) - 1 : sizeZ / 2;

		// By column: whether it is of the alcove behind the seat, where nobody walks and the room's landmark stands.
		private bool[] alcove;

		/// <summary>Hollows out the alcove at the far end: a storey and more over the floor before it, wide and high.</summary>
		private void Alcove()
		{
			int half = arena.Boss ? 2 : 1, far = sizeZ / 2, low = 0, plane = sizeX * sizeZ;
			while (InArena(sizeX / 2, far + 1))
			{
				far++;
			}
			for (int dx = -half; dx <= half; dx++)
			{
				low = Math.Max(low, HighAt(sizeX / 2 + dx, far, out int climb, out _) + climb);
			}
			low = (low + 3 >> 2) + 1;
			int high = levels - (levels > 7 ? 2 : 1);
			if (high - low < 2)
			{
				return;
			}
			alcove = new bool[plane];
			for (int dx = -half; dx <= half; dx++)
			{
				for (int z = sizeZ / 2; z <= far + (arena.Boss ? 4 : 3) && z < sizeZ - 1; z++)
				{
					int x = sizeX / 2 + dx;
					if (InArena(x, z))
					{
						continue;
					}
					alcove[Column(x, z)] = true;
					for (int y = low; y <= high; y++)
					{
						hollow[y * plane + Column(x, z)] = true;
					}
				}
			}
		}

		private bool InArena(int x, int z)
		{
			int dx = Math.Abs(x - sizeX / 2), z0 = z - sizeZ / 2, dz = Math.Abs(z0), r = arena.Reach;
			bool Disc(int cx, int cz, int radius) => (dx - cx) * (dx - cx) * 4 + (z0 - cz) * (z0 - cz) * 4 <= (2 * radius + 1) * (2 * radius + 1);
			switch (arena.Plan)
			{
				case ArenaPlan.Round: return Disc(0, 0, r);
				case ArenaPlan.Eight: return dx <= r && dz <= r && dx + dz <= r * 3 / 2;
				case ArenaPlan.Cross: return dx <= r && dz <= r && Math.Min(dx, dz) <= Math.Max(arena.Room + 2, r / 2);
				case ArenaPlan.Quatrefoil: return Disc(r - r / 2, 0, r / 2) || Disc(0, r - r / 2, r / 2) || Disc(0, -(r - r / 2), r / 2) || dx <= r * 5 / 8 && dz <= r * 5 / 8;
				case ArenaPlan.Keyhole: return Disc(0, r / 4, r * 3 / 4) || z0 < 0 && z0 >= -r && dx <= Math.Max(2, r / 3);
				case ArenaPlan.Diamond: return dx <= r && dz <= r && dx + dz <= r + 2;
				case ArenaPlan.Nave: return dz <= r && dx <= Math.Max(arena.Room + 2, r * 5 / 8) && (z0 <= r * 5 / 8 || Disc(0, r * 3 / 8, r * 5 / 8));
				case ArenaPlan.Hexagon: return dz <= r * 7 / 8 && dx * 2 + dz <= r * 2;
				case ArenaPlan.Trefoil: return Disc(r - r / 2, r / 4, r / 2) || Disc(0, -(r - r / 2), r / 2) || dx <= r * 5 / 8 && z0 <= r * 5 / 8 && z0 >= -r / 2;
				default: return dx <= r && dz <= r;
			}
		}

		/// <summary>How far a cell is from where one fights: rings, as round as the room is.</summary>
		private int Ring(int x, int z)
		{
			int dx = Math.Abs(x - sizeX / 2), dz = Math.Abs(z - sizeZ / 2), far = Math.Max(dx, dz);
			if (arena.Floor == ArenaFloor.Throne)
			{
				// Rows, from the far end.
				return Math.Max(0, sizeZ / 2 + arena.Reach - z);
			}
			switch (arena.Plan)
			{
				case ArenaPlan.Round:
				case ArenaPlan.Keyhole:
				case ArenaPlan.Quatrefoil:
				case ArenaPlan.Trefoil:
					return Math.Max(far, (dx + dz) * 7 / 10);
				case ArenaPlan.Eight:
				case ArenaPlan.Hexagon:
				case ArenaPlan.Diamond:
					return Math.Max(far, (dx + dz) * 3 / 4);
				default:
					return far;
			}
		}

		// By ring: the height of its outer edge, and how much its steps climb inward there.
		private int[] ringHigh, ringClimb;
		private int flights, stairWide;

		/// <summary>Works out the rings of the floor from the walls inward.</summary>
		private void ArenaRings()
		{
			int most = sizeX + sizeZ, room = arena.Room + 1;
			ringHigh = new int[most];
			ringClimb = new int[most];
			var climbs = new List<int>();
			switch (arena.Floor)
			{
				case ArenaFloor.Dais: climbs.Add(2); break;
				case ArenaFloor.Pyramid: climbs.AddRange(new[] { 2, 0, 2, 0, 2, 0, 2, 0, 2 }); break;
				case ArenaFloor.Pit: climbs.AddRange(new[] { -2, -2 }); break;
				case ArenaFloor.Theatre: climbs.AddRange(new[] { -2, 0, -2, 0, -2, 0, -2 }); break;
				case ArenaFloor.Throne: climbs.AddRange(new[] { 2, 0, 0, 2, 0, 0, 2 }); break;
			}
			int reach = arena.Floor == ArenaFloor.Throne ? arena.Reach * 2 - 2 : arena.Reach - 2;
			room = arena.Floor == ArenaFloor.Throne ? Math.Max(4, arena.Room * 2 + 1) : room;
			while (climbs.Count > 0 && climbs.Count > reach - room)
			{
				// From the outermost inward: the last one has to be a climb.
				climbs.RemoveAt(climbs.Count - 1);
				while (climbs.Count > 0 && climbs[climbs.Count - 1] == 0)
				{
					climbs.RemoveAt(climbs.Count - 1);
				}
			}
			int all = 0;
			foreach (int climb in climbs)
			{
				all += climb;
			}
			// A pit is as deep as it became, not deeper: its lowest floor is the room's.
			int foot = all < 0 ? -all : arena.Foot, at = room + climbs.Count;
			arenaFoot = foot;
			for (int ring = most - 1; ring >= 0; ring--)
			{
				int index = at - ring;
				int climb = index >= 0 && index < climbs.Count ? climbs[index] : 0;
				ringHigh[ring] = foot;
				ringClimb[ring] = climb;
				foot += climb;
			}
			// Steps on all sides, on two or on one.
			flights = arena.Floor == ArenaFloor.Throne ? 4 : random.Range(0, 3) switch { 0 => 5, 1 => 10, _ => 15 };
			stairWide = arena.Floor == ArenaFloor.Throne ? Math.Max(1, arena.Reach / 4) : arena.Boss ? random.Range(1, 2) : random.Range(0, 1);
		}

		private int arenaFoot;

		/// <summary>Whether the steps lead through a cell, and to which side they go inward.</summary>
		private bool OnStairs(int x, int z, out int inward)
		{
			int dx = x - sizeX / 2, dz = z - sizeZ / 2;
			inward = arena.Floor == ArenaFloor.Throne ? 0 : Math.Abs(dz) >= Math.Abs(dx) ? dz > 0 ? 2 : 0 : dx > 0 ? 3 : 1;
			int aside = (inward & 1) == 0 ? Math.Abs(dx) : Math.Abs(dz);
			return aside <= stairWide && (arena.Floor == ArenaFloor.Throne || (flights >> inward & 1) != 0);
		}

		/// <summary>The height of the floor in a cell, and its step.</summary>
		private int HighAt(int x, int z, out int climb, out int side)
		{
			int ring = Ring(x, z);
			climb = side = 0;
			bool way = OnStairs(x, z, out int inward);
			if (arena.Floor == ArenaFloor.Moat)
			{
				int isle = arena.Room + 1;
				if (ring <= isle || ring > isle + 2 || way)
				{
					return 4;
				}
				// Out of the water beside every bridge.
				int dx = Math.Abs(x - sizeX / 2), dz = Math.Abs(z - sizeZ / 2), aside = Math.Min(dx, dz);
				if (ring == isle + 2 && aside == stairWide + 1 && Math.Max(dx, dz) == isle + 2)
				{
					climb = 2;
					side = Sides.Back(inward);
				}
				return 2;
			}
			int high = ringHigh[ring];
			if (ringClimb[ring] == 0)
			{
				return high;
			}
			if (!way)
			{
				// What lies outside of it goes on up to the face of the next.
				return high;
			}
			climb = Math.Abs(ringClimb[ring]);
			side = ringClimb[ring] > 0 ? inward : Sides.Back(inward);
			return Math.Min(high, high + ringClimb[ring]);
		}

		private bool Post(int x, int z)
		{
			int dx = Math.Abs(x - sizeX / 2), dz = Math.Abs(z - sizeZ / 2), off = arena.Room + 2;
			switch (arena.Posts)
			{
				case ArenaPosts.Four: return dx == off && dz == off;
				case ArenaPosts.Eight: return dx == off + 1 && dz == off - 1 || dz == off + 1 && dx == off - 1;
				case ArenaPosts.Row: return dx == off && (dz & 1) == (arena.Reach & 1) && dz >= (arena.Floor == ArenaFloor.Throne ? 0 : 2);
				default: return false;
			}
		}

		private void ArenaHollow()
		{
			ArenaRings();
			int plane = sizeX * sizeZ;
			for (int z = 1; z < sizeZ - 1; z++)
			{
				for (int x = 1; x < sizeX - 1; x++)
				{
					if (!InArena(x, z))
					{
						continue;
					}
					int low = HighAt(x, z, out int climb, out _) >> 2;
					bool flat = climb == 0;
					for (int side = 0; side < 4 && flat; side++)
					{
						// A pillar never stands before a step nor against a wall.
						flat = InArena(x + Sides.X[side], z + Sides.Z[side]);
						if (flat)
						{
							HighAt(x + Sides.X[side], z + Sides.Z[side], out int near, out _);
							flat = near == 0;
						}
					}
					if (flat && Post(x, z) && !OnStairs(x, z, out _))
					{
						continue;
					}
					for (int y = low; y < levels; y++)
					{
						hollow[y * plane + Column(x, z)] = true;
					}
				}
			}
			Alcove();
			OnePiece();
		}

		/// <summary>Lays the floor of one column.</summary>
		private void ArenaGround(int x, int z)
		{
			int high = HighAt(x, z, out int climb, out int side);
			decks[Column(x, z)].Insert(0, new Deck { High = high, Climb = (byte)climb, Side = (byte)side, Bare = true });
			wet[Column(x, z)] = arena.Floor == ArenaFloor.Moat && high == 2;
		}

		/// <summary>Whether steps may stand on a floor instead of over it: along the walls, and never where one comes in or goes on up.</summary>
		private bool Covers(int x, int z, int high, in Deck floor)
		{
			return floor.Level == lowest[Column(x, z)] && floor.Climb == 0 && !floor.Gate && high >= floor.High && (high >> 2) - floor.Level < Apart && !kept[Column(x, z)] && (!isArena || !wet[Column(x, z)] && !OnStairs(x, z, out _));
		}

		private void ArenaGround()
		{
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int i = Column(x, z);
					if (lowest[i] < 0 || alcove != null && alcove[i])
					{
						continue;
					}
					ArenaGround(x, z);
					// Nothing hangs over where one fights: the gallery and its flights keep to the walls.
					kept[i] = Deep(x, z, Math.Max(lowest[i], Math.Min(levels - 1, arena.Gallery))) > 2;
				}
			}
		}

		/// <summary>Where a gate can be on a storey, on the floor there is or on one that can be laid.</summary>
		private void ArenaSpots(int y, List<(Cell, int)> into)
		{
			bool Stand(int x, int z) => Flat(x, z, y * 4) || Fits(x, z, y * 4);
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					if (!Stand(x, z))
					{
						continue;
					}
					for (int side = 0; side < 4; side++)
					{
						int back = Sides.Back(side), along = side + 1 & 3;
						bool good = Air(x + Sides.X[back], z + Sides.Z[back], y) && Stand(x + Sides.X[along], z + Sides.Z[along]) && Stand(x - Sides.X[along], z - Sides.Z[along]);
						for (int k = 1; good; k++)
						{
							int ox = x + Sides.X[side] * k, oz = z + Sides.Z[side] * k;
							if (!Within(ox, oz))
							{
								break;
							}
							good = !Air(ox, oz, y) && !Air(ox, oz, y + 1) && !Air(ox, oz, y - 1);
						}
						if (good)
						{
							into.Add((new Cell(x, y, z), side));
						}
					}
				}
			}
		}

		private readonly List<(Cell at, int side)> gatesBelow = new List<(Cell, int)>();

		private bool ArenaGates()
		{
			var spots = new List<(Cell at, int side)>();
			var chosen = new List<(Cell at, int side)>();
			int foot = arenaFoot >> 2;
			for (int i = 0; i < arena.Above + arena.Below + 1; i++)
			{
				// Above first: that is the one that sees it all. One more below than are asked for is the way out.
				int y = i < arena.Above ? arena.Gallery : foot;
				if (i == 0 || i == arena.Above)
				{
					spots.Clear();
					ArenaSpots(y, spots);
				}
				int best = -1;
				(Cell at, int side) pick = default;
				foreach ((Cell at, int side) one in spots)
				{
					int near = 60;
					foreach ((Cell other, int _) in chosen)
					{
						near = Math.Min(near, Math.Abs(other.X - one.at.X) + Math.Abs(other.Z - one.at.Z) + (other.Y == one.at.Y ? 0 : 3));
					}
					// In the middle of a wall rather than in a corner.
					int aside = (one.side & 1) == 0 ? Math.Abs(one.at.X - sizeX / 2) : Math.Abs(one.at.Z - sizeZ / 2);
					near = near * 4 - aside + random.Range(0, 5);
					if (near > best)
					{
						best = near;
						pick = one;
					}
				}
				if (best < (chosen.Count == 0 ? 0 : 14) || !Balcony(pick.at, pick.side))
				{
					continue;
				}
				chosen.Add(pick);
				if (y == foot)
				{
					gatesBelow.Add(pick);
				}
			}
			return gatesBelow.Count >= 2;
		}

		/// <summary>The gallery: along as much of the walls as was asked for, from the gates up there.</summary>
		private void ArenaGallery()
		{
			if (arena.Gallery == 0)
			{
				return;
			}
			int high = arena.Gallery * 4, from = random.Range(0, 3);
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					int side = Math.Abs(z - sizeZ / 2) >= Math.Abs(x - sizeX / 2) ? z > sizeZ / 2 ? 0 : 2 : x > sizeX / 2 ? 1 : 3;
					if (Deep(x, z, arena.Gallery) == 1 && (side - from & 3) < arena.Round)
					{
						PutFlat(x, z, high, false);
					}
				}
			}
			// What does not hang together with a gate up there comes down again.
			Clip(high);
		}

		private void Clip(int high)
		{
			var joined = new HashSet<long>();
			foreach (Place place in places)
			{
				if (place.High == high)
				{
					joined.UnionWith(Spread(place, null, 200));
				}
			}
			for (int i = 0; i < decks.Length; i++)
			{
				int column = i;
				decks[i].RemoveAll(deck => deck.High == high && deck.Level > lowest[column] && !joined.Contains(Key(column, deck.High)));
			}
		}

		/// <summary>Of the gates below the one furthest from all others is the way out, once whoever waits here is dead.</summary>
		private void ArenaExit(RoomLayout layout)
		{
			int best = -1;
			Cell way = default;
			foreach ((Cell at, int _) in gatesBelow)
			{
				var own = new Cell(at.X - cutX, at.Y, at.Z - cutZ);
				if (!layout.Inside(own) || !layout.At(own).Door)
				{
					continue;
				}
				int near = 1000;
				foreach (Place place in places)
				{
					if (place.Gate && place.At != at)
					{
						near = Math.Min(near, Math.Abs(place.At.X - at.X) + Math.Abs(place.At.Z - at.Z) + Math.Abs(place.At.Y - at.Y));
					}
				}
				if (near > best)
				{
					(best, way) = (near, own);
				}
			}
			int doors = 0;
			for (int y = 0; y < layout.Levels; y++)
			{
				for (int z = 0; z < layout.SizeZ; z++)
				{
					for (int x = 0; x < layout.SizeX; x++)
					{
						doors += layout.At(x, y, z).Door ? 1 : 0;
					}
				}
			}
			if (best >= 0 && doors > 2)
			{
				layout.At(way).Door = false;
				layout.At(way).Exit = true;
			}
		}
	}
}
