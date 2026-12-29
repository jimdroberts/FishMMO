using System;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>What the room of a boss or a champion looks like on a map.</summary>
	internal enum ArenaPlan : byte
	{
		Round, Eight, Square, Cross, Quatrefoil, Keyhole, Diamond, Nave, Hexagon, Trefoil,
	}

	/// <summary>How its floor lies.</summary>
	internal enum ArenaFloor : byte
	{
		/// <summary>One level floor.</summary>
		Level,
		/// <summary>A place in the middle, a few steps up.</summary>
		Dais,
		/// <summary>Step over step up to whoever waits on top.</summary>
		Pyramid,
		/// <summary>Down into it from all sides.</summary>
		Pit,
		/// <summary>Down into it in several rings of seats.</summary>
		Theatre,
		/// <summary>An isle in the water, and bridges to it.</summary>
		Moat,
		/// <summary>A long climb to the far end.</summary>
		Throne,
	}

	/// <summary>What stands in it.</summary>
	internal enum ArenaPosts : byte
	{
		None, Four, Eight, Row,
	}

	/// <summary>One room of a boss or a champion, before it is laid: every one of these numbers changes how one fights in it.</summary>
	internal struct ArenaWish
	{
		public ArenaPlan Plan;
		public ArenaFloor Floor;
		public ArenaPosts Posts;
		/// <summary>Cells from its middle to its wall, how many storeys high it is, and the storey of its gallery, 0 for none.</summary>
		public int Reach, Levels, Gallery;
		/// <summary>How far round the gallery goes, in quarters; how many cells of level floor there have to be to each side of the middle.</summary>
		public int Round, Room;
		/// <summary>How many gates there are below, and how many above.</summary>
		public int Below, Above;

		public bool Boss;

		private static readonly string[] shapes = { "Round", "Eight-sided", "Square", "Crossed", "Four-leaved", "Keyhole", "Diamond", "Long", "Six-sided", "Three-leaved" };
		private static readonly string[] floors = { "Hall", "Dais", "Pyramid", "Pit", "Theatre", "Moat", "Throne" };

		/// <summary>What the map calls it.</summary>
		public string Name => $"{shapes[(int)Plan]} {floors[(int)Floor]}{(Gallery > 0 ? " under a Gallery" : string.Empty)}{(Posts == ArenaPosts.None ? string.Empty : Posts == ArenaPosts.Row ? " of Pillars" : " with Pillars")}";

		/// <summary>One drawn by a seed.</summary>
		/// <param name="levels">How many storeys high it may be at the most, and which storey its gallery may be on at the most.</param>
		/// <param name="room">How many cells across the one who waits there needs, 0 for as many as anybody.</param>
		public static ArenaWish Of(bool boss, int levels, int highest, int room, DungeonRandom random)
		{
			var wish = new ArenaWish
			{
				Boss = boss,
				Plan = (ArenaPlan)random.Range(0, 9),
				Floor = (ArenaFloor)random.Range(0, 6),
				Posts = (ArenaPosts)random.Range(0, 3),
				Reach = boss ? random.Range(7, 10) : random.Range(5, 6),
				Room = Math.Max(boss ? 2 : 1, room / 2),
				Round = random.Range(1, 4),
				Below = random.Range(2, 3),
			};
			// Rings of seats and tiers of steps take room of their own.
			wish.Reach = Math.Max(wish.Reach, wish.Room + (wish.Floor == ArenaFloor.Theatre ? 7 : boss || wish.Floor == ArenaFloor.Pit ? 5 : 4));
			if (wish.Floor == ArenaFloor.Throne && wish.Plan != ArenaPlan.Nave && wish.Plan != ArenaPlan.Square)
			{
				// As many of these as of any other.
				wish.Floor = (ArenaFloor)random.Range(0, 5);
			}
			if (wish.Plan == ArenaPlan.Nave && wish.Floor != ArenaFloor.Level || wish.Floor == ArenaFloor.Throne)
			{
				// Long rooms and long climbs belong together.
				wish.Floor = ArenaFloor.Throne;
				wish.Plan = wish.Plan == ArenaPlan.Square ? ArenaPlan.Square : ArenaPlan.Nave;
			}
			// High enough for what stands behind the one who waits there.
			int foot = wish.Foot >> 2, least = (boss ? 6 : 5) + (wish.Floor == ArenaFloor.Throne ? 1 : foot >> 1);
			wish.Levels = Math.Min(levels, random.Range(least, boss ? 13 : 8));
			int high = Math.Min(highest, wish.Levels - 2);
			wish.Gallery = high >= foot + 2 ? random.Range(foot + 2, high) : 0;
			wish.Above = wish.Gallery > 0 ? random.Range(1, 2) : 0;
			return wish;
		}

		/// <summary>How high its floor lies at its walls, in quarters of a storey over its lowest.</summary>
		public int Foot => Floor == ArenaFloor.Pit || Floor == ArenaFloor.Moat ? 4 : Floor == ArenaFloor.Theatre ? 8 : 0;
	}
}
