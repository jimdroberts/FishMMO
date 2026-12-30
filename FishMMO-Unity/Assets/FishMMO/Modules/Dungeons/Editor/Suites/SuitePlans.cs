#if UNITY_EDITOR
using System;
using System.Globalization;

namespace FishMMO.Shared.Dungeons
{
	/// <summary>
	/// The short way the suites write a layout: the kind of place, its rooms on the way, its rooms off the way and its floors,
	/// then how its rooms are laid out and whatever else is this one's own, as in <c>"rift 13 2 9, shaft, up, holes 6"</c>.
	/// </summary>
	public static class SuitePlans
	{
		public static DungeonSettings Read(string text)
		{
			string[] parts = text.Split(',');
			string[] head = Words(parts[0]);
			if (head.Length != 4)
			{
				throw new FormatException($"'{text}' starts with a kind, its main rooms, its side rooms and its floors.");
			}
			DungeonSettings s = Kind(head[0]);
			s.MainRooms = Whole(head[1]);
			s.SideRooms = Whole(head[2]);
			s.Floors = Whole(head[3]);
			for (int i = 1; i < parts.Length; i++)
			{
				string[] words = Words(parts[i]);
				string value = words.Length > 1 ? words[1] : null;
				switch (words[0])
				{
					case "down": s.Direction = DungeonDirection.Down; break;
					case "up": s.Direction = DungeonDirection.Up; break;
					case "wander": s.Direction = DungeonDirection.Wander; break;
					case "locks": s.LockedDoors = Whole(value); break;
					case "secrets": s.SecretRooms = Whole(value); break;
					case "loops": s.Loops = Whole(value); break;
					case "shortcuts": s.Shortcuts = Whole(value); break;
					case "holes": s.Holes = Whole(value); break;
					case "champions": s.MiniBosses = Whole(value); break;
					case "vistas": s.Vistas = Whole(value); break;
					case "traps": s.Traps = Part(value); break;
					case "scale": s.RoomScale = Part(value); break;
					case "ruin": s.Ruin = Part(value); break;
					case "close": s.ShortWays = Part(value); break;
					// For large inhabitants: how tall, and how wide where that is what counts; and a boss that keeps to its room.
					case "fits": s.Fits = Part(value); break;
					case "wide": s.FitsWide = Part(value); break;
					case "boss": s.BossFits = Part(value); break;
					// Rooms from the presets, and halls between them: only said where the usual share does not suit.
					case "rooms": s.Presets = Part(value); break;
					case "passages": s.Passages = Part(value); break;
					// How many of those halls are chambers laid for the dungeon alone.
					case "links": s.Links = Part(value); break;
					// Laid round great areas: how many of them.
					case "areas": s.Areas = Whole(value); break;
					// One cavern in their place, so many metres across.
					case "across": s.Cavern = Whole(value); s.Areas = Math.Max(1, s.Areas); break;
					// What moves by itself in them: how much of it.
					case "moving": s.Moving = Part(value); break;
					case "lifts": s.Lifts = Whole(value); break;
					// Under water: how much of it, and whether one has to come up for air there.
					case "flood": s.Flood = Part(value); break;
					case "breathless": s.FloodBreathable = false; break;
					case "undercroft": s.Style = DungeonStyle.Undercroft; break;
					case "monument": s.Style = DungeonStyle.Monument; break;
					case "shaft": s.Style = DungeonStyle.Shaft; break;
					case "cavern": s.Style = DungeonStyle.Cavern; break;
					case "rift": s.Style = DungeonStyle.Rift; break;
					case "drowned": s.Style = DungeonStyle.Drowned; break;
					case "fortress": s.Style = DungeonStyle.Fortress; break;
					case "court": s.Style = DungeonStyle.Court; break;
					case "works": s.Style = DungeonStyle.Works; break;
					case "vault": s.Style = DungeonStyle.Vault; break;
					default: throw new FormatException($"'{words[0]}' in '{text}' is nothing a layout has.");
				}
			}
			// A room to each side of a lock at least, so a short dungeon has fewer than its kind usually has.
			s.LockedDoors = Math.Min(s.LockedDoors, Math.Max(0, (s.MainRooms - 2) / 2));
			return s;
		}

		/// <summary>How long it takes, by its rooms.</summary>
		public static DungeonSize SizeOf(DungeonSettings s)
		{
			int rooms = s.MainRooms + s.SideRooms;
			return rooms <= 11 ? DungeonSize.Small : rooms <= 21 ? DungeonSize.Normal : DungeonSize.Large;
		}

		private static DungeonSettings Kind(string kind)
		{
			switch (kind)
			{
				// Wide, orderly, lived in once.
				case "halls": return Make(DungeonDirection.Down, 2, 2, 2, 2, 1, 1, 3, 0.25f, 1.1f, 0.3f);
				// Close, short of light, with hidden graves.
				case "crypt": return Make(DungeonDirection.Down, 1, 3, 0, 1, 1, 0, 0, 0.4f, 0.85f, 0.45f);
				// Burrows: everything leads to everything.
				case "warren": return Make(DungeonDirection.Wander, 0, 3, 7, 1, 3, 1, 0, 0.1f, 0.75f, 0.5f);
				// Floor under floor, the quick way being to fall.
				case "descent": return Make(DungeonDirection.Down, 3, 2, 1, 3, 6, 2, 1, 0.3f, 0.95f, 0.5f, 3);
				// A tower or a mountain: the land opens as one climbs.
				case "climb": return Make(DungeonDirection.Up, 2, 1, 1, 3, 2, 2, 9, 0.2f, 0.95f, 0.4f, 4);
				// Hardly any roof, hardly any stairs.
				case "grounds": return Make(DungeonDirection.Wander, 1, 1, 4, 1, 0, 2, 4, 0.1f, 1.35f, 0.6f);
				// One way through and everything on it means harm.
				case "gauntlet": return Make(DungeonDirection.Wander, 4, 1, 0, 2, 2, 3, 1, 0.75f, 0.95f, 0.35f);
				// Locks and false walls round something kept.
				case "vault": return Make(DungeonDirection.Down, 4, 5, 1, 2, 0, 1, 0, 0.6f, 0.9f, 0.15f, 1);
				// Great hollows nobody made.
				case "cavern": return Make(DungeonDirection.Down, 0, 1, 5, 1, 5, 1, 2, 0.05f, 1.4f, 0.7f);
				// A crack in the ground: narrow, deep, open on one side.
				case "rift": return Make(DungeonDirection.Down, 1, 0, 1, 2, 8, 1, 6, 0.1f, 1.1f, 0.75f);
				// More gaps than walls.
				case "ruin": return Make(DungeonDirection.Wander, 1, 2, 5, 1, 5, 1, 10, 0.15f, 1.15f, 0.9f, 1);
				// Built to be lost in.
				case "maze": return Make(DungeonDirection.Wander, 2, 6, 8, 0, 1, 1, 0, 0.5f, 0.8f, 0.3f);
				// A town's worth of rooms and as many ways back.
				case "sprawl": return Make(DungeonDirection.Wander, 3, 4, 5, 4, 3, 3, 5, 0.25f, 1.05f, 0.45f, 3);
				// Few rooms, each of them grand.
				case "sanctum": return Make(DungeonDirection.Up, 2, 4, 0, 1, 0, 2, 2, 0.35f, 1.45f, 0.1f, 2);
				default: throw new FormatException($"There is no kind of place called '{kind}'.");
			}
		}

		private static DungeonSettings Make(DungeonDirection direction, int locks, int secrets, int loops, int shortcuts, int holes, int champions, int vistas,
			float traps, float scale, float ruin, int lifts = 0)
		{
			return new DungeonSettings
			{
				Direction = direction, LockedDoors = locks, SecretRooms = secrets, Loops = loops, Shortcuts = shortcuts, Holes = holes, MiniBosses = champions,
				Vistas = vistas, Traps = traps, RoomScale = scale, Ruin = ruin, Lifts = lifts,
			};
		}

		internal static string[] Words(string text) => text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

		internal static int Whole(string text) => int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);

		private static float Part(string text) => float.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
	}
}
#endif
