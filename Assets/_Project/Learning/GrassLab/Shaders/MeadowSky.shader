Shader "GrassLab/Meadow Sky"
{
    Properties
    {
        _Horizon("Horizon", Color) = (0.72, 0.84, 0.90, 1)
        _Zenith("Zenith", Color) = (0.30, 0.60, 0.78, 1)
        _Cloud("Cloud", Color) = (0.91, 0.93, 0.86, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Horizon, _Zenith, _Cloud;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.x, p.y, p.x) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(c), Hash(c + float2(1,0)), f.x),
                    lerp(Hash(c + float2(0,1)), Hash(c + 1.0), f.x), f.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, smoothstep(-0.035, 0.78, ray.y));
                // 投影到一层高空平面，再用不同尺度的噪声形成条带和柔边。
                float2 p = ray.xz / max(0.19, ray.y + 0.14) * float2(0.54, 1.26) + float2(8.4, 29.7);
                float area = Noise(p + float2(Noise(p * 0.71), Noise(p * 0.65 + 13.0)) * 0.78);
                float billows = area * 0.62 + Noise(p * 2.25 + 8.1) * 0.26 + Noise(p * 4.2) * 0.12;
                float opacity = smoothstep(0.48, 0.68, billows) * smoothstep(-0.02, 0.14, ray.y);
                half cloudLight = lerp(0.79, 1.04, smoothstep(0.48, 0.78, billows));
                return half4(lerp(sky, _Cloud.rgb * cloudLight, opacity * 0.83), 1);
            }
            ENDHLSL
        }
    }
}
