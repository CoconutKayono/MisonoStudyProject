// 黑色 5 纹素轮廓已存进 RGBA 纹理，由 OutlineTextureBaker 生成。
Shader "RenderingLab/Outline/AlphaBaked"
{
    Properties
    {
        _MainTex ("Baked RGBA", 2D) = "white" {}
        _Gap ("Remap UV to trimmed mesh", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Alpha Baked"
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
                float _Gap;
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
                // SAMPLE_TEXTURE2D 通过 Unity 的平台宏读取纹理，过滤和寻址由采样器决定。
                float4 source = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                // 纹理里已经同时有图形与黑色外线，运行时只做一次采样。
                return float4(source.rgb * source.a, source.a);
            }
            ENDHLSL
        }
    }
}
