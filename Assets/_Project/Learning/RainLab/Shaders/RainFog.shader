Shader "RainLab/Depth Atmosphere"
{
    Properties
    {
        _RainFogTint("Air Color", Color) = (0.53, 0.67, 0.74, 1)
        _RainFogDensity("Fog Density", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+11" "RenderType"="Transparent" }
        Pass
        {
            Name "Rain Depth Atmosphere"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZTest Always
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "RainNoise.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _RainFogTint;
            float _RainFogDensity;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vertex(uint id : SV_VertexID)
            {
                Varyings output;
                // 三个顶点覆盖屏幕。固定功能混合负责保留颜色，无需复制 Camera Color。
                output.positionCS = GetFullScreenTriangleVertexPosition(id);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool background = depth <= 0.00001;
                    float ndc = depth;
                #else
                    bool background = depth >= 0.99999;
                    float ndc = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                if (background)
                {
                    half a = 1.0 - exp(-_RainFogDensity * 29.0);
                    half3 air = _RainFogTint.rgb * lerp(0.76, 1.08, saturate(uv.y));
                    return half4(air * a, a);
                }

                float3 p = ComputeWorldSpacePosition(uv, ndc, UNITY_MATRIX_I_VP);
                float d = length(p - GetCameraPositionWS());
                // 雾由近到远积累，并在低洼处略厚。风吹过的低频团块改变远景透过率。
                float layer = exp(-max(0.0, p.y - 0.8) * 0.15);
                float flutter = RainNoise(p.xz * 0.155 + _Time.y * float2(-0.066, 0.084));
                float path = max(0.0, d - 8.5) * (0.36 + 0.45 * layer) *
                    lerp(0.78, 1.20, flutter);
                half a = min(0.86, 1.0 - exp(-_RainFogDensity * path));
                half3 tint = lerp(_RainFogTint.rgb * half3(0.86, 0.95, 1.01), _RainFogTint.rgb,
                    smoothstep(16.0, 44.0, d));
                return half4(tint * a, a);
            }
            ENDHLSL
        }
    }
}
