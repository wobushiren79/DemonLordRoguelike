Shader "Game/Scene/CoconutBeachSurf"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("波纹、泡沫与焦散遮罩", 2D) = "gray" {}
        _ShoalColor ("浅滩折光色", Color) = (0.6314,0.9020,0.8275,1)
        _FoamEdge ("泡沫边缘色", Color) = (0.6588,0.8667,0.8471,1)
        _FoamCore ("泡沫高光色", Color) = (0.9137,0.9569,0.9294,1)
        _FlowSpeed ("潮汐速度（零为原始静态浪相）", Range(0,2)) = 1
        _WaveStrength ("潮汐与破浪幅度", Range(0,1)) = 1
        [Enum(Surface,0,Spray,1,Glints,2)] _DetailMode ("网格类型（海面、飞沫、远海反光）", Float) = 0
        [MainColor] _BaseColor ("飞沫或反光底色", Color) = (1,1,1,1)
        _NightAmount ("月夜强度", Range(0,1)) = 0
        _MoonAzimuth ("月亮方位角（从正 Z 向右，度）", Float) = 9.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _ShoalColor, _FoamEdge, _FoamCore, _BaseColor;
            float _FlowSpeed, _WaveStrength, _DetailMode;
            float _NightAmount, _MoonAzimuth;
        CBUFFER_END

        // 六个网格共用 FBX 原点。局部 X 沿岸，Y 向外海，Z 向上，单位是模型米。
        struct WavePacket
        {
            float front;
            float height;
            float foam;
            float wash;
            float progress;
        };

        float MotionStrength()
        {
            return _FlowSpeed > 0.0 ? _WaveStrength : 0.0;
        }

        float SandBed(float offshore)
        {
            return clamp(-.085 * (offshore - 7.2), -1.3, 0.0);
        }

        // 每个时间窗口只产生一道大浪。前后留静水间隔，进度重置时浪高、泡沫和岸洗均已归零。
        WavePacket IncomingBreaker(float time, float along)
        {
            float window = floor(time / 10.6);
            float set = frac(window * .618034 + .27);
            float wind = frac(window * .414214 + .13);
            float coastDelay = .89 * sin(.19 * along + 5.1 * set) + .20 * sin(.53 * along - 3.0 * wind);
            float age = time - window * 10.6 - (1.43 + .80 * wind + coastDelay);
            float p = age / (4.65 + .67 * set);
            float life = smoothstep(0.0, .34, p) * (1.0 - smoothstep(.53, .94, p));
            float lobe = smoothstep(-.83, .96, sin(.30 * along + 4.2 * wind + .46 * sin(.21 * along)));
            WavePacket wave;
            wave.progress = p;
            wave.front = lerp(23.4 + 1.8 * set, 10.45, saturate(p)) + 1.26 * sin(.15 * along + 2.8 * wind)
                         + .23 * sin(.62 * along + 3.1 * set);
            wave.height = life * lerp(1.00, 1.65, lobe) * (.88 + .20 * set);
            wave.foam = smoothstep(.15, .37, p) * (1.0 - smoothstep(.62, .97, p)) * lerp(.74, 1.09, lobe);
            wave.wash = smoothstep(.69, .97, p) * (1.0 - smoothstep(1.01, 1.25, p));
            return wave;
        }

        // 两列小浪各有自己的来向微差、浪距和寿命。水纹的传播方向始终为外海到岸。
        WavePacket IncomingRipple(float time, float along, float period, float seed)
        {
            float shifted = time + seed * 2.6;
            float window = floor(shifted / period);
            float variation = frac(window * .754878 + seed * .32);
            float start = .71 + .40 * variation + .22 * sin(along * .53 + seed + variation * 4.7);
            float p = (shifted - window * period - start) / (period * .58);
            float active = smoothstep(0.0, .26, p) * (1.0 - smoothstep(.61, 1.0, p));
            WavePacket wave;
            wave.progress = p;
            wave.front = lerp(16.0 + 2.75 * variation, 8.42, saturate(p)) + .29 * sin(.77 * along + seed);
            wave.height = active * (.125 + .19 * variation) * (.77 + .23 * sin(.80 * along + variation * 3.4));
            wave.foam = active * smoothstep(.22, .59, p) * (.47 + .37 * variation);
            wave.wash = smoothstep(.65, .95, p) * (1.0 - smoothstep(.97, 1.17, p));
            return wave;
        }

        // 用不对称断面形成陡峭的迎岸面和舒展的后坡，解析斜率也随这一道浪前进。
        float AddPacket(WavePacket wave, float offshore, float frontWidth, float rearWidth,
                        inout float elevation, inout float slope)
        {
            float delta = offshore - wave.front;
            float invWidth = rcp(delta < 0.0 ? frontWidth : rearWidth);
            float u = delta * invWidth;
            float profile = exp2(-1.50 * u * u);
            float rise = wave.height * profile;
            elevation += rise;
            slope -= 2.07944 * rise * u * invWidth;
            float foamWidth = frontWidth * .64 + .30 * saturate(wave.progress);
            float foamU = (delta + frontWidth * .13) / foamWidth;
            return wave.foam * exp2(-1.55 * foamU * foamU);
        }

        float ShoreEdge(float along)
        {
            return 8.39 + .44 * sin(.66 * along) + .145 * sin(1.44 * along + .63) + .37 * cos(.24 * along + 1.2);
        }

        struct WaterSample
        {
            float3 position;
            float3 normal;
            half foam;
            half crest;
            half visibility;
            float4 breaker;
            float beachEdge;
        };

        WaterSample SampleWater(float3 original, float3 originalNormal)
        {
            float strength = MotionStrength();
            WaterSample result;
            result.position = original;
            result.normal = originalNormal;
            result.foam = 0;
            result.crest = 0;
            result.visibility = 1;
            result.breaker = 0;
            result.beachEdge = 10;
            if (strength <= 0.0)
                return result;

            float time = _Time.y * _FlowSpeed + 2.5;
            float x = original.x;
            WavePacket big = IncomingBreaker(time, x);
            WavePacket small = IncomingRipple(time, x, 5.73, .31);
            WavePacket trailing = IncomingRipple(time, x, 7.29, 1.84);
            float shore = 1.0 - smoothstep(9.5, 13.2, original.y);
            float wet = saturate(big.wash + .33 * small.wash + .25 * trailing.wash);
            float rock = .15 * sin(1.54 * x + .48 * time) + .072 * sin(3.3 * x - .38 * time + .47 * sin(x));
            float offshore = original.y + shore * max(-.85, .13 + rock - .97 * wet);
            result.beachEdge = original.y - ShoreEdge(x) + .09 * sin(3.81*x + .67*time) + .045*sin(7.53*x - .49*time);
            bool spray = _DetailMode > .5 && _DetailMode < 1.5;
            bool glint = _DetailMode > 1.5;

            // 飞沫原网格围绕 Blender 的手工浪脊排列，用相对偏移把它系到正在破碎的新浪头。
            if (spray)
            {
                float restFront = 15.88 + 1.01 * sin(.32 * x + .54) + .46 * cos(.68 * x + .12) + .22 * sin(.17 * x);
                offshore = big.front - .26 + .42 * (original.y - restFront) - .57 * saturate(big.progress - .43);
            }

            float elevation = 0.0, slope = 0.0;
            AddPacket(big, offshore, .70, 2.78, elevation, slope);
            float foam = AddPacket(small, offshore, .46, .89, elevation, slope);
            foam += AddPacket(trailing, offshore, .49, 1.07, elevation, slope);

            // 破碎后的薄沫留在低水面上并沿岸摊开。水退尽时覆盖度为零。
            float atEdge = 1.0 - smoothstep(8.5, 11.9, original.y);
            float washFoam = atEdge * wet * (.59 + .14 * sin(x * 1.3 + original.y));
            float distant = smoothstep(20.0, 27.0, offshore);
            float farMotion = distant * (1.0 - smoothstep(45.0, 65.0, offshore));
            float swellPhase = offshore * .76 + time * 1.34 + .46 * sin(.39 * x);
            float stillHeight = max(-.18, SandBed(offshore) + .017);
            stillHeight = lerp(stillHeight, original.z, distant);
            elevation += farMotion * .083 * sin(swellPhase);
            slope += farMotion * .0631 * cos(swellPhase);
            float3 moved = float3(x, offshore, stillHeight + elevation);

            float delta = offshore - big.front;
            float lip = exp2(-2.10 * delta * delta);
            moved.y -= .46 * big.height * lip;
            float tangentY = 1.0 + 1.339 * big.height * delta * lip;
            result.breaker = float4(delta, big.progress, big.height, big.foam);
            result.foam = saturate(foam + washFoam);
            result.crest = saturate(elevation / 1.40);

            // 平静期同时抹平旧网格的起伏和翻卷法线，旧白峰不会在水面留下轮廓。
            float3 flatNormal = normalize(float3(0, -slope, max(.14, tangentY)));
            flatNormal = normalize(lerp(flatNormal, originalNormal, distant * .68));
            result.normal = SafeNormalize(lerp(originalNormal, flatNormal, strength));
            if (spray)
            {
                float scatter = .5 + .5 * sin(3.4 * x + 4.3 * original.y + 2.1 * original.z);
                float burst = smoothstep(.34 + .06 * scatter, .48 + .05 * scatter, big.progress)
                            * (1.0 - smoothstep(.56 + .05 * scatter, .79 + .045 * scatter, big.progress));
                moved.z += .025 + burst * (.06 + .35 * scatter + .075 * original.z);
                result.visibility = lerp(1.0, saturate(burst * big.foam), strength);
            }
            else if (glint)
            {
                moved.z += .050 * (1.0 - distant);
                float sparkle = .5 + .5 * sin(swellPhase + 1.9 * sin(2.2 * x + original.y * 1.4));
                result.visibility = lerp(1.0, smoothstep(.17, .88, sparkle), strength);
            }
            result.position = lerp(original, moved, strength);
            return result;
        }

        // 细节网格通过覆盖率渐隐。可见通道和深度通道使用同一个像素阈值。
        void ClipDetail(half visibility, float2 pixel)
        {
            float noise = frac(52.9829189 * frac(dot(floor(pixel), float2(.06711056, .00583715))));
            clip(visibility - max(noise, .0001));
        }

        half EdgeCoverage(float edge)
        {
            return lerp(1.0, smoothstep(-.02, .39, edge), MotionStrength());
        }

        struct DepthVaryings
        {
            float4 positionCS : SV_POSITION;
            half visibility : TEXCOORD0;
            float beachEdge : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
        };

        DepthVaryings DepthVertex(float3 positionOS : POSITION, float3 normalOS : NORMAL)
        {
            DepthVaryings output;
            WaterSample water = SampleWater(positionOS, normalOS);
            output.positionCS = TransformObjectToHClip(water.position);
            output.visibility = water.visibility;
            output.beachEdge = water.beachEdge;
            output.normalWS = TransformObjectToWorldNormal(water.normal);
            return output;
        }

        void ClipWaterDepth(DepthVaryings input)
        {
            half coverage = _DetailMode > .5 ? input.visibility : EdgeCoverage(input.beachEdge);
            ClipDetail(coverage, input.positionCS.xy);
        }
        ENDHLSL

        Pass
        {
            Name "Surf"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SurfVertex
            #pragma fragment SurfFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 shoal : TEXCOORD1;
                half4 depthAndFoam : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 depthAndFoam : TEXCOORD2;
                half2 shoalAndFog : TEXCOORD3;
                float3 movedOS : TEXCOORD4;
                half3 wave : TEXCOORD5;
                float4 breaker : TEXCOORD6;
                float beachEdge : TEXCOORD7;
            };

            Varyings SurfVertex(Attributes input)
            {
                Varyings output;
                WaterSample water = SampleWater(input.positionOS.xyz, input.normalOS);
                output.positionCS = TransformObjectToHClip(water.position);
                output.normalWS = TransformObjectToWorldNormal(water.normal);
                output.movedOS = water.position;
                output.uv = input.uv;
                output.depthAndFoam = input.depthAndFoam;
                output.depthAndFoam.a += input.shoal.y;
                output.shoalAndFog = half2(input.shoal.x, ComputeFogFactor(output.positionCS.z));
                output.wave = half3(water.foam, water.crest, water.visibility);
                output.breaker = water.breaker;
                output.beachEdge = water.beachEdge;
                return output;
            }

            half3 LinearPaint(half3 color)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return SRGBToLinear(color);
                #else
                    return color;
                #endif
            }

            half MoonReflection(float3 movedOS, float time)
            {
                float2 viewRay = TransformObjectToWorld(movedOS).xz - GetCameraPositionWS().xz;
                viewRay *= rsqrt(max(dot(viewRay, viewRay), .0001));
                float2 moonDirection;
                sincos(radians(_MoonAzimuth), moonDirection.x, moonDirection.y);
                float across = viewRay.x * moonDirection.y - viewRay.y * moonDirection.x;
                float depth = max(0.0, movedOS.y);
                float width = lerp(.071, .024, smoothstep(14.0, 130.0, depth));
                float axis = across / width;
                float lane = exp2(-1.6 * axis * axis) * saturate(dot(viewRay, moonDirection));
                // 两组不同尺度的短反光分散在水面；每片的长度、位置和明灭相位各自独立。
                float2 waterUV = float2(1.65 * movedOS.x / (1.0 + .012 * depth),
                                       1.80 * depth / (1.0 + .018 * depth));
                float marks = 0.0;
                [unroll] for (int layer = 0; layer < 2; ++layer)
                {
                    float2 uv = layer == 0 ? waterUV : waterUV * float2(1.73, 1.57) + float2(29.71, 11.16);
                    uv.y += time * (layer == 0 ? .31 : .42);
                    float2 footprint = fwidth(uv);
                    uv.x += floor(uv.y) * .419;
                    float2 cell = floor(uv);
                    float3 hash = frac(float3(cell.xyx) * float3(.1031, .1030, .0973));
                    hash += dot(hash, hash.yxz + 33.33);
                    float3 random = frac((hash.xxy + hash.yzz) * hash.zyx);
                    float2 spot = frac(uv) - lerp(float2(.37, .22), float2(.63, .78), random.xy);
                    float halfLength = .09 + .26 * random.z;
                    float tip = saturate(1.0 - abs(spot.x) / halfLength);
                    float halfHeight = (.065 + .067 * random.x) * sqrt(tip);
                    float2 aa = clamp(.5 * footprint, .005, .24);
                    float dash = 1.0 - smoothstep(halfLength-aa.x, halfLength+aa.x, abs(spot.x));
                    dash *= 1.0 - smoothstep(halfHeight-aa.y, halfHeight+aa.y, abs(spot.y + (random.y-.5)*.16*spot.x));
                    float flash = smoothstep(.05, .86, sin(time * (.69 + .20 * random.x) + TWO_PI * random.z));
                    marks += dash * flash * (1.0 - smoothstep(.8, 2.2, footprint.y)) * (layer == 0 ? .74 : .36);
                }
                // 陡浪正面将月光交给原有浪唇与泡沫，避免把平水上的小亮片竖向拉长。
                float flatWater = 1.0 - .88 * smoothstep(.08, .68, movedOS.z);
                return lane * min(.72, marks) * flatWater * smoothstep(9.0, 16.0, depth);
            }

            half4 SurfFragment(Varyings input) : SV_Target
            {
                if (_DetailMode > .5)
                {
                    ClipDetail(input.wave.z, input.positionCS.xy);
                    half3 detail = _BaseColor.rgb * lerp(.78h, 1.0h, input.wave.z);
                    if (_NightAmount > 0.0)
                    {
                        half silver = MoonReflection(input.movedOS, _Time.y * _FlowSpeed);
                        half3 nightDetail = _DetailMode < 1.5
                            ? half3(.24h, .34h, .46h) * (.78h + .22h * input.wave.z)
                            : lerp(half3(.022h, .048h, .087h), half3(.50h, .70h, .83h), silver);
                        #if defined(UNITY_COLORSPACE_GAMMA)
                            nightDetail = LinearToSRGB(nightDetail);
                        #endif
                        detail = lerp(detail, nightDetail, _NightAmount);
                    }
                    return half4(MixFog(detail, input.shoalAndFog.y), 1);
                }

                float strength = MotionStrength();
                ClipDetail(EdgeCoverage(input.beachEdge), input.positionCS.xy);
                float time = _Time.y * _FlowSpeed;
                float2 projected = float2(input.movedOS.x / 7.7 + .087, (input.movedOS.y + 2.9 * input.movedOS.z) / 5.4);
                float2 uv = lerp(input.uv, projected, strength);
                uv.x += strength * .012 * sin(time * .72 + input.movedOS.x * .12);
                uv.y += frac(time * strength * .057);
                half3 mask = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;

                // 潮静时基底仅由水深决定。FBX 的固定白水和浪背色在动画模式不参与着色。
                float depth = input.movedOS.y;
                half3 shallow = lerp(half3(.34h,.73h,.60h), half3(.023h,.435h,.446h), smoothstep(8.0, 13.0, depth));
                half3 movingTint = lerp(shallow, half3(.004h,.267h,.431h), smoothstep(13.0, 23.0, depth));
                movingTint = lerp(movingTint, input.depthAndFoam.rgb, smoothstep(22.5, 29.0, depth));
                float delta = input.breaker.x;
                half mass = saturate(input.breaker.z);
                half seaFace = mass * smoothstep(-1.8, -.50, delta) * (1.0-smoothstep(.06, .50, delta));
                half underLip = mass * exp2(-8.8 * (delta+.44) * (delta+.44));
                half brightLip = mass * exp2(-16.0 * (delta+.03) * (delta+.03));
                movingTint = lerp(movingTint, half3(.037h,.545h,.462h), saturate(input.wave.y * .54h + seaFace * .55h));
                movingTint = lerp(movingTint, half3(.004h,.217h,.245h), underLip * .64h);
                movingTint = lerp(movingTint, half3(.214h,.772h,.640h), brightLip * .85h);
                // 最薄的水膜逐渐显出湿沙色，边缘细点透出真实地面与树影。
                movingTint = lerp(half3(.50h,.35h,.253h), movingTint, smoothstep(-.05, .82, input.beachEdge));
                half3 water = lerp(input.depthAndFoam.rgb, movingTint, strength) * lerp(.79h, 1.0h, mask.r);
                half caustic = lerp(input.shoalAndFog.x, .42h * (1.0h - smoothstep(12.4, 19.0, depth)), strength);
                water = lerp(water, LinearPaint(_ShoalColor.rgb), saturate(mask.b * caustic));

                half restFoam = input.depthAndFoam.a + mask.g;
                half maskWidth = clamp(.45h * fwidth(mask.g), .003h, .028h);
                half restEdge = smoothstep(1.03h-maskWidth, 1.03h+maskWidth, restFoam);
                half restCore = smoothstep(1.11h-maskWidth, 1.11h+maskWidth, restFoam);
                // 同一张像素泡沫纹理在浪破后阈值升高，先露出孔隙，再只留孤立泡点，随后全消。
                // 窄白唇沿斜线碎开，崩落的浮沫在迎岸一侧摊宽；退场时优先蚀去稀薄部分。
                float wriggle = .11 * sin(2.71 * input.movedOS.x + .69*time)
                              + .055 * sin(5.83 * input.movedOS.x + 1.30*time) + .12 * (mask.r-.5);
                float acrossLip = delta + .09 + wriggle;
                half lipFoam = input.breaker.w * exp2(-13.0 * acrossLip * acrossLip);
                float stage = input.breaker.y;
                half collapse = smoothstep(.40, .86, stage);
                float sheetCenter = -.64 - 1.02 * collapse + .22 * sin(.96*input.movedOS.x + .72*time);
                float sheetU = (delta - sheetCenter) / lerp(.44, 1.35, collapse);
                half sheetLife = smoothstep(.37, .65, stage) * (1.0-smoothstep(.82, 1.12, stage));
                half lace = saturate(.46 + .44 * mask.r + .20 * sin(1.46*input.movedOS.x + .52*delta + .6*time));
                half sheetFoam = sheetLife * exp2(-1.38 * sheetU * sheetU) * lace;
                half foam = saturate(input.wave.x + lipFoam + sheetFoam);
                half threshold = lerp(.94h, .31h, foam);
                half cover = smoothstep(.014h, .41h, foam);
                half edge = cover * smoothstep(threshold-maskWidth, threshold+maskWidth, mask.g);
                half core = cover * smoothstep(threshold+.09h-maskWidth, threshold+.09h+maskWidth, mask.g);
                water = lerp(water, LinearPaint(_FoamEdge.rgb), lerp(restEdge, edge, strength));
                water = lerp(water, LinearPaint(_FoamCore.rgb), lerp(restCore, core, strength));

                Light sun = GetMainLight();
                half diffuse = saturate(dot(normalize(input.normalWS), sun.direction));
                half3 sunTint = sun.color / max(max(sun.color.r, max(sun.color.g, sun.color.b)), .001h);
                half3 color = water * (half3(.54h,.60h,.68h) + .60h * diffuse * sunTint);
                if (_NightAmount > 0.0)
                {
                    half coast = 1.0h - smoothstep(12.0, 36.0, depth);
                    half3 nightWater = lerp(half3(.006h, .018h, .051h), half3(.012h, .057h, .088h), coast);
                    nightWater *= .73h + .40h * mask.r + .14h * diffuse;
                    nightWater += half3(.008h, .032h, .043h) * saturate(seaFace + brightLip + .30h * input.wave.y);
                    nightWater += half3(.28h, .46h, .61h) * MoonReflection(input.movedOS, time);
                    nightWater = lerp(nightWater, half3(.080h, .170h, .235h), lerp(restEdge, edge, strength));
                    nightWater = lerp(nightWater, half3(.245h, .355h, .465h), lerp(restCore, core, strength));
                    color = lerp(color, nightWater, _NightAmount);
                }
                #if defined(UNITY_COLORSPACE_GAMMA)
                    color = LinearToSRGB(color);
                #endif
                return half4(MixFog(color, input.shoalAndFog.y), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            half4 DepthFragment(DepthVaryings input) : SV_Target
            {
                ClipWaterDepth(input);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment WaterDepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GBufferOutput.hlsl"
            void WaterDepthNormalsFragment(DepthVaryings input, out half4 normal : SV_Target0
                #ifdef _WRITE_RENDERING_LAYERS
                    , out uint layers : SV_Target1
                #endif
            )
            {
                ClipWaterDepth(input);
                normal = half4(PackGBufferNormal(NormalizeNormalPerPixel(input.normalWS)), 0);
                #ifdef _WRITE_RENDERING_LAYERS
                    layers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
}
