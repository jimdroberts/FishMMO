// Nullable annotations without null-state analysis. The authentication path annotates the
// references that are legitimately absent — an unestablished session, a challenge that never
// arrived — and Unity compiles this assembly with the nullable context off, so every one of those
// annotations raised CS8632. `annotations` alone enables them without switching on flow analysis,
// which would bury real warnings under hundreds more for code never written against it.
#nullable enable annotations

using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Messages;
using Nucleus.Managers.Server;
using Nucleus.Managers.Transports;
using Nucleus.Transports;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FishMMO.Server.Core;
using FishMMO.Server.Core.Collections;
using FishMMO.Auth.Core;
using FishMMO.Auth.Implementation;
using FishMMO.Server.Core.LoginServer;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Shared;
using FishMMO.Logging;
using UnityEngine;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Abstract base MonoBehaviour authenticator that routes Nucleus transport callbacks
	/// to an engine-independent <see cref="BaseAuthenticatorCore{TConnection}"/> instance.
	/// All handshake, TTL, rate-limit, and worker logic lives in the core; this class
	/// bridges Nucleus lifecycle events (broadcasts, connection state) to the core.
	/// </summary>
	public abstract class BaseServerAuthenticator : MonoBehaviour, IServerAuthenticator, IClientAuthenticator
	{
		/// <summary>
		/// Maximum number of queued main-thread actions processed per Update tick.
		/// </summary>
		[UnityEngine.SerializeField]
		private int maxMainThreadActionsPerUpdate = 100;

		/// <summary>
		/// Per-key rate limiter for incoming <see cref="ClientHandshake"/> broadcasts.
		/// Limits to 10 handshakes per second per key (real IP when available, otherwise
		/// transport address or ClientId). Prevents CPU exhaustion from HMAC-SHA256
		/// verification of forged connection tokens before the handshake enters the
		/// core's capacity-limited SRP channels.
		/// </summary>
		/// <remarks>
		/// This limiter, the revocation and token-mint limiters and the real-IP caches are timed on
		/// <see cref="MonotonicClock"/>, through the trackers' monotonic overloads, and every caller of
		/// each uses that clock alone. Each is a duration, and on <c>DateTime.UtcNow</c> a host clock
		/// stepped back kept every key inside its window (and every cached IP fresh) for the size of
		/// the step, while a step forward released them all at once.
		/// </remarks>
		private readonly ExpiringKeyTracker<string> handshakeRateLimiter = new ExpiringKeyTracker<string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>Minimum interval between accepted handshakes per rate-limit key (100ms = 10/sec).</summary>
		private static readonly TimeSpan HandshakeRateLimitInterval = TimeSpan.FromMilliseconds(100);

		/// <summary>
		/// Per-IP rate limiter for token revocation broadcasts. Prevents unauthenticated
		/// clients from triggering DB queries at high frequency (DoS vector).
		/// Limits to 1 revocation attempt per 5 seconds per IP.
		/// </summary>
		private readonly ExpiringKeyTracker<string> revokeRateLimiter = new ExpiringKeyTracker<string>(StringComparer.OrdinalIgnoreCase);

		private static readonly TimeSpan RevokeRateLimitDuration = TimeSpan.FromSeconds(5);

		/// <summary>
		/// Global secondary rate limiter for revocation, keyed by the string "global".
		/// Acts as a safety net when the per-IP limiter falls back to conn:{clientId}
		/// (e.g. behind an L4 proxy where real IP lookup fails).  Without this global
		/// cap, an attacker could open many connections and send one revoke per connection
		/// per 5 seconds — bounded by total connection slots.  This global limiter caps
		/// total revocations at 10/second regardless of connection count.
		/// </summary>
		private readonly ExpiringKeyTracker<string> revokeGlobalRateLimiter = new ExpiringKeyTracker<string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>
		/// Per-connection debounce for <see cref="RequestConnectionTokenBroadcast"/>.
		/// </summary>
		/// <remarks>
		/// Minting is an HMAC, two Base64 encodes and a reliable reply, and a client hops at most
		/// once every few seconds — so a connection asking more often than once a second is
		/// either broken or hostile, and either way the extra requests are dropped rather than
		/// served. Keyed by client id, cleared on disconnect with the handshake limiter.
		/// </remarks>
		private readonly ExpiringKeyTracker<uint> tokenMintRateLimiter = new ExpiringKeyTracker<uint>();

		private static readonly TimeSpan TokenMintRateLimitDuration = TimeSpan.FromSeconds(1);

		private static readonly TimeSpan RevokeGlobalRateLimitDuration = TimeSpan.FromMilliseconds(100);

		/// <summary>
		/// Maximum time a newly-connected client has to send a valid <see cref="ClientHandshake"/>
		/// before being disconnected. Prevents slot exhaustion from silent connections
		/// (clients that open a QUIC connection but never authenticate). Default 15 seconds.
		/// Configurable via the Unity Inspector.
		/// </summary>
		/// <remarks>
		/// It bounds the handshake and nothing after it. The window ends when the core completes
		/// the key agreement (<see cref="BaseAuthenticatorCore{TConnection}.OnHandshakeReceived"/>
		/// returns true), and from then the core's pending-authentication limits apply: a
		/// progress TTL for machine work, and <c>TwoFactorWindowSeconds</c> for a player at the
		/// two-factor prompt. It used to run until authentication, so it silently bounded the whole
		/// sign-in — and a player who took more than about fifteen seconds from connecting to
		/// typing their authenticator code was disconnected.
		/// </remarks>
		[UnityEngine.SerializeField]
		private float authHandshakeTimeoutSeconds = 15f;

		/// <summary>
		/// Thread-safe map of ClientId → monotonic time (seconds) when the connection's handshake
		/// window opened. Used by the timeout sweep in <see cref="SweepAuthTimeouts"/> to disconnect
		/// clients that connect but never complete a <see cref="ClientHandshake"/>.
		/// Entries are added in <see cref="OnClientConnecting"/> and removed when the
		/// handshake completes (<see cref="EndHandshakeWindow"/>), on
		/// <see cref="ServerManager.ClientDisconnecting"/>, or on successful authentication
		/// (<see cref="OnAuthentication"/>).
		/// </summary>
		/// <remarks>
		/// Times are <see cref="MonotonicClock"/> seconds: the timeout is a local duration, and on
		/// the wall clock a step forward timed out every connection mid-handshake at once.
		/// </remarks>
		private protected readonly ConcurrentDictionary<uint, double> connectionStartTimes = new ConcurrentDictionary<uint, double>();

		/// <summary>
		/// Handshake deadlines in the order they fall due: one (ClientId, start) pair per start or
		/// restart recorded in <see cref="connectionStartTimes"/>. Main thread only.
		/// </summary>
		/// <remarks>
		/// Every deadline is its start plus the same timeout, so the order starts are recorded in is
		/// the order they expire in, and <see cref="SweepAuthTimeouts"/> only ever looks at the
		/// head. A pair whose start no longer matches the map — the connection stopped,
		/// authenticated, or was restarted since — is simply dropped when it comes due.
		/// <para>
		/// This replaced a cursor over a <c>ToArray()</c> snapshot of the map, which took every one
		/// of the dictionary's locks and allocated the snapshot on every frame that 32 or fewer
		/// connections were pending — the cursor wrapped to the start each frame — plus a full
		/// snapshot pass every 30 seconds as a backstop for the entries the cursor could miss.
		/// </para>
		/// </remarks>
		private readonly Queue<(uint ClientId, double StartedSeconds)> handshakeDeadlines = new Queue<(uint ClientId, double StartedSeconds)>();

		/// <summary>Most handshake deadlines acted on in one frame; the rest wait at the head.</summary>
		private const int MaxHandshakeDeadlinesPerFrame = 64;

		/// <summary>
		/// Per-connection random nonce, assigned when a remote connection starts and removed
		/// when it stops. Used by <see cref="OnServerClientHandshakeReceivedAsync"/> to
		/// detect connection recycling: if Nucleus reuses a connection Id between two await
		/// points, the nonce will not match, and the handshake is safely aborted rather
		/// than routed to the wrong connection. See BUG 6 in the security audit.
		/// </summary>
		private protected readonly ConcurrentDictionary<uint, string> connectionNonces = new ConcurrentDictionary<uint, string>();


		/// <summary>
		/// Real client IP per ClientId, recovered from a verified connection token.
		/// </summary>
		/// <remarks>
		/// Owned by the authenticator so it exists on every server type. The equivalent
		/// cache on <see cref="IAccountCreationSystemRuntimeData"/> is registered only by
		/// AccountCreationSystem, which is a Login Server system — relying on it alone meant
		/// World and Scene servers, the ones that most need it (they sit behind the same L4
		/// proxy and see 127.0.0.1 for everyone), silently had nowhere to store a recovered
		/// IP and no way to read one back.
		/// <para>
		/// Entries are refreshed on every read, so a connection stays resolvable for as long
		/// as it is active — including a client parked in the login queue.
		/// </para>
		/// </remarks>
		private readonly LastSeenCacheTracker<uint, string> connectionRealIps = new LastSeenCacheTracker<uint, string>();

		/// <summary>How long an unused real-IP entry survives before the auth sweep evicts it.</summary>
		private static readonly TimeSpan ConnectionRealIpTtl = TimeSpan.FromMinutes(30);

		/// <summary>Connections held per verified real IP, because the transport sees only the proxy's address.</summary>
		private readonly ConnectionsPerIpLimiter connectionsPerRealIp = new ConnectionsPerIpLimiter();

		/// <summary>Default for the <c>AuthMaxConnectionsPerIP</c> setting; 0 disables the limit.</summary>
		private const int DefaultMaxConnectionsPerRealIp = 16;

		/// <summary>
		/// Signature of each connection token already redeemed here, mapped to the ClientId
		/// that redeemed it. Makes a token single-use per connection.
		/// </summary>
		/// <remarks>
		/// Connection tokens are stateless bearer tokens: valid to anyone holding them until
		/// they expire. Without this, a token observed once could be presented again from a
		/// different connection for the rest of its lifetime, letting the presenter be
		/// attributed the original client's IP — enough to drain that IP's rate-limit budget
		/// or to launder traffic under someone else's address.
		/// <para>
		/// Keyed on the signature half, which is unique per token. The stored ClientId makes
		/// the check idempotent for the connection that legitimately owns the token, so a
		/// retry on the same connection is never mistaken for an attack; only a *different*
		/// connection presenting the same token is refused.
		/// </para>
		/// </remarks>
		private readonly LastSeenCacheTracker<string, uint> redeemedConnectionTokens = new LastSeenCacheTracker<string, uint>(StringComparer.Ordinal);

		/// <summary>
		/// How long a redeemed token is remembered. Comfortably exceeds the 60-second token
		/// lifetime so an entry always outlives the window in which the token would still
		/// verify — expiry alone rejects it after that.
		/// </summary>
		/// <remarks>
		/// The one cache here that stays on the wall clock, deliberately. Its job is to outlive a
		/// validity window that is itself wall-clock time — the expiry IPFetch writes into the
		/// token, which another process issued — and it can only be sure to if both are measured on
		/// the same clock. Timed on the monotonic clock, a host clock stepped back would let an entry
		/// lapse while the token it guards had become valid again, and the replay it exists to stop
		/// would get through.
		/// </remarks>
		private static readonly TimeSpan RedeemedTokenTtl = TimeSpan.FromMinutes(5);

		/// <summary>Thread-safe queue for marshalling network operations to the main Unity thread.</summary>
		private readonly ConcurrentQueue<Action> mainThreadQueue = new ConcurrentQueue<Action>();

		/// <summary>CancellationTokenSource for async workers. Created in InitializeWorkers, cancelled in ShutdownWorkers.</summary>
		protected CancellationTokenSource workerCts;

		/// <summary>
		/// Token derived from <see cref="workerCts"/> for cooperative cancellation checks
		/// in fire-and-forget async operations. Set during <see cref="InitializeWorkers"/>.
		/// </summary>
		private CancellationToken shutdownToken;

		/// <summary>
		/// Exposed to subclasses so fire-and-forget async operations (e.g. renewal token
		/// issuance) can cooperatively cancel during server shutdown rather than accessing
		/// disposed database handles after <see cref="Server.PerformShutdown"/> completes.
		/// </summary>
		protected CancellationToken ShutdownToken => shutdownToken;

		/// <summary>Cached handler delegate for ClientHandshake broadcast registration/unregistration.</summary>
		private MessageManager.MessageReceivedHandler<ClientHandshake> clientHandshakeHandler;

		/// <summary>The CoreManager for this authenticator, stored by <see cref="InitializeOnce"/>.</summary>
		protected CoreManager NetworkManager { get; private set; }

		/// <summary>The engine-independent authenticator core. Created by <see cref="InitializeCoreInstance"/>.</summary>
		protected abstract BaseAuthenticatorCore<Connection> Core { get; }

		/// <summary>The server instance providing access to AccountManager and other infrastructure.</summary>
		public IServer<INetworkManagerWrapper, Connection, IServerBehaviour> Server { get; set; }

		/// <summary>Event triggered for custom post-authentication logic in server behaviours.</summary>
		public event Action<Connection, bool> OnClientAuthenticationResult;

		/// <summary>
		/// Raised when a remote connection stops, BEFORE this authenticator forgets the connection's account.
		/// </summary>
		/// <remarks>
		/// Server behaviours receive their disconnects here (<see cref="ServerBehaviour.SubscribeToConnectionEvents"/>),
		/// not from <c>ServerManager.ClientDisconnecting</c>. The network wrapper initialises the authenticator with the
		/// CoreManager, long before any behaviour, so its handler was always first on that event: the account
		/// mapping was already gone when the behaviours ran, and every <c>GetAccountNameByConnection</c> in a disconnect
		/// handler came back empty. KickRequestSystem never deleted a kick request, so the pending-kick gate refused
		/// the account as "already online" for the request's full three-minute lifetime after every kick.
		/// Each subscriber runs in its own try/catch: one that throws must not cost the others their cleanup, nor this
		/// authenticator its own.
		/// </remarks>
		public event Action<Connection> ConnectionStopping;

		/// <summary>Raises <see cref="ConnectionStopping"/>, isolating each subscriber.</summary>
		private void RaiseConnectionStopping(Connection conn)
		{
			Action<Connection> handlers = ConnectionStopping;
			if (handlers == null)
			{
				return;
			}
			foreach (Delegate handler in handlers.GetInvocationList())
			{
				try
				{
					((Action<Connection>)handler)(conn);
				}
				catch (Exception ex)
				{
					_ = Log.Error(LogPrefix, $"A disconnect handler ({handler.Method.DeclaringType?.Name}.{handler.Method.Name}) threw for connection {conn.Key()}: {ex}");
				}
			}
		}

		/// <summary>Display name used in log messages. Defaults to the concrete class name.</summary>
		protected virtual string LogPrefix => GetType().Name;

		#region Lifecycle

		/// <inheritdoc/>
		public void InitializeOnce(CoreManager networkManager)
		{
			NetworkManager = networkManager;
			/* Nucleus disconnects a client still unapproved this long after it connected, timed from the
			 * connect and never restarted. Every step before approval is already bounded by FishMMO itself:
			 * the handshake window (authHandshakeTimeoutSeconds, restarted while the client waits in the
			 * login queue), the queue (LoginQueueTimeoutSeconds, at most 3600), the core's progress limit
			 * (15 s, capped at 60 s per phase) and up to five two-factor prompts (AuthTwoFactorWindowSeconds,
			 * at most 600 each). The longest sign-in those allow at their largest settings is under two
			 * hours, so this is only the backstop behind them; the engine's default of 30 seconds would drop
			 * a player at the two-factor prompt or in the login queue. */
			const int engineTimeoutSeconds = 7200;
			this.clientHandshakeHandler = (in MessageContext context, ClientHandshake msg) =>
			{
				if (NetworkLanes.InParallelStep)
				{
					// Read beside other lanes, so sent unreliably: not by our client, which sends all of these reliably.
					return;
				}
				/* Fire-and-forget the async handshake via an async void local function so the
				 * continuation runs on Unity's main thread (SynchronizationContext).
				 * ContinueWith would run on the ThreadPool, making conn.Kick()
				 * and Log calls unsafe.  The try/catch prevents unobserved Task
				 * exceptions from terminating the process (.NET Framework) or
				 * silently hanging the connection (.NET Core). A message handler
				 * takes its context by reference, which an async method cannot, so
				 * the context is read here and the await happens in the local function.
				 *
				 * IMPORTANT: Capture the connection Id BEFORE any await.  The
				 * Connection object may be disconnected and handed to another client
				 * by Nucleus's pool while the async operation is in flight.  After
				 * each await, re-resolve the connection from the transport manager's
				 * active connections via TryResolveConnection.  Never carry
				 * a Connection reference across an await boundary. */
				uint clientId = context.SenderConnection.Key();
				Channel channel = context.Channel;
				ReceiveHandshakeAsync();

				async void ReceiveHandshakeAsync()
				{
					try
					{
						await OnServerClientHandshakeReceivedAsync(clientId, msg, channel);
					}
					catch (Exception ex)
					{
						_ = Log.Error(LogPrefix,
							$"Unhandled exception in handshake for connection " +
							$"{clientId}: {ex.Message}");
						try
						{
							if (TryResolveConnection(clientId, out Connection staleConn))
								staleConn.Kick(0);
						}
						catch { /* best effort */ }
					}
				}
			};
			// One authenticator serves every lane of a split scene server: its records are keyed by NetworkLanes.Key.
			foreach (CoreManager coreManager in NetworkLanes.Managers(networkManager))
			{
				coreManager.ServerManager.AuthenticationTimeoutSeconds = engineTimeoutSeconds;
				coreManager.ServerManager.ClientDisconnecting += ServerManager_OnRemoteConnectionState;
				RegisterHandlers(coreManager);
			}
		}

		/// <summary>Registers this authenticator's message handlers with one CoreManager.</summary>
		private void RegisterHandlers(CoreManager networkManager)
		{
			networkManager.MessageManager.RegisterMessageHandler<ClientHandshake>(this.clientHandshakeHandler);
			// Hop-token requests: authenticated clients only (RequestConnectionTokenBroadcast requires
			// authentication), so the real IP embedded in the token is one this server verified for a
			// client that has already proven who it is.
			networkManager.MessageManager.RegisterMessageHandler<RequestConnectionTokenBroadcast>(OnServerRequestConnectionTokenReceived);
			/* Logout revocation is registered here rather than per-protocol, because it has to
			 * be accepted by whichever server the client happens to be talking to when it logs
			 * out. Only the LoginServer used to handle it, so a player who quit to login from
			 * inside the world sent the revocation to a Scene server that had no handler for
			 * it: the message was silently discarded and the session token stayed valid for the
			 * remainder of its lifetime, on every logout that did not happen on the login
			 * screen.
			 *
			 * RevokeTokenBroadcast does not require authentication, on purpose — the client may send
			 * this after its auth channel has already been torn down. OnServerRevokeTokenBroadcastReceived
			 * still refuses connections that never began the handshake. */
			networkManager.MessageManager.RegisterMessageHandler<RevokeTokenBroadcast>(OnServerRevokeTokenBroadcastReceived);
			RegisterProtocolHandlers(networkManager);
		}

		/// <summary>
		/// Registers protocol-specific broadcast handlers (e.g., SRP or token auth).
		/// Called once for each CoreManager during <see cref="InitializeOnce"/>.
		/// </summary>
		protected abstract void RegisterProtocolHandlers(CoreManager networkManager);

		/// <summary>
		/// Creates the protocol-specific core instance. Called at the start of
		/// <see cref="InitializeWorkers"/> before workers are started.
		/// Subclasses must create and store their typed core reference here.
		/// </summary>
		protected abstract void InitializeCoreInstance();

		/// <summary>
		/// Creates the core instance and starts async workers.
		/// Called after <see cref="Server"/> is assigned.
		/// </summary>
		public void InitializeWorkers()
		{
			ShutdownWorkers();
			InitializeCoreInstance();
			Core.ExpectedGameVersion = MainBootstrapSystem.GameVersion;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
			if (string.IsNullOrEmpty(Core.ExpectedGameVersion))
			{
				_ = Log.Warning(LogPrefix, $"ExpectedGameVersion is null or empty. Client version validation will be disabled in production. " +
					"Set GameVersion in the MainBootstrap prefab to enable version enforcement.");
			}
#endif
			// Validate that the IConnectionTokenKeyService is available in the
			// database service registry. Connection token HMAC keys come SOLELY
			// from the database — no environment variable or .cfg file fallbacks.
			// If the service is not registered, the server will be unable to verify
			// connection tokens from proxy-authenticated clients.
			{
				bool serviceAvailable = Server?.Database?.ServiceRegistry != null &&
					Server.Database.ServiceRegistry.TryGet<IConnectionTokenKeyService>(out _);
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
				if (!serviceAvailable)
				{
					_ = Log.Error(LogPrefix,
						"FATAL: IConnectionTokenKeyService is not registered in the database service registry. " +
						"Clients will be unable to authenticate through the proxy. " +
						"Connection token HMAC keys must come from the database — no environment variable or " +
						".cfg file fallbacks are supported. Ensure the database service assembly is loaded.");
					throw new InvalidOperationException(
						"IConnectionTokenKeyService is not registered. " +
						"The server cannot start without a valid database-backed connection token key service. " +
						"Connection token HMAC keys must come from the database — no environment variable or " +
						".cfg file fallbacks are supported.");
				}
#else
				if (!serviceAvailable)
				{
					_ = Log.Warning(LogPrefix,
						"IConnectionTokenKeyService is not registered in the database service registry. " +
						"Connection token verification will fail — clients connecting through the proxy " +
						"will be rejected. For local testing, ensure clients connect directly " +
						"(not through the HTTP IPFetch flow).");
				}
#endif
			}
			workerCts = new CancellationTokenSource();
			shutdownToken = workerCts.Token;
			Core.InitializeWorkers(workerCts.Token);

			// Start DB-backed connection token key loading and periodic refresh.
			// The initial load populates the key map; the refresh loop polls every 60s.
			// The database is the ONLY source — no env var or .cfg file fallbacks exist.
			_ = LoadConnectionTokenKeysFromDbAsync();
			_ = KeyRefreshLoop(shutdownToken);

		}

		/// <summary>
		/// Shuts down async workers, disposes resources, and drains the main-thread queue.
		/// </summary>
		public virtual void ShutdownWorkers()
		{
			Core?.ShutdownWorkers();
			workerCts?.Cancel();
			workerCts?.Dispose();
			workerCts = null;
			DrainMainThreadQueue(drainAll: true);
		}

		/// <inheritdoc/>
		public abstract IAccountManager<Connection> CreateAccountManager();

		/// <inheritdoc/>
		public virtual bool AreWorkersDrained()
		{
			// Default implementation: workers are drained when the main-thread
			// queue is empty and the core reports no active worker operations.
			return mainThreadQueue.IsEmpty && (Core?.IsWorkerIdle ?? true);
		}

		/// <summary>
		/// Unity OnDestroy callback. Ensures async workers are stopped and network
		/// event handlers are unregistered even if the owning Server does not call
		/// <see cref="ShutdownWorkers"/> (e.g. abnormal teardown).
		/// </summary>
		private void OnDestroy()
		{
			ShutdownWorkers();
			CleanupNetworkHandlers();
		}

		/// <summary>Drains the main-thread queue and calls <see cref="Core"/>.Tick() each frame.</summary>
		private void Update()
		{
			DrainMainThreadQueue(drainAll: false);
			Core?.Tick();
			OnUpdate();
			OnAuthSweep();
			SweepAuthTimeouts();
			SweepExpiredEntries();
			TouchActiveConnectionRealIps();
		}

		/// <summary>Seconds between sweeps for expired entries.</summary>
		private const double ExpirySweepSeconds = 0.25;

		/// <summary>Entries one sweep looks at and removes at most: what a 60 fps server's frames came to over the same time.</summary>
		private const int SweepScan = 1024;
		private const int SweepRemove = 256;

		/// <summary>When the next expiry sweep is due, on <see cref="MonotonicClock"/>.</summary>
		private double nextExpirySweepAt;

		/// <summary>
		/// Takes expired entries out of the rate limiters and address caches, a few times a second. Only memory hangs on it: a
		/// limiter judges an entry by its own time, swept or not.
		/// </summary>
		private void SweepExpiredEntries()
		{
			double nowSeconds = MonotonicClock.NowSeconds;
			if (nowSeconds < nextExpirySweepAt)
			{
				return;
			}
			nextExpirySweepAt = nowSeconds + ExpirySweepSeconds;
			// Sweep expired entries from the handshake rate limiter to prevent
			// unbounded memory growth under sustained handshake traffic. The limiters and the
			// real-IP cache are timed on the monotonic clock; see handshakeRateLimiter.
			handshakeRateLimiter.SweepExpired(nowSeconds, maxScan: SweepScan, maxRemove: SweepRemove);
			tokenMintRateLimiter.SweepExpired(nowSeconds, maxScan: SweepScan, maxRemove: SweepRemove);
			// Same for the revocation limiters. The global one holds a single key, so its
			// sweep is sized accordingly.
			revokeRateLimiter.SweepExpired(nowSeconds, maxScan: SweepScan, maxRemove: SweepRemove);
			revokeGlobalRateLimiter.SweepExpired(nowSeconds, maxScan: 1, maxRemove: 1);
			// Backstop for real-IP entries whose disconnect event never arrived. Entries are
			// touched on every read, so this only reaches genuinely abandoned ones — an
			// active connection, including one sitting in the login queue, is never evicted.
			connectionRealIps.SweepExpired(nowSeconds, ConnectionRealIpTtl, maxScan: SweepScan, maxRemove: SweepRemove);
			// Wall clock on purpose: see redeemedConnectionTokens.
			redeemedConnectionTokens.SweepExpired(DateTime.UtcNow, RedeemedTokenTtl, maxScan: SweepScan, maxRemove: SweepRemove);
		}

		/// <summary>
		/// Refreshes the real-IP entry of every still-connected client.
		/// </summary>
		/// <remarks>
		/// The TTL sweep above is only meant to reclaim entries whose disconnect event was
		/// missed, but nothing reads a queued client's entry: a player parked in the login
		/// queue sends no handshake for as long as the wait lasts, so on a busy launch the
		/// entry could expire underneath them and the re-handshake the queue invites — which
		/// deliberately carries no token — would then be rejected for having no known IP.
		/// Touching live connections here decouples entry lifetime from queue duration
		/// entirely, so an arbitrarily long wait is safe.
		/// </remarks>
		private void TouchActiveConnectionRealIps()
		{
			realIpTouchAccumulator += Time.unscaledDeltaTime;
			if (realIpTouchAccumulator < RealIpTouchIntervalSeconds) return;
			realIpTouchAccumulator = 0f;

			double nowSeconds = MonotonicClock.NowSeconds;
			foreach (Connection client in NetworkLanes.Connections(NetworkManager))
			{
				connectionRealIps.TryGetAndTouch(client.Key(), nowSeconds, out _);
			}
		}

		/// <summary>
		/// Whether this connection is waiting for login-queue admission, and so should be
		/// exempt from the handshake timeout. Only the Login Server has a queue; the default
		/// is false everywhere else.
		/// </summary>
		protected virtual bool IsConnectionAwaitingQueueAdmission(Connection conn) => false;

		/// <summary>Seconds between real-IP refresh passes over the active connections.</summary>
		private const float RealIpTouchIntervalSeconds = 30f;

		/// <summary>Accumulated time since the last real-IP refresh pass.</summary>
		private float realIpTouchAccumulator;

		/// <summary>
		/// Disconnects clients that connected but never sent a valid
		/// <see cref="ClientHandshake"/> within <see cref="authHandshakeTimeoutSeconds"/>.
		/// </summary>
		/// <remarks>
		/// Reads <see cref="handshakeDeadlines"/> from the head and stops at the first deadline not
		/// yet due, so a frame with nothing due costs one comparison and allocates nothing. At most
		/// <see cref="MaxHandshakeDeadlinesPerFrame"/> are acted on per frame; the rest are still
		/// at the head next frame.
		/// </remarks>
		private void SweepAuthTimeouts()
		{
			if (authHandshakeTimeoutSeconds <= 0f || handshakeDeadlines.Count == 0)
				return;

			double now = MonotonicClock.NowSeconds;
			double timeout = authHandshakeTimeoutSeconds;

			for (int processed = 0; processed < MaxHandshakeDeadlinesPerFrame && handshakeDeadlines.Count > 0; processed++)
			{
				(uint clientId, double started) = handshakeDeadlines.Peek();
				if (now - started <= timeout)
					break;

				handshakeDeadlines.Dequeue();

				// Superseded: the connection completed its handshake, stopped or authenticated
				// (entry gone), or its deadline was restarted (a later pair carries the current
				// start).
				if (!connectionStartTimes.TryGetValue(clientId, out double current) || current != started)
					continue;

				NetworkLanes.TryGetConnection(NetworkManager, clientId, out Connection conn);

				// Connection gone without a Stopped event, or authenticated without passing
				// through OnAuthentication: nothing to time out.
				if (conn == null || conn.IsAuthenticated)
				{
					connectionStartTimes.TryRemove(clientId, out _);
					continue;
				}

				// A connection parked in the login queue is deliberately left
				// unauthenticated until the queue admits it, which is indistinguishable
				// here from a client that connected and never handshook. Restart its
				// deadline instead of disconnecting: without this, every client queued for
				// longer than authHandshakeTimeoutSeconds (15s by default) was dropped, so
				// the queue could not hold anyone past that. The queue's answer covers the
				// admission window after it pops the client too, so the next restart lands no
				// earlier than the moment the client was admitted and the full timeout still
				// applies from there.
				if (IsConnectionAwaitingQueueAdmission(conn))
				{
					connectionStartTimes[clientId] = now;
					handshakeDeadlines.Enqueue((clientId, now));
					continue;
				}

				_ = Log.Warning(LogPrefix,
					$"Connection {clientId} timed out waiting for ClientHandshake " +
					$"({now - started:F1}s > {authHandshakeTimeoutSeconds}s). Disconnecting.");
				connectionStartTimes.TryRemove(clientId, out _);
				try { conn.Kick(0); } catch { /* best effort */ }
			}
		}

		/// <summary>Override for subclass-specific per-frame logic (e.g., additional rate-limit sweeps).</summary>
		protected virtual void OnUpdate() { }

		/// <summary>
		/// Override to release subclass-owned per-connection state when a remote connection stops.
		/// Called before the core purges its own auth state for the connection.
		/// </summary>
		/// <param name="conn">The connection that stopped.</param>
		protected virtual void OnConnectionStopped(Connection conn) { }

		/// <summary>
		/// Override for subclass-specific periodic auth state cleanup.
		/// Called every frame; implementations should use bounded scan/remove to stay cheap.
		/// </summary>
		protected virtual void OnAuthSweep() { }


		/// <summary>
		/// Handles an incoming <see cref="RevokeTokenBroadcast"/> from a client that is explicitly
		/// logging out. Hashes the raw token bytes and asks the DB to mark the row revoked. The
		/// broadcast is best-effort and rate-limit-bounded by the connection lifecycle;
		/// invalid or unknown tokens are silently ignored to avoid leaking validity oracles.
		/// </summary>
		internal void OnServerRevokeTokenBroadcastReceived(in MessageContext context, RevokeTokenBroadcast msg)
		{
			if (NetworkLanes.InParallelStep)
			{
				// Read beside other lanes, so sent unreliably: not by our client, which sends all of these reliably.
				return;
			}
			Connection conn = context.SenderConnection;

			// Validate payload bounds up front on the network thread; defer DB work to a Task.
			if (msg.Token == null || msg.Token.Length == 0 || msg.Token.Length > 4096)
			{
				return;
			}

			/* Who may revoke: an authenticated connection (the client revokes its token on
			 * logout, over the connection it is signed in on), or one still signing in — inside
			 * its handshake window, or past the handshake and pending authentication in the
			 * core. RevokeTokenBroadcast does not require authentication, so the
			 * second kind can reach it; anything else must not trigger DB queries.
			 *
			 * The gate used to be connectionStartTimes alone. That map tracks the handshake
			 * window and loses a connection once it authenticates, so every logout's
			 * revocation from a signed-in client was dropped here and the token stayed valid
			 * until it expired — the one case the broadcast exists for. It also loses the
			 * connection when its handshake completes (EndHandshakeWindow), and from then the
			 * core's pending tracking is what says the connection is still signing in. */
			if (!conn.IsAuthenticated && !connectionStartTimes.ContainsKey(conn.Key()) && !(Core?.IsAuthPending(conn) ?? false))
			{
				return;
			}

			// Per-IP rate limiting: prevent unauthenticated clients from triggering DB
			// queries at high frequency (DoS vector). Limit to 1 attempt per 5 seconds.
			// Fallback: when IP is unavailable (connection-IP cache missed), use the
			// connection's ClientId as the rate-limit key to prevent bypass attacks.
			string ip = ResolveRateLimitKey(conn);
			string rateLimitKey = !string.IsNullOrEmpty(ip) ? ip : $"conn:{conn.Key()}";
			if (!revokeRateLimiter.TryBegin(rateLimitKey, MonotonicClock.NowSeconds, RevokeRateLimitDuration))
			{
				_ = Log.Warning(LogPrefix, $"Revoke token rate limited for key {rateLimitKey}.");
				return;
			}

			// Global secondary rate limit: even if the per-IP limiter uses a per-connection
			// fallback key (conn:{clientId}), this global cap prevents an attacker from
			// saturating the DB with revocation queries across many connections.
			// Limits total revocations to 10/sec regardless of connection count.
			if (!revokeGlobalRateLimiter.TryBegin("global", MonotonicClock.NowSeconds, RevokeGlobalRateLimitDuration))
			{
				_ = Log.Warning(LogPrefix, "Revoke token globally rate limited.");
				return;
			}

			// Copy so the handler owns its bytes after we hand off.
			byte[] tokenCopy = new byte[msg.Token.Length];
			Buffer.BlockCopy(msg.Token, 0, tokenCopy, 0, tokenCopy.Length);

			_ = Task.Run(async () =>
			{
				try
				{
					// Check cancellation before any DB work.  If the server is shutting
					// down, bail immediately rather than competing with teardown.
					if (ShutdownToken.IsCancellationRequested)
						return;

					string tokenHash = null;
					try
					{
						tokenHash = TokenService.HashToken(tokenCopy);
					}
					finally
					{
						CryptographicOperationsCompat.ZeroMemory(tokenCopy);
					}

					if (string.IsNullOrEmpty(tokenHash))
					{
						return;
					}

					// Re-check cancellation before accessing Server.Database, which
					// may already be nulled by PerformShutdown during teardown.
					if (ShutdownToken.IsCancellationRequested)
						return;

					if (Server?.Database?.ServiceRegistry == null ||
						!Server.Database.ServiceRegistry.TryGet<IAuthTokenService>(out var svc))
					{
						return;
					}

					// One final cancellation check before the DB call.
					if (ShutdownToken.IsCancellationRequested)
						return;

					try
					{
						var r = await svc.RevokeByHashAsync(tokenHash);
						if (!r.IsSuccess)
						{
							/* LOGGING ORACLE NOTE: We log even "not found" results at Debug level
							 * (not Warning) to avoid creating a side-channel oracle.  An attacker
							 * who can observe the log output (e.g. via a shared logging service or
							 * timing side-channel) could distinguish "token existed and was revoked"
							 * from "token never existed" by the presence/absence of a higher-severity
							 * log line.  Debug-level logging is disabled in production by default,
							 * so the oracle is closed.  If Debug logging is enabled in production,
							 * an observer could exploit this — keep Debug disabled in production. */
							// Treat "not found" as a non-event: an attacker could otherwise probe
							// for valid token hashes by observing log differences.
							//
							// That reasoning covers NotFound (and ValidationError, a malformed
							// hash) only. A timeout or dropped connection happens whatever the
							// token was, so its log line says nothing about the token — and it
							// is the case that matters: the logout's revocation did not land and
							// the token stays usable until it expires. It is logged as the fault
							// it is.
							if (r.ErrorCode == FishMMO.Database.DatabaseErrorCodes.NotFound || r.ErrorCode == FishMMO.Database.DatabaseErrorCodes.ValidationError)
							{
								await Log.Debug(LogPrefix, $"RevokeByHashAsync returned {r.ErrorCode} for client-initiated revoke.");
							}
							else
							{
								await Log.Warning(LogPrefix, $"RevokeByHashAsync DB error for client-initiated revoke: [{r.ErrorCode}] {r.ErrorMessage}. The token remains valid until it expires.");
							}
						}
					}
					catch (Exception ex)
					{
						await Log.Warning(LogPrefix, $"Exception during client-initiated token revoke: {ex.Message}");
					}
				}
				catch (OperationCanceledException)
				{
					/* Server is shutting down — expected, no action needed. */
				}
				catch (Exception ex)
				{
					await Log.Error(LogPrefix, $"Unhandled exception in token revocation task: {ex.Message}");
				}
			}, ShutdownToken);
		}

		#endregion

		#region Main Thread Queue

		/// <summary>
		/// Dequeues and invokes pending main-thread actions. When <paramref name="drainAll"/> is <c>true</c>
		/// all entries are processed (used on shutdown); otherwise at most
		/// <c>maxMainThreadActionsPerUpdate</c> entries are processed per frame.
		/// Logs a back-pressure warning when the queue is not fully drained.
		/// </summary>
		private void DrainMainThreadQueue(bool drainAll)
		{
			int maxActions = drainAll ? int.MaxValue : maxMainThreadActionsPerUpdate;
			for (int i = 0; i < maxActions; i++)
			{
				if (!mainThreadQueue.TryDequeue(out Action action))
					return;
				try
				{
					action.Invoke();
				}
				catch (Exception ex)
				{
					_ = Log.Error(LogPrefix, $"Exception in main-thread auth action: {ex}");
				}
			}
			if (drainAll || mainThreadQueue.IsEmpty)
				return;

			/* Rate-limited: this is true on every frame for as long as the backlog lasts, which
			 * is exactly when the server is busiest, and it used to log a warning on each of
			 * them. One line per interval, carrying how many frames it covers, says the same. */
			backPressureFrames++;
			float nowSeconds = Time.unscaledTime;
			if (nowSeconds >= nextBackPressureWarningTime)
			{
				nextBackPressureWarningTime = nowSeconds + BackPressureWarningIntervalSeconds;
				_ = Log.Warning(LogPrefix, $"Main-thread queue back-pressure: {mainThreadQueue.Count} actions remain after draining {maxMainThreadActionsPerUpdate} " +
					$"({backPressureFrames} frame(s) over the limit since the last report).");
				backPressureFrames = 0;
			}
		}

		/// <summary>Seconds between main-thread back-pressure warnings.</summary>
		private const float BackPressureWarningIntervalSeconds = 5f;

		/// <summary><see cref="Time.unscaledTime"/> before which no further back-pressure warning is logged.</summary>
		private float nextBackPressureWarningTime;

		/// <summary>Frames that ended with a backlog since the last back-pressure warning.</summary>
		private int backPressureFrames;

		/// <summary>Thread-safe enqueue of an action to be executed on the main Unity thread.</summary>
		protected void EnqueueMainThreadAction(Action action) => mainThreadQueue.Enqueue(action);

		/// <summary>
		/// Unregisters broadcast handlers and event subscriptions that were registered
		/// in <see cref="InitializeOnce"/>. Subclasses overriding <see cref="RegisterProtocolHandlers"/>
		/// should override this method to unregister their protocol-specific handlers as well.
		/// Called during <see cref="OnDestroy"/> to prevent handler accumulation if the
		/// authenticator is destroyed and re-initialized.
		/// </summary>
		protected virtual void UnregisterProtocolHandlers(CoreManager networkManager) { }

		/// <summary>
		/// Cleans up all network event handlers and broadcast registrations created
		/// during <see cref="InitializeOnce"/>.
		/// </summary>
		private void CleanupNetworkHandlers()
		{
			if (NetworkManager == null)
				return;

			foreach (CoreManager coreManager in NetworkLanes.Managers(NetworkManager))
			{
				coreManager.ServerManager.ClientDisconnecting -= ServerManager_OnRemoteConnectionState;
				coreManager.MessageManager.UnregisterMessageHandler<ClientHandshake>(this.clientHandshakeHandler);
				coreManager.MessageManager.UnregisterMessageHandler<RevokeTokenBroadcast>(OnServerRevokeTokenBroadcastReceived);
				UnregisterProtocolHandlers(coreManager);
			}
		}

		#endregion

		#region Rate Limit Key Resolution

		/// <summary>
		/// Resolves the real client IP for rate limiting. Requires the IP to have been
		/// recovered from a verified connection token or auth token. Returns null if
		/// the real IP is not yet available — callers MUST disconnect the client.
		/// Never falls back to proxy IP or ClientId.
		/// </summary>
		/// <remarks>
		/// Every game server (Login, World and Scene alike) sits behind the same L4 UDP
		/// proxy and binds to loopback, so conn.RemoteAddress is 127.0.0.1 for every
		/// client on every server type. Falling back to it would put all pre-authentication
		/// clients in one rate-limit bucket; falling back to ClientId would hand each
		/// reconnect a fresh bucket and disable per-IP limiting altogether. The real IP
		/// comes only from the IPFetch-issued connection token.
		/// </remarks>
		protected string? ResolveRateLimitKey(Connection conn)
		{
			if (conn == null) return null;

			string? recoveredIp = ResolveRecoveredIpKey(conn);
			if (!string.IsNullOrEmpty(recoveredIp))
			{
				return recoveredIp;
			}
			return null;
		}

		/// <summary>
		/// Returns the real client IP recovered from a verified connection token, or null
		/// if none has been recorded for this connection.
		/// </summary>
		/// <remarks>
		/// Split out of <see cref="ResolveRateLimitKey"/> because this half consults only
		/// process-local caches, never the transport. That makes it the only part safe to
		/// call once a connection has stopped.
		/// <para>
		/// The authenticator-owned cache is checked first because it is the only one that
		/// exists on World and Scene servers; the account-creation container is consulted
		/// after it so a Login Server entry written by that system is still honoured. Both
		/// reads touch the entry, keeping a live connection resolvable however long it
		/// stays connected.
		/// </para>
		/// </remarks>
		private string? ResolveRecoveredIpKey(Connection conn)
		{
			if (conn == null) return null;

			if (connectionRealIps.TryGetAndTouch(conn.Key(), MonotonicClock.NowSeconds, out string? ownIp))
			{
				return HandshakeService.NormalizeIp(ownIp);
			}
			if (Server?.DataContainerRegistry != null &&
				Server.DataContainerRegistry.TryGet<IAccountCreationSystemRuntimeData>(out var rt) &&
				rt.ConnectionIpCache != null &&
				rt.ConnectionIpCache.TryGetAndTouch(conn.Key(), MonotonicClock.NowSeconds, out string? realIp))
			{
				return HandshakeService.NormalizeIp(realIp);
			}

			return null;
		}

		/// <summary>
		/// Lifetime of a connection token minted by this server for a client's next hop.
		/// Matches the 60s IPFetch issues; the client redeems it immediately.
		/// </summary>
		private const int MintedConnectionTokenTtlSeconds = 60;

		/// <summary>
		/// Mints a connection token for <paramref name="conn"/>'s next hop, binding the real
		/// IP this server already verified for it.
		/// </summary>
		/// <remarks>
		/// Lets the server a client is currently authenticated to hand it a token for the
		/// server it is about to connect to (Login → World, World → Scene). Every game
		/// server sits behind the same L4 UDP proxy, so the next hop needs a token to learn
		/// the client's real IP, and only a party that already knows that IP can issue one.
		/// <para>
		/// The IPFetch-issued token cannot be reused for this: it is spent on the first
		/// handshake and expires after 60 seconds, long before a player finishes character
		/// select. Minting per hop also avoids a second HTTP round-trip to IPFetch and works
		/// no matter how long the client sat in the login queue.
		/// </para>
		/// <para>
		/// Format is byte-identical to IPFetch's (see LoginServerController): payload
		/// <c>realIp|expiryUnix|nonce</c> (<see cref="ConnectionTokenPayload"/>), HMAC-SHA256 over
		/// the payload with the shared key, both halves base64url-encoded. Uses the "shared" key so
		/// the no-keyId verification path resolves it.
		/// </para>
		/// </remarks>
		/// <returns>True when a token was minted; false when the real IP or key is unavailable.</returns>
		protected bool TryMintConnectionToken(Connection conn, out string token)
		{
			token = null;
			if (conn == null) return false;

			// Only an IP this server itself verified may be embedded — never a
			// client-supplied value.
			string? realIp = ResolveRateLimitKey(conn);
			if (string.IsNullOrEmpty(realIp))
			{
				_ = Log.Warning(LogPrefix, $"Cannot mint connection token for {conn.Key()}: real IP unknown.");
				return false;
			}

			// Prefer the "shared" key, which is what IPFetch registers when no keyId is
			// configured and what the no-keyId verification path resolves. When a keyed
			// deployment is in use there is no "shared" entry, so fall back to the single
			// registered key and name it in the payload the way IPFetch would.
			var keyMap = s_dbConnectionTokenKeyMap;
			byte[]? key = null;
			string keyIdPrefix = string.Empty;
			// 32 bytes is the floor IPFetch enforces before it will sign (HMAC-SHA256);
			// apply the same bar here so a weak key cannot slip in through a game server.
			const int MinSigningKeyBytes = 32;
			if (keyMap != null)
			{
				if (!keyMap.TryGetValue("shared", out key) || key == null || key.Length < MinSigningKeyBytes)
				{
					key = null;
					foreach (var pair in keyMap)
					{
						if (pair.Value == null || pair.Value.Length < MinSigningKeyBytes) continue;
						if (key != null) { key = null; break; }   // ambiguous — refuse to guess
						key = pair.Value;
						keyIdPrefix = pair.Key + ":";
					}
				}
			}
			if (key == null)
			{
				_ = Log.Warning(LogPrefix, $"Cannot mint connection token for {conn.Key()}: no usable signing key loaded from the database.");
				return false;
			}

			long expiryUnix = DateTimeOffset.UtcNow.AddSeconds(MintedConnectionTokenTtlSeconds).ToUnixTimeSeconds();
			byte[] payload = Encoding.UTF8.GetBytes(ConnectionTokenPayload(keyIdPrefix, realIp, expiryUnix, NewConnectionTokenNonce()));
			byte[] signature;
			using (var hmac = new HMACSHA256(key))
			{
				signature = hmac.ComputeHash(payload);
			}

			token = $"{ToBase64Url(payload)}.{ToBase64Url(signature)}";
			return true;
		}

		/// <summary>
		/// Serves <see cref="RequestConnectionTokenBroadcast"/>: mints a token for the
		/// requesting client's next hop and returns it.
		/// </summary>
		/// <remarks>
		/// RequestConnectionTokenBroadcast requires authentication, so an unauthenticated peer cannot use this
		/// as an IP oracle or a token faucet. The token binds only the real IP this server
		/// verified for the connection, so a client cannot influence what it contains, and a
		/// stolen token grants nothing beyond what the holder of that IP already has.
		/// </remarks>
		private void OnServerRequestConnectionTokenReceived(in MessageContext context, RequestConnectionTokenBroadcast msg)
		{
			if (NetworkLanes.InParallelStep)
			{
				// Read beside other lanes, so sent unreliably: not by our client, which sends all of these reliably.
				return;
			}
			Connection conn = context.SenderConnection;
			if (conn == null || !conn.IsUsable) return;

			if (!tokenMintRateLimiter.TryBegin(conn.Key(), MonotonicClock.NowSeconds, TokenMintRateLimitDuration))
			{
				// Dropped, not answered: an answer is the cost being limited.
				return;
			}

			if (!TryMintConnectionToken(conn, out string token))
			{
				// Reply with an empty token rather than staying silent: the client is
				// waiting on this before it hops, and a reply lets it fail fast instead of
				// blocking until its own timeout.
				token = string.Empty;
				_ = Log.Warning(LogPrefix,
					$"Hop token mint FAILED for conn={conn.Key()} — sending empty token.");
			}
			else
			{
				/* Debug, not Warning, and without the address.
				 *
				 * This is the healthy path: every Login->World and World->Scene hop mints a
				 * token, so at Warning level a busy server writes one line per hop and buries
				 * the failures this log level exists for — the same mistake the handshake log
				 * above was corrected for. Naming the client's real IP on every hop also puts
				 * per-player addresses into a log tier that is routinely shipped and retained
				 * more widely than debug output, for no diagnostic gain: a mint that succeeded
				 * is not something an operator needs to correlate by address, and the failure
				 * branch above still says which connection could not be served. */
				_ = Log.Debug(LogPrefix,
					$"Hop token minted for conn={conn.Key()} len={token.Length} " +
					$"keys={s_dbConnectionTokenKeyMap?.Count ?? 0}.");
			}

			Server?.NetworkWrapper?.Broadcast(conn, new ConnectionTokenBroadcast()
			{
				ConnectionToken = token,
			}, Channel.Reliable);
		}

		/// <summary>Base64url without padding, matching the IPFetch token encoding.</summary>
		private static string ToBase64Url(byte[] value) =>
			Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

		/// <summary>
		/// A connection token's signed payload: <c>[keyId:]realIp|expiryUnix|nonce</c>. IPFetch builds the same string.
		/// </summary>
		/// <remarks>
		/// The nonce is what makes two tokens differ. Without it a token was a pure function of the IP and the expiry
		/// second, so two clients behind one address (a household, a campus, a carrier NAT) signing in within the same
		/// second were handed the same token; tokens are single-use by signature, so the second was refused as a replay.
		/// </remarks>
		internal static string ConnectionTokenPayload(string keyIdPrefix, string realIp, long expiryUnix, string nonce) =>
			$"{keyIdPrefix}{realIp}|{expiryUnix}|{nonce}";

		/// <summary>A fresh random nonce for <see cref="ConnectionTokenPayload"/> (96 bits, base64url, never contains '|').</summary>
		internal static string NewConnectionTokenNonce()
		{
			byte[] bytes = new byte[12];
			using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
			{
				rng.GetBytes(bytes);
			}
			return ToBase64Url(bytes);
		}

		/// <summary>
		/// Reads the expiry from a token payload whose IP ends at <paramref name="ipEnd"/> (the first '|'). Accepts both
		/// <c>realIp|expiry</c> (tokens issued before the nonce) and <c>realIp|expiry|nonce</c>.
		/// </summary>
		internal static bool TryReadConnectionTokenExpiry(string payload, int ipEnd, out long expiryUnix)
		{
			int start = ipEnd + 1;
			int end = payload.IndexOf('|', start);
			string expiry = end < 0 ? payload.Substring(start) : payload.Substring(start, end - start);
			return long.TryParse(expiry, out expiryUnix);
		}

		/// <summary>
		/// Rate-limit key derived from the transport address, used where that address is the
		/// client's own. Falls back to a per-connection key when the address is loopback
		/// (local development), which is unique per QUIC connection.
		/// </summary>
		private string ResolveTransportRateLimitKey(Connection conn)
		{
			return TransportRateLimitKey(conn.RemoteAddress, conn.Key());
		}

		/// <summary>
		/// The transport half of <see cref="ResolveTransportRateLimitKey"/>: the client's own IP, or a per-connection key
		/// for a loopback or unreadable address.
		/// </summary>
		/// <remarks>
		/// The WebTransport server reports addresses with their port ("127.0.0.1:45185"). Parsed as they came, every one
		/// failed: none read as loopback and every IP normalized to an empty string, so all initial handshakes on a server
		/// shared the one key '' and any two clients starting within <see cref="HandshakeRateLimitInterval"/> of each other
		/// had the second disconnected. An empty key is never returned.
		/// </remarks>
		internal static string TransportRateLimitKey(string address, uint clientId)
		{
			string host = NetHelper.StripPort(address);
			if (!string.IsNullOrEmpty(host) && !NetHelper.IsLoopbackAddress(host))
			{
				string ip = HandshakeService.NormalizeIp(host);
				if (!string.IsNullOrEmpty(ip))
					return ip;
			}
			return $"conn:{clientId}";
		}

		/// <summary>
		/// Resolves the exact key used by the handshake rate limiter for a connection.
		/// Mirrors the fallback chain used by the gate in
		/// <see cref="OnServerClientHandshakeReceivedAsync"/> so the gate and any
		/// targeted clearing (<see cref="ClearHandshakeRateLimit"/>) agree on the key.
		/// </summary>
		private string ResolveHandshakeRateLimitKey(Connection conn)
		{
			string? rateLimitKey = ResolveRateLimitKey(conn);
			if (!string.IsNullOrEmpty(rateLimitKey))
				return rateLimitKey;

			return ResolveTransportRateLimitKey(conn);
		}

		/// <summary>
		/// Clears the handshake rate-limit window for a connection. Called when the
		/// server itself invites a re-handshake on the same connection (login-queue
		/// admission) so the invited retry cannot trip the limiter, and when the
		/// connection stops so a recycled ClientId does not inherit a stale window,
		/// which could otherwise trip the limiter on a perfectly clean connection.
		/// </summary>
		internal void ClearHandshakeRateLimit(Connection conn, bool connectionStopped = false)
		{
			if (conn == null) return;

			if (!connectionStopped)
			{
				/* Live connection: the server is inviting a re-handshake (login-queue
				 * admission), so the window it would be gated by is cleared whatever key it
				 * resolves to. Safe here because the transport still holds its id mapping. */
				handshakeRateLimiter.Remove(ResolveHandshakeRateLimitKey(conn));
			}
			/* On the stopped path only the ClientId key below is cleared.
			 *
			 * An IP-keyed window MUST outlive the connection it was opened by: clearing it on
			 * disconnect would let a client reset its own per-IP handshake budget at will by
			 * disconnecting, so a reconnect flood from one address would walk straight past the
			 * limiter. Only the ClientId key is the connection's own, and only it is recycled. */

			// The resolved key may differ from the key used at gate time: the real IP
			// is only known after connection-token processing, so the initial handshake
			// on a proxied connection (conn.RemoteAddress == loopback) used the ClientId
			// fallback. Remove that explicitly. This is the key that actually matters on
			// a disconnect, because Nucleus recycles connection Ids.
			handshakeRateLimiter.Remove($"conn:{conn.Key()}");
			tokenMintRateLimiter.Remove(conn.Key());
		}

		#endregion

		#region Nucleus Broadcast / Event Routing

		/// <summary>Routes incoming ClientHandshake broadcast to the core handshake handler
		/// and processes the connection token for real-IP recovery.
		/// Accepts <paramref name="clientId"/> rather than a <see cref="Connection"/>
		/// reference because the connection may be disconnected and handed to another client
		/// by Nucleus's pool while this async method is suspended at an await point.</summary>
		internal async Task OnServerClientHandshakeReceivedAsync(uint clientId, ClientHandshake msg, Channel channel)
		{
			// Resolve the connection at entry.  If it's already gone, bail.
			if (!TryResolveConnection(clientId, out var conn))
				return;

			if (conn.IsAuthenticated)
			{
				conn.Kick(0);
				return;
			}

			// Capture the connection-instance nonce NOW, before any await.
			// If the ClientId is recycled while we're suspended, the nonce
			// in the dictionary will not match, and we abort the handshake
			// rather than routing it to the wrong connection.
			connectionNonces.TryGetValue(clientId, out string? capturedNonce);

			// Validate field sizes before forwarding to the core handler.
			// Reject oversized payloads on the network thread before any allocation or crypto work.
			if (msg.PublicKey == null || msg.PublicKey.Length > AuthSizeLimits.MaxPublicKeySize ||
				(msg.Cookie != null && msg.Cookie.Length > AuthSizeLimits.MaxCookieSize) ||
				(msg.ConnectionToken != null && msg.ConnectionToken.Length > AuthSizeLimits.MaxConnectionTokenLength) ||
				(msg.GameVersion != null && msg.GameVersion.Length > AuthSizeLimits.MaxGameVersionLength))
			{
				conn.Kick(0);
				return;
			}

			// ── FIX #3: Validate protocol version range semantics ──
			// MinVersion/MaxVersion are ushort — wire-type safe but never
			// semantically validated before expensive crypto operations
			// (HMAC-SHA256 token verification, ECDH key agreement).
			// Reject invalid ranges here to avoid wasting CPU on
			// connections that will inevitably fail version negotiation.
			// Version 0 is reserved (indicates uninitialized client).
			if (msg.MinVersion == 0 || msg.MaxVersion == 0 || msg.MinVersion > msg.MaxVersion)
			{
				conn.Kick(0);
				return;
			}

			// Rate-limit handshake processing BEFORE the connection token HMAC
			// verification (which is CPU-bound). Without this gate, an attacker
			// can open a single QUIC connection and flood ClientHandshake messages
			// with forged tokens, consuming HMAC-SHA256 cycles without ever reaching
			// the capacity-limited SRP channels deeper in the core.
			//
			// Only the INITIAL cookieless handshake is gated. The cookie echo that
			// answers our own challenge is a natural round trip: on loopback or
			// sub-10ms links it arrives well inside HandshakeRateLimitInterval, and
			// gating both phases under the same per-connection key silently
			// disconnected every low-latency client at exactly this point. The echo
			// carries a cookie that only this server could have issued for this
			// connection; the core rejects a forged echo on the first attempt
			// (disconnecting the connection) and its per-IP Phase-2 burst limiter
			// gates the expensive ECDH work — so the echo needs no transport gate.
			//
			// Uses the resolved real IP when available; falls back to transport
			// address or ClientId for initial connections where IP isn't yet known.
			//
			// IMPORTANT: Never use conn.RemoteAddress as the fallback key when it
			// returns a loopback address (127.0.0.1, ::1). Behind an L4 UDP proxy
			// all connections appear to come from 127.0.0.1, which would make every
			// pre-authentication client share one rate-limit bucket — a single
			// attacker could saturate it and deny service to all legitimate clients.
			// Fall back to ClientId (unique per QUIC connection) instead.
			if (msg.Cookie == null || msg.Cookie.Length == 0)
			{
				string rateLimitKey = ResolveHandshakeRateLimitKey(conn);
				if (!handshakeRateLimiter.TryBegin(rateLimitKey, MonotonicClock.NowSeconds, HandshakeRateLimitInterval))
				{
					// Log the trip — previous builds disconnected here with zero
					// output, which hid every low-latency handshake failure.
					await Log.Warning(LogPrefix, $"Connection {clientId} handshake rate-limited (key '{rateLimitKey}') — disconnecting.");
					if (TryResolveConnection(clientId, out conn))
						conn.Kick(0);
					return;
				}
			}

			// Process connection token for real-IP recovery synchronously.
			// When behind an L4 UDP proxy, conn.RemoteAddress is 127.0.0.1.
			// The token bridges the real IP from the HTTP layer into the QUIC layer.
			// We await resolution because rate limiting requires a verified real IP —
			// falling back to proxy IP or ClientId is not acceptable for DoS protection.
			// Debug, not Warning: this fires on every handshake, including every healthy one.
			// At Warning level a busy login server buries its real warnings under one line per
			// connection attempt, which is what makes the genuine failures below unfindable.
			_ = Log.Debug(LogPrefix,
				$"ClientHandshake conn={clientId} cookie={(msg.Cookie != null && msg.Cookie.Length > 0)} " +
				$"connectionToken={(string.IsNullOrEmpty(msg.ConnectionToken) ? "missing" : $"present len={msg.ConnectionToken.Length}")} " +
				$"keysLoaded={s_dbConnectionTokenKeyMap?.Count ?? 0}.");

			if (!string.IsNullOrEmpty(msg.ConnectionToken))
			{
				try
				{
					if (!await ProcessConnectionTokenAsync(clientId, msg.ConnectionToken))
					{
						_ = Log.Warning(LogPrefix,
							$"Connection {clientId} connection-token verify FAILED (len={msg.ConnectionToken.Length}) — disconnecting before world/login auth.");
						if (TryResolveConnection(clientId, out conn))
							conn.Kick(0);
						return;
					}
				}
				catch (Exception ex)
				{
					await Log.Error(LogPrefix, $"ProcessConnectionTokenAsync threw for connection {clientId}: {ex.Message}");
					if (TryResolveConnection(clientId, out conn))
						conn.Kick(0);
					return;
				}
			}
			else if (ResolveRateLimitKey(conn) == null)
			{
				// No token, and no real IP recovered for this connection yet — the client
				// is not coming through the proxy token path and its IP can never be
				// established. Disconnect immediately.
				//
				// A token is required only for the FIRST handshake on a connection. Two
				// legitimate handshakes deliberately carry no token and must not be
				// rejected here, both identified by the real IP already being cached
				// against this ClientId:
				//   - the cookie echo (handshake phase 2), which answers our own
				//     challenge on the same connection;
				//   - the re-handshake a client performs when the login queue admits it
				//     (see ClientLoginAuthenticator.RetryHandshakeAsync).
				// Rejecting those broke every connection at phase 2, on every server type.
				await Log.Warning(LogPrefix, $"Connection {clientId} rejected: no connection token and no known real IP.");
				if (TryResolveConnection(clientId, out conn))
					conn.Kick(0);
				return;
			}

			// ── Re-resolve connection after await ──────────────────
			// ProcessConnectionTokenAsync yielded at an await.  The
			// connection may have been disconnected (e.g. by the auth
			// timeout sweep) or recycled while we were suspended.
			// Re-resolve from the transport manager's active connections
			// before touching any connection state.
			if (!TryResolveConnection(clientId, out conn))
				return;

			// Nonce guard: ensure the connection wasn't recycled during
			// ProcessConnectionTokenAsync's await.
			if (!IsConnectionNonceValid(clientId, capturedNonce))
				return;

			// ── FIX #4: Re-check IsAuthenticated after await ──────
			// ProcessConnectionTokenAsync (above) and the rate-limit
			// resolution are both async operations that yield.  A
			// second ClientHandshake broadcast on the same connection
			// could have completed authentication between our initial
			// IsAuthenticated guard and this point.  Without this
			// re-check, duplicate handshakes enter the auth pipeline
			// and consume worker-channel capacity.
			if (conn.IsAuthenticated)
			{
				conn.Kick(0);
				return;
			}

			if (Core == null)
			{
				await Log.Warning(LogPrefix, $"Core is null during OnHandshakeReceived for connection {clientId} — handshake discarded. Ensure InitializeWorkers() was called before accepting connections.");
			}
			else if (Core.OnHandshakeReceived(conn, msg.PublicKey, msg.Cookie, msg.ConnectionToken, msg.MinVersion, msg.MaxVersion, msg.GameVersion ?? ""))
			{
				// The handshake is complete and the core now tracks the connection as pending
				// authentication, so its limits take over from the handshake timeout.
				EndHandshakeWindow(clientId);
			}
		}

		/// <summary>
		/// Ends a connection's handshake window: its handshake has completed, so
		/// <see cref="authHandshakeTimeoutSeconds"/> no longer applies to it.
		/// </summary>
		/// <remarks>
		/// Called only when the core reports the handshake complete, which is also the moment the
		/// core starts tracking the connection, so there is no gap in which an unauthenticated
		/// connection is bounded by neither. Removing the map entry is all it takes: its pair in
		/// <see cref="handshakeDeadlines"/> no longer matches when it falls due and is dropped
		/// there, which keeps the queue main-thread only and head-ordered.
		/// </remarks>
		/// <param name="clientId">The connection's client ID.</param>
		private void EndHandshakeWindow(uint clientId)
		{
			connectionStartTimes.TryRemove(clientId, out _);
		}

		/// <summary>
		/// Validates a connection token against the database and stores the real IP
		/// for rate-limiting and logging. Fire-and-forget — does not block the handshake.
		/// Accepts <paramref name="clientId"/> rather than a <see cref="Connection"/>
		/// because the caller may have yielded at an await and the original connection
		/// reference may be stale.
		/// </summary>
		/// <returns>true if the real IP was successfully recovered; false if the client should be disconnected.</returns>
		private async Task<bool> ProcessConnectionTokenAsync(uint clientId, string rawToken)
		{
			CancellationToken ct = shutdownToken;
			if (ct.IsCancellationRequested) return false;

			// Do not require IAccountCreationSystemRuntimeData. That container is
			// registered only by AccountCreationSystem on the Login Server. World/Scene
			// sit behind the same L4 proxy and need this path most — gating on it
			// silently rejected every hop token (handshake saw len=74, HMAC never ran).
			if (Server == null)
				return false;

			// Try stateless HMAC verification (format: payloadB64.sigB64).
			// Uses the database-backed key map — no environment variable or .cfg file fallbacks.
			string? realIp = TryVerifyStatelessConnectionToken(rawToken, out string verifyFail);
			if (realIp != null)
			{
				// Single-use per connection: the signature is authentic, but a bearer token
				// already redeemed by a different connection is being replayed.
				int dotIdx = rawToken.LastIndexOf('.');
				string signature = dotIdx >= 0 ? rawToken.Substring(dotIdx + 1) : rawToken;
				DateTime nowUtc = DateTime.UtcNow;
				if (redeemedConnectionTokens.TryGetAndTouch(signature, nowUtc, out uint redeemedBy) &&
					redeemedBy != clientId)
				{
					await Log.Warning(LogPrefix,
						$"Connection {clientId} presented a connection token already redeemed by " +
						$"connection {redeemedBy} — rejecting replay.");
					return false;
				}

				int maxConnections = Server.Configuration.GetInt("AuthMaxConnectionsPerIP", DefaultMaxConnectionsPerRealIp);
				if (!connectionsPerRealIp.TryAcquire(clientId, HandshakeService.NormalizeIp(realIp), maxConnections))
				{
					await Log.Warning(LogPrefix,
						$"Connection {clientId} refused: {realIp} already holds {maxConnections} connections.");
					return false;
				}

				// The stop event has already run for a connection that went away meanwhile, so nothing else would release this.
				if (!TryResolveConnection(clientId, out _))
				{
					connectionsPerRealIp.Release(clientId);
					return false;
				}

				redeemedConnectionTokens.Upsert(signature, clientId, nowUtc);

				StoreRealIpForConnection(clientId, realIp);
				await Log.Debug(LogPrefix, $"Real IP {realIp} recovered via HMAC token for connection {clientId}.");
				return true;
			}

			// Legacy DB-backed token path removed (IConnectionTokenService deleted
			// when connection tokens migrated to stateless HMAC).
			await Log.Warning(LogPrefix,
				$"Connection {clientId} connection-token rejected: {verifyFail} (len={rawToken.Length}).");
			return false;
		}

		/// <summary>
		/// Resolves a <see cref="Connection"/> from its Id using the transport
		/// manager's active connections.  Returns <c>false</c> if the connection
		/// has been disconnected or the server is not running.
		/// </summary>
		private bool TryResolveConnection(uint clientId, out Connection conn)
		{
			return NetworkLanes.TryGetConnection(NetworkManager, clientId, out conn) && conn != null;
		}

		/// <summary>
		/// Validates that the connection identified by <paramref name="clientId"/> still
		/// has the same instance nonce that was captured before the first await in
		/// <see cref="OnServerClientHandshakeReceivedAsync"/>.  If the nonce does not
		/// match (or is missing), the ClientId was recycled while we were suspended,
		/// and the handshake must be aborted to avoid routing auth data to the wrong
		/// connection.
		/// </summary>
		/// <returns>True if the nonce matches or no nonce was captured (pre-nonce server); false if the connection was recycled.</returns>
		private bool IsConnectionNonceValid(uint clientId, string? capturedNonce)
		{
			if (capturedNonce == null) return true; // Pre-nonce server — no validation possible
			return connectionNonces.TryGetValue(clientId, out string? currentNonce) &&
				   currentNonce == capturedNonce;
		}

		/// <summary>
		/// Thread-safe store for connection token keys loaded from the database.
		/// Populated by <see cref="LoadConnectionTokenKeysFromDbAsync"/> and refreshed
		/// every 60 seconds by <see cref="KeyRefreshLoop"/>.
		/// The database is the ONLY source — no environment variable or .cfg file fallbacks.
		/// </summary>
		private static volatile Dictionary<string, byte[]>? s_dbConnectionTokenKeyMap;
		private static readonly object s_dbConnectionTokenKeyMapLock = new();


		/// <summary>
		/// Loads all active connection token keys from the database into the
		/// <see cref="s_dbConnectionTokenKeyMap"/> static field. Uses the
		/// <see cref="IConnectionTokenKeyService"/> resolved from the server's
		/// database service registry.
		/// This is called once on startup and then periodically by <see cref="KeyRefreshLoop"/>.
		/// The database is the ONLY source — no environment variable or .cfg file fallbacks exist.
		/// If the database is unavailable, connection token verification will fail.
		/// </summary>
		/// <summary>
		/// Whether the loaded key set differs from the one already held.
		/// </summary>
		/// <remarks>
		/// Compares key identifiers only, not the secrets. A rotation issues a new key id, so the
		/// ids are what change; comparing the bytes as well would mean touching secret material on
		/// a timer to answer a question about logging.
		/// </remarks>
		/// <param name="previous">The previously held keys, or null if none were loaded yet.</param>
		/// <param name="current">The keys just loaded.</param>
		private static bool KeySetChanged(Dictionary<string, byte[]>? previous, Dictionary<string, byte[]> current)
		{
			// The first successful load is a change: nothing was held before it.
			if (previous == null)
			{
				return true;
			}

			if (previous.Count != current.Count)
			{
				return true;
			}

			foreach (KeyValuePair<string, byte[]> entry in current)
			{
				if (!previous.ContainsKey(entry.Key))
				{
					return true;
				}
			}

			return false;
		}

		private async Task LoadConnectionTokenKeysFromDbAsync()
		{
			try
			{
				var server = Server;
				if (server?.Database?.ServiceRegistry == null)
				{
					await Log.Debug(LogPrefix, "Database not available yet — skipping connection token key load.");
					return;
				}

				if (!server.Database.ServiceRegistry.TryGet<IConnectionTokenKeyService>(out var service))
				{
					await Log.Error(LogPrefix,
						"CRITICAL: IConnectionTokenKeyService not registered in database service registry. " +
						"Connection token keys must come from the database — no environment variable or " +
						".cfg file fallbacks exist. Ensure the service assembly is loaded.");
					return;
				}

				// Check cancellation before the DB call.
				var ct = shutdownToken;
				if (ct.IsCancellationRequested) return;

				var result = await service.FetchAllActiveAsync(ct);
				if (result.IsSuccess && result.Data != null && result.Data.Length > 0)
				{
					var map = new Dictionary<string, byte[]>(StringComparer.Ordinal);
					foreach (var keyData in result.Data)
					{
						if (keyData.HmacKey != null && keyData.HmacKey.Length >= 32)
						{
							map[keyData.KeyId] = keyData.HmacKey;
						}
						else
						{
							await Log.Warning(LogPrefix,
								$"Skipping connection token key '{keyData.KeyId}' from database: " +
								$"HMAC key is {(keyData.HmacKey == null ? "null" : $"too short ({keyData.HmacKey.Length} bytes)")}.");
						}
					}

					Dictionary<string, byte[]>? previous;
					lock (s_dbConnectionTokenKeyMapLock)
					{
						previous = s_dbConnectionTokenKeyMap;
						s_dbConnectionTokenKeyMap = map;
					}

					/* A refresh that loads the same keys it loaded a minute ago is not news.
					 *
					 * This runs on the periodic loop and reported success at Warning every time, so
					 * three roles produced better than five hundred Warnings in three hours saying
					 * that nothing had changed -- which was most of what the server logs contained.
					 * A level used for the routine case cannot also mean "look at this".
					 *
					 * The event that IS worth seeing is the key set changing, because that is a
					 * rotation and it explains why tokens that verified a moment ago stop doing so.
					 * That keeps a level a reader can act on; the unchanged case drops to Debug. */
					if (KeySetChanged(previous, map))
					{
						await Log.Info(LogPrefix,
							$"Connection token keys changed: now {map.Count} active key(s) " +
							$"(was {(previous == null ? "none loaded" : previous.Count + " key(s)")}).");
					}
					else
					{
						await Log.Debug(LogPrefix, $"Connection token keys unchanged: {map.Count} active key(s).");
					}
				}
				else if (result.IsSuccess)
				{
					// No active keys in DB — clear any stale map so we don't use rotated-out keys.
					lock (s_dbConnectionTokenKeyMapLock)
					{
						s_dbConnectionTokenKeyMap = null;
					}
					await Log.Warning(LogPrefix,
						"Database returned zero active connection token keys. " +
						"No connection token keys are available — token verification will fail.");
				}
				else
				{
					await Log.Warning(LogPrefix,
						$"Failed to fetch connection token keys from database: " +
						$"[{result.ErrorCode}] {result.ErrorMessage}. " +
						"No connection token keys are available — token verification will fail.");
				}
			}
			catch (OperationCanceledException)
			{
				// Shutdown in progress — not actionable.
			}
			catch (Exception ex)
			{
				await Log.Warning(LogPrefix,
					$"Exception loading connection token keys from database: {ex.Message}. " +
					"No connection token keys are available — token verification will fail.");
			}
		}

		/// <summary>
		/// Periodic background loop that refreshes the DB-loaded connection token key map
		/// every 60 seconds. Runs for the lifetime of the server, cooperatively cancelling
		/// via <paramref name="ct"/>.
		/// </summary>
		private async Task KeyRefreshLoop(CancellationToken ct)
		{
			while (!ct.IsCancellationRequested)
			{
				try
				{
					await Task.Delay(TimeSpan.FromSeconds(60), ct);
					await LoadConnectionTokenKeysFromDbAsync();
				}
				catch (OperationCanceledException)
				{
					break;
				}
				catch (Exception ex)
				{
					await Log.Error(LogPrefix,
						$"Unhandled exception in connection token key refresh loop: {ex.Message}");
				}
			}
		}

		/// <summary>
		/// Attempts to verify a stateless HMAC-signed connection token.
		/// Supports format: base64url([keyId:]realIp|expiryUnix[|nonce]).base64url(HMAC-SHA256(key, payload))
		/// The keyId is used to look up the verification key from the database-backed key map.
		/// Returns the real IP on success, null if the token is invalid/expired
		/// or the HMAC key is not available.
		/// </summary>
		private static string? TryVerifyStatelessConnectionToken(string rawToken, out string failReason)
		{
			failReason = "unknown";
			if (string.IsNullOrEmpty(rawToken))
			{
				failReason = "empty token";
				return null;
			}
			int dotIdx = rawToken.LastIndexOf('.');
			if (dotIdx <= 0 || dotIdx >= rawToken.Length - 1)
			{
				failReason = "not payload.sig format";
				return null;
			}

			try
			{
				var payloadB64 = rawToken.Substring(0, dotIdx).Replace('-', '+').Replace('_', '/');
				var sigB64 = rawToken.Substring(dotIdx + 1).Replace('-', '+').Replace('_', '/');
				// Restore Base64 padding
				while (payloadB64.Length % 4 != 0) payloadB64 += "=";
				while (sigB64.Length % 4 != 0) sigB64 += "=";

				var payload = Convert.FromBase64String(payloadB64);
				var expectedSig = Convert.FromBase64String(sigB64);

				var payloadStr = Encoding.UTF8.GetString(payload);
				// The FIRST '|' ends the IP: a payload now carries a nonce after the expiry ("ip|expiry|nonce").
				int pipeIdx = payloadStr.IndexOf('|');
				if (pipeIdx <= 0)
				{
					failReason = "payload missing |expiry";
					return null;
				}

				// Determine token format by checking for a keyId prefix.
				// Format: "keyId:realIp|expiryUnix" - first colon separates
				// keyId from IP (keyId is looked up in the database-backed key map).
				// Safe for IPv6: we only treat the prefix as a keyId if it is
				// actually found in the key map.  This avoids rejecting tokens where an
				// IPv6 address segment happens to be separated by a colon.
				int colonIdx = payloadStr.IndexOf(':');
				bool hasKeyId = false;

				byte[]? hmacKey = null;
				if (colonIdx > 0 && colonIdx < pipeIdx)
				{
					string potentialKeyId = payloadStr.Substring(0, colonIdx);
					// Keys come SOLELY from the database — no environment variable or
					// .cfg file fallbacks.
					var keyMap = s_dbConnectionTokenKeyMap;
					hasKeyId = keyMap != null && keyMap.TryGetValue(potentialKeyId, out hmacKey);
				}
				if (colonIdx > 0 && colonIdx < pipeIdx && !hasKeyId)
				{
					// A colon that is not a registered keyId. This is the normal shape of an
					// IPv6 address in the realIp position ("2001:db8::1|..."), so fall through
					// to the shared key rather than failing: leaving hmacKey null here
					// rejected every IPv6 client's token outright.
					var keyMap = s_dbConnectionTokenKeyMap;
					hmacKey = keyMap != null && keyMap.TryGetValue("shared", out var ipv6Key)
						? ipv6Key : null;
				}
				else if (colonIdx <= 0 || colonIdx >= pipeIdx)
				{
					// No keyId prefix in the payload — use the default shared key.
					// This is the path taken when IpFetchServer.GetConnectionTokenKeyId()
					// returns null/empty and the payload is simply "realIp|expiryUnix".
					//
					// NOTE: IPv6 addresses in the realIp position contain colons that
					// would be caught by the keyId branch above.  The first colon is
					// interpreted as a keyId separator, and when TryGetValue fails
					// (because "2001" is not a registered keyId), hmacKey stays null.
					// For single-region deployments, setting GetConnectionTokenKeyId()
					// to "shared" (non-null) produces "shared:2001:db8::1|..." —
					// unambiguous regardless of IP version.
					var keyMap = s_dbConnectionTokenKeyMap;
					hmacKey = keyMap != null && keyMap.TryGetValue("shared", out var defaultKey)
						? defaultKey : null;
				}

				if (hmacKey == null)
				{
					int keyCount = s_dbConnectionTokenKeyMap?.Count ?? 0;
					failReason = keyCount == 0
						? "no connection-token keys loaded from DB"
						: $"no HMAC key for payload '{payloadStr}' (keys={keyCount})";
					return null;
				}

				using var hmac = new HMACSHA256(hmacKey);
				var computedSig = hmac.ComputeHash(payload);
				if (!CryptographicOperations.FixedTimeEquals(computedSig, expectedSig))
				{
					failReason = $"HMAC mismatch payload='{payloadStr}' keys={s_dbConnectionTokenKeyMap?.Count ?? 0}";
					return null;
				}

				// Extract the real IP from the payload.
				string realIp;
				if (hasKeyId)
				{
					realIp = payloadStr.Substring(colonIdx + 1, pipeIdx - colonIdx - 1);
				}
				else
				{
					realIp = payloadStr.Substring(0, pipeIdx);
				}

				if (!TryReadConnectionTokenExpiry(payloadStr, pipeIdx, out long expiryUnix))
				{
					failReason = "expiry not an integer";
					return null;
				}

				long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
				if (nowUnix > expiryUnix)
				{
					// Logged explicitly: an authentic-but-expired token is the one failure
					// mode that points at clock skew between the issuer and this server
					// rather than at the client. Silent rejection here made a skewed host
					// look like clients simply were not sending tokens.
					_ = Log.Warning("ConnectionToken",
						$"Token signature valid but expired {nowUnix - expiryUnix}s ago. " +
						"If this is widespread, check clock sync between IpFetchServer and the game servers.");
					return null;
				}

				return realIp;
			}
			catch (Exception ex)
			{
				failReason = $"parse exception: {ex.GetType().Name}: {ex.Message}";
				return null;
			}
		}

		/// <summary>
		/// Stores the real client IP for a connection so that rate-limiting and
		/// logging use the actual address instead of the proxy's loopback IP.
		/// </summary>
		internal void StoreRealIpForConnection(uint clientId, string realIp)
		{
			if (string.IsNullOrEmpty(realIp)) return;

			// Authenticator-owned cache: authoritative, and present on every server type.
			double nowSeconds = MonotonicClock.NowSeconds;
			connectionRealIps.Upsert(clientId, realIp, nowSeconds);

			// Mirror into the account-creation container where it exists (Login Server), so
			// its ingress validation keeps seeing the same data as before.
			if (Server?.DataContainerRegistry != null &&
				Server.DataContainerRegistry.TryGet<IAccountCreationSystemRuntimeData>(out var runtimeData))
			{
				runtimeData.ConnectionIpCache?.Upsert(clientId, realIp, nowSeconds);
			}
		}

		/// <summary>
		/// Opens a connecting client's handshake window. Nucleus calls this when the client connects,
		/// before it is approved; the outcome is reported later through <see cref="OnAuthentication"/>.
		/// </summary>
		/// <param name="conn">The connecting client.</param>
		public void OnClientConnecting(Connection conn)
		{
			// Record the connection start time for the authentication timeout sweep.
			// TryAdd is a no-op if the key already exists (defense against duplicate Started events).
			double startedSeconds = MonotonicClock.NowSeconds;
			if (connectionStartTimes.TryAdd(conn.Key(), startedSeconds) && authHandshakeTimeoutSeconds > 0f)
			{
				handshakeDeadlines.Enqueue((conn.Key(), startedSeconds));
			}
			// Generate a random nonce to bind this handshake to this specific
			// connection instance.  If the ClientId is recycled during an await
			// in OnServerClientHandshakeReceivedAsync, the nonce check detects
			// the mismatch and aborts safely.  TryAdd is a no-op on duplicate
			// Started events (same defense as connectionStartTimes).
			connectionNonces.TryAdd(conn.Key(), Guid.NewGuid().ToString("N"));
		}

		/// <summary>Notifies the core when a remote connection stops so transient auth state can be purged.</summary>
		private void ServerManager_OnRemoteConnectionState(Connection conn)
		{
			// The server's behaviours first, while the connection still resolves to its account.
			RaiseConnectionStopping(conn);

			// Clean up the auth timeout tracker and nonce — the connection is
			// gone regardless of whether it authenticated successfully.
			connectionStartTimes.TryRemove(conn.Key(), out _);
			connectionNonces.TryRemove(conn.Key(), out _);
			// Clear the handshake rate-limit window so a recycled ClientId
			// (Nucleus reuses Ids after disconnect) does not inherit a stale
			// 100ms block on its first handshake.
			//
			// connectionStopped confines the clear to the ClientId key, which is the
			// only one this connection owns — see ClearHandshakeRateLimit for why an
			// IP-keyed window has to survive.
			ClearHandshakeRateLimit(conn, connectionStopped: true);
			// Drop the recovered IP so a recycled ClientId cannot inherit the previous
			// occupant's identity (Nucleus reuses Ids after disconnect).
			connectionRealIps.Remove(conn.Key());
			connectionsPerRealIp.Release(conn.Key());

			// Let subclasses drop their own per-connection state before the core
			// tears down the account/encryption entries they may depend on.
			try
			{
				OnConnectionStopped(conn);
			}
			catch (Exception ex)
			{
				_ = Log.Error(LogPrefix, $"OnConnectionStopped threw for connection {conn.Key()}: {ex.Message}");
			}

			Core?.HandleConnectionStopped(conn);
			// Immediately notify the login queue so dead connections
			// don't consume admission ticks for up to 10 seconds.
			if (Server?.BehaviourRegistry != null &&
				Server.BehaviourRegistry.TryGet<LoginServer.LoginQueueSystem>(out var queueSystem))
			{
				// Connection-typed overload: removes the queue entry itself, not just the
				// recently-admitted marker, so positions stay accurate immediately.
				queueSystem.OnClientDisconnected(conn);
			}
		}

		#endregion

		#region Authentication Events

		/// <summary>
		/// Invokes the authentication result event for a connection.
		/// On success, the stale-auth sweep no longer purges this connection.
		/// </summary>
		/// <remarks>
		/// Every core reports its result through here on the main thread, so this is where a
		/// successful connection leaves both pending-authentication trackers: the core's
		/// (<see cref="BaseAuthenticatorCore{TConnection}.EndAuthTracking"/>, which otherwise kept
		/// the slot until its TTL ran out and then logged the connection as recycled) and the
		/// handshake-timeout map. A connection normally left the map when its handshake completed
		/// (<see cref="EndHandshakeWindow"/>); the removal here is the backstop.
		/// <para>
		/// The result is then reported to Nucleus: an approved client is named by its account,
		/// when this server keeps one for it, and a denied client is disconnected.
		/// </para>
		/// </remarks>
		public virtual void OnAuthentication(Connection conn, bool authenticated)
		{
			if (authenticated && conn != null)
			{
				connectionStartTimes.TryRemove(conn.Key(), out _);
				Core?.EndAuthTracking(conn);
			}
			if (authenticated)
			{
				string identity = Server?.AccountManager != null && Server.AccountManager.GetAccountNameByConnection(conn, out string accountName) ? accountName : null;
				conn.CoreManager.ServerManager.ApproveClient(conn, identity);
			}
			else
			{
				(conn?.CoreManager ?? NetworkManager).ServerManager.DenyClient(conn);
			}
		}

		/// <summary>Invokes the client authentication result event for post-authentication logic.</summary>
		protected void InvokeClientAuthenticationResult(Connection conn, bool authenticated)
		{
			OnClientAuthenticationResult?.Invoke(conn, authenticated);
		}

		#endregion

		#region Virtual Login

		/// <summary>
		/// Attempts to complete login authentication. Override in subclasses for
		/// server-type-specific logic (e.g., WorldServer checks player limit).
		/// </summary>
		internal virtual Task<ClientAuthenticationResult> TryLoginAsync(ClientAuthenticationResult result, string username)
		{
			return Task.FromResult(result);
		}

		#endregion
	}
}