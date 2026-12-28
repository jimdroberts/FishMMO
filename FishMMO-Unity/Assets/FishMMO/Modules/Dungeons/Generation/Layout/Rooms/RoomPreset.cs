using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>A column or row of a preset that can be laid more than once.</summary>
	public struct RoomStretch
	{
		/// <summary>Which one, counted from the left or from the top as it is drawn.</summary>
		public int Line;
		/// <summary>How many more there are at least, and at most.</summary>
		public int Least, Most;
	}

	/// <summary>
	/// A whole room of one or more storeys, drawn as a small text map. It is turned, mirrored and stretched when it is laid,
	/// so one drawing gives many rooms. Never changes once it is read.
	/// </summary>
	/// <remarks>
	/// The text begins with <c>room</c> and a name; <c>role</c>, <c>style</c>, <c>form</c>, <c>weight</c> and <c>about</c> say what it is for.
	/// <c>level 0</c> and up are the maps, north up, one character a cell; <c>level 2 air</c> without a map is open air over all of the level below.
	/// <code>
	/// (space) not part of the room      .  floor                       :  air, no floor
	/// 1 2 3   floor raised so many quarters of a storey                ~  floor with water on it
	/// &gt; &lt; ^ v two in a row: a flight to the floor above, climbing that way
	/// n e s w one cell: a step of one or two quarters climbing that way; several in a row share the climb
	/// / \     a floor with the corner cut off that lies between its two outer sides
	/// o       the cells a round corner of radius 2 or 3 runs through; x its far corner at radius 3
	/// D       a floor where doors may be (without any: anywhere)       E  a floor where the way out after the boss goes
	/// !       a hole to the floor below    _  a floor whose drops have no railing    #  a floor with rubble on it
	/// </code>
	/// Then, with columns and rows counted from the top left as drawn, and the level where it matters:
	/// <c>stretch x C a-b</c>, <c>stretch z R a-b</c>, <c>pier c,r[,level] ... [low]</c> (on the top left corner of the cell),
	/// <c>low c,r,side[,level] ...</c>, <c>land Name c,r[,level] side scale</c>, <c>mark kind c,r[,level] ...</c>.
	/// </remarks>
	public sealed partial class RoomPreset
	{
		private List<RoomRole> roles = new List<RoomRole>();
		private List<DungeonStyle> styles = new List<DungeonStyle>();
		private List<SpaceForm> forms = new List<SpaceForm>();
		private List<RoomStretch> stretchX = new List<RoomStretch>(), stretchZ = new List<RoomStretch>();

		private RoomPreset()
		{
		}

		/// <summary>Its name, which nothing else in a library has, however it is spelled.</summary>
		public string Id { get; private set; }
		/// <summary>What it is like to come into it, in a sentence or two.</summary>
		public string About { get; private set; } = "";
		public IReadOnlyList<RoomRole> Roles => roles;
		public IReadOnlyList<DungeonStyle> Styles => styles;
		public IReadOnlyList<SpaceForm> Forms => forms;
		/// <summary>How often it is picked next to others; 1 is usual, 0 never.</summary>
		public float Weight { get; private set; } = 1f;
		/// <summary>In cells, as it is drawn (x to the right, z up the page), at its smallest.</summary>
		public int SizeX { get; private set; }
		public int SizeZ { get; private set; }
		/// <summary>How many storeys high it is.</summary>
		public int Levels { get; private set; }
		/// <summary>How many columns and rows stretching can add to that.</summary>
		public int MostX { get; private set; }
		public int MostZ { get; private set; }
		public IReadOnlyList<RoomStretch> StretchX => stretchX;
		public IReadOnlyList<RoomStretch> StretchZ => stretchZ;

		public bool Suits(RoomRole role) => roles.Contains(role);
		public bool Suits(DungeonStyle style) => styles.Contains(style);
		public bool Suits(SpaceForm form) => forms.Contains(form);

		/// <summary>The same room, picked more or less often.</summary>
		public RoomPreset Weighed(float weight)
		{
			var other = (RoomPreset)MemberwiseClone();
			other.Weight = weight;
			return other;
		}
	}
}
