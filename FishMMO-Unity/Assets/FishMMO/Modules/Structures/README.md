# Structures module

**Short description:** Buildings of every kind, from cottages and castles to ships, bridges, shrines and ruins, made from a
type, a climate style and a seed out of prefab pieces, changed by hand where wanted, and stored as a list a few kilobytes
long.

| | |
|---|---|
| **Module id** | `structures` (`StructuresModule`) |
| **Assemblies** | `FishMMO.Structures`, `FishMMO.Shared.Structures.Editor`, `FishMMO.Structures.Tests` |
| **Depends on** | Modular (kits, layouts, raising them), World Simulation (lights, smoke, wind), the core (plot structure templates, addressables labels) |
| **Depended on by** | Dungeons (editor tools and tests: entrances) |
| **Remove together with** | Dungeons |
| **Moved** | New; replaces the separate structure tool |

## Folders

```
Assets/FishMMO/Modules/Structures/
├── Runtime/              FishMMO.Structures
│   ├── Core/             The house planner, the furnisher, and what the check is made of (StructureProbe, StructureMotor)
│   ├── Generators/       Families and types, styles, decay, the check (StructureCheck), StructureGenerator
│   ├── Pieces/           The built-in pieces as code: the geometry the module's own kits are made from
│   │   └── Parts/        The parts of each family
│   └── Kit/              Kits, layouts, the building in a scene and its life: doors, sails, lamps, smoke
├── Editor/               FishMMO.Shared.Structures.Editor
│   ├── Kit/              Paints the textures and saves the pieces as prefabs; reads any prefab back as a piece
│   ├── Baking/           The page's session (make, change, undo), the baker, StructuresBatch
│   └── Dashboard/        The Structures page and its preview
├── Templates/            What is kept with the project: Kit/ (the kits, lists of prefabs), Houses/, Presets/
├── Tests/                FishMMO.Structures.Tests: plans over many seeds, the kits, the bake, walking every house
└── README.md
```

## What is kept and what is made

The kits, baked houses and presets in `Templates` are a few hundred kilobytes and are kept with the project. The
textures, materials, meshes and prefabs the kits name are generated art: they lie with the biomes' in
`Assets/Prefabs/Shared/Biomes/Generated/Structures`, which git ignores, and each machine makes its own. Their GUIDs come
from their paths, so a kit finds its pieces wherever they were made. The page says when they are missing, and a build of
the game brings them up to date by itself (`StructureKitBuildStep`).

A second run writes only the pieces whose shape changed, and does nothing at all when no source file of the module did.
Do not change a generated prefab: copy it out of the folder and put the copy in a slot.

## Making a building

Open the FishMMO Dashboard, group **World Building**, page **Structures**.

1. The first time on a machine, press **Make the Kits** (or **Make Them**) on the right.
2. Pick a building on the left: they are listed by family, and the search finds them by name or by the land they belong to.
   **Another One** gives another of the same kind, **Surprise Me** any of those listed.
3. **Style** builds it for another land: other walls, roof, colours. **Decay** lets it fall to ruin. Below them stand the
   settings of the kind you picked, and colours of your own.
4. Look at it in the middle: drag to turn, scroll to come closer, slide **Look inside** to lift off the roof and the upper
   floors. The line below says whether a player can get everywhere, or what is wrong.
5. To change something, click it: another look, a turn, a nudge, delete, or put a new piece down. Undo takes back each step.
6. **Bake** saves it in `Templates/Houses`; **Place in Scene** puts it where the scene view looks.

A style is more than colours. In the desert roofs are flat behind a parapet, and players get up on them: by a stair along
the wall where a house has one floor, through a door upstairs onto the lower wing's where it has two. In jungle and swamp
homes stand on a platform on poles (the setting **Ground** says so anywhere). In the north snow lies deep on the roofs.
A log cabin, a brick house or a stone manor keeps its walls in every style whose people build such walls.

The same choices and number always give the same building. **Save as Preset** keeps the choices in the list. What is on the page
outlasts opening another scene, new scripts and closing the window, until the editor is closed.

Without a window, for a build machine, all in `FishMMO.Shared.Structures.Tools.StructuresBatch`:

| Method | What it does |
|---|---|
| `Build` | Makes the kits, gives each a bundle of its own, bakes four houses. |
| `Shots -structureShots <folder>` | Large pictures from outside; of houses also from inside and cut open. |
| `Sheets -structureShots <folder>` | A sheet of small pictures for each family, and `structures.txt` with what each type costs. |

Both take `-structureNames` (presets, types or families, split by commas), `-structureStyle`, `-structureDecay` and
`-structureSeed`.

## What a bake gives

- A **layout**: the kits it uses, its pieces, its colours, what moves and what burns. No mesh is saved.
- A **prefab** with a `StructureBuilding` that stands the layout up when it is loaded: joined meshes in three levels of
  detail on the client, joined box colliders and ramps on both sides. Copies of one building share their meshes.
  From far off all its surfaces but glass and what glows are one material: each surface is a colour on a small sheet the
  building's own colours are laid on.
- **Solid roofs.** Rain and snow stop at what is solid, not at what is seen. A piece that is a roof gets a mesh collider
  from its plainest look (`PieceShelter`), so nothing falls into the rooms and nobody falls through it.
- On the client only, near the camera: doors that swing open for whoever comes, sails that turn with the wind, signs,
  lamps, fires and chimney smoke. None of it stops a body, so client and server always agree.
- A `PlotStructureTemplate` with the footprint, the height and a first price. Baking again keeps the price.

From code, at run time too:

```csharp
StructureBuilt built = StructureGenerator.Make(spec);                  // or with a style and a kit of your own
StructureLayout layout = StructureLayout.Of(built, kits);
StructureBuilding building = StructureBuilding.Stand(layout, parent);
```

A style may bring materials of its own for single surfaces (`StructureStyleData.Materials`): they are worn exactly as they
are, for a building that has to match something else.

## Adding a kind of building

A family is one line in `StructureFamilies`, a `<Family>Types.cs` in `Generators` and a `<Family>Parts.cs` in
`Pieces/Parts`. A type is an identity, a name, its settings and a function that places pieces through `StructureBuild`:
walls, roofs, stairs, whole houses, other types. Identities and part numbers are stored in layouts: never change them.

## What the check looks at

- A player gets to every goal and back: a small body along the tightest way and the largest one along the open floor, both
  walked with a model of the game's movement. Passages need 0.7 m between solids and 2.2 m overhead.
- Nobody walks through what looks solid.
- Nothing hangs in the air or stands twice in one place, and what runs in a line meets.
- No daylight comes into a closed room.
- It keeps to its ground, its height, and what its type may cost.

## Your own prefabs

Start with **New Kit of My Own** on the page: it has everything the kit it starts from has, and what you put in a slot is
used instead. **Use My Own Here** shows the slot of the piece you clicked. Below each prefab stands what does not fit, if
anything. A prefab is picked by its facing and by how often the slider says. It needs:

- **The slot's size and pivot**, from the table. The front looks towards +z.
- **Box colliders**, on the prefab or its children, for what should be solid. Stairs need one tilted box as a ramp; a mesh
  collider is only read as the box around it.
- **`StructurePieceShape`** when something in it is open on purpose (a doorway), or burns.
- **A roof** also needs a mesh collider on a child called `Skin`: it keeps rain and snow out, and the check leaves it out of
  a player's way.
- An `LODGroup` when it has more than a few hundred triangles; its levels go into the building's levels.

| Slot | Size (wide × high × deep, m) | Pivot |
|---|---|---|
| Walls (`Wall`, `WallWindow`, `WallDoor`, `WallShopWindow`, `WallSlit`, `WallLookout`, `WallTallWindow`) | 2 × 3.2 × 0.28 | Bottom middle of the wall's centre line; outside is +z |
| `WallWideDoor` | 4 × 3.2 × 0.28 | The same |
| Doorways | 1.3 × 2.45 outside, 1.2 × 2.35 inside | Middle of the wall |
| `CornerPost`, `WallPost`, `InnerCornerPost` | About 0.3 × 3.2 × 0.3 | Bottom middle |
| `InnerWall`, `InnerDoor`, `InnerArch` | 2 × 3 × 0.16 | Bottom middle of the centre line |
| `Floor`, `Ceiling`, `Landing` | 2 × 0.2 × 2 | Middle of the top face |
| `Foundation` | 2 × 1 × 0.4, below the pivot | Top middle of the wall's centre line |
| `StairSolid`, `StairOpen` | 1.9 × 3.2 × 4, climbing towards -z | Foot of the first step, middle |
| `HalfStairSolid`, `HalfStairOpen`, `UpperHalfStairSolid` | 1.9 × 1.6 × 2, climbing towards -z | The same |
| `Rail` | 2 × 1.1 × 0.1 | Bottom middle |
| `RoofSlope` and the other roof tiles | 1 × 1 seen from above, rising 1 towards -z | Middle of the tile, at the height of its lower edge |
| Roof eave tiles | The lower half metre of the same | Middle, at the height of its lower edge |
| `GableFill`, `GableSlopeLeft`, `GableSlopeRight` | 1 × 1 × 0.28 | Bottom middle |
| `ChimneyBase` | 1.4 × 3.2 × 0.7, outside the wall | Bottom middle of the wall's centre line |
| `DoorLeaf`, `InnerDoorLeaf`, `WideDoorLeaf` | 1.28, 1.18, 1.38 wide | Bottom of the hinge; the leaf reaches towards +x |
| Furniture | As `StructureFurnisher.SizeOf` has it | Bottom middle of the back; the front looks towards +z |

Roof and gable pieces are stretched upwards to the roof's pitch. The built-in pieces in `Runtime/Pieces` are the exact
reference: copy a prefab out of the generated folder and change the copy.

## Ruins

Decay takes the building down from the top in patches. What is cut through stands on as its broken twin, what nothing carries
comes down, and heaps lie where something fell: stones under stone, bricks under brick, splintered beams under wood, nothing
under cloth, thatch or small things. From a decay of 0.15 nobody lives there: fires and lamps are out, magic goes on.
`StructureBuild.Nest` with a decay of its own makes one ruin among whole buildings.

## Where the types belong

`StructureRoles` tells the biomes which types are homes, farms, forges, tombs, portals or lairs and which lands they suit, so a
biome can say what stands in it. A new type of a known family is put there by its family; name it in `StructureRoles` when it
is something else.

**Points of interest** can be laid with these buildings in place of their own older pieces: a type says which piece it stands
in for (`InPlaceOf`). The switch is **Lay sites with these** on the page. It is off, and off again whenever the editor starts;
while it is off a scene is cut exactly as without this module.

## Core seams it uses

| Seam | What the module does |
|---|---|
| `ProceduralArtPayload` (World Design, editor only) | Puts the kits' pieces with the generated biome art, under GUIDs that come from their paths. |
| `BuildStep` | Brings the kits' pieces up to date before the client and the server are built. |
| `DashboardFullPages`, `IDashboardCategoryProvider` | Adds the Structures page to the World Building group. |
| `PlotStructureTemplate` (core) | Every bake keeps one, ready for the Housing module. |
| `SceneSiteEmitters` (World Simulation) | Gives the lamps, fires and smoke of buildings near the camera to the game's own site lights, and takes them back. |
| `MillRotor`, `WorldMotion` (World Simulation) | Turn sails with the wind, and everything else that moves with the shared world clock. |
| `IStructurePieceRequestSource`, `IStructureFittingsSource` (World Design, editor only) | Lay a structure where a point of interest asks for one of its pieces, and say what doors, rooms and fires it brings. |
| `BiomeBuildings` (World Simulation) | Is told every type with its role and lands. |
| `Structures` Addressables group | One bundle for each kit, so a building brings only the kits it uses. |
| `Shared_Static_Permanent` label | **In the game** on the page adds a plot structure to it, or takes it out. |
| `[assembly: GameModule]` | `StructuresModule` ("structures"). |

## What is still missing for players to build one

A baked house can be put in a world scene today. Building one on a plot also needs work in the Housing module:

1. **Something to offer.** No plot structure is in the game until **In the game** is ticked for it. The building is then
   part of the first download, with the common kit, so a house offered to players is better moved to a label that loads on demand.
2. **A way to ask.** The server answers `HousingBeginBuildingBroadcast`, `HousingPlaceStructureBroadcast`,
   `HousingRemoveStructureBroadcast` and `HousingEndBuildingBroadcast`, but no client window sends them. It needs a build
   mode: choose, see the footprint on the plot, turn, confirm.
3. **The house itself.** The server saves a placed structure and charges for it, but neither side puts the prefab in the
   world. The server has to make its colliders when the plot loads, and the client has to be told the plot's structures
   (there is no message with the list yet) and show them.

A plot's building space reaches 12 m above the deed post and its lots are 16, 24 or 32 m, which is what the planner keeps
to. Cellars need a hole in the ground, which plots do not have.

## Removing it

Delete `Assets/FishMMO/Modules/Structures` (to check it, follow [the gate](../../README.md#removing-a-module-the-gate)).
Take houses out of the game first (untick **In the game**), and out of any scene they were put in.

## License

This project is subject to the FishMMO project license.
