
Shader "Study/07_DirectIndirectShadow"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.8, 0.7, 0.6, 1)

        _IndirectStrength ("Indirect Strength", Range(0, 2)) = 1

        [Enum(Combined,0,Direct,1,Indirect,2,Shadow,3)]
        _ViewMode ("View Mode", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            // 启用主光源阴影变体
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AmbientProbe.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _IndirectStrength;
                float _ViewMode;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.positionWS =
                    TransformObjectToWorld(IN.positionOS);

                OUT.positionCS =
                    TransformWorldToHClip(OUT.positionWS);

                OUT.normalWS =
                    TransformObjectToWorldNormal(IN.normalOS);

                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 1. 世界空间法线
                half3 N = normalize(IN.normalWS);

                // 2. 获取主光源及其阴影
                float4 shadowCoord =
                    TransformWorldToShadowCoord(IN.positionWS);

                Light mainLight = GetMainLight(shadowCoord);

                // 3. Lambert 漫反射余弦
                half NdotL = saturate(
                    dot(N, mainLight.direction)
                );

                // 4. 直接光照
                half3 directLight =
                    mainLight.color
                    * NdotL
                    * mainLight.distanceAttenuation
                    * mainLight.shadowAttenuation;

                // 5. 环境/探针漫射照明
                half3 indirectLight =
                    SampleSH(N) * _IndirectStrength;

                // 6. 分模式观察
                if (_ViewMode < 0.5)
                {
                    return half4(
                        _BaseColor.rgb *
                        (directLight + indirectLight), 1);
                }

                if (_ViewMode < 1.5)
                {
                    return half4(
                        _BaseColor.rgb * directLight, 1);
                }

                if (_ViewMode < 2.5)
                {
                    return half4(
                        _BaseColor.rgb * indirectLight, 1);
                }

                half shadow = mainLight.shadowAttenuation;

                return half4(shadow, shadow, shadow, 1);
            }

            ENDHLSL
        }
    }
}
