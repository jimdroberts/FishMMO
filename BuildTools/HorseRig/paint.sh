#!/usr/bin/env bash
# paint.sh <horse colour.jpg> <out.jpg> [size]: the horse's texture with a strip of tack colours under it (leather, pad, iron, rein), each with a little grain.
set -euo pipefail
s=${3:-2048}; h=$((s/16)); q=$((s/4)); t=$(mktemp -d); i=0
for c in '#4e2d1c' '#652724' '#87888a' '#8f9296'; do
  magick -size ${q}x$h xc:"$c" \( -size ${q}x$h -seed $((i+7)) plasma:fractal -colorspace Gray -blur 0x1 -normalize +level 78%,100% -colorspace sRGB \) -compose multiply -composite "$t/$i.png"; i=$((i+1)); done
magick "$t"/[0-3].png +append "$t/strip.png"; magick "$1" -resize ${s}x$s "$t/horse.png"
magick "$t/horse.png" "$t/strip.png" -append -resize ${s}x${s}! -quality 93 "$2"; rm -r "$t"
