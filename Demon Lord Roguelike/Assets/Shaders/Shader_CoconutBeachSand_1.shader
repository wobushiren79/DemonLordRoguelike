Shader "Game/Scene/CoconutBeachSand"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("沙粒与风纹遮罩", 2D) = "gray" {}
        _DryShadow ("干沙暗纹", Color) = (0.9333,0.6902,0.4902,1)
        _DryLight ("干沙亮纹", Color) = (1,0.8549,0.6706,1)
        _WetColor ("潮湿沙面", Color) = (0.7569,0.5529,0.4392,1)
        _NightAmount ("月夜强度", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _DryShadow, _DryLight, _WetColor;
            float _NightAmount;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Sand"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SandVertex
            #pragma fragment SandFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 screenShadow : TEXCOORD4;
                #endif
            };

            Varyings SandVertex(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    output.screenShadow = GetShadowCoord(position);
                #endif
                return output;
            }

            half4 SandFragment(Varyings input) : SV_Target
            {
                half grain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).r;
                // 源模型以每块 7.7 米展开 UV，坐标随整块沙滩移动。
                float2 sandMeters = input.uv * 7.7;
                float tide = sandMeters.y + .52 + .20 * sin(sandMeters.x * .80) + .13 * sin(sandMeters.x * 1.73 + .35);
                half wet = smoothstep(6.65, 9.30, tide);
                half3 dryShadow = _DryShadow.rgb;
                half3 dryLight = _DryLight.rgb;
                half3 wetTint = _WetColor.rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    dryShadow = SRGBToLinear(dryShadow);
                    dryLight = SRGBToLinear(dryLight);
                    wetTint = SRGBToLinear(wetTint);
                #endif
                half3 sand = lerp(lerp(dryShadow, dryLight, grain), wetTint, wet);
                // 逐片元选择级联，避免面积很大的沙地三角形跨越两个阴影分区时出现接缝。
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = input.screenShadow;
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half3 normal = normalize(input.normalWS);
                half diffuse = saturate(dot(normal, sun.direction));
                half3 sunTint = sun.color / max(max(sun.color.r, max(sun.color.g, sun.color.b)), .001h);
                half3 light = half3(.39h,.43h,.48h) + (.74h * diffuse * sun.shadowAttenuation) * sunTint;
                half3 halfVector = SafeNormalize(sun.direction + GetWorldSpaceNormalizeViewDir(input.positionWS));
                half sheen = pow(saturate(dot(normal, halfVector)), 28.0h) * wet * .14h * sun.shadowAttenuation;
                half3 color = sand * light + sheen * sunTint;
                if (_NightAmount > 0.0)
                {
                    half3 dryMoon = lerp(half3(.069h, .060h, .087h), half3(.205h, .177h, .216h), grain);
                    half3 wetMoon = lerp(half3(.025h, .045h, .075h), half3(.066h, .098h, .145h), grain);
                    half moonlight = .65h + .42h * diffuse * sun.shadowAttenuation;
                    half3 nightSand = lerp(dryMoon, wetMoon, wet) * moonlight + sheen * half3(.23h, .32h, .48h);
                    color = lerp(color, nightSand, _NightAmount);
                }
                #if defined(UNITY_COLORSPACE_GAMMA)
                    color = LinearToSRGB(color);
                #endif
                return half4(MixFog(color, input.fog), 1);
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
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
