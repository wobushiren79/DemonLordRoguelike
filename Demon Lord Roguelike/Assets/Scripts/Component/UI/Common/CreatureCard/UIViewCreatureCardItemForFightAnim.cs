using DG.Tweening;
using System;
using UnityEngine;

// 战斗手牌的发牌动画，卡面悬停效果由内层 UIHoverCardView 处理。
public partial class UIViewCreatureCardItemForFight
{
    [Header("卡片创建动画延迟时间")]
    public float animCardCreateDelayTime = 0.05f;
    [Header("卡片创建动画时间")]
    public float animCardCreateTimeType2 = 0.4f;
    [Header("卡片创建动画缓动函数")]
    public Ease animCardCreateEase = Ease.OutBack;

    private Tween animForCreate;

    #region 发牌动画
    /// <summary>
    /// 新战斗销毁旧卡时取消尚未落位的发牌序列，避免旧卡补发引导事件。
    /// </summary>
    public override void OnDestroy()
    {
        // 发牌和手牌重排都以本卡 RectTransform 为 Tween 目标。
        rectTransform.DOKill();
        base.OnDestroy();
    }

    /// <summary>
    /// 从下方弹入，落位时应用发牌期间可能变化的手牌布局，再通知战斗界面。
    /// </summary>
    /// <param name="index">卡片序号，用于错开延迟</param>
    /// <param name="actionForComplete">最后一张卡片落位后通知整组发牌完成</param>
    public void AnimForCreateShow(int index, Action actionForComplete = null)
    {
        if (IsPlayingCreateAnim())
            animForCreate.Kill();

        rectTransform.anchoredPosition = cardData.originalCardPos;
        animForCreate = AnimForCardShow(rectTransform.localPosition, index, animCardCreateDelayTime,
            animCardCreateTimeType2, animCardCreateEase, () =>
            {
                animForCreate = null;
                rectTransform.anchoredPosition = cardData.originalCardPos;
                actionForComplete?.Invoke();
            });
    }

    /// <summary>
    /// 判断是否仍在发牌，包含错开延迟与暂停阶段。期间布局只更新目标坐标。
    /// </summary>
    public bool IsPlayingCreateAnim()
    {
        return animForCreate != null && animForCreate.IsActive();
    }

    /// <summary>
    /// 战斗界面关闭时挂起发牌，避免界面隐藏期间触发引导。
    /// </summary>
    public void PauseAnimForCreate()
    {
        if (IsPlayingCreateAnim())
            animForCreate.Pause();
    }

    /// <summary>
    /// 返回同一场战斗时继续播放被挂起的发牌动画。
    /// </summary>
    public void ResumeAnimForCreate()
    {
        if (IsPlayingCreateAnim() && !animForCreate.IsPlaying())
            animForCreate.Play();
    }
    #endregion
}
