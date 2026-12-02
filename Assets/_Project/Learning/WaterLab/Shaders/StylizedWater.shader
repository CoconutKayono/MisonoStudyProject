Shader "WaterLab/Stylized Water"
{
    Properties
    {
        [Header(Water Color)]
        _ShallowColor("Shallow Water", Color) = (0.23, 0.79, 0.65, 1)
        _DeepColor("Deep Water", Color) = (0.016, 0.33, 0.46, 1)
        _DepthRange("Color Transition Depth (m)", Range(0.15, 6)) = 1.55
        _ShallowOpacity("Shallow Opacity", Range(0, 1)) = 0.15
        _DeepOpacity("Deep Opacity", Range(0, 1)) = 0.96

        [Header(Reflection and Refraction)]
        [Toggle(_WATER_OPTICS)] _WaterOptics("Enable Optics", Float) = 1
        [NoScaleOffset] _PoolReflection("Baked Environment (HDR)", Cube) = "" {}
        _ReflectionStrength("Reflection Strength", Range(0, 2)) = 0.72
        _ReflectionRoughness("Reflection Roughness", Range(0, 1)) = 0.28
        _RefractionPixels("Refraction Offset at 1080p", Range(0, 55)) = 26
        _Absorption("Color Absorption", Range(0, 3)) = 1.06

        [Header(Shore Foam)]
        _FoamColor("Foam Color", Color) = (0.84, 1.0, 0.95, 1)
        _FoamWidth("Foam Depth Band (m)", Range(0.01, 0.65)) = 0.29
        _FoamStrength("Foam Strength", Range(0, 1)) = 0.58

        [Header(Waves and Light)]
        _WaveHeight("Vertical Wave Strength", Range(0, 2)) = 0.76
        _WaveScale("Spatial Wave Frequency", Range(0.4, 2.5)) = 1.05
        _WaveSpeed("Wave Speed Multiplier", Range(0, 3)) = 1
        _MicroStrength("Micro Normal Strength", Range(0, 2)) = 0.59
        _SunGlint("Sun Glint", Range(0, 3)) = 0.48
        _Gloss("Glint Exponent", Range(18, 240)) = 146
        [Enum(Beauty,0,Depth,1,WorldNormal,2,Foam,3)] _DebugView("Learning View", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Name "Water Surface"
            Tags { "LightMode"="UniversalForward" }
            // 仅从水面上方观看。岸边普通不透明深度可遮住水，水不篡改相机深度。
            Cull Back
            ZTest LEqual
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile_local_fragment _ _WATER_OPTICS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WaterDepth.hlsl" // 场景信息获取 找到水下的不透明物体，恢复其世界坐标，提供水深信息。
            #include "WaterWaves.hlsl" // 基础水面形态 计算持续存在的波浪及微表面斜率。
            #include "WaterRipples.hlsl" // 交互水面形态 根据外部传入的波源，计算交互涟漪。
            #include "WaterShore.hlsl" //  岸边表现 根据水深和噪声计算泡沫遮罩。
            #if defined(_WATER_OPTICS)
                #include "WaterOptics.hlsl" // 水面光学表现 提供 Fresnel、环境反射和折射 UV 计算。
            #endif

            CBUFFER_START(UnityPerMaterial)
            float4 _ShallowColor, _DeepColor;
            float _DepthRange, _ShallowOpacity, _DeepOpacity;
            float _WaveHeight, _WaveScale, _WaveSpeed, _MicroStrength;
            float _SunGlint, _Gloss;
            float _ReflectionStrength, _ReflectionRoughness, _RefractionPixels, _Absorption;
            float4 _FoamColor;
            float _FoamWidth, _FoamStrength, _DebugView;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 shore : TEXCOORD1; // x 是按原始池底距离预烘焙的起伏权重。
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float shoreWeight : TEXCOORD1;
            };

            Varyings WaterVertex(Attributes input)
            {
                Varyings output;
                // 1.获取当前顶点的世界坐标。
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // 2.调用 BroadWaterWaves 获取基础波浪。
                WaterWave wave = BroadWaterWaves(output.positionWS.xz, _Time.y * _WaveSpeed, _WaveScale);
                
                // 临岸逐渐关掉大尺度位移，防止整条水线随峰值抖动。
                output.shoreWeight = input.shore.x;

                // 3.调用 WaterRippleWaves 获取交互波浪。
                WaterWave impulse = WaterRippleWaves(output.positionWS.xz, _Time.y);
                // 4.将两种波浪的高度合并，修改顶点位置。
                output.positionWS.y += (wave.height * _WaveHeight + impulse.height) * output.shoreWeight;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                float time = _Time.y * _WaveSpeed;
                float2 p = input.positionWS.xz;
                WaterWave wave = BroadWaterWaves(p, time, _WaveScale);
                WaterWave impulse = WaterRippleWaves(p, _Time.y);
                float2 slope = (wave.slope * _WaveHeight + impulse.slope) * input.shoreWeight;
                slope += WaterMicroSlope(p, time, _WaveScale) * _MicroStrength * lerp(0.35, 1.0, input.shoreWeight);
                // 水面是 y = f(x,z)，由两条切线叉乘得到朝上的法线 (-fx, 1, -fz)。
                float3 normalWS = normalize(float3(-slope.x, 1, -slope.y));

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 bedWS;
                bool hit = TryWaterBackground(uv, bedWS);
                // 世界空间 Y 差是垂直水深，用它做颜色过渡，避免倾斜镜头把浅滩误染成深水。
                float depth = hit ? max(0, input.positionWS.y - bedWS.y) : _DepthRange * 2.0;
                float deep = 1.0 - exp(-depth * (1.3 / max(_DepthRange, 0.01)));
                // 学习视图沿用同一组实际片元数据，可直接定位深度、法线及岸线异常。
                half foam = 0.0;
                if (_FoamStrength > 0.001)
                    foam = ShoreFoam(p, depth, time, _FoamWidth) * _FoamStrength * _FoamColor.a;
                if (_DebugView == 1) return half4(deep.xxx, 1);
                if (_DebugView == 2) return half4(normalWS * 0.5 + 0.5, 1);
                if (_DebugView == 3) return half4(foam.xxx, 1);
                half3 tint = lerp(_ShallowColor.rgb, _DeepColor.rgb, deep);
                half opacity = lerp(_ShallowOpacity, _DeepOpacity, deep) * smoothstep(0.0, 0.12, depth);

                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half diffuse = saturate(dot(normalWS, sun.direction));
                tint *= lerp(0.77, 1.14, diffuse * lerp(0.35, 1.0, sun.shadowAttenuation));

                // 宽柔光带和较窄的亮核叠加，浅水仍可透。高光作为额外反射能量加到预乘颜色。
                float nh = saturate(dot(normalWS, SafeNormalize(viewWS + sun.direction)));
                half specular = (0.06 * pow(nh, _Gloss * 0.38) + pow(nh, _Gloss)) * _SunGlint;
                half3 glint = specular * sun.color * sun.shadowAttenuation * smoothstep(0.01, 0.25, depth);
                half4 waterColor;
                #if defined(_WATER_OPTICS)
                    float2 bentUV = WaterRefractionUV(uv, input.positionWS, normalWS, depth, _RefractionPixels);
                    half3 background = SampleSceneColor(bentUV);
                    // 用视线下的等效路径长度估计透射。较浅处只略微滤色，深处逐渐由水色接管。
                    float path = hit ? min(length(bedWS - input.positionWS), 7.5) : 7.5;
                    half3 extinction = _Absorption * half3(1.14, 0.62, 0.46);
                    half3 transmittance = exp(-path * extinction);
                    half3 through = background * transmittance + tint * (1.0 - transmittance);
                    float fresnel = WaterFresnel(normalWS, viewWS);
                    // 轻微抬高正视反射以贴近动画美术。Fresnel 仍控制掠射角的增长。
                    half reflection = saturate((fresnel * 2.0 + 0.060) * _ReflectionStrength);
                    half3 reflected = WaterReflection(normalWS, viewWS, _ReflectionRoughness);
                    half composed = smoothstep(0.005, 0.10, depth);
                    waterColor = half4((lerp(through, reflected, reflection) + glint) * composed, composed);
                #else
                    // 关闭 Optics 可回看 M1，仅合成水色和高光。
                    waterColor = half4(tint * opacity + glint, opacity);
                #endif

                // 泡沫作为表层覆盖到已经预乘的水色上，薄岸线处也用正确的合成 Alpha。
                half3 foamColor = _FoamColor.rgb * lerp(0.65, 1.0, sun.shadowAttenuation);
                return lerp(waterColor, half4(foamColor, 1.0), foam);
            }
            ENDHLSL
        }
    }
}
