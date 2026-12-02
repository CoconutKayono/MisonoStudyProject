#ifndef RAIN_LAB_NOISE_INCLUDED
#define RAIN_LAB_NOISE_INCLUDED
float RainCell(float2 cell)
{
    float3 q = frac(float3(cell.x, cell.y, cell.x) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float RainNoise(float2 p)
{
    float2 c = floor(p);
    float2 t = frac(p);
    t = t * t * (3.0 - 2.0 * t);
    return lerp(lerp(RainCell(c), RainCell(c + float2(1, 0)), t.x),
        lerp(RainCell(c + float2(0, 1)), RainCell(c + 1.0), t.x), t.y);
}
#endif
