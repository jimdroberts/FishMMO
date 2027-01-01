#ifndef FISHMMO_CARRIED_SNOW_INCLUDED
#define FISHMMO_CARRIED_SNOW_INCLUDED

// The snow something that moves carries on itself (CarriedSnow.cs): a character and all it wears and rides, an animal, a
// ship under sail. None of the ground's snow lies on it, neither the season's snow line nor what fell before it came: only
// what has gathered on it while snow fell there. Told by the renderer's own user value, so it needs no property, keyword or
// texture and the SRP batcher keeps the draw; a renderer without the key is scenery and takes the ground's snow as before.
//
// Include after FishSurface.hlsl.

#define FISH_CARRIED_SNOW_KEY   0x534E4F00u     // the upper 24 bits of a mover's user value
#define FISH_CARRIED_SNOW_WHOLE 63u             // the lower bits at a whole cap

// The rocks, props and buildings the GPU instances are scenery always, and have no user value.
bool FishCarriesSnow(out float carried)
{
    carried = 0.0;
#if defined(FISH_INDIRECT_TERRAIN)
    return false;
#else
    uint value = unity_RendererUserValue;
    carried = float(value & FISH_CARRIED_SNOW_WHOLE) / float(FISH_CARRIED_SNOW_WHOLE);
    return (value & 0xFFFFFF00u) == FISH_CARRIED_SNOW_KEY;
#endif
}

// How much of a carried cap shows on a surface whose normal points this far up: shoulders, a hat's crown and a horse's back,
// and with a wide soft edge, for cloth and fur hold a little on their slopes. No noise of the world's: it would swim over a
// body as it walks.
#define FISH_CARRIED_SNOW_BAND 0.22
float FishCarriedSnowAmount(float carried, float up)
{
    float edge = FishSnowLetsGo(carried, 0.0);
    return saturate(smoothstep(edge - FISH_CARRIED_SNOW_BAND, edge + FISH_CARRIED_SNOW_BAND, up) * (carried * 1.4 - 0.1));
}

// Lays the carried cap over a surface, in place. The sea washes off what is under it.
void FishCarriedSnowSurface(float carried, float3 worldPos, inout half3 albedo, inout half3 normalWS, inout half smoothness, inout half metallic)
{
    float amount = FishCarriedSnowAmount(carried, normalWS.y) * FishWaterOpen(worldPos);
    if (amount > 0.001)
    {
        float depth;
        half3 colour;
        half coverSmoothness;
        FishCoverLook(float4(carried, 0.0, 0.0, 0.0), depth, colour, coverSmoothness);
        albedo = lerp(albedo, colour, amount);
        smoothness = lerp(smoothness, coverSmoothness, amount);
        metallic = lerp(metallic, 0.0, amount);
        normalWS = normalize(lerp(normalWS, float3(0.0, 1.0, 0.0), amount * 0.35));
    }
}

#endif
