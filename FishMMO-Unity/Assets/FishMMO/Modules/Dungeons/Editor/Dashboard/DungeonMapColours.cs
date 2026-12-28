#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The map's colours, in one place for the map and its legend.</summary>
	public static class DungeonMapColours
	{
		public static readonly Color Back = Rgb(30, 31, 34);
		public static readonly Color Corridor = Rgb(66, 70, 78);
		public static readonly Color Wall = Rgb(204, 209, 218);
		public static readonly Color Rail = Rgb(150, 156, 168);
		public static readonly Color View = Rgb(108, 190, 255);
		public static readonly Color OneWay = Rgb(255, 255, 255);
		public static readonly Color HiddenDoor = Rgb(198, 130, 255);
		public static readonly Color Hole = Rgb(12, 12, 14);
		public static readonly Color HoleRim = Rgb(240, 150, 90);
		/// <summary>What leads down is in one colour: holes, where they land, and stairs down.</summary>
		public static readonly Color Down = HoleRim;
		public static readonly Color Trap = Rgb(255, 122, 66);
		public static readonly Color Trail = Rgb(255, 236, 140);
		/// <summary>The way in to the boss, and the way back out afterwards.</summary>
		public static readonly Color WayIn = Rgb(255, 214, 92), WayOut = Rgb(120, 226, 190);
		public static readonly Color Water = Rgb(52, 122, 178);
		public static readonly Color Pier = Rgb(222, 212, 186);
		public static readonly Color Landmark = Rgb(250, 226, 150);
		/// <summary>The bars of a window between two rooms.</summary>
		public static readonly Color Window = Rgb(150, 206, 240);

		/// <summary>A floor raised by so many quarters of a storey is lighter by as many shades; water stands on it blue.</summary>
		public static Color Raised(Color floor, float quarters, bool wet)
		{
			Color colour = Color.Lerp(floor, Color.white, 0.13f * quarters);
			return wet ? Color.Lerp(colour, Water, 0.62f) : colour;
		}

		private static readonly Color[] locks =
		{
			Rgb(255, 111, 181), Rgb(64, 214, 232), Rgb(190, 226, 72), Rgb(255, 196, 64),
		};

		/// <summary>A lock's colour, the same as its key's.</summary>
		public static Color Lock(int index) => locks[((index % locks.Length) + locks.Length) % locks.Length];

		public static Color Role(RoomRole role)
		{
			switch (role)
			{
				case RoomRole.Start: return Rgb(52, 138, 84);
				case RoomRole.Hub: return Rgb(74, 104, 150);
				case RoomRole.Key: return Rgb(120, 112, 88);
				case RoomRole.Treasure: return Rgb(168, 130, 34);
				case RoomRole.MiniBoss: return Rgb(170, 88, 44);
				case RoomRole.Rest: return Rgb(38, 128, 132);
				case RoomRole.Boss: return Rgb(172, 48, 52);
				case RoomRole.Secret: return Rgb(110, 72, 150);
				case RoomRole.Passage: return Rgb(92, 116, 120);
				default: return Rgb(94, 100, 112);
			}
		}

		private static readonly Color[] kits =
		{
			Rgb(86, 136, 200), Rgb(206, 142, 62), Rgb(98, 160, 98), Rgb(184, 92, 138), Rgb(76, 166, 170), Rgb(196, 182, 88), Rgb(140, 112, 196), Rgb(196, 98, 78),
			Rgb(136, 148, 162), Rgb(156, 116, 82), Rgb(142, 176, 72), Rgb(214, 148, 160),
		};

		/// <summary>The colour that stands for a dungeon's kit, by its number. Not the kit's own: two of one land look alike.</summary>
		public static Color Kit(int index) => kits[((index % kits.Length) + kits.Length) % kits.Length];

		/// <summary>A space's floor: its role's colour; a key's room leans to its lock's colour.</summary>
		public static Color Floor(DungeonSpace space)
		{
			if (!space.IsRoom)
			{
				return Corridor;
			}
			Color colour = Role(space.Role);
			return space.Key >= 0 ? Color.Lerp(colour, Lock(space.Key), 0.28f) : colour;
		}

		/// <summary>The rooms the legend names, with their words.</summary>
		public static readonly IReadOnlyList<(RoomRole role, string words)> Legend = new[]
		{
			(RoomRole.Start, "Entrance"), (RoomRole.Normal, "Room"), (RoomRole.Hub, "Great hall"), (RoomRole.Key, "Key room"),
			(RoomRole.Treasure, "Treasure"), (RoomRole.MiniBoss, "Strong enemy"), (RoomRole.Rest, "Shrine"),
			(RoomRole.Secret, "Hidden room"), (RoomRole.Passage, "Passage"), (RoomRole.Boss, "Boss"),
		};

		private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
	}
}
#endif
