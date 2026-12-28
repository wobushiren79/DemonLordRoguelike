using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>基地和普通议会共用的横屏操作层，跟随原界面显示、隐藏和复用。</summary>
[DisallowMultipleComponent]
public sealed class AndroidBaseControls : MonoBehaviour
{
    #region 界面与布局
    private const float StickRadius = 38f;
    private const float DeadZone = 0.15f;
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private ControlForGameBase control;
    private RectTransform root;
    private GameObject actions;
    private AndroidTouchButton move, interact, dash, menu;
    private RectTransform stick, thumb;
    private CanvasGroup stickOpacity;
    private Image cooldown;
    private Vector2 areaSize, pressOrigin;
    private float scale, dashDuration;
    private int shownTenths;
    private Collider shownTarget, pressedTarget;

    /// <summary>每次开启界面重新读取研究状态，首次开启时将原有信息栏放在安全区。</summary>
    internal static void Bind(BaseUIComponent owner, UIViewBaseInfoContent resources, UIViewPressControlForGameBase hints,
        Action openMenu = null, TextMeshProUGUI successRate = null)
    {
        var hud = owner.GetComponent<AndroidBaseControls>();
        if (hud == null)
        {
            hud = owner.gameObject.AddComponent<AndroidBaseControls>();
            hints.gameObject.SetActive(false);
            hud.root = AndroidHud.Root(owner.transform);
            resources.transform.SetParent(hud.root, false);
            if (successRate != null)
                successRate.transform.SetParent(hud.root, false);
            hud.Build(openMenu);
        }
        hud.control = GameControlHandler.Instance.manager.controlForGameBase;
        hud.RefreshDashUnlock();
        owner.RegisterEvent<long>(EventsInfo.User_AddUnlock, hud.RefreshDashUnlock);
        hud.Layout();
        hud.RefreshActions();
    }

    /// <summary>独立的触点归属允许按住移动的同时突进或操作设施。</summary>
    private void Build(Action openMenu)
    {
        actions = AndroidHud.Panel(root, "BaseActions", Color.clear).gameObject;
        move = AndroidHud.Button(actions.transform, "MoveZone", "");
        move.Down = BeginMove;
        move.Drag = DragMove;
        move.Up = _ => ResetStick();
        move.Canceled = ResetStick;
        stick = AndroidHud.Decoration(move.transform, "Stick", "ui_border_24").rectTransform;
        stickOpacity = stick.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < 4; i++)
        {
            var arrow = AndroidHud.Decoration(stick, $"Direction{i}", "ui_next_1");
            Vector2 direction = i == 0 ? Vector2.right : i == 1 ? Vector2.up : i == 2 ? Vector2.left : Vector2.down;
            Vector2 center = Center + direction * 0.325f;
            arrow.rectTransform.anchorMin = center - Vector2.one * 0.065f;
            arrow.rectTransform.anchorMax = center + Vector2.one * 0.065f;
            arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, i * 90f);
        }
        thumb = AndroidHud.Decoration(stick, "Thumb", "ui_slider_1").rectTransform;

        interact = AndroidHud.Button(actions.transform, "Interact", TextHandler.Instance.GetTextById(2000028), Confirm);
        interact.Down = _ => pressedTarget = shownTarget;
        interact.Canceled = () => pressedTarget = null;
        interact.gameObject.SetActive(false);
        dash = AndroidHud.Button(actions.transform, "Dash", TextHandler.Instance.GetTextById(2000029));
        dash.Down = _ => control.TryDash();
        cooldown = AndroidHud.Panel(dash.transform, "Cooldown", new Color32(255, 255, 255, 78));
        cooldown.transform.SetAsFirstSibling();
        if (openMenu != null)
            menu = AndroidHud.Button(actions.transform, "System", AndroidHud.T("菜单", "Menu"), openMenu);
    }

    /// <summary>触控区域相对安全区定位，突进和交互有各自的固定位置。</summary>
    private void Layout()
    {
        areaSize = root.rect.size;
        scale = AndroidHud.Scale(root);
        AndroidHud.Place(move, Vector2.zero, Vector2.zero, 0, 0, areaSize.x * 0.4f, areaSize.y * 0.5f);
        AndroidHud.Place(stick, Vector2.zero, Center, 0, 0, 112f * scale, 112f * scale);
        AndroidHud.Place(thumb, Center, Center, 0, 0, 44f * scale, 44f * scale);
        AndroidHud.Place(interact, Vector2.right, Vector2.right, -20f * scale, 28f * scale, 104f * scale, 64f * scale);
        AndroidHud.Place(dash, Vector2.right, Vector2.right, -140f * scale, 28f * scale, 64f * scale, 64f * scale);
        if (menu != null)
        {
            AndroidHud.Place(menu, Vector2.one, Vector2.one, -12f * scale, -10f * scale, 64f * scale, 48f * scale);
            menu.Label.text = AndroidHud.T("菜单", "Menu");
        }
        ResetStick();
    }
    #endregion

    #region 左手移动
    /// <summary>起点跟随手指，边缘处仅限位摇杆外观，避免按下瞬间出现移动。</summary>
    private void BeginMove(PointerEventData data)
    {
        pressOrigin = LocalPoint(data);
        float inset = 60f * scale;
        stick.anchoredPosition = new Vector2(Mathf.Max(inset, pressOrigin.x), Mathf.Max(inset, pressOrigin.y));
        stickOpacity.alpha = 0.85f;
    }

    /// <summary>将屏幕触摸坐标换算为安全区左下角为原点的画布坐标。</summary>
    private Vector2 LocalPoint(PointerEventData data)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, data.position, data.pressEventCamera, out var point);
        return point - root.rect.min;
    }

    /// <summary>消除手指轻颤，剩余行程连续映射到零至满速，斜向速度不超限。</summary>
    private void DragMove(PointerEventData data)
    {
        float radius = StickRadius * scale;
        Vector2 offset = Vector2.ClampMagnitude(LocalPoint(data) - pressOrigin, radius);
        thumb.anchoredPosition = offset;
        control.TouchMove = offset.normalized * Mathf.InverseLerp(DeadZone * radius, radius, offset.magnitude);
    }

    /// <summary>离手后立即停步，摇杆回到左下角待机位置。</summary>
    private void ResetStick()
    {
        if (control != null)
            control.TouchMove = Vector2.zero;
        stick.anchoredPosition = new Vector2(84f, 80f) * scale;
        thumb.anchoredPosition = Vector2.zero;
        stickOpacity.alpha = 0.55f;
    }
    #endregion

    #region 交互与突进
    /// <summary>只提交按下时显示的实例，控制器会再次校验实际距离。</summary>
    private void Confirm()
    {
        Collider pressed = pressedTarget;
        pressedTarget = null;
        control.ConfirmTouchTarget(pressed);
    }

    /// <summary>重开界面、研究变化时读取同一存档中的突进等级和冷却。</summary>
    private void RefreshDashUnlock(long unlockId = 0)
    {
        var unlock = GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData();
        dash.gameObject.SetActive(unlock.GetUnlockSpaceDashLevel() > 0);
        dashDuration = unlock.GetUnlockSpaceDashCD();
        shownTenths = -1;
    }

    /// <summary>冷却遮罩与剩余秒数直接读取控制器计时。</summary>
    private void RefreshCooldown()
    {
        float remaining = Mathf.Max(0f, control.DashCdRemain);
        int tenths = Mathf.CeilToInt(remaining * 10f);
        if (shownTenths == tenths)
            return;
        shownTenths = tenths;
        cooldown.rectTransform.anchorMax = new Vector2(1f, Mathf.Clamp01(remaining / dashDuration));
        if (tenths == 0)
            dash.Label.text = TextHandler.Instance.GetTextById(2000029);
        else
            dash.Label.SetText("{0:1}", tenths * 0.1f);
    }

    /// <summary>检测锁定、交互对象和冷却，不依赖按键提示显示设置。</summary>
    private void RefreshActions()
    {
        if (!control.enabledControl || !AndroidHud.CanInteract)
        {
            CancelActions();
            return;
        }
        if (!actions.activeSelf)
            actions.SetActive(true);
        var target = control.TouchTarget;
        if (shownTarget != target || interact.gameObject.activeSelf != (target != null))
        {
            pressedTarget = null;
            shownTarget = target;
            interact.gameObject.SetActive(target != null);
            if (target != null)
                interact.Label.text = control.GetInteractionEnumName(control.GetInteractionEnum(target.gameObject));
        }
        if (dash.gameObject.activeSelf)
            RefreshCooldown();
    }
    #endregion

    #region 运行与中断
    /// <summary>安全区改变时丢弃旧坐标和未完成操作。</summary>
    private void Update()
    {
        if (areaSize != root.rect.size)
        {
            CancelActions();
            Layout();
        }
        RefreshActions();
    }

    /// <summary>禁用操作区释放全部触点，并终止尚未完成的位移。</summary>
    private void CancelActions()
    {
        if (actions == null || !actions.activeSelf)
            return;
        actions.SetActive(false);
        shownTarget = pressedTarget = null;
        if (control != null)
            control.CancelTouchControl();
    }

    /// <summary>离开基地或议会时清空输入。</summary>
    private void OnDisable()
    {
        CancelActions();
    }

    /// <summary>失焦清空输入。</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            CancelActions();
    }

    /// <summary>切后台时立即停止位移。</summary>
    private void OnApplicationPause(bool paused)
    {
        if (paused)
            CancelActions();
    }
    #endregion
}
