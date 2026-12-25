// The shared surface for everything solid in Tidewick. Moss, barnacles, wetness and glow are
// sliders on one shader, so the sea can change an item's look without a new model.
Shader "Tidewick/Painterly"
{
    Properties
    {
        [Header(Paint)]
        _BaseColor ("Main colour", Color) = (0.8, 0.8, 0.8, 1)
        _ShadeColor ("Shadow colour", Color) = (0.45, 0.45, 0.5, 1)
        [NoScaleOffset] _BaseMap ("Painted texture", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Surface detail", 2D) = "bump" {}
        _BumpScale ("Surface detail strength", Range(0, 2)) = 1
        [NoScaleOffset] _PaintMasks ("Paint masks", 2D) = "gray" {}
        _BrushMetres ("Brush size, metres", Float) = 4
        _BrushStrength ("Brush strength", Range(0, 0.3)) = 0.13
        [Toggle] _PaintMoves ("Paint moves with the object", Float) = 0

        [Header(Sway)]
        _Sway ("Sway, metres (vertex colour red)", Range(0, 1)) = 0
        _SwayUnderWater ("Extra sway under water", Range(0, 1)) = 0

        [Toggle] _SoftLeaves ("Both sides of a leaf catch the same light", Float) = 0
        [Toggle] _Kelp ("Floats up with the sea", Float) = 0
        // Scripts also switch the keyword _MAKES_WAY on.
        [Enum(No, 0, In front of the keeper, 1, Only close up, 2)] _MakesWay ("Thins out for the camera", Float) = 0

        [Header(Switches)]
        _Moss ("Moss", Range(0, 1)) = 0
        _MossColor ("Moss colour", Color) = (0.561, 0.651, 0.353, 1)
        _MossShade ("Moss shadow", Color) = (0.337, 0.420, 0.310, 1)
        _Barnacles ("Barnacles", Range(0, 1)) = 0
        _BarnacleColor ("Barnacle colour", Color) = (0.851, 0.824, 0.769, 1)
        _BarnacleMetres ("Barnacle patch size, metres", Float) = 1.8
        _Wetness ("Wetness", Range(0, 1)) = 0
        [Toggle] _TideWet ("The tide wets it", Float) = 1
        _Glow ("Exchange glow", Range(0, 1)) = 0
        _GlowColor ("Glow colour", Color) = (0.553, 0.941, 0.824, 1)
        _Rim ("Rim light", Range(0, 1)) = 0
        _Fill ("Fill light in shade, for people", Range(0, 2)) = 0
        [HDR] _Lit ("Lit from within at night", Color) = (0, 0, 0, 1)
        _LitByDay ("How much of that shows by day", Range(0, 1)) = 0

        [Header(Shine)]
        _DrySmoothness ("Dry smoothness", Range(0, 1)) = 0.1
        _WetSmoothness ("Wet smoothness", Range(0, 1)) = 0.75
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _ShadeColor;
        half4 _MossColor;
        half4 _MossShade;
        half4 _BarnacleColor;
        half4 _GlowColor;
        half4 _Lit;
        half _LitByDay;
        float _BrushMetres;
        float _BarnacleMetres;
        half _BrushStrength;
        half _BumpScale;
        half _Sway;
        half _SwayUnderWater;
        half _Kelp;
        half _SoftLeaves;
        half _MakesWay;
        half _PaintMoves;
        half _Moss;
        half _Barnacles;
        half _Wetness;
        half _TideWet;
        half _Glow;
        half _Rim;
        half _Fill;
        half _DrySmoothness;
        half _WetSmoothness;
        half _Cull;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        half4 tangentOS : TANGENT;
        half4 colour : COLOR;
        float2 uv : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    #define TIDEWICK_SEA_HEIGHT
    float _SeaHeight;

    /// World position, with plants bending in the wind, or further in the sea.
    float3 Placed(Attributes i)
    {
        float3 position = TransformObjectToWorld(i.positionOS.xyz);
        if (_Kelp > 0.5)
        {
            // Water holds kelp up. It lies along the surface, and slumps when the sea leaves.
            float root = GetObjectToWorldMatrix()._m13;
            float held = max(_SeaHeight - root - 0.05, 1.1);
            float tall = position.y - root;
            if (tall > held) position.y = root + held + (tall - held) * 0.12;
        }
        if (_Sway + _SwayUnderWater > 0)
        {
            float under = smoothstep(0, 0.6, _SeaHeight - position.y);
            float reach = i.colour.r * (_Sway + _SwayUnderWater * under);
            float beat = _Time.y * lerp(1.7, 0.9, under) + dot(position.xz, 0.45);
            position.xz += reach * float2(sin(beat) + 0.35 * sin(beat * 2.3 + position.y), 0.7 * cos(beat * 0.8 + position.y * 0.6));
        }
        return position;
    }

    /// The keeper's chest. The last number is 1 while the player looks at them, and 0 in the short scenes.
    float4 _KeeperAt;

    /// How wide the clear view on the keeper is. 1 while they walk, and less while they sit where nothing hides them.
    float _KeeperWindow;

    /// Leaves, lanterns and roofs thin out close to the camera, and between it and the keeper. The keeper and Moti only
    /// thin out close up, where a wall has pushed the camera into them. The shadows stay.
    void MakeWay(float3 position, float2 pixel)
    {
        #ifdef _MAKES_WAY
        float3 eye = GetCameraPositionWS();
        float3 here = position - eye, there = _KeeperAt.xyz - eye;
        float along = dot(here, there) / max(dot(there, there), 0.01);
        float aside = length(here - there * along) / max(along, 0.01);
        half close = 1 - smoothstep(0.6, 1.7, length(here));
        half between = (1 - smoothstep(0.85, 1.5, aside / max(_KeeperWindow, 0.01))) * (1 - smoothstep(0.8, 0.92, along)) * step(0, along) * step(_MakesWay, 1.5);
        clip(InterleavedGradientNoise(pixel, 0) - max(close, between) * _KeeperAt.w);
        #endif
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _MAKES_WAY
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Paint.hlsl"
            #include "PaintLight.hlsl"

            TEXTURE2D(_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BaseMap);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 paint : TEXCOORD2;
                half3 paintNormal : TEXCOORD3;
                float2 uv : TEXCOORD4;
                half4 tangentWS : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionWS = Placed(i);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.tangentWS = half4(TransformObjectToWorldDir(i.tangentOS.xyz), i.tangentOS.w * GetOddNegativeScale());

                float3x3 toWorld = (float3x3)GetObjectToWorldMatrix();
                float3 size = float3(length(toWorld._m00_m10_m20), length(toWorld._m01_m11_m21), length(toWorld._m02_m12_m22));
                o.paint = _PaintMoves > 0.5 ? i.positionOS.xyz * size : o.positionWS;
                o.paintNormal = _PaintMoves > 0.5 ? i.normalOS : o.normalWS;
                return o;
            }

            /// The way barnacles lean the surface, from their heights just beside this point.
            half3 BarnacleSlope(float3 paint, half3 paintNormal, half here)
            {
                const float beside = 0.008;
                half3 side = normalize(cross(paintNormal, abs(paintNormal.y) < 0.9 ? half3(0, 1, 0) : half3(1, 0, 0)));
                half3 other = cross(paintNormal, side);
                half a = PaintFromAllSides(paint + side * beside, paintNormal).b - here;
                half b = PaintFromAllSides(paint + other * beside, paintNormal).b - here;
                half3 slope = side * a + other * b;
                return _PaintMoves > 0.5 ? TransformObjectToWorldDir(slope, false) : slope;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                MakeWay(i.positionWS, i.positionCS.xy);
                half3 normal = normalize(front || _SoftLeaves > 0.5 ? i.normalWS : -i.normalWS);
                half3 paintNormal = normalize(i.paintNormal);
                // Simple shapes made by scripts have no tangents, and no surface detail either.
                if (dot(i.tangentWS.xyz, i.tangentWS.xyz) > 0.1)
                {
                    half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv), _BumpScale);
                    half3 side = cross(normal, i.tangentWS.xyz) * i.tangentWS.w;
                    normal = normalize(detail.x * i.tangentWS.xyz + detail.y * side + detail.z * normal);
                }
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);

                half4 masks = PaintFromAllSides(i.paint / _BrushMetres, paintNormal);
                half brush = masks.r - 0.5;
                half patches = masks.g;

                half3 painted = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 main = _BaseColor.rgb * painted;
                half3 shade = _ShadeColor.rgb * painted;

                if (_Moss > 0)
                {
                    half reach = normal.y * 0.6 + patches * 0.9 + brush * 0.25;
                    half cover = smoothstep(0, 0.1, reach - lerp(1.45, 0.15, _Moss));
                    main = lerp(main, _MossColor.rgb, cover);
                    shade = lerp(shade, _MossShade.rgb, cover);
                }

                half tideWet = TideWet(i.positionWS.y, patches);
                half wet = max(_Wetness, _TideWet * tideWet);

                if (_Barnacles > 0)
                {
                    float3 crustAt = i.paint / _BarnacleMetres;
                    half4 crust = PaintFromAllSides(crustAt, paintNormal);
                    half cover = smoothstep(0, 0.12, patches - lerp(0.85, 0.2, _Barnacles));
                    half shell = crust.b * cover;
                    half edge = smoothstep(0.08, 0.2, shell);
                    main = lerp(main, _BarnacleColor.rgb * lerp(0.45, 1.05, smoothstep(0.1, 0.6, crust.b)), edge);
                    shade = lerp(shade, _BarnacleColor.rgb * 0.5, edge);
                    normal = normalize(normal - BarnacleSlope(crustAt, paintNormal, crust.b) * edge * 2.2);
                }

                half tone = (1 + 2 * brush * _BrushStrength) * WetTone(wet);
                PaintSurface surface;
                surface.position = i.positionWS;
                surface.normal = normal;
                surface.main = main * tone;
                surface.shade = shade * tone;
                surface.brush = brush;
                surface.wet = wet;
                surface.smoothness = lerp(_DrySmoothness, _WetSmoothness, wet);
                surface.fill = _Fill;
                half3 ambient, sunColour;
                half3 colour = PaintLight(surface, i.positionCS, ambient, sunColour);

                half rim = pow(1 - saturate(dot(normal, view)), 3);
                colour += _Rim * smoothstep(0.35, 0.6, rim) * (ambient + sunColour * 0.4);

                if (_Glow > 0)
                {
                    half breath = 0.85 + 0.15 * sin(_Time.y * 1.6 + patches * 6);
                    colour = lerp(colour, _GlowColor.rgb, 0.35 * _Glow);
                    colour += _GlowColor.rgb * _Glow * breath * (0.25 + 1.3 * rim + 0.5 * saturate(brush * 2));
                }
                colour += _Lit.rgb * painted * max(_TideNight, _LitByDay);

                return half4(BlendDistanceFog(colour, i.positionCS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 Vert(Attributes i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 position = Placed(i);
                float3 normal = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 toLight = normalize(_LightPosition - position);
                #else
                    float3 toLight = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, toLight)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _MAKES_WAY

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                o.positionWS = Placed(i);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                MakeWay(i.positionWS, i.positionCS.xy);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _MAKES_WAY

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                o.positionWS = Placed(i);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                MakeWay(i.positionWS, i.positionCS.xy);
                return half4(normalize(i.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
