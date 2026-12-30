using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Which way the way to the boss leads.</summary>
	public enum DungeonDirection
	{
		/// <summary>Deeper with every stretch, as a crypt or a mine.</summary>
		Down,
		/// <summary>Higher with every stretch, as a tower or a mountain hold.</summary>
		Up,
		/// <summary>Up and down as it goes.</summary>
		Wander,
	}

	/// <summary>
	/// What a dungeon is asked to be. Every number is a wish the generator meets when there is room for it, except the way
	/// from the start to the boss, which every dungeon has. The dashboard page shows them as a handful of sliders.
	/// </summary>
	[Serializable]
	public sealed class DungeonSettings
	{
		/// <summary>The most floors a dungeon can have.</summary>
		public const int MostFloors = 12;
		/// <summary>The most great areas one can have, and the fewest floors one with any has.</summary>
		public const int MostAreas = 4, AreaFloors = 5;

		/// <summary>The most strong enemies one can have besides its boss.</summary>
		public const int MostMiniBosses = 8;

		[Tooltip("Rooms on the way from the entrance to the boss, both included.")]
		[Range(4, 24)] public int MainRooms = 10;
		[Tooltip("Rooms off the main way: treasure, shrines, dead ends.")]
		[Range(0, 24)] public int SideRooms = 6;
		[Tooltip("How many floors the dungeon spreads over.")]
		[Range(1, MostFloors)] public int Floors = 5;
		[Tooltip("Which way the way to the boss leads.")]
		public DungeonDirection Direction = DungeonDirection.Down;
		[Tooltip("Locked doors on the main way. Each one's key is always found before it.")]
		[Range(0, 4)] public int LockedDoors = 2;
		[Tooltip("Hidden rooms behind false walls.")]
		[Range(0, 8)] public int SecretRooms = 2;
		[Tooltip("Extra corridors that join rooms already reached, so the dungeon is not one long line.")]
		[Range(0, 8)] public int Loops = 2;
		[Tooltip("Ways back that open from the far side only: found on the way out, they save the walk.")]
		[Range(0, 4)] public int Shortcuts = 2;
		[Tooltip("Broken floors that drop into the room below. There is always a way back up.")]
		[Range(0, 8)] public int Holes = 2;
		[Tooltip("Strong enemies on the way, besides the boss.")]
		[Range(0, MostMiniBosses)] public int MiniBosses = 1;
		[Tooltip("Broken outer walls that look out over the land.")]
		[Range(0, 16)] public int Vistas = 5;
		[Tooltip("How much of the dungeon is trapped: 0 none, 1 every corridor and hall that can be.")]
		[Range(0f, 1f)] public float Traps = 0.25f;
		[Tooltip("Room size: 0.7 cramped, 1 normal, 1.5 grand.")]
		[Range(0.7f, 1.5f)] public float RoomScale = 1f;
		[Tooltip("How ruined the place is: 0 whole, 1 a wreck.")]
		[Range(0f, 1f)] public float Ruin = 0.4f;

		[Tooltip("The tallest body that must be able to walk everywhere, metres: the whole dungeon is built larger for it. 0 is the usual size.")]
		[Range(0f, DungeonScale.TallestFit)] public float Fits;
		[Tooltip("How wide that body is, metres, for creatures wider than people are. 0 works it out from the height.")]
		[Range(0f, DungeonScale.WidestFit)] public float FitsWide;
		[Tooltip("How tall the boss is, metres, when it is larger than the doors: only its own room is made to hold it. 0 is the usual size.")]
		[Range(0f, DungeonScale.TallestBoss)] public float BossFits;
		[Tooltip("How many of the rooms lie close to the one before, with a short corridor between: 0 as usual, 1 all that can.")]
		[Range(0f, 1f)] public float ShortWays;

		[Tooltip("How its rooms are laid out: a tomb's chambers, a tower's landings, a cave's hollows. Any: every kind of room that suits.")]
		public DungeonStyle Style = DungeonStyle.Any;
		[Tooltip("How many of the rooms are drawn from the room presets: 0 none, only plain halls; 1 every room one fits for.")]
		[Range(0f, 1f)] public float Presets = 1f;
		[Tooltip("How often the way from one room to the next leads over something worth crossing: a bridge, a winding stair, a stepped hall.")]
		[Range(0f, 1f)] public float Passages = 0.4f;
		[Tooltip("How many of these crossings are whole chambers laid for this dungeon alone: a causeway over water, a hall of piers, a stair down a well. 0: only the drawn ones.")]
		[Range(0f, 1f)] public float Links = 0.7f;
		[Tooltip("Which kinds of linking chamber these are, by their numbers. Empty: any there are.")]
		public List<int> LinkKinds = new List<int>();
		[Tooltip("Room presets of its own, as text, besides the game's.")]
		public List<string> OwnRooms = new List<string>();

		[Tooltip("How much of it stands under water, from its lowest floor up: 0 dry, 0.5 the lower half, 1 to the roof. One swims there.")]
		[Range(0f, 1f)] public float Flood;
		[Tooltip("Nobody runs out of breath in that water. Off: one has to find air in time.")]
		public bool FloodBreathable = true;

		[Tooltip("Pillars that rise from the floor of a high room to its gallery and sink again, by themselves: a quick way up. There is always another.")]
		[Range(0, 8)] public int Lifts;

		[Tooltip("How much moves by itself in its great areas: ferries, platforms that rise, stones that sink, bridges that fall. 0 nothing, 1 as much as there is room for. There is always another way.")]
		[Range(0f, 1f)] public float Moving = 0.5f;

		[Tooltip("How many great areas it is laid round: caverns as wide as a village and as high as the whole dungeon, with ways along their walls and through the open. 0: rooms and corridors only.")]
		[Range(0, MostAreas)] public int Areas;
		[Tooltip("Which kinds of great area these are, by their numbers. Empty: any there are.")]
		public List<int> AreaKinds = new List<int>();
		/// <summary>The least and the most a cavern measures across, in metres.</summary>
		public const int LeastCavern = 200, MostCavern = 1000;
		[Tooltip("One cavern this many metres across in place of the great areas, with a country of its own in it: 200 to 1000. 0: great areas of the usual size.")]
		[Range(0, MostCavern)] public int Cavern;

		[Tooltip("The kits it is built from, one after another. Empty: one kit throughout.")]
		public DungeonMix Mix = new DungeonMix();

		[Tooltip("What the built rooms were for: a library, a prison, a store. Empty: what their kit says.")]
		public List<string> Uses = new List<string>();

		/// <summary>A copy that can be changed without changing this one, its lists included.</summary>
		public DungeonSettings Clone()
		{
			var copy = (DungeonSettings)MemberwiseClone();
			copy.Mix = Mix?.Clone();
			copy.Uses = Uses != null ? new List<string>(Uses) : null;
			copy.AreaKinds = AreaKinds != null ? new List<int>(AreaKinds) : null;
			copy.LinkKinds = LinkKinds != null ? new List<int>(LinkKinds) : null;
			copy.OwnRooms = OwnRooms != null ? new List<string>(OwnRooms) : null;
			return copy;
		}

		/// <summary>The settings brought inside what the generator can build.</summary>
		public DungeonSettings Clamped()
		{
			DungeonSettings s = Clone();
			s.MainRooms = Mathf.Clamp(s.MainRooms, 4, 24);
			s.SideRooms = Mathf.Clamp(s.SideRooms, 0, 24);
			s.Floors = Mathf.Clamp(s.Floors, 1, MostFloors);
			// A room to each side of a lock at least, and one more for the start and the boss's.
			s.LockedDoors = Mathf.Clamp(s.LockedDoors, 0, Mathf.Min(4, (s.MainRooms - 2) / 2));
			s.SecretRooms = Mathf.Clamp(s.SecretRooms, 0, 8);
			s.Loops = Mathf.Clamp(s.Loops, 0, 8);
			s.Shortcuts = Mathf.Clamp(s.Shortcuts, 0, 4);
			s.Holes = Mathf.Clamp(s.Holes, 0, 8);
			s.MiniBosses = Mathf.Clamp(s.MiniBosses, 0, MostMiniBosses);
			s.Vistas = Mathf.Clamp(s.Vistas, 0, 16);
			s.Traps = Mathf.Clamp01(s.Traps);
			s.RoomScale = Mathf.Clamp(s.RoomScale, 0.7f, 1.5f);
			s.Ruin = Mathf.Clamp01(s.Ruin);
			s.Fits = Size(s.Fits, DungeonScale.TallestFit);
			s.FitsWide = Size(s.FitsWide, DungeonScale.WidestFit);
			s.BossFits = Size(s.BossFits, DungeonScale.TallestBoss);
			s.ShortWays = Size(s.ShortWays, 1f);
			s.Presets = Size(s.Presets, 1f);
			s.Passages = Size(s.Passages, 1f);
			s.Links = Size(s.Links, 1f);
			s.LinkKinds = s.LinkKinds ?? new List<int>();
			s.Flood = Size(s.Flood, 1f);
			s.Lifts = Mathf.Clamp(s.Lifts, 0, 8);
			// Great areas are laid among rooms from presets, and want depth to look into.
			s.Areas = s.Presets > 0f ? Mathf.Clamp(s.Areas, 0, MostAreas) : 0;
			// There is one of these, and it takes all the room there is.
			s.Cavern = s.Areas > 0 && s.Cavern > 0 ? Mathf.Clamp(s.Cavern, LeastCavern, MostCavern) : 0;
			s.Areas = s.Cavern > 0 ? 1 : s.Areas;
			s.Moving = s.Areas > 0 ? Size(s.Moving, 1f) : 0f;
			s.Floors = s.Areas > 0 ? Mathf.Max(s.Floors, AreaFloors) : s.Floors;
			s.AreaKinds = s.AreaKinds ?? new List<int>();
			// The water would run out through a broken outer wall.
			s.Vistas = s.Flood > 0f ? 0 : s.Vistas;
			s.OwnRooms = s.OwnRooms != null ? s.OwnRooms.FindAll(room => !string.IsNullOrWhiteSpace(room)) : new List<string>();
			s.Mix = (s.Mix ?? new DungeonMix()).Clamped();
			s.Uses = s.Uses != null ? s.Uses.FindAll(use => !string.IsNullOrEmpty(use)) : new List<string>();
			return s;
		}

		/// <summary>From 0 to the most there is; 0 as well for what is no number.</summary>
		private static float Size(float value, float most) => value > 0f ? Mathf.Min(value, most) : 0f;
	}
}
