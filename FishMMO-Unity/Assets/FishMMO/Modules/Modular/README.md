# Modular module

**Short description:** The shared core of everything built from preset pieces. A dungeon, a house or a castle is stored as
the kits it uses and a short list of pieces, and is put together from the kits' prefabs when it is loaded.

| | |
|---|---|
| **Module id** | None: a library |
| **Assemblies** | `FishMMO.Modular`, `FishMMO.Modular.Tests` |
| **Depends on** | Nothing |
| **Depended on by** | Dungeons, Structures |
| **Remove together with** | Dungeons, Structures |
| **Moved** | New |

## The parts

| Type | What it is |
|---|---|
| `ModularKit` | Prefabs in numbered slots, any number of variants in each, and the materials its surfaces wear. A kit may name a **Base**: it then holds only what differs, such as other materials or a few prefabs of its own. |
| `ModularPiece` | One piece: kit, slot, variant, place, turn, scale, and the group (room, storey) it belongs to. |
| `ModularPacking` | The list as bytes: exact to a millimetre, a few bytes a piece. |
| `ModularDesign` | An asset with the kits and the packed list. Dungeons and Structures each have their own kind. |
| `ModularBuilding` | The component in a scene that raises a design. |
| `ModularShape` | The joined meshes and colliders, shared by every copy of a design. |
| `ModularPrefab` | A prefab read once: its meshes by level of detail, and its colliders. |

## What happens when a building loads

1. In `Awake`, on the server and on the client, everything solid is made at once: upright boxes that line up become one box,
   leaning ones become ramps, mesh colliders are joined for each group.
   Where a server is running other scenes at the same time, `Slowly` with `StandMore(milliseconds)` does the same a little
   each frame, so no frame waits for a whole building.
2. On the client the pieces are joined over the next frames, one mesh a frame: a mesh for each group and level of detail, a
   submesh for each material. Where a design supports it (`TryInk`), different materials draw as one, with the colour and
   the texture layers carried by the vertices.
3. `Completed` is raised and `OnLookStood` is called. Pieces in loose slots, such as doors, stay objects of their own.

A dedicated server never makes what is seen.

## Your own prefabs in a kit

Any prefab can go into a slot if it fits: the size, the pivot and the edges that meet its neighbours have to match the slot.
Dungeons and Structures each check that and say in words what does not fit. A prefab needs:

- meshes with **Read/Write** on, because they are joined when the building loads;
- box or mesh colliders only;
- an `LODGroup` if it has levels of detail, else it is drawn the same from every distance.
