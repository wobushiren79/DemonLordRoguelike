Shader "Game/Scene/DuskSwampSky"
{
    Properties
    {
        _RotateX ("绕 X 轴旋转", Float) = 0
        _RotateY ("绕 Y 轴旋转", Float) = 0
        _RotateZ ("绕 Z 轴旋转", Float) = 0
        _SunAzimuth ("夕阳方位（正 Z 向右，度）", Range(-180,180)) = 6
        _SunElevation ("夕阳仰角（度）", Range(0,45)) = 6.5
        _HazeColor ("天际薄雾", Color) = (0.56,0.60,0.55,1)
        _ZenithColor ("高空灰青", Color) = (0.34,0.47,0.49,1)
        _AfterglowColor ("晚霞琥珀色", Color) = (1.00,0.73,0.43,1)
        _CloudColor ("碎云暗部", Color) = (0.41,0.45,0.41,1)
        _CloudCover ("碎云量", Range(0,1)) = 0.48
        _Exposure ("天空曝光倍率", Range(0,3)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            Name "Peatland dusk sky"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Assets/FrameWork/Shader/Common/Noise.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HazeColor, _ZenithColor, _AfterglowColor, _CloudColor;
                float _RotateX, _RotateY, _RotateZ, _SunAzimuth, _SunElevation;
                half _CloudCover, _Exposure;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                float3 sunDir : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                float3 s, c;
                sincos(radians(float3(_RotateX, _RotateY, _RotateZ)), s, c);
                float3 d = input.positionOS;
                d.yz = float2(c.x * d.y - s.x * d.z, s.x * d.y + c.x * d.z);
                d.xz = float2(c.y * d.x + s.y * d.z, -s.y * d.x + c.y * d.z);
                d.xy = float2(c.z * d.x - s.z * d.y, s.z * d.x + c.z * d.y);
                output.direction = d;
                float2 sunSin, sunCos;
                sincos(radians(float2(_SunAzimuth, _SunElevation)), sunSin, sunCos);
                output.sunDir = float3(sunSin.x * sunCos.y, sunSin.y, sunCos.x * sunCos.y);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 ray = normalize(input.direction);
                float3 delta = ray - input.sunDir;
                float distanceSquared = dot(delta, delta);
                half horizonGlow = exp2(-distanceSquared * 2.8);
                half hotHalo = exp2(-distanceSquared * 47.0);

                // 低空朝日光方向呈琥珀色，仰角越大越接近青灰天顶。
                half3 horizon = lerp(_HazeColor.rgb, _AfterglowColor.rgb, horizonGlow * 0.94h);
                half3 sky = lerp(horizon, _ZenithColor.rgb, smoothstep(0.08, 0.82, ray.y));
                half3 lightColor = lerp(_AfterglowColor.rgb, half3(1,1,1), 0.55h);
                sky = lerp(sky, lightColor, hotHalo * 0.78h);

                // 连续的球方向投影产生沿天际压扁的云条，镜像相机和主相机共用同一方向场。
                float2 dome = ray.xz / (0.27 + max(0.0, ray.y));
                float2 p = float2(dot(dome, float2(0.91,0.42)) * 2.1,
                                  dot(dome, float2(-0.42,0.91)) * 3.1);
                float cloudField = Fbm2D(p + float2(2.3,7.8), 3);
                half threshold = lerp(0.76h, 0.40h, _CloudCover);
                half cloud = smoothstep(threshold - 0.06h, threshold + 0.10h, cloudField);
                cloud *= saturate(_CloudCover * 2.0h) * smoothstep(-0.015,0.06,ray.y);
                half core = smoothstep(threshold + 0.015h, threshold + 0.17h, cloudField);
                half3 edge = lerp(_HazeColor.rgb, _AfterglowColor.rgb, horizonGlow);
                half3 shaded = lerp(_CloudColor.rgb, _HazeColor.rgb, horizonGlow * 0.30h);
                sky = lerp(sky, lerp(edge, shaded, core), cloud * 0.80h);

                float radius = length(delta);
                float aa = max(0.00045, fwidth(radius));
                half disk = 1.0 - smoothstep(0.0105-aa, 0.0105+aa, radius);
                sky = lerp(sky, lerp(lightColor, half3(1,1,1), 0.66h), disk * (1.0h - 0.70h * cloud));
                // 材质 Color 属性由 Unity 转为项目色彩空间，曝光始终按线性能量调整。
                #if defined(UNITY_COLORSPACE_GAMMA)
                    sky = LinearToSRGB(SRGBToLinear(sky) * _Exposure);
                #else
                    sky *= _Exposure;
                #endif
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
