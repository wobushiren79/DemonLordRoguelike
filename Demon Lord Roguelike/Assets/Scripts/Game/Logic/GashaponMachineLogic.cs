using DG.Tweening;
using Spine.Unity;
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using System.Threading.Tasks;
using Unity.Cinemachine;
using UnityEngine;

[Serializable]
public class GashaponMachineLogic : BaseGameLogic
{
    public GashaponMachineBean gashaponMachineData;

    //展示吐蛋的间隔
    public float timeForAnimShowEggInterval = 0.2f;

    //场景预制
    public ScenePrefabForBase scenePrefab;

    //蛋预制
    public List<GameObject> listEggObjPool = new List<GameObject>();


    //所有生成数据
    public List<GashaponItemBean> listGashaponData = new List<GashaponItemBean>();
    //所有生成数据
    public List<GameObject> listEggObj = new List<GameObject>();
    //当前破碎的index
    public int currentBreakIndex = 0;

    public bool isRegisterEvent = false;
    private bool isPreparingBatch;
    private readonly List<GashaponEggView> eggViews = new();
    private GTaskCancel presentation;
    private Tween impact;
    private bool revealing;
    private int batchVersion;

    //蛋的模型子层级名字
    public string eggChildFbxName = "Egg_1";
    //蛋的渲染子层级名字
    public string eggChildRendererName = "Renderer";
    //蛋预制的资源路径
    public string pathForEggPrefab = "Assets/LoadResources/Common/Gashapon_1.prefab";

    #region 孕育流程
    /// <summary>
    /// 整批生成及提交成功后进入破壳演出，失败时保留当前商店或上一批的结果界面
    /// </summary>
    public override void PreGame()
    {
        if (isPreparingBatch || gameState == GameStateEnum.Pre)
            return;

        isPreparingBatch = true;
        try
        {
            scenePrefab = WorldHandler.Instance.GetCurrentScenePrefab<ScenePrefabForBase>(GameSceneTypeEnum.BaseGaming);
            if (!TryCreateGashaponBatch(out var rewards, out var spineResources))
                return;

            listGashaponData = rewards;
            currentBreakIndex = 0;
            GameHandler.Instance.manager.gameLogic = this;
            BeginGashaponPresentation(spineResources);
        }
        finally
        {
            isPreparingBatch = false;
        }
    }

    /// <summary>
    /// 初始化当批场景和事件，并在预加载模型后开始展示
    /// </summary>
    private void BeginGashaponPresentation(List<string> spineResources)
    {
        base.PreGame();
        //注册事件
        if (!isRegisterEvent)
        {
            isRegisterEvent = true;
            this.RegisterEvent<GameObject, GashaponItemBean>(EventsInfo.GashaponMachine_ClickBreak, EventForEggBreak);
            this.RegisterEvent(EventsInfo.GashaponMachine_ClickNext, EventForNextEgg);
            this.RegisterEvent(EventsInfo.GashaponMachine_ClickReset, EventForReset);
            this.RegisterEvent(EventsInfo.GashaponMachine_ClickEnd, EventForEnd);
            this.RegisterEvent(EventsInfo.GashaponMachine_ClickShowAll, EventForShowAll);
        }
        InitSceneData();
        VolumeHandler.Instance.SetDepthOfFieldActive(false);
        GashaponSounds.Preload(listGashaponData.Count);
        int version = batchVersion;
        SpineHandler.Instance.PreLoadSkeletonDataAsset(spineResources, _ =>
        {
            if (version == batchVersion && gameState == GameStateEnum.Pre && !presentation.IsCancel)
                StartGame();
        });
    }

    /// <summary>预载结束后，按发放顺序吐出本批的蛋。</summary>
    public override void StartGame()
    {
        base.StartGame();
        _ = ProcessForShowEgg();
    }

    /// <summary>沿用原来的景深恢复和孕育商店返回流程。</summary>
    public override void EndGame()
    {
        base.EndGame();
        VolumeHandler.Instance.SetDepthOfFieldActive(true);
        UIHandler.Instance.OpenUIAndCloseOther<UIGashaponMachine>();
    }


    /// <summary>
    /// 处理场景数据
    /// </summary>
    public void InitSceneData()
    {
        StopPresentation();
        if (presentation == null) presentation = GTask.NewCancel(scenePrefab.gameObject);
        else presentation.Reset();
        //设置摄像头
        CameraHandler.Instance.SetGashaponMachineCamera(int.MaxValue, true);
        //先暂时关闭所有UI
        UIHandler.Instance.CloseAllUI();
    }

    /// <summary>
    /// 在不扣款的情况下生成整批魔物，再一次提交费用和完整结果
    /// </summary>
    private bool TryCreateGashaponBatch(out List<GashaponItemBean> rewards, out List<string> spineResources)
    {
        rewards = null;
        spineResources = null;
        if (gashaponMachineData == null || gashaponMachineData.gashaponNum <= 0
            || gashaponMachineData.listCreatureRandomData.IsNull())
        {
            UIHandler.Instance.ToastHintText(TextHandler.Instance.GetTextById(2000017));
            return false;
        }

        var dataManager = GameDataHandler.Instance.manager;
        if (!dataManager.GetUserData().CheckHasCrystal(gashaponMachineData.payCrystal, isHint: true))
            return false;

        var candidates = gashaponMachineData.listCreatureRandomData;
        int eggNum = gashaponMachineData.gashaponNum;
        rewards = new List<GashaponItemBean>(eggNum);
        spineResources = new List<string>();
        try
        {
            if (scenePrefab == null)
                throw new InvalidOperationException("未找到孕育场景");

            for (int i = 0; i < eggNum; i++)
            {
                var candidate = candidates[UnityEngine.Random.Range(0, candidates.Count)];
                var reward = new GashaponItemBean(candidate.creatureId, candidate);
                rewards.Add(reward);
                var modelInfo = CreatureModelCfg.GetItemData(reward.creatureData.creatureInfo.model_id);
                spineResources.Add(modelInfo.res_name);
                if (!modelInfo.ui_show_spine.IsNull())
                    spineResources.Add(modelInfo.ui_show_spine);
            }
        }
        catch (Exception e)
        {
            LogUtil.LogError($"生成孕育结果失败:{e.Message}");
            UIHandler.Instance.ToastHintText(TextHandler.Instance.GetTextById(2000034));
            return false;
        }

        if (dataManager.TryCommitGashaponBatch(gashaponMachineData.payCrystal, rewards))
            return true;

        UIHandler.Instance.ToastHintText(TextHandler.Instance.GetTextById(2000034));
        return false;
    }

    /// <summary>按购买时的顺序绑定原场景的池化蛋，最后一颗回弹后聚焦第一颗。</summary>
    private async UniTaskVoid ProcessForShowEgg()
    {
        await GTask.Wait(0.18f, presentation);
        int count = listGashaponData.Count;
        var scene = WorldHandler.Instance.GetCurrentScene(GameSceneTypeEnum.BaseGaming);
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                await GTask.Wait(timeForAnimShowEggInterval, presentation);

            if (i == listEggObjPool.Count)
                listEggObjPool.Add(GameHandler.Instance.manager.GetGameObjectSync(pathForEggPrefab));
            var obj = listEggObjPool[i];
            obj.transform.SetParent(scene.transform);
            obj.SetActive(true);
            var view = new GashaponEggView(obj.transform, obj.transform.Find(eggChildFbxName),
                obj.transform.Find(eggChildRendererName).GetComponent<SkeletonAnimation>(), i);
            listEggObj.Add(obj);
            eggViews.Add(view);
            float offset = VectorUtil.GetCenterToTwoSide(0, 1, count, i);
            scenePrefab.AnimForBuildingCoreSpit(timeForAnimShowEggInterval);
            view.Spit(scenePrefab.objBuildingCore.transform.position, offset, count == 1 ? 2 : i,
                i == count - 1 ? () => ProcessForFocusEgg(0) : null);
        }
    }

    /// <summary>换批、结束和场景卸载都取消未完成的演出，不影响本批已保存的结果。</summary>
    private void StopPresentation()
    {
        batchVersion++;
        presentation?.Cancel();
        impact?.Kill();
        foreach (var view in eggViews)
            view.Dispose();
        eggViews.Clear();
        listEggObj.Clear();
        revealing = false;
    }

    /// <summary>
    /// 流程-展示所有蛋
    /// </summary>
    public void ProcessForShowAllEgg()
    {
        //设置摄像头
        GashaponSounds.Focus();
        CameraHandler.Instance.SetGashaponMachineCamera(int.MaxValue, true);
        //打开UI
        var targetUI = UIHandler.Instance.OpenUIAndCloseOther<UIGashaponBreak>();
        targetUI.InitForEnd(listGashaponData);
    }

    /// <summary>
    /// 流程-焦点某一个蛋
    /// </summary>
    public void ProcessForFocusEgg(int targetIndex)
    {
        this.currentBreakIndex = targetIndex;
        //获取列表中第一个蛋
        var targetEggObj = listEggObj[currentBreakIndex];
        var targetEggData = listGashaponData[currentBreakIndex];
        //设置摄像头
        GashaponSounds.Focus();
        var targetCamera = CameraHandler.Instance.SetGashaponBreakCamera(int.MaxValue, true);
        targetCamera.LookAt = targetEggObj.transform;
        targetCamera.Follow = targetEggObj.transform;
        //打开UI
        var targetUI = UIHandler.Instance.OpenUIAndCloseOther<UIGashaponBreak>();
        targetUI.InitForShow(targetEggObj, targetEggData);
        //晃动蛋
        eggViews[currentBreakIndex].Focus();
    }

    /// <summary>
    /// 清理游戏
    /// </summary>
    public override async Task ClearGame()
    {
        StopPresentation();
        //ClearWorldData 先卸载场景再清逻辑，此时摄像头已随场景销毁，仅场景仍在时才需还原（否则报"没有找到对应场景"）
        if (WorldHandler.Instance.GetCurrentScene() != null)
        {
            CameraHandler.Instance.SetGashaponMachineCamera(0, false);
        }
        if (!listEggObjPool.IsNull())
        {
            for (int i = 0; i < listEggObjPool.Count; i++)
            {
                var itemEgg = listEggObjPool[i];
                GameObject.DestroyImmediate(itemEgg);
            }
            listEggObjPool.Clear();
        }
        isRegisterEvent = false;
        await base.ClearGame();
    }
    #endregion

    #region 事件
    /// <summary>
    /// 事件-展示蛋破碎
    /// </summary>
    public void EventForEggBreak(GameObject targetEgg, GashaponItemBean gashaponItemData)
    {
        if (revealing || currentBreakIndex >= eggViews.Count || gashaponItemData != listGashaponData[currentBreakIndex]
            || targetEgg != listEggObj[currentBreakIndex] || gashaponItemData.isBreak)
            return;
        revealing = true;
        bool full = GashaponEggView.HasFullRoll(gashaponItemData.creatureData);
        eggViews[currentBreakIndex].Break(gashaponItemData, full, -1, 0, () =>
        {
            ShakeOnBurst(full);
            revealing = false;
            var ui = UIHandler.Instance.OpenUIAndCloseOther<UIGashaponBreak>();
            ui.InitForBreak(targetEgg, gashaponItemData, full);
        });
    }

    /// <summary>
    /// 事件-下一个蛋
    /// </summary>
    public void EventForNextEgg()
    {
        if (revealing || currentBreakIndex >= eggViews.Count || !listGashaponData[currentBreakIndex].isBreak)
            return;
        //如果已经没有蛋了
        int nextIndex = currentBreakIndex + 1;
        if (nextIndex >= listEggObj.Count)
        {
            ProcessForShowAllEgg();
        }
        else
        {
            ProcessForFocusEgg(nextIndex);
        }
    }

    /// <summary>
    /// 事件-重置
    /// </summary>
    public void EventForReset()
    {
        if (gameState == GameStateEnum.Gaming)
            PreGame();
    }

    /// <summary>
    /// 事件-结束
    /// </summary>
    public void EventForEnd()
    {
        EndGame();
    }

    /// <summary>跳过逐只展示。只打开剩余的蛋，保留满值蓄力，普通蛋间隔 0.14 秒破壳。</summary>
    public void EventForShowAll()
    {
        if (revealing || eggViews.Count != listGashaponData.Count) return;
        revealing = true;
        int pending = 0;
        int index = 0;
        float nextBurst = 0;
        foreach (var data in listGashaponData)
        {
            var view = eggViews[index++];
            if (data.isBreak) continue;
            bool full = GashaponEggView.HasFullRoll(data.creatureData);
            float windup = full ? GashaponEggView.FullWindup : GashaponEggView.QuickWindup;
            float time = Mathf.Max(nextBurst, windup);
            view.Break(data, full, pending++, time - windup, () =>
            {
                if (full) ShakeOnBurst(true);
                if (--pending == 0) _ = FinishShowAll();
            });
            nextBurst = time + 0.14f;
        }
        if (pending == 0)
        {
            revealing = false;
            ProcessForShowAllEgg();
        }
    }

    /// <summary>让最后一只魔物先落位再切回原总览机位。</summary>
    private async UniTaskVoid FinishShowAll()
    {
        await GTask.Wait(0.22f, presentation);
        revealing = false;
        ProcessForShowAllEgg();
    }

    /// <summary>短促增强当前破壳镜头的原有噪声，衰减结束或被打断时恢复预制参数。</summary>
    private void ShakeOnBurst(bool full)
    {
        impact?.Kill();
        var camera = CameraHandler.Instance.GetBaseSceneCamera("CV_GashaponBreak");
        if (camera == null || !camera.TryGetComponent<CinemachineBasicMultiChannelPerlin>(out var noise))
            return;
        float amplitude = noise.AmplitudeGain;
        float frequency = noise.FrequencyGain;
        noise.FrequencyGain = 2.2f;
        impact = DOVirtual.Float(full ? 1.15f : 0.32f, amplitude, full ? 0.23f : 0.11f,
            value => noise.AmplitudeGain = value).SetEase(Ease.OutQuad).SetLink(camera.gameObject).OnKill(() =>
        {
            impact = null;
            if (!noise) return;
            noise.AmplitudeGain = amplitude;
            noise.FrequencyGain = frequency;
        });
    }
    #endregion
}
