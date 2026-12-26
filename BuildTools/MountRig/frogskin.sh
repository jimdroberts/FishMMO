#!/usr/bin/env bash
# frogskin.sh <frog colour.jpg> <out.jpg> [size]: the frog's texture; over it the tack's colours; over those the skin of the legs made in
# frogrig.py, out of patches of its own: the back's green round the outside, the thigh's brown inside.
set -euo pipefail
s=${3:-2048}; h=$((s/16)); l=$((s/4)); t=$(mktemp -d); magick "$1" -resize 8192x8192 "$t/big.png"
crop() { magick "$t/big.png" -crop $1 +repage -resize $((s/8))x$((l/4))! "$t/a.png"; magick "$t/a.png" \( +clone -flop \) +append "$t/r.png"; magick "$t/r.png" \( +clone -flip \) -append "$t/tile.png"; magick -size ${s}x$l tile:"$t/tile.png" "$2"; } # mirrored on itself: it repeats without a seam
crop 364x504+1896+7018 "$t/green.png"; crop 500x240+3170+7585 "$t/brown.png"
magick -size ${s}x$l gradient: -colorspace Gray -function Polynomial 4,-4,1 "$t/d.png"; magick -size ${s}x$l plasma:fractal -colorspace Gray -blur 0x$((s/60)) -normalize "$t/n.png"
magick "$t/d.png" "$t/n.png" -compose blend -define compose:args=12,88 -composite -level 7%,26% \( -size ${l}x$((s*88/100)) xc:white -size ${l}x$((s*8/100)) gradient:white-black -size ${l}x$((s-s*88/100-s*8/100)) xc:black -append -rotate -90 -colorspace Gray \) -compose multiply -composite "$t/m.png" # green outside, brown inside, the edge between them uneven
magick "$t/brown.png" "$t/green.png" "$t/m.png" -composite "$t/legs.png"
"$(dirname "$0")/strip.sh" "$t/strip.png" $s $h; magick "$1" -resize ${s}x$s "$t/animal.png"
magick "$t/legs.png" "$t/strip.png" "$t/animal.png" -append -resize ${s}x${s}! -quality 93 "$2"; rm -r "$t"
