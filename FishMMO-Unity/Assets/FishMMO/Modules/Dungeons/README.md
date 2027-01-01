# Dungeons

Makes complete dungeons: several floors with stairs, locked doors and their keys, broken floors, secret rooms, traps, a boss, and broken walls that look out over the land. A dungeon is a normal world scene with a place on the planet, so players enter it from an entrance in the world and come back out in front of it.

## Use it

Open the **FishMMO Dashboard**, group **World Building**, page **Dungeons**.

1. Under **New dungeon** pick the land, one of its ready-made dungeons, and, if you like, how it is laid out and how large. Or start from an entrance that has no dungeon yet.
2. Press **Make this dungeon**. Its kits, layout, land, entrance, doors, creatures and scene are made and checked.
3. To change it, open it under **My dungeons**. **Another one** draws a new layout from the same settings; the map and the 3D view show it before it is built.
4. **Build scene** builds it again. The scene is saved, placed in the World Atlas's dungeon layer, linked to its entrance and registered in Addressables.

**Layout** under *2 Shape* chooses between **Rooms and corridors** and **Great areas**: a few huge chambers with ledges, bridges and ways down, and the rooms built off them. With great areas you can pick which kinds it may have. **New version** lays the same kind anew, and **Keep this one** remembers a version you like.

The first time on a machine the pieces have to be made: the page's **Make them** button and its list of steps do that. They are generated art and are not in the repository.

Building again replaces only what the builder made. Whatever you put under the scene's **Exterior (yours)** object is kept.

## What it is built from

A dungeon stands on a grid of cells, 5 m wide and 5 m high. Everything in it is a **piece**: a prefab made for one role (wall, arch, floor, stair, railing and so on) that meets its neighbours on the same lines as every other piece of that role. So any piece can take the place of another, and halls, caves and open ground can stand in one dungeon.

| Word | What it is |
| --- | --- |
| Shape | A set of pieces in one manner: dressed stone, timber, riveted metal, dripstone, ice and others. Kits share shapes, so another kit costs materials and a list, not meshes. |
| Kit | Which pieces, what they are made of, the air and light in it, and what its rooms were used for. Built, cave or open. |
| Suite | The kits and ready-made dungeons of one biome. Every biome has at least one kit of each form and three dungeons. They are written in `Editor/Suites/BiomeSuites.*.cs`. |

**Kits of your own.** *Make my own from it* in the kit gallery copies a kit. Drop your own prefab on any slot; **Check whether it fits** says in plain words what is wrong with it. A prefab or weight you changed is kept when the kits are made again.

**Changing a built dungeon.** **Unpack** stands every piece in the scene as its prefab, to be moved, exchanged or taken out. **Pack** reads them back, checks that the dungeon can still be finished, and makes it small again.

## Your own meshes and textures

Everything a dungeon shows can be exchanged on the page, under **Kits**. Dungeons do not have to be laid out again for it: what blocks players and how much room a piece takes stay as they were.

| Tab | What to do |
| --- | --- |
| Meshes | Drop a model on a wall, floor, door, chest or any other piece. An FBX, OBJ, prefab or mesh works, also straight from a folder. |
| Statues and landmarks | The same for what is carved in the great caverns: statues, tombs, the colossus in the middle. |
| Textures | Drop a texture on a surface. Its normal map, roughness and occlusion are found by their names when they lie beside it. A material or a whole folder works too. |
| What I changed | Every exchange, with a button to take each back. |

- **Find a piece by clicking it.** **Pick in the scene**, then click on a wall or pillar of a dungeon in the Scene window.
- A model is turned and sized to fit by itself. **Turn**, **Tip**, **Roll**, **Size it**, **Larger or smaller** and **Out or up** correct it.
- **Where** says whether every dungeon shows it or only this kit. **Made of** keeps the model's own textures or gives it the dungeon's stone or wood, which differs in every land.
- **Most triangles** thins the model for close by; the versions for farther off are made from it. A wall stands hundreds of times in a dungeon, so keep walls light.
- **Put the old one back** undoes an exchange. Your files are never changed.

The list of exchanges is `Assets/LOCAL/Dungeons/Dungeon Swaps.asset` when that folder is there, otherwise `Templates/Dungeon Swaps.asset`.

## Layouts and rooms

Rooms are not boxes filled later: each is a **room preset**, a small map of one to three storeys with its stairs, ledges, bridges, piers and water already in it. Ten styles say which presets go together and how they are joined. Draw your own under **Rooms**. How it works, the rules and worked examples are in [LAYOUTS.md](LAYOUTS.md).

## Sizes

A dungeon can be made for a race: it is then built up to three times larger, so that its bodies pass every door and arch. A boss may be larger than the doors; only its own room is made large enough, and it stays there. A player can walk every dungeon, whatever its size. The page warns when the walk gets long and can shorten it.

## Random dungeons

A random design holds one or more dungeons it can turn into. A run gets a seed; the server and every player make the same dungeon from it. **Try 100 seeds** makes a hundred and says whether each can be finished.

### Keeping one

**Make this a scene** turns the dungeon shown into one of your own, with the same rooms, kits and creatures. It gets a design under **My dungeons** and a scene, and never changes unless you change it. To keep one you met in the game, type its seed under **The one shown**: `/gm dungeon` says the seed of the dungeon you stand in, and the server writes it to its log. A seed gives the same dungeon only while the random design is as it was.

## Changing a built dungeon

Open its scene and change it. Building it again keeps what you changed.

| What | How |
| --- | --- |
| Walls, floors, furniture | **Unpack** under **By hand** stands every piece in the scene as a prefab. Move, exchange, add or remove them, then press **Pack**. |
| Doors, seals, levers, traps, chests, creatures | Change them in the scene at any time, or take them out. |
| Your own things | Add them under `Dungeon`, or anywhere in the scene. What lies under `Exterior (yours)` stays even when the rest is thrown away. |

The changes are kept with the design. A change that no longer fits, because another seed or other settings moved the rooms, is left out; the page asks before that happens and names it afterwards. The light, the boundary, the ground outside and the walkable ground are always made anew. **Forget my changes** goes back to the dungeon as the generator lays it.

## What is in a dungeon

| Part | How it works |
| --- | --- |
| Way through | A main way from the first room to the boss, side rooms, loops and shortcuts. Every layout is checked: each key can be reached before its door, and the start from everywhere. |
| Locked doors | Each door has a colour. Its seal lies in a room before it; touching the seal opens the door for everyone in the run. |
| Barred doors | Open from one side only, with a lever: the short way back. |
| Secret rooms | Behind loose stones that swing open when used. |
| Broken floors | A drop into the room below. There is always a way back up. |
| Traps | Take the middle of a corridor and leave a way past along the wall. Their damage is in `Templates/Triggers`. |
| Views | Outer walls broken open. An invisible edge stops anyone falling out. |
| Low walls | Waist-high walls to look and shoot over. They end in posts and follow raised floors. |
| Lifts | A pillar that rises to a gallery, waits and sinks again. It goes by the server's clock, so nothing is sent for it. Creatures walk round it. |
| Water | **Flooded** sets how much of a dungeon stands under water, and whether one can breathe in it. One swims there. |
| Air | Mist, haze and motes come from the kit and vary with the seed. |
| Doors | A shut door stops creatures and their sight. |
| Creatures | From the design, or fitting the theme. The boss's death completes the run. |
| Way out | An arch in the first room and one behind the boss. |
| Map | Drawn on the player's machine from the plan (`Client/DungeonFloorMap`), a floor at a time: rooms, corridors, stairs, water, and locked doors in their colour. A secret room stays off it until somebody has been in. |

## Great caverns

A dungeon can hold up to four great areas: chambers 80 to 500 m high with many ways down, each laid out from one of the designs in `Generation/Areas`. Set how many, and which, under the dungeon's settings. In them there are also:

| Part | How it works |
| --- | --- |
| Buildings | Castles, temples, towers, pyramids and others, to be entered and climbed. |
| Broken walls | Where a built room or corridor meets the cavern its wall may be broken open. The more **Ruin**, the more of them. |
| Leaps | Broken bridges, short ways down from ledge to ledge, and courses of four to eight stones over the deep. A course ends at a chest. Who never leaps still gets everywhere the dungeon asks one to go. |
| Views | A bench and a fire where one sees most of the cavern. |
| Moving ways | Platforms that cross or rise, stones and bridges that sink and come back, and winds that carry one up. They go by the server's clock, so nothing is sent for them. Each is a second way, never the only one. |

**Size** makes one cavern of 200 to 1,000 m in place of the usual areas. It takes nine of a server's 49 places, so no more than four such dungeons are open on one server at a time, and the largest take a server some seconds to open.

A cavern is drawn in three steps of detail and loaded in blocks around the player. The server loads only what blocks somebody. **Weigh it** on the page says what a dungeon takes in memory.

## Films

The part **Films** of the page flies through a dungeon by itself and saves it as a WebM. Pick the dungeon, press **Find the way**, look at it with **Play**, then **Make a film…**. The film is made as good as **Most megabytes** allows. FFmpeg has to be installed. **Put the camera in the scene** puts the game's own cinematic camera on the same way in the dungeon's scene, where its spline can be changed by hand.

## Lifts and water elsewhere

Both work in any scene, not only in dungeons:

- **Lift** on an object with a collider: set where it goes and how fast, and whether it goes by itself or by a switch. Its deck has to be the top of the collider.
- A **Region** whose **Area** is *Water* is swum in, as long as it has a box collider. **Water Volume** does the same without a region.

## Views outside

`Planet` cuts the planet's own ground at the entrance. `Canyon`, `Peaks` and `Valley` shape that ground around the dungeon. `Custom` uses only your own terrains or meshes: list prefabs in the design, or place objects under **Exterior (yours)** in the scene. `None` seals the dungeon.

## Code

| Folder | What it holds |
| --- | --- |
| `Generation/Layout` | The plan: rooms, corridors, stairs, locks, and the checks that it can be played. Plain C#, no scene. |
| `Generation/Geometry` | Which piece stands where, furniture, traps, and the proof that the dungeon can be walked and finished. Plain C#, no scene; runs on worker threads. |
| `Runtime` | The kit, the built dungeon as a few kilobytes of pieces, its light and air, random dungeons. |
| `Client` | Its light in the render pipeline, and its map. |
| `Editor` | Building the scene, its land, materials and place in the atlas. |
| `Editor/Kit` | The pieces (`Built*`, `Cave*`, `Open*`), the recipes of kits, their prefabs, and `DungeonFit`: whether a piece fits and whether a whole dungeon has gaps. |
| `Editor/Suites` | The kits and ready-made dungeons of every biome. |
| `Editor/Entrance` | What an entrance looks like in the world. |
| `Editor/Dashboard` | The page. |
| `Shaders` | `FishMMO/Dungeon Lit`: stone lit by the firelight of its dungeon; and the motes in the air. |
| `Tests` | Layouts, pieces, suites, the page, and the game's own character walked from the start to the boss and back. |

Slanting and round walls, raised floors' fronts, short flights, piers, low walls, barred openings and pools (`RoomWalls`, `RoomParts`, `RoomWindow`) are not modelled by hand: they are sawn and bent from the walls, posts, pillars and long flights of each shape. A new shape has them as soon as it has those.

### A new piece

1. Add it to the shape's file in `Editor/Kit`, near and far version, and give it a weight.
2. It has to pass `DungeonFit.Check`: its lines, openings, solids and triangle limit.
3. Close it from every side one can see it from: looking down between a ridge and its foot, into the end of a groove or a hollow edge counts. `DungeonFit.Whole` finds such places in a finished dungeon.

The same seed has to give the same dungeon on every machine. In the generator and the placer use `DungeonRandom` only; no `System.Random`, no order of a dictionary or a hash set, and no decision that hangs on a sine or a power.

To build from the command line, run `FishMMO.Shared.Dungeons.DungeonBatch.BakeProof`; the variables it reads are described on the class.
