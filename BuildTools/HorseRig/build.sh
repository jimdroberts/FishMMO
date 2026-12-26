#!/usr/bin/env bash
# build.sh <model.fbx> <its colour.jpg> <work folder> <out folder>: the static horse to the FBX and texture the game imports.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); model=$(realpath "$1"); colour=$(realpath "$2"); mkdir -p "$3" "$4"; work=$(realpath "$3"); out=$(realpath "$4")
step() { blender -b --factory-startup --python-exit-code 1 -P "$here/$1.py" -- "${@:2}" | { grep -E '^OUT|Error|, line' || true; }; }
step rig "$model" "$work/rigged.blend"
step saddle "$work/rigged.blend" "$work/tacked.blend"
step fit "$work/tacked.blend" "$work/fitted.blend"
step export "$work/fitted.blend" "$out/Horse.fbx"
"$here/paint.sh" "$colour" "$out/Horse_BaseColor.jpg" 2048
