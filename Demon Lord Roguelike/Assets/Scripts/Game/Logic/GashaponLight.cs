using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>每颗蛋用一个动态网格绘制拖尾、光晕和冲击波，避免为每个光点分配物体。</summary>
internal sealed class GashaponLight : IDisposable
{
    private readonly Mesh mesh;
    private readonly Material material;
    private readonly GameObject root;
    private readonly List<Vector3> positions = new(384);
    private readonly List<Vector4> uv = new(384);
    private readonly List<Color> colors = new(384);
    private readonly List<int> indices = new(576);
    private readonly Color tint;
    private Vector3 foot;
    private Vector3 up;
    private float altitude;
    private static readonly Color Gold = new Color32(255, 168, 44, 255);
    private static readonly Color Cream = new Color32(255, 247, 193, 255);

    #region 绘制
    /// <summary>使用和裂纹共用的顶点色着色器，光斑独立于蛋壳，破壳后继续衰减。</summary>
    public GashaponLight(Transform egg, Color color)
    {
        tint = color;
        var shader = Resources.Load<Shader>("GashaponLight");
        if (shader == null)
            return;

        root = new GameObject("GashaponLight", typeof(MeshFilter), typeof(MeshRenderer));
        root.layer = egg.gameObject.layer;
        root.transform.SetParent(egg.parent, false);
        root.transform.rotation = Quaternion.Euler(11.31f, 0, 0);
        mesh = new Mesh { name = "GashaponLight" };
        mesh.MarkDynamic();
        root.GetComponent<MeshFilter>().sharedMesh = mesh;
        material = new Material(shader);
        material.SetFloat("_Sprites", 1f);
        root.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    /// <summary>在当前世界中心开始一帧，所有光点都使用同一平面坐标。</summary>
    private bool Begin(Vector3 center)
    {
        if (!root)
            return false;
        root.transform.position = center + Vector3.back * 0.23f;
        var basis = root.transform.localToWorldMatrix;
        up = new Vector3(basis.m10, basis.m11, basis.m12);
        foot = root.transform.parent.position;
        altitude = center.y - foot.y;
        positions.Clear();
        colors.Clear();
        uv.Clear();
        indices.Clear();
        return true;
    }

    /// <summary>镜头前的光斑按顶点到地面的实际高度平滑减弱。</summary>
    private void Quad(Vector2 center, float w, float h, Color color, float alpha, float ring = 0, float angle = 0)
    {
        if (alpha < 0.002f || w <= 0 || h <= 0) return;
        Vector2 axis = new(Mathf.Cos(angle), Mathf.Sin(angle));
        Push(center, axis * w, Vector2.Perpendicular(axis) * h, color, alpha, ring, false);
    }

    /// <summary>贴地光圈始终平铺在落点的 XZ 面上，避开地面深度冲突，透视由原相机决定。</summary>
    private void Ground(float radius, Color color, float alpha, float ring = 0)
    {
        if (alpha < 0.002f || radius <= 0) return;
        var toLocal = root.transform.worldToLocalMatrix;
        Push(toLocal.MultiplyPoint3x4(foot + Vector3.up * 0.008f), toLocal.MultiplyVector(Vector3.right * radius),
            toLocal.MultiplyVector(Vector3.forward * radius), color, alpha, ring, true);
    }

    /// <summary>两种朝向共用一张动态网格。UV 的最后一维为光斑离地高度。</summary>
    private void Push(Vector3 center, Vector3 x, Vector3 y, Color color, float alpha, float ring, bool ground)
    {
        int start = positions.Count;
        color.a = alpha;
        positions.Add(center - x - y);
        positions.Add(center + x - y);
        positions.Add(center + x + y);
        positions.Add(center - x + y);
        for (int i = 0; i < 4; i++)
        {
            var p = positions[start + i];
            float height = ground ? 1f : Vector3.Dot(up, p) + altitude;
            uv.Add(new Vector4(i == 1 || i == 2 ? 1 : -1, i < 2 ? -1 : 1, ring, height));
            colors.Add(color);
        }
        indices.Add(start);
        indices.Add(start + 1);
        indices.Add(start + 2);
        indices.Add(start);
        indices.Add(start + 2);
        indices.Add(start + 3);
    }

    /// <summary>上传复用的顶点缓冲。</summary>
    private void Flush()
    {
        mesh.Clear();
        mesh.SetVertices(positions);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(indices, 0);
    }
    #endregion

    #region 演出
    /// <summary>飞行时在路径上留下短光尾，触地后扩散光环。</summary>
    public void Flight(Vector3 center, Vector3 previous, float elapsed, float landing)
    {
        if (!Begin(center))
            return;
        if (elapsed < landing)
        {
            Vector2 trail = root.transform.InverseTransformVector(previous - center);
            for (int i = 1; i <= 8; i++)
            {
                float s = i / 8f;
                Quad(trail * s, 0.025f, 0.025f, tint, 1 - s);
            }
            Quad(Vector2.zero, 0.48f, 0.48f, tint, 0.35f * Mathf.Exp(-elapsed * 11));
        }
        else
        {
            foot = center;
            float u = Mathf.Clamp01((elapsed - landing) / 0.26f);
            float w = 0.38f * (1 - (1 - u) * (1 - u));
            Ground(w, tint, 1 - u, 0.015f);
            Ground(0.5f, tint, (1 - u) * 0.52f);
        }
        Flush();
    }

    /// <summary>普通蛋仅透光，满值时额外聚光并在爆开前收束成一道亮线。</summary>
    public void Crack(Vector3 center, float time, float progress, bool full, float hold, bool focused)
    {
        if (!Begin(center))
            return;
        Color color = full ? Gold : tint;
        // 单颗满值时稍压暗周围，批量跳过不叠加暗角，也不改共享的后处理设置。
        if (full && focused)
            Quad(Vector2.zero, 6, 6, Color.black, 0.2f * progress + 0.26f * hold, -1);
        Ground(0.68f, color, 0.48f * progress);
        Quad(Vector2.zero, 0.74f, 0.76f, color, progress * (full ? 0.35f : 0.11f) * (1 - hold));
        if (full)
        {
            float a = progress * (1 - hold);
            float radius = 0.32f + progress * 0.57f;
            Ground(radius, color, a * 0.65f, 0.004f);
            Ground(radius * 0.83f, color, a * 0.36f, 0.005f);
            for (int i = 0; i < 50; i++)
            {
                float angle = i * 2.4f + time * 0.68f;
                float phase = Mathf.Repeat(i * 0.67f + time * (1.55f + i % 5 * 0.43f), 1);
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.78f);
                Quad(dir * (0.18f + (1 - phase * phase) * (0.5f + i % 7 * 0.11f)),
                    0.019f + phase * 0.044f, 0.007f, i % 3 == 0 ? Cream : color,
                    a * Mathf.Sin(phase * Mathf.PI), 0, angle);
            }
            Quad(Vector2.zero, 1.31f, 0.025f, Cream, hold);
            Quad(Vector2.zero, 0.28f, 0.37f, Cream, hold * 0.85f);
        }
        Flush();
    }

    /// <summary>破壳亮芯快速衰减，冲击环向外扩散，星屑沿弹道下坠。</summary>
    public void Burst(Vector3 center, float age, bool full)
    {
        if (!Begin(center))
            return;
        Color color = full ? Gold : tint;
        float power = Mathf.Exp(-age / (full ? 0.107f : 0.066f));
        float life = Mathf.Clamp01(age / (full ? 0.78f : 0.48f));
        float spread = full ? 1.32f : 0.56f;
        float radius = spread * (1 - Mathf.Pow(1 - Mathf.Clamp01(life * 1.75f), 3));
        float fade = Mathf.Max(0, 1 - life * 2f);
        Quad(Vector2.zero, radius, radius, color, fade, 0.006f);
        Quad(Vector2.zero, spread * 1.55f, spread * 1.4f, color, power * (full ? 1.5f : 0.58f));
        Quad(Vector2.zero, 0.59f, 0.59f, full ? Cream : Color.white, power * (full ? 2.8f : 1.1f));
        if (full)
        {
            Ground(radius, Gold, fade, 0.014f);
            Quad(Vector2.zero, 1.55f, 0.062f, Cream, power);
        }
        for (int i = 0; i < (full ? 76 : 36); i++)
        {
            float angle = i * 2.39996f;
            float u = Mathf.Min(1, life * (1 + i % 7 * 0.22f));
            float r = spread * (0.42f + i % 13 * 0.067f) * (1 - Mathf.Pow(1 - u, 3));
            var p = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r - age * age * 0.65f);
            Quad(p, i % 4 == 0 ? 0.27f * (1 - u) : 0.022f, 0.011f,
                full && i % 3 == 0 ? Cream : color, 1 - u, 0, angle);
        }
        Flush();
    }
    #endregion

    #region 清理
    /// <summary>释放运行时网格与独立材质。</summary>
    public void Dispose()
    {
        if (root) UnityEngine.Object.Destroy(root);
        if (mesh) UnityEngine.Object.Destroy(mesh);
        if (material) UnityEngine.Object.Destroy(material);
    }
    #endregion
}
