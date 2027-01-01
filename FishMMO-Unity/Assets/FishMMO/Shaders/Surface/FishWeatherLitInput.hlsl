// Portions Copyright (c) Unity Technologies ApS, adapted from com.unity.render-pipelines.universal (Shaders/LitInput.hlsl).
// Unity Companion License: see Licenses/texts/Unity-Companion-License.txt. Use only with Unity.
// A copy of URP's LitInput.hlsl, with the FishMMO edits marked below. URP offers no hook for this, so
// the file is copied. On a URP upgrade, diff it against
// Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl and re-apply the marked edits.
// URP's pass files (ShadowCasterPass, LitGBufferPass, DepthOnlyPass, LitDepthNormalsPass, LitMetaPass, ObjectMotionVectors,
// Universal2D) read a material through the getters and Sample* functions below and the Shaders/Utils feature helpers this
// file includes, as URP's own LitInput.hlsl provides them.
#ifndef FISHMMO_WEATHER_LIT_INPUT_INCLUDED
#define FISHMMO_WEATHER_LIT_INPUT_INCLUDED

#include "Assets/FishMMO/Shaders/FishDxcDotsCore.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"

// FishMMO edit: _DETAIL, as URP's LitInput.hlsl defined it before its detail helpers moved to Utils/DetailMap.hlsl
// (FishWeatherLitForwardPass.hlsl and FishWorldHlodDepthNormals.hlsl still test it).
#if defined(_DETAIL_MULX2) || defined(_DETAIL_SCALED)
#define _DETAIL
#endif

// ── FishMMO edit: look arrays. The art generator writes each surface family's maps (the structure kit's, the rock
// and ice surfaces', the cave glow's) as three Texture2DArray assets — albedo + emission (sRGB), normals, gloss + occlusion
// (linear) — and its materials name their slices instead of 2D maps (ProceduralArtLookArrays; keyword _FISH_LOOK_ARRAY):
// _FishLookSlices (albedo, normal, gloss, occlusion) and _FishLookEmissionSlice, −1 an empty slot, which reads what URP's
// default texture gives there. Everything else is the material's own, as before. So the props' many materials all reference
// the same few textures, and a GPU-driven family of them draws through ONE material with nothing copied:
// _FISH_LOOK_TABLE (TerrainGpuRenderer.Looks.cs, TerrainLookMath.cs; ForwardLit) reads the member's slices AND scalars from
// the family's table at the row its vertex names (uv3.x, FishWeatherLitForwardPass.hlsl) or, DOTS-instanced, its instance
// (_FishLook, when ≥ 0). FishLookSetup reads the row into statics and the material's own names below then read them, as URP's
// DOTS path does for its per-instance values; _BaseMap's tiling is baked into the family's merged uv0, so it is the identity
// there. Cave rock (its own TEXCOORD3) never takes the table; its empty albedo and normal slots read the material's own 2D maps
// (a cave's inner wall laid over its shell, CaveRockLayers). ──
#if defined(_FISH_LOOK_ARRAY) || defined(_FISH_LOOK_TABLE)
#define FISH_LOOK_ARRAYS 1
// FishMMO edit: an array-backed material's maps are its slices, not its keywords. URP's material validation (the
// LitShader editor both Weather Lit shaders use) sets _NORMALMAP, _METALLICSPECGLOSSMAP and _OCCLUSIONMAP only where a 2D texture
// fills the slot, and ProceduralArtLookArrays.Bind empties those slots: any re-validation dropped the three keywords from 2043 of
// the generated materials, which then ignored their normals and occlusion and drew at _Smoothness (1: the gloss map's scale) —
// every structure and rock a mirror-smooth surface the sky's reflection washed over. So here every map path is on and each slot
// reads its slice, or, where the slot is empty (slice −1), exactly what the material gives without that map (FISH_LOOK_SAMPLE's
// fallbacks below: flat, the material's metallic and smoothness, no occlusion). Set here, before the feature helpers below are
// included: they read the keywords where they are defined (UseNormalMap, UseMetallicSpecGlossMap, UseOcclusionMap).
#ifndef _NORMALMAP
    #define _NORMALMAP 1
#endif
#ifndef _METALLICSPECGLOSSMAP
    #define _METALLICSPECGLOSSMAP 1
#endif
#ifndef _OCCLUSIONMAP
    #define _OCCLUSIONMAP 1
#endif
#endif

// ── FishMMO edit: a model's surface map (_FISH_SURFACE_MAP; ModelSurfaceImporter): its normal, smoothness and occlusion in one
// texture, and its metal in the picture's alpha, so a character binds two textures and no more. A keyword of its own: URP's
// material validation drops _NORMALMAP from a material whose _BumpMap is empty. ──
#if defined(_FISH_SURFACE_MAP) && !defined(FISH_LOOK_ARRAYS)
#define FISH_SURFACE_MAP 1
#ifndef _NORMALMAP
    #define _NORMALMAP 1
#endif
#endif

#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/DetailMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ParallaxMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/MetallicSpecGloss.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/AlphaBlend.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/OcclusionMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ClearCoat.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/Emission.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/ParallaxMapping.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
// FishMMO edit: not Utils/SurfaceType.hlsl, which would redeclare _Surface (see IsSurfaceTypeTransparent below).
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Macros.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.deprecated.hlsl"

// NOTE: Do not ifdef the properties here as SRP batcher can not handle different layouts.
CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
float4 _DetailAlbedoMap_ST;
half4 _BaseColor;
half4 _SpecColor;
half4 _EmissionColor;
half _Cutoff;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _Parallax;
half _OcclusionStrength;
half _ClearCoatMask;
half _ClearCoatSmoothness;
half _DetailAlbedoMapScale;
half _DetailNormalMapScale;
half _Surface;
// ── FishMMO edit: how much weather this surface takes, and how much of it is drawn while the
// day/night cycle fades it in or out. Both live in the material's own buffer, so a material keeps
// working with the SRP batcher; the fade writes _FishVisible per renderer during a fade only.
half _FishWeatherAmount;
half _FishVisible;
// FishMMO edit: 1 on the structure kit's materials: weathered (FishStructureWeathering.hlsl), no ground unfold up the walls.
half _FishStructure;
// FishMMO edit: how much moss this surface grows, 0..1 (FishMoss.hlsl; 0, the default, is none and costs one branch).
// Times the scene's dampness, a global. Set by the art generator on rock, cliff, cave rock and the structure kit.
half _FishMoss;
// FishMMO edit: metres toward the sun this surface's shadow is looked up from (0, the default, is the surface itself).
half _FishShadowLift;
// FishMMO edit: 1 on a character's skin: the colour tints only what the picture's alpha marks as skin (0, the default: all of it).
half _FishSkin;
// FishMMO edit: metres nearer to the camera than it is that this surface's depth is written and tested (0, the default: where
// it is). What is worn over something else pulls more than that does, so that what pokes through it by less stays hidden.
// Only where it faces the camera: the inside of a cape, seen from the front, stays behind the legs.
half _FishLayerPull;
// FishMMO edit: the colour an item is dyed; a is how much of the dye shows (0, the default: not dyed). The picture is recoloured by
// its brightness (FishDyed), so its folds, seams and wear still show.
half4 _FishDye;
// FishMMO edit: cave rock (keyword _FISH_CAVE_ROCK, FishCaveRock.hlsl; set by the cave shaper's CaveRockMaterials): the floor
// grounds' tiling (1/m: silt, gravel, litter, worn way), the walls' stain (a its strength) and crust, the glow crust's colour
// (HDR), the guano's, and x moss in the twilight, y wet gloss, z 1 when the grounds' textures are bound. In every variant so the
// buffer's layout never changes (the SRP batcher); read only with the keyword.
float4 _FishCaveTiles;
half4 _FishCaveStain;
half4 _FishCaveCrust;
half4 _FishCaveGlow;
half4 _FishCaveGuano;
half4 _FishCaveParams;
// FishMMO edit: the tea ring at a cave's water line: x the water's level (world y), y the highest flood over it
// (m), z the top edge's fade (m), w 1 on; and its colour (a strength). w 0 (the default) on every cave rock without one.
float4 _FishCaveFlood;
half4 _FishCaveFloodStain;
// FishMMO edit: the look arrays (_FISH_LOOK_ARRAY, the block below): this material's slices of its arrays — albedo,
// normal, gloss, occlusion, and emission; −1 an empty slot — and its row in a look family's table (_FISH_LOOK_TABLE: the family
// material's default, overridden per DOTS instance; −1 none). In every variant so the buffer's layout never changes.
float4 _FishLookSlices;
float _FishLookEmissionSlice;
float _FishLook;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

// FishMMO edit: the depth of _FishLayerPull. Only z changes, so it covers the same pixels. Every pass drawn from the camera
// that writes or tests depth calls this, or one fails against the other's; the shadow caster does not.
float4 FishLayerPulled(float4 positionCS, float3 positionOS, float3 normalOS)
{
    if (_FishLayerPull > 0.0h)
    {
        float3 toCamera = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(positionOS));
        float pull = _FishLayerPull * saturate(0.5 + 3.0 * dot(TransformObjectToWorldNormal(normalOS), toCamera));
        float4x4 projection = UNITY_MATRIX_P;
        if (projection[3][3] == 0.0)
        {
            // Never past the near plane; what is nearer than that already stays where it is.
            float nearer = min(positionCS.w, max(positionCS.w - pull, _ProjectionParams.y * 1.01));
            if (nearer > 0.0)
            {
                positionCS.z = (projection[2][3] - projection[2][2] * nearer) * (positionCS.w / nearer);
            }
        }
        else
        {
            // Orthographic: z runs evenly from the near plane to the far one.
            float pulled = positionCS.z + projection[2][2] * pull;
            float nearest = projection[2][3] - projection[2][2] * _ProjectionParams.y;
            positionCS.z = projection[2][2] > 0.0 ? max(positionCS.z, min(pulled, nearest)) : min(positionCS.z, max(pulled, nearest));
        }
    }
    return positionCS;
}

// NOTE: Do not ifdef the properties for dots instancing, but ifdef the actual usage.
// Otherwise you might break CPU-side as property constant-buffer offsets change per variant.
// NOTE: Dots instancing is orthogonal to the constant buffer above.
#ifdef UNITY_DOTS_INSTANCING_ENABLED

// FishMMO edit: URP's UNITY_DOTS_INSTANCED_PROP declares each property's override mode as a static const INSIDE the
// metadata cbuffer. FXC drops it; DXC keeps it as a cbuffer member, which Unity's reflection then reports ("DOTS instancing
// metadata constant "_Smoothness_DOTSInstancingOverrideMode" does not match expected format, ignoring"). So the cbuffer
// holds only the metadata uints, and the modes (the same value URP's macro gives: overrides supported) sit after it.
#if defined(SHADER_API_WEBGPU)
// FishMMO edit: WebGPU — no per-instance material overrides, so no metadata cbuffer. A browser stage binds at most
// 12 uniform buffers and this one made the DOTS fragment 13. The only DOTS draws a
// WebGPU build keeps are the indirect twins' BatchRendererGroup batches (ClientShaderBuildProcessor strips every other DOTS
// variant there; the GPU Resident Drawer is off in browser builds), and their batches name no material property
// (TerrainGpuRenderer.Brg.cs SyncDots): every metadata word Unity wrote here was 0, and a 0 word reads the material's value.
// Override-disabled (URP's own UNITY_DOTS_INSTANCED_PROP_OVERRIDE_DISABLED form) reads that same value at compile time.
#define FISH_DOTS_METADATA(type, name) static const uint UNITY_DOTS_INSTANCED_METADATA_NAME(type, name) = 0;
#define FISH_DOTS_OVERRIDE_MODE(name) static const int UNITY_DOTS_INSTANCED_PROP_OVERRIDE_MODE_NAME(name) = kDotsInstancedPropOverrideDisabled;
#define FISH_DOTS_METADATA_START
#define FISH_DOTS_METADATA_END
#else
#define FISH_DOTS_METADATA(type, name) uint UNITY_DOTS_INSTANCED_METADATA_NAME(type, name);
#define FISH_DOTS_OVERRIDE_MODE(name) static const int UNITY_DOTS_INSTANCED_PROP_OVERRIDE_MODE_NAME(name) = kDotsInstancedPropOverrideSupported;
#define FISH_DOTS_METADATA_START UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
#define FISH_DOTS_METADATA_END UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)
#endif
FISH_DOTS_METADATA_START
    FISH_DOTS_METADATA(float4, _BaseColor)
    FISH_DOTS_METADATA(float4, _SpecColor)
    FISH_DOTS_METADATA(float4, _EmissionColor)
    FISH_DOTS_METADATA(float , _Cutoff)
    FISH_DOTS_METADATA(float , _Smoothness)
    FISH_DOTS_METADATA(float , _Metallic)
    FISH_DOTS_METADATA(float , _BumpScale)
    FISH_DOTS_METADATA(float , _Parallax)
    FISH_DOTS_METADATA(float , _OcclusionStrength)
    FISH_DOTS_METADATA(float , _ClearCoatMask)
    FISH_DOTS_METADATA(float , _ClearCoatSmoothness)
    FISH_DOTS_METADATA(float , _DetailAlbedoMapScale)
    FISH_DOTS_METADATA(float , _DetailNormalMapScale)
    FISH_DOTS_METADATA(float , _Surface)
    // FishMMO edit: a look family's row per instance (_FISH_LOOK_TABLE; FishLookSetup below).
    FISH_DOTS_METADATA(float , _FishLook)
FISH_DOTS_METADATA_END
FISH_DOTS_OVERRIDE_MODE(_BaseColor)
FISH_DOTS_OVERRIDE_MODE(_SpecColor)
FISH_DOTS_OVERRIDE_MODE(_EmissionColor)
FISH_DOTS_OVERRIDE_MODE(_Cutoff)
FISH_DOTS_OVERRIDE_MODE(_Smoothness)
FISH_DOTS_OVERRIDE_MODE(_Metallic)
FISH_DOTS_OVERRIDE_MODE(_BumpScale)
FISH_DOTS_OVERRIDE_MODE(_Parallax)
FISH_DOTS_OVERRIDE_MODE(_OcclusionStrength)
FISH_DOTS_OVERRIDE_MODE(_ClearCoatMask)
FISH_DOTS_OVERRIDE_MODE(_ClearCoatSmoothness)
FISH_DOTS_OVERRIDE_MODE(_DetailAlbedoMapScale)
FISH_DOTS_OVERRIDE_MODE(_DetailNormalMapScale)
FISH_DOTS_OVERRIDE_MODE(_Surface)
FISH_DOTS_OVERRIDE_MODE(_FishLook)

// Here, we want to avoid overriding a property like e.g. _BaseColor with something like this:
// #define _BaseColor UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor0)
//
// It would be simpler, but it can cause the compiler to regenerate the property loading code for each use of _BaseColor.
//
// To avoid this, the property loads are cached in some static values at the beginning of the shader.
// The properties such as _BaseColor are then overridden so that it expand directly to the static value like this:
// #define _BaseColor unity_DOTS_Sampled_BaseColor
//
// This simple fix happened to improve GPU performances by ~10% on Meta Quest 2 with URP on some scenes.
static float4 unity_DOTS_Sampled_BaseColor;
static float4 unity_DOTS_Sampled_SpecColor;
static float4 unity_DOTS_Sampled_EmissionColor;
static float  unity_DOTS_Sampled_Cutoff;
static float  unity_DOTS_Sampled_Smoothness;
static float  unity_DOTS_Sampled_Metallic;
static float  unity_DOTS_Sampled_BumpScale;
static float  unity_DOTS_Sampled_Parallax;
static float  unity_DOTS_Sampled_OcclusionStrength;
static float  unity_DOTS_Sampled_ClearCoatMask;
static float  unity_DOTS_Sampled_ClearCoatSmoothness;
static float  unity_DOTS_Sampled_DetailAlbedoMapScale;
static float  unity_DOTS_Sampled_DetailNormalMapScale;
static float  unity_DOTS_Sampled_Surface;

void SetupDOTSLitMaterialPropertyCaches()
{
    unity_DOTS_Sampled_BaseColor            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor);
    unity_DOTS_Sampled_SpecColor            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _SpecColor);
    unity_DOTS_Sampled_EmissionColor        = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _EmissionColor);
    unity_DOTS_Sampled_Cutoff               = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Cutoff);
    unity_DOTS_Sampled_Smoothness           = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Smoothness);
    unity_DOTS_Sampled_Metallic             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Metallic);
    unity_DOTS_Sampled_BumpScale            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _BumpScale);
    unity_DOTS_Sampled_Parallax             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Parallax);
    unity_DOTS_Sampled_OcclusionStrength    = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _OcclusionStrength);
    unity_DOTS_Sampled_ClearCoatMask        = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _ClearCoatMask);
    unity_DOTS_Sampled_ClearCoatSmoothness  = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _ClearCoatSmoothness);
    unity_DOTS_Sampled_DetailAlbedoMapScale = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _DetailAlbedoMapScale);
    unity_DOTS_Sampled_DetailNormalMapScale = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _DetailNormalMapScale);
    unity_DOTS_Sampled_Surface              = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Surface);
}

#undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
#define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSLitMaterialPropertyCaches()

#define _BaseColor              unity_DOTS_Sampled_BaseColor
#define _SpecColor              unity_DOTS_Sampled_SpecColor
#define _EmissionColor          unity_DOTS_Sampled_EmissionColor
#define _Cutoff                 unity_DOTS_Sampled_Cutoff
#define _Smoothness             unity_DOTS_Sampled_Smoothness
#define _Metallic               unity_DOTS_Sampled_Metallic
#define _BumpScale              unity_DOTS_Sampled_BumpScale
#define _Parallax               unity_DOTS_Sampled_Parallax
#define _OcclusionStrength      unity_DOTS_Sampled_OcclusionStrength
#define _ClearCoatMask          unity_DOTS_Sampled_ClearCoatMask
#define _ClearCoatSmoothness    unity_DOTS_Sampled_ClearCoatSmoothness
#define _DetailAlbedoMapScale   unity_DOTS_Sampled_DetailAlbedoMapScale
#define _DetailNormalMapScale   unity_DOTS_Sampled_DetailNormalMapScale
#define _Surface                unity_DOTS_Sampled_Surface

#endif

// FishMMO edit: URP's own passes (LitGBufferPass) ask the surface type with no argument, from Utils/SurfaceType.hlsl, which
// URP's LitInput.hlsl includes and this file, standing in for it, does not: that header would redeclare _Surface, which
// these materials keep as a property (URP's own Lit no longer does). Defining its guard here keeps any later include of it out.
// Answer from the keyword where the pass declares it, otherwise from _Surface.
#ifndef UNIVERSAL_SURFACE_TYPE_TRANSPARENT_INCLUDED
#define UNIVERSAL_SURFACE_TYPE_TRANSPARENT_INCLUDED
inline bool IsSurfaceTypeTransparent()
{
#if defined(_SURFACE_TYPE_TRANSPARENT_KEYWORD_DECLARED)
    return _SURFACE_TYPE_TRANSPARENT;
#else
    return IsSurfaceTypeTransparent(_Surface);
#endif
}

inline bool IsSurfaceTypeOpaque()
{
    return !IsSurfaceTypeTransparent();
}
#endif

#if defined(FISH_LOOK_ARRAYS)
TEXTURE2D_ARRAY(_FishLookColour);   SAMPLER(sampler_FishLookColour);
TEXTURE2D_ARRAY(_FishLookNormal);   SAMPLER(sampler_FishLookNormal);
TEXTURE2D_ARRAY(_FishLookMask);     SAMPLER(sampler_FishLookMask);
// The moss and a cave's grounds borrow a sampler bound in every program of the pass: the base map's is not here (no program of
// this variant reads _BaseMap, and a borrowed sampler_<Texture> binds only where its texture is read). The colour array is
// imported as every generated texture is — Repeat, trilinear, aniso 8 — which is what both want.
#define FISH_MOSS_SAMPLER sampler_FishLookColour
#define FISH_CAVE_SAMPLER sampler_FishLookColour

#if defined(_FISH_LOOK_TABLE) && !defined(_FISH_CAVE_ROCK)
#define FISH_LOOK_TABLE 1
TEXTURE2D(_FishLookTable);

static half4 FishLookBaseColor;
static half4 FishLookSpecColor;
static half4 FishLookEmissionColor;
static half FishLookCutoff;
static half FishLookSmoothness;
static half FishLookMetallic;
static half FishLookBumpScale;
static half FishLookOcclusionStrength;
static half FishLookMoss;
static half FishLookStructure;
static half FishLookWeatherAmount;
// Slices: albedo, normal, gloss, occlusion; and emission.
static float4 FishLookSlices;
static float FishLookEmissionSlice;

// The look's row of the table (TerrainLookMath.WriteRow's columns). Called at the top of the vertex and fragment stages, after
// the instance is set up (UNITY_SETUP_INSTANCE_ID: a DOTS instance's own row is read here).
void FishLookSetup(float vertexLook)
{
    float look = vertexLook;
#if defined(UNITY_DOTS_INSTANCING_ENABLED)
    float instanceLook = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float, _FishLook);
    look = instanceLook >= 0.0 ? instanceLook : vertexLook;
#endif
    int row = (int)(look + 0.5);
    half4 c0 = (half4)LOAD_TEXTURE2D(_FishLookTable, int2(0, row));
    half4 c1 = (half4)LOAD_TEXTURE2D(_FishLookTable, int2(1, row));
    half4 c2 = (half4)LOAD_TEXTURE2D(_FishLookTable, int2(2, row));
    half4 c3 = (half4)LOAD_TEXTURE2D(_FishLookTable, int2(3, row));
    half4 c4 = (half4)LOAD_TEXTURE2D(_FishLookTable, int2(4, row));
    FishLookBaseColor = c0;
    FishLookSpecColor = c1;
    FishLookEmissionColor = half4(c2.rgb, 1.0h);
    FishLookCutoff = c2.a;
    FishLookSmoothness = c3.x;
    FishLookMetallic = c3.y;
    FishLookBumpScale = c3.z;
    FishLookOcclusionStrength = c3.w;
    FishLookMoss = c4.x;
    FishLookStructure = c4.y;
    FishLookWeatherAmount = c4.z;
    FishLookSlices = LOAD_TEXTURE2D(_FishLookTable, int2(5, row));
    FishLookEmissionSlice = LOAD_TEXTURE2D(_FishLookTable, int2(6, row)).x;
}

// The DOTS path #defines some of these names to its own per-instance caches: the table's take their place.
#undef _BaseMap_ST
#undef _BaseColor
#undef _SpecColor
#undef _EmissionColor
#undef _Cutoff
#undef _Smoothness
#undef _Metallic
#undef _BumpScale
#undef _OcclusionStrength
#define _BaseMap_ST             float4(1.0, 1.0, 0.0, 0.0)
#define _BaseColor              FishLookBaseColor
#define _SpecColor              FishLookSpecColor
#define _EmissionColor          FishLookEmissionColor
#define _Cutoff                 FishLookCutoff
#define _Smoothness             FishLookSmoothness
#define _Metallic               FishLookMetallic
#define _BumpScale              FishLookBumpScale
#define _OcclusionStrength      FishLookOcclusionStrength
#define _FishMoss               FishLookMoss
#define _FishStructure          FishLookStructure
#define _FishWeatherAmount      FishLookWeatherAmount
#define FISH_LOOK_SLICES        FishLookSlices
#define FISH_LOOK_EMISSION_SLICE FishLookEmissionSlice
#else
// The material's own slices (uniform across a draw).
#define FISH_LOOK_SLICES        _FishLookSlices
#define FISH_LOOK_EMISSION_SLICE _FishLookEmissionSlice
#endif

// One slot's texel: its slice of the array, or the default where the slot is empty. Always sampled (slice 0 at worst) and then
// chosen, never branched round: in a family a quad can span two looks, and a sample's derivatives must not diverge.
#define FISH_LOOK_SAMPLE(tex, uv, slice, fallback) ((slice) < 0.0 ? (half4)(fallback) : (half4)SAMPLE_TEXTURE2D_ARRAY(tex, sampler##tex, uv, max(slice, 0.0)))
#endif

TEXTURE2D(_BaseMap);            SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);            SAMPLER(sampler_BumpMap);
TEXTURE2D(_EmissionMap);        SAMPLER(sampler_EmissionMap);
TEXTURE2D(_ParallaxMap);        SAMPLER(sampler_ParallaxMap);
TEXTURE2D(_OcclusionMap);       SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_DetailMask);         SAMPLER(sampler_DetailMask);
TEXTURE2D(_DetailAlbedoMap);    SAMPLER(sampler_DetailAlbedoMap);
TEXTURE2D(_DetailNormalMap);    SAMPLER(sampler_DetailNormalMap);
TEXTURE2D(_MetallicGlossMap);   SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_SpecGlossMap);       SAMPLER(sampler_SpecGlossMap);
TEXTURE2D(_ClearCoatMap);       SAMPLER(sampler_ClearCoatMap);
UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(_BaseMap);

// Simple getters for the material properties above. All raw material input (constant buffer
// values, texture samples) is accessed through these; the feature helpers build on them.
half4 GetBaseColor()            { return _BaseColor; }
half4 GetSpecColor()            { return _SpecColor; }
half4 GetEmissionColor()        { return _EmissionColor; }
half GetCutoff()                { return _Cutoff; }
half GetSmoothness()            { return _Smoothness; }
half GetMetallic()              { return _Metallic; }
half GetBumpScale()             { return _BumpScale; }
half GetParallax()              { return _Parallax; }
half GetOcclusionStrength()     { return _OcclusionStrength; }
half GetClearCoatMask()         { return _ClearCoatMask; }
half GetClearCoatSmoothness()   { return _ClearCoatSmoothness; }
half GetDetailAlbedoMapScale()  { return _DetailAlbedoMapScale; }
half GetDetailNormalMapScale()  { return _DetailNormalMapScale; }
float4 GetBaseMapST()           { return _BaseMap_ST; }
float4 GetBaseMapTexelSize()    { return _BaseMap_TexelSize; }
float4 GetDetailAlbedoMapST()   { return _DetailAlbedoMap_ST; }

// FishMMO edit: _BaseMap is the material's own 2D map in every pass (an array-backed material's albedo slice is read by
// InitializeStandardLitSurfaceData, through FishLookAlbedo, as before).
half4 SampleBaseMap(float2 uv)          { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv); }
half4 SampleParallaxMap(float2 uv)      { return SAMPLE_TEXTURE2D(_ParallaxMap, sampler_ParallaxMap, uv); }
half4 SampleDetailMask(float2 uv)       { return SAMPLE_TEXTURE2D(_DetailMask, sampler_DetailMask, uv); }
half4 SampleDetailAlbedoMap(float2 uv)  { return SAMPLE_TEXTURE2D(_DetailAlbedoMap, sampler_DetailAlbedoMap, uv); }
half4 SampleDetailNormalMap(float2 uv)  { return SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, uv); }
half4 SampleClearCoatMap(float2 uv)     { return SAMPLE_TEXTURE2D(_ClearCoatMap, sampler_ClearCoatMap, uv); }

#if defined(FISH_LOOK_ARRAYS)
// FishMMO edit: an array-backed material's maps from its look's slices. An empty slot reads what the material gives without
// that map: URP's default there (white albedo and emission, a flat normal, no occlusion), the material's own metallic (or
// specular colour) at full gloss, so the smoothness is _Smoothness; or, on cave rock, the material's own 2D albedo and
// normal maps (its inner wall, CaveRockLayers). The feature helpers (Utils/NormalMap.hlsl and the rest) take it from there, as
// for a 2D map; the map keywords are on (the look block above).
half4 FishLookAlbedo(float2 uv)
{
#if defined(_FISH_CAVE_ROCK)
    half4 own = SampleBaseMap(uv);
#else
    half4 own = half4(1.0, 1.0, 1.0, 1.0);
#endif
    return FISH_LOOK_SAMPLE(_FishLookColour, uv, FISH_LOOK_SLICES.x, own);
}

half4 SampleBumpMap(float2 uv)
{
    half4 n = (half4)SAMPLE_TEXTURE2D_ARRAY(_FishLookNormal, sampler_FishLookNormal, uv, max(FISH_LOOK_SLICES.y, 0.0));
#if defined(_FISH_CAVE_ROCK)
    return FISH_LOOK_SLICES.y < 0.0 ? (half4)SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv) : n;
#else
    // No normal map in this slot: a texel that unpacks to the flat normal whichever way the platform packs normals.
    return FISH_LOOK_SLICES.y < 0.0 ? half4(0.5h, 0.5h, 1.0h, 1.0h) : n;
#endif
}

half4 SampleEmissionMap(float2 uv)      { return FISH_LOOK_SAMPLE(_FishLookColour, uv, FISH_LOOK_EMISSION_SLICE, half4(1.0, 1.0, 1.0, 1.0)); }
half4 SampleOcclusionMap(float2 uv)     { return FISH_LOOK_SAMPLE(_FishLookMask, uv, FISH_LOOK_SLICES.w, half4(1.0, 1.0, 1.0, 1.0)); }
half4 SampleMetallicGlossMap(float2 uv) { return FISH_LOOK_SAMPLE(_FishLookMask, uv, FISH_LOOK_SLICES.z, half4((half)_Metallic, (half)_Metallic, (half)_Metallic, 1.0)); }
half4 SampleSpecGlossMap(float2 uv)     { return FISH_LOOK_SAMPLE(_FishLookMask, uv, FISH_LOOK_SLICES.z, half4(_SpecColor.rgb, 1.0)); }
#else
#if defined(FISH_SURFACE_MAP)
TEXTURE2D(_FishSurfaceMap);     SAMPLER(sampler_FishSurfaceMap);

// The normal two channels hold, scaled by _BumpScale.
half3 FishSurfaceNormal(half2 packed)
{
    half3 normal;
    normal.xy = (packed * 2.0h - 1.0h) * GetBumpScale();
    normal.z = max(1.0e-4h, sqrt(1.0h - saturate(dot(normal.xy, normal.xy))));
    return normal;
}

// For the passes that ask for a normal map's texel (depth and normals): it unpacks to the surface's normal whichever way the
// platform packs normals.
half4 SampleBumpMap(float2 uv)
{
    half2 packed = SAMPLE_TEXTURE2D(_FishSurfaceMap, sampler_FishSurfaceMap, uv).rg;
#if defined(UNITY_NO_DXT5nm)
    half2 n = packed * 2.0h - 1.0h;
    return half4(packed, sqrt(1.0h - saturate(dot(n, n))) * 0.5h + 0.5h, 1.0h);
#else
    return half4(1.0h, packed.g, 1.0h, packed.r);
#endif
}
#else
half4 SampleBumpMap(float2 uv)          { return SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv); }
#endif
half4 SampleEmissionMap(float2 uv)      { return SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv); }
half4 SampleOcclusionMap(float2 uv)     { return SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv); }
half4 SampleMetallicGlossMap(float2 uv) { return SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv); }
half4 SampleSpecGlossMap(float2 uv)     { return SAMPLE_TEXTURE2D(_SpecGlossMap, sampler_SpecGlossMap, uv); }
#endif

// FishMMO edit: a surface's colour under a dye (_FishDye). Cloth as bright as a middling picture (0.18) becomes the dye's own colour;
// what is darker or lighter than that is a darker or lighter dye, by less than it was, so black leather still takes a colour.
half3 FishDyed(half3 albedo)
{
    if (_FishDye.a <= 0.0h)
        return albedo;
    half shade = sqrt(max(dot(albedo, half3(0.2126h, 0.7152h, 0.0722h)), 0.0h) / 0.18h);
    return lerp(albedo, saturate(_FishDye.rgb * (1.5h * shade / (shade + 0.5h))), _FishDye.a);
}

inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
#if defined(FISH_LOOK_ARRAYS)
    // FishMMO edit: the look's albedo slice.
    half4 albedoAlpha = FishLookAlbedo(uv);
#else
    half4 albedoAlpha = SampleBaseMap(uv);
#endif
    outSurfaceData.alpha = AlphaDiscard(UseSmoothnessTextureAlbedoChannelA() ? GetBaseColor().a : albedoAlpha.a * GetBaseColor().a, GetCutoff());

    half4 specGloss = SampleMetallicSpecGloss(uv, albedoAlpha.a);

    // FishMMO edit: a character's colour is its skin's (_FishSkin).
    outSurfaceData.albedo = albedoAlpha.rgb * lerp(half3(1.0, 1.0, 1.0), GetBaseColor().rgb, lerp(half(1.0), albedoAlpha.a, _FishSkin));
    outSurfaceData.albedo = FishDyed(outSurfaceData.albedo);
    if (UseAlphaModulate())
        outSurfaceData.albedo = ApplyAlphaModulate(outSurfaceData.albedo, outSurfaceData.alpha);

    if (IsSpecularSetup())
    {
        outSurfaceData.metallic = half(1.0);
        outSurfaceData.specular = specGloss.rgb;
    }
    else
    {
        outSurfaceData.metallic = specGloss.r;
        outSurfaceData.specular = half3(0.0, 0.0, 0.0);
    }

    outSurfaceData.smoothness = specGloss.a;
#if defined(FISH_SURFACE_MAP)
    // FishMMO edit: a model's surface. The picture's alpha is where its metal is, or a character's skin, which is none.
    half4 fishSurface = SAMPLE_TEXTURE2D(_FishSurfaceMap, sampler_FishSurfaceMap, uv);
    outSurfaceData.metallic = _FishSkin > 0.5h ? 0.0h : albedoAlpha.a * GetMetallic();
    outSurfaceData.smoothness = fishSurface.b;
    outSurfaceData.normalTS = FishSurfaceNormal(fishSurface.rg);
    outSurfaceData.occlusion = LerpWhiteTo(fishSurface.a, GetOcclusionStrength());
#else
    outSurfaceData.normalTS = SampleNormal(uv);
    outSurfaceData.occlusion = SampleOcclusion(uv);
#endif
    outSurfaceData.emission = SampleEmission(uv);

    half2 clearCoatMaskSmoothness = SampleClearCoat(uv);
    outSurfaceData.clearCoatMask       = clearCoatMaskSmoothness.r;
    outSurfaceData.clearCoatSmoothness = clearCoatMaskSmoothness.g;

    if (UseDetailMap())
    {
        half detailMask = SampleDetailMask(uv).a;
        float2 detailUv = uv * GetDetailAlbedoMapST().xy + GetDetailAlbedoMapST().zw;
        outSurfaceData.albedo = ApplyDetailAlbedo(detailUv, outSurfaceData.albedo, detailMask);
        outSurfaceData.normalTS = ApplyDetailNormal(detailUv, outSurfaceData.normalTS, detailMask);
    }
}

#endif // UNIVERSAL_INPUT_SURFACE_PBR_INCLUDED
