#ifndef RAIN_LAB_PUDDLE_FILM_INCLUDED
#define RAIN_LAB_PUDDLE_FILM_INCLUDED

TEXTURE2D(_RainPuddleMask);
SAMPLER(sampler_RainPuddleMask);
TEXTURE2D(_RainPuddleState);
SAMPLER(sampler_RainPuddleState);
float4 _RainPuddleArea;
float _RainPuddleFill;

half3 ShadePuddle(float3 positionWS, float3 n, float3 v, half3 substrate)
{
    if (_RainPuddleFill <= 0.003 || n.y < 0.82) return substrate;
    float2 uv = (positionWS.xz - _RainPuddleArea.xy) / _RainPuddleArea.zw;
    if (any(uv < 0.0) || any(uv > 1.0)) return substrate;
    float rim = SAMPLE_TEXTURE2D(_RainPuddleMask, sampler_RainPuddleMask, uv).r - (1.0 - _RainPuddleFill) * 0.70;
    if (rim < -0.025) return substrate;

    // 由同一高度场像素的中心差分得到水膜斜率。宽高都为 128 纹素，世界空间步长不等。
    float2 stepUV = 1.0 / 128.0;
    float hx = SAMPLE_TEXTURE2D(_RainPuddleState, sampler_RainPuddleState, uv + float2(stepUV.x, 0)).r -
        SAMPLE_TEXTURE2D(_RainPuddleState, sampler_RainPuddleState, uv - float2(stepUV.x, 0)).r;
    float hz = SAMPLE_TEXTURE2D(_RainPuddleState, sampler_RainPuddleState, uv + float2(0, stepUV.y)).r -
        SAMPLE_TEXTURE2D(_RainPuddleState, sampler_RainPuddleState, uv - float2(0, stepUV.y)).r;
    float2 slope = float2(hx, hz) / (2.0 * stepUV * _RainPuddleArea.zw);
    float3 rippleNormal = normalize(float3(-slope.x * 0.62, 1, -slope.y * 0.62));
    float angle = 1.0 - saturate(dot(rippleNormal, v));
    float fresnel = 0.025 + 0.975 * Pow4(angle) * angle;
    half3 reflection = Environment(reflect(-v, rippleNormal), lerp(0.23, 0.08, saturate(rim * 2.0)));
    float reflectionWeight = saturate(0.19 + fresnel * 1.05 + rim * 0.42);
    half3 under = substrate * lerp(0.94, 0.39, saturate(rim * 1.55));
    half3 film = lerp(under + half3(0.010, 0.014, 0.018), reflection * half3(0.94, 0.97, 1.0), reflectionWeight);
    // 给倾斜的微波峰一层柔和的天空反射补光，让暗环境下也能读出撞击波前。
    float crest = smoothstep(0.035, 0.23, length(slope));
    float litSlope = saturate(0.43 + dot(rippleNormal.xz, float2(-1.06, 1.13)));
    film += half3(0.10, 0.15, 0.19) * (crest * litSlope * smoothstep(0.03, 0.21, rim));
    half border = smoothstep(-0.023, 0.11, rim) * saturate(_RainPuddleFill * 4.0);
    return lerp(substrate, film, border);
}
#endif
