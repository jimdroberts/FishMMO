using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What kind of chamber leads from one room to the next. Kept in designs by number: append, never renumber.</summary>
	public enum LinkKind : byte
	{
		/// <summary>A raised way over still water, and a pavilion half way.</summary>
		Causeway = 1,
		/// <summary>A high nave between two rows of piers, with niches behind them.</summary>
		Piers,
		/// <summary>A broad climb from landing to landing between terraces.</summary>
		Climb,
		/// <summary>A walk round a sunken court.</summary>
		Cloister,
		/// <summary>Two floors of one hall: a gallery all round, and a stair up to it.</summary>
		Galleries,
		/// <summary>Bridges over a drop, and a way through the bottom.</summary>
		Span,
		/// <summary>A pier as wide as a house, carried by a shrine one walks through.</summary>
		Shrine,
		/// <summary>Steps down the walls of a well.</summary>
		Descent,
		/// <summary>A hall that turns twice, with a bay at each turn.</summary>
		Crooked,
		/// <summary>A climb with water coming down on both sides of it.</summary>
		Cascade,
	}

	/// <summary>What the linking chambers are called.</summary>
	public static class LinkChambers
	{
		public static string NameOf(LinkKind kind) => LinkWish.NameOf(kind);

		/// <summary>Which kind a room of a plan is, or 0 for one of another sort.</summary>
		public static LinkKind KindOf(string preset) => LinkWish.KindOf(preset);
	}

	/// <summary>One chamber between two rooms, before it is laid.</summary>
	internal struct LinkWish
	{
		public LinkKind Kind;
		/// <summary>Cells from its middle line to its walls, cells from end to end, storeys of air over its floor, and storeys from its lowest gate to its highest.</summary>
		public int Half, Long, High, Rise;
		/// <summary>One of a few ways of doing the same.</summary>
		public int Way;

		private static readonly string[] names = { string.Empty, "Drowned Causeway", "Hall of Piers", "Processional Climb", "Cloister Walk", "Galleried Passage", "Twin Spans", "Pillar Shrine", "Well Stair", "Crooked Hall", "Water Stair" };

		/// <summary>The first and the last kind there is.</summary>
		public const int First = 1, Last = 10;

		/// <summary>What the map calls it, and what a plan knows it by.</summary>
		public string Name => names[(int)Kind];

		public static string NameOf(LinkKind kind) => names[(int)kind];

		/// <summary>Which kind a room of a plan is, or 0 for one of another sort.</summary>
		public static LinkKind KindOf(string preset)
		{
			for (int i = First; i <= Last && !string.IsNullOrEmpty(preset); i++)
			{
				if (names[i] == preset)
				{
					return (LinkKind)i;
				}
			}
			return 0;
		}

		/// <summary>One drawn by a seed.</summary>
		/// <param name="levels">How many storeys high it may be at the most.</param>
		/// <param name="highest">Which storey its highest floor may be on at the most.</param>
		public static LinkWish Of(LinkKind kind, int levels, int highest, DungeonRandom random)
		{
			var wish = new LinkWish { Kind = kind, Way = random.Range(0, 7) };
			int rise = 0;
			switch (kind)
			{
				case LinkKind.Causeway: (wish.Half, wish.Long, wish.High) = (random.Range(2, 4), random.Range(9, 14), random.Range(3, 5)); break;
				case LinkKind.Piers: (wish.Half, wish.Long, wish.High, rise) = (3, random.Range(4, 6) * 2 + 1, random.Range(4, 6), wish.Way & 1); break;
				case LinkKind.Climb: (wish.Half, wish.High, rise) = (random.Range(2, 3), random.Range(3, 5), random.Range(1, 3)); break;
				case LinkKind.Cascade: (wish.Half, wish.High, rise) = (random.Range(2, 3), random.Range(3, 5), random.Range(1, 3)); break;
				case LinkKind.Cloister: (wish.Half, wish.High) = (random.Range(3, 4), random.Range(4, 7)); break;
				case LinkKind.Galleries: (wish.Half, wish.Long, wish.High, rise) = (random.Range(2, 3), random.Range(10, 14), random.Range(5, 6), 2); break;
				case LinkKind.Span: (wish.Half, wish.Long, wish.High, rise) = (random.Range(3, 4), random.Range(10, 14), random.Range(3, 4), random.Range(2, 3)); break;
				case LinkKind.Shrine: (wish.Half, wish.High) = (random.Range(4, 5), random.Range(4, 7)); break;
				case LinkKind.Descent: (wish.Half, wish.High, rise) = (random.Range(2, 3), 3, random.Range(2, 5)); break;
				default: (wish.Half, wish.Long, wish.High, rise) = (random.Range(1, 2), random.Range(10, 14), random.Range(3, 4), wish.Way & 1); break;
			}
			wish.Rise = Math.Min(rise, highest);
			// A bridge is no further over the bottom than its room is long enough to climb from there.
			wish.Rise = kind == LinkKind.Span ? Math.Min(wish.Rise, (wish.Long - 5) / 2) : wish.Rise;
			// What lies under the storey one comes in by, and a dome over the rest, count as well.
			int more = kind == LinkKind.Causeway ? 2 : kind == LinkKind.Crooked || kind == LinkKind.Cloister || kind == LinkKind.Shrine ? 1 : 0;
			wish.High = Math.Max(2, Math.Min(wish.High, levels - (kind == LinkKind.Galleries ? 0 : wish.Rise) - more));
			return wish;
		}

		/// <summary>Whether a dungeon so high has room for it at all.</summary>
		public static bool Fits(LinkKind kind, int levels, int highest)
		{
			switch (kind)
			{
				case LinkKind.Climb:
				case LinkKind.Cascade: return highest >= 1 && levels >= 4;
				case LinkKind.Galleries: return highest >= 2 && levels >= 4;
				case LinkKind.Span:
				case LinkKind.Descent: return highest >= 2 && levels >= 5;
				case LinkKind.Causeway:
				case LinkKind.Cloister:
				case LinkKind.Shrine: return highest >= 1 && levels >= 4;
				default: return levels >= 3;
			}
		}
	}
}
