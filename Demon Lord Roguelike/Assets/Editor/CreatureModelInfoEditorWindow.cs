using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using OfficeOpenXml;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 物种身体部件编辑窗口：直读 CreatureModelInfo Excel，按物种、身体部位及关键字筛选，
/// 逐行展示部件图标与全部配置参数，并在行尾直接编辑 color_state；保存时写回 Excel、重导并校验 JSON。
/// </summary>
public partial class CreatureModelInfoEditorWindow : EditorWindow
{
    #region 内部数据结构

    /// <summary>单条身体部件配置及其颜色状态编辑快照</summary>
    private class ModelInfoRow
    {
        public long id;
        public int modelId;
        public int showType;
        public int partType;
        public string resName;
        public string remark;
        public int colorState;
        public int originalColorState;

        /// <summary>当前颜色状态是否相对加载时发生了变化</summary>
        public bool IsDirty => colorState != originalColorState;
    }

    #endregion

    #region 常量

    /// <summary>工作表名称</summary>
    private const string SheetModelInfo = "CreatureModelInfo";

    /// <summary>物种工作表名称</summary>
    private const string SheetModel = "CreatureModel";

    /// <summary>全部物种筛选值</summary>
    private const int AllSpeciesValue = -1;

    /// <summary>全部部位筛选值（避开 Base=0 与 None=-1）</summary>
    private const int AllPartsValue = int.MinValue;

    /// <summary>列表行高与部件图标尺寸</summary>
    private const float RowHeight = 40f;
    private const float IconSize = 32f;

    /// <summary>表头高度</summary>
    private const float HeaderHeight = 26f;

    /// <summary>皮肤与装备图标所在目录</summary>
    private const string SkinIconFolder = "Assets/LoadResources/Textures/Skins";
    private const string ItemIconFolder = "Assets/LoadResources/Textures/Items";

    /// <summary>各列宽度；备注列使用剩余空间</summary>
    private const float IconColumnWidth = 48f;
    private const float IdColumnWidth = 100f;
    private const float ModelColumnWidth = 130f;
    private const float ShowTypeColumnWidth = 90f;
    private const float PartColumnWidth = 140f;
    private const float ResNameColumnWidth = 250f;
    private const float RemarkColumnMinWidth = 180f;
    private const float ColorStateColumnWidth = 220f;

    /// <summary>表格最小内容宽度</summary>
    private const float TableMinWidth = IconColumnWidth + IdColumnWidth + ModelColumnWidth + ShowTypeColumnWidth + PartColumnWidth
        + ResNameColumnWidth + RemarkColumnMinWidth + ColorStateColumnWidth;

    /// <summary>颜色状态下拉项，索引与 color_state 数值一致</summary>
    private static readonly string[] ColorStateLabels =
    {
        "0  不可设置颜色",
        "1  可设置不透明颜色",
        "2  可设置透明颜色"
    };

    #endregion

    #region 成员变量

    /// <summary>配置 Excel 与物种 Excel 路径</summary>
    private string excelPathModelInfo;
    private string excelPathModel;

    /// <summary>全部部件行与当前筛选结果</summary>
    private List<ModelInfoRow> allRows = new List<ModelInfoRow>();
    private List<ModelInfoRow> showRows = new List<ModelInfoRow>();

    /// <summary>物种ID到显示名、资源标记名的映射</summary>
    private Dictionary<int, string> modelNameMap = new Dictionary<int, string>();
    private Dictionary<int, string> modelMarkNameMap = new Dictionary<int, string>();

    /// <summary>物种ID到 Spine 资源路径和模型缩放的映射</summary>
    private Dictionary<int, string> modelResPathMap = new Dictionary<int, string>();
    private Dictionary<int, float> modelScaleMap = new Dictionary<int, float>();

    /// <summary>部件图标缓存，键为完整图标资源名</summary>
    private Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

    /// <summary>物种、部位下拉标签和值</summary>
    private string[] speciesLabels;
    private List<int> speciesValues = new List<int>();
    private string[] partLabels;
    private List<int> partValues = new List<int>();

    /// <summary>当前筛选索引与搜索关键字</summary>
    private int filterSpeciesIndex;
    private int filterPartIndex;
    private string searchKey = "";

    /// <summary>列表滚动位置及表格实际内容宽度</summary>
    private Vector2 scrollPos;
    private float tableContentWidth = TableMinWidth;

    /// <summary>数据加载状态与错误信息</summary>
    private bool dataLoaded;
    private string loadError = "";

    /// <summary>列表文字和表头样式</summary>
    private GUIStyle cellTextStyle;
    private GUIStyle headerTextStyle;
    private GUIStyle dirtyHintStyle;
    private GUIStyle missingIconStyle;

    #endregion

    #region 菜单项与 Unity 生命周期

    /// <summary>打开物种身体部件编辑窗口</summary>
    [MenuItem("游戏/物种身体部件编辑")]
    private static void CreateWindow()
    {
        CreatureModelInfoEditorWindow window = GetWindow<CreatureModelInfoEditorWindow>();
        window.titleContent = new GUIContent("物种身体部件编辑");
        window.minSize = new Vector2(1500, 700);
        window.Show();
    }

    /// <summary>窗口启用时初始化动态路径并读取源表</summary>
    private void OnEnable()
    {
        EnsureState();
        excelPathModelInfo = Application.dataPath + "/Data/Excel/excel_creature_model_info[生物模型详情信息] .xlsx";
        excelPathModel = Application.dataPath + "/Data/Excel/excel_creature_model[生物模型信息].xlsx";
        PreviewOnEnable();
        LoadAllData();
    }

    /// <summary>窗口禁用时退订编辑器事件并释放 Spine 预览资源</summary>
    private void OnDisable()
    {
        PreviewOnDisable();
    }

    /// <summary>绘制筛选工具栏、全参数表头和虚拟化部件列表</summary>
    private void OnGUI()
    {
        EnsureState();
        InitializeStyles();
        DrawToolbar();

        if (!dataLoaded)
        {
            EditorGUILayout.HelpBox(string.IsNullOrEmpty(loadError) ? "未能加载身体部件配置，请点击刷新重试。" : loadError, MessageType.Error);
            return;
        }

        EditorGUILayout.BeginHorizontal(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        DrawTable();
        EditorGUILayout.EndVertical();
        DrawPreviewColumn();
        EditorGUILayout.EndHorizontal();
        EnsurePreviewAlive();
    }

    /// <summary>域重载后补齐实例集合与字符串，避免窗口状态为空</summary>
    private void EnsureState()
    {
        if (allRows == null) allRows = new List<ModelInfoRow>();
        if (showRows == null) showRows = new List<ModelInfoRow>();
        if (modelNameMap == null) modelNameMap = new Dictionary<int, string>();
        if (modelMarkNameMap == null) modelMarkNameMap = new Dictionary<int, string>();
        if (modelResPathMap == null) modelResPathMap = new Dictionary<int, string>();
        if (modelScaleMap == null) modelScaleMap = new Dictionary<int, float>();
        if (iconCache == null) iconCache = new Dictionary<string, Texture2D>();
        if (speciesValues == null) speciesValues = new List<int>();
        if (partValues == null) partValues = new List<int>();
        if (searchKey == null) searchKey = "";
        if (loadError == null) loadError = "";
        if (tableContentWidth < TableMinWidth) tableContentWidth = TableMinWidth;
    }

    /// <summary>在 OnGUI 内按字段空值懒初始化样式</summary>
    private void InitializeStyles()
    {
        if (cellTextStyle == null)
        {
            cellTextStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(6, 6, 0, 0)
            };
        }
        if (headerTextStyle == null)
        {
            headerTextStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                padding = new RectOffset(6, 6, 0, 0)
            };
        }
        if (dirtyHintStyle == null)
        {
            dirtyHintStyle = new GUIStyle(EditorStyles.miniBoldLabel);
            dirtyHintStyle.normal.textColor = EditorGUIUtility.isProSkin
                ? new Color(1f, 0.72f, 0.28f)
                : new Color(0.75f, 0.40f, 0f);
        }
        if (missingIconStyle == null)
        {
            missingIconStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter
            };
            missingIconStyle.normal.textColor = new Color(0.65f, 0.65f, 0.65f);
        }
    }

    #endregion

    #region 数据加载

    /// <summary>读取物种名和身体部件源表，随后重建筛选与展示列表</summary>
    private void LoadAllData()
    {
        dataLoaded = false;
        DisposePreview();
        loadError = "";
        allRows.Clear();
        showRows.Clear();
        modelNameMap.Clear();
        modelMarkNameMap.Clear();
        modelResPathMap.Clear();
        modelScaleMap.Clear();
        iconCache.Clear();

        try
        {
            LoadModelNames();
            LoadModelInfoRows();
            allRows.Sort((a, b) =>
            {
                int result = a.modelId.CompareTo(b.modelId);
                if (result != 0) return result;
                result = a.partType.CompareTo(b.partType);
                return result != 0 ? result : a.id.CompareTo(b.id);
            });
            BuildSpeciesFilter();
            BuildPartFilter();
            RebuildShowRows();
            dataLoaded = true;
            RefreshPreviewAfterDataReload();
        }
        catch (Exception ex)
        {
            loadError = $"读取身体部件配置失败：{ex.Message}\n请确认源表存在、格式正确且未被 Excel 占用。";
            LogUtil.LogError($"物种身体部件编辑窗口加载失败: {ex}");
        }
    }

    /// <summary>从生物模型表读取物种ID、备注名与标记名</summary>
    private void LoadModelNames()
    {
        using (ExcelPackage pack = new ExcelPackage(new FileInfo(excelPathModel)))
        {
            ExcelWorksheet sheet = pack.Workbook.Worksheets[SheetModel];
            if (sheet == null) throw new InvalidDataException($"找不到工作表 {SheetModel}");
            Dictionary<string, int> colMap = BuildColMap(sheet);
            for (int row = 4; row <= sheet.Dimension.End.Row; row++)
            {
                if (!int.TryParse(GetCellText(sheet, colMap, "id", row), out int modelId)) continue;
                string remark = GetCellText(sheet, colMap, "remark", row);
                string markName = GetCellText(sheet, colMap, "mark_name", row);
                string displayName = !string.IsNullOrEmpty(remark) ? remark : markName;
                modelNameMap[modelId] = string.IsNullOrEmpty(displayName) ? $"物种{modelId}" : displayName;
                modelMarkNameMap[modelId] = markName ?? "";
                modelResPathMap[modelId] = GetCellText(sheet, colMap, "res_name", row);
                float scale = float.TryParse(GetCellText(sheet, colMap, "size_spine", row), out float parsedScale) ? parsedScale : 1f;
                modelScaleMap[modelId] = scale > 0f ? scale : 1f;
            }
        }
    }

    /// <summary>从生物模型详情表读取全部字段，空 color_state 按运行时语义归为 0</summary>
    private void LoadModelInfoRows()
    {
        using (ExcelPackage pack = new ExcelPackage(new FileInfo(excelPathModelInfo)))
        {
            ExcelWorksheet sheet = pack.Workbook.Worksheets[SheetModelInfo];
            if (sheet == null) throw new InvalidDataException($"找不到工作表 {SheetModelInfo}");
            Dictionary<string, int> colMap = BuildColMap(sheet);
            HashSet<long> idSet = new HashSet<long>();
            for (int row = 4; row <= sheet.Dimension.End.Row; row++)
            {
                if (!long.TryParse(GetCellText(sheet, colMap, "id", row), out long id)) continue;
                if (!idSet.Add(id)) throw new InvalidDataException($"部件ID {id} 重复，请先修正源表");

                int colorState = ParseInt(GetCellText(sheet, colMap, "color_state", row));
                ModelInfoRow item = new ModelInfoRow
                {
                    id = id,
                    modelId = ParseInt(GetCellText(sheet, colMap, "model_id", row)),
                    showType = ParseInt(GetCellText(sheet, colMap, "show_type", row)),
                    partType = ParseInt(GetCellText(sheet, colMap, "part_type", row)),
                    resName = GetCellText(sheet, colMap, "res_name", row),
                    remark = GetCellText(sheet, colMap, "remark", row),
                    colorState = colorState,
                    originalColorState = colorState
                };
                allRows.Add(item);
            }
        }
    }

    /// <summary>构建表头字段名到 Excel 列号的映射</summary>
    private Dictionary<string, int> BuildColMap(ExcelWorksheet sheet)
    {
        Dictionary<string, int> colMap = new Dictionary<string, int>();
        for (int col = 1; col <= sheet.Dimension.End.Column; col++)
        {
            string header = sheet.Cells[1, col].Text;
            if (!string.IsNullOrEmpty(header) && !colMap.ContainsKey(header)) colMap.Add(header, col);
        }
        return colMap;
    }

    /// <summary>按字段名读取单元格文本，列不存在时返回空串</summary>
    private string GetCellText(ExcelWorksheet sheet, Dictionary<string, int> colMap, string header, int row)
    {
        return colMap.TryGetValue(header, out int col) ? sheet.Cells[row, col].Text : "";
    }

    /// <summary>将整数文本转为 int，空值或非法值按 0 处理</summary>
    private int ParseInt(string value)
    {
        return int.TryParse(value, out int result) ? result : 0;
    }

    #endregion

    #region 筛选与显示名

    /// <summary>按当前部件数据重建物种下拉，并尽量保留原选中物种</summary>
    private void BuildSpeciesFilter()
    {
        int previousSpecies = GetSelectedSpecies();
        List<int> modelIds = new List<int>();
        HashSet<int> modelIdSet = new HashSet<int>();
        foreach (ModelInfoRow row in allRows)
        {
            if (modelIdSet.Add(row.modelId)) modelIds.Add(row.modelId);
        }
        modelIds.Sort();

        speciesValues.Clear();
        speciesValues.Add(AllSpeciesValue);
        List<string> labels = new List<string> { "全部物种" };
        foreach (int modelId in modelIds)
        {
            speciesValues.Add(modelId);
            labels.Add($"{modelId} | {GetSpeciesName(modelId)}");
        }
        speciesLabels = labels.ToArray();
        filterSpeciesIndex = speciesValues.IndexOf(previousSpecies);
        if (filterSpeciesIndex < 0) filterSpeciesIndex = 0;
    }

    /// <summary>按选中物种已有的部位重建联动下拉，并尽量保留原选中部位</summary>
    private void BuildPartFilter()
    {
        int previousPart = GetSelectedPart();
        int selectedSpecies = GetSelectedSpecies();
        List<int> partTypes = new List<int>();
        HashSet<int> partTypeSet = new HashSet<int>();
        foreach (ModelInfoRow row in allRows)
        {
            if (selectedSpecies != AllSpeciesValue && row.modelId != selectedSpecies) continue;
            if (partTypeSet.Add(row.partType)) partTypes.Add(row.partType);
        }
        partTypes.Sort();

        partValues.Clear();
        partValues.Add(AllPartsValue);
        List<string> labels = new List<string> { "全部部位" };
        foreach (int partType in partTypes)
        {
            partValues.Add(partType);
            labels.Add(GetPartTypeLabel(partType));
        }
        partLabels = labels.ToArray();
        filterPartIndex = partValues.IndexOf(previousPart);
        if (filterPartIndex < 0) filterPartIndex = 0;
    }

    /// <summary>按物种、部位和 ID/资源/备注关键字重建展示行</summary>
    private void RebuildShowRows()
    {
        showRows.Clear();
        int selectedSpecies = GetSelectedSpecies();
        int selectedPart = GetSelectedPart();
        string key = string.IsNullOrWhiteSpace(searchKey) ? "" : searchKey.Trim();

        foreach (ModelInfoRow row in allRows)
        {
            if (selectedSpecies != AllSpeciesValue && row.modelId != selectedSpecies) continue;
            if (selectedPart != AllPartsValue && row.partType != selectedPart) continue;
            if (key.Length > 0
                && !row.id.ToString().Contains(key)
                && (row.resName == null || row.resName.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0)
                && (row.remark == null || row.remark.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0))
                continue;
            showRows.Add(row);
        }
    }

    /// <summary>获取当前物种筛选值，索引失效时返回全部物种</summary>
    private int GetSelectedSpecies()
    {
        return filterSpeciesIndex >= 0 && filterSpeciesIndex < speciesValues.Count
            ? speciesValues[filterSpeciesIndex]
            : AllSpeciesValue;
    }

    /// <summary>获取当前部位筛选值，索引失效时返回全部部位</summary>
    private int GetSelectedPart()
    {
        return filterPartIndex >= 0 && filterPartIndex < partValues.Count
            ? partValues[filterPartIndex]
            : AllPartsValue;
    }

    /// <summary>获取物种显示名，未登记的物种保留ID提示</summary>
    private string GetSpeciesName(int modelId)
    {
        return modelNameMap.TryGetValue(modelId, out string name) ? name : $"未登记物种{modelId}";
    }

    /// <summary>获取部位数值与中文名的组合标签</summary>
    private string GetPartTypeLabel(int partType)
    {
        return $"{partType} | {GetPartTypeName(partType)}";
    }

    /// <summary>获取 CreatureSkinTypeEnum 对应的中文部位名，不依赖运行时多语言单例</summary>
    private string GetPartTypeName(int partType)
    {
        switch ((CreatureSkinTypeEnum)partType)
        {
            case CreatureSkinTypeEnum.Base: return "基础";
            case CreatureSkinTypeEnum.Head: return "头部";
            case CreatureSkinTypeEnum.Hair: return "发型";
            case CreatureSkinTypeEnum.Body: return "身体";
            case CreatureSkinTypeEnum.Eye: return "眼睛";
            case CreatureSkinTypeEnum.Mouth: return "嘴巴";
            case CreatureSkinTypeEnum.Horn: return "角";
            case CreatureSkinTypeEnum.Wing: return "翅膀";
            case CreatureSkinTypeEnum.NoseRing: return "鼻环";
            case CreatureSkinTypeEnum.Horse: return "马（身体）";
            case CreatureSkinTypeEnum.Horse_Hair: return "马鬃";
            case CreatureSkinTypeEnum.Horse_Tail: return "马尾";
            case CreatureSkinTypeEnum.Hat: return "帽子";
            case CreatureSkinTypeEnum.Clothes: return "衣服";
            case CreatureSkinTypeEnum.Pants: return "裤子";
            case CreatureSkinTypeEnum.Shoe: return "鞋子";
            case CreatureSkinTypeEnum.Belt: return "腰带";
            case CreatureSkinTypeEnum.Gloves: return "手套";
            case CreatureSkinTypeEnum.Weapon_Line: return "武器线";
            case CreatureSkinTypeEnum.Weapon_L: return "武器左手";
            case CreatureSkinTypeEnum.Weapon_R: return "武器右手";
            case CreatureSkinTypeEnum.Weapon_LR: return "武器双手";
            default: return "未知部位";
        }
    }

    /// <summary>获取展示类型数值与中文名的组合标签</summary>
    private string GetShowTypeLabel(int showType)
    {
        switch (showType)
        {
            case 0: return "0 | 默认";
            case 1: return "1 | 立绘";
            default: return $"{showType} | 未知";
        }
    }

    #endregion

    #region 工具栏绘制

    /// <summary>绘制物种/部位/搜索筛选及刷新、打开源表、保存操作</summary>
    private void DrawToolbar()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField($"物种身体部件编辑   共 {allRows.Count} 条 | 当前显示 {showRows.Count} 条", EditorStyles.boldLabel);
        EditorGUILayout.Space(3);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("物种:", GUILayout.Width(36));
        int newSpeciesIndex = EditorGUILayout.Popup(filterSpeciesIndex, speciesLabels ?? new[] { "全部物种" }, GUILayout.Width(160));
        if (newSpeciesIndex != filterSpeciesIndex)
        {
            filterSpeciesIndex = newSpeciesIndex;
            BuildPartFilter();
            RebuildShowRows();
            scrollPos = Vector2.zero;
        }

        EditorGUILayout.LabelField("部位:", GUILayout.Width(36));
        int newPartIndex = EditorGUILayout.Popup(filterPartIndex, partLabels ?? new[] { "全部部位" }, GUILayout.Width(150));
        if (newPartIndex != filterPartIndex)
        {
            filterPartIndex = newPartIndex;
            RebuildShowRows();
            scrollPos = Vector2.zero;
        }

        EditorGUILayout.LabelField("搜索:", GUILayout.Width(36));
        string newSearchKey = EditorGUILayout.TextField(searchKey, GUILayout.MinWidth(140), GUILayout.MaxWidth(260));
        if (newSearchKey != searchKey)
        {
            searchKey = newSearchKey;
            RebuildShowRows();
            scrollPos = Vector2.zero;
        }

        GUILayout.FlexibleSpace();
        if (GUILayout.Button("打开 Excel", GUILayout.Width(86), GUILayout.Height(20))) OpenModelInfoExcel();
        if (GUILayout.Button("刷新", GUILayout.Width(56), GUILayout.Height(20)))
        {
            if (ConfirmDiscardChanges("刷新将丢弃所有未保存的颜色状态修改，确定继续吗？")) LoadAllData();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("同物种点击部件可在右侧组合，右侧可逐部件调色；行尾设置颜色状态。", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        int dirtyCount = GetDirtyCount();
        if (dirtyCount > 0) EditorGUILayout.LabelField($"● {dirtyCount} 条未保存", dirtyHintStyle, GUILayout.Width(100));

        bool oldEnabled = GUI.enabled;
        GUI.enabled = dirtyCount > 0;
        Color oldBackground = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.30f, 0.55f, 0.90f);
        if (GUILayout.Button("保存到 Excel 并同步 JSON", GUILayout.Width(190), GUILayout.Height(22))) SaveData();
        GUI.backgroundColor = oldBackground;
        GUI.enabled = oldEnabled;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField("color_state：0=不可设置颜色，1=可设置不透明颜色，2=可设置透明颜色；搜索匹配 ID、资源名和备注。", EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
    }

    /// <summary>统计所有筛选范围内的未保存修改总数</summary>
    private int GetDirtyCount()
    {
        int count = 0;
        foreach (ModelInfoRow row in allRows)
        {
            if (row.IsDirty) count++;
        }
        return count;
    }

    /// <summary>存在未保存修改时请求用户确认丢弃，否则直接允许操作</summary>
    private bool ConfirmDiscardChanges(string message)
    {
        return GetDirtyCount() == 0 || EditorUtility.DisplayDialog("存在未保存修改", message, "丢弃并继续", "取消");
    }

    /// <summary>使用系统默认程序打开生物模型详情源表</summary>
    private void OpenModelInfoExcel()
    {
        if (File.Exists(excelPathModelInfo))
            System.Diagnostics.Process.Start(excelPathModelInfo);
        else
            EditorUtility.DisplayDialog("错误", $"身体部件 Excel 不存在：\n{excelPathModelInfo}", "确定");
    }

    #endregion

    #region 表格与虚拟列表绘制

    /// <summary>绘制固定表头及仅包含可视行的滚动表格</summary>
    private void DrawTable()
    {
        Rect headerRect = GUILayoutUtility.GetRect(0, HeaderHeight, GUILayout.ExpandWidth(true));
        Rect listRect = GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        tableContentWidth = Mathf.Max(TableMinWidth, listRect.width - 2f);
        DrawTableHeader(headerRect);
        if (showRows.Count == 0)
        {
            GUI.Label(new Rect(listRect.x + 8, listRect.y + 8, Mathf.Max(300, listRect.width - 16), 24), "没有符合当前筛选条件的身体部件。", EditorStyles.label);
            return;
        }
        DrawVirtualizedRows(listRect);
    }

    /// <summary>按列表水平滚动位置同步绘制全部参数列头</summary>
    private void DrawTableHeader(Rect headerRect)
    {
        GUI.BeginGroup(headerRect);
        float x = -scrollPos.x;
        DrawHeaderCell(new Rect(x, 0, IconColumnWidth, HeaderHeight), "图标", "部件外观图标，来源为 Textures/Skins 或 Textures/Items");
        x += IconColumnWidth;
        DrawHeaderCell(new Rect(x, 0, IdColumnWidth, HeaderHeight), "ID", "id：部件配置ID");
        x += IdColumnWidth;
        DrawHeaderCell(new Rect(x, 0, ModelColumnWidth, HeaderHeight), "物种 model_id", "model_id：所属生物模组/物种ID");
        x += ModelColumnWidth;
        DrawHeaderCell(new Rect(x, 0, ShowTypeColumnWidth, HeaderHeight), "展示 show_type", "show_type：0=默认，1=立绘");
        x += ShowTypeColumnWidth;
        DrawHeaderCell(new Rect(x, 0, PartColumnWidth, HeaderHeight), "部位 part_type", "part_type：CreatureSkinTypeEnum 部位类型");
        x += PartColumnWidth;
        DrawHeaderCell(new Rect(x, 0, ResNameColumnWidth, HeaderHeight), "资源名 res_name", "res_name：Spine 皮肤资源名");
        x += ResNameColumnWidth;
        DrawHeaderCell(new Rect(x, 0, GetRemarkColumnWidth(), HeaderHeight), "备注 remark", "remark：配置备注");
        x += GetRemarkColumnWidth();
        DrawHeaderCell(new Rect(x, 0, ColorStateColumnWidth, HeaderHeight), "颜色状态 color_state", "color_state：0=不可设置，1=不透明颜色，2=透明颜色");
        GUI.EndGroup();
    }

    /// <summary>绘制单个带字段说明的表头单元格</summary>
    private void DrawHeaderCell(Rect rect, string label, string tooltip)
    {
        GUI.Box(rect, GUIContent.none, EditorStyles.toolbar);
        GUI.Label(rect, new GUIContent(label, tooltip), headerTextStyle);
    }

    /// <summary>通过 GUI.ScrollView 只绘制当前可见范围内的部件行</summary>
    private void DrawVirtualizedRows(Rect listRect)
    {
        float contentHeight = Mathf.Max(0, showRows.Count * RowHeight);
        Rect contentRect = new Rect(0, 0, tableContentWidth, contentHeight);
        scrollPos = GUI.BeginScrollView(listRect, scrollPos, contentRect, false, false);

        int first = Mathf.Max(0, Mathf.FloorToInt(scrollPos.y / RowHeight) - 1);
        int last = Mathf.Min(showRows.Count, Mathf.CeilToInt((scrollPos.y + listRect.height) / RowHeight) + 1);
        for (int i = first; i < last; i++)
        {
            Rect rowRect = new Rect(0, i * RowHeight, tableContentWidth, RowHeight);
            DrawModelInfoRow(showRows[i], rowRect, i % 2 == 1);
        }
        GUI.EndScrollView();
    }

    /// <summary>绘制单条部件的全部参数，并在最后一列提供颜色状态下拉</summary>
    private void DrawModelInfoRow(ModelInfoRow row, Rect rowRect, bool oddRow)
    {
        bool isPrimary = row.id == selectedPreviewRowId;
        bool isSelected = IsPreviewPartSelected(row.id);
        if (Event.current.type == EventType.Repaint)
        {
            Color background = isPrimary
                ? new Color(0.20f, 0.55f, 0.90f, 0.32f)
                : isSelected
                    ? new Color(0.20f, 0.75f, 0.65f, 0.22f)
                    : row.IsDirty
                    ? new Color(0.85f, 0.58f, 0.12f, 0.24f)
                    : oddRow ? new Color(1f, 1f, 1f, 0.035f) : new Color(0, 0, 0, 0);
            EditorGUI.DrawRect(rowRect, background);
            if (isSelected && row.IsDirty)
                EditorGUI.DrawRect(new Rect(rowRect.x, rowRect.y, 4f, rowRect.height), new Color(1f, 0.72f, 0.20f, 0.95f));
        }

        float x = rowRect.x;
        DrawPartIcon(row, new Rect(x, rowRect.y, IconColumnWidth, RowHeight));
        x += IconColumnWidth;
        DrawTextCell(new Rect(x, rowRect.y, IdColumnWidth, RowHeight), row.IsDirty ? $"● {row.id}" : row.id.ToString(), $"id={row.id}");
        x += IdColumnWidth;
        string speciesText = $"{row.modelId} | {GetSpeciesName(row.modelId)}";
        DrawTextCell(new Rect(x, rowRect.y, ModelColumnWidth, RowHeight), speciesText, $"model_id={row.modelId}\n{GetSpeciesName(row.modelId)}");
        x += ModelColumnWidth;
        DrawTextCell(new Rect(x, rowRect.y, ShowTypeColumnWidth, RowHeight), GetShowTypeLabel(row.showType), $"show_type={row.showType}");
        x += ShowTypeColumnWidth;
        DrawTextCell(new Rect(x, rowRect.y, PartColumnWidth, RowHeight), GetPartTypeLabel(row.partType), $"part_type={row.partType}\n{(CreatureSkinTypeEnum)row.partType}");
        x += PartColumnWidth;
        DrawTextCell(new Rect(x, rowRect.y, ResNameColumnWidth, RowHeight), row.resName, $"res_name={row.resName}");
        x += ResNameColumnWidth;
        DrawTextCell(new Rect(x, rowRect.y, GetRemarkColumnWidth(), RowHeight), row.remark, $"remark={row.remark}");
        x += GetRemarkColumnWidth();

        Rect colorRect = new Rect(x + 5, rowRect.y + (RowHeight - 20f) * 0.5f, ColorStateColumnWidth - 10, 20f);
        Color oldBackground = GUI.backgroundColor;
        if (row.IsDirty) GUI.backgroundColor = new Color(1f, 0.82f, 0.38f);
        int newColorState = EditorGUI.Popup(colorRect, row.colorState, ColorStateLabels);
        if (newColorState != row.colorState)
        {
            row.colorState = newColorState;
            if (IsPreviewPartSelected(row.id)) RefreshPreviewSelection();
        }
        GUI.backgroundColor = oldBackground;

        UnityEngine.Event currentEvent = UnityEngine.Event.current;
        if (currentEvent.type == UnityEngine.EventType.MouseDown && currentEvent.button == 0
            && rowRect.Contains(currentEvent.mousePosition) && !colorRect.Contains(currentEvent.mousePosition))
        {
            SelectPreviewRow(row);
            currentEvent.Use();
        }
    }

    /// <summary>绘制只读文本参数，悬浮可查看原始字段名与完整内容</summary>
    private void DrawTextCell(Rect rect, string value, string tooltip)
    {
        GUI.Label(rect, new GUIContent(value ?? "", tooltip ?? ""), cellTextStyle);
    }

    /// <summary>备注列占据表格多余宽度，窗口较窄时使用最小宽度</summary>
    private float GetRemarkColumnWidth()
    {
        float otherColumnsWidth = IconColumnWidth + IdColumnWidth + ModelColumnWidth + ShowTypeColumnWidth + PartColumnWidth
            + ResNameColumnWidth + ColorStateColumnWidth;
        return Mathf.Max(RemarkColumnMinWidth, tableContentWidth - otherColumnsWidth);
    }

    /// <summary>按物种 mark_name 与部件 res_name 生成项目统一的图标资源名</summary>
    private string GetPartIconName(ModelInfoRow row)
    {
        if (row == null || string.IsNullOrEmpty(row.resName)) return "";
        if (!modelMarkNameMap.TryGetValue(row.modelId, out string markName) || string.IsNullOrEmpty(markName)) return "";
        return $"{markName}_Atlas_{row.resName.Replace("/", "_")}";
    }

    /// <summary>懒加载并缓存部件图标，依次查找皮肤目录、装备目录和全局精确同名贴图</summary>
    private Texture2D GetPartIconTexture(string iconName)
    {
        if (string.IsNullOrEmpty(iconName)) return null;
        if (iconCache.TryGetValue(iconName, out Texture2D cached)) return cached;

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SkinIconFolder}/{iconName}.png");
        if (tex == null) tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ItemIconFolder}/{iconName}.png");
        if (tex == null)
        {
            string[] guids = AssetDatabase.FindAssets($"{iconName} t:Texture2D");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != iconName) continue;
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                break;
            }
        }
        iconCache[iconName] = tex;
        return tex;
    }

    /// <summary>在行首绘制 32×32 部件图标，缺失时显示占位及生成方式提示</summary>
    private void DrawPartIcon(ModelInfoRow row, Rect cellRect)
    {
        string iconName = GetPartIconName(row);
        Texture2D tex = GetPartIconTexture(iconName);
        Rect iconRect = new Rect(
            cellRect.x + (cellRect.width - IconSize) * 0.5f,
            cellRect.y + (cellRect.height - IconSize) * 0.5f,
            IconSize,
            IconSize);

        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(iconRect, new Color(0.12f, 0.12f, 0.12f, 0.55f));
            if (tex != null) GUI.DrawTexture(iconRect, tex, ScaleMode.ScaleToFit, true);
        }

        if (tex != null)
        {
            string tooltip = $"{row.remark}\n{row.resName}\n{AssetDatabase.GetAssetPath(tex)}";
            GUI.Label(iconRect, new GUIContent("", tooltip), GUIStyle.none);
        }
        else
        {
            string tooltip = string.IsNullOrEmpty(iconName)
                ? "当前物种缺少 mark_name，或部件 res_name 为空，无法推导图标资源名。"
                : $"未找到部件图标：{iconName}\n已查找 Textures/Skins、Textures/Items 及项目内同名贴图。\n可在「游戏/游戏资源处理」重新生成对应的 Spine 图标。";
            GUI.Label(iconRect, new GUIContent("?", tooltip), missingIconStyle);
        }
    }

    #endregion

    #region 保存与同步校验

    /// <summary>将全部颜色状态修改写回 Excel，重导并核验 JSON 后提交编辑快照</summary>
    private void SaveData()
    {
        List<ModelInfoRow> changes = new List<ModelInfoRow>();
        foreach (ModelInfoRow row in allRows)
        {
            if (row.IsDirty) changes.Add(row);
        }
        if (changes.Count == 0)
        {
            EditorUtility.DisplayDialog("提示", "没有检测到颜色状态变更。", "确定");
            return;
        }

        if (!EditorUtility.DisplayDialog("确认保存", $"将修改 {changes.Count} 个身体部件的 color_state，写回 Excel 并同步 CreatureModelInfo.txt（运行时 JSON）。\n\n确定继续吗？", "保存", "取消"))
            return;
        if (!CheckExcelWritable()) return;

        bool excelWritten = false;
        try
        {
            WriteChangesToExcel(changes);
            excelWritten = true;
            ExcelUtil.ExcelToJsonItem(excelPathModelInfo);
            VerifyJson(changes);
            ClearRuntimeCaches();
            AssetDatabase.Refresh();

            foreach (ModelInfoRow row in changes) row.originalColorState = row.colorState;
            EditorUtility.DisplayDialog("保存完成", $"已保存 {changes.Count} 个身体部件的颜色状态，并核验 CreatureModelInfo.txt 同步成功。", "确定");
        }
        catch (Exception ex)
        {
            string stageMessage = excelWritten
                ? "Excel 已写入，但 JSON 同步或校验失败。修改仍保留为未保存状态，请检查 Console 后重试，或使用「处理 Excel」重新导出。"
                : "写回 Excel 失败，请确认文件未被占用。";
            LogUtil.LogError($"物种身体部件颜色状态保存失败: {ex}");
            EditorUtility.DisplayDialog("保存失败", $"{stageMessage}\n\n{ex.Message}", "确定");
        }
    }

    /// <summary>保存前探测源表是否可写，避免导出器遇到占用时静默跳过</summary>
    private bool CheckExcelWritable()
    {
        try
        {
            using (File.Open(excelPathModelInfo, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            return true;
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog("文件不可写", $"请先关闭身体部件 Excel 文件再保存：\n{excelPathModelInfo}\n\n{ex.Message}", "确定");
            return false;
        }
    }

    /// <summary>在单个 EPPlus 会话中按 ID 定位行，以数值类型写入 color_state</summary>
    private void WriteChangesToExcel(List<ModelInfoRow> changes)
    {
        using (ExcelPackage pack = new ExcelPackage(new FileInfo(excelPathModelInfo)))
        {
            ExcelWorksheet sheet = pack.Workbook.Worksheets[SheetModelInfo];
            if (sheet == null) throw new InvalidDataException($"找不到工作表 {SheetModelInfo}");
            Dictionary<string, int> colMap = BuildColMap(sheet);
            if (!colMap.TryGetValue("color_state", out int colorColumn)) throw new InvalidDataException("源表缺少 color_state 列");

            Dictionary<long, int> excelRowMap = new Dictionary<long, int>();
            for (int row = 4; row <= sheet.Dimension.End.Row; row++)
            {
                if (long.TryParse(sheet.Cells[row, 1].Text, out long id)) excelRowMap[id] = row;
            }
            foreach (ModelInfoRow change in changes)
            {
                if (!excelRowMap.TryGetValue(change.id, out int excelRow))
                    throw new InvalidDataException($"源表中找不到部件ID {change.id}，请刷新后重试");
                sheet.Cells[excelRow, colorColumn].Value = change.colorState;
            }
            pack.Save();
        }
    }

    /// <summary>读取刚导出的 JSON，逐条确认所有修改后的颜色状态已经生效</summary>
    private void VerifyJson(List<ModelInfoRow> changes)
    {
        string jsonPath = Application.dataPath + "/Resources/JsonText/CreatureModelInfo.txt";
        if (!File.Exists(jsonPath)) throw new FileNotFoundException("未生成 CreatureModelInfo.txt", jsonPath);
        CreatureModelInfoBean[] jsonRows = JsonConvert.DeserializeObject<CreatureModelInfoBean[]>(File.ReadAllText(jsonPath));
        if (jsonRows == null) throw new InvalidDataException("CreatureModelInfo.txt 反序列化结果为空");

        Dictionary<long, int> jsonColorMap = new Dictionary<long, int>();
        foreach (CreatureModelInfoBean row in jsonRows) jsonColorMap[row.id] = row.color_state;
        foreach (ModelInfoRow change in changes)
        {
            if (!jsonColorMap.TryGetValue(change.id, out int colorState))
                throw new InvalidDataException($"JSON 中缺少部件ID {change.id}");
            if (colorState != change.colorState)
                throw new InvalidDataException($"部件ID {change.id} 的 JSON color_state={colorState}，预期为 {change.colorState}");
        }
    }

    /// <summary>清理 CreatureModelInfo 的运行时静态缓存，确保后续读取使用新配置</summary>
    private void ClearRuntimeCaches()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
        typeof(CreatureModelInfoCfg).GetField("dicData", flags)?.SetValue(null, null);
        typeof(CreatureModelInfoCfg).GetField("arrayData", flags)?.SetValue(null, null);
        CreatureModelInfoCfg.dicDetailsModelInfo = null;
    }

    #endregion
}
