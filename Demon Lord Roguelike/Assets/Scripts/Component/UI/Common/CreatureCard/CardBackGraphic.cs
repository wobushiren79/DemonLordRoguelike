using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 魔眼卡背。边框和菱形使用 UI 网格，中央魔眼复用 UI 图集的像素图标。
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CardBackGraphic : MaskableGraphic, ILayoutIgnorer
{
    #region 卡背布局
    private const float Width = 146f;
    private const float Height = 220f;
    private const float EyeSize = 75f;
    private static readonly Color32 Background = new Color32(23, 20, 34, 255);
    private static readonly Color32 LineColor = new Color32(83, 66, 99, 255);

    /// <summary>卡背作为覆盖层，不占用列表或布局组的格子。</summary>
    public bool ignoreLayout => true;

    /// <summary>创建铺满父节点的静态卡背，调用方可直接控制返回对象的显隐和尺寸。</summary>
    public static CardBackGraphic Create(RectTransform parent)
    {
        var root = new GameObject("CardBack", typeof(RectTransform), typeof(CardBackGraphic));
        root.layer = parent.gameObject.layer;
        var back = root.GetComponent<CardBackGraphic>();
        back.raycastTarget = false;
        RectTransform rect = back.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;

        var eye = new GameObject("DemonEye", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        eye.gameObject.layer = root.layer;
        eye.raycastTarget = false;
        eye.rectTransform.SetParent(rect, false);
        var halfSize = new Vector2(EyeSize / Width, EyeSize / Height) * 0.5f;
        eye.rectTransform.anchorMin = Vector2.one * 0.5f - halfSize;
        eye.rectTransform.anchorMax = Vector2.one * 0.5f + halfSize;
        eye.rectTransform.sizeDelta = Vector2.zero;
        eye.rectTransform.anchoredPosition = Vector2.zero;
#if UNITY_EDITOR
        if (!Application.isPlaying)
            eye.sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/LoadResources/Textures/UI/ui_demon_eye.png");
        else
#endif
            IconHandler.Instance.SetUIIcon("ui_demon_eye", eye);
        return back;
    }
    #endregion

    #region 卡背绘制
    /// <summary>将设计尺寸映射到当前卡片，尺寸变化时由 uGUI 重建网格。</summary>
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        Vector2 scale = new Vector2(rect.width / Width, rect.height / Height);
        AddBorder(mesh, rect, scale, 0f, 3f, new Color32(13, 12, 20, 255));
        AddBorder(mesh, rect, scale, 3f, 5f, new Color32(82, 74, 95, 255));
        AddBorder(mesh, rect, scale, 5f, 10f, new Color32(33, 27, 45, 255));
        AddBorder(mesh, rect, scale, 10f, 12f, new Color32(54, 43, 68, 255));
        AddRectangle(mesh, rect.min + scale * 12f, rect.max - scale * 12f, Background);
        AddDiamond(mesh, rect.center, scale, 56f);
        AddDiamond(mesh, rect.center, scale, 39f);
    }

    /// <summary>四条边互不重叠，避免淡入时叠色。</summary>
    private static void AddBorder(VertexHelper mesh, Rect rect, Vector2 scale, float outer, float inner, Color32 tint)
    {
        Vector2 min = rect.min + scale * outer;
        Vector2 max = rect.max - scale * outer;
        Vector2 insideMin = rect.min + scale * inner;
        Vector2 insideMax = rect.max - scale * inner;
        AddRectangle(mesh, min, new Vector2(insideMin.x, max.y), tint);
        AddRectangle(mesh, new Vector2(insideMax.x, min.y), max, tint);
        AddRectangle(mesh, new Vector2(insideMin.x, min.y), new Vector2(insideMax.x, insideMin.y), tint);
        AddRectangle(mesh, new Vector2(insideMin.x, insideMax.y), new Vector2(insideMax.x, max.y), tint);
    }

    /// <summary>根据左下角和右上角绘制矩形。</summary>
    private static void AddRectangle(VertexHelper mesh, Vector2 min, Vector2 max, Color32 tint)
    {
        AddQuad(mesh, min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y), tint);
    }

    /// <summary>内外两条边各垂直偏移一个设计像素，保持两像素线宽和尖角。</summary>
    private static void AddDiamond(VertexHelper mesh, Vector2 center, Vector2 scale, float radius)
    {
        float height = Mathf.Round(radius * 1.55f);
        float length = Mathf.Sqrt(radius * radius + height * height);
        Vector2 x = Vector2.right * scale.x;
        Vector2 y = Vector2.up * scale.y;
        Vector2 outerX = x * (radius + length / height);
        Vector2 outerY = y * (height + length / radius);
        Vector2 innerX = x * (radius - length / height);
        Vector2 innerY = y * (height - length / radius);
        AddQuad(mesh, center - outerX, center + outerY, center + innerY, center - innerX, LineColor);
        AddQuad(mesh, center + outerY, center + outerX, center + innerX, center + innerY, LineColor);
        AddQuad(mesh, center + outerX, center - outerY, center - innerY, center + innerX, LineColor);
        AddQuad(mesh, center - outerY, center - outerX, center - innerX, center - innerY, LineColor);
    }

    /// <summary>按顺时针顺序添加一个纯色四边形。</summary>
    private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
    {
        int start = mesh.currentVertCount;
        mesh.AddVert(a, tint, Vector2.zero);
        mesh.AddVert(b, tint, Vector2.zero);
        mesh.AddVert(c, tint, Vector2.zero);
        mesh.AddVert(d, tint, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
    #endregion
}
