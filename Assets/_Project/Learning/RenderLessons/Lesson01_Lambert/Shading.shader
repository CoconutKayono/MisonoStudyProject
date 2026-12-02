Shader "Learning/Character Lighting Study"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Enum(Unlit,0,Flat,1,Gouraud,2,Phong,3)] _Mode ("Shading", Float) = 3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Mode;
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
                float3 normalWS : TEXCOORD1;
                float vertexDiffuse : TEXCOORD2;
            };

            float DiffuseFactor(float3 normalWS, float3 toLightWS)
            {
                return saturate(dot(normalize(normalWS), toLightWS));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                Light mainLight = GetMainLight();
                output.vertexDiffuse = DiffuseFactor(output.normalWS, mainLight.direction);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_Mode < 0.5)
                    return half4(_BaseColor.rgb, 1);

                Light mainLight = GetMainLight();
                float factor;
                if (_Mode < 1.5)
                {
                    // 取三角形平面内的两个位移方向，它们的叉积就是三角形的几何法线。
                    float3 faceNormal = cross(ddx(input.positionWS), ddy(input.positionWS));
                    // 叉积的朝向可能取决于屏幕坐标的方向。
                    if (dot(faceNormal, input.normalWS) < 0)
                        faceNormal = -faceNormal;
                    factor = DiffuseFactor(faceNormal, mainLight.direction);
                }
                else if (_Mode < 2.5)
                {
                    factor = input.vertexDiffuse;
                }
                else
                {
                    factor = DiffuseFactor(input.normalWS, mainLight.direction);
                }
                return half4(_BaseColor.rgb * mainLight.color * factor, 1);
            }
            ENDHLSL
        }
    }
}