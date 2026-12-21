using Nucleus.Connections;
using Nucleus.Integrations.Unity.Systems;
using Nucleus.Transports;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using FishMMO.Database;
using FishMMO.Database.Data;
using FishMMO.Database.Npgsql.Services.Interfaces;
using FishMMO.Server.Core;
using FishMMO.Server.Core.World.SceneServer;
using FishMMO.Shared;
using FishMMO.Auth.Core;
using FishMMO.Shared.Core;
using FishMMO.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FishMMO.Server.Implementation.World.SceneServer
{
	/// <summary>
	/// Character loading and scene-entry logic: authentication, async DB fetch, prefab instantiation, scene validation, and client broadcast handshakes.
	/// </summary>
	public partial class CharacterSystem
	{
		/// <summary>
		/// Minimum seconds between auth-callback character load requests per connection.
		/// Prevents a misbehaving or compromised client from spamming expensive DB load operations.
		/// </summary>
		private const float AuthCallbackCooldownSeconds = 2.0f;

		/// <summary>
		/// Tracks the last auth-callback time per account name for rate limiting.
		/// Keying by account name prevents a single user from bypassing the limit by
		/// opening multiple connections.
		/// Entries are removed when the connection disconnects via OnRemoteConnectionStopped.
		/// </summary>
		/// <remarks>
		/// Every cooldown and deadline in this file is a local duration and is kept in
		/// <see cref="MonotonicClock"/> seconds. On the wall clock a host stepped back held each
		/// cooldown for the size of the step, and one stepped forward fired every handshake and
		/// residency watchdog at once, disconnecting every client still loading.
		/// </remarks>
		private readonly ConcurrentDictionary<string, double> authCallbackLastTimeByAccount =
			new ConcurrentDictionary<string, double>();

		/// <summary>
		/// Tracks the last scene-unload broadcast time per connection Id for rate limiting.
		/// Scene unload is per-connection, not per-account; a separate dictionary from
		/// authCallbackLastTimeByAccount.
		/// </summary>
		private readonly ConcurrentDictionary<uint, double> sceneUnloadLastTimeByClientId =
			new ConcurrentDictionary<uint, double>();

		/// <summary>
		/// Tracks the last validated-scene broadcast time per connection Id for rate limiting.
		/// Prevents a malicious client from spamming <see cref="OnClientValidatedSceneBroadcastReceived"/>,
		/// which triggers expensive character-spawn and mapping operations.
		/// </summary>
		private readonly ConcurrentDictionary<uint, double> validatedSceneLastTimeByClientId =
			new ConcurrentDictionary<uint, double>();

		/// <summary>
		/// Minimum seconds between validated-scene broadcasts per connection.
		/// </summary>
		private const float ValidatedSceneBroadcastCooldownSeconds = 2.0f;

		/// <summary>
		/// Deadline by which a connection in <c>WaitingSceneLoadCharacters</c> must have
		/// completed the scene handshake, keyed by connection Id.
		/// </summary>
		/// <remarks>
		/// Entering <c>WaitingSceneLoadCharacters</c> means the character is already claimed and
		/// recorded in <c>SessionTokens</c>, so the lease refresher keeps the claim alive
		/// indefinitely. The only exits were the client's own
		/// <c>ClientValidatedSceneBroadcast</c> and the connection dropping — so a client that
		/// authenticated and then simply stopped talking (hung, modified, or one whose broadcast
		/// was lost) held its character Online, and therefore unloadable on any server, for as
		/// long as it kept the transport open. This bounds that window.
		/// </remarks>
		private readonly ConcurrentDictionary<uint, double> sceneLoadDeadlines =
			new ConcurrentDictionary<uint, double>();

		/// <summary>
		/// When each connection's scene handshake began, keyed by connection Id. The progress
		/// heartbeat may extend <see cref="sceneLoadDeadlines"/>, but never past this plus
		/// <see cref="sceneLoadMaxSeconds"/>.
		/// </summary>
		private readonly ConcurrentDictionary<uint, double> sceneLoadStarted =
			new ConcurrentDictionary<uint, double>();

		/// <summary>
		/// Seconds a loading client may go without a <see cref="ClientSceneLoadProgressBroadcast"/>
		/// before it is disconnected. Config key <c>SceneLoadStallTimeoutSeconds</c>.
		/// </summary>
		/// <remarks>
		/// This was a fixed 90 s for the whole load, which cut off slow but healthy loads: a web
		/// client on a cold cache downloads the world's content first, and one took 96 s
		///. The deadline now moves with the client's heartbeat, so this only has to
		/// cover the longest gap between heartbeats (sent every few seconds, delayed by a long
		/// frame at worst) and a client too old to send them at all.
		/// </remarks>
		private double sceneLoadStallSeconds = DefaultSceneLoadStallSeconds;

		/// <summary>
		/// Absolute cap on a scene handshake, heartbeats or not. Config key <c>SceneLoadMaxSeconds</c>.
		/// </summary>
		/// <remarks>
		/// Bounds how long any client, including one that sends heartbeats and never finishes, can
		/// hold its character claim. Generous because slow hardware and slow connections are
		/// exactly the players this must not cut off.
		/// </remarks>
		private double sceneLoadMaxSeconds = DefaultSceneLoadMaxSeconds;

		private const int DefaultSceneLoadStallSeconds = 180;
		private const int DefaultSceneLoadMaxSeconds = 900;

		/// <summary>Reads the scene-handshake limits from the server configuration.</summary>
		private void ConfigureSceneLoadTimeouts()
		{
			int stall = Server?.Configuration?.GetInt("SceneLoadStallTimeoutSeconds", DefaultSceneLoadStallSeconds) ?? DefaultSceneLoadStallSeconds;
			int max = Server?.Configuration?.GetInt("SceneLoadMaxSeconds", DefaultSceneLoadMaxSeconds) ?? DefaultSceneLoadMaxSeconds;
			// A stall limit shorter than a few heartbeats would cut off healthy loads.
			sceneLoadStallSeconds = Math.Max(30, stall);
			sceneLoadMaxSeconds = Math.Max(sceneLoadStallSeconds, max);
			Log.Info("CharacterSystem", $"Scene handshake: {sceneLoadStallSeconds:F0}s without progress, {sceneLoadMaxSeconds:F0}s at most.");
		}

		/// <summary>Arms the scene-handshake watchdog for a connection.</summary>
		private void ArmSceneLoadDeadline(uint clientId)
		{
			double now = MonotonicClock.NowSeconds;
			sceneLoadStarted[clientId] = now;
			sceneLoadDeadlines[clientId] = now + sceneLoadStallSeconds;
		}

		/// <summary>Disarms the scene-handshake watchdog for a connection.</summary>
		private void ClearSceneLoadDeadline(uint clientId)
		{
			sceneLoadDeadlines.TryRemove(clientId, out _);
			sceneLoadStarted.TryRemove(clientId, out _);
		}

		/// <summary>
		/// A loading client is still making progress: moves its deadline back, up to the cap.
		/// </summary>
		/// <remarks>
		/// Unrated on purpose. It does a dictionary lookup and can only move the deadline to
		/// now + <see cref="sceneLoadStallSeconds"/>, never past the cap, so a flood gains
		/// nothing; the generic per-connection broadcast budget bounds the traffic itself.
		/// Ignored for a connection with no handshake in progress.
		/// </remarks>
		private void OnClientSceneLoadProgressBroadcastReceived(Connection conn, ClientSceneLoadProgressBroadcast msg, Channel channel)
		{
			if (conn == null || !sceneLoadDeadlines.TryGetValue(conn.Id, out double deadline))
			{
				return;
			}
			double now = MonotonicClock.NowSeconds;
			double started = sceneLoadStarted.TryGetValue(conn.Id, out double s) ? s : now;
			double extended = Math.Min(now + sceneLoadStallSeconds, started + sceneLoadMaxSeconds);
			if (extended > deadline)
			{
				sceneLoadDeadlines.TryUpdate(conn.Id, extended, deadline);
			}
		}

		/// <summary>Interval in seconds between scene-handshake timeout sweeps.</summary>
		private const float SceneLoadTimeoutSweepIntervalSeconds = 10f;

		/// <summary>
		/// Disconnects connections that claimed a character but never completed the scene
		/// handshake, so the claim is released instead of being held for the life of the socket.
		/// </summary>
		private void OnPeriodicSceneLoadTimeoutSweep(float deltaTime)
		{
			if (Server == null || Server.ServerState != ConnectionState.Started || sceneLoadDeadlines.IsEmpty)
			{
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ICharacterMappingData<Connection>>(out var mappingData))
			{
				return;
			}

			double now = MonotonicClock.NowSeconds;

			foreach (var kvp in sceneLoadDeadlines)
			{
				if (now < kvp.Value)
				{
					continue;
				}

				sceneLoadDeadlines.TryRemove(kvp.Key, out _);
				bool hitCap = sceneLoadStarted.TryRemove(kvp.Key, out double started) &&
					now - started >= sceneLoadMaxSeconds - 0.5;

				Connection conn = null;
				if (ServerManager != null)
				{
					ServerManager.CoreManager.TransportManager.TryGetConnection(kvp.Key, out conn);
				}
				if (conn == null || !conn.IsUsable)
				{
					continue;
				}

				// Only act while the connection is still stuck in the waiting state. A
				// recycled connection Id, or one that completed the handshake between the deadline
				// and this sweep, must be left alone.
				if (!mappingData.WaitingSceneLoadCharacters.ContainsKey(conn))
				{
					continue;
				}

				Log.Warning("CharacterSystem", hitCap
					? $"Connection {kvp.Key} was still loading its scene after {sceneLoadMaxSeconds:F0}s (the cap); disconnecting to release its character claim."
					: $"Connection {kvp.Key} made no scene-load progress for {sceneLoadStallSeconds:F0}s; disconnecting to release its character claim.");
				DisconnectWithNotice(conn, DisconnectNoticeReason.SceneHandshakeTimedOut);
			}
		}

		/// <summary>
		/// Deadline by which each authenticated connection must have a character somewhere this
		/// server tracks it, keyed by connection Id.
		/// </summary>
		/// <remarks>
		/// <see cref="sceneLoadDeadlines"/> covers the scene handshake, but it is only armed
		/// once <see cref="InstantiateAndLoadCharacter"/> has put the character into
		/// <c>WaitingSceneLoadCharacters</c> — everything before that point was unwatched. The
		/// load runs on an async worker and hands back through <c>TryEnqueueMainThread</c>,
		/// which is bounded and returns false when saturated; the failure branches then try to
		/// deliver their own disconnect through that same saturated queue. A connection lost
		/// anywhere in that window is authenticated, in no map, and driven by nothing, so it
		/// sits on the scene server behind a loading screen for as long as the transport stays
		/// open.
		/// <para>
		/// This mirrors <c>WorldSceneSystem</c>'s residency watchdog and bounds every such path
		/// at once rather than patching each delivery site: still being here with no character
		/// means the load failed, whatever the cause. Disconnecting hands the client back to its
		/// own reconnect loop, which returns through the world server and is routed again.
		/// </para>
		/// </remarks>
		private readonly ConcurrentDictionary<uint, double> characterResidencyDeadlines =
			new ConcurrentDictionary<uint, double>();

		/// <summary>
		/// How long an authenticated connection may go without a character before it is treated
		/// as a failed load.
		/// </summary>
		/// <remarks>
		/// Must comfortably exceed a cold character load — a claim with up to five retries
		/// followed by fourteen sub-entity fetches in one transaction — so a merely slow
		/// database is never mistaken for a stuck one. It must also stay below
		/// <see cref="sceneLoadDeadlines"/>'s scope so the two watchdogs cannot both
		/// apply to the same connection: this one stops the moment the character is registered,
		/// which is the same moment that one starts.
		/// </remarks>
		private static readonly TimeSpan CharacterResidencyTimeout = TimeSpan.FromSeconds(60);

		/// <summary>Interval in seconds between character-residency sweeps.</summary>
		private const float CharacterResidencySweepIntervalSeconds = 10f;

		/// <summary>
		/// Disconnects connections that authenticated but never ended up with a character on
		/// this server. See <see cref="characterResidencyDeadlines"/>.
		/// </summary>
		private void OnPeriodicCharacterResidencySweep(float deltaTime)
		{
			if (Server == null || Server.ServerState != ConnectionState.Started || characterResidencyDeadlines.IsEmpty)
			{
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ICharacterMappingData<Connection>>(out var mappingData))
			{
				return;
			}

			double now = MonotonicClock.NowSeconds;

			foreach (var kvp in characterResidencyDeadlines)
			{
				Connection conn = null;
				if (ServerManager != null)
				{
					ServerManager.CoreManager.TransportManager.TryGetConnection(kvp.Key, out conn);
				}
				if (conn == null || !conn.IsUsable)
				{
					characterResidencyDeadlines.TryRemove(kvp.Key, out _);
					continue;
				}

				// The load got somewhere: either the character is waiting on its scene handshake
				// (which sceneLoadDeadlines now owns) or it is fully in the world. Either way
				// this watchdog is done with the connection.
				if (mappingData.WaitingSceneLoadCharacters.ContainsKey(conn) ||
					mappingData.ConnectionCharacters.ContainsKey(conn))
				{
					characterResidencyDeadlines.TryRemove(kvp.Key, out _);
					continue;
				}

				if (now < kvp.Value)
				{
					continue;
				}

				characterResidencyDeadlines.TryRemove(kvp.Key, out _);

				Log.Warning("CharacterSystem",
					$"Connection {kvp.Key} authenticated but had no character after {CharacterResidencyTimeout.TotalSeconds:F0}s; " +
					"disconnecting so the client can retry through the world server.");
				// Non-terminal: the client's reconnect loop returns through the world server,
				// which re-routes it — the same recovery every other transient load failure gets.
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
			}
		}

		/// <summary>
		/// Handles client authentication results, loads character data and initiates scene loading.
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="authenticated">True if authentication succeeded.</param>
		private void Authenticator_OnClientAuthenticationResult(Connection conn, bool authenticated)
		{
			double now = MonotonicClock.NowSeconds;

			// Arm the residency backstop before any branch below can return. Every early exit
			// here is supposed to disconnect, but the ones that deliver that disconnect through
			// the main-thread queue can be dropped when it is saturated — which is precisely
			// when this watchdog has to be the thing that ends the connection.
			if (conn != null && conn.IsUsable)
			{
				characterResidencyDeadlines[conn.Id] = now + CharacterResidencyTimeout.TotalSeconds;
			}

			// Resolve account name first so the rate limit can be applied per-account.
			if (!Server.AccountManager.GetAccountNameByConnection(conn, out string accountName))
			{
				DisconnectWithNotice(conn, DisconnectNoticeReason.ProtocolViolation, terminal: true);
				return;
			}

			// Per-account rate limit: prevent repeated auth callbacks from triggering
			// expensive DB load operations in rapid succession. Keying by account name
			// prevents a single user from bypassing the limit by opening multiple connections.
			bool wasCoolingDown = false;
			authCallbackLastTimeByAccount.AddOrUpdate(
				accountName,
				now,
				(_, lastTime) =>
				{
					if (now - lastTime < AuthCallbackCooldownSeconds)
					{
						wasCoolingDown = true;
						return lastTime; // Don't update timestamp if cooling down.
					}
					return now;
				});
			if (wasCoolingDown)
			{
				/* Returning quietly here stranded the client.
				 *
				 * This callback is the ONLY thing that starts a character load, and every
				 * watchdog on this server is armed downstream of it: sceneLoadDeadlines is set
				 * when the character reaches WaitingSceneLoadCharacters, and the transfer
				 * watchdog only covers connections whose character was already handed off. A
				 * connection refused here is therefore authenticated, in no map, and watched by
				 * nothing — it sits on the scene server behind a loading screen until the player
				 * kills the client.
				 *
				 * The limit is still enforced; it just says so. Non-terminal because retrying is
				 * exactly the recovery: the cooldown entry is dropped by
				 * OnRemoteConnectionStopped, so the client's next attempt starts clean. */
				Log.Warning("CharacterSystem", $"Auth callback rate-limited for account {accountName}");
				DisconnectWithNotice(conn, DisconnectNoticeReason.RateLimited);
				return;
			}

			// Is the character already loading?
			if (!Server.DataContainerRegistry.TryGet<ICharacterMappingData<Connection>>(out var mappingData))
			{
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}

			if (mappingData.WaitingSceneLoadCharacters.ContainsKey(conn))
			{
				return;
			}
			if (!authenticated ||
				!Server.BehaviourRegistry.TryGet(out ISceneServerSystem<Connection> sceneServerSystem))
			{
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}

			if (Server?.Database?.ServiceRegistry == null ||
				!Server.Database.ServiceRegistry.TryGet<ICharacterService>(out var characterService))
			{
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}

			// Resolve server ID on the main thread — required for TryClaimAsync.
			long serverID = 0;
			if (Server.DataContainerRegistry.TryGet<ISceneServerRuntimeData>(out var runtimeData))
			{
				serverID = runtimeData.ID;
			}

			if (serverID <= 0)
			{
				Log.Error("CharacterSystem", "Authenticator_OnClientAuthenticationResult: Server ID is invalid, cannot claim session.");
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}

			// Connections are pooled: a changed Id means this object now belongs to another client.
			uint connId = conn.Id;

			// If this account left a body behind mid-combat and it is still standing, hand that
			// body's state and its existing claim to the load rather than starting a fresh one.
			// Checked before the normal path because the claim is still held here: a plain load
			// would contend with ourselves and be kicked.
			if (TryReattachLingeringCharacter(conn, connId, accountName, characterService, serverID))
			{
				return;
			}

			if (!EnqueueAsyncWork(() => LoadCharacterAsync(conn, connId, accountName, characterService, serverID)))
			{
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
			}
		}

		/// <summary>
		/// Attempts to claim the character's session, retrying briefly while the previous
		/// owner is still handing it back.
		/// </summary>
		/// <remarks>
		/// A scene transfer releases the character on the source scene server and claims it on
		/// the destination, and those are two independent asynchronous operations against the
		/// database. The client's journey between them — disconnect, reconnect to the world
		/// server, re-authenticate, connect to the destination — normally takes far longer than
		/// the release, but under database load the order can invert. A single attempt then
		/// turned a few hundred milliseconds of overlap into a kick, which the player sees as a
		/// failed transfer even though the reconnect loop eventually recovers.
		/// <para>
		/// Only contention is retried. A missing or deleted character is a permanent condition
		/// and fails immediately.
		/// </para>
		/// </remarks>
		/// <returns>The session token on success, or <see cref="Guid.Empty"/> if the claim failed (the connection has then been kicked).</returns>
		private async Task<Guid> ClaimCharacterSessionAsync(Connection conn, uint connId, ICharacterService characterService, long characterID, long serverID)
		{
			const int maxAttempts = 5;
			const int retryDelayStepMs = 150;

			DatabaseResult<Guid> claimResult = default;

			for (int attempt = 1; attempt <= maxAttempts; attempt++)
			{
				claimResult = await characterService.TryClaimAsync(characterID, serverID);
				if (claimResult.IsSuccess)
				{
					if (attempt > 1)
					{
						await Log.Debug("CharacterSystem", $"Claimed character {characterID} on attempt {attempt}.");
					}
					return claimResult.Data;
				}

				// Anything other than "someone else owns it" will not resolve by waiting.
				if (claimResult.ErrorCode != DatabaseErrorCodes.InvalidOperation)
				{
					break;
				}

				if (attempt == maxAttempts)
				{
					break;
				}

				// The connection going away mid-retry makes the claim pointless.
				if (conn == null || !conn.IsUsable || conn.Id != connId)
				{
					return Guid.Empty;
				}

				await Task.Delay(retryDelayStepMs * attempt);
			}

			await Log.Error("CharacterSystem", $"TryClaimAsync failed for character {characterID}: {claimResult.ErrorCode} - {claimResult.ErrorMessage}");
			TryEnqueueMainThread(() =>
			{
				DisconnectWithNotice(conn, connId, DisconnectNoticeReason.CharacterUnavailable);
			});
			return Guid.Empty;
		}

		/// <summary>
		/// <see cref="ServerBehaviour.DisconnectWithNotice"/> for a connection kept across asynchronous
		/// work: does nothing once the pooled object belongs to another client.
		/// </summary>
		/// <param name="conn">The connection to disconnect.</param>
		/// <param name="connId">The connection's Id when the work began.</param>
		/// <param name="reason">Why the connection is closed.</param>
		/// <param name="terminal">True if the client should stop reconnecting.</param>
		private void DisconnectWithNotice(Connection conn, uint connId, DisconnectNoticeReason reason, bool terminal = false)
		{
			if (conn == null || !conn.IsUsable || conn.Id != connId)
			{
				return;
			}

			DisconnectWithNotice(conn, reason, terminal);
		}

		/// <summary>
		/// Asynchronously fetches the selected character and ALL related sub-entity data
		/// from the database using a Unit of Work for a consistent snapshot, then queues
		/// the main-thread instantiation and scene loading.
		/// </summary>
		/// <param name="conn">Connection to load for.</param>
		/// <param name="connId">The connection's Id when the load was requested.</param>
		/// <param name="accountName">Authenticated account.</param>
		/// <param name="characterService">Character service.</param>
		/// <param name="serverID">This scene server's ID.</param>
		/// <param name="preClaimedSessionToken">
		/// An ownership token this server already holds for the character, supplied when
		/// reclaiming a combat-logout body. When set the claim step is skipped entirely — the
		/// character is already ours, and claiming again would contend with our own session.
		/// </param>
		/// <param name="preClaimedCharacterID">
		/// Character the <paramref name="preClaimedSessionToken"/> belongs to.
		/// </param>
		/// <remarks>
		/// A pre-claimed token has to be released on every path that abandons the load, exactly
		/// like one claimed here. It is handed over by
		/// <see cref="TryReattachLingeringCharacter"/>, which has already removed it from
		/// <c>SessionTokens</c> — so if this method returns without either installing it or
		/// giving it back, nothing in the process holds it any more and the character stays
		/// Online in the database until its lease expires, kicking the player from every scene
		/// server in the meantime. That is why the token is tracked from the first line rather
		/// than from the point the claim step would otherwise assign it, and why
		/// <paramref name="preClaimedCharacterID"/> exists: the early failures happen before
		/// any character row has been read, so there would otherwise be no ID to release under.
		/// </remarks>
		private async Task LoadCharacterAsync(Connection conn, uint connId, string accountName, ICharacterService characterService, long serverID, Guid preClaimedSessionToken = default, long preClaimedCharacterID = 0)
		{
			CharacterData charData = default;
			// Tracked from here, not from the claim step, so an abandoned load always has
			// something to hand back. See the remarks above.
			Guid sessionToken = preClaimedSessionToken;
			long sessionCharacterID = preClaimedSessionToken != Guid.Empty ? preClaimedCharacterID : 0;

			// Releases whatever claim is currently held, if any, so the caller can return.
			async Task ReleaseHeldSessionAsync()
			{
				if (sessionToken == Guid.Empty || sessionCharacterID <= 0)
				{
					return;
				}
				Guid releasing = sessionToken;
				long releasingID = sessionCharacterID;
				sessionToken = Guid.Empty;
				sessionCharacterID = 0;

				/* A release that did not stick goes to the retry queue, as ReleaseSessionSafely's
				 * does. It used to be dropped: a load abandoned because the database was failing is
				 * exactly when the release fails too, and the claim then stood Online, held by
				 * nothing in this process, until its lease expired — every scene server refusing the
				 * player in the meantime. */
				if (!await ReleaseCharacterSessionAsync(releasingID, serverID, releasing))
				{
					QueuePendingFlush(releasingID, null, new CharacterSessionInfo(releasing, serverID));
				}
			}

			try
			{
				var serviceRegistry = Server.Database.ServiceRegistry;

				if (!serviceRegistry.TryGet<IUnitOfWorkService>(out var unitOfWorkService))
				{
					// A configuration fault, not a player's: logged here rather than inside the
					// disconnect, which runs only if the connection is still there to be told.
					await Log.Error("CharacterSystem", "LoadCharacterAsync: IUnitOfWorkService is not registered; no character can be loaded.");
					await ReleaseHeldSessionAsync();
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
						}
					});
					return;
				}

				// --- Fetch all sub-entity data within a single Unit of Work (consistent snapshot) ---
				IReadOnlyList<CharacterItemData> itemData = null;
				IReadOnlyList<CharacterAttributeData> attributeData = null;
				IReadOnlyList<CharacterAbilityData> abilityData = null;
				IReadOnlyList<CharacterKnownAbilityData> knownAbilityData = null;
				var participantData = new Dictionary<CharacterPersistenceParticipant, object>();
				IReadOnlyList<CharacterBuffData> buffData = null;
				CharacterChatMuteState? chatMute = null;

				// --- Fetch the character row and claim its session BEFORE the Unit of Work ---
				// The claim is the gate: if another server already owns this character we fail
				// before spending resources on 13 sub-entity fetches, prefab instantiation and
				// scene loading. It runs outside the UoW because it may have to retry, and
				// retrying inside an open transaction would hold that transaction for the whole
				// backoff.
				/* The selected character and its staff lock in one read: the row already carries the
				 * lock columns, and reading it twice (FetchByAccountAsync, then FetchLockAsync) cost a
				 * second round trip on every load for the same row. */
				DatabaseResult<(CharacterData Character, CharacterLockState Lock)?> fetchResult =
					await characterService.FetchSelectedWithLockAsync(accountName);
				if (!fetchResult.IsSuccess)
				{
					/* The read failed, which says nothing about whether the account has a character —
					 * or whether it is locked. It used to be folded into "no selected character" —
					 * logged at Debug with no cause, and answered TERMINALLY, so a database hiccup at
					 * login told the client to abandon its reconnect loop. A failed read is a server
					 * error the next attempt may not have. The lock still fails closed: this attempt
					 * is refused, the character is not. */
					await Log.Warning("CharacterSystem",
						$"LoadCharacterAsync: could not read the selected character for account {accountName}: [{fetchResult.ErrorCode}] {fetchResult.ErrorMessage}");
					await ReleaseHeldSessionAsync();
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
						}
					});
					return;
				}
				if (!fetchResult.Data.HasValue)
				{
					await ReleaseHeldSessionAsync();
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							Log.Debug("CharacterSystem", "No selected character found for account.");
							DisconnectWithNotice(conn, DisconnectNoticeReason.CharacterUnavailable, terminal: true);
						}
					});
					return;
				}

				charData = fetchResult.Data.Value.Character;
				long characterID = charData.ID;

				/* A staff lock keeps the character out of the world. Character select refuses a locked
				 * character, but this load can be reached without passing select again: a kicked client
				 * reconnecting with the token it already holds, or a lock placed between the selection and
				 * this load. So the load checks too, before the claim. The lock arrived with the row, so
				 * one that is set here was actually read, and the refusal is terminal. */
				CharacterLockState lockState = fetchResult.Data.Value.Lock;
				if (lockState.IsLocked(DateTime.UtcNow))
				{
					await Log.Info("CharacterSystem",
						$"Character {characterID} ('{charData.Name}') is locked by staff until {lockState.LockedUntil:u}; refusing the load.");
					await ReleaseHeldSessionAsync();
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							DisconnectWithNotice(conn, DisconnectNoticeReason.CharacterUnavailable, terminal: true);
						}
					});
					return;
				}

				if (sessionToken != Guid.Empty)
				{
					/* Reclaiming our own combat-logout body: the claim never left this server.
					 *
					 * The claim is for one specific character, so it can only be reused if the
					 * account's selected character is still that one. CharacterSelectSystem
					 * refuses to move the selection while a character is in the world, which is
					 * what normally guarantees it — but relying on that silently would mean a
					 * mismatch installs the lingering body's token under a different character's
					 * ID, leaving the new character unclaimed (free for a second scene server to
					 * take) and the body's claim unreleasable. Fail the load instead. */
					if (sessionCharacterID != characterID)
					{
						await Log.Error("CharacterSystem",
							$"Reclaimed session belongs to character {sessionCharacterID} but the account's selected character is {characterID}; abandoning load.");
						await ReleaseHeldSessionAsync();
						TryEnqueueMainThread(() => DisconnectWithNotice(conn, connId, DisconnectNoticeReason.CharacterUnavailable, terminal: true));
						return;
					}
				}
				else
				{
					sessionToken = await ClaimCharacterSessionAsync(conn, connId, characterService, characterID, serverID);
					if (sessionToken == Guid.Empty)
					{
						// ClaimCharacterSessionAsync has already logged and kicked.
						return;
					}
					sessionCharacterID = characterID;
				}

				// Re-read the character now that we hold the claim. The row above was read
				// without ownership, so on a scene transfer it can predate the previous
				// server's final save — the save that recorded the destination scene and the
				// position the player is supposed to arrive at. Loading that stale copy puts
				// the player back where they started, and the retry above makes the window
				// wider precisely when a transfer is contended. Everything read from here on
				// is protected by the claim.
				DatabaseResult<CharacterData?> ownedFetch = await characterService.FetchByAccountAsync(accountName, selected: true);
				if (!ownedFetch.IsSuccess || !ownedFetch.Data.HasValue || ownedFetch.Data.Value.ID != characterID)
				{
					// Either the re-read failed, or the account's selected character changed between
					// the two reads and the claim we hold is for a character this connection is no
					// longer loading. The log says which.
					if (!ownedFetch.IsSuccess)
					{
						await Log.Warning("CharacterSystem",
							$"Could not re-read character {characterID} after claiming it: [{ownedFetch.ErrorCode}] {ownedFetch.ErrorMessage}; abandoning load.");
					}
					else
					{
						await Log.Warning("CharacterSystem", $"Selected character changed while claiming {characterID}; abandoning load.");
					}
					await ReleaseHeldSessionAsync();
					TryEnqueueMainThread(() => DisconnectWithNotice(conn, connId, DisconnectNoticeReason.CharacterUnavailable));
					return;
				}
				charData = ownedFetch.Data.Value;

				/* Resolve where an instanced character actually lives.
				 *
				 * The character row records only the instance's database ID; the scene name and
				 * runtime handle it resolves to live on the scene row. Nothing used to perform
				 * that lookup, so InstanceSceneName was never assigned and IPlayerCharacter.
				 * IsInInstance() — which requires it — was permanently false. The load below
				 * then targeted the character's OPEN WORLD scene and handle, which do not exist
				 * on the scene server hosting the instance, so the connection was dropped with
				 * SceneUnavailable, the world server saw IsInInstance in the row and routed the
				 * reconnect straight back, and the character could never enter the world again.
				 *
				 * A resolution that does not name a ready instance on THIS server is not a
				 * transient condition worth retrying — it is what strands the character — so the
				 * flag is cleared here, under the claim we already hold, and the character is
				 * loaded into the open world instead. */
				string instanceSceneName = null;
				long instanceSceneHandle = 0;

				if (charData.Flags.IsFlagged(CharacterFlags.IsInInstance))
				{
					InstanceResolution resolution = await ResolveInstanceSceneAsync(charData, serverID);

					switch (resolution.Outcome)
					{
						case InstanceResolutionOutcome.Resolved:
							instanceSceneName = resolution.SceneName;
							instanceSceneHandle = resolution.SceneHandle;
							break;

						case InstanceResolutionOutcome.Unreadable:
							/* The database could not say where the instance is. That is not evidence
							 * the instance is gone, so the flag is left alone — clearing it on a read
							 * failure evicted players from dungeons that were running perfectly well,
							 * and wrote the eviction down. This attempt is refused instead, without the
							 * terminal flag, so the client's reconnect loop tries again. */
							await Log.Warning("CharacterSystem",
								$"Character {charData.ID} is in instance {charData.InstanceID}, which could not be resolved ({resolution.Reason}); refusing this load attempt and leaving the character in the instance.");
							await ReleaseHeldSessionAsync();
							TryEnqueueMainThread(() => DisconnectWithNotice(conn, connId, DisconnectNoticeReason.ServerError));
							return;

						case InstanceResolutionOutcome.HostedElsewhere:
							/* The instance is alive, just not here. Clearing the flag would evict
							 * a player from a dungeon that is still running, so hand the client
							 * back to the world server, which routes from the same scene row and
							 * will send it to the right scene server. Bounded by the client's own
							 * reconnect budget rather than by anything here. */
							await Log.Warning("CharacterSystem",
								$"Character {charData.ID} is in instance {charData.InstanceID}, hosted by scene server {resolution.HostSceneServerID} rather than {serverID}; returning it to the world server to be re-routed.");
							await ReleaseHeldSessionAsync();
							TryEnqueueMainThread(() => DisconnectWithNotice(conn, connId, DisconnectNoticeReason.SceneUnavailable));
							return;

						default:
							await Log.Warning("CharacterSystem",
								$"Character {charData.ID} could not be placed in instance {charData.InstanceID} ({resolution.Reason}); clearing its instance flag and loading it into the open world.");

							int clearedFlags = charData.Flags;
							clearedFlags.DisableBit(CharacterFlags.IsInInstance);

							/* Adopted locally whether or not the write below lands. The character
							 * IS being loaded into the open world, so the in-memory state has to
							 * say so — otherwise the flag survives on a character that is not in
							 * any instance, and the world server routes it straight back here on
							 * its next login. A failed write is recovered by the ordinary save
							 * path, whose version guard accepts the higher counter. */
							charData = charData.WithFlagsVersionAndTimestamp(
								clearedFlags, charData.Version + 1, DateTime.UtcNow);

							// Ownership-gated, like every other write this server makes while it
							// holds a claim, so a lapsed lease cannot overwrite the new owner.
							DatabaseResult clearResult = await characterService.PersistOwnedAsync(
								charData,
								new CharacterSessionLeaseData(charData.ID, serverID, sessionToken));

							if (!clearResult.IsSuccess)
							{
								if (clearResult.ErrorCode == DatabaseErrorCodes.Forbidden)
								{
									// The claim we acquired moments ago is already gone, so this
									// load has no authority over the character at all. Abandon it
									// rather than spawning a second copy of somebody else's.
									await Log.Error("CharacterSystem",
										$"Lost the session claim for character {charData.ID} while releasing it from instance {charData.InstanceID}; abandoning the load.");
									await ReleaseHeldSessionAsync();
									TryEnqueueMainThread(() => DisconnectWithNotice(conn, connId, DisconnectNoticeReason.CharacterUnavailable));
									return;
								}

								await Log.Warning("CharacterSystem",
									$"Failed to persist the cleared instance flag for character {charData.ID}: {clearResult.ErrorCode} - {clearResult.ErrorMessage}. " +
									"The character loads into the open world regardless; the next save carries the change.");
							}
							break;
					}
				}

				/* A sub-entity fetch that fails must end the load, not shrug. The character used
				 * to spawn with whatever had loaded — and the next item snapshot then pruned every
				 * row a null item list did not vouch for, which is how a transient database fault
				 * on login destroyed a character's inventory. A refused login costs the player a
				 * retry; a partial one costs them their things. */
				async Task AbandonLoadAfterFetchFailure(string what, string errorCode, string errorMessage)
				{
					await Log.Error("CharacterSystem",
						$"Failed to load {what} for character {characterID}: [{errorCode}] {errorMessage}. Abandoning the load so nothing is saved over the unloaded state.");
					await ReleaseHeldSessionAsync();
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
						}
					});
				}

				DatabaseResult<IUnitOfWork> uowResult = await unitOfWorkService.BeginAsync();
				if (!uowResult.IsSuccess || uowResult.Data == null)
				{
					// A database fault: logged here with its cause, not at Debug inside the
					// disconnect, which runs only if the connection is still there to be told.
					await Log.Warning("CharacterSystem",
						$"LoadCharacterAsync: could not begin the unit of work for character {characterID}: [{uowResult.ErrorCode}] {uowResult.ErrorMessage}");
					TryEnqueueMainThread(() =>
					{
						if (conn != null && conn.IsUsable && conn.Id == connId)
						{
							DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
						}
					});
					// The claim is committed at this point, so it has to be handed back
					// explicitly rather than relying on a transaction rollback.
					await ReleaseHeldSessionAsync();
					return;
				}

				await using (IUnitOfWork uow = uowResult.Data)
				{
					// All fetches share the same ambient DbContext/transaction (sequential, consistent snapshot)
					// One fetch for the inventory, the bank and the equipment. They were three
					// queries against three tables; the container is a column now.
					if (serviceRegistry.TryGet<ICharacterItemService>(out var itemService))
					{
						var result = await itemService.FetchAsync(characterID);
						if (!result.IsSuccess)
						{
							await AbandonLoadAfterFetchFailure("items", result.ErrorCode.ToString(), result.ErrorMessage);
							return;
						}
						itemData = result.Data;
					}
					if (serviceRegistry.TryGet<ICharacterAttributeService>(out var attributeService))
					{
						var result = await attributeService.FetchAsync(characterID);
						if (!result.IsSuccess)
						{
							await AbandonLoadAfterFetchFailure("attributes", result.ErrorCode.ToString(), result.ErrorMessage);
							return;
						}
						attributeData = result.Data;
					}
					if (serviceRegistry.TryGet<ICharacterAbilityService>(out var abilityService))
					{
						var result = await abilityService.FetchAsync(characterID);
						if (!result.IsSuccess)
						{
							await AbandonLoadAfterFetchFailure("abilities", result.ErrorCode.ToString(), result.ErrorMessage);
							return;
						}
						abilityData = result.Data;
					}
					if (serviceRegistry.TryGet<ICharacterKnownAbilityService>(out var knownAbilityService))
					{
						var result = await knownAbilityService.FetchAsync(characterID);
						if (!result.IsSuccess)
						{
							await AbandonLoadAfterFetchFailure("known abilities", result.ErrorCode.ToString(), result.ErrorMessage);
							return;
						}
						knownAbilityData = result.Data;
					}
					// Every feature that saves through a participant loads through it too; see CharacterPersistence.cs.
					foreach (CharacterPersistenceParticipant participant in CharacterPersistenceParticipants.All)
					{
						CharacterFetch fetched = await participant.FetchAsync(this, charData);
						if (!fetched.IsSuccess)
						{
							await AbandonLoadAfterFetchFailure(participant.Name, fetched.ErrorCode, fetched.ErrorMessage);
							return;
						}
						participantData[participant] = fetched.Data;
					}
					if (serviceRegistry.TryGet<ICharacterBuffService>(out var buffService))
					{
						var result = await buffService.FetchAsync(characterID);
						if (!result.IsSuccess)
						{
							await AbandonLoadAfterFetchFailure("buffs", result.ErrorCode.ToString(), result.ErrorMessage);
							return;
						}
						buffData = result.Data;
					}
					/* The chat mute — the character's own and its account's, in one read, and LAST in the
					 * unit of work so a failure cannot poison the reads before it. It fails OPEN: a
					 * character whose mute cannot be read loads unmuted rather than not at all, because
					 * refusing a whole login over a chat restriction would lock every player out the moment
					 * the read broke — a database not yet migrated, say. The warning is the trace. */
					if (serviceRegistry.TryGet<ICharacterService>(out var muteCharacterService))
					{
						var result = await muteCharacterService.FetchChatMuteAsync(characterID);
						if (result.IsSuccess)
						{
							chatMute = result.Data;
						}
						else
						{
							await Log.Warning("CharacterSystem", $"LoadCharacterAsync: the chat mute for character {characterID} could not be read; loading unmuted. {result.ErrorCode} - {result.ErrorMessage}");
						}
					}

					// Read-only: commit to cleanly close the transaction
					DatabaseResult commitResult = await uow.CommitAsync();
					if (!commitResult.IsSuccess)
					{
						await Log.Warning("CharacterSystem", $"LoadCharacterAsync: CommitAsync DB error for character {characterID}: {commitResult.ErrorCode} - {commitResult.ErrorMessage}");
					}
				}

				// Marshal back to main thread for Unity object instantiation
				var loadContext = new CharacterLoadContext(
					conn, connId, charData, sessionToken, serverID,
					instanceSceneName, instanceSceneHandle,
					itemData,
					attributeData, abilityData, knownAbilityData,
					participantData,
					buffData, chatMute);
				/* The main-thread queue is bounded and drops work when it is saturated, and this
				 * hand-off is the only thing that installs the claim in SessionTokens. A dropped
				 * item therefore left the character Online with nothing left holding its token —
				 * the exact stranded-claim state every other path here goes out of its way to
				 * avoid — so the destination scene server kicked the player on every retry until
				 * the lease expired. */
				if (!TryEnqueueMainThread(() => InstantiateAndLoadCharacter(loadContext)))
				{
					await Log.Error("CharacterSystem",
						$"Main-thread queue rejected the character spawn for {charData.ID}; releasing its session.");
					await ReleaseHeldSessionAsync();
					TryEnqueueMainThread(() => DisconnectWithNotice(conn, connId, DisconnectNoticeReason.ServerError));
				}
			}
			catch (Exception ex)
			{
				await Log.Error("CharacterSystem", $"LoadCharacterAsync failed: {ex}");

				// If a session is held — claimed here, or handed over by a combat-logout
				// reattach — it has to go back before this load is abandoned.
				if (sessionToken != Guid.Empty && sessionCharacterID > 0)
				{
					try
					{
						await ReleaseHeldSessionAsync();
					}
					catch (Exception releaseEx)
					{
						await Log.Error("CharacterSystem", $"LoadCharacterAsync: Failed to release session after error for character {sessionCharacterID}: {releaseEx.Message}");
					}
				}

				TryEnqueueMainThread(() => DisconnectWithNotice(conn, connId, DisconnectNoticeReason.ServerError));
			}
		}

		/// <summary>
		/// Resolves the Unity scene a character belongs to.
		/// </summary>
		/// <remarks>
		/// The character names its scene instance by row ID, which is the only identifier that
		/// means the same thing on every scene server; the scene manager understands only this
		/// process's own handle. This is where the two meet, and going through the scene server's
		/// instance registry to do it also verifies the instance is one this server actually
		/// hosts — asking the scene manager directly would silently accept whatever local scene
		/// happened to share the number.
		/// </remarks>
		/// <param name="character">Character whose scene to resolve.</param>
		/// <param name="scene">The resolved scene, or default when it is not hosted here.</param>
		/// <returns><c>true</c> when the character's scene instance is loaded on this server.</returns>
		private bool TryGetCharacterScene(IPlayerCharacter character, out Scene scene)
		{
			scene = default;

			if (character == null ||
				!Server.BehaviourRegistry.TryGet(out ISceneServerSystem<Connection> sceneServerSystem))
			{
				return false;
			}

			bool inInstance = character.IsInInstance();
			string sceneName = inInstance ? character.InstanceSceneName : character.SceneName;
			long sceneID = inInstance ? character.InstanceSceneHandle : character.SceneHandle;

			if (!sceneServerSystem.TryGetSceneInstanceDetails(character.WorldServerID, sceneName, sceneID, out ISceneInstanceDetails details))
			{
				return false;
			}

			// The loaded scene with the instance's handle (FishNet's SceneManager.GetScene(handle) walked them the same way).
			for (int i = 0; i < SceneManager.sceneCount; ++i)
			{
				Scene loadedScene = SceneManager.GetSceneAt(i);
				if (loadedScene.handle == details.Handle)
				{
					scene = loadedScene;
					break;
				}
			}
			return true;
		}

		/// <summary>
		/// Replaces an unusable stored rotation with identity.
		/// </summary>
		/// <remarks>
		/// A zero quaternion is not a rotation. Unity treats it as invalid and it propagates NaN
		/// through the motor, which then reports a position of NaN and fails every bounds test
		/// forever. Character rows written before a given rotation column existed hold exactly
		/// that value, so it has to be normalised on the way in rather than trusted.
		/// </remarks>
		private static Quaternion NormalizeRotation(Quaternion rotation)
		{
			float sqrMagnitude = (rotation.x * rotation.x) + (rotation.y * rotation.y) +
								 (rotation.z * rotation.z) + (rotation.w * rotation.w);

			// Also rejects NaN: every comparison against NaN is false, so this test fails and
			// identity is returned.
			return sqrMagnitude > 1e-6f ? rotation : Quaternion.identity;
		}

		#region Instance Scene Resolution

		/// <summary>How an instance lookup for a character turned out.</summary>
		private enum InstanceResolutionOutcome : byte
		{
			/// <summary>The instance is ready and hosted by this scene server.</summary>
			Resolved = 0,
			/// <summary>The instance is ready, but another scene server hosts it.</summary>
			HostedElsewhere = 1,
			/// <summary>The instance cannot be entered and the character must be released from it.</summary>
			Unavailable = 2,
			/// <summary>The database could not be read, so nothing is known about the instance.</summary>
			Unreadable = 3,
		}

		/// <summary>Result of resolving a character's <c>InstanceID</c> to a live scene instance.</summary>
		private readonly struct InstanceResolution
		{
			/// <summary>What the lookup concluded.</summary>
			public readonly InstanceResolutionOutcome Outcome;
			/// <summary>Scene name of the instance, when <see cref="Outcome"/> is <see cref="InstanceResolutionOutcome.Resolved"/>.</summary>
			public readonly string SceneName;
			/// <summary>Scene row ID of the instance, when resolved.</summary>
			public readonly long SceneHandle;
			/// <summary>Scene server that hosts the instance, when it is hosted elsewhere.</summary>
			public readonly long HostSceneServerID;
			/// <summary>Why the instance is unavailable, for diagnostics.</summary>
			public readonly string Reason;

			private InstanceResolution(InstanceResolutionOutcome outcome, string sceneName, long sceneHandle, long hostSceneServerID, string reason)
			{
				Outcome = outcome;
				SceneName = sceneName;
				SceneHandle = sceneHandle;
				HostSceneServerID = hostSceneServerID;
				Reason = reason;
			}

			/// <summary>The instance is ready here.</summary>
			public static InstanceResolution Resolved(string sceneName, long sceneHandle)
				=> new InstanceResolution(InstanceResolutionOutcome.Resolved, sceneName, sceneHandle, 0, null);

			/// <summary>The instance is ready on another scene server.</summary>
			public static InstanceResolution HostedElsewhere(long hostSceneServerID)
				=> new InstanceResolution(InstanceResolutionOutcome.HostedElsewhere, null, 0, hostSceneServerID, null);

			/// <summary>The instance cannot be entered.</summary>
			public static InstanceResolution Unavailable(string reason)
				=> new InstanceResolution(InstanceResolutionOutcome.Unavailable, null, 0, 0, reason);

			/// <summary>The lookup itself failed; the instance may be perfectly healthy.</summary>
			public static InstanceResolution Unreadable(string reason)
				=> new InstanceResolution(InstanceResolutionOutcome.Unreadable, null, 0, 0, reason);
		}

		/// <summary>
		/// Resolves a character's <c>InstanceID</c> to the scene name and runtime handle of the
		/// instance it should be loaded into.
		/// </summary>
		/// <remarks>
		/// Every condition that is not "a ready instance of this world, hosted by this server,
		/// whose scene is actually loaded here" resolves to
		/// <see cref="InstanceResolutionOutcome.Unavailable"/>. That is deliberate: the caller
		/// responds by releasing the character from the instance, and a wrong answer in the
		/// other direction is what makes a character permanently unloadable. The scene row is
		/// checked against the locally loaded scene as well as against the database, because the
		/// row can outlive the scene it describes if a scene server unloads a scene and the
		/// delete has not landed yet.
		/// <para>
		/// The one exception is a read that FAILED, which resolves to
		/// <see cref="InstanceResolutionOutcome.Unreadable"/>. A failed read is not a condition of
		/// the instance at all, and releasing the character on one evicted players from running
		/// dungeons whenever the database hiccuped. The caller refuses that attempt instead; the
		/// client's reconnect budget bounds it, and the next read decides.
		/// </para>
		/// </remarks>
		/// <param name="charData">The character being loaded.</param>
		/// <param name="serverID">This scene server's database ID.</param>
		private async Task<InstanceResolution> ResolveInstanceSceneAsync(CharacterData charData, long serverID)
		{
			if (charData.InstanceID <= 0)
			{
				return InstanceResolution.Unavailable("the character carries the instance flag but no instance ID");
			}

			if (Server?.Database?.ServiceRegistry == null ||
				!Server.Database.ServiceRegistry.TryGet<ISceneService>(out var sceneService))
			{
				return InstanceResolution.Unavailable("the scene service is unavailable");
			}

			DatabaseResult<SceneData> sceneResult = await sceneService.FetchAsync(charData.InstanceID);
			if (!sceneResult.IsSuccess)
			{
				// A missing row is the ordinary end state for an instance the world server's
				// stale-scene sweep reaped. Anything else is a failed read, which proves nothing
				// about the instance and must not release the character from it.
				if (sceneResult.ErrorCode == DatabaseErrorCodes.NotFound)
				{
					return InstanceResolution.Unavailable($"instance scene row {charData.InstanceID} no longer exists");
				}
				return InstanceResolution.Unreadable($"instance scene row {charData.InstanceID} could not be read: [{sceneResult.ErrorCode}] {sceneResult.ErrorMessage}");
			}

			SceneData sceneData = sceneResult.Data;

			if ((SceneStatus)sceneData.SceneStatus != SceneStatus.Ready)
			{
				return InstanceResolution.Unavailable($"instance scene {charData.InstanceID} is {(SceneStatus)sceneData.SceneStatus}, not Ready");
			}

			if (sceneData.WorldServerID != charData.WorldServerID)
			{
				return InstanceResolution.Unavailable(
					$"instance scene {charData.InstanceID} belongs to world server {sceneData.WorldServerID}, not {charData.WorldServerID}");
			}

			if (sceneData.SceneServerID != serverID)
			{
				/* Being sent to the wrong scene server is normally transient — the world server
				 * routes off this same row and will get it right — but it is only transient if
				 * the server the row names is actually alive. When it is not, the world server
				 * keeps resolving its stale registration to an address that now answers as
				 * somebody else (a restarted scene server reusing the port is the ordinary way
				 * this happens), the client is sent here again, and refusing again produces an
				 * unbounded redirect loop with no clock on it: the row is Ready and its age says
				 * nothing, so none of the other bounds apply.
				 *
				 * Liveness is the thing that distinguishes the two cases, so ask. A host that has
				 * stopped pulsing is gone, and with it the instance, whatever the row still says.
				 */
				bool? hostLive = await IsSceneServerLiveAsync(sceneData.SceneServerID);
				if (hostLive == null)
				{
					return InstanceResolution.Unreadable($"the registration of scene server {sceneData.SceneServerID}, which hosts instance scene {charData.InstanceID}, could not be read");
				}
				if (hostLive.Value)
				{
					return InstanceResolution.HostedElsewhere(sceneData.SceneServerID);
				}

				return InstanceResolution.Unavailable(
					$"instance scene {charData.InstanceID} is registered to scene server {sceneData.SceneServerID}, which is no longer pulsing");
			}

			// The row says this server hosts it; confirm the scene is genuinely loaded here
			// before committing the character to it. Main-thread state, so read it there.
			bool present = false;
			string sceneName = sceneData.SceneName;
			long instanceSceneID = sceneData.ID;

			if (!await RunOnMainThreadAsync(() =>
			{
				present = Server.BehaviourRegistry.TryGet(out ISceneServerSystem<Connection> sceneServerSystem) &&
					sceneServerSystem.TryGetSceneInstanceDetails(sceneData.WorldServerID, sceneName, instanceSceneID, out _);
			}))
			{
				return InstanceResolution.Unavailable("the main-thread queue could not confirm the instance scene is loaded");
			}

			if (!present)
			{
				return InstanceResolution.Unavailable(
					$"instance scene {sceneName} (SceneID={instanceSceneID}) is recorded against this server but is not loaded here");
			}

			return InstanceResolution.Resolved(sceneName, instanceSceneID);
		}

		/// <summary>
		/// How long a scene server may go without pulsing before it is presumed dead.
		/// </summary>
		/// <remarks>
		/// An order of magnitude above the default 5s pulse rate, so a slow pulse or a brief
		/// database stall is never mistaken for a dead server, and well under the two-minute
		/// session lease so a conclusion drawn here cannot outlive the claim it reasons about.
		/// </remarks>
		private static readonly TimeSpan SceneServerPulseStaleAfter = TimeSpan.FromSeconds(60);

		/// <summary>
		/// Whether the named scene server is still registered and pulsing.
		/// </summary>
		/// <remarks>
		/// A crashed scene server leaves its registration behind — the row is only deleted on a
		/// graceful shutdown — so existence alone proves nothing and the pulse timestamp is what
		/// has to be read.
		/// </remarks>
		/// <param name="sceneServerID">Scene server to check.</param>
		/// <returns>
		/// Whether it is live, or null when its registration could not be read — which is not an
		/// answer either way.
		/// </returns>
		private async Task<bool?> IsSceneServerLiveAsync(long sceneServerID)
		{
			if (sceneServerID <= 0 ||
				Server?.Database?.ServiceRegistry == null ||
				!Server.Database.ServiceRegistry.TryGet<ISceneServerService>(out var sceneServerService))
			{
				// Cannot tell. Treat as live so a lookup failure never evicts a character from a
				// dungeon that is running perfectly well; the caller's other bounds still apply.
				return true;
			}

			DatabaseResult<SceneServerData> result = await sceneServerService.FetchAsync(sceneServerID);
			if (!result.IsSuccess)
			{
				// The registration is gone, so the server shut down cleanly and took its scenes.
				if (result.ErrorCode == DatabaseErrorCodes.NotFound)
				{
					return false;
				}

				// A failed read, which was answered "dead" alike — and a dead host is what clears
				// the character's instance flag. The caller refuses the attempt instead.
				await Log.Warning("CharacterSystem",
					$"IsSceneServerLiveAsync: could not read scene server {sceneServerID}: [{result.ErrorCode}] {result.ErrorMessage}");
				return null;
			}

			/* The pulse's age as the database measured it when it read the row: last_pulse is
			 * stamped by the database's clock, so comparing it with this host's clock made a host
			 * running a minute fast call every live server dead. */
			return result.Data.PulseAgeSeconds < SceneServerPulseStaleAfter.TotalSeconds;
		}

		/// <summary>
		/// Runs <paramref name="action"/> on the main thread and waits for it to finish.
		/// </summary>
		/// <remarks>
		/// Bounded rather than open-ended: a queued action only runs while this behaviour is
		/// being updated, so anything enqueued after deinitialization would never run and an
		/// awaiting worker would hold an async-worker slot for the life of the process. Reaching
		/// the timeout means the main-thread queue is not draining at all, and the caller's own
		/// failure path is the correct response. Mirrors
		/// <c>WorldSceneSystem.RunOnMainThreadAsync</c>.
		/// </remarks>
		/// <returns><c>false</c> when the action could not be queued or was never drained.</returns>
		private async Task<bool> RunOnMainThreadAsync(Action action)
		{
			const int MainThreadDispatchTimeoutMs = 30_000;

			var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
			if (!TryEnqueueMainThread(() =>
			{
				try
				{
					action();
					tcs.TrySetResult(true);
				}
				catch (Exception ex)
				{
					tcs.TrySetException(ex);
				}
			}))
			{
				return false;
			}

			using (var timeoutCts = new System.Threading.CancellationTokenSource())
			{
				Task timeoutTask = Task.Delay(MainThreadDispatchTimeoutMs, timeoutCts.Token);
				Task completed = await Task.WhenAny(tcs.Task, timeoutTask);
				if (!ReferenceEquals(completed, tcs.Task))
				{
					await Log.Error("CharacterSystem",
						$"Main-thread dispatch was not drained within {MainThreadDispatchTimeoutMs}ms; abandoning the operation.");
					return false;
				}
				timeoutCts.Cancel();
			}

			// Awaited rather than returned so an exception thrown by the action surfaces to the
			// caller's try/catch.
			return await tcs.Task;
		}

		#endregion

		/// <summary>
		/// Instantiates the player character from CharacterData, populates all controllers
		/// with pre-fetched sub-entity data, and initiates scene loading.
		/// Must be called on the main Unity thread.
		/// </summary>
		/// <param name="ctx">Bundled character data, session info, and all sub-entity data for loading.</param>
		private void InstantiateAndLoadCharacter(CharacterLoadContext ctx)
		{
			Connection conn = ctx.Connection;
			CharacterData charData = ctx.CharacterData;
			Guid sessionToken = ctx.SessionToken;
			long serverID = ctx.ServerID;
			IReadOnlyList<CharacterItemData> itemData = ctx.ItemData;
			IReadOnlyList<CharacterAttributeData> attributeData = ctx.AttributeData;
			IReadOnlyList<CharacterAbilityData> abilityData = ctx.AbilityData;
			IReadOnlyList<CharacterKnownAbilityData> knownAbilityData = ctx.KnownAbilityData;
			IReadOnlyList<CharacterBuffData> buffData = ctx.BuffData;

			if (conn == null || !conn.IsUsable || conn.Id != ctx.ConnectionId)
			{
				// Connection died between async load and main-thread marshal — release the claimed session
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				return;
			}

			if (!Server.DataContainerRegistry.TryGet<ICharacterMappingData<Connection>>(out var mappingData))
			{
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}

			if (mappingData.CharactersByID.ContainsKey(charData.ID))
			{
				Log.Debug("CharacterSystem", $"{charData.ID} is already loaded or loading.");
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				// Another session on this server already holds the character. Retrying is the
				// right answer once that one finishes tearing down.
				DisconnectWithNotice(conn, DisconnectNoticeReason.SessionSuperseded);
				return;
			}

			if (!Server.BehaviourRegistry.TryGet(out ISceneServerSystem<Connection> sceneServerSystem))
			{
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}

			OnBeforeLoadCharacter?.Invoke(conn, charData.ID);

			// Look up the race template and instantiate the character prefab
			RaceTemplate raceTemplate = RaceTemplate.Get<RaceTemplate>(charData.RaceID);
			if (raceTemplate == null || raceTemplate.Prefab == null)
			{
				Log.Debug("CharacterSystem", "Failed to fetch character: invalid race template.");
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				// A bad race template will be just as bad on the next attempt.
				DisconnectWithNotice(conn, DisconnectNoticeReason.CharacterUnavailable, terminal: true);
				return;
			}

			/* An instanced character does not spawn at its open-world coordinates.
			 *
			 * X/Y/Z is where the character stands in the world scene it will return to; the
			 * dungeon's own entry point is InstanceX/Y/Z, written by the dungeon finder from the
			 * destination scene's respawn points. Using the world position dropped players at
			 * whatever coordinates they happened to be standing on outside, which inside a
			 * dungeon geometry is arbitrary — through the floor as often as not. */
			bool enteringInstance = !string.IsNullOrWhiteSpace(ctx.InstanceSceneName);

			Vector3 worldPosition = new Vector3(charData.X, charData.Y, charData.Z);
			Quaternion worldRotation = NormalizeRotation(
				new Quaternion(charData.RotX, charData.RotY, charData.RotZ, charData.RotW));

			Vector3 position = enteringInstance
				? new Vector3(charData.InstanceX, charData.InstanceY, charData.InstanceZ)
				: worldPosition;
			Quaternion rotation = enteringInstance
				? NormalizeRotation(new Quaternion(charData.InstanceRotX, charData.InstanceRotY, charData.InstanceRotZ, charData.InstanceRotW))
				: worldRotation;

			/* Held unstarted until the spawn (PersistentPool.Spawn, once the client holds its scene): the load below writes
			 * into the instance, and the spawn carries it to observers. */
			NetworkSystemObject nob = PersistentPool.GetPooledInstantiated(
				raceTemplate.Prefab.GetComponent<NetworkSystemObject>(), position, rotation);
			if (nob == null)
			{
				Log.Debug("CharacterSystem", "Failed to instantiate character prefab.");
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}

			IPlayerCharacter character = nob.GetComponent<IPlayerCharacter>();
			if (character == null)
			{
				PersistentPool.StorePooledInstantiated(nob);
				Log.Debug("CharacterSystem", "Failed to get IPlayerCharacter from instantiated prefab.");
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				DisconnectWithNotice(conn, DisconnectNoticeReason.CharacterUnavailable, terminal: true);
				return;
			}

			/* The character's Core entity comes first: chat, hotkeys and the other feature state loaded below
			 * live as components on it, and the object spawned afterwards stands for it. Every failure path
			 * from here returns the object to its pool, whose reset ends the entity again. */
			if (!(character is BaseCharacter linkable) ||
				!CharacterLinks.TryCreate(Server.NetworkWrapper.NetworkManager, FishMMO.Core.SimulationSide.Server, FishMMO.Core.Archetypes.Player, character, out FishMMO.Core.EntityLink coreLink))
			{
				PersistentPool.StorePooledInstantiated(nob);
				Log.Error("CharacterSystem", "Could not make the character's Core entity; the server's Core world is not running.");
				ReleaseSessionSafely(charData.ID, serverID, sessionToken);
				DisconnectWithNotice(conn, DisconnectNoticeReason.ServerError);
				return;
			}
			linkable.AttachCoreLink(coreLink);

			// Initialize motor at the spawn position to match the teleport path.
			// Without this, the motor's internal velocity/tick/grounding state is uninitialized
			// and the first tick may miss ground detection with the 0.005f minimum probe.
			character.Motor.SetPositionAndRotationAndVelocity(position, rotation, Vector3.zero);

			// Populate character fields from CharacterData
			character.ID = charData.ID;
			character.CharacterName = charData.Name;
			character.CharacterNameLower = charData.NameLowercase;
			character.Account = charData.Account;
			character.Version = charData.Version;
			character.WorldServerID = charData.WorldServerID;
			character.AccessLevel = (AccessLevel)(int)charData.AccessLevel;
			if (ctx.ChatMute.HasValue)
			{
				character.Component<ChatState>().MutedUntilTicks = ChatMutePolicy.ResolveUntilTicks(ctx.ChatMute.Value, DateTime.UtcNow, out string muteReason);
				character.Component<ChatState>().MuteReason = muteReason;
			}
			else
			{
				character.Component<ChatState>().MutedUntilTicks = 0;
				character.Component<ChatState>().MuteReason = null;
			}
			character.TimeCreated = charData.TimeCreated;
			character.RaceID = charData.RaceID;
			character.ModelIndex = charData.ModelIndex;
			character.SceneName = charData.SceneName;
			character.SceneHandle = charData.SceneHandle;
			character.BindScene = charData.BindScene;
			character.BindPosition = new Vector3(charData.BindX, charData.BindY, charData.BindZ);
			character.InstanceID = charData.InstanceID;
			character.Flags = charData.Flags;

			/* The instance's scene name and handle, resolved from the scene row during the load.
			 * IPlayerCharacter.IsInInstance() is false without the name, so every instance-aware
			 * decision below — which scene to load, which scene population to credit, which
			 * scene's teleporters apply — depends on this assignment. */
			character.InstanceSceneName = ctx.InstanceSceneName;
			character.InstanceSceneHandle = ctx.InstanceSceneHandle;

			/* Where the character goes when it leaves an instance, carried in memory because the
			 * transform can only describe one of the two places at a time. See
			 * BuildCharacterData. Populated unconditionally so it is already correct for a
			 * character that enters an instance later in this session. */
			character.LastWorldPosition = worldPosition;
			character.LastWorldRotation = worldRotation;

			// Combat is transient state — never persist or restore across sessions.
			// The save path also strips this flag, but sanitize on load for defense-in-depth.
			character.DisableFlags(CharacterFlags.IsInCombat);

			// The character is being loaded into a live session, so by definition it is no
			// longer an unattended body. This is not merely tidiness: IsCombatLogged is what
			// makes AnyOnlineAsync skip a character, so a row that kept the flag — which is
			// exactly what a scene server crash mid-linger leaves behind — would let the account
			// log in a second time while this session is still running. Clearing it here bounds
			// that to the crash itself rather than to every session afterwards.
			character.DisableFlags(CharacterFlags.IsCombatLogged);

			/* Never loaded-with-IsLoaded. The flag is set at the end of this method and cleared on
			 * graceful exits, but a crash-recovery row carries it — and the resource attributes
			 * restored below clamp their current value against the maximum whenever it is set,
			 * before any gear or buff has raised that maximum. BuildCharacterData masks it on the
			 * way out as well; this is the belt to that brace. */
			character.DisableFlags(CharacterFlags.IsLoaded);

			if (enteringInstance)
			{
				// Kept in sync with the transform the character was actually placed at, so the
				// save path round-trips the entry point rather than the stored-but-unused value.
				character.InstancePosition = position;
				character.InstanceRotation = rotation;
			}

			// --- Populate all controllers from pre-fetched DB data ---

			// Attributes
			if (attributeData != null && attributeData.Count > 0 &&
				character.TryGet(out ICharacterAttributeController attrController))
			{
				foreach (CharacterAttributeData attr in attributeData)
				{
					// Use the template to determine if this is a resource attribute,
					// NOT CurrentValue. A resource with CurrentValue == 0 (dead character,
					// empty mana) is still a resource and must go into the ResourceAttributes
					// dictionary. Using CurrentValue > 0 puts dead-player health into the
					// base-attribute dictionary, leaving the real resource at Version=0,
					// which causes STALE_STATE on every save.
					CharacterAttributeTemplate template = CharacterAttributeTemplate.Get<CharacterAttributeTemplate>(attr.TemplateID);
					if (template != null && template.IsResourceAttribute)
					{
						attrController.SetResourceAttribute(attr.TemplateID, attr.Value, attr.CurrentValue, null);
						if (attrController.ResourceAttributes.TryGetValue(attr.TemplateID, out var resAttr))
						{
							resAttr.Version = attr.Version;
						}
					}
					else
					{
						attrController.SetAttribute(attr.TemplateID, attr.Value);
						if (attrController.Attributes.TryGetValue(attr.TemplateID, out var charAttr))
						{
							charAttr.Version = attr.Version;
						}
					}
				}
			}

			// Items — inventory, bank and equipment, in one pass over one list.
			if (itemData != null && itemData.Count > 0)
			{
				character.TryGet(out IInventoryController inventoryController);
				character.TryGet(out IBankController bankController);
				character.TryGet(out IEquipmentController equipmentController);

				foreach (CharacterItemData row in itemData)
				{
					Item item = new Item(row.ID, row.Seed, row.TemplateID, row.Amount);
					item.Version = row.Version;

					switch (row.Container)
					{
						case ItemContainerType.Inventory:
							if (inventoryController == null) break;
							/* The return value is not a formality. SetItemSlot refuses any slot outside
							 * the container, and a refusal here means the item is in no container at
							 * all — at which point memory is authoritative, the next snapshot prunes
							 * the row it came from, and the item is destroyed for good. Relocating a
							 * row we cannot place where it claims to belong is strictly better than
							 * dropping it silently. */
							if (!inventoryController.SetItemSlot(item, row.Slot))
							{
								if (inventoryController.TryAddItem(item, out _))
								{
									Log.Warning("CharacterSystem", $"Character {character.ID}: inventory slot {row.Slot} is out of range; relocated item {row.ID} to the first free slot.");
								}
								else
								{
									Log.Error("CharacterSystem", $"Character {character.ID}: could not place inventory item {row.ID} from slot {row.Slot}; it will be pruned by the next snapshot.");
								}
							}
							break;

						case ItemContainerType.Bank:
							if (bankController == null) break;
							// Same reasoning as the inventory load above.
							if (!bankController.SetItemSlot(item, row.Slot))
							{
								if (bankController.TryAddItem(item, out _))
								{
									Log.Warning("CharacterSystem", $"Character {character.ID}: bank slot {row.Slot} is out of range; relocated item {row.ID} to the first free slot.");
								}
								else
								{
									Log.Error("CharacterSystem", $"Character {character.ID}: could not place bank item {row.ID} from slot {row.Slot}; it will be pruned by the next snapshot.");
								}
							}
							break;

						case ItemContainerType.Equipment:
							if (equipmentController == null) break;
							/* Equipment sockets are typed, so an out-of-range slot is corrupt data
							 * rather than a resizing artefact and there is no sensible slot to
							 * relocate to. Report it loudly — silently dropping it lets the next
							 * snapshot delete the row. */
							if (!equipmentController.SetItemSlot(item, row.Slot))
							{
								Log.Error("CharacterSystem", $"Character {character.ID}: equipment slot {row.Slot} is not a valid socket; item {row.ID} could not be loaded and will be pruned by the next snapshot.");
								break;
							}

							// Apply equipment attribute modifiers via externalModifier
							if (item.IsEquippable)
							{
								item.Equippable.Equip(character);
							}
							break;

						default:
							{
								/* A module's container (ModuleItemContainers), placed as the bank is. Nothing is equipped
								 * from it: the items are only held for the module (mercenary gear). */
								IItemContainer moduleContainer = ModuleItemContainers.Resolve(character, (InventoryType)(byte)row.Container);
								if (moduleContainer == null)
								{
									Log.Error("CharacterSystem", $"Character {character.ID}: item {row.ID} names container {row.Container}, which this build does not know. It is left in the database untouched.");
									break;
								}
								if (!moduleContainer.SetItemSlot(item, row.Slot))
								{
									Log.Error("CharacterSystem", $"Character {character.ID}: {row.Container} slot {row.Slot} is not valid; item {row.ID} could not be loaded and will be pruned by the next snapshot.");
								}
							}
							break;
					}
				}
			}

			/* Abilities and knowledge.
			 *
			 * ONE branch on the controller, not knowledge nested inside abilities. The knowledge
			 * restore used to sit inside `abilityData.Count > 0`, so a character who had bought
			 * templates and effects but not yet crafted anything — every new character, and anyone
			 * saving up for a craft — was handed an empty Knowledge tab on every login. Their rows
			 * were in the database and were fetched; nothing read them. */
			if (character.TryGet(out IAbilityPersistence abilityController))
			{
				if (abilityData != null)
				{
					foreach (CharacterAbilityData ability in abilityData)
					{
						abilityController.RestoreAbility(ability.ID, ability.TemplateID, ability.AbilityEvents, ability.Version, ability.Cooldown);
					}
				}

				RestoreKnownAbilities(character, abilityController, knownAbilityData);
			}

			// Every participant's data (achievements, for one), restored as persisted.
			foreach (CharacterPersistenceParticipant participant in CharacterPersistenceParticipants.All)
			{
				if (ctx.ParticipantData != null && ctx.ParticipantData.TryGetValue(participant, out object fetched))
				{
					participant.Apply(character, fetched);
				}
			}

			// Buffs
			if (buffData != null && buffData.Count > 0 &&
				character.TryGet(out IBuffPersistence buffController))
			{
				float loadTickDelta = (float)Server.NetworkWrapper.NetworkManager.NetworkLoopManager.TickDelta();
				uint loadCurrentTick = Server.NetworkWrapper.NetworkManager.NetworkLoopManager.Tick;
				foreach (CharacterBuffData buff in buffData)
				{
					/* The Buffs module's controller converts the row (and skips a permanent buff's stale row: the
					 * environment re-applies it, the next save deletes the row). No per-buff version to restore: the set is
					 * written whole with the character row, under the row's version. See CharacterSystem.CaptureBuffSet. */
					buffController.RestoreBuff(buff.TemplateID, (float)buff.RemainingTime, (float)buff.TickTime, buff.Stacks, buff.TickCount, loadCurrentTick, loadTickDelta);
				}
			}

			string sceneName = character.SceneName;
			long sceneID = character.SceneHandle;

			// Check if the character is in an instance or not.
			if (character.IsInInstance())
			{
				// Have the player enter the instance.
				sceneName = character.InstanceSceneName;
				sceneID = character.InstanceSceneHandle;
			}

			// Check if the scene is valid, loaded, and cached properly
			if (sceneServerSystem.TryGetSceneInstanceDetails(character.WorldServerID, sceneName, sceneID, out ISceneInstanceDetails instance) &&
				sceneServerSystem.TryLoadSceneForConnection(conn, instance))
			{
				OnAfterLoadCharacter?.Invoke(conn, character);

				// Store the session token now that we've reached the success path.
				// From here, RemoveCharacterConnectionMapping / ServerManager_OnClientAuthenticated
				// will handle cleanup via the SessionTokens dictionary.
				mappingData.SessionTokens[charData.ID] = new CharacterSessionInfo(sessionToken, serverID);
				mappingData.WaitingSceneLoadCharacters.Add(conn, character);
				ArmSceneLoadDeadline(conn.Id);

				// The client has usually acknowledged its start scenes long before this load
				// finished — that acknowledgement is never repeated, so this is the point at
				// which the handshake has to proceed. See startScenesAckedClientIds.
				if (startScenesAckedClientIds.ContainsKey(conn.Id))
				{
					ValidateSceneAndAcknowledge(mappingData, conn, character);
				}
			}
			else
			{
				Log.Debug("CharacterSystem", "Failed to load scene for connection.");

				ReleaseSessionSafely(charData.ID, serverID, sessionToken);

				PersistentPool.StorePooledInstantiated(nob);
				// The instance this character belongs to is not present on this server. The
				// world server will route the retry to one that has it.
				DisconnectWithNotice(conn, DisconnectNoticeReason.SceneUnavailable);
			}
		}

		/// <summary>
		/// Connections that have acknowledged their start scenes, keyed by connection Id.
		/// </summary>
		/// <remarks>
		/// FishNet raises <c>OnClientLoadedStartScenes</c> exactly once per connection, and it
		/// raises it early: the server solicits that acknowledgement from inside
		/// <c>ServerManager.ClientAuthenticated</c>, which runs immediately <em>before</em> the
		/// authenticator's own result event starts the character load. With no global scenes
		/// configured the acknowledgement is one round trip away, while the load is several
		/// database round trips plus a main-thread queue drain — so the acknowledgement normally
		/// arrives first, and it never comes again.
		/// <para>
		/// Keying the whole scene handshake off that single event therefore made world entry a
		/// race with two losing outcomes: an acknowledgement that arrived before the character
		/// was registered found nothing waiting and disconnected a perfectly healthy login, and
		/// a load that finished afterwards had no event left to drive it, so the client sat in
		/// <c>WaitingSceneLoadCharacters</c> holding its session claim until the 90s handshake
		/// timeout. Recording the acknowledgement makes the order irrelevant: whichever of the
		/// two lands second runs <see cref="ValidateSceneAndAcknowledge"/>, and exactly one of
		/// them does, because both run on the main thread.
		/// </para>
		/// <para>
		/// Cleared when the connection stops. A connection Id is reused, and a stale entry would make
		/// the next session on that id believe a handshake it never performed had completed.
		/// </para>
		/// <para>
		/// On Nucleus the acknowledgement is <c>ServerManager.ClientAuthenticated</c> itself: it is raised once per
		/// connection, after the client is placed in the scenes <c>SceneManager.JoinPlacement</c> names, and FishMMO joins
		/// into none (<c>JoinScenePlacement.None</c>), so nothing is left to load. The marker is normally set before the
		/// load starts; recording it still keeps the order irrelevant.
		/// </para>
		/// </remarks>
		private readonly ConcurrentDictionary<uint, byte> startScenesAckedClientIds =
			new ConcurrentDictionary<uint, byte>();

		/// <summary>
		/// Called when a client is authenticated and placed in its join scenes (FishNet's start-scene acknowledgement).
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		private void ServerManager_OnClientAuthenticated(Connection conn)
		{
			if (conn == null)
			{
				return;
			}

			startScenesAckedClientIds[conn.Id] = 0;

			/* No character yet is the ordinary case, not an error.
			 *
			 * This used to disconnect, which meant the server kicked a client for completing the
			 * very first step of world entry on schedule. The character load is still in flight;
			 * it will call ValidateSceneAndAcknowledge itself when it registers, having seen the
			 * marker set above. A load that never arrives is already covered by the residency
			 * watchdog, which is what bounds this window. */
			if (!Server.DataContainerRegistry.TryGet<ICharacterMappingData<Connection>>(out var mappingData) ||
				!mappingData.WaitingSceneLoadCharacters.TryGetValue(conn, out IPlayerCharacter character))
			{
				return;
			}

			ValidateSceneAndAcknowledge(mappingData, conn, character);
		}

		/// <summary>
		/// Confirms the character's scene is genuinely loaded on this server and tells the client
		/// it may begin its own world preload.
		/// </summary>
		/// <remarks>
		/// Runs exactly once per connection, driven by whichever of the start-scene
		/// acknowledgement and the character registration happens second. Both are main-thread
		/// only, so the two cannot interleave and the acknowledgement cannot be sent twice.
		/// </remarks>
		/// <param name="mappingData">Character mapping data.</param>
		/// <param name="conn">Connection whose scene is being validated.</param>
		/// <param name="character">The character waiting to be spawned.</param>
		private void ValidateSceneAndAcknowledge(
			ICharacterMappingData<Connection> mappingData,
			Connection conn,
			IPlayerCharacter character)
		{
			// Get the characters scene
			bool resolvedScene = TryGetCharacterScene(character, out Scene scene);

			// Validate the characters scene.
			if (!resolvedScene ||
				!scene.IsValid() ||
				!scene.isLoaded)
			{
				Log.Debug("CharacterSystem", "Scene is not valid.");

				mappingData.WaitingSceneLoadCharacters.Remove(conn);
				ClearSceneLoadDeadline(conn.Id);

				/* Announce the departure, exactly as the ordinary teardown does.
				 *
				 * OnAfterLoadCharacter has already credited this character to its scene
				 * instance's population, and every path that removes a character debits it again
				 * by raising OnDisconnect. This branch raised nothing: taking the character out
				 * of WaitingSceneLoadCharacters first means the disconnect below reaches
				 * RemoveCharacterConnectionMapping with the connection in neither map, so that
				 * returns immediately. The instance was left permanently over-populated — never
				 * stale, therefore never unloaded, advertising less capacity than it has, and
				 * eventually reading as full while standing empty. */
				DispatchCharacterEvent(OnDisconnect, conn, character, nameof(OnDisconnect));

				TryExtractAndReleaseSession(mappingData, character.ID);

				PersistentPool.StorePooledInstantiated(character.NetworkObject);
				DisconnectWithNotice(conn, DisconnectNoticeReason.SceneUnavailable);
				return;
			}

			Server.NetworkWrapper.Broadcast(conn, new ClientValidatedSceneBroadcast(), Channel.Reliable);
		}

		/// <summary>
		/// Called when a client completely finishes loading into a world scene. Spawns character and sets online status.
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="msg">ClientValidatedSceneBroadcast message.</param>
		/// <param name="channel">Network channel used for the broadcast.</param>
		private void OnClientValidatedSceneBroadcastReceived(Connection conn, ClientValidatedSceneBroadcast msg, Channel channel)
		{
			if (!Server.DataContainerRegistry.TryGet<ICharacterMappingData<Connection>>(out var mappingData))
			{
				return;
			}

			/* Rate-limit only the acknowledgement that actually does work.
			 *
			 * Stamping the limiter before checking WaitingSceneLoadCharacters meant any earlier
			 * broadcast on this connection — a duplicate from a client that acknowledged twice,
			 * or a stale acknowledgement left over from a previous session on a recycled
			 * connection Id — silently swallowed the real one that arrived within the cooldown. The
			 * connection then sat in WaitingSceneLoadCharacters holding its character claim
			 * until the scene handshake timeout disconnected it, which the player experiences as
			 * a loading screen that never ends. A connection with nothing waiting reaches only
			 * a dictionary lookup here, so leaving it unlimited costs nothing.
			 *
			 * Same ordering rule as SceneManager_OnConnectionSceneLoadStateChanged below. */
			if (mappingData.WaitingSceneLoadCharacters.ContainsKey(conn))
			{
				double now2 = MonotonicClock.NowSeconds;
				if (validatedSceneLastTimeByClientId.TryGetValue(conn.Id, out double lastValidated) &&
					now2 - lastValidated < ValidatedSceneBroadcastCooldownSeconds)
				{
					return;
				}
				validatedSceneLastTimeByClientId[conn.Id] = now2;

				// Logged once per entry; the client leaves on its own when the schedule broadcast tells it the server's rate.
				ushort serverTickRate = Server.NetworkWrapper.NetworkManager != null ? (ushort)Server.NetworkWrapper.NetworkManager.NetworkLoopManager.TickRate : (ushort)0;
				if (NetworkSendSchedule.IsTickRateMismatch(serverTickRate, msg.ClientTickRate))
				{
					Log.Warning("CharacterSystem", $"Client {conn.Id}: {NetworkSendSchedule.DescribeTickRateMismatch(serverTickRate, msg.ClientTickRate)}");
				}

				SpawnWaitingCharacter(mappingData, conn);
			}
		}

		/// <summary>
		/// Connections whose client acknowledged its scene before Nucleus reported the client holding it, keyed by
		/// connection Id. <see cref="SceneManager_OnConnectionSceneLoadStateChanged"/> spawns their characters when the
		/// report arrives.
		/// </summary>
		/// <remarks>
		/// A character is spawned to its client only once the client holds its scene (<c>Connection.IsSceneLoaded</c>), and
		/// the acknowledgement does not prove that: a client that gave up waiting on its world sends it anyway. The character
		/// stays in <c>WaitingSceneLoadCharacters</c> meanwhile, so the scene handshake deadline still bounds the wait.
		/// Cleared when the connection stops, for the reason <see cref="startScenesAckedClientIds"/> is.
		/// </remarks>
		private readonly ConcurrentDictionary<uint, byte> validatedSceneWaitingClientIds =
			new ConcurrentDictionary<uint, byte>();

		/// <summary>
		/// Spawns the character a client has acknowledged its scene for, once the client holds that scene, and sets online status.
		/// </summary>
		/// <param name="mappingData">Character mapping data.</param>
		/// <param name="conn">Network connection of the client.</param>
		private void SpawnWaitingCharacter(ICharacterMappingData<Connection> mappingData, Connection conn)
		{
			validatedSceneWaitingClientIds.TryRemove(conn.Id, out _);

			if (mappingData.WaitingSceneLoadCharacters.TryGetValue(conn, out IPlayerCharacter character))
			{
				/* Destroyed while the client loaded (IsGone, not == null: the interface comparison misses a destroyed
				 * object). Activating it threw, the exception got the connection kicked, and the teardown then threw on
				 * the same object before releasing the claim, so the player was locked out until a restart. Take it out
				 * of waiting and hand the claim back here instead; there is nothing left to put in the world. */
				if (IsGone(character))
				{
					mappingData.WaitingSceneLoadCharacters.Remove(conn);
					ClearSceneLoadDeadline(conn.Id);
					LogGoneCharacter(conn, character, "waiting for its client to finish loading");
					if (character != null)
					{
						DispatchCharacterEvent(OnDisconnect, conn, character, nameof(OnDisconnect));
						TryExtractAndReleaseSession(mappingData, character.ID);
					}
					DisconnectWithNotice(conn, DisconnectNoticeReason.CharacterUnavailable);
					return;
				}

				// Not yet in the client's hands: wait for Nucleus's report. See validatedSceneWaitingClientIds.
				if (TryGetCharacterScene(character, out Scene waitingScene) &&
					NetworkScenes.TryGetSceneHandle(waitingScene, out uint waitingSceneHandle) &&
					!conn.IsSceneLoaded(waitingSceneHandle))
				{
					validatedSceneWaitingClientIds[conn.Id] = 0;
					return;
				}

				// Remove the waiting scene load character
				mappingData.WaitingSceneLoadCharacters.Remove(conn);
				ClearSceneLoadDeadline(conn.Id);

				// Add a connection->character map for ease of use
				mappingData.ConnectionCharacters[conn] = character;
				// Add a characterName->character map for ease of use
				mappingData.CharactersByID[character.ID] = character;
				mappingData.CharactersByLowerCaseName[character.CharacterNameLower] = character;
				// Add a worldID<characterID->character> map for ease of use
				if (!mappingData.CharactersByWorld.TryGetValue(character.WorldServerID, out Dictionary<long, IPlayerCharacter> characters))
				{
					mappingData.CharactersByWorld.Add(character.WorldServerID, characters = new Dictionary<long, IPlayerCharacter>());
				}
				characters[character.ID] = character;

				// Get the characters scene
				bool resolvedScene = TryGetCharacterScene(character, out Scene scene);

				// Validate the scene. One Nucleus did not open has no handle, and a character spawned in it would belong to no scene.
				if (!resolvedScene ||
					!scene.IsValid() ||
					!scene.isLoaded ||
					!NetworkScenes.TryGetSceneHandle(scene, out _))
				{
					Log.Debug("CharacterSystem", "Scene is not valid.");

					// Clean up all mappings that were just added
					mappingData.ConnectionCharacters.Remove(conn);
					mappingData.CharactersByID.Remove(character.ID);
					mappingData.CharactersByLowerCaseName.Remove(character.CharacterNameLower);
					if (mappingData.CharactersByWorld.TryGetValue(character.WorldServerID, out var worldChars))
					{
						worldChars.Remove(character.ID);
					}

					/* Same reason as the invalid-scene branch in
					 * ValidateSceneAndAcknowledge: the character was credited to the
					 * scene instance by OnAfterLoadCharacter, the mappings have just been undone
					 * by hand, and the disconnect below therefore finds nothing left to tear
					 * down. Without this the instance keeps a resident it does not have. */
					DispatchCharacterEvent(OnDisconnect, conn, character, nameof(OnDisconnect));

					// Release the session for this character
					TryExtractAndReleaseSession(mappingData, character.ID);

					PersistentPool.StorePooledInstantiated(character.NetworkObject);
					DisconnectWithNotice(conn, DisconnectNoticeReason.SceneUnavailable);
					return;
				}

				// Set the proper physics scene for the character, scene stacking requires separated physics
				character.Motor?.SetPhysicsScene(scene.GetPhysicsScene());

				// Character becomes mortal when loaded into the scene
				if (character.TryGet(out ICharacterDamageController damageController))
				{
					damageController.Immortal = false;
				}

				// No SetActive(true) any more: PersistentPool rents an instance active (FishNet's pooled objects were disabled).

				// Ensure the character is marked as loaded so that controllers can check this flag to prevent actions before the character is fully in the world
				character.EnableFlags(CharacterFlags.IsLoaded);

				/* A player who loads dead (reconnect-while-dead, a scene transfer) is told again by the Combat module's combat
				 * system, which owns the death dialog, on OnSpawnCharacter. */

				// Spawn the nob over the network: into the scene, controlled by the client, with the loaded values
				PersistentPool.Spawn(character.NetworkObject, conn, scene);

				OnSpawnCharacter?.Invoke(conn, character, scene);

				OnConnect?.Invoke(conn, character);

				//Log.Debug("CharacterSystem", character.CharacterName + " has been spawned at: " + character.SceneName + " " + character.Transform.position.ToString());
			}
		}

		/// <summary>
		/// The server's record of a client's scenes changed (Nucleus's <c>SceneManager.ConnectionSceneLoadStateChanged</c>, as
		/// the client reports). A client now holding a scene gets the spawn its acknowledgement waited on (see
		/// <see cref="validatedSceneWaitingClientIds"/>); a client that left a scene is disconnected if it has no character
		/// here (FishNet's <c>ClientScenesUnloadedBroadcast</c>).
		/// </summary>
		/// <param name="conn">Network connection of the client.</param>
		/// <param name="sceneHandle">The scene instance's network handle.</param>
		/// <param name="isLoaded">True when the client now holds the scene.</param>
		private void SceneManager_OnConnectionSceneLoadStateChanged(Connection conn, uint sceneHandle, bool isLoaded)
		{
			// Also raised for every scene of a client that dropped: nothing to do for it here.
			if (conn == null || !conn.IsUsable)
			{
				return;
			}

			if (isLoaded)
			{
				if (validatedSceneWaitingClientIds.ContainsKey(conn.Id) &&
					Server.DataContainerRegistry.TryGet(out ICharacterMappingData<Connection> waitingData))
				{
					SpawnWaitingCharacter(waitingData, conn);
				}
				return;
			}

			// Check whether the connection still has a character BEFORE consulting the rate
			// limiter. A client unloads scenes on the way in as well as on the way out, so the
			// benign entry-time broadcast used to stamp the limiter and then swallow the
			// teleport broadcast that arrived within the next five seconds — leaving the player
			// connected to a scene server that had already released their character, with
			// nothing left to move them on. Teleporters placed near a spawn point hit this
			// every time.
			//
			// WaitingSceneLoadCharacters counts as "still has a character". A connection in
			// that map is mid-handshake: its character is claimed and instantiated but not yet
			// spawned, and the client is actively swapping scenes to get there — so the unload
			// report it sends on the way in is the most ordinary thing it can do. Treating it
			// as "nothing left here" disconnected the client during its own world entry, which
			// released the claim and sent it back around the login loop.
			if (Server.DataContainerRegistry.TryGet<ICharacterMappingData<Connection>>(out var mappingData) &&
				(mappingData.ConnectionCharacters.ContainsKey(conn) ||
				 mappingData.WaitingSceneLoadCharacters.ContainsKey(conn)))
			{
				return;
			}

			// No character: the connection has nothing left to do here and must be sent back to
			// the world server. Rate-limit only this branch, and only to avoid repeating the
			// disconnect for a client that keeps talking while the disconnect settles.
			double now = MonotonicClock.NowSeconds;
			if (sceneUnloadLastTimeByClientId.TryGetValue(conn.Id, out double lastUnload) &&
				now - lastUnload < 5.0)
			{
				return;
			}
			sceneUnloadLastTimeByClientId[conn.Id] = now;

			//Log.Debug($"Connection unloaded scene: {sceneHandle}");

			conn.Kick();
		}

		/// <summary>
		/// Restores a character's ability knowledge: the base abilities and the effects.
		/// </summary>
		/// <remarks>
		/// <para>
		/// <b>Both kinds come out of one table.</b> Every grant path writes to
		/// <c>character_known_ability</c> keyed by template id, whether the id names a base ability
		/// or an ability event. The restore resolved every row as a
		/// base ability template (the Abilities module's) — which an ability event is not; it
		/// derives from <c>Trigger</c> and lives in a different cache — so every effect a character
		/// owned came back null and was dropped. Effects bought from a merchant survived exactly
		/// until the player logged out.
		/// </para>
		/// <para>
		/// Nothing restored here is news to the database, so the dirty mark the learn methods raise
		/// is cleared afterwards. Leaving it set would make the first save after every login
		/// rewrite the character's whole knowledge set.
		/// </para>
		/// </remarks>
		/// <param name="character">The character being loaded.</param>
		/// <param name="abilityController">Its ability controller.</param>
		/// <param name="knownAbilityData">The rows fetched for it.</param>
		private static void RestoreKnownAbilities(IPlayerCharacter character, IAbilityPersistence abilityController,
			IReadOnlyList<CharacterKnownAbilityData> knownAbilityData)
		{
			if (knownAbilityData == null || knownAbilityData.Count == 0)
			{
				abilityController.KnowledgeDirty = false;
				return;
			}

			var templateIDs = new List<int>(knownAbilityData.Count);
			foreach (CharacterKnownAbilityData known in knownAbilityData)
			{
				templateIDs.Add(known.TemplateID);
			}
			var unknown = new List<int>();
			// The controller resolves base templates first, then events, and clears the dirty mark: restored, not learned.
			abilityController.RestoreKnowledge(templateIDs, unknown);

			/* Neither cache has it. Content that was removed, or an addressable that did not load — either way the row
			 * survives untouched and says so once, rather than disappearing on the next save. */
			foreach (int templateID in unknown)
			{
				Log.Warning("CharacterSystem",
					$"Character {character.ID} knows template {templateID}, which this build has not loaded. It stays in the database.");
			}
		}

		/// <summary>
		/// Bundles all pre-fetched character data from the async DB load for main-thread instantiation.
		/// </summary>
		private sealed class CharacterLoadContext
		{
			/// <summary>Network connection of the owning client.</summary>
			public readonly Connection Connection;
			/// <summary>The connection's Id when the load was requested; pooled connections change it when reused.</summary>
			public readonly uint ConnectionId;
			/// <summary>Core character data (name, position, scene, etc.).</summary>
			public readonly CharacterData CharacterData;
			/// <summary>Session ownership token for the claimed character.</summary>
			public readonly Guid SessionToken;
			/// <summary>ID of the server claiming this character session.</summary>
			public readonly long ServerID;
			/// <summary>
			/// Scene name of the instance this character enters, or <c>null</c> when it is not
			/// entering one. Resolved from the character's <c>InstanceID</c> during the load.
			/// </summary>
			public readonly string InstanceSceneName;
			/// <summary>Scene row ID of the instance, or 0 when not entering one.</summary>
			public readonly long InstanceSceneHandle;
			/// <summary>Pre-fetched items, across every container. See <c>CharacterItemData.Container</c>.</summary>
			public readonly IReadOnlyList<CharacterItemData> ItemData;
			/// <summary>Pre-fetched attribute and resource data.</summary>
			public readonly IReadOnlyList<CharacterAttributeData> AttributeData;
			/// <summary>Pre-fetched crafted ability data.</summary>
			public readonly IReadOnlyList<CharacterAbilityData> AbilityData;
			/// <summary>Pre-fetched known base ability data.</summary>
			public readonly IReadOnlyList<CharacterKnownAbilityData> KnownAbilityData;
			/// <summary>What each <see cref="CharacterPersistenceParticipant"/> fetched, for its apply.</summary>
			public readonly IReadOnlyDictionary<CharacterPersistenceParticipant, object> ParticipantData;
			/// <summary>Pre-fetched active buff data.</summary>
			public readonly IReadOnlyList<CharacterBuffData> BuffData;
			/// <summary>Pre-fetched chat mutes, or null when they could not be read (the load fails open).</summary>
			public readonly CharacterChatMuteState? ChatMute;

			/// <summary>
			/// Initializes a new CharacterLoadContext with all pre-fetched character data.
			/// </summary>
			/// <param name="connection">Network connection of the owning client.</param>
			/// <param name="connectionId">The connection's Id when the load was requested.</param>
			/// <param name="characterData">Core character data.</param>
			/// <param name="sessionToken">Session ownership token.</param>
			/// <param name="serverID">Server ID that claimed the session.</param>
			/// <param name="instanceSceneName">Resolved instance scene name, or null.</param>
			/// <param name="instanceSceneHandle">Resolved instance scene handle, or 0.</param>
			/// <param name="itemData">Pre-fetched items, across every container.</param>
			/// <param name="attributeData">Pre-fetched attribute data.</param>
			/// <param name="abilityData">Pre-fetched crafted ability data.</param>
			/// <param name="knownAbilityData">Pre-fetched known ability and ability-event data.</param>
			/// <param name="participantData">What each persistence participant fetched.</param>
			/// <param name="buffData">Pre-fetched active buff data.</param>
			public CharacterLoadContext(
				Connection connection, uint connectionId, CharacterData characterData,
				Guid sessionToken, long serverID,
				string instanceSceneName, long instanceSceneHandle,
				IReadOnlyList<CharacterItemData> itemData,
				IReadOnlyList<CharacterAttributeData> attributeData,
				IReadOnlyList<CharacterAbilityData> abilityData,
				IReadOnlyList<CharacterKnownAbilityData> knownAbilityData,
				IReadOnlyDictionary<CharacterPersistenceParticipant, object> participantData,
				IReadOnlyList<CharacterBuffData> buffData,
				CharacterChatMuteState? chatMute)
			{
				Connection = connection;
				ConnectionId = connectionId;
				CharacterData = characterData;
				SessionToken = sessionToken;
				ServerID = serverID;
				InstanceSceneName = instanceSceneName;
				InstanceSceneHandle = instanceSceneHandle;
				ItemData = itemData;
				AttributeData = attributeData;
				AbilityData = abilityData;
				KnownAbilityData = knownAbilityData;
				ParticipantData = participantData;
				BuffData = buffData;
				ChatMute = chatMute;
			}
		}

	}
}