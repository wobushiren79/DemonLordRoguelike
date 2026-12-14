using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using OfficeOpenXml;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// BUFF 快速编辑工具：在非 Play 状态直读 Excel，提供结构化编辑、实时预览和保存校验。
/// </summary>
public partial class BuffEditorWindow : EditorWindow
{
    #region 常量与路径

    /// <summary>BUFF 业务表文件名。</summary>
    private const string BuffExcelFileName = "excel_buff_info[buff信息].xlsx";
    /// <summary>多语言表文件名。</summary>
    private const string LanguageExcelFileName = "excel_language[多语言_FrameWork].xlsx";
    /// <summary>前置条件表文件名。</summary>
    private const string PreExcelFileName = "excel_buff_pre_info[buff前置条件信息].xlsx";
    /// <summary>业务与语言工作表名。</summary>
    private const string SheetName = "BuffInfo";
    /// <summary>前置条件工作表名。</summary>
    private const string PreSheetName = "BuffPreInfo";
    /// <summary>窗口宽度偏好键。</summary>
    private const string ListWidthPref = "BuffEditorWindow.ListWidth";
    /// <summary>预览栏宽度偏好键。</summary>
    private const string PreviewWidthPref = "BuffEditorWindow.PreviewWidth";

    /// <summary>BUFF 业务表完整路径。</summary>
    private static string BuffExcelPath => Path.Combine(Application.dataPath, "Data/Excel", BuffExcelFileName);
    /// <summary>多语言表完整路径。</summary>
    private static string LanguageExcelPath => Path.Combine(Application.dataPath, "Data/Excel", LanguageExcelFileName);
    /// <summary>前置条件表完整路径。</summary>
    private static string PreExcelPath => Path.Combine(Application.dataPath, "Data/Excel", PreExcelFileName);

    /// <summary>
    /// 取得运行时 JSON 的完整路径。
    /// </summary>
    private static string GetJsonPath(string fileName)
    {
        return Path.Combine(Application.dataPath, "Resources/JsonText", fileName + ".txt");
    }

    #endregion

    #region 编辑模型

    /// <summary>
    /// 一条 BUFF 的独立编辑副本及中文文本，切换列表时不会丢失。
    /// </summary>
    private sealed class BuffEditRow
    {
        /// <summary>当前编辑的配置字段。</summary>
        public BuffInfoBean data;
        /// <summary>加载或上次保存时的配置副本。</summary>
        public BuffInfoBean original;
        /// <summary>当前中文名称。</summary>
        public string nameCn = string.Empty;
        /// <summary>当前中文描述模板。</summary>
        public string descriptionCn = string.Empty;
        /// <summary>原始中文名称。</summary>
        public string originalNameCn = string.Empty;
        /// <summary>原始中文描述模板。</summary>
        public string originalDescriptionCn = string.Empty;
        /// <summary>原始完整快照。</summary>
        public string originalSnapshot = string.Empty;
        /// <summary>是否为尚未写入 Excel 的新行。</summary>
        public bool isNew;
        /// <summary>复制新建时用于继承其他语言的模板文本 ID。</summary>
        public long? languageCloneSourceId;

        /// <summary>当前行是否存在未保存变化。</summary>
        public bool IsDirty => isNew || CreateSnapshot(this) != originalSnapshot;
    }

    /// <summary>
    /// 语言 Excel 中供编辑器使用的中文文本。
    /// </summary>
    private sealed class BuffLanguageText
    {
        /// <summary>中文名称 content_cn。</summary>
        public string name = string.Empty;
        /// <summary>中文描述 content_1_cn。</summary>
        public string description = string.Empty;
    }

    /// <summary>
    /// 一条可定位到字段的配置问题。
    /// </summary>
    private sealed class BuffValidationMessage
    {
        /// <summary>问题正文。</summary>
        public string text;
        /// <summary>是否必须修复后才能保存。</summary>
        public bool isError;

        /// <summary>
        /// 创建校验消息。
        /// </summary>
        public BuffValidationMessage(string text, bool isError)
        {
            this.text = text;
            this.isError = isError;
        }
    }

    /// <summary>
    /// 校验缓存，编辑快照改变后自动失效。
    /// </summary>
    private sealed class BuffValidationCache
    {
        /// <summary>生成结果时的编辑快照。</summary>
        public string snapshot;
        /// <summary>当前快照对应的问题列表。</summary>
        public List<BuffValidationMessage> messages;
    }

    /// <summary>所有参与保存和脏检查的配置字段，按表结构声明顺序排列。</summary>
    private static readonly FieldInfo[] BuffFields = typeof(BuffInfoBean)
        .GetFields(BindingFlags.Instance | BindingFlags.Public)
        .OrderBy(field => field.MetadataToken)
        .ToArray();

    #endregion

    #region 数据与界面状态

    /// <summary>所有未删除的编辑行。</summary>
    private readonly List<BuffEditRow> allRows = new List<BuffEditRow>();
    /// <summary>已暂存删除的既有行。</summary>
    private readonly List<BuffEditRow> deletedRows = new List<BuffEditRow>();
    /// <summary>当前筛选结果。</summary>
    private readonly List<BuffEditRow> filteredRows = new List<BuffEditRow>();
    /// <summary>前置条件配置。</summary>
    private readonly List<BuffPreInfoBean> preconditions = new List<BuffPreInfoBean>();
    /// <summary>前置条件 ID 索引。</summary>
    private readonly Dictionary<long, BuffPreInfoBean> preconditionMap = new Dictionary<long, BuffPreInfoBean>();
    /// <summary>语言 Excel 中文文本索引。</summary>
    private readonly Dictionary<long, BuffLanguageText> languageRows = new Dictionary<long, BuffLanguageText>();
    /// <summary>校验结果缓存。</summary>
    private readonly Dictionary<BuffEditRow, BuffValidationCache> validationCaches = new Dictionary<BuffEditRow, BuffValidationCache>();
    /// <summary>实体类下拉值。</summary>
    private string[] entityNames = Array.Empty<string>();
    /// <summary>已注册 BUFF 事件。</summary>
    private string[] registeredEvents = Array.Empty<string>();
    /// <summary>当前选中行。</summary>
    private BuffEditRow currentRow;

    /// <summary>攻击模块 ID 与显示名。</summary>
    private readonly Dictionary<long, string> attackModeLabels = new Dictionary<long, string>();
    /// <summary>特效 ID 与显示名。</summary>
    private readonly Dictionary<long, string> effectLabels = new Dictionary<long, string>();
    /// <summary>NPC ID 与显示名。</summary>
    private readonly Dictionary<long, string> npcLabels = new Dictionary<long, string>();
    /// <summary>防守职业 ID 与显示名。</summary>
    private readonly Dictionary<long, string> creatureLabels = new Dictionary<long, string>();
    /// <summary>职业原始类型，用于召唤模板校验。</summary>
    private readonly Dictionary<long, int> creatureTypes = new Dictionary<long, int>();
    /// <summary>稀有度对应的 BUFF 颜色。</summary>
    private readonly Dictionary<int, Color> rarityColors = new Dictionary<int, Color>();
    /// <summary>生物配置引用检查数据。</summary>
    private CreatureInfoBean[] creatureReferenceRows = Array.Empty<CreatureInfoBean>();
    /// <summary>攻击配置引用检查数据。</summary>
    private AttackModeInfoBean[] attackReferenceRows = Array.Empty<AttackModeInfoBean>();
    /// <summary>深渊馈赠引用检查数据。</summary>
    private AbyssalBlessingInfoBean[] blessingReferenceRows = Array.Empty<AbyssalBlessingInfoBean>();

    /// <summary>列表搜索词。</summary>
    private string searchText = string.Empty;
    /// <summary>类型筛选索引。</summary>
    private int typeFilterIndex;
    /// <summary>稀有度筛选索引。</summary>
    private int rarityFilterIndex;
    /// <summary>实体筛选索引。</summary>
    private int entityFilterIndex;
    /// <summary>只显示未保存项。</summary>
    private bool onlyDirty;
    /// <summary>只显示有校验问题的项。</summary>
    private bool onlyIssues;
    /// <summary>是否展开原始字段。</summary>
    private bool showRawFields;
    /// <summary>列表滚动位置。</summary>
    private Vector2 listScroll;
    /// <summary>编辑区滚动位置。</summary>
    private Vector2 editScroll;
    /// <summary>预览区滚动位置。</summary>
    private Vector2 previewScroll;
    /// <summary>左栏宽度。</summary>
    private float listWidth = 280f;
    /// <summary>右栏宽度。</summary>
    private float previewWidth = 370f;
    /// <summary>当前拖动的分隔条，0=无、1=左、2=右。</summary>
    private int draggingSplitter;
    /// <summary>底部状态文本。</summary>
    private string statusMessage = string.Empty;
    /// <summary>复制参数的静态剪贴板。</summary>
    private static BuffInfoBean parameterClipboard;

    /// <summary>预览取值模式：0=上限/固定，1=下限，2=自定义。</summary>
    private int previewValueMode;
    /// <summary>自定义预览触发值。</summary>
    private int previewCustomValue;
    /// <summary>自定义预览整数百分比。</summary>
    private int previewCustomRate;
    /// <summary>数值试算基础值。</summary>
    private float previewSampleBase = 100f;
    /// <summary>数值试算施加者攻击力。</summary>
    private float previewSampleApplierAtk = 100f;
    /// <summary>数值试算叠层数。</summary>
    private int previewSampleStack = 1;
    /// <summary>待插入描述的占位符索引。</summary>
    private int placeholderIndex;
    /// <summary>图集缓存。</summary>
    private readonly Dictionary<string, SpriteAtlas> atlasCache = new Dictionary<string, SpriteAtlas>();
    /// <summary>图标缓存，null 表示该图标未找到。</summary>
    private readonly Dictionary<string, Sprite> iconCache = new Dictionary<string, Sprite>();

    /// <summary>列表项背景按钮样式。</summary>
    private GUIStyle listItemStyle;
    /// <summary>列表项名称标签样式。</summary>
    private GUIStyle listItemNameStyle;
    /// <summary>列表项效果摘要标签样式。</summary>
    private GUIStyle listItemDescriptionStyle;
    /// <summary>列表项 ID 与类型标签样式。</summary>
    private GUIStyle listItemMetaStyle;
    /// <summary>分组标题样式。</summary>
    private GUIStyle sectionTitleStyle;
    /// <summary>预览名称样式。</summary>
    private GUIStyle previewNameStyle;
    /// <summary>自动换行正文样式。</summary>
    private GUIStyle wrappedTextStyle;
    /// <summary>辅助说明样式。</summary>
    private GUIStyle hintTextStyle;
    /// <summary>错误文本样式。</summary>
    private GUIStyle errorTextStyle;
    /// <summary>警告文本样式。</summary>
    private GUIStyle warningTextStyle;

    /// <summary>类型筛选实际值，-1 表示全部。</summary>
    private static readonly int[] TypeFilterValues = { -1, 1, 2, 3, 11, 12, 13, 0 };
    /// <summary>稀有度筛选实际值，-1 表示全部。</summary>
    private static readonly int[] RarityFilterValues = { -1, 0, 1, 2, 3, 4, 5, 6 };

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 打开 BUFF 快速编辑工具。
    /// </summary>
    [MenuItem("游戏/BUFF快速编辑")]
    private static void ShowWindow()
    {
        var window = GetWindow<BuffEditorWindow>();
        window.titleContent = new GUIContent("BUFF 快速编辑");
        window.minSize = new Vector2(1100f, 640f);
        window.Show();
    }

    /// <summary>
    /// 初始化实体、事件、偏好和 Excel 数据。
    /// </summary>
    private void OnEnable()
    {
        entityNames = BuffEditorSchema.GetEntityNames();
        registeredEvents = LoadRegisteredEvents();
        listWidth = Mathf.Max(210f, EditorPrefs.GetFloat(ListWidthPref, 280f));
        previewWidth = Mathf.Max(300f, EditorPrefs.GetFloat(PreviewWidthPref, 370f));
        LoadAllData();
    }

    /// <summary>
    /// 保存窗口布局偏好。
    /// </summary>
    private void OnDisable()
    {
        EditorPrefs.SetFloat(ListWidthPref, listWidth);
        EditorPrefs.SetFloat(PreviewWidthPref, previewWidth);
    }

    /// <summary>
    /// 绘制三栏工作台及固定工具栏。
    /// </summary>
    private void OnGUI()
    {
        EnsureStyles();
        DrawToolbar();
        if (allRows.Count == 0 && deletedRows.Count == 0)
        {
            EditorGUILayout.HelpBox("没有读取到 BUFF 配置。请检查 Excel 路径和 Console 日志。", MessageType.Warning);
            return;
        }

        EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
        DrawListPanel();
        DrawSplitter(1);
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        editScroll = EditorGUILayout.BeginScrollView(editScroll);
        if (currentRow != null)
            DrawEditPanel();
        else
            EditorGUILayout.HelpBox("在左侧选择一条 BUFF，或点击「新建」开始。", MessageType.Info);
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
        DrawSplitter(2);
        DrawPreviewPanel();
        EditorGUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(statusMessage))
            EditorGUILayout.LabelField(statusMessage, hintTextStyle, GUILayout.Height(20f));
    }

    #endregion

    #region 样式与通用布局

    /// <summary>
    /// 在 OnGUI 内按字段空值初始化样式，兼容域重载。
    /// </summary>
    private void EnsureStyles()
    {
        if (listItemStyle == null)
        {
            listItemStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleLeft,
                fixedHeight = 0f,
                fixedWidth = 0f,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0),
            };
        }
        if (listItemNameStyle == null)
            listItemNameStyle = new GUIStyle(EditorStyles.label) { fontSize = 12, fixedHeight = 0f, wordWrap = false, clipping = TextClipping.Clip };
        if (listItemDescriptionStyle == null)
        {
            listItemDescriptionStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                fixedHeight = 0f,
                wordWrap = false,
                clipping = TextClipping.Clip,
                normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.78f, 0.82f, 0.86f) : new Color(0.22f, 0.28f, 0.32f) },
            };
        }
        if (listItemMetaStyle == null)
            listItemMetaStyle = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10, fixedHeight = 0f, wordWrap = false, clipping = TextClipping.Clip };
        if (sectionTitleStyle == null)
            sectionTitleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, padding = new RectOffset(0, 0, 4, 4) };
        if (previewNameStyle == null)
            previewNameStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 18, wordWrap = true };
        if (wrappedTextStyle == null)
            wrappedTextStyle = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = true };
        if (hintTextStyle == null)
        {
            hintTextStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel)
            {
                normal = { textColor = EditorGUIUtility.isProSkin ? new Color(0.65f, 0.72f, 0.78f) : new Color(0.30f, 0.36f, 0.40f) },
            };
        }
        if (errorTextStyle == null)
        {
            errorTextStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                normal = { textColor = EditorGUIUtility.isProSkin ? new Color(1f, 0.45f, 0.40f) : new Color(0.75f, 0.08f, 0.05f) },
            };
        }
        if (warningTextStyle == null)
        {
            warningTextStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                normal = { textColor = EditorGUIUtility.isProSkin ? new Color(1f, 0.75f, 0.35f) : new Color(0.65f, 0.40f, 0.02f) },
            };
        }
    }

    /// <summary>
    /// 绘制统一的分区标题和分隔线。
    /// </summary>
    private void DrawSectionTitle(string title)
    {
        EditorGUILayout.Space(7f);
        EditorGUILayout.LabelField(title, sectionTitleStyle);
        Rect line = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.Height(1f));
        EditorGUI.DrawRect(line, new Color(0.5f, 0.5f, 0.5f, 0.25f));
    }

    /// <summary>
    /// 绘制可拖拽的纵向栏宽分隔条。
    /// </summary>
    private void DrawSplitter(int id)
    {
        Rect rect = GUILayoutUtility.GetRect(6f, position.height, GUILayout.Width(6f), GUILayout.ExpandHeight(true));
        EditorGUI.DrawRect(rect, new Color(0.35f, 0.40f, 0.46f, 0.35f));
        EditorGUIUtility.AddCursorRect(rect, MouseCursor.ResizeHorizontal);
        Event current = Event.current;
        if (current.type == EventType.MouseDown && current.button == 0 && rect.Contains(current.mousePosition))
        {
            draggingSplitter = id;
            current.Use();
        }
        else if (current.type == EventType.MouseDrag && draggingSplitter == id)
        {
            float maxLeft = Mathf.Max(210f, position.width - previewWidth - 390f);
            if (id == 1)
                listWidth = Mathf.Clamp(listWidth + current.delta.x, 210f, maxLeft);
            else
                previewWidth = Mathf.Clamp(previewWidth - current.delta.x, 300f, Mathf.Max(300f, position.width - listWidth - 390f));
            current.Use();
            Repaint();
        }
        else if (current.type == EventType.MouseUp && draggingSplitter == id)
        {
            draggingSplitter = 0;
            current.Use();
        }
        if (current.type == EventType.MouseDown && current.clickCount == 2 && rect.Contains(current.mousePosition))
        {
            if (id == 1) listWidth = 280f;
            else previewWidth = 370f;
            current.Use();
        }
    }

    #endregion

    #region 顶部工具栏

    /// <summary>
    /// 绘制保存、刷新、校验及表格入口。
    /// </summary>
    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        int dirtyCount = allRows.Count(row => row.IsDirty) + deletedRows.Count;
        using (new EditorGUI.DisabledScope(dirtyCount == 0))
        {
            if (GUILayout.Button($"保存全部 ({dirtyCount})", EditorStyles.toolbarButton, GUILayout.Width(100f)))
                SaveAll();
        }
        if (GUILayout.Button("重新加载", EditorStyles.toolbarButton, GUILayout.Width(72f)))
        {
            if (dirtyCount == 0 || EditorUtility.DisplayDialog("重新加载", "重新加载会丢弃全部未保存修改，确定继续吗？", "重新加载", "取消"))
                LoadAllData(currentRow?.data.id ?? 0);
        }
        if (GUILayout.Button("校验全部", EditorStyles.toolbarButton, GUILayout.Width(72f)))
            ValidateAllAndReport();
        if (GUILayout.Button("打开 BUFF 表", EditorStyles.toolbarButton, GUILayout.Width(92f)))
            OpenExcel(BuffExcelPath);
        if (GUILayout.Button("打开语言表", EditorStyles.toolbarButton, GUILayout.Width(92f)))
            OpenExcel(LanguageExcelPath);
        GUILayout.FlexibleSpace();
        EditorGUILayout.LabelField("Excel 为源 · 保存后自动同步并核验 JSON", EditorStyles.miniLabel, GUILayout.Width(250f));
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// 使用系统默认程序打开指定 Excel。
    /// </summary>
    private static void OpenExcel(string path)
    {
        if (!File.Exists(path))
        {
            EditorUtility.DisplayDialog("文件不存在", path, "确定");
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception exception)
        {
            EditorUtility.DisplayDialog("打开失败", exception.Message, "确定");
        }
    }

    #endregion

    #region 数据加载

    /// <summary>
    /// 从 Excel 全量加载编辑副本，并尽量按 ID 保持选中项。
    /// </summary>
    private void LoadAllData(long keepId = 0)
    {
        try
        {
            Dictionary<long, BuffLanguageText> loadedLanguage = ReadLanguageExcel();
            List<BuffPreInfoBean> loadedPreconditions = ReadExcelRows<BuffPreInfoBean>(PreExcelPath, PreSheetName);
            List<BuffInfoBean> loadedBuffs = ReadExcelRows<BuffInfoBean>(BuffExcelPath, SheetName);

            languageRows.Clear();
            foreach (var pair in loadedLanguage) languageRows[pair.Key] = pair.Value;
            preconditions.Clear();
            preconditions.AddRange(loadedPreconditions.OrderBy(item => item.id));
            preconditionMap.Clear();
            foreach (BuffPreInfoBean condition in preconditions) preconditionMap[condition.id] = condition;
            allRows.Clear();
            deletedRows.Clear();
            validationCaches.Clear();
            foreach (BuffInfoBean data in loadedBuffs.OrderBy(item => item.id))
            {
                var row = new BuffEditRow { data = data, original = DeepCopy(data) };
                if (data.name > 0 && languageRows.TryGetValue(data.name, out BuffLanguageText nameText))
                    row.nameCn = nameText.name ?? string.Empty;
                if (data.content > 0 && languageRows.TryGetValue(data.content, out BuffLanguageText contentText))
                    row.descriptionCn = contentText.description ?? string.Empty;
                row.originalNameCn = row.nameCn;
                row.originalDescriptionCn = row.descriptionCn;
                row.originalSnapshot = CreateSnapshot(row);
                allRows.Add(row);
            }
            LoadReferenceData();
            currentRow = allRows.FirstOrDefault(row => row.data.id == keepId) ?? allRows.FirstOrDefault();
            SelectRow(currentRow);
            RefreshFilter();
            iconCache.Clear();
            statusMessage = $"已加载 {allRows.Count} 条 BUFF、{preconditions.Count} 条前置条件（直读 Excel）。";
        }
        catch (Exception exception)
        {
            allRows.Clear();
            filteredRows.Clear();
            currentRow = null;
            statusMessage = "加载失败：" + exception.Message;
            LogUtil.LogError($"BUFF 快速编辑加载失败：{exception}");
            EditorUtility.DisplayDialog("BUFF 配置加载失败", exception.Message + "\n\n请确认相关 Excel 未被占用。", "确定");
        }
    }

    /// <summary>
    /// 读取三行表头的 Excel 数据到普通 Bean，不经过运行时 Cfg。
    /// </summary>
    private static List<T> ReadExcelRows<T>(string path, string sheetName) where T : BaseBean, new()
    {
        if (!File.Exists(path)) throw new FileNotFoundException("找不到 Excel 文件", path);
        var result = new List<T>();
        using (var package = new ExcelPackage(new FileInfo(path)))
        {
            ExcelWorksheet sheet = package.Workbook.Worksheets[sheetName];
            if (sheet == null) throw new InvalidDataException($"{Path.GetFileName(path)} 中找不到工作表 {sheetName}");
            if (sheet.Dimension == null) return result;
            for (int row = 4; row <= sheet.Dimension.End.Row; row++)
            {
                if (string.IsNullOrWhiteSpace(GetCellText(sheet.Cells[row, 1].Value))) continue;
                var bean = new T();
                for (int column = 1; column <= sheet.Dimension.End.Column; column++)
                {
                    string header = sheet.Cells[1, column].Text;
                    string fieldName = header.Split('[')[0];
                    FieldInfo field = typeof(T).GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
                    if (field == null) continue;
                    string text = GetCellText(sheet.Cells[row, column].Value);
                    if (string.IsNullOrEmpty(text)) continue;
                    try
                    {
                        object value = Convert.ChangeType(text, field.FieldType, CultureInfo.InvariantCulture);
                        field.SetValue(bean, value);
                    }
                    catch (Exception exception)
                    {
                        throw new InvalidDataException($"{sheetName} 第 {row} 行 {fieldName} 的值“{text}”无法转换为 {field.FieldType.Name}", exception);
                    }
                }
                result.Add(bean);
            }
        }
        return result;
    }

    /// <summary>
    /// 直读语言 Excel 的中文名称和描述。
    /// </summary>
    private static Dictionary<long, BuffLanguageText> ReadLanguageExcel()
    {
        var result = new Dictionary<long, BuffLanguageText>();
        using (var package = new ExcelPackage(new FileInfo(LanguageExcelPath)))
        {
            ExcelWorksheet sheet = package.Workbook.Worksheets[SheetName];
            if (sheet == null) throw new InvalidDataException($"语言表中找不到工作表 {SheetName}");
            if (sheet.Dimension == null) return result;
            Dictionary<string, int> columns = BuildColumnMap(sheet);
            if (!columns.ContainsKey("content_cn") || !columns.ContainsKey("content_1_cn"))
                throw new InvalidDataException("BuffInfo 语言表缺少 content_cn 或 content_1_cn 列");
            for (int row = 4; row <= sheet.Dimension.End.Row; row++)
            {
                if (!long.TryParse(GetCellText(sheet.Cells[row, 1].Value), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id))
                    continue;
                result[id] = new BuffLanguageText
                {
                    name = GetCellText(sheet.Cells[row, columns["content_cn"]].Value),
                    description = GetCellText(sheet.Cells[row, columns["content_1_cn"]].Value),
                };
            }
        }
        return result;
    }

    /// <summary>
    /// 将 Excel 单元格值转为 invariant 字符串，避免区域性小数点影响。
    /// </summary>
    private static string GetCellText(object value)
    {
        if (value == null) return string.Empty;
        if (value is IFormattable formattable) return formattable.ToString(null, CultureInfo.InvariantCulture);
        return value.ToString();
    }

    /// <summary>
    /// 读取运行时导出的引用表，仅使用普通字段，不初始化 Handler。
    /// </summary>
    private static T[] ReadJsonRows<T>(string fileName)
    {
        string path = GetJsonPath(fileName);
        if (!File.Exists(path)) return Array.Empty<T>();
        try
        {
            return JsonConvert.DeserializeObject<T[]>(File.ReadAllText(path)) ?? Array.Empty<T>();
        }
        catch (Exception exception)
        {
            LogUtil.LogWarning($"BUFF 编辑器读取引用表 {fileName} 失败：{exception.Message}");
            return Array.Empty<T>();
        }
    }

    /// <summary>
    /// 加载下拉标签、稀有度颜色与删除引用检查所需的表。
    /// </summary>
    private void LoadReferenceData()
    {
        attackReferenceRows = ReadJsonRows<AttackModeInfoBean>("AttackModeInfo");
        creatureReferenceRows = ReadJsonRows<CreatureInfoBean>("CreatureInfo");
        blessingReferenceRows = ReadJsonRows<AbyssalBlessingInfoBean>("AbyssalBlessingInfo");
        EffectInfoBean[] effects = ReadJsonRows<EffectInfoBean>("EffectInfo");
        NpcInfoBean[] npcs = ReadJsonRows<NpcInfoBean>("NpcInfo");
        RarityInfoBean[] rarities = ReadJsonRows<RarityInfoBean>("RarityInfo");
        Dictionary<long, LanguageBean> npcLanguage = ReadLanguageJson("NpcInfo");
        Dictionary<long, LanguageBean> creatureLanguage = ReadLanguageJson("CreatureInfo");

        FillLabels(attackReferenceRows, attackModeLabels, item => string.IsNullOrWhiteSpace(item.remark) ? item.class_name : item.remark);
        FillLabels(effects, effectLabels, item => string.IsNullOrWhiteSpace(item.remark) ? item.res_name : item.remark);
        FillLabels(npcs, npcLabels, item => npcLanguage.TryGetValue(item.name, out LanguageBean language) && !string.IsNullOrWhiteSpace(language.content)
            ? language.content : item.remark);
        FillLabels(creatureReferenceRows, creatureLabels, item => creatureLanguage.TryGetValue(item.name, out LanguageBean language) && !string.IsNullOrWhiteSpace(language.content)
            ? language.content : item.remark);
        creatureTypes.Clear();
        foreach (CreatureInfoBean creature in creatureReferenceRows) creatureTypes[creature.id] = creature.creature_type;
        rarityColors.Clear();
        foreach (RarityInfoBean rarity in rarities)
        {
            string html = string.IsNullOrWhiteSpace(rarity.buff_color) ? string.Empty : rarity.buff_color;
            if (!string.IsNullOrEmpty(html) && !html.StartsWith("#")) html = "#" + html;
            if (ColorUtility.TryParseHtmlString(html, out Color color)) rarityColors[(int)rarity.id] = color;
        }
    }

    /// <summary>
    /// 填充 ID→显示名，重复 ID 保留第一项。
    /// </summary>
    private static void FillLabels<T>(IEnumerable<T> rows, Dictionary<long, string> target, Func<T, string> labelSelector) where T : BaseBean
    {
        target.Clear();
        foreach (T row in rows)
        {
            if (row == null || target.ContainsKey(row.id)) continue;
            string label = labelSelector(row);
            target[row.id] = string.IsNullOrWhiteSpace(label) ? "未命名" : label;
        }
    }

    /// <summary>
    /// 直读某配置的中文 JSON，用于引用下拉显示。
    /// </summary>
    private static Dictionary<long, LanguageBean> ReadLanguageJson(string cfgName)
    {
        var result = new Dictionary<long, LanguageBean>();
        foreach (LanguageBean row in ReadJsonRows<LanguageBean>($"Language_{cfgName}_cn"))
            if (row != null) result[row.id] = row;
        return result;
    }

    /// <summary>
    /// 读取事件调度器中实际支持的 BUFF 事件。
    /// </summary>
    private static string[] LoadRegisteredEvents()
    {
        FieldInfo field = typeof(BuffEventDispatcher).GetField("dicBindings", BindingFlags.Static | BindingFlags.NonPublic);
        if (field?.GetValue(null) is Dictionary<string, IBuffEventBinding> bindings)
            return bindings.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        return Array.Empty<string>();
    }

    #endregion

    #region 选择、快照与通用状态

    /// <summary>
    /// 选中一行并重置只与该条相关的预览状态。
    /// </summary>
    private void SelectRow(BuffEditRow row)
    {
        currentRow = row;
        editScroll = Vector2.zero;
        previewScroll = Vector2.zero;
        previewValueMode = 0;
        if (row != null)
        {
            previewCustomValue = Mathf.RoundToInt(row.data.trigger_value);
            previewCustomRate = Mathf.RoundToInt(row.data.trigger_value_rate * 100f);
        }
    }

    /// <summary>
    /// 创建包含配置与中文文本的稳定快照。
    /// </summary>
    private static string CreateSnapshot(BuffEditRow row)
    {
        var builder = new StringBuilder(512);
        foreach (FieldInfo field in BuffFields)
        {
            string value = GetCellText(field.GetValue(row.data));
            builder.Append(field.Name).Append(':').Append(value.Length).Append(':').Append(value).Append(';');
        }
        builder.Append("nameCn:").Append(row.nameCn ?? string.Empty);
        builder.Append("|descriptionCn:").Append(row.descriptionCn ?? string.Empty);
        return builder.ToString();
    }

    /// <summary>
    /// 深拷贝普通配置 Bean，避免修改运行时缓存或其他编辑行。
    /// </summary>
    private static T DeepCopy<T>(T source)
    {
        return JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(source));
    }

    /// <summary>
    /// 逐字段复制配置，供新建、复制和预览副本使用。
    /// </summary>
    private static void CopyBuffFields(BuffInfoBean source, BuffInfoBean target)
    {
        foreach (FieldInfo field in BuffFields) field.SetValue(target, field.GetValue(source));
    }

    /// <summary>
    /// 获取列表和预览使用的名称。
    /// </summary>
    private static string GetRowName(BuffEditRow row)
    {
        if (!string.IsNullOrWhiteSpace(row.nameCn)) return row.nameCn;
        if (!string.IsNullOrWhiteSpace(row.data.remark)) return row.data.remark;
        return "未命名 BUFF";
    }

    /// <summary>
    /// 获取稀有度颜色，缺省时按 N/R/SR/SSR 提供可读回退色。
    /// </summary>
    private Color GetRarityColor(int rarity)
    {
        if (rarityColors.TryGetValue(rarity, out Color color)) return color;
        switch ((RarityEnum)rarity)
        {
            case RarityEnum.R: return new Color(0.35f, 0.72f, 1f);
            case RarityEnum.SR: return new Color(0.75f, 0.45f, 1f);
            case RarityEnum.SSR: return new Color(1f, 0.72f, 0.22f);
            case RarityEnum.UR: return new Color(1f, 0.35f, 0.25f);
            case RarityEnum.L: return new Color(1f, 0.88f, 0.45f);
            default: return new Color(0.75f, 0.78f, 0.82f);
        }
    }

    /// <summary>
    /// 是否存在包括删除在内的未保存变化。
    /// </summary>
    private bool HasAnyChanges()
    {
        return deletedRows.Count > 0 || allRows.Any(row => row.IsDirty);
    }

    /// <summary>
    /// 以第一行表头建立名称到列号的映射，重复列保留第一列。
    /// </summary>
    private static Dictionary<string, int> BuildColumnMap(ExcelWorksheet sheet)
    {
        var result = new Dictionary<string, int>();
        for (int column = 1; column <= sheet.Dimension.End.Column; column++)
        {
            string header = sheet.Cells[1, column].Text;
            if (!string.IsNullOrEmpty(header) && !result.ContainsKey(header)) result.Add(header, column);
        }
        return result;
    }

    #endregion
}
