using Nucleus.Connections;
using Nucleus.Managers.Core;
using Nucleus.Managers.Server;
using Nucleus.Transports;
using UnityEngine;
using FishMMO.Server.Core;
using FishMMO.Shared;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using FishMMO.Logging;

namespace FishMMO.Server.Implementation
{
	/// <summary>
	/// Base class for all server-side behaviours in the FishMMO server architecture.
	/// Provides registration, initialization, and lifecycle management for server behaviours.
	/// </summary>
	public abstract partial class ServerBehaviour : ScriptableObject, IServerBehaviour<INetworkManagerWrapper, ServerManager, Connection, IServerBehaviour>
	{
		/// <summary>
		/// Indicates whether this behaviour has been initialized.
		/// </summary>
		public bool Initialized { get; private set; }
		/// <summary>
		/// Reference to the server instance associated with this behaviour.
		/// </summary>
		public IServer<INetworkManagerWrapper, Connection, IServerBehaviour> Server { get; private set; }
		/// <summary>
		/// Reference to the server manager instance associated with this behaviour.
		/// </summary>
		public ServerManager ServerManager { get; private set; }

		/// <summary>This behaviour's concrete type name, the tag its logs use. Read once: under IL2CPP every
		/// <c>Type.Name</c> read builds a new string, and the async-work and persistence enqueues read it on every call.</summary>
		protected string TypeName => typeName ??= GetType().Name;

		[NonSerialized]
		private string typeName;

		/// <summary>
		/// Internal initialization logic for this behaviour. Sets server and manager references and calls InitializeOnce.
		/// </summary>
		/// <param name="server">The server instance.</param>
		/// <param name="serverManager">The server manager instance.</param>
		internal ServerComponentInitializationStatus InternalInitializeOnce(IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server, ServerManager serverManager)
		{
			if (Initialized)
			{
				return ServerComponentInitializationStatus.AlreadyInitialized;
			}

			if (server == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServer;
			}

			if (serverManager == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServerManager;
			}

			Server = server;
			ServerManager = serverManager;
			ServerComponentInitializationStatus initializationStatus = InitializeOnce();

			if (initializationStatus == ServerComponentInitializationStatus.Initialized)
			{
				Initialized = true;
			}
			return initializationStatus;
		}

		/// <summary>
		/// Asynchronous initialization entry point used by the server startup chain.
		/// Sets server and manager references, then awaits <see cref="InitializeOnceAsync"/>.
		/// </summary>
		/// <param name="server">The server instance.</param>
		/// <param name="serverManager">The server manager instance.</param>
		/// <param name="cancellationToken">Cancelled when the server shuts down mid-startup.</param>
		internal async Task<ServerComponentInitializationStatus> InternalInitializeOnceAsync(
			IServer<INetworkManagerWrapper, Connection, IServerBehaviour> server,
			ServerManager serverManager,
			CancellationToken cancellationToken)
		{
			if (Initialized)
			{
				return ServerComponentInitializationStatus.AlreadyInitialized;
			}

			if (server == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServer;
			}

			if (serverManager == null)
			{
				return ServerComponentInitializationStatus.FailedToFindServerManager;
			}

			Server = server;
			ServerManager = serverManager;

			// No ConfigureAwait(false): this is started from the Unity main thread, so the
			// continuation is posted back to Unity's SynchronizationContext and resumes on the
			// main thread. That is what makes Unity API access legal after an await here — and
			// it only works because the main thread is never blocked waiting on this task.
			ServerComponentInitializationStatus initializationStatus = await InitializeOnceAsync(cancellationToken);

			if (initializationStatus == ServerComponentInitializationStatus.Initialized)
			{
				Initialized = true;
			}
			return initializationStatus;
		}

		/// <summary>
		/// Called once to initialize the behaviour. Must be implemented by derived classes.
		/// </summary>
		/// <remarks>
		/// Behaviours that need to await I/O (database registration, for example) must override
		/// <see cref="InitializeOnceAsync"/> instead of blocking in here. The Unity main thread
		/// must never block on I/O: it is the thread that drains async continuations, so
		/// blocking it can deadlock startup before the transport ever binds.
		/// </remarks>
		public abstract ServerComponentInitializationStatus InitializeOnce();

		/// <summary>
		/// Asynchronous initialization hook. The default implementation simply runs the
		/// synchronous <see cref="InitializeOnce"/>, so behaviours with no I/O need not change.
		/// </summary>
		/// <param name="cancellationToken">Cancelled when the server shuts down mid-startup.</param>
		/// <returns>The initialization status.</returns>
		/// <remarks>
		/// Overrides are invoked on the Unity main thread. Awaiting without
		/// <c>ConfigureAwait(false)</c> resumes on the main thread, so Unity APIs remain safe to
		/// touch after an await.
		/// </remarks>
		public virtual Task<ServerComponentInitializationStatus> InitializeOnceAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult(InitializeOnce());
		}

		/// <summary>
		/// Called when the behaviour is being deinitialized. Must be implemented by derived classes.
		/// </summary>
		public abstract void OnDeinitialize();

		/// <summary>
		/// Called by the Server's LateUpdate to provide mutable data and perform per-frame logic.
		/// Performs a guard check to ensure the behaviour is initialized and the server reference is valid,
		/// then delegates to <see cref="OnUpdate"/> for subclass-specific logic.
		/// </summary>
		/// <param name="deltaTime">Time elapsed since last frame.</param>
		public void OnLateUpdate(float deltaTime)
		{
			if (!Initialized || Server == null)
			{
				return;
			}
			OnUpdate(deltaTime);
		}

		/// <summary>
		/// Drain the specified main-thread queue for this server behaviour.
		/// </summary>
		protected void DrainMainThreadQueue<TQueue>(int maxActions, bool drainAll)
			where TQueue : class, IMainThreadQueueData
		{
			// About 25 systems ask this every frame, and nearly always there is nothing: leave before the clock is read.
			if (!TryGetContainer<TQueue>(out TQueue queue) || !queue.HasPending)
			{
				return;
			}
			TickPhaseClock.Stamp started = TickPhaseClock.Now();
			MainThreadQueueHelper.Drain<TQueue>(Server, maxActions, drainAll);
			TickPhaseClock.AddSpot(TickPhaseClock.Spot.MainThreadQueue, started);
		}

		/// <summary>
		/// The server's data container of type <typeparamref name="T"/>, remembered between calls. For work done every frame,
		/// main thread only; anywhere else ask <c>Server.DataContainerRegistry</c>.
		/// </summary>
		/// <remarks>
		/// <c>DataContainerRegistry.TryGet</c> is a generic interface method: under IL2CPP every call finds its code through
		/// hash lookups, then looks the type up again, about 0.8 us in all. Every system asks each frame, players or not.
		/// </remarks>
		protected bool TryGetContainer<T>(out T container) where T : class, IRuntimeDataContainer
		{
			return KeptContainers.TryGet(Server?.DataContainerRegistry, out container);
		}

		/// <summary>
		/// Enqueue an action to the specified main-thread queue.
		/// </summary>
		protected bool TryEnqueueMainThread<TQueue>(Action action)
			where TQueue : class, IMainThreadQueueData
		{
			return MainThreadQueueHelper.TryEnqueue<TQueue>(Server, action);
		}

		/// <summary>
		/// Attempts to resolve a database service from the server's database service registry.
		/// Encapsulates the null-check on Server.Database.ServiceRegistry and the TryGet call.
		/// </summary>
		protected bool TryGetDbService<T>(out T service) where T : class
		{
			service = default;
			var registry = Server?.Database?.ServiceRegistry;
			return registry != null && registry.TryGet(out service);
		}

		/// <summary>
		/// Sends a <see cref="ServerBusyBroadcast"/> to the connection, informing the client
		/// that the server cannot process the request right now.
		/// Uses Unreliable channel to avoid amplifying server-side send-queue pressure.
		/// </summary>
		protected void SendServerBusy(Connection conn)
		{
			if (conn == null || !conn.IsUsable)
				return;

			Server?.NetworkWrapper?.Broadcast(conn, new ServerBusyBroadcast(), Channel.Unreliable);
		}

		/// <summary>
		/// Closes <paramref name="conn"/> after telling it why.
		/// </summary>
		/// <remarks>
		/// Use this instead of a plain <c>Connection.Kick()</c> for any disconnect the server
		/// decides on. A plain kick delivers no reason to the client, so it drops the player
		/// back at the login screen with nothing to go on — unable to tell a transient routing
		/// hiccup from a character they will never be able to log in to.
		/// <para>
		/// <c>Kick(notice)</c> is load-bearing: Nucleus sends the notice first and closes the
		/// connection after it, so the notice arrives and the connection is still shut out of
		/// the server just as promptly.
		/// </para>
		/// </remarks>
		/// <param name="conn">Connection to close.</param>
		/// <param name="reason">What to tell the client.</param>
		/// <param name="terminal">
		/// True when reconnecting cannot help, so the client abandons its retry loop instead of
		/// spending it on an outcome that cannot change. See
		/// <see cref="DisconnectNoticeBroadcast.Terminal"/>.
		/// </param>
		protected void DisconnectWithNotice(Connection conn, DisconnectNoticeReason reason, bool terminal = false)
		{
			if (conn == null || !conn.IsUsable)
				return;

			conn.Kick(new DisconnectNoticeBroadcast
			{
				Reason = reason,
				Terminal = terminal,
			});
		}

		/// <summary>
		/// Enqueue a unit of asynchronous work to the centralized AsyncWorker. Returns false when rejected.
		/// Logs warnings using the concrete behaviour name for diagnostics.
		/// </summary>
		protected bool TryEnqueueAsyncWork(Func<Task> work, long entityKey = 0, [CallerMemberName] string callerName = null)
		{
			string tag = TypeName;
			if (Server?.DataContainerRegistry.TryGet<IAsyncWorkerData>(out var asyncWorker) == true)
			{
				if (entityKey != 0)
				{
					if (asyncWorker.Enqueue(work, entityKey, callerName))
						return true;

					Log.Warning(tag, $"{callerName}: Async worker queue rejected work (entityKey={entityKey}).");
					return false;
				}

				if (asyncWorker.Enqueue(work, callerName))
					return true;
				
				Log.Warning(tag, $"{callerName}: Async worker queue rejected work.");
				return false;
			}

			Log.Warning(tag, $"{callerName}: IAsyncWorkerData unavailable; work was not enqueued.");
			return false;
		}

		/// <summary>
		/// Enqueues async work and sends <see cref="ServerBusyBroadcast"/> to the client on failure.
		/// Use this for broadcast handlers where the client expects a response.
		/// </summary>
		/// <param name="work">The async work to enqueue.</param>
		/// <param name="conn">The client connection to notify on failure.</param>
		/// <param name="entityKey">Optional entity key for consistent hashing.</param>
		/// <param name="callerName">Caller name for diagnostics.</param>
		/// <returns>True if the work was enqueued successfully.</returns>
		protected bool TryEnqueueAsyncWork(Func<Task> work, Connection conn, long entityKey = 0, [CallerMemberName] string callerName = null)
		{
			if (TryEnqueueAsyncWork(work, entityKey, callerName))
				return true;

			SendServerBusy(conn);
			return false;
		}

		/// <summary>
		/// Enqueues persistence work through the async worker, which never refuses it for being over
		/// its backpressure threshold. Only when the worker is not running at all does the work run
		/// on the thread pool instead, through a small bounded gate.
		/// <para>
		/// Use this instead of <see cref="TryEnqueueAsyncWork"/> for post-processing persistence
		/// where in-memory state has already been committed and the database write must not be silently dropped.
		/// </para>
		/// </summary>
		/// <remarks>
		/// <para>
		/// The over-threshold path used to be <c>Task.Run</c>, outside the worker's concurrency cap.
		/// During a database stall — exactly when the queue fills — every further write started at
		/// once, the connection pool ran dry, the timeouts filed repair snapshots, and those queued
		/// more writes. It also broke the per-entity FIFO that item writes rely on. Over-threshold work
		/// now waits its turn in the worker like everything else; see
		/// <see cref="IAsyncWorkerData.EnqueueRequired"/>.
		/// </para>
		/// <para>
		/// The remaining fallback — the worker not running, which in practice means teardown — is
		/// bounded by <see cref="PersistenceFallbackGate"/> for the same reason.
		/// </para>
		/// </remarks>
		/// <returns>
		/// <c>true</c> if admitted within the worker's threshold; <c>false</c> if it was admitted over
		/// it or had to use the fallback. Either way the work WILL run: false means "the server is
		/// saturated", which is what callers tell the client.
		/// </returns>
		protected bool EnqueuePersistence(Func<Task> work, long entityKey = 0, [CallerMemberName] string callerName = null)
		{
			if (work == null)
			{
				return true;
			}

			string tag = TypeName;
			if (Server?.DataContainerRegistry.TryGet<IAsyncWorkerData>(out var asyncWorker) == true)
			{
				switch (asyncWorker.EnqueueRequired(work, entityKey, callerName))
				{
					case AsyncWorkAdmission.Admitted:
						return true;
					case AsyncWorkAdmission.AdmittedOverCapacity:
						ReportPersistenceOverflow(tag, callerName);
						return false;
					default:
						// Not running: fall through to the bounded fallback.
						break;
				}
			}

			Log.Warning(tag, $"{callerName}: async worker unavailable; persistence running on the bounded fallback (entityKey={entityKey}).");

			_ = Task.Run(async () =>
			{
				await PersistenceFallbackGate.WaitAsync().ConfigureAwait(false);
				try
				{
					await work();
				}
				catch (Exception ex)
				{
					await Log.Error(tag, $"{callerName}: Direct fallback persistence failed (entityKey={entityKey}): {ex}");
				}
				finally
				{
					PersistenceFallbackGate.Release();
				}
			});

			return false;
		}

		/// <summary>
		/// Most fallback persistence writes running at once, across every behaviour. Small on
		/// purpose: this path exists for teardown, and its only job is not to exhaust the
		/// connection pool that the synchronous shutdown flush needs.
		/// </summary>
		private static readonly SemaphoreSlim PersistenceFallbackGate = new SemaphoreSlim(8, 8);

		/// <summary>Over-threshold admissions since the last overflow line was written.</summary>
		private static int persistenceOverflowSuppressed;

		/// <summary><see cref="System.Diagnostics.Stopwatch"/> timestamp before which no further overflow line is written.</summary>
		private static long persistenceOverflowNextLogTimestamp;

		/// <summary>
		/// Logs that persistence was admitted over the worker's threshold: the first time, then one
		/// counted line per interval. Any thread.
		/// </summary>
		/// <remarks>
		/// A stall admits thousands of these, and a line each would bury the log that explains the
		/// stall. The count is what matters.
		/// </remarks>
		private static void ReportPersistenceOverflow(string tag, string callerName)
		{
			long now = System.Diagnostics.Stopwatch.GetTimestamp();
			long next = Interlocked.Read(ref persistenceOverflowNextLogTimestamp);
			if (now < next ||
				Interlocked.CompareExchange(ref persistenceOverflowNextLogTimestamp, now + (System.Diagnostics.Stopwatch.Frequency * 10), next) != next)
			{
				Interlocked.Increment(ref persistenceOverflowSuppressed);
				return;
			}

			int suppressed = Interlocked.Exchange(ref persistenceOverflowSuppressed, 0);
			Log.Error(tag,
				$"{callerName}: async worker over its threshold — persistence admitted behind the backlog" +
				(suppressed > 0 ? $" ({suppressed} more since the last report)." : "."));
		}

		/// <summary>
		/// Generic helper to attempt acquiring an in-flight slot from a runtime data container.
		/// Caller supplies a lambda that performs the actual add (e.g. runtimeData.InFlightRequests.TryAdd(conn.Id, 0)).
		/// </summary>
		protected bool TryBeginInFlightRequest<TRuntime>(Connection conn, Func<TRuntime, bool> tryAdd)
			where TRuntime : class, FishMMO.Server.Core.IRuntimeDataContainer
		{
			if (conn == null || tryAdd == null)
				return false;

			if (!Server.DataContainerRegistry.TryGet<TRuntime>(out var runtimeData))
				return false;

			try
			{
				return tryAdd(runtimeData);
			}
			catch (Exception ex)
			{
				Log.Error(TypeName, $"TryBeginInFlightRequest exception: {ex.Message}");
				return false;
			}
		}

		/// <summary>
		/// Generic helper to release an in-flight slot from a runtime data container.
		/// Caller supplies an action that performs the remove/cleanup on the runtime data.
		/// </summary>
		protected void EndInFlightRequest<TRuntime>(Connection conn, Action<TRuntime> onEnd)
			where TRuntime : class, FishMMO.Server.Core.IRuntimeDataContainer
		{
			if (conn == null || onEnd == null)
				return;

			if (!Server.DataContainerRegistry.TryGet<TRuntime>(out var runtimeData))
				return;

			try
			{
				onEnd(runtimeData);
			}
			catch (Exception ex)
			{
				Log.Error(TypeName, $"EndInFlightRequest exception: {ex.Message}");
			}
		}

		/// <summary>
		/// Enqueues async work that guarantees an ingress guard is released (via <paramref name="releaseGuard"/>)
		/// when the work completes, even if it throws.
		/// </summary>
		protected bool TryEnqueueGuardedAsyncWork(Func<Task> work, Action<long> releaseGuard, long guardKey, long entityKey = 0, [CallerMemberName] string callerName = null)
		{
			return TryEnqueueAsyncWork(async () =>
			{
				try
				{
					await work();
				}
				finally
				{
					releaseGuard(guardKey);
				}
			}, entityKey, callerName);
		}

		/// <summary>
		/// Called when a remote connection stops. Override in derived classes to perform
		/// per-connection cleanup (e.g. clearing in-flight requests, caches, queue entries).
		/// The connection still resolves to its account here (<c>Server.AccountManager.GetAccountNameByConnection</c>):
		/// the authenticator forgets it only after every behaviour has run.
		/// Systems must call <see cref="SubscribeToConnectionEvents"/> in <see cref="InitializeOnce"/>
		/// and <see cref="UnsubscribeFromConnectionEvents"/> in <see cref="OnDeinitialize"/> to use this.
		/// </summary>
		protected virtual void OnRemoteConnectionStopped(Connection conn) { }

		/// <summary>
		/// Where this behaviour's disconnects come from: the server's authenticator when it is a
		/// <see cref="BaseServerAuthenticator"/>, else null for Nucleus's own event.
		/// </summary>
		private BaseServerAuthenticator connectionEventSource;

		/// <summary>True while <see cref="HandleRemoteConnectionState"/> is subscribed to Nucleus's event (the fallback).</summary>
		private bool subscribedToServerManager;

		/// <summary>
		/// Dispatches disconnects to <see cref="OnRemoteConnectionStopped"/>, before the connection's account is forgotten.
		/// </summary>
		/// <remarks>
		/// Through <see cref="BaseServerAuthenticator.ConnectionStopping"/>, which the authenticator raises ahead of its
		/// own teardown, so <c>Server.AccountManager.GetAccountNameByConnection</c> still answers inside
		/// <see cref="OnRemoteConnectionStopped"/>. Subscribing to the server's disconnect event directly could put a
		/// behaviour after the authenticator, and so after the account was gone. Any other authenticator falls back to
		/// <see cref="ServerManager.ClientDisconnecting"/>.
		/// </remarks>
		protected void SubscribeToConnectionEvents()
		{
			// A ScriptableObject keeps these fields across play sessions when the domain is not reloaded, so start
			// clean rather than trust them: a stale flag would skip the subscription, a stale handler would double it.
			UnsubscribeFromConnectionEvents();
			if (ServerManager == null)
			{
				return;
			}
			if (Server?.NetworkWrapper?.Authenticator is BaseServerAuthenticator authenticator)
			{
				connectionEventSource = authenticator;
				authenticator.ConnectionStopping += HandleConnectionStopping;
			}
			else
			{
				subscribedToServerManager = true;
				foreach (CoreManager coreManager in NetworkLanes.Managers(ServerManager.CoreManager))
				{
					coreManager.ServerManager.ClientDisconnecting += HandleRemoteConnectionState;
				}
			}
		}

		/// <summary>
		/// Unsubscribes from whichever source <see cref="SubscribeToConnectionEvents"/> chose.
		/// </summary>
		protected void UnsubscribeFromConnectionEvents()
		{
			if (connectionEventSource != null)
			{
				connectionEventSource.ConnectionStopping -= HandleConnectionStopping;
				connectionEventSource = null;
			}
			if (subscribedToServerManager)
			{
				subscribedToServerManager = false;
				if (ServerManager != null)
				{
					foreach (CoreManager coreManager in NetworkLanes.Managers(ServerManager.CoreManager))
					{
						coreManager.ServerManager.ClientDisconnecting -= HandleRemoteConnectionState;
					}
				}
			}
		}

		/// <summary>Dispatches the authenticator's <see cref="BaseServerAuthenticator.ConnectionStopping"/> to <see cref="OnRemoteConnectionStopped"/>.</summary>
		private void HandleConnectionStopping(Connection conn)
		{
			if (conn != null)
			{
				OnRemoteConnectionStopped(conn);
			}
		}

		/// <summary>
		/// Handles Nucleus's <see cref="ServerManager.ClientDisconnecting"/> and dispatches the disconnect
		/// to <see cref="OnRemoteConnectionStopped"/>.
		/// </summary>
		private void HandleRemoteConnectionState(Connection conn)
		{
			if (conn != null)
			{
				OnRemoteConnectionStopped(conn);
			}
		}

		/// <summary>
		/// Override this method in derived classes that need per-frame updates.
		/// Guaranteed to run only when the behaviour is initialized and <see cref="Server"/> is non-null.
		/// </summary>
		/// <param name="deltaTime">Time elapsed since last frame.</param>
		protected virtual void OnUpdate(float deltaTime) { }

		/// <summary>
		/// Override in behaviours whose shutdown writes reach into OTHER behaviours. Runs once on server shutdown, for every
		/// initialized behaviour, before any behaviour is deinitialized and before the network server stops, so every
		/// behaviour it calls still holds its <see cref="Server"/> and every character is still spawned.
		/// </summary>
		/// <remarks>
		/// Behaviours are deinitialized in reverse registration order and each clears its references as it goes. A write
		/// made from <see cref="OnDeinitialize"/> through a behaviour registered later therefore found that behaviour
		/// already torn down: the character shutdown save called the inventory system's item flush after the inventory
		/// system had dropped its server, and every item change since the last snapshot was lost.
		/// </remarks>
		protected virtual void OnShutdownFlush() { }

		/// <summary>Runs <see cref="OnShutdownFlush"/> if this behaviour is initialized. Called by the server's shutdown.</summary>
		public void ShutdownFlush()
		{
			if (Initialized && Server != null)
			{
				OnShutdownFlush();
			}
		}

		/// <summary>
		/// Deinitializes this behaviour, calling OnDeinitialize and clearing references.
		/// </summary>
		public void Deinitialize()
		{
			OnDeinitialize();

			Initialized = false;
			Server = null;
			ServerManager = null;
		}
	}
}