using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Discord;
using Discord.Net;
using FishMMO.Database.Data;

namespace FishMMO.DiscordBot.Services
{
	/// <summary>How a username resolved against a set of guild members.</summary>
	internal enum MemberMatchStatus
	{
		/// <summary>No member has the username.</summary>
		NotFound,
		/// <summary>Exactly one member has it.</summary>
		Found,
		/// <summary>More than one member has it; sending to either could hand the code to a stranger.</summary>
		Ambiguous,
	}

	/// <summary>The result of resolving a username against guild members.</summary>
	internal readonly struct MemberMatch<T> where T : class
	{
		/// <summary>No match.</summary>
		public static MemberMatch<T> NotFound => new MemberMatch<T>(MemberMatchStatus.NotFound, null);

		/// <summary>How it resolved.</summary>
		public MemberMatchStatus Status { get; }

		/// <summary>The member when <see cref="Status"/> is <see cref="MemberMatchStatus.Found"/>.</summary>
		public T? Member { get; }

		/// <summary>Creates a result.</summary>
		public MemberMatch(MemberMatchStatus status, T? member)
		{
			Status = status;
			Member = member;
		}
	}

	/// <summary>What a failed Discord call means for a delivery.</summary>
	internal enum SendFailure
	{
		/// <summary>Discord definitely refused it (4xx). Release, and count an attempt.</summary>
		Refused,
		/// <summary>Discord definitely did not deliver it, through no fault of the member (a rate limit). Release, uncounted.</summary>
		NotSent,
		/// <summary>It may have been delivered (timeout, 5xx, network). Leave it claimed.</summary>
		Ambiguous,
	}

	/// <summary>
	/// The pure rules behind <see cref="DiscordVerificationService"/>: username keys, member matching, failure
	/// classification and the message text. Free of Discord connections and the database so they can be tested.
	/// </summary>
	internal static class DiscordVerificationRules
	{
		/// <summary>Default minimum milliseconds between any two DMs.</summary>
		public const int DefaultMinDmIntervalMs = 1500;
		/// <summary>Lowest pacing allowed: zero would switch the spam guard off.</summary>
		public const int MinDmIntervalFloorMs = 250;
		/// <summary>Highest pacing allowed.</summary>
		public const int MaxDmIntervalMs = 60000;
		/// <summary>Most members one REST search returns.</summary>
		public const int SearchLimit = 25;
		/// <summary>Longest wait between listener reconnects.</summary>
		public static readonly TimeSpan MaxReconnectDelay = TimeSpan.FromSeconds(60);

		/// <summary>Recorded when the Discord user is linked to a different account.</summary>
		public const string LinkedElsewhereReason = "That Discord account is already linked to another game account.";
		/// <summary>Recorded when Discord refused the DM because the member does not accept DMs from the bot.</summary>
		public const string DmsClosedReason = "Discord refused the message: the member's DMs are closed.";
		/// <summary>Recorded when Discord definitely did not take the message, such as a rate limit.</summary>
		public const string NotSentReason = "Discord did not accept the message; it will be retried.";
		/// <summary>Recorded when the link check could not be read.</summary>
		public const string LinkCheckFailedReason = "Could not check the Discord account's link; it will be retried.";
		/// <summary>Recorded when the bot shut down between claiming and sending.</summary>
		public const string StoppedBeforeSendReason = "The bot stopped before sending; it will be retried.";

		/// <summary>Recorded while the player has not joined the Discord server.</summary>
		public static string WaitingToJoinReason(string discordUsername) =>
			$"Waiting for {discordUsername} to join the Discord server.";

		/// <summary>Recorded when a username matches more than one member.</summary>
		public static string AmbiguousMemberReason(string discordUsername) =>
			$"More than one member of the Discord server matches {discordUsername}.";

		/// <summary>Reads an integer setting, falling back to a default and clamping to a range.</summary>
		public static int ReadClamped(string? raw, int defaultValue, int min, int max)
		{
			int value = int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : defaultValue;
			return Math.Clamp(value, min, max);
		}

		/// <summary>
		/// A discriminator in its four-digit form, or null when the user has none. Discord.Net reports
		/// <c>"0000"</c> for a migrated username and the API reports <c>"0"</c>; neither is a discriminator.
		/// </summary>
		public static string? NormalizeDiscriminator(string? discriminator)
		{
			if (string.IsNullOrWhiteSpace(discriminator))
			{
				return null;
			}

			string trimmed = discriminator.Trim();
			if (trimmed.Length > 4)
			{
				return null;
			}

			bool anyNonZero = false;
			foreach (char c in trimmed)
			{
				if (c < '0' || c > '9')
				{
					return null;
				}
				anyNonZero |= c != '0';
			}

			return anyNonZero ? trimmed.PadLeft(4, '0') : null;
		}

		/// <summary>
		/// The stored-username keys a joining member could have been registered under: the bare username, and
		/// <c>username#1234</c> when the member still has a real discriminator. Lowercase.
		/// </summary>
		public static IReadOnlyList<string> UsernameKeysForMember(string? username, string? discriminator)
		{
			var keys = new List<string>(2);
			string bare = (username ?? string.Empty).Trim().ToLowerInvariant();
			if (bare.Length == 0)
			{
				return keys;
			}

			keys.Add(bare);
			string? tag = NormalizeDiscriminator(discriminator);
			if (tag != null)
			{
				keys.Add($"{bare}#{tag}");
			}
			return keys;
		}

		/// <summary>
		/// The username to record for a Discord user: <c>name#1234</c> for a real discriminator, otherwise the
		/// bare name. The database normalises and lowercases it.
		/// </summary>
		public static string StoredUsernameFor(string username, string? discriminator)
		{
			string? tag = NormalizeDiscriminator(discriminator);
			return tag != null ? $"{username}#{tag}" : username;
		}

		/// <summary>Splits a stored username into its name and its discriminator, if it has one.</summary>
		public static bool TryParseStoredUsername(string? stored, out string name, out string? discriminator)
		{
			name = string.Empty;
			discriminator = null;
			if (string.IsNullOrWhiteSpace(stored))
			{
				return false;
			}

			int hash = stored.LastIndexOf('#');
			if (hash < 0)
			{
				name = stored.Trim();
				return name.Length > 0;
			}

			name = stored.Substring(0, hash).Trim();
			string tag = stored.Substring(hash + 1);
			if (name.Length == 0 || tag.Length != 4 || !tag.All(c => c >= '0' && c <= '9'))
			{
				name = string.Empty;
				return false;
			}

			discriminator = tag;
			return true;
		}

		/// <summary>
		/// Whether a member is the one a stored username names.
		/// </summary>
		/// <remarks>
		/// A bare name matches a member's username, ignoring case, only when that member has no real
		/// discriminator: a bare name is unique only in Discord's new username system, and a legacy
		/// <c>FishFan#1234</c> is not the person who registered <c>fishfan</c>. A tagged name matches the
		/// username ignoring case AND the exact discriminator.
		/// </remarks>
		public static bool MatchesMember(string storedUsername, string? memberUsername, string? memberDiscriminator)
		{
			if (memberUsername == null || !TryParseStoredUsername(storedUsername, out string name, out string? tag))
			{
				return false;
			}

			if (!string.Equals(name, memberUsername.Trim(), StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}

			return string.Equals(tag, NormalizeDiscriminator(memberDiscriminator), StringComparison.Ordinal);
		}

		/// <summary>
		/// Resolves a stored username against members, ignoring bots and duplicate entries of one user.
		/// </summary>
		public static MemberMatch<T> FindMember<T>(
			IEnumerable<T> members,
			string storedUsername,
			Func<T, ulong> id,
			Func<T, string?> username,
			Func<T, string?> discriminator,
			Func<T, bool> isBot) where T : class
		{
			T? found = null;
			ulong foundId = 0;
			foreach (T member in members)
			{
				if (member == null || isBot(member) || !MatchesMember(storedUsername, username(member), discriminator(member)))
				{
					continue;
				}

				ulong memberId = id(member);
				if (found == null)
				{
					found = member;
					foundId = memberId;
				}
				else if (memberId != foundId)
				{
					return new MemberMatch<T>(MemberMatchStatus.Ambiguous, null);
				}
			}

			return found == null
				? MemberMatch<T>.NotFound
				: new MemberMatch<T>(MemberMatchStatus.Found, found);
		}

		/// <summary>Whether this is a delivery's first try: the only one that may search Discord's REST API.</summary>
		public static bool IsFirstTry(DiscordVerificationDelivery delivery) =>
			delivery.Attempts == 0 && delivery.LastError == null;

		/// <summary>Whether a reason differs from the one already recorded.</summary>
		public static bool ShouldRecordReason(string? lastError, string reason) =>
			!string.Equals(lastError, reason, StringComparison.Ordinal);

		/// <summary>What an HTTP status from Discord means for a message that was sent.</summary>
		public static SendFailure ClassifyHttpStatus(int httpStatus)
		{
			if (httpStatus == 429)
			{
				return SendFailure.NotSent;
			}
			if (httpStatus == 408)
			{
				return SendFailure.Ambiguous;
			}
			if (httpStatus >= 400 && httpStatus < 500)
			{
				return SendFailure.Refused;
			}
			return SendFailure.Ambiguous;
		}

		/// <summary>
		/// What a failure to send the message means. Only a Discord HTTP answer is definitive; every other
		/// failure (timeouts, including Discord.Net's rate-limit timeout, cancellation, network errors) may
		/// have happened after the message went out.
		/// </summary>
		public static SendFailure ClassifySendFailure(Exception exception) =>
			exception is HttpException http
				? ClassifyHttpStatus((int)http.HttpCode)
				: SendFailure.Ambiguous;

		/// <summary>
		/// What a failure to open the DM channel means. No message has been attempted, so nothing is ambiguous:
		/// a 4xx is a refusal, and anything else simply did not send.
		/// </summary>
		public static SendFailure ClassifyChannelOpenFailure(Exception exception) =>
			exception is HttpException http && ClassifyHttpStatus((int)http.HttpCode) == SendFailure.Refused
				? SendFailure.Refused
				: SendFailure.NotSent;

		/// <summary>The reason recorded for a refusal, naming the cause where Discord gave one.</summary>
		public static string RefusalReason(Exception exception)
		{
			if (exception is not HttpException http)
			{
				return "Discord refused the message.";
			}

			if (http.DiscordCode == DiscordErrorCode.CannotSendMessageToUser)
			{
				return DmsClosedReason;
			}

			return http.DiscordCode.HasValue
				? $"Discord refused the message (HTTP {(int)http.HttpCode}, Discord error {(int)http.DiscordCode.Value})."
				: $"Discord refused the message (HTTP {(int)http.HttpCode}).";
		}

		/// <summary>Capped exponential backoff for the listener: 1 s, 2 s, 4 s … up to a minute.</summary>
		public static TimeSpan ReconnectDelay(int consecutiveFailures)
		{
			int exponent = Math.Clamp(consecutiveFailures - 1, 0, 6);
			TimeSpan delay = TimeSpan.FromSeconds(1 << exponent);
			return delay > MaxReconnectDelay ? MaxReconnectDelay : delay;
		}

		/// <summary>
		/// The verification DM. Names no account, because the message is the code's only carrier and a
		/// forwarded screenshot should not also say whose account it opens.
		/// </summary>
		public static string BuildDmText(int code) =>
			"**FishMMO account verification**\n" +
			$"Your verification code is **{code.ToString("D6", CultureInfo.InvariantCulture)}**.\n" +
			"Enter it when the FishMMO game or Control Panel asks for your verification code. Any one of the codes we sent you verifies your account.\n" +
			"I send each account's code only once, so keep this message until your account is verified.";
	}
}
