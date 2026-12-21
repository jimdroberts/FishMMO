# Settlements module

**Short description:** Who holds each settlement of the world. Every village, town, city, port and hamlet is held by a
race, at first the one it was cut for; a town can be occupied by another race (its people respawn as that race and it
takes a name in their style) or sacked (its people are gone). Capitals never change hands. Hostile camps raid the towns near them, and a
ruin is resettled in time. A player's standing with the holders decides the service they get there.

| | |
|---|---|
| **Module id** | `settlements` (`SettlementsModule`) |
| **Assemblies** | `FishMMO.Settlements`, `.Server`, `.Client`, `.Tests` |
| **Depends on** | The core, Naming (names in the holder's style), Factions (who raids, who defends, standing rewards), NPCs & AI (the spawner seam and the raid orders, server) |
| **Depended on by** | None |
| **Remove together with** | Nothing |
| **Moved** | New |

## Folders

```
Assets/FishMMO/Modules/Settlements/
├── Runtime/   FishMMO.Settlements          SettlementSite, SettlementState and SettlementCondition, SettlementRegistry,
│                                           SettlementStates, SettlementAccess, SettlementNaming, SettlementPlaceNames,
│                                           SettlementSceneState; SettlementsModule; CampSite, CampRegistry,
│                                           RaidRules, RaidTypes, RaidNoticeBroadcast
├── Server/    FishMMO.Settlements.Server   The settlement system (database sync, spawner overrides, service gate,
│                                           respawn choice) and the /gm town and /admin town commands; the raid
│                                           director (RaidSystem partials, RaidStore, RaidServerRules) and the
│                                           /gm raid and /admin raid commands
├── Client/    FishMMO.Settlements.Client   SettlementsClient: the overrides from the server, scenes read on load, the
│                                           place-name source
├── Tests/     FishMMO.Settlements.Tests    Registry, states, access bands, naming, place names, raid rules,
│                                           camps, notices; Server/ the server rules and the command tables
└── README.md
```

## How it fits together

- **Sites come from the scene, on both peers.** `SettlementRegistry` reads every `ScenePointOfInterest` whose kind has
  the `Settlement` trait under the scene's "Points of Interest" root, one list per loaded scene (each stacked copy by
  its handle). The root and its sites are in both builds. Nothing about a site travels.
- **Only overrides travel.** `SettlementStates` holds a `SettlementState` per changed site, keyed by scene NAME, so
  every copy of a scene on every scene server shows the same holder. No override means held by the original race
  under the original name. A restored town is stored as `Held` with no holder and no name (`IsRestore`), not deleted,
  so servers polling for changes see the restore. Each change bumps the site's `Revision`; an older state is ignored.
- **The server** keeps the overrides in the database (`world_settlements`, with `settlement_history` as the audit),
  polls for other servers' changes, applies each change to every loaded copy (the town's people respawn as the holder,
  or not at all when sacked) and writes it to each copy's `SettlementSceneState`: one networked object per copy with
  settlements, spawned as the copy opens with the scene's whole set (a client entering later reads it from the spawn)
  and gone with the copy. Its prefab must be in the `NetworkPrefabCollection`.
- **The client** takes the set from the scene's object into `SettlementStates`, reads each loaded scene's sites, and renames what it shows through the core's
  `PlaceNameOverrides`: the world map's and minimap's labels, the waypoint names and the region toast.
- **Names.** An occupier names the town with `SettlementNaming.NameFor`: the generator's point-of-interest request for
  the site's kind, biome and climate variant (from the scene's POI asset), in the holder's race, seeded from the site id
  and the revision; a city request in the race's home biome when the biome is unknown. Only the server draws; the name
  is stored and sent.
- **Service.** `SettlementAccess.ForStanding` maps a standing with the holders' faction to Refused (below
  -`FactionStandingBands.NeutralBand`), Surcharged (inside the band; buying costs `SurchargeMultiplier` more) or Full
  (above it).

## Raids

Every number below is in `RaidRules` (shared) or `RaidServerRules` (server); the server checks every 15 s and steps a
running raid every 0.5 s.

- **Camps.** A camp is a named site with no town people (`CampRegistry`, from the scene's points of interest). Its
  spawners' first sworn allegiance, else its race's faction, is the faction it raids for (`RaidingFactionOf`). Only
  thinking races raid (`RaiderCategories`); settlers (`SettlingCategories`, a race faction) can take a town for
  themselves, everyone else sacks it.
- **Pressure.** Each camp has a strength of 0-1000 in `world_camps`, keyed by (world, scene, site), so every copy of a
  scene and every server share it. A new camp starts at 500 and grows 125 an hour; each of its people killed (and each
  raider) takes 25. Kills are batched and written every 10 s as deltas; the stored row is re-read every 60 s. Clearing
  a camp sets it to 0.
- **Trigger.** At 1000 a camp picks the nearest raidable town within 600 m whose people fight for an enemy faction
  (`TryPickTarget`; capitals never). The raid only starts in a copy where a player is within the town's radius + 120 m,
  and the busiest such copy is chosen. A ruin sacked 6 hours ago is resettled by the nearest held town whose race
  settles, the same way.
- **Claim.** A raid row in `raid_log` claims the town for the whole world: one active raid per town; a claim older than
  the deadline + 5 min is stale and replaced. A refused claim drops the attempt.
- **Muster and march.** 4 + strength / 125 raiders (4-12; a resettlement sends 6 of the source town's guards' kinds)
  spawn in rings at a muster point on the camp's side of the town, form a group and march a NavMesh route
  (`RaidRoute`). Every client in the scene gets a `RaidNoticeBroadcast` at each phase change and on joining.
- **Hold.** The raid holds once a raider is inside the hold radius (30% of the town's radius, at least 12 m). The hold
  advances while raiders are in and no defender is (the town's people, or a player who is not an enemy of the
  holders); otherwise it pauses, never resets. 90 s held wins. All raiders dead is Repelled; 12 min after muster is
  Timed out, and the survivors retreat back along their route.
- **Win.** Settlers occupy the town under a new name in their style (or restore it when they are its original race);
  everyone else sacks it. Outlaw factions (`FactionKind.NonRace`) stay on as squatters: the ruin's guard posts respawn
  as their people (`SettlementOverrideRules.ForSpawn`, garrison only). The change is written as cause `raid` and
  applied to every copy like a staff change.
- **Aftermath.** The town's people are released from their spawners (no respawn owed). Guards fade; of every ten
  civilians three flee to the nearest friendly town (same race or an ally faction, else 120 m away), two are taken
  captive and five fade. A captive is freed by a player who is not their race's enemy standing within 3 m for 3 s
  with no raider or other-race town guard within 15 m: +150 standing with the captive's race, 25 coins. Captives
  left 20 min fade.
- **Rewards.** Players within 3x the hold radius during the raid are participants. A defence that holds gives +200
  standing with the holders and 50 coins to each participant who is not their enemy; a win gives the same with the
  raiders' faction to their allies. Coins are the `Currency` character attribute, credited and saved like corpse loot
  (rolled back if the save is refused); with no such template only standing is given.
- **Shutdown.** A server stopping ends its raids as Abandoned and flushes the pressure it holds.

| Command | What it does |
|---|---|
| `/gm raid list` | The raids running on this server: phase, hold, raiders left, time left. |
| `/gm raid camps` | The camps of the caller's scene: their faction, strength and the town each would raid. |
| `/gm raid log [town]` | The last raids from `raid_log`, all towns or one. |
| `/admin raid start <town>[, camp]` | Start a raid now from the nearest (or named) enemy camp; on a ruin, a resettlement. |
| `/admin raid stop <town>` | End the raid on a town as Cancelled; the raiders vanish, no rewards. |
| `/admin raid camp <camp> <0-1000>` | Set a camp's strength. |

## What the player sees

| Condition | Map label | Map description | Waypoint, region toast |
|---|---|---|---|
| Held | the name | as cut | the name |
| Occupied | the new name | "Held by the &lt;race plural&gt;", then as cut | the new name |
| Sacked | "&lt;name&gt; (ruined)" | as cut | the name |

Only a place inside the settlement's footprint whose baked name holds the settlement's original name is renamed, so a
well or a shrine in a town keeps its own name.

## Core seams it uses

| Seam | What the module does |
|---|---|
| `ScenePointOfInterest`, `ScenePointOfInterestSettings` (core) | Read for the sites, their biome and climate variant. |
| `PlaceNameOverrides` (core) | `SettlementsClient` sets its source to `SettlementPlaceNames.TryResolve`. |
| `ClientServices` (core client) | `SettlementsClient` is a client service: the broadcast handler and the scene hooks. |
| `FactionStandingBands` (core) | The neutral band the service rule is drawn from. |
| `[assembly: GameModule]` | `SettlementsModule` ("settlements"). |

## What stays in the core

The settlements are part of the world: the generator builds them into the scenes, and the scenes keep them whether or
not this module is installed. `PlaceNameOverrides` is the core's seam; without a source every name shows as cut.

## Not yet

Captive coins by the captive's level (the flat amount is paid), a cap on raiders per scene besides the party size,
stock that follows the holder's race, a town's buildings dressed for its holder, and a staff console page.

## Removing it

Delete `Assets/FishMMO/Modules/Settlements` (to check it, follow [the gate](../../README.md#removing-a-module-the-gate)).
Every settlement then stays held by the race it was cut for, under its cut name, and no camp raids. The
`world_settlements`, `settlement_history`, `world_camps` and `raid_log` tables and their services stay in place, unused.

## License

This project is subject to the FishMMO project license.
