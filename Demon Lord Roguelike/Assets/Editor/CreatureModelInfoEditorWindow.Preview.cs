using System;
using System.Collections.Generic;
using Spine;
using Spine.Unity;
using Spine.Unity.Editor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 物种身体部件编辑窗口的 Spine 预览子系统：参考 ItemPreviewEditorWindow，
/// 使用独立预览场景、纯 Spine 皮肤合成和编辑器帧驱动，不访问运行时 Handler，也不进入 Play 模式。
/// </summary>
public partial class CreatureModelInfoEditorWindow : EditorWindow
{
    #region 预览状态

    /// <summary>右侧预览栏宽度与预览场景专用 Layer</summary>
    private const float PreviewColumnWidth = 380f;
    private const int PreviewLayer = 30;

    /// <summary>当前调色目标部件 ID，以及按部位类型组织的同物种组合</summary>
    private long selectedPreviewRowId;
    private Dictionary<int, long> selectedPreviewPartIds = new Dictionary<int, long>();

    /// <summary>各组合部件的预览颜色，键为 CreatureSkinTypeEnum 数值</summary>
    private Dictionary<int, Color> previewPartColors = new Dictionary<int, Color>();

    /// <summary>独立预览渲染工具与目标骨架</summary>
    private PreviewRenderUtility previewUtility;
    private SkeletonAnimation previewTargetAnim;

    /// <summary>当前骨架物种 ID，-1 表示没有有效骨架</summary>
    private int previewModelId = -1;

    /// <summary>骨架加载错误与非阻断皮肤警告</summary>
    private string previewLoadError;
    private string previewSkinWarning;

    /// <summary>当前骨架原始动画及播放状态</summary>
    private List<string> previewAnimNames = new List<string>();
    private int previewAnimIndex = -1;
    private bool previewPlaying;
    private bool previewLoop = true;
    private float previewTimeScale = 1f;
    private double previewLastUpdateTime;

    /// <summary>预览亮度、持久化键及当前实例专属的克隆材质</summary>
    private const string PreviewBrightnessPrefKey = "CreatureModelInfoEditorWindow.PreviewBrightness";
    private float previewBrightness = 1f;
    private bool previewBrightnessInitialized;
    private List<Material> previewBrightnessMaterials = new List<Material>();

    /// <summary>预览相机缩放与平移</summary>
    private float previewCameraOrtho = 2f;
    private Vector3 previewCameraPos = new Vector3(0f, 1f, -10f);

    /// <summary>预览背景样式与动画列表滚动位置</summary>
    private GUIStyle previewBackgroundStyle;
    private Vector2 scrollAnimList;
    private Vector2 scrollPreviewParts;

    #endregion

    #region 预览生命周期

    /// <summary>初始化预览集合并订阅编辑器帧驱动和 Play 状态变化</summary>
    private void PreviewOnEnable()
    {
        EnsurePreviewCollections();
        previewBrightness = Mathf.Clamp(EditorPrefs.GetFloat(PreviewBrightnessPrefKey, 1f), 0f, 2f);
        previewLastUpdateTime = EditorApplication.timeSinceStartup;
        EditorApplication.update += OnPreviewEditorUpdate;
        EditorApplication.playModeStateChanged += OnPreviewPlayModeChanged;
    }

    /// <summary>退订编辑器事件并销毁预览实例</summary>
    private void PreviewOnDisable()
    {
        EditorApplication.update -= OnPreviewEditorUpdate;
        EditorApplication.playModeStateChanged -= OnPreviewPlayModeChanged;
        DisposePreview();
    }

    /// <summary>域重载后补齐预览集合，避免动画列表为空引用</summary>
    private void EnsurePreviewCollections()
    {
        if (previewAnimNames == null) previewAnimNames = new List<string>();
        if (previewBrightnessMaterials == null) previewBrightnessMaterials = new List<Material>();
        if (selectedPreviewPartIds == null) selectedPreviewPartIds = new Dictionary<int, long>();
        if (previewPartColors == null) previewPartColors = new Dictionary<int, Color>();
    }

    /// <summary>Play 状态切换时释放隐藏对象，返回编辑态后允许自动重建</summary>
    private void OnPreviewPlayModeChanged(PlayModeStateChange state)
    {
        DisposePreview();
        previewLoadError = null;
        previewSkinWarning = null;
        if (state == PlayModeStateChange.EnteredEditMode) Repaint();
    }

    /// <summary>非 Play 下手动推进选中骨架的动画并请求窗口重绘</summary>
    private void OnPreviewEditorUpdate()
    {
        if (Application.isPlaying || previewTargetAnim == null) return;
        double now = EditorApplication.timeSinceStartup;
        float deltaTime = Mathf.Min(0.1f, Mathf.Max(0f, (float)(now - previewLastUpdateTime)));
        previewLastUpdateTime = now;
        if (!previewPlaying) return;

        previewTargetAnim.Update(deltaTime * previewTimeScale);
        previewTargetAnim.Renderer.LateUpdate();
        if (previewTargetAnim.AnimationState.GetTrack(0) == null) previewPlaying = false;
        Repaint();
    }

    /// <summary>实例在域重载或 Play 后丢失时，于 Layout 事件安全重建</summary>
    private void EnsurePreviewAlive()
    {
        EnsurePreviewCollections();
        if (Application.isPlaying || GetSelectedPreviewRow() == null || previewTargetAnim != null || !string.IsNullOrEmpty(previewLoadError)) return;
        if (UnityEngine.Event.current != null && UnityEngine.Event.current.type == UnityEngine.EventType.Layout)
            RebuildPreview();
    }

    #endregion

    #region 部件选择

    /// <summary>按当前调色目标 ID 获取部件行，失效或不在组合中时返回 null</summary>
    private ModelInfoRow GetSelectedPreviewRow()
    {
        if (!selectedPreviewPartIds.ContainsValue(selectedPreviewRowId)) return null;
        return allRows.Find(item => item.id == selectedPreviewRowId);
    }

    /// <summary>获取按部位类型排序的当前同物种组合，自动跳过刷新后已失效的 ID</summary>
    private List<ModelInfoRow> GetSelectedPreviewRows()
    {
        List<ModelInfoRow> rows = new List<ModelInfoRow>();
        foreach (long skinId in selectedPreviewPartIds.Values)
        {
            ModelInfoRow row = allRows.Find(item => item.id == skinId);
            if (row != null) rows.Add(row);
        }
        rows.Sort((left, right) => left.partType.CompareTo(right.partType));
        return rows;
    }

    /// <summary>判断一个部件是否已加入当前组合</summary>
    private bool IsPreviewPartSelected(long skinId)
    {
        return selectedPreviewPartIds.ContainsValue(skinId);
    }

    /// <summary>加入或替换一个部件；同物种允许组合，跨物种自动清空旧组合</summary>
    private void SelectPreviewRow(ModelInfoRow row)
    {
        if (row == null) return;
        ModelInfoRow previousRow = GetSelectedPreviewRow();
        if (previousRow == null || previousRow.modelId != row.modelId)
        {
            selectedPreviewPartIds.Clear();
            previewPartColors.Clear();
        }
        selectedPreviewPartIds[row.partType] = row.id;
        if (!previewPartColors.ContainsKey(row.partType)) previewPartColors[row.partType] = Color.white;
        selectedPreviewRowId = row.id;
        RefreshPreviewSelection();
    }

    /// <summary>从组合中移除一个部位，并自动选择下一个调色目标</summary>
    private void RemovePreviewPart(int partType)
    {
        if (!selectedPreviewPartIds.TryGetValue(partType, out long removedId)) return;
        selectedPreviewPartIds.Remove(partType);
        previewPartColors.Remove(partType);
        if (removedId == selectedPreviewRowId)
        {
            selectedPreviewRowId = 0;
            foreach (long skinId in selectedPreviewPartIds.Values)
            {
                selectedPreviewRowId = skinId;
                break;
            }
        }
        if (selectedPreviewPartIds.Count == 0)
            ClearPreviewParts();
        else
            RefreshPreviewSelection();
    }

    /// <summary>清空全部组合、调色和预览实例</summary>
    private void ClearPreviewParts()
    {
        selectedPreviewPartIds.Clear();
        previewPartColors.Clear();
        selectedPreviewRowId = 0;
        DisposePreview();
        previewLoadError = null;
        previewSkinWarning = null;
        Repaint();
    }

    /// <summary>刷新当前组合；同物种保留动画和镜头，跨物种重建骨架</summary>
    private void RefreshPreviewSelection()
    {
        ModelInfoRow row = GetSelectedPreviewRow();
        if (row == null)
        {
            ClearPreviewParts();
            return;
        }
        if (row.modelId != previewModelId || previewTargetAnim == null || !string.IsNullOrEmpty(previewLoadError))
        {
            RebuildPreview();
            return;
        }
        try
        {
            ApplySelectedPartToSkeleton();
        }
        catch (Exception exception)
        {
            previewLoadError = "部件刷新失败：" + exception.Message;
        }
        Repaint();
    }

    /// <summary>源表刷新后剔除失效部件，保留有效同物种组合并重建预览</summary>
    private void RefreshPreviewAfterDataReload()
    {
        previewLoadError = null;
        previewSkinWarning = null;
        List<int> partTypes = new List<int>(selectedPreviewPartIds.Keys);
        foreach (int partType in partTypes)
        {
            long skinId = selectedPreviewPartIds[partType];
            if (allRows.Exists(item => item.id == skinId)) continue;
            selectedPreviewPartIds.Remove(partType);
            previewPartColors.Remove(partType);
        }
        if (!IsPreviewPartSelected(selectedPreviewRowId))
        {
            selectedPreviewRowId = 0;
            foreach (long skinId in selectedPreviewPartIds.Values)
            {
                selectedPreviewRowId = skinId;
                break;
            }
        }
        if (GetSelectedPreviewRow() == null)
        {
            ClearPreviewParts();
            return;
        }
        ModelInfoRow primaryRow = GetSelectedPreviewRow();
        partTypes = new List<int>(selectedPreviewPartIds.Keys);
        foreach (int partType in partTypes)
        {
            ModelInfoRow row = allRows.Find(item => item.id == selectedPreviewPartIds[partType]);
            if (row != null && row.modelId == primaryRow.modelId) continue;
            selectedPreviewPartIds.Remove(partType);
            previewPartColors.Remove(partType);
        }
        RebuildPreview();
    }

    #endregion

    #region 预览构建与销毁

    /// <summary>加载选中物种的骨架，应用基础身体与选中部件，并默认播放 Idle</summary>
    private void RebuildPreview()
    {
        DisposePreview();
        EnsurePreviewCollections();
        previewLoadError = null;
        previewSkinWarning = null;
        previewAnimNames.Clear();
        previewAnimIndex = -1;

        try
        {
            ModelInfoRow row = GetSelectedPreviewRow();
            if (row == null) return;
            previewModelId = row.modelId;
            if (!modelResPathMap.TryGetValue(row.modelId, out string resPath) || string.IsNullOrEmpty(resPath))
            {
                previewLoadError = $"物种 {row.modelId} 未配置 Spine 资源路径。";
                return;
            }
            SkeletonDataAsset asset = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(resPath);
            if (asset == null)
            {
                previewLoadError = $"找不到 Spine 资源，请确认资源已导入：\n{resPath}";
                return;
            }

            SpineEditorUtilities.ConfirmInitialization();
            previewUtility = new PreviewRenderUtility(true);
            Camera previewCamera = previewUtility.camera;
            previewCamera.orthographic = true;
            previewCamera.cullingMask = 1 << PreviewLayer;
            previewCamera.nearClipPlane = 0.01f;
            previewCamera.farClipPlane = 1000f;
            previewCamera.orthographicSize = previewCameraOrtho;
            previewCamera.transform.position = previewCameraPos;

            previewTargetAnim = InstantiatePreviewSkeleton(asset);
            if (previewTargetAnim == null)
            {
                previewLoadError = "无法实例化骨架数据，请检查 Spine 版本兼容性或资源完整性。";
                return;
            }
            ApplyPreviewBrightness();
            foreach (Spine.Animation animation in previewTargetAnim.Skeleton.Data.Animations)
                previewAnimNames.Add(animation.Name);

            ApplySelectedPartToSkeleton();
            FramePreviewCamera();
            string idleName = GetIdleAnimName(previewTargetAnim);
            int idleIndex = previewAnimNames.IndexOf(idleName);
            if (idleIndex >= 0)
                PlayPreviewAnimation(idleIndex);
            else if (previewAnimNames.Count > 0)
                previewSkinWarning = AppendPreviewWarning(previewSkinWarning, "骨架没有命中标准 Idle 动画，请从动画列表手动选择。");
            previewLastUpdateTime = EditorApplication.timeSinceStartup;
        }
        catch (Exception exception)
        {
            DisposePreview();
            previewLoadError = "预览加载失败：" + exception.Message;
        }
        Repaint();
    }

    /// <summary>创建隐藏 SkeletonAnimation 并移入独立预览场景，保持 Renderer 启用</summary>
    private SkeletonAnimation InstantiatePreviewSkeleton(SkeletonDataAsset asset)
    {
        SkeletonAnimation skeletonAnimation = EditorInstantiation.InstantiateSkeletonAnimation(
            asset, skinName: "", destroyInvalid: true, useObjectFactory: false);
        if (skeletonAnimation == null) return null;
        skeletonAnimation.gameObject.hideFlags = HideFlags.HideAndDontSave;
        skeletonAnimation.gameObject.layer = PreviewLayer;
        previewUtility.AddSingleGO(skeletonAnimation.gameObject);
        skeletonAnimation.Renderer.LateUpdate();
        return skeletonAnimation;
    }

    /// <summary>销毁预览对象并清理 PreviewRenderUtility，避免向当前场景残留对象</summary>
    private void DisposePreview()
    {
        previewPlaying = false;
        DestroyPreviewBrightnessMaterials();
        if (previewTargetAnim != null)
        {
            DestroyImmediate(previewTargetAnim.gameObject);
            previewTargetAnim = null;
        }
        previewModelId = -1;
        previewAnimIndex = -1;
        previewAnimNames?.Clear();
        if (previewUtility != null)
        {
            previewUtility.Cleanup();
            previewUtility = null;
        }
    }

    #endregion

    #region 皮肤合成

    /// <summary>把该物种基础身体与当前同物种部件组合及各自颜色应用到预览骨架</summary>
    private void ApplySelectedPartToSkeleton()
    {
        ModelInfoRow primaryRow = GetSelectedPreviewRow();
        List<ModelInfoRow> selectedRows = GetSelectedPreviewRows();
        if (previewTargetAnim == null || previewTargetAnim.skeleton == null || primaryRow == null || selectedRows.Count == 0) return;
        previewSkinWarning = null;
        previewLoadError = null;

        Skeleton skeleton = previewTargetAnim.skeleton;
        Skin combined = new Skin("creature-part-preview-combined");
        List<string> missingSkins = new List<string>();
        bool hasSelectedBase = selectedRows.Exists(item => item.partType == (int)CreatureSkinTypeEnum.Base);
        ModelInfoRow baseRow = allRows.Find(item => item.modelId == primaryRow.modelId
            && item.partType == (int)CreatureSkinTypeEnum.Base && item.showType == 0);
        if (baseRow != null && !hasSelectedBase)
            AddPreviewSkin(skeleton, combined, baseRow, missingSkins);
        else if (baseRow == null && !hasSelectedBase)
            previewSkinWarning = AppendPreviewWarning(previewSkinWarning, "该物种未配置基础皮肤，仅显示组合部件。");
        foreach (ModelInfoRow row in selectedRows)
            AddPreviewSkin(skeleton, combined, row, missingSkins);

        skeleton.SetSkin(combined);
        skeleton.SetupPoseSlots();
        foreach (ModelInfoRow row in selectedRows)
            ApplyPreviewPartColor(skeleton, row);
        float scale = modelScaleMap.TryGetValue(primaryRow.modelId, out float configuredScale) ? configuredScale : 1f;
        previewTargetAnim.transform.localScale = Vector3.one * scale;
        previewTargetAnim.Update(0);
        previewTargetAnim.Renderer.LateUpdate();
        if (missingSkins.Count > 0)
            previewSkinWarning = AppendPreviewWarning(previewSkinWarning, "当前骨架缺少皮肤：" + string.Join("、", missingSkins));
    }

    /// <summary>按运行时规则把部件颜色应用到皮肤名末段对应的 Slot</summary>
    private void ApplyPreviewPartColor(Skeleton skeleton, ModelInfoRow row)
    {
        if (row == null || row.colorState == 0 || string.IsNullOrEmpty(row.resName)) return;
        Color color = GetPreviewPartColor(row.partType);
        if (row.colorState == 1) color.a = 1f;
        string slotName = row.resName.Substring(row.resName.LastIndexOf('/') + 1);
        skeleton.FindSlot(slotName)?.SetColor(color);
    }

    /// <summary>获取指定部位的预览颜色，未调整过时返回白色</summary>
    private Color GetPreviewPartColor(int partType)
    {
        return previewPartColors.TryGetValue(partType, out Color color) ? color : Color.white;
    }

    /// <summary>保存指定部件的预览颜色并立即刷新 Spine，颜色状态 1 强制不透明</summary>
    private void SetPreviewPartColor(ModelInfoRow row, Color color)
    {
        if (row == null || row.colorState == 0) return;
        if (row.colorState == 1) color.a = 1f;
        previewPartColors[row.partType] = color;
        if (previewTargetAnim != null) ApplySelectedPartToSkeleton();
        Repaint();
    }

    /// <summary>将一条 Excel 部件记录加入组合皮肤，并收集缺失资源名</summary>
    private void AddPreviewSkin(Skeleton skeleton, Skin combined, ModelInfoRow row, List<string> missingSkins)
    {
        if (row == null || string.IsNullOrEmpty(row.resName))
        {
            if (row != null) missingSkins.Add($"ID:{row.id}(空资源名)");
            return;
        }
        Skin itemSkin = skeleton.Data.FindSkin(row.resName);
        if (itemSkin == null)
            missingSkins.Add(row.resName);
        else
            combined.AddSkin(itemSkin);
    }

    /// <summary>追加一条非阻断预览警告</summary>
    private string AppendPreviewWarning(string original, string addition)
    {
        return string.IsNullOrEmpty(original) ? addition : original + "\n" + addition;
    }

    #endregion

    #region 预览亮度

    /// <summary>把当前亮度应用到预览实例的克隆材质，必要时先建立材质覆盖</summary>
    private void ApplyPreviewBrightness()
    {
        if (previewTargetAnim == null) return;
        if (!previewBrightnessInitialized) CreatePreviewBrightnessMaterials();
        foreach (Material material in previewBrightnessMaterials)
        {
            if (material != null) material.SetFloat("_Brightness", previewBrightness);
        }
    }

    /// <summary>按图集权威材质清单创建预览专属克隆，跳过混合页和不支持亮度的材质</summary>
    private void CreatePreviewBrightnessMaterials()
    {
        previewBrightnessInitialized = true;
        previewBrightnessMaterials.Clear();
        if (previewTargetAnim == null || previewTargetAnim.SkeletonDataAsset == null) return;
        SkeletonRenderer renderer = previewTargetAnim.Renderer as SkeletonRenderer;
        if (renderer == null) return;

        Dictionary<Material, Material> customOverride = renderer.CustomMaterialOverride;
        var atlasAssets = previewTargetAnim.SkeletonDataAsset.atlasAssets;
        foreach (var atlasAsset in atlasAssets)
        {
            if (atlasAsset == null || atlasAsset.Materials == null) continue;
            foreach (Material sourceMaterial in atlasAsset.Materials)
            {
                if (sourceMaterial == null || !sourceMaterial.HasProperty("_Brightness")
                    || sourceMaterial.name.EndsWith("-Multiply") || sourceMaterial.name.EndsWith("-Screen"))
                    continue;
                Material clone = new Material(sourceMaterial)
                {
                    name = sourceMaterial.name + "_PreviewBrightness",
                    hideFlags = HideFlags.HideAndDontSave
                };
                clone.EnableKeyword("_COLOR_ADJUST");
                clone.SetFloat("_Brightness", previewBrightness);
                previewBrightnessMaterials.Add(clone);
                customOverride[sourceMaterial] = clone;
            }
        }
    }

    /// <summary>销毁预览专属亮度材质，防止窗口重开或物种切换后残留</summary>
    private void DestroyPreviewBrightnessMaterials()
    {
        if (previewBrightnessMaterials != null)
        {
            foreach (Material material in previewBrightnessMaterials)
            {
                if (material != null) DestroyImmediate(material);
            }
            previewBrightnessMaterials.Clear();
        }
        previewBrightnessInitialized = false;
    }

    #endregion

    #region 动画控制

    /// <summary>使用静态动画候选配置查找当前骨架的 Idle 原始动画名</summary>
    private string GetIdleAnimName(SkeletonAnimation skeletonAnimation)
    {
        HashSet<string> animationNames = new HashSet<string>();
        foreach (Spine.Animation animation in skeletonAnimation.Skeleton.Data.Animations)
            animationNames.Add(animation.Name);
        return SpineAnimationStateCfg.CheckSpineAnim(SpineAnimationStateEnum.Idle, animationNames);
    }

    /// <summary>按当前循环设置播放指定索引的原始动画</summary>
    private void PlayPreviewAnimation(int index)
    {
        if (previewTargetAnim == null || index < 0 || index >= previewAnimNames.Count) return;
        previewAnimIndex = index;
        previewTargetAnim.AnimationState.SetAnimation(0, previewAnimNames[index], previewLoop);
        previewPlaying = true;
        previewLastUpdateTime = EditorApplication.timeSinceStartup;
        Repaint();
    }

    /// <summary>停止动画并恢复 Setup Pose</summary>
    private void StopPreviewAnimation()
    {
        if (previewTargetAnim == null) return;
        previewPlaying = false;
        previewTargetAnim.AnimationState.ClearTracks();
        previewTargetAnim.Skeleton.SetupPose();
        ApplySelectedPartToSkeleton();
        Repaint();
    }

    #endregion

    #region 预览绘制

    /// <summary>绘制右侧选中部件信息、Spine 画面、播放控制和动画列表</summary>
    private void DrawPreviewColumn()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(PreviewColumnWidth), GUILayout.ExpandHeight(true));
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Spine 组合预览", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        using (new EditorGUI.DisabledScope(GetSelectedPreviewRow() == null))
        {
            if (GUILayout.Button("重建", GUILayout.Width(52))) RebuildPreview();
        }
        EditorGUILayout.EndHorizontal();

        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Play 期间已释放预览，退出 Play 后自动恢复。", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        ModelInfoRow row = GetSelectedPreviewRow();
        if (row == null)
        {
            EditorGUILayout.HelpBox("点击左侧部件开始组合；同物种不同部位可叠加，同部位自动替换。", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUILayout.LabelField($"{GetSpeciesName(row.modelId)} ({row.modelId}) | {GetPartTypeLabel(row.partType)}", EditorStyles.miniLabel);
        EditorGUILayout.LabelField(new GUIContent(row.resName ?? "", row.resName ?? ""), EditorStyles.wordWrappedMiniLabel);
        DrawPreviewPartList();
        DrawPreviewColorEditor(row);
        if (!string.IsNullOrEmpty(previewLoadError)) EditorGUILayout.HelpBox(previewLoadError, MessageType.Warning);
        if (!string.IsNullOrEmpty(previewSkinWarning)) EditorGUILayout.HelpBox(previewSkinWarning, MessageType.Warning);
        if (previewTargetAnim == null)
        {
            if (string.IsNullOrEmpty(previewLoadError))
                EditorGUILayout.HelpBox("当前没有可显示的 Spine 实例，请点击「重建」重试。", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }

        DrawPreviewArea();
        DrawPreviewControls();
        DrawAnimList();
        EditorGUILayout.EndVertical();
    }

    /// <summary>绘制当前同物种组合清单，支持切换调色目标、逐项移除和清空</summary>
    private void DrawPreviewPartList()
    {
        List<ModelInfoRow> rows = GetSelectedPreviewRows();
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"组合部件（{rows.Count}）", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("清空", EditorStyles.miniButton, GUILayout.Width(46))) ClearPreviewParts();
        EditorGUILayout.EndHorizontal();

        float listHeight = Mathf.Clamp(rows.Count * 22f + 4f, 30f, 88f);
        scrollPreviewParts = EditorGUILayout.BeginScrollView(scrollPreviewParts, GUILayout.Height(listHeight));
        foreach (ModelInfoRow row in rows)
        {
            bool isPrimary = row.id == selectedPreviewRowId;
            EditorGUILayout.BeginHorizontal();
            Color oldBackground = GUI.backgroundColor;
            if (isPrimary) GUI.backgroundColor = new Color(0.35f, 0.65f, 0.95f);
            if (GUILayout.Button((isPrimary ? "▶ " : "") + GetPartTypeLabel(row.partType), EditorStyles.miniButtonLeft))
            {
                selectedPreviewRowId = row.id;
                Repaint();
            }
            GUI.backgroundColor = oldBackground;
            if (GUILayout.Button("移除", EditorStyles.miniButton, GUILayout.Width(44))) RemovePreviewPart(row.partType);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    /// <summary>绘制当前调色目标的颜色控件，颜色状态 2 额外显示透明度滑条</summary>
    private void DrawPreviewColorEditor(ModelInfoRow row)
    {
        if (row == null) return;
        if (row.colorState == 0)
        {
            EditorGUILayout.LabelField($"调色：{GetPartTypeName(row.partType)} 不可调色（color_state=0）", EditorStyles.miniLabel);
            return;
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"调色：{GetPartTypeName(row.partType)}", GUILayout.Width(130));
        Color oldColor = GetPreviewPartColor(row.partType);
        Color newColor = EditorGUILayout.ColorField(oldColor, GUILayout.Width(150));
        if (row.colorState == 1) newColor.a = 1f;
        if (newColor != oldColor) SetPreviewPartColor(row, newColor);
        if (GUILayout.Button("重置", EditorStyles.miniButton, GUILayout.Width(46))) SetPreviewPartColor(row, Color.white);
        EditorGUILayout.EndHorizontal();

        if (row.colorState == 2)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("透明度", GUILayout.Width(130));
            oldColor = GetPreviewPartColor(row.partType);
            float newAlpha = EditorGUILayout.Slider(oldColor.a, 0f, 1f);
            if (Mathf.Abs(newAlpha - oldColor.a) > 0.0001f)
            {
                Color color = oldColor;
                color.a = newAlpha;
                SetPreviewPartColor(row, color);
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    /// <summary>绘制可缩放和平移的 Spine 预览画面</summary>
    private void DrawPreviewArea()
    {
        Rect rect = GUILayoutUtility.GetRect(160f, float.MaxValue, 160f, float.MaxValue,
            GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        HandlePreviewInput(rect);
        if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint || previewUtility == null) return;
        previewBackgroundStyle = previewBackgroundStyle ?? new GUIStyle("PreBackground");
        previewUtility.BeginPreview(rect, previewBackgroundStyle);
        Camera previewCamera = previewUtility.camera;
        previewCamera.orthographicSize = previewCameraOrtho;
        previewCamera.transform.position = previewCameraPos;
        previewCamera.Render();
        Texture texture = previewUtility.EndPreview();
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, false);
    }

    /// <summary>处理预览区域的滚轮缩放与左/右键拖拽平移</summary>
    private void HandlePreviewInput(Rect rect)
    {
        UnityEngine.Event currentEvent = UnityEngine.Event.current;
        if (currentEvent == null || !rect.Contains(currentEvent.mousePosition)) return;
        if (currentEvent.type == UnityEngine.EventType.ScrollWheel)
        {
            previewCameraOrtho = Mathf.Max(0.01f, previewCameraOrtho * (1f + currentEvent.delta.y * 0.05f));
            currentEvent.Use();
            Repaint();
        }
        else if (currentEvent.type == UnityEngine.EventType.MouseDrag && (currentEvent.button == 0 || currentEvent.button == 2))
        {
            float worldPerPixel = previewCameraOrtho * 2f / Mathf.Max(1f, rect.height);
            previewCameraPos -= new Vector3(currentEvent.delta.x, -currentEvent.delta.y, 0f) * worldPerPixel;
            currentEvent.Use();
            Repaint();
        }
    }

    /// <summary>绘制播放/暂停、停止、循环、速度、进度和视角复位控制</summary>
    private void DrawPreviewControls()
    {
        if (previewTargetAnim == null) return;
        TrackEntry track = previewTargetAnim.AnimationState.GetTrack(0);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(previewPlaying ? "暂停" : "播放", GUILayout.Width(48)))
        {
            if (previewPlaying)
                previewPlaying = false;
            else if (previewAnimIndex >= 0)
            {
                if (track == null)
                    PlayPreviewAnimation(previewAnimIndex);
                else
                    previewPlaying = true;
            }
            else
            {
                string idleName = GetIdleAnimName(previewTargetAnim);
                int idleIndex = previewAnimNames.IndexOf(idleName);
                if (idleIndex >= 0) PlayPreviewAnimation(idleIndex);
            }
        }
        if (GUILayout.Button("停止", GUILayout.Width(48))) StopPreviewAnimation();
        bool newLoop = EditorGUILayout.ToggleLeft("循环", previewLoop, GUILayout.Width(50));
        if (newLoop != previewLoop)
        {
            previewLoop = newLoop;
            if (track != null) track.Loop = previewLoop;
        }
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("重置视角", GUILayout.Width(72))) FramePreviewCamera();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("速度", GUILayout.Width(36));
        previewTimeScale = EditorGUILayout.Slider(previewTimeScale, 0f, 2f);
        EditorGUILayout.LabelField(previewTimeScale.ToString("0.00") + "x", GUILayout.Width(48));
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("亮度", GUILayout.Width(36));
        float newBrightness = EditorGUILayout.Slider(previewBrightness, 0f, 2f);
        EditorGUILayout.LabelField(previewBrightness.ToString("0.00") + "x", GUILayout.Width(48));
        EditorGUILayout.EndHorizontal();
        if (Mathf.Abs(newBrightness - previewBrightness) > 0.0001f)
        {
            previewBrightness = newBrightness;
            EditorPrefs.SetFloat(PreviewBrightnessPrefKey, previewBrightness);
            ApplyPreviewBrightness();
            Repaint();
        }

        track = previewTargetAnim.AnimationState.GetTrack(0);
        if (track == null || track.Animation.Duration <= 0f) return;
        float duration = track.Animation.Duration;
        float time = Mathf.Min(track.TrackTime, duration);
        EditorGUILayout.BeginHorizontal();
        float newTime = EditorGUILayout.Slider(time, 0f, duration);
        EditorGUILayout.LabelField($"{time:F2}/{duration:F2}s", EditorStyles.miniLabel, GUILayout.Width(88));
        EditorGUILayout.EndHorizontal();
        if (Mathf.Abs(newTime - time) > 0.0001f)
        {
            track.TrackTime = newTime;
            previewTargetAnim.Update(0);
            previewTargetAnim.Renderer.LateUpdate();
            Repaint();
        }
    }

    /// <summary>绘制最终骨架的全部原始动画，点击即可切换播放</summary>
    private void DrawAnimList()
    {
        EditorGUILayout.LabelField($"动画列表（{previewAnimNames.Count}）", EditorStyles.boldLabel);
        scrollAnimList = EditorGUILayout.BeginScrollView(scrollAnimList, GUILayout.Height(100));
        Color oldColor = GUI.backgroundColor;
        for (int i = 0; i < previewAnimNames.Count; i++)
        {
            bool isCurrent = i == previewAnimIndex;
            GUI.backgroundColor = isCurrent ? new Color(0.4f, 0.8f, 1f) : oldColor;
            if (GUILayout.Button((isCurrent ? "▶ " : "") + previewAnimNames[i], EditorStyles.miniButtonLeft))
                PlayPreviewAnimation(i);
        }
        GUI.backgroundColor = oldColor;
        EditorGUILayout.EndScrollView();
    }

    #endregion

    #region 相机取景

    /// <summary>按当前 Renderer 包围盒居中并适配预览相机</summary>
    private void FramePreviewCamera()
    {
        Bounds bounds = new Bounds();
        if (!MergeRendererBounds(previewTargetAnim, ref bounds, false) || bounds.size.y < 0.0001f)
        {
            previewCameraOrtho = 2f;
            previewCameraPos = new Vector3(0f, 1f, -10f);
            Repaint();
            return;
        }
        previewCameraOrtho = Mathf.Max(0.01f, bounds.size.y);
        previewCameraPos = bounds.center + new Vector3(0f, 0f, -10f);
        Repaint();
    }

    /// <summary>合并有效骨架的 Renderer 包围盒</summary>
    private bool MergeRendererBounds(SkeletonAnimation skeletonAnimation, ref Bounds bounds, bool hasBounds)
    {
        if (skeletonAnimation == null || !skeletonAnimation.gameObject.activeSelf) return hasBounds;
        Renderer renderer = skeletonAnimation.GetComponent<Renderer>();
        if (renderer == null || renderer.bounds.size.y < 0.0001f) return hasBounds;
        if (hasBounds)
            bounds.Encapsulate(renderer.bounds);
        else
            bounds = renderer.bounds;
        return true;
    }

    #endregion
}
