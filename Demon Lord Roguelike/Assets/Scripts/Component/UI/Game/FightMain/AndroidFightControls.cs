using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static AndroidHud;

/// <summary>横屏战场的底层触摸面。UI 自己接管起始触点，棋盘只接收剩余的手指。</summary>
public sealed class AndroidFightControls : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IDragHandler
{
    private enum Gesture { None, Tap, Precision, Pan, Collect, Pinch, WaitForRelease }

    private static readonly Vector2 TopLeft = new Vector2(0, 1);
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 Right = new Vector2(1, 0);
    private readonly List<int> crystals = new List<int>();
    private UIFightMain host;
    private AndroidFightHand hand;
    private RectTransform root;
    private AndroidTouchButton menu, resetView, confirm;
    private TextMeshProUGUI removeText, quickText;
    private AndroidFightAim aim;
    private float dp, pixels, downTime, outlineEnd, originalFov, zoom = 1f;
    private Gesture gesture;
    private int? first, second;
    private Vector2 origin, pointA, pointB;
    private Vector3 openingPosition;
    private FightCreatureEntity pending;
    private FightCreatureBean pendingData;
    private Vector3Int pendingCell;
    private UIViewCreatureCardItem downCard;
    private bool downRemove, wasSelected, resumeMenu;

    /// <summary>UI 会被复用，每次取当局逻辑，防止关卡切换后误用旧局。</summary>
    private static GameFightLogic Logic => GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();

    /// <summary>故事、结算、阵容面板或战斗控制器关闭时不接受棋盘手势。</summary>
    private bool CanAct => CanInteract && !hand.IsOverviewOpen && !hand.IsDetailOpen && Logic?.GetGameState() == GameStateEnum.Gaming
        && GameControlHandler.Instance.manager.controlForGameFight.enabledControl;

    #region 操作区
    /// <summary>原速度、进度和删除按钮仍由原界面处理研究解锁、事件及剧情高亮。</summary>
    public void Init(UIFightMain ui, RectTransform safeRoot, AndroidFightHand touchHand)
    {
        host = ui;
        root = safeRoot;
        hand = touchHand;
        hand.Locate = Locate;
        hand.OnChoose = CancelAction;
        ui.ui_UIViewPressControlForGameBase.gameObject.SetActive(false);
        ui.ui_UIViewPressButton_Remove.gameObject.SetActive(false);
        ui.ui_BtnRemoveCreature.transform.SetParent(root, false);
        ui.ui_UIViewBaseInfoContent.transform.SetParent(root, false);
        ui.ui_UIViewFightMainAttCreateProgress.transform.SetParent(root, false);
        ui.ui_FightLevel.transform.SetParent(root, false);
        ui.ui_FightLevel.raycastTarget = false;
        SetFrame(ui.ui_BtnRemoveCreature.image);
        removeText = Label(ui.ui_BtnRemoveCreature.transform, "RemoveText", T("撤下", "Remove"), 32);
        var quick = ui.ui_UIViewFightMainAttCreateProgress.ui_Quick;
        var icon = quick.transform.Find("QuickIcon");
        if (icon != null)
            icon.gameObject.SetActive(false);
        quickText = Label(quick.transform, "Advance", "+10%", 32);
        menu = Button(root, "Menu", T("菜单", "Menu"), OpenMenu);
        resetView = Button(root, "ResetView", T("复位", "Reset"), ResetView);
        confirm = Button(root, "ConfirmRemove", T("确认撤下", "Confirm"), ConfirmRemove);
        confirm.gameObject.SetActive(false);
        aim = new AndroidFightAim(root);
        Layout();
    }

    /// <summary>只在新关卡初始化时记住真实开场位置，临时打开菜单不覆盖它。</summary>
    public void BeginBattle()
    {
        CancelAction();
        RestoreZoom();
        openingPosition = GameControlHandler.Instance.manager.controlTargetForEmpty.transform.position;
        wasSelected = false;
        removeText.text = T("撤下", "Remove");
    }

    /// <summary>使用固定槽位，未解锁的按钮继续由原组件决定是否显示。</summary>
    private void Layout()
    {
        dp = Scale(root);
        pixels = Pixels(root);
        Place(menu, Vector2.one, Vector2.one, -7 * dp, -5 * dp, 54 * dp, 46 * dp);
        Place(resetView, Vector2.one, Vector2.one, -68 * dp, -5 * dp, 48 * dp, 46 * dp);
        Place(host.ui_BtnRemoveCreature, Right, Right, -7 * dp, 6 * dp, 70 * dp, 52 * dp);
        removeText.fontSize = 13 * dp;
        quickText.fontSize = 12 * dp;
        Place(confirm, Right, Right, -7 * dp, 103 * dp, 116 * dp, 55 * dp);
        confirm.Label.fontSizeMax = menu.Label.fontSizeMax = resetView.Label.fontSizeMax = 13 * dp;
        var info = host.ui_UIViewBaseInfoContent;
        info.transform.localScale = Vector3.one * (dp * 0.36f);
        Place(info, TopLeft, TopLeft, 5 * dp, -6 * dp, 400, 60);
        Place(host.ui_FightLevel, TopLeft, TopLeft, 6 * dp, -30 * dp, 151 * dp, 21 * dp);
        host.ui_FightLevel.fontSize = 12 * dp;
        var bar = host.ui_UIViewFightMainAttCreateProgress;
        float width = Mathf.Min(230f, root.rect.width / dp - 450f);
        Place(bar, Vector2.one, new Vector2(1, 0.5f), -184 * dp, -28 * dp, width * dp, 11 * dp);
        var speed = (RectTransform)bar.ui_Speed2_Button.transform.parent;
        Place(speed, new Vector2(0, 0.5f), new Vector2(1, 0.5f), -12 * dp, 0, 126, 60);
        speed.localScale = Vector3.one * (dp * 0.77f);
        speed.GetComponent<HorizontalLayoutGroup>().spacing = 6;
        Place(bar.ui_Quick, new Vector2(1, 0.5f), new Vector2(0, 0.5f), 10 * dp, 0, 46 * dp, 46 * dp);
        bar.ui_CreateEnd.rectTransform.sizeDelta = Vector2.one * (20 * dp);
        aim.Layout(dp);
    }

    /// <summary>屏幕变化后旧触点不能提交到新位置。</summary>
    private void OnRectTransformDimensionsChange()
    {
        if (aim == null || root.rect.width <= 0)
            return;
        StopGesture();
        Layout();
    }

    /// <summary>优先关闭总览、取消选卡或撤下状态，最后才由原界面打开系统菜单。</summary>
    public bool Back()
    {
        if (hand.IsDetailOpen)
        {
            hand.CancelGesture();
            return true;
        }
        if (hand.IsOverviewOpen)
        {
            hand.CloseOverview();
            return true;
        }
        hand.CancelGesture();
        if (Logic == null || !Logic.HasSelectData())
            return false;
        CancelAction();
        Logic.ClearSelectData();
        return true;
    }

    /// <summary>复用战斗菜单以及原战斗暂停、恢复路径。</summary>
    private void OpenMenu()
    {
        if (!CanAct)
            return;
        CancelAction();
        if (Logic.HasSelectData())
            Logic.ClearSelectData();
        UIHandler.Instance.OpenUIAndCloseOther<UIGameSystem>(ui => ui.enterType = UIGameSystem.EnterTypeFight);
    }

    /// <summary>手指静止时也要检测长按，使用真实时间以支持 0 倍速。</summary>
    private void Update()
    {
        var logic = Logic;
        if (!CanAct)
        {
            if (gesture != Gesture.None || pending != null || outlineEnd > 0)
                CancelAction();
            return;
        }
        if (resumeMenu)
        {
            resumeMenu = false;
            OpenMenu();
            return;
        }
        bool selected = logic.HasSelectData();
        if (selected != wasSelected)
        {
            wasSelected = selected;
            removeText.text = selected ? T("取消", "Cancel") : T("撤下", "Remove");
        }
        if (outlineEnd > 0 && Time.unscaledTime >= outlineEnd)
            HideOutline();
        if (pending != null && !IsSameTarget(logic))
            ClearTarget();
        if (gesture == Gesture.Tap && downCard != null && Time.unscaledTime - downTime >= 0.2f)
        {
            gesture = Gesture.Precision;
            Preview(pointA);
        }
    }
    #endregion

    #region 棋盘手势
    /// <summary>小幅移动也要更新精确选格，拖镜头阈值由本类统一处理。</summary>
    public void OnInitializePotentialDrag(PointerEventData data)
    {
        data.useDragThreshold = false;
    }

    /// <summary>第二指进入即取消本次落子，直到两指都释放才恢复单击。</summary>
    public void OnPointerDown(PointerEventData data)
    {
        if (!CanAct || data.button != PointerEventData.InputButton.Left || gesture == Gesture.WaitForRelease)
            return;
        if (first.HasValue)
        {
            if (second.HasValue || first == data.pointerId)
                return;
            second = data.pointerId;
            pointB = data.position;
            gesture = Gesture.Pinch;
            aim.Hide();
            return;
        }
        first = data.pointerId;
        origin = pointA = data.position;
        downTime = Time.unscaledTime;
        var logic = Logic;
        downCard = logic.selectCreatureCard;
        downRemove = logic.selectCreatureDestory != null;
        var renderer = FightHandler.Instance.manager.fightDropCrystalInstanceRenderer;
        bool onCrystal = !logic.HasSelectData() && renderer.FindTouchCrystals(origin, origin, 15 * pixels) >= 0;
        gesture = onCrystal ? Gesture.Collect : Gesture.Tap;
    }

    /// <summary>先移动判为平移，先长按锁定落点，魔晶划取必须从魔晶起手。</summary>
    public void OnDrag(PointerEventData data)
    {
        if (data.pointerId != first && data.pointerId != second)
            return;
        if (!CanAct || WasCanceled(data))
        {
            StopGesture();
            return;
        }
        if (gesture == Gesture.Pinch)
        {
            Vector2 oldCenter = (pointA + pointB) / 2;
            float oldSpan = Vector2.Distance(pointA, pointB);
            if (data.pointerId == first)
                pointA = data.position;
            else
                pointB = data.position;
            float span = Vector2.Distance(pointA, pointB);
            if (oldSpan > 8 * pixels && span > 8 * pixels)
                MoveView(oldCenter, (pointA + pointB) / 2, Mathf.Clamp(zoom * span / oldSpan, 1f, 1.6f));
            return;
        }
        Vector2 previous = pointA;
        if (gesture == Gesture.Collect && (previous - origin).sqrMagnitude <= 100 * pixels * pixels)
            previous = origin;
        pointA = data.position;
        if (gesture == Gesture.Tap && (pointA - origin).sqrMagnitude > 100 * pixels * pixels)
            gesture = downCard != null && Time.unscaledTime - downTime >= 0.2f ? Gesture.Precision : Gesture.Pan;
        if (gesture == Gesture.Pan)
            MoveView(previous, pointA, zoom);
        else if (data.pointerCurrentRaycast.gameObject != gameObject)
            aim.Hide();
        else if (gesture == Gesture.Precision)
            Preview(pointA);
        else if (gesture == Gesture.Collect && (pointA - origin).sqrMagnitude > 100 * pixels * pixels)
            Pickup(previous, pointA, true);
    }

    /// <summary>抬手再做射线和状态检查，滑出棋盘、系统取消或换卡时不会沿用旧格。</summary>
    public void OnPointerUp(PointerEventData data)
    {
        if (data.pointerId != first && data.pointerId != second)
            return;
        if (first == data.pointerId)
            first = null;
        else
            second = null;
        if (first.HasValue || second.HasValue)
        {
            gesture = Gesture.WaitForRelease;
            return;
        }
        var action = gesture;
        var card = downCard;
        StopGesture();
        if (!CanAct || WasCanceled(data) || data.pointerCurrentRaycast.gameObject != gameObject)
            return;
        var logic = Logic;
        if (logic.selectCreatureCard != card || downRemove != (logic.selectCreatureDestory != null))
            return;
        if (action == Gesture.Collect)
        {
            bool sweep = (data.position - origin).sqrMagnitude > 100 * pixels * pixels;
            Pickup(sweep ? pointA : origin, sweep ? data.position : origin, sweep);
            return;
        }
        if (action != Gesture.Precision && (action != Gesture.Tap || (data.position - origin).sqrMagnitude > 100 * pixels * pixels))
            return;
        if (!logic.HasSelectData())
            return;
        if (!AndroidFightAim.TryCell(logic, data.position, out var cell, out float elevation))
        {
            ClearTarget();
            return;
        }
        if (downRemove)
        {
            SelectRemove(logic, cell, elevation);
            return;
        }
        if (card == null || card.cardData.cardState != CardStateEnum.FightSelect)
            return;
        if (logic.fightData.CheckDefenseCreatureByPos(cell))
        {
            UIHandler.Instance.ToastHintText(T("此格已有魔物", "Occupied"), 1);
            return;
        }
        logic.selectTargetPos = cell;
        logic.PutCard();
    }

    /// <summary>指尖上方展示放大的邻格，实际命中仍在指下。</summary>
    private void Preview(Vector2 screen)
    {
        if (Logic.selectCreatureCard == downCard && downCard != null)
            aim.Show(Logic, screen);
    }

    /// <summary>每段现查现取，沿用飞回、到账和拾取状态过滤。</summary>
    private void Pickup(Vector2 from, Vector2 to, bool sweep)
    {
        var logic = Logic;
        if (logic.HasSelectData())
            return;
        var renderer = FightHandler.Instance.manager.fightDropCrystalInstanceRenderer;
        int nearest = renderer.FindTouchCrystals(from, to, 15 * pixels, sweep ? crystals : null);
        if (nearest < 0)
            return;
        AudioHandler.Instance.PlaySound(AudioEnum.sound_btn_15);
        if (!sweep)
            logic.PickupCrystalByRenderer(nearest);
        else
            foreach (int slot in crystals)
                logic.PickupCrystalByRenderer(slot);
    }
    #endregion

    #region 撤下与定位
    /// <summary>右下角空闲时进入撤下模式，已有选择时只取消。</summary>
    public void ToggleRemove()
    {
        if (CanAct && !Back())
        {
            CancelAction();
            Logic.SelectCreatureDestroy();
        }
    }

    /// <summary>只选中活着且仍占格的防守者，另点确认才移除。</summary>
    private void SelectRemove(GameFightLogic logic, Vector3Int cell, float elevation)
    {
        ClearTarget();
        var target = logic.fightData.GetDefenseCreatureByPos(cell);
        if (target == null || target.IsDead())
            return;
        pending = target;
        pendingData = target.fightCreatureData;
        pendingCell = cell;
        logic.selectCreatureDestory.transform.position = (Vector3)cell + Vector3.up * elevation;
        logic.selectCreatureDestory.SetActive(true);
        CreatureHandler.Instance.ShowCreatureOutlinePreview(target);
        string title = pendingData.creatureData.creatureName;
        confirm.Label.text = T($"{title}\n撤下并休整", $"{title}\nRemove & rest");
        confirm.gameObject.SetActive(true);
    }

    /// <summary>防止等待确认期间目标已死亡、释放占位或对象池复用了实体。</summary>
    private bool IsSameTarget(GameFightLogic logic)
    {
        return pending != null && logic.selectCreatureDestory != null
            && logic.fightData.GetDefenseCreatureByPos(pendingCell) == pending
            && pending.fightCreatureData == pendingData && !pending.IsDead();
    }

    /// <summary>复用原清除逻辑和休整结算，操作一次即退出。</summary>
    private void ConfirmRemove()
    {
        if (!CanAct || !IsSameTarget(Logic))
        {
            ClearTarget();
            return;
        }
        var logic = Logic;
        logic.selectTargetPos = pendingCell;
        CancelAction();
        logic.SelectCreatureDestoryHandle();
        logic.ClearSelectData();
    }

    /// <summary>选中出战卡时镜头定位到实际位置，短暂描边。</summary>
    private void Locate(FightCreatureEntity target)
    {
        if (!CanAct || target.creatureObj == null || target.IsDead())
            return;
        CancelAction();
        if (Logic.HasSelectData())
            Logic.ClearSelectData();
        var controls = GameControlHandler.Instance.manager;
        var anchor = controls.controlTargetForEmpty.transform;
        var position = target.creatureObj.transform.position;
        anchor.position = new Vector3(position.x, anchor.position.y, position.z);
        controls.controlForGameFight.ClampCameraPosition();
        CreatureHandler.Instance.ShowCreatureOutlinePreview(target);
        outlineEnd = Time.unscaledTime + 1.2f;
    }

    /// <summary>结束定位或撤下高亮。</summary>
    private void HideOutline()
    {
        CreatureHandler.Instance.HideCreatureOutlinePreview();
        outlineEnd = 0;
    }

    /// <summary>清空候选防守者，不影响当前待放置卡。</summary>
    private void ClearTarget()
    {
        if (pending != null || outlineEnd > 0)
            HideOutline();
        if (pending != null && Logic?.selectCreatureDestory != null)
            Logic.selectCreatureDestory.SetActive(false);
        pending = null;
        pendingData = null;
        confirm.gameObject.SetActive(false);
    }
    #endregion

    #region 镜头与生命周期
    /// <summary>将触点投影到地板，移动锚点以抵消手指移动和视角变化造成的落点偏移。</summary>
    private void MoveView(Vector2 from, Vector2 to, float nextZoom)
    {
        var camera = CameraHandler.Instance.manager.mainCamera;
        var lens = CameraHandler.Instance.manager.cm_Fight;
        if (camera == null || lens == null)
            return;
        Vector2 center = camera.pixelRect.center;
        var before = camera.ScreenPointToRay(from);
        var after = camera.ScreenPointToRay(center + (to - center) * (zoom / nextZoom));
        var plane = new Plane(Vector3.up, Vector3.zero);
        if (plane.Raycast(before, out float a) && plane.Raycast(after, out float b))
        {
            var controls = GameControlHandler.Instance.manager;
            controls.controlTargetForEmpty.transform.position += before.GetPoint(a) - after.GetPoint(b);
            controls.controlForGameFight.ClampCameraPosition();
        }
        if (Mathf.Approximately(nextZoom, zoom))
            return;
        if (originalFov == 0)
            originalFov = lens.Lens.FieldOfView;
        zoom = nextZoom;
        lens.Lens.FieldOfView = Mathf.Atan(Mathf.Tan(originalFov * 0.5f * Mathf.Deg2Rad) / zoom) * 2 * Mathf.Rad2Deg;
    }

    /// <summary>恢复默认视角与开局位置。</summary>
    private void ResetView()
    {
        if (!CanAct)
            return;
        StopGesture();
        RestoreZoom();
        var controls = GameControlHandler.Instance.manager;
        controls.controlTargetForEmpty.transform.position = openingPosition;
        controls.controlForGameFight.ClampCameraPosition();
    }

    /// <summary>不把战场变焦留给后续场景或剧情。</summary>
    private void RestoreZoom()
    {
        if (originalFov > 0 && CameraHandler.Instance.manager.cm_Fight != null)
            CameraHandler.Instance.manager.cm_Fight.Lens.FieldOfView = originalFov;
        originalFov = 0;
        zoom = 1f;
    }

    /// <summary>清空触点与预览，保留已选手牌。</summary>
    private void StopGesture()
    {
        first = second = null;
        gesture = Gesture.None;
        downCard = null;
        aim.Hide();
    }

    /// <summary>中断操作时不提交任何棋盘行为。</summary>
    private void CancelAction()
    {
        StopGesture();
        ClearTarget();
    }

    /// <summary>失焦时立即释放触点，防止回到游戏自动落子。</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused && aim != null)
            CancelAction();
    }

    /// <summary>从后台返回后通过菜单显式恢复战斗。</summary>
    private void OnApplicationPause(bool paused)
    {
        if (!paused || aim == null || !isActiveAndEnabled)
            return;
        CancelAction();
        hand.CloseOverview();
        // Android 常先派发失焦，恢复焦点且解锁后的第一帧再走菜单，避免被 CanInteract 拦下。
        resumeMenu = Logic?.GetGameState() == GameStateEnum.Gaming;
    }

    /// <summary>关卡关闭时释放手势和镜头状态。</summary>
    private void OnDisable()
    {
        if (aim == null)
            return;
        resumeMenu = false;
        CancelAction();
        RestoreZoom();
    }
    #endregion
}
