#!/usr/bin/env bash
# build.sh <model.fbx> <colour texture> <out folder>: the static boar to Boar.fbx and Boar_BaseColor.jpg. Needs Blender and ImageMagick.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd); rig=$here; [ -d "$here/rig" ] && rig=$here/rig
src=$(realpath "$1"); tex=$(realpath "$2"); mkdir -p "$3"; out=$(realpath "$3"); tmp=$(mktemp -d); trap 'rm -r "$tmp"' EXIT
step() { blender -b -t 4 --factory-startup --python-exit-code 1 -P "$rig/$1.py" -- "${@:2}" 2>&1 | grep -E '^OUT|Error|, line [0-9]+' || true; }
magick "$tex" -resize 2048x2048 -quality 93 "$out/Boar_BaseColor.jpg"
step rig "$src" "$out/Boar_BaseColor.jpg" "$tmp/rigged.blend"
step check "$tmp/rigged.blend"
step export "$tmp/rigged.blend" "$tmp/Boar.fbx"
cp "$tmp/Boar.fbx" "$out/Boar.fbx"; ls -la "$out/Boar.fbx" "$out/Boar_BaseColor.jpg"
