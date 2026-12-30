using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// What moves by itself from one walk to another. It is laid last, over what can be walked already: a short way for who waits
	// for it, and nothing hangs on it.
	internal sealed partial class AreaPlanner
	{
		private readonly List<DungeonMover> movers = new List<DungeonMover>();
		/// <summary>What the movers pass through, by column and storey.</summary>
		private readonly HashSet<long> moved = new HashSet<long>();

		/// <summary>Something that could be laid: its lower end, its upper one, and how many steps of walking it saves.</summary>
		private struct Span
		{
			public DungeonMover Mover;
			public int High, ToX, ToZ, Score;
		}

		private void Movers()
		{
			MoverKinds kinds = design.Moves;
			if (kinds == MoverKinds.None || wish.Moving <= 0 || isArena)
			{
				return;
			}
			const MoverKinds upward = MoverKinds.Riser | MoverKinds.Draft;
			var own = new DungeonRandom(DungeonRandom.Mix((ulong)seed, 0xA4EE));
			Dictionary<long, int> steps = Steps();
			var spans = new List<Span>();
			for (int z = 0; z < sizeZ; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					foreach (Deck deck in decks[Column(x, z)])
					{
						if (!Lands(x, z, deck, steps, out int from))
						{
							continue;
						}
						for (int side = 0; side < 4; side++)
						{
							if (side < 2 && (kinds & ~upward) != 0)
							{
								Across(x, z, deck.High, side, from, steps, spans);
							}
							if ((kinds & upward) != 0)
							{
								Upward(x, z, deck.High, side, from, steps, spans);
							}
						}
					}
				}
			}
			for (int i = 0; i < spans.Count; i++)
			{
				Span span = spans[i];
				span.Score = Math.Min(70, span.Score) + own.Range(0, 45);
				spans[i] = span;
			}
			// The order they were found in decides between equals: a sort that is not stable would not be the same everywhere.
			var order = new int[spans.Count];
			for (int i = 0; i < order.Length; i++)
			{
				order[i] = i;
			}
			Array.Sort(order, (a, b) => spans[a].Score != spans[b].Score ? spans[b].Score.CompareTo(spans[a].Score) : a.CompareTo(b));
			int cells = 0;
			foreach (int low in lowest)
			{
				cells += low >= 0 ? 1 : 0;
			}
			int wanted = Math.Max(1, Math.Min(12, 2 + cells / 160) * wish.Moving / 50), rising = (wanted + 1) / 2;
			MoverKinds level = kinds & ~upward;
			foreach (int i in order)
			{
				if (wanted <= 0)
				{
					break;
				}
				Span span = spans[i];
				DungeonMover mover = span.Mover;
				bool rises = DungeonMovers.Rises(mover.Kind);
				if (rises && level != 0 && rising <= 0 || Taken(span))
				{
					continue;
				}
				if (!rises)
				{
					mover.Kind = Pick(level, mover.Length, own);
				}
				else
				{
					mover.Kind = (kinds & upward) == upward ? own.Chance(0.6f) ? MoverKinds.Draft : MoverKinds.Riser : kinds & upward;
					rising--;
				}
				Take(span, mover);
				wanted--;
			}
			// Then on to places of their own, with something there worth the crossing.
			int alone = level == 0 ? 0 : Math.Max(1, (2 + cells / 400) * wish.Moving / 50);
			var ashore = new List<(int x, int z, int high)>();
			for (int z = 0; z < sizeZ && alone > 0; z++)
			{
				for (int x = 0; x < sizeX; x++)
				{
					foreach (Deck deck in decks[Column(x, z)])
					{
						if (Lands(x, z, deck, steps, out _))
						{
							ashore.Add((x, z, deck.High));
						}
					}
				}
			}
			for (int tries = 0; tries < 260 && alone > 0 && ashore.Count > 0; tries++)
			{
				(int x, int z, int high) = ashore[own.Range(0, ashore.Count - 1)];
				alone -= Alone(x, z, high, own.Range(0, 3), own.Range(2, 5), level, own) ? 1 : 0;
			}
		}

		/// <summary>Lays an isle some way out in the open, and what goes there and back.</summary>
		private bool Alone(int x, int z, int high, int side, int length, MoverKinds kinds, DungeonRandom own)
		{
			int y = high >> 2, tx = x + Sides.X[side] * (length + 1), tz = z + Sides.Z[side] * (length + 1);
			for (int k = 1; k <= length; k++)
			{
				if (!Passes(x + Sides.X[side] * k, z + Sides.Z[side] * k, y, 2))
				{
					return false;
				}
			}
			// Nothing beside it that one could walk or leap over from.
			for (int j = -2; j <= 2; j++)
			{
				for (int i = -2; i <= 2; i++)
				{
					int nx = tx + i, nz = tz + j;
					if (Math.Abs(i) + Math.Abs(j) > 3 || !Within(nx, nz))
					{
						continue;
					}
					if (decks[Column(nx, nz)].Exists(deck => Math.Abs(deck.High - high) < 8) || moved.Contains(Key(Column(nx, nz), y)))
					{
						return false;
					}
				}
			}
			if (!Passes(tx, tz, y, 2) || !Fits(tx, tz, high))
			{
				return false;
			}
			var span = new Span { Mover = new DungeonMover { Kind = MoverKinds.Ferry, From = new Cell(x, y, z), Side = side, Length = length }, High = high, ToX = tx, ToZ = tz };
			if (Taken(span))
			{
				return false;
			}
			Put(tx, tz, new Deck { High = high, Bare = true });
			DungeonMover mover = span.Mover;
			mover.Kind = Pick(kinds, length, own);
			Take(span, mover);
			places.Add(new Place { At = new Cell(tx, y, tz), High = high, Hard = true });
			return true;
		}

		private static MoverKinds Pick(MoverKinds kinds, int length, DungeonRandom random)
		{
			var able = new List<MoverKinds>(3);
			foreach (MoverKinds kind in new[] { MoverKinds.Ferry, MoverKinds.Stones, MoverKinds.Slabs })
			{
				// So many stones in a row are up for too short a while.
				if ((kinds & kind) != 0 && (kind == MoverKinds.Ferry || length <= 5))
				{
					able.Add(kind);
				}
			}
			return able.Count == 0 ? MoverKinds.Ferry : able[random.Range(0, able.Count - 1)];
		}

		/// <summary>Whether one may step on or off something at a deck, and how many steps it is from the entry.</summary>
		private bool Lands(int x, int z, in Deck deck, Dictionary<long, int> steps, out int from)
		{
			from = 0;
			return deck.Climb == 0 && !deck.Gate && !Built(Column(x, z)) && deck.High >= Least && steps.TryGetValue(Key(Column(x, z), deck.High), out from);
		}

		/// <summary>Whether something may move through a storey of a column: free air there and no wall beside it.</summary>
		private bool Passes(int x, int z, int y, int under)
		{
			if (!Air(x, z, y) || !Air(x, z, y + 1) || Deep(x, z, y) < 2 || Built(Column(x, z)) || kept[Column(x, z)] || Walled(Column(x, z)) || alcove != null && alcove[Column(x, z)])
			{
				return false;
			}
			for (int k = -1; k <= 1; k++)
			{
				if (Gapped(x, z, y + k))
				{
					return false;
				}
			}
			foreach (Deck deck in decks[Column(x, z)])
			{
				if (deck.Level >= y - under && deck.Level < y + Apart || deck.Solid && deck.Level >= y)
				{
					return false;
				}
			}
			return true;
		}

		private void Across(int x, int z, int high, int side, int from, Dictionary<long, int> steps, List<Span> into)
		{
			int y = high >> 2;
			for (int k = 1; k <= DungeonMovers.MostCells + 1; k++)
			{
				int nx = x + Sides.X[side] * k, nz = z + Sides.Z[side] * k;
				if (!Within(nx, nz))
				{
					return;
				}
				foreach (Deck deck in decks[Column(nx, nz)])
				{
					if (deck.High == high && k >= 3 && Lands(nx, nz, deck, steps, out int to) && Math.Abs(to - from) >= 9)
					{
						into.Add(new Span
						{
							Mover = new DungeonMover { Kind = MoverKinds.Ferry, From = new Cell(x, y, z), Side = side, Length = k - 1 }, High = high, ToX = nx, ToZ = nz, Score = Math.Abs(to - from),
						});
					}
				}
				if (!Passes(nx, nz, y, 2))
				{
					return;
				}
			}
		}

		private void Upward(int x, int z, int high, int side, int from, Dictionary<long, int> steps, List<Span> into)
		{
			int nx = x + Sides.X[side], nz = z + Sides.Z[side], y = high >> 2;
			for (int up = 0; up <= DungeonMovers.MostHigh / 4; up++)
			{
				if (!Passes(nx, nz, y + up, up == 0 ? 1 : 0))
				{
					return;
				}
				for (int off = 0; off < 4; off++)
				{
					int mx = nx + Sides.X[off], mz = nz + Sides.Z[off];
					if (!Within(mx, mz))
					{
						continue;
					}
					foreach (Deck deck in decks[Column(mx, mz)])
					{
						int rise = deck.High - high;
						if (deck.Level == y + up && rise >= DungeonMovers.LeastHigh && rise <= DungeonMovers.MostHigh && Lands(mx, mz, deck, steps, out int to) && Math.Abs(to - from) >= 9)
						{
							into.Add(new Span
							{
								Mover = new DungeonMover { Kind = MoverKinds.Riser, From = new Cell(x, y, z), Side = side, Length = 1, High = rise, Off = off }, High = high, ToX = mx, ToZ = mz, Score = Math.Abs(to - from),
							});
						}
					}
				}
			}
		}

		private bool Taken(in Span span)
		{
			foreach (DungeonMover other in movers)
			{
				if (Math.Abs(other.From.X - span.Mover.From.X) + Math.Abs(other.From.Z - span.Mover.From.Z) < 6 && Math.Abs(other.From.Y - span.Mover.From.Y) < 4)
				{
					return true;
				}
			}
			foreach (long one in Swept(span.Mover))
			{
				if (moved.Contains(one))
				{
					return true;
				}
			}
			return false;
		}

		private IEnumerable<long> Swept(DungeonMover mover)
		{
			(int low, int high) = DungeonMovers.Reach(mover);
			for (int i = 0; i < mover.Length; i++)
			{
				Cell over = mover.Over(i);
				for (int k = low - 1; k <= high; k++)
				{
					if (over.Y + k >= 0)
					{
						yield return Key(Column(over.X, over.Z), over.Y + k);
					}
				}
			}
		}

		private void Take(in Span span, DungeonMover mover)
		{
			movers.Add(mover);
			foreach (long one in Swept(mover))
			{
				moved.Add(one);
			}
			int top = DungeonMovers.Rises(mover.Kind) ? span.High + mover.High : span.High;
			Unrail(new Cell(mover.From.X, span.High, mover.From.Z));
			Unrail(new Cell(span.ToX, top, span.ToZ));
		}

		/// <summary>How many floors it is on foot from the entry to each that can be walked to.</summary>
		private Dictionary<long, int> Steps()
		{
			var steps = new Dictionary<long, int> { [Key(Column(entry.At.X, entry.At.Z), entry.High)] = 0 };
			var open = new Queue<(int x, int z, int high)>();
			open.Enqueue((entry.At.X, entry.At.Z, entry.High));
			while (open.Count > 0)
			{
				(int x, int z, int high) = open.Dequeue();
				int at = steps[Key(Column(x, z), high)];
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
						if (Brink(next, Sides.Back(side)) == brink && steps.TryAdd(Key(Column(nx, nz), next.High), at + 1))
						{
							open.Enqueue((nx, nz, next.High));
						}
					}
				}
			}
			return steps;
		}
	}
}
