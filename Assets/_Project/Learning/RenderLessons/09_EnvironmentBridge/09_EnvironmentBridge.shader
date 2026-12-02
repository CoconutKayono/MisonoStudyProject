Shader "Study/09_EnvironmentBridge"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.8, 0.5, 0.3, 1)
        _Direct ("Direct Light", Range(0,1)) = 1
        _Ambient ("Ambient Light", Range(0,1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Direct;
                float _Ambient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.positionCS =
                    TransformObjectToHClip(IN.positionOS.xyz);

                OUT.normalWS =
                    TransformObjectToWorldNormal(IN.normalOS);

                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);

                // 第一部分：主方向光
                Light light = GetMainLight();

                float NdotL =
                    saturate(dot(N, light.direction));

                float3 directLight =
                    light.color * NdotL;

                // 第二部分：环境漫反射光
                float3 ambientLight = SampleSH(N);

                // 第三部分：将两个贡献相加
                float3 finalLight =
                    directLight * _Direct
                    + ambientLight * _Ambient;

                float3 finalColor =
                    _BaseColor.rgb * finalLight;

                return float4(finalColor, 1.0);
            }

            ENDHLSL
        }
    }
}