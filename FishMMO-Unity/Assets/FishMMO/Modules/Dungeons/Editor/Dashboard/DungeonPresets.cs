#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>One ready-made kind of dungeon, a click on the Dungeons page.</summary>
	public sealed class DungeonPreset
	{
		public readonly string Name;
		/// <summary>What it is, in a few plain words.</summary>
		public readonly string Words;
		private readonly DungeonSettings settings;

		public DungeonPreset(string name, string words, DungeonSettings settings)
		{
			Name = name;
			Words = words;
			this.settings = settings;
		}

		/// <summary>Its numbers, as a copy. What belongs to the look is taken from <paramref name="current"/>: how ruined it is, its kits, how its rooms are laid out and what they were for, how much of it is flooded, and how big those are it is made for.</summary>
		public DungeonSettings Make(DungeonSettings current = null)
		{
			DungeonSettings made = settings.Clone();
			if (current != null)
			{
				made.Ruin = current.Ruin;
				made.Mix = current.Mix?.Clone();
				made.Uses = current.Uses != null ? new List<string>(current.Uses) : null;
				made.Fits = current.Fits;
				made.FitsWide = current.FitsWide;
				made.BossFits = current.BossFits;
				made.Style = current.Style;
				made.Presets = current.Presets;
				made.Passages = current.Passages;
				made.Links = current.Links;
				made.LinkKinds = current.LinkKinds != null ? new List<int>(current.LinkKinds) : new List<int>();
				made.Areas = current.Areas;
				made.AreaKinds = current.AreaKinds != null ? new List<int>(current.AreaKinds) : new List<int>();
				made.Flood = current.Flood;
				made.FloodBreathable = current.FloodBreathable;
				made.OwnRooms = current.OwnRooms != null ? new List<string>(current.OwnRooms) : new List<string>();
			}
			return made;
		}

		/// <summary>Whether <paramref name="other"/> has exactly this preset's numbers.</summary>
		public bool Matches(DungeonSettings other)
		{
			DungeonSettings s = settings;
			return other != null && s.MainRooms == other.MainRooms && s.SideRooms == other.SideRooms && s.Floors == other.Floors
				&& s.Direction == other.Direction && s.LockedDoors == other.LockedDoors && s.SecretRooms == other.SecretRooms
				&& s.Loops == other.Loops && s.Shortcuts == other.Shortcuts && s.Holes == other.Holes && s.Lifts == other.Lifts
				&& s.MiniBosses == other.MiniBosses && s.Vistas == other.Vistas && Mathf.Approximately(s.Traps, other.Traps)
				&& Mathf.Approximately(s.RoomScale, other.RoomScale) && Mathf.Approximately(s.ShortWays, other.ShortWays);
		}
	}

	/// <summary>The ready-made kinds of dungeon.</summary>
	public static class DungeonPresets
	{
		public static readonly DungeonPreset SmallCrypt = new DungeonPreset("Small crypt", "Short, one key",
			new DungeonSettings
			{
				MainRooms = 7, SideRooms = 2, Floors = 3, Direction = DungeonDirection.Down, LockedDoors = 1, SecretRooms = 1, Loops = 0,
				Shortcuts = 1, Holes = 1, MiniBosses = 0, Vistas = 0, Traps = 0.2f, RoomScale = 0.85f,
			});

		public static readonly DungeonPreset Classic = new DungeonPreset("Classic", "A bit of all",
			new DungeonSettings
			{
				MainRooms = 10, SideRooms = 6, Floors = 5, Direction = DungeonDirection.Down, LockedDoors = 2, SecretRooms = 2, Loops = 2,
				Shortcuts = 2, Holes = 2, Lifts = 2, MiniBosses = 1, Vistas = 5, Traps = 0.25f, RoomScale = 1f,
			});

		public static readonly DungeonPreset DeepDelve = new DungeonPreset("Deep delve", "Nine floors down",
			new DungeonSettings
			{
				MainRooms = 14, SideRooms = 7, Floors = 9, Direction = DungeonDirection.Down, LockedDoors = 3, SecretRooms = 3, Loops = 2,
				Shortcuts = 3, Holes = 5, Lifts = 3, MiniBosses = 2, Vistas = 2, Traps = 0.35f, RoomScale = 1f,
			});

		public static readonly DungeonPreset Tower = new DungeonPreset("Tower", "Up, with views",
			new DungeonSettings
			{
				MainRooms = 14, SideRooms = 3, Floors = 10, Direction = DungeonDirection.Up, LockedDoors = 2, SecretRooms = 1, Loops = 1,
				Shortcuts = 2, Holes = 3, Lifts = 4, MiniBosses = 1, Vistas = 14, Traps = 0.15f, RoomScale = 0.9f,
			});

		public static readonly DungeonPreset Labyrinth = new DungeonPreset("Labyrinth", "Loops, secrets",
			new DungeonSettings
			{
				MainRooms = 14, SideRooms = 16, Floors = 4, Direction = DungeonDirection.Wander, LockedDoors = 2, SecretRooms = 6, Loops = 8,
				Shortcuts = 2, Holes = 2, MiniBosses = 1, Vistas = 0, Traps = 0.5f, RoomScale = 0.75f,
			});

		public static readonly DungeonPreset Raid = new DungeonPreset("Raid", "Long, grand halls",
			new DungeonSettings
			{
				MainRooms = 20, SideRooms = 10, Floors = 7, Direction = DungeonDirection.Wander, LockedDoors = 4, SecretRooms = 4, Loops = 4,
				Shortcuts = 4, Holes = 3, Lifts = 4, MiniBosses = 4, Vistas = 8, Traps = 0.3f, RoomScale = 1.4f,
			});

		/// <summary>In the order the page shows them.</summary>
		public static readonly IReadOnlyList<DungeonPreset> All = new[] { SmallCrypt, Classic, DeepDelve, Tower, Labyrinth, Raid };

		/// <summary>The preset these settings are, or null when they have been changed by hand.</summary>
		public static DungeonPreset Of(DungeonSettings settings)
		{
			foreach (DungeonPreset preset in All)
			{
				if (preset.Matches(settings))
				{
					return preset;
				}
			}
			return null;
		}
	}
}
#endif
