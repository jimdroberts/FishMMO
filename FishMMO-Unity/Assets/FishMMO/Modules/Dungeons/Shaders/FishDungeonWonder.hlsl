#ifndef FISHMMO_DUNGEON_WONDER_INCLUDED
#define FISHMMO_DUNGEON_WONDER_INCLUDED

// What shines by itself in a great area (DungeonWonders.cs): the vertices both of its shaders take, and how they move. A thing may
// turn round a line and rise and sink, by the fires' clock, so everybody sees it in the same place.

CBUFFER_START(UnityPerMaterial)
    float4 _WonderBack;
    float _WonderKind;
CBUFFER_END

struct WonderAttributes
{
    float4 positionOS : POSITION;
    float4 normalOS : NORMAL;   // w 1 where the pivot and the axis are there at all
    float2 uv : TEXCOORD0;      // only of crystal, of what falls and of beams
    float4 colour : TEXCOORD1;
    float4 pivot : TEXCOORD2;   // xyz what it turns round, w how fast: whole numbers, 6 hundredths of a radian a second each
    float4 axis : TEXCOORD3;    // xyz the line, w metres up and down
};

struct WonderVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 colour : TEXCOORD2;
    float4 uvAt : TEXCOORD3;    // xy the mesh's own, zw its place on the plan
    float2 torn : TEXCOORD4;    // of what falls: -1 to 1 across it, 0 to 1 down it
};

float3 WonderTurned(float3 v, float3 axis, float s, float c)
{
    return v * c + cross(axis, v) * s + axis * (dot(axis, v) * (1.0 - c));
}

WonderVaryings WonderVertex(WonderAttributes input)
{
    WonderVaryings o;
    float3 p = input.positionOS.xyz, n = input.normalOS.xyz;
    float t = _FishDungeonNow.x;
    bool moves = input.normalOS.w > 0.5;
    if (moves && (input.pivot.w != 0.0 || input.axis.w != 0.0))
    {
        float s, c;
        // The clock starts over after a hundred whole turns of one radian a second: whole hundredths never jump.
        sincos(t * input.pivot.w * 0.06, s, c);
        p = input.pivot.xyz + WonderTurned(p - input.pivot.xyz, input.axis.xyz, s, c);
        n = WonderTurned(n, input.axis.xyz, s, c);
        p.y += input.axis.w * sin(t * 0.69 + input.pivot.x * 0.7 + input.pivot.y);
    }
    if (_WonderKind > 3.5 && input.colour.w > 0.0)
    {
        // Leaves and cloth: what hangs free moves in the air.
        float2 at = input.positionOS.xz * 0.31 + input.positionOS.y * 0.17;
        p.xz += input.colour.w * float2(sin(t * 1.13 + at.x + at.y) + 0.4 * sin(t * 2.71 + at.x * 3.1), cos(t * 0.87 + at.y * 1.3));
    }
    o.positionWS = TransformObjectToWorld(p);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(n);
    o.colour = input.colour;
    o.uvAt = float4(input.uv, input.positionOS.xz);
    o.torn = moves ? input.pivot.xy : 0.0;
    return o;
}

/// What falls, in streaks that run down it: x how thick it is here, y how bright. uv in metres, v down.
float2 WonderFalling(float2 uv, float t, float speed)
{
    float down = uv.y - t * speed;
    float2 a = float2(uv.x * 2.3, down * 0.32), b = float2(uv.x * 6.1 + 4.0, down * 0.85), c = float2(uv.x * 0.8 + 9.0, down * 0.16);
    float broad = BelowNoise(c), mid = BelowNoise(a), fine = BelowNoise(b);
    return float2(saturate(broad * 0.7 + mid * 0.6), saturate(mid * 0.65 + fine * 0.6 - 0.2));
}

/// How far inside its torn edges a place on a fall is: under 0 it is not there.
float WonderTorn(float2 torn, float2 uv, float t, float speed)
{
    float down = uv.y - t * speed;
    float edge = BelowNoise(float2(torn.x > 0.0 ? 3.0 : 11.0, down * 0.55)) * 0.26 + BelowNoise(float2(torn.x > 0.0 ? 7.0 : 23.0, down * 1.7)) * 0.12;
    return 1.0 - edge - abs(torn.x) + 0.2 * torn.y * torn.y;
}

#endif
