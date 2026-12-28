using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>手机操作层的工厂与安全区。仅安卓玩家和主动打开触控预览的编辑器创建。</summary>
[DisallowMultipleComponent]
public sealed class AndroidHud : MonoBehaviour
{
    #region 平台与输入门禁
#if UNITY_EDITOR
    private const string PreviewMenu = "游戏/安卓触控预览";
    private const string PreviewKey = "DLR.AndroidHud.Preview";
    private static bool preview = UnityEditor.SessionState.GetBool(PreviewKey, false);

    /// <summary>仅当前编辑器会话有效，避免写入项目或改变正常 PC Player。</summary>
    [UnityEditor.MenuItem(PreviewMenu)]
    private static void TogglePreview()
    {
        preview = !preview;
        UnityEditor.SessionState.SetBool(PreviewKey, preview);
        UnityEditor.Menu.SetChecked(PreviewMenu, preview);
    }

    /// <summary>预览开关只在非运行态切换，防止半途更改手牌布局和输入路径。</summary>
    [UnityEditor.MenuItem(PreviewMenu, true)]
    private static bool ValidatePreview()
    {
        UnityEditor.Menu.SetChecked(PreviewMenu, preview);
        return !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode;
    }
#endif

    /// <summary>桌面构建始终使用原生键鼠路径。</summary>
    public static bool Active
    {
        get
        {
#if UNITY_EDITOR
            return preview;
#elif UNITY_ANDROID
            return true;
#else
            return false;
#endif
        }
    }

    /// <summary>沿用原框架的遮罩、剧情、弹窗限制，仅允许前台操作。</summary>
    public static bool CanInteract
    {
        get
        {
            if (!Active || !Application.isFocused)
                return false;
            var manager = UIHandler.Instance.manager;
            return manager.CanClickUIButtons && manager.dialogList.Count == 0;
        }
    }

    /// <summary>系统取消触点在 UI 模块里同样会派发抬手，不能提交放置或交互。</summary>
    public static bool WasCanceled(PointerEventData data)
    {
        if (data is ExtendedPointerEventData pointer && pointer.control?.parent is TouchControl touch)
            return touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled;
        return false;
    }

    /// <summary>手机新增操作短标签，其他界面继续使用各自的语言表。</summary>
    public static string T(string cn, string en)
    {
        return LanguageCfg.currentLanguage == "cn" || LanguageCfg.currentLanguage == "tw" ? cn : en;
    }
    #endregion

    #region 横屏安全区
    private Rect lastSafe;
    private Vector2Int lastSize;
    private RectTransform area;
    private static TMP_FontAsset pixelFont;

    /// <summary>在原有全屏界面下创建安全区，内容不拦截触摸，只有具体控件参与射线检测。</summary>
    public static RectTransform Root(Transform parent)
    {
        var rect = Create(parent, "AndroidSafeArea");
        var hud = rect.gameObject.AddComponent<AndroidHud>();
        hud.area = rect;
        hud.Fit();
        return rect;
    }

    /// <summary>左右横屏翻转、挖孔屏和导航条变化时更新锚点。</summary>
    private void Update()
    {
        Fit();
    }

    /// <summary>安全区与屏幕同为左下坐标系，按归一化坐标挂在全屏父节点。</summary>
    private void Fit()
    {
        Rect safe = Screen.safeArea;
        var size = new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
        if (safe == lastSafe && lastSize == size)
            return;
        lastSafe = safe;
        lastSize = size;
        if (safe.width < 1 || safe.height < 1)
            safe = new Rect(0, 0, size.x, size.y);
        area.anchorMin = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
        area.anchorMax = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
        area.offsetMin = area.offsetMax = Vector2.zero;
    }

    /// <summary>把近似 dp 长度换算到画布。平板、模拟器及错误 DPI 有上下界，确保保留棋盘面积。</summary>
    public static float Scale(RectTransform root)
    {
        float height = Mathf.Max(1f, root.rect.height);
        float dpi = Application.isEditor ? 0f : Screen.dpi;
        float dpHeight = dpi > 0f ? Screen.safeArea.height * 160f / dpi : 360f;
        float result = height / Mathf.Clamp(dpHeight, 336f, 460f);
        return Mathf.Max(0.01f, Mathf.Min(result, root.rect.width / 590f));
    }

    /// <summary>指针坐标以屏幕像素计，屏幕空间摄像机的世界缩放不等于画布缩放。</summary>
    public static float Pixels(RectTransform root)
    {
        float width = Screen.safeArea.width > 0 ? Screen.safeArea.width : Screen.width;
        return Scale(root) * width / Mathf.Max(1f, root.rect.width);
    }
    #endregion

    #region 控件
    /// <summary>沿用系统菜单的九切片按钮、灰底选中态和确认框。</summary>
    public const string ButtonFrame = "ui_border_2";
    public const string SelectedFrame = "ui_border_3";
    public const string WindowFrame = "ui_border_15";

    /// <summary>建立不改变父节点布局的 UI 子节点。</summary>
    private static RectTransform Create(Transform parent, string name)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    /// <summary>定位到安全区或父控件指定锚点，传入画布单位。</summary>
    public static void Place(Component item, Vector2 anchor, Vector2 pivot, float x, float y, float width, float height)
    {
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    /// <summary>创建底板，装饰默认不参与点击。</summary>
    public static Image Panel(Transform parent, string name, Color color, bool raycast = false)
    {
        var image = Create(parent, name).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    /// <summary>使用原 UI 图集，九切片按项目按钮的像素密度绘制，不改动共享图集或预制体。</summary>
    public static void SetFrame(Image image, string sprite = ButtonFrame)
    {
        IconHandler.Instance.SetUIIcon(sprite, image);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = Color.white;
    }

    /// <summary>非交互装饰沿用原像素图，保持宽高比并让出射线。</summary>
    public static Image Decoration(Transform parent, string name, string sprite)
    {
        var image = Panel(parent, name, Color.white);
        IconHandler.Instance.SetUIIcon(sprite, image);
        image.preserveAspect = true;
        return image;
    }

    /// <summary>带九切片的触控面板，按需阻挡下层手势。</summary>
    public static Image FramedPanel(Transform parent, string name, string sprite = ButtonFrame, bool raycast = false)
    {
        var image = Panel(parent, name, Color.white, raycast);
        SetFrame(image, sprite);
        return image;
    }

    /// <summary>沿用游戏像素字体与其回退字体，默认填充父控件。</summary>
    public static TextMeshProUGUI Label(Transform parent, string name, string text, float fontSize)
    {
        var label = Create(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
        if (pixelFont == null)
            pixelFont = Resources.Load<TMP_FontAsset>("Front/fusion-pixel-10px-monospaced-zh_hans SDF");
        if (pixelFont != null)
            label.font = pixelFont;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = fontSize;
        label.color = Color.white;
        label.text = text;
        return label;
    }

    /// <summary>有文字时复用游戏系统按钮的常态与按下图，纯手势区域保持透明。</summary>
    public static AndroidTouchButton Button(Transform parent, string name, string text, Action click = null)
    {
        var image = Panel(parent, name, Color.clear, true);
        var button = image.gameObject.AddComponent<AndroidTouchButton>();
        button.Background = image;
        button.Click = click;
        if (!string.IsNullOrEmpty(text))
        {
            SetFrame(image);
            IconHandler.Instance.GetIconSprite(SpriteAtlasTypeEnum.UI, "ui_border_1", sprite => button.PressedSprite = sprite);
            button.Label = Label(image.transform, "Caption", text, 36);
            button.Label.enableAutoSizing = true;
            button.Label.fontSizeMin = 16;
            button.Label.fontSizeMax = 40;
            button.Label.margin = new Vector4(10, 6, 10, 6);
        }
        return button;
    }
    #endregion
}
