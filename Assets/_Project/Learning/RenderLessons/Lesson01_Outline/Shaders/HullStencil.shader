Shader "RenderingLab/Outline/HullStencil"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" }
        Pass
        {
            Name "Mark original silhouette"
            // 记录原网格的屏幕投影，即使原网格在遮挡物后面。只写模板的第 6 位。
            // 外扩壳随后用模板排除投影内部，使用实体深度判断剩余区域是否被遮挡。
            Cull Back
            ZTest Always
            ZWrite Off
            ColorMask 0
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                // TransformObjectToHClip 做模型、视图和投影变换。这里保留原顶点位置供模板标记。
                return TransformObjectToHClip(positionOS);
            }
            float4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
