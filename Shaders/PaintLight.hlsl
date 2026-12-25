// The painterly light, shared by objects and the ground. Include after URP's Lighting.hlsl and Paint.hlsl.
#ifndef TIDEWICK_PAINT_LIGHT_INCLUDED
#define TIDEWICK_PAINT_LIGHT_INCLUDED

struct PaintSurface
{
    float3 position;
    half3 normal;
    half3 main;         // Colour in light.
    half3 shade;        // Colour in shadow.
    half brush;         // -0.5 to 0.5. Breaks up the edges between light steps.
    half wet;
    half smoothness;
    half fill;          // Extra light in shade, for people.
};

/// How wet the tide has left the ground here. It dries in patches, not all at once.
half TideWet(float height, half patches)
{
    return saturate(TideWetness(height) * 1.7 - 0.7 * patches);
}

/// 0.55 as seen on screen, which is about 0.27 in linear light.
half WetTone(half wet) { return lerp(1, 0.27, wet); }

half3 PaintLight(PaintSurface s, float4 positionCS, out half3 ambient, out half3 sunColour)
{
    half3 view = GetWorldSpaceNormalizeViewDir(s.position);
    float2 screen = GetNormalizedScreenSpaceUV(positionCS);
    Light sun = GetMainLight(TransformWorldToShadowCoord(s.position), s.position, half4(1, 1, 1, 1), true, false);
    sunColour = sun.color;

    half facing = dot(s.normal, sun.direction) * 0.5 + 0.5;
    half steps = LightSteps((facing + s.brush * 0.12) * lerp(0.45, 1, sun.shadowAttenuation));

    // Blue-grey fill keeps shadows coloured and never black.
    const half3 shadowTint = half3(0.357, 0.424, 0.561) * 2.1;
    ambient = SampleSH(s.normal) * GetScreenSpaceAmbientOcclusion(screen, false).indirectAmbientOcclusion;
    half3 colour = lerp(s.shade, s.main, 0.35 + 0.65 * steps) * ambient * lerp(shadowTint, 1, steps);
    colour += s.main * sun.color * steps;
    colour += s.fill * s.main * dot(ambient, 0.333) * (1 - steps);

    half gloss = exp2(10 * s.smoothness + 1);
    half shine = pow(saturate(dot(s.normal, SafeNormalize(sun.direction + view))), gloss) * s.smoothness * s.smoothness;
    colour += sun.color * sun.shadowAttenuation * smoothstep(0.15, 0.4, shine) * 0.35;

    half grazing = pow(1 - saturate(dot(s.normal, view)), 4);
    half3 mirrored = SkyGradient(reflect(-view, s.normal));
    colour = lerp(colour, mirrored, s.wet * s.smoothness * lerp(0.05, 0.4, grazing));

    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;     // The light loop reads this by name.
    inputData.positionWS = s.position;
    inputData.normalizedScreenSpaceUV = screen;
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light lamp = GetAdditionalLight(lightIndex, s.position, half4(1, 1, 1, 1), true);
        half lampFacing = dot(s.normal, lamp.direction) * 0.5 + 0.5;
        colour += s.main * lamp.color * lamp.distanceAttenuation * lamp.shadowAttenuation
            * LightSteps(lampFacing + s.brush * 0.12);
    LIGHT_LOOP_END
    #endif
    return colour;
}
#endif
