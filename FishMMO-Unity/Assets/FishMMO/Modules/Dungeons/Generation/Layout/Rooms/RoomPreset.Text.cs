using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FishMMO.Shared.Dungeons
{
	// Reading a room from text, and writing it down again.
	public sealed partial class RoomPreset
	{
		/// <summary>The largest a room can be drawn, stretching included.</summary>
		public const int MostCells = 16, MostLevels = 6;

		private const string Characters = " .:123~><^vneswo/\\xDE!_#";
		private const string SideLetters = "nesw";
		private static readonly string[] Words = { "room", "role", "style", "form", "weight", "about", "level", "stretch", "pier", "low", "land", "mark" };
		private static readonly char[] Blanks = { ' ' };

		/// <summary>The maps, lowest level first, each row as long as the room is wide, the northmost row first.</summary>
		private string[][] maps;
		private readonly List<PierLine> piers = new List<PierLine>();
		private readonly List<LowLine> lows = new List<LowLine>();
		private readonly List<LandLine> lands = new List<LandLine>();
		private readonly List<MarkLine> marks = new List<MarkLine>();
		/// <summary>Empty columns and rows of the text that were taken off, so what is said about a cell names the place it has in the text.</summary>
		private int cutColumns, cutRows;

		/// <summary>A place as the text gives it; the level is -1 when it names none.</summary>
		private struct Spot
		{
			public int Column, Row, Level;
		}

		private struct PierLine
		{
			public Spot At;
			public bool Low;
		}

		private struct LowLine
		{
			public Spot At;
			public int Side;
		}

		private struct LandLine
		{
			public string Piece;
			public Spot At;
			public int Side;
			public float Scale;
		}

		private struct MarkLine
		{
			public RoomMarkKind Kind;
			public Spot At;
		}

		/// <summary>Reads one room. When it is refused, <paramref name="why"/> says so in a plain sentence.</summary>
		public static bool TryParse(string text, out RoomPreset preset, out string why)
		{
			var room = new RoomPreset();
			why = room.Read(text ?? "") ?? room.CheckAll();
			if (why != null)
			{
				why = $"{room.Id ?? "A room"}: {why}";
				preset = null;
				return false;
			}
			preset = room;
			return true;
		}

		/// <summary>Reads every room of a text, one after another; those that are refused are left out and say why in <paramref name="problems"/>.</summary>
		public static List<RoomPreset> ParseAll(string text, List<string> problems)
		{
			var rooms = new List<RoomPreset>();
			foreach (string one in Split(text))
			{
				if (TryParse(one, out RoomPreset room, out string why))
				{
					rooms.Add(room);
				}
				else
				{
					problems?.Add(why);
				}
			}
			return rooms;
		}

		/// <summary>The rooms of a text, each from its <c>room</c> line to the next.</summary>
		internal static List<string> Split(string text)
		{
			var rooms = new List<string>();
			if (string.IsNullOrEmpty(text))
			{
				return rooms;
			}
			int from = 0;
			for (int at = 0; at < text.Length;)
			{
				if (at > from && Begins(text, at, "room"))
				{
					Add(text.Substring(from, at - from));
					from = at;
				}
				int end = text.IndexOf('\n', at);
				at = end < 0 ? text.Length : end + 1;
			}
			Add(text.Substring(from));
			return rooms;

			void Add(string room)
			{
				if (!string.IsNullOrWhiteSpace(room))
				{
					rooms.Add(room);
				}
			}
		}

		/// <summary>Whether a text only says something about a room by its name: it draws no level.</summary>
		internal static bool IsOrder(string text)
		{
			for (int at = 0; at < text.Length;)
			{
				if (Begins(text, at, "level"))
				{
					return false;
				}
				int end = text.IndexOf('\n', at);
				at = end < 0 ? text.Length : end + 1;
			}
			return true;
		}

		/// <summary>Reads a name and a weight.</summary>
		internal static bool TryParseOrder(string text, out string id, out float times, out string why)
		{
			id = null;
			times = -1f;
			why = null;
			foreach (string line in Lines(text))
			{
				string word = WordOf(line, out string rest);
				if (word == "room")
				{
					id = rest;
				}
				else if (word == "weight" && !Number(rest, out times))
				{
					why = $"{id ?? "A room"}: a weight is a number from 0 to 100, not \"{rest}\".";
					return false;
				}
			}
			if (string.IsNullOrEmpty(id))
			{
				why = "A room without a name: its text begins with \"room\" and the name.";
			}
			else if (times < 0f)
			{
				why = $"{id}: no level is drawn, and no weight is given for the room of that name.";
			}
			return why == null;
		}

		private static bool Number(string text, out float value) =>
			float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= 0f && value <= 100f;

		private static bool Begins(string text, int at, string word) =>
			string.CompareOrdinal(text, at, word, 0, word.Length) == 0 && (at + word.Length == text.Length || text[at + word.Length] <= ' ');

		private static string[] Lines(string text) => text.Replace("\r", "").Split('\n');

		/// <summary>The word a line that is no map's begins with, or null; the rest of it trimmed.</summary>
		private static string WordOf(string line, out string rest)
		{
			foreach (string word in Words)
			{
				if (Begins(line, 0, word))
				{
					rest = line.Substring(word.Length).Trim();
					return word;
				}
			}
			rest = line;
			return null;
		}

		/// <summary>Takes the text apart; what is wrong with it, or null.</summary>
		private string Read(string text)
		{
			var levels = new List<List<string>>();
			List<string> drawing = null;
			foreach (string line in Lines(text))
			{
				string word = WordOf(line, out string rest);
				if (word == null)
				{
					if (drawing != null)
					{
						drawing.Add(line);
					}
					else if (!string.IsNullOrWhiteSpace(line))
					{
						return $"the line \"{line.Trim()}\" belongs to nothing: a map comes after a line \"level\" with its number.";
					}
					continue;
				}
				drawing = null;
				string why = word == "level" ? ReadLevel(rest, levels, out drawing) : ReadLine(word, rest);
				if (why != null)
				{
					return why;
				}
			}
			if (string.IsNullOrEmpty(Id))
			{
				return "it has no name: the text begins with \"room\" and the name.";
			}
			if (roles.Count == 0)
			{
				roles.Add(RoomRole.Normal);
			}
			if (styles.Count == 0)
			{
				styles.Add(DungeonStyle.Any);
			}
			if (forms.Count == 0)
			{
				forms.Add(SpaceForm.Built);
			}
			return Frame(levels);
		}

		private string ReadLevel(string rest, List<List<string>> levels, out List<string> drawing)
		{
			drawing = null;
			string[] parts = rest.Split(Blanks, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 0 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int level) || level >= MostLevels || parts.Length > 1 && parts[1] != "air" || parts.Length > 2)
			{
				return $"\"level {rest}\" is no level: they are numbered from 0, the lowest, to {MostLevels - 1}.";
			}
			while (levels.Count <= level)
			{
				levels.Add(null);
			}
			if (levels[level] != null)
			{
				return $"level {level} is drawn twice.";
			}
			levels[level] = new List<string>();
			if (parts.Length > 1)
			{
				if (level == 0)
				{
					return "level 0 cannot be all air: there is nothing under it.";
				}
				// Filled in from the level below once that is known.
				levels[level].Add("air");
			}
			else
			{
				drawing = levels[level];
			}
			return null;
		}

		private string ReadLine(string word, string rest)
		{
			string[] parts = rest.Split(Blanks, StringSplitOptions.RemoveEmptyEntries);
			switch (word)
			{
				case "room":
					Id = rest;
					return null;
				case "about":
					About = About.Length > 0 ? About + " " + rest : rest;
					return null;
				case "weight":
					if (!Number(rest, out float weight))
					{
						return $"a weight is a number from 0 to 100, not \"{rest}\".";
					}
					Weight = weight;
					return null;
				case "role": return ReadNames(parts, roles, "role");
				case "style": return ReadNames(parts, styles, "style");
				case "form": return ReadNames(parts, forms, "form");
				case "stretch": return ReadStretch(parts, rest);
				case "pier":
				{
					int count = parts.Length;
					bool low = count > 0 && parts[count - 1] == "low";
					count -= low ? 1 : 0;
					if (count == 0)
					{
						return "\"pier\" names no place.";
					}
					for (int i = 0; i < count; i++)
					{
						if (!ReadSpot(parts[i], out Spot at))
						{
							return $"\"{parts[i]}\" is no place for a pier: it is a column and a row, as 3,2, and the level where it matters, as 3,2,1.";
						}
						piers.Add(new PierLine { At = at, Low = low });
					}
					return null;
				}
				case "low":
					if (parts.Length == 0)
					{
						return "\"low\" names no place.";
					}
					foreach (string part in parts)
					{
						if (!ReadLow(part, out LowLine low))
						{
							return $"\"{part}\" is no place for a low wall: it is a column, a row and a side, as 3,2,n.";
						}
						lows.Add(low);
					}
					return null;
				case "land":
				{
					var land = new LandLine { Side = 2, Scale = 1f };
					if (parts.Length < 2 || parts.Length > 4 || !ReadSpot(parts[1], out land.At) || parts.Length > 2 && !ReadSide(parts[2], out land.Side)
						|| parts.Length > 3 && (!Number(parts[3], out land.Scale) || land.Scale < 0.25f || land.Scale > 4f))
					{
						return $"\"land {rest}\" cannot be read: it is a piece's name, its place, the side it looks to and its size, as Altar 4,1 s 1.6.";
					}
					land.Piece = parts[0];
					lands.Add(land);
					return null;
				}
				default:
				{
					if (parts.Length < 2 || !Name(parts[0], out RoomMarkKind kind))
					{
						return $"\"mark {rest}\" cannot be read: it is one of {Names<RoomMarkKind>()} and a place, as boss 4,4.";
					}
					for (int i = 1; i < parts.Length; i++)
					{
						if (!ReadSpot(parts[i], out Spot at))
						{
							return $"\"{parts[i]}\" is no place for a mark: it is a column and a row, as 3,2, and the level where it matters, as 3,2,1.";
						}
						marks.Add(new MarkLine { Kind = kind, At = at });
					}
					return null;
				}
			}
		}

		private static string ReadNames<T>(string[] parts, List<T> into, string what) where T : struct, Enum
		{
			if (parts.Length == 0)
			{
				return $"\"{what}\" names none; there are {Names<T>()}.";
			}
			foreach (string part in parts)
			{
				if (!Name(part, out T value))
				{
					return $"there is no {what} \"{part}\"; there are {Names<T>()}.";
				}
				if (!into.Contains(value))
				{
					into.Add(value);
				}
			}
			return null;
		}

		/// <summary>A value by its name, and never by its number.</summary>
		private static bool Name<T>(string text, out T value) where T : struct, Enum
		{
			value = default;
			return text.Length > 0 && char.IsLetter(text[0]) && Enum.TryParse(text, true, out value) && Enum.IsDefined(typeof(T), value);
		}

		private static string Names<T>() => string.Join(", ", Enum.GetNames(typeof(T)));

		private string ReadStretch(string[] parts, string rest)
		{
			var stretch = new RoomStretch();
			bool along = parts.Length == 3 && parts[0] == "x";
			string[] range = parts.Length == 3 ? parts[2].Split('-') : parts;
			if (parts.Length != 3 || !along && parts[0] != "z" || !Whole(parts[1], out stretch.Line) || range.Length > 2 || !Whole(range[0], out stretch.Least)
				|| !Whole(range[range.Length - 1], out stretch.Most) || stretch.Most < stretch.Least)
			{
				return $"\"stretch {rest}\" cannot be read: it is x and a column or z and a row, and how many more there may be, as x 4 0-2.";
			}
			List<RoomStretch> into = along ? stretchX : stretchZ;
			foreach (RoomStretch other in into)
			{
				if (other.Line == stretch.Line)
				{
					return $"{(along ? "column" : "row")} {stretch.Line} is stretched twice.";
				}
			}
			into.Add(stretch);
			return null;
		}

		private static bool Whole(string text, out int value) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value < 100;

		private static bool ReadSide(string text, out int side)
		{
			side = text.Length == 1 ? SideLetters.IndexOf(text[0]) : -1;
			return side >= 0;
		}

		private static bool ReadSpot(string text, out Spot spot)
		{
			string[] parts = text.Split(',');
			spot = new Spot { Level = -1 };
			return (parts.Length == 2 || parts.Length == 3) && Whole(parts[0], out spot.Column) && Whole(parts[1], out spot.Row) && (parts.Length == 2 || Whole(parts[2], out spot.Level));
		}

		private static bool ReadLow(string text, out LowLine low)
		{
			string[] parts = text.Split(',');
			low = new LowLine { At = new Spot { Level = -1 } };
			return (parts.Length == 3 || parts.Length == 4) && Whole(parts[0], out low.At.Column) && Whole(parts[1], out low.At.Row) && ReadSide(parts[2], out low.Side)
				&& (parts.Length == 3 || Whole(parts[3], out low.At.Level));
		}

		/// <summary>Brings the maps to one size and takes off what is empty round them.</summary>
		private string Frame(List<List<string>> levels)
		{
			if (levels.Count == 0)
			{
				return "no level is drawn.";
			}
			int columns = 0, rows = 0;
			for (int y = 0; y < levels.Count; y++)
			{
				List<string> map = levels[y];
				if (map == null)
				{
					return $"level {y} is missing.";
				}
				while (map.Count > 0 && map[map.Count - 1].Trim().Length == 0)
				{
					map.RemoveAt(map.Count - 1);
				}
				if (map.Count == 0)
				{
					return $"level {y} has no map.";
				}
				if (map[0] == "air")
				{
					continue;
				}
				rows = Math.Max(rows, map.Count);
				for (int r = 0; r < map.Count; r++)
				{
					string row = map[r] = map[r].TrimEnd(' ');
					for (int c = 0; c < row.Length; c++)
					{
						if (Characters.IndexOf(row[c]) < 0)
						{
							return row[c] == '\t' ? $"{Place(c, r, y)}: a tab; draw with spaces." : $"{Place(c, r, y)}: \"{row[c]}\" means nothing on a map.";
						}
					}
					columns = Math.Max(columns, row.Length);
				}
			}
			var full = new string[levels.Count][];
			int left = columns, right = -1, top = rows, bottom = -1;
			for (int y = 0; y < full.Length; y++)
			{
				full[y] = new string[rows];
				for (int r = 0; r < rows; r++)
				{
					string row = levels[y][0] == "air" ? AirOver(full[y - 1][r]) : r < levels[y].Count ? levels[y][r].PadRight(columns) : new string(' ', columns);
					full[y][r] = row;
					for (int c = 0; c < columns; c++)
					{
						if (row[c] != ' ')
						{
							left = Math.Min(left, c);
							right = Math.Max(right, c);
							top = Math.Min(top, r);
							bottom = Math.Max(bottom, r);
						}
					}
				}
			}
			for (int y = 0; y < full.Length; y++)
			{
				var kept = new string[bottom - top + 1];
				for (int r = 0; r < kept.Length; r++)
				{
					kept[r] = full[y][top + r].Substring(left, right - left + 1);
				}
				full[y] = kept;
			}
			maps = full;
			cutColumns = left;
			cutRows = top;
			Levels = full.Length;
			return Fit(right - left + 1, bottom - top + 1);
		}

		/// <summary>Moves what the other lines name to the maps as they are now, and checks that it is on them.</summary>
		private string Fit(int columns, int rows)
		{
			for (int i = 0; i < piers.Count; i++)
			{
				PierLine pier = piers[i];
				if (!Move(ref pier.At))
				{
					return $"the pier at {Name(piers[i].At)} is not on the map.";
				}
				piers[i] = pier;
			}
			for (int i = 0; i < lows.Count; i++)
			{
				LowLine low = lows[i];
				if (!Move(ref low.At))
				{
					return $"the low wall at {Name(lows[i].At)} is not on the map.";
				}
				lows[i] = low;
			}
			for (int i = 0; i < lands.Count; i++)
			{
				LandLine land = lands[i];
				if (!Move(ref land.At))
				{
					return $"the {land.Piece} at {Name(lands[i].At)} is not on the map.";
				}
				lands[i] = land;
			}
			for (int i = 0; i < marks.Count; i++)
			{
				MarkLine mark = marks[i];
				if (!Move(ref mark.At))
				{
					return $"the mark at {Name(marks[i].At)} is not on the map.";
				}
				marks[i] = mark;
			}
			string why = Stretch(stretchX, cutColumns, columns, true, out int leastX, out int mostX) ?? Stretch(stretchZ, cutRows, rows, false, out _, out _);
			if (why != null)
			{
				return why;
			}
			Stretch(stretchZ, 0, rows, false, out int leastZ, out int mostZ);
			SizeX = columns + leastX;
			SizeZ = rows + leastZ;
			MostX = mostX - leastX;
			MostZ = mostZ - leastZ;
			return SizeX + MostX > MostCells || SizeZ + MostZ > MostCells ? $"it is {SizeX + MostX} by {SizeZ + MostZ} cells at its largest; {MostCells} by {MostCells} is the most there is." : null;

			bool Move(ref Spot at)
			{
				at.Column -= cutColumns;
				at.Row -= cutRows;
				return at.Column >= 0 && at.Row >= 0 && at.Column < columns && at.Row < rows && at.Level < Levels;
			}
		}

		/// <summary>Moves the stretched lines by so many, checks that each can be laid more than once, and adds up what they give.</summary>
		private string Stretch(List<RoomStretch> lines, int off, int count, bool columns, out int least, out int most)
		{
			least = most = 0;
			for (int i = 0; i < lines.Count; i++)
			{
				RoomStretch line = lines[i];
				string what = columns ? $"column {line.Line}" : $"row {line.Line}";
				line.Line -= off;
				if (line.Line < 0 || line.Line >= count)
				{
					return $"{what} is to be stretched and is not on the map.";
				}
				lines[i] = line;
				least += line.Least;
				most += line.Most;
				string never = columns ? "><ew/\\ox" : "^vns/\\ox";
				for (int y = 0; y < maps.Length; y++)
				{
					for (int other = 0; other < (columns ? maps[y].Length : maps[y][0].Length); other++)
					{
						char c = columns ? maps[y][other][line.Line] : maps[y][line.Line][other];
						if (never.IndexOf(c) >= 0)
						{
							return $"{what} cannot be stretched: on level {y} it goes through {(c == '/' || c == '\\' ? "a cut corner" : c == 'o' || c == 'x' ? "a round corner" : "a flight along its length")}.";
						}
					}
				}
			}
			return null;
		}

		private static string AirOver(string row)
		{
			var air = new char[row.Length];
			for (int i = 0; i < air.Length; i++)
			{
				air[i] = row[i] == ' ' ? ' ' : ':';
			}
			return new string(air);
		}

		private static string Place(int column, int row, int level) => $"level {level}, column {column}, row {row}";
		private static string Name(Spot at) => at.Level < 0 ? $"column {at.Column}, row {at.Row}" : Place(at.Column, at.Row, at.Level);

		/// <summary>The rows of one level as they are drawn, the northmost first, all as long as the room is wide.</summary>
		public IReadOnlyList<string> Rows(int level) => maps[level];

		/// <summary>The room as text again: reading it gives the same room.</summary>
		public string Write()
		{
			var text = new StringBuilder();
			text.Append("room ").Append(Id).Append('\n');
			text.Append("role ").Append(string.Join(" ", roles)).Append('\n');
			text.Append("style ").Append(string.Join(" ", styles)).Append('\n');
			text.Append("form ").Append(string.Join(" ", forms)).Append('\n');
			if (Weight != 1f)
			{
				text.Append("weight ").Append(Weight.ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
			}
			if (About.Length > 0)
			{
				text.Append("about ").Append(About).Append('\n');
			}
			for (int y = Levels - 1; y >= 0; y--)
			{
				bool air = y > 0;
				for (int r = 0; r < maps[y].Length && air; r++)
				{
					air = maps[y][r] == AirOver(maps[y - 1][r]);
				}
				text.Append("level ").Append(y).Append(air ? " air\n" : "\n");
				for (int r = 0; r < maps[y].Length && !air; r++)
				{
					text.Append(maps[y][r].TrimEnd(' ')).Append('\n');
				}
			}
			foreach (RoomStretch line in stretchX)
			{
				text.Append($"stretch x {line.Line} {line.Least}-{line.Most}\n");
			}
			foreach (RoomStretch line in stretchZ)
			{
				text.Append($"stretch z {line.Line} {line.Least}-{line.Most}\n");
			}
			foreach (PierLine pier in piers)
			{
				text.Append($"pier {Short(pier.At)}{(pier.Low ? " low" : "")}\n");
			}
			foreach (LowLine low in lows)
			{
				text.Append($"low {low.At.Column},{low.At.Row},{SideLetters[low.Side]}{(low.At.Level < 0 ? "" : "," + low.At.Level)}\n");
			}
			foreach (LandLine land in lands)
			{
				text.Append($"land {land.Piece} {Short(land.At)} {SideLetters[land.Side]} {land.Scale.ToString("0.###", CultureInfo.InvariantCulture)}\n");
			}
			foreach (MarkLine mark in marks)
			{
				text.Append($"mark {mark.Kind.ToString().ToLowerInvariant()} {Short(mark.At)}\n");
			}
			return text.ToString();

			static string Short(Spot at) => at.Level < 0 ? $"{at.Column},{at.Row}" : $"{at.Column},{at.Row},{at.Level}";
		}
	}
}
