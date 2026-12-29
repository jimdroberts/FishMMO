// The view of an eye under still water (StillWaterDrawer.cs): everything fades into the water's colour with the water between.
// A full-screen triangle, as the sea's own pass is (FishWaterVolume.shader), but for water of any height and with no waves to
// focus the sun. Needs the depth texture: a quality without one gets a plain tint.
Shader "FishMMO/Water/Still Inside"
{
    Properties
    {
        _StillColour("Colour", Color) = (0.05, 0.28, 0.36, 1)
        _StillSee("Metres seen through it", Float) = 22
        _StillLevel("Height of the surface", Float) = 0
    }

    SubShader
    {
        // After the surface, so that is dimmed too.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-89" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "StillWaterInside"
            Tags { "LightMode" = "UniversalForward" }
            Blend One SrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex InsideVertex
            #pragma fragment InsideFragment
            #pragma multi_compile_fragment _ _WATER_DEPTH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _StillColour;
                float _StillSee;
                float _StillLevel;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 way : TEXCOORD0;
            };

            Varyings InsideVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = float4(input.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1.0);
                // The way out through this corner of the picture; from the matrix the frame is drawn with, so it is never upside down.
                float4 far = mul(UNITY_MATRIX_I_VP, float4(input.positionOS.xy, UNITY_RAW_FAR_CLIP_VALUE * 0.5 + 0.25, 1.0));
                output.way = far.xyz / far.w - _WorldSpaceCameraPos;
                return output;
            }

            half4 InsideFragment(Varyings input) : SV_Target
            {
                float3 way = normalize(input.way);
                // Out of the water, looking up, there is only air.
                float path = way.y > 1e-4 ? max(0.0, _StillLevel - _WorldSpaceCameraPos.y) / way.y : 1e5;
                #if defined(_WATER_DEPTH)
                    float depth = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                    path = min(path, depth / max(1e-3, dot(way, -UNITY_MATRIX_V[2].xyz)));
                #else
                    path = min(path, _StillSee * 0.6);
                #endif
                half kept = (half)exp(-path / max(1.0, _StillSee));
                float deep = max(0.0, _StillLevel - _WorldSpaceCameraPos.y);
                // The light comes from above and is lost on its way down; looking down is darker than looking up.
                half3 light = (FishTrilight(half3(0.0, 1.0, 0.0)) + _MainLightColor.rgb * (saturate(_MainLightPosition.y) * 0.6h))
                    * (half)exp(-deep / max(1.0, _StillSee * 1.5)) * (0.75h + 0.35h * (half)way.y);
                return half4(_StillColour.rgb * light * (1.0h - kept), kept);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
