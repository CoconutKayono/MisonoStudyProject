Shader "RainLab/Rain Streak"
{
    Properties
    {
        [HDR] _Tint("Streak Tint", Color) = (0.75, 0.88, 1.03, 1)
        _Opacity("Streak Opacity", Range(0, 1)) = 0.64
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Name "Rain Streaks"
            Tags { "LightMode"="UniversalForward" }
            // 雨丝是空间里的窄带，按不透明物体深度遮挡。预乘输出可保留轻微亮核。
            Cull Off
            ZTest LEqual
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct RainDrop { float4 positionSeed; float4 velocityLayer; };
            StructuredBuffer<RainDrop> _RainDrops;
            float4 _RainShape; // 直径倍率、拖尾秒数、雾密度。
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            float _Opacity;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 look : TEXCOORD1;
            };

            Varyings Vertex(uint vertexID : SV_VertexID)
            {
                static const float2 corners[4] = {
                    float2(-1, 0), float2(1, 0), float2(-1, 1), float2(1, 1)
                };
                RainDrop drop = _RainDrops[vertexID / 4];
                float2 uv = corners[vertexID % 4];
                float3 head = drop.positionSeed.xyz;
                float random = drop.positionSeed.w;
                float layer = drop.velocityLayer.w;
                float3 toView = GetCameraPositionWS() - head;
                float distance = length(toView);
                float3 axis = normalize(drop.velocityLayer.xyz);
                float3 side = SafeNormalize(cross(axis, toView + float3(0.0001, 0, 0.0002)));
                float width = (0.010 + 0.009 * random) * _RainShape.x * (1.0 + layer * 0.15);
                // 远处至少保留亚像素宽度，同时按实际宽度补偿亮度，减少细线闪烁。
                float drawnWidth = max(width, distance * 0.0007);
                float streakLength = length(drop.velocityLayer.xyz) * _RainShape.y * lerp(0.52, 1.44, random);
                float3 positionWS = head - axis * (uv.y * streakLength) + side * (uv.x * drawnWidth);
                float nearFade = smoothstep(0.52, 2.8, distance);
                float farFade = 1.0 - smoothstep(26.0 + layer * 6.0, 52.0 + layer * 8.0, distance);
                float fogFade = exp(-distance * _RainShape.z * 0.30);
                float heightFade = layer >= 0.0 ? smoothstep(-0.65, 1.75, head.y) : 1.0;
                Varyings output;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = uv;
                output.look = float3(nearFade * farFade * fogFade * heightFade * width / drawnWidth,
                    random, max(0.0, layer));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // 横截面和尾端分别羽化，雨滴头部使用短而较亮的高光。
                float width = exp2(-5.8 * input.uv.x * input.uv.x);
                width *= 1.0 - smoothstep(0.71, 1.0, abs(input.uv.x));
                float taper = smoothstep(0.0, 0.13, input.uv.y) * (1.0 - input.uv.y) * (1.0 - 0.55 * input.uv.y);
                float brightness = lerp(0.32, 0.90, input.look.y) * rcp(1.0 + input.look.z * 0.25);
                half alpha = saturate(_Opacity * width * taper * brightness * input.look.x);
                return half4(_Tint.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
