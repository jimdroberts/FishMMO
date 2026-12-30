// What floats, falls and flies in a dungeon's air round the camera, the mist along its floors and the flames of its fires
// (DungeonAirDrawer.cs): one mesh of loose quads, placed and lit here from the dungeon's light field (FishDungeonField.hlsl).
// A mote has its own place in a box that goes with the camera and wraps at its edges, so it hangs still in the world; it is
// seen by the light that falls on it, and never in the rock. Nothing here reads the depth texture, which the lowest quality
// has not got: a puff thins out toward the walls and the floor by the plan instead.
// Dust, snow and mist are as large, as quick and as thick in a hall built for giants as in any other; the flames grow with it.
Shader "FishMMO/Dungeon Air"
{
    Properties
    {
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+45"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "DungeonAir"
            Tags { "LightMode" = "UniversalForward" }
            // Light added where alpha is 0 (sparks, flames), laid over where it is not (snow, mist).
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma use_dxc vulkan
            #pragma target 3.5
            #pragma vertex AirVertex
            #pragma fragment AirFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishAmbient.hlsl"
            #include "Assets/FishMMO/Shaders/Surface/FishDungeonField.hlsl"

            #define AIR_FIRES 16
            #define AIR_PER_FIRE 8

            CBUFFER_START(UnityPerMaterial)
            float4 _AirColour;   // rgb its colour, a how much one covers
            float4 _AirKind;     // x shape (DungeonMoteShape; 10 a flame), y where (DungeonMoteWhere), z size, w swirl
            float4 _AirBox;      // xyz the box round the camera, w how many of the quads are used
            float4 _AirMoved;    // xyz how far they have drifted, w how high what keeps to the floor stands
            float4 _AirWay;      // xyz the way they go, metres a second
            float4 _AirGlow;     // x light of its own, y how much it blinks, z this kind's place among the seeds
            float4 _AirFirePlaces[AIR_FIRES];    // xyz the foot of the flame, w its height, 0 for none
            float4 _AirFireColours[AIR_FIRES];   // rgb the brightest channel 1, w the beat of its light
            CBUFFER_END

            struct Attributes
            {
                float3 seed : POSITION;
                float3 corner : TEXCOORD0;   // xy -1..1, z which quad
                float4 own : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;       // xy -1..1, z its own number
                half4 colour : TEXCOORD1;    // rgb lit, a covers
                nointerpolation float2 kind : TEXCOORD2;   // x the shape, y a turn or a flame's scroll
                float3 inCell : TEXCOORD3;                 // a puff's: the world's metres from its cell's corner, up from its floor
                nointerpolation float4 walls : TEXCOORD4;  // a puff's: 1 where something stands, north, east, south, west
                nointerpolation float4 corners : TEXCOORD5; // and past the corners, from the one between north and east on
            };

            Varyings Gone()
            {
                Varyings o = (Varyings)0;
                // Behind everything: the whole quad falls outside the view.
                o.positionCS = float4(0.0, 0.0, -10.0, 1.0);
                return o;
            }

            float3 ToWorld(float3 p)
            {
                // The building is turned and sized alike every way, so turning back is the transpose, and the size twice.
                float3 q = p - _FishDungeonToGrid._m03_m13_m23;
                return mul(q, (float3x3)_FishDungeonToGrid) * (_FishDungeonNow.y * _FishDungeonNow.y);
            }

            /// What lights a mote, its place in the dungeon's metres: the bounce, the sky, and the fires it sees, those ahead of it most of all (dust glows against the light).
            float3 LightOn(float3 at, float3 toEye, int3 cell, uint4 sides, half4 grid)
            {
                float fires = FishDungeonByDay(FishDungeonDay(grid.a));
                float3 light = grid.rgb * 1.2 * fires + (FishTrilight(half3(0.0h, 1.0h, 0.0h)) + _MainLightColor.rgb * 0.25) * saturate(grid.a);
                int2 list = FishDungeonLightsOf(cell);
                [loop]
                for (int i = 0; i < 8 && list.x >= 0; i++)
                {
                    float4 two = LOAD_TEXTURE2D_LOD(_FishDungeonLists, int2(list.x + (i >> 1), list.y), 0);
                    uint2 bytes = (uint2)(((i & 1) == 0 ? two.xy : two.zw) * 255.0 + 0.5);
                    uint number = bytes.x + ((bytes.y & 127u) << 8);
                    if (number == 0u)
                    {
                        break;
                    }
                    number -= 1u;
                    int2 from = int2(number % FISH_DUNGEON_LIGHTS_ACROSS, number / FISH_DUNGEON_LIGHTS_ACROSS * 2u);
                    float4 place = LOAD_TEXTURE2D_LOD(_FishDungeonLights, from, 0);
                    float3 way = place.xyz - at;
                    float distance = length(way);
                    if (distance >= place.w)
                    {
                        continue;
                    }
                    float strength = FishDungeonFalloff(distance, place.w);
                    strength *= bytes.y < 128u ? FishDungeonClear(at, place.xyz, sides, FISH_DUNGEON_FLAME_WIDTH) : 1.0;
                    float ahead = saturate(-dot(way / max(distance, 1e-3), toEye));
                    ahead *= ahead;
                    float4 colour = LOAD_TEXTURE2D_LOD(_FishDungeonLights, int2(from.x, from.y + 1), 0);
                    light += colour.rgb * (fires * strength * (0.35 + 1.6 * ahead * ahead) * FishDungeonFlicker(colour.w));
                }
                return light;
            }

            /// What stands low down in and round a cell (DungeonLightField.Low): x a bit a side, and 16 where a flight fills the cell; y a bit
            /// a corner, from the one between north and east on.
            uint2 LowDown(int3 cell)
            {
                uint word = FishDungeonWord(FishDungeonCounts().x + FishDungeonNumber(cell));
                return uint2(word >> 20 & 31u, word >> 25 & 15u);
            }

            Varyings Flame(Attributes input)
            {
                Varyings o = (Varyings)0;
                int fire = (int)input.corner.z / AIR_PER_FIRE, part = (int)input.corner.z % AIR_PER_FIRE;
                float4 place = _AirFirePlaces[min(fire, AIR_FIRES - 1)];
                float4 colour = _AirFireColours[min(fire, AIR_FIRES - 1)];
                if (place.w <= 0.0)
                {
                    return Gone();
                }
                float t = _FishDungeonNow.x, size = _FishDungeonNow.y;
                float3 foot = ToWorld(place.xyz);
                // The higher a flame, the slower it licks.
                float lick = t / sqrt(size);
                float3 toEye = _WorldSpaceCameraPos.xyz - foot;
                float distance = length(toEye);
                float3 level = normalize(float3(toEye.x, 0.0, toEye.z) + float3(1e-4, 0.0, 0.0));
                float3 side = float3(level.z, 0.0, -level.x);
                float burn = FishDungeonFlicker(colour.w);
                float far = saturate((45.0 - distance / size) / 12.0);
                float3 at;
                if (part < 4)
                {
                    // Tongues: the tallest in the middle.
                    float turn = input.own.w * 6.2831853;
                    float spread = part == 0 ? 0.0 : place.w * 0.085;
                    float height = place.w * (part == 0 ? 1.15 : 0.6 + 0.35 * input.own.y) * (0.82 + 0.18 * sin(lick * (5.0 + part) + turn)) * lerp(0.7, 1.1, burn);
                    float width = height * (part == 0 ? 0.46 : 0.4);
                    float up = input.corner.y * 0.5 + 0.5;
                    at = foot + side * (cos(turn) * spread) + level * (sin(turn) * spread);
                    at += side * (input.corner.x * width + sin(lick * 3.0 + turn) * 0.08 * height * up * up) + float3(0.0, up * height, 0.0);
                    o.uv = float3(input.corner.xy, input.own.x);
                    o.colour = half4((half3)colour.rgb * (half)(1.1 * burn * far), (half)far);
                    o.kind = float2(10.0, lick * (part & 1 ? 1.3 : 1.7));
                }
                else
                {
                    // Sparks: each rises, wanders and goes out, no quicker from a large fire.
                    float life = frac(t / size * (part & 1 ? 0.4 : 0.3) + input.own.x);
                    float turn = input.own.w * 6.2831853;
                    at = foot + float3(0.0, place.w * (0.5 + life * (2.2 + input.own.y)), 0.0) + (side * sin(turn + life * 5.0) + level * cos(turn + life * 4.0)) * place.w * (0.1 + 0.45 * life);
                    float wide = max(0.0045, distance * 0.0012) * (1.0 - 0.6 * life);
                    at += (side * input.corner.x + float3(0.0, 1.0, 0.0) * input.corner.y) * wide;
                    o.uv = float3(input.corner.xy, 0.0);
                    o.colour = half4((half3)lerp(colour.rgb, (float3)1.0, 0.25) * (half)(2.0 * (1.0 - life) * far * step(input.own.z, 0.35 + 0.5 * frac(colour.w))), 0.0h);
                    o.kind = float2(0.0, 0.0);
                }
                o.positionCS = TransformWorldToHClip(at);
                return o;
            }

            /// The shine round a lamp or a fire: never smaller than a few pixels, so that across the largest hall it is still a light.
            Varyings Halo(Attributes input)
            {
                int number = (int)input.corner.z;
                int2 from = int2(number % FISH_DUNGEON_LIGHTS_ACROSS, number / FISH_DUNGEON_LIGHTS_ACROSS * 2);
                float4 colour = LOAD_TEXTURE2D_LOD(_FishDungeonLights, int2(from.x, from.y + 1), 0);
                float bright = max(colour.r, max(colour.g, colour.b));
                if (colour.w < 1000.0 || bright <= 0.0)
                {
                    return Gone();
                }
                float3 at = ToWorld(LOAD_TEXTURE2D_LOD(_FishDungeonLights, from, 0).xyz);
                float3 toEye = _WorldSpaceCameraPos.xyz - at;
                float distance = length(toEye);
                toEye /= max(distance, 1e-3);
                float size = _FishDungeonNow.y;
                float wide = max(0.85 * size, distance * 7.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y));
                // Before whatever holds it.
                at += toEye * min(0.45 * size, distance * 0.5);
                at += (UNITY_MATRIX_V[0].xyz * input.corner.x + UNITY_MATRIX_V[1].xyz * input.corner.y) * wide;
                // The haze takes a light more slowly than it takes a wall. Near by it is the flame itself that one sees.
                float shown = exp(-_FishDungeonNow.w * distance * 0.55) * lerp(0.35, 1.0, saturate((distance / size - 4.0) / 16.0)) * FishDungeonFlicker(colour.w);
                Varyings o = (Varyings)0;
                o.positionCS = TransformWorldToHClip(at);
                o.uv = float3(input.corner.xy, 0.0);
                o.colour = half4((half3)(colour.rgb / bright * shown * 0.9), 0.0h);
                o.kind = float2(11.0, 0.0);
                return o;
            }

            Varyings AirVertex(Attributes input)
            {
                if (_FishDungeonSize.w < 0.75 || input.corner.z >= _AirBox.w)
                {
                    return Gone();
                }
                if (_AirKind.x > 10.5)
                {
                    return Halo(input);
                }
                if (_AirKind.x > 9.5)
                {
                    return Flame(input);
                }
                float t = _FishDungeonNow.x;
                int shape = (int)round(_AirKind.x), where = (int)round(_AirKind.y);
                float3 seed = frac(input.seed + float3(_AirGlow.z, _AirGlow.z * 2.0, _AirGlow.z * 3.0));
                float4 own = frac(input.own + _AirGlow.z);
                // Along the grid's axes, but in the world's metres.
                float size = _FishDungeonNow.y, storey = FISH_DUNGEON_CELL * size;
                float3 eye = mul(_FishDungeonToGrid, float4(_WorldSpaceCameraPos.xyz, 1.0)).xyz * size;

                // ── Where it is: its place in the box, moved on, wandering, and wrapped round the camera. ──
                float3 at = seed * _AirBox.xyz + _AirMoved.xyz;
                // The fires' clock starts over unseen only at whole hundredths.
                float3 rate = floor(lerp(30.0, 90.0, own.xyz)) * 0.01;
                // What keeps to the floor has a whole storey folded into its layer: its ups and downs are as much larger.
                at += _AirKind.w * float3(sin(t * rate.x + own.y * 6.28), 0.45 * (where == 3 ? size : 1.0) * sin(t * rate.y + own.z * 6.28), sin(t * rate.z + own.x * 6.28));
                float3 round_ = eye;
                if (where == 3)
                {
                    // Shared with the storey over or under it only from near its floor or its ceiling: in a high hall the eye is always low.
                    float low = floor(eye.y / storey) * storey, up = eye.y - low;
                    round_.y = low + 0.5 * storey + min(up - 2.5, 0.0) + max(up - storey + 2.5, 0.0);
                }
                float3 off = (frac((at - round_) / _AirBox.xyz + 0.5) - 0.5) * _AirBox.xyz;
                at = round_ + off;
                float3 edge = abs(off) / (0.5 * _AirBox.xyz);
                float shown = 1.0 - smoothstep(0.7, 1.0, max(max(edge.x, edge.z), where == 3 ? 0.0 : edge.y));
                int3 cell = (int3)floor(at / storey);
                if (where == 3)
                {
                    at.y = (float)cell.y * storey + frac(at.y / storey) * _AirMoved.w;
                }
                at /= size;
                uint4 sides = FishDungeonSides(cell);
                if (!FishDungeonHolds(sides) || (where == 3 && (sides.y & FISH_DUNGEON_FLAG_A) != 0u))
                {
                    return Gone();
                }
                uint2 low = uint2(0u, 0u);
                float raised = 0.0;
                if (where == 3)
                {
                    low = LowDown(cell);
                    if ((low.x & 16u) != 0u)
                    {
                        return Gone();
                    }
                    // What keeps to the floor lies on a raised one, not in it.
                    raised = FishDungeonRaised(sides.w);
                    at.y += raised;
                }
                half4 grid = FishDungeonGridAt(at, cell, sides);
                grid.a = saturate(grid.a);
                shown *= where == 1 ? 1.0 - smoothstep(0.35, 0.6, grid.a) : where == 2 ? smoothstep(0.2, 0.5, grid.a) : 1.0;

                float3 world = ToWorld(at);
                float3 toEye = _WorldSpaceCameraPos.xyz - world;
                float distance = length(toEye);
                toEye /= max(distance, 1e-3);
                bool puff = shape == 5;
                shown *= puff ? smoothstep(0.8, 3.5, distance) : smoothstep(0.12, 0.6, distance);
                if (shown <= 0.002)
                {
                    return Gone();
                }

                // ── Its light and its colour. ──
                float3 light = LightOn(at, FishDungeonTurned(toEye), cell, sides, grid);
                light /= 1.0 + 0.25 * max(light.r, max(light.g, light.b));
                // Mist and fumes scatter what crosses them: brighter than the floor they lie on.
                light *= puff ? 2.0 : 1.0;
                float glow = _AirGlow.x;
                if (_AirGlow.y > 0.0)
                {
                    float beat = saturate(sin(t * (floor(own.w * 60.0 + 50.0) * 0.01) + own.x * 6.28));
                    glow *= lerp(1.0, beat * beat * beat * beat, _AirGlow.y);
                }

                // ── The quad. ──
                float half_ = 0.5 * _AirKind.z * lerp(0.6, 1.4, own.w);
                // Never less than a pixel or so, and as much fainter as it is made wider: it does not flicker as the camera turns.
                float least = distance * 1.6 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float drawn = max(half_, least);
                float thinned = saturate(half_ * half_ / (drawn * drawn) * 4.0);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float2 corner = input.corner.xy;
                // The quad is wider than the mote: most shapes are soft and end well inside it. What lies on a floor lies flat.
                drawn *= puff ? 1.5 : 2.0;
                corner.y *= puff && where == 3 ? 0.4 : 1.0;
                if (shape == 6)
                {
                    // Drawn out along its way, across the view.
                    float3 way = mul(_AirWay.xyz, (float3x3)_FishDungeonToGrid) * size;
                    way -= toEye * dot(way, toEye);
                    float speed = length(way);
                    up = speed > 1e-3 ? way / speed : up;
                    right = normalize(cross(up, toEye));
                    corner.y *= 1.0 + min(speed * 9.0, 40.0);
                }
                else if (shape == 2 || shape == 3 || shape == 1)
                {
                    float turn = own.x * 6.28 + t * (floor(own.y * 160.0 - 80.0) * 0.01);
                    float s, c;
                    sincos(turn, s, c);
                    corner = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);
                    // A scrap is seen edge-on by turns, a crystal only as it flashes.
                    float flat_ = sin(t * (floor(own.z * 200.0 + 100.0) * 0.01) + own.y * 6.28);
                    if (shape == 2)
                    {
                        corner.y *= 0.25 + 0.75 * abs(flat_);
                        light *= 0.7 + 0.5 * flat_;
                    }
                    else if (shape == 3)
                    {
                        float flash = flat_ * flat_;
                        flash *= flash;
                        flash *= flash;
                        light *= 0.15 + 7.0 * flash * flash;
                        drawn *= 1.0 + 2.0 * flash;
                    }
                }
                float3 pin = world + (right * corner.x + up * corner.y) * drawn;
                float cover = _AirColour.a * shown * thinned;
                float3 seen = _AirColour.rgb * light * cover + _AirColour.rgb * (glow * shown * max(thinned, 0.3));
                // The room's haze takes them as it takes the walls.
                float through = exp(-_FishDungeonNow.w * distance);
                seen *= through;
                cover *= through;

                Varyings o = (Varyings)0;
                o.positionCS = TransformWorldToHClip(pin);
                o.uv = float3(input.corner.xy, own.x);
                // A bubble and a glint cover nothing, dust hardly anything: what covers would darken a lit wall behind it.
                o.colour = half4((half3)seen, (half)(shape == 4 || shape == 3 ? 0.0 : shape == 0 ? cover * 0.35 : cover));
                o.kind = float2(shape, own.y * 6.28);
                o.inCell = (mul(_FishDungeonToGrid, float4(pin, 1.0)).xyz - (float3)cell * FISH_DUNGEON_CELL - float3(0.0, raised, 0.0)) * size;
                // Nothing stands on an open side, nor on one with a pier at its end (over 4).
                uint4 kinds = sides & FISH_DUNGEON_KIND;
                o.walls = (kinds == 1u || kinds > 4u) ? 0.0 : 1.0;
                // The flank of a flight, the edge of a raised floor and a low wall stand in the way of what lies on this one.
                o.walls = max(o.walls, (float4)(uint4(low.x, low.x >> 1u, low.x >> 2u, low.x >> 3u) & 1u));
                o.corners = (float4)(uint4(low.y, low.y >> 1u, low.y >> 2u, low.y >> 3u) & 1u);
                return o;
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 n = frac(sin(float4(dot(i, float2(12.71, 31.17)), dot(i + float2(1.0, 0.0), float2(12.71, 31.17)), dot(i + float2(0.0, 1.0), float2(12.71, 31.17)), dot(i + 1.0, float2(12.71, 31.17)))) * 437.585);
                return lerp(lerp(n.x, n.y, f.x), lerp(n.z, n.w, f.x), f.y);
            }

            half4 AirFragment(Varyings input) : SV_Target
            {
                float2 p = input.uv.xy;
                float r2 = dot(p, p), r = sqrt(r2);
                int shape = (int)round(input.kind.x);
                if (shape == 10)
                {
                    // A tongue of flame: round at its foot, torn at its tip by noise that scrolls up it; white at its heart.
                    float up = p.y * 0.5 + 0.5;
                    float n = Noise(float2(p.x * 1.6 + input.uv.z * 40.0, up * 2.6 - input.kind.y)) * 0.65 + Noise(float2(p.x * 3.7 + input.uv.z * 90.0, up * 5.5 - input.kind.y * 2.0)) * 0.35;
                    float wide = smoothstep(0.0, 0.2, up) * pow(saturate(1.0 - up), 0.7) + 0.03;
                    float body = saturate(1.0 - abs(p.x + (n - 0.5) * 0.7 * up) / wide) * saturate((1.0 - up) * 1.6 + (n - 0.55) * 1.2);
                    float heat = saturate(body * (1.2 - up * 0.7));
                    half3 own = input.colour.rgb;
                    half most = max(own.r, max(own.g, own.b));
                    // Deep in its own colour at the edge, that colour within, and pale only at the heart.
                    half3 flame = lerp(own * own * 0.55h, own, (half)saturate(heat * 2.2));
                    flame = lerp(flame, lerp(own, half3(most, most, most), 0.6h), (half)saturate(heat * 2.2 - 1.0));
                    // It covers some of what is behind it: before a bright wall a flame that only adds is lost.
                    half solid = (half)saturate(body * 1.6);
                    return half4(flame * solid, 0.75h * solid * input.colour.a);
                }
                if (shape == 11)
                {
                    // A small bright heart and a wide faint shine.
                    float soft = saturate(1.0 - r), heart = saturate(1.0 - r * 4.0);
                    return half4(lerp(input.colour.rgb, max(input.colour.r, max(input.colour.g, input.colour.b)), (half)(heart * 0.5)) * (half)(soft * soft * soft * 0.55 + heart), 0.0h);
                }
                float a;
                if (shape == 1)
                {
                    float arms = abs(cos(1.5 * atan2(p.y, p.x) + input.kind.y));
                    a = saturate((0.4 + 0.6 * arms * arms - r) * 4.0) * (1.0 - 0.5 * r);
                }
                else if (shape == 2)
                {
                    // A leaf, a petal or a scrap: a stalk, a point, an edge notched more on some than on others, curled along its rib.
                    float along = p.x, across = p.y + 0.2 * sin(along * 1.7 + input.kind.y) * (1.0 - along * along);
                    float notch = input.uv.z * input.uv.z * 0.2 * abs(sin(along * 8.0 + input.kind.y));
                    float wide = pow(saturate(1.0 - along * along), 0.75) * (0.56 - 0.2 * along - notch);
                    wide = max(wide, 0.045 * step(along, -0.6) * step(-1.0, along));
                    float soft = max(fwidth(across), 0.03);
                    a = saturate((wide - abs(across)) / soft);
                    // Its rib and its veins are darker, and no two leaves are of one colour.
                    float vein = saturate(1.0 - abs(across) / max(0.05, soft)) * 0.4 + 0.18 * smoothstep(0.75, 1.0, sin(along * 15.0 - abs(across) * 12.0));
                    float tint = frac(input.uv.z * 7.3);
                    input.colour.rgb *= (half)(1.0 - vein) * (half3)lerp(float3(0.62, 0.74, 0.6), float3(1.2, 1.02, 0.86), tint);
                }
                else if (shape == 3)
                {
                    float2 q = abs(p);
                    a = saturate(1.0 - r * 2.2) + 0.7 * saturate(1.0 - q.x * 9.0) * saturate(1.0 - q.y) + 0.7 * saturate(1.0 - q.y * 9.0) * saturate(1.0 - q.x);
                }
                else if (shape == 4)
                {
                    a = smoothstep(0.6, 0.86, r) * (1.0 - smoothstep(0.9, 1.0, r)) + 0.9 * saturate(1.0 - length(p - float2(-0.35, 0.4)) * 5.0) + 0.05 * step(r, 0.9);
                }
                else if (shape == 5)
                {
                    float soft = saturate(1.0 - r2);
                    // Torn into wisps that fold over one another as they go by.
                    float2 at = p * 1.5 + input.uv.z * 50.0;
                    float slow = _FishDungeonNow.x * 0.035;
                    at += 1.3 * (Noise(at * 0.8 + float2(slow, -slow)) - 0.5) * float2(1.0, 0.6);
                    float wisps = 0.6 * Noise(at + slow) + 0.28 * Noise(at * 2.3 - slow * 1.7) + 0.12 * Noise(at * 5.1 + slow * 2.6);
                    a = soft * soft * (0.16 + 1.5 * smoothstep(0.24, 0.86, wisps));
                    // Thinner toward whatever stands there, by the plan: the walls, the floor and the ceiling cut no edge into it.
                    float3 q = input.inCell;
                    float size = _FishDungeonNow.y, wide = FISH_DUNGEON_CELL * size;
                    float4 away = float4(wide - q.z, wide - q.x, q.z, q.x) - FISH_DUNGEON_WALL * size;
                    float4 near = saturate(away / 0.6) * input.walls + 1.0 - input.walls;
                    // Past a corner only where both of its sides are open and nothing stands behind them.
                    float4 past = saturate(max(away, away.yzwx) / 0.6) * input.corners + 1.0 - input.corners;
                    a *= near.x * near.y * near.z * near.w * past.x * past.y * past.z * past.w * saturate(q.y / 0.35) * saturate((4.5 * size + 0.1 - q.y) / 0.6);
                }
                else if (shape == 6)
                {
                    a = saturate(1.0 - abs(p.x)) * (1.0 - p.y * p.y);
                }
                else
                {
                    a = saturate(1.0 - r);
                    a *= a * 1.6;
                }
                return input.colour * (half)a;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
