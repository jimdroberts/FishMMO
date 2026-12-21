using Nucleus.Managers.Messages;
using Nucleus.Serializers;
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// One rank on a guild's ladder, on the wire.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="Permissions"/> travels as a plain <c>long</c> rather than as the
	/// <see cref="GuildPermissions"/> enum so the serializer has nothing to infer about enum
	/// widths, and so a client built against an older flag set reads an unknown bit as a bit it
	/// does not render rather than failing to read the message at all.
	/// </para>
	/// <para>
	/// The ladder reaches a member as state (<c>GuildControllerOwnerComponent.Ranks</c>), beside the member's own standing
	/// in it as the server computed it, rather than derived on the client by looking its own rank up in the ladder: what a
	/// client believes it may do is presentation, and the value it presents should be the one the server computed.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct GuildRankEntry
	{
		/// <summary>Ordering position. Higher is more senior.</summary>
		public byte RankOrder;
		/// <summary>Display name.</summary>
		public string Name;
		/// <summary>Permission bit mask.</summary>
		public long Permissions;
	}

	/// <summary>
	/// Broadcast requesting a change to one rank's name and permissions.
	/// </summary>
	[NetworkType]
	public struct GuildEditRankBroadcast : IMessage
	{
		/// <summary>The rank position to edit.</summary>
		public byte RankOrder;
		/// <summary>The requested display name.</summary>
		public string Name;
		/// <summary>The requested permission mask.</summary>
		public long Permissions;
	}

	/// <summary>
	/// Broadcast requesting a new rank at a given position.
	/// </summary>
	[NetworkType]
	public struct GuildCreateRankBroadcast : IMessage
	{
		/// <summary>The requested position. Must be below the leader's.</summary>
		public byte RankOrder;
		/// <summary>The requested display name.</summary>
		public string Name;
		/// <summary>The requested permission mask.</summary>
		public long Permissions;
	}

	/// <summary>
	/// Broadcast requesting removal of a rank.
	/// </summary>
	[NetworkType]
	public struct GuildDeleteRankBroadcast : IMessage
	{
		/// <summary>The rank position to remove.</summary>
		public byte RankOrder;
	}

	/// <summary>
	/// Broadcast requesting a change to one of a member's two guild notes.
	/// </summary>
	[NetworkType]
	public struct GuildSetMemberNoteBroadcast : IMessage
	{
		/// <summary>The member the note is about.</summary>
		public long CharacterID;
		/// <summary>The note text.</summary>
		public string Note;
		/// <summary>True to write the officer-only note, false for the public one.</summary>
		public bool IsOfficerNote;
	}

	/// <summary>
	/// Broadcast requesting a change to the guild's recruitment advertisement.
	/// </summary>
	[NetworkType]
	public struct GuildSetRecruitmentBroadcast : IMessage
	{
		/// <summary>The requested advertisement text.</summary>
		public string Blurb;
		/// <summary>The requested comma-separated tags.</summary>
		public string Tags;
		/// <summary>Whether the guild should be listed.</summary>
		public bool IsRecruiting;
	}

	/// <summary>
	/// One guild as it appears in the recruitment directory.
	/// </summary>
	[NetworkType]
	public struct GuildDirectoryEntry
	{
		/// <summary>Guild identifier, used to apply.</summary>
		public long GuildID;
		/// <summary>Guild display name.</summary>
		public string Name;
		/// <summary>Advertisement text.</summary>
		public string Blurb;
		/// <summary>Comma-separated tags.</summary>
		public string Tags;
		/// <summary>Current member count.</summary>
		public int MemberCount;
	}

	/// <summary>
	/// Broadcast requesting a page of the recruitment directory.
	/// </summary>
	[NetworkType]
	public struct GuildDirectoryRequestBroadcast : IMessage
	{
		/// <summary>Optional search term matched against name, blurb and tags.</summary>
		public string SearchTerm;
	}

	/// <summary>
	/// Broadcast carrying a page of the recruitment directory: the reply to <see cref="GuildDirectoryRequestBroadcast"/>.
	/// </summary>
	/// <remarks>
	/// A guild's own advertisement reaches its members as state (<c>GuildControllerOwnerComponent.Blurb</c>); this answers a
	/// different question — "which guilds are recruiting" rather than "what does my guild currently advertise".
	/// </remarks>
	[NetworkType]
	public struct GuildDirectoryBroadcast : IMessage
	{
		/// <summary>The matching guilds.</summary>
		public List<GuildDirectoryEntry> Entries;
	}

	/// <summary>
	/// Broadcast requesting to join a guild through its directory listing.
	/// </summary>
	/// <remarks>
	/// This one DOES carry a guild ID, unlike the member-only requests: the requester is by
	/// definition not in the guild, so the server has no controller to read it from. Everything
	/// else about the request — that the guild exists, is recruiting, has room, has not blocked
	/// the applicant, and that the applicant is guildless — is re-established server-side.
	/// </remarks>
	[NetworkType]
	public struct GuildApplyBroadcast : IMessage
	{
		/// <summary>The guild being applied to.</summary>
		public long GuildID;
		/// <summary>The applicant's message. May be empty.</summary>
		public string Message;
	}

	/// <summary>
	/// One pending application on the wire.
	/// </summary>
	[NetworkType]
	public struct GuildApplicationEntry
	{
		/// <summary>Application identifier, used to accept or decline.</summary>
		public long ApplicationID;
		/// <summary>The applying character.</summary>
		public long CharacterID;
		/// <summary>The applicant's message.</summary>
		public string Message;
		/// <summary>
		/// Unix time in SECONDS (UTC) of submission. Zero or less means unknown.
		/// </summary>
		/// <remarks>
		/// Seconds, not ticks. An application's age is shown in whole minutes at its finest, so
		/// sub-second precision is deliberately not carried: a tick count packs to nine bytes and
		/// a Unix second to five, per pending application. Use
		/// <c>DateTimeOffset.ToUnixTimeSeconds</c> and <c>DateTimeOffset.FromUnixTimeSeconds</c>
		/// to convert.
		/// </remarks>
		public long TimeUnixSeconds;
	}

	/// <summary>
	/// Broadcast requesting the guild's pending application queue.
	/// </summary>
	/// <remarks>
	/// Stays a request: the queue is read from the database on each request and never pushed, so there is no state for
	/// the server to keep current.
	/// </remarks>
	[NetworkType]
	public struct GuildApplicationListRequestBroadcast : IMessage
	{
	}

	/// <summary>
	/// Broadcast carrying the guild's pending application queue, oldest first: the reply to
	/// <see cref="GuildApplicationListRequestBroadcast"/>.
	/// </summary>
	[NetworkType]
	public struct GuildApplicationListBroadcast : IMessage
	{
		/// <summary>The pending applications.</summary>
		public List<GuildApplicationEntry> Entries;
	}

	/// <summary>
	/// Broadcast accepting or declining one pending application.
	/// </summary>
	[NetworkType]
	public struct GuildResolveApplicationBroadcast : IMessage
	{
		/// <summary>The application to resolve.</summary>
		public long ApplicationID;
		/// <summary>True to admit the applicant, false to decline.</summary>
		public bool Accept;
	}
}
