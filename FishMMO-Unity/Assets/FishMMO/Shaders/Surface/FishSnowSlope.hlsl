#ifndef FISHMMO_SNOW_SLOPE_INCLUDED
#define FISHMMO_SNOW_SLOPE_INCLUDED

// How steep the ground can be and still hold snow. `up` is the upward part of the ground's normal: 1 on the level, 0 on a
// wall. Snow lies whole on anything a person can walk up, and slides off soon after: between the two is a narrow band, so
// a mountain shows white slopes and dark crags and no grey between them.
//
// SnowSlopeShape is the C# twin (what the camera is kept out of); the grass asks the same question to know what is buried.

#define FISH_SNOW_LIFT_FULL 0.90    // 26 degrees: the snow stands at its whole height up to here
#define FISH_SNOW_LIFT_BARE 0.64    // 50 degrees: none of it stands past here

// The share of its height the snow keeps on this slope, 0..1.
float FishSnowLiftHold(float up)
{
    float t = saturate((up - FISH_SNOW_LIFT_BARE) / (FISH_SNOW_LIFT_FULL - FISH_SNOW_LIFT_BARE));
    return t * t * (3.0 - 2.0 * t);
}

#define FISH_SNOW_DUST_UP 0.87      // 30 degrees: where a dusting lets go
#define FISH_SNOW_DEEP_UP 0.70      // 46 degrees: where a full cover lets go
#define FISH_SNOW_PACK_UP 0.08      // how much steeper the high mountain's old pack clings (to 52 degrees)

// Where a cover this deep lets go of the ground, as the upward part of the normal.
float FishSnowLetsGo(float depth, float pack)
{
    return lerp(FISH_SNOW_DUST_UP, FISH_SNOW_DEEP_UP, saturate(depth)) - FISH_SNOW_PACK_UP * saturate(pack);
}

#endif
