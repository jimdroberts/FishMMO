# AI System (NPC & Pet)

**Short description:** Server-authoritative NPC brain — a tick-driven state machine over data-defined archetypes, with a shared combat decision core, threat tracking, tick-stepped NavMesh movement with stuck and off-mesh recovery, multi-attacker spacing and separation, and distance-based level of detail.

## Table of Contents

- [Overview](#overview)
- [Supported Platforms](#supported-platforms)
- [Features](#features)
- [Prerequisites](#prerequisites)
- [Installation / Build](#installation--build)
- [Quick Start Guide](#quick-start-guide)
- [Configuration](#configuration)
- [Usage Examples](#usage-examples)
- [Operational Checks](#operational-checks)
- [States as data](#states-as-data)
- [Flow Diagram](#flow-diagram)
- [Project Structure](#project-structure)
- [License](#license)

## Overview

Every NPC and pet is driven by one `AIController`, which runs a `BaseAIState` machine on the FishNet `TimeManager` tick.

**The whole system is server-only and lives in the `FishMMO.Server` assembly**, which no client build compiles. An NPC prefab carries no AI component and no AI data: the scene server's `AISystem` runs an `AIBrainHost` that adds an `AIController` (and its `NavMeshAgent`) the first time an NPC is spawned, gives it the archetype the `AIBrainCatalogue` names for that prefab — or a spawner's override — on every spawn, and drives every brain from one network-tick subscription. Shared code reaches a brain only through `INPCBrain` (aim, the leash evade, corpse hand-off, facing an interactor, taunt and area threat), resolved with `character.TryGet(out INPCBrain)`, which is false on every client.

| Server piece | Responsibility |
|---|---|
| `AISystem` | The scene server behaviour; owns the host and names the catalogue. |
| `AIBrainHost` | Attaches, ticks and resets brains for one `NetworkManager`. `Prepare(npc, home, archetypeOverride)` before `ServerManager.Spawn`; `NPC.OnServerSpawned` catches anything spawned another way. Also ticks every `NPCGroup` (pack) after the brains. |
| `AIBrainCatalogue` | NPC prefab → archetype and boss script, keyed by FishNet's `AssetPathHash`. Addressable in `Server_Static_Permanent`: registered when created, and re-checked by every build. |

The system is layered so that **archetypes are data, not code**:

| Layer | Responsibility |
|---|---|
| `AIArchetypeTemplate` | One asset that is a whole brain: which states, which personality, which threat tuning, which LOD profile. The only AI wiring an NPC has, through its catalogue entry. |
| `BaseAIState` machine | Execution. What the NPC is doing right now. |
| `AICombatDecision` | A pure function over plain floats that every attacking state shares. |
| `AICombatPersonality` | Ability preferences, flee threshold, targeting mode. |
| `AIAbilityRotation` | Optional condition-driven ability selection, evaluated before the default scorer. |
| `AIBehaviorTree` | Optional decision layer above the state machine, for scripted and boss encounters. |
| `AggressionController` | Threat table, vulnerability scoring and target selection. |
| `AIStateClock` | Schedules each state's updates and reports the real interval one covers. |
| `AIAbilityReach` / `AIKiteBudget` / `AISeparation` | Pure helpers the combat and movement paths lean on — how far an ability really hits, how long an NPC may kite, and how bodies push apart. |

Melee, archer, caster, healer, defender and rogue behaviour all fall out of four serialized numbers fed into the shared decision — `PreferredDistance`, `MinComfortDistance`, `EmergencyRetreatThreshold`, and the controller's personality. A designer builds a new archetype by creating an asset, not by writing a class. Only three archetypes carry code, because they need something the numbers cannot express: healers scan for injured allies, defenders body-block for one, and rogues open from a target's rear arc.

Because the decision is a pure function over plain floats, an archetype's behaviour is directly assertable in an EditMode test — a "pathetic" critter can be proven to flee where a "raging" one does not, without a scene.

## Supported Platforms

| Platform | Supported | Notes |
|---|---|---|
| Windows | Yes | Dedicated server only; not compiled into clients |
| Linux | Yes | Dedicated server only; not compiled into clients |
| WebGL | N/A | Server-only system |

- **Unity Version:** Unity 6.6 (6000.6.8f1)
- **Scripting Backend:** IL2CPP

## Features

### Timing

- **Tick-driven, not frame-driven.** The brain runs on `TimeManager.OnTick`, the same fixed 30 Hz clock as prediction, cooldowns and ability activation. `AiTickRate` (default 8 Hz) is rounded to a whole divisor of the network tick so the brain is phase-locked and never drifts. `EffectiveAiTickRate` reports what a requested rate resolved to.
- **Exact deltas.** Elapsed time per AI tick is computed from the fixed tick rate, not measured from a variable frame. There is no drift to correct and no spike to clamp.
- **Facing runs on the network tick**, matching the `NetworkTransform` send rate — faster is work nobody sees, slower makes an NPC's head snap between orientations while its position interpolates smoothly. Smoothing is `1 - e^(-rate * dt)`, which is identical at any step size. Once the NPC is within `FACING_TOLERANCE_DEGREES` (0.1°) of its look target the rotation is left alone rather than rewritten every tick.
- **Deterministic stagger.** Every per-NPC phase is drawn from `AIController.IdentityKey`, a bijective hash of the pooled instance's ID; raw instance IDs from one spawn wave sit a constant stride apart, and used raw they bunched a camp onto a fraction of the ticks. The brain tick takes `staggerID % ticksPerAiUpdate` and the LOD gate the quotient (`ResolveLodPhase`), so the two phases are independent and a population spreads over every network-tick slot. The two gates are one: a brain runs its pipeline on network tick `t` exactly when `(t + staggerID) % (ticksPerAiUpdate × interval) == 0` (`BrainSchedule.IsDue`), which is how the host schedules brains without any counter of their own.
- **Periodic checks start at their own phase.** The enemy sweep, LOD re-evaluation, leash check, shelter check and threat decay each start at a fraction of their period drawn from the identity key (`SeedTimerPhases`, called by `AIBrainHost.Prepare`). Started at zero, a camp spawned together ran every sweep on one brain tick in each period.
- **A brain that keeps throwing is quarantined.** `AIBrainHost` runs each brain in its own try/catch and logs through a per-brain `RepeatingFaultLog` — the first trace in full, identical repeats as periodic counts. After `MaxConsecutiveTickFaults` (30) failures with no completed pipeline run between them, the brain is taken off the tick, its body halted where it stands, and one error names the NPC, its archetype and its scene. It stays off until the NPC is next prepared (its respawn). A quarantined brain is not `IsRunning`, so it neither enters combat nor evades. A pack that throws is logged the same way but not quarantined.
- **A state is handed the interval it actually covers.** A state asks to be updated every `updateRate` seconds while the brain ticks far more often; `AIStateClock` accumulates the ticks in between and reports the real elapsed time as `AIController.StateDeltaTime`. Every timer a state advances — attack pacing, unreachable-target patience, retreat — reads `StateDeltaTime`, not `LastAiDeltaTime`. Fed the brain's tick delta instead, a 1.2 s attack cooldown took ten seconds of wall clock.

### Level of detail

- **Brains are rows in tier × state tables.** Once the server's Core world exists, every brain `AIBrainHost` drives is a Core entity in one table per tier and state kind (`BrainTables`: Active, Nearby, Far, Dormant times the state kinds; the tier and the state are the table, see [States as data](#states-as-data)), holding the brain's index, position, last measurement, bands, cadence and agent parking. `AiLodSystem` decides every brain's tier in one pass every 0.5 s from the shared `ViewerFeed` (the players the lag-compensation recording holds, the same list slot parking reads): each player marks the brains within reach of it in a grid, the distance is the full 3D one, and a change of tier is a queued move plus a record the host turns into the brain's own transition (`ApplyLodTier`: agent wake, leash reset rules, separation reset) on the main thread. Each network tick the host walks the tables instead of a brain list (`BrainSchedule.Plan`): a body steps unless it rests (Dormant, or Far out of view), a resting body whose agent is parked is not touched at all, and a brain thinks only on the ticks its tier and stagger make due. Rows are added, moved and removed between walks, never during one. Without a Core world (a bare harness host), or past the 40,000-brain capacity, a brain schedules itself as before (`AIController.Tick`).
- **One arena for every server table.** The brain block pool and slot parking's tables are reserved by the NPCs module's server half (`NpcsServerModule`, `ModuleBuilder.ReserveBlockPool`, `ModuleBuilder.ReserveTable`); the install sizes the world's one arena for all of them before anything runs.
- Four tiers by distance to the nearest player observer, each with its own update interval in AI ticks: **Active** (full pipeline), **Nearby** (no behaviour tree, no boss script, no proactive sweep — combat still works, entry is event-driven), **Far** (movement only, combat disengages), **Dormant** (wake-up check only; the body is not stepped either unless the agent still has a path or link to finish, `ShouldStepBody`).
- Three profiles ship: `Standard AI LOD`, `Dense Population AI LOD`, `Companion AI LOD` (pets stay responsive — they are always beside the player and always on screen).
- **Distance is measured, not inferred from the observer set.** The LOD pass measures from the recorded player positions; `TryGetNearestPlayerSqrDistance` asks `ObserverStreamingRegistry` how far the nearest viewer is for everything else (the leash reset, the sweep gate, a self-scheduling brain). An unanswered measurement is `Active` (`ResolveLodTier`, `BrainSchedule.Resolve`): with nothing recording player positions nothing goes Dormant, because an unanswered question is not permission to suspend a brain.
- The out-of-combat enemy sweep gates on `AIController.HasNearbyPlayer`, **not** `Observers.Count`. The observer set is a bandwidth budget, so a monster evicted from every viewer's budget had no observers, stopped sweeping entirely and could not aggro the player standing in front of it.
- The leash reset a Far transition performs — interrupt, full heal, threat clear, boss phase reset — re-asks proximity itself (`AllowsLeashReset`) rather than trusting the tier that triggered it. A tier says how much work to do; only distance says whether a fight is really over.

### Combat

- One `BaseAttackingState` shared by every archetype, plus `HealerAttackingState`, `DefenderAttackingState` and `RogueAttackingState` where behaviour cannot be expressed as tuning.
- **Range hysteresis.** An NPC already attacking tolerates a target drifting 10% past its ability range before giving chase. Without it a strafing target flips the NPC between Attack and CloseDistance every tick, toggling `isStopped` and making it shudder in place.
- **Combat slots.** Several attackers on one target claim distinct angular slots around it rather than all pathing to the same point. Ring capacity is derived from geometry — how many agents of a given radius fit on a circle — and overflow attackers form a staggered second rank.
- **Reach, not `Ability.Range`.** `Ability.Range` is `Speed × LifeTime` — how far a projectile travels — so every ability whose object does not travel (a punch spawned in front of the caster, a held ball of flame, a self buff) reports zero, and the planner read that zero as "cannot reach": a melee orc walked up to its target and stood there, a caster held its archetype's distance and never cast. `AIAbilityReach.Resolve` falls back to geometry — caster radius + twice the ability object's half-extent + `REACH_SLACK`, floored at `MIN_REACH`, or `DEFAULT_TARGETED_REACH` (20 m) for an object spawned on the target. Half-extents come from the collider's shape via `AbilityPrefabColliderCache.ResolveShapeHalfExtents`, because a prefab **asset**'s `bounds` are empty. Issue #220.
- **Spacing is fitted to the kit the NPC really has.** `AICombatDecision.ResolveSpacing` caps `PreferredDistance` at `AIController.MaxOffensiveReach` and drops a `MinComfortDistance` at or beyond that reach: backing away to a range you cannot hit from is not kiting. The state asset's spacing is a hope, not a fact — the Caster archetype prefers 22 m and an orc mage using it may know one ability that reaches 1.25 m. An NPC that knows no abilities keeps its spacing as authored.
- **Kiting is budgeted.** `AIKiteBudget` drains while the NPC backs away; once spent, both the panic radius and the comfort band are suspended for `KiteRecoverySeconds` and the NPC stands and fights, then the budget refills (standing still refunds at `REFUND_RATE`, half rate). Backing away also runs at `KiteSpeedMultiplier` of run speed so a pursuing player gains ground. Unbounded and at player run speed, a kiting caster was a fight nobody could close.
- **A refused activation is not a pacing event.** `ActivateAbility` arms the `AttackCooldown` timer only when `IAbilityKnowledgeController.Activate` actually queued something, so a refusal is retried on the next brain tick rather than leaving the NPC standing next to its target waiting out a cooldown for an attack it never made.
- **Target identity is the character ID, not the Transform.** A pooled `NetworkObject` keeps its Transform and components across occupants, so when a target despawned and its object was re-issued to somebody else the cached Transform still compared equal and every null/active/alive check passed — the NPC silently continued its attack on a character that never engaged it. `AIController.Target` returns null once the ID recorded at target time stops matching.
- **The sweep sees whole bodies.** Overlap results resolve through `TargetOrdering.ResolveHitKey`, so a character whose hitbox hangs off a child transform is detectable at all (a bare `GetComponent` on the collider found no `ICharacter`, making such a character invisible to every NPC while remaining able to attack them) and a multi-collider character is counted once. Query buffers regrow through `TargetOrdering.TryGrowQueryBuffer` until a query stops coming back full — a fixed buffer let the physics broadphase pick an arbitrary, run-varying subset of a large fight. Corpses are filtered out by `AITargetSelection.IsValidTarget`; the healer's ally scan does all of the same. NPCs share the character layer with players, so most of what a camp's sweep returns is other NPCs and always the sweeper itself: its own collider is rejected by reference first, and an NPC the host drives is resolved from the host's collider-to-brain map (`AIBrainHost.TryGetBrain`) with one dictionary read; players and brainless NPCs go through `ResolveHitKey`.
- **Faction enemies are noticed close by.** The sweep picks up a character its alliance level makes an Enemy (by faction or by aggression) only within `min(DetectionRadius, BaseAIState.MaxFactionAcquireRadius)` (20 m). Every NPC fights every side its faction is at war with, so a long reach would pull every passing patrol and traveller into a camp and set neighbouring sites of enemy races on each other. Only acquisition is capped: an engaged target is kept to the leash ranges, an attack still provokes through the threat path, and wildlife (`WildlifeRules.Notices`) and a guard's ward (`WardNotices`) keep their own reach.
- **Who it cannot see** (`AIConcealment`). A game master hidden by `/gm invis` is not there for any NPC: not a valid
  target (`AITargetSelection.IsValidTarget`), not answered even when it strikes, and dropped at once by an NPC already
  fighting it; `SeesInvisible` does not reveal it. An invisible character (`CharacterFlags.IsInvisible`) is not noticed,
  and an NPC already fighting it gives it up after `InvisibleGiveUpSeconds` (2 s) unless it has `SeesInvisible`. Either
  way it turns on whoever else it can see before the fight ends. Striking an NPC ends the buff, and the NPC answers.
- **The healer's ally scan runs on the state clock.** The healer (`HealerAttackLogic`) advances its scan timer by the time each state update really covers and rescans every `AllyScanInterval` (0.5 s). Between scans the cached candidate is re-validated, and a scan that found nobody injured is cached as well, so a group at full health is not rescanned on every update.
- **Death is a full stop.** `NPC.Despawn` disables the brain and calls `AIController.HaltMovement`, which clears the path, drops the target and look target, empties the threat table and releases the combat slot. Without it a corpse held its ring slot around its victim for the whole of its decay, and the pooled object came back still walking toward wherever the previous occupant's killer had stood.
- **Unreachable-target break-off.** A target standing somewhere the NPC cannot path to produces a partial path; the NPC gives up after `UnreachableTargetTimeout` and drops that target's threat so the next sweep does not immediately re-acquire it.
- **Abilities classify themselves.** An archetype never names the abilities it should use. `AIAbilityClassifier` reads the ECA actions attached to an ability and derives what it does — heal, damage, control, dispel, taunt — so a healer archetype works on any creature whose spellbook contains a heal, and picks up one added later without being edited.
- Personality styles: Balanced, Aggressive, Defensive, Cautious, Berserker, **Pathetic**, **Determined**, **Rampaging**. A Pathetic personality is guaranteed a retreat threshold even if the field is left at zero; fearless styles ignore one entirely.
- Targeting modes: Threat, Random, Weakest, Nearest. Rampaging forces Random and re-rolls onto a new victim mid-fight, so it cannot be held by threat or by a taunt.

### Movement

- **One navigator, nothing else touches the agent.** Every state, pet routine and `AIController` partial moves the NPC through `AIController.Navigator`, an `INpcNavigator` (`Contracts/AI/INpcNavigator.cs`). There are two: `NavWorldNavigator`, a slot in the batched `NpcMovementSystem` (the default), and `NavMeshAgentNavigator`, a thin wrapper over the `NavMeshAgent` the brain requires (the fallback). `NavigatorSeamTests` fails if runtime code outside the two names `NavMeshAgent` or reaches for an agent property; the only other allowed mentions are the brain's `RequireComponent` and the `GetComponent` that hands the component to whichever navigator it creates.
- **Which one runs** is per process: `NpcNavigation.UseNavWorld` (default on), set from the scene server configuration by `AISystem` before its host starts (`NpcNavWorld=0` falls back to the crowd without a rebuild; `NpcPathNodesPerSecond` sets the search budget, spread over the ticks of each second (default 122,880, which is 4,096 a tick at 30 Hz); the older `NpcPathNodesPerTick` is still honoured as a fixed per-tick budget when the per-second key is not set). The choice is logged once at start-up.
- **The batched movement system (`Navigation/NpcMovementSystem.cs`).** One per brain host, on Unity's low-level NavMesh API (`Unity.AI.Navigation.LowLevel.NavWorld`). The NavMeshAgent component stays on the NPC only as the source of its agent settings (radius, height, speed, angular speed, acceleration, stopping distance, agent type, areas): `NavWorldNavigator` copies them and switches the component off, so Unity's crowd never simulates it — the crowd updated every enabled agent on every frame (60 a second against the 30 Hz tick), and the agent path paid a NavMesh and height-mesh projection per NPC per tick plus a PhysX ground ray. A slot is handed out when the host prepares the brain for a spawn (`AIController.BindMovement`) and given back when it leaves the world (`AIBrainHost.Untrack`) or is destroyed; a pooled body holds none. Agent data is struct-of-arrays in persistent native memory, packed densely and in the same order as a `TransformAccessArray` of the bodies, growing by doubling at preparation time up to 30,000 per process — a tick allocates nothing (`NpcMovementSystemTests.AWarmTick_AllocatesNothing`).
- **The body step hands over its inputs; the system moves every body at once.** During the tier walk `StepAgent` no longer moves the transform on the batched path: it submits the tick's inputs (the body's position, separation plus a knockback's push, whether its own walk is held — rooted, stunned or knocked back — whether the walk owns the facing, and a surface swimmer's floor) and the host runs `NpcMovementSystem.Tick` after the walk and the self-scheduled brains, before the packs. Per tick: (1) path searches advance, sliced, under a shared node budget (`NpcPathBudget`, 4,096 node visits by default) on four reused query buffers — a request is `PathPending` until its search ends and the old path is followed meanwhile, as on the agent; (2) `NpcSteerJob` (Burst, parallel) moves the corridor head to the polygon underfoot, pulls up to four corners from portals stored once when the path arrived (`NpcSteering.FindCorners`, the funnel), and steers: toward the next corner at speed, braking for the goal at the acceleration limit, stopping within the stopping distance, never past the goal; (3) one `NavWorld.MoveLocations` call moves every body that moves along the NavMesh surface — on the main thread, since the low-level world's calls are internal calls a Burst job cannot be relied on to reach; (4) a batched `RaycastCommand` puts each moved body on the real ground under its point by `NpcGround`'s rule (from 1.5 m above, 3 m reach, Default and Ground without Player), then a surface swimmer is lifted to its floor; (5) `NpcWriteBodiesJob` (Burst, `IJobParallelForTransform`) writes positions and turns headings toward the walk at the angular speed unless a `LookTarget` owns the facing (`NpcSteering.ResolveHeading`, the same turn as `ResolveTickHeading`). The brain reads its body one tick behind its own step (the stuck detector's measured speed is the last tick's), which the tick-sampled `NetworkTransform` cannot tell apart. A long way's corridor (over 64 polygons) is cut short and searched on before the body reaches the cut; a body pushed off its corridor is searched for again, at most twice a second.
- **Off-mesh links, batched.** A corridor's link nodes are found when the path arrives; the corners stop at the first link's start (its portal from the polygon before), with no braking, and when the body is within one step of it the system places it exactly on the start and raises `IsOnOffMeshLink`. From there `AIController.Climbing` walks it as before; `CompleteOffMeshLink` places the agent on the polygon past the link and the corridor goes on. Path requests wait while a body is on a link.
- **Parking** keeps its meaning: a resting NPC with nothing to do has its navigator switched off (`Enabled`), which on the batched path takes it out of the tick (it is never stepped) and re-seats it at the body when it wakes, as enabling an agent did. `IsAgentParked` and the AI cost log's "agents parked" still count them; the log's "movement" figure is the system's whole tick, with bodies stepped and moved.
- **On the fallback the agent simulates; the tick moves the body.** `updatePosition` and `updateRotation` are off. `StepAgent` advances the transform by `velocity × tickDelta` once per network tick, re-seats `Navigator.NextPosition` on the result (which projects it back onto the mesh, so y follows the ground), and turns the heading toward the velocity at the agent's `angularSpeed` unless a `LookTarget` owns the facing. The displacement a `NetworkTransform` samples is therefore identical every tick for a given speed, whatever frame rate the server happened to run at — on both paths. A tick with no step, on an agent already sitting on its transform, writes neither (`NeedsAgentWrite`; `NpcSteering.NeedsMove` on the batched path), so a standing NPC pays no NavMesh projection or collider move.
- **Separation replaces crowd avoidance.** The batched path has no crowd at all; on the fallback `obstacleAvoidanceType` is `NoObstacleAvoidance` on every NPC agent, because Unity's crowd is one global simulation and a scene server stacks instances of the same world scene at the same coordinates — an NPC in one instance steered around NPCs in every other. `AISeparation.Resolve` takes its place, and it moves the body without turning it. Neighbours come from the host's `AIBodyGrid` for the NPC's own `PhysicsScene`: every NPC body in that scene, bucketed into 2 m cells, filled at most once per network tick on the first request and read by every separation in the scene, with the asker excluded by its identity key. The push is therefore scene-scoped by construction and costs no physics overlap. Two coincident bodies push apart along an axis drawn from both identity keys, in opposite directions (`AISeparation.CoincidentPushDirection`); a fixed axis slid a stacked pair together to the mesh edge. Attackers around a target are spaced by `AICombatSlots`; separation covers the wander, idle and approach cases the ring does not.
- **Stuck detection reads the displacement that was applied**, not `NavMeshAgent.velocity`. With avoidance off nothing ever blocks the simulated velocity, so it could not tell a walking NPC from one whose every step the NavMesh projection clamped back to the same point.
- **Off-mesh recovery.** A failed `WarpTo` (a spawn point with no mesh in reach) or the mesh going away underneath an agent (a stacked scene instance unloading its copy of the `NavMeshData`) leaves `isOnNavMesh` false for good, and every guard then reads `AgentIsUsable` as false — an NPC frozen mid-stride until the pool recycles it. `RecoverIfOffMesh` re-seats it where it stands, then at `Home`, once per `OFF_MESH_RESEAT_INTERVAL` (1 s), warning once per episode rather than once a second.
- Every warp mirrors the agent's position onto the transform (`SyncTransformToAgent`); with `updatePosition` off nothing else does, and the `NetworkTransform` would keep sending the old spot until the next tick's step.
- Destination requests report what actually happened: `Complete`, `Partial`, `Failed` or `Throttled`. Unity does not fail a path to an unreachable destination — it silently returns the closest reachable point — so callers need to tell those apart.
- `HasArrived` requires a complete path to exist. An agent whose destination never took reports zero remaining distance and no pending path, which the naive test reads as "arrived".
- NavMesh sampling widens on retry rather than silently doing nothing.
- **Stuck detection and escalating recovery**: re-sample and repath first, warp only after the NPC has visibly failed to walk out. Every combat manoeuvre is time-bounded so it can give up.
- `WarpTo` is used on spawn and pool reuse, because a recycled NPC's agent still believes it is where the previous occupant died.

### Pets

- A pet's `Home` **is its owner** — the property resolves to the owner's live position, so every leash check, wander radius and return-home destination tracks them automatically. A Stay order pins it to the held position instead.
- Pet-specific combat rules live in `BaseAttackingState`, not a subclass, so a pet healer, defender or rogue behaves like a pet without inheriting from the wrong place.
- Follow uses a hysteresis band, a distance leash, and a time-based stuck teleport — a pet jammed behind a crate five metres from its owner never trips a distance check.
- A pet does not turn on an attacker it could reach only by breaking its owner leash (`AIController.PetCanAnswerAttacker`: within `OwnerLeashRange` of the owner plus the pet's reach). With combat entry asked on every hit, a pet guarding an owner shot at from range would otherwise shuttle between the two.

### Threat

- `AggressionDispatcher` takes **one** global subscription for the process. Damage dispatches by dictionary lookup on the defender — O(1) regardless of NPC count. Previously every NPC subscribed individually, so one sword swing invoked one delegate per NPC alive.
- **Heal and kill go through a reverse index.** The dispatcher keeps, for each character ID, the NPC states whose threat tables track it, maintained by the tables' own `AggressionController.EntryAdded` / `EntryRemoved` hooks so it cannot drift. A heal asks only the NPCs tracking the healer or the healed, a kill only those tracking the victim, so both cost the NPCs involved rather than every registered NPC on the process (pooled and inactive ones included); heal-over-time ticks made the old walk the expensive one.
- **Combat entry is asked on every hit.** `AggressionState.OnHitRecorded` hands each recorded hit to `AIController.OnThreatReceived`, which enters the attacking state when the pure `CanEnterCombatFromThreat` allows: an attacking state exists, the brain is running, the NPC is not already in a combat state (`IsInCombatState` — orbit, flank and retreat included) and is not evading. A taunt's threat goes through the same rule. Entry used to be the table's empty-to-non-empty edge, and a fight that ended any way but a kill left the table full, so every later hit from beyond the sweep radius was recorded and ignored. The table is now emptied when a fight ends (`AttackingStateLogic.EndCombat`) and again on arriving home (`CompleteReturnHome`), as well as when a leash trips.
- **A pet and its owner share threat.** `Pet.PetOwner` declares the pair to the dispatcher (`LinkPet`/`UnlinkPet`), and a hit on either is delivered as threat to both — hit the owner and the pet engages, hit the pet and the owner engages (an NPC owner through its own aggression state). Keyed on characters, so an NPC given a pet gets the rule with no further wiring. The attacker is never a sharer, so an owner hitting its own pet generates nothing. Credit runs the other way as well: a pet's hit is recorded against its owner too, for the full amount, so an NPC struck by a summon hates the summoner and a player cannot shed threat by cycling pets.
- Threat decay and staleness share a single tick-advanced `Clock`, so expiry means "this many seconds of AI time without an event" rather than wall-clock time that disagreed with the decay whenever LOD throttled the NPC. Decay runs one pass per 0.5 s on an `AIStateClock`, and each pass is credited the time it really covers; credited a nominal 0.5 s, a Nearby NPC whose passes land every 0.8 s decayed at 62.5% speed.
- **Target choice is by threat *score*, not raw points.** `AggressionController.GetThreatScore` scales an entry's points by `VulnerabilityMultiplier` — `LowHealthThreatMultiplier` below `LowHealthThreshold`, `LowResourceThreatMultiplier` below `LowResourceThreshold`, compounding. Anything meaning to move a character up or down the order has to reason in that space.
- `ApplyTauntAction` and `ApplyThreatAction` are ECA actions that let abilities generate threat: a taunt guarantees top threat rather than adding a flat bonus a long fight has already outgrown. It gets there by clearing `highestRaw × AggressionController.MaximumVulnerabilityMultiplier` — the table stores raw points and holds no character references, so it cannot compute another entry's score, but that product bounds every actual score. Comparing raw points, as it used to, made the "guarantee" not one.
- `AggressionDispatcher.TryFindHighestThreatAgainst` finds the NPC that hates a given character most, reading only the tables the reverse index says track that character. It backs the pet attack command's highest-threat step.
- **The table is capped.** It tracks at most `AggressionController.MaxEntries` characters: the archetype's `MaxThreatEntries`, by default `NpcStorageCaps.DefaultMaxThreatEntries` (16), a hard cap for fixed-size storage that a boss archetype may raise. A full table takes a newcomer only in place of its lowest raw-threat entry, only when the newcomer's threat is strictly higher (otherwise the event is not recorded, and a refused hit is not reported to the brain), and never in place of the current target (`CurrentTargetId`, wired by `AggressionState` to the brain's target).

### Leash and evade

- **Two leashes.** Past `MinLeashRange` the NPC walks home through its archetype's `ReturnHomeState`; past `MaxLeashRange` it is warped home. Both heal it (when the return state's `CompleteHealOnReturn` is set, for the walk), empty its threat table and, with `BossScript.ResetOnLeash`, rewind its boss phases and despawn its live adds (see *Boss adds*); the walk does the boss reset only when the leash ends a fight. A warp that ends a fight also leaves it through `CompleteReturnHome`, the same exit a completed walk takes; it used to leave the NPC in its attacking state with its target set, so it ran straight back to the player and was warped and healed again on the next check.
- **The heal belongs to the leash, not the state.** `ReturnHomeState` is also one of the calm movement states `TransitionToRandomMovementState` drifts between, so it cannot tell why it was entered. It used to heal on `Enter`, and a damaged NPC that merely strolled home between fights was topped up to full. `CheckLeash` now applies the heal after the return is in force (`AIController.LeashReturnHeals`); a calm stroll home never heals.
- **A leash that ends a fight is an evade.** `IsEvading` (`INPCBrain`) is true while such a return is the current state. The shared gate `CharacterEvade.RefusesHostileEffects` refuses, in one place for every route: damage (`CharacterDamageController.Damage`), every debuff another character tries to apply (`ApplyBuffAction` via `CharacterEvade.RefusesBuff` — stun, root, mesmerize, slow and the rest, since a slow is only a negative attribute modifier), and knockback (`KnockbackHitAction`). The brain itself refuses threat, area threat and taunts. `Immortal` is untouched by any of this.
- **A refused hit says so.** The attacker's client predicted the hit (it has no brain to ask), so the server reports the refusal to the attacker's connection alone as `CombatEventKind.Evade` — or `Immune` for an `Immortal` target — and the caster's predicted number turns into the word instead of greying out a second later. See the CharacterAttribute README, *Combat reporting*.
- **The sweep stays out of fights.** The out-of-combat enemy sweep runs only for a calm NPC (`AIController.SweepMayRun`): never going home, and never in any state that keeps the combat target (`IsInCombatState` — the attacking state and every orbit, flank or retreat sub-state). It used to test the attacking state alone, and a sweep mid-manoeuvre re-entered the attacking state with a fresh pick, cutting orbits short and ending flees the moment the pursuer came into view.

### Packs

An `NPCGroup` is a pack: NPCs that share a focus, answer each other's fights and arrange themselves by a tactic. It is a plain runtime object, never a scene component.

- **Spawners own them.** A spawner whose `Pack` is enabled founds a pack when its first NPC spawns and adds every NPC it spawns after that, with the role its entry names (`NPCSpawnableSettings.PackRole`). Authoring is in the [Spawner README](../Spawner/README.md#npc-packs). A boss founds one for its adds (below).
- **Membership is the living members.** A brain leaves its pack on death (`SuspendForCorpse`), on despawn and pool reset (`ResetForPool`), and when it is destroyed with its scene. A pack whose last member leaves is *released*: the host stops ticking it and it refuses members. A respawn therefore rejoins its spawner's pack while any member of it stands, and founds the next one after a wipe. A brain is in one pack at a time.
- **Ticked by the host, inside the AI contract.** `AIBrainHost` ticks packs after the brains on every network tick. A pack thinks only on its own AI tick — the brains' whole number of network ticks, rounded up (every 4th at 30 Hz, every 3rd at 20 Hz), at a phase drawn from its identity — and only while one of its running members is in a tier that fights (Active or Nearby). It evaluates every `NPCGroup.EVALUATE_INTERVAL` (0.5 s) times that member's LOD interval, so a Nearby pack evaluates a third as often. At Far or Dormant it stands down: no focus, no combat flag, no tactic slots. A pack has no `Update`.
- **Alerts.** A member entering an attacking state with a target calls `NPCGroup.AlertGroup`: the pack focuses that enemy and every member free to fight joins in. "Free" is the combat-entry rule a hit is asked, pinned as `AIController.MayAnswerPackAlert`: not already in a combat state (orbiting and fleeing included), not evading on a leash, not immortal, alive, brain running. A member strolling home as a calm movement does answer.
- **Roles.** `PickTarget` gives a Tank the threat pick and DPS/Support the pack's focus. With `FocusTargeting`, the focus follows the target of a living tank that is fighting. A healer heals through its archetype, whatever its role. The focus is held with the character's ID, so a despawned target's pooled object re-issued to someone else is never the pack's focus.
- **Most wounded member.** `LowestHealthMember` is the most wounded *living* member, and null while the whole pack is at full health, so a `DefenderAttackingState` body-blocks only for someone who is hurt.
- **Tactics shape the orbit.** Each evaluation gives every member fighting the focus a bearing around it (`AIController.PackSlotAngle`), which `OrbitState` steers to on the pack's `TacticOrbitRadius`. The bearings are fitted to where the members stand, not to the world axes: Surround is an even ring rotated to move them least; Kite is that ring turning; FocusFire is a tight arc on the side they are already on; Flank puts tanks at the front (the tank's side, or the way the enemy faces with no tank) and everyone else across the rear, a lone flanker directly behind. A member with a slot holds it rather than advancing its own orbit angle. A tactic only matters to archetypes whose attacking state has an Orbit variety state; everyone's approach is spaced by the combat-slot ring as before.
- **Behaviour-tree nodes.** `AIGroupInCombatNode` reads the pack's combat flag; `AIAdoptGroupTargetNode` adopts its focus, only when it is a living target and never for an evading NPC.

### Boss standing buffs

A boss is fooled by invisibility as any NPC is: it gives up a target it cannot see after 2 s. `BossScript.StandingBuffs`
are the buffs a boss holds for as long as it lives, and a new boss script starts with **See Invisible** in the list.
Remove it for a boss an invisible player should be able to slip away from. `BossScriptState.TickStandingBuffs` puts them
on at the boss's first tick and looks them over every second, so a buff that runs out or is dispelled is back at once.
See Invisible never reveals a game master hidden by `/gm invis`.

### Boss adds

`BossScriptState` calls in a phase's or a timed mechanic's adds from the pool (`GetPooledInstantiated`), moves them into the boss's own scene instance, prepares their brains there and spawns them into that scene. (They used to be `Object.Instantiate`d and spawned into whichever scene was active.) Adds join the boss's pack as DPS — the boss's spawner pack if it has one, or a new pack the boss founds with itself as a member of no role — and, arriving mid-fight, are alerted onto the boss's target at once. An add has no spawner: its corpse returns to the pool through `PersistentPool`. Adds are not pre-warmed.

- **The boss's adds are its own list, not its pack.** `BossScriptState` records every add it spawns (`AdoptAdd`), and each add holds its boss (`AIController.Summoner`). The pack is often the boss's spawner's, and its other members are not the boss's to send away. Membership is the living adds, kept from both ends as a pack's is: an add leaves on death, on despawn and pool reset, and on destruction (`LeaveSummoner`), so a pooled brain reissued as another NPC is never dismissed by a boss it never met.
- **A leash reset dismisses them.** Every leash that honours `BossScript.ResetOnLeash` (the warp, the walk home that ends a fight, and the LOD soft leash) goes through `AIController.ResetBossScriptForLeash`, which despawns the live adds through `PersistentPool.Despawn` before rewinding the phases. A dead add's corpse is left to decay with its loot. A boss that dies or despawns only lets go of its adds (`ReleaseAdds`); they fight on, as they always did.
- **A cap on live adds.** `BossScript.MaxLiveAdds` (default 12, one full `AICombatSlots` ring) holds back a timed mechanic, which fires for as long as the fight lasts, while that many of the boss's adds are alive; a mechanic naming several tops the boss up to the cap. A phase's adds always arrive, since a phase is entered at most once per pull, and count towards the cap. The rule is the pure `BossScriptState.MayCallInAdd`.

### Town watch

A settlement's NPCs keep the peace together. The cut marks the spawners a settlement places with a **ward**
(`SpawnerDefinition.Ward`: `NPCWardSettings` — id, name, centre, radius, duty); the spawner hands it to
`AIBrainHost.Prepare`, which puts the brain on its ward's books (`AIController.JoinWard`, `AIController.Ward.cs`). The
wards live in the host's `TownWatch` (`Ward/`), keyed by scene instance and ward id, and a brain leaves its ward on
despawn, pool reset and destroy. The rules are pure statics in `TownWatchRules`, pinned by `TownWatchRulesTests`.

| Duty | What it does |
|---|---|
| `Civilian` | A townsperson, merchant or other service NPC the watch protects. Flees when hit. |
| `Guard` | A posted guard: answers alarms, fights invaders and the wanted, rescues the chased. |
| `Patrol` | A guard riding the settlement's perimeter loop (`SpawnerDefinition.PatrolRoute`). |

- **The brains.** Guards and patrols run the **Town Guard** archetype (`AIBrainCatalogue.TownGuardArchetype`) in place of
  their prefab's plain melee brain, unless their spawn entry names an `ArchetypeOverride`
  (`TownWatchRules.ChooseArchetype`). Its attacking state is `TownGuardAttackingState` (a `DefenderAttackingState`), and
  its `KitAbilities` grant **Provoke** on top of the prefab's kit, within the 16-ability cap (`TownWatchRules.AddKitAbilities`;
  a kit already full logs and leaves it out). Townsfolk run **Civilian - Townsfolk**, whose attacking state is now
  `TownsfolkFleeState`.
- **The alarm.** Any harm to a ward member — townsperson, merchant, guard — by a player, a player's pet (it answers as
  its owner, `HarmRule.Principal`) or an NPC from outside the ward is an offence (`AggressionDispatcher` →
  `AggressionState.NoteWardHarm` → `AIController.NoteWardHarm`). A player can only hurt a neutral townsperson with their
  aggression on, so any player harm here was an aggressive act. The offender becomes **wanted** in that ward for
  `WantedSeconds` (300 s); each new offence restarts it. The ward sends the nearest free guards within its radius +
  `AlarmMargin` (40 m) of the offender: `InitialResponders` (2) at first, `CallsPerArrival` (1) more for every responder
  that has reached the offender (`ArrivedRange`, 15 m), never more than `MaxResponders` (6) per offender
  (`ResponderShortfall`). Each invader is its own alarm, so an army meets the whole watch. "Free" is the pack-alert rule
  plus: awake near players (Active or Nearby tier) and allowed by the harm rule. Only awake guards answer; a parked guard
  is not in the world.
- **The harm rule.** `TownWatchHarmRelation` (order 350, after companions, before factions) lets a ward's guards fight
  whoever that ward wants, and the wanted fight back against those guards, whatever standing or toggles say — so a
  player cannot escape by turning their aggression off. While nobody anywhere is wanted it answers on one integer read.
  Kills still cost faction standing exactly as before; the watch does not touch standing.
- **Hiding.** Once a second (`WatchInterval`) the ward looks for each wanted character through its guards' eyes: within
  `WatchSightRange` (30 m), line of sight, and not invisible (`CharacterFlags.IsInvisible`; a guard with `SeesInvisible`
  still sees). Seen: it may send more guards. Unseen by every guard for `ForgetUnseenSeconds` (60 s): forgotten early, and
  a guard still on a player it may no longer hurt stands down. Dead or gone (despawned, logged out): forgotten. A
  fighting guard checks its own target once a second (`TickWardPursuit`) and gives up — back to its post, threat cleared
  — after `LostSightGiveUpSeconds` (8 s) out of range (`PursuitSightRange`, 40 m) or sight, or `InvisibleGiveUpSeconds`
  (2 s) once the target turns invisible: well before the 30 s threat timeout or the leash.
- **Noticing.** A guard's enemy sweep (`BaseAIState.SweepForEnemies`) also asks `AIController.WardNotices` about what its
  faction check passed over: a character its ward wants (while the alarm has room), and a **rescue** — a creature inside
  the ward + `InvaderMargin` (30 m) whose current target is a player or a ward member that is not wanted and not an enemy
  of the guard. Monsters and hostile NPCs in town are already enemies by faction; when a guard engages one, or an enemy
  player, inside the ward it raises the alarm for it too (`TownWatchRules.AlarmOnEngage`).
- **Rescue with Provoke.** Against a creature fighting somebody else, `TownGuardAttackingState` leads with its taunt
  (`DefenderAttackLogic.LeadsWithTaunt`), cast through the ordinary NPC ability path so observers see it:
  `ApplyTauntAction` → `AIController.ApplyTaunt` guarantees the guard top threat and switches the creature onto it. It
  also stands between the creature and its victim (body-block). Against a player it just fights: a taunt does nothing to
  a player.
- **The leash.** A guard fighting for its town, and a patrol at any time, leashes from the ward's centre at its radius +
  `WardLeashMargin` (60 m), warp at a further 60 m (`TownWatchRules.ResolveLeash`), so a guard answering an alarm across
  town is not turned back by its 50 m home leash. A posted guard that is not fighting keeps its home leash.
- **Townsfolk flee.** `TownsfolkFleeState` is a `BaseAttackingState`, so a hit (or a taunt) sends a townsperson running
  for free, as prey do with `WildlifeFleeState`. It never sweeps: only actual harm frightens it. It runs to the nearest
  guard of its ward (`TownWard.NearestGuard`), stays beside it once there (4 m; re-sounding the alarm for a wanted
  attacker), and with no guard runs toward the ward's centre — or straight away when the attacker is that way, or it has
  no ward (`ChooseFleeGoal`). It calms after at least 4 s once the attacker is gone or beyond 35 m, or after 30 s
  regardless (`CivilianCalms`), clears its threat and walks home.
- **Patrols.** A spawner's closed `PatrolRoute` becomes the brain's `Waypoints` (`TownWatchRules.BuildRoute`, cached
  per spawner); nothing passed waypoints before. A `Patrol` starts on its loop (`Initialize`) and its calm movement is
  always its loop (`TransitionToRandomMovementState` → `TryWardCalmMovement`). It rides its mount
  (`NPCSpawnableSettings.Mount` → `RideMount`, `MountUp` after the spawn), gets off as it enters an attacking state
  (`ChangeState` → `Dismount`), remembers where it left the loop (its `Home`), walks back there on foot after the fight
  when it is more than 10 m off, and remounts as it rejoins the loop. Any NPC with a mount remounts when it goes calm.
- **Formations.** A patrol rides together (`PatrolFormation`, one per spawner, passed through `AIBrainHost.Prepare`): a
  sticky leader rides the loop and the rest hold slots in its frame that turn with it (at most 40°/s). The shape follows
  how many are patrolling right now (`PatrolFormationRules.Slots`): two abreast (the follower on the side away from the
  town), three a wedge, four a diamond, five to seven a widening V, more two by two behind it. Followers aim a second
  ahead of their slot and pace themselves against it (`FollowerPace`: up to a run behind, down to 0.4 ahead); the leader
  slows to 0.6 of its walk while a follower lags (`LeaderPace`). A member fighting or walking back is out of the shape,
  which closes up and reopens; a follower whose fight ends rejoins its slot from where it stands instead of walking back
  to the loop; when the leader leaves, the first member that joined takes over toward the loop point it was heading for.
  While two or more ride together the patrol state thinks every 0.25 s (`PatrolState.FormationUpdateRate`) instead of 1 s.
- **Parking.** Slot parking judges a live NPC by its live position (refreshed each pass) and parks it where it stands; a
  woken patrol is prepared at that point with its loop again and resumes from the nearest waypoint. A patrol out of
  every player's 150 m simply pauses on its loop until someone comes within 130 m, which is beyond view distance (125 m).

### Raid orders

A raid (the Settlements module's raid director) gives NPCs an errand over their archetype's own behaviour:
`AIController.BeginMarch`, `BeginRetreat`, `BeginFlee`, `BeginCaptive`, `ClearRaidOrder`, read back through `RaidOrder`
and `HasReachedRaidGoal` (`AIController.Raid.cs`, `Raid/`). The rules are pure statics in `RaidOrderRules`, pinned by
`RaidOrderTests`.

| Order | What the NPC does |
|---|---|
| `March` | Walks the route (`RaidRoute.TryBuild`: NavMesh points ~25 m apart along a real path) leg by leg in a loose column of three files with its pack, waiting at most 15 s for its slowest marching packmate when a leg ahead; fights what it meets and resumes from the nearest route point. At the end the order becomes `Hold`. |
| `Hold` | Wanders the held ground (80% of the hold radius) with short pauses, fighting there; chases at most 20 m past the radius. |
| `Retreat` | Runs the route backwards to its first point and stands there; sweeps for nobody, fights only what attacks it (breaks off after 25 m). |
| `Flee` | Runs to a destination and stands there; never fights, never sweeps, answers no hit, alert or taunt. |
| `Captive` | Stands bound (halted): no movement, no fight; no NPC's sweep picks it; still killable. |

- **One funnel.** While an order stands, `ChangeState` turns every calm state (idle, wander, patrol, return home,
  shelter, a tree's pick) into the order's raid state (`RaidOrderRules.KeepsTransition`); an order that may fight keeps
  the fight states. So every way a fight ends brings the NPC back to its errand. The raid states (`RaidStates`) are made
  at run time, shared, and run as `Custom` through the adapter.
- **No leash.** The raid states have `LeashUpdateRate` 0, and a fighting NPC with an order is checked by the order's chase
  rule instead (`CheckRaidLeash`, `RaidOrderRules.ChaseRange`): it breaks off back to the errand, never warped home or
  healed. Home follows the goal (the marcher's position, the hold's centre). Shelter and the behaviour tree stand aside.
- **LOD floor.** An order holds the brain at Nearby at least: the host opens its row's Nearby and Far bands to infinity
  (`AIBrainHost.BandsFor`, `NoteRaidOrderChanged`), an unhosted brain clamps its own tier (`RaidOrderRules.ClampTier`), and
  the Far disengage and the tier reset skip it. So it keeps walking and fighting wherever the players are, and is never
  reset or cut short by the dormant walk limit. A march or hold sweeps from its own update at Nearby (the pipeline sweeps
  only at Active), still gated on a player within the Nearby band.
- **Pool.** `ResetForPool` and every `Prepare` clear the order, so a pooled NPC never carries one into its next life.
- **Spawning.** `Spawner/RuntimeNpcSpawner.TrySpawn` spawns one NPC from a spawner entry with no spawner (as a boss's
  add: pooled instance, entry overrides, then the caller's race and allegiance, brain prepared in its scene, spawn, roll
  back on failure); `DespawnQuietly` takes one out with no death, loot or credit.

### Behaviour trees

- Optional layer above the state machine, edited visually in the Behavior Tree Editor, opened from the **Open Behavior Tree Editor** button on a tree in the FishMMO Dashboard (NPCs → Behavior Trees).
- The editor refuses connections that would make a tree cyclic, and the runtime carries a depth guard so a hand-edited or badly-merged asset degrades to a failed evaluation instead of a stack overflow that terminates the server process.

## Prerequisites

- **Unity 6.6 (6000.6.8f1)**
- **Unity AI Navigation** — `NavMeshAgent`, `NavMesh`
- **FishNetworking** — `NetworkObject`, `TimeManager`, object pooling
- **FishMMO Shared Core** — `ICharacter`, `INPCBrain`, `IAbilityKnowledgeController`, `ICooldownController`, `ICharacterDamageController`, `IFactionController`
- **FishMMO Server Core** — `IAIController` and its navigation / state-machine / waypoint parts

## Installation / Build

Integrated module within the FishMMO Server assembly. No separate installation. The scene server's system list (`SceneServer.unity`) runs `AISystem`, and `AISystem.asset` names `AIBrainCatalogue.asset`; both are in the `Server_Static_Permanent` addressable group.

An NPC prefab requires `CharacterPredictionController`, `AbilityController`, `CooldownController`, `TargetController` and `EnablePrediction` on its `NetworkObject` — and must **not** carry an `AIController` or `NavMeshAgent`, which the server adds. `NPC`'s `RequireComponent` attributes add the shared components automatically; `FishMMO Dashboard → NPCs → AI Tools → Migrate NPC Brains To Server Catalogue` moves an old prefab's brain into the catalogue and strips its AI components; `FishMMO Dashboard → NPCs → AI Tools → Repair NPC Prefabs For Combat` migrates existing prefabs and enables prediction. The `TargetController` is not cosmetic: `AbilityController` resolves every cast's target through it, and a caster without one completes the cast, starts the cooldown and spawns nothing (issue #232).

## Quick Start Guide

The fastest route is the dashboard: `FishMMO > FishMMO Dashboard > NPCs > +` opens a form pre-filled from the selected NPC — name, folder, race, archetype, attribute databases, loot, abilities and interactable role — and `Create NPC` clones a working prefab, writes those fields onto it, registers it with Addressables and selects it. The steps below are what that form does, for when a piece has to be authored first.

1. Create an archetype: `FishMMO > Character > NPC > AI > Archetype`, or start from one of the 17 shipped assets under `Assets/FishMMO/Modules/NPCs/Templates/AI/Archetypes/` (10 enemy, 6 pet, 1 civilian).
2. Give the NPC prefab that archetype in the server's brain catalogue — the dashboard's NPC inspector (`AI Brain`) writes it, or edit `Assets/Prefabs/Server/SceneServer/AIBrainCatalogue.asset` directly. That is the whole AI setup: the brain reads every state, the personality, the rotation, the LOD profile and the threat tuning from the archetype. There is no per-prefab slot to fill or override — a creature that needs one thing different gets its own archetype, so two NPCs naming the same archetype always behave the same.
3. Populate `NPC.Abilities` with `AbilityTemplate`s — **an NPC with no abilities will chase its target and never strike**.
4. Run `FishMMO Dashboard → Core → Validate → Audit NPC Prefabs` to confirm the prefab is wired for combat.
5. Run `FishMMO Dashboard → Core → Validate → Validate Archetypes` to confirm the archetype is internally consistent.

## Configuration

### AIBrainCatalogue

| Field | Purpose |
|---|---|
| `Entries[].Prefab` | The NPC prefab |
| `Entries[].Archetype` | The brain it spawns with unless its spawner overrides it. Required |
| `Entries[].BossScript` | Optional phased encounter script. Per prefab, not per archetype, because it describes one encounter |
| `TownGuardArchetype` | The brain a settlement's guards and patrols run (ward duty Guard or Patrol) unless their spawn entry overrides it. See *Town watch* |

### AIController

A runtime component the host adds; its field defaults are the tuning every NPC runs with.

| Field | Default | Purpose |
|---|---|---|
| `Archetype` | from the catalogue | The whole brain; every state and tuning value is read from it. Assigned by the host on every spawn |
| `BossScript` | from the catalogue | Assigning one starts it from its first phase |
| `AiTickRate` | `8` | Brain updates per second; 5–10 is the useful band |
| `TurnRate` | `8` | Facing smoothing rate; higher is snappier |
| `RepathInterval` | `0.5` | Minimum seconds between throttled `SetDestination` calls |
| `StuckTimeout` | `2.5` | Seconds of no progress before the NPC counts as stuck |
| `StuckWarpTimeout` | `8.0` | Seconds stuck before it is warped free; 0 disables |
| `SeparationRadius` | `0` | Distance at which another NPC body starts pushing this one away; 0 = twice the agent radius |
| `SeparationSpeed` | `1.0` | Push speed when fully overlapped, m/s; 0 disables separation |

`Archetype` is the only serialized state slot. `InitialState`, `IdleState`, `AttackingState`, `Personality`, `AbilityRotation`, `BehaviorTree`, `LodSettings`, `EnemySweepRate` and `AvoidancePriority` are read-only properties that read straight through to it (or to a boss phase's override, where one is in force).

### AIArchetypeTemplate

| Field | Default | Purpose |
|---|---|---|
| `InitialState` / `IdleState` / `AttackingState` | `null` | Core states. Initial and idle are required; a civilian archetype's attacking state is a flee state (`TownsfolkFleeState`) |
| `WanderState` / `PatrolState` / `ReturnHomeState` / `RetreatState` / `DeadState` | `null` | Optional movement, leash, flee and death states |
| `Personality` | `null` | `AICombatPersonality`: ability weights, flee threshold, targeting mode |
| `AbilityRotation` / `BehaviorTree` | `null` | Optional decision layers above the scorer and the state machine |
| `KitAbilities` | empty | Abilities every NPC on this brain knows on top of its prefab's (the Town Guard's Provoke); added at spawn within the 16-ability cap |
| `LodSettings` | `null` | Distance throttling profile; null means always Active |
| `EnemySweepRate` | `1.5` | Seconds between out-of-combat hostile sweeps |
| `AvoidancePriority` | `Medium` | NavMeshAgent avoidance priority |
| `AggressionDamageWeight` | `1.0` | Threat per point of damage taken |
| `AggressionHealingWeight` | `0.6` | Threat per point of healing witnessed |
| `AggressionHitBonus` | `5.0` | Flat threat per hit |
| `AggressionDecayRate` | `3.0` | Threat lost per second |
| `AggressionStaleTimeout` | `30.0` | Seconds before a drained entry is forgotten |
| `AggressionVarietyChance` | `0.15` | Chance of picking the second-highest threat |
| `MaxThreatEntries` | `16` | Hard cap on threat entries (fixed-size storage); raise for bosses |

Assigning a different archetype to an initialised controller — a spawner's `ArchetypeOverride`, a harness clone — takes effect immediately: `ApplyArchetypeTuning` retunes the threat table and re-applies the avoidance priority, and every state is read live. The archetype the prefab was authored with is captured on first initialisation and restored by `ResetState`, so a spawner override does not ride a recycled instance into the next spawner.

Boss phases call `AIController.SetPhaseOverrides`, which puts the phase's attacking state, behaviour tree and ability rotation *in front of* the archetype's slots rather than writing into the shared asset; a slot the phase leaves null keeps whatever an earlier phase installed, and `ClearPhaseOverrides` drops them when the script resets or the instance is pooled. A phase attacking state takes over the fight **when the phase starts**: if the boss is in an attacking state that is no longer the one `AttackingState` resolves to (`AIController.FightNeedsHandOver`), `SetPhaseOverrides` hands the fight to the new state through `HandOverFight`, which `BaseAttackingState.Exit` recognises (`IsHandingOverFight`) and so keeps the target, the ring slot and the cast in progress. A boss in a combat sub-state picks the override up when the sub-state returns to `AttackingState`; one out of combat enters it on its next engagement. (Before, the override waited for something to re-enter an attacking state, and in practice that was the sweep misfiring mid-fight.) There is deliberately no other override layer: `AIArchetypeTemplate.ApplyTo` and its `OverrideThreatTuning` opt-in are gone, and the archetype's threat tuning always applies.

### BaseAttackingState

| Field | Default | Purpose |
|---|---|---|
| `PreferredDistance` | `0` | Working distance; 0 = close to melee reach |
| `MinComfortDistance` | `0` | Distance below which the NPC backs away; 0 = never |
| `EmergencyRetreatThreshold` | `0.5` | Fraction of comfort distance that triggers an interrupt-and-run |
| `AttackCooldown` / `AttackCooldownJitter` | `1.5` / `0.5` | Pacing between activations |
| `TargetReevaluationRate` | `3.0` | Seconds between mid-combat re-targeting |
| `AggressionSwitchThreshold` | `50` | Threat lead required to switch targets |
| `VarietyStates` / `MovementVarietyChance` | `[]` / `0` | Optional positioning manoeuvres |
| `UseCombatSlots` | `true` | Spread multiple attackers into a ring |
| `UnreachableTargetTimeout` | `6.0` | Seconds before breaking off an unreachable target |
| `OwnerLeashRange` | `30` | Pets only: distance from owner before breaking off |
| `KiteBudgetSeconds` | `2.5` | Seconds of backing away allowed per window; 0 = unlimited |
| `KiteRecoverySeconds` | `5.0` | Seconds the NPC holds its ground once the budget is spent |
| `KiteSpeedMultiplier` | `0.8` | Run speed multiplier while backing away |

### AILodSettings

Intervals are counted in **AI ticks**, not frames. At the default 8 Hz brain, the `Standard AI LOD` intervals of 1 / 3 / 10 / 40 give roughly 8 Hz, 2.7 Hz, 0.8 Hz and 0.2 Hz.

## Usage Examples

### Editor tooling

| Menu | Purpose |
|---|---|
| `FishMMO Dashboard → NPCs → AI Tools → Migrate NPC Brains To Server Catalogue` | Moves a prefab's archetype and boss script into the catalogue and removes its `AIController` and `NavMeshAgent` |
| `FishMMO Dashboard → NPCs → AI Tools → Repair NPC Prefabs For Combat` | Adds missing ability-pipeline components and enables prediction |
| `FishMMO Dashboard → Core → Validate → Audit NPC Prefabs` | Reports prefabs that cannot fight, and why |
| `FishMMO Dashboard → Core → Validate → Validate Archetypes` | Reports archetypes whose configuration cannot behave as described |
| `FishMMO Dashboard → Core → Validate → Audit Ability Intents` | Reports what the AI derives each ability template to do |
| `FishMMO Dashboard → NPCs → AI Tools → Organize AI Assets` | Files every AI asset into the canonical folder layout |
| `FishMMO Dashboard → NPCs → AI Tools → Re-serialize AI Assets` | Writes newly added serialized fields into the asset YAML |
| `FishMMO Dashboard → NPCs → Behavior Trees` → **Open Behavior Tree Editor** | Visual behaviour tree graph editor |
| `FishMMO Dashboard → Core → Validate → Validate Network Timing` | Confirms every scene agrees on tick rate |

### How an NPC chooses an ability

Ability selection has two questions, asked in order.

**What can this ability do?** `AIAbilityClassifier` walks the ability template's five ECA event
lists, follows each event's conditions-met and conditions-not-met action lists, and turns the action
types it finds into `AIAbilityIntent` flags:

| ECA action | Intent |
|---|---|
| `ApplyDamageAction` | `Damage` |
| `ApplyHealAction` | `Heal` |
| `ApplyReviveAction` | `Revive` |
| `ApplyTauntAction`, `ApplyThreatAction` | `Threat` |
| `InterruptAction`, `KnockbackHitAction` | `Control` |
| `ApplyDispelAction` | `Dispel`, plus `Buff` or `Debuff` by direction |
| `ApplyBuffAction` | depends on the buff template (below) |
| `PetAbilityTemplate` | `Summon` |

Buffs carry no "harmful" flag, so direction is inferred: a state flag `CharacterIncapacitation`
recognises is `Control`; the **sum** of the attribute modifiers gives `Buff` or `Debuff`; the sum of
the resource ticks gives `Heal` or `Damage`. The sum rather than the count, so a plate-armour buff
with a small speed penalty is still a buff. This inference is the one place classification can be
wrong, and `AbilityTemplate.IntentOverride` is the fix when it is — it replaces the derived value
outright. Run `FishMMO Dashboard → Core → Validate → Audit Ability Intents` to see what the AI makes of every ability in
the project.

An ability with no recognisable actions classifies as `None` and stays usable, so content that
predates classification keeps working rather than silently disarming the NPC that knows it.

**How much does this archetype want it?** `AICombatPersonality` carries a weight per intent —
`DamageWeight`, `HealWeight`, `ControlWeight`, `DebuffWeight`, `BuffWeight`, `ThreatWeight` — which
multiplies into the ability's score alongside the existing delivery weights (melee / ranged / AOE /
support). Delivery and purpose are orthogonal and both apply: a crowd controller wants ranged
delivery *and* controlling purpose. An ability carrying several intents takes the strongest matching
weight, not the product, so a compound ability cannot out-score a specialised one on flag count.

The two specialised archetypes use the same classification rather than a list:

- **Healer** — heals are abilities classified `Heal`. Everything else falls through to the damage
  rotation, and the damage rotation excludes anything purely supportive.
- **Defender** — taunts are abilities classified `Threat`, used ahead of anything the scoring picker
  would otherwise choose.

Both still expose their old template-ID list (`HealAbilityTemplateIDs`, `TauntAbilityTemplateIDs`)
as an **override**, for an ability that acts through some route the classifier cannot see. Leave
them empty in the normal case.

Finally, `BaseAttackingState.IsEnemyAbility` keeps the attack rotation honest: an ability that is
purely supportive and aimed at another character is excluded, so an NPC no longer heals the player
it is fighting. A self-cast shield stays in — the NPC aims it at itself — and so does a drain that
damages and heals, because the damage is the point.

### Asset layout

```
Assets/FishMMO/Modules/NPCs/Templates/AI/
├── Archetypes/        # AIArchetypeTemplate — the asset to assign to a prefab
├── Personalities/     # AICombatPersonality
├── States/
│   ├── Attack/        # BaseAttackingState and subclasses
│   ├── Combat/        # Orbit, flank, flee — combat positioning sub-states
│   ├── Movement/      # Idle, wander, patrol, return home
│   └── Pet/           # Pet follow states
├── Rotations/         # AIAbilityRotation
├── Conditions/        # AIAbilityCondition
├── BehaviorTrees/     # AIBehaviorTree
├── BehaviorNodes/     # AIBehaviorNode
├── Boss/              # BossScript
├── Aim/               # AIAimProfile
└── LOD/               # AILodSettings
```

### Shipped archetypes

**Enemy** — Melee, Brute, Pathetic Critter, Raging Beast, Archer, Caster, Crowd Controller, Healer, Defender, Rogue.
**Pet** — Melee, Archer, Caster, Healer, Defender, Rogue.
**Town** — Town Guard (guards and patrols, see *Town watch*); Civilian - Townsfolk (merchants, bankers, townsfolk: flee when hit).

### Combat sub-states and `KeepsCombatTarget`

A state entered mid-fight for positioning (orbit, flank, flee) must have `KeepsCombatTarget` enabled. The attacking state's exit (`AttackingStateLogic.ExitCore`) clears the combat target and interrupts the cast, which is correct on a disengage and catastrophic on a manoeuvre — the sub-state is handed a null target and bails straight to idle, silently ending the fight. `Validate` reports any variety or retreat state missing the flag.

## Operational Checks

| Check | How to Verify |
|---|---|
| Brain is ticking | `AIController.EffectiveAiTickRate` reports the resolved rate; at 30 Hz network tick and 8 Hz requested it is 7.5, at 20 Hz 6.67 |
| Archetype applied | `AIController.InitialState` and the other state properties resolve to the archetype's assets; a prefab with no archetype is reported by `Audit NPC Prefabs` and by the `EveryNPCPrefab_HasAnArchetypeInTheBrainCatalogue` EditMode test |
| NPC can fight | `FishMMO Dashboard → Core → Validate → Audit NPC Prefabs` reports no problems |
| Archetypes valid | `FishMMO Dashboard → Core → Validate → Validate Archetypes` reports all valid |
| LOD engaged | Move a player away from an NPC; its update rate should drop through Nearby, Far and Dormant |
| Threat dispatch | Damage an NPC and confirm only that NPC's threat table changes |
| Ability intents | `FishMMO Dashboard → Core → Validate → Audit Ability Intents` reads each ability the way it was authored |
| Taunt | Attach `ApplyTauntAction` to an ability's on-hit event; confirm the target switches to the taunter and stays |
| Leash evade | Drag an NPC past its leash and hit, debuff and knock it back on the way home: "Evade" over it on the attacker's screen; no health change, no debuff lands, no displacement; it arrives home healed and attackable |
| Calm stroll home | Damage an NPC, let the fight end without a leash, and watch it pick the return state as a calm movement: it walks home without healing |
| Boss phase hand-over | Push a boss through a phase that overrides its attacking state: it fights on with the phase's state at once, against the same target |
| Multi-attacker spacing | Pull three or more melee NPCs onto one target; they should form a ring, not a scrum |
| Pet follow | Run a player through doorways and around props; the pet should keep up without wedging |
| Pet stance | Passive never engages, Defensive answers an attack on the owner, Aggressive hunts |
| Stuck recovery | Wedge an NPC against geometry; it should repath, then warp free after `StuckWarpTimeout` |
| Pack alert | Pull one member of a pack spawner's pack: the rest engage the same player; a member walking home from a leash does not |
| Pack lifecycle | `NPCPackTests`: members leave on death, despawn and destroy; the last one out releases the pack; a respawn rejoins, a wipe founds a new pack; packs tick only on AI ticks and only at Active/Nearby |
| Boss adds | Push a boss through a phase that spawns adds: they appear in the boss's instance, fight its target, and their corpses pool |
| Boss adds on a leash | Pull a boss into a phase with adds, kill one, then run past its `MaxLeashRange`: the live adds despawn as it resets; the dead add's corpse and any spawner packmate stay |
| Boss add cap | Leave a boss's timed summon running with its adds alive: no more than `MaxLiveAdds` of its adds stand at once; killing one lets the next interval replace it |
| Off-mesh recovery | Spawn an NPC away from any NavMesh; it re-seats within a second, or warns once naming the position |
| Movement in use | The scene server log says once at start-up which NPC movement runs (`NpcNavigation`); the AI cost line's "movement" figure is the batched system's tick, with bodies stepped and moved |
| Batched movement | `NpcMovementSystemTests` on an in-memory NavMesh: pending until searched, walks and arrives, partial path to the near edge, link surfaced and continued, parked agents not stepped, a warm tick allocates nothing |
| Attack pacing | `AttackCooldown` should elapse in wall-clock seconds, not brain ticks — `StateDeltaTime`, not `LastAiDeltaTime` |
| Kiting terminates | Chase a caster on foot; it backs away for `KiteBudgetSeconds`, then stands and fights for `KiteRecoverySeconds` |
| Reach on static abilities | An NPC whose only ability does not travel should close and strike, not stand at its archetype's preferred distance |
| Behaviour tree cycle safety | Connect a node to its own ancestor in the editor; the connection is refused |

## States as data

Every NPC's AI state runs on the Core ECS: the per-NPC state lives in table rows, and each state's per-think logic is a
loop over the rows in that state. The `BaseAIState` assets are still the tuning, unchanged on disk; what moved is where
the per-NPC data lives and how the logic is found.

### Layout: archetype blocks in one pool

- **Block tables.** Core's `TableStorage.TryCreateBlockTable` makes a table that is a list of fixed-size blocks taken on
  demand from one shared `BlockPool` carved from the world's arena at install (`ModuleBuilder.ReserveBlockPool`), and
  gives its last block back the moment it empties. A table with no rows costs no arena memory. Rows, moves (a move
  copies the components both tables hold), locations and the command buffer work as for a fixed table; a full pool
  refuses the row and counts it (`BlockPool.RefusedBlocks`, `TableStorage.RefusedRows`), it never grows. Read a block
  table block by block: `table.BlockCount`, `table.EntitiesIn(b)`, `table.Column<T>(b)`; the whole-table
  `Column<T>()`/`Entities` are for fixed tables only. Slot parking keeps its fixed tables.
- **Brain tables** (`Lod/AiLodState.cs`, `BrainTables`, `BrainTableSet`): one block table per tier (`TierActive`,
  `TierNearby`, `TierFar`, `TierDormant`) times state kind (`BrainStateTags`, one tag per `AIStateKind`) = 48 tables,
  all over the pool `npcs.server.brains`: 32 KiB blocks of about 120 rows, sized for 40,000 brains plus one part-filled
  block per table (about 12 MB). `BrainTableSet.TableFor(tier, kind)`, `TierTables(tier)`, `KindTables(kind)`,
  `TierOf(table)`, `KindOf(table)` are array reads.
- **Components** (every one blittable, `Lod/BrainComponents.cs` and `StateMachine/BrainStateComponents.cs`):
  `BrainRef` (the brain's index: how a system reaches the managed `AIController` and, through it, the asset, character,
  navigator, group, ward and boss state), `BrainPosition`, `BrainLod`, `BrainLodBands`, `BrainCadence`, `BrainBody`,
  `BrainState` (kind, variant, settings index, entry tick, update clock), `BrainTimers` (sub-state, attack cooldown,
  flank, orbit angle, unreachable target, pet stuck, ally and support scans, leash, sweep, shelter, behaviour tree,
  repath, LOD look, rotation index, threat-decay clock), `BrainBudgets` (kite and retreat allowances),
  `BrainMovement` (home, waypoint, last destination, stuck timer and attempts, partial-path verdict), `BrainTargeting`
  (a mirror of the target's id and whether a target and look target are set; the managed `Target` transform stays the
  truth), `BrainThink` (this tick's think: due, delta, done, faulted, behaviour tree verdict, ran).
- **The façade.** `AIController.Data.cs` keeps the old API: `SubStateTimer`, `OrbitAngle`, `AttackCooldownTimer`,
  `Retreat`, `Kite`... are `ref` properties into the brain's row, `Home`, `RequestedDestination`,
  `CurrentWaypointIndex`, `LookTarget` and `WasAttackingLastTick` properties over it. A brain with no row keeps the same
  structs in detached copies, which the host copies into a new row and back out of a released one. Left where they
  were, because they are managed or shared: the threat table and its re-evaluation timer (`AggressionState`), the NPC's
  seeded stream (`NPC.RNG`, also used by abilities), the swim, climb, ward and charm fields of the partials (body-step
  state), and the target transform, abilities, group, ward and boss state.

### Transitions

`ChangeState` is applied **at once** and is re-entrant, as before: churn check, the evade cleared, `PendingState`
published, the outgoing state's Exit (by kind), the agent woken, the new asset made current and written to the row's
`BrainState` (kind, variant, settings index, entry tick) with its clock armed, the attacking extras (dismount, run
speed, `PickTarget`, pack alert, ward report), then Enter of whatever state is current (by kind). So every caller,
inside a think or not (pets, mercenaries, `OnThreatReceived`, alarms, pack alerts, taunts, behaviour tree nodes), reads
the new state immediately, and an Exit or Enter that chains another transition behaves as it always did.

Only the row's **table** lags: the change owes a move (`AIBrainHost.NoteStateChanged`, deduplicated by
`BrainState.MovePending`) that the host makes at its flush points: before the walk, after the prelude, after each
phase and after the tick (`FlushStateMoves`). A row whose state changed and changed back is not moved. Nothing reads a
state from its table: `BrainState.Kind` (`AIController.CurrentStateKind`) is the truth. Because no table changes shape
inside a phase, a phase's loop and every reference into a row stay valid while it runs; never keep a `ref` into a row
across a host tick. A move the pool cannot take a block for leaves the row in its old table (logged once); the brain
still behaves the same, since everything dispatches on `BrainState.Kind`. A tier change keeps the state kind (the LOD
pass moves the row to `TableFor(newTier, kind)`).

### System order (one network tick, `AIBrainHost.OnTick`)

1. Pending rows made, owed state moves flushed, the LOD pass's tier changes applied (`ApplyTierChanges`), the pass fed.
2. **The walk** (`WalkTiers`), tier by tier, block by block: each row's body steps unless it rests with its agent parked
   (`StepBodyOnTick`, which hands its inputs to `NpcMovementSystem`), and its think is marked in `BrainThink`
   (`BrainSchedule.Plan`: cadence, stagger, tier).
3. **The think, as systems** (`RunThinkPhases`), each over the due rows of the awake tiers' tables whose tier runs it
   (`AIThinkPipeline.Runs` on `BrainThink.Tier`, the brain's tier as its prelude recorded it, which is the table's for
   every brain that was running when its row last moved), with a flush after each:
   prelude (`BeginThinkOnTick`: AI tick count, retreat budget, charm, Far disengage, repath throttle) →
   separation (A, N) → enemy sweep (A) → leash (A, N, F) → ward pursuit (A, N) → shelter (A, N) →
   behaviour tree (A) → boss phases and mechanics (A) → **state update** (A, N, F; kind by kind over each kind's own
   tables, `AIThinkPipeline.StateOrder`; skipped when the tree handled the think) → aggression decay (A, N).
4. Owed moves flushed; `NpcMovementSystem.Tick`; the town watch; the packs.

Differences from before, by design: one phase runs for every due brain before the next phase (it was one brain's whole
pipeline before the next brain), and every body steps before any brain thinks. A brain's own phases keep their order.
A brain that stops running mid-think (killed, despawned, quarantined by an earlier phase) skips the rest of its think;
a throw in a phase ends that brain's think for the tick and goes to its fault log, as a throw inside its pipeline did.
A brain without a row runs the same prelude and phases by itself (`AIController.RunPipeline`).

### Ported states and the adapter

Ported (`AIStateDispatch.IsPorted`): **Idle, Wander, Patrol, ReturnHome, Retreat, Orbit, GetBehind, SeekShelter**.
Each is a static class in `StateMachine/Movement/` (`IdleStateLogic`...) with `Enter`, `Exit`, `Update` over the
controller and its asset, plus pure decisions over plain values (`WanderStateLogic.Decide`, `PatrolStateLogic.Step`,
`RetreatStateLogic.MayRoll`, `OrbitStateLogic.NextAngle`...). Per-NPC scratch lives in the row, never on the asset.
The asset's own `Enter`/`Exit`/`UpdateState` forward to the same functions. Random picks (the calm movement state, a
variety state, a wander or random-home destination) draw from the NPC's own stream (`AIRandom`), not the shared
generator, so a run replays from its seeds.

**The attacking family** is ported too: kind `Attacking`, the flavour in `BrainState.Variant` (`AIAttackVariant`).
`StateMachine/Attacking/AttackingStateLogic` holds the shared fight in the order `BaseAttackingState.UpdateState` ran
it (pacing timer, pet leash, self-dead check, lost or dead target: re-sweep or `EndCombat`, the attack, the periodic
re-evaluation), and what were virtual overrides are switches on the variant at fixed points, each calling the flavour's
static functions:

| Variant | Enter / update | Target pick | Attack | Ability pick | Plan | Re-evaluation |
|---------|----------------|-------------|--------|--------------|------|---------------|
| Base, Melee, Ranged, Caster | shared | shared | shared | shared | shared | shared |
| Rogue (`RogueAttackLogic`) | arms `BrainTimers.Flank` | shared | flanks first (rear arc, partial path = give up) | shared | shared | burns the flank budget first |
| Defender (`DefenderAttackLogic`) | shared | shared | shared | leads with a taunt | body-blocks on close/hold | shared |
| TownGuard (`DefenderAttackLogic`) | shared | shared | shared | taunt only against a creature fighting someone else | blocks for the victim | shared |
| Healer (`HealerAttackLogic`) | scan clock (`BrainTimers.AllyScan`) on every update | shared | panic, then heal, then shared | damage only | shared | shared |
| TownsfolkFlee (`TownsfolkFleeLogic`) | its own (run to a guard, calm, go home) | the nearest threat | – | – | – | – |

The townsperson never sweeps (`AttackingStateLogic.SweepsForEnemies`, applied by `BaseAttackingState.SweepForEnemies`).
Nothing per NPC is on an asset: the defender's taunt filter and the healer's damage and heal filters are static
delegates built once, given the asset's override ID list for the length of one pick; the healer's ally-scan buffer is
static and grown, filled and read within one call. The exact types (`BaseAttackingState` and the eight subclasses here)
resolve to `Attacking`; a subclass of one of them declaring a built-in variant is `Custom` (adapter, so its overrides
run); a type declaring a module's variant is `Attacking` with that variant. The brain's target pick on entry goes
through `AIStateDispatch.PickTarget` (kind and variant), not the asset's virtual.

**Variant hooks for modules.** A module adds an attacking flavour by declaring a variant above `TownsfolkFlee` (below
`AIStateDispatch.VariantSlots`) on its asset (`StateKind` stays `Attacking`) and registering
`AIStateDispatch.Register(AIStateKind.Attacking, hooks, variant)` when it installs: `Enter`, `Exit`, `Update`, and
optionally `PickTarget` (`AIStatePickTargetHook`; without it the asset's own `PickTarget` runs). The attacking kind
cannot be registered whole, nor a built-in variant. Hooks may call the shared pieces: `AttackingStateLogic.Enter/Exit/
Update/PickTarget` with the module's variant run the base flavour; `EnterCore`, `ExitCore`, `UpdateCore`, `EndCombat`,
`TryAttackCore`, `ActivateAbility`, `GiveUpTarget`, `RetreatFromTarget` are public. Until its module registers, a
module variant runs through the adapter (`AIStateDispatch.AttackingVariantOnAdapter`).

Not yet ported, run by the **adapter** (`AIStateDispatch.AdapterEnter/AdapterExit/AdapterUpdate`, which call the
asset's virtual methods): a module's attacking variant whose module has not registered it, `PetIdle` (Pets) until its
module registers it, and `Custom` (any other state, and any subclass of a ported state, so its overrides still run).

**Module states** are registered by their module's server half when the server world installs, so nothing here
names them: `PetsServerModule` (Pets) registers `PetIdleStateLogic` for the whole `PetIdle` kind and the
`PetAttacking` variant as the attacking family's own logic (a pet's attacking state is tuning only);
`WildlifeServerModule` (Wildlife) registers `WildlifeFleeStateLogic` for the `WildlifeFlee` variant (prey's attacking
and retreat state: it runs, never fights), with its own target pick. Their assets keep their `StateKind`/`StateVariant`
and forward to the same static logic, so a brain that runs before the install behaves the same. A boss phase's
attacking override, a behaviour tree's transition node and every outside caller (pets, mercenaries, staff simulation,
alarms, packs) go through `ChangeState`, which resolves whatever asset it is handed through `AIStateRegistry`, so an
override runs by its own kind and variant. The town watch's pursuit clocks are `BrainTimers.WardPursuit` and
`WardLostSight`.

### How to port a state (the recipe for the attacking and module states)

1. Write `XStateLogic` (static) beside the others: `Enter`, `Exit`, `Update(AIController, XState settings, float dt)`,
   moving the asset's logic in unchanged, and lift every decision into a pure function over plain values (progress,
   timers, distances, rolls). Per-NPC scratch goes into a brain component (`BrainTimers` or a new blittable component
   added to `BrainTables.Base`), never onto the asset; a field on the asset (a cache, a scratch list) is shared by every
   NPC using it.
2. Make the asset's `Enter`/`Exit`/`UpdateState` forward to it, as `IdleState` does.
3. Route the kind in `AIStateDispatch` (the three switches) and `IsPorted`, and give the exact types their kind in
   `AIStateRegistry.ResolveKind` (for the attacking family: kind `Attacking`, the type's `StateVariant`, and dispatch on
   the variant). A module state outside this assembly (Pets, Wildlife) keeps its `StateKind`/`StateVariant` overrides
   and registers its static functions when its module installs: `AIStateDispatch.Register(kind, hooks)` for the whole
   kind or `Register(kind, hooks, variant)` for one variant (delegates made once; a variant's hooks win over its
   kind's, and either wins over the adapter). Nothing here references the module.
4. Random draws through `AIRandom` or `controller.NpcRNG`; no allocation on the update path.
5. Tests: the pure decisions (as `AIStatesAsDataTests`), and a source pin rewritten as a behavioural test wherever the
   port moves pinned text (list each).
6. When no kind is left on the adapter, delete `AdapterEnter`/`AdapterExit`/`AdapterUpdate`, make
   `BaseAIState.Enter`/`Exit`/`UpdateState` non-abstract forwarding shims (or remove them once nothing calls them), and
   drop `AIStateKind.Custom` handling from the state order.

## Flow Diagram

### Tick pipeline

```mermaid
flowchart TD
    Tick[TimeManager.OnTick 30 Hz] --> Flush[Pending rows, owed state moves,<br/>LOD tier changes, pass feed]
    Flush --> Walk[Walk tier tables block by block]
    Walk --> Body[Body: RecoverIfOffMesh, StepAgent inputs,<br/>swim, FaceLookTarget, aim]
    Walk --> Due[Mark BrainThink due by cadence and tier]
    Due --> Pre[Prelude: AI tick, retreat budget, charm,<br/>Far disengage, repath throttle]
    Pre --> Phases[Phases over due rows, flush between:<br/>separation, sweep, leash, ward, shelter,<br/>tree, boss, state update by kind, aggression]
    Phases --> Move[NpcMovementSystem.Tick<br/>paths, steer job, MoveLocations, ground rays, transform job]
    Move --> Packs[Town watch, then each pack on its AI tick]
```

### Combat decision

```
AttackingStateLogic.Update (by variant; UpdateCore is the shared order)
│
├─ 1. Tick attack pacing timer
├─ 2. Pet leash check (Home tracks the owner)
├─ 3. Target lost or dead?  → sweep for a new one, else EndCombat
├─ 4. TryAttack (Rogue: flank first; Healer: panic, heal, then this)
│      ├─ Activation in progress? → hold and auto-release charged abilities
│      ├─ Roll for a movement-variety manoeuvre
│      ├─ PickAbility (rotation → personality-weighted scorer; Defender: taunt first; Healer: no heals)
│      ├─ BuildContext (distance, reach, fitted spacing, health,
│      │                personality, was-attacking, kite exhausted)
│      ├─ AICombatDecision.Plan → intent
│      ├─ Charge the kite budget, set agent speed
│      └─ ExecutePlan (Defender, TownGuard: hold the line first)
│           ├─ Flee              → RetreatState
│           ├─ EmergencyRetreat  → interrupt, break away
│           ├─ BackAway          → retreat, optionally firing on the way out
│           ├─ Attack            → stop and activate
│           ├─ CloseDistance     → move to a claimed combat slot
│           └─ HoldPosition      → stand and wait
└─ 5. ReevaluateTarget (threat lead, or rampage re-roll; Rogue: flank budget first)
```

### Movement outcome

```
TryMoveTo(destination)
│
├─ Agent unusable      → Failed
├─ Repath throttled    → Throttled
├─ NavMesh sample fails (widening retries) → Failed
├─ Path is partial     → Partial   (destination unreachable; do NOT treat stopping as arriving)
└─ Path is complete    → Complete

GetMovementProgress(dt)
│
├─ Stopped / no path            → Idle
├─ Path pending                 → Computing
├─ Complete path within tolerance → Arrived
├─ Wants to move but is not,
│  or stranded on a partial path → Stuck (after StuckTimeout)
└─ otherwise                    → Moving
```

## Project Structure

```
AI/                                # Server/Implementation/World/SceneServer/AI
├── AISystem.cs                    # Scene server behaviour: runs the host
├── AIBrainHost.cs                 # Attaches, ticks and resets brains per NetworkManager
├── AIBrainHost.States.cs          # The tier walk, the think phases as systems, the state-move flush
├── AIBrainCatalogue.cs            # NPC prefab -> archetype / boss script
├── AIController.cs                # Brain: tick pipeline, state machine, LOD, threat wiring, INPCBrain
├── AIController.Movement.cs       # Destination requests, arrival, stuck detection and recovery
├── AIController.Data.cs           # The façade over the brain's row: timers, budgets, movement intent, state data
├── StateMachine/                  # States as data
│   ├── AIStateKind.cs             # AIStateKind, AIAttackVariant
│   ├── BrainStateComponents.cs    # BrainState, BrainTimers, BrainBudgets, BrainMovement, BrainTargeting, BrainThink, state tags
│   ├── AIStateRegistry.cs         # State asset -> settings index, kind, variant
│   ├── AIStateDispatch.cs         # Enter/Exit/Update by kind; the adapter for unported kinds
│   ├── AIThinkPipeline.cs         # Phases, their order, which tiers run them
│   ├── AIStateTransitions.cs      # Pure transition rules; AIRandom (the NPC's own picks)
│   ├── Movement/                  # Idle, Wander, Patrol, ReturnHome, Retreat, Orbit, GetBehind, SeekShelter logic
│   └── Attacking/                 # AttackingStateLogic (the shared fight, the variant switches), Rogue/Defender/Healer
│                                  # AttackLogic, TownsfolkFleeLogic
├── AIController.Ward.cs           # The town watch as one NPC takes part: ward, alarm, rescue notice, pursuit, patrol riding
├── AIController.Formation.cs      # A patrol rider's formation: join/leave, follower test, a new leader resuming the loop
├── AIController.Raid.cs           # Raid orders: march, hold, retreat, flee, captive; the funnel, chase rule and LOD floor
├── Raid/                          # RaidOrder + RaidOrderRules (pure), RaidRoute (route building), RaidStates (the run-time states)
├── Ward/                          # TownWatch (per host), TownWard, WantedList, TownWatchRules (pure), TownWatchHarmRelation
├── Navigation/                    # How NPCs move across the NavMesh
│   ├── NpcMovementSystem.cs       # Batched movement on the low-level NavMesh API: slots, path searches, the tick pipeline
│   ├── NpcMovementJobs.cs         # Burst jobs: steering, move batch packing, ground rays, settling, transform writes
│   ├── NpcSteering.cs             # Pure rules: funnel corners, steering, acceleration, heading, link entry
│   ├── NpcAgentData.cs            # Per-agent state, tick input and output structs
│   ├── NpcAgentSlots.cs           # Stable handles over densely packed agent slots
│   ├── NpcPathBudget.cs           # Per-tick node budget shared by sliced path searches
│   ├── NpcNavigation.cs           # Which movement runs (batched or the NavMeshAgent fallback), from configuration
│   ├── NavWorldNavigator.cs       # INpcNavigator over a movement-system slot; reads the agent's settings, switches it off
│   ├── NavMeshAgentNavigator.cs   # INpcNavigator over the NavMeshAgent (fallback): the only code that drives one
│   └── NpcGround.cs               # The ground under a NavMesh point (warps and spawns; the batched rays use its rule)
├── AIArchetypeTemplate.cs         # One asset = one complete brain, plus Validate()
├── AICombatPersonality.cs         # Styles, ability weights, flee threshold, targeting mode
├── AITargetingMode.cs
├── AIAbilityRotation.cs           # Condition-driven ability selection
├── AILodSettings.cs               # Distance tiers and per-tier tick intervals
├── Lod/                           # Brain tier tables: components, AiLodState, AiLodSystem (the pass), BrainSchedule (the walk's rules)
├── AIShelterSettings.cs           # Whether, and in what weather, an archetype's NPCs seek cover
├── AggressionController.cs        # Threat table, tick-advanced clock, target scoring
├── AggressionState.cs             # Per-NPC threat state; reports every hit for combat entry
├── AggressionDispatcher.cs        # One global subscription; O(1) damage routing, reverse index for heal/kill
├── AggressionEntry.cs
├── AgentAvoidancePriority.cs
├── PackTactic.cs
├── AIUtility.cs
├── Aim/                           # AIAimProfile / AIAimSolver: where on a target an NPC aims, and how well
├── Combat/
│   ├── AIAbilityClassifier.cs     # Derives what an ability does from its ECA actions
│   ├── AIAbilityReach.cs          # How far an ability really hits from; Range is 0 for anything static
│   ├── AIBodyGrid.cs              # Per-scene grid of NPC bodies that separation reads instead of an overlap
│   ├── AICombatDecision.cs        # The shared, Unity-free combat decision, plus ResolveSpacing
│   ├── AICombatIntent.cs
│   ├── AICombatSlots.cs           # Ring slotting so attackers do not converge on one point
│   ├── AIKiteBudget.cs            # Per-NPC kiting allowance and recovery hold
│   ├── AIMovementResult.cs
│   ├── AIRetreatBudget.cs / AIRetreatDecision.cs  # When a retreating NPC keeps running, turns to fight or disengages
│   ├── AISeparation.cs            # Scene-scoped body separation, in place of crowd avoidance
│   ├── AIStateClock.cs            # Per-state update scheduling and the interval each update covers
│   └── AITargetSelection.cs       # Random / weakest / nearest picking, and target validity
├── States/
│   ├── BaseAttackingState.cs      # The one attacking state; archetypes are its tuning
│   ├── MeleeAttackingState.cs     # Preset
│   ├── RangedAttackingState.cs    # Preset
│   ├── CasterAttackingState.cs    # Preset
│   ├── PetAttackingState.cs       # Preset
│   ├── HealerAttackingState.cs    # Scans for injured allies
│   ├── DefenderAttackingState.cs  # Taunts and body-blocks
│   ├── TownGuardAttackingState.cs # Defender that leads with Provoke against a creature chasing someone else
│   ├── TownsfolkFleeState.cs      # A hit townsperson runs to a guard, then walks home
│   ├── RogueAttackingState.cs     # Opens from the target's rear arc
│   ├── PetIdleState.cs            # Pet follow, stance engagement, stuck escape
│   ├── IdleState.cs / WanderState.cs / PatrolState.cs / ReturnHomeState.cs
│   ├── OrbitState.cs / GetBehindState.cs / RetreatState.cs
│   └── SeekShelterState.cs        # Walks to cover and waits out the weather
├── Conditions/                    # AIAbilityCondition subclasses
├── BehaviorTree/                  # Tree, nodes, composites, decorators
├── Boss/                          # Phases and timed mechanics
└── Group/                         # NPCGroup (runtime packs), NPCPackSettings (authored), roles, members; PatrolFormation(+Rules)
```

### Related

- Shared seam: `Shared/Core/Entity/NPC/INPCBrain.cs`; `NPC.OnServerSpawned` / `OnServerDespawned`; `Pet.OnPetOwnerChanged`
- Evade gate (shared, asked by damage, debuff and knockback): `Shared/Implementation/Entity/CharacterEvade.cs`
- Server interfaces: `Server/Core/World/SceneServer/AI/` (`IAIController` and parts)
- ECA actions (shared shells over `INPCBrain`): `Shared/.../ECA/Actions/Character/ApplyTauntAction.cs`, `ApplyThreatAction.cs`
- Ability intent flags (shared, ability data): `Shared/.../Prediction/Ability/Template/AIAbilityIntent.cs`
- Spawners (prepare brains before spawning): `Server/Implementation/World/SceneServer/Spawner/`
- Editor tooling: `Shared/Implementation/Tools/Extensions/Unity/Editor/AI/`
- Tests: `Assets/FishMMO/Tests/UnitTests/AI/`

## License

This project is subject to the FishMMO project license.
