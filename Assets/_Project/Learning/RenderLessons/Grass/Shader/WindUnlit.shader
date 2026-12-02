
Shader "Study/Grass/WindUnlit"
{
    Properties
    {
        _BottomColor("Root Color", Color) =
            (0.07, 0.28, 0.10, 1)

        _TopColor("Tip Color", Color) =
            (0.49, 0.83, 0.23, 1)

        _WindAmplitude("Wind Amplitude", Range(0, 0.6)) = 0.15
        _WindFrequency("Wind Frequency", Range(0, 10)) = 2
        _WaveNumber("Wave Number", Range(0, 6)) = 1.5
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
            Name "GrassUnlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Off
            ZWrite On

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BottomColor;
                float4 _TopColor;
                float _WindAmplitude;
                float _WindFrequency;
                float _WaveNumber;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                float3 positionOS = IN.positionOS;

                // Wind direction in the XZ plane
                float2 windDir = normalize(float2(1.0, 0.35));

                // Phase varies with time and position
                float phase =
                    _WindFrequency * _Time.y
                    - _WaveNumber * dot(positionOS.xz, windDir);

                // Root stays fixed, tip moves the most
                float heightWeight = IN.uv.y * IN.uv.y;

                // Periodic displacement
                float offset = _WindAmplitude
                               * heightWeight
                               * sin(phase);

                positionOS.xz += windDir * offset;

                OUT.positionHCS =
                    TransformObjectToHClip(positionOS);

                OUT.uv = IN.uv;

                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 color = lerp(
                    _BottomColor.rgb,
                    _TopColor.rgb,
                    saturate(IN.uv.y)
                );

                return half4(color, 1.0);
            }

            ENDHLSL
        }
    }
}
