using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static AndroidHud;

/// <summary>横屏战斗底栏。触控只移动弧形手牌的展开窗口，卡片和战斗状态仍由 UIFightMain 管理。</summary>
public sealed class AndroidFightHand : MonoBehaviour
{
    public Action<FightCreatureEntity> Locate;
    public Action OnChoose;

    private const float CardWidth = 52f;
    private static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
    private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
    private static readonly Color32 LowMana = new Color32(174, 174, 174, 255);

    private UIFightMain host;
    private RectTransform root;
    private AndroidTouchButton strip, roster;
    private Image manaPanel, selectedPanel;
    private TextMeshProUGUI mana, selectedLabel;
    private UIViewCreatureCardItem selected;
    private bool selectedLowMana;
    private float dp;
    private int currentMP = -1, maxMP = -1;
    private int shownFirst = -1, shownLast = -1, shownCount = -1;
    private bool free;
    private GTaskCancel refreshCancel, holdCancel;

    /// <summary>读取当前战斗使用的手牌，重开战斗或增殖时不另存一份卡片列表。</summary>
    private CreatureCardHand Hand => host.listCreatureCard.Count == 0 ? null : host.listCreatureCard[0].Hand;

    /// <summary>选择、定位和翻牌均遵守战斗及 UI 的输入门禁。</summary>
    private bool CanUse => CanInteract && GameHandler.Instance.manager.GetGameLogic<GameFightLogic>()?.GetGameState() == GameStateEnum.Gaming
        && GameControlHandler.Instance.manager.controlForGameFight.enabledControl;

    #region 底栏布局与消耗
    /// <summary>仅手机战斗手牌用统一的触摸区替代悬停射线，保留原卡片、动画和剧情高亮目标。</summary>
    public void Init(UIFightMain owner)
    {
        host = owner;
        root = (RectTransform)transform;
        host.ui_CardContent.SetParent(root, false);
        host.ui_CardContent.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        strip = TouchArea(root, "HandTouch");
        roster = Button(root, "Roster", T("阵容", "Roster"), OpenOverview);
        manaPanel = FramedPanel(root, "Mana", raycast: true);
        mana = Label(manaPanel.transform, "Amount", "", 32);
        mana.enableAutoSizing = true;
        selectedPanel = FramedPanel(root, "Selection", raycast: true);
        selectedLabel = Label(selectedPanel.transform, "NameAndCost", "", 32);
        selectedLabel.enableAutoSizing = true;
        selectedPanel.gameObject.SetActive(false);
        Layout();
        if (isActiveAndEnabled)
            _ = RefreshLoop();
    }

    /// <summary>安全区宽度改变后重算可容纳的整牌数，左右各留 85dp 给阵容和撤下。</summary>
    private void Layout()
    {
        dp = Scale(root);
        RectTransform content = host.ui_CardContent;
        float scale = CardWidth * dp / host.ui_UIViewCreatureCardItemForFight.rect.width;
        float width = root.rect.width - 170f * dp;
        content.localScale = Vector3.one * scale;
        Place(content, Bottom, Bottom, 0, 4f * dp, width / scale, content.rect.height);
        host.RefreshCardListPos();
        Place(strip, Bottom, Bottom, 0, 0, width, 98f * dp);
        Place(roster, Vector2.zero, Vector2.zero, 7f * dp, 6f * dp, 70f * dp, 52f * dp);
        Place(manaPanel, Vector2.zero, Vector2.zero, 7f * dp, 62f * dp, 70f * dp, 32f * dp);
        Place(selectedPanel, Bottom, Bottom, 0, 97f * dp, Mathf.Min(248f * dp, width), 21f * dp);
        selectedLabel.fontSizeMin = 10f * dp;
        selectedLabel.fontSizeMax = 14f * dp;
        roster.Label.fontSizeMin = mana.fontSizeMin = 9f * dp;
        roster.Label.fontSizeMax = 14f * dp;
        mana.fontSizeMax = 13f * dp;
        if (IsOverviewOpen)
            LayoutOverview();
    }

    /// <summary>适应横屏切换和编辑器预览尺寸变化。</summary>
    private void OnRectTransformDimensionsChange()
    {
        if (selectedLabel == null || root.rect.width <= 0)
            return;
        CancelGesture();
        Layout();
    }

    /// <summary>战斗菜单或馈赠返回后继续同步，增殖由原列表的增量逻辑处理。</summary>
    private void OnEnable()
    {
        if (host == null)
            return;
        Layout();
        _ = RefreshLoop();
    }

    /// <summary>禁用时清掉在途手势和浮层。</summary>
    private void OnDisable()
    {
        refreshCancel?.Cancel();
        CloseOverview();
    }

    /// <summary>低频读取魔力和休整进度，0 倍速也可正常浏览。</summary>
    private async UniTaskVoid RefreshLoop()
    {
        if (refreshCancel == null)
            refreshCancel = GTask.NewCancel(gameObject);
        else
            refreshCancel.Reset();
        while (true)
        {
            var logic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
            if (logic?.fightData != null)
            {
                RefreshMana(logic);
                if ((pressId.HasValue || IsOverviewOpen) && !CanUse)
                    CloseOverview();
                if (IsOverviewOpen && !pressId.HasValue)
                    RefreshGrid();
            }
            await GTask.WaitReal(0.15f, refreshCancel);
        }
    }

    /// <summary>魔力不足只提示，最终能否放置仍由 GameFightLogic 校验。无限魔力关卡按实际消耗 0 显示。</summary>
    private void RefreshMana(GameFightLogic logic)
    {
        var core = logic.fightData.fightDefenseCoreCreature?.fightCreatureData;
        bool skip = logic.IsSkipPutCardMPCost();
        int now = core == null ? 0 : Mathf.FloorToInt(core.MPCurrent);
        int max = core == null ? 0 : Mathf.FloorToInt(core.GetAttribute(CreatureAttributeTypeEnum.MP));
        if (now != currentMP || max != maxMP || skip != free)
        {
            currentMP = now;
            maxMP = max;
            free = skip;
            mana.text = free ? T("无限魔力", "Free MP") : $"MP\n{now}/{max}";
        }

        RefreshSelection(logic.selectCreatureCard);
        var hand = Hand;
        int first = hand?.FirstVisible ?? 0;
        int last = first + (hand?.VisibleCount ?? 0);
        int count = host.listCreatureCard.Count;
        if (first != shownFirst || last != shownLast || count != shownCount)
        {
            shownFirst = first;
            shownLast = last;
            shownCount = count;
            strip.gameObject.SetActive(count > 0);
            roster.Label.text = count > last - first
                ? $"{T("阵容", "Roster")}\n{first + 1}-{last}/{count}" : T("阵容", "Roster");
        }
        for (int i = first; i < last; i++)
        {
            var card = host.listCreatureCard[i];
            card.ui_MPText.color = card.CreateMP > currentMP ? (Color)LowMana : Color.white;
        }
    }

    /// <summary>滑走已选卡片后仍显示魔物和费用，魔力跨过门槛时切换文字提示。</summary>
    private void RefreshSelection(UIViewCreatureCardItem card)
    {
        if (card == null)
        {
            selected = null;
            if (selectedPanel.gameObject.activeSelf)
                selectedPanel.gameObject.SetActive(false);
            return;
        }
        bool low = card.CreateMP > currentMP;
        if (selected != card || selectedLowMana != low)
        {
            selected = card;
            selectedLowMana = low;
            string warning = low ? $"  ·  {TextHandler.Instance.GetTextById(50006)}" : "";
            selectedLabel.text = $"{card.cardData.creatureData.creatureName}   MP {card.CreateMP}{warning}";
            selectedPanel.gameObject.SetActive(true);
        }
    }
    #endregion

    #region 点按、横滑与长按
    private int? pressId;
    private Vector2 start;
    private bool swiping, held;
    private int startFirst;
    private UIViewCreatureCardItemForFight pressed;
    private CardStateEnum pressedState;
    private UIViewCreatureCardDetails details;
    private Image detailShade;

    /// <summary>长按详情优先处理返回，避免第二根手指在弹层后面操作棋盘。</summary>
    public bool IsDetailOpen => detailShade != null && detailShade.gameObject.activeSelf;

    /// <summary>整条手牌和总览网格各使用一个手势接收器，不在单张折叠牌上挂点击。</summary>
    private AndroidTouchButton TouchArea(Transform parent, string areaName)
    {
        var area = Button(parent, areaName, "");
        area.Down = Begin;
        area.Drag = Move;
        area.Up = End;
        area.Canceled = CancelGesture;
        return area;
    }

    /// <summary>按下时绑定卡片身份，发牌中和折叠边不触发详情。</summary>
    private void Begin(PointerEventData data)
    {
        if (pressId.HasValue || !CanUse)
            return;
        pressId = data.pointerId;
        start = data.position;
        startFirst = Hand?.FirstVisible ?? 0;
        pressed = Hit(data);
        if (pressed == null || pressed.IsPlayingCreateAnim())
        {
            pressed = null;
            return;
        }
        pressedState = pressed.cardData.cardState;
        if (IsOverviewOpen || !pressed.IsHandFolded)
            _ = ShowDetailsAfterHold();
    }

    /// <summary>总览用可见格，手牌按弧线投影。两种入口返回同一张原卡。</summary>
    private UIViewCreatureCardItemForFight Hit(PointerEventData data)
    {
        if (IsOverviewOpen)
        {
            for (int i = 0; i < pageSize; i++)
                if (cells[i].Card != null && RectTransformUtility.RectangleContainsScreenPoint(
                    cells[i].Background.rectTransform, data.position, data.pressEventCamera))
                    return cells[i].Card;
            return null;
        }
        int index = Hand?.TouchSlot(data.position, data.pressEventCamera) ?? -1;
        return index < 0 ? null : host.listCreatureCard[index];
    }

    /// <summary>拖动越过阈值即放弃点按。手牌沿整牌宽度移动，总览在抬手时翻页。</summary>
    private void Move(PointerEventData data)
    {
        if (pressId != data.pointerId || held)
            return;
        Vector2 delta = (data.position - start) / Pixels(root);
        if (!swiping)
        {
            if (delta.sqrMagnitude < 9f * 9f)
                return;
            if (Mathf.Abs(delta.x) < Mathf.Abs(delta.y))
            {
                CancelGesture();
                return;
            }
            swiping = true;
            holdCancel?.Cancel();
        }
        if (IsOverviewOpen)
            return;
        var hand = Hand;
        if (hand != null)
            hand.ShiftWindow(startFirst + Mathf.RoundToInt(-delta.x / CardWidth) - hand.FirstVisible);
    }

    /// <summary>补取抬手帧的位移，避免快速滑动误选。状态或命中已变化时放弃此次选择。</summary>
    private void End(PointerEventData data)
    {
        Move(data);
        if (pressId != data.pointerId)
            return;
        bool swipe = swiping;
        float distance = (start.x - data.position.x) / Pixels(root);
        var card = pressed;
        bool tap = !held && !swipe && card != null && card == Hit(data) && card.cardData.cardState == pressedState;
        CancelGesture();
        if (!CanUse)
            return;
        if (swipe && IsOverviewOpen && Mathf.Abs(distance) > 30f)
            ChangePage(distance > 0 ? 1 : -1);
        else if (tap)
            Choose(card);
    }

    /// <summary>松手、失焦或进入其他交互时撤销长按，不补发单击。</summary>
    public void CancelGesture()
    {
        pressId = null;
        swiping = held = false;
        pressed = null;
        holdCancel?.Cancel();
        if (detailShade != null)
            detailShade.gameObject.SetActive(false);
    }

    /// <summary>复用详情预制，按实际属性面板宽高缩放至安全区，避开底部手指。</summary>
    private async UniTaskVoid ShowDetailsAfterHold()
    {
        if (holdCancel == null)
            holdCancel = GTask.NewCancel(gameObject);
        else
            holdCancel.Reset();
        await GTask.WaitReal(0.36f, holdCancel);
        held = true;
        if (pressed == null || !CanUse)
            return;
        if (details == null)
        {
            var prefab = Resources.Load<GameObject>("UI/Common/UIViewCreatureCardDetails");
            detailShade = Panel(root, "CardPreview", new Color(0, 0, 0, 0.45f), true);
            details = Instantiate(prefab, detailShade.transform).GetComponent<UIViewCreatureCardDetails>();
            details.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
        }
        detailShade.gameObject.SetActive(true);
        detailShade.transform.SetAsLastSibling();
        details.SetData(pressed.cardData.creatureData);
        details.ui_MPContent.text = pressed.ui_MPText.text;
        details.SetDetailsDirection(Direction2DEnum.Right);
        RectTransform rect = details.rectTransform;
        RectTransform info = details.ui_Details;
        UGUIUtil.RefreshUISize(info);
        float extra = info.gameObject.activeSelf ? info.rect.width + 20f : 0f;
        float h = root.rect.height - (IsOverviewOpen ? 32f : 110f) * dp;
        float fit = Mathf.Min((root.rect.width - 30f * dp) / (rect.rect.width + extra),
            h / Mathf.Max(rect.rect.height, info.rect.height));
        rect.localScale = Vector3.one * fit;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(-extra * fit * 0.5f, -h * 0.5f - 10f * dp);
    }

    /// <summary>卡边只翻页。待机走原点选事件，同卡取消，场上卡定位，休整卡显示当前秒数。</summary>
    private void Choose(UIViewCreatureCardItemForFight card)
    {
        if (!IsOverviewOpen && card.IsHandFolded)
        {
            var hand = card.Hand;
            hand.ShiftWindow(card.cardData.originalSibling < hand.FirstVisible ? -hand.VisibleCount : hand.VisibleCount);
            return;
        }
        var logic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        var creature = card.cardData.creatureData;
        switch (card.cardData.cardState)
        {
            case CardStateEnum.FightIdle:
                CloseOverview();
                OnChoose?.Invoke();
                card.OnClickSelect();
                RefreshSelection(logic.selectCreatureCard);
                break;
            case CardStateEnum.FightSelect:
                CloseOverview();
                OnChoose?.Invoke();
                logic.UnSelectCard();
                RefreshSelection(null);
                break;
            case CardStateEnum.Fighting:
                var target = logic.fightData.GetCreatureById(creature.creatureUUId, CreatureFightTypeEnum.FightDefense);
                if (target != null)
                {
                    CloseOverview();
                    Locate?.Invoke(target);
                }
                break;
            case CardStateEnum.FightRest:
                int seconds = Mathf.CeilToInt(card.RemainingRestTime);
                UIHandler.Instance.ToastHintText(T($"{creature.creatureName} 休整中，还需 {seconds} 秒", $"{creature.creatureName} • Resting {seconds}s"), 1);
                break;
        }
    }
    #endregion

    #region 阵容总览
    /// <summary>总览复用小格，只读取原卡数据和职业图标，不创建第二套 Spine 或战斗事件订阅。</summary>
    private sealed class Cell
    {
        public Image Background, Icon;
        public TextMeshProUGUI Label;
        public UIViewCreatureCardItemForFight Card;
        public CardStateEnum State;
        public int Value;
        public bool Unaffordable;
    }

    private readonly List<Cell> cells = new List<Cell>();
    private readonly List<UIViewCreatureCardItemForFight> matches = new List<UIViewCreatureCardItemForFight>();
    private readonly AndroidTouchButton[] filters = new AndroidTouchButton[4];
    private AndroidTouchButton shade, grid, previous, next, close;
    private Image sheet;
    private TextMeshProUGUI pageText;
    private int filter, page, pageSize, pageCount;

    /// <summary>供战场输入和返回键判断总览是否占用触点。</summary>
    public bool IsOverviewOpen => shade != null && shade.gameObject.activeSelf;

    /// <summary>总览为临时操作层，打开和关闭均不切换战斗速度。</summary>
    private void OpenOverview()
    {
        if (!CanUse)
            return;
        CancelGesture();
        if (shade == null)
        {
            shade = Button(root, "RosterShade", "", CloseOverview);
            shade.Background.color = new Color(0, 0, 0, 0.35f);
            sheet = FramedPanel(shade.transform, "RosterSheet", WindowFrame, true);
            string[] names = { T("全部", "All"), T("待命", "Ready"), T("战斗中", "In battle"), T("休整", "Resting") };
            for (int i = 0; i < names.Length; i++)
            {
                int tab = i;
                filters[i] = Button(sheet.transform, $"Filter_{i}", names[i], () => SetFilter(tab));
            }
            close = Button(sheet.transform, "Close", T("关闭", "Close"), CloseOverview);
            grid = TouchArea(sheet.transform, "RosterGrid");
            previous = Button(sheet.transform, "Previous", T("上一页", "Prev"), () => ChangePage(-1));
            next = Button(sheet.transform, "Next", T("下一页", "Next"), () => ChangePage(1));
            pageText = Label(sheet.transform, "Page", "", 32);
        }
        shade.transform.SetAsLastSibling();
        shade.gameObject.SetActive(true);
        LayoutOverview();
        SetFilter(0);
    }

    /// <summary>关闭时清空引用，防止再次进入战斗时指向上一场的魔物。</summary>
    public void CloseOverview()
    {
        CancelGesture();
        if (!IsOverviewOpen)
            return;
        shade.gameObject.SetActive(false);
        matches.Clear();
        foreach (var cell in cells)
            cell.Card = null;
    }

    /// <summary>动态计算每页容量，所有标签及翻页按钮至少 44dp 高。</summary>
    private void LayoutOverview()
    {
        float width = root.rect.width;
        float height = root.rect.height * 0.76f;
        Place(sheet, Bottom, Bottom, 0, 0, width, height);
        float tabWidth = (width - 18 * dp) / 5f;
        for (int i = 0; i <= filters.Length; i++)
        {
            var button = i == filters.Length ? close : filters[i];
            Place(button, TopLeft, TopLeft, 12 * dp + i * tabWidth, -10 * dp, tabWidth - 6 * dp, 44 * dp);
            button.Label.fontSizeMin = 9 * dp;
            button.Label.fontSizeMax = 14 * dp;
        }
        Place(previous, Vector2.zero, Vector2.zero, 12 * dp, 10 * dp, 85 * dp, 44 * dp);
        Place(next, Vector2.right, Vector2.right, -12 * dp, 10 * dp, 85 * dp, 44 * dp);
        previous.Label.fontSizeMin = next.Label.fontSizeMin = 9 * dp;
        previous.Label.fontSizeMax = next.Label.fontSizeMax = 13 * dp;
        Place(pageText, Bottom, Bottom, 0, 10 * dp, width - 200 * dp, 44 * dp);
        pageText.fontSize = 12 * dp;
        float w = width - 18 * dp, h = height - 116 * dp;
        Place(grid, Bottom, Bottom, 0, 58 * dp, w, h);
        int columns = Mathf.Clamp(Mathf.FloorToInt(w / (112 * dp)), 4, 8);
        int rows = Mathf.Clamp(Mathf.FloorToInt(h / (64 * dp)), 2, 4);
        pageSize = columns * rows;
        for (int i = 0; i < pageSize; i++)
        {
            if (i == cells.Count)
            {
                var bg = FramedPanel(grid.transform, $"Slot_{i}");
                var label = Label(bg.transform, "Caption", "", 30);
                label.enableAutoSizing = true;
                var icon = Panel(bg.transform, "Class", Color.white);
                icon.preserveAspect = true;
                cells.Add(new Cell { Background = bg, Label = label, Icon = icon });
            }
            var cell = cells[i];
            Place(cell.Background, TopLeft, TopLeft, i % columns * w / columns + 3 * dp,
                -(i / columns) * h / rows - 3 * dp, w / columns - 6 * dp, h / rows - 6 * dp);
            Place(cell.Icon, TopLeft, TopLeft, 4 * dp, -5 * dp, 15 * dp, 15 * dp);
            cell.Label.margin = new Vector4(16, 3, 5, 3) * dp;
            cell.Label.fontSizeMin = 9 * dp;
            cell.Label.fontSizeMax = 13 * dp;
        }
        for (int i = pageSize; i < cells.Count; i++)
            cells[i].Background.gameObject.SetActive(false);
        pageCount = -1;
    }

    /// <summary>按原来的阵容顺序筛选，已选中的待放置卡仍归入待命。</summary>
    private void SetFilter(int tab)
    {
        CancelGesture();
        filter = tab;
        page = 0;
        for (int i = 0; i < filters.Length; i++)
            SetFrame(filters[i].Background, i == filter ? SelectedFrame : ButtonFrame);
        RefreshGrid(true);
    }

    /// <summary>左右横滑与页脚按钮共用同一翻页逻辑。</summary>
    private void ChangePage(int direction)
    {
        CancelGesture();
        page += direction;
        RefreshGrid(true);
    }

    /// <summary>增殖、上场和休整结束时自动调整页数。按住期间冻结格位，抬手再核对状态。</summary>
    private void RefreshGrid(bool resetPageText = false)
    {
        matches.Clear();
        foreach (var card in host.listCreatureCard)
        {
            var state = card.cardData.cardState;
            int tab = state == CardStateEnum.Fighting ? 2 : state == CardStateEnum.FightRest ? 3 : 1;
            if (filter == 0 || tab == filter)
                matches.Add(card);
        }
        int pages = (matches.Count + pageSize - 1) / pageSize;
        page = Mathf.Clamp(page, 0, Mathf.Max(0, pages - 1));
        if (pages != pageCount || resetPageText)
        {
            pageCount = pages;
            previous.gameObject.SetActive(page > 0);
            next.gameObject.SetActive(page + 1 < pages);
            pageText.text = pages == 0 ? T("没有符合条件的魔物", "No matches")
                : $"{page + 1} / {pages}    {T("点按操作  ·  长按详情", "Tap to use  ·  Hold for details")}";
        }
        for (int i = 0; i < pageSize; i++)
        {
            int index = page * pageSize + i;
            var cell = cells[i];
            bool visible = index < matches.Count;
            if (cell.Background.gameObject.activeSelf != visible)
                cell.Background.gameObject.SetActive(visible);
            if (visible)
                BindCell(cell, matches[index]);
            else
                cell.Card = null;
        }
    }

    /// <summary>只在魔物、状态、剩余秒数或魔力门槛变化时更新文本。</summary>
    private void BindCell(Cell cell, UIViewCreatureCardItemForFight card)
    {
        var state = card.cardData.cardState;
        int value = state == CardStateEnum.FightRest ? Mathf.CeilToInt(card.RemainingRestTime) : card.CreateMP;
        bool low = (state == CardStateEnum.FightIdle || state == CardStateEnum.FightSelect) && value > currentMP;
        if (cell.Card == card && cell.State == state && cell.Value == value && cell.Unaffordable == low)
            return;
        cell.Card = card;
        cell.State = state;
        cell.Value = value;
        cell.Unaffordable = low;
        cell.Icon.sprite = card.ui_Class.sprite;
        cell.Icon.enabled = card.ui_Class.gameObject.activeSelf && cell.Icon.sprite != null;
        var creature = card.cardData.creatureData;
        string status = state == CardStateEnum.Fighting ? T("战斗中", "In battle")
            : state == CardStateEnum.FightRest ? T($"休整 {value} 秒", $"Rest {value}s")
            : $"MP {value}";
        bool chosen = state == CardStateEnum.FightSelect;
        SetFrame(cell.Background, chosen ? SelectedFrame : ButtonFrame);
        cell.Label.color = low && !chosen ? (Color)LowMana : Color.white;
        if (low)
            status = $"! {status}";
        cell.Label.text = $"#{card.cardData.originalSibling + 1}  Lv.{creature.level}\n{creature.creatureName}\n{status}";
    }
    #endregion
}
