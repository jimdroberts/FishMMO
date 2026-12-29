// The flat surface of still water: a flooded dungeon's, a cistern's, a region's (StillWater.cs, StillWaterDrawer.cs). Lit by a
// dungeon's own fires where one stands round it, and by the sky and the sun anywhere else. Seen from both sides.
Shader "FishMMO/Water/Still"
{
    Properties
    {
        _StillColour("Colour", Color) = (0.05, 0.28, 0.36, 1)
        _StillSee("Metres seen through it", Range(2, 200)) = 22
        _StillRipple("Ripples", Range(0, 1)) = 0.35
        _StillShine("Shine", Range(0, 2)) = 1
    }

    SubShader
    {
        // With the lakes and rivers: over what stands in it, under what floats in the air.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-98" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "StillWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex StillVertex
            #pragma fragment StillFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            // Whether there is a depth texture: the lowest quality has none.
            #pragma multi_compile_fragment _ _WATER_DEPTH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishDungeonField.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _StillColour;
                half _StillSee;
                half _StillRipple;
                half _StillShine;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings StillVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            /// The slope of a few low waves that cross each other. Made here, not read from a texture: this water comes with whatever
            /// asks for it. Far off they are finer than a pixel and only shimmer, so they are laid flat there.
            float2 StillSlope(float2 at, float distance)
            {
                static const float3 waves[6] = { float3(0.92, 0.39, 1.7), float3(-0.45, 0.89, 2.3), float3(0.31, -0.95, 3.1), float3(-0.98, -0.21, 4.3), float3(0.71, 0.70, 6.1), float3(-0.62, 0.78, 8.7) };
                float2 slope = 0.0;
                [unroll] for (int i = 0; i < 6; i++)
                {
                    float number = waves[i].z;
                    float seen = saturate(1.6 - distance * number * 0.012);
                    // Water a hand deep and more: the longer the wave, the faster it goes.
                    slope += waves[i].xy * (cos(dot(at, waves[i].xy) * number + _Time.y * sqrt(9.81 * number) * 0.45 + i * 1.9) * 0.03 * seen);
                }
                return slope;
            }

            half4 StillFragment(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 toEye = _WorldSpaceCameraPos - input.positionWS;
                float distance = max(length(toEye), 1e-3);
                half3 eye = (half3)(toEye / distance);
                bool above = toEye.y > 0.0;
                float2 slope = StillSlope(input.positionWS.xz, distance) * _StillRipple;
                half3 normal = normalize(half3(-slope.x, 1.0, -slope.y));
                half facing = saturate(abs(dot(normal, eye)));

                // ── Its light ──
                half3 round = FishTrilight(half3(0.0, 1.0, 0.0)), mirrored = FishTrilight(reflect(-eye, normal)), shine = 0.0;
                half day = 1.0;
                bool dungeon = false;
                UNITY_BRANCH
                if (_FishDungeonSize.w > 0.6)
                {
                    float3 at = mul(_FishDungeonToGrid, float4(input.positionWS, 1.0)).xyz;
                    int3 cell;
                    uint4 sides;
                    if (FishDungeonStand(at, half3(0.0, 1.0, 0.0), cell, sides))
                    {
                        dungeon = true;
                        half4 grid = FishDungeonGridAt(at, cell, sides);
                        day = FishDungeonDay(grid.a);
                        FishDungeonFace face;
                        face.at = at + float3(0.0, above ? FISH_DUNGEON_LIFT : -FISH_DUNGEON_LIFT, 0.0);
                        face.plain = above ? half3(0.0, 1.0, 0.0) : half3(0.0, -1.0, 0.0);
                        face.normal = above ? (half3)FishDungeonTurned(normal) : -(half3)FishDungeonTurned(normal);
                        face.eye = (half3)FishDungeonTurned(eye);
                        face.rough = 0.03h;
                        face.gloss = 0.35h * _StillShine;
                        half3 lit;
                        FishDungeonFires(face, cell, sides, lit, shine);
                        half fires = FishDungeonByDay(day);
                        shine *= fires;
                        // What it mirrors is the room: about as bright as the light its walls throw back.
                        mirrored = grid.rgb * (0.9h * fires) + mirrored * day;
                        round = (grid.rgb + lit * 0.5h) * fires + round * day;
                    }
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 sunLight = sun.color * (sun.shadowAttenuation * day);
                round += sunLight * saturate(sun.direction.y) * 0.5h;
                half3 between = normalize((half3)sun.direction + eye);
                shine += sunLight * (pow(saturate(dot(normal, between)), 400.0h) * 6.0h * _StillShine * (above ? 1.0h : 0.0h));

                // ── Through it ──
                half fresnel = 0.02h + 0.98h * pow(1.0h - facing, 5.0h);
                float through = 0.0;
                if (above)
                {
                    #if defined(_WATER_DEPTH)
                        float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                        float own = LinearEyeDepth(input.positionCS.z, _ZBufferParams), behind = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams);
                        through = distance * max(0.0, behind / max(own, 1e-3) - 1.0);
                    #else
                        // Nothing says how deep it is: as if it were a man's height.
                        through = 1.8 / max(facing, 0.12);
                    #endif
                }
                else
                {
                    // From below, all but a window overhead mirrors the deep.
                    fresnel = lerp(0.04h, 1.0h, smoothstep(0.70h, 0.62h, facing));
                    mirrored = _StillColour.rgb * round;
                }
                half kept = (half)exp(-through / max(1.0h, _StillSee * 0.6h));
                // Where it is shallow at a wall it has no hard edge.
                half edge = above ? saturate((half)through * 6.0h + 0.15h) : 1.0h;
                half covers = saturate(1.0h - kept * (1.0h - fresnel)) * edge;
                half3 body = _StillColour.rgb * round * 0.8h;
                half3 colour = (body * ((1.0h - kept) * (1.0h - fresnel)) + mirrored * fresnel) / max(1.0h - kept * (1.0h - fresnel), 0.02h);
                half glint = max(shine.r, max(shine.g, shine.b)) * edge;
                covers = saturate(covers + glint * 0.6h);
                colour += shine * edge / max(covers, 0.1h) * 0.6h;
                if (dungeon)
                {
                    colour = FishDungeonHazedAt(FishDungeonHeldUnderWhite(colour), distance, input.positionWS);
                }
                return half4(colour, covers);
            }
            ENDHLSL
        }
    }

    // What an eye under it sees: found through this shader, so that whatever ships the one ships the other.
    Dependency "Inside" = "FishMMO/Water/Still Inside"

    FallBack Off
}
