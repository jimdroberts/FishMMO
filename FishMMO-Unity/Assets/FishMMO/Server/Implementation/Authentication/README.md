# Server Authentication

**Short description:** Provides server-side authentication via SRP-6a (LoginServer) and HMAC-signed token verification (World/Scene servers) using a bounded-channel architecture with X25519 ECDH key exchange, AES-256-GCM encryption, and comprehensive DoS hardening.

## Table of Contents

- [Overview](#overview)
- [Supported Platforms](#supported-platforms)
- [Features](#features)
- [Prerequisites](#prerequisites)
- [Installation / Build](#installation--build)
- [Quick Start Guides](#quick-start-guides)
- [Configuration](#configuration)
- [Usage Examples](#usage-examples)
- [Operational Checks](#operational-checks)
- [Flow Diagram](#flow-diagram)
- [Project Structure](#project-structure)
- [License](#license)

## Overview

Server-side authentication with a bounded-channel architecture for high-throughput, non-blocking operation. Two authentication modes — **SRP-6a** (LoginServer) and **HMAC-signed token verification** (World/Scene servers) — share a common abstract base class (`BaseServerAuthenticator`) that routes FishNet lifecycle events to an engine-independent `BaseAuthenticatorCore<NetworkConnection>` in the `FishMMO-ServerAuth.dll` library.

### Composition Architecture

Because `Authenticator` (FishNet) is a MonoBehaviour, and C# single-inheritance prevents a Unity class from also extending `BaseAuthenticatorCore<TConnection>`, the Unity authenticator classes use **composition with inner sealed classes**:

```
BaseServerAuthenticator : Authenticator      ← Unity MonoBehaviour
  └─ protected abstract Core                  ← holds FishMMO-Auth core instance

ServerAuthenticator : BaseServerAuthenticator
  └─ ServerAuthenticatorCore                  ← inner sealed class
      : SrpAuthenticatorCore<NetworkConnection> (FishMMO-Auth)

TokenServerAuthenticator : BaseServerAuthenticator
  └─ TokenCore                                ← inner sealed class
      : TokenAuthenticatorCore<NetworkConnection> (FishMMO-Auth)
```

The Unity classes are **thin routing shells**: they register FishNet broadcast handlers, forward received messages to the core, supply DB callbacks via abstract method implementations, and marshal core-initiated broadcasts back to the FishNet main thread. All handshake, TTL sweep, channel, worker, rate-limit, and crypto orchestration logic lives in FishMMO-Auth.

All cryptographic operations are delegated to three static service classes in the `FishMMO.Auth.Implementation` namespace (shipped in `FishMMO-AuthShared.dll`):

- **`HandshakeService`** — X25519 ECDH key agreement, transcript-hash computation, and cookie HMAC generation/verification.
- **`SrpService`** — Server-side SRP field encryption/decryption, fake SRP verifier generation, and all AES-GCM encrypt/decrypt for SRP broadcasts.
- **`TokenService`** — Server-side token generation, HMAC signing, structure verification, and token encrypt/decrypt.

Core types (`CryptoHelper`, `ConnectionEncryptionData`, `ServerSrpData`, `SrpVerifyRequest`, `SrpProofRequest`, `AuthState`, `IAccountManager`, `ISrpAccountManager`, `ITokenAccountManager`, `AccessLevel`, `ClientAuthenticationResult`) are in the `FishMMO.Auth.Core` namespace.

### Bounded-Channel Pipeline

The pipeline below is owned by the FishMMO-Auth core classes. The Unity wrapper classes route incoming broadcast messages into the core; the core internally manages the channels, workers, and main-thread enqueue callbacks.

```
Network Thread (UDP Gates)              Worker Threads (Async)              Main Thread
┌─────────────────────────┐        ┌────────────────────────────┐     ┌──────────────────┐
│ OnSrpVerifyReceived()   │──────► │ ProcessSrpVerifyAsync()    │────►│ DrainMainThread() │
│   • Validate connection │ Verify │   • AES-GCM decrypt user   │ Enq │   • Broadcast()   │
│   • In-flight gate      │Channel │   • StrictUtf8 decode      │ ──► │   • Disconnect()  │
│   • TryWrite(channel)   │        │   • DB: fetch account      │     │   • OnAuthResult() │
│   • Zero blocking       │        │   • SRP state setup        │     └──────────────────┘
└─────────────────────────┘        └────────────────────────────┘
┌─────────────────────────┐        ┌────────────────────────────┐     ┌──────────────────┐
│ OnSrpProofReceived()    │──────► │ ProcessSrpProofAsync()     │────►│ DrainMainThread() │
│   • Validate connection │ Proof  │   • AES-GCM decrypt proof  │ Enq │   • Broadcast()   │
│   • In-flight gate      │Channel │   • SRP proof verification │ ──► │   • Disconnect()  │
│   • TryWrite(channel)   │        │   • TryLoginAsync()        │     │   • OnAuthResult() │
└─────────────────────────┘        └────────────────────────────┘     └──────────────────┘
```

### Thread Model

| Thread | Responsibilities | Blocking Allowed |
|--------|-----------------|------------------|
| **Network Thread** | UDP gate handlers — validate, in-flight gate, enqueue | **No** (zero blocking) |
| **Worker Threads** | AES decryption, StrictUtf8 decode, database I/O, SRP math, ZeroMemory | **Yes** (async/await) |
| **Main Thread** | `Broadcast()`, `Disconnect()`, `OnAuthenticationResult` | **No** — see below |

**Never block the Unity main thread on I/O.** It is the thread that drains async
continuations, so blocking it stalls the very work being waited on. `LoginServerSystem`
used to resolve the signing-key KEK synchronously during `InitializeOnce`, and the process
stayed alive with `login_servers.last_pulse` frozen and WebTransport never binding `:7770`.

The rules that replaced it:

- **Startup** — behaviours override `ServerBehaviour.InitializeOnceAsync` and `await` their
  I/O. `Server` drives them from a coroutine and starts the transport from the completion
  callback, so the player loop keeps running and continuations can be drained.
- **Worker paths** — stay asynchronous end to end. `TokenServerAuthenticator` gates its
  cached KEK with a `SemaphoreSlim` and awaits `SigningKeyKekProvider.LoadFromDatabaseAsync`,
  so a token verification never parks a pool thread on a database round trip.
- **Shutdown only** — `OnDestroy`/`OnApplicationQuit` cannot yield and the process exits
  immediately after, so a bounded block is the only way to flush. Route it through
  `UnitySyncOverAsync`, which starts the work off the synchronization context, cancels on
  timeout, rethrows the original exception rather than an `AggregateException`, and clamps
  every call to a shared budget so teardown fits inside a supervisor's grace period.

`ConfigureAwait(false)` on your own awaits is **not** sufficient protection: it only governs
the await it is attached to, and it says nothing about a caller that blocks. The fix is to
not block, not to annotate.

Workers enqueue `Action` delegates into a `ConcurrentQueue<Action>` held by `BaseServerAuthenticator`, drained each frame by `Update()` → `DrainMainThreadQueue()`. A per-frame cap (`maxMainThreadActionsPerUpdate = 100`, Inspector-configurable) time-slices draining to avoid frame spikes, with back-pressure logging when the queue is not fully drained.

## Supported Platforms

| Platform | Supported | Notes |
|----------|-----------|-------|
| Windows  | Yes       | Fully supported as a server host |
| Linux    | Yes       | Fully supported as a server host |
| WebGL    | N/A       | Server-only component; not applicable to browser builds |

**Engine:** Unity 6.6 (6000.6.8f1)
**Scripting backend:** IL2CPP

## Features

- **SRP-6a authentication** — Full Secure Remote Password protocol (2048-bit group, SHA-512) for LoginServer password verification without transmitting passwords.
- **HMAC-signed token authentication** — Token-based authentication for World/Scene servers with database-backed revocation support and configurable expiration.
- **X25519 ECDH key exchange** — Ephemeral Diffie-Hellman key agreement with transcript-hash binding and version negotiation for forward secrecy.
- **AES-256-GCM encryption** — All authentication payloads encrypted with Additional Authenticated Data (AAD) binding `(messageType, agreedVersion, sequenceNumber)` to prevent cross-message ciphertext swapping.
- **Stateless cookie challenge** — Two-phase handshake: HMAC-SHA256 cookie challenge filters spoofed-source-IP attacks before any X25519 computation. Cookies are time-bucketed (30 s) with fail-closed key rotation on restart.
- **Bounded-channel pipeline** — `System.Threading.Channels` with `DropWrite` policy for non-blocking network-thread operation. State rollback on write failure enables client retry without re-handshaking.
- **Counter-based nonce scheme** — 12-byte nonces with HKDF-derived prefix, direction byte, and monotonic counter; overflow guard at `uint.MaxValue` prevents nonce reuse.
- **Strict UTF-8 decoding** — All decrypted `byte[]` → `string` conversions use `UTF8Encoding(false, true)`. Invalid sequences trigger immediate buffer zeroing and disconnect.
- **Buffer and credential zeroing** — Decrypted plaintext, symmetric keys, session prefixes, and HMAC keys are zeroed with `CryptographicOperations.ZeroMemory()` immediately after use.
- **Constant-time comparison** — `CryptoHelper.FixedTimeEquals()` for timing-safe byte comparisons on proofs, cookies, and tokens.
- **Per-IP handshake rate limiting** — Two layers against X25519 CPU abuse. This directory's `HandshakeRateLimitInterval` admits one `ClientHandshake` broadcast per rate-limit key per 100 ms. The core then allows at most `AuthSignInBurstPerIP` (8) completed key agreements per IP inside a 2 s window that opens at the first (`HandshakeIpWindowSeconds` / `HandshakeIpBurst`, a `FixedWindowCounter`), so a household behind one NAT or a fast re-login is not refused while a sustained flood is.
- **Global handshake rate cap** — Maximum 500 X25519 handshakes/second (monotonic-clock window) for botnet defence.
- **Per-IP SRP verify debounce** — 1 s cooldown per IP before SRP verify channel ingress.
- **Per-account verify debounce** — 2 s cooldown per account name before database lookup.
- **Kick-request write debounce** — At most one `IKickRequestService.PersistAsync` per 10 s per account via `ExpiringKeyTracker<string>`.
- **Handshake timeout, then pending-auth limits** — A new connection has `authHandshakeTimeoutSeconds` (15 s) to complete its handshake. When the core completes the key agreement (`OnHandshakeReceived` returns true) the host ends that window and the core's pending-authentication limits take over, so exactly one limit bounds an unauthenticated connection at any moment. The handshake timeout used to run until authentication, which made it a limit on the whole sign-in and disconnected players still typing their two-factor code.
- **Stale-auth sweep** — Machine work (SRP verify/proof, token checks, a code being verified) is dropped 15 s after its last progress, and progress stops extending one phase after 60 s. A player at the two-factor prompt is on a separate window instead: `TwoFactorWindowSeconds`, default 120 s, `AuthTwoFactorWindowSeconds` in the Login Server `.cfg`, kept within 30–600 s. Every prompt — the first and each re-prompt after a counted wrong code — gets the full window, and the 5-attempt cap bounds how many there can be. The two kinds live in two lists, each in deadline order, so the per-frame sweep reads only their heads (`PendingAuthTracker`, rules in `PendingAuthRules`).
- **Pending auth connection cap** — `MaxPendingAuthConnections` (`AuthMaxPendingConnections` in the `.cfg`). On the Login Server it defaults to what the SRP verify and proof channels hold between them, 500 + 500 = **1,000** (`PendingAuthRules.DefaultLoginPendingCap`), and a handshake past it joins the login queue: past that point, admitting more connections only risks the channels refusing them with `ServerBusy`, while the queue keeps their place. At the old 10,000 the queue could never engage — pending sign-ins number about their arrival rate times how long each takes, and the 500/s handshake cap keeps that far below 10,000 unless the pipeline has stalled. World and Scene servers keep **10,000**: there it is only a memory ceiling (a stalled token check is dropped by the 15 s TTL, so 500/s × 15 s = 7,500 at most), and with no queue behind it a lower cap would only refuse arrivals.
- **Fake SRP verifier for non-existent accounts** — Pre-computed dummy salt/verifier with per-username HMAC-SHA512 derived salts prevents username enumeration via timing or salt-reuse analysis.
- **Deferred online check** — Account online-status check is deferred until after SRP proof to prevent account-existence enumeration.
- **RejectAndPurge unified failure handling** — All failure paths use a shared helper to atomically notify, disconnect, and purge, preventing information leakage through inconsistent error timing.
- **Error indistinguishability** — Most failure paths disconnect without protocol-level detail, preventing oracle attacks.
- **Connection IP caching** — `LastSeenCacheTracker<int, string>` with a 300 s TTL on the monotonic clock caches resolved IP strings to avoid repeated allocations on hot paths, and optionally stores real client IPs recovered from connection tokens (proxy deployments). Behind an L4 proxy, connection IP recovery requires the client to include a connection token validated via `IConnectionTokenService`; the recovered real IP is stored in the same cache for rate-limiting purposes.
- **Hop-token minting** — `BaseServerAuthenticator` answers `RequestConnectionTokenBroadcast` with `ConnectionTokenBroadcast`, so a client can carry a verified real IP across a Login → World → Scene hop. The handler is registered with `requireAuthentication: true`, so an unauthenticated peer cannot use it as an IP oracle or a token faucet. `TryMintConnectionToken` signs `"{keyId:}{realIp}|{expiryUnix}"` with HMAC-SHA256 and emits `base64url(payload).base64url(signature)`, matching the IPFetch encoding, with a `MintedConnectionTokenTtlSeconds` (60 s) lifetime. The IP is the one this server resolved — never a client-supplied value — so a stolen token grants nothing beyond what the holder of that IP already has. Signing keys under 32 bytes are refused, and an ambiguous key map (no `"shared"` entry, more than one usable key) refuses to guess. A failed mint replies with an *empty* token rather than silence, so the waiting client fails fast instead of blocking on its own timeout.
- **Per-connection token-mint debounce** — `ExpiringKeyTracker<int>` keyed on `conn.ClientId` admits one `RequestConnectionTokenBroadcast` per `TokenMintRateLimitDuration` (1 s). Excess requests are *dropped, not answered* — the reply is the cost being limited. Swept alongside the handshake limiter (`maxScan: 64`, `maxRemove: 16`) and removed on disconnect, because FishNet recycles ClientIds.
- **Connection-token key refresh logs only changes** — `KeyRefreshLoop` reloads the signing-key map from the database every 60 s. `KeySetChanged` compares key *identifiers* only, never the secret bytes: a rotation issues a new key id, and touching secret material on a timer to answer a logging question is not worth it. A changed set logs at `Info` (that is the event that explains why tokens which verified a moment ago stopped); an unchanged refresh logs at `Debug`. This path used to report success at `Warning` on every pass — three roles produced over five hundred Warnings in three hours saying nothing had changed.
- **Token generation and issuance** — LoginServer generates HMAC-signed auth tokens with configurable expiration (default 10 min), encrypted with session keys, and persisted for revocation support.
- **Token revocation** — World/Scene servers verify token revocation status via database hash lookup before granting access.
- **Protocol version negotiation** — `CryptoHelper.NegotiateProtocolVersion` with version range binding in the ECDH transcript hash prevents downgrade attacks.
- **TOTP two-factor authentication** — After SRP proof, accounts with 2FA enabled enter a TOTP verification phase. TOTP secrets are AES-256-GCM encrypted at rest with a server-side master key. Codes are verified with a ±1 step window and anti-replay via persisted last-used window.
- **Recovery code login** — When the authenticator app is unavailable, users can submit a single-use recovery code (XXXXX-XXXXX hex format) instead of a 6-digit TOTP code. The code is verified against PBKDF2-SHA256 hashes via `ITwoFactorRecoveryCodeService` and consumed after use.
- **Per-username TOTP brute-force protection** — Failed TOTP/recovery code attempts are tracked per username (case-insensitive, cross-connection) in a `FixedWindowCounter`. After 15 failures within 5 minutes of the first, further attempts are answered `TwoFactorLocked` with the time left until that window closes. The sweep reads windows in the order they opened and removes up to 256 closed ones per pass, so it always reaches the oldest; a closed window never counts whether or not the sweep has reached it.
- **Per-connection TOTP attempt cap** — Each connection is limited to 5 TOTP attempts via `TotpPendingState.Attempts`. The last allowed wrong code is answered `TwoFactorExpired` (not `TwoFactorInvalid`, which the client reads as "try again") and the connection is closed; a last code that could not be checked is answered `ServerBusy`. A code arriving past the cap is answered `TwoFactorExpired` too, and the in-memory per-username lockout is answered `TwoFactorLocked` with the time it has left — none of these ends a prompt without a word any more.
- **Two-factor prompts end with an answer** — A prompt left unanswered for `TwoFactorWindowSeconds` is told `TwoFactorExpired` (reliable, sent before the disconnect, which flushes it) by the stale sweep, which now hands back the phase each overdue connection was in. The window can only run out while no code is being checked, so the client reads an unasked `TwoFactorExpired` as the time running out and one that answers its code as the attempts running out.
- **Nothing is issued for a closed connection** — The SRP proof and a correct two-factor code both complete through `CompleteSignIn` on the main thread, which checks that the connection is still active and advances `SrpSuccess → Authenticated` before sending the proof and token and reporting `OnAuthenticationResult(conn, true)`. A connection that closed while its proof or code was being checked is purged instead (`AbandonSignIn`); the worker also checks before minting a token, so the only token that can be recorded for nobody is one minted in the instant the connection closed — never sent, never held. Token servers apply the same check before answering and before the renewal hook mints.
- **Debounces and caches on the monotonic clock** — Every duration the authenticators time is measured on a monotonic clock: in FishMMO-Auth the SRP core's IP, account and kick-request debounces, its IP cache and the account manager's backstop (`NowSeconds`, the core's clock seam); in this directory the handshake, revocation and token-mint limiters and the real-IP caches, plus the World Server's login-attempt debounce and account creation's verify debounce and connection caches (`MonotonicClock`). On `DateTime.UtcNow` a host clock stepped back held every key inside its window for the size of the step. The redeemed-connection-token cache stays on the wall clock on purpose: it must outlive a wall-clock validity window written by another process.
- **TOTP concurrency limiter** — A semaphore (`MaxConcurrentTotpVerifications = 4`) limits parallel TOTP/recovery code verifications to bound CPU cost from PBKDF2 operations.
- **Email enumeration prevention** — For email-based login, unverified accounts receive the same fake SRP flow as non-existent accounts, preventing account-existence disclosure via the `AccountUnverified` response code. Username-based login still returns `AccountUnverified` for user-friendly UX.
- **Unverified sign-in** — after a correct proof an unverified account is answered `AccountUnverified` whatever it owes, because any one code verifies it (`PhoneUnverified` is legacy and no longer sent). Before answering, the core keeps every owed channel alive: an expired or missing email code (`TryResendVerificationEmailIfExpiredAsync`), an expired or missing SMS code (`TryResendVerificationSmsIfExpiredAsync`), and a Discord code the account chose but was never issued (`TryIssueDiscordVerificationCodeAsync`; never re-issued). A wrong password triggers none of them. What is owed comes from `AccountVerificationRules` in `ServerAuthenticator.FetchAccountForLoginCoreAsync`; there is no grace period.

## Prerequisites

- **FishNet** — Networking framework providing `Authenticator` base class, `NetworkConnection`, `NetworkManager`, and broadcast infrastructure.
- **SecureRemotePassword** — SRP-6a library (2048-bit group, SHA-512 parameters).
- **FishMMO-Auth libraries** — netstandard2.1, built as three DLLs and auto-copied to `Assets/Dependencies/`: `FishMMO-AuthShared.dll` (the enums, DTOs, `ConnectionEncryptionData`, `CryptoHelper`, `ClientSrpData` and the three static services), `FishMMO-ServerAuth.dll` (the collections, interfaces, `PendingAuthRules`, account managers, authenticator cores, `AccountData`, `ServerSrpData` and the request structs) and `FishMMO-ClientAuth.dll` (the client's `ClientAuthenticatorCore`). Together they provide:
  - `FishMMO.Auth.Core`: enums (`AuthState`, `AccessLevel`, `ClientAuthenticationResult`), interfaces (`IAccountManager`, `ISrpAccountManager`, `ITokenAccountManager`), DTOs, and the `ArrivalOrderTracker` / `ExpiringKeyTracker` / `LastSeenCacheTracker` / `FixedWindowCounter` / `PendingAuthTracker` collections (`FishMMO.Auth.Core.Collections`) with the `PendingAuthRules` they apply.
  - `FishMMO.Auth.Implementation`: abstract auth core classes (`BaseAuthenticatorCore<TConnection>`, `SrpAuthenticatorCore<TConnection>`, `TokenAuthenticatorCore<TConnection>`), generic account managers (`AccountManager<T>`, `SrpAccountManager<T>`, `TokenAccountManager<T>`), connection data types (`ConnectionEncryptionData`, `AccountData`, `ServerSrpData`), static crypto service classes (`HandshakeService`, `SrpService`, `TokenService`), `CryptoHelper` (AES-256-GCM, X25519 ECDH, HKDF-SHA256, `GcmNonceContext`, `StrictUtf8`, constant-time compare), and request structs (`SrpVerifyRequest`, `SrpProofRequest`).
- **Database services** — `IAccountService` (fetch salt/verifier), `ICharacterService` (online check), `IKickRequestService` (kick persistence), `IAuthTokenService` (token hash CRUD), `ILoginServerSigningKeyService` (HMAC key fetch).
- **FishMMO.Shared.Authentication** — Centralized validation rules (`IsAllowedUsername`, `IsAllowedPassword`).
- **FishMMO.Logging.Log** — Structured async logging.
- **.NET 6+** — `System.Threading.Channels`, `System.Security.Cryptography` (AES-GCM, X25519, HKDF, HMAC-SHA256/512).
- **NTP** — Hosts MUST run NTP (or equivalent). Instants shared with other processes — token expiry, cookie time buckets, database lock times and **TOTP verification windows** — use `DateTime.UtcNow`. Without NTP, TOTP codes may be rejected even when valid, and multi-server deployments will disagree on token expiration. Local durations (the pending-auth limits, the two-factor window, debounces, caches) are on a monotonic clock and are unaffected by clock steps.

## Installation / Build

This module is an integrated part of the FishMMO Unity project. The server authenticator classes are compiled as part of the server assembly and depend on `FishMMO-AuthShared.dll` and `FishMMO-ServerAuth.dll` (auto-copied to `Assets/Dependencies/` by the FishMMO-Auth build) for all crypto service classes, core types and authenticator cores.

1. Open the FishMMO-Unity project in Unity 6.6 (6000.6.8f1).
2. Ensure FishNet, SecureRemotePassword, `FishMMO-AuthShared.dll`, `FishMMO-ServerAuth.dll`, and all database service assemblies are present in the project.
3. The authenticator components (`ServerAuthenticator`, `TokenServerAuthenticator`) are attached to server prefabs and configured via the Unity Inspector.
4. Build using IL2CPP scripting backend for production deployment.

## Quick Start Guides

### LoginServer (SRP-6a)

1. Attach `ServerAuthenticator` to the LoginServer's NetworkManager.
2. The `LoginServerSystem` assigns `Server`, calls `InitializeWorkers()`, and injects the HMAC signing key and LoginServer ID for token issuance.
3. Clients connect and are authenticated through the three-phase SRP flow: Handshake → SRP Verify → SRP Proof.
4. On success, clients receive an encrypted server proof and an HMAC-signed auth token for World/Scene server entry.

### World/Scene Server (Token-based)

1. Attach `TokenServerAuthenticator` (or a subclass like `WorldServerAuthenticator` / `SceneServerAuthenticator`) to the server's NetworkManager.
2. The server system assigns `Server` and calls `InitializeWorkers()`.
3. Clients connect with the auth token received from LoginServer. The flow is: Handshake → TokenAuth → Result.
4. The worker decrypts the token, fetches the issuing LoginServer's signing key from the database, verifies HMAC, checks expiration and revocation, then calls `TryLoginAsync()` for server-type-specific admission.

## Configuration

### BaseServerAuthenticator Inspector Fields (FishMMO-Unity)

These are the only configurable values that live in the Unity wrapper classes:

| Field | Default | Description |
|-------|---------|-------------|
| `maxMainThreadActionsPerUpdate` | 100 | Max queued main-thread actions drained per `Update` frame (`BaseServerAuthenticator`) |
| `authHandshakeTimeoutSeconds` | 15 s | How long a newly-connected client has to complete its `ClientHandshake` before disconnect (`BaseServerAuthenticator`). Ends when the handshake completes; the core's limits apply after that |
| `tokenExpirationMinutes` | 10 min | Auth token expiration (`ServerAuthenticator` only) |
| `renewalTokenExpirationMinutes` | 10 min | Lifetime of renewal-issued tokens (`TokenServerAuthenticator`) |
| `renewalRefreshFraction` | 0.5 (`[Range(0.1, 0.9)]`) | Fraction of the token lifetime after which a connection's token is re-minted (`TokenServerAuthenticator`) |
| `requireTokenRealIp` | true | Require presented auth tokens to carry a verified real client IP. Keep enabled behind the L4 proxy; disable only when clients connect to this server directly (`TokenServerAuthenticator`) |

### BaseServerAuthenticator Constants (this directory)

These live in the Unity wrapper, not in FishMMO-Auth.

| Constant | Value | Description |
|----------|-------|-------------|
| `HandshakeRateLimitInterval` | 100 ms | Minimum interval between accepted `ClientHandshake` broadcasts per rate-limit key (10/sec) |
| `RevokeRateLimitDuration` | 5 s | Per-IP debounce on token revocation broadcasts |
| `RevokeGlobalRateLimitDuration` | 100 ms | Global revocation cap (10/sec), the safety net for when the per-IP key falls back to `conn:{clientId}` behind an L4 proxy |
| `TokenMintRateLimitDuration` | 1 s | Per-connection debounce on `RequestConnectionTokenBroadcast` |
| `MintedConnectionTokenTtlSeconds` | 60 s | Lifetime of a minted hop connection token |
| *(key refresh)* | 60 s | `KeyRefreshLoop` interval for reloading the connection-token signing keys |

### BaseAuthenticatorCore Constants (FishMMO-Auth)

The following constants are defined in `BaseAuthenticatorCore<TConnection>` and its subclasses in the `FishMMO-Auth` shared library.

| Constant | Value | Description |
|----------|-------|-------------|
| `AuthStaleTtlSeconds` | 15 s | Machine work is dropped this long after its last progress (`PendingAuthRules.ProgressTtlSeconds`) |
| `AuthHardDeadlineSeconds` | 60 s | Progress stops extending an authenticating phase after this long (`PendingAuthRules.AuthenticatingCapSeconds`) |
| `TwoFactorWindowSeconds` | 120 s | Time a player has to answer each two-factor prompt (a property; `AuthTwoFactorWindowSeconds` in the Login Server `.cfg`, clamped to 30–600 s). Not extended by anything but a counted code, whose check is machine work again |
| *(no interval constant)* | every frame | `Core.Tick()` runs the stale-auth sweep each Unity frame. Authenticating entries and two-factor prompts are kept in two lists, each in the order it falls due, so the sweep reads only the two heads |
| `AuthSweepMaxRemovals` | 64 | Max entries purged per stale-auth sweep; the rest stay at the heads for the next frame |
| `MaxPendingAuthConnections` | 1,000 Login / 10,000 World, Scene | Cap on connections mid-authentication; a player at the two-factor prompt does not count, and the whole pending set, prompts included, is held to 10× the cap instead (`PendingAuthRules.AdmitsNewPending`) (a property; `AuthMaxPendingConnections` in the server `.cfg`). A connection leaves the count when it authenticates (`EndAuthTracking`, called from `BaseServerAuthenticator.OnAuthentication`). On the Login Server a handshake past the cap goes to `LoginQueueSystem`, and the unset default is `PendingAuthRules.DefaultLoginPendingCap(verify, proof)`, the two SRP channel capacities added; World and Scene servers default to `DefaultMaxPendingAuthConnections` |
| `HandshakeIpWindowSeconds` / `HandshakeIpBurst` | 2 s / 8 | `AuthSignInBurstPerIP` in every server `.cfg`: at most this many completed handshakes per IP inside a window opened by the first |
| `MaxGlobalHandshakesPerSecond` | 500 | Global X25519 handshake rate cap |
| `CookieTimeBucketSeconds` | 30 s | Handshake cookie validity window (max 2×) |

### SrpAuthenticatorCore Constants (FishMMO-Auth)

| Constant | Value | Description |
|----------|-------|-------------|
| `VerifyWorkerCount` | 2 | Concurrent SRP verify workers |
| `ProofWorkerCount` | 2 | Concurrent SRP proof workers |
| `VerifyChannelCapacity` | 500 | Bounded channel capacity for verify requests |
| `ProofChannelCapacity` | 500 | Bounded channel capacity for proof requests |
| `KickRequestDebounceSeconds` | 10 s | Per-account kick-request debounce |
| `IpAuthAttemptDebounceSeconds` | 1 s | Per-IP SRP verify debounce |
| `AccountVerifyDebounceSeconds` | 2 s | Per-account SRP verify debounce |
| `ConnectionIpCacheTtlSeconds` | 300 s | IP cache entry TTL (monotonic clock) |
| `MaxConcurrentTotpVerifications` | 4 | Semaphore limit for parallel TOTP/recovery verifications |
| `MaxTotpAttempts` | 5 | Per-connection TOTP attempt cap; the last wrong code is answered `TwoFactorExpired` and the connection closed |
| `MaxTotpFailuresPerUsername` | 15 | Per-username failure threshold before lockout |
| `TotpUsernameLockoutDuration` | 5 min | Window, from the first failure, in which `MaxTotpFailuresPerUsername` failures lock the username |
| `MaxTotpUsernameFailureEntries` | 10,000 | Hard cap on tracked username entries |
| `TotpUsernameFailureSweepMaxRemovals` | 256 | Max closed windows removed per sweep (head-first, oldest window first) |

### TokenAuthenticatorCore Constants (FishMMO-Auth)

| Constant | Value | Description |
|----------|-------|-------------|
| `TokenWorkerCount` | 2 | Concurrent token auth workers |
| `TokenChannelCapacity` | 500 | Bounded channel capacity for token requests |
| `MaxTokenPayloadBytes` | 2,048 | Maximum encrypted token payload size |

## Usage Examples

### Registering the SRP Authenticator (LoginServer)

```csharp
// LoginServerSystem.OnStartServer()
ServerAuthenticator authenticator = networkManager.GetComponent<ServerAuthenticator>();
authenticator.Server = this.Server;
authenticator.InitializeWorkers();
authenticator.TokenSigningKey = hmacKey;
authenticator.LoginServerId = loginServerId;
```

### Registering the Token Authenticator (World/Scene Server)

```csharp
// WorldServerSystem.OnStartServer()
TokenServerAuthenticator authenticator = networkManager.GetComponent<TokenServerAuthenticator>();
authenticator.Server = this.Server;
authenticator.InitializeWorkers();
```

### Overriding TryLoginAsync for Server-Specific Admission

```csharp
// WorldServerAuthenticator
internal override Task<ClientAuthenticationResult> TryLoginAsync(
    ClientAuthenticationResult result, string username)
{
    // Check world lock, player cap, selected character, etc.
    if (worldLocked)
        return Task.FromResult(ClientAuthenticationResult.ServerFull);
    return Task.FromResult(ClientAuthenticationResult.WorldLoginSuccess);
}
```

### Subscribing to Authentication Events

```csharp
authenticator.OnClientAuthenticationResult += (conn, authenticated) =>
{
    if (authenticated)
        Log.Info("Auth", $"Client {conn.ClientId} authenticated successfully.");
};
```

## Operational Checks

| Check | How to Verify |
|-------|---------------|
| LoginServer reached the transport | Log: `[wt:INFO] Server started on <address>:7770`. If the process is alive but this never appears and `login_servers.last_pulse` is stale, startup stalled before `StartServer()` |
| Startup registration recovered | On a database that is slow to come up, expect retry lines, then success. After the final attempt the process exits with code 1 rather than idling unbound |
| Signing-key KEK loaded | No `"Signing-key KEK not provisioned — persisting raw HMAC key"` warning. That warning means World/Scene servers cannot unwrap tokens |
| Workers started | Log output: `"Workers initialized (Verify=2, Proof=2)"` or `"Workers initialized (Token=2)"` |
| Handshake completing | Client receives `ServerHandshake` with X25519 public key and agreed version |
| SRP verify processing | Client receives `SrpVerifyResponseBroadcast` with encrypted salt and server ephemeral |
| SRP proof accepted | Client receives `SrpSuccessBroadcast` with encrypted server proof and auth token |
| Token auth accepted | Client receives `ClientAuthResultBroadcast` with `LoginSuccess` / `WorldLoginSuccess` / `SceneLoginSuccess` |
| Stale auth sweep active | Connections purged 15 s after their last progress; unanswered two-factor prompts told `TwoFactorExpired` and purged after `TwoFactorWindowSeconds`, logged at Debug ("two-factor prompt(s) went unanswered ... told TwoFactorExpired") |
| Rate limiting active | `ServerBusy` result returned to rate-limited clients |
| Global handshake cap | Silent drop (no disconnect) when rate exceeded; handshake counter resets each second on the monotonic clock |
| Pending auth cap | Login Server: past the cap (1,000 by default) handshakes join the login queue. World/Scene: log warning `"Pending auth cap (10000) reached — handshake(s) dropped."` (rate-limited to 1 per 5 s) |
| Main-thread back-pressure | Log warning: `"Main-thread queue back-pressure: N actions remain after draining 100."` |
| Hop token minted | Debug log `"Hop token minted for conn=N len=... keys=K"`. Every Login→World and World→Scene hop mints one, so this is Debug on purpose — and it deliberately omits the client's address |
| Hop token mint failed | Warning `"Hop token mint FAILED for conn=N — sending empty token."`; the client still receives a `ConnectionTokenBroadcast` with an empty token |
| Hop token flood | Send `RequestConnectionTokenBroadcast` twice within one second on the same connection — the second is dropped with no reply |
| Signing keys rotated | `Info`: `"Connection token keys changed: now N active key(s) (was ...)"`. A steady state logs `"Connection token keys unchanged"` at Debug only |
| Cookie rotation | In-flight handshakes with old cookies fail verification and disconnect after authenticator restart |
| Token revocation | `TokenRevoked` result returned for revoked tokens |
| Token expiration | `TokenExpired` result returned for expired tokens |
| Graceful shutdown | Workers stop, channels complete, HMAC key zeroed, shared state cleared |

## Flow Diagram

### High-Level Overview

```mermaid
flowchart LR
    Client[Unity Client] -->|connect + token| Auth[Server Authentication]
    Auth -->|verify token| DB[(PostgreSQL Tokens)]
    Auth -->|attach session| Conn[Connection state]
    Auth -->|approve / reject| Client
    Auth -->|on failure| Kick[KickRequest]
```

### SRP-6a Authentication (LoginServer)

#### Phase 1: Key Exchange (Inline — No Channel)

```
Client                              Server (Network Thread)
  │                                      │
  │── ClientHandshake ─────────────────► │  OnServerClientHandshakeReceived()
  │   { PublicKey (X25519) }             │    • Cookie == null → compute HMAC cookie, reply
  │◄── ServerHandshake ──────────────── │    • { Cookie } (no PublicKey)
  │   { Cookie }                         │
  │                                      │
  │── ClientHandshake ─────────────────► │  OnServerClientHandshakeReceived()
  │   { PublicKey, Cookie }              │    • Verify cookie (current + previous time bucket)
  │                                      │    • Per-IP burst limit (8 per 2 s window)
  │                                      │    • Global rate limit (500/s)
  │                                      │    • Pending auth cap check (1,000 Login /
  │                                      │      10,000 World, Scene; Login → queue)
  │                                      │    • Version negotiation (min/max → agreed)
  │                                      │    • AddConnectionEncryptionData()
  │                                      │    • X25519 ECDH + transcript hash + HKDF-SHA256
  │                                      │      → directional AES keys + session prefix
  │◄── ServerHandshake ──────────────── │    • { ServerPublicKey, AgreedVersion }
```

#### Phase 2: SRP Verify (Bounded Channel)

```
Client                              Server
  │                                      │
  │── SrpVerifyRequestBroadcast ───────► │  UDP Gate → verifyChannel
  │   { Username (enc), Ephemeral (enc)} │    • Per-IP debounce (1 s)
  │                                      │    • AuthState: Handshake → VerifyPending
  │                                      │    • DropWrite rollback on channel full
  │                                      │
  │                                      │  Worker: ProcessSrpVerifyAsync()
  │                                      │    • Consume seq-1: AES-GCM decrypt username
  │                                      │    • StrictUtf8 decode (DecoderFallbackException → zero + disconnect)
  │                                      │    • ZeroMemory on decrypted byte arrays
  │                                      │    • IsAllowedUsername validation
  │                                      │    • Per-account verify debounce (2 s)
  │                                      │    • Consume seq: AES-GCM decrypt public ephemeral
  │                                      │    • DB: FetchForLoginAsync(username)
  │                                      │    • RefreshAuthTtl (hard deadline enforced)
  │                                      │    • Non-existent account → fake SRP tuple + per-username HMAC salt
  │                                      │    • AddConnectionAccount (VerifyPending → WaitingForProof)
  │                                      │    • AES-GCM encrypt salt + server ephemeral
  │◄── SrpVerifyResponseBroadcast ──── │    • Enqueue → Main Thread Broadcast
  │   { Salt (enc), Ephemeral (enc) }   │
```

#### Phase 3: SRP Proof (Bounded Channel)

```
Client                              Server
  │                                      │
  │── SrpProofBroadcast ──────────────► │  UDP Gate → proofChannel
  │   { ClientProof (encrypted) }       │    • AuthState: WaitingForProof → ProofPending
  │                                      │    • DropWrite rollback on channel full
  │                                      │
  │                                      │  Worker: ProcessSrpProofAsync()
  │                                      │    • Consume seq: AES-GCM decrypt client proof
  │                                      │    • ZeroMemory on decrypted byte array
  │                                      │    • Atomically: validate proof + advance ProofPending → SrpSuccess
  │                                      │    • RefreshAuthTtl after SRP modular exponentiation
  │                                      │    • Deferred online check via ICharacterService.FetchManyAsync
  │                                      │    • Online → kick-request debounce + IKickRequestService.PersistAsync
  │                                      │    • TryLoginAsync() (virtual — subclass-specific)
  │                                      │    • Connection closed meanwhile → purge, issue nothing
  │                                      │    • Generate HMAC-signed auth token (if signing key available)
  │                                      │    • Persist token hash via IAuthTokenService.IssueAsync
  │                                      │    • AES-GCM encrypt server proof + token
  │                                      │    • Enqueue CompleteSignIn → Main Thread:
  │                                      │      still active? advance SrpSuccess → Authenticated
  │◄── SrpSuccessBroadcast ──────────── │    • Broadcast
  │   { ServerProof (enc), Token (enc)} │    • OnAuthentication(conn, true)
  │                                      │    • ClearSrpState()
```

#### Phase 3.5: Two-Factor Authentication (Conditional)

If the account has TOTP enabled (`accountData.TotpEnabled == true`), the SRP proof handler defers token issuance and enters a TOTP verification phase. The client receives `TwoFactorRequired` instead of `SrpSuccessBroadcast`.

```
Client                              Server
  │                                      │
  │◄── ClientAuthResultBroadcast ────── │  ProcessSrpProofAsync()
  │   { TwoFactorRequired }             │    • SRP proof valid, 2FA enabled
  │                                      │    • Create TotpPendingState (attempts, serverProof, accessLevel)
  │                                      │    • BeginAwaitingTwoFactor: TwoFactorWindowSeconds (120 s) from now
  │                                      │    • State remains at SrpSuccess (not Authenticated)
  │                                      │
  │── TwoFactorVerifyBroadcast ────────► │  UDP Gate → totpSemaphore
  │   { Code (encrypted), Seq }          │    • Increment TotpPendingState.Attempts (volatile)
  │                                      │    • Acquire totpSemaphore (MaxConcurrent=4)
  │                                      │    • ResumeAuthentication: the check is machine work (15 s TTL)
  │                                      │
  │                                      │  Worker: ProcessTwoFactorVerifyAsync()
  │                                      │    • Consume seq: AES-GCM decrypt code
  │                                      │    • Per-username lockout check (15 failures / 5 min)
  │                                      │    • Detect code format:
  │                                      │      ┌── 6-digit numeric → TOTP path
  │                                      │      │   • Decrypt TOTP secret with master key
  │                                      │      │   • VerifyTotpCode (±1 step, anti-replay)
  │                                      │      │   • Persist last-used window
  │                                      │      │
  │                                      │      └── XXXXX-XXXXX hex → Recovery code path
  │                                      │          • FetchUnusedByAccountAsync()
  │                                      │          • VerifyRecoveryCode (PBKDF2-SHA256)
  │                                      │          • ConsumeCodeAsync() on match
  │                                      │
  │                                      │    • On failure: track per-username, re-prompt with a fresh
  │                                      │      window (TwoFactorInvalid), or end with TwoFactorExpired
  │                                      │      after the 5th (ServerBusy if it could not be checked)
  │                                      │    • On success: connection closed meanwhile → purge, issue nothing
  │                                      │    • Encrypt server proof + generate auth token
  │                                      │    • CompleteSignIn (main thread): still active?
  │                                      │      SrpSuccess → Authenticated
  │◄── SrpSuccessBroadcast ──────────── │    • Broadcast
  │   { ServerProof (enc), Token (enc)} │    • OnAuthentication(conn, true)
  │                                      │    • ClearSrpState()
  │                                      │
  │  No code within TwoFactorWindowSeconds │
  │◄── ClientAuthResultBroadcast ────── │  Stale sweep (main thread)
  │   { TwoFactorExpired }              │    • reliable, then disconnect (flushes it) + purge
```

### Token Authentication (World/Scene Server)

```
Client                              Server (Network Thread)
  │                                      │
  │── ClientHandshake ─────────────────► │  (Same cookie + ECDH flow as above)
  │◄── ServerHandshake ──────────────── │
  │                                      │
  │── TokenAuthBroadcast ──────────────► │  UDP Gate → tokenChannel
  │   { Token (encrypted) }             │    • AuthState: Handshake → TokenPending
  │                                      │    • Payload size check (≤ 2048 bytes)
  │                                      │
  │                                      │  Worker: ProcessTokenAuthAsync()
  │                                      │    • Consume seq: AES-GCM decrypt token
  │                                      │    • Validate minimum token structure (≥ 69 bytes)
  │                                      │    • Parse loginServerId from token payload
  │                                      │    • DB: Fetch signing key for issuing LoginServer
  │                                      │    • RefreshAuthTtl after DB fetch
  │                                      │    • Timing-equalized HMAC verify (random key on miss)
  │                                      │    • Check expiration (DateTime.UtcNow ≥ expiresUtc)
  │                                      │    • Check revocation via token hash DB lookup
  │                                      │    • RefreshAuthTtl after revocation check
  │                                      │    • AddConnectionAccount(conn, accountName, AccessLevel.Player)
  │                                      │    • TryLoginAsync() (virtual — WorldServer/SceneServer logic)
  │◄── ClientAuthResultBroadcast ────── │    • Enqueue → Main Thread Broadcast
  │   { Result }                         │    • OnAuthentication(conn, authenticated)
  │                                      │    • Advance TokenPending → Authenticated
```

### Failure Handling

On failure at any step, workers call `RejectAndPurge(conn, result)` which atomically:
1. Enqueues a `ClientAuthResultBroadcast` on `Channel.Reliable` to the main thread.
2. Disconnects the client after the broadcast is sent.
3. Purges all transient auth state via `PurgeConnectionAuthState`.

#### Pre-authentication rejections say nothing, deliberately

`RejectAndPurge` covers failures the server is willing to describe — a bad password, a banned
account, a full server. The rejections in `OnServerClientHandshakeReceivedAsync` are a different
class and are answered with a bare `conn.Disconnect(true)` and no broadcast at all:

| Rejection | Why it stays silent |
|---|---|
| Oversized `PublicKey` / `Cookie` / `ConnectionToken` / `GameVersion` | Confirming which field tripped maps the size limits |
| `MinVersion == 0`, `MaxVersion == 0`, or `MinVersion > MaxVersion` | Confirming the accepted range hands over the negotiation window |
| Handshake rate limit tripped (initial cookieless handshake only) | An answer turns the limiter into a timing oracle for its own window and key derivation |
| Connection-token HMAC verification failed | A distinguishable response is an oracle against the token signing key |
| No connection token **and** no cached real IP | Same — it reveals whether an IP is already known to the server |
| `conn.IsAuthenticated` already true | A duplicate handshake on an authenticated connection is not a client this server owes an answer |

This is a deliberate trade, and it has a cost: the client sees only a closed transport. The
client is therefore responsible for reporting it — the login panels track whether *any*
`ClientAuthenticationResult` arrived before the connection stopped, and if none did they say the
connection was closed before it answered rather than silently resetting the form. See
[Deliberate disconnects explain themselves](../../../../../../CONNECTION_PIPELINE.md#deliberate-disconnects-explain-themselves)
in the connection pipeline.

Note the one rejection that is **not** silent: reaching authentication capacity defers to
`LoginQueueSystem` via `OnHandshakeDeferred`, and only answers `ServerBusy` when the queue is
also full. A deferred client keeps its connection and is told its position.

## Project Structure

### Directory Tree

```
# FishMMO-Auth: three netstandard2.1 libraries auto-copied to Assets/Dependencies/. The tree merges them by folder:
# FishMMO-AuthShared.dll holds Core/Enums, ConnectionEncryptionData, ClientSrpData, CryptoHelper and Services;
# FishMMO-ClientAuth.dll holds ClientAuthenticatorCore; everything else is in FishMMO-ServerAuth.dll.
FishMMO-Auth/
├── Core/
│   ├── Enums/
│   │   ├── AuthState.cs                       # Enum: Handshake → VerifyPending → … → Authenticated
│   │   ├── AccessLevel.cs                     # Enum: Player, Moderator, Admin, etc.
│   │   └── ClientAuthenticationResult.cs      # Enum: auth result codes
│   ├── Interfaces/
│   │   ├── IAccountManager.cs                 # Thread-safe account/connection state management
│   │   ├── ISrpAccountManager.cs              # SRP-specific account manager (LoginServer)
│   │   └── ITokenAccountManager.cs            # Token-specific account manager (World/Scene)
│   ├── MonotonicClock.cs                      # Internal Stopwatch clock for local durations
│   ├── PendingAuthRules.cs                    # PendingAuthPhase + the pending-auth time limits (pure)
│   └── Collections/
│       ├── ExpiringKeyTracker.cs              # Keyed debounce/rate-limit (head-first expiry queue)
│       ├── FixedWindowCounter.cs              # Per-key count in a window opened by the first event (lockouts, IP burst)
│       ├── LastSeenCacheTracker.cs            # Key/value cache with TTL by last-seen timestamp
│       ├── PendingAuthTracker.cs              # Pending auths in two deadline-ordered lists (TTL / 2FA window)
│       └── ArrivalOrderTracker.cs             # Oldest-first tracker for stale-connection sweeps
│
└── Implementation/
    ├── Auth/
    │   ├── BaseAuthenticatorCore.cs           # Abstract base: handshake, TTL sweeps, workers, rate limits, cookie, nonce
    │   ├── SrpAuthenticatorCore.cs            # Abstract SRP-6a pipeline: bounded channels, verify/proof workers, TOTP
    │   ├── TokenAuthenticatorCore.cs          # Abstract token pipeline: bounded channel, token worker, revocation
    │   └── ClientAuthenticatorCore.cs         # Abstract client-side auth flow
    ├── Account/
    │   ├── AccountManager.cs                  # Thread-safe base: all dictionaries, CAS machine, sweep tracking
    │   ├── SrpAccountManager.cs               # SRP extension: AddConnectionAccount, SweepUnauthenticated
    │   └── TokenAccountManager.cs             # Token extension: AddConnectionAccount (name + ACL)
    ├── Connection/
    │   ├── AccountData.cs                     # Access level + auth state + SRP data container
    │   └── ConnectionEncryptionData.cs        # Per-connection AES-256 keys, nonce contexts, sequence tracking
    ├── SRP/
    │   ├── ServerSrpData.cs                   # Server SRP session state (ephemeral, proof, verifier)
    │   └── ClientSrpData.cs                   # Client SRP session state
    ├── Requests/
    │   ├── SrpVerifyRequest.cs                # Immutable request struct (encrypted credentials)
    │   └── SrpProofRequest.cs                 # Immutable request struct (encrypted proof)
    └── Services/
        ├── HandshakeService.cs                # X25519 ECDH key agreement, cookie HMAC (client + server sides)
        ├── SrpService.cs                      # Server-side SRP encrypt/decrypt, fake SRP verifier generation
        └── TokenService.cs                    # Token generation, HMAC signing, structure verification

# FishMMO-Unity (this assembly)
Server/
├── Core/Authentication/
│   └── IAuthenticatorQueueData.cs             # Legacy interface for bounded channels + CTS runtime data
│
├── Implementation/Authentication/             # FishNet-typed composition wrappers (this directory)
│   ├── IServerAuthenticator.cs                # Interface: Server ref + worker lifecycle
│   ├── BaseServerAuthenticator.cs             # Composition host: owns Core, routes FishNet events to core
│   ├── ServerAuthenticator.cs                 # SRP wrapper: inner ServerAuthenticatorCore : SrpAuthenticatorCore<NetworkConnection>
│   ├── TokenServerAuthenticator.cs            # Token wrapper: inner TokenCore : TokenAuthenticatorCore<NetworkConnection>
│   ├── AccountVerificationPolicy.cs           # Single source of truth for the email-verification gate (AutoVerifyAccounts)
│   └── SigningKeyKekProvider.cs               # Loads signing_key_kek from deployment_secrets (async; never blocks)
│
└── Implementation/World/
    ├── WorldServer/Authentication/
    │   └── WorldServerAuthenticator.cs        # Subclass of TokenServerAuthenticator: world admission (player cap, character check)
    └── SceneServer/Authentication/
        └── SceneServerAuthenticator.cs        # Subclass of TokenServerAuthenticator: scene-transfer pass-through
```

### Related Modules

```
Shared/
└── Implementation/Network/Authentication/
    └── AuthenticationBroadcasts.cs            # ClientHandshake, ServerHandshake, SrpVerify/Proof/Success, AuthResult
```

### Composition and Inheritance

C# single-inheritance prevents a MonoBehaviour from also extending `BaseAuthenticatorCore<TConnection>`. The pattern is composition via inner sealed classes:

```
# Class hierarchy
Authenticator (FishNet MonoBehaviour)
└── BaseServerAuthenticator              # owns Core; routes FishNet lifecycle to it
    ├── ServerAuthenticator              # this directory — inner: ServerAuthenticatorCore : SrpAuthenticatorCore<NetworkConnection>
    └── TokenServerAuthenticator         # this directory — inner: TokenCore : TokenAuthenticatorCore<NetworkConnection>
        ├── WorldServerAuthenticator     # in Server/Implementation/World/WorldServer/Authentication/
        │                                # — overrides TryLoginAsync + OnAuthSweep (player cap, character check)
        └── SceneServerAuthenticator     # in Server/Implementation/World/SceneServer/Authentication/
                                         # — overrides TryLoginAsync (scene pass-through)

# FishMMO-Auth core abstract hierarchy
BaseAuthenticatorCore<TConnection>
├── SrpAuthenticatorCore<TConnection>    # used as base for ServerAuthenticatorCore (inner class)
└── TokenAuthenticatorCore<TConnection>  # used as base for TokenCore (inner class)

# Inner sealed class example (ServerAuthenticator.cs)
private sealed class ServerAuthenticatorCore : SrpAuthenticatorCore<NetworkConnection>
{
    // implements all abstract callbacks by routing to _outer (the ServerAuthenticator instance)
}
```

### Key Interfaces and Classes

- **`IServerAuthenticator`** — Unity interface exposing `Server` property, `InitializeWorkers()`, and `ShutdownWorkers()`. Consumed by `FishNetNetworkWrapper.AttachLoginAuthenticator`.
- **`BaseServerAuthenticator`** — Abstract Unity composition host. Holds `protected abstract BaseAuthenticatorCore<NetworkConnection> Core`. Owns the `ConcurrentQueue<Action>` drained by `Update()`, handles `InitializeOnce`, `OnRemoteConnectionState`, `ClientHandshake` broadcast routing, and the `OnAuthSweep()` / `OnUpdate()` / `OnConnectionStopped()` / `TryLoginAsync()` virtual hooks. `OnConnectionStopped(conn)` fires before the core purges its own auth state, so subclasses can drop per-connection state that depends on the account or encryption entries. Includes an `OnDestroy()` failsafe that calls `ShutdownWorkers()`.
- **`ServerAuthenticator`** — SRP wrapper (LoginServer). Inspector fields: `tokenExpirationMinutes`. Contains inner `ServerAuthenticatorCore : SrpAuthenticatorCore<NetworkConnection>` which implements all abstract callbacks by routing to `_outer`. The outer class provides DB method implementations (`FetchAccountForLoginCoreAsync`, `CheckIsOnlineCoreAsync`, `PersistTokenHashCoreAsync`, `VerifyTotpCodeCoreAsync`, etc.).
- **`TokenServerAuthenticator`** — Token wrapper (base for World/Scene servers). Inspector fields: `renewalTokenExpirationMinutes`, `renewalRefreshFraction`. Contains inner `TokenCore : TokenAuthenticatorCore<NetworkConnection>`. Provides `FetchSigningKeyCoreAsync` and `CheckTokenRevocationCoreAsync`, and owns the periodic token-renewal sweep (see below). Subclassed by `WorldServerAuthenticator` and `SceneServerAuthenticator` (both located outside this directory under `Server/Implementation/World/...`).
- **`BaseAuthenticatorCore<TConnection>`** (FishMMO-Auth) — Engine-independent base: cookie challenge, X25519 handshake, stale-auth TTL sweep, pending-auth cap, global/per-IP handshake rate limits, worker lifecycle (`InitializeWorkers`, `ShutdownWorkers`, `Tick`), and `HandleConnectionStopped`.
- **`SrpAuthenticatorCore<TConnection>`** (FishMMO-Auth) — All SRP-6a logic: bounded verify/proof channels, workers, fake SRP verifier, TOTP, per-IP/account debounce, IP cache, kick-request debounce, token generation. `TickRateLimits()` must be called each frame from the Unity wrapper's `OnUpdate()`.
- **`TokenAuthenticatorCore<TConnection>`** (FishMMO-Auth) — All token-auth logic: bounded token channel, worker, HMAC verification with timing equalization, expiration and revocation checks.

### Broadcast Types

| Broadcast | Direction | Contents |
|-----------|-----------|----------|
| `ClientHandshake` | Client → Server | X25519 public key, cookie (phase 2), min/max protocol version |
| `ServerHandshake` | Server → Client | X25519 public key (phase 2) or cookie (phase 1), agreed version |
| `SrpVerifyRequestBroadcast` | Client → Server | Encrypted username + client public ephemeral |
| `SrpVerifyResponseBroadcast` | Server → Client | Encrypted salt + server public ephemeral |
| `SrpProofBroadcast` | Client → Server | Encrypted client proof |
| `SrpSuccessBroadcast` | Server → Client | Encrypted server proof + auth result + encrypted token |
| `TokenAuthBroadcast` | Client → Server | Encrypted auth token |
| `TwoFactorVerifyBroadcast` | Client → Server | Encrypted TOTP or recovery code + sequence number |
| `RequestConnectionTokenBroadcast` | Client → Server | Ask for a hop token for the next server (requires an authenticated connection) |
| `ConnectionTokenBroadcast` | Server → Client | The minted hop token, or an empty string when minting failed |
| `ClientAuthResultBroadcast` | Server → Client | Authentication result code |

### Authentication Results

| Result | Meaning |
|--------|---------|
| `SrpVerify` | SRP verify phase completed, awaiting proof |
| `LoginSuccess` | Full SRP authentication succeeded |
| `InvalidUsernameOrPassword` | Credentials failed or SRP proof invalid |
| `AlreadyOnline` | Account has an online character (kick request issued) |
| `Banned` | Account is banned |
| `ServerBusy` | Channel full, services unavailable, or rate-limited |
| `WorldLoginSuccess` | World-server entry approved |
| `SceneLoginSuccess` | Scene-server entry approved |
| `ServerFull` | World server locked or at capacity |
| `NoCharacterSelected` | No selected character for world entry |
| `AccountUnverified` | Account exists but email not verified (username login only) |
| `TwoFactorRequired` | SRP proof valid; TOTP/recovery code required to complete login |
| `TwoFactorInvalid` | TOTP code or recovery code verification failed; another code may be sent |
| `TwoFactorExpired` | The two-factor step ended without signing in and the connection is closing: the prompt's window ran out (arrives unasked) or the last allowed code was wrong (answers that code) |
| `TokenInvalid` | Token HMAC verification failed or structure invalid |
| `TokenExpired` | Token past expiration time |
| `TokenRevoked` | Token revoked in database |
| `TokenDecryptFailed` | Client-only: SRP login succeeded but auth token decryption failed (non-fatal, not sent over wire) |

### Security Summary

| Defence | Mechanism |
|---------|-----------|
| AES-256-GCM with AAD binding | `(messageType, agreedVersion, sequenceNumber)` — cross-message swap → GCM tag failure |
| Counter-based nonce | `[prefix(4B)‖dir(1B)‖pad(3B)‖counter(4B)]` — overflow guard at `uint.MaxValue` |
| Strict UTF-8 | `DecoderFallbackException` → `ZeroMemory` + disconnect |
| Buffer zeroing | `CryptographicOperations.ZeroMemory()` on all decrypted data |
| Constant-time compare | `CryptographicOperations.FixedTimeEquals` for proofs, cookies, tokens |
| Forward secrecy | Ephemeral X25519 keypairs discarded after ECDH |
| Transcript binding | SHA-256 hash of `(domain‖clientPub‖serverPub‖versions)` fed into HKDF |
| Cookie challenge | Stateless HMAC-SHA256, time-bucketed, fail-closed rotation |
| Fake SRP state | Pre-computed verifier + per-username HMAC-SHA512 salt derivation |
| Email enumeration prevention | Unverified accounts on email login use fake SRP (same as non-existent) |
| TOTP anti-replay | Persisted last-used window; conditional DB update rejects same-window reuse |
| Recovery code one-time use | Matched code consumed via `ConsumeCodeAsync` immediately after verification |
| Per-username TOTP lockout | 15 failures within 5 min of the first, cross-connection; fixed-window tracker, head-first sweep |
| Cookie HMAC IP length prefix | 2-byte big-endian IP length prefix eliminates variable-length concatenation ambiguity |
| Error indistinguishability | Generic failures, no protocol-level detail |

### Cleanup and Lifecycle

| Trigger | Action |
|---------|--------|
| **Client Disconnect** | `OnRemoteConnectionState` purges transient auth state + `AccountManager` data |
| **Worker Shutdown** | `ShutdownWorkers()` → complete channel writers → cancel CTS → drain main-thread queue → clear shared state → zero HMAC key |
| **Stale Auth Sweep** | Per-frame head-only sweep disconnects + purges pending sessions: 15 s after last progress (60 s cap on extensions), or `TwoFactorWindowSeconds` (120 s) after an unanswered two-factor prompt |
| **AccountManager Backstop** | `SweepUnauthenticatedConnections()` with oldest-first tracking purges stale SRP/encryption state |
| **ExpiringKeyTracker Sweep** | `OnAuthSweep()` / `OnUpdate()` in subclasses evicts stale debounce/rate-limit entries |
| **Token Renewal Sweep** | `TokenServerAuthenticator.SweepTokenRenewals()` (every 5 s) re-mints tokens due for refresh; entries are removed on `OnConnectionStopped` and cleared by `ShutdownWorkers()` |
| **Cookie Key Rotation** | `InitializeWorkers()` regenerates HMAC key; `ShutdownWorkers()` zeroes it — in-flight cookies fail-closed |
| **Connection-Token Key Refresh** | `KeyRefreshLoop` reloads `s_dbConnectionTokenKeyMap` from the database every 60 s; only a changed key set is logged above `Debug` |
| **Rate-limiter sweeps** | Each auth sweep evicts expired entries from the handshake, token-mint (`maxScan: 64`, `maxRemove: 16`) and revocation limiters (the global one holds a single key, so it sweeps 1/1) |

### Token Renewal

World and Scene servers re-mint each connection's auth token on a timer, not only when it
authenticates. A scene transfer is a re-authentication — the scene server releases the
character and disconnects the client, which reconnects to the World server and presents its
stored token — so a session that stayed in one scene longer than the token lifetime would
otherwise arrive with an expired token and be dropped to the login screen.

`HandleTokenAuthSuccessAsync` registers a `TokenRenewalState` per ClientId (account, access
level, LoginServer ID, next-attempt time) and issues the first token.
`SweepTokenRenewals()` runs from `OnUpdate()` and re-issues once `RenewalInterval`
(`renewalRefreshFraction` × lifetime, default half) has elapsed, backing off exponentially on
failure up to the renewal interval.

Three invariants make repeated renewal over one connection safe. Breaking any of them
silently disables renewal for the rest of the session:

1. **Build and persist before encrypting.** `TokenService.EncryptTokenForSend` consumes a
   sequence number from the connection's server→client nonce context, and the client derives
   its decryption nonce from its own receive counter. A token encrypted but never delivered
   desynchronises them permanently. Every fallible step — real-IP resolution, signing-key
   fetch, `BuildToken`, the `IssueAsync` write — happens first. If the broadcast itself
   throws, the connection is dropped so the client re-authenticates on a fresh channel.
2. **One renewal in flight per connection.** Two overlapping renewals take sequence numbers
   `N` and `N+1` and may reach the main thread in either order; the client rejects anything
   that is not exactly the next sequence. A CAS guard on `TokenRenewalState.InFlight`
   serialises them.
3. **Never mint without a verified real IP.** Scene `TokenAuth` requires `RealIp` (v4+), so a
   token minted without one is guaranteed to be rejected at the next hop. Aborting leaves the
   client holding its current, still-valid token.

Because FishNet recycles ClientIds, a renewal re-checks that its `TokenRenewalState` is still
the registered one before touching the encryption channel, so a renewal scheduled for a
closed connection cannot be delivered to its replacement.

### Extensibility

`TryLoginAsync` is `internal virtual` on `BaseServerAuthenticator`, returning `Task<ClientAuthenticationResult>`. Subclasses override for server-type-specific admission logic:

- **LoginServer** (`ServerAuthenticator`) — Default: returns `LoginSuccess`.
- **WorldServer** (`WorldServerAuthenticator` — located under `Server/Implementation/World/WorldServer/Authentication/`) — Checks world lock, player cap, selected character via `ExpiringKeyTracker`-rate-limited DB query.
- **SceneServer** (`SceneServerAuthenticator` — located under `Server/Implementation/World/SceneServer/Authentication/`) — Scene-transfer pass-through.

### External Dependencies

| Dependency | Purpose |
|------------|---------|
| `FishNet.Authenticating.Authenticator` | Base class for auth lifecycle |
| `FishNet.Connection.NetworkConnection` | Connection type (`TConnection`) |
| `System.Threading.Channels` | Bounded async producer-consumer queues |
| `SecureRemotePassword` | SRP-6a library (2048-bit group, SHA-512) |
| `FishMMO-AuthShared.dll` | Shared auth library: `CryptoHelper` (AES-256-GCM, X25519 ECDH, HKDF-SHA256, `GcmNonceContext`, nonce builder, `StrictUtf8`, constant-time compare), `ConnectionEncryptionData`, `AuthState`, `AccessLevel`, `ClientAuthenticationResult`, `HandshakeService`, `SrpService`, `TokenService` |
| `FishMMO-ServerAuth.dll` | Server auth library: the authenticator cores, account managers, `IAccountManager`, `ISrpAccountManager`, `ITokenAccountManager`, `ServerSrpData`, `SrpVerifyRequest`, `SrpProofRequest`, and the collections below |
| `FishMMO.Shared.Authentication` | Centralized validation rules (`IsAllowedUsername`, `IsAllowedPassword`) |
| `IAccountService` | Database: fetch account salt/verifier for SRP |
| `ICharacterService` | Database: check online characters |
| `IKickRequestService` | Database: persist kick requests for already-online accounts |
| `IAuthTokenService` | Database: issue/fetch/revoke auth tokens by hash |
| `ILoginServerSigningKeyService` | Database: fetch HMAC signing keys by LoginServer ID |
| `ITwoFactorRecoveryCodeService` | Database: fetch unused recovery code hashes, consume used codes |
| `ExpiringKeyTracker<T>` | Head-first expiry queue for bounded rate limiting |
| `LastSeenCacheTracker<K, V>` | TTL cache with bounded sweep for IP/encryption caches |
| `ArrivalOrderTracker<T>` *(in `FishMMO-ServerAuth.dll` — `FishMMO.Auth.Core.Collections`)* | Oldest-first tracking for stale-connection sweeps |
| `PendingAuthTracker<T>` *(in `FishMMO-ServerAuth.dll` — `FishMMO.Auth.Core.Collections`)* | Connections between handshake and authentication, authenticating or awaiting a two-factor code; head-only sweep over two deadline-ordered lists. Its rules are `PendingAuthRules` (`FishMMO.Auth.Core`) |
| `FishMMO.Logging.Log` | Structured async logging |

## License

This module is part of the FishMMO project and is subject to the FishMMO project license.

## Channel selection for terminal results

Every `BroadcastAuthResult` call site sends **Reliable**. The two `ServerBusy` rejections in
`OnHandshakeDeferred` previously sent Unreliable; that is the terminal answer to a handshake,
with no retry behind it and nothing else ever sent on the connection, so dropping it left the
client on "Connecting..." for the full 15 s handshake timeout and then disconnected it with no
reason given.

The same rule governs `LoginQueueSystem.SendPositionUpdate`: a positive queue position is a
periodic progress report and is re-sent every sweep, so Unreliable is correct; position **0**
(admitted — re-send your handshake) and **-1** (queue cancelled) are one-shot state transitions
and are sent Reliable. An admitted client has already been popped off the queue, so a dropped
admission stranded it until the handshake timeout.

Queue purge and shutdown also use `conn.Disconnect(false)` rather than `true`: the immediate
form stops the transport outright and discards anything still queued for send — including the
cancellation notice sent on the line above.

`WorldSceneSystem` applies the same three rules to `WorldSceneQueuePositionBroadcast`, which
gives the World → Scene hop the feedback this queue gives the login hop. See
[World Scene System → Scene-routing queue feedback](../World/WorldServer/WorldScene/README.md#scene-routing-queue-feedback).

> Handshake receipt is logged at **Debug**, not Warning. It fires on every connection attempt
> including every healthy one, and at Warning level a busy login server buries its real warnings
> under one line per attempt.
