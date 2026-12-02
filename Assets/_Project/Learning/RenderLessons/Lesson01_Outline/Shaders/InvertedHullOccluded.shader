Shader "RenderingLab/Outline/InvertedHullOccluded"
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
            Name "Occluded Inverted Hull"
            // Cull Front 仅画外扩壳背面。Greater 选择深度落在不透明表面后面的片元。
            // HullStencil 先标记原网格投影。NotEqual 排除该区域，避免把整个被遮挡物体填满。
            Cull Front
            ZWrite Off
            ZTest Greater
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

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
