using System;
using System.Collections.Generic;
using Spine;
using Spine.Unity;
using Spine.Unity.Editor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 道具预览窗口的 Spine 子系统：参考 NPC 创建编辑工具，以预览场景和纯 Spine API 驱动单模型，不访问运行时单例。
/// </summary>
public partial class ItemPreviewEditorWindow
{
    #region 预览状态
    /// <summary>独立预览渲染工具。</summary>
    private PreviewRenderUtility previewUtility;
    /// <summary>当前目标 SkeletonAnimation。</summary>
    private SkeletonAnimation previewTargetAnim;
    /// <summary>当前编辑器安全装配的临时生物。</summary>
    private CreatureBean previewCreatureData;
    /// <summary>当前骨架对应的物种模型 ID，-1=无骨架。</summary>
    private long previewModelId = -1;
    /// <summary>骨架或配置加载错误。</summary>
    private string previewLoadError;
    /// <summary>当前骨架缺失皮肤等非阻断警告。</summary>
    private string previewSkinWarning;
    /// <summary>当前骨架全部原始动画名。</summary>
    private List<string> previewAnimNames;
    /// <summary>当前动画索引，-1=未播放。</summary>
    private int previewAnimIndex = -1;
    /// <summary>是否正在推进动画。</summary>
    private bool previewPlaying;
    /// <summary>是否循环播放当前动画。</summary>
    private bool previewLoop = true;
    /// <summary>动画播放速度。</summary>
    private float previewTimeScale = 1f;
    /// <summary>上一编辑器帧时间。</summary>
    private double previewLastUpdateTime;
    /// <summary>预览相机正交尺寸。</summary>
    private float previewCameraOrtho = 1f;
    /// <summary>预览相机位置。</summary>
    private Vector3 previewCameraPos = new Vector3(0f, 0f, -10f);
    /// <summary>预览场景专用 Layer。</summary>
    private const int PreviewLayer = 30;
    /// <summary>预览背景样式。</summary>
    private GUIStyle previewBackgroundStyle;
    /// <summary>动画列表滚动位置。</summary>
    private Vector2 scrollAnimList;
    #endregion

    #region 生命周期
    /// <summary>订阅编辑器帧驱动和 Play 状态变化，并夹紧持久化速度。</summary>
    private void PreviewOnEnable()
    {
        previewTimeScale = Mathf.Clamp(previewTimeScale, 0f, 2f);
        previewLastUpdateTime = EditorApplication.timeSinceStartup;
        EditorApplication.update += OnPreviewEditorUpdate;
        EditorApplication.playModeStateChanged += OnPreviewPlayModeChanged;
    }

    /// <summary>退订编辑器事件并销毁预览实例。</summary>
    private void PreviewOnDisable()
    {
        EditorApplication.update -= OnPreviewEditorUpdate;
        EditorApplication.playModeStateChanged -= OnPreviewPlayModeChanged;
        DisposePreview();
    }

    /// <summary>Play 状态切换时清理隐藏对象；回到编辑态后允许自动重建。</summary>
    /// <param name="state">播放模式变化状态。</param>
    private void OnPreviewPlayModeChanged(PlayModeStateChange state)
    {
        DisposePreview();
        previewLoadError = null;
        previewSkinWarning = null;
        if (state == PlayModeStateChange.EnteredEditMode)
            Repaint();
    }

    /// <summary>非 Play 下手动推进目标骨架，非循环动画结束后停止刷新。</summary>
    private void OnPreviewEditorUpdate()
    {
        if (Application.isPlaying || previewTargetAnim == null)
            return;
        double now = EditorApplication.timeSinceStartup;
        float deltaTime = Mathf.Min(0.1f, Mathf.Max(0f, (float)(now - previewLastUpdateTime)));
        previewLastUpdateTime = now;
        if (!previewPlaying)
            return;
        previewTargetAnim.Update(deltaTime * previewTimeScale);
        previewTargetAnim.Renderer.LateUpdate();
        if (previewTargetAnim.AnimationState.GetTrack(0) == null)
            previewPlaying = false;
        Repaint();
    }

    /// <summary>域重载或退出 Play 后，在 Layout 事件安全重建缺失的预览实例。</summary>
    private void EnsurePreviewAlive()
    {
        if (Application.isPlaying || GetSelectedCreature() == null || previewTargetAnim != null || !string.IsNullOrEmpty(previewLoadError))
            return;
        if (UnityEngine.Event.current != null && UnityEngine.Event.current.type == UnityEngine.EventType.Layout)
            RebuildPreview();
    }
    #endregion

    #region 预览构建与销毁
    /// <summary>按当前具体生物重建预览；仅初次加载、骨架变化或手动刷新时调用。</summary>
    private void RebuildPreview()
    {
        DisposePreview();
        previewLoadError = null;
        previewSkinWarning = null;
        previewAnimNames.Clear();
        previewAnimIndex = -1;
        try
        {
            CreatureInfoBean creature = GetSelectedCreature();
            if (creature == null)
                return;
            CreatureModelBean model = CreatureModelCfg.GetItemData(creature.model_id);
            if (model == null)
            {
                previewLoadError = $"找不到物种模型配置：{creature.model_id}";
                return;
            }
            previewModelId = model.id;
            if (string.IsNullOrEmpty(model.res_name))
            {
                previewLoadError = $"物种模型 {model.id} 未配置 Spine 资源路径。";
                return;
            }
            SkeletonDataAsset asset = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(model.res_name);
            if (asset == null)
            {
                previewLoadError = $"找不到 Spine 资源（资源未导入，或 Mod 资源不支持编辑器直读）：\n{model.res_name}";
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
            foreach (Spine.Animation animation in previewTargetAnim.Skeleton.Data.Animations)
                previewAnimNames.Add(animation.Name);
            previewCreatureData = BuildCreatureForEditor(creature);
            ApplyCreatureToSkeleton(previewTargetAnim, previewCreatureData);
            FramePreviewCamera();
            string idleName = GetIdleAnimName(previewTargetAnim);
            int idleIndex = previewAnimNames.IndexOf(idleName);
            if (idleIndex >= 0)
                PlayPreviewAnimation(idleIndex);
            else if (previewAnimNames.Count > 0)
                previewSkinWarning = AppendWarning(previewSkinWarning, "骨架没有命中标准 Idle 动画，请从动画列表手动选择。");
            previewLastUpdateTime = EditorApplication.timeSinceStartup;
        }
        catch (Exception exception)
        {
            DisposePreview();
            previewLoadError = "预览加载失败：" + exception.Message;
        }
        Repaint();
    }

    /// <summary>创建隐藏 SkeletonAnimation 并移入独立预览场景，保持 Renderer 启用以生成网格。</summary>
    /// <param name="asset">目标骨架资源。</param>
    /// <returns>预览骨架实例。</returns>
    private SkeletonAnimation InstantiatePreviewSkeleton(SkeletonDataAsset asset)
    {
        SkeletonAnimation skeletonAnimation = EditorInstantiation.InstantiateSkeletonAnimation(
            asset, skinName: "", destroyInvalid: true, useObjectFactory: false);
        if (skeletonAnimation == null)
            return null;
        skeletonAnimation.gameObject.hideFlags = HideFlags.HideAndDontSave;
        skeletonAnimation.gameObject.layer = PreviewLayer;
        previewUtility.AddSingleGO(skeletonAnimation.gameObject);
        skeletonAnimation.Renderer.LateUpdate();
        return skeletonAnimation;
    }

    /// <summary>销毁预览对象并清理 PreviewRenderUtility，不向当前场景残留 GameObject。</summary>
    private void DisposePreview()
    {
        previewPlaying = false;
        if (previewTargetAnim != null)
        {
            DestroyImmediate(previewTargetAnim.gameObject);
            previewTargetAnim = null;
        }
        previewCreatureData = null;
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

    #region 皮肤刷新
    /// <summary>刷新当前搭配；同物种只换皮肤并保留动作与镜头，物种变化才重建骨架。</summary>
    private void RefreshPreviewOutfit()
    {
        CreatureInfoBean creature = GetSelectedCreature();
        if (creature == null)
            return;
        if (creature.model_id != previewModelId || previewTargetAnim == null)
        {
            RebuildPreview();
            return;
        }
        try
        {
            previewLoadError = null;
            previewCreatureData = BuildCreatureForEditor(creature);
            ApplyCreatureToSkeleton(previewTargetAnim, previewCreatureData);
        }
        catch (Exception exception)
        {
            previewLoadError = "装备刷新失败：" + exception.Message;
        }
        Repaint();
    }

    /// <summary>把临时生物的真实皮肤数据通过纯 Spine API 合成到目标骨架，并立即刷新网格。</summary>
    /// <param name="skeletonAnimation">目标骨架。</param>
    /// <param name="creatureData">编辑器安全装配的临时生物。</param>
    private void ApplyCreatureToSkeleton(SkeletonAnimation skeletonAnimation, CreatureBean creatureData)
    {
        if (skeletonAnimation == null || skeletonAnimation.skeleton == null || creatureData == null)
            return;
        previewSkinWarning = null;
        Dictionary<string, SpineSkinBean> skinData = creatureData.GetSkinData(showType: 0, isNeedWeapon: true, isNeedEquip: true);
        Skeleton skeleton = skeletonAnimation.skeleton;
        Skin combined = new Skin("item-preview-combined");
        List<string> missingSkins = new List<string>();
        foreach (KeyValuePair<string, SpineSkinBean> itemData in skinData)
        {
            if (string.IsNullOrEmpty(itemData.Key))
                continue;
            Skin itemSkin = skeleton.Data.FindSkin(itemData.Key);
            if (itemSkin == null)
                missingSkins.Add(itemData.Key);
            else
                combined.AddSkin(itemSkin);
        }
        skeleton.SetSkin(combined);
        skeleton.SetupPoseSlots();

        foreach (KeyValuePair<string, SpineSkinBean> itemData in skinData)
        {
            SpineSkinBean skin = itemData.Value;
            if (skin == null || !skin.hasColor || string.IsNullOrEmpty(itemData.Key))
                continue;
            string slotName = itemData.Key.Substring(itemData.Key.LastIndexOf('/') + 1);
            skeleton.FindSlot(slotName)?.SetColor(skin.skinColor.GetColor());
        }
        CreatureModelBean model = creatureData.creatureModel;
        float scale = (model != null ? model.size_spine : 1f) * creatureData.GetBodySizeScale();
        skeletonAnimation.transform.localScale = Vector3.one * scale;
        skeletonAnimation.Update(0);
        skeletonAnimation.Renderer.LateUpdate();
        if (missingSkins.Count > 0)
            previewSkinWarning = AppendWarning(previewSkinWarning, "当前骨架缺少皮肤：" + string.Join("、", missingSkins));
    }

    /// <summary>追加一条非阻断预览警告。</summary>
    /// <param name="original">原有警告。</param>
    /// <param name="addition">新增警告。</param>
    /// <returns>合并后的警告文本。</returns>
    private string AppendWarning(string original, string addition)
    {
        return string.IsNullOrEmpty(original) ? addition : original + "\n" + addition;
    }
    #endregion

    #region 动画控制
    /// <summary>使用静态动画候选配置查找当前骨架的 Idle 原始动画名。</summary>
    /// <param name="skeletonAnimation">目标骨架。</param>
    /// <returns>待机动画名；未命中返回 null。</returns>
    private string GetIdleAnimName(SkeletonAnimation skeletonAnimation)
    {
        HashSet<string> animationNames = new HashSet<string>();
        foreach (Spine.Animation animation in skeletonAnimation.Skeleton.Data.Animations)
            animationNames.Add(animation.Name);
        return SpineAnimationStateCfg.CheckSpineAnim(SpineAnimationStateEnum.Idle, animationNames);
    }

    /// <summary>按当前循环设置播放指定索引的原始动画。</summary>
    /// <param name="index">动画索引。</param>
    private void PlayPreviewAnimation(int index)
    {
        if (previewTargetAnim == null || index < 0 || index >= previewAnimNames.Count)
            return;
        previewAnimIndex = index;
        previewTargetAnim.AnimationState.SetAnimation(0, previewAnimNames[index], previewLoop);
        previewPlaying = true;
        previewLastUpdateTime = EditorApplication.timeSinceStartup;
        Repaint();
    }

    /// <summary>停止动画并恢复 Setup Pose。</summary>
    private void StopPreviewAnimation()
    {
        if (previewTargetAnim == null)
            return;
        previewPlaying = false;
        previewTargetAnim.AnimationState.ClearTracks();
        previewTargetAnim.Skeleton.SetupPose();
        previewTargetAnim.Update(0);
        previewTargetAnim.Renderer.LateUpdate();
        Repaint();
    }
    #endregion

    #region 预览绘制
    /// <summary>绘制右栏的具体生物选择、Spine 画面、播放控制和全部动画。</summary>
    private void DrawPreviewColumn()
    {
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        DrawPreviewCreatureSelector();
        if (!string.IsNullOrEmpty(previewLoadError))
            EditorGUILayout.HelpBox(previewLoadError, MessageType.Warning);
        if (!string.IsNullOrEmpty(previewSkinWarning))
            EditorGUILayout.HelpBox(previewSkinWarning, MessageType.Warning);
        if (GetSelectedCreature() == null)
        {
            EditorGUILayout.HelpBox("请选择具体预览生物。", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }
        if (previewTargetAnim == null)
        {
            if (string.IsNullOrEmpty(previewLoadError))
                EditorGUILayout.HelpBox("当前没有可显示的 Spine 实例，请刷新配置重试。", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }
        DrawPreviewArea();
        DrawPreviewControls();
        DrawAnimList();
        EditorGUILayout.EndVertical();
    }

    /// <summary>绘制可缩放和平移的 Spine 预览画面。</summary>
    private void DrawPreviewArea()
    {
        Rect rect = GUILayoutUtility.GetRect(200f, float.MaxValue, 220f, float.MaxValue,
            GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        HandlePreviewInput(rect);
        if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint || previewUtility == null)
            return;
        previewBackgroundStyle = previewBackgroundStyle ?? new GUIStyle("PreBackground");
        previewUtility.BeginPreview(rect, previewBackgroundStyle);
        Camera previewCamera = previewUtility.camera;
        previewCamera.orthographicSize = previewCameraOrtho;
        previewCamera.transform.position = previewCameraPos;
        previewCamera.Render();
        Texture texture = previewUtility.EndPreview();
        GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill, false);
    }

    /// <summary>处理预览区域的滚轮缩放与左/右键拖拽平移。</summary>
    /// <param name="rect">预览区域。</param>
    private void HandlePreviewInput(Rect rect)
    {
        UnityEngine.Event currentEvent = UnityEngine.Event.current;
        if (currentEvent == null || !rect.Contains(currentEvent.mousePosition))
            return;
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

    /// <summary>绘制播放/暂停、停止、循环、速度、进度和视角复位控制。</summary>
    private void DrawPreviewControls()
    {
        if (previewTargetAnim == null)
            return;
        TrackEntry track = previewTargetAnim.AnimationState.GetTrack(0);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button(previewPlaying ? "暂停" : "播放", GUILayout.Width(52)))
        {
            if (previewPlaying)
            {
                previewPlaying = false;
            }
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
                if (idleIndex >= 0)
                    PlayPreviewAnimation(idleIndex);
            }
        }
        if (GUILayout.Button("停止", GUILayout.Width(52)))
            StopPreviewAnimation();
        bool newLoop = EditorGUILayout.ToggleLeft("循环", previewLoop, GUILayout.Width(54));
        if (newLoop != previewLoop)
        {
            previewLoop = newLoop;
            if (track != null)
                track.Loop = previewLoop;
            SavePreferences();
        }
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("重置视角", GUILayout.Width(76)))
            FramePreviewCamera();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("速度", GUILayout.Width(36));
        float newTimeScale = EditorGUILayout.Slider(previewTimeScale, 0f, 2f);
        EditorGUILayout.LabelField(previewTimeScale.ToString("0.00") + "x", GUILayout.Width(48));
        EditorGUILayout.EndHorizontal();
        if (Mathf.Abs(newTimeScale - previewTimeScale) > 0.0001f)
        {
            previewTimeScale = newTimeScale;
            SavePreferences();
        }

        track = previewTargetAnim.AnimationState.GetTrack(0);
        if (track == null || track.Animation.Duration <= 0f)
            return;
        float duration = track.Animation.Duration;
        float time = Mathf.Min(track.TrackTime, duration);
        EditorGUILayout.BeginHorizontal();
        float newTime = EditorGUILayout.Slider(time, 0f, duration);
        EditorGUILayout.LabelField($"{time:F2}/{duration:F2}s", EditorStyles.miniLabel, GUILayout.Width(92));
        EditorGUILayout.EndHorizontal();
        if (Mathf.Abs(newTime - time) > 0.0001f)
        {
            track.TrackTime = newTime;
            previewTargetAnim.Update(0);
            previewTargetAnim.Renderer.LateUpdate();
            Repaint();
        }
    }

    /// <summary>绘制最终骨架的全部原始动画，点击即可切换播放。</summary>
    private void DrawAnimList()
    {
        EditorGUILayout.LabelField($"动画列表（{previewAnimNames.Count}）", sectionStyle);
        scrollAnimList = EditorGUILayout.BeginScrollView(scrollAnimList, GUILayout.Height(130));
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
    /// <summary>按当前 Renderer 包围盒居中并适配预览相机。</summary>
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

    /// <summary>合并有效骨架的 Renderer 包围盒。</summary>
    /// <param name="skeletonAnimation">目标骨架。</param>
    /// <param name="bounds">待合并包围盒。</param>
    /// <param name="hasBounds">是否已有有效包围盒。</param>
    /// <returns>合并后是否存在有效包围盒。</returns>
    private bool MergeRendererBounds(SkeletonAnimation skeletonAnimation, ref Bounds bounds, bool hasBounds)
    {
        if (skeletonAnimation == null || !skeletonAnimation.gameObject.activeSelf)
            return hasBounds;
        Renderer renderer = skeletonAnimation.GetComponent<Renderer>();
        if (renderer == null || renderer.bounds.size.y < 0.0001f)
            return hasBounds;
        if (hasBounds)
            bounds.Encapsulate(renderer.bounds);
        else
            bounds = renderer.bounds;
        return true;
    }
    #endregion
}
