// Crystals, lamps, lit windows, signs cut in stone, and what falls molten (DungeonWonders.cs): it shines by itself and is lit from
// nowhere else. Leaves, bone, cloth and gold, which do not shine, are lit like the stone. Its light on the stone round it is the dungeon's own (AreaWorks.Glows).
Shader "FishMMO/Dungeon Wonder"
{
    Properties
    {
        _WonderKind("0 crystal, 1 lamp, 2 what falls, 4 paint", Float) = 0
        _WonderBack("What a crystal throws back", Color) = (0.2, 0.2, 0.2, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+11" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "DungeonWonder"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex WonderVertex
            #pragma fragment WonderFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishDungeonField.hlsl"
            #include "FishDungeonBelow.hlsl"
            #include "FishDungeonWonder.hlsl"

            half4 WonderFragment(WonderVaryings input) : SV_Target
            {
                float t = _FishDungeonNow.x;
                float3 view = GetWorldSpaceViewDir(input.positionWS);
                float distance = length(view);
                float3 eye = view / max(distance, 0.001), normal = normalize(input.normalWS);
                normal = dot(normal, eye) < 0.0 ? -normal : normal;
                float facing = saturate(dot(normal, eye));
                half3 colour = (half3)input.colour.rgb;
                UNITY_BRANCH
                if (_WonderKind > 3.5)
                {
                    // ── Paint: lit like the stone it stands on. ──
                    bool metal = input.colour.w < 0.0;
                    half3 lit, shine;
                    half open;
                    if (!FishDungeonLight(input.positionWS, (half3)normal, (half3)normal, (half3)eye, metal ? 0.38h : 0.85h, metal ? 0.55h : 0.0h, lit, shine, open))
                    {
                        lit = 0.25h;
                        shine = 0.0h;
                    }
                    // No two spots of it are quite the same.
                    float worn = BelowNoise(input.uvAt.zw * 3.1 + input.positionWS.y * 2.3);
                    colour *= (half)(0.78 + 0.4 * worn);
                    colour = colour * (lit * FishDungeonMadeOut(colour) + FishTrilight((half3)normal) * open * (open > 0.002h ? 1.0h : 0.0h)) + shine * (metal ? input.colour.rgb * 2.2 : 1.0h);
                    colour = FishDungeonHeldUnderWhite(colour);
                    return half4(FishDungeonHazedAt(colour, distance, input.positionWS), 1.0h);
                }
                if (_WonderKind < 0.5)
                {
                    // ── Crystal: deep in the middle, bright at its rims and edges, flaws in it that shift with the eye. ──
                    float rim = pow(1.0 - facing, 2.6);
                    float3 inside = refract(-eye, normal, 0.66);
                    float3 deep = input.positionWS + inside * 0.9;
                    float flaw = BelowNoise(deep.xz * 1.9 + deep.y * 1.3) * 0.6 + BelowNoise(deep.xy * 4.3 + deep.z * 2.1) * 0.4;
                    // What grew has edges; what flowed and set has none, and is dark but for what runs through it (colour.w over 1.5).
                    bool flowed = input.colour.w > 1.5;
                    float2 edge = min(input.uvAt.xy, 1.0 - input.uvAt.xy);
                    float line_ = flowed ? 0.0 : 1.0 - smoothstep(0.0, 0.05, min(edge.x, 0.5));
                    float beat = 0.92 + 0.08 * sin(t * 0.94 + input.uvAt.z * 0.35 + input.uvAt.w * 0.21);
                    float3 up = float3(0.35, 0.86, 0.36);
                    float glint = pow(saturate(dot(normalize(up + eye), normal)), 90.0) * 0.9;
                    float body = 0.20 + 0.75 * flaw * flaw + 0.55 * rim + 0.35 * line_;
                    if (flowed)
                    {
                        float vein = BelowNoise(float2(deep.x + deep.z, deep.y * 0.16) * 1.15) * 0.62 + BelowNoise(float2(deep.x - deep.z, deep.y * 0.34 + 5.0) * 2.7) * 0.38;
                        body = 0.10 + 2.4 * pow(saturate(vein * 1.25 - 0.22), 4.0) + 0.45 * rim;
                        glint += pow(saturate(dot(normalize(float3(-0.55, 0.42, -0.6) + eye), normal)), 42.0) * 0.45;
                    }
                    colour *= (half)(body * beat);
                    // What flowed and has a colour of its own throws that colour back, from its edge as well.
                    half most = (half)max(input.colour.r, max(input.colour.g, max(input.colour.b, 0.001)));
                    half own = flowed ? saturate((most - (half)min(input.colour.r, min(input.colour.g, input.colour.b))) / most) : 0.0h;
                    half3 back = (half3)_WonderBack.rgb * lerp((half3)1.0, (half3)input.colour.rgb / most * 0.55h, own);
                    colour += (half3)(back * (0.12 + 0.5 * rim) * (0.4 + 0.6 * saturate(normal.y * 0.5 + 0.5)) + (input.colour.rgb * 0.5 + 0.5 - 0.35 * own) * glint);
                }
                else if (_WonderKind < 1.5)
                {
                    colour *= (half)(0.86 + 0.14 * sin(t * 1.07 + input.uvAt.z * 0.9 + input.uvAt.w * 1.7));
                }
                else
                {
                    // ── What falls: molten rock with a skin that tears as it goes down, or sand. ──
                    float2 falls = WonderFalling(input.uvAt.xy, t, input.colour.w > 0.5 ? 2.0 : 5.0);
                    float torn = WonderTorn(input.torn, input.uvAt.xy, t, input.colour.w > 0.5 ? 2.0 : 5.0);
                    clip(torn);
                    if (input.colour.w > 0.5)
                    {
                        // Hot in its middle and where the skin is torn; dark skin hangs down its edges.
                        float skin = smoothstep(0.30, 0.62, BelowNoise(float2(input.uvAt.x * 1.1 + 2.0, (input.uvAt.y - t * 2.0) * 0.22)) * 0.6 + falls.y * 0.55);
                        float heat = saturate(skin * (0.45 + 0.65 * facing) * saturate(torn * 2.6 + 0.25) + 0.10);
                        colour = (half3)(float3(0.05, 0.010, 0.006) + float3(0.95, 0.13, 0.008) * smoothstep(0.05, 0.55, heat) + float3(1.1, 0.62, 0.14) * pow(heat, 2.6));
                    }
                    else
                    {
                        float3 up = float3(0.2, 0.9, 0.2);
                        colour *= (half)((0.45 + 0.65 * falls.y) * (0.6 + 0.4 * saturate(dot(normal, up) + 0.6)));
                        colour *= (half3)(_WonderBack.rgb * 1.3 + 0.12);
                    }
                }
                colour = FishDungeonHeldUnderWhite(colour);
                return half4(FishDungeonHazedAt(colour, distance, input.positionWS), 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
