Shader "RainLab/Wet Surface"
{
    Properties
    {
        _BaseColor("Dry Color", Color) = (0.48, 0.46, 0.43, 1)
        [Enum(Ground,0,Stone,1,Wood,2,Foliage,3)] _Look("Material Grain", Float) = 0
        _WetResponse("Wetness Response", Range(0, 2)) = 1
        _WetDarken("Wet Color Multiplier", Range(0.2, 1)) = 0.52
        _DryRoughness("Dry Roughness", Range(0.03, 1)) = 0.83
        _WetRoughness("Wet Roughness", Range(0.03, 1)) = 0.27
        _Reflectance("Wet Reflection Scale", Range(0, 2)) = 0.84
        [ToggleUI] _PuddleReceiver("Puddle Receiver", Float) = 0
        [NoScaleOffset] _RainEnvironment("Weather Environment", Cube) = "" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Wet Forward"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RainNoise.hlsl"

            TEXTURECUBE(_RainEnvironment);
            SAMPLER(sampler_RainEnvironment);
            float _RainLabWetness; // 全局 0..1。材料响应不会把其他项目 Shader 置为潮湿。
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Look, _WetResponse, _WetDarken, _DryRoughness, _WetRoughness, _Reflectance;
            float _PuddleReceiver;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float Grain(float3 p)
            {
                float response = 1.0;
                if (_Look == 2)
                {
                    // 木纹沿长轴拉伸，少量非周期噪声扰动脊线，保持世界尺度。
                    float wood = RainNoise(p.xz * float2(1.4, 26.0)) * 0.56 +
                        RainNoise(p.xz * float2(0.42, 8.6)) * 0.44;
                    float grain = sin(76.0 * p.z + 4.2 * RainNoise(p.xz * float2(0.75, 8.1)));
                    response = 0.70 + wood * 0.49 + grain * 0.064;
                }
                else if (_Look == 1)
                {
                    float2 plane = p.xz + p.y * float2(0.77, -0.61);
                    response = 0.69 + 0.42 * RainNoise(plane * 3.3) + 0.20 * RainNoise(plane * 16.1);
                }
                else if (_Look == 3)
                    response = 0.80 + 0.33 * RainNoise(p.xz * 11.0 + p.y * 2.5);
                else
                {
                    float soil = RainNoise(p.xz * 1.36);
                    float flecks = RainNoise(p.xz * 16.2);
                    float pores = RainNoise(p.xz * 32.6 + 49.2);
                    response = 0.60 + soil * 0.37 + flecks * 0.24 + pores * 0.11;
                }
                return response;
            }

            half3 Environment(float3 direction, float roughness)
            {
                return SAMPLE_TEXTURECUBE_LOD(_RainEnvironment, sampler_RainEnvironment, direction, roughness * 6.0).rgb;
            }

            #include "PuddleFilm.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(p);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float wet = saturate(_RainLabWetness * _WetResponse);
                float roughness = lerp(_DryRoughness, _WetRoughness, wet);
                // 水填入微孔后减弱漫反射。粗糙度控制高光聚集与 Cubemap 的预滤波层。
                half3 albedo = _BaseColor.rgb * Grain(p) * lerp(1.0, _WetDarken, wet);
                half diffuse = (0.40 + 0.51 * saturate(dot(n, sun.direction)) * sun.shadowAttenuation);
                half3 color = albedo * (diffuse * half3(0.82, 0.93, 1.02));
                float ng = saturate(dot(n, v));
                float fresnel = 0.023 + 0.977 * Pow4(1.0 - ng) * (1.0 - ng);
                half3 reflected = Environment(reflect(-v, n), roughness);
                color += reflected * _Reflectance * wet * (0.045 + 0.62 * fresnel);
                float nh = saturate(dot(n, SafeNormalize(v + sun.direction)));
                float gloss = lerp(112.0, 7.0, roughness);
                color += sun.color * (0.08 + 0.56 * wet) * pow(nh, gloss) *
                    sun.shadowAttenuation * saturate(dot(n, sun.direction));
                if (_PuddleReceiver > 0.5)
                    color = ShadePuddle(p, n, v, color);
                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
