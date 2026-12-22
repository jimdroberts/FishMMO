// Portions Copyright (c) Unity Technologies ApS, adapted from com.unity.render-pipelines.universal (ShaderLibrary/GlobalIllumination.hlsl).
// Unity Companion License: see Licenses/texts/Unity-Companion-License.txt. Use only with Unity.
#ifndef FISHMMO_LIGHT_TABLE_LIGHTING_INCLUDED
#define FISHMMO_LIGHT_TABLE_LIGHTING_INCLUDED
// WebGPU: every URP function that reads a per-light array, as a copy reading the light table (FishLightTable.hlsl), and a
// macro that sends every later call there. URP's own versions stay compiled but are never called, so the compiler drops
// their arrays from $Globals (WebGpuLightTableTests checks the compiled reflection of every pass including this).
//
// How the calls are moved without editing URP: each of these is defined in the same URP file as its callers (a macro there
// would rename URP's definition too), so URP's files are included here first, exactly as Lighting.hlsl begins (BRDF, the
// debug helpers, GlobalIllumination, which pulls in RealtimeLights, Shadows, LightCookie and Clustering); then the copies;
// then the macros. Everything after this point — Lighting.hlsl's UniversalFragmentPBR and light loops, and our own passes —
// calls the copies. FishLightCookieVariants.hlsl includes this after Core.hlsl and before any lit pass includes
// Lighting.hlsl. DebuggingCommon, not Debugging3D: Debugging3D's debug-view code is left to compile where Lighting.hlsl
// puts it, after the pass's own material defines (FishWeatherLitInput.hlsl defines _NORMALMAP, which it tests).
//
// Each copy is URP 17.7's body with only the array reads changed (WebGpuLightTableTests pins this against the package
// source, so a URP upgrade that changes one fails the test rather than drifting). URP 17.7 keeps its keyword-reading
// overloads in the *.deprecated.hlsl files next to each source (they forward to overloads taking the keyword state as
// bools); the ones FishMMO's passes and URP's own callers reach are copied too, so every overload lands on a table copy.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/BRDF.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Debug/DebuggingCommon.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GlobalIllumination.hlsl"
#include "Assets/FishMMO/Shaders/FishLightTable.hlsl"

// URP's deprecated overloads read these keywords as values. The *.deprecated.hlsl files give each a local fallback (0 when
// the keyword is not declared) and remove it again at their end, so the copies of those overloads set up the same fallback
// here, and remove it at the end of this file.
#if !defined(_RECEIVE_SHADOWS_OFF_KEYWORD_DECLARED)
    #if !defined(_RECEIVE_SHADOWS_OFF)
        #define _RECEIVE_SHADOWS_OFF 0
        #define FISH_TABLE_RECEIVE_SHADOWS_OFF_LOCAL 1
    #elif DEFINED_NONZERO(_RECEIVE_SHADOWS_OFF)
        #undef _RECEIVE_SHADOWS_OFF
        #define _RECEIVE_SHADOWS_OFF 1
    #endif
#endif
#if !defined(_SURFACE_TYPE_TRANSPARENT_KEYWORD_DECLARED)
    #if !defined(_SURFACE_TYPE_TRANSPARENT)
        #define _SURFACE_TYPE_TRANSPARENT 0
        #define FISH_TABLE_SURFACE_TYPE_TRANSPARENT_LOCAL 1
    #elif DEFINED_NONZERO(_SURFACE_TYPE_TRANSPARENT)
        #undef _SURFACE_TYPE_TRANSPARENT
        #define _SURFACE_TYPE_TRANSPARENT 1
    #endif
#endif
#if !defined(_CLEARCOAT_KEYWORD_DECLARED)
    #if !defined(_CLEARCOAT)
        #define _CLEARCOAT 0
        #define FISH_TABLE_CLEARCOAT_LOCAL 1
    #elif DEFINED_NONZERO(_CLEARCOAT)
        #undef _CLEARCOAT
        #define _CLEARCOAT 1
    #endif
#endif
#if !defined(_CLEARCOATMAP_KEYWORD_DECLARED)
    #if !defined(_CLEARCOATMAP)
        #define _CLEARCOATMAP 0
        #define FISH_TABLE_CLEARCOATMAP_LOCAL 1
    #elif DEFINED_NONZERO(_CLEARCOATMAP)
        #undef _CLEARCOATMAP
        #define _CLEARCOATMAP 1
    #endif
#endif
#if !defined(_ENVIRONMENTREFLECTIONS_OFF_KEYWORD_DECLARED)
    #if !defined(_ENVIRONMENTREFLECTIONS_OFF)
        #define _ENVIRONMENTREFLECTIONS_OFF 0
        #define FISH_TABLE_ENVIRONMENTREFLECTIONS_OFF_LOCAL 1
    #elif DEFINED_NONZERO(_ENVIRONMENTREFLECTIONS_OFF)
        #undef _ENVIRONMENTREFLECTIONS_OFF
        #define _ENVIRONMENTREFLECTIONS_OFF 1
    #endif
#endif

// ── Shadows.hlsl ─────────────────────────────────────────────────────────

ShadowSamplingData FishTableGetAdditionalLightShadowSamplingData(int index)
{
    ShadowSamplingData shadowSamplingData = (ShadowSamplingData)0;

    if (AdditionalLightShadowsAvailable())
    {
        // shadowOffsets are used in SampleShadowmapFiltered for low quality soft shadows.
        shadowSamplingData.shadowOffset0 = _AdditionalShadowOffset0;
        shadowSamplingData.shadowOffset1 = _AdditionalShadowOffset1;

        // shadowmapSize is used in SampleShadowmapFiltered otherwise.
        shadowSamplingData.shadowmapSize = _AdditionalShadowmapSize;
        shadowSamplingData.softShadowQuality = FishLightTableLight(index, FISH_LIGHT_ROW_SHADOW).y;
    }

    return shadowSamplingData;
}

half4 FishTableGetAdditionalLightShadowParams(int lightIndex)
{
    // Same defaults as set in AdditionalLightsShadowCasterPass.cs
    half4 results = half4(0, 0, 0, -1);

    if (AdditionalLightShadowsAvailable())
    {
        results = FishLightTableLight(lightIndex, FISH_LIGHT_ROW_SHADOW);
        // workaround: Avoid failing the graphics test using Terrain Shader on Android Vulkan when using dynamic branching for fog keywords.
        #if !SKIP_SHADOWS_LIGHT_INDEX_CHECK
            results.w = lightIndex < 0 ? -1 : results.w;
        #endif
    }

    return results;
}

// returns 0.0 if position is in light's shadow
// returns 1.0 if position is in light
half FishTableSampleAdditionalLightRealtimeShadow(int lightIndex, float3 positionWS, half3 lightDirection, half4 shadowParams, ShadowSamplingData shadowSamplingData)
{
    half result = 1.0;

    if (AdditionalLightShadowsAvailable())
    {
        int shadowSliceIndex = shadowParams.w;
        if (shadowSliceIndex >= 0)
        {
            // Add cube-face offset to shadowSliceIndex when this is a point light.
            // - FORWARD_RENDER_PATH: Apply offset code behind if-statement, since we determine light type at runtime.
            // - _POINT: Deferred point path applies offset code unconditionally since we know light type at compile time.
            // - _SPOT / _DIRECTIONAL: Deferred spot/directional paths skip the offset code entirely.
        #if defined(FORWARD_RENDER_PATH)
            half isPointLight = shadowParams.z;
            UNITY_BRANCH
            if (isPointLight)
                shadowSliceIndex += CubeMapFaceID(-lightDirection);
        #elif defined(_POINT)
            shadowSliceIndex += CubeMapFaceID(-lightDirection);
        #endif

            float4 shadowCoord = mul(FishLightTableMatrix(FISH_LIGHT_TABLE_SLICES_BEGIN + (uint)shadowSliceIndex * FISH_LIGHT_TABLE_SLICE_ROWS), float4(positionWS, 1.0));

            result = SampleShadowmap(TEXTURE2D_ARGS(_AdditionalLightsShadowmapTexture, sampler_LinearClampCompare), shadowCoord, shadowSamplingData, shadowParams, true);
        }
    }

    return result;
}

half FishTableSampleAdditionalLightRealtimeShadow(int lightIndex, float3 positionWS, half3 lightDirection)
{
    half result = half(1.0);
    if (AdditionalLightShadowsAvailable())
        result = FishTableSampleAdditionalLightRealtimeShadow(lightIndex, positionWS, lightDirection, FishTableGetAdditionalLightShadowParams(lightIndex), FishTableGetAdditionalLightShadowSamplingData(lightIndex));
    return result;
}

half FishTableAdditionalLightShadow(int lightIndex, float3 positionWS, half3 lightDirection, half4 shadowMask, half4 occlusionProbeChannels, bool receiveShadows)
{
    half4 shadowParams = FishTableGetAdditionalLightShadowParams(lightIndex);
    ShadowSamplingData samplingData = FishTableGetAdditionalLightShadowSamplingData(lightIndex);
    // receiveShadows only disables the realtime contribution; the baked shadowmask below still
    // applies (the material Receive Shadows toggle never affected baked shadows).
    half realtimeShadow = receiveShadows ? FishTableSampleAdditionalLightRealtimeShadow(lightIndex, positionWS, lightDirection, shadowParams, samplingData) : half(1.0);

    half bakedShadow = half(1.0);
    if (BakedShadowsAvailable())
    {
        // This fading of the baked shadow using the light's shadow strength parameter needs
        // to be guarded against the Real-Time Shadow keyword as _AdditionalShadowParams is
        // only included in URP Shaders and updated when real time additional shadows are enabled.
        if (!(AdditionalLightShadowsAvailable() && receiveShadows))
            shadowParams.x = half(1.0);

        bakedShadow = BakedShadow(shadowMask, occlusionProbeChannels, shadowParams);
    }

    half shadowFade = (AdditionalLightShadowsAvailable() && receiveShadows) ? GetAdditionalLightShadowFade(positionWS) : half(1.0);

    return MixRealtimeAndBakedShadows(realtimeShadow, bakedShadow, shadowFade);
}

// ── Shadows.deprecated.hlsl ──────────────────────────────────────────────

half FishTableAdditionalLightRealtimeShadow(int lightIndex, float3 positionWS, half3 lightDirection, half4 shadowParams, ShadowSamplingData shadowSamplingData)
{
    return _RECEIVE_SHADOWS_OFF ? half(1.0) : FishTableSampleAdditionalLightRealtimeShadow(lightIndex, positionWS, lightDirection, shadowParams, shadowSamplingData);
}

half FishTableAdditionalLightRealtimeShadow(int lightIndex, float3 positionWS, half3 lightDirection)
{
    return _RECEIVE_SHADOWS_OFF ? half(1.0) : FishTableSampleAdditionalLightRealtimeShadow(lightIndex, positionWS, lightDirection);
}

half FishTableAdditionalLightRealtimeShadow(int lightIndex, float3 positionWS)
{
    return _RECEIVE_SHADOWS_OFF ? half(1.0) : FishTableSampleAdditionalLightRealtimeShadow(lightIndex, positionWS, half3(1, 0, 0));
}

half FishTableAdditionalLightShadow(int lightIndex, float3 positionWS, half3 lightDirection, half4 shadowMask, half4 occlusionProbeChannels)
{
    return FishTableAdditionalLightShadow(lightIndex, positionWS, lightDirection, shadowMask, occlusionProbeChannels, !_RECEIVE_SHADOWS_OFF);
}

half FishTableGetAdditionalLightShadowStrenth(int lightIndex)
{
    if (!AdditionalLightShadowsAvailable() || _RECEIVE_SHADOWS_OFF)
        return half(1.0);

    return FishTableGetAdditionalLightShadowParams(lightIndex).x;
}

// ── RealtimeLights.hlsl ─────────────────────────────────────────────────

// Fills a light struct given a perObjectLightIndex
Light FishTableGetAdditionalPerObjectLight(int perObjectLightIndex, float3 positionWS)
{
    // Abstraction over Light input constants
    float4 lightPositionWS = FishLightTableLight(perObjectLightIndex, FISH_LIGHT_ROW_POSITION);
    half3 color = FishLightTableLight(perObjectLightIndex, FISH_LIGHT_ROW_COLOR).rgb;
    half4 distanceAndSpotAttenuation = FishLightTableLight(perObjectLightIndex, FISH_LIGHT_ROW_ATTENUATION);
    half4 spotDirection = FishLightTableLight(perObjectLightIndex, FISH_LIGHT_ROW_SPOT_DIR);
    uint lightLayerMask = _FishLightTable[(uint)perObjectLightIndex * FISH_LIGHT_TABLE_LIGHT_ROWS + FISH_LIGHT_ROW_MISC].x;

    // Directional lights store direction in lightPosition.xyz and have .w set to 0.0.
    // This way the following code will work for both directional and punctual lights.
    float3 lightVector = lightPositionWS.xyz - positionWS * lightPositionWS.w;
    float distanceSqr = max(dot(lightVector, lightVector), HALF_MIN);

#if (UNITY_PLATFORM_META_QUEST) // This is platform specific change targeting performance only
    float distRsqrt = rsqrt(distanceSqr);
    half3 lightDirection = half3(lightVector * distRsqrt);
    float distAtten = DistanceAttenuation(distanceSqr, distanceAndSpotAttenuation.xy, distRsqrt);
#else
    half3 lightDirection = half3(lightVector * rsqrt(distanceSqr));
    float distAtten = DistanceAttenuation(distanceSqr, distanceAndSpotAttenuation.xy);
#endif

#if (META_QUEST_NO_SPOTLIGHTS_LIGHT_LOOP)
    // full-float precision required on some platforms
    float attenuation = distAtten;
#else
    // full-float precision required on some platforms
    float attenuation = distAtten * AngleAttenuation(spotDirection.xyz, lightDirection, distanceAndSpotAttenuation.zw);
#endif

    Light light;
    light.direction = lightDirection;
    light.distanceAttenuation = attenuation;
    light.shadowAttenuation = 1.0; // This value can later be overridden in GetAdditionalLight(uint i, float3 positionWS, half4 shadowMask)
    light.color = color;
    light.layerMask = lightLayerMask;

    return light;
}

// Fills a light struct given a loop i index. This will convert the i
// index to a perObjectLightIndex
Light FishTableGetAdditionalLight(uint i, float3 positionWS)
{
#if USE_CLUSTER_LIGHT_LOOP
    int lightIndex = i;
#else
    int lightIndex = GetPerObjectLightIndex(i);
#endif
    return FishTableGetAdditionalPerObjectLight(lightIndex, positionWS);
}

Light FishTableGetAdditionalLight(uint i, float3 positionWS, half4 shadowMask, bool receiveShadows)
{
#if USE_CLUSTER_LIGHT_LOOP
    int lightIndex = i;
#else
    int lightIndex = GetPerObjectLightIndex(i);
#endif
    Light light = FishTableGetAdditionalPerObjectLight(lightIndex, positionWS);

    half4 occlusionProbeChannels = FishLightTableLight(lightIndex, FISH_LIGHT_ROW_OCCLUSION);
    light.shadowAttenuation = FishTableAdditionalLightShadow(lightIndex, positionWS, light.direction, shadowMask, occlusionProbeChannels, receiveShadows);

    real3 cookieColor = SampleAdditionalLightCookie(lightIndex, positionWS);
    light.color *= cookieColor;

    return light;
}

Light FishTableGetAdditionalLight(uint i, InputData inputData, half4 shadowMask, AmbientOcclusionFactor aoFactor, bool receiveShadows, bool isSurfaceTypeTransparent)
{
    Light light = FishTableGetAdditionalLight(i, inputData.positionWS, shadowMask, receiveShadows);

    if (!isSurfaceTypeTransparent && ScreenSpaceOcclusionAvailable() && IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
    {
        light.color *= aoFactor.directAmbientOcclusion;
    }

    return light;
}

// ── RealtimeLights.deprecated.hlsl ──────────────────────────────────────

Light FishTableGetAdditionalLight(uint i, float3 positionWS, half4 shadowMask)
{
    return FishTableGetAdditionalLight(i, positionWS, shadowMask, !_RECEIVE_SHADOWS_OFF);
}

Light FishTableGetAdditionalLight(uint i, InputData inputData, half4 shadowMask, AmbientOcclusionFactor aoFactor)
{
    return FishTableGetAdditionalLight(i, inputData, shadowMask, aoFactor, !_RECEIVE_SHADOWS_OFF, _SURFACE_TYPE_TRANSPARENT);
}

// ── GlobalIllumination.hlsl (the Forward+ reflection probes: only the clustered path reads arrays) ─────────

#if USE_CLUSTER_LIGHT_LOOP && CLUSTER_HAS_REFLECTION_PROBES
// URP's body under its USE_CLUSTER_LIGHT_LOOP && CLUSTER_HAS_REFLECTION_PROBES branch (its other branch, the two
// unity_SpecCube probes, is never compiled where this one is).
half3 FishTableCalculateIrradianceFromReflectionProbes(half3 reflectVector, float3 positionWS, half perceptualRoughness, float2 normalizedScreenSpaceUV)
{
    half3 irradiance = half3(0.0h, 0.0h, 0.0h);
    half mip = PerceptualRoughnessToMipmapLevel(perceptualRoughness);

    float totalWeight = 0.0f;
    uint probeIndex;
    float3 rotPosWS = positionWS;
    ClusterIterator it = ClusterInit(normalizedScreenSpaceUV, positionWS, 1);
    [loop] while (ClusterNext(it, probeIndex) && totalWeight < 0.99f)
    {
        probeIndex -= URP_FP_PROBES_BEGIN;

        float4 probeRotation = FishLightTableProbe(probeIndex, FISH_PROBE_ROW_ROTATION);
        float4 probePosition = FishLightTableProbe(probeIndex, FISH_PROBE_ROW_POSITION);
        float4 probeBoxMin = FishLightTableProbe(probeIndex, FISH_PROBE_ROW_BOX_MIN);
        float4 probeBoxMax = FishLightTableProbe(probeIndex, FISH_PROBE_ROW_BOX_MAX);

        if (REFLECTION_PROBE_ROTATION)
        {
            // We need to rotate positionWS such that we can assume the influence volumes to be axis aligned
            // when calculating the weight and box projection.
            float3 probeCenterPosWS = GetReflectionProbeCenter(probeBoxMin, probeBoxMax);
            rotPosWS = GetRotatedPoint(probeCenterPosWS, probeRotation, positionWS);
        }

        float weight = CalculateProbeWeight(rotPosWS, probeBoxMin, probeBoxMax);
        weight = min(weight, 1.0f - totalWeight);

        half3 sampleVector = reflectVector;
        if (_REFLECTION_PROBE_BOX_PROJECTION)
        {
            if (REFLECTION_PROBE_ROTATION)
                sampleVector = BoxProjectedCubemapDirection(probeRotation, reflectVector, rotPosWS, probePosition, probeBoxMin, probeBoxMax);
            else
                sampleVector = BoxProjectedCubemapDirection(reflectVector, rotPosWS, probePosition, probeBoxMin, probeBoxMax);
        }

        uint maxMip = (uint)abs(probePosition.w) - 1;
        half probeMip = min(mip, maxMip);
        float2 uv = saturate(PackNormalOctQuadEncode(sampleVector) * 0.5 + 0.5);

        float mip0 = floor(probeMip);
        float mip1 = mip0 + 1;
        float mipBlend = probeMip - mip0;
        float4 scaleOffset0 = FishLightTableProbe(probeIndex, FISH_PROBE_ROW_MIP_SCALE_OFFSET + (uint)mip0);
        float4 scaleOffset1 = FishLightTableProbe(probeIndex, FISH_PROBE_ROW_MIP_SCALE_OFFSET + (uint)mip1);

        float preExposure = SelectProbeExposureMultiplier(FishLightTableProbe(probeIndex, FISH_PROBE_ROW_EXPOSURE).x);
        half3 irradiance0 = half4(SAMPLE_TEXTURE2D_LOD(urp_ReflProbes_Atlas, sampler_LinearClamp, uv * scaleOffset0.xy + scaleOffset0.zw, 0.0)).rgb;
        half3 irradiance1 = half4(SAMPLE_TEXTURE2D_LOD(urp_ReflProbes_Atlas, sampler_LinearClamp, uv * scaleOffset1.xy + scaleOffset1.zw, 0.0)).rgb;
        irradiance += preExposure * weight * lerp(irradiance0, irradiance1, mipBlend);
        totalWeight += weight;
    }

    // Use any remaining weight to blend to environment reflection cube map
    if (totalWeight < 0.99f)
    {
        half4 encodedIrradiance = half4(SAMPLE_TEXTURECUBE_LOD(_GlossyEnvironmentCubeMap, sampler_GlossyEnvironmentCubeMap, reflectVector, mip));

        irradiance += (1.0f - totalWeight) * DecodeHDREnvironment(encodedIrradiance, _GlossyEnvironmentCubeMap_HDR);
    }

    return irradiance;
}

half3 FishTableGlossyEnvironmentReflection(half3 reflectVector, float3 positionWS, half perceptualRoughness, half occlusion, float2 normalizedScreenSpaceUV, bool useEnvironmentReflections)
{
    half3 irradiance = half3(0, 0, 0);

    #if defined(_SCREENSPACEREFLECTIONS_OFF)
    half4 ssrColor = 0;
    #else
    half4 ssrColor = GetScreenSpaceReflection(normalizedScreenSpaceUV, positionWS, perceptualRoughness);
    // The SSR texture is resolved from the pre-exposed camera color; undo that, as lighting inputs are un-exposed.
    ssrColor.rgb *= GetInvPreExposureMultiplier();
    #endif

// Skip the reflection-probe work when SSR fully covers the pixel (the lerp below discards it).
#if !defined(STEREO_INSTANCING_ON) || defined(UNITY_COMPILER_DXC)
    if (ssrColor.a < 1.0)
#endif
    {
        if (!useEnvironmentReflections)
        {
            irradiance = _GlossyEnvironmentColor.rgb;
        }
        else if (_REFLECTION_PROBE_BLENDING)
        {
            irradiance = FishTableCalculateIrradianceFromReflectionProbes(reflectVector, positionWS, perceptualRoughness, normalizedScreenSpaceUV);
        }
        else
        {
            if (_REFLECTION_PROBE_BOX_PROJECTION)
            {
                if (REFLECTION_PROBE_ROTATION)
                {
                    float3 probeCenterPosWS0 = unity_SpecCube0_BoxMin.xyz + (unity_SpecCube0_BoxMax.xyz - unity_SpecCube0_BoxMin.xyz) / 2;
                    float3 rotPosWS0 = RotateVectorByQuat(unity_SpecCube0_Rotation, positionWS - probeCenterPosWS0) + probeCenterPosWS0;
                    half3 rotReflectVector0 = RotateVectorByQuat(unity_SpecCube0_Rotation, reflectVector);
                    float4 inverseRotation0 = -unity_SpecCube0_Rotation;
                    inverseRotation0.w = -inverseRotation0.w;
                    reflectVector = BoxProjectedCubemapDirection(rotReflectVector0, rotPosWS0, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
                    reflectVector = RotateVectorByQuat(inverseRotation0, reflectVector);
                }
                else
                {
                    reflectVector = BoxProjectedCubemapDirection(reflectVector, positionWS, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
                }
            }

            half mip = PerceptualRoughnessToMipmapLevel(perceptualRoughness);
            half4 encodedIrradiance = half4(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, reflectVector, mip));

            irradiance = DecodeExposedProbe(encodedIrradiance, unity_SpecCube0_HDR);
        }
    }

    irradiance = lerp(irradiance.rgb, ssrColor.rgb, ssrColor.a);

    return irradiance * occlusion;
}

// URP's overloads without a position read no probe array.
half3 FishTableGlossyEnvironmentReflection(half3 reflectVector, half perceptualRoughness, half occlusion, bool useEnvironmentReflections)
{
    return GlossyEnvironmentReflection(reflectVector, perceptualRoughness, occlusion, useEnvironmentReflections);
}

URP_LIGHT_ACCUM3 FishTableGlobalIllumination(BRDFData brdfData, BRDFData brdfDataClearCoat, float clearCoatMask,
    URP_LIGHT_ACCUM3 bakedGI, half occlusion, float3 positionWS,
    half3 normalWS, half3 viewDirectionWS, float2 normalizedScreenSpaceUV, bool useClearCoat, bool useEnvironmentReflections)
{
// Prevent calling 'reflect' from causing NdotV to be computed twice on Adreno GPUs
#if (UNITY_PLATFORM_META_QUEST) // This is platform specific change targeting performance only
    half NdotV = dot(normalWS, viewDirectionWS);
    half NdotV2 = NdotV + NdotV;    // 2.0h * normalWS * NdotV was resulting in promotion to 32 bit precision
    half3 reflectVector = normalWS * NdotV2 - viewDirectionWS;    // reflect(i,n) = i - 2 * n * dot(i n)
                                                                  // reflect(-viewDirection, normalWS) = -viewDirection - 2 * normalWS * dot(-viewDirection, normalWS)
                                                                  //                                   = -viewDirection + 2 * normalWS * dot(viewDirection, normalWS)
                                                                  //                                   = 2 * normalWS * dot(viewDirection, normalWS) - viewDirection
    half NoV = saturate(NdotV);
#else
    half3 reflectVector = reflect(-viewDirectionWS, normalWS);
    half NoV = saturate(dot(normalWS, viewDirectionWS));
#endif
    half fresnelTerm = Pow4(1.0 - NoV);

    URP_LIGHT_ACCUM3 indirectDiffuse = bakedGI;
    half3 indirectSpecular = FishTableGlossyEnvironmentReflection(reflectVector, positionWS, brdfData.perceptualRoughness, 1.0h, normalizedScreenSpaceUV, useEnvironmentReflections);

    URP_LIGHT_ACCUM3 color = EnvironmentBRDF(brdfData, indirectDiffuse, indirectSpecular, fresnelTerm);

    if (IsOnlyAOLightingFeatureEnabled())
    {
        color = half3(1,1,1); // "Base white" for AO debug lighting mode
    }

    if (useClearCoat)
    {
        half3 coatIndirectSpecular = FishTableGlossyEnvironmentReflection(reflectVector, positionWS, brdfDataClearCoat.perceptualRoughness, 1.0h, normalizedScreenSpaceUV, useEnvironmentReflections);
        // TODO: "grazing term" causes problems on full roughness
        half3 coatColor = EnvironmentBRDFClearCoat(brdfDataClearCoat, clearCoatMask, coatIndirectSpecular, fresnelTerm);

        // Blend with base layer using khronos glTF recommended way using NoV
        // Smooth surface & "ambiguous" lighting
        // NOTE: fresnelTerm (above) is pow4 instead of pow5, but should be ok as blend weight.
        half coatFresnel = kDielectricSpec.x + kDielectricSpec.a * fresnelTerm;
        color = color * (1.0 - coatFresnel * clearCoatMask) + coatColor;
    }
    return color * occlusion;
}

// URP's overloads without a position read no probe array.
URP_LIGHT_ACCUM3 FishTableGlobalIllumination(BRDFData brdfData, BRDFData brdfDataClearCoat, float clearCoatMask,
    URP_LIGHT_ACCUM3 bakedGI, half occlusion,
    half3 normalWS, half3 viewDirectionWS, bool useClearCoat, bool useEnvironmentReflections)
{
    return GlobalIllumination(brdfData, brdfDataClearCoat, clearCoatMask, bakedGI, occlusion, normalWS, viewDirectionWS, useClearCoat, useEnvironmentReflections);
}

// ── GlobalIllumination.deprecated.hlsl ───────────────────────────────────

URP_LIGHT_ACCUM3 FishTableGlobalIllumination(BRDFData brdfData, BRDFData brdfDataClearCoat, float clearCoatMask,
    URP_LIGHT_ACCUM3 bakedGI, half occlusion, float3 positionWS,
    half3 normalWS, half3 viewDirectionWS, float2 normalizedScreenSpaceUV)
{
    return FishTableGlobalIllumination(brdfData, brdfDataClearCoat, clearCoatMask, bakedGI, occlusion, positionWS, normalWS, viewDirectionWS, normalizedScreenSpaceUV, _CLEARCOAT || _CLEARCOATMAP, !_ENVIRONMENTREFLECTIONS_OFF);
}

URP_LIGHT_ACCUM3 FishTableGlobalIllumination(BRDFData brdfData, URP_LIGHT_ACCUM3 bakedGI, half occlusion, float3 positionWS, half3 normalWS, half3 viewDirectionWS)
{
    const BRDFData noClearCoat = (BRDFData)0;
    return FishTableGlobalIllumination(brdfData, noClearCoat, 0.0, bakedGI, occlusion, positionWS, normalWS, viewDirectionWS, float2(0.0f, 0.0f), false, !_ENVIRONMENTREFLECTIONS_OFF);
}

half3 FishTableGlossyEnvironmentReflection(half3 reflectVector, float3 positionWS, half perceptualRoughness, half occlusion, float2 normalizedScreenSpaceUV)
{
    return FishTableGlossyEnvironmentReflection(reflectVector, positionWS, perceptualRoughness, occlusion, normalizedScreenSpaceUV, !_ENVIRONMENTREFLECTIONS_OFF);
}

// URP's overloads without a position read no probe array.
URP_LIGHT_ACCUM3 FishTableGlobalIllumination(BRDFData brdfData, BRDFData brdfDataClearCoat, float clearCoatMask,
    URP_LIGHT_ACCUM3 bakedGI, half occlusion,
    half3 normalWS, half3 viewDirectionWS)
{
    return GlobalIllumination(brdfData, brdfDataClearCoat, clearCoatMask, bakedGI, occlusion, normalWS, viewDirectionWS);
}

URP_LIGHT_ACCUM3 FishTableGlobalIllumination(BRDFData brdfData, URP_LIGHT_ACCUM3 bakedGI, half occlusion, half3 normalWS, half3 viewDirectionWS)
{
    return GlobalIllumination(brdfData, bakedGI, occlusion, normalWS, viewDirectionWS);
}

half3 FishTableGlossyEnvironmentReflection(half3 reflectVector, half perceptualRoughness, half occlusion)
{
    return GlossyEnvironmentReflection(reflectVector, perceptualRoughness, occlusion);
}

#define CalculateIrradianceFromReflectionProbes FishTableCalculateIrradianceFromReflectionProbes
#define GlossyEnvironmentReflection FishTableGlossyEnvironmentReflection
#define GlobalIllumination FishTableGlobalIllumination
#endif

// ── The redirects ─────────────────────────────────────────────────────────

#define GetAdditionalLightShadowSamplingData FishTableGetAdditionalLightShadowSamplingData
#define GetAdditionalLightShadowParams FishTableGetAdditionalLightShadowParams
#define SampleAdditionalLightRealtimeShadow FishTableSampleAdditionalLightRealtimeShadow
#define AdditionalLightRealtimeShadow FishTableAdditionalLightRealtimeShadow
#define AdditionalLightShadow FishTableAdditionalLightShadow
#define GetAdditionalLightShadowStrenth FishTableGetAdditionalLightShadowStrenth
#define GetAdditionalPerObjectLight FishTableGetAdditionalPerObjectLight
#define GetAdditionalLight FishTableGetAdditionalLight

#undef CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
#if USE_CLUSTER_LIGHT_LOOP
#define CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK if (LightmapAvailable() && LightmapShadowMixingAvailable() && FishLightTableLight(lightIndex, FISH_LIGHT_ROW_COLOR).a > 0.0h) continue;
#else
#define CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
#endif

// The keyword fallbacks above, removed as URP removes its own.
#if defined(FISH_TABLE_RECEIVE_SHADOWS_OFF_LOCAL)
    #undef FISH_TABLE_RECEIVE_SHADOWS_OFF_LOCAL
    #undef _RECEIVE_SHADOWS_OFF
#endif
#if defined(FISH_TABLE_SURFACE_TYPE_TRANSPARENT_LOCAL)
    #undef FISH_TABLE_SURFACE_TYPE_TRANSPARENT_LOCAL
    #undef _SURFACE_TYPE_TRANSPARENT
#endif
#if defined(FISH_TABLE_CLEARCOAT_LOCAL)
    #undef FISH_TABLE_CLEARCOAT_LOCAL
    #undef _CLEARCOAT
#endif
#if defined(FISH_TABLE_CLEARCOATMAP_LOCAL)
    #undef FISH_TABLE_CLEARCOATMAP_LOCAL
    #undef _CLEARCOATMAP
#endif
#if defined(FISH_TABLE_ENVIRONMENTREFLECTIONS_OFF_LOCAL)
    #undef FISH_TABLE_ENVIRONMENTREFLECTIONS_OFF_LOCAL
    #undef _ENVIRONMENTREFLECTIONS_OFF
#endif
#endif
