using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// BUFF 快速编辑工具的列表、筛选和行级操作。
/// </summary>
public partial class BuffEditorWindow
{
    #region 列表与筛选

    /// <summary>列表固定行高，用于只绘制可见区域。</summary>
    private const float ListRowHeight = 64f;

    /// <summary>
    /// 按当前搜索和筛选条件重建可见列表。
    /// </summary>
    private void RefreshFilter()
    {
        allRows.Sort((left, right) => left.data.id.CompareTo(right.data.id));
        filteredRows.Clear();
        string query = searchText?.Trim() ?? string.Empty;
        int type = TypeFilterValues[Mathf.Clamp(typeFilterIndex, 0, TypeFilterValues.Length - 1)];
        int rarity = RarityFilterValues[Mathf.Clamp(rarityFilterIndex, 0, RarityFilterValues.Length - 1)];
        string entity = entityFilterIndex > 0 && entityFilterIndex <= entityNames.Length ? entityNames[entityFilterIndex - 1] : null;
        foreach (BuffEditRow row in allRows)
        {
            if (type >= 0 && row.data.buff_type != type) continue;
            if (rarity >= 0 && row.data.rarity != rarity) continue;
            if (!string.IsNullOrEmpty(entity) && row.data.class_entity != entity) continue;
            if (onlyDirty && !row.IsDirty) continue;
            if (onlyIssues && GetValidation(row).Count == 0) continue;
            if (!string.IsNullOrEmpty(query) && GetSearchText(row).IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
            filteredRows.Add(row);
        }
    }

    /// <summary>
    /// 构建列表搜索文本，包含结构化参数的显示名。
    /// </summary>
    private static string GetSearchText(BuffEditRow row)
    {
        return string.Join("\n", row.data.id.ToString(), GetRowName(row), row.descriptionCn, row.data.remark,
            row.data.class_entity, BuffEditorSchema.GetEntityLabel(row.data.class_entity), row.data.class_entity_data);
    }

    /// <summary>
    /// 绘制左栏筛选、操作按钮和虚拟化结果列表。
    /// </summary>
    private void DrawListPanel()
    {
        RefreshFilter();
        EditorGUILayout.BeginVertical(GUILayout.Width(listWidth), GUILayout.ExpandHeight(true));
        EditorGUILayout.LabelField($"BUFF 列表  {filteredRows.Count} / {allRows.Count}", EditorStyles.boldLabel);
        string newSearch = EditorGUILayout.TextField(searchText, EditorStyles.toolbarSearchField);
        if (newSearch != searchText) searchText = newSearch;

        EditorGUILayout.BeginHorizontal();
        typeFilterIndex = EditorGUILayout.Popup(typeFilterIndex, TypeFilterValues.Select(value => value < 0 ? "全部类型" : BuffEditorSchema.GetBuffTypeName(value)).ToArray());
        rarityFilterIndex = EditorGUILayout.Popup(rarityFilterIndex, RarityFilterValues.Select(value => value < 0 ? "全部稀有度" : BuffEditorSchema.GetRarityName(value)).ToArray());
        EditorGUILayout.EndHorizontal();

        string[] entityLabels = new[] { "全部实体" }.Concat(entityNames.Select(BuffEditorSchema.GetEntityLabel)).ToArray();
        entityFilterIndex = EditorGUILayout.Popup(entityFilterIndex, entityLabels);
        EditorGUILayout.BeginHorizontal();
        onlyDirty = GUILayout.Toggle(onlyDirty, "仅未保存", EditorStyles.miniButton);
        onlyIssues = GUILayout.Toggle(onlyIssues, "仅有问题", EditorStyles.miniButton);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("新建", GUILayout.Height(24f))) CreateNewRow(false);
        using (new EditorGUI.DisabledScope(currentRow == null))
        {
            if (GUILayout.Button("复制", GUILayout.Height(24f))) CreateNewRow(true);
            if (GUILayout.Button("删除", GUILayout.Height(24f))) DeleteCurrentRow();
        }
        EditorGUILayout.EndHorizontal();

        int count = filteredRows.Count;
        float viewHeight = Mathf.Max(100f, position.height - 240f);
        int first = Mathf.Clamp(Mathf.FloorToInt(listScroll.y / ListRowHeight) - 1, 0, Mathf.Max(0, count - 1));
        int last = Mathf.Clamp(first + Mathf.CeilToInt(viewHeight / ListRowHeight) + 2, first, count);
        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        GUILayout.Space(first * ListRowHeight);
        for (int i = first; i < last; i++) DrawListItem(filteredRows[i]);
        GUILayout.Space(Mathf.Max(0, count - last) * ListRowHeight);
        EditorGUILayout.EndScrollView();
        if (count == 0) EditorGUILayout.LabelField("没有符合条件的 BUFF。", hintTextStyle);

        using (new EditorGUI.DisabledScope(currentRow == null || !currentRow.IsDirty))
        {
            if (GUILayout.Button("还原当前项", GUILayout.Height(23f))) RestoreCurrentRow();
        }
        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 绘制一条带未保存、新建和错误标记的列表项。
    /// </summary>
    private void DrawListItem(BuffEditRow row)
    {
        bool selected = row == currentRow;
        Color previous = GUI.backgroundColor;
        if (selected) GUI.backgroundColor = new Color(0.28f, 0.55f, 0.90f);
        else if (row.IsDirty) GUI.backgroundColor = new Color(0.80f, 0.68f, 0.30f);

        string flags = (row.isNew ? "[新] " : string.Empty) + (row.IsDirty ? "● " : string.Empty);
        if (GetValidation(row).Any(message => message.isError)) flags += "! ";
        string level = row.data.buff_level > 0 ? $"  Lv.{row.data.buff_level}" : string.Empty;
        string nameText = flags + GetRowName(row);
        string descriptionText = GetListDescription(row);
        string metaText = $"{row.data.id}{level} · {BuffEditorSchema.GetBuffTypeName(row.data.buff_type)}";
        string tooltip = $"{GetRowName(row)}\n{descriptionText}\n{row.data.remark}";

        //背景与三行文字分开绘制，名称、效果和 ID 都有独立区域。
        Rect rowRect = GUILayoutUtility.GetRect(GUIContent.none, listItemStyle, GUILayout.Height(ListRowHeight - 3f));
        bool clicked = GUI.Button(rowRect, new GUIContent(string.Empty, tooltip), listItemStyle);
        Color previousContent = GUI.contentColor;
        if (selected) GUI.contentColor = Color.white;
        GUI.Label(new Rect(rowRect.x + 8f, rowRect.y + 2f, rowRect.width - 16f, 18f), new GUIContent(nameText, tooltip), listItemNameStyle);
        GUI.Label(new Rect(rowRect.x + 8f, rowRect.y + 22f, rowRect.width - 16f, 18f), new GUIContent(descriptionText, tooltip), listItemDescriptionStyle);
        GUI.Label(new Rect(rowRect.x + 8f, rowRect.y + 43f, rowRect.width - 16f, 16f), new GUIContent(metaText, tooltip), listItemMetaStyle);
        GUI.contentColor = previousContent;
        if (clicked && !selected) SelectRow(row);
        GUI.backgroundColor = previous;
    }

    /// <summary>
    /// 生成列表用的一行效果摘要，随机词条显示上下限，缺少描述时回退备注。
    /// </summary>
    private string GetListDescription(BuffEditRow row)
    {
        string template = string.IsNullOrWhiteSpace(row.descriptionCn) ? row.data.remark : row.descriptionCn;
        if (string.IsNullOrWhiteSpace(template)) return "暂无效果描述";
        string description = BuildPreviewText(template, row.data, row.data.trigger_value, row.data.trigger_value_rate, true);
        description = string.Join(" ", description.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        return string.IsNullOrWhiteSpace(description) ? "暂无效果描述" : description;
    }

    #endregion

    #region 新建、复制、删除与还原

    /// <summary>
    /// 新建空白配置或复制当前配置，文本 ID 使用新 BUFF ID。
    /// </summary>
    private void CreateNewRow(bool cloneCurrent)
    {
        BuffInfoBean source = cloneCurrent ? currentRow?.data : null;
        int type = source?.buff_type ?? currentRow?.data.buff_type ?? 1;
        long newId = SuggestNewId(type, cloneCurrent ? source.id + 1 : 0);
        var data = new BuffInfoBean
        {
            buff_type = type,
            rarity = source?.rarity ?? (type == 11 ? 2 : type == 12 ? 3 : type == 13 ? 4 : 1),
            class_entity = nameof(BuffEntityAttribute),
            class_entity_data = "ATK",
            stack_mode = (int)BuffStackMode.Refresh,
        };
        if (source != null) CopyBuffFields(source, data);
        data.id = newId;
        data.name = newId;
        data.content = newId;
        var row = new BuffEditRow
        {
            data = data,
            original = DeepCopy(data),
            nameCn = cloneCurrent ? currentRow.nameCn : "新 BUFF",
            descriptionCn = cloneCurrent ? currentRow.descriptionCn : string.Empty,
            isNew = true,
            languageCloneSourceId = cloneCurrent ? (currentRow.data.content > 0 ? currentRow.data.content : currentRow.data.name) : null,
        };
        row.originalNameCn = row.nameCn;
        row.originalDescriptionCn = row.descriptionCn;
        row.originalSnapshot = CreateSnapshot(row);
        allRows.Add(row);
        SelectRow(row);
        RefreshFilter();
        statusMessage = $"已创建内存草稿 [{newId}]，点击「保存全部」后才会写入 Excel。";
    }

    /// <summary>
    /// 建议同类型中未占用的 ID；复制时从当前 ID 之后寻找空位。
    /// </summary>
    private long SuggestNewId(int type, long preferred)
    {
        var used = new HashSet<long>(allRows.Select(row => row.data.id).Concat(deletedRows.Select(row => row.data.id)));
        long candidate = preferred > 0 ? preferred : allRows.Where(row => row.data.buff_type == type).Select(row => row.data.id).DefaultIfEmpty(0).Max() + 1;
        if (candidate <= 0) candidate = 1;
        while (used.Contains(candidate) && candidate < long.MaxValue) candidate++;
        return candidate;
    }

    /// <summary>
    /// 暂存删除当前项；正式引用存在时直接阻止。
    /// </summary>
    private void DeleteCurrentRow()
    {
        if (currentRow == null) return;
        BuffEditRow row = currentRow;
        if (!row.isNew)
        {
            List<string> references = GetDeleteReferences(row.data.id);
            if (references.Count > 0)
            {
                EditorUtility.DisplayDialog("无法删除被引用的 BUFF", $"[{row.data.id}] {GetRowName(row)} 仍被以下配置引用：\n\n{string.Join("\n", references.Take(20))}", "确定");
                return;
            }
        }
        if (!EditorUtility.DisplayDialog(row.isNew ? "删除草稿" : "删除 BUFF",
            $"确定{(row.isNew ? "删除这个未保存草稿" : "在下次保存时删除此 BUFF")}吗？\n\n[{row.data.id}] {GetRowName(row)}", "删除", "取消"))
            return;

        int index = allRows.IndexOf(row);
        allRows.Remove(row);
        validationCaches.Remove(row);
        if (!row.isNew) deletedRows.Add(row);
        SelectRow(allRows.Count == 0 ? null : allRows[Mathf.Clamp(index, 0, allRows.Count - 1)]);
        RefreshFilter();
        statusMessage = row.isNew ? "已丢弃未保存草稿。" : $"已暂存删除 [{row.data.id}]，保存后生效。";
    }

    /// <summary>
    /// 将当前项恢复到加载或创建时的状态。
    /// </summary>
    private void RestoreCurrentRow()
    {
        if (currentRow == null) return;
        if (!EditorUtility.DisplayDialog("还原当前项", "当前项的未保存修改将被还原，确定继续吗？", "还原", "取消")) return;
        CopyBuffFields(currentRow.original, currentRow.data);
        currentRow.nameCn = currentRow.originalNameCn;
        currentRow.descriptionCn = currentRow.originalDescriptionCn;
        SelectRow(currentRow);
        statusMessage = "当前项已还原。";
    }

    #endregion
}
