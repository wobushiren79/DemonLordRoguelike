Shader "Paper Theatre/Reflected Oil Light"
{
    Properties
    {
        [HDR] _BeamColor("反光罩内的烛光", Color) = (1, 0.65, 0.3, 1)
        _Opacity("薄雾亮度", Range(0, 0.4)) = 0.095
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ColorMask RGB
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BeamColor;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 axis = GetObjectToWorldMatrix()._m02_m12_m22;
                float3 centerWS = TransformObjectToWorld(float3(0, 0, input.positionOS.z));
                float3 lateral = cross(normalize(axis), GetWorldSpaceNormalizeViewDir(centerWS));
                lateral *= rsqrt(max(dot(lateral, lateral), 0.0001));
                float widthScale = length(GetObjectToWorldMatrix()._m00_m10_m20);
                float3 positionWS = centerWS + lateral * input.positionOS.x * widthScale;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half crossSection = abs(input.uv.x * 2.0h - 1.0h);
                half feather = 1.0h - smoothstep(0.03h, 1.0h, crossSection);
                half t = input.uv.y;
                half longitudinal = smoothstep(0.0h, 0.045h, t) * (1.0h - smoothstep(0.59h, 1.0h, t));
                half density = feather * longitudinal * lerp(1.0h, 0.42h, t);
                return half4(_BeamColor.rgb * (_Opacity * density), 0);
            }
            ENDHLSL
        }
    }
}
