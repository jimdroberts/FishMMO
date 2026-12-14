using System;
using System.Collections.Generic;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// The text handling of the town commands, as pure functions: names matched the way the faction commands match them,
	/// a town split from a race or a new name, and a new name checked.
	/// </summary>
	public static class SettlementCommandText
	{
		/// <summary>The word that names the settlement the caller stands in.</summary>
		public const string HereWord = "here";

		/// <summary>Shortest new name.</summary>
		public const int MinNameLength = 2;

		/// <summary>Longest new name: what a map label and a chat line can carry (the table keeps up to 128).</summary>
		public const int MaxNameLength = 40;

		/// <summary>How a typed name matched a list of names.</summary>
		public enum NameMatch
		{
			/// <summary>Nothing matched.</summary>
			None,

			/// <summary>Exactly one matched.</summary>
			Unique,

			/// <summary>Several matched at the deciding tier.</summary>
			Ambiguous,
		}

		/// <summary>The text trimmed, without surrounding double quotes, its words joined by single spaces.</summary>
		public static string Normalise(string text)
		{
			text = (text ?? string.Empty).Trim().Trim('"');
			return string.Join(" ", text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
		}

		/// <summary>
		/// Matches a typed name against <paramref name="items"/>, case-insensitively and ignoring extra spaces and quotes: an
		/// exact name first, else the start of a name, else the start of any later word of a name ("ford" for "Ash Ford").
		/// The first tier with a match decides.
		/// </summary>
		/// <param name="items">What to match against.</param>
		/// <param name="nameOf">An item's name.</param>
		/// <param name="typed">The typed text.</param>
		/// <param name="candidates">Cleared, then filled with the matches of the deciding tier.</param>
		public static NameMatch MatchName<T>(IReadOnlyList<T> items, Func<T, string> nameOf, string typed, List<T> candidates)
		{
			candidates.Clear();
			string wanted = Normalise(typed);
			if (wanted.Length == 0 || items == null)
			{
				return NameMatch.None;
			}
			for (int tier = 0; tier < 3; ++tier)
			{
				for (int i = 0; i < items.Count; ++i)
				{
					string name = Normalise(nameOf(items[i]));
					if (name.Length > 0 && Matches(name, wanted, tier) && !candidates.Contains(items[i]))
					{
						candidates.Add(items[i]);
					}
				}
				if (candidates.Count > 0)
				{
					return candidates.Count == 1 ? NameMatch.Unique : NameMatch.Ambiguous;
				}
			}
			return NameMatch.None;
		}

		private static bool Matches(string name, string wanted, int tier)
		{
			switch (tier)
			{
				case 0:
					return string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase);
				case 1:
					return name.StartsWith(wanted, StringComparison.OrdinalIgnoreCase);
				default:
					for (int space = name.IndexOf(' '); space >= 0; space = name.IndexOf(' ', space + 1))
					{
						if (name.Length - (space + 1) >= wanted.Length &&
							string.Compare(name, space + 1, wanted, 0, wanted.Length, StringComparison.OrdinalIgnoreCase) == 0)
						{
							return true;
						}
					}
					return false;
			}
		}

		/// <summary>
		/// Splits text naming two things whose names may be several words (a town and a race): at a comma if there is one;
		/// after a quoted first name; else at the one word boundary where both sides name exactly one thing. When no boundary
		/// works, the first word and the rest, so the lookup can say which is unknown.
		/// </summary>
		/// <param name="text">The text, such as <c>iron hill wood elf</c>.</param>
		/// <param name="isFirst">Whether words name exactly one of the first kind.</param>
		/// <param name="isSecond">Whether words name exactly one of the second kind.</param>
		/// <param name="first">The first name's text.</param>
		/// <param name="second">The second name's text; empty when only one word was given.</param>
		/// <returns>False when the words split more than one way.</returns>
		public static bool SplitTwoNames(string text, Func<string, bool> isFirst, Func<string, bool> isSecond, out string first, out string second)
		{
			text = (text ?? string.Empty).Trim();
			if (TrySplitMarked(text, out first, out second))
			{
				return true;
			}

			string[] words = Normalise(text).Split(' ');
			first = string.Empty;
			second = string.Empty;
			int splits = 0;
			for (int k = 1; k < words.Length; ++k)
			{
				string left = string.Join(" ", words, 0, k);
				string right = string.Join(" ", words, k, words.Length - k);
				if (isFirst(left) && isSecond(right))
				{
					if (++splits > 1)
					{
						return false;
					}
					first = left;
					second = right;
				}
			}
			if (splits == 0)
			{
				first = Normalise(OperatorCommandParsing.SplitFirstWord(text, out second));
				second = Normalise(second);
			}
			return true;
		}

		/// <summary>
		/// Splits a leading name (a town) from free text after it (a new name): at a comma, after a quoted first name, else
		/// after the LONGEST run of leading words that names exactly one thing. False when no leading words name one.
		/// </summary>
		public static bool SplitLeadingName(string text, Func<string, bool> isName, out string name, out string rest)
		{
			text = (text ?? string.Empty).Trim();
			if (TrySplitMarked(text, out name, out rest))
			{
				return name.Length > 0;
			}
			string[] words = Normalise(text).Split(' ');
			for (int k = words.Length - 1; k >= 1; --k)
			{
				string left = string.Join(" ", words, 0, k);
				if (isName(left))
				{
					name = left;
					rest = string.Join(" ", words, k, words.Length - k);
					return true;
				}
			}
			name = string.Empty;
			rest = string.Empty;
			return false;
		}

		/// <summary>A comma, or a quoted first part, marks where the first name ends.</summary>
		private static bool TrySplitMarked(string text, out string first, out string second)
		{
			int comma = text.IndexOf(',');
			if (comma >= 0)
			{
				first = Normalise(text.Substring(0, comma));
				second = Normalise(text.Substring(comma + 1));
				return true;
			}
			if (text.Length > 1 && text[0] == '"')
			{
				int close = text.IndexOf('"', 1);
				if (close > 0)
				{
					first = Normalise(text.Substring(1, close - 1));
					second = Normalise(text.Substring(close + 1));
					return true;
				}
			}
			first = string.Empty;
			second = string.Empty;
			return false;
		}

		/// <summary>Whether the text is the word for "the settlement I stand in".</summary>
		public static bool IsHere(string text)
		{
			return string.Equals(Normalise(text), HereWord, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// Checks a new settlement name: <see cref="MinNameLength"/> to <see cref="MaxNameLength"/> characters of letters,
		/// spaces, apostrophes and hyphens, starting with a letter; its words' first letters capitalised.
		/// </summary>
		/// <param name="text">The typed name.</param>
		/// <param name="name">The cleaned name when valid.</param>
		/// <param name="error">Why it is refused, when it is.</param>
		public static bool TryCleanNewName(string text, out string name, out string error)
		{
			name = Normalise(text);
			error = null;
			if (name.Length < MinNameLength || name.Length > MaxNameLength)
			{
				error = $"A settlement's name is {MinNameLength} to {MaxNameLength} characters.";
				return false;
			}
			if (!char.IsLetter(name[0]))
			{
				error = "A settlement's name starts with a letter.";
				return false;
			}
			char[] chars = name.ToCharArray();
			bool wordStart = true;
			for (int i = 0; i < chars.Length; ++i)
			{
				char c = chars[i];
				if (!(char.IsLetter(c) || c == ' ' || c == '\'' || c == '-'))
				{
					error = "A settlement's name holds only letters, spaces, apostrophes and hyphens.";
					return false;
				}
				if (char.IsLetter(c) && wordStart)
				{
					chars[i] = char.ToUpperInvariant(c);
				}
				wordStart = c == ' ';
			}
			name = new string(chars);
			return true;
		}
	}
}
