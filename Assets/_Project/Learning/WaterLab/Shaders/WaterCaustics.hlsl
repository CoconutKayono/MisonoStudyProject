#ifndef WATER_LAB_CAUSTICS_INCLUDED
#define WATER_LAB_CAUSTICS_INCLUDED

float CausticRidge(float2 p)
{
    float2 origin = floor(p);
    float2 local = frac(p);
    float first = 10.0;
    float second = 10.0;
    [unroll] for (int x = -1; x <= 1; x++)
    [unroll] for (int y = -1; y <= 1; y++)
    {
        float2 cell = float2(x, y);
        float2 id = origin + cell;
        float2 seed = float2(WaterCellValue(id), WaterCellValue(id + 37.9));
        float2 delta = cell + lerp(float2(0.16, 0.16), float2(0.84, 0.84), seed) - local;
        float d = dot(delta, delta);
        second = min(second, max(first, d));
        first = min(first, d);
    }
    // 两个最近种子的距离差接近零时位于分界，产生连续的聚光脊线。
    return 1.0 - smoothstep(0.018, 0.115, second - first);
}

float CausticIntensity(float3 receiverWS, float3 normalWS, float3 lightWS, float4 waterState)
{
    float depth = waterState.x - receiverWS.y;
    if (depth <= 0.0 || depth >= 2.65 || lightWS.y <= 0.08) return 0.0;

    // 先沿太阳方向回推到平均水面，再用同一组波的斜率扰动投影坐标。
    // 这近似折射聚光的位置，计算量小，可作用于地面和水底石块。
    float2 projected = receiverWS.xz + lightWS.xz * (depth / max(lightWS.y, 0.14));
    float time = _Time.y * waterState.z;
    WaterWave waves = BroadWaterWaves(projected, time, waterState.y);
    projected += waves.slope * (waterState.w * (0.55 + 0.84 * depth));
    float2 p = float2(dot(projected, float2(0.94, 0.34)), dot(projected, float2(-0.34, 0.94)));
    p = p * float2(2.30, 2.75) + time * float2(0.30, -0.16);
    float ridge = CausticRidge(p);
    float fade = smoothstep(0.025, 0.19, depth) * exp(-1.22 * depth) *
        (1.0 - smoothstep(1.85, 2.65, depth));
    float angle = saturate(dot(normalWS, lightWS));
    return ridge * fade * angle * (0.82 + 0.18 * sin(waves.height * 13.0 + time * 0.9));
}
#endif
