using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>战斗中使用框架的平面倒影，编辑场景时也能跟随正在查看的镜头预览水面。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class DuskSwampReflection : PlanarReflection, IFightRoadSurface
{
    #region 战斗水面

    /// <summary>镜像相机与布阵棋盘共用的水面。</summary>
    public Renderer RoadSurfaceRenderer => waterRenderer;

    #endregion

    #region 生命周期

    /// <summary>战斗相机使用框架的更新时序，编辑预览延迟到场景和水面引用均就绪后启动。</summary>
    protected new void OnEnable()
    {
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
        {
            EditorApplication.update += RefreshPreview;
            return;
        }
#endif
        base.OnEnable();
    }

    /// <summary>在战斗镜头完成本帧移动后刷新倒影。</summary>
    protected new void LateUpdate()
    {
        if (Application.IsPlaying(gameObject))
            base.LateUpdate();
    }

    /// <summary>场景关闭或水面停用时释放镜像相机及纹理。</summary>
    protected new void OnDisable()
    {
#if UNITY_EDITOR
        EditorApplication.update -= RefreshPreview;
        lastPreviewCamera = null;
#endif
        base.OnDisable();
    }

    #endregion

#if UNITY_EDITOR
    #region 编辑器预览

    private Camera lastPreviewCamera;
    private Matrix4x4 lastPreviewView;
    private Matrix4x4 lastPreviewProjection;
    private double nextIdleRefresh;

    /// <summary>场景视图获得焦点时跟随其相机，其他时候使用该展示场景的主相机。</summary>
    private void RefreshPreview()
    {
        var scene = gameObject.scene;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || waterRenderer == null ||
            !scene.isLoaded || scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene() ||
            EditorSceneManager.IsPreviewScene(scene) || PrefabStageUtility.GetPrefabStage(gameObject) != null)
            return;

        var sceneView = SceneView.lastActiveSceneView;
        bool useSceneView = sceneView != null && EditorWindow.focusedWindow == sceneView;
        var source = useSceneView ? sceneView.camera : Camera.main;
        if (source == null || (!useSceneView && source.gameObject.scene != scene))
            return;

        double now = EditorApplication.timeSinceStartup;
        if (source == lastPreviewCamera && source.worldToCameraMatrix == lastPreviewView &&
            source.projectionMatrix == lastPreviewProjection && now < nextIdleRefresh)
            return;

        if (reflectionCamera == null)
        {
            base.OnEnable();
            reflectionCamera.gameObject.hideFlags = HideFlags.HideAndDontSave;
            reflectionRT.hideFlags = HideFlags.HideAndDontSave;
        }
        RenderReflection(source);
        lastPreviewCamera = source;
        lastPreviewView = source.worldToCameraMatrix;
        lastPreviewProjection = source.projectionMatrix;
        nextIdleRefresh = now + 0.25d;
    }

    #endregion
#endif
}
