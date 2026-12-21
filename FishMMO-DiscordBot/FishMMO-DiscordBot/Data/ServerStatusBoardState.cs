using System;
using System.Collections.Generic;

namespace FishMMO.DiscordBot.Data
{
	/// <summary>
	/// The server status board: the channel it lives in and the one message the bot keeps per server.
	/// Saved in botdata.json, so a restarted bot edits the same messages instead of posting new ones.
	/// </summary>
	public class ServerStatusBoardState
	{
		/// <summary>The guild the board's channel is in.</summary>
		public ulong GuildId { get; set; }

		/// <summary>The board's channel, or 0 before it has been made or found.</summary>
		public ulong ChannelId { get; set; }

		/// <summary>Server key ("login:Name" or "world:Name") -> what the board last showed for it.</summary>
		public Dictionary<string, ServerStatusEntryState> Entries { get; set; } = new Dictionary<string, ServerStatusEntryState>();
	}

	/// <summary>One server's message on the status board, and what it last said.</summary>
	public class ServerStatusEntryState
	{
		/// <summary>The message the bot edits for this server, or 0 when it has none.</summary>
		public ulong MessageId { get; set; }

		/// <summary>The status the message shows (see <c>ServerStatusKind</c>).</summary>
		public int Status { get; set; }

		/// <summary>When that status began, as best the bot knows (UTC).</summary>
		public DateTime SinceUtc { get; set; }

		/// <summary>The rendered message, to tell whether an edit would change anything.</summary>
		public string Rendered { get; set; } = string.Empty;

		/// <summary>The players count the message shows, or -1 for none.</summary>
		public int Players { get; set; } = -1;
	}

	/// <summary>
	/// The admins' switches for the chat bridge, one per direction. Both on by default.
	/// </summary>
	public class ChatRelaySwitches
	{
		/// <summary>Game chat is copied into the Discord channels.</summary>
		public bool GameToDiscord { get; set; } = true;

		/// <summary>Messages typed in the Discord channels are written into game chat.</summary>
		public bool DiscordToGame { get; set; } = true;
	}
}
