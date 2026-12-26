# Character Prediction System

**Short description:** Unified character prediction pipeline that discovers, sorts, and drives all `IPredictableController` subsystems through one predicted Nucleus system on the character: its input as Predict members, its results as Validate members.

## Table of Contents

- [Overview](#overview)
- [Supported Platforms](#supported-platforms)
- [Features / Capabilities / Security Features](#features--capabilities--security-features)
- [Prerequisites](#prerequisites)
- [Installation / Build](#installation--build)
- [Quick Start Guides](#quick-start-guides)
- [Configuration](#configuration)
- [Usage Examples](#usage-examples)
- [Lag compensation](#lag-compensation)
- [Observer synchronisation](#observer-synchronisation)
- [Operational Checks](#operational-checks)
- [System Architecture (Mermaid)](#system-architecture-mermaid)
- [Flow Diagram](#flow-diagram)
- [Project Structure](#project-structure)
- [License](#license)
## Detailed File-Level Topology

## Overview

`CharacterPredictionController` is the single entry point for the character's whole prediction pipeline: one predicted system whose fixed update runs every part in a fixed order, so the parts never step separately. On `Awake()` it discovers all `IPredictableController` components on the same `GameObject`, sorts them by `Order`, and drives them through a unified tick cycle: `PopulateInput` → `Replicate` → `CreateReconcile` → `Reconcile`.

Subsystems (movement, buffs, cooldowns, equipment, attributes, abilities) implement `IPredictableController` and declare an `Order` value to control execution sequence. They hold no networked members for prediction themselves — all prediction traffic flows through the shared `CharacterReplicateData` and `CharacterReconcileData` structs, carried one field per member by `CharacterReplicateDataComponent` (Predict) and the reconcile components (Validate), so a member that does not change costs nothing to send.

## Supported Platforms

| Platform | Status | Notes |
|----------|--------|-------|
| Windows  | ✅ Supported | Primary development platform |
| Linux    | ✅ Supported | Server and client builds |
| WebGL    | ✅ Supported | Via Unity WebGL export |

Built with **Unity 6.7 (6000.7.1f1)** using **IL2CPP** scripting backend.

## Features / Capabilities / Security Features

### Features

- **Single prediction entry point** — One predicted system per character, so every part steps, records and replays together
- **Automatic controller discovery** — `GetComponents<IPredictableController>()` on `Awake()` with `Order`-based sorting
- **Unified data structs** — `CharacterReplicateData` (input) and `CharacterReconcileData` (state) carry all subsystem data in one pipeline
- **Delta serialization** — Bitmask-based field compression on structs, index-delta compression on arrays (`CooldownReconcileEntry[]`, `BuffReconcileEntry[]`)
- **Reference-equality shortcut** — Cached reconcile snapshots skip delta comparison entirely when the array reference hasn't changed
- **Deterministic replay** — All controllers run against the same tick value (`input.GetTick()`), ensuring identical results during reconcile replay
- **Lag compensation** — Hits resolve against where the caster's client saw its peers, via a per-character position ring and a rewind scope. See [Lag compensation](#lag-compensation)
- **Loss-detecting delta chain** — A one-byte send sequence lets the reader reject a delta whose baseline it never received, instead of decoding it against the wrong one
- **Observer sync without state forwarding** — Observers do not simulate their peers. Position arrives via `NetworkTransform`, and resources, buffs, equipment and ability casts via dedicated broadcasts

### Registered Controllers

| Controller                       | Order | Responsibility                                      |
|----------------------------------|-------|-----------------------------------------------------|
| `KCCPlayer`                      | 80    | Movement input, motor simulation, camera state       |
| `BuffController`                 | 85    | Buff tick/expiry, reconcile buff snapshots           |
| `CooldownController`             | 90    | Cooldown expiry, reconcile cooldown snapshots        |
| `EquipmentController`            | 93    | Equipment state, attribute modifiers, reconcile equip|
| `CharacterAttributeController`   | 95    | Resource regeneration, reconcile resource state      |
| `AbilityController`              | 100   | Ability activation, spawning, RNG seed reconcile     |

### Security Features

- All prediction state is server-authoritative — clients cannot forge reconcile data
- Reconcile overwrites client state on mismatch, preventing prediction exploits
- Delta serializers guard against malformed packets with `MaxEntries` caps (4096; equipment 64), and every array read validates its count before allocating
- Each spawn payload is **length-framed**, so a defensive abort seeks to the end of its own block rather than desynchronising every `NetworkBehaviour` read after it — they all share one unframed buffer
- The client-supplied view offset is treated as a claim, not a fact: capped at `LagCompensationTick.MaximumCompensationTicks`, and clamped again by the recorded history window
- Observers are never sent owner-only state — no generator state, no full cooldown tables, no inventory internals. The boundary is the `IsOwner` check in `AbilityController.RegisterObservedAbility`

## Prerequisites

- **Unity 6.7 (6000.7.1f1)** (or compatible version)
- **Nucleus** (Assets/Nucleus) — Predict and Validate members, reconcile and replay
- **FishMMO Shared Core** — `IPredictableController` interface, `CharacterBehaviour` base class
- **KinematicCharacterController** — for `KinematicCharacterMotorState` in reconcile data

## Installation / Build

The prediction system is an integral part of the **FishMMO Unity project**. There is no separate installation step.

1. Clone or update the FishMMO repository.
2. Open the project in Unity 6.7 (6000.7.1f1).
3. The prediction system is located at `Assets/FishMMO/Shared/Implementation/Entity/Prediction/`.
4. Ensure all FishMMO dependencies (Nucleus, Shared Core) are present, and the Kinematic Character Controller is set up from your Asset Store download (root README).

## Quick Start Guides

### Adding a New Predictable Controller

1. Implement `IPredictableController` on your `CharacterBehaviour` or `NetworkBehaviour`:

```csharp
public class MyController : CharacterBehaviour, IMyInterface, IPredictableController
{
    public int Order => 50; // Choose order relative to other controllers

    public void PopulateInput(ref CharacterReplicateData input)
    {
        // Write owner input into the shared struct (owner-only)
    }

    public void OnReplicate(ref CharacterReplicateData input, ReplicateState state, Channel channel)
    {
        // Simulate one tick using input data (runs on client + server)
    }

    public void OnCreateReconcile(ref CharacterReconcileData reconcileData)
    {
        // Write authoritative state into shared reconcile struct (server-only)
    }

    public void OnReconcile(CharacterReconcileData rd, Channel channel)
    {
        // Restore state from server reconcile data (client-only on mismatch)
    }
}
```

2. Add the component to the character prefab alongside `CharacterPredictionController`.
3. Add any new fields to `CharacterReplicateData` and/or `CharacterReconcileData`.
4. Update the corresponding delta serializers if adding new fields.
5. If NPCs carry it, implement `IServerStepTimed` too (see [NPC server step timers](#npc-server-step-timers)), or every
   NPC with it is stepped every tick.

### Adding Fields to Replicate/Reconcile Structs

When a new subsystem needs to carry data through the prediction pipeline:

1. Add the field to `CharacterReplicateData` (for input) or `CharacterReconcileData` (for state).
2. Update the corresponding delta serializer (`CharacterReplicateDataDeltaSerializer` or `CharacterReconcileDataDeltaSerializer`) to include the new field in the bitmask.
3. For array fields, implement `WriteArrayDelta`/`ReadArrayDelta` methods (see `CooldownReconcileEntry` or `BuffReconcileEntry` for examples).

## Configuration

### CharacterPredictionController

`CharacterPredictionController` is a `NucleusBehaviour` and has no inspector-exposed fields. All configuration is implicit:

| Behaviour | Description |
|-----------|-------------|
| Controller discovery | `GetComponents<IPredictableController>()` on `Awake()` — all controllers on the same `GameObject` are automatically found |
| Execution order | Sorted by `IPredictableController.Order` ascending — lower values run first |
| Tick binding | The pre-tick runs on `NetworkLoopSteps.EarlyStateUpdate` (or from the server's player and NPC schedules), the step in the system's `OnEarlyFixedUpdate`, the record in `OnLateFixedUpdate` |
| Tick snapshots | `CurrentLocalTickSnapshot`, `CurrentReplicateTickSnapshot` and `PendingReplicateTickSnapshot` are published so consumers that run before this behaviour's own tick callback (ability objects, region triggers) do not observe the previous tick's value |
| Input authority | `HasInputAuthority` — an AI character answers "the server", everyone else "the owning client". Ownership alone cannot answer it: a monster is server-owned with no owning connection, while a pet is owned by the summoner's connection yet driven entirely by a server-side `AIController`. Decided by the character's type (`NPC`, which pets derive from), never by the presence of a brain component: the brain only exists on the server, so a component check would hand a pet's input to its owner's client. |
| Observer transport | `ApplyObserverTransportMode` silences the `NetworkTransform` only when prediction genuinely moves the character (a `KCCPlayer` is present) **and** state forwarding is on. An NPC runs the same pipeline but is moved by a NavMeshAgent, so its `MotorState` is default every tick and the transform is the only thing moving it. |
| NPC server step | An NPC on the server steps from one shared `ServerStepSchedule` (not its own subscriptions) and sleeps out of the tick whenever it has nothing due; see [NPC server step timers](#npc-server-step-timers) |

### NPC server step timers

The server steps an NPC itself (`SimulateOnServer`: its brain's input, every controller, the observer pushes); nobody
predicts it. Most NPCs most of the time have nothing for that step to do, seen or not, so it runs only when something is
due:

- **Quiet** means the brain asked for nothing (inert input), no cast is running or in flight, and the NPC is out of
  combat. Anything else steps it every tick.
- **Due** is reported by each controller through `IServerStepTimed.TicksUntilServerStepDue` (allocation-free):
  `BuffController` its next buff tick or expiry, a renewal observers must hear of, an unpushed change;
  `CooldownController` its earliest expiry; `CharacterAttributeController` its next regeneration pulse while a
  resource would move, a resource changed since its last sample, and the observer pushes still owed (a rate-limited
  change, the settling confirmation, the interest scan while an observer may hold old values, an unsent attribute
  sheet). The ability controller is covered by the quiet test. Any other controller on an NPC keeps it awake.
- A quiet NPC with nothing due this tick skips the controllers; with two or more ticks to spare it sleeps on the
  schedule's Core `TimerWheel` until its due tick or its periodic look (once a second, on its own phase), whichever is
  sooner. The look is the safety net for a change that did not wake it.
- **Wakes**: entering combat (`CharacterDamageController`), a brain's cast request or interrupt (`AbilityController`),
  a buff landing, renewing or leaving, a cooldown added, any resource or attribute change (the controllers are bound to
  the NPC's `IServerStepWaker` while it is on the schedule), and an observer arriving.
- After a gap the controllers hear `OnServerStepResumed` before they run: regeneration moves its schedule past the
  pulses it slept through at full (each would have changed nothing), so it does not catch up one pulse per tick.
  `NpcRegenerationScheduleTests` and `BuffServerStepDueTests` compare the scheduled result with a step every tick.

Players never take this path: their predicted replicate runs every tick as before.

### CharacterReplicateData

Unified per-tick input struct. Contains only input, not state.

| Field              | Type         | Subsystem | Description                                      |
|--------------------|--------------|-----------|--------------------------------------------------|
| `MoveAxisForward`  | `float`      | KCC       | Forward movement axis (W/S)                      |
| `MoveAxisRight`    | `float`      | KCC       | Right movement axis (A/D)                        |
| `MoveFlags`        | `int`        | KCC       | Bitmask: Jump, Crouch, Sprint (`KCCMoveFlags`)   |
| `AimDirection`     | `Vector3`    | KCC       | Unit aim vector, **already quantised** (see below) |
| `ViewOffsetTicks`  | `byte`       | Lag comp  | Whole ticks this client was rendering its peers behind server-present |
| `ViewOffsetFraction`| `byte`      | Lag comp  | Sub-tick remainder of that offset, in 1/256ths of a tick |
| `ViewTickOffset`   | `ushort`     | Lag comp  | The exact server tick this client was DRAWING its peers at, in the server's numbers (low 16 bits). Supersedes the two fields above when present |
| `ViewTickFraction` | `byte`       | Lag comp  | Sub-tick part of that drawn tick, 1..255; 0 means "no exact claim" |
| `HeadingOffset`    | `short`      | KCC       | Yaw from the aim's heading to the body's, in quarter degrees (see [Aim, body and launch line](#aim-body-and-launch-line)) |
| `ConvergenceDistance` | `byte`    | Ability   | **One-shot** (never carried onto a lost tick). Log-coded distance along the aim to the point under the crosshair; with the two below it states the launch line a projectile is simulated on. 0 = not given |
| `AimOriginRight` / `AimOriginUp` | `sbyte` | Ability | **One-shot.** Where the launch line starts beside the eye, centimetres across the aim (held to 1 m) |
| `HitClaimVictim`   | `int`        | Ability   | **One-shot.** A character the owner's own copy of one of its ability objects hit, as network object id + 1; 0 = none (see [Hit claims](#hit-claims)) |
| `HitClaimSpawnAge` / `HitClaimObject` | `ushort` / `byte` | Ability | **One-shot.** Which object: input ticks since its cast spawned it, and its index in the cast |
| `ActivationFlags`  | `int`        | Ability   | Bitmask: IsActualData, Interrupt, IsHeld, IsConsumable, IsMount |
| `QueuedAbilityID`  | `long`       | Ability   | Ability or consumable template ID to activate    |
| `EquipmentRequest` | `byte`       | Equipment | One packed equip/unequip request (`EquipmentReplicateInput`), 0 for "nothing asked" |
| `EquipmentIndex`   | `short`      | Equipment | The source index in the named container for an equip; ignored for an unequip |

Delta serialized with an 8-bit bitmask, and **all eight bits are allocated**
(`KCCPredictionDeltaSerializers`): bit 0 both move axes, bit 1 heading offset, bit 2 move flags,
bit 3 the rare fields, bit 4 aim direction, bit 5 activation flags, bit 6 queued ability, bit 7 the
view claim (both forms share it). The axes ride a single signed byte each (`MoveAxisCompression`),
written together when either changes, and the aim direction a packed `uint`
(`AimDirectionCompression`: 16 bits of yaw, 16 of pitch).

**Bit 3 opens a second flags byte** for the fields that are present on perhaps one tick in a
hundred: bit 0 the equipment request, bit 1 the launch line (`ConvergenceDistance` and the two origin
offsets, three bytes), bit 2 a hit claim. These are **one-shot**: the writer sets the bit when the
input HAS the field, never when it changed, and the reader zeroes every rare field whenever bit 3 is
clear. Absent means zero, never "as the previous input". An input that follows one carrying a rare
field therefore has to reach the reader even if nothing else changed (the writer forces it), or the
reader would keep the request and run it twice. `IsInertInput` refuses to treat an input carrying a
launch line or a claim as an idle repeat for the same reason. A new rare field takes a bit of the
second byte; a new persistent field would mean widening the first.

The full form, which opens every packet, writes the same rare byte where it used to write the three
equipment bytes unconditionally.

**`AimDirection` replaced a full `Quaternion CameraRotation`.** Nothing ever read the roll —
movement takes `rotation * Vector3.forward` to build its planar basis and the ability path takes
the same forward as its trace direction — so the quaternion carried a degree of freedom no
consumer used and that could not be represented exactly.

**Quantise on the producer, before predicting.** `KCCPlayer.PopulateInput` writes
`AimDirectionCompression.Quantize(...)` and `MoveAxisCompression.Quantize(...)` into the input
struct itself, not just onto the wire. This is input to a deterministic simulation, so the
producer must commit to the value the wire can carry — otherwise the owner predicts with one
direction while the server and observers simulate with the decoded one, and every cast diverges by
the quantisation error. `Encode`/`Decode` is a fixed point: the poles pin yaw to 0 and pitch uses
`Atan2` rather than `Asin`, which is numerically flat near ±1.

**The view claim is a client measurement the server cannot derive.** See
[Lag compensation](#lag-compensation).

#### Aim, body and launch line

The camera is never at the character's eye: behind and below it in third person, half a metre to
the side over the shoulder. Three things are derived from it each tick by the owner
(`KCCPlayer.ResolveOwnerAim`, `AimConvergence`), and each travels in the form the server can check:

| What | How it is derived | Used for |
|------|-------------------|----------|
| `AimDirection` | From the eye **at the start of the tick** (`KCCPlayer.TickAimOrigin`) to the point under the crosshair: the camera's ray is traced from level with the eye, and the point is never nearer than 2 m | The cast-time target trace and anything fired from the eye |
| `HeadingOffset` | The body faces and walks toward the same point, measured from where it is DRAWN and never nearer than 6 m; the offset is that heading less the aim's | The motor's movement basis and facing (`AimConvergence.MovementRotation`) |
| Launch line | The camera's own ray: it starts at the point of the ray level with the eye (the two origin offsets) and passes through the crosshair's point (`ConvergenceDistance` along the aim) | The line a projectile is **simulated** on (`AimConvergence.LaunchLine`) |

**The eye is the eye at the start of the tick, on every peer.** The owner knows no other when it
builds the input, and the aim only reaches the crosshair's point if the shot starts from the eye it
was converged from. `AbilityController` (Order 100) runs after the motor has moved, so it reads the
eye `KCCPlayer` (Order 80) recorded first thing.

**A projectile is simulated on the launch line and only DRAWN leaving the spawner.** The spawner
(a point on a hand, wand or staff) is where the visuals start, on each client, as that client draws
it; it plays no part in the simulation, which is what lets it follow a cast animation that no
server plays. On the line, a projectile follows the crosshair at every range, so a shot led ahead
of a moving target passes where the crosshair was put. `AbilityObject.ApplyCover` keeps cover
honest: if scenery blocks the way from the eye to where the visuals join the line, the projectile
starts at the eye heading for that point and ends on the cover. An NPC has no camera and sends no
launch line: its projectile flies from its eye along its aim, which its brain took from that eye.
A stationary object (speed 0) stays at the spawner as the simulation has it.

**The launch line is sent only on a tick that may spawn** (`AbilityController.PopulateConvergence`:
a cast starting this tick, one with a tick or less to run, or a held one). A wrong guess costs
accuracy, never agreement: both peers fall back to the eye and the aim.

**Equipment is input, and it rides here.** `EquipmentReplicateInput.TryPack` packs a request into
one byte — two bits of `EquipmentRequestKind`, two of `InventoryType` (Inventory or Bank only), four
of `ItemSlot` — and `EquipmentReplicateInput.TryUnpack` refuses anything that does not name a
defined kind, container and socket. Zero is "no request" by construction, because
`EquipmentRequestKind.None` is zero and occupies the low bits. `EquipmentController.PopulateInput`
carries at most **one request per tick**; a second waits for the next.

An equip used to travel as a reliable broadcast the server applied at whatever tick it landed on, so
the item's attribute bonuses reached the owner only through the following reconcile and the movement
between the two was replayed at the new speed — a +15% speed item equipped mid-stride was a visible
snap. Carried on the replicate, both peers apply the change on the same tick, the reconcile confirms
rather than corrects, and a stale reconcile is undone and re-applied by the replay like any other
predicted action. The owner records each predicted move (`PredictedMove`: tick, item id, the
container on the other side and the index in it) so a reconcile that does not yet include the change
can put the item back exactly where it came from rather than into "the first container with room",
which the replay could not then undo.

### CharacterReconcileData

Unified per-tick authoritative state struct.

| Field               | Type                              | Subsystem  | Description                                       |
|---------------------|-----------------------------------|------------|---------------------------------------------------|
| `MotorState`        | `KinematicCharacterMotorState`    | KCC        | Full motor state (position, velocity, grounding)  |
| `AbilityID`         | `long`                            | Ability    | Currently active ability ID                       |
| `RemainingTicks`    | `uint`                            | Ability    | Remaining activation ticks                        |
| `Seed`              | `int`                             | Ability    | Deterministic RNG seed output                     |
| `PackedFlagsAndSlot`| `int`                             | Ability    | Packed activation flags (16-bit) + consumable slot (16-bit) |
| `ResourceState`     | `CharacterAttributeResourceState` | Attribute  | Health/Mana/Stamina current + max values          |
| `Cooldowns`         | `CooldownReconcileEntry[]`        | Cooldown   | Active cooldown snapshots (index-delta, ref-eq shortcut)  |
| `Buffs`             | `BuffReconcileEntry[]`            | Buff       | Active buff snapshots (index-delta, ref-eq shortcut)      |
| `Equipment`         | `EquipmentReconcileEntry[]`       | Equipment  | Equipped item snapshots (`TemplateID`, `Slot`, `Seed`, `ItemID`) — bit 10 |
| `Attributes`        | `AttributeReconcileEntry[]`       | Attribute  | Non-resource attribute snapshots (`Value` + `ExternalModifier`), sorted by `TemplateID` — bit 9 |
| `RngS0`–`RngS3`     | `uint` × 4                        | Ability    | Full xoshiro128** RNG internal state — bit 8 |
| `ChargedHoldTicks`  | `uint`                            | Ability    | Ticks a charged ability has been held past full charge — bit 11 |
| `Exposure`          | `ExposureReconcileEntry[]`        | Weather    | Weather exposure levels (16-bit quantised), sorted by `TemplateID` — bit 12; null when the character has no exposure states |

Each field travels as its own member of the reconcile components (`CharacterReconcileDataComponent`,
`KinematicCharacterMotorStateComponent`, the parts' own components for their lists), so a field that did not change
costs nothing, and the engine compares each with the controller's prediction for the same tick. **When adding a
field, add its member and extend the component's `Write` and `Read` in lock-step.**

> **Sort contract:** producers of `Attributes`, `Buffs`, and `Cooldowns` MUST emit entries sorted by their stable key (`TemplateID` ascending) so index-delta comparisons stay meaningful across ticks.

## Usage Examples

### Tick Execution Flow

Each tick, in the character's fixed update (`OnEarlyFixedUpdate`), the controller executes:

```csharp
// 1. The controlling client populates the tick's input and writes it to the Predict members
CharacterReplicateData input = default;
if (isOwner)
{
    for (int i = 0; i < controllers.Length; i++)
        controllers[i].PopulateInput(ref input);
    Component0.Write(input);
}
// (the server, and a replay, read the tick's input back from the members instead)

// 2. Replicate (runs on all: owner, server, replay)
Replicate(input, state);

// 3. Every simulating peer records the tick's result in the Validate members (OnLateFixedUpdate)
```

#### The replicate tick is the controller's tick

`input.GetTick()` is the controlling client's own tick number: on the client its `StepDelta.Tick`, on the
server the `SimulationContext.RemoteTick` the client's state was written on. A client chooses its own tick
numbers, so they are not the server's `NetworkLoopManager.Tick`, and every timer the parts keep for a player
(buff expiry, cooldowns, regeneration, a cast) is stamped in them. A character no client drives (an NPC, or
a simulated player) steps on the server's own tick. A player whose controller is cleared (a body left lingering
in combat) carries on in the last controller's numbers: the server tick plus the offset of that client's last
step, so its timers run on as if the input had simply stopped arriving.

Buffs held before the first replicate are in this peer's own tick numbers, and `BuffController` moves them
into the replicate domain with one offset when the first replicate runs (`TranslatePreReplicateBuffTicks`).
`CharacterAttributeController.AcceptReplicateTick` keeps a replicate that carried no real input
(`ReplicateState.Created` unset) from anchoring the regeneration schedule until one that did has run.
`RegenReplicateTickSeedTests` pins it.

#### A tick the server runs without input

The server steps a client-driven character once per server tick, on one of the client's ticks. When that
tick's client state did not arrive in time (`StepDelta.IsClientStateMissing`), the last input is carried
forward (`TryCarryForwardLastState`): movement, aim and view are held, while the one-tick presses (ability and
equipment requests, hit claims, a projectile's launch line) are declared `isCarriedForward: false` and read as
zero, and the carried move flags lose their one-shot bits. With nothing to carry, the tick runs blank, without
`ReplicateState.Created`. Nothing a player did is in a press it lost, so nothing a player does advances on it:

- `AbilityController` does not count a cast down, spawn, or accept a claim (`FreezesOnBlankTick`).
  A cast is counted in the owner's INPUTS, because that is how the owner predicts it; counting blank
  ticks too finished it early on the server, left the owner without its projectile (a replayed tick
  does not spawn), and fired a cast that ended ON the blank tick with no aim. A cast that waits more
  than `MaximumBlankSecondsInCast` (half a second, in whole ticks) in a row is cancelled.
- The server's values for the tick reach the owner like any other tick's, and a difference from its
  prediction is reconciled and replayed.

### Controller Order Example

If you need current movement/camera state to be available before buff, cooldown, attribute, and ability logic:

```
KCCPlayer (Order=80)          → Updates position/velocity/camera state
BuffController (Order=85)      → Ticks/expires buffs, applies modifiers
CooldownController (Order=90)  → Expires elapsed cooldowns
CharacterAttributeController (Order=95) → Regenerates resources
AbilityController (Order=100)  → Activates abilities, checks cooldowns + resources
```

### Rules the audit added

Each closes a case where owner and server could count differently, or where a client's word was taken on trust.
The rules below are the record of it; `PredictionAuditFixTests` states each one as a test.

**An idle owner's input repeats.** An idle owner keeps its previous view claim while nothing can use it
(`KeepIdleViewClaim`), so its input repeats at any frame rate and a member that does not change costs the
upstream send one bit.

**Casts count in tick numbers.** `AbilityController.AccountMissedCastTicks` takes the ticks between the last
input counted and this one off the countdown first, so both peers finish on the same INPUT even when one before
it never arrived (made up for at most `MaximumMissedCastSeconds`, a fifth of a second in whole ticks), and a number run twice counts once.

**The tick on an input cannot run ahead.** Cooldowns, buff durations and regeneration are timed on the owner's
own tick counter, so a client that ran its counter fast could shorten them. It cannot: the server takes one of
the client's ticks per server tick, at the server's own pace, buffered by the state interpolation ticks, so the
owner's ticks advance on the server no faster than real time however the client numbers or sends them. A tick
that arrives too late to be taken is stepped as missing (above), never run twice.

**What a correction leaves alone and puts back.**

- The owner does not announce buff changes (icon events, effects) while a correction is applied and replayed
  (`BuffController.DefersAnnouncements`, which also covers applies made by other controllers during the replay).
  The difference between what was last announced and the live set is announced once, on the next live tick
  (`FlushAnnouncements`). A buff that went and came back is not mentioned; one whose expiry the replay ran is.
- A self-target ability's effects run again on the replayed tick (`AbilityObject.RunSelfTargetEffects`), and so
  do the caster effects of any other ability's spawn chain (`RunSpawnEffectsOnReplay`), marked
  `TickEventData.ReapplyOnly`: only actions that answer `BaseAction.ReappliesOnReplay` run, and only on the
  caster, whether the trigger or the action picks the targets.
- A correction that finds the server with no cast where the owner had one also removes what that cast launched
  after the corrected tick.
- Weather "held" state comes from the server's buff list in the same correction.

**Predictions on other characters are provisional.** A debuff the caster predicts on a target is removed after
`PredictedBuffConfirmationSeconds` unless the server names it (`BuffController.MarkPredictedByCaster`). A
predicted hit that is given up puts the target's bar back (`PredictedCombatEvents.OnPredictionUndone`), unless
the server has sent that target's health since.

**Hit claims** additionally need a clear line from the swept path to the body (`SceneryBetween`), are measured
against a step that ends where the object stopped (`TruncateLastSweep`), and meet the victim's parry and shield
even when the object has already ended. The window is `ClaimStepWindow` = 8 steps.

**A rider is carried on a tick with no input** (`KCCPlayer.CarryOnBlankTick`), so it keeps its place on a
moving deck while its input is late.

**Aim.** The body's 6 m floor is measured on the ground plane (`AimConvergence.BodyFloorAlongRay`). The heading
offset covers the whole circle (`MaxHeadingOffsetDegrees` 180), so the aim is never bent to fit the body and the
body never snaps round. `AimDirectionCompression.ToRotation` keeps the aim's heading up to exactly vertical. The
owner's range pre-filter measures from the eye.

## Lag compensation

Without compensation a hit resolves against where a character is *now*, while the shooter aimed at
where it was **rendered** — its interpolation buffer plus its own latency in the past. At 6 m/s
that gap runs from about 0.45 m on a same-city connection to 2.2 m at 300 ms, against ability
hitboxes authored at half a metre. At any real latency the shooter's aim and the server's answer
are describing different worlds.

### The derivation

Write everything in fractional server ticks. The owner produces an input at server time `S`:

| Term | Meaning |
|------|---------|
| `oneWay` | one-way network latency, in ticks |
| `interp` | `LagCompensationTick.SpectatorInterpolationTicks` — the client's render buffer |
| `queue` | the server's state interpolation ticks — how long an arrived input waits before the server steps it |

- The state the owner is looking at left the server `oneWay` ago and is rendered `interp` behind
  even that, so it is watching server tick **`R = S − oneWay − interp`**.
- The input crosses the network and then waits in the server's buffer, so its step runs at server
  tick **`A = S + oneWay + queue`**.
- The offset subtracted is the client's claim (the **full** round trip plus its interpolation) plus
  the queue depth the client cannot see: `A − (2·oneWay + interp + queue)`.

Substituting `A` gives `S − oneWay − interp = R`. **Every latency term cancels exactly.** That only
holds while the client's half carries the full round trip and the server's half adds the queue
depth; either mistake leaves a residue proportional to ping, which is invisible at any single
latency. `LagCompensationClosedLoopTests` composes both halves across a spread of round trips and
pins the identity.

### The two halves

| Half | Where | What it does |
|------|-------|--------------|
| Client | `LagCompensationTick.ResolveViewOffset` (called by `KCCPlayer`) | Turns the client's measured round trip (`Connection.RoundTripTimeMilliseconds`) and the interpolation setting into `ViewOffsetTicks` + `ViewOffsetFraction`. The server cannot derive this: the render buffer is the client's. |
| Server | `LagCompensationTick.ResolveAnchor` (called by `TryResolve`) | Caps the claim, adds the queue depth, and subtracts from the **server's own** `NetworkLoopManager.Tick`. |

**The anchor is always the server's tick.** A replicate's tick is the owning client's
unsynchronised counter and cannot index a history keyed by the server's — anchoring on it put every
target outside the recorded window, so nothing rewound and every hit silently resolved against live
positions.

**The sub-tick byte is not a nicety.** The whole-tick part alone quantises the rewind to a tick
boundary, and an interpolated view does not sit on one. At 30 Hz and 6 m/s that is 20 cm — most of
a capsule.

### The view of the past

Hits are resolved by `RewoundBodies`: stand-in capsules, in a physics scene of their own, placed where
the characters near the query were. Nobody's collider moves, so nothing is synced. One query uses
`TryPlace` or `TryPlaceAlongRay` (a projectile's step, the targeting ray); a whole selection opens a
view with `OpenView` (`LagCompensatedQuery`, the target selectors) and asks through
`RewoundBodies.OverlapSphere`, `Raycast` and `IsBlocked`. The characters returned have their transforms
in the past until the view closes. The caster is not rewound; it has a stand-in at its present pose,
since it has already moved this tick and its collider has not. The rules below hold for a view as they
do for the rewind.

### The rewind scope

The fallback, for a character that is not one solid capsule on its root.
`LagCompensationRegistry.Rewind` displaces every registered character in the scene to its recorded
pose, calls `Physics.SyncTransforms` (colliders follow transforms only at a sync point), and
restores on `Dispose`. Rules that hold it together:

- **Nested rewinds are refused, not stacked.** A nested scope would capture already-displaced
  positions as its restore target and strand every character in the past. An inner query runs
  against the outer rewind instead.
- **A throw restores before it escapes.** Otherwise everything displaced so far stays half a second
  in the past, permanently.
- **Query, rank, dedupe and cap all happen inside one scope.** Ranking outside it mixes a rewound
  world with a live one.
- The caster is excluded — it fires from where it is, not where it was.

### The history ring

`CharacterPositionHistory` records one pose per tick on `OnPostTick`, into a ring sized from
`maximumRewindMilliseconds` (500 ms authored → 15 samples at 30 Hz). It never records while
displaced, which would persist a rewound pose as if it were real.

Resolution distinguishes two cases that look alike and are not:

- **A little older than the window clamps** to the oldest sample. Refusing it was a cliff, not a
  defence: the ceiling on how far back anyone can shoot is the recording either way, and an
  attacker reaches it by claiming a value just *inside* the window. Refusal only penalised honest
  high-latency clients.
- **Wildly older is refused.** A tick thousands out is not a latency claim at all — it is a tick
  domain error, and clamping it would hand back a real-looking pose for a tick nobody recorded.

> **500 ms RTT is the designed worst case, and the two constants deliberately disagree.**
> `MaximumCompensationTicks` is 30 while the ring holds 15 samples at 30 Hz, so past roughly 500 ms
> RTT the resolve clamps to the oldest sample and a player at 800 ms is compensated for about half of
> what the constant implies. That is intended, not an oversight:
>
> - The clamp is the safe direction — it returns the oldest *recorded* pose and never falls through to
>   a live one, so an over-window claim buys the recorded window and never more.
> - The two constants answer different questions. `MaximumCompensationTicks` bounds an
>   attacker-controlled **claim** before it is trusted; `maximumRewindMilliseconds` bounds what was
>   actually **recorded**. A claim capped *below* the ring length would be the real defect.
> - Rewinding further costs memory per character per scene and widens the window in which a player is
>   shot by someone looking at a very stale world — the thing lag compensation trades against.
>
> If the worst case ever moves, the knob is `maximumRewindMilliseconds` on the character prefab. Do not
> change `MaximumCompensationTicks` to match the ring.

### Who resolves hits

| Peer | Resolves? | Why |
|------|-----------|-----|
| Server | Yes, inside a rewind to the caster's view | Authoritative |
| The caster's owner | Yes, as a prediction, uncompensated | Its world already *is* that rewound one, which is what makes its predicted hit and the server's agree by construction |
| A third-party observer | **No** | It holds every character interpolated against its own latency, so the same query answers a question nobody asked. It is told instead, by `AbilityObjectHitBroadcast`. |

### Hit claims

The rewind reproduces the owner's view exactly while a character moves steadily and its updates
arrive on time. It cannot when the owner drew something the server never had: the straight line
between two position updates two ticks apart while the character turned between them, a character
held at its last update because the next was late, a position on the wire's centimetre grid. No
rewind can recover those, because the server does not know what a client drew.

So the owner says what it saw. When its own copy of one of its ability objects hits a character, the
next input carries a claim (`HitClaimVictim`, `HitClaimSpawnAge`, `HitClaimObject`). The server
(`AbilityController.ApplyHitClaim`, `AbilityObject.TryApplyClaimedHit`):

1. finds the object by the tick its cast spawned on and its index in the cast;
2. does nothing if its own sweep already hit that character (the usual case);
3. otherwise checks one of the object's last few recorded sweeps against where the position history
   puts the victim for the view the caster claimed on that step, with a tolerance of 0.1 m plus 2.5
   ticks of the victim's own speed, capped at 1.5 m (`HitClaimGeometry`);
4. applies the hit through the same path as a swept one.

An object that ended a tick or two earlier on scenery, or by running out, still answers for a few
ticks (`TryApplyEndedClaim`); one that spent its last hit on another character does not. A modified
client gains at most the tolerance. `AbilityController.HitClaims` turns the whole mechanism off, and
`/admin simulate` reports claims granted and refused.

### Per-bone hitboxes

On by default (`HitboxQuery.PerBoneHits`; configuration key `PerBoneHits=0` turns it off, `/admin perbonehits on|off`
at run time). When on, a hit the whole-body collider found is tested again against the character's bones at the rewound tick:
crossing no bone drops it, crossing one moves the hit onto that bone. Additive: the whole body is still the broad phase
(a bone outside it is never found), and anything that cannot answer leaves the whole-body hit as it was.

| Piece | What it is |
|---|---|
| `HitboxTrackSet` | A humanoid model's hitbox skeleton: 22 joints' local poses (and the head's end point), baked per clip slot at 30 Hz, from which 13 capsules (head, chest, pelvis, arms, legs, feet) are rebuilt by walking the chain. Joint rotations are blended, as the graph blends, so a crossfading hand sweeps the arc the body draws. Baked by `HitboxTrackBaker` (dashboard, `HitboxTrackBuildStep` on every build, or `-executeMethod FishMMO.Shared.HitboxTrackBaker.BakeAllBatch`) into the shared static group. |
| `HitPoseKey` | The pose a body shows on one tick: its three heaviest whole-body clips with their normalised times and weights (three, because running into a jump crossfades three at once), and the arms layer's clip, time and weight. |
| `HitPoseModel` | `CharacterBody`'s clip bookkeeping without the body, stepped on the server from what observers derive the pose from: the recorded motion (smoothed at the body's rate), the ground probe, the movement modes and the cast broadcast's actions. Pinned to the body by `HitboxGateTests.PoseTwin_NamesTheSamePoseAsTheBody`. |
| `HitPoseHistory` | The key per recorded tick, beside the position ring and resolved by the same rules. |
| `CharacterHitboxTracker` | One character's binding (set, model pose under its MeshRoot), twin and ring, owned by its `CharacterPositionHistory`. |
| `HitboxQuery` | The narrow phase: rebuilds the capsules for the characters a shot is tested against, at the rewound tick, and casts the ray (or a swept sphere). Used by `LagCompensatedQuery.RaycastNearest` and `AbilityObjectSweep.RefineByHitboxes`. |

The gate (`HitboxGateTests`, the earlier character model, a scripted run of every covered action) measured: capsule ends mean 0.68 cm from
the animated bones, 99% of frames within 10.5 cm, frames showing one clip within 3.25 cm, worst 14.4 cm (a foot at the
top of a jump, where the graph's muscle blend and the tracks' rotation blend part most); 98.6% of rays through and
around the body answer the same against the tracks as against the bones.

Swimming, climbing, sitting, riding and death are not covered (the figure is lifted, tilted or seated beyond its clips):
such a pose resolves to the whole body. What a live observer's body plays cannot match the server's twin exactly: the
stride is re-anchored whenever a character stops (`CharacterBody.StrideRests`), the idle's breathing is not, and an
observer alternates punches from the first it saw, so both arms poses are tested. A granted hit claim (above) is judged
on the whole body, so with per-bone hits on, a projectile the owner saw strike a body but no bone can still land by claim.
`/gm hitboxes` draws the tracks over every humanoid's animated model, the way to judge them in play.

## Observer synchronisation

State forwarding is **off** for playable characters, and that is intended rather than a
misconfiguration. Observers do not simulate their peers, so each subsystem has an explicit
observer path:

| State | Owner | Observers |
|-------|-------|-----------|
| Position | Reconcile (`MotorState`) | `NetworkTransform` |
| Resources | Reconcile (`ResourceState`) | `CharacterResourcesBroadcast`, on a change-driven scheduler |
| Attributes | Reconcile (`Attributes[]`, carrying the authoritative residual) | `CharacterAttributesBroadcast` |
| Buffs | Own simulation | `CharacterBuffsBroadcast` (full set or delta) |
| Equipment | Own simulation + reconcile | `EquipmentObservedSlotBroadcast` |
| Ability casts | Own simulation | `AbilityActivatedBroadcast` |
| Ability hits | Own prediction, absorbed on echo | `AbilityObjectHitBroadcast` |
| Ability end-of-life | Own simulation | `AbilityObjectDestroyedBroadcast` (only for a hit-count end; lifetime expiry is identical everywhere and needs no message) |

**Observed ability objects run on the playback clock.** A client draws other characters in the
past, on one shared clock (`NetworkTransform.PlaybackDrawTick`). An observed copy of an ability
object runs on that same clock (`AbilityObject.BeginObservedPlayback`): its age is the clock less
the server tick it spawned on, it is hidden until the clock reaches that tick, and a hit, redirect
or end the server reports is applied when the clock reaches the tick the message was WRITTEN on
(`LastPacketTick.LastRemoteTick`, which a tick marker keeps exact when two ticks share a packet).
Observed cast animations wait for the clock the same way. Without a clock (nothing received yet,
timed playback off, every EditMode test) a copy is advanced by the estimated transit, as before.
`AbilityObject.ObservedPlayback` turns it off.

**What is drawn is not what is simulated.** On every client an object's visual children hang under
a `Presented` holder that is placed each frame from the move action's closed form at a fractional
tick (`AbilityObject`, region Presentation): the owner's at its own tick plus the fraction into the
next, an observer's at the playback clock. The visuals start at the caster's spawner as that client
draws it and blend onto the simulated path over `HandBlendSeconds`. The collider stays on the root,
at the simulated position; nothing in the presentation is read by a sweep, a hit or the server, and
nothing in these files reads a wall clock (`ObserverSynchronizationProofTests`).

They are **broadcasts, not RPCs**, sent to the observer set except the owner via
`ObserverBroadcastScope`. Every one of these is also written into the spawn payload in an
observer-shaped form, so a late joiner reconstructs the same visible state a peer that was present
the whole time holds.

### Transform stream rules

Observers receive position through `NetworkTransform`, shaped per observer by
`NetworkTransformDistanceLod` (distance) and `ObserverStreamingEntry` (the viewer's full-rate cap).
Four rules keep that stream rendering as motion, and each was learned from a live "NPCs teleporting
or rubber banding" report (issue #176):

- **No per-observer interval above `ObserverStreamingPolicy.MaxSendInterval` (2)**, which mirrors
  `NetworkTransform._interpolation` on every prefab. Both throttle tables — the prefab bands and the
  policy's cap bands — are clamped to it. The client waits for that many goals before it moves and
  again whenever its queue runs dry, and a queue overflow snaps to the newest goal; both scale with
  the interval. `NetworkTransformLodBufferTests` pins prefabs and policy together.
- **The first unreliable send after a reliable one goes to every observer** (FISHMMO EDIT in
  `NetworkBehaviour.SendObserversRpc`). The receiver measures it against the settle as one tick, so
  a filtered observer would otherwise play N ticks of motion in one at every stop-and-go.
- **Positions pack to 24 bits at 1 cm** (FISHMMO EDIT in `NetworkTransform`, multiplier 100 on
  every prefab). The wire grid must stay well under a walking character's per-tick displacement
  (5 cm at 30 Hz); the 10 cm grid tried before rendered a walk as alternating stalls and hops.
- **Clients have no NavMeshAgent at all.** The agent arrives with the server-side brain, which
  `AIBrainHost` adds only when the server spawns an NPC. An agent on a client would re-map the
  interpolated transform onto the client's NavMesh every frame.

The one thing genuinely broken by forwarding-off is a character with nothing to replicate position —
`CharacterPredictionController.OnStartNetwork` warns for a predicted object with no
`NetworkTransform`, because that presents as a content bug (a frozen character that keeps dealing
damage) rather than a networking one.

### The exception: moving platforms

`KCCPlatform` is the one object every observing client predicts: its system sets
`NetworkSystem.ObserverPredictionEnabled` and holds its result (`KCCPlatformComponent`) as Validate members.
The scale argument above is about relaying every owner's *input* to every observer; an ownerless
platform has no input, and the only cost is its changed members (a Vector3 and a goal byte) per observer per
tick. In return every client runs the platform's step on its own ticks (ahead of the server by that client's
ping), and a reconcile rolls it back and replays it in lockstep with the rider, so a replayed ground probe
meets the deck where it actually stood. The rider is conveyed
through KCC's attached-rigidbody seam in `KinematicCharacterMotor.UpdatePhase1` (FISHMMO EDIT),
never through `BaseVelocity`, which the controller overwrites before the move. See issue #228.

## Operational Checks

| Check | How to Verify | Expected Result |
|-------|---------------|-----------------|
| Controller discovery | Enter Play mode, break on `Awake()` | `controllers` array contains all 5 controllers sorted by Order |
| Observer prediction | Inspect `Predicted By Observers` on each prefab's `NetworkSystemObject` | Off on every shipped character prefab (moving platforms set `ObserverPredictionEnabled` on their own system, see above) — the interpolated open-world mode. Observers are fed by the parts' observer members, not by predicting the character; see `ObserverSyncMode` |
| Tick execution | Place a breakpoint in `OnEarlyFixedUpdate` | Called every tick; `PopulateInput` runs only for the controlling client |
| Replicate pipeline | Activate an ability on client | `OnReplicate` fires on both client and server with identical tick |
| Reconcile pipeline | Force a mismatch (server modifies ability state) | `OnReconcile` fires on client, restoring server state |
| `IsSpawned` gate | Break in `CreateReconcile` | Guarded by `IsServerStarted && IsSpawned`; reconciles are dropped before the `NetworkObject` is fully spawned to avoid NREs through partially-wired subsystems |
| Delta serialization | Monitor network traffic | Unchanged ticks transmit minimal bytes (bitmask-only for structs, skipped for reference-equal arrays) |
| Replay determinism | Cause a reconcile | All controllers replay from the reconcile tick with identical results |
| Order enforcement | Log `Order` values in `Awake()` | Sorted ascending: 80, 85, 90, 93, 95, 100 |

## System Architecture (Mermaid)

The diagrams below describe the entire `Prediction/` folder — components, the unified data structs, delta-serializer paths, and the per-tick lifecycle. They are the canonical reference; ASCII diagrams further down repeat the same information for terminal-only viewers.

### 1. Component & Data-Flow Topology

```mermaid
flowchart TB
    classDef driver       fill:#1f4e79,color:#fff,stroke:#0f2030,stroke-width:1px
    classDef subsystem    fill:#2e7d32,color:#fff,stroke:#143316,stroke-width:1px
    classDef data         fill:#7e57c2,color:#fff,stroke:#311b6b,stroke-width:1px
    classDef serializer   fill:#ef6c00,color:#fff,stroke:#7a3700,stroke-width:1px
    classDef external     fill:#455a64,color:#fff,stroke:#1c272c,stroke-width:1px,stroke-dasharray:3 3

    subgraph NO[NetworkObject: Character]
        direction TB
        CPC["CharacterPredictionController\n(single [Replicate] / [Reconcile])"]:::driver

        subgraph Subs["IPredictableController components (sorted by Order)"]
            direction TB
            KCC["KCCPlayer · Order 80"]:::subsystem
            BUF["BuffController · Order 85"]:::subsystem
            CD["CooldownController · Order 90"]:::subsystem
            ATT["CharacterAttributeController · Order 95"]:::subsystem
            ABI["AbilityController · Order 100"]:::subsystem
        end

        CPC --> KCC
        CPC --> BUF
        CPC --> CD
        CPC --> ATT
        CPC --> ABI
    end

    subgraph Shared["Unified prediction structs"]
        direction LR
        RD["CharacterReplicateData\n(IReplicateData)"]:::data
        RC["CharacterReconcileData\n(IReconcileData)"]:::data
    end

    subgraph Ser["Delta serializers"]
        direction LR
        REP_SER["CharacterReplicateData\n(generated)"]:::serializer
        REC_SER["CharacterReconcileDataDeltaSerializer\nbitmask + per-field + array delta"]:::serializer
        RES_SER["CharacterAttributeResourceStateSerializer\n(7-bit bitmask)"]:::serializer
        BUF_SER["BuffReconcileEntry\nWrite/ReadArrayDelta"]:::serializer
        CD_SER["CooldownReconcileEntry\nWrite/ReadArrayDelta"]:::serializer
        ATT_SER["AttributeReconcileEntry\nWrite/ReadArrayDelta"]:::serializer
        KCC_SER["KCCPredictionDeltaSerializers\n(MotorState 13 live bits)"]:::serializer
    end

    subgraph Sep["Separate NetworkObjects (own predicted pair)"]
        direction TB
        PLAT["KCCPlatform"]:::external
        REG["Region · server-only\n(OnTick LocalTick)"]:::external
    end

    KCC -- "PopulateInput / OnReplicate / OnReconcile" --> RD
    ABI -- "PopulateInput / OnReplicate / OnReconcile" --> RD
    BUF -- "OnCreateReconcile / OnReconcile" --> RC
    CD  -- "OnCreateReconcile / OnReconcile" --> RC
    ATT -- "OnCreateReconcile / OnReconcile" --> RC
    KCC -- "OnCreateReconcile / OnReconcile" --> RC
    ABI -- "OnCreateReconcile / OnReconcile (RNG + flags)" --> RC

    RD --> REP_SER
    RC --> REC_SER
    REC_SER --> RES_SER
    REC_SER --> BUF_SER
    REC_SER --> CD_SER
    REC_SER --> ATT_SER
    REC_SER --> KCC_SER

    REP_SER -. "wire (Unreliable Channel)" .-> CPC
    REC_SER -. "wire (Unreliable Channel)" .-> CPC
```

### 2. Per-Tick Lifecycle (sequence)

```mermaid
sequenceDiagram
    autonumber
    participant TM as Network loop
    participant CPC as CharacterPredictionController
    participant Subs as Subsystems (Order 80,85,90,95,100)
    participant Net as Nucleus members
    participant Cli as Owning client

    TM->>CPC: OnEarlyFixedUpdate
    alt IsOwner
        loop for each subsystem (asc Order)
            CPC->>Subs: PopulateInput(ref CharacterReplicateData)
        end
    end
    CPC->>CPC: Replicate(input)
    loop for each subsystem (asc Order)
        CPC->>Subs: OnReplicate(ref input, state, channel)
    end

    opt IsServerStarted && IsSpawned
        CPC->>CPC: CreateReconcile()
        loop for each subsystem (asc Order)
            CPC->>Subs: OnCreateReconcile(ref CharacterReconcileData)
        end
        CPC->>Net: Validate members (changed fields only)
        Net-->>Cli: server values for the tick
    end

    Cli->>CPC: [Reconcile] entry (on mismatch)
    loop for each subsystem (asc Order)
        CPC->>Subs: OnReconcile(rd, channel)
    end
    Cli->>CPC: Replay [reconcileTick … currentTick]
    Note over CPC,Subs: Each replayed tick re-runs<br/>OnReplicate with cached inputs<br/>under state.ContainsReplayed()
```

### 3. CharacterReconcileData Layout & Delta Strategy

```mermaid
flowchart LR
    classDef field   fill:#37474f,color:#fff,stroke:#101a1f,stroke-width:1px
    classDef arr     fill:#5d4037,color:#fff,stroke:#1b0f0c,stroke-width:1px
    classDef serial  fill:#ef6c00,color:#fff,stroke:#7a3700,stroke-width:1px

    RC([CharacterReconcileData])

    RC --> MS["MotorState\n13 live bits of a 16-bit mask"]:::field
    RC --> RS["ResourceState\n(7-bit bitmask: HP/MP/Stamina + max + NextRegenTick)"]:::field
    RC --> AID["AbilityID + RemainingTicks + Seed"]:::field
    RC --> PFS["PackedFlagsAndSlot (int32)\nlow 16 = AbilityActivationFlags\nhigh 16 = consumable slot (signed)"]:::field
    RC --> RNG["RngS0..RngS3 (xoshiro128**)"]:::field
    RC --> COOL["Cooldowns[]"]:::arr
    RC --> BUFF["Buffs[]"]:::arr
    RC --> ATTR["Attributes[]\n(non-resource: Value + ExternalModifier)"]:::arr

    MS   --> KCC_SER["KCCPredictionDeltaSerializers"]:::serial
    RS   --> RES_SER["CharacterAttributeResourceStateSerializer"]:::serial
    COOL --> CD_SER["CooldownReconcileEntry.Write/ReadArrayDelta"]:::serial
    BUFF --> BUF_SER["BuffReconcileEntry.Write/ReadArrayDelta"]:::serial
    ATTR --> ATT_SER["AttributeReconcileEntry.Write/ReadArrayDelta"]:::serial

    subgraph Compression["Array compression rules"]
        direction TB
        R1["ReferenceEquals(prev,next) → 0 bytes"]
        R2["Equal length, partial change → packed 16-bit header (high bit = delta) + (index, entry) pairs"]
        R3["Length change or forceWrite → packed header + full array"]
        R4["MaxEntries = 4096 with stream-preserving drain on overflow"]
    end
    CD_SER  --- Compression
    BUF_SER --- Compression
    ATT_SER --- Compression
```

### 4. Folder & Cross-Folder Dependencies

```mermaid
flowchart LR
    classDef folder fill:#263238,color:#fff,stroke:#000

    subgraph PRED["Prediction/ (this folder)"]
        direction TB
        DRV["Driver:\nCharacterPredictionController,\nCharacterReplicateData,\nCharacterReconcileData,\nCharacterReconcileDataDeltaSerializer,\nCharacterTickExtensions"]:::folder
        K["KCC/"]:::folder
        B["Buff/"]:::folder
        A["CharacterAttribute/"]:::folder
        AB["Ability/"]:::folder
        ABCD["Ability/Cooldown/"]:::folder
        ABACT["Ability/Activation/"]:::folder
        ABSN["Ability/Snapshot/"]:::folder
        ABTPL["Ability/Template/"]:::folder
        R["Region/"]:::folder
    end

    subgraph EXT["Outside this folder"]
        direction TB
        IF["Shared/Core/Entity/Prediction/\nIPredictableController, ICooldownController,\nIAbilityController"]:::folder
        FN["Nucleus (Predict / Validate members)"]:::folder
        KCCPkg["KinematicCharacterController package"]:::folder
    end

    DRV --> K
    DRV --> B
    DRV --> A
    DRV --> AB
    AB --> ABCD
    AB --> ABACT
    AB --> ABSN
    AB --> ABTPL
    A  -. "AttributeReconcileEntry rides DRV's CharacterReconcileData" .- DRV
    R  -. "server-only triggers; not part of the predicted character pipeline" .- DRV

    DRV --> IF
    DRV --> FN
    K   --> KCCPkg
```

## Flow Diagram

### High-Level Overview

```mermaid
flowchart LR
    Input[Local input] --> Predict[Client predict]
    Predict --> State[Local state]
    Server[Server tick] -->|snapshot| Reconcile[Reconcile]
    Reconcile --> Predict
    Predict --> Replay[Replay unacked inputs]
    Replay --> State
```

### Per-Tick Pipeline

```
OnEarlyFixedUpdate (each tick)
        │
        ▼
┌──────────────────────────────────────────────────┐
│  PopulateInput (Owner only)                      │
│  ┌─ KCCPlayer.PopulateInput          (Order=80)  │
│  ├─ BuffController.PopulateInput     (Order=85)  │ ← no-op
│  ├─ CooldownController.PopulateInput (Order=90)  │ ← no-op
│  ├─ EquipmentController.PopulateInput(Order=93)  │ ← no-op
│  ├─ CharacterAttributeController     (Order=95)  │ ← no-op
│  └─ AbilityController.PopulateInput  (Order=100) │
│                                                  │
│  Result: CharacterReplicateData populated        │
└─────────────────────────┬────────────────────────┘
                          │
                          ▼
┌──────────────────────────────────────────────────┐
│  [Replicate] (Owner + Server + Replay)           │
│  ┌─ KCCPlayer.OnReplicate            → Motor sim │
│  ├─ BuffController.OnReplicate       → Tick()    │
│  ├─ CooldownController.OnReplicate   → Expire()  │
│  ├─ CharacterAttributeController     → Regen()   │
│  └─ AbilityController.OnReplicate    → Activate  │
└─────────────────────────┬────────────────────────┘
                          │
                          ▼
┌──────────────────────────────────────────────────┐
│  CreateReconcile (Server only)                   │
│  ┌─ KCCPlayer.OnCreateReconcile      → MotorState│
│  ├─ BuffController.OnCreateReconcile → Buffs[]   │
│  ├─ CooldownController               → Cooldowns │
│  ├─ CharacterAttributeController     → Resources │
│  └─ AbilityController               → Ability+RNG│
│                                                  │
│  Result: CharacterReconcileData sent to client   │
└─────────────────────────┬────────────────────────┘
                          │
                          ▼ (on mismatch)
┌──────────────────────────────────────────────────┐
│  [Reconcile] (Client only)                       │
│  ┌─ KCCPlayer.OnReconcile           → Restore    │
│  ├─ BuffController.OnReconcile      → Restore    │
│  ├─ CooldownController.OnReconcile  → Restore    │
│  ├─ CharacterAttributeController    → Restore    │
│  └─ AbilityController.OnReconcile   → Restore    │
│                                                  │
│  Then: Replay all ticks from reconcile→current   │
└──────────────────────────────────────────────────┘
```

### Delta Serialization

```
CharacterReplicateData: 8-bit byte bitmask (fully allocated; bit 3 opens a second byte of rare one-shot fields) → only changed fields written
CharacterReconcileData: ushort bitmask, 12 of 16 bits in use → per-field delta encoding
├── KinematicCharacterMotorState: ushort bitmask, 13 live bits (bit 4 retired, left as a gap)
├── CharacterAttributeResourceState: 7-bit byte bitmask
├── CooldownReconcileEntry[]: index-delta compression (reference-equality shortcut)
├── BuffReconcileEntry[]: index-delta compression (reference-equality shortcut)
├── EquipmentReconcileEntry[]: index-delta compression (reference-equality shortcut)
├── AttributeReconcileEntry[]: index-delta compression (reference-equality shortcut)
└── RNG state (RngS0–S3): 4 × uint, only when changed
```

## Project Structure

### Directory Structure

```
Prediction/
├── CharacterPredictionController.cs            # Unified prediction driver (NetworkBehaviour, sole [Replicate]/[Reconcile])
├── CharacterReplicateData.cs                   # Shared per-tick input struct [UseGlobalCustomSerializer]
├── CharacterReconcileData.cs                   # Shared per-tick state struct [UseGlobalCustomSerializer]
├── CharacterReconcileDataDeltaSerializer.cs    # Bitmask-based delta serializer for reconcile data
├── CharacterTickExtensions.cs                  # ICharacter.GetLocalTick() helper (extension class — invisible to a type-level scan, not dead)
├── PredictionTick.cs                           # A tick that can only be produced from a replicate input, so the compiler enforces tick sourcing
├── AimDirectionCompression.cs                  # Yaw/pitch packing for CharacterReplicateData.AimDirection; Encode/Decode is a fixed point
├── MoveAxisCompression.cs                      # Signed-byte packing for the movement axes
├── CharacterAimOrigin.cs                       # Derives the aim origin from the motor (never replicated — it is reconstructible)
├── AimConvergence.cs                           # Aim from the eye to the crosshair's point, the body's heading offset, and the launch line a projectile is simulated on
├── PayloadVisibility.cs                        # Chooses the owner or observer spawn-payload shape for a connection
├── ObserverSyncMode.cs                         # Whether a NetworkObject's observers consume reconcile or broadcasts
├── NetworkTransformDistanceLod.cs              # Per-observer send-rate shaping for the NetworkTransform
├── Ability/                                    # Ability system (see Ability/README.md)
│   ├── Ability.cs                              # Runtime ability instance
│   ├── AbilityController.cs                    # IPredictableController (Order=100), partials below
│   ├── AbilityController.Activation.cs         # Activation pipeline
│   ├── AbilityController.Knowledge.cs          # Known ability / event templates
│   ├── AbilityController.Networking.cs         # Knowledge broadcasts (NOT state replication)
│   ├── AbilityObject.cs                        # Spawned ability instance (projectile / hit volume)
│   ├── AbilityObjectSnapshot.cs                # Detached object snapshot (outlives caster)
│   ├── AbilityObjectSweep.cs                   # Swept-volume hit gathering (overlap at the start + cast along the segment), distance-ordered
│   ├── PredictedAbilityStateHistory.cs         # Owner-side per-tick (seed, abilityID) record the reconcile compares against
│   ├── AbilityPrefabColliderCache.cs           # Caches colliders per ability prefab to avoid GetComponent per spawn
│   ├── AbilityContainerAllocator.cs            # Allocates deterministic container IDs for spawned objects
│   ├── AbilitySummary.cs                       # AbilityStatBlock + the one composition behind every ability tooltip
│   ├── AbilityActivationFlags.cs               # 16-bit flags packed into CharacterReconcileData.PackedFlagsAndSlot
│   ├── Activation/                             # AbilityActivationReplicateData (per-ability input shape)
│   ├── Cooldown/                               # Cooldown system (see Ability/Cooldown/README.md)
│   ├── Snapshot/                               # SnapshotCharacter / SnapshotAttributeController
│   └── Template/                               # AbilityTemplate, AbilityType, AbilitySpawnTarget, Pet*, Events/
├── Buff/                                       # Buff system (see Buff/README.md)
│   ├── Buff.cs                                 # Per-buff state holder
│   ├── BuffController.cs                       # IPredictableController (Order=85)
│   ├── BuffReconcileEntry.cs                   # (TemplateID, ExpiryTick, NextTickTick, Stacks, TickCount, CumulativeTickMultiplier, RemainingCharges) + array-delta
│   ├── ObservedBuffEntry.cs                    # Display-only observer strip entry (7-byte wire) + ObservedBuffStatement provenance
│   ├── DamageMitigation.cs                     # Block / absorb / deflect resolution consulted when a hit lands
│   ├── ShieldVolume.cs                         # Authored shield shape, tested in the character's OWN space
│   └── Template/                               # AttributeBuffTemplate, CompositeBuffTemplate, etc.
├── Equipment/                                  # Equipment rides the replicate
│   ├── EquipmentController.cs                  # IPredictableController (Order=93)
│   ├── EquipmentReconcileEntry.cs              # Per-slot authoritative snapshot + array-delta
│   └── EquipmentReplicateInput.cs              # TryPack/TryUnpack for the one-byte equip/unequip request on CharacterReplicateData
├── CharacterAttribute/                         # Attribute system (see CharacterAttribute/README.md)
│   ├── CharacterAttributeController.cs         # IPredictableController (Order=95)
│   ├── CharacterAttribute.cs                   # Non-resource attribute runtime
│   ├── CharacterResourceAttribute.cs           # Health / Mana / Stamina runtime
│   ├── CharacterAttributeResourceState.cs      # 7-field snapshot struct
│   ├── CharacterAttributeResourceStateSerializer.cs  # Regular + delta serializers (BeforeSceneLoad registration)
│   ├── AttributeReconcileEntry.cs              # Non-resource attribute snapshot + array-delta
│   ├── ModifierSource.cs                       # The attributed-modifier ledger key: (Kind, Id, Index)
│   ├── CharacterDamageController.cs            # Damage / heal / kill pipeline
│   ├── CombatEventCoalescer.cs                 # Merges one tick's hits sharing (source, kind, damage type) into one report
│   ├── PredictedCombatEvents.cs                # Client-side predicted damage/heal labels: settled by the server's report, re-texted by an Evade/Immune refusal, greyed out when no report comes
│   ├── ObservedResourcePushScheduler.cs        # Decides when an observer resource push is due (in-combat vs out-of-combat interval)
│   └── Template/                               # CharacterAttributeTemplate, formulas, damage/resistance
├── KCC/                                        # Kinematic Character Controller
│   ├── KCCPlayer.cs                            # IPredictableController (Order=80) — movement prediction
│   ├── KCCController.cs                        # Motor simulation (ICharacterController)
│   ├── KCCCamera.cs                            # Third-person camera controller
│   ├── KCCPlatform.cs                          # Moving platform prediction (separate NetworkObject — own [Replicate]/[Reconcile])
│   ├── KCCInputReplicateData.cs                # KCC-specific replicate data (used internally)
│   ├── KCCMoveFlags.cs                         # Movement flag enum (Jump, Crouch, Sprint)
│   ├── KCCPlatformDeltaSerializers.cs          # Delta serializers for the moving-platform pipeline
│   └── KCCPredictionDeltaSerializers.cs        # Delta serializers for motor state + replicate data
├── LagCompensation/                            # Rewind-to-the-caster's-view (see "Lag compensation" above)
│   ├── LagCompensationTick.cs                  # BOTH halves of the derivation, as pure functions: ResolveViewOffset (client) and ResolveAnchor (server)
│   ├── RewoundBodies.cs                        # The view of the past: stand-in capsules, no collider moved, nothing synced. Refuses nesting.
│   ├── SceneRayHit.cs                          # One thing a ray met, live or through a stand-in
│   ├── LagCompensationRegistry.cs              # Who was recorded where, and the fallback rewind: displace every character, sync, restore. Refuses nesting.
│   ├── CharacterPositionHistory.cs             # Per-character pose ring, sized from maximumRewindMilliseconds
│   ├── LagCompensatedQuery.cs                  # OverlapSphereNearest / RaycastNearest — query, rank, dedupe and cap all inside ONE scope
│   ├── RewindTarget.cs                         # A tick plus a sub-tick fraction, clamped
│   ├── HitClaimGeometry.cs                     # The tolerance and segment-to-capsule distance a hit the owner claims is checked with
│   ├── HitboxTypes.cs                          # Per-bone hits: clip slots, actions, capsules, HitPoseKey, results
│   ├── HitboxTrackSet.cs                       # A model's baked capsule tracks per clip slot (shared static Addressables)
│   ├── HitboxTrackLibrary.cs                   # Loaded sets by model (avatar name), and the default humanoid
│   ├── HitPoseModel.cs                         # CharacterBody's clip bookkeeping without the body: the server's pose twin
│   ├── HitPoseHistory.cs                       # The pose key per recorded tick, beside the position ring
│   ├── HitboxPoseEvaluator.cs                  # Key -> capsules: two clips blended, the arms laid on by anchor
│   ├── CharacterHitboxTracker.cs               # One character's binding, twin and pose ring
│   └── HitboxQuery.cs                          # The per-bone narrow phase and its switch (PerBoneHits)
├── ObserverStreaming/                          # Per-observer range and full-rate cap
│   ├── ObserverStreamingRegistry.cs            # Registration and per-observer decisions
│   ├── ObserverStreamingPolicy.cs              # Density-scaled range and budget policy
│   ├── ObserverStreamingEntry.cs               # Per-object streaming state
│   ├── ObserverClassification.cs               # The classification an object is budgeted and ranged under
│   ├── ClassifiedDistanceCondition.cs          # Interest condition: per-classification runtime range
│   └── ObserverBudgetCondition.cs              # Interest condition implementing the per-classification budget
└── Region/                                     # Region trigger system (server-authoritative; NOT part of the predicted character pipeline)
    ├── Region.cs                               # NetworkBehaviour with NetworkTrigger; OnRegionEnter/Stay/Exit Trigger lists
    ├── RegionGeometry.cs                        # Authored region shape
    ├── RegionMembership.cs                      # Which region owns a character when regions nest
    └── FogSettings.cs                          # Per-region fog configuration data
```

### Related Files

```
Shared/Core/Entity/Prediction/IPredictableController.cs     # Interface all controllers implement
Shared/Core/Entity/Prediction/Ability/Cooldown/ICooldownController.cs  # Cooldown controller interface
Shared/Core/Entity/Prediction/Ability/IAbilityController.cs  # Ability controller interface
```

### Inheritance Hierarchy

```
NetworkBehaviour
└── CharacterPredictionController       # Drives the unified pipeline

IPredictableController                  # Implemented by all subsystem controllers
├── KCCPlayer              (Order=80)
├── BuffController         (Order=85)
├── CooldownController     (Order=90)
├── EquipmentController    (Order=93)
├── CharacterAttributeController (Order=95)
└── AbilityController      (Order=100)
```

## License

This project is subject to the FishMMO project license.
