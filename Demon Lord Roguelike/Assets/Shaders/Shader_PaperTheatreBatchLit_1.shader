Shader "Game/Scene/PaperTheatreBatchLit"
{
    Properties
    {
        [HideInInspector] _BaseMap ("共用采样器", 2D) = "white" {}
        [HideInInspector] _BaseColor ("底色", Color) = (1,1,1,1)
        [HideInInspector] _Surface ("不透明", Float) = 0
        [HideInInspector] _ZWrite ("写入深度", Float) = 1
        [HideInInspector] _Cull ("剔面", Float) = 2
        [NoScaleOffset] _Map0 ("表面贴图一", 2D) = "white" {}
        [NoScaleOffset] _Map1 ("表面贴图二", 2D) = "white" {}
        [NoScaleOffset] _Map2 ("表面贴图三", 2D) = "white" {}
        [NoScaleOffset] _Map3 ("表面贴图四", 2D) = "white" {}
        [NoScaleOffset] _Map4 ("表面贴图五", 2D) = "white" {}
        [NoScaleOffset] _Map5 ("表面贴图六", 2D) = "white" {}
        [NoScaleOffset] _Map6 ("表面贴图七", 2D) = "white" {}
        [NoScaleOffset] _Map7 ("表面贴图八", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex TheatreVert
            #pragma fragment TheatreFrag
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ROTATION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            TEXTURE2D(_Map0); SAMPLER(sampler_Map0);
            TEXTURE2D(_Map1); TEXTURE2D(_Map2); TEXTURE2D(_Map3);
            TEXTURE2D(_Map4); TEXTURE2D(_Map5); TEXTURE2D(_Map6); TEXTURE2D(_Map7);
            struct TheatreVaryings
            {
                Varyings lit;
                nointerpolation float4 tintAndSlot : TEXCOORD11;
                nointerpolation half2 finish : TEXCOORD12;
            };

            TheatreVaryings TheatreVert(Attributes input, float4 tintAndSlot : TEXCOORD6, float2 finish : TEXCOORD7)
            {
                TheatreVaryings output;
                output.lit = LitPassVertex(input);
                output.tintAndSlot = tintAndSlot;
                output.finish = finish;
                return output;
            }

            half3 TheatreAlbedo(int slot, float2 uv)
            {
                float2 dx = ddx(uv), dy = ddy(uv);
                // 所有槽使用原图及同类采样设置；在选择贴图前求导，保留三角形边界的 mip。
                [branch] switch (slot)
                {
                    case 0: return SAMPLE_TEXTURE2D_GRAD(_Map0, sampler_Map0, uv, dx, dy).rgb;
                    case 1: return SAMPLE_TEXTURE2D_GRAD(_Map1, sampler_Map0, uv, dx, dy).rgb;
                    case 2: return SAMPLE_TEXTURE2D_GRAD(_Map2, sampler_Map0, uv, dx, dy).rgb;
                    case 3: return SAMPLE_TEXTURE2D_GRAD(_Map3, sampler_Map0, uv, dx, dy).rgb;
                    case 4: return SAMPLE_TEXTURE2D_GRAD(_Map4, sampler_Map0, uv, dx, dy).rgb;
                    case 5: return SAMPLE_TEXTURE2D_GRAD(_Map5, sampler_Map0, uv, dx, dy).rgb;
                    case 6: return SAMPLE_TEXTURE2D_GRAD(_Map6, sampler_Map0, uv, dx, dy).rgb;
                    case 7: return SAMPLE_TEXTURE2D_GRAD(_Map7, sampler_Map0, uv, dx, dy).rgb;
                    default: return half3(1,1,1);
                }
            }

            void TheatreFrag(TheatreVaryings input, out half4 color : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                ,out uint renderingLayers : SV_Target1
                #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input.lit);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input.lit);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = TheatreAlbedo((int)round(input.tintAndSlot.w), input.lit.uv) * input.tintAndSlot.rgb;
                surface.metallic = input.finish.x;
                surface.smoothness = input.finish.y;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.alpha = 1;
                InputData lightData;
                InitializeInputData(input.lit, surface.normalTS, lightData);
                InitializeBakedGIData(input.lit, lightData);
                color = UniversalFragmentPBR(lightData, surface);
                color.rgb = MixFog(color.rgb, lightData.fogCoord);
                color.a = 1;
                #ifdef _WRITE_RENDERING_LAYERS
                renderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
