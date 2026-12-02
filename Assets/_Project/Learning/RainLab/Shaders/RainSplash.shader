Shader "RainLab/Splash Droplets"
{
    Properties { _Tint("Tint", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+21" "RenderType"="Transparent" }
        Pass
        {
            Name "Splash Droplets"
            Cull Off
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color * _Tint;
                output.uv = input.uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float edge = 1.0 - smoothstep(0.54, 1.0, length(p));
                float core = exp2(-11.0 * dot(p - float2(-0.21, 0.27), p - float2(-0.21, 0.27)));
                half a = edge * input.color.a;
                return half4(input.color.rgb * a * (0.56 + 0.68 * core), a);
            }
            ENDHLSL
        }
    }
}
