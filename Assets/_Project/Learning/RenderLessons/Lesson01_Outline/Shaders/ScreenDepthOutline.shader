Shader "RenderingLab/Outline/ScreenDepthOutline"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline", Color) = (0,0,0,1)
        _Width ("Radius in render pixels", Float) = 2
        _DepthThreshold ("Relative depth threshold", Float) = .035
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Screen Depth Outline"
            // 全屏几何只提供片元坐标，深度来自纹理。保留相机深度和颜色的 Alpha 通道。
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _OutlineColor;
                float _Width, _DepthThreshold;
            CBUFFER_END

            float4 Vert(uint vertexID : SV_VertexID) : SV_POSITION
            {
                // GetFullScreenTriangleVertexPosition 用 0、1、2 三个顶点编号生成覆盖视口的裁剪坐标。
                // C# 的 DrawProcedural 直接提供这三个编号，无需网格资源。
                return GetFullScreenTriangleVertexPosition(vertexID);
            }

            float EdgeDepth(float center, float neighbor)
            {
                // LinearEyeDepth 用 _ZBufferParams 把非线性设备深度换成相机前向的线性距离，并处理反向 Z。
                float a = LinearEyeDepth(center, _ZBufferParams);
                float b = LinearEyeDepth(neighbor, _ZBufferParams);
                // 用较近一侧的距离归一化，阈值表示相对深度变化，.1 避免除以过小的值。
                return abs(a - b) / max(min(a, b), .1);
            }

            float4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                // 片元阶段的 SV_POSITION.xy 是 RT 像素坐标。round 用整数像素作采样半径。
                int2 pixel = int2(positionCS.xy);
                int2 maxPixel = int2(_ScaledScreenParams.xy) - 1;
                int radius = max(1, (int)round(_Width));

                // LoadSceneDepth 用整数坐标取单个原始深度，不经过双线性过滤。
                float centerDepth = LoadSceneDepth(pixel);
                float depth = 0;

                const int2 directions[4] = { int2(1,0), int2(-1,0), int2(0,1), int2(0,-1) };
                // [unroll] 提示编译器展开固定的四次循环。clamp 把边界外的位置拉回有效范围。
                [unroll] for (int i = 0; i < 4; i++)
                {
                    int2 next = clamp(pixel + directions[i] * radius, int2(0,0), maxPixel);
                    depth = max(depth, EdgeDepth(centerDepth, LoadSceneDepth(next)));
                }

                // step(threshold, difference) 在差异达到阈值时返回 1，否则返回 0。
                float edge = step(_DepthThreshold, depth);
                return float4(_OutlineColor.rgb, _OutlineColor.a * edge * step(.5, _Width));
            }
            ENDHLSL
        }
    }
}
