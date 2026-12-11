---
name: item-system
description: Demon Lord Roguelike 游戏的道具系统开发指南。使用此SKILL当需要创建或修改道具(Item)、装备(Equip)、背包(Backpack)相关的代码，包括道具数据结构、装备系统、背包管理、道具配置等。
watched_files:
  - Assets/Scripts/Enums/ItemsEnum.cs
  - Assets/Scripts/Bean/Game/ItemBean.cs
  - Assets/Scripts/Bean/MVC/Game/ItemsInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/ItemsTypeBean.cs
  - Assets/Scripts/Utils/ItemsUtil.cs
  - Assets/Scripts/Bean/MVC/UserDataBean.cs
  - Assets/Scripts/Bean/Game/CreatureBean.cs
  - Assets/Scripts/Component/UI/Common/Item/
  - Assets/Scripts/Component/UI/Common/ItemSelect/
  - Assets/Scripts/Component/UI/Common/Backpack/
---

# 道具系统开发指南

## 核心概念

### 道具数据结构

```
ItemBean          - 运行时道具实例数据（包含数量、品质、随机属性、juicerExp 魔汁经验）
ItemsInfoBean     - 道具配置数据（来自配置表）
ItemsTypeBean     - 道具类型配置
```

### 道具类型枚举

```csharp
// 道具类型（1~10 为装备部位，11 起为消耗品等非装备类型）
ItemTypeEnum
├── Hat = 1          // 帽子
├── Clothes = 2      // 衣服
├── Pants = 3        // 裤子
├── Shoe = 4         // 鞋子
├── NoseRing = 5     // 鼻环
├── FingerRing = 6   // 指环
├── Weapon = 10      // 武器
├── Juice = 11       // 魔汁（消耗品，非装备，除魔王外所有生物可用）
├── TransformPotion = 18  // 幻化药（消耗品，非装备，所有生物含魔王可用；整骨替换 spine 形象）
├── RestorePotion = 19    // 幻原药（消耗品，非装备，所有生物含魔王可用；清除幻化恢复原形象）
├── LevelUpPotion = 91    // 升级药水（GM消耗品，非装备，仅普通魔物可用）
├── LevelDownPotion = 92  // 降级药水（GM消耗品，非装备，仅普通魔物可用）
├── RarityUpPotion = 93   // 升阶药水（GM消耗品，非装备，仅普通魔物可用）
├── RarityDownPotion = 94 // 降阶药水（GM消耗品，非装备，仅普通魔物可用）
└── Portrait = 101   // 头像

// 武器子类型
ItemTypeWeaponEnum
├── Staff = 1        // 法杖
├── OneHanded = 2    // 单手剑
├── TwoHanded = 3    // 双手剑
├── SwordAndShield = 4 // 刀盾
├── GreatSword = 5   // 大剑
├── GreatShield = 6  // 大盾
├── Bow = 7          // 弓
├── Thrown = 8       // 投掷物
├── Explosive = 9    // 爆炸物（哥布林敢死队专用，5 个哥布林投掷武器 61010008/61010017~20 已归入此类）
└── Lance = 10       // 长枪（首个：11020016 长枪=Weapon_LR_16 部件 1920016，长枪骑士 BOSS 武器）

// 道具使用者类型
ItemUserTypeEnum
├── Default = 0      // 默认 所有生物可用
└── DemonLord = 1    // 魔王专属

// 道具来源（ItemsInfo.source 逗号串配置；空=默认来源）
ItemSourceEnum
└── ConquerReward = 1  // 征服模式奖励（征服通关领奖的魔晶位之一替换为该道具，仅非装备道具生效）
```

## 创建新道具类型

### 1. 添加道具ID到枚举

```csharp
// Assets/Scripts/Enums/ItemsEnum.cs
public enum ItemIdEnum
{
    Crystal = 1,              // 魔晶
    Juice = 200001,           // 魔汁（实例经验值存 ItemBean.juicerExp）
    RestorePotion = 200003,   // 幻原药（清除幻化恢复原本形象）
    LevelUpPotion = 200004,   // 升级药水（GM）
    LevelDownPotion = 200005, // 降级药水（GM）
    RarityUpPotion = 200006,  // 升阶药水（GM）
    RarityDownPotion = 200007,// 降阶药水（GM）
    // 新增道具ID
    NewItem = 100001,
}
```

> 注：内置幻化药（原 id=200002）已于 2026-09-21 删除——幻化药道具现全部由 Mod 提供（AeonsEchoSpine 回响幻化药 341 个），`ItemIdEnum.TransformPotion` 枚举同步移除；使用分流只判 `ItemTypeEnum.TransformPotion=18` 不判具体 id，不受影响。

### 2. 添加道具类型（如需新装备部位）

```csharp
// 在 ItemTypeEnum 中添加
public enum ItemTypeEnum
{
    // ... 现有类型
    NewEquipSlot = 7,  // 新装备部位
}
```

### 3. 配置道具数据

道具配置表字段（ItemsInfo）:
- `id` - 道具唯一ID
- `item_type` - 道具类型(1帽子 2衣服 3裤子 4鞋子 5鼻环 6戒指 10武器 11魔汁 18幻化药 19幻原药 91升级药水 92降级药水 93升阶药水 94降阶药水 101头像 1000魔晶)
- `item_weapon_type` - 武器类型（仅武器有效）
- `num_max` - 道具堆叠上限
- `creature_model_id` - 生物模型ID（装备外观）
- `creature_model_info_id` - 生物模型详细信息ID
- `icon_res` - 图标资源路径（格式 `名字` 或 `名字,图集Tag`，默认图集 Items）
- `icon_rotate_z` - 图标旋转角度
- `attack_mode_data` - 攻击模式数据
- `other_data` - 其他数据（幻化药=spine 资源组合串；多级升级/降级药水=`level_delta:N` 档位，空=1，见下）
- `name` - 文本表ID
- `remark` - 备注
- `reward_rarity` - **奖励可出稀有度白名单**（string，逗号分隔稀有度ID，空=全稀有度适配）
- `source` - **道具来源白名单**（string，逗号分隔 `ItemSourceEnum` 枚举值，空=默认来源；首个来源 1=征服模式奖励）
- `use_sound` - **道具使用音效**（long，音频表 `AudioInfo` 的 id，0/空=不播放）：在「确认使用并生效」时播放，由 `UICreatureManager.PlayItemUseSound(itemData)` 统一读取。主工程 24 条消耗品药水（200001 魔汁 / 200003 幻原药 / 200004~200025 GM 成长药水）均配 `470001`（`sound_medicine_1` 药剂1）；Mod 提供的幻化药未配置该列（源表在外部 Mod 项目），使用时不响

### 幻化药 other_data 键值格式

幻化药（item_type=18）的 `other_data` 为键值格式，由 `CreatureBeanPartial.ParseTransformOtherData` 解析（`#region 幻化相关`，返回 `TransformOtherData` 结构体——2026-09-28 由多 out 参数重构，新增键=结构体加字段+解析加 case 调用点零改动；`&` 拆项、每项首个 `:` 拆键值、缺省键省略）：

```
show_res:X                                            - 仅基础形象（世界/战斗/普通卡片/详情UI 全用它）
show_res:X&show_data:scale;x,y                    - 基础形象 + 小卡UI尺寸
show_res:X&ui_show_res:X&ui_show_data:scale;x,y&show_data:scale;x,y - 完整组合
```

- **show_res 键**（必填）：基础 spine 形象（SkeletonDataAsset 的 Addressables 资源名/Mod catalog key）
- **ui_show_res 键**（可空）：`ui_show_spine` 高清展示形象，详情UI（`SetCreatureData` isUIShow=true）使用；消费点 `CreatureBeanPartial.GetTransformUIShowSpineRes` → `CreatureHandler.SetCreatureData`
- **ui_show_data 键**（可空）：详情UI尺寸 `scale;x,y`（格式同 `CreatureModelBean.ui_data_b`），消费点 `CreatureBeanPartial.GetTransformUIShowData` → `GameUIUtil.SetCreatureUIForDetails`（替代原生物 ui_data_b——原值按原骨架校准，不适用 Mod 高清骨架）
- **show_data 键**（可空）：小卡UI尺寸 `scale;x,y`（格式同 `CreatureModelBean.ui_data_s`），消费点 `CreatureBeanPartial.GetTransformShowData` → `GameUIUtil.SetCreatureUIForSimple`（替代原生物 ui_data_s）
- **world_data 键**（可空）：世界显示尺寸/偏移 `scale;x,y`（x=横向偏移，y=竖向抬升），消费点 `CreatureBeanPartial.GetTransformWorldData` → `CreatureHandler.SetCreatureData`（SkeletonAnimation 分支：缩放=size_spine×体型×world倍率，spine 子节点 localPosition=偏移或归零恒管理；**仅 hasTransform[有 show_res] 时消费**——无 show_res 的详情UI幻化药写了也不生效，战斗受击抖动基准 `FightCreatureEntity.AnimForAnimForUnderAttackShake` 同样带 show_res 门控，2026-10-01 起）
- **ui_show_skin 键**（可空，2026-09-24 起）：详情UI指定皮肤名（ArkReSpine 单资源多皮肤按皮肤出药时配置；**支持「|」分隔多皮肤叠加**，2026-09-29 起——CherryTaleSpine 组合皮药如 `Eye_01|Mouth_01`，见 mod-system SKILL「幻化药型 Mod 通用规则：ui_show_skin 组合皮肤语法」），消费点 `CreatureBeanPartial.GetTransformUIShowSkin` → `CreatureHandler.SetCreatureData`（hasTransform 时按名整皮替换；多皮肤改调 params 叠加重载）
- **idle_anim / ui_show_idle_anim 键**（可空，2026-09-28 起）：show / ui_show 骨架的替代待机动画名（生成期检测：骨架无标准待机候选 idle,wait,idle1,wait1,stand 时取首个含 idle 字段的动画名写入，见 mod-system SKILL「幻化药型 Mod 通用规则：idle 动画检测」），消费点 show 段=游戏层 `SpineHandler.GetAnimNameAppoint`（Idle 分支 `GetTransformIdleAnim` 优先）、详情UI=`GameUIUtil.SetCreatureUIForDetails` 三级分支（`GetTransformUIShowIdleAnim` 非空→框架按名直播）
- **walk_anim / attack_anim / dead_anim 键**（可空，机制 2026-10-02 起，见 mod-system SKILL「幻化药型 Mod 通用规则：walk/attack/dead 动画映射」）：show 骨架的替代移动/攻击/死亡动画名（战斗用 show 段幻化 Mod 专用，仅详情UI幻化的 Mod 不需要），消费点=游戏层 `SpineHandler.GetAnimNameAppoint`（幻化守卫分支扩展为 Idle/Walk/Attack/Dead 四状态各查映射键，`GetTransformWalkAnim`/`GetTransformAttackAnim`/`GetTransformDeadAnim` 非空优先按名直播）；是否生成键与映射目标由各 Mod 用户拍板——已拍板实例=AeonsEchoSpine：attack_anim 走映射（skill1→skill），dead_anim 走映射·方案B（attacked→idle 链），walk 走主项目配置表扩容（`excel_spine_animation_state` id=20001 候选加 move1,move2）
- 三个尺寸 Get 在**编辑器下测试覆盖层（`TransformPotionUITestOverride`）有值时优先于配置返回**（幻化药测试面板调参实时预览用，打包无此逻辑）；旧位置段格式（`chessRes,avatorRes|uiData|chessUiData`）已于 2026-09-21 迁移为键值格式
- **尺寸键「scale;x,y」解析已收口为静态方法 `CreatureBean.ParseTransformSizeData`**（2026-10-02 起，三个尺寸 Get 实例方法内部统一调用，行为不变）——无生物场景的调用方（道具详情气泡预览 `UIPopupItemInfo.SetTransformPreview`：幻化药气泡展示 show/ui_show 两段 spine 预览，标签 61022「战斗形象」/61023「详情形象」）直接静态调用。

### Mod 道具（JsonText 扩展）

道具可由 Mod 的 `Mods/{ModName}/JsonText/ItemsInfo.txt` 新增（机制见 mod-system Skill）：行 `id` 与带 `[language]`/`[mode_id]` 标记的列都会被 `CombineModId` 拼接 modId 前缀——拼接代码**由 ExcelEditorWindow.CreateEntity 按列头标记自动生成**到 `ItemsInfoBean.cs`（`name[language]` 列 → name 自动拼接，指向 Mod 自带 `Language_ItemsInfo_{lang}.txt` 的同自ID 行；name=0 不拼接），无需手写。**Mod 道具不能复用主游戏 textId**。首个道具型 Mod 实例=AeonsEchoSpine（回响幻化药 341 个），完整生产流程见 **aeonsecho-spine-mod** Skill。

### reward_rarity 奖励稀有度白名单

`reward_rarity` 声明「本道具可作为哪些稀有度的奖励产出」：**空/未配置 = 全稀有度适配**（任意稀有度奖励都可能出）；配了(如 `5,6`)则**只在** UR/L 稀有度的奖励里出现。稀有度ID：N=1 R=2 SR=3 SSR=4 UR=5 L=6。

- 辅助方法在 [ItemsInfoBeanPartial.cs](Assets/Scripts/Bean/MVC/Game/ItemsInfoBeanPartial.cs)：
  - `GetRewardRarityList()` — 解析逗号串为 `List<int>`（结果缓存 `listRewardRarityCache`）。
  - `IsMatchRewardRarity(int rarity)` — 白名单为空→`true`（全适配）；否则须包含该稀有度。
- **消费点（唯一）**：[RewardSelectBean.cs](Assets/Scripts/Bean/Game/RewardSelectBean.cs) 的 `CreateItemEquip`。流程改为：**先**确定目标稀有度(`conquerInfo.reward_equip_rarity`/测试数据/默认)→按 `IsMatchRewardRarity(rarityItem)` 过滤道具池→从匹配道具中随机取一件；过滤后为空则回退发魔晶(与"无相关道具"一致)。**仅**作用于征服/传送门装备奖励池，扭蛋(生物)/其它路径不受影响。
- ⚠️ `ItemsInfoBean.cs` 自动生成且被 Hook 拦截；`reward_rarity` 列已加进 Excel，需在 Unity 对 ItemsInfo「生成 Entity」使 Bean 字段落地后代码才编译通过。

### 道具稀有度配置编辑器（游戏/道具稀有度配置）

菜单「游戏/道具稀有度配置」→ [ItemRarityConfigEditorWindow.cs](Assets/Editor/ItemRarityConfigEditorWindow.cs)，用于可视化配置 `reward_rarity`：

- 左侧**虚拟化列表**(仅渲染可视范围行 + 上下 `GUILayout.Space` 占位，`RowHeight=42`)列出全部道具，**图标懒加载**(`iconCache`，优先 `Assets/LoadResources/Textures/Items/{名}.png`，回退 `AssetDatabase.FindAssets`)，**同名道具相邻**(按名字→id 排序，同名分组交替底色)。
- 顶部支持按名字搜索、按 `item_type` 类型筛选、按**物种(生物模组)筛选**（`creature_model_id` → `CreatureModel.txt` 的 remark，0=通用；每行副标题显示 `id + 物种名 + 类型名(id)`）。
- **稀有度统计/筛选条**：每个稀有度显示「可产出该稀有度的道具数」，其中**全适配(空白名单)道具计入每个稀有度 +1**（与 `IsMatchRewardRarity` 语义一致）；点击某稀有度即一键筛选出所有「含该稀有度或全适配」的道具，再点或点「全部」取消。统计基于 `baseRows`（类型/物种/名字前置过滤内），数字不随稀有度筛选变化；稀有度筛选叠加在前置过滤之上。
- 右侧每行 6 个稀有度**枚举勾选**(N/R/SR/SSR/UR/L)，"清空"按钮=恢复全稀有度适配。
- 保存：`ExcelUtil.SetExcelData` 写回 Excel(唯一真实源) + 定向补丁 `ItemsInfo.txt` 的 `reward_rarity`(只改该字段，避开 `name[language]` 特殊处理)。名字取多语言 `Language_ItemsInfo_cn.txt`(id→content)回退 remark。

### 道具预览编辑器（游戏/道具预览）

菜单「游戏/道具预览」→ `Assets/Editor/ItemPreviewEditorWindow.cs` + `.Items/.Creature/.Preview` partial，是非 Play、只读的道具外观与搭配验收工具，不写 Excel/JSON/存档，也不修改运行时 UI 或场景。

- 支持名称/ID/备注搜索、类型/物种/武器子类型筛选、包含通用、仅当前生物可装备、仅已选与隐藏无外观；列表虚拟化，图标兼容多图集后缀、UV 裁剪和旋转。
- 装备/武器按 Hat/Clothes/Pants/Shoe/NoseRing/FingerRing/Weapon 七槽多选，同槽替换，可逐槽卸下、清空和复制 `Slot:ItemId`；其他道具显示大图标与关键配置。
- 预览目标使用具体 `CreatureInfo` 和 `ItemsInfoBean.CanEquipForCreature`，而非只按 model_id 推断；专属道具自动匹配合适生物，切换时清理并提示不兼容项。
- 编辑器安全链：无参 `CreatureBean` 手动装配 → `AddSkinForBase` → `ChangeEquip` → `GetSkinData` → 纯 Spine Skin 合成。禁止 `new CreatureBean(creatureId)`、`*_language` 和运行时 Handler。
- 无外观配置保留在 UI 清单但不注入临时生物；基础体型取区间中值、关闭随机颜色覆盖。换装保留动画和镜头，换骨架才重建。
- 动画枚举最终骨架全部 `Skeleton.Data.Animations`，支持播放/暂停/停止/循环/速度/进度/缩放/平移；Mod 骨架不在编辑器工具中主动加载。

### source 道具来源白名单（征服模式奖励投放）

`source` 声明「本道具可从哪些特殊来源产出」：**空/未配置 = 默认来源**（不参与任何特殊投放）；可配多个枚举值逗号分隔（如 `1,2`）。枚举 `ItemSourceEnum`（ItemsEnum.cs）：`ConquerReward = 1`（征服模式奖励）。

- 辅助方法在 [ItemsInfoBeanPartial.cs](Assets/Scripts/Bean/MVC/Game/ItemsInfoBeanPartial.cs)：`GetSourceList()`（解析逗号串缓存 `listSourceCache`）、`HasSource(ItemSourceEnum)`、`IsEquipType()`（帽/衣/裤/鞋/鼻环/戒指/武器=装备，其余非装备）。
- **消费点（唯一）**：[RewardSelectBean.cs](Assets/Scripts/Bean/Game/RewardSelectBean.cs) 的 `ReplaceCrystalSlotBySourceItem`——`InitRewardList` 生成完基础奖励后，候选池=`GetConquerSourceItemPool()`（source 含 ConquerReward 且**非装备**的道具，Mod 道具天然入池），池非空且有魔晶位时**随机一个魔晶位**替换为池内随机道具（数量1）；无候选/无魔晶位（终焉议会全装备）/测试模式（conquerInfo=null）不替换。仅征服奖励生效，挑战100勇士/其它路径不受影响。
- 首个实例=AeonsEchoSpine 全部 341 个回响幻化药配 `source="1"`（mod Excel `excel_mod_items_info` 与生成脚本 `gen_aeonsecho_spine_mod.py` 的 ITEM_COLUMNS/compute_items 均已带 source 列，scan 重建不丢）。
- ⚠️ 新增来源时：ItemsEnum.cs 加 `ItemSourceEnum` 枚举值 + Excel 说明行补充；`source` 列改动后需在 Unity 对 ItemsInfo「生成 Entity」使 Bean 字段落地。

## 装备系统

### 装备道具到生物

```csharp
// 检查是否可装备
ItemsInfoBean itemInfo = ItemsInfoCfg.GetItemData(itemId);
bool canEquip = itemInfo.CanEquipForCreature(creatureInfo);

// 装备道具
CreatureBean creature = new CreatureBean(creatureId);
creature.ChangeEquip(ItemTypeEnum.Hat, itemBean);

// 卸下装备到背包
creature.RemoveAllEquipToBackpack();

// 获取装备属性加成
float bonus = creature.GetEquipAttribute(CreatureAttributeTypeEnum.ATK);
```

### 生物可装备类型配置

```csharp
// CreatureInfoBean 中配置
equip_items_type = "1,2,3,4,5,10"  // 可装备：帽子、衣服、裤子、鞋子、鼻环、武器
equip_items_weapon_type = 0        // 0表示可使用所有武器类型
```

### 能否装备的判定规则（CanEquipItem / CanEquipForCreature）

判定分两层，玩家装备入口必须走实例级：

- **配置级** `CreatureInfoBean.CanEquipItem(itemInfo)`（对称的 `ItemsInfoBean.CanEquipForCreature(creatureInfo)` 逻辑一致），按顺序做三重校验，全部通过才可装备：
  1. **道具类型匹配**：道具 `ItemTypeEnum` 须在生物 `equip_items_type` 列表内。
  2. **种族模组匹配**：装备 `creature_model_id` 为 0 表示通用装备（任何种族可装）；否则须与生物 `model_id` 相等（如人类不能装备史莱姆专属装备）。
  3. **武器子类型匹配**（仅当道具为武器）：生物 `equip_items_weapon_type` 为 0 表示通配所有武器；否则须与武器 `item_weapon_type` 相等。
- **实例级** `ItemBean.CanEquipForCreature(creatureData)`（`ItemBeanPartial` #region 装备资格）：在配置级三重校验之上叠加**使用者类型校验**——`userType == ItemUserTypeEnum.DemonLord`（魔王专属）的装备仅魔王本体（`CreatureBean.IsDemonLord()`）可装备。`userType` 是奖励生成时写入的实例字段（见 RewardSelectBean），配置级校验拿不到，故玩家装备入口统一收口本方法。

> 玩家装备的两处入口 `UIViewItemBackpackList.FilterItems` 与 `UICreatureManager.SetCreatureEquip` 均走实例级 `ItemBean.CanEquipForCreature`——魔王专属装备在选中非魔王生物时**直接从背包列表隐藏**，装备操作再兜一层校验，两端口径一致；NPC 随机装备/套装池等配置级场景仍走 `CanEquipItem`（NPC 装备 userType 恒为 0 不受影响）。**例外**：FilterItems 额外放行魔汁/幻化药/幻原药（见下两节），非装备类的展示规则不走装备资格判定。

### NPC 随机装备（装备随机池 + 套装池）

NPC 可按配置在创建时随机穿装备（首用于终焉议会随机议员），随机粒度分**散件**与**整套**两种池：

- **配置**：`NpcInfo.equip_random` 列，格式 `装备池ID,稀有度1,稀有度2...`（如 `10000001,N,R`；稀有度按 `RarityEnum` 枚举名、多个等概率抽、重复写加权、空=不随机）。池是 `CreatureRandomInfo` 的行，按 `random_type` 区分：**散件池 `random_type=1`**（`equip_random_data` 存 ItemsInfo 道具ID区间压缩串；现有 7 个物种装备池 id `10000001~70000001`=model_id×10^7+1）、**套装池 `random_type=2`**（`equip_random_data` 改存 **EquipSuitInfo 套装ID** 区间串，如 `200001,200002,200003`；套装id段 200001 起，6位，与装备池8位段错开；7 个物种套装池 id `10000002~70000002`=model_id×10^7+2，已配给全部随机议员行）。
- **套装表 `excel_equip_suit_info[装备套装]`（EquipSuitInfo）**：一行=一套手动搭配的固定组合，列为 `creature_model_id`（种族模组，0=通用）+ 7 槽位列 `hat/clothes/pants/shoe/nose_ring/finger_ring/weapon`（道具ID，0=空槽）+ `remark`（套装名）。解决散件池"衣裤不搭"问题——搭配由策划在套装表里精配，随机只在多套之间发生。
- **运行时**：`CreatureBean.SetData(NpcInfoBean)` → `InitRandomEquip(npcInfo)` 按池类型分支——
  - **散件池**：`CreatureRandomInfoBean.GetRandomEquipItemInfos(creatureInfo)` 按 ItemType 分组、每槽经 `CanEquipItem` 过滤后**在「空+可装备道具」中等概率抽 1 个**（裸体率=1/(可装备数+1)，允许缺槽），稀有度**每件独立**从 NPC 稀有度列表抽；
  - **套装池**（`InitRandomEquipForSuit`）：`CreatureRandomInfoBean.GetRandomEquipSuit(creatureInfo)` 从池内筛出**整套可装备**的套装（`EquipSuitInfoBean.CanEquipFor`：物种匹配 + 套内每件过 `CanEquipItem`，任一件穿不上整套剔除）**等概率整套抽 1 套**，稀有度**整套统一 roll 一次**（同一套品质统一），再逐件填入；
  - 共用规则：固定装备 `equip_item_ids` 优先，随机只填空槽；每件装备走 `EquipUtil.CreateEquipItemForNpc(itemId, rarity)`（NPC场景封装：普通使用者、加点按稀有度配置默认取值；底层收口 `CreateEquipItem` 核心方法）。
- **编辑**：套装内容用「游戏/装备套装配置」(`EquipSuitEditorWindow`：物种下拉+7槽位点选填入+新建/删除) 维护；池组合用「游戏/皮肤随机池配置」(`SkinRandomEditorWindow`，套装池 [套装] 前缀) 维护（详见 editor-extension-system）。

## 魔汁（Juice，首个消耗品类道具）

道具类型不再只有装备部位：**魔汁是首个消耗品**（`ItemTypeEnum.Juice = 11`，紧随 Weapon=10；`ItemIdEnum.Juice = 200001`），由榨汁产出、对魔物使用加经验。消耗品现有 7 个：魔汁=11（限普通魔物）、幻化药=18、幻原药=19（两药含魔王可用）、GM 成长药水=91~94（限普通魔物，见下文「GM 成长药水」）。

- **实例字段 `ItemBean.juicerExp`**（long）：仅 Juice 类型有效，榨汁时按投入魔物等级汇总写入（产出端 `CreatureJuicerLogic.SettleJuiceReward`，详见 juicer-system）；旧存档无此字段 JSON 反序列化默认 0 兼容。
- **配置行**：excel_items_info id=200001（item_type=11、`num_max=1` **不堆叠**——每个魔汁实例经验不同故不入堆、creature_model_id=0、icon_res=`Item_Juicer_1`——**无图集后缀走默认 Items 图集 AtlasForItems**（该图集按 Textures/Items 文件夹整包，图标 Item_Juicer_1.png 放该目录即自动入内，导入设置 textureType=8 Sprite）、name textId=200001、remark=魔汁(榨汁产物,对魔物使用后增加经验)）。入账走 `userData.AddBackpackItem(itemBean)` 不堆叠重载（每个魔汁是独立 ItemBean）。
- **使用流程**（魔物管理页 `UICreatureManager`）：`EventForItemBackpackClickSelect` 点击统一进 `UseOrEquipItem(itemData)` 分流——Juice → `UseJuiceItem`（`#region 魔汁使用`）、TransformPotion → `UseTransformPotionItem`、RestorePotion → `UseRestorePotionItem`，其余道具照旧 `SetCreatureEquip`。`UseJuiceItem`：无选中生物/魔王兜底返回（列表已隐藏魔汁）→ `IsMaxLevel()` 满级 Toast 61015「目标已满级，无法使用魔汁」拦截 → `UIHandler.ShowDialogNormal(DialogBean)` 确认框（content = textId 61014「是否对{0}使用魔汁？经验+{1}」格式化生物名+juicerExp）→ 确定回调：`creatureData.levelExp += juicerExp` → `RemoveBackpackItem` → `SaveUserData()` → 三连刷新（`ui_UIViewCreatureCardEquipDetails.SetCardDetails` 经验显示 + `RefreshSacrificeButton` 经验达标点亮献祭按钮 + `InitBackpackItemsData` 列表移除魔汁）。
- **经验语义**：只累计 levelExp 不自动升级（沿用战斗结算加经验语义，升级仍走献祭 `CanUpLevel`/`UpLevelForSacrifice`）。
- **列表过滤例外**：`UIViewItemBackpackList.FilterItems` 保留条件 = `itemData.CanEquipForCreature(creatureData)`（含魔王专属校验：选中非魔王生物时魔王专属装备直接隐藏）或（普通魔物成长消耗品：`Juice`/4 种 GM 药水 且 `!creatureData.IsDemonLord()`）或 `GetItemType()==TransformPotion` 或 `GetItemType()==RestorePotion`——选中魔王时魔汁与 GM 成长药水在管理页列表隐藏（魔王固定 0 级且稀有度特殊显示），**两药不带 IsDemonLord 排除**（魔王选中时可见可用）；`UIDialogSelectItem` 传 creatureData=null 走 `AddValidItems` 显示全部配置有效道具。**失效道具统一隐藏**：配置缺失（所属Mod未开启/已删除）的道具在所有分支一律跳过不展示（有上下文分支 `itemInfo==null continue`、无上下文分支 `AddValidItems`），数据保留在存档待 Mod 重开后恢复；`ItemBean.GetItemType()` 对 itemsInfo==null 兜底返回 `(ItemTypeEnum)0` 防排序崩溃，`itemsInfo` getter 查询失败只打一次日志（`_isItemsInfoQueried` 标记防刷屏）。
- **气泡显示**：`UIPopupItemInfo.SetJuiceExp(itemData, itemInfo)`（SetData 末尾调用）——Juice 类型显示 `ui_JuiceExpText` 并填 textId 61017「经验+{0}」格式化 juicerExp，其余道具隐藏；字段经 AutoLinkUI 按名绑定（prefab Details 节点下 `JuiceExpText`，复制 RarityText 而来、sibling index 1、默认 SetActive(false)），为 null 时容错跳过；魔汁 dicAttribute 为空故属性区自动隐藏，两者互斥不冲突。
- **相关配置**：LevelInfo 新增 `juicer_exp` 列（long，1~10 级 = 同级升级经验 100%：100/1000/3000/6000/10000/15000/21000/28000/36000/45000（2026-10 随 level_exp 调平同步）；另有 id=0 行 juicer_exp=20=1 级的 20%）；excel_language UIText sheet 新增 61014/61015/61016/61017 四条文本（12 语种），ItemsInfo sheet 新增 id=200001「魔汁/Demon Juice…」。

## 幻化药 / 幻原药（TransformPotion=18 / RestorePotion=19）

第二、三个消耗品，**所有生物含魔王可用**（与魔汁/GM 成长药水限普通魔物不同）：幻化药把生物 spine 形象整骨替换为配置资源，幻原药清除幻化恢复原形象。**内置幻化药（原 id=200002）已于 2026-09-21 删除**——幻化药道具现全部由 Mod 提供（AeonsEchoSpine 341 个回响幻化药，`source="1"` 可经征服模式奖励魔晶位替换获取）；幻原药保留内置（`ItemIdEnum.RestorePotion = 200003`）。使用分流只判 `ItemTypeEnum`（18/19）不判具体 id，内置药删除不影响代码路径。

- **存档字段 `CreatureBean.transformItemId`**（long，0=无幻化；旧存档默认 0 兼容）——**只存道具ID不存资源名**（Mod 保底核心）；`CreatureBeanPartial.ClearTempData()` 增加 transformItemId=0 重置。
- **形象解析唯一入口 `CreatureBeanPartial.GetTransformSpineRes()`**（`#region 幻化相关`）：transformItemId=0→null；配置缺失→每 id 一次 LogError（静态 `loggedMissingTransformIds` 防列表刷屏）+null；类型非 TransformPotion→null（防 Mod id 复用）；other_data 空→null；否则返回 `ItemsInfo.other_data`。
- **展示覆盖范围 = 详情UI + 列表小图标 + 对话头像 + 基地/议会 + 战斗**：中枢在 `CreatureHandler.SetCreatureData`——幻化时 resName 换幻化资源、`ChangeSkeletonSkin` 两分支包 `if (!hasTransform)` 跳过套皮（传 null 不够，末尾 SetSkin(空) 会清默认外观）；战斗场景经 `GetFightCreatureObj` 新可选参数 `resNameOverride`（`CreateDefenseCreature` 与 `CreateDefenseCoreCreature` 均传 `GetTransformSpineRes()`）；游戏层 `SpineHandler.GetAnimNameAppoint` 开头守卫：幻化时返回 null（原生物 anim_* 配置名不适用新骨架，交框架按目标骨架动画列表解析，缺失仅日志不播防 ArgumentException；**Idle 例外**=幻化药 idle_anim 键配置的替代待机动画优先按名直播，2026-09-28 起，见 spine-system / mod-system SKILL）。形象尺寸按原生物 creatureModel 缩放。
- **优先级与语义**：Portrait > 幻化 > 原形象（`GameUIUtil.SetCreatureUIForDetails` 的 Portrait 分支在 SetCreatureData 之后再覆盖，零逻辑改动仅补注释）；连续吃幻化药后者覆盖前者；幻化整骨替换不套原皮肤。
- **使用流程**（`UICreatureManager`，经 `UseOrEquipItem` 分流）：`UseTransformPotionItem`——配置缺失或 other_data 空→Toast 61021 拦截；确认框 textId 61018（{0}生物名{1}道具名）→ 写入 transformItemId（覆盖旧值=以最后吃的为准）+ `RemoveBackpackItem` 消耗 + `SaveUserData()` 落盘 + 四连刷新（`SetCardDetails` + 生物卡片列表 `ui_UIViewCreatureCardList.RefreshAllCard()`(幻化形象刷新) + `InitBackpackItemsData` + `RefreshBaseControlForDemonLord`）；`UseRestorePotionItem`——transformItemId==0→Toast 61020 不消耗拦截，确认框 61019 → 置 0 恢复 + `RemoveBackpackItem(itemData, 1)` 递减消耗（幻原药 num_max=99 可堆叠，≤0 才整 Bean 移除）。`RefreshBaseControlForDemonLord`：魔王专属，同步基地走路 spine（非基地场景防护）。
- **Mod 保底（核心语义）**：只存道具ID、展示时实时查 ItemsInfoCfg——Mod 提供幻化药时 Mod 移除→配置 null→所有展示路径自动回落原形象；Mod 装回自动恢复；幻原药只判 id==0 不读配置，Mod 没了也能清残留；spine 资源缺失经 `GetSkeletonDataAssetWithMod` 回落 + null-check 不崩。
- **详情气泡预览**（2026-10-02 起）：`UIPopupItemInfo.SetTransformPreview`（SetData 末尾调用）——幻化药气泡展示该药的 show（战斗/小卡形象，标签 61022「战斗形象」）与 ui_show（详情高清形象，标签 61023「详情形象」）两段 spine 预览，按 show_res/ui_show_res 键有无独立显隐；复用 `CreatureBean.ParseTransformOtherData` 解析，直接 `SpineHandler.SetSkeletonDataAsset` 加载（Mod 资源链路同生物展示），ui_show 段支持 ui_show_skin 换肤（无皮肤键时重置防 popup 复用残留）；预览尺寸**走 `GameUIUtil.ApplyCardIconSizeFit` 卡片图标尺寸等比适配**（show 段传 `cardContentHeightForS`、ui_show 段传 `cardContentHeightForB`）——spine 节点与卡片 ui_Icon 同 pivot(0.5,0)，尺寸键 scale;pos 同乘「预览框高/卡片标准容器高」系数还原小卡/大卡显示效果（直接套不乘系数会被 RectMask2D 裁光）；预览区 = prefab Details 下 `TransformPreviewContent`（ShowArea/UIShowArea 各含标签+spine 节点，spine 套在 ShowRect→ShowRectContent 两层 RectMask2D 裁切容器内，超出 230x240 框部分被裁切），详见 ui-popup agent「UIPopupItemInfo 结构」。
- **配置行**：excel_items_info id=200003（item_type=19、num_max=99、icon_res=`Item_Potion_2`、name=200003）保留；原 id=200002 内置幻化药行已删除（幻化药全部由 Mod 提供，图标统一复用内置 `Item_Potion_1`，位于 Assets/LoadResources/Textures/Items/ 进 AtlasForItems 图集）。**num_max=99 可堆叠（2026-10-08 起）**：消耗走 `UserDataBean.RemoveBackpackItem(itemData, num)` 递减重载（itemNum 扣减、≤0 才整 Bean 移除；无参重载仍整 Bean 移除，幻化药 num_max=1 不受影响）。**获取途径**=征服通关领奖选中幻化药时附赠 1 瓶（`UIRewardSelect.GrantRewardItemToBackpack` 统一入账入口，id 版本 AddBackpackItem 堆叠合并 + Toast 61025「额外获得幻原药×1」，详见 fight-reward-system）。excel_language ItemsInfo sheet 的 200002 道具名行已同步删除（200003 保留，12 语种）、UIText sheet 加 61018（幻化确认）/61019（幻原确认）/61020（无幻化拦截）/61021（配置异常拦截）/61022（预览标签「战斗形象」）/61023（预览标签「详情形象」）/61025（附赠幻原药 Toast）。

## GM 成长药水（升级/降级/升阶/降阶）

GM 调试成长消耗品（2026-10 新增），**仅普通魔物可用**（选中魔王时背包列表隐藏，使用入口再兜底拦截）。只有 4 个 `ItemTypeEnum`：升级=91、降级=92、升阶=93、降阶=94；升级档位道具 id=200004(+1) 与 200008~200016(+2~+10)，降级档位 id=200005(-1) 与 200017~200025(-2~-10)，升/降阶固定 200006/200007。配置均为 `num_max=999` 可堆叠。`reward_rarity`/`source` 留空，不进入征服奖励池。

- `ItemsInfo.icon_res` 填写默认 Items 图集中的 Sprite 名。升级图标为 `Item_Potion_LevelUp_01` 至 `Item_Potion_LevelUp_10`（翡翠绿），降级图标为 `Item_Potion_LevelDown_01` 至 `Item_Potion_LevelDown_10`（朱红），药液均按档位由浅入深。升阶使用金色 `Item_Potion_RarityUp`，降阶使用钴蓝 `Item_Potion_RarityDown`。PNG 放在 `Assets/LoadResources/Textures/Items/`，导入为单 Sprite，PPU 为 16。
- **等级档位配置**：多级升级/降级药水不新增 ItemTypeEnum，统一复用 91/92；`ItemsInfo.other_data` 写 `level_delta:N`（空/非法配置由 `ItemsInfoBeanPartial.GetLevelPotionDelta()` 兜底为 1）。
- **使用分流**：`UICreatureManager.UseOrEquipItem` 4 分支分别进 `UseLevelUpPotionItem` / `UseLevelDownPotionItem` / `UseRarityUpPotionItem` / `UseRarityDownPotionItem`；确认/拦截文案为 UIText 61026~61035（12 语种，61034/61035 是多级确认框）。
- **升级药水**：满级 Toast 61030；确认后先仅在内存中 `RemoveBackpackItem(itemData, 1)` + `creatureData.UpLevelForPotion(levelDelta)`（逐级调 `UpLevelForSacrifice()` 并累计各级 `attribute_point`，到满级自动停止），再打开 `UICreatureAddAttribute`；加点确认回调统一 `SaveUserData()` 并重开 `UICreatureManager`。道具消耗、升级、加点处于同一“未确认不落盘”原子窗口，加点界面强退则全部不写盘。
- **降级药水**：0 级 Toast 61031；确认后 `creatureData.DownLevelForPotion(levelDelta)`（逐级降 1 级、清经验、按**当时等级** `LevelInfo.attribute_point` 调 `CreatureAttributeBean.RemoveRandomAttributeForLevelUp` 随机回退升级加点，到 0 级自动停止）→ 消耗 1 → 立即落盘；刷新详情/卡片列表/献祭按钮/背包列表。
- **升阶药水**。`!CanUpRarity()`（L 或配置不可进阶）使用提示 61032。确认后 `creatureData.UpRarityForPotion()` 升一档。升到 R/SR/SSR 时通过 `BuffUtil.CreateRandomRarityBuff(rarity)` 从新档位完整奖池抽取一条，升到 UR/L 时只升稀有度。消耗 1 个道具后立即落盘。
- **降阶药水**：`!CanDownRarity()`（N）Toast 61033；确认后 `creatureData.DownRarity(GetRarityValue()-1)`，移除 `dicRarityBuff` 中高于新档位的 BUFF（与终焉议会降稀有度共用同一算法）→ 消耗 1 → 立即落盘。
- **可见性**：`UIViewItemBackpackList.FilterItems` 把 Juice 与 4 个 GM 药水类型归为“普通魔物成长消耗品”，均需 `!creatureData.IsDemonLord()`；幻化药/幻原药仍所有生物含魔王可见。

## 背包管理

```csharp
UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();

// 添加道具到背包
userData.AddBackpackItem(new ItemBean(itemId, num));
userData.AddBackpackItem(itemBean);

// 移除道具
userData.RemoveBackpackItem(itemBean);        // 整 Bean 移除（不堆叠道具用）
userData.RemoveBackpackItem(itemBean, num);   // 按数量递减，≤0 才移除（num_max>1 堆叠消耗品用，如幻原药）

// 访问背包(列表已包裹进 UserBackpackItemsBean，经访问器取列表)
List<ItemBean> backpack = userData.GetUserBackpackItemsData().listBackpackItems;
```

## 道具随机属性系统

道具创建时可生成随机属性，基于品质等级：

```csharp
ItemBean item = new ItemBean(itemId, num, rarity: 3, userType: 0);
item.InitRandomAttributeForCreate(addNum: 1);

// 获取属性
float hpBonus = item.GetAttribute(CreatureAttributeTypeEnum.HP);
```

属性加成规则:
- `userType=0` (默认): 随机 HP/DR/ATK/ASPD
- `userType=1` (魔王专属): 随机 MSPD/MP/MPF/ATK（MPR 暂未开放）
- 属性条数 = 品质等级 (rarity)

## 武器攻击模式配置

武器攻击模式通过 `attack_mode_data` 字段配置（`&` 分隔键值对、`:` 分键值）:

```
ShowSprite:icon_name&VertexRotateAxis:0,0,-1&VertexRotateSpeed:10&StartPosition:0,0,0&StartSize:1&StartRotate:0,0,180
```

字段说明:
- `ShowSprite` - 攻击特效精灵
- `VertexRotateAxis` - 模型旋转轴
- `VertexRotateSpeed` - 模型旋转速度
- `UVRotateSpeed` - UV旋转速度
- `StartPosition` - 初始位置偏移
- `StartSize` - 初始大小（DSP 逐实例缩放：sprite 面片类走实例矩阵；火球/冰球 billboard shader 的世界空间展开碰不到矩阵，由渲染器灌逐实例 `_InstanceScale` 乘进 shader）
- `StartRotate` - 初始角度

> `HandleItemsInfoAttackModeData`([ItemsInfoBeanPartial.cs](Assets/Scripts/Bean/MVC/Game/ItemsInfoBeanPartial.cs)) 处理上表：`StartSize`/`StartRotate`/`VertexRotateSpeed`/`VertexRotateAxis` 现为**双写**——除写 `spriteRenderer`/material(现有渲染)外，还写 `BaseAttackMode` 的 per-instance 字段(`visualScale`/`visualStartAngle`/`spinSpeed`/`spinAxis`)供 DSP 批量渲染(AttackModeInstanceRenderer)。`ShowSprite`(换贴图)尚未迁 DSP。详见 attack-mode-system skill「弹道批量渲染」。

## 常用代码模板

### 创建带品质的装备

```csharp
public ItemBean CreateEquipment(long itemId, int rarity)
{
    var item = new ItemBean(itemId, 1, rarity);
    item.InitRandomAttributeForCreate(1);
    return item;
}
```

### 筛选背包道具

```csharp
// 按类型筛选
List<ItemBean> hats = userData.GetUserBackpackItemsData().listBackpackItems
    .Where(item => item.GetItemType() == ItemTypeEnum.Hat)
    .ToList();

// 按品质筛选
List<ItemBean> rareItems = userData.GetUserBackpackItemsData().listBackpackItems
    .Where(item => item.rarity >= (int)RarityEnum.SR)
    .ToList();
```

### 空列表提示

`UIViewItemBackpackList` 含一个 `UIViewNullText`（挂 `UITextLanguageView`+`TextMeshProUGUI`）。`SetData` 末尾调用 `RefreshNullText()`：过滤后 `listFilterItems` 为空时显示「没有相关道具」（UIText **2000015**），非空则隐藏。`textId` 在代码里设置（非 prefab 写死）。生物卡片列表 `UIViewCreatureCardList` 同理，空时显示「没有相关魔物」（UIText **2000016**）。

### 排序筛选弹窗（含道具类型筛选）

`UIViewItemBackpackList` 的排序按钮走通用 [order-filter-system](../order-filter-system/SKILL.md)（`UIHandler.ShowDialogOrderFilter`）。道具列表开放 **名字模糊 + 稀有度多选**；**当有生物上下文**（`creatureData` 非空，如生物管理界面 `UICreatureManager`）时额外开放 **道具类型多选**（`OrderFilterTypeEnum.ItemType`），选项即该魔物的 `GetEquipItemsType()`（预制预留 5 项，可装备类型 <5 隐藏多余项）；无生物上下文（如 `UIDialogSelectItem`）不显示该维度。均为「命中即置顶」语义（`OrderFilterResultBean.MatchName/MatchRarity/MatchItemType`），**不删行**、次按稀有度倒序。

### 装备比较

```csharp
public bool IsBetterEquipment(ItemBean newItem, ItemBean currentItem)
{
    if (currentItem == null) return true;
    if (newItem.rarity > currentItem.rarity) return true;
    // 自定义比较逻辑...
    return false;
}
```

## 道具项 UI 基类（UIViewItem）

道具格 UI 统一在 `Assets/Scripts/Component/UI/Common/Item/`，采用继承：

```
UIViewItem (基类 : BaseUIView)         公共 itemData + SetData/SetIcon/SetNum/SetItemBG/SetItemPopup/OnClickForButton
├── UIViewItemEquip   : UIViewItem     装备槽位：itemTypeEnum + SetData(ItemTypeEnum)，空槽位重写 SetIcon/SetItemPopup 显部位图标/名
└── UIViewItemBackpack : UIViewItem    背包格：creatureData + SetData(item,creature)；右键经 ui_UIViewItem 的 PopupButtonCommonView 转发（Awake AddListenerForRightClick → EventForRightClick 触发 UIViewItemBackpack_OnRightClickSelect）
```

关键约定（改动这块务必遵守）：

- **自动绑定靠嵌套预制体**：`UIViewItem.prefab` 被嵌套进 Equip/Backpack 两个 prefab（命名 `UIViewItem`）。`AutoLinkUI` 递归按子物体名绑定，子类反射继承基类 `ui_*` 字段（`ui_ItemIcon`/`ui_ItemNum`/`ui_UIViewItem` popup），从嵌套预制体里取到引用。**嵌套物体名 `UIViewItem`/`ItemIcon`/`ItemNum` 不能改**。
- **点击按钮判定**：基类 `OnClickForButton` 用 `viewButton.gameObject == ui_UIViewItem.gameObject` 判定（按钮与 popup 同物体）。
- **`OnClickForSelect` 必须留在子类**：消费方用 `RegisterEvent<UIViewItemEquip>`/`<UIViewItemBackpack>` 按具体类型订阅，`TriggerEvent(..., this)` 的 `this` 必须是具体子类，不能上提到基类。
- **数量背景**：基类 Component 无 `ui_ItemNumBg`，`SetNum` 用 `ui_ItemNum.transform.parent`（即 ItemNumBg）开关。
- **`SetData` 刷新语义（2026-10-22 修复）**：同一 `ItemBean` 引用也**必须重刷数量**——消耗品栈消耗后 Bean 引用不变而 `itemNum` 变化（如升级药水 999→998），旧实现「同引用整段 return」会让 `SetNum` 被跳过、数量文本停在旧值。现为 `SetNum` 每次必调，`SetIcon`/`SetItemBG`/`SetItemPopup` 仅换道具（引用不同）时刷新，既修 bug 又保留图标/弹窗去重性能。
- **稀有度底框**：基类含 `ui_ItemBG`（Image），`SetData` 里调 `SetItemBG(itemData)` 按稀有度上色——取 `RarityInfoCfg.GetItemData(itemData.rarity).ui_board_color_item`（道具专用**单色**，非 `ui_board_color` 逗号渐变）经 `ColorUtil.ParseHtmlString` 解析；`itemData==null`（空槽位）或缺配置回退 `Color.white`。`ui_ItemBG` 为 `null`（旧 prefab 未接）时直接跳过，向后兼容。
- **⚠️ 不要对子类 prefab 重跑 UI 自动生成工具**：工具不感知继承，会重生成 `UIViewItemEquipComponent`/`BackpackComponent` 带回 `ui_ItemIcon` 等公共字段，与基类字段重名隐藏。子类字段一律走继承（这两个 Component 文件已删除）。

### 道具选项通用控件（UIViewItemSelect）

`Assets/Scripts/Component/UI/Common/ItemSelect/`（prefab `Assets/Resources/UI/Common/UIViewItemSelect.prefab`）：右键/点击道具时弹出的操作选项，含送礼(Gift)/丢弃(Delete)/装备(Equip)三个按钮（按钮 prefab `UIViewItemSelectChild.prefab`，文本多语言：赠送 1002001 / 丢弃 1002002 / 装备 1002003）。

- **显隐由回调决定**：`SetData(Action<ItemBean> actionForGift = null, actionForDelete = null, actionForEquip = null)`——传入回调的按钮显示、为空隐藏，业务逻辑全由使用方在各自回调里处理。
- **弹出/关闭**：`ShowSelect(itemData, targetTF)` 记录选中道具（`selectItem`）并把选项列表（`ui_SelectList`）用 `UGUIUtil.GetRootPos` 定位到目标道具处；根节点是全屏透明背景按钮，点击任意处 `CloseSelect()`；点选项按钮先关闭再回调（回传点击时的 selectItem）。
- **使用方**：`UIDialogSelectItem`（`InitItemSelect` 按 `DialogSelectItemBean` 回调判空包装下发，议会送礼只传 gift → 只显示「赠送」）；`UICreatureManager`（`OpenUI` 里 `SetData(actionForEquip, actionForDelete)` 只显示装备+丢弃；右键背包道具弹出；装备与左键共用 `UseOrEquipItem`，丢弃弹确认框 textId 1002004「是否要丢弃该道具？」确定后 `RemoveBackpackItem`+`SaveUserData`+`InitBackpackItemsData`）。
- **嵌入注意**：父 UI 的 Awake `RegisterButtons` 会把控件内按钮一并注册到父 `OnClickForButton`（父不处理这些按钮即空操作无害），控件自身 Awake 也注册到自身 `OnClickForButton`，两个监听并存互不干扰；父 UI 关闭再打开时子物体激活状态会残留，`CloseUI` 需显式 `CloseSelect()` 收口。
- **右键来源**：`UIViewItemBackpack` 在 Awake 里对 `ui_UIViewItem` 的 `PopupButtonCommonView` `AddListenerForRightClick(EventForRightClick)` 触发右键事件。⚠️ 右键**不能**在背包格根节点实现 `IPointerClickHandler`——点击事件冒泡到 Button 所在物体（`UIViewItem` 子物体）即被吞掉（Button 只响应左键），必须与 Button 同物体接收，`PopupButtonCommonView.OnPointerClick` 正是为此挂在 Button 旁。

## 相关事件

```csharp
// 背包道具变化
EventHandler.Instance.TriggerEvent(EventsInfo.Backpack_Item_Change);

// 道具点击（按具体子类类型订阅）
EventsInfo.UIViewItemBackpack_OnClickSelect   // RegisterEvent<UIViewItemBackpack>
EventsInfo.UIViewItemBackpack_OnRightClickSelect   // 背包道具右键点击（RegisterEvent<UIViewItemBackpack>，如 UICreatureManager 右键弹 UIViewItemSelect）
EventsInfo.UIViewItemEquip_OnClickSelect      // RegisterEvent<UIViewItemEquip>
```

## 文件位置速查

| 功能 | 文件路径 |
|------|----------|
| 道具枚举 | `Assets/Scripts/Enums/ItemsEnum.cs` |
| 道具数据Bean | `Assets/Scripts/Bean/Game/ItemBean.cs` |
| 道具配置Bean | `Assets/Scripts/Bean/MVC/Game/ItemsInfoBean.cs` |
| 道具类型配置 | `Assets/Scripts/Bean/MVC/Game/ItemsTypeBean.cs` |
| 道具工具类 | `Assets/Scripts/Utils/ItemsUtil.cs` |
| 背包管理 | `Assets/Scripts/Bean/MVC/UserDataBean.cs` |
| 生物装备 | `Assets/Scripts/Bean/Game/CreatureBean.cs` |
| 幻化形象解析 | `Assets/Scripts/Bean/Game/CreatureBeanPartial.cs`（`GetTransformSpineRes`） |
| 道具项UI(基类/装备/背包) | `Assets/Scripts/Component/UI/Common/Item/` |
| UI背包列表组件 | `Assets/Scripts/Component/UI/Common/Backpack/` |
| 道具预览编辑器 | `Assets/Editor/ItemPreviewEditorWindow.cs` + `.Items/.Creature/.Preview` partial（非 Play 只读、七槽搭配、Spine 全动画） |
