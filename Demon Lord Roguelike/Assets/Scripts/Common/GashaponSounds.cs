/// <summary>
/// 孕育演出的分段音效。由动画在对应画面触发，跳过时无需取消延时回调。
/// </summary>
public static class GashaponSounds
{
    #region 音效序列

    private static readonly AudioEnum[] SpitSounds =
    {
        AudioEnum.sound_gashapon_spit_1,
        AudioEnum.sound_gashapon_spit_2,
        AudioEnum.sound_gashapon_spit_3,
        AudioEnum.sound_gashapon_spit_4,
        AudioEnum.sound_gashapon_spit_5,
    };

    private static readonly AudioEnum[] LandSounds =
    {
        AudioEnum.sound_gashapon_land_1,
        AudioEnum.sound_gashapon_land_2,
        AudioEnum.sound_gashapon_land_3,
        AudioEnum.sound_gashapon_land_4,
        AudioEnum.sound_gashapon_land_5,
    };

    private static readonly AudioEnum[] FullCrackSounds =
    {
        AudioEnum.sound_gashapon_crack_full_1,
        AudioEnum.sound_gashapon_crack_full_2,
        AudioEnum.sound_gashapon_crack_full_3,
    };

    private static readonly AudioEnum[] QuickBurstSounds =
    {
        AudioEnum.sound_gashapon_quick_1,
        AudioEnum.sound_gashapon_quick_2,
        AudioEnum.sound_gashapon_quick_3,
    };

    private static readonly AudioEnum[] TurnSounds =
    {
        AudioEnum.sound_gashapon_turn_1,
        AudioEnum.sound_gashapon_turn_2,
        AudioEnum.sound_gashapon_turn_3,
        AudioEnum.sound_gashapon_turn_4,
        AudioEnum.sound_gashapon_turn_5,
    };

    private static readonly AudioEnum[] FlipSounds =
    {
        AudioEnum.sound_gashapon_flip_1,
        AudioEnum.sound_gashapon_flip_2,
        AudioEnum.sound_gashapon_flip_3,
        AudioEnum.sound_gashapon_flip_4,
        AudioEnum.sound_gashapon_flip_5,
    };

    // 十连在五连的旋律中加入五个音，全程上行，最后才落在收尾和弦上。
    private static readonly AudioEnum[] TenFlipSounds =
    {
        AudioEnum.sound_gashapon_flip_extra_1,
        AudioEnum.sound_gashapon_flip_extra_2,
        AudioEnum.sound_gashapon_flip_1,
        AudioEnum.sound_gashapon_flip_extra_3,
        AudioEnum.sound_gashapon_flip_2,
        AudioEnum.sound_gashapon_flip_extra_4,
        AudioEnum.sound_gashapon_flip_3,
        AudioEnum.sound_gashapon_flip_4,
        AudioEnum.sound_gashapon_flip_extra_5,
        AudioEnum.sound_gashapon_flip_5,
    };

    /// <summary>
    /// 按从零开始的演出顺序循环取音。
    /// </summary>
    private static void PlayStep(AudioEnum[] sounds, int index)
    {
        if (index >= 0)
            AudioHandler.Instance.PlaySound(sounds[index % sounds.Length]);
    }

    #endregion

    #region 预加载
    /// <summary>与本批魔物一起预热短音，第一轮快速连放时也能命中框架的音效缓存。</summary>
    public static void Preload(int count)
    {
        for (int i = 0; i < (count == 1 ? 1 : SpitSounds.Length); i++)
        {
            int index = count == 1 ? 2 : i;
            Warm(SpitSounds[index]);
            Warm(LandSounds[index]);
            Warm(TurnSounds[i]);
        }
        if (count == 1) Warm(AudioEnum.sound_gashapon_flip_5);
        else foreach (var sound in count == TenFlipSounds.Length ? TenFlipSounds : FlipSounds) Warm(sound);
        foreach (var sound in FullCrackSounds) Warm(sound);
        foreach (var sound in QuickBurstSounds) Warm(sound);
        Warm(AudioEnum.sound_gashapon_focus);
        Warm(AudioEnum.sound_gashapon_crack);
        Warm(AudioEnum.sound_gashapon_burst);
        Warm(AudioEnum.sound_gashapon_burst_full);
        Warm(AudioEnum.sound_gashapon_reveal);
        Warm(AudioEnum.sound_gashapon_reveal_full);
    }

    /// <summary>按音频配置加载到现有缓存，不提前播放或占用播放通道。</summary>
    private static void Warm(AudioEnum sound)
    {
        var info = AudioInfoCfg.GetItemData((long)sound);
        if (info == null) return;
        AudioHandler.Instance.manager.GetSoundClip(info.name_res, clip =>
        {
            if (clip != null && clip.loadState == UnityEngine.AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
        });
    }
    #endregion

    #region 吐蛋与镜头

    /// <summary>
    /// 监视之塔吐出一颗蛋时播放弹出声。
    /// </summary>
    public static void Spit(int index)
    {
        PlayStep(SpitSounds, index);
    }

    /// <summary>
    /// 每颗蛋首次落地时播放弹跳声。
    /// </summary>
    public static void Land(int index)
    {
        PlayStep(LandSounds, index);
    }

    /// <summary>
    /// 切换聚焦目标时播放镜头掠过声。
    /// </summary>
    public static void Focus()
    {
        AudioHandler.Instance.PlaySound(AudioEnum.sound_gashapon_focus);
    }

    #endregion

    #region 单颗破壳

    /// <summary>
    /// 普通蛋只在第零段裂响，满值蛋按第零至第二段蓄力，尾音在爆裂前收住。
    /// </summary>
    public static void Crack(int stage, bool full)
    {
        if (full && stage >= 0 && stage < FullCrackSounds.Length)
            AudioHandler.Instance.PlaySound(FullCrackSounds[stage]);
        else if (!full && stage == 0)
            AudioHandler.Instance.PlaySound(AudioEnum.sound_gashapon_crack);
    }

    /// <summary>
    /// 蛋壳炸开时播放碎片和冲击声。
    /// </summary>
    public static void Burst(bool full)
    {
        AudioHandler.Instance.PlaySound(full ? AudioEnum.sound_gashapon_burst_full : AudioEnum.sound_gashapon_burst);
    }

    /// <summary>
    /// 单张卡片落位时播放揭晓声，满值卡带独立重音。
    /// </summary>
    public static void Reveal(bool full)
    {
        AudioHandler.Instance.PlaySound(full ? AudioEnum.sound_gashapon_reveal_full : AudioEnum.sound_gashapon_reveal);
    }

    #endregion

    #region 跳过与总览

    /// <summary>
    /// 跳过时轮换短促的破壳声，避免连续堆叠单颗演出的长尾。
    /// </summary>
    public static void QuickBurst(int index)
    {
        PlayStep(QuickBurstSounds, index);
    }

    /// <summary>
    /// 总览卡片开始翻动时播放纸牌声。
    /// </summary>
    public static void Turn(int index)
    {
        PlayStep(TurnSounds, index);
    }

    /// <summary>
    /// 总览按本批张数选择上行音阶，单抽直接播放收尾和弦，满值卡不重复单张揭晓重音。
    /// </summary>
    public static void Flip(int index, int count)
    {
        if (index < 0 || index >= count)
            return;
        if (count == 1)
        {
            AudioHandler.Instance.PlaySound(AudioEnum.sound_gashapon_flip_5);
            return;
        }
        PlayStep(count == TenFlipSounds.Length ? TenFlipSounds : FlipSounds, index);
    }

    #endregion
}
