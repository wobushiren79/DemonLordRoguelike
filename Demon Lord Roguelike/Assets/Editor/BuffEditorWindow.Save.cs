using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using OfficeOpenXml;
using UnityEditor;
using UnityEngine;

/// <summary>
/// BUFF 快速编辑工具的校验、引用保护和 Excel/JSON 保存闭环。
/// </summary>
public partial class BuffEditorWindow
{
    #region 校验入口与缓存

    /// <summary>
    /// 获取当前编辑快照对应的校验结果，未变化时复用缓存。
    /// </summary>
    private List<BuffValidationMessage> GetValidation(BuffEditRow row)
    {
        string snapshot = CreateSnapshot(row);
        if (validationCaches.TryGetValue(row, out BuffValidationCache cache) && cache.snapshot == snapshot)
            return cache.messages;
        List<BuffValidationMessage> messages = ValidateRow(row);
        validationCaches[row] = new BuffValidationCache { snapshot = snapshot, messages = messages };
        return messages;
    }

    /// <summary>
    /// 校验全部行并给出可操作的摘要。
    /// </summary>
    private void ValidateAllAndReport()
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        foreach (BuffEditRow row in allRows)
        {
            foreach (BuffValidationMessage message in GetValidation(row))
            {
                string line = $"[{row.data.id}] {GetRowName(row)}：{message.text}";
                (message.isError ? errors : warnings).Add(line);
            }
        }
        foreach (BuffEditRow row in deletedRows)
            foreach (string reference in GetDeleteReferences(row.data.id)) errors.Add($"删除 [{row.data.id}]：{reference}");
        statusMessage = $"校验完成：{errors.Count} 个错误，{warnings.Count} 个警告。";
        string details = string.Join("\n", errors.Concat(warnings).Take(18));
        if (errors.Count + warnings.Count > 18) details += $"\n……另有 {errors.Count + warnings.Count - 18} 条，可使用「仅有问题」逐项查看。";
        if (errors.Count + warnings.Count == 0) details = "全部配置通过当前规则校验。";
        EditorUtility.DisplayDialog("BUFF 校验结果", $"错误 {errors.Count} · 警告 {warnings.Count}\n\n{details}", "确定");
    }

    /// <summary>
    /// 校验一条配置；确定失效的项为错误，设计约束和特殊机制为警告。
    /// </summary>
    private List<BuffValidationMessage> ValidateRow(BuffEditRow row)
    {
        var messages = new List<BuffValidationMessage>();
        Action<string> error = text => messages.Add(new BuffValidationMessage(text, true));
        Action<string> warning = text => messages.Add(new BuffValidationMessage(text, false));
        BuffInfoBean info = row.data;
        if (info.id <= 0) error("ID 必须大于 0。");
        if (allRows.Count(item => item.data.id == info.id) > 1) error("ID 与其他现有行或草稿重复。");
        if (info.name <= 0) error("名称文本 ID 必须大于 0。");
        if (info.content <= 0) error("描述文本 ID 必须大于 0。");
        if (string.IsNullOrWhiteSpace(row.nameCn)) warning("中文名称为空。");
        if (string.IsNullOrWhiteSpace(row.descriptionCn)) warning("中文描述为空。");
        if (!row.isNew && info.name > 0 && !languageRows.ContainsKey(info.name)) warning("名称文本 ID 在语言 Excel 中不存在，修改文本保存时会新建该行。");
        if (!row.isNew && info.content > 0 && !languageRows.ContainsKey(info.content)) warning("描述文本 ID 在语言 Excel 中不存在，修改文本保存时会新建该行。");

        Type type = BuffEditorSchema.GetEntityType(info.class_entity);
        if (type == null || !typeof(BuffBaseEntity).IsAssignableFrom(type) || type.IsAbstract)
            error($"实体类“{info.class_entity}”不存在、为抽象类或不继承 BuffBaseEntity。");
        BuffEditorSchema schema = BuffEditorSchema.Get(info.class_entity);
        ValidateEntityData(row, schema, error, warning);

        if (!string.IsNullOrEmpty(info.class_entity_events) && !registeredEvents.Contains(info.class_entity_events))
            error($"事件“{info.class_entity_events}”未注册到 BuffEventDispatcher。");
        if (schema.requiresEvent && string.IsNullOrEmpty(info.class_entity_events))
            error("该条件实体必须配置监听事件，否则不会由事件触发。");
        if (type == typeof(BuffEntityConditionalAttributeTime) && !string.IsNullOrEmpty(info.class_entity_events))
            warning("时间驱动条件属性通常应留空监听事件。");
        if (type == typeof(BuffEntityConditional) || type == typeof(BuffEntityConditionalDead) || type == typeof(BuffEntityPeriodic) || type == typeof(BuffEntityPecurrent))
            warning("当前直接使用没有具体效果的基类，请确认是否应选择其子类。");

        ValidatePreconditions(info, error);
        if (!float.IsFinite(info.trigger_value) || !float.IsFinite(info.trigger_value_min)
            || !float.IsFinite(info.trigger_value_rate) || !float.IsFinite(info.trigger_value_rate_min)
            || !float.IsFinite(info.trigger_chance) || !float.IsFinite(info.trigger_time))
            error("数值字段包含 NaN 或无限值。");
        if (info.trigger_chance < 0f || info.trigger_chance > 1f) error("触发概率必须在 0~1；0 或 1 都表示必定触发。");
        if (info.stack_mode < 0 || info.stack_mode > 4) error("堆叠策略必须是 0~4。");
        if (info.stack_max < 0) error("最大堆叠层数不能小于 0。");
        if (info.stack_mode == (int)BuffStackMode.Stack && info.stack_max == 0) warning("Stack 模式的最大层数为 0，表示不限制层数。");
        if (type == typeof(BuffEntityConditionalShieldTransfer) && info.stack_mode != (int)BuffStackMode.Ignore)
            error("伤害转移护盾必须使用 Ignore 堆叠，避免重复分摊伤害或计时错误。");
        if (info.trigger_effect != 0 && !effectLabels.ContainsKey(info.trigger_effect)) error($"触发特效 [{info.trigger_effect}] 在 EffectInfo 中不存在。");
        if (!string.IsNullOrWhiteSpace(info.color_body))
        {
            string html = info.color_body.StartsWith("#") ? info.color_body : "#" + info.color_body;
            if (!ColorUtility.TryParseHtmlString(html, out _)) error("身体颜色不是有效 HTML 颜色，例如 #FFD700。");
        }

        if (IsRarityBuff(info))
        {
            if (Mathf.RoundToInt(info.trigger_value_min) > Mathf.RoundToInt(info.trigger_value))
                error("触发值取整后的随机下限大于上限。");
            if (Mathf.RoundToInt(info.trigger_value_rate_min * 100f) > Mathf.RoundToInt(info.trigger_value_rate * 100f))
                error("百分比取整后的随机下限大于上限。");
        }
        int expectedRarity = info.buff_type == 11 ? 2 : info.buff_type == 12 ? 3 : info.buff_type == 13 ? 4 : -1;
        if (expectedRarity > 0 && info.rarity != expectedRarity) warning("稀有度 BUFF 的显示稀有度与类型档位不一致。");
        if (info.buff_type == 11 && type != null)
        {
            bool attributeOnly = typeof(BuffEntityAttribute).IsAssignableFrom(type) || typeof(BuffEntityAttributeAttackTime).IsAssignableFrom(type);
            if (!attributeOnly || typeof(BuffEntityConditionalAttribute).IsAssignableFrom(type))
                error("R 档只能使用常驻纯属性、多属性、动态率或攻击时间实体，不能带条件触发效果。");
            if (!string.IsNullOrWhiteSpace(info.pre_info)) error("R 档纯属性 BUFF 不应配置前置条件。");
        }
        if (info.buff_type == 12 && type != null && !typeof(BuffEntityConditional).IsAssignableFrom(type)
            && !typeof(BuffEntityPeriodic).IsAssignableFrom(type) && !typeof(BuffEntityPecurrent).IsAssignableFrom(type)
            && !typeof(BuffEntityBaseHPChange).IsAssignableFrom(type) && !typeof(BuffEntityBaseDRChange).IsAssignableFrom(type)
            && !typeof(BuffEntityConditionalAttribute).IsAssignableFrom(type))
            warning("SR 档通常应是条件或周期触发效果，请确认当前纯属性/特殊实体是否符合档位设计。");

        if (row.nameCn != row.originalNameCn && allRows.Count(item => item.data.name == info.name) > 1)
            warning($"名称文本 ID {info.name} 被多条 BUFF 共用，保存会同步修改整组名称。");
        if (row.descriptionCn != row.originalDescriptionCn && allRows.Count(item => item.data.content == info.content) > 1)
            warning($"描述文本 ID {info.content} 被多条 BUFF 共用，保存会同步修改整组描述。");
        string formatted = BuildPreviewText(row.descriptionCn, info, info.trigger_value, info.trigger_value_rate);
        string[] unresolved = PlaceholderRegex.Matches(formatted).Cast<System.Text.RegularExpressions.Match>().Select(match => match.Value).Distinct().ToArray();
        if (unresolved.Length > 0) warning("描述含未解析占位符：" + string.Join("、", unresolved));
        return messages;
    }

    #endregion

    #region 实例数据与前置校验

    /// <summary>
    /// 按 schema 校验实例数据格式和正式引用。
    /// </summary>
    private void ValidateEntityData(BuffEditRow row, BuffEditorSchema schema, Action<string> error, Action<string> warning)
    {
        string data = row.data.class_entity_data ?? string.Empty;
        List<string> parts = BuffEditorSchema.SplitCsv(data);
        switch (schema.dataKind)
        {
            case BuffDataKind.None:
                if (!string.IsNullOrWhiteSpace(data)) warning("该实体通常不使用 class_entity_data，当前原值仍会保留。");
                break;
            case BuffDataKind.Attribute:
                if (!Enum.TryParse(data, out CreatureAttributeTypeEnum attribute) || attribute == CreatureAttributeTypeEnum.None)
                    error("目标属性必须是有效的 CreatureAttributeTypeEnum，且不能为 None。");
                break;
            case BuffDataKind.AttributeMulti:
                if (!BuffEditorSchema.TryParseAttributePairs(data, out var pairs, out string pairError)) error(pairError);
                else if (pairs.Count == 0) error("多属性 BUFF 至少需要一个属性倍率项。");
                break;
            case BuffDataKind.AttackMode:
                ValidateAttackReference(data, schema.allowZeroAttackId, error);
                break;
            case BuffDataKind.CountAttack:
            case BuffDataKind.CountAttackWindow:
            case BuffDataKind.CountAttackBounces:
            case BuffDataKind.CountAttackSpin:
                if (parts.Count < 2 || !BuffEditorSchema.TryParseInt(parts[0], out int count) || count <= 0)
                    error("实例数据第 1 项必须是大于 0 的整数数量。");
                if (parts.Count < 2) error("实例数据缺少攻击模块 ID。");
                else ValidateAttackReference(parts[1], false, error);
                if (schema.dataKind != BuffDataKind.CountAttack)
                {
                    string third = parts.ElementAtOrDefault(2);
                    if (schema.dataKind == BuffDataKind.CountAttackBounces)
                    {
                        if (!BuffEditorSchema.TryParseInt(third, out int bounces) || bounces < 0) error("弹跳次数必须是大于等于 0 的整数。");
                    }
                    else if (!BuffEditorSchema.TryParseFloat(third, out float number) || number < 0f)
                        error(schema.dataKind == BuffDataKind.CountAttackWindow ? "释放窗口必须是大于等于 0 的秒数。" : "旋转速度必须是大于等于 0 的数字。");
                }
                break;
            case BuffDataKind.ShieldTransfer:
                if (parts.Count < 2) error("护盾格式应为“泡泡特效ID,基础半径[,伤害转移比例]”。");
                if (parts.Count > 0) ValidateEffectReference(parts[0], error);
                if (parts.Count < 2 || !BuffEditorSchema.TryParseFloat(parts[1], out float radius) || radius <= 0f) error("护盾基础半径必须大于 0。");
                if (parts.Count > 2 && (!BuffEditorSchema.TryParseFloat(parts[2], out float transfer) || transfer < 0f || transfer > 1f)) error("伤害转移比例必须在 0~1。");
                break;
            case BuffDataKind.IntRange:
                if (parts.Count != 2 || !BuffEditorSchema.TryParseInt(parts.ElementAtOrDefault(0), out int min)
                    || !BuffEditorSchema.TryParseInt(parts.ElementAtOrDefault(1), out int max) || min <= 0 || max < min)
                    error("价值范围应为两个整数，最小值大于 0 且最大值不小于最小值。");
                break;
            case BuffDataKind.NpcCreature:
                string[] pair = data.Split(':');
                if (pair.Length != 2 || !BuffEditorSchema.TryParseLong(pair[0], out long npcId) || !BuffEditorSchema.TryParseLong(pair[1], out long creatureId))
                    error("召唤格式应为“NPC模板ID:防守职业ID”。");
                else
                {
                    if (!npcLabels.ContainsKey(npcId)) error($"NPC 模板 [{npcId}] 不存在。");
                    if (!creatureLabels.ContainsKey(creatureId)) error($"防守职业 [{creatureId}] 不存在。");
                    else if (!creatureTypes.TryGetValue(creatureId, out int creatureType) || creatureType != (int)CreatureTypeEnum.GashaponMachine)
                        error("召唤职业必须是 CreatureTypeEnum.GashaponMachine 类型的防守职业。");
                }
                break;
            case BuffDataKind.Integer:
                if (!BuffEditorSchema.TryParseInt(data, out int integer) || integer <= 0) error("该实例参数必须是大于 0 的整数。");
                break;
            case BuffDataKind.Float:
                if (!BuffEditorSchema.TryParseFloat(data, out float floatValue) || floatValue <= 0f) error("该实例参数必须是大于 0 的数字。");
                break;
        }
    }

    /// <summary>
    /// 校验攻击模块引用。
    /// </summary>
    private void ValidateAttackReference(string text, bool allowZero, Action<string> error)
    {
        if (allowZero && string.IsNullOrWhiteSpace(text)) return;
        if (!BuffEditorSchema.TryParseLong(text, out long id) || id < 0 || (id == 0 && !allowZero))
            error("攻击模块 ID 必须是有效的非负整数，并按实体要求大于 0。");
        else if (id > 0 && !attackModeLabels.ContainsKey(id)) error($"攻击模块 [{id}] 在 AttackModeInfo 中不存在。");
    }

    /// <summary>
    /// 校验 EffectInfo 引用。
    /// </summary>
    private void ValidateEffectReference(string text, Action<string> error)
    {
        if (!BuffEditorSchema.TryParseLong(text, out long id) || id <= 0) error("特效 ID 必须大于 0。");
        else if (!effectLabels.ContainsKey(id)) error($"特效 [{id}] 在 EffectInfo 中不存在。");
    }

    /// <summary>
    /// 校验前置条件格式、引用和阈值范围。
    /// </summary>
    private void ValidatePreconditions(BuffInfoBean info, Action<string> error)
    {
        if (!BuffEditorSchema.TryParsePreconditions(info.pre_info, out List<BuffPreconditionEdit> conditions, out string parseError))
        {
            error(parseError);
            return;
        }
        foreach (BuffPreconditionEdit condition in conditions)
        {
            if (!preconditionMap.TryGetValue(condition.id, out BuffPreInfoBean preInfo)) error($"前置条件 [{condition.id}] 在 BuffPreInfo 中不存在。");
            if (condition.value < 0f) error($"前置条件 [{condition.id}] 的阈值不能为负数。");
            if (preInfo?.class_entity == nameof(BuffPreEntityForHPRateLess) && condition.value > 1f)
                error("血量比例前置条件应在 0~1，例如 50% 填 0.5。");
        }
    }

    #endregion

    #region 删除引用保护

    /// <summary>
    /// 扫描正式业务配置中的 BUFF 引用，返回供删除确认或阻断的文本。
    /// </summary>
    private List<string> GetDeleteReferences(long buffId)
    {
        var result = new List<string>();
        foreach (CreatureInfoBean creature in creatureReferenceRows)
            if (ParseSeparatedIds(creature.creature_buff, ',').Contains(buffId))
                result.Add($"生物职业 CreatureInfo [{creature.id}] {GetLabel(creatureLabels, creature.id)} 的 creature_buff");
        foreach (AttackModeInfoBean attack in attackReferenceRows)
        {
            if (ParseBuffChanceIds(attack.buff).Contains(buffId))
                result.Add($"攻击模块 AttackModeInfo [{attack.id}] {GetLabel(attackModeLabels, attack.id)} 的 buff");
            foreach (string entry in (attack.other_data ?? string.Empty).Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = entry.Split(':');
                if (pair.Length == 2 && pair[0].Trim() == "shield_buff" && BuffEditorSchema.TryParseLong(pair[1], out long referenced) && referenced == buffId)
                    result.Add($"攻击模块 AttackModeInfo [{attack.id}] {GetLabel(attackModeLabels, attack.id)} 的 shield_buff");
            }
        }
        foreach (AbyssalBlessingInfoBean blessing in blessingReferenceRows)
            if (ParseSeparatedIds(blessing.buff_ids, ',').Contains(buffId))
                result.Add($"深渊馈赠 AbyssalBlessingInfo [{blessing.id}] {blessing.remark} 的 buff_ids");
        foreach (BuffEditRow row in allRows)
            if (row.data.id != buffId && row.data.buff_parent_id == buffId)
                result.Add($"BUFF [{row.data.id}] {GetRowName(row)} 的旧版 buff_parent_id");
        return result.Distinct().ToList();
    }

    /// <summary>
    /// 解析逗号等单字符分隔的 ID 列表，非法项忽略但不会被删除操作修改。
    /// </summary>
    private static HashSet<long> ParseSeparatedIds(string text, char separator)
    {
        var result = new HashSet<long>();
        foreach (string item in (text ?? string.Empty).Split(new[] { separator }, StringSplitOptions.RemoveEmptyEntries))
            if (BuffEditorSchema.TryParseLong(item, out long id)) result.Add(id);
        return result;
    }

    /// <summary>
    /// 解析攻击 buff 的 id:概率&id:概率 格式。
    /// </summary>
    private static HashSet<long> ParseBuffChanceIds(string text)
    {
        var result = new HashSet<long>();
        foreach (string entry in (text ?? string.Empty).Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string idText = entry.Split(':')[0];
            if (BuffEditorSchema.TryParseLong(idText, out long id)) result.Add(id);
        }
        return result;
    }

    /// <summary>
    /// 获取引用表显示名。
    /// </summary>
    private static string GetLabel(Dictionary<long, string> labels, long id)
    {
        return labels.TryGetValue(id, out string label) ? label : string.Empty;
    }

    #endregion

    #region 保存入口与摘要

    /// <summary>
    /// 校验并保存全部新增、修改和删除，成功后同步并核验 JSON。
    /// </summary>
    private bool SaveAll()
    {
        if (!HasAnyChanges()) return true;
        List<BuffEditRow> dirtyRows = allRows.Where(row => row.IsDirty).ToList();
        List<BuffEditRow> removedRows = deletedRows.ToList();
        var errors = new List<string>();
        var warnings = new List<string>();
        foreach (BuffEditRow row in dirtyRows)
        {
            foreach (BuffValidationMessage message in GetValidation(row))
            {
                string line = $"[{row.data.id}] {GetRowName(row)}：{message.text}";
                (message.isError ? errors : warnings).Add(line);
            }
        }
        foreach (BuffEditRow row in removedRows)
            foreach (string reference in GetDeleteReferences(row.data.id)) errors.Add($"删除 [{row.data.id}] 被阻止：{reference}");
        if (errors.Count > 0)
        {
            EditorUtility.DisplayDialog("存在阻断错误", $"请先修复以下 {errors.Count} 个错误：\n\n{string.Join("\n", errors.Take(18))}", "确定");
            return false;
        }

        string summary = BuildSaveSummary(dirtyRows, removedRows);
        if (warnings.Count > 0) summary += $"\n\n警告（可继续）：\n{string.Join("\n", warnings.Take(10))}";
        if (!EditorUtility.DisplayDialog("保存 BUFF 配置", summary, "保存并同步 JSON", "取消")) return false;
        if (!CheckExcelWritable(BuffExcelPath) || !CheckExcelWritable(LanguageExcelPath)) return false;

        bool businessWritten = false;
        bool languageWritten = false;
        try
        {
            WriteBuffExcel(dirtyRows, removedRows);
            businessWritten = true;
            WriteLanguageExcel(dirtyRows, removedRows);
            languageWritten = true;
            ExcelUtil.ExcelToJsonItem(BuffExcelPath);
            ExcelUtil.ExcelToJsonItem(LanguageExcelPath);
            VerifyJson(dirtyRows, removedRows);
            ClearRuntimeCaches();
            long selectedId = currentRow?.data.id ?? 0;
            LoadAllData(selectedId);
            statusMessage = $"保存成功：修改/新增 {dirtyRows.Count} 条，删除 {removedRows.Count} 条；JSON 已回读核验。";
            EditorUtility.DisplayDialog("保存完成", statusMessage, "确定");
            return true;
        }
        catch (Exception exception)
        {
            string stage = !businessWritten ? "业务 Excel 写回未完成。" : !languageWritten ? "业务 Excel 已写入，语言 Excel 写回失败。" : "Excel 已写入，但 JSON 同步或回读校验失败。";
            statusMessage = stage + " 未保存编辑状态仍保留。";
            LogUtil.LogError($"BUFF 快速编辑保存失败：{exception}");
            EditorUtility.DisplayDialog("保存未完成", stage + "\n编辑状态仍保留，请检查 Console、文件占用或重新导出。\n\n" + exception.Message, "确定");
            return false;
        }
    }

    /// <summary>
    /// 生成用户确认用的新增、修改、删除明细。
    /// </summary>
    private string BuildSaveSummary(List<BuffEditRow> dirtyRows, List<BuffEditRow> removedRows)
    {
        var lines = new List<string> { "将写回 BUFF 业务表与语言表，并重新生成 JSON。", string.Empty };
        foreach (BuffEditRow row in dirtyRows)
        {
            if (row.isNew) lines.Add($"新增 [{row.data.id}] {GetRowName(row)}");
            else lines.Add($"修改 [{row.data.id}] {GetRowName(row)}：{string.Join("、", GetChangedFieldNames(row))}");
        }
        foreach (BuffEditRow row in removedRows) lines.Add($"删除 [{row.data.id}] {GetRowName(row)}");
        return string.Join("\n", lines);
    }

    /// <summary>
    /// 获取当前行已变化的字段中文名。
    /// </summary>
    private static List<string> GetChangedFieldNames(BuffEditRow row)
    {
        var result = new List<string>();
        foreach (FieldInfo field in BuffFields)
            if (!Equals(field.GetValue(row.data), field.GetValue(row.original))) result.Add(GetFieldLabel(field.Name));
        if (row.nameCn != row.originalNameCn) result.Add("中文名称");
        if (row.descriptionCn != row.originalDescriptionCn) result.Add("中文描述");
        return result;
    }

    /// <summary>
    /// 获取字段的简短中文标签。
    /// </summary>
    private static string GetFieldLabel(string field)
    {
        switch (field)
        {
            case "id": return "ID";
            case "icon_res": return "图标";
            case "buff_type": return "类型";
            case "rarity": return "稀有度";
            case "buff_parent_id": return "旧版父ID";
            case "buff_level": return "旧版等级";
            case "trigger_creature_type": return "作用目标";
            case "class_entity": return "实体类";
            case "class_entity_events": return "监听事件";
            case "class_entity_data": return "实例数据";
            case "color_body": return "身体颜色";
            case "pre_info": return "前置条件";
            case "trigger_value": return "触发值上限";
            case "trigger_value_min": return "触发值下限";
            case "trigger_value_rate": return "百分比上限";
            case "trigger_value_rate_min": return "百分比下限";
            case "trigger_chance": return "触发概率";
            case "trigger_num": return "触发次数";
            case "trigger_time": return "时间";
            case "stack_mode": return "堆叠策略";
            case "stack_max": return "最大层数";
            case "trigger_effect": return "触发特效";
            case "name": return "名称文本ID";
            case "content": return "描述文本ID";
            case "remark": return "备注";
            default: return field;
        }
    }

    /// <summary>
    /// 在写回前探测 Excel 占用，避免导出器静默跳过。
    /// </summary>
    private static bool CheckExcelWritable(string path)
    {
        try
        {
            using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            return true;
        }
        catch (Exception exception)
        {
            EditorUtility.DisplayDialog("Excel 文件不可写", $"请先关闭对应 Excel/WPS 文档再保存：\n{path}\n\n{exception.Message}", "确定");
            return false;
        }
    }

    #endregion

    #region 业务 Excel 写回

    /// <summary>
    /// 在一个 EPPlus 会话中删除、修改和按 ID 插入业务行。
    /// </summary>
    private static void WriteBuffExcel(List<BuffEditRow> dirtyRows, List<BuffEditRow> removedRows)
    {
        using (var package = new ExcelPackage(new FileInfo(BuffExcelPath)))
        {
            ExcelWorksheet sheet = package.Workbook.Worksheets[SheetName];
            if (sheet == null) throw new InvalidDataException($"业务表中找不到 {SheetName} 工作表。");
            DeleteRowsByIds(sheet, removedRows.Select(row => row.data.id));
            foreach (BuffEditRow row in dirtyRows)
            {
                int excelRow = FindRowById(sheet, row.data.id);
                if (row.isNew && excelRow > 0) throw new InvalidDataException($"新建 ID [{row.data.id}] 已存在于业务表，请刷新后重试。");
                if (!row.isNew && excelRow <= 0) throw new InvalidDataException($"业务表中找不到既有 ID [{row.data.id}]，请刷新后重试。");
                if (excelRow <= 0) excelRow = InsertRowSorted(sheet, row.data.id);
                IEnumerable<string> fields = row.isNew ? BuffFields.Select(field => field.Name) : GetChangedDataFields(row);
                foreach (string fieldName in fields) WriteBuffField(sheet, excelRow, fieldName, row.data);
            }
            package.Save();
        }
    }

    /// <summary>
    /// 获取既有行实际变化的业务字段。
    /// </summary>
    private static IEnumerable<string> GetChangedDataFields(BuffEditRow row)
    {
        foreach (FieldInfo field in BuffFields)
            if (!Equals(field.GetValue(row.data), field.GetValue(row.original))) yield return field.Name;
    }

    /// <summary>
    /// 按字段实际类型写单元格，保留数值列类型。
    /// </summary>
    private static void WriteBuffField(ExcelWorksheet sheet, int row, string fieldName, BuffInfoBean data)
    {
        int column = FindFieldColumn(sheet, fieldName);
        FieldInfo field = typeof(BuffInfoBean).GetField(fieldName);
        object value = field.GetValue(data);
        if (field.FieldType == typeof(string)) sheet.Cells[row, column].Value = value as string ?? string.Empty;
        else sheet.Cells[row, column].Value = value;
    }

    /// <summary>
    /// 查找剥离 [language] 等标记后的字段列。
    /// </summary>
    private static int FindFieldColumn(ExcelWorksheet sheet, string fieldName)
    {
        for (int column = 1; column <= sheet.Dimension.End.Column; column++)
            if (sheet.Cells[1, column].Text.Split('[')[0] == fieldName) return column;
        throw new InvalidDataException($"{sheet.Name} 缺少字段列 {fieldName}");
    }

    #endregion

    #region 语言 Excel 写回

    /// <summary>
    /// 在单会话中更新中文文本、复制新建语言行并清理无引用文本。
    /// </summary>
    private void WriteLanguageExcel(List<BuffEditRow> dirtyRows, List<BuffEditRow> removedRows)
    {
        using (var package = new ExcelPackage(new FileInfo(LanguageExcelPath)))
        {
            ExcelWorksheet sheet = package.Workbook.Worksheets[SheetName];
            if (sheet == null) throw new InvalidDataException($"语言表中找不到 {SheetName} 工作表。");
            var activeTextIds = new HashSet<long>(allRows.SelectMany(row => new[] { row.data.name, row.data.content }).Where(id => id > 0));
            var deleteTextIds = removedRows.SelectMany(row => new[] { row.data.name, row.data.content })
                .Where(id => id > 0 && !activeTextIds.Contains(id)).ToHashSet();
            DeleteRowsByIds(sheet, deleteTextIds);

            foreach (BuffEditRow row in dirtyRows)
            {
                bool nameChanged = row.isNew || row.nameCn != row.originalNameCn || row.data.name != row.original.name;
                bool descriptionChanged = row.isNew || row.descriptionCn != row.originalDescriptionCn || row.data.content != row.original.content;
                if (nameChanged) UpsertLanguageText(sheet, row.data.name, row.nameCn, false, row.languageCloneSourceId);
                if (descriptionChanged) UpsertLanguageText(sheet, row.data.content, row.descriptionCn, true, row.languageCloneSourceId);
            }
            package.Save();
        }
    }

    /// <summary>
    /// 更新或新建一条语言文本，克隆时保留模板的其他语言。
    /// </summary>
    private static void UpsertLanguageText(ExcelWorksheet sheet, long id, string text, bool description, long? cloneSourceId)
    {
        if (id <= 0) throw new InvalidDataException("语言文本 ID 必须大于 0。");
        int row = FindRowById(sheet, id);
        if (row <= 0)
        {
            row = InsertRowSorted(sheet, id);
            if (cloneSourceId.HasValue)
            {
                int sourceRow = FindRowById(sheet, cloneSourceId.Value);
                if (sourceRow > 0)
                {
                    for (int copyColumn = 1; copyColumn <= sheet.Dimension.End.Column; copyColumn++)
                    {
                        sheet.Cells[row, copyColumn].Value = sheet.Cells[sourceRow, copyColumn].Value;
                        sheet.Cells[row, copyColumn].StyleID = sheet.Cells[sourceRow, copyColumn].StyleID;
                    }
                }
            }
        }
        Dictionary<string, int> columns = BuildColumnMap(sheet);
        sheet.Cells[row, columns["id"]].Value = id;
        string field = description ? "content_1_cn" : "content_cn";
        if (!columns.TryGetValue(field, out int column)) throw new InvalidDataException($"语言表缺少 {field} 列。");
        sheet.Cells[row, column].Value = text ?? string.Empty;
        if (columns.TryGetValue("remark", out int remarkColumn) && string.IsNullOrWhiteSpace(sheet.Cells[row, remarkColumn].Text))
            sheet.Cells[row, remarkColumn].Value = "excel_buff_info";
    }

    #endregion

    #region Excel 行辅助

    /// <summary>
    /// 按 A 列 ID 定位数据行，未找到返回 -1。
    /// </summary>
    private static int FindRowById(ExcelWorksheet sheet, long id)
    {
        int rowCount = sheet.Dimension == null ? 3 : sheet.Dimension.End.Row;
        for (int row = 4; row <= rowCount; row++)
            if (long.TryParse(GetCellText(sheet.Cells[row, 1].Value), NumberStyles.Integer, CultureInfo.InvariantCulture, out long cellId) && cellId == id) return row;
        return -1;
    }

    /// <summary>
    /// 按 ID 集合降序删除，避免行号漂移。
    /// </summary>
    private static void DeleteRowsByIds(ExcelWorksheet sheet, IEnumerable<long> ids)
    {
        var rows = ids.Distinct().Select(id => FindRowById(sheet, id)).Where(row => row > 0).OrderByDescending(row => row).ToList();
        foreach (int row in rows) sheet.DeleteRow(row);
    }

    /// <summary>
    /// 将新 ID 插入升序位置，并继承相邻行样式。
    /// </summary>
    private static int InsertRowSorted(ExcelWorksheet sheet, long id)
    {
        int rowCount = sheet.Dimension == null ? 3 : sheet.Dimension.End.Row;
        int target = rowCount + 1;
        for (int row = 4; row <= rowCount; row++)
        {
            if (long.TryParse(GetCellText(sheet.Cells[row, 1].Value), NumberStyles.Integer, CultureInfo.InvariantCulture, out long cellId) && cellId > id)
            {
                target = row;
                break;
            }
        }
        int styleRow;
        if (target <= rowCount)
        {
            sheet.InsertRow(target, 1);
            //插入后原目标行下移；首行插入时样式源应取下一行，其余取上一行。
            styleRow = target > 4 ? target - 1 : target + 1;
        }
        else
        {
            styleRow = rowCount;
        }
        if (styleRow >= 3)
        {
            for (int column = 1; column <= sheet.Dimension.End.Column; column++)
                sheet.Cells[target, column].StyleID = sheet.Cells[styleRow, column].StyleID;
            sheet.Row(target).Height = sheet.Row(styleRow).Height;
        }
        return target;
    }

    #endregion

    #region JSON 核验与缓存

    /// <summary>
    /// 回读刚导出的 JSON，逐字段确认新增/修改/删除和中文文本已经生效。
    /// </summary>
    private static void VerifyJson(List<BuffEditRow> dirtyRows, List<BuffEditRow> removedRows)
    {
        string buffPath = GetJsonPath("BuffInfo");
        string languagePath = GetJsonPath("Language_BuffInfo_cn");
        if (!File.Exists(buffPath)) throw new FileNotFoundException("未生成 BuffInfo.txt", buffPath);
        if (!File.Exists(languagePath)) throw new FileNotFoundException("未生成 Language_BuffInfo_cn.txt", languagePath);
        BuffInfoBean[] buffRows = JsonConvert.DeserializeObject<BuffInfoBean[]>(File.ReadAllText(buffPath)) ?? throw new InvalidDataException("BuffInfo.txt 反序列化为空。");
        Dictionary<long, BuffInfoBean> buffMap = buffRows.ToDictionary(row => row.id, row => row);
        foreach (BuffEditRow removed in removedRows)
            if (buffMap.ContainsKey(removed.data.id)) throw new InvalidDataException($"BuffInfo.txt 仍包含已删除 ID {removed.data.id}。");
        foreach (BuffEditRow row in dirtyRows)
        {
            if (!buffMap.TryGetValue(row.data.id, out BuffInfoBean actual)) throw new InvalidDataException($"BuffInfo.txt 缺少 ID {row.data.id}。");
            foreach (FieldInfo field in BuffFields)
            {
                object expectedValue = field.GetValue(row.data);
                object actualValue = field.GetValue(actual);
                bool equal = expectedValue is float expectedFloat && actualValue is float actualFloat
                    ? Mathf.Approximately(expectedFloat, actualFloat) : Equals(expectedValue, actualValue);
                if (!equal) throw new InvalidDataException($"ID {row.data.id} 的 JSON 字段 {field.Name}={actualValue}，预期 {expectedValue}。");
            }
        }

        LanguageBean[] languages = JsonConvert.DeserializeObject<LanguageBean[]>(File.ReadAllText(languagePath)) ?? throw new InvalidDataException("Language_BuffInfo_cn.txt 反序列化为空。");
        Dictionary<long, LanguageBean> languageMap = languages.ToDictionary(row => row.id, row => row);
        foreach (BuffEditRow row in dirtyRows)
        {
            bool nameChanged = row.isNew || row.nameCn != row.originalNameCn || row.data.name != row.original.name;
            bool descriptionChanged = row.isNew || row.descriptionCn != row.originalDescriptionCn || row.data.content != row.original.content;
            if (nameChanged && (!languageMap.TryGetValue(row.data.name, out LanguageBean name) || name.content != row.nameCn))
                throw new InvalidDataException($"中文名称文本 ID {row.data.name} 未同步到 JSON。");
            if (descriptionChanged && (!languageMap.TryGetValue(row.data.content, out LanguageBean description) || description.content_1 != row.descriptionCn))
                throw new InvalidDataException($"中文描述文本 ID {row.data.content} 未同步到 JSON。");
        }
    }

    /// <summary>
    /// 清理业务、前置和语言静态缓存，使后续读取立即使用新 JSON。
    /// </summary>
    private static void ClearRuntimeCaches()
    {
        const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
        foreach (Type type in new[] { typeof(BuffInfoCfg), typeof(BuffPreInfoCfg), typeof(LanguageCfg) })
        {
            type.GetField("dicData", flags)?.SetValue(null, null);
            type.GetField("arrayData", flags)?.SetValue(null, null);
        }
        BuffInfoCfg.dicBuffTypeData = null;
        typeof(BuffInfoCfg).GetField("dicBuffByParentAndLevel", flags)?.SetValue(null, null);
        AssetDatabase.Refresh();
    }

    #endregion
}
