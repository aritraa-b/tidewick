// The meadow. GrassField asks for batches of blades, and this places each one on the terrain by itself,
// so no blade is ever stored. Blades take the colour of the ground they stand on.
Shader "Tidewick/Painterly Grass"
{
    Properties
    {
        [NoScaleOffset] _PaintMasks ("Paint masks", 2D) = "gray" {}
        _Tall ("Tallest blade, metres", Float) = 0.52
        _Short ("Shortest blade, metres", Float) = 0.17
        _Wide ("Blade width, metres", Float) = 0.013
        _Bend ("How far blades hang over", Range(0, 1)) = 0.6
        _Wind ("Wind", Range(0, 1)) = 0.5
        _Root ("Brightness at the root", Range(0, 1)) = 0.36
        _Tip ("Brightness at the tip", Range(1, 2)) = 1.28
        _Through ("Sunlight through the blades", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Paint.hlsl"
            #include "PaintLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Tall, _Short, _Wide;
                half _Bend, _Wind, _Root, _Tip, _Through;
            CBUFFER_END

            // From GrassField.
            float4 _Patch;              // Corner X and Z, size, and how many blades it may hold.
            float4 _GrassReach;         // Full density up to x metres, none after y.
            float4 _GrassKeeper;        // Where the keeper stands, and how far the blades make way.
            half4 _Grass, _GrassShade, _Straw, _GrassLush;
            TEXTURE2D(_GroundNormals);
            TEXTURE2D(_GroundLayers);
            #include "GroundMap.hlsl"
            #include "GrassPaint.hlsl"

            static const uint BladesInBatch = 64, PointsInBlade = 7;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 main : TEXCOORD2;
                half3 shade : TEXCOORD3;
                half2 along : TEXCOORD4;    // 0 at the root to 1 at the tip, and the brush.
            };

            uint Mixed(uint n)
            {
                n = n * 747796405u + 2891336453u;
                n = ((n >> ((n >> 28) + 4)) ^ n) * 277803737u;
                return (n >> 22) ^ n;
            }

            /// Four numbers from 0 to 1 that belong to this blade.
            float4 Chances(uint blade)
            {
                uint seed = Mixed(blade + Mixed(asuint((int)_Patch.x) + Mixed(asuint((int)_Patch.y))));
                uint a = Mixed(seed), b = Mixed(a), c = Mixed(b), d = Mixed(c);
                return float4(a, b, c, d) / 4294967295.0;
            }

            Varyings Vert(uint vertex : SV_VertexID, uint batch : SV_InstanceID)
            {
                uint blade = batch * BladesInBatch + vertex / PointsInBlade;
                uint corner = vertex % PointsInBlade;
                float4 chance = Chances(blade);
                float2 at = _Patch.xy + chance.xy * _Patch.z;
                Varyings o = (Varyings)0;

                // Fewer blades further away. Each one shrinks into the ground before it goes.
                float away = distance(at, _WorldSpaceCameraPos.xz);
                float keep = pow(saturate(_GrassReach.x / max(away, 0.1)), 1.5) * (1 - smoothstep(0.7, 1, away / _GrassReach.y));
                float rank = blade / _Patch.w;
                float grown = saturate((keep - rank) / max(keep * 0.3, 0.0001));

                float2 uv = GroundUv(at);
                float cover = SAMPLE_TEXTURE2D_LOD(_GroundLayers, sampler_LinearClamp, uv, 0).r;
                float bare = 0.45 + 0.35 * chance.z;    // A ragged edge to the meadow.
                half3 normal = normalize(SAMPLE_TEXTURE2D_LOD(_GroundNormals, sampler_LinearClamp, uv, 0).rgb * 2 - 1);
                if (grown <= 0 || cover < bare || normal.y < 0.80)
                {
                    o.positionCS = float4(0, 0, -10, 1);    // Outside the view, so it is never drawn.
                    return o;
                }

                half4 wide;
                half broad;
                MeadowMasks(at, wide, broad);
                half4 tuft = MaskAt(at / 5.3);
                half brush = tuft.r - 0.5;
                MeadowColour(wide, broad, brush + (chance.w - 0.5) * 0.7, o.main, o.shade);

                // Tall in the hollows and short on the open ground, in tufts that lean together.
                float height = lerp(_Short, _Tall, saturate(tuft.g * 0.9 + wide.a * 0.5 - 0.3)) * (0.65 + 0.7 * chance.z);
                height *= grown * smoothstep(bare, bare + 0.35, cover) * (1 + away * 0.004);
                float turn = chance.w * 6.2832 + tuft.a * 5;
                float2 lean = float2(cos(turn), sin(turn));
                float2 wide2 = float2(-lean.y, lean.x);

                float2 windway = normalize(float2(0.85, 0.52));
                float gust = MaskAt(at / 46 - windway * _Time.y * 0.075).g;
                gust = smoothstep(0.38, 0.8, gust);
                float quiver = sin(_Time.y * (3.1 + chance.x * 1.8) + chance.y * 6.28 + at.x * 0.6);
                float2 over = lean * _Bend * (0.5 + chance.z) + windway * _Wind * (0.25 + 1.5 * gust) + lean * quiver * 0.10 * _Wind * (0.5 + gust);

                // Blades make way for the keeper.
                float2 from = at - _GrassKeeper.xz;
                float near = saturate(1 - length(from) / _GrassKeeper.w);
                over += from / max(length(from), 0.05) * near * 1.9;
                float down = 1 - 0.55 * near;

                float ground = GroundHeightAt(uv);
                float t = corner == 6 ? 1 : (corner / 2) * 0.38;
                float side = corner == 6 ? 0 : (corner & 1 ? 1 : -1);
                float narrow = corner >= 4 ? 0.62 : corner >= 2 ? 1 : 0.7;
                float width = _Wide * (0.75 + 0.6 * chance.x) * (1 + away * 0.075) * narrow * saturate(grown * 2);

                float3 place = float3(at.x, ground - 0.02, at.y);
                float2 hang = over * height * t * t;
                place.xz += hang + wide2 * side * width;
                place.y += height * down * (t - 0.32 * t * t * saturate(length(over)));

                o.positionWS = place;
                o.positionCS = TransformWorldToHClip(place);
                // Mostly the ground's own normal: a meadow should shade like one soft surface.
                o.normalWS = normalize(normal + float3(over.x, 0, over.y) * 0.28 * t + float3(wide2.x, 0, wide2.y) * side * 0.18);
                o.along = half2(t, brush);
                half light = lerp(_Root, _Tip + 0.22 * gust, smoothstep(0, 1, t));
                light = lerp(light, 1.04, smoothstep(0.35, 1, away / _GrassReach.y));     // Ends as the ground's own colour.
                o.main *= light;
                o.shade *= light;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                PaintSurface surface;
                surface.position = i.positionWS;
                surface.normal = normalize(i.normalWS);
                surface.main = i.main;
                surface.shade = i.shade;
                surface.brush = i.along.y;
                surface.wet = 0;
                surface.smoothness = 0.1;
                surface.fill = 0;
                half3 ambient, sunColour;
                half3 colour = PaintLight(surface, i.positionCS, ambient, sunColour);

                // Low sun shines through the tips.
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1), true, false);
                half toward = pow(saturate(dot(-GetWorldSpaceNormalizeViewDir(i.positionWS), sun.direction)), 3);
                colour += i.main * sun.color * sun.shadowAttenuation * toward * i.along.x * _Through;
                return half4(BlendDistanceFog(colour, i.positionCS), 1);
            }
            ENDHLSL
        }
    }
}
