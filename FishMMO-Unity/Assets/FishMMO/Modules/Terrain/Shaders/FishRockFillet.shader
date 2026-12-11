// Portions Copyright (c) Unity Technologies ApS, adapted from com.unity.render-pipelines.universal (Shaders/Lit.shader).
// Unity Companion License: see Licenses/texts/Unity-Companion-License.txt. Use only with Unity.
// The rock seam fillets (RockFillets, FishMMO.Client/World/Terrain; built by FishRockFillets.compute): the smooth surfaces
// that fill the seams where rocks meet, drawn with Graphics.RenderPrimitivesIndirect, one call per rock look. Each look's
// material is a runtime copy of that rock's own material (Material.CopyPropertiesFromMaterial), so the property names are
// FishMMO/Weather Lit's and the material buffer is its (FishWeatherLitInput.hlsl). The pass code is in
// FishRockFilletPass.hlsl. Opaque; casts and receives shadows; a depth and a depth-normals pass for URP's prepasses.
Shader "FishMMO/Rock Fillet"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HideInInspector] _FishWeatherAmount("Weather on this surface", Range(0.0, 1.0)) = 1.0
        [HideInInspector] _FishVisible("Visible", Range(0.0, 1.0)) = 1.0
        _FishMoss("Moss on this surface", Range(0.0, 1.0)) = 0.0
        // FishMMO edit: a rock whose maps are look array slices (ProceduralArtLookArrays; FishRockFilletPass.hlsl).
        [HideInInspector][NoScaleOffset] _FishLookColour("Look albedo and emission", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] _FishLookNormal("Look normals", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] _FishLookMask("Look gloss and occlusion", 2DArray) = "" {}
        [HideInInspector] _FishLookSlices("Look slices (albedo, normal, gloss, occlusion)", Vector) = (-1, -1, -1, -1)
        [HideInInspector] _FishFilletMaps("Maps in use (metallic-gloss, occlusion, normal)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _FishContactOn("Contact blend", Float) = 1.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 4.5
            #pragma vertex FishFilletForwardVertex
            #pragma fragment FishFilletForwardFragment
            // The look's maps as array slices or as 2D maps (RockFillets; FishRockFilletPass.hlsl's FISH_FILLET_MAP).
            #pragma multi_compile_local_fragment _ _FISH_FILLET_LOOK_ARRAY

            // As FishMMO/Weather Lit's forward pass, less the lightmaps, probe volumes and debug views a GPU-built surface
            // never has.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShadowVariants.hlsl"
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include_with_pragmas "Assets/FishMMO/Shaders/FishLightCookieVariants.hlsl"
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            // At WebGPU's 32 texture parameters with every feature on (33 before): the trail map left out (FishWeather.hlsl).
            #define FISH_NO_TRAILS
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishSurface.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishGroundColour.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishRockContact.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishGroundLighting.hlsl"
            // The fine ground map through the core's inline sampler, as the rock's forward pass reads it.
            #define FISH_GROUND_MAP_SAMPLER sampler_LinearClamp
            #include "Assets/FishMMO/Shaders/Surface/FishGroundMap.hlsl"
            // The look-array variant reads no base map, so sampler_BaseMap, which the moss borrows, is not bound there (Unity
            // refuses a sampler whose texture no program reads): the moss borrows the colour array's instead, imported Repeat,
            // trilinear, aniso 8 as every generated map is. Declared here, before the moss; FishRockFilletPass.hlsl skips it.
            #if defined(_FISH_FILLET_LOOK_ARRAY)
            TEXTURE2D_ARRAY(_FishLookColour);   SAMPLER(sampler_FishLookColour);
            #define FISH_FILLET_COLOUR_ARRAY_DECLARED 1
            #define FISH_MOSS_SAMPLER sampler_FishLookColour
            #endif
            #include "Assets/FishMMO/Shaders/Surface/FishMoss.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishGroundContactLit.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishIndoor.hlsl"
            // FishWeatherLitForwardPass.hlsl's share of the sky's ambient a room's inside loses.
            #define FISH_INDOOR_DIM 0.65h
            #define FISH_FILLET_PASS_FORWARD
            #include "Assets/FishMMO/Modules/Terrain/Shaders/FishRockFilletPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 4.5
            #pragma vertex FishFilletShadowVertex
            #pragma fragment FishFilletShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishSurface.hlsl"
            #define FISH_FILLET_PASS_SHADOW
            #include "Assets/FishMMO/Modules/Terrain/Shaders/FishRockFilletPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 4.5
            #pragma vertex FishFilletDepthVertex
            #pragma fragment FishFilletDepthFragment

            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishSurface.hlsl"
            #define FISH_FILLET_PASS_DEPTH
            #include "Assets/FishMMO/Modules/Terrain/Shaders/FishRockFilletPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 4.5
            #pragma vertex FishFilletDepthVertex
            #pragma fragment FishFilletDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishSurface.hlsl"
            #define FISH_FILLET_PASS_DEPTHNORMALS
            #include "Assets/FishMMO/Modules/Terrain/Shaders/FishRockFilletPass.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
