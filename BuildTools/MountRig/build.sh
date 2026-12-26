#!/usr/bin/env bash
# build.sh <cow|llama|frog> <model.fbx> <its colour.jpg> <work folder> <out folder> [name]: a static model to the FBX and texture the game imports.
set -euo pipefail
export BEAST=$1; here=$(cd "$(dirname "$0")" && pwd); model=$(realpath "$2"); colour=$(realpath "$3"); mkdir -p "$4/work" "$5"; out=$(realpath "$5"); name=${6:-${1^}}; cd "$4"
step() { blender -b --factory-startup --python-exit-code 1 -P "$here/$1.py" -- "${@:2}" | { grep -E '^OUT|Error|, line' || true; }; }
rig=rig; paint=paint; if [ "$BEAST" = frog ]; then rig=frogrig; paint=frogskin; fi
magick "$colour" -resize 2048x2048 -quality 93 work/tex2k.jpg
step $rig "$model" work/rigged.blend
step tack work/rigged.blend work/tacked.blend
step export work/tacked.blend "$out/$name.fbx"
"$here/$paint.sh" "$colour" "$out/${name}_BaseColor.jpg" 2048
step feet "$out/$name.fbx"
