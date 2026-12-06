Shader "Game/Scene/CoconutBeachCloud"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("云片颜色与透明度", 2D) = "white" {}
        _CloudStripScale ("云带宽度（原云片宽度的倍数）", Float) = 48
        _CloudSpeed ("横向风速（每秒移动的原云片宽度）", Float) = 0.017
        _CloudSpacing ("相邻云团间距（原云片宽度的倍数）", Float) = 6
        _NightAmount ("月夜强度", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float _CloudStripScale;
            float _CloudSpeed;
            float _CloudSpacing;
            float _NightAmount;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            float4 tangentOS : TANGENT;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS = TransformObjectToHClip(input.positionOS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            // 切线沿 UV 的 U 增长方向，翻转过的模型仍随正风速向世界 +X 漂移。
            float windDirection = sign(TransformObjectToWorldDir(input.tangentOS.xyz, false).x);
            float cloudOffset = _Time.y * _CloudSpeed * windDirection;
            output.uv = float2((input.uv.x - 0.5) * _CloudStripScale - cloudOffset, input.uv.y);
            return output;
        }

        half4 SampleVisibleCloud(float2 uv)
        {
            float spacing = max(_CloudSpacing, 1.01);
            float offset = (frac(uv.x / spacing + 0.5) - 0.5) * spacing;
            clip(0.5 - abs(offset));
            half4 cloud = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(offset + 0.5, uv.y));
            clip(cloud.a - 0.5h);
            return cloud;
        }
        ENDHLSL

        Pass
        {
            Name "Painted cumulus"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 cloud = SampleVisibleCloud(input.uv);
                if (_NightAmount > 0.0)
                {
                    half3 paint = cloud.rgb;
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        paint = SRGBToLinear(paint);
                    #endif
                    half relief = smoothstep(.40h, .94h, dot(paint, half3(.2126h, .7152h, .0722h)));
                    half3 moonCloud = lerp(half3(.011h, .021h, .052h), half3(.110h, .148h, .235h), relief);
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        moonCloud = LinearToSRGB(moonCloud);
                    #endif
                    cloud.rgb = lerp(cloud.rgb, moonCloud, _NightAmount);
                }
                return half4(cloud.rgb, 1.0h);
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
            #pragma fragment CloudDepthFragment
            half4 CloudDepthFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SampleVisibleCloud(input.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment CloudDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutput.hlsl"
            void CloudDepthNormalsFragment(Varyings input, out half4 normal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                    , out uint layers : SV_Target1
                #endif
            )
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SampleVisibleCloud(input.uv);
                normal = half4(PackGBufferNormal(NormalizeNormalPerPixel(input.normalWS)), 0);
                #ifdef _WRITE_RENDERING_LAYERS
                    layers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
