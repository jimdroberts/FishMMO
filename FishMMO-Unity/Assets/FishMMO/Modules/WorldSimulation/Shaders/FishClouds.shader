// Volumetric clouds: raymarched at a fraction of the screen, steadied against the last frame, then
// composited over the sky and behind the world. Nothing about clouds lives in the skybox.
Shader "Hidden/FishMMO/Weather/Clouds"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        // ── 0: raymarch, at the pass's own resolution ──
        Pass
        {
            Name "CloudMarch"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            // Vulkan through DXC, not FXC + HLSLcc: this pass inlines the whole march (a dozen copies of the
            // density), about 32 000 instructions, and HLSLcc took a minute a pass to turn that into 3 MB of
            // GLSL for glslang to compile again — the editor sat on "compiling" for many minutes after any
            // cloud edit. DXC goes to SPIR-V in about a second and a half. Other APIs unchanged.
            #pragma use_dxc vulkan

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "FishCloudVolume.hlsl"
            #include "FishMist.hlsl"
            #include "FishCloudPhase.hlsl"

            float4 _FishCloudMarchParams;   // x steps, y detail amount, z frame index, w max distance
            float4 _FishCloudJitter;        // xy where inside its texel each ray looks this frame (texels, -0.5..0.5), zw this pass's size
            float4x4 _FishCloudInverseVP;
            // The reconstruction options under trial (CloudOptions in FishCloudsFeature.cs; FishCloudResolve.hlsl
            // declares the same for the steadying): w the rays' phase this frame, always set.
            float4 _FishCloudOptions;
            // The far band (pass 10, CloudFarBand): x where it begins (m; 0 none), y frames between a texel's
            // marches, z this frame's turn, w 1 when last frame's band can be carried on.
            float4 _FishCloudFarBand;
            // The soft hand-over to the far imposter (FishCloudsFeature, FarImposterBlendMetres): x where it begins (the far
            // band's start, m), y where it ends (m; no further than x: none), z 1 when this pass hands over this frame (the
            // imposter is drawn straight behind it), so its rays run on to y with their cloud thinning to nothing across it.
            float4 _FishCloudHandover;
            // The near band at a quarter rate (FishCloudsFeature, NearMarchEvery 4): x 1 when last frame's march may stand
            // in for the texels not marched this frame, y which eight-by-eight tile of each two-by-two of them is marched.
            float4 _FishCloudNearReuse;
            float4x4 _FishCloudNearPrevVP;     // the view last frame's march was drawn with (no jitter)
            float4 _FishCloudNearPrevJitter;   // xy where in its texel last frame's rays looked (texels)
            float4 _FishCloudMotion;           // xy how far the air carried the low clouds since last frame (m, world x and z)
            TEXTURE2D(_FishCloudNearPrev);      SAMPLER(sampler_FishCloudNearPrev);
            TEXTURE2D(_FishCloudNearPrevMotion);

            float2 FishNearPrevUV(float4 clip)
            {
                float2 uv = clip.xy / max(1e-5, clip.w) * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1.0 - uv.y;
                #endif
                // Last frame's texels hold what their rays saw at last frame's place in the texel, not at its middle.
                return uv - _FishCloudNearPrevJitter.xy / max(1.0, _FishCloudJitter.zw);
            }

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // A world-space ray for a screen position.
            float3 RayFor(float2 uv)
            {
                float4 clip = float4(uv * 2.0 - 1.0, 1.0, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                    clip.y = -clip.y;
                #endif
                float4 world = mul(_FishCloudInverseVP, clip);
                return normalize(world.xyz / world.w - _WorldSpaceCameraPos.xyz);
            }

            // Interleaved gradient noise: a different offset per pixel and per frame, which the
            // temporal pass then averages away.
            float Jitter(float2 pixel, float frame)
            {
                float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
                return frac(magic.z * frac(dot(pixel + frame * 5.588238, magic.xy)));
            }

            // Two targets: the clouds, and what the steadying needs to carry each texel's history
            // with its own cloud (FishCloudResolve.hlsl, step 2).
            struct MarchOutput
            {
                float4 clouds : SV_Target0;     // rgb scattered light, a transmittance
                float2 motion : SV_Target1;     // x the mean distance of what the ray saw (km), y its bands' mean wind gain
            };

            MarchOutput Frag(Varyings input)
            {
                // Not the middle of the texel: a different place inside it every frame. A texel
                // here is two or three of the screen's pixels across, and a ray through its middle
                // every frame can only ever say what the middle looks like — the steadying could
                // average it for ever and never learn where inside the texel a cloud's edge falls,
                // which is what drew every edge in blocks. Looked through at a new place each frame,
                // the texel is a handful of exact answers for exact places on the screen, and pass 1
                // reads each pixel off them with a tent over their TRUE places, so over the sixteen
                // places the grid averages out of the picture. The ray and the depth it stops at both
                // come from that place, so the answer is true of it.
                float2 uv = input.uv + _FishCloudJitter.xy / max(1.0, _FishCloudJitter.zw);
                float3 direction = RayFor(uv);
                float rawDepth = SampleSceneDepth(uv);
                float depth = LinearEyeDepth(rawDepth, _ZBufferParams);
                // Nothing drawn means the sky: the clouds may run to the far end of the shell.
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 1e-6;
                #else
                    bool isSky = rawDepth >= 1.0 - 1e-6;
                #endif
                // Open sky runs to where the highest layer stops being drawn, which is several
                // times the draw distance: that figure is the deck's, and grows with height.
                float maxDistance = isSky ? _FishCloudMarchParams.w * 4.6 : depth / max(1e-4, dot(direction, -UNITY_MATRIX_V[2].xyz));

                // At a quarter rate: one texel in each two-by-two block marched this frame, the other three carried on
                // from last frame's march, fetched from where what they show stood then — by its distance, with the air's
                // drift undone (as the steadying fetches its history). Clouds change slowly; what moves on the screen is
                // the camera and the wind, and both are put back.
                if (_FishCloudNearReuse.x > 0.5)
                {
                    // By eight-by-eight tiles, not texel by texel: a GPU runs pixels in groups and a group takes as long as
                    // its slowest; one texel marched in every two-by-two left every group marching (2.6 → 2.2 ms only).
                    int2 block = (int2(input.positionCS.xy) >> 3) & 1;
                    if (block.x + 2 * block.y != (int)_FishCloudNearReuse.y)
                    {
                        float4 atInfinity = mul(_FishCloudNearPrevVP, float4(direction, 0.0));
                        float2 prevUV = FishNearPrevUV(atInfinity);
                        if (atInfinity.w > 1e-5 && all(prevUV >= 0.0) && all(prevUV <= 1.0))
                        {
                            float2 prevMotion = SAMPLE_TEXTURE2D_LOD(_FishCloudNearPrevMotion, sampler_FishCloudNearPrev, prevUV, 0).xy;
                            if (prevMotion.x > 0.0)
                            {
                                float3 cloud = _WorldSpaceCameraPos.xyz + direction * (prevMotion.x * 1000.0)
                                    - prevMotion.y * float3(_FishCloudMotion.x, 0.0, _FishCloudMotion.y);
                                float4 then = mul(_FishCloudNearPrevVP, float4(cloud, 1.0));
                                float2 thenUV = FishNearPrevUV(then);
                                prevUV = then.w > 1e-5 && all(thenUV >= 0.0) && all(thenUV <= 1.0) ? thenUV : prevUV;
                            }
                            MarchOutput carried;
                            carried.clouds = SAMPLE_TEXTURE2D_LOD(_FishCloudNearPrev, sampler_FishCloudNearPrev, prevUV, 0);
                            carried.motion = SAMPLE_TEXTURE2D_LOD(_FishCloudNearPrevMotion, sampler_FishCloudNearPrev, prevUV, 0).xy;
                            return carried;
                        }
                    }
                }

                // Hashed on this pass's own pixel, which is a whole number, and moved on every frame
                // (FishCloudRayPhase, FishCloudPhase.hlsl): a pixel's phase is a new one each frame, so the
                // steadying's average over sixteen frames and more averages it out, and the pattern it leaves
                // is never the same twice — held in one place, the pattern stood in the picture as a lattice.
                float jitter = FishCloudRayPhase(input.positionCS.xy);
                // The render profile's diagnostics (Ray Jitter off, _FishCloudDiag.x): every sample at the
                // middle of its step. The steps are laid out from the bands' edges and each cloud's own
                // (FishCloudMarch), so what is left is smooth; bands that remain are undersampling.
                jitter = _FishCloudDiag.x > 0.5 ? 0.5 : jitter;
                // The light march's own phase for this pixel, independent of the ray's and moved on in
                // time by the same phase (each place's phases the golden-ratio sequence). Not the same
                // noise at another offset: interleaved gradient noise is linear in the pixel inside its
                // frac, so an offset only adds a constant to it — the light's phase would have been the
                // ray's, shifted. x is the R2 dither (a different linear form, as evenly spread over the
                // screen), y the gradient noise with the axes swapped, for the cone's turn.
                float2 texel = input.positionCS.xy;
                float2 lightSeed = frac(float2(frac(dot(texel, float2(0.7548777, 0.5698403))), Jitter(texel.yx, 0.0))
                    + _FishCloudOptions.w * float2(1.0, 1.6180340));
                float cloudDistance;
                float2 cloudMotion;
                // In two bands where the ray runs past the far band's start: this pass walks the near one, at
                // the steps the whole ray would have had; pass 10 lays the far band behind it.
                bool split = _FishCloudFarBand.x > 0.0 && maxDistance > _FishCloudFarBand.x;
                // Handing over softly to the imposter: on past the band's start to the hand-over's end, thinning across it.
                bool handing = split && _FishCloudHandover.z > 0.5 && _FishCloudHandover.y > _FishCloudHandover.x;
                float nearEnd = handing ? min(maxDistance, _FishCloudHandover.y) : _FishCloudFarBand.x;
                FishCloudMarchFade = handing ? float4(_FishCloudHandover.x, _FishCloudHandover.y, 1.0, 0.0) : float4(0.0, 0.0, 0.0, 0.0);
                FishCloudMarchWhole = split ? maxDistance : -1.0;
                FishCloudRainHangScale = 1.0;
                float4 result = FishCloudMarch(_WorldSpaceCameraPos.xyz, direction, split ? nearEnd : maxDistance, jitter, lightSeed,
                    (int)_FishCloudMarchParams.x, _FishCloudMarchParams.y, cloudDistance, cloudMotion);
                FishCloudMarchWhole = -1.0;
                FishCloudMarchFade = float4(0.0, 0.0, 0.0, 0.0);
                // The mist on the ground, by its own short march (FishMist.hlsl), laid in front: it is
                // the nearest thing along any ray it is on. The steadying fetches a pixel's history from
                // where what it shows stood, so the distance it is handed is the two media's, each by
                // what it added; the mist carries no wind gain of its own, as the fog does not.
                float mistDistance;
                float4 mist = FishMistMarch(_WorldSpaceCameraPos.xyz, direction, maxDistance, jitter, mistDistance);
                if (mist.a < 0.9999)
                {
                    float mistAdded = 1.0 - mist.a;
                    float cloudAdded = mist.a * (1.0 - result.a);
                    float added = max(1e-5, mistAdded + cloudAdded);
                    cloudMotion = float2((mistDistance * mistAdded + cloudMotion.x * cloudAdded) / added, cloudMotion.y * cloudAdded / added);
                    result = float4(mist.rgb + mist.a * result.rgb, mist.a * result.a);
                }
                MarchOutput output;
                output.clouds = float4(result.rgb, result.a);
                // A debug view in place of the clouds (_FishCloudDiag.w, CloudDebugView), opaque.
                if (_FishCloudDiag.w > 0.5)
                {
                    output.clouds = FishCloudMarchDebug;
                }
                // In kilometres, so a half float holds the farthest sky ray (4.6 × the draw distance,
                // some 150 km) to a few metres at ten.
                output.motion = float2(cloudMotion.x * 0.001, cloudMotion.y);
                return output;
            }
            ENDHLSL
        }

        // ── 1: rebuild the clouds at the buffer's resolution, from this frame and the last ──
        // The steadying (FishCloudResolve.hlsl): a temporal upsampler — a tent over this frame's texels,
        // the history carried with each cloud's own drift, clipped to this frame's neighbourhood, and
        // blended in as a moving average. This pass is the fallback: where the platform runs
        // compute kernels well, FishCloudResolve.compute does the same arithmetic from groupshared
        // memory and this pass is not drawn. It stays for WebGL, GLES and WebGPU until those are
        // proven, and is exactly the reference the kernel is checked against — both call the same
        // FishCloudResolve, so neither can drift from the other.
        //
        // Two targets: the clouds (rgb scattered light, a transmittance), and how many frames stand
        // behind each pixel, so a pixel that has only just come into view takes this frame whole and one
        // that has settled takes it as one part in sixteen.
        Pass
        {
            Name "CloudTemporal"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "FishCloudResolve.hlsl"

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            struct Output
            {
                float4 clouds : SV_Target0;
                float weight : SV_Target1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            Output Frag(Varyings input)
            {
                float2 marched = max(1.0, _FishCloudJitter.zw);
                float2 perTexel = _FishCloudUpsample.xy / marched;     // this pass's pixels to a marched texel
                float rawHere = SampleSceneDepth(input.uv);
                float here = LinearEyeDepth(rawHere, _ZBufferParams);
                float3 camera = _WorldSpaceCameraPos.xyz;
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float3 direction = FishResolveRay(input.uv, camera);

                Output output;
                // Ground the camera looks down on from under the clouds has none in front of it:
                // one depth read and a height, where the steadying would otherwise read thirty-odd
                // textures to arrive at the same (0, 0, 0, 1).
                if (FishResolveBelowClouds(rawHere, FishResolveSeen(here, camera, direction, forward)))
                {
                    FishCloudResolved clear = FishResolveClear();
                    output.clouds = clear.clouds;
                    output.weight = clear.weight;
                    return output;
                }

                // This pixel on the grid the rays were cast on this frame. With the offset taken
                // away, texel (i, j) looked through (i + 0.5, j + 0.5), so the nearest is the floor.
                float2 onGrid = input.uv * marched - _FishCloudJitter.xy;
                int2 nearest = (int2)floor(onGrid);
                int2 last = (int2)marched - 1;
                float4 values[9];
                float theres[9];
                float2 ats[9];
                float2 motions[9];
                [unroll] for (int y = -1; y <= 1; y++)
                {
                    [unroll] for (int x = -1; x <= 1; x++)
                    {
                        int k = (y + 1) * 3 + (x + 1);
                        int2 texel = clamp(nearest + int2(x, y), int2(0, 0), last);
                        ats[k] = texel + 0.5;
                        values[k] = LOAD_TEXTURE2D(_FishCloudCurrent, texel);
                        motions[k] = LOAD_TEXTURE2D(_FishCloudCurrentMotion, texel).rg;
                        // The depth where that ray actually went: the same read at the same place
                        // the march made, so the two agree on what it stopped at.
                        float2 sampleUV = (ats[k] + _FishCloudJitter.xy) / marched;
                        theres[k] = LinearEyeDepth(SampleSceneDepth(sampleUV), _ZBufferParams);
                    }
                }
                FishCloudResolved resolved = FishCloudResolve(input.uv, rawHere, here, camera, direction, forward,
                    onGrid, marched, perTexel, values, theres, ats, motions, LinearEyeDepth(UNITY_RAW_FAR_CLIP_VALUE, _ZBufferParams));
                output.clouds = resolved.clouds;
                output.weight = resolved.weight;
                return output;
            }
            ENDHLSL
        }

        // ── 2: composite into the frame ──
        Pass
        {
            Name "CloudComposite"
            Blend One SrcAlpha            // scattered light added, what is behind kept by transmittance
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            // The fine ground map: the clouds, the mist and the god rays stay out of a cave (FishOpenAir).
            #include "Assets/FishMMO/Shaders/Surface/FishGroundMap.hlsl"

            TEXTURE2D(_FishCloudBuffer);
            SAMPLER(sampler_FishCloudBuffer);
            float4 _FishCloudComposite;     // xy one over the buffer's size, z 1 when the buffer is the screen's own size
            // The march's own target beside its clouds (pass 0's motion): x the mean distance of what each ray saw (km), 0
            // where it saw nothing. At the march's size; read by the nearest texel, never blended, so a cloud's distance is
            // never averaged with an empty texel's nothing.
            TEXTURE2D(_FishCloudCompositeMotion);

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // The sky is what no geometry was drawn on: a far ridge is close to it in distance and nothing like it to the clouds.
            bool CloudDepthIsSky(float rawDepth)
            {
                #if UNITY_REVERSED_Z
                    return rawDepth <= 1e-6;
                #else
                    return rawDepth >= 1.0 - 1e-6;
                #endif
            }

            // A buffer smaller than the screen, scaled up to one pixel (see Composite).
            float4 Upscale(float2 uv)
            {
                // A buffer smaller than the screen is scaled up here (a march at a sixteenth of the screen
                // rebuilds at a quarter of it). Each pixel takes the four nearest buffer texels, read
                // exactly, by their bilinear share and by whether each was built for what this pixel looks
                // at: the depth at the texel's own centre, which is where the steadying stood when it
                // rebuilt it. Every ray stops at the world, so a texel beside a post holds the sky ray's
                // answer, a long march full of scattered light, while the post's own pixels hold almost
                // none. Bilinear taps at offsets, weighed by the depth at the TAP (not at the texel the
                // tap mostly reads), blended the sky's texel in before any weight could keep it out: pale
                // blocks round every leaf against the sky at a low march (ScenePerfProbe).
                float2 size = rcp(_FishCloudComposite.xy);
                float rawHere = SampleSceneDepth(uv);
                float here = LinearEyeDepth(rawHere, _ZBufferParams);
                bool hereIsSky = CloudDepthIsSky(rawHere);
                float2 pos = uv * size - 0.5;
                int2 base = (int2)floor(pos);
                float2 f = pos - base;
                int2 last = (int2)size - 1;
                float4 sum = 0.0;
                float total = 0.0;
                float bestGap = 1e9;
                float4 best = float4(0.0, 0.0, 0.0, 1.0);
                float nearest = 1e9;
                float farthest = 0.0;
                float4 farValue = float4(0.0, 0.0, 0.0, 1.0);
                [unroll] for (int t = 0; t < 4; t++)
                {
                    int2 offset = int2(t & 1, t >> 1);
                    int2 texel = clamp(base + offset, int2(0, 0), last);
                    float rawThere = SampleSceneDepth((texel + 0.5) * _FishCloudComposite.xy);
                    float there = LinearEyeDepth(rawThere, _ZBufferParams);
                    bool thereIsSky = CloudDepthIsSky(rawThere);
                    float4 value = LOAD_TEXTURE2D(_FishCloudBuffer, texel);
                    float share = (offset.x ? f.x : 1.0 - f.x) * (offset.y ? f.y : 1.0 - f.y);
                    float gap = abs(there - here) / max(2.0, here * 0.06);
                    // Two far surfaces are one surface to the clouds, whatever the numbers say; a far surface and the sky are
                    // not. The sky's texel holds a whole march of lit cloud, and taken for the ridge in front of it that draws
                    // a pale band in the buffer's blocks along every skyline.
                    bool sameKind = thereIsSky == hereIsSky;
                    float same = sameKind ? max(saturate(1.0 - gap), saturate(min(there, here) / 4000.0)) : 0.0;
                    sum += value * share * same;
                    total += share * same;
                    if (sameKind && gap < bestGap)
                    {
                        bestGap = gap;
                        best = value;
                    }
                    nearest = min(nearest, there);
                    if (there > farthest && (hereIsSky || !thereIsSky))
                    {
                        farthest = there;
                        farValue = value;
                    }
                }
                if (total > 0.02)
                {
                    return sum / total;
                }
                // No texel shares this pixel's depth: a leaf or twig thinner than a texel against the sky,
                // or the sky through a gap in the leaves. The closest depth when it is close enough; a
                // pixel nearer than all of them (a leaf in front of the sky) stands in front of the clouds,
                // which add nothing to it; one farther than all (sky through the canopy) is the farthest's.
                if (bestGap < 3.0)
                {
                    return best;
                }
                // Sky seen through a tree, with every texel round it centred on a branch: those rays stopped at the branch and
                // report clear air, which left the bare sky dome shining through the crown under an overcast. The nearest texels
                // that did look at the sky say what is up there.
                if (hereIsSky)
                {
                    int reach = 3;
                    [loop] for (int ring = 0; ring < 3; ring++)
                    {
                        float4 skySum = 0.0;
                        float skyCount = 0.0;
                        [unroll] for (int sy = -1; sy <= 1; sy++)
                        {
                            [unroll] for (int sx = -1; sx <= 1; sx++)
                            {
                                int2 skyTexel = clamp(base + int2(sx, sy) * reach, int2(0, 0), last);
                                if (CloudDepthIsSky(SampleSceneDepth((skyTexel + 0.5) * _FishCloudComposite.xy)))
                                {
                                    skySum += LOAD_TEXTURE2D(_FishCloudBuffer, skyTexel);
                                    skyCount += 1.0;
                                }
                            }
                        }
                        if (skyCount > 0.0)
                        {
                            return skySum / skyCount;
                        }
                        reach *= 3;
                    }
                }
                return here < nearest ? float4(0.0, 0.0, 0.0, 1.0) : farValue;
            }

            float4 Composite(Varyings input)
            {
                // Pass 1 already rebuilt the clouds pixel for pixel, each from the samples that looked
                // at what that pixel looks at, so at the screen's own size there is nothing left to
                // do but read it. Filtered again here it would only blur what it rebuilt.
                float blur = _FishCloudComposite.w;
                // A buffer at the screen's own size is softened here; a smaller one after it is scaled up, below (bilinear
                // taps of a smaller buffer here pulled the sky's texels over every edge the upscale keeps apart).
                if (blur > 0.0 && _FishCloudComposite.z > 0.5)
                {
                    // Softened: a Gaussian of `blur` pixels over a three-by-three of bilinear taps (a
                    // five-pixel support at one pixel), each weighed by whether it looks at the same
                    // thing this pixel does, as the upscale below does — so the clouds lose their grain
                    // and the world's edges keep theirs. Colour and transmittance share the weights: the
                    // buffer is premultiplied, and a blur of it is still a cloud.
                    // In SCREEN pixels, whatever size the buffer is (a large screen's is capped smaller).
                    float2 step = (_ScreenParams.zw - 1.0) * blur;
                    float rawHereDepth = SampleSceneDepth(input.uv);
                    float hereDepth = LinearEyeDepth(rawHereDepth, _ZBufferParams);
                    float4 blurred = 0.0;
                    float blurWeight = 0.0;
                    [unroll] for (int by = -1; by <= 1; by++)
                    {
                        [unroll] for (int bx = -1; bx <= 1; bx++)
                        {
                            float2 at = input.uv + float2(bx, by) * step;
                            float rawThere = SampleSceneDepth(at);
                            float there = LinearEyeDepth(rawThere, _ZBufferParams);
                            float same = saturate(1.0 - abs(there - hereDepth) / max(12.0, hereDepth * 0.2));
                            same = max(same, saturate(min(there, hereDepth) / 4000.0));
                            same *= CloudDepthIsSky(rawThere) == CloudDepthIsSky(rawHereDepth) ? 1.0 : 0.0;
                            // exp(−d²/2σ²) at a one-step spacing of σ: 1, 0.61, 0.37.
                            float gauss = exp(-0.5 * (bx * bx + by * by));
                            float weight = gauss * same;
                            blurred += SAMPLE_TEXTURE2D_LOD(_FishCloudBuffer, sampler_FishCloudBuffer, at, 0) * weight;
                            blurWeight += weight;
                        }
                    }
                    return blurred / max(1e-4, blurWeight);
                }
                if (_FishCloudComposite.z > 0.5)
                {
                    return SAMPLE_TEXTURE2D_LOD(_FishCloudBuffer, sampler_FishCloudBuffer, input.uv, 0);
                }
                // A buffer smaller than the screen: scaled up, then softened as a screen-sized one is (Blur Pixels). The
                // softening used to run only on a screen-sized buffer, so with every tier rebuilding the clouds smaller than
                // the screen it never ran at all, and the march's grain and the tufts finer than a texel were drawn as they
                // came. Each tap here is one buffer texel read exactly, weighed as the upscale weighs its four — by the depth
                // at the texel's own centre, sky with sky — so the sky's texels are never pulled over a skyline, which is
                // what bilinear taps here once did (pale blocks round every leaf).
                float4 up = Upscale(input.uv);
                float softening = _FishCloudComposite.w;
                if (softening <= 0.0)
                {
                    return up;
                }
                float2 bufferSize = rcp(_FishCloudComposite.xy);
                int2 lastTexel = (int2)bufferSize - 1;
                float rawCentre = SampleSceneDepth(input.uv);
                float centre = LinearEyeDepth(rawCentre, _ZBufferParams);
                bool centreIsSky = CloudDepthIsSky(rawCentre);
                // A Gaussian of `softening` screen pixels (σ), read as five by five taps three quarters of σ apart, so no
                // pixel between them is skipped: a three-by-three spaced a whole σ apart drew a lattice of its own once
                // σ was wider than the march's texels, which is where the grain it is there to soften lies.
                float2 tapStep = (_ScreenParams.zw - 1.0) * softening * 0.75;
                float4 soft = up;
                float softWeight = 1.0;
                [unroll] for (int sy = -2; sy <= 2; sy++)
                {
                    [unroll] for (int sx = -2; sx <= 2; sx++)
                    {
                        if (sx == 0 && sy == 0)
                        {
                            continue;
                        }
                        float2 at = input.uv + float2(sx, sy) * tapStep;
                        int2 texel = clamp((int2)floor(at * bufferSize), int2(0, 0), lastTexel);
                        float rawThere = SampleSceneDepth((texel + 0.5) * _FishCloudComposite.xy);
                        float there = LinearEyeDepth(rawThere, _ZBufferParams);
                        bool sameKind = CloudDepthIsSky(rawThere) == centreIsSky;
                        float gap = abs(there - centre) / max(2.0, centre * 0.06);
                        float same = sameKind ? max(saturate(1.0 - gap), saturate(min(there, centre) / 4000.0)) : 0.0;
                        // exp(−d²/2σ²), the taps 0.75 σ apart.
                        float weight = exp(-0.5 * 0.5625 * (sx * sx + sy * sy)) * same;
                        soft += LOAD_TEXTURE2D(_FishCloudBuffer, texel) * weight;
                        softWeight += weight;
                    }
                }
                return soft / softWeight;
            }


            // What is falling, its colour, the shown rain and the base over the viewer: shared with the water (FishCloudFalling.hlsl).
            #include "Assets/FishMMO/Shaders/FishCloudFalling.hlsl"
            // The march's own globals this pass reads besides (FishCloudVolume.hlsl, which this pass does not include): the
            // ground map and the deck.
            float4 _FishCloudDeck;
            TEXTURE2D(_FishCloudTerrain);
            SAMPLER(sampler_FishCloudTerrain);
            float4 _FishCloudTerrainRect;
            // x/y/z the shell and the world's radius (m), w the low band's cover; the drawn distance (w, m); the air's
            // haze colour under the low cloud (rgb, SkySystem: dimmed by AirLightThrough) and its extinction by height.
            float4 _FishCloudLayer;
            float4 _FishCloudLodParams;
            float4 _FishCloudHaze;
            float4 _FishCloudAirExtinction;
            float4 _FishCloudAerosol;

            // The air between the camera and a point as one transmittance (luminance-weighted): this world's molecules and
            // haze, each thinning with its own scale height — FishCloudAirDepth's law (FishCloudVolume.hlsl), the one the
            // march hazes every cloud by, and FishWaterAirHaze's twin (FishWaterFog.hlsl), so far ground, far sea and far
            // cloud all go to the same colour by the same distance.
            float FishAerialThrough(float distance, float fromAltitude, float toAltitude)
            {
                float low = max(0.0, min(fromAltitude, toAltitude));
                float rise = abs(toAltitude - fromAltitude);
                float airHeight = max(100.0, _FishCloudAirExtinction.w);
                float hazeHeight = max(10.0, _FishCloudAerosol.y);
                float ra = rise / airHeight, rh = rise / hazeHeight;
                float airShare = exp(-low / airHeight) * (ra < 1e-3 ? 1.0 - 0.5 * ra : (1.0 - exp(-ra)) / ra);
                float hazeShare = exp(-low / hazeHeight) * (rh < 1e-3 ? 1.0 - 0.5 * rh : (1.0 - exp(-rh)) / rh);
                float3 depth = max(0.0, distance) * (_FishCloudAirExtinction.xyz * airShare + _FishCloudAerosol.x * hazeShare);
                return exp(-dot(depth, float3(0.2126, 0.7152, 0.0722)));
            }

            // How much of a sky ray's view the low deck would fill past where the march stops drawing it, 0..1. A deck is a
            // level sheet: in perspective its base runs down onto the horizon and never stops short of it. The march draws
            // it out to its draw distance and thins it away over the last three tenths, so under a heavy deck a strip of
            // bare dome showed between the deck's edge and the horizon. Past that distance the deck is behind
            // so much air that it is the haze's colour (the march fades its last stretch to exactly that), so the rest of
            // it is that colour by the low band's cover — none on a clear day, all under an overcast. The world's curve is
            // in: a ray at or below the level still reaches the base's height once the ground has curved away under it.
            float FishDeckBeyondDrawn(float3 direction)
            {
                if (_FishCloudLodParams.w <= 1.0)
                {
                    return 0.0;
                }
                float base = _FishCloudShear.z;
                float h = base - _WorldSpaceCameraPos.y;
                if (h <= 0.0)
                {
                    return 0.0;
                }
                float radius = max(10000.0, _FishCloudLayer.z);
                float dy = direction.y;
                float reach = radius * (sqrt(dy * dy + 2.0 * h / radius) - dy);
                float drawn = _FishCloudLodParams.w * (1.0 + max(0.0, base) / 2500.0);
                return saturate(_FishCloudLayer.w) * smoothstep(drawn * 0.7, drawn, reach);
            }

            // The ground under the camera as the march's rain hang measures heights from (FishSkyFallingFog): the ground map's
            // pooled ground, eased to sea level at the map's edge.
            float FishCompositeGround()
            {
                if (_FishCloudTerrainRect.w > 0.5 && _FishCloudDeck.z < 0.5)
                {
                    float2 uv = (_WorldSpaceCameraPos.xz - _FishCloudTerrainRect.xy) / max(1.0, _FishCloudTerrainRect.z);
                    float2 toEdge = min(uv, 1.0 - uv);
                    float inside = saturate(min(toEdge.x, toEdge.y) / 0.08);
                    return SAMPLE_TEXTURE2D_LOD(_FishCloudTerrain, sampler_FishCloudTerrain, saturate(uv), 0).a * inside;
                }
                return 0.0;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float4 clouds = Composite(input);
                float rawDepth = SampleSceneDepth(input.uv);
                float3 surface = ComputeWorldSpacePosition(input.uv, rawDepth, UNITY_MATRIX_I_VP);
                // What is falling, laid over the sky as the pipeline's distance fog lays it over every surface
                // (FishSkyFallingFog): a near-level sky ray crosses kilometres of it under the base, and without it the
                // deck stood unfogged right above ground fogged to the fog's colour, a hard edge along every ridge.
                // HERE, at the screen's own pixels and by this pixel's own depth — the depth the ground's fog is drawn
                // by — and not in the march: laid into the low-resolution buffer, the sky's texels held the fog and the
                // ridge's texels did not, and the upscale, which takes far ground and sky for one surface, swapped them
                // along every far ridge (a dotted bright line, bare sky round the silhouettes).
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 1e-6;
                #else
                    bool isSky = rawDepth >= 1.0 - 1e-6;
                #endif
                float3 toSurface = surface - GetCameraPositionWS();
                if (isSky)
                {
                    float deck = FishDeckBeyondDrawn(normalize(toSurface));
                    clouds = float4(clouds.rgb + clouds.a * deck * _FishCloudHaze.rgb, clouds.a * (1.0 - deck));
                }
                else
                {
                    clouds = FishCloudFallingInFront(clouds, SAMPLE_TEXTURE2D_LOD(_FishCloudCompositeMotion, sampler_PointClamp, input.uv, 0).x, toSurface, FishCompositeGround());
                    if (_FishCloudHaze.a > 0.0)
                    {
                        // The ground takes the same air as the clouds in front of it, behind the clouds: far land and sea
                        // go to the horizon's colour as the far cloud does, and meet it there with no seam.
                        float air = FishAerialThrough(length(toSurface), GetCameraPositionWS().y, surface.y);
                        clouds = float4(clouds.rgb + clouds.a * (1.0 - air) * _FishCloudHaze.rgb, clouds.a * air);
                    }
                }
                if (isSky)
                {
                    float fallingThrough = FishSkyFallingFog(normalize(toSurface), 100000.0, true, FishCompositeGround());
                    if (_WorldSpaceCameraPos.y < _FishCloudShear.z)
                    {
                        // Under the base the falling air is nearest, the deck beyond it: in front of the clouds.
                        clouds = float4(_FishSkyFogColor.rgb * (1.0 - fallingThrough) + fallingThrough * clouds.rgb, fallingThrough * clouds.a);
                    }
                    else
                    {
                        // In the deck or over it the falling air is below, past the cloud the ray goes through first: behind
                        // the clouds. In front, it drew a pale strip between the level and the ground across the inside of
                        // a cloud, where every direction should be the cloud's own grey.
                        clouds = float4(clouds.rgb + clouds.a * (1.0 - fallingThrough) * _FishSkyFogColor.rgb, clouds.a * fallingThrough);
                    }
                    // And the air in front of it all, as the ground and the sea take it (FishAerialThrough, after their own
                    // distance fog): out to where the ray reaches the low deck's base, under the deck's share of the sky —
                    // the open sky is the clear air's own colour already. In front of the deck, as the falling fog is: the
                    // deck is the farthest thing on the ray. So at the horizon the sky under a deck, the far sea and the
                    // far ground end on one colour, the haze, laid last over each.
                    float3 skyRay = normalize(toSurface);
                    float baseAbove = _FishCloudShear.z - _WorldSpaceCameraPos.y;
                    if (baseAbove > 0.0 && _FishCloudHaze.a > 0.0)
                    {
                        float radius = max(10000.0, _FishCloudLayer.z);
                        float reach = radius * (sqrt(skyRay.y * skyRay.y + 2.0 * baseAbove / radius) - skyRay.y);
                        float air = lerp(1.0, FishAerialThrough(min(reach, 200000.0), _WorldSpaceCameraPos.y, _FishCloudShear.z), saturate(_FishCloudLayer.w));
                        clouds = float4(clouds.rgb * air + (1.0 - air) * _FishCloudHaze.rgb, clouds.a * air);
                    }
                }
                return FishOpenAirFade(clouds, FishOpenAir(GetCameraPositionWS(), surface));
            }
            ENDHLSL
        }

        // ── 3: the shadow the clouds throw on the world ──
        Pass
        {
            Name "CloudShadow"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "FishCloudVolume.hlsl"

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // The cookie is a window in the light's own plane, because that is how the light reads
            // it: each texel is one ray through the clouds, and what it carries is what gets through.
            float4 Frag(Varyings input) : SV_Target
            {
                float3 toSun = _FishCloudSunDir.xyz;
                if (toSun.y < 0.02 || _FishCloudSunDir.w < 0.01)
                {
                    return 1.0;     // the sun is down: nothing to shadow
                }
                float2 offset = (input.uv - 0.5) * _FishCloudShadowArea.z;
                float3 origin = _FishCloudShadowOrigin.xyz + _FishCloudShadowRight.xyz * offset.x + _FishCloudShadowUp.xyz * offset.y;
                // Slide down that ray to the ground, so the march always starts under the clouds.
                origin -= toSun * (origin.y / max(0.02, toSun.y));
                // The same offset for every texel, on purpose. Each texel's depth is a handful of
                // samples, and with a random offset per texel the estimate differs texel to texel
                // wherever the cloud is translucent — which, at real extinction, is most of any
                // cloud. That variance is what the "scattered dots" were: not the shadow of anything,
                // just the error of the estimate, redrawn identically every frame. A shared offset
                // makes the error the same next door, so what is left is the shape of the cloud.
                float density = FishCloudShadowDepth(origin, toSun, (int)max(2.0, _FishCloudShadowArea.w), 0.5, _FishCloudShadowArea.x);
                // A cookie: 1 in full sun, darker under a cloud, never black — what the ground still
                // gets from the sky is the ambient term's job, not the cookie's. How dark is the
                // profile's shadow strength, which used to be handed to the presenter and then never
                // read: the slider did nothing and the floor was a constant.
                // A real optical depth, so the shadow of a heap is hard-edged and the shadow of a
                // wisp is faint. What gets through is the light that came straight through AND the
                // light scattered through (FishCloudGroundTransmission, Eddington): e^−τ alone was
                // only the first, and left the ground under any thick cloud black to the sun, when
                // about 15 % of it comes through a cumulus and a few per cent through a storm.
                // The strength is how much of that the cookie applies.
                float through = FishCloudGroundTransmission(density, toSun.y, _FishCloudLight.z);
                return saturate(lerp(1.0, through, saturate(_FishCloudShadowArea.y)));
            }
            ENDHLSL
        }
        // ── 4: light shafts from the sun, or from around a body eclipsing it ──
        Pass
        {
            Name "CloudGodRays"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_FishGodRaySource);
            SAMPLER(sampler_FishGodRaySource);
            TEXTURE2D(_FishGodRayClouds);
            SAMPLER(sampler_FishGodRayClouds);
            float4 _FishGodRayDir;      // xyz direction to the light, w unused
            float4 _FishGodRayParams;   // x falloff per screen height, y metres nearer than which the world is ignored, z reach (screen heights), w taps
            float4 _FishGodRayMask;     // x dark enough to block, y how soft that edge is, z eclipse 0..1
            float4 _FishGodRayAir;      // x medium 0..1, y metres of air that fill a shaft in, z/w cloud transmittance that blocks / passes
            float4x4 _FishGodRayVP;

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // How much of the light gets past this point of the frame, and whether the point says
            // anything at all. Cloud blocks by how little it lets through; the world blocks only
            // from far enough away to be a ridge and not a fence post, and anything nearer is left
            // out of the count — what stands behind it is unknown, and guessing is what drew rays
            // off every object.
            float Visible(float2 uv, float veil, out float known)
            {
                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 1e-6;
                #else
                    bool isSky = rawDepth >= 1.0 - 1e-6;
                #endif
                if (!isSky)
                {
                    float eye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    known = smoothstep(_FishGodRayParams.y * 0.5, _FishGodRayParams.y, eye);
                    return 0.0;
                }
                known = 1.0;
                // The cloud buffer's alpha is transmittance: 1 clear sky, 0 solid cloud. The clouds
                // are translucent, so the raw figure hardly moves between a gap and a cloud; the
                // contrast a shaft needs is drawn out of it here.
                float clear = SAMPLE_TEXTURE2D_LOD(_FishGodRayClouds, sampler_FishGodRayClouds, uv, 0).a;
                // Measured against the clearest sky in the frame and not against 1: fog and haze
                // veil the whole sky evenly, and an even veil interrupts nothing. Read as a blocker
                // it shut every shaft off at dawn and left only the darkening.
                float open = smoothstep(_FishGodRayAir.z, _FishGodRayAir.w, saturate(clear / veil));
                // A body in front of the light blocks it too, and a body has no depth to be found
                // by: it is simply dark against a bright sky. Only in an eclipse — a dusk sky is
                // dark everywhere and would otherwise block every shaft of the day's best hour.
                float3 colour = SAMPLE_TEXTURE2D_LOD(_FishGodRaySource, sampler_FishGodRaySource, uv, 0).rgb;
                float luminance = dot(colour, float3(0.2126, 0.7152, 0.0722));
                float lit = smoothstep(_FishGodRayMask.x, _FishGodRayMask.x + max(0.01, _FishGodRayMask.y), luminance);
                return open * lerp(1.0, lit, saturate(_FishGodRayMask.z));
            }

            // The clearest the sky gets anywhere in the frame: what "open" means today. Nine looks
            // across the picture, sky only — the clouds are not marched in front of near ground, so
            // the ground always reads clear and would hide any veil.
            float ClearestSky()
            {
                float clearest = 0.0;
                float found = 0.0;
                for (int y = 0; y < 3; y++)
                {
                    for (int x = 0; x < 3; x++)
                    {
                        float2 uv = float2(0.17 + 0.33 * x, 0.17 + 0.33 * y);
                        float rawDepth = SampleSceneDepth(uv);
                        #if UNITY_REVERSED_Z
                            bool isSky = rawDepth <= 1e-6;
                        #else
                            bool isSky = rawDepth >= 1.0 - 1e-6;
                        #endif
                        if (isSky)
                        {
                            clearest = max(clearest, SAMPLE_TEXTURE2D_LOD(_FishGodRayClouds, sampler_FishGodRayClouds, uv, 0).a);
                            found = 1.0;
                        }
                    }
                }
                // Floored, so a frame that is all cloud does not turn its thinnest cloud into a gap.
                return found > 0.5 ? max(0.35, clearest) : 1.0;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // Where the light sits on screen. Behind the camera, there are no shafts.
                float4 clip = mul(_FishGodRayVP, float4(_WorldSpaceCameraPos.xyz + _FishGodRayDir.xyz * 1e6, 1.0));
                if (clip.w <= 1e-5)
                {
                    return 0.0;
                }
                float2 light = clip.xy / clip.w * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    light.y = 1.0 - light.y;
                #endif

                // Aspect-correct, so distances are in screen heights and the reach is a circle.
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 scale = float2(aspect, 1.0);

                // The light may stand outside the frame. The shafts it throws into the frame are
                // still there, but less and less is known about what interrupts them, so they
                // fade with how far out it is and are gone by about half a screen.
                float2 outside = max(0.0, max(-light, light - 1.0)) * scale;
                float framed = 1.0 - smoothstep(0.0, 0.6, length(outside));
                if (framed <= 0.0)
                {
                    return 0.0;
                }

                float2 toLight = light - input.uv;
                float span = length(toLight * scale);
                float spread = span / max(1e-4, _FishGodRayParams.z);
                if (spread >= 1.0)
                {
                    return 0.0;      // too far from the light for a shaft to reach
                }

                // March toward the light, but only as far as the frame goes.
                float inFrame = 1.0;
                if (toLight.x > 1e-5) inFrame = min(inFrame, (1.0 - input.uv.x) / toLight.x);
                if (toLight.x < -1e-5) inFrame = min(inFrame, (0.0 - input.uv.x) / toLight.x);
                if (toLight.y > 1e-5) inFrame = min(inFrame, (1.0 - input.uv.y) / toLight.y);
                if (toLight.y < -1e-5) inFrame = min(inFrame, (0.0 - input.uv.y) / toLight.y);
                inFrame = saturate(inFrame);

                int taps = (int)max(4.0, _FishGodRayParams.w);
                float2 hop = toLight * inFrame / taps;
                float stride = span * inFrame / taps;
                float falloff = _FishGodRayParams.x;
                // A different start in every pixel turns the bands of a short march into grain,
                // which the half-resolution upsample then smooths away.
                float jitter = InterleavedGradientNoise(input.positionCS.xy, 0);

                float veil = ClearestSky();
                float sum = 0.0;
                float total = 0.0;
                float possible = 0.0;
                float lastSeen = 1.0;
                float lastKnown = 0.0;
                UNITY_LOOP
                for (int i = 0; i < taps; i++)
                {
                    float along = i + jitter;
                    float known;
                    float seen = Visible(input.uv + hop * along, veil, known);
                    float reach = exp(-falloff * stride * along) * stride;
                    float weight = reach * known;
                    sum += seen * weight;
                    total += weight;
                    possible += reach;
                    lastSeen = seen;
                    lastKnown = known;
                }
                // Past the frame's edge, what was last seen is taken to carry on: a bank of cloud
                // at the edge of the picture usually does.
                float reached = span * inFrame;
                float beyond = (exp(-falloff * reached) - exp(-falloff * span)) / max(1e-4, falloff) * lastKnown;
                sum += lastSeen * beyond;
                total += beyond;
                // With most of the way hidden behind something near, the few taps left decide the
                // answer and the jitter decides which taps they are: beside a box that was a grid of
                // dots in the cloud. The less of the way is known, the more the pixel's own sky
                // stands in — open sky is lit, cloud is not — which is smooth and nearly always right.
                float knownHere;
                float here = Visible(input.uv, veil, knownHere);
                here = lerp(1.0, here, knownHere);
                float trust = saturate(total / max(1e-5, possible + beyond) * 2.0);
                float lit = lerp(here, total > 1e-5 ? sum / total : here, trust);

                // Forward scattering: brightest looking toward the light, gone at the reach.
                float phase = pow(saturate(1.0 - spread * spread), 3.0);
                // No silhouettes in here. How much air stands in front of a pixel is a hard edge at
                // every object, and this buffer is half the screen's resolution: kept here, the edge
                // came back up as stair-steps of light spilt onto the object and notches cut in the
                // sky beside it. The composite applies it, at full resolution.
                float glow = _FishGodRayAir.x * phase * framed;
                // r: light the air scatters toward the eye where the sun reaches it.
                // g: the air that would have glowed and is in shadow — the dark lane beside the shaft.
                // The lanes keep clear of the light itself. Round the sun the frame's own glow is the
                // sunrise, and a lane drawn there does not read as a shadow, only as the glow missing.
                // The lane's depth does not follow the glow's falloff all the way: a shadow a long way
                // from the sun is still a shadow, and it is out there, against plain sky, that a
                // shaft is actually seen.
                float laneReach = _FishGodRayAir.x * sqrt(phase) * framed;
                float lane = laneReach * (1.0 - lit) * smoothstep(0.05, 0.25, spread);
                return float4(glow * lit, lane, 0.0, 1.0);
            }
            ENDHLSL
        }

        // ── 5: light the shafts and darken the lanes between them ──
        // The frame is kept by the alpha and added to by the colour. A shaft is seen as much by
        // the shadow beside it as by its own light, and light alone, added to a bright sky, only
        // ever made an even disc round the sun.
        Pass
        {
            Name "CloudGodRayComposite"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            // The fine ground map: no shafts over a cave's own air (FishOpenAir), as the clouds' composite.
            #include "Assets/FishMMO/Shaders/Surface/FishGroundMap.hlsl"

            TEXTURE2D(_FishGodRayBuffer);
            SAMPLER(sampler_FishGodRayBuffer);
            float4 _FishGodRayBuffer_TexelSize;
            float4 _FishGodRayColor;    // rgb tint, a intensity
            float4 _FishGodRayLane;     // x how dark a shadowed lane gets, 0..1
            float4 _FishGodRayAir;      // y metres of air that fill a shaft in

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // A tent over three by three of the buffer's texels. The gather is jittered so that a
                // short march shows as grain and not as bands, and the grain has to be taken out
                // here: four taps half a texel apart is only bilinear filtering, and left it in.
                float2 texel = _FishGodRayBuffer_TexelSize.xy;
                float2 rays = 0.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float weight = (2.0 - abs(x)) * (2.0 - abs(y)) / 16.0;
                        rays += SAMPLE_TEXTURE2D_LOD(_FishGodRayBuffer, sampler_FishGodRayBuffer, input.uv + float2(x, y) * texel, 0).rg * weight;
                    }
                }
                // How much air lies in front of this pixel to be lit or shadowed, read at the
                // screen's own resolution so an object's edge stays the object's edge. The sky has
                // all of it; a wall at arm's length has none.
                float rawDepth = SampleSceneDepth(input.uv);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 1e-6;
                #else
                    bool isSky = rawDepth >= 1.0 - 1e-6;
                #endif
                float air = isSky ? 1.0 : 1.0 - exp(-LinearEyeDepth(rawDepth, _ZBufferParams) / max(1.0, _FishGodRayAir.y));
                // Not in a cave's air: with no sky in view the gather takes every way as lit, and the air's
                // depth then glowed the far walls toward the sun and let them go dark as they were walked up to.
                float3 surface = ComputeWorldSpacePosition(input.uv, rawDepth, UNITY_MATRIX_I_VP);
                rays *= air * FishOpenAir(GetCameraPositionWS(), surface);
                // Rolled off so that however thick the air, the light arrives below 1: the display
                // clips (a tonemapper was tried and measured — URP's Neutral maps 1.0 to 0.63 and
                // took the brightness out of the whole frame), and added raw this reached white
                // across a quarter of the sky.
                float3 light = 1.0 - exp(-rays.r * _FishGodRayColor.rgb * _FishGodRayColor.a);
                // Screened on, not added: the frame gives way to the light by the light's own
                // brightness, so a bright sky does not push it over and the colour of the sunrise
                // survives into the glow instead of going to white. The lanes ride the same factor.
                float under = 1.0 - dot(light, float3(0.2126, 0.7152, 0.0722));
                float keep = under * (1.0 - saturate(rays.g * _FishGodRayLane.x));
                return float4(light, keep);
            }
            ENDHLSL
        }

        // ── 6: soften the shadow and end it at the window's edge ──
        // Last in the file on purpose: the passes are called by number, and anything put before the
        // light shafts would renumber them.
        // The sun is half a degree across, so the shadow of an edge a kilometre up is ten metres
        // soft on the ground; and the window is a square that follows the camera, whose last texel
        // a clamped lookup would otherwise smear out to the horizon as streaks.
        Pass
        {
            Name "CloudShadowSoften"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

            TEXTURE2D(_FishCloudShadowRaw);
            SAMPLER(sampler_FishCloudShadowRaw);
            float4 _FishCloudShadowRaw_TexelSize;
            float _FishCloudShadowFarDim;    // 1 − what the light gets through the cloud past the window

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 texel = _FishCloudShadowRaw_TexelSize.xy;
                float sum = 0.0;
                float total = 0.0;
                [unroll] for (int x = -2; x <= 2; x++)
                {
                    [unroll] for (int y = -2; y <= 2; y++)
                    {
                        float weight = (3.0 - abs(x)) * (3.0 - abs(y));
                        sum += SAMPLE_TEXTURE2D_LOD(_FishCloudShadowRaw, sampler_FishCloudShadowRaw, input.uv + float2(x, y) * texel, 0).r * weight;
                        total += weight;
                    }
                }
                float shadow = sum / total;
                float2 toEdge = min(input.uv, 1.0 - input.uv);
                float inside = saturate(min(toEdge.x, toEdge.y) / 0.06);
                // Out to the average past the window, not to full sun: the light carries no other
                // dimming for cloud, and the land beyond the window is under the same sky.
                return lerp(1.0 - _FishCloudShadowFarDim, shadow, inside);
            }
            ENDHLSL
        }


        // ── 7: what cloud stands over each patch of ground ──
        // Appended last, like everything after the shafts: the passes are called by number.
        // A top-down window round the camera, each texel one ray straight up through the same
        // volume the sky draws, carrying how much cloud it met (0 clear sky, 1 solid). Rain and
        // snow read it to fall only under cloud: they used to fall from the whole sky at once,
        // wherever the deck's gaps were, and a storm cell's rain stayed on after the cell had
        // drifted past because the amount was one number for the scene.
        Pass
        {
            Name "CloudOverhead"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "FishCloudVolume.hlsl"

            float4 _FishCloudOverheadDraw;   // xy the window's centre (world xz), z its size (m), w march steps
            float _FishCloudOverheadFrom;    // the height the columns are measured up from: the viewer's (m)

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 xz = _FishCloudOverheadDraw.xy + (input.uv - 0.5) * _FishCloudOverheadDraw.z;
                /* From the viewer's height, not the sea's: what can fall on you is the cloud ABOVE
                 * you. Measured from sea level, a deck below a mountain top still counted as cloud
                 * overhead and it rained up there out of a clear sky. Inside a deck the column starts
                 * where you stand; above its top it is empty. */
                float3 origin = float3(xz.x, _FishCloudOverheadFrom, xz.y);
                float texel = _FishCloudOverheadDraw.z / 256.0;
                float density = FishCloudShadowDepth(origin, float3(0.0, 1.0, 0.0), (int)max(2.0, _FishCloudOverheadDraw.w), 0.5, texel);
                return 1.0 - exp(-density);
            }
            ENDHLSL
        }
        // ── 8: the light volume: the cloud's density on a coarse grid round the camera, for the light march ──
        // Drawn into a band of tiles at a time (CloudLightVolume), each tile one slice of the grid; every pixel is the
        // field's own density at its texel's middle, so the light march's long segments read the same cloud.
        Pass
        {
            Name "CloudLightVolume"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "FishCloudVolume.hlsl"

            float4 _FishCloudLightBuildA;   // xy the grid's corner (world xz), z a texel (m), w texels a side
            float4 _FishCloudLightBuildB;   // x its floor (world y), y a slice (m), z slices, w tiles across

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            float Frag(Varyings input) : SV_Target
            {
                float n = _FishCloudLightBuildA.w;
                float2 pixel = floor(input.positionCS.xy);
                float2 tile = floor(pixel / n);
                float slice = tile.y * _FishCloudLightBuildB.w + tile.x;
                if (slice >= _FishCloudLightBuildB.z)
                {
                    return 0.0;
                }
                float2 inTile = pixel - tile * n + 0.5;
                float3 position = float3(_FishCloudLightBuildA.x + inTile.x * _FishCloudLightBuildA.z,
                    _FishCloudLightBuildB.x + (slice + 0.5) * _FishCloudLightBuildB.y,
                    _FishCloudLightBuildA.y + inTile.y * _FishCloudLightBuildA.z);
                float2 axis = FishCloudAxis();
                FishCloudField field = FishCloudFieldAt(position.xz - axis * FishCloudLean(position.y));
                float high01;
                return FishCloudDensity(position, 0.0, _FishCloudLightBuildA.z, field, false, high01);
            }
            ENDHLSL
        }

        // ── 9: the field's tiles: the tower lattice (x 0) or the formation noise (x 1) over one period of it ──
        // Drawn once a world (CloudFieldTiles), read with a wrapping fetch in place of working either out per sample.
        Pass
        {
            Name "CloudFieldTile"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "FishCloudVolume.hlsl"

            float4 _FishCloudTileBuild;   // x which tile (0 tower, 1 formation noise), y texels a side

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            float Frag(Varyings input) : SV_Target
            {
                float2 uv = (floor(input.positionCS.xy) + 0.5) / max(1.0, _FishCloudTileBuild.y);
                if (_FishCloudTileBuild.x < 0.5)
                {
                    return FishCloudTowerAnalytic(uv * _FishCloudColumn.y * max(1.0, _FishCloudColumn.z));
                }
                return FishCloudMesoNoiseAnalytic(uv * _FishCloudMesoParams.y * max(1.0, _FishCloudMesoParams.z));
            }
            ENDHLSL
        }

        // ── 10: the far band, in four slices, one marched a frame ──
        // Two thirds of a fair sky's march was cloud past ten kilometres (ScenePerfProbe), and the march is
        // as slow as its longest rays: marching a quarter of the texels in turn saved nothing, since each still walked
        // the whole far band. So the far band is cut into four slices by distance (_FishCloudFarBounds) and every texel
        // marches ONE of them a frame, in turn — every ray a quarter as long, and all the GPU's threads in step. Each
        // slice is kept with the view it was drawn with (_FishCloudFarVP) and fetched back along the texel's direction
        // (at infinity: a camera moving at 50 m/s shifts a cloud five kilometres off by under a pixel in three frames);
        // where it cannot be — off that view's screen, its ray now ending elsewhere — it is marched at once. A slice
        // behind a near band and nearer slices that already let nothing through is not marched at all. Writes near and
        // far together, which the steadying reads in place of pass 0's march. Distant clouds may be
        // softer for this.
        Pass
        {
            Name "CloudFarBand"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            // Vulkan through DXC: the whole march is inlined here as in pass 0 (see there).
            #pragma use_dxc vulkan

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            // Kept for later frames: the flash is added where they are drawn (FishCloudFlashLight), not baked in.
            #define FISH_CLOUD_FLASH_LATER
            // The far band's eight slices put it over the 32 texture parameters Unity's WebGPU backend lets one program
            // bind, and a program over that takes the whole shader with it in the browser. So this pass leaves out two
            // reads that cannot change what it draws (see FISH_CLOUD_FAR_BAND where they are read).
            #define FISH_CLOUD_FAR_BAND
            #include "FishCloudVolume.hlsl"
            #include "FishCloudPhase.hlsl"

            float4 _FishCloudMarchParams;
            float4 _FishCloudJitter;
            float4x4 _FishCloudInverseVP;
            float4 _FishCloudOptions;
            float4 _FishCloudFarBand;           // x where the far band begins (m), z the slice marched this frame
            float4 _FishCloudFarBounds;         // x, y, z where slices 1, 2, 3 begin (m); w where slice 3 ends (0: the ray's end)
            float4 _FishCloudFarValid;          // 1 for each slice kept from an earlier frame
            float4x4 _FishCloudFarVP[4];        // the view each slice was drawn with
            TEXTURE2D(_FishCloudFar0); TEXTURE2D(_FishCloudFar1); TEXTURE2D(_FishCloudFar2); TEXTURE2D(_FishCloudFar3);
            TEXTURE2D(_FishCloudFarInfo0); TEXTURE2D(_FishCloudFarInfo1); TEXTURE2D(_FishCloudFarInfo2); TEXTURE2D(_FishCloudFarInfo3);
            TEXTURE2D(_FishCloudNear);          // pass 0's near band: rgb, a transmittance
            TEXTURE2D(_FishCloudNearMotion);    // x its mean distance (km), y its wind gain
            SAMPLER(sampler_linear_clamp);
            SAMPLER(sampler_point_clamp);

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // Pass 0's, exactly: the same rays and phases.
            float3 RayFor(float2 uv)
            {
                float4 clip = float4(uv * 2.0 - 1.0, 1.0, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                    clip.y = -clip.y;
                #endif
                float4 world = mul(_FishCloudInverseVP, clip);
                return normalize(world.xyz / world.w - _WorldSpaceCameraPos.xyz);
            }

            float Jitter(float2 pixel, float frame)
            {
                float3 magic = float3(0.06711056, 0.00583715, 52.9829189);
                return frac(magic.z * frac(dot(pixel + frame * 5.588238, magic.xy)));
            }

            struct FarOutput
            {
                float4 clouds : SV_Target0;     // near and far together: rgb, a transmittance
                float2 motion : SV_Target1;     // x their mean distance (km), y their mean wind gain
                float4 slice : SV_Target2;      // this frame's slice: rgb, a transmittance
                float4 info : SV_Target3;       // x its mean distance (km), y its wind gain, z where the ray ends (km), w 1 when real
            };

            float4 FarSlice(int j, float2 uv)
            {
                return j == 0 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFar0, sampler_linear_clamp, uv, 0)
                    : j == 1 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFar1, sampler_linear_clamp, uv, 0)
                    : j == 2 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFar2, sampler_linear_clamp, uv, 0)
                    : SAMPLE_TEXTURE2D_LOD(_FishCloudFar3, sampler_linear_clamp, uv, 0);
            }

            float4 FarSliceInfo(int j, float2 uv)
            {
                return j == 0 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFarInfo0, sampler_point_clamp, uv, 0)
                    : j == 1 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFarInfo1, sampler_point_clamp, uv, 0)
                    : j == 2 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFarInfo2, sampler_point_clamp, uv, 0)
                    : SAMPLE_TEXTURE2D_LOD(_FishCloudFarInfo3, sampler_point_clamp, uv, 0);
            }

            // Whether a kept slice holds for this ray: it was real, and either its ray ended where this one does or
            // both ran past the slice's far end — the depth then had no say in it.
            bool FarSliceHolds(float4 info, float endKm, float toKm)
            {
                return info.w > 0.5 && (abs(info.z - endKm) <= 0.05 * endKm + 0.05 || (info.z >= toKm && endKm >= toKm));
            }

            // A kept slice along this direction: the texel it fell on, or failing that one beside it. The jitter takes
            // the texels at a leaf's edge from sky to leaf and back, and those at a cloud's edge from behind it to clear;
            // marching each such slice again made whole groups of threads wait on the few that did (4.6 % of the sky's
            // pixels cost 2.7 ms in a fair sky). A neighbouring direction stands for a cloud kilometres off.
            bool FarFetch(int j, float2 thenUV, float endKm, float toKm, out float4 slice, out float2 motion)
            {
                slice = float4(0.0, 0.0, 0.0, 1.0);
                motion = float2(0.0, 0.0);
                float4 info = FarSliceInfo(j, thenUV);
                if (FarSliceHolds(info, endKm, toKm))
                {
                    slice = FarSlice(j, thenUV);
                    motion = info.xy;
                    return true;
                }
                // The four beside it, then the four corners and the four two away: a gap between leaves is often a
                // texel or two of sky with leaf all round it.
                float2 step = 1.0 / max(1.0, _FishCloudJitter.zw);
                float2 offsets[12] = { float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1),
                    float2(1, 1), float2(-1, 1), float2(1, -1), float2(-1, -1),
                    float2(2, 0), float2(-2, 0), float2(0, 2), float2(0, -2) };
                UNITY_LOOP
                for (int n = 0; n < 12; n++)
                {
                    float2 at = thenUV + offsets[n] * step;
                    float4 near = FarSliceInfo(j, at);
                    if (all(at >= 0.0) && all(at <= 1.0) && FarSliceHolds(near, endKm, toKm))
                    {
                        // The texel itself, not a blend that may reach into the one that failed.
                        slice = j == 0 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFar0, sampler_point_clamp, at, 0)
                            : j == 1 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFar1, sampler_point_clamp, at, 0)
                            : j == 2 ? SAMPLE_TEXTURE2D_LOD(_FishCloudFar2, sampler_point_clamp, at, 0)
                            : SAMPLE_TEXTURE2D_LOD(_FishCloudFar3, sampler_point_clamp, at, 0);
                        motion = near.xy;
                        return true;
                    }
                }
                return false;
            }

            FarOutput Frag(Varyings input)
            {
                FarOutput output;
                int2 texel = int2(input.positionCS.xy);
                float4 nearBand = LOAD_TEXTURE2D(_FishCloudNear, texel);
                float2 nearMotion = LOAD_TEXTURE2D(_FishCloudNearMotion, texel).xy;
                output.clouds = nearBand;
                output.motion = nearMotion;
                output.slice = float4(0.0, 0.0, 0.0, 1.0);

                float2 uv = input.uv + _FishCloudJitter.xy / max(1.0, _FishCloudJitter.zw);
                float3 direction = RayFor(uv);
                float rawDepth = SampleSceneDepth(uv);
                float depth = LinearEyeDepth(rawDepth, _ZBufferParams);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 1e-6;
                #else
                    bool isSky = rawDepth >= 1.0 - 1e-6;
                #endif
                float maxDistance = isSky ? _FishCloudMarchParams.w * 4.6 : depth / max(1e-4, dot(direction, -UNITY_MATRIX_V[2].xyz));
                float endKm = maxDistance * 0.001;
                output.info = float4(0.0, 0.0, endKm, 1.0);
                float band = _FishCloudFarBand.x;
                if (band <= 0.0 || maxDistance <= band)
                {
                    return output;
                }

                float jitter = FishCloudRayPhase(input.positionCS.xy);
                jitter = _FishCloudDiag.x > 0.5 ? 0.5 : jitter;
                float2 pixel = input.positionCS.xy;
                float2 lightSeed = frac(float2(frac(dot(pixel, float2(0.7548777, 0.5698403))), Jitter(pixel.yx, 0.0))
                    + _FishCloudOptions.w * float2(1.0, 1.6180340));

                // w: where the band ends (m) when the far imposter takes over past it; 0 runs slice 3 to the ray's end.
                float bounds[5] = { band, _FishCloudFarBounds.x, _FishCloudFarBounds.y, _FishCloudFarBounds.z, _FishCloudFarBounds.w > 0.0 ? _FishCloudFarBounds.w : 1e9 };
                int marching = (int)_FishCloudFarBand.z;
                float3 light = nearBand.rgb;
                float through = nearBand.a;
                float weight = 1.0 - nearBand.a;
                float2 motionSum = nearMotion * weight;
                int marchedSlices = 0;
                UNITY_LOOP
                for (int j = 0; j < 4; j++)
                {
                    float from = bounds[j];
                    float to = min(maxDistance, bounds[j + 1]);
                    float4 slice = float4(0.0, 0.0, 0.0, 1.0);
                    float2 sliceMotion = float2(0.0, 0.0);
                    bool fresh = false;
                    if (to > from)
                    {
                        bool kept = false;
                        if (j != marching && _FishCloudFarValid[j] > 0.5)
                        {
                            float4 then = mul(_FishCloudFarVP[j], float4(direction, 0.0));
                            float2 thenUV = then.xy / max(1e-5, then.w) * 0.5 + 0.5;
                            #if UNITY_UV_STARTS_AT_TOP
                                thenUV.y = 1.0 - thenUV.y;
                            #endif
                            if (then.w > 1e-5 && all(thenUV >= 0.0) && all(thenUV <= 1.0))
                            {
                                kept = FarFetch(j, thenUV, endKm, to * 0.001, slice, sliceMotion);
                            }
                        }
                        // Marched: this frame's slice, or one that could not be fetched — unless nothing of it would
                        // get through what lies in front. (Probe diagnostics, `cloud:fieldskip`: 262144 marches nothing,
                        // what the pass costs besides; 524288 marches only this frame's slice, to time one alone.)
                        bool probeSkip = _FishCloudFieldSkip == 262144.0 || (_FishCloudFieldSkip == 524288.0 && j != marching);
                        if (!kept && through > 0.02 && !probeSkip)
                        {
                            float cloudDistance;
                            float2 cloudMotion;
                            FishCloudMarchFrom = from;
                            FishCloudMarchWhole = maxDistance;
                            FishCloudRainHangScale = 1.0;
                            slice = FishCloudMarch(_WorldSpaceCameraPos.xyz, direction, to, jitter, lightSeed,
                                (int)_FishCloudMarchParams.x, _FishCloudMarchParams.y, cloudDistance, cloudMotion);
                            FishCloudMarchFrom = 0.0;
                            FishCloudMarchWhole = -1.0;
                            sliceMotion = float2(cloudMotion.x * 0.001, cloudMotion.y);
                            fresh = true;
                            marchedSlices++;
                        }
                    }
                    if (j == marching)
                    {
                        output.slice = slice;
                        // Not marched (behind what is opaque, or past the ray's end): not to be fetched back as real.
                        output.info = float4(sliceMotion, endKm, fresh || to <= from ? 1.0 : 0.0);
                    }
                    float added = through * (1.0 - slice.a);
                    // This frame's lightning on it: the slice was marched without (FISH_CLOUD_FLASH_LATER). Dimmed by the
                    // air as far as its cloud's mean distance (km), or the middle of the slice where it has none.
                    float flashAt = sliceMotion.x > 0.0 ? sliceMotion.x * 1000.0 : 0.5 * (from + max(from, to));
                    light += through * (slice.rgb + FishCloudFlashLight(1.0 - slice.a, direction, flashAt));
                    motionSum += sliceMotion * added;
                    weight += added;
                    through *= slice.a;
                }
                output.clouds = float4(light, through);
                output.motion = weight > 1e-5 ? motionSum / weight : nearMotion;
                // Probe diagnostic (`cloud:fieldskip=131072`): how many slices this texel marched this frame — green one,
                // yellow two, red three or four, blue none.
                if (_FishCloudFieldSkip == 131072.0)
                {
                    output.clouds = marchedSlices == 0 ? float4(0.0, 0.0, 1.0, 0.0) : marchedSlices == 1 ? float4(0.0, 1.0, 0.0, 0.0)
                        : marchedSlices == 2 ? float4(1.0, 1.0, 0.0, 0.0) : float4(1.0, 0.0, 0.0, 0.0);
                }
                return output;
            }
            ENDHLSL
        }

        // ── 11: the far imposter, built: a band of rows of the next panorama of the clouds past the far band's start ──
        // Each texel is a direction from the camera, marched as the far band marches it (the same march, the same light),
        // in three layers by distance. The panorama being built is not the one on screen (FishCloudsFeature keeps three:
        // the two newest whole ones, faded between, and this one): a texel marched this sweep is blended with what the
        // newest whole panorama holds there, so each sweep's ray phase averages with the last few; one not marched (off
        // the view, three sweeps in four) is carried over from it. Both are fetched where that cloud stood when the newest
        // panorama was begun — the wind and the camera both move between sweeps — so the panorama is all of one moment:
        // the one it was begun at. Targets 0–2 the layers' light (rgb), target 3 their transmittance (rgb).
        Pass
        {
            Name "CloudFarImposterUpdate"
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            // Vulkan through DXC: the whole march is inlined here as in pass 0 (see there).
            #pragma use_dxc vulkan

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            // Kept for later frames: the flash is added where they are drawn (FishCloudFlashLight), not baked in.
            #define FISH_CLOUD_FLASH_LATER
            #include "FishCloudVolume.hlsl"
            #include "FishCloudPhase.hlsl"

            float4 _FishCloudMarchParams;
            float4 _FishCloudJitter;
            float4x4 _FishCloudInverseVP;
            float4 _FishCloudOptions;
            // The far imposter (FishCloudsFeature, FarImposter): x its size (texels), y the first row drawn this frame,
            // z how much of this refresh is kept over what the texel held (1: all of it), w the refresh count.
            float4 _FishCloudImposter;
            // x where it begins (the far band's start, m), y and z where its second and third layers begin (m).
            float4 _FishCloudImposterBounds;
            // xyz the camera's forward, w the cosine of the view's half-diagonal and a margin: a direction inside it is
            // refreshed every sweep, one outside only every fourth (w −2 while the imposter is first filled: all of it).
            float4 _FishCloudImposterView;
            // Each layer's distance, standing for where its cloud is (m): the shifts below move a cloud by metres, and a
            // direction is turned by them as far as a cloud that far away is. w the build's step count (0: the tier's).
            float4 _FishCloudImposterDepths;
            // xyz what to add to a layer's point (its direction times its distance) to march the cloud that was there when
            // this panorama was begun: where the wind has carried it since, less how far the camera has gone. w how many sweeps
            // apart a direction off the view is marched (FishCloudsFeature.ImposterOffViewEvery; below 1, 4).
            float4 _FishCloudImposterWarp;
            // xyz the same into the newest whole panorama: where a cloud of this one's moment stood at that one's.
            // w 1 when there is one to carry from (0 while the first is filled: everything is marched).
            float4 _FishCloudImposterCarry;
            // The soft hand-over from the near band (pass 0's): x where it begins (the imposter's start, m), y where it ends
            // (no further than x: none); the first layer's cloud thickens from nothing across it, as the near band's thins.
            float4 _FishCloudHandover;
            TEXTURE2D(_FishCloudImposterSrcNear);
            TEXTURE2D(_FishCloudImposterSrcMid);
            TEXTURE2D(_FishCloudImposterSrcFar);
            TEXTURE2D(_FishCloudImposterSrcThrough);
            SAMPLER(sampler_linear_clamp);

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // Octahedral map of the whole sphere, y up: the upper hemisphere is the inner diamond.
            float2 FishOctEncode(float3 n)
            {
                n /= abs(n.x) + abs(n.y) + abs(n.z);
                float2 p = n.xz;
                if (n.y < 0.0)
                {
                    p = (1.0 - abs(p.yx)) * float2(p.x >= 0.0 ? 1.0 : -1.0, p.y >= 0.0 ? 1.0 : -1.0);
                }
                return p * 0.5 + 0.5;
            }

            float3 FishOctDecode(float2 uv)
            {
                float2 f = uv * 2.0 - 1.0;
                float3 n = float3(f.x, 1.0 - abs(f.x) - abs(f.y), f.y);
                float t = saturate(-n.y);
                n.x += n.x >= 0.0 ? -t : t;
                n.z += n.z >= 0.0 ? -t : t;
                return normalize(n);
            }

            // Lowest a direction the imposter keeps may look: below it is the ground from anywhere a player stands; the
            // margin keeps a deck under a summit (a cloud 1 km down, 3 km off, is 18 degrees down).
            #define FISH_IMPOSTER_LOWEST -0.3

            struct UpdateOutput
            {
                float4 near : SV_Target0;
                float4 mid : SV_Target1;
                float4 far : SV_Target2;
                float4 through : SV_Target3;
            };

            UpdateOutput Frag(Varyings input)
            {
                float2 texel = input.positionCS.xy;
                float size = max(1.0, _FishCloudImposter.x);
                float3 direction = FishOctDecode(texel / size);
                UpdateOutput output;
                // Nothing well under the horizon is kept: clear, as the panorama was cleared. Every texel of the band is
                // written, never discarded — the panorama being built held a sweep two back, not this one's last.
                if (direction.y < FISH_IMPOSTER_LOWEST)
                {
                    output.near = float4(0.0, 0.0, 0.0, 1.0);
                    output.mid = float4(0.0, 0.0, 0.0, 1.0);
                    output.far = float4(0.0, 0.0, 0.0, 1.0);
                    output.through = float4(1.0, 1.0, 1.0, 1.0);
                    return output;
                }
                float depths[3] = { _FishCloudImposterDepths.x, _FishCloudImposterDepths.y, _FishCloudImposterDepths.z };

                // What the newest whole panorama has for each layer, fetched where that layer's cloud stood then.
                bool carry = _FishCloudImposterCarry.w > 0.5;
                float3 oldLight[3] = { float3(0.0, 0.0, 0.0), float3(0.0, 0.0, 0.0), float3(0.0, 0.0, 0.0) };
                float3 oldThrough = float3(1.0, 1.0, 1.0);
                if (carry)
                {
                    float2 at0 = FishOctEncode(normalize(direction * depths[0] + _FishCloudImposterCarry.xyz));
                    float2 at1 = FishOctEncode(normalize(direction * depths[1] + _FishCloudImposterCarry.xyz));
                    float2 at2 = FishOctEncode(normalize(direction * depths[2] + _FishCloudImposterCarry.xyz));
                    oldLight[0] = SAMPLE_TEXTURE2D_LOD(_FishCloudImposterSrcNear, sampler_linear_clamp, at0, 0).rgb;
                    oldLight[1] = SAMPLE_TEXTURE2D_LOD(_FishCloudImposterSrcMid, sampler_linear_clamp, at1, 0).rgb;
                    oldLight[2] = SAMPLE_TEXTURE2D_LOD(_FishCloudImposterSrcFar, sampler_linear_clamp, at2, 0).rgb;
                    oldThrough = float3(SAMPLE_TEXTURE2D_LOD(_FishCloudImposterSrcThrough, sampler_linear_clamp, at0, 0).r,
                        SAMPLE_TEXTURE2D_LOD(_FishCloudImposterSrcThrough, sampler_linear_clamp, at1, 0).g,
                        SAMPLE_TEXTURE2D_LOD(_FishCloudImposterSrcThrough, sampler_linear_clamp, at2, 0).b);
                }

                // Only what a player can see is worth marching often: away from the view only every fourth sweep — the
                // panorama is the whole sphere, the screen a fifteenth of it. The rest is carried, moved with the wind.
                // How many sweeps apart the directions off the view are marched: _FishCloudImposterWarp.w (4 when unset).
                float offView = _FishCloudImposterWarp.w >= 1.0 ? _FishCloudImposterWarp.w : 4.0;
                bool inView = dot(direction, _FishCloudImposterView.xyz) >= _FishCloudImposterView.w;
                if (carry && !inView && fmod(_FishCloudImposter.w, offView) > 0.5)
                {
                    output.near = float4(oldLight[0], 1.0);
                    output.mid = float4(oldLight[1], 1.0);
                    output.far = float4(oldLight[2], 1.0);
                    output.through = float4(oldThrough, 1.0);
                    return output;
                }

                float3 origin = _WorldSpaceCameraPos.xyz;
                float skyEnd = _FishCloudMarchParams.w * 4.6;
                float cycle = _FishCloudImposter.w;
                // A new phase for this texel each refresh, from a pattern with no lattice (the rays' own blue noise):
                // the blend averages them as the steadying averages the screen's.
                float jitter = frac(FishCloudRayPhase(texel) + cycle * 0.6180340);
                jitter = _FishCloudDiag.x > 0.5 ? 0.5 : jitter;
                float2 lightSeed = frac(float2(frac(dot(texel, float2(0.7548777, 0.5698403))), FishCloudIgn(texel.yx))
                    + cycle * float2(0.6180340, 0.7548777));
                float bounds[4] = { _FishCloudImposterBounds.x, _FishCloudImposterBounds.y, _FishCloudImposterBounds.z, skyEnd };
                float4 layer[3];
                // Its own texel's cone, not the screen pixel's: no eddy or edge finer than the panorama can show.
                FishCloudPixelCone = max(_FishCloudLodParams.x, _FishCloudImposterCone);
                // Its own step count (_FishCloudImposterDepths.w, FarImposterStepScale times the tier's; unset, the tier's): a texel
                // is marched once a sweep and kept for seconds, so it can afford finer steps than the screen's march, and the grain
                // a ray's phase leaves in it is not averaged away by the steadying as the screen's is — only by the blend of sweeps.
                int imposterSteps = (int)(_FishCloudImposterDepths.w > 0.0 ? _FishCloudImposterDepths.w : _FishCloudMarchParams.x);
                // The hand-over's end for the first layer (none past the layer itself).
                float handoverEnd = min(_FishCloudHandover.y, bounds[1]);
                // A loop, not unrolled: three whole marches unrolled is more than the compiler will take.
                UNITY_LOOP
                for (int j = 0; j < 3; j++)
                {
                    float cloudDistance;
                    float2 cloudMotion;
                    // Marched now, toward where the cloud this texel shows at the panorama's moment has gone since.
                    float3 marchDirection = normalize(direction * depths[j] + _FishCloudImposterWarp.xyz);
                    FishCloudMarchFrom = bounds[j];
                    FishCloudMarchWhole = skyEnd;
                    FishCloudRainHangScale = 1.0;
                    FishCloudMarchFade = j == 0 && handoverEnd > bounds[0] ? float4(bounds[0], handoverEnd, 0.0, 0.0) : float4(0.0, 0.0, 0.0, 0.0);
                    layer[j] = FishCloudMarch(origin, marchDirection, bounds[j + 1], jitter, lightSeed,
                        imposterSteps, _FishCloudMarchParams.y, cloudDistance, cloudMotion);
                }
                FishCloudMarchFrom = 0.0;
                FishCloudMarchWhole = -1.0;
                FishCloudMarchFade = float4(0.0, 0.0, 0.0, 0.0);
                FishCloudPixelCone = 0.0;
                float keep = carry ? _FishCloudImposter.z : 1.0;
                output.near = float4(lerp(oldLight[0], layer[0].rgb, keep), 1.0);
                output.mid = float4(lerp(oldLight[1], layer[1].rgb, keep), 1.0);
                output.far = float4(lerp(oldLight[2], layer[2].rgb, keep), 1.0);
                output.through = float4(lerp(oldThrough, float3(layer[0].a, layer[1].a, layer[2].a), keep), 1.0);
                return output;
            }
            ENDHLSL
        }

        // ── 12: the far imposter, laid behind the near band: what pass 10 does by marching, read off the panorama ──
        Pass
        {
            Name "CloudFarImposter"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "FishCloudVolume.hlsl"
            #include "FishCloudPhase.hlsl"

            float4 _FishCloudMarchParams;
            float4 _FishCloudJitter;
            float4x4 _FishCloudInverseVP;
            float4 _FishCloudOptions;
            // The far imposter (FishCloudsFeature, FarImposter): x its size (texels), y the first row drawn this frame,
            // z how much of this refresh is kept over what the texel held (1: all of it), w the refresh count.
            float4 _FishCloudImposter;
            // x where it begins (the far band's start, m), y and z where its second and third layers begin (m), w where the
            // clouds stop being drawn (m; 0: worked out here as before).
            float4 _FishCloudImposterBounds;
            // Each layer's distance, standing for where its cloud is (m), as the build has it.
            float4 _FishCloudImposterDepths;
            // xyz what to add to a layer's point (its direction times its distance) to find, in the newer panorama, the
            // cloud that is there now: back along the wind since that panorama's moment, plus how far the camera has gone.
            // w how far the fade has come from the older panorama to the newer (1: the newer alone).
            float4 _FishCloudImposterShift;
            // xyz the same for the older panorama.
            float4 _FishCloudImposterOldShift;

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                output.uv = GetFullScreenTriangleTexCoord(input.vertexID);
                return output;
            }

            // Octahedral map of the whole sphere, y up: the upper hemisphere is the inner diamond.
            float2 FishOctEncode(float3 n)
            {
                n /= abs(n.x) + abs(n.y) + abs(n.z);
                float2 p = n.xz;
                if (n.y < 0.0)
                {
                    p = (1.0 - abs(p.yx)) * float2(p.x >= 0.0 ? 1.0 : -1.0, p.y >= 0.0 ? 1.0 : -1.0);
                }
                return p * 0.5 + 0.5;
            }

            float3 FishOctDecode(float2 uv)
            {
                float2 f = uv * 2.0 - 1.0;
                float3 n = float3(f.x, 1.0 - abs(f.x) - abs(f.y), f.y);
                float t = saturate(-n.y);
                n.x += n.x >= 0.0 ? -t : t;
                n.z += n.z >= 0.0 ? -t : t;
                return normalize(n);
            }

            // The newer whole panorama, and the older one it is fading in over. Names of their own, not pass 11's: a
            // material's textures are read when the frame's commands run, and pass 11 binds the newer one as its source.
            TEXTURE2D(_FishCloudImposterNear);
            TEXTURE2D(_FishCloudImposterMid);
            TEXTURE2D(_FishCloudImposterFar);
            TEXTURE2D(_FishCloudImposterThrough);
            TEXTURE2D(_FishCloudImposterOldNear);
            TEXTURE2D(_FishCloudImposterOldMid);
            TEXTURE2D(_FishCloudImposterOldFar);
            TEXTURE2D(_FishCloudImposterOldThrough);
            // What lies in front: pass 0's near band, or the far band laid behind it. Not _FishCloudNear: the far band reads
            // that, and a material's textures are read when the frame's commands run, so two passes binding one name in a
            // frame both saw the last binding — the far band read its own target and the frame came out black.
            TEXTURE2D(_FishCloudImposterFront);         // rgb, a transmittance
            TEXTURE2D(_FishCloudImposterFrontMotion);   // x its mean distance (km), y its wind gain
            SAMPLER(sampler_linear_clamp);

            struct FarOutput
            {
                float4 clouds : SV_Target0;     // near and far together: rgb, a transmittance
                float2 motion : SV_Target1;     // x their mean distance (km), y their mean wind gain
            };

            float3 RayFor(float2 uv)
            {
                float4 clip = float4(uv * 2.0 - 1.0, 1.0, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                    clip.y = -clip.y;
                #endif
                float4 world = mul(_FishCloudInverseVP, clip);
                return normalize(world.xyz / world.w - _WorldSpaceCameraPos.xyz);
            }

            FarOutput Frag(Varyings input)
            {
                FarOutput output;
                int2 texel = int2(input.positionCS.xy);
                float4 nearBand = LOAD_TEXTURE2D(_FishCloudImposterFront, texel);
                float2 nearMotion = LOAD_TEXTURE2D(_FishCloudImposterFrontMotion, texel).xy;
                output.clouds = nearBand;
                output.motion = nearMotion;

                float2 uv = input.uv + _FishCloudJitter.xy / max(1.0, _FishCloudJitter.zw);
                float3 direction = RayFor(uv);
                float rawDepth = SampleSceneDepth(uv);
                float depth = LinearEyeDepth(rawDepth, _ZBufferParams);
                #if UNITY_REVERSED_Z
                    bool isSky = rawDepth <= 1e-6;
                #else
                    bool isSky = rawDepth >= 1.0 - 1e-6;
                #endif
                float skyEnd = _FishCloudMarchParams.w * 4.6;
                float maxDistance = isSky ? skyEnd : depth / max(1e-4, dot(direction, -UNITY_MATRIX_V[2].xyz));
                float band = _FishCloudImposterBounds.x;
                if (band <= 0.0 || maxDistance <= band || nearBand.a <= 0.0005)
                {
                    return output;
                }

                // Each layer read where its cloud stood at the panorama's moment, and faded from the older panorama to the
                // newer over a sweep: the panorama changes everywhere at once and a little at a time, never in a front of
                // rows crossing the sky, and the far clouds keep moving with the wind between sweeps.
                float3 depths = _FishCloudImposterDepths.xyz;
                float2 at0 = FishOctEncode(normalize(direction * depths.x + _FishCloudImposterShift.xyz));
                float2 at1 = FishOctEncode(normalize(direction * depths.y + _FishCloudImposterShift.xyz));
                float2 at2 = FishOctEncode(normalize(direction * depths.z + _FishCloudImposterShift.xyz));
                float3 layerLight[3];
                layerLight[0] = SAMPLE_TEXTURE2D_LOD(_FishCloudImposterNear, sampler_linear_clamp, at0, 0).rgb;
                layerLight[1] = SAMPLE_TEXTURE2D_LOD(_FishCloudImposterMid, sampler_linear_clamp, at1, 0).rgb;
                layerLight[2] = SAMPLE_TEXTURE2D_LOD(_FishCloudImposterFar, sampler_linear_clamp, at2, 0).rgb;
                float3 layerThrough = float3(SAMPLE_TEXTURE2D_LOD(_FishCloudImposterThrough, sampler_linear_clamp, at0, 0).r,
                    SAMPLE_TEXTURE2D_LOD(_FishCloudImposterThrough, sampler_linear_clamp, at1, 0).g,
                    SAMPLE_TEXTURE2D_LOD(_FishCloudImposterThrough, sampler_linear_clamp, at2, 0).b);
                float fade = _FishCloudImposterShift.w;
                if (fade < 0.999)
                {
                    float2 old0 = FishOctEncode(normalize(direction * depths.x + _FishCloudImposterOldShift.xyz));
                    float2 old1 = FishOctEncode(normalize(direction * depths.y + _FishCloudImposterOldShift.xyz));
                    float2 old2 = FishOctEncode(normalize(direction * depths.z + _FishCloudImposterOldShift.xyz));
                    layerLight[0] = lerp(SAMPLE_TEXTURE2D_LOD(_FishCloudImposterOldNear, sampler_linear_clamp, old0, 0).rgb, layerLight[0], fade);
                    layerLight[1] = lerp(SAMPLE_TEXTURE2D_LOD(_FishCloudImposterOldMid, sampler_linear_clamp, old1, 0).rgb, layerLight[1], fade);
                    layerLight[2] = lerp(SAMPLE_TEXTURE2D_LOD(_FishCloudImposterOldFar, sampler_linear_clamp, old2, 0).rgb, layerLight[2], fade);
                    float3 oldThrough = float3(SAMPLE_TEXTURE2D_LOD(_FishCloudImposterOldThrough, sampler_linear_clamp, old0, 0).r,
                        SAMPLE_TEXTURE2D_LOD(_FishCloudImposterOldThrough, sampler_linear_clamp, old1, 0).g,
                        SAMPLE_TEXTURE2D_LOD(_FishCloudImposterOldThrough, sampler_linear_clamp, old2, 0).b);
                    layerThrough = lerp(oldThrough, layerThrough, fade);
                }
                // Where the clouds stop being drawn (the draw distance's dissolve), so a ridge in the last layer cuts
                // it at its share of the cloud there, not of the hundred-odd kilometres a sky ray runs.
                // FishCloudsFeature hands it over in _FishCloudImposterBounds.w, as its layers' depths were worked out from it.
                float drawn = _FishCloudImposterBounds.w > 0.0 ? _FishCloudImposterBounds.w
                    : max(band * 3.0 + 1000.0, _FishCloudLodParams.w > 1.0 ? _FishCloudLodParams.w : 44000.0);
                float bounds[4] = { band, _FishCloudImposterBounds.y, _FishCloudImposterBounds.z, drawn };
                float3 light = nearBand.rgb;
                float through = nearBand.a;
                float weight = 1.0 - nearBand.a;
                float2 motionSum = nearMotion * weight;
                UNITY_UNROLL
                for (int j = 0; j < 3; j++)
                {
                    float from = bounds[j];
                    if (maxDistance <= from)
                    {
                        break;
                    }
                    float to = bounds[j + 1];
                    float t = saturate(layerThrough[j]);
                    // This frame's lightning on the layer: its panorama was marched without (FISH_CLOUD_FLASH_LATER).
                    float3 l = layerLight[j] + FishCloudFlashLight(1.0 - t, direction, _FishCloudImposterDepths[j]);
                    // A surface inside the layer: the layer's share in front of it, as if its cloud were spread evenly.
                    float share = isSky || j == 2 && maxDistance >= skyEnd ? 1.0 : saturate((maxDistance - from) / max(1.0, to - from));
                    if (share < 1.0)
                    {
                        float tShare = pow(max(t, 1e-4), share);
                        l = t < 0.9999 ? l * (1.0 - tShare) / (1.0 - t) : l * share;
                        t = tShare;
                    }
                    float added = through * (1.0 - t);
                    light += through * l;
                    motionSum += float2(0.5 * (from + min(to, maxDistance)) * 0.001, 1.0) * added;
                    weight += added;
                    through *= t;
                }
                output.clouds = float4(light, through);
                output.motion = weight > 1e-5 ? motionSum / weight : nearMotion;
                return output;
            }
            ENDHLSL
        }

        // ── 13: the light volume, finished: its density copied over, and beside it the light's depth from each texel ──
        // Drawn into the volume a band of tiles at a time once pass 8 has drawn every slice of the density (CloudLightVolume),
        // reading that density: the optical depth toward the light over the light march's long segments, from 384 m out
        // to the end of its reach, which the march then reads in one look (FishCloudLightVolumeDepth).
        Pass
        {
            Name "CloudLightDepthVolume"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "FishCloudVolume.hlsl"

            // The density pass 8 has just drawn, tiled as the volume is; read with a sampler of the pass's own, since
            // the volume's texture (whose sampler the march uses) is not bound here.
            TEXTURE2D(_FishCloudLightBuildVolume);
            SamplerState sampler_fishcloudlightbuild_linear_clamp;
            float4 _FishCloudLightBuildA;   // xy the grid's corner (world xz), z a texel (m), w texels a side
            float4 _FishCloudLightBuildB;   // x its floor (world y), y a slice (m), z slices, w tiles across
            float4 _FishCloudLightBuildC;   // xyz the direction to the light, w where the light march's reach ends (m); 0: no depths

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float n = _FishCloudLightBuildA.w;
                float2 pixel = floor(input.positionCS.xy);
                float2 tile = floor(pixel / n);
                float slice = tile.y * _FishCloudLightBuildB.w + tile.x;
                if (slice >= _FishCloudLightBuildB.z)
                {
                    return 0.0;
                }
                float density = LOAD_TEXTURE2D(_FishCloudLightBuildVolume, uint2(pixel)).r;
                float reach = _FishCloudLightBuildC.w - FISH_CLOUD_LIGHT_NEAR;
                if (reach <= 0.0)
                {
                    return float4(density, 0.0, 0.0, 0.0);
                }
                float2 inTile = pixel - tile * n + 0.5;
                float3 position = float3(_FishCloudLightBuildA.x + inTile.x * _FishCloudLightBuildA.z,
                    _FishCloudLightBuildB.x + (slice + 0.5) * _FishCloudLightBuildB.y,
                    _FishCloudLightBuildA.y + inTile.y * _FishCloudLightBuildA.z);
                // The point this texel stands for is where a lit sample's march has walked its first two segments to,
                // 384 m toward the light from the sample: the cone round the light is the march's, a fifth of the way
                // from the sample, so its radius here counts those 384 m too.
                float3 toSun = normalize(_FishCloudLightBuildC.xyz);
                float3 side = normalize(cross(toSun, abs(toSun.y) < 0.9 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0)));
                float3 up = cross(toSun, side);
                float2 lo = _FishCloudLightBuildA.xy;
                float2 hi = lo + _FishCloudLightBuildA.z * _FishCloudLightBuildA.w;
                // A sample every hundred metres or so, each on the next spoke of the cone a golden angle on: the march
                // takes one spoke a segment at a phase of its own, which on average is this ring, and a texel here is
                // what every lit sample near it reads, so it has to be the average and not one draw of it.
                int count = (int)clamp(ceil(reach / 100.0), 4.0, 48.0);
                float sum = 0.0;
                UNITY_LOOP
                for (int i = 0; i < count; i++)
                {
                    float along = (i + 0.5) / count * reach;
                    float spoke = i * 2.399;
                    float3 at = position + toSun * along + (side * cos(spoke) + up * sin(spoke)) * (FISH_CLOUD_LIGHT_NEAR + along) * 0.2;
                    // Past the grid's side the cloud is taken as its edge's; above or below the shell there is none.
                    at.xz = clamp(at.xz, lo, hi);
                    sum += max(0.0, FishCloudLightGridRead(TEXTURE2D_ARGS(_FishCloudLightBuildVolume, sampler_fishcloudlightbuild_linear_clamp),
                        _FishCloudLightBuildA, _FishCloudLightBuildB, at).r);
                }
                return float4(density, sum * reach / count, 0.0, 0.0);
            }
            ENDHLSL
        }

        // ── 13: the shape volume's largest values, block by block, for the distance grid ──
        // Drawn once for each shape volume (CloudDistanceGrid). Each texel is a block of four texels a side of the shape
        // volume, and holds the most cloud body (FishCloudDensityAt's `body`, before the profile and the cut) that any
        // trilinear read landing in the block can return: the block and the texel round it, so a read near its side,
        // which blends in the next block's texels, is counted. Blocks of slices of the volume are tiled into one 2D texture.
        Pass
        {
            Name "CloudShapeMax"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "FishCloudVolume.hlsl"

            float4 _FishCloudShapeMaxBuild;   // x the shape volume's texels a side, y blocks a side, z tiles across, w unused

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            float Frag(Varyings input) : SV_Target
            {
                int texels = (int)_FishCloudShapeMaxBuild.x;
                int blocks = (int)_FishCloudShapeMaxBuild.y;
                int tiles = (int)_FishCloudShapeMaxBuild.z;
                int2 pixel = (int2)floor(input.positionCS.xy);
                int2 tile = pixel / blocks;
                int bv = tile.y * tiles + tile.x;
                if (bv >= blocks)
                {
                    return 1.0;
                }
                int2 inTile = pixel - tile * blocks;
                int3 block = int3(inTile.x, bv, inTile.y);
                int size = max(1, texels / max(1, blocks));
                float most = 0.0;
                float billowMost = 0.0;
                UNITY_LOOP
                for (int v = -1; v <= size; v++)
                {
                    UNITY_LOOP
                    for (int w = -1; w <= size; w++)
                    {
                        UNITY_LOOP
                        for (int u = -1; u <= size; u++)
                        {
                            int3 t = block * size + int3(u, v, w);
                            t = ((t % texels) + texels) % texels;
                            float4 shape = LOAD_TEXTURE3D_LOD(_FishCloudShape, t, 0);
                            most = max(most, shape.r);
                            billowMost = max(billowMost, shape.g * 0.625 + shape.b * 0.25 + shape.a * 0.125);
                        }
                    }
                }
                // body = (r − floor) / (1 − floor), floor = (1 − billow) · 0.45: it rises with r and, r being at most 1,
                // falls as the floor rises. A trilinear read lies within its eight texels' values, so this bounds it.
                float floorLeast = (1.0 - billowMost) * 0.45;
                return saturate((most - floorLeast) / max(0.05, 1.0 - floorLeast));
            }
            ENDHLSL
        }

        // ── 14: the distance grid: whether cloud may be anywhere in each cell (1 none can be, 0 some may) ──
        // Drawn into a band of tiles at a time (CloudDistanceGrid), each tile one slice of the grid. Every band is asked,
        // as FishCloudDensityAt asks it, for the most cover, the lowest base and the highest top its field gives anywhere
        // near the cell, and the shape volume for the most body over every place in it the cell's points read
        // (CloudShapeMax): a cell is empty only when even that much body under that much cover stays outside the cloud's
        // outermost water — its edge ramp and the eddies' reach — and outside the rain haze under a wet base. Twin of
        // the density's band loop: change one, change the other.
        Pass
        {
            Name "CloudDistanceGrid"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "FishCloudVolume.hlsl"

            float4 _FishCloudGridBuildA;   // xy the grid's corner (world xz, m), z a cell (m), w cells a side
            float4 _FishCloudGridBuildB;   // x its floor (curved height, m), y a slice (m), z slices, w tiles across
            float4 _FishCloudGridBuildC;   // xyz the viewer, w how many seconds the grid is used for after it is begun
            float4 _FishCloudGridBuildD;   // x the march's steps (the tier's), yzw unused
            TEXTURE2D(_FishCloudShapeMax);
            float4 _FishCloudShapeMaxInfo; // x the shape volume's texels a side, y blocks a side, z tiles across, w 1 once drawn

            // How much more the field may give a cell than the five reads round it found: cover, and height (m). The
            // air map is kilometres to a texel and the formations tens of kilometres; a tower's flank falls off over
            // hundreds of metres, which the corners' reads straddle.
            #define FISH_GRID_COVER_SLACK 0.05
            #define FISH_GRID_HEIGHT_SLACK 40.0
            #define FISH_GRID_GROUND_SLACK 60.0
            // The shape volume's steepest change, per unit of its lookup (texels a side times the most two neighbouring
            // texels differ): how far the warp's read can move across a cell.
            #define FISH_GRID_WARP_GRADIENT 32.0
            // How much higher than its band's figure a cloud's ceiling can stand (FishCloudDensityAt, ceilingM: the
            // lift noise reaches 1, past the 0.76 its spread is taken over).
            #define FISH_GRID_CEILING_COLUMN 1.23
            #define FISH_GRID_CEILING_DECK 1.15
            #define FISH_GRID_CEILING_LAYER 1.40

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            /// The most cloud body any read inside the lookup box can return (CloudShapeMax); 1 when the box is too
            /// wide to look over or the table is not drawn.
            float GridBodyMost(float3 lo, float3 hi)
            {
                if (_FishCloudShapeMaxInfo.w < 0.5)
                {
                    return 1.0;
                }
                float texels = _FishCloudShapeMaxInfo.x;
                int blocks = (int)_FishCloudShapeMaxInfo.y;
                int tiles = (int)_FishCloudShapeMaxInfo.z;
                float size = texels / max(1.0, (float)blocks);
                int3 k0 = (int3)floor((lo * texels - 0.5) / size);
                int3 k1 = (int3)floor((hi * texels - 0.5) / size);
                if (any(k1 - k0 > 3))
                {
                    return 1.0;
                }
                float most = 0.0;
                UNITY_LOOP
                for (int v = k0.y; v <= k1.y; v++)
                {
                    int bv = ((v % blocks) + blocks) % blocks;
                    int2 tile = int2(bv % tiles, bv / tiles) * blocks;
                    UNITY_LOOP
                    for (int w = k0.z; w <= k1.z; w++)
                    {
                        int bw = ((w % blocks) + blocks) % blocks;
                        UNITY_LOOP
                        for (int u = k0.x; u <= k1.x; u++)
                        {
                            int bu = ((u % blocks) + blocks) % blocks;
                            most = max(most, LOAD_TEXTURE2D(_FishCloudShapeMax, tile + int2(bu, bw)).r);
                        }
                    }
                }
                return most;
            }

            /// The cut at a cover (FishCloudDensityAt's threshold).
            float GridThreshold(float coverage)
            {
                float coverCurve = coverage * coverage;
                return lerp(_FishCloudCoverage.x, _FishCloudCoverage.z, coverage) - _FishCloudCoverage.w * coverCurve * coverCurve;
            }

            /// Whether any band holds cloud anywhere between two true heights, as FishCloudPossibleAt asks at one.
            bool GridPossibleBetween(float low, float high)
            {
                UNITY_LOOP
                for (int i = 0; i < _FishCloudLayerCount; i++)
                {
                    float4 a = _FishCloudLayerA[i];
                    float4 f = _FishCloudLayerF[i];
                    float4 d = _FishCloudLayerD[i];
                    if (a.w <= 0.0 || a.z <= 0.002)
                    {
                        continue;
                    }
                    bool column = f.z > 0.5;
                    float top = d.z + (FishCloudOverTerrain() ? 1000.0 : 0.0);
                    float bottom = column && _FishCloudSub.y >= 0.01 ? 0.0 : d.y;
                    if (high > bottom && low < top)
                    {
                        return true;
                    }
                }
                return false;
            }

            float Frag(Varyings input) : SV_Target
            {
                float n = _FishCloudGridBuildA.w;
                float2 pixel = floor(input.positionCS.xy);
                float2 tile = floor(pixel / n);
                float slice = tile.y * _FishCloudGridBuildB.w + tile.x;
                if (slice >= _FishCloudGridBuildB.z)
                {
                    return 0.0;
                }
                float2 inTile = pixel - tile * n;
                float cellM = _FishCloudGridBuildA.z;
                float halfCell = 0.5 * cellM;
                float2 xz = _FishCloudGridBuildA.xy + (inTile + 0.5) * cellM;
                float low = _FishCloudGridBuildB.x + slice * _FishCloudGridBuildB.y;
                float high = low + _FishCloudGridBuildB.y;
                float middle = 0.5 * (low + high);
                // The march reads no density at a height no band can hold: nothing there to vouch for.
                if (!GridPossibleBetween(low, high))
                {
                    return 1.0;
                }

                // How far the cloud can drift while the grid is in use: every band at its own share of the wind, and
                // the storms and the towers with the weather, twice over and some.
                float windScale = 1.0;
                UNITY_LOOP
                for (int q = 0; q < _FishCloudLayerCount; q++)
                {
                    windScale = max(windScale, _FishCloudLayerC[q].x);
                }
                float drift = 2.0 * abs(_FishCloudWindDir.z) * windScale * max(1.0, _FishCloudWind.w) * max(1.0, _FishCloudGridBuildC.w) + 50.0;

                // The field, read where the march would read it for a point of the cell: leaned by its true height
                // (FishCloudMarch, fieldXZ), so across the cell's heights by up to half the lean's spread.
                float2 axis = FishCloudAxis();
                float leanLow = FishCloudLean(low);
                float leanHigh = FishCloudLean(high);
                float reach = halfCell + drift + 0.5 * abs(leanHigh - leanLow);
                float2 fieldAt = xz - axis * (0.5 * (leanLow + leanHigh));
                FishCloudField fields[5];
                fields[0] = FishCloudFieldAt(fieldAt);
                fields[1] = FishCloudFieldAt(fieldAt + float2(-reach, -reach));
                fields[2] = FishCloudFieldAt(fieldAt + float2(reach, -reach));
                fields[3] = FishCloudFieldAt(fieldAt + float2(-reach, reach));
                fields[4] = FishCloudFieldAt(fieldAt + float2(reach, reach));
                float groundMost = -1e9, groundLeast = 1e9;
                [unroll]
                for (int g = 0; g < 5; g++)
                {
                    groundMost = max(groundMost, fields[g].ground);
                    groundLeast = min(groundLeast, fields[g].ground);
                }
                // The heights the bands are read at (FishCloudLift): the ground pushes the air up by at most six tenths
                // of its height, and ground under the sea pulls it down.
                float readLow = low - 0.6 * max(0.0, groundMost + FISH_GRID_GROUND_SLACK);
                float readHigh = high + 0.6 * max(0.0, -(groundLeast - FISH_GRID_GROUND_SLACK));
                if (readHigh <= _FishCloudLayer.x || readLow >= _FishCloudLayer.y)
                {
                    return 1.0;
                }

                // The widest edge any sample here draws: the pixel's cone at the cell's far side from the viewer (and some,
                // for where the viewer may go meanwhile), and the step along the ray (FishCloudDetailCone, FishCloudDetailAlong).
                float distance = length(float3(xz.x, middle, xz.y) - _FishCloudGridBuildC.xyz) + cellM + 0.5 * _FishCloudGridBuildB.y + drift + 500.0;
                float cone = distance * _FishCloudLodParams.x * _FishCloudShapeParams.x * 1.5;
                float tierStep = clamp(32.0 / max(4.0, _FishCloudGridBuildD.x), 0.5, 3.0);
                float stepScale = clamp((1.0 + _FishCloudDiagScale.z) * tierStep, 0.25, 4.0);
                float nearStep = _FishCloudNearStep.x > 0.0 ? max(1.0, clamp(_FishCloudNearStep.x, 0.25, 4.0)) : 1.0;
                float along = max(90.0 * 1.8 * stepScale, distance * 0.006 * stepScale) * nearStep * max(0.0, _FishCloudStepTau.z);
                float widest = max(cone, along);

                // The flow round the terrain moves where the noise is read (FishFlowAround), by its offset at the
                // point: the most it does at the cell's corners and middle, at its floor and ceiling, and some between.
                float2 wind = dot(_FishCloudWindDir.xy, _FishCloudWindDir.xy) > 1e-6 ? _FishCloudWindDir.xy : float2(0.0, 1.0);
                float2 across = float2(-wind.y, wind.x);
                float2 flowLeast = float2(0.0, 0.0), flowMost = float2(0.0, 0.0);
                if (_FishCloudDeck.z < 0.5)
                {
                    flowLeast = float2(1e9, 1e9);
                    flowMost = float2(-1e9, -1e9);
                    [unroll]
                    for (int c = 0; c < 10; c++)
                    {
                        float2 corner = c % 5 == 0 ? float2(0.0, 0.0) : float2((c % 5) % 2 == 1 ? -halfCell : halfCell, (c % 5) < 3 ? -halfCell : halfCell);
                        float2 off = FishFlowAround(xz + corner, c < 5 ? low : high, _FishCloudFlow.y, wind);
                        float2 framed = float2(dot(off, wind), dot(off, across));
                        flowLeast = min(flowLeast, framed);
                        flowMost = max(flowMost, framed);
                    }
                    flowLeast -= 20.0;
                    flowMost += 20.0;
                }
                // The cell's middle in the wind's frame, and how far its points stand from it (its half diagonal), and
                // how far the cloud may drift while the grid is used.
                float2 frameMiddle = float2(dot(xz, wind), dot(xz, across));
                float radius = halfCell * 1.4143 + drift;

                bool rainHangs = _FishCloudSub.y >= 0.01 && _FishCloudSub.w > 0.0;
                UNITY_LOOP
                for (int i = 0; i < _FishCloudLayerCount; i++)
                {
                    float4 a = _FishCloudLayerA[i];
                    float4 f = _FishCloudLayerF[i];
                    float4 d = _FishCloudLayerD[i];
                    if (readLow >= d.z)
                    {
                        continue;
                    }
                    bool column = f.z > 0.5;
                    int regime = (int)(f.x + 0.5);
                    bool deck = regime == FISH_CLOUD_DECK;
                    float4 b = _FishCloudLayerB[i];
                    float4 c = _FishCloudLayerC[i];
                    float4 e = _FishCloudLayerE[i];
                    bool growsStorms = c.w >= 2.0;

                    // The most cover, the lowest and highest base and the highest top the five reads give this band.
                    float coverMost = -1e9;
                    float floorLeast = 1e9, floorMost = -1e9, topMost = -1e9;
                    [unroll]
                    for (int s = 0; s < 5; s++)
                    {
                        FishCloudField field = fields[s];
                        FishStorm storm = field.storm;
                        float stormCloud = column && growsStorms ? storm.cover : 0.0;
                        float floorHere = column ? field.cloudBase : a.x;
                        float topHere = a.y;
                        if (stormCloud > 0.0)
                        {
                            floorHere = lerp(floorHere, storm.baseM - 0.8 * FISH_STORM_BASE_RISE, stormCloud);
                            topHere = max(topHere, storm.topM);
                        }
                        float airCover = deck ? a.z : (regime == 0 ? field.lowCover : (regime == 1 ? field.midCover : field.highCover));
                        float lifted01 = regime == 0 ? max(0.0, field.orographic) : 0.0;
                        if (column)
                        {
                            float reaches = smoothstep(field.cloudBase - 50.0, field.cloudBase + 150.0, field.surface + FISH_GRID_GROUND_SLACK);
                            float windward = saturate(0.5 + field.orographic / 0.2);
                            lifted01 += FISH_CLOUD_CAP_COVER * reaches * windward * lerp(0.3, 1.0, field.over);
                        }
                        // Unclamped below nothing, so a cell between reads that all ask for none can still be told
                        // from one at the edge of some.
                        float coverage = min(1.0, airCover + (deck ? 0.0 : field.meso * (regime == 0 ? 1.0 : 0.5)) + lifted01);
                        float reachM = max(1.0, a.y - a.x);
                        float towering = 0.0;
                        if (column)
                        {
                            towering = saturate(field.tower * _FishCloudColumn.x * lerp(0.3, 1.0, field.vigour));
                            float ordinary = max(30.0, field.cloudTop - floorHere);
                            float tall = max(ordinary, field.towerTop - floorHere);
                            float stormReach = max(30.0, storm.topM - floorHere);
                            reachM = lerp(lerp(ordinary, tall, towering), stormReach, stormCloud);
                            // The density adds the tower to the cover clamped at nothing, so a tower lifts it from there.
                            coverage = towering > 0.0 ? min(1.0, max(coverage, 0.0) + towering * 0.5) : coverage;
                            coverage = max(coverage, stormCloud);
                        }
                        float convection = d.x * (column ? lerp(0.35, 1.0, field.vigour) : 1.0) * (1.0 - 0.6 * stormCloud);
                        float tallest = column ? FISH_GRID_CEILING_COLUMN : (deck ? FISH_GRID_CEILING_DECK : FISH_GRID_CEILING_LAYER);
                        float ceilingM = max(column ? 30.0 : 0.15 * (a.y - a.x), reachM * max(1.0, lerp(1.0, tallest, max(0.0, convection))));
                        float clearing = deck ? 0.0 : storm.clearing;
                        coverMost = max(coverMost, coverage > 0.0 ? coverage * (1.0 - clearing) : coverage);
                        floorLeast = min(floorLeast, floorHere);
                        floorMost = max(floorMost, floorHere);
                        topMost = max(topMost, min(topHere, floorHere + ceilingM));
                        // The anvil: a slab of the high ice along the tropopause over and downwind of its storm.
                        if (regime == 2 && storm.anvil > 0.002 && storm.anvilDepthM > 1.0)
                        {
                            float anvilFloor = storm.anvilTopM - storm.anvilDepthM;
                            coverMost = max(coverMost, max(coverage, storm.anvil) * (1.0 - clearing));
                            floorLeast = min(floorLeast, anvilFloor);
                            floorMost = max(floorMost, anvilFloor);
                            topMost = max(topMost, storm.anvilTopM);
                        }
                    }
                    floorLeast -= FISH_GRID_HEIGHT_SLACK;
                    floorMost += FISH_GRID_HEIGHT_SLACK;
                    topMost = min(topMost + FISH_GRID_HEIGHT_SLACK, d.z);
                    coverMost += FISH_GRID_COVER_SLACK;

                    // The heights of this cell the band's cloud can stand at, and those its rain haze can. A cover c is
                    // cloud only once c·smoothstep(0, 0.12, c) passes 0.002 (FishCloudDensityAt): from about 0.022.
                    bool cloudHere = readHigh > floorLeast && readLow < topMost && coverMost > 0.02;
                    coverMost = saturate(coverMost);
                    bool hangHere = column && rainHangs && readLow < floorMost;
                    if (!cloudHere && !hangHere)
                    {
                        continue;
                    }
                    // A cloud world's deck is solid under its billows: no noise to look past.
                    if (deck && cloudHere)
                    {
                        return 0.0;
                    }
                    float heightLow = hangHere ? readLow : max(readLow, floorLeast);
                    float heightHigh = cloudHere ? min(readHigh, topMost) : min(readHigh, floorMost);

                    // The lowest cut that much cover can bring (the cut need not fall evenly with the cover).
                    float cut = min(min(GridThreshold(coverMost), GridThreshold(0.5 * coverMost)), GridThreshold(0.0));
                    float shellMetres = FISH_CLOUD_SHELL_SHARE * b.y * (1.0 + _FishCloudDiagScale.y);
                    float shellNoise = max(1e-4, _FishCloudCoverage.y * shellMetres / max(1.0, b.x));
                    float ramp = FishCloudEdgeRampWidth(b.z, widest / max(1.0, shellMetres));
                    float outermost = -(ramp + FISH_CLOUD_EDDY_REACH);

                    // Where in the shape volume the cell's points read (FishCloudDensityAt, `uv`): the wind's frame less
                    // the band's drift, the lean or the fall streak by height, drawn out along the wind, and warped.
                    float leanA = 0.0, leanB = 0.0;
                    if (column)
                    {
                        leanA = FishCloudLean(heightLow);
                        leanB = FishCloudLean(heightHigh);
                    }
                    else if (regime == 2)
                    {
                        leanA = -FishCloudStreak(topMost - heightLow);
                    }
                    float leanLeast = min(leanA, leanB), leanMost = max(leanA, leanB);
                    float stretch = max(1.0, b.w);
                    float2 alongMiddle = frameMiddle - e.xy;
                    float alongLow = (alongMiddle.x + flowLeast.x - radius - leanMost) / stretch;
                    float alongHigh = (alongMiddle.x + flowMost.x + radius - leanLeast) / stretch;
                    float acrossLow = alongMiddle.y + flowLeast.y - radius;
                    float acrossHigh = alongMiddle.y + flowMost.y + radius;
                    float verticalTile = max(50.0, (a.y - a.x) * d.w);
                    float tileM = max(1.0, b.x);
                    float3 lo = float3(alongLow / tileM, (heightLow - floorMost) / verticalTile, acrossLow / tileM) + i * 0.37;
                    float3 hi = float3(alongHigh / tileM, (heightHigh - floorLeast) / verticalTile, acrossHigh / tileM) + i * 0.37;
                    // The warp, read at the middle and allowed to move by as much as the volume can change over the
                    // warp's own read of the cell.
                    float heightMiddle = 0.5 * (heightLow + heightHigh);
                    float3 warpUV = float3(0.5 * (alongLow + alongHigh), heightMiddle * 0.25, 0.5 * (acrossLow + acrossHigh)) / max(1.0, b.x * 42.0) + i * 0.19;
                    float3 warp = SAMPLE_TEXTURE3D_LOD(_FishCloudShape, sampler_FishCloudShape, warpUV, 0).rgb;
                    float warpSpan = ((alongHigh - alongLow) + (acrossHigh - acrossLow) + 0.25 * (heightHigh - heightLow)) / max(1.0, b.x * 42.0);
                    float warpSlack = abs(_FishCloudShapeParams.z) * (0.5 * FISH_GRID_WARP_GRADIENT * warpSpan);
                    float3 shift = (warp - 0.5) * _FishCloudShapeParams.z;
                    float body = GridBodyMost(lo + shift - warpSlack, hi + shift + warpSlack);

                    // The cloud: its body times a profile of at most one, against the lowest cut, out to its outermost water.
                    if (cloudHere && (body - cut) / shellNoise > outermost)
                    {
                        return 0.0;
                    }
                    // The rain haze under a wet base, wherever its mass is above nothing (FishCloudDensityAt, `mass`).
                    if (hangHere && body - cut + 0.10 > 0.0)
                    {
                        return 0.0;
                    }
                }
                return 1.0;
            }
            ENDHLSL
        }

        // ── 15: the distance grid's spread: how many cells out the nearest one that may hold cloud is ──
        // Three draws over the whole grid, one along each of its axes (x, z, then the slices): the largest of the three
        // distances to the nearest cell that may hold cloud, worked out one axis at a time (the first from the cells'
        // own marks, each after from the one before), out to FISH_GRID_SPREAD cells; past that it says one more.
        Pass
        {
            Name "CloudDistanceSpread"
            HLSLPROGRAM
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShaderDiagnostics.hlsl"
            #pragma use_dxc vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"

            #define FISH_GRID_SPREAD 7

            TEXTURE2D(_FishCloudGridSource);
            float4 _FishCloudGridSpread;   // x the axis (0 x, 1 z, 2 the slices), y cells a side, z slices, w tiles across

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return output;
            }

            float Frag(Varyings input) : SV_Target
            {
                int n = (int)_FishCloudGridSpread.y;
                int slices = (int)_FishCloudGridSpread.z;
                int tiles = (int)_FishCloudGridSpread.w;
                int axis = (int)(_FishCloudGridSpread.x + 0.5);
                int2 pixel = (int2)floor(input.positionCS.xy);
                int2 tile = pixel / n;
                int slice = tile.y * tiles + tile.x;
                if (slice >= slices)
                {
                    return 0.0;
                }
                int3 cell = int3(pixel - tile * n, slice);
                float nearest = FISH_GRID_SPREAD + 1.0;
                UNITY_LOOP
                for (int o = -FISH_GRID_SPREAD; o <= FISH_GRID_SPREAD; o++)
                {
                    int3 at = cell + (axis == 0 ? int3(o, 0, 0) : (axis == 1 ? int3(0, o, 0) : int3(0, 0, o)));
                    if (at.x < 0 || at.y < 0 || at.x >= n || at.y >= n || at.z < 0 || at.z >= slices)
                    {
                        continue;
                    }
                    int2 texel = int2((at.z % tiles) * n + at.x, (at.z / tiles) * n + at.y);
                    float there = LOAD_TEXTURE2D(_FishCloudGridSource, texel).r;
                    float away = (float)abs(o);
                    // The first axis reads the marks (0 may hold cloud); the others the distances so far.
                    float candidate = axis == 0 ? (there < 0.5 ? away : FISH_GRID_SPREAD + 1.0) : max(away, there);
                    nearest = min(nearest, candidate);
                }
                return nearest;
            }
            ENDHLSL
        }

    }
    Fallback Off
}
