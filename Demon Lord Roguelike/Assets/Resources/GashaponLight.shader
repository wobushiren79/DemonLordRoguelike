Shader "Game/GashaponLight"
{
    Properties
    {
        _Intensity ("亮度倍率", Float) = 1
        [ToggleUI] _ContactShadow ("贴地软影", Float) = 0
        [ToggleUI] _Sprites ("使用光斑和圆环坐标", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZTest LEqual
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
                half _Sprites;
                half _ContactShadow;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                // 压暗周围的遮罩覆盖整个取景范围，不让场景深度截掉遮罩下沿。
                if (_Sprites > 0.5 && input.uv.z < 0)
                    output.positionCS.z = UNITY_NEAR_CLIP_VALUE * output.positionCS.w;
                output.color = input.color;
                output.color.rgb *= _Intensity;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 c = input.color;
                if (_ContactShadow > 0.5)
                {
                    float r2 = dot(input.uv.xy, input.uv.xy);
                    return half4(0, 0, 0, c.a * exp2(-5.5 * r2));
                }
                if (_Sprites > 0.5)
                {
                    float r2 = dot(input.uv.xy, input.uv.xy);
                    float ring = input.uv.z;
                    if (ring < 0)
                        return half4(0, 0, 0, c.a * smoothstep(0.04, 0.14, sqrt(r2)));
                    // 竖直光斑在靠近地面时衰减。贴地光圈已经铺平，保持完整。
                    c.a *= smoothstep(0.0, 0.085, input.uv.w);
                    if (ring > 0)
                    {
                        float d = abs(sqrt(r2) - 0.94);
                        c.a *= 1 - smoothstep(ring, ring + fwidth(d), d);
                    }
                    else
                        c.a *= exp2(-9 * r2);
                }
                return half4(c.rgb * c.a, 0);
            }
            ENDHLSL
        }
    }
}