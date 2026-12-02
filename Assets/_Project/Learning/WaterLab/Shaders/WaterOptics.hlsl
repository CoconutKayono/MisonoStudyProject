#ifndef WATER_LAB_OPTICS_INCLUDED
#define WATER_LAB_OPTICS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

TEXTURECUBE(_PoolReflection);
SAMPLER(sampler_PoolReflection);

float WaterFresnel(float3 normalWS, float3 viewWS)
{
    // Schlick 近似。水的正视反射率约 0.02，视线临近平行时由环境反射主导。
    float edge = 1.0 - saturate(dot(normalWS, viewWS));
    float edge2 = edge * edge;
    return 0.02 + 0.98 * edge2 * edge2 * edge;
}

float2 WaterRefractionUV(float2 uv, float3 positionWS, float3 normalWS, float waterDepth,
    float referencePixels)
{
    // 使用相对平水的法线偏移。幅度以 1080p 像素为参考，保持相同画幅下的大致比例。
    float3 offsetVS = TransformWorldToViewDir(normalWS - float3(0, 1, 0), false);
    float2 normalizedPixel = float2(GetScaledScreenParams().y / GetScaledScreenParams().x, 1) / 1080.0;
    float border = min(min(uv.x, uv.y), min(1.0 - uv.x, 1.0 - uv.y));
    float fade = smoothstep(0.0, 0.31, waterDepth) * smoothstep(0.004, 0.045, border);
    float2 candidate = uv + offsetVS.xy * normalizedPixel * (3.0 * referencePixels * fade);
    #if UNITY_UV_STARTS_AT_TOP
        candidate.y = uv.y + (candidate.y - uv.y) * (-_ProjectionParams.x);
    #endif
    if (any(candidate < 0.0) || any(candidate > 1.0) || fade <= 0.001 || referencePixels <= 0.001)
        return uv;

    float3 sampleWS;
    if (!TryWaterBackground(candidate, sampleWS))
        return uv;
    // 若扰动后的采样打在水面上方的岸石或更靠近摄像机的前景，退回原 UV。
    float surfaceEye = -TransformWorldToView(positionWS).z;
    float sampleEye = -TransformWorldToView(sampleWS).z;
    float valid = smoothstep(-0.03, 0.10, positionWS.y - sampleWS.y) *
        smoothstep(0.01, 0.14, sampleEye - surfaceEye);
    return lerp(uv, candidate, valid);
}

float3 WaterReflection(float3 normalWS, float3 viewWS, float roughness)
{
    // 一次预滤波立方体采样。较高 mip 把高频环境细节变成柔和反射。
    float3 reflected = reflect(-viewWS, normalWS);
    return SAMPLE_TEXTURECUBE_LOD(_PoolReflection, sampler_PoolReflection, reflected, roughness * 6.0).rgb;
}
#endif
