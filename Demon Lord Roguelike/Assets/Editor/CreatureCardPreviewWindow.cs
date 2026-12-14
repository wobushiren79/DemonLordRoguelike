using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

/// <summary>在编辑模式下用正式预制体预览生物大小卡与 BUFF，所有调整仅留在窗口。</summary>
public partial class CreatureCardPreviewWindow : EditorWindow
{
    #region 卡牌选择与状态

    /// <summary>候选的展示名和检索内容与运行时语言、存档解耦。</summary>
    private sealed class CardSource
    {
        public CreatureInfoBean creature;
        public NpcInfoBean npc;
        public string name;
        public string search;
        public long id;
    }

    private static readonly Dictionary<string, Dictionary<long, LanguageBean>> ChineseTables = new();
    private static readonly string[] SourceLabels = { "生物", "NPC" };
    private static readonly string[] CompactLabels = { "选角色", "调卡牌" };
    private static readonly string[] RarityLabels = { "N", "R", "SR", "SSR", "UR", "L", "魔王" };
    private readonly List<CardSource> sources = new();
    private readonly List<CardSource> results = new();
    private CreatureInfoBean selectedCreature;
    private NpcInfoBean selectedNpc;
    private CardSource selection;
    private int sourceTab;
    private string query = "";
    private string displayName;
    private int rarity = 1;
    private int level;
    private int appearanceSeed;
    private Vector2 sourceScroll;
    private Vector2 settingsScroll;
    private bool reloadPending;
    private bool compactSettings;
    private string loadError;

    #endregion

    #region 生命周期与数据加载

    /// <summary>从游戏工具菜单打开可停靠的预览窗口。</summary>
    [MenuItem("游戏/卡牌预览")]
    private static void OpenWindow()
    {
        bool existing = HasOpenInstances<CreatureCardPreviewWindow>();
        var window = GetWindow<CreatureCardPreviewWindow>("卡牌预览");
        if (!existing && !window.docked)
        {
            var bounds = EditorGUIUtility.GetMainWindowPosition();
            var size = new Vector2(Mathf.Min(1360f, bounds.width * 0.9f), Mathf.Min(860f, bounds.height * 0.9f));
            window.position = new Rect(bounds.center - size * 0.5f, size);
        }
        window.Show();
    }

    /// <summary>在首次布局时加载配置，防止域重载期间访问未完成导入的资源。</summary>
    private void OnEnable()
    {
        titleContent = new GUIContent("卡牌预览");
        minSize = new Vector2(780, 500);
        reloadPending = true;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += UpdatePreview;
        AssemblyReloadEvents.beforeAssemblyReload += DisposePreview;
    }

    /// <summary>释放所有临时资源并取消编辑器回调。</summary>
    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.update -= UpdatePreview;
        AssemblyReloadEvents.beforeAssemblyReload -= DisposePreview;
        DisposePreview();
        ChineseTables.Clear();
    }

    /// <summary>进入游戏前关闭预览场景，返回编辑模式后重新读表。</summary>
    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
            DisposePreview();
        if (state == PlayModeStateChange.EnteredEditMode)
            reloadPending = true;
        Repaint();
    }

    /// <summary>按表名和列号读取中文导出文本，不触发 TextHandler 或更改当前语言。</summary>
    private static string ReadText(string table, long id, int index = 0)
    {
        if (id <= 0) return "";
        if (!ChineseTables.TryGetValue(table, out var map))
        {
            map = new Dictionary<long, LanguageBean>();
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Resources/JsonText/Language_{table}_cn.txt");
            if (file != null)
            {
                var rows = JsonConvert.DeserializeObject<LanguageBean[]>(file.text);
                if (rows != null)
                    foreach (var row in rows)
                        if (row != null) map[row.id] = row;
            }
            ChineseTables[table] = map;
        }
        if (!map.TryGetValue(id, out var data)) return "";
        return (index == 0 ? data.content : index == 1 ? data.content_1 : data.content_2) ?? "";
    }

    /// <summary>手动刷新时同步清除配置字典、数组及关联索引，避免继续读到导出前的值。</summary>
    private static void RefreshConfigCaches()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
        foreach (Type cfg in new[]
        {
            typeof(CreatureInfoCfg), typeof(NpcInfoCfg), typeof(CreatureModelCfg), typeof(CreatureModelInfoCfg),
            typeof(CreatureRandomInfoCfg), typeof(SpineAnimationStateCfg), typeof(ItemsInfoCfg), typeof(ItemsTypeCfg), typeof(EquipSuitInfoCfg),
            typeof(LevelInfoCfg), typeof(RarityInfoCfg), typeof(BuffInfoCfg), typeof(BuffPreInfoCfg),
            typeof(AttackModeInfoCfg), typeof(TitleInfoCfg), typeof(NpcRelationshipInfoCfg), typeof(DoomCouncilRatingsInfoCfg)
        })
        {
            cfg.GetField("arrayData", flags)?.SetValue(null, null);
            cfg.GetField("dicData", flags)?.SetValue(null, null);
        }
        ItemsInfoCfg.dicDataForCreatureModel = null;
        CreatureModelInfoCfg.dicDetailsModelInfo = null;
        SpineAnimationStateCfg.dicSpineAnimData = null;
        BuffInfoCfg.dicBuffTypeData = null;
        typeof(BuffInfoCfg).GetField("dicBuffByParentAndLevel", flags)?.SetValue(null, null);
    }

    /// <summary>读取可渲染的角色和有效 NPC，排除没有生物模型的纯对话条目。</summary>
    private void ReloadSources()
    {
        reloadPending = false;
        loadError = null;
        DisposePreview();
        sources.Clear();
        ChineseTables.Clear();
        try
        {
            RefreshConfigCaches();
            ReloadBuffOptions();
            foreach (var creature in CreatureInfoCfg.GetAllArrayData())
                AddSource(creature, null);
            foreach (var npc in NpcInfoCfg.GetAllArrayData())
                AddSource(CreatureInfoCfg.GetItemData(npc.creature_id), npc);
            sources.Sort((a, b) => a.id.CompareTo(b.id));
            FilterSources();
            var current = sources.Find(row => row.id == (selection?.id ?? 2001) && (row.npc == null) == (selection?.npc == null));
            if (current == null) current = sources.Find(row => row.npc == null);
            if (current == null) throw new InvalidOperationException("导出配置中没有带模型的生物。");
            SelectSource(current);
        }
        catch (Exception ex)
        {
            loadError = $"读取卡牌配置失败，修复后请刷新。\n{ex.Message}";
            Debug.LogException(ex);
        }
    }

    /// <summary>预先构建名称和检索字段，随机议员使用职业与评级区分。</summary>
    private void AddSource(CreatureInfoBean creature, NpcInfoBean npc)
    {
        if (creature == null || creature.model_id <= 0 || CreatureModelCfg.GetItemData(creature.model_id) == null) return;
        long id = npc?.id ?? creature.id;
        string job = ReadText(CreatureInfoCfg.fileName, creature.name);
        if (string.IsNullOrEmpty(job)) job = creature.remark;
        string name = npc == null ? job : ReadText(NpcInfoCfg.fileName, npc.name);
        if (string.IsNullOrEmpty(name))
            name = npc != null && npc.councilor_ratings > 0 ? $"{job} · 议员 {npc.councilor_ratings} 星" : job;
        sources.Add(new CardSource
        {
            creature = creature, npc = npc, id = id, name = name,
            search = $"{id} {name} {creature.id} {job} {creature.remark} {npc?.remark}"
        });
    }

    /// <summary>组合来源、名称、ID、职业与备注筛选。</summary>
    private void FilterSources()
    {
        results.Clear();
        string keyword = query.Trim();
        foreach (var row in sources)
            if ((row.npc == null) == (sourceTab == 0) && row.search.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                results.Add(row);
        sourceScroll = Vector2.zero;
    }

    /// <summary>选择角色时恢复其默认数据和自带词条，配色和词条编辑不重新抽取外观。</summary>
    private void SelectSource(CardSource row)
    {
        selection = row;
        selectedCreature = row.creature;
        selectedNpc = row.npc;
        displayName = row.name;
        pickingBuff = false;
        replaceTarget = null;
        rarity = Mathf.Clamp(selectedNpc?.rarity ?? 1, 1, 6);
        level = Mathf.Clamp(selectedNpc?.level ?? 0, 0, 10);
        appearanceSeed = 0;
        settingsScroll = Vector2.zero;
        ResetBuffs(selectedCreature);
        RebuildPreview();
    }

    #endregion

    #region 窗口与选择列表

    /// <summary>宽窗口三栏并排，窄窗口在左侧切换角色列表和参数面板。</summary>
    private void OnGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox("卡牌预览已暂停，退出运行模式后自动恢复。", MessageType.Info);
            return;
        }
        if (reloadPending && Event.current.type == EventType.Layout) ReloadSources();
        bool compact = position.width < 1020f;
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (compact)
                compactSettings = GUILayout.Toolbar(compactSettings ? 1 : 0, CompactLabels, EditorStyles.toolbarButton, GUILayout.Width(142)) == 1;
            GUILayout.Label(selection == null ? "卡牌预览" : $"{selection.name}   ·   {selection.id}", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("恢复默认", EditorStyles.toolbarButton, GUILayout.Width(74)) && selection != null)
            {
                GUI.FocusControl(null);
                SelectSource(selection);
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(new GUIContent("刷新资源", "重新读取已导出配置和预制，恢复当前角色的默认设置"), EditorStyles.toolbarButton, GUILayout.Width(80)))
                reloadPending = true;
        }
        if (!string.IsNullOrEmpty(loadError))
        {
            EditorGUILayout.HelpBox(loadError, MessageType.Error);
            return;
        }
        if (selection == null) return;
        using (new EditorGUILayout.HorizontalScope())
        {
            if (!compact || !compactSettings) DrawSourceList(compact ? 342f : 206f);
            if (!compact || compactSettings) DrawSettings();
            DrawViewport();
        }
    }

    /// <summary>两行列表只绘制可见记录，完整名称和 ID 可悬停查看。</summary>
    private void DrawSourceList(float width)
    {
        using var group = new EditorGUILayout.VerticalScope(GUILayout.Width(width));
        GUILayout.Space(5);
        EditorGUI.BeginChangeCheck();
        sourceTab = GUILayout.Toolbar(sourceTab, SourceLabels, GUILayout.Height(24));
        query = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
        if (EditorGUI.EndChangeCheck()) FilterSources();
        EditorGUILayout.LabelField($"按名称、ID 搜索    ·    共 {results.Count} 项", EditorStyles.miniLabel);
        Rect viewport = GUILayoutUtility.GetRect(width, 1, GUILayout.ExpandHeight(true));
        const float height = 43;
        float contentWidth = viewport.width - 16;
        sourceScroll = GUI.BeginScrollView(viewport, sourceScroll, new Rect(0, 0, contentWidth, height * results.Count));
        int first = Mathf.Max(0, Mathf.FloorToInt(sourceScroll.y / height));
        int end = Mathf.Min(results.Count, first + Mathf.CeilToInt(viewport.height / height) + 1);
        CardSource clicked = null;
        for (int i = first; i < end; i++)
        {
            var row = results[i];
            Rect rect = new Rect(0, i * height, contentWidth, height - 1);
            if (selection == row || rect.Contains(Event.current.mousePosition))
                EditorGUI.DrawRect(rect, new Color(0.25f, 0.57f, 0.9f, selection == row ? 0.35f : 0.12f));
            if (GUI.Button(rect, new GUIContent("", row.search), GUIStyle.none)) clicked = row;
            GUI.Label(new Rect(8, rect.y + 2, contentWidth - 12, 20), row.name, EditorStyles.boldLabel);
            GUI.Label(new Rect(8, rect.y + 22, contentWidth - 12, 16), $"{row.id}", EditorStyles.miniLabel);
        }
        GUI.EndScrollView();
        if (clicked == null) return;
        GUI.FocusControl(null);
        SelectSource(clicked);
        compactSettings = true;
        GUIUtility.ExitGUI();
    }

    /// <summary>编辑临时卡面，名称、稀有度、等级与词条变化只重新绑定显示。</summary>
    private void DrawSettings()
    {
        using var panel = new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(342f), GUILayout.ExpandHeight(true));
        if (pickingBuff)
        {
            DrawBuffPicker();
            return;
        }
        using var scroll = new EditorGUILayout.ScrollViewScope(settingsScroll);
        settingsScroll = scroll.scrollPosition;
        GUILayout.Label("卡面设置", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("名称", GUILayout.Width(42));
            displayName = EditorGUILayout.TextField(displayName);
        }
        GUILayout.Space(3);
        GUILayout.Label("稀有度", EditorStyles.miniLabel);
        int index = rarity == (int)RarityEnum.DemonLord ? 6 : rarity - 1;
        index = GUILayout.Toolbar(index, RarityLabels, GUILayout.Height(24));
        rarity = index == 6 ? (int)RarityEnum.DemonLord : index + 1;
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("等级", GUILayout.Width(42));
            level = EditorGUILayout.IntSlider(level, 0, 10);
        }
        if (EditorGUI.EndChangeCheck()) InvalidateCard();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("随机外观"))
            {
                appearanceSeed++;
                RebuildPreview();
            }
            if (GUILayout.Button("默认外观"))
            {
                appearanceSeed = 0;
                RebuildPreview();
            }
        }
        EditorGUILayout.HelpBox("属性显示基础配置，召唤消耗计入等级和稀有度。装备、BUFF 和战斗加成不计入属性。魔王选项仅切换配色。", MessageType.None);
        GUILayout.Space(5);
        DrawBuffs();
    }

    #endregion
}
