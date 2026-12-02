Shader "WaterLab/Basin Surface"
{
    Properties
    {
        _Tint("Tint", Color) = (1, 1, 1, 1)
        _Grain("Stone Grain", Range(0, 1)) = 0.42
        _CausticStrength("Underwater Caustics", Range(0, 2)) = 0.71
        [HideInInspector] _WaterLabCausticState("Water Level, Wave Scale, Speed, Height", Vector) = (0, 1.05, 1, 0.76)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Basin Color"
            Tags { "LightMode"="UniversalForward" }
            // 池底、石材和植物都不透明，写入深度供后续水面恢复场景位置。
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WaterWaves.hlsl"
            #include "WaterCaustics.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Grain;
            float _CausticStrength;
            float4 _WaterLabCausticState;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 color : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color.rgb * _Tint.rgb;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                float3 p = input.positionWS;
                // 世界空间细纹在跨网格处保持同尺度。频率和强度较低，以免盖过石头整体色块。
                float bands = sin(dot(p, float3(9.4, 15.6, 7.1)) + 1.1 * sin(dot(p, float3(3.3, 2.7, -5.1))));
                float details = sin(dot(p, float3(-23.1, 9.2, 18.8))) * sin(dot(p, float3(13.9, 28.8, 20.6)));
                float grain = 1.0 + _Grain * (bands * 0.12 + details * 0.13);
                // 按片元选阴影级联。顶点坐标插值会让跨级联的三角形误采阴影图上的另一块区域。
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                half lambert = saturate(dot(normalWS, sun.direction));
                half sky = saturate(normalWS.y * 0.5 + 0.5);
                half3 ambient = lerp(half3(0.19, 0.27, 0.31), half3(0.46, 0.56, 0.60), sky);
                half3 color = input.color * grain * (ambient + sun.color * (lambert * sun.shadowAttenuation * 0.65));
                if (_CausticStrength > 0.001)
                {
                    half focused = CausticIntensity(p, normalWS, sun.direction, _WaterLabCausticState);
                    color += focused * _CausticStrength * sun.shadowAttenuation * half3(0.59, 0.89, 0.79);
                }
                return half4(color, 1);
            }
            ENDHLSL
        }

        // 这些 URP 通道只需位置与法线。没有 Alpha Clip 或顶点位移，几何与颜色通道吻合。
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
