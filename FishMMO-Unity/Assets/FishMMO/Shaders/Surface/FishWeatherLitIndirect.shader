// Portions Copyright (c) Unity Technologies ApS, adapted from com.unity.render-pipelines.universal (Shaders/Lit.shader).
// Unity Companion License: see Licenses/texts/Unity-Companion-License.txt. Use only with Unity.
// FishMMO/Weather Lit for GPU-driven draws: the terrain's trees, boulders, formations and ice drawn by
// TerrainTreeInstancing (FishMMO.Client/World/Terrain) with Graphics.RenderMeshIndirect, culled on the
// GPU. Each instance's transform and LOD fade come from compute-written buffers through a procedural
// setup (FishIndirectSetup, FishIndirectInstancing.hlsl — the buffer contract is in that file).
//
// Why a second shader rather than a keyword on the first: `instancing_options procedural:` changes
// what the instanced variant IS — its matrices come from the setup, not from Unity's instancing
// arrays — so the original would stop working for everything Unity draws instanced itself
// (DrawMeshInstanced, LODGroups, the SRP Batcher's neighbours). Kept apart, FishMMO/Weather Lit is
// byte-for-byte what it was, and the renderer clones a material and swaps in this shader.
//
// So the clone keeps every value, the Properties block is IDENTICAL to FishWeatherLit.shader's, and
// every pass is the same pass: the same pragmas, the same render state, the same pass files
// (FishWeatherLitInput.hlsl, FishWeatherLitForwardPass.hlsl, URP's stock passes and
// FishWeatherLitFadeWrappers.hlsl). The only differences: each instanced pass adds
// `#pragma instancing_options procedural:FishIndirectSetup` and includes FishIndirectInstancing.hlsl
// right after the input file (before any pass code, so FishLodFade reads the indirect fade).
// UnityPerMaterial is untouched; _FishVisibleBase is a per-draw $Globals uniform. Meta and
// Universal2D are not instanced and are copied unchanged. IndirectShaderTests compares the two
// shaders pass by pass, so edit both together.
//
// Players draw it through TerrainGpuRenderer's BatchRendererGroup (the DOTS_INSTANCING_ON variants). The procedural
// variants are kept for the editor's RenderMeshIndirect path (the perf probes' baseline) and, in players, for the
// ShadowCaster pass only: the cached static shadows draw it procedurally (ClientShaderBuildProcessor strips the rest).
// So only ShadowCaster declares FISH_INDIRECT_FIRST_INSTANCE, the keyword the procedural setup alone reads.
//
Shader "FishMMO/Weather Lit Indirect"
{
    Properties
    {
        // Specular vs Metallic workflow
        _WorkflowMode("WorkflowMode", Float) = 1.0

        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)

        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.15
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}

        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}

        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0

        // Both are set from code — URP's Lit inspector, which this shader keeps so that assigning a
        // map still sets its keyword, draws a fixed set of properties and would not show them.
        // Weather Tools → "Toggle weather on selected materials" flips the first one.
        [HideInInspector] _FishWeatherAmount("Weather on this surface", Range(0.0, 1.0)) = 1.0
        [HideInInspector] _FishVisible("Visible (day/night dissolve)", Range(0.0, 1.0)) = 1.0
        // FishMMO edit: 1 on the structure kit's materials (weathered walls, FishStructureWeathering.hlsl); 0 rocks and props.
        [Toggle] _FishStructure("Structure (weathered, no ground unfold)", Float) = 0.0
        // FishMMO edit: moss on this surface (FishMoss.hlsl), times the scene's dampness; 0 none. Set by the art generator.
        _FishMoss("Moss on this surface", Range(0.0, 1.0)) = 0.0
        // FishMMO edit: metres toward the sun its shadow is looked up from, so a large creature is not shaded by its own coarse,
        // crawling shadow (FishWeatherLitForwardPass.hlsl; the plain shader only). 0 is the surface itself.
        [HideInInspector] _FishShadowLift("Sun shadow looked up from (metres toward the sun)", Range(0.0, 8.0)) = 0.0
        // FishMMO edit: 1 on a character's skin: the colour tints only what the picture's alpha marks as skin, so eyes and
        // cloth painted on the same picture keep theirs.
        [HideInInspector] _FishSkin("Colour tints only the skin (the picture's alpha)", Float) = 0.0
        [HideInInspector] _FishLayerPull("Depth drawn nearer to the camera by (metres), for what is worn over something else", Range(0.0, 0.2)) = 0.0
        // FishMMO edit: the colour an item is dyed (a its strength, 0 not dyed). Set from code, per worn piece (DyedGear).
        [HideInInspector] _FishDye("Dye (a strength)", Color) = (1, 1, 1, 0)
        // FishMMO edit: a model's surface (_FISH_SURFACE_MAP; ModelSurfaceImporter makes it from the model's picture): normal x and
        // y, smoothness, occlusion. Where there is metal is the picture's own alpha, times _Metallic (none on skin).
        [HideInInspector][NoScaleOffset] _FishSurfaceMap("Surface (normal, smoothness, occlusion)", 2D) = "linearGrey" {}
        // FishMMO edit: cave rock (keyword _FISH_CAVE_ROCK, FishCaveRock.hlsl): the habitat's floor grounds and wall looks.
        // Set by the cave shaper (CaveRockMaterials) on its clones of the shell rock's material; unused elsewhere.
        [HideInInspector] _FishCaveSiltMap("Cave silt", 2D) = "grey" {}
        [HideInInspector][Normal] _FishCaveSiltNormal("Cave silt normal", 2D) = "bump" {}
        [HideInInspector] _FishCaveGravelMap("Cave gravel", 2D) = "grey" {}
        [HideInInspector][Normal] _FishCaveGravelNormal("Cave gravel normal", 2D) = "bump" {}
        [HideInInspector] _FishCaveOrganicMap("Cave litter", 2D) = "grey" {}
        [HideInInspector] _FishCaveTroddenMap("Cave worn way", 2D) = "grey" {}
        [HideInInspector] _FishCaveTiles("Cave grounds per metre", Vector) = (0.4, 0.4, 0.4, 0.4)
        [HideInInspector] _FishCaveStain("Cave stain (a strength)", Color) = (0.62, 0.42, 0.24, 0.7)
        [HideInInspector] _FishCaveCrust("Cave flowstone crust", Color) = (0.9, 0.86, 0.77, 1)
        [HideInInspector][HDR] _FishCaveGlow("Cave glow crust", Color) = (0.7, 2.2, 1.6, 1)
        [HideInInspector] _FishCaveGuano("Cave guano", Color) = (0.52, 0.46, 0.36, 1)
        [HideInInspector] _FishCaveParams("Cave moss, wet gloss, grounds bound", Vector) = (1, 1, 0, 0)
        [HideInInspector] _FishCaveFlood("Cave tea ring: water level, rise, edge, on", Vector) = (0, 0, 0.05, 0)
        [HideInInspector] _FishCaveFloodStain("Cave tea ring colour (a strength)", Color) = (0.35, 0.23, 0.1, 0)

        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}

        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}

        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}

        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}

        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}

        // SRP batching compatibility for Clear Coat (Not used in Lit)
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0

        // Blending state
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
        [HideInInspector] _XRMotionVectorsPass("_XRMotionVectorsPass", Float) = 1.0

        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        // Editmode props
        _QueueOffset("Queue offset", Float) = 0.0

        // ObsoleteProperties
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
        [HideInInspector] _Glossiness("Smoothness", Float) = 0.0
        [HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0

        [HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}

        // FishMMO edit: look arrays (_FISH_LOOK_ARRAY, FishWeatherLitInput.hlsl). The art generator writes a surface
        // family's maps as Texture2DArray assets (ProceduralArtLookArrays) and its materials name their slices here instead of 2D
        // maps (−1: the slot is empty); a GPU-driven look family's material (_FISH_LOOK_TABLE, TerrainGpuRenderer.Looks.cs) reads
        // its members' slices and scalars from the table instead, at the row its vertex (or, DOTS-instanced, its instance) names.
        [HideInInspector][NoScaleOffset] _FishLookColour("Look albedo and emission", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] _FishLookNormal("Look normals", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] _FishLookMask("Look gloss and occlusion", 2DArray) = "" {}
        [HideInInspector] _FishLookSlices("Look slices (albedo, normal, gloss, occlusion)", Vector) = (-1, -1, -1, -1)
        [HideInInspector] _FishLookEmissionSlice("Look emission slice", Float) = -1
        [HideInInspector] _FishLook("Look row (family table)", Float) = -1
        [HideInInspector][NoScaleOffset] _FishLookTable("Look table", 2D) = "black" {}
    }

    SubShader
    {
        // Universal Pipeline tag is required. If Universal render pipeline is not set in the graphics settings
        // this Subshader will fail. One can add a subshader below or fallback to Standard built-in to make this
        // material work with both Universal Render Pipeline and Builtin Unity Pipeline
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        // ------------------------------------------------------------------
        //  Forward pass. Shades all light in a single pass. GI + emission + Fog
        Pass
        {
            // Lightmode matches the ShaderPassName set in UniversalRenderPipeline.cs. SRPDefaultUnlit and passes with
            // no LightMode tag are also rendered by Universal Render Pipeline
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForward"
            }

            // -------------------------------------
            // Render State Commands
            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            // First: the per-draw matrices the procedural setup writes, as statics DXC lets it write (FishIndirectPerDraw.hlsl).
            #include "Assets/FishMMO/Shaders/FishIndirectPerDraw.hlsl"
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local _NORMALMAP
            // FishMMO edit: a model's surface map, set on the material by its importer.
            #pragma shader_feature_local _FISH_SURFACE_MAP
            #pragma shader_feature_local _PARALLAXMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _ALPHAPREMULTIPLY_ON _ALPHAMODULATE_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma shader_feature_local_fragment _SPECULAR_SETUP
            // FishMMO edit: a cave's rock dressed by its habitat (FishCaveRock.hlsl; the plain shader's cave rock materials only).
            #pragma shader_feature_local _FISH_CAVE_ROCK
            // FishMMO edit: the generated surface families' maps from their look arrays, at the material's own slices
            // (_FISH_LOOK_ARRAY, ProceduralArtLookArrays); and a GPU-driven look family's draws (_FISH_LOOK_TABLE,
            // TerrainGpuRenderer.Looks.cs): slices and scalars from the family's table, the look per vertex (uv3.x) or per DOTS
            // instance (_FishLook). The table is ForwardLit's only: a family is opaque and unclipped, so its depth, shadow and
            // motion passes sample nothing. Both shaders declare both (IndirectShaderTests); only the twin's family clones enable the table.
            #pragma shader_feature_local _FISH_LOOK_ARRAY
            #pragma shader_feature_local _FISH_LOOK_TABLE

            // -------------------------------------
            // Universal Pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShadowVariants.hlsl"
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #include_with_pragmas "Assets/FishMMO/Shaders/FishLightCookieVariants.hlsl"
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"


            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:FishIndirectSetup
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/FishIndirectInstancing.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags
            {
                "LightMode" = "ShadowCaster"
            }

            // -------------------------------------
            // Render State Commands
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            // First: the per-draw matrices the procedural setup writes, as statics DXC lets it write (FishIndirectPerDraw.hlsl).
            #include "Assets/FishMMO/Shaders/FishIndirectPerDraw.hlsl"
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex FishShadowPassVertex
            #pragma fragment FishShadowPassFragment

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma multi_compile _ FISH_INDIRECT_FIRST_INSTANCE
            #pragma instancing_options procedural:FishIndirectSetup
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // -------------------------------------
            // Universal Pipeline keywords

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            // This is used during shadow map generation to differentiate between directional and punctual light shadows, as they use different formulas to apply Normal Bias
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            // -------------------------------------
            // Includes
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/FishIndirectInstancing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            // FishMMO edit: the per-instance LOD fade, ahead of URP's own fragment (FishWeatherLitFadeWrappers.hlsl).
            #define FISH_LIT_WRAP_SHADOW
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitFadeWrappers.hlsl"
            ENDHLSL
        }

        Pass
        {
            // Lightmode matches the ShaderPassName set in UniversalRenderPipeline.cs. SRPDefaultUnlit and passes with
            // no LightMode tag are also rendered by Universal Render Pipeline
            Name "GBuffer"
            Tags
            {
                "LightMode" = "UniversalGBuffer"
            }

            // -------------------------------------
            // Render State Commands
            ZWrite[_ZWrite]
            ZTest LEqual
            Cull[_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            // First: the per-draw matrices the procedural setup writes, as statics DXC lets it write (FishIndirectPerDraw.hlsl).
            #include "Assets/FishMMO/Shaders/FishIndirectPerDraw.hlsl"
            #pragma target 4.5

            // Deferred Rendering Path does not support the OpenGL-based graphics API:
            // Desktop OpenGL, OpenGL ES 3.0, WebGL 2.0.
            #pragma exclude_renderers gles3 glcore

            // -------------------------------------
            // Shader Stages
            #pragma vertex FishLitGBufferPassVertex
            #pragma fragment FishLitGBufferPassFragment

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _FISH_SURFACE_MAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            //#pragma shader_feature_local_fragment _ALPHAPREMULTIPLY_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local _PARALLAXMAP
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED

            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma shader_feature_local_fragment _SPECULAR_SETUP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            // FishMMO edit: the material's maps from its look arrays (FishWeatherLitInput.hlsl).
            #pragma shader_feature_local_fragment _FISH_LOOK_ARRAY

            // -------------------------------------
            // Universal Pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            //#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            //#pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShadowVariants.hlsl"
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _RENDER_PASS_ENABLED
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:FishIndirectSetup
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // -------------------------------------
            // Includes
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/FishIndirectInstancing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitGBufferPass.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutputFormat.hlsl"
            // FishMMO edit: the per-instance LOD fade, ahead of URP's own fragment (FishWeatherLitFadeWrappers.hlsl).
            #define FISH_LIT_WRAP_GBUFFER
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitFadeWrappers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags
            {
                "LightMode" = "DepthOnly"
            }

            // -------------------------------------
            // Render State Commands
            ZWrite On
            ColorMask R
            Cull[_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            // First: the per-draw matrices the procedural setup writes, as statics DXC lets it write (FishIndirectPerDraw.hlsl).
            #include "Assets/FishMMO/Shaders/FishIndirectPerDraw.hlsl"
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex FishDepthOnlyVertex
            #pragma fragment FishDepthOnlyFragment

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:FishIndirectSetup
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // -------------------------------------
            // Includes
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/FishIndirectInstancing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            // FishMMO edit: the per-instance LOD fade, ahead of URP's own fragment (FishWeatherLitFadeWrappers.hlsl).
            #define FISH_LIT_WRAP_DEPTH
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitFadeWrappers.hlsl"
            ENDHLSL
        }

        // This pass is used when drawing to a _CameraNormalsTexture texture
        Pass
        {
            Name "DepthNormals"
            Tags
            {
                "LightMode" = "DepthNormals"
            }

            // -------------------------------------
            // Render State Commands
            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            // First: the per-draw matrices the procedural setup writes, as statics DXC lets it write (FishIndirectPerDraw.hlsl).
            #include "Assets/FishMMO/Shaders/FishIndirectPerDraw.hlsl"
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex FishDepthNormalsVertex
            #pragma fragment FishDepthNormalsFragment

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _FISH_SURFACE_MAP
            #pragma shader_feature_local _PARALLAXMAP
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local _ALPHATEST_ON
            // FishMMO edit: the material's normal map from its look array (FishWeatherLitInput.hlsl).
            #pragma shader_feature_local_fragment _FISH_LOOK_ARRAY
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            // -------------------------------------
            // Universal Pipeline keywords
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:FishIndirectSetup
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // -------------------------------------
            // Includes
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/FishIndirectInstancing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            // FishMMO edit: the per-instance LOD fade, ahead of URP's own fragment (FishWeatherLitFadeWrappers.hlsl).
            #define FISH_LIT_WRAP_DEPTHNORMALS
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitFadeWrappers.hlsl"
            ENDHLSL
        }

        // This pass it not used during regular rendering, only for lightmap baking.
        Pass
        {
            Name "Meta"
            Tags
            {
                "LightMode" = "Meta"
            }

            // -------------------------------------
            // Render State Commands
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex UniversalVertexMeta
            #pragma fragment UniversalFragmentMetaLit

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local_fragment _SPECULAR_SETUP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local_fragment _SPECGLOSSMAP
            // FishMMO edit: the material's maps from its look arrays (FishWeatherLitInput.hlsl).
            #pragma shader_feature_local_fragment _FISH_LOOK_ARRAY
            #pragma shader_feature EDITOR_VISUALIZATION

            // -------------------------------------
            // Includes
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"

            ENDHLSL
        }

        Pass
        {
            Name "Universal2D"
            Tags
            {
                "LightMode" = "Universal2D"
            }

            // -------------------------------------
            // Render State Commands
            Blend[_SrcBlend][_DstBlend]
            ZWrite[_ZWrite]
            Cull[_Cull]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex vert
            #pragma fragment frag

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ALPHAPREMULTIPLY_ON

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            // -------------------------------------
            // Includes
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/Universal2D.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG

            HLSLPROGRAM
            #pragma use_dxc vulkan
            // First: the per-draw matrices the procedural setup writes, as statics DXC lets it write (FishIndirectPerDraw.hlsl).
            #include "Assets/FishMMO/Shaders/FishIndirectPerDraw.hlsl"
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local_vertex _ADD_PRECOMPUTED_VELOCITY

            // FishMMO edit: URP's ObjectMotionVectors.hlsl names its own entry points, so it is
            // included plainly (Unity ignores the pragma lines of a plain include) and its pragmas
            // are repeated here with the fragment swapped for the LOD-fade wrapper below.
            #pragma target 3.5
            #pragma vertex FishMotionVectorsVertex
            #pragma fragment FishMotionVectorsFragment
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:FishIndirectSetup
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"

            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/FishIndirectInstancing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            // FishMMO edit: the per-instance LOD fade, ahead of URP's own fragment (FishWeatherLitFadeWrappers.hlsl).
            #define FISH_LIT_WRAP_MOTIONVECTORS
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitFadeWrappers.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "XRMotionVectors"
            Tags { "LightMode" = "XRMotionVectors" }
            ColorMask RGBA

            // Stencil write for obj motion pixels
            Stencil
            {
                WriteMask 1
                Ref 1
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma use_dxc vulkan
            // First: the per-draw matrices the procedural setup writes, as statics DXC lets it write (FishIndirectPerDraw.hlsl).
            #include "Assets/FishMMO/Shaders/FishIndirectPerDraw.hlsl"
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local_vertex _ADD_PRECOMPUTED_VELOCITY
            #define APPLICATION_SPACE_WARP_MOTION 1

            // FishMMO edit: URP's ObjectMotionVectors.hlsl names its own entry points, so it is
            // included plainly (Unity ignores the pragma lines of a plain include) and its pragmas
            // are repeated here with the fragment swapped for the LOD-fade wrapper below.
            #pragma target 3.5
            #pragma vertex FishMotionVectorsVertex
            #pragma fragment FishMotionVectorsFragment
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:FishIndirectSetup
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"

            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitInput.hlsl"
            #include "Assets/FishMMO/Shaders/FishIndirectInstancing.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            // FishMMO edit: the per-instance LOD fade, ahead of URP's own fragment (FishWeatherLitFadeWrappers.hlsl).
            #define FISH_LIT_WRAP_MOTIONVECTORS
            #include "Assets/FishMMO/Shaders/Surface/FishWeatherLitFadeWrappers.hlsl"
            ENDHLSL
        }
    }

    CustomEditor "UnityEditor.Rendering.Universal.ShaderGUI.LitShader"
    CustomEditorForRenderPipeline "UnityEditor.Rendering.Universal.ShaderGUI.LitShader" "UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
