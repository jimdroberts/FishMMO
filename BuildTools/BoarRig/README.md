# BoarRig

Turns the Boar's static model into the animated FBX the game imports
(`FishMMO-Unity/Assets/Prefabs/Client/Models/Boar/Boar.fbx`) and its texture.

The mesh and its texture were made with Tripo (see `Licenses/texts/Boar-Permission.txt`). Everything these scripts add, the
skeleton, the skinning and the clips, is made here: no motion capture, no bought clips, no third-party rig.

```
bash build.sh <model.fbx> <colour texture> <out folder>
```

Then copy both files into `Models/Boar` and run Dashboard > Maintenance > "Build wildlife models"
(`WildlifeBuilder.BuildModelsBatch` headless). Needs Blender 5 or newer and ImageMagick.

| Script | Does |
|---|---|
| `spec.py` | Where the joints lie on the mesh, its size, and each gait's pace, length and share of a stride a foot is down. `WildlifeBuilder` holds the same paces. |
| `rig.py` | Scales it to metres, builds the 33 bones, solves bone heat on a sealed copy of the hide (the hide is open under the mane), keeps a leg's pull off the flank and belly, makes hooves and skull hard, carries every loose spike with the skin it grows from, and puts closed cores inside the neck and ribs so no daylight shows through. |
| `dragonpose.py`, `beastpose.py` | The pose vocabulary: trunk, neck, ears, tail, and legs by inverse kinematics to where the feet are. |
| `clips.py` | The clips: Idle, Forage, Walk, Trot, Gallop, Attack, Death. |
| `check.py` | Every clip in numbers, on the skinned mesh: how far planted hooves slip and leave the ground, what sinks into it, and the sharpest jump of any corner. |
| `export.py` | Three levels of detail, every clip keyed, the FBX. |
| `sheet.py` | Pictures of a clip, back faces unseen as in the game: `blender -b -P sheet.py -- rigged.blend <texture> <folder> <clip> <frames> <x,y,z view>`. |
