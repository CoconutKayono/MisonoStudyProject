Shader "GrassLab/Ridged Blades"
{
    Properties
    {
        _RootColor("Root Tint", Color) = (0.14, 0.27, 0.062, 1)
        _TipColor("Tip Tint", Color) = (0.71, 0.80, 0.36, 1)
        _TallTint("Tall Grass Tint", Color) = (0.60, 0.73, 0.35, 1)
        _Transmission("Backlit Transmission", Range(0, 1.5)) = 0.76
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+4" "RenderType"="Opaque" }
        Pass
        {
            Name "Grass Forward"
            Tags { "LightMode"="UniversalForward" }
            // 轮廓来自真实三角形。草叶需双面可见，因此关闭裁剪，保留正常的不透明深度写入。
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GrassBlade.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _RootColor, _TipColor, _TallTint;
            float _Transmission;
            CBUFFER_END
            #include "GrassLighting.hlsl"
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 look : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vertex(BladeVertex input)
            {
                DeformedBlade blade = DeformBlade(input);
                Varyings output;
                output.positionWS = blade.position;
                output.positionCS = TransformWorldToHClip(blade.position);
                output.normalWS = blade.normal;
                output.look = blade.look;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 color = ShadeGrass(input.positionWS, input.normalWS, input.look, IS_FRONT_VFACE(face, true, false));
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Grass Depth"
            Tags { "LightMode"="DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassDepthVertex
            #pragma fragment GrassDepthFragment
            #include "GrassDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Grass Normals"
            Tags { "LightMode"="DepthNormals" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassDepthVertex
            #pragma fragment GrassNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "GrassDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Grass Shadow Caster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex GrassShadowVertex
            #pragma fragment GrassDepthFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "GrassDepth.hlsl"
            ENDHLSL
        }
    }
}
