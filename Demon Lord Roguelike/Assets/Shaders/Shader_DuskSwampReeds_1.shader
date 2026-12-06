Shader "Game/Scene/DuskSwampReeds"
{
    Properties
    {
        [MainTexture] _BaseMap ("植被色板", 2D) = "white" {}
        [MainColor] _BaseColor ("颜色", Color) = (1,1,1,1)
        [Toggle(_REED_UNLIT)] _ReedUnlit ("使用远岸无光照色板", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"

        // 当前两套 FBX 的竖轴不同，而且 UV 表示色板。根据各簇实际离根高度（米）施加弯曲。
        void BendReed(inout float3 positionOS, inout float3 normalOS)
        {
            float height = max(TransformObjectToWorldDir(positionOS, false).y - 0.10, 0);
            float3 world = GetAbsolutePositionWS(TransformObjectToWorld(positionOS));
            float phase = dot(world.xz, float2(0.82, 0.49));
            float time = _Time.y;
            // 大片芦苇中同一阵风沿水岸推进，细碎风和慢风有不同的波长。
            float sway = 0.74 * sin(1.65 * time + phase)
                       + 0.26 * sin(2.92 * time + 1.86 * phase);
            float3 drift = float3(0.145, 0, 0.055) * sway;
            positionOS += TransformWorldToObjectDir(drift * height * height, false);

            // 传给原材质的照明、投影与深度法线随茎叶倾斜；位置/深度通道传入零向量。
            float3 normalWS = TransformObjectToWorldNormal(normalOS, false);
            normalWS.y -= 2.0 * height * dot(drift, normalWS);
            normalOS = TransformWorldToObjectNormal(normalWS, false);
        }
        ENDHLSL

        Pass
        {
            Name "ReedForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ReedVertex
            #pragma fragment ReedFragment
            #pragma shader_feature_local _REED_UNLIT
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #if defined(_REED_UNLIT)
                #define UnlitPassFragment ReedFragment
                #include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitForwardPass.hlsl"
            #else
                #define LitPassFragmentSimple ReedFragment
                #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"
            #endif

            Varyings ReedVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                #if defined(_REED_UNLIT)
                    float3 unusedNormal = 0;
                    BendReed(input.positionOS.xyz, unusedNormal);
                    return UnlitPassVertex(input);
                #else
                    BendReed(input.positionOS.xyz, input.normalOS);
                    return LitPassVertexSimple(input);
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
            #pragma vertex ReedShadowVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            Varyings ReedShadowVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendReed(input.positionOS.xyz, input.normalOS);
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
            #pragma vertex ReedDepthVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            Varyings ReedDepthVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 unusedNormal = 0;
                BendReed(input.position.xyz, unusedNormal);
                return DepthOnlyVertex(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex ReedDepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitDepthNormalsPass.hlsl"
            Varyings ReedDepthNormalsVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                BendReed(input.positionOS.xyz, input.normal);
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }
    }
}
