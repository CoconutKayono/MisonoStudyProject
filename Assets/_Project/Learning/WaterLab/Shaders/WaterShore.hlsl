#ifndef WATER_LAB_SHORE_INCLUDED
#define WATER_LAB_SHORE_INCLUDED

float WaterNoise(float2 p)
{
    float2 cell = floor(p);
    float2 t = frac(p);
    t = t * t * (3.0 - 2.0 * t);
    float a = lerp(WaterCellValue(cell), WaterCellValue(cell + float2(1, 0)), t.x);
    float b = lerp(WaterCellValue(cell + float2(0, 1)), WaterCellValue(cell + 1.0), t.x);
    return lerp(a, b, t.y);
}

float ShoreFoam(float2 p, float depth, float time, float width)
{
    // width 是垂直水深（米）。坡度越缓，同一深度带在世界空间越宽。
    float depthAA = clamp(fwidth(depth), 0.006, 0.042);
    if (depth < 0.0 || depth > width * 1.36 + depthAA) return 0.0;
    float noise = WaterNoise(p * 1.7 + time * float2(0.19, -0.12));
    float wisps = WaterNoise(p * 4.1 + time * float2(-0.13, 0.27) + 13.1);
    float coverage = 0.76 + 0.24 * smoothstep(0.18, 0.77, noise);
    float thinEdge = width * (0.13 + 0.19 * noise);
    float rim = (1.0 - smoothstep(thinEdge - depthAA, thinEdge + depthAA, depth)) *
        smoothstep(0.001, 0.047, depth) * coverage;
    float brokenLine = width * (0.49 + 0.54 * noise);
    float drift = 1.0 - smoothstep(0.013, 0.033 + depthAA, abs(depth - brokenLine));
    float patches = smoothstep(0.40, 0.70, wisps) * smoothstep(0.26, 0.64, noise);
    return saturate(rim * 0.82 + drift * patches * 0.9);
}
#endif
