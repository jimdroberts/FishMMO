# HorseRig

Turns the horse's static model into the animated FBX the game imports (`FishMMO-Unity/Assets/Prefabs/Client/Models/Horse`).

The mesh was made with Tripo (see `Horse-Permission.txt` in `Licenses/texts`). Everything these scripts add, the skeleton, the
skinning, the saddle and the clips, is made here: no motion capture, no bought clips, no third-party rig.

```
bash build.sh <model.fbx> <its colour.jpg> <work folder> <out folder>
```

Needs Blender 5 or newer and ImageMagick. The steps, each a script:

| Script | Does |
|---|---|
| `rig.py` | Scales it to metres, builds the skeleton on joints picked on its mesh and solves the skin weights; mane, tail and straps are carried by the skin under them. |
| `saddle.py` | Pad, seat, girth, stirrups and reins shaped on the horse, and the bones a rider is set on (`Saddle`, `Stirrup*`, `Rein*`). |
| `fit.py` | Weights the straps so they stay on the skin in every gait. |
| `horsepose.py`, `dragonpose.py` | The pose vocabulary: trunk, neck, tail, legs by inverse kinematics to where the feet are. |
| `horseclips.py` | The clips: Idle, Walk, Trot, Gallop. Its speeds are what planted feet travel at; `HorseModel` holds the same numbers. |
| `export.py`, `paint.sh` | Three levels of detail, every clip keyed, the FBX; the texture with a strip of tack colours. |
| `slip.py`, `clip.py` | Checks: planted feet against the pace, and how deep the straps and tack sink into the skin. |
| `sheet.py` | Pictures of the clips. |
