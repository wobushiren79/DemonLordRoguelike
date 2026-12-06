#ifndef SEADRAKE_WATER_INCLUDED
#define SEADRAKE_WATER_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#include "Assets/FrameWork/Shader/Common/Noise.hlsl"

TEXTURECUBE(_SkyReflection);
SAMPLER(sampler_SkyReflection);

// 对连续噪声求解析斜率，形成有起伏方向、长度各异的浪面。
float2 NoiseSlope(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = Hash21(cell);
    float b = Hash21(cell + float2(1, 0));
    float c = Hash21(cell + float2(0, 1));
    float d = Hash21(cell + 1.0);
    return 6.0 * f * (1.0 - f) * float2(lerp(b - a, d - c, u.y), lerp(c - a, d - b, u.x));
}

// 每个方向单独按屏幕像素跨度淡出，掠射角看过去的碎浪不会形成摩尔纹。
float2 WaveBand(float2 p, float2 along, float2 frequency, float2 travel)
{
    float2 across = float2(-along.y, along.x);
    float2 grid = float2(dot(p, along), dot(p, across)) * frequency + travel;
    float2 footprint = fwidth(grid);
    float weight = 1.0 - smoothstep(0.12, 0.85, max(footprint.x, footprint.y));
    float2 slope = NoiseSlope(grid);
    return weight * (along * (slope.x * frequency.x / frequency.y) + across * slope.y);
}

float3 SeaWaveNormal(float2 world, float t)
{
    float2 p = world * _WaveScale;
    float2 swell = WaveBand(p, float2(0.96, 0.28), float2(0.27, 0.59), t * float2(0.033, -0.12));
    float2 crossed = WaveBand(p + swell * 0.54, float2(0.80, -0.60), float2(0.64, 1.28),
        t * float2(-0.09, -0.24) + 12.5);
    float2 ripple = WaveBand(p + crossed * 0.27, float2(0.88, 0.475), float2(1.58, 3.12),
        t * float2(0.15, -0.38) - 19.8);
    float2 slope = 0.27 * swell + 0.19 * crossed + 0.13 * ripple;
    return normalize(float3(-slope.x, 1.0, -slope.y));
}

// 风浪网格与两舷的内圈使用相同衰减，保证水线随同一列来浪抬落。
static const float HullSwellWeight = 26.0 / 255.0;

// 三组不同波长的交叉涌浪。返回高度和世界 XZ 方向斜率，使浪体、反光与浪尖同相。
float3 StormSwell(float2 p, float t)
{
    const float2 primary = float2(0.158, 0.306);
    const float2 crossSea = float2(-0.438, 0.272);
    const float2 groundSwell = float2(0.058, 0.108);
    const float2 bend = float2(-0.062, 0.043);
    float sw, cw;
    sincos(dot(p, bend) - 0.25 * t, sw, cw);
    float3 phase = float3(dot(p, primary) + 1.13 * t + 0.57 * sw,
        dot(p, crossSea) + 1.47 * t - 0.32 * sw + 2.1, dot(p, groundSwell) + 0.68 * t - 1.7);
    float3 s, c;
    sincos(phase, s, c);
    float h = dot(s, float3(0.60, 0.26, 0.17)) + 0.12 * (s.x * s.x - 0.5);
    float2 slope = (0.60 + 0.24 * s.x) * c.x * (primary + 0.57 * cw * bend)
        + 0.26 * c.y * (crossSea - 0.32 * cw * bend) + 0.17 * c.z * groundSwell;
    return float3(h, slope);
}

float StormWhitecaps(float2 p, float t, float height, float amplitude, float pixelSize)
{
    float2 drift = p + t * float2(1.35, 2.15);
    float breakup = ValueNoise2D(drift * 0.28);
    float2 strands = float2(dot(drift, float2(0.87, -0.49)), dot(drift, float2(0.49, 0.87)));
    float foam = ValueNoise2D(strands * float2(0.56, 1.65) + 1.5 * breakup);
    foam = lerp(foam, 0.5, smoothstep(0.18, 0.85, pixelSize));
    float head = smoothstep(0.38, 0.83, height + 0.35 * (breakup - 0.5));
    return head * head * smoothstep(0.13, 0.64, amplitude) * (0.18 + 0.65 * foam);
}

float EyeDepth(float raw)
{
    return IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
}

// 在实际受光面上投射两列相交的弯曲光纹，船壳和沙底随各自深度产生视差。
float CausticLight(float2 bottom, float t, float footprint)
{
    float2 p = bottom * 1.23;
    p += 2.4 * float2(ValueNoise2D(p * 0.38 + t * 0.11), ValueNoise2D(p * 0.47 - t * 0.08 + 7.1));
    float a = sin(p.x * 2.23 + sin(p.y * 1.26 + t * 0.51) + t * 0.36);
    float b = cos(p.y * 2.04 + sin(p.x * 1.38 - t * 0.33) - t * 0.28);
    float edge = abs(a + 0.82 * b);
    float patch = ValueNoise2D(bottom * 0.41 + t * float2(0.05, -0.03));
    float width = lerp(0.32, 0.21, _SunlitClarity);
    float blur = min(0.26, footprint * 1.3) * _SunlitClarity;
    float intensity = (1.0 - smoothstep(0.045, width + blur, edge)) * width / (width + blur);
    return intensity * smoothstep(lerp(0.18, 0.32, _SunlitClarity), 0.82, patch);
}

half3 ShadeSeadrakeWater(float3 pos, float4 positionCS, float3 normal, float oceanTime, float refractionScale,
    float stormAmplitude, out float gap)
{
    float stormHeight = 0.0;
    UNITY_BRANCH
    if (stormAmplitude > 0.0)
    {
        float3 swell = StormSwell(pos.xz, oceanTime);
        stormHeight = swell.x;
        normal = normalize(float3(normal.x - normal.y * swell.y * stormAmplitude, normal.y,
            normal.z - normal.y * swell.z * stormAmplitude));
    }
    float3 view = GetWorldSpaceNormalizeViewDir(pos);
    float eye = -TransformWorldToView(pos).z;
    float2 uv = GetNormalizedScreenSpaceUV(positionCS);
    float raw = SampleSceneDepth(uv);
    gap = max(0.0, EyeDepth(raw) - eye);

    // 折射越过船舷轮廓时退回当前像素，防止把水面以上的甲板拖进水里。
    float2 normalVS = TransformWorldToViewDir(normal - float3(0, 1, 0), false).xy;
    normalVS.y *= _ProjectionParams.x;
    float2 bentUV = saturate(uv + normalVS * float2(_ScaledScreenParams.y / _ScaledScreenParams.x, 1)
        * (_Refraction * refractionScale) * saturate(gap) * saturate(18.0 / max(eye, 0.01)));
    float bentRaw = SampleSceneDepth(bentUV);
    float bentEye = EyeDepth(bentRaw);
    float bentDevice = bentRaw;
    #if !UNITY_REVERSED_Z
        bentDevice = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, bentDevice);
    #endif
    float3 bentPosition = ComputeWorldSpacePosition(bentUV, bentDevice, UNITY_MATRIX_I_VP);
    float useBent = step(eye + 0.02, bentEye) * step(bentPosition.y, pos.y + 0.04);
    float2 sampleUV = lerp(uv, bentUV, useBent);
    float backgroundEye = lerp(EyeDepth(raw), bentEye, useBent);
    float rayScale = IsPerspectiveProjection() ? distance(GetCameraPositionWS(), pos) / max(eye, 0.01) : 1.0;
    float path = max(0.0, backgroundEye - eye) * rayScale;
    float3 bottom = lerp(pos - view * path, bentPosition, useBent);
    float thickness = max(0.0, pos.y - bottom.y);
    float hasBottom = 1.0 - step(_ProjectionParams.z * 0.999, backgroundEye);
    float clearShelf = _SunlitClarity * hasBottom * (1.0 - smoothstep(38.0, 106.0, eye));
    float opticalPath = path;
    UNITY_BRANCH
    if (_SunlitClarity > 0.0)
    {
        // 掠射光进入水后折向下方。用实际水层厚度估计光程，深处与天际线仍然吸光。
        float3 underwaterRay = refract(-view, faceforward(normal, -view, normal), 1.0 / 1.333);
        float refractedPath = thickness / max(0.35, -underwaterRay.y);
        opticalPath = lerp(path, min(refractedPath, path), 0.87 * clearShelf);
    }
    float3 transmission = hasBottom * exp2(-opticalPath * float3(2.65, 1.13, 0.62) / _Clarity);

    float facing = saturate(dot(normal, view));
    float swellLight = saturate(0.53 + dot(normal.xz, float2(-0.78, 0.95)));
    float2 worldPixel = fwidth(pos.xz);
    float pixelSize = max(worldPixel.x, worldPixel.y);
    float colorPatch = ValueNoise2D(pos.xz * 0.20 + oceanTime * float2(0.034, -0.065));
    colorPatch = lerp(colorPatch, 0.5, smoothstep(0.65, 3.5, pixelSize));
    float bodyLight = smoothstep(0.06, 0.94, swellLight + (colorPatch - 0.5) * 0.35);
    half3 water = lerp(_DeepColor.rgb, _OceanColor.rgb, bodyLight);
    water = lerp(water, _DistanceColor.rgb, 0.48 * smoothstep(48.0, 170.0, eye));

    float causticScale = lerp(1.0, 0.37, _SunlitClarity);
    float2 receiver = (bottom.xz + bottom.y * float2(0.32, 0.18)) * causticScale;
    float2 receiverPixel = fwidth(receiver);
    float footprint = lerp(pixelSize * backgroundEye / max(eye, 0.01),
        0.77 * max(receiverPixel.x, receiverPixel.y), _SunlitClarity);
    // 无底的远海透光量趋零。只在仍能透视的区域采样背景与计算水下光纹。
    UNITY_BRANCH
    if (transmission.b > 0.012)
    {
        // 放宽晴天焦散的世界尺度，使正式战斗镜头仍能看见投射在沙底的光纹。
        float light = CausticLight(receiver, oceanTime, footprint);
        light *= 1.0 - smoothstep(0.09, 0.44, footprint);
        half3 bed = SampleSceneColor(sampleUV);
        // 日光下行到沙底时已损失一部分红绿光；再沿着折射光路返回镜头。
        bed *= exp2(-min(thickness, 16.0) * clearShelf * float3(0.24, 0.075, 0.012));
        // 浅海沙纹既受直射阳光，也接到穿过水层的蓝绿天光。
        float skyFill = clearShelf * smoothstep(0.1, 2.0, thickness) * exp2(-0.09 * thickness);
        bed += skyFill * (bed * half3(0.02, 0.08, 0.14) + half3(0.0, 0.025, 0.075));
        bed += _Caustics * light * smoothstep(0.03, 0.6, opticalPath)
            * (bed + half3(0.04, 0.20, 0.25)) * (1.0 + 0.25 * clearShelf);
        water = lerp(water, bed, transmission);
    }

    // 掠射角越小，越多的晴空落在朝向镜头的浪面上。
    float3 reflected = reflect(-view, normal);
    reflected.y = max(reflected.y, 0.025);
    half3 sky = SAMPLE_TEXTURECUBE_BIAS(_SkyReflection, sampler_SkyReflection, reflected, 0.8).rgb * _ReflectionTint.rgb * _ReflectionExposure;
    float fresnel = 0.045 + 0.56 * pow(1.0 - facing, 4.0);
    fresnel *= 1.0 - 0.34 * clearShelf;
    water = lerp(water, lerp(_CrestColor.rgb, sky, 0.72), fresnel);

    Light sun = GetMainLight();
    float3 halfway = SafeNormalize(view + sun.direction);
    float sunDot = saturate(dot(normal, halfway));
    float crest = smoothstep(0.62, 0.93, swellLight);
    float glint = pow(sunDot, 82.0) * 1.4 + crest * crest * lerp(0.20, 0.85, colorPatch);
    water += _FoamColor.rgb * sun.color * (_Sparkle * glint);

    UNITY_BRANCH
    if (stormAmplitude > HullSwellWeight)
        water = lerp(water, _FoamColor.rgb, StormWhitecaps(pos.xz, oceanTime, stormHeight, stormAmplitude, pixelSize));
    return water;
}

#endif
