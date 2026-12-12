# Factions module

**Short description:** Per-character faction standings, the alliance level between two characters, standings shifted by
kills, the aggression toggle and its lock, and the faction relation in the harm rule, with the factions window and the
faction matrix editor.

| | |
|---|---|
| **Module id** | `factions` (`FactionsModule`) |
| **Assemblies** | `FishMMO.Factions`, `.Server`, `.Client`, `.Tests`, `.RenderScratch`; editor `FishMMO.Shared.Faction.Editor` |
| **Depends on** | The core |
| **Depended on by** | None |
| **Remove together with** | Nothing |
| **Moved** | Out of the core |

## Folders

```
Assets/FishMMO/Modules/Factions/
├── Runtime/    FishMMO.Factions          FactionController (a CharacterPart on every character), Faction, IFactionStandings,
│                                         FactionTemplate (+ StartingRaces), FactionMatrix (+ Template), FactionHarmRelation,
│                                         FactionBroadcasts, AddFactionAction, HasFactionCondition, FactionEventData,
│                                         FactionAmountValue, FactionsModule
├── Server/     FishMMO.Factions.Server   FactionSystem (+ asset: the aggression request), FactionPersistence (save
│                                         participant), FactionCreationContributor (starting standings)
├── Client/     FishMMO.Factions.Client   UITKFactions + UIFactions.prefab/uxml/uss
├── Editor/     FishMMO.Shared.Faction.Editor   FactionMatrixEditor, FactionDashboardCategories; RenderScratch/
├── Templates/                            The faction templates and FactionMatrix.asset
├── Tests/      FishMMO.Factions.Tests
└── README.md
```

## Core seams it uses

| Seam | What the module does |
|---|---|
| `IFactionController` (core contract) | `FactionController` implements it: alliance level and colour, aggression, setting a standing by id. Without the module a character has none. |
| `[assembly: CharacterPart]` | `FactionController` is added at wake to every `BaseCharacter`; no prefab carries it. Its standings and aggression state ride the spawn payload (`factions.standings`). |
| `[assembly: HarmRelation]` | `FactionHarmRelation` (order 400): standing and the aggression toggles decide who may harm whom. |
| `[assembly: CharacterPersistence]` | `FactionPersistence` over `character_factions`. |
| `[assembly: CharacterCreationContributor]` | `FactionCreationContributor`: the starting standings of the race's faction. |
| `SceneServer_Systems` label | `FactionSystem.asset` (the aggression toggle request). |
| `ClientWorldGUI_Panels` label | `UIFactions.prefab`; the Factions key still opens it by name. |
| `IDashboardCategoryProvider` | `FactionDashboardCategories`: the Dashboard's Factions and Faction Matrix pages. |
| `[assembly: GameModule]` | `FactionsModule` ("factions"). |

## What stays in the core

`IFactionController` and `FactionAllianceLevel`; an NPC's race (`NPC.RaceTemplate`, in its own payload) and its
`IsAggressive` flag; the harm rule itself (`HarmRule`, `IHarmRelation`); `ArenaTeamRegistry`, which decides sides inside
an arena; and `CharacterDamageController`, which calls `AdjustFaction` on a kill.

## Removing it

Delete `Assets/FishMMO/Modules/Factions` (to check it, follow [the gate](../../README.md#removing-a-module-the-gate)).
Characters then have no standings, there is no aggression toggle, and the harm rule decides without the faction
relation. The `character_factions` table and its rows stay in place, unused.

## Reference

### Standings

Each `Faction` holds one `int Value`, clamped to `[FactionTemplate.Minimum, FactionTemplate.Maximum]` (`-10000`,
`10000`). Neutral is a band, not a point: from `-FactionTemplate.NeutralBand` to `+NeutralBand` (`2500`) inclusive, so a
character can become neutral to a faction without landing on one exact number. `FactionController` keeps four
dictionaries: `Factions` (all), `Allied` (`> NeutralBand`), `Neutral` (within the band) and `Hostile` (`< -NeutralBand`);
a change moves the faction between groups. `GetAllianceLevelForStanding` is the one statement of that partition.

- `SetFaction(templateID, value, skipEvent)` sets a value; `Add(template, amount)` adds to it. Both return early for an
  NPC, mark the row changed (`Faction.MarkChanged()` sets `PersistenceDirty` and bumps `Version`), and raise
  `IFactionStandings.OnUpdateFaction` unless `skipEvent` is set. `skipEvent: true` is the restore path and leaves the
  row clean.
- `MarkPersisted(version)` refuses to clear a row that changed while its write was in flight.

### A faction's races

A faction lists the races that start in it (`FactionTemplate.StartingRaces`); `FactionTemplate.InitialFor(race)` answers
the other way round. Every race is in exactly one faction: a race's NPCs take that faction's side, and a player of the
race starts with its standings. A new character starts allied at `Maximum` with its faction's `DefaultAllied`, neutral
with `DefaultNeutral`, hostile at `Minimum` with `DefaultHostile` (`FactionCreationContributor`).

**Standings added since creation.** On load (`FactionPersistence.Apply`), after the stored rows,
`FillMissingStartingStandings` gives a player its race faction's starting standing for every faction it holds nothing
for (a faction added later, or a race that started in none). These are installed as restored, so nothing is written until
the standing moves. Without it an NPC of a new enemy faction saw the player as its enemy while the player saw the NPC
as neutral.

### The faction roster

The world has a few factions, not one per race (`FactionRosterBuilder`, editor; **FishMMO > Factions > Build Faction
Roster**, or `-executeMethod FishMMO.Shared.FactionRosterBuilder.BuildBatch`). Its tables give every faction an
alignment (`FactionTemplate.Alignment`: Good, Neutral, Evil) and its races, plus the alliances and enmities lore sets
pair by pair:

| Alignment | Factions |
|---|---|
| Good | Kingdom of Men, Highborn Nations, Lords of the Deep, Celestial Host |
| Neutral | Sanctuary, Free Peoples, Sea Kingdoms, Fey Courts, Giant Kin, Dragonflights, Elemental Planes, Wild Beasts |
| Evil | Orc Horde, Undead Legion, Infernal Pact, Underdark Dominion, Aberrant Deep, Unseelie Court, Chaos Warbands |

Relations start from alignment (`FactionTemplate.RelationFor`: Good and Evil are enemies, everything else neutral, a
faction its own ally); `FactionRosterBuilder.Alliances` and `.Enmities` override pairs (men, elves, dwarves and the
Celestial Host allied; Highborn and the Fey Courts; Kingdom of Men and the Free Peoples; the Orc Horde and the Chaos
Warbands; the Underdark and the Infernal Pact; Seelie against Unseelie, dragons against giants and dwarves, and so on).
Sanctuary is neutral to all. A build writes the faction assets (registering new ones in `Shared_Static_Permanent`), each
faction's `StartingRaces`, the matrix and every faction's default sets, and refuses (saving nothing) when any race is in
no faction or two. A new race must be added to the tables. Existing factions are never renamed: a faction's ID is a hash
of its asset name, and every character's stored standing is keyed by it.

**NPCs derive their roster.** An NPC never changes faction, so both peers build its table from its race's faction
(`InitializeTemplateFactions`, from `InitializeOnce` on the server and `ReadPayload` on a client) instead of sending it.
`FactionsAreTemplateDerived` reports which case a controller is in. A pet is the exception: `CopyFrom` installs its
owner's standings, which clears the flag, and its roster travels like a player's.

### Alliance level

`GetAllianceLevel(other)` resolves, in order:

1. **Arena:** inside an arena the match's teams decide (`ArenaTeamRegistry`).
2. **Same side:** a pet answers as its owner (`HarmRule.Principal`); an owner and its pets are allies.
3. **Party, guild:** the same party or the same guild (through the core `IPartyController` / `IGuildController`) is Ally.
4. **Wildlife:** wildlife stands outside the factions: Neutral, or Enemy when an aggressive NPC meets a player's side
   (an aggressive monster does not hunt deer).
5. **Same side:** two NPCs answering to no player (a pet or hireling answers as its owner) are allies when they share a
   faction, or, when neither race has one, a race (`AreOneNpcSide`).
6. **Aggressive NPC:** an aggressive NPC (`NPC.IsAggressive`, read through `IFactionController.IsAggressive`) is Enemy to
   a player's side. Between two NPCs only when exactly one is aggressive (`AggressionMakesEnemies`): a monster goes for
   townsfolk and guards, two aggressive NPCs leave each other to their factions. A player's aggression toggle
   (`AggressionEnabled`) does not change the alliance level: it only lets the harm rule allow hits on a Neutral
   (`FactionHarmRelation`, order 400).
7. **NPC:** the NPC's race faction is in this character's `Hostile` set → Enemy.
8. **Player:** the other player is allied (past the neutral band) with one of this character's hostile factions → Enemy.
9. Otherwise Neutral.

`GetStandingAllianceLevel` is the same without the aggression steps; `GetDisplayedAllianceLevel` is what nameplates
show. `GetAllianceLevelColor` gives green (Ally), sky blue (Neutral) and red (Enemy).

### Kills

`CharacterDamageController` calls `AdjustFaction(defender, 0.01, 0.01)` on a kill:

- **NPC killed:** for each of its race faction's `DefaultAllied` the killer loses `Maximum × 1%`; for each
  `DefaultHostile` the killer gains `Maximum × 1%`.
- **Player killed:** the killer loses 1% of the victim's value with each of the victim's allied factions and gains 1%
  of it with each hostile one.

### Aggression

`TrySetAggression` turns a player's toggle on or off (server only). Turning it off is refused for
`AggressionLockSeconds` (300 s) after the character, with aggression on, hit or killed something or was hit; without the
lock a player could strike, turn aggression off and be out of reach of the retaliation. `AutoAggressionAttacks` (3)
different attack casts refused at the same character within `AutoAggressionWindowSeconds` (10 s), which only aggression
would have let land, turn it on. The state reaches peers in the spawn payload and in `FactionAggressionStateBroadcast` /
`FactionAggressionLockBroadcast`.

### On the wire

The payload is framed by a byte count, so `ReadPayload` can resynchronise after rejecting one (every behaviour on an
object shares one unframed buffer). It writes the race template ID (unpacked) and a derived-roster flag; an owned roster
is written per receiver: the **owner** gets exact `Int32` standings, **everyone else** one sign byte per entry.

Changes go to the owner as `FactionUpdateBroadcast` / `FactionUpdateMultipleBroadcast` (exact values) and to observers
as `CharacterObserverFactionUpdateBroadcast` (a sign, -1, 0 or +1, sent only when a standing crosses an edge of the
neutral band). An observer installs `ObserverStandIn(sign)`, a value just past the band on the sign's side, so the
sign files into the right table. The only
observer-side reader of a peer's standings is the alliance check, which needs only the sign, and the exact value would
hand a packet-inspecting client a peer's progression. The flush subscribes to `TimeManager.OnTick` only while something
is dirty.

### The faction matrix

`FactionMatrixTemplate` holds a `FactionMatrix` (a flat `Count × Count` array of `FactionAllianceLevel`), filled by the
roster build. In its inspector (`FactionMatrixEditor`) edits are mirrored, the diagonal is always Ally, and **Rebuild
Factions** writes the matrix back into each template's `DefaultAllied`, `DefaultNeutral` and `DefaultHostile`. A hand
edit there lasts until the next roster build; a lasting change belongs in the builder's tables.

## License

This project is subject to the FishMMO project license.
