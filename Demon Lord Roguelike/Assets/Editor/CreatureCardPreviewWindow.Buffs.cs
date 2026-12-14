using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>编辑卡片详情的临时 BUFF，使用独立预览材质驱动满值扫光。</summary>
public partial class CreatureCardPreviewWindow
{
    #region BUFF 配置和预览实例

    /// <summary>对应一条 BUFF 配置和中文文案，所有同 ID 预览行共用。</summary>
    private sealed class BuffOption
    {
        public BuffInfoBean info;
        public string label;
        public string template;
        public string summary;
        public string search;
        public Color color;
        public bool usesFallback;
    }

    /// <summary>每行单独持有可编辑数值和样式，避免修改职业配置缓存中的自带 BUFF。</summary>
    private sealed class PreviewBuffRow
    {
        public BuffBean data;
        public bool isRarity;
        public int effect;
    }

    private const int BuffEffectAuto = 0;
    private const int BuffEffectOn = 1;
    private const int BuffEffectOff = 2;
    private static readonly string[] BuffEffectLabels = { "自动", "强制开", "强制关" };
    private static readonly string[] BuffSourceLabels = { "自带", "稀有度" };
    private readonly Dictionary<long, BuffOption> buffOptions = new Dictionary<long, BuffOption>();
    private readonly List<PreviewBuffRow> buffRows = new List<PreviewBuffRow>();
    private readonly System.Random buffRandom = new System.Random();

    /// <summary>直接复制已载入的触发参数，避免构造时再查表或使用游戏的随机序列。</summary>
    private static BuffBean CreatePreviewBuff(BuffInfoBean info)
    {
        return new BuffBean
        {
            id = info.id, createRate = 1f, trigger_value = info.trigger_value,
            trigger_value_rate = info.trigger_value_rate, trigger_chance = info.trigger_chance,
            trigger_time = info.trigger_time, trigger_num = info.trigger_num
        };
    }

    /// <summary>重新读取选项。中文表缺少描述时显示配置备注，并在编辑行提示。</summary>
    private void ReloadBuffOptions()
    {
        buffOptions.Clear();
        foreach (var info in BuffInfoCfg.GetAllData().Values.OrderBy(item => item.id))
        {
            string title = ReadText(BuffInfoCfg.fileName, info.name);
            string description = ReadText(BuffInfoCfg.fileName, info.content, 1);
            bool fallback = string.IsNullOrWhiteSpace(description);
            if (string.IsNullOrWhiteSpace(title))
                title = string.IsNullOrWhiteSpace(info.remark) ? "未命名" : info.remark.Split('-')[0];
            if (fallback)
                description = string.IsNullOrWhiteSpace(info.remark) ? title : info.remark;
            var rarityInfo = RarityInfoCfg.GetItemData(info.GetRarity());
            if (rarityInfo == null || !ColorUtility.TryParseHtmlString(rarityInfo.buff_color, out Color color))
                color = Color.white;
            buffOptions.Add(info.id, new BuffOption
            {
                info = info,
                label = $"{(title.Length > 12 ? $"{title.Substring(0, 11)}…" : title)}   ·   {info.id}",
                template = description,
                search = $"{info.id} {title} {description} {info.remark} {info.GetRarity()}",
                color = color,
                usesFallback = fallback
            });
        }
        foreach (var option in buffOptions.Values)
        {
            var sample = new PreviewBuffRow { data = CreatePreviewBuff(option.info) };
            RollBuff(sample, true);
            option.summary = FormatBuffDescription(option, sample.data, false, false, false);
        }
        buffRows.RemoveAll(row => !buffOptions.ContainsKey(row.data.id));
    }

    /// <summary>复制职业配置指定的所有自带词条。手动清空后不再回退到职业默认值。</summary>
    private void ResetBuffs(CreatureInfoBean info)
    {
        buffRows.Clear();
        if (!string.IsNullOrWhiteSpace(info?.creature_buff))
        {
            foreach (string raw in info.creature_buff.Split(','))
            {
                if (long.TryParse(raw, out long id) && buffOptions.TryGetValue(id, out var option) && buffRows.Count < BuffCapacity)
                    buffRows.Add(new PreviewBuffRow { data = CreatePreviewBuff(option.info) });
            }
        }
        InvalidateCard();
    }

    /// <summary>为当前卡片逐档抽取稀有度词条。保留自带行，使用窗口自己的随机数生成器。</summary>
    private void GenerateBuffs()
    {
        buffRows.RemoveAll(row => row.isRarity);
        int max = rarity == (int)RarityEnum.DemonLord ? (int)RarityEnum.N : Mathf.Min(rarity, (int)RarityEnum.L);
        for (int tier = (int)RarityEnum.R; tier <= max && buffRows.Count < BuffCapacity; tier++)
        {
            var type = BuffUtil.GetRarityBuffType((RarityEnum)tier);
            if (type == BuffTypeEnum.None)
                continue;
            var candidates = buffOptions.Values.Where(option => option.info.GetBuffType() == type).ToList();
            if (candidates.Count == 0)
                continue;
            var info = candidates[buffRandom.Next(candidates.Count)].info;
            var row = new PreviewBuffRow { data = CreatePreviewBuff(info), isRarity = true };
            RollBuff(row, false);
            buffRows.Add(row);
        }
        InvalidateCard();
    }

    /// <summary>沿用游戏中触发值按整数、百分比按整数百分点的闭区间。</summary>
    private static (int min, int max, int rateMin, int rateMax) BuffRollRange(BuffInfoBean info)
    {
        return (Mathf.RoundToInt(info.trigger_value_min), Mathf.RoundToInt(info.trigger_value),
            Mathf.RoundToInt(info.trigger_value_rate_min * 100), Mathf.RoundToInt(info.trigger_value_rate * 100));
    }

    /// <summary>只重抽有随机区间的字段。召唤冷却和耗魔的最佳百分比取减免最大的一端。</summary>
    private void RollBuff(PreviewBuffRow row, bool best)
    {
        var info = buffOptions[row.data.id].info;
        var range = BuffRollRange(info);
        if (range.min < range.max)
            row.data.trigger_value = best ? range.max : buffRandom.Next(range.min, range.max + 1);
        if (range.rateMin < range.rateMax)
        {
            int bestRate = BuffBean.UsesLowerRateForStrongerEffect(info) ? range.rateMin : range.rateMax;
            row.data.trigger_value_rate = (best ? bestRate : buffRandom.Next(range.rateMin, range.rateMax + 1)) / 100f;
        }
    }

    /// <summary>将所有有随机区间的字段调到最优值，不改变词条来源和显示模式。</summary>
    private void SetAllBuffsToBest()
    {
        foreach (var row in buffRows)
            RollBuff(row, true);
        InvalidateCard();
    }

    /// <summary>仅改变数字标金和扫光的显示模式，不改变数值。</summary>
    private void SetAllBuffEffects(int mode)
    {
        foreach (var row in buffRows)
            row.effect = mode;
        InvalidateCard();
    }

    #endregion

    #region BUFF 编辑

    /// <summary>绘制批量操作和各行编辑区，容量由当前详情预制决定。</summary>
    private void DrawBuffs()
    {
        EditorGUILayout.Space(6);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label($"BUFF   {buffRows.Count} / {BuffCapacity}", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(buffRows.Count >= BuffCapacity || buffOptions.Count == 0))
                DrawBuffPickerButton(null, new GUIContent("＋ 添加 BUFF"), GUILayout.Width(104));
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("恢复职业"))
                ResetBuffs(selectedCreature);
            using (new EditorGUI.DisabledScope(rarity < (int)RarityEnum.R || rarity == (int)RarityEnum.DemonLord
                       || buffRows.Count(row => !row.isRarity) >= BuffCapacity))
            {
                if (GUILayout.Button(new GUIContent("随机生成", "保留自带词条，按卡片稀有度逐档重抽 R、SR、SSR。")))
                    GenerateBuffs();
            }
            using (new EditorGUI.DisabledScope(buffRows.Count == 0))
            {
                if (GUILayout.Button("全部最优"))
                    SetAllBuffsToBest();
                if (GUILayout.Button("清空", GUILayout.Width(44)))
                {
                    buffRows.Clear();
                    InvalidateCard();
                }
            }
        }
        if (buffRows.Count == 0)
        {
            EditorGUILayout.HelpBox("添加 BUFF 后可逐条调整数值和满值特效。", MessageType.Info);
            return;
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("全部特效", GUILayout.Width(58));
            for (int i = 0; i < BuffEffectLabels.Length; i++)
            {
                if (GUILayout.Button(BuffEffectLabels[i], EditorStyles.miniButton))
                    SetAllBuffEffects(i);
            }
        }
        for (int i = 0; i < buffRows.Count; i++)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var row = buffRows[i];
                var option = buffOptions[row.data.id];
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawBuffPickerButton(row, new GUIContent(option.label, option.summary), GUILayout.ExpandWidth(true));
                    if (GUILayout.Button("移除", EditorStyles.miniButton, GUILayout.Width(42)))
                    {
                        buffRows.RemoveAt(i);
                        InvalidateCard();
                        break;
                    }
                }
                DrawBuffValues(row, option);
            }
        }
    }

    /// <summary>绘制来源、特效、数值和重抽选项。固定文案没有占位符时给出提示。</summary>
    private void DrawBuffValues(PreviewBuffRow row, BuffOption option)
    {
        EditorGUI.BeginChangeCheck();
        using (new EditorGUILayout.HorizontalScope())
        {
            row.isRarity = GUILayout.Toolbar(row.isRarity ? 1 : 0, BuffSourceLabels, GUILayout.Width(102)) == 1;
            GUILayout.Space(4);
            row.effect = GUILayout.Toolbar(row.effect, BuffEffectLabels);
        }
        var range = BuffRollRange(option.info);
        bool hasValue = range.min < range.max && option.template.Contains("{Value}");
        bool hasRate = range.rateMin < range.rateMax &&
            (option.template.Contains("{Percentage}") || option.template.Contains("{PercentageSecondary}"));
        if (hasValue)
            row.data.trigger_value = DrawBuffSlider("数值", row.data.trigger_value, range.min, range.max);
        if (hasRate)
            row.data.trigger_value_rate = DrawBuffSlider("效果 %", row.data.trigger_value_rate * 100f, range.rateMin, range.rateMax) / 100f;
        using (new EditorGUILayout.HorizontalScope())
        {
            bool full = row.isRarity && row.data.GetMaxRollFlags().isFullRoll;
            string status = !hasValue && !hasRate ? "固定文案" : !row.isRarity ? "自带词条" : full ? "已满值" : "未满值";
            bool shine = row.effect == BuffEffectOn || row.effect == BuffEffectAuto && full;
            GUILayout.Label($"{status}  ·  {(shine ? "扫光开" : "扫光关")}", EditorStyles.miniLabel);
            if (hasValue || hasRate)
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("最小", EditorStyles.miniButton, GUILayout.Width(46)))
                {
                    if (hasValue) row.data.trigger_value = range.min;
                    if (hasRate) row.data.trigger_value_rate = range.rateMin / 100f;
                    InvalidateCard();
                }
                if (GUILayout.Button("随机", EditorStyles.miniButton, GUILayout.Width(46)))
                {
                    RollBuff(row, false);
                    InvalidateCard();
                }
                if (GUILayout.Button("最优", EditorStyles.miniButton, GUILayout.Width(46)))
                {
                    RollBuff(row, true);
                    InvalidateCard();
                }
            }
        }
        if (EditorGUI.EndChangeCheck())
            InvalidateCard();
        if (option.usesFallback)
            EditorGUILayout.HelpBox("缺少中文描述，预览使用备注或名称。", MessageType.Warning);
    }

    /// <summary>在窄栏内提供整值滑块和直接输入框。</summary>
    private static int DrawBuffSlider(string title, float value, int min, int max)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label(title, GUILayout.Width(46));
            return EditorGUILayout.IntSlider(Mathf.RoundToInt(value), min, max);
        }
    }

    private static readonly string[] BuffCategories = { "全部", "自带", "R", "SR", "SSR", "攻击", "馈赠" };
    private static readonly BuffTypeEnum[] CategoryTypes =
    {
        BuffTypeEnum.None, BuffTypeEnum.CreatureSelf, BuffTypeEnum.CreatureRarityR, BuffTypeEnum.CreatureRaritySR,
        BuffTypeEnum.CreatureRaritySSR, BuffTypeEnum.Fight, BuffTypeEnum.AbyssalBlessing
    };
    private bool pickingBuff;
    private bool focusBuffSearch;
    private PreviewBuffRow replaceTarget;
    private string buffQuery = "";
    private int buffCategory;
    private Vector2 buffScroll;

    /// <summary>进入中栏词条选择页，保留原有参数栏滚动位置。</summary>
    private void DrawBuffPickerButton(PreviewBuffRow target, GUIContent label, GUILayoutOption width)
    {
        if (!GUILayout.Button(label, EditorStyles.popup, width)) return;
        replaceTarget = target;
        pickingBuff = true;
        focusBuffSearch = true;
        buffScroll = Vector2.zero;
        buffQuery = "";
        buffCategory = 0;
        Repaint();
        GUIUtility.ExitGUI();
    }

    /// <summary>直接在中栏检索名称、ID、备注和效果，选完回到卡面设置。</summary>
    private void DrawBuffPicker()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("‹ 返回", GUILayout.Width(62))) CloseBuffPicker();
            GUILayout.Label(replaceTarget == null ? "添加 BUFF" : "替换 BUFF", EditorStyles.boldLabel);
        }
        GUILayout.Space(4);
        EditorGUI.BeginChangeCheck();
        GUI.SetNextControlName("CardBuffSearch");
        buffQuery = EditorGUILayout.TextField(buffQuery, EditorStyles.toolbarSearchField);
        if (focusBuffSearch && Event.current.type == EventType.Repaint)
        {
            EditorGUI.FocusTextInControl("CardBuffSearch");
            focusBuffSearch = false;
        }
        buffCategory = GUILayout.Toolbar(buffCategory, BuffCategories, GUILayout.Height(23));
        if (EditorGUI.EndChangeCheck()) buffScroll = Vector2.zero;
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            CloseBuffPicker();
        GUILayout.Label("按名称、ID 或效果搜索，示例按最优值显示", EditorStyles.miniLabel);
        using var scroll = new EditorGUILayout.ScrollViewScope(buffScroll);
        buffScroll = scroll.scrollPosition;
        string keyword = buffQuery.Trim();
        bool found = false;
        foreach (var option in buffOptions.Values)
        {
            if (buffCategory != 0 && option.info.GetBuffType() != CategoryTypes[buffCategory]) continue;
            if (option.search.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0) continue;
            found = true;
            Rect row = EditorGUILayout.GetControlRect(false, 43f);
            Color stripe = option.color;
            if (row.Contains(Event.current.mousePosition) || replaceTarget?.data.id == option.info.id)
                EditorGUI.DrawRect(row, new Color(stripe.r, stripe.g, stripe.b, 0.14f));
            EditorGUI.DrawRect(new Rect(row.x, row.y + 3, 3, 35), stripe);
            if (GUI.Button(row, new GUIContent("", option.summary), GUIStyle.none))
            {
                PickBuff(option);
                CloseBuffPicker();
            }
            GUI.Label(new Rect(row.x + 9, row.y, row.width - 10, 21), option.label, EditorStyles.boldLabel);
            GUI.Label(new Rect(row.x + 9, row.y + 20, row.width - 10, 19), option.summary, EditorStyles.miniLabel);
        }
        if (!found) GUILayout.Label("没有匹配的 BUFF", EditorStyles.centeredGreyMiniLabel);
    }

    /// <summary>添加或替换一条独立词条，按配置选择初始来源并恢复自动特效。</summary>
    private void PickBuff(BuffOption option)
    {
        var target = replaceTarget;
        if (target == null)
        {
            if (buffRows.Count >= BuffCapacity) return;
            target = new PreviewBuffRow();
            buffRows.Add(target);
        }
        target.data = CreatePreviewBuff(option.info);
        target.isRarity = BuffUtil.GetRarityBuffType(option.info.GetRarity()) == option.info.GetBuffType()
            && option.info.GetBuffType() != BuffTypeEnum.None;
        target.effect = BuffEffectAuto;
        if (target.isRarity) RollBuff(target, false);
        InvalidateCard();
    }

    /// <summary>退出选择界面并延迟到下一轮布局再显示数值编辑控件。</summary>
    private void CloseBuffPicker()
    {
        GUI.FocusControl(null);
        pickingBuff = false;
        replaceTarget = null;
        Repaint();
        GUIUtility.ExitGUI();
    }

    #endregion

    #region 详情预制与扫光

    /// <summary>仅缓存预览专用材质，记录原始 UV 速度供暂停、续播和复位使用。</summary>
    private sealed class PreviewBuffStyle
    {
        public Material material;
        public Texture2D texture;
        public float speed;
        public Vector2 offset;
    }

    private readonly Dictionary<(Material source, Color32 tint), PreviewBuffStyle> buffStyles = new();
    private readonly List<(TextMeshProUGUI label, Material source, TextureMappingOptions mapping)> styledBuffLabels = new();

    /// <summary>将预览数据绑定到详情卡已有行，隐藏多余行或空容器，避免触发运行时弹窗和输入。</summary>
    private void BindBuffs(UIViewCreatureCardDetails details)
    {
        RestoreBuffLabels();
        var container = details.ui_Buff;
        if (container == null)
        {
            WarnPreview("详情卡缺少 BUFF 容器");
            return;
        }
        int count = Math.Min(container.childCount, buffRows.Count);
        container.gameObject.SetActive(count > 0);
        for (int i = 0; i < container.childCount; i++)
        {
            var child = container.GetChild(i);
            child.gameObject.SetActive(i < count);
            if (i >= count)
                continue;
            var view = child.GetComponent<UIViewBuffShowItem>();
            if (view != null && view.ui_BuffName == null)
                view.AutoLinkUI();
            if (view == null || view.ui_BuffName == null)
            {
                child.gameObject.SetActive(false);
                WarnPreview($"BUFF 槽 {i + 1} 缺少描述组件");
                continue;
            }
            var row = buffRows[i];
            var option = buffOptions[row.data.id];
            var flags = row.data.GetMaxRollFlags();
            bool force = row.effect == BuffEffectOn;
            bool auto = row.effect == BuffEffectAuto && row.isRarity && flags.isFullRoll;
            view.buffData = row.data;
            view.buffInfo = option.info;
            view.ui_BuffName.color = option.color;
            if (view.ui_UIViewBuffShowItem_Image != null)
                view.ui_UIViewBuffShowItem_Image.color = option.color;
            view.ui_BuffName.text = FormatBuffDescription(option, row.data,
                force || auto && flags.isValueMaxRoll, force || auto && flags.isRateMaxRoll, force);
            if (force || auto)
                ApplyBuffShine(view.ui_BuffName);
        }
    }

    /// <summary>沿用游戏中的占位符和标金规则。使用中文表原文，在窗口内替换，避免创建 TextHandler。</summary>
    private static string FormatBuffDescription(BuffOption option, BuffBean data, bool goldValue, bool goldRate, bool force)
    {
        var replacements = UIViewBuffShowItem.BuildDescriptionReplacements(option.info, data, ReadBuffPreconditionType, goldValue, goldRate);
        string text = option.info.ApplyFixedEffectText(option.template);
        foreach (var entry in replacements)
            text = text.Replace($"{{{entry.Key}}}", entry.Value);
        // 固定文案没有随机数值占位符，强制预览时只标金显示数字，保留原有 TMP 标签。
        if (force && !option.template.Contains("{Value}") && !option.template.Contains("{Percentage}")
            && !option.template.Contains("{PercentageSecondary}"))
            text = Regex.Replace(text, @"<[^>]+>|[+-]?[0-9]+(?:\.[0-9]+)?", match =>
                match.Value.StartsWith("<") ? match.Value : UIViewBuffShowItem.FormatGoldNumber(match.Value));
        return $"> {text}";
    }

    /// <summary>直接解析前置条件类型，不创建战斗实体或访问 BuffHandler。</summary>
    private static Type ReadBuffPreconditionType(long id)
    {
        string name = BuffPreInfoCfg.GetItemData(id)?.class_entity;
        return string.IsNullOrEmpty(name) ? null : typeof(BuffBasePreEntity).Assembly.GetType(name);
    }

    /// <summary>使用游戏的贴图和材质生成逻辑，关闭副本的自动滚动，交由编辑器时钟推进。</summary>
    private void ApplyBuffShine(TextMeshProUGUI label)
    {
        var source = label.fontSharedMaterial;
        Color32 tint = label.color;
        if (!buffStyles.TryGetValue((source, tint), out var style))
        {
            var (material, texture) = UIViewBuffShowItem.CreateBuffDescriptionShineStyle(source, tint);
            if (material == null)
            {
                WarnPreview("当前 BUFF 字体材质不支持扫光");
                return;
            }
            style = new PreviewBuffStyle
            {
                material = material,
                texture = texture,
                speed = material.GetFloat("_FaceUVSpeedX"),
                offset = material.GetTextureOffset(ShaderUtilities.ID_FaceTex)
            };
            material.SetFloat("_FaceUVSpeedX", 0f);
            buffStyles.Add((source, tint), style);
        }
        styledBuffLabels.Add((label, source, label.horizontalMapping));
        label.horizontalMapping = TextureMappingOptions.Line;
        label.fontSharedMaterial = style.material;
    }

    /// <summary>按绝对时间设置扫光相位，暂停时不会因着色器全局时间继续滚动。</summary>
    private void TickBuffs(float seconds)
    {
        foreach (var style in buffStyles.Values)
        {
            var offset = style.offset;
            offset.x += Mathf.Repeat(style.speed * seconds, 1f);
            style.material.SetTextureOffset(ShaderUtilities.ID_FaceTex, offset);
        }
    }

    /// <summary>重新绑定或销毁前，恢复预制每行原本的字体材质及横向 UV 映射。</summary>
    private void RestoreBuffLabels()
    {
        foreach (var saved in styledBuffLabels)
        {
            if (saved.label == null)
                continue;
            saved.label.fontSharedMaterial = saved.source;
            saved.label.horizontalMapping = saved.mapping;
        }
        styledBuffLabels.Clear();
    }

    /// <summary>只释放窗口自己生成的资源。切换外观或重建预览时保留用户编辑的 BUFF 行。</summary>
    private void DisposeBuffs()
    {
        RestoreBuffLabels();
        foreach (var style in buffStyles.Values)
        {
            if (style.material != null)
                DestroyImmediate(style.material);
            if (style.texture != null)
                DestroyImmediate(style.texture);
        }
        buffStyles.Clear();
    }

    #endregion
}
