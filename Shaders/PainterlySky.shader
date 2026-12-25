// Gradient sky with a soft sun or moon, brushed clouds, and stars at night.
Shader "Tidewick/Painterly Sky"
{
    Properties
    {
        [NoScaleOffset] _PaintMasks ("Paint masks", 2D) = "gray" {}
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Paint.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _CloudCover;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            half Stars(float3 direction)
            {
                float3 cell = floor(direction * 90);
                float chance = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float3 offset = frac(direction * 90) - 0.5;
                return step(0.992, chance) * smoothstep(0.3, 0.05, length(offset));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 direction = normalize(i.direction);
                half3 colour = SkyGradient(direction);
                Light sun = GetMainLight();

                half toward = saturate(dot(direction, sun.direction));
                colour += sun.color * (0.18 * pow(toward, 12) + 0.25 * pow(toward, 90));
                colour += Stars(direction) * smoothstep(0.4, 1, _TideNight) * smoothstep(0, 0.3, direction.y);
                colour += sun.color * 2.5 * smoothstep(0.9992, 0.9995, toward);

                float2 above = direction.xz / (max(direction.y, 0) + 0.18);
                float2 wind = _Time.y * float2(0.0012, 0.0005);
                half shape = SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, above * 0.11 + wind).g;
                half strokes = SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, above * 0.3 + wind * 2).r - 0.5;
                half cloud = smoothstep(0, 0.2, shape + strokes * 0.3 - lerp(0.9, 0.3, _CloudCover));
                cloud *= smoothstep(0.02, 0.2, direction.y) * 0.75;
                half3 cloudColour = _TideSkyHorizon.rgb * 1.08 + sun.color * (0.06 + 0.2 * pow(toward, 4));
                return half4(lerp(colour, cloudColour, cloud), 1);
            }
            ENDHLSL
        }
    }
}
