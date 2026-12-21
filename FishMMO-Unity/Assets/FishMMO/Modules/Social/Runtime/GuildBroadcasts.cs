using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Broadcast for creating a new guild.
	/// Contains the name of the guild to be created.
	/// </summary>
	[NetworkType]
	public struct GuildCreateBroadcast : IMessage
	{
		/// <summary>Name of the guild to create.</summary>
		public string GuildName;
	}

	/// <summary>
	/// Broadcast for inviting a character to a guild.
	/// Contains the inviter and target character IDs.
	/// </summary>
	[NetworkType]
	public struct GuildInviteBroadcast : IMessage
	{
		/// <summary>Character ID of the player sending the invite.</summary>
		public long InviterCharacterID;
		/// <summary>Character ID of the player being invited.</summary>
		public long TargetCharacterID;
	}

	/// <summary>
	/// Broadcast for accepting a guild invitation.
	/// </summary>
	/// <remarks>
	/// Carries the identity of the invitation being answered. This used to be an empty struct,
	/// which left the server resolving "whatever invitation is pending for this character" — so a
	/// dialog the player left open past the invitation TTL accepted whichever guild invited them
	/// NEXT, silently and with no way for either side to notice. The server re-verifies this
	/// against its own pending record and refuses a mismatch; the field is a claim to be checked,
	/// never a value to be trusted.
	/// </remarks>
	[NetworkType]
	public struct GuildAcceptInviteBroadcast : IMessage
	{
		/// <summary>Character ID of the player whose invitation is being accepted.</summary>
		public long InviterCharacterID;
	}
	/// <summary>
	/// Broadcast for declining a guild invitation.
	/// </summary>
	/// <remarks>
	/// Carries the same identity as the accept broadcast for the same reason: a decline that
	/// arrives after the pending slot has been refilled would otherwise throw away an invitation
	/// the player has not seen yet.
	/// </remarks>
	[NetworkType]
	public struct GuildDeclineInviteBroadcast : IMessage
	{
		/// <summary>Character ID of the player whose invitation is being declined.</summary>
		public long InviterCharacterID;
	}

	/// <summary>
	/// One guild roster row on the wire: everything about a member EXCEPT which guild they are in.
	/// </summary>
	/// <remarks>
	/// The guild identity lives beside the roster (<c>GuildControllerComponent.ID</c>), not on the
	/// row. A roster describes exactly one guild, so repeating its id against every member spent
	/// eight or nine bytes per row to restate a value the reader already had.
	/// </remarks>
	[NetworkType]
	public struct GuildAddEntry
	{
		/// <summary>Character ID of the member being added.</summary>
		public long CharacterID;
		/// <summary>
		/// The member's rank ORDER — the position on the guild's ladder, not a fixed enum value.
		/// </summary>
		/// <remarks>
		/// This was <c>GuildRank</c>. It is now the raw ordering byte, because a guild's ranks are
		/// rows it owns and their names are whatever it called them; the client resolves the name
		/// from the ladder (<c>GuildControllerOwnerComponent.Ranks</c>) and renders that. The VALUE
		/// is unchanged — a member who was an Officer sent 2 before and sends 2 now.
		/// </remarks>
		public byte RankOrder;
		/// <summary>Location of the member (may be used for online status or region).</summary>
		public string Location;
		/// <summary>The member's race identifier, for the roster's class column.</summary>
		public int RaceID;
		/// <summary>Note about this member visible to every member of the guild.</summary>
		public string PublicNote;
		/// <summary>
		/// Note about this member visible only to ranks holding <c>ViewOfficerNotes</c>.
		/// </summary>
		/// <remarks>
		/// EMPTY unless the recipient's own rank holds the permission. The filter is applied on
		/// the server, where the recipient's roster is written, and the column simply is not
		/// written for anybody else. Sending it and hiding it in the panel would put the
		/// text one packet capture away from every member of the guild, which is the opposite of
		/// what an officer-only note is for.
		/// </remarks>
		public string OfficerNote;
		/// <summary>
		/// Unix time in SECONDS (UTC) of the member's last character save, used as a last-seen
		/// figure for members who are not connected. Zero or less means unknown.
		/// </summary>
		/// <remarks>
		/// Seconds, not ticks. The only consumer is the roster's last-seen column, which renders
		/// "Just now / 12m ago / 3h ago / 5d ago" — whole minutes at its finest — so sub-second
		/// precision is deliberately not carried. A tick count is around 6.4e17 and costs nine
		/// bytes as a packed varint; a Unix second is around 1.8e9 and costs five, per member, on
		/// every roster refresh. Use <c>DateTimeOffset.ToUnixTimeSeconds</c> and
		/// <c>DateTimeOffset.FromUnixTimeSeconds</c> to convert; the value stays a plain 64-bit
		/// integer so the serializer has nothing to infer about <c>DateTimeKind</c>.
		/// </remarks>
		public long LastOnlineUnixSeconds;
	}

	/// <summary>
	/// Client to server: the character leaves its guild. The client learns it has left from its guild state
	/// (<c>GuildControllerComponent.ID</c> going to 0).
	/// </summary>
	[NetworkType]
	public struct GuildLeaveBroadcast : IMessage
	{
	}

	/// <summary>
	/// Client to server: remove a member from the guild.
	/// Contains the character ID to be removed. The roster reaches clients as state.
	/// </summary>
	[NetworkType]
	public struct GuildRemoveBroadcast : IMessage
	{
		/// <summary>Character ID of the member to remove.</summary>
		public long CharacterID;
	}

	/// <summary>
	/// Broadcast for changing a member's rank within a guild.
	/// Contains the character ID and the new rank.
	/// </summary>
	[NetworkType]
	public struct GuildChangeRankBroadcast : IMessage
	{
		/// <summary>Character ID of the member whose rank is changing.</summary>
		public long CharacterID;
		/// <summary>The rank ORDER to move the member to.</summary>
		public byte RankOrder;
	}

	/// <summary>
	/// Result types for guild operations, indicating success or specific failure reasons.
	/// </summary>
	public enum GuildResultType : byte
	{
		/// <summary>Operation succeeded.</summary>
		Success = 0,
		/// <summary>Guild name is invalid.</summary>
		InvalidGuildName = 1,
		/// <summary>Guild name already exists.</summary>
		NameAlreadyExists = 2,
		/// <summary>Character is already in a guild.</summary>
		AlreadyInGuild = 3,
		/// <summary>The guild no longer exists (disbanded between invite and accept).</summary>
		GuildNotFound = 4,
		/// <summary>The guild is at its member cap.</summary>
		GuildFull = 5,
		/// <summary>The invitation expired, or does not match the one being answered.</summary>
		InvitationExpired = 6,
		/// <summary>The target has blocked the requester.</summary>
		TargetIsBlocked = 7,
		/// <summary>The requester invited this target too recently.</summary>
		InviteOnCooldown = 8,
		/// <summary>The requester's guild rank does not permit the operation.</summary>
		InsufficientRank = 9,
		/// <summary>The named rank does not exist in this guild.</summary>
		RankNotFound = 10,
		/// <summary>The rank name was empty or contained nothing usable.</summary>
		InvalidRankName = 11,
		/// <summary>The guild already has as many ranks as it may have.</summary>
		TooManyRanks = 12,
		/// <summary>The rank still has members and cannot be removed.</summary>
		RankInUse = 13,
		/// <summary>The requester already has an application pending with this guild.</summary>
		AlreadyApplied = 14,
		/// <summary>The application no longer exists — withdrawn, or already resolved.</summary>
		ApplicationNotFound = 15,
		/// <summary>The guild is not accepting applications.</summary>
		NotRecruiting = 16,
		/// <summary>The requester applied too recently.</summary>
		ApplyOnCooldown = 17,
		/// <summary>The application was accepted for delivery. Not the same as being admitted.</summary>
		ApplicationSent = 18,
		/// <summary>
		/// The operation would have left the guild with no rank able to administer it.
		/// </summary>
		/// <remarks>
		/// Its own code rather than a generic refusal because it is the one refusal a player is
		/// entitled to find surprising: the request was legal, the requester had the permission,
		/// and it was still refused — to stop the guild soft-locking itself.
		/// </remarks>
		WouldOrphanGuild = 19,

		/// <summary>
		/// The request failed for a reason with no more specific code.
		/// </summary>
		/// <remarks>
		/// Appended, never inserted — the values are on the wire. Exists so that server-side
		/// failures which are real but uncategorised (a persist that was refused, a compensating
		/// rollback) reach the player as something rather than as silence.
		/// </remarks>
		Failed = 20,

		/// <summary>
		/// The requester cannot pay the guild creation fee. Issue #186.
		/// </summary>
		/// <remarks>
		/// Its own code, not <see cref="Failed"/>: the player can do something about this one.
		/// Appended, never inserted — the values are on the wire.
		/// </remarks>
		InsufficientFunds = 21,

		/// <summary>
		/// The applicant already holds the most outstanding guild applications allowed.
		/// </summary>
		/// <remarks>
		/// Its own code, not <see cref="GuildFull"/> or <see cref="NotRecruiting"/>: the fix is the
		/// player's — withdraw an application or wait for one to be answered — and neither of those
		/// says so. Appended, never inserted — the values are on the wire. Issue #267.
		/// </remarks>
		TooManyApplications = 22,
	}

	/// <summary>
	/// Broadcast for sending the result of a guild operation.
	/// Contains the result type indicating success or failure reason.
	/// </summary>
	[NetworkType]
	public struct GuildResultBroadcast : IMessage
	{
		/// <summary>Result of the guild operation.</summary>
		public GuildResultType Result;
	}

	/// <summary>
	/// Maximum length the server accepts for a guild message of the day or notice.
	/// </summary>
	/// <remarks>
	/// Matches the <c>character varying(500)</c> the guild table declares for both columns. The
	/// client trims to this before sending so a player sees the limit rather than a silent
	/// truncation, but the server enforces it independently — the client's copy is a courtesy.
	/// </remarks>
	public static class GuildTextLimits
	{
		/// <summary>Maximum message-of-the-day length, in characters.</summary>
		public const int MaxMessageOfTheDayLength = 500;

		/// <summary>Maximum notice length, in characters.</summary>
		public const int MaxNoticeLength = 500;

		/// <summary>Maximum length of either member note, in characters.</summary>
		/// <remarks>Matches <c>character varying(128)</c> on both note columns.</remarks>
		public const int MaxMemberNoteLength = 128;

		/// <summary>Maximum recruitment blurb length, in characters.</summary>
		public const int MaxBlurbLength = 500;

		/// <summary>Maximum length of the whole comma-separated tag list, in characters.</summary>
		public const int MaxTagsLength = 200;

		/// <summary>Maximum length of an application message, in characters.</summary>
		public const int MaxApplicationMessageLength = 300;

		/// <summary>Maximum directory search term length, in characters.</summary>
		public const int MaxDirectorySearchLength = 64;
	}

	/// <summary>
	/// Broadcast requesting a change to the guild's message of the day.
	/// </summary>
	[NetworkType]
	public struct GuildSetMessageOfTheDayBroadcast : IMessage
	{
		/// <summary>The requested message of the day.</summary>
		public string MessageOfTheDay;
	}

	/// <summary>
	/// Broadcast requesting a change to the guild's notice text.
	/// </summary>
	[NetworkType]
	public struct GuildSetNoticeBroadcast : IMessage
	{
		/// <summary>The requested notice text.</summary>
		public string Notice;
	}

	/// <summary>
	/// Broadcast requesting that guild leadership be transferred to another member.
	/// </summary>
	/// <remarks>
	/// Guilds had no transfer at all: the ONLY way leadership ever moved was as a side effect of
	/// the leader pressing Leave, which picked a random officer. A leader who simply stopped
	/// playing without leaving left the guild permanently unadministered, because promote, kick,
	/// invite and disband all require <c>GuildRank.Leader</c>.
	/// </remarks>
	[NetworkType]
	public struct GuildTransferLeadershipBroadcast : IMessage
	{
		/// <summary>Character ID of the member who should become leader.</summary>
		public long CharacterID;
	}

	/// <summary>
	/// Broadcast requesting that the guild be disbanded.
	/// </summary>
	/// <remarks>
	/// Carries the guild name the client believes it is disbanding. The server compares it against
	/// the guild the requester is actually in, so a confirmation dialog raised against one guild
	/// cannot destroy another after a fast leave-and-rejoin — the same reasoning as the invitation
	/// identity, applied to the one action that cannot be undone.
	/// </remarks>
	[NetworkType]
	public struct GuildDisbandBroadcast : IMessage
	{
		/// <summary>The guild name the requester typed to confirm.</summary>
		public string ConfirmationName;
	}

	/// <summary>
	/// The kind of event a guild log row records.
	/// </summary>
	/// <remarks>
	/// Mirrors the database's <c>GuildLogEventType</c>. Duplicated rather than shared because the
	/// shared assembly does not reference the database assembly — and it should not: a wire enum
	/// and a storage enum that must stay in step are two facts, and collapsing them would make the
	/// client's message format depend on the server's schema project.
	///
	/// The text is composed on the CLIENT from this code and the two character IDs, not sent as a
	/// sentence. A log written as prose cannot be filtered and bakes today's wording into rows that
	/// outlive it.
	/// </remarks>
	public enum GuildLogEvent : byte
	{
		/// <summary>Unrecognised — rendered as a plain line rather than dropped.</summary>
		Unknown = 0,
		/// <summary>The guild was created.</summary>
		Created = 1,
		/// <summary>A member joined.</summary>
		Joined = 2,
		/// <summary>A member left of their own accord.</summary>
		Left = 3,
		/// <summary>A member was removed.</summary>
		Kicked = 4,
		/// <summary>A member was promoted.</summary>
		Promoted = 5,
		/// <summary>A member was demoted.</summary>
		Demoted = 6,
		/// <summary>Leadership was transferred.</summary>
		LeadershipTransferred = 7,
		/// <summary>The message of the day was changed.</summary>
		MessageOfTheDayChanged = 8,
		/// <summary>The notice was changed.</summary>
		NoticeChanged = 9,
		/// <summary>A rank's name or permissions were edited.</summary>
		RankEdited = 10,
		/// <summary>A rank was created.</summary>
		RankCreated = 11,
		/// <summary>A rank was deleted.</summary>
		RankDeleted = 12,
		/// <summary>The recruitment advertisement changed.</summary>
		RecruitmentChanged = 13,
		/// <summary>An application was accepted.</summary>
		ApplicationAccepted = 14,
		/// <summary>An application was declined.</summary>
		ApplicationDeclined = 15,
		/// <summary>A member note was edited.</summary>
		NoteChanged = 16,
	}

	/// <summary>
	/// One guild activity log row on the wire.
	/// </summary>
	[NetworkType]
	public struct GuildLogEntry
	{
		/// <summary>What happened.</summary>
		public GuildLogEvent Event;
		/// <summary>The character who performed the action, or zero.</summary>
		public long ActorCharacterID;
		/// <summary>The character the action was performed on, or zero.</summary>
		public long TargetCharacterID;
		/// <summary>Optional short detail, such as a rank name. May be empty.</summary>
		public string Detail;
		/// <summary>
		/// Unix time in SECONDS (UTC) of the event. Zero or less means unknown.
		/// </summary>
		/// <remarks>
		/// Seconds, not ticks. The log column renders a relative age in whole minutes at its
		/// finest ("14m ago", "3h ago"), so sub-second precision is deliberately not carried: a
		/// tick count packs to nine bytes and a Unix second to five, per row, on a payload that is
		/// a whole page of rows. Use <c>DateTimeOffset.ToUnixTimeSeconds</c> and
		/// <c>DateTimeOffset.FromUnixTimeSeconds</c> to convert.
		/// </remarks>
		public long TimeUnixSeconds;
	}

	/// <summary>
	/// Broadcast requesting the guild's recent activity log.
	/// </summary>
	/// <remarks>
	/// Pull rather than push. The log is read rarely — a player opens the tab, looks, and closes it
	/// — and pushing every entry to every member as it happened would put a message on the wire per
	/// event per member for something almost nobody is looking at. The server answers by writing the
	/// requester's log state (<c>GuildControllerOwnerComponent.Log</c>), so an unchanged log costs nothing.
	/// </remarks>
	[NetworkType]
	public struct GuildLogRequestBroadcast : IMessage
	{
	}
}
