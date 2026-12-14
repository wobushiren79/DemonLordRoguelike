using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// BUFF 实体参数的结构化编辑方式。
/// </summary>
internal enum BuffDataKind
{
    None,
    Raw,
    Attribute,
    AttributeMulti,
    AttackMode,
    CountAttack,
    CountAttackWindow,
    CountAttackBounces,
    CountAttackSpin,
    ShieldTransfer,
    IntRange,
    NpcCreature,
    Integer,
    Float,
}

/// <summary>
/// BUFF 数值在编辑器中的显示单位。
/// </summary>
internal enum BuffNumberKind
{
    Number,
    Integer,
    Percent,
    PercentagePoints,
    Seconds,
    Multiplier,
}

/// <summary>
/// BUFF 的时间参数语义。
/// </summary>
internal enum BuffTimingKind
{
    None,
    Duration,
    Periodic,
    Conditional,
}

/// <summary>
/// 前置条件的单行编辑数据。
/// </summary>
internal struct BuffPreconditionEdit
{
    /// <summary>前置条件配置 ID。</summary>
    public long id;
    /// <summary>前置条件阈值，百分比条件仍存小数。</summary>
    public float value;
}

/// <summary>
/// 描述一个 BUFF 实体需要的参数、显示单位和默认事件。
/// </summary>
internal sealed class BuffEditorSchema
{
    #region 配置字段

    /// <summary>对应的实体类全名。</summary>
    public string className;
    /// <summary>面向配置人员的机制说明。</summary>
    public string description;
    /// <summary>class_entity_data 的结构化格式。</summary>
    public BuffDataKind dataKind;
    /// <summary>实例数据的中文标题。</summary>
    public string dataLabel = "实例数据";
    /// <summary>trigger_value 的显示单位。</summary>
    public BuffNumberKind valueKind = BuffNumberKind.Number;
    /// <summary>trigger_value_rate 的显示单位。</summary>
    public BuffNumberKind rateKind = BuffNumberKind.Percent;
    /// <summary>trigger_value 的中文标题。</summary>
    public string valueLabel = "触发值";
    /// <summary>trigger_value_rate 的中文标题。</summary>
    public string rateLabel = "百分比";
    /// <summary>是否显示 trigger_value 专用控件。</summary>
    public bool useValue;
    /// <summary>是否显示 trigger_value_rate 专用控件。</summary>
    public bool useRate;
    /// <summary>时间参数的展示语义。</summary>
    public BuffTimingKind timing;
    /// <summary>切换到此实体时建议的事件。</summary>
    public string defaultEvent = string.Empty;
    /// <summary>是否必须配置已注册事件。</summary>
    public bool requiresEvent;
    /// <summary>攻击模块引用为 0 时是否表示使用默认攻击。</summary>
    public bool allowZeroAttackId;

    #endregion

    #region 实体发现与配置

    /// <summary>特殊实体的格式配置，未列出的类型按继承体系推导。</summary>
    private static readonly Dictionary<string, BuffEditorSchema> profiles = BuildProfiles();
    /// <summary>普通继承类型的配置缓存。</summary>
    private static readonly Dictionary<string, BuffEditorSchema> inferredProfiles = new Dictionary<string, BuffEditorSchema>();

    /// <summary>
    /// 取得指定实体的编辑配置；未知类型返回带原始文本入口的通用配置。
    /// </summary>
    public static BuffEditorSchema Get(string className)
    {
        if (!string.IsNullOrEmpty(className) && profiles.TryGetValue(className, out BuffEditorSchema profile))
            return profile;
        if (!string.IsNullOrEmpty(className) && inferredProfiles.TryGetValue(className, out profile))
            return profile;

        Type type = GetEntityType(className);
        profile = Infer(type);
        profile.className = className ?? string.Empty;
        if (!string.IsNullOrEmpty(className))
            inferredProfiles[className] = profile;
        return profile;
    }

    /// <summary>
    /// 从运行时程序集解析 BUFF 实体类型，避免依赖调用程序集的 Type.GetType 行为。
    /// </summary>
    public static Type GetEntityType(string className)
    {
        return string.IsNullOrEmpty(className) ? null : typeof(BuffBaseEntity).Assembly.GetType(className, false);
    }

    /// <summary>
    /// 枚举可供配置使用的非抽象 BUFF 实体，并保留当前表中的未知类供校验提示。
    /// </summary>
    public static string[] GetEntityNames()
    {
        return typeof(BuffBaseEntity).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && !type.IsInterface && typeof(BuffBaseEntity).IsAssignableFrom(type))
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// 取得实体下拉显示名，同时保留完整类名用于搜索。
    /// </summary>
    public static string GetEntityLabel(string className)
    {
        if (string.IsNullOrEmpty(className))
            return "(未选择)";
        string shortName = className.Replace("BuffEntity", string.Empty);
        string category = GetCategory(GetEntityType(className));
        return string.IsNullOrEmpty(category) ? shortName : $"{category} / {shortName}";
    }

    /// <summary>
    /// 按继承体系生成通用参数规则。
    /// </summary>
    private static BuffEditorSchema Infer(Type type)
    {
        var schema = new BuffEditorSchema
        {
            dataKind = BuffDataKind.Raw,
            useValue = true,
            useRate = true,
            timing = BuffTimingKind.Duration,
            description = "通用参数。未知实体的实例数据请按其实现代码填写。",
        };
        if (type == null)
            return schema;

        if (typeof(BuffEntityAttributeMulti).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.AttributeMulti;
            schema.dataLabel = "多属性与倍率";
            schema.valueLabel = "共享固定值";
            schema.rateLabel = "共享百分比";
            schema.description = "各属性共享同一次随机百分比，再乘各自倍率。";
            return schema;
        }
        if (typeof(BuffEntityAttribute).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.Attribute;
            schema.dataLabel = "目标属性";
            schema.valueLabel = "固定加点";
            schema.rateLabel = "属性百分比";
            schema.description = "固定值走 Flat；百分比走属性管线。ASPD 仍填攻速百分比。";
            if (typeof(BuffEntityAttributeDynamicRate).IsAssignableFrom(type))
                schema.description = "动态率属性 BUFF；具体数值还会随运行时战况变化。";
            return schema;
        }
        if (typeof(BuffEntityAttributeAttackTime).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.None;
            schema.useValue = false;
            schema.useRate = true;
            schema.rateKind = BuffNumberKind.Multiplier;
            schema.rateLabel = "攻击时间倍率";
            schema.description = "攻击前摇和攻击动作时间直接乘该倍率；2=慢一倍，0.5=快一倍。不是 ASPD 属性百分比。";
            return schema;
        }
        if (typeof(BuffEntityBaseHPChangeByApplierATK).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.None;
            schema.valueLabel = "每次附加固定伤害";
            schema.rateLabel = "施加者攻击百分比";
            schema.timing = BuffTimingKind.Periodic;
            schema.description = "每跳伤害=施加者实时 ATK×|百分比|+固定值；施加者离场或死亡时跳过。";
            return schema;
        }
        if (typeof(BuffEntityBaseHPChange).IsAssignableFrom(type) || typeof(BuffEntityBaseDRChange).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.None;
            schema.valueLabel = "每次固定变化";
            schema.rateLabel = "目标上限百分比";
            schema.timing = BuffTimingKind.Periodic;
            schema.description = "每跳变化=固定值+目标对应属性上限×百分比；正数恢复、负数扣除。";
            return schema;
        }
        if (typeof(BuffEntityInstant).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.None;
            schema.useValue = false;
            schema.useRate = false;
            schema.timing = BuffTimingKind.None;
            schema.description = "添加时立即触发一次，每次添加都作为独立实例处理。";
            return schema;
        }
        if (typeof(BuffEntityPeriodic).IsAssignableFrom(type) || typeof(BuffEntityPecurrent).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.None;
            schema.useValue = false;
            schema.useRate = false;
            schema.timing = BuffTimingKind.Periodic;
            schema.description = "按时间周期触发；次数为 0 表示不限次数。";
            return schema;
        }
        if (typeof(BuffEntityConditional).IsAssignableFrom(type))
        {
            schema.dataKind = BuffDataKind.None;
            schema.useValue = false;
            schema.useRate = false;
            schema.timing = BuffTimingKind.Conditional;
            schema.defaultEvent = EventsInfo.GameFightLogic_UnderAttack;
            schema.requiresEvent = true;
            schema.description = "由事件和前置条件触发；普通条件实体不按 trigger_time 周期触发。";
            if (typeof(BuffEntityConditionalDead).IsAssignableFrom(type))
                schema.defaultEvent = EventsInfo.GameFightLogic_CreatureDeadEnd;
            return schema;
        }
        return schema;
    }

    /// <summary>
    /// 按实体用途返回简短分类。
    /// </summary>
    private static string GetCategory(Type type)
    {
        if (type == null) return "未知";
        if (typeof(BuffEntityInstant).IsAssignableFrom(type)) return "即时";
        if (typeof(BuffEntityConditional).IsAssignableFrom(type)) return "条件";
        if (typeof(BuffEntityPeriodic).IsAssignableFrom(type)) return "周期";
        if (typeof(BuffEntityPecurrent).IsAssignableFrom(type)) return "有限周期";
        if (typeof(BuffEntityAttributeAttackTime).IsAssignableFrom(type)) return "攻击时间";
        if (typeof(BuffEntityAttribute).IsAssignableFrom(type)) return "属性";
        if (typeof(BuffEntityBaseHPChange).IsAssignableFrom(type) || typeof(BuffEntityBaseDRChange).IsAssignableFrom(type)) return "血甲变化";
        return "其他";
    }

    /// <summary>
    /// 注册现有专用格式及其特殊数值语义。
    /// </summary>
    private static Dictionary<string, BuffEditorSchema> BuildProfiles()
    {
        var result = new Dictionary<string, BuffEditorSchema>();
        Action<string, Action<BuffEditorSchema>> customize = (name, change) =>
        {
            var schema = Infer(GetEntityType(name));
            schema.className = name;
            change(schema);
            result[name] = schema;
        };

        customize(nameof(BuffEntityAttributeMulti), schema =>
        {
            schema.dataKind = BuffDataKind.AttributeMulti;
            schema.useValue = schema.useRate = true;
            schema.valueLabel = "共享固定值";
            schema.rateLabel = "共享百分比";
        });
        customize(nameof(BuffEntityAttributeDecayByAllyCount), schema =>
        {
            schema.valueKind = BuffNumberKind.PercentagePoints;
            schema.valueLabel = "每多 1 友方衰减";
            schema.rateLabel = "基础属性百分比";
            schema.description = "基础率-每友方衰减百分点×(友方数-1)，下限 0；50 表示每友方降低 50 个百分点。";
        });
        customize(nameof(BuffEntityConditionalAttribute), schema =>
        {
            schema.timing = BuffTimingKind.Conditional;
            schema.defaultEvent = EventsInfo.GameFightLogic_UnderAttack;
            schema.requiresEvent = true;
            schema.description = "满足前置条件后才把属性修正注入管线；按条件来源选择对应事件。";
        });
        customize(nameof(BuffEntityConditionalAttributeTime), schema =>
        {
            schema.timing = BuffTimingKind.Conditional;
            schema.defaultEvent = string.Empty;
            schema.requiresEvent = false;
            schema.description = "由在场时间前置条件驱动，class_entity_events 应留空。";
        });
        customize(nameof(BuffEntityConditionalAttack), schema =>
        {
            schema.dataKind = BuffDataKind.AttackMode;
            schema.dataLabel = "自定义攻击模块";
            schema.allowZeroAttackId = true;
            schema.description = "满足条件后发起一次攻击；模块 ID 为 0 或空时使用当前默认攻击。";
        });
        customize(nameof(BuffEntityConditionalAttackAgain), schema => schema.description = "满足条件后登记一次追加攻击，由攻击意图在存在合法目标时发射。");
        customize(nameof(BuffEntityConditionalThorns), schema =>
        {
            schema.useRate = true;
            schema.rateLabel = "反伤占实际承伤";
            schema.defaultEvent = EventsInfo.GameFightLogic_UnderAttack;
        });
        customize(nameof(BuffEntityConditionalLifeSteal), schema =>
        {
            schema.useRate = true;
            schema.rateLabel = "吸血占造成伤害";
            schema.defaultEvent = EventsInfo.GameFightLogic_UnderAttack;
        });
        customize(nameof(BuffEntityConditionalInvincible), schema =>
        {
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Seconds;
            schema.valueLabel = "无敌持续时间";
            schema.defaultEvent = string.Empty;
            schema.requiresEvent = false;
        });
        customize(nameof(BuffEntityConditionalShieldTransfer), schema =>
        {
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Seconds;
            schema.valueLabel = "护盾持续时间";
            schema.dataKind = BuffDataKind.ShieldTransfer;
            schema.defaultEvent = string.Empty;
            schema.requiresEvent = false;
            schema.description = "受击前按比例转移伤害；堆叠策略必须为 Ignore，避免重复分摊或计时错误。";
        });
        customize(nameof(BuffEntityConditionalDemonLordMPRegain), schema =>
        {
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Integer;
            schema.valueLabel = "回复魔王魔力";
        });
        customize(nameof(BuffEntityConditionalAddDropCrystal), schema =>
        {
            schema.defaultEvent = EventsInfo.GameFightLogic_CreatureDeadDropCrystal;
            schema.description = "其他生物真实掉落魔晶时按概率追加掉落；需要对应掉落事件。";
        });
        customize(nameof(BuffEntityConditionalDeadRebirth), schema => schema.description = "死亡结束时重生一次，落点由实体运行时规则决定。");
        customize(nameof(BuffEntityConditionalDeadAttack), schema =>
        {
            schema.dataKind = BuffDataKind.AttackMode;
            schema.dataLabel = "死亡爆炸攻击模块";
            schema.useRate = true;
            schema.rateLabel = "爆炸伤害倍率";
        });
        customize(nameof(BuffEntityConditionalDeadAreaHPChange), schema =>
        {
            schema.dataKind = BuffDataKind.Float;
            schema.dataLabel = "死亡地点作用半径";
            schema.useValue = schema.useRate = true;
            schema.valueLabel = "固定生命变化";
            schema.rateLabel = "死者生命上限百分比";
        });
        customize(nameof(BuffEntityConditionalDeadAreaDRChange), schema =>
        {
            schema.dataKind = BuffDataKind.Float;
            schema.dataLabel = "死亡地点作用半径";
            schema.useValue = schema.useRate = true;
            schema.valueLabel = "固定护甲变化";
            schema.rateLabel = "死者护甲上限百分比";
        });
        customize(nameof(BuffEntityConditionalDeadCreateCrystal), schema =>
        {
            schema.dataKind = BuffDataKind.IntRange;
            schema.dataLabel = "每颗魔晶价值范围";
            schema.description = "每次死亡独立随机一个整数价值，描述可用 {ValueRange}。";
        });
        customize(nameof(BuffEntityConditionalSummonSkeletons), schema =>
        {
            schema.dataKind = BuffDataKind.NpcCreature;
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Integer;
            schema.valueLabel = "召唤数量";
            schema.defaultEvent = EventsInfo.GameFightLogic_UnderAttack_Dead;
            schema.description = "实例数据为 NPC 模板:防守职业；持有者击杀敌人后在死者位置召唤。";
        });
        customize(nameof(BuffEntityConditionalDeploymentKnockback), schema =>
        {
            schema.dataKind = BuffDataKind.Integer;
            schema.dataLabel = "正前方搜索格数";
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Integer;
            schema.valueLabel = "击退格数";
            schema.defaultEvent = EventsInfo.GameFightLogic_PutCard;
        });
        customize(nameof(BuffEntityPeriodicPickupCrystal), schema =>
        {
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Integer;
            schema.valueLabel = "拾取范围";
            schema.description = "每隔 trigger_time 秒按该范围自动拾取魔晶。";
        });
        customize(nameof(BuffEntityPeriodicAttackMultiInstant), schema =>
        {
            schema.dataKind = BuffDataKind.CountAttackWindow;
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Percent;
            schema.valueLabel = "落雷中心伤害";
            schema.description = "格式：雷数,攻击模块[,随机释放窗口秒数]；每轮主目标不放回。";
        });
        customize(nameof(BuffEntityPeriodicAttackRoad), schema => ConfigureCountAttack(schema, "每轮矿车数", "矿车冲撞伤害"));
        customize(nameof(BuffEntityPeriodicAttackBoomerang), schema => ConfigureCountAttack(schema, "每轮回旋镖数", "每次命中伤害"));
        customize(nameof(BuffEntityPeriodicAttackFireBottle), schema => ConfigureCountAttack(schema, "每轮火焰瓶数", "火焰每跳伤害"));
        customize(nameof(BuffEntityPeriodicAttackRebound), schema => ConfigureCountAttack(schema, "常驻菱块数", "每次命中伤害"));
        customize(nameof(BuffEntityPeriodicAttackBounceAxe), schema =>
        {
            schema.dataKind = BuffDataKind.CountAttackBounces;
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Percent;
            schema.valueLabel = "每把斧伤害";
            schema.description = "格式：斧数,攻击模块,弹跳次数；弹跳后的衰减由攻击模块配置。";
        });
        customize(nameof(BuffEntityPeriodicAttackOrbit), schema =>
        {
            schema.dataKind = BuffDataKind.CountAttackSpin;
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Percent;
            schema.valueLabel = "书本触碰伤害";
            schema.description = "格式：书本数,攻击模块,旋转弧度/秒；trigger_time 通常配大数以禁用周期销毁。";
        });
        customize(nameof(BuffEntityPeriodicAttackShockwave), schema =>
        {
            schema.dataKind = BuffDataKind.AttackMode;
            schema.dataLabel = "冲击波攻击模块";
            schema.useValue = true;
            schema.valueKind = BuffNumberKind.Percent;
            schema.valueLabel = "冲击波伤害";
        });
        customize(nameof(BuffEntityBaseHPChangeArea), schema =>
        {
            schema.dataKind = BuffDataKind.Float;
            schema.dataLabel = "作用半径";
        });
        customize(nameof(BuffEntityBaseDRChangeArea), schema =>
        {
            schema.dataKind = BuffDataKind.Float;
            schema.dataLabel = "作用半径";
        });
        return result;
    }

    /// <summary>
    /// 应用「数量,攻击模块」周期攻击的共同配置。
    /// </summary>
    private static void ConfigureCountAttack(BuffEditorSchema schema, string countLabel, string damageLabel)
    {
        schema.dataKind = BuffDataKind.CountAttack;
        schema.dataLabel = countLabel;
        schema.useValue = true;
        schema.valueKind = BuffNumberKind.Percent;
        schema.valueLabel = damageLabel;
        schema.description = "格式：数量,攻击模块；具体索敌、衰减和命中规则由对应实体与攻击模块决定。";
    }

    #endregion

    #region 枚举显示

    /// <summary>属性枚举值，顺序与显示名一一对应。</summary>
    public static readonly CreatureAttributeTypeEnum[] AttributeValues = Enum.GetValues(typeof(CreatureAttributeTypeEnum)).Cast<CreatureAttributeTypeEnum>().ToArray();
    /// <summary>属性中文显示名。</summary>
    public static readonly string[] AttributeNames = AttributeValues.Select(GetAttributeName).ToArray();

    /// <summary>
    /// 获取属性中文名。
    /// </summary>
    public static string GetAttributeName(CreatureAttributeTypeEnum value)
    {
        switch (value)
        {
            case CreatureAttributeTypeEnum.None: return "无";
            case CreatureAttributeTypeEnum.HP: return "HP 生命";
            case CreatureAttributeTypeEnum.MP: return "MP 魔法";
            case CreatureAttributeTypeEnum.DR: return "DR 护甲";
            case CreatureAttributeTypeEnum.ATK: return "ATK 攻击力";
            case CreatureAttributeTypeEnum.MSPD: return "MSPD 移动速度";
            case CreatureAttributeTypeEnum.ASPD: return "ASPD 攻击速度";
            case CreatureAttributeTypeEnum.CRT: return "CRT 暴击率";
            case CreatureAttributeTypeEnum.EVA: return "EVA 闪避";
            case CreatureAttributeTypeEnum.RCD: return "RCD 召唤冷却";
            case CreatureAttributeTypeEnum.MPR: return "MPR 魔法回复率";
            case CreatureAttributeTypeEnum.MPF: return "MPF 魔法回复";
            case CreatureAttributeTypeEnum.CMP: return "CMP 召唤耗魔";
            case CreatureAttributeTypeEnum.CDMG: return "CDMG 暴击伤害";
            default: return value.ToString();
        }
    }

    /// <summary>
    /// 获取 BUFF 类型中文名。
    /// </summary>
    public static string GetBuffTypeName(int value)
    {
        switch ((BuffTypeEnum)value)
        {
            case BuffTypeEnum.None: return "未分类";
            case BuffTypeEnum.Fight: return "攻击模块";
            case BuffTypeEnum.CreatureSelf: return "生物自带";
            case BuffTypeEnum.AbyssalBlessing: return "深渊馈赠";
            case BuffTypeEnum.CreatureRarityR: return "稀有度 R";
            case BuffTypeEnum.CreatureRaritySR: return "稀有度 SR";
            case BuffTypeEnum.CreatureRaritySSR: return "稀有度 SSR";
            default: return $"未知 ({value})";
        }
    }

    /// <summary>
    /// 获取稀有度中文名。
    /// </summary>
    public static string GetRarityName(int value)
    {
        return Enum.IsDefined(typeof(RarityEnum), value) ? ((RarityEnum)value).ToString() : $"未知 ({value})";
    }

    /// <summary>
    /// 获取作用目标中文名。
    /// </summary>
    public static string GetTargetName(int value)
    {
        switch (value)
        {
            case 0: return "全部生物";
            case 1: return "防守方";
            case 2: return "进攻方";
            case 99: return "防守核心";
            default: return $"未知 ({value})";
        }
    }

    /// <summary>
    /// 获取堆叠策略中文名。
    /// </summary>
    public static string GetStackName(int value)
    {
        switch ((BuffStackMode)value)
        {
            case BuffStackMode.Refresh: return "Refresh 刷新，不叠层";
            case BuffStackMode.Stack: return "Stack 叠层";
            case BuffStackMode.Independent: return "Independent 独立实例";
            case BuffStackMode.Ignore: return "Ignore 忽略新添加";
            case BuffStackMode.ReplaceStrongest: return "ReplaceStrongest 替换较强值";
            default: return $"未知 ({value})";
        }
    }

    #endregion

    #region 数据解析与序列化

    /// <summary>
    /// 按运行时规则拆分前置条件，非法格式会返回 false 并给出原因。
    /// </summary>
    public static bool TryParsePreconditions(string text, out List<BuffPreconditionEdit> result, out string error)
    {
        result = new List<BuffPreconditionEdit>();
        error = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        string[] entries = text.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries);
        var ids = new HashSet<long>();
        foreach (string entry in entries)
        {
            string[] pair = entry.Split(':');
            if (pair.Length != 2 || !long.TryParse(pair[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id)
                || !float.TryParse(pair[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                error = $"无法解析前置条件“{entry}”，应为 id:value。";
                return false;
            }
            if (!ids.Add(id))
            {
                error = $"前置条件 ID {id} 重复。";
                return false;
            }
            result.Add(new BuffPreconditionEdit { id = id, value = value });
        }
        return true;
    }

    /// <summary>
    /// 将前置条件写回运行时使用的 & 分隔格式。
    /// </summary>
    public static string SerializePreconditions(List<BuffPreconditionEdit> conditions)
    {
        if (conditions == null || conditions.Count == 0)
            return string.Empty;
        return string.Concat(conditions.Select(condition => $"{condition.id.ToString(CultureInfo.InvariantCulture)}:{FormatFloat(condition.value)}&"));
    }

    /// <summary>
    /// 严格解析多属性列表，避免结构化编辑时静默丢弃非法项。
    /// </summary>
    public static bool TryParseAttributePairs(string text, out List<BuffAttributeMultiModifierStruct> result, out string error)
    {
        result = new List<BuffAttributeMultiModifierStruct>();
        error = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        foreach (string entry in text.Split('|'))
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            string[] pair = entry.Split(':');
            if (pair.Length > 2 || !Enum.TryParse(pair[0].Trim(), out CreatureAttributeTypeEnum attribute)
                || attribute == CreatureAttributeTypeEnum.None)
            {
                error = $"无法解析多属性项“{entry}”，属性必须是有效的 CreatureAttributeTypeEnum。";
                return false;
            }
            float multiplier = 1f;
            if (pair.Length == 2 && !float.TryParse(pair[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out multiplier))
            {
                error = $"多属性项“{entry}”的倍率不是有效数字。";
                return false;
            }
            result.Add(new BuffAttributeMultiModifierStruct { attributeType = attribute, rateMultiplier = multiplier });
        }
        return true;
    }

    /// <summary>
    /// 将多属性列表写回 属性:倍率|属性:倍率 格式。
    /// </summary>
    public static string SerializeAttributePairs(List<BuffAttributeMultiModifierStruct> pairs)
    {
        if (pairs == null) return string.Empty;
        return string.Join("|", pairs.Select(pair => $"{pair.attributeType}:{FormatFloat(pair.rateMultiplier)}"));
    }

    /// <summary>
    /// 拆分逗号参数，不去除空项，便于保留可选参数位置。
    /// </summary>
    public static List<string> SplitCsv(string text)
    {
        return string.IsNullOrEmpty(text) ? new List<string>() : text.Split(',').ToList();
    }

    /// <summary>
    /// 修改逗号参数中的一项并保留其他项。
    /// </summary>
    public static string SetCsvPart(string text, int index, string value, int minimumLength)
    {
        List<string> parts = SplitCsv(text);
        while (parts.Count < minimumLength || parts.Count <= index)
            parts.Add(string.Empty);
        parts[index] = value ?? string.Empty;
        return string.Join(",", parts);
    }

    /// <summary>
    /// 按 invariant 文化读取 long。
    /// </summary>
    public static bool TryParseLong(string text, out long value)
    {
        return long.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// 按 invariant 文化读取 int。
    /// </summary>
    public static bool TryParseInt(string text, out int value)
    {
        return int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// 按 invariant 文化读取 float。
    /// </summary>
    public static bool TryParseFloat(string text, out float value)
    {
        return float.TryParse(text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// 以稳定的小数格式写回 Excel 字符串参数。
    /// </summary>
    public static string FormatFloat(float value)
    {
        return value.ToString("0.########", CultureInfo.InvariantCulture);
    }

    #endregion
}
