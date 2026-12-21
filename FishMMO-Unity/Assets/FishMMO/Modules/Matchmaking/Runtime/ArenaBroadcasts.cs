using System;
using System.Collections.Generic;
using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Client → Server broadcast asking to queue for an arena at one format.
	/// </summary>
	/// <remarks>
	/// Validated like a dungeon finder request: the player must be at the board, and must stay at
	/// it while queued. With <see cref="AsParty"/> the player's whole party queues together — every
	/// member must be at the same board, and the party must fit on one team of the format.
	/// </remarks>
	[NetworkType]
	public struct ArenaQueueBroadcast : IMessage
	{
		/// <summary>ID of the arena board scene object.</summary>
		public long InteractableID;

		/// <summary>Arena to queue for. Must be one the board offers.</summary>
		public int ArenaTemplateID;

		/// <summary>Format index into the arena's own list.</summary>
		public int Format;

		/// <summary>True to queue the whole party as a pre-made group.</summary>
		public bool AsParty;
	}

	/// <summary>
	/// Where a match is, as the client sees it.
	/// </summary>
	public enum ArenaMatchPhase : byte
	{
		/// <summary>Waiting for every seat to arrive.</summary>
		Gathering = 0,
		/// <summary>Everyone is in; each player is asked to accept before the timer runs.</summary>
		ReadyCheck = 1,
		/// <summary>Everyone accepted; the start timer is running.</summary>
		Countdown = 2,
		/// <summary>Play.</summary>
		Live = 3,
		/// <summary>Over. The results screen is showing.</summary>
		Ended = 4,
		/// <summary>Abandoned before play.</summary>
		Cancelled = 5,
	}

	/// <summary>
	/// One seat as the client sees it.
	/// </summary>
	/// <remarks>
	/// One wire form serves both the state broadcast and <see cref="ArenaResultsBroadcast.Placements"/>.
	/// </remarks>
	[Serializable]
	[NetworkType]
	public struct ArenaMemberEntry
	{
		public long CharacterID;
		public int Team;
		public int Kills;
		public int Deaths;
		public int Score;
		/// <summary>True once the player has arrived in the arena.</summary>
		public bool Present;
		/// <summary>Ready check: true once this seat accepted.</summary>
		public bool Ready;
		/// <summary>Live: true while this seat's player is disconnected inside the reconnect grace.</summary>
		public bool Reconnecting;
	}

	/// <summary>
	/// One objective as the client sees it.
	/// </summary>
	/// <remarks>
	/// <see cref="Position"/> is only on the wire for the one state that has a position to send.
	/// </remarks>
	[Serializable]
	[NetworkType]
	public struct ArenaObjectiveEntry
	{
		/// <summary>Scene object id of the flag stand or control point.</summary>
		public long ObjectiveID;
		/// <summary>Flag stand or control point.</summary>
		public FishMMO.Shared.Core.ArenaObjectiveKind Kind;
		/// <summary>Flag stand: the flag's team. Control point: the owner, or -1 for neutral.</summary>
		public int Team;
		/// <summary>Flag stand: 0 home, 1 carried, 2 dropped (see <see cref="ArenaFlagState"/>). Control point: capture progress so far.</summary>
		public int Progress;
		/// <summary>Flag stand: the carrier, or 0 when not carried. Control point: the team whose capture is in progress, or -1, as a long.</summary>
		public long Holder;
		/// <summary>Flag stand: where a dropped flag lies. Zero otherwise.</summary>
		/// <remarks>
		/// <b>Only sent for a DROPPED flag.</b> A flag at home has no marker to place, and a carried
		/// flag hangs off the carrier's transform — <c>ArenaFlagVisuals</c> reads this field on the
		/// dropped branch alone, and the producer only ever fills it there. A control point never has
		/// one at all. Twelve bytes per objective, on a message every arena occupant receives once a
		/// second, for a field almost every objective leaves at zero, so it is skipped while zero and
		/// read back as <c>Vector3.zero</c>.
		/// </remarks>
		[SkipIfDefault]
		public UnityEngine.Vector3 Position;
	}

	/// <summary>
	/// Server → Client broadcast to everyone in an arena instance with the match's current state.
	/// </summary>
	/// <remarks>
	/// Sent on every phase change, every score change, every second of the countdown, and once a
	/// second while live for the clock. The roster is what the client publishes to its own
	/// <see cref="ArenaTeamRegistry"/>, so predicted targeting agrees with the server about who
	/// may be hit.
	/// <para>
	/// <b>No match id.</b> A client is in at most one match, the one it is standing in, and it
	/// never sends this message back — the only correlation token the protocol needs is the one on
	/// <see cref="ArenaReadyCheckBroadcast"/>, which <see cref="ArenaReadyResponseBroadcast"/>
	/// echoes so the server can reject an answer to a match that has moved on. Nothing read the id
	/// here, and this message is the most frequent one the arena sends.
	/// </para>
	/// <para>
	/// <b>A message, not members.</b> The state is the arena instance's, not any one character's, and
	/// an arena scene has no networked object of its own to hold it.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct ArenaMatchStateBroadcast : IMessage
	{
		/// <summary>The arena's template ID.</summary>
		/// <remarks>
		/// Uncompressed: template ids are a deterministic 32-bit hash that spans the whole range, so a
		/// packed form spends five bytes where this spends four.
		/// </remarks>
		[Compression(CompressionLevel.Uncompressed)]
		public int ArenaTemplateID;
		public int Format;
		public ArenaMatchPhase Phase;

		/// <summary>Countdown seconds left while counting down; match seconds left while live; 0 otherwise.</summary>
		public int SecondsRemaining;

		/// <summary>Score per team.</summary>
		public int[] TeamScores;

		/// <summary>Every seat.</summary>
		public List<ArenaMemberEntry> Members;

		/// <summary>Every objective in the arena, for modes that have them. Empty for deathmatch.</summary>
		public List<ArenaObjectiveEntry> Objectives;
	}

	/// <summary>
	/// Server → Client broadcast with the final result, sent to everyone who was in the match.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>The recipient's own team is not sent.</b> It is in <see cref="Placements"/> already:
	/// every seat that receives this message is a seat that finished the match, and a finished
	/// seat has a row there carrying its character id and team. <c>UITKArenaResults</c> matches
	/// its own character id against those rows.
	/// </para>
	/// <para>
	/// <b>Neither is the return countdown.</b> The server times it as
	/// <c>Math.Max(3, ArenaTemplate.ResultsSeconds)</c> — authored content the recipient already
	/// holds, reached through <see cref="ArenaTemplateID"/> in this same message — so the results
	/// screen reproduces the clamp rather than being told the answer. A template it cannot resolve
	/// falls back to the same 15 seconds the server uses when a match has no template.
	/// </para>
	/// <para>
	/// No match id: nothing read it, and nothing sends this message back.
	/// </para>
	/// </remarks>
	[NetworkType]
	public struct ArenaResultsBroadcast : IMessage
	{
		public int ArenaTemplateID;
		public int Format;

		/// <summary>Winning team, or -1 for a draw.</summary>
		public int WinnerTeam;

		/// <summary>Score per team.</summary>
		public int[] TeamScores;

		/// <summary>Every seat, already ordered by score for the pedestal.</summary>
		public List<ArenaMemberEntry> Placements;

		/// <summary>The recipient's PvP rank change.</summary>
		public int RankDelta;

		/// <summary>Whether the match moved season ratings.</summary>
		public bool Ranked;

		/// <summary>The recipient's season rating change. 0 for an unranked match.</summary>
		public int RatingDelta;

		/// <summary>The recipient's season rating after the match. 0 for an unranked match.</summary>
		public int NewRating;

		/// <summary>Placement games the recipient still has to play before their rating shows. 0 once placed or unranked.</summary>
		public int PlacementGamesRemaining;
	}

	/// <summary>
	/// Server → Client broadcast starting or updating a ready check.
	/// </summary>
	/// <remarks>
	/// Sent to every seat when everyone has arrived, then again whenever an answer lands. The
	/// client shows Accept and Decline until it has answered; afterwards it shows the count. A
	/// message like <see cref="ArenaMatchStateBroadcast"/>, whose phase decides whether it shows, so
	/// the two arrive in the order they were sent.
	/// </remarks>
	[NetworkType]
	public struct ArenaReadyCheckBroadcast : IMessage
	{
		public long MatchID;
		/// <summary>Seconds left to answer.</summary>
		public int SecondsRemaining;
		/// <summary>Seats that accepted so far.</summary>
		public int Accepted;
		/// <summary>Seats being asked.</summary>
		public int Total;
		/// <summary>Whether the recipient has already answered.</summary>
		public bool YouAnswered;
	}

	/// <summary>
	/// Client → Server answer to a ready check.
	/// </summary>
	[NetworkType]
	public struct ArenaReadyResponseBroadcast : IMessage
	{
		public long MatchID;
		public bool Accept;
	}

	/// <summary>
	/// Server → Client broadcast of one announceable moment, to everyone in the arena.
	/// </summary>
	/// <remarks>
	/// Feeds the kill feed and the announcer. Names travel with the event because the actor or
	/// target may be culled from the recipient's view, or already gone. No match id: the recipient
	/// is standing in the only match this can be about, and nothing sends the message back.
	/// </remarks>
	[NetworkType]
	public struct ArenaEventBroadcast : IMessage
	{
		public ArenaEventKind Kind;
		public long ActorID;
		public string ActorName;
		public int ActorTeam;
		public long TargetID;
		public string TargetName;
		public int TargetTeam;
		/// <summary>Team the event concerns, where the kind says so; else -1.</summary>
		public int Team;
		/// <summary>Streak length, seconds, or points, where the kind says so.</summary>
		public int Value;
	}

	/// <summary>
	/// Client → Server request for the recipient's arena profile at a board: season, rating, lock.
	/// </summary>
	[NetworkType]
	public struct ArenaProfileRequestBroadcast : IMessage
	{
		public long InteractableID;
	}

	/// <summary>
	/// Server → Client the recipient's own standing in the current season.
	/// </summary>
	[NetworkType]
	public struct ArenaProfileBroadcast : IMessage
	{
		public long SeasonID;
		public string SeasonName;
		/// <summary>Season rating, or the default when unplayed.</summary>
		public int Rating;
		public int PeakRating;
		public int Games;
		public int Wins;
		public int Losses;
		/// <summary>Placement games still to play before the rating is shown as final.</summary>
		public int PlacementGamesRemaining;
		/// <summary>Seconds the recipient is locked out of the arena queue, or 0.</summary>
		public int QueueLockSeconds;
		/// <summary>Why they are locked, or empty.</summary>
		public string QueueLockReason;
	}

	/// <summary>
	/// Client → Server request for the recipient's recent matches.
	/// </summary>
	[NetworkType]
	public struct ArenaHistoryRequestBroadcast : IMessage
	{
		public long InteractableID;
	}

	/// <summary>One finished match as the history shows it.</summary>
	/// <remarks>
	/// No match id: the board draws a row from the fields below and has nothing to ask the server
	/// about a past match, so the database key stayed on the server side of the wire.
	/// </remarks>
	[Serializable]
	[NetworkType]
	public struct ArenaHistoryEntry
	{
		public int ArenaTemplateID;
		public int Format;
		public bool Ranked;
		/// <summary>The recipient's team.</summary>
		public int Team;
		/// <summary>Winning team, or -1 for a draw.</summary>
		public int WinnerTeam;
		public int Kills;
		public int Deaths;
		public int Score;
		public int RatingDelta;
		/// <summary>True when the recipient left before the end.</summary>
		public bool Deserted;
		/// <summary>When it ended, as Unix seconds UTC.</summary>
		public long EndedUnix;
	}

	/// <summary>
	/// Server → Client the recipient's recent matches, newest first.
	/// </summary>
	[NetworkType]
	public struct ArenaHistoryBroadcast : IMessage
	{
		public List<ArenaHistoryEntry> Entries;
	}
}
