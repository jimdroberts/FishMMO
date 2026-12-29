// The mist over the bottom of a great area (DungeonDepths.cs): a few sheets one over another that wind through each other, so that it has
// depth from every side; and, where the design has them, faces that rise in it and are gone again.
Shader "FishMMO/Dungeon Below Mist"
{
    Properties
    {
        _MistColour("Colour, as it is seen", Color) = (0.3, 0.43, 0.42, 1)
        _MistThick("How much a sheet covers", Range(0, 1)) = 0.6
        _MistFaces("Faces in it", Range(0, 1)) = 0
        _MistBed("Whether it hides all under it", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "DungeonBelowMist"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex MistVertex
            #pragma fragment MistFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishDungeonField.hlsl"
            #include "FishDungeonBelow.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MistColour;
                float _MistThick;
                float _MistFaces;
                float _MistBed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 shore : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 at : TEXCOORD1;   // xy in the plan's metres, z which sheet, 0 the lowest .. 1 the highest
            };

            Varyings MistVertex(Attributes input)
            {
                Varyings o;
                float3 p = input.positionOS.xyz;
                float t = _FishDungeonNow.x;
                p.y += 0.55 * sin(p.x * 0.13 + t * 0.21 + input.shore.y * 9.0) * sin(p.z * 0.11 - t * 0.17);
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.at = float3(input.positionOS.xz, input.shore.y);
                return o;
            }

            /// A face, as deep as it is hollow: below nothing an eye or a mouth, over it brow and cheek. p from -1 to 1.
            float Face(float2 p, float open)
            {
                float skull = 1.0 - smoothstep(0.75, 1.0, length(p * float2(1.25, 0.95 - 0.12 * p.y)));
                float2 eye = float2(abs(p.x) - 0.32, p.y - 0.18);
                float eyes = 1.0 - smoothstep(0.10, 0.22, length(eye * float2(1.0, 1.25) + float2(0.0, 0.25 * eye.x)));
                float mouth = 1.0 - smoothstep(0.10, 0.24, length(float2(p.x, (p.y + 0.42) / (0.8 + 1.4 * open))));
                float nose = 1.0 - smoothstep(0.03, 0.09, length(float2(p.x * 1.4, p.y + 0.08)));
                return skull * (0.55 - 1.5 * max(eyes, max(mouth, nose * 0.6)));
            }

            half4 MistFragment(Varyings input) : SV_Target
            {
                float t = _FishDungeonNow.x;
                float2 p = input.at.xy;
                float sheet = input.at.z, distance = length(GetWorldSpaceViewDir(input.positionWS));
                float2 drift = BelowDrift(t, 34.0 - 60.0 * sheet);
                float2 q = p * 0.05 + drift * 0.05;
                q += 0.9 * float2(BelowNoise(q * 2.1 + 3.7), BelowNoise(q * 2.1 + 8.3));
                float cloud = BelowNoise(q + sheet * 11.0) * 0.55 + BelowNoise(q * 2.7 + sheet * 5.0) * 0.3 + BelowNoise(p * 0.42 + drift * 0.3) * 0.15;
                float covers = smoothstep(0.30 + 0.22 * sheet, 0.72, cloud) * _MistThick * (1.0 - 0.35 * sheet);
                half3 colour = (half3)(_MistColour.rgb * (0.62 + 0.75 * cloud));
                if (_MistFaces > 0.0 && sheet > 0.6)
                {
                    // One to a square of twenty metres, each on a beat of its own, turned as it likes.
                    float2 cell = floor(p / 20.0), h = BelowHash(cell + 17.0), g = BelowHash(cell + 71.0);
                    float beat = sin(t * (floor(h.x * 9.0 + 6.0) * 0.01) + h.y * 6.2831853);
                    float shown = smoothstep(0.35, 0.95, beat) * step(0.35, g.x) * _MistFaces;
                    if (shown > 0.0)
                    {
                        float s, c;
                        sincos(g.y * 6.2831853, s, c);
                        float2 to = (frac(p / 20.0) - 0.5 - (h - 0.5) * 0.25) * 20.0 / 6.5;
                        to += (float2(BelowNoise(p * 0.5 + drift), BelowNoise(p * 0.5 - drift)) - 0.5) * 0.22;
                        float face = Face(float2(to.x * c - to.y * s, to.x * s + to.y * c), smoothstep(0.6, 1.0, beat)) * shown;
                        colour *= (half)(1.0 + face * 0.95);
                        covers = saturate(covers + max(face, 0.0) * 0.35);
                    }
                }
                // Not a sheet to an eye that is level with it or in it.
                float over = abs(input.positionWS.y - _WorldSpaceCameraPos.y) / max(distance, 0.1);
                covers *= saturate(over * 5.0) * saturate((distance - 1.0) * 0.4);
                // The lowest of all hides that there is nothing under it.
                covers = max(covers, _MistBed);
                return half4(_MistBed > 0.5 ? FishDungeonHazedAt(colour, distance, input.positionWS) : FishDungeonHazed(colour, distance), (half)covers);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
