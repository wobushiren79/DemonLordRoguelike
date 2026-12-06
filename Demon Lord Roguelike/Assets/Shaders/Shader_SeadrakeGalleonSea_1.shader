Shader "Game/Scene/SeadrakeGalleonSea"
{
    Properties
    {
        [Header(Water)]
        _DeepColor ("深海蓝", Color) = (0.0118, 0.2118, 0.4863, 1)
        _OceanColor ("透光海水色", Color) = (0.0157, 0.5373, 0.7922, 1)
        _CrestColor ("波面反光色", Color) = (0.6275, 0.8941, 0.9412, 1)
        _FoamColor ("浪尖高光色", Color) = (0.9412, 0.9843, 1, 1)
        _DistanceColor ("远海蓝", Color) = (0.1569, 0.4863, 0.6392, 1)
        _Clarity ("水下清晰距离（米）", Range(1, 20)) = 7.5
        _Refraction ("折射幅度", Range(0, 0.06)) = 0.024
        _Caustics ("水下焦散光强度", Range(0, 1)) = 0.52
        _SunlitClarity ("晴昼浅海透光", Range(0, 1)) = 0
        [Header(Waves)]
        [NoScaleOffset] _SkyReflection ("海面反射的天空", Cube) = "grey" {}
        _ReflectionTint ("倒影色调", Color) = (1, 1, 1, 1)
        _ReflectionExposure ("倒影曝光", Range(0, 2)) = 1
        _StormSwell ("远海风浪振幅（米）", Range(0, 1.15)) = 0
        _WaveScale ("波纹密度", Range(0.4, 2.5)) = 1
        _WaveSpeed ("水面流速", Range(0, 2)) = 0.65
        _Sparkle ("日光粼闪强度", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-30" }
        Pass
        {
            Name "Ocean"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _OceanColor, _CrestColor, _FoamColor, _DistanceColor;
                half4 _ReflectionTint;
                float _StormSwell, _ReflectionExposure;
                float _Clarity, _Refraction, _Caustics, _WaveScale, _WaveSpeed, _Sparkle;
                float _SunlitClarity;
            CBUFFER_END

            #include "Assets/Shaders/Include/SeadrakeWater.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float stormAmplitude : TEXCOORD1;
            };

            Varyings OceanVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.stormAmplitude = _StormSwell * input.color.r;
                UNITY_BRANCH
                if (_StormSwell > 0.0)
                    output.positionWS.y += output.stormAmplitude * StormSwell(output.positionWS.xz, _Time.y * _WaveSpeed).x;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }


            half4 OceanFragment(Varyings input) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float3 normal = SeaWaveNormal(input.positionWS.xz, t);
                float gap;
                half3 water = ShadeSeadrakeWater(input.positionWS, input.positionCS, normal, t, 1.0, input.stormAmplitude, gap);
                float eye = -TransformWorldToView(input.positionWS).z;
                float fog = ComputeFogFactorZ0ToFar(max(eye - _ProjectionParams.y, 0.0));
                return half4(MixFog(water, fog), 1);
            }
            ENDHLSL
        }
    }
}
