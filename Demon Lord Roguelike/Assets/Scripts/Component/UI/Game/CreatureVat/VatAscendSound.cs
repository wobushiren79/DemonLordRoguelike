using UnityEngine;

/// <summary>培养舱演出音效，直接由动画节点触发，素材序号从零开始。</summary>
internal static class VatAscendSound
{
    #region 素材音阶与预加载

    // 使用现有不同音高的短音，不改共用音源的 pitch。
    private static readonly AudioEnum[] FlySounds =
    {
        AudioEnum.sound_gashapon_turn_1,
        AudioEnum.sound_gashapon_turn_2,
        AudioEnum.sound_gashapon_turn_3
    };

    private static readonly AudioEnum[] ArriveSounds =
    {
        AudioEnum.sound_gashapon_flip_2,
        AudioEnum.sound_gashapon_flip_3,
        AudioEnum.sound_gashapon_flip_4
    };

    private static readonly AudioEnum[] DropSounds =
    {
        AudioEnum.sound_gashapon_spit_1,
        AudioEnum.sound_gashapon_spit_2,
        AudioEnum.sound_gashapon_spit_3
    };

    /// <summary>打开进阶界面时预热短音，避免首只魔物的音效迟于画面。</summary>
    internal static void Preload()
    {
        foreach (var sound in FlySounds) Warm(sound);
        foreach (var sound in ArriveSounds) Warm(sound);
        foreach (var sound in DropSounds) Warm(sound);
        Warm(AudioEnum.sound_card_1);
        Warm(AudioEnum.sound_water_1);
        Warm(AudioEnum.sound_water_3);
        Warm(AudioEnum.sound_door_2);
        Warm(AudioEnum.sound_gashapon_land_1);
        Warm(AudioEnum.sound_gashapon_focus);
        Warm(AudioEnum.sound_magic_1);
        Warm(AudioEnum.sound_gashapon_burst);
        Warm(AudioEnum.sound_win_1);
        Warm(AudioEnum.sound_gashapon_flip_5);
    }

    /// <summary>只向框架缓存请求音频数据，不提前起播或占用音源。</summary>
    private static void Warm(AudioEnum sound)
    {
        var info = AudioInfoCfg.GetItemData((long)sound);
        if (info == null) return;
        AudioHandler.Instance.manager.GetSoundClip(info.name_res, clip =>
        {
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
        });
    }

    #endregion

    #region 选择素材

    /// <summary>卡片弹出时叠加掠过声，按钮点击由通用 UI 机制播放。</summary>
    internal static void Select(int index)
    {
        if (index < 0) return;
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_card_1, 0.28f);
        AudioHandler.Instance.PlaySoundForVolumeScale(FlySounds[index % FlySounds.Length], 0.42f);
    }

    /// <summary>素材抵达悬浮位时奏出依次升高的亮音。</summary>
    internal static void Arrive(int index)
    {
        if (index < 0) return;
        AudioHandler.Instance.PlaySoundForVolumeScale(ArriveSounds[index % ArriveSounds.Length], 0.45f);
    }

    /// <summary>取消选择时只保留回收的短促纸牌声。</summary>
    internal static void Deselect()
    {
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_card_1, 0.35f);
    }

    #endregion

    #region 开始进阶

    /// <summary>注水声跟随升水时长，末段淡出，让出落锁声。</summary>
    internal static void Fill(float duration)
    {
        if (duration <= 0f) return;
        float volume = GameDataHandler.Instance.manager.GetGameConfig().soundVolume;
        AudioHandler.Instance.PlaySoundTimedFade(AudioEnum.sound_water_1, duration, Mathf.Max(0f, duration - 0.5f), volume * 0.25f);
    }

    /// <summary>触水时叠加短音，连续投入时收低水声的长尾，重复声沿用框架防抖。</summary>
    internal static void Splash(int index)
    {
        if (index < 0) return;
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_water_3, 0.86f - 0.06f * Mathf.Min(index, 5));
        AudioHandler.Instance.PlaySoundForVolumeScale(DropSounds[index % DropSounds.Length], 0.31f);
    }

    /// <summary>合盖的一刻叠加金属锁扣声和低音。</summary>
    internal static void Seal()
    {
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_door_2, 0.5f);
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_gashapon_land_1, 0.6f);
    }

    #endregion

    #region 进阶完成

    /// <summary>蓄力时先响聚拢声，魔法音随主角腾空逐渐升高。</summary>
    internal static void Charge()
    {
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_gashapon_focus, 0.66f);
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_magic_1, 0.34f);
    }

    /// <summary>舱盖打开时以破水声为主，锁扣声为辅。</summary>
    internal static void Release()
    {
        AudioHandler.Instance.PlaySound(AudioEnum.sound_water_3);
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_door_2, 0.23f);
    }

    /// <summary>双脚落地时叠加低音冲击和短促迸发声。</summary>
    internal static void Land()
    {
        AudioHandler.Instance.PlaySound(AudioEnum.sound_gashapon_land_1);
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_gashapon_burst, 0.29f);
    }

    /// <summary>稀有度揭晓时用胜利提示音与收尾和弦呼应素材亮音。</summary>
    internal static void Win()
    {
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_win_1, 1.95f);
        AudioHandler.Instance.PlaySoundForVolumeScale(AudioEnum.sound_gashapon_flip_5, 0.53f);
    }

    #endregion
}
