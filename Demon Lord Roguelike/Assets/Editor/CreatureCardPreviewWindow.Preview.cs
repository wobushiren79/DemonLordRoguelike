using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>临时画布与预览相机只渲染克隆的卡牌，不打开游戏或修改场景。</summary>
public partial class CreatureCardPreviewWindow
{
    #region 预览状态

    private const string CardFolder = "Assets/Resources/UI/Common";
    private static readonly string[] ViewLabels = { "全部", "小卡", "详情大卡" };
    private static readonly string[] SpeedLabels = { "0.25×", "0.5×", "1×", "2×" };
    private static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f };
    private readonly List<string> warnings = new();
    private PreviewRenderUtility stage;
    private Canvas canvas;
    private UIViewCreatureCardItem smallCard;
    private UIViewCreatureCardDetails largeCard;
    private RenderTexture output;
    private Color backdrop = new Color(0.15f, 0.16f, 0.18f);
    private Vector2 pan;
    private float zoom = 1f;
    private float elapsed;
    private int speedIndex = 2;
    private double lastFrame;
    private int viewMode;
    private bool isAnimating = true;
    private bool rebuildPending;
    private bool cardDirty;
    private bool frameDirty;
    private string renderError;
    private string warningText;

    /// <summary>词条数量与预制现有槽位一致，创建临时实例之前按现有默认值限制。</summary>
    private int BuffCapacity => largeCard != null && largeCard.ui_Buff != null ? largeCard.ui_Buff.childCount : 6;

    /// <summary>合并重复的缺图或骨架提示，避免连续重绘时刷屏。</summary>
    private void WarnPreview(string message)
    {
        if (!warnings.Contains(message)) warnings.Add(message);
    }

    /// <summary>只更新显示字段，不重建骨架、随机外观或动画时间。</summary>
    private void InvalidateCard()
    {
        cardDirty = true;
        frameDirty = true;
        Repaint();
    }

    /// <summary>预制、角色或随机种子更换时在下一次重绘重建预览。</summary>
    private void RebuildPreview()
    {
        renderError = null;
        rebuildPending = true;
        InvalidateCard();
    }

    /// <summary>保存卡片预制后同步更新显示，保留用户设置。</summary>
    private void OnProjectChange()
    {
        if (stage == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (prefabHash != GetCardPrefabHash()) RebuildPreview();
    }

    private Hash128 prefabHash;

    /// <summary>检查两个根预制及其嵌套依赖是否发生改变。</summary>
    private static Hash128 GetCardPrefabHash()
    {
        var hash = AssetDatabase.GetAssetDependencyHash($"{CardFolder}/UIViewCreatureCardItem.prefab");
        hash.Append(AssetDatabase.GetAssetDependencyHash($"{CardFolder}/UIViewCreatureCardDetails.prefab").ToString());
        return hash;
    }

    #endregion

    #region 窗口预览操作

    /// <summary>仅在动画播放时主动请求重绘，后台和暂停时不推进时钟。</summary>
    private void UpdatePreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !isAnimating || renderError != null || loadError != null) return;
        if (EditorApplication.timeSinceStartup - lastFrame >= 1d / 30d) Repaint();
    }

    /// <summary>显示取景工具、卡牌画面及非阻断警告。</summary>
    private void DrawViewport()
    {
        using var panel = new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Layout)
            warningText = warnings.Count == 0 ? null : string.Join("\n", warnings.GetRange(0, Mathf.Min(3, warnings.Count)));
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            EditorGUI.BeginChangeCheck();
            viewMode = GUILayout.Toolbar(viewMode, ViewLabels, EditorStyles.toolbarButton, GUILayout.Width(164));
            if (EditorGUI.EndChangeCheck())
            {
                ResetFraming();
                InvalidateCard();
            }
            GUILayout.FlexibleSpace();
            EditorGUI.BeginChangeCheck();
            backdrop = EditorGUILayout.ColorField(GUIContent.none, backdrop, false, false, false, GUILayout.Width(46));
            if (EditorGUI.EndChangeCheck()) frameDirty = true;
            if (GUILayout.Button("适应窗口", EditorStyles.toolbarButton, GUILayout.Width(66))) ResetFraming();
        }
        Rect viewport = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        HandleNavigation(viewport);
        if (Event.current.type == EventType.Repaint)
        {
            double now = EditorApplication.timeSinceStartup;
            float delta = isAnimating ? Mathf.Clamp((float)(now - lastFrame), 0, 0.1f) * Speeds[speedIndex] : 0f;
            lastFrame = now;
            float dpi = EditorGUIUtility.pixelsPerPoint;
            if (renderError == null)
            {
                try
                {
                    RenderPreview(Mathf.RoundToInt(viewport.width * dpi), Mathf.RoundToInt(viewport.height * dpi), delta);
                }
                catch (Exception ex)
                {
                    renderError = $"预览失败   {ex.GetBaseException().Message}";
                    Debug.LogException(ex);
                    DisposePreview();
                }
            }
            if (output != null) GUI.DrawTexture(viewport, output, ScaleMode.StretchToFill, false);
        }
        if (renderError != null)
        {
            GUI.Label(new Rect(viewport.x + 12, viewport.y + 12, viewport.width - 24, 86), renderError, EditorStyles.wordWrappedLabel);
            if (GUI.Button(new Rect(viewport.x + 12, viewport.y + 104, 100, 24), "重试预览")) RebuildPreview();
        }
        if (!string.IsNullOrEmpty(warningText))
            EditorGUILayout.HelpBox(warningText, MessageType.Warning);
        DrawTimeline();
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button(isAnimating ? "暂停" : "播放", EditorStyles.toolbarButton, GUILayout.Width(44)))
            {
                isAnimating = !isAnimating;
                lastFrame = EditorApplication.timeSinceStartup;
            }
            speedIndex = EditorGUILayout.Popup(speedIndex, SpeedLabels, EditorStyles.toolbarPopup, GUILayout.Width(57));
            GUILayout.FlexibleSpace();
            if (position.width > 1100) GUILayout.Label("滚轮缩放 · 拖动平移", EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();
            zoom = GUILayout.HorizontalSlider(zoom, 0.4f, 4f, GUILayout.Width(108));
            if (EditorGUI.EndChangeCheck()) frameDirty = true;
            GUILayout.Label($"{zoom:P0}", EditorStyles.miniLabel, GUILayout.Width(45));
        }
    }

    /// <summary>拖动时暂停并同步定位大卡待机与扫光，方便定格查看亮芯和拖尾。</summary>
    private void DrawTimeline()
    {
        using var row = new EditorGUILayout.HorizontalScope();
        var track = largeSpine?.animation != null ? largeSpine.animation.AnimationState?.GetTrack(0) : null;
        bool shine = styledBuffLabels.Count > 0;
        float duration = shine ? UIViewBuffShowItem.BuffShineCycleDuration : track?.Animation?.Duration ?? 0f;
        using var inactive = new EditorGUI.DisabledScope(viewMode == 1 || duration <= 0f);
        GUILayout.Label(shine ? "扫光周期" : "待机动画", EditorStyles.miniLabel, GUILayout.Width(56));
        float phase = duration > 0 ? Mathf.Repeat(elapsed, duration) : 0f;
        EditorGUI.BeginChangeCheck();
        float target = GUILayout.HorizontalSlider(phase, 0f, Mathf.Max(0.01f, duration));
        if (EditorGUI.EndChangeCheck())
        {
            isAnimating = false;
            elapsed = Mathf.Max(0f, elapsed - phase + Mathf.Min(target, duration - 0.0001f));
            if (track != null) track.TrackTime = elapsed;
            frameDirty = true;
            Repaint();
        }
        GUILayout.Label($"{phase:F2} / {duration:F2} 秒", EditorStyles.miniLabel, GUILayout.Width(88));
    }

    /// <summary>恢复按当前内容边界自适应的取景。</summary>
    private void ResetFraming()
    {
        zoom = 1f;
        pan = Vector2.zero;
        frameDirty = true;
        Repaint();
    }

    /// <summary>滚轮以鼠标为中心缩放，左键或中键拖动画面，双击适应窗口。</summary>
    private void HandleNavigation(Rect viewport)
    {
        Event e = Event.current;
        int control = GUIUtility.GetControlID(FocusType.Passive);
        if (viewport.Contains(e.mousePosition) && e.type == EventType.ScrollWheel)
        {
            float before = zoom;
            zoom = Mathf.Clamp(zoom * Mathf.Pow(1.12f, -e.delta.y / 3f), 0.4f, 4f);
            Vector2 offset = e.mousePosition - viewport.center;
            pan = offset - (offset - pan) * (zoom / before);
        }
        else if (viewport.Contains(e.mousePosition) && e.type == EventType.MouseDown && (e.button == 0 || e.button == 2))
        {
            GUI.FocusControl(null);
            if (e.clickCount == 2) ResetFraming();
            else GUIUtility.hotControl = control;
        }
        else if (GUIUtility.hotControl == control && e.type == EventType.MouseDrag)
            pan += e.delta;
        else if (GUIUtility.hotControl == control && e.type == EventType.MouseUp)
            GUIUtility.hotControl = 0;
        else return;
        e.Use();
        frameDirty = true;
        Repaint();
    }

    #endregion

    #region 独立画布与相机

    /// <summary>创建隐藏的预览场景与世界空间画布，保留渐变、字体和遮罩需要的通道。</summary>
    private void CreateStage()
    {
        DisposePreview();
        rebuildPending = false;
        warnings.Clear();
        elapsed = 0;
        prefabHash = GetCardPrefabHash();
        stage = new PreviewRenderUtility(true);
        Camera camera = stage.camera;
        camera.enabled = false;
        // 本项目 URP 的 Preview 相机不提交 UGUI，保留隔离场景并用 Game 类型显式渲染。
        camera.cameraType = CameraType.Game;
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 2000;
        camera.useOcclusionCulling = false;
        camera.allowHDR = camera.allowMSAA = false;
        var root = new GameObject("CreatureCardPreview", typeof(RectTransform)) { hideFlags = HideFlags.HideAndDontSave };
        root.layer = LayerMask.NameToLayer("UI");
        camera.cullingMask = 1 << root.layer;
        root.SetActive(false);
        stage.AddSingleGO(root);
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.referencePixelsPerUnit = 100;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2
            | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        ((RectTransform)root.transform).sizeDelta = new Vector2(1920, 1080);
        smallCard = InstantiateCard<UIViewCreatureCardItem>();
        largeCard = InstantiateCard<UIViewCreatureCardDetails>();
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = root.layer;
        smallCard.AutoLinkUI();
        largeCard.AutoLinkUI();
        largeCard.SetDetailsDirection(Direction2DEnum.Right);
        root.SetActive(true);
        BuildAppearance(selectedCreature, selectedNpc, appearanceSeed);
        BindSpines(smallCard.ui_Icon, largeCard.ui_Icon);
        cardDirty = true;
    }

    /// <summary>在预览画布内克隆正式卡片并固定根节点的预制尺寸。</summary>
    private T InstantiateCard<T>() where T : BaseUIView
    {
        string path = $"{CardFolder}/{typeof(T).Name}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<T>(path);
        if (prefab == null) throw new InvalidOperationException($"未找到卡牌预制或组件 {path}");
        T card = Instantiate(prefab, canvas.transform, false);
        card.gameObject.SetActive(true);
        RectTransform rect = card.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = ((RectTransform)prefab.transform).rect.size;
        rect.localScale = Vector3.one;
        rect.localPosition = Vector3.zero;
        return card;
    }

    /// <summary>重建自适应高度的详情、词条和属性布局，计算大小卡与详情容器的实际总边界。</summary>
    private Bounds LayoutCards()
    {
        smallCard.gameObject.SetActive(viewMode != 2);
        largeCard.gameObject.SetActive(viewMode != 1);
        BindCard(smallCard, largeCard);
        BindBuffs(largeCard);
        largeCard.RefreshUILayout();
        var small = smallCard.rectTransform;
        var large = largeCard.rectTransform;
        var details = largeCard.ui_Details;
        if (viewMode != 1)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(large);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(details);
        }
        small.anchoredPosition = new Vector2(-(large.rect.width + small.rect.width) / 2f - 24f, 0);
        var bounds = new Bounds(large.position, large.rect.size);
        if (viewMode == 1) return new Bounds(small.position, small.rect.size);
        if (viewMode == 0) bounds.Encapsulate(new Bounds(small.position, small.rect.size));
        if (details.gameObject.activeInHierarchy)
            bounds.Encapsulate(new Bounds(details.TransformPoint(details.rect.center), details.rect.size));
        return bounds;
    }

    private Bounds layoutBounds;

    /// <summary>按实际像素尺寸复用带深度模板的渲染目标，动画停止时只对变更重绘。</summary>
    private void RenderPreview(int width, int height, float deltaTime)
    {
        if (width < 2 || height < 2) return;
        if (rebuildPending || canvas == null || smallCard == null || largeCard == null) CreateStage();
        if (cardDirty)
        {
            layoutBounds = LayoutCards();
            cardDirty = false;
            frameDirty = true;
        }
        if (output == null || output.width != width || output.height != height || !output.IsCreated())
        {
            ReleaseOutput();
            output = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "卡牌预览", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear
            };
            output.Create();
            frameDirty = true;
        }
        if (!frameDirty && deltaTime <= 0) return;
        elapsed += deltaTime;
        TickSpines(deltaTime);
        TickBuffs(elapsed);
        Camera camera = stage.camera;
        camera.backgroundColor = backdrop;
        camera.targetTexture = output;
        var previous = RenderTexture.active;
        try
        {
            camera.rect = new Rect(0, 0, 1, 1);
            camera.aspect = (float)width / height;
            float extent = Mathf.Max(layoutBounds.extents.y, layoutBounds.extents.x / camera.aspect);
            camera.orthographicSize = Mathf.Max(1f, extent * 1.10f / zoom);
            float units = 2f * camera.orthographicSize * EditorGUIUtility.pixelsPerPoint / height;
            camera.transform.SetPositionAndRotation(layoutBounds.center + new Vector3(-pan.x * units, pan.y * units, -1000), Quaternion.identity);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            frameDirty = false;
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
        }
    }

    /// <summary>释放仅由此窗口持有的离屏纹理。</summary>
    private void ReleaseOutput()
    {
        if (output == null) return;
        output.Release();
        DestroyImmediate(output);
        output = null;
    }

    /// <summary>切换外观、关闭窗口和重载脚本时统一销毁预览副本、预览场景和材质。</summary>
    private void DisposePreview()
    {
        DisposeSpines();
        DisposeBuffs();
        warnings.Clear();
        stage?.Cleanup();
        stage = null;
        canvas = null;
        smallCard = null;
        largeCard = null;
        DisposeCardBindings();
        ReleaseOutput();
    }

    #endregion
}
