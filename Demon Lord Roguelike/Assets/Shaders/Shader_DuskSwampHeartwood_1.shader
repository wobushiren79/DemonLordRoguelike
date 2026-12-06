Shader "Game/Scene/DuskSwampHeartwood"
{
    Properties
    {
        [MainTexture] _BaseMap ("顺纹与青苔图集", 2D) = "white" {}
        [NoScaleOffset] _BarkPeriods ("可平铺的柏树皮纹", 2D) = "white" {}
        [MainColor] _BaseColor ("底色", Color) = (1,1,1,1)
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Pixel heartwood"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HeartwoodVertex
            #pragma fragment HeartwoodFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitForwardPass.hlsl"

            static const float WoodPixelWidth = 0.034;
            static const half InkBandStrength = 0.82h;
            TEXTURE2D(_BarkPeriods);

            Varyings HeartwoodVertex(Attributes input, out float3 barkMapping : TEXCOORD3)
            {
                // BarkFlow 顺着枝条展开；BarkTone 只在有双色树皮的主干上提供混色权重。
                barkMapping = float3(input.staticLightmapUV,input.dynamicLightmapUV.x);
                return LitPassVertexSimple(input);
            }

            half3 SampleBarkPeriod(float2 uv, float2 dx, float2 dy, float footprint)
            {
                // 每个 64 像素周期的四周延拓了 32 像素，远处的 mip 也须留在本色块内。
                float scale = min(footprint, 0.0625 * rsqrt(max(max(dot(dx,dx),dot(dy,dy)),1e-10)));
                return SAMPLE_TEXTURE2D_GRAD(_BarkPeriods,sampler_TrilinearClamp,uv,dx*scale,dy*scale).rgb;
            }

            half4 HeartwoodFragment(Varyings input, float3 barkMapping : TEXCOORD3) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // 画格附着在模型上，主镜头平移以及水中的镜像都采同一块树皮。
                float3 rel = input.positionWS - GetObjectToWorldMatrix()._m03_m13_m23;
                float2 grid = float2(rel.x, rel.y + rel.z * 0.38) / WoodPixelWidth;
                float2 gx = ddx(grid), gy = ddy(grid);
                float determinant = gx.x * gy.y - gx.y * gy.x;
                float2 toCenter = 0.5 - frac(grid);
                float2 offset = 0;
                if (abs(determinant) > 0.0001)
                    offset = clamp(float2(toCenter.x * gy.y - toCenter.y * gy.x, gx.x * toCenter.y - gx.y * toCenter.x) / determinant, -4, 4);

                // 按画格覆盖面积选 mip，避免把细木纹抽成孤立的明点。
                float footprint = clamp(0.72 * rsqrt(max(abs(determinant),0.0001)), 1, 4);
                bool isBark = barkMapping.y >= -0.5 && input.uv.y > 0.75;
                float2 surfaceUV = isBark ? barkMapping.xy : input.uv;
                float2 du = ddx(surfaceUV), dv = ddy(surfaceUV);
                float2 pixelUV = surfaceUV + du * offset.x + dv * offset.y;
                half3 grain, broadGrain;
                if (isBark)
                {
                    // 旧图集上排的四种树皮在新图中按阅读顺序排列。先求导再环绕，跨周期时保持同一 mip。
                    bool blendTones = barkMapping.z > 0.5;
                    float variant = blendTones ? 0 : floor(input.uv.x * 4);
                    float2 tile = float2(fmod(variant,2), 1-floor(variant*0.5)) * 0.5;
                    float2 uv = tile + 0.125 + frac(pixelUV) * 0.25;
                    grain = SampleBarkPeriod(uv,du*0.25,dv*0.25,footprint);
                    broadGrain = SampleBarkPeriod(uv,du*0.25,dv*0.25,footprint*2);
                    if (blendTones)
                    {
                        float2 secondUV = uv + float2(0.5,0);
                        half mixWeight = saturate(barkMapping.z-1);
                        grain = lerp(grain,SampleBarkPeriod(secondUV,du*0.25,dv*0.25,footprint),mixWeight);
                        broadGrain = lerp(broadGrain,SampleBarkPeriod(secondUV,du*0.25,dv*0.25,footprint*2),mixWeight);
                    }
                }
                else
                {
                    // 枝端切面和空心树口沿用原图集。
                    float2 tile = floor(input.uv * 4) * 0.25;
                    float2 uv = clamp(pixelUV, tile + 0.004, tile + 0.246);
                    grain = SAMPLE_TEXTURE2D_GRAD(_BaseMap,sampler_TrilinearClamp,uv,du*footprint,dv*footprint).rgb;
                    broadGrain = SAMPLE_TEXTURE2D_GRAD(_BaseMap,sampler_TrilinearClamp,uv,du*footprint*2,dv*footprint*2).rgb;
                }
                grain += 0.55 * clamp(grain - broadGrain, -0.036, 0.036);
                input.normalWS = SafeNormalize(input.normalWS + offset.x * ddx(input.normalWS) + offset.y * ddy(input.normalWS));

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = grain * _BaseColor.rgb;
                surface.normalTS = half3(0,0,1);
                surface.occlusion = 1;
                surface.alpha = 1;
                InputData light;
                InitializeInputData(input, surface.normalTS, light);
                InitializeBakedGIData(input, light);
                half3 lit = UniversalFragmentBlinnPhong(light, surface).rgb;
                half edge = 1.0 - smoothstep(0.035,0.25,abs(dot(light.normalWS,light.viewDirectionWS)));
                lit *= 1.0 - 0.22 * edge;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    lit = LinearToSRGB(lit);
                #endif

                // 先由真实灯光刻出盘根、树瘤的体积，再归并近似的亮度为像素色阶。
                half lum = dot(lit, half3(0.30,0.59,0.11));
                half rank = lum * 20;
                half band = (floor(rank) + smoothstep(0.39,0.61,frac(rank))) * 0.05;
                half3 ink = lit * (band / max(lum,0.025));
                half warm = smoothstep(0.27,0.50,lum);
                ink += lerp(half3(-0.003,0,0.008),half3(0.017,0.004,-0.009),warm);
                lit = lerp(lit, max(0,ink),InkBandStrength);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    lit = SRGBToLinear(lit);
                #endif
                return half4(MixFog(lit, light.fogCoord), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Simple Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Simple Lit/DepthNormals"
    }
}
