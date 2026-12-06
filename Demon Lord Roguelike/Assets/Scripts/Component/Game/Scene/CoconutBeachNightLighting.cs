using System;
using UnityEngine;

/// <summary>夜景分支启用时，为同一片沙滩的海水、沙面和云设置月光着色。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class CoconutBeachNightLighting : MonoBehaviour
{
    #region 夜景着色

    private static readonly int NightAmount = Shader.PropertyToID("_NightAmount");
    [SerializeField] private MeshRenderer[] surfaces = Array.Empty<MeshRenderer>();
    private MaterialPropertyBlock[] previousBlocks;

    /// <summary>只覆盖本场景实例的夜景参数，保留各渲染器已有的属性。</summary>
    private void OnEnable()
    {
        previousBlocks = new MaterialPropertyBlock[surfaces.Length];
        var night = new MaterialPropertyBlock();
        for (int i = 0; i < surfaces.Length; i++)
        {
            MeshRenderer surface = surfaces[i];
            if (!surface)
                continue;

            surface.GetPropertyBlock(night);
            if (!night.isEmpty)
            {
                previousBlocks[i] = new MaterialPropertyBlock();
                surface.GetPropertyBlock(previousBlocks[i]);
            }
            night.SetFloat(NightAmount, 1f);
            surface.SetPropertyBlock(night);
        }
    }

    /// <summary>返回白天或卸载夜景时，恢复各渲染器进入夜景前的属性。</summary>
    private void OnDisable()
    {
        if (previousBlocks == null)
            return;

        for (int i = 0; i < previousBlocks.Length && i < surfaces.Length; i++)
        {
            if (surfaces[i])
                surfaces[i].SetPropertyBlock(previousBlocks[i]);
        }
        previousBlocks = null;
    }

    #endregion
}
