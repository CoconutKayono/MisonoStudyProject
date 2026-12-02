
Shader "Study/CharacterLighting01"
{
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)

        _Mode ("Mode: 0 Unlit, 1 Lambert, 2 Toon",
               Range(0,2)) = 1

        _AmbientStrength ("Ambient Strength",
                          Range(0,1)) = 0.15

        _ToonThreshold ("Toon Threshold",
                        Range(0,1)) = 0.5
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

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Mode;
                float _AmbientStrength;
                float _ToonThreshold;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float2 uv         : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                OUT.positionCS =
                    TransformObjectToHClip(IN.positionOS.xyz);

                OUT.normalWS =
                    TransformObjectToWorldNormal(IN.normalOS);

                OUT.uv =
                    TRANSFORM_TEX(IN.uv, _BaseMap);

                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 读取材质基础颜色
                half3 baseColor =
                    SAMPLE_TEXTURE2D(
                        _BaseMap,
                        sampler_BaseMap,
                        IN.uv
                    ).rgb * _BaseColor.rgb;

                // 模式 0：不计算光照
                if (_Mode < 0.5)
                {
                    return half4(baseColor, 1);
                }

                // 取得表面法线与光照方向
                float3 N = normalize(IN.normalWS);

                Light mainLight = GetMainLight();

                float3 L = normalize(mainLight.direction);

                // Lambert 余弦因子
                float NdotL = saturate(dot(N, L));

                float diffuse = NdotL;

                // 模式 2：离散化光照
                if (_Mode > 1.5)
                {
                    diffuse = step(
                        _ToonThreshold,
                        NdotL
                    );
                }

                // 教学用常量环境补光
                float3 ambient = float3(
                    _AmbientStrength,
                    _AmbientStrength,
                    _AmbientStrength
                );

                // 直接光照 + 简化环境补光
                float3 lighting =
                    ambient +
                    diffuse * mainLight.color.rgb;

                float3 finalColor = baseColor * lighting;

                return half4(finalColor, 1);
            }

            ENDHLSL
        }
    }
}
