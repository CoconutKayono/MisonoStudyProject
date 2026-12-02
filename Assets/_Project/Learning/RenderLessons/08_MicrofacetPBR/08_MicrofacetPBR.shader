
Shader "Study/08_MicrofacetPBR"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 0.2, 0.1, 1)
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Roughness ("Roughness", Range(0.05, 1)) = 0.5
        _DebugMode ("Debug: 0 All, 1 Diffuse, 2 Spec, 3 F", Range(0, 3)) = 0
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
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #define MY_PI 3.14159265359

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Metallic;
                float _Roughness;
                float _DebugMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            // F: Schlick Fresnel
            float3 FresnelSchlick(float cosTheta, float3 F0)
            {
                return F0 + (1.0 - F0) * pow(1.0 - cosTheta, 5.0);
            }

            // D: GGX Normal Distribution
            float DistributionGGX(float NdotH, float roughness)
            {
                float a = max(roughness * roughness, 0.045);
                float a2 = a * a;

                float d = NdotH * NdotH * (a2 - 1.0) + 1.0;

                return a2 / (MY_PI * d * d);
            }

            // G1: Smith GGX 单方向遮挡
            float GeometryGGX1(float NdotX, float roughness)
            {
                float a = max(roughness * roughness, 0.045);
                float a2 = a * a;

                float denominator =
                    NdotX + sqrt(a2 + (1.0 - a2) * NdotX * NdotX);

                return (2.0 * NdotX) / max(denominator, 0.0001);
            }

            // G: 入射方向和出射方向的遮挡
            float GeometrySmith(float NdotL, float NdotV, float roughness)
            {
                return GeometryGGX1(NdotL, roughness)
                     * GeometryGGX1(NdotV, roughness);
            }

            float4 Frag(Varyings IN) : SV_Target
            {
                float3 N = SafeNormalize(IN.normalWS);
                float3 V = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();

                float3 L = SafeNormalize(mainLight.direction);

                float NdotL = saturate(dot(N, L));
                float NdotV = saturate(dot(N, V));

                if (NdotL <= 0.0 || NdotV <= 0.0)
                    return float4(0, 0, 0, 1);

                float3 H = SafeNormalize(L + V);

                float NdotH = saturate(dot(N, H));
                float VdotH = saturate(dot(V, H));

                // 非金属默认 F0 = 0.04
                // 金属采用 BaseColor 作为彩色 F0
                float3 F0 = lerp(
                    float3(0.04, 0.04, 0.04),
                    _BaseColor.rgb,
                    _Metallic
                );

                float3 F = FresnelSchlick(VdotH, F0);
                float D = DistributionGGX(NdotH, _Roughness);
                float G = GeometrySmith(NdotL, NdotV, _Roughness);

                // 镜面 BRDF
                float3 specularBRDF =
                    (D * G * F) /
                    max(4.0 * NdotL * NdotV, 0.0001);

                // 漫反射 BRDF
                float3 kD = (1.0 - F) * (1.0 - _Metallic);

                float3 diffuseBRDF =
                    kD * _BaseColor.rgb / MY_PI;

                // 直接光积分的离散光源近似
                float3 lightRadiance =
                    mainLight.color * mainLight.distanceAttenuation;

                float3 diffuseLight =
                    diffuseBRDF * lightRadiance * NdotL;

                float3 specularLight =
                    specularBRDF * lightRadiance * NdotL;

                if (_DebugMode > 2.5)
                    return float4(F, 1);

                if (_DebugMode > 1.5)
                    return float4(specularLight, 1);

                if (_DebugMode > 0.5)
                    return float4(diffuseLight, 1);

                return float4(diffuseLight + specularLight, 1);
            }
            ENDHLSL
        }
    }
}
