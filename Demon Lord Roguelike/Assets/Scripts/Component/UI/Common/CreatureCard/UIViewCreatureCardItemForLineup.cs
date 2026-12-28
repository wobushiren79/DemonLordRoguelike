using UnityEngine;
using UnityEngine.EventSystems;

//阵容行卡片特殊设置(仅阵容行内使用,支持拖拽换位;阵容管理的生物列表请用 UIViewCreatureCardItemForLineupList)
public partial class UIViewCreatureCardItemForLineup : UIViewCreatureCardItem, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerExitHandler
{
    //是否正在拖拽(用于屏蔽拖拽结束瞬间误触发的点击移除)
    protected bool isDragging = false;
    //按下时指针与卡片中心的横向偏移(避免拖拽瞬间卡片跳到指针处)
    protected float dragOffsetX = 0f;

    #region 重写
    /// <summary>
    /// 切换阵容或回收卡片可能中断拖拽，不能把拖动标记带到下次复用。
    /// </summary>
    public override void OnDisable()
    {
        isDragging = false;
        base.OnDisable();
    }

    /// <summary>
    /// 点击选择：拖拽结束瞬间不触发点击(否则会被当成点击移除)
    /// </summary>
    public override void OnClickSelect()
    {
        if (isDragging)
            return;
        base.OnClickSelect();
    }
    #endregion

    #region 触摸相关事件
    /// <summary>
    /// 触摸-进入：派发悬停事件由管理器置顶本卡(拖拽中管理器会忽略,保证拖拽卡始终最上)
    /// </summary>
    public override void OnPointerEnter(PointerEventData eventData)
    {
        //基类统一播放悬停卡片音效(sound_card_7)
        base.OnPointerEnter(eventData);
        TriggerEvent(EventsInfo.UIViewCreatureCardItem_OnPointerEnter, (UIViewCreatureCardItem)this);
    }

    /// <summary>
    /// 触摸-退出：派发离开事件由管理器按槽位还原层级
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        TriggerEvent(EventsInfo.UIViewCreatureCardItem_OnPointerExit, (UIViewCreatureCardItem)this);
    }
    #endregion

    #region 拖拽换位
    /// <summary>
    /// 开始拖拽时按展开后的目标槽位记录抓取偏移，避免中断贴边动画后跳位。
    /// </summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        //仅阵容卡片可拖拽换位
        if (cardData.cardUseState != CardUseStateEnum.Lineup || Hand == null || eventData.button != PointerEventData.InputButton.Left)
            return;
        isDragging = true;
        eventData.eligibleForClick = false;
        ui_BtnSelect_PopupButtonCommonView.ClearData();
        //开始拖拽即复位动画状态(杀残留序列+缩放/透明度回满),出现动画未播完时立刻恢复不透明并跟手
        ResetCardAnimStateForReuse();
        dragOffsetX = 0f;
        RectTransform parentRect = transform.parent as RectTransform;
        if (parentRect != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.pressPosition, eventData.pressEventCamera, out Vector2 localPoint))
        {
            float offset = cardData.originalCardPos.x + parentRect.rect.center.x - localPoint.x;
            float halfWidth = rectTransform.rect.width * 0.5f;
            dragOffsetX = Mathf.Clamp(offset, -halfWidth, halfWidth);
        }
        TriggerEvent(EventsInfo.UIViewCreatureCardItem_OnBeginDrag, (UIViewCreatureCardItem)this);
    }

    /// <summary>
    /// 拖拽时沿手牌弧线跟随指针，预览松手后的插入位置。
    /// </summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging)
            return;
        RectTransform parentRect = transform.parent as RectTransform;
        if (parentRect != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
        {
            Hand.Drag(localPoint, dragOffsetX);
        }
    }

    /// <summary>
    /// 结束拖拽：派发结束拖拽事件由管理器换位夹回，清除拖拽标记
    /// </summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isDragging)
            return;
        // 松手帧可能不再派发 OnDrag，补取最后一次指针坐标。
        OnDrag(eventData);
        TriggerEvent(EventsInfo.UIViewCreatureCardItem_OnEndDrag, (UIViewCreatureCardItem)this);
        isDragging = false;
    }
    #endregion
}
