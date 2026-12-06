Shader "Game/Scene/HolyWarClouds"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("天空与地形共用图集", 2D) = "white" {}
        [MainColor] _BaseColor ("天空底色", Color) = (1, 1, 1, 1)
        _CloudSpeed ("云层横移速度（每秒原云带宽度）", Range(-0.05, 0.05)) = 0.006
        _PreviewTime ("固定预览秒数（负数跟随场景时间）", Float) = -1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="Unlit" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _CloudSpeed;
            float _PreviewTime;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half fogFactor : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS = TransformObjectToHClip(input.positionOS);
            output.uv = input.uv;
            output.fogFactor = ComputeFogFactor(output.positionCS.z);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return output;
        }

        half3 SampleOvercast(float2 uv)
        {
            half3 still = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
            // 地平线和另一 UV 区域的低雾保持原画；过渡只叠色，不拉伸纹理。
            float cloudWeight = smoothstep(0.790, 0.855, uv.y);
            if (cloudWeight <= 0.0)
                return still;

            // 云画在 2048×1024 图集中的横向范围，固定 V，避开其他图块与边缘填充。
            const float uMin = 7.0 / 2048.0;
            const float uWidth = (2040.0 - 7.0) / 2048.0;
            const float overlap = 0.09;
            const float period = 1.0 - overlap;
            float seconds = _PreviewTime >= 0.0 ? _PreviewTime : _Time.y;
            float localU = (uv.x - uMin) / uWidth;
            float phase = frac((localU - seconds * _CloudSpeed) / period) * period;
            float2 cloudUV = float2(uMin + phase * uWidth, uv.y);
            half3 traveling = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, cloudUV).rgb;
            if (phase < overlap)
            {
                cloudUV.x += period * uWidth;
                half3 tail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, cloudUV).rgb;
                traveling = lerp(tail, traveling, smoothstep(0.0, overlap, phase));
            }
            return lerp(still, traveling, cloudWeight);
        }
        ENDHLSL

        Pass
        {
            Name "Overcast"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 rgb = SampleOvercast(input.uv) * _BaseColor.rgb;
                return half4(MixFog(rgb, input.fogFactor), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half4 Depth(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment DepthNormals
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutput.hlsl"
            void DepthNormals(Varyings input, out half4 normal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                    , out uint layers : SV_Target1
                #endif
            )
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                normal = half4(PackGBufferNormal(NormalizeNormalPerPixel(input.normalWS)), 0);
                #ifdef _WRITE_RENDERING_LAYERS
                    layers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}

