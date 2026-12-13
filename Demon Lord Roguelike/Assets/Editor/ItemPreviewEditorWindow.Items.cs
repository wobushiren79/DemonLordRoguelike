using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// 道具预览窗口的道具数据、组合筛选、虚拟列表、图集图标与详情绘制。
/// </summary>
public partial class ItemPreviewEditorWindow
{
    #region 道具行模型
    /// <summary>单个道具的编辑器显示与外观检查缓存。</summary>
    private sealed class ItemPreviewRow
    {
        /// <summary>原始道具配置。</summary>
        public ItemsInfoBean Item { get; }
        /// <summary>直读中文语言表得到的显示名。</summary>
        public string Name { get; }
        /// <summary>装备对应的模型部件配置，非装备或配置缺失时为空。</summary>
        public CreatureModelInfoBean AppearanceInfo { get; }
        /// <summary>外观配置问题；空字符串表示有效。</summary>
        public string AppearanceIssue { get; }
        /// <summary>是否存在可注入 Spine 的有效外观。</summary>
        public bool HasAppearance => Item != null && Item.IsEquipType() && AppearanceInfo != null && !string.IsNullOrEmpty(AppearanceInfo.res_name);

        /// <summary>创建只读道具显示行并预检外观配置。</summary>
        /// <param name="item">道具配置。</param>
        /// <param name="name">中文显示名。</param>
        public ItemPreviewRow(ItemsInfoBean item, string name)
        {
            Item = item;
            Name = name;
            if (item == null || !item.IsEquipType())
                return;
            if (item.creature_model_info_id <= 0)
            {
                AppearanceIssue = "未配置 creature_model_info_id，该装备只有数据效果，没有 Spine 外观。";
                return;
            }
            AppearanceInfo = CreatureModelInfoCfg.GetItemData(item.creature_model_info_id);
            if (AppearanceInfo == null)
                AppearanceIssue = $"找不到模型部件配置：{item.creature_model_info_id}";
            else if (string.IsNullOrEmpty(AppearanceInfo.res_name))
                AppearanceIssue = "模型部件未配置 Spine 皮肤名。";
        }
    }
    #endregion

    #region 筛选与列表状态
    /// <summary>名称、ID、备注搜索文本。</summary>
    private string searchText = "";
    /// <summary>道具类型筛选，0=全部。</summary>
    private int filterItemType;
    /// <summary>物种模组筛选，-1=全部，0=通用。</summary>
    private long filterModelId = -1;
    /// <summary>武器子类型筛选，0=全部。</summary>
    private int filterWeaponType;
    /// <summary>具体物种筛选是否同时包含通用装备。</summary>
    private bool includeUniversal = true;
    /// <summary>是否只显示当前预览生物可装备的道具。</summary>
    private bool onlyCurrentCreature;
    /// <summary>是否只显示已加入搭配的道具。</summary>
    private bool onlySelected;
    /// <summary>是否隐藏没有 Spine 外观的装备。</summary>
    private bool hideNoAppearance;
    /// <summary>类型筛选值。</summary>
    private List<int> itemTypeValues;
    /// <summary>物种筛选值。</summary>
    private List<long> speciesValues;
    /// <summary>武器子类型筛选值。</summary>
    private List<int> weaponTypeValues;
    /// <summary>类型筛选显示文本。</summary>
    private string[] itemTypeLabels = new string[0];
    /// <summary>物种筛选显示文本。</summary>
    private string[] speciesLabels = new string[0];
    /// <summary>武器子类型筛选显示文本。</summary>
    private string[] weaponTypeLabels = new string[0];
    /// <summary>道具列表滚动位置。</summary>
    private Vector2 scrollItems;
    /// <summary>中栏滚动位置。</summary>
    private Vector2 scrollDetails;
    /// <summary>道具行高。</summary>
    private const float ItemRowHeight = 56f;
    /// <summary>道具行左侧图标边长，按钮文字按此宽度留白。</summary>
    private const float ItemRowIconSize = 42f;
    #endregion

    #region 图标缓存
    /// <summary>图集 Sprite 缓存，包含 null 负结果。</summary>
    private Dictionary<string, Sprite> iconCache;
    /// <summary>图集资源缓存，包含 null 负结果。</summary>
    private Dictionary<string, SpriteAtlas> atlasCache;
    /// <summary>独立贴图回退缓存，包含 null 负结果。</summary>
    private Dictionary<string, Texture2D> textureCache;
    #endregion

    #region 道具数据与名称
    /// <summary>从 ItemsInfoCfg 构建道具显示行并预检外观，不读取运行时多语言属性。</summary>
    private void BuildItemRows()
    {
        allItems.Clear();
        itemRowsById.Clear();
        ItemsInfoBean[] items = ItemsInfoCfg.GetAllArrayData();
        if (items == null)
            return;
        foreach (ItemsInfoBean item in items)
        {
            if (item == null || itemRowsById.ContainsKey(item.id))
                continue;
            ItemPreviewRow row = new ItemPreviewRow(item, GetItemName(item));
            allItems.Add(row);
            itemRowsById.Add(item.id, row);
        }
        allItems.Sort((left, right) => left.Item.id.CompareTo(right.Item.id));
    }

    /// <summary>获取道具中文名，依次回退到备注和 ID。</summary>
    /// <param name="item">道具配置。</param>
    /// <returns>编辑器安全的显示名。</returns>
    private string GetItemName(ItemsInfoBean item)
    {
        if (item == null)
            return "无效道具";
        if (itemNameMap.TryGetValue(item.name, out string name) && !string.IsNullOrEmpty(name))
            return name;
        if (!string.IsNullOrEmpty(item.remark))
            return item.remark;
        return $"道具 {item.id}";
    }

    /// <summary>按 ID 获取道具中文名，失效 ID 保留数值便于排查。</summary>
    /// <param name="itemId">道具 ID。</param>
    /// <returns>道具显示名。</returns>
    private string GetItemName(long itemId)
    {
        return itemRowsById.TryGetValue(itemId, out ItemPreviewRow row) ? row.Name : $"未知道具 {itemId}";
    }

    /// <summary>获取物种模组名，优先中文语言，其次备注和 mark_name。</summary>
    /// <param name="modelId">物种模组 ID。</param>
    /// <returns>物种显示名。</returns>
    private string GetModelName(long modelId)
    {
        if (modelId == 0)
            return "通用";
        CreatureModelBean model = CreatureModelCfg.GetItemData(modelId);
        if (model == null)
            return $"未知物种 {modelId}";
        if (modelNameMap.TryGetValue(model.name, out string languageName) && !string.IsNullOrEmpty(languageName))
            return languageName;
        if (!string.IsNullOrEmpty(model.remark))
            return model.remark;
        return !string.IsNullOrEmpty(model.mark_name) ? model.mark_name : $"物种 {modelId}";
    }

    /// <summary>获取道具类型的中文显示名，兼容未声明的新数值。</summary>
    /// <param name="itemType">道具类型数值。</param>
    /// <returns>类型显示名。</returns>
    private string GetItemTypeName(int itemType)
    {
        switch ((ItemTypeEnum)itemType)
        {
            case ItemTypeEnum.Hat: return "帽子";
            case ItemTypeEnum.Clothes: return "衣服";
            case ItemTypeEnum.Pants: return "裤子";
            case ItemTypeEnum.Shoe: return "鞋子";
            case ItemTypeEnum.NoseRing: return "鼻环";
            case ItemTypeEnum.FingerRing: return "戒指";
            case ItemTypeEnum.Weapon: return "武器";
            case ItemTypeEnum.Juice: return "魔汁";
            case ItemTypeEnum.TransformPotion: return "幻化药";
            case ItemTypeEnum.RestorePotion: return "幻原药";
            case ItemTypeEnum.LevelUpPotion: return "升级药水";
            case ItemTypeEnum.LevelDownPotion: return "降级药水";
            case ItemTypeEnum.RarityUpPotion: return "升阶药水";
            case ItemTypeEnum.RarityDownPotion: return "降阶药水";
            case ItemTypeEnum.Portrait: return "头像";
            default: return itemType == 1000 ? "魔晶" : $"类型 {itemType}";
        }
    }

    /// <summary>获取武器子类型的中文显示名。</summary>
    /// <param name="weaponType">武器子类型数值。</param>
    /// <returns>武器子类型显示名。</returns>
    private string GetWeaponTypeName(int weaponType)
    {
        switch ((ItemTypeWeaponEnum)weaponType)
        {
            case ItemTypeWeaponEnum.Staff: return "法杖";
            case ItemTypeWeaponEnum.OneHanded: return "单手剑";
            case ItemTypeWeaponEnum.TwoHanded: return "双手剑";
            case ItemTypeWeaponEnum.SwordAndShield: return "刀盾";
            case ItemTypeWeaponEnum.GreatSword: return "大剑";
            case ItemTypeWeaponEnum.GreatShield: return "大盾";
            case ItemTypeWeaponEnum.Bow: return "弓";
            case ItemTypeWeaponEnum.Thrown: return "投掷物";
            case ItemTypeWeaponEnum.Explosive: return "爆炸物";
            case ItemTypeWeaponEnum.Lance: return "长枪";
            default: return $"武器类型 {weaponType}";
        }
    }
    #endregion

    #region 筛选
    /// <summary>按实际配置重建类型、物种和武器子类型选项，并保持有效选中值。</summary>
    private void BuildFilterOptions()
    {
        HashSet<int> typeSet = new HashSet<int>();
        HashSet<long> modelSet = new HashSet<long>();
        foreach (ItemPreviewRow row in allItems)
        {
            typeSet.Add(row.Item.item_type);
            modelSet.Add(row.Item.creature_model_id);
        }

        itemTypeValues.Clear();
        itemTypeValues.Add(0);
        List<int> types = new List<int>(typeSet);
        types.Sort();
        itemTypeValues.AddRange(types);
        List<string> typeLabels = new List<string> { "全部类型" };
        foreach (int type in types)
            typeLabels.Add($"{GetItemTypeName(type)} ({type})");
        itemTypeLabels = typeLabels.ToArray();
        if (!itemTypeValues.Contains(filterItemType))
            filterItemType = 0;
        if (filterItemType != (int)ItemTypeEnum.Weapon)
            filterWeaponType = 0;

        speciesValues.Clear();
        speciesValues.Add(-1);
        List<long> models = new List<long>(modelSet);
        models.Sort((left, right) =>
        {
            if (left == 0 && right != 0) return -1;
            if (right == 0 && left != 0) return 1;
            return string.Compare(GetModelName(left), GetModelName(right), StringComparison.Ordinal);
        });
        speciesValues.AddRange(models);
        List<string> modelLabels = new List<string> { "全部物种" };
        foreach (long modelId in models)
            modelLabels.Add($"{GetModelName(modelId)} ({modelId})");
        speciesLabels = modelLabels.ToArray();
        if (!speciesValues.Contains(filterModelId))
            filterModelId = -1;
        RebuildWeaponTypeOptions();
    }

    /// <summary>按当前物种范围重建武器子类型选项，通用武器随“包含通用”开关纳入。</summary>
    private void RebuildWeaponTypeOptions()
    {
        HashSet<int> weaponSet = new HashSet<int>();
        foreach (ItemPreviewRow row in allItems)
        {
            ItemsInfoBean item = row.Item;
            if (item.item_type != (int)ItemTypeEnum.Weapon || item.item_weapon_type <= 0)
                continue;
            if (filterModelId >= 0 && item.creature_model_id != filterModelId
                && !(includeUniversal && filterModelId > 0 && item.creature_model_id == 0))
                continue;
            weaponSet.Add(item.item_weapon_type);
        }
        weaponTypeValues.Clear();
        weaponTypeValues.Add(0);
        List<int> weapons = new List<int>(weaponSet);
        weapons.Sort();
        weaponTypeValues.AddRange(weapons);
        List<string> labels = new List<string> { "全部武器类型" };
        foreach (int weaponType in weapons)
            labels.Add($"{GetWeaponTypeName(weaponType)} ({weaponType})");
        weaponTypeLabels = labels.ToArray();
        if (!weaponTypeValues.Contains(filterWeaponType))
            filterWeaponType = 0;
    }

    /// <summary>按全部筛选条件重建真实过滤后的列表，并按名称、ID 稳定排序。</summary>
    private void RebuildFilteredItems()
    {
        filteredItems.Clear();
        CreatureInfoBean currentCreature = GetSelectedCreature();
        string key = string.IsNullOrEmpty(searchText) ? null : searchText.Trim();
        foreach (ItemPreviewRow row in allItems)
        {
            ItemsInfoBean item = row.Item;
            if (onlySelected && !IsItemSelected(item.id))
                continue;
            if (onlyCurrentCreature && (currentCreature == null || !item.IsEquipType() || !item.CanEquipForCreature(currentCreature)))
                continue;
            if (hideNoAppearance && item.IsEquipType() && !row.HasAppearance)
                continue;
            if (filterItemType != 0 && item.item_type != filterItemType)
                continue;
            if (filterModelId >= 0 && item.creature_model_id != filterModelId
                && !(includeUniversal && filterModelId > 0 && item.creature_model_id == 0))
                continue;
            if (filterWeaponType != 0 && (item.item_type != (int)ItemTypeEnum.Weapon || item.item_weapon_type != filterWeaponType))
                continue;
            if (!MatchesSearch(row, key))
                continue;
            filteredItems.Add(row);
        }
        filteredItems.Sort((left, right) =>
        {
            int result = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
            return result != 0 ? result : left.Item.id.CompareTo(right.Item.id);
        });
    }

    /// <summary>判断道具是否命中名称、ID、备注或图标资源搜索。</summary>
    /// <param name="row">道具显示行。</param>
    /// <param name="key">已清理的搜索文本。</param>
    /// <returns>是否命中。</returns>
    private bool MatchesSearch(ItemPreviewRow row, string key)
    {
        if (string.IsNullOrEmpty(key))
            return true;
        return ContainsIgnoreCase(row.Name, key)
            || row.Item.id.ToString().Contains(key)
            || ContainsIgnoreCase(row.Item.remark, key)
            || ContainsIgnoreCase(row.Item.icon_res, key);
    }

    /// <summary>执行忽略大小写的包含匹配，null 视为不匹配。</summary>
    /// <param name="source">原始文本。</param>
    /// <param name="key">搜索文本。</param>
    /// <returns>是否包含。</returns>
    private bool ContainsIgnoreCase(string source, string key)
    {
        return !string.IsNullOrEmpty(source) && source.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>清除全部列表筛选，不改变当前搭配和预览生物。</summary>
    private void ResetFilters()
    {
        searchText = "";
        filterItemType = 0;
        filterModelId = -1;
        filterWeaponType = 0;
        includeUniversal = true;
        onlyCurrentCreature = false;
        onlySelected = false;
        hideNoAppearance = false;
        BuildFilterOptions();
        RebuildFilteredItems();
        SavePreferences();
    }
    #endregion

    #region 左栏与列表绘制
    /// <summary>绘制左栏的筛选工具、计数和虚拟化道具列表。</summary>
    private void DrawItemsColumn()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(ItemsColumnWidth), GUILayout.ExpandHeight(true));
        EditorGUILayout.LabelField($"道具列表（{filteredItems.Count}/{allItems.Count}，已选 {selectedItemIds.Count}）", sectionStyle);

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("搜索", GUILayout.Width(36));
        string newSearch = EditorGUILayout.TextField(searchText ?? "");
        if (newSearch != searchText)
        {
            searchText = newSearch;
            RebuildFilteredItems();
            SavePreferences();
        }
        if (GUILayout.Button("清除筛选", GUILayout.Width(72)))
            ResetFilters();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("类型", GUILayout.Width(36));
        int typeIndex = Mathf.Max(0, itemTypeValues.IndexOf(filterItemType));
        int newTypeIndex = EditorGUILayout.Popup(typeIndex, itemTypeLabels, GUILayout.Width(145));
        if (itemTypeValues.Count > 0 && newTypeIndex != typeIndex)
        {
            filterItemType = itemTypeValues[newTypeIndex];
            if (filterItemType != (int)ItemTypeEnum.Weapon)
                filterWeaponType = 0;
            RebuildWeaponTypeOptions();
            RebuildFilteredItems();
            SavePreferences();
        }
        EditorGUILayout.LabelField("物种", GUILayout.Width(36));
        int modelIndex = Mathf.Max(0, speciesValues.IndexOf(filterModelId));
        int newModelIndex = EditorGUILayout.Popup(modelIndex, speciesLabels, GUILayout.Width(160));
        if (speciesValues.Count > 0 && newModelIndex != modelIndex)
        {
            filterModelId = speciesValues[newModelIndex];
            RebuildWeaponTypeOptions();
            RebuildFilteredItems();
            SavePreferences();
        }
        EditorGUILayout.EndHorizontal();

        if (filterItemType == (int)ItemTypeEnum.Weapon)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("武器子类型", GUILayout.Width(72));
            int weaponIndex = Mathf.Max(0, weaponTypeValues.IndexOf(filterWeaponType));
            int newWeaponIndex = EditorGUILayout.Popup(weaponIndex, weaponTypeLabels);
            if (weaponTypeValues.Count > 0 && newWeaponIndex != weaponIndex)
            {
                filterWeaponType = weaponTypeValues[newWeaponIndex];
                RebuildFilteredItems();
                SavePreferences();
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.BeginHorizontal();
        DrawFilterToggle("包含通用", ref includeUniversal, true);
        DrawFilterToggle("仅当前生物可装备", ref onlyCurrentCreature);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        DrawFilterToggle("仅看已选", ref onlySelected);
        DrawFilterToggle("隐藏无 Spine 外观", ref hideNoAppearance);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField("点击装备行即可穿上/卸下；非装备点击查看详情。", EditorStyles.miniLabel);

        if (filteredItems.Count == 0)
            EditorGUILayout.HelpBox("没有符合当前条件的道具。", MessageType.Info);
        DrawVirtualItemList();
        EditorGUILayout.EndVertical();
    }

    /// <summary>绘制一个筛选开关，并在变更后同步刷新与持久化。</summary>
    /// <param name="label">开关文本。</param>
    /// <param name="value">被修改的筛选字段。</param>
    /// <param name="rebuildWeaponOptions">是否同时重建武器子类型选项。</param>
    private void DrawFilterToggle(string label, ref bool value, bool rebuildWeaponOptions = false)
    {
        bool newValue = EditorGUILayout.ToggleLeft(label, value);
        if (newValue == value)
            return;
        value = newValue;
        if (rebuildWeaponOptions)
            RebuildWeaponTypeOptions();
        RebuildFilteredItems();
        SavePreferences();
    }

    /// <summary>按固定行高绘制可见道具，结束滚动区域后再处理会改变筛选结果的点击。</summary>
    private void DrawVirtualItemList()
    {
        int total = filteredItems.Count;
        ItemPreviewRow clickedRow = null;
        scrollItems = EditorGUILayout.BeginScrollView(scrollItems, GUILayout.ExpandHeight(true));
        int first = Mathf.Clamp(Mathf.FloorToInt(scrollItems.y / ItemRowHeight) - 1, 0, total);
        int visibleCount = Mathf.CeilToInt(position.height / ItemRowHeight) + 2;
        int last = Mathf.Min(total, first + visibleCount);
        if (first > 0)
            GUILayout.Space(first * ItemRowHeight);
        for (int i = first; i < last; i++)
        {
            if (DrawItemRow(filteredItems[i]))
                clickedRow = filteredItems[i];
        }
        if (last < total)
            GUILayout.Space((total - last) * ItemRowHeight);
        EditorGUILayout.EndScrollView();
        if (clickedRow != null)
            HandleItemRowClick(clickedRow);
    }

    /// <summary>用同一固定行高绘制整行按钮，首行显示名称，次行显示 ID、类型与物种。</summary>
    /// <param name="row">道具显示行。</param>
    /// <returns>本行是否被点击。</returns>
    private bool DrawItemRow(ItemPreviewRow row)
    {
        ItemsInfoBean item = row.Item;
        bool isSelected = IsItemSelected(item.id);
        Color oldColor = GUI.backgroundColor;
        if (isSelected)
            GUI.backgroundColor = new Color(0.45f, 0.85f, 0.55f);
        else if (selectedItemId == item.id)
            GUI.backgroundColor = new Color(0.5f, 0.75f, 1f);

        Rect rowRect = GUILayoutUtility.GetRect(0f, ItemRowHeight, GUILayout.ExpandWidth(true));
        Rect buttonRect = new Rect(rowRect.x, rowRect.y + 2f, rowRect.width, ItemRowHeight - 4f);
        string selectedMark = isSelected ? "✓ " : "";
        string appearanceMark = item.IsEquipType() && !row.HasAppearance ? "  [无外观]" : "";
        string actionHint = item.IsEquipType() ? "点击穿上/卸下" : "点击查看详情";
        string text = $"{selectedMark}{row.Name}{appearanceMark}\nID:{item.id}  {GetItemTypeName(item.item_type)}  {GetModelName(item.creature_model_id)}";
        string tooltip = string.IsNullOrEmpty(item.remark) || item.remark == row.Name
            ? $"{text}\n{actionHint}"
            : $"{text}\n{item.remark}\n{actionHint}";
        bool clicked = GUI.Button(buttonRect, new GUIContent(text, tooltip), itemRowButtonStyle);
        GUI.backgroundColor = oldColor;
        DrawItemIcon(item, new Rect(rowRect.x + 6f, rowRect.center.y - ItemRowIconSize * 0.5f, ItemRowIconSize, ItemRowIconSize));
        return clicked;
    }
    #endregion

    #region 中栏与详情绘制
    /// <summary>绘制中栏的道具详情和七槽已选搭配。</summary>
    private void DrawDetailsColumn()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(DetailsColumnWidth), GUILayout.ExpandHeight(true));
        scrollDetails = EditorGUILayout.BeginScrollView(scrollDetails, GUILayout.ExpandHeight(true));
        DrawItemDetails();
        DrawSelectedItemsPanel();
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    /// <summary>显示当前道具的大图标、关键配置、外观状态与穿戴操作。</summary>
    private void DrawItemDetails()
    {
        EditorGUILayout.LabelField("道具详情", sectionStyle);
        ItemPreviewRow row = GetSelectedItemRow();
        if (row == null)
        {
            EditorGUILayout.HelpBox("请从左侧选择道具。", MessageType.Info);
            return;
        }
        ItemsInfoBean item = row.Item;
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        DrawItemIcon(item, 96f);
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField(row.Name, sectionStyle);
        EditorGUILayout.LabelField($"ID：{item.id}", EditorStyles.miniLabel);
        DrawDetailLabel("类型", $"{GetItemTypeName(item.item_type)} ({item.item_type})");
        DrawDetailLabel("物种", $"{GetModelName(item.creature_model_id)} ({item.creature_model_id})");
        DrawDetailLabel("堆叠上限", item.num_max.ToString());
        if (item.item_type == (int)ItemTypeEnum.Weapon)
            DrawDetailLabel("武器子类型", $"{GetWeaponTypeName(item.item_weapon_type)} ({item.item_weapon_type})");
        DrawDetailLabel("模型部件 ID", item.creature_model_info_id.ToString());
        DrawDetailLabel("图标资源", item.icon_res);
        DrawDetailLabel("图标旋转", item.icon_rotate_z.ToString("0.##"));
        DrawDetailLabel("奖励稀有度", item.reward_rarity);
        DrawDetailLabel("来源", item.source);
        DrawDetailLabel("备注", item.remark);
        if (!string.IsNullOrEmpty(item.other_data))
        {
            EditorGUILayout.LabelField("other_data（只读）", EditorStyles.miniLabel);
            EditorGUILayout.SelectableLabel(item.other_data, EditorStyles.textArea, GUILayout.MinHeight(36));
        }

        if (!item.IsEquipType())
        {
            EditorGUILayout.HelpBox("该类型不参与装备外观预览，仅展示图标与配置。", MessageType.Info);
        }
        else
        {
            if (!string.IsNullOrEmpty(row.AppearanceIssue))
                EditorGUILayout.HelpBox(row.AppearanceIssue + " 可加入搭配检查，但不会注入 Spine。", MessageType.Warning);
            CreatureInfoBean creature = GetSelectedCreature();
            if (creature != null && !item.CanEquipForCreature(creature))
                EditorGUILayout.HelpBox("当前预览生物不满足该道具的物种、槽位或武器子类型限制；加入时会自动寻找合适生物。", MessageType.Warning);
            bool isSelected = IsItemSelected(item.id);
            if (GUILayout.Button(isSelected ? "从搭配中卸下" : "加入搭配", GUILayout.Height(28)))
                HandleItemRowClick(row);
        }
        EditorGUILayout.EndVertical();
    }

    /// <summary>为字段名留出固定宽度，较长的资源名和备注在值列内换行。</summary>
    /// <param name="label">字段名。</param>
    /// <param name="value">字段值。</param>
    private void DrawDetailLabel(string label, string value)
    {
        string display = string.IsNullOrEmpty(value) ? "—" : value;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(86f));
        GUILayout.Label(new GUIContent(display, display), EditorStyles.wordWrappedLabel, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>获取当前详情道具行。</summary>
    /// <returns>当前行；失效时返回 null。</returns>
    private ItemPreviewRow GetSelectedItemRow()
    {
        return itemRowsById.TryGetValue(selectedItemId, out ItemPreviewRow row) ? row : null;
    }
    #endregion

    #region 图标加载与绘制
    /// <summary>清空图标、图集和独立贴图缓存，供配置刷新后重新加载。</summary>
    private void ClearIconCaches()
    {
        iconCache.Clear();
        atlasCache.Clear();
        textureCache.Clear();
    }

    /// <summary>解析“图标名,图集类型”，未配置后缀时使用指定默认图集。</summary>
    /// <param name="iconRes">原始图标资源串。</param>
    /// <param name="defaultType">默认图集类型。</param>
    /// <param name="atlasType">解析出的图集类型。</param>
    /// <param name="iconName">解析出的图标名。</param>
    private void ParseIconRes(string iconRes, SpriteAtlasTypeEnum defaultType, out SpriteAtlasTypeEnum atlasType, out string iconName)
    {
        atlasType = defaultType;
        iconName = iconRes;
        if (string.IsNullOrEmpty(iconRes))
            return;
        int commaIndex = iconRes.LastIndexOf(',');
        if (commaIndex <= 0 || commaIndex >= iconRes.Length - 1)
            return;
        if (Enum.TryParse(iconRes.Substring(commaIndex + 1), out SpriteAtlasTypeEnum parsedType))
        {
            atlasType = parsedType;
            iconName = iconRes.Substring(0, commaIndex);
        }
    }

    /// <summary>按图集类型懒加载 Sprite，依次回退到独立 Sprite 和全局同名资源，并缓存缺失结果。</summary>
    /// <param name="iconRes">道具 icon_res。</param>
    /// <returns>图标 Sprite；找不到时返回 null。</returns>
    private Sprite GetItemSprite(string iconRes)
    {
        ParseIconRes(iconRes, SpriteAtlasTypeEnum.Items, out SpriteAtlasTypeEnum atlasType, out string iconName);
        if (string.IsNullOrEmpty(iconName))
            return null;
        string cacheKey = $"{atlasType}/{iconName}";
        if (iconCache.TryGetValue(cacheKey, out Sprite cached))
            return cached;

        string atlasPath = $"{IconManager.PathSpriteAtlas}/AtlasFor{atlasType.GetEnumName()}.spriteatlas";
        if (!atlasCache.TryGetValue(atlasPath, out SpriteAtlas atlas))
        {
            atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            atlasCache[atlasPath] = atlas;
        }
        Sprite sprite = atlas != null ? atlas.GetSprite(iconName) : null;
        if (sprite == null)
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ItemIconFolder}/{iconName}.png");
        if (sprite == null)
        {
            string[] guids = AssetDatabase.FindAssets($"{iconName} t:Sprite");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != iconName)
                    continue;
                sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                break;
            }
        }
        iconCache[cacheKey] = sprite;
        return sprite;
    }

    /// <summary>图集与 Sprite 均缺失时回退到独立 Texture2D，并缓存缺失结果。</summary>
    /// <param name="iconRes">道具 icon_res。</param>
    /// <returns>图标贴图；找不到时返回 null。</returns>
    private Texture2D GetItemTexture(string iconRes)
    {
        ParseIconRes(iconRes, SpriteAtlasTypeEnum.Items, out _, out string iconName);
        if (string.IsNullOrEmpty(iconName))
            return null;
        if (textureCache.TryGetValue(iconName, out Texture2D cached))
            return cached;
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ItemIconFolder}/{iconName}.png");
        if (texture == null)
        {
            string[] guids = AssetDatabase.FindAssets($"{iconName} t:Texture2D");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) != iconName)
                    continue;
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                break;
            }
        }
        textureCache[iconName] = texture;
        return texture;
    }

    /// <summary>在 GUILayout 流中绘制指定边长的道具图标。</summary>
    /// <param name="item">道具配置。</param>
    /// <param name="size">图标边长。</param>
    private void DrawItemIcon(ItemsInfoBean item, float size)
    {
        Rect rect = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
        DrawItemIcon(item, rect);
    }

    /// <summary>在指定区域绘制图集 UV 或独立贴图，支持 icon_rotate_z 和缺失占位。</summary>
    /// <param name="item">道具配置。</param>
    /// <param name="rect">目标区域。</param>
    private void DrawItemIcon(ItemsInfoBean item, Rect rect)
    {
        if (item == null || UnityEngine.Event.current.type != UnityEngine.EventType.Repaint)
            return;
        Sprite sprite = GetItemSprite(item.icon_res);
        Texture2D texture = sprite != null ? sprite.texture : GetItemTexture(item.icon_res);
        if (texture == null)
        {
            EditorGUI.DrawRect(rect, new Color(0.25f, 0.25f, 0.25f, 0.35f));
            if (rect.width >= 36f)
                GUI.Label(rect, "无图", EditorStyles.centeredGreyMiniLabel);
            GUI.Label(rect, new GUIContent("", $"图标缺失：{item.icon_res}"), GUIStyle.none);
            return;
        }

        Rect uv = new Rect(0, 0, 1, 1);
        float sourceWidth = texture.width;
        float sourceHeight = texture.height;
        if (sprite != null)
        {
            Rect textureRect = sprite.textureRect;
            uv = new Rect(textureRect.x / texture.width, textureRect.y / texture.height,
                textureRect.width / texture.width, textureRect.height / texture.height);
            sourceWidth = textureRect.width;
            sourceHeight = textureRect.height;
        }
        Rect drawRect = GetAspectFitRect(rect, sourceWidth, sourceHeight);
        Matrix4x4 oldMatrix = GUI.matrix;
        if (Mathf.Abs(item.icon_rotate_z) > 0.001f)
            GUIUtility.RotateAroundPivot(item.icon_rotate_z, drawRect.center);
        GUI.DrawTextureWithTexCoords(drawRect, texture, uv, true);
        GUI.matrix = oldMatrix;
    }

    /// <summary>计算保持原始宽高比并居中适配的目标区域。</summary>
    /// <param name="bounds">可用区域。</param>
    /// <param name="sourceWidth">原始宽度。</param>
    /// <param name="sourceHeight">原始高度。</param>
    /// <returns>适配后的绘制区域。</returns>
    private Rect GetAspectFitRect(Rect bounds, float sourceWidth, float sourceHeight)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0)
            return bounds;
        float scale = Mathf.Min(bounds.width / sourceWidth, bounds.height / sourceHeight);
        float width = sourceWidth * scale;
        float height = sourceHeight * scale;
        return new Rect(bounds.x + (bounds.width - width) * 0.5f, bounds.y + (bounds.height - height) * 0.5f, width, height);
    }
    #endregion
}
