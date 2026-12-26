using System;
using DG.Tweening;
using Spine.Unity;
using UnityEngine;

/// <summary>单颗蛋的表现。只读取已提交的结果，模型、碎片和补间在换批时统一清理。</summary>
internal sealed class GashaponEggView : IDisposable
{
    public const float LandingTime = 0.54f;
    public const float ReadyTime = LandingTime + 0.11f;
    public const float FullWindup = 1.03f;
    public const float QuickWindup = 0.24f;
    private const float NormalWindup = 0.31f;
    private readonly Transform root;
    private readonly Transform egg;
    private readonly SkeletonAnimation actor;
    private readonly Vector3 originalScale;
    private readonly MeshRenderer body;
    private readonly Material originalMaterial;
    private readonly Material appearance;
    private readonly Color spotColor;
    private readonly GashaponLight light;
    private GashaponShell shell;
    private readonly float yaw;
    private static readonly Color32[] Spots =
    {
        new(79, 201, 176, 255), new(177, 97, 247, 255), new(242, 111, 132, 255),
        new(119, 173, 255, 255), new(250, 173, 72, 255)
    };

    #region 初始化和回收
    /// <summary>为本批次设置蛋壳外观。花纹与抽取结果无关，不消耗游戏随机数。</summary>
    public GashaponEggView(Transform root, Transform egg, SkeletonAnimation actor, int index)
    {
        this.root = root;
        this.egg = egg;
        this.actor = actor;
        originalScale = egg.localScale;
        body = egg.GetComponentInChildren<MeshRenderer>(true);
        originalMaterial = body.sharedMaterial;
        appearance = new Material(originalMaterial);
        spotColor = Spots[index % Spots.Length];
        // 基地采用白色平坦环境光。壳面和碎片共用较暗的底色，给直射光留余量，透光仍用原色。
        appearance.SetColor("_Color_1", new Color32(185, 186, 193, 255));
        appearance.SetColor("_Color_2", Color.Lerp(Color.black, spotColor, 0.82f));
        body.sharedMaterial = appearance;
        light = new GashaponLight(egg, spotColor);
        yaw = index * 137.5f - 42;
    }

    /// <summary>中断本颗蛋的表现，归还池中模型的初始变换和材质。</summary>
    public void Dispose()
    {
        DOTween.Kill(this);
        DOTween.Kill(light);
        shell?.Dispose();
        light.Dispose();
        if (body) body.sharedMaterial = originalMaterial;
        if (appearance) UnityEngine.Object.Destroy(appearance);
        if (!root) return;
        root.localScale = Vector3.one;
        egg.localScale = originalScale;
        egg.localPosition = Vector3.zero;
        egg.localRotation = Quaternion.identity;
        egg.gameObject.SetActive(false);
        actor.gameObject.SetActive(false);
    }
    #endregion

    #region 吐蛋
    /// <summary>单次抛物线由塔心飞向原来的落点。</summary>
    private static Vector3 Position(Vector3 start, Vector3 end, float time)
    {
        float u = Mathf.Clamp01(time / LandingTime);
        return Vector3.Lerp(start, end, 1 - Mathf.Pow(1 - u, 1.31f)) + Vector3.up * (4 * u * (1 - u));
    }

    /// <summary>按落地时刻驱动回弹和落地音。根节点保持直立供原镜头跟随。</summary>
    public void Spit(Vector3 origin, float offset, int soundIndex, Action onReady)
    {
        var start = origin + new Vector3(0, 0.62f, -0.68f);
        var end = origin + new Vector3(offset, 0, -2);
        root.SetPositionAndRotation(start, Quaternion.identity);
        root.localScale = Vector3.zero;
        actor.gameObject.SetActive(false);
        // 飞过塔口时在折射之后绘制，防止折射采到蛋壳产生白色重影。
        appearance.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 1;
        egg.gameObject.SetActive(true);
        bool landed = false;
        GashaponSounds.Spit(soundIndex);
        DOVirtual.Float(0, ReadyTime, ReadyTime, t =>
        {
            float remaining = 1 - Mathf.Clamp01(t / LandingTime);
            float k = Mathf.Min(1, t / 0.43f) - 1;
            float impact = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.50f, 0.595f, t));
            float bounce = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.55f, ReadyTime, t));
            root.position = Position(start, end, t) + Vector3.up * (0.062f * bounce);
            root.localScale = new Vector3(1 + impact * 0.1f, 1 - impact * 0.22f, 1 + impact * 0.1f)
                * (1 + k * k * (2.15f * k + 1.15f));
            egg.localRotation = Quaternion.Euler(0, yaw + 135 * remaining * remaining, 36 * remaining * Mathf.Sign(offset));
            if (!landed && t >= LandingTime)
            {
                landed = true;
                appearance.renderQueue = originalMaterial.renderQueue;
                GashaponSounds.Land(soundIndex);
            }
            var center = landed ? end : root.position + Vector3.up * 0.19f;
            light.Flight(center, Position(start, end, t - 0.11f) + Vector3.up * 0.19f, t, LandingTime);
        }).SetEase(Ease.Linear).SetTarget(this).SetLink(root.gameObject)
          .OnComplete(() =>
          {
              root.position = end;
              root.localScale = Vector3.one;
              onReady?.Invoke();
              //立即点「全部显示」时，排在后面的蛋在等待破壳期间仍要播完落地光环。
              DOVirtual.Float(ReadyTime, LandingTime + 0.26f, 0.15f,
                  t => light.Flight(end, end, t, LandingTime)).SetEase(Ease.Linear).SetTarget(light).SetLink(root.gameObject);
          });
    }

    /// <summary>聚焦后连续轻摇壳体，镜头锚点和待出场魔物保持不动。</summary>
    public void Focus()
    {
        DOVirtual.Float(0, 2 * Mathf.PI, 1.7f, t =>
        {
            egg.localRotation = Quaternion.Euler(0, yaw + 5 * Mathf.Sin(t),
                5.5f * Mathf.Sin(t * 2) + 2.8f * Mathf.Sin(t * 5));
        }).SetEase(Ease.Linear).SetLoops(-1).SetTarget(this).SetLink(root.gameObject);
    }
    #endregion

    #region 破壳
    /// <summary>与详情扫光共用整条满值判定，仅看本只魔物随机获得的稀有度 BUFF。</summary>
    internal static bool HasFullRoll(CreatureBean creature)
    {
        if (creature?.dicRarityBuff == null) return false;
        foreach (var buff in creature.dicRarityBuff.Values)
            if (buff != null && buff.GetMaxRollFlags().isFullRoll)
                return true;
        return false;
    }

    /// <summary>对每段裂响单独做平滑扩展。</summary>
    private static float Step(float t, float start, float end)
    {
        return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
    }

    /// <summary>普通蛋快速开裂。满值蛋分三段蓄力，最后约 0.16 秒收声、定格后爆开。</summary>
    public void Break(GashaponItemBean item, bool full, int quickIndex, float delay, Action onBurst)
    {
        bool quick = quickIndex >= 0;
        float duration = full ? FullWindup : quick ? QuickWindup : NormalWindup;
        DOTween.Kill(this);
        egg.localRotation = Quaternion.Euler(0, yaw, 0);
        int stage = 0;
        DOVirtual.Float(0, duration, duration, t =>
        {
            if (shell == null)
            {
                DOTween.Kill(light);
                shell = new GashaponShell(egg, full, spotColor);
                if (!quick || full) GashaponSounds.Crack(0, full);
            }
            float hold = 0;
            float progress;
            if (full)
            {
                if (stage == 0 && t >= 0.34f) { GashaponSounds.Crack(1, true); stage++; }
                if (stage == 1 && t >= 0.61f) { GashaponSounds.Crack(2, true); stage++; }
                progress = 0.26f * Step(t, 0, 0.12f) + 0.36f * Step(t, 0.34f, 0.46f) + 0.38f * Step(t, 0.61f, 0.74f);
                hold = Step(t, 0.87f, 0.94f);
            }
            else
            {
                float u = t / duration;
                progress = 0.38f * Step(u, 0, 0.35f) + 0.62f * Step(u, 0.38f, 0.95f);
            }
            float scale = 1 + progress * (full ? 0.29f : 0.1f) - 0.085f * hold;
            float lift = full ? 0.166f * progress - 0.072f * hold : 0;
            egg.localPosition = Vector3.up * lift;
            egg.localRotation = Quaternion.Euler(0, yaw, Mathf.Sin(t * 75) * progress * 5 * (1 - hold));
            egg.localScale = originalScale * scale;
            shell.SetCrack(progress);
            light.Crack(body.bounds.center, t, progress, full, hold, !quick);
        }).SetEase(Ease.Linear).SetDelay(delay).SetTarget(this).SetLink(root.gameObject)
          .OnComplete(() =>
          {
              item.isBreak = true;
              var center = body.bounds.center;
              shell.Burst(actor.transform);
              egg.gameObject.SetActive(false);
              if (quick && !full) GashaponSounds.QuickBurst(quickIndex);
              else GashaponSounds.Burst(full);
              float durationLight = full ? 0.78f : 0.48f;
              light.Burst(center, 0, full);
              DOVirtual.Float(0, durationLight, durationLight, age => light.Burst(center, age, full))
                  .SetEase(Ease.Linear).SetTarget(this).SetLink(root.gameObject);
              // 碎片落地和淡出独立于闪光寿命，不延后翻牌与下一颗的操作时机。
              DOVirtual.Float(0, GashaponShell.Lifetime, GashaponShell.Lifetime, shell.Fly)
                  .SetEase(Ease.Linear).SetTarget(this).SetLink(root.gameObject);
              ShowCreature(item.creatureData);
              onBurst?.Invoke();
          });
    }

    /// <summary>使用已预加载的原魔物皮肤、体型及待机动画。</summary>
    private void ShowCreature(CreatureBean creature)
    {
        actor.gameObject.SetActive(true);
        actor.transform.localScale = Vector3.zero;
        CreatureHandler.Instance.SetCreatureData(actor, creature);
        SpineHandler.Instance.PlayAnim(actor, SpineAnimationStateEnum.Idle, creature, true);
        actor.transform.DOScale(Vector3.one * creature.creatureModel.size_spine, 0.2f)
            .SetEase(Ease.OutBack, 1.25f).SetTarget(this).SetLink(root.gameObject);
    }
    #endregion
}
