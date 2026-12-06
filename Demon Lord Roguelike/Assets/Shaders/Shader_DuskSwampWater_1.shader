Shader "Game/Scene/DuskSwampWater"
{
    Properties
    {
        _DeepColor ("泥炭水色", Color) = (0.235,0.221,0.149,1)
        _SiltColor ("悬浮泥沙", Color) = (0.390,0.345,0.209,1)
        _GlintColor ("夕照碎光", Color) = (0.90,0.65,0.34,1)
        _ReflectionStrength ("水面倒影强度", Range(0,1)) = 0.80
        _MotionStrength ("水波幅度", Range(0,2)) = 1
        _WaveSpeed ("水波速度", Range(0,2)) = 0.8
        [HideInInspector][NoScaleOffset] _WaterPlanarReflectionTex ("镜像相机渲染目标", 2D) = "black" {}
        [HideInInspector] _WaterPlanarReflectionActive ("镜像就绪", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _SiltColor;
            half4 _GlintColor;
            float _ReflectionStrength;
            float _MotionStrength;
            float _WaveSpeed;
            float _WaterPlanarReflectionActive;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Peat water"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WaterVertex
            #pragma fragment WaterFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/FrameWork/Shader/Common/Noise.hlsl"

            TEXTURE2D(_WaterPlanarReflectionTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            Varyings WaterVertex(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            // 一簇短环在本格内扩展消退；相邻格错开起始时间，远处用像素足迹抑制闪烁。
            float2 RingSlope(float2 p, float time)
            {
                float2 cell = p / 4.6;
                float seed = Hash21(floor(cell));
                float2 centre = 0.38 + float2(seed, frac(seed * 37.4)) * 0.24;
                float2 delta = frac(cell) - centre;
                float radius = length(delta);
                float age = frac(time * (0.080 + 0.035 * seed) + seed * 17.0);
                float travel = age * 0.31 - radius;
                float envelope = smoothstep(-0.020, 0.002, travel) * (1.0 - smoothstep(0.012, 0.080, travel));
                float amplitude = envelope * sin(travel * 188.5) * smoothstep(0.10, 0.26, age) * (1.0 - smoothstep(0.56, 0.96, age));
                float visibility = (1.0 - smoothstep(0.005, 0.022, fwidth(radius))) * smoothstep(0.10, 0.65, seed);
                return delta / max(radius, 0.001) * (amplitude * visibility);
            }

            // 风纹低起伏，细波只在局部水流汇合处出现，由世界空间的风向和流速决定。
            float2 SurfaceSlope(float2 p, float time, float drift, float2 ring, out float flecks)
            {
                float bend = drift * 5.3 + sin(dot(p, float2(0.58,0.47))) * 0.65;
                float broadPhase = dot(p, float2(0.76,4.5)) + bend - time * 0.72;
                float crossPhase = dot(p, float2(-2.9,11.3)) - 1.4 * bend + sin(broadPhase) * 0.72 + time * 1.25;
                float patch = ValueNoise2D(p * float2(1.6,2.1) + float2(0.04,-0.06) * time);
                float capPhase = dot(p, float2(3.6,25.5)) + 3.7 * sin(crossPhase * 0.32) + patch * 6.1 - time * 2.9;
                float capFilter = 1.0 - smoothstep(0.50,2.2,fwidth(capPhase));
                float crossing = cos(crossPhase) * (1.0 - smoothstep(0.55,2.5,fwidth(crossPhase)));
                float capillary = cos(capPhase) * capFilter;
                float2 slope = float2(0.009,0.039) * cos(broadPhase)
                             + float2(-0.011,0.041) * crossing
                             + float2(0.008,0.045) * capillary * patch;
                flecks = smoothstep(0.66,0.97,capillary) * smoothstep(0.35,0.83,patch) * smoothstep(-0.35,0.75,crossing);
                return (slope + ring * 0.105) * _MotionStrength;
            }

            half4 WaterFragment(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float time = _Time.y * _WaveSpeed;
                float drift = ValueNoise2D(p * float2(0.42,0.63) + float2(time * 0.018,0));
                float2 eddy = p * float2(0.40,0.55) + float2(drift, -drift) * 1.4;
                float silt = 0.60 * ValueNoise2D(eddy + float2(11.2,4.1))
                           + 0.27 * ValueNoise2D(eddy * 2.43 + 27.4)
                           + 0.13 * ValueNoise2D(eddy * 5.14 + 13.7);
                half3 darkPeat = _DeepColor.rgb * half3(0.80h,0.92h,0.93h);
                half3 paleSilt = _SiltColor.rgb * half3(1.17h,1.20h,1.16h);
                half3 peat = lerp(darkPeat, paleSilt, smoothstep(0.24,0.74,silt));
                peat *= lerp(half3(1,1,1), half3(0.84h,1.06h,1.05h), smoothstep(0.36,0.72,drift));

                float2 ring = RingSlope(p, time);
                float flecks;
                float2 slope = SurfaceSlope(p, time, drift, ring, flecks);
                float3 normal = normalize(float3(-slope.x, 1.0, -slope.y));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                peat *= lerp(0.77h, 1.0h, sun.shadowAttenuation);
                half3 water = peat;

                UNITY_BRANCH
                if (_WaterPlanarReflectionActive > 0.5)
                {
                    // 框架用反射后的 forward/up 重建镜像相机，摄像机向右轴相反，采样须翻转 X。
                    float2 uv = input.screenPos.xy / input.screenPos.w;
                    uv.x = 1.0 - uv.x;
                    float2 tilt = TransformWorldToViewDir(float3(normal.x, 0, normal.z), false).xy;
                    uv += float2(-tilt.x, tilt.y) * float2(0.10, 0.22);
                    half3 mirror = SAMPLE_TEXTURE2D(_WaterPlanarReflectionTex, sampler_LinearClamp, saturate(uv)).rgb;
                    float grazing = 1.0 - saturate(dot(view, normal));
                    float fresnel = 0.22 + 0.74 * grazing * grazing;
                    water = lerp(peat, mirror, _ReflectionStrength * fresnel);
                }

                // 高光取真实太阳、视线与扰动法线的半角方向；雾、影和主光颜色均跟随当前场景。
                float3 halfDir = SafeNormalize(view + sun.direction);
                float specular = pow(saturate(dot(normal, halfDir)), 360.0) * smoothstep(0.0, 0.18, sun.direction.y);
                // 只有迎光的短波脊集中闪亮；其他水域由天光描出很淡的水纹与散开的涟漪。
                float silveryEdges = flecks * 0.065 + dot(ring, float2(0.30,0.95)) * 0.044;
                water += half3(0.82h,0.86h,0.67h) * (silveryEdges * _MotionStrength * (0.55 + 0.45 * sun.shadowAttenuation));
                half3 sparkle = _GlintColor.rgb * sun.color * (specular * sun.shadowAttenuation * (0.035 + 0.52 * flecks));
                float eyeDepth = -TransformWorldToView(input.positionWS).z;
                float fog = ComputeFogFactorZ0ToFar(max(0.0, eyeDepth - _ProjectionParams.y));
                return half4(MixFog(water + sparkle, fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            float4 DepthVertex(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 DepthFragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment NormalFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            float4 DepthVertex(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 NormalFragment() : SV_Target
            {
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(float3(0,1,0)) * 0.5 + 0.5;
                    return half4(PackFloat2To888(oct), 0);
                #else
                    return half4(0,1,0,0);
                #endif
            }
            ENDHLSL
        }
    }
}
