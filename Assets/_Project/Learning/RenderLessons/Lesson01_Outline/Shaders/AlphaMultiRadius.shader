// 取中心和三个环共 25 个样本。中间半径能补上部分被最大半径跨过的像素。
Shader "RenderingLab/Outline/AlphaMultiRadius"
{
    Properties
    {
        _MainTex ("Source RGBA", 2D) = "white" {}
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
            Name "Alpha Multi Radius"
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

            // UnityPerMaterial 收集同一材质的参数，供 URP 的 SRP Batcher 使用。
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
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

            float ReadAlpha(float2 uv)
            {
                // any 把逐分量比较汇总为一个真假值。只要 U 或 V 出界，就把该点当透明。
                if (any(uv < 0.0) || any(uv > 1.0))
                    return 0;
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
            }

            void Tap(float2 uv, float2 offset, inout float high, inout float low)
            {
                // inout 允许函数更新调用者的变量。每一拍只读取一次 Alpha，再更新最亮和最暗值。
                float alpha = ReadAlpha(uv + offset);
                high = max(high, alpha);
                low = min(low, alpha);
            }

            void ReadRing(float2 uv, float2 stepUV, inout float high, inout float low)
            {
                Tap(uv, float2( stepUV.x, 0), high, low);
                Tap(uv, float2(-stepUV.x, 0), high, low);
                Tap(uv, float2(0,  stepUV.y), high, low);
                Tap(uv, float2(0, -stepUV.y), high, low);

                // 对角偏移的两个分量各乘 1/sqrt(2)，保证斜向与轴向的取样半径相同。
                float2 diagonal = stepUV * 0.70710678;
                Tap(uv, diagonal, high, low);
                Tap(uv, -diagonal, high, low);
                Tap(uv, float2(diagonal.x, -diagonal.y), high, low);
                Tap(uv, float2(-diagonal.x, diagonal.y), high, low);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float4 source = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                // _Time.y 是运行秒数。_Pulse 为 0 时用固定宽度，为 1 时按正弦周期缩放。
                float beat = lerp(1.0, 0.65 + 0.35 * sin(_Time.y * 2.5), _Pulse);
                float width = _Width * beat;

                float high = source.a;
                float low = source.a;
                // _MainTex_TexelSize.xy 是 (1/纹理宽, 1/纹理高)，把纹素宽度换成 UV 偏移。
                float2 stepUV = _MainTex_TexelSize.xy * width;
                // 每环使用相同八方向。三个半径依次为全宽、1/3 宽和 2/3 宽。
                ReadRing(uv, stepUV, high, low);
                ReadRing(uv, stepUV * (1.0 / 3.0), high, low);
                ReadRing(uv, stepUV * (2.0 / 3.0), high, low);

                // saturate 把结果限制到 [0,1]。邻居较实则加外圈，邻居较透明则混入内圈。
                float outerMask = saturate(high - source.a);
                // 内圈只改源图颜色。除以原覆盖率，避免半透明处对同一权重再乘一次 Alpha。
                float innerMask = saturate(source.a - low) / max(source.a, 0.0001);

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
