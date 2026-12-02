Shader "RenderingLab/Outline/InvertedHull"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline", Color) = (0,0,0,1)
        _Width ("Width (world units)", Float) = .055
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Name "Inverted Hull"
            // 先画实体，Cull Front 再仅画外扩壳背面。实体深度挡住壳内部，只留下轮廓。
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _OutlineColor;
                float _Width;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                // TransformObjectToWorld 把顶点从模型空间移到世界空间。
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                // TransformObjectToWorldNormal 用逆转置处理法线并归一化，非等比缩放后仍沿单位法线走固定距离。
                // 硬边上同位置顶点的法线方向不一，所以外扩后会分离。
                positionWS += TransformObjectToWorldNormal(input.normalOS) * _Width;
                // 顶点外扩结束后，TransformWorldToHClip 再做相机变换和投影。
                return TransformWorldToHClip(positionWS);
            }

            float4 Frag() : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
}
