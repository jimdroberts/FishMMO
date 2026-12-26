#!/usr/bin/env bash
# strip.sh <out.png> <width> <height>: the tack's colours side by side, each with a little grain: leather, pad, iron, rein.
set -euo pipefail
q=$(($2/4)); t=$(mktemp -d); i=0
for c in '#4e2d1c' '#652724' '#87888a' '#4a3022'; do
  magick -size ${q}x$3 -seed $((i+7)) plasma:fractal -colorspace Gray -blur 0x1 -normalize +level 82%,118% "$t/n.png" 2>/dev/null
  magick -size ${q}x$3 xc:"$c" \( -size ${q}x$3 -seed $((i+7)) plasma:fractal -colorspace Gray -blur 0x1 -normalize +level 78%,100% -colorspace sRGB \) -compose multiply -composite "$t/$i.png"; i=$((i+1)); done
magick "$t"/[0-3].png +append "$1"; rm -r "$t"
