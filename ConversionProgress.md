# Conversion progress: FishNet to Nucleus

Status of the `dev` branch's move from FishNet to Nucleus, and what is left. [NUCLEUS_PORT.md](NUCLEUS_PORT.md) has
the plan, the mapping and the decisions.

**Where it stands:** FishNet is removed, and every game assembly (runtime, server, client and editor) compiles on
Nucleus. The test assemblies do not compile yet, and the prefabs and scenes still hold FishNet components, so the game
does not run yet.

## Done

- Port plan; the local Nucleus install kept out of git.
- Message types: broadcasts that stay messages declared as Nucleus messages.
- Nucleus manager added to the network scenes.
- Connection layer: connections, messages, authenticators, connection events; replies dropped for a connection that
  left.
- Object foundation: characters, character parts, interactables, ids, ticks, observers.
- Core, social, economy and world modules; state the client keeps showing as replicated members; spawning, pooling and
  scenes.
- Character prediction on Nucleus, keeping FishMMO's prediction controller and patched KCC.
- NPCs, wildlife, pets and mercenaries.
- Interactables, Staff tools and the world generator.
- Buffs, combat, attributes, weather exposure and equipment prediction.
- World clock, weather, settlements and portal states as scene state objects.
- Lag compensation, observer streaming, interest conditions, the tick phase clock.
- Abilities and cooldowns.
- FishNet removed; every game assembly compiles.

## In progress

- **Tests.** Porting the test assemblies (about 44, including the shared test harness) to Nucleus was started and
  paused before it was committed. On `dev` the test assemblies still reference FishNet and the APIs the port replaced.

## Left to do

1. **Tests**
   - Finish porting the test assemblies so that all of them compile. Unity will not run editor scripts in batch mode
     while any assembly has errors, so this blocks step 2.
   - Delete the tests whose subject went with FishNet (its delta serializers, the reconcile-part machinery, the
     connected Staff harness), and point source-scan tests at the ported code.
   - Run EditMode and then PlayMode, and fix what they find in the game code.
2. **Prefabs, scenes and assets** (about 392 prefabs, 5 scenes, a few assets), with an editor converter that is written
   but not yet committed. It logs every change, can dry run, and is safe to run twice.
   - FishNet `NetworkObject` → `NetworkSystemObject`. The script is swapped in place, so the 1,100+ references to
     those components keep working.
   - `NetworkObserver` → `NetworkInterestObject` with FishMMO's interest conditions.
   - A character's `NetworkTransform` → `GraphicalSmoother`, and `NetworkTrigger` → `PredictedContactSensor`.
   - Each bootstrap scene's `NetworkManager` → the Nucleus manager object: tick rate 20, scene join placement None,
     the QUIC transport settings.
   - New components: `SwitchState`, `CapturePointState`, `PlotFoundationState`. System links: the prediction
     controller on the character's main system, state behaviours on their own system.
   - Four scene state prefabs to create: world clock, weather timeline, settlement and portal scene state.
   - Build the network prefab collection. Remove FishNet's `DefaultPrefabObjects.asset`, the `FISHNET*` scripting
     defines, and the network stats panel's dead transport rows.
   - Check the converted prefabs' references to the retyped fields (spawner settings, pet, mercenary, AI brain and
     wildlife prefab fields).
3. **World scenes**
   - The world generator gives switches and housing plots their own system.
   - Regenerate the world scenes, which are not in git.
   - Rebuild the network scene manifest.
4. **Features removed with FishNet**, to put back or replace:
   - Staff's connected simulation harness.
   - Packet compression.
   - The transport rows of the network stats panel, and the connection trouble panel.
   - The per-connection rows of the traffic breakdown.
   - The bots' empty world mode.
   - The bandwidth database columns, which are now written as 0.
   - The packed hit normal of ability hits.
5. **Check before the first live run**
   - Build size: network prefabs that also live in Addressables.
   - Seven Addressables scene entries have no scene file.
   - The transport timeouts.
   - Character smoothing after a teleport.
   - The region contact layers.
   - The scene manager settings.
   - Parked scene NPCs waking correctly.
   - The tick phase clock's phase boundaries.
   - Cooldowns after a relog.
6. **Live run**
   - Login, world and scene servers and a client on Nucleus, then the bots.
   - Bandwidth and server load compared with FishNet.
7. **Docs**
   - Bring NUCLEUS_PORT.md's status table up to date.
   - Fold this file into it once the port is finished.
