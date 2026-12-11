// Portions Copyright (c) Unity Technologies ApS, adapted from com.unity.render-pipelines.universal (Shaders/Lit.shader).
// Unity Companion License: see Licenses/texts/Unity-Companion-License.txt. Use only with Unity.
// Grass, leaves, bark and tree billboards for the generated biome art. Alpha-clipped, optionally
// two-sided, GPU instanced (terrain detail prototypes need that), and weather-aware through the
// client's shader globals only: wind bends it, snow buries and whitens it, rain darkens it, and the
// season and drought tint it. See FishVegetationPasses.hlsl for what each global is and who sets it.
// Every pass dithers the same way — LOD cross-fades (LOD_FADE_CROSSFADE) and the distance fade —
// so a plant's shadow and depth disappear with it.
//
// Per-instance LOD fade (FishLodFade.hlsl): `_FishLodFade`, an instanced float in its own instancing
// buffer (FishLodFadeProps, INSTANCING_ON variants only — UnityPerMaterial and the SRP Batcher are
// untouched). Set by TerrainTreeInstancing (FishMMO.Client/World/Terrain) as a MaterialPropertyBlock
// float array, one entry per RenderMeshInstanced instance. 0 = fully drawn (default; every other
// draw); +f = fading in, draws share f; -f = fading out, draws exactly the complement of +f. The two
// levels of a transition get +f and -f. Read in ForwardLit, ShadowCaster, DepthOnly and DepthNormals,
// independent of LOD_FADE_CROSSFADE / unity_LODFade, which LODGroup renderers keep using.
//
// FishMMO/Vegetation Indirect (FishVegetationIndirect.shader) is this shader for GPU-driven draws:
// same Properties, same passes, same FishVegetationPasses.hlsl, plus procedural instancing. Keep the
// two in step — IndirectShaderTests compares them.
Shader "FishMMO/Vegetation"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (A cutout)", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha cutoff", Range(0.0, 1.0)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha clip", Float) = 1.0
        // A uniform, not a keyword: bark with a normal map and deadwood without one are then one shader variant, so they share
        // one pipeline and one SRP batch (VegNormal branches on it per draw).
        [Toggle] _UseNormalMap("Normal map", Float) = 0.0
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal scale", Float) = 1.0
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.2
        _Translucency("Translucency (light through leaves)", Range(0.0, 2.0)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0.0
        [Toggle] _BackfaceFlip("Flip normal on back faces (flat parts; off for bent-normal cards)", Float) = 0.0
        // Off only where a depth-prime draw has already laid this material's depth (TerrainGpuRenderer, Vegetation Prime):
        // the lit pass then writes none, so a leaf hidden behind another fails the depth test before it is shaded.
        [HideInInspector] _VegZWrite("Lit pass writes depth", Float) = 1.0

        [Header(Wind)]
        _WindSway("Sway (m at sway weight 1, full wind)", Range(0.0, 2.0)) = 0.4
        _WindFlutter("Flutter (m)", Range(0.0, 0.2)) = 0.03
        _WindFrequency("Frequency", Range(0.1, 4.0)) = 1.2
        [Toggle] _Aquatic("Under the sea (sways with the surge instead of the wind, kept under the surface)", Float) = 0.0
        [Toggle] _Clinging("Clings or hangs, not rooted where it stands (vines): no ground colour, no contact band", Float) = 0.0

        [Header(Season)]
        _HealthyColor("Healthy tint", Color) = (0.9, 0.95, 0.9, 1)
        _DryColor("Dry tint", Color) = (0.75, 0.7, 0.55, 1)
        _TintSpread("Tint spread between neighbours", Range(0.0, 1.0)) = 0.35
        [Toggle] _Deciduous("Deciduous (turns in autumn, bare in winter)", Float) = 0.0
        [Toggle] _Evergreen("Evergreen (a tree or shrub that keeps its leaves green through the winter)", Float) = 0.0
        [HDR] _AutumnColor("Autumn multiplier", Color) = (1.6, 0.8, 0.3, 1)

        [Header(Weather)]
        _SnowBury("Sinks into deep snow", Range(0.0, 1.0)) = 0.0
        _FishWeatherAmount("Weather on this surface", Range(0.0, 1.0)) = 1.0
        // Moss grown on this surface (FishMoss.hlsl, scaled by the scene's dampness): the deadwood's bark and wood; 0 on every living plant.
        _FishMoss("Moss on this surface", Range(0.0, 1.0)) = 0.0

        [Header(Distance and ground)]
        [Enum(None, 0, Detail, 1, Tree, 2)] _DistanceFade("Distance fade (detail: before its patch is culled; tree: before the tree distance)", Float) = 0.0
        [Toggle] _FacingCamera("Turn to face the camera (tree billboards)", Float) = 0.0
        _GroundSink("Ground sink: x min, y max metres (each instance draws between them)", Vector) = (0, 0, 0, 0)
        _TintPatchMetres("Healthy/dry patch size (m, 0 = plant by plant)", Float) = 12

        [Header(Variation (each plant from its own hash))]
        _VaryLean("Lean (most degrees, about the root)", Range(0.0, 20.0)) = 0
        _VaryTwist("Twist (most degrees, at 10 m up)", Range(0.0, 90.0)) = 0
        _VaryCrown("Crown width (share either way, growing with height)", Range(0.0, 0.6)) = 0
        _VaryHeight("Height (share either way)", Range(0.0, 0.4)) = 0
        _VaryGirth("Trunk girth (share either way, more on the taller)", Range(0.0, 0.5)) = 0.22
        _VaryPartSwing("Each limb's swing about its foot (degrees either way)", Range(0.0, 60.0)) = 0
        _VaryPartDroop("Each limb's droop or rise (degrees either way)", Range(0.0, 40.0)) = 0
        _VaryPartLength("Each limb's length (share either way)", Range(0.0, 0.5)) = 0
        _VaryFullness("Fullness: x the fewest of the spare limbs kept, y the fewest leaves kept (0..1)", Vector) = (0, 0, 0, 0)
        _VaryColour("Colour: x brightness, y hue and saturation, z each leaf card, w bark (shares either way)", Vector) = (0, 0, 0, 0)
        // A bush's draw takes its look's colours, never its size (cover is the same for everyone): what _FishFloraOn 2 says on a
        // RenderMeshIndirect draw, which a BatchRendererGroup draw's per-batch constant cannot (DetailScatterRenderer.Brg.cs).
        [HideInInspector] _FishFloraColoursOnly("Flora look: colours only (a bush)", Float) = 0
        // A vegetation family's table (FishVegetationPasses.hlsl FISH_VEG_TABLE; set on the runtime family material only).
        [HideInInspector][NoScaleOffset] _FishVegTable("Vegetation family table", 2D) = "black" {}
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite [_VegZWrite]
            // Soft leaf edges where the target is multisampled (FishVegetationPasses.hlsl, VegForwardFragment).
            AlphaToMask On

            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma target 3.0
            #pragma vertex VegVertex
            #pragma fragment VegForwardFragment

            #pragma shader_feature_local _ALPHATEST_ON
            // A vegetation family's material (DetailScatterRenderer families; FishVegetationPasses.hlsl FISH_VEG_TABLE): the kinds' scalars from its table.
            #pragma shader_feature_local _FISH_VEG_TABLE

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShadowVariants.hlsl"
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Assets/FishMMO/Shaders/FishLightCookieVariants.hlsl"
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #define FISH_VEG_PASS_FORWARD
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishVegetationPasses.hlsl"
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
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma target 3.0
            #pragma vertex VegDepthVertex
            #pragma fragment VegDepthFragment

            #pragma shader_feature_local _ALPHATEST_ON
            // A vegetation family's material (DetailScatterRenderer families; FishVegetationPasses.hlsl FISH_VEG_TABLE): the kinds' scalars from its table.
            #pragma shader_feature_local _FISH_VEG_TABLE
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #define FISH_VEG_PASS_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishVegetationPasses.hlsl"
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
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma target 3.0
            #pragma vertex VegDepthVertex
            #pragma fragment VegDepthFragment

            #pragma shader_feature_local _ALPHATEST_ON
            // A vegetation family's material (DetailScatterRenderer families; FishVegetationPasses.hlsl FISH_VEG_TABLE): the kinds' scalars from its table.
            #pragma shader_feature_local _FISH_VEG_TABLE
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            #define FISH_VEG_PASS_DEPTH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishVegetationPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma target 3.0
            #pragma vertex VegVertex
            #pragma fragment VegDepthNormalsFragment

            #pragma shader_feature_local _ALPHATEST_ON
            // A vegetation family's material (DetailScatterRenderer families; FishVegetationPasses.hlsl FISH_VEG_TABLE): the kinds' scalars from its table.
            #pragma shader_feature_local _FISH_VEG_TABLE
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #define FISH_VEG_PASS_DEPTHNORMALS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishVegetationPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
