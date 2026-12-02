Shader "RainLab/Lantern Glow"
{
    Properties { [HDR] _Glow("Warm Glass Radiance", Color) = (4.0, 1.9, 0.53, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Lantern Glass"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Glow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 box : TEXCOORD0; };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.box = input.positionOS.xyz;
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                // 灯芯集中在玻璃下半部。保留 HDR 能量供 Bloom 和庭院反射的烘焙使用。
                float focus = 1.0 - smoothstep(0.08, 0.67, abs(input.box.y + 0.12));
                return half4(_Glow.rgb * lerp(0.42, 1.0, focus), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
