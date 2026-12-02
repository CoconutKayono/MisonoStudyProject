#ifndef WATER_LAB_WAVES_INCLUDED
#define WATER_LAB_WAVES_INCLUDED

// height 是世界 Y 位移（米），slope 是 dY/dX 与 dY/dZ，二者共用相位避免光照和几何错位。
struct WaterWave
{
    float height;
    float2 slope;
};

void AddWaterWave(inout WaterWave wave, float2 p, float time, float2 direction,
    float wavelength, float amplitude, float speed, float phaseOffset)
{
    float k = TWO_PI / wavelength;
    float phase = k * (dot(p, direction) - time * speed) + phaseOffset;
    float s, c;
    sincos(phase, s, c);
    wave.height += amplitude * s;
    // sin 的导数是 cos，乘波数和方向后得到水面两个切向的斜率。
    wave.slope += amplitude * k * c * direction;
}

WaterWave BroadWaterWaves(float2 positionXZ, float time, float scale)
{
    WaterWave wave = (WaterWave)0;
    float2 p = positionXZ * scale;
    AddWaterWave(wave, p, time, float2(0.9439, 0.3304), 5.6, 0.090, 0.54, 0.0);
    AddWaterWave(wave, p, time, float2(-0.5547, 0.8321), 3.3, 0.040, 0.38, 2.4);
    AddWaterWave(wave, p, time, float2(0.2169, 0.9762), 1.85, 0.021, 0.32, 1.1);
    wave.slope *= scale; // 对世界位置求导时保留坐标缩放的链式因子。
    return wave;
}

float WaterCellValue(float2 cell)
{
    // 不依赖周期纹理。相邻网格共享角点值，使噪声在边界连续。
    float3 p = frac(float3(cell.x, cell.y, cell.x) * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float2 WaterNoiseGradient(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float2 t = f * f * (3.0 - 2.0 * f);
    float2 dt = 6.0 * f * (1.0 - f);
    float a = WaterCellValue(cell);
    float b = WaterCellValue(cell + float2(1, 0));
    float c = WaterCellValue(cell + float2(0, 1));
    float d = WaterCellValue(cell + 1.0);
    // 对双线性插值直接求导，再乘 smoothstep 的导数。不重复做四次有限差分采样。
    return dt * float2(lerp(b - a, d - c, t.y), lerp(c - a, d - b, t.x));
}

float2 WaterMicroSlope(float2 positionXZ, float time, float scale)
{
    float2 p = positionXZ * scale;
    float2 along = float2(0.866, 0.5);
    float2 across = float2(-0.5, 0.866);
    float2 windUV = float2(dot(p, along), dot(p, across));
    // 两组纹理尺度沿不同方向平移，且其中一组拉长，形成非周期的细碎风纹。
    float2 g = WaterNoiseGradient(windUV * float2(1.80, 4.80) + time * float2(-0.65, 0.42));
    float2 wind = g.x * along * 1.80 + g.y * across * 4.80;
    float2 chop = WaterNoiseGradient(p * 8.2 + time * float2(0.38, -1.40) + 23.1) * 8.2;
    // 远处每个像素覆盖更多世界空间，逐渐去掉最细一层以降低闪烁。
    float footprint = max(length(ddx(p)), length(ddy(p)));
    return (0.036 * wind * (1.0 - smoothstep(0.06, 0.26, footprint)) +
            0.011 * chop * (1.0 - smoothstep(0.035, 0.14, footprint))) * scale;
}
#endif
