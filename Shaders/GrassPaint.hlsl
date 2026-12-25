// The colour of the meadow, shared by the ground and by the blades that grow on it, so they always match.
// The including shader declares _Grass, _GrassShade, _Straw and _GrassLush.
#ifndef TIDEWICK_GRASS_PAINT_INCLUDED
#define TIDEWICK_GRASS_PAINT_INCLUDED

half4 MaskAt(float2 at) { return SAMPLE_TEXTURE2D_LOD(_PaintMasks, sampler_PaintMasks, at, 0); }

/// Two large sizes, turned, so that the tiling never shows from the lighthouse.
void MeadowMasks(float2 at, out half4 wide, out half broad)
{
    wide = MaskAt(float2(at.x * 0.8 + at.y * 0.6, at.y * 0.8 - at.x * 0.6) / 37);
    broad = MaskAt(at.yx / 113).g;
}

void MeadowColour(half4 wide, half broad, half brush, out half3 main, out half3 shade)
{
    half dry = smoothstep(0.62, 0.86, broad * 0.6 + wide.g * 0.5 + brush * 0.25);
    half lush = smoothstep(0.42, 0.70, 1 - broad * 0.55 - wide.g * 0.45 + brush * 0.25);
    main = lerp(_Grass.rgb, _GrassLush.rgb, lush * 0.9);
    main = lerp(main, _Straw.rgb, dry * 0.6) * (0.88 + 0.24 * wide.r);
    shade = lerp(_GrassShade.rgb, _GrassShade.rgb * half3(0.72, 0.95, 0.80), lush);
}
#endif
