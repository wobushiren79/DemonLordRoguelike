using System.Collections.Generic;
using Spine;
using Spine.Unity;
using UnityEditor;
using UnityEngine;

public partial class CreatureCardPreviewWindow
{
    #region 卡牌外观
    private CreatureBean previewCreature;
    private CardSpine smallSpine;
    private CardSpine largeSpine;

    /// <summary>两张卡共用一份外观数据，换稀有度或编辑词条时不重新抽取皮肤、颜色和装备。</summary>
    private void BuildAppearance(CreatureInfoBean info, NpcInfoBean npc, int seed)
    {
        var savedRandom = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(seed);
            previewCreature = new CreatureBean
            {
                creatureId = info.id,
                creatureUUId = "creature-card-preview",
                level = npc?.level ?? 0,
                rarity = npc?.rarity ?? (int)RarityEnum.N,
                bodySizeScale = npc != null ? npc.GetBodySizeRandomScale() : info.GetBodySizeRandomScale()
            };

            // 不调用带参构造，避免读取运行时语言和存档单例。
            if (npc != null)
            {
                previewCreature.creatureNpcData = new CreatureNpcBean(npc.id);
                previewCreature.creatureNpcData.SetNpcInfoForEditor(npc);
                previewCreature.InitSkin(npc);
                previewCreature.InitEquip(npc);
                previewCreature.InitRandomEquip(npc);
            }
            else
            {
                previewCreature.AddSkinForBase();
                if (seed != 0 && info.creature_random_id != 0)
                {
                    var pool = CreatureRandomInfoCfg.GetItemData(info.creature_random_id);
                    if (pool != null)
                        previewCreature.AddSkin(pool.GetRandomData());
                }
            }
        }
        finally
        {
            UnityEngine.Random.state = savedRandom;
        }
    }
    #endregion

    #region 卡片骨架
    /// <summary>单张预览卡的组件及骨架引用，用于识别编辑器对组件的重新初始化。</summary>
    private sealed class CardSpine
    {
        public SkeletonGraphic icon;
        public SkeletonAnimation animation;
        public Skeleton skeleton;
        public bool isLarge;
    }

    /// <summary>绑定预制上的两个 SkeletonGraphic，尚未激活的卡片在显示时才初始化。</summary>
    private void BindSpines(SkeletonGraphic small, SkeletonGraphic large)
    {
        smallSpine = new CardSpine { icon = small };
        largeSpine = new CardSpine { icon = large, isLarge = true };
        // 详情预制的 Icon 默认关闭，运行时也会在装配后显式启用。
        if (small != null)
            small.gameObject.SetActive(true);
        if (large != null)
            large.gameObject.SetActive(true);
        TickSpines(0f);
    }

    /// <summary>小卡只取待机首帧，大卡按窗口时钟推进动画，暂停时保持当前姿势。</summary>
    private void TickSpines(float deltaTime)
    {
        TickCardSpine(smallSpine, 0f);
        TickCardSpine(largeSpine, deltaTime);
    }

    /// <summary>在预览相机渲染前依次更新姿势与 UI 网格，切换显示模式后恢复隐藏卡的显示。</summary>
    private void TickCardSpine(CardSpine card, float deltaTime)
    {
        if (card == null || card.icon == null || !card.icon.isActiveAndEnabled)
            return;

        var icon = card.icon;
        if (card.animation == null || !icon.IsValid || card.skeleton != icon.Skeleton)
        {
            if (!InitializeCardSpine(card))
            {
                icon.gameObject.SetActive(false);
                return;
            }
        }
        card.animation.Update(deltaTime);
        icon.LateUpdate();
    }

    /// <summary>从项目内加载普通或详情骨架，使用与正式卡面一致的区域缩放、偏移及武器显隐。</summary>
    private bool InitializeCardSpine(CardSpine card)
    {
        var model = previewCreature.creatureModel;
        string path = model?.res_name;
        int showType = 0;
        if (card.isLarge && model != null)
            model.GetShowRes(out path, out showType);
        var asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(path);
        if (asset == null || asset.atlasAssets == null || asset.atlasAssets.Length == 0
            || asset.atlasAssets[0] == null || asset.atlasAssets[0].PrimaryMaterial == null
            || asset.atlasAssets[0].GetAtlas() == null || asset.GetSkeletonData(true) == null)
        {
            WarnPreview($"找不到可用的 Spine 骨架或图集。{path}");
            return false;
        }

        var icon = card.icon;
        var animation = icon.GetComponent<SkeletonAnimation>();
        if (animation == null)
        {
            WarnPreview("卡片图标缺少 SkeletonAnimation 组件。");
            return false;
        }
        // Spine 4.3 的编辑器 Update 会自行采样姿势，只保留窗口的手动驱动。
        animation.enabled = false;
        animation.ClearAnimationState();
        icon.skeletonDataAsset = asset;
        icon.allowMultipleCanvasRenderers = asset.atlasAssets[0].GetAtlas().Pages.Count > 1;
        icon.UpdateMode = UpdateMode.FullUpdate;
        icon.Initialize(true, quiet: true);
        if (!icon.IsValid || !animation.IsValid)
        {
            WarnPreview($"无法初始化卡片骨架。{path}");
            return false;
        }

        if (card.isLarge)
            model.ChangeUISizeForB(icon.rectTransform);
        else
            model.ChangeUISizeForS(icon.rectTransform);
        card.animation = animation;
        card.skeleton = icon.Skeleton;
        ApplyCardSkin(card.skeleton, previewCreature.GetSkinData(showType, isNeedWeapon: card.isLarge));
        var idle = previewCreature.creatureInfo.anim_idle;
        if (string.IsNullOrEmpty(idle) || card.skeleton.Data.FindAnimation(idle) == null)
        {
            var names = new HashSet<string>();
            foreach (var clip in card.skeleton.Data.Animations)
                names.Add(clip.Name);
            idle = SpineAnimationStateCfg.CheckSpineAnim(SpineAnimationStateEnum.Idle, names);
        }
        if (!string.IsNullOrEmpty(idle))
            animation.AnimationState.SetAnimation(0, idle, card.isLarge);
        else
            WarnPreview($"骨架 {asset.name} 没有待机动画，显示初始姿势。");
        return true;
    }

    /// <summary>只修改实例皮肤与插槽颜色，保留图集资源及共享骨架数据。</summary>
    private void ApplyCardSkin(Skeleton skeleton, Dictionary<string, SpineSkinBean> pieces)
    {
        var combined = new Skin("card-preview");
        foreach (string name in pieces.Keys)
        {
            if (string.IsNullOrEmpty(name))
                continue;
            var skin = skeleton.Data.FindSkin(name);
            if (skin != null)
                combined.AddSkin(skin);
            else
                WarnPreview($"骨架缺少皮肤 {name}");
        }
        skeleton.SetSkin(combined);
        skeleton.SetupPoseSlots();
        foreach (var pair in pieces)
        {
            if (!pair.Value.hasColor || pair.Value.skinColor == null || string.IsNullOrEmpty(pair.Key))
                continue;
            string slot = pair.Key.Substring(pair.Key.LastIndexOf('/') + 1);
            skeleton.FindSlot(slot)?.SetColor(pair.Value.skinColor.GetColor());
        }
    }

    /// <summary>清理 Spine 动态网格，组件及其子节点随独立预览场景统一销毁。</summary>
    private void DisposeSpines()
    {
        if (smallSpine?.icon != null && smallSpine.icon.IsValid)
            smallSpine.icon.Clear();
        if (largeSpine?.icon != null && largeSpine.icon.IsValid)
            largeSpine.icon.Clear();
        smallSpine = null;
        largeSpine = null;
        previewCreature = null;
    }
    #endregion
}
