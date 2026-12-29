using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// What a game adds to the making of its dungeons in code of its own, outside this module. Nothing is added unless one is set.
	/// It must answer the same everywhere: a dungeon is laid from its number by the server and by every client.
	/// </summary>
	public abstract class DungeonAddOn
	{
		/// <summary>The game's own, or null. Set once, before any dungeon is made.</summary>
		public static DungeonAddOn Current { get; set; }

		/// <summary>Whether it has rooms for a use in a dungeon with this library.</summary>
		public virtual bool Has(RoomLibrary library, RoomRole role) => false;

		/// <summary>The rooms to choose from for a use, instead of the usual ones; null for the usual ones.</summary>
		/// <param name="used">The names of the rooms already laid.</param>
		public virtual List<RoomPreset> Rooms(RoomLibrary library, RoomRole role, SpaceForm form, List<string> used) => null;

		/// <summary>What a space looks like, or null for what it usually would. Never asked for a great area.</summary>
		public virtual AreaDesign DesignOf(DungeonPlan plan, DungeonSpace space) => null;

		/// <summary>Whether it sees to a landmark of a plan by itself: no piece of a kit is put there.</summary>
		public virtual bool Owns(DungeonPlan plan, DungeonLandmark landmark) => false;

		/// <summary>Puts what is to be seen first into a space (<see cref="AreaWorks.Put"/>); false for what is usually there.</summary>
		public virtual bool Furnish(AreaWorks works, DungeonRandom random) => false;

		internal static bool HasOwn(RoomLibrary library, RoomRole role) => Current != null && Current.Has(library, role);

		internal static bool IsOwned(DungeonPlan plan, DungeonLandmark landmark) => Current != null && Current.Owns(plan, landmark);

		/// <summary>What the game says a space looks like, or null.</summary>
		public static AreaDesign Look(DungeonPlan plan, DungeonSpace space) => Current?.DesignOf(plan, space);
	}
}
