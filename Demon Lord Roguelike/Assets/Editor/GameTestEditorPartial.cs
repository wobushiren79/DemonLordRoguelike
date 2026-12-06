using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

public partial class GameTestEditor
{
    // 战斗测试模式(普通模式/征服模式BOSS关/单体测试模式)
    public FightTestModeEnum fightTestMode = FightTestModeEnum.Normal;
    // 单体测试模式固定参数(不在面板显示，进入时强制使用这些值)
    private const int SINGLE_UNIT_ROAD_NUM = 1;
    private const int SINGLE_UNIT_ROAD_LENGTH = 10;
    private const int SINGLE_UNIT_ATTACK_NUM = 1;
    private const float SINGLE_UNIT_ATTACK_DELAY = 1f;
    // 征服模式BOSS关测试参数
    public long conquerTestWorldId = 1;
    public int conquerTestDifficultyLevel = 1;

    // 挑战100勇士测试参数
    // 配置行下拉选择索引(配置行id列表见 challengeHundredRowIds，按id排序)
    public int challengeHundredTestRowSelectIndex = 0;
    // 存档槽位(0=使用当前测试数据 InitTestData 伪造数据;1~3=读取对应存档槽位 UserData_1/2/3 作为运行时数据)
    public int challengeHundredTestSaveSlot = 0;
    // 配置行下拉选项缓存(不持久化，懒加载；配置重导后可点「刷新列表」重建)
    private GUIContent[] challengeHundredRowOptions;
    private long[] challengeHundredRowIds;

    // 无尽模式测试参数
    // 配置行下拉选择索引(配置行(世界+难度)列表见 infiniteRowWorldIds/infiniteRowLevels，按 world_id→level 排序)
    public int infiniteTestRowSelectIndex = 0;
    // 存档槽位(0=使用当前测试数据 InitTestData 伪造数据;1~3=读取对应存档槽位 UserData_1/2/3 作为运行时数据)
    public int infiniteTestSaveSlot = 0;
    // 配置行下拉选项缓存(不持久化，懒加载；配置重导后可点「刷新列表」重建)
    private GUIContent[] infiniteRowOptions;
    private long[] infiniteRowWorldIds;
    private int[] infiniteRowLevels;

    // 基础测试参数
    public int testDataCardNum = 20;
    public int fightSceneId = 10001;
    // 战斗场景下拉选项缓存(首项为"(手动输入)"占位；不持久化，懒加载，配置重导后点「🔄」重建)
    private GUIContent[] fightSceneOptions;
    private long[] fightSceneIds;
    // 卡片生物ID列表(战斗测试防守方卡片/基地测试手下生物共用；每行可手动输入或下拉选择已有生物)
    public List<long> fightCardIds = new List<long>() { 2002 };
    public int fightSceneRoadNum = 1;
    public int fightSceneRoadLength = 10;
    public int fightSceneAttackNum = 2;
    public float fightSceneAttackDelay = 1;
    // 自定义战斗的敌人征服难度配置行 ID，0 表示原始强度。
    private long fightEnemyConquerDifficultyId;
    private GUIContent[] fightEnemyConquerDifficultyOptions;
    private long[] fightEnemyConquerDifficultyIds;
    // 魔王(防守核心)生物ID，默认2001骷髅战士
    public int fightDefenseCoreId = 2001;
    // 魔王蓝量(战斗开始时魔王当前魔力值,同时会把魔力上限提升到不低于该值)，默认9999
    public float fightDemonLordMP = 9999;

    public int creatureId = 1;
    public int npcInfoId = 1010010001;

    // Mod幻化药测试参数
    // 幻化药下拉选择索引(完整id列表见 transformPotionItemIds，含首项「无幻化」)
    public int transformPotionTestSelectIndex = 0;
    // 幻化药下拉选项缓存(不持久化，懒加载，仅Play模式配置可用时构建)
    private GUIContent[] transformPotionOptions;
    private long[] transformPotionItemIds;

    public int attackModeAttackTestId = 0;
    public int attackModeDefenseTestId = 0;

    private class FightBuffTestItem
    {
        public long id;
        public float chance = 1f;
    }
    private List<FightBuffTestItem> fightAttackSelfBuffSettings = new List<FightBuffTestItem>();
    private List<FightBuffTestItem> fightDefenseSelfBuffSettings = new List<FightBuffTestItem>();
    private List<FightBuffTestItem> fightGlobalAttackBuffSettings = new List<FightBuffTestItem>();
    private FightBuffOption[] fightBuffOptions;
    private bool fightBuffOptionsInPlayMode;
    // 战斗测试-深渊馈赠测试项(馈赠族根id + 目标等级)
    public class AbyssalBlessingFightTestItem
    {
        public long familyRootId;
        public int level = 1;
    }
    public List<AbyssalBlessingFightTestItem> abyssalBlessingFightTestList = new List<AbyssalBlessingFightTestItem>();
    // 战斗测试-防守方固定属性项(属性类型 + 固定值; 作为基础值替换, BUFF/馈赠等修正仍叠加)
    public class FightFixedAttributeItem
    {
        public CreatureAttributeTypeEnum attributeType = CreatureAttributeTypeEnum.HP;
        public float value = 100;
    }
    public List<FightFixedAttributeItem> fightFixedAttributes = new List<FightFixedAttributeItem>();
    // 深渊馈赠下拉选项缓存(不持久化，懒加载；配置重导后可点「刷新列表」重建)
    private GUIContent[] abyssalBlessingFamilyOptions;
    private long[] abyssalBlessingFamilyRootIds;
    // 战斗测试-卡片生物下拉选项缓存(首项为"(手动输入)"占位；不持久化，懒加载，配置重导后点「刷新列表」重建)
    private GUIContent[] fightCardCreatureOptions;
    private long[] fightCardCreatureIds;
    // 战斗测试-进攻生物NPC下拉选项缓存(首项为"(手动输入)"占位；不持久化，懒加载，配置重导后点「刷新列表」重建)
    private GUIContent[] fightEnemyNpcOptions;
    private long[] fightEnemyNpcIds;
    public List<long> abyssalBlessingTestIds = new List<long>();
    public List<long> enemyIds = new List<long>() { 1010010001 };
    // 终焉议会测试参数(议案下拉索引 + 存档槽位;0=当前测试数据,1~3=读取真实存档进行内存模拟)
    public int doomCouncilBillSelectIndex = 0;
    public int doomCouncilTestSaveSlot = 0;
    // 议案下拉选项缓存(不持久化,懒加载;配置重导后可点「刷新列表」重建)
    private GUIContent[] doomCouncilBillOptions;
    private long[] doomCouncilBillIds;

    // 献祭升级测试参数
    public int sacrificeTestSaveSlot = 1;
    public bool sacrificeTestUseManualRate = false;
    public float sacrificeTestManualRate = 1f;
    public int sacrificeTestSelectIndex = 0;
    // 运行时从存档加载的背包生物(不持久化,仅用于下拉选择)
    private List<string> sacrificeTestCreatureUUIds = new List<string>();
    private GUIContent[] sacrificeTestCreatureNames = new GUIContent[0];

    // 魔物进阶测试参数
    public int creatureVatTestSaveSlot = 1;
    // 解锁的VAT总数量(自由选择具体解锁几个,默认满=全解锁);运行时按配置上限再钳制
    public int creatureVatTestVatNum = CREATURE_VAT_TEST_VAT_NUM_MAX;
    // 解锁的魔晶加速等级(自由选择具体解锁几级,0=加速锁定,默认满=全解锁);运行时按配置上限再钳制
    public int creatureVatTestProgressLevel = CREATURE_VAT_TEST_PROGRESS_LEVEL_MAX;
    // VAT数量滑条下限(至少1个容器才能测试)
    private const int CREATURE_VAT_TEST_VAT_NUM_MIN = 1;
    // VAT数量滑条上限(基础1 + CreatureVatAdd研究满级5)
    private const int CREATURE_VAT_TEST_VAT_NUM_MAX = 6;
    // 魔晶加速等级滑条上限(CreatureVatAddProgress研究满级)
    private const int CREATURE_VAT_TEST_PROGRESS_LEVEL_MAX = 5;

    // 魔汁机测试参数
    public int juicerTestSaveSlot = 1;
    // 投入魔物可选上限(自由选择具体上限,默认满=全解锁);运行时按配置上限再钳制
    public int juicerTestCreatureMax = JUICER_TEST_CREATURE_NUM_MAX;
    // 投入上限滑条下限(基础5)
    private const int JUICER_TEST_CREATURE_NUM_MIN = 5;
    // 投入上限滑条上限(基础5 + JuicerNum研究满级10)
    private const int JUICER_TEST_CREATURE_NUM_MAX = 15;

    // 对话系统测试参数
    // 手动输入的NPC ID(0=使用下拉选择；NPC ID为long，议会随机议员等大id超int上限)
    public long conversationTestNpcId = 0;
    // NPC下拉选择索引
    public int conversationTestNpcSelectIndex = 0;
    // 要展示的对话文本(自由输入，不走多语言)
    public string conversationTestContent = "魔王大人，欢迎回来！";
    // NPC下拉选项缓存(不持久化，懒加载；配置重导后可点「刷新列表」重建)
    private GUIContent[] conversationTestNpcOptions;
    private long[] conversationTestNpcIds;

    // 故事演出测试参数
    // 手动输入的故事ID(0=使用下拉选择；StoryInfo.id)
    public long storyTestId = 0;
    // 故事下拉选择索引
    public int storyTestSelectIndex = 0;
    // 故事演出测试存档槽位(0=使用当前测试数据 InitTestData 伪造数据;1~3=读取对应存档槽位 UserData_1/2/3 作为运行时数据)
    public int storyTestSaveSlot = 0;
    // 故事下拉选项缓存(不持久化，懒加载；配置重导后可点「刷新列表」重建)
    private GUIContent[] storyTestOptions;
    private long[] storyTestIds;
    // 清除存档故事数据的目标槽位(1~3;清除的是真实存档的 UserStory 拆分档,故不含 0 测试数据)
    public int storyTestClearSlot = 1;
    // 清除区状态显示文本(点「查询状态」或清除后刷新;null=未查询)
    private string storyTestClearStatus;
    // 删除指定故事的已播记录下拉索引(选项来自该槽位已播记录,槽位切换/查询状态后重建)
    public int storyTestRemoveSelectIndex = 0;
    // 删除指定故事的下拉选项缓存(不持久化;按槽位建,「查询状态」后构建)
    private GUIContent[] storyTestRemoveOptions;
    private long[] storyTestRemoveIds;

    // 奖励选择测试参数
    public RarityEnum rewardSelectRarity = RarityEnum.N;
    public int rewardSelectAddAttribute = 5;
    public int rewardSelectCrystalNum = 100;
    public int rewardSelectCreateEquipNum = 1;
    public int rewardSelectCreateItemNum = 3;
    public int rewardSelectNumMax = 1;
    public float rewardSelectEquipDemonLordRate = 0.1f;

    // 折叠状态
    private bool showFightSceneTest = true;
    private bool showCardTest = true;
    private bool showBaseSceneTest = true;
    private bool showRewardSelectTest = true;
    private bool showDoomCouncilTest = true;
    private bool showResearchTest = true;
    private bool showAbyssalBlessingTest = true;
    private bool showCreatureSacrificeTest = true;
    private bool showCreatureVatTest = true;
    private bool showCreatureJuicerTest = true;
    private bool showEffectTest = true;
    private bool showNormalGameTest = true;
    private bool showConversationTest = true;
    private bool showStoryTest = true;

    // 战斗场景测试折叠
    private bool showFightBasicSettings = true;
    private bool showFightEnemySettings = true;
    private bool showFightBuffSettings = true;
    private bool showFightFixedAttributeSettings = true;

    private const string PREFS_KEY_PREFIX = "GameTestEditor_";
    private const string FIGHT_SCENE_ID_KEY = PREFS_KEY_PREFIX + "fightSceneIdV3";
    private const string ENEMY_IDS_KEY = PREFS_KEY_PREFIX + "enemyIds";
    private const string ENEMY_IDS_COUNT_KEY = PREFS_KEY_PREFIX + "enemyIdsCount";
    private const string FIGHT_CARD_IDS_KEY = PREFS_KEY_PREFIX + "fightCardIds";
    private const string FIGHT_CARD_IDS_COUNT_KEY = PREFS_KEY_PREFIX + "fightCardIdsCount";
    // 旧版卡片生物ID为逗号分隔字符串的持久化key(仅用于一次性迁移到 fightCardIds 列表，迁移后删除)
    private const string LEGACY_FIGHT_CARD_ID_KEY = PREFS_KEY_PREFIX + "fightCardId";
    private const string ABYSSAL_BLESSING_TEST_IDS_KEY = PREFS_KEY_PREFIX + "abyssalBlessingTestIds";
    private const string ABYSSAL_BLESSING_TEST_IDS_COUNT_KEY = PREFS_KEY_PREFIX + "abyssalBlessingTestIdsCount";
    private const string ABYSSAL_BLESSING_FIGHT_TEST_KEY = PREFS_KEY_PREFIX + "abyssalBlessingFightTest";
    private const string ABYSSAL_BLESSING_FIGHT_TEST_COUNT_KEY = PREFS_KEY_PREFIX + "abyssalBlessingFightTestCount";
    private const string FIGHT_FIXED_ATTRIBUTE_KEY = PREFS_KEY_PREFIX + "fightFixedAttribute";
    private const string FIGHT_FIXED_ATTRIBUTE_COUNT_KEY = PREFS_KEY_PREFIX + "fightFixedAttributeCount";

    #region 战斗测试 BUFF 选项

    /// <summary>
    /// 用于搜索和预览的战斗测试 BUFF 配置。
    /// </summary>
    private sealed class FightBuffOption
    {
        public readonly long id;
        public readonly string name;
        public readonly string description;
        public readonly string remark;
        public readonly string label;
        public readonly string searchText;
        public readonly BuffTypeEnum type;
        public readonly int level;

        /// <summary>
        /// 记录已解析的名称和效果说明，并构建选择器所用的显示与搜索文本。
        /// </summary>
        public FightBuffOption(BuffInfoBean info, string name, string description, string remark)
        {
            id = info.id;
            type = info.GetBuffType();
            level = info.buff_level;
            this.name = name;
            this.description = description;
            this.remark = remark;
            label = $"{name} [{id.ToString(CultureInfo.InvariantCulture)}]";
            searchText = $"{label}\n{description}\n{remark}";
        }
    }

    /// <summary>
    /// 根据 BUFF 配置、中文表和前置条件构建按 ID 排序的选项。
    /// </summary>
    private static FightBuffOption[] BuildFightBuffOptions(BuffInfoBean[] rows, Dictionary<long, LanguageBean> language, BuffPreInfoBean[] conditions)
    {
        if (rows == null || rows.Length == 0)
            return Array.Empty<FightBuffOption>();

        var conditionTokens = new Dictionary<long, TextReplaceEnum>();
        if (conditions != null)
        {
            foreach (var condition in conditions)
            {
                TextReplaceEnum? token = condition?.class_entity switch
                {
                    nameof(BuffPreEntityForKillNum) => TextReplaceEnum.KillNum,
                    nameof(BuffPreEntityForUnderAttackDamage) => TextReplaceEnum.UnderAttackDamage,
                    nameof(BuffPreEntityForAttackDamage) => TextReplaceEnum.AttackDamage,
                    nameof(BuffPreEntityForHPRateLess) => TextReplaceEnum.HPRateLess,
                    nameof(BuffPreEntityForRegainHPReceived) => TextReplaceEnum.RegainHPReceived,
                    nameof(BuffPreEntityForRegainHPCast) => TextReplaceEnum.RegainHPCast,
                    nameof(BuffPreEntityForOnFieldTime) => TextReplaceEnum.OnFieldTime,
                    _ => null,
                };
                if (token.HasValue)
                    conditionTokens[condition.id] = token.Value;
            }
        }

        var options = new List<FightBuffOption>(rows.Length);
        foreach (var info in rows)
        {
            if (info == null || info.id <= 0)
                continue;

            language.TryGetValue(info.name, out var nameRow);
            language.TryGetValue(info.content, out var descriptionRow);
            string name = nameRow?.content;
            string description = descriptionRow?.content_1;
            string remark = info.remark;
            if (description?.Contains('{') == true || remark?.Contains('{') == true)
            {
                var replacements = GetFightBuffTextReplacements(info, conditionTokens);
                description = FormatFightBuffText(info.ApplyFixedEffectText(description), replacements);
                remark = FormatFightBuffText(info.ApplyFixedEffectText(remark), replacements);
            }

            if (string.IsNullOrWhiteSpace(name))
                name = string.IsNullOrWhiteSpace(remark) ? "未命名 BUFF" : remark;
            if (string.IsNullOrWhiteSpace(description))
                description = string.IsNullOrWhiteSpace(remark) ? "暂无效果说明" : remark;
            if (string.IsNullOrWhiteSpace(remark) || remark == description || remark == name)
                remark = null;

            options.Add(new FightBuffOption(info, name, description, remark));
        }

        options.Sort((left, right) => left.id.CompareTo(right.id));
        return options.ToArray();
    }

    /// <summary>
    /// 按测试战斗使用的配置值和前置条件补齐已知文本参数。
    /// </summary>
    private static Dictionary<TextReplaceEnum, string> GetFightBuffTextReplacements(BuffInfoBean info, Dictionary<long, TextReplaceEnum> conditionTokens)
    {
        var format = CultureInfo.InvariantCulture;
        var replacements = new Dictionary<TextReplaceEnum, string>
        {
            [TextReplaceEnum.Percentage] = MathUtil.GetPercentage(info.trigger_value_rate, 2).ToString(format),
            [TextReplaceEnum.TriggerChance] = MathUtil.GetPercentage(info.trigger_chance > 0 ? info.trigger_chance : 1f, 2).ToString(format),
            [TextReplaceEnum.Time_S] = Mathf.FloorToInt(info.trigger_time).ToString(format),
            [TextReplaceEnum.Value] = Mathf.FloorToInt(info.trigger_value).ToString(format),
        };

        if (BuffUtil.TryGetSecondaryRateMultiplier(info, out float multiplier))
        {
            float percentage = MathUtil.GetPercentage(Mathf.Abs(info.trigger_value_rate * multiplier), 2);
            replacements[TextReplaceEnum.PercentageSecondary] = percentage.ToString(format);
        }
        info.AddEventValueTextReplacements(replacements);

        if (conditionTokens.Count > 0)
        {
            try
            {
                var preInfo = info.GetPreInfo();
                if (preInfo != null)
                {
                    foreach (var condition in preInfo)
                    {
                        if (conditionTokens.TryGetValue(condition.Key, out var token))
                        {
                            replacements[token] = token == TextReplaceEnum.HPRateLess
                                ? MathUtil.GetPercentage(condition.Value, 2).ToString(format)
                                : Mathf.FloorToInt(condition.Value).ToString(format);
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException)
            {
                // 无法解析的 Mod 前置条件保留原占位符，仍可查看该条配置。
            }
        }

        return replacements;
    }

    /// <summary>
    /// 在编辑态替换预览模板中的已知参数，无需初始化游戏文本服务。
    /// </summary>
    private static string FormatFightBuffText(string template, Dictionary<TextReplaceEnum, string> replacements)
    {
        if (string.IsNullOrEmpty(template))
            return template;

        var text = new StringBuilder(template);
        foreach (var pair in replacements)
            text.Replace($"{{{pair.Key}}}", pair.Value);
        return text.ToString();
    }

    #endregion

    #region 测试参数持久化

    /// <summary>
    /// 启用面板时读取上次使用的测试参数。
    /// </summary>
    private void OnEnable()
    {
        LoadAllPreferences();
    }

    /// <summary>
    /// 关闭面板时保存当前测试参数。
    /// </summary>
    private void OnDisable()
    {
        SaveAllPreferences();
    }

    /// <summary>读取测试场景选择，并将旧偏好中的场景编号迁移到当前配置。</summary>
    private static int LoadFightSceneId()
    {
        if (EditorPrefs.HasKey(FIGHT_SCENE_ID_KEY))
            return EditorPrefs.GetInt(FIGHT_SCENE_ID_KEY);

        const string previousKey = PREFS_KEY_PREFIX + "fightSceneIdV2";
        int oldSceneId = EditorPrefs.HasKey(previousKey)
            ? EditorPrefs.GetInt(previousKey)
            : (int)FightSceneCfg.MigrateLegacySceneId(EditorPrefs.GetInt($"{PREFS_KEY_PREFIX}fightSceneId", 10001));
        return oldSceneId == 99999 ? 1 : oldSceneId;
    }

    /// <summary>
    /// 从编辑器偏好设置读取测试参数及敌人征服难度配置行 ID。
    /// </summary>
    private void LoadAllPreferences()
    {
        // 战斗测试模式
        fightTestMode = (FightTestModeEnum)EditorPrefs.GetInt(PREFS_KEY_PREFIX + "fightTestMode", 0);
        conquerTestWorldId = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "conquerTestWorldId", 1);
        conquerTestDifficultyLevel = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "conquerTestDifficultyLevel", 1);

        // 挑战100勇士测试参数
        challengeHundredTestRowSelectIndex = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "challengeHundredTestRowSelectIndex", 0);
        challengeHundredTestSaveSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "challengeHundredTestSaveSlot", 0), 0, 3);

        // 无尽模式测试参数
        infiniteTestRowSelectIndex = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "infiniteTestRowSelectIndex", 0);
        infiniteTestSaveSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "infiniteTestSaveSlot", 0), 0, 3);

        // 基础测试
        testDataCardNum = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "testDataCardNum", 20);
        fightSceneId = LoadFightSceneId();
        LoadFightCardIds();
        fightSceneRoadNum = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "fightSceneRoadNum", 1);
        fightSceneRoadLength = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "fightSceneRoadLength", 10);
        fightSceneAttackNum = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "fightSceneAttackNum", 2);
        fightSceneAttackDelay = EditorPrefs.GetFloat(PREFS_KEY_PREFIX + "fightSceneAttackDelay", 1);
        long.TryParse(EditorPrefs.GetString($"{PREFS_KEY_PREFIX}fightEnemyConquerDifficultyId", "0"), out fightEnemyConquerDifficultyId);
        fightDefenseCoreId = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "fightDefenseCoreId", 2001);
        fightDemonLordMP = EditorPrefs.GetFloat(PREFS_KEY_PREFIX + "fightDemonLordMP", 9999);

        // 生物相关
        creatureId = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "creatureId", 1);
        // Mod幻化药测试参数
        transformPotionTestSelectIndex = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "transformPotionTestSelectIndex", 0);
        npcInfoId = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "npcInfoId", 1010010001);

        // 攻击模式
        attackModeAttackTestId = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "attackModeAttackTestId", 0);
        attackModeDefenseTestId = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "attackModeDefenseTestId", 0);

        // BUFF 相关
        fightAttackSelfBuffSettings = LoadFightBuffSettings("buffSelfAttackTestId");
        fightDefenseSelfBuffSettings = LoadFightBuffSettings("buffSelfDefenseTestId");
        fightGlobalAttackBuffSettings = LoadFightBuffSettings("buffTestId", hasChance: true);

        // 深渊馈赠
        LoadAbyssalBlessingFightTestList();
        LoadAbyssalBlessingTestIds();

        // 防守方固定属性
        LoadFightFixedAttributes();

        // 终焉议会
        doomCouncilBillSelectIndex = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "doomCouncilBillSelectIndex", 0);
        doomCouncilTestSaveSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "doomCouncilTestSaveSlot", 0), 0, 3);

        // 奖励选择测试参数
        rewardSelectRarity = (RarityEnum)EditorPrefs.GetInt(PREFS_KEY_PREFIX + "rewardSelectRarity", 1);
        rewardSelectAddAttribute = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "rewardSelectAddAttribute", 5);
        rewardSelectCrystalNum = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "rewardSelectCrystalNum", 100);
        rewardSelectCreateEquipNum = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "rewardSelectCreateEquipNum", 1);
        rewardSelectCreateItemNum = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "rewardSelectCreateItemNum", 3);
        rewardSelectNumMax = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "rewardSelectNumMax", 1);
        rewardSelectEquipDemonLordRate = EditorPrefs.GetFloat(PREFS_KEY_PREFIX + "rewardSelectEquipDemonLordRate", 0.1f);

        // 献祭升级测试参数
        // 槽位范围已由 0~2 修正为 1~3，旧 EditorPrefs 可能残留 0/越界值，这里钳制到 1~3 防止 IntPopup 选不中
        sacrificeTestSaveSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "sacrificeTestSaveSlot", 1), 1, 3);
        sacrificeTestUseManualRate = EditorPrefs.GetBool(PREFS_KEY_PREFIX + "sacrificeTestUseManualRate", false);
        sacrificeTestManualRate = EditorPrefs.GetFloat(PREFS_KEY_PREFIX + "sacrificeTestManualRate", 1f);
        sacrificeTestSelectIndex = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "sacrificeTestSelectIndex", 0);

        // 魔物进阶测试参数
        creatureVatTestSaveSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "creatureVatTestSaveSlot", 1), 1, 3);
        creatureVatTestVatNum = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "creatureVatTestVatNum", CREATURE_VAT_TEST_VAT_NUM_MAX), CREATURE_VAT_TEST_VAT_NUM_MIN, CREATURE_VAT_TEST_VAT_NUM_MAX);
        creatureVatTestProgressLevel = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "creatureVatTestProgressLevel", CREATURE_VAT_TEST_PROGRESS_LEVEL_MAX), 0, CREATURE_VAT_TEST_PROGRESS_LEVEL_MAX);

        // 魔汁机测试参数
        juicerTestSaveSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "juicerTestSaveSlot", 1), 1, 3);
        juicerTestCreatureMax = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "juicerTestCreatureMax", JUICER_TEST_CREATURE_NUM_MAX), JUICER_TEST_CREATURE_NUM_MIN, JUICER_TEST_CREATURE_NUM_MAX);

        // 对话系统测试参数(NPC ID为long，10位id超int上限，用字符串持久化)
        long.TryParse(EditorPrefs.GetString(PREFS_KEY_PREFIX + "conversationTestNpcId", "0"), out conversationTestNpcId);
        conversationTestNpcSelectIndex = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "conversationTestNpcSelectIndex", 0);
        conversationTestContent = EditorPrefs.GetString(PREFS_KEY_PREFIX + "conversationTestContent", "魔王大人，欢迎回来！");

        // 故事演出测试参数(故事ID为long,用字符串持久化)
        long.TryParse(EditorPrefs.GetString(PREFS_KEY_PREFIX + "storyTestId", "0"), out storyTestId);
        storyTestSelectIndex = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "storyTestSelectIndex", 0);
        storyTestSaveSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "storyTestSaveSlot", 0), 0, 3);
        // 清除存档故事数据槽位钳制到 1~3(同 sacrificeTestSaveSlot,防止旧 EditorPrefs 残留越界值)
        storyTestClearSlot = Mathf.Clamp(EditorPrefs.GetInt(PREFS_KEY_PREFIX + "storyTestClearSlot", 1), 1, 3);

        // 敌人 IDs
        LoadEnemyIds();
    }

    /// <summary>
    /// 保存测试参数及敌人征服难度配置行 ID 到编辑器偏好设置。
    /// </summary>
    private void SaveAllPreferences()
    {
        // 战斗测试模式
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "fightTestMode", (int)fightTestMode);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "conquerTestWorldId", (int)conquerTestWorldId);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "conquerTestDifficultyLevel", conquerTestDifficultyLevel);

        // 挑战100勇士测试参数
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "challengeHundredTestRowSelectIndex", challengeHundredTestRowSelectIndex);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "challengeHundredTestSaveSlot", challengeHundredTestSaveSlot);

        // 无尽模式测试参数
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "infiniteTestRowSelectIndex", infiniteTestRowSelectIndex);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "infiniteTestSaveSlot", infiniteTestSaveSlot);

        // 基础测试
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "testDataCardNum", testDataCardNum);
        EditorPrefs.SetInt(FIGHT_SCENE_ID_KEY, fightSceneId);
        SaveFightCardIds();
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "fightSceneRoadNum", fightSceneRoadNum);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "fightSceneRoadLength", fightSceneRoadLength);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "fightSceneAttackNum", fightSceneAttackNum);
        EditorPrefs.SetFloat(PREFS_KEY_PREFIX + "fightSceneAttackDelay", fightSceneAttackDelay);
        EditorPrefs.SetString($"{PREFS_KEY_PREFIX}fightEnemyConquerDifficultyId", fightEnemyConquerDifficultyId.ToString());
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "fightDefenseCoreId", fightDefenseCoreId);
        EditorPrefs.SetFloat(PREFS_KEY_PREFIX + "fightDemonLordMP", fightDemonLordMP);

        // 生物相关
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "creatureId", creatureId);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "npcInfoId", npcInfoId);
        // Mod幻化药测试参数
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "transformPotionTestSelectIndex", transformPotionTestSelectIndex);

        // 攻击模式
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "attackModeAttackTestId", attackModeAttackTestId);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "attackModeDefenseTestId", attackModeDefenseTestId);

        // BUFF 相关
        SaveFightBuffSettings("buffSelfAttackTestId", fightAttackSelfBuffSettings);
        SaveFightBuffSettings("buffSelfDefenseTestId", fightDefenseSelfBuffSettings);
        SaveFightBuffSettings("buffTestId", fightGlobalAttackBuffSettings, hasChance: true);

        // 深渊馈赠
        SaveAbyssalBlessingFightTestList();
        SaveAbyssalBlessingTestIds();

        // 防守方固定属性
        SaveFightFixedAttributes();

        // 终焉议会
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "doomCouncilBillSelectIndex", doomCouncilBillSelectIndex);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "doomCouncilTestSaveSlot", doomCouncilTestSaveSlot);

        // 奖励选择测试参数
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "rewardSelectRarity", (int)rewardSelectRarity);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "rewardSelectAddAttribute", rewardSelectAddAttribute);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "rewardSelectCrystalNum", rewardSelectCrystalNum);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "rewardSelectCreateEquipNum", rewardSelectCreateEquipNum);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "rewardSelectCreateItemNum", rewardSelectCreateItemNum);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "rewardSelectNumMax", rewardSelectNumMax);
        EditorPrefs.SetFloat(PREFS_KEY_PREFIX + "rewardSelectEquipDemonLordRate", rewardSelectEquipDemonLordRate);

        // 献祭升级测试参数
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "sacrificeTestSaveSlot", sacrificeTestSaveSlot);
        EditorPrefs.SetBool(PREFS_KEY_PREFIX + "sacrificeTestUseManualRate", sacrificeTestUseManualRate);
        EditorPrefs.SetFloat(PREFS_KEY_PREFIX + "sacrificeTestManualRate", sacrificeTestManualRate);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "sacrificeTestSelectIndex", sacrificeTestSelectIndex);

        // 魔物进阶测试参数
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "creatureVatTestSaveSlot", creatureVatTestSaveSlot);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "creatureVatTestVatNum", creatureVatTestVatNum);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "creatureVatTestProgressLevel", creatureVatTestProgressLevel);

        // 魔汁机测试参数
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "juicerTestSaveSlot", juicerTestSaveSlot);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "juicerTestCreatureMax", juicerTestCreatureMax);

        // 对话系统测试参数
        EditorPrefs.SetString(PREFS_KEY_PREFIX + "conversationTestNpcId", conversationTestNpcId.ToString());
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "conversationTestNpcSelectIndex", conversationTestNpcSelectIndex);
        EditorPrefs.SetString(PREFS_KEY_PREFIX + "conversationTestContent", conversationTestContent);

        // 故事演出测试参数
        EditorPrefs.SetString(PREFS_KEY_PREFIX + "storyTestId", storyTestId.ToString());
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "storyTestSelectIndex", storyTestSelectIndex);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "storyTestSaveSlot", storyTestSaveSlot);
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "storyTestClearSlot", storyTestClearSlot);

        // 敌人 IDs
        SaveEnemyIds();
    }

    /// <summary>
    /// 从原有偏好键读取逗号分隔的自身 BUFF 或由 &amp; 分隔的全局攻击 BUFF 及概率。
    /// </summary>
    private static List<FightBuffTestItem> LoadFightBuffSettings(string key, bool hasChance = false)
    {
        var settings = new List<FightBuffTestItem>();
        string saved = EditorPrefs.GetString($"{PREFS_KEY_PREFIX}{key}", "");
        foreach (string entry in saved.Split(hasChance ? '&' : ','))
        {
            string[] parts = entry.Split(':');
            if (!long.TryParse(parts[0], out long id) || id <= 0)
                continue;

            var item = new FightBuffTestItem { id = id };
            if (hasChance && parts.Length == 2 &&
                (float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float chance) ||
                 float.TryParse(parts[1], NumberStyles.Float, CultureInfo.CurrentCulture, out chance)))
            {
                item.chance = chance;
            }
            settings.Add(item);
        }
        return settings;
    }

    /// <summary>
    /// 用原有偏好键和字符串格式持久化所选 BUFF ID 及全局攻击 BUFF 概率。
    /// </summary>
    private static void SaveFightBuffSettings(string key, List<FightBuffTestItem> settings, bool hasChance = false)
    {
        var entries = new string[settings.Count];
        for (int i = 0; i < settings.Count; i++)
        {
            var item = settings[i];
            entries[i] = hasChance
                ? $"{item.id}:{item.chance.ToString(CultureInfo.InvariantCulture)}"
                : item.id.ToString(CultureInfo.InvariantCulture);
        }
        EditorPrefs.SetString($"{PREFS_KEY_PREFIX}{key}", string.Join(hasChance ? '&' : ',', entries));
    }

    #endregion

    private void SaveEnemyIds()
    {
        EditorPrefs.SetInt(ENEMY_IDS_COUNT_KEY, enemyIds.Count);
        for (int i = 0; i < enemyIds.Count; i++)
        {
            EditorPrefs.SetInt(ENEMY_IDS_KEY + "_" + i, (int)enemyIds[i]);
        }
    }

    private void LoadEnemyIds()
    {
        int count = EditorPrefs.GetInt(ENEMY_IDS_COUNT_KEY, 1);
        enemyIds.Clear();
        for (int i = 0; i < count; i++)
        {
            long id = EditorPrefs.GetInt(ENEMY_IDS_KEY + "_" + i, 1010010001);
            enemyIds.Add(id);
        }
    }

    private void SaveFightCardIds()
    {
        EditorPrefs.SetInt(FIGHT_CARD_IDS_COUNT_KEY, fightCardIds.Count);
        for (int i = 0; i < fightCardIds.Count; i++)
        {
            EditorPrefs.SetInt(FIGHT_CARD_IDS_KEY + "_" + i, (int)fightCardIds[i]);
        }
    }

    /// <summary>
    /// 加载卡片生物ID列表；旧版逗号分隔字符串(fightCardId)存在时一次性迁移到列表并删除旧key
    /// </summary>
    private void LoadFightCardIds()
    {
        if (EditorPrefs.HasKey(LEGACY_FIGHT_CARD_ID_KEY))
        {
            var legacyIds = EditorPrefs.GetString(LEGACY_FIGHT_CARD_ID_KEY, "").SplitForArrayLong(',');
            fightCardIds.Clear();
            fightCardIds.AddRange(legacyIds);
            if (fightCardIds.Count == 0) fightCardIds.Add(2002);
            EditorPrefs.DeleteKey(LEGACY_FIGHT_CARD_ID_KEY);
            return;
        }
        int count = EditorPrefs.GetInt(FIGHT_CARD_IDS_COUNT_KEY, 1);
        fightCardIds.Clear();
        for (int i = 0; i < count; i++)
        {
            long id = EditorPrefs.GetInt(FIGHT_CARD_IDS_KEY + "_" + i, 2002);
            fightCardIds.Add(id);
        }
    }

    private void SaveAbyssalBlessingTestIds()
    {
        EditorPrefs.SetInt(ABYSSAL_BLESSING_TEST_IDS_COUNT_KEY, abyssalBlessingTestIds.Count);
        for (int i = 0; i < abyssalBlessingTestIds.Count; i++)
        {
            EditorPrefs.SetInt(ABYSSAL_BLESSING_TEST_IDS_KEY + "_" + i, (int)abyssalBlessingTestIds[i]);
        }
    }

    private void LoadAbyssalBlessingTestIds()
    {
        int count = EditorPrefs.GetInt(ABYSSAL_BLESSING_TEST_IDS_COUNT_KEY, 0);
        abyssalBlessingTestIds.Clear();
        for (int i = 0; i < count; i++)
        {
            long id = EditorPrefs.GetInt(ABYSSAL_BLESSING_TEST_IDS_KEY + "_" + i, 0);
            abyssalBlessingTestIds.Add(id);
        }
    }

    /// <summary>
    /// 持久化战斗测试的深渊馈赠列表(族根id用字符串存储，避免10位id强转int溢出)
    /// </summary>
    private void SaveAbyssalBlessingFightTestList()
    {
        EditorPrefs.SetInt(ABYSSAL_BLESSING_FIGHT_TEST_COUNT_KEY, abyssalBlessingFightTestList.Count);
        for (int i = 0; i < abyssalBlessingFightTestList.Count; i++)
        {
            EditorPrefs.SetString(ABYSSAL_BLESSING_FIGHT_TEST_KEY + "_id_" + i, abyssalBlessingFightTestList[i].familyRootId.ToString());
            EditorPrefs.SetInt(ABYSSAL_BLESSING_FIGHT_TEST_KEY + "_lv_" + i, abyssalBlessingFightTestList[i].level);
        }
    }

    private void LoadAbyssalBlessingFightTestList()
    {
        int count = EditorPrefs.GetInt(ABYSSAL_BLESSING_FIGHT_TEST_COUNT_KEY, 0);
        abyssalBlessingFightTestList.Clear();
        for (int i = 0; i < count; i++)
        {
            string idStr = EditorPrefs.GetString(ABYSSAL_BLESSING_FIGHT_TEST_KEY + "_id_" + i, "0");
            long.TryParse(idStr, out long familyRootId);
            int level = EditorPrefs.GetInt(ABYSSAL_BLESSING_FIGHT_TEST_KEY + "_lv_" + i, 1);
            abyssalBlessingFightTestList.Add(new AbyssalBlessingFightTestItem { familyRootId = familyRootId, level = level });
        }
    }

    /// <summary>
    /// 持久化战斗测试的防守方固定属性列表(属性类型存 int，固定值存 float)
    /// </summary>
    private void SaveFightFixedAttributes()
    {
        EditorPrefs.SetInt(FIGHT_FIXED_ATTRIBUTE_COUNT_KEY, fightFixedAttributes.Count);
        for (int i = 0; i < fightFixedAttributes.Count; i++)
        {
            EditorPrefs.SetInt(FIGHT_FIXED_ATTRIBUTE_KEY + "_attr_" + i, (int)fightFixedAttributes[i].attributeType);
            EditorPrefs.SetFloat(FIGHT_FIXED_ATTRIBUTE_KEY + "_value_" + i, fightFixedAttributes[i].value);
        }
    }

    private void LoadFightFixedAttributes()
    {
        int count = EditorPrefs.GetInt(FIGHT_FIXED_ATTRIBUTE_COUNT_KEY, 0);
        fightFixedAttributes.Clear();
        for (int i = 0; i < count; i++)
        {
            int attributeType = EditorPrefs.GetInt(FIGHT_FIXED_ATTRIBUTE_KEY + "_attr_" + i, (int)CreatureAttributeTypeEnum.HP);
            float value = EditorPrefs.GetFloat(FIGHT_FIXED_ATTRIBUTE_KEY + "_value_" + i, 100);
            fightFixedAttributes.Add(new FightFixedAttributeItem { attributeType = (CreatureAttributeTypeEnum)attributeType, value = value });
        }
    }
}
