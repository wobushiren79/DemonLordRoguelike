using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

//战斗卡片特殊设置
public partial class UIViewCreatureCardItemForFight : UIViewCreatureCardItem, IPointerExitHandler
{
    // 进入休息状态时记录的总冷却时间，手牌展开和折叠共用同一基准。
    private float fightRestRCDTime;

    //本卡魔物当前承载的深渊馈赠Item缓存池(按作用个数动态复用，避免反复实例化)
    protected List<Image> listAbyssalBlessingItem = new List<Image>();
    //收集「作用在本魔物身上」的深渊馈赠的复用缓冲(避免每次刷新分配新List)
    protected List<AbyssalBlessingEntityBean> listAbyssalBlessingForCreature = new List<AbyssalBlessingEntityBean>();

    //卡片快捷按键(1-9)，按阵容排序分配；-1 表示无快捷键(阵容序号超过9)
    protected int pressKeyNum = -1;

    #region 战斗数据
    /// <summary>
    /// 当前卡片的快捷按键序号(1-9)；-1 表示无快捷键(阵容序号超过9)。
    /// 由 UIFightMain 接收 InputActionUIEnum.N1~N9 后按此序号派发选择。
    /// </summary>
    public int PressKeyNum => pressKeyNum;

    /// <summary>从战斗计时读取剩余休整时间，折叠卡与总览不依赖倒计时文本刷新。</summary>
    public float RemainingRestTime => Mathf.Max(0f, fightRestRCDTime - cardData.creatureData.RCDTimeUpdate);

    /// <summary>
    /// 仅在展开的休息卡片上逐帧刷新倒计时，实际计时由战斗逻辑维护。
    /// </summary>
    private void Update()
    {
        if (IsHandFolded || cardData.cardState != CardStateEnum.FightRest || fightRestRCDTime <= 0f)
            return;
        if (GameHandler.Instance.manager.GetGameState() == GameStateEnum.Gaming)
            RefreshRestCountdown();
    }

    /// <summary>
    /// 用当前复活进度绘制剩余秒数和遮罩，展开卡片时可立即恢复。
    /// </summary>
    private void RefreshRestCountdown()
    {
        float remaining = RemainingRestTime;
        SetCDTime($"{Mathf.CeilToInt(remaining)}", remaining / fightRestRCDTime);
    }

    /// <summary>
    /// 根据战斗数据绑定卡片，按从零开始的阵容序号分配快捷键，渲染层级变化不影响顺序。
    /// </summary>
    public void SetData(CreatureBean creatureData, CardUseStateEnum cardUseState, int index)
    {
        //判断一下场上是否已经有该生物
        GameFightLogic gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        //如果场上已经有该生物 则设置为战斗中
        if (gameFightLogic.fightData.GetCreatureById(creatureData.creatureUUId, CreatureFightTypeEnum.FightDefense) != null)
        {
            this.cardData.cardState = CardStateEnum.Fighting;
        }
        //如果场上没有该生物 则设置为待机
        else
        {
            this.cardData.cardState = CardStateEnum.FightIdle;
        }

        this.cardData.originalSibling = index;
        gameObject.name = $"UIViewCreatureCardItem_{index}";
        //战斗事件
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.GameFightLogic_SelectCard, EventForGameFightLogicSelectCard);
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.GameFightLogic_UnSelectCard, EventForGameFightLogicUnSelectCard);
        RegisterEvent<UIViewCreatureCardItem>(EventsInfo.GameFightLogic_PutCard, EventForGameFightLogicPutCard);
        RegisterEvent<string, CreatureStateEnum>(EventsInfo.GameFightLogic_CreatureChangeState, EventForGameFightLogicCreatureChangeState);
        //深渊馈赠变化事件(本魔物承载的单体定向馈赠增减时刷新展示)
        RegisterEvent<AbyssalBlessingEntityBean>(EventsInfo.Buff_AbyssalBlessingChange, EventForAbyssalBlessingChange);

        base.SetData(creatureData, cardUseState);
        if (AndroidHud.Active && gameFightLogic.IsSkipPutCardMPCost())
            SetCreateMP(0);
        SetPressKey(index);
        RefreshAbyssalBlessing();
    }
    #endregion

    #region 快捷按键
    /// <summary>
    /// 前九个阵容槽位绑定按键 1 至 9，折叠卡片保留按键。
    /// </summary>
    public void SetPressKey(int index)
    {
        pressKeyNum = index >= 0 && index < 9 ? index + 1 : -1;
        RefreshPressKeyTip();
    }

    /// <summary>
    /// 折叠期间禁止全局设置重新显示提示，展开后继续遵循按键提示开关。
    /// </summary>
    private void RefreshPressKeyTip()
    {
        if (ui_UIViewPressCommon == null)
            return;
        if (AndroidHud.Active || IsHandFolded || pressKeyNum < 1)
            ui_UIViewPressCommon.HideForNoKey();
        else
            ui_UIViewPressCommon.SetData($"{pressKeyNum}");
    }

    /// <summary>
    /// 快捷按键选择处理：等效于点击该卡片进行选择；若该卡片已处于选中状态，再次触发则取消选中(切换效果)。
    /// 由 UIFightMain 接收 InputActionUIEnum.N1~N9 后按 pressKeyNum 派发调用(替代旧的 Input.GetKeyDown 轮询)。
    /// 战斗中/CD中的卡片不可选择(与点击逻辑一致，最终由 UIFightMain.EventForOnClickSelect 校验)。
    /// </summary>
    public void HandleForPressKeySelect()
    {
        if (pressKeyNum < 1 || pressKeyNum > 9)
            return;
        //游戏中才响应快捷键
        if (GameHandler.Instance.manager.GetGameState() != GameStateEnum.Gaming)
            return;
        //屏幕锁定/弹窗遮挡时(与按钮点击同一门禁)不响应快捷键
        if (!UIHandler.Instance.manager.CanClickUIButtons)
            return;
        //战斗中/CD中的卡片不可选择
        if (cardData.cardState == CardStateEnum.Fighting || cardData.cardState == CardStateEnum.FightRest)
            return;
        //已选中时再次触发同一快捷键则取消选中
        if (cardData.cardState == CardStateEnum.FightSelect)
        {
            GameHandler.Instance.manager.GetGameLogic<GameFightLogic>().UnSelectCard();
            return;
        }
        //触发与点击相同的选择流程
        OnClickSelect();
    }
    #endregion

    #region 手牌显示
    /// <summary>
    /// 切换卡片显示范围，同步按键、战斗状态与馈赠图标，保留选择和冷却进度。
    /// </summary>
    public override void SetHandFolded(bool folded)
    {
        if (IsHandFolded == folded)
            return;
        base.SetHandFolded(folded);
        RefreshPressKeyTip();
        RefreshFightIndicators(cardData.cardState);
        RefreshAbyssalBlessing();
    }

    /// <summary>
    /// 战斗状态更新时记录休息总时长，折叠期间也接收状态变化。
    /// </summary>
    public override void RefreshCardState(CardStateEnum cardState)
    {
        if (cardState == CardStateEnum.FightRest)
            fightRestRCDTime = cardData.creatureData.GetAttribute(CreatureAttributeTypeEnum.RCD, true);
        RefreshFightIndicators(cardState);
    }

    /// <summary>
    /// 按展开状态绘制选中框、上场遮罩和复活倒计时。
    /// </summary>
    private void RefreshFightIndicators(CardStateEnum cardState)
    {
        base.RefreshCardState(cardState);
        if (IsHandFolded)
            return;

        switch (cardState)
        {
            case CardStateEnum.FightSelect:
                ui_SelectBg.gameObject.SetActive(true);
                break;
            case CardStateEnum.Fighting:
                ui_Mask.gameObject.SetActive(true);
                break;
            case CardStateEnum.FightRest:
                ui_Mask.gameObject.SetActive(true);
                if (fightRestRCDTime > 0f)
                {
                    ui_CDTime.gameObject.SetActive(true);
                    RefreshRestCountdown();
                }
                break;
        }
    }
    #endregion

    #region 触摸相关事件
    /// <summary>
    /// 通知战斗界面展开悬停区域，并高亮已上场的对应魔物。
    /// </summary>
    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);
        TriggerEvent(EventsInfo.UIViewCreatureCardItem_OnPointerEnter, (UIViewCreatureCardItem)this);
        ShowFieldCreatureOutline();
    }

    /// <summary>
    /// 通知战斗界面结束悬停并收起场上魔物描边。
    /// </summary>
    void IPointerExitHandler.OnPointerExit(PointerEventData eventData)
    {
        TriggerEvent(EventsInfo.UIViewCreatureCardItem_OnPointerExit, (UIViewCreatureCardItem)this);
        CreatureHandler.Instance.HideCreatureOutlinePreview();
    }

    /// <summary>
    /// 若本卡对应的魔物已在场上(防守生物)，则显示其描边高亮
    /// </summary>
    void ShowFieldCreatureOutline()
    {
        if (cardData == null || cardData.creatureData == null)
            return;
        GameFightLogic gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        if (gameFightLogic == null || gameFightLogic.fightData == null)
            return;
        //场上存在该 UUID 的防守生物才高亮(待机/CD中等未上场返回 null)
        FightCreatureEntity fieldEntity = gameFightLogic.fightData.GetCreatureById(cardData.creatureData.creatureUUId, CreatureFightTypeEnum.FightDefense);
        if (fieldEntity != null)
            CreatureHandler.Instance.ShowCreatureOutlinePreview(fieldEntity);
    }
    #endregion

    #region 事件
    /// <summary>
    /// 事件-选择卡片
    /// </summary>
    /// <param name="targetData"></param>
    public void EventForGameFightLogicSelectCard(UIViewCreatureCardItem targetView)
    {
        if (this != targetView)
        {
            switch (cardData.cardState)
            {
                //如果是其他选择状态 要取消选择
                case CardStateEnum.FightSelect:
                    SetCardState(CardStateEnum.FightIdle);
                    break;
                default:
                    break;
            }
        }
        else
        {
            //设置卡片状态
            SetCardState(CardStateEnum.FightSelect);
        }
    }

    /// <summary>
    /// 事件-取消选择的卡片
    /// </summary>
    public void EventForGameFightLogicUnSelectCard(UIViewCreatureCardItem targetView)
    {
        //设置卡片状态
        switch (cardData.cardState)
        {
            case CardStateEnum.FightSelect:
                SetCardState(CardStateEnum.FightIdle);
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// 事件-放置卡片
    /// </summary>
    public void EventForGameFightLogicPutCard(UIViewCreatureCardItem targetView)
    {
        if (this != targetView)
            return;
        //设置卡片状态
        SetCardState(CardStateEnum.Fighting);
    }

    /// <summary>
    /// 事件-生物状态修改
    /// </summary>
    public void EventForGameFightLogicCreatureChangeState(string creatureUUID, CreatureStateEnum creatureState)
    {
        if (!cardData.creatureData.creatureUUId.Equals(creatureUUID))
            return;
        if (creatureState == CreatureStateEnum.Idle)
        {
            SetCardState(CardStateEnum.FightIdle);
        }
        else if (creatureState == CreatureStateEnum.Rest)
        {
            SetCardState(CardStateEnum.FightRest);
        }
    }
    #endregion

    #region 深渊馈赠展示
    /// <summary>
    /// 事件-深渊馈赠变化：本魔物承载的单体定向馈赠可能增减，刷新展示。
    /// </summary>
    public void EventForAbyssalBlessingChange(AbyssalBlessingEntityBean abyssalBlessingEntityBean)
    {
        RefreshAbyssalBlessing();
    }

    /// <summary>
    /// 折叠时隐藏馈赠容器，展开时按当前实际生效的馈赠刷新图标。
    /// </summary>
    public void RefreshAbyssalBlessing()
    {
        if (ui_AbyssalBlessingContent == null || ui_AbyssalBlessingItem == null)
            return;
        if (IsHandFolded)
        {
            ui_AbyssalBlessingContent.gameObject.SetActive(false);
            return;
        }
        //收集作用在本魔物身上的深渊馈赠(领域查询统一下沉到 AbyssalBlessingUtil；战斗卡片魔物固定 FightDefense)
        AbyssalBlessingUtil.CollectAbyssalBlessingEntityBean(cardData?.creatureData, CreatureFightTypeEnum.FightDefense, listAbyssalBlessingForCreature);
        //先全部隐藏缓存池
        for (int i = 0; i < listAbyssalBlessingItem.Count; i++)
            listAbyssalBlessingItem[i].gameObject.SetActive(false);
        //无馈赠时整个容器隐藏
        ui_AbyssalBlessingContent.gameObject.SetActive(listAbyssalBlessingForCreature.Count > 0);
        //按作用个数复用/补充 Item 并设置图标
        for (int i = 0; i < listAbyssalBlessingForCreature.Count; i++)
        {
            Image itemView = GetOrCreateAbyssalBlessingItem(i);
            IconHandler.Instance.SetAbyssalBlessingIcon(listAbyssalBlessingForCreature[i].abyssalBlessingInfo.icon_res, itemView);
            itemView.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// 从缓存池获取第 index 个深渊馈赠 Item，不足则克隆模板 ui_AbyssalBlessingItem 补充。
    /// </summary>
    protected Image GetOrCreateAbyssalBlessingItem(int index)
    {
        if (index < listAbyssalBlessingItem.Count)
            return listAbyssalBlessingItem[index];
        GameObject newObj = Instantiate(ui_AbyssalBlessingItem.gameObject, ui_AbyssalBlessingContent);
        Image newItem = newObj.GetComponent<Image>();
        listAbyssalBlessingItem.Add(newItem);
        return newItem;
    }
    #endregion
}
