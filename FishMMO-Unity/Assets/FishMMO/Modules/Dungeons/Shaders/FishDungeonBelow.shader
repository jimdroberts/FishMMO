// Molten rock, raw magic and rot at the bottom of a great area (DungeonDepths.cs): a level sheet that heaves a little, shines by
// itself, and is lit from nowhere else. Its light on the rock is the dungeon's own (AreaSurface.Glows).
Shader "FishMMO/Dungeon Below"
{
    Properties
    {
        _BelowKind("0 molten rock, 1 magic, 2 rot", Float) = 0
        [HDR] _BelowLow("Its darkest", Color) = (0.012, 0.008, 0.007, 1)
        [HDR] _BelowMid("Between", Color) = (0.75, 0.09, 0.008, 1)
        [HDR] _BelowHigh("Its brightest", Color) = (3.2, 1.35, 0.32, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "DungeonBelow"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex BelowVertex
            #pragma fragment BelowFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishDungeonField.hlsl"
            #include "FishDungeonBelow.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BelowLow;
                float4 _BelowMid;
                float4 _BelowHigh;
                float _BelowKind;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 shore : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 at : TEXCOORD1;   // xy in the plan's metres, z how far from any shore, 0..1
            };

            Varyings BelowVertex(Attributes input)
            {
                Varyings o;
                float3 p = input.positionOS.xyz;
                float t = _FishDungeonNow.x;
                p.y += (0.16 * sin(p.x * 0.21 + t * 0.4) * sin(p.z * 0.17 - t * 0.3) + 0.07 * sin(p.x * 0.63 - p.z * 0.4 + t * 0.7)) * input.shore.x;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.at = float3(input.positionOS.xz, input.shore.x);
                return o;
            }

            half4 BelowFragment(Varyings input) : SV_Target
            {
                float t = _FishDungeonNow.x;
                float2 p = input.at.xy;
                float distance = length(GetWorldSpaceViewDir(input.positionWS));
                float shore = saturate(1.0 - input.at.z * 2.2);
                // What is finer than a few pixels only shimmers: it goes over into its own mean.
                float pixel = max(length(ddx(p)), length(ddy(p)));
                float broad = BelowNoise(p * 0.045 + BelowDrift(t, 2.0) + 7.3), mid = BelowNoise(p * 0.19 - BelowDrift(t, 3.0));
                float2 warped = p + (float2(BelowNoise(p * 0.11 + 3.1), BelowNoise(p * 0.11 + 9.7)) - 0.5) * 7.0;
                half3 colour;
                if (_BelowKind < 0.5)
                {
                    // ── Molten rock: a dark crust in plates, torn where it is hottest, glowing in every seam. ──
                    float hot = saturate(broad * 1.5 - 0.42 + shore * 0.35);
                    float2 large = BelowPlates(warped * 0.14 + BelowDrift(t, 1.5), t, 1.0);
                    float2 small = BelowPlates(warped * 0.47 + 5.0 + BelowDrift(t, 2.5), t, 2.0);
                    float keep = saturate(1.5 - pixel * 0.9);
                    float seam = 1.0 - smoothstep(0.0, 0.10 + 0.32 * hot, large.x + (mid - 0.5) * 0.16);
                    float vein = (1.0 - smoothstep(0.0, 0.07 + 0.25 * hot, small.x)) * keep + 0.18 * (1.0 - keep);
                    float grain = BelowNoise(p * 2.3) * 0.6 + BelowNoise(p * 6.1) * 0.4;
                    // Whole pools with no crust, that come and go.
                    float pool = smoothstep(0.55, 0.8, hot + 0.25 * (large.y - 0.5) + 0.08 * sin(t * 0.21 + large.y * 40.0));
                    float heat = saturate(max(seam, max(vein * (0.28 + 0.6 * hot), pool * (0.62 + 0.38 * mid))) + 0.12 * hot);
                    heat *= 0.9 + 0.1 * sin(t * 0.7 + p.x * 0.13 + p.y * 0.09);
                    heat = saturate(heat - (1.0 - pool) * (grain - 0.5) * 0.35 * keep);
                    colour = (half3)(_BelowLow.rgb * (0.6 + 0.9 * grain) * (0.75 + 0.5 * large.y));
                    colour += (half3)(_BelowMid.rgb * smoothstep(0.06, 0.55, heat) + _BelowHigh.rgb * pow(saturate(heat), 3.2));
                }
                else if (_BelowKind < 1.5)
                {
                    // ── Raw magic: threads of light that wind through one another. ──
                    float2 q = warped * 0.085;
                    q += 1.4 * float2(BelowNoise(q * 1.7 + BelowDrift(t, 6.0)), BelowNoise(q * 1.7 - BelowDrift(t, 6.0) + 4.0));
                    float a = abs(BelowNoise(q * 1.3 + BelowDrift(t, 4.0)) * 2.0 - 1.0), b = abs(BelowNoise(q * 3.1 - BelowDrift(t, 7.0)) * 2.0 - 1.0);
                    float thread = pow(saturate(1.0 - a), 7.0) + 0.45 * pow(saturate(1.0 - b), 9.0) * saturate(1.6 - pixel);
                    float2 spark = BelowPlates(p * 0.9 + BelowDrift(t, 9.0), t, 6.0);
                    colour = (half3)(lerp(_BelowLow.rgb, _BelowMid.rgb, saturate(broad * 0.7 + mid * 0.6 - 0.25)) + _BelowHigh.rgb * saturate(thread));
                    colour += (half3)(_BelowHigh.rgb * (pow(saturate(spark.x), 6.0) * step(0.86, spark.y) * saturate(1.4 - pixel * 2.0)));
                }
                else
                {
                    // ── Rot: a skin with scum on it, and blisters that swell and burst. ──
                    float2 blister = BelowPlates(warped * 0.6, t, 1.5);
                    float beat = frac(t * (floor(blister.y * 14.0 + 5.0) * 0.01) + blister.y * 7.0);
                    float swell = smoothstep(0.25, 0.7, blister.x) * smoothstep(0.0, 0.7, beat) * step(beat, 0.93) * step(0.55, blister.y);
                    float scum = smoothstep(0.35, 0.75, mid * 0.6 + BelowNoise(warped * 0.7) * 0.5);
                    colour = (half3)lerp(_BelowLow.rgb, _BelowMid.rgb, saturate(scum * 0.8 + broad * 0.35));
                    colour += (half3)(_BelowHigh.rgb * (0.10 * shore + 0.8 * swell * saturate(1.5 - pixel) + 0.12 * (1.0 - scum)));
                }
                colour *= (half)(1.0 + 0.35 * shore);
                colour = FishDungeonHeldUnderWhite(colour);
                return half4(FishDungeonHazedAt(colour, distance, input.positionWS), 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
