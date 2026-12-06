using System;
using UnityEngine;

/// <summary>为场景中使用顶点动画的网格预留剔除空间，包含摄影机与灯光的可见性判断。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class SceneMeshAnimationBounds : MonoBehaviour
{
    #region 配置

    [Serializable]
    private struct Group
    {
        [Tooltip("在网格局部坐标中，各轴两端分别增加的距离。")]
        public Vector3 padding;
        public MeshRenderer[] renderers;
    }

    [SerializeField] private Group[] groups = Array.Empty<Group>();

    #endregion

    #region 渲染边界

    /// <summary>按网格原始包围盒添加余量，重复启用时不会累加。</summary>
    private void OnEnable()
    {
        foreach (Group group in groups)
        {
            if (group.renderers == null)
                continue;
            foreach (MeshRenderer target in group.renderers)
            {
                if (!target || !target.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh)
                    continue;

                Bounds bounds = filter.sharedMesh.bounds;
                bounds.Expand(2f * group.padding);
                target.localBounds = bounds;
            }
        }
    }

    /// <summary>关闭组件后恢复渲染器从模型读取的包围盒。</summary>
    private void OnDisable()
    {
        foreach (Group group in groups)
        {
            if (group.renderers == null)
                continue;
            foreach (MeshRenderer target in group.renderers)
            {
                if (target)
                    target.ResetLocalBounds();
            }
        }
    }

    #endregion
}
