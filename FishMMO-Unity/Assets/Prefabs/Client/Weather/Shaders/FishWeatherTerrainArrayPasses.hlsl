// Portions Copyright (c) Unity Technologies ApS, adapted from com.unity.render-pipelines.universal (Shaders/Terrain/TerrainLitPasses.hlsl).
// Unity Companion License: see Licenses/texts/Unity-Companion-License.txt. Use only with Unity.
// Passes for FishMMO/Weather Terrain Array. The lighting, GI, shadow, depth and selection code is URP's
// TerrainLitPasses.hlsl as FishWeatherTerrainPasses.hlsl carries it; what differs is where the surface comes
// from — FishSampleArraySurface (FishWeatherTerrainArrayInput.hlsl) instead of four splat textures — and that
// the splat coordinates are world-space, so there are no per-layer interpolators.
//
// FishMMO/Backdrop Ground compiles these same passes with FISH_TERRAIN_BACKDROP defined: a plain mesh rather
// than a terrain, and FishBackdropSurface for its ground (FISH_GROUND_SURFACE).
//
// FishMMO/Weather Terrain Array GPU compiles them with FISH_TERRAIN_GPU defined: the client's own heightmap draw
// (TerrainHeightmapSystem), every tile of a scene in one indirect draw of geomorphed patches. The same pixel shader; the
// vertices come from FishTerrainGpuInstancing (world space: the draw has no object transform, so none is applied), and the
// drawn tile travels to the pixel, which makes its numbers and slices the current ones before anything reads them.
//
// On a URP upgrade, diff the lighting half of this file against
// Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl.
#ifndef FISHMMO_WEATHER_TERRAIN_ARRAY_PASSES_INCLUDED
#define FISHMMO_WEATHER_TERRAIN_ARRAY_PASSES_INCLUDED

#include "Assets/FishMMO/Shaders/Surface/FishSurface.hlsl"
// FishMMO edit: the snow lift thins to nothing at a hole's edge, where a cave's or a canyon wall's rock is the ground.
#include "FishTerrainSnowHoles.hlsl"
// FishMMO edit: the moss a waterfall's spray grows on this ground (FishMoss.hlsl FishFallMoss), the same textured moss as
// the rock's. The spray's alone: the ground has no moss material of its own. Its textures are read with the layers'
// own sampler (repeat, trilinear, anisotropic), bound wherever the albedo array is read: no sampler state of its own.
#define FISH_MOSS_FALL_ONLY
#define FISH_MOSS_SAMPLER sampler_FishAlbedoArray
#include "Assets/FishMMO/Shaders/Surface/FishMoss.hlsl"

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
// FishMMO edit: the ground reflects the sky on the true curve, not URP's (FishGroundLighting.hlsl).
#include "Assets/FishMMO/Shaders/Surface/FishGroundLighting.hlsl"
#if !defined(FISH_TERRAIN_BACKDROP)
// FishMMO edit: the burn mosaic's ground (burnt veld, flame line, brimstone's blue fire; FishBurn.hlsl).
#include "FishBurn.hlsl"
// FishMMO edit: a ground layer's glow (crust seams on the shared clock, or the world's heat; FishGroundGlow.hlsl).
#include "FishGroundGlow.hlsl"
#endif

// Every layer may carry a normal map, so the tangent frame is always interpolated (TerrainLit only does when
// the material's _NORMALMAP keyword says some layer has one). Per-pixel normals replace it when instanced, and always in
// the client's heightmap draw (its normal maps are read per pixel as the instanced tiles' are).
#if defined(ENABLE_TERRAIN_PERPIXEL_NORMAL) || defined(FISH_TERRAIN_GPU)
#define FISH_TERRAIN_TANGENT_FRAME 0
#else
#define FISH_TERRAIN_TANGENT_FRAME 1
#endif

// Object space to world. The client's heightmap draw places its vertices in the world itself: identity there.
#if defined(FISH_TERRAIN_GPU)
#define FISH_TERRAIN_VERTEX_INSTANCE uint fishInstance : SV_InstanceID;
#define FISH_TERRAIN_TILE_VARYING nointerpolation uint fishTile : TEXCOORD11;
float3 FishTerrainObjectToWorld(float3 positionOS) { return positionOS; }
float3 FishTerrainObjectToWorldNormal(float3 normalOS) { return normalize(normalOS); }
float3 FishTerrainWorldToObjectDir(float3 directionWS) { return directionWS; }
float4 FishTerrainObjectToHClip(float3 positionOS) { return TransformWorldToHClip(positionOS); }
VertexPositionInputs FishTerrainPositionInputs(float3 positionOS)
{
    // URP's GetVertexPositionInputs with the object transform left out.
    VertexPositionInputs input;
    input.positionWS = positionOS;
    input.positionVS = TransformWorldToView(input.positionWS);
    input.positionCS = TransformWorldToHClip(input.positionWS);
    float4 ndc = input.positionCS * 0.5f;
    input.positionNDC.xy = float2(ndc.x, ndc.y * _ProjectionParams.x) + ndc.w;
    input.positionNDC.zw = input.positionCS.zw;
    return input;
}
VertexNormalInputs FishTerrainNormalInputs(float3 normalOS, float4 tangentOS)
{
    // URP's GetVertexNormalInputs with the object transform left out (no negative scale either).
    VertexNormalInputs tbn;
    tbn.normalWS = normalize(normalOS);
    tbn.tangentWS = normalize(tangentOS.xyz);
    tbn.bitangentWS = cross(tbn.normalWS, tbn.tangentWS) * tangentOS.w;
    return tbn;
}
#else
#define FISH_TERRAIN_VERTEX_INSTANCE UNITY_VERTEX_INPUT_INSTANCE_ID
#define FISH_TERRAIN_TILE_VARYING
float3 FishTerrainObjectToWorld(float3 positionOS) { return TransformObjectToWorld(positionOS); }
float3 FishTerrainObjectToWorldNormal(float3 normalOS) { return TransformObjectToWorldNormal(normalOS); }
float3 FishTerrainWorldToObjectDir(float3 directionWS) { return TransformWorldToObjectDir(directionWS); }
float4 FishTerrainObjectToHClip(float3 positionOS) { return TransformObjectToHClip(positionOS); }
VertexPositionInputs FishTerrainPositionInputs(float3 positionOS) { return GetVertexPositionInputs(positionOS); }
VertexNormalInputs FishTerrainNormalInputs(float3 normalOS, float4 tangentOS) { return GetVertexNormalInputs(normalOS, tangentOS); }
#endif

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 texcoord : TEXCOORD0;
    FISH_TERRAIN_VERTEX_INSTANCE
};

struct Varyings
{
    float4 uvMainAndLM              : TEXCOORD0; // xy: control, zw: lightmap

    #if FISH_TERRAIN_TANGENT_FRAME
        half4 normal                    : TEXCOORD3;    // xyz: normal, w: viewDir.x
        half4 tangent                   : TEXCOORD4;    // xyz: tangent, w: viewDir.y
        half4 bitangent                 : TEXCOORD5;    // xyz: bitangent, w: viewDir.z
    #else
        half3 normal                    : TEXCOORD3;
        half3 vertexSH                  : TEXCOORD4; // SH
    #endif

    #ifdef _ADDITIONAL_LIGHTS_VERTEX
        half4 fogFactorAndVertexLight   : TEXCOORD6; // x: fogFactor, yzw: vertex light
    #else
        half  fogFactor                 : TEXCOORD6;
    #endif

    float3 positionWS               : TEXCOORD7;

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        float4 shadowCoord              : TEXCOORD8;
    #endif

#if defined(DYNAMICLIGHTMAP_ON)
    float2 dynamicLightmapUV        : TEXCOORD9;
#endif

#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion           : TEXCOORD10;
#endif

    float4 clipPos                  : SV_POSITION;
    FISH_TERRAIN_TILE_VARYING
    UNITY_VERTEX_OUTPUT_STEREO
};

/// The world normal at a pixel from the interpolated frame (or the instanced normal map) and a tangent-space one.
half3 FishTerrainNormalWS(Varyings IN, half3 normalTS)
{
    #if FISH_TERRAIN_TANGENT_FRAME
        return TransformTangentToWorld(normalTS, half3x3(-IN.tangent.xyz, IN.bitangent.xyz, IN.normal.xyz));
    #elif defined(FISH_TERRAIN_GPU)
        half3 normalWS = FishTerrainGpuNormalAt(IN.uvMainAndLM.xy);
        half3 tangentWS = cross(half3(0.0h, 0.0h, 1.0h), normalWS);
        return TransformTangentToWorld(normalTS, half3x3(-tangentWS, cross(normalWS, tangentWS), normalWS));
    #else
        float2 sampleCoords = (IN.uvMainAndLM.xy / _TerrainHeightmapRecipSize.zw + 0.5f) * _TerrainHeightmapRecipSize.xy;
        half3 normalWS = TransformObjectToWorldNormal(normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, sampleCoords).rgb * 2 - 1));
        half3 tangentWS = cross(GetObjectToWorldMatrix()._13_23_33, normalWS);
        return TransformTangentToWorld(normalTS, half3x3(-tangentWS, cross(normalWS, tangentWS), normalWS));
    #endif
}

void InitializeInputData(Varyings IN, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;

    inputData.positionWS = IN.positionWS;
    inputData.positionCS = IN.clipPos;

    #if FISH_TERRAIN_TANGENT_FRAME
        half3 viewDirWS = half3(IN.normal.w, IN.tangent.w, IN.bitangent.w);
        inputData.tangentToWorld = half3x3(-IN.tangent.xyz, IN.bitangent.xyz, IN.normal.xyz);
        half3 SH = 0;
    #else
        half3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
        half3 SH = IN.vertexSH;
    #endif
    inputData.normalWS = FishTerrainNormalWS(IN, normalTS);

    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
    inputData.viewDirectionWS = viewDirWS;

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        inputData.shadowCoord = IN.shadowCoord;
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
    #else
        inputData.shadowCoord = float4(0, 0, 0, 0);
    #endif

    #ifdef _ADDITIONAL_LIGHTS_VERTEX
        inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactorAndVertexLight.x);
        inputData.vertexLighting = IN.fogFactorAndVertexLight.yzw;
    #else
        inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
    #endif

    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.clipPos);

    #if defined(DEBUG_DISPLAY)
    #if defined(DYNAMICLIGHTMAP_ON)
    inputData.dynamicLightmapUV = IN.dynamicLightmapUV;
    #endif
    #if defined(LIGHTMAP_ON)
    inputData.staticLightmapUV = IN.uvMainAndLM.zw;
    #else
    inputData.vertexSH = SH;
    #endif
    #if defined(USE_APV_PROBE_OCCLUSION)
    inputData.probeOcclusion = IN.probeOcclusion;
    #endif
    // No mip-streaming data for the arrays; flag the surface as terrain as TerrainLit does.
    inputData.streamInfo = TERRAIN_STREAM_INFO;
    #endif
}

void InitializeBakedGIData(Varyings IN, inout InputData inputData)
{
    #if FISH_TERRAIN_TANGENT_FRAME
    half3 SH = 0;
    #else
    half3 SH = IN.vertexSH;
    #endif

#if defined(_SCREEN_SPACE_IRRADIANCE)
    // URP 17.6 (Unity 6.6) gave SAMPLE_GI's screen-space form a normal (the ambient probe for transparents).
    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, inputData.positionCS.xy, inputData.normalWS);
#elif defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(IN.uvMainAndLM.zw, IN.dynamicLightmapUV, SH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(IN.uvMainAndLM.zw);
#elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(SH,
        GetAbsolutePositionWS(inputData.positionWS),
        inputData.normalWS,
        inputData.viewDirectionWS,
        inputData.positionCS.xy,
        IN.probeOcclusion,
        inputData.shadowMask);
#else
    inputData.bakedGI = SAMPLE_GI(IN.uvMainAndLM.zw, SH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(IN.uvMainAndLM.zw);
#endif
}

void SplatmapFinalColor(inout half4 color, half fogCoord)
{
    color.rgb *= color.a;
    #ifndef TERRAIN_GBUFFER
        color.rgb = MixFog(color.rgb, fogCoord);
    #endif
}

/// Snow lifts the ground it lies on — its blanket, the deep snow past it, less where it is trodden
/// (FishSnowLiftMetres) — the same lift FishWeatherTerrain applies, so the two terrain shaders agree about
/// where the snow's surface is — and none at a hole's edge (FishSnowHoleFade), so it comes down onto the rock there.
void FishSnowLift(inout float4 positionOS, float3 normalOS, float2 uv)
{
    // FishMMO edit: off unless the quality tier asks for it (_FishSnowDepth is 0 below High), and only
    // where the sky can reach.
    if (_FishSnowDepth > 0.0 && _FishWeatherTier.x > 0.0 && FishSnowAnywhere())
    {
        float3 snowWorld = FishTerrainObjectToWorld(positionOS.xyz);
        float3 snowNormal = FishTerrainObjectToWorldNormal(normalOS);
        float lift = FishSnowLiftMetres(snowWorld, snowNormal, _FishSnowDepth);
        UNITY_BRANCH
        if (lift > 0.0)
        {
            lift *= FishSnowHoleFade(uv);
        }
        positionOS.xyz += FishTerrainWorldToObjectDir(float3(0, 1, 0)) * lift;
    }
}

///////////////////////////////////////////////////////////////////////////////
//                  Vertex and Fragment functions                            //
///////////////////////////////////////////////////////////////////////////////

Varyings SplatmapVert(Attributes v)
{
    Varyings o = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
#if defined(FISH_TERRAIN_GPU)
    o.fishTile = FishTerrainGpuInstancing(v.positionOS, v.normalOS, v.texcoord, v.fishInstance);
#else
    TerrainInstancing(v.positionOS, v.normalOS, v.texcoord);
#endif
    FishSnowLift(v.positionOS, v.normalOS, v.texcoord);

    VertexPositionInputs Attributes = FishTerrainPositionInputs(v.positionOS.xyz);

    o.uvMainAndLM.xy = v.texcoord;
    o.uvMainAndLM.zw = v.texcoord * unity_LightmapST.xy + unity_LightmapST.zw;

#if defined(DYNAMICLIGHTMAP_ON)
    o.dynamicLightmapUV = v.texcoord * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif

    #if FISH_TERRAIN_TANGENT_FRAME
        half3 viewDirWS = GetWorldSpaceNormalizeViewDir(Attributes.positionWS);
        float4 vertexTangent = float4(cross(float3(0, 0, 1), v.normalOS), 1.0);
        VertexNormalInputs normalInput = FishTerrainNormalInputs(v.normalOS, vertexTangent);

        o.normal = half4(normalInput.normalWS, viewDirWS.x);
        o.tangent = half4(normalInput.tangentWS, viewDirWS.y);
        o.bitangent = half4(normalInput.bitangentWS, viewDirWS.z);
    #else
        o.normal = FishTerrainObjectToWorldNormal(v.normalOS);
        OUTPUT_SH4(Attributes.positionWS, o.normal.xyz, GetWorldSpaceNormalizeViewDir(Attributes.positionWS), o.vertexSH, o.probeOcclusion);
    #endif

    half fogFactor = 0;
    #if !defined(_FOG_FRAGMENT)
        fogFactor = ComputeFogFactor(Attributes.positionCS.z);
    #endif

    #ifdef _ADDITIONAL_LIGHTS_VERTEX
        o.fogFactorAndVertexLight.x = fogFactor;
        o.fogFactorAndVertexLight.yzw = VertexLighting(Attributes.positionWS, o.normal.xyz);
    #else
        o.fogFactor = fogFactor;
    #endif

    o.positionWS = Attributes.positionWS;
    o.clipPos = Attributes.positionCS;

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        o.shadowCoord = GetShadowCoord(Attributes);
    #endif

    return o;
}

#ifdef TERRAIN_GBUFFER
GBufferFragOutput SplatmapFragment(Varyings IN)
#else
void SplatmapFragment(
    Varyings IN
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
    )
#endif
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
#if defined(FISH_TERRAIN_GPU)
    FishTerrainGpuSelectTile(IN.fishTile);
#endif
#ifdef _ALPHATEST_ON
    ClipHoles(IN.uvMainAndLM.xy);
#endif

    FishArraySurface ground = FISH_GROUND_SURFACE(IN.uvMainAndLM.xy, IN.positionWS, FishTerrainNormalWS(IN, half3(0.0h, 0.0h, 1.0h)));
    half3 albedo = ground.albedo;
    half metallic = ground.metallic;
    half smoothness = ground.smoothness;
    half occlusion = ground.occlusion;
    half alpha = 1.0h;

    InputData inputData;
    InitializeInputData(IN, ground.normalTS, inputData);

    // FishMMO edit: the grass standing on this ground shades it as it shades its own roots (GrassSwardMap). Before the
    // weather, so snow lying over the grass is not darkened by it.
    half sward = FishSwardShade(inputData.positionWS);
    albedo *= sward;
    smoothness *= sward;

    // FishMMO edit: the burn mosaic (FishBurn.hlsl, BurnMosaicTable): the burnt-veld tint and its ash rings, the
    // flame line and embers, the brimstone's blue fire; never on a way (the paths' own wear). Off: nothing changes.
    float3 burnEmission = float3(0.0, 0.0, 0.0);
#if !defined(FISH_TERRAIN_BACKDROP)
    [branch] if (_FishBurnInfo.x > 0.5)
    {
        float burnTrodden, burnFlattened;
        FishPathWearAt(inputData.positionWS.xz, burnTrodden, burnFlattened);
        burnEmission = FishBurnGround(inputData.positionWS, inputData.normalWS, burnTrodden, albedo, smoothness);
    }
    // FishMMO edit: a glowing ground layer's light (FishGroundGlow.hlsl, GroundGlowTable), added with the burn's
    // after lighting in both passes; less on a way's trodden ground and on steep faces. Off: nothing changes.
    [branch] if (_FishGroundGlowInfo.x > 0.5)
    {
        float glowTrodden, glowFlattened;
        FishPathWearAt(inputData.positionWS.xz, glowTrodden, glowFlattened);
        burnEmission += FishGroundGlow(IN.uvMainAndLM.xy, inputData.positionWS, inputData.normalWS, glowTrodden);
    }
#endif

    // FishMMO edit: the weather on this ground.
    if (_FishWeatherAmount > 0.0)
    {
#if !defined(FISH_TERRAIN_BACKDROP)
        // Round a waterfall, the moss its spray grows (FishMoss.hlsl), ahead of the weather as on the rock, so the
        // spray's wet darkens it. The backdrop's far ring holds no falls and reads no albedo array.
        FishFallMoss(inputData.positionWS, inputData.normalWS, ddx(inputData.positionWS), ddy(inputData.positionWS),
            albedo, inputData.normalWS, smoothness, metallic, occlusion);
#endif
        half3 weathered = inputData.normalWS;
        FishWeatherSurface(inputData.positionWS, albedo, weathered, smoothness, metallic, occlusion);
        FishTrailSurface(inputData.positionWS, inputData.viewDirectionWS, albedo, weathered, smoothness);
        inputData.normalWS = normalize(lerp(inputData.normalWS, weathered, _FishWeatherAmount));
    }

#if defined(_DBUFFER)
    half3 specular = half3(0.0h, 0.0h, 0.0h);
    ApplyDecal(IN.clipPos,
        albedo,
        specular,
        inputData.normalWS,
        metallic,
        occlusion,
        smoothness);
#endif

    InitializeBakedGIData(IN, inputData);

#ifdef TERRAIN_GBUFFER

    BRDFData brdfData;
    InitializeBRDFData(albedo, metallic, /* specular */ half3(0.0h, 0.0h, 0.0h), smoothness, alpha, brdfData);

    // Baked lighting.
    half4 color;
    Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI, inputData.shadowMask);
    color.rgb = FishGlobalIllumination(brdfData, inputData.bakedGI, occlusion, inputData.positionWS,
                                   inputData.normalWS, inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV);
    color.rgb += burnEmission;
    color.a = alpha;
    SplatmapFinalColor(color, inputData.fogCoord);

    return PackGBuffersBRDFData(brdfData, inputData, smoothness, color.rgb, occlusion);
#else

    half4 color = FishFragmentPBR(inputData, albedo, metallic, smoothness, occlusion, alpha);
    color.rgb += (half3)burnEmission;

    SplatmapFinalColor(color, inputData.fogCoord);

    outColor = half4(color.rgb, 1.0h);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
#endif
}

// ── Shadow and depth ────────────────────────────────────────────────────

// Shadow Casting Light geometric parameters, set by URP's ShadowUtils.SetupShadowCasterConstantBuffer.
float3 _LightDirection;
float3 _LightPosition;

#if defined(FISH_TERRAIN_GPU)
// The heightmap draw has one set of bounds round the scene, so URP puts it in every cascade: each patch is culled per
// cascade here, as the GPU-driven casters are (FishCasterCulling.hlsl).
#include "Assets/FishMMO/Shaders/FishCasterCulling.hlsl"
#endif

struct AttributesLean
{
    float4 position     : POSITION;
    float3 normalOS       : NORMAL;
    float2 texcoord     : TEXCOORD0;
    FISH_TERRAIN_VERTEX_INSTANCE
};

struct VaryingsLean
{
    float4 clipPos      : SV_POSITION;
    float2 texcoord     : TEXCOORD0;
    FISH_TERRAIN_TILE_VARYING
    UNITY_VERTEX_OUTPUT_STEREO
};

VaryingsLean ShadowPassVertex(AttributesLean v)
{
    VaryingsLean o = (VaryingsLean)0;
    UNITY_SETUP_INSTANCE_ID(v);
#if defined(FISH_TERRAIN_GPU)
    o.fishTile = FishTerrainGpuBeginPatch(v.fishInstance);
    if (FishCasterCulledAt(fishTerrainPatchSphere.xyz, fishTerrainPatchSphere.w))
    {
        // Every vertex of the patch says the same, before any of its own work: its triangles fall wholly outside the map.
        o.clipPos = float4(2.0, 2.0, 2.0, 1.0);
        return o;
    }
    FishTerrainGpuPlace(v.position, v.normalOS, v.texcoord);
#else
    TerrainInstancing(v.position, v.normalOS, v.texcoord);
#endif
    // Lifted like the lit pass, so the snow's surface casts the shadow it receives.
    FishSnowLift(v.position, v.normalOS, v.texcoord);

    float3 positionWS = FishTerrainObjectToWorld(v.position.xyz);
    float3 normalWS = FishTerrainObjectToWorldNormal(v.normalOS);

#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif

    float4 clipPos = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));

#if UNITY_REVERSED_Z
    clipPos.z = min(clipPos.z, UNITY_NEAR_CLIP_VALUE);
#else
    clipPos.z = max(clipPos.z, UNITY_NEAR_CLIP_VALUE);
#endif

    o.clipPos = clipPos;
    o.texcoord = v.texcoord;
    return o;
}

half4 ShadowPassFragment(VaryingsLean IN) : SV_TARGET
{
#if defined(FISH_TERRAIN_GPU)
    FishTerrainGpuSelectTile(IN.fishTile);
#endif
#ifdef _ALPHATEST_ON
    ClipHoles(IN.texcoord);
#endif
    return 0;
}

VaryingsLean DepthOnlyVertex(AttributesLean v)
{
    VaryingsLean o = (VaryingsLean)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
#if defined(FISH_TERRAIN_GPU)
    o.fishTile = FishTerrainGpuInstancing(v.position, v.normalOS, v.texcoord, v.fishInstance);
#else
    TerrainInstancing(v.position, v.normalOS, v.texcoord);
#endif
    // The depth prepass must agree with the lit pass to the bit, or the lifted snow fails the depth test
    // against its own prepass and the ground flickers.
    FishSnowLift(v.position, v.normalOS, v.texcoord);
    o.clipPos = FishTerrainObjectToHClip(v.position.xyz);
    o.texcoord = v.texcoord;
    return o;
}

half4 DepthOnlyFragment(VaryingsLean IN) : SV_TARGET
{
#if defined(FISH_TERRAIN_GPU)
    FishTerrainGpuSelectTile(IN.fishTile);
#endif
#ifdef _ALPHATEST_ON
    ClipHoles(IN.texcoord);
#endif
#ifdef SCENESELECTIONPASS
    // We use depth prepass for scene selection in the editor, this code allow to output the outline correctly
    return half4(_ObjectId, _PassValue, 1.0, 1.0);
#endif
    return IN.clipPos.z;
}

// ── Depth normals ───────────────────────────────────────────────────────

struct VaryingsDepthNormal
{
    float4 uvMainAndLM              : TEXCOORD0; // xy: control
    #if FISH_TERRAIN_TANGENT_FRAME
        half4 normal                   : TEXCOORD3;
        half4 tangent                  : TEXCOORD4;
        half4 bitangent                : TEXCOORD5;
    #else
        half3 normal                   : TEXCOORD3;
    #endif
    float3 positionWS               : TEXCOORD7;
    float4 clipPos                  : SV_POSITION;
    FISH_TERRAIN_TILE_VARYING
    UNITY_VERTEX_OUTPUT_STEREO
};

VaryingsDepthNormal DepthNormalOnlyVertex(Attributes v)
{
    VaryingsDepthNormal o = (VaryingsDepthNormal)0;

    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
#if defined(FISH_TERRAIN_GPU)
    o.fishTile = FishTerrainGpuInstancing(v.positionOS, v.normalOS, v.texcoord, v.fishInstance);
#else
    TerrainInstancing(v.positionOS, v.normalOS, v.texcoord);
#endif
    FishSnowLift(v.positionOS, v.normalOS, v.texcoord);

    const VertexPositionInputs attributes = FishTerrainPositionInputs(v.positionOS.xyz);

    o.uvMainAndLM.xy = v.texcoord;
    o.uvMainAndLM.zw = 0;

    #if FISH_TERRAIN_TANGENT_FRAME
        float4 vertexTangent = float4(cross(float3(0, 0, 1), v.normalOS), 1.0);
        VertexNormalInputs normalInput = FishTerrainNormalInputs(v.normalOS, vertexTangent);
        o.normal = half4(normalInput.normalWS, 0);
        o.tangent = half4(normalInput.tangentWS, 0);
        o.bitangent = half4(normalInput.bitangentWS, 0);
    #else
        o.normal = FishTerrainObjectToWorldNormal(v.normalOS);
    #endif

    o.positionWS = attributes.positionWS;
    o.clipPos = attributes.positionCS;
    return o;
}

void DepthNormalOnlyFragment(
    VaryingsDepthNormal IN
    , out half4 outNormalWS : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
    )
{
    #if defined(FISH_TERRAIN_GPU)
        FishTerrainGpuSelectTile(IN.fishTile);
    #endif
    #ifdef _ALPHATEST_ON
        ClipHoles(IN.uvMainAndLM.xy);
    #endif

    #if FISH_TERRAIN_TANGENT_FRAME
        half3 baseNormalWS = IN.normal.xyz;
    #elif defined(FISH_TERRAIN_GPU)
        half3 baseNormalWS = FishTerrainGpuNormalAt(IN.uvMainAndLM.xy);
    #else
        float2 sampleCoords = (IN.uvMainAndLM.xy / _TerrainHeightmapRecipSize.zw + 0.5f) * _TerrainHeightmapRecipSize.xy;
        half3 baseNormalWS = TransformObjectToWorldNormal(normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, sampleCoords).rgb * 2 - 1));
    #endif

    // The same blend the lit pass uses; only the normal survives, so the compiler drops the albedo reads.
    FishArraySurface ground = FISH_GROUND_SURFACE(IN.uvMainAndLM.xy, IN.positionWS, baseNormalWS);

    #if FISH_TERRAIN_TANGENT_FRAME
        half3 normalWS = TransformTangentToWorld(ground.normalTS, half3x3(-IN.tangent.xyz, IN.bitangent.xyz, IN.normal.xyz));
    #elif defined(FISH_TERRAIN_GPU)
        half3 tangentWS = cross(half3(0.0h, 0.0h, 1.0h), baseNormalWS);
        half3 normalWS = TransformTangentToWorld(ground.normalTS, half3x3(-tangentWS, cross(baseNormalWS, tangentWS), baseNormalWS));
    #else
        half3 tangentWS = cross(GetObjectToWorldMatrix()._13_23_33, baseNormalWS);
        half3 normalWS = TransformTangentToWorld(ground.normalTS, half3x3(-tangentWS, cross(baseNormalWS, tangentWS), baseNormalWS));
    #endif

    outNormalWS = half4(NormalizeNormalPerPixel(normalWS), 0.0);

    #ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
    #endif
}

#endif
