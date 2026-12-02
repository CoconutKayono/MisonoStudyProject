#ifndef WATER_LAB_RIPPLES_INCLUDED
#define WATER_LAB_RIPPLES_INCLUDED

// 由 WaterLabSurface 的 MaterialPropertyBlock 写入。
#define WATER_MAX_RIPPLES 8
float4 _RippleSources[WATER_MAX_RIPPLES]; // x、z、开始秒数、米制振幅
float4 _RippleParams;                   // 米/秒、波长（米）、时间衰减、最长秒数
float _RippleCount;

WaterWave WaterRippleWaves(float2 positionXZ, float time)
{
    WaterWave result = (WaterWave)0;
    int count = clamp((int)_RippleCount, 0, WATER_MAX_RIPPLES);
    if (count == 0) return result;

    float wavelength = max(_RippleParams.y, 0.05);
    float k = TWO_PI / wavelength;
    float band = wavelength * 2.45;
    [loop] for (int i = 0; i < count; i++)
    {
        float4 source = _RippleSources[i];
        float age = time - source.z;
        if (age <= 0.0 || age >= _RippleParams.w) continue;

        float2 delta = positionXZ - source.xy;
        float radius = length(delta);
        float offset = radius - _RippleParams.x * age;
        float q = offset / band + 0.45;
        if (abs(q) > 1.35 || radius < 0.025) continue;

        // 波包：正弦相位在移动高斯包络中传播。淡入、淡出和径向扩散分别控制时间与空间衰减。
        float temporal = smoothstep(0.02, 0.22, age) *
            (1.0 - smoothstep(_RippleParams.w * 0.77, _RippleParams.w, age)) *
            exp(-_RippleParams.z * age);
        float g = exp(-4.0 * q * q);
        float spreading = rsqrt(1.0 + 0.65 * radius);
        float core = saturate((radius - 0.025) / 0.15);
        float center = core * core * (3.0 - 2.0 * core);
        float amplitude = source.w * temporal;

        float s, c;
        sincos(k * offset, s, c);
        float envelope = g * spreading * center;
        result.height += amplitude * envelope * s;
        // 法线需要包络与载波导数。忽略包络导数会在波前和尾部带来错误的亮边。
        float centerDerivative = 6.0 * core * (1.0 - core) / 0.15;
        float envelopeDerivative = envelope * (-8.0 * q / band - 0.325 / (1.0 + 0.65 * radius)) +
            g * spreading * centerDerivative;
        result.slope += amplitude * (envelope * k * c + envelopeDerivative * s) * (delta / radius);
    }

    // 大量波源在同一点重合时软限幅，防止网格突然抬高。斜率也乘同一曲线的导数。
    float compression = rcp(1.0 + 5.0 * abs(result.height));
    result.height *= compression;
    result.slope *= compression * compression;
    return result;
}
#endif
