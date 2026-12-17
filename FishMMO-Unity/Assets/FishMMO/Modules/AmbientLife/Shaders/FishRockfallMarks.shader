// FALLING STONE's marks and breath: drawn by RockfallField with two materials of this
// shader (_Mode 0 and 1), both from the per-frame globals FishRockfall.hlsl declares.
//
// _Mode 0, the MARKS: boxes projected onto the ground from the depth texture. A breathing talus's summer RIME (hoar on the blocks
// round its toe, where the cold air drains out). Only the ground inside a box and near its toe takes the mark. A fall leaves no mark
// of its own: stones painted flat on the ground read as a lit path, not as rock.
//
// _Mode 1, the PUFFS: soft camera-facing puffs. A fall's DUST (with air only: each stone kicks up a few as it bounds down, at moments
// hashed along its run on the shared clock) and the talus's BREATH (in summer a cold mist sinking out of its toe and down the slope,
// in winter faint steam rising off its head: TalusBreath on the clock's season), each puff on a cycle that divides the 10 000 s wrap.
Shader "FishMMO/World/Rockfall Marks"
{
    Properties
    {
        [HideInInspector] _Mode ("Mode (0 marks, 1 puffs)", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZTest ("ZTest", Float) = 8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "RockfallMarks"
            Tags { "LightMode" = "UniversalForward" }
            // Premultiplied: a mark or a puff covers by its alpha and adds its lit colour.
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            ZTest [_ZTest]

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex MarkVertex
            #pragma fragment MarkFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Assets/FishMMO/Shaders/FishShadowVariants.hlsl"
            #include_with_pragmas "Assets/FishMMO/Shaders/FishLightCookieVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
            #include "FishRockfall.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishGroundMap.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishGroundColour.hlsl"

            #define ROCK_MAX_DECALS 16
            #define ROCK_DUST_PUFFS (ROCK_MAX_FALLS * ROCK_STONES_PER_FALL)
            #define ROCK_BREATH_PER_CONE 16
            // A dust puff's life (s), a mark's reach above and below its line (m).
            #define ROCK_DUST_SECONDS 6.0
            #define ROCK_MARK_REACH 3.0

            CBUFFER_START(UnityPerMaterial)
            float _Mode;
            float _Cull;
            float _ZTest;
            CBUFFER_END

            // Per mark: xyz the talus's toe, w its radius (m).
            float4 _RockDecals[ROCK_MAX_DECALS];
            // Per mark: xyz the toe again, w unused.
            float4 _RockDecalsB[ROCK_MAX_DECALS];
            // Per mark: x its strength (0..1), y its seed, z/w unused.
            float4 _RockDecalsC[ROCK_MAX_DECALS];
            // x the marks.
            float4 _RockDecalInfo;

            struct Attributes
            {
                float3 positionOS : POSITION;   // marks: a unit box corner (−1..1); puffs: the quad's corner (xy −1..1)
                float2 slot : TEXCOORD0;        // x the mark or the puff
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                // marks: the mark; puffs: xy the corner, z its alpha, w its kind (0 dust, 1 mist, 2 steam)
                nointerpolation float4 data : TEXCOORD1;
                // puffs: rgb its colour, a its depth (m, from the camera)
                nointerpolation float4 colour : TEXCOORD2;
                float2 corner : TEXCOORD3;
                float fogCoord : TEXCOORD4;
            };

            float MarkHash(float2 cell, float seed)
            {
                uint2 c = (uint2)(int2)cell;
                return RockUnitOf(RockMix(c.x * 0x9E3779B1u ^ c.y, (uint)seed));
            }

            float MarkGround(float3 p)
            {
                bool covered;
                float4 g = FishMistGroundAt(p.xz, covered);
                return covered ? g.x + _FishMistGroundBase : p.y;
            }

            // How far above the ground a pixel lies: the copied terrain's own heights where there are any, else the coarse
            // mist ground (5 m cells), which is only good enough to tell a dragon's back from the slope under it.
            float MarkAboveGround(float3 p, out float tolerance)
            {
                float2 t;
                int tile = FishGroundTileAt(p.xz, t);
                if (tile >= 0)
                {
                    tolerance = 0.0;
                    return p.y - FishGroundHeightAt(tile, t);
                }
                bool covered;
                float4 g = FishMistGroundAt(p.xz, covered);
                tolerance = 1.0;
                return covered ? p.y - (g.x + _FishMistGroundBase) : 0.0;
            }

            // A scatter of loose stones, one at most to a cell: each at its own place in the cell, of its own size, turn and
            // shape (round to angular), with edges a pixel soft. Where a pixel covers more than a stone, the stones give way
            // to their mean cover, so a far slope takes an even tint and never a pattern of cells.
            // cell (m), chance (0..1 a cell has a stone), footprint (m a pixel spans); tone: the stone's own shade (0..1).
            float MarkStones(float2 xz, float cell, float seed, float chance, float footprint, out float tone)
            {
                float2 id = floor(xz / cell);
                float2 f = xz / cell - id;
                float present = MarkHash(id, seed);
                float r = lerp(0.16, 0.34, MarkHash(id, seed + 11.0));
                float2 centre = r + (1.0 - 2.0 * r) * float2(MarkHash(id, seed + 23.0), MarkHash(id, seed + 37.0));
                float turn = MarkHash(id, seed + 41.0) * 6.2831853;
                float aspect = lerp(0.5, 1.0, MarkHash(id, seed + 53.0));
                float angular = MarkHash(id, seed + 67.0);
                tone = MarkHash(id, seed + 79.0);
                float sn, cs;
                sincos(turn, sn, cs);
                float2 q = f - centre;
                q = float2(cs * q.x - sn * q.y, sn * q.x + cs * q.y) / float2(r, r * aspect);
                float roundness = length(q);
                float d = lerp(roundness, max(roundness * 0.85, 0.72 * (abs(q.x) + abs(q.y))), angular);
                // A pixel's width in the stone's own units, from the footprint: not fwidth(d), which jumps at every cell edge.
                float aa = footprint / (cell * r * aspect) + 1e-3;
                float cover = present < chance ? 1.0 - smoothstep(1.0 - aa, 1.0 + aa, d) : 0.0;
                float mean = chance * 0.17;
                return lerp(cover, mean, smoothstep(0.25 * cell, cell, footprint));
            }

            Varyings Collapse(Varyings o)
            {
                o.positionCS = float4(0.0, 0.0, -2.0, 1.0);
                o.data = 0.0;
                return o;
            }

            Varyings MarkBox(Attributes input, uint d, Varyings o)
            {
                if ((float)d >= _RockDecalInfo.x)
                {
                    return Collapse(o);
                }
                float4 a = _RockDecals[d];
                float4 b = _RockDecalsB[d];
                float2 ab = b.xz - a.xz;
                float len = length(ab);
                float2 x = len > 1e-3 ? ab / len : float2(1.0, 0.0);
                float2 z = float2(-x.y, x.x);
                float halfW = a.w + 1.0;
                float3 mid = 0.5 * (a.xyz + b.xyz);
                float ry = 0.5 * abs(b.y - a.y) + ROCK_MARK_REACH + 1.0;
                float2 xz = mid.xz + x * input.positionOS.x * (0.5 * len + halfW) + z * input.positionOS.z * halfW;
                float3 positionWS = float3(xz.x, mid.y + input.positionOS.y * ry, xz.y);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.data = float4((float)d, 0.0, 0.0, 0.0);
                return o;
            }

            Varyings Puff(Attributes input, uint slot, Varyings o)
            {
                float gravity = max(0.5, _RockInfo.w);
                float air = saturate(_RockInfo.z);
                float3 centre;
                float size;
                float alpha;
                float kind;
                float3 colour;
                if (slot < (uint)ROCK_DUST_PUFFS)
                {
                    // A fall's dust: puff j of stone j mod n, born at a hashed share of that stone's run.
                    uint f = slot / (uint)ROCK_STONES_PER_FALL;
                    uint j = slot - f * (uint)ROCK_STONES_PER_FALL;
                    float4 fall = _RockFalls[f];
                    if ((float)f >= _RockInfo.x || fall.w < 0.5 || air <= 0.0)
                    {
                        return Collapse(o);
                    }
                    uint n = max(1u, (uint)fall.w);
                    uint i = j % n;
                    uint turn = j / n;
                    uint rounds = ((uint)ROCK_STONES_PER_FALL + n - 1u) / n;
                    uint c = (uint)fall.x;
                    float4 chute = _RockChutes[c];
                    float4 chuteB = _RockChutesB[c];
                    bool sciara = chuteB.x > 0.5;
                    uint seed = (uint)fall.z;
                    RockStone s = RockStoneOf(seed, i, sciara, chute.z, chute.w, gravity);
                    RockRun run = RockRunOf(s.stop, s.peak, s.accel, s.decel);
                    float share = ((float)turn + 0.15 + 0.7 * RockU(seed, j, 0xD057u)) / (float)rounds;
                    float born = s.delay + share * RockRunTotal(run);
                    float age = fall.y - born;
                    if (age <= 0.0 || age >= ROCK_DUST_SECONDS)
                    {
                        return Collapse(o);
                    }
                    float a01 = age / ROCK_DUST_SECONDS;
                    float along = RockAlongAt(run, born - s.delay);
                    float2 dir;
                    float3 p = RockChutePoint(c, along, dir);
                    p += float3(dir.y, 0.0, -dir.x) * RockAcrossAt(s, along);
                    p.y = MarkGround(p);
                    size = (0.5 + 2.2 * sqrt(a01)) * (1.0 + 3.0 * s.size);
                    centre = p + float3(0.0, 0.3 * size + 1.2 * a01, 0.0);
                    alpha = (1.0 - a01) * (1.0 - a01) * 0.55 * air * chuteB.z * saturate(RockSpeedAt(run, born - s.delay) / max(1.0, run.peak) + 0.2);
                    half4 ground = FishGroundColourAt(p);
                    float3 dust = sciara ? float3(0.05, 0.05, 0.055) : float3(0.42, 0.40, 0.37);
                    colour = ground.a > 0.01 ? lerp(dust, saturate((float3)ground.rgb * 1.15 + 0.05), ground.a * 0.7) : dust;
                    kind = 0.0;
                }
                else
                {
                    // A breathing talus: summer mist out of the toe, winter steam off the head.
                    uint k = slot - (uint)ROCK_DUST_PUFFS;
                    uint cone = k / (uint)ROCK_BREATH_PER_CONE;
                    uint m = k - cone * (uint)ROCK_BREATH_PER_CONE;
                    if (cone >= (uint)ROCK_MAX_CONES || (float)cone >= _RockConeInfo.x || air <= 0.0)
                    {
                        return Collapse(o);
                    }
                    float4 apex = _RockCones[cone];
                    float4 toe = _RockConesB[cone];
                    float4 info = _RockConesC[cone];
                    float ice = apex.w;
                    float steam = toe.w;
                    bool mist = ice >= steam;
                    float strength = max(ice, steam) * info.z * air;
                    if (strength <= 0.0)
                    {
                        return Collapse(o);
                    }
                    uint seed = (uint)info.y;
                    // Whole cycles in the 10 000 s wrap: 20, 25, 40 or 50 s.
                    float period = m % 4u == 0u ? 20.0 : m % 4u == 1u ? 25.0 : m % 4u == 2u ? 40.0 : 50.0;
                    float phase = RockU(seed, m, 0xB4EAu);
                    float a01 = frac(_RockConeInfo.y / period + phase);
                    float bell = sin(3.14159265 * a01);
                    float2 down = toe.xz - apex.xz;
                    float length2 = max(1.0, length(down));
                    down /= length2;
                    float2 across = float2(-down.y, down.x);
                    float side = (RockU(seed, m, 0x51DEu) * 2.0 - 1.0);
                    if (mist)
                    {
                        float2 at = toe.xz + across * side * 0.5 * info.x + down * (RockU(seed, m, 0xA10Au) - 0.3) * 0.3 * length2 + down * a01 * 9.0;
                        centre = float3(at.x, 0.0, at.y);
                        centre.y = MarkGround(float3(at.x, toe.y, at.y)) + 0.4 + 0.3 * a01;
                        size = 2.2 + 3.0 * a01;
                        alpha = bell * 0.3 * strength;
                        colour = float3(0.82, 0.86, 0.9);
                        kind = 1.0;
                    }
                    else
                    {
                        float2 at = apex.xz + across * side * 0.2 * length2 + down * RockU(seed, m, 0xA10Au) * 0.25 * length2
                            + _RockConeInfo.zw * a01 * period * 0.3;
                        centre = float3(at.x, 0.0, at.y);
                        centre.y = MarkGround(float3(at.x, apex.y, at.y)) + 0.5 + 9.0 * a01;
                        size = 1.2 + 2.8 * a01;
                        alpha = bell * 0.18 * strength;
                        colour = float3(0.9, 0.9, 0.9);
                        kind = 2.0;
                    }
                }
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                float3 positionWS = centre + (right * input.positionOS.x + up * input.positionOS.y) * size;
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.corner = input.positionOS.xy;
                o.data = float4(0.0, 0.0, alpha, kind);
                o.colour = float4(colour, -TransformWorldToView(centre).z);
                return o;
            }

            Varyings MarkVertex(Attributes input)
            {
                Varyings o = (Varyings)0;
                uint slot = (uint)(input.slot.x + 0.5);
                if (_Mode < 0.5)
                {
                    o = MarkBox(input, slot, o);
                }
                else
                {
                    o = Puff(input, slot, o);
                }
                o.fogCoord = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float3 MarkLight(float3 positionWS, float3 n)
            {
                float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                Light mainLight = GetMainLight(shadowCoord, positionWS, half4(1.0, 1.0, 1.0, 1.0));
                return mainLight.color * (mainLight.shadowAttenuation * mainLight.distanceAttenuation) * saturate(dot(n, mainLight.direction))
                    + FishStandingTrilight((half3)n);
            }

            half4 MarkFragment(Varyings input) : SV_Target
            {
                if (_Mode > 0.5)
                {
                    float r2 = dot(input.corner, input.corner);
                    float alpha = input.data.z * exp(-3.0 * r2) * saturate(1.0 - r2);
                    // Soft against what stands behind it.
                    float2 uvp = input.positionCS.xy / _ScaledScreenParams.xy;
                    float scene = LinearEyeDepth(SampleSceneDepth(uvp), _ZBufferParams);
                    alpha *= saturate((scene - input.colour.a) / 1.5);
                    if (alpha <= 1e-3)
                    {
                        discard;
                    }
                    float3 lit = input.colour.rgb * (MarkLight(input.positionWS, float3(0.0, 1.0, 0.0)) * 0.6 + FishStandingTrilight(half3(0.0, 1.0, 0.0)) * 0.4);
                    lit = MixFog(lit, input.fogCoord);
                    return half4(lit * alpha, alpha);
                }

                uint d = (uint)(input.data.x + 0.5);
                float4 a = _RockDecals[d];
                float4 c = _RockDecalsC[d];
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
                float3 p = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float across = 1.0 - length(p.xz - a.xz) / max(0.1, a.w);
                if (across <= 0.0 || abs(p.y - a.y) > ROCK_MARK_REACH)
                {
                    discard;
                }
                // The ground only. The box reaches metres above and below its line to meet the slope, and everything
                // in it that faces up took the mark too: a rider's back, a dragon's wings. Rime lies
                // on blocks up to a body's height, so a block's top keeps it and only what stands taller loses it.
                float tolerance;
                float above = MarkAboveGround(p, tolerance);
                float reach = 1.6 + tolerance;
                float onGround = 1.0 - smoothstep(reach * 0.6, reach, above);
                if (onGround <= 0.0)
                {
                    discard;
                }
                float3 n = normalize(cross(ddy(p), ddx(p)));
                n = n.y < 0.0 ? -n : n;
                float footprint = max(length(ddx(p)), length(ddy(p)));
                // Hoar on the blocks: fine white specks thickest near the toe, a faint frosting over all of it.
                float tone;
                float speck = MarkStones(p.xz, 0.12, c.y, 0.5 * across, footprint, tone);
                float alpha = c.x * (0.2 * across + 0.55 * speck * across);
                float3 albedo = float3(0.855, 0.906, 0.94);
                // Not on steep rock faces or on anything standing (a wall, a body): the ground only.
                alpha *= smoothstep(0.35, 0.6, n.y) * onGround;
                if (alpha <= 1e-3)
                {
                    discard;
                }
                float3 lit = albedo * MarkLight(p, n);
                lit = MixFog(lit, ComputeFogFactor(TransformWorldToHClip(p).z));
                return half4(lit * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
