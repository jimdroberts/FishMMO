# Factions module

**Short description:** A faction for every race and a few outlaw banners, grouped into kin and placed in a shared
affinity space; relations between factions worked out from that data rather than authored; per-character earned
standings, the alliance level between two characters, standings shifted by kills, the aggression toggle and its lock,
and the faction relation in the harm rule, with the Factions window and the roster builder.

| | |
|---|---|
| **Module id** | `factions` (`FactionsModule`) |
| **Assemblies** | `FishMMO.Factions`, `.Server`, `.Client`, `.Tests`, `.RenderScratch`; editor `FishMMO.Shared.Faction.Editor` |
| **Depends on** | The core |
| **Depended on by** | None (NPCs & AI and World Design hand it an allegiance through core types only) |
| **Remove together with** | Nothing |
| **Moved** | Out of the core |

## Folders

```
Assets/FishMMO/Modules/Factions/
├── Runtime/    FishMMO.Factions          FactionController (a CharacterPart on every character), Faction, IFactionStandings,
│                                         FactionTemplate, FactionKinTemplate (+ FactionKinBond, FactionBond, FactionKind),
│                                         FactionRelations, FactionHarmRelation, FactionBroadcasts, AddFactionAction,
│                                         HasFactionCondition, FactionEventData, FactionAmountValue, FactionsModule
├── Server/     FishMMO.Factions.Server   FactionSystem (+ asset: the aggression request), FactionPersistence (save
│                                         participant)
├── Client/     FishMMO.Factions.Client   UITKFactions (the ledger), FactionCloudView (the affinity cloud),
│                                         UIFactions.prefab/uxml/uss
├── Editor/     FishMMO.Shared.Faction.Editor   FactionRosterBuilder, FactionDashboardCategories; RenderScratch/
├── Templates/  Kin/ (the kin groups), Races/ (one faction per race), NonRace/ (the outlaw banners)
├── Tests/      FishMMO.Factions.Tests
└── README.md
```

## Core seams it uses

| Seam | What the module does |
|---|---|
| `IFactionController` (core contract) | `FactionController` implements it: alliance level and colour, aggression, setting a standing by id, the NPC allegiance (`SetAllegiance`, `AllegianceTemplate`). Without the module a character has none. |
| `[assembly: CharacterPart]` | `FactionController` is added at wake to every `BaseCharacter`; no prefab carries it. Its state rides the spawn payload (`factions.standings`). |
| `[assembly: HarmRelation]` | `FactionHarmRelation` (order 400): standing and the aggression toggles decide who may harm whom. |
| `[assembly: CharacterPersistence]` | `FactionPersistence` over `character_factions`: earned rows, and one row per group a character's kills have moved, under the group's ID. |
| `SceneServer_Systems` label | `FactionSystem.asset` (the aggression toggle request). |
| `ClientWorldGUI_Panels` label | `UIFactions.prefab`; the Factions key still opens it by name. |
| `Shared_Static_Permanent` group and label | Every faction template, at the address `Faction/<name>`. Kin groups need no entry: they travel as dependencies of the factions that use them. |
| `IDashboardCategoryProvider` | `FactionDashboardCategories`: the Dashboard's Factions and Faction Kin Groups pages (under Character). |
| `[assembly: GameModule]` | `FactionsModule` ("factions"). |

## What stays in the core

`IFactionController` and `FactionAllianceLevel`; an NPC's race (`NPC.RaceTemplate`, in its own payload) and its
`IsAggressive` flag; the harm rule itself (`HarmRule`, `IHarmRelation`); `ArenaTeamRegistry`, which decides sides inside
an arena; `DungeonRunRegistry`, which says when a dungeon is completed; and `CharacterDamageController`, which calls
`AdjustFaction` on a kill. A spawner's allegiance
(`NPCSpawnableSettings.Allegiance`, NPCs & AI) and a site's camp allegiance (`PointOfInterestAllegiances`, World Design)
are typed as the core `CachedScriptableObject`, so neither module references this one.

## Removing it

Delete `Assets/FishMMO/Modules/Factions` (to check it, follow [the gate](../../README.md#removing-a-module-the-gate)).
Characters then have no standings, there is no aggression toggle, and the harm rule decides without the faction
relation. A spawner's `Allegiance` is ignored. The `character_factions` table and its rows stay in place, unused.

## Reference

### Concepts

- **Faction** (`FactionTemplate`). Something a character holds a standing with. Two kinds (`FactionKind`):
  - **Race:** every race is its own faction, named as the race (285 of them). `StartingRaces` lists exactly that one
    race; `FactionTemplate.InitialFor(race)` answers the other way round. A player of the race is judged as it and
    starts from its relations; the race's NPCs fight for it.
  - **Non-race:** an outlaw banner whose members come from any race (12: Brigands, Corsairs, Smugglers' Ring, Cults,
    Thieves' Guild, Slavers, Assassins' Order, Free Companies, Witch Covens, Reavers, Poachers, Grave Robbers). No race
    starts in one; an NPC fights for one only when a spawner swears it to it (see
    [Outlaw allegiances](#outlaw-allegiances)).
- **Kin group** (`FactionKinTemplate`). A family of factions: 27 of them, 26 for the races (Realms of Men, Highborn
  Nations, Lords of the Deep, Orc Horde, Undead Legion and so on) and **Lawless** for the non-race factions. A kin gives
  its factions a centre in affinity space, a colour and heading in the Factions window (`Color`, `DisplayOrder`), a
  disposition, and the lore bonds between whole families. Kills move a character's name with whole kin groups
  (see [Kills](#kills)).
- **Affinity** (`FactionTemplate.Affinity`, a `Vector3Int`, each axis -100..100): x Order (+) .. Chaos (-), y
  Civilised (+) .. Wild (-), z Light (+) .. Dark (-). Factions close together get on; factions far apart do not. A race
  faction sits near its kin's `Centre`, moved by up to `FactionRosterBuilder.Spread` (14) on each axis by a hash of the
  race's name, so kin neighbours are close allies without all being one point.
- **Bonds** (in standing units, added to a relation): `FactionKinTemplate.Bonds` between two kin groups (Seelie against
  Unseelie, men with elves and dwarves, dragons against giants); `FactionTemplate.Bonds` from a faction to another
  faction or to every faction of a kin (`FactionBond`: Elf against Dark Elf, the Cults with the Infernal Pact, the
  Brigands against the Realms of Men). Either side may declare a bond; declare it on one side only.
- **Disposition** (in standing units): `FactionKinTemplate.Disposition` and `FactionTemplate.Disposition` are added to
  every relation with a faction of another kin. Lawless sits at -4000, which makes the outlaws hostile to nearly
  everyone outside their kin; a non-race faction's own disposition adjusts that (Free Companies +4000, Slavers -2000).
- **NeutralToOthers** (`FactionKinTemplate`): every relation with another kin is scaled into the neutral band. Only the
  Sanctuary (golems, guardians and living statues) uses it.

### Standings

A standing is an `int` clamped to `[FactionTemplate.Minimum, FactionTemplate.Maximum]` (`-10000`, `10000`). Neutral is a
band, not a point: from `-FactionTemplate.NeutralBand` to `+NeutralBand` (`2500`) inclusive. Above it is allied, below
it hostile (`FactionController.GetAllianceLevelForStanding`, `FactionRelations.LevelForScore`).

Every character has a standing with every faction, but only a few are stored:

- **Earned** (`IFactionStandings.Factions`, a `Faction` row per faction): what the character has changed by play.
  `Add(template, amount)` starts from the current standing, earned or derived, so the first kill against a faction
  creates its row from the derived value. `SetFaction(templateID, value, skipEvent)` sets one. Both refuse for an NPC,
  mark the row changed (`Faction.MarkChanged()` sets `PersistenceDirty` and bumps `Version`), and raise
  `IFactionStandings.OnUpdateFaction` and the `OnFactionChangeTriggers`; `skipEvent: true` is the restore path and
  leaves the row clean. `MarkPersisted(version)` refuses to clear a row that changed while its write was in flight.
- **By group** (`IFactionStandings.GroupStandings`, a `FactionGroupStanding` per kin group): what the character's kills
  have done, added to the standing with every faction in the group. 27 numbers at the most.
- **Derived**: every other standing is the relation between the character's **baseline faction** and that faction
  (`FactionRelations.BaselineStanding`). `GetStanding(faction)` is the earned row if there is one, else this, plus
  the group's number, held to ±10000. `SetFaction` and `Add` allow for the group's number, so they mean the standing.

| Character | Own faction (`OwnFaction`: fights for, judged as) | Baseline faction (unearned standings) | Stored or sent |
|---|---|---|---|
| Player | Its race's | Its race's | Earned rows only |
| Ordinary NPC | Its allegiance if sworn to one, else its race's | Its own faction | Nothing (`FactionsAreTemplateDerived`) |
| Pet or hireling | Its race's | Its owner's (`CopyFrom` installs the owner's rows and baseline) | The copied rows, like a player's |

So a new character writes no faction rows at creation, a faction added later needs no backfill (every character simply
derives a standing with it), and the `character_factions` table holds only what players have done. A stored row of a
faction that no longer exists is dropped on load (it stays in the table).

### Relations

`FactionRelations` works out how any two factions stand from the template data alone; no matrix is authored. For two
different factions `a` and `b`:

```
score  = 10000 - 85 × distance(a.Affinity, b.Affinity)          (distance to a hundredth, integer arithmetic)
if a and b are of different kin:
score += kin bond(a.Kin, b.Kin)
       + a.Disposition + b.Disposition + a.Kin.Disposition + b.Kin.Disposition
score += faction bond(a, b)                                        (to b itself, else to b's kin; either side)
relation = Soften(score)
if different kin and either kin is NeutralToOthers:  relation = relation × 2400 / 8000
```

A faction's relation with itself is `BaselineLimit` (8000). **Softening** (`Soften`) keeps a sum up to `Knee` (6000)
either way as it is; beyond that it squeezes the rest so that `SoftSpan` (16000) lands on `BaselineLimit` (8000), and
nothing passes it. So no derived standing goes past ±8000: the last 2000 each way is earned only, and the strongest
bonds still differ rather than all piling onto one value.

Before bonds and dispositions, distance alone reads roughly as: up to about 47 units apart is a full ally (6000 and
more), up to 88 allied, 88 to 147 neutral, beyond 147 hostile, and beyond about 188 at -6000 or worse. Races of one kin
sit within about 48 units of each other, so kin-mates start allied unless a bond says otherwise.

The relation is the standing a member of one faction starts with toward the other, and it is symmetric. The table for
every loaded faction is built once, on first use after a faction loads or unloads, into an immutable snapshot shared by
every thread. The arithmetic is integer (the one square root is of an exact integer), so the server and every client
derive the same table from the same assets and nothing about relations travels.

`FactionRelations.StrongestAllies(f)` and `StrongestEnemies(f)` give up to `StrongestCount` (6) of a faction's closest
allies (relation above the neutral band, best first) and worst enemies (below it, worst first), for the staff command.

`FactionRelations.GroupScore(a, b)` is how two kin groups stand: the average relation over every pair of their factions
(a group and itself: 8000). Kills go by it.

### Alliance level

`GetAllianceLevel(other)` resolves, in order:

1. **Arena:** inside an arena the match's teams decide (`ArenaTeamRegistry`).
2. **Outright relations:** any harm relation that decides an alliance on its own (`HarmRule.TryResolveAlliance`: a
   duel's two sides are enemies while it is fought).
3. **Same side:** a pet or hireling answers as its owner (`HarmRule.Principal`); an owner and its pets are allies.
4. **Party, guild:** the same party or the same guild (through the core `IPartyController` / `IGuildController`) is Ally.
5. **Wildlife:** wildlife stands outside the factions: Neutral, or Enemy when an aggressive NPC meets a player's side
   (an aggressive monster does not hunt deer).
6. **One NPC side:** two NPCs answering to no player are allies when they share an own faction (allegiance, else race's
   faction), or, when neither has a faction, a race (`AreOneNpcSide`). A brigand camp's human and orc members are one
   side; a human bandit and a human town guard are not.
7. **Aggressive NPC:** an aggressive NPC (`NPC.IsAggressive`) is Enemy to a player's side. Between two NPCs only when
   exactly one is aggressive (`AggressionMakesEnemies`): a monster goes for townsfolk and guards, two aggressive camps
   leave each other to their factions. A player's aggression toggle does not change the alliance level: it only lets
   the harm rule allow hits on a Neutral (`FactionHarmRelation`).
8. **Standings** (`StandingsMakeEnemies`), asked of each side's principal:
   - two NPCs: Enemy when their own factions' relation is hostile;
   - a player and an NPC: Enemy when the **player's** standing with the NPC's own faction is hostile, whichever side
     asks. A player who has earned a faction's goodwill is left alone by its members even when the player's race is
     their enemy, and one who has made it an enemy is attacked whatever their race;
   - two players: Enemy when their **sides** are hostile (see [Two players](#two-players)).
9. Otherwise Neutral. Standings never make an Ally at this level: allies come from steps 3, 4 and 6.

`GetStandingAllianceLevel` is the same without the aggression steps; `GetDisplayedAllianceLevel` is what nameplates
show: a player whose aggression is on reads as Enemy to everyone but their companions, and anyone whose standing
(`StandingBetween`) is above the neutral band reads as Ally. That Ally is for show. Who may harm or heal whom asks
`GetAllianceLevel`, which says Neutral. `GetAllianceLevelColor` gives
the colour-vision palette's friendly, neutral and hostile colours, or an arena team's colour.

`GetAllianceReason` gives the displayed level together with the rule that decided it (`AllianceCause`) and, for a
standing, the faction and the number. The target frame prints it under the name: "Your standing with Elf: -4,200" (an
NPC), "Sides with Celestial, Seraph and 4 more (+6,180 to you)" (a player), "In your party", "Their aggression is on".
The rules name their cause as they decide, so the line always explains the badge.
An aggressive NPC reads "Attacks on sight", and its faction's number follows only when that is negative: it attacks
whatever the standing, and a positive number beside "Enemy" would contradict the badge.

### Two players

A player's standings change with every kill, so two players are judged by the factions each stands with **now**
(`FactionSide`), not by the race either began as. A player's side is:

- their race's faction while they are still allied with it, counted twice as much as all the rest together
  (`FactionSide.HomeWeightFor`; at least 6);
- every faction they have become allied with that their race is not, counted once each.

Two sides stand toward each other as their factions do (`FactionRelations`), averaged by weight and shifted by
`DeedShift` (5000) for each band a player has personally moved with one of the other's factions. The lower of the two
directions counts. So:

- players who have earned nothing stand exactly as their races do;
- an orc who keeps killing orcs loses the horde, stands with no one for a while (an outcast: neutral to most players and
  an enemy of orcs), then joins the side of the horde's enemies and reads as an ally to their players;
- a soldier fighting their race's enemies stays on their race's side;
- whoever has made an enemy of the elves is an elf player's enemy whatever side they are otherwise on.

Only the band of an earned row (allied, neutral, hostile) and the coarse group numbers (steps of 2500) are read, never
exact values, because that is all a client is told about another player. The server and every client work the answer out from what they already hold.

An **NPC** has no side to change: its standings are fixed, and it always fights for its race's faction or the one a
spawner swore it to.

### Outlaw allegiances

An NPC's own faction is its race's unless a spawner swears it to a non-race faction:

- **On a spawner:** `NPCSpawnableSettings.Allegiance` (NPCs & AI). `OnSpawned` calls
  `IFactionController.SetAllegiance` before the network spawn, and the allegiance's ID rides the spawn payload. The race
  (`FactionOverride` or the prefab's) stays the model and the name: a human bandit is drawn as a human and sides with
  the Brigands. Anything that is not a faction template is ignored; empty means the race's own.
- **From a cut:** World Design fills it for a hostile site's camp spawners (its pack and elite, not its beasts) by the
  site's kind, or its template for a keep or tower (`PointOfInterestAllegiances`): Brigands, Corsairs, Smugglers' Ring,
  Cults, Witch Covens and Reavers have sites; the table is in the World Design README, *Camp allegiances*. The faction is loaded by path
  from `Templates/NonRace/`; a missing asset is a warning and a note on the site, and the camp keeps its race's side.
  Spawners already in a scene keep what they were cut with until the next cut.
- The other non-race factions have no site kind: set them on a spawner by hand.

A sworn NPC is judged as its allegiance everywhere: one NPC side with the rest of its banner, hostile to whatever its
banner is hostile to, and killing it moves standing with the banner, not with its race.

**How far NPCs look.** An NPC's enemy sweep (`BaseAIState.SweepForEnemies`) notices a character its alliance level
makes an Enemy (faction or aggression) only within `min(DetectionRadius, BaseAIState.MaxFactionAcquireRadius)`
(`20` m). Every NPC fights every side its faction is at war with, so a long reach would empty the roads and draw
neighbouring sites into one endless brawl. Only acquisition is capped: an engaged target is kept to the leash ranges, an
attack still provokes through the threat path, and wildlife and a town guard's ward keep their own reach.

### Kills

`CharacterDamageController` calls `AdjustFaction(defender, 0.01, 0.01)` on the credited killer (a pet's or hireling's
kill credits its owner). It does nothing for an NPC killer or a wildlife victim.

A kill moves **kin groups**, never single factions, and every faction follows its group. `v` is the group of the victim's
own faction (its allegiance, else its race's):

- the killer loses `Maximum × 1%` (100) with `v`;
- with every group allied with `v` (`GroupScore` above the neutral band) the killer loses `100 × score / 8000`;
- with every group hostile to `v` the killer gains `100 × -score / 8000`;
- groups neutral to `v` do not move.

Who the killer is makes no difference. An orc who kills an orc loses 100 with the Orc Horde and gains 53 with the
Highborn Nations (elves) and 48 with the Realms of Men, from the first kill.

**A player killed counts as the side they are on now** (`FactionSide`, see [Two players](#two-players)), not as their
race. The moves above are worked out for every group on that side and averaged by weight (`FactionSide.KillShift`), so
killing an orc who went over to the elves costs the elves' goodwill and pleases the horde. A player still on their race's
side alone counts exactly as an NPC of it. An outcast is on no side, and killing one moves nothing. A pet counts as its
own faction.

**Arenas and duels move nothing.** No kill in an arena scene counts (`ArenaTeamRegistry.IsArena`), nor one between the
two sides of a duel: any pair whose alliance a harm relation decides outright (`HarmRule.TryResolveAlliance`). Someone
else killing a duellist is a kill like any other.

**Kills wait for the end of the fight.** While the killer is flagged `IsInCombat` the moves are only added up
(`FactionGroupStanding.Pending`). `SettleKills` puts them into effect when the flag clears (the fight times out, or the
character dies), so nobody changes sides in the middle of a fight. A kill made out of combat counts at once. A save taken
mid-fight writes the number with the held kills in it, so a logout or a crash loses none.

**A dungeon's kills count only when it is completed, and only for who is there.** While a dungeon is under way
(`DungeonRunRegistry`) they are tallied with the run (`DungeonKillLedger`), not with the character: nothing is sent,
saved or watched per tick. On completion each player standing in the dungeon gets their whole tally at once, or at the end
of the fight they are still in. Whoever has left gets nothing, and neither does anyone when the dungeon closes unfinished
or the server stops. A player who comes back to the same run before the end, after a lost connection or a walk outside,
still has their tally. What completes a dungeon is its content: put `CompleteDungeonAction` on the final boss's On Killed
triggers (or a lever, or a chest). A dungeon with none is never completed, and its kills never count.

**What it costs.** Whatever a fight, or a dungeon, killed: one message of three bytes per group moved to the owner, one to observers only
if a coarse number changed, and at most one row per group in a save. With today's groups a kill moves 16 as a rule and 24
at the most. A number at the end of its range (±18000) writes nothing more.

### Aggression

`TrySetAggression` turns a player's toggle on or off (server only). Turning it off is refused for
`AggressionLockSeconds` (300 s) after the character, with aggression on, hit or killed something or was hit; without the
lock a player could strike, turn aggression off and be out of reach of the retaliation. `AutoAggressionAttacks` (3)
different attack casts refused at the same character within `AutoAggressionWindowSeconds` (10 s), which only aggression
would have let land, turn it on. The state reaches peers in the spawn payload and in `FactionAggressionStateBroadcast` /
`FactionAggressionLockBroadcast`.

### On the wire

Relations never travel: every peer derives them. An NPC's faction block is one byte: its standings follow from its race,
which its own block carries. One sworn to a non-race faction adds that faction's ID (five bytes). A character with
standings of its own (a player, a pet) writes a zero byte and a framed block. The block is framed by a byte count (so `ReadPayload` can
resynchronise after rejecting one) and carries the allegiance ID, the aggression toggle, the lock end (owner only, else
0) and a derived flag. An owned roster (a player, a pet) adds its baseline faction
ID, a shape byte and the earned rows: exact `Int32` standings for the **owner**, one sign byte per row for **everyone
else**. Changes go to the owner as `FactionUpdateBroadcast` / `FactionUpdateMultipleBroadcast` (exact values) and to
observers as `CharacterObserverFactionUpdateBroadcast` (-1, 0 or +1, sent only when a row's sign differs from what the
observer holds, the baseline's sign for a row it was never sent). An observer installs `ObserverStandIn(sign)`, a value
just past the band on the sign's side: the player rule needs only the sign, and the exact value would hand a
packet-inspecting client a peer's progression. The flush subscribes to `TimeManager.OnTick` only while something is
dirty or kills are waiting for a fight to end (not for a dungeon).

The group numbers follow the rows in the block (place and `Int16` for the owner, place and whole steps of 2500 for
everyone else) and change by `FactionGroupStandingsBroadcast` and `CharacterObserverFactionGroupBroadcast`, once per
fight or dungeon. A group travels as its place in `FactionRelations.Groups`, one byte.

### Telling the player

When a message moves the owner's standings (a fight's kills settling, a completed dungeon, a quest), the owner's client
compares them before and after (`FactionController.ApplyAndReport`) and raises `IFactionStandings.OnStandingsReported`
once; nothing extra travels. `StandingsNotice` shows it: a toast naming the three groups that moved furthest, a system
line in chat with up to ten, and a line for factions that became hostile, neutral or allied. Standings a spawn brings are
not announced.

### ECA

`AddFactionAction` (server only) adds an amount to the initiator's standing with a faction, from its current standing.
`HasFactionCondition` passes when the character's standing with a faction, earned or derived, is at least
`MinimumStanding` (default `NeutralBand + 1`: allied), so every member of an allied race passes without earning
anything. `FactionAmountValue` and `FactionEventData` carry a change to the faction triggers.

### The Factions window

`UITKFactions`: a ledger of every faction (a virtualized list, the character's own faction left out) in four tabs,
Allied, Neutral and Hostile race factions by the character's standing and the Non-race factions whatever it is, with a
search over faction and kin names and a row per faction showing its kin, a standing bar and the signed standing
(-10,000 to +10,000). The card under it names what a standing nobody has earned is made of: affinity, lore and
temperament, in the same points.

Beside it `FactionCloudView` draws every faction at its place in affinity space, the character's baseline faction as a
gold star in the middle and non-race factions as diamonds. Fitted, it shows the whole cloud, and selecting or hovering a row turns it
until the line to that faction lies across the screen, so its distance reads straight off it. The wheel and the buttons
zoom up to `MaxZoom`, a left drag turns and a right or middle drag moves the view. Zoomed in, factions are named where
there is room, hovering a row no longer turns the view, and selecting one brings it to the middle.

### Building the roster

**Build roster** on the Dashboard's **Faction Groups** page (or `-executeMethod FishMMO.Shared.FactionRosterBuilder.BuildBatch`,
which exits 0 on success and 1 on any error) builds the world's factions from the tables in `FactionRosterBuilder`:
`Kins` (each kin's centre, colour, description and races; `Lawless` last), `NonRace`, `KinBonds`, `FactionBonds` and
`FactionKinBonds`. It:

- refuses, saving nothing, when any race asset is in no kin or in two, a table names a race, kin or faction that does not
  exist, or a non-race faction shares a name with a race;
- creates or updates the kin assets in `Templates/Kin`, one faction per race in `Templates/Races`, the non-race factions
  in `Templates/NonRace`, and sets the tables' bonds;
- registers every faction it **creates** in the `Shared_Static_Permanent` group and label, at the address
  `Faction/<name>` (a race faction has its race's name, and the race's own template already holds the bare address);
- deletes the assets of the earlier roster (`FactionRosterBuilder.Retired`), and keeps, with a log line, any faction
  asset the tables do not name (an error if it has no kin).

**Hand tuning survives.** The tables seed new assets only: an existing group keeps its temperament and bonds, and an
existing faction its group, affinity, bonds and description. So what is authored on the Faction Groups page or in the inspector is
not undone by the next build.

#### The Faction Groups page

The Dashboard's **Faction Groups** page (under Character) shows every kin group against every other: the average relation between them, in
hundreds, which is exactly what a kill goes by. The victim's row is what a kill does: green groups are lost, red ones
gained, grey ones unmoved. Pick a cell to change:

- the **bond** between the two groups;
- either group's **temperament** (`Disposition`) and **Neutral to others**;
- **which group a faction is in**. Moving one gives it a place near its new group's centre, since relations follow from
  where a faction is.

It also makes new, empty groups. Edits go to the assets, with undo; **Save** writes them to disk and **Check** runs the
faction validation. The game and the server must be built from the same assets, as for any faction change.

**Never rename a faction.** A faction's ID is a hash of its asset name and every stored standing is keyed by it. The same goes for a kin group: characters' numbers with it are stored
under the hash of its name, in the same table.

#### Adding things

- **A race:** add it to a kin's race list in `FactionRosterBuilder.Kins` and build. A new race in no kin fails the build.
- **A non-race faction:** add a `NonRaceSpec` to `FactionRosterBuilder.NonRace` (name, affinity, disposition,
  description) and build. Or create one by hand (**Create > FishMMO > Character > Faction > Faction**): set Kind to
  NonRace, a kin, an affinity, then add it to the `Shared_Static_Permanent` group with the `Shared_Static_Permanent`
  label and the address `Faction/<name>`. Either way every relation follows from the asset, and the window and every
  rule pick it up. To have a site kind's camps fight for it, add the kind to `PointOfInterestAllegiances`.
- **A kin group:** add a `KinSpec` to `FactionRosterBuilder.Kins` (its place in the list is its `DisplayOrder`) and
  build, or create one by hand (**Create > FishMMO > Character > Faction > Kin Group**) and point factions at it; it
  needs no Addressables entry.
- **A bond:** add a row to `KinBonds` (kin to kin), `FactionBonds` (faction to faction) or `FactionKinBonds` (faction to
  a whole kin), in standing units, positive for friends and negative for foes, and build; or add it in the inspector
  of the kin or faction.

The Dashboard's **Factions** and **Faction Kin Groups** pages (under Character) list and edit the assets.

## License

This project is subject to the FishMMO project license.
