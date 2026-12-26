Shader "Game/GashaponShard"
{
    Properties
    {
        _MainTex ("蛋壳调色板", 2D) = "white" {}
        _Color_1 ("壳色", Color) = (1,1,1,1)
        _Color_2 ("斑纹", Color) = (1,1,1,1)
        [HideInInspector] _ActorPlane ("魔物平面", Vector) = (0,0,0,0)
        [HideInInspector] _BehindActor ("魔物后方", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color_1;
                half4 _Color_2;
                float4 _ActorPlane;
                half _BehindActor;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Spine 不写深度。同一片壳跨过魔物平面时，两侧像素分别在魔物前后绘制。
                float cameraSide = dot(_ActorPlane, float4(GetCameraPositionWS(), 1));
                float shardSide = dot(_ActorPlane, float4(i.positionWS, 1));
                if ((cameraSide * shardSide < 0) != (_BehindActor > 0.5h)) discard;

                // 沿用原蛋着色器的双色调色板，透明度只来自当前碎片。
                half3 baseColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).r > 0.5h
                    ? _Color_1.rgb : _Color_2.rgb;
                half3 n = normalize(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1));
                // 补足背光面的环境光，接近原蛋壳色，保留主光阴影和落地衰减。
                half3 ambient = SampleSH(n) * (0.90h + 0.16h * n.y);
                half ndl = saturate(dot(n, sun.direction));
                half3 direct = sun.color * (0.38h * ndl * sun.distanceAttenuation * sun.shadowAttenuation);
                return half4(baseColor * min(ambient + direct, 1.18h) * i.color.rgb, i.color.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                half alpha : TEXCOORD0;
            };

            ShadowVaryings ShadowVert(Attributes input, half4 color : COLOR)
            {
                ShadowVaryings o;
                o.positionCS = GetShadowPositionHClip(input);
                o.alpha = color.a;
                return o;
            }

            half4 ShadowFrag(ShadowVaryings i) : SV_Target
            {
                // 在阴影图的固定像素上抖动裁剪，影子随每片蛋壳同步淡出。
                float threshold = InterleavedGradientNoise(floor(i.positionCS.xy), 0);
                clip(i.alpha - max(0.001, threshold));
                return 0;
            }
            ENDHLSL
        }
    }
}
