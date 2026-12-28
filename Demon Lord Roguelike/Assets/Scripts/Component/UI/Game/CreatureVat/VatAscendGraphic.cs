using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Sprites;

/// <summary>培养舱的临时光效层。纯色网格与贴图星点分批提交，不参与射线检测。</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class VatAscendGraphic : Graphic
{
    #region 画布和投影
    private readonly List<UIVertex> vertices = new List<UIVertex>(256);
    private readonly List<int> indices = new List<int>(384);
    private VatAscendGraphic starLayer;
    private Sprite starSprite;
    private Vector4 starUV;
    private float starAspect;

    /// <summary>星点层采样所绑定精灵的实际图集页，其他层沿用默认白色纹理。</summary>
    public override Texture mainTexture => starSprite != null ? starSprite.texture : base.mainTexture;

    private Camera canvasCamera;
    private Camera sceneCamera;

    /// <summary>挂在游戏界面的相邻层级，原界面隐藏后仍能播放，弹窗和屏幕锁仍在上方。</summary>
    internal static VatAscendGraphic Create(Transform owner)
    {
        var root = new GameObject("VatAscendFX", typeof(RectTransform), typeof(VatAscendGraphic));
        root.layer = owner.gameObject.layer;
        var graphic = root.GetComponent<VatAscendGraphic>();
        graphic.raycastTarget = false;
        var rect = graphic.rectTransform;
        rect.SetParent(owner.parent, false);
        rect.SetSiblingIndex(owner.GetSiblingIndex() + 1);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        var canvas = owner.GetComponentInParent<Canvas>().rootCanvas;
        graphic.canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        graphic.sceneCamera = CameraHandler.Instance.manager.mainCamera;
        return graphic;
    }

    /// <summary>为同层的星点共用一个网格，前景和世界画布独立排序。</summary>
    internal void UseStarSprite(Sprite sprite)
    {
        if (sprite == null) return;
        if (starLayer == null)
        {
            var go = new GameObject("Stars", typeof(RectTransform), typeof(VatAscendGraphic));
            go.layer = gameObject.layer;
            starLayer = go.GetComponent<VatAscendGraphic>();
            starLayer.raycastTarget = false;
            var rect = starLayer.rectTransform;
            rect.SetParent(rectTransform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }
        starLayer.starSprite = sprite;
        starLayer.starAspect = sprite.rect.height / sprite.rect.width;
        starLayer.SetMaterialDirty();
    }

    /// <summary>用实际机位将场景锚点投影到光效层，跟随切舱和分辨率变化。</summary>
    internal Vector2 Project(Vector3 world)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,
            sceneCamera.WorldToScreenPoint(world), canvasCamera, out Vector2 point);
        return point;
    }

    /// <summary>复用上帧的顶点缓冲，所有特效在一次画布重绘中提交。</summary>
    internal void BeginFrame()
    {
        vertices.Clear();
        indices.Clear();
        if (starLayer != null) starLayer.BeginFrame();
        if (starSprite != null) starUV = DataUtility.GetOuterUV(starSprite);
        SetVerticesDirty();
    }

    /// <summary>一次提交当前层的所有顶点。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        mesh.AddUIVertexStream(vertices, indices);
    }
    #endregion

    #region 光效图形
    /// <summary>只改当前顶点的透明度，保留模板颜色。</summary>
    internal static Color Alpha(Color color, float opacity)
    {
        color.a = Mathf.Clamp01(opacity);
        return color;
    }
    /// <summary>添加带透明度的顶点。</summary>
    private void Add(Vector2 point, Color color, Vector2 uv = default)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = point;
        vertex.uv0 = uv;
        vertex.color = color;
        vertices.Add(vertex);
    }

    /// <summary>添加两端宽度和透明度可变的线段。</summary>
    internal void Beam(Vector2 from, Vector2 to, float a, float b, Color color, float fade = 1f)
    {
        Vector2 side = Vector2.Perpendicular(to - from).normalized;
        int i = vertices.Count;
        Add(from - side * a, color);
        Add(from + side * a, color);
        color.a *= fade;
        Add(to + side * b, color);
        Add(to - side * b, color);
        indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
        indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
    }

    /// <summary>由中心向外渐隐的椭圆辉光。</summary>
    internal void Glow(Vector2 p, float radius, float height, Color color)
    {
        if (color.a < 0.005f) return;
        int first = vertices.Count;
        Add(p, color);
        color.a = 0;
        for (int i = 0; i <= 24; i++)
        {
            float angle = i * (Mathf.PI / 12);
            Add(p + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * height), color);
            if (i == 0) continue;
            indices.Add(first); indices.Add(first + i + 1); indices.Add(first + i);
        }
    }

    /// <summary>光环沿地面和水面透视压扁，蓄力时可切换为圆形。</summary>
    internal void Ring(Vector2 center, float radius, Color color, float ratio = 0.19f, float width = 1.5f)
    {
        if (radius <= 1 || color.a < 0.005f) return;
        Vector2 previous = center + Vector2.right * radius;
        for (int i = 1; i <= 48; i++)
        {
            float angle = i * (Mathf.PI / 24);
            Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * ratio) * radius;
            Beam(previous, next, width, width, color);
            previous = next;
        }
    }

    /// <summary>按星点贴图的长宽比和外部 UV 放置一颗星，不为单颗星创建对象或材质。</summary>
    private void AddStar(Vector2 p, float size, Color color)
    {
        Vector2 half = new Vector2(size, size * starAspect);
        Vector2 lo = p - half, hi = p + half;
        int i = vertices.Count;
        Add(lo, color, new Vector2(starUV.x, starUV.y));
        Add(new Vector2(lo.x, hi.y), color, new Vector2(starUV.x, starUV.w));
        Add(hi, color, new Vector2(starUV.z, starUV.w));
        Add(new Vector2(hi.x, lo.y), color, new Vector2(starUV.z, starUV.y));
        indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
        indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
    }

    /// <summary>进阶完成使用贴图，选材和投料保留原有四角星。</summary>
    internal void Star(Vector2 p, float size, Color color)
    {
        if (size < 0.5f || color.a < 0.005f) return;
        if (starLayer != null)
        {
            starLayer.AddStar(p, size, color);
            return;
        }
        Vector2 x = Vector2.right * size;
        Vector2 y = Vector2.up * size * 1.4f;
        Beam(p, p + x, size * 0.3f, 0, color);
        Beam(p, p - x, size * 0.3f, 0, color);
        Beam(p, p + y, size * 0.25f, 0, color);
        Beam(p, p - y, size * 0.25f, 0, color);
    }

    /// <summary>水花使用抛物线，星屑向外减速。相位取序号，不消耗游戏随机数。</summary>
    internal void Burst(Vector2 p, float progress, float radius, Color color, bool water = false, Image impact = null)
    {
        bool active = progress >= 0 && progress < 1;
        if (impact != null) impact.enabled = active;
        if (!active) return;
        float f = 1 - progress;
        if (impact != null)
        {
            impact.rectTransform.localScale = Vector3.one * (1 - f * f);
            impact.color = Alpha(color, f);
        }
        else
        {
            Ring(p, radius * (1 - f * f), Alpha(color, f), 0.2f, 2 * f);
        }
        Glow(p, radius * 0.82f, radius * 0.52f, Alpha(color, f * f * 0.6f));
        for (int i = 0; i < 22; i++)
        {
            float angle = i * 2.4f;
            float speed = 0.74f + 0.26f * Mathf.Sin(i * 19);
            Vector2 offset = water
                ? new Vector2(Mathf.Cos(angle) * progress, 3.5f * progress * f)
                : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (1 - f * f);
            Vector2 at = p + offset * (radius * speed);
            Star(at, (4 + i % 5) * f, i % 3 == 0 ? Color.white : color);
        }
    }
    #endregion
}
