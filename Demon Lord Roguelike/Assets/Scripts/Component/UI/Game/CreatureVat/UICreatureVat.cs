
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Unity.Cinemachine;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class UICreatureVat : BaseUIComponent
{
    //当前容器序号
    public int currentIndexVat;
    //场景预制
    public ScenePrefabForBase scenePrefab;
    //摄像头
    public CinemachineCamera vatCamera;

    //当前目标生物
    public List<CreatureBean> listTargetCreatureShow = new List<CreatureBean>();
    public List<CreatureBean> listMaterialCreatureShow = new List<CreatureBean>();

    //当前选中的生物
    public CreatureBean targetCreatureSelect;
    public List<CreatureBean> listMaterialCreatureSelect = new List<CreatureBean>();

    //用户进阶数据
    protected UserAscendDetailsBean userAscendDetails;
    protected Transform targetVat;

    //退出回调(由各打开入口注入,决定退出时的关闭/跳转逻辑):核心入口返回UIBaseCore;场景容器交互返回UIBaseMain
    public Action actionForExit;
    //打开时要切换到的容器序号(由场景容器交互入口注入,使用后复位为0;其他入口保持默认0=第一个容器)
    public int indexVatForOpen;

    //进阶BUFF增益item缓存(实时生成、按需复用)
    protected List<UIViewCreatureVatAscendBuffItem> listAscendBuffItem = new List<UIViewCreatureVatAscendBuffItem>();
    //BUFF增益item一排最多显示数量
    protected const int AscendBuffMaxPerRow = 5;
    //BUFF增益item横向格距(item宽150 + 间隔)
    protected const float AscendBuffCellWidth = 162f;
    //BUFF增益item纵向格距(item高60 + 间隔,多排时排间距100)
    protected const float AscendBuffCellHeight = 100f;

    //升阶前/后卡牌的初始锚点位置与缩放(用于掉落动画的落点,Awake时缓存)
    protected Vector2 advanceCardBeforePos;
    protected Vector2 advanceCardAfterPos;
    protected Vector3 advanceCardBeforeScale = Vector3.one;
    protected Vector3 advanceCardAfterScale = Vector3.one;

    //长按魔晶加速的支付音最小间隔:长按回调每0.1秒触发一次,取 0.15 秒≈隔一次响一次(约每0.2秒一声);直接取 0.2 会因整帧累加的抖动退化成每 0.3 秒
    protected const float AddProgressLongPressSoundInterval = 0.15f;

    /// <summary>缓存原卡片布局和词条模板，绑定长按加速。</summary>
    public override void Awake()
    {
        base.Awake();
        ui_BtnAddProgress_LongPressButton.AddLongEventAction(OnClickLongForAddProgress);
        //缓存升阶前/后卡牌初始位置与缩放(掉落动画的落点)
        if (ui_UIViewCreatureCardItem_BeforeAscend != null)
        {
            advanceCardBeforePos = ui_UIViewCreatureCardItem_BeforeAscend.rectTransform.anchoredPosition;
            advanceCardBeforeScale = ui_UIViewCreatureCardItem_BeforeAscend.rectTransform.localScale;
        }
        if (ui_UIViewCreatureCardItem_AfterAscend != null)
        {
            advanceCardAfterPos = ui_UIViewCreatureCardItem_AfterAscend.rectTransform.anchoredPosition;
            advanceCardAfterScale = ui_UIViewCreatureCardItem_AfterAscend.rectTransform.localScale;
        }
        //BUFF增益item模板仅作原型,隐藏不直接展示(展示项全部用克隆)
        if (ui_UIViewCreatureVatAscendBuffItem != null)
            ui_UIViewCreatureVatAscendBuffItem.gameObject.SetActive(false);
    }

    /// <summary>预热进阶音效，打开原有容器界面。</summary>
    public override void OpenUI()
    {
        base.OpenUI();
        VatAscendSound.Preload();

        this.RegisterEvent<UIViewCreatureCardItem>(EventsInfo.UIViewCreatureCardItem_OnClickSelect, EventForCardClickSelect);
        this.RegisterEvent(EventsInfo.CreatureAscend_AddProgress, EventForRefreshVatProgress);

        //场景实例
        scenePrefab = WorldHandler.Instance.GetCurrentScenePrefab<ScenePrefabForBase>(GameSceneTypeEnum.BaseGaming);
        //获取摄像头
        GameControlHandler.Instance.SetBaseControl(false);
        vatCamera = CameraHandler.Instance.SetCreatureVatCamera(int.MaxValue, true);
        //关闭远景
        VolumeHandler.Instance.SetDepthOfFieldActive(false);
        //设置数据(切换到注入的目标容器,用后复位为默认0)
        SetCurrentVat(indexVatForOpen);
        indexVatForOpen = 0;
        RefreshVatState();
        RefreshVatProgress();
    }

    /// <summary>收回演出层，关闭列表并恢复基地操作。</summary>
    public override void CloseUI()
    {
        StopVatAnimation();
        base.CloseUI();
        listTargetCreatureShow.Clear();
        listMaterialCreatureShow.Clear();
        ui_UIViewCreatureCardList_Target.CloseUI();
        ui_UIViewCreatureCardList_Material.CloseUI();
        //隐藏所有进阶BUFF增益item
        HideAllAscendBuffItems();
        //设置展示vat
        scenePrefab.BuildingVatShow(-1);
        //关闭远景
        VolumeHandler.Instance.SetDepthOfFieldActive(true);
    }

    /// <summary>
    /// 设置容器状态
    /// </summary>
    public void RefreshVatState(bool hasAnim = false)
    {
        ui_BtnStart.gameObject.SetActive(false);
        ui_BtnEnd.gameObject.SetActive(false);
        ui_BtnComplete.gameObject.SetActive(false);
        ui_BtnAddProgress_Button.gameObject.SetActive(false);
        AnimForListShow(ui_UIViewCreatureCardList_Target.transform, false, hasAnim);
        AnimForListShow(ui_UIViewCreatureCardList_Material.transform, false, hasAnim);

        if (userAscendDetails != null)
        {
            //是否已经达到开始时确定的总时长
            if (userAscendDetails.IsComplete())
            {
                ui_BtnComplete.gameObject.SetActive(true);
            }
            else
            {
                ui_BtnEnd.gameObject.SetActive(true);
                //魔晶加速做成研究解锁:0级(未研究)隐藏加速按钮;已研究则文本按等级显示加速倍率(=每次推进秒数,恒消耗1魔晶)
                int addProgressLevel = GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData().GetUnlockCreatureVatAddProgressLevel();
                bool canAddProgress = userAscendDetails.creatureData != null && addProgressLevel > 0;
                ui_BtnAddProgress_Button.gameObject.SetActive(canAddProgress);
                if (canAddProgress)
                    ui_BtnAddProgressText.text = string.Format(TextHandler.Instance.GetTextById(80009), addProgressLevel);
            }
        }
        //如果没有数据
        else
        {
            ui_BtnStart.gameObject.SetActive(true);
            ui_UIViewCreatureCardList_Material.gameObject.SetActive(true);
            AnimForListShow(ui_UIViewCreatureCardList_Target.transform, true, false);
        }
        //刷新进阶详情(进度内容/进阶详情的显隐随阶段切换)
        RefreshAscendData();
    }

    /// <summary>
    /// 刷新进度，并在完成状态改变时更新按钮。
    /// </summary>
    public void RefreshVatProgress()
    {
        //进度按「秒/总时长」归一化为0~1
        float progressNormalized = 0;
        if (userAscendDetails != null)
        {
            progressNormalized = userAscendDetails.GetProgressNormalized();
            if (userAscendDetails.IsComplete() != ui_BtnComplete.gameObject.activeSelf)
            {
                RefreshVatState();
            }
        }
        ui_ProgressText.text = $"{MathUtil.GetPercentage(progressNormalized, 2)}%";
        ui_Progress.fillAmount = progressNormalized;
        //进度文本+进度条按归一化进度分段配色(复用献祭成功率同口径:ColorUtil.GetProgressColor,0~1)
        Color progressColor = ColorUtil.GetProgressColor(progressNormalized);
        ui_ProgressText.color = progressColor;
        ui_Progress.color = progressColor;
    }

    /// <summary>
    /// 设置当前容器数据
    /// </summary>
    public void SetCurrentVat(int indexVat)
    {
        StopVatAnimation();
        targetCreatureSelect = null;
        listMaterialCreatureSelect.Clear();

        currentIndexVat = indexVat;

        //检测是否有数据
        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        UserAscendBean userAscend = userData.GetUserAscendData();
        userAscendDetails = userAscend.GetAscendData(currentIndexVat);
        //获取容器模型
        targetVat = scenePrefab.objBuildingVat.transform.GetChild(indexVat);

        vatCamera.Follow = targetVat;
        vatCamera.LookAt = targetVat;

        InitCreaturekDataForTarget();

        //设置展示vat
        scenePrefab.BuildingVatShow(currentIndexVat);
    }

    /// <summary>
    /// 初始化生物数据
    /// </summary>
    public void InitCreaturekDataForTarget()
    {
        listTargetCreatureShow.Clear();
        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        userData.GetUserBackpackCreatureData().listBackpackCreature.ForEach((int index, CreatureBean creatureData) =>
        {
            if (creatureData.creatureState != CreatureStateEnum.Idle)
                return;
            //排除已满级(进阶耗时<=0,即 L)不可进阶的目标
            if (RarityInfoCfg.GetAscendTimeByRarity(creatureData.rarity) <= 0)
                return;
            listTargetCreatureShow.Add(creatureData);
        });
        //默认排序:阵容魔物优先(按阵容序号升序,未上阵排最后),其余按稀有度升序(N→L),同稀有度按等级降序
        listTargetCreatureShow.Sort((a, b) =>
        {
            int lineupA = userData.GetLinupIndex(a.creatureUUId);
            int lineupB = userData.GetLinupIndex(b.creatureUUId);
            if (lineupA != lineupB)
            {
                //未上阵(GetLinupIndex 返回 0)排到最后
                if (lineupA == 0) return 1;
                if (lineupB == 0) return -1;
                return lineupA.CompareTo(lineupB);
            }
            int rarityA = a.GetRarityValue();
            int rarityB = b.GetRarityValue();
            if (rarityA != rarityB) return rarityA.CompareTo(rarityB);
            return b.level.CompareTo(a.level);
        });
        ui_UIViewCreatureCardList_Target.SetData(listTargetCreatureShow, CardUseStateEnum.CreatureAscendTarget, OnCellChangeForBackpackCreatureTarget);
    }

    /// <summary>
    /// 初始化生物数据
    /// </summary>
    public void InitCreaturekDataForMaterial()
    {
        listMaterialCreatureShow.Clear();
        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        //目标稀有度(rarity<=0 视为 N),素材只能选比目标更高稀有度的魔物
        int targetRarity = targetCreatureSelect.GetRarityValue();
        userData.GetUserBackpackCreatureData().listBackpackCreature.ForEach((int index, CreatureBean creatureData) =>
        {
            if (creatureData == targetCreatureSelect)
                return;
            if (creatureData.creatureState != CreatureStateEnum.Idle)
                return;
            //排除上阵魔物
            if (userData.CheckIsInAnyLineup(creatureData.creatureUUId))
                return;
            //仅保留比目标更高稀有度的魔物
            int materialRarity = creatureData.GetRarityValue();
            if (materialRarity <= targetRarity)
                return;
            listMaterialCreatureShow.Add(creatureData);
        });
        //默认排序:目标下一阶段稀有度(=目标稀有度+1)置顶,其余按稀有度升序,同稀有度按等级降序
        int nextRarity = targetRarity + 1;
        listMaterialCreatureShow.Sort((a, b) =>
        {
            bool aIsNext = a.GetRarityValue() == nextRarity;
            bool bIsNext = b.GetRarityValue() == nextRarity;
            if (aIsNext != bIsNext) return aIsNext ? -1 : 1;
            int rarityA = a.GetRarityValue();
            int rarityB = b.GetRarityValue();
            if (rarityA != rarityB) return rarityA.CompareTo(rarityB);
            return b.level.CompareTo(a.level);
        });
        ui_UIViewCreatureCardList_Material.SetData(listMaterialCreatureShow, CardUseStateEnum.CreatureAscendMaterial, OnCellChangeForBackpackCreatureMaterial);
        //素材列表就绪:刷新可选上限文本(初始 0/上限)
        RefreshMaterialLimitText();
    }

    /// <summary>
    /// 背包生物列表变化
    /// </summary>
    public void OnCellChangeForBackpackCreatureTarget(int index, UIViewCreatureCardItem itemView, CreatureBean itemData)
    {
        if (targetCreatureSelect == itemData)
        {
            itemView.SetCardState(CardStateEnum.CreatureAscendSelect);
        }
        else
        {
            itemView.SetCardState(CardStateEnum.CreatureAscendNoSelect);
        }
    }


    /// <summary>
    /// 背包生物列表变化
    /// </summary>
    public void OnCellChangeForBackpackCreatureMaterial(int index, UIViewCreatureCardItem itemView, CreatureBean itemData)
    {
        if (listMaterialCreatureSelect.Contains(itemData))
        {
            itemView.SetCardState(CardStateEnum.CreatureAscendSelect);
        }
        else
        {
            itemView.SetCardState(CardStateEnum.CreatureAscendNoSelect);
        }
    }


    #region  点击相关
    public override void OnInputActionForStarted(InputActionUIEnum inputType, InputAction.CallbackContext callback)
    {
        base.OnInputActionForStarted(inputType, callback);
        if (inputType == InputActionUIEnum.ESC)
        {
            //ESC 退出(等同点击离开按钮,走打开入口注入的退出回调)
            OnClickForExit();
        }
    }

    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        if (viewButton == ui_ViewExit)
        {
            OnClickForExit();
        }
        else if (viewButton == ui_BtnLeft)
        {
            OnClickForChangeVat(-1);
        }
        else if (viewButton == ui_BtnRight)
        {
            OnClickForChangeVat(1);
        }
        else if (viewButton == ui_BtnStart)
        {
            OnClickForStart();
        }
        else if (viewButton == ui_BtnEnd)
        {
            OnClickForEnd();
        }
        else if (viewButton == ui_BtnComplete)
        {
            OnClickForComplete();
        }
        else if(viewButton == ui_BtnAddProgress_Button)
        {
            OnClickForAddProgress();
        }
    }

    /// <summary>
    /// 事件-长按增加进度:每实际加速一次按 0.2 秒限频播一次支付音
    /// </summary>
    public void OnClickLongForAddProgress()
    {
        if (OnClickForAddProgress(isHintEnoughCrystal: false))
            PlayAddProgressLongPressSound();
    }

    /// <summary>
    /// 点击增加进度
    /// </summary>
    /// <param name="isHintEnoughCrystal">魔晶不足时是否提示(长按传 false 避免刷屏)</param>
    /// <returns>实际扣魔晶并加进度返回 true</returns>
    public bool OnClickForAddProgress(bool isHintEnoughCrystal = true)
    {
        if (targetVat == null || userAscendDetails?.creatureData == null)
            return false;
        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        //恒消耗1魔晶;进度推进秒数=进度倍率=魔晶加速研究等级;未研究(0级)加速按钮隐藏,这里兜底拦截
        int addProgressLevel = userData.GetUserUnlockData().GetUnlockCreatureVatAddProgressLevel();
        if (addProgressLevel <= 0)
            return false;
        int payCrystal = 1;
        int addProgressValue = addProgressLevel;
        //检测水晶是否足够
        if (!userData.CheckHasCrystal(payCrystal, isHintEnoughCrystal, true))
            return false;
        //消耗1颗魔晶,奖励进度增加 addProgressValue 秒(=研究等级,真实时间差之外的额外推进);培养过程不主动存档
        userAscendDetails.AddProgress(addProgressValue);
        EventHandler.Instance.TriggerEvent(EventsInfo.CreatureAscend_AddProgress);

        Vector3 startPosition = targetVat.transform.position + new Vector3(0, 2.5f, 0);
        Vector3 endPosition = targetVat.transform.position + new Vector3(0, 1.2f, 0);
        EffectHandler.Instance.ShowCreatureAscendAddProgressEffect(addProgressValue, startPosition, endPosition);
        return true;
    }

    /// <summary>
    /// 长按连续魔晶加速的支付音:交给 AudioHandler 统一限频,最小间隔 0.15 秒(约每 0.2 秒响一声)
    /// </summary>
    protected void PlayAddProgressLongPressSound()
    {
        AudioHandler.Instance.PlaySoundForInterval(AudioEnum.sound_pay_2, AddProgressLongPressSoundInterval);
    }

    /// <summary>
    /// 点击开始
    /// </summary>
    public void OnClickForStart()
    {
        if (IsAnimating || userAscendDetails != null) return;
        if (targetCreatureSelect == null)
        {
            string hintStr = TextHandler.Instance.GetTextById(80008);
            UIHandler.Instance.ToastHintText(hintStr);
            return;
        }
        //未选择素材魔物则提示并拦截
        if (listMaterialCreatureSelect == null || listMaterialCreatureSelect.Count == 0)
        {
            UIHandler.Instance.ToastHintText(TextHandler.Instance.GetTextById(80012));
            return;
        }
        DialogBean dialogData = new DialogBean();
        string materialCreatureName = "";
        for (int i = 0; i < listMaterialCreatureSelect.Count; i++)
        {
            materialCreatureName += $"{listMaterialCreatureSelect[i].creatureName} ";
        }
        dialogData.content = string.Format(TextHandler.Instance.GetTextById(80010), materialCreatureName, targetCreatureSelect.creatureName);
        dialogData.actionSubmit = (view, data) =>
        {
            if (IsAnimating || userAscendDetails != null || targetCreatureSelect == null || listMaterialCreatureSelect.Count == 0) return;
            PlayVatAnimation(null);
        };
        UIHandler.Instance.ShowDialogNormal(dialogData);
    }

    /// <summary>
    /// 点击结束
    /// </summary>
    public void OnClickForEnd()
    {
        DialogBean dialogData = new DialogBean();
        dialogData.content = TextHandler.Instance.GetTextById(80004);
        dialogData.actionSubmit = (voew, data) =>
        {
            //设置数据
            UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
            UserAscendBean userAscend = userData.GetUserAscendData();
            userAscend.RemoveAscendData(currentIndexVat);
            userAscendDetails = null;
            //设置状态
            scenePrefab.BuildingVatSetState(targetVat, 1, targetCreatureSelect);
            //取消进阶后目标生物已归还背包:复位选择并重建目标列表(与完成进阶收口一致),立即可再次选择
            targetCreatureSelect = null;
            listMaterialCreatureSelect.Clear();
            InitCreaturekDataForTarget();
            //刷新状态
            RefreshVatState();
            RefreshVatProgress();
        };
        UIHandler.Instance.ShowDialogNormal(dialogData);
    }

    /// <summary>
    /// 点击完成
    /// </summary>
    public void OnClickForComplete()
    {
        if (IsAnimating || userAscendDetails == null || !userAscendDetails.IsComplete())
        {
            return;
        }

        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        UserAscendBean userAscend = userData.GetUserAscendData();
        int completedRarity = userAscendDetails.targetRarity;
        var targetCreature = userAscendDetails.creatureData;
        targetCreature.rarity = completedRarity;
        if (userAscendDetails.ascendBuff != null)
        {
            targetCreature.dicRarityBuff[(RarityEnum)completedRarity] = userAscendDetails.ascendBuff;
        }
        //移除临时数据(托管生物复位Idle并归还背包)
        userAscend.RemoveAscendData(currentIndexVat);
        userAscendDetails = null;
        //完成进阶保存一次(把落地后的正式数据写盘并清除临时数据;测试模拟模式由 GameDataManager 统一拦截不落盘)
        GameDataHandler.Instance.manager.SaveUserData();
        // 先完成结算和保存，再让舱中原角色破水出舱。中断演出不会重复发放。
        PlayVatAnimation(targetCreature);
    }

    /// <summary>
    /// 点击离开:执行由打开入口注入的退出回调(关闭/跳转逻辑由各入口自行处理)
    /// </summary>
    public void OnClickForExit()
    {
        actionForExit?.Invoke();
    }

    /// <summary>
    /// 点击切换容器
    /// </summary>
    public void OnClickForChangeVat(int changeType)
    {
        Transform targetVatOld = scenePrefab.objBuildingVat.transform.GetChild(currentIndexVat);
        float distance = float.MaxValue;
        int targetIndex = -1;
        //查询最近的容器
        for (int i = 0; i < scenePrefab.objBuildingVat.transform.childCount; i++)
        {
            var itemVat = scenePrefab.objBuildingVat.transform.GetChild(i);
            //容器可以使用 并且不是自身
            if (itemVat.gameObject.activeSelf && itemVat != targetVatOld)
            {
                //判断左右
                //如果是左选 但是目标在右边 则不处理
                if (changeType == -1 && itemVat.position.x > targetVatOld.position.x)
                {
                    continue;
                }

                //如果是右选 但是目标在左边 则不处理
                if (changeType == 1 && itemVat.position.x < targetVatOld.position.x)
                {
                    continue;
                }

                float tempDis = Vector3.Distance(itemVat.position, targetVatOld.position);
                if (tempDis < distance)
                {
                    distance = tempDis;
                    targetIndex = i;
                }
            }
        }
        if (targetIndex != -1)
        {
            SetCurrentVat(targetIndex);
        }
        RefreshVatState();
        RefreshVatProgress();
    }
    #endregion

    #region 事件
    /// <summary>
    /// 刷新进度
    /// </summary>
    public void EventForRefreshVatProgress()
    {
        if (userAscendDetails != null)
        {
            RefreshVatProgress();
        }
    }

    /// <summary>
    /// 选择
    /// </summary>
    public void EventForCardClickSelect(UIViewCreatureCardItem selectItemView)
    {
        if (IsAnimating || userAscendDetails != null) return;
        var selectCreatureData = selectItemView.cardData.creatureData;
        //目标选择
        if (selectItemView.cardData.cardUseState == CardUseStateEnum.CreatureAscendTarget)
        {
            StopVatAnimation();
            listMaterialCreatureSelect.Clear();
            if (selectItemView.cardData.cardState == CardStateEnum.CreatureAscendSelect)
            {
                //取消选择
                if (targetCreatureSelect != null && targetCreatureSelect == selectCreatureData)
                {
                    targetCreatureSelect = null;
                    AnimForListShow(ui_UIViewCreatureCardList_Material.transform, false, true);
                    scenePrefab.BuildingVatSetState(targetVat, 1, null);
                }
            }
            else
            {
                //切换目标魔物
                AnimForListShow(ui_UIViewCreatureCardList_Material.transform, true, true);
                targetCreatureSelect = selectCreatureData;
                scenePrefab.BuildingVatSetState(targetVat, 2, selectCreatureData);
                //初始化材料
                InitCreaturekDataForMaterial();
            }
            ui_UIViewCreatureCardList_Target.RefreshAllCard();
            //目标变化:刷新进阶详情(显隐+前后卡牌+BUFF增益)
            RefreshAscendData();
        }
        //材料选择
        else if (selectItemView.cardData.cardUseState == CardUseStateEnum.CreatureAscendMaterial)
        {
            if (selectItemView.cardData.cardState == CardStateEnum.CreatureAscendSelect)
            {
                int index = listMaterialCreatureSelect.IndexOf(selectCreatureData);
                if (index >= 0)
                {
                    listMaterialCreatureSelect.RemoveAt(index);
                    vatAnimation?.Deselect(index, selectItemView.rectTransform);
                }
            }
            else
            {
                if (!listMaterialCreatureSelect.Contains(selectCreatureData))
                {
                    //素材数量达到上限(基础5+素材上限研究等级)则拒绝并提示
                    int materialMax = GetMaterialMax();
                    if (listMaterialCreatureSelect.Count >= materialMax)
                    {
                        UIHandler.Instance.ToastHintText(string.Format(TextHandler.Instance.GetTextById(80011), materialMax));
                    }
                    else
                    {
                        listMaterialCreatureSelect.Add(selectCreatureData);
                        GetVatAnimation().Select(selectItemView);
                    }
                }
            }
            ui_UIViewCreatureCardList_Material.RefreshAllCard();
            //素材变化时刷新数量、耗时和BUFF继承概率
            RefreshMaterialLimitText();
            RefreshTimeSpend();
            RefreshAscendBuffs();
        }
    }
    #endregion

    #region 进阶演出
    private VatAscendAnimation vatAnimation;
    private GTaskCancel animationCancel;
    private bool showingResult;

    /// <summary>仅确认后注水和出舱期间锁定输入，选材阶段允许继续操作。</summary>
    public bool IsAnimating { get; private set; }

    /// <summary>同一次选材和注水共用副本及时间轴，避免确认时重新生成素材。</summary>
    private VatAscendAnimation GetVatAnimation()
    {
        if (vatAnimation != null) return vatAnimation;
        vatAnimation = new VatAscendAnimation(this, targetVat);
        if (animationCancel == null) animationCancel = GTask.NewCancel(gameObject);
        else animationCancel.Reset();
        _ = RunVatAnimation(vatAnimation);
        return vatAnimation;
    }

    /// <summary>锁定时沿用原有隐藏方式，光效和卡片副本独立于列表生命周期。</summary>
    private void PlayVatAnimation(CreatureBean completed)
    {
        showingResult = completed != null;
        IsAnimating = true;
        try
        {
            UIHandler.Instance.ShowScreenLock();
            var animation = GetVatAnimation();
            gameObject.SetActive(false);
            if (showingResult)
            {
                animation.BeginReveal(completed);
            }
            else
            {
                animation.BeginFill(scenePrefab, listMaterialCreatureSelect.Count);
            }
        }
        catch
        {
            EndVatAnimation(false);
            throw;
        }
    }

    /// <summary>统一推进素材重排、水位与破舱。旧任务取消后不能清理新容器。</summary>
    private async UniTaskVoid RunVatAnimation(VatAscendAnimation animation)
    {
        bool ended = false;
        try
        {
            do
            {
                await GTask.WaitFrame(animationCancel);
                if (animation != vatAnimation || targetVat == null) return;
            }
            while (animation.Step());
            ended = true;
        }
        finally
        {
            if (this != null && animation == vatAnimation) EndVatAnimation(ended);
        }
    }

    /// <summary>收尾时只执行一次原业务逻辑，异常退出也归还输入锁。</summary>
    private void EndVatAnimation(bool ended)
    {
        bool locked = IsAnimating;
        bool reveal = showingResult;
        StopVatAnimation();
        if (!locked || targetVat == null || scenePrefab == null) return;
        gameObject.SetActive(true);
        if (reveal)
        {
            scenePrefab.BuildingVatSetState(targetVat, 0, null);
            targetCreatureSelect = null;
            listMaterialCreatureSelect.Clear();
            InitCreaturekDataForTarget();
        }
        else if (ended)
        {
            CommitVatStart();
        }
        else
        {
            scenePrefab.BuildingVatSetState(targetVat, 2, targetCreatureSelect);
        }
        RefreshVatState();
        RefreshVatProgress();
    }

    /// <summary>按确认时的选择结算素材和计时，仍在水位升满后保存一次。</summary>
    private void CommitVatStart()
    {
        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        UserAscendBean userAscend = userData.GetUserAscendData();

        //开始时一次确定实际耗时和从素材继承的BUFF
        int newRarity = GetTargetNewRarity();
        float timeMax = GetAscendDuration();
        BuffBean ascendBuff = BuffUtil.CreateAscendRarityBuff((RarityEnum)newRarity, listMaterialCreatureSelect);

        for (int i = 0; i < listMaterialCreatureSelect.Count; i++)
        {
            var itemCreatureData = listMaterialCreatureSelect[i];
            //脱掉所有素材生物的装备
            itemCreatureData.RemoveAllEquipToBackpack();
            //删除素材生物
            userData.RemoveBackpackCreature(itemCreatureData);
        }
        //写入进阶数据并托管目标生物(AddAscendData 内部:置Vat状态/移出所有阵容/从背包物理移除,完成或取消时归还背包)
        userAscendDetails = userAscend.AddAscendData(currentIndexVat, targetCreatureSelect, newRarity, timeMax, ascendBuff);
        //开始进阶保存一次(测试模拟模式由 GameDataManager 统一拦截不落盘)
        GameDataHandler.Instance.manager.SaveUserData();
    }

    /// <summary>退出、换舱及销毁时立即清理临时副本，禁止确认回调延迟扣除素材。</summary>
    private void StopVatAnimation()
    {
        var previous = vatAnimation;
        vatAnimation = null;
        animationCancel?.Cancel();
        previous?.Dispose();
        if (IsAnimating)
        {
            IsAnimating = false;
            UIHandler.Instance.HideScreenLock();
        }
        showingResult = false;
    }

    /// <summary>界面销毁时也要回收同级演出层。</summary>
    public override void OnDestroy()
    {
        StopVatAnimation();
        base.OnDestroy();
    }
    #endregion

    #region 进阶详情相关
    /// <summary>
    /// 获取当前素材魔物可选上限(基础5 + 素材上限研究等级 CreatureVatMaterialNum，满级10)。
    /// </summary>
    /// <returns>可选择的最大素材魔物数量</returns>
    protected int GetMaterialMax()
    {
        return GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData().GetUnlockCreatureVatMaterialMax();
    }

    /// <summary>
    /// 刷新素材可选上限文本:格式「当前已选/可选上限」,达上限时数量转通用警示红(ColorUtil.LimitFull)。
    /// </summary>
    public void RefreshMaterialLimitText()
    {
        if (ui_LimmitText == null)
            return;
        int materialMax = GetMaterialMax();
        int selectCount = listMaterialCreatureSelect.Count;
        ui_LimmitText.text = ColorUtil.WrapLimitFull($"{selectCount}/{materialMax}", selectCount >= materialMax);
    }

    /// <summary>
    /// 获取当前进阶所需秒数。按进阶前稀有度取基础耗时，每份素材将耗时减半，最低 1 秒。
    /// </summary>
    protected float GetAscendDuration()
    {
        if (targetCreatureSelect == null)
            return 0f;

        int baseTime = RarityInfoCfg.GetAscendTimeByRarity(targetCreatureSelect.GetRarityValue());
        return baseTime > 0 ? Mathf.Max(1f, baseTime / Mathf.Pow(2f, listMaterialCreatureSelect.Count)) : 0f;
    }

    /// <summary>
    /// 在已选目标且尚未开始进阶时显示耗时，秒数最多显示两位小数。
    /// </summary>
    protected void RefreshTimeSpend()
    {
        if (ui_TimeSpend == null)
            return;

        float timeSpend = userAscendDetails == null ? GetAscendDuration() : 0f;
        ui_TimeSpend.gameObject.SetActive(timeSpend > 0f);
        if (timeSpend <= 0f)
            return;

        var duration = TimeSpan.FromMilliseconds(Math.Round(timeSpend * 100.0) * 10);
        float seconds = duration.Seconds + duration.Milliseconds / 1000f;
        ui_TimeSpend.text = FormattableString.Invariant($"{(int)duration.TotalHours:00}:{duration.Minutes:00}:{seconds:00.##}");
    }

    /// <summary>
    /// 刷新进阶详情:按阶段切换进度、预计耗时与详情,并在素材选择阶段+已选目标时填充前后卡牌与BUFF增益。
    /// <para>素材选择阶段(userAscendDetails==null):隐藏 ProgressContent;仅当已选目标魔物时显示 AscendData。</para>
    /// <para>培养阶段(userAscendDetails!=null):显示 ProgressContent,隐藏 AscendData。</para>
    /// </summary>
    public void RefreshAscendData()
    {
        //素材选择阶段 = 当前容器没有进行中的进阶数据
        bool isSelectingPhase = userAscendDetails == null;
        //进阶详情仅在「素材选择阶段 且 已选目标魔物」时展示
        bool showAscend = isSelectingPhase && targetCreatureSelect != null;

        //进度内容只在培养阶段显示
        if (ui_ProgressContent != null)
            ui_ProgressContent.gameObject.SetActive(!isSelectingPhase);
        if (ui_AscendData != null)
            ui_AscendData.gameObject.SetActive(showAscend);
        RefreshTimeSpend();

        if (!showAscend)
        {
            //不展示时清空BUFF增益item
            HideAllAscendBuffItems();
            return;
        }
        //填充升阶前后卡牌(带掉落动画)
        RefreshAscendCards();
        //填充BUFF增益概率
        RefreshAscendBuffs();
    }

    /// <summary>
    /// 获取目标魔物升阶后的稀有度(源稀有度+1,源 rarity<=0 视为 N)。
    /// </summary>
    /// <returns>升阶后稀有度值;无目标返回 0</returns>
    protected int GetTargetNewRarity()
    {
        if (targetCreatureSelect == null)
            return 0;
        return targetCreatureSelect.GetRarityValue() + 1;
    }

    /// <summary>
    /// 刷新升阶前/后两张生物卡牌(均关闭popup详情),并播放从上而下的掉落出现动画。
    /// </summary>
    public void RefreshAscendCards()
    {
        if (targetCreatureSelect == null)
            return;
        int newRarity = GetTargetNewRarity();
        //升阶前:目标魔物当前数据(关闭popup)
        if (ui_UIViewCreatureCardItem_BeforeAscend != null)
        {
            ui_UIViewCreatureCardItem_BeforeAscend.SetData(targetCreatureSelect, CardUseStateEnum.ShowNoPopup);
            PlayCardDropIn(ui_UIViewCreatureCardItem_BeforeAscend, advanceCardBeforePos, advanceCardBeforeScale, 0f);
        }
        //升阶后:目标魔物的升阶预览(稀有度+1,关闭popup)
        if (ui_UIViewCreatureCardItem_AfterAscend != null)
        {
            CreatureBean afterPreview = BuildAscendPreviewCreature(targetCreatureSelect, newRarity);
            ui_UIViewCreatureCardItem_AfterAscend.SetData(afterPreview, CardUseStateEnum.ShowNoPopup);
            PlayCardDropIn(ui_UIViewCreatureCardItem_AfterAscend, advanceCardAfterPos, advanceCardAfterScale, 0.08f);
        }
    }

    /// <summary>
    /// 刷新BUFF增益概率展示:按进阶规则计算各BUFF命中概率,池化生成/复用item并布局+动画。
    /// </summary>
    public void RefreshAscendBuffs()
    {
        if (targetCreatureSelect == null)
            return;
        int newRarity = GetTargetNewRarity();
        List<CreatureAscendBuffChanceStruct> listChance = BuffUtil.GetCreatureAscendBuffChances((RarityEnum)newRarity, listMaterialCreatureSelect);
        //rarity 传升阶后稀有度:本批候选BUFF均在该稀有度槽位生成,用于子项稀有度配色
        SetAscendBuffItems(listChance, newRarity);
    }

    /// <summary>
    /// 按概率列表池化设置BUFF增益item:复用/克隆、实时布局(一排最多5个,后续y轴下移)、出现/消失/移动动画。
    /// </summary>
    /// <param name="listData">各BUFF命中概率</param>
    /// <param name="rarity">升阶后稀有度(子项名字/BG的稀有度配色)</param>
    protected void SetAscendBuffItems(List<CreatureAscendBuffChanceStruct> listData, int rarity)
    {
        int count = listData != null ? listData.Count : 0;
        //生成/复用展示项
        for (int i = 0; i < count; i++)
        {
            UIViewCreatureVatAscendBuffItem itemView;
            if (i < listAscendBuffItem.Count)
            {
                itemView = listAscendBuffItem[i];
            }
            else
            {
                //不足则克隆模板(模板作原型,本体保持隐藏)
                GameObject itemObj = Instantiate(ui_UIViewCreatureVatAscendBuffItem.gameObject, ui_AscendBuffs);
                itemView = itemObj.GetComponent<UIViewCreatureVatAscendBuffItem>();
                listAscendBuffItem.Add(itemView);
            }
            var itemData = listData[i];
            Vector2 targetPos = GetAscendBuffItemPosition(i, count);
            //已显示则平滑移动,新出现则定位后播放掉落出现动画
            bool wasActive = itemView.gameObject.activeSelf;
            itemView.SetData(itemData, rarity);
            if (wasActive)
            {
                itemView.MoveTo(targetPos);
            }
            else
            {
                itemView.rectTransform.anchoredPosition = targetPos;
                itemView.PlayAppear();
            }
        }
        //多余项播放消失动画
        for (int i = count; i < listAscendBuffItem.Count; i++)
        {
            listAscendBuffItem[i].PlayDisappear();
        }
    }

    /// <summary>
    /// 计算第 index 个BUFF增益item的锚点位置(一排最多5个并水平居中,超出则换行 y 轴下移)。
    /// </summary>
    /// <param name="index">item序号(0基)</param>
    /// <param name="total">item总数</param>
    /// <returns>相对 AscendBuffs 容器的锚点位置</returns>
    protected Vector2 GetAscendBuffItemPosition(int index, int total)
    {
        int row = index / AscendBuffMaxPerRow;
        int col = index % AscendBuffMaxPerRow;
        //本行实际item数(末行可能不足5个),用于水平居中
        int rowCount = Mathf.Min(AscendBuffMaxPerRow, total - row * AscendBuffMaxPerRow);
        float x = (col - (rowCount - 1) / 2f) * AscendBuffCellWidth;
        float y = -row * AscendBuffCellHeight;
        return new Vector2(x, y);
    }

    /// <summary>
    /// 立即隐藏所有BUFF增益item(无动画)
    /// </summary>
    protected void HideAllAscendBuffItems()
    {
        for (int i = 0; i < listAscendBuffItem.Count; i++)
        {
            listAscendBuffItem[i].HideImmediately();
        }
    }

    /// <summary>
    /// 构造升阶后预览生物:复制目标关键展示字段、稀有度替换为升阶后值,引用型字段共享(仅只读展示,不改原数据)。
    /// </summary>
    /// <param name="source">源目标魔物</param>
    /// <param name="newRarity">升阶后稀有度</param>
    /// <returns>仅用于卡牌展示的预览生物</returns>
    protected CreatureBean BuildAscendPreviewCreature(CreatureBean source, int newRarity)
    {
        //值字段复制 + 稀有度替换为升阶后值;引用型字段共享(只读展示:图标/CMP加成/职业等)
        CreatureBean preview = new CreatureBean
        {
            creatureId = source.creatureId,
            creatureUUId = source.creatureUUId,
            creatureName = source.creatureName,
            level = source.level,
            levelExp = source.levelExp,
            rarity = newRarity,
            relationship = source.relationship,
            creatureNpcData = source.creatureNpcData,
            creatureState = source.creatureState,
            bodySizeScale = source.bodySizeScale,
            creatureAttribute = source.creatureAttribute,
            //幻化道具ID一并复制:否则升阶后预览卡丢失幻化形象(卡牌图标经 SetCreatureData 按 transformItemId 整骨替换)
            transformItemId = source.transformItemId,
            dicSkinData = source.dicSkinData,
            dicEquipItemData = source.dicEquipItemData,
            dicRarityBuff = source.dicRarityBuff,
        };
        return preview;
    }

    /// <summary>
    /// 生物卡牌掉落出现动画:从落点上方落入 + BackOut 缩放弹出(灵动)。
    /// </summary>
    /// <param name="card">目标卡牌</param>
    /// <param name="endPos">落点锚点位置</param>
    /// <param name="endScale">落点缩放</param>
    /// <param name="delay">起始延迟(用于前后卡牌错位出现)</param>
    protected void PlayCardDropIn(UIViewCreatureCardItem card, Vector2 endPos, Vector3 endScale, float delay)
    {
        RectTransform rtf = card.rectTransform;
        rtf.DOKill();
        //起点:落点正上方 + 缩小
        rtf.anchoredPosition = endPos + new Vector2(0, 320);
        rtf.localScale = endScale * 0.6f;
        Sequence seq = DOTween.Sequence();
        seq.AppendInterval(delay);
        seq.Append(rtf.DOAnchorPos(endPos, 0.45f).SetEase(Ease.OutBack));
        seq.Join(rtf.DOScale(endScale, 0.45f).SetEase(Ease.OutBack));
    }
    #endregion

    #region 动画相关
    public void AnimForListShow(Transform targetList, bool isShow, bool isAnim,float animTime = 0.2f)
    {
        RectTransform tragetRTF = (RectTransform)targetList;
        tragetRTF.DOKill();
        Vector2 targetPos;
        if (isShow)
        {
            targetPos = Vector2.zero;
        }
        else
        {
            if (tragetRTF.pivot.x == 1)
            {
                targetPos = new Vector2(600, 0);
            }
            else
            {
                targetPos = new Vector2(-600, 0);
            }
        }
        if (isAnim)
        {
            tragetRTF.DOAnchorPos(targetPos, animTime);
        }
        else
        {
            tragetRTF.anchoredPosition = targetPos;
        }
    }
    #endregion
}
