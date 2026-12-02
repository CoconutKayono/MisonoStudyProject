// 用离线生成的有符号距离直接决定轮廓带。每片元读取原图和距离图各一次。
Shader "RenderingLab/Outline/AlphaSdf"
{
    Properties
    {
        _MainTex ("Source RGBA", 2D) = "white" {}
        _DistanceTex ("Signed distance (linear)", 2D) = "gray" {}
        [HDR] _OuterColor ("Outer color", Color) = (0,0,0,1)
        [HDR] _InnerColor ("Inner color", Color) = (1,1,1,1)
        [HDR] _GradientColor ("Gradient top", Color) = (0,0.8,1,1)
        _Width ("Width (source texels)", Float) = 5
        _Placement ("Outer 0 / Inner 1 / Both 2", Float) = 0
        _Gradient ("Gradient", Float) = 0
        _Pulse ("Breathing", Float) = 0
        _Intensity ("RGB intensity", Float) = 1
        _Gap ("Remap UV to trimmed mesh", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Alpha SDF"
            // 双面四边形接受实体遮挡，透明像素不写深度。RGB 已乘自身 Alpha，源混合系数用 One。
            Cull Off
            ZTest LEqual
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // TEXTURE2D 声明纹理本身，SAMPLER 声明过滤和寻址状态。两者一起传给采样宏。
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_DistanceTex);
            SAMPLER(sampler_DistanceTex);

            // UnityPerMaterial 收集同一材质的参数，供 URP 的 SRP Batcher 使用。
            CBUFFER_START(UnityPerMaterial)
                float4 _OuterColor, _InnerColor, _GradientColor;
                float _Width, _Placement, _Gradient, _Pulse, _Intensity, _Gap;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // TransformObjectToHClip 把模型空间顶点经模型、视图、投影矩阵变到齐次裁剪空间。
                output.positionCS = TransformObjectToHClip(input.positionOS);
                // lerp(a,b,t) 从 a 向 b 插值。两端 UV 向中心各缩进 _Gap，与场景里的网格裁切同步。
                output.uv = lerp(input.uv, 1.0 - input.uv, _Gap);
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float4 source = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                // _Time.y 是运行秒数。_Pulse 为 0 时用固定宽度，为 1 时按正弦周期缩放。
                float beat = lerp(1.0, 0.65 + 0.35 * sin(_Time.y * 2.5), _Pulse);
                float width = _Width * beat;

                // 距离纹理的 R 通道把 ±24 纹素编码成 [0,1]。0.5 是边界，负距离在图形内。
                float encoded = SAMPLE_TEXTURE2D(_DistanceTex, sampler_DistanceTex, uv).r;
                float distance = (encoded - 0.5) * 48;
                // fwidth 估计 distance 跨一屏幕像素的变化量，缩放时据此调整抗锯齿过渡宽度。
                float aa = max(fwidth(distance) * 0.5, 0.15);
                // smoothstep 在两端阈值之间平滑过渡；内外各相乘一次，留下边界附近的窄带。
                float outerMask = smoothstep(-aa, aa, distance)
                    * (1.0 - smoothstep(width - aa, width + aa, distance)) * (1.0 - source.a);
                // 量程端点只代表距离已经饱和。屏蔽它们可让全透明纹理在最大宽度下仍保持透明。
                outerMask *= 1.0 - step(0.999, encoded);
                float innerMask = step(0.001, encoded) * (1.0 - smoothstep(-aa, aa, distance))
                    * smoothstep(-width - aa, -width + aa, distance);

                // step(edge, x) 在 x 达到 edge 时返回 1，宽度为零时关闭内外线。
                float4 outerColor = lerp(_OuterColor, _GradientColor, uv.y * _Gradient);
                float outerAlpha = outerMask * outerColor.a * step(0.001, width) * (_Placement != 1.0);
                float innerAlpha = innerMask * _InnerColor.a * step(0.001, width) * (_Placement != 0.0);
                // 内线改变 RGB、保留原覆盖率。外线填补剩余覆盖率。分别预乘后与背景混合。
                float alpha = source.a + outerAlpha;
                float3 inside = lerp(source.rgb, _InnerColor.rgb * _Intensity, innerAlpha) * source.a;
                return float4(inside + outerColor.rgb * _Intensity * outerAlpha, alpha);
            }
            ENDHLSL
        }
    }
}
