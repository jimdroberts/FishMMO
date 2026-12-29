# How a dungeon is laid out

A dungeon is put together in three steps, and each step can be read and changed on its own.

| Step | What it decides | Where it is written |
| --- | --- | --- |
| Flow | Which rooms there are, what each is for, what locks what, where the loops close | `Generation/Layout/DungeonGenerator.Flow.cs`, `DungeonFlow.cs` |
| Rooms | What each room is: a **room preset**, drawn as a small text map, turned, mirrored and stretched to fit | `Generation/Layout/Rooms` |
| Pieces | What it is built of: the kit of the biome, or a sculpted skin for caves and open ground | `Generation/Geometry`, `Generation/Sculpt`, `Editor/Kit` |

The first two know nothing of biomes, and the third knows nothing of rooms. So a new room is a few lines of text, works in every biome that can build it, and a new biome costs materials and a list.

## Styles

A style is a manner of laying out. Every ready-made dungeon names one, or mixes kits and keeps its style.

| Style | What makes it itself | Good for |
| --- | --- | --- |
| Undercroft | Small chambers close together, on and under one another, opening on one tall crypt | Crypts, cellars, burrows |
| Monument | An axis, steps and chambers inside chambers; the way winds round what it seems to lead to | Pyramids, temples, tombs |
| Shaft | One deep round room that everything opens onto, crossed at several heights | Towers, wells, mines, silos |
| Cavern | Hollows, ledges, squeezes and chasms; landmarks instead of symmetry | Caves, reefs, hives |
| Rift | Long, bent, narrow and suddenly wide; bridges across and a floor far below | Lava tubes, crevasses, gorges |
| Drowned | Tiers down to a deep floor, pools, domes, wrecked halls | Sea floors, flooded ruins |
| Fortress | Wards within wards, gates, and walks above the way in | Castles, keeps, camps |
| Court | Courtyards, colonnades and broken corners open to the sky | Palaces, overgrown ruins |
| Works | Galleries over pits, sluices, one great machine hall | Foundries, mills, mines |
| Vault | Round rooms on spokes, heavy doors, a ring round the core | Sealed places, prisons, vaults |

## Great areas

A dungeon is laid out in one of two ways. **Rooms and corridors** is the one above. **Great areas** lays one to four huge chambers first, up to 200 m wide and 30 to 500 m high, and builds the rooms off them.

A great area is not drawn. It is a **design** that a seed lays anew each time:

| Part | What it says |
| --- | --- |
| Hollow | How its walls run from the bottom to the roof: shaft, hall, cavern, bowl, rift and others |
| Plan | What it looks like on a map: a cross, a star, a horseshoe, two halls and a neck, a canyon of great bends, a court round a block and more |
| Rise | How it changes on the way up: a floor in great stairs, a well under a wide hall, a narrow shaft over one, leaning, narrow half way |
| Walk | The great ways it is laid out by: a spiral road, causeways, one long stair, rings, galleries, terraces, flights down a cliff, towers, crossing bridges, ribs, a chain of isles, floors with holes in them, or a labyrinth on its floor: passages between high walls, with open places of all sizes. Smaller ways lead from these to every door |
| Below | What lies at the bottom: ground, water, lava, the abyss, blight or raw spirit |
| Places, Wild, Loops | How many isles stand in it, how crooked its ways are, how many of them meet again |
| Mark or Landmark | What stands in its middle and is seen from everywhere |
| Works | What it is filled with, how much of each and how large |
| Air | Its light, haze, mist, heat and what drifts in it |
| Lands | The biomes it suits. A dungeon takes a design that suits its kits unless you pick one |

From the gate one comes in by to the one that leads on there are two or three ways that share nothing but their ends. The next area lies behind the first, and when there are several the last lies right before the boss.

**Two lands in one dungeon.** Give the dungeon kits of two lands and say where each lies, for example a fortress at the start and a volcanic cave at the end. The areas follow: the first is one that suits a fortress, the next a magma chamber. Every ready-made dungeon of great areas ends in another land than it begins in.

**Bosses and champions.** Their rooms are laid from the seed too: a round, crossed, long or many-sided hall with a dais, a stepped pyramid, a pit, a moat or a throne, most with a gallery to look down from. Two or more doors lead in, from rooms before the same lock.

Such a room looks like a great area of its land, one the dungeon has no whole area of where there is a choice: its landmark stands in an alcove behind the boss, its lamps hang round the place one fights in, its growth is on the walls. What one would stumble over is left out, and there is always a floor. `AreaDesign.Of(plan, space)` says which; it follows from the plan and is not stored.

**Lookouts.** Near where one comes into a great area, high up, there is a ledge from which the gate that leads on, or the way to it, can be seen.

Its ways are ledges along the walls, ramps, stairs, bridges, some of them broken, and isles to leap to. Every place can be come to and left without a leap; leaps are short cuts and lead to hidden places. All light has a visible source: what glows below, fires, lamps, crystals, or a hole in the roof.

**Falling in.** Lava, the abyss, blight and spirit are deadly. The server puts whoever falls in back where they last stood safely. Turn on **Pits Kill** on the `RandomDungeonSystem` asset to make it their death.

**Memory.** A great area is cut into blocks. A player's game holds all of it as seen from afar, and in full only what is within 45 m; the server holds what is solid once for everybody.

The designs are in `Generation/Areas/AreaDesigns.*.cs`, the single things that stand in them in `Generation/Works/AreaPieces*.cs`. A design or piece can be added from another assembly with `AreaDesigns.Add`.

## Drawing a room

Draw one on the Dungeons page, under **Rooms**, or write it:

```
room Stepped Shrine
role Hub
style Monument
form Built Open
about A small stepped pyramid fills the court.
level 0
/.....\
.11s11.
.12221.
.12221.
.12221.
.11n11.
\...../
level 1 air
land Altar 3,3 s 1.5
```

North is up and one character is one cell of 5 m. Levels are drawn from the highest to the lowest, or in any order.

| Mark | Meaning | Mark | Meaning |
| --- | --- | --- | --- |
| `.` | Floor | `/` `\` | Floor with its outer corner cut off |
| `:` | Air above a lower floor | `o` `x` | A round corner, 2 or 3 cells wide |
| `1` `2` `3` | Floor raised by that many quarters of a storey | `D` | The only places doors may be |
| `~` | Water | `E` | The way out after a boss |
| `>` `<` `^` `v` | One of the two cells of a stair, climbing that way | `!` | A hole to the floor below |
| `n` `e` `s` `w` | A step of one cell, climbing that way | `_` | Floor whose edges have no railing |
| `#` | Rubble | space | Not part of the room |

Other lines: `pier c,r` (on a grid corner, `low` for a stump), `low c,r,side` (a waist-high wall), `land` (a landmark), `mark` (where the boss, a foe, a guard, a key, a chest or a lookout goes) and `stretch x|z` (a row or column that may be repeated).

`land Lift c,r side` is a lift: a pillar that rises from a level floor of a built room to the gallery on that side, one to four storeys up, waits and sinks again. It is always a second way; the gallery needs a stair as well.

A room is refused, with the reason, if any part of it cannot be reached and left again on foot, or if a lift has nowhere to rise to.

## Rules every dungeon keeps

**Shape.** A room is used once while others are left that fit. Two rooms that follow each other differ in outline or in height. Corridors bend, widen or pass through a passage room instead of running straight for long.

**Up and down.** Doors are only at whole storeys. Going down a ledge is free; going up needs a stair. So every ledge, broken bridge and hole is a one-way way down, and there is always a way back up. Rooms of several storeys show the way before one can take it.

**Order.** A key is always reachable before its door, and the door is usually seen first. Zones hold loops, side ways end in something worth the walk, and barred doors open from the far side as the short way back.

**Champions.** 12 to 30 cells to fight on, 20 to 45 % of them hidden from the middle, cover within two cells, and either two heights or a choke.

**Bosses.** 25 to 70 cells, little of it hidden, two ways round of which one is broad, two heights, one grand way in. The arena is entered with its anchor in sight.

**After the boss.** The way on leads to the reward and then out, not back through the dungeon.

**Finding the way.** The main way goes through wide lit arches, side ways through doors and dark arches. Landmarks stand where ways part.

## Worked examples

### A pyramid (Monument)

*Obelisk Court → False Tomb → The Chamber Within → Stepped Shrine → Rising Gallery → The Upturned Pyramid*

1. **Obelisk Court.** The gate and the long axis are seen from the first step.
2. **False Tomb** breaks the axis: the straight hall ends at an empty grave, and the real doors are at its sides.
3. **Stepped Shrine** is the middle of the dungeon. The small pyramid hides every door from every other, and from its top all of them are seen, the locked one too.
4. **Rising Gallery** climbs, so that the boss can lie below it.
5. **The Upturned Pyramid** is the pyramid from the inside. One enters at the top with the whole fight in view and goes down: door, steps, terrace, steps, floor. The four piers stand clear of the middle, and the terrace is the high ground. The way out is on the lowest floor, opposite the door.

```
level 1        level 0
::::::::       /..EE..\     E  the way on
::::::::       ........
::::::::       ........     four piers round the middle
::::::::       ........
::::::::       ...ss...     two steps down
::::::::       22222222     terrace, half a storey up
   ::             ss
  .DD.                      the door, one storey up
```

### A ruin (Court and Fortress)

*Fallen Arch → Broken Colonnade → Court of the Lost Corner → Ruined Salon → Broken Gallery → The Breach*

Ruin is drawn, not scattered: the outline itself is broken. In **Broken Colonnade** half of the hall has slipped a cell away from the other half, and the row of piers with it. **Broken Gallery** has lost its middle: one goes up at one end, jumps down, and goes up again at the other. **The Breach** has lost a corner of its yard.

```
level 1        level 0
/..EE..\                    the way on, over the wall
________       ^^......     a wall walk without a parapet
  ::::::       ^^......     a broad stair up to it
  ::::::       ........
::::::::       ........
::::::::       .......#
::::::::       ...DD##      the doors, and the fallen corner
```

The boss holds the yard, the players may take the walk, and since the parapet is gone either side can end that at any time by going over the edge.

### An ocean trench (Drowned)

*Flooded Steps → Weir Walk → Dome of the Tide → Bell of Air → The Siphon → Leviathan Basin*

Everything leads down. Water marks the lowest floor, dry stone is where one is safe, and air is worth a detour. **Bell of Air** is the risk with a reward: from its lip one sees the chest under dark water, and going down for it means finding the stair back.

```
level 1            level 0
::::::::::         xoo.EE.oox     E  the way on
::::::::::         o........o
::::::::::         o..~~~~..o     the water it lies in
::::::::::         ..~~~~~~..
::::::::::         o........o     piers at the four corners
::::::::::         o...vv...o     a broad stair down
::::::::::         xoo.vv.oox
   _.._                           the sill one stands on first
   .DD.
```

### A champion on several storeys (Rift and Monument)

**Broken Span.** The floor has gone out of the middle. The fight is on what is left: two edges one cell wide join the two halves, with two piers to break the line of sight. Whoever is pushed off lands a storey lower and has one stair back, which comes up behind the champion's half.

```
level 1       level 0
  ...
.. . ..
..._...        a loose edge
.:::::.        the hole, and an edge on each side
.......        ...>>    the stair back
 .....
```

**Hall of the Two Paths.** A terrace half a storey up runs across the far end with a stair at each end, and five piers stand below it. The terrace is the better place, but both ways onto it can be watched from it.

## Adding to it

- **A dungeon:** Dungeons page, **New dungeon**: a land, one of its ready-made dungeons or a style, a size, **Make this dungeon**.
- **A great area:** an `AreaDesign` with a number of its own, next to the others, and a plan, rise and walk no other design has together. The tests lay it, walk it and check what stands in it.
- **A room:** Dungeons page, **Rooms**, **Draw a new room**. The page says at once whether it can be used, and it is used from the next dungeon on.
- **A room that ships with the game:** add its text to the file of its style in `Generation/Layout/Rooms`. The tests check that it can be walked in all eight turns and at every stretch.
- **A ready-made dungeon:** a line in `Editor/Suites/BiomeSuites.*.cs` with its kits, its style and its settings.

Rooms are part of the seed: adding, changing or removing one changes which dungeons later seeds make. Dungeons already built keep their plan.
