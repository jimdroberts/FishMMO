using System;
using System.Collections.Generic;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
	/// <summary>
	/// The Social module's side of a character's guild: changing the membership and standing, the roster and
	/// guild-panel events, and the guild triggers. The core reads the membership through <see cref="IGuildController"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The controller's copy of the character's standing (<see cref="RankOrder"/>,
	/// <see cref="Permissions"/>) is a CACHE, on both sides of the wire. On the client it drives
	/// what the panel offers; on the server it is a cheap pre-filter that keeps obviously-illegal
	/// requests from reaching the database. Neither is the authority — every guild operation
	/// re-reads the guild's rank rows inside its async path and decides there. See
	/// <c>GuildSystem.ResolveGuildAuthorityAsync</c>.
	/// </para>
	/// <para>
	/// The membership, the standing and the guild state the owner's panel shows reach the client as state
	/// (<see cref="GuildControllerComponent"/>): the server sets <see cref="ID"/> and the standing, and writes the rest
	/// through the Write methods, each only while the character is started on the server.
	/// </para>
	/// </remarks>
	public interface IGuildMembership : IGuildController
	{
		/// <summary>
		/// Event triggered when a guild invite is received.
		/// </summary>
		event Action<long> OnReceiveGuildInvite;
		/// <summary>
		/// Event triggered when a guild member is added or their roster row changes.
		/// Parameters: the guild ID, and the member's roster row.
		/// </summary>
		/// <remarks>
		/// Carries the whole row rather than an argument per column. The roster row grew a
		/// level, two notes and a last-seen stamp during E3/E6, and an <c>Action</c> of eight
		/// positional arguments is a signature nobody can call correctly twice — the third
		/// <c>long</c> and the fourth are one transposition away from a silent bug.
		/// </remarks>
		event Action<long, GuildAddEntry> OnAddGuildMember;
		/// <summary>
		/// Event triggered when a guild result is received.
		/// </summary>
		event Action<GuildResultType> OnReceiveGuildResult;

		/// <summary>
		/// Event triggered when the guild's recent activity log arrives.
		/// Parameters: entries (newest first).
		/// </summary>
		event Action<GuildLogEntry[]> OnReceiveGuildLog;

		/// <summary>
		/// Event triggered when the guild's rank ladder, or the character's standing in it, arrives or changes.
		/// Parameter: the ladder. The standing is on <see cref="RankOrder"/>, <see cref="Permissions"/> and
		/// <see cref="LeaderRankOrder"/> by then.
		/// </summary>
		event Action<IReadOnlyList<GuildRankEntry>> OnReceiveGuildRanks;

		/// <summary>
		/// Event triggered when the guild's own recruitment advertisement arrives.
		/// Parameters: guild ID, blurb, comma-separated tags, whether the guild is listed.
		/// </summary>
		event Action<long, string, string, bool> OnReceiveGuildRecruitmentInfo;

		/// <summary>
		/// Event triggered when a page of the recruitment directory arrives.
		/// </summary>
		event Action<GuildDirectoryEntry[]> OnReceiveGuildDirectory;

		/// <summary>
		/// Event triggered when the guild's pending application queue arrives.
		/// </summary>
		event Action<GuildApplicationEntry[]> OnReceiveGuildApplications;

		/// <summary>
		/// The unique guild ID.
		/// </summary>
		/// <remarks>
		/// Set on the server, which writes it to every observer; a change of guild also empties the guild state the owner
		/// receives, for the guild system to write the new guild's. A receiving client sets it from what it reads.
		/// </remarks>
		new long ID { get; set; }

		/// <summary>
		/// The guild's rank ladder as this character holds it: the server's copy on the server, the last read on a client.
		/// Empty when there is none.
		/// </summary>
		IReadOnlyList<GuildRankEntry> Ranks { get; }

		/// <summary>
		/// Server: writes one roster row (the character's own, on founding or joining) to the owner's client.
		/// </summary>
		/// <param name="member">The row, in the projection the owner may read.</param>
		void WriteMember(GuildAddEntry member);

		/// <summary>
		/// Server: writes the whole roster to the owner's client; a row it does not list is removed.
		/// </summary>
		/// <param name="members">The rows, in the projection the owner may read (officer notes filtered).</param>
		void WriteMembers(IReadOnlyList<GuildAddEntry> members);

		/// <summary>
		/// Server: writes the guild's rank ladder to the owner's client.
		/// </summary>
		/// <param name="ranks">The ladder, ordered by rank order ascending.</param>
		void WriteRanks(IReadOnlyList<GuildRankEntry> ranks);

		/// <summary>
		/// Server: writes the guild's descriptive text to the owner's client, when the character is still in that guild.
		/// </summary>
		/// <param name="guildID">The guild the text describes.</param>
		/// <param name="name">The guild's display name.</param>
		/// <param name="notice">The guild's notice text.</param>
		/// <param name="messageOfTheDay">The guild's message of the day.</param>
		void WriteInfo(long guildID, string name, string notice, string messageOfTheDay);

		/// <summary>
		/// Server: writes the guild's own recruitment advertisement to the owner's client, when the character is still in
		/// that guild.
		/// </summary>
		/// <param name="guildID">The guild advertised.</param>
		/// <param name="blurb">The advertisement text.</param>
		/// <param name="tags">Comma-separated tags.</param>
		/// <param name="isRecruiting">Whether the guild is listed in the directory.</param>
		void WriteRecruitmentInfo(long guildID, string blurb, string tags, bool isRecruiting);

		/// <summary>
		/// Server: writes the guild's recent activity log to the owner's client, when the character is still in that guild.
		/// </summary>
		/// <param name="guildID">The guild the log belongs to.</param>
		/// <param name="entries">The entries, newest first.</param>
		void WriteLog(long guildID, IReadOnlyList<GuildLogEntry> entries);

		/// <summary>
		/// Server: writes what founding a guild costs on this server to the owner's client. Issue #186.
		/// </summary>
		/// <param name="currencyTemplateID">Template ID of the currency attribute the fee is paid in, or 0 for no fee.</param>
		/// <param name="amount">Amount charged, or 0 for no fee.</param>
		void WriteCreationCost(int currencyTemplateID, long amount);

		/// <summary>
		/// The character's position on the guild's rank ladder. Zero means "not in a guild".
		/// </summary>
		/// <remarks>
		/// Higher is more senior. This is the same byte <c>character_guild.rank</c> has always
		/// stored, which is why the move to editable ranks rewrote no membership row.
		/// </remarks>
		byte RankOrder { get; set; }

		/// <summary>
		/// The permissions the character's rank currently holds, as computed by the server.
		/// </summary>
		/// <remarks>
		/// Sent, not derived. The client could look its own rank up in the ladder it was given and
		/// compute this itself, but then two independent implementations would decide what a
		/// player may do — and the one that is wrong would be the one drawing the buttons.
		/// </remarks>
		GuildPermissions Permissions { get; set; }

		/// <summary>
		/// The highest rank order that exists in this guild — the leader's seat.
		/// </summary>
		/// <remarks>
		/// Needed to answer "am I the leader?" without hard-coding a number, now that a guild may
		/// add ranks above the seeded three.
		/// </remarks>
		byte LeaderRankOrder { get; set; }

		/// <summary>
		/// Raised when the server states what founding a guild costs: the currency attribute's
		/// template ID and the amount. Issue #186.
		/// </summary>
		event Action<int, long> OnReceiveGuildCreationCost;

		/// <summary>
		/// Template ID of the currency attribute a guild creation fee is paid in, or 0 when the
		/// server has not stated a fee.
		/// </summary>
		int CreationCostCurrencyTemplateID { get; }

		/// <summary>
		/// The guild creation fee the server last stated, or 0 when there is none.
		/// </summary>
		/// <remarks>
		/// Informational. The server charges what it is configured to charge; this is what the
		/// client shows the player before they ask.
		/// </remarks>
		long CreationCost { get; }

		/// <summary>
		/// Convenience test for a single permission on the cached mask.
		/// </summary>
		/// <param name="permission">The permission to test.</param>
		/// <returns>True when the cached mask holds every bit in <paramref name="permission"/>.</returns>
		/// <remarks>
		/// Presentation and pre-filtering only. A server-side decision must go through the guild's
		/// rank rows; this reads a value that may be one broadcast out of date.
		/// </remarks>
		bool HasGuildPermission(GuildPermissions permission);

		/// <summary>
		/// Triggers invoked when the character joins a guild.
		/// </summary>
		List<Trigger> OnGuildJoinTriggers { get; }
		/// <summary>
		/// Triggers invoked when the character leaves a guild.
		/// </summary>
		List<Trigger> OnGuildLeaveTriggers { get; }
	}
}
