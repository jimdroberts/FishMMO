# Wildlife module

**Short description:** Animals outside the faction system: prey, predators and territorial beasts. The species templates,
the procedural body, the wildlife harm relation, the flee state, the planner that places wildlife spawners across a world
and the builder that makes the species prefabs.

| | |
|---|---|
| **Module id** | `wildlife` (`WildlifeModule`) |
| **Assemblies** | `FishMMO.Wildlife`, `.Server`, `.Editor`, `.Tests` |
| **Depends on** | The core; Abilities; Combat; NPCs & AI (an animal is an NPC driven by the AI) |
| **Depended on by** | World Design (the wildlife spawner cut), Mounts (the mounts are drawn with the wildlife bodies) |
| **Remove together with** | World Design |
| **Moved** | Out of the core |

## Folders

```
Assets/FishMMO/Modules/Wildlife/
├── Runtime/              FishMMO.Wildlife          WildlifeModule; WildlifeTemplate (IWildlifeSpecies), WildlifeBody and its
│                                                   mesh, WildlifeModel + WildlifeFigure (a rigged animal), WildlifeHarmRelation
├── Server/               FishMMO.Wildlife.Server   WildlifePlanner, WildlifeCatalogue, AI/WildlifeFleeState (+ WildlifeFleeStateLogic); WildlifeServerModule registers it
├── Editor/               FishMMO.Wildlife.Editor   WildlifeBuilder, WildlifeModelBuilder (a rigged animal's import, prefab, material and
│                                                   Addressables entry)
├── Templates/Wildlife/   The species
└── Tests/                FishMMO.Wildlife.Tests
```

## How an animal is drawn

- **A rigged model** (the Boar, and the Dire Boar as the same model, larger and darker by its `ModelScale` and `ModelTint`). A species with a `Model` (a prefab carrying `WildlifeModel`) is drawn as that model. A client
  fetches it the first time it sees one, and the animal fades in when it arrives; if it cannot be fetched it is asked for again,
  never replaced by the procedural body. `WildlifeFigure` plays its clips by how the animal is seen to move: the gaits share one
  stride and are played at the speed that keeps planted feet still, a standing animal feeds and looks about by turns, an attack
  takes the whole body standing and only the neck and head on the move, and the death's last pose is the carcass. It leans to the
  ground under its feet. The server never loads it. Its rig is made by `BuildTools/BoarRig`.
- **The procedural body** (every other species). One mesh for the species, built from `Body`'s measures and posed in the vertex
  shader (`FishMMO/Wildlife`).

`Body`'s measures size the collider either way.

To rig another animal: put its FBX (three `_LOD` meshes, a `Neck1` bone, one take for each `WildlifePose`) and texture under
`Client/Models/<Name>`, give its species a `Model` in `WildlifeBuilder`, and run Dashboard > Maintenance > "Build wildlife models".

## Core seams it uses

| Seam | What the module does |
|---|---|
| `IWildlifeSpecies`, `WildlifeRules` (core) | The species' role, carcass time, herd size, habitats and speeds, read by the core's harm rule and nameplates and by the NPCs module's AI and spawners. The core keeps `WildlifeRole` and the rules. |
| `[assembly: HarmRelation]` | `WildlifeHarmRelation`: who an animal may harm, outside factions. |
| `NPC.Wildlife` (core) | An NPC prefab names its species (a `ScriptableObject`, read as `IWildlifeSpecies`). |
| `GroundQuery`, `WildlifeRules.LivesOn` (core) | Every spawn reads the ground its cast struck: underground (cave rock, or several metres under the terrain) against the species' `Shelter`, and the painted ground (`TerrainGroundKinds`, baked by the server build from the splat maps it strips) against its `Surfaces`. Giant bats are `Cave` only and placed as colonies on dark cave floors (`WildlifePlanner`). |
