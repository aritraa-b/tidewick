// Shared by the painterly surface, sky and water shaders.
#ifndef TIDEWICK_PAINT_INCLUDED
#define TIDEWICK_PAINT_INCLUDED

// Set by TideLighting, WetGround and SeaSurface.
half4 _TideSkyTop;
half4 _TideSkyHorizon;
half _TideNight;
#ifndef TIDEWICK_SEA_HEIGHT
#define TIDEWICK_SEA_HEIGHT
float _SeaHeight;
#endif
float4 _WetGroundRange;
TEXTURE2D(_WetGround);

// Red: brush strokes. Green: soft patches. Blue: barnacle heights. Alpha: ripples.
TEXTURE2D(_PaintMasks);
SAMPLER(sampler_PaintMasks);

/// Samples the masks from three sides, so no model needs special UVs.
half4 PaintFromAllSides(float3 position, half3 normal)
{
    half3 weight = pow(abs(normal), 4);
    weight /= weight.x + weight.y + weight.z;
    return SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, position.zy) * weight.x
         + SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, position.xz) * weight.y
         + SAMPLE_TEXTURE2D(_PaintMasks, sampler_PaintMasks, position.xy) * weight.z;
}

/// Three soft light steps: 0, 0.5 and 1.
half LightSteps(half light)
{
    const half soft = 0.08;
    return 0.5 * smoothstep(0.35 - soft, 0.35 + soft, light) + 0.5 * smoothstep(0.65 - soft, 0.65 + soft, light);
}

/// Wetness left by the tide at a world height. 0 in scenes without WetGround.
half TideWetness(float height)
{
    if (_WetGroundRange.z < 0.5) return 0;
    float along = saturate((height - _WetGroundRange.x) * _WetGroundRange.y);
    half wet = SAMPLE_TEXTURE2D_LOD(_WetGround, sampler_LinearClamp, float2(along, 0.5), 0).r;
    // Ripples keep a hand's width above the waterline wet.
    return max(wet, 1 - smoothstep(0.02, 0.1, height - _SeaHeight));
}

half3 SkyGradient(half3 direction)
{
    half up = pow(saturate(direction.y), 0.4);
    half3 colour = lerp(_TideSkyHorizon.rgb, _TideSkyTop.rgb, up);
    // Halfway between cream and blue lies grey. Air that is full of light stays clear.
    return colour + up * (1 - up) * 0.3 * (1 - _TideNight) * colour;
}
#endif
