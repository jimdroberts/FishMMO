using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	// More than one way through: from where one comes in to where one goes on there are at least two that share nothing on the way,
	// and in the highest areas three. One of them keeps to the walls where the other goes through the middle, or the other way round.
	internal sealed partial class AreaPlanner
	{
		/// <summary>How many storeys there have to be between two gates for a third way.</summary>
		private const int ThirdWay = 26;
		/// <summary>What the ways through are laid over: never broken afterwards.</summary>
		private readonly HashSet<long> firm = new HashSet<long>();
		/// <summary>The ways a search has to leave whole, by what they go over, and what it is content to come to.</summary>
		private Dictionary<long, (List<long> route, int index)> taken;
		private HashSet<long> aims;

		/// <summary>The gate nearest a storey, of those one walks to.</summary>
		private Place GateAt(int storey, Place not)
		{
			Place best = null;
			foreach (Place place in places)
			{
				if (place.Gate && !place.Hard && place != not && walked.Contains(Key(Column(place.At.X, place.At.Z), place.High))
					&& (best == null || Math.Abs(place.At.Y - storey) < Math.Abs(best.At.Y - storey)))
				{
					best = place;
				}
			}
			return best;
		}

		private void Twice()
		{
			Walk();
			Place into = GateAt(wish.In, null), on = into == null ? null : GateAt(wish.Out, into);
			if (on == null)
			{
				return;
			}
			int apart = Math.Abs(into.At.Y - on.At.Y);
			Ways(into, on, apart >= ThirdWay ? 3 : 2);
			// And from the highest gate to the lowest, where these are others.
			Place high = entry, low = null;
			foreach (Place place in places)
			{
				if (!place.Hard && place != high && walked.Contains(Key(Column(place.At.X, place.At.Z), place.High)) && (low == null || place.High < low.High))
				{
					low = place;
				}
			}
			if (low != null && (high != into && high != on || low != into && low != on) && high.At.Y - low.At.Y > 3)
			{
				Ways(high, low, 2);
			}
		}

		/// <summary>Sees to it that so many ways lead from one place to another that share nothing but their ends.</summary>
		private void Ways(Place from, Place to, int wanted)
		{
			HashSet<long> start = Spread(from, null, 3), end = Spread(to, null, 3);
			if (start.Overlaps(end))
			{
				return;
			}
			for (int tries = 0; ; tries++)
			{
				List<List<long>> have = Routes(start, end, wanted);
				if (have.Count >= wanted || tries >= wanted || have.Count == 0 || !Another(to, start, end, have))
				{
					foreach (List<long> route in have)
					{
						firm.UnionWith(route);
					}
					return;
				}
				Walk();
			}
		}

		/// <summary>
		/// Lays one more way from one end to the other beside those there are. It may come upon one of them and take over the
		/// rest of its way, when what that loses is led on from further back: so no way is in another's way for good.
		/// </summary>
		private bool Another(Place to, HashSet<long> start, HashSet<long> end, List<List<long>> have)
		{
			taken = new Dictionary<long, (List<long>, int)>();
			foreach (List<long> route in have)
			{
				for (int i = 0; i < route.Count; i++)
				{
					taken[route[i]] = (route, i);
				}
			}
			aims = end;
			// The first goes where it likes: the second keeps to the walls, the third off them.
			bool hug = (have.Count & 1) != 0, led = false;
			for (int i = 0; i < 3 && !led; i++, hug = !hug)
			{
				gaveUp = false;
				eager = i == 2;
				haste = i == 0 ? 6 : 9;
				led = Way(to, hug, hug && design.Has(AreaWays.Shelves), 2400, (x, z, high) => start.Contains(Key(Column(x, z), high)));
			}
			haste = 4;
			eager = false;
			taken = null;
			aims = null;
			return led;
		}

		private (int x, int z, int high) Spot(long at) => ((int)(at >> 16) % sizeX, (int)(at >> 16) / sizeX, (int)(at & 0xFFFF));

		/// <summary>What one can step to from a deck.</summary>
		private void Next(long at, List<long> into)
		{
			into.Clear();
			(int x, int z, int high) = Spot(at);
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
						into.Add(Key(Column(nx, nz), next.High));
					}
				}
			}
		}

		/// <summary>All that is no more than so many steps from a place.</summary>
		private HashSet<long> Spread(Place from, HashSet<long> not, int steps)
		{
			var seen = new HashSet<long> { Key(Column(from.At.X, from.At.Z), from.High) };
			var edge = new List<long>(seen);
			var next = new List<long>();
			for (int i = 0; i < steps; i++)
			{
				var further = new List<long>();
				foreach (long at in edge)
				{
					Next(at, next);
					foreach (long to in next)
					{
						if ((not == null || !not.Contains(to)) && seen.Add(to))
						{
							further.Add(to);
						}
					}
				}
				edge = further;
			}
			return seen;
		}

		/// <summary>As many ways as there are from one end to the other that share nothing on the way, up to so many: what each goes over, without the ends.</summary>
		private List<List<long>> Routes(HashSet<long> start, HashSet<long> end, int most)
		{
			// Each deck once: a search goes into it and out of it, and along a way that is there already only back.
			var after = new Dictionary<long, long>();
			var before = new Dictionary<long, long>();
			var firsts = new List<long>();
			var next = new List<long>();
			var ordered = new List<long>(start);
			ordered.Sort();
			for (int found = 0; found < most; found++)
			{
				var came = new Dictionary<(long at, bool leaving), (long at, bool leaving)>();
				var open = new Queue<(long at, bool leaving)>();
				foreach (long at in ordered)
				{
					came[(at, true)] = (at, true);
					open.Enqueue((at, true));
				}
				(long at, bool leaving) last = (-1, false);
				while (open.Count > 0 && last.at < 0)
				{
					(long at, bool leaving) here = open.Dequeue();
					void Go(long at, bool leaving)
					{
						if (!came.ContainsKey((at, leaving)))
						{
							came[(at, leaving)] = here;
							open.Enqueue((at, leaving));
						}
					}
					bool used = before.ContainsKey(here.at);
					if (!here.leaving)
					{
						if (!used)
						{
							Go(here.at, true);
						}
						else if (!start.Contains(before[here.at]))
						{
							Go(before[here.at], true);
						}
						continue;
					}
					Next(here.at, next);
					foreach (long to in next)
					{
						if (start.Contains(to) || after.TryGetValue(here.at, out long on) && on == to)
						{
							continue;
						}
						if (end.Contains(to))
						{
							came[(to, false)] = here;
							last = (to, false);
							break;
						}
						Go(to, false);
					}
					if (last.at < 0 && used)
					{
						Go(here.at, false);
					}
				}
				if (last.at < 0)
				{
					break;
				}
				var add = new List<(long from, long to)>();
				for ((long at, bool leaving) at = last; !came[at].Equals(at); at = came[at])
				{
					(long at, bool leaving) from = came[at];
					if (from.at == at.at)
					{
						continue;
					}
					if (from.leaving)
					{
						add.Add((from.at, at.at));
					}
					else if (after.TryGetValue(at.at, out long on) && on == from.at)
					{
						after.Remove(at.at);
						before.Remove(from.at);
					}
				}
				foreach ((long from, long to) in add)
				{
					if (start.Contains(from))
					{
						firsts.Add(to);
					}
					else
					{
						after[from] = to;
					}
					if (!end.Contains(to))
					{
						before[to] = from;
					}
				}
			}
			var routes = new List<List<long>>();
			foreach (long first in firsts)
			{
				var route = new List<long>();
				if (!end.Contains(first) && !(before.TryGetValue(first, out long from) && start.Contains(from)))
				{
					continue;
				}
				for (long at = first; !end.Contains(at); at = after[at])
				{
					route.Add(at);
				}
				routes.Add(route);
			}
			return routes;
		}

		/// <summary>Adds to a search what comes of meeting a way that is there already: one goes on from any place further back on it.</summary>
		private void Meet(int at, int here, long met, Place to)
		{
			(List<long> route, int index) = taken[met];
			for (int i = index - 1; i >= 0; i--)
			{
				(int x, int z, int high) = Spot(route[i]);
				if (Flat(x, z, high))
				{
					Reach(at, State(x, z, high, 0), here + 6, x, z, high, to);
				}
			}
		}

		/// <summary>What it costs more to go close by a way that is to be left alone.</summary>
		private int Close(int x, int z, int high)
		{
			for (int side = 0; side < 4; side++)
			{
				for (int far = 1; far <= 2; far++)
				{
					int nx = x + Sides.X[side] * far, nz = z + Sides.Z[side] * far;
					for (int off = -2; off <= 2 && Within(nx, nz); off++)
					{
						if (taken.ContainsKey(Key(Column(nx, nz), Math.Max(0, high + off))))
						{
							return 16 - far * 5;
						}
					}
				}
			}
			return 0;
		}
	}
}
