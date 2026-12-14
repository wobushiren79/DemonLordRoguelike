using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;

/// <summary>
/// BUFF 快速编辑工具的中文文案、数值和校验预览。
/// </summary>
public partial class BuffEditorWindow
{
    #region 预览入口与取值

    /// <summary>描述模板中尚未识别的参数占位符。</summary>
    private static readonly Regex PlaceholderRegex = new Regex(@"\{[A-Za-z][A-Za-z0-9_]*\}", RegexOptions.Compiled);

    /// <summary>
    /// 绘制实时预览、数值试算、同名系列和当前问题。
    /// </summary>
    private void DrawPreviewPanel()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(previewWidth), GUILayout.ExpandHeight(true));
        previewScroll = EditorGUILayout.BeginScrollView(previewScroll);
        if (currentRow == null)
        {
            EditorGUILayout.HelpBox("选择一条 BUFF 后显示预览。", MessageType.Info);
        }
        else
        {
            DrawPreviewValueControls(currentRow);
            DrawBuffCard(currentRow);
            DrawNumericPreview(currentRow);
            DrawSeriesNavigator(currentRow);
            DrawValidationMessages(currentRow);
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 稀有度词条提供上下限和自定义离散取值。
    /// </summary>
    private void DrawPreviewValueControls(BuffEditRow row)
    {
        if (!IsRarityBuff(row.data))
        {
            EditorGUILayout.LabelField("固定配置预览", EditorStyles.boldLabel);
            return;
        }
        GetRandomRanges(row.data, out int valueMin, out int valueMax, out int rateMin, out int rateMax);
        bool hasRange = valueMin != valueMax || rateMin != rateMax;
        if (!hasRange)
        {
            EditorGUILayout.LabelField("固定随机词条（上下限相同）", EditorStyles.boldLabel);
            return;
        }
        EditorGUILayout.LabelField("文案预览取值", EditorStyles.boldLabel);
        previewValueMode = GUILayout.Toolbar(previewValueMode, new[] { "上限", "下限", "自定义" });
        if (previewValueMode != 2) return;
        if (valueMin != valueMax)
            previewCustomValue = EditorGUILayout.IntSlider("触发值", previewCustomValue, valueMin, valueMax);
        if (rateMin != rateMax)
            previewCustomRate = EditorGUILayout.IntSlider("百分比（整数点）", previewCustomRate, rateMin, rateMax);
    }

    /// <summary>
    /// 取得与 BuffBean 相同的整数和整数百分点范围；倒置输入仅为预览交换显示。
    /// </summary>
    private static void GetRandomRanges(BuffInfoBean info, out int valueMin, out int valueMax, out int rateMin, out int rateMax)
    {
        valueMin = Mathf.RoundToInt(info.trigger_value_min);
        valueMax = Mathf.RoundToInt(info.trigger_value);
        rateMin = Mathf.RoundToInt(info.trigger_value_rate_min * 100f);
        rateMax = Mathf.RoundToInt(info.trigger_value_rate * 100f);
        if (valueMin > valueMax) (valueMin, valueMax) = (valueMax, valueMin);
        if (rateMin > rateMax) (rateMin, rateMax) = (rateMax, rateMin);
    }

    /// <summary>
    /// 取得当前文案预览采用的触发值和百分比。
    /// </summary>
    private void GetPreviewValues(BuffEditRow row, out float value, out float rate)
    {
        value = row.data.trigger_value;
        rate = row.data.trigger_value_rate;
        if (!IsRarityBuff(row.data)) return;
        GetRandomRanges(row.data, out int valueMin, out int valueMax, out int rateMin, out int rateMax);
        if (previewValueMode == 1)
        {
            value = valueMin;
            rate = rateMin / 100f;
        }
        else if (previewValueMode == 2)
        {
            previewCustomValue = Mathf.Clamp(previewCustomValue, valueMin, valueMax);
            previewCustomRate = Mathf.Clamp(previewCustomRate, rateMin, rateMax);
            value = previewCustomValue;
            rate = previewCustomRate / 100f;
        }
        else
        {
            value = valueMax;
            rate = rateMax / 100f;
        }
    }

    #endregion

    #region 游戏文案卡片

    /// <summary>
    /// 绘制带稀有度颜色、图标、效果文本和配置摘要的预览卡。
    /// </summary>
    private void DrawBuffCard(BuffEditRow row)
    {
        Color rarityColor = GetRarityColor(row.data.rarity);
        Rect colorLine = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.Height(4f));
        EditorGUI.DrawRect(colorLine, rarityColor);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        DrawBuffIcon(row.data.icon_res, 52f);
        EditorGUILayout.BeginVertical();
        Color previous = GUI.contentColor;
        GUI.contentColor = rarityColor;
        EditorGUILayout.LabelField(GetRowName(row), previewNameStyle);
        GUI.contentColor = previous;
        EditorGUILayout.LabelField($"{BuffEditorSchema.GetRarityName(row.data.rarity)} · {BuffEditorSchema.GetBuffTypeName(row.data.buff_type)}", hintTextStyle);
        EditorGUILayout.LabelField($"ID {row.data.id}", EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();

        GetPreviewValues(row, out float value, out float rate);
        string description = BuildPreviewText(row.descriptionCn, row.data, value, rate);
        EditorGUILayout.Space(5f);
        EditorGUILayout.LabelField(string.IsNullOrWhiteSpace(description) ? "（尚未填写中文描述）" : description, wrappedTextStyle);
        DrawUnresolvedPlaceholders(description);
        EditorGUILayout.Space(5f);
        EditorGUILayout.LabelField(BuffEditorSchema.GetTargetName(row.data.trigger_creature_type), EditorStyles.miniBoldLabel);
        EditorGUILayout.LabelField(GetTimingSummary(row.data), hintTextStyle);
        EditorGUILayout.LabelField(BuffEditorSchema.GetStackName(row.data.stack_mode), hintTextStyle);
        EditorGUILayout.LabelField(row.data.class_entity, hintTextStyle);
        if (!string.IsNullOrWhiteSpace(row.data.class_entity_events))
            EditorGUILayout.LabelField("事件：" + row.data.class_entity_events, hintTextStyle);
        if (!string.IsNullOrWhiteSpace(row.data.color_body) && ColorUtility.TryParseHtmlString(row.data.color_body, out Color bodyColor))
        {
            Rect swatch = GUILayoutUtility.GetRect(60f, 12f, GUILayout.Width(60f), GUILayout.Height(12f));
            EditorGUI.DrawRect(swatch, bodyColor);
            EditorGUILayout.LabelField("身体颜色 " + row.data.color_body, hintTextStyle);
        }
        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 使用与游戏词条一致的已知文本替换，并保留未知占位符供校验提示。
    /// </summary>
    /// <param name="showRandomRange">列表摘要使用随机上下限；单条预览仍使用具体取值。</param>
    private string BuildPreviewText(string template, BuffInfoBean info, float value, float rate, bool showRandomRange = false)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;
        var replacements = new Dictionary<TextReplaceEnum, string>
        {
            [TextReplaceEnum.Percentage] = MathUtil.GetPercentage(rate, 2).ToString(CultureInfo.InvariantCulture),
            [TextReplaceEnum.TriggerChance] = MathUtil.GetPercentage(info.trigger_chance > 0f ? info.trigger_chance : 1f, 2).ToString(CultureInfo.InvariantCulture),
            [TextReplaceEnum.Time_S] = Mathf.FloorToInt(info.trigger_time).ToString(CultureInfo.InvariantCulture),
            [TextReplaceEnum.Value] = Mathf.FloorToInt(value).ToString(CultureInfo.InvariantCulture),
        };
        if (showRandomRange && IsRarityBuff(info))
        {
            GetRandomRanges(info, out int valueMin, out int valueMax, out int rateMin, out int rateMax);
            replacements[TextReplaceEnum.Value] = FormatPreviewRange(valueMin, valueMax);
            replacements[TextReplaceEnum.Percentage] = FormatPreviewRange(rateMin, rateMax);
        }
        if (BuffEditorSchema.TryParseAttributePairs(info.class_entity_data, out List<BuffAttributeMultiModifierStruct> pairs, out _)
            && info.class_entity == nameof(BuffEntityAttributeMulti) && pairs.Count > 1)
        {
            if (showRandomRange && IsRarityBuff(info))
            {
                GetRandomRanges(info, out _, out _, out int rateMin, out int rateMax);
                float secondaryMin = MathUtil.GetPercentage(Mathf.Abs(rateMin / 100f * pairs[1].rateMultiplier), 2);
                float secondaryMax = MathUtil.GetPercentage(Mathf.Abs(rateMax / 100f * pairs[1].rateMultiplier), 2);
                replacements[TextReplaceEnum.PercentageSecondary] = FormatPreviewRange(secondaryMin, secondaryMax);
            }
            else
            {
                float secondary = MathUtil.GetPercentage(Mathf.Abs(rate * pairs[1].rateMultiplier), 2);
                replacements[TextReplaceEnum.PercentageSecondary] = secondary.ToString(CultureInfo.InvariantCulture);
            }
        }
        info.AddEventValueTextReplacements(replacements);
        AddPreconditionReplacements(info, replacements);
        string text = info.ApplyFixedEffectText(template);
        var builder = new StringBuilder(text);
        foreach (var pair in replacements) builder.Replace($"{{{pair.Key}}}", pair.Value);
        return builder.ToString();
    }

    /// <summary>
    /// 将列表摘要的上下限格式化为固定值或区间。
    /// </summary>
    private static string FormatPreviewRange(float min, float max)
    {
        if (Mathf.Approximately(min, max)) return min.ToString("0.##", CultureInfo.InvariantCulture);
        return $"{min.ToString("0.##", CultureInfo.InvariantCulture)}~{max.ToString("0.##", CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// 将前置条件阈值映射到现有游戏文本 token。
    /// </summary>
    private void AddPreconditionReplacements(BuffInfoBean info, Dictionary<TextReplaceEnum, string> replacements)
    {
        if (!BuffEditorSchema.TryParsePreconditions(info.pre_info, out List<BuffPreconditionEdit> conditions, out _)) return;
        foreach (BuffPreconditionEdit condition in conditions)
        {
            if (!preconditionMap.TryGetValue(condition.id, out BuffPreInfoBean preInfo)) continue;
            TextReplaceEnum? token;
            switch (preInfo.class_entity)
            {
                case nameof(BuffPreEntityForKillNum): token = TextReplaceEnum.KillNum; break;
                case nameof(BuffPreEntityForUnderAttackDamage): token = TextReplaceEnum.UnderAttackDamage; break;
                case nameof(BuffPreEntityForAttackDamage): token = TextReplaceEnum.AttackDamage; break;
                case nameof(BuffPreEntityForHPRateLess): token = TextReplaceEnum.HPRateLess; break;
                case nameof(BuffPreEntityForRegainHPReceived): token = TextReplaceEnum.RegainHPReceived; break;
                case nameof(BuffPreEntityForRegainHPCast): token = TextReplaceEnum.RegainHPCast; break;
                case nameof(BuffPreEntityForOnFieldTime): token = TextReplaceEnum.OnFieldTime; break;
                default: token = null; break;
            }
            if (!token.HasValue) continue;
            replacements[token.Value] = token.Value == TextReplaceEnum.HPRateLess
                ? MathUtil.GetPercentage(condition.value, 2).ToString(CultureInfo.InvariantCulture)
                : Mathf.FloorToInt(condition.value).ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// 标出替换后仍存在的占位符。
    /// </summary>
    private void DrawUnresolvedPlaceholders(string text)
    {
        var unresolved = PlaceholderRegex.Matches(text ?? string.Empty).Cast<Match>().Select(match => match.Value).Distinct().ToArray();
        if (unresolved.Length > 0)
            EditorGUILayout.LabelField("未解析占位符：" + string.Join("、", unresolved), warningTextStyle);
    }

    /// <summary>
    /// 生成触发方式的可读摘要。
    /// </summary>
    private static string GetTimingSummary(BuffInfoBean info)
    {
        BuffEditorSchema schema = BuffEditorSchema.Get(info.class_entity);
        if (schema.timing == BuffTimingKind.Periodic)
            return $"每 {BuffEditorSchema.FormatFloat(info.trigger_time)} 秒 · {(info.trigger_num > 0 ? $"{info.trigger_num} 次" : "不限次数")}";
        if (schema.timing == BuffTimingKind.Duration)
            return $"时间 {BuffEditorSchema.FormatFloat(info.trigger_time)} 秒 · {(info.trigger_num > 0 ? $"{info.trigger_num} 次后到期" : "常驻")}";
        if (schema.timing == BuffTimingKind.Conditional)
            return string.IsNullOrEmpty(info.pre_info) ? "条件 / 事件触发" : "满足前置条件后由事件触发";
        return "添加时或自身机制触发";
    }

    #endregion

    #region 图标加载

    /// <summary>
    /// 从项目图集绘制配置图标，缺图时显示明确占位。
    /// </summary>
    private void DrawBuffIcon(string iconRes, float size)
    {
        Sprite sprite = GetBuffIcon(iconRes);
        Rect rect = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
        EditorGUI.DrawRect(rect, new Color(0.12f, 0.14f, 0.17f, 0.8f));
        if (sprite != null && sprite.texture != null && Event.current.type == EventType.Repaint)
        {
            Rect textureRect = sprite.textureRect;
            Rect uv = new Rect(textureRect.x / sprite.texture.width, textureRect.y / sprite.texture.height,
                textureRect.width / sprite.texture.width, textureRect.height / sprite.texture.height);
            GUI.DrawTextureWithTexCoords(rect, sprite.texture, uv, true);
        }
        else if (!string.IsNullOrWhiteSpace(iconRes))
        {
            GUI.Label(rect, new GUIContent("?", $"未找到图标：{iconRes}"), errorTextStyle);
        }
    }

    /// <summary>
    /// 按 icon_res 的“名称,图集”后缀直读 SpriteAtlas，默认 UI。
    /// </summary>
    private Sprite GetBuffIcon(string iconRes)
    {
        if (string.IsNullOrWhiteSpace(iconRes)) return null;
        if (iconCache.TryGetValue(iconRes, out Sprite cached)) return cached;
        string actualName = iconRes;
        SpriteAtlasTypeEnum atlasType = SpriteAtlasTypeEnum.UI;
        int comma = iconRes.LastIndexOf(',');
        if (comma > 0 && comma < iconRes.Length - 1
            && Enum.TryParse(iconRes.Substring(comma + 1), out SpriteAtlasTypeEnum parsed))
        {
            atlasType = parsed;
            actualName = iconRes.Substring(0, comma);
        }
        string atlasPath = $"{IconManager.PathSpriteAtlas}/AtlasFor{atlasType}.spriteatlas";
        if (!atlasCache.TryGetValue(atlasPath, out SpriteAtlas atlas))
        {
            atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            atlasCache[atlasPath] = atlas;
        }
        Sprite sprite = atlas != null ? atlas.GetSprite(actualName) : null;
        iconCache[iconRes] = sprite;
        return sprite;
    }

    #endregion

    #region 数值试算

    /// <summary>
    /// 绘制基础值输入和当前公式结果；随机区间同时显示两端。
    /// </summary>
    private void DrawNumericPreview(BuffEditRow row)
    {
        DrawSectionTitle("数值试算");
        BuffEditorSchema schema = BuffEditorSchema.Get(row.data.class_entity);
        Type type = BuffEditorSchema.GetEntityType(row.data.class_entity);
        bool isAttribute = type != null && typeof(BuffEntityAttribute).IsAssignableFrom(type);
        previewSampleBase = EditorGUILayout.FloatField("示例基础值 / 承伤基数", previewSampleBase);
        if (schema.useValue && schema.valueKind == BuffNumberKind.Percent || type == typeof(BuffEntityBaseHPChangeByApplierATK))
            previewSampleApplierAtk = EditorGUILayout.FloatField("施加者实时 ATK", previewSampleApplierAtk);
        if (isAttribute)
            previewSampleStack = Mathf.Max(1, EditorGUILayout.IntField("叠层数（属性公式）", previewSampleStack));

        if (IsRarityBuff(row.data))
        {
            GetRandomRanges(row.data, out int valueMin, out int valueMax, out int rateMin, out int rateMax);
            if (valueMin != valueMax || rateMin != rateMax)
            {
                DrawCalculationBlock(row, "下限结果", valueMin, rateMin / 100f);
                DrawCalculationBlock(row, "上限结果", valueMax, rateMax / 100f);
                return;
            }
        }
        GetPreviewValues(row, out float value, out float rate);
        DrawCalculationBlock(row, "当前预览", value, rate);
    }

    /// <summary>
    /// 绘制一组数值对应的试算结果。
    /// </summary>
    private void DrawCalculationBlock(BuffEditRow row, string title, float value, float rate)
    {
        EditorGUILayout.LabelField(title, EditorStyles.miniBoldLabel);
        foreach (string line in CalculatePreviewLines(row, value, rate))
            EditorGUILayout.LabelField(line, wrappedTextStyle);
    }

    /// <summary>
    /// 使用运行时纯公式或明确的配置公式生成试算，不创建 BuffEntityBean 和战斗实体。
    /// </summary>
    private List<string> CalculatePreviewLines(BuffEditRow row, float value, float rate)
    {
        BuffInfoBean info = row.data;
        Type type = BuffEditorSchema.GetEntityType(info.class_entity);
        BuffEditorSchema schema = BuffEditorSchema.Get(info.class_entity);
        var lines = new List<string>();
        if (type == null) return new List<string> { "实体类型未知，无法试算。" };

        if (type == typeof(BuffEntityAttributeMulti))
        {
            if (!BuffEditorSchema.TryParseAttributePairs(info.class_entity_data, out var pairs, out string error))
                return new List<string> { error };
            BuffInfoBean freshInfo = DeepCopy(info);
            var buff = CreatePreviewBuff(info, value * previewSampleStack, rate * previewSampleStack);
            foreach (var pair in pairs)
            {
                float final = BuffEntityAttributeMulti.ChangeDataForConfig(buff, freshInfo, pair.attributeType, previewSampleBase);
                lines.Add(FormatAttributeResult(pair.attributeType, final));
            }
            if (pairs.Count == 0) lines.Add("尚未配置多属性项。");
            return lines;
        }
        if (type != null && typeof(BuffEntityAttributeDynamicRate).IsAssignableFrom(type))
            return new List<string> { "动态率由场上战况实时计算，此处不伪造固定结果。", schema.description };
        if (typeof(BuffEntityAttribute).IsAssignableFrom(type))
        {
            if (!Enum.TryParse(info.class_entity_data, out CreatureAttributeTypeEnum attribute) || attribute == CreatureAttributeTypeEnum.None)
                return new List<string> { "请先选择有效目标属性。" };
            var buff = CreatePreviewBuff(info, value, rate);
            float final = BuffEntityAttribute.ChangeData(buff, attribute, previewSampleBase, previewSampleStack);
            lines.Add(FormatAttributeResult(attribute, final));
            if (attribute == CreatureAttributeTypeEnum.ASPD)
                lines.Add($"攻速频率约为 {Mathf.Max(0.25f, 1f + 0.05f * final):0.##} 倍（未含其他修正）。");
            if (typeof(BuffEntityConditionalAttribute).IsAssignableFrom(type)) lines.Add("此结果仅在前置条件满足时生效。");
            return lines;
        }
        if (typeof(BuffEntityAttributeAttackTime).IsAssignableFrom(type))
        {
            float final = previewSampleBase * Mathf.Max(0.1f, rate);
            lines.Add($"攻击前摇 / 动作时间：{previewSampleBase:0.##} → {final:0.##} 秒（倍率下限 0.1）。");
            return lines;
        }
        if (type == typeof(BuffEntityBaseHPChangeByApplierATK))
        {
            int damage = (int)(previewSampleApplierAtk * Mathf.Abs(rate) + value);
            lines.Add($"每跳伤害：{damage} = (int)({previewSampleApplierAtk:0.##}×|{rate:0.##}|+{value:0.##})。");
            return lines;
        }
        if (typeof(BuffEntityBaseHPChange).IsAssignableFrom(type) || typeof(BuffEntityBaseDRChange).IsAssignableFrom(type)
            || type == typeof(BuffEntityConditionalDeadAreaHPChange) || type == typeof(BuffEntityConditionalDeadAreaDRChange))
        {
            int change = (int)value + (int)(previewSampleBase * rate);
            lines.Add($"每跳{(change >= 0 ? "恢复" : "扣除")}：{Mathf.Abs(change)}（固定值与上限比例分别取整后相加）。");
            return lines;
        }
        if (type == typeof(BuffEntityConditionalThorns) || type == typeof(BuffEntityConditionalLifeSteal))
        {
            lines.Add($"示例{(type == typeof(BuffEntityConditionalThorns) ? "反伤" : "吸血")}：{previewSampleBase * rate:0.##}。");
            if (type == typeof(BuffEntityConditionalThorns)) lines.Add("荆棘实际反伤还会受自身当前 HP 上限约束。");
            return lines;
        }
        if (type == typeof(BuffEntityConditionalDeadAttack))
        {
            lines.Add($"爆炸伤害参考：{previewSampleBase:0.##} × {rate:0.##} = {previewSampleBase * rate:0.##}。");
            return lines;
        }
        if (typeof(BuffEntityPeriodic).IsAssignableFrom(type) && schema.useValue && schema.valueKind == BuffNumberKind.Percent)
        {
            lines.Add($"注入攻击力参考：{previewSampleApplierAtk:0.##} × {value:0.##} = {previewSampleApplierAtk * value:0.##}。");
            lines.Add("实际命中、保底、衰减、范围和附加效果由实体及攻击模块决定。");
            return lines;
        }
        if (type == typeof(BuffEntityConditionalSummonSkeletons))
            return new List<string> { $"每次召唤 {Mathf.RoundToInt(value)} 只，继承死者的最终 HP、ATK 和 MSPD。" };
        if (type == typeof(BuffEntityConditionalDeploymentKnockback))
            return new List<string> { $"击退 {Mathf.RoundToInt(value)} 格，搜索前方 {info.class_entity_data} 格。" };
        if (type == typeof(BuffEntityConditionalInvincible) || type == typeof(BuffEntityConditionalShieldTransfer))
            return new List<string> { $"持续时间：{value:0.##} 秒。" };
        return new List<string> { "该特殊效果不适用统一数值公式。", schema.description };
    }

    /// <summary>
    /// 创建仅含预览数值的 BuffBean，避免构造器读取 Cfg。
    /// </summary>
    private static BuffBean CreatePreviewBuff(BuffInfoBean info, float value, float rate)
    {
        return new BuffBean
        {
            id = info.id,
            createRate = 1f,
            trigger_value = value,
            trigger_value_rate = rate,
            trigger_chance = info.trigger_chance,
            trigger_num = info.trigger_num,
            trigger_time = info.trigger_time,
        };
    }

    /// <summary>
    /// 格式化单属性修改前后结果。
    /// </summary>
    private string FormatAttributeResult(CreatureAttributeTypeEnum attribute, float final)
    {
        return $"{BuffEditorSchema.GetAttributeName(attribute)}：{previewSampleBase:0.##} → {final:0.##}（{(final - previewSampleBase >= 0f ? "+" : string.Empty)}{final - previewSampleBase:0.##}）";
    }

    #endregion

    #region 同名系列与问题列表

    /// <summary>
    /// 以相同名称文本、类型和实体组成可快速切换的系列。
    /// </summary>
    private void DrawSeriesNavigator(BuffEditRow row)
    {
        if (row.data.name <= 0) return;
        var series = allRows.Where(item => item.data.name == row.data.name && item.data.buff_type == row.data.buff_type
            && item.data.class_entity == row.data.class_entity).OrderBy(item => item.data.buff_level).ThenBy(item => item.data.id).ToList();
        if (series.Count <= 1) return;
        DrawSectionTitle($"同名系列（{series.Count} 条）");
        int selected = series.IndexOf(row);
        string[] labels = series.Select(item => $"{(item.data.buff_level > 0 ? "Lv." + item.data.buff_level : item.data.id.ToString())}{(item.IsDirty ? " ●" : string.Empty)}").ToArray();
        int newSelected = GUILayout.SelectionGrid(Mathf.Max(0, selected), labels, Mathf.Min(3, series.Count));
        if (newSelected >= 0 && newSelected < series.Count && series[newSelected] != row) SelectRow(series[newSelected]);
    }

    /// <summary>
    /// 显示当前项错误和警告。
    /// </summary>
    private void DrawValidationMessages(BuffEditRow row)
    {
        List<BuffValidationMessage> messages = GetValidation(row);
        DrawSectionTitle(messages.Count == 0 ? "校验通过" : $"校验（{messages.Count(message => message.isError)} 错误 / {messages.Count(message => !message.isError)} 警告）");
        if (messages.Count == 0)
        {
            EditorGUILayout.LabelField("当前配置未发现已知问题。", hintTextStyle);
            return;
        }
        foreach (BuffValidationMessage message in messages)
            EditorGUILayout.LabelField((message.isError ? "错误：" : "警告：") + message.text, message.isError ? errorTextStyle : warningTextStyle);
    }

    #endregion
}
