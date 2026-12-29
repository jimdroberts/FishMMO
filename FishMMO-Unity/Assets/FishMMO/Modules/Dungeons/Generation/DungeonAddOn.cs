using System;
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

		/// <summary>Whole dungeons of the game's own, name and a few plain words, for the Dungeons page to offer beside the ready-made shapes.</summary>
		public virtual IReadOnlyList<(string name, string words)> Dungeons => Array.Empty<(string, string)>();

		/// <summary>The settings of one of <see cref="Dungeons"/>, built from the kits of a mix; null for a name there is none of.</summary>
		public virtual DungeonSettings SettingsOf(string name, DungeonMix mix) => null;

		/// <summary>Whether it has rooms for a use in a dungeon with this library.</summary>
		public virtual bool Has(RoomLibrary library, RoomRole role) => false;

		/// <summary>The rooms to choose from for a use, instead of the usual ones; null for the usual ones.</summary>
		/// <param name="used">The names of the rooms already laid.</param>
		public virtual List<RoomPreset> Rooms(RoomLibrary library, RoomRole role, SpaceForm form, List<string> used) => null;

		/// <summary>How many things that the game wants are not in a plan; of several dungeons the one that lacks the least is taken.</summary>
		public virtual int Missing(DungeonPlan plan) => 0;

		/// <summary>What a space looks like, or null for what it usually would. Never asked for a great area.</summary>
		public virtual AreaDesign DesignOf(DungeonPlan plan, DungeonSpace space) => null;

		/// <summary>Whether it sees to a landmark of a plan by itself: no piece of a kit is put there.</summary>
		public virtual bool Owns(DungeonPlan plan, DungeonLandmark landmark) => false;

		/// <summary>Puts what is to be seen first into a space (<see cref="AreaWorks.Put"/>); false for what is usually there.</summary>
		public virtual bool Furnish(AreaWorks works, DungeonRandom random) => false;

		internal static bool HasOwn(RoomLibrary library, RoomRole role) => Current != null && Current.Has(library, role);

		internal static int MissingFrom(DungeonPlan plan) => Current != null ? Math.Max(0, Current.Missing(plan)) : 0;

		internal static bool IsOwned(DungeonPlan plan, DungeonLandmark landmark) => Current != null && Current.Owns(plan, landmark);

		/// <summary>What the game says a space looks like, or null.</summary>
		public static AreaDesign Look(DungeonPlan plan, DungeonSpace space) => Current?.DesignOf(plan, space);
	}
}
