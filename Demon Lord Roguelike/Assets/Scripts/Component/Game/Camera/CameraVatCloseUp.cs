using Unity.Cinemachine;
using UnityEngine;

/// <summary>进阶落地特写。只修正本帧的镜头输出，不改变培养舱的跟随关系和基础镜头参数。</summary>
public sealed class CameraVatCloseUp : CinemachineExtension
{
    #region 特写构图

    private Vector3 focus;
    private float subjectHeight;
    private float weight;

    /// <summary>以落地姿态的固定轮廓为准，避免待机呼吸和武器动作带动变焦。</summary>
    internal void FrameSubject(Vector3 center, float height, float blend)
    {
        focus = center;
        subjectHeight = height;
        weight = Mathf.Clamp01(blend);
    }

    /// <summary>在跟随和构图之后推近，主体中心略低于画心，上方给成功标题留空。</summary>
    protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Finalize || weight <= 0f) return;
        var lens = state.Lens;
        var orientation = state.GetFinalOrientation();
        var forward = orientation * Vector3.forward;
        Vector3 delta = focus - state.GetFinalPosition();
        float depth = Vector3.Dot(delta, forward);
        if (depth <= 0) return;

        float viewHeight = lens.Orthographic ? lens.OrthographicSize * 2f
            : 2f * depth * Mathf.Tan(lens.FieldOfView * Mathf.Deg2Rad * 0.5f);
        float zoom = Mathf.Clamp(viewHeight * 0.45f / Mathf.Max(0.05f, subjectHeight), 1f, 2.1f);
        float height = viewHeight / Mathf.Lerp(1f, zoom, weight);
        if (lens.Orthographic) lens.OrthographicSize = height * 0.5f;
        else lens.FieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(height / (2f * depth));
        state.Lens = lens;
        state.PositionCorrection += (delta - forward * depth + orientation * Vector3.up * (height * 0.055f)) * weight;
    }
    #endregion
}
