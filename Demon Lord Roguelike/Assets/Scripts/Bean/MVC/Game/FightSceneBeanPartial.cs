using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public partial class FightSceneBean
{
    #region 场景资源

    /// <summary>配置是否指向战斗场景目录内的编辑器测试专用预制体。</summary>
    public bool IsEditorBattleTestScene()
    {
        return !string.IsNullOrEmpty(name_res) && System.IO.Path.GetDirectoryName(name_res) == "EditorTests";
    }

    #endregion

    #region 雾配置

    /// <summary>
    /// 是否配置了雾（fog 字段为空表示不开启雾）
    /// </summary>
    public bool HasFog => !string.IsNullOrEmpty(fog);

    /// <summary>
    /// 解析雾配置字符串（形如 Color:#CEF9FF&Start:8&End:20&Mode:Linear）
    /// </summary>
    /// <param name="fogColor">解析出的雾颜色</param>
    /// <param name="startDistance">线性雾起始距离（此距离内清晰）</param>
    /// <param name="endDistance">线性雾终止距离（超过则全被雾遮住）</param>
    /// <param name="fogMode">雾模式（Linear/Exponential/ExponentialSquared）</param>
    /// <returns>是否解析成功（配置为空返回 false）</returns>
    public bool GetFogParams(out Color fogColor, out float startDistance, out float endDistance, out FogMode fogMode)
    {
        fogColor = Color.white;
        startDistance = 0f;
        endDistance = 100f;
        fogMode = FogMode.Linear;
        if (string.IsNullOrEmpty(fog)) return false;
        //复用框架通用拆解：按 ':' 与 '&' 拆成 Dictionary<string,string>
        var dic = fog.SplitForDictionary();
        if (dic.TryGetValue("Color", out var colorStr)) ColorUtility.TryParseHtmlString(colorStr, out fogColor);
        if (dic.TryGetValue("Start", out var startStr)) float.TryParse(startStr, out startDistance);
        if (dic.TryGetValue("End", out var endStr)) float.TryParse(endStr, out endDistance);
        if (dic.TryGetValue("Mode", out var modeStr) && !Enum.TryParse(modeStr, true, out fogMode)) fogMode = FogMode.Linear;
        return true;
    }

    #endregion

    #region 体积雾配置

    /// <summary>
    /// 是否配置了体积雾（volumetric_fog 字段为空表示不开启体积雾）
    /// </summary>
    public bool HasVolumetricFog => !string.IsNullOrEmpty(volumetric_fog);

    /// <summary>
    /// 解析体积雾配置字符串（形如 Distance:48&Density:0.06&Tint:#B8CCFF&Scattering:0.05&Anisotropy:0.5&Attenuation:96&BaseHeight:0&MaxHeight:12&MainLight:1&AdditionalLight:1，缺省键回退默认值）
    /// </summary>
    /// <param name="fogParams">解析出的体积雾参数</param>
    /// <returns>是否解析成功（配置为空返回 false）</returns>
    public bool GetVolumetricFogParams(out VolumetricFogParamsBean fogParams)
    {
        fogParams = new VolumetricFogParamsBean();
        if (string.IsNullOrEmpty(volumetric_fog)) return false;
        //复用框架通用拆解：按 ':' 与 '&' 拆成 Dictionary<string,string>
        var dic = volumetric_fog.SplitForDictionary();
        if (dic.TryGetValue("Distance", out var strDistance)) float.TryParse(strDistance, out fogParams.distance);
        if (dic.TryGetValue("Density", out var strDensity)) float.TryParse(strDensity, out fogParams.density);
        if (dic.TryGetValue("Tint", out var strTint)) ColorUtility.TryParseHtmlString(strTint, out fogParams.tint);
        if (dic.TryGetValue("Scattering", out var strScattering)) float.TryParse(strScattering, out fogParams.scattering);
        if (dic.TryGetValue("Anisotropy", out var strAnisotropy)) float.TryParse(strAnisotropy, out fogParams.anisotropy);
        if (dic.TryGetValue("Attenuation", out var strAttenuation)) float.TryParse(strAttenuation, out fogParams.attenuationDistance);
        if (dic.TryGetValue("BaseHeight", out var strBaseHeight)) float.TryParse(strBaseHeight, out fogParams.baseHeight);
        if (dic.TryGetValue("MaxHeight", out var strMaxHeight)) float.TryParse(strMaxHeight, out fogParams.maximumHeight);
        //灯光贡献配 1=强制开 0=强制关，缺省=不处理（保持 profile 原值）
        if (dic.TryGetValue("MainLight", out var strMainLight)) fogParams.mainLightContribution = strMainLight == "1";
        if (dic.TryGetValue("AdditionalLight", out var strAdditionalLight)) fogParams.additionalLightContribution = strAdditionalLight == "1";
        return true;
    }

    #endregion

    #region 环境光配置

    /// <summary>
    /// 是否配置了环境光颜色（ambient_light 字段为空表示不修改全局环境光）
    /// </summary>
    public bool HasAmbientLight => !string.IsNullOrEmpty(ambient_light);

    /// <summary>
    /// 解析环境光颜色（形如 #364863）；未配置或解析失败时回退白色
    /// </summary>
    /// <returns>环境光颜色</returns>
    public Color GetAmbientLightColor()
    {
        Color color = Color.white;
        if (string.IsNullOrEmpty(ambient_light)) return color;
        ColorUtility.TryParseHtmlString(ambient_light, out color);
        return color;
    }

    #endregion

    #region 场景细节预制

    /// <summary>
    /// 是否配置了场景细节预制（details 字段为空表示该场景没有细节预制，加载时整个 Details 节点隐藏）
    /// </summary>
    public bool HasDetails => !string.IsNullOrEmpty(details);

    #endregion

    #region 环境音配置

    /// <summary>
    /// 是否配置了环境音（environment_sound 为 AudioInfo 表 id，0=不播放；播放走 AudioHandler.PlayEnvironment 循环通道）
    /// </summary>
    public bool HasEnvironmentSound => environment_sound > 0;

    #endregion

    #region 景深配置

    /// <summary>
    /// 是否配置了景深（depth_of_field 字段为空表示使用默认景深参数）
    /// </summary>
    public bool HasDepthOfField => !string.IsNullOrEmpty(depth_of_field);

    /// <summary>
    /// 解析景深配置字符串（形如 mode:Bokeh&length:130&aperture:12，缺省键回退默认值 Bokeh/180/12）
    /// </summary>
    /// <param name="mode">景深模式（Bokeh/Gaussian）</param>
    /// <param name="focalLength">焦距（毫米），值越大景深越浅</param>
    /// <param name="aperture">光圈（f 值），值越小景深越浅</param>
    /// <returns>是否解析成功（配置为空返回 false）</returns>
    public bool GetDepthOfFieldParams(out DepthOfFieldMode mode, out float focalLength, out float aperture)
    {
        mode = DepthOfFieldMode.Bokeh;
        focalLength = 180f;
        aperture = 12f;
        if (string.IsNullOrEmpty(depth_of_field)) return false;
        //复用框架通用拆解：按 ':' 与 '&' 拆成 Dictionary<string,string>
        var dic = depth_of_field.SplitForDictionary();
        if (dic.TryGetValue("mode", out var strMode) && !Enum.TryParse(strMode, true, out mode)) mode = DepthOfFieldMode.Bokeh;
        if (dic.TryGetValue("length", out var strLength)) float.TryParse(strLength, out focalLength);
        if (dic.TryGetValue("aperture", out var strAperture)) float.TryParse(strAperture, out aperture);
        return true;
    }

    /// <summary>读取 Gaussian 远景的起止深度（米）和最大模糊半径，三项完整有效时才覆盖 Volume。</summary>
    public bool TryGetGaussianDepthOfField(out float start, out float end, out float radius)
    {
        start = end = radius = 0f;
        if (!HasDepthOfField) return false;
        var values = depth_of_field.SplitForDictionary();
        return values.TryGetValue("mode", out var mode)
            && string.Equals(mode, nameof(DepthOfFieldMode.Gaussian), StringComparison.OrdinalIgnoreCase)
            && values.TryGetValue("start", out var startText)
            && float.TryParse(startText, NumberStyles.Float, CultureInfo.InvariantCulture, out start)
            && values.TryGetValue("end", out var endText)
            && float.TryParse(endText, NumberStyles.Float, CultureInfo.InvariantCulture, out end)
            && values.TryGetValue("radius", out var radiusText)
            && float.TryParse(radiusText, NumberStyles.Float, CultureInfo.InvariantCulture, out radius)
            && start >= 0f && end > start && end <= float.MaxValue && radius >= 0.5f && radius <= 1.5f;
    }

    #endregion

    #region 天空盒旋转

    /// <summary>
    /// 解析天空盒旋转角度（形如 "-15,0,0"，逗号分隔的 X,Y,Z 欧拉角）；未配置则回退默认 (0,0,0)
    /// </summary>
    /// <returns>天空盒的三轴旋转欧拉角</returns>
    public Vector3 GetSkyboxRotate()
    {
        Vector3 rotate = Vector3.zero;//未配置时默认零旋转
        if (string.IsNullOrEmpty(skybox_rotate)) return rotate;
        var arr = skybox_rotate.Split(',');
        if (arr.Length > 0) float.TryParse(arr[0], out rotate.x);
        if (arr.Length > 1) float.TryParse(arr[1], out rotate.y);
        if (arr.Length > 2) float.TryParse(arr[2], out rotate.z);
        return rotate;
    }

    #endregion

    #region 镜头移动限制配置

    //默认值使用实际相机世界坐标，不是镜头锚点坐标
    private const float DEFAULT_CAMERA_WORLD_X_MIN = 3f;
    private const float DEFAULT_CAMERA_WORLD_X_MAX = 8f;
    private const float DEFAULT_CAMERA_WORLD_Z_MIN = -4.5f;
    private const float DEFAULT_CAMERA_WORLD_Z_MAX = -1f;

    /// <summary>
    /// 获取实际相机世界 X/Z 移动范围；空场景、空配置或未配置轴分别回退默认 X=(3,8)、Z=(-4.5,-1)。
    /// </summary>
    /// <param name="fightScene">当前战斗场景配置，null 时全部使用默认值</param>
    /// <param name="cameraWorldXLimit">实际相机世界 X 的最小值和最大值</param>
    /// <param name="cameraWorldZLimit">实际相机世界 Z 的最小值和最大值</param>
    public static void GetCameraMoveLimit(FightSceneBean fightScene, out Vector2 cameraWorldXLimit, out Vector2 cameraWorldZLimit)
    {
        cameraWorldXLimit = new Vector2(DEFAULT_CAMERA_WORLD_X_MIN, DEFAULT_CAMERA_WORLD_X_MAX);
        cameraWorldZLimit = new Vector2(DEFAULT_CAMERA_WORLD_Z_MIN, DEFAULT_CAMERA_WORLD_Z_MAX);
        if (fightScene == null || string.IsNullOrWhiteSpace(fightScene.camera_move_limit)) return;
        var dic = fightScene.camera_move_limit.SplitForDictionary();
        if (dic.TryGetValue("x", out string xData) && TryParseCameraMoveAxisLimit(xData, out Vector2 xLimit)) cameraWorldXLimit = xLimit;
        if (dic.TryGetValue("z", out string zData) && TryParseCameraMoveAxisLimit(zData, out Vector2 zLimit)) cameraWorldZLimit = zLimit;
    }

    /// <summary>
    /// 解析单轴镜头移动范围（格式 min,max）；空值、非法数值或上下限倒置时返回 false。
    /// </summary>
    /// <param name="value">单轴范围配置字符串</param>
    /// <param name="limit">解析出的最小值和最大值</param>
    /// <returns>是否解析成功</returns>
    private static bool TryParseCameraMoveAxisLimit(string value, out Vector2 limit)
    {
        limit = Vector2.zero;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var values = value.Split(',');
        if (values.Length != 2) return false;
        bool minValid = float.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float min);
        bool maxValid = float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float max);
        if (!minValid || !maxValid || float.IsNaN(min) || float.IsInfinity(min) || float.IsNaN(max) || float.IsInfinity(max) || min > max) return false;
        limit = new Vector2(min, max);
        return true;
    }

    #endregion

    #region 道路透明度配置

    /// <summary>
    /// 获取道路透明度（road_alpha 取值 0~1；未配置或非法值时回退默认 0.5）
    /// </summary>
    /// <returns>道路透明度</returns>
    public float GetRoadAlpha()
    {
        //空配置/旧数据读出为 0 时回退默认 0.5，避免道路全透明不可见
        if (road_alpha <= 0) return 0.5f;
        return road_alpha;
    }

    #endregion
}
public partial class FightSceneCfg
{
    #region 旧场景编号迁移
    /// <summary>将独立号段启用前保存的场景 ID 转为当前编号。</summary>
    public static long MigrateLegacySceneId(long sceneId)
    {
        return sceneId switch
        {
            30003 => 100001,
            30005 => 110001,
            30006 => 120001,
            _ => sceneId,
        };
    }
    #endregion
}

/// <summary>
/// 体积雾参数（由 FightSceneBean.volumetric_fog 配置串解析而来；数值默认值与 VolumeHandler.SetVolumetricFog 参数默认值一致，配置缺省键即回退这些值）
/// </summary>
public class VolumetricFogParamsBean
{
    /// <summary>雾渲染的最大距离，值越大远处越浑浊看不清</summary>
    public float distance = 64f;
    /// <summary>雾浓度（0~1），越大越浓越看不清远处</summary>
    public float density = 0.2f;
    /// <summary>雾染色（主光散射部分的颜色，森林可偏冷青绿/灰白）</summary>
    public Color tint = Color.white;
    /// <summary>主光散射强度（0~1），越大朦胧辉光越亮</summary>
    public float scattering = 0.15f;
    /// <summary>散射各向异性（-1~1），正值朝光源方向更亮（穿林光柱/丁达尔感）</summary>
    public float anisotropy = 0.4f;
    /// <summary>光随距离衰减的距离，值越小画面越暗</summary>
    public float attenuationDistance = 128f;
    /// <summary>雾达到设定浓度的世界高度</summary>
    public float baseHeight = 0f;
    /// <summary>雾浓度衰减为 0 的世界高度（此高度以上无雾）</summary>
    public float maximumHeight = 50f;
    /// <summary>主光散射贡献开关（null=不处理保持 profile 原值；体积光柱需显式 true 防 profile 被改）</summary>
    public bool? mainLightContribution = null;
    /// <summary>额外灯散射贡献开关（null=不处理；月光柱等 VolumetricAdditionalLight 聚光灯必须 true 才参与散射）</summary>
    public bool? additionalLightContribution = null;
}
