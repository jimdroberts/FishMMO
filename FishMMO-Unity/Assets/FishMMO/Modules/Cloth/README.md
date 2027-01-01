# Cloth module

**Short description:** The shape robes and cloaks are worn in. A garment is modelled once; here it is cut to the bodies
that wear it: a cloak round both arms, the same cloak as a cape down the back, a robe with a straight skirt.

| | |
|---|---|
| **Assemblies** | `FishMMO.Cloth.Editor`, `FishMMO.Cloth.Tests` |
| **Depends on** | The core (the body models, the armour sets) |
| **Depended on by** | Nothing: the prefabs hold the finished meshes |
| **Remove together with** | The Garment assets beside the armour prefabs, and the prefabs' meshes |

It runs in the editor only. A build holds the finished meshes and nothing else of it; they are skinned like every other
piece of armour and cost what any piece costs.

## A garment

A **Garment** asset lies beside the prefab it belongs to, under the same name
(`Assets/Prefabs/Client/Models/Armor/Cloak_T1/Cape_T1_Shoulders.asset` and `.prefab`). It says which model it is cut
from, in which shape, how much room it has, and what it is worn over. The cut mesh is kept inside it. The model is never
changed, so two garments can be cut from one model and share its picture and material.

| Shape | What it does |
|---|---|
| As Drawn | Nothing |
| Wrap | A cloak round both arms, taken in to what is under it |
| Back | A cloak that hangs down the back, behind both arms |
| Skirt | A robe whose skirt hangs straight from the belt |

**Dashboard → Maintenance → Characters → Cut Garments** cuts them all, what is worn beneath first. Run it after a
garment's model, or anything it is worn over, was changed. Every garment is cut for both bodies and for each build.

**A new one:** Create → FishMMO → Cloth → Garment in the armour set's folder, set its model and shape, and run Cut
Garments; its prefab is made if there is none.
