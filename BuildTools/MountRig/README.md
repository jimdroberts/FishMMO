# MountRig

Turns the static mounts' models into the animated FBX files the game imports
(`FishMMO-Unity/Assets/Prefabs/Client/Models/Cow`, `Llama` and `Giant Frog`).

The meshes were made with Tripo (see `Cow-`, `Llama-` and `GiantFrog-Permission.txt` in `Licenses/texts`). Everything these scripts
add, the skeleton, the skinning, the tack and the clips, is made here: no motion capture, no bought clips, no third-party rig.

```
bash build.sh <cow|llama|frog> <model.fbx> <its colour.jpg> <work folder> <out folder> [name]
```

Needs Blender 5 or newer and ImageMagick. The steps, each a script:

| Script | Does |
|---|---|
| `spec.py` | What each animal is: its size, its joints on its own mesh, where its tack goes, its paces. A new animal is a new entry. |
| `rig.py` | Scales it to metres, builds the skeleton, solves and cleans the skin weights, then sets a turned head straight and the feet square and makes that the rest pose. |
| `frogrig.py` | The frog's own `rig.py`: its hind legs came as one lump each, so it takes them off and makes a real thigh and shin, keeping the feet. |
| `tack.py` | Saddle, girth, stirrups, halter and reins shaped on the animal, and the bones a rider is set on (`Saddle`, `*Stirrup`, `*Rein`). |
| `beastpose.py`, `dragonpose.py` | The pose vocabulary: trunk, neck, tail, legs by inverse kinematics to where the feet are. |
| `frogpose.py`, `frogclips.py` | The frog's poses and clips: a crawl, hops and bounds for the paces, `Leap` for a whole jump and `Land` for coming down on the spot. |
| `clips.py` | The clips: Idle, Walk, Trot, Gallop. The speeds in `spec.py` are what planted feet travel at; `CowModel`, `LlamaModel` and `GiantFrogModel` hold the same numbers. |
| `export.py`, `paint.sh`, `frogskin.sh`, `strip.sh` | Three levels of detail, every clip keyed, the FBX; the texture with a strip of tack colours, and the frog's with skin for its new legs. |
| `feet.py`, `slip.py`, `clip.py` | Checks: planted feet against the pace, on the FBX and in the rig, and how deep the tack sinks into the skin. |
| `pic.py`, `sheet.py` | Pictures of the rest pose and of the clips. |
