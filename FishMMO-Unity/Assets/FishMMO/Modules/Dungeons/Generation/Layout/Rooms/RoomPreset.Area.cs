namespace FishMMO.Shared.Dungeons
{
	// A great area among the rooms: laid by a planner and not drawn, and then turned and placed as they are.
	public sealed partial class RoomPreset
	{
		private RoomLayout whole;
		private string key;

		/// <summary>The kind of great area it is, or null for a room somebody drew.</summary>
		internal AreaDesign Area { get; private set; }
		/// <summary>What tells it from every other one of a dungeon: two areas of one kind have one <see cref="Id"/>, and are not alike.</summary>
		internal string Key => key ?? Id;

		internal static RoomPreset Of(AreaDesign design, string key, RoomLayout layout) => new RoomPreset
		{
			Id = design.PresetName, About = design.About, SizeX = layout.SizeX, SizeZ = layout.SizeZ, Levels = layout.Levels, Area = design, whole = layout, key = key,
		};

		/// <summary>A boss's or a champion's room that was laid and not drawn.</summary>
		internal static RoomPreset Of(string name, string key, RoomLayout layout) => new RoomPreset
		{
			Id = name, About = string.Empty, SizeX = layout.SizeX, SizeZ = layout.SizeZ, Levels = layout.Levels, whole = layout, key = key,
		};
	}
}
