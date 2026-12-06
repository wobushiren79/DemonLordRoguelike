Shader "Game/Scene/CoconutBeachSky"
{
    Properties
    {
        _RotateX ("绕 X 轴旋转", Float) = 0
        _RotateY ("绕 Y 轴旋转", Float) = 0
        _RotateZ ("绕 Z 轴旋转", Float) = 0
        _NightAmount ("月夜强度", Range(0,1)) = 0
        _MoonAzimuth ("月亮方位角（从正 Z 向右，度）", Float) = 9.5
        _MoonElevation ("月心离海平线的仰角（度）", Float) = 0.71
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Trade wind sky"
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RotateX, _RotateY, _RotateZ;
                float _NightAmount, _MoonAzimuth, _MoonElevation;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                // 战斗场景的天空旋转按 X、Y、Z 顺序作用于采样方向。
                float3 s, c;
                sincos(radians(float3(_RotateX, _RotateY, _RotateZ)), s, c);
                float3 d = input.positionOS;
                d.yz = float2(c.x * d.y - s.x * d.z, s.x * d.y + c.x * d.z);
                d.xz = float2(c.y * d.x + s.y * d.z, -s.y * d.x + c.y * d.z);
                d.xy = float2(c.z * d.x - s.z * d.y, s.z * d.x + c.z * d.y);
                output.directionWS = TransformObjectToWorldDir(d, false);
                return output;
            }

            float3 NightSky(float3 direction)
            {
                float altitude = asin(clamp(direction.y, -1.0, 1.0));
                float azimuth = atan2(direction.x, direction.z);
                float3 color = lerp(float3(.031, .060, .129), float3(.009, .019, .056), smoothstep(-.004, .030, altitude));
                color = lerp(color, float3(.002, .005, .022), smoothstep(.03, .39, altitude));

                // 固定经纬网格中的星点使用随机位置和亮度，按像素足迹柔化轮廓。
                float2 grid = float2((azimuth / TWO_PI + .5) * 180.0, altitude * 65.0);
                float2 cell = floor(grid);
                cell.x -= 180.0 * floor(cell.x / 180.0);
                float3 hash = frac(float3(cell.xyx) * float3(.1031, .1030, .0973));
                hash += dot(hash, hash.yxz + 33.33);
                float3 random = frac((hash.xxy + hash.yzz) * hash.zyx);
                float2 starDelta = (frac(grid) - lerp(.13, .87, random.xy)) * float2(TWO_PI / 180.0, 1.0 / 65.0);
                starDelta.x *= max(.12, cos(altitude));
                float starRadius = lerp(.0006, .0017, random.z);
                float pixel = max(.00012, length(fwidth(direction)) * .43);
                float star = (1.0 - smoothstep(max(0.0, starRadius - pixel), starRadius + pixel, length(starDelta)))
                           * step(.57, random.z) * smoothstep(.0015, .008, altitude);

                float2 local = float2(atan2(sin(azimuth - radians(_MoonAzimuth)), cos(azimuth - radians(_MoonAzimuth))),
                                      altitude - radians(_MoonElevation));
                float2 discUV = local / radians(float2(.71, .60));
                float radius = length(discUV);
                float edge = max(.008, fwidth(radius) * .55);
                float disc = 1.0 - smoothstep(1.0 - edge, 1.0 + edge, radius);
                float glow = exp2(-dot(local, local) * 1230.0);
                color += star * (1.0 - glow) * float3(.48, .61, .84);
                color += glow * float3(.052, .076, .115);
                // 月海的大形在小尺寸下也能保留明暗，外缘稍暖。
                float maria = .17 * (1.0 - smoothstep(.18, .49, length((discUV - float2(.16, .20)) * float2(1, 1.22))));
                maria += .12 * (1.0 - smoothstep(.09, .33, length(discUV + float2(.37, .16))));
                float3 moon = lerp(float3(.80, .90, 1.0), float3(1.0, .93, .78), .55 + .30 * discUV.y);
                return lerp(color, moon * (1.0 - maria), disc);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.directionWS);
                float altitude = direction.y;
                // Blender 天空色带按世界方向的高度在线性空间平滑插值。
                float3 sky = float3(0.450786, 0.783538, 0.863157);
                sky = lerp(sky, float3(0.327778, 0.693872, 0.887923), smoothstep(0.000, 0.025, altitude));
                sky = lerp(sky, float3(0.168269, 0.514918, 0.913099), smoothstep(0.025, 0.074, altitude));
                sky = lerp(sky, float3(0.088656, 0.407240, 0.846873), smoothstep(0.074, 0.150, altitude));
                sky = lerp(sky, float3(0.072272, 0.291771, 0.708376), smoothstep(0.150, 0.350, altitude));
                sky = lerp(sky, float3(0.056128, 0.212231, 0.545724), smoothstep(0.350, 1.000, altitude));
                if (_NightAmount > 0.0)
                    sky = lerp(sky, NightSky(direction), _NightAmount);
                #if defined(UNITY_COLORSPACE_GAMMA)
                    sky = LinearToSRGB(sky);
                #endif
                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
