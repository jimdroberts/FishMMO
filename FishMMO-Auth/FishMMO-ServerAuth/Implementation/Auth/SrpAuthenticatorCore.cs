using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using FishMMO.Auth.Core;
using FishMMO.Auth.Core.Collections;
using FishMMO.Logging;

namespace FishMMO.Auth.Implementation
{
	/// <summary>
	/// Engine-independent SRP-6a authenticator core for LoginServer use.
	/// Extends <see cref="BaseAuthenticatorCore{TConnection}"/> with bounded-channel SRP
	/// verify/proof workers, TOTP two-factor authentication, kick-request tracking, and
	/// per-IP/per-account rate limiting — with no dependency on Unity, FishNet, or any
	/// game-engine type.
	/// <para>
	/// Subclasses provide transport-specific callbacks for broadcasting auth results,
	/// disconnecting connections, resolving IP addresses, and performing database operations.
	/// </para>
	/// </summary>
	/// <typeparam name="TConnection">The type representing a network connection.</typeparam>
	public abstract class SrpAuthenticatorCore<TConnection> : BaseAuthenticatorCore<TConnection>
	{
		#region Constants

		/// <summary>Default number of concurrent SRP verify worker tasks. Configurable via .cfg AuthSrpVerifyWorkerCount.</summary>
		public int VerifyWorkerCount { get; set; } = 2;
		/// <summary>Default number of concurrent SRP proof worker tasks. Configurable via .cfg AuthSrpProofWorkerCount.</summary>
		public int ProofWorkerCount { get; set; } = 2;
		/// <summary>Default maximum pending SRP verify requests in the bounded channel. Configurable via .cfg AuthSrpVerifyChannelCapacity.</summary>
		public int VerifyChannelCapacity { get; set; } = 500;
		/// <summary>Default maximum pending SRP proof requests in the bounded channel. Configurable via .cfg AuthSrpProofChannelCapacity.</summary>
		public int ProofChannelCapacity { get; set; } = 500;

		/// <summary>Maximum unauthenticated connection entries scanned per account manager sweep.</summary>
		private const int AccountManagerSweepMaxScan = 256;
		/// <summary>Maximum unauthenticated connection entries removed per account manager sweep.</summary>
		private const int AccountManagerSweepMaxRemovals = 64;

		/// <summary>Minimum seconds between kick-request submissions for the same account.</summary>
		private const float KickRequestDebounceSeconds = 10f;
		/// <summary>Minimum seconds between SRP auth attempts from the same IP address.</summary>
		private const float IpAuthAttemptDebounceSeconds = 1f;
		/// <summary>Minimum seconds between account-verify debounce entries for the same identifier.
		/// Override to 0 in test subclasses to disable per-username rate limiting between sessions.</summary>
		protected virtual float AccountVerifyDebounceSeconds => 2f;
		/// <summary>Maximum entries in the per-account verify debounce tracker before new entries are rejected.</summary>
		private const int MaxAccountVerifyDebounceEntries = 50_000;

		/// <summary>Maximum entries scanned per rate-limit map cleanup pass.</summary>
		private const int AuthRateLimitCleanupMaxScanPerMap = 256;
		/// <summary>Maximum entries removed per rate-limit map cleanup pass.</summary>
		private const int AuthRateLimitCleanupMaxRemovePerMap = 128;

		/// <summary>Seconds before a cached connection-IP mapping expires from the last-seen cache.</summary>
		private const float ConnectionIpCacheTtlSeconds = 300f;

		/// <summary>Default maximum number of TOTP code verifications running concurrently. Configurable via .cfg AuthMaxConcurrentTotpVerifications.</summary>
		public int MaxConcurrentTotpVerifications { get; set; } = 4;
		/// <summary>Maximum total TOTP attempts allowed per pending state before the connection is dropped.</summary>
		private const int MaxTotpAttempts = 5;
		/// <summary>Maximum TOTP failures tracked per username before that username is locked out.</summary>
		private const int MaxTotpFailuresPerUsername = 15;
		/// <summary>Duration of the per-username TOTP lockout after <see cref="MaxTotpFailuresPerUsername"/> failures.</summary>
		private static readonly TimeSpan TotpUsernameLockoutDuration = TimeSpan.FromMinutes(5);
		/// <summary>Maximum closed windows removed per TOTP username-failure sweep pass.</summary>
		private const int TotpUsernameFailureSweepMaxRemovals = 256;
		/// <summary>Maximum entries retained in the TOTP username-failure tracker.</summary>
		private const int MaxTotpUsernameFailureEntries = 10_000;

		/// <summary>
		/// Maximum SRP proof failures tracked per username before that username is locked out.
		/// Override to 0 in test subclasses to disable the lockout.
		/// </summary>
		/// <remarks>
		/// Higher than the TOTP threshold on purpose. A TOTP code is six digits read off a screen
		/// and typed immediately, so fifteen failures is already generous; a password is typed from
		/// memory by someone who may have several, and locking a legitimate owner out of their own
		/// account is itself a denial of service. Ten failures inside the window is well beyond
		/// ordinary mistyping and far below what guessing needs.
		/// </remarks>
		protected virtual int MaxLoginFailuresPerUsername => 10;
		/// <summary>Duration of the per-username login lockout after <see cref="MaxLoginFailuresPerUsername"/> failures.</summary>
		private static readonly TimeSpan LoginUsernameLockoutDuration = TimeSpan.FromMinutes(15);
		/// <summary>Maximum closed windows removed per login username-failure sweep pass.</summary>
		private const int LoginUsernameFailureSweepMaxRemovals = 256;
		/// <summary>Maximum entries retained in the login username-failure tracker.</summary>
		private const int MaxLoginUsernameFailureEntries = 10_000;

		#endregion

		#region Fields

		/// <summary>Bounded channel for SRP verify requests; decouples network receipt from async processing.</summary>
		private Channel<SrpVerifyRequest<TConnection>>? verifyChannel;
		/// <summary>Bounded channel for SRP proof requests; decouples network receipt from async processing.</summary>
		private Channel<SrpProofRequest<TConnection>>? proofChannel;

		/* The three debounces and the IP cache below are timed on the core's monotonic clock
		 * (NowSeconds), never the host's wall clock. Each is a duration, and on DateTime.UtcNow a
		 * clock stepped back held every key inside its window for the size of the step — an account
		 * refused for two seconds was refused for an hour — while a step forward opened them all. */

		/// <summary>Debounce tracker preventing duplicate or rapid kick requests for the same account.</summary>
		private readonly ExpiringKeyTracker<string> kickRequestDebounceByAccount =
			new ExpiringKeyTracker<string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>Per-IP rate limiter applied at the SRP verify gate to cap authentication attempts.</summary>
		private readonly ExpiringKeyTracker<string> ipAuthDebounce =
			new ExpiringKeyTracker<string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>Per-identifier debounce tracker for account existence/verify lookups.</summary>
		private readonly ExpiringKeyTracker<string> accountVerifyDebounce =
			new ExpiringKeyTracker<string>(StringComparer.OrdinalIgnoreCase);

		/// <summary>Short-lived cache mapping client ID to resolved IP string, avoiding repeated reverse-DNS/normalization calls.</summary>
		private readonly LastSeenCacheTracker<int, string> connectionIpCache = new LastSeenCacheTracker<int, string>();

		/// <summary>SRP-specific account manager for SRP session state storage and retrieval.</summary>
		private ISrpAccountManager<TConnection> srpAccountManager;

		/// <summary>HKDF-derived per-session key used to generate timing-consistent fake SRP salts for non-existent accounts.</summary>
		private byte[]? fakeSaltKey;

		/// <summary>HMAC-SHA256 signing key for auth token generation. Volatile for cross-thread visibility.</summary>
		private volatile byte[]? tokenSigningKey;
		/// <summary>AES-256 master key for decrypting TOTP secrets stored in the database. Volatile for cross-thread visibility.</summary>
		private volatile byte[]? totpMasterKey;

		/// <summary>Per-client-ID TOTP pending state for connections awaiting two-factor verification.</summary>
		private readonly ConcurrentDictionary<int, TotpPendingState> totpPendingStates = new ConcurrentDictionary<int, TotpPendingState>();
		/// <summary>Semaphore limiting the number of concurrent TOTP code verifications to <see cref="MaxConcurrentTotpVerifications"/>.</summary>
		private SemaphoreSlim? totpSemaphore;

		/// <summary>Tracks whether TOTP is enabled for each active connection (by client ID), populated during SRP verify.</summary>
		private readonly ConcurrentDictionary<int, bool> totpEnabledByClientId = new ConcurrentDictionary<int, bool>();
		private readonly ConcurrentDictionary<int, DateTime?> verifyCodeExpiryByClientId = new ConcurrentDictionary<int, DateTime?>();
		/// <summary>
		/// Per-client-ID SMS verification code expiry, recorded at the verify step for an unverified
		/// account. Null means no SMS code has been issued. Read after the proof to decide whether a
		/// fresh SMS code is owed.
		/// </summary>
		private readonly ConcurrentDictionary<int, DateTime?> phoneVerifyCodeExpiryByClientId = new ConcurrentDictionary<int, DateTime?>();

		/// <summary>
		/// The canonical account name behind each connection's sign-in, recorded at the verify step.
		/// </summary>
		/// <remarks>
		/// The client may sign in with an email address, and the database-backed lockout, the beta
		/// gate and the two-factor lockout are all keyed by account NAME. Resolved from the lookup when
		/// the account exists; otherwise the identifier as supplied, so a non-existent account is
		/// asked about exactly like a real one (the database answers "not locked" for both).
		/// </remarks>
		private readonly ConcurrentDictionary<int, string> accountKeyByClientId = new ConcurrentDictionary<int, string>();

		/// <summary>
		/// For an unverified sign-in, what the account is owed once the proof is correct: a refreshed email
		/// code, a refreshed SMS code, a first Discord code. See <see cref="UnverifiedWork"/>.
		/// </summary>
		private readonly ConcurrentDictionary<int, UnverifiedWork> unverifiedWorkByClientId = new ConcurrentDictionary<int, UnverifiedWork>();

		/// <summary>
		/// Per-username TOTP failures inside <see cref="TotpUsernameLockoutDuration"/> of the first,
		/// for lockout enforcement.
		/// </summary>
		private readonly FixedWindowCounter<string> totpUsernameFailures =
			new FixedWindowCounter<string>(TotpUsernameLockoutDuration, StringComparer.OrdinalIgnoreCase);

		/// <summary>
		/// Tracks per-username SRP proof failure counts and first-failure timestamps for
		/// password-guessing lockout enforcement.
		/// </summary>
		/// <remarks>
		/// Password guessing was the one credential in the system with no per-account limit at
		/// all. TOTP has <see cref="totpUsernameFailures"/> and the account-verify code has its
		/// own per-username lockout, but the password was protected only by
		/// <see cref="IpAuthAttemptDebounceSeconds"/> — one attempt per second <i>per IP</i>. That
		/// bounds a single attacker and does nothing whatsoever about a distributed one: a
		/// thousand hosts is a thousand guesses a second against one named account, indefinitely,
		/// with no trace beyond the log.
		/// <para>
		/// Keyed on the username the client supplied, not on an account that was found. Usernames
		/// that do not exist are tracked exactly like ones that do — the SRP verify step already
		/// answers non-existent accounts with a per-username fake salt for precisely this reason,
		/// and a tracker that only counted real accounts would reintroduce the enumeration oracle
		/// that design exists to close, as a timing difference on the eleventh attempt.
		/// </para>
		/// </remarks>
		private readonly FixedWindowCounter<string> loginUsernameFailures =
			new FixedWindowCounter<string>(LoginUsernameLockoutDuration, StringComparer.OrdinalIgnoreCase);

		#endregion

		#region Properties

		/// <summary>
		/// HMAC signing key for token generation. Set by the server system on startup.
		/// If null, token issuance is disabled.
		/// </summary>
		public byte[]? TokenSigningKey
		{
			get => tokenSigningKey;
			set => tokenSigningKey = value;
		}

		/// <summary>
		/// AES-256 master key for decrypting TOTP secrets from the database during login.
		/// Must match the key used by AccountCreationSystem.
		/// </summary>
		public byte[]? TotpMasterKey
		{
			get => totpMasterKey;
			set => totpMasterKey = value;
		}

		/// <summary>
		/// LoginServer database ID, embedded in issued tokens.
		/// </summary>
		public long LoginServerId { get; set; }

		/// <summary>
		/// Database ID of the HMAC signing key used for token generation.
		/// </summary>
		public long TokenSigningKeyId { get; set; }

		/// <summary>
		/// Token validity duration in minutes.
		/// </summary>
		public float TokenExpirationMinutes { get; set; } = 10f;

		#endregion

		#region Constructor

		/// <summary>
		/// Initializes the SRP authenticator core.
		/// </summary>
		/// <param name="accountManager">SRP account manager instance.</param>
		protected SrpAuthenticatorCore(ISrpAccountManager<TConnection> accountManager)
			: base(accountManager)
		{
			srpAccountManager = accountManager ?? throw new ArgumentNullException(nameof(accountManager));
			// The login server's own default: what its verify and proof channels hold between them,
			// where the login queue starts serving players better than admission does. The host
			// recomputes it from the configured channels when AuthMaxPendingConnections is not set.
			MaxPendingAuthConnections = PendingAuthRules.DefaultLoginPendingCap(VerifyChannelCapacity, ProofChannelCapacity);
		}

		#endregion

		#region Worker Lifecycle

		/// <inheritdoc/>
		protected override void InitializeWorkersCore(CancellationToken cancellationToken)
		{
			// Clamp user-configurable values to safe ranges to prevent
			// misconfiguration from breaking the auth pipeline.
			VerifyWorkerCount = Math.Max(1, Math.Min(VerifyWorkerCount, 64));
			ProofWorkerCount = Math.Max(1, Math.Min(ProofWorkerCount, 64));
			VerifyChannelCapacity = PendingAuthRules.ClampSrpChannelCapacity(VerifyChannelCapacity);
			ProofChannelCapacity = PendingAuthRules.ClampSrpChannelCapacity(ProofChannelCapacity);
			MaxConcurrentTotpVerifications = Math.Max(1, Math.Min(MaxConcurrentTotpVerifications, 32));

			fakeSaltKey = CryptoHelper.GenerateKey(CryptoHelper.HmacSha512KeyLength);

			// Pre-warm fake SRP state to prevent first-use timing side-channel.
			_ = SrpService.GetStaticFakeData();

			var fakeData = SrpService.GetStaticFakeData();

			// The fake salt MUST be exactly the same length and character set
			// as a real SRP verifier salt (128-char lowercase hex). A mismatch on either count creates
			// a ciphertext-size or charset oracle that lets an unauthenticated probe distinguish
			// existing from non-existing accounts. Probe a representative set of usernames covering
			// extremes (very short, very long, single-character, all-digit) so a regression that
			// depends on input length or content surfaces at startup rather than via a covert
			// timing side-channel in production.
			string[] probeUsernames = new[]
			{
				"__startup_length_check__",
				"a",
				"ab",
				"abc",
				"x",
				"0",
				"longuser_name_123",
				"verylongusernameforprobetesting_padding_padding_padding"
			};

			int expectedLength = fakeData.Salt.Length;
			foreach (string probe in probeUsernames)
			{
				string derived = SrpService.DerivePerUsernameFakeSalt(probe, fakeSaltKey);
				if (derived == null || derived.Length != expectedLength)
				{
					string msg = $"Fake salt length mismatch \u2014 DerivePerUsernameFakeSalt(\"{probe}\") produced {derived?.Length ?? -1} chars, expected {expectedLength}. " +
						"This would create a ciphertext-size oracle leaking account existence.";
					_ = Log.Error(LogPrefix, msg);
					throw new InvalidOperationException(msg);
				}
				// Charset: lowercase hex digits only. Any other character (uppercase, punctuation,
				// whitespace) likewise leaks via the encoded response.
				for (int i = 0; i < derived.Length; i++)
				{
					char c = derived[i];
					bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
					if (!isHex)
					{
						string msg = $"Fake salt charset violation \u2014 DerivePerUsernameFakeSalt(\"{probe}\") produced non-lowercase-hex char '{c}' at index {i}.";
						_ = Log.Error(LogPrefix, msg);
						throw new InvalidOperationException(msg);
					}
				}
			}

			// Startup validation: TotpMasterKey must be a valid 32-byte AES-256 key.
			// If the master key is missing or misconfigured, TOTP verification silently fails
			// for existing accounts (they cannot log in) and new accounts never get TOTP setup.
			// A hard error at startup ensures the operator is immediately aware, rather than
			// discovering the issue through support tickets about accounts unable to log in.
			byte[]? totpKeySnapshot = totpMasterKey;
			if (totpKeySnapshot == null || totpKeySnapshot.Length != 32)
			{
				string msg = $"TotpMasterKey is {(totpKeySnapshot == null ? "null" : $"length {totpKeySnapshot.Length} (expected 32)")}. " +
					"TOTP two-factor authentication will be completely unavailable. " +
					"Set TotpMasterKey to a valid 32-byte AES-256 key before calling InitializeWorkers, " +
					"or disable TOTP enforcement in configuration if 2FA is not required.";
				_ = Log.Error(LogPrefix, msg);
				throw new InvalidOperationException(msg);
			}

			totpSemaphore = new SemaphoreSlim(MaxConcurrentTotpVerifications, MaxConcurrentTotpVerifications);

			verifyChannel = Channel.CreateBounded<SrpVerifyRequest<TConnection>>(new BoundedChannelOptions(VerifyChannelCapacity)
			{
				FullMode = BoundedChannelFullMode.DropWrite,
				SingleReader = false,
				SingleWriter = false
			});

			proofChannel = Channel.CreateBounded<SrpProofRequest<TConnection>>(new BoundedChannelOptions(ProofChannelCapacity)
			{
				FullMode = BoundedChannelFullMode.DropWrite,
				SingleReader = false,
				SingleWriter = false
			});

			for (int i = 0; i < VerifyWorkerCount; i++)
			{
				int workerId = i + 1;
				_ = ProcessSrpVerifyRequestsAsync(cancellationToken, workerId);
			}

			for (int i = 0; i < ProofWorkerCount; i++)
			{
				int workerId = i + 1;
				_ = ProcessSrpProofRequestsAsync(cancellationToken, workerId);
			}

			_ = Log.Debug(LogPrefix, $"SRP workers initialized (Verify={VerifyWorkerCount}, Proof={ProofWorkerCount})");
		}

		/// <inheritdoc/>
		protected override void ShutdownWorkersCore()
		{
			verifyChannel?.Writer.TryComplete();
			proofChannel?.Writer.TryComplete();
			verifyChannel = null;
			proofChannel = null;

			if (fakeSaltKey != null)
			{
				CryptographicOperations.ZeroMemory(fakeSaltKey);
				fakeSaltKey = null;
			}

			if (tokenSigningKey != null)
			{
				CryptographicOperations.ZeroMemory(tokenSigningKey);
				tokenSigningKey = null;
			}

			if (totpMasterKey != null)
			{
				CryptographicOperations.ZeroMemory(totpMasterKey);
				totpMasterKey = null;
			}

			totpPendingStates.Clear();
			totpEnabledByClientId.Clear();
			verifyCodeExpiryByClientId.Clear();
			phoneVerifyCodeExpiryByClientId.Clear();
			accountKeyByClientId.Clear();
			unverifiedWorkByClientId.Clear();
			totpUsernameFailures.Clear();
			loginUsernameFailures.Clear();
			totpSemaphore?.Dispose();
			totpSemaphore = null;
			kickRequestDebounceByAccount.Clear();
			ipAuthDebounce.Clear();
			accountVerifyDebounce.Clear();
			connectionIpCache.Clear();
		}

		#endregion

		#region Periodic Sweeps

		/// <inheritdoc/>
		protected override void OnAuthSweep()
		{
			SweepStaleUnauthenticatedAccountState();
			SweepExpiredTotpUsernameFailures();
			SweepExpiredLoginUsernameFailures();
		}

		/// <summary>
		/// Invokes the SRP account manager sweep to purge stale unauthenticated connections.
		/// </summary>
		private void SweepStaleUnauthenticatedAccountState()
		{
			srpAccountManager.SweepUnauthenticatedConnections(
				TimeSpan.FromSeconds(AuthStaleTtlSeconds),
				IsConnectionAuthenticated,
				AccountManagerSweepMaxScan,
				AccountManagerSweepMaxRemovals);
		}

		/// <summary>
		/// Sweeps closed per-username TOTP failure windows to keep the tracker bounded.
		/// </summary>
		/// <remarks>
		/// Head-first over windows in the order they opened, so every closed window is reached,
		/// oldest first, and a pass with nothing closed costs one lock. The sweep this replaced
		/// enumerated the first 64 entries of a dictionary on every pass; enumeration always
		/// starts in the same place, so under a distributed attack the entries behind the first
		/// 64 live ones were never removed, the tracker filled to
		/// <see cref="MaxTotpUsernameFailureEntries"/>, and every username after that went
		/// untracked — the lockout switched itself off exactly when it was needed. Closed windows
		/// never count toward a lockout whether or not the sweep has reached them yet, so the
		/// sweep only reclaims memory.
		/// </remarks>
		private void SweepExpiredTotpUsernameFailures()
		{
			totpUsernameFailures.SweepExpired(NowSeconds, TotpUsernameFailureSweepMaxRemovals);
		}

		/// <summary>
		/// Sweeps closed per-username login failure windows; see
		/// <see cref="SweepExpiredTotpUsernameFailures"/>.
		/// </summary>
		private void SweepExpiredLoginUsernameFailures()
		{
			loginUsernameFailures.SweepExpired(NowSeconds, LoginUsernameFailureSweepMaxRemovals);
		}

		/// <inheritdoc/>
		public override bool IsWorkerIdle =>
			(verifyChannel?.Reader.Completion.IsCompleted ?? true) &&
			(proofChannel?.Reader.Completion.IsCompleted ?? true);

		/// <summary>
		/// Sweeps the kick-request debounce and auth rate-limit trackers.
		/// Call from the hosting environment's per-tick update alongside <see cref="BaseAuthenticatorCore{TConnection}.Tick"/>.
		/// </summary>
		public void TickRateLimits()
		{
			double now = NowSeconds;
			kickRequestDebounceByAccount.SweepExpired(now, AuthRateLimitCleanupMaxScanPerMap, AuthRateLimitCleanupMaxRemovePerMap);
			ipAuthDebounce.SweepExpired(now, AuthRateLimitCleanupMaxScanPerMap, AuthRateLimitCleanupMaxRemovePerMap);
			accountVerifyDebounce.SweepExpired(now, AuthRateLimitCleanupMaxScanPerMap, AuthRateLimitCleanupMaxRemovePerMap);
			connectionIpCache.SweepExpired(now, TimeSpan.FromSeconds(ConnectionIpCacheTtlSeconds), AuthRateLimitCleanupMaxScanPerMap, AuthRateLimitCleanupMaxRemovePerMap);
		}

		#endregion

		#region Connection State

		/// <inheritdoc/>
		protected override void OnPurgeConnectionState(TConnection conn)
		{
			int clientId = GetConnectionClientId(conn);
			totpPendingStates.TryRemove(clientId, out _);
			totpEnabledByClientId.TryRemove(clientId, out _);
			verifyCodeExpiryByClientId.TryRemove(clientId, out _);
			phoneVerifyCodeExpiryByClientId.TryRemove(clientId, out _);
			accountKeyByClientId.TryRemove(clientId, out _);
			unverifiedWorkByClientId.TryRemove(clientId, out _);
			connectionIpCache.Remove(clientId);
		}

		#endregion

		#region UDP Receiver Gates

		/// <summary>
		/// Gate for an incoming SRP verify request. Validates connection state, applies rate limits,
		/// and enqueues for async processing. No decryption or database work occurs here.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <param name="encryptedUsername">Encrypted username bytes.</param>
		/// <param name="encryptedPublicEphemeral">Encrypted public ephemeral bytes.</param>
		/// <param name="seq">Broadcast sequence number.</param>
		public void OnSrpVerifyReceived(TConnection conn, byte[] encryptedUsername, byte[] encryptedPublicEphemeral, uint seq)
		{
			if (IsConnectionAuthenticated(conn))
			{
				DisconnectConnection(conn, graceful: true);
				return;
			}

			string ipAddress = ResolveAndCacheIp(conn);
			if (!TryBeginIpAuthAttempt(ipAddress))
			{
				BroadcastAuthResult(conn, ClientAuthenticationResult.ServerBusy, reliable: true);
				return;
			}

			if (!AccountManager.TryAdvanceAuthState(conn, AuthState.Handshake, AuthState.VerifyPending))
				return;

			if (!AccountManager.GetConnectionEncryptionData(conn, out ConnectionEncryptionData encryptionData))
			{
				PurgeConnectionAuthState(conn, disconnect: false);
				DisconnectConnection(conn, graceful: true);
				return;
			}

			if (encryptedUsername == null || encryptedUsername.Length == 0 || encryptedUsername.Length > CryptoHelper.MaxSrpPayloadBytes ||
				encryptedPublicEphemeral == null || encryptedPublicEphemeral.Length == 0 || encryptedPublicEphemeral.Length > CryptoHelper.MaxSrpPayloadBytes)
			{
				PurgeConnectionAuthState(conn, disconnect: true);
				return;
			}

			// Taken here, not by the worker: the wait in the channel is long enough for this client to leave.
			int connectionId = GetConnectionClientId(conn);
			var request = new SrpVerifyRequest<TConnection>(conn, connectionId, encryptedUsername, encryptedPublicEphemeral, encryptionData.CloneForAsyncWorker(), seq);

			if (verifyChannel == null || !verifyChannel.Writer.TryWrite(request))
			{
				AccountManager.TryAdvanceAuthState(conn, AuthState.VerifyPending, AuthState.Handshake);
				BroadcastAuthResult(conn, ClientAuthenticationResult.ServerBusy, reliable: true);
			}
		}

		/// <summary>
		/// Gate for an incoming SRP proof request. Validates connection state and enqueues for async processing.
		/// No decryption or SRP math occurs here.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <param name="encryptedProof">Encrypted proof bytes.</param>
		/// <param name="seq">Broadcast sequence number.</param>
		public void OnSrpProofReceived(TConnection conn, byte[] encryptedProof, uint seq)
		{
			if (IsConnectionAuthenticated(conn))
			{
				DisconnectConnection(conn, graceful: true);
				return;
			}

			AuthState priorState;
			if (AccountManager.TryAdvanceAuthState(conn, AuthState.WaitingForProof, AuthState.ProofPending))
				priorState = AuthState.WaitingForProof;
			else if (AccountManager.TryAdvanceAuthState(conn, AuthState.VerifyPending, AuthState.ProofPending))
				priorState = AuthState.VerifyPending;
			else
				return;

			if (!AccountManager.GetConnectionEncryptionData(conn, out ConnectionEncryptionData encryptionData))
			{
				PurgeConnectionAuthState(conn, disconnect: false);
				DisconnectConnection(conn, graceful: true);
				return;
			}

			if (encryptedProof == null || encryptedProof.Length == 0 || encryptedProof.Length > CryptoHelper.MaxSrpPayloadBytes)
			{
				PurgeConnectionAuthState(conn, disconnect: true);
				return;
			}

			// Taken here, not by the worker: see OnSrpVerifyReceived.
			int connectionId = GetConnectionClientId(conn);
			var request = new SrpProofRequest<TConnection>(conn, connectionId, encryptedProof, encryptionData.CloneForAsyncWorker(), seq);

			if (proofChannel == null || !proofChannel.Writer.TryWrite(request))
			{
				AccountManager.TryAdvanceAuthState(conn, AuthState.ProofPending, priorState);
				BroadcastAuthResult(conn, ClientAuthenticationResult.ServerBusy, reliable: true);
			}
		}

		/// <summary>
		/// Gate for an incoming TOTP verification code. Validates state, applies rate limits,
		/// and dispatches async processing.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <param name="encryptedCode">Encrypted TOTP code bytes.</param>
		/// <param name="seq">Broadcast sequence number.</param>
		public void OnTwoFactorVerifyReceived(TConnection conn, byte[] encryptedCode, uint seq)
		{
			if (conn == null || !IsConnectionActive(conn))
				return;

			int clientId = GetConnectionClientId(conn);

			if (!totpPendingStates.TryGetValue(clientId, out TotpPendingState pendingState))
			{
				DisconnectConnection(conn, graceful: true);
				return;
			}

			if (!ConnectionIdentity.Same(pendingState.Connection, conn))
			{
				totpPendingStates.TryRemove(clientId, out _);
				DisconnectConnection(conn, graceful: true);
				return;
			}

			/* No TTL refresh here: the connection is on its two-factor window, which only a code
			 * that is actually checked may restart (ResumeAuthentication, below). A refresh at this
			 * point would also have let a message the semaphore turns away buy time without
			 * spending an attempt. */

			if (encryptedCode == null || encryptedCode.Length > CryptoHelper.MaxSrpPayloadBytes)
			{
				totpPendingStates.TryRemove(clientId, out _);
				PurgeConnectionAuthState(conn, disconnect: true);
				return;
			}

			// Per-username lockout check
			string? userKey = pendingState.Username?.ToLowerInvariant();
			// A closed window reads as zero, so the lockout clears itself on time whether or not
			// the periodic sweep has reached the entry yet.
			double lockoutNow = NowSeconds;
			if (userKey != null && totpUsernameFailures.GetCount(userKey, lockoutNow) >= MaxTotpFailuresPerUsername)
			{
				/* Named, like the database lock: the password is already proven on this
				 * connection, so saying the step is locked tells nobody anything they could not
				 * learn by being the account's owner. It used to close the connection without a
				 * word, which the client could only report as a dropped connection. */
				totpPendingStates.TryRemove(clientId, out _);
				RejectAndPurge(conn, clientId, ClientAuthenticationResult.TwoFactorLocked,
					RetryAfterSecondsFrom(totpUsernameFailures.SecondsUntilClose(userKey, lockoutNow)));
				return;
			}

			var sem = totpSemaphore;
			if (sem == null)
			{
				totpPendingStates.TryRemove(clientId, out _);
				PurgeConnectionAuthState(conn, disconnect: true);
				return;
			}
			if (!sem.Wait(TimeSpan.Zero))
			{
				// Not counted, so the prompt's window runs on unchanged.
				BroadcastAuthResult(conn, ClientAuthenticationResult.TwoFactorInvalid, reliable: true);
				return;
			}

			// NOTE: Interlocked.Increment after semaphore check allows at most MaxTotpAttempts+1 under race.
			// The semaphore limits concurrency to MaxConcurrentTotpVerifications, bounding the overcount.
			int attempts = Interlocked.Increment(ref pendingState.Attempts);
			if (attempts > MaxTotpAttempts)
			{
				/* Reachable only by a code sent while the last allowed one was still being
				 * checked; RepromptOrDrop ends the sign-in once that one is answered. This code is
				 * past the limit, and its answer says so rather than closing the connection mutely. */
				sem.Release();
				totpPendingStates.TryRemove(clientId, out _);
				RejectAndPurge(conn, clientId, ClientAuthenticationResult.TwoFactorExpired);
				return;
			}

			// A counted code is being checked: machine work again, bounded by the progress TTL until
			// the answer comes back — success, or a re-prompt with a fresh window.
			ResumeAuthentication(conn);

			_ = Task.Run(async () =>
			{
				try
				{
					await ProcessTwoFactorVerifyAsync(conn, clientId, encryptedCode, seq, pendingState);
				}
				catch (Exception ex)
				{
					await Log.Error(LogPrefix, $"TOTP verify error: {ex}");
					// Nothing for an object that has gone to another client: see IsConnectionActive(TConnection, int).
					if (GetConnectionClientId(conn) == clientId)
					{
						totpPendingStates.TryRemove(clientId, out _);
						EnqueueMainThread(conn, () =>
						{
							if (IsConnectionActive(conn, clientId)) DisconnectConnection(conn, graceful: false);
						});
						PurgeConnectionAuthState(conn, disconnect: false);
					}
				}
				finally
				{
					sem.Release();
				}
			});
		}

		#endregion

		#region Async Workers

		/// <summary>
		/// Long-running worker that reads <see cref="SrpVerifyRequest{TConnection}"/> items from
		/// <see cref="verifyChannel"/> and dispatches them to <see cref="ProcessSrpVerifyAsync"/>.
		/// </summary>
		/// <param name="cancellationToken">Token used to request graceful worker exit.</param>
		/// <param name="workerId">Human-readable worker index for log messages.</param>
		private async Task ProcessSrpVerifyRequestsAsync(CancellationToken cancellationToken, int workerId)
		{
			await Log.Debug(LogPrefix, $"SRP Verify worker {workerId} started");
			try
			{
				await foreach (var request in verifyChannel!.Reader.ReadAllAsync(CancellationToken.None))
				{
					if (cancellationToken.IsCancellationRequested) break;
					try
					{
						await ProcessSrpVerifyAsync(request);
					}
					catch (Exception ex)
					{
						await Log.Error(LogPrefix, $"Verify worker {workerId} error: {ex}");
					}
				}
			}
			catch (Exception ex) when (!(ex is OperationCanceledException))
			{
				await Log.Error(LogPrefix, $"Verify worker {workerId} unexpected error: {ex}");
			}
			await Log.Debug(LogPrefix, $"SRP Verify worker {workerId} stopped");
		}

		/// <summary>
		/// Long-running worker that reads <see cref="SrpProofRequest{TConnection}"/> items from
		/// <see cref="proofChannel"/> and dispatches them to <see cref="ProcessSrpProofAsync"/>.
		/// </summary>
		/// <param name="cancellationToken">Token used to request graceful worker exit.</param>
		/// <param name="workerId">Human-readable worker index for log messages.</param>
		private async Task ProcessSrpProofRequestsAsync(CancellationToken cancellationToken, int workerId)
		{
			await Log.Debug(LogPrefix, $"SRP Proof worker {workerId} started");
			try
			{
				await foreach (var request in proofChannel!.Reader.ReadAllAsync(CancellationToken.None))
				{
					if (cancellationToken.IsCancellationRequested) break;
					try
					{
						await ProcessSrpProofAsync(request);
					}
					catch (Exception ex)
					{
						await Log.Error(LogPrefix, $"Proof worker {workerId} error: {ex}");
					}
				}
			}
			catch (Exception ex) when (!(ex is OperationCanceledException))
			{
				await Log.Error(LogPrefix, $"Proof worker {workerId} unexpected error: {ex}");
			}
			await Log.Debug(LogPrefix, $"SRP Proof worker {workerId} stopped");
		}

		#endregion

		#region SRP Processing

		/// <summary>
		/// Decrypts and validates the SRP verify fields, performs account lookup, generates
		/// the server ephemeral, and broadcasts the verify response to the client.
		/// Runs on an async worker thread — no main-thread access without <see cref="EnqueueMainThread"/>.
		/// </summary>
		/// <param name="request">The dequeued SRP verify request.</param>
		private async Task ProcessSrpVerifyAsync(SrpVerifyRequest<TConnection> request)
		{
			TConnection conn = request.Connection;
			/* A host may pool its connection objects and hand this one to a client who connected after
			 * this one left, under a new client ID. From then on the work below is dropped without a word:
			 * see IsConnectionActive(TConnection, int). */
			int connectionId = request.ConnectionId;
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}
			// Ghost-connection guard: the client may have disconnected while
			// this request was queued in the bounded channel. Bail early to
			// avoid wasted DB queries and crypto on a dead connection.
			if (!IsConnectionActive(conn))
			{
				PurgeConnectionAuthState(conn, disconnect: false);
				return;
			}
			ClientAuthenticationResult result;
			bool waitingForProof = false;

			string? username;
			string? publicEphemeral;
			uint seq = request.Seq;

			try
			{
				if (!SrpService.TryDecryptVerifyFields(
					request.EncryptedUsername, request.EncryptedPublicEphemeral,
					request.EncryptionData, seq, out username, out publicEphemeral))
				{
					await Log.Warning(LogPrefix, "SRP verify field decryption failed.");
					RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
					return;
				}
			}
			catch (CryptographicException)
			{
				await Log.Warning(LogPrefix, "AES decryption/authentication failed for SRP verify.");
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}

			// Lowercased on receipt as well as by the client, so every lookup, lockout key and log
			// line below sees one spelling whatever the client sent. See SrpIdentity.
			username = SrpIdentity.NormalizeIdentifier(username!);

			bool isEmail = username.Contains('@');

			if (isEmail)
			{
				if (!IsAllowedEmailUsername(username))
				{
					RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
					return;
				}
			}
			else
			{
				if (!IsAllowedUsername(username))
				{
					RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
					return;
				}
			}

			if (!TryBeginAccountVerifyAttempt(username))
			{
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.ServerBusy);
				return;
			}

			try
			{
				SrpAccountLookupResult lookupResult = await FetchAccountForLoginAsync(username, isEmail);
				if (GetConnectionClientId(conn) != connectionId)
				{
					return;
				}
				RefreshAuthTtl(conn);

				/* The lookup could not reach the database. Answered as ServerBusy, not by the
				 * fake-salt path below: that path is for an account that does not exist, and taking
				 * it here told a player whose password was right that it was wrong, counted the fault
				 * against the username's failure limits, and could lock the account out during a
				 * database blip (issue #267). ServerBusy does not depend on the account, so it is no
				 * enumeration oracle — an attacker cannot choose which lookups fail. */
				if (!lookupResult.IsSuccess && lookupResult.IsServerError)
				{
					RejectAndPurge(conn, connectionId, ClientAuthenticationResult.ServerBusy);
					return;
				}

				string salt;
				string verifier;
				AccessLevel accessLevel;
				// Carry the unverified flag through the SRP exchange instead of
				// short-circuiting here: an early AccountUnverified reject leaks
				// "this username exists" to anyone who can guess account names.
				// We instead let the client complete the M1 proof against the
				// real verifier; a wrong password still returns the same
				// InvalidUsernameOrPassword as for any non-existent account, and
				// only a correct password reveals AccountUnverified (which is
				// useful information to the legitimate owner anyway).
				bool isUnverified = false;

				// Guard: fakeSaltKey must have been initialized by InitializeWorkersCore.
				// If it is null, the server was started without calling InitializeWorkers,
				// which is a fatal configuration error.
				if (fakeSaltKey == null)
				{
					throw new InvalidOperationException(
						"fakeSaltKey is null \u2014 InitializeWorkersCore was not called before processing SRP verify requests. " +
						"This is a fatal configuration error. Ensure the authenticator's InitializeWorkers is called during server startup.");
				}

				accountKeyByClientId[GetConnectionClientId(conn)] =
					lookupResult.IsSuccess && !string.IsNullOrEmpty(lookupResult.AccountName) ? lookupResult.AccountName! : username!;

				if (!lookupResult.IsSuccess)
				{
					salt = SrpService.DerivePerUsernameFakeSalt(username!, fakeSaltKey);
					verifier = SrpService.GetStaticFakeData().Verifier;
					accessLevel = AccessLevel.Player;
					await Log.Debug(LogPrefix, $"Using fake SRP state for non-existent account '{username}'.");
				}
				else
				{
					if (!lookupResult.IsVerified)
					{
						if (isEmail)
						{
							// Email-based login of an unverified account still uses
							// fake state: revealing "this *email* exists in the system"
							// is a stronger privacy leak than the same fact about a
							// username, since emails are reused across services.
							salt = SrpService.DerivePerUsernameFakeSalt(username!, fakeSaltKey);
							verifier = SrpService.GetStaticFakeData().Verifier;
							accessLevel = AccessLevel.Player;
							await Log.Debug(LogPrefix, "Using fake SRP state for unverified email-based login.");
						}
						else
						{
							// Username-based unverified account: use the real salt+verifier
							// so the client can prove knowledge of the password; the
							// AccountUnverified result is only sent if the proof succeeds
							// (see ProcessSrpProofAsync).
							salt = lookupResult.Salt;
							verifier = lookupResult.Verifier;
							accessLevel = lookupResult.AccessLevel;
							isUnverified = true;
							// Cache the verify-code expiry on this branch too. ProcessSrpProofAsync
							// reads it to decide whether to issue a fresh code, and that decision is
							// only ever reached for an unverified account — recording the expiry
							// solely on the verified branch below left the lookup permanently empty,
							// so an expired code could never be refreshed by attempting to log in.
							verifyCodeExpiryByClientId[GetConnectionClientId(conn)] = lookupResult.VerifyCodeExpiresUtc;
							phoneVerifyCodeExpiryByClientId[GetConnectionClientId(conn)] = lookupResult.PhoneVerifyCodeExpiresUtc;
							unverifiedWorkByClientId[GetConnectionClientId(conn)] =
								(lookupResult.EmailVerificationPending ? UnverifiedWork.EmailCode : UnverifiedWork.None) |
								(lookupResult.PhoneVerificationPending ? UnverifiedWork.SmsCode : UnverifiedWork.None) |
								(lookupResult.DiscordVerificationCodeOwed ? UnverifiedWork.DiscordCode : UnverifiedWork.None);
							await Log.Debug(LogPrefix, "Carrying real SRP state for unverified username-based login; AccountUnverified deferred until after M1.");
						}
					}
					else
					{
						salt = lookupResult.Salt;
						verifier = lookupResult.Verifier;
						accessLevel = lookupResult.AccessLevel;
						totpEnabledByClientId[GetConnectionClientId(conn)] = lookupResult.TotpEnabled;
						verifyCodeExpiryByClientId[GetConnectionClientId(conn)] = lookupResult.VerifyCodeExpiresUtc;
					}
				}

				// Checked again after the log writes above.
				if (GetConnectionClientId(conn) != connectionId)
				{
					return;
				}

				result = ClientAuthenticationResult.SrpVerify;

				if (!srpAccountManager.AddConnectionAccount(conn, username!, publicEphemeral!, salt, verifier, accessLevel, isUnverified))
				{
					RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
					return;
				}

				string? srpSalt = null;
				string? srpPublicServerEphemeral = null;

				if (AccountManager.TryAdvanceAuthState(conn, AuthState.WaitingForProof, AuthState.WaitingForProof, (a) =>
				{
					srpSalt = a.SrpData?.Salt;
					srpPublicServerEphemeral = a.SrpData?.ServerEphemeral?.Public;
					return true;
				}))
				{
					byte[] encryptedSalt;
					byte[] encryptedPublicServerEphemeral;
					try
					{
						SrpService.EncryptVerifyResponse(srpSalt!, srpPublicServerEphemeral!, request.EncryptionData, out encryptedSalt, out encryptedPublicServerEphemeral);
					}
					catch (CryptographicException ex)
					{
						await Log.Error(LogPrefix, $"AES encryption failed for SRP response: {ex.Message}");
						RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
						return;
					}

					waitingForProof = true;
					EnqueueMainThread(conn, () =>
					{
						if (IsConnectionActive(conn, connectionId)) BroadcastSrpVerifyResponse(conn, encryptedSalt, encryptedPublicServerEphemeral);
					});
					return;
				}

				result = ClientAuthenticationResult.InvalidUsernameOrPassword;
			}
			catch (Exception ex)
			{
				await Log.Error(LogPrefix, $"Error during SRP verify: {ex}");
				result = ClientAuthenticationResult.ServerBusy;
			}

			// SAFETY: PurgeConnectionAuthState is called here on the async worker thread.
			// It zeroes the per-connection encryption keys (AES-GCM key, sequence counters)
			// via AccountManager.RemoveConnectionAccount. The EnqueueMainThread callback above
			// does NOT reference the encryption data — it uses only a pre-computed result
			// code (ClientAuthenticationResult) and calls DisconnectConnection, both of
			// which are safe after key zeroing. No encrypted payload is constructed in
			// this error path; any prior encrypted output was already pre-computed and
			// sent before this point.
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}
			EnqueueMainThread(conn, () =>
			{
				if (IsConnectionActive(conn, connectionId))
				{
					BroadcastAuthResult(conn, result, reliable: true);
					DisconnectConnection(conn, graceful: false);
				}
			});

			if (!waitingForProof)
			{
				PurgeConnectionAuthState(conn, disconnect: false);
			}
		}

		/// <summary>
		/// Verifies the client SRP proof, performs online-check and kick-request logic, issues
		/// the auth token, and broadcasts the SRP success response.
		/// Runs on an async worker thread — no main-thread access without <see cref="EnqueueMainThread"/>.
		/// </summary>
		/// <param name="request">The dequeued SRP proof request.</param>
		private async Task ProcessSrpProofAsync(SrpProofRequest<TConnection> request)
		{
			TConnection conn = request.Connection;

			// Dropped without a word once the object has gone to another client: see IsConnectionActive(TConnection, int).
			int connectionId = request.ConnectionId;
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}

			// Ghost-connection guard: bail early if the client disconnected
			// while this request was queued in the bounded channel.
			if (!IsConnectionActive(conn))
			{
				PurgeConnectionAuthState(conn, disconnect: false);
				return;
			}

			if (request.EncryptionData == null)
			{
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}

			string clientProof;
			try
			{
				clientProof = SrpService.DecryptProof(request.EncryptedClientProof, request.EncryptionData, request.Seq);
			}
			catch (CryptographicException)
			{
				await Log.Warning(LogPrefix, "AES decryption/authentication failed for client proof.");
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}

			string? serverProof = null;
			string? username = null;
			AccessLevel accessLevel = AccessLevel.Player;
			bool isUnverified = false;

			// Phase 1: Read AccountData under the lock to get the SrpData reference.
			// We must NOT call GetProof() inside the lock — that method performs
			// 2048-bit modular exponentiation (CPU-bound, ~2-10ms). Holding the
			// global SyncRoot during that time blocks ALL other connections from
			// registering encryption data, advancing auth state, or disconnecting.
			ServerSrpData? srpDataSnapshot = null;
			if (!AccountManager.GetConnectionAccountData(conn, out AccountData? accountData) ||
				accountData == null ||
				accountData.SrpData == null ||
				accountData.AuthState != AuthState.ProofPending)
			{
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}
			srpDataSnapshot = accountData.SrpData;
			username = accountData.SrpData.UserName;
			accessLevel = accountData.AccessLevel;
			isUnverified = accountData.IsUnverified;
			int proofClientId = GetConnectionClientId(conn);
			string accountKey = accountKeyByClientId.TryGetValue(proofClientId, out string? resolvedKey) && !string.IsNullOrEmpty(resolvedKey)
				? resolvedKey
				: username;

			/* Per-account password lockout. Checked here, at the proof, rather than at the verify
			 * step: verify is where the fake-salt timing equalisation lives, and refusing early
			 * would have made a locked-out account answer measurably faster than an ordinary one.
			 * The refusal is byte-for-byte the same as a wrong password —
			 * InvalidUsernameOrPassword through RejectAndPurge — so it says nothing about whether
			 * the account exists, whether the password was right, or that a lockout is in force.
			 * An attacker who tripped it already knows they did; nobody else learns anything. */
			if (IsLoginUsernameLockedOut(username))
			{
				await Log.Warning(LogPrefix, "Refused an SRP proof for a username that is locked out after repeated failures.");
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}

			/* The shared, database-backed lockout: the one every login server and the Control Panel
			 * count against together. Same place and same answer as the in-memory lock above — the
			 * proof is NOT evaluated, so a locked account learns nothing about whether this guess
			 * was right, and the refusal is the wrong-password refusal byte for byte. A locked
			 * attempt is not counted again: the lock already says everything a count would. */
			if (await IsLoginLockedSafeAsync(accountKey))
			{
				await Log.Warning(LogPrefix, "Refused an SRP proof for an account whose sign-in is locked in the database.");
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}

			// Phase 2: Compute the SRP proof OUTSIDE the lock.
			// SrpData is per-connection and only one proof verification runs per
			// connection at a time (enforced by the ProofPending → SrpSuccess
			// state transition). The only race is with ClearSrpState, which would
			// require a concurrent state transition that TryAdvanceAuthState prevents.
			bool proofOk = srpDataSnapshot.GetProof(clientProof, out string computedProof);
			if (!proofOk || computedProof == null)
			{
				// The one branch that means "that password was wrong" — for a real account and,
				// identically, for a fake one. See loginUsernameFailures.
				TrackLoginUsernameFailure(username);
				// Recorded before the refusal goes out, so the count is settled by the time the
				// client can try again.
				await RecordLoginFailureSafeAsync(accountKey);
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}
			serverProof = computedProof;

			// Correct password: the owner is here, so the counter goes back to zero.
			ClearLoginUsernameFailures(username);
			await ClearLoginFailuresSafeAsync(accountKey);
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}

			// Phase 3: Atomically advance the auth state under the lock.
			// The callback is now a trivial validation — no CPU-bound work.
			bool proofValid = AccountManager.TryAdvanceAuthState(conn, AuthState.ProofPending, AuthState.SrpSuccess, (a) =>
			{
				// Cross-check: the SrpData reference must still match and the
				// proof result we pre-computed must be valid.
				if (a.SrpData != srpDataSnapshot || serverProof == null)
					return false;
				return true;
			});

			if (!proofValid || serverProof == null || username == null)
			{
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.InvalidUsernameOrPassword);
				return;
			}

			/* From here on the player is the account, not the spelling they typed. SRP has to prove
			 * the exact identifier the verifier was derived from, so a name registered as "Alice" is
			 * proven as "Alice" — but the account row stores its name lowercase, and every table keyed
			 * by account (auth_tokens, web_sessions, characters) references that row. The typed
			 * spelling used to carry on into the token, whose hash then failed its foreign key: an
			 * account registered with a capital letter could never sign in (issue #267). accountKey
			 * is the name the database returned for this account at the verify step. */
			username = accountKey;

			// Defer the AccountUnverified result until *after* a valid M1 proof so
			// that wrong-password attempts on an unverified account are
			// indistinguishable from any other failed login (no username-existence
			// oracle). The legitimate owner who knows their password is asked for a code.
			if (isUnverified)
			{
				/* Any one code verifies the account, so every channel it is owed is kept alive here rather than
				 * only the first: an expired email code and an expired SMS code are both refreshed, and a Discord
				 * code the account chose but was never issued (the channel was switched on after it registered)
				 * is issued. All of it only after a correct proof: a wrong password must never send anything.
				 * A Discord code is never re-issued; its one DM is the only one. */
				UnverifiedWork work = unverifiedWorkByClientId.TryGetValue(proofClientId, out UnverifiedWork owed) ? owed : UnverifiedWork.EmailCode;
				if ((work & UnverifiedWork.EmailCode) != 0 && verifyCodeExpiryByClientId.TryGetValue(proofClientId, out var expiry))
				{
					_ = TryResendVerificationEmailIfExpiredAsync(username!, expiry);
				}
				// A missing SMS code counts as expired.
				if ((work & UnverifiedWork.SmsCode) != 0 && phoneVerifyCodeExpiryByClientId.TryGetValue(proofClientId, out var phoneExpiry))
				{
					_ = TryResendVerificationSmsIfExpiredAsync(username!, phoneExpiry);
				}
				if ((work & UnverifiedWork.DiscordCode) != 0)
				{
					_ = TryIssueDiscordVerificationCodeAsync(username!);
				}
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.AccountUnverified);
				return;
			}

			// Reject banned accounts after SRP proof succeeds so that wrong-password
			// attempts on banned accounts still return InvalidUsernameOrPassword
			// (same as non-existent accounts), preventing username enumeration.
			if (accessLevel == AccessLevel.Banned)
			{
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.Banned);
				return;
			}

			/* Closed-test gate. After the proof, never before: asking earlier would answer "this
			 * account has no beta access" to anyone who can type a name, which is an enumeration
			 * oracle. Before the online check and the kick request, so an account that is not
			 * admitted cannot knock an existing session offline either. */
			ClientAuthenticationResult? accessRefusal = await CheckSignInAccessSafeAsync(accountKey, accessLevel);
			if (accessRefusal.HasValue)
			{
				RejectAndPurge(conn, connectionId, accessRefusal.Value);
				return;
			}

			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}
			RefreshAuthTtl(conn);

			try
			{
				bool isOnline = await CheckIsOnlineAsync(username);
				// Before any kick request: a client that has left does not knock the account's session offline.
				if (GetConnectionClientId(conn) != connectionId)
				{
					return;
				}
				RefreshAuthTtl(conn);

				bool hasPendingKick = false;
				if (!isOnline)
				{
					hasPendingKick = await CheckHasPendingKickAsync(username);
				}

				if (isOnline)
				{
					if (TryBeginKickRequest(username))
					{
						await PersistKickRequestAsync(username);
					}
				}

				ClientAuthenticationResult result = (isOnline || hasPendingKick)
					? ClientAuthenticationResult.AlreadyOnline
					: await TryLoginAsync(ClientAuthenticationResult.LoginSuccess, username);

				if (GetConnectionClientId(conn) != connectionId)
				{
					return;
				}
				RefreshAuthTtl(conn);

				if (result == ClientAuthenticationResult.LoginSuccess)
				{
					bool totpRequired = false;
					byte[]? totpMasterKeySnapshot = totpMasterKey;
					if (totpEnabledByClientId.TryGetValue(GetConnectionClientId(conn), out bool cachedTotpEnabled) &&
						cachedTotpEnabled)
					{
						// Server-side 2FA enforcement: this account has TotpEnabled=true in the
						// database (set when TwoFactorSetup completed). The login MUST go through
						// the TOTP/recovery-code path. If the master key required to decrypt the
						// user's TOTP secret is not configured, we cannot verify codes — refuse
						// the login rather than silently regressing to non-2FA authentication.
						if (totpMasterKeySnapshot == null || totpMasterKeySnapshot.Length != 32)
						{
							await Log.Error(LogPrefix, $"Account '{username}' has TotpEnabled=true but TotpMasterKey is not configured (length {(totpMasterKeySnapshot?.Length ?? 0)}). Refusing login to prevent 2FA bypass.");
							RejectAndPurge(conn, connectionId, ClientAuthenticationResult.ServerBusy);
							return;
						}
						totpRequired = true;
					}

					if (totpRequired)
					{
						/* The password is proven, so a two-factor lock can be named outright — and
						 * should be, before the player is asked for a code that would be refused
						 * unread. */
						DateTime? twoFactorLockedUntil = await GetTwoFactorLockedUntilSafeAsync(accountKey);
						if (twoFactorLockedUntil.HasValue)
						{
							RejectAndPurge(conn, connectionId, ClientAuthenticationResult.TwoFactorLocked, RetryAfterSecondsUntil(twoFactorLockedUntil.Value));
							return;
						}

						if (GetConnectionClientId(conn) != connectionId)
						{
							return;
						}

						// No prompt for a connection that closed while its password was being checked.
						if (!IsConnectionActive(conn))
						{
							AbandonSignIn(conn);
							return;
						}

						totpPendingStates[GetConnectionClientId(conn)] = new TotpPendingState
						{
							Connection = conn,
							EncryptionData = request.EncryptionData,
							ServerProof = serverProof,
							Username = username,
							AccountKey = accountKey,
							AccessLevel = accessLevel,
							IsEmail = username != null && username.Contains('@'),
							Attempts = 0,
						};

						/* From here the server waits on a person, not on itself. The progress TTL
						 * that bounded everything above is for a stalled exchange; left in charge it
						 * dropped a player fifteen seconds after the prompt, often before they had the
						 * authenticator app open. The prompt gets TwoFactorWindowSeconds instead. */
						BeginAwaitingTwoFactor(conn);
						EnqueueMainThread(conn, () =>
						{
							if (IsConnectionActive(conn, connectionId)) BroadcastAuthResult(conn, ClientAuthenticationResult.TwoFactorRequired, reliable: true);
						});
						return;
					}
				}

				bool authenticated = result == ClientAuthenticationResult.LoginSuccess;

				/* The proof, the lockout reads, the online check and admission all awaited the
				 * database, and the connection may have closed meanwhile. Nothing is issued for a
				 * connection that has gone: no token is minted (its hash would be written for nobody)
				 * and no result is reported. CompleteSignIn checks again on the main thread, where
				 * the answer is final. */
				if (!IsConnectionActive(conn))
				{
					AbandonSignIn(conn);
					return;
				}

				byte[] encryptedServerProof = SrpService.EncryptServerProof(serverProof!, request.EncryptionData);

				if (!authenticated)
				{
					EnqueueMainThread(conn, () =>
					{
						if (GetConnectionClientId(conn) != connectionId)
						{
							return;
						}

						if (!IsConnectionActive(conn))
						{
							AbandonSignIn(conn);
							return;
						}

						BroadcastSrpSuccess(conn, encryptedServerProof, result, null);
						OnAuthenticationResult(conn, false);
						AccountManager.RemoveConnectionAccount(conn);
					});
					return;
				}

				byte[]? encryptedToken = await GenerateEncryptedAuthTokenAsync(request.EncryptionData, username!, accessLevel, ResolveClientRealIp(conn));
				if (encryptedToken == null)
				{
					/* A login with no usable token is not a login. This used to broadcast
					 * LoginSuccess with a null token — or with a token whose hash had not been
					 * recorded, which every world server's revocation check treats as revoked —
					 * so the player reached server select and was bounced back at the world with
					 * TokenRevoked. ServerBusy says to try again now (issue #267). */
					await Log.Warning(LogPrefix, $"Login for '{username}' refused: no auth token could be issued (signing key unavailable, or its hash could not be recorded).");
					RejectAndPurge(conn, connectionId, ClientAuthenticationResult.ServerBusy);
					return;
				}

				EnqueueMainThread(conn, () => CompleteSignIn(conn, connectionId, encryptedServerProof, encryptedToken));
			}
			catch (Exception ex)
			{
				await Log.Error(LogPrefix, $"Error during SRP proof login: {ex}");
				if (GetConnectionClientId(conn) != connectionId)
				{
					return;
				}
				EnqueueMainThread(conn, () =>
				{
					if (IsConnectionActive(conn, connectionId)) DisconnectConnection(conn, graceful: false);
				});
				PurgeConnectionAuthState(conn, disconnect: false);
			}
		}

		/// <summary>
		/// Decrypts and verifies the TOTP code for a connection awaiting two-factor confirmation.
		/// On success, completes login by issuing the auth token and broadcasting SRP success.
		/// Runs on an async Task — no main-thread access without <see cref="EnqueueMainThread"/>.
		/// </summary>
		/// <param name="conn">The connection undergoing TOTP verification.</param>
		/// <param name="connectionId">The client ID <paramref name="conn"/> had when the code arrived.</param>
		/// <param name="encryptedCode">AES-GCM encrypted TOTP code bytes.</param>
		/// <param name="seq">Broadcast sequence number for replay protection.</param>
		/// <param name="pendingState">The saved TOTP pending state for this connection.</param>
		private async Task ProcessTwoFactorVerifyAsync(TConnection conn, int connectionId, byte[] encryptedCode, uint seq, TotpPendingState pendingState)
		{
			// Dropped without a word once the object has gone to another client: see IsConnectionActive(TConnection, int).
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}

			// Ghost-connection guard: the client may have disconnected while
			// the TOTP Task.Run was scheduled.
			if (!IsConnectionActive(conn))
			{
				AbandonSignIn(conn);
				return;
			}

			string twoFactorKey = !string.IsNullOrEmpty(pendingState.AccountKey) ? pendingState.AccountKey! : pendingState.Username!;

			/* Checked before the code is even decrypted, and above all before VerifyTotpCodeAsync,
			 * which consumes a recovery code when one matches: a locked account must not be able to
			 * burn its recovery codes, and must not learn whether the one it sent was good. */
			DateTime? lockedUntil = await GetTwoFactorLockedUntilSafeAsync(twoFactorKey);
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}
			if (lockedUntil.HasValue)
			{
				totpPendingStates.TryRemove(GetConnectionClientId(conn), out _);
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.TwoFactorLocked, RetryAfterSecondsUntil(lockedUntil.Value));
				return;
			}

			string totpCode;
			try
			{
				// NOTE: Sequence consumption is handled inside ServerDecryptTotpCode.
				// Do NOT call TryConsumeReceiveSequence here — that would double-consume
				// the sequence number, causing every TOTP verification to fail with
				// CryptographicException ("sequence out-of-order or duplicate").
				totpCode = SrpService.ServerDecryptTotpCode(encryptedCode, pendingState.EncryptionData, seq);
			}
			catch (CryptographicException)
			{
				await Log.Warning(LogPrefix, "AES decryption failed for TOTP code.");
				TrackTotpUsernameFailure(pendingState.Username);
				if (await TryLockAfterTwoFactorFailureAsync(conn, connectionId, twoFactorKey))
				{
					return;
				}

				RepromptOrDrop(conn, connectionId, pendingState, ClientAuthenticationResult.TwoFactorInvalid);
				return;
			}

			TwoFactorVerifyOutcome verified = await VerifyTotpCodeAsync(pendingState.Username!, totpCode, totpMasterKey!);
			// Not before the outcome is counted below: a wrong code is the account's, whatever became of the connection.
			if (GetConnectionClientId(conn) == connectionId)
			{
				RefreshAuthTtl(conn);
			}

			if (verified == TwoFactorVerifyOutcome.ServerError)
			{
				/* The code could not be CHECKED — the database failed — which is not a wrong code.
				 * It used to be reported and counted as one: TwoFactorInvalid to a player who typed
				 * the right code, a failure against the username, and a step toward the 2FA lockout,
				 * so retrying through a database blip could lock the account (issue #267). Nothing is
				 * counted here. The attempt itself was already counted when the message arrived, so
				 * retries stay bounded by MaxTotpAttempts; the pending state stays for the retry. */
				RepromptOrDrop(conn, connectionId, pendingState, ClientAuthenticationResult.ServerBusy);
				return;
			}

			if (verified != TwoFactorVerifyOutcome.Valid)
			{
				TrackTotpUsernameFailure(pendingState.Username);
				if (await TryLockAfterTwoFactorFailureAsync(conn, connectionId, twoFactorKey))
				{
					return;
				}

				RepromptOrDrop(conn, connectionId, pendingState, ClientAuthenticationResult.TwoFactorInvalid);
				return;
			}

			// TOTP success — complete login
			await ClearTwoFactorFailuresSafeAsync(twoFactorKey);
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}
			totpPendingStates.TryRemove(GetConnectionClientId(conn), out _);
			totpEnabledByClientId.TryRemove(GetConnectionClientId(conn), out _);
			verifyCodeExpiryByClientId.TryRemove(GetConnectionClientId(conn), out _);

			/* As on the proof path: the code's check awaited the database, and nothing is issued
			 * for a connection that closed meanwhile. The right code still cleared the failure
			 * count above; that is the owner's, whatever became of this connection. */
			if (!IsConnectionActive(conn))
			{
				AbandonSignIn(conn);
				return;
			}

			byte[] encryptedServerProof = SrpService.EncryptServerProof(pendingState.ServerProof!, pendingState.EncryptionData);
			byte[]? encryptedToken = await GenerateEncryptedAuthTokenAsync(pendingState.EncryptionData, pendingState.Username!, pendingState.AccessLevel, ResolveClientRealIp(conn));
			if (encryptedToken == null)
			{
				// As in the SRP proof path: a login with no usable token is refused, not "succeeded".
				await Log.Warning(LogPrefix, $"Login for '{pendingState.Username}' refused after 2FA: no auth token could be issued (signing key unavailable, or its hash could not be recorded).");
				RejectAndPurge(conn, connectionId, ClientAuthenticationResult.ServerBusy);
				return;
			}

			EnqueueMainThread(conn, () => CompleteSignIn(conn, connectionId, encryptedServerProof, encryptedToken));
		}

		/// <summary>
		/// Finishes a sign-in on the main thread: delivers the server proof and the token, reports the
		/// connection authenticated, and advances its state to Authenticated — or, for a connection
		/// that can no longer receive them, does none of it and purges its sign-in state.
		/// </summary>
		/// <remarks>
		/// <para>
		/// The one place both success paths (the SRP proof, and a correct two-factor code) complete, and
		/// the only one where the answer about the connection is final: it runs where the transport
		/// runs, so a connection that is active here is active when the result goes out. Both paths
		/// used to report success unconditionally — they skipped the broadcast for a connection that
		/// had gone, but still called OnAuthenticationResult(conn, true), so the host marked a dead
		/// connection authenticated and ran its post-sign-in work for nobody.
		/// </para>
		/// <para>
		/// The state machine moves first and the result is reported only when it did. A connection
		/// that is active but no longer in SrpSuccess had its sign-in purged by a refusal on another
		/// path (a code past the attempt limit arriving alongside the right one) whose disconnect is
		/// still queued; it is closed here rather than authenticated.
		/// </para>
		/// </remarks>
		/// <param name="conn">The connection.</param>
		/// <param name="connectionId">The client ID <paramref name="conn"/> had when its sign-in began; nothing is done, not even a purge, once it differs.</param>
		/// <param name="encryptedServerProof">The server proof, encrypted for the connection.</param>
		/// <param name="encryptedToken">The auth token, encrypted for the connection.</param>
		private void CompleteSignIn(TConnection conn, int connectionId, byte[] encryptedServerProof, byte[] encryptedToken)
		{
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}

			if (!IsConnectionActive(conn))
			{
				AbandonSignIn(conn);
				return;
			}

			if (!AccountManager.TryAdvanceAuthState(conn, AuthState.SrpSuccess, AuthState.Authenticated))
			{
				_ = Log.Warning(LogPrefix, $"Sign-in for conn {GetConnectionClientId(conn)} was not completed: its sign-in state was ended on another path first. Disconnecting.");
				PurgeConnectionAuthState(conn, disconnect: true);
				return;
			}

			BroadcastSrpSuccess(conn, encryptedServerProof, ClientAuthenticationResult.LoginSuccess, encryptedToken);
			OnAuthenticationResult(conn, authenticated: true);
			srpAccountManager.ClearSrpState(conn);
		}

		/// <summary>
		/// Drops a sign-in whose connection closed while the server was checking it: purges its state
		/// and issues nothing.
		/// </summary>
		/// <remarks>
		/// Nothing is sent either — there is nobody to send it to. A token minted in the instant
		/// between the last check and the connection closing has its hash recorded and is then
		/// discarded unsent; nobody holds it, and it expires with its lifetime.
		/// </remarks>
		/// <param name="conn">The connection that closed.</param>
		private void AbandonSignIn(TConnection conn)
		{
			_ = Log.Debug(LogPrefix, $"Sign-in for conn {GetConnectionClientId(conn)} abandoned: the connection closed while it was being checked.");
			PurgeConnectionAuthState(conn, disconnect: false);
		}

		#endregion

		#region Rate Limiting Helpers

		/// <summary>
		/// Attempts to begin an IP-level auth attempt, enforcing the per-IP debounce.
		/// </summary>
		/// <param name="ip">Normalized remote IP address.</param>
		/// <returns><c>true</c> if the attempt is allowed; <c>false</c> if rate-limited.</returns>
		private bool TryBeginIpAuthAttempt(string ip)
		{
			if (string.IsNullOrEmpty(ip)) return true;
			return ipAuthDebounce.TryBegin(ip, NowSeconds, TimeSpan.FromSeconds(IpAuthAttemptDebounceSeconds));
		}

		/// <summary>
		/// Attempts to begin an account-level verify debounce entry.
		/// Prevents excessive database lookups for the same account identifier.
		/// </summary>
		/// <param name="username">Account identifier (username or email).</param>
		/// <returns><c>true</c> if the attempt is allowed; <c>false</c> if debounced or the tracker is full.</returns>
		private bool TryBeginAccountVerifyAttempt(string username)
		{
			if (string.IsNullOrEmpty(username)) return true;
			if (accountVerifyDebounce.Count >= MaxAccountVerifyDebounceEntries) return false;
			return accountVerifyDebounce.TryBegin(username, NowSeconds, TimeSpan.FromSeconds(AccountVerifyDebounceSeconds));
		}

		/// <summary>
		/// Attempts to begin a kick-request debounce entry for the given account.
		/// Prevents duplicate kick requests from being persisted within the debounce window.
		/// </summary>
		/// <param name="username">Account name to kick.</param>
		/// <returns><c>true</c> if a kick request should be sent; <c>false</c> if already debounced.</returns>
		private bool TryBeginKickRequest(string username)
		{
			if (string.IsNullOrEmpty(username)) return false;
			return kickRequestDebounceByAccount.TryBegin(username, NowSeconds, TimeSpan.FromSeconds(KickRequestDebounceSeconds));
		}

		/// <summary>
		/// Resolves the normalized IP address for a connection, using the short-lived
		/// <see cref="connectionIpCache"/> to avoid repeated normalization on the hot path.
		/// </summary>
		/// <param name="conn">The network connection.</param>
		/// <returns>Normalized IP string (IPv4 or IPv6).</returns>
		private string ResolveAndCacheIp(TConnection conn)
		{
			int clientId = GetConnectionClientId(conn);
			double now = NowSeconds;
			if (connectionIpCache.TryGetAndTouch(clientId, now, out string cached))
				return cached;
			string ip = HandshakeService.NormalizeIp(GetConnectionAddress(conn));
			connectionIpCache.Upsert(clientId, ip, now);
			return ip;
		}

		/// <summary>
		/// Records a TOTP failure for the given username toward the per-username lockout threshold.
		/// </summary>
		/// <remarks>
		/// At <see cref="MaxTotpUsernameFailureEntries"/> a username with no open window is not
		/// tracked, but one already being counted always is: refusing those too (as this once did)
		/// let an attacker who filled the tracker stop the lockout that was already closing on
		/// the account they were targeting.
		/// </remarks>
		/// <param name="username">Account name that failed TOTP verification.</param>
		private void TrackTotpUsernameFailure(string? username)
		{
			if (string.IsNullOrEmpty(username)) return;
			totpUsernameFailures.Increment(username!.ToLowerInvariant(), NowSeconds, MaxTotpUsernameFailureEntries);
		}

		/// <summary>
		/// Whether the supplied username is currently locked out for password guessing.
		/// </summary>
		/// <remarks>
		/// Self-expiring: a closed window reads as zero and is removed on the way past, so a
		/// lockout always clears itself even if the periodic sweep has not reached that key yet.
		/// </remarks>
		/// <param name="username">The username the client supplied.</param>
		/// <returns><c>true</c> when further attempts must be refused.</returns>
		private bool IsLoginUsernameLockedOut(string? username)
		{
			int threshold = MaxLoginFailuresPerUsername;
			if (threshold <= 0 || string.IsNullOrEmpty(username)) return false;

			return loginUsernameFailures.GetCount(username!.ToLowerInvariant(), NowSeconds) >= threshold;
		}

		/// <summary>
		/// Records a failed password attempt for the given username toward the per-username lockout.
		/// </summary>
		/// <param name="username">The username the client supplied.</param>
		private void TrackLoginUsernameFailure(string? username)
		{
			if (MaxLoginFailuresPerUsername <= 0 || string.IsNullOrEmpty(username)) return;
			// At capacity a username with no open window is not tracked; one already being
			// counted always is, so a lockout under way keeps closing.
			loginUsernameFailures.Increment(username!.ToLowerInvariant(), NowSeconds, MaxLoginUsernameFailureEntries);
		}

		/// <summary>
		/// Clears the failure count for a username that has just proved it knows the password.
		/// </summary>
		/// <remarks>
		/// Without this, nine failed attempts followed by a correct one would leave the owner one
		/// typo away from a fifteen-minute lockout for the rest of the window.
		/// </remarks>
		/// <param name="username">The username that authenticated.</param>
		private void ClearLoginUsernameFailures(string? username)
		{
			if (string.IsNullOrEmpty(username)) return;
			loginUsernameFailures.Remove(username!.ToLowerInvariant());
		}

		/// <summary>
		/// Generates and AES-GCM encrypts an auth token for the authenticated connection,
		/// then persists its hash via <see cref="PersistTokenHashAsync"/>.
		/// </summary>
		/// <param name="encryptionData">Per-connection encryption context for the outgoing token.</param>
		/// <param name="username">Account name to embed in the token.</param>
		/// <param name="accessLevel">Access level to embed in the token.</param>
		/// <returns>
		/// The encrypted token bytes, or <c>null</c> if the signing key is unavailable, encryption
		/// failed, or the token's hash could not be recorded — a token the database does not know is
		/// refused as revoked by every world server, so it must not be handed out.
		/// </returns>
		private async Task<byte[]?> GenerateEncryptedAuthTokenAsync(ConnectionEncryptionData encryptionData, string username, AccessLevel accessLevel, string? realIp = null)
		{
			byte[]? signingKey = tokenSigningKey;
			if (signingKey == null) return null;

			byte[]? encryptedToken = TokenService.GenerateAndEncryptToken(
				encryptionData,
				username,
				LoginServerId,
				TokenSigningKeyId,
				(int)TokenExpirationMinutes,
				signingKey,
				accessLevel,
				out byte[]? rawTokenForHashing,
				realIp);

			if (rawTokenForHashing != null && encryptedToken != null)
			{
				string tokenHash = TokenService.HashToken(rawTokenForHashing);
				CryptographicOperations.ZeroMemory(rawTokenForHashing);
				if (!await PersistTokenHashAsync(username, tokenHash, (int)TokenExpirationMinutes))
				{
					return null;
				}
			}
			else if (rawTokenForHashing != null)
			{
				CryptographicOperations.ZeroMemory(rawTokenForHashing);
			}

			return encryptedToken;
		}

		/// <summary>
		/// Rejects and purges a connection from an async worker thread context.
		/// <para>
		/// SAFETY (async-thread / main-thread callback race):
		/// <see cref="PurgeConnectionAuthState"/> zeroes per-connection encryption keys
		/// immediately on the async thread. The <see cref="EnqueueMainThread"/> callback
		/// must NOT reference those keys after they are zeroed. This is safe because:
		/// (a) <see cref="BroadcastAuthResult"/> sends only a pre-computed result code,
		/// not any encrypted payload; and (b) any encrypted payload the caller needs
		/// (e.g., server proof, auth token) MUST be pre-computed <em>before</em>
		/// this method is called. Callers on the async thread must pre-compute all
		/// encrypted payloads before calling <see cref="RejectAndPurge"/>; the
		/// main-thread callback only uses pre-computed data or simple result codes.
		/// </para>
		/// </summary>
		/// <param name="conn">The connection to reject and purge.</param>
		/// <param name="connectionId">The client ID <paramref name="conn"/> had when its work began; nothing is done once it differs.</param>
		/// <param name="result">The authentication result to broadcast before disconnecting.</param>
		private void RejectAndPurge(TConnection conn, int connectionId, ClientAuthenticationResult result)
		{
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}

			EnqueueMainThread(conn, () =>
			{
				if (IsConnectionActive(conn, connectionId))
				{
					BroadcastAuthResult(conn, result, reliable: true);
					DisconnectConnection(conn, graceful: false);
				}
			});
			PurgeConnectionAuthState(conn, disconnect: false);
		}

		/// <summary>
		/// <see cref="RejectAndPurge(TConnection, int, ClientAuthenticationResult)"/> with a retry-after hint.
		/// </summary>
		private void RejectAndPurge(TConnection conn, int connectionId, ClientAuthenticationResult result, int retryAfterSeconds)
		{
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}

			EnqueueMainThread(conn, () =>
			{
				if (IsConnectionActive(conn, connectionId))
				{
					BroadcastAuthResult(conn, result, reliable: true, retryAfterSeconds);
					DisconnectConnection(conn, graceful: false);
				}
			});
			PurgeConnectionAuthState(conn, disconnect: false);
		}

		/// <summary>
		/// Whether <paramref name="conn"/> is still active and still has the client ID <paramref name="connectionId"/>
		/// it had when its work began.
		/// </summary>
		/// <remarks>
		/// A host may pool its connection objects: after a client leaves, the same object can be handed to a
		/// client who connected later, under a new client ID. Work begun for the earlier client that finds a
		/// different ID is dropped without a word — that client's state was purged when it disconnected, and a
		/// purge, kick or answer now would land on the new client.
		/// </remarks>
		/// <param name="conn">The connection.</param>
		/// <param name="connectionId">The client ID it had when its work began.</param>
		/// <returns><c>true</c> when <paramref name="conn"/> still means the same client and is active.</returns>
		private bool IsConnectionActive(TConnection conn, int connectionId) =>
			GetConnectionClientId(conn) == connectionId && IsConnectionActive(conn);

		/// <summary>Whole seconds until <paramref name="untilUtc"/>, at least 1.</summary>
		private static int RetryAfterSecondsUntil(DateTime untilUtc) =>
			RetryAfterSecondsFrom((untilUtc - DateTime.UtcNow).TotalSeconds);

		/// <summary>A remaining wait in seconds as the whole seconds a client is told, at least 1.</summary>
		private static int RetryAfterSecondsFrom(double remainingSeconds)
		{
			double seconds = Math.Ceiling(remainingSeconds);
			if (!(seconds >= 1d)) return 1;
			return seconds > int.MaxValue ? int.MaxValue : (int)seconds;
		}

		/// <summary>
		/// Counts one wrong second-factor code and, when that trips the database lock, ends the attempt
		/// with <see cref="ClientAuthenticationResult.TwoFactorLocked"/>.
		/// </summary>
		/// <param name="conn">The connection.</param>
		/// <param name="connectionId">The client ID <paramref name="conn"/> had when the code arrived.</param>
		/// <param name="twoFactorKey">The account name keying the database-backed lock.</param>
		/// <returns>True when the attempt was ended here.</returns>
		private async Task<bool> TryLockAfterTwoFactorFailureAsync(TConnection conn, int connectionId, string twoFactorKey)
		{
			DateTime? lockedUntil = await RecordTwoFactorFailureSafeAsync(twoFactorKey);
			if (!lockedUntil.HasValue || lockedUntil.Value <= DateTime.UtcNow)
			{
				return false;
			}
			// The failure stays counted; only the answer is dropped once the object has gone to another client.
			if (GetConnectionClientId(conn) != connectionId)
			{
				return true;
			}
			totpPendingStates.TryRemove(GetConnectionClientId(conn), out _);
			RejectAndPurge(conn, connectionId, ClientAuthenticationResult.TwoFactorLocked, RetryAfterSecondsUntil(lockedUntil.Value));
			return true;
		}

		/// <summary>
		/// Answers a counted two-factor attempt that did not sign the player in: asks again with
		/// <paramref name="reprompt"/>, or ends the sign-in once it has used its attempts.
		/// </summary>
		/// <remarks>
		/// A re-prompt is a new prompt on the player's screen, so it gets a full
		/// <see cref="BaseAuthenticatorCore{TConnection}.TwoFactorWindowSeconds"/> — started before
		/// the answer goes out, so the window never begins after the player has seen it. The attempt
		/// was counted when the code arrived, so the number of windows one sign-in can have is
		/// bounded by <see cref="MaxTotpAttempts"/>.
		/// </remarks>
		/// <param name="conn">The connection.</param>
		/// <param name="connectionId">The client ID <paramref name="conn"/> had when the code arrived; nothing is done once it differs.</param>
		/// <param name="pendingState">Its two-factor state.</param>
		/// <param name="reprompt">The answer that asks for another code: TwoFactorInvalid, or ServerBusy when the code could not be checked.</param>
		private void RepromptOrDrop(TConnection conn, int connectionId, TotpPendingState pendingState, ClientAuthenticationResult reprompt)
		{
			if (GetConnectionClientId(conn) != connectionId)
			{
				return;
			}

			/* The attempt that just failed was counted on arrival, so at MaxTotpAttempts it was the
			 * last one allowed. Asking again then (the check was ">") put a sixth prompt on the
			 * player's screen whose code would be refused unread on arrival and the connection
			 * dropped without a word. End the sign-in here instead, with an answer the client can
			 * only read as the end: see FinalTwoFactorAnswer. */
			if (pendingState.Attempts >= MaxTotpAttempts)
			{
				totpPendingStates.TryRemove(GetConnectionClientId(conn), out _);
				RejectAndPurge(conn, connectionId, FinalTwoFactorAnswer(reprompt));
				return;
			}

			BeginAwaitingTwoFactor(conn);
			EnqueueMainThread(conn, () =>
			{
				if (IsConnectionActive(conn, connectionId)) BroadcastAuthResult(conn, reprompt, reliable: true);
			});
		}

		/// <summary>
		/// What a sign-in's last allowed two-factor attempt is answered with, given the answer that
		/// would otherwise have asked for another code.
		/// </summary>
		/// <remarks>
		/// <list type="bullet">
		/// <item><description>A wrong code, <c>TwoFactorInvalid</c>: <c>TwoFactorExpired</c>. The client
		/// re-opens the prompt on TwoFactorInvalid, so sending it as the final answer put up a prompt for
		/// a code that could never be sent, and the connection then closed under it.
		/// TwoFactorExpired answering a code the client sent is how it knows the attempts ran out,
		/// rather than the window.</description></item>
		/// <item><description>A code that could not be checked, <c>ServerBusy</c>: <c>ServerBusy</c>. The
		/// code may have been right, so "no attempts left" would misstate it; the fault is the server's
		/// and the client already ends the sign-in on ServerBusy and says to try again.</description></item>
		/// </list>
		/// </remarks>
		/// <param name="reprompt">The answer that would have asked for another code.</param>
		/// <returns>The final answer.</returns>
		private static ClientAuthenticationResult FinalTwoFactorAnswer(ClientAuthenticationResult reprompt) =>
			reprompt == ClientAuthenticationResult.TwoFactorInvalid ? ClientAuthenticationResult.TwoFactorExpired : reprompt;

		/* The hook wrappers. A hook that throws must not take the worker down or leave a connection
		 * half-processed, so each is caught here and given the answer that keeps the sign-in path
		 * sound: a lockout that cannot be read is treated as absent (the in-memory limits above still
		 * apply, and refusing every sign-in during a database hiccup is its own outage), a counter
		 * that cannot be written is skipped, and an access check that cannot be made refuses with
		 * ServerBusy rather than admitting an account the gate exists to keep out. */

		private async Task<bool> IsLoginLockedSafeAsync(string accountName)
		{
			try { return await IsLoginLockedAsync(accountName); }
			catch (Exception ex) { await Log.Error(LogPrefix, $"IsLoginLockedAsync failed: {ex.Message}"); return false; }
		}

		private async Task RecordLoginFailureSafeAsync(string accountName)
		{
			try { await RecordLoginFailureAsync(accountName); }
			catch (Exception ex) { await Log.Error(LogPrefix, $"RecordLoginFailureAsync failed: {ex.Message}"); }
		}

		private async Task ClearLoginFailuresSafeAsync(string accountName)
		{
			try { await ClearLoginFailuresAsync(accountName); }
			catch (Exception ex) { await Log.Error(LogPrefix, $"ClearLoginFailuresAsync failed: {ex.Message}"); }
		}

		private async Task<DateTime?> GetTwoFactorLockedUntilSafeAsync(string accountName)
		{
			try
			{
				DateTime? until = await GetTwoFactorLockedUntilAsync(accountName);
				return until.HasValue && until.Value > DateTime.UtcNow ? until : null;
			}
			catch (Exception ex) { await Log.Error(LogPrefix, $"GetTwoFactorLockedUntilAsync failed: {ex.Message}"); return null; }
		}

		private async Task<DateTime?> RecordTwoFactorFailureSafeAsync(string accountName)
		{
			try { return await RecordTwoFactorFailureAsync(accountName); }
			catch (Exception ex) { await Log.Error(LogPrefix, $"RecordTwoFactorFailureAsync failed: {ex.Message}"); return null; }
		}

		private async Task ClearTwoFactorFailuresSafeAsync(string accountName)
		{
			try { await ClearTwoFactorFailuresAsync(accountName); }
			catch (Exception ex) { await Log.Error(LogPrefix, $"ClearTwoFactorFailuresAsync failed: {ex.Message}"); }
		}

		private async Task<ClientAuthenticationResult?> CheckSignInAccessSafeAsync(string accountName, AccessLevel accessLevel)
		{
			try { return await CheckSignInAccessAsync(accountName, accessLevel); }
			catch (Exception ex) { await Log.Error(LogPrefix, $"CheckSignInAccessAsync failed: {ex.Message}"); return ClientAuthenticationResult.ServerBusy; }
		}

		#endregion

		#region Database-Backed Lockout and Access Hooks

		/// <summary>
		/// Whether password sign-in for the account is locked in shared storage. Checked before the SRP
		/// proof is evaluated; a locked account is refused exactly like a wrong password.
		/// </summary>
		/// <remarks>
		/// Default: never locked, so a subclass with no shared store (the unit-test harness) keeps the
		/// in-memory lockout only. <paramref name="accountName"/> is the canonical account name when the
		/// account exists, and the identifier as typed when it does not — answer both identically.
		/// </remarks>
		protected virtual Task<bool> IsLoginLockedAsync(string accountName) => Task.FromResult(false);

		/// <summary>Counts one failed SRP proof towards the shared lockout. Default: no-op.</summary>
		protected virtual Task RecordLoginFailureAsync(string accountName) => Task.CompletedTask;

		/// <summary>Clears the shared password failure count after a correct proof. Default: no-op.</summary>
		protected virtual Task ClearLoginFailuresAsync(string accountName) => Task.CompletedTask;

		/// <summary>
		/// Until when the second step is locked, or null. Only consulted after a correct password, so the
		/// lock may be reported to the client. Default: never locked.
		/// </summary>
		protected virtual Task<DateTime?> GetTwoFactorLockedUntilAsync(string accountName) => Task.FromResult<DateTime?>(null);

		/// <summary>
		/// Counts one wrong authenticator or recovery code. Returns when the step is now locked until, or
		/// null when it is not locked. Default: no-op, never locks.
		/// </summary>
		protected virtual Task<DateTime?> RecordTwoFactorFailureAsync(string accountName) => Task.FromResult<DateTime?>(null);

		/// <summary>Clears the shared two-factor failure count after a correct code. Default: no-op.</summary>
		protected virtual Task ClearTwoFactorFailuresAsync(string accountName) => Task.CompletedTask;

		/// <summary>
		/// Decides whether a proven account may sign in at all — the closed-test (beta) gate. Called only
		/// after a correct SRP proof and after the unverified and banned checks.
		/// </summary>
		/// <returns>Null to admit; otherwise the result to refuse with, normally <see cref="ClientAuthenticationResult.BetaAccessRequired"/>.</returns>
		protected virtual Task<ClientAuthenticationResult?> CheckSignInAccessAsync(string accountName, AccessLevel accessLevel) =>
			Task.FromResult<ClientAuthenticationResult?>(null);

		/// <summary>
		/// Broadcasts an auth result together with a retry-after hint. The default drops the hint; a
		/// transport whose result message can carry it overrides this.
		/// </summary>
		protected virtual void BroadcastAuthResult(TConnection conn, ClientAuthenticationResult result, bool reliable, int retryAfterSeconds) =>
			BroadcastAuthResult(conn, result, reliable);

		#endregion

		#region Abstract / Virtual Transport Callbacks

		/// <summary>
		/// Called when an authentication result (success or failure) must be reported for a connection.
		/// Implementations should call OnAuthenticationResult event, FishNet's PassAuthentication/FailAuthentication, etc.
		/// </summary>
		/// <param name="conn">The authenticated (or rejected) connection.</param>
		/// <param name="authenticated">True if authentication succeeded.</param>
		protected abstract void OnAuthenticationResult(TConnection conn, bool authenticated);

		/// <summary>
		/// Returns whether a connection is currently active (connected and not disposed).
		/// </summary>
		/// <param name="conn">The connection to check.</param>
		/// <returns><c>true</c> if the connection is still active; otherwise, <c>false</c>.</returns>
		protected abstract bool IsConnectionActive(TConnection conn);

		/// <summary>
		/// Broadcasts a generic auth result to the client.
		/// </summary>
		/// <summary>
		/// Broadcasts the SRP verify response (encrypted salt + server public ephemeral) to the client.
		/// </summary>
		/// <param name="conn">Target connection.</param>
		/// <param name="encryptedSalt">AES-GCM encrypted SRP salt.</param>
		/// <param name="encryptedPublicServerEphemeral">AES-GCM encrypted server public ephemeral.</param>
		protected abstract void BroadcastSrpVerifyResponse(TConnection conn, byte[] encryptedSalt, byte[] encryptedPublicServerEphemeral);

		/// <summary>
		/// Broadcasts the SRP success response (encrypted server proof + result + optional token) to the client.
		/// </summary>
		/// <param name="conn">Target connection.</param>
		/// <param name="encryptedServerProof">AES-GCM encrypted server proof bytes.</param>
		/// <param name="result">Auth result code accompanying the proof.</param>
		/// <param name="encryptedToken">AES-GCM encrypted auth token, or <c>null</c> if login was not successful.</param>
		protected abstract void BroadcastSrpSuccess(TConnection conn, byte[] encryptedServerProof, ClientAuthenticationResult result, byte[]? encryptedToken);

		/// <summary>
		/// Validates a username against the allowed username rules.
		/// Delegates to <c>Authentication.IsAllowedUsername</c> (FishMMO-SharedUtility).
		/// </summary>
		/// <param name="username">The username string to validate.</param>
		/// <returns><c>true</c> if the username is allowed; otherwise, <c>false</c>.</returns>
		protected abstract bool IsAllowedUsername(string username);

		/// <summary>
		/// Validates an email-format username against the allowed email username rules.
		/// Delegates to <c>Authentication.IsAllowedEmailUsername</c> (FishMMO-SharedUtility).
		/// </summary>
		/// <param name="username">The email address to validate.</param>
		/// <returns><c>true</c> if the email is a valid login identifier; otherwise, <c>false</c>.</returns>
		protected abstract bool IsAllowedEmailUsername(string username);

		/// <summary>
		/// Attempts to complete login and returns the final auth result.
		/// Override to apply server-type-specific login logic (e.g., WorldServer player limit checks).
		/// Default: returns <paramref name="defaultResult"/> unchanged.
		/// </summary>
		/// <param name="defaultResult">The result to return if no override logic modifies it.</param>
		/// <param name="username">Account name being authenticated.</param>
		/// <returns>The final <see cref="ClientAuthenticationResult"/> to send to the client.</returns>
		/// <summary>
		/// Resolves the client's real IP for embedding in auth tokens (v4).
		/// Override in server-specific subclasses to look up the IP from
		/// ConnectionIpCache or similar source. Returns null if unavailable.
		/// </summary>
		protected virtual string? ResolveClientRealIp(TConnection conn) => null;

		/// <summary>
		/// Attempts to complete login authentication. Override in subclasses for
		/// server-type-specific logic (e.g., WorldServer checks player limit).
		/// </summary>
		protected virtual Task<ClientAuthenticationResult> TryLoginAsync(ClientAuthenticationResult defaultResult, string username)
		{
			return Task.FromResult(defaultResult);
		}

		/// <summary>
		/// Fetches account data for SRP login (by username or email).
		/// </summary>
		/// <param name="identifier">Username or email address.</param>
		/// <param name="isEmail">True if <paramref name="identifier"/> is an email address.</param>
		/// <returns>An <see cref="SrpAccountLookupResult"/> with account data if found.</returns>
		protected abstract Task<SrpAccountLookupResult> FetchAccountForLoginAsync(string identifier, bool isEmail);

		/// <summary>
		/// Checks whether any character for the given account name is currently online.
		/// </summary>
		/// <param name="username">Account name to check.</param>
		/// <returns><c>true</c> if any session for this account is active; otherwise, <c>false</c>.</returns>
		protected abstract Task<bool> CheckIsOnlineAsync(string username);

		/// <summary>
		/// Checks whether a pending kick request exists for the given account name.
		/// </summary>
		/// <param name="username">Account name to check.</param>
		/// <returns><c>true</c> if a pending kick is recorded; otherwise, <c>false</c>.</returns>
		protected abstract Task<bool> CheckHasPendingKickAsync(string username);

		/// <summary>
		/// Persists a kick request for the given account name to the database.
		/// </summary>
		/// <param name="username">Account name to kick.</param>
		protected abstract Task PersistKickRequestAsync(string username);

		/// <summary>
		/// Persists the hashed token for the given account to the database (for revocation tracking).
		/// </summary>
		/// <param name="username">Account name.</param>
		/// <param name="tokenHash">SHA-256 hex hash of the raw token.</param>
		/// <param name="expirationMinutes">Token validity duration.</param>
		/// <returns>
		/// True when the hash was recorded. False refuses the login with ServerBusy: a token whose
		/// hash is not in the database is treated as revoked by every world server.
		/// </returns>
		protected abstract Task<bool> PersistTokenHashAsync(string username, string tokenHash, int expirationMinutes);

		/// <summary>
		/// Verifies a TOTP code for the given username against the database-stored secret.
		/// </summary>
		/// <param name="username">Account name.</param>
		/// <param name="totpCode">6-digit TOTP code (plaintext).</param>
		/// <param name="totpMasterKey">AES-256 key for decrypting the stored TOTP secret.</param>
		/// <returns>
		/// <see cref="TwoFactorVerifyOutcome.Valid"/> or <see cref="TwoFactorVerifyOutcome.Invalid"/>
		/// for a code that was checked; <see cref="TwoFactorVerifyOutcome.ServerError"/> when it could
		/// not be checked, which is answered ServerBusy and never counted as a failed attempt.
		/// </returns>
		protected abstract Task<TwoFactorVerifyOutcome> VerifyTotpCodeAsync(string username, string totpCode, byte[] totpMasterKey);

		/// <summary>
		/// Called after a correct proof when an unverified account is owed an email code. The
		/// implementation should check whether the verification code has expired and, if so,
		/// generate a new code and enqueue a fresh verification email. No-op when the code is still valid.
		/// </summary>
		/// <param name="username">The account username.</param>
		/// <param name="verifyCodeExpiresUtc">UTC expiry of the current code, or null.</param>
		/// <returns>True if a new code was generated and the email was enqueued.</returns>
		protected abstract Task<bool> TryResendVerificationEmailIfExpiredAsync(string username, DateTime? verifyCodeExpiresUtc);

		/// <summary>
		/// The SMS twin of <see cref="TryResendVerificationEmailIfExpiredAsync"/>. Called after a correct
		/// proof when the account is owed an SMS code. The implementation should, when the SMS
		/// code is missing or expired, generate a new code, store it and enqueue a fresh message.
		/// </summary>
		/// <remarks>
		/// Fire-and-forget: the caller does not await it, so an implementation must not throw.
		/// Virtual with a no-op default so a subclass without an SMS queue need not override it.
		/// </remarks>
		/// <param name="username">The account username.</param>
		/// <param name="phoneVerifyCodeExpiresUtc">UTC expiry of the current SMS code, or null when none was issued.</param>
		/// <returns>True if a new code was generated and the message was enqueued.</returns>
		protected virtual Task<bool> TryResendVerificationSmsIfExpiredAsync(string username, DateTime? phoneVerifyCodeExpiresUtc) =>
			Task.FromResult(false);

		/// <summary>
		/// Called after a correct proof when the account chose Discord verification, Discord is switched on,
		/// and no Discord code has ever been issued — typically because the channel was switched on after the
		/// account registered. The implementation should issue the code, which queues its one DM.
		/// </summary>
		/// <remarks>
		/// Fire-and-forget like the resends, so it must not throw. Never a resend: a Discord code is issued
		/// once and its DM is sent once. Virtual with a no-op default.
		/// </remarks>
		/// <param name="username">The account username.</param>
		/// <returns>True if a code was issued.</returns>
		protected virtual Task<bool> TryIssueDiscordVerificationCodeAsync(string username) =>
			Task.FromResult(false);

		#endregion

		#region Nested Types

		/// <summary>
		/// Result of an account fetch for SRP login.
		/// </summary>
		public struct SrpAccountLookupResult
		{
			/// <summary>Whether the account was found and fetchable.</summary>
			public bool IsSuccess;
			/// <summary>
			/// Set with <see cref="IsSuccess"/> false when the lookup failed because the database
			/// could not be read, as opposed to there being no such account. Answered ServerBusy
			/// instead of through the fake-salt path, so a fault is never counted as a wrong password.
			/// </summary>
			public bool IsServerError;
			/// <summary>Whether the account may sign in without a code: verified, or not asked for one by this server.</summary>
			public bool IsVerified;
			/// <summary>SRP salt.</summary>
			public string Salt;
			/// <summary>SRP verifier.</summary>
			public string Verifier;
			/// <summary>Account access level.</summary>
			public AccessLevel AccessLevel;
			/// <summary>Whether TOTP is enabled for this account.</summary>
			public bool TotpEnabled;
			/// <summary>UTC expiry for the verification code (null if not applicable).</summary>
			public DateTime? VerifyCodeExpiresUtc;
			/// <summary>
			/// The canonical account name, when the lookup was by email or case differs. Keys the
			/// database-backed lockout and the beta gate, and is the identity a successful proof signs
			/// in as: the token, and everything the world server keys by account, carry this name,
			/// never the typed identifier. Null means "use the identifier".
			/// </summary>
			public string? AccountName;
			/// <summary>For an unverified account: whether the email code is outstanding.</summary>
			public bool EmailVerificationPending;
			/// <summary>For an unverified account: whether the SMS code is outstanding.</summary>
			public bool PhoneVerificationPending;
			/// <summary>UTC expiry for the SMS verification code; null when none has been issued.</summary>
			public DateTime? PhoneVerifyCodeExpiresUtc;
			/// <summary>
			/// For an unverified account: whether it is owed a Discord code that has never been issued. See
			/// <see cref="TryIssueDiscordVerificationCodeAsync"/>.
			/// </summary>
			public bool DiscordVerificationCodeOwed;
		}

		/// <summary>The result of checking a two-factor code. See <see cref="VerifyTotpCodeAsync"/>.</summary>
		public enum TwoFactorVerifyOutcome
		{
			/// <summary>The code was checked and is correct.</summary>
			Valid = 0,
			/// <summary>The code was checked and is wrong, expired or already used.</summary>
			Invalid = 1,
			/// <summary>The code could not be checked; nothing is known about it.</summary>
			ServerError = 2,
		}

		/// <summary>What an unverified sign-in is owed once its proof is correct.</summary>
		[Flags]
		private enum UnverifiedWork : byte
		{
			/// <summary>Nothing.</summary>
			None = 0,
			/// <summary>An email code, refreshed if it has expired.</summary>
			EmailCode = 1,
			/// <summary>An SMS code, issued if missing or refreshed if expired.</summary>
			SmsCode = 2,
			/// <summary>A Discord code, issued for the first time.</summary>
			DiscordCode = 4,
		}

		/// <summary>Holds transient state for a connection that has passed SRP proof and is awaiting TOTP confirmation.</summary>
		private class TotpPendingState
		{
			/// <summary>The network connection awaiting TOTP verification.</summary>
			public TConnection Connection = default!;
			/// <summary>Per-connection encryption context used to decrypt the TOTP code.</summary>
			public ConnectionEncryptionData EncryptionData = default!;
			/// <summary>Encrypted server SRP proof, held until TOTP succeeds before being broadcast.</summary>
			public string? ServerProof;
			/// <summary>Account name associated with the pending TOTP verification.</summary>
			public string? Username;
			/// <summary>Canonical account name keying the database-backed two-factor lockout.</summary>
			public string? AccountKey;
			/// <summary>Access level resolved during SRP proof, forwarded to the token on TOTP success.</summary>
			public AccessLevel AccessLevel;
			/// <summary>True if <see cref="Username"/> is an email-format identifier.</summary>
			public bool IsEmail;
			/// <summary>Running count of TOTP verification attempts; used to enforce <see cref="MaxTotpAttempts"/>.</summary>
			public int Attempts;
		}

		#endregion
	}
}