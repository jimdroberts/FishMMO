using System;
using System.Collections.Generic;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>The room presets a dungeon can be made of: the game's own, and a design's besides. Never changes once it is made, so any thread may read it.</summary>
	public sealed class RoomLibrary
	{
		/// <summary>With fewer of a style's own rooms for a use than this, the rooms for any style are offered as well.</summary>
		private const int Enough = 4;

		private static readonly Lazy<RoomLibrary> shared = new Lazy<RoomLibrary>(() => new RoomLibrary(null, RoomPresets.Texts()));

		private readonly List<RoomPreset> all = new List<RoomPreset>();
		/// <summary>Where each room is in <see cref="all"/>, by its name. Only ever asked, never listed.</summary>
		private readonly Dictionary<string, int> places = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		private readonly List<string> problems = new List<string>();

		private RoomLibrary(RoomLibrary under, List<string> texts)
		{
			if (under != null)
			{
				foreach (RoomPreset room in under.all)
				{
					places.Add(room.Id, all.Count);
					all.Add(room);
				}
			}
			int given = all.Count;
			var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string text in texts)
			{
				foreach (string one in RoomPreset.Split(text))
				{
					if (under != null && RoomPreset.IsOrder(one))
					{
						Order(one);
						continue;
					}
					if (!RoomPreset.TryParse(one, out RoomPreset room, out string why))
					{
						problems.Add(why);
						continue;
					}
					if (!named.Add(room.Id))
					{
						problems.Add($"{room.Id}: there are two rooms of this name; the first one counts.");
					}
					else if (places.TryGetValue(room.Id, out int place) && place < given)
					{
						all[place] = room;
					}
					else
					{
						places.Add(room.Id, all.Count);
						all.Add(room);
					}
				}
			}
		}

		/// <summary>A room's name and a weight and nothing else: how often the room of that name is picked here, against what is usual for it.</summary>
		private void Order(string text)
		{
			if (!RoomPreset.TryParseOrder(text, out string id, out float times, out string why))
			{
				problems.Add(why);
			}
			else if (!places.TryGetValue(id, out int place))
			{
				problems.Add($"{id}: there is no room of this name to change the weight of.");
			}
			else
			{
				all[place] = all[place].Weighed(all[place].Weight * times);
			}
		}

		/// <summary>The game's own rooms.</summary>
		public static RoomLibrary Shared => shared.Value;

		/// <summary>
		/// These rooms and a design's own, given as text (<see cref="RoomPreset.TryParse"/>); this library itself when it has none.
		/// An own room takes the place of one of the same name. A text with a name and a weight but no level is an order about
		/// the room of that name: 0 keeps it out, 3 makes it three times as likely as usual.
		/// </summary>
		public RoomLibrary With(List<string> own) => own == null || own.Count == 0 ? this : new RoomLibrary(this, own);

		/// <summary>Every room, those that are kept out (weight 0) as well.</summary>
		public IReadOnlyList<RoomPreset> All => all;

		/// <summary>What was wrong with the rooms that were left out, in plain words.</summary>
		public IReadOnlyList<string> Problems => problems;

		/// <summary>The room of that name, or null.</summary>
		public RoomPreset Get(string id) => id != null && places.TryGetValue(id, out int place) ? all[place] : null;

		/// <summary>
		/// The rooms for a use in a style that can be made that way: the style's own, and those for any style too when it has
		/// few. In the library's order, always the same. Empty when there is none.
		/// </summary>
		public void For(RoomRole role, DungeonStyle style, SpaceForm form, List<RoomPreset> into)
		{
			into.Clear();
			foreach (RoomPreset room in all)
			{
				if (room.Weight > 0f && room.Suits(role) && room.Suits(form) && (style == DungeonStyle.Any || room.Suits(style)))
				{
					into.Add(room);
				}
			}
			if (style == DungeonStyle.Any || into.Count >= Enough)
			{
				return;
			}
			foreach (RoomPreset room in all)
			{
				if (room.Weight > 0f && room.Suits(role) && room.Suits(form) && room.Suits(DungeonStyle.Any) && !room.Suits(style))
				{
					into.Add(room);
				}
			}
		}
	}
}
