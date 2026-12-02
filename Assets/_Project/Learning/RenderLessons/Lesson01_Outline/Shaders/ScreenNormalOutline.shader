Shader "RenderingLab/Outline/ScreenNormalOutline"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline", Color) = (0,0,0,1)
        _Width ("Radius in render pixels", Float) = 2
        _NormalThreshold ("1 - dot threshold", Float) = .18
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Screen Normal Outline"
            // 全屏几何只提供片元坐标，深度来自纹理。保留相机深度和颜色的 Alpha 通道。
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _OutlineColor;
                float _Width, _NormalThreshold;
            CBUFFER_END

            float4 Vert(uint vertexID : SV_VertexID) : SV_POSITION
            {
                // GetFullScreenTriangleVertexPosition 用 0、1、2 三个顶点编号生成覆盖视口的裁剪坐标。
                // C# 的 DrawProcedural 直接提供这三个编号，无需网格资源。
                return GetFullScreenTriangleVertexPosition(vertexID);
            }

            float EdgeNormal(float3 a, float3 b)
            {
                // dot(v,v) 是长度的平方。先检查背景的零法线，避免给零向量做归一化。
                float aa = dot(a, a), bb = dot(b, b);
                if (aa < .01 || bb < .01)
                    return (aa < .01) != (bb < .01) ? 1.0 : 0.0;

                // rsqrt(x) 返回 1/sqrt(x)。乘上两向量长度乘积的倒数，点积就等于夹角余弦。
                // 余弦经 clamp 限在 [-1,1]，防止舍入越界。1 - cos 在方向相同处为零。
                return 1.0 - clamp(dot(a, b) * rsqrt(aa * bb), -1, 1);
            }

            float4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                // 片元阶段的 SV_POSITION.xy 是 RT 像素坐标。round 用整数像素作采样半径。
                int2 pixel = int2(positionCS.xy);
                int2 maxPixel = int2(_ScaledScreenParams.xy) - 1;
                int radius = max(1, (int)round(_Width));

                // LoadSceneNormals 用整数坐标取 URP 的世界空间法线。屏幕边界外没有可读像素。
                float3 centerNormal = LoadSceneNormals(pixel);
                float normal = 0;

                const int2 directions[4] = { int2(1,0), int2(-1,0), int2(0,1), int2(0,-1) };
                // [unroll] 提示编译器展开固定的四次循环。clamp 把边界外的位置拉回有效范围。
                [unroll] for (int i = 0; i < 4; i++)
                {
                    int2 next = clamp(pixel + directions[i] * radius, int2(0,0), maxPixel);
                    normal = max(normal, EdgeNormal(centerNormal, LoadSceneNormals(next)));
                }

                // step(threshold, difference) 在差异达到阈值时返回 1，否则返回 0。
                float edge = step(_NormalThreshold, normal);
                return float4(_OutlineColor.rgb, _OutlineColor.a * edge * step(.5, _Width));
            }
            ENDHLSL
        }
    }
}
