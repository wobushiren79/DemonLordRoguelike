using DG.Tweening;
using System;
using UnityEngine;

/// <summary>
/// 通用 UI 翻牌演出。卡背跟随正面所在的格子，卡牌数据、音效和后续交互由调用方负责。
/// </summary>
public sealed class CardFlipAnimation
{
    #region 演出状态
    public const float RevealTime = 0.26f;
    public const float Duration = 0.38f;
    private const float FlipStart = 0.08f;
    private const float EdgeTime = (FlipStart + RevealTime) * 0.5f;

    private readonly RectTransform front;
    private readonly RectTransform back;
    private readonly CanvasGroup backGroup;
    private readonly float originalAlpha;
    private readonly Vector3 originalScale;
    private readonly Quaternion originalRotation;
    private Vector3 originalPosition;
    private bool showingFront;
    private bool restored;

    /// <summary>隐藏正面并创建临时卡背，沿用正面的锚点和轴心，不调整原有布局。</summary>
    private CardFlipAnimation(RectTransform front)
    {
        this.front = front;
        originalScale = front.localScale;
        originalRotation = front.localRotation;
        originalAlpha = front.TryGetComponent(out CanvasGroup group) ? group.alpha : 1f;

        back = CardBackGraphic.Create((RectTransform)front.parent).rectTransform;
        back.SetSiblingIndex(front.GetSiblingIndex() + 1);
        back.anchorMin = front.anchorMin;
        back.anchorMax = front.anchorMax;
        back.pivot = front.pivot;
        back.sizeDelta = front.sizeDelta;
        back.localRotation = front.localRotation;
        backGroup = back.gameObject.AddComponent<CanvasGroup>();
        backGroup.alpha = 0f;
        front.localScale = Vector3.zero;
    }
    #endregion

    #region 播放与回收
    /// <summary>
    /// 从卡背翻到已填好数据的正面。等待期间隐藏，延迟后 0.26 秒触发揭面，0.38 秒落位。
    /// 返回的独立序列可直接 Kill，也可通过 front.DOKill() 取消。
    /// </summary>
    public static Sequence Play(RectTransform front, float delay, Action onReveal)
    {
        if (front == null || !(front.parent is RectTransform))
            return null;

        DOTween.Kill(front, typeof(CardFlipAnimation));
        var flip = new CardFlipAnimation(front);
        float start = Mathf.Max(0f, delay);
        var sequence = DOTween.Sequence()
            .SetAutoKill(true)
            .SetTarget(front)
            .SetId(typeof(CardFlipAnimation))
            .SetLink(front.gameObject, LinkBehaviour.KillOnDisable)
            .AppendInterval(start)
            .Append(DOVirtual.Float(0f, Duration, Duration, flip.Sample).SetEase(Ease.Linear))
            .OnKill(flip.Restore);
        if (onReveal != null)
            sequence.InsertCallback(start + RevealTime, () => onReveal());
        return sequence.AppendCallback(flip.Restore);
    }

    /// <summary>正常落位和中断共用还原逻辑，等待阶段中断时保留布局组更新过的位置。</summary>
    private void Restore()
    {
        if (restored)
            return;
        restored = true;
        if (back != null)
        {
            back.gameObject.SetActive(false);
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(back.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(back.gameObject);
        }
        if (front != null)
        {
            if (showingFront)
                front.anchoredPosition3D = originalPosition;
            front.localScale = originalScale;
            front.localRotation = originalRotation;
        }
    }
    #endregion

    #region 翻牌轨迹
    /// <summary>先平举卡背，侧立时切面，展开到正面后轻弹落位。</summary>
    private void Sample(float time)
    {
        if (restored || front == null || back == null)
            return;

        if (!showingFront && time >= EdgeTime)
        {
            //错开出牌时，布局可能在等待期间重新排过，切面时才读取实际落点。
            originalPosition = front.anchoredPosition3D;
            showingFront = true;
            back.gameObject.SetActive(false);
        }
        if (!showingFront)
            backGroup.alpha = originalAlpha * Mathf.Clamp01(time / FlipStart);

        float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FlipStart, RevealTime, time));
        float width = Mathf.Max(0.025f, Mathf.Abs(Mathf.Cos(turn * Mathf.PI)));
        float rise = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.04f, 0.30f, time));
        float bounce = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.30f, Duration, time));
        float enter = 1f - Mathf.SmoothStep(0f, 1f, time / FlipStart);
        float scale = 1f - enter * 0.1f + rise * 0.18f + bounce * 0.04f;
        float lift = (-enter * 0.1f + rise * 0.08f - bounce * 0.014f) * front.rect.height * originalScale.y;

        RectTransform face = showingFront ? front : back;
        Vector3 origin = showingFront ? originalPosition : front.anchoredPosition3D;
        face.anchoredPosition3D = origin + Vector3.up * lift;
        face.localScale = new Vector3(originalScale.x * width * scale, originalScale.y * scale, originalScale.z);
        face.localRotation = originalRotation * Quaternion.Euler(0, 0, -6f * rise);
    }
    #endregion
}
