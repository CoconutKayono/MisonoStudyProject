Shader "GrassLab/Haze Ground"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Haze Ground"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 n : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 color : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // 远山轮廓与草坪边缘共用地形高度，靠深度雾逐层退入天空。
                half3 n = normalize(TransformObjectToWorldNormal(input.n));
                half3 lightDir = GetMainLight().direction;
                output.color = input.color.rgb * (0.63 + 0.34 * abs(dot(n, lightDir)));
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target { return half4(MixFog(input.color, input.fog), 1); }
            ENDHLSL
        }
    }
}
