// The inside of a dungeon: stone, wood, ice, rock and furniture lit for every pixel by the dungeon's own fires
// (FishDungeonField.hlsl, from DungeonLightField.cs), so it looks the same on a quality that draws no lights. The textures
// are look array slices, named by the material exactly as FishMMO/Weather Lit names them, so a scene's arrays are cut down
// for these materials as for any other (SceneLookArrayBaker); with _DUNGEON_INK the vertices name them, and all of a kit's
// surfaces are one draw. Pass code and the vertex contract are in FishDungeonLit.hlsl.
Shader "FishMMO/Dungeon Lit"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Tiling (the look's, per metre)", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 1.0
        _BumpScale("Normal strength", Float) = 1.0
        _OcclusionStrength("Occlusion strength", Range(0.0, 1.0)) = 1.0
        [HDR] _EmissionColor("Glow", Color) = (0,0,0,1)
        _DungeonSky("Sky and sun where they reach", Range(0.0, 3.0)) = 1.0
        _DungeonContact("Shade in corners and at the foot of walls", Range(0.0, 1.0)) = 1.0
        _DungeonSnow("Snow where the sky is open", Range(0.0, 1.0)) = 0.0
        _DungeonWet("Wet", Range(0.0, 1.0)) = 0.0
        _DungeonPulse("Glow heaves (lava)", Range(0.0, 1.0)) = 0.0
        [Toggle] _WorldUv("Texture by the place in the world (baked rock)", Float) = 0.0
        [Toggle(_DUNGEON_INK)] _DungeonInk("Look from the vertices (joined kits)", Float) = 0.0
        [HideInInspector][NoScaleOffset] _FishLookColour("Look albedo and emission", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] _FishLookNormal("Look normals", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] _FishLookMask("Look gloss and occlusion", 2DArray) = "" {}
        [HideInInspector] _FishLookSlices("Look slices (albedo, normal, gloss, occlusion)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _FishLookEmissionSlice("Look emission slice", Float) = -1
        [HideInInspector] _DungeonTiling("Tiling", Vector) = (0.4, 0.4, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex DungeonVertex
            #pragma fragment DungeonForwardFragment
            // Always on: named so that everything that looks for look array materials finds these.
            #pragma shader_feature_local _FISH_LOOK_ARRAY
            #pragma shader_feature_local _DUNGEON_INK
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShadowVariants.hlsl"
            #include_with_pragmas "Assets/FishMMO/Shaders/FishLightCookieVariants.hlsl"
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #define FISH_DUNGEON_PASS_FORWARD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FishDungeonLit.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex DungeonDepthVertex
            #pragma fragment DungeonDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #define FISH_DUNGEON_PASS_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "FishDungeonLit.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex DungeonDepthVertex
            #pragma fragment DungeonDepthFragment

            #define FISH_DUNGEON_PASS_DEPTH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FishDungeonLit.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex DungeonDepthVertex
            #pragma fragment DungeonDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #define FISH_DUNGEON_PASS_DEPTHNORMALS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "FishDungeonLit.hlsl"
            ENDHLSL
        }
    }

    // What floats in the air is found through this shader, so that whatever ships a dungeon ships its air (DungeonLighting).
    Dependency "DungeonAir" = "FishMMO/Dungeon Air"
    // So is the water of a flooded one (DungeonFlood).
    Dependency "StillWater" = "FishMMO/Water/Still"
    // And what lies at the bottom of a great area (DungeonDepths).
    Dependency "DungeonBelow" = "FishMMO/Dungeon Below"
    Dependency "DungeonBelowMist" = "FishMMO/Dungeon Below Mist"
    Dependency "DungeonWonder" = "FishMMO/Dungeon Wonder"
    Dependency "DungeonVeil" = "FishMMO/Dungeon Veil"

    FallBack Off
}
