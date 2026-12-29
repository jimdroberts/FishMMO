using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What stands in a great area to be walked into, through and up onto.</summary>
	public enum MonumentKind : byte
	{
		None,
		/// <summary>Terraces with flights to and fro up their faces, a shrine on top, and passages, halls and a grave inside.</summary>
		Pyramid,
		/// <summary>A gate between two towers, an open court, a hall of columns, and the holy of holies behind it.</summary>
		Temple,
		/// <summary>Curtain walls to walk along, towers with stairs in them, a gatehouse, and a keep of many floors.</summary>
		Castle,
		/// <summary>One tower, floor over floor round a well, with balconies.</summary>
		Tower,
		/// <summary>Giant mushrooms: a stair in every stem, a hall under every cap, bridges between them.</summary>
		Mushrooms,
		/// <summary>Giant trees: a stair in every trunk, decks round it, huts on the decks, bridges from tree to tree.</summary>
		Trees,
	}

	/// <summary>What a building in a great area is made of.</summary>
	public enum MonumentStone : byte
	{
		/// <summary>Grey blocks and smooth mouldings, slates on its roofs.</summary>
		Grey,
		/// <summary>Warm yellow blocks.</summary>
		Yellow,
		/// <summary>White slabs with veins.</summary>
		White,
		/// <summary>Blue-black blocks.</summary>
		Dark,
		/// <summary>It grew: bark, boards and thatch.</summary>
		Bark,
		/// <summary>It grew too: the pale flesh of a stem and the dark skin of a cap.</summary>
		Flesh,
	}

	/// <summary>
	/// A building as cells, before it is set down in a great area: what is wall, what is walked on, what is air. Heights count
	/// from the ground it stands on; what lies under that is rock until something is cut from it.
	/// </summary>
	/// <remarks>Whole numbers only, as everything that is laid: a server and a browser build the same one.</remarks>
	internal sealed partial class Monument
	{
		internal enum Stuff : byte
		{
			/// <summary>Not of it: the air round it, or the rock under it.</summary>
			Out,
			Mass,
			Air,
			Floor,
			Step,
		}

		internal struct Part
		{
			public Stuff Is;
			/// <summary>As in <see cref="RoomCell"/>.</summary>
			public byte Rise, Climb, Side;
			/// <summary>No railing along its drops, and bare ground where nobody built anything.</summary>
			public bool Bare, Wild;
			/// <summary>A stair is here: nothing is cut into it or beside it.</summary>
			public bool Shut;
		}

		public readonly int SizeX, SizeZ;
		/// <summary>How many storeys of it lie under the ground, and how many over it.</summary>
		public readonly int Down, Up;
		private readonly Part[] parts;
		private readonly DungeonRandom random;
		/// <summary>Places in it for somebody or something; their heights count from the ground.</summary>
		public readonly List<RoomMark> Marks = new List<RoomMark>();
		/// <summary>Where one comes to it on the ground.</summary>
		public Cell Door;

		private Monument(int sizeX, int sizeZ, int down, int up, DungeonRandom random)
		{
			SizeX = sizeX;
			SizeZ = sizeZ;
			Down = down;
			Up = up;
			this.random = random;
			parts = new Part[sizeX * sizeZ * (down + up)];
			for (int i = 0; i < sizeX * sizeZ * down; i++)
			{
				parts[i].Is = Stuff.Mass;
			}
		}

		public bool Within(int x, int y, int z) => x >= 0 && z >= 0 && x < SizeX && z < SizeZ && y >= -Down && y < Up;

		public ref Part At(int x, int y, int z) => ref parts[((y + Down) * SizeZ + z) * SizeX + x];

		public Stuff Is(int x, int y, int z) => Within(x, y, z) ? At(x, y, z).Is : y < 0 ? Stuff.Mass : Stuff.Out;

		private Stuff Is(Cell c) => Is(c.X, c.Y, c.Z);

		// ── What a mason does ─────────────────────────────────────────

		private void Set(int x, int y, int z, Stuff what, bool bare = false)
		{
			if (Within(x, y, z))
			{
				At(x, y, z) = new Part { Is = what, Bare = bare };
			}
		}

		private void Fill(int x0, int z0, int x1, int z1, int y0, int y1)
		{
			for (int y = y0; y <= y1; y++)
			{
				for (int z = z0; z <= z1; z++)
				{
					for (int x = x0; x <= x1; x++)
					{
						Set(x, y, z, Stuff.Mass);
					}
				}
			}
		}

		/// <summary>A room: its floor on a storey, and so many storeys to its ceiling.</summary>
		private void Carve(int x0, int z0, int x1, int z1, int y, int high, bool bare = false)
		{
			for (int z = z0; z <= z1; z++)
			{
				for (int x = x0; x <= x1; x++)
				{
					Set(x, y, z, Stuff.Floor, bare);
					for (int k = 1; k < high; k++)
					{
						Set(x, y + k, z, Stuff.Air);
					}
				}
			}
		}

		/// <summary>What one walks on on top of a mass, with nothing over it.</summary>
		private void Pave(int x0, int z0, int x1, int z1, int y, bool bare = false)
		{
			for (int z = z0; z <= z1; z++)
			{
				for (int x = x0; x <= x1; x++)
				{
					Set(x, y, z, Stuff.Floor, bare);
				}
			}
		}

		/// <summary>A deck with nothing under it down to the ground, where one can walk below it.</summary>
		private void Deck(int x, int z, int y, bool bare = false)
		{
			if (!Within(x, y, z) || Is(x, y, z) != Stuff.Out)
			{
				return;
			}
			Set(x, y, z, Stuff.Floor, bare);
			for (int k = y - 1; k > 0 && Is(x, k, z) == Stuff.Out; k--)
			{
				Set(x, k, z, Stuff.Air);
			}
			if (Is(x, 0, z) == Stuff.Out)
			{
				Set(x, 0, z, Stuff.Floor, true);
				At(x, 0, z).Wild = true;
			}
		}

		/// <summary>
		/// A straight stair up from beside its lowest step, half a storey to a cell, through whatever is over it. Returns the
		/// cell its last step leads onto.
		/// </summary>
		/// <param name="inside">Whether there is a roof over it; else everything over it goes.</param>
		private Cell Stair(int x, int z, int y, int side, int storeys, bool inside, bool bare = false)
		{
			for (int k = 0; k < storeys * 2; k++, x += Sides.X[side], z += Sides.Z[side])
			{
				int at = y + (k >> 1);
				Set(x, at, z, Stuff.Step, bare);
				if (!Within(x, at, z))
				{
					continue;
				}
				ref Part step = ref At(x, at, z);
				step.Rise = (byte)((k & 1) * 2);
				step.Climb = 2;
				step.Side = (byte)side;
				step.Shut = true;
				for (int under = at - 1; under >= 0 && (under >= y || Is(x, under, z) == Stuff.Out); under--)
				{
					Set(x, under, z, Stuff.Mass);
				}
				if (inside)
				{
					Set(x, at + 1, z, Stuff.Air);
					At(x, at + 1, z).Shut = true;
				}
				else
				{
					for (int over = at + 1; over < Up; over++)
					{
						Set(x, over, z, Stuff.Out);
					}
				}
			}
			return new Cell(x, y + storeys, z);
		}

		/// <summary>
		/// A stair that winds round a pillar, three cells wide and two storeys to a turn, from one storey to another. Its south-west
		/// landing lies on every other storey from its foot, its north-east one on those between.
		/// </summary>
		/// <param name="mirror">1 when it winds the other way and those are its south-east and north-west ones, 2 for north-west and south-east.</param>
		private void Spiral(int fromX, int fromZ, int y, int storeys, int mirror, bool pillar = true)
		{
			bool flipX = (mirror & 1) != 0, flipZ = (mirror & 2) != 0;
			// Round it once: the landings, and what lies between them, climbing.
			int[] dx = { 0, 1, 2, 2, 2, 1, 0, 0 }, dz = { 0, 0, 0, 1, 2, 2, 2, 1 }, way = { 0, 1, 0, 0, 0, 3, 0, 2 };
			for (int k = 0; k <= storeys * 4; k++)
			{
				int at = k & 7, high = y * 4 + (k >> 1) * 2 + 0, side = way[at];
				int x = fromX + (flipX ? 2 - dx[at] : dx[at]), z = fromZ + (flipZ ? 2 - dz[at] : dz[at]);
				bool step = (at & 1) == 1;
				if (flipX && (side & 1) == 1 || flipZ && (side & 1) == 0)
				{
					side = Sides.Back(side);
				}
				if (step && k == storeys * 4)
				{
					break;
				}
				int storey = high >> 2;
				Set(x, storey, z, step ? Stuff.Step : Stuff.Floor);
				Set(x, storey + 1, z, Stuff.Air);
				ref Part part = ref At(x, storey, z);
				part.Rise = (byte)(high & 3);
				part.Climb = (byte)(step ? 2 : 0);
				part.Side = (byte)(step ? side : 0);
				part.Shut = step;
				At(x, storey + 1, z).Shut = true;
			}
			if (pillar)
			{
				Fill(fromX + 1, fromZ + 1, fromX + 1, fromZ + 1, y, y + storeys + 1);
			}
		}

		// ── Passages ──────────────────────────────────────────────────

		/// <summary>Whether a passage may be cut through a cell: solid all round but for floors on its own level, and rock over it.</summary>
		private bool May(int x, int y, int z)
		{
			if (Is(x, y, z) == Stuff.Floor)
			{
				return At(x, y, z).Rise == 0 && !At(x, y, z).Wild;
			}
			if (Is(x, y, z) != Stuff.Mass || !Within(x, y, z) || Is(x, y + 1, z) != Stuff.Mass || y > -Down && Is(x, y - 1, z) != Stuff.Mass)
			{
				return false;
			}
			for (int side = 0; side < 4; side++)
			{
				int nx = x + Sides.X[side], nz = z + Sides.Z[side];
				Stuff beside = Is(nx, y, nz);
				if (beside == Stuff.Out || beside == Stuff.Air || beside == Stuff.Step || beside == Stuff.Floor && At(nx, y, nz).Rise != 0)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>Cuts the cheapest passage from one place on a storey to another, along what is there where that helps. False when there is none.</summary>
		private bool Passage(Cell from, Cell to)
		{
			int y = from.Y, plane = SizeX * SizeZ;
			var cost = new int[plane];
			var came = new int[plane];
			Array.Fill(cost, int.MaxValue);
			var open = new SortedSet<(int cost, int at)>();
			int first = from.Z * SizeX + from.X, last = to.Z * SizeX + to.X;
			cost[first] = 0;
			came[first] = -1;
			open.Add((0, first));
			while (open.Count > 0)
			{
				(int value, int at) = open.Min;
				open.Remove((value, at));
				if (at == last)
				{
					break;
				}
				int x = at % SizeX, z = at / SizeX;
				for (int side = 0; side < 4; side++)
				{
					int nx = x + Sides.X[side], nz = z + Sides.Z[side], n = nz * SizeX + nx;
					if (!Within(nx, y, nz) || n != last && !May(nx, y, nz) || n == last && Is(nx, y, nz) != Stuff.Floor && !May(nx, y, nz))
					{
						continue;
					}
					int before = came[at], turn = before >= 0 && (at - before) != (n - at) ? 3 : 0;
					int next = value + turn + (Is(nx, y, nz) == Stuff.Floor ? 2 : 5 + (SculptNoise.Whole(nx * 16, nz * 16 + y * 40, 60, 31) * 4 >> 16));
					if (next < cost[n])
					{
						open.Remove((cost[n], n));
						cost[n] = next;
						came[n] = at;
						open.Add((next, n));
					}
				}
			}
			if (cost[last] == int.MaxValue)
			{
				return false;
			}
			for (int at = last; at >= 0; at = came[at])
			{
				if (Is(at % SizeX, y, at / SizeX) == Stuff.Mass)
				{
					Set(at % SizeX, y, at / SizeX, Stuff.Floor);
				}
			}
			return true;
		}

		/// <summary>Whether all of a block is solid, with a cell of rock round it: room for a chamber.</summary>
		private bool Solid(int x0, int z0, int x1, int z1, int y0, int y1)
		{
			for (int y = y0 - 1; y <= y1 + 1; y++)
			{
				for (int z = z0 - 1; z <= z1 + 1; z++)
				{
					for (int x = x0 - 1; x <= x1 + 1; x++)
					{
						bool edge = x < x0 || z < z0 || x > x1 || z > z1;
						Stuff there = Is(x, y, z);
						if (there != Stuff.Mass && !(edge && there == Stuff.Floor && y == y0))
						{
							return false;
						}
					}
				}
			}
			return true;
		}

		/// <summary>
		/// Fills a storey of a solid mass with chambers, a passage to each from what is there already, and a few more between
		/// them. What there is no room for is left out.
		/// </summary>
		/// <param name="hub">A place on that storey one gets to.</param>
		private void Chambers(int y, int high, Cell hub, int wanted, int x0, int z0, int x1, int z1)
		{
			var rooms = new List<Cell> { hub };
			for (int tries = 0; tries < wanted * 14 && rooms.Count <= wanted; tries++)
			{
				int wideX = random.Range(1, 5), wideZ = random.Range(wideX < 3 ? 3 : 1, 5), x = random.Range(x0, x1 - wideX + 1), z = random.Range(z0, z1 - wideZ + 1);
				if (x + wideX - 1 > x1 || z + wideZ - 1 > z1 || !Solid(x, z, x + wideX - 1, z + wideZ - 1, y, y + high - 1))
				{
					continue;
				}
				var to = new Cell(x + wideX / 2, y, z + wideZ / 2);
				Cell from = random.Pick(rooms);
				// First whether one gets there: a chamber nobody finds is none.
				if (!Passage(from, to))
				{
					continue;
				}
				Carve(x, z, x + wideX - 1, z + wideZ - 1, y, high);
				rooms.Add(to);
				Marks.Add(new RoomMark { Kind = random.Chance(0.35f) ? RoomMarkKind.Chest : RoomMarkKind.Foe, Cell = to });
			}
			for (int i = rooms.Count / 3; i > 0 && rooms.Count > 2; i--)
			{
				Passage(random.Pick(rooms), random.Pick(rooms));
			}
		}

		/// <summary>One of a kind in at most so much room, or null when that is too little for it.</summary>
		public static Monument Of(MonumentKind kind, int mostX, int mostZ, int mostUp, int down, DungeonRandom random)
		{
			switch (kind)
			{
				case MonumentKind.Pyramid: return Pyramid(mostX, mostZ, mostUp, down, random);
				case MonumentKind.Temple: return Temple(mostX, mostZ, mostUp, down, random);
				case MonumentKind.Castle: return Castle(mostX, mostZ, mostUp, down, random);
				case MonumentKind.Tower: return Tower(mostX, mostZ, mostUp, down, random);
				case MonumentKind.Mushrooms: return Grove(mostX, mostZ, mostUp, down, random, false);
				case MonumentKind.Trees: return Grove(mostX, mostZ, mostUp, down, random, true);
				default: return null;
			}
		}
	}
}
