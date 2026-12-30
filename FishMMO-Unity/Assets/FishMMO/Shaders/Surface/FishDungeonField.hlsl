#ifndef FISHMMO_DUNGEON_FIELD_INCLUDED
#define FISHMMO_DUNGEON_FIELD_INCLUDED

// Where a dungeon's light goes (DungeonLightField.cs, published by DungeonLighting.cs), read for every pixel by whatever stands
// in it: the dungeon itself (FishDungeonLit.hlsl), the characters, doors and props in it (FishWeatherLitForwardPass.hlsl) and
// what floats in its air (FishDungeonAir.shader). One function lights them all, so a torch gives a wall and the creature
// before it the same light with the same flicker, on every quality: none of it needs a light of the engine's.
//
// Two measures. A dungeon for giants is the same dungeon built larger: its cells, its openings, its fires and their reach are in
// its own metres here, _FishDungeonNow.y of the world's to each. What is brought in or floats in the air keeps the world's.
//
// Four small textures, read texel by texel but the grid, no keyword, no sampler of its own. They are bound to one black texel
// from the start of the client (DungeonLighting.Clear) and _FishDungeonSize.w is 0 while no dungeon stands. Ahead of this
// file URP's Core.hlsl.
#include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"

// Two texels a light, FISH_DUNGEON_LIGHTS_ACROSS lights to a pair of rows: xyz its place, w its reach; rgb its colour, w its
// phase in hundredths before the point, 1000 more for one that is seen as a light from afar, and how much it wavers after it.
TEXTURE2D_FLOAT(_FishDungeonLights);
// Rows of texels, one after another as if they were one: for every cell what stands on its north, east, south and west side; for
// every cell again the place of its lights and what stands low down round it, for the mist (FishDungeonAir.shader); for every
// tile of the grid its number; then the lights, two a texel, four texels a place. DungeonLightField.WriteLists.
TEXTURE2D(_FishDungeonLists);
// The light the walls throw back and, in a, the open sky: eight nodes a cell, in tiles of four by four cells of one storey, the
// lower nodes of a tile beside the upper, each with a node more all round. Only where there are rooms. DungeonLightField.WriteGrid.
TEXTURE2D(_FishDungeonGrid);
// The nearest lights that are carried or cast, for a quality that draws no lights: two texels each, xyz place
// (the dungeon's metres from the grid's corner) and w reach (the world's), then the colour.
TEXTURE2D_FLOAT(_FishDungeonCarried);
// The world to the dungeon's metres from the grid's corner.
float4x4 _FishDungeonToGrid;
// xyz how many cells; w 1 while a dungeon stands, a half while its light is still being worked out.
float4 _FishDungeonSize;
// xy one over the grid's width and height in texels.
float4 _FishDungeonTiles;
// x seconds, wrapped; y the world's metres to one of the dungeon's; z the carried lights to draw here, none on a quality that draws lights itself; w the haze per metre
// of the world.
float4 _FishDungeonNow;
// The haze's own colour round the viewer, and in w how light it is there, 0 where that is not known.
float4 _FishDungeonHaze;
// The mist over the bottom of the great area the viewer is in: x the height of its surface, metres of the dungeon, y one over the
// metres it thins out in, z how much of a view it takes a metre of the world at the surface, w how much the air trembles with heat.
float4 _FishDungeonDeep;
float4 _FishDungeonDeepColour;

#ifndef FISH_DUNGEON_SAMPLER
#define FISH_DUNGEON_SAMPLER sampler_LinearClamp
#endif

// DungeonLightField's twins.
#define FISH_DUNGEON_CELL 5.0
#define FISH_DUNGEON_LIGHTS_ACROSS 256
#define FISH_DUNGEON_LIST_BITS 11
#define FISH_DUNGEON_TILES_ACROSS 100u
#define FISH_DUNGEON_TILE_NODES 10.0
#define FISH_DUNGEON_LIFT 0.15
#define FISH_DUNGEON_GRID_LIFT 0.6
#define FISH_DUNGEON_FLAME_WIDTH 0.26
#define FISH_DUNGEON_LEAST_SOFT 0.03
#define FISH_DUNGEON_WALL 0.3
#define FISH_DUNGEON_POST_AT 2.05
#define FISH_DUNGEON_QUARTER 1.25
#define FISH_DUNGEON_PIER 0.9
// A side: its kind in the low three bits (0 shut, 1 open, 2 an arch, 3 an open door, 4 a broken outer wall, and open with a pier
// up to the ceiling at its 5 right, 6 left end, 7 at both).
#define FISH_DUNGEON_KIND 7u
#define FISH_DUNGEON_POST_RIGHT 8u
#define FISH_DUNGEON_POST_LEFT 16u
// With an open door's kind the first of those flags means a barred opening from the waist up: half its width, its foot and its top.
#define FISH_DUNGEON_BARRED 8u
#define FISH_DUNGEON_WINDOW float3(1.9, 1.1, 3.6)
#define FISH_DUNGEON_RIM 32u
#define FISH_DUNGEON_FLAG_A 64u
#define FISH_DUNGEON_FLAG_B 128u

/// A direction of the world along the grid's own axes, as long as it was.
float3 FishDungeonTurned(float3 way)
{
    return mul((float3x3)_FishDungeonToGrid, way) * _FishDungeonNow.y;
}

/// A texel of the lists by its number: rows of 2048.
int2 FishDungeonTexel(int number)
{
    return int2(number & ((1 << FISH_DUNGEON_LIST_BITS) - 1), number >> FISH_DUNGEON_LIST_BITS);
}

uint4 FishDungeonBytes(int number)
{
    return (uint4)(LOAD_TEXTURE2D_LOD(_FishDungeonLists, FishDungeonTexel(number), 0) * 255.0 + 0.5);
}

uint FishDungeonWord(int number)
{
    uint4 bytes = FishDungeonBytes(number);
    return bytes.x | bytes.y << 8 | bytes.z << 16 | bytes.w << 24;
}

/// A cell's number in the whole box.
int FishDungeonNumber(int3 cell)
{
    int3 size = (int3)_FishDungeonSize.xyz;
    return (cell.y * size.z + cell.z) * size.x + cell.x;
}

/// How many cells the box has, and how many tiles a storey of it is wide and deep.
int3 FishDungeonCounts()
{
    int3 size = (int3)_FishDungeonSize.xyz;
    return int3(size.x * size.y * size.z, (size.x + 3) >> 2, (size.z + 3) >> 2);
}

/// Where the lights of a cell are: the first of their four texels, or x under 0 for a cell no light falls in.
int2 FishDungeonLightsOf(int3 cell)
{
    int3 counts = FishDungeonCounts();
    int place = (int)(FishDungeonWord(counts.x + FishDungeonNumber(cell)) & 0xFFFFFu);
    int first = (counts.x * 2 + counts.y * counts.z * (int)_FishDungeonSize.y + 3) & ~3;
    return place == 0 ? int2(-1, 0) : FishDungeonTexel(first + (place - 1) * 4);
}

uint4 FishDungeonSides(int3 cell)
{
    if (any(cell < 0) || any(cell >= (int3)_FishDungeonSize.xyz))
    {
        return uint4(0u, 0u, 0u, 0u);
    }
    return FishDungeonBytes(FishDungeonNumber(cell));
}

bool FishDungeonHolds(uint4 sides)
{
    return (sides.z & FISH_DUNGEON_FLAG_B) != 0u;
}

/// The cell whose light falls on a face, and its sides; false where there is none. What reaches down into the slab under a floor (a
/// floor's broken edge, a wall's foot, the skirt of a step) stands in no room, or in the ceiling of the one below: it takes
/// the light of the floor it belongs to, at that floor's height. DungeonLightField.Stand's twin.
bool FishDungeonStand(inout float3 at, half3 plain, out int3 cell, out uint4 sides)
{
    cell = (int3)floor(at / FISH_DUNGEON_CELL);
    sides = FishDungeonSides(cell);
    bool holds = FishDungeonHolds(sides);
    float over = at.y - (float)cell.y * FISH_DUNGEON_CELL;
    // Where the slab is open, or under the sky, the room below is where it is seen from. A ceiling faces down into its own.
    bool under = holds ? over > 4.5 && plain.y > -0.5h && (sides.x & FISH_DUNGEON_FLAG_A) == 0u && (sides.z & FISH_DUNGEON_FLAG_A) == 0u : over > 4.0;
    UNITY_BRANCH
    if (under)
    {
        int3 up = int3(cell.x, cell.y + 1, cell.z);
        uint4 above = FishDungeonSides(up);
        if (FishDungeonHolds(above))
        {
            cell = up;
            sides = above;
            at.y = (float)up.y * FISH_DUNGEON_CELL + 0.02;
            holds = true;
        }
    }
    UNITY_BRANCH
    if (!holds)
    {
        // Grown rock lies by a hand's breadth outside its cell where that ends in the middle of a cliff: it is that cell's all the same.
        float3 out_ = at + (float3)plain * 0.7;
        int3 near = (int3)floor(out_ / FISH_DUNGEON_CELL);
        uint4 theirs = FishDungeonSides(near);
        if (FishDungeonHolds(theirs))
        {
            at = out_;
            cell = near;
            sides = theirs;
            holds = true;
        }
    }
    return holds;
}

float FishDungeonEdge(float inside, float soft)
{
    float t = saturate(inside / (2.0 * soft) + 0.5);
    return t * t * (3.0 - 2.0 * t);
}

/// How far a cell's floor lies over its storey's, metres: in the flags of its west side.
float FishDungeonRaised(uint west)
{
    return (float)(west >> 6u) * FISH_DUNGEON_QUARTER;
}

/// How much of a light is seen past a pier, by how far the way to it misses the pier's middle. DungeonLightField.Past's twin.
float FishDungeonPast(float3 from, float3 d, float2 pier, float soft)
{
    float2 off = pier - from.xz;
    float along = dot(off, d.xz) / max(dot(d.xz, d.xz), 1e-5);
    return along <= 0.0 || along >= 1.0 ? 1.0 : FishDungeonEdge(length(off - d.xz * along) - FISH_DUNGEON_PIER, soft);
}

// How high an opening is `right` of its middle: x half its width, y its spring, z its rise (DungeonMesher).
float3 FishDungeonOpening(uint kind)
{
    return kind == 2u ? float3(1.5, 2.9, 0.7) : float3(1.2, 2.5, 0.5);
}

/// How much of a light at `to` is seen from `from`: 1 all of it, 0 none. DungeonLightField.Clear, line for line: from cell to
/// cell along the way, and at each side what stands there. `flame`: how wide the light is, which softens the edges.
float FishDungeonClear(float3 from, float3 to, uint4 here, float flame)
{
    float3 d = to - from;
    int3 c = (int3)floor(from / FISH_DUNGEON_CELL);
    int3 e = (int3)floor(to / FISH_DUNGEON_CELL);
    int3 way = int3(d.x > 0.0 ? 1 : -1, d.y > 0.0 ? 1 : -1, d.z > 0.0 ? 1 : -1);
    float3 per = 1.0 / max(abs(d), 1e-5);
    float3 low = (float3)c * FISH_DUNGEON_CELL;
    float3 next = float3(d.x > 0.0 ? low.x + FISH_DUNGEON_CELL - from.x : from.x - low.x,
        d.y > 0.0 ? low.y + FISH_DUNGEON_CELL - from.y : from.y - low.y,
        d.z > 0.0 ? low.z + FISH_DUNGEON_CELL - from.z : from.z - low.z) * per;
    float seen = 1.0;
    [loop]
    for (int guard = 0; guard < 26; guard++)
    {
        float t = min(next.x, min(next.y, next.z));
        if (all(c == e) || t >= 1.0)
        {
            return seen;
        }
        float soft = flame * t + FISH_DUNGEON_LEAST_SOFT;
        if (next.y <= next.x && next.y <= next.z)
        {
            // Up or down through a slab: the opening is the lower cell's.
            if (((way.y > 0 ? here.x : here.y) & FISH_DUNGEON_FLAG_A) == 0u)
            {
                return 0.0;
            }
            float2 at = (from + d * t).xz - (float2)c.xz * FISH_DUNGEON_CELL;
            uint4 beyond = FishDungeonSides(int3(c.x, c.y + way.y, c.z));
            uint4 lower = way.y > 0 ? here : beyond;
            if ((lower.x & FISH_DUNGEON_FLAG_B) != 0u)
            {
                seen *= FishDungeonEdge(1.75 - length(at - 0.5 * FISH_DUNGEON_CELL), soft);
            }
            else
            {
                seen *= (lower.x & FISH_DUNGEON_RIM) != 0u ? FishDungeonEdge(FISH_DUNGEON_CELL - at.y - soft, soft) : 1.0;
                seen *= (lower.y & FISH_DUNGEON_RIM) != 0u ? FishDungeonEdge(FISH_DUNGEON_CELL - at.x - soft, soft) : 1.0;
                seen *= (lower.z & FISH_DUNGEON_RIM) != 0u ? FishDungeonEdge(at.y - soft, soft) : 1.0;
                seen *= (lower.w & FISH_DUNGEON_RIM) != 0u ? FishDungeonEdge(at.x - soft, soft) : 1.0;
            }
            c.y += way.y;
            next.y += FISH_DUNGEON_CELL * per.y;
            here = beyond;
        }
        else
        {
            bool alongX = next.x <= next.z;
            uint side = alongX ? (way.x > 0 ? here.y : here.w) : (way.z > 0 ? here.x : here.z);
            uint kind = side & FISH_DUNGEON_KIND;
            if (kind == 0u || kind == 4u)
            {
                return 0.0;
            }
            // Measured at the wall's near face: an opening is as deep as the wall is thick.
            float nearer = max(0.0, t - FISH_DUNGEON_WALL * (alongX ? per.x : per.z));
            float3 at = from + d * nearer - (float3)c * FISH_DUNGEON_CELL;
            // Metres to the right of the side's middle, looking out.
            float right = alongX ? (0.5 * FISH_DUNGEON_CELL - at.z) * way.x : (at.x - 0.5 * FISH_DUNGEON_CELL) * way.z;
            int3 ahead = alongX ? int3(c.x + way.x, c.y, c.z) : int3(c.x, c.y, c.z + way.z);
            uint4 beyond = FishDungeonSides(ahead);
            // Over the edge of a raised floor, on either side.
            float raised = max(FishDungeonRaised(here.w), FishDungeonRaised(beyond.w));
            seen *= raised > 0.0 ? FishDungeonEdge(from.y + d.y * t - (float)c.y * FISH_DUNGEON_CELL - raised - soft, soft) : 1.0;
            if (kind == 1u || kind > 4u)
            {
                seen *= (side & FISH_DUNGEON_POST_RIGHT) != 0u ? FishDungeonEdge(FISH_DUNGEON_POST_AT - right, soft) : 1.0;
                seen *= (side & FISH_DUNGEON_POST_LEFT) != 0u ? FishDungeonEdge(FISH_DUNGEON_POST_AT + right, soft) : 1.0;
                // The edge of a floor or a ceiling that ends here.
                seen *= ((here.x ^ beyond.x) & FISH_DUNGEON_FLAG_A) != 0u ? FishDungeonEdge(4.5 - at.y, soft) : 1.0;
                seen *= ((here.y ^ beyond.y) & FISH_DUNGEON_FLAG_A) != 0u ? FishDungeonEdge(at.y - soft, soft) : 1.0;
                UNITY_BRANCH
                if (kind > 4u)
                {
                    // The corners the side runs between, its right end first.
                    float2 middle = ((float2)c.xz + 0.5 + 0.5 * (alongX ? float2(way.x, 0.0) : float2(0.0, way.z))) * FISH_DUNGEON_CELL;
                    float2 end = (alongX ? float2(0.0, -way.x) : float2(way.z, 0.0)) * (0.5 * FISH_DUNGEON_CELL);
                    seen *= kind != 6u ? FishDungeonPast(from, d, middle + end, soft) : 1.0;
                    seen *= kind != 5u ? FishDungeonPast(from, d, middle - end, soft) : 1.0;
                }
            }
            else if (kind == 3u && (side & FISH_DUNGEON_BARRED) != 0u)
            {
                float3 window = FISH_DUNGEON_WINDOW;
                seen *= FishDungeonEdge(window.x - abs(right), soft) * FishDungeonEdge(window.z - at.y, soft) * FishDungeonEdge(at.y - window.y, soft);
            }
            else
            {
                float3 opening = FishDungeonOpening(kind);
                float share = right / opening.x;
                seen *= FishDungeonEdge(opening.x - abs(right), soft) * FishDungeonEdge(opening.y + opening.z * (1.0 - share * share) - at.y, soft);
            }
            c = ahead;
            if (alongX)
            {
                next.x += FISH_DUNGEON_CELL * per.x;
            }
            else
            {
                next.z += FISH_DUNGEON_CELL * per.z;
            }
            here = beyond;
        }
        if (seen <= 0.001)
        {
            return 0.0;
        }
    }
    return 0.0;
}

// A place across a cell, kept on this side of the last node where a wall stands beyond it (DungeonLightField.Held).
float FishDungeonHeld(float v, uint side, float along, float height)
{
    uint kind = side & FISH_DUNGEON_KIND;
    float held = clamp(v, 0.25, 0.75);
    if (kind == 1u || kind > 4u)
    {
        return v;
    }
    if (kind == 0u || kind == 4u)
    {
        return held;
    }
    bool barred = kind == 3u && (side & FISH_DUNGEON_BARRED) != 0u;
    float across = (barred ? 1.9 : FishDungeonOpening(kind).x) / FISH_DUNGEON_CELL;
    return lerp(held, v, saturate((across + 0.08 - abs(along)) / 0.07) * saturate((0.76 - height) / 0.07) * (barred ? saturate((height - 0.2) / 0.07) : 1.0));
}

/// How much of the light from all round a face takes by which way it looks (up: its normal's height): most of a great area's comes
/// from below, or from above, and the grid's alpha tells which where it is under 0. DungeonLightField.Shaped's twin.
half FishDungeonShaped(half alpha, half up)
{
    return 1.0h - saturate(-alpha) * clamp((-alpha - 1.5h) * 2.0h, -1.0h, 1.0h) * up * 0.85h;
}

/// The grid at a point of a cell: rgb the light the walls throw back, a the open sky; under 0 where the light comes from.
half4 FishDungeonGridAt(float3 p, int3 cell, uint4 sides)
{
    float3 v = saturate(p / FISH_DUNGEON_CELL - (float3)cell);
    float3 g;
    g.x = FishDungeonHeld(v.x, v.x > 0.5 ? sides.y : sides.w, v.z - 0.5, v.y);
    g.z = FishDungeonHeld(v.z, v.z > 0.5 ? sides.x : sides.z, v.x - 0.5, v.y);
    // Through a ceiling or a floor only where all of it is open.
    uint slab = (v.y > 0.5 ? sides.x : sides.y) & (FISH_DUNGEON_FLAG_A | FISH_DUNGEON_FLAG_B);
    g.y = slab == FISH_DUNGEON_FLAG_A ? v.y : clamp(v.y, 0.25, 0.75);
    g = ((float3)cell + g) * 2.0;
    float level = clamp(g.y - 0.5, 0.0, _FishDungeonSize.y * 2.0 - 1.0);
    float under = floor(level);
    int low = (int)under, high = min(low + 1, (int)_FishDungeonSize.y * 2 - 1);
    // The tile the cell is in, and the one over or under it where the slab between them is open.
    int3 counts = FishDungeonCounts();
    int2 tile = cell.xz >> 2;
    int first = counts.x * 2 + tile.y * counts.y + tile.x, storey = counts.y * counts.z;
    uint lower = FishDungeonWord(first + (low >> 1) * storey), upper = lower;
    UNITY_BRANCH
    if ((high >> 1) != (low >> 1))
    {
        upper = FishDungeonWord(first + (high >> 1) * storey);
    }
    float2 at = g.xz - (float2)(tile * 8) + 1.0;
    float2 below = float2((float)(lower % FISH_DUNGEON_TILES_ACROSS) * 2.0 + (float)(low & 1), (float)(lower / FISH_DUNGEON_TILES_ACROSS)) * FISH_DUNGEON_TILE_NODES + at;
    float2 above = float2((float)(upper % FISH_DUNGEON_TILES_ACROSS) * 2.0 + (float)(high & 1), (float)(upper / FISH_DUNGEON_TILES_ACROSS)) * FISH_DUNGEON_TILE_NODES + at;
    half4 a = SAMPLE_TEXTURE2D_LOD(_FishDungeonGrid, FISH_DUNGEON_SAMPLER, below * _FishDungeonTiles.xy, 0);
    half4 b = SAMPLE_TEXTURE2D_LOD(_FishDungeonGrid, FISH_DUNGEON_SAMPLER, above * _FishDungeonTiles.xy, 0);
    return lerp(a, b, (half)(level - under));
}

// A surface as the lights see it. All directions from the grid's own axes.
struct FishDungeonFace
{
    float3 at;          // lifted off the surface, metres from the grid's corner
    half3 normal;       // with its bumps
    half3 plain;        // without
    half3 eye;          // toward the viewer
    half rough;         // the roughness squared
    half gloss;         // how much it shines, 0 not at all
};

/// What one light gives a face: xyz its light, added to `lit`; its highlight to `shine`.
void FishDungeonShine(FishDungeonFace face, float3 toLight, half3 light, inout half3 lit, inout half3 shine)
{
    float distance = max(length(toLight), 1e-3);
    half3 way = (half3)(toLight / distance);
    // A flame is no point: a surface edge-on to it still takes a little. What faces away takes none, whatever its bumps.
    half facing = saturate((dot(face.normal, way) + 0.12h) / 1.12h) * saturate(dot(face.plain, way) * 5.0h + 0.8h);
    lit += light * facing;
    if (face.gloss > 0.0h)
    {
        half3 h = normalize(way + face.eye);
        half nh = saturate(dot(face.normal, h));
        half lh = saturate(dot(way, h));
        half a2 = face.rough * face.rough;
        float down = (float)(nh * nh) * (a2 - 1.0) + 1.00001;
        // URP's one-lobe highlight (BRDF.hlsl's DirectBRDFSpecular), held so a wet stone by a torch does not burn white.
        half lobe = (half)min(a2 / (down * down * max(0.1, (float)(lh * lh)) * (face.rough * 4.0 + 2.0)), 24.0);
        shine += light * (lobe * face.gloss * facing);
    }
}

half FishDungeonFlicker(float beat)
{
    float amount = frac(beat);
    float phase = floor(beat) * 0.01;
    float t = _FishDungeonNow.x;
    // Two slow waves and a quick one: a flame, not a strobe.
    return (half)(1.0 + amount * 0.24 * (sin(t * 7.3 + phase * 4.0) * 0.5 + sin(t * 12.9 + phase * 7.0) * 0.3 + sin(t * 2.1 + phase) * 0.4));
}

float FishDungeonFalloff(float distance, float reach)
{
    float share = saturate(distance / reach);
    share *= share;
    float edge = 1.0 - share * share;
    return edge * edge / (distance * distance + 1.4);
}

void FishDungeonTorch(FishDungeonFace face, float2 entry, uint4 sides, inout half3 lit, inout half3 shine)
{
    uint2 bytes = (uint2)(entry * 255.0 + 0.5);
    uint number = bytes.x + ((bytes.y & 127u) << 8);
    if (number == 0u)
    {
        return;
    }
    number -= 1u;
    int2 at = int2(number % FISH_DUNGEON_LIGHTS_ACROSS, number / FISH_DUNGEON_LIGHTS_ACROSS * 2u);
    float4 place = LOAD_TEXTURE2D_LOD(_FishDungeonLights, at, 0);
    float3 toLight = place.xyz - face.at;
    float distance2 = dot(toLight, toLight);
    if (distance2 >= place.w * place.w)
    {
        return;
    }
    float strength = FishDungeonFalloff(sqrt(distance2), place.w);
    // Only a light that some of the cell does not see is followed through the doorways.
    if (bytes.y < 128u)
    {
        strength *= FishDungeonClear(face.at, place.xyz, sides, FISH_DUNGEON_FLAME_WIDTH);
    }
    if (strength > 1e-4)
    {
        float4 colour = LOAD_TEXTURE2D_LOD(_FishDungeonLights, int2(at.x, at.y + 1), 0);
        FishDungeonShine(face, toLight, (half3)(colour.rgb * strength) * FishDungeonFlicker(colour.w), lit, shine);
    }
}

/// The dungeon's own fires on a face, and on a quality with no lights the ones that are carried.
void FishDungeonFires(FishDungeonFace face, int3 cell, uint4 sides, out half3 lit, out half3 shine)
{
    lit = half3(0.0h, 0.0h, 0.0h);
    shine = half3(0.0h, 0.0h, 0.0h);
    int2 at = FishDungeonLightsOf(cell);
    [loop]
    for (int i = 0; i < 4 && at.x >= 0; i++)
    {
        float4 two = LOAD_TEXTURE2D_LOD(_FishDungeonLists, int2(at.x + i, at.y), 0);
        if (two.x + two.y < 0.001)
        {
            break;
        }
        FishDungeonTorch(face, two.xy, sides, lit, shine);
        FishDungeonTorch(face, two.zw, sides, lit, shine);
    }
    // The driver's word, not a keyword's: the clustered renderer declares _ADDITIONAL_LIGHTS even on a quality that draws none.
    int carried = (int)_FishDungeonNow.z;
    [loop]
    for (int k = 0; k < carried; k++)
    {
        float4 place = LOAD_TEXTURE2D_LOD(_FishDungeonCarried, int2(k, 0), 0);
        float3 toLight = place.xyz - face.at;
        // A torch in a hand is no larger in a giant's hall.
        float distance = length(toLight) * _FishDungeonNow.y;
        if (distance < place.w)
        {
            float strength = FishDungeonFalloff(distance, place.w) * FishDungeonClear(face.at, place.xyz, sides, FISH_DUNGEON_FLAME_WIDTH / _FishDungeonNow.y);
            FishDungeonShine(face, toLight, (half3)(LOAD_TEXTURE2D_LOD(_FishDungeonCarried, int2(k, 1), 0).rgb * strength), lit, shine);
        }
    }
    // Right beside a flame the light is held under white, its colour kept: the web's lowest quality has no range to spare.
    half peak = max(lit.r, max(lit.g, lit.b));
    lit /= 1.0h + 0.18h * peak;
}

/// How bright the sky's light is where this much of it is open: an eye in a dim room sees more by a small opening than its
/// share, and all there is only under the open sky.
half FishDungeonDay(half open)
{
    open = saturate(open);
    return open * (2.0h - open);
}

/// The part of the fires' light that is seen where this much of the sky's light falls (FishDungeonDay): all of it in a room and at
/// night, next to none in full daylight, which a torch cannot be told from. DungeonLighting.ByDay's twin.
half FishDungeonByDay(half day)
{
    half light = dot(_FishAmbientSky.rgb + _MainLightColor.rgb * 0.18h, half3(0.2126h, 0.7152h, 0.0722h)) * day * 4.0h;
    return 1.0h / (1.0h + light * light);
}

/// What is lit brighter than the screen can show, held under white with its colour kept: the project draws without a tone curve,
/// and snow in the sun would lose every drift and every crack to it. Up to the middle tones nothing changes.
half3 FishDungeonHeldUnderWhite(half3 colour)
{
    half peak = max(colour.r, max(colour.g, colour.b));
    half over = max(peak - 0.45h, 0.0h);
    return colour * ((peak - over + over / (1.0h + 1.35h * over)) / max(peak, 1e-3h));
}

/// How much more of the light from all round a dark surface shows than its colour would: an eye in a dim room finds the shape of a
/// black wall too. 1 from an ordinary stone's grey up.
half FishDungeonMadeOut(half3 albedo)
{
    half grey = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
    return clamp(sqrt(0.12h / max(grey, 1e-3h)), 1.0h, 3.0h);
}

/// The room's haze over a colour, lit by the light round the viewer.
half3 FishDungeonHazed(half3 colour, float distance)
{
    half through = (half)exp(-_FishDungeonNow.w * distance);
    return lerp(_FishDungeonHaze.rgb, colour, through);
}

/// How much thicker than usual, or thinner, the haze is at a place: it lies in banks that draw by slowly.
float FishDungeonBank(float3 at)
{
    float t = _FishDungeonNow.x;
    return sin(at.x * 0.23 + 1.6 * sin(at.z * 0.14 + t * 0.06) + t * 0.05) * sin(at.z * 0.19 + 1.4 * sin(at.y * 0.27 - at.x * 0.11 - t * 0.04)) + 0.45 * sin(at.x * 0.61 - t * 0.11 + 1.3 * sin(at.y * 0.5)) * sin(at.z * 0.57 + at.y * 0.83 + t * 0.09);
}

/// The haze in its banks between the viewer and a place, taken at two places on the way.
half3 FishDungeonBanked(half3 colour, float distance, float3 positionWS, half3 haze)
{
    float3 way = positionWS - _WorldSpaceCameraPos.xyz;
    float reach = min(1.0, 40.0 / max(distance, 1e-3));
    float banks = FishDungeonBank(_WorldSpaceCameraPos.xyz + way * (reach * 0.35)) + FishDungeonBank(_WorldSpaceCameraPos.xyz + way * (reach * 0.8));
    half through = (half)exp(-_FishDungeonNow.w * distance * (1.0 + 0.32 * banks));
    return lerp(haze, colour, through);
}

/// The same, and under it the mist that lies over a great area's bottom: thick down there, thinning out by the metre upward,
/// summed along the whole way from the eye.
half3 FishDungeonHazedBy(half3 colour, float distance, float3 positionWS, half3 haze)
{
    UNITY_BRANCH
    if (_FishDungeonDeep.z > 0.0)
    {
        float here = max(0.0, (dot(_FishDungeonToGrid[1], float4(_WorldSpaceCameraPos.xyz, 1.0)) - _FishDungeonDeep.x) * _FishDungeonDeep.y);
        float there = max(0.0, (dot(_FishDungeonToGrid[1], float4(positionWS, 1.0)) - _FishDungeonDeep.x) * _FishDungeonDeep.y);
        float apart = there - here;
        float mean = abs(apart) < 0.02 ? exp(-here) : (exp(-here) - exp(-there)) / apart;
        colour = lerp(_FishDungeonDeepColour.rgb, colour, (half)exp(-_FishDungeonDeep.z * distance * mean));
    }
    return FishDungeonBanked(colour, distance, positionWS, haze);
}

half3 FishDungeonHazedAt(half3 colour, float distance, float3 positionWS)
{
    return FishDungeonHazedBy(colour, distance, positionWS, (half3)_FishDungeonHaze.rgb);
}

/// The same before a surface whose light is known: haze glows round what is lit, and is dark before what is not.
half3 FishDungeonHazedLit(half3 colour, float distance, float3 positionWS, half3 around)
{
    half3 own = _FishDungeonHaze.rgb;
    half there = dot(around, half3(0.2126h, 0.7152h, 0.0722h));
    half share = _FishDungeonHaze.w > 1e-4 ? 0.6h : 0.0h;
    half lighter = clamp(there / max((half)_FishDungeonHaze.w, 1e-3h), 0.35h, 2.6h);
    half3 shade = around / max(there, 1e-3h);
    return FishDungeonHazedBy(colour, distance, positionWS, lerp(own, own * lighter * lerp(half3(1.0h, 1.0h, 1.0h), min(shade, 2.0h), 0.45h), share));
}

/// Hot air: what is far off trembles, most of all low down. Moves a point across the picture by a pixel or two and never nearer
/// or farther, the same in every pass that draws it, so it needs no copy of the picture and works on every quality.
float4 FishDungeonTremble(float4 positionCS, float3 positionWS)
{
    UNITY_BRANCH
    if (_FishDungeonDeep.w > 0.0)
    {
        float over = max(0.0, (dot(_FishDungeonToGrid[1], float4(positionWS, 1.0)) - _FishDungeonDeep.x) * 0.055);
        float t = _FishDungeonNow.x;
        float amount = _FishDungeonDeep.w * saturate((positionCS.w - 9.0) * 0.03) * exp(-over) * 0.0022;
        float2 wave = float2(sin(positionWS.y * 2.3 - t * 5.0 + positionWS.x * 0.7) + sin(positionWS.y * 4.1 - t * 8.0 + positionWS.z * 0.9), 0.6 * sin(positionWS.x * 1.7 + positionWS.z * 1.3 - t * 6.0));
        positionCS.xy += wave * (amount * positionCS.w);
    }
    return positionCS;
}

/// Everything in one call for what is not the dungeon itself: a character, a door, a chest. False outside. `open` is how much
/// open sky it sees: the sky's light and the sun's are to be held to that.
bool FishDungeonLight(float3 positionWS, half3 normalWS, half3 plainWS, half3 eyeWS, half perceptualRoughness, half gloss, out half3 lit, out half3 shine, out half open)
{
    lit = half3(0.0h, 0.0h, 0.0h);
    shine = half3(0.0h, 0.0h, 0.0h);
    open = 1.0h;
    float3 p = mul(_FishDungeonToGrid, float4(positionWS, 1.0)).xyz;
    FishDungeonFace face;
    face.normal = (half3)FishDungeonTurned(normalWS);
    face.plain = (half3)FishDungeonTurned(plainWS);
    face.eye = (half3)FishDungeonTurned(eyeWS);
    face.rough = max(perceptualRoughness * perceptualRoughness, 0.03h);
    face.gloss = gloss;
    // Lifted by the world's measure: a hand is as thick as ever.
    float lift = 1.0 / _FishDungeonNow.y;
    face.at = p + face.plain * (FISH_DUNGEON_LIFT * lift);
    int3 cell;
    uint4 sides;
    if (!FishDungeonStand(face.at, face.plain, cell, sides))
    {
        // A hand or a hem in a wall is still in the room.
        face.at = p;
        if (!FishDungeonStand(face.at, face.plain, cell, sides))
        {
            return false;
        }
    }
    FishDungeonFires(face, cell, sides, lit, shine);
    half4 grid = FishDungeonGridAt(face.at + face.normal * (FISH_DUNGEON_GRID_LIFT * lift), cell, sides);
    open = FishDungeonDay(grid.a);
    half fires = FishDungeonByDay(open);
    lit = (lit + grid.rgb * FishDungeonShaped(grid.a, face.normal.y)) * fires;
    shine *= fires;
    return true;
}

#endif
