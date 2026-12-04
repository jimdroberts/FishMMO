using System;
using System.Globalization;

namespace FishMMO.Shared
{
	/// <summary>
	/// The load-test bot accounts: their reserved name prefix, the names the seeding tool gives them, and the rule that
	/// keeps them out of a login server that has not been told to admit them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A bot account is any account whose name starts with <see cref="AccountPrefix"/>. Players cannot register such a
	/// name (account creation refuses it), so the only way one exists is the dev-only seeding tool. Sign-in by one is
	/// refused unless the login server's <c>AllowBotAccounts</c> switch is on, which no shipped configuration sets, so
	/// bot rows that reach a production database by accident can never be signed in to.
	/// </para>
	/// <para>
	/// Depends on nothing but the base library: the seeding tool (a plain .NET console outside Unity) compiles this
	/// same file, so the tool and the servers can never disagree about which names are bots.
	/// </para>
	/// </remarks>
	public static class BotAccounts
	{
		/// <summary>The reserved account name prefix. Lowercase: account names are stored lowercased.</summary>
		public const string AccountPrefix = "loadbot_";

		/// <summary>The first word of every bot character's name.</summary>
		public const string CharacterPrefix = "Loadbot";

		/// <summary>The highest bot index the name formats can carry.</summary>
		public const int MaxIndex = 99999;

		/// <summary>
		/// Letters a bot character's suffix is spelled with. Consonants only, so no suffix reads as a word; character
		/// names allow letters and single spaces, never digits.
		/// </summary>
		private const string SuffixLetters = "bcdfghjklmnpqrstvwxz";

		/// <summary>Letters in a character suffix: 20^4 = 160,000 names, more than <see cref="MaxIndex"/>.</summary>
		private const int SuffixLength = 4;

		/// <summary>True when <paramref name="accountName"/> is a bot account (any case, surrounding space ignored).</summary>
		/// <param name="accountName">An account name; null or empty is not a bot.</param>
		public static bool IsBotAccountName(string accountName)
		{
			if (string.IsNullOrEmpty(accountName))
			{
				return false;
			}
			return accountName.Trim().StartsWith(AccountPrefix, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// The sign-in rule: a player account always may; a bot account only when the login server's switch admits bots.
		/// </summary>
		/// <param name="accountName">The account's stored name.</param>
		/// <param name="botAccountsAllowed">The login server's <c>AllowBotAccounts</c> switch.</param>
		public static bool MaySignIn(string accountName, bool botAccountsAllowed)
		{
			return botAccountsAllowed || !IsBotAccountName(accountName);
		}

		/// <summary>
		/// True when the switch, not a beta code, is what admits this account: a bot account on a login server that
		/// allows bots. Such an account skips the closed-test gate, which a seeded bot holds no code for.
		/// </summary>
		/// <param name="accountName">The account's stored name.</param>
		/// <param name="botAccountsAllowed">The login server's <c>AllowBotAccounts</c> switch.</param>
		public static bool AdmittedBySwitch(string accountName, bool botAccountsAllowed)
		{
			return botAccountsAllowed && IsBotAccountName(accountName);
		}

		/// <summary>The account name of bot <paramref name="index"/>: the prefix and five digits (loadbot_00042).</summary>
		/// <param name="index">1 to <see cref="MaxIndex"/>.</param>
		/// <exception cref="ArgumentOutOfRangeException">The index is outside 1 to <see cref="MaxIndex"/>.</exception>
		public static string AccountName(int index)
		{
			CheckIndex(index);
			return AccountPrefix + index.ToString("D5", CultureInfo.InvariantCulture);
		}

		/// <summary>
		/// The character name of bot <paramref name="index"/>: "Loadbot" and four consonants spelling the index
		/// ("Loadbot Bbbc" is bot 1). Unique per index and a valid character name (letters, one space, 12 long).
		/// </summary>
		/// <param name="index">1 to <see cref="MaxIndex"/>.</param>
		/// <exception cref="ArgumentOutOfRangeException">The index is outside 1 to <see cref="MaxIndex"/>.</exception>
		public static string CharacterName(int index)
		{
			CheckIndex(index);
			char[] suffix = new char[SuffixLength];
			int value = index;
			for (int i = SuffixLength - 1; i >= 0; --i)
			{
				suffix[i] = SuffixLetters[value % SuffixLetters.Length];
				value /= SuffixLetters.Length;
			}
			suffix[0] = char.ToUpperInvariant(suffix[0]);
			return CharacterPrefix + " " + new string(suffix);
		}

		/// <summary>Reads the index back out of a bot account name. False for anything that is not one.</summary>
		/// <param name="accountName">An account name.</param>
		/// <param name="index">The bot's index when true.</param>
		public static bool TryParseIndex(string accountName, out int index)
		{
			index = 0;
			if (!IsBotAccountName(accountName))
			{
				return false;
			}
			string digits = accountName.Trim().Substring(AccountPrefix.Length);
			return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out index) && index >= 1 && index <= MaxIndex;
		}

		private static void CheckIndex(int index)
		{
			if (index < 1 || index > MaxIndex)
			{
				throw new ArgumentOutOfRangeException(nameof(index), index, $"A bot index is 1 to {MaxIndex}.");
			}
		}
	}
}
