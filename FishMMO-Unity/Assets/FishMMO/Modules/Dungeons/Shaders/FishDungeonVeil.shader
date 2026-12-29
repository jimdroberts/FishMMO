// What is seen through in a great area (DungeonWonders.cs): beams of light, water and magic that fall, spray, the veil in a standing hoop.
// The colour's w says which: up to 1 light in the air and how much of it is seen, over 1 what falls, and 1 less how much of that.
Shader "FishMMO/Dungeon Veil"
{
    Properties
    {
        [HideInInspector] _WonderKind("Not used here", Float) = 3
        _WonderBack("The light round it", Color) = (0.2, 0.2, 0.2, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "DungeonVeil"
            Tags { "LightMode" = "UniversalForward" }
            // Light is added, water covers: the colour is multiplied already.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex WonderVertex
            #pragma fragment VeilFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishDungeonField.hlsl"
            #include "FishDungeonBelow.hlsl"
            #include "FishDungeonWonder.hlsl"

            half4 VeilFragment(WonderVaryings input) : SV_Target
            {
                float t = _FishDungeonNow.x;
                float3 view = GetWorldSpaceViewDir(input.positionWS);
                float distance = length(view);
                float3 eye = view / max(distance, 0.001);
                float facing = abs(dot(normalize(input.normalWS), eye));
                float near = saturate((distance - 0.8) * 0.5);
                if (input.colour.w > 1.0)
                {
                    // ── What falls and is seen through. ──
                    float2 falls = WonderFalling(input.uvAt.xy, t, 4.0);
                    float covers = saturate((falls.x * 0.8 + falls.y * 0.9 - 0.25) * (input.colour.w - 1.0) * 1.35) * near * smoothstep(0.0, 0.30, WonderTorn(input.torn, input.uvAt.xy, t, 4.0));
                    float shine = 0.45 + 0.9 * falls.y * falls.y;
                    half3 colour = (half3)(input.colour.rgb * shine * saturate(_WonderBack.rgb * 1.6 + 0.28));
                    colour = FishDungeonHeldUnderWhite(colour);
                    return half4(FishDungeonHazedAt(colour, distance, input.positionWS) * (half)covers, (half)covers);
                }
                // ── Light in the air: nothing at its edges, and no sheet to an eye that looks along it. ──
                float across = 1.0 - abs(input.uvAt.x * 2.0 - 1.0);
                float ends = smoothstep(0.0, 0.10, input.uvAt.y) * smoothstep(1.0, 0.55, input.uvAt.y);
                float dust = 0.55 + 0.75 * BelowNoise(input.positionWS.xz * 0.5 + input.positionWS.y * 0.22 + BelowDrift(t, 3.0));
                float seen = input.colour.w * across * across * (3.0 - 2.0 * across) * ends * dust * smoothstep(0.02, 0.45, facing) * near;
                // Lost in the haze like all else.
                seen *= exp(-distance * 0.006);
                // One who stands by a beam looks through little of it.
                seen *= 0.12 + 0.88 * smoothstep(3.0, 45.0, distance);
                half3 light = (half3)(input.colour.rgb * seen);
                return half4(light, (half)(seen * 0.12));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
