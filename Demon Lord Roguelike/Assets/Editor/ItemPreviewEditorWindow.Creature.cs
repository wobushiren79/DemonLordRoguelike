using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 道具预览窗口的具体生物选择、装备资格、七槽搭配与编辑器安全生物装配。
/// </summary>
public partial class ItemPreviewEditorWindow
{
    #region 搭配状态
    /// <summary>具体预览生物下拉缓存，随 BuildCreatureList 重建。</summary>
    private string[] creatureLabels = new string[0];
    /// <summary>当前搭配，Key 为真实装备槽，Value 为道具 ID；同槽天然只有一件。</summary>
    private Dictionary<ItemTypeEnum, long> selectedItemIds;
    /// <summary>固定槽位顺序，用于详情、复制和持久化。</summary>
    private static readonly ItemTypeEnum[] EquipSlots =
    {
        ItemTypeEnum.Hat,
        ItemTypeEnum.Clothes,
        ItemTypeEnum.Pants,
        ItemTypeEnum.Shoe,
        ItemTypeEnum.NoseRing,
        ItemTypeEnum.FingerRing,
        ItemTypeEnum.Weapon
    };
    #endregion

    #region 生物数据与名称
    /// <summary>构建具体预览生物列表；无物种模型配置的生物不进入候选。</summary>
    private void BuildCreatureList()
    {
        allCreatures.Clear();
        CreatureInfoBean[] creatures = CreatureInfoCfg.GetAllArrayData();
        if (creatures == null)
            return;
        foreach (CreatureInfoBean creature in creatures)
        {
            if (creature == null || creature.id <= 0 || creature.model_id <= 0)
                continue;
            if (CreatureModelCfg.GetItemData(creature.model_id) == null)
                continue;
            allCreatures.Add(creature);
        }
        allCreatures.Sort((left, right) => left.id.CompareTo(right.id));
        creatureLabels = new string[allCreatures.Count];
        for (int i = 0; i < allCreatures.Count; i++)
        {
            CreatureInfoBean creature = allCreatures[i];
            creatureLabels[i] = $"{GetCreatureName(creature)} | ID:{creature.id} | {GetModelName(creature.model_id)} | {GetCreatureTypeName(creature.creature_type)}";
        }
    }

    /// <summary>获取生物中文名，依次回退到备注和 ID。</summary>
    /// <param name="creature">生物配置。</param>
    /// <returns>编辑器安全的生物显示名。</returns>
    private string GetCreatureName(CreatureInfoBean creature)
    {
        if (creature == null)
            return "无效生物";
        if (creatureNameMap.TryGetValue(creature.name, out string name) && !string.IsNullOrEmpty(name))
            return name;
        if (!string.IsNullOrEmpty(creature.remark))
            return creature.remark;
        return $"生物 {creature.id}";
    }

    /// <summary>获取生物来源类型的简短中文标记。</summary>
    /// <param name="creatureType">creature_type 配置值。</param>
    /// <returns>类型标记。</returns>
    private string GetCreatureTypeName(int creatureType)
    {
        switch (creatureType)
        {
            case 0: return "创建";
            case 1: return "抽卡";
            case 2: return "敌人";
            case 9: return "测试";
            default: return $"类型{creatureType}";
        }
    }

    /// <summary>获取当前具体预览生物。</summary>
    /// <returns>当前生物配置；无有效选中时返回 null。</returns>
    private CreatureInfoBean GetSelectedCreature()
    {
        return allCreatures.Find(item => item.id == selectedCreatureId);
    }
    #endregion

    #region 状态恢复
    /// <summary>校验恢复后的详情、预览生物和搭配，剔除失效或不再兼容的 ID。</summary>
    private void ValidateStateAfterReload()
    {
        if (!itemRowsById.ContainsKey(selectedItemId))
            selectedItemId = allItems.Count > 0 ? allItems[0].Item.id : 0;

        List<string> invalidItems = new List<string>();
        foreach (ItemTypeEnum slot in EquipSlots)
        {
            if (!selectedItemIds.TryGetValue(slot, out long itemId))
                continue;
            if (itemRowsById.TryGetValue(itemId, out ItemPreviewRow row) && row.Item.GetItemType() == slot)
                continue;
            invalidItems.Add($"{GetItemTypeName((int)slot)}:{itemId}");
            selectedItemIds.Remove(slot);
        }

        if (GetSelectedCreature() == null)
        {
            CreatureInfoBean compatible = null;
            foreach (ItemTypeEnum slot in EquipSlots)
            {
                if (!selectedItemIds.TryGetValue(slot, out long itemId) || !itemRowsById.TryGetValue(itemId, out ItemPreviewRow row))
                    continue;
                compatible = FindCompatibleCreature(row.Item);
                if (compatible != null)
                    break;
            }
            selectedCreatureId = compatible != null ? compatible.id : (allCreatures.Count > 0 ? allCreatures[0].id : 0);
        }
        List<string> incompatible = PruneIncompatibleItems();
        List<string> removed = new List<string>();
        if (invalidItems.Count > 0)
            removed.Add("失效道具 " + string.Join("、", invalidItems));
        if (incompatible.Count > 0)
            removed.Add("不兼容道具 " + string.Join("、", incompatible));
        if (removed.Count > 0)
            SetStatus("恢复搭配时已移除：" + string.Join("；", removed), MessageType.Warning);
        SavePreferences();
    }

    /// <summary>把七槽搭配序列化为“槽位数值:道具ID;...”字符串。</summary>
    /// <returns>可存入 EditorPrefs 的搭配文本。</returns>
    private string SerializeSelectedItems()
    {
        List<string> values = new List<string>();
        foreach (ItemTypeEnum slot in EquipSlots)
        {
            if (selectedItemIds.TryGetValue(slot, out long itemId))
                values.Add($"{(int)slot}:{itemId}");
        }
        return string.Join(";", values);
    }

    /// <summary>从 EditorPrefs 文本恢复七槽搭配，实际配置有效性在重载后统一校验。</summary>
    /// <param name="value">持久化搭配文本。</param>
    private void DeserializeSelectedItems(string value)
    {
        selectedItemIds.Clear();
        if (string.IsNullOrEmpty(value))
            return;
        string[] entries = value.Split(';');
        foreach (string entry in entries)
        {
            string[] pair = entry.Split(':');
            if (pair.Length != 2 || !int.TryParse(pair[0], out int slotValue) || !long.TryParse(pair[1], out long itemId))
                continue;
            ItemTypeEnum slot = (ItemTypeEnum)slotValue;
            if (Array.IndexOf(EquipSlots, slot) >= 0 && itemId > 0)
                selectedItemIds[slot] = itemId;
        }
    }
    #endregion

    #region 装备选择与生物匹配
    /// <summary>处理道具行点击：非装备只看详情，装备则穿上、替换或卸下。</summary>
    /// <param name="row">被点击的道具行。</param>
    private void HandleItemRowClick(ItemPreviewRow row)
    {
        if (row == null)
            return;
        selectedItemId = row.Item.id;
        if (!row.Item.IsEquipType())
        {
            SetStatus($"正在查看 {row.Name}（{row.Item.id}）；该类型不参与装备外观预览。", MessageType.Info);
            SavePreferences();
            return;
        }
        ToggleEquip(row);
    }

    /// <summary>切换装备选中状态；加入前校验并自动匹配可装备的具体生物。</summary>
    /// <param name="row">目标装备行。</param>
    private void ToggleEquip(ItemPreviewRow row)
    {
        ItemsInfoBean item = row.Item;
        ItemTypeEnum slot = item.GetItemType();
        if (Array.IndexOf(EquipSlots, slot) < 0)
        {
            SetStatus($"道具 {item.id} 的装备槽位未受支持：{(int)slot}", MessageType.Error);
            return;
        }

        if (selectedItemIds.TryGetValue(slot, out long oldItemId) && oldItemId == item.id)
        {
            selectedItemIds.Remove(slot);
            CompleteOutfitChange($"已卸下 {row.Name}（{item.id}）。", MessageType.Info);
            return;
        }
        if (!EnsureCompatibleCreature(item, out string switchWarning))
        {
            SavePreferences();
            RebuildFilteredItems();
            Repaint();
            return;
        }

        bool isReplace = selectedItemIds.ContainsKey(slot);
        selectedItemIds[slot] = item.id;
        string message = isReplace
            ? $"已将{GetItemTypeName((int)slot)}从 {GetItemName(oldItemId)}（{oldItemId}）替换为 {row.Name}（{item.id}）。"
            : $"已穿上 {row.Name}（{item.id}）。";
        if (!string.IsNullOrEmpty(switchWarning))
            message = switchWarning + "\n" + message;
        if (!row.HasAppearance)
            message += "\n该装备无有效 Spine 外观，仅加入搭配清单，不改变模型。";
        CompleteOutfitChange(message, row.HasAppearance ? MessageType.Info : MessageType.Warning);
    }

    /// <summary>确保当前生物可装备目标道具；必要时自动切换并清理不兼容旧搭配。</summary>
    /// <param name="item">目标装备。</param>
    /// <param name="switchWarning">自动切换与清理结果说明。</param>
    /// <returns>是否找到可装备目标。</returns>
    private bool EnsureCompatibleCreature(ItemsInfoBean item, out string switchWarning)
    {
        switchWarning = null;
        CreatureInfoBean current = GetSelectedCreature();
        if (current != null && item.CanEquipForCreature(current))
            return true;
        CreatureInfoBean target = FindCompatibleCreature(item);
        if (target == null)
        {
            SetStatus($"找不到可装备 {GetItemName(item.id)}（{item.id}）的生物，请检查物种、槽位和武器子类型配置。", MessageType.Error);
            return false;
        }

        selectedCreatureId = target.id;
        List<string> removed = PruneIncompatibleItems();
        switchWarning = $"预览生物已切换为 {GetCreatureName(target)}（{target.id}，{GetModelName(target.model_id)}）。";
        if (removed.Count > 0)
            switchWarning += "\n已移除不兼容搭配：" + string.Join("、", removed);
        return true;
    }

    /// <summary>寻找可装备目标道具的具体生物；专属装备限定同物种，通用装备优先当前物种。</summary>
    /// <param name="item">目标装备。</param>
    /// <returns>按 ID 稳定选中的生物；找不到返回 null。</returns>
    private CreatureInfoBean FindCompatibleCreature(ItemsInfoBean item)
    {
        if (item == null)
            return null;
        CreatureInfoBean current = GetSelectedCreature();
        if (current != null && item.CanEquipForCreature(current))
            return current;
        if (item.creature_model_id != 0)
        {
            foreach (CreatureInfoBean creature in allCreatures)
            {
                if (creature.model_id == item.creature_model_id && item.CanEquipForCreature(creature))
                    return creature;
            }
            return null;
        }
        if (current != null)
        {
            foreach (CreatureInfoBean creature in allCreatures)
            {
                if (creature.model_id == current.model_id && item.CanEquipForCreature(creature))
                    return creature;
            }
        }
        foreach (CreatureInfoBean creature in allCreatures)
        {
            if (item.CanEquipForCreature(creature))
                return creature;
        }
        return null;
    }

    /// <summary>手动切换具体预览生物，保留兼容搭配并提示被移除项。</summary>
    /// <param name="creatureId">目标生物 ID。</param>
    private void SelectCreature(long creatureId)
    {
        if (selectedCreatureId == creatureId)
            return;
        CreatureInfoBean target = allCreatures.Find(item => item.id == creatureId);
        if (target == null)
            return;
        selectedCreatureId = creatureId;
        List<string> removed = PruneIncompatibleItems();
        RefreshPreviewOutfit();
        RebuildFilteredItems();
        SavePreferences();
        string message = $"当前预览生物：{GetCreatureName(target)}（{target.id}，{GetModelName(target.model_id)}）。";
        MessageType messageType = MessageType.Info;
        if (removed.Count > 0)
        {
            message += "\n已移除不兼容搭配：" + string.Join("、", removed);
            messageType = MessageType.Warning;
        }
        SetStatus(message, messageType);
    }

    /// <summary>按当前具体生物的配置级资格剔除不兼容搭配。</summary>
    /// <returns>被移除道具的名称与 ID 列表。</returns>
    private List<string> PruneIncompatibleItems()
    {
        List<string> removed = new List<string>();
        CreatureInfoBean current = GetSelectedCreature();
        if (current == null)
            return removed;
        List<ItemTypeEnum> occupiedSlots = new List<ItemTypeEnum>(selectedItemIds.Keys);
        foreach (ItemTypeEnum slot in occupiedSlots)
        {
            long itemId = selectedItemIds[slot];
            if (itemRowsById.TryGetValue(itemId, out ItemPreviewRow row) && row.Item.CanEquipForCreature(current))
                continue;
            removed.Add($"{GetItemName(itemId)}（{itemId}）");
            selectedItemIds.Remove(slot);
        }
        return removed;
    }

    /// <summary>完成一次搭配变化，统一刷新 Spine、筛选、持久化与状态提示。</summary>
    /// <param name="message">状态文本。</param>
    /// <param name="messageType">状态级别。</param>
    private void CompleteOutfitChange(string message, MessageType messageType)
    {
        RefreshPreviewOutfit();
        RebuildFilteredItems();
        SavePreferences();
        SetStatus(message, messageType);
    }

    /// <summary>判断道具是否在当前七槽搭配中。</summary>
    /// <param name="itemId">道具 ID。</param>
    /// <returns>是否已选。</returns>
    private bool IsItemSelected(long itemId)
    {
        return selectedItemIds.ContainsValue(itemId);
    }
    #endregion

    #region 搭配操作与绘制
    /// <summary>卸下指定槽位并即时刷新预览。</summary>
    /// <param name="slot">目标槽位。</param>
    private void RemoveSelectedSlot(ItemTypeEnum slot)
    {
        if (!selectedItemIds.TryGetValue(slot, out long itemId))
            return;
        selectedItemIds.Remove(slot);
        CompleteOutfitChange($"已卸下{GetItemTypeName((int)slot)}：{GetItemName(itemId)}（{itemId}）。", MessageType.Info);
    }

    /// <summary>清空全部七槽搭配，保留当前生物与动作。</summary>
    private void ClearSelectedItems()
    {
        if (selectedItemIds.Count == 0)
            return;
        selectedItemIds.Clear();
        CompleteOutfitChange("已清空全部搭配，恢复当前生物的基础外观。", MessageType.Info);
    }

    /// <summary>按固定槽位顺序复制当前“Slot:ItemId”搭配文本。</summary>
    private void CopySelectedItems()
    {
        if (selectedItemIds.Count == 0)
            return;
        List<string> values = new List<string>();
        foreach (ItemTypeEnum slot in EquipSlots)
        {
            if (selectedItemIds.TryGetValue(slot, out long itemId))
                values.Add($"{slot}:{itemId}");
        }
        GUIUtility.systemCopyBuffer = string.Join(";", values);
        SetStatus("已复制当前搭配：" + GUIUtility.systemCopyBuffer, MessageType.Info);
    }

    /// <summary>绘制七槽搭配，分行显示名称与 ID，支持逐槽卸下、复制和清空。</summary>
    private void DrawSelectedItemsPanel()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField($"当前搭配（{selectedItemIds.Count}/7）", sectionStyle);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(selectedItemIds.Count == 0))
        {
            if (GUILayout.Button("复制搭配 ID"))
                CopySelectedItems();
            if (GUILayout.Button("全部清空"))
                ClearSelectedItems();
        }
        EditorGUILayout.EndHorizontal();

        foreach (ItemTypeEnum slot in EquipSlots)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField(GetItemTypeName((int)slot), GUILayout.Width(52));
            if (selectedItemIds.TryGetValue(slot, out long itemId) && itemRowsById.TryGetValue(itemId, out ItemPreviewRow row))
            {
                string warning = row.HasAppearance ? "" : "  [无外观]";
                EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));
                GUILayout.Label(new GUIContent($"{row.Name}{warning}", row.AppearanceIssue), EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField($"ID:{itemId}", EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();
                if (GUILayout.Button("卸下", GUILayout.Width(46)))
                    RemoveSelectedSlot(slot);
            }
            else
            {
                EditorGUILayout.LabelField("（空槽）", EditorStyles.miniLabel);
            }
            EditorGUILayout.EndHorizontal();
        }
    }
    #endregion

    #region 预览生物选择器与装配
    /// <summary>绘制具体生物下拉和物种/骨架资源信息。</summary>
    private void DrawPreviewCreatureSelector()
    {
        EditorGUILayout.LabelField("预览生物（含物种与装备限制）", sectionStyle);
        if (allCreatures.Count == 0)
        {
            EditorGUILayout.HelpBox("没有带有效物种模型配置的 CreatureInfo。", MessageType.Warning);
            return;
        }
        int index = allCreatures.FindIndex(item => item.id == selectedCreatureId);
        int newIndex = EditorGUILayout.Popup(Mathf.Max(0, index), creatureLabels);
        if (newIndex >= 0 && newIndex < allCreatures.Count && newIndex != index)
            SelectCreature(allCreatures[newIndex].id);

        CreatureInfoBean selected = GetSelectedCreature();
        if (selected == null)
            return;
        CreatureModelBean model = CreatureModelCfg.GetItemData(selected.model_id);
        EditorGUILayout.LabelField($"物种：{GetModelName(selected.model_id)} ({selected.model_id})", EditorStyles.miniLabel);
        EditorGUILayout.LabelField(new GUIContent($"骨架：{(model != null ? model.res_name : "未配置")}", model != null ? model.res_name : ""), EditorStyles.miniLabel);
    }

    /// <summary>构建不碰运行时单例的临时生物；无外观或不兼容项只留在 UI，不注入数据。</summary>
    /// <param name="creature">目标具体生物配置。</param>
    /// <returns>可调用 GetSkinData 的临时 CreatureBean。</returns>
    private CreatureBean BuildCreatureForEditor(CreatureInfoBean creature)
    {
        if (creature == null)
            return null;
        CreatureBean creatureData = new CreatureBean
        {
            creatureId = creature.id,
            creatureUUId = EditorPreviewUUId,
            creatureName = GetCreatureName(creature),
            transformItemId = 0,
            bodySizeScale = 1f
        };
        creature.GetBodySizeRange(out float minSize, out float maxSize);
        creatureData.bodySizeScale = (minSize + maxSize) * 0.5f;
        creatureData.AddSkinForBase();
        foreach (SpineSkinBean skinData in creatureData.dicSkinData.Values)
        {
            if (skinData != null)
                skinData.hasColor = false;
        }
        foreach (ItemTypeEnum slot in EquipSlots)
        {
            if (!selectedItemIds.TryGetValue(slot, out long itemId)
                || !itemRowsById.TryGetValue(itemId, out ItemPreviewRow row)
                || !row.HasAppearance
                || !row.Item.CanEquipForCreature(creature))
                continue;
            creatureData.ChangeEquip(slot, new ItemBean(itemId, 1));
        }
        return creatureData;
    }
    #endregion
}
