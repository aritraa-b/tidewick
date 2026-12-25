// The terrain's own heights, for shaders that need the ground where no pixel shows it. Set by GrassField.
#ifndef TIDEWICK_GROUND_MAP_INCLUDED
#define TIDEWICK_GROUND_MAP_INCLUDED

float4 _GroundPlace;        // The terrain's corner, and one over its size. Zero in scenes without a terrain.
float4 _GroundHeight;       // Lowest point, height for each unit of the texture, and how to land on the middle of a pixel.
TEXTURE2D(_GroundHeights);

float2 GroundUv(float2 at) { return (at - _GroundPlace.xy) * _GroundPlace.zw; }

float GroundHeightAt(float2 uv)
{
    return _GroundHeight.x + UnpackHeightmap(SAMPLE_TEXTURE2D_LOD(_GroundHeights, sampler_LinearClamp, uv * _GroundHeight.z + _GroundHeight.w, 0)) * _GroundHeight.y;
}

float4 _WorldPlace;         // One over the world's size, then the lowest height and the reach. Zero in scenes without a world.
TEXTURE2D(_WorldHeights);

// Coarser, but for the whole world. Beyond its edge the sea is deep.
float WorldHeightAt(float2 at)
{
    float2 uv = at * _WorldPlace.x + 0.5;
    if (_WorldPlace.x == 0 || any(uv != saturate(uv))) return -45;
    return _WorldPlace.z + SAMPLE_TEXTURE2D_LOD(_WorldHeights, sampler_LinearClamp, uv, 0).r * _WorldPlace.w;
}
#endif
