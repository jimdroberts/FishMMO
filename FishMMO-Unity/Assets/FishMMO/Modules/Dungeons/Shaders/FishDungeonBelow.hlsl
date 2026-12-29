#ifndef FISHMMO_DUNGEON_BELOW_INCLUDED
#define FISHMMO_DUNGEON_BELOW_INCLUDED

// The patterns of what lies at the bottom of a great area (DungeonDepths.cs). Made here, from the place and the fires' clock
// alone, so they are the same for every player and need no texture. Every movement goes round in whole hundredths of a turn a
// second: nothing jumps where the clock starts over.

float2 BelowHash(float2 p)
{
    float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.xx + q.yz) * q.zy);
}

float BelowNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(BelowHash(i).x, BelowHash(i + float2(1.0, 0.0)).x, f.x), lerp(BelowHash(i + float2(0.0, 1.0)).x, BelowHash(i + 1.0).x, f.x), f.y);
}

/// Plates that churn in their places: x how far it is to the nearest seam between two, y a number of the plate's own.
float2 BelowPlates(float2 p, float t, float churn)
{
    float2 i = floor(p), f = frac(p);
    float first = 8.0, second = 8.0, own = 0.0;
    [unroll] for (int y = -1; y <= 1; y++)
    {
        [unroll] for (int x = -1; x <= 1; x++)
        {
            float2 cell = float2(x, y), h = BelowHash(i + cell);
            float2 at = cell + 0.5 + 0.42 * sin(t * (floor(h * 12.0 + 4.0) * 0.01 * churn) + h.yx * 6.2831853) - f;
            float d = dot(at, at);
            if (d < first)
            {
                second = first;
                first = d;
                own = h.x;
            }
            else
            {
                second = min(second, d);
            }
        }
    }
    return float2(sqrt(second) - sqrt(first), own);
}

/// A slow wide circle everything on the surface goes round in: a current that never jumps.
float2 BelowDrift(float t, float metres)
{
    float s, c;
    sincos(t * 0.01, s, c);
    return float2(c, s) * metres;
}

#endif
