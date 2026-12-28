#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>Where a room comes from.</summary>
	public enum RoomSource
	{
		/// <summary>It comes with the game.</summary>
		Game,
		/// <summary>Drawn for every dungeon of this project.</summary>
		Project,
		/// <summary>Drawn for one dungeon alone.</summary>
		Dungeon,
	}

	/// <summary>One room of the library as the page lists it.</summary>
	public sealed class RoomEntry
	{
		public string Name, Text;
		public RoomSource Source;
		/// <summary>Drawn from its text, right or wrong.</summary>
		public RoomDraft Draft;
		/// <summary>Why it cannot be used, or null.</summary>
		public string Problem;
		/// <summary>How often the dungeon that is open uses it, against what is usual; 0 leaves it out.</summary>
		public float Times = 1f;
		/// <summary>Whether that dungeon can use it: one drawn for the project later than the dungeon was made has to be given to it.</summary>
		public bool Known = true;
	}

	/// <summary>
	/// The rooms there are to choose from, and what a dungeon says about them. A dungeon keeps it all in one list of texts
	/// (<see cref="DungeonSettings.OwnRooms"/>): rooms drawn for it, and orders, which are a room's name and a weight.
	/// </summary>
	public static class RoomBook
	{
		/// <summary>What "Use this one more" makes of a room's usual share.</summary>
		public const float More = 3f;

		/// <summary>The name in a room's text.</summary>
		public static string NameOf(string text)
		{
			foreach (string line in (text ?? string.Empty).Split('\n'))
			{
				if (line.StartsWith("room ", StringComparison.Ordinal))
				{
					return line.Substring(5).Trim();
				}
			}
			return string.Empty;
		}

		/// <summary>Whether a text only says how often a room is used, and draws none.</summary>
		public static bool IsOrder(string text) => !("\n" + text).Contains("\nlevel");

		private static bool IsAbout(string text, string name, bool order) => IsOrder(text) == order && string.Equals(NameOf(text), name, StringComparison.OrdinalIgnoreCase);

		/// <summary>How often a dungeon uses a room, against what is usual: 1 when it says nothing.</summary>
		public static float Times(DungeonSettings settings, string name)
		{
			float times = 1f;
			foreach (string text in settings?.OwnRooms ?? new List<string>())
			{
				if (IsAbout(text, name, true))
				{
					foreach (string line in text.Split('\n'))
					{
						if (line.StartsWith("weight ", StringComparison.Ordinal) && float.TryParse(line.Substring(7), NumberStyles.Float, CultureInfo.InvariantCulture, out float said))
						{
							times *= said;
						}
					}
				}
			}
			return times;
		}

		/// <summary>Has a dungeon use a room more or less often; 0 never, 1 as usual.</summary>
		public static void SetTimes(DungeonSettings settings, string name, float times)
		{
			settings.OwnRooms ??= new List<string>();
			settings.OwnRooms.RemoveAll(text => IsAbout(text, name, true));
			if (times != 1f)
			{
				// Behind the rooms: an order is about a room that is there already.
				settings.OwnRooms.Add($"room {name}\nweight {times.ToString("0.###", CultureInfo.InvariantCulture)}");
			}
		}

		/// <summary>The text of a room a dungeon has for itself, or null.</summary>
		public static string Own(DungeonSettings settings, string name) => settings?.OwnRooms?.Find(text => IsAbout(text, name, false));

		/// <summary>Gives a dungeon a room, in place of one of the same name.</summary>
		public static void Give(DungeonSettings settings, string text) => Give(settings.OwnRooms ??= new List<string>(), text);

		/// <summary>Puts a room in a list, in place of one of the same name, and before every order.</summary>
		public static void Give(List<string> rooms, string text)
		{
			string name = NameOf(text);
			int at = rooms.FindIndex(one => IsAbout(one, name, false));
			if (at >= 0)
			{
				rooms[at] = text;
				return;
			}
			int first = rooms.FindIndex(IsOrder);
			rooms.Insert(first < 0 ? rooms.Count : first, text);
		}

		/// <summary>Takes a room, and what is said about it, out of a list.</summary>
		public static void Take(List<string> rooms, string name)
		{
			rooms?.RemoveAll(text => string.Equals(NameOf(text), name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Gives settings every one of the project's rooms they do not have a room of the same name for.</summary>
		public static void GiveAll(DungeonSettings settings, IEnumerable<string> project)
		{
			foreach (string text in project)
			{
				if (Own(settings, NameOf(text)) == null)
				{
					Give(settings, text);
				}
			}
		}

		/// <summary>
		/// Every room, the dungeon's and the project's own first, then the game's: one of the same name takes the place of the
		/// one behind it.
		/// </summary>
		public static List<RoomEntry> List(DungeonSettings settings, IReadOnlyList<string> project)
		{
			var all = new List<RoomEntry>();
			var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			void Add(string text, RoomSource source, bool check)
			{
				string name = NameOf(text);
				if (!named.Add(name))
				{
					return;
				}
				string problem = null;
				if (check && !RoomPreset.TryParse(text, out _, out problem))
				{
					problem ??= "It cannot be read.";
				}
				all.Add(new RoomEntry { Name = name, Text = text, Source = source, Draft = RoomDraft.Read(text), Problem = problem, Times = Times(settings, name), Known = source == RoomSource.Game || settings == null || Own(settings, name) != null });
			}
			foreach (string text in settings?.OwnRooms ?? new List<string>())
			{
				if (!IsOrder(text))
				{
					bool shared = false;
					foreach (string one in project)
					{
						shared |= one == text;
					}
					Add(text, shared ? RoomSource.Project : RoomSource.Dungeon, true);
				}
			}
			foreach (string text in project)
			{
				Add(text, RoomSource.Project, true);
			}
			foreach (RoomPreset preset in RoomLibrary.Shared.All)
			{
				Add(preset.Write(), RoomSource.Game, false);
			}
			return all;
		}

		/// <summary>The rooms for a use, a style and with some words in their name or in what is said of them; null for any of the first two.</summary>
		public static List<RoomEntry> Find(List<RoomEntry> all, RoomRole? role, DungeonStyle? style, string words)
		{
			string[] parts = (words ?? string.Empty).ToLowerInvariant().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
			return all.FindAll(room =>
			{
				string text = (room.Name + " " + room.Draft.About).ToLowerInvariant();
				return (role == null || room.Draft.Roles.Contains(role.Value)) && (style == null || room.Draft.Styles.Contains(style.Value)) && Array.TrueForAll(parts, part => text.Contains(part));
			});
		}

		/// <summary>A name no room of a list has: "Stepped Well 2".</summary>
		public static string Free(string name, IEnumerable<string> taken)
		{
			var names = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
			string free = name;
			for (int i = 2; names.Contains(free); i++)
			{
				free = $"{name} {i}";
			}
			return free;
		}

		// ── In words ──────────────────────────────────────────────────

		public static string RoleWords(RoomRole role)
		{
			switch (role)
			{
				case RoomRole.Start: return "Entrance";
				case RoomRole.Hub: return "Great hall";
				case RoomRole.Key: return "Key room";
				case RoomRole.Treasure: return "Treasure";
				case RoomRole.MiniBoss: return "Champion";
				case RoomRole.Rest: return "Shrine";
				case RoomRole.Boss: return "Boss";
				case RoomRole.Secret: return "Hidden";
				case RoomRole.Passage: return "Passage";
				default: return "Room";
			}
		}

		/// <summary>"Boss, Champion. Monument, Vault".</summary>
		public static string For(RoomDraft room)
			=> string.Join(", ", room.Roles.ConvertAll(RoleWords)) + ". " + string.Join(", ", room.Styles.ConvertAll(DungeonStyles.Name));

		/// <summary>"40 by 45 metres, 3 levels", with how much larger it may be laid.</summary>
		public static string Size(RoomDraft room)
		{
			int cell = (int)DungeonPlan.CellSize, wide = room.Columns, deep = room.Rows, moreWide = 0, moreDeep = 0;
			foreach (RoomStretch stretch in room.StretchX)
			{
				wide += stretch.Least;
				moreWide += stretch.Most - stretch.Least;
			}
			foreach (RoomStretch stretch in room.StretchZ)
			{
				deep += stretch.Least;
				moreDeep += stretch.Most - stretch.Least;
			}
			string words = $"{wide * cell} by {deep * cell} metres, {room.Levels} {(room.Levels == 1 ? "level" : "levels")}";
			return moreWide + moreDeep > 0 ? $"{words}; up to {(wide + moreWide) * cell} by {(deep + moreDeep) * cell}" : words;
		}

		/// <summary>What a dungeon says about a room.</summary>
		public static string TimesWords(RoomEntry room) => !room.Known ? "Not in this dungeon yet" : room.Times <= 0f ? "Left out of this dungeon" : room.Times < 1f ? "Used less in this dungeon" : room.Times > 1f ? "Used more in this dungeon" : string.Empty;

		public static string SourceWords(RoomSource source) => source == RoomSource.Game ? "Comes with the game" : source == RoomSource.Project ? "Yours, for every dungeon" : "Yours, for this dungeon only";

		/// <summary>Where in a room something is that a sentence about it names.</summary>
		public static bool TryPlace(string words, out int level, out int column, out int row)
		{
			Match at = Regex.Match(words ?? string.Empty, @"level (\d+), column (\d+), row (\d+)");
			level = column = row = 0;
			return at.Success && int.TryParse(at.Groups[1].Value, out level) && int.TryParse(at.Groups[2].Value, out column) && int.TryParse(at.Groups[3].Value, out row);
		}

		/// <summary>What was said of a room, without its name before it and begun with a capital.</summary>
		public static string Sentence(string why, string name)
		{
			why = why ?? string.Empty;
			if (!string.IsNullOrEmpty(name) && why.StartsWith(name + ": ", StringComparison.Ordinal))
			{
				why = why.Substring(name.Length + 2);
			}
			return why.Length > 0 ? char.ToUpperInvariant(why[0]) + why.Substring(1) : why;
		}

		/// <summary>The numbers that matter about a room, each in a few words; more of them for a fight with a champion or a boss.</summary>
		public static List<string> Figures(RoomFigures figures, RoomPreset preset)
		{
			var lines = new List<string>
			{
				$"{figures.FloorCells} cells of floor at {figures.Heights} {(figures.Heights == 1 ? "height" : "heights")}, doors in {figures.WaysIn} {DungeonFacts.Plural(figures.WaysIn, "wall")}.",
			};
			if (preset.Suits(RoomRole.Boss) || preset.Suits(RoomRole.MiniBoss))
			{
				lines.Add($"To fight on: {figures.FightCells} cells, {DungeonSizes.Metres(figures.Across)} m across and {DungeonSizes.Metres(figures.High)} m high.");
				lines.Add($"Cover: {Mathf.RoundToInt(figures.HiddenShare * 100f)}% is out of sight from the middle" + (figures.CoverFar < 0 ? "." : $", and never more than {figures.CoverFar} {DungeonFacts.Plural(figures.CoverFar, "cell")} away."));
				lines.Add($"Ways round: {figures.Loops}, of them {figures.WideLoops} two cells wide.");
			}
			return lines;
		}
	}
}
#endif
