// The painterly surface for terrain. The four painted layers are grass, sand, seabed and kelp bed.
// Steep ground turns to terracotta rock by itself.
Shader "Tidewick/Painterly Ground"
{
    Properties
    {
        [NoScaleOffset] _PaintMasks ("Paint masks", 2D) = "gray" {}
        _Grass ("Grass", Color) = (0.545, 0.615, 0.365, 1)
        _GrassShade ("Grass shadow", Color) = (0.337, 0.420, 0.310, 1)
        _GrassLush ("Deep, well-watered grass", Color) = (0.36, 0.56, 0.27, 1)
        _Straw ("Dry grass", Color) = (0.851, 0.761, 0.478, 1)
        _Sand ("Sand", Color) = (0.890, 0.812, 0.643, 1)
        _SandShade ("Sand shadow", Color) = (0.663, 0.592, 0.498, 1)
        _Earth ("Trodden earth", Color) = (0.80, 0.56, 0.40, 1)
        _EarthShade ("Trodden earth shadow", Color) = (0.55, 0.37, 0.32, 1)
        _Seabed ("Seabed", Color) = (0.62, 0.62, 0.57, 1)
        _SeabedShade ("Seabed shadow", Color) = (0.365, 0.435, 0.471, 1)
        _KelpBed ("Kelp bed", Color) = (0.55, 0.52, 0.36, 1)
        _KelpBedShade ("Kelp bed shadow", Color) = (0.369, 0.353, 0.173, 1)
        _Rock ("Rock", Color) = (0.788, 0.475, 0.290, 1)
        _RockShade ("Rock shadow", Color) = (0.494, 0.290, 0.220, 1)
        [Header(An island gives way to the colours around it)]
        _FarSand ("Sand beyond", Color) = (0.890, 0.812, 0.643, 1)
        _FarSandShade ("Sand shadow beyond", Color) = (0.663, 0.592, 0.498, 1)
        _FarSeabed ("Seabed beyond", Color) = (0.62, 0.62, 0.57, 1)
        _FarSeabedShade ("Seabed shadow beyond", Color) = (0.365, 0.435, 0.471, 1)
        _Square ("Middle of the square, and where the change begins and ends", Vector) = (0, 0, 100000, 200000)
        _RockSlope ("Rock starts at this slope", Range(0, 1)) = 0.24
        _BrushMetres ("Brush size, metres", Float) = 6
        _BrushStrength ("Brush strength", Range(0, 0.3)) = 0.13
        _Ripple ("Sand ripples", Range(0, 1)) = 0.2
        _DrySmoothness ("Dry smoothness", Range(0, 1)) = 0.1
        _WetSmoothness ("Wet smoothness", Range(0, 1)) = 0.75
        [HideInInspector] _Control ("Painted layers", 2D) = "red" {}
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Grass, _GrassShade, _Straw, _GrassLush, _Earth, _EarthShade, _Sand, _SandShade, _Seabed, _SeabedShade;
        half4 _KelpBed, _KelpBedShade, _Rock, _RockShade;
        half4 _FarSand, _FarSandShade, _FarSeabed, _FarSeabedShade;
        float4 _Square;
        float4 _Control_TexelSize;
        half _RockSlope, _BrushStrength, _Ripple, _DrySmoothness, _WetSmoothness;
        float _BrushMetres;
    CBUFFER_END

    #ifdef UNITY_INSTANCING_ENABLED
        TYPED_TEXTURE2D(float4, _TerrainHeightmapTexture);
        CBUFFER_START(_Terrain)
            float4 _TerrainHeightmapRecipSize;
            float4 _TerrainHeightmapScale;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(Terrain)
            UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
        UNITY_INSTANCING_BUFFER_END(Terrain)
    #endif
    TEXTURE2D(_TerrainNormalmapTexture);
    SAMPLER(sampler_TerrainNormalmapTexture);

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float2 uv : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Ground
    {
        float3 positionWS;
        half3 normalWS;
        float2 uv;          // Over the whole terrain, for the painted layers.
        float2 normalUv;
    };

    /// With instancing, Unity sends a flat patch and the heights as a texture.
    Ground Placed(Attributes i)
    {
        Ground o;
        #ifdef UNITY_INSTANCING_ENABLED
            float4 patch = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
            float2 at = (i.positionOS.xy + patch.xy) * patch.z;
            i.positionOS.xz = at * _TerrainHeightmapScale.xz;
            i.positionOS.y = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(at, 0))) * _TerrainHeightmapScale.y;
            i.normalOS = float3(0, 1, 0);
            i.uv = at * _TerrainHeightmapRecipSize.zw;
            o.normalUv = (at + 0.5) * _TerrainHeightmapRecipSize.xy;
        #else
            o.normalUv = 0;
        #endif
        o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
        o.normalWS = TransformObjectToWorldNormal(i.normalOS);
        o.uv = i.uv;
        return o;
    }

    /// Read per pixel, so that light does not jump when distant ground gets simpler.
    half3 GroundNormal(half3 normalWS, float2 normalUv)
    {
        #ifdef UNITY_INSTANCING_ENABLED
            return normalize(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, normalUv).rgb * 2 - 1);
        #else
            return normalize(normalWS);
        #endif
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry-100" "TerrainCompatible" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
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
            #include "GrassPaint.hlsl"

            TEXTURE2D(_Control);
            SAMPLER(sampler_Control);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Ground ground = Placed(i);
                Varyings o;
                o.positionWS = ground.positionWS;
                o.positionCS = TransformWorldToHClip(ground.positionWS);
                o.normalWS = ground.normalWS;
                o.uv = float4(ground.uv, ground.normalUv);
                return o;
            }

            half4 FromAbove(float2 at) { return SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, at); }

            /// For use inside a branch, where the sampler cannot work out the size itself.
            half4 FromAbove(float2 at, float4 step, float size) { return SAMPLE_TEXTURE2D_GRAD(_PaintMasks, sampler_PaintMasks, at / size, step.xy / size, step.zw / size); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 at = i.positionWS;
                half3 normal = GroundNormal(i.normalWS, i.uv.zw);
                half4 masks = PaintFromAllSides(at / _BrushMetres, normal);
                half brush = masks.r - 0.5;
                half patches = masks.g;
                // Two larger sizes, turned, so that the tiling never shows from the lighthouse.
                half4 wide;
                half broad;
                MeadowMasks(at.xz, wide, broad);
                float away = distance(_WorldSpaceCameraPos, at);
                half close = saturate(1.25 - away / 40);

                // Brushed edges between the painted layers, not blurred ones.
                half4 layers = SAMPLE_TEXTURE2D(_Control, sampler_Control, (i.uv.xy * (_Control_TexelSize.zw - 1) + 0.5) * _Control_TexelSize.xy);
                half4 raised = layers * (1 + half4(patches, 1 - patches, wide.g, 1 - wide.g)) + layers * brush * 0.5;
                half top = max(max(raised.x, raised.y), max(raised.z, raised.w));
                half4 weight = max(raised - top + 0.16, 0) * step(0.004, layers);
                weight /= dot(weight, 1);

                float4 step2 = float4(ddx(at.xz), ddy(at.xz));
                half3 grass = 0, grassShade = 0;
                [branch] if (weight.x > 0) MeadowColour(wide, broad, FromAbove(at.xz, step2, 5.3).r - 0.5, grass, grassShade);
                // Blades hide the ground close by. Further off, dabs of the brush stand in for them.
                half dabs = FromAbove(float2(at.x * 0.7 + at.z * 0.7, (at.z - at.x) * 0.7) / 2.1).r - 0.5;
                grass *= lerp(1 + 0.45 * dabs, 0.62, smoothstep(60, 12, away));

                // Paths and yards are trodden laterite, and beaches are pale sand.
                half trodden = smoothstep(1.7, 2.7, at.y + (wide.g - 0.5) * 1.4);
                float2 fromMiddle = abs(at.xz - _Square.xy);
                half far = smoothstep(_Square.z, _Square.w, max(fromMiddle.x, fromMiddle.y));
                half3 sand = lerp(lerp(_Sand.rgb, _FarSand.rgb, far), _Earth.rgb, trodden);
                half3 sandShade = lerp(lerp(_SandShade.rgb, _FarSandShade.rgb, far), _EarthShade.rgb, trodden);
                sand = lerp(sand, sand * half3(0.86, 0.80, 0.76), smoothstep(0.5, 0.75, wide.g) * 0.7);
                sand *= 1 + 0.5 * dabs * 0.35;

                half3 main = grass * weight.x + sand * weight.y + lerp(_Seabed.rgb, _FarSeabed.rgb, far) * weight.z + _KelpBed.rgb * weight.w;
                half3 shade = grassShade * weight.x + sandShade * weight.y + lerp(_SeabedShade.rgb, _FarSeabedShade.rgb, far) * weight.z + _KelpBedShade.rgb * weight.w;

                // Pebbles and broken shell lie in drifts on anything loose.
                half bareGround = 1 - weight.x;
                half pebble = bareGround * close * close * (1 - 0.75 * trodden);
                [branch] if (pebble > 0.01)
                {
                    pebble *= smoothstep(0.62, 0.80, FromAbove(at.xz, step2, 7).g) * smoothstep(0.42, 0.62, FromAbove(at.zx, step2.yxwz, 0.83).b);
                    half3 stone = lerp(main * 0.62, lerp(main, half3(0.93, 0.88, 0.80), 0.6), step(0.55, FromAbove(at.xz, step2, 3.1).g));
                    main = lerp(main, stone, pebble * 0.8);
                    shade = lerp(shade, stone * 0.6, pebble * 0.8);
                }

                // Deeper ground is darker.
                half deep = saturate(-at.y / 24);
                main *= 1 - 0.35 * deep;
                shade *= 1 - 0.35 * deep;

                half rock = smoothstep(_RockSlope, _RockSlope + 0.05, 1 - normal.y + brush * 0.10 + (patches - 0.5) * 0.08);
                half band = PaintFromAllSides(float3(at.x / 60, at.y / 5, at.z / 60), normal).g;
                main = lerp(main, _Rock.rgb * (0.78 + 0.44 * band), rock);
                shade = lerp(shade, _RockShade.rgb, rock);

                half strength = _BrushStrength * (0.6 + 0.4 * rock);
                half wet = TideWet(at.y, patches);
                // The seabed never dries in its hollows.
                half hollow = smoothstep(0.60, 0.72, wide.g * 0.7 + patches * 0.35 + brush * 0.06) * (weight.z + weight.w) * (1 - rock) * smoothstep(-2, -4, at.y);
                wet = max(wet, hollow * 0.8);
                half tone = (1 + 2 * brush * strength + (broad - 0.5) * 0.22) * WetTone(wet);

                // Low wind and water ripples, only on open sand and only close by.
                half loose = (weight.y + 0.6 * weight.z) * (1 - rock) * saturate(1.3 - distance(_WorldSpaceCameraPos, at) / 45);
                [branch] if (loose * _Ripple > 0.01)
                {
                    float2 turnedX = float2(step2.x * 0.35 + step2.y * 0.12, step2.y - step2.x * 0.2), turnedY = float2(step2.z * 0.35 + step2.w * 0.12, step2.w - step2.z * 0.2);
                    float4 stepAlong = float4(turnedX, turnedY);
                    float2 along = float2(at.x * 0.35 + at.z * 0.12, at.z * 1.0 - at.x * 0.2) / 2.6;
                    const float beside = 0.02;
                    half here = FromAbove(along, stepAlong / 2.6, 1).a;
                    half2 lean = half2(FromAbove(along + float2(beside, 0), stepAlong / 2.6, 1).a, FromAbove(along + float2(0, beside), stepAlong / 2.6, 1).a) - here;
                    half2 low = half2(FromAbove(at.xz / 9 + float2(beside, 0), step2 / 9, 1).g, FromAbove(at.xz / 9 + float2(0, beside), step2 / 9, 1).g) - FromAbove(at.xz, step2, 9).g;
                    lean = lean * _Ripple * 1.6 + low * 1.8;
                    normal = normalize(normal - half3(lean.x, 0, lean.y) * loose * (1 - hollow));
                }

                PaintSurface surface;
                surface.position = at;
                surface.normal = normal;
                surface.main = main * tone;
                surface.shade = shade * tone;
                surface.brush = brush;
                surface.wet = wet;
                surface.smoothness = lerp(_DrySmoothness, max(_WetSmoothness, hollow * 0.95), wet);
                surface.fill = 0;
                half3 ambient, sunColour;
                half3 colour = PaintLight(surface, i.positionCS, ambient, sunColour);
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
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 Vert(Attributes i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Ground ground = Placed(i);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 toLight = normalize(_LightPosition - ground.positionWS);
                #else
                    float3 toLight = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ground.positionWS, ground.normalWS, toLight)));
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
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            float4 Vert(Attributes i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                return TransformWorldToHClip(Placed(i).positionWS);
            }

            half4 Frag(float4 position : SV_POSITION) : SV_Target { return position.z; }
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
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float2 normalUv : TEXCOORD1;
            };

            Varyings Vert(Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Ground ground = Placed(i);
                Varyings o;
                o.positionCS = TransformWorldToHClip(ground.positionWS);
                o.normalWS = ground.normalWS;
                o.normalUv = ground.normalUv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target { return half4(GroundNormal(i.normalWS, i.normalUv), 0); }
            ENDHLSL
        }
    }
}
