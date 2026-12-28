using System;
using System.Collections.Generic;
using Spine.Unity;
using UnityEngine;
using static VatAscendGraphic;
using Object = UnityEngine.Object;

/// <summary>一次进阶选材、注水或出舱的表现。仅持有临时图形和场景节点，不修改背包、进度或存档。</summary>
internal sealed class VatAscendAnimation : IDisposable
{
    #region 状态与资源
    private const float FlyTime = 0.44f;
    private const float DiveTime = 0.58f;
    private const float Launch = 0.56f;
    private const float Landing = Launch + 0.72f;
    private static readonly Color Gold = new Color32(255, 209, 82, 255);
    private static readonly Color Aqua = new Color32(90, 221, 255, 255);
    private readonly UICreatureVat owner;
    private readonly VatAscendGraphic fx;
    private CameraVatCloseUp closeUp;
    private VatAscendVictory victory;
    private MeshRenderer landingRenderer;
    private int originalOrder;
    private Vector3 landingPosition, landingScale, focus, landingFloor;
    private float displayHeight;
    private readonly Transform vat;
    private readonly Transform hero;
    private readonly Vector3 feet;
    private readonly Vector3 originalScale;
    private readonly List<Offering> offerings = new List<Offering>(10);
    private readonly List<Offering> returning = new List<Offering>();
    private readonly Animator lid;
    private readonly Transform water;
    private readonly Material liquid;
    private readonly SkeletonAnimation actor;
    private float[] vertexBuffer;
    private float spacing, seal, duration;
    private float startTime;
    private int stage;
    private VatAscendPalette colors;
    private Color waterColor;
    private CreatureBean recipient;
    private bool filling;

    /// <summary>只引用当前舱，角色动画只移动父物体，保留子骨架的体型和幻化偏移。</summary>
    internal VatAscendAnimation(UICreatureVat owner, Transform target)
    {
        this.owner = owner;
        vat = target;
        hero = vat.Find("CreatureObj");
        feet = hero.localPosition;
        originalScale = hero.localScale;
        actor = hero.GetComponentInChildren<SkeletonAnimation>(true);
        lid = vat.GetComponent<Animator>();
        water = vat.Find("Water/Water");
        liquid = water.GetComponent<MeshRenderer>().material;
        fx = VatAscendGraphic.Create(owner.transform);
    }

    /// <summary>中断和自然结束共用复位路径，场景卸载时不再访问已销毁的物体。</summary>
    public void Dispose()
    {
        if (closeUp != null) closeUp.FrameSubject(Vector3.zero, 0, 0);
        if (landingRenderer != null) landingRenderer.sortingOrder = originalOrder;
        victory?.Dispose();
        if (hero != null)
        {
            hero.localPosition = feet;
            hero.localScale = originalScale;
        }
        if (fx != null)
        {
            fx.gameObject.SetActive(false);
            Object.Destroy(fx.gameObject);
        }
    }

    /// <summary>限定区间的平滑插值。</summary>
    private static float Ease(float t, float from, float to)
    {
        return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));
    }

    /// <summary>舱内及其周边相对世界坐标在游戏画布上的位置。</summary>
    private Vector2 Point(float x, float y, float z = 0f)
    {
        return fx.Project(vat.position + new Vector3(x, y, z));
    }
    #endregion

    #region 添加与撤回
    private sealed class Offering
    {
        public RectTransform root;
        public Vector2 source, position, target;
        public float timestamp, scale, size, startSize;
        public bool arrived, dropped;
    }

    /// <summary>复制卡片骨架，保留皮肤与幻化，移出列表的裁切区，不依赖后续被滚动复用的格子。</summary>
    internal void Select(UIViewCreatureCardItem card)
    {
        var root = new GameObject("VatOffering", typeof(RectTransform)).GetComponent<RectTransform>();
        root.gameObject.layer = fx.gameObject.layer;
        root.SetParent(fx.rectTransform, false);
        var data = card.cardData.creatureData;
        var icon = Object.Instantiate(card.ui_Icon, root, false);
        icon.raycastTarget = false;
        icon.maskable = false;
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        icon.gameObject.SetActive(true);
        GameUIUtil.SetCreatureUIForSimple(icon, data);
        var p = (Vector2)fx.rectTransform.InverseTransformPoint(card.rectTransform.TransformPoint(card.rectTransform.rect.center));
        float size = GameUIUtil.cardContentHeightForS;
        if (icon.Skeleton != null && icon.Animation != null)
        {
            // 点击发生在主线程，首次计算轮廓时也要提交网格索引，避免副本只有顶点却无法绘制。
            icon.UpdateMesh();
            icon.Skeleton.GetBounds(out float x, out float y, out float width, out float height, ref vertexBuffer, null);
            if (width > 0 && height > 0 && icon.MeshScale > 0 && width < 10000 && height < 10000)
            {
                // 按实际轮廓对齐中心，避免高个子卡片的脚底偏移把圆环挤开。
                float factor = icon.MeshScale * icon.transform.localScale.y;
                size = Mathf.Max(width, height) * factor;
                icon.rectTransform.anchoredPosition = -new Vector2(x + width * 0.5f, y + height * 0.5f) * factor;
            }
            SpineHandler.Instance.PlayAnim(icon, SpineAnimationStateEnum.Idle, data, true);
        }
        root.anchoredPosition = p;
        root.localScale = Vector3.zero;
        VatAscendSound.Select(offerings.Count);
        offerings.Add(new Offering
        {
            root = root, source = p, position = p, timestamp = Time.unscaledTime,
            scale = 1f / Mathf.Max(1, size)
        });
    }

    /// <summary>按原选择序号撤回，在途也从当前点回到点击的卡片。</summary>
    internal void Deselect(int index, RectTransform card)
    {
        if (index < 0 || index >= offerings.Count) return;
        var item = offerings[index];
        offerings.RemoveAt(index);
        item.source = item.position;
        item.target = fx.rectTransform.InverseTransformPoint(card.TransformPoint(card.rect.center));
        item.timestamp = Time.unscaledTime;
        item.startSize = item.size;
        returning.Add(item);
        VatAscendSound.Deselect();
    }

    /// <summary>飞行与投料时共用的金色弧形尾迹。</summary>
    private void Fly(Offering item, Vector2 from, Vector2 to, float progress, float arc, float size)
    {
        Vector2 last = from;
        for (int i = 0; i <= 12; i++)
        {
            float f = i / 12f;
            float t = Mathf.Max(0, progress - (1 - f) * 0.31f);
            Vector2 p = Vector2.Lerp(from, to, Ease(t, 0, 1)) + Vector2.up * (4 * t * (1 - t) * arc);
            if (i > 0)
            {
                fx.Beam(last, p, 4 * f, 5 * f, Alpha(Gold, f * 0.82f));
                fx.Beam(last, p, 1.5f * f, 1.5f * f, Alpha(Color.white, f));
                if (i % 4 == 0) fx.Star(p + Vector2.up * (8 * Mathf.Sin(i + progress * 20)), 5 * f, Gold);
            }
            last = p;
        }
        Place(item, last, size, Mathf.Sin(progress * Mathf.PI) * Mathf.Sign(to.x - from.x) * 15);
    }

    /// <summary>设置副本尺寸和位置，保持原卡与实际魔物不受影响。</summary>
    private static void Place(Offering item, Vector2 position, float size, float tilt = 0)
    {
        item.position = position;
        item.size = size;
        item.root.anchoredPosition = position;
        item.root.localScale = Vector3.one * (size * item.scale);
        item.root.localRotation = Quaternion.Euler(0, 0, tilt);
    }

    /// <summary>左右交替排布，按数量收紧间距，给上方的预览卡和词条留空。</summary>
    private void Hover(Offering item, int index, float now)
    {
        int rows = (offerings.Count + 1) / 2;
        float slot = Mathf.Min(158, fx.rectTransform.rect.height * 0.5f / rows);
        float size = slot * 0.76f;
        float side = index % 2 == 0 ? -1 : 1;
        Vector2 anchor = Point(side * (0.87f + 0.08f * (index / 2 % 2)), 0.76f);
        float dy = ((rows - 1) * 0.5f - index / 2) * slot;
        anchor.y += dy + 6 * Mathf.Sin(4.5f * now + index * 1.7f);
        float age = now - item.timestamp;
        if (age < FlyTime)
        {
            float arc = Mathf.Clamp(fx.rectTransform.rect.yMax - Mathf.Max(anchor.y, item.source.y) - size * 0.6f, 0, 170);
            Fly(item, item.source, anchor, age / FlyTime, arc, size * (0.74f + 0.3f * Ease(age, 0, FlyTime)));
            return;
        }
        if (!item.arrived)
        {
            VatAscendSound.Arrive(index);
            item.arrived = true;
        }
        float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18);
        Vector2 p = Vector2.Lerp(item.position, anchor, k);
        float pulse = 1 - Ease(age, FlyTime, FlyTime + 0.21f);
        float actualSize = Mathf.Lerp(item.size, size, k);
        Place(item, p, actualSize);
        DrawPedestal(p, actualSize, pulse, index, now);
    }

    /// <summary>保持待投入魔物脚下的悬浮光，直到该只真正开始俯冲。</summary>
    private void DrawPedestal(Vector2 p, float size, float pulse, int index, float now)
    {
        Vector2 basePoint = p - Vector2.up * size * 0.55f;
        fx.Glow(basePoint, size, size * 0.3f, Alpha(Gold, 0.35f));
        fx.Ring(basePoint, size * (0.51f + 0.13f * pulse), Gold);
        fx.Ring(basePoint, size * 0.40f, Alpha(Color.white, 0.78f), 0.18f, 0.9f);
        for (int i = 0; i < 5; i++)
        {
            float f = Mathf.Repeat(now + i * 0.2f + index * 0.3f, 1);
            fx.Star(basePoint + new Vector2(Mathf.Cos(i * 4 + now) * 0.5f, f) * size, 5 * Mathf.Sin(f * Mathf.PI), Gold);
        }
    }

    /// <summary>撤回与重排并行，不打断下一次选择。</summary>
    private void DrawSelection(float now)
    {
        for (int i = 0; i < offerings.Count; i++) Hover(offerings[i], i, now);
        for (int i = returning.Count - 1; i >= 0; i--)
        {
            var item = returning[i];
            float t = (now - item.timestamp) / 0.26f;
            if (t < 1) Fly(item, item.source, item.target, t, 86, (1 - t * t) * item.startSize);
            else
            {
                Object.Destroy(item.root.gameObject);
                returning.RemoveAt(i);
            }
        }
    }
    #endregion

    #region 注水与合盖
    /// <summary>预留最后一次水花与关盖的间隔，单只不空等，满十只时仍分得清每声落水。</summary>
    internal void BeginFill(ScenePrefabForBase scene, int count)
    {
        filling = true;
        startTime = Time.unscaledTime;
        spacing = Mathf.Clamp(1.2f / Mathf.Max(1, count - 1), 0.13f, 0.28f);
        seal = 0.72f + spacing * (count - 1) + 0.36f;
        duration = seal + 0.36f;
        foreach (var item in returning) Object.Destroy(item.root.gameObject);
        returning.Clear();
        foreach (var item in offerings)
        {
            item.source = item.position;
            // 允许在选中当帧就确认，保持在途魔物当前的大小和位置。
            if (item.size <= 0) Place(item, item.position, 88);
            item.startSize = item.size;
        }
        scene.BuildingVatPrepareStart(vat);
        VatAscendSound.Fill(duration);
    }

    /// <summary>与水材质的局部高度使用相同曲线，落点跟随实际水位。</summary>
    private float Level(float time)
    {
        return Mathf.Lerp(-1, 1, Ease(time, 0, seal + 0.16f));
    }

    /// <summary>先拉起再收束成光，引导能量从舱口进入水面。</summary>
    private void DrawFill(float t)
    {
        liquid.SetFloat("_WaterLevel", Level(t));
        float pulse = 0;
        for (int i = 0; i < offerings.Count; i++)
        {
            var item = offerings[i];
            float hit = 0.72f + i * spacing;
            float age = t - hit;
            if (age < -DiveTime)
            {
                DrawPedestal(item.source, item.startSize, 0, i, startTime + t);
                continue;
            }
            float x = i % 2 == 0 ? -0.31f : 0.31f;
            Vector2 entry = fx.Project(water.TransformPoint(new Vector3(x, Level(hit), 0)));
            if (age < 0)
            {
                float k = 1 + age / DiveTime;
                float flash = Ease(k, 0.4f, 0.92f);
                float arc = Point(0, 1.62f).y - (item.source.y + entry.y) * 0.5f;
                Fly(item, item.source, entry, k, arc, (1 - flash) * item.startSize);
                fx.Glow(item.position, 68, 72, Alpha(Gold, flash * 0.65f));
                fx.Star(item.position, flash * 22, Gold);
                fx.Star(item.position, flash * 13, Color.white);
                continue;
            }
            if (!item.dropped)
            {
                item.dropped = true;
                item.root.gameObject.SetActive(false);
                VatAscendSound.Splash(i);
            }
            if (age >= 0.46f) continue;
            fx.Burst(entry, age / 0.46f, 105, Aqua, true);
            float f = Ease(age, 0, 0.28f);
            Vector2 spark = Vector2.Lerp(entry, Point(0, 0.6f), f);
            fx.Star(spark, (1 - f) * 16, Gold);
            pulse = Mathf.Max(pulse, Mathf.Sin(f * Mathf.PI));
        }
        hero.localPosition = feet + Vector3.up * (0.05f * pulse);
        hero.localScale = originalScale * (1 + pulse * 0.035f);
        if (t >= seal - 0.19f && stage == 0)
        {
            stage = 1;
            lid.SetInteger("State", 0);
        }
        if (t >= seal && stage == 1)
        {
            stage = 2;
            VatAscendSound.Seal();
        }
        if (t >= seal)
        {
            float k = Ease(t, seal, duration);
            fx.Ring(Point(0, 1.22f), 130 + 135 * k, Alpha(Aqua, 1 - k), 0.14f, 3);
        }
    }
    #endregion

    #region 完成进阶
    /// <summary>已结算的魔物留在舱中，先蓄力再破水，落地后让玩家看清本体。</summary>
    internal void BeginReveal(CreatureBean creature)
    {
        recipient = creature;
        startTime = Time.unscaledTime;
        duration = Landing + 2.16f;
        waterColor = liquid.GetColor("_Color");
        colors = new VatAscendPalette(RarityInfoCfg.GetItemData(creature.rarity));
        vat.Find("Progress").gameObject.SetActive(false);
        hero.gameObject.SetActive(true);
        PrepareCloseUp();
        VatAscendSound.Charge();
    }

    /// <summary>按待机轮廓确定落脚点和取景范围。展示尺寸独立于舱内尺寸，超大和超小骨架都留出边距。</summary>
    private void PrepareCloseUp()
    {
        VatCreatureFit.GetNaturalPose(hero, out Vector3 naturalScale, out Vector3 center, out Vector3 size);
        if (size.y <= 0 || size.x <= 0)
        {
            size = new Vector3(1, 1.5f, 0);
            center = Vector3.up * 0.75f;
        }
        float worldHeight = vat.TransformVector(Vector3.up * size.y).magnitude;
        float worldWidth = vat.TransformVector(Vector3.right * size.x).magnitude;
        float span = Mathf.Max(worldHeight, worldWidth * 0.64f, 0.01f);
        displayHeight = Mathf.Clamp(span, 0.56f, 0.79f);
        float ratio = displayHeight / span;
        landingFloor = vat.position + Vector3.back * 0.73f;
        focus = landingFloor + Vector3.up * (worldHeight * ratio * 0.5f);
        landingPosition = focus - vat.TransformVector(center) * ratio;
        landingScale = naturalScale * ratio;
        closeUp = CameraHandler.Instance.GetVatCloseUp(owner.vatCamera);
        victory = new VatAscendVictory(fx, recipient, colors, focus, displayHeight, vat);
    }

    /// <summary>将开盖、破水、落地及胜利提示分别对齐动作，每段只触发一次。</summary>
    private void DrawReveal(float t)
    {
        Vector2 center = Point(0, 0.64f);
        float charge = Ease(t, 0, Launch);
        // 即使某帧跨过起跳点，也先把水面锁到目标色再退水。
        if (stage < 2) liquid.SetColor("_Color", Color.Lerp(waterColor, Alpha(colors.main, 0.56f), charge));
        if (t < Launch)
        {
            hero.localScale = Vector3.Scale(originalScale, new Vector3(1 + 0.06f * charge, 1 - 0.16f * charge, 1));
            fx.Glow(center, 220, 289, Alpha(colors.main, charge * charge * 0.43f));
            for (int i = 0; i < 32; i++)
            {
                float a = i * 2.4f + charge;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p = center + dir * ((1 - charge) * (340 + i % 5 * 48));
                fx.Beam(p, p + dir * 64, 2.3f, 0, Alpha(colors.main, charge), 0);
                fx.Star(p, charge * 6, colors.light);
            }
        }
        if (stage == 0 && t >= Launch - 0.16f)
        {
            stage++;
            lid.SetInteger("State", 1);
        }
        if (t < Launch) return;
        if (stage == 1)
        {
            stage++;
            VatAscendSound.Release();
            if (actor != null && actor.skeleton != null)
            {
                SpineHandler.Instance.PlayAnim(actor, SpineAnimationStateEnum.Attack, recipient, false, 0.05f);
                SpineHandler.Instance.AddAnimation(actor, 0, SpineAnimationStateEnum.Idle, true, 0, recipient);
            }
        }
        float flight = Mathf.InverseLerp(Launch, Landing, t);
        float jump = 4 * flight * (1 - flight);
        liquid.SetFloat("_WaterLevel", 1 - 2 * Ease(t, Launch, Launch + 0.44f));
        fx.Burst(Point(0, 1.24f), (t - Launch) / 0.55f, 232, colors.main, true);
        // 先越过玻璃再往前落，底座在舱前 0.6，留足深度避免遮挡。
        float forward = Ease(flight, 0.30f, 0.97f);
        hero.position = Vector3.Lerp(vat.TransformPoint(feet), landingPosition, forward) + Vector3.up * (0.94f * jump);
        float grounded = t - Landing;
        float squash = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0, 0.15f, grounded));
        Vector3 bodyScale = Vector3.Lerp(originalScale, landingScale, forward);
        float scale = 1 - 0.17f * jump;
        hero.localScale = Vector3.Scale(bodyScale, new Vector3(scale + 0.08f * squash, scale - 0.13f * squash, 1));
        // 越过弧顶后才推近。特写停稳再淡出，收尾回到原机位。
        float zoom = Ease(grounded, -0.27f, 0.21f) * (1 - Ease(grounded, 1.68f, 2.15f));
        if (closeUp != null) closeUp.FrameSubject(focus, displayHeight, zoom);
        if (grounded < 0) return;
        if (stage == 2)
        {
            stage++;
            // 破水前保留玻璃的遮挡，落地后再让骨架盖住光环和落地粒子。
            if (actor != null && actor.TryGetComponent(out landingRenderer))
            {
                originalOrder = landingRenderer.sortingOrder;
                landingRenderer.sortingOrder = Mathf.Max(originalOrder, VatAscendVictory.ParticleOrder + 1);
            }
            VatAscendSound.Land();
            EffectHandler.Instance.ShowCreatureAscendCompleteEffect(landingFloor + new Vector3(0, 0.1f, 0.42f), colors.main);
        }
        if (stage == 3 && grounded >= 0.16f)
        {
            stage++;
            VatAscendSound.Win();
        }
        victory.Draw(grounded, 1 - Ease(grounded, 1.57f, 1.95f), landingFloor);
    }
    #endregion

    #region 时间轴
    /// <summary>每帧只推进当前阶段，返回 false 时由界面统一释放。</summary>
    internal bool Step()
    {
        if (vat == null || fx == null) return false;
        fx.BeginFrame();
        float now = Time.unscaledTime;
        if (!filling && recipient == null)
        {
            DrawSelection(now);
            return offerings.Count != 0 || returning.Count != 0;
        }
        float t = now - startTime;
        if (filling) DrawFill(t);
        else DrawReveal(t);
        return t < duration;
    }
    #endregion
}
