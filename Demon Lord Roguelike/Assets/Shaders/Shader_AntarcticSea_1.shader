Shader "Game/AntarcticIceFloe/Sea"
{
    Properties
    {
        [NoScaleOffset] _WaveTex ("海面水平波纹", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Polar sea"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Assets/FrameWork/Shader/Common/Noise.hlsl"

            TEXTURE2D(_WaveTex); SAMPLER(sampler_WaveTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 wave = SAMPLE_TEXTURE2D(_WaveTex, sampler_WaveTex, input.uv).rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    wave = SRGBToLinear(wave);
                #endif

                // Blender 原 UV 为 (X/12, Y/2)，从 UV 还原后，倒影随整个模型移动。
                float2 p = input.uv * float2(12.0, 2.0);
                float2 noiseCoord = p * float2(0.76, 7.0) * 1.6;
                float coarse = ValueNoise2D(noiseCoord);
                float medium = ValueNoise2D(noiseCoord * 2.0);
                float fine = ValueNoise2D(noiseCoord * 4.0);
                float crests = lerp((coarse + 0.5 * medium) / 1.5, (coarse + 0.5 * medium + 0.25 * fine) / 1.75, 0.8);
                float band = saturate(1.0 - 0.28 * abs(p.x + 0.43 * p.y - 2.49));
                half3 water = wave + float3(0.003, 0.071, 0.052) * band * saturate((crests - 0.53) / 0.17);

                half3 normalWS = normalize(input.normalWS);
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // 源场景使用恒定的极夜 World 色照亮开阔海面，在线性空间混入海水反光。
                const half3 skyReflection = half3(0.028, 0.063, 0.12);
                half3 ambient = max(SampleSH(normalWS), 0.0);
                Light sun = GetMainLight();
                half3 sunlight = sun.color;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    ambient = SRGBToLinear(ambient);
                    sunlight = SRGBToLinear(sunlight);
                #endif
                float fresnel = 0.0204 + 0.9796 * pow(1.0 - saturate(dot(viewWS, normalWS)), 5);
                half3 diffuse = float3(0.006, 0.024, 0.058) * (ambient + sunlight * saturate(dot(normalWS, sun.direction)));
                half3 result = lerp(water, lerp(diffuse, skyReflection, fresnel), 0.08);
                #if defined(UNITY_COLORSPACE_GAMMA)
                    result = LinearToSRGB(result);
                #endif
                return half4(result, 1);
            }
            ENDHLSL
        }
    }
}
