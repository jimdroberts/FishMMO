using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// From near where one comes in, the gate that leads on is in sight, far below or across: one sees where to, and has to find how.
	internal sealed partial class AreaPlanner
	{
		/// <summary>A cell is so many parts wide and high in the lines that are looked along, and the eye is so many over the floor.</summary>
		private const int Parts = 16, EyeParts = 6;
		/// <summary>How many cells from the gate one comes in by the lookout may be.</summary>
		private const int LookoutReach = 13;
		/// <summary>What has to stay clear so that the gate stays in sight: levels of columns.</summary>
		private readonly HashSet<long> sight = new HashSet<long>();

		private bool InSight(int column, int level) => sight.Count > 0 && sight.Contains(Key(column, level));

		/// <summary>Whether a line of sight goes by anywhere under a level of a column: nothing solid stands there.</summary>
		private bool SightUnder(int column, int level)
		{
			for (int y = level - 1; sight.Count > 0 && y >= 0; y--)
			{
				if (sight.Contains(Key(column, y)))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Finds the lookout nearest the way in from where the way on can be seen, and keeps the air between them clear.</summary>
		private void Outlook()
		{
			Place into = Nearest(wish.In, null), on = into == null ? null : Nearest(wish.Out, into);
			if (on == null)
			{
				return;
			}
			Outlook(into, on);
			if (entry != into && entry != on)
			{
				Outlook(entry, on);
			}
		}

		private void Outlook(Place into, Place on)
		{
			if (Math.Abs(into.At.X - on.At.X) + Math.Abs(into.At.Z - on.At.Z) < 6)
			{
				return;
			}
			var line = new List<long>();
			for (int far = 0; far <= LookoutReach; far++)
			{
				for (int dx = -far; dx <= far; dx++)
				{
					int left = far - Math.Abs(dx);
					for (int dz = -left; dz <= left; dz += Math.Max(1, 2 * left))
					{
						int x = into.At.X + dx, z = into.At.Z + dz;
						if (!Within(x, z))
						{
							continue;
						}
						for (int up = 0; up < 3; up++)
						{
							int y = into.At.Y + (up == 0 ? 0 : up == 1 ? -1 : 1), high = y * 4;
							bool there = Flat(x, z, high);
							if (y <= 0 || y == on.At.Y && far < 3 || !there && (kept[Column(x, z)] || !Fits(x, z, high)) || !Sees(new Cell(x, y, z), on.At, line))
							{
								continue;
							}
							if (!there)
							{
								if (!PutFlat(x, z, high, false))
								{
									continue;
								}
								for (int side = 0; side < 4; side++)
								{
									PutFlat(x + Sides.X[side], z + Sides.Z[side], high, false);
								}
							}
							places.Add(new Place { At = new Cell(x, y, z), High = high, View = true });
							sight.UnionWith(line);
							return;
						}
					}
				}
			}
		}

		/// <summary>Where the way on is seen from nowhere, one stops at the edge that has the most under it.</summary>
		private void Overlook()
		{
			if (isArena || mazeWall != null || places.Exists(place => place.View && walked.Contains(Key(Column(place.At.X, place.At.Z), place.High))))
			{
				return;
			}
			int most = 0;
			var best = new Place { View = true };
			for (int i = 0; i < decks.Length; i++)
			{
				int x = i % sizeX, z = i / sizeX;
				foreach (Deck deck in decks[i])
				{
					if (deck.Climb != 0 || deck.Gate || Built(i) || deck.Level < 2 || !walked.Contains(Key(i, deck.High)) || places.Exists(place => place.At.X == x && place.At.Z == z && place.High == deck.High))
					{
						continue;
					}
					// Air before it, storey under storey, and floor behind it: it is no bridge.
					int under = 0, floors = 0;
					for (int side = 0; side < 4; side++)
					{
						int nx = x + Sides.X[side], nz = z + Sides.Z[side], free = 0;
						floors += Within(nx, nz) && Flat(nx, nz, deck.High) ? 1 : 0;
						while (free < 24 && Air(nx, nz, deck.Level - free) && !decks[Column(nx, nz)].Exists(low => low.Level == deck.Level - free))
						{
							free++;
						}
						under = Math.Max(under, free);
					}
					int worth = floors < 2 ? 0 : under * 4 + deck.Level;
					if (worth > most)
					{
						most = worth;
						best.At = new Cell(x, deck.Level, z);
						best.High = deck.High;
					}
				}
			}
			if (most > 0)
			{
				places.Add(best);
			}
		}

		/// <summary>The gate nearest a storey, of those one is to walk to.</summary>
		private Place Nearest(int storey, Place not)
		{
			Place best = null;
			foreach (Place place in places)
			{
				if (place.Gate && !place.Hard && place != not && (best == null || Math.Abs(place.At.Y - storey) < Math.Abs(best.At.Y - storey)))
				{
					best = place;
				}
			}
			return best;
		}

		/// <summary>Whether who stands at the edge of one cell sees who stands in another, and what the line between their eyes goes through.</summary>
		private bool Sees(Cell from, Cell to, List<long> line)
		{
			line.Clear();
			int ox = to.X - from.X, oz = to.Z - from.Z, most = Math.Max(1, Math.Max(Math.Abs(ox), Math.Abs(oz)));
			int ax = from.X * Parts + Parts / 2 + ox * 7 / most, ay = from.Y * Parts + EyeParts, az = from.Z * Parts + Parts / 2 + oz * 7 / most;
			int bx = to.X * Parts + Parts / 2, by = to.Y * Parts + EyeParts, bz = to.Z * Parts + Parts / 2;
			int steps = Math.Max(Math.Max(Math.Abs(bx - ax), Math.Abs(bz - az)), Math.Abs(by - ay));
			Cell last = from;
			for (int i = 1; i <= steps; i++)
			{
				var c = new Cell((ax + (bx - ax) * i / steps) / Parts, (ay + (by - ay) * i / steps) / Parts, (az + (bz - az) * i / steps) / Parts);
				if (c == last)
				{
					continue;
				}
				int column = Column(c.X, c.Z);
				if (!Air(c.X, c.Z, c.Y) || c != to && kept[column])
				{
					return false;
				}
				foreach (Deck deck in decks[column])
				{
					// No floor between them, and nothing that is rock down to the bottom.
					if (c.Y != last.Y && deck.Level == Math.Max(c.Y, last.Y) || deck.Solid && deck.Level > c.Y)
					{
						return false;
					}
				}
				if (c != to)
				{
					line.Add(Key(column, c.Y));
					if (c.Y != last.Y)
					{
						line.Add(Key(column, last.Y));
					}
				}
				last = c;
			}
			return last == to;
		}
	}
}
