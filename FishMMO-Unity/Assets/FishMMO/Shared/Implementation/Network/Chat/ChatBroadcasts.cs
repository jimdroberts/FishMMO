using Nucleus.Managers.Messages;
using Nucleus.Serializers;

namespace FishMMO.Shared
{
	/// <summary>
	/// Broadcast for transmitting a chat message.
	/// Contains the chat channel, sender ID, and message text.
	/// </summary>
	[NetworkType]
	public struct ChatBroadcast : IMessage
	{
		/// <summary>Maximum allowed length for the <see cref="Text"/> field in characters.</summary>
		public const int MaxTextLength = 128;
		/// <summary>Channel where the message is sent (e.g., global, party, guild).</summary>
		public ChatChannel Channel;
		/// <summary>Unique ID of the sender character.</summary>
		public long SenderID;
		/// <summary>Text content of the chat message.</summary>
		public string Text;
		/// <summary>
		/// Server-side UTC receive timestamp as ticks. Stamped at the network boundary
		/// for legal audit persistence. Not set by clients, and never serialized in either
		/// direction (<see cref="NetworkIgnoreAttribute"/>); a received message holds zero.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The field is server-internal. <c>ChatSystem.OnServerChatBroadcastReceived</c> stamps it at
		/// the network boundary and it is read only by the spam token bucket and the audit
		/// persistence, all server side — no client has ever read it. But the server re-broadcasts the
		/// same struct it received, so sending it put a full <c>DateTime.UtcNow.Ticks</c> on every
		/// outbound message: roughly 6.4e17, about half the packet on a short line of say chat, paid to
		/// every observer of the sender, on the most fanned-out message in the game.
		/// </para>
		/// <para>
		/// Kept off the wire rather than zeroed at each fanout site: there are more than twenty send
		/// sites and a new one would silently reintroduce the cost. It also makes the field true in
		/// both directions — a client cannot assert a receive time it did not observe, and the server
		/// always stamps its own.
		/// </para>
		/// </remarks>
		[NetworkIgnore]
		public long ReceivedUtcTicks;
	}
}
