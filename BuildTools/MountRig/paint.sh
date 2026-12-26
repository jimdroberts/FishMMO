#!/usr/bin/env bash
# paint.sh <animal colour.jpg> <out.jpg> [size]: the animal's texture with a strip of tack colours under it (leather, pad, iron, rein).
set -euo pipefail
s=${3:-2048}; t=$(mktemp -d); "$(dirname "$0")/strip.sh" "$t/strip.png" $s $((s/16)); magick "$1" -resize ${s}x$s "$t/animal.png"
magick "$t/animal.png" "$t/strip.png" -append -resize ${s}x${s}! -quality 93 "$2"; rm -r "$t"
