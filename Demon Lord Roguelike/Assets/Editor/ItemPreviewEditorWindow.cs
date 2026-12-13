using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 道具预览窗口：在非运行态筛选道具、组合七槽装备并预览具体生物的 Spine 外观与全部动画。
/// 全程只读配置，不访问运行时 Handler，不写 Excel、JSON、存档、场景或预制体。
/// </summary>
public partial class ItemPreviewEditorWindow : EditorWindow
{
    #region 常量与共享状态
    /// <summary>编辑器预览生物的固定 UUID，仅作占位，不进入存档。</summary>
    private const string EditorPreviewUUId = "item-preview-editor";
    /// <summary>编辑器参数持久化前缀。</summary>
    private const string PrefsPrefix = "ItemPreviewEditorWindow.";
    /// <summary>道具图标目录。</summary>
    private const string ItemIconFolder = "Assets/LoadResources/Textures/Items";
    /// <summary>全部道具行。</summary>
    private List<ItemPreviewRow> allItems;
    /// <summary>当前筛选后的道具行。</summary>
    private List<ItemPreviewRow> filteredItems;
    /// <summary>道具 ID 到显示行的索引。</summary>
    private Dictionary<long, ItemPreviewRow> itemRowsById;
    /// <summary>可用于预览的具体生物配置。</summary>
    private List<CreatureInfoBean> allCreatures;
    /// <summary>道具中文名映射，直读语言 JSON。</summary>
    private Dictionary<long, string> itemNameMap;
    /// <summary>生物中文名映射，直读语言 JSON。</summary>
    private Dictionary<long, string> creatureNameMap;
    /// <summary>生物模组中文名映射，直读语言 JSON。</summary>
    private Dictionary<long, string> modelNameMap;
    /// <summary>当前详情道具 ID。</summary>
    private long selectedItemId;
    /// <summary>当前预览生物 ID。</summary>
    private long selectedCreatureId;
    /// <summary>窗口状态文本。</summary>
    private string statusMessage;
    /// <summary>窗口状态级别。</summary>
    private MessageType statusMessageType;
    #endregion

    #region 界面状态
    /// <summary>左栏宽度。</summary>
    private const float ItemsColumnWidth = 410f;
    /// <summary>中栏宽度。</summary>
    private const float DetailsColumnWidth = 340f;
    /// <summary>标题样式。</summary>
    [NonSerialized] private GUIStyle titleStyle;
    /// <summary>分区标题样式。</summary>
    [NonSerialized] private GUIStyle sectionStyle;
    /// <summary>道具行按钮样式。</summary>
    [NonSerialized] private GUIStyle itemRowButtonStyle;
    #endregion

    #region 窗口生命周期
    /// <summary>打开「游戏/道具预览」窗口。</summary>
    [MenuItem("游戏/道具预览")]
    private static void CreateWindow()
    {
        ItemPreviewEditorWindow window = GetWindow<ItemPreviewEditorWindow>();
        window.titleContent = new GUIContent("道具预览");
        window.minSize = new Vector2(1350f, 720f);
        window.Show();
    }

    /// <summary>窗口启用时恢复参数、初始化预览并只读重载配置。</summary>
    private void OnEnable()
    {
        EnsureCollections();
        LoadPreferences();
        PreviewOnEnable();
        ReloadAllCfg(false);
    }

    /// <summary>窗口禁用时保存参数并释放全部预览资源。</summary>
    private void OnDisable()
    {
        SavePreferences();
        PreviewOnDisable();
    }

    /// <summary>绘制三栏窗口；Play 中停用交互，退出后自动恢复预览。</summary>
    private void OnGUI()
    {
        EnsureCollections();
        EnsureStyles();
        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox("道具预览为独立编辑器工具。Play 期间已释放预览并暂停交互，退出 Play 后自动恢复。", MessageType.Info);
            return;
        }

        DrawWindowHeader();
        if (!string.IsNullOrEmpty(statusMessage))
            EditorGUILayout.HelpBox(statusMessage, statusMessageType);

        EditorGUILayout.BeginHorizontal(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        DrawItemsColumn();
        DrawDetailsColumn();
        DrawPreviewColumn();
        EditorGUILayout.EndHorizontal();
        EnsurePreviewAlive();
    }
    #endregion

    #region 配置加载
    /// <summary>清空相关 Cfg 缓存并重读已导出的 JsonText，不触发 Excel 导出或任何写盘。</summary>
    /// <param name="announce">是否显示本次手动刷新结果。</param>
    private void ReloadAllCfg(bool announce = true)
    {
        DisposePreview();
        statusMessage = null;
        try
        {
            ClearCfgBaseStaticCache(typeof(ItemsInfoCfg));
            ClearCfgBaseStaticCache(typeof(CreatureInfoCfg));
            ClearCfgBaseStaticCache(typeof(CreatureModelCfg));
            ClearCfgBaseStaticCache(typeof(CreatureModelInfoCfg));
            ClearCfgBaseStaticCache(typeof(SpineAnimationStateCfg));
            ItemsInfoCfg.dicDataForCreatureModel = null;
            CreatureModelInfoCfg.dicDetailsModelInfo = null;
            SpineAnimationStateCfg.dicSpineAnimData = null;

            itemNameMap = LoadLanguageCnMap(ItemsInfoCfg.fileName);
            creatureNameMap = LoadLanguageCnMap(CreatureInfoCfg.fileName);
            modelNameMap = LoadLanguageCnMap(CreatureModelCfg.fileName);
            BuildItemRows();
            BuildCreatureList();
            ValidateStateAfterReload();
            BuildFilterOptions();
            RebuildFilteredItems();
            ClearIconCaches();
            RebuildPreview();
            if (announce && string.IsNullOrEmpty(statusMessage))
                SetStatus($"配置已刷新：{allItems.Count} 个道具，{allCreatures.Count} 个预览生物。", MessageType.Info);
        }
        catch (Exception exception)
        {
            previewLoadError = "配置加载失败：" + exception.Message;
            SetStatus(previewLoadError, MessageType.Error);
        }
    }

    /// <summary>直读指定配置的中文语言产物，避免访问 TextHandler 或 *_language 属性。</summary>
    /// <param name="cfgFileName">配置文件名。</param>
    /// <returns>文本 ID 到中文内容的映射。</returns>
    private Dictionary<long, string> LoadLanguageCnMap(string cfgFileName)
    {
        Dictionary<long, string> map = new Dictionary<long, string>();
        TextAsset textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/Resources/JsonText/Language_{cfgFileName}_cn.txt");
        if (textAsset == null)
            return map;
        try
        {
            List<LanguageBean> listData = JsonConvert.DeserializeObject<List<LanguageBean>>(textAsset.text);
            if (listData == null)
                return map;
            foreach (LanguageBean itemData in listData)
            {
                if (itemData != null)
                    map[itemData.id] = itemData.content;
            }
        }
        catch (Exception exception)
        {
            SetStatus($"读取中文语言失败（{cfgFileName}）：{exception.Message}", MessageType.Warning);
        }
        return map;
    }

    /// <summary>清空 Cfg 基类的静态字典和数组缓存，使刷新读取磁盘上的最新 JSON。</summary>
    /// <param name="cfgType">目标配置类型。</param>
    private void ClearCfgBaseStaticCache(Type cfgType)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        cfgType.GetField("dicData", flags)?.SetValue(null, null);
        cfgType.GetField("arrayData", flags)?.SetValue(null, null);
    }
    #endregion

    #region 参数持久化
    /// <summary>恢复筛选、详情、预览生物、七槽搭配和动画设置；long ID 均以字符串存储。</summary>
    private void LoadPreferences()
    {
        searchText = EditorPrefs.GetString(PrefsPrefix + "Search", "");
        filterItemType = EditorPrefs.GetInt(PrefsPrefix + "ItemType", 0);
        filterModelId = ParseLong(EditorPrefs.GetString(PrefsPrefix + "ModelId", "-1"), -1);
        filterWeaponType = EditorPrefs.GetInt(PrefsPrefix + "WeaponType", 0);
        includeUniversal = EditorPrefs.GetInt(PrefsPrefix + "IncludeUniversal", 1) != 0;
        onlyCurrentCreature = EditorPrefs.GetInt(PrefsPrefix + "OnlyCurrentCreature", 0) != 0;
        onlySelected = EditorPrefs.GetInt(PrefsPrefix + "OnlySelected", 0) != 0;
        hideNoAppearance = EditorPrefs.GetInt(PrefsPrefix + "HideNoAppearance", 0) != 0;
        selectedItemId = ParseLong(EditorPrefs.GetString(PrefsPrefix + "SelectedItem", "0"), 0);
        selectedCreatureId = ParseLong(EditorPrefs.GetString(PrefsPrefix + "SelectedCreature", "0"), 0);
        DeserializeSelectedItems(EditorPrefs.GetString(PrefsPrefix + "SelectedItems", ""));
        previewLoop = EditorPrefs.GetInt(PrefsPrefix + "PreviewLoop", 1) != 0;
        previewTimeScale = EditorPrefs.GetFloat(PrefsPrefix + "PreviewTimeScale", 1f);
    }

    /// <summary>保存当前筛选、搭配与动画设置，供关闭重开和域重载恢复。</summary>
    private void SavePreferences()
    {
        EditorPrefs.SetString(PrefsPrefix + "Search", searchText ?? "");
        EditorPrefs.SetInt(PrefsPrefix + "ItemType", filterItemType);
        EditorPrefs.SetString(PrefsPrefix + "ModelId", filterModelId.ToString());
        EditorPrefs.SetInt(PrefsPrefix + "WeaponType", filterWeaponType);
        EditorPrefs.SetInt(PrefsPrefix + "IncludeUniversal", includeUniversal ? 1 : 0);
        EditorPrefs.SetInt(PrefsPrefix + "OnlyCurrentCreature", onlyCurrentCreature ? 1 : 0);
        EditorPrefs.SetInt(PrefsPrefix + "OnlySelected", onlySelected ? 1 : 0);
        EditorPrefs.SetInt(PrefsPrefix + "HideNoAppearance", hideNoAppearance ? 1 : 0);
        EditorPrefs.SetString(PrefsPrefix + "SelectedItem", selectedItemId.ToString());
        EditorPrefs.SetString(PrefsPrefix + "SelectedCreature", selectedCreatureId.ToString());
        EditorPrefs.SetString(PrefsPrefix + "SelectedItems", SerializeSelectedItems());
        EditorPrefs.SetInt(PrefsPrefix + "PreviewLoop", previewLoop ? 1 : 0);
        EditorPrefs.SetFloat(PrefsPrefix + "PreviewTimeScale", previewTimeScale);
    }

    /// <summary>解析持久化 long，失败时返回指定默认值。</summary>
    /// <param name="value">原始字符串。</param>
    /// <param name="defaultValue">解析失败默认值。</param>
    /// <returns>解析后的 long。</returns>
    private long ParseLong(string value, long defaultValue)
    {
        return long.TryParse(value, out long result) ? result : defaultValue;
    }
    #endregion

    #region 初始化与公共显示
    /// <summary>初始化或修复域重载后的集合字段，避免空引用。</summary>
    private void EnsureCollections()
    {
        allItems = allItems ?? new List<ItemPreviewRow>();
        filteredItems = filteredItems ?? new List<ItemPreviewRow>();
        itemRowsById = itemRowsById ?? new Dictionary<long, ItemPreviewRow>();
        allCreatures = allCreatures ?? new List<CreatureInfoBean>();
        itemNameMap = itemNameMap ?? new Dictionary<long, string>();
        creatureNameMap = creatureNameMap ?? new Dictionary<long, string>();
        modelNameMap = modelNameMap ?? new Dictionary<long, string>();
        selectedItemIds = selectedItemIds ?? new Dictionary<ItemTypeEnum, long>();
        creatureLabels = creatureLabels ?? new string[0];
        previewAnimNames = previewAnimNames ?? new List<string>();
        iconCache = iconCache ?? new Dictionary<string, Sprite>();
        atlasCache = atlasCache ?? new Dictionary<string, UnityEngine.U2D.SpriteAtlas>();
        textureCache = textureCache ?? new Dictionary<string, Texture2D>();
        itemTypeValues = itemTypeValues ?? new List<int>();
        speciesValues = speciesValues ?? new List<long>();
        weaponTypeValues = weaponTypeValues ?? new List<int>();
        itemTypeLabels = itemTypeLabels == null || itemTypeLabels.Length == 0 ? new[] { "全部类型" } : itemTypeLabels;
        speciesLabels = speciesLabels == null || speciesLabels.Length == 0 ? new[] { "全部物种" } : speciesLabels;
        weaponTypeLabels = weaponTypeLabels == null || weaponTypeLabels.Length == 0 ? new[] { "全部武器类型" } : weaponTypeLabels;
    }

    /// <summary>在 OnGUI 内按需创建样式，解除标题和双行道具按钮的默认单行限高。</summary>
    private void EnsureStyles()
    {
        if (titleStyle == null)
            titleStyle = new GUIStyle(EditorStyles.largeLabel)
            {
                fontSize = 17, fontStyle = FontStyle.Bold, fixedHeight = 0f, alignment = TextAnchor.MiddleLeft
            };
        if (sectionStyle == null)
            sectionStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
        if (itemRowButtonStyle == null)
        {
            itemRowButtonStyle = new GUIStyle(EditorStyles.miniButton)
            {
                alignment = TextAnchor.MiddleLeft,
                fixedHeight = 0f,
                fontSize = 12,
                padding = new RectOffset((int)ItemRowIconSize + 12, 6, 2, 2)
            };
        }
    }

    /// <summary>按刷新按钮的高度绘制标题，数据源说明按文本宽度布局。</summary>
    private void DrawWindowHeader()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        GUILayout.Label("道具 Spine 预览", titleStyle, GUILayout.Width(180), GUILayout.Height(24));
        GUILayout.Label("数据源 Resources/JsonText（只读，修改 Excel 后需先导出）", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("刷新配置", GUILayout.Width(90), GUILayout.Height(24)))
            ReloadAllCfg();
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>设置窗口状态提示。</summary>
    /// <param name="message">提示内容。</param>
    /// <param name="messageType">提示级别。</param>
    private void SetStatus(string message, MessageType messageType = MessageType.Info)
    {
        statusMessage = message;
        statusMessageType = messageType;
        Repaint();
    }
    #endregion
}
