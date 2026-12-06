Shader "Game/AntarcticIceFloe/AuroraSky"
{
    Properties
    {
        [NoScaleOffset] _CurtainTex ("南极光幕", 2D) = "black" {}
        [NoScaleOffset] _StarsTex ("静止星空", 2D) = "black" {}
        _AltitudeOffset ("天空仰角偏移（度）", Range(-30, 30)) = -2
        _VerticalScale ("天空纵向比例", Range(0.35, 2)) = 1
        _CycleSeconds ("流动周期（秒）", Range(1, 120)) = 20
        _FixedPhase ("预览相位（-1 自动，0–1 一圈）", Range(-1, 1)) = -1
        _Exposure ("曝光", Range(0, 4)) = 1
        _RotateX ("绕 X 轴旋转", Float) = 0
        _RotateY ("绕 Y 轴旋转", Float) = 0
        _RotateZ ("绕 Z 轴旋转", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Southern sky"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_CurtainTex); SAMPLER(sampler_CurtainTex);
            TEXTURE2D(_StarsTex); SAMPLER(sampler_StarsTex);
            CBUFFER_START(UnityPerMaterial)
                float _AltitudeOffset, _VerticalScale, _CycleSeconds, _FixedPhase;
                float _Exposure, _RotateX, _RotateY, _RotateZ;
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
                float altitudeSlope : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                // 与 WorldHandler 配置的项目天空盒保持相同的 X、Y、Z 旋转顺序。
                float3 s, c;
                sincos(radians(float3(_RotateX, _RotateY, _RotateZ)), s, c);
                float3 d = input.positionOS;
                d.yz = float2(c.x * d.y - s.x * d.z, s.x * d.y + c.x * d.z);
                d.xz = float2(c.y * d.x + s.y * d.z, -s.y * d.x + c.y * d.z);
                d.xy = float2(c.z * d.x - s.z * d.y, s.z * d.x + c.z * d.y);
                output.direction = d;
                output.altitudeSlope = tan(radians(_AltitudeOffset));
                return output;
            }

            float2 GetPolarSkyUV(float3 ray, float altitudeSlope)
            {
                // 四个水平象限对称衔接，侧面及背面也有连续的天空，不穿过透视投影的零点。
                float forward = max(abs(ray.x), abs(ray.z));
                float right = ray.x * ray.z / max(forward, 1e-5);
                float up = (ray.y - length(ray.xz) * altitudeSlope) / max(_VerticalScale, 0.01);

                // 原 Blender 相机俯角 12.4025°，垂直 FOV 43°，横纵比 16:9。
                const float pitch = 0.21646507;
                const float halfFov = 0.37524579;
                float depth = max(0.05, forward * cos(pitch) - up * sin(pitch));
                float2 projected = float2(right * (9.0 / 16.0), up * cos(pitch) + forward * sin(pitch));
                projected *= 0.5 / (depth * tan(halfFov));
                float u = projected.x + 0.5;
                u = 1.0 - abs(frac(u * 0.5) * 2.0 - 1.0);
                // 天幕贴图截取原画的 y=-245..450，原画高度为 941 像素。
                float v = 1.0 - ((0.5 - projected.y) * 941.0 + 245.0) / 695.0;
                return float2(u, saturate(v));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetPolarSkyUV(normalize(input.direction), input.altitudeSlope);
                float cycle = _FixedPhase < 0.0 ? _Time.y / max(_CycleSeconds, 0.01) : _FixedPhase;
                float phase = TWO_PI * frac(cycle);
                float bend = sin(uv.x * 11.0 + phase);
                float fold = sin(uv.x * 24.0 - phase + 0.65 * bend);
                float2 shift = float2(0.0085, 0.015) * bend + float2(0.0024, 0.005) * fold;
                half3 curtain = SAMPLE_TEXTURE2D(_CurtainTex, sampler_CurtainTex, saturate(uv + shift)).rgb;
                half3 stars = SAMPLE_TEXTURE2D(_StarsTex, sampler_StarsTex, uv).rgb;

                // 发光按 Blender 的线性颜色相加，星底始终取静止 UV。
                #if defined(UNITY_COLORSPACE_GAMMA)
                    half3 color = LinearToSRGB((SRGBToLinear(curtain) + SRGBToLinear(stars)) * _Exposure);
                #else
                    half3 color = (curtain + stars) * _Exposure;
                #endif
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
