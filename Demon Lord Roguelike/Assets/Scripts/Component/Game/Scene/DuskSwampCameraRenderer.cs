using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>只在沼泽主镜头中选用轻量渲染器，保留战斗相机自己的后处理和 Volume。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class DuskSwampCameraRenderer : MonoBehaviour
{
    #region 渲染器选择

    [Tooltip("从当前画质档的渲染器列表中选取，未登记时沿用相机设置")]
    [SerializeField] private ScriptableRendererData preferredRenderer;

    // URP 仅公开 SetRenderer。进入场景时读取原始索引，退场可准确还原 -1（跟随画质）或显式选择。
    private static readonly FieldInfo RendererIndex = typeof(UniversalAdditionalCameraData)
        .GetField("m_RendererIndex", BindingFlags.Instance | BindingFlags.NonPublic);

    private UniversalRenderPipelineAsset boundPipeline;
    private Camera boundCamera;
    private UniversalAdditionalCameraData boundData;
    private int originalIndex;
    private int selectedIndex;

    /// <summary>在 URP 为相机栈选择渲染器前切换，镜像、UI 和场景视图使用各自的渲染器。</summary>
    private void SelectRenderer(ScriptableRenderContext context, List<Camera> cameras)
    {
        bool playing = Application.IsPlaying(gameObject);
#if UNITY_EDITOR
        if (!playing && UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) != null)
            return;
#endif
        var pipeline = UniversalRenderPipeline.asset;
        var main = playing ? Camera.main : null;
        if (boundData != null && (pipeline != boundPipeline || (playing && main != boundCamera)))
            RestoreRenderer();

        if (boundData != null || pipeline == null || preferredRenderer == null || RendererIndex == null)
            return;

        foreach (var camera in cameras)
        {
            bool target = playing ? camera == main : camera.gameObject.scene == gameObject.scene && camera.CompareTag("MainCamera");
            if (camera.cameraType != CameraType.Game || !target)
                continue;
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.renderType != CameraRenderType.Base)
                continue;

            var renderers = pipeline.rendererDataList;
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                // Addressables 中的资源副本可按类型和名称对应到当前 URP 资产实际注册的渲染器。
                if (renderer == null || (renderer != preferredRenderer &&
                    (renderer.GetType() != preferredRenderer.GetType() || renderer.name != preferredRenderer.name)))
                    continue;
                if (data.scriptableRenderer == pipeline.GetRenderer(i))
                    return;

                originalIndex = (int)RendererIndex.GetValue(data);
                selectedIndex = i;
                boundPipeline = pipeline;
                boundCamera = camera;
                boundData = data;
                data.SetRenderer(i);
                return;
            }
        }
    }

    /// <summary>编辑器展示相机仅在实际绘制时切换，以免把预览值保存到场景。</summary>
    private void EndPreview(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (boundData != null && !Application.IsPlaying(gameObject) && cameras.Contains(boundCamera))
            RestoreRenderer();
    }

    /// <summary>归还相机原有渲染器，保留其他系统在此期间作出的显式选择。</summary>
    private void RestoreRenderer()
    {
        if (boundData != null && (int)RendererIndex.GetValue(boundData) == selectedIndex)
            boundData.SetRenderer(originalIndex);
        boundCamera = null;
        boundData = null;
        boundPipeline = null;
    }

    #endregion

    #region 生命周期

    /// <summary>场地启用时订阅相机栈渲染。</summary>
    private void OnEnable()
    {
        RenderPipelineManager.beginContextRendering += SelectRenderer;
        RenderPipelineManager.endContextRendering += EndPreview;
    }

    /// <summary>离场时恢复主相机，并停止处理其他场景的渲染。</summary>
    private void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= SelectRenderer;
        RenderPipelineManager.endContextRendering -= EndPreview;
        RestoreRenderer();
    }

    #endregion
}
