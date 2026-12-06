using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 后处理/环境渲染 Handler（游戏层 partial）：按游戏场景初始化环境参数 + 第三方体积雾(URP Volumetric Fog)。
/// 引擎原生能力(景深/内置雾)见框架层同名 partial。
/// </summary>
public partial class VolumeHandler
{
    #region 场景初始化

    /// <summary>
    /// 初始化数据
    /// </summary>
    public void InitData(GameSceneTypeEnum gameSceneType)
    {
        GameConfigBean gameConfig = GameDataHandler.Instance.manager.GetGameConfig();
        //体积雾默认关闭，只有需要的场景（如领奖）才显式开启
        SetVolumetricFogActive(false);
        switch (gameSceneType)
        {
            case GameSceneTypeEnum.BaseMain:
                SetDepthOfField(DepthOfFieldMode.Bokeh, 5, 140, 10);
                break;
            case GameSceneTypeEnum.BaseGaming:
                float disFollowBase = CameraHandler.Instance.GetDistanceFollow(CameraHandler.Instance.manager.cm_Base);
                //focalLength 由 200 长焦降到 140，加厚景深：水面/池底整片近景清晰，仅远景柔化(避免水下地面失焦)
                SetDepthOfField(DepthOfFieldMode.Bokeh, disFollowBase, 140, 20);
                break;
            case GameSceneTypeEnum.Fight:
                float disFollowFight = CameraHandler.Instance.GetDistanceFollow(CameraHandler.Instance.manager.cm_Fight);
                //景深参数读战斗场景表 depth_of_field 配置（未配置回退默认 Bokeh/180/12）
                DepthOfFieldMode fightDofMode = DepthOfFieldMode.Bokeh;
                float fightFocalLength = 180f;
                float fightAperture = 12f;
                var fightData = (GameHandler.Instance.manager.gameLogic as GameFightLogic)?.fightData;
                if (fightData != null)
                {
                    var fightSceneData = FightSceneCfg.GetItemData(fightData.fightSceneId);
                    if (fightSceneData != null && fightSceneData.HasDepthOfField)
                        fightSceneData.GetDepthOfFieldParams(out fightDofMode, out fightFocalLength, out fightAperture);
                }
                SetDepthOfField(fightDofMode, disFollowFight, fightFocalLength, fightAperture);
                break;
            case GameSceneTypeEnum.RewardSelect:
                SetDepthOfField(DepthOfFieldMode.Bokeh, 15, 150, 10);
                SetVolumetricFogForRewardSelect();
                break;
            case GameSceneTypeEnum.DoomCouncil:
                float disFollowDoomCouncil = CameraHandler.Instance.GetDistanceFollow(CameraHandler.Instance.manager.cm_Base);
                SetDepthOfField(DepthOfFieldMode.Bokeh, disFollowDoomCouncil * 1.5f, 200, 20);
                break;
            default:
                SetDepthOfField(DepthOfFieldMode.Bokeh, 4, 140, 10);
                break;
        }
    }

    #endregion

    #region 战斗远景景深

    /// <summary>当前场地临时接管的高斯参数，离场时恢复其原值和覆盖开关。</summary>
    private System.Action restoreFightGaussianDepthOfField;

    /// <summary>将战斗表中的 Gaussian 距离和半径应用到运行时 Volume 副本。</summary>
    public void ApplyFightGaussianDepthOfField(FightSceneBean scene)
    {
        RestoreFightGaussianDepthOfField();
        if (!scene.TryGetGaussianDepthOfField(out float start, out float end, out float radius)) return;
        var depth = manager.depthOfField;
        var originalStart = (depth.gaussianStart.value, depth.gaussianStart.overrideState);
        var originalEnd = (depth.gaussianEnd.value, depth.gaussianEnd.overrideState);
        var originalRadius = (depth.gaussianMaxRadius.value, depth.gaussianMaxRadius.overrideState);
        restoreFightGaussianDepthOfField = () =>
        {
            (depth.gaussianStart.value, depth.gaussianStart.overrideState) = originalStart;
            (depth.gaussianEnd.value, depth.gaussianEnd.overrideState) = originalEnd;
            (depth.gaussianMaxRadius.value, depth.gaussianMaxRadius.overrideState) = originalRadius;
        };
        depth.gaussianStart.Override(start);
        depth.gaussianEnd.Override(end);
        depth.gaussianMaxRadius.Override(radius);
    }

    /// <summary>战斗场地卸载或重新应用参数时，归还之前的 Gaussian 参数。</summary>
    public void RestoreFightGaussianDepthOfField()
    {
        restoreFightGaussianDepthOfField?.Invoke();
        restoreFightGaussianDepthOfField = null;
    }

    #endregion

    #region 体积雾 Volumetric Fog（第三方 URP Volumetric Fog）

    /// <summary>
    /// 设置体积雾参数（第三方 URP Volumetric Fog）
    /// </summary>
    /// <param name="distance">雾渲染的最大距离，值越大远处越浑浊看不清</param>
    /// <param name="density">雾浓度（0~1），越大越浓越看不清远处</param>
    /// <param name="tint">雾染色（主光散射部分的颜色，森林可偏冷青绿/灰白）</param>
    /// <param name="scattering">主光散射强度（0~1），越大朦胧辉光越亮</param>
    /// <param name="anisotropy">散射各向异性（-1~1），正值朝光源方向更亮（穿林光柱/丁达尔感）</param>
    /// <param name="attenuationDistance">光随距离衰减的距离，值越小画面越暗</param>
    /// <param name="baseHeight">雾达到设定浓度的世界高度</param>
    /// <param name="maximumHeight">雾浓度衰减为 0 的世界高度（此高度以上无雾）</param>
    /// <param name="isActive">是否开启体积雾</param>
    /// <param name="mainLightContribution">主光散射贡献开关（null=不处理保持 profile 原值；体积光柱需显式 true 防 profile 被改）</param>
    /// <param name="additionalLightContribution">额外灯散射贡献开关（null=不处理；月光柱等 VolumetricAdditionalLight 聚光灯必须 true 才参与散射）</param>
    public void SetVolumetricFog(float distance, float density, Color tint, float scattering = 0.15f, float anisotropy = 0.4f, float attenuationDistance = 128f, float baseHeight = 0f, float maximumHeight = 50f, bool isActive = true, bool? mainLightContribution = null, bool? additionalLightContribution = null)
    {
        var volumetricFog = manager.volumetricFog;
        if (volumetricFog == null) return;
        volumetricFog.distance.overrideState = true;
        volumetricFog.distance.value = distance;
        volumetricFog.density.overrideState = true;
        volumetricFog.density.value = density;
        volumetricFog.tint.overrideState = true;
        volumetricFog.tint.value = tint;
        volumetricFog.scattering.overrideState = true;
        volumetricFog.scattering.value = scattering;
        volumetricFog.anisotropy.overrideState = true;
        volumetricFog.anisotropy.value = anisotropy;
        volumetricFog.attenuationDistance.overrideState = true;
        volumetricFog.attenuationDistance.value = attenuationDistance;
        volumetricFog.baseHeight.overrideState = true;
        volumetricFog.baseHeight.value = baseHeight;
        volumetricFog.maximumHeight.overrideState = true;
        volumetricFog.maximumHeight.value = maximumHeight;
        //灯光贡献为可空参数：null 不处理，非 null 显式 override（防御 profile 资产被改后失效）
        if (mainLightContribution.HasValue)
        {
            volumetricFog.enableMainLightContribution.overrideState = true;
            volumetricFog.enableMainLightContribution.value = mainLightContribution.Value;
        }
        if (additionalLightContribution.HasValue)
        {
            volumetricFog.enableAdditionalLightsContribution.overrideState = true;
            volumetricFog.enableAdditionalLightsContribution.value = additionalLightContribution.Value;
        }
        SetVolumetricFogActive(isActive);
    }

    /// <summary>
    /// 设置领奖场景专用的体积雾参数并开启（沿用领奖场景原有数值）
    /// </summary>
    public void SetVolumetricFogForRewardSelect()
    {
        //领奖场景雾数值：距离64/浓度0.2/白色染色/散射0.15/各向异性0.4/衰减128/高度0~50
        SetVolumetricFog(64f, 0.2f, Color.white, 0.15f, 0.4f, 128f, 0f, 50f, true);
    }

    /// <summary>
    /// 是否开启体积雾
    /// </summary>
    /// <param name="isActive">true 开启体积雾，false 关闭</param>
    public void SetVolumetricFogActive(bool isActive)
    {
        var volumetricFog = manager.volumetricFog;
        if (volumetricFog == null) return;
        volumetricFog.active = isActive;
        volumetricFog.enabled.overrideState = true;
        volumetricFog.enabled.value = isActive;
    }

    #endregion
}
