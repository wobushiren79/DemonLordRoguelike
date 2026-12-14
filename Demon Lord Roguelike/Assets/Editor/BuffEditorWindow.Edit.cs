using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// BUFF 快速编辑工具的结构化字段编辑区。
/// </summary>
public partial class BuffEditorWindow
{
    #region 编辑区入口

    /// <summary>
    /// 绘制当前 BUFF 的全部配置分组。
    /// </summary>
    private void DrawEditPanel()
    {
        BuffEditRow row = currentRow;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(row.isNew ? "新建 BUFF 草稿" : $"编辑：{GetRowName(row)}", sectionTitleStyle);
        if (row.IsDirty) EditorGUILayout.LabelField("● 未保存", warningTextStyle, GUILayout.Width(80f));
        EditorGUILayout.EndHorizontal();
        DrawClipboardButtons();

        DrawSectionTitle("基础与文本");
        DrawBasicFields(row);
        DrawSectionTitle("效果实体与实例数据");
        DrawEntityFields(row);
        DrawSectionTitle("数值、触发与堆叠");
        DrawTriggerFields(row);
        DrawSectionTitle("前置条件");
        DrawPreconditions(row);
        DrawSectionTitle("高级 / 原始字段");
        DrawAdvancedFields(row);
    }

    /// <summary>
    /// 绘制不携带身份和文本引用的参数复制入口。
    /// </summary>
    private void DrawClipboardButtons()
    {
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("复制当前参数", GUILayout.Height(23f)))
        {
            parameterClipboard = DeepCopy(currentRow.data);
            statusMessage = $"已复制 [{currentRow.data.id}] 的参数。";
        }
        using (new EditorGUI.DisabledScope(parameterClipboard == null))
        {
            if (GUILayout.Button("粘贴到当前项", GUILayout.Height(23f))) PasteParameters();
        }
        EditorGUILayout.LabelField("保留 ID、名称、描述和备注", hintTextStyle);
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// 粘贴效果、分类、目标和数值参数，不覆盖当前条目的身份与文本。
    /// </summary>
    private void PasteParameters()
    {
        if (parameterClipboard == null || currentRow == null) return;
        long id = currentRow.data.id;
        long name = currentRow.data.name;
        long content = currentRow.data.content;
        string remark = currentRow.data.remark;
        CopyBuffFields(parameterClipboard, currentRow.data);
        currentRow.data.id = id;
        currentRow.data.name = name;
        currentRow.data.content = content;
        currentRow.data.remark = remark;
        SelectRow(currentRow);
        statusMessage = "参数已粘贴，当前 ID、文本和备注保持不变。";
    }

    #endregion

    #region 基础与文本字段

    /// <summary>
    /// 绘制主键、中文文本、分类、目标和备注。
    /// </summary>
    private void DrawBasicFields(BuffEditRow row)
    {
        using (new EditorGUI.DisabledScope(!row.isNew))
        {
            long oldId = row.data.id;
            long newId = DrawLongField("BUFF ID", oldId, row, "id", "已有配置的主键不可修改；新草稿可修改。");
            if (row.isNew && newId != oldId)
            {
                if (row.data.name == oldId) row.data.name = newId;
                if (row.data.content == oldId) row.data.content = newId;
                row.data.id = newId;
            }
        }
        if (row.isNew) EditorGUILayout.LabelField("保存时会再次检查 ID 冲突，并按 ID 顺序插入 Excel。", hintTextStyle);

        row.nameCn = DrawStringField("中文名称", row.nameCn, row, null);
        DrawLanguageReferenceHint(row, row.data.name, true);
        EditorGUILayout.LabelField("中文描述（支持占位符）");
        row.descriptionCn = EditorGUILayout.TextArea(row.descriptionCn ?? string.Empty, GUILayout.MinHeight(58f));
        DrawLanguageReferenceHint(row, row.data.content, false);
        DrawPlaceholderInserter(row);

        int[] typeValues = { 1, 2, 3, 11, 12, 13, 0 };
        int oldType = row.data.buff_type;
        row.data.buff_type = DrawIntPopup("BUFF 类型", oldType, typeValues, BuffEditorSchema.GetBuffTypeName, row, "buff_type");
        if (oldType != row.data.buff_type)
        {
            if (row.data.buff_type == 11) row.data.rarity = 2;
            else if (row.data.buff_type == 12) row.data.rarity = 3;
            else if (row.data.buff_type == 13) row.data.rarity = 4;
        }
        int[] rarityValues = { 0, 1, 2, 3, 4, 5, 6 };
        row.data.rarity = DrawIntPopup("显示稀有度", row.data.rarity, rarityValues, BuffEditorSchema.GetRarityName, row, "rarity");
        int[] targetValues = { 0, 1, 2, 99 };
        row.data.trigger_creature_type = DrawIntPopup("作用目标", row.data.trigger_creature_type, targetValues, BuffEditorSchema.GetTargetName, row, "trigger_creature_type");
        row.data.icon_res = DrawStringField("图标 icon_res", row.data.icon_res, row, "icon_res", "支持“图标名,图集类型”；默认从 UI 图集预览。");
        row.data.remark = DrawStringField("配置备注", row.data.remark, row, "remark");
    }

    /// <summary>
    /// 显示文本 ID 及共用影响范围。
    /// </summary>
    private void DrawLanguageReferenceHint(BuffEditRow row, long languageId, bool isName)
    {
        int references = allRows.Count(item => isName ? item.data.name == languageId : item.data.content == languageId);
        string suffix = references > 1 ? $"；被 {references} 条 BUFF 共用，修改会影响整组" : string.Empty;
        EditorGUILayout.LabelField($"文本 ID：{languageId}{suffix}", hintTextStyle);
    }

    /// <summary>
    /// 提供描述模板占位符插入。
    /// </summary>
    private void DrawPlaceholderInserter(BuffEditRow row)
    {
        string[] tokens = { "{Value}", "{Percentage}", "{PercentageSecondary}", "{TriggerChance}", "{Time_S}", "{KillNum}",
            "{UnderAttackDamage}", "{AttackDamage}", "{HPRateLess}", "{RegainHPReceived}", "{RegainHPCast}", "{OnFieldTime}", "{ValueRange}", "{ForwardRange}" };
        placeholderIndex = Mathf.Clamp(placeholderIndex, 0, tokens.Length - 1);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("插入占位符", GUILayout.Width(72f));
        placeholderIndex = EditorGUILayout.Popup(placeholderIndex, tokens);
        if (GUILayout.Button("插入", GUILayout.Width(48f)))
            row.descriptionCn = (row.descriptionCn ?? string.Empty) + tokens[placeholderIndex];
        EditorGUILayout.EndHorizontal();
    }

    #endregion

    #region 实体与实例数据

    /// <summary>
    /// 绘制实体类、事件及按 schema 变化的实例数据控件。
    /// </summary>
    private void DrawEntityFields(BuffEditRow row)
    {
        List<string> names = entityNames.ToList();
        if (!string.IsNullOrEmpty(row.data.class_entity) && !names.Contains(row.data.class_entity)) names.Add(row.data.class_entity);
        string[] labels = names.Select(BuffEditorSchema.GetEntityLabel).ToArray();
        int index = Mathf.Max(0, names.IndexOf(row.data.class_entity));
        int newIndex = EditorGUILayout.Popup(new GUIContent("实体类", "来自 Assembly-CSharp 中所有非抽象 BuffBaseEntity 子类。"), index, labels);
        if (newIndex != index) ChangeEntityClass(row, names[newIndex]);

        BuffEditorSchema schema = BuffEditorSchema.Get(row.data.class_entity);
        EditorGUILayout.HelpBox(schema.description, MessageType.None);
        DrawEventField(row);
        DrawDataFields(row, schema);
    }

    /// <summary>
    /// 切换实体并应用不会保留旧格式的新实例数据默认值。
    /// </summary>
    private void ChangeEntityClass(BuffEditRow row, string className)
    {
        BuffEditorSchema oldSchema = BuffEditorSchema.Get(row.data.class_entity);
        BuffEditorSchema schema = BuffEditorSchema.Get(className);
        row.data.class_entity = className;
        if (oldSchema.dataKind != schema.dataKind || schema.dataKind == BuffDataKind.None)
            row.data.class_entity_data = GetDefaultData(schema.dataKind);
        if (!schema.requiresEvent && string.IsNullOrEmpty(schema.defaultEvent))
            row.data.class_entity_events = string.Empty;
        else if (!string.IsNullOrEmpty(schema.defaultEvent))
            row.data.class_entity_events = schema.defaultEvent;
    }

    /// <summary>
    /// 取得切换实体时使用的最小可编辑实例数据。
    /// </summary>
    private static string GetDefaultData(BuffDataKind kind)
    {
        switch (kind)
        {
            case BuffDataKind.Attribute: return "ATK";
            case BuffDataKind.AttributeMulti: return "ATK:1|HP:-1";
            case BuffDataKind.CountAttack: return "1,0";
            case BuffDataKind.CountAttackWindow: return "1,0,0.5";
            case BuffDataKind.CountAttackBounces: return "1,0,0";
            case BuffDataKind.CountAttackSpin: return "1,0,1";
            case BuffDataKind.ShieldTransfer: return "0,0.6,1";
            case BuffDataKind.IntRange: return "1,1";
            case BuffDataKind.NpcCreature: return "0:0";
            case BuffDataKind.Integer: return "1";
            case BuffDataKind.Float: return "1";
            default: return string.Empty;
        }
    }

    /// <summary>
    /// 绘制只接受 BuffEventDispatcher 已注册值的事件下拉，同时保留未知旧值。
    /// </summary>
    private void DrawEventField(BuffEditRow row)
    {
        var values = new List<string> { string.Empty };
        values.AddRange(registeredEvents);
        if (!string.IsNullOrEmpty(row.data.class_entity_events) && !values.Contains(row.data.class_entity_events))
            values.Add(row.data.class_entity_events);
        string[] labels = values.Select(value => string.IsNullOrEmpty(value) ? "无事件（常驻/时间/自身驱动）" : value).ToArray();
        int index = Mathf.Max(0, values.IndexOf(row.data.class_entity_events ?? string.Empty));
        int newIndex = EditorGUILayout.Popup(new GUIContent("监听事件", "只订阅一个事件；可选值直接来自 BuffEventDispatcher.dicBindings。"), index, labels);
        if (newIndex != index) row.data.class_entity_events = values[newIndex];
    }

    /// <summary>
    /// 按实体格式绘制实例数据，非法原值在未被编辑时保持不变。
    /// </summary>
    private void DrawDataFields(BuffEditRow row, BuffEditorSchema schema)
    {
        switch (schema.dataKind)
        {
            case BuffDataKind.None:
                EditorGUILayout.LabelField("该实体不需要 class_entity_data。", hintTextStyle);
                break;
            case BuffDataKind.Raw:
                row.data.class_entity_data = DrawStringField(schema.dataLabel, row.data.class_entity_data, row, "class_entity_data");
                break;
            case BuffDataKind.Attribute:
                DrawSingleAttribute(row);
                break;
            case BuffDataKind.AttributeMulti:
                DrawMultiAttributes(row);
                break;
            case BuffDataKind.AttackMode:
                string attack = DrawReferenceText(schema.dataLabel, row.data.class_entity_data, attackModeLabels, schema.allowZeroAttackId, out bool attackChanged);
                if (attackChanged) row.data.class_entity_data = attack;
                break;
            case BuffDataKind.CountAttack:
                DrawCountAttack(row, schema, 2);
                break;
            case BuffDataKind.CountAttackWindow:
                DrawCountAttack(row, schema, 3);
                break;
            case BuffDataKind.CountAttackBounces:
                DrawCountAttack(row, schema, 4);
                break;
            case BuffDataKind.CountAttackSpin:
                DrawCountAttack(row, schema, 5);
                break;
            case BuffDataKind.ShieldTransfer:
                DrawShieldTransfer(row);
                break;
            case BuffDataKind.IntRange:
                DrawIntRange(row);
                break;
            case BuffDataKind.NpcCreature:
                DrawNpcCreature(row);
                break;
            case BuffDataKind.Integer:
                DrawSingleIntegerData(row, schema.dataLabel);
                break;
            case BuffDataKind.Float:
                DrawSingleFloatData(row, schema.dataLabel);
                break;
        }
    }

    /// <summary>
    /// 绘制单属性枚举。
    /// </summary>
    private void DrawSingleAttribute(BuffEditRow row)
    {
        Enum.TryParse(row.data.class_entity_data, out CreatureAttributeTypeEnum attribute);
        CreatureAttributeTypeEnum result = DrawAttributePopup("目标属性", attribute);
        if (result != attribute) row.data.class_entity_data = result.ToString();
    }

    /// <summary>
    /// 绘制可增删的多属性倍率列表。
    /// </summary>
    private void DrawMultiAttributes(BuffEditRow row)
    {
        if (!BuffEditorSchema.TryParseAttributePairs(row.data.class_entity_data, out List<BuffAttributeMultiModifierStruct> pairs, out string error))
        {
            EditorGUILayout.LabelField(error, errorTextStyle);
            row.data.class_entity_data = EditorGUILayout.TextField("修复原始多属性串", row.data.class_entity_data ?? string.Empty);
            return;
        }
        bool changed = false;
        int removeIndex = -1;
        for (int i = 0; i < pairs.Count; i++)
        {
            BuffAttributeMultiModifierStruct pair = pairs[i];
            EditorGUILayout.BeginHorizontal();
            CreatureAttributeTypeEnum attribute = DrawAttributePopup($"属性 {i + 1}", pair.attributeType);
            float multiplier = EditorGUILayout.FloatField("倍率", pair.rateMultiplier);
            if (GUILayout.Button("移除", GUILayout.Width(46f))) removeIndex = i;
            EditorGUILayout.EndHorizontal();
            if (attribute != pair.attributeType || !Mathf.Approximately(multiplier, pair.rateMultiplier))
            {
                pair.attributeType = attribute;
                pair.rateMultiplier = multiplier;
                pairs[i] = pair;
                changed = true;
            }
        }
        if (removeIndex >= 0)
        {
            pairs.RemoveAt(removeIndex);
            changed = true;
        }
        if (GUILayout.Button("添加属性", GUILayout.Width(90f)))
        {
            pairs.Add(new BuffAttributeMultiModifierStruct { attributeType = CreatureAttributeTypeEnum.HP, rateMultiplier = -1f });
            changed = true;
        }
        if (changed) row.data.class_entity_data = BuffEditorSchema.SerializeAttributePairs(pairs);
    }

    /// <summary>
    /// 绘制「数量,攻击模块」及其可选第三参数。
    /// </summary>
    private void DrawCountAttack(BuffEditRow row, BuffEditorSchema schema, int variant)
    {
        List<string> parts = BuffEditorSchema.SplitCsv(row.data.class_entity_data);
        string value = row.data.class_entity_data;
        int count = DrawParsedInt(schema.dataLabel, parts.ElementAtOrDefault(0), out bool countChanged);
        if (countChanged) value = BuffEditorSchema.SetCsvPart(value, 0, count.ToString(CultureInfo.InvariantCulture), 2);
        string attack = DrawReferenceText("攻击模块 ID", parts.ElementAtOrDefault(1), attackModeLabels, false, out bool attackChanged);
        if (attackChanged) value = BuffEditorSchema.SetCsvPart(value, 1, attack, 2);
        if (variant == 3)
        {
            float window = DrawParsedFloat("随机释放窗口（秒）", parts.ElementAtOrDefault(2), out bool changed);
            if (changed) value = BuffEditorSchema.SetCsvPart(value, 2, BuffEditorSchema.FormatFloat(window), 3);
        }
        else if (variant == 4)
        {
            int bounces = DrawParsedInt("弹跳次数", parts.ElementAtOrDefault(2), out bool changed);
            if (changed) value = BuffEditorSchema.SetCsvPart(value, 2, bounces.ToString(CultureInfo.InvariantCulture), 3);
        }
        else if (variant == 5)
        {
            float spin = DrawParsedFloat("旋转速度（弧度/秒）", parts.ElementAtOrDefault(2), out bool changed);
            if (changed) value = BuffEditorSchema.SetCsvPart(value, 2, BuffEditorSchema.FormatFloat(spin), 3);
        }
        row.data.class_entity_data = value;
    }

    /// <summary>
    /// 绘制护盾特效、半径和转移比例。
    /// </summary>
    private void DrawShieldTransfer(BuffEditRow row)
    {
        List<string> parts = BuffEditorSchema.SplitCsv(row.data.class_entity_data);
        string value = row.data.class_entity_data;
        string effect = DrawReferenceText("泡泡特效 ID", parts.ElementAtOrDefault(0), effectLabels, false, out bool effectChanged);
        if (effectChanged) value = BuffEditorSchema.SetCsvPart(value, 0, effect, 2);
        float radius = DrawParsedFloat("基础半径", parts.ElementAtOrDefault(1), out bool radiusChanged);
        if (radiusChanged) value = BuffEditorSchema.SetCsvPart(value, 1, BuffEditorSchema.FormatFloat(radius), 2);
        BuffEditorSchema.TryParseFloat(parts.ElementAtOrDefault(2), out float transfer);
        if (parts.Count < 3 || string.IsNullOrWhiteSpace(parts[2])) transfer = 1f;
        float newTransfer = EditorGUILayout.FloatField("伤害转移比例（0~1）", transfer);
        if (!Mathf.Approximately(newTransfer, transfer)) value = BuffEditorSchema.SetCsvPart(value, 2, BuffEditorSchema.FormatFloat(newTransfer), 3);
        row.data.class_entity_data = value;
    }

    /// <summary>
    /// 绘制死亡税等整数闭区间参数。
    /// </summary>
    private void DrawIntRange(BuffEditRow row)
    {
        List<string> parts = BuffEditorSchema.SplitCsv(row.data.class_entity_data);
        string value = row.data.class_entity_data;
        int min = DrawParsedInt("最小值", parts.ElementAtOrDefault(0), out bool minChanged);
        if (minChanged) value = BuffEditorSchema.SetCsvPart(value, 0, min.ToString(CultureInfo.InvariantCulture), 2);
        int max = DrawParsedInt("最大值", parts.ElementAtOrDefault(1), out bool maxChanged);
        if (maxChanged) value = BuffEditorSchema.SetCsvPart(value, 1, max.ToString(CultureInfo.InvariantCulture), 2);
        row.data.class_entity_data = value;
    }

    /// <summary>
    /// 绘制召唤 NPC 模板与防守职业的配对。
    /// </summary>
    private void DrawNpcCreature(BuffEditRow row)
    {
        string[] pair = (row.data.class_entity_data ?? string.Empty).Split(':');
        string npc = DrawReferenceText("NPC 模板 ID", pair.ElementAtOrDefault(0), npcLabels, false, out bool npcChanged);
        string creature = DrawReferenceText("防守职业 ID", pair.ElementAtOrDefault(1), creatureLabels, false, out bool creatureChanged);
        if (npcChanged || creatureChanged)
            row.data.class_entity_data = $"{(npcChanged ? npc : pair.ElementAtOrDefault(0))}:{(creatureChanged ? creature : pair.ElementAtOrDefault(1))}";
    }

    /// <summary>
    /// 绘制单个整数实例参数。
    /// </summary>
    private void DrawSingleIntegerData(BuffEditRow row, string label)
    {
        int result = DrawParsedInt(label, row.data.class_entity_data, out bool changed);
        if (changed) row.data.class_entity_data = result.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 绘制单个浮点实例参数。
    /// </summary>
    private void DrawSingleFloatData(BuffEditRow row, string label)
    {
        float result = DrawParsedFloat(label, row.data.class_entity_data, out bool changed);
        if (changed) row.data.class_entity_data = BuffEditorSchema.FormatFloat(result);
    }

    #endregion

    #region 数值、触发与堆叠

    /// <summary>
    /// 绘制值域、概率、时间、堆叠、变色和特效。
    /// </summary>
    private void DrawTriggerFields(BuffEditRow row)
    {
        BuffEditorSchema schema = BuffEditorSchema.Get(row.data.class_entity);
        bool randomBuff = IsRarityBuff(row.data);
        if (!schema.useValue && !schema.useRate)
            EditorGUILayout.LabelField("该实体主要使用实例数据、概率或固定机制，无通用数值参数。", hintTextStyle);
        if (schema.useValue)
            DrawNumberParameter(row, schema.valueLabel, schema.valueKind, true, randomBuff);
        if (schema.useRate)
            DrawNumberParameter(row, schema.rateLabel, schema.rateKind, false, randomBuff);

        bool certain = row.data.trigger_chance <= 0f || row.data.trigger_chance >= 1f;
        bool newCertain = EditorGUILayout.Toggle(new GUIContent("必定触发", "运行时 trigger_chance=0 或 1 都按必定触发。"), certain);
        if (newCertain != certain)
            row.data.trigger_chance = newCertain ? 0f : 0.5f;
        if (!newCertain)
        {
            float chancePercent = EditorGUILayout.Slider("触发概率", Mathf.Clamp01(row.data.trigger_chance) * 100f, 0.01f, 99.99f);
            row.data.trigger_chance = chancePercent / 100f;
        }

        if (schema.timing == BuffTimingKind.Duration || schema.timing == BuffTimingKind.Periodic)
        {
            string timeLabel = schema.timing == BuffTimingKind.Periodic ? "触发间隔（秒）" : "持续时间 / 到期时间（秒）";
            row.data.trigger_time = DrawFloatField(timeLabel, row.data.trigger_time, row, "trigger_time");
            row.data.trigger_num = DrawIntField("触发 / 到期次数（0=无限）", row.data.trigger_num, row, "trigger_num");
        }
        else if (schema.timing == BuffTimingKind.Conditional)
        {
            EditorGUILayout.LabelField("该实体由条件/事件驱动；时间与次数原值可在下方高级区查看。", hintTextStyle);
        }

        int[] stackValues = { 0, 1, 2, 3, 4 };
        row.data.stack_mode = DrawIntPopup("堆叠策略", row.data.stack_mode, stackValues, BuffEditorSchema.GetStackName, row, "stack_mode");
        using (new EditorGUI.DisabledScope(row.data.stack_mode != (int)BuffStackMode.Stack))
            row.data.stack_max = DrawIntField("最大层数（0=不限）", row.data.stack_max, row, "stack_max");

        bool hasColor = !string.IsNullOrWhiteSpace(row.data.color_body);
        bool newHasColor = EditorGUILayout.Toggle("启用身体变色", hasColor);
        if (newHasColor != hasColor) row.data.color_body = newHasColor ? "#FFFFFF" : string.Empty;
        if (newHasColor)
        {
            string html = row.data.color_body.StartsWith("#") ? row.data.color_body : "#" + row.data.color_body;
            ColorUtility.TryParseHtmlString(html, out Color color);
            EditorGUI.BeginChangeCheck();
            Color newColor = EditorGUILayout.ColorField("身体颜色", color);
            if (EditorGUI.EndChangeCheck())
            {
                string newHtml = "#" + (newColor.a < 0.999f ? ColorUtility.ToHtmlStringRGBA(newColor) : ColorUtility.ToHtmlStringRGB(newColor));
                row.data.color_body = newHtml;
            }
        }
        long effect = DrawReferenceId("触发特效 ID", row.data.trigger_effect, effectLabels, true);
        if (effect != row.data.trigger_effect) row.data.trigger_effect = effect;
    }

    /// <summary>
    /// 绘制固定值或稀有度随机上下限，min/max 始终保留运行时字段方向。
    /// </summary>
    private void DrawNumberParameter(BuffEditRow row, string label, BuffNumberKind kind, bool isValue, bool randomBuff)
    {
        float min = isValue ? row.data.trigger_value_min : row.data.trigger_value_rate_min;
        float max = isValue ? row.data.trigger_value : row.data.trigger_value_rate;
        if (randomBuff)
        {
            EditorGUILayout.LabelField(label + "（随机整数区间）", EditorStyles.miniBoldLabel);
            float newMin = DrawNumberField("下限", min, kind);
            float newMax = DrawNumberField("上限", max, kind);
            if (GUILayout.Button("上下限设为同值（固定）", GUILayout.Width(170f))) newMin = newMax;
            SetNumberValue(row, isValue, true, newMin);
            SetNumberValue(row, isValue, false, newMax);
            EditorGUILayout.LabelField(GetRandomRangeHint(min, max, kind), hintTextStyle);
        }
        else
        {
            float newMax = DrawNumberField(label, max, kind);
            SetNumberValue(row, isValue, false, newMax);
        }
    }

    /// <summary>
    /// 显示随机抽取的离散粒度。
    /// </summary>
    private static string GetRandomRangeHint(float min, float max, BuffNumberKind kind)
    {
        if (kind == BuffNumberKind.Percent)
            return $"实际按整数百分点抽取：{Mathf.RoundToInt(min * 100f)}% ~ {Mathf.RoundToInt(max * 100f)}%，不会出现小数百分点。";
        return $"实际按整数闭区间抽取：{Mathf.RoundToInt(min)} ~ {Mathf.RoundToInt(max)}。";
    }

    /// <summary>
    /// 将显示单位换算回配置值并写入对应字段。
    /// </summary>
    private static void SetNumberValue(BuffEditRow row, bool isValue, bool isMin, float value)
    {
        if (isValue)
        {
            if (isMin) row.data.trigger_value_min = value;
            else row.data.trigger_value = value;
        }
        else
        {
            if (isMin) row.data.trigger_value_rate_min = value;
            else row.data.trigger_value_rate = value;
        }
    }

    /// <summary>
    /// 按中文单位绘制数值，百分比输入 20 会存为 0.2。
    /// </summary>
    private static float DrawNumberField(string label, float value, BuffNumberKind kind)
    {
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(165f));
        float result = value;
        EditorGUI.BeginChangeCheck();
        switch (kind)
        {
            case BuffNumberKind.Integer:
                result = EditorGUILayout.IntField(Mathf.RoundToInt(value));
                break;
            case BuffNumberKind.Percent:
                result = EditorGUILayout.FloatField(value * 100f) / 100f;
                EditorGUILayout.LabelField("%", GUILayout.Width(20f));
                break;
            case BuffNumberKind.PercentagePoints:
                result = EditorGUILayout.FloatField(value);
                EditorGUILayout.LabelField("百分点", GUILayout.Width(45f));
                break;
            case BuffNumberKind.Seconds:
                result = EditorGUILayout.FloatField(value);
                EditorGUILayout.LabelField("秒", GUILayout.Width(20f));
                break;
            case BuffNumberKind.Multiplier:
                result = EditorGUILayout.FloatField(value);
                EditorGUILayout.LabelField("倍", GUILayout.Width(20f));
                break;
            default:
                result = EditorGUILayout.FloatField(value);
                break;
        }
        EditorGUILayout.EndHorizontal();
        return EditorGUI.EndChangeCheck() ? result : value;
    }

    /// <summary>
    /// 绘制前置条件多行编辑器，并保持运行时序列化格式。
    /// </summary>
    private void DrawPreconditions(BuffEditRow row)
    {
        if (!BuffEditorSchema.TryParsePreconditions(row.data.pre_info, out List<BuffPreconditionEdit> conditions, out string error))
        {
            EditorGUILayout.LabelField(error, errorTextStyle);
            row.data.pre_info = EditorGUILayout.TextField("修复原始前置串", row.data.pre_info ?? string.Empty);
            return;
        }
        bool changed = false;
        int removeIndex = -1;
        long[] ids = preconditions.Select(condition => condition.id).ToArray();
        for (int i = 0; i < conditions.Count; i++)
        {
            BuffPreconditionEdit condition = conditions[i];
            List<long> choices = ids.ToList();
            if (!choices.Contains(condition.id)) choices.Add(condition.id);
            string[] labels = choices.Select(id => preconditionMap.TryGetValue(id, out BuffPreInfoBean info)
                ? $"[{id}] {info.remark}" : $"[{id}] 未知条件").ToArray();
            EditorGUILayout.BeginHorizontal();
            int selected = Mathf.Max(0, choices.IndexOf(condition.id));
            int newSelected = EditorGUILayout.Popup(selected, labels);
            long newId = choices[newSelected];
            float newValue = DrawPreconditionValue(newId, condition.value);
            if (GUILayout.Button("移除", GUILayout.Width(46f))) removeIndex = i;
            EditorGUILayout.EndHorizontal();
            if (newId != condition.id || !Mathf.Approximately(newValue, condition.value))
            {
                condition.id = newId;
                condition.value = newValue;
                conditions[i] = condition;
                changed = true;
            }
        }
        if (removeIndex >= 0)
        {
            conditions.RemoveAt(removeIndex);
            changed = true;
        }
        if (GUILayout.Button("添加前置条件", GUILayout.Width(110f)))
        {
            long id = ids.FirstOrDefault();
            conditions.Add(new BuffPreconditionEdit { id = id, value = GetDefaultPreconditionValue(id) });
            changed = true;
        }
        if (conditions.Count == 0) EditorGUILayout.LabelField("无前置条件。", hintTextStyle);
        if (changed) row.data.pre_info = BuffEditorSchema.SerializePreconditions(conditions);
    }

    /// <summary>
    /// 按前置实体类型绘制百分比、秒或普通数值。
    /// </summary>
    private float DrawPreconditionValue(long id, float value)
    {
        string className = preconditionMap.TryGetValue(id, out BuffPreInfoBean info) ? info.class_entity : string.Empty;
        if (className == nameof(BuffPreEntityForHPRateLess))
        {
            float percent = EditorGUILayout.FloatField("低于（%）", value * 100f);
            return percent / 100f;
        }
        if (className == nameof(BuffPreEntityForOnFieldTime))
            return EditorGUILayout.FloatField("在场秒数", value);
        return EditorGUILayout.FloatField("阈值", value);
    }

    /// <summary>
    /// 取得新前置条件的合理默认阈值。
    /// </summary>
    private float GetDefaultPreconditionValue(long id)
    {
        if (preconditionMap.TryGetValue(id, out BuffPreInfoBean info) && info.class_entity == nameof(BuffPreEntityForHPRateLess)) return 0.5f;
        return 1f;
    }

    #endregion

    #region 高级字段与通用控件

    /// <summary>
    /// 绘制旧版父链、原始实例串和非随机配置的最小值字段。
    /// </summary>
    private void DrawAdvancedFields(BuffEditRow row)
    {
        showRawFields = EditorGUILayout.Foldout(showRawFields, "展开原始字段与旧版等级链", true);
        if (!showRawFields) return;
        EditorGUILayout.HelpBox("buff_parent_id / buff_level 是 BuffInfo 的旧版等级链字段；现行深渊馈赠升级链请编辑 AbyssalBlessingInfo.parent_id / level。", MessageType.None);
        row.data.buff_parent_id = DrawLongField("旧版父 BUFF ID", row.data.buff_parent_id, row, "buff_parent_id");
        row.data.buff_level = DrawIntField("旧版 BUFF 等级", row.data.buff_level, row, "buff_level");
        row.data.class_entity_data = DrawStringField("原始 class_entity_data", row.data.class_entity_data, row, "class_entity_data");
        if (!IsRarityBuff(row.data))
        {
            EditorGUILayout.LabelField("以下最小值仅稀有度词条随机生成时使用；当前类型保留原值。", hintTextStyle);
            row.data.trigger_value_min = DrawFloatField("trigger_value_min", row.data.trigger_value_min, row, "trigger_value_min");
            row.data.trigger_value_rate_min = DrawFloatField("trigger_value_rate_min", row.data.trigger_value_rate_min, row, "trigger_value_rate_min");
        }
        if (BuffEditorSchema.Get(row.data.class_entity).timing == BuffTimingKind.Conditional || BuffEditorSchema.Get(row.data.class_entity).timing == BuffTimingKind.None)
        {
            row.data.trigger_num = DrawIntField("原始 trigger_num", row.data.trigger_num, row, "trigger_num");
            row.data.trigger_time = DrawFloatField("原始 trigger_time", row.data.trigger_time, row, "trigger_time");
        }
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.LongField("名称文本 ID", row.data.name);
            EditorGUILayout.LongField("描述文本 ID", row.data.content);
        }
    }

    /// <summary>
    /// 判断是否为使用随机区间生成的稀有度 BUFF。
    /// </summary>
    private static bool IsRarityBuff(BuffInfoBean info)
    {
        return info.buff_type == 11 || info.buff_type == 12 || info.buff_type == 13;
    }

    /// <summary>
    /// 判断字段是否与原始副本不同。
    /// </summary>
    private static bool IsFieldModified(BuffEditRow row, string fieldName)
    {
        if (string.IsNullOrEmpty(fieldName) || row?.original == null) return false;
        FieldInfo field = typeof(BuffInfoBean).GetField(fieldName);
        return field != null && !Equals(field.GetValue(row.data), field.GetValue(row.original));
    }

    /// <summary>
    /// 绘制带修改色标记的字符串字段。
    /// </summary>
    private static string DrawStringField(string label, string value, BuffEditRow row, string fieldName, string tooltip = null)
    {
        Color previous = GUI.backgroundColor;
        if (IsFieldModified(row, fieldName)) GUI.backgroundColor = new Color(1f, 0.90f, 0.48f);
        string result = EditorGUILayout.TextField(new GUIContent(label, tooltip), value ?? string.Empty);
        GUI.backgroundColor = previous;
        return result;
    }

    /// <summary>
    /// 绘制带修改色标记的 long 字段。
    /// </summary>
    private static long DrawLongField(string label, long value, BuffEditRow row, string fieldName, string tooltip = null)
    {
        Color previous = GUI.backgroundColor;
        if (IsFieldModified(row, fieldName)) GUI.backgroundColor = new Color(1f, 0.90f, 0.48f);
        long result = EditorGUILayout.LongField(new GUIContent(label, tooltip), value);
        GUI.backgroundColor = previous;
        return result;
    }

    /// <summary>
    /// 绘制带修改色标记的 int 字段。
    /// </summary>
    private static int DrawIntField(string label, int value, BuffEditRow row, string fieldName)
    {
        Color previous = GUI.backgroundColor;
        if (IsFieldModified(row, fieldName)) GUI.backgroundColor = new Color(1f, 0.90f, 0.48f);
        int result = EditorGUILayout.IntField(label, value);
        GUI.backgroundColor = previous;
        return result;
    }

    /// <summary>
    /// 绘制带修改色标记的 float 字段。
    /// </summary>
    private static float DrawFloatField(string label, float value, BuffEditRow row, string fieldName)
    {
        Color previous = GUI.backgroundColor;
        if (IsFieldModified(row, fieldName)) GUI.backgroundColor = new Color(1f, 0.90f, 0.48f);
        float result = EditorGUILayout.FloatField(label, value);
        GUI.backgroundColor = previous;
        return result;
    }

    /// <summary>
    /// 绘制中文 int 下拉，未知原值作为额外项保留。
    /// </summary>
    private static int DrawIntPopup(string label, int value, int[] values, Func<int, string> labelSelector, BuffEditRow row, string fieldName)
    {
        var choices = values.ToList();
        if (!choices.Contains(value)) choices.Add(value);
        int index = choices.IndexOf(value);
        Color previous = GUI.backgroundColor;
        if (IsFieldModified(row, fieldName)) GUI.backgroundColor = new Color(1f, 0.90f, 0.48f);
        int result = EditorGUILayout.Popup(label, index, choices.Select(labelSelector).ToArray());
        GUI.backgroundColor = previous;
        return choices[Mathf.Clamp(result, 0, choices.Count - 1)];
    }

    /// <summary>
    /// 绘制中文属性下拉。
    /// </summary>
    private static CreatureAttributeTypeEnum DrawAttributePopup(string label, CreatureAttributeTypeEnum value)
    {
        var values = BuffEditorSchema.AttributeValues.ToList();
        if (!values.Contains(value)) values.Add(value);
        int index = Mathf.Max(0, values.IndexOf(value));
        string[] labels = values.Select(BuffEditorSchema.GetAttributeName).ToArray();
        int selected = EditorGUILayout.Popup(label, index, labels);
        return values[Mathf.Clamp(selected, 0, values.Count - 1)];
    }

    /// <summary>
    /// 绘制引用 ID 的手输框与候选下拉。
    /// </summary>
    private static long DrawReferenceId(string label, long value, Dictionary<long, string> labels, bool allowZero)
    {
        var ids = labels.Keys.OrderBy(id => id).ToList();
        var options = new List<string> { "选择…" };
        var optionIds = new List<long> { -1 };
        if (allowZero)
        {
            options.Add("0 = 无 / 默认");
            optionIds.Add(0);
        }
        foreach (long id in ids)
        {
            options.Add($"[{id}] {labels[id]}");
            optionIds.Add(id);
        }
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(label, GUILayout.Width(165f));
        long result = EditorGUILayout.LongField(value, GUILayout.Width(105f));
        int selected = EditorGUILayout.Popup(0, options.ToArray());
        if (selected > 0) result = optionIds[selected];
        EditorGUILayout.EndHorizontal();
        return result;
    }

    /// <summary>
    /// 解析并绘制字符串引用，非法原值只有用户实际修改时才被替换。
    /// </summary>
    private static string DrawReferenceText(string label, string text, Dictionary<long, string> labels, bool allowZero, out bool changed)
    {
        BuffEditorSchema.TryParseLong(text, out long value);
        EditorGUI.BeginChangeCheck();
        long result = DrawReferenceId(label, value, labels, allowZero);
        changed = EditorGUI.EndChangeCheck();
        return changed ? result.ToString(CultureInfo.InvariantCulture) : text ?? string.Empty;
    }

    /// <summary>
    /// 解析并绘制整数字符串，非法原值不会被自动覆盖。
    /// </summary>
    private static int DrawParsedInt(string label, string text, out bool changed)
    {
        BuffEditorSchema.TryParseInt(text, out int value);
        EditorGUI.BeginChangeCheck();
        int result = EditorGUILayout.IntField(label, value);
        changed = EditorGUI.EndChangeCheck();
        return result;
    }

    /// <summary>
    /// 解析并绘制浮点字符串，非法原值不会被自动覆盖。
    /// </summary>
    private static float DrawParsedFloat(string label, string text, out bool changed)
    {
        BuffEditorSchema.TryParseFloat(text, out float value);
        EditorGUI.BeginChangeCheck();
        float result = EditorGUILayout.FloatField(label, value);
        changed = EditorGUI.EndChangeCheck();
        return result;
    }

    #endregion
}
