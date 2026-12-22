# Porting FishMMO to Nucleus

FishMMO's networking has moved from FishNet to the Nucleus networking engine. The port was done on `dev`, one layer at
a time, and FishNet is no longer in the project. This page holds the mapping, the decisions and what is still open.

## Set up Nucleus locally

Nucleus is not in this repository. Each developer installs their own copy:

1. Copy the `Assets/Nucleus` folder of a Nucleus Unity release into `FishMMO-Unity/Assets/Nucleus`. The folder and its
   `.meta` are gitignored.
2. Copy Nucleus's QUIC add-on (`Nucleus-Quic`, the WebTransport transport) into
   `FishMMO-Unity/Assets/Nucleus/Integrations/Nucleus-Quic`, so it is gitignored with the rest.
3. The rest of the setup is unchanged (README: build the C# projects, set up the Kinematic Character Controller).

Without Nucleus, any file that has been ported does not compile. The project is on Unity 6000.7.1f1 (6.7).

## How the port is done

- **Replicated state first.** Anything the client keeps showing (friend list, party roster, inventory, quest log,
  attributes, cooldowns) becomes a `NetworkMember<T>` or a replicated collection on a `NetworkComponent`. The server
  writes it, and the client reacts in `OnMembersChanged`. Data only the owning player may see sits on a component
  whose layer is `[Audience(ComponentAudience.ControllerOnly)]`.
- **The add / add-multiple / remove broadcast families go away.** A replicated collection already sends a full
  snapshot on spawn and late join, and per-operation changes after that.
- **Requests, replies and events stay messages**, as FishMMO's broadcasts are today, so the design is not split
  between messages, RPCs and client-written values. Each `IBroadcast` that is not state becomes an `IMessage` with
  the same name and fields. See [Client requests](#client-requests).
- **Chat** is a message too, for the same reason.
- **Use what Nucleus already has** before adding anything: member and collection change callbacks, controller and
  role hooks (`OnControllerChanged`, `OnServerStarted`, `OnClientStarted`), network loop step overrides instead of
  `TimeManager.OnTick`, interest conditions instead of observer conditions.

## FishNet to Nucleus

| FishMMO on FishNet | On Nucleus |
|---|---|
| FishNet `NetworkManager` object in the Login, World, Scene and ClientPostboot scenes | a `NucleusManager` object beside it: `UnityCoreManager`, `UnityNetworkLoopManager` at FishMMO's 20 Hz, `UnityTransportManager`, `QuicTransport` (the FishNet object goes in phase 7) |
| `NetworkObject` on a prefab | `NetworkSystemObject` |
| `BaseCharacter : NetworkBehaviour` | a `NucleusBehaviour` on the character's system |
| `CharacterPart` (runtime-added, talks over broadcasts) | a `NucleusBehaviour` that adds its own component to the character's system (System link: First) |
| `IBroadcast` carrying state | members and collections on a `NetworkComponent` |
| `IsOwner` | `IsController(ControllerType.Client)` |
| `IsServerStarted` / `IsServerInitialized` | `IsStarted(NetworkRole.Server)` |
| `NetworkConnection` | `Connection` (compare by `Connection.Id`; connections are pooled) |
| `conn.ClientId` (int, -1 unset) | `conn.Id` (uint, `Connection.UnsetId` = 0); FishMMO's id fields and keys become `uint` |
| `conn.IsActive` / `conn.IsValid` | `conn.IsUsable` / `!conn.IsIdUnset` |
| `conn.Disconnect(false)` / `Disconnect(true)` / `Kick(reason)` | `conn.Kick()` / `conn.Kick(0)` / `conn.Kick()`; a notice then a disconnect is `conn.Kick(notice)` |
| `FishNetNetworkWrapper` (server) | `NucleusNetworkWrapper`, same `INetworkManagerWrapper` shape: `NetworkManager` is now the `CoreManager`, server handlers stay `(Connection conn, T msg, Channel channel)`, and the `requireAuthentication` arguments are gone because each message type decides (`IMessage.IsAuthenticationRequired`) |
| `ClientManager.RegisterBroadcast<T>(OnT)` with `OnT(T msg, Channel channel)` | `MessageManager.RegisterMessageHandler<T>(OnT)` with `OnT(in MessageContext context, T msg)` |
| `ServerManager.OnRemoteConnectionState` (stopped) | `ServerManager.ClientDisconnecting` |
| `ServerManager.OnServerConnectionState` / `ClientManager.OnClientConnectionState` | `TransportManager.ConnectionLocalStateChanged`, filtered by `NetworkRole`; FishNet's Stopped/Starting/Started/Stopping are Nucleus's Disconnected/Connecting/Connected/Disconnecting |
| `ClientManager.OnAuthenticated` | `ClientManager.LocalClientAuthenticated` |
| `TimeManager.OnTick` / `OnPostTick` | network loop step overrides (`OnEarlyFixedUpdate` and the others) |
| `ObserverCondition` (observer streaming) | `IInterestCondition` and the interest manager |
| `[Replicate]` / `[Reconcile]` | members built with `PredictionRole.Predict` and `PredictionRole.Validate` |
| FishNet `Authenticator` subclasses | `IClientAuthenticator`, with the SRP handshake as messages |
| FishNet WebTransport transport | Nucleus QUIC transport (WebTransport, with a WebGL client) |
| FishNet `SceneManager` loads and unloads | Nucleus `SceneManager`: the server opens scenes and asks clients to load (`TryRequestSceneLoad`) and release (`RequestSceneUnload`) them |
| `ClientScenesUnloadedBroadcast` (the client reports scenes it unloaded) | removed: the server hears it from `SceneManager.ConnectionSceneLoadStateChanged` with `isLoaded` false |
| Hand-written FishNet serializers (`Write…`/`Read…`, `[UseGlobalCustomSerializer]`) | write rules on the fields: `[WriteIf]`, `[SkipIfDefault]`, `[SkipGroupIfDefault]`, `[RelativeTo]`, `[Accuracy]`, `[Compression]`, `[NetworkIgnore]` |
| Arrays in broadcasts | arrays of primitives stay arrays; arrays of strings, structs or classes become `List<T>`, with `[NetworkType]` on FishMMO's own element types |

## Server certificates

Nucleus's QUIC transport reads one PKCS #12 file holding the certificate and its private key, where FishNet's
WebTransport read a PEM pair. Convert a Let's Encrypt or other PEM pair once:

```
openssl pkcs12 -export -in fullchain.pem -inkey privkey.pem -out fishmmo.pfx
```

- Config keys: `CertificatePath` (the `.pfx`) and `CertificatePassword`. `PrivateKeyPath` is no longer read.
- Environment: `FISHMMO_CERT_PATH` and `FISHMMO_CERT_PASSWORD`. `FISHMMO_KEY_PATH` is no longer read.
- Default path: `fishmmo.pfx` in the same folder as before (`/etc/fishmmo/certs/`, `C:\ProgramData\FishMMO\certs\`,
  `/usr/local/share/fishmmo/certs/`, `certs/`).
- Without a certificate file the server makes its own, valid for 13 days, and logs its hash. Only a client that
  pins that hash (`QuicTransport.PinnedCertificateHash`) accepts it.

## Decisions

- **Kinematic Character Controller.** FishMMO keeps its patched KCC 3.4.4 and its own `CharacterPredictionController`,
  moved onto Nucleus prediction: input as `PredictionRole.Predict` members, results as `PredictionRole.Validate`
  members, simulation on the tick's fixed update, restore on replay. Stock KCC does not build FishMMO's motor kernel,
  platform carry or flying.
- **Character parts.** A part with no replicated state stays a `MonoBehaviour`. A part with replicated state declares
  its own system in the character's group, so modules can still be removed without touching prefabs and a character
  is not held to 31 components. Parts are added in the same order on every peer.
- **Observers.** `ICharacter.Observers` stays, rebuilt from each character's
  `InterestChanged` events, so sends to observers stay messages as on FishNet.
- **State as members.** What a client keeps showing (rosters, inventories, quest logs, buffs, vitals, standings, the
  world clock, weather) is replicated members; requests, replies, one-shot events and chat stay messages. Owner-only
  state sits in a `ControllerOnly` layer of the module's component, observer state in a base layer. A pet's or
  mercenary's owner state lives on the owner's character, since the server controls the pet.
- **Spawning.** `PersistentPool` is FishMMO's prefab pool. It holds a server instance's start, so the spawner writes
  opening values before `PersistentPool.Spawn` and they ride the spawn.
- **Scene state.** Each module with scene-wide state (clock, weather, settlements, portals) has its own scene state
  object, spawned into every scene instance the server opens and seen by every connection in that scene.
- **Predicted arrays.** Cooldowns, buffs, equipment, attributes and weather exposure keep their arrays in a
  server-written owner collection with a Validate checksum beside it, so a wrong prediction still opens a replay.

## Phase 2 notes

Phase 2 was checked by compiling every production assembly with each place where converted code meets unconverted
FishNet code stubbed out temporarily. There are 882 such places, and the later phases remove them:

| Where converted code meets FishNet | Places | Phase |
|---|---|---|
| Handlers and sends of broadcasts that are not messages (state, and refresh requests) | 347 | 4 |
| `Owner` / `NetworkObject.Owner` (FishNet connection) against a `Connection` | 153 | 3, 4 |
| `conn.FirstObject`, `conn.Objects`, `conn.Scenes` | 137 | 3, 4 |
| Spawning and despawning | 72 | 4 |
| `TimeManager` and ticks | 68 | 3, 4, 5 |
| FishNet `SceneManager` | 46 | 4 |
| A `CoreManager` passed where FishNet's `NetworkManager` is still taken (pools, hosts, send schedule) | 39 | 3 |
| Observers, send schedule, prediction, spawn payloads | 15 | 3, 4, 5 |
| FishNet transport tooling with no Nucleus counterpart yet | 5 | below |

Left for later at the end of phase 2 (each has since been done; kept as a record of the gaps):

- **Transport tooling.** Connect-failure diagnosis (`ConnectionTrouble`), the bandwidth and traffic tools
  (`ServerBandwidthLedger`, `ServerBandwidthRecorder`, `ServerTrafficBreakdown`, `PacketCompressionSampler`, the
  client's network stats) and the Staff load harness (`LoadHarnessTransport`, a FishNet transport) read FishNet's
  WebTransport. They move to Nucleus's `TransportManager.TrafficStatistics` and a Nucleus transport.
- **Requests the server registers that are not messages yet** (phase 4 decides each: a request that stays gets
  `IMessage`, a refresh request goes): `AuctionMyListingsRequest`, `BankRemoveItem`, `InventoryRemoveItem`,
  `CorpseLootClose`, `GuildApplicationListRequest`, `GuildRankListRequest`, `HotkeySetMultiple`, the four Housing
  requests, `MailFetch`, `Naming`, `RequestInstanceDetails`, `RequestSceneChannelList`, and
  `ClientScenesUnloaded` (removed in phase 5).
- **Replies after asynchronous work, before the cutover.** Connections are pooled, so a handler
  that replies after a database call reads `conn.Id` before the call and drops the reply when the id has changed. Every such handler does this, and so does the token check in the
  auth core (`FishMMO-Auth`).
- **Authentication timeout.** Nucleus drops a client it has not approved within
  `ServerManager.AuthenticationTimeoutSeconds`. FishMMO sets 7200: its own steps (handshake, login queue of up to an
  hour, up to five two-factor prompts) already time out, so this is only a backstop.

## Client requests

Every client-to-server broadcast becomes a message to the server, and every reply or one-shot event becomes a
message to the client, as on FishNet. Only data the client keeps showing moves to replicated state, and the
broadcasts that existed only to deliver it (add, add-multiple, remove, refresh requests) go away.

Ordering differs from FishNet: a reply message can arrive before the state change it reports (a purchase result
before the inventory slot changes). A client handler that reads state when a reply arrives reads the old value; it reacts
to the state's own change callback instead.

## Status

| Phase | State |
|---|---|
| 0. Local Nucleus install, gitignore | Done |
| 1. Message types: every broadcast that stays a message is also a Nucleus `IMessage` (`[NetworkType]`) | Done |
| 2. Connection layer: transport, authenticators, server and client bootstrap, `NetworkConnection` to `Connection`, the network wrapper's broadcast calls to messages | Done |
| 3. Object foundation: `ICharacter`, `BaseCharacter`, `CharacterPart`, `Interactable`, ids, ticks, observers, pools on Nucleus | Done |
| 4. Every module's object-layer code, and its server-to-client state as replicated components | Done |
| 5. Prediction, KCC, lag compensation, interest and the movement LOD | Done |
| 6. Full compile, prefabs and scenes converted, FishNet removed, tests, first live run | Done, see below |

### Done in phase 6

- FishNet removed; every game and test assembly compiles on Nucleus.
- Prefabs and scenes converted: `NetworkSystemObject` in place of `NetworkObject`, `NetworkInterestObject` with
  FishMMO's interest conditions, `GraphicalSmoother` and `PredictedContactSensor` on characters, the Nucleus manager
  object in each bootstrap scene, the four scene state prefabs (world clock, weather timeline, settlement, portal).
- The network prefab collection and the network scene manifest are Addressables assets, not `Resources`. Nothing moves
  the manifest while editing; `NetworkContentSetup.PrepareForContentBuild` and the build check move it into place
  before a build.
- Each FishMMO assembly that declares networked types has its own `[assembly: NetworkBundle(n)]`.
- The world generator gives switches and housing plots their own system; the world scenes were regenerated.
- Features removed with FishNet are back on Nucleus:
  - Packet compression, as a Nucleus packet transform (`GamePacketTransform`). Its tables were trained on FishNet
    traffic and should be retrained on Nucleus traffic.
  - The client's network stats panel and the connection trouble panel, on `TransportManager` statistics.
  - The per-connection rows of the traffic breakdown.
  - Staff's simulation harness, now connection-free: simulated players are driven through the prediction
    controller's server input, so harness runs measure simulation and not sends.
  - The bots' empty world mode.
  - The packed hit normal of ability hits.
- Checked before the first live run: transport timeouts, character smoothing after a teleport (the graphic snaps on a
  jump over 8 m), region contact layers, scene manager settings, the tick phase clock's phases, observed playback delay
  for lag compensation, NPC pose replication.
- EditMode tests ported. The shared PlayMode test harness was removed with FishNet and is to be rebuilt.

### Still open

- **PlayMode test harness.** Rebuild it on Nucleus (the removed one hosted FishNet in-process).
- **Bandwidth database columns.** `Udp*`, `Refused` and `Handshake` stay 0; Nucleus does not report them.
- **Compression tables.** Retrain on Nucleus traffic.
- **Per-observer send intervals.** Worked out per observer but not yet applied to what is sent.
- **Interest after a teleport.** A teleport does not refresh interest, so nearby objects can appear up to one interest
  pass late.
- **Teleport snap on a host.** The host's own character is not covered by the teleport snap.
- **Message rate limit.** A client over the inbound message limit is kicked rather than having messages dropped.
- **Scene load timeout.** The scene server's load request timeout is set in the scene, not read from its config.
- **Gathering nodes** keep a copied prefab id until the prefab collection is rebuilt.
- **Scene ids.** Regenerated scenes have new hashed scene ids; nothing persists them today, but anything that starts
  to must expect them to change on a re-cut.
