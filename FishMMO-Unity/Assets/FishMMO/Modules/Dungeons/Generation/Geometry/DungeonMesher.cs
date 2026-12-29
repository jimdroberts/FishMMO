namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The measures every kit's pieces keep to, so that any two of them meet: a wall's thickness, the openings, the drop of a
	/// flight. DungeonFit checks prefabs against them.
	/// </summary>
	public static class DungeonMesher
	{
		public const float HalfWall = 0.3f;
		public const float HalfPost = 0.45f;
		/// <summary>Half the width of a pier, and how high one is that only covers somebody's chest.</summary>
		public const float HalfPier = 0.8f, ShortPier = 1.35f;
		/// <summary>How thick and how high a wall is that one looks over.</summary>
		public const float LowWall = 0.4f, LowWallHeight = 1.05f;
		/// <summary>The thickness of a floor, which is also how far a ceiling hangs under the floor above.</summary>
		public const float Slab = 0.5f;
		public const float ArchHalfWidth = 1.5f, ArchSpring = 2.9f, ArchRise = 0.7f;
		public const float DoorHalfWidth = 1.2f, DoorSpring = 2.5f, DoorRise = 0.5f;
		/// <summary>Half of the narrowest way anywhere: between the rock on both sides of a short flight in a cave, less than a door.</summary>
		public const float WayHalfWidth = 1f;
		/// <summary>The barred opening between two rooms: no part of it is open outside this.</summary>
		public const float WindowHalfWidth = 1.9f, WindowLow = 1.1f, WindowTop = 3.6f;
		public const float RailHeight = 1.05f;
		public const int StepsPerFlight = 25;
		/// <summary>The radius left open in a broken floor, at least.</summary>
		public const float HoleRadius = 1.55f;

		/// <summary>How far into its cell a kit's wall stands where a torch or a lever hangs on it.</summary>
		public static float MountDepth(SpaceForm form) => form == SpaceForm.Built ? HalfWall : 0.5f;

		/// <summary>How far into its cell a wall comes at most where furniture stands against it.</summary>
		public static float StandDepth(SpaceForm form) => form == SpaceForm.Built ? HalfWall : 0.7f;

		/// <summary>Whether a cell is open to the one over it. The air of another room is not: that room has a floor there.</summary>
		public static bool OpenAbove(DungeonPlan plan, Cell c)
		{
			CellState up = plan[c.Up()];
			return up.Use == CellUse.Air && up.Space == plan[c].Space || up.Use == CellUse.StairAir || up.Use == CellUse.Hole;
		}
	}
}
