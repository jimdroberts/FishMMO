#ifndef FISHMMO_DUNGEON_LIT_INCLUDED
#define FISHMMO_DUNGEON_LIT_INCLUDED

// Vertices: position, normal, tangent (along +U, its w giving +V) and UV0 in metres in the cell's own frame. With
// _DUNGEON_INK (ModularShape's joined kits) also what the material would say: colour the tint, UV1 the three layers in
// 255ths, UV2 the tiling, the bumps and the gloss, so all of a kit's surfaces are one draw.
// Points made as the game runs are smaller still: the place is counted in 65535ths of the mesh, which its object's size makes
// metres of, and its w says which row of _ModularInks (ModularInks.cs) the look is in, 32768 more for what is grown and has
// neither tangent nor UV0, 16384 more for a piece seen from so far that it has neither: its pattern lies by its place as well. The normal's w is how light the point is. A place with no w of its own reads 1: a point in full.
// A tangent whose w is 0 has no side: grown rock and ground (SculptNet), whose pattern lies by its place in the dungeon,
// laid on from the two sides it faces most and blended where it turns from one to the other.

#include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
#include "Assets/FishMMO/Shaders/Surface/FishDungeonField.hlsl"
#if defined(FISH_DUNGEON_PASS_FORWARD)
// The weather's cover, one number for the whole land (FishWeather.hlsl's first lines): x snow, y wet.
float4 _FishWeatherCover;
#endif

CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor;
    half4 _EmissionColor;
    float4 _DungeonTiling;
    float4 _FishLookSlices;
    float _FishLookEmissionSlice;
    float _WorldUv;
    half _Smoothness;
    half _BumpScale;
    half _OcclusionStrength;
    half _DungeonSky;
    half _DungeonContact;
    half _DungeonSnow;
    half _DungeonWet;
    half _DungeonPulse;
CBUFFER_END

struct DungeonAttributes
{
    float4 positionOS : POSITION;
    float4 normalOS : NORMAL;
#if defined(FISH_DUNGEON_PASS_FORWARD)
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
#if defined(_DUNGEON_INK)
    half4 colour : COLOR;
    float4 layers : TEXCOORD1;
    float4 settings : TEXCOORD2;
#endif
#endif
};

#if defined(FISH_DUNGEON_PASS_FORWARD)

#if defined(_DUNGEON_INK)
TEXTURE2D_FLOAT(_ModularInks);
#endif

// One sampler for the three: every generated map is imported Repeat, trilinear, aniso 8.
TEXTURE2D_ARRAY(_FishLookColour);   SAMPLER(sampler_FishLookColour);
TEXTURE2D_ARRAY(_FishLookNormal);
TEXTURE2D_ARRAY(_FishLookMask);

struct DungeonVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    half4 tangentWS : TEXCOORD2;
    float3 uvFog : TEXCOORD3;   // z the outdoors' fog
#if defined(_DUNGEON_INK)
    half4 tint : TEXCOORD4;     // a the bumps' strength
    nointerpolation float4 layers : TEXCOORD5;   // w the gloss, less one under nought for a piece without a side of its own
#endif
    nointerpolation float2 tiling : TEXCOORD6;       // how often the pattern comes again in a metre
};

DungeonVaryings DungeonVertex(DungeonAttributes input)
{
    DungeonVaryings o = (DungeonVaryings)0;
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    o.positionCS = FishDungeonTremble(TransformWorldToHClip(o.positionWS), o.positionWS);
    o.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS.xyz);
#if defined(_DUNGEON_INK)
    bool built = false;
    uint small = (uint)round(input.positionOS.w * 65535.0);
    if (small < 65535u)
    {
        int row = (int)(small & 16383u);
        input.colour = (half4)LOAD_TEXTURE2D_LOD(_ModularInks, int2(0, row), 0);
        input.colour.rgb *= (half)input.normalOS.w;
        input.layers = LOAD_TEXTURE2D_LOD(_ModularInks, int2(1, row), 0) / 255.0;
        input.settings = LOAD_TEXTURE2D_LOD(_ModularInks, int2(2, row), 0);
        if (small >= 16384u)
        {
            input.tangentOS = float4(1.0, 0.0, 0.0, 0.0);
            input.uv = 0.0;
            // Built and not grown: no beds in it.
            built = small < 32768u;
        }
    }
#endif
    o.tangentWS = half4((half3)TransformObjectToWorldDir(input.tangentOS.xyz), (half)(input.tangentOS.w * GetOddNegativeScale()));
    float2 uv = input.uv;
    if (_WorldUv > 0.5)
    {
        // The rock outside: where it is in the world, along its own tangent, so pieces baked apart run on.
        uv = float2(dot(o.positionWS, (float3)o.tangentWS.xyz), dot(o.positionWS, (float3)(cross(o.normalWS, o.tangentWS.xyz) * o.tangentWS.w)));
    }
#if defined(_DUNGEON_INK)
    o.uvFog.xy = input.tangentOS.w == 0.0 ? input.settings.xy : uv * input.settings.xy;
    // The tint is written as a screen colour, as a material's is before the engine reads it.
    o.tint = half4(SRGBToLinear(input.colour.rgb), (half)input.settings.z);
    o.layers = float4(round(input.layers.xyz * 255.0), built ? -1.0 - input.settings.w : input.settings.w);
    o.tiling = input.settings.xy;
#else
    o.tiling = _DungeonTiling.xy;
    o.uvFog.xy = input.tangentOS.w == 0.0 ? _DungeonTiling.xy : uv * _DungeonTiling.xy + _DungeonTiling.zw;
#endif
    o.uvFog.z = ComputeFogFactor(o.positionCS.z);
    return o;
}

// What a quality with lights draws besides the dungeon's own fires, none of which is a light of the engine's: a torch in a
// hand, a spell.
void DungeonAdditionalLight(float3 positionWS, float2 screenUV, FishDungeonFace face, inout half3 lit, inout half3 shine)
{
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1.0, 1.0, 1.0, 1.0));
        FishDungeonShine(face, FishDungeonTurned(light.direction), light.color * (half)(light.distanceAttenuation * light.shadowAttenuation), lit, shine);
    }
#endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS, half4(1.0, 1.0, 1.0, 1.0));
        FishDungeonShine(face, FishDungeonTurned(light.direction), light.color * (half)(light.distanceAttenuation * light.shadowAttenuation), lit, shine);
    LIGHT_LOOP_END
#endif
}

// How much of the near walls, floor and ceiling a point feels: the foot of a wall and a corner are darker. From the plan, so
// it costs no texture. A surface never shades itself.
half DungeonContact(float3 at, half3 plain, uint4 sides)
{
    float2 to = float2(at.x, at.z);
    // The way to each wall's face: north, east, south, west.
    float4 away = float4(FISH_DUNGEON_CELL - to.y, FISH_DUNGEON_CELL - to.x, to.y, to.x) - FISH_DUNGEON_WALL;
    float4 along = abs(float4(to.x, to.y, to.x, to.y) - 0.5 * FISH_DUNGEON_CELL);
    uint4 kinds = sides & FISH_DUNGEON_KIND;
    // Before an opening there is no wall to feel.
    float4 barred = float4(kinds == 3u) * float4((sides & FISH_DUNGEON_BARRED) != 0u);
    float4 opening = float4(kinds == 2u) * 1.5 + float4(kinds == 3u) * lerp(1.2, FISH_DUNGEON_WINDOW.x, barred);
    // A side with a pier at its end (over 4) is open.
    float4 stands = float4(kinds != 1u) * float4(kinds < 5u) * (opening > 0.5 ? saturate((along - opening) * 4.0 + 0.5) : 1.0);
    // Under and over a barred opening the wall goes on.
    stands = max(stands, barred * (1.0 - saturate((at.y - FISH_DUNGEON_WINDOW.y) * 4.0 + 0.5) * saturate((FISH_DUNGEON_WINDOW.z - at.y) * 4.0 + 0.5)));
    float4 side = float4(abs(plain.z), abs(plain.x), abs(plain.z), abs(plain.x));
    float4 dark = stands * exp(-max(away, 0.0) * 2.6) * (1.0 - side);
    float2 slabs = float2((sides.y & FISH_DUNGEON_FLAG_A) == 0u, (sides.x & FISH_DUNGEON_FLAG_A) == 0u && (sides.z & FISH_DUNGEON_FLAG_A) == 0u);
    float2 level = slabs * exp(-max(float2(at.y, 4.5 - at.y), 0.0) * 2.6) * (1.0 - abs(plain.y));
    float4 left = 1.0 - 0.5 * dark;
    return (half)(left.x * left.y * left.z * left.w * (1.0 - 0.5 * level.x) * (1.0 - 0.4 * level.y));
}

// One way of laying a pattern on: where in it a point is, how that changes from pixel to pixel, and which ways in the world
// its U and V run.
struct DungeonLaid
{
    float2 uv;
    float2 across;
    float2 down;
    half3 along;
    half3 up;
};

// From the side one axis looks at. The changes are the place's own, so that nothing shows where a neighbour chose another axis.
DungeonLaid DungeonLay(uint axis, float3 at, float3 across, float3 down, float3 faces, float3x3 ways, float2 tiling)
{
    float turned = axis == 0u ? (faces.x > 0.0 ? -1.0 : 1.0) : axis == 2u ? (faces.z > 0.0 ? 1.0 : -1.0) : 1.0;
    DungeonLaid laid;
    if (axis == 0u)
    {
        laid.uv = float2(at.z * turned, at.y);
        laid.across = float2(across.z * turned, across.y);
        laid.down = float2(down.z * turned, down.y);
        laid.along = (half3)(ways[2] * turned);
        laid.up = (half3)ways[1];
    }
    else if (axis == 1u)
    {
        laid.uv = at.xz;
        laid.across = across.xz;
        laid.down = down.xz;
        laid.along = (half3)ways[0];
        laid.up = (half3)ways[2];
    }
    else
    {
        laid.uv = float2(at.x * turned, at.y);
        laid.across = float2(across.x * turned, across.y);
        laid.down = float2(down.x * turned, down.y);
        laid.along = (half3)(ways[0] * turned);
        laid.up = (half3)ways[1];
    }
    laid.uv *= tiling;
    laid.across *= tiling;
    laid.down *= tiling;
    return laid;
}

half3 DungeonPattern(DungeonLaid laid, float3 slices, half bumps, out half4 mask, out half3 normalTS)
{
    normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookNormal, sampler_FishLookColour, laid.uv, slices.y, laid.across, laid.down), bumps);
    mask = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookMask, sampler_FishLookColour, laid.uv, slices.z, laid.across, laid.down);
    return SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookColour, sampler_FishLookColour, laid.uv, slices.x, laid.across, laid.down).rgb;
}

// ── Depth in the pattern itself ──

// Metres of relief full red stands for. What is over half red is metal and has no depth (KitPaint.MaskMap; the structure art's metallic).
#define FISH_DUNGEON_DEEPEST 0.5
// Steps down into the relief, at a glance and seen straight on.
#define FISH_DUNGEON_STEPS 14.0
#define FISH_DUNGEON_FEWEST 6.0

/// How far along the view, in metres, what one sees of the relief lies behind the face it is drawn on (before it below 0): joints
/// lie back and stones stand out as one goes by. Only the picture: what one walks on and leans at is the face.
float DungeonSunken(DungeonLaid laid, float slice, float2 tiling, float3 ray, float3 plain, float near)
{
    half2 told = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookMask, sampler_FishLookColour, laid.uv, slice, laid.across, laid.down).rb;
    float deep = told.x < 0.5h ? told.x * FISH_DUNGEON_DEEPEST * near : 0.0;
    if (deep < 0.002)
    {
        return 0.0;
    }
    float slant = max(0.3, -dot(ray, plain)), way = deep / slant;
    float2 go = float2(dot(ray, (float3)laid.along), dot(ray, (float3)laid.up)) * tiling * way;
    float steps = lerp(FISH_DUNGEON_STEPS, FISH_DUNGEON_FEWEST, saturate(slant * 1.2 - 0.2)), each = 1.0 / floor(steps);
    // The face is the relief's middle.
    float2 from = laid.uv - go * 0.5;
    float along = 0.0, over = 1.0;
    [loop] for (int i = 0; i < 14; i++)
    {
        along += each;
        float left = 1.0 - along, stands = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookMask, sampler_FishLookColour, from + go * along, slice, laid.across, laid.down).b;
        float into = stands - left;
        if (into >= 0.0 || along >= 1.0)
        {
            // Between the last step over it and the first one in it.
            along -= each * saturate(into / max(1e-4, into + over));
            break;
        }
        over = -into;
    }
    return (along - 0.5) * way;
}

// ── What years have done to it ──

/// Smooth chance over a face, about -0.5..0.5, from the grit of every set drawn so large that a grain of it is a stain.
half DungeonStain(float2 at, float2 across, float2 down)
{
    return SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookColour, sampler_FishLookColour, at, 0.0, across, down).g - 0.5h;
}

half4 DungeonForwardFragment(DungeonVaryings input) : SV_Target
{
#if defined(_DUNGEON_INK)
    float3 slices = input.layers.xyz;
    half3 tint = input.tint.rgb;
    half bumps = input.tint.a;
    bool built = input.layers.w < -0.5;
    half gloss = (half)(built ? -1.0 - input.layers.w : input.layers.w);
#else
    float3 slices = max(_FishLookSlices.xyz, 0.0);
    half3 tint = _BaseColor.rgb;
    half bumps = _BumpScale;
    half gloss = _Smoothness;
    const bool built = false;
#endif
    half3 plain = normalize(input.normalWS);
    float3 p = mul(_FishDungeonToGrid, float4(input.positionWS, 1.0)).xyz;
    bool standing = _FishDungeonSize.w > 0.25;

    // ── The pattern: along the piece's own U and V, or, on grown rock, by the place. ──
    float3 place = standing ? p : input.positionWS;
    float3 placeAcross = ddx(place), placeDown = ddy(place);
    DungeonLaid laid;
    laid.uv = input.uvFog.xy;
    laid.across = ddx(input.uvFog.xy);
    laid.down = ddy(input.uvFog.xy);
    laid.along = normalize(input.tangentWS.xyz);
    laid.up = cross(plain, laid.along) * input.tangentWS.w;
    DungeonLaid other = laid;
    half less = 0.0h;
    [branch] if (abs(input.tangentWS.w) < 0.5h)
    {
        // The dungeon's three ways as they lie in the world.
        float3x3 ways = float3x3(1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0);
        if (standing)
        {
            ways = float3x3(normalize(_FishDungeonToGrid[0].xyz), normalize(_FishDungeonToGrid[1].xyz), normalize(_FishDungeonToGrid[2].xyz));
        }
        float3 faces = mul(ways, (float3)plain);
        // A thin wall is lit as if it were round. The pattern is laid by how its faces really lie, or it would be drawn out
        // down the length of them.
        float3 flatly = cross(placeDown, placeAcross);
        float even = dot(flatly, flatly);
        if (even > 1e-16)
        {
            flatly *= rsqrt(even);
            float same = dot(flatly, faces);
            faces = normalize(lerp(same < 0.0 ? -flatly : flatly, faces, smoothstep(0.62, 0.86, abs(same))));
        }
        float3 size = abs(faces);
        uint most = size.x > size.y && size.x > size.z ? 0u : size.y > size.z ? 1u : 2u;
        uint least = size.x < size.y && size.x <= size.z ? 0u : size.y <= size.z ? 1u : 2u;
        // A face square to an axis is that axis's own whichever of the others is called the least.
        least = least == most ? (most + 1u) % 3u : least;
        uint middle = 3u - most - least;
        // Nothing is left of the second where the third takes its place.
        float under = max(size[least], 0.35);
        float2 parts = saturate(float2(size[most], size[middle]) - under);
        parts = parts * parts * parts + float2(1e-5, 0.0);
        less = (half)(parts.y / (parts.x + parts.y));
        laid = DungeonLay(most, place, placeAcross, placeDown, faces, ways, input.uvFog.xy);
        other = DungeonLay(middle, place, placeAcross, placeDown, faces, ways, input.uvFog.xy);
    }
    // ── Near by the pattern has depth. ──
    float3 sight = input.positionWS - _WorldSpaceCameraPos.xyz;
    float afar = length(sight), nearly = saturate(1.7 - afar * 0.13);
    [branch] if (nearly > 0.01)
    {
        float3 ray = sight / max(afar, 1e-3);
        float sunken = DungeonSunken(laid, slices.z, input.tiling, ray, (float3)plain, nearly);
        laid.uv += float2(dot(ray, (float3)laid.along), dot(ray, (float3)laid.up)) * input.tiling * sunken;
        other.uv += float2(dot(ray, (float3)other.along), dot(ray, (float3)other.up)) * input.tiling * sunken;
    }
    // Gloss in alpha, occlusion in green: the two slots of one map (ProceduralArtLookArrays).
    half4 mask;
    half3 normalTS;
    half3 albedo = DungeonPattern(laid, slices, bumps, mask, normalTS);
    half3 n = normalTS.x * laid.along + normalTS.y * laid.up + normalTS.z * plain;
    [branch] if (less > 0.01h)
    {
        half4 otherMask;
        half3 otherTS;
        albedo = lerp(albedo, DungeonPattern(other, slices, bumps, otherMask, otherTS), less);
        mask = lerp(mask, otherMask, less);
        n = lerp(n, otherTS.x * other.along + otherTS.y * other.up + otherTS.z * plain, less);
    }
    // Near by, the grit and the pores every surface has (the first layer of each set), so that nothing is smooth close to.
    half close = (half)saturate(1.4 - length(GetWorldSpaceViewDir(input.positionWS)) * 0.07);
    [branch] if (close > 0.0h)
    {
        float2 fine = laid.uv * 5.3, fineAcross = laid.across * 5.3, fineDown = laid.down * 5.3;
        half3 grain = UnpackNormalScale(SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookNormal, sampler_FishLookColour, fine, 0.0, fineAcross, fineDown), close);
        half tone = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookColour, sampler_FishLookColour, fine, 0.0, fineAcross, fineDown).g;
        n += grain.x * laid.along + grain.y * laid.up;
        albedo *= lerp(1.0h, 2.0h * tone, close);
    }
    [branch] if (abs(input.tangentWS.w) < 0.5h && !built)
    {
        // Grown rock is large: over the whole of it lie beds and stains, so that no two stretches look alike.
        float3 q = place + 1.7 * sin(place.zxy * 0.23 + 1.3);
        float stain = sin(q.x * 0.31 + q.y * 0.17) * sin(q.z * 0.27 - q.y * 0.21) + 0.5 * sin(q.x * 0.83 - q.z * 0.61) * sin(q.y * 0.74 + q.z * 0.35);
        // Beds of harder and softer stone, each of its own thickness and hardness: a hard one ends in an edge that catches the light, with
        // dirt under it. In patches, and nowhere that a bed is smaller than a pixel or two.
        float lies = q.y * 0.95 + 0.8 * sin(q.x * 0.19 + 0.6) + 0.7 * sin(q.z * 0.17) + 0.22 * sin(q.x * 0.9 + q.z * 0.7) + 0.35 * sin(q.y * 0.41);
        float layer = floor(lies), across = lies - layer;
        float3 hard = frac(sin(float3(layer - 1.0, layer, layer + 1.0) * 12.9898) * 437.585);
        float edge = 0.10 + 0.12 * hard.y, foot = saturate(1.0 - across / edge), turn = foot * foot * (3.0 - 2.0 * foot);
        float upright = saturate(1.25 - 1.6 * abs(plain.y)) * saturate(1.5 - fwidth(lies) * 5.0) * saturate(0.75 + 0.8 * stain);
        float step_ = (hard.x - hard.y) * upright, tone = lerp(hard.y, hard.x, turn) - 0.5;
        albedo *= (half)((1.0 + 0.28 * stain + 0.26 * tone * upright) * (1.0 - 0.2 * saturate(step_) * foot * (1.0 - foot) * 4.0));
        half3 upward = standing ? (half3)normalize(_FishDungeonToGrid[1].xyz) : half3(0.0h, 1.0h, 0.0h);
        n += upward * (half)(1.5 * step_ * foot * (1.0 - foot) * 4.0 * -1.0);
    }
    // ── What was built is not one stone over and over: it has darkened in broad stains, and water has run down its walls. ──
    half stained = 0.0h;
    [branch] if (abs(input.tangentWS.w) > 0.5h || built)
    {
        half3 turnedTo = standing ? (half3)FishDungeonTurned(plain) : plain;
        half3 to = abs(turnedTo);
        bool level = to.y > 0.7h, east = to.x > to.z;
        float2 face_ = level ? place.xz : float2(east ? place.z : place.x, place.y);
        float2 faceAcross = level ? placeAcross.xz : float2(east ? placeAcross.z : placeAcross.x, placeAcross.y);
        float2 faceDown = level ? placeDown.xz : float2(east ? placeDown.z : placeDown.x, placeDown.y);
        half broad = DungeonStain(face_ * 0.031 + 0.17, faceAcross * 0.031, faceDown * 0.031);
        half less_ = DungeonStain(face_.yx * float2(0.117, -0.117) + 0.61, faceAcross.yx * 0.117, faceDown.yx * 0.117);
        stained = clamp(broad * 3.4h + less_ * 1.8h, -0.6h, 0.6h);
        albedo *= (1.0h + 0.42h * stained) * lerp(half3(0.93h, 0.99h, 1.05h), half3(1.05h, 1.0h, 0.9h), saturate(0.5h - broad * 4.0h));
        if (!level)
        {
            float2 thin = float2(0.17, 0.0075);
            half run = DungeonStain(face_ * thin + 0.29, faceAcross * thin, faceDown * thin);
            albedo *= 1.0h - 0.34h * saturate(run * 7.0h + broad * 2.0h);
        }
    }
    n = normalize(n);
    albedo *= tint;
    // ── A great area's own stone, and the moss, ash or frost on it: one number of the renderer's (AreaDesign.Painted). ──
    uint painted = unity_RendererUserValue;
    half matted = 0.0h;
    [branch] if (painted != 0u)
    {
        albedo *= half3(painted & 31u, painted >> 5 & 31u, painted >> 10 & 31u) / 31.0h;
        half3 cover = half3(painted >> 15 & 15u, painted >> 19 & 15u, painted >> 23 & 15u) / 15.0h;
        half covered = half(painted >> 27) / 31.0h;
        [branch] if (covered > 0.01h)
        {
            half patches = (half)(sin(place.x * 0.71 + 1.3 * sin(place.z * 0.37)) * sin(place.z * 0.63 + 1.1 * sin(place.y * 0.45 + place.x * 0.29)));
            half drift = (half)(sin(place.x * 0.23 + 1.7 * sin(place.z * 0.19 + 2.0)) * sin(place.z * 0.29 + 1.4 * sin(place.x * 0.17)));
            // It grows in clumps: the grit of every set, drawn large, is as good a clump as any.
            float2 clumpAt = laid.uv * 1.7 + laid.uv.yx * float2(0.31, -0.31);
            float2 clumpAcross = laid.across * 1.75, clumpDown = laid.down * 1.75;
            half clump = SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookColour, sampler_FishLookColour, clumpAt, 0.0, clumpAcross, clumpDown).g;
            half3 tuft = UnpackNormalScale(SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookNormal, sampler_FishLookColour, clumpAt, 0.0, clumpAcross, clumpDown), 1.0h);
            // On what faces up, in patches, and first in the hollows of the stone: what is trodden stays bare.
            covered *= 0.86h;
            half reach = saturate(n.y * 0.55h + plain.y * 0.45h) + 0.26h * patches + 0.42h * (0.5h - mask.g) + 0.5h * (clump - 0.5h);
            matted = smoothstep(1.0h - covered, 1.4h - covered, reach) * 0.94h;
            half3 grown = cover * cover;
            // What is green is not one green: old growth goes brown and dull, fresh growth is dark.
            half green = saturate((grown.g - max(grown.r, grown.b)) * 14.0h);
            half3 old = dot(grown, half3(0.3h, 0.5h, 0.2h)) * half3(1.25h, 1.02h, 0.5h);
            grown = lerp(grown, old, green * saturate(0.45h + 0.4h * drift + 0.25h * patches));
            grown *= 0.35h + 1.0h * clump + 0.3h * mask.g;
            albedo = lerp(albedo, grown, matted);
            n = normalize(n + (tuft.x * laid.along + tuft.y * laid.up) * (matted * 1.1h));
        }
    }
    half3 emission = _EmissionColor.rgb;
    if (_FishLookEmissionSlice >= 0.0)
    {
        emission *= SAMPLE_TEXTURE2D_ARRAY_GRAD(_FishLookColour, sampler_FishLookColour, laid.uv, _FishLookEmissionSlice, laid.across, laid.down).rgb;
    }
    // What is over half red is metal: it has no colour but in what it mirrors. What lies on it hides it.
    half metal = saturate((mask.r - 0.52h) * 4.2h) * (1.0h - matted);
    half occlusion = lerp(1.0h, mask.g, _OcclusionStrength);
    half smoothness = mask.a * gloss * (1.0h - 0.8h * matted) * (1.0h + 0.5h * stained);
    float3 toEye = GetWorldSpaceViewDir(input.positionWS);
    float distance = length(toEye);
    half3 eye = (half3)(toEye / max(distance, 1e-3));

    // ── Where in the dungeon this is. ──
    FishDungeonFace face;
    face.plain = (half3)FishDungeonTurned(plain);
    face.at = p + face.plain * FISH_DUNGEON_LIFT;
    int3 cell;
    uint4 sides;
    bool inside = FishDungeonStand(face.at, face.plain, cell, sides) && standing;
    // Out of doors with no dungeon round it (a picture of a piece); the outer half of a broken wall; dark until the light is worked out.
    half open = !standing ? 1.0h : _FishDungeonSize.w < 0.75 ? 0.0h : 0.75h;
    half bare = open;
    half3 around = _FishDungeonSize.w > 0.25 && _FishDungeonSize.w < 0.75 ? 0.08h : 0.0h;
    if (inside)
    {
        half4 grid = FishDungeonGridAt(p + (half3)FishDungeonTurned(n) * (FISH_DUNGEON_LIFT + FISH_DUNGEON_GRID_LIFT), cell, sides);
        bare = saturate(grid.a);
        open = FishDungeonDay(bare);
        around = grid.rgb * FishDungeonShaped(grid.a, (half)FishDungeonTurned(n).y);
        float3 at = p - (float3)cell * FISH_DUNGEON_CELL;
        half felt = lerp(1.0h, DungeonContact(at, face.plain, sides), _DungeonContact);
        occlusion *= felt;
        [branch] if ((sides.y & FISH_DUNGEON_FLAG_A) == 0u)
        {
            // Damp stands in the foot of a wall, and what is swept off a floor's middle by feet lies along its edges.
            half damp = (half)saturate(1.3 - at.y * 1.1 + 1.6 * stained) * (1.0h - abs(face.plain.y)) * step(0.0, (float)at.y);
            half dirt = saturate((1.0h - felt) * 2.0h + stained * 0.9h - 0.22h) * saturate(face.plain.y * 3.0h - 1.8h);
            half grey = dot(albedo, half3(0.3h, 0.55h, 0.15h));
            albedo = lerp(albedo, grey * half3(0.62h, 0.6h, 0.5h), damp * 0.55h);
            albedo = lerp(albedo, (grey * 0.55h + 0.035h) * half3(1.12h, 0.98h, 0.8h), dirt * 0.65h);
            smoothness = lerp(smoothness + 0.1h * damp, 0.08h, dirt * 0.8h);
            n = normalize(lerp(n, plain, dirt * 0.45h));
            metal *= 1.0h - dirt * 0.8h;
        }
    }

    // ── What lies on it: water, and snow where the sky is open. ──
    half reached = smoothstep(0.25h, 0.6h, bare);
    half wet = saturate(_DungeonWet + (half)_FishWeatherCover.y * reached);
    albedo *= 1.0h - 0.35h * wet;
    smoothness = lerp(smoothness, max(smoothness, 0.78h), wet * saturate(0.4h + plain.y));
    half snow = saturate(max(_DungeonSnow, (half)_FishWeatherCover.x) * reached);
    if (snow > 0.0h)
    {
        // First in the hollows of the stone and where it is flattest.
        half lies = smoothstep(1.0h - snow, 1.3h - snow, saturate(plain.y) * (1.25h - 0.35h * mask.g)) * step(0.01h, snow);
        // It softens the ground's shape and does not hide it: without that shape snow is a white sheet by day.
        albedo = lerp(albedo, half3(0.83h, 0.87h, 0.92h) * (0.8h + 0.2h * mask.g), lies);
        n = normalize(lerp(n, plain, lies * 0.35h));
        smoothness = lerp(smoothness, 0.3h, lies);
        occlusion = lerp(occlusion, 1.0h, lies * 0.25h);
        metal *= 1.0h - lies;
    }

    half perceptual = 1.0h - smoothness;
    face.normal = (half3)FishDungeonTurned(n);
    face.eye = (half3)FishDungeonTurned(eye);
    face.rough = max(perceptual * perceptual, 0.03h);
    face.gloss = smoothness > 0.05h ? lerp(0.04h, 0.6h, metal) : 0.0h;
    half3 mirrored = lerp(half3(1.0h, 1.0h, 1.0h), albedo, metal);
    half3 bareMetal = albedo * metal;
    albedo *= 1.0h - metal;

    // ── The fires, and what the walls throw back of them. ──
    half3 lit = 0.0h;
    half3 shine = 0.0h;
    if (inside)
    {
        FishDungeonFires(face, cell, sides, lit, shine);
    }
    half3 carried = 0.0h;
    DungeonAdditionalLight(input.positionWS, GetNormalizedScreenSpaceUV(input.positionCS), face, carried, shine);
    half fires = FishDungeonByDay(inside ? open : 0.0h);
    lit *= fires;
    carried *= fires;
    around *= fires;
    shine *= fires;
    // A flame right at a corner reaches into it; what comes from all round does not.
    half madeOut = FishDungeonMadeOut(albedo + bareMetal);
    half3 colour = albedo * ((lit + carried) * lerp(0.8h, 1.0h, occlusion) + around * (occlusion * madeOut));
    // A glossy face mirrors the lit room round it, most at a glance.
    half facingEye = saturate(dot(n, eye));
    half glance = (1.0h - facingEye) * (1.0h - facingEye);
    colour += shine * mirrored * occlusion + around * (occlusion * smoothness * smoothness * (0.04h + 0.5h * glance * glance));
    // Metal mirrors the whole of the lit room, a rough one as a blur of it.
    colour += bareMetal * ((lit + carried) * 0.35h + around * madeOut) * occlusion;

    // ── The sky and the sun: through broken walls, and where there is no roof. ──
    if (open > 0.002h)
    {
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#else
        float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
        Light sun = GetMainLight(shadowCoord, input.positionWS, half4(1.0, 1.0, 1.0, 1.0));
        half3 beam = sun.color * (half)sun.distanceAttenuation;
        half3 sky = (FishTrilight(n) + beam * 0.18h) * open;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        // Where the sun's shadows are drawn, its own patch of light on the floor.
        half reach = smoothstep(0.02h, 0.2h, bare) * (half)sun.shadowAttenuation;
#else
        // Where they are not, only what stands in the open is known to be in the sun.
        half reach = smoothstep(0.55h, 0.85h, bare);
#endif
        half3 sunLit = 0.0h;
        half3 sunShine = 0.0h;
        FishDungeonFace upright = face;
        upright.normal = n;
        upright.plain = plain;
        upright.eye = eye;
        FishDungeonShine(upright, sun.direction, beam * reach, sunLit, sunShine);
        colour += (albedo * (sky * (occlusion * madeOut) + sunLit) + bareMetal * (sky * occlusion + sunLit * 0.35h) + sunShine * mirrored) * _DungeonSky;
    }

    colour = FishDungeonHeldUnderWhite(colour);

    // ── What glows by itself: signs, runes, lava, which heaves slowly. ──
    if (_DungeonPulse > 0.0h)
    {
        float t = _FishDungeonNow.x;
        half heave = (half)(sin(t * 0.7 + p.x * 0.9 + p.z * 0.6) * 0.5 + sin(t * 0.43 - p.x * 0.5 + p.z * 1.1 + p.y) * 0.5);
        emission *= 1.0h + _DungeonPulse * heave;
    }
    colour += emission;

    // The outdoors' fog only as far in as the sky reaches; the room's own haze over all of it.
    colour = lerp(colour, (half3)MixFog(colour, input.uvFog.z), standing ? open : 1.0h);
    if (standing)
    {
        colour = FishDungeonHazedLit(colour, distance, input.positionWS, around);
    }
    return half4(colour, 1.0h);
}

#endif

#if defined(FISH_DUNGEON_PASS_SHADOW) || defined(FISH_DUNGEON_PASS_DEPTH) || defined(FISH_DUNGEON_PASS_DEPTHNORMALS)

struct DungeonDepthVaryings
{
    float4 positionCS : SV_POSITION;
#if defined(FISH_DUNGEON_PASS_DEPTHNORMALS)
    half3 normalWS : TEXCOORD0;
#endif
};

#if defined(FISH_DUNGEON_PASS_SHADOW)
float3 _LightDirection;
float3 _LightPosition;
#endif

DungeonDepthVaryings DungeonDepthVertex(DungeonAttributes input)
{
    DungeonDepthVaryings o = (DungeonDepthVaryings)0;
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS.xyz);
#if defined(FISH_DUNGEON_PASS_SHADOW)
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
        float3 lightDirectionWS = normalize(_LightPosition - positionWS);
    #else
        float3 lightDirectionWS = _LightDirection;
    #endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
#else
    o.positionCS = FishDungeonTremble(TransformWorldToHClip(positionWS), positionWS);
#endif
#if defined(FISH_DUNGEON_PASS_DEPTHNORMALS)
    o.normalWS = (half3)normalWS;
#endif
    return o;
}

#if defined(FISH_DUNGEON_PASS_DEPTHNORMALS)
half4 DungeonDepthNormalsFragment(DungeonDepthVaryings input) : SV_Target
{
    float3 n = normalize(input.normalWS);
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormalWS = PackNormalOctQuadEncode(n);
    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
    return half4(PackFloat2To888(remappedOctNormalWS), 0.0);
#else
    return half4(n, 0.0);
#endif
}
#else
half4 DungeonDepthFragment(DungeonDepthVaryings input) : SV_Target
{
    return half4(input.positionCS.z, 0.0, 0.0, 0.0);
}
#endif

#endif

#endif
