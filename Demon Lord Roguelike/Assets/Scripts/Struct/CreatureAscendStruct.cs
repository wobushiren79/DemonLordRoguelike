using UnityEngine;

/// <summary>
/// 一条进阶BUFF的命中概率(供孵化缸进阶详情实时展示用)。
/// </summary>
public struct CreatureAscendBuffChanceStruct
{
    /// <summary>可继承的 BUFF 配置 ID。</summary>
    public long buffId;
    /// <summary>素材 BUFF 的本地化名称。</summary>
    public string name;
    /// <summary>命中概率(0~100,百分比)</summary>
    public float rate;
    /// <summary>同 ID 素材中最大的触发值，用作进阶范围预览的下限。</summary>
    public float floorValue;
    /// <summary>同 id 素材中最强的百分比。减冷却、减耗魔取最小原值，其余取最大原值。用于进阶范围预览。</summary>
    public float floorValueRate;
}

/// <summary>
/// 同一 BUFF 在素材里出现的次数和最强数值，用于进阶生成和概率展示。
/// </summary>
public struct CreatureAscendMaterialBuffStruct
{
    /// <summary>同一 buff id 在素材里出现的数量</summary>
    public int count;
    /// <summary>触发值下限(取各素材该 id 的最大原值)</summary>
    public float floorValue;
    /// <summary>各素材该 id 的最强百分比。减冷却、减耗魔取最小原值，其余取最大原值。</summary>
    public float floorValueRate;
}

/// <summary>培养舱与出舱演出共用目标卡框的主色、暗色和卡面高光。</summary>
internal readonly struct VatAscendPalette
{
    public readonly Color main;
    public readonly Color shade;
    public readonly Color light;

    #region 稀有度配色
    /// <summary>兼容单色和双段渐变，缺少副色时从同一主色派生。</summary>
    internal VatAscendPalette(RarityInfoBean info)
    {
        string[] board = info?.ui_board_color?.Split(',');
        string highlight = info?.ui_board_other_color?.Split(',')[0];
        main = ColorUtil.ParseHtmlString(board?[0], Color.white);
        shade = board != null && board.Length > 1 ? ColorUtil.ParseHtmlString(board[1], main) : main;
        light = ColorUtil.ParseHtmlString(highlight, Color.Lerp(main, Color.white, 0.65f));
    }
    #endregion
}
