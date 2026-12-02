#ifndef WATER_LAB_DEPTH_INCLUDED
#define WATER_LAB_DEPTH_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

// _CameraDepthTexture 只含不透明场景。水自身不写深度，故采样可以看到河床与石头。
bool TryWaterBackground(float2 uv, out float3 positionWS)
{
    float rawDepth = SampleSceneDepth(uv);
    positionWS = 0;
    #if UNITY_REVERSED_Z
        if (rawDepth <= 0.00001) return false;
        float ndcDepth = rawDepth;
    #else
        if (rawDepth >= 0.99999) return false;
        float ndcDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
    #endif
    positionWS = ComputeWorldSpacePosition(uv, ndcDepth, UNITY_MATRIX_I_VP);
    return true;
}
#endif
