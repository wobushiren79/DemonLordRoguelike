using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static VatAscendGraphic;

/// <summary>落地后短暂显示的成功标题、进阶结果和角色背光。跟随进阶演出创建与释放。</summary>
internal sealed class VatAscendVictory : IDisposable
{
    #region 创建与回收

    // Effect_AscendComplete_1 的主粒子与 Ring 均为 100，光圈在其下，魔物在其上。
    internal const int ParticleOrder = 100;
    private readonly Camera sceneCamera;
    private readonly Vector3 focus;
    private readonly VatAscendPalette colors;
    private readonly VatAscendGraphic backdrop, ground;
    private readonly Image rays, glintStar, outerRing, innerRing, impact;
    private readonly VatAscendGraphic banner;
    private readonly CanvasGroup visibility;
    private readonly RectTransform screen;
    private readonly TextMeshProUGUI title;
    private readonly CanvasGroup result;
    private readonly Image[] wings;
    private readonly Vector2 titlePosition, resultPosition;
    private readonly Material headingMaterial;
    private readonly float titleHalfWidth;

    /// <summary>实例化结果预制体，沿用进阶演出的时间轴。世界背光与屏幕标题分开排序。</summary>
    internal VatAscendVictory(VatAscendGraphic fx, CreatureBean creature, VatAscendPalette colors,
        Vector3 focus, float height, Transform vat)
        : this(fx, colors, focus, height, vat, CameraHandler.Instance.manager.mainCamera,
            TextHandler.Instance.GetTextById(80013))
    {
        BindResult(creature);
    }

    /// <summary>按指定镜头和标题初始化两层视觉元素，与存档数据的绑定分离。</summary>
    private VatAscendVictory(VatAscendGraphic fx, VatAscendPalette colors, Vector3 focus,
        float height, Transform vat, Camera camera, string message)
    {
        this.colors = colors;
        this.focus = focus;
        screen = fx.rectTransform;
        var prefab = LoadResourcesUtil.SyncLoadData<GameObject>("UI/ChildView/CreatureVat/UIViewCreatureVatVictory");
        var face = Object.Instantiate(prefab, screen, false);
        banner = face.GetComponent<VatAscendGraphic>();
        visibility = face.GetComponent<CanvasGroup>();
        visibility.alpha = 0;
        title = face.transform.Find("Title").GetComponent<TextMeshProUGUI>();
        result = face.transform.Find("Result").GetComponent<CanvasGroup>();
        result.alpha = 0;
        titlePosition = title.rectTransform.anchoredPosition;
        resultPosition = ((RectTransform)result.transform).anchoredPosition;

        // 80013 的首句是本地化标题，后半句用结果栏表达。
        int split = message.IndexOfAny(new[] { '，', '、', ',', '!' });
        if (split > 0) message = message.Substring(0, split + (message[split] == '!' ? 1 : 0));
        wings = title.GetComponentsInChildren<Image>();
        headingMaterial = ApplyPalette(title, wings, colors);
        titleHalfWidth = FitLabel(title, message, 590) * 0.5f;

        sceneCamera = camera;
        glintStar = face.transform.Find("Glint").GetComponent<Image>();
        backdrop = face.transform.Find("Radiance").GetComponent<VatAscendGraphic>();
        rays = backdrop.transform.Find("Rays").GetComponent<Image>();
        ground = backdrop.transform.Find("Floor").GetComponent<VatAscendGraphic>();
        impact = ground.transform.Find("Impact").GetComponent<Image>();
        outerRing = ground.transform.Find("OuterRing").GetComponent<Image>();
        innerRing = ground.transform.Find("InnerRing").GetComponent<Image>();

        // 预制体中可一起编辑，播放时只将背光和地面移到魔物后方。
        var plane = backdrop.gameObject;
        plane.SetActive(false);
        plane.transform.SetParent(null, false);
        foreach (var child in plane.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = vat.gameObject.layer;
        var canvas = plane.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = sceneCamera;
        canvas.sortingOrder = ParticleOrder - 1;
        fx.UseStarSprite(glintStar.sprite);
        backdrop.UseStarSprite(glintStar.sprite);
        ground.transform.SetAsLastSibling();
        ground.UseStarSprite(glintStar.sprite);
        // 画布放在镜头与落点之间，避开地板的深度裁剪。透视下距离和尺寸同比缩放。
        plane.transform.localScale = Vector3.one * (height / 324f) * (sceneCamera.orthographic ? 1f : 0.5f);
        plane.transform.SetParent(vat, true);
    }

    /// <summary>在标题材质副本上调色，并为左右翼复用的白色遮罩设置主色和亮边。</summary>
    private static Material ApplyPalette(TextMeshProUGUI title, Image[] wings, VatAscendPalette colors)
    {
        var headingMaterial = new Material(title.fontSharedMaterial) { hideFlags = HideFlags.DontSave };
        headingMaterial.SetColor(ShaderUtilities.ID_OutlineColor, Color.Lerp(Color.black, colors.shade, 0.22f));
        headingMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.14f);
        headingMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.15f);
        headingMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.35f);
        headingMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, Color.black);
        title.fontSharedMaterial = headingMaterial;
        title.UpdateMeshPadding();
        title.enableVertexGradient = true;
        title.colorGradient = new VertexGradient(colors.light, colors.light, colors.main, colors.main);
        foreach (var wing in wings)
        {
            wing.color = colors.main;
            if (wing.TryGetComponent<Shadow>(out var highlight)) highlight.effectColor = colors.light;
        }
        return headingMaterial;
    }

    /// <summary>按存档和当前语言填写三栏，间距、背景和箭头均由预制体布局。</summary>
    private void BindResult(CreatureBean creature)
    {
        var name = result.transform.Find("Name").GetComponent<TextMeshProUGUI>();
        var before = result.transform.Find("Before").GetComponent<TextMeshProUGUI>();
        var after = result.transform.Find("After").GetComponent<TextMeshProUGUI>();
        var previous = RarityInfoCfg.GetItemData(creature.rarity - 1);
        var next = RarityInfoCfg.GetItemData(creature.rarity);
        FitLabel(name, creature.creatureName, 320);
        FitLabel(before, previous?.name_language ?? ((RarityEnum)(creature.rarity - 1)).ToString(), 160);
        FitLabel(after, next?.name_language ?? ((RarityEnum)creature.rarity).ToString(), 160);
        before.color = new VatAscendPalette(previous).light;
        after.color = Color.Lerp(colors.main, colors.light, 0.42f);
    }

    /// <summary>按像素网格对齐宽度，限制外语文案和自定义名字的最长显示范围。</summary>
    private static float FitLabel(TextMeshProUGUI label, string text, float maxWidth)
    {
        label.text = text;
        float width = Mathf.Min(maxWidth, Mathf.Ceil(label.preferredWidth / 8) * 8);
        label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        return width;
    }

    /// <summary>前景随演出层整体回收，单独释放场景背光和本次专用材质。</summary>
    public void Dispose()
    {
        if (backdrop != null)
        {
            backdrop.gameObject.SetActive(false);
            Object.Destroy(backdrop.gameObject);
        }
        if (headingMaterial != null) Object.Destroy(headingMaterial);
    }
    #endregion

    #region 成功动画
    /// <summary>从落点放射目标稀有度的光，弹出标题和结果。</summary>
    internal void Draw(float age, float fade, Vector3 landingFloor)
    {
        var cameraTransform = sceneCamera.transform;
        Vector3 toCamera = cameraTransform.position - focus;
        if (sceneCamera.orthographic) toCamera = Vector3.Project(toCamera, cameraTransform.forward);
        backdrop.rectTransform.SetPositionAndRotation(focus + toCamera * 0.5f, cameraTransform.rotation);
        if (!backdrop.gameObject.activeSelf) backdrop.gameObject.SetActive(true);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(backdrop.rectTransform,
            sceneCamera.WorldToScreenPoint(landingFloor), sceneCamera, out Vector2 floor);
        ground.rectTransform.anchoredPosition = floor;
        DrawRadiance(age, fade, floor);
        DrawFloor(age, fade);
        float enter = Smooth(age, 0.10f, 0.31f);
        if (enter <= 0) return;
        banner.BeginFrame();
        visibility.alpha = enter * fade;
        var design = banner.rectTransform.rect;
        float unit = Mathf.Min(screen.rect.width / design.width, screen.rect.height / design.height);
        banner.rectTransform.localScale = Vector3.one * unit;
        float bounce = Mathf.Sin(enter * Mathf.PI);
        float scale = 0.78f + 0.22f * enter + 0.25f * bounce;
        Vector2 center = titlePosition + Vector2.down * ((1 - enter) * 32);
        title.rectTransform.anchoredPosition = center;
        title.rectTransform.localScale = Vector3.one * scale;
        banner.Glow(center, titleHalfWidth + 115, 82, Alpha(colors.shade, 0.32f));
        foreach (var wing in wings)
        {
            if (wing.sprite == null) continue;
            float pixels = wing.sprite.rect.width;
            wing.fillAmount = Mathf.Round(pixels * enter) / pixels;
        }
        float sweep = Smooth(age, 0.34f, 1.02f);
        Vector2 glint = center + new Vector2((sweep * 2 - 1) * titleHalfWidth, 26 + 9 * Mathf.Sin(13 * age));
        float flash = Mathf.Sin(sweep * Mathf.PI);
        banner.Glow(glint, 46, 44, Alpha(colors.light, 0.63f * flash));
        glintStar.rectTransform.anchoredPosition = glint;
        glintStar.rectTransform.localScale = Vector3.one * flash;
        glintStar.color = colors.light;
        float slide = Smooth(age, 0.24f, 0.48f);
        result.alpha = slide;
        ((RectTransform)result.transform).anchoredPosition = resultPosition + Vector2.down * ((1 - slide) * 24);
    }

    /// <summary>放射光纹理由预制体指定，随落地展开、旋转，星点沿原有轨迹独立闪烁。</summary>
    private void DrawRadiance(float age, float fade, Vector2 floor)
    {
        backdrop.BeginFrame();
        ground.BeginFrame();
        float open = Smooth(age, 0, 0.34f);
        float alpha = open * fade;
        backdrop.Beam(Vector2.left * 1800, Vector2.right * 1800, 1050, 1050, Alpha(Color.black, 0.67f * alpha));
        backdrop.Glow(Vector2.zero, 536, 421, Alpha(colors.shade, alpha * 0.75f));
        backdrop.Glow(Vector2.zero, 359, 339, Alpha(colors.main, alpha));
        backdrop.Glow(Vector2.zero, 256, 242, Alpha(Color.Lerp(colors.main, colors.light, 0.35f), alpha));
        float rotation = age * 0.075f;
        rays.rectTransform.localRotation = Quaternion.Euler(0, 0, rotation * Mathf.Rad2Deg);
        rays.rectTransform.localScale = Vector3.one * open;
        rays.color = Alpha(colors.main, 0.53f * alpha);
        for (int i = 0; i < 36; i++)
        {
            float a = i * Mathf.PI / 18 + rotation;
            float distance = (335 + (i * 17 % 7) * 51) * open;
            Vector2 mote = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (distance * 0.77f) + Vector2.up * (age * 45);
            backdrop.Star(mote, 4 + 2 * Mathf.Sin(6 * age + i), Alpha(i % 2 == 0 ? colors.light : colors.main, alpha));
        }
        // 光芯在放射光和地面之间，仍以角色为中心。
        ground.Glow(-floor, 214, 235, Alpha(colors.light, alpha));
    }

    /// <summary>地面层整体跟随脚底。内外圈与落地冲击环复用同一张透明遮罩。</summary>
    private void DrawFloor(float age, float fade)
    {
        float grow = Smooth(age, 0, 0.32f);
        float light = fade * grow;
        const float unit = 720f / 1080f;
        Vector2 edge = Vector2.up * 8;
        Color shadow = Alpha(Color.black, 0.96f * light);
        ground.Beam(edge, edge + Vector2.up * 72, 1800, 1800, shadow, 0);
        ground.Beam(edge, edge + Vector2.down * 1050, 1800, 1800, shadow);
        ground.Burst(Vector2.zero, age / 0.56f, 402 * unit, colors.main, impact: impact);
        ground.Glow(Vector2.zero, 545 * unit, 117 * unit, Alpha(colors.shade, 0.54f * light));
        ground.Glow(Vector2.zero, 244 * unit, 23 * unit, Alpha(Color.black, 0.94f * light));
        outerRing.rectTransform.localScale = innerRing.rectTransform.localScale = Vector3.one * grow;
        outerRing.color = Alpha(colors.main, light * 0.9f);
        innerRing.color = Alpha(colors.light, light * 0.46f);
        // 环上亮点随预制体中两圈的尺寸和展开进度移动。
        var orbit = (outerRing.rectTransform.rect.size + innerRing.rectTransform.rect.size) * (0.25f * grow);
        for (int i = 0; i < 24; i++)
        {
            float angle = age * 0.52f + i * Mathf.PI / 12;
            Vector2 offset = new Vector2(Mathf.Cos(angle) * orbit.x * 0.987f, Mathf.Sin(angle) * orbit.y * 0.87f);
            ground.Star(offset, (5 + 3 * Mathf.Sin(angle * 5 + age)) * unit, Alpha(colors.light, light));
        }
    }

    /// <summary>限制时间范围并平滑过渡。</summary>
    private static float Smooth(float time, float start, float end)
    {
        return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, time));
    }
    #endregion
}
