#ifndef GRASS_LAB_DEPTH_INCLUDED
#define GRASS_LAB_DEPTH_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "GrassBlade.hlsl"

struct GrassDepthVaryings
{
    float4 positionCS : SV_POSITION;
    half3 normalWS : TEXCOORD0;
};

GrassDepthVaryings GrassDepthVertex(BladeVertex input)
{
    // 深度/法线预 Pass 与颜色、阴影都调用同一套位移，避免风中深度和轮廓分离。
    DeformedBlade blade = DeformBlade(input);
    GrassDepthVaryings output;
    output.positionCS = TransformWorldToHClip(blade.position);
    output.normalWS = blade.normal;
    return output;
}

half4 GrassDepthFragment(GrassDepthVaryings input) : SV_Target
{
    return 0;
}

half4 GrassNormalsFragment(GrassDepthVaryings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
{
    float3 n = NormalizeNormalPerPixel(input.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
    #if defined(_GBUFFER_NORMALS_OCT)
    float2 packed = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
    return half4(PackFloat2To888(saturate(packed)), 0);
    #else
    return half4(n, 0);
    #endif
}

float3 _LightDirection, _LightPosition;
GrassDepthVaryings GrassShadowVertex(BladeVertex input)
{
    DeformedBlade blade = DeformBlade(input);
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDir = SafeNormalize(_LightPosition - blade.position);
    #else
    float3 lightDir = _LightDirection;
    #endif
    float3 n = dot(blade.normal, lightDir) < 0.0 ? -blade.normal : blade.normal;
    GrassDepthVaryings output;
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(blade.position, n, lightDir)));
    output.normalWS = n;
    return output;
}
#endif
