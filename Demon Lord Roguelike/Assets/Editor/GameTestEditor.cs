using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Spine.Unity;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using static ExcelUtil;

[CustomEditor(typeof(LauncherTest))]
public partial class GameTestEditor : Editor
{
    #region 测试面板

    LauncherTest launcher;

    /// <summary>绘制当前测试类型的设置，切换运行状态时暂停接收新的测试请求。</summary>
    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();
        launcher = (LauncherTest)target;

        DrawTitleHeader();
        if (EditorApplication.isPlayingOrWillChangePlaymode != EditorApplication.isPlaying ||
            pendingTest != null || (Application.isPlaying && !launcher.didStart))
        {
            EditorGUILayout.HelpBox("正在切换运行状态或初始化测试环境…", MessageType.Info);
            return;
        }

        EditorGUI.BeginChangeCheck();

        switch (launcher.testSceneType)
        {
            case TestSceneTypeEnum.FightSceneTest:
                DrawFightSceneTest();
                break;
            case TestSceneTypeEnum.CardTest:
                DrawCardTest();
                break;
            case TestSceneTypeEnum.Base:
                DrawBaseTest();
                break;
            case TestSceneTypeEnum.RewardSelect:
                DrawRewardSelectTest();
                break;
            case TestSceneTypeEnum.DoomCouncil:
                DrawDoomCouncilTest();
                break;
            case TestSceneTypeEnum.ResearchUI:
                DrawResearchTest();
                break;
            case TestSceneTypeEnum.AbyssalBlessing:
                DrawAbyssalBlessingTest();
                break;
            case TestSceneTypeEnum.CreatureSacrifice:
                DrawCreatureSacrificeTest();
                break;
            case TestSceneTypeEnum.CreatureVat:
                DrawCreatureVatTest();
                break;
            case TestSceneTypeEnum.CreatureJuicer:
                DrawCreatureJuicerTest();
                break;
            case TestSceneTypeEnum.EffectTest:
                DrawEffectTest();
                break;
            case TestSceneTypeEnum.ConversationTest:
                DrawConversationTest();
                break;
            case TestSceneTypeEnum.StoryTest:
                DrawStoryTest();
                break;
            case TestSceneTypeEnum.NormalGame:
                DrawNormalGameTest();
                break;
        }

        DrawGlobalTest();

        if (EditorGUI.EndChangeCheck())
        {
            SaveAllPreferences();
        }
    }
    
    /// <summary>保留尚未接入具体测试逻辑的通用按钮。</summary>
    private void DrawGlobalTest()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("🔧 全局通用测试", EditorStyles.boldLabel);
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.8f, 0.6f, 0.2f);
        using (new EditorGUI.DisabledScope(true))
        {
            GUILayout.Button(new GUIContent("▶️ 执行通用测试", "尚未配置通用测试内容"), GUILayout.Height(30));
        }

        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);
    }

    /// <summary>提示编辑模式下可以直接启动测试。</summary>
    private void DrawTitleHeader()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("🎮 游戏测试工具", EditorStyles.boldLabel);
        if (!Application.isPlaying)
            EditorGUILayout.HelpBox("直接点击测试按钮即可进入 Play 并启动所选测试。", MessageType.None);
        EditorGUILayout.Space(5);
    }

    #endregion

    #region 一键启动测试

    private const string PendingTestKey = "GameTestEditor.PendingTest";
    private static TestRequest pendingTest;
    private static LauncherTest pendingLauncher;

    /// <summary>仅保存点击时选定的入口和参数，不跨域保留 Inspector、场景对象或运行时数据。</summary>
    private sealed class TestRequest
    {
        public string launcherId;
        public TestSceneTypeEnum type;
        public FightTestModeEnum fightMode;
        public FightSettings fight;
        public long worldId;
        public int difficulty;
        public long challengeRowId;
        public int saveSlot;
        public int creatureId;
        public long npcId;
        public int? potionIndex;
        public RewardSelectTestData reward;
        public long billId;
        public bool allFixed;
        public List<long> blessingIds;
        public string creatureUUId;
        public bool useManualRate;
        public float manualRate;
        public int vatNum;
        public int progressLevel;
        public int juicerCreatureMax;
        public string conversation;
        public long storyId;
    }

    /// <summary>运行中立即执行，编辑模式下暂存本次点击，交给同一场景中的启动器执行。</summary>
    private void StartTest(TestRequest request = null)
    {
        request ??= new TestRequest();
        request.type = launcher.testSceneType;
        request.fightMode = fightTestMode;
        if (Application.isPlaying)
        {
            RunTest(launcher, request);
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode || pendingTest != null)
            return;
        if (!launcher.enabled || !launcher.gameObject.activeInHierarchy ||
            !launcher.gameObject.scene.isLoaded || EditorUtility.IsPersistent(launcher))
        {
            EditorUtility.DisplayDialog("无法启动测试", "请在当前场景中选择并启用 LauncherTest。", "确定");
            return;
        }
        if (string.IsNullOrEmpty(launcher.gameObject.scene.path))
        {
            EditorUtility.DisplayDialog("无法定位测试启动器", "请先保存新场景，再点击测试按钮。", "确定");
            return;
        }

        SaveAllPreferences();
        request.launcherId = GlobalObjectId.GetGlobalObjectIdSlow(launcher).ToString();
        SessionState.SetString(PendingTestKey, JsonConvert.SerializeObject(request));
        WaitForTestLauncher(request);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>脚本域重载后恢复一次性请求。普通 Play 没有请求时不注册轮询。</summary>
    [InitializeOnLoadMethod]
    private static void RestorePendingTest()
    {
        string json = SessionState.GetString(PendingTestKey, string.Empty);
        if (string.IsNullOrEmpty(json))
            return;

        try
        {
            WaitForTestLauncher(JsonConvert.DeserializeObject<TestRequest>(json));
        }
        catch (JsonException exception)
        {
            ClearPendingTest();
            Debug.LogException(exception);
        }
    }

    /// <summary>仅在等待本次启动时监听 Play 切换和启动器的初始化状态。</summary>
    private static void WaitForTestLauncher(TestRequest request)
    {
        pendingTest = request;
        EditorApplication.playModeStateChanged += OnTestPlayModeChanged;
        EditorApplication.update += TryRunPendingTest;
    }

    /// <summary>进入 Play 后定位场景中的启动器，停止或取消时丢弃未执行的请求。</summary>
    private static void OnTestPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
        {
            ClearPendingTest();
            return;
        }
        if (state != PlayModeStateChange.EnteredPlayMode || pendingTest == null)
            return;

        if (GlobalObjectId.TryParse(pendingTest.launcherId, out var id))
            pendingLauncher = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as LauncherTest;
        if (pendingLauncher == null)
        {
            ClearPendingTest();
            Debug.LogError("无法启动测试，请确认运行场景中存在所选 LauncherTest。");
        }
    }

    /// <summary>等待目标启动器的 Start 完成，先清请求再构造依赖游戏环境的测试数据。</summary>
    private static void TryRunPendingTest()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode || pendingTest == null)
        {
            ClearPendingTest();
            return;
        }
        if (ReferenceEquals(pendingLauncher, null) || !EditorApplication.isPlaying || !Application.isPlaying)
            return;

        if (pendingLauncher == null || !pendingLauncher.isActiveAndEnabled)
        {
            ClearPendingTest();
            Debug.LogError("无法启动测试，请确认运行场景中存在并启用了所选 LauncherTest。");
            return;
        }
        if (!pendingLauncher.didStart)
            return;

        var request = pendingTest;
        var targetLauncher = pendingLauncher;
        ClearPendingTest();
        RunTest(targetLauncher, request);
    }

    /// <summary>移除等待回调和跨域状态，防止下一次 Play 重复执行。</summary>
    private static void ClearPendingTest()
    {
        EditorApplication.update -= TryRunPendingTest;
        EditorApplication.playModeStateChanged -= OnTestPlayModeChanged;
        SessionState.EraseString(PendingTestKey);
        pendingLauncher = null;
        pendingTest = null;
    }

    /// <summary>两个启动路径共用同一套运行时入口，保留同一面板中不同按钮的行为。</summary>
    private static void RunTest(LauncherTest launcher, TestRequest request)
    {
        switch (request.type)
        {
            case TestSceneTypeEnum.FightSceneTest:
                RunFightTest(launcher, request);
                break;
            case TestSceneTypeEnum.CardTest:
                if (request.potionIndex.HasValue)
                {
                    var potions = GetTransformPotions();
                    int index = Mathf.Clamp(request.potionIndex.Value, 0, potions.Count);
                    launcher.StartForTransformPotionTest(index == 0 ? 0 : potions[index - 1].id);
                }
                else
                    launcher.StartForCreatureCardEditor(request.creatureId, request.npcId);
                break;
            case TestSceneTypeEnum.Base:
                var creature = new CreatureBean(request.creatureId);
                creature.AddSkinForBase();
                launcher.StartForBaseTest(creature);
                break;
            case TestSceneTypeEnum.RewardSelect:
                launcher.StartForRewardSelect(request.reward);
                break;
            case TestSceneTypeEnum.DoomCouncil:
                if (request.allFixed)
                    launcher.StartForDoomCouncilAllFixed(request.billId, request.saveSlot);
                else
                    launcher.StartForDoomCouncil(request.billId, request.saveSlot);
                break;
            case TestSceneTypeEnum.ResearchUI:
                launcher.StartForResearchUI();
                break;
            case TestSceneTypeEnum.AbyssalBlessing:
                launcher.StartForAbyssalBlessingUI(request.blessingIds);
                break;
            case TestSceneTypeEnum.CreatureSacrifice:
                launcher.StartForCreatureSacrificeTest(request.saveSlot, request.creatureUUId, request.useManualRate, request.manualRate);
                break;
            case TestSceneTypeEnum.CreatureVat:
                launcher.StartForCreatureVatTest(request.saveSlot, request.vatNum, request.progressLevel);
                break;
            case TestSceneTypeEnum.CreatureJuicer:
                launcher.StartForCreatureJuicerTest(request.saveSlot, request.juicerCreatureMax);
                break;
            case TestSceneTypeEnum.EffectTest:
                launcher.StartForEffectTest();
                break;
            case TestSceneTypeEnum.ConversationTest:
                launcher.StartForConversationTest(request.npcId, request.conversation);
                break;
            case TestSceneTypeEnum.StoryTest:
                launcher.StartForStoryTest(request.storyId, request.saveSlot);
                break;
            case TestSceneTypeEnum.NormalGame:
                launcher.StartForNormalGame();
                break;
        }
    }

    /// <summary>按点击时的战斗子模式启动，场景编辑沿用原快照流程。</summary>
    private static void RunFightTest(LauncherTest launcher, TestRequest request)
    {
        switch (request.fightMode)
        {
            case FightTestModeEnum.ConquerBoss:
                launcher.StartForConquerBossTest(request.worldId, request.difficulty);
                break;
            case FightTestModeEnum.ChallengeHundred:
                launcher.StartForChallengeHundredTest(request.challengeRowId, request.saveSlot);
                break;
            case FightTestModeEnum.Infinite:
                launcher.StartForInfiniteTest(request.worldId, request.difficulty, request.saveSlot);
                break;
            default:
                launcher.StartForFightSceneTest(GetTestData(request.fight, request.fightMode));
                if (request.fightMode == FightTestModeEnum.SceneEdit)
                    BeginSceneEditSession();
                break;
        }
    }

    #endregion

    #region 战斗测试设置

    /// <summary>
    /// 绘制战斗测试模式及其配置，场景编辑的下拉列表额外标明各场景是否已加入正式战斗。
    /// </summary>
    private void DrawFightSceneTest()
    {
        showFightSceneTest = EditorGUILayout.Foldout(showFightSceneTest, "⚔️ 战斗场景测试", true);
        if (!showFightSceneTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        // 战斗测试模式选择
        EditorGUILayout.BeginVertical("box");
        fightTestMode = (FightTestModeEnum)EditorGUILayout.EnumPopup(new GUIContent("战斗测试模式", "普通模式=自定义场景/敌人/BUFF的战斗；征服模式BOSS关=指定世界与难度直接进入征服BOSS关；单体测试模式=道路长度10/道路数量1/进攻生物数量1/进攻间隔1固定不显示，其余同普通模式；挑战100勇士=下拉选配置行+存档槽位，冻结该行直接进入挑战100勇士战斗(测试模拟不落盘)；无尽模式=下拉选配置行(世界+难度)+存档槽位，冻结该难度直接进入无尽战斗(测试模拟不落盘)；场景编辑=配置同普通模式，开始后可在运行中编辑战斗场景并保存回场景预制/还原"), fightTestMode);
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(5);

        // 征服模式BOSS关：单独的简化配置，直接进入征服BOSS关
        if (fightTestMode == FightTestModeEnum.ConquerBoss)
        {
            DrawFightSceneTestConquerBoss();
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(10);
            return;
        }

        // 挑战100勇士：下拉选配置行+存档槽位，冻结该行直接进入挑战100勇士战斗
        if (fightTestMode == FightTestModeEnum.ChallengeHundred)
        {
            DrawFightSceneTestChallengeHundred();
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(10);
            return;
        }

        // 无尽模式：下拉选配置行(世界+难度)+存档槽位，冻结该难度直接进入无尽战斗
        if (fightTestMode == FightTestModeEnum.Infinite)
        {
            DrawFightSceneTestInfinite();
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(10);
            return;
        }

        // 运行按钮(单体测试模式/场景编辑模式与普通模式共用同一进入逻辑，仅按钮文案区分)
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        string startFightBtnText = fightTestMode == FightTestModeEnum.SingleUnit ? "▶️ 开始单体测试"
            : fightTestMode == FightTestModeEnum.SceneEdit ? "▶️ 开始场景编辑测试"
            : "▶️ 开始战斗测试";
        if (GUILayout.Button(startFightBtnText, GUILayout.Height(30)))
            StartTest(new TestRequest { fight = CaptureFightSettings() });
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);

        // 基础设置
        showFightBasicSettings = EditorGUILayout.Foldout(showFightBasicSettings, "📋 基础设置", true);
        if (showFightBasicSettings)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.BeginVertical("box");
            testDataCardNum = EditorGUILayout.IntField(new GUIContent("卡片数量", "初始生成的卡片数量"), testDataCardNum);
            //战斗场景下拉选项懒加载([id] 备注名，首项"(手动输入)"占位)
            EnsureFightSceneOptions();
            EditorGUILayout.BeginHorizontal();
            if (fightSceneOptions == null || fightSceneOptions.Length == 0)
            {
                //配置读取失败时回退手动输入
                fightSceneId = EditorGUILayout.IntField(new GUIContent("测试场景 ID", "战斗场景的 ID(FightScene.id)"), fightSceneId);
            }
            else
            {
                //下拉选择：当前ID不在选项中时回落到首项"(手动输入)"占位(不覆盖原值)，选中有效项后覆盖 fightSceneId
                int sceneSelectIndex = Array.IndexOf(fightSceneIds, (long)fightSceneId);
                if (sceneSelectIndex < 0) sceneSelectIndex = 0;
                string sceneTip = fightTestMode == FightTestModeEnum.SceneEdit
                    ? "征服普通关、征服 BOSS 关、挑战 100 勇士或无尽模式配置中使用的场景标为【已加入】。重导配置后点击右侧刷新。"
                    : "从 FightScene 配置表选择战斗场景；当前 ID 不在配置中时显示「(手动输入)」占位，不会覆盖原值";
                sceneSelectIndex = EditorGUILayout.Popup(new GUIContent("测试场景", sceneTip), sceneSelectIndex, fightSceneOptions);
                if (sceneSelectIndex > 0) fightSceneId = (int)fightSceneIds[sceneSelectIndex];
            }
            if (GUILayout.Button("🔄", GUILayout.Width(30)))
            {
                //配置重导后清空选项缓存，下次绘制时重建
                fightSceneOptions = null;
                //Cfg 的 static 缓存只加载一次(不随 JSON 重导失效)，需一并清掉才能读到新行
                ClearCfgBaseStaticCache(typeof(FightSceneCfg));
                if (fightTestMode == FightTestModeEnum.SceneEdit)
                {
                    ClearCfgBaseStaticCache(typeof(FightTypeConquerInfoCfg));
                    ClearCfgBaseStaticCache(typeof(FightTypeChallengeHundredInfoCfg));
                    ClearCfgBaseStaticCache(typeof(FightTypeInfiniteInfoCfg));
                }
            }
            if (GUILayout.Button("📂 场景表", GUILayout.Width(80)))
            {
                string scenePath = Path.Combine(Application.dataPath, "Data/Excel/excel_fight_scene[战斗场景].xlsx");
                if (File.Exists(scenePath))
                {
                    Application.OpenURL("file:///" + scenePath.Replace("\\", "/"));
                }
                else
                {
                    EditorUtility.DisplayDialog("文件未找到", $"找不到战斗场景配置表:\n{scenePath}", "确定");
                }
            }
            EditorGUILayout.EndHorizontal();
            if (fightSceneOptions == null || fightSceneOptions.Length == 0)
            {
                EditorGUILayout.HelpBox("未读取到战斗场景配置，已回退为手动输入；请检查配置表导出或点「🔄」刷新。", MessageType.Warning);
            }
            // 卡片生物ID列表(手动输入 + 下拉选择已有生物)
            DrawFightCardIdList("卡片生物 IDs");
            fightDefenseCoreId = EditorGUILayout.IntField(new GUIContent("魔王生物 ID", "防守核心(魔王)的生物 ID，默认 2001 骷髅战士"), fightDefenseCoreId);
            fightDemonLordMP = EditorGUILayout.FloatField(new GUIContent("魔王蓝量", "战斗开始时魔王的当前魔力值(同时会把魔力上限提升到不低于该值)，默认 9999"), fightDemonLordMP);
            // 单体测试模式下道路数量/道路长度为固定值，不显示
            if (fightTestMode != FightTestModeEnum.SingleUnit)
            {
                fightSceneRoadNum = EditorGUILayout.IntField(new GUIContent("道路数量", "战斗场景的道路数量"), fightSceneRoadNum);
                fightSceneRoadLength = EditorGUILayout.IntField(new GUIContent("道路长度", "每条道路的长度"), fightSceneRoadLength);
            }
            EditorGUILayout.EndVertical();
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // 敌人设置
        showFightEnemySettings = EditorGUILayout.Foldout(showFightEnemySettings, "👹 敌人设置", true);
        if (showFightEnemySettings)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.BeginVertical("box");
            DrawFightEnemyConquerDifficulty();
            // 单体测试模式下进攻生物数量/进攻间隔为固定值，不显示
            if (fightTestMode != FightTestModeEnum.SingleUnit)
            {
                fightSceneAttackNum = EditorGUILayout.IntField(new GUIContent("进攻生物数量", "每波进攻的生物数量"), fightSceneAttackNum);
                fightSceneAttackDelay = EditorGUILayout.FloatField(new GUIContent("进攻间隔", "进攻波次之间的延迟时间"), fightSceneAttackDelay);
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("进攻生物 IDs （NPCID）", EditorStyles.boldLabel);
            if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
            {
                //配置重导后清空选项缓存，下次绘制时重建
                fightEnemyNpcOptions = null;
                //Cfg 的 static 缓存只加载一次(不随 JSON 重导失效)，需一并清掉才能读到新行
                ClearCfgBaseStaticCache(typeof(NpcInfoCfg));
            }
            EditorGUILayout.EndHorizontal();

            //进攻生物NPC下拉选项懒加载(id + 中文名，首项"(手动输入)"占位)
            EnsureFightEnemyNpcOptions();
            if (fightEnemyNpcOptions == null || fightEnemyNpcOptions.Length == 0)
            {
                EditorGUILayout.HelpBox("未读取到 NPC 配置，请检查配置表导出或点「刷新列表」。", MessageType.Warning);
            }
            else
            {
                DrawIdListWithDropdown(enemyIds, "敌人", fightEnemyNpcOptions, fightEnemyNpcIds);
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("📂 NPC配置表", GUILayout.Width(100)))
            {
                string path = Path.Combine(Application.dataPath, "Data/Excel/excel_npc_info[NPC信息].xlsx");
                if (File.Exists(path))
                {
                    Application.OpenURL("file:///" + path.Replace("\\", "/"));
                }
                else
                {
                    EditorUtility.DisplayDialog("文件未找到", $"找不到 NPC 配置表:\n{path}", "确定");
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // BUFF 设置
        showFightBuffSettings = EditorGUILayout.Foldout(showFightBuffSettings, "✨ BUFF 设置", true);
        if (showFightBuffSettings)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.BeginVertical("box");
            attackModeAttackTestId = EditorGUILayout.IntField(new GUIContent("进攻方攻击模块 ID", "进攻方使用的攻击模块测试 ID"), attackModeAttackTestId);
            attackModeDefenseTestId = EditorGUILayout.IntField(new GUIContent("防守方攻击模块 ID", "防守方使用的攻击模块测试 ID"), attackModeDefenseTestId);

            EditorGUILayout.Space(5);
            DrawFightBuffSettings();
            DrawFightAbyssalBlessingSettings();
            EditorGUILayout.EndVertical();
            EditorGUI.indentLevel--;
        }

        EditorGUILayout.Space(5);

        // 防守方固定属性设置
        showFightFixedAttributeSettings = EditorGUILayout.Foldout(showFightFixedAttributeSettings, "🛡️ 防守方固定属性", true);
        if (showFightFixedAttributeSettings)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.BeginVertical("box");
            DrawFightFixedAttributeSettings();
            EditorGUILayout.EndVertical();
            EditorGUI.indentLevel--;
        }

        // 场景编辑会话区(保存场景编辑/还原场景按钮，仅场景编辑模式显示)
        if (fightTestMode == FightTestModeEnum.SceneEdit)
        {
            DrawSceneEditSession();
        }

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 绘制敌人征服难度下拉，并提供配置重导后的刷新入口。
    /// </summary>
    private void DrawFightEnemyConquerDifficulty()
    {
        EnsureFightEnemyConquerDifficultyOptions();
        int currentIndex = Array.IndexOf(fightEnemyConquerDifficultyIds, fightEnemyConquerDifficultyId);
        EditorGUILayout.BeginHorizontal();
        int selectedIndex = EditorGUILayout.Popup(
            new GUIContent("征服难度", "按所选世界和难度的首关倍率缩放测试敌人的生命、护甲和攻击力。"),
            Mathf.Max(0, currentIndex), fightEnemyConquerDifficultyOptions);
        if (fightEnemyConquerDifficultyIds.Length > 1)
            fightEnemyConquerDifficultyId = fightEnemyConquerDifficultyIds[selectedIndex];
        if (GUILayout.Button("🔄", GUILayout.Width(30)))
        {
            fightEnemyConquerDifficultyOptions = null;
            ClearCfgBaseStaticCache(typeof(FightTypeConquerInfoCfg));
        }
        EditorGUILayout.EndHorizontal();

        if (fightEnemyConquerDifficultyIds.Length == 1)
            EditorGUILayout.HelpBox("未读取到征服难度配置，测试将使用原始强度。请检查配置导出后刷新。", MessageType.Warning);
    }

    /// <summary>
    /// 按世界、难度构建下拉选项，显示征服首关的强度倍率。
    /// </summary>
    private void EnsureFightEnemyConquerDifficultyOptions()
    {
        if (fightEnemyConquerDifficultyOptions != null) return;

        var rows = new List<FightTypeConquerInfoBean>(FightTypeConquerInfoCfg.GetAllData().Values);
        rows.Sort((left, right) =>
        {
            int worldOrder = left.world_id.CompareTo(right.world_id);
            return worldOrder != 0 ? worldOrder : left.level.CompareTo(right.level);
        });
        fightEnemyConquerDifficultyOptions = new GUIContent[rows.Count + 1];
        fightEnemyConquerDifficultyIds = new long[rows.Count + 1];
        fightEnemyConquerDifficultyOptions[0] = new GUIContent("原始强度（×1）");
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            string worldName = GameWorldInfoCfg.GetItemData(row.world_id)?.remark;
            if (string.IsNullOrEmpty(worldName)) worldName = $"世界 {row.world_id}";
            fightEnemyConquerDifficultyIds[i + 1] = row.id;
            fightEnemyConquerDifficultyOptions[i + 1] = new GUIContent(
                $"{worldName} · 难度 {row.level}（×{row.GetCurrentIntensityRate(1):G}）");
        }
    }

    #endregion

    /// <summary>
    /// 绘制防守方固定属性设置(每行: 属性下拉[中文名] + 固定值输入 + 删除；底部: 添加/移除最后一个)。
    /// 语义: 基础值替换——加点/装备/BUFF/深渊馈赠等修正仍在固定值上叠加；作用于防守方全部生物(卡片魔物+魔王核心)。
    /// </summary>
    private void DrawFightFixedAttributeSettings()
    {
        EditorGUILayout.HelpBox("设置后防守方所有魔物与魔王核心的该项属性【基础值】替换为固定值（加点/装备/BUFF/深渊馈赠等修正仍会在固定值上叠加）。\n" +
            "卡片属性显示、召唤消耗、复活CD 同步生效；同一属性重复配置时以最后一行为准；固定 MP 时「魔王蓝量」设置不生效。", MessageType.Info);

        //属性下拉选项每帧重建(配置重导后名字即时刷新; CreatureAttributeTypeInfoCfg 未加载时(非运行态)退化为纯枚举名)
        var listAttributeType = EnumExtension.GetEnumValue<CreatureAttributeTypeEnum>();
        List<GUIContent> listOption = new List<GUIContent>();
        List<int> listOptionValue = new List<int>();
        for (int i = 0; i < listAttributeType.Count; i++)
        {
            var attributeType = listAttributeType[i];
            if (attributeType == CreatureAttributeTypeEnum.None)
                continue;
            string attributeName = CreatureAttributeTypeInfoCfg.GetAttributeTypeNameByEnum(attributeType);
            string label = attributeName == "???" ? attributeType.ToString() : $"{attributeType}({attributeName})";
            listOption.Add(new GUIContent(label));
            listOptionValue.Add((int)attributeType);
        }
        GUIContent[] options = listOption.ToArray();
        int[] optionValues = listOptionValue.ToArray();

        for (int i = 0; i < fightFixedAttributes.Count; i++)
        {
            var item = fightFixedAttributes[i];
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"属性 {i + 1}", GUILayout.Width(60));
            int selectIndex = Array.IndexOf(optionValues, (int)item.attributeType);
            if (selectIndex < 0) selectIndex = 0;
            int newIndex = EditorGUILayout.Popup(selectIndex, options, GUILayout.MinWidth(140));
            item.attributeType = (CreatureAttributeTypeEnum)optionValues[newIndex];
            item.value = EditorGUILayout.FloatField(item.value, GUILayout.Width(80));
            if (GUILayout.Button("🗑️", GUILayout.Width(30)))
            {
                fightFixedAttributes.RemoveAt(i);
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space(3);
        EditorGUILayout.BeginHorizontal();
        //新增行默认取第一个未被占用的属性(都已占用时回落 HP)，值沿用最后一行
        if (GUILayout.Button("➕ 添加固定属性"))
        {
            CreatureAttributeTypeEnum addType = CreatureAttributeTypeEnum.HP;
            for (int i = 0; i < optionValues.Length; i++)
            {
                bool isUsed = false;
                for (int j = 0; j < fightFixedAttributes.Count; j++)
                {
                    if ((int)fightFixedAttributes[j].attributeType == optionValues[i])
                    {
                        isUsed = true;
                        break;
                    }
                }
                if (!isUsed)
                {
                    addType = (CreatureAttributeTypeEnum)optionValues[i];
                    break;
                }
            }
            fightFixedAttributes.Add(new FightFixedAttributeItem
            {
                attributeType = addType,
                value = fightFixedAttributes.Count > 0 ? fightFixedAttributes[fightFixedAttributes.Count - 1].value : 100
            });
        }
        if (fightFixedAttributes.Count > 0 && GUILayout.Button("🗑️ 移除最后一个"))
        {
            fightFixedAttributes.RemoveAt(fightFixedAttributes.Count - 1);
        }
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// 绘制卡片生物ID列表(标题行含「刷新列表/生物表」按钮；每行: 手动ID输入 + 生物下拉[选中覆盖该行ID] + 删除)。
    /// 战斗测试的「卡片生物 IDs」与基地测试的「手下生物 IDs」共用同一份 fightCardIds 数据。
    /// </summary>
    /// <param name="title">列表标题</param>
    private void DrawFightCardIdList(string title)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(new GUIContent(title, "可手动输入生物 ID，或从下拉选择已有生物(选中后覆盖该行 ID)；卡片数量超过列表数量时循环使用列表"), EditorStyles.boldLabel);
        if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
        {
            //配置重导后清空选项缓存，下次绘制时重建
            fightCardCreatureOptions = null;
            //Cfg 的 static 缓存只加载一次(不随 JSON 重导失效)，需一并清掉才能读到新行
            ClearCfgBaseStaticCache(typeof(CreatureInfoCfg));
        }
        if (GUILayout.Button("📂 生物表", GUILayout.Width(80)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_creature_info[生物信息].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到生物配置表:\n{path}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();

        //生物下拉选项懒加载([id] 中文名，首项"(手动输入)"占位)
        EnsureFightCardCreatureOptions();
        if (fightCardCreatureOptions == null || fightCardCreatureOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("未读取到生物配置，请检查配置表导出或点「刷新列表」。", MessageType.Warning);
            return;
        }
        DrawIdListWithDropdown(fightCardIds, "生物", fightCardCreatureOptions, fightCardCreatureIds);
    }

    /// <summary>
    /// 绘制「手动ID输入 + 下拉选择」的 ID 列表(每行: 序号 + 手动ID输入框 + 下拉[选中覆盖该行ID] + 删除；底部: 添加/移除最后一个)。
    /// options/optionIds 首项约定为"(手动输入)"占位(当前ID不在选项中时显示，选中它不改动ID)。
    /// </summary>
    /// <param name="idList">要编辑的 ID 列表</param>
    /// <param name="itemLabelPrefix">每行序号标签前缀(如"生物"/"敌人")</param>
    /// <param name="options">下拉选项(首项为手动占位)</param>
    /// <param name="optionIds">下拉选项对应的 ID(首项为占位哨兵)</param>
    private void DrawIdListWithDropdown(List<long> idList, string itemLabelPrefix, GUIContent[] options, long[] optionIds)
    {
        for (int i = 0; i < idList.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{itemLabelPrefix} {i + 1}", GUILayout.Width(60));
            idList[i] = EditorGUILayout.LongField(idList[i], GUILayout.Width(100));
            //下拉选择：当前ID不在选项中时回落到首项"(手动输入)"占位(不覆盖手动值)，选中有效项后覆盖该行ID
            int selectIndex = Array.IndexOf(optionIds, idList[i]);
            if (selectIndex < 0) selectIndex = 0;
            int newIndex = EditorGUILayout.Popup(selectIndex, options);
            if (newIndex > 0) idList[i] = optionIds[newIndex];
            if (GUILayout.Button("🗑️", GUILayout.Width(30)))
            {
                idList.RemoveAt(i);
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space(3);
        EditorGUILayout.BeginHorizontal();
        //新增行默认复制最后一行的值，便于批量添加同类生物；空列表时补 0(显示为手动占位)
        if (GUILayout.Button($"➕ 添加{itemLabelPrefix}"))
        {
            idList.Add(idList.Count > 0 ? idList[idList.Count - 1] : 0);
        }
        if (idList.Count > 0 && GUILayout.Button("🗑️ 移除最后一个"))
        {
            idList.RemoveAt(idList.Count - 1);
        }
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// 懒加载战斗测试-卡片生物下拉选项(首项"(手动输入)"占位，其余为 [id] 中文名，按id排序)。
    /// 中文名直读 Language_CreatureInfo_cn.txt，不切 LanguageCfg 语言——避免 Inspector 绘制时篡改正在运行游戏的语言。
    /// </summary>
    private void EnsureFightCardCreatureOptions()
    {
        if (fightCardCreatureOptions != null) return;
        var allData = CreatureInfoCfg.GetAllArrayData();
        //加载中文多语言(CreatureInfo.name → Language_CreatureInfo_cn.txt)
        Dictionary<long, LanguageBean> dicLanguage = LoadLanguageForCn("Language_CreatureInfo_cn.txt");
        var listEntries = new List<KeyValuePair<long, GUIContent>>();
        for (int i = 0; i < allData.Length; i++)
        {
            var creatureInfo = allData[i];
            if (creatureInfo == null) continue;
            //先检查多语言行是否存在，避免对缺失行刷 LogError
            string creatureName;
            if (creatureInfo.name == 0)
            {
                creatureName = "(无名字)";
            }
            else if (dicLanguage.TryGetValue(creatureInfo.name, out LanguageBean languageBean) && !languageBean.content.IsNull())
            {
                creatureName = languageBean.content;
            }
            else
            {
                creatureName = "(未配置名字)";
            }
            listEntries.Add(new KeyValuePair<long, GUIContent>(creatureInfo.id, new GUIContent($"[{creatureInfo.id}] {creatureName}")));
        }
        //按 id 排序保证下拉顺序稳定
        listEntries.Sort((a, b) => a.Key.CompareTo(b.Key));
        //首项插入"(手动输入)"占位(当前ID不在选项中时显示，选中不改动ID)
        fightCardCreatureOptions = new GUIContent[listEntries.Count + 1];
        fightCardCreatureIds = new long[listEntries.Count + 1];
        fightCardCreatureOptions[0] = new GUIContent("(手动输入)");
        fightCardCreatureIds[0] = 0;
        for (int i = 0; i < listEntries.Count; i++)
        {
            fightCardCreatureIds[i + 1] = listEntries[i].Key;
            fightCardCreatureOptions[i + 1] = listEntries[i].Value;
        }
    }

    /// <summary>
    /// 懒加载战斗测试-进攻生物NPC下拉选项(首项"(手动输入)"占位，其余为 id + 中文名，按id排序)
    /// </summary>
    private void EnsureFightEnemyNpcOptions()
    {
        if (fightEnemyNpcOptions != null) return;
        BuildNpcOptions(true, out fightEnemyNpcOptions, out fightEnemyNpcIds);
    }

    #region 战斗测试场景选择

    /// <summary>
    /// 按 ID 缓存场景选项，首项保留手动输入占位。仅场景编辑在备注名或预制名后显示正式战斗使用状态。
    /// </summary>
    private void EnsureFightSceneOptions()
    {
        bool isSceneEdit = fightTestMode == FightTestModeEnum.SceneEdit;
        if (fightSceneOptions != null && fightSceneOptionsForSceneEdit == isSceneEdit) return;
        fightSceneOptionsForSceneEdit = isSceneEdit;
        var allData = FightSceneCfg.GetAllArrayData();
        if (allData == null)
        {
            //配置缺失时置空数组(不重试)，绘制处回退为手动输入
            fightSceneOptions = new GUIContent[0];
            fightSceneIds = new long[0];
            return;
        }
        var officialSceneIds = isSceneEdit ? GetOfficialFightSceneIds() : null;
        var listEntries = new List<KeyValuePair<long, GUIContent>>();
        for (int i = 0; i < allData.Length; i++)
        {
            var sceneInfo = allData[i];
            if (sceneInfo == null) continue;
            //优先显示中文备注，空备注回退场景预制名
            string sceneName = sceneInfo.remark.IsNull() ? sceneInfo.name_res : sceneInfo.remark;
            if (isSceneEdit)
            {
                string status = officialSceneIds == null ? "状态未知"
                    : officialSceneIds.Contains(sceneInfo.id) ? "已加入" : "未加入";
                sceneName = $"{sceneName} 【{status}】";
            }
            listEntries.Add(new KeyValuePair<long, GUIContent>(sceneInfo.id, new GUIContent($"[{sceneInfo.id}] {sceneName}")));
        }
        //按 id 排序保证下拉顺序稳定
        listEntries.Sort((a, b) => a.Key.CompareTo(b.Key));
        //首项插入"(手动输入)"占位(当前ID不在选项中时显示，选中不改动ID)
        fightSceneOptions = new GUIContent[listEntries.Count + 1];
        fightSceneIds = new long[listEntries.Count + 1];
        fightSceneOptions[0] = new GUIContent("(手动输入)");
        fightSceneIds[0] = 0;
        for (int i = 0; i < listEntries.Count; i++)
        {
            fightSceneIds[i + 1] = listEntries[i].Key;
            fightSceneOptions[i + 1] = listEntries[i].Value;
        }
    }

    /// <summary>
    /// 汇总正式战斗各世界和难度引用的场景 ID。模式表缺失时返回 null，避免把场景误标为未加入。
    /// </summary>
    private static HashSet<long> GetOfficialFightSceneIds()
    {
        var conquer = FightTypeConquerInfoCfg.GetAllArrayData();
        var challenge = FightTypeChallengeHundredInfoCfg.GetAllArrayData();
        var infinite = FightTypeInfiniteInfoCfg.GetAllArrayData();
        if (conquer == null || challenge == null || infinite == null) return null;

        var ids = new HashSet<long>();
        foreach (var row in conquer)
        {
            if (row == null) continue;
            ids.UnionWith(row.fight_scene_ids.SplitForArrayLong('&'));
            ids.UnionWith(row.fight_scene_boss_ids.SplitForArrayLong('&'));
        }
        foreach (var row in challenge)
        {
            if (row == null) continue;
            ids.UnionWith(row.fight_scene_ids.SplitForArrayLong(','));
        }
        // 无尽未指定场地时回退征服 BOSS 场景，已在上方统计。
        foreach (var row in infinite)
        {
            if (row != null && row.fight_scene_id > 0)
                ids.Add(row.fight_scene_id);
        }
        return ids;
    }

    #endregion

    #region 战斗测试 BUFF 选择器

    /// <summary>
    /// 绘制三组测试 BUFF 及配置刷新入口。
    /// </summary>
    private void DrawFightBuffSettings()
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("测试 BUFF", EditorStyles.boldLabel);
        if (GUILayout.Button("刷新列表", GUILayout.Width(90)))
        {
            fightBuffOptions = null;
            if (Application.isPlaying)
            {
                ClearCfgBaseStaticCache(typeof(BuffInfoCfg));
                ClearCfgBaseStaticCache(typeof(BuffPreInfoCfg));
            }
        }
        EditorGUILayout.EndHorizontal();

        EnsureFightBuffOptions();
        if (fightBuffOptions.Length == 0)
            EditorGUILayout.HelpBox("未读取到 BUFF 配置，请检查配置表导出后刷新。", MessageType.Warning);

        DrawFightBuffList("进攻方 BUFF", fightAttackSelfBuffSettings);
        DrawFightBuffList("防守方 BUFF", fightDefenseSelfBuffSettings);
        DrawFightBuffList("全局攻击 BUFF", fightGlobalAttackBuffSettings, showChance: true);
    }

    /// <summary>
    /// 逐行绘制已选 BUFF、替换入口和附加概率，保留暂时找不到配置的旧选择。
    /// </summary>
    private void DrawFightBuffList(string title, List<FightBuffTestItem> settings, bool showChance = false)
    {
        EditorGUILayout.LabelField(title);
        for (int i = 0; i < settings.Count; i++)
        {
            var item = settings[i];
            var option = Array.Find(fightBuffOptions, candidate => candidate.id == item.id);
            var label = option == null
                ? new GUIContent($"未找到 BUFF [{item.id}]", "本次测试会跳过这条配置。")
                : new GUIContent(option.label, string.IsNullOrEmpty(option.remark)
                    ? option.description
                    : $"{option.description}\n{option.remark}");

            EditorGUILayout.BeginHorizontal();
            DrawFightBuffPickerButton(label, title, settings, item);

            if (showChance)
            {
                EditorGUILayout.LabelField(new GUIContent("概率", "附加概率，0.5 表示 50%，0 或 1 表示必定附加。"), GUILayout.Width(32));
                item.chance = EditorGUILayout.FloatField(item.chance, GUILayout.Width(45));
            }

            bool remove = GUILayout.Button("移除", GUILayout.Width(44));
            EditorGUILayout.EndHorizontal();
            if (remove)
            {
                settings.RemoveAt(i);
                GUI.changed = true;
                break;
            }
        }

        DrawFightBuffPickerButton(new GUIContent("添加 BUFF…"), title, settings);
        EditorGUILayout.Space(3);
    }

    /// <summary>
    /// 从 Inspector 的按钮打开选择器，确认后保存配置并刷新当前面板。
    /// </summary>
    private void DrawFightBuffPickerButton(GUIContent label, string title, List<FightBuffTestItem> settings, FightBuffTestItem item = null)
    {
        Rect anchor = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight, GUILayout.ExpandWidth(true));
        using (new EditorGUI.DisabledScope(fightBuffOptions.Length == 0))
        {
            if (!GUI.Button(anchor, label))
                return;
        }

        PopupWindow.Show(anchor, new FightBuffPicker(title, fightBuffOptions, item, id =>
        {
            if (this == null || target == null)
                return;
            if (item == null)
                settings.Add(new FightBuffTestItem { id = id });
            else if (settings.Contains(item))
                item.id = id;
            else
                return;

            SaveAllPreferences();
            Repaint();
        }));
    }

    /// <summary>
    /// 缓存当前编辑态或运行态的 BUFF 候选及中文效果详情。
    /// </summary>
    private void EnsureFightBuffOptions()
    {
        bool isPlaying = Application.isPlaying;
        if (fightBuffOptions != null && fightBuffOptionsInPlayMode == isPlaying)
            return;

        // 编辑态直读导出资源，避免通过 Cfg 加载 ModHandler 单例。
        var rows = isPlaying ? BuffInfoCfg.GetAllArrayData() : ReadFightBuffConfig<BuffInfoBean>(BuffInfoCfg.fileName);
        var conditions = isPlaying ? BuffPreInfoCfg.GetAllArrayData() : ReadFightBuffConfig<BuffPreInfoBean>(BuffPreInfoCfg.fileName);
        var language = LoadLanguageForCn($"Language_{BuffInfoCfg.fileName}_cn.txt");
        fightBuffOptions = BuildFightBuffOptions(rows, language, conditions);
        fightBuffOptionsInPlayMode = isPlaying;
    }

    /// <summary>
    /// 从编辑态可读取的导出资源载入 BUFF 配置。
    /// </summary>
    private static T[] ReadFightBuffConfig<T>(string fileName)
    {
        var asset = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Resources/JsonText/{fileName}.txt");
        return asset != null ? JsonConvert.DeserializeObject<T[]>(asset.text) : null;
    }

    /// <summary>
    /// 为三组 BUFF 共用的搜索、预览和确认弹窗。
    /// </summary>
    private sealed class FightBuffPicker : PopupWindowContent
    {
        private static readonly string[] typeLabels = { "全部", "攻击模块", "生物自带", "深渊馈赠", "R", "SR", "SSR" };
        private static readonly BuffTypeEnum[] types =
        {
            BuffTypeEnum.None, BuffTypeEnum.Fight, BuffTypeEnum.CreatureSelf, BuffTypeEnum.AbyssalBlessing,
            BuffTypeEnum.CreatureRarityR, BuffTypeEnum.CreatureRaritySR, BuffTypeEnum.CreatureRaritySSR
        };

        private readonly string title;
        private readonly string confirmLabel;
        private readonly FightBuffOption[] options;
        private readonly Action<long> onConfirm;
        private readonly List<FightBuffOption> results = new List<FightBuffOption>();
        private string search = string.Empty;
        private int typeIndex;
        private FightBuffOption preview;
        private Vector2 resultScroll;
        private Vector2 detailScroll;
        private bool focusSearch = true;

        /// <summary>
        /// 创建添加或替换弹窗，替换时预览当前的 BUFF。
        /// </summary>
        public FightBuffPicker(string title, FightBuffOption[] options, FightBuffTestItem item, Action<long> onConfirm)
        {
            this.title = title;
            this.options = options;
            this.onConfirm = onConfirm;
            confirmLabel = item == null ? "添加" : "替换";
            if (item != null)
                preview = Array.Find(options, option => option.id == item.id);
            FilterOptions();
        }

        /// <summary>
        /// 提供能独立于 Inspector 宽度显示列表和详情的窗口尺寸。
        /// </summary>
        public override Vector2 GetWindowSize() => new Vector2(640, 430);

        /// <summary>
        /// 绘制搜索、分类、预览及确认操作。
        /// </summary>
        public override void OnGUI(Rect rect)
        {
            bool confirm;
            bool cancel;
            using (new GUILayout.AreaScope(new Rect(10, 8, rect.width - 20, rect.height - 16)))
            {
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
                DrawFilters();
                EditorGUILayout.Space(5);

                using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
                {
                    DrawResults(Mathf.Floor(rect.width * 0.47f));
                    GUILayout.Space(8);
                    DrawPreview();
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"{results.Count} / {options.Length} 条", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                    cancel = GUILayout.Button("取消", GUILayout.Width(64));
                    using (new EditorGUI.DisabledScope(preview == null))
                        confirm = GUILayout.Button(confirmLabel, GUILayout.Width(76));
                }
            }

            if (confirm && preview != null)
            {
                onConfirm(preview.id);
                editorWindow.Close();
            }
            else if (cancel)
            {
                editorWindow.Close();
            }
        }

        /// <summary>
        /// 绘制关键词搜索和分类筛选，首次显示时聚焦搜索框。
        /// </summary>
        private void DrawFilters()
        {
            string query;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("名称、ID 或效果", GUILayout.Width(100));
                GUI.SetNextControlName("FightBuffSearch");
                query = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(query)))
                {
                    if (GUILayout.Button("清空", EditorStyles.miniButton, GUILayout.Width(46)))
                        query = string.Empty;
                }
            }

            if (focusSearch && Event.current.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl("FightBuffSearch");
                focusSearch = false;
            }

            int selectedTypeIndex = GUILayout.Toolbar(typeIndex, typeLabels, EditorStyles.miniButton);
            if (query != search || selectedTypeIndex != typeIndex)
            {
                search = query;
                typeIndex = selectedTypeIndex;
                FilterOptions();
            }
        }

        /// <summary>
        /// 在当前类别内匹配名称、ID、效果及配置备注，避免确认已隐藏的条目。
        /// </summary>
        private void FilterOptions()
        {
            string query = search.Trim();
            results.Clear();
            foreach (var option in options)
            {
                if ((typeIndex == 0 || option.type == types[typeIndex]) &&
                    option.searchText.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    results.Add(option);
                }
            }
            resultScroll = Vector2.zero;
            if (!results.Contains(preview))
            {
                preview = null;
                detailScroll = Vector2.zero;
            }
        }

        /// <summary>
        /// 以独立滚动区绘制结果，点击只更新详情。
        /// </summary>
        private void DrawResults(float width)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(width), GUILayout.ExpandHeight(true)))
            using (var scroll = new EditorGUILayout.ScrollViewScope(resultScroll))
            {
                resultScroll = scroll.scrollPosition;
                if (results.Count == 0)
                    EditorGUILayout.LabelField("没有符合条件的 BUFF。", EditorStyles.wordWrappedLabel);

                foreach (var option in results)
                {
                    bool selected = preview == option;
                    if (GUILayout.Toggle(selected, option.label, EditorStyles.miniButton,
                            GUILayout.Width(width - 24f), GUILayout.Height(22)) && !selected)
                    {
                        preview = option;
                        detailScroll = Vector2.zero;
                    }
                }
            }
        }

        /// <summary>
        /// 显示所选条目的效果、分类、ID 及有区别的配置备注。
        /// </summary>
        private void DrawPreview()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            using (var scroll = new EditorGUILayout.ScrollViewScope(detailScroll))
            {
                detailScroll = scroll.scrollPosition;
                if (preview == null)
                {
                    EditorGUILayout.LabelField("选择一条 BUFF 查看效果。", EditorStyles.wordWrappedLabel);
                    return;
                }

                EditorGUILayout.LabelField(preview.name, EditorStyles.boldLabel);
                int category = Array.IndexOf(types, preview.type);
                string typeLabel = category > 0 ? typeLabels[category] : "其他";
                string level = preview.level > 0 ? $"  ·  等级 {preview.level}" : string.Empty;
                EditorGUILayout.LabelField($"ID {preview.id}  ·  {typeLabel}{level}", EditorStyles.miniLabel);
                EditorGUILayout.Space(7);
                EditorGUILayout.LabelField(preview.description, EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrEmpty(preview.remark))
                {
                    EditorGUILayout.Space(7);
                    EditorGUILayout.LabelField("配置备注", EditorStyles.miniBoldLabel);
                    EditorGUILayout.LabelField(preview.remark, EditorStyles.wordWrappedLabel);
                }
            }
        }
    }

    #endregion

    /// <summary>
    /// 绘制战斗测试-深渊馈赠设置(下拉选择馈赠族[显示中文名与效果] + 目标等级)
    /// </summary>
    private void DrawFightAbyssalBlessingSettings()
    {
        EditorGUILayout.Space(5);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("深渊馈赠", EditorStyles.boldLabel);
        if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
        {
            //配置重导后清空选项缓存，下次绘制时重建
            abyssalBlessingFamilyOptions = null;
            //Cfg 的 static 缓存只加载一次（不随 JSON 重导失效），需一并清掉才能读到新行
            ClearAbyssalBlessingInfoCfgCache();
        }
        if (GUILayout.Button("📂 配置表", GUILayout.Width(80)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_abyssal_blessing_info[深渊馈赠信息].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到深渊馈赠配置表:\n{path}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();

        //下拉选项懒加载(族根=parent_id==0 的行)
        EnsureAbyssalBlessingOptions();
        if (abyssalBlessingFamilyOptions == null || abyssalBlessingFamilyOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("未读取到深渊馈赠配置，请检查配置表导出。", MessageType.Warning);
            return;
        }

        for (int i = 0; i < abyssalBlessingFightTestList.Count; i++)
        {
            var item = abyssalBlessingFightTestList[i];
            EditorGUILayout.BeginHorizontal();
            //馈赠族下拉(选项含中文名字与效果)
            int selectIndex = System.Array.IndexOf(abyssalBlessingFamilyRootIds, item.familyRootId);
            if (selectIndex < 0) selectIndex = 0;
            selectIndex = EditorGUILayout.Popup(selectIndex, abyssalBlessingFamilyOptions);
            item.familyRootId = abyssalBlessingFamilyRootIds[selectIndex];
            //目标等级(仅升级链族显示；level=0 的可重复馈赠无等级概念)
            int maxLevel = AbyssalBlessingInfoCfg.GetFamilyMaxLevel(item.familyRootId);
            if (maxLevel > 0)
            {
                EditorGUILayout.LabelField("Lv", GUILayout.Width(20));
                item.level = EditorGUILayout.IntField(item.level, GUILayout.Width(40));
                item.level = Mathf.Clamp(item.level, 1, maxLevel);
            }
            else
            {
                item.level = 0;
                EditorGUILayout.LabelField("(可重复)", GUILayout.Width(60));
            }
            if (GUILayout.Button("🗑️", GUILayout.Width(30)))
            {
                abyssalBlessingFightTestList.RemoveAt(i);
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("➕ 添加馈赠"))
        {
            abyssalBlessingFightTestList.Add(new AbyssalBlessingFightTestItem { familyRootId = abyssalBlessingFamilyRootIds[0], level = 1 });
        }
        if (abyssalBlessingFightTestList.Count > 0 && GUILayout.Button("🗑️ 移除最后一个"))
        {
            abyssalBlessingFightTestList.RemoveAt(abyssalBlessingFightTestList.Count - 1);
        }
        EditorGUILayout.EndHorizontal();
        if (abyssalBlessingFightTestList.Count > 0)
        {
            EditorGUILayout.HelpBox("同一馈赠族添加多行时，后添加的会替换先添加的（同族升级替换机制）。", MessageType.None);
        }
    }

    /// <summary>
    /// 清空 Cfg 基类的 static 数据缓存（反射访问 NonPublic static 的 dicData/arrayData）：
    /// Cfg 的 static 缓存只加载一次（不随 JSON 重导失效），JSON 重导后若不清理且不触发 domain reload，编辑器读取的仍是旧数据。
    /// </summary>
    private void ClearCfgBaseStaticCache(System.Type cfgType)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.FlattenHierarchy;
        cfgType.GetField("dicData", flags)?.SetValue(null, null);
        cfgType.GetField("arrayData", flags)?.SetValue(null, null);
    }

    /// <summary>
    /// 清空 AbyssalBlessingInfoCfg 的全部 static 缓存（基类数据本体 dicData/arrayData + 族根/最大等级 dicFamilyRoot/dicFamilyMaxLevel）
    /// </summary>
    private void ClearAbyssalBlessingInfoCfgCache()
    {
        var cfgType = typeof(AbyssalBlessingInfoCfg);
        //基类数据本体缓存
        ClearCfgBaseStaticCache(cfgType);
        //族根/最大等级缓存
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.FlattenHierarchy;
        cfgType.GetField("dicFamilyRoot", flags)?.SetValue(null, null);
        cfgType.GetField("dicFamilyMaxLevel", flags)?.SetValue(null, null);
    }

    /// <summary>
    /// 懒加载深渊馈赠下拉选项(族根列表，选项文本含中文名字与效果描述)。
    /// 中文文本直读 Language_AbyssalBlessingInfo_cn.txt，不切 LanguageCfg 语言——避免 Inspector 绘制时篡改正在运行游戏的语言。
    /// </summary>
    private void EnsureAbyssalBlessingOptions()
    {
        if (abyssalBlessingFamilyOptions != null) return;
        var allData = AbyssalBlessingInfoCfg.GetAllData();
        //加载中文多语言(名字=content，效果=content_1)
        Dictionary<long, LanguageBean> dicLanguage = LoadAbyssalBlessingLanguageForCn();
        //按 id 排序保证下拉顺序稳定；族根 = parent_id==0 的行(含 level=0 可重复馈赠 与 level=1 升级链族根)
        var listInfo = new List<AbyssalBlessingInfoBean>(allData.Values);
        listInfo.Sort((a, b) => a.id.CompareTo(b.id));
        var listOptions = new List<GUIContent>();
        var listRootIds = new List<long>();
        for (int i = 0; i < listInfo.Count; i++)
        {
            var info = listInfo[i];
            if (info == null || info.parent_id != 0) continue;
            dicLanguage.TryGetValue(info.name, out LanguageBean nameBean);
            dicLanguage.TryGetValue(info.details, out LanguageBean detailsBean);
            //多级族标注可选等级范围，可重复馈赠(level=0)标注[可重复]
            int maxLevel = AbyssalBlessingInfoCfg.GetFamilyMaxLevel(info.id);
            string levelHint = maxLevel > 1 ? $"[1~{maxLevel}级] " : (maxLevel == 0 ? "[可重复] " : "");
            listOptions.Add(new GUIContent($"[{info.id}] {levelHint}{nameBean?.content} - {detailsBean?.content_1}"));
            listRootIds.Add(info.id);
        }
        abyssalBlessingFamilyOptions = listOptions.ToArray();
        abyssalBlessingFamilyRootIds = listRootIds.ToArray();
    }

    /// <summary>
    /// 直读指定中文语言表(Resources/JsonText/<languageFileName>)，返回 id→语言行 字典；读取失败返回空字典(调用方需做兜底显示)
    /// </summary>
    private Dictionary<long, LanguageBean> LoadLanguageForCn(string languageFileName)
    {
        var dicLanguage = new Dictionary<long, LanguageBean>();
        string path = Path.Combine(Application.dataPath, "Resources/JsonText/" + languageFileName);
        if (!File.Exists(path)) return dicLanguage;
        var arrayData = JsonConvert.DeserializeObject<LanguageBean[]>(File.ReadAllText(path));
        if (arrayData == null) return dicLanguage;
        for (int i = 0; i < arrayData.Length; i++)
        {
            if (arrayData[i] != null)
                dicLanguage[arrayData[i].id] = arrayData[i];
        }
        return dicLanguage;
    }

    /// <summary>
    /// 直读深渊馈赠中文语言表(Language_AbyssalBlessingInfo_cn.txt)，返回 id→语言行 字典；读取失败返回空字典(选项文本退化为 null 占位)
    /// </summary>
    private Dictionary<long, LanguageBean> LoadAbyssalBlessingLanguageForCn()
    {
        return LoadLanguageForCn("Language_AbyssalBlessingInfo_cn.txt");
    }

    /// <summary>
    /// 绘制征服模式 BOSS 关设置，按所选世界与难度启动。
    /// </summary>
    private void DrawFightSceneTestConquerBoss()
    {
        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 进入征服BOSS关", GUILayout.Height(30)))
            StartTest(new TestRequest { worldId = conquerTestWorldId, difficulty = conquerTestDifficultyLevel });
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);

        // 参数配置
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        conquerTestWorldId = EditorGUILayout.LongField(new GUIContent("世界 ID", "征服模式的世界 ID (对应 world_id)"), conquerTestWorldId);
        if (GUILayout.Button("📂 征服配置表", GUILayout.Width(110)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_fight_type_conquer_info[战斗-征服模式].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到征服模式配置表:\n{path}", "确定");
            }
        }
        //世界 ID 右侧：打开世界配置表(excel_game_world_info)
        if (GUILayout.Button("📂 世界配置表", GUILayout.Width(110)))
        {
            string worldPath = Path.Combine(Application.dataPath, "Data/Excel/excel_game_world_info[游戏世界信息].xlsx");
            if (File.Exists(worldPath))
            {
                Application.OpenURL("file:///" + worldPath.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到世界配置表:\n{worldPath}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();
        conquerTestDifficultyLevel = EditorGUILayout.IntField(new GUIContent("难度等级", "征服模式的难度等级 (对应 level)"), conquerTestDifficultyLevel);
        EditorGUILayout.EndVertical();

        EditorGUILayout.HelpBox("将关卡总数设为 1，使首关即为 BOSS 关，启动后直接进入指定世界/难度的征服模式 BOSS 关。", MessageType.Info);
    }

    /// <summary>
    /// 按点击时的配置行 ID 和存档槽位启动挑战 100 勇士测试，测试模拟不落盘。
    /// </summary>
    private void DrawFightSceneTestChallengeHundred()
    {
        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始挑战100勇士测试", GUILayout.Height(30)))
        {
            if (challengeHundredRowIds == null || challengeHundredRowIds.Length == 0)
            {
                EditorUtility.DisplayDialog("提示", "配置行列表为空，请点「刷新列表」或检查配置表导出。", "确定");
                return;
            }
            int index = Mathf.Clamp(challengeHundredTestRowSelectIndex, 0, challengeHundredRowIds.Length - 1);
            StartTest(new TestRequest { challengeRowId = challengeHundredRowIds[index], saveSlot = challengeHundredTestSaveSlot });
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);

        // 配置行选择(下拉选项懒加载)
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("挑战100勇士配置", EditorStyles.boldLabel);
        if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
        {
            //配置重导后清空选项缓存，下次绘制时重建
            challengeHundredRowOptions = null;
            //Cfg 的 static 缓存只加载一次(不随 JSON 重导失效)，需一并清掉才能读到新行
            ClearCfgBaseStaticCache(typeof(FightTypeChallengeHundredInfoCfg));
        }
        if (GUILayout.Button("📂 配置表", GUILayout.Width(80)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_fight_type_challenge_hundred_info[战斗-挑战100勇士].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到挑战100勇士配置表:\n{path}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();

        EnsureChallengeHundredRowOptions();
        if (challengeHundredRowOptions == null || challengeHundredRowOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("未读取到挑战100勇士配置，请检查配置表导出或点「刷新列表」。", MessageType.Warning);
        }
        else
        {
            challengeHundredTestRowSelectIndex = EditorGUILayout.Popup(
                new GUIContent("配置行选择", "从 FightTypeChallengeHundredInfo 配置表选择要测试的配置行(冻结该行直接进入战斗，不走传送门概率判定)"),
                Mathf.Clamp(challengeHundredTestRowSelectIndex, 0, challengeHundredRowOptions.Length - 1),
                challengeHundredRowOptions);
        }
        //存档槽位选择(0=当前测试数据,1~3=读取对应存档作为运行时数据;防守方=该存档魔王+当前出战阵容,测试模拟不写回真实存档)
        challengeHundredTestSaveSlot = EditorGUILayout.IntPopup(
            new GUIContent("存档槽位", "0=使用当前测试数据(InitTestData 伪造数据)；1~3=读取对应存档槽位(UserData_1/2/3)作为运行时数据(防守方=该存档魔王+当前出战阵容)；全程测试模拟,不写回真实存档"),
            challengeHundredTestSaveSlot,
            new[] { new GUIContent("当前测试数据"), new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 0, 1, 2, 3 });
        EditorGUILayout.EndVertical();

        EditorGUILayout.HelpBox("冻结所选配置行直接进入挑战100勇士战斗(与真实传送门共用同一冻结链路，强度/敌人构成/奖励与正式玩法一致)；防守方使用所选存档的魔王+当前出战阵容，全程测试模拟不写回真实存档。", MessageType.Info);
    }

    /// <summary>
    /// 懒加载挑战100勇士配置行下拉选项([id] 难度列表 强度倍率 备注，按id排序)
    /// </summary>
    private void EnsureChallengeHundredRowOptions()
    {
        if (challengeHundredRowOptions != null) return;
        var allData = FightTypeChallengeHundredInfoCfg.GetAllArrayData();
        var listEntries = new List<KeyValuePair<long, GUIContent>>();
        for (int i = 0; i < allData.Length; i++)
        {
            var info = allData[i];
            if (info == null) continue;
            string remark = info.remark.IsNull() ? "" : $" {info.remark}";
            string bossTag = info.challenge_type == 1 ? "[BOSS]" : "";
            listEntries.Add(new KeyValuePair<long, GUIContent>(info.id, new GUIContent($"[{info.id}] {bossTag}难度:{info.difficulty_levels} 强度x{info.attack_intensity_baserate}{remark}")));
        }
        //按 id 排序保证下拉顺序稳定
        listEntries.Sort((a, b) => a.Key.CompareTo(b.Key));
        challengeHundredRowOptions = new GUIContent[listEntries.Count];
        challengeHundredRowIds = new long[listEntries.Count];
        for (int i = 0; i < listEntries.Count; i++)
        {
            challengeHundredRowIds[i] = listEntries[i].Key;
            challengeHundredRowOptions[i] = listEntries[i].Value;
        }
    }

    /// <summary>
    /// 按点击时的世界、难度和存档槽位启动无尽模式测试，测试模拟不落盘。
    /// </summary>
    private void DrawFightSceneTestInfinite()
    {
        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始无尽模式测试", GUILayout.Height(30)))
        {
            if (infiniteRowWorldIds == null || infiniteRowWorldIds.Length == 0)
            {
                EditorUtility.DisplayDialog("提示", "配置行列表为空，请点「刷新列表」或检查配置表导出。", "确定");
                return;
            }
            int index = Mathf.Clamp(infiniteTestRowSelectIndex, 0, infiniteRowWorldIds.Length - 1);
            StartTest(new TestRequest
            {
                worldId = infiniteRowWorldIds[index],
                difficulty = infiniteRowLevels[index],
                saveSlot = infiniteTestSaveSlot
            });
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);

        // 配置行选择(下拉选项懒加载)
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("无尽模式配置", EditorStyles.boldLabel);
        if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
        {
            //配置重导后清空选项缓存，下次绘制时重建
            infiniteRowOptions = null;
            //Cfg 的 static 缓存只加载一次(不随 JSON 重导失效)，需一并清掉才能读到新行
            ClearCfgBaseStaticCache(typeof(FightTypeInfiniteInfoCfg));
        }
        if (GUILayout.Button("📂 配置表", GUILayout.Width(80)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_fight_type_infinite_info[战斗-无尽模式].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到无尽模式配置表:\n{path}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();

        EnsureInfiniteRowOptions();
        if (infiniteRowOptions == null || infiniteRowOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("未读取到无尽模式配置，请检查配置表导出或点「刷新列表」。", MessageType.Warning);
        }
        else
        {
            infiniteTestRowSelectIndex = EditorGUILayout.Popup(
                new GUIContent("配置行选择", "从 FightTypeInfiniteInfo 配置表选择要测试的配置行(一行=世界+难度, 冻结该难度直接进入战斗，不走传送门概率判定与无尽研究解锁判定)"),
                Mathf.Clamp(infiniteTestRowSelectIndex, 0, infiniteRowOptions.Length - 1),
                infiniteRowOptions);
        }
        //存档槽位选择(0=当前测试数据,1~3=读取对应存档作为运行时数据;防守方=该存档魔王+当前出战阵容,测试模拟不写回真实存档)
        infiniteTestSaveSlot = EditorGUILayout.IntPopup(
            new GUIContent("存档槽位", "0=使用当前测试数据(InitTestData 伪造数据)；1~3=读取对应存档槽位(UserData_1/2/3)作为运行时数据(防守方=该存档魔王+当前出战阵容)；全程测试模拟,不写回真实存档"),
            infiniteTestSaveSlot,
            new[] { new GUIContent("当前测试数据"), new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 0, 1, 2, 3 });
        EditorGUILayout.EndVertical();

        EditorGUILayout.HelpBox("冻结所选配置行的世界+难度直接进入无尽战斗(无尽复用同难度征服行的怪物构成/数量/时长/场景/道路区间，敌人强度按轮次×round_intensity_addrate^(轮-1)递增，每轮弹BOSS特写)；防守方使用所选存档的魔王+当前出战阵容，全程测试模拟不写回真实存档。", MessageType.Info);
    }

    /// <summary>
    /// 懒加载无尽模式配置行下拉选项([world_id] 世界名 难度N (每轮强度x倍率) 备注，按 world_id→level 排序)
    /// </summary>
    private void EnsureInfiniteRowOptions()
    {
        if (infiniteRowOptions != null) return;
        //世界中文名直读语言表(不切 LanguageCfg 语言避免篡改运行中游戏语言)
        var dicWorldLanguage = LoadLanguageForCn("Language_GameWorldInfo_cn.txt");
        var allData = FightTypeInfiniteInfoCfg.GetAllArrayData();
        var listEntries = new List<KeyValuePair<FightTypeInfiniteInfoBean, GUIContent>>();
        for (int i = 0; i < allData.Length; i++)
        {
            var info = allData[i];
            if (info == null) continue;
            //世界名: 优先语言表中文名, 缺失退化为 世界{id}
            string worldName = $"世界{info.world_id}";
            var worldInfo = GameWorldInfoCfg.GetItemData(info.world_id);
            if (worldInfo != null && dicWorldLanguage.TryGetValue(worldInfo.name, out var languageData) && languageData != null && !languageData.content.IsNull())
            {
                worldName = languageData.content;
            }
            string remark = info.remark.IsNull() ? "" : $" {info.remark}";
            listEntries.Add(new KeyValuePair<FightTypeInfiniteInfoBean, GUIContent>(info, new GUIContent($"[{info.world_id}] {worldName} 难度{info.level} (每轮强度x{info.round_intensity_addrate}){remark}")));
        }
        //按 world_id→level 排序保证下拉顺序稳定
        listEntries.Sort((a, b) =>
        {
            int compareWorld = a.Key.world_id.CompareTo(b.Key.world_id);
            return compareWorld != 0 ? compareWorld : a.Key.level.CompareTo(b.Key.level);
        });
        infiniteRowOptions = new GUIContent[listEntries.Count];
        infiniteRowWorldIds = new long[listEntries.Count];
        infiniteRowLevels = new int[listEntries.Count];
        for (int i = 0; i < listEntries.Count; i++)
        {
            infiniteRowWorldIds[i] = listEntries[i].Key.world_id;
            infiniteRowLevels[i] = listEntries[i].Key.level;
            infiniteRowOptions[i] = listEntries[i].Value;
        }
    }

    #region 卡片与幻化药测试

    /// <summary>绘制卡片编辑器和幻化药测试的独立启动入口。</summary>
    private void DrawCardTest()
    {
        showCardTest = EditorGUILayout.Foldout(showCardTest, "🃏 卡片测试", true);
        if (!showCardTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.7f, 0.9f);
        if (GUILayout.Button("🎛️ 卡片编辑器(自由设置稀有度/等级/颜色/尺寸)", GUILayout.Height(30)))
            StartTest(new TestRequest { creatureId = creatureId, npcId = npcInfoId });
        GUI.backgroundColor = Color.white;

        //Mod幻化药测试: 下拉选择幻化药, 实时显示真实展示效果(小卡=Chess基础形象/大卡=Avator高清)
        DrawTransformPotionTest();

        EditorGUILayout.HelpBox("「卡片编辑器」= 纯代码GUI面板实时预览小卡+大卡详情+场景Spine模型，可自由设置稀有度/等级/生物或NPC，自定义稀有度板色/等级颜色、卡片图标缩放与位置、场景模型大小(均可写回配置表)；「Mod幻化药测试」= 四个页签(单个预览/小卡列表/大卡列表/场景列表)批量预览幻化药，悬停滚轮调缩放、拖拽调位置，一键保存全部修改回Mod项目。", MessageType.Info);
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical("box");
        creatureId = EditorGUILayout.IntField(new GUIContent("生物 ID", "要显示的卡片生物 ID，0 表示使用 NPC ID"), creatureId);
        npcInfoId = EditorGUILayout.IntField(new GUIContent("NPC ID", "NPC 信息 ID，当生物 ID 为 0 时使用"), npcInfoId);
        EditorGUILayout.EndVertical();

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 编辑模式沿用上次选择，运行模式加载 Mod 配置后允许更换幻化药。
    /// </summary>
    private void DrawTransformPotionTest()
    {
        EditorGUILayout.BeginVertical("box");
        if (Application.isPlaying)
        {
            EnsureTransformPotionOptions();
            transformPotionTestSelectIndex = Mathf.Clamp(transformPotionTestSelectIndex, 0, transformPotionOptions.Length - 1);
            transformPotionTestSelectIndex = EditorGUILayout.Popup(new GUIContent("幻化药", "要显示效果的幻化药（含 Mod 幻化药），「无幻化」= 显示原形象"), transformPotionTestSelectIndex, transformPotionOptions);
        }
        else
        {
            EditorGUILayout.HelpBox("启动后沿用上次的幻化药选项，首次默认无幻化。可在 Play 中更换。", MessageType.None);
        }

        GUI.backgroundColor = new Color(0.85f, 0.6f, 0.9f);
        if (GUILayout.Button("🧪 Mod幻化药测试(实时显示展示效果)", GUILayout.Height(30)))
            StartTest(new TestRequest { potionIndex = transformPotionTestSelectIndex });
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 在 Mod 初始化后按完整 ID 排序，供下拉列表和自动启动共用。
    /// </summary>
    private static List<ItemsInfoBean> GetTransformPotions()
    {
        var listPotions = new List<ItemsInfoBean>();
        foreach (var itemInfo in ItemsInfoCfg.GetAllArrayData())
        {
            if (itemInfo.GetItemType() == ItemTypeEnum.TransformPotion)
            {
                listPotions.Add(itemInfo);
            }
        }
        //按完整id排序(含modId前缀, 即先按modId再按自ID)
        listPotions.Sort((a, b) => a.id.CompareTo(b.id));
        return listPotions;
    }

    /// <summary>按需生成幻化药选项，首项为无幻化。</summary>
    private void EnsureTransformPotionOptions()
    {
        if (transformPotionOptions != null) return;
        const long ModIdDivisor = 100000000000000L;
        var listPotions = GetTransformPotions();
        transformPotionOptions = new GUIContent[listPotions.Count + 1];
        transformPotionOptions[0] = new GUIContent("无幻化（原形象）");
        for (int i = 0; i < listPotions.Count; i++)
        {
            var itemInfo = listPotions[i];
            long selfId = itemInfo.id % ModIdDivisor;
            string name = itemInfo.name_language;
            transformPotionOptions[i + 1] = new GUIContent(name.IsNull() ? $"[{selfId}]" : $"{name} [{selfId}]");
        }
    }

    #endregion

    #region 基地与奖励测试

    /// <summary>配置基地测试，进入 Play 后再创建魔王生物。</summary>
    private void DrawBaseTest()
    {
        showBaseSceneTest = EditorGUILayout.Foldout(showBaseSceneTest, "🏰 基地测试", true);
        if (!showBaseSceneTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始基地测试", GUILayout.Height(30)))
        {
            if (fightCardIds.Count > 0)
                StartTest(new TestRequest { creatureId = creatureId });
            else
                EditorUtility.DisplayDialog("提示", "请先添加手下生物。", "确定");
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical("box");
        creatureId = EditorGUILayout.IntField(new GUIContent("魔王生物 ID", "魔王角色的生物 ID"), creatureId);
        // 手下生物ID列表(与战斗测试共用同一份 fightCardIds，手动输入 + 下拉选择已有生物)
        DrawFightCardIdList("手下生物 IDs");
        EditorGUILayout.EndVertical();

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>配置奖励选择参数并按本次选择启动。</summary>
    private void DrawRewardSelectTest()
    {
        showRewardSelectTest = EditorGUILayout.Foldout(showRewardSelectTest, "🎁 奖励选择测试", true);
        if (!showRewardSelectTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始奖励选择", GUILayout.Height(30)))
        {
            RewardSelectTestData testData = new RewardSelectTestData(
                rewardSelectRarity, 
                rewardSelectAddAttribute, 
                rewardSelectCrystalNum,
                rewardSelectCreateEquipNum,
                rewardSelectCreateItemNum,
                rewardSelectNumMax,
                rewardSelectEquipDemonLordRate);
            StartTest(new TestRequest { reward = testData });
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical("box");
        rewardSelectRarity = (RarityEnum)EditorGUILayout.EnumPopup(new GUIContent("装备品质", "生成装备的品质等级 (N/R/SR/SSR)"), rewardSelectRarity);
        rewardSelectAddAttribute = EditorGUILayout.IntField(new GUIContent("属性加成", "装备的额外属性加成值"), rewardSelectAddAttribute);
        rewardSelectCrystalNum = EditorGUILayout.IntField(new GUIContent("魔晶数量", "魔晶道具的基础数量"), rewardSelectCrystalNum);
        rewardSelectCreateEquipNum = EditorGUILayout.IntField(new GUIContent("装备生成数量", "生成的装备道具数量"), rewardSelectCreateEquipNum);
        rewardSelectCreateItemNum = EditorGUILayout.IntField(new GUIContent("道具生成数量", "生成的道具总数（包含装备）"), rewardSelectCreateItemNum);
        rewardSelectNumMax = EditorGUILayout.IntField(new GUIContent("最大选择次数", "玩家可以选择奖励的最大次数"), rewardSelectNumMax);
        rewardSelectEquipDemonLordRate = EditorGUILayout.Slider(new GUIContent("魔王专属概率", "装备是魔王专属的概率 (0-1)"), rewardSelectEquipDemonLordRate, 0f, 1f);
        EditorGUILayout.EndVertical();

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    #endregion

    #region 终焉议会测试
    /// <summary>
    /// 选择议案和存档槽位，启动普通议会或全部固定议员测试。
    /// </summary>
    private void DrawDoomCouncilTest()
    {
        showDoomCouncilTest = EditorGUILayout.Foldout(showDoomCouncilTest, "📜 终焉议会测试", true);
        if (!showDoomCouncilTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);
        EnsureDoomCouncilBillOptions();

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始终焉议会", GUILayout.Height(30)))
        {
            if (TryGetSelectedDoomCouncilBillId(out long billId))
                StartTest(new TestRequest { billId = billId, saveSlot = doomCouncilTestSaveSlot });
            else
                EditorUtility.DisplayDialog("提示", "议案列表为空，请点「刷新列表」或检查配置表导出。", "确定");
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space(3);

        // 直接进入议会并加载所有固定议员(用于测试全部固定议员的显示/参数)
        GUI.backgroundColor = new Color(0.4f, 0.6f, 0.9f);
        if (GUILayout.Button("▶️ 查看所有固定议员", GUILayout.Height(30)))
        {
            if (TryGetSelectedDoomCouncilBillId(out long billId))
                StartTest(new TestRequest { billId = billId, saveSlot = doomCouncilTestSaveSlot, allFixed = true });
            else
                EditorUtility.DisplayDialog("提示", "议案列表为空，请点「刷新列表」或检查配置表导出。", "确定");
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("「查看所有固定议员」会跳过随机议员生成，直接把配置表中所有议会固定议员(npc_type=2)各生成 1 名放入议会，用于测试其显示与参数。", MessageType.Info);
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("议会议案", EditorStyles.boldLabel);
        if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
        {
            // 配置重导后清空下拉与 Cfg 缓存，下次绘制时重新读取
            doomCouncilBillOptions = null;
            doomCouncilBillIds = null;
            ClearCfgBaseStaticCache(typeof(DoomCouncilInfoCfg));
        }
        if (GUILayout.Button("📂 配置表", GUILayout.Width(90)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_doom_council_info[终焉议会信息].xlsx");
            if (File.Exists(path))
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            else
                EditorUtility.DisplayDialog("文件未找到", $"找不到终焉议会配置表:\n{path}", "确定");
        }
        EditorGUILayout.EndHorizontal();

        if (doomCouncilBillOptions == null || doomCouncilBillOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("未读取到议会议案，请检查配置表导出或点「刷新列表」。", MessageType.Warning);
        }
        else
        {
            doomCouncilBillSelectIndex = EditorGUILayout.Popup(
                new GUIContent("议案选择", "列出全部议案(不按研究解锁过滤)，选项包含议案 ID、名称与内容"),
                Mathf.Clamp(doomCouncilBillSelectIndex, 0, doomCouncilBillOptions.Length - 1),
                doomCouncilBillOptions);
        }
        doomCouncilTestSaveSlot = EditorGUILayout.IntPopup(
            new GUIContent("存档槽位", "0=使用当前测试数据；1~3=读取对应存档作为运行时数据；全程测试模拟，不写回真实存档"),
            doomCouncilTestSaveSlot,
            new[] { new GUIContent("当前测试数据"), new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 0, 1, 2, 3 });
        EditorGUILayout.EndVertical();

        EditorGUILayout.HelpBox("选择存档 1~3 时会读取该存档的魔王、魔物、背包、资源与议员好感等数据开始议会；测试过程仅在内存模拟，不会写回真实存档。", MessageType.Info);
        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 懒加载议会议案下拉选项([id] 名称 - 内容，按 id 排序，不做研究解锁过滤)
    /// </summary>
    private void EnsureDoomCouncilBillOptions()
    {
        if (doomCouncilBillOptions != null) return;
        var allData = DoomCouncilInfoCfg.GetAllArrayData();
        var dicLanguage = LoadLanguageForCn("Language_DoomCouncilInfo_cn.txt");
        var listEntries = new List<KeyValuePair<long, GUIContent>>();
        for (int i = 0; i < allData.Length; i++)
        {
            var info = allData[i];
            if (info == null) continue;
            dicLanguage.TryGetValue(info.name, out LanguageBean nameBean);
            dicLanguage.TryGetValue(info.details, out LanguageBean detailsBean);
            string billName = string.IsNullOrWhiteSpace(nameBean?.content) ? "(未命名)" : nameBean.content;
            string billDetails = string.IsNullOrWhiteSpace(detailsBean?.content_1) ? "(无内容)" : detailsBean.content_1;
            // 下拉按单行展示，避免配置中的换行截断后续选项
            billName = billName.Replace("\r", " ").Replace("\n", " ").Trim();
            billDetails = billDetails.Replace("\r", " ").Replace("\n", " ").Trim();
            listEntries.Add(new KeyValuePair<long, GUIContent>(info.id, new GUIContent($"[{info.id}] {billName} - {billDetails}")));
        }
        listEntries.Sort((a, b) => a.Key.CompareTo(b.Key));
        doomCouncilBillOptions = new GUIContent[listEntries.Count];
        doomCouncilBillIds = new long[listEntries.Count];
        for (int i = 0; i < listEntries.Count; i++)
        {
            doomCouncilBillIds[i] = listEntries[i].Key;
            doomCouncilBillOptions[i] = listEntries[i].Value;
        }
    }

    /// <summary>
    /// 获取当前下拉选中的议案 ID(列表为空时返回 false)
    /// </summary>
    private bool TryGetSelectedDoomCouncilBillId(out long billId)
    {
        billId = 0;
        if (doomCouncilBillIds == null || doomCouncilBillIds.Length == 0) return false;
        int index = Mathf.Clamp(doomCouncilBillSelectIndex, 0, doomCouncilBillIds.Length - 1);
        billId = doomCouncilBillIds[index];
        return true;
    }
    #endregion

    #region 其他测试入口

    /// <summary>启动研究界面测试。</summary>
    private void DrawResearchTest()
    {
        showResearchTest = EditorGUILayout.Foldout(showResearchTest, "🔬 研究 UI 测试", true);
        if (!showResearchTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 打开研究 UI", GUILayout.Height(30)))
            StartTest();
        GUI.backgroundColor = Color.white;

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>配置并启动深渊馈赠界面测试。</summary>
    private void DrawAbyssalBlessingTest()
    {
        showAbyssalBlessingTest = EditorGUILayout.Foldout(showAbyssalBlessingTest, "🌀 深渊馈赠 UI 测试", true);
        if (!showAbyssalBlessingTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 打开深渊馈赠 UI", GUILayout.Height(30)))
            StartTest(new TestRequest { blessingIds = abyssalBlessingTestIds });
        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(10);

        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("深渊馈赠 IDs （最多展示前 3 个）", EditorStyles.boldLabel);

        for (int i = 0; i < abyssalBlessingTestIds.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"馈赠 {i + 1}", GUILayout.Width(60));
            abyssalBlessingTestIds[i] = EditorGUILayout.LongField(abyssalBlessingTestIds[i]);
            if (GUILayout.Button("🗑️", GUILayout.Width(30)))
            {
                abyssalBlessingTestIds.RemoveAt(i);
                break;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space(5);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("➕ 添加馈赠"))
        {
            abyssalBlessingTestIds.Add(0);
        }
        if (abyssalBlessingTestIds.Count > 0 && GUILayout.Button("🗑️ 移除最后一个"))
        {
            abyssalBlessingTestIds.RemoveAt(abyssalBlessingTestIds.Count - 1);
        }
        if (GUILayout.Button("📂 配置表", GUILayout.Width(100)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_abyssal_blessing_info[深渊馈赠信息].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到深渊馈赠配置表:\n{path}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 通过测试启动器进入正常游戏流程，无需切换到 GameScene。
    /// </summary>
    private void DrawNormalGameTest()
    {
        showNormalGameTest = EditorGUILayout.Foldout(showNormalGameTest, "🎬 正常游戏启动", true);
        if (!showNormalGameTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 正常启动游戏", GUILayout.Height(30)))
            StartTest();
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("走与正式游戏一致的开始流程：清理运行时数据 → 加载基地场景 → 打开主菜单(UIMainStart)。无需切换到 GameScene。", MessageType.Info);

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 启动粒子特效面板，可下拉选择特效并在 10×10 平面随机位置播放。
    /// </summary>
    private void DrawEffectTest()
    {
        showEffectTest = EditorGUILayout.Foldout(showEffectTest, "✨ 粒子特效测试", true);
        if (!showEffectTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始粒子特效测试", GUILayout.Height(30)))
            StartTest();
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("打开纯代码特效测试面板(不依赖预制)：下拉选择特效id，点播放后在10x10平面(顶面高度0)上方1格随机位置播放。注意：持久型特效为全局单例，同一特效重复播放会复用/移动原实例。", MessageType.Info);

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 校验并记录说话 NPC 与自由文本，启动对话展示。
    /// </summary>
    private void DrawConversationTest()
    {
        showConversationTest = EditorGUILayout.Foldout(showConversationTest, "💬 对话系统测试", true);
        if (!showConversationTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        // 说话NPC选择(下拉 + 手动输入)
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("说话 NPC", EditorStyles.boldLabel);
        if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
        {
            //配置重导后清空选项缓存，下次绘制时重建
            conversationTestNpcOptions = null;
            //Cfg 的 static 缓存只加载一次(不随 JSON 重导失效)，需一并清掉才能读到新行
            ClearCfgBaseStaticCache(typeof(NpcInfoCfg));
        }
        if (GUILayout.Button("📂 NPC配置表", GUILayout.Width(100)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_npc_info[NPC信息].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到 NPC 配置表:\n{path}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();

        //NPC下拉选项懒加载(id + 中文名)
        EnsureConversationTestNpcOptions();
        if (conversationTestNpcOptions == null || conversationTestNpcOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("未读取到 NPC 配置，请检查配置表导出或点「刷新列表」。", MessageType.Warning);
        }
        else
        {
            conversationTestNpcSelectIndex = EditorGUILayout.Popup(
                new GUIContent("NPC 下拉选择", "从 NpcInfo 配置表选择说话NPC(id + 中文名)；「手动 NPC ID」非 0 时优先于下拉"),
                Mathf.Clamp(conversationTestNpcSelectIndex, 0, conversationTestNpcOptions.Length - 1),
                conversationTestNpcOptions);
        }
        conversationTestNpcId = EditorGUILayout.LongField(new GUIContent("手动 NPC ID", "非 0 时优先于下拉选择；NPC ID 为 long(议会随机议员等大 id 超 int 上限)"), conversationTestNpcId);
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(5);

        // 对话文本(自由输入)
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField(new GUIContent("对话文本", "要展示的对话内容(自由输入，不走多语言)，点击开始后由对话系统逐字展示"));
        conversationTestContent = EditorGUILayout.TextArea(conversationTestContent, GUILayout.MinHeight(60));
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(10);

        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始对话展示", GUILayout.Height(30)))
        {
            //解析目标NPC：手动ID非0优先，否则取下拉选择
            long targetNpcId = conversationTestNpcId;
            if (targetNpcId == 0)
            {
                if (conversationTestNpcIds == null || conversationTestNpcIds.Length == 0)
                {
                    EditorUtility.DisplayDialog("提示", "NPC 列表为空，请点「刷新列表」或改用手动 NPC ID。", "确定");
                    return;
                }
                int index = Mathf.Clamp(conversationTestNpcSelectIndex, 0, conversationTestNpcIds.Length - 1);
                targetNpcId = conversationTestNpcIds[index];
            }
            if (NpcInfoCfg.GetItemData(targetNpcId) == null)
            {
                EditorUtility.DisplayDialog("提示", $"找不到 NPC 配置: {targetNpcId}", "确定");
                return;
            }
            if (conversationTestContent.IsNull())
            {
                EditorUtility.DisplayDialog("提示", "对话文本为空，请输入要展示的文本。", "确定");
                return;
            }
            StartTest(new TestRequest { npcId = targetNpcId, conversation = conversationTestContent });
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("在测试场景直接打开对话界面(UIGameConversation)：显示所选NPC的名字/头像，逐字展示输入文本(带说话音效)，文本动画播完后再点背景关闭。贿赂入口为真实逻辑，已开启测试模拟不会写回真实存档。", MessageType.Info);

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 懒加载对话测试NPC下拉选项(id + 中文名，按id排序)
    /// </summary>
    private void EnsureConversationTestNpcOptions()
    {
        if (conversationTestNpcOptions != null) return;
        BuildNpcOptions(false, out conversationTestNpcOptions, out conversationTestNpcIds);
    }

    /// <summary>
    /// 校验并记录故事 ID 和存档槽位，启动故事演出。
    /// </summary>
    private void DrawStoryTest()
    {
        showStoryTest = EditorGUILayout.Foldout(showStoryTest, "📖 故事演出测试", true);
        if (!showStoryTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        // 测试故事选择(下拉 + 手动输入)
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("测试故事", EditorStyles.boldLabel);
        if (GUILayout.Button("🔄 刷新列表", GUILayout.Width(90)))
        {
            //配置重导后清空选项缓存，下次绘制时重建
            storyTestOptions = null;
            //Cfg 的 static 缓存只加载一次(不随 JSON 重导失效)，需一并清掉才能读到新行
            ClearCfgBaseStaticCache(typeof(StoryInfoCfg));
        }
        if (GUILayout.Button("📂 故事配置表", GUILayout.Width(100)))
        {
            string path = Path.Combine(Application.dataPath, "Data/Excel/excel_story_info[故事信息].xlsx");
            if (File.Exists(path))
            {
                Application.OpenURL("file:///" + path.Replace("\\", "/"));
            }
            else
            {
                EditorUtility.DisplayDialog("文件未找到", $"找不到故事配置表:\n{path}", "确定");
            }
        }
        EditorGUILayout.EndHorizontal();

        //故事下拉选项懒加载(id + 中文名 + 触发类型/场景/条件)
        EnsureStoryTestOptions();
        if (storyTestOptions == null || storyTestOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("未读取到故事配置，请检查配置表导出或点「刷新列表」。", MessageType.Warning);
        }
        else
        {
            storyTestSelectIndex = EditorGUILayout.Popup(
                new GUIContent("故事下拉选择", "从 StoryInfo 配置表选择要测试的故事；「手动故事ID」非 0 时优先于下拉"),
                Mathf.Clamp(storyTestSelectIndex, 0, storyTestOptions.Length - 1),
                storyTestOptions);
        }
        storyTestId = EditorGUILayout.LongField(new GUIContent("手动故事ID", "非 0 时优先于下拉选择；StoryInfo.id"), storyTestId);
        //存档槽位选择(0=当前测试数据,1~3=读取对应存档作为运行时数据;全程测试模拟不写回真实存档)
        storyTestSaveSlot = EditorGUILayout.IntPopup(
            new GUIContent("存档槽位", "0=使用当前测试数据(InitTestData 伪造数据)；1~3=读取对应存档槽位(UserData_1/2/3)作为运行时数据进行故事测试(测试模拟,不写回真实存档)"),
            storyTestSaveSlot,
            new[] { new GUIContent("当前测试数据"), new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 0, 1, 2, 3 });
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(10);

        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 播放故事演出", GUILayout.Height(30)))
        {
            //解析目标故事：手动ID非0优先，否则取下拉选择
            long targetStoryId = storyTestId;
            if (targetStoryId == 0)
            {
                if (storyTestIds == null || storyTestIds.Length == 0)
                {
                    EditorUtility.DisplayDialog("提示", "故事列表为空，请点「刷新列表」或改用手动故事ID。", "确定");
                    return;
                }
                int index = Mathf.Clamp(storyTestSelectIndex, 0, storyTestIds.Length - 1);
                targetStoryId = storyTestIds[index];
            }
            if (StoryInfoCfg.GetItemData(targetStoryId) == null)
            {
                EditorUtility.DisplayDialog("提示", $"找不到故事配置: {targetStoryId}", "确定");
                return;
            }
            StartTest(new TestRequest { storyId = targetStoryId, saveSlot = storyTestSaveSlot });
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("按故事配置的演出场景自动进入对应场景(基地/战斗/终焉议会)后强制播放演出；战斗场景用内置默认测试战斗数据。存档槽位选 1~3 时先读取该存档作为运行时数据(基地场景故事可看到真实基地状态),全程测试模拟不写回真实存档；测试场景不注册自动触发,这里直接调 StoryHandler.PlayStory。", MessageType.Info);

        EditorGUILayout.Space(10);

        // 清除存档故事演出数据(删除指定槽位的 UserStory 拆分存档,让故事触发条件重新生效,便于反复测试真实演出)
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("清除存档故事演出数据", EditorStyles.boldLabel);
        //槽位切换后旧状态文本/已播故事下拉失效,清空待重新查询
        EditorGUI.BeginChangeCheck();
        storyTestClearSlot = EditorGUILayout.IntPopup(
            new GUIContent("目标存档槽位", "要清除故事演出已播记录的存档槽位(UserStory_{槽位} 拆分存档);仅 1~3 真实存档"),
            storyTestClearSlot,
            new[] { new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 1, 2, 3 });
        if (EditorGUI.EndChangeCheck())
        {
            storyTestClearStatus = null;
            storyTestRemoveOptions = null;
            storyTestRemoveIds = null;
            storyTestRemoveSelectIndex = 0;
        }
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("🔍 查询状态", GUILayout.Width(90)))
        {
            RefreshStoryClearStatus();
        }
        EditorGUILayout.LabelField(storyTestClearStatus ?? "未查询", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
        GUI.backgroundColor = new Color(0.9f, 0.5f, 0.4f);
        if (GUILayout.Button("🗑️ 清除该存档的故事演出数据", GUILayout.Height(24)))
        {
            ClearStoryDataForSlot(storyTestClearSlot);
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.HelpBox("删除指定槽位的故事演出已播记录(UserStory 拆分存档),故事触发条件将重新生效,便于进游戏反复测试同一存档的真实演出;不影响主档与其它数据。若游戏正在运行且当前加载的正是该槽位,会同步清空运行时内存记录。", MessageType.None);

        EditorGUILayout.Space(5);
        // 删除指定故事(仅移除选中故事的一条已播记录,其余保留;选项来自「查询状态」时构建的已播记录)
        EditorGUILayout.LabelField("删除指定故事(仅移除一条已播记录)", EditorStyles.boldLabel);
        if (storyTestRemoveOptions == null || storyTestRemoveOptions.Length == 0)
        {
            EditorGUILayout.HelpBox("暂无可删除的已播故事,请先点「🔍 查询状态」或该槽位无已播记录。", MessageType.Info);
        }
        else
        {
            storyTestRemoveSelectIndex = EditorGUILayout.Popup(
                new GUIContent("已播故事", "从该槽位已播记录中选择要单独删除的故事(先「🔍 查询状态」刷新列表)"),
                Mathf.Clamp(storyTestRemoveSelectIndex, 0, storyTestRemoveOptions.Length - 1),
                storyTestRemoveOptions);
            GUI.backgroundColor = new Color(0.9f, 0.5f, 0.4f);
            if (GUILayout.Button("🗑️ 删除指定的故事数据", GUILayout.Height(24)))
            {
                long targetStoryId = storyTestRemoveIds[Mathf.Clamp(storyTestRemoveSelectIndex, 0, storyTestRemoveIds.Length - 1)];
                RemoveStoryDataForSlot(storyTestClearSlot, targetStoryId);
            }
            GUI.backgroundColor = Color.white;
        }
        EditorGUILayout.HelpBox("仅删除下拉选中故事的已播记录(其它已播故事保留),该故事触发条件重新生效;不影响主档与其它数据。若游戏正在运行且当前加载的正是该槽位,会同步清空运行时内存中的该条记录。", MessageType.None);
        EditorGUILayout.EndVertical();

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 刷新清除区的存档故事数据状态显示(已播故事数量)并重建已播故事下拉(删除指定故事用)
    /// </summary>
    private void RefreshStoryClearStatus()
    {
        var service = new UserDataService(storyTestClearSlot);
        var storyData = service.LoadStoryData();
        BuildStoryRemoveOptions(storyData);
        if (storyData == null)
        {
            storyTestClearStatus = "该槽位暂无故事存档(无已播记录)";
            return;
        }
        int count = storyData.GetDicPlayedStory().Count;
        storyTestClearStatus = count > 0 ? $"已播放 {count} 个故事" : "故事存档存在,无已播记录";
    }

    /// <summary>
    /// 构建已播故事下拉选项(id + 中文名,按id排序;空/无已播记录时清成 null)
    /// 中文名直读 Language_StoryInfo_cn.txt,不切 LanguageCfg 语言——避免 Inspector 绘制时篡改正在运行游戏的语言
    /// </summary>
    private void BuildStoryRemoveOptions(UserStoryBean storyData)
    {
        storyTestRemoveOptions = null;
        storyTestRemoveIds = null;
        storyTestRemoveSelectIndex = 0;
        if (storyData == null || storyData.GetDicPlayedStory().Count == 0)
            return;
        Dictionary<long, LanguageBean> dicLanguage = LoadLanguageForCn("Language_StoryInfo_cn.txt");
        var listEntries = new List<KeyValuePair<long, GUIContent>>();
        foreach (var kv in storyData.GetDicPlayedStory())
        {
            var storyInfo = StoryInfoCfg.GetItemData(kv.Key);
            string storyName = "(未配置名字)";
            if (storyInfo != null && storyInfo.name != 0 && dicLanguage.TryGetValue(storyInfo.name, out LanguageBean languageBean) && !languageBean.content.IsNull())
                storyName = languageBean.content;
            listEntries.Add(new KeyValuePair<long, GUIContent>(kv.Key, new GUIContent($"{kv.Key}  {storyName}")));
        }
        //按 id 排序保证下拉顺序稳定(与故事测试下拉一致)
        listEntries.Sort((a, b) => a.Key.CompareTo(b.Key));
        storyTestRemoveOptions = new GUIContent[listEntries.Count];
        storyTestRemoveIds = new long[listEntries.Count];
        for (int i = 0; i < listEntries.Count; i++)
        {
            storyTestRemoveIds[i] = listEntries[i].Key;
            storyTestRemoveOptions[i] = listEntries[i].Value;
        }
    }

    /// <summary>
    /// 清除指定槽位的故事演出数据(二次确认后删除 UserStory 拆分存档;
    /// 运行时若当前加载的正是该槽位,同步清空内存已播记录与触发条件耗尽缓存,防止后续写盘写回旧记录/触发被短路)
    /// </summary>
    /// <param name="slot">存档槽位(1~3)</param>
    private void ClearStoryDataForSlot(int slot)
    {
        if (!EditorUtility.DisplayDialog("清除故事演出数据",
            $"确定清除存档 {slot} 的故事演出已播记录吗?\n清除后该存档的故事触发条件将重新生效(不影响主档与其它数据)。",
            "清除", "取消"))
        {
            return;
        }
        var service = new UserDataService(slot);
        service.DeleteStoryData();
        //游戏运行中且当前加载的正是该槽位:同步清内存,保持与磁盘一致
        if (Application.isPlaying)
        {
            var userData = GameDataHandler.Instance.manager.GetUserData();
            if (userData != null && userData.saveIndex == slot)
            {
                userData.GetUserStoryData().GetDicPlayedStory().Clear();
                var storyManager = StoryHandler.Instance.manager;
                storyManager.setExhaustedCondition.Clear();
                storyManager.exhaustedForStoryData = null;
            }
        }
        RefreshStoryClearStatus();
        EditorUtility.DisplayDialog("完成", $"已清除存档 {slot} 的故事演出数据。", "确定");
    }

    /// <summary>
    /// 删除指定槽位的单个故事已播记录(二次确认后仅移除该故事,其余保留;
    /// 运行时若当前加载的正是该槽位,同步清空内存中的该条记录与触发条件耗尽缓存,防止后续写盘写回旧记录/触发被短路)
    /// </summary>
    /// <param name="slot">存档槽位(1~3)</param>
    /// <param name="storyId">故事ID(StoryInfo.id)</param>
    private void RemoveStoryDataForSlot(int slot, long storyId)
    {
        if (!EditorUtility.DisplayDialog("删除故事演出数据",
            $"确定删除存档 {slot} 的该条故事已播记录吗?\n故事ID:{storyId}\n仅移除这条记录,其余已播故事保留;该故事触发条件重新生效(不影响主档与其它数据)。",
            "删除", "取消"))
        {
            return;
        }
        var service = new UserDataService(slot);
        service.RemoveStoryData(storyId);
        //游戏运行中且当前加载的正是该槽位:同步清内存,保持与磁盘一致
        if (Application.isPlaying)
        {
            var userData = GameDataHandler.Instance.manager.GetUserData();
            if (userData != null && userData.saveIndex == slot)
            {
                userData.GetUserStoryData().RemoveStoryPlayed(storyId);
                var storyManager = StoryHandler.Instance.manager;
                storyManager.setExhaustedCondition.Clear();
                storyManager.exhaustedForStoryData = null;
            }
        }
        RefreshStoryClearStatus();
        EditorUtility.DisplayDialog("完成", $"已删除存档 {slot} 的故事数据(故事ID:{storyId})。", "确定");
    }

    /// <summary>
    /// 懒加载故事测试下拉选项(id + 中文名 + [触发类型/场景/条件]，按id排序)
    /// 中文名直读 Language_StoryInfo_cn.txt，不切 LanguageCfg 语言——避免 Inspector 绘制时篡改正在运行游戏的语言。
    /// </summary>
    private void EnsureStoryTestOptions()
    {
        if (storyTestOptions != null) return;
        var allData = StoryInfoCfg.GetAllArrayData();
        Dictionary<long, LanguageBean> dicLanguage = LoadLanguageForCn("Language_StoryInfo_cn.txt");
        var listEntries = new List<KeyValuePair<long, GUIContent>>();
        for (int i = 0; i < allData.Length; i++)
        {
            var storyInfo = allData[i];
            if (storyInfo == null) continue;
            //先检查多语言行是否存在，避免 name_language 对缺失行刷 LogError
            string storyName;
            if (storyInfo.name != 0 && dicLanguage.TryGetValue(storyInfo.name, out LanguageBean languageBean) && !languageBean.content.IsNull())
            {
                storyName = languageBean.content;
            }
            else
            {
                storyName = "(未配置名字)";
            }
            listEntries.Add(new KeyValuePair<long, GUIContent>(storyInfo.id, new GUIContent($"{storyInfo.id}  {storyName}  [{storyInfo.GetTriggerType()}/{storyInfo.GetSceneType()}/{storyInfo.GetTriggerCondition()}]")));
        }
        //按 id 排序保证下拉顺序稳定
        listEntries.Sort((a, b) => a.Key.CompareTo(b.Key));
        storyTestOptions = new GUIContent[listEntries.Count];
        storyTestIds = new long[listEntries.Count];
        for (int i = 0; i < listEntries.Count; i++)
        {
            storyTestIds[i] = listEntries[i].Key;
            storyTestOptions[i] = listEntries[i].Value;
        }
    }

    /// <summary>
    /// 构建 NPC 下拉选项(id + 中文名，按id排序；withManualPlaceholder 时首项插入"(手动输入)"占位，选中不改动ID)。
    /// 中文名直读 Language_NpcInfo_cn.txt，不切 LanguageCfg 语言——避免 Inspector 绘制时篡改正在运行游戏的语言。
    /// </summary>
    /// <param name="withManualPlaceholder">首项是否插入"(手动输入)"占位(战斗测试的逐行下拉需要，对话测试不需要)</param>
    /// <param name="options">输出下拉选项</param>
    /// <param name="ids">输出选项对应的 NPC ID</param>
    private void BuildNpcOptions(bool withManualPlaceholder, out GUIContent[] options, out long[] ids)
    {
        var allData = NpcInfoCfg.GetAllArrayData();
        //加载中文多语言(NpcInfo.name → Language_NpcInfo_cn.txt)
        Dictionary<long, LanguageBean> dicLanguage = LoadLanguageForCn("Language_NpcInfo_cn.txt");
        var listEntries = new List<KeyValuePair<long, GUIContent>>();
        for (int i = 0; i < allData.Length; i++)
        {
            var npcInfo = allData[i];
            if (npcInfo == null) continue;
            //先检查多语言行是否存在，避免 name_language 对缺失行刷 LogError
            string npcName;
            if (npcInfo.name == 0)
            {
                //随机议员没有配置名字，用通用称谓展示
                npcName = npcInfo.GetNpcType() == NpcTypeEnum.CouncilorRandom ? "(随机议员)" : "(无名字)";
            }
            else if (dicLanguage.TryGetValue(npcInfo.name, out LanguageBean languageBean) && !languageBean.content.IsNull())
            {
                npcName = languageBean.content;
            }
            else
            {
                npcName = "(未配置名字)";
            }
            //BOSS前置 [BOSS] 标记便于下拉中识别(判定取 NpcInfoBean.IsBoss: 备注含boss字样)
            string bossTag = npcInfo.IsBoss() ? "[BOSS] " : "";
            listEntries.Add(new KeyValuePair<long, GUIContent>(npcInfo.id, new GUIContent($"{npcInfo.id}  {bossTag}{npcName}")));
        }
        //按 id 排序保证下拉顺序稳定
        listEntries.Sort((a, b) => a.Key.CompareTo(b.Key));
        int offset = withManualPlaceholder ? 1 : 0;
        options = new GUIContent[listEntries.Count + offset];
        ids = new long[listEntries.Count + offset];
        if (withManualPlaceholder)
        {
            options[0] = new GUIContent("(手动输入)");
            ids[0] = 0;
        }
        for (int i = 0; i < listEntries.Count; i++)
        {
            ids[i + offset] = listEntries[i].Key;
            options[i + offset] = listEntries[i].Value;
        }
    }

    /// <summary>
    /// 选择存档、目标生物及成功率，按点击时的生物 UUID 启动献祭。
    /// </summary>
    private void DrawCreatureSacrificeTest()
    {
        showCreatureSacrificeTest = EditorGUILayout.Foldout(showCreatureSacrificeTest, "🔮 献祭升级测试", true);
        if (!showCreatureSacrificeTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        // 存档槽位选择 + 加载存档生物
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        int previousSlot = sacrificeTestSaveSlot;
        sacrificeTestSaveSlot = EditorGUILayout.IntPopup(
            new GUIContent("存档槽位", "要读取数据的存档槽位(1~3，与游戏一致：UserData_1/2/3)"),
            sacrificeTestSaveSlot,
            new[] { new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 1, 2, 3 });
        if (previousSlot != sacrificeTestSaveSlot)
        {
            sacrificeTestCreatureUUIds.Clear();
            sacrificeTestCreatureNames = Array.Empty<GUIContent>();
            sacrificeTestSelectIndex = 0;
        }
        if (GUILayout.Button("📂 加载存档生物", GUILayout.Width(120)))
        {
            LoadSacrificeTestCreatures();
        }
        EditorGUILayout.EndHorizontal();

        // 目标生物选择
        if (sacrificeTestCreatureNames != null && sacrificeTestCreatureNames.Length > 0)
        {
            sacrificeTestSelectIndex = EditorGUILayout.Popup(
                new GUIContent("目标生物", "从该存档背包中选取要升级的目标生物"),
                sacrificeTestSelectIndex,
                sacrificeTestCreatureNames);
        }
        else
        {
            EditorGUILayout.HelpBox("请先点击「加载存档生物」读取该存档背包中的生物。", MessageType.Info);
        }
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(5);

        // 成功率设置
        EditorGUILayout.BeginVertical("box");
        sacrificeTestUseManualRate = EditorGUILayout.Toggle(
            new GUIContent("手动成功率", "勾选则用手动指定成功率掷骰；不勾选则使用该存档真实数据按公式计算"),
            sacrificeTestUseManualRate);
        if (sacrificeTestUseManualRate)
        {
            sacrificeTestManualRate = EditorGUILayout.Slider(
                new GUIContent("成功率", "手动指定的献祭成功率(0~1)"),
                sacrificeTestManualRate, 0f, 1f);
        }
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(10);

        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始献祭升级测试", GUILayout.Height(30)))
        {
            if (sacrificeTestCreatureUUIds == null || sacrificeTestCreatureUUIds.Count == 0)
            {
                EditorUtility.DisplayDialog("提示", "请先加载存档生物并选择目标生物。", "确定");
            }
            else
            {
                int index = Mathf.Clamp(sacrificeTestSelectIndex, 0, sacrificeTestCreatureUUIds.Count - 1);
                StartTest(new TestRequest
                {
                    saveSlot = sacrificeTestSaveSlot,
                    creatureUUId = sacrificeTestCreatureUUIds[index],
                    useManualRate = sacrificeTestUseManualRate,
                    manualRate = sacrificeTestManualRate
                });
            }
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("读取所选存档的真实数据作为运行时数据，进入基地后直接对目标生物发起献祭。结算不会写回真实存档。", MessageType.Info);

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 加载所选存档槽位的背包生物，填充目标生物下拉选项(仅 Editor，不修改运行时数据)
    /// </summary>
    private void LoadSacrificeTestCreatures()
    {
        UserDataService dataService = new UserDataService();
        dataService.ChangeSlot(sacrificeTestSaveSlot);
        UserDataBean userData = dataService.Load(false);
        sacrificeTestCreatureUUIds = new List<string>();
        var listBackpackCreature = userData?.GetUserBackpackCreatureData().listBackpackCreature;
        if (userData == null || listBackpackCreature == null || listBackpackCreature.Count == 0)
        {
            sacrificeTestCreatureNames = new GUIContent[0];
            sacrificeTestSelectIndex = 0;
            EditorUtility.DisplayDialog("提示", $"存档 {sacrificeTestSaveSlot} 不存在或没有背包生物数据。", "确定");
            return;
        }
        List<GUIContent> listNames = new List<GUIContent>();
        for (int i = 0; i < listBackpackCreature.Count; i++)
        {
            var creatureData = listBackpackCreature[i];
            sacrificeTestCreatureUUIds.Add(creatureData.creatureUUId);
            listNames.Add(new GUIContent($"[{i}] {creatureData.creatureName} (id:{creatureData.creatureId} Lv.{creatureData.level} 稀有度:{creatureData.rarity})"));
        }
        sacrificeTestCreatureNames = listNames.ToArray();
        sacrificeTestSelectIndex = Mathf.Clamp(sacrificeTestSelectIndex, 0, sacrificeTestCreatureNames.Length - 1);
    }

    /// <summary>
    /// 按所选存档、容器数量和加速等级启动魔物进阶测试。
    /// </summary>
    private void DrawCreatureVatTest()
    {
        showCreatureVatTest = EditorGUILayout.Foldout(showCreatureVatTest, "🧪 魔物进阶测试", true);
        if (!showCreatureVatTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        // 存档槽位选择
        EditorGUILayout.BeginVertical("box");
        creatureVatTestSaveSlot = EditorGUILayout.IntPopup(
            new GUIContent("存档槽位", "要读取数据的存档槽位(1~3，与游戏一致：UserData_1/2/3)"),
            creatureVatTestSaveSlot,
            new[] { new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 1, 2, 3 });
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(5);

        // 解锁项:VAT数量 / 加速等级 —— 均为自由选择具体解锁几级(滑条拉满即全解锁,默认拉满)
        EditorGUILayout.BeginVertical("box");
        creatureVatTestVatNum = EditorGUILayout.IntSlider(
            new GUIContent("解锁VAT数量", $"本次测试解锁的升阶容器数量({CREATURE_VAT_TEST_VAT_NUM_MIN}~{CREATURE_VAT_TEST_VAT_NUM_MAX})；拉满={CREATURE_VAT_TEST_VAT_NUM_MAX}即全解锁"),
            creatureVatTestVatNum, CREATURE_VAT_TEST_VAT_NUM_MIN, CREATURE_VAT_TEST_VAT_NUM_MAX);
        creatureVatTestProgressLevel = EditorGUILayout.IntSlider(
            new GUIContent("解锁加速等级", $"魔晶加速研究等级(0~{CREATURE_VAT_TEST_PROGRESS_LEVEL_MAX})；0=加速锁定(隐藏加速按钮)，等级=每次加速推进秒数，拉满={CREATURE_VAT_TEST_PROGRESS_LEVEL_MAX}即全解锁"),
            creatureVatTestProgressLevel, 0, CREATURE_VAT_TEST_PROGRESS_LEVEL_MAX);
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(10);

        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始魔物进阶测试", GUILayout.Height(30)))
            StartTest(new TestRequest { saveSlot = creatureVatTestSaveSlot, vatNum = creatureVatTestVatNum, progressLevel = creatureVatTestProgressLevel });
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("读取所选存档的真实数据作为运行时数据，进入基地后直接打开魔物进阶UI。全程只是模拟(测试模拟标记，不会写回真实存档)。", MessageType.Info);

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    /// <summary>
    /// 按所选存档和投入数量上限启动魔汁机测试。
    /// </summary>
    private void DrawCreatureJuicerTest()
    {
        showCreatureJuicerTest = EditorGUILayout.Foldout(showCreatureJuicerTest, "🧃 魔汁机测试", true);
        if (!showCreatureJuicerTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        // 存档槽位选择
        EditorGUILayout.BeginVertical("box");
        juicerTestSaveSlot = EditorGUILayout.IntPopup(
            new GUIContent("存档槽位", "要读取数据的存档槽位(1~3，与游戏一致：UserData_1/2/3)"),
            juicerTestSaveSlot,
            new[] { new GUIContent("存档 1"), new GUIContent("存档 2"), new GUIContent("存档 3") },
            new[] { 1, 2, 3 });
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(5);

        // 解锁项:投入魔物可选上限 —— 自由选择具体上限(基础5+JuicerNum研究等级,拉满即全解锁,默认拉满)
        EditorGUILayout.BeginVertical("box");
        juicerTestCreatureMax = EditorGUILayout.IntSlider(
            new GUIContent("投入魔物上限", $"本次测试的投入魔物可选上限({JUICER_TEST_CREATURE_NUM_MIN}~{JUICER_TEST_CREATURE_NUM_MAX})；基础{JUICER_TEST_CREATURE_NUM_MIN}+JuicerNum研究等级，拉满={JUICER_TEST_CREATURE_NUM_MAX}即全解锁"),
            juicerTestCreatureMax, JUICER_TEST_CREATURE_NUM_MIN, JUICER_TEST_CREATURE_NUM_MAX);
        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(10);

        // 运行按钮
        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始魔汁机测试", GUILayout.Height(30)))
            StartTest(new TestRequest { saveSlot = juicerTestSaveSlot, juicerCreatureMax = juicerTestCreatureMax });
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("读取所选存档的真实数据作为运行时数据，进入基地后直接打开魔汁机UI。全程只是模拟(测试模拟标记，不会写回真实存档)。", MessageType.Info);

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }

    #endregion

    #region 战斗测试数据

    /// <summary>自定义战斗启动参数，保留长整型 ID 和测试列表，不序列化运行时战斗对象。</summary>
    private sealed class FightSettings
    {
        public int sceneId;
        public int roadNum;
        public int roadLength;
        public int attackNum;
        public float attackDelay;
        public long difficultyId;
        public List<long> enemies;
        public int cardNum;
        public List<long> cards;
        public int defenseCoreId;
        public float demonLordMP;
        public int defenseAttackMode;
        public List<FightBuffTestItem> attackBuffs;
        public List<FightBuffTestItem> defenseBuffs;
        public List<FightBuffTestItem> globalBuffs;
        public List<FightFixedAttributeItem> fixedAttributes;
        public List<AbyssalBlessingFightTestItem> blessings;
    }

    /// <summary>记录点击时的自定义战斗配置，避免域重载后依赖 Inspector 的临时状态。</summary>
    private FightSettings CaptureFightSettings()
    {
        return new FightSettings
        {
            sceneId = fightSceneId,
            roadNum = fightSceneRoadNum,
            roadLength = fightSceneRoadLength,
            attackNum = fightSceneAttackNum,
            attackDelay = fightSceneAttackDelay,
            difficultyId = fightEnemyConquerDifficultyId,
            enemies = enemyIds,
            cardNum = testDataCardNum,
            cards = fightCardIds,
            defenseCoreId = fightDefenseCoreId,
            demonLordMP = fightDemonLordMP,
            defenseAttackMode = attackModeDefenseTestId,
            attackBuffs = fightAttackSelfBuffSettings,
            defenseBuffs = fightDefenseSelfBuffSettings,
            globalBuffs = fightGlobalAttackBuffSettings,
            fixedAttributes = fightFixedAttributes,
            blessings = abyssalBlessingFightTestList
        };
    }

    /// <summary>按面板当前参数构建自定义战斗及重开快照。</summary>
    public FightBean GetTestData()
    {
        return GetTestData(CaptureFightSettings(), fightTestMode);
    }

    /// <summary>运行时根据选中的战斗子模式、难度、BUFF 和馈赠构造本场战斗。</summary>
    private static FightBean GetTestData(FightSettings settings, FightTestModeEnum mode)
    {
        // 单体测试模式：道路长度/道路数量/进攻生物数量/进攻间隔强制使用固定值
        bool isSingleUnit = mode == FightTestModeEnum.SingleUnit;
        int roadNum = isSingleUnit ? SINGLE_UNIT_ROAD_NUM : settings.roadNum;
        int roadLength = isSingleUnit ? SINGLE_UNIT_ROAD_LENGTH : settings.roadLength;
        int attackNum = isSingleUnit ? SINGLE_UNIT_ATTACK_NUM : settings.attackNum;
        float attackDelay = isSingleUnit ? SINGLE_UNIT_ATTACK_DELAY : settings.attackDelay;

        FightBeanForTest fightData = new FightBeanForTest();
        fightData.sceneRoadNum = roadNum;
        fightData.sceneRoadLength = roadLength;
        fightData.gameFightType = GameFightTypeEnum.Test;
        fightData.testAttackSelfBuffs = BuildFightTestBuffs(settings.attackBuffs);
        var defenseSelfBuffs = BuildFightTestBuffs(settings.defenseBuffs);
        fightData.testGlobalAttackBuffs = BuildFightTestBuffs(settings.globalBuffs);

        // 复用征服首关的倍率，生成各个自定义进攻波次。
        float intensityRate = 1f;
        if (settings.difficultyId != 0 &&
            FightTypeConquerInfoCfg.GetAllData().TryGetValue(settings.difficultyId, out var conquerDifficulty))
        {
            intensityRate = conquerDifficulty.GetCurrentIntensityRate(1);
        }
        fightData.fightAttackData = new FightAttackBean();
        for (int i = 0; i < attackNum; i++)
        {
            FightAttackDetailsBean fightAttackDetails = new FightAttackDetailsBean(attackDelay, settings.enemies)
            {
                intensityRate = intensityRate
            };
            fightData.fightAttackData.AddAttackQueue(fightAttackDetails);
        }
        fightData.fightAttackDataRemark = ClassUtil.DeepCopy(fightData.fightAttackData);

        // 防守方固定属性: 列表转字典(同一属性重复配置时以最后一行为准)；由 GameFightLogicTest 应用到魔王核心，此处预设到卡片生物
        fightData.dicTestDefenseFixedAttribute.Clear();
        foreach (var itemFixedAttribute in settings.fixedAttributes)
        {
            if (itemFixedAttribute == null || itemFixedAttribute.attributeType == CreatureAttributeTypeEnum.None)
                continue;
            fightData.dicTestDefenseFixedAttribute[itemFixedAttribute.attributeType] = itemFixedAttribute.value;
        }

        // 所有的卡片数据(卡片生物ID列表为空时兜底2002，避免取模除零)
        fightData.dlDefenseCreatureData.Clear();
        long[] ids = settings.cards.Count > 0 ? settings.cards.ToArray() : new long[] { 2002 };
        for (int i = 0; i < settings.cardNum; i++)
        {
            int index = i % ids.Length;
            CreatureBean itemData = new CreatureBean(ids[index]);
            itemData.AddSkinForBase();
            // 史莱姆加一个身体皮肤
            if (itemData.creatureId > 3000 && itemData.creatureId < 4000)
            {
                itemData.AddSkin(3040001);
            }
            itemData.order = i;
            fightData.dlDefenseCreatureData.Add(itemData.creatureUUId, itemData);

            // 防守方固定属性: 预设到生物数据(放置前卡片显示/召唤消耗/复活CD 读 CreatureBean.GetAttribute 即时生效；放置后战斗属性以固定基础值重算)
            if (fightData.dicTestDefenseFixedAttribute.Count > 0)
            {
                itemData.dicFixedAttribute = new Dictionary<CreatureAttributeTypeEnum, float>(fightData.dicTestDefenseFixedAttribute);
            }

            // 攻击模式测试
            if (settings.defenseAttackMode != 0)
            {
                itemData.creatureInfo.attack_mode = settings.defenseAttackMode;
            }

            itemData.testSelfBuffs = defenseSelfBuffs;
        }

        FightCreatureBean fightDefCoreData = CreatureHandler.Instance.GetFightCreatureData(settings.defenseCoreId, CreatureFightTypeEnum.FightDefenseCore);
        fightDefCoreData.creatureData.AddSkinForBase();
        fightData.fightDefenseCoreData = fightDefCoreData;
        //传递测试魔王蓝量(由 GameFightLogicTest 在防守核心创建后统一应用)
        fightData.testDemonLordMP = settings.demonLordMP;
        fightData.InitData();
        fightData.fightSceneId = settings.sceneId;

        // 设置深渊馈赠：解析"族根+等级"→具体馈赠行id存入战斗数据，由 GameFightLogicTest 在防守核心创建后统一添加
        // （不可在此直接调 BuffHandler.AddAbyssalBlessing——战斗场景尚未启动，防守核心未创建，必空引用）
        fightData.testAbyssalBlessingIds.Clear();
        foreach (var item in settings.blessings)
        {
            if (item == null) continue;
            long targetId = item.familyRootId;
            //升级链族按目标等级取对应行；可重复馈赠(level=0)直接用族根行
            if (item.level > 0)
            {
                var levelInfo = AbyssalBlessingInfoCfg.GetItemDataByFamilyLevel(item.familyRootId, item.level);
                if (levelInfo == null)
                {
                    LogUtil.LogWarning($"深渊馈赠测试：族根 {item.familyRootId} 不存在等级 {item.level} 的配置，已跳过");
                    continue;
                }
                targetId = levelInfo.id;
            }
            fightData.testAbyssalBlessingIds.Add(targetId);
        }
        return fightData;
    }

    /// <summary>
    /// 从选定的有效配置生成战斗 BUFF，跳过已移除或尚未加载的配置。
    /// </summary>
    private static List<BuffBean> BuildFightTestBuffs(List<FightBuffTestItem> settings)
    {
        var buffs = new List<BuffBean>();
        if (settings.Count == 0)
            return buffs;

        var config = BuffInfoCfg.GetAllArrayData();
        if (config == null || config.Length == 0)
            return buffs;

        var buffInfos = BuffInfoCfg.GetAllData();
        foreach (var item in settings)
        {
            if (buffInfos.ContainsKey(item.id))
                buffs.Add(new BuffBean(item.id, createRate: item.chance));
        }
        return buffs;
    }

    #endregion
}
