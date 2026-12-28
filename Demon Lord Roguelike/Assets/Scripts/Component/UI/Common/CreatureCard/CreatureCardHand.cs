using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 战斗和阵容共用的单排手牌。槽位按数据顺序计算，牌面动画、置顶和拖拽均不改变命中顺序。
/// </summary>
public sealed class CreatureCardHand
{
    private const float MoveTolerancePixels = 3f;
    private const float SlideDuration = 0.15f;

    private readonly RectTransform content;
    private readonly RectTransform template;
    private readonly IReadOnlyList<UIViewCreatureCardItem> cards;
    private readonly float baseline;
    private readonly bool touchLayout;
    private int count, first, visible;
    private float width, cardWidth, cardHeight, gap, edge, span, bend, pivotOffset;
    private int hovered = -1;
    private int dragFrom = -1;
    private int dragTo = -1;

    // 以最后一次换牌的位置为起点，慢速移动也能累计越过容错区。
    private int aimIndex = -1;
    private float aimX;
    private int hitFrame = -1;
    private int hitIndex;
    private Vector2 hitScreenPoint;
    private bool waitForPointerMove;

    /// <summary>
    /// baseline 是相对容器中心的卡牌轴心高度，战斗卡的轴心在下沿，阵容卡在中心。
    /// </summary>
    public CreatureCardHand(RectTransform content, RectTransform template, IReadOnlyList<UIViewCreatureCardItem> cards, float baseline, bool touchLayout = false)
    {
        this.content = content;
        this.template = template;
        this.cards = cards;
        this.baseline = baseline;
        this.touchLayout = touchLayout;
    }

    #region 容量与弧线
    /// <summary>
    /// 先给每张折叠牌预留一条可命中的牌边，再用余量放整牌。返回是否需要重新排布。
    /// </summary>
    public bool Measure(int total, bool reset = false)
    {
        float newWidth = content.rect.width;
        Vector2 size = template.rect.size;
        if (!reset && total == count && Mathf.Approximately(width, newWidth)
            && Mathf.Approximately(cardWidth, size.x) && Mathf.Approximately(cardHeight, size.y))
            return false;

        bool atEnd = first > 0 && first + visible == count;
        if (reset || total < count)
        {
            hovered = dragFrom = dragTo = -1;
            if (reset)
                first = 0;
        }
        aimIndex = -1;
        waitForPointerMove = false;
        hitFrame = -1;
        count = total;
        width = newWidth;
        cardWidth = Mathf.Max(1f, size.x);
        cardHeight = size.y;
        pivotOffset = (0.5f - template.pivot.y) * cardHeight;
        if (count == 0)
        {
            first = visible = 0;
            return true;
        }

        float available = Mathf.Max(cardWidth + (count - 1) * 0.01f, width - 2 * Mathf.Clamp(width * 0.018f, 10f, 34f));
        gap = Mathf.Clamp(Mathf.Round(cardWidth * 0.055f), 4f, 8f);
        float reserve = Mathf.Min(Mathf.Max(5.2f, width * 0.0054f), (available - 2 * (cardWidth + gap)) / Mathf.Max(1, count - 2));
        reserve = Mathf.Clamp(reserve, 1.6f, 10f);
        // 触控时整叠牌边共同翻页，不需要逐条点中。限制总宽，避免大量增殖挤占整牌。
        if (touchLayout)
            reserve = Mathf.Min(reserve, 1.2f * cardWidth / Mathf.Max(1, count - 2));
        visible = Mathf.Clamp(Mathf.FloorToInt((available - count * reserve + gap) / (cardWidth + gap - reserve)), 1, count);
        float fullWidth = visible * (cardWidth + gap) - gap;
        edge = count > visible ? Mathf.Min(reserve * 1.11f, (available - fullWidth) / (count - visible)) : 0f;
        span = fullWidth + (count - visible) * edge;
        bend = Mathf.Min(cardWidth * 0.14f, span * 0.015f);
        first = Mathf.Clamp(atEnd && !reset ? count - visible : first, 0, count - visible);
        Reveal(dragTo >= 0 ? dragTo : hovered);
        return true;
    }

    /// <summary>
    /// 存在窄边时，悬停牌只上抬，以免放大后盖住紧邻的牌边。
    /// </summary>
    public bool HasFoldedCards => visible < count;

    /// <summary>
    /// 判断指定槽位是否只显示牌边，可在绑定数据前调用以跳过首次骨骼加载。
    /// </summary>
    public bool IsFolded(int slot)
    {
        return slot < first || slot >= first + visible;
    }

    /// <summary>
    /// 左侧牌向右展开成为首张，右侧牌向左展开成为末张。外侧牌边位置保持不变。
    /// </summary>
    public bool Reveal(int slot)
    {
        if (slot < 0 || slot >= count || !IsFolded(slot))
            return false;
        first = slot < first ? slot : slot - visible + 1;
        return true;
    }

    /// <summary>
    /// 计算牌面中心的横坐标，完整牌之间留间隙，两侧牌边连续排列。
    /// </summary>
    private float GetCenterX(int slot)
    {
        if (slot < first)
            return -span * 0.5f + (slot + 0.5f) * edge;
        if (slot >= first + visible)
            return span * 0.5f - (count - slot - 0.5f) * edge;
        return -span * 0.5f + first * edge + (slot - first) * (cardWidth + gap) + cardWidth * 0.5f;
    }

    /// <summary>
    /// 沿浅抛物线的切线旋转。补偿底部轴心旋转产生的水平偏移，保证窄牌边和命中区域对齐。
    /// </summary>
    private Vector2 GetPose(float x, out float angle)
    {
        float u = 2f * x / span;
        float radians = -Mathf.Atan(4f * bend * u / span);
        angle = radians * Mathf.Rad2Deg;
        return new Vector2(x + pivotOffset * Mathf.Sin(radians), baseline + bend * (0.5f - u * u) + pivotOffset * (1f - Mathf.Cos(radians)));
    }
    #endregion

    #region 显示与层级
    /// <summary>
    /// 同步折叠与目标位置。贴边展开时让牌宽与位移共用同一缓动，阵容入场和换位仍可接管位移。
    /// </summary>
    public void Arrange(bool animate = false, bool positionCards = true)
    {
        for (int i = 0; i < count; i++)
        {
            var card = cards[i];
            int slot = GetPreviewSlot(i);
            Vector2 target = GetPose(GetCenterX(slot), out float angle);
            bool folded = IsFolded(slot);
            // 连续扫动和拖动时，未换槽的卡片继续已有的补间。
            if (animate && card.Hand == this && folded == card.IsHandFolded && card.cardData.originalCardPos == target)
                continue;
            card.cardData.originalSibling = i;
            card.cardData.originalCardPos = target;
            RectTransform rect = card.rectTransform;
            RectTransform board = card.ui_CardBgBorad.rectTransform;
            float fromWidth = animate ? board.rect.width * rect.localScale.x : cardWidth;
            card.BindHand(this, width);
            card.SetHandFolded(folded);
            // 只缩窄九宫格底板，按钮尺寸和卡牌轴心始终不变。
            float boardWidth = folded ? edge - Mathf.Min(0.65f, edge * 0.1f) : cardWidth;
            board.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, boardWidth);
            if (i == dragFrom)
                continue;

            // 发牌序列负责在结束时使用最新位置，不能打断末张牌的引导事件。
            if (!positionCards || (card is UIViewCreatureCardItemForFight fight && fight.IsPlayingCreateAnim()))
            {
                rect.localRotation = Quaternion.Euler(0, 0, angle);
                continue;
            }
            card.ResetCardAnimStateForReuse();
            if (animate && ((rect.anchoredPosition - target).sqrMagnitude > 0.01f || Mathf.Abs(fromWidth - boardWidth) > 0.1f))
            {
                AnimateWidth(rect, board, folded, fromWidth, boardWidth);
                rect.DOAnchorPos(target, SlideDuration).SetEase(Ease.OutCubic).SetUpdate(true);
                rect.DOLocalRotate(new Vector3(0, 0, angle), SlideDuration).SetEase(Ease.OutCubic).SetUpdate(true);
            }
            else
            {
                rect.anchoredPosition = target;
                rect.localRotation = Quaternion.Euler(0, 0, angle);
            }
        }
        RestoreLayers();
    }

    /// <summary>
    /// 展开时从当前可见宽度拉开卡面，收起时只缩窄底板，Spine 已停绘。
    /// </summary>
    private static void AnimateWidth(RectTransform rect, RectTransform board, bool folded, float fromWidth, float toWidth)
    {
        if (Mathf.Abs(fromWidth - toWidth) <= 0.1f)
            return;
        if (folded)
        {
            // 与位移共用根节点目标，重排、拖拽和回收时可统一中断。
            Vector2 targetSize = board.sizeDelta;
            board.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fromWidth);
            board.DOSizeDelta(targetSize, SlideDuration).SetTarget(rect).SetEase(Ease.OutCubic).SetUpdate(true);
        }
        else
        {
            rect.localScale = new Vector3(fromWidth / toWidth, 1f, 1f);
            rect.DOScaleX(1f, SlideDuration).SetEase(Ease.OutCubic).SetUpdate(true);
        }
    }

    /// <summary>
    /// 牌边在下，展开牌在上，当前悬停或拖动的牌始终在最上层。
    /// </summary>
    private void RestoreLayers()
    {
        for (int i = 0; i < count; i++)
        {
            if (!cards[i].IsHandFolded)
                cards[i].transform.SetAsLastSibling();
        }
        int top = dragFrom >= 0 ? dragFrom : hovered;
        if (top >= 0)
            cards[top].transform.SetAsLastSibling();
    }

    /// <summary>
    /// 按键选中窗口外的卡时清除旧焦点，避免静止的指针把展开区立即切回去。
    /// </summary>
    public void RevealSelection(int index)
    {
        if (!Reveal(index))
            return;
        waitForPointerMove = hovered >= 0;
        hovered = -1;
        aimIndex = -1;
        hitFrame = -1;
        Arrange(true);
    }

    /// <summary>
    /// 悬停窄边时向内展开，浏览完整牌面时保持当前布局。
    /// </summary>
    public void Enter(UIViewCreatureCardItem card)
    {
        if (dragFrom >= 0 || card.Hand != this)
            return;
        hovered = card.cardData.originalSibling;
        if (Reveal(hovered))
            Arrange(true);
        else
            card.transform.SetAsLastSibling();
    }

    /// <summary>
    /// 离开后保留当前展开区，方便再次选择。
    /// </summary>
    public void Exit(UIViewCreatureCardItem card)
    {
        if (card.Hand != this || hovered != card.cardData.originalSibling)
            return;
        if (hitFrame != Time.frameCount || hitIndex < 0 || hitIndex == hovered)
            aimIndex = -1;
        hovered = -1;
        if (dragFrom < 0)
            RestoreLayers();
    }
    #endregion

    #region 命中与连续扫牌
    /// <summary>展开区域的首个数据槽位，与渲染层级无关。</summary>
    public int FirstVisible => first;

    /// <summary>当前可以直接点选的整牌数量。</summary>
    public int VisibleCount => visible;

    /// <summary>每次按下独立投影到弧线槽位，手指之间不沿用鼠标悬停容差。</summary>
    public int TouchSlot(Vector2 screenPoint, Camera eventCamera)
    {
        if (count == 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(content, screenPoint, eventCamera, out Vector2 point))
            return -1;
        aimIndex = -1;
        return Aim(point - content.rect.center, false);
    }

    /// <summary>横滑移动整牌窗口，保留原槽位、折叠懒加载和发牌动画。</summary>
    public void ShiftWindow(int steps)
    {
        if (steps != 0 && HasFoldedCards)
            RevealSelection(Mathf.Clamp(first + steps + (steps > 0 ? visible - 1 : 0), 0, count - 1));
    }

    /// <summary>
    /// 同一帧同一指针只换算一次。由原按钮继续处理点击、气泡和拖拽，动画中的卡片不能抢走指针。
    /// </summary>
    public bool IsHit(int index, Vector2 screenPoint, Camera eventCamera)
    {
        if (dragFrom >= 0 || count == 0)
            return false;
        if (waitForPointerMove && screenPoint == hitScreenPoint)
            return false;
        waitForPointerMove = false;
        if (hitFrame != Time.frameCount || screenPoint != hitScreenPoint)
        {
            hitFrame = Time.frameCount;
            hitScreenPoint = screenPoint;
            hitIndex = -1;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(content, screenPoint, eventCamera, out Vector2 point))
                hitIndex = Aim(point - content.rect.center, false);
        }
        return hitIndex == index;
    }

    /// <summary>
    /// 将指针沿弧线法线投影到手牌中线，悬停和拖动用相同的槽位与容错区。
    /// </summary>
    private int Aim(Vector2 point, bool dragging)
    {
        float half = span * 0.5f;
        float localX = point.x;
        float dy = 0f;
        // 用第一次投影的位置修正切线斜率，减少在牌边上、下端的命中误差。
        for (int i = 0; i < 2; i++)
        {
            float u = Mathf.Clamp(localX / half, -1f, 1f);
            dy = point.y - baseline - pivotOffset - bend * (0.5f - u * u);
            localX = point.x - 4f * bend * u / span * Mathf.Clamp(dy, -cardHeight * 0.5f, cardHeight * 0.5f);
        }
        float top = cardHeight * 0.5f + (hovered >= 0 ? 25f : 4f);
        if (!dragging && (Mathf.Abs(localX) > half + 4f || dy < -cardHeight * 0.5f - 4f || dy > top))
        {
            aimIndex = -1;
            return -1;
        }

        float x = Mathf.Clamp(localX + half, 0f, span - 0.001f);
        int index = GetSlotAt(x);
        if (index == aimIndex)
            return index;
        if (aimIndex >= 0 && !IsFolded(aimIndex) && WithinTolerance(point.x, x))
            return aimIndex;
        aimIndex = index;
        aimX = point.x;
        return index;
    }

    /// <summary>
    /// 按屏幕像素限制横向抖动。窄牌边按整像素下调阈值，避免逐像素移动时跳过下一张。
    /// </summary>
    private bool WithinTolerance(float pointerX, float projectedX)
    {
        // Overlay 画布下，容器的世界缩放就是每个局部单位对应的屏幕像素数。
        float pixelsPerUnit = Mathf.Max(0.001f, Mathf.Abs(content.lossyScale.x));
        float tolerance = MoveTolerancePixels;
        if (edge > 0f)
            tolerance = Mathf.Clamp(Mathf.Floor(edge * pixelsPerUnit * 0.9f), 1f, tolerance);
        if (Mathf.Abs(pointerX - aimX) * pixelsPerUnit < tolerance - 0.0001f)
            return true;

        // 进入整张牌后再返回边界时，稍微越过分界线才换牌，避免来回闪动。
        float inset = Mathf.Min(tolerance * 0.42f / pixelsPerUnit, (edge > 0f ? edge : cardWidth) * 0.2f);
        float left = first * edge + (aimIndex - first) * (cardWidth + gap);
        float min = left - (aimIndex == first ? 0f : gap * 0.5f);
        float max = left + cardWidth + (aimIndex == first + visible - 1 ? 0f : gap * 0.5f);
        return projectedX > min - inset && projectedX < max + inset;
    }

    /// <summary>
    /// 按当前左侧牌边、完整牌、右侧牌边分段反解位置，完整牌间隙归最近的一张。
    /// </summary>
    private int GetSlotAt(float x)
    {
        float left = first * edge;
        float right = left + visible * (cardWidth + gap) - gap;
        if (x < left && edge > 0f)
            return Mathf.Min(first - 1, Mathf.FloorToInt(x / edge));
        if (x >= right && edge > 0f)
            return Mathf.Min(count - 1, first + visible + Mathf.FloorToInt((x - right) / edge));
        return first + Mathf.Min(visible - 1, Mathf.FloorToInt((x - left + gap * 0.5f) / (cardWidth + gap)));
    }
    #endregion

    #region 阵容拖拽
    /// <summary>
    /// 拖拽期间只预览插入后的顺序，松手才写入阵容。
    /// </summary>
    private int GetPreviewSlot(int index)
    {
        if (index == dragFrom)
            return dragTo;
        if (index > dragFrom && index <= dragTo)
            return index - 1;
        if (index < dragFrom && index >= dragTo)
            return index + 1;
        return index;
    }

    /// <summary>
    /// 接管拖拽牌，保留起始槽位并丢弃其他卡片的悬停记录。
    /// </summary>
    public void BeginDrag(UIViewCreatureCardItem card)
    {
        hovered = -1;
        dragFrom = dragTo = card.cardData.originalSibling;
        if (aimIndex != dragFrom)
            aimIndex = -1;
        card.transform.SetAsLastSibling();
    }

    /// <summary>
    /// 拖动时沿弧线跟手，贴边展开并为指针所在槽位留出插入空间。
    /// </summary>
    public void Drag(Vector2 localPoint, float offsetX)
    {
        if (dragFrom < 0)
            return;
        Vector2 point = localPoint - content.rect.center;
        int slot = Aim(point, true);
        if (dragTo != slot)
        {
            dragTo = slot;
            Reveal(slot);
            Arrange(true);
        }
        float x = Mathf.Clamp(point.x + offsetX, -span * 0.5f, span * 0.5f);
        RectTransform rect = cards[dragFrom].rectTransform;
        rect.anchoredPosition = GetPose(x, out float angle);
        rect.localRotation = Quaternion.Euler(0, 0, angle);
    }

    /// <summary>
    /// 松手时返回预览中的槽位，避免窗口已移动后再反算一次落点。
    /// </summary>
    public int EndDrag()
    {
        int slot = dragTo;
        hovered = dragFrom = dragTo = -1;
        // 目标卡刚插入这个槽位，停在原牌边上的鼠标仍应命中它。
        hitFrame = -1;
        return slot;
    }
    #endregion
}
