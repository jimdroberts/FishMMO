using Nucleus.Connections;
using Nucleus.Integrations.Unity.Managers.Core;
using Nucleus.Integrations.Unity.Managers.Scenes;
using Nucleus.Integrations.Unity.Managers.Transports;
using Nucleus.Integrations.Unity.Transports;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Managers.Server;
using Nucleus.Managers.Transports;
using Nucleus.Transports;
using FishMMO.Logging;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using FishMMO.Server.Core;
using FishMMO.Shared;
using UnityEngine;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Wraps the Nucleus CoreManager with a clean abstraction for server orchestration.
	/// </summary>
	public class NucleusNetworkWrapper : INetworkManagerWrapper, IDisposable
	{
		private readonly IServerConfiguration config;
		private readonly MonoBehaviour coroutineHost;
		/// <summary>The transport manager of each CoreManager the server runs: one, or one a lane (<see cref="NetworkLanes"/>).</summary>
		private readonly List<UnityTransportManager> unityTransportManagers = new List<UnityTransportManager>();
		private Coroutine awaitingConnectionCoroutine;

		/* Transport settings, held until the server starts: the QUIC transport is built when the transport manager starts, so
		 * there is nothing to configure before then. */
		private string bindAddress = string.Empty;
		private ushort port = 7777;
		private int maximumClients = 100;
		private string certificatePath = string.Empty;
		private string certificatePassword = string.Empty;
		private string[] allowedOrigins = Array.Empty<string>();

		/// <summary>The set <see cref="TryGetSceneConnections"/> fills and hands out.</summary>
		private readonly HashSet<Connection> sceneConnections = new HashSet<Connection>();

		/// <summary>
		/// Gets the Nucleus CoreManager. On a scene server split into lanes (<see cref="NetworkLanes"/>) this is the first
		/// lane's, which carries the game's schedules; a character, a connection or a scene has its own lane's.
		/// </summary>
		public CoreManager NetworkManager { get; private set; }

		/// <inheritdoc/>
		public IServerAuthenticator Authenticator { get; private set; }

		/// <summary>
		/// Initializes a new instance of the <see cref="NucleusNetworkWrapper"/> class.
		/// </summary>
		/// <param name="unityCoreManager">The scene's Nucleus manager.</param>
		/// <param name="config">The server configuration provider.</param>
		/// <param name="coroutineHost">MonoBehaviour to host coroutines (usually the Server MonoBehaviour).</param>
		public NucleusNetworkWrapper(UnityCoreManager unityCoreManager, IServerConfiguration config, MonoBehaviour coroutineHost)
		{
			if (unityCoreManager == null)
			{
				throw new ArgumentNullException(nameof(unityCoreManager));
			}
			NetworkManager = unityCoreManager.CoreManager ?? throw new ArgumentException("The UnityCoreManager has no CoreManager.", nameof(unityCoreManager));
			if (NetworkLanes.IsSplit)
			{
				foreach (NetworkLanes.Lane lane in NetworkLanes.All)
				{
					unityTransportManagers.Add(lane.UnityCoreManager.GetComponent<UnityTransportManager>());
				}
			}
			else
			{
				unityTransportManagers.Add(unityCoreManager.GetComponent<UnityTransportManager>());
			}
			foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
			{
				NetworkSendSchedule.EnableDefaultGrouping(coreManager, asServer: true);
			}
			this.config = config ?? throw new ArgumentNullException(nameof(config));
			this.coroutineHost = coroutineHost;

			/* The authenticator is a scene component. Nucleus takes it as an IClientAuthenticator (ServerManager.SetAuthenticator),
			 * so the wrapper initializes it and hands it over. */
			BaseServerAuthenticator authenticator = UnityEngine.Object.FindAnyObjectByType<BaseServerAuthenticator>();
			if (authenticator != null)
			{
				Authenticator = authenticator;
				authenticator.InitializeOnce(NetworkManager);
				foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
				{
					coreManager.ServerManager.SetAuthenticator(authenticator);
				}
			}
		}

		/// <summary>
		/// Starts the server, and starts a coroutine to await readiness.
		/// </summary>
		public void StartServer()
		{
			_ = StartServerAsync();
			if (coroutineHost != null)
			{
				awaitingConnectionCoroutine = coroutineHost.StartCoroutine(OnAwaitingConnectionReady());
			}
		}

		/// <summary>
		/// Builds the transport, applies the held settings to it, then starts the server.
		/// </summary>
		private async Task StartServerAsync()
		{
			try
			{
				// Scene ids and prefab identities come from the network content; nothing may start before it is loaded.
				if (!await NetworkContent.LoadAsync())
				{
					Log.Error("NucleusNetworkWrapper", "The server did not start: the network content could not be loaded.");
					return;
				}
				IReadOnlyList<CoreManager> coreManagers = NetworkLanes.Managers(NetworkManager);
				for (int i = 0; i < coreManagers.Count; i++)
				{
					await unityTransportManagers[i].EnsureAddedAsync();
					ConfigureTransport(coreManagers[i], (ushort)(port + i));
					InstallPacketTransform(coreManagers[i]);
				}
				// Last lane first: the first lane's start is what the rest of the server waits for.
				for (int i = coreManagers.Count - 1; i >= 0; i--)
				{
					await unityTransportManagers[i].StartServerAsync();
				}
			}
			catch (Exception exception)
			{
				Log.Error("NucleusNetworkWrapper", $"The server failed to start: {exception}");
			}
		}

		/// <summary>
		/// Stops the server.
		/// </summary>
		public void StopServer()
		{
			if (awaitingConnectionCoroutine != null && coroutineHost != null)
			{
				coroutineHost.StopCoroutine(awaitingConnectionCoroutine);
				awaitingConnectionCoroutine = null;
			}

			// Last lane first, so the first lane's stop, which the rest of the server follows, comes when all are down.
			for (int i = unityTransportManagers.Count - 1; i >= 0; i--)
			{
				if (unityTransportManagers[i] != null)
				{
					unityTransportManagers[i].ShutdownAll();
				}
			}
		}

		public void Dispose()
		{
			if (awaitingConnectionCoroutine != null && coroutineHost != null)
			{
				coroutineHost.StopCoroutine(awaitingConnectionCoroutine);
				awaitingConnectionCoroutine = null;
			}
			if (broadcastBudgetHooked && NetworkManager != null)
			{
				foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
				{
					coreManager.ServerManager.ClientDisconnecting -= BroadcastBudget_OnClientDisconnecting;
				}
				broadcastBudgetHooked = false;
			}
		}

		/// <summary>True once every CoreManager of this server takes connections.</summary>
		private bool IsEveryLaneStarted()
		{
			foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
			{
				if (!coreManager.TransportManager.IsServerStarted)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Coroutine that waits for the server connection to be ready before proceeding.
		/// Waits until the transport manager reports the server started, then completes.
		/// </summary>
		/// <returns>IEnumerator for coroutine.</returns>
		private System.Collections.IEnumerator OnAwaitingConnectionReady()
		{
			float deadline = Time.realtimeSinceStartup + 30f;
			while (!IsEveryLaneStarted() && Time.realtimeSinceStartup < deadline)
				yield return null;
			if (!IsEveryLaneStarted())
				Log.Warning("NucleusNetworkWrapper", "Server failed to start within 30 seconds.");
			awaitingConnectionCoroutine = null;
		}

		/// <summary>
		/// Sets the transport bind address manually.
		/// </summary>
		/// <param name="address">The address to bind the transport to. Empty binds every interface.</param>
		public void SetTransportAddress(string address)
		{
			bindAddress = address ?? string.Empty;
		}

		/// <summary>
		/// Sets the transport port manually.
		/// </summary>
		/// <param name="port">The port number to use for the transport.</param>
		public void SetTransportPort(ushort port)
		{
			this.port = port;
		}

		/// <summary>
		/// Sets the maximum number of clients manually.
		/// </summary>
		/// <param name="clients">The maximum number of clients allowed.</param>
		public void SetMaximumClients(int clients)
		{
			maximumClients = clients;
		}

		/// <summary>
		/// Applies transport configuration values from <see cref="IServerConfiguration"/>.
		/// WebTransport (QUIC/HTTP3) for all platforms, through Nucleus's QUIC transport. Each game server
		/// terminates its own TLS — NGINX forwards raw UDP at Layer 4.
		///
		/// <para>Certificate path defaults by platform (overridable via config). Nucleus's QUIC transport reads a
		/// PKCS #12 file holding the certificate and its private key, so a PEM pair is converted once with
		/// <c>openssl pkcs12 -export -in fullchain.pem -inkey privkey.pem -out fishmmo.pfx</c>:</para>
		/// <list type="table">
		///   <listheader><term>Platform</term><description>Default cert path</description></listheader>
		///   <item><term>Linux</term><description><c>/etc/fishmmo/certs/fishmmo.pfx</c></description></item>
		///   <item><term>Windows</term><description><c>C:\ProgramData\FishMMO\certs\fishmmo.pfx</c></description></item>
		///   <item><term>macOS</term><description><c>/usr/local/share/fishmmo/certs/fishmmo.pfx</c></description></item>
		///   <item><term>Other</term><description><c>certs/fishmmo.pfx</c> (relative to working directory)</description></item>
		/// </list>
		/// When <paramref name="addressOverride"/> or <paramref name="portOverride"/>
		/// are supplied they take precedence over the .cfg file values, allowing the
		/// Server component's Inspector overrides to control the actual transport bind
		/// address and port.
		/// </summary>
		public void ApplyTransportConfiguration(string addressOverride = null, ushort? portOverride = null)
		{
			// Inspector/component overrides take precedence over .cfg file values.
			bindAddress = !string.IsNullOrWhiteSpace(addressOverride) ? addressOverride : config.GetString("Address", "127.0.0.1");
			port = portOverride.HasValue && portOverride.Value > 0 ? portOverride.Value : config.GetUShort("Port", 7777);

			/* ListenPortOffset: the server listens that far above the port clients are given (Port, which it still registers).
			 * MsQuic listens on every interface whatever the bind address, so it cannot share a port number with a UDP proxy
			 * on this machine that holds the public address (NGINX's stream blocks, gen-fishmmo-stream-config.sh with the
			 * same BACKEND_PORT_OFFSET). 0 listens on Port itself. */
			int listenPortOffset = config.GetInt("ListenPortOffset", 0);
			if (listenPortOffset != 0)
			{
				int listenPort = port + listenPortOffset;
				if (listenPort > 0 && listenPort <= ushort.MaxValue)
				{
					port = (ushort)listenPort;
				}
				else
				{
					Log.Error("NucleusNetworkWrapper", $"ListenPortOffset {listenPortOffset} puts port {port} outside 1-65535; listening on {port}.");
				}
			}
			maximumClients = config.GetInt("MaximumClients", 100);

			/* Per-connection inbound budget, in packets a second (ClientLimits.MaximumPacketsPerSecond). The config key keeps
			 * its older name (TransportMaxInboundMessagesPerSecond); the broadcast budget below it (BroadcastMaxMessagesPerSecond)
			 * is the second, per-message line. */
			int inboundPerSecond = config.GetInt("TransportMaxInboundMessagesPerSecond", 200);
			foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
			{
				ClientLimits clientLimits = coreManager.ServerManager.ClientLimits;
				clientLimits.Enabled = inboundPerSecond > 0;
				clientLimits.MaximumPacketsPerSecond = (uint)Math.Max(0, inboundPerSecond);
				coreManager.ServerManager.ClientLimits = clientLimits;
			}

			// Configure allowed origins for browser WebTransport CORS.
			// Empty = allow all (dev); production MUST set this via .cfg.
			string allowedOriginsValue = config.GetString("AllowedOrigins", "");
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
			if (string.IsNullOrEmpty(allowedOriginsValue))
			{
				Log.Warning("NucleusNetworkWrapper",
					"AllowedOrigins is not configured. Browser WebTransport CORS " +
					"validation is DISABLED — any website can open connections to " +
					"this server. Set AllowedOrigins in the server .cfg file to a " +
					"comma-separated list of allowed origins " +
					"(e.g. \"https://play.fishmmo.com\").");
			}
#endif
			allowedOrigins = string.IsNullOrWhiteSpace(allowedOriginsValue)
				? Array.Empty<string>()
				: allowedOriginsValue.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
			for (int i = 0; i < allowedOrigins.Length; i++)
			{
				allowedOrigins[i] = allowedOrigins[i].Trim();
			}

			if (!ResolveCertificate())
				Log.Warning("NucleusNetworkWrapper", "No TLS certificate was loaded; the server makes its own, which only clients pinning its hash accept.");
		}

		/// <summary>
		/// Picks the certificate file and its password: the FISHMMO_CERT_PATH and FISHMMO_CERT_PASSWORD environment variables,
		/// then the .cfg file, then the platform default.
		/// </summary>
		/// <returns>True when a certificate file was found.</returns>
		private bool ResolveCertificate()
		{
			// Environment variables take precedence over config, allowing Docker and CI deployments to inject
			// paths without modifying configuration files.
			string envCertPath = System.Environment.GetEnvironmentVariable("FISHMMO_CERT_PATH");
			string envCertPassword = System.Environment.GetEnvironmentVariable("FISHMMO_CERT_PASSWORD");

			string path;
			string password;
			if (!string.IsNullOrWhiteSpace(envCertPath))
			{
				path = envCertPath;
				password = envCertPassword ?? string.Empty;
			}
			else
			{
#if UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
				string defaultCertPath = "/etc/fishmmo/certs/fishmmo.pfx";
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
				string defaultCertPath = "C:\\ProgramData\\FishMMO\\certs\\fishmmo.pfx";
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
				string defaultCertPath = "/usr/local/share/fishmmo/certs/fishmmo.pfx";
#else
				string defaultCertPath = "certs/fishmmo.pfx";
#endif
				path = config.GetString("CertificatePath", defaultCertPath);
				password = config.GetString("CertificatePassword", string.Empty);
			}

			// Validate the certificate file exists before handing the path to the transport.
			if (!System.IO.File.Exists(path))
			{
				Log.Error("NucleusNetworkWrapper", $"Certificate file not found: {path}.");
				certificatePath = string.Empty;
				certificatePassword = string.Empty;
				return false;
			}

			certificatePath = path;
			certificatePassword = password;
			Log.Debug("NucleusNetworkWrapper", $"WebTransport configured: cert={certificatePath}");
			return true;
		}

		/// <summary>
		/// Installs FishMMO's packet transform before the server listens: packet compression when this build has trained tables
		/// (every peer of a build agrees), and the packet counts the traffic tools read. See <see cref="GamePacketTransform"/>.
		/// </summary>
		private void InstallPacketTransform(CoreManager coreManager)
		{
			GamePacketTransform transform = GamePacketTransform.TryInstall(coreManager.TransportManager, true, out string reason);
			if (transform == null)
			{
				Log.Warning("NucleusNetworkWrapper", $"No packet transform: {reason}. Packets are neither compressed nor counted per connection.");
				return;
			}
			Log.Debug("NucleusNetworkWrapper", transform.Compressing
				? "Packet compression is on (trained tables in this build)."
				: "Packet compression is off (no trained tables in this build); packets are counted only.");
		}

		/// <summary>
		/// Applies the held settings to the transports the transport manager built.
		/// </summary>
		private void ConfigureTransport(CoreManager coreManager, ushort listenPort)
		{
			bool configured = false;
			foreach (Transport transport in coreManager.TransportManager.Transports)
			{
				transport.SetPort(listenPort);
				if (!transport.TrySetBindAddress(bindAddress))
				{
					Log.Warning("NucleusNetworkWrapper", $"The transport refused bind address [{bindAddress}].");
				}
				transport.SetMaximumConnections((uint)Math.Max(0, maximumClients));
				if (transport is Quic quic)
				{
					quic.CertificatePath = certificatePath;
					quic.CertificatePassword = certificatePassword;
					quic.AllowedOrigins = allowedOrigins;
					configured = true;
				}
			}
			if (!configured)
				Log.Warning("NucleusNetworkWrapper", "No QUIC transport on the Nucleus manager; WebTransport is not configured.");
		}

		#region Broadcast budget
		/// <summary>
		/// Per-connection budget over every broadcast registered through this wrapper, applied
		/// before the handler runs.
		/// </summary>
		/// <remarks>
		/// <para>The engine's client limits bound packets per connection, but one packet carries many
		/// messages. The per-system ingress guards bound what each handler will <i>do</i>, but not how
		/// many messages a client can make the server parse and dispatch. This is that missing budget,
		/// and it applies to every transport (the editor's, the tests', a future one).</para>
		/// <para>Tuned well above anything a client legitimately sends: a busy player produces a
		/// few dozen broadcasts a second at most. A connection that keeps sending after its
		/// bucket is empty is kicked, because dropping alone still costs the parse.</para>
		/// </remarks>
		private sealed class BroadcastBucket
		{
			public double Tokens;
			public double LastRefillSeconds;
			public int Overflow;
		}

		private readonly Dictionary<uint, BroadcastBucket> broadcastBuckets = new Dictionary<uint, BroadcastBucket>();
		private readonly Dictionary<Delegate, Delegate> broadcastWrappers = new Dictionary<Delegate, Delegate>();
		private bool broadcastBudgetHooked;
		private int broadcastMaxPerSecond = -1;
		private int broadcastBurst;
		private const int BroadcastOverflowKickThreshold = 200;

		private void EnsureBroadcastBudget()
		{
			if (broadcastMaxPerSecond >= 0)
			{
				return;
			}
			broadcastMaxPerSecond = Math.Max(0, config.GetInt("BroadcastMaxMessagesPerSecond", 100));
			broadcastBurst = Math.Max(1, config.GetInt("BroadcastMessageBurst", 200));

			if (!broadcastBudgetHooked && NetworkManager != null)
			{
				foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
				{
					coreManager.ServerManager.ClientDisconnecting += BroadcastBudget_OnClientDisconnecting;
				}
				broadcastBudgetHooked = true;
			}
		}

		private void BroadcastBudget_OnClientDisconnecting(Connection conn)
		{
			if (conn != null)
			{
				broadcastBuckets.Remove(conn.Key());
			}
		}

		/// <summary>Charges one broadcast to the connection. False means drop it. Main thread only.</summary>
		private bool AdmitBroadcast(Connection conn)
		{
			if (broadcastMaxPerSecond <= 0 || conn == null)
			{
				return true;
			}

			double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
			if (!broadcastBuckets.TryGetValue(conn.Key(), out BroadcastBucket bucket))
			{
				bucket = new BroadcastBucket() { Tokens = broadcastBurst, LastRefillSeconds = now };
				broadcastBuckets[conn.Key()] = bucket;
			}

			double elapsed = now - bucket.LastRefillSeconds;
			if (elapsed > 0.0)
			{
				bucket.Tokens = Math.Min(broadcastBurst, bucket.Tokens + elapsed * broadcastMaxPerSecond);
				bucket.LastRefillSeconds = now;
			}

			if (bucket.Tokens >= 1.0)
			{
				bucket.Tokens -= 1.0;
				bucket.Overflow = 0;
				return true;
			}

			if (++bucket.Overflow >= BroadcastOverflowKickThreshold)
			{
				bucket.Overflow = 0;
				Log.Warning("NucleusNetworkWrapper", $"Connection {conn.Key()} exceeded the broadcast budget ({broadcastMaxPerSecond}/s, burst {broadcastBurst}); kicking.");
				conn.Kick();
			}
			return false;
		}
		#endregion

		/// <summary>
		/// Registers a broadcast handler for the given type.
		/// </summary>
		/// <typeparam name="T">The broadcast type.</typeparam>
		/// <param name="handler">The handler to register.</param>
		public void RegisterBroadcast<T>(Action<Connection, T, Channel> handler) where T : struct, IMessage
		{
			Log.Debug("Broadcast", "Registered " + typeof(T));
			EnsureBroadcastBudget();

			/* Wrapped, so the budget is charged before any handler runs; the wrapper is remembered
			 * so Unregister can hand Nucleus the same delegate instance it registered. */
			MessageManager.MessageReceivedHandler<T> wrapped = (in MessageContext context, T message) =>
			{
				Connection conn = context.SenderConnection;
				if (NetworkLanes.InParallelStep)
				{
					// Sent unreliably and read beside other lanes: handled by the main thread as the step ends.
					HandleLater(conn, message, context.Channel, handler);
					return;
				}
				if (!AdmitBroadcast(conn))
				{
					return;
				}
				handler(conn, message, context.Channel);
			};
			broadcastWrappers[handler] = wrapped;
			foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
			{
				coreManager.MessageManager.RegisterMessageHandler(wrapped);
			}
		}

		private void HandleLater<T>(Connection conn, T message, Channel channel, Action<Connection, T, Channel> handler) where T : struct, IMessage
		{
			NetworkLanes.Defer(() =>
			{
				if (AdmitBroadcast(conn))
				{
					handler(conn, message, channel);
				}
			});
		}

		/// <summary>
		/// Unregisters a broadcast handler for the given type.
		/// </summary>
		/// <typeparam name="T">The broadcast type.</typeparam>
		/// <param name="handler">The handler to unregister.</param>
		public void UnregisterBroadcast<T>(Action<Connection, T, Channel> handler) where T : struct, IMessage
		{
			Log.Debug("Broadcast", "Unregistered " + typeof(T));
			if (broadcastWrappers.TryGetValue(handler, out Delegate wrapped))
			{
				broadcastWrappers.Remove(handler);
				foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
				{
					coreManager.MessageManager.UnregisterMessageHandler((MessageManager.MessageReceivedHandler<T>)wrapped);
				}
			}
		}

		/// <summary>
		/// Subscribes to the local server's connection state changes.
		/// </summary>
		/// <param name="handler">The handler to invoke on connection state changes.</param>
		public void RegisterServerConnectionStateEventHandler(TransportManager.ConnectionStateChangedHandler handler)
		{
			NetworkManager.TransportManager.ConnectionLocalStateChanged += handler;
		}

		/// <summary>
		/// Unsubscribes from the local server's connection state changes.
		/// </summary>
		/// <param name="handler">The handler to unsubscribe from connection state changes.</param>
		public void UnregisterServerConnectionStateEventHandler(TransportManager.ConnectionStateChangedHandler handler)
		{
			NetworkManager.TransportManager.ConnectionLocalStateChanged -= handler;
		}

		/// <summary>
		/// Attaches a login authenticator, assigns server references, and initializes async workers.
		/// </summary>
		/// <param name="server">The server instance providing infrastructure access.</param>
		public void AttachLoginAuthenticator(IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server)
		{
			if (Authenticator != null)
			{
				Authenticator.Server = server;
				Authenticator.InitializeWorkers();
			}
		}

		/// <summary>
		/// Broadcasts a message to a network connection.
		/// </summary>
		/// <typeparam name="T">Type of broadcast struct.</typeparam>
		/// <param name="conn">The network connection.</param>
		/// <param name="broadcast">The broadcast message.</param>
		/// <param name="channel">The channel to use for broadcasting.</param>
		/// <remarks>
		/// A null or unusable connection is a no-op rather than a throw. Server-side characters
		/// are no longer guaranteed to have an owner: a combat-logout body stays spawned and
		/// keeps taking damage, firing the same achievement, quest and status events a played
		/// character does — every one of which would otherwise dereference a null connection
		/// somewhere deep in a gameplay system and abort whatever was in progress.
		/// </remarks>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public void Broadcast<T>(Connection conn, T broadcast, Channel channel = Channel.Reliable) where T : struct, IMessage
		{
			if (conn == null || !conn.IsUsable)
			{
				return;
			}
			conn.SendMessage(channel, broadcast);
		}

		/// <inheritdoc/>
		public void Broadcast<T>(HashSet<Connection> connections, T broadcast, Channel channel = Channel.Reliable) where T : struct, IMessage
		{
			if (connections == null || connections.Count == 0 || NetworkManager == null)
			{
				return;
			}
			if (!NetworkLanes.IsSplit)
			{
				NetworkManager.ServerManager.SendMessage(channel, broadcast, connections);
				return;
			}
			NetworkLanes.SendMessage(channel, broadcast, connections);
		}

		/// <inheritdoc/>
		public bool BroadcastToScene<T>(UnityEngine.SceneManagement.Scene scene, T broadcast, Channel channel = Channel.Reliable) where T : struct, IMessage
		{
			if (NetworkManager == null || !NetworkScenes.TryGetSceneHandle(scene, out uint sceneHandle))
			{
				return false;
			}
			NetworkLanes.ManagerOf(scene, NetworkManager).ServerManager.SendMessageToScene(channel, broadcast, sceneHandle);
			return true;
		}

		/// <inheritdoc/>
		public bool TryGetSceneConnections(UnityEngine.SceneManagement.Scene scene, out HashSet<Connection> connections)
		{
			connections = null;
			if (NetworkManager == null || !NetworkScenes.TryGetSceneHandle(scene, out uint sceneHandle))
			{
				return false;
			}
			sceneConnections.Clear();
			foreach (Connection connection in NetworkLanes.ManagerOf(scene, NetworkManager).TransportManager.ActiveConnections)
			{
				if (connection.IsSceneLoaded(sceneHandle))
				{
					sceneConnections.Add(connection);
				}
			}
			if (sceneConnections.Count == 0)
			{
				return false;
			}
			connections = sceneConnections;
			return true;
		}
	}
}
