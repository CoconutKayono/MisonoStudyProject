Shader "Custom/URP/InvertedHullOutline"
{
    Properties
    {
        [MainColor] _BaseColor ("Base Color", Color) = (0.8, 0.8, 0.8, 1)

        _OutlineColor ("Outline Color", Color) = (0, 0, 0, 1)

        _OutlineWidth ("Outline Width (Object Space)", Range(0, 0.1)) = 0.02

        _AmbientStrength ("Ambient Strength", Range(0, 1)) = 0.25
        [ToggleUI] _UseSmoothOutlineNormals ("Use Smooth Outline Normals", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        // =========================================================
        // Pass 1: 原始模型
        // =========================================================

        Pass
        {
            Name "ForwardLit"

            Tags
            {
                "LightMode" = "UniversalForwardOnly"
            }

            Cull Back
            ZTest LEqual
            ZWrite On

            HLSLPROGRAM

            #pragma target 3.0
            #pragma vertex ForwardVert
            #pragma fragment ForwardFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _OutlineColor;
                float _OutlineWidth;
                float _AmbientStrength;
                float _UseSmoothOutlineNormals;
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

            Varyings ForwardVert(Attributes IN)
            {
                Varyings OUT;

                // Object Space -> Clip Space
                OUT.positionCS =
                    TransformObjectToHClip(IN.positionOS.xyz);

                // Object Space Normal -> World Space Normal
                OUT.normalWS =
                    TransformObjectToWorldNormal(IN.normalOS);

                return OUT;
            }

            half4 ForwardFrag(Varyings IN) : SV_Target
            {
                half3 normalWS = normalize(IN.normalWS);

                // 获取场景主光源
                Light mainLight = GetMainLight();

                // Lambert 漫反射
                half3 diffuse = LightingLambert(
                    mainLight.color,
                    mainLight.direction,
                    normalWS
                );

                // 简单环境光
                half3 ambient = _AmbientStrength;

                half3 finalColor =
                    _BaseColor.rgb * (ambient + diffuse);

                return half4(finalColor, _BaseColor.a);
            }

            ENDHLSL
        }

        // =========================================================
        // Pass 2: Inverted Hull Outline
        // =========================================================

        Pass
        {
            Name "Outline"

            Tags
            {
                "LightMode" = "SRPDefaultUnlit"
            }

            Cull Front
            ZTest LEqual
            ZWrite On

            HLSLPROGRAM

            #pragma target 3.0
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _OutlineColor;
                float _OutlineWidth;
                float _AmbientStrength;
                float _UseSmoothOutlineNormals;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 bakedOutlineNormal : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings OutlineVert(Attributes IN)
            {
                Varyings OUT;

                float3 outlineDirectionOS = IN.normalOS;
                // W = 2 由烘焙工具写入，缺少烘焙数据时使用原始法线。
                if (_UseSmoothOutlineNormals > 0.5 && IN.bakedOutlineNormal.w == 2.0)
                {
                    outlineDirectionOS = IN.bakedOutlineNormal.xyz;
                }
                outlineDirectionOS = SafeNormalize(outlineDirectionOS);

                // 2. 沿法线方向膨胀顶点
                float3 expandedPositionOS =
                    IN.positionOS.xyz
                    + outlineDirectionOS * _OutlineWidth;

                // 3. 转换到裁剪空间
                OUT.positionCS =
                    TransformObjectToHClip(expandedPositionOS);

                return OUT;
            }

            half4 OutlineFrag(Varyings IN) : SV_Target
            {
                return _OutlineColor;
            }

            ENDHLSL
        }
    }

    FallBack Off
}
