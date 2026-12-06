Shader "Game/Scene/SeadrakeGalleonWake"
{
    Properties
    {
        [Header(Hull)]
        _CrestHeight ("拍上船壳的浪高（米）", Range(0.12, 0.46)) = 0.37
        _WashColor ("碎浪薄沫颜色", Color) = (0.35, 0.77, 0.8, 1)
        _FlowSpeed ("船边破浪流速倍率", Range(0, 2)) = 1
        _BreakPeriod ("来浪平均间隔（秒）", Range(1.5, 6)) = 3.2
        _Opacity ("白沫浓度", Range(0, 1)) = 0.94
        [Header(Water)]
        _DeepColor ("深海蓝", Color) = (0.0118, 0.2118, 0.4863, 1)
        _OceanColor ("透光海水色", Color) = (0.0157, 0.5373, 0.7922, 1)
        _CrestColor ("波面反光色", Color) = (0.6275, 0.8941, 0.9412, 1)
        _FoamColor ("浪尖与白沫颜色", Color) = (0.9412, 0.9843, 1, 1)
        _DistanceColor ("远海蓝", Color) = (0.1569, 0.4863, 0.6392, 1)
        _Clarity ("水下清晰距离（米）", Range(1, 20)) = 7.5
        _Refraction ("折射幅度", Range(0, 0.06)) = 0.024
        _Caustics ("水下焦散光强度", Range(0, 1)) = 0.52
        _SunlitClarity ("晴昼浅海透光", Range(0, 1)) = 0
        [Header(Waves)]
        [NoScaleOffset] _SkyReflection ("海面反射的天空", Cube) = "grey" {}
        _ReflectionTint ("倒影色调", Color) = (1, 1, 1, 1)
        _ReflectionExposure ("倒影曝光", Range(0, 2)) = 1
        _StormSwell ("远海风浪振幅（米）", Range(0, 1.15)) = 0
        _WaveScale ("波纹密度", Range(0.4, 2.5)) = 1
        _WaveSpeed ("水面流速", Range(0, 2)) = 0.65
        _Sparkle ("日光粼闪强度", Range(0, 1)) = 0.85
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-25" }
        Pass
        {
            Name "HullWake"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WakeVertex
            #pragma fragment WakeFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _OceanColor, _CrestColor, _FoamColor, _DistanceColor, _WashColor;
                half4 _ReflectionTint;
                float _StormSwell, _ReflectionExposure;
                float _Clarity, _Refraction, _Caustics, _WaveScale, _WaveSpeed, _Sparkle;
                float _SunlitClarity;
                float _CrestHeight, _FlowSpeed, _BreakPeriod, _Opacity;
            CBUFFER_END
            #include "Assets/Shaders/Include/SeadrakeWater.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 normalOS : NORMAL;
                float4 outwardOS : TANGENT;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 hull : TEXCOORD2;
                float3 wave : TEXCOORD3;
                float3 surfaceNormal : TEXCOORD4;
                float3 drop : TEXCOORD5;
            };

            float WaterTime() { return _Time.y; }

            // 每股斜向来浪沿船身依次拍上去。传递连续相位，避免三角形插值跨越周期接缝。
            float3 WaveTrain(float s, float bowToStern, float endFade, float t)
            {
                float clock = t / _BreakPeriod;
                float variation = ValueNoise2D(float2(s * 0.36 - clock * 0.68, clock * 0.16 + 8.7));
                float phase = clock - 0.16 * s + 0.26 * sin(s * 0.79 - clock * 0.8)
                    + 0.38 * (variation - 0.5);
                float weight = lerp(0.52, 1.0, smoothstep(0.16, 0.84, variation));
                float ripple = ValueNoise2D(float2((s - t * 0.86) * 2.35, clock * 0.52 + 21.3));
                weight *= 0.78 + 0.31 * ripple;
                weight *= lerp(1.10, 0.92, smoothstep(0.1, 0.58, bowToStern));
                return float3(phase, weight * endFade, endFade);
            }

            struct Breaker
            {
                float d, hit, release, front, lip, height;
            };

            Breaker HullBreaker(float3 wave, float2 wallV, float v)
            {
                Breaker b;
                float p = frac(wave.x);
                float arrival = smoothstep(0.01, 0.22, p) * (1.0 - smoothstep(0.32, 0.49, p));
                b.hit = smoothstep(0.23, 0.46, p) * (1.0 - smoothstep(0.47, 0.79, p));
                b.release = smoothstep(0.42, 0.58, p) * (1.0 - smoothstep(0.69, 1.0, p));
                float raised = _CrestHeight * wave.y * b.hit;
                float wall = lerp(wallV.x, wallV.y, saturate(raised / 0.46));
                b.d = (v - wall) / max(1.0 - wall, 0.2);
                float outside = max(0.0, b.d);

                float arrivingFront = 0.68 * (1.0 - smoothstep(0.02, 0.42, p));
                float incident = (outside - arrivingFront) / 0.22;
                b.front = 0.035 + 0.79 * smoothstep(0.43, 1.0, p);
                float roll = (outside - b.front) / lerp(0.11, 0.19, b.front);
                b.lip = exp2(-1.85 * roll * roll);
                b.height = raised * exp2(-5.6 * outside - 4.7 * outside * outside)
                    + _CrestHeight * wave.y * (0.31 * arrival * exp2(-1.6 * incident * incident)
                    + 0.34 * b.release * b.lip);
                b.height *= 1.0 - smoothstep(0.79, 1.0, v);
                return b;
            }

            // 同一段撞击浪肩上抛出少量小水滴。水滴超过最高点时转向外海，随后落回船边。
            void LiftDroplet(Attributes input, inout Varyings output)
            {
                float seed = floor(input.uv.x * 301.0 + 0.5);
                float a = Hash21(float2(seed, 2.7));
                float b = Hash21(float2(seed, 9.2));
                float p = frac(output.wave.x);
                float age = (p - (0.383 + 0.092 * a)) / (0.117 + 0.037 * b);
                float u = saturate(age);
                float show = smoothstep(0.0, 0.1, age) * (1.0 - smoothstep(0.62, 1.0, age));
                show *= smoothstep(0.30, 0.73, output.wave.y);
                float3 outward = TransformObjectToWorldDir(input.outwardOS.xyz);
                float travel = u * (0.09 + 0.15 * a) * output.wave.y;
                output.positionWS += outward * travel;
                output.positionWS.y += output.wave.y * (_CrestHeight * (0.80 + 0.12 * b) * (1.0 - 0.83 * u * u)
                    + 4.0 * u * (1.0 - u) * (0.065 + 0.14 * a));
                float corner = -1.0 - input.uv.y;
                float2 q = float2(fmod(corner, 2.0), floor(corner * 0.5)) * 2.0 - 1.0;
                float size = (0.008 + 0.012 * b) * step(0.001, show);
                output.positionWS += size * (q.x * UNITY_MATRIX_V[0].xyz
                    + q.y * (1.4 * UNITY_MATRIX_V[1].xyz + outward * (0.90 - u * 1.6)));
                output.drop = float3(q, show * (0.57 + 0.36 * b));
            }

            Varyings WakeVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.drop.z = -1.0;
                output.uv = input.uv;
                // RGB 保存静水壳边、沿船进度、抬浪后壳边；这些值须随网格原样抵达 GPU。
                output.hull = input.color.rgb;
                output.wave = WaveTrain(input.uv.x, output.hull.y, input.color.a, WaterTime() * _FlowSpeed);
                output.positionWS = TransformObjectToWorld(input.positionOS);
                UNITY_BRANCH
                if (_StormSwell > 0.0)
                    output.positionWS.y += _StormSwell * HullSwellWeight * StormSwell(output.positionWS.xz, WaterTime() * _WaveSpeed).x;
                if (input.uv.y < 0.0)
                {
                    LiftDroplet(input, output);
                    output.positionCS = TransformWorldToHClip(output.positionWS);
                    return output;
                }
                Breaker b = HullBreaker(output.wave, output.hull.xz, input.uv.y);
                // 在连续浪形两侧采高度求斜率，插值后的反光沿着浪肩过渡。
                float3 across = TransformObjectToWorldDir(input.outwardOS.xyz, false);
                float width = max(0.6, 1.85 * length(across));
                across = SafeNormalize(float3(across.x, 0.0, across.z));
                float3 along = cross(float3(0, 1, 0), across);
                along *= dot(along, TransformObjectToWorldDir(float3(-1, 0, 0))) < 0.0 ? -1.0 : 1.0;
                float t = WaterTime() * _FlowSpeed;
                float3 before = WaveTrain(input.uv.x - 0.065, output.hull.y, input.color.a, t);
                float3 after = WaveTrain(input.uv.x + 0.065, output.hull.y, input.color.a, t);
                float slopeS = (HullBreaker(after, output.hull.xz, input.uv.y).height
                    - HullBreaker(before, output.hull.xz, input.uv.y).height) / 0.13;
                float slopeV = (HullBreaker(output.wave, output.hull.xz, input.uv.y + 0.035).height
                    - HullBreaker(output.wave, output.hull.xz, input.uv.y - 0.035).height) / (0.070 * width);
                output.surfaceNormal = SafeNormalize(TransformObjectToWorldNormal(input.normalOS)
                    - across * slopeV - along * slopeS);
                float curl = 0.21 * _CrestHeight * output.wave.y * b.release * b.lip * smoothstep(0.0, 0.14, b.d);
                output.positionWS.xz += TransformObjectToWorldDir(input.outwardOS.xyz).xz * curl;
                output.positionWS.y += b.height;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 WakeFragment(Varyings input) : SV_Target
            {
                float eye = -TransformWorldToView(input.positionWS).z;
                float fog = ComputeFogFactorZ0ToFar(max(eye - _ProjectionParams.y, 0.0));
                if (input.drop.z >= 0.0)
                {
                    float radius = dot(input.drop.xy, input.drop.xy);
                    float opacity = input.drop.z * (1.0 - smoothstep(0.16, 1.0, radius));
                    half3 spray = lerp(_WashColor.rgb, _FoamColor.rgb, 0.80 + 0.16 * input.drop.y);
                    return half4(MixFog(spray, fog), opacity);
                }

                float t = WaterTime();
                Breaker b = HullBreaker(input.wave, input.hull.xz, input.uv.y);
                float d = max(0.0, b.d);
                float s = input.uv.x;
                float drift = t * _FlowSpeed;

                // 白沫在撞击处产生，退水时剪切成沿舷弯折的泡丝。浪间给清水留出空隙。
                float2 flow = float2(s - drift * 0.88 - 0.78 * d, d);
                float turn = ValueNoise2D(flow * float2(0.87, 2.8) + float2(drift * 0.14, 8.4));
                float churn = ValueNoise2D(flow * float2(2.4, 6.4) + float2(turn * 2.0, turn * 1.5));
                float feather = ValueNoise2D(flow * float2(4.7, 14.8) + float2(churn * 0.79, turn * 2.8));
                float streak = ValueNoise2D(flow * float2(3.4, 24.0) + float2(turn, churn) * 2.7);
                float body = smoothstep(0.30, 0.76, churn * 0.61 + feather * 0.39);
                float threads = smoothstep(0.47, 0.74, streak * 0.76 + feather * 0.24);
                float grit = ValueNoise2D(flow * float2(12.6, 23.0) + float2(streak, churn) * 1.9);
                float froth = smoothstep(0.26, 0.74, 0.42 * feather + 0.33 * grit + 0.25 * streak);
                float breakup = (churn - 0.5) * 0.15 + (feather - 0.5) * 0.09 + (grit - 0.5) * 0.035;

                float crest = 1.0 - smoothstep(0.025, 0.22, abs(b.d - 0.025 + breakup));
                float veil = smoothstep(0.24, 0.77, grit * 0.64 + streak * 0.36);
                float impactFoam = b.hit * crest * (0.36 + body * 0.68 + froth * 0.53) * (0.62 + 0.48 * veil);
                float retreat = abs(d - b.front + breakup);
                float peeling = 1.0 - smoothstep(0.025, 0.145, retreat);
                float behind = b.front - d;
                float torn = smoothstep(-0.018, 0.055, behind) * (1.0 - smoothstep(0.07, 0.28, behind));
                float retreatFoam = b.release * (peeling * (0.15 + 0.43 * body + 0.47 * froth)
                    + torn * threads * (0.30 + 0.35 * churn));
                float remnants = (1.0 - smoothstep(0.02, 0.33, d + breakup)) * body * (0.25 + 0.75 * threads) * 0.40;
                float edge = input.wave.z * (1.0 - smoothstep(0.82, 0.99, input.uv.y));
                float white = saturate((impactFoam + retreatFoam + remnants) * input.wave.y * _Opacity) * edge;

                // 用连续浪形的法线和海面共用的折射、透光与反射计算水脊；薄边逐渐接回原海面。
                float3 face = SafeNormalize(input.surfaceNormal);
                float oceanTime = t * _WaveSpeed;
                float3 ripple = SeaWaveNormal(input.positionWS.xz, oceanTime);
                float3 normal = SafeNormalize(float3(face.x + ripple.x * face.y, face.y * ripple.y,
                    face.z + ripple.z * face.y));
                float gap;
                float bend = lerp(0.07, 0.55, smoothstep(0.03, 0.68, d));
                half3 water = ShadeSeadrakeWater(input.positionWS, input.positionCS, normal, oceanTime, bend, _StormSwell * HullSwellWeight, gap);
                white *= smoothstep(0.0, 0.026, gap);
                float roll = b.height * (1.0 - smoothstep(0.28, 0.66, d));
                water = lerp(water, _WashColor.rgb, saturate(roll * (1.05 + 0.55 * froth)));
                float waterCoverage = smoothstep(0.003, 0.08, b.height) * edge * smoothstep(0.0, 0.042, gap);
                float alpha = white + waterCoverage * (1.0 - white);
                Light sun = GetMainLight();
                half3 spume = _FoamColor.rgb * (0.80 + 0.20 * saturate(dot(normal, sun.direction)) * sun.color);
                half3 result = lerp(water, spume, white / max(alpha, 0.0001));
                return half4(MixFog(result, fog), alpha);
            }
            ENDHLSL
        }
    }
}
