#ifndef GRASS_LAB_LIGHTING_INCLUDED
#define GRASS_LAB_LIGHTING_INCLUDED

half3 ShadeGrass(float3 positionWS, half3 geometricNormal, half4 look, bool frontFace)
{
    half t = look.x;
    half across = abs(look.y);
    half variation = (look.w - 0.5) * _GrassColorVariation;
    half3 middle = lerp(_GrassTint.rgb, _TallTint.rgb, look.z * 0.46);
    middle *= half3(1.0 + variation * 0.56, 1.0 + variation * 0.29, 1.0 - variation * 0.28);
    half3 tips = lerp(_TipColor.rgb, middle, saturate(0.22 + variation * 0.62));
    half3 albedo = lerp(_RootColor.rgb, middle, smoothstep(0.03, 0.59, t));
    albedo = lerp(albedo, tips, smoothstep(0.57, 1.0, t) * 0.82);

    // 叶面用折脊与顶点参数提供纹理基准。远处用屏幕导数淡出细脉，避免闪烁。
    float detail = 1.0 - smoothstep(0.15, 0.81, fwidth(across));
    half vein = exp2(-17.0 * across) * smoothstep(0.11, 0.34, t) * (1.0 - smoothstep(0.84, 1.0, t));
    half striae = sin((look.y * 12.6 + sin(t * 7.9) * 0.43 + look.w * 5.7) * 2.25);
    albedo *= 1.0 + detail * (vein * 0.15 + striae * 0.027 - across * 0.077);
    albedo *= lerp(0.56, 1.0, smoothstep(0.02, 0.56, t)); // 草簇底部的局部 AO 近似。

    half wet = saturate(_GrassWeather.x);
    // 水膜降低漫反射并集中高光。RainLab 的雨量仅控制天空光的艺术响应。
    albedo *= lerp(half3(1, 1, 1), half3(0.52, 0.70, 0.71), wet);

    half3 n = normalize(geometricNormal) * (frontFace ? 1 : -1);
    half3 v = GetWorldSpaceNormalizeViewDir(positionWS);
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    half nl = dot(n, sun.direction);
    half facing = saturate(nl * 0.79 + 0.21);
    half shadow = lerp(0.35, 1.0, sun.shadowAttenuation);
    half3 ambient = lerp(half3(0.42, 0.54, 0.56), half3(0.56, 0.65, 0.60), t);
    half cloudiness = lerp(1.0, 0.65, saturate(_GrassWeather.y));
    half3 direct = sun.color * (0.68 * facing * shadow * cloudiness);
    
    // 薄叶背光的艺术近似。视线越接近背光方向，叶片中上段越显暖色透光。
    half behind = saturate(-nl * 0.75 + 0.25);
    half forwardScatter = pow(saturate(dot(v, -sun.direction)), 2.7);
    half transmission = behind * (0.18 + 0.82 * forwardScatter) * smoothstep(0.16, 0.85, t);
    half3 transmitted = albedo * half3(0.95, 0.69, 0.24) * transmission * _Transmission * shadow;
    half nh = saturate(dot(n, SafeNormalize(v + sun.direction)));
    half specular = pow(nh, lerp(38.0, 96.0, wet)) * saturate(nl) *
        smoothstep(0.25, 0.90, t) * lerp(0.092, 0.44, wet);
    half grazing = 1.0 - saturate(dot(n, v));
    transmitted += half3(0.04, 0.09, 0.125) * (wet * grazing * grazing * smoothstep(0.30, 0.92, t));
    return albedo * (ambient + direct) + transmitted + sun.color * specular * shadow;
}
#endif
