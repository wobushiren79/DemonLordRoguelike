Shader "Game/Scene/HolyWarBanner"
{
    Properties
    {
        [MainTexture] _BaseMap ("兵器与布料图集", 2D) = "white" {}
        [MainColor] _BaseColor ("材质底色", Color) = (0.81, 0.79, 0.79, 1)
        _Metallic ("金属度", Range(0,1)) = 0.035
        _Smoothness ("光滑度", Range(0,1)) = 0.14
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除面", Float) = 2
        _WindStrength ("布面风力倍率", Range(0,2)) = 1
        _PreviewTime ("固定预览秒数（负数跟随场景时间）", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="Lit" }
        Cull [_Cull]
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half _Metallic;
            float _WindStrength;
            float _PreviewTime;
        CBUFFER_END

        // 对应场景图集的普通不透明金属度工作流，光照、阴影、雾使用 URP 的 Lit Pass。
        #define _Surface 0.0h
        void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData surface)
        {
            surface = (SurfaceData)0;
            surface.albedo = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)).rgb * _BaseColor.rgb;
            surface.alpha = 1;
            surface.metallic = _Metallic;
            surface.smoothness = _Smoothness;
            surface.normalTS = half3(0, 0, 1);
            surface.occlusion = 1;
        }

        // 顶点色 R 是旗布、绑带及落地残布的摆幅，G 是从固定端到布尾的长度。
        void BendCloth(inout float3 positionOS, inout float3 normalOS, float2 windData)
        {
            float weight = windData.x * _WindStrength;
            if (weight <= 0.0)
                return;

            float3 p = TransformObjectToWorld(positionOS);
            float t = _PreviewTime >= 0.0 ? _PreviewTime : _Time.y;
            float phase = 4.1*t - 4.8*p.x - 0.82*p.z - 2.8*windData.y;
            float ripple = 1.81*phase - 1.1*t + 0.9*windData.y;
            float3 displacement = float3(
                0.023 + 0.014*cos(phase) + 0.006*cos(ripple),
                0.055 + 0.076*sin(phase+0.6) + 0.024*sin(ripple),
                0.130*sin(phase) + 0.052*sin(ripple+0.8));
            positionOS = TransformWorldToObject(p + weight*displacement);

            // 随波面旋转法线，使受光、投影偏移和深度法线沿同一阵风变化。
            float3 d = weight * float3(
                -0.014*sin(phase) - 0.01086*sin(ripple),
                0.076*cos(phase+0.6) + 0.04344*cos(ripple),
                0.130*cos(phase) + 0.09412*cos(ripple+0.8));
            const float3 gradient = float3(-4.8, 0, -0.82);
            float3 n = TransformObjectToWorldNormal(normalOS);
            n -= gradient * dot(n,d)/max(0.35,1.0+dot(gradient,d));
            normalOS = TransformWorldToObjectNormal(normalize(n));
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BannerLitVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            Varyings BannerLitVertex(Attributes input, float4 cloth : COLOR)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendCloth(input.positionOS.xyz, input.normalOS, cloth.rg);
                return LitPassVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BannerShadowVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            Varyings BannerShadowVertex(Attributes input, float4 cloth : COLOR)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendCloth(input.positionOS.xyz, input.normalOS, cloth.rg);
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
            #pragma target 3.0
            #pragma vertex BannerDepthVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            Varyings BannerDepthVertex(Attributes input, float4 cloth : COLOR)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 unusedNormal = float3(0,1,0);
                BendCloth(input.position.xyz, unusedNormal, cloth.rg);
                return DepthOnlyVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex BannerDepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            Varyings BannerDepthNormalsVertex(Attributes input, float4 cloth : COLOR)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendCloth(input.positionOS.xyz, input.normal, cloth.rg);
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }
    }
}

