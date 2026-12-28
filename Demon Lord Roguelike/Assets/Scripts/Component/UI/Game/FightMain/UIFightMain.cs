using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class UIFightMain : BaseUIComponent
{
    //所有生成的卡片
    public List<UIViewCreatureCardItemForFight> listCreatureCard = new List<UIViewCreatureCardItemForFight>();

    private CreatureCardHand cardHand;
    private AndroidFightControls touchControls;

    /// <summary>
    /// 以原有底部轴心高度为基准，按容器实际宽度排布战斗手牌。
    /// </summary>
    public override void Awake()
    {
        base.Awake();
        ui_UIViewCreatureCardItemForFight.gameObject.SetActive(false);
        cardHand = new CreatureCardHand(ui_CardContent, ui_UIViewCreatureCardItemForFight, listCreatureCard, -80f, AndroidHud.Active);
        if (AndroidHud.Active)
        {
            var safeRoot = AndroidHud.Root(transform);
            var hand = safeRoot.gameObject.AddComponent<AndroidFightHand>();
            hand.Init(this);
            var surface = AndroidHud.Panel(safeRoot, "Battlefield", Color.clear, true);
            surface.transform.SetAsFirstSibling();
            touchControls = surface.gameObject.AddComponent<AndroidFightControls>();
            touchControls.Init(this, safeRoot, hand);
        }
    }

    public override void RefreshUI(bool isOpenInit = false)
    {
        base.RefreshUI(isOpenInit);
        if (!isOpenInit)
            RefreshUIData();
        //UI关闭期间窗口尺寸可能变化过(OnRectTransformDimensionsChange对隐藏物体不触发)，统一按当前CardContent实际宽度重排一次卡片(空列表为空循环)
        RefreshCardListPos();
    }

    /// <summary>
    /// 画布尺寸变化回调(窗口拉伸/修改分辨率时由Unity自动触发，编辑器与打包版均生效)：卡片布局依赖CardContent实际宽度(拉伸锚点随画布变化)，需重新计算排布
    /// </summary>
    protected void OnRectTransformDimensionsChange()
    {
        RefreshCardListPos();
    }

    public override void OpenUI()
    {
        base.OpenUI();
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.GameFightLogic_SelectCard, EventForGameFightLogicSelectCard);
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.GameFightLogic_UnSelectCard, EventForGameFightLogicUnSelectCard);
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.GameFightLogic_PutCard, EventForGameFightLogicPutCard);

        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.UIViewCreatureCardItem_OnPointerEnter, EventForCardPointerEnter);
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.UIViewCreatureCardItem_OnPointerExit, EventForCardPointerExit);
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.UIViewCreatureCardItem_OnClickSelect, EventForOnClickSelect);

        //新增防御生物(如深渊馈赠增殖复制)：增量添加卡片，不重建整个列表
        RegisterEvent<CreatureBean>(EventsInfo.Buff_DefenseCreatureAdd, EventForDefenseCreatureAdd);
        //续播上次关闭时被挂起的发牌动画(同一次战斗 ESC 调出系统界面再返回战斗;换战斗会经 SetCreatureCardList 重建卡片)
        ResumeCardCreateAnim();
    }

    /// <summary>
    /// 关闭战斗主UI:先挂起未播完的卡片创建动画,再走基类关闭(UI 隐藏后发牌序列不再推进,落位回调不会迟到广播)
    /// </summary>
    public override void CloseUI()
    {
        //挂起未播完的发牌动画:UI 已隐藏,序列不应继续跑完并广播 UIFightMain_CardCreateAnimEnd
        //(该事件是"首次进战斗"引导的触发点,UI 关闭后迟到或跨场景迟到都会误触发引导)
        PauseCardCreateAnim();
        base.CloseUI();
    }

    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        if (viewButton == ui_BtnRemoveCreature)
        {
            OnClickForRemoveCreature();
        }
    }

    /// <summary>
    /// 输入响应(ESC 调出系统界面、数字键快捷选卡;故事演出期间由 StoryHandler 关闭 CanInputActionStarted 总开关,本方法整体不派发)
    /// </summary>
    public override void OnInputActionForStarted(InputActionUIEnum inputType, InputAction.CallbackContext callback)
    {
        base.OnInputActionForStarted(inputType, callback);
        if (inputType == InputActionUIEnum.ESC)
        {
            if (touchControls != null && touchControls.Back())
                return;
            //有选择(待放置卡片/删除生物模式)时 ESC 仅取消选择，不打开系统界面；再次按 ESC 才调出系统界面
            GameFightLogic gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
            if (gameFightLogic != null && gameFightLogic.HasSelectData())
            {
                gameFightLogic.ClearSelectData();
                return;
            }
            //战斗中调出系统界面(仅显示结束战斗按钮)
            UIHandler.Instance.OpenUIAndCloseOther<UIGameSystem>((ui) => ui.enterType = UIGameSystem.EnterTypeFight);
            return;
        }
        //数字键 1-9：快捷选择对应阵容卡片(再次按下同一键取消选中)
        int pressKeyNum = GetPressKeyNumByInputAction(inputType);
        if (pressKeyNum > 0)
        {
            HandleForPressKeySelectCard(pressKeyNum);
        }
    }

    /// <summary>
    /// 初始化数据
    /// </summary>
    public void InitData()
    {
        if (touchControls != null)
            touchControls.BeginBattle();
        var gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        var listCreatureData = gameFightLogic.fightData.dlDefenseCreatureData.List;

        //按键提示组切换为战斗模式(WASD移动镜头/F1 2倍速/F2 加快进攻节奏/Space 0倍速)
        if (!AndroidHud.Active && ui_UIViewPressControlForGameBase != null)
            ui_UIViewPressControlForGameBase.SetShowMode(UIViewPressControlForGameBase.ShowModeEnum.GameFight);
        //初始所有卡片
        SetCreatureCardList(listCreatureData);
        //初始进攻进度
        ui_UIViewFightMainAttCreateProgress.SetProgress(0);
        //设置删除生物按钮的按键提示(快捷键 C，与 ControlForGameFight 中的删除模式开关一致)
        if (!AndroidHud.Active && ui_UIViewPressButton_Remove != null)
            ui_UIViewPressButton_Remove.SetData(KeyCode.C);
        //刷新一次UI
        RefreshUIData();
    }

    /// <summary>
    /// 刷新UI数据
    /// </summary>
    public void RefreshUIData()
    {
        var gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        var fightType = gameFightLogic.fightData.gameFightType;
        //关卡进度文本仅征服模式显示；进攻进度条征服/测试/挑战100勇士/无尽均显示(都有进攻波次数据, Quick/速度按钮挂在进度条上)
        bool isConquer = fightType == GameFightTypeEnum.Conquer;
        SetFightLevelShow(isConquer);
        SetAttCreateProgressShow(isConquer || fightType == GameFightTypeEnum.Test || fightType == GameFightTypeEnum.ChallengeHundred || fightType == GameFightTypeEnum.Infinite);
        //仅征服模式刷新当前关卡进度
        if (isConquer)
        {
            SetFightLevel(gameFightLogic.fightData.fightNum, gameFightLogic.fightData.figthNumMax);
        }
        //Quick 按钮显隐：征服/无尽/100勇士且已解锁当前世界「当前难度」的「加快进攻节奏」研究才显示
        RefreshQuickButtonShow(gameFightLogic);
        //2倍速按钮显隐：征服/无尽/100勇士且已解锁当前世界「当前难度」的「2倍速游戏」研究才显示
        RefreshSpeed2ButtonShow(gameFightLogic);
        //0速按钮显隐：征服/无尽/100勇士且已解锁当前世界「当前难度」的「0倍速游戏」研究才显示
        RefreshSpeed0ButtonShow(gameFightLogic);

        float progressAttack = gameFightLogic.fightData.fightAttackData.GetAttackProgress();
        float progressAttackTime = 0;
        var currentAttackDetail = gameFightLogic.fightData.fightAttackData.GetCurrentAttackDetailData();
        if (currentAttackDetail != null) progressAttackTime = currentAttackDetail.timeNextAttack;
        SetAttCreateProgress(progressAttack, progressAttackTime);
    }

    /// <summary>
    /// 设置当前关卡进度文本(仅征服模式)
    /// 文本格式：当前征程：{0}/{1}
    /// </summary>
    /// <param name="currentLevel">当前关卡数</param>
    /// <param name="maxLevel">最大关卡数</param>
    public void SetFightLevel(int currentLevel, int maxLevel)
    {
        if (ui_FightLevel == null)
            return;
        ui_FightLevel.text = string.Format(TextHandler.Instance.GetTextById(50005), currentLevel, maxLevel);
    }

    /// <summary>
    /// 设置关卡进度文本显隐(仅征服模式)
    /// </summary>
    /// <param name="isShow">是否显示</param>
    public void SetFightLevelShow(bool isShow)
    {
        if (ui_FightLevel != null)
            ui_FightLevel.gameObject.SetActive(isShow);
    }

    /// <summary>
    /// 设置进攻进度条显隐(征服/测试/挑战100勇士/无尽显示，其余模式隐藏)
    /// </summary>
    /// <param name="isShow">是否显示</param>
    public void SetAttCreateProgressShow(bool isShow)
    {
        if (ui_UIViewFightMainAttCreateProgress != null)
            ui_UIViewFightMainAttCreateProgress.gameObject.SetActive(isShow);
    }

    /// <summary>
    /// 刷新 Quick(加快进攻节奏) 按钮显隐
    /// 征服/无尽/100勇士模式、且已解锁当前世界「当前难度」的「加快进攻节奏」研究时显示；其余情况隐藏
    /// </summary>
    /// <param name="gameFightLogic">当前战斗逻辑</param>
    public void RefreshQuickButtonShow(GameFightLogic gameFightLogic)
    {
        bool isShowQuick = false;
        //有世界概念的模式(征服/无尽/100勇士)取当前世界+难度判定; 无世界数据的模式隐藏
        GameWorldInfoRandomBean worldRandom = gameFightLogic?.fightData?.GetGameWorldInfoRandomData();
        if (worldRandom != null)
        {
            var userUnlock = GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData();
            isShowQuick = userUnlock.CheckIsUnlockWorldQuickAttack(worldRandom.worldId, worldRandom.difficultyLevel);
        }
        ui_UIViewFightMainAttCreateProgress.SetQuickButtonShow(isShowQuick);
        //同步 F2(加快进攻节奏)按键提示显隐,与Quick按钮同门控
        if (!AndroidHud.Active && ui_UIViewPressControlForGameBase != null)
            ui_UIViewPressControlForGameBase.SetQuickKeyShow(isShowQuick);
    }

    /// <summary>
    /// 刷新 2倍速 按钮显隐与选中态
    /// 征服/无尽/100勇士模式、且已解锁当前世界「当前难度」的「2倍速游戏」研究时显示；选中态跟随 fightData.gameSpeed（BOSS关重载场景后不丢失）
    /// </summary>
    /// <param name="gameFightLogic">当前战斗逻辑</param>
    public void RefreshSpeed2ButtonShow(GameFightLogic gameFightLogic)
    {
        bool isShowSpeed2 = false;
        //有世界概念的模式(征服/无尽/100勇士)取当前世界+难度判定; 无世界数据的模式隐藏
        GameWorldInfoRandomBean worldRandom = gameFightLogic?.fightData?.GetGameWorldInfoRandomData();
        if (worldRandom != null)
        {
            var userUnlock = GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData();
            isShowSpeed2 = userUnlock.CheckIsUnlockWorldSpeed2(worldRandom.worldId, worldRandom.difficultyLevel);
        }
        ui_UIViewFightMainAttCreateProgress.SetSpeed2ButtonShow(isShowSpeed2);
        //显示时同步一次选中态，保证与当局游戏速度一致
        if (isShowSpeed2)
            ui_UIViewFightMainAttCreateProgress.RefreshSpeed2State();
        //同步 F1(2倍速)按键提示显隐,与2倍速按钮同门控
        if (!AndroidHud.Active && ui_UIViewPressControlForGameBase != null)
            ui_UIViewPressControlForGameBase.SetSpeed2KeyShow(isShowSpeed2);
    }

    /// <summary>
    /// 刷新 0速 按钮显隐与选中态
    /// 征服/无尽/100勇士模式、且已解锁当前世界「当前难度」的「0倍速游戏」研究时显示；选中态跟随 fightData.gameSpeed（BOSS关重载场景后不丢失）
    /// </summary>
    /// <param name="gameFightLogic">当前战斗逻辑</param>
    public void RefreshSpeed0ButtonShow(GameFightLogic gameFightLogic)
    {
        bool isShowSpeed0 = false;
        //有世界概念的模式(征服/无尽/100勇士)取当前世界+难度判定; 无世界数据的模式隐藏
        GameWorldInfoRandomBean worldRandom = gameFightLogic?.fightData?.GetGameWorldInfoRandomData();
        if (worldRandom != null)
        {
            var userUnlock = GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData();
            isShowSpeed0 = userUnlock.CheckIsUnlockWorldSpeed0(worldRandom.worldId, worldRandom.difficultyLevel);
        }
        ui_UIViewFightMainAttCreateProgress.SetSpeed0ButtonShow(isShowSpeed0);
        //显示时同步一次选中态，保证与当局游戏速度一致
        if (isShowSpeed0)
            ui_UIViewFightMainAttCreateProgress.RefreshSpeed0State();
        //同步 Space(0倍速)按键提示显隐,与0速按钮同门控
        if (!AndroidHud.Active && ui_UIViewPressControlForGameBase != null)
            ui_UIViewPressControlForGameBase.SetSpeed0KeyShow(isShowSpeed0);
    }

    /// <summary>
    /// 设置进攻数据进度
    /// </summary>
    public void SetAttCreateProgress(float progress, float progressAnimTime)
    {
        ui_UIViewFightMainAttCreateProgress.SetProgress(progress, animTime: progressAnimTime);
    }

    /// <summary>
    /// 初始化卡片列表
    /// </summary>
    public void SetCreatureCardList(List<CreatureBean> listCreatureData)
    {
        //先清空一下卡片
        ClearCardList();
        if (listCreatureData == null)
        {
            LogUtil.LogError($"初始化卡片列表失败，卡片数据为null");
            return;
        }
        //排个序
        listCreatureData = listCreatureData
            .OrderBy((itemData) =>
            {
                return itemData.order;
            })
            .ToList();

        cardHand.Measure(listCreatureData.Count, true);
        for (int i = 0; i < listCreatureData.Count; i++)
            CreateHandCard(listCreatureData[i], i);
        cardHand.Arrange();
        ShowCardCreateAnim();
    }

    /// <summary>
    /// 先确定可见性，折叠牌在首次展开前不加载生物骨骼。
    /// </summary>
    private UIViewCreatureCardItemForFight CreateHandCard(CreatureBean creatureData, int index)
    {
        var obj = Instantiate(ui_CardContent.gameObject, ui_UIViewCreatureCardItemForFight.gameObject);
        var card = obj.GetComponent<UIViewCreatureCardItemForFight>();
        card.SetHandFolded(cardHand.IsFolded(index));
        card.SetData(creatureData, CardUseStateEnum.Fight, index);
        listCreatureCard.Add(card);
        return card;
    }

    /// <summary>
    /// 增量新增一张防御生物卡片(不重建整个列表，保留其它卡片的Rest/Fighting等状态)
    /// 已存在对应UUID的卡片时跳过，保证幂等(事件与同步双通道不会重复添加)
    /// </summary>
    /// <param name="creatureData">新增的防御生物数据</param>
    public void AddCreatureCard(CreatureBean creatureData)
    {
        if (creatureData == null)
            return;
        //幂等：已存在对应卡片则跳过
        for (int i = 0; i < listCreatureCard.Count; i++)
        {
            var existCardData = listCreatureCard[i].cardData;
            if (existCardData != null && existCardData.creatureData != null
                && existCardData.creatureData.creatureUUId.Equals(creatureData.creatureUUId))
            {
                return;
            }
        }

        cardHand.Measure(listCreatureCard.Count + 1);
        var itemCardView = CreateHandCard(creatureData, listCreatureCard.Count);
        cardHand.Arrange();

        //新卡片单独播放创建动画(由下方弹入带回弹，与首次加载一致)
        itemCardView.AnimForCreateShow(0);
    }

    /// <summary>
    /// 同步卡片列表与防御生物数据
    /// 用于补齐在UI关闭期间新增的生物(如选择深渊馈赠增殖时，UIFightMain已被馈赠界面关闭，事件无法送达)
    /// </summary>
    public void SyncCreatureCardList()
    {
        var gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        var listCreatureData = gameFightLogic.fightData.dlDefenseCreatureData.List;
        if (listCreatureData.IsNull())
            return;
        for (int i = 0; i < listCreatureData.Count; i++)
        {
            AddCreatureCard(listCreatureData[i]);
        }
    }

    /// <summary>
    /// 仅在卡数、容器或模板尺寸变化时重排，避免周期性 UI 刷新打断悬停。
    /// </summary>
    public void RefreshCardListPos()
    {
        if (cardHand != null && cardHand.Measure(listCreatureCard.Count))
            cardHand.Arrange();
    }

    /// <summary>
    /// 展示卡片创建动画(最后一张卡落位后广播 UIFightMain_CardCreateAnimEnd,供故事演出"首次进战斗"挂钩)
    /// </summary>
    public void ShowCardCreateAnim()
    {
        //无卡片可播时直接广播结束,防止挂钩方(故事演出)干等
        if (listCreatureCard.IsNull())
        {
            EventHandler.Instance.TriggerEvent(EventsInfo.UIFightMain_CardCreateAnimEnd);
            return;
        }
        int lastIndex = listCreatureCard.Count - 1;
        for (int i = 0; i < listCreatureCard.Count; i++)
        {
            var itemView = listCreatureCard[i];
            itemView.AnimForCreateShow(i, i == lastIndex ? () => EventHandler.Instance.TriggerEvent(EventsInfo.UIFightMain_CardCreateAnimEnd) : null);
        }
    }

    #region 卡片创建动画挂起/续播
    /// <summary>
    /// 挂起所有卡片的创建动画(战斗主UI关闭时):未播完的序列暂停,落位回调不会触发
    /// </summary>
    private void PauseCardCreateAnim()
    {
        if (listCreatureCard.IsNull())
            return;
        for (int i = 0; i < listCreatureCard.Count; i++)
        {
            var itemView = listCreatureCard[i];
            //Unity 对象判空必须走重载的 != null(已销毁的卡片不会被 ?. 拦下)
            if (itemView != null)
                itemView.PauseAnimForCreate();
        }
    }

    /// <summary>
    /// 续播被挂起的卡片创建动画(战斗主UI重新打开时):接着播完并照常广播 UIFightMain_CardCreateAnimEnd
    /// </summary>
    private void ResumeCardCreateAnim()
    {
        if (listCreatureCard.IsNull())
            return;
        for (int i = 0; i < listCreatureCard.Count; i++)
        {
            var itemView = listCreatureCard[i];
            if (itemView != null)
                itemView.ResumeAnimForCreate();
        }
    }
    #endregion

    /// <summary>
    /// 清空卡片
    /// </summary>
    public void ClearCardList()
    {
        if (listCreatureCard.IsNull())
            return;
        for (int i = 0; i < listCreatureCard.Count; i++)
        {
            var itemCard = listCreatureCard[i];
            DestroyImmediate(itemCard.gameObject);
        }
        listCreatureCard.Clear();
        cardHand.Measure(0, true);
    }

    #region 快捷按键
    /// <summary>
    /// 将 InputActionUIEnum.N1~N9 转换为对应的阵容卡片快捷键序号(1-9)；其它输入返回 -1。
    /// </summary>
    /// <param name="inputType">输入动作枚举</param>
    /// <returns>快捷键序号(1-9)；非数字键返回 -1</returns>
    private int GetPressKeyNumByInputAction(InputActionUIEnum inputType)
    {
        if (inputType >= InputActionUIEnum.N1 && inputType <= InputActionUIEnum.N9)
            return inputType - InputActionUIEnum.N1 + 1;
        return -1;
    }

    /// <summary>
    /// 按快捷键序号查找对应阵容卡片并执行选择/取消选择(切换)。
    /// </summary>
    /// <param name="pressKeyNum">快捷键序号(1-9)</param>
    private void HandleForPressKeySelectCard(int pressKeyNum)
    {
        for (int i = 0; i < listCreatureCard.Count; i++)
        {
            var itemCard = listCreatureCard[i];
            if (itemCard == null)
                continue;
            if (itemCard.PressKeyNum != pressKeyNum)
                continue;
            itemCard.HandleForPressKeySelect();
            break;
        }
    }
    #endregion

    #region 点击按钮
    public void OnClickForRemoveCreature()
    {
        if (touchControls != null)
        {
            touchControls.ToggleRemove();
            return;
        }
        var gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        gameFightLogic.SelectCreatureDestroy();
    }
    #endregion

    #region 事件
    /// <summary>
    /// 事件-选择卡片
    /// </summary>
    /// <param name="targetData"></param>
    public void EventForGameFightLogicSelectCard(UIViewCreatureCardItem targetView)
    {
        // 快捷键始终对应原阵容序号，被选中的折叠牌需要展开以显示选中框。
        if (targetView != null && targetView.Hand == cardHand)
            cardHand.RevealSelection(targetView.cardData.originalSibling);
    }

    /// <summary>
    /// 事件-取消选择的卡片
    /// </summary>
    public void EventForGameFightLogicUnSelectCard(UIViewCreatureCardItem targetView)
    {

    }

    /// <summary>
    /// 事件-放置卡片
    /// </summary>
    public void EventForGameFightLogicPutCard(UIViewCreatureCardItem targetView)
    {
        RefreshUIData();
    }

    /// <summary>
    /// 事件-新增防御生物(如深渊馈赠增殖复制)
    /// UI处于打开状态时通过该事件实时增量加卡；若UI关闭期间触发(事件丢失)，由重开时的SyncCreatureCardList补齐
    /// </summary>
    public void EventForDefenseCreatureAdd(CreatureBean creatureData)
    {
        AddCreatureCard(creatureData);
    }

    /// <summary>
    /// 事件-焦点选中卡片
    /// </summary>
    public void EventForCardPointerEnter(UIViewCreatureCardItem targetView)
    {
        cardHand.Enter(targetView);
    }

    /// <summary>
    /// 事件-焦点离开
    /// </summary>
    public void EventForCardPointerExit(UIViewCreatureCardItem targetView)
    {
        cardHand.Exit(targetView);
    }

    /// <summary>
    /// 事件-点击
    /// </summary>
    public void EventForOnClickSelect(UIViewCreatureCardItem targetView)
    {
        //战斗中的卡片不能点击
        if (targetView.cardData.cardState == CardStateEnum.Fighting)
            return;
        //CD中的卡片不能点击
        if (targetView.cardData.cardState == CardStateEnum.FightRest)
            return;
        GameFightLogic fightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        fightLogic.SelectCard(targetView);
    }
    #endregion
}
