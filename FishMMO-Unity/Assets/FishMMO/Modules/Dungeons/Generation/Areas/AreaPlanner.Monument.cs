using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// A building that stands in a great area. It is set down on level ground in the middle before any way is looked for; its
	// floors, inside and out, are floors like all others, so that what the planner promises holds for them as well: whatever
	// nobody could walk to is not there. Only that no way goes through it, over it or up against it but its own.
	internal sealed partial class AreaPlanner
	{
		private Monument monument;
		private int monumentX, monumentZ, monumentTurn;
		/// <summary>For the columns of the building and of the walk round it the storey under which nothing else is laid; 0 for all others.</summary>
		private int[] built;

		/// <summary>How many of the building's floors can be walked to.</summary>
		private int inside;

		/// <summary>Whether an area that is there for its building has one, with a way into it.</summary>
		private bool HasItsMonument => design.Walk != AreaWalk.Monument || monument != null && inside >= 40;

		private bool Built(int column) => built != null && built[column] > 0;

		/// <summary>Whether a storey of a column is the building's: ways pass well over it, and nowhere else.</summary>
		private bool Built(int column, int y) => built != null && y < built[column];

		/// <summary>A cell of the building in the area's own, and back; the building is turned by quarters.</summary>
		private void Turned(int x, int z, out int atX, out int atZ)
		{
			int w = monument.SizeX - 1, d = monument.SizeZ - 1;
			(int tx, int tz) = monumentTurn switch { 0 => (x, z), 1 => (z, w - x), 2 => (w - x, d - z), _ => (d - z, x) };
			atX = monumentX + tx;
			atZ = monumentZ + tz;
		}

		/// <summary>How many storeys a cap or a crown takes over the uppermost deck.</summary>
		private int Topped => design.Monument == MonumentKind.Mushrooms || design.Monument == MonumentKind.Trees ? 4 : 0;

		private int TurnedSide(int side) => side + monumentTurn & 3;

		private void Raise()
		{
			if (design.Walk != AreaWalk.Monument)
			{
				return;
			}
			var numbers = new DungeonRandom(DungeonRandom.Mix((ulong)seed, 0xA4EE));
			int plane = sizeX * sizeZ, under = Top >= 14 ? 7 : Top >= 9 ? 4 : 0;
			int foot = Level(3, under);
			// How far one can go up over the ground everywhere in a block, and the largest block there is.
			var free = new int[plane];
			for (int i = 0; i < plane; i++)
			{
				int y = foot;
				while (y < levels && Air(i % sizeX, i / sizeX, y))
				{
					y++;
				}
				free[i] = y - foot;
			}
			// Under the roof, as high as leaves some air over it.
			int most = levels - foot - 3;
			int turn = numbers.Range(0, 3);
			for (int k = 0; k < 52 && monument == null; k++)
			{
				// Lengthwise and crosswise at each size, before it gets smaller. A way down to its door needs ground beside it.
				int less = k / 2 + (design.Monument == MonumentKind.Castle ? 0 : 4);
				turn ^= k & 1;
				bool across = (turn & 1) != 0;
				int mostX = Math.Min(64, (across ? sizeZ : sizeX) - 4 - less), mostZ = Math.Min(64, (across ? sizeX : sizeZ) - 4 - less);
				if (mostX < 13 || mostZ < 13)
				{
					break;
				}
				Monument one = Monument.Of(design.Monument, mostX, mostZ, most, under, new DungeonRandom(DungeonRandom.Mix((ulong)seed, 0xA4EF00UL + (ulong)less)));
				if (one != null && Stands(one, turn, foot, free))
				{
					monument = one;
				}
			}
			if (monument == null)
			{
				return;
			}
			mazeFoot = foot;
			mazeWall = new bool[plane];
			built = new int[plane];
			int summit = monument.Up - 1 - Topped;
			for (int z = 0; z < monument.SizeZ; z++)
			{
				for (int x = 0; x < monument.SizeX; x++)
				{
					Turned(x, z, out int atX, out int atZ);
					int column = Column(atX, atZ), top = monument.Up - 1;
					while (top >= 0 && monument.Is(x, top, z) == Monument.Stuff.Out)
					{
						top--;
					}
					for (int y = -monument.Down; y <= top; y++)
					{
						Monument.Stuff there = monument.Is(x, y, z);
						if (foot + y < 0 || there == Monument.Stuff.Out)
						{
							continue;
						}
						hollow[(foot + y) * plane + column] = there != Monument.Stuff.Mass;
					}
					if (top < 0)
					{
						continue;
					}
					mazeWall[column] = monument.Is(x, top, z) == Monument.Stuff.Mass;
					for (int j = -1; j <= 1; j++)
					{
						for (int i = -1; i <= 1; i++)
						{
							if (Within(atX + i, atZ + j))
							{
								built[Column(atX + i, atZ + j)] = Math.Max(built[Column(atX + i, atZ + j)], foot + Math.Max(top + 14, summit + 4 + Topped));
							}
						}
					}
				}
			}
		}

		/// <summary>Looks for the place nearest the middle where a building has air over it and ground round it, and makes room for what little has none.</summary>
		private bool Stands(Monument one, int turn, int foot, int[] free)
		{
			bool across = (turn & 1) != 0;
			int wide = across ? one.SizeZ : one.SizeX, deep = across ? one.SizeX : one.SizeZ, best = int.MaxValue;
			monument = one;
			monumentTurn = turn;
			// How high each of its columns goes.
			var high = new int[wide * deep];
			monumentX = monumentZ = 0;
			for (int z = 0; z < one.SizeZ; z++)
			{
				for (int x = 0; x < one.SizeX; x++)
				{
					int top = one.Up - 1;
					while (top >= 0 && one.Is(x, top, z) == Monument.Stuff.Out)
					{
						top--;
					}
					Turned(x, z, out int atX, out int atZ);
					high[atZ * wide + atX] = top < 0 ? 1 : top + 3 + Topped;
				}
			}
			int bestX = 0, bestZ = 0;
			for (int z = 2; z + deep + 1 < sizeZ; z++)
			{
				for (int x = 2; x + wide + 1 < sizeX; x++)
				{
					int far = Math.Abs(2 * x + wide - sizeX) + Math.Abs(2 * z + deep - sizeZ);
					if (far >= best)
					{
						continue;
					}
					// Where a corner of it would stand in the rock, the hollow makes way; not for more than a little of it.
					int lacks = 0;
					for (int k = 0; k < high.Length && lacks * 16 <= high.Length; k++)
					{
						lacks += high[k] > 1 && free[Column(x + k % wide, z + k / wide)] < high[k] ? 1 : 0;
					}
					if (lacks * 16 <= high.Length)
					{
						best = far;
						bestX = x;
						bestZ = z;
					}
				}
			}
			monument = null;
			if (best == int.MaxValue)
			{
				return false;
			}
			monumentX = bestX;
			monumentZ = bestZ;
			for (int k = 0; k < high.Length; k++)
			{
				if (high[k] <= 1)
				{
					continue;
				}
				for (int j = -1; j <= 1; j++)
				{
					for (int i = -1; i <= 1; i++)
					{
						int column = Column(bestX + k % wide + i, bestZ + k / wide + j);
						for (int y = foot; free[column] < high[k] && y < Math.Min(levels, foot + high[k] + 1); y++)
						{
							hollow[y * sizeX * sizeZ + column] = true;
						}
					}
				}
			}
			return true;
		}

		/// <summary>Its floors, once the hollow is measured, and the ground before its door as a place one has to come to.</summary>
		private void MonumentFloors()
		{
			if (monument == null)
			{
				return;
			}
			for (int z = 0; z < monument.SizeZ; z++)
			{
				for (int x = 0; x < monument.SizeX; x++)
				{
					Turned(x, z, out int atX, out int atZ);
					int column = Column(atX, atZ), top = -1;
					for (int y = -monument.Down; y < monument.Up; y++)
					{
						Monument.Part part = monument.Is(x, y, z) == Monument.Stuff.Out ? default : monument.At(x, y, z);
						if (part.Is == Monument.Stuff.Mass)
						{
							top = foot(y) + 1;
						}
						if (part.Is != Monument.Stuff.Floor && part.Is != Monument.Stuff.Step)
						{
							continue;
						}
						decks[column].Add(new Deck { High = foot(y) * 4 + part.Rise, Climb = part.Climb, Side = (byte)TurnedSide(part.Side), Bare = true });
						top = foot(y);
					}
					if (monument.Is(x, 0, z) != Monument.Stuff.Out || top > mazeFoot)
					{
						lowest[column] = Math.Max(top, mazeFoot);
					}
					else if (Air(atX, atZ, mazeFoot))
					{
						// Only cut from the rock under it: over that is the ground of the hall.
						lowest[column] = mazeFoot;
						decks[column].Add(new Deck { High = mazeFoot * 4, Bare = !design.Has(AreaWays.Rails) });
					}
				}
			}
			int foot(int y) => mazeFoot + y;
			Turned(monument.Door.X, monument.Door.Z, out int doorX, out int doorZ);
			if (Within(doorX, doorZ) && Flat(doorX, doorZ, mazeFoot * 4))
			{
				places.Add(new Place { At = new Cell(doorX, mazeFoot, doorZ), High = mazeFoot * 4 });
			}
		}

		/// <summary>Whether a column's floor was laid with the building.</summary>
		private bool OfMonument(int column)
		{
			return monument != null && decks[column].Count > 0;
		}

		/// <summary>
		/// What of the building is in the layout and nobody could walk to is rock, and the rest is marked as made by hands, the
		/// air along its walls as well: there the rock is dressed.
		/// </summary>
		private void Dress(RoomLayout layout, int fromX, int fromZ)
		{
			if (monument == null)
			{
				return;
			}
			for (int z = 0; z < monument.SizeZ; z++)
			{
				for (int x = 0; x < monument.SizeX; x++)
				{
					Turned(x, z, out int atX, out int atZ);
					int cx = atX - fromX, cz = atZ - fromZ;
					if (cx < 0 || cz < 0 || cx >= layout.SizeX || cz >= layout.SizeZ)
					{
						continue;
					}
					bool stands = false;
					int over = Math.Max(lowest[Column(atX, atZ)], mazeFoot);
					for (int y = -monument.Down; y < monument.Up; y++)
					{
						int storey = mazeFoot + y;
						if (storey < 0 || storey >= levels)
						{
							continue;
						}
						Monument.Stuff there = monument.Is(x, y, z);
						ref RoomCell cell = ref layout.At(cx, storey, cz);
						if (cell.Use == CellUse.Floor || cell.Use == CellUse.Step)
						{
							stands = true;
							inside += monument.At(x, y, z).Is == Monument.Stuff.Floor ? 1 : 0;
						}
						else if (cell.Use == CellUse.Empty)
						{
							stands = false;
						}
						else if (!stands && storey < over)
						{
							cell.Use = CellUse.Empty;
						}
						if (there != Monument.Stuff.Out && there != Monument.Stuff.Mass && !monument.At(x, y, z).Wild)
						{
							cell.Made = cell.Use != CellUse.Empty;
						}
					}
				}
			}
			Unhang(layout, fromX, fromZ);
			// Whatever is wall now is so on its outside too.
			for (int k = monument.SizeX * monument.SizeZ * (monument.Up + monument.Down) - 1; k >= 0; k--)
			{
				int x = k % monument.SizeX, z = k / monument.SizeX % monument.SizeZ, y = k / (monument.SizeX * monument.SizeZ) - monument.Down, storey = mazeFoot + y;
				Turned(x, z, out int atX, out int atZ);
				int cx = atX - fromX, cz = atZ - fromZ;
				if (monument.Is(x, y, z) == Monument.Stuff.Out || storey < 0 || storey >= levels || cx < 0 || cz < 0 || cx >= layout.SizeX || cz >= layout.SizeZ || layout.At(cx, storey, cz).Use != CellUse.Empty)
				{
					continue;
				}
				for (int side = 0; side < 4; side++)
				{
					int nx = cx + Sides.X[side], nz = cz + Sides.Z[side];
					if (nx >= 0 && nz >= 0 && nx < layout.SizeX && nz < layout.SizeZ && layout.At(nx, storey, nz).Use != CellUse.Empty)
					{
						layout.At(nx, storey, nz).Made = true;
					}
				}
			}
			foreach (RoomMark mark in monument.Marks)
			{
				Turned(mark.Cell.X, mark.Cell.Z, out int atX, out int atZ);
				if (walked.Contains(Key(Column(atX, atZ), (mazeFoot + mark.Cell.Y) * 4)))
				{
					layout.Marks.Add(new RoomMark { Kind = mark.Kind, Cell = new Cell(atX - fromX, mazeFoot + mark.Cell.Y, atZ - fromZ) });
				}
			}
		}

		/// <summary>What is left of a wall over a hall with nothing under it, and nothing on most of its sides, comes down.</summary>
		private void Unhang(RoomLayout layout, int fromX, int fromZ)
		{
			bool gone = true;
			for (int round = 0; round < 12 && gone; round++)
			{
				gone = false;
				for (int k = 0; k < monument.SizeX * monument.SizeZ * (monument.Up + monument.Down); k++)
				{
					int x = k % monument.SizeX, z = k / monument.SizeX % monument.SizeZ, y = k / (monument.SizeX * monument.SizeZ) - monument.Down, storey = mazeFoot + y;
					Turned(x, z, out int atX, out int atZ);
					int cx = atX - fromX, cz = atZ - fromZ;
					if (monument.Is(x, y, z) == Monument.Stuff.Out || storey < 1 || storey >= levels || cx < 1 || cz < 1 || cx + 1 >= layout.SizeX || cz + 1 >= layout.SizeZ)
					{
						continue;
					}
					ref RoomCell cell = ref layout.At(cx, storey, cz);
					if (cell.Use != CellUse.Empty || layout.At(cx, storey - 1, cz).Use == CellUse.Empty)
					{
						continue;
					}
					int open = 0;
					for (int side = 0; side < 4; side++)
					{
						CellUse beside = layout.At(cx + Sides.X[side], storey, cz + Sides.Z[side]).Use;
						// Whoever walks beside it would have a drop there instead.
						open += beside == CellUse.Air ? 1 : beside == CellUse.Empty ? 0 : -9;
					}
					if (open >= 3)
					{
						cell.Use = CellUse.Air;
						cell.Made = true;
						gone = true;
					}
				}
			}
		}
	}
}
