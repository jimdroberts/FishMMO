using Nucleus.Managers.Messages;
using Nucleus.Serializers;
using System.Collections.Generic;

namespace FishMMO.Shared
{
	/// <summary>
	/// Broadcast for requesting the list of available servers.
	/// No additional data required.
	/// </summary>
	[NetworkType]
	public struct RequestServerListBroadcast : IMessage
	{
	}

	/// <summary>
	/// Broadcast for sending the list of available servers to the client.
	/// Contains a list of world server details.
	/// </summary>
	[NetworkType]
	public struct ServerListBroadcast : IMessage
	{
		/// <summary>
		/// List of available world servers. Each entry is a <see cref="WorldServerDetails"/>
		/// defined in the <c>FishMMO.Shared</c> namespace at
		/// <see cref="WorldServerDetails"/> (defined in the same namespace).
		///
		/// The list is never modified once built: serialization iterates it on the network
		/// thread, so the server replaces the entire list rather than mutating it or its
		/// entries in place. Keep it a list, not an array.
		/// </summary>
		public List<WorldServerDetails> Servers;
	}
	/// <summary>
	/// Broadcast for connecting to a world scene server.
	/// Contains only the port; address is always Constants.Configuration.GameHost.
	/// </summary>
	[NetworkType]
	public struct WorldSceneConnectBroadcast : IMessage
	{
		/// <summary>Port number for the world scene server.</summary>
		public ushort Port;
	}

	/// <summary>
	/// Client → server: request a connection token for the server this client is about to
	/// connect to next (Login → World, World → Scene).
	/// </summary>
	/// <remarks>
	/// Every game server is reached through the same L4 UDP proxy and therefore sees
	/// 127.0.0.1, so each connection needs a token carrying the client's real IP. Only a
	/// party that already knows that IP can issue one, which is why the client asks the
	/// server it is currently authenticated to rather than going back to IPFetch.
	/// Answered with <see cref="ConnectionTokenBroadcast"/>. Authenticated clients only.
	/// </remarks>
	[NetworkType]
	public struct RequestConnectionTokenBroadcast : IMessage
	{
	}

	/// <summary>
	/// Server → client: a freshly minted connection token, or an empty token when the
	/// server could not mint one. Answers <see cref="RequestConnectionTokenBroadcast"/>.
	/// </summary>
	[NetworkType]
	public struct ConnectionTokenBroadcast : IMessage
	{
		/// <summary>
		/// One-time connection token to send in the next ClientHandshake. Empty when
		/// minting failed, in which case the next hop rejects the handshake.
		/// </summary>
		public string ConnectionToken;
	}
}