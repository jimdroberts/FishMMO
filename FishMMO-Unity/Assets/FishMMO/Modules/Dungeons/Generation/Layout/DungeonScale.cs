using System;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// How much bigger than usual a dungeon is built, for those who have to walk it. Plans, pieces and checks all keep to their
	/// own units, a cell of five metres; the finished place is stood in the world this many times larger. A server and a client
	/// have to come to the same number, so it is worked out in whole millimetres and whole steps.
	/// </summary>
	public static class DungeonScale
	{
		public const float Least = 1f, Most = 3f;
		/// <summary>The largest bodies the settings ask about, metres: what the largest scale lets through, and a boss with a hall of its own.</summary>
		public const float TallestFit = 8f, WidestFit = 6.5f, TallestBoss = 12f;

		/// <summary>Steps of a twentieth.</summary>
		private const int Steps = 20, MostSteps = 60;
		private const int DoorWide = (int)(DungeonMesher.DoorHalfWidth * 2000f + 0.5f), DoorTall = (int)((DungeonMesher.DoorSpring + DungeonMesher.DoorRise) * 1000f + 0.5f);
		private const int ArchWide = (int)(DungeonMesher.ArchHalfWidth * 2000f + 0.5f), ArchTall = (int)((DungeonMesher.ArchSpring + DungeonMesher.ArchRise) * 1000f + 0.5f);
		internal const int Cell = (int)(DungeonPlan.CellSize * 1000f + 0.5f), Storey = (int)(DungeonPlan.StoreyHeight * 1000f + 0.5f);
		/// <summary>What a room's height loses to the floor above it and the beams under that, and its width to a rough cave wall, millimetres.</summary>
		internal const int Overhead = (int)(DungeonMesher.Slab * 1000f + 0.5f) + 400, WallDepth = 700;

		/// <summary>The scale a dungeon with these settings is built at.</summary>
		public static float Of(DungeonSettings settings) => settings == null ? Least : For(settings.Fits, settings.FitsWide);

		/// <summary>
		/// The least scale at which a body goes through every door, with a tenth of its height and width to spare. A body is round
		/// on top, and rounder than a door's arch, so it is the arch's middle that has to be high enough.
		/// </summary>
		/// <param name="height">Metres; 0 for anybody of the usual size.</param>
		/// <param name="width">Metres across; 0 when only the height is known.</param>
		public static float For(float height, float width = 0f)
		{
			int steps = Math.Max(StepsFor(Millimetres(height), DoorTall), StepsFor(Wide(height, width), DoorWide));
			return Math.Max(Steps, Math.Min(MostSteps, steps)) / (float)Steps;
		}

		/// <summary>The tallest body that goes through every door at a scale, metres.</summary>
		public static float Tallest(float scale) => DoorTall * StepsOf(scale) / 22 / 1000f;

		/// <summary>The widest body that goes through every door at a scale, metres.</summary>
		public static float Widest(float scale) => DoorWide * StepsOf(scale) / 22 / 1000f;

		/// <summary>How wide a body is, metres: as told, or a little under half its height.</summary>
		public static float WidthOf(float height, float width = 0f) => Wide(height, width) / 1000f;

		/// <summary>Whether a body goes through an opening. False walls and views let nobody through.</summary>
		public static bool Passes(EdgeKind kind, float height, float width, float scale)
		{
			int steps = StepsOf(scale), tall = Millimetres(height), wide = Wide(height, width);
			switch (kind)
			{
				case EdgeKind.Arch:
					return StepsFor(tall, ArchTall) <= steps && StepsFor(wide, ArchWide) <= steps;
				case EdgeKind.Locked:
				case EdgeKind.OneWay:
					return StepsFor(tall, DoorTall) <= steps && StepsFor(wide, DoorWide) <= steps;
				case EdgeKind.Open:
					// A corridor between its walls.
					return StepsFor(tall, Storey - Overhead) <= steps && StepsFor(wide, Cell - WallDepth * 2) <= steps;
				default:
					return false;
			}
		}

		/// <summary>How many storeys high the room of a boss has to be: a third more than its height.</summary>
		public static int BossStoreys(float height, float scale)
		{
			long steps = StepsOf(scale), tall = Millimetres(height);
			return tall == 0 ? 0 : (int)Up(tall * 26 + Overhead * steps, Storey * steps);
		}

		/// <summary>How many cells wide, both ways, the room of a boss has to be: six times its width, to turn and to be fought.</summary>
		public static int BossCells(float height, float scale)
		{
			long steps = StepsOf(scale), wide = Wide(height, 0f);
			return wide == 0 ? 0 : (int)Up(wide * 6 * Steps + WallDepth * 2 * steps, Cell * steps);
		}

		/// <summary>How many storeys a body needs over the floor it stands on, with a tenth to spare.</summary>
		internal static int Storeys(float height, float scale)
		{
			long steps = StepsOf(scale);
			return (int)Up(Millimetres(height) * 22L + Overhead * steps, Storey * steps);
		}

		/// <summary>How many cells beyond the one whose middle it stands in a body reaches over, with a tenth to spare.</summary>
		internal static int Beyond(float height, float width, float scale)
		{
			long steps = StepsOf(scale);
			long over = Wide(height, width) * 11L - (Cell / 2 - WallDepth) * steps;
			return over <= 0 ? 0 : (int)Up(over, Cell * steps);
		}

		/// <summary>A scale as whole steps.</summary>
		private static int StepsOf(float scale) => scale > 0f && scale < 1000f ? Math.Max(1, (int)((double)scale * Steps + 0.5)) : Steps;

		/// <summary>The steps at which something 1.1 times <paramref name="body"/> large goes into <paramref name="opening"/>: 1.1 times twenty is 22.</summary>
		private static int StepsFor(int body, int opening) => (int)Up(body * 22L, opening);

		private static long Up(long a, long b) => (a + b - 1) / b;

		/// <summary>Whole millimetres; none for what is no size at all.</summary>
		private static int Millimetres(float metres) => metres > 0f ? metres < 100f ? (int)((double)metres * 1000.0 + 0.5) : 100000 : 0;

		private static int Wide(float height, float width)
		{
			int wide = Millimetres(width);
			return wide > 0 ? wide : (Millimetres(height) * 45 + 50) / 100;
		}
	}
}
