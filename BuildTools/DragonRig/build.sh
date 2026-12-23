#!/usr/bin/env bash
# The static dragon model to the animated FBX. See README.md.
set -euo pipefail
[ $# -eq 3 ] || { echo "usage: build.sh <model.fbx> <work folder> <Dragon.fbx>" >&2; exit 2; }
here=$(cd "$(dirname "$0")" && pwd); model=$(realpath "$1"); mkdir -p "$2"; work=$(realpath "$2"); out=$(realpath -m "$3")
step() { blender -b --factory-startup --python-exit-code 1 -P "$here/$1" -- "${@:2}"; }
step prep.py "$model" "$work/base.blend"
step rig.py "$work/base.blend" "$work/rig0.blend"
step skin.py "$work/rig0.blend" "$work/rigged.blend"
step export.py "$work/rigged.blend" "$work/Dragon.fbx"
cp "$work/Dragon.fbx" "$out"
