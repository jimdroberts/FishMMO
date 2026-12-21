# World Scene System

**Short description:** WorldServer subsystem that routes authenticated players into the correct open-world or instanced scene endpoint, managing waiting queues, scene-server address resolution, connection counting, write-through TTL caching, request debounce, and queue-TTL hardening with all database work async and all FishNet/Unity state mutations marshalled onto the main thread.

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
- [Scene-routing queue feedback](#scene-routing-queue-feedback)
- [Keeping a place in line](#keeping-a-place-in-line)
- [Routing safety nets](#routing-safety-nets)

## Overview

The World Scene system routes authenticated world-server players into the correct scene endpoint. It supports both open-world and instance scene flows, maintains waiting queues while scenes are loading, coordinates scene-server assignment, and keeps a live connection-count metric used by world admission logic. Database work is asynchronous; all FishNet/Unity state mutations are marshalled onto the main thread through a dedicated queue container.

The implementation uses a split execution model:
- **Main thread:** queue/map mutations, FishNet broadcasts, kicks, event callbacks, waiting-queue TTL purge sweeps, debounce cleanup, and scene cache sweeps.
- **Async worker:** DB fetch/update/persist operations, queue orchestration, batch character loading, batch scene-server address resolution, and connection count aggregation via `TryEnqueueAsyncWork`.
- **Main-thread queue:** marshalling async completion actions back to Unity/FishNet-safe context via `IWorldSceneSystemMainThreadQueueData`.

A runtime-data processing gate (`Interlocked.CompareExchange`) prevents overlapping queue-processing cycles. Snapshot-before-async design removes connections from waiting maps before going async, preventing re-processing and stale routing during the async window. The system includes request-debounce, queue-TTL hardening, and a write-through TTL cache layer to reduce database flood risk and prevent stale queue memory growth.

## Supported Platforms

| Platform | Supported | Notes |
|---|---|---|
| Windows | Yes | |
| Linux | Yes | |
| WebGL | N/A | Server-only module |
| Unity 6.7 (6000.7.1f1) | Yes | Required engine version |
| IL2CPP | Yes | Supported scripting backend |

## Features

- Open-world scene routing with preferred `SceneHandle` support (channel switching via `SceneChannelSystem`) and capacity-based fallback assignment using an `InstanceCapacityHeap`
- **One population ceiling for both servers** — `MaxClientsPerInstance` is `WorldSceneSettings.MaximumClientsPerScene` (200), the same constant the scene server clamps its admission cap to, so routing and admission cannot disagree about whether an instance has room
- Instance scene routing with status-aware handling: `Ready` scenes broadcast connect endpoints, `Pending`/`Loading` scenes re-queue, and unknown/terminal statuses fall back to world scene
- Bidirectional queue maps (`WaitingOpenWorldConnections` ↔ `OpenWorldConnectionScenes`, `WaitingInstanceConnections` ↔ `InstanceConnectionScenes`) enabling O(1) add/remove and fast cleanup on disconnect
- Authentication handoff via `WorldServerAuthenticator.OnClientAuthenticationResult` triggering the instance routing flow
- Connection disconnect cleanup via `ServerManager.OnRemoteConnectionState` subscription removing connections from all queues
- Per-account instance-lookup debounce (`ExpiringKeyTracker<string>`) preventing DB flood from rapid reconnect attempts
- Waiting queue TTL purge sweeps removing stale connections that exceed the queue timeout (`WorldQueueTimeoutSeconds`, 180 s), kicking active stale waiters and silently cleaning inactive entries. An open-world wait is timed from the later of joining and the scene's last placement (`lastPlacementAtByScene`, rule `WorldSceneRoutingRules.QueueWaitExpired`), so the TTL fires only when the line has stalled: a queue that is moving never purges its tail. The arrival stamp survives re-queue cycles, and only a terminal outcome (routed, purged, disconnected) clears it
- Scene-routing queue feedback: waiting clients receive a periodic `WorldSceneQueuePositionBroadcast` carrying their position, the size of the queue they are in, an estimated wait, and *why* they are waiting (`Capacity`, `SceneLoading`, `CombatLogoutBody`)
- Defense-in-depth queue size cap (`MAX_WAITING_QUEUE_SIZE = 2500` per queue type) preventing unbounded memory growth
- Write-through TTL cache for scene-server addresses (`SceneServerAddressCache`, default 10 s) with failure-triggered invalidation. The scene instances themselves are read afresh every pass: a list a few seconds old hid an instance that had just finished loading, and another was requested in its place
- **Seats held for players on their way** (`RoutedSeatLedger`): a scene's reported character count is as old as its scene server's last pulse, so a pass counts who holds a live session claim there (`ICharacterService.FetchClaimedSeatsAsync`, one read per cycle) plus a seat for everyone sent who has not arrived. Both the per-scene limit and the per-server cap use it, so they hold in a login rush. A held seat ends when the player's claim appears, when they come back to this world server, or after `RoutedSeatHoldSeconds`. A player who arrives but never finishes loading is disconnected by the scene server's own load watchdogs, which hands back the claim and the seat
- Cache-aware `FetchSceneServerAddressAsync` wrapper with bypass when the TTL is set to 0
- Bounded cache expiry sweeps (`SweepSceneCaches`: max 64 scan, 32 remove per cycle)
- Batch DB integration eliminating N+1 query overhead: `FetchSelectedCharactersByAccountsAsync` for character data, `FetchSceneServersByIDsAsync` for cache-miss server addresses, `ISceneService.FetchWithAgesAsync` for instance rows, and one `ICharacterService.UpdateSceneBatchAsync` per pass for every scene bind
- Capacity-bounded open-world pass: only as many waiting connections as there are free slots are taken, oldest first in the order queue positions are reported (plus any combat-logout holds); the rest stay queued untouched (`WorldSceneRoutingRules.SelectForRouting`)
- **A place in line survives a drop and a purge** — an account whose open-world wait ended without its say (the connection dropped, or the stalled-line purge sent it back) has its place held for `queuePlaceGraceSeconds` (60 s); rejoining the same scene's queue inside the window resumes it. A player who chose **Leave queue** sends `WorldSceneQueueLeaveBroadcast` first and gives the place up. See [Keeping a place in line](#keeping-a-place-in-line)
- Two-pass open-world routing: Pass 1 assigns preferred handles via O(1) dictionary lookup; Pass 2 assigns fallback handles via capacity heap (O(log N) per connection)
- Race guard on all `WorldSceneConnectBroadcast` dispatches: skips broadcast if connection was re-queued during async processing
- Connection count aggregation combining DB scene character totals (one `ISceneService.SumCharacterCountAsync` over Ready scenes) with waiting open-world and instance queue counts, with cached scene character count TTL
- `CleanupAndEnqueueNewSceneIfNeededAsync` requesting new scene-load when connections remain waiting after routing
- Scene-server stale entry cleanup: unreachable scene servers trigger one `DeleteManyAsync` for their instance rows and instance flag clearing before world-scene fallback
- Instance flag management: `ReleaseFromInstanceAsync` clears `CharacterFlags.IsInInstance`, bumps version and persists the updated record; the pass then moves the connection to the open-world queue for the scene on the row it already read
- Per-system main-thread queue isolation with configurable drain cap per frame (`maxMainThreadActionsPerFrame`)
- `RunOnMainThreadAsync` returning `Task<bool>` with immediate false completion on enqueue failure, preventing async callers from hanging on unfulfilled `TaskCompletionSource`
- Graceful shutdown: drains pending main-thread actions, clears all caches and trackers, unsubscribes events, and deletes world-scene DB rows for this world server with a 5-second timeout
- Async worker backpressure via `TryEnqueueAsyncWork` (rejects when queue unavailable/full, releases processing gate on failure)
- **De-duplicated scene requests** — a new instance is asked for through `ISceneService.EnqueueIfUnderOutstandingLimitAsync`, which counts outstanding Pending/Loading rows and inserts in a single statement. The routing pass runs every cycle for as long as anyone is waiting, so an unconditional enqueue produced one request every `WaitQueueRateSeconds` throughout a zone's load — ten stacked copies of one zone for a twenty-second cold start. The limit is derived from how many instances the waiting population could actually fill, capped at `MaxOutstandingSceneLoads`, so a genuine surge still gets parallel loads. The cost of getting it wrong is measured in minutes: an empty extra instance is not eligible for stale unload until `StaleSceneTimeout` (five minutes). Only players without room count towards it (`WorldSceneRoutingRules.WaitingWithoutRoom`): not those held for a body they left in combat, nor those who joined the queue while the pass ran and fit in the seats it left. An instance that finished loading during the pass is used before another is asked for. Nor is one asked for when every scene server able to load it is full (`WorldSceneRoutingRules.SeatsForNewCopies`, by the same seats the routing counts): the players wait for a seat, and the next pass asks once a server has room
- **Batched instance routing** — instance-queue connections are routed in batches of `InstanceRoutingBatchSize` (`ProcessInstanceBatchAsync`): one main-thread hop to take the batch off the queue, one read each for characters, instances and scene servers, at most one bind write, and one main-thread action applying every outcome (`RoutingOutcome`). The decision per connection is the pure table `WorldSceneRoutingRules.DecideInstanceRoute`; instance ages come from the database clock
- **One read per world login** — `WorldServerAuthenticator` reads the selected character and its staff lock together (`FetchSelectedWithLockAsync`), and only a character actually being sent to its instance gets a world bind
- **Lock-aware routing** — scene servers whose `locked` flag is set are skipped by open-world routing (`IsSceneServerRoutable`). Instance routing deliberately ignores the lock: a character bound to a dungeon can only go to the one server hosting it, so refusing there would evict them from their instance rather than drain them
- **Wait-clock hand-over** — a connection released from the instance queue to the open-world queue restarts its expiry clock, because the instance wait is bounded by the scene row's age (`InstanceReadyGraceSeconds`, 180s) and already exceeds the open-world TTL (45s)
- **No host wall clock in any duration** — every wait this system times (queue TTL, reporting clock, residency watchdog, instance-lookup debounce, combat-logout grace, the scene-count and routing caches) is a `MonotonicClock` reading, so an NTP or operator step of the host clock cannot expire every waiting connection at once or hold every debounce shut. Anything compared with a database row is compared by the database: scene-server liveness is `SceneServerData.PulseAgeSeconds`, measured as the row is read, and the dead-host sweep hands `DeleteByStaleSceneServersAsync` an age rather than a cutoff instant

## Prerequisites

- FishMMO server framework with `ServerBehaviour` base class and `DataContainerRegistry`
- FishNet networking library (provides `NetworkConnection`, `ServerManager`)
- `WorldServerAuthenticator` component present in the scene
- Database with `ISceneService`, `ISceneServerService`, and `ICharacterService` service implementations registered
- `WorldSceneDetailsCache` ScriptableObject asset configured with per-scene max client metadata
- `AsyncWorkerData` data container registered for bounded background task execution

## Installation / Build

This is an integrated module within the FishMMO server framework. No separate installation is required. It is included automatically when building or running the WorldServer.

To configure, assign the `WorldSceneSystem` ScriptableObject asset via the Unity Inspector and ensure all required data containers are registered in the `DataContainerRegistry`:
- `WorldSceneSystemRuntimeData`
- `WorldSceneMappingData`
- `WorldSceneSystemMainThreadQueueData`
- `AsyncWorkerData`

The asset is created via the Unity menu: **Assets → Create → FishMMO → Server → WorldServer → World Scene System**.

## Quick Start Guides

### Server Operator

1. Ensure the `WorldServerAuthenticator` component is in the world server scene.
2. Create a `WorldSceneSystem` ScriptableObject via **Assets → Create → FishMMO → Server → WorldServer → World Scene System**.
3. Assign the `WorldSceneDetailsCache` reference in the inspector.
4. Configure inspector fields (see [Configuration](#configuration)) or use defaults.
5. Register the system with the server's `ServerBehaviour` pipeline.
6. Start the world server — the system automatically subscribes to auth and connection events.

### During Operation

- Authenticated clients are automatically routed: instance-flagged characters go through instance routing; others enter the open-world queue.
- Monitor `ConnectionCount` on `WorldSceneMappingData` for live admission metrics.
- If scene servers go down, cached addresses auto-expire (default 10 s) and stale scene entries are cleaned on next routing attempt.
- Waiting queue TTL (default 180 s) automatically purges ghost connections.

## Configuration

### Inspector Fields

| Field | Type | Default | Clamp | Description |
|---|---|---|---|---|
| `maxMainThreadActionsPerFrame` | `int` | `100` | ≥ 1 | Max world-scene actions drained from main-thread queue per frame |
| `instanceLookupDebounceSeconds` | `float` | `3.0` | ≥ 0.1 | Minimum seconds between instance DB routing lookups for the same account |
| `waitingQueueTtlSeconds` | `float` | `180.0` | ≥ 5.0 | Seconds a player waits for a place before being sent back to login; `WorldQueueTimeoutSeconds` in WorldServer.cfg overrides it |
| `queuePlaceGraceSeconds` | `float` | `60.0` | ≥ 0.0 | Seconds an account's open-world place is held after a drop or a purge, for a rejoin of the same scene's queue to resume it. 0 disables |
| `waitingQueueSweepIntervalSeconds` | `float` | `5.0` | ≥ 1.0 | Seconds between stale waiting-queue purge sweeps |
| `debounceCleanupIntervalSeconds` | `float` | `60.0` | ≥ 5.0 | Seconds between stale debounce-entry cleanup sweeps |
| `debounceCleanupMaxScanPerSweep` | `int` | `256` | ≥ 1 | Max account debounce entries scanned per cleanup sweep |
| `debounceCleanupMaxRemovalsPerSweep` | `int` | `128` | ≥ 1 | Max account debounce entries removed per cleanup sweep |
| `waitingQueuePurgeMaxPerSweep` | `int` | `128` | ≥ 1 | Max stale queued connections purged per waiting-queue sweep |
| `queuePositionUpdateRateSeconds` | `float` | `2.0` | ≥ 0.5 | Seconds between scene-routing queue position broadcasts sent to waiting clients |
| `sceneInstanceCacheTtlSeconds` | `float` | `5.0` | ≥ 0.0 | Seconds before the cached number of characters across this world's scenes expires (0 disables caching) |
| `sceneServerCacheTtlSeconds` | `float` | `10.0` | ≥ 0.0 | Seconds before cached scene-server address results expire (0 disables caching) |
| `worldSceneDetailsCache` | `WorldSceneDetailsCache` | — | — | ScriptableObject with per-scene max client metadata |

### Constants

| Constant | Value | Description |
|---|---|---|
| `MaxClientsPerInstance` | `WorldSceneSettings.MaximumClientsPerScene` (`200`) | Hard cap on clients per scene instance; `GetMaxClients` clamps a scene's authored `MaxClients` to `[1, MaxClientsPerInstance]` and returns the cap when the scene is not in `worldSceneDetailsCache`. Deferred to the shared constant rather than declared here, because the scene server's own admission cap (`SceneChannelSystem.GetMaxClients`) reads the same value — a local number would let this server route players into a scene the scene server then refuses |
| `MAX_WAITING_QUEUE_SIZE` | `2500` | Per-queue-type cap preventing unbounded memory growth; effective global limit is 5000 (2 × 2500) |
| `CombatLogoutRoutingGraceSeconds` | `150.0` | Longest a combat-logged character is held while a scene server that cannot hand its body back still claims it. Exceeds the 2-minute database session lease so that giving up is safe |
| `RoutedSeatHoldSeconds` | `180.0` | How long a seat is held for a player sent to a scene server who has not signed in there. Downloading and loading the scene comes after that, under the scene server's own limits |
| `SceneLoadWaitMinimumSeconds` | `180.0` | The least a player waits for a scene instance still being created, when the queue timeout is set shorter |

### Runtime Data Defaults

| Property | Default | Description |
|---|---|---|
| `WaitQueueRateSeconds` | `2.0` (clamped ≥ 0.5) | Queue tick interval in seconds |
| `NextWaitingQueueSweep` | Set to `waitingQueueSweepIntervalSeconds` | Countdown until first stale-queue purge |
| `NextDebounceCleanup` | Set to `debounceCleanupIntervalSeconds` | Countdown until first debounce cleanup |
| `NextQueuePositionUpdate` | `0.0` | Countdown until the next queue position broadcast |

## Usage Examples

### Authentication Routing Entry Point

When a client authenticates, `Authenticator_OnClientAuthenticationResult` fires:

```csharp
// 1. Resolve account name from connection
Server.AccountManager.GetAccountNameByConnection(conn, out string accountName);

// 2. Debounce check — prevents DB flood from rapid reconnects
TryBeginInstanceLookup(accountName);

// 3. Enqueue async instance routing
TryEnqueueAsyncWork(() => ProcessInstanceBatchAsync(new List<NetworkConnection>(1) { conn }, skipDebounce: true));
```

### Open-World Queue Processing

Each tick, `OnUpdate` snapshots current open-world scene keys and enqueues `ProcessQueuesAsync`:

```csharp
// Snapshot waiting scene names before going async
List<string> openWorldSceneNames = new List<string>(mappingData.WaitingOpenWorldConnections.Count);
openWorldSceneNames.AddRange(mappingData.WaitingOpenWorldConnections.Keys);

// Acquire processing gate and enqueue
if (runtimeData.TryBeginProcessing())
{
    TryEnqueueAsyncWork(() => ProcessQueuesAsync(openWorldSceneNames, instanceConns));
}
```

### Preferred Handle Channel Switching

`SceneChannelSystem` sets the target `SceneHandle` before disconnect. During open-world routing, the system honours that preference:

```csharp
int preferredHandle = charData.SceneHandle;
if (preferredHandle > 0 &&
    capacityByHandle.TryGetValue(preferredHandle, out int prefRemaining) &&
    prefRemaining > 0)
{
    // Route to preferred channel. Binds are written for the whole pass in one
    // UpdateSceneBatchAsync before any connect is sent.
    capacityByHandle[preferredHandle] = prefRemaining - 1;
    assignments.Add((conn, charData, preferredHandle, prefServer));
}
```

### Fallback to World Scene

When instance routing fails (stale instance, invalid flag), the system falls back:

```csharp
// Clear instance flag and persist
await ReleaseFromInstanceAsync(charService, charData);

// Move to the open-world waiting maps for the scene on the row already read
outcome.MoveToOpenWorld(conn, charData);
```

## Operational Checks

| Check | Command / Metric | Expected |
|---|---|---|
| System initialized | Log output contains `"Initialized (WaitQueueRate=..."` | Appears once at startup |
| Connection count | `WorldSceneMappingData.ConnectionCount` | Sum of DB scene characters + open-world waiting + instance waiting |
| Queue processing active | `WorldSceneSystemRuntimeData.TryBeginProcessing()` returns `false` when busy | Gate prevents overlapping cycles |
| Debounce active | Rapid same-account reconnects within `instanceLookupDebounceSeconds` | Second attempt is silently dropped |
| TTL purge active | Connection in queue > its effective TTL | `WorldSceneQueuePositionBroadcast { QueuePosition = -1, Reason = <what it was waiting for> }` sent, then the connection is closed with `Disconnect(false)` and the log shows "waiting queue TTL exceeded"; the client's `UIWorldQueueDisplay` switches to its "wait ended" state with Try again / Return to login, and Try again inside `queuePlaceGraceSeconds` logs "resumed its account's place" |
| Queue feedback flowing | Client waiting on a full or loading scene | `WorldSceneQueuePositionBroadcast` every `queuePositionUpdateRateSeconds` with a 1-based position; the client shows `UIWorldQueueDisplay` (position, queue size, estimate, elapsed wait, Leave queue) above the loading overlay |
| Scene-load wait allowance | Client waiting while a scene instance loads | Not purged until the longer of the queue timeout and `SceneLoadWaitMinimumSeconds` |
| Combat-logout return | Character with `IsCombatLogged` whose scene is not on offer (`WorldSceneRoutingRules.DecideBodyRoute`) | Sent to its body when that scene is up, even when it is full; let in anywhere at once when no scene server holds a claim on it; otherwise held up to `CombatLogoutRoutingGraceSeconds`, reported to the client as `CombatLogoutBody`, then routed normally |
| Seat given back | Player sent to a scene server who never connects there | After `RoutedSeatHoldSeconds` the log shows "Freed the seats of N player(s)" |
| Queue cap enforced | Queue size reaches `MAX_WAITING_QUEUE_SIZE` | New connections kicked with "Waiting queue capacity exceeded" |
| Server cache invalidation | Scene server fetch fails | Cache entry invalidated, next call re-fetches |
| Shutdown cleanup | Server shuts down | Log shows `"Deinitializing: Deleting world scenes"`, DB rows removed |
| Race guard | Connection re-queued during async | Broadcast skipped, connection processes on next cycle |

## Flow Diagram

### High-Level Overview

```mermaid
flowchart LR
    Client[Unity Client] -->|enter zone| World[WorldServer]
    World --> WS[WorldSceneSystem]
    WS -->|find/spawn scene host| Reg[(SceneServer Registry)]
    Reg --> WS
    WS -->|hand-off ticket| Client
    Client -->|connect| Scene[SceneServer]
```

```
┌─────────────────────────────────────────────────────────────────────┐
│                        AUTHENTICATION                               │
│  Client authenticates → Authenticator_OnClientAuthenticationResult  │
│                              │                                      │
│              ┌───────────────┼───────────────┐                      │
│              │ Debounce      │               │                      │
│              │ Check         ▼               │                      │
│              │     TryBeginInstanceLookup     │                      │
│              │         │                     │                      │
│              │    Pass │    Fail → Kick       │                      │
│              │         ▼                     │                      │
│              │  ProcessInstanceBatchAsync     │                      │
│              └───────────────────────────────┘                      │
└─────────────────────────────────────────────────────────────────────┘
                              │
              ┌───────────────┴───────────────┐
              ▼                               ▼
   ┌──────────────────┐           ┌───────────────────────┐
   │ IsInInstance=true │           │ IsInInstance=false     │
   │                  │           │                       │
   │ Fetch instance   │           │ MoveToOpenWorld       │
   │ scenes (batched) │           │ (no re-read)          │
   │       │          │           │     │                 │
   │  ┌────┴─────┐    │           │     ▼                 │
   │  ▼          ▼    │           │ AddToQueue (open-     │
   │ Ready    Pending/│           │ world waiting maps)   │
   │  │      Loading  │           └───────────────────────┘
   │  │         │     │                       │
   │  ▼         ▼     │                       ▼
   │ Fetch   Re-add   │           ┌───────────────────────┐
   │ scene   to inst.  │           │  OnUpdate (per tick)  │
   │ server  queue    │           │                       │
   │  │               │           │ 1. Drain main-thread  │
   │  ▼               │           │    queue               │
   │ Broadcast        │           │ 2. TTL purge sweep    │
   │ WorldScene       │           │ 3. Debounce cleanup   │
   │ Connect          │           │ 4. Cache sweep        │
   │                  │           │ 5. Queue tick →       │
   │ (race guard)     │           │    ProcessQueuesAsync  │
   └──────────────────┘           └───────────┬───────────┘
                                              │
                                              ▼
                                  ┌───────────────────────┐
                                  │ ProcessOpenWorldQueue  │
                                  │ Async(sceneName)       │
                                  │                       │
                                  │ 1. FetchAvailable     │
                                  │    ScenesAsync         │
                                  │ 2. Resolve server     │
                                  │    addresses (batch)   │
                                  │ 3. Take oldest N      │
                                  │    (N = free slots)   │
                                  │ 4. Batch fetch char   │
                                  │    data               │
                                  │ 5. Pass 1: preferred  │
                                  │    handle (O(1))      │
                                  │ 6. Pass 2: fallback   │
                                  │    heap (O(log N))    │
                                  │ 7. One batch bind,    │
                                  │    then connects      │
                                  │ 8. Enqueue new scene  │
                                  │    if still waiting   │
                                  └───────────────────────┘
```

## Project Structure

### Directory Tree

```
WorldScene/
├── WorldSceneSystem.cs                    # Queue orchestration, scene routing, DB coordination
├── WorldSceneRoutingRules.cs              # Pure routing decisions: queue selection, bind need, instance route
├── WorldQueuePlaceMemory.cs               # Places held for accounts whose wait ended without their say
├── WorldSceneMappingData.cs               # Runtime queue/state maps for open-world and instance routing
├── RoutedSeatLedger.cs                    # Seats held for players sent on who have not arrived
├── WorldSceneSystemRuntimeData.cs         # Runtime state (authenticator, timers, processing gate, caches)
├── WorldSceneSystemMainThreadQueueData.cs # Per-system main-thread action queue container
└── README.md
```

### Related Core Contracts

- `Server/Core/World/WorldServer/WorldScene/IWorldSceneSystem.cs`
- `Server/Core/World/WorldServer/WorldScene/IWorldSceneMappingData.cs`
- `Server/Core/World/WorldServer/WorldScene/IWorldSceneSystemRuntimeData.cs`
- `Server/Core/World/WorldServer/WorldScene/IWorldSceneSystemMainThreadQueueData.cs`
- `Server/Core/RuntimeData/IAsyncWorkerData.cs`
- `Server/Core/RuntimeData/IMainThreadQueueData.cs`
- `Server/Core/Collections/ExpiringKeyTracker.cs`
- `Server/Core/Collections/TimedCache.cs`

### Inheritance Hierarchies

#### Behaviour

```
ServerBehaviour
└── WorldSceneSystem : IWorldSceneSystem
```

#### Runtime Data Containers

```
RuntimeDataContainer
├── WorldSceneMappingData          : IWorldSceneMappingData<NetworkConnection>
├── WorldSceneSystemRuntimeData    : IWorldSceneSystemRuntimeData
└── MainThreadQueueData (abstract)
    └── SystemMainThreadQueueData (abstract)
        └── WorldSceneSystemMainThreadQueueData : IWorldSceneSystemMainThreadQueueData
```

### Required Data Container Attributes

`WorldSceneSystem` declares four required containers:

- `[RequiresDataContainer(typeof(WorldSceneSystemRuntimeData))]`
- `[RequiresDataContainer(typeof(WorldSceneMappingData))]`
- `[RequiresDataContainer(typeof(WorldSceneSystemMainThreadQueueData))]`
- `[RequiresDataContainer(typeof(AsyncWorkerData))]`

### Runtime Data Container Details

#### WorldSceneMappingData

Bidirectional queue maps for open-world and instance connection routing. Implements `IWorldSceneMappingData<NetworkConnection>`.

| Property | Type | Purpose |
|---|---|---|
| `WaitingOpenWorldConnections` | `Dictionary<string, HashSet<NetworkConnection>>` | Connections waiting for an open-world scene, keyed by scene name |
| `OpenWorldConnectionScenes` | `Dictionary<NetworkConnection, string>` | Reverse index: connection → open-world scene name |
| `WaitingInstanceConnections` | `Dictionary<long, HashSet<NetworkConnection>>` | Connections waiting for an instance scene, keyed by instance ID |
| `InstanceConnectionScenes` | `Dictionary<NetworkConnection, long>` | Reverse index: connection → instance ID |
| `ConnectionCount` | `int` | Total managed connections (DB scene population + waiting queues) |

**Lifecycle:** `InitializeOnce()` creates empty dictionaries and zeros connection count. `Clear()` clears all dictionaries and resets count. `OnDeinitialize()` delegates to `Clear()`.

#### WorldSceneSystemRuntimeData

Mutable runtime state for queue processing, debounce, caching, and authenticator references. Implements `IWorldSceneSystemRuntimeData`.

| Property | Type | Purpose |
|---|---|---|
| `isProcessingQueue` | `int` (via `Interlocked`) | Processing gate preventing overlapping queue-processing cycles |
| `WaitQueueRateSeconds` | `float` | Queue tick interval in seconds (default 2.0, clamped ≥ 0.5) |
| `NextWaitingQueueSweep` | `float` | Countdown until stale waiting-queue purge sweep |
| `NextDebounceCleanup` | `float` | Countdown until debounce cleanup sweep |
| `InstanceLookupDebounce` | `ExpiringKeyTracker<string>` | Per-account debounce tracker preventing DB flood from rapid instance lookups |
| `WaitingQueueEnteredAtByClientId` | `Dictionary<int, double>` | When each client entered a waiting queue, on `MonotonicClock` (for TTL purge) |
| `SceneServerAddressCache` | `TimedCache<long, ushort>` | Write-through TTL cache of scene server ports keyed by scene server ID (the address is always the game host) |
| `CachedSceneCharacterCount` | `int` | Cached total character count across all scenes for connection count aggregation |
| `CachedSceneCharacterCountAt` | `double` | `MonotonicClock` reading of the last `CachedSceneCharacterCount` update (negative infinity until the first) |
| `LoginAuthenticator` | `WorldServerAuthenticator` | Reference to the world server authenticator for auth event subscription |
| `NextWaitQueueUpdate` | `float` | Timer countdown until next wait-queue processing tick |

**Lifecycle:** `InitializeOnce()` creates `ExpiringKeyTracker` with `OrdinalIgnoreCase` comparer, empty timestamp dictionary, and the address `TimedCache`. `Clear()` nulls authenticator, resets all timers, clears tracker, timestamps, and the cache. `OnDeinitialize()` clears and nulls tracker, timestamp dictionary, and the cache.

#### WorldSceneSystemMainThreadQueueData

Per-system main-thread action queue. Inherits from `SystemMainThreadQueueData` (which inherits from `MainThreadQueueData`). Implements `IWorldSceneSystemMainThreadQueueData`.

Provides `Enqueue(Action)` and `Drain(int)` methods for marshalling async worker responses back to the Unity main thread.

**Why a separate concrete type?** The `DataContainerRegistry` creates independent instances per concrete type, ensuring each system gets its own isolated main-thread queue.

### External Integration Points

| Integration | Purpose |
|---|---|
| `WorldServerAuthenticator` | Auth success trigger for scene routing |
| `ISceneService` | Available instance fetch, instance rows with database-measured ages (`FetchWithAgesAsync`), de-duplicated scene requests, one-statement deletes of dead instance rows (`DeleteManyAsync`) and of stale rows (`DeleteStaleUnreadyAsync`, `DeleteByStaleSceneServersAsync`), the scene population sum (`SumCharacterCountAsync`) |
| `ISceneServerService` | Single and batch scene server address resolution |
| `ICharacterService` | Batch selected-character fetch, one batch scene bind per pass (`UpdateSceneBatchAsync`), instance-flag release, combat-logout clear |
| `WorldServerSystemRuntimeData` | World server ID context for DB scene queries |
| `WorldSceneDetailsCache` | Per-scene max client metadata |
| `AsyncWorkerData` | Bounded background execution with enqueue backpressure |
| `ExpiringKeyTracker` | Per-account debounce with bounded head-first expiry sweeps |
| `TimedCache` | Write-through TTL cache reducing scene-instance and scene-server-address DB polling |

## License

This module is part of the FishMMO project and is subject to the FishMMO project license.

## Scene-routing queue feedback

The World → Scene hop is the only leg of the connection pipeline that can legitimately wait a
long time, and it used to do so in complete silence: the client sits behind a loading overlay
with no panel, no position and no way to give up. That is indistinguishable from a hang, and it
is exactly the problem the LoginServer's admission queue already solved one hop earlier.

`WorldSceneQueuePositionBroadcast` is that same channel applied here. `BroadcastQueuePositions`
runs on the main thread every `queuePositionUpdateRateSeconds`, ranks each waiting connection
within its own group — by scene name for the open-world queue, by instance id for the instance
queue — and sends each one its position.

| Field | Meaning |
|---|---|
| `QueuePosition` | 1-based position while waiting; `0` = routed (a `WorldSceneConnectBroadcast` follows); `-1` = the wait was abandoned and the connection is closing |
| `TotalQueued` | Size of the group this client is waiting in |
| `EstimatedWaitSeconds` | Derived from `routedLastCycleByScene`; `0` means unknown, which the client renders as "Please wait…" rather than as no wait |
| `Reason` | `Capacity`, `SceneLoading`, or `CombatLogoutBody`. On `-1`, what the connection was waiting for when its time ran out |

**A healthy login never sees this panel.** Every routed client passes through the queue — it
is enqueued on authentication and emptied by the next routing cycle — so a sweep landing in
that gap would flash "Queue position: 1 of 1" over a login that was never really queued.
Connections are ranked across the whole group but only *notified* once they have waited longer
than one full routing cycle (`QueueFeedbackDelayCycles`, floored at
`QueueFeedbackDelayMinSeconds`), so a client that crosses the threshold still sees its true
position.

Both routing paths go through `BroadcastSceneConnect`. The instance path used to hand-roll its
own copy, which checked only the instance queue for the re-queue race, never sent the
position-0 that dismisses the wait panel, and never cleared the wait tracking. The shared
helper checks both queues, because a connection can be put back on either and routing one that
is waiting on the other sends it somewhere the later decision did not choose.

Positions go out on the unreliable channel — they are re-sent every sweep, so a lost one is
corrected by the next. `0` and `-1` are one-shot transitions with nothing behind them and go
reliably; losing one strands the wait panel on screen. For the same reason the TTL purge sends
`-1` and then calls `Disconnect(false)` rather than `Kick`, because `Kick` calls
`Disconnect(true)`, which drops the transport immediately and discards the notice with it.

### Why the reason matters

The three waits look identical to a player and mean very different things:

- **`Capacity`** — every running instance of the target scene is full. Bounded by
  `waitingQueueTtlSeconds` without a placement in that scene: the line takes only as many as
  there are free slots, oldest first, so while it moves the players behind are waiting their
  turn, not stuck.
- **`SceneLoading`** — a scene instance has been requested and is still loading on a scene
  server. Bounded by the longer of the queue timeout and `SceneLoadWaitMinimumSeconds`, because a large
  world scene can take longer to load than the capacity TTL allows, and purging then bounces a
  player whose zone was seconds from ready straight into a reconnect that re-enters the same
  queue.
- **`CombatLogoutBody`** — the character's body was left in combat, and a scene server that cannot
  hand it back still holds its claim. (When the body's scene is up the player is sent straight to it,
  full or not, and when nobody holds a claim there is no body left to wait for.) Bounded by
  `CombatLogoutRoutingGraceSeconds` instead of by the TTL, which it keeps at bay by restarting
  the wait clock on every cycle it holds.

### The TTL had to be made real first

None of this helps if the wait is unbounded, and it was. `AddToQueue` re-stamped the arrival
time on every add, and the routing snapshot cleared it outright — so `waitingQueueTtlSeconds`
measured "time since the last routing cycle touched this connection" (≈ 2 s) and the purge could
never fire. Meanwhile `SweepStrandedResidents` pushes its own deadline forward for any
connection that *is* queued, so nothing else bounded it either: a client waiting on capacity
that never arrived waited forever.

The arrival stamp now survives re-queue cycles. `RecordQueueEntryTime` only stamps a connection
that does not already have one, `RemoveFromQueue` deliberately leaves it alone, and
`ClearQueueTracking` is called from the three terminal outcomes — routed
(`BroadcastSceneConnect`), purged (`PurgeExpiredWaitingConnections`), and disconnected
(`OnRemoteConnectionStopped`). `ResetQueueEntryTime` is the single documented exception, used
only by the combat-logout hold.

### Two clocks, because they answer different questions

`WaitingQueueEnteredAtByClientId` answers *should this wait be cut short*, and the
combat-logout hold restarts it every cycle precisely so that it is not.
`waitingSinceByClientId` answers *how long has this player been waiting*, and nothing resets
it. Reporting and ranking both read the second. Both are `MonotonicClock` readings: a stepped
host clock would otherwise age every waiting connection at once.

Using one clock for both is a trap worth naming, because it silently disables the feature for
the case that needs it most: a combat-logout hold resets the clock on every routing cycle, so
the reporting delay is never satisfied and a player waiting up to
`CombatLogoutRoutingGraceSeconds` for their own body is told nothing at all. Ranking is wrong
for the same reason — a held connection keeps sorting to the back of its own queue while
clients that arrived after it move ahead.

## Keeping a place in line

The open-world queue is first in, first out by when each connection began waiting, and that
order used to belong to the connection. Anything that ended the connection ended the place: a
link that dropped and reconnected four seconds later, or a player the stalled-line purge sent
back, rejoined behind everyone who had arrived after them. On a full world, a flaky link meant
never reaching the front.

`WorldQueuePlaceMemory` holds the place for the **account** instead, for one scene, for
`queuePlaceGraceSeconds` after the wait ended:

| How the wait ended | Place |
|---|---|
| Connection dropped (`OnRemoteConnectionStopped`, or found inactive by a pass) | Held |
| Purged by the stalled-line TTL (`-1` sent) | Held — "Try again" resumes it |
| Player chose **Leave queue** (`WorldSceneQueueLeaveBroadcast`) | Given up |
| Routed to a scene server | Nothing to hold; any held place is dropped |
| Kicked for a routing failure (no selected character, no scene) | Not held |

A rejoin is resumed in `MoveToOpenWorldQueueNow`, the one place a connection joins an
open-world line, and only there. Only the **ordering** clock (`waitingSinceByClientId`) takes the
held start. The **expiry** clock is reset as for any join, because the returning player is on a
new visit to a line that may still be stalled, and timing it from the old start would purge them
on the next sweep. A resumed place is spent; the same wait can be remembered again if it ends
again, so a player can retry through several stalls without losing the place.

**Why the leave has to be said.** From here a player closing the connection on purpose looks
exactly like a drop. The client's Leave queue sends `WorldSceneQueueLeaveBroadcast` before
`QuitToLogin`, whose disconnect waits for the outgoing bundle to flush. The handler takes the
connection off both queues, forgets the account's place, and marks the connection as leaving
until it is gone: a routing pass may be holding it off the queue maps at that moment, and
without the mark it would be put back on a queue, or sent a scene server, in the half second
the client spends closing. If the message is lost, the place is held for the window and then
forgotten, which is the worst case.

The account and scene of each open-world wait are recorded when it joins
(`openWorldPlaceByClientId`) because they have to outlive the queue maps: a routing pass takes a
connection off them while it works, and the account manager may have dropped a closed
connection before this system hears of it. Every time involved is a `MonotonicClock` reading.

## Routing safety nets

**Residency watchdog.** The world server is a router: a client authenticates, receives a
`WorldSceneConnectBroadcast`, and disconnects on its own to dial the scene server. Every step in
between can drop the client somewhere no sweep would find it — the routing snapshot empties the
waiting queues before going async, and both delivery paths go through `TryEnqueueMainThread`,
which returns false and discards the action when the main-thread queue is saturated. A
connection lost that way sits authenticated on the world server forever with no scene and no
error.

`worldResidencyDeadlineByClientId` bounds every such path at once: a connection still here
`WorldResidencyGraceSeconds` (90 s) after authenticating, and **not in any waiting queue**, is
disconnected so its own reconnect loop brings it back to be routed again. Queued connections
have their deadline pushed forward rather than being kicked — `PurgeExpiredWaitingConnections`
owns that case with its own shorter TTL, and kicking here would interrupt the combat-logout
routing deferral, which deliberately holds a connection for up to 150 s.

**Bounded main-thread dispatch.** `RunOnMainThreadAsync` times out after 30 s. A successful
enqueue only promises the action is *queued*; it is run by `OnUpdate`, which stops being called
the moment this behaviour is deinitialized or the server stops. Anything queued after the single
drain in `OnDeinitialize` never ran, and the awaiting worker waited forever — holding an
async-worker slot for the life of the process. Enough of those starve the shared pool, at which
point every system's database work is silently rejected.
