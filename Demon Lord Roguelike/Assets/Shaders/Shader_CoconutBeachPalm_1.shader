Shader "Game/Scene/CoconutBeachPalm"
{
    Properties
    {
        [MainColor] _BaseColor ("植物表面颜色", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BeachPalette ("叶片与地被色板", 2D) = "white" {}
        _Smoothness ("表面光滑度", Range(0, 1)) = 0.11
        [Toggle(_BEACH_TREE)] _UseBeachTree ("整棵椰树使用顶点底色与部位", Float) = 0
        [NoScaleOffset] _BeachBarkMap ("树皮纹理", 2D) = "white" {}
        _BarkSmoothness ("树皮光滑度", Range(0, 1)) = 0.18
        [Header(Wind)]
        [Enum(Palm,0,Grass,1,Groundcover,2)] _WindAnchorMode ("风摆锚点（椰树冠心 / 草根高度 / 地被株心）", Float) = 0
        _WindAmplitude ("叶尖摆幅（米）", Range(0, 0.35)) = 0.15
        _WindSpeed ("海风速度倍率", Range(0, 3)) = 1
        _FlexLength ("达到最大摆幅的生长距离（米）", Range(0.10, 3.0)) = 1.8
    }
    SubShader
    {
        // 每棵树以原树冠为枢轴，独立草簇和地被以各自的局部原点为枢轴。
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Smoothness;
            half _BarkSmoothness;
            float _WindAmplitude;
            float _WindSpeed;
            float _FlexLength;
            float _WindAnchorMode;
        CBUFFER_END

        void BendVegetation(inout float3 positionOS, inout float3 normalOS, float treePart)
        {
            #if defined(_BEACH_TREE)
                // 烘焙网格用 0 表示叶面，1 表示树皮和果序，2 表示椰果。
                if (treePart > 0.5)
                    return;
            #endif
            float3 pivotWS = GetAbsolutePositionWS(TransformObjectToWorld(float3(0, 0, 0)));
            float3 offsetWS = TransformObjectToWorldDir(positionOS, false);
            bool lowPlant = _WindAnchorMode > 0.5;
            bool grass = lowPlant && _WindAnchorMode < 1.5;
            // 草簇中的茎根分别落在同一地面。椰叶和贴地莲座叶分别从树冠和株心向外延伸。
            float radius = length(offsetWS);
            float growth = grass ? offsetWS.y : radius;
            float3 growthDirection = grass ? float3(0, 1, 0) : offsetWS / max(radius, 0.001);
            float rootWidth = lowPlant ? 0.025 : 0.09;
            float span = max(_FlexLength - rootWidth, 0.01);
            float u = saturate((growth - rootWidth) / span);
            float weight = u * u * (3.0 - 2.0 * u);

            float time = _Time.y * _WindSpeed;
            float phase = dot(pivotWS.xz, float2(0.67, 0.39));
            float gust = 0.72 + 0.28 * sin(time * 0.53 + phase * 0.8);
            // 矮小植物的涟波波长较短，同簇不同方向的叶尖也有少量相位差。
            float3 rippleDirection = float3(1.08, 0.41, 0.68) * (lowPlant ? 3.2 : 1.0);
            float ripplePhase = time * 2.57 + phase * 1.31 - dot(offsetWS, rippleDirection);
            float ripple, rippleSlope;
            sincos(ripplePhase, ripple, rippleSlope);
            float wind = 0.72 * sin(time * 1.47 + phase) + 0.28 * ripple;
            float3 drift = _WindAmplitude * gust * float3(0.90, 0.25 * cos(time * 0.84 + phase), 0.34);
            positionOS += TransformWorldToObjectDir(drift * weight * wind, false);

            // 按同一位移场的偏导数变换法线，叶面受光及投影偏移随弯曲变化。
            float3 weightSlope = (6.0 * u * (1.0 - u) / span) * growthDirection;
            float3 gradient = weightSlope * wind - weight * 0.28 * rippleSlope * rippleDirection;
            float3 normalWS = TransformObjectToWorldNormal(normalOS, false);
            normalWS -= gradient * (dot(drift, normalWS) / max(0.1, 1.0 + dot(drift, gradient)));
            normalOS = TransformWorldToObjectNormal(normalWS, false);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PalmForwardVertex
            #pragma fragment PalmForwardFragment
            #pragma shader_feature_local _BEACH_TREE
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // 沿用沙滩植物原材质的双面 URP Lit 漫反射、探针、雾以及关闭的高光和环境反射。
            #define _SPECULARHIGHLIGHTS_OFF 1
            #define _ENVIRONMENTREFLECTIONS_OFF 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
            static const float4 _BaseMap_ST = float4(1, 1, 0, 0);
            static const half _Surface = 0;
            TEXTURE2D(_BeachPalette);
            SAMPLER(sampler_BeachPalette);
            #if defined(_BEACH_TREE)
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BeachBarkMap);
            SAMPLER(sampler_BeachBarkMap);
            #endif
            void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData surfaceData)
            {
                surfaceData = (SurfaceData)0;
                #if defined(_BEACH_TREE)
                    surfaceData.albedo = _BaseColor.rgb;
                #else
                    surfaceData.albedo = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BeachPalette, sampler_BeachPalette, uv).rgb;
                #endif
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;
            }
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            Varyings PalmForwardVertex(Attributes input, float4 treeData : TEXCOORD3
                #if defined(_BEACH_TREE)
                    , out half4 tintAndBark : TEXCOORD4
                #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendVegetation(input.positionOS.xyz, input.normalOS, treeData.w);
                #if defined(_BEACH_TREE)
                    // 顶点底色存原材质的 sRGB 值，按项目色彩空间匹配材质 Color 的取值。
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        tintAndBark.rgb = treeData.rgb;
                    #else
                        tintAndBark.rgb = SRGBToLinear(treeData.rgb);
                    #endif
                    tintAndBark.a = treeData.w > 0.5 && treeData.w < 1.5 ? 1.0h : 0.0h;
                #endif
                return LitPassVertex(input);
            }

            void PalmForwardFragment(Varyings input
                #if defined(_BEACH_TREE)
                    , half4 tintAndBark : TEXCOORD4
                #endif
                , out half4 outColor : SV_Target0
                #if defined(_WRITE_RENDERING_LAYERS)
                    , out uint outRenderingLayers : SV_Target1
                #endif
            )
            {
                #if defined(_BEACH_TREE)
                    UNITY_SETUP_INSTANCE_ID(input);
                    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                    SurfaceData surface;
                    InitializeStandardLitSurfaceData(input.uv, surface);
                    surface.albedo *= tintAndBark.rgb;
                    if (tintAndBark.a > 0.5h)
                    {
                        surface.albedo *= SAMPLE_TEXTURE2D(_BeachBarkMap, sampler_BeachBarkMap, input.uv).rgb;
                        surface.smoothness = _BarkSmoothness;
                    }
                    InputData lighting;
                    InitializeInputData(input, surface.normalTS, lighting);
                    InitializeBakedGIData(input, lighting);
                    outColor = UniversalFragmentPBR(lighting, surface);
                    outColor.rgb = MixFog(outColor.rgb, lighting.fogCoord);
                    #if defined(_WRITE_RENDERING_LAYERS)
                        outRenderingLayers = EncodeMeshRenderingLayer();
                    #endif
                #else
                    LitPassFragment(input, outColor
                        #if defined(_WRITE_RENDERING_LAYERS)
                            , outRenderingLayers
                        #endif
                    );
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex PalmShadowVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local_vertex _BEACH_TREE
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"

            Varyings PalmShadowVertex(Attributes input, float4 treeData : TEXCOORD3)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendVegetation(input.positionOS.xyz, input.normalOS, treeData.w);
                return ShadowPassVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex PalmDepthVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local_vertex _BEACH_TREE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"

            Varyings PalmDepthVertex(Attributes input, float4 treeData : TEXCOORD3)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 unusedNormal = 0;
                BendVegetation(input.position.xyz, unusedNormal, treeData.w);
                return DepthOnlyVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex PalmDepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local_vertex _BEACH_TREE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"

            Varyings PalmDepthNormalsVertex(Attributes input, float4 treeData : TEXCOORD3)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendVegetation(input.positionOS.xyz, input.normal, treeData.w);
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }
    }
}
