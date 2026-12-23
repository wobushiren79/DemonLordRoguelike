using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>在预制实例上填充卡面，不启动游戏 UI、事件和战斗属性流程。</summary>
public partial class CreatureCardPreviewWindow
{
    #region 卡面和等级
    private readonly HashSet<Material> cardGradients = new HashSet<Material>();
    private readonly Dictionary<string, Sprite> cardSprites = new Dictionary<string, Sprite>();

    /// <summary>绑定同一份外观和基础数据，复用大小卡的名称、渐变色、等级颜色与普通状态。</summary>
    private void BindCard(UIViewCreatureCardItem small, UIViewCreatureCardDetails large)
    {
        small.SetName(displayName);
        large.SetName(displayName);
        small.RefreshCardState(CardStateEnum.None);
        if (small.ui_SacrificeEffect != null)
            small.ui_SacrificeEffect.gameObject.SetActive(false);

        small.SetRarity(rarity);
        large.SetRarity(rarity);
        TrackCardGradient(small.ui_CardBgBorad);
        TrackCardGradient(small.ui_IconContent);
        TrackCardGradient(large.ui_CardBgBoard);
        TrackCardGradient(large.ui_CardSceneBg);
        TrackCardGradient(large.ui_CardRate);

        // 魔王专色只替换配色，不当作真实稀有度参与召唤消耗运算。
        previewCreature.rarity = rarity == (int)RarityEnum.DemonLord ? (int)RarityEnum.N : rarity;
        previewCreature.level = level;
        int cost = Mathf.RoundToInt(selectedCreature.CMP + selectedCreature.CMP * previewCreature.GetCreateMPAddRate());
        small.SetCreateMP(cost);
        large.ui_MP.gameObject.SetActive(true);
        large.ui_MPContent.text = $"{cost}";
        small.SetLevel(level);
        large.ui_Level.gameObject.SetActive(true);
        string levelFormat = ReadText("UIText", 1001001);
        large.ui_LevelText.text = string.IsNullOrEmpty(levelFormat) ? $"{level}" : levelFormat.Replace("{0}", $"{level}");
        large.ui_LevelText.color = small.ui_LevelText.color;
        large.ui_Name.color = small.ui_Name.color;
        large.ui_ClassName.color = small.ui_Name.color;
        var next = LevelInfoCfg.GetItemData(level + 1);
        large.ui_LevelProgressData.fillAmount = next == null ? 1f : 0f;
        large.ui_LevelProgressText.text = next == null ? "100%" : $"0%(0/{next.level_exp})";

        BindCardIdentity(small, large);
        BindCardNpc(large);
        BindCardAttributes(large);
        BindCardEquipment(large);
    }

    /// <summary>记录 SetRarity 由 GameUIUtil 克隆的材质，并让遮罩重新获取本次的渐变色。</summary>
    private void TrackCardGradient(Image image)
    {
        var material = image.material;
        if (material == null || EditorUtility.IsPersistent(material) || material == image.defaultMaterial)
            return;
        material.hideFlags = HideFlags.HideAndDontSave;
        cardGradients.Add(material);
        image.RecalculateMasking();
    }

    /// <summary>只释放本次预览的渐变副本。直接读取的 Sprite 均为项目资源，只清理引用。</summary>
    private void DisposeCardBindings()
    {
        foreach (var material in cardGradients)
        {
            if (material != null)
                DestroyImmediate(material);
        }
        cardGradients.Clear();
        cardSprites.Clear();
    }
    #endregion

    #region 身份信息
    /// <summary>读取职业、详情说明与卡面背景，使用游戏约定的默认场景。</summary>
    private void BindCardIdentity(UIViewCreatureCardItem small, UIViewCreatureCardDetails large)
    {
        var icon = LoadCardSprite(selectedCreature.class_icon_res);
        small.ui_Class.sprite = icon;
        small.ui_Class.gameObject.SetActive(icon != null);
        large.ui_ClassIcon.sprite = icon;
        large.ui_ClassIcon.gameObject.SetActive(icon != null);
        large.ui_DetailsBase.gameObject.SetActive(true);
        large.ui_ClassName.text = ReadText("CreatureInfo", selectedCreature.name);
        if (string.IsNullOrEmpty(large.ui_ClassName.text))
            large.ui_ClassName.text = selectedCreature.remark;
        string description = selectedCreature.details > 0 ? ReadText("CreatureInfo", selectedCreature.details, 1) : "";
        large.ui_RenmarkTextContent.text = description;
        large.ui_RenmarkText.gameObject.SetActive(!string.IsNullOrEmpty(description));

        string background = string.IsNullOrEmpty(selectedCreature.card_scene) ? "Card_Scene_4" : selectedCreature.card_scene;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{GameUIUtil.pathCardScene}/{background}.png");
        large.ui_CardScene.texture = texture;
        large.ui_CardScene.gameObject.SetActive(texture != null);
        if (texture == null)
            WarnPreview($"缺少卡面背景 {background}");
    }

    /// <summary>按 NPC 的默认关系、称号及议员评级显示额外信息，切回普通生物时清空。</summary>
    private void BindCardNpc(UIViewCreatureCardDetails large)
    {
        var relationship = selectedNpc == null ? null : NpcRelationshipInfoCfg.GetNpcRelationship(previewCreature.relationship);
        large.ui_Relationship.gameObject.SetActive(relationship != null);
        if (relationship != null)
        {
            large.ui_RelationshipText.text = ReadText("NpcRelationshipInfo", relationship.name);
            large.ui_RelationshipIcon.sprite = LoadCardSprite(relationship.icon_res);
            large.ui_RelationshipIcon.enabled = large.ui_RelationshipIcon.sprite != null;
        }

        var titles = new List<string>();
        if (selectedNpc != null)
        {
            foreach (var titleId in selectedNpc.GetTitles())
            {
                var title = TitleInfoCfg.GetItemData(titleId);
                if (title != null)
                    titles.Add(ReadText("TitleInfo", title.name));
            }
        }
        large.ui_NameTitleText.text = string.Join(" ", titles);
        large.ui_NameTitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(large.ui_NameTitleText.text));

        var npcType = selectedNpc?.GetNpcType();
        bool isCouncilor = npcType == NpcTypeEnum.Councilor || npcType == NpcTypeEnum.CouncilorRandom;
        var rating = isCouncilor ? DoomCouncilRatingsInfoCfg.GetItemData(selectedNpc.GetCouncilorRatings()) : null;
        large.ui_NameDoomCouncil.gameObject.SetActive(rating != null);
        if (rating != null)
            large.ui_NameDoomCouncilText.text = $"{ReadText("UIText", 53000)}{ReadText("DoomCouncilRatingsInfo", rating.name)}({rating.vote})";
    }
    #endregion

    #region 基础属性
    /// <summary>仅按配置展示基础属性，NPC 填零时保留零，治疗和回甲沿用职业的攻击倍率。</summary>
    private void BindCardAttributes(UIViewCreatureCardDetails large)
    {
        var info = selectedCreature;
        var npc = selectedNpc;
        var visible = info.GetShowAttributeList();
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_Life, large.ui_AttributeItemText_Life,
            visible.Contains(CreatureAttributeTypeEnum.HP), npc?.HP ?? info.HP);
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_Def, large.ui_AttributeItemText_Def,
            visible.Contains(CreatureAttributeTypeEnum.DR), npc?.DR ?? info.DR);
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_MP, large.ui_AttributeItemText_MP,
            visible.Contains(CreatureAttributeTypeEnum.MP), npc?.MP ?? info.MP);
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_MPR, large.ui_AttributeItemText_MPR,
            visible.Contains(CreatureAttributeTypeEnum.MPF), info.MPF);
        bool attackSpeed = visible.Contains(CreatureAttributeTypeEnum.ASPD);
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_Speed, large.ui_AttributeItemText_Speed,
            attackSpeed || visible.Contains(CreatureAttributeTypeEnum.MSPD), attackSpeed ? npc?.ASPD ?? info.ASPD : npc?.MSPD ?? info.MSPD);

        bool showAttack = visible.Contains(CreatureAttributeTypeEnum.ATK);
        var mode = AttackModeInfoCfg.GetItemData(info.attack_mode);
        bool heal = mode != null && mode.IsRegainHPType();
        bool armor = mode != null && mode.IsRegainDRType();
        float attack = npc?.ATK ?? info.ATK;
        float recovery = attack * (mode?.GetDamageAddRate() ?? 1f);
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_Atk, large.ui_AttributeItemText_Atk, showAttack && !heal && !armor, attack);
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_AddLife, large.ui_AttributeItemText_AddLife, showAttack && heal, recovery);
        BindAttribute(large.ui_ViewCreatureCardItemAttribute_AddDef, large.ui_AttributeItemText_AddDef, showAttack && armor, recovery);
    }

    /// <summary>显式重置属性槽位，保证切换职业时不保留上一张卡的字段。</summary>
    private static void BindAttribute(RectTransform slot, TextMeshProUGUI label, bool visible, float value)
    {
        slot.gameObject.SetActive(visible);
        if (visible)
            label.text = $"{(int)value}";
    }
    #endregion

    #region 装备和图标
    /// <summary>按职业槽序使用临时生物的真实装备，空槽使用半透明的部位轮廓。</summary>
    private void BindCardEquipment(UIViewCreatureCardDetails large)
    {
        var slots = selectedCreature.GetEquipItemsType();
        large.ui_Equip.gameObject.SetActive(large.isShowEquipItem && slots.Count > 0);
        for (int i = 0; i < large.ui_Equip.childCount; i++)
        {
            var child = large.ui_Equip.GetChild(i);
            child.gameObject.SetActive(i < slots.Count);
            if (i >= slots.Count)
                continue;
            var view = child.GetComponent<UIViewItemEquip>();
            if (view != null && view.ui_ItemIcon == null)
                view.AutoLinkUI();
            if (view == null || view.ui_ItemIcon == null)
            {
                child.gameObject.SetActive(false);
                WarnPreview($"装备槽 {i + 1} 缺少图标组件");
                continue;
            }
            var item = previewCreature.GetEquip(slots[i]);
            var info = item == null ? null : ItemsInfoCfg.GetItemData(item.itemId);
            var icon = view.ui_ItemIcon;
            icon.sprite = info != null
                ? LoadCardSprite(info.icon_res, SpriteAtlasTypeEnum.Items)
                : LoadCardSprite(ItemsTypeCfg.GetItemData(slots[i])?.icon_res);
            icon.enabled = icon.sprite != null;
            icon.color = info != null ? Color.white : new Color(1f, 1f, 1f, 0.3f);
            icon.transform.localRotation = Quaternion.Euler(0, 0, info?.icon_rotate_z ?? 0f);
            view.SetNum(item?.itemId ?? 0, item?.itemNum ?? 0);
            view.SetItemBG(item);
        }
    }

    /// <summary>按图集对应的源目录读取 Sprite，避免为预览反复分配图集图标副本。</summary>
    private Sprite LoadCardSprite(string resource, SpriteAtlasTypeEnum atlas = SpriteAtlasTypeEnum.UI)
    {
        if (string.IsNullOrEmpty(resource))
            return null;
        int comma = resource.LastIndexOf(',');
        if (comma > 0 && Enum.TryParse(resource.Substring(comma + 1), out SpriteAtlasTypeEnum suffix))
        {
            atlas = suffix;
            resource = resource.Substring(0, comma);
        }
        string path = $"Assets/LoadResources/Textures/{atlas}/{resource}.png";
        if (!cardSprites.TryGetValue(path, out var sprite))
        {
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            cardSprites[path] = sprite;
        }
        if (sprite == null)
            WarnPreview($"未找到图标 {resource}");
        return sprite;
    }
    #endregion
}
