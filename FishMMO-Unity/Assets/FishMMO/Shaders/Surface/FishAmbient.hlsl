#ifndef FISH_AMBIENT_INCLUDED
#define FISH_AMBIENT_INCLUDED

// The sky's ambient light as the scene is lit by it: SkySystem.ApplyAmbient's trilight (sky above,
// the horizon round, the ground below), published as globals every time it sets RenderSettings.
//
// Not SampleSH. Particles and curtains are drawn with Graphics.RenderMesh, and nothing binds light-probe
// coefficients to such a draw: SampleSH read zeros there, so rain, snow, splashes and the distant
// curtains were lit by the sun and its cloud shadow alone — orange under a low sun, and darker than the
// ground and the fog under a storm, where a white flake read as a speck of dirt.
half4 _FishAmbientSky;
half4 _FishAmbientEquator;
half4 _FishAmbientGround;

// The trilight Unity itself builds from those three colours: up-facing gets the sky, down-facing the
// ground, and what faces the horizon the equator, blended by the direction's height.
half3 FishTrilight(half3 direction)
{
    half3 d = normalize(direction);
    half up = saturate(d.y);
    half down = saturate(-d.y);
    half level = 1.0 - up - down;
    return _FishAmbientSky.rgb * up + _FishAmbientEquator.rgb * level + _FishAmbientGround.rgb * down;
}

// The same light for what stands on the ground: plants, leaves, stones, critters. The ground's own comes from RenderSettings,
// which takes the sky's colours as screen colours and darkens them, a dim one far more than a bright one. With the light above,
// plants stood ten times brighter than the soil wherever no sun reached: dusk, night, under a storm. These are the ground's
// when the sky is dim, and the sky's own by day (SkySystem.StandingAmbient). The rain, the snow and the curtains keep the sky's:
// they are seen against the fog and the cloud, which do too.
half4 _FishStandingSky;
half4 _FishStandingEquator;
half4 _FishStandingGround;

half3 FishStandingTrilight(half3 direction)
{
    half3 d = normalize(direction);
    half up = saturate(d.y);
    half down = saturate(-d.y);
    half level = 1.0 - up - down;
    return _FishStandingSky.rgb * up + _FishStandingEquator.rgb * level + _FishStandingGround.rgb * down;
}

#endif
