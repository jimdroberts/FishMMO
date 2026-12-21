using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Managers.Transports;
using Nucleus.Transports;
using System;
using System.Collections.Generic;
using FishMMO.Server.Core;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Interface for network-related operations, decoupling the Server class
	/// from the concrete Nucleus implementation.
	/// </summary>
	public interface INetworkManagerWrapper
	{
		/// <summary>
		/// Gets the underlying Nucleus CoreManager instance.
		/// </summary>
		CoreManager NetworkManager { get; }

		/// <summary>
		/// Gets the authenticator this server approves its clients with, or null when the scene has none.
		/// </summary>
		IServerAuthenticator Authenticator { get; }

		/// <summary>
		/// Starts the server.
		/// </summary>
		void StartServer();

		/// <summary>
		/// Stops the server.
		/// </summary>
		void StopServer();

		/// <summary>
		/// Sets the transport bind address manually.
		/// </summary>
		/// <param name="address">The address to bind the transport to. Empty binds every interface.</param>
		void SetTransportAddress(string address);

		/// <summary>
		/// Sets the transport port manually.
		/// </summary>
		/// <param name="port">The port number to use for the transport.</param>
		void SetTransportPort(ushort port);

		/// <summary>
		/// Sets the maximum number of clients manually.
		/// </summary>
		/// <param name="clients">The maximum number of clients allowed.</param>
		void SetMaximumClients(int clients);

		/// <summary>
		/// Applies transport configuration values from <see cref="IServerConfiguration"/>.
		/// </summary>
		void ApplyTransportConfiguration(string addressOverride = null, ushort? portOverride = null);

		/// <summary>
		/// Registers a broadcast handler for the given type.
		/// </summary>
		/// <remarks>
		/// Whether the sender must be authenticated is decided by the type's <see cref="IMessage.IsAuthenticationRequired"/>.
		/// </remarks>
		/// <typeparam name="T">The broadcast type.</typeparam>
		/// <param name="handler">The handler to register.</param>
		void RegisterBroadcast<T>(Action<Connection, T, Channel> handler) where T : struct, IMessage;

		/// <summary>
		/// Unregisters a broadcast handler for the given type.
		/// </summary>
		/// <typeparam name="T">The broadcast type.</typeparam>
		/// <param name="handler">The handler to unregister.</param>
		void UnregisterBroadcast<T>(Action<Connection, T, Channel> handler) where T : struct, IMessage;

		/// <summary>
		/// Subscribes to the local server's connection state changes.
		/// </summary>
		/// <remarks>
		/// Nucleus raises every local state change through this event, the client role's too; a handler reads
		/// <see cref="ConnectionStateChange.NetworkRole"/> and the connection's <see cref="Connection.LocalState"/>.
		/// </remarks>
		/// <param name="handler">The handler to invoke on connection state changes.</param>
		void RegisterServerConnectionStateEventHandler(TransportManager.ConnectionStateChangedHandler handler);

		/// <summary>
		/// Unsubscribes from the local server's connection state changes.
		/// </summary>
		/// <param name="handler">The handler to remove from connection state changes.</param>
		void UnregisterServerConnectionStateEventHandler(TransportManager.ConnectionStateChangedHandler handler);

		/// <summary>
		/// Attaches a login authenticator using the provided Server.
		/// </summary>
		/// <param name="server">The server instance.</param>
		void AttachLoginAuthenticator(IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server);

		/// <summary>
		/// Broadcasts a message to a single network connection.
		/// </summary>
		/// <typeparam name="T">The broadcast type.</typeparam>
		/// <param name="conn">The network connection to send the message to.</param>
		/// <param name="broadcast">The message to broadcast.</param>
		/// <param name="channel">The channel to use for broadcasting (default is Reliable).</param>
		void Broadcast<T>(Connection conn, T broadcast, Channel channel = Channel.Reliable) where T : struct, IMessage;

		/// <summary>
		/// Broadcasts one message to every connection in a set, serialising it once.
		/// </summary>
		/// <remarks>
		/// The single-connection overload serialises per call, so a loop over it pays the
		/// serialisation once per recipient. Use this for any fan-out: a scene's connections, a
		/// match's team, a party's local members. The set is read, never kept; an empty or null
		/// set is a no-op.
		/// </remarks>
		/// <typeparam name="T">The broadcast type.</typeparam>
		/// <param name="connections">The recipients.</param>
		/// <param name="broadcast">The message to broadcast.</param>
		/// <param name="channel">The channel to use for broadcasting (default is Reliable).</param>
		void Broadcast<T>(HashSet<Connection> connections, T broadcast, Channel channel = Channel.Reliable) where T : struct, IMessage;

		/// <summary>
		/// Broadcasts one message to every connection that has a scene loaded, serialising it once.
		/// </summary>
		/// <remarks>
		/// Sends through <c>ServerManager.SendMessageToScene</c>, which Nucleus addresses by the scene's network handle, so no
		/// caller needs to walk the server's characters asking each for its scene.
		/// </remarks>
		/// <typeparam name="T">The broadcast type.</typeparam>
		/// <param name="scene">The scene whose connections receive the message.</param>
		/// <param name="broadcast">The message to broadcast.</param>
		/// <param name="channel">The channel to use for broadcasting (default is Reliable).</param>
		/// <returns>True if the scene is a network scene the message was sent to.</returns>
		bool BroadcastToScene<T>(Scene scene, T broadcast, Channel channel = Channel.Reliable) where T : struct, IMessage;

		/// <summary>
		/// Gets the connections that have a scene loaded. The set belongs to the wrapper and is refilled
		/// by the next call: read it on the main thread and never modify or keep it.
		/// </summary>
		/// <param name="scene">The scene.</param>
		/// <param name="connections">The scene's connections, or null.</param>
		/// <returns>True if the scene has at least one connection.</returns>
		bool TryGetSceneConnections(Scene scene, out HashSet<Connection> connections);
	}
}
