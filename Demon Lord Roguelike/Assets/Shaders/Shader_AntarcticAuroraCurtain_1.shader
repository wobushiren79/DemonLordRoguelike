Shader "Game/AntarcticIceFloe/Aurora"
{
    Properties
    {
        [NoScaleOffset] _CurtainTex ("极光光幕", 2D) = "black" {}
        [NoScaleOffset] _StarsTex ("静止星空", 2D) = "black" {}
        _CycleSeconds ("流动周期（秒）", Range(1, 120)) = 20
        _FixedPhase ("预览相位（-1 自动，0–1 一圈）", Range(-1, 1)) = -1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+30" }
        Pass
        {
            Name "Aurora curtain"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_CurtainTex); SAMPLER(sampler_CurtainTex);
            TEXTURE2D(_StarsTex); SAMPLER(sampler_StarsTex);
            CBUFFER_START(UnityPerMaterial)
                float _CycleSeconds, _FixedPhase;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float cycle = _FixedPhase < 0.0 ? _Time.y / max(_CycleSeconds, 0.01) : _FixedPhase;
                float phase = TWO_PI * frac(cycle);
                // 原模型的两组褶皱逆向传播，第二组受第一组弯曲调制。
                float bend = sin(input.uv.x * 11.0 + phase);
                float fold = sin(input.uv.x * 24.0 - phase + 0.65 * bend);
                float2 shift = float2(0.0085, 0.015) * bend + float2(0.0024, 0.005) * fold;
                half3 curtain = SAMPLE_TEXTURE2D(_CurtainTex, sampler_CurtainTex, input.uv + shift).rgb;
                half3 stars = SAMPLE_TEXTURE2D(_StarsTex, sampler_StarsTex, input.uv).rgb;

                // Blender 的发光相加在线性空间执行，Gamma 项目需要显式转换。
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return half4(LinearToSRGB(SRGBToLinear(curtain) + SRGBToLinear(stars)), 1);
                #else
                    return half4(curtain + stars, 1);
                #endif
            }
            ENDHLSL
        }
    }
}
