# DragonRig

Turns the Dragon mount's static model into the animated FBX the game imports
(`FishMMO-Unity/Assets/Prefabs/Client/Models/Dragon/Dragon.fbx`).

The mesh and its texture were made by Ungh (see `Licenses/texts/Dragon-Permission.txt`). Everything these scripts add, the
skeleton, the skinning and the clips, is made here: no motion capture, no bought clips, no third-party rig.

```
bash build.sh <model.fbx> <work folder> <Dragon.fbx>
```

Needs Blender 5 or newer. The steps, each a script:

| Script | Does |
|---|---|
| `prep.py` | Reads the model, bakes its import rotation, reports its symmetry and loose parts. |
| `rig.py` | Scales it to metres, builds the skeleton from joints picked on the mesh, solves bone heat on the main skin. |
| `skin.py` | Cleans the heat weights (left from right, wing from flank by distance along the skin, jaw from skull), smooths them, and carries spikes, teeth and claws rigidly with the skin they grow from. |
| `dragonpose.py` | The pose vocabulary: trunk, neck, tail, wings by direction, legs by inverse kinematics to where the feet are. |
| `clips.py` | The clips: Idle, Walk, Trot, Gallop, Fly, Hover, Glide. `SPEED` is what each gait's planted feet travel at; `MountModel` holds the same numbers. |
| `export.py` | Three levels of detail, a second side for the wing membranes (one face thick in the model), every clip keyed, the FBX. |
| `sheet.py` | Pictures of the clips, to look at a change: `blender -b -P sheet.py -- rigged.blend <folder> [clip ...]`. |
