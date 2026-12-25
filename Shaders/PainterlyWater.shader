// The sea. It is a flat plane at the tide clock's height; only its colour and light move.
Shader "Tidewick/Painterly Water"
{
    Properties
    {
        [NoScaleOffset] _PaintMasks ("Paint masks", 2D) = "gray" {}
        [NoScaleOffset] _SeaMasks ("Light web, foam lace and waves", 2D) = "gray" {}
        _Shallow ("Shallow", Color) = (0.43, 0.84, 0.76, 1)
        _Middle ("Between", Color) = (0.13, 0.58, 0.62, 1)
        _Deep ("Deep", Color) = (0.07, 0.29, 0.42, 1)
        _Foam ("Foam", Color) = (0.957, 0.984, 0.969, 1)
        _ColourDepth ("Metres from shallow to deep", Float) = 9
        _Murk ("Murk per metre", Range(0, 0.5)) = 0.11
        _FoamWidth ("Foam width, metres", Float) = 0.6
        _Ripple ("Wave steepness", Range(0, 1)) = 0.30
        _Surf ("Rolling waves and whitecaps", Range(0, 1)) = 1
        _Web ("Web of light on the floor", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Paint.hlsl"
            #include "GroundMap.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Middle;
                half4 _Deep;
                half4 _Foam;
                float _ColourDepth;
                float _Murk;
                float _FoamWidth;
                half _Ripple, _Surf, _Web;
            CBUFFER_END
            TEXTURE2D(_SeaMasks);
            SAMPLER(sampler_SeaMasks);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float3 GroundAt(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            }

            half4 SeaMasksAt(float2 at) { return SAMPLE_TEXTURE2D(_SeaMasks, sampler_SeaMasks, at); }

            float2 Turned(float2 at, float2 way) { return float2(at.x * way.x + at.y * way.y, at.y * way.x - at.x * way.y); }

            /// How the waves lean here, from three sizes that travel different ways.
            float2 Waves(float2 at, float away, out float2 large)
            {
                const float2 one = float2(0.906, 0.423), two = float2(0.574, -0.819), three = float2(-0.259, 0.966);
                float time = _Time.y;
                float2 a = SeaMasksAt(Turned(at, one) / 41 - time * float2(0.022, 0.003)).ba * 2 - 1;
                float2 b = SeaMasksAt(Turned(at, two) / 13.7 - time * float2(0.042, 0.006)).ba * 2 - 1;
                float2 c = SeaMasksAt(Turned(at, three) / 4.3 - time * float2(0.085, 0.01)).ba * 2 - 1;
                // Turned back, because the lean is a direction too.
                a = float2(a.x * one.x - a.y * one.y, a.x * one.y + a.y * one.x);
                b = float2(b.x * two.x - b.y * two.y, b.x * two.y + b.y * two.x);
                c = float2(c.x * three.x - c.y * three.y, c.x * three.y + c.y * three.x);
                large = a;
                return a * 0.5 + b * 0.42 / (1 + away * 0.006) + c * 0.38 / (1 + away * 0.03);
            }

            /// What stands behind the water, mirrored in it: follows the reflected ray until it goes behind something.
            half4 MirroredThings(float3 from, float3 way, float jitter)
            {
                float reach = 0.7, before = 0, water = TransformWorldToHClip(from).w;
                for (int i = 0; i < 11; i++)
                {
                    float far = reach * (0.75 + 0.5 * jitter);
                    if (from.y + way.y * far > 40) break;       // Above everything on the island.
                    float4 clip = TransformWorldToHClip(from + way * far);
                    if (clip.w <= 0) break;
                    float2 uv = ComputeNormalizedDeviceCoordinates(clip.xyz / clip.w);
                    if (any(uv < 0) || any(uv > 1)) break;
                    float seen = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    // Things in front of the water, such as a flag seen from high up, are not mirrored in it.
                    if (seen < clip.w && seen > water - 0.6)
                    {
                        // Close in on the edge, or upright things would look stepped.
                        float low = before, high = far;
                        for (int j = 0; j < 4; j++)
                        {
                            float middle = (low + high) * 0.5;
                            clip = TransformWorldToHClip(from + way * middle);
                            uv = ComputeNormalizedDeviceCoordinates(clip.xyz / clip.w);
                            seen = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                            if (seen < clip.w) high = middle; else low = middle;
                        }
                        if (clip.w - seen > 0.6 + far * 0.25) break;    // Passed behind it, not into it.
                        float2 edge = smoothstep(0, 0.12, uv) * smoothstep(1, 0.88, uv);
                        return half4(SampleSceneColor(uv), edge.x * edge.y);
                    }
                    before = far;
                    reach *= 1.72;
                }
                return 0;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float2 flat = i.positionWS.xz;
                float away = distance(_WorldSpaceCameraPos, i.positionWS);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float time = _Time.y;

                float2 large;
                float2 slope = Waves(flat, away, large) * _Ripple;
                half3 normal = normalize(half3(-slope.x, 1, -slope.y));

                // Straight down for foam, bent by the waves for what shows through.
                float3 ground = GroundAt(uv);
                float depth = max(0, i.positionWS.y - ground.y);
                float3 groundNormal = normalize(cross(ddy(ground), ddx(ground)));
                float up = abs(groundNormal.y);
                float2 bentUv = uv + slope * 0.09 * saturate(depth * 0.7) / (1 + away * 0.05);
                float3 bentGround = GroundAt(bentUv);
                if (bentGround.y > i.positionWS.y)
                {
                    bentUv = uv;
                    bentGround = ground;
                }
                float bentDepth = max(0, i.positionWS.y - bentGround.y);
                float through = distance(bentGround, i.positionWS);

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1), true, false);
                half3 light = SampleSH(half3(0, 1, 0)) + sun.color * (0.35 + 0.35 * sun.shadowAttenuation) * saturate(sun.direction.y + 0.3);

                // The web of light that waves throw on the floor. Two of them slide over each other.
                float2 floorAt = bentGround.xz + large * 0.35;
                half web = min(SeaMasksAt(floorAt / 6.7 + time * float2(0.021, 0.013)).r, SeaMasksAt(floorAt.yx / 5.3 - time * float2(0.017, 0.024)).r);
                half3 below = SampleSceneColor(bentUv);
                half lit = smoothstep(0.05, 0.6, bentDepth) * exp(-bentDepth * 0.32) * saturate(1.2 - away / 70);
                below *= 1 + sun.color * sun.shadowAttenuation * smoothstep(0.02, 0.45, web) * 1.5 * lit * _Web;

                // Water takes the red out of light first, so sand turns turquoise before it disappears.
                half3 kept = exp(-through * _Murk * half3(3.4, 0.95, 0.75));
                // The sea's own colour comes from how deep it is here, not from the sunken rock that happens to show.
                float sounding = bentDepth;
                if (_GroundPlace.z > 0 && _Surf > 0)
                {
                    float2 on = GroundUv(flat + large * 1.5);
                    sounding = i.positionWS.y - lerp(GroundHeightAt(saturate(on)), WorldHeightAt(flat + large * 1.5), saturate(16 * max(max(0.0625 - on.x, on.x - 0.9375), max(0.0625 - on.y, on.y - 0.9375))));
                    sounding = max(sounding, 0);
                }
                float stage = saturate(sounding / _ColourDepth);
                half3 body = lerp(_Shallow.rgb, _Middle.rgb, smoothstep(0, 0.45, stage));
                body = lerp(body, _Deep.rgb, smoothstep(0.3, 1, stage));
                body *= light * 1.3 * (1 + dot(large, sun.direction.xz) * 0.35 * _Ripple);
                half3 colour = below * kept + body * (1 - kept);

                // Slopes that face the sun let light through from behind.
                half swell = saturate(dot(slope, -view.xz) * 1.6);
                colour += _Shallow.rgb * light * swell * swell * 0.30 * saturate(depth * 0.4);

                // The sky, and whatever stands on the shore, in the waves.
                half3 calm = normalize(half3(-slope.x * 0.55, 1, -slope.y * 0.55));
                half grazing = pow(1 - saturate(dot(calm, view)), 5);
                half3 skyward = reflect(-view, calm);
                skyward.y = abs(skyward.y) + 0.04;
                skyward = normalize(skyward);
                half3 mirrored = SkyGradient(normalize(skyward + half3(0, 0.12, 0)));
                float2 cloudAt = skyward.xz / (skyward.y + 0.25);
                mirrored += _TideSkyHorizon.rgb * 0.22 * smoothstep(0.5, 0.8, SAMPLE_TEXTURE2D_LOD(_PaintMasks, sampler_PaintMasks, cloudAt * 0.11 + time * float2(0.0012, 0.0005), 2).g);
                half mirror = 0.03 + 0.72 * grazing;
                // Looking down into the water, a mirror would not show.
                half clear = smoothstep(0.06, 0.12, mirror);
                [branch] if (clear > 0)
                {
                    half4 things = MirroredThings(i.positionWS, normalize(half3(skyward.x, max(skyward.y, 0.02), skyward.z)), InterleavedGradientNoise(i.positionCS.xy, 0));
                    mirrored = lerp(mirrored, things.rgb, things.a * 0.85 * clear);
                }
                colour = lerp(colour, mirrored, mirror * smoothstep(0, 0.25, depth));

                // A road of glitter towards the sun or moon, made of crisp dabs.
                half3 middle = SafeNormalize(sun.direction + view);
                half road = pow(saturate(dot(normalize(half3(normal.x * 0.6, 1, normal.z * 0.6)), middle)), 90);
                float2 fine = SeaMasksAt(flat / 2.3 + time * float2(0.05, 0.08)).ba * 2 - 1;
                half3 rough = normalize(half3(-slope.x - fine.x * 0.32, 1, -slope.y - fine.y * 0.32));
                half dab = pow(saturate(dot(rough, middle)), 420);
                colour += sun.color * sun.shadowAttenuation * (smoothstep(0.25, 0.5, dab) * 1.6 * saturate(1.4 - away / 260) + road * 0.30);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = uv;
                uint lightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lightCount)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1), false);
                    half spark = pow(saturate(dot(normal, SafeNormalize(lamp.direction + view))), 60);
                    colour += lamp.color * lamp.distanceAttenuation * (0.05 + smoothstep(0.2, 0.5, spark));
                LIGHT_LOOP_END
                #endif

                // Distance to the shore: along the slope of a beach, or straight across to a wall.
                float acrossBeach = depth * up / max(sqrt(1 - up * up), 0.02);
                float acrossToWall = distance(ground.xz, i.positionWS.xz);
                float beach = smoothstep(0.75, 0.95, up);
                float shore = lerp(acrossToWall, acrossBeach, beach);

                half4 paint = SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, flat / 5 + time * 0.01);
                half4 slow = SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, flat / 29);
                half lace = SeaMasksAt(flat / 4.6 + slope * 0.05 + time * float2(0.006, -0.004)).g;
                half fineLace = SeaMasksAt(flat / 1.9 - time * float2(0.008, 0.005)).g;

                // The edge itself. Rocks and walls get only a thin line.
                float width = _FoamWidth * lerp(0.28, 1, beach) * (0.75 + 0.7 * paint.g + 0.2 * sin(time * 0.7 + paint.g * 9));
                half foam = 1 - smoothstep(width * 0.45, width, shore + (fineLace - 0.5) * 0.45 * lerp(0.3, 1, beach) * saturate(_FoamWidth * 2.5));

                // Waves that roll in, break into lace and fade. On a beach a tenth as steep, 14 m out is 1.4 m deep.
                float reach = 17 * _Surf;
                float rollShore = _GroundPlace.z > 0 ? sounding * 10 : shore;
                if (reach > 0.1 && rollShore < reach * 1.2)
                {
                    float bend = (slow.g - 0.5) * 5 + (paint.g - 0.5) * 1.2;
                    float roll = (rollShore + bend) / 5.6 + time * 0.16;
                    float number = floor(roll), behind = frac(roll);        // 0 on the crest, and rising out to sea.
                    half strength = SAMPLE_TEXTURE2D_LOD(_PaintMasks, sampler_PaintMasks, float2(number * 0.37, dot(flat, float2(0.013, 0.021)) + number * 0.13), 0).g;
                    strength = smoothstep(0.30, 0.62, strength) * smoothstep(reach, reach * 0.35, rollShore) * smoothstep(0.1, 1.2, rollShore);
                    half crest = smoothstep(0.0, 0.03, behind) * (1 - smoothstep(0.05, 0.15 + 0.08 * fineLace, behind));
                    half trail = smoothstep(0.02, 0.1, behind) * smoothstep(lerp(0.12, 1.0, saturate(behind * 1.5)), 1.05, max(lace, fineLace * 0.8) + 0.35 * (1 - behind));
                    foam = max(foam, strength * saturate(crest * (0.55 + 0.6 * fineLace) + trail * 0.75));
                    // Dark in front of a wave, bright in its face.
                    colour *= 1 - 0.13 * strength * smoothstep(0.8, 0.99, behind);
                    colour += _Shallow.rgb * light * 0.12 * strength * smoothstep(0.35, 0.1, behind);
                }

                // Old foam drifts in rafts over the shallows, and small whitecaps break further out.
                half raft = smoothstep(0.56, 0.74, slow.g + (paint.a - 0.5) * 0.25) * smoothstep(5, 1, sounding) * _Surf;
                half torn = lace * 0.75 + fineLace * 0.35 + (paint.r - 0.5) * 0.5;
                foam = max(foam, smoothstep(0, 0.22, torn - lerp(1.15, 0.42, raft)) * 0.42 * saturate(1.3 - away / 160));
                float2 capAt = Turned(flat, float2(0.906, 0.423));
                half cap = SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, capAt / float2(19, 52) - time * float2(0.021, 0)).a;
                cap = smoothstep(0.70, 0.92, cap) * smoothstep(0.05, 0.45, -dot(large, float2(0.906, 0.423))) * smoothstep(2, 6, sounding) * _Surf;
                foam = max(foam, smoothstep(0, 0.2, fineLace * 0.6 + paint.r * 0.5 - lerp(1.2, 0.35, cap)) * 0.75 * saturate(1.25 - away / 420));

                colour = lerp(colour, _Foam.rgb * light, saturate(foam) * 0.94);
                return half4(BlendDistanceFog(colour, i.positionCS), 1);
            }
            ENDHLSL
        }
    }
}
