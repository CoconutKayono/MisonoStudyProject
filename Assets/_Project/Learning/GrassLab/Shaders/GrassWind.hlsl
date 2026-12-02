#ifndef GRASS_LAB_WIND_INCLUDED
#define GRASS_LAB_WIND_INCLUDED

float4 _GrassWindFlow;   // 风向 XZ、积分相位、基础强度。
float4 _GrassWindDetail; // 阵风行进相位、阵风、湍流、叶片相位。

float2 SampleGrassWind(float2 xz, float seed)
{
    if (_GrassWindFlow.w + _GrassWindDetail.y + _GrassWindDetail.z <= 0.0001) return 0.0;
    float2 wind = _GrassWindFlow.xy;
    float2 across = float2(-wind.y, wind.x);
    float along = dot(xz, wind);
    float crosswind = dot(xz, across);
    float t = _GrassWindFlow.z;
    float warp = sin(crosswind * 0.183 + t * 0.28) + 0.73 * sin(along * 0.11 - t * 0.18);

    // 两个空间频率驱动低频风带。侧向偏转随地块变化，减弱整坪单向扫动。
    float breeze = 0.50 + 0.35 * sin(along * 0.35 - t * 1.24 + warp) +
        0.15 * sin(crosswind * 0.62 + t * 1.67);
    float drift = cos(crosswind * 0.27 + along * 0.091 - t * 0.47);
    float2 broad = (wind * (0.075 + 0.20 * breeze) + across * (0.048 * drift)) * _GrassWindFlow.w;

    // 阵风包络有连续的增强和退去，波前沿风向传播。
    float front = sin(along * 0.48 - _GrassWindDetail.x * 3.8 + warp * 0.62);
    float gust = smoothstep(-0.34, 0.87, front);
    float2 gustWave = (wind + across * (0.21 * drift)) * (gust * gust * 0.34 * _GrassWindDetail.y);
    float local = sin(dot(xz, float2(1.87, -1.34)) + t * 2.21 + seed * 6.28);
    float2 turbulence = (across * local + wind * sin(local * 1.5 + seed * 2.0)) *
        (0.054 * _GrassWindDetail.z);
    return broad + gustWave + turbulence;
}
#endif
