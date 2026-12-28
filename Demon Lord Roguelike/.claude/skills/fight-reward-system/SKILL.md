---
name: fight-reward-system
description: Demon Lord Roguelike 游戏的战斗结算奖励系统开发指南。使用此SKILL当需要创建或修改战斗结束后的奖励逻辑，包括战斗结算面板(UIFightSettlement 伤害/击杀/受伤/经验排行榜)、BOSS通关领奖界面(UIRewardSelect 宝箱选择)、奖励生成规则(RewardSelectBean 装备/魔晶)、敌人死亡水晶掉落(FightCreatureEntity.DropCrystal)、战斗统计记录(FightRecordsBean)、奖励入账与存档链路、各战斗模式(征服/终焉议会/测试/挑战100勇士/无尽)结算差异、征服奖励配置(reward_crystal/reward_equip_rarity/drop_crystal)、挑战100勇士奖励配置(全手动开箱/装备池空则全魔晶/BOSS挑战奖励翻倍:装备3箱→6件·魔晶单箱x2/逐难度对齐字段按冻结难度取档)、装备属性加点数量由稀有度配置表(RarityInfo.equip_attribute_add)决定等。
watched_files:
  - Assets/Scripts/Component/UI/Game/FightSettlement/
  - Assets/Scripts/Component/UI/Game/RewardSelect/
  - Assets/Scripts/Bean/Game/RewardSelectBean.cs
  - Assets/Scripts/Bean/Game/FightRecordsBean.cs
  - Assets/Scripts/Bean/Game/FightDropCrystalBean.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBeanPartial.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeChallengeHundredInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeChallengeHundredInfoBeanPartial.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBeanPartial.cs
---

# 战斗结算奖励系统开发指南

## 核心概念

战斗结束后的"奖励"由**两条完全独立**的通道组成，分析和修改时必须先分清：

| 通道 | 触发时机 | 内容 | 入账方式 |
|------|---------|------|---------|
| **A. 战斗内即时掉落** | 敌人死亡（每关都有） | 水晶 Crystal | 实时拾取直接入账 |
| **B. 结算后领奖界面** | "征服模式 BOSS 关通关" 或 "挑战100勇士胜利" | 装备 + 魔晶 | 征服：首箱保底自动开启即入账 + 玩家从剩余宝箱选择；挑战100勇士：3箱3抽全手动选择入账 |

> **最关键的一点**：结算面板 `UIFightSettlement` 本身**不发任何奖励**，它只是战斗过程统计的可排序排行榜（伤害/击杀/受伤/治疗/受疗/经验）。真正的发奖逻辑在 `UIRewardSelect` + `RewardSelectBean`。

> **结算行的生物卡片**：`UIViewFightSettlementItem` 预制体内嵌完整 `UIViewCreatureCardItem`（x=-508, scale 1.2），由 `SetCardData(creatureData)` → 卡片自身 `SetData(creatureData, CardUseStateEnum.Show)` 驱动，表现与其他场景卡片完全一致（图标/稀有度/等级/MP/职业图标 + 悬浮弹 `UIPopupCreatureCardDetails`）。名字仍用结算行自己的 `ui_Name_TextMeshProUGUI`（Details/Name 节点）——**字段名不能改成 `ui_Name`**，否则与卡片内部 "Name" 节点撞名，AutoLinkUI 会优先绑到卡片里那个（且在默认隐藏的 NameBg 下），行内名字就不显示了。

> **预览即实领（传送门预生成奖励）**：B 通道的奖励**不是通关时才现生成**，而是在**创建传送门时按难度预生成并冻结**，存到 `GameWorldDifficultyRandomBean.listReward`（详见 `conquer-system`）。传送门详情 `UIPopupPortalDetails` 只展示其中**首箱保底奖励**（`listReward[0]`），通关 BOSS 领奖时**直接消费同一份**（`gameWorldInfoRandomData.GetDifficultyReward(difficulty)`），保证"预览所见 = 实际所领"。`RewardSelectBean` 退化为奖励生成的**单一真实源**：既被传送门预生成调用，也被通关领奖复用，规则完全一致。

## 系统架构

```
战斗结算状态 (GameStateEnum.Settlement)
    │
    ├─ GameFightLogicConquer.HandleForChangeGameStateSettlement
    │     ├─ 失败           → 弹结算UI → Next → 直接返回基地（无奖励）
    │     ├─ 非BOSS关胜利   → 不弹结算UI，直接弹 UIFightAbyssalBlessing（深渊馈赠）
    │     └─ BOSS关胜利     → 弹结算UI → Next → 弹 UIRewardSelect 领奖
    │
    ├─ GameFightLogicDoomCouncil → 弹结算UI(展示投票) → SaveUserData → 返回基地（无领奖）
    │
    ├─ GameFightLogicTest → 弹结算UI → Next 重启战斗（不发奖不存档）
    │
    ├─ GameFightLogicChallengeHundred.HandleForChangeGameStateSettlement（单关100只怪）
    │     ├─ 胜利 → 发阵容经验(行 reward_exp) → 弹结算UI → Next → 弹 UIRewardSelect（3箱3抽全手动开箱，无首箱保底）
    │     └─ 失败 → 弹结算UI → Next → 直接返回基地（无奖励）；不发成就、无关卡间深渊馈赠（胜利通关声望受研究门控，见下「声望」）
    │     └─ 收尾（仅赢/输结算）→ ConsumeCurrentPortalWorld()：只移除该100勇士传送门世界，下次打开传送门UI按缺口补生成新世界，不回满刷新次数、不全清地图；中途放弃保留世界
    │
    └─ GameFightLogicInfinite（无尽模式：进攻队列耗尽自动续下一轮永不胜利，魔王死亡即失败）
          └─ 失败 → 弹结算UI（仅战绩排行榜）→ Next=退出 → 直接返回基地（无宝箱/经验/声望/成就；魔晶战斗中即时入账，退出时统一落盘）
          └─ 收尾 → ConsumeCurrentPortalWorld()：无尽世界只能挑战一次，输赢/ESC「结束战斗」中途放弃都只移除该世界并补生成新世界，不回满刷新次数

UIFightSettlement (结算排行榜，只展示)
    │  数据源: FightBean.fightRecordsData (FightRecordsBean)
    │  6 维度展示: 伤害 / 击杀 / 受伤 / 治疗(输出治疗量) / 受疗(接收治疗量) / 经验
    │  （排序当前仍只接通 4 维: 伤害/击杀/受伤/经验，治疗/受疗只展示进度条未接 OrderFilter）
    │
RewardSelectBean (奖励生成单一真实源)
    │  生成规则统一吃 FightTypeConquerInfoBean(不再吃 FightBean)
    │  通关领奖: InitDataForReward(预生成基础奖励, conquerInfo, 额外件数) → listReward
    │  传送门预生成/预览: CreateRewardListForConquer(conquerInfo) → List<ItemBean>
    │  挑战100勇士预生成/预览: CreateRewardListForChallengeHundred(challengeHundredInfo) → 固定3箱
    │     (装备池空=3箱全魔晶/否则3箱全装备; 装备生成走抽取出的 CreateItemEquipCore/CreateItemCrystalCore)
    │
UIRewardSelect (领奖界面)
    │  3D 宝箱场景 ScenePrefabForRewardSelect，射线点击选择
    │  选中 → GrantRewardItemToBackpack(userData, itemData) 统一入账
    │    (幻化药 TransformPotion=18 入账时附赠1瓶幻原药 RestorePotion=200003 + Toast 61025)
```

## 数据结构

### FightRecordsBean（战斗统计记录）
挂在 `FightBean.fightRecordsData`，记录整场战斗的统计：
- `totalAddExp` / `totalDamageForDef` / `totalKillNumForDef` 等总量
- `dicRecordsCreatureData: Dictionary<string, FightRecordsCreatureBean>` 每个生物一条
- 写入方法：`AddCreatureExp` / `AddCreatureRegainHP` 等（均通过 `GetRecordsForCreatureData(id, true)` 取或建记录）

### FightRecordsCreatureBean（单生物记录）
- `damage` 造成伤害 / `killNum` 杀敌 / `damageReceived` 受伤 / `exp` 经验
- `regainHP` 输出治疗量(治疗别人) / `regainHPReceived` 接收治疗量(被别人治疗) / `regainDR/regainDRReceived` 护甲恢复
- 总量字段：`totalRegainHPForDef`（输出治疗总量，结算"治疗"进度条 max）/ `totalRegainHPReceivedForDef`（接收治疗总量，结算"受疗"进度条 max）

### RewardSelectBean（奖励数据 + 生成逻辑，奖励生成单一真实源）
- `listReward: List<ItemBean>` 生成的奖励物品列表
- `selectNum / selectNumMax` 已选/可选次数
- `createItemNum`（默认4：第1件=首箱保底位；装备池已解锁时其余位置随机1件升级为装备位，默认构成=2装备+2魔晶）/ `createEquipNum`（默认1）/ `createEquipDemonLordRate`（默认0.1）
- `isAutoOpenFirstBox`（默认 true=征服首箱保底自动开行为；挑战100勇士置 false=3箱3抽全手动，跳过 AutoOpenFirstRewardBox）
- **API（全部以 `FightTypeConquerInfoBean` 为奖励配置源，私有 `CreateItemEquip`/`CreateItemCrystal`/`InitRewardList` 均吃 `conquerInfo` 不再吃 `FightBean`）**：
  - `InitData(FightBean fightData, RewardSelectTestData testData = null)`：原签名不变。内部从 `(fightData as FightBeanForConquer)?.fightTypeConquerInfo` 取 `conquerInfo`；测试模式 `InitData(null, testData)` 行为不变。
  - `InitData(FightTypeConquerInfoBean conquerInfo)`：由征服配置直接生成（传送门预生成/预览用，与通关领奖同规则）。
  - `static List<ItemBean> CreateRewardListForConquer(FightTypeConquerInfoBean conquerInfo)`：生成一份奖励列表（传送门创建时预生成奖励即调此）。
  - `static List<ItemBean> CreateRewardListForConquerAllEquip(FightTypeConquerInfoBean conquerInfo, bool isAllDemonLord = false)`：生成一份**全装备**奖励列表（`createEquipNum = createItemNum`，稀有度/解锁池/兜底魔晶等同规则；`isAllDemonLord=true` 时 `createEquipDemonLordRate` 拉满=**全魔王专属**）——终焉议会「想要更多装备/魔王装备」议案生效时通关领奖调此（见 [`doom-council-system`](../doom-council-system/SKILL.md)）。
  - `static List<ItemBean> CreateRewardListForChallengeHundred(FightTypeChallengeHundredInfoBean challengeHundredInfo, int difficultyLevel)`：**挑战100勇士**奖励列表（固定 3 箱，`createItemNum=selectNumMax=3`）：装备池（`GetUnlockCreatureModelIdsForEquip()`）为空=**3箱全魔晶**（`行.GetRandomRewardCrystal(difficultyLevel)`），否则**3箱全装备**（稀有度=行 `reward_equip_rarity` 按该难度取档，加点数仍由 `RarityInfo.equip_attribute_add` 决定，魔王专属 10% 沿用默认 `createEquipDemonLordRate`）——传送门生成时**逐难度**预生成冻结（`GameWorldInfoRandomBean.SetRandomDataForChallengeHundred` → `listChallengeHundredRandom`），通关领奖按本场冻结难度消费同一份（`GetChallengeHundredReward(difficultyLevel)`）。
  - **核心方法抽取（2026-09，征服零行为变化）**：原私有 `CreateItemEquip`/`CreateItemCrystal` 的生成主体抽为 `CreateItemEquipCore(rarityItem, addAttribute, userType, unlockCreatureModelIds, getFallbackCrystalNum回调)` / `CreateItemCrystalCore(itemCrystalNum)` / `static GetFallbackCrystalNum(conquerInfo, testData)`；原方法保留签名转调 Core。挑战100勇士直接复用 Core（兜底魔晶回调=`行.GetRandomRewardCrystal()`），不复用征服外壳。
  - `InitDataForReward(List<ItemBean> baseReward, FightTypeConquerInfoBean conquerInfo, int extraItemNum)`：用预生成的 `baseReward` 充当 `listReward`（预览=实领），**先兜底清洗：配置已失效的道具（如来源道具所属 Mod 被移除）回退为魔晶并 LogWarning**；`baseReward` 为空则容错按 `conquerInfo` 即时生成；其后按 `extraItemNum` 追加装备道具（深渊馈赠「奖励多多」，`CreateItemEquip` 与首件同规则、生成不出装备时兜底魔晶）。**通关领奖走此入口。**
  - `static int GetConquerEquipPoolSign()` / `static List<long> GetUnlockCreatureModelIdsForEquip()`：装备奖励池「解锁签名」= 可生成装备的已解锁生物模型数量。解锁新魔物掉落（生物分支 `EquipReward*` 研究）后签名变化，传送门预生成奖励据此判定是否需重新生成。
  - `static ItemBean EquipUtil.CreateEquipItemForReward(long itemId, int rarity, int userType = 0, int addAttributeOverride = -1)`：**征服奖励场景的装备生成封装**（在 `Assets/Scripts/Utils/EquipUtil.cs`，底层收口核心 `CreateEquipItem`；NPC随机装备/GM测试另有 `CreateEquipItemForNpc`/`CreateEquipItemForTest` 场景封装）。按指定 `itemId`+`rarity` 生成一个装备道具，属性条数=品质、每条加点数取 `addAttributeOverride`（`<0` 时按 `RarityInfoCfg.GetItemData(rarity).equip_attribute_add`）。私有 `CreateItemEquip` 复用它（传入已算好的 `addAttribute`/`userType`，行为不变）。

### RewardSelectTestData（测试模式参数）
仅测试模式（`fightData == null`）使用：`rarity / addAttribute / crystalNum / createEquipNum / createItemNum / selectNumMax / createEquipDemonLordRate`。

## 奖励生成规则（RewardSelectBean，单一真实源）

> `RewardSelectBean` 现为奖励生成的**单一真实源**：传送门创建时预生成、传送门详情预览、通关 BOSS 领奖三处共用同一套规则（私有 `CreateItemEquip`/`CreateItemCrystal`/`InitRewardList` 统一吃 `FightTypeConquerInfoBean`）。

```
InitRewardList(conquerInfo, testData)   // 各 InitData* 入口最终都收口到这里
  1. GetUnlockCreatureModelIdsForEquip()：取已解锁生物，过滤掉无对应装备道具的生物
  2. （测试入口 InitData(null,testData) 先用 testData 覆盖数量参数）
  3. PlanRewardSlotTypes(unlockCreatureModelIds) 规划各位置类型：
       前 createEquipNum 个=保底装备位；装备池非空且还有魔晶位时，随机 1 个魔晶位升级为装备位（隐藏装备箱）
  4. for i in createItemNum:
       装备位: CreateItemEquip(conquerInfo, ...)   // 第1件=首箱保底位(已解锁装备=装备/未解锁回退魔晶)
       魔晶位: CreateItemCrystal(conquerInfo, ...)，索引记入 crystalSlotIndices
  5. ReplaceCrystalSlotBySourceItem(conquerInfo, crystalSlotIndices)  // 来源道具替换(见下)
```

**来源道具替换（source=征服模式奖励）**：`ReplaceCrystalSlotBySourceItem(conquerInfo, crystalSlotIndices)` 在基础奖励生成后执行——候选池 `GetConquerSourceItemPool()` = 道具表 `source` 列含 `ItemSourceEnum.ConquerReward`(1) 且**非装备**的道具（`ItemsInfoBeanPartial.HasSource`/`IsEquipType`，Mod 道具天然入池，如 AeonsEchoSpine 341 个幻化药全配 `source="1"`）。池非空且有魔晶位（`crystalSlotIndices` 非空——生成时逐位记录的实际魔晶索引，保底/升级装备位不在其中）时，**随机一个魔晶位**替换为池内随机道具（`new ItemBean(id, 1)`）；无候选/无魔晶位（终焉议会全装备议案）/测试模式（conquerInfo=null）不替换。**仅征服奖励生效**（传送门预生成与通关领奖同走 InitRewardList，预览=实领保持一致；替换只发生在可选魔晶位，首箱保底位与升级装备位不动，故传送门气泡预览的首箱展示不受影响）。字段/枚举详见 [item-system](../item-system/SKILL.md)「source 道具来源白名单」。

**通关领奖消费链（预览即实领）**：`GameFightLogicConquer.ActionForUIFightSettlementNext`（BOSS 关）→ `baseReward = gameWorldInfoRandomData.GetDifficultyReward(difficultyLevel)`（取传送门预生成并冻结的奖励）→ `rewardSelectData.InitDataForReward(baseReward, fightTypeConquerInfo, rewardAddItemNum)`。其中：
- 终焉议会「想要更多装备/魔王装备」议案在列时，`baseReward` 先被替换为 `CreateRewardListForConquerAllEquip(...)` 重生成的全装备列表——**仅影响实领，传送门预览不同步**。判定顺序：先 `HasDoomCouncilMoreDemonLordEquip()`（全魔王，`isAllDemonLord: true` 且该次领奖 `createEquipDemonLordRate=1` 让「奖励多多」追加件也全魔王），否则 `HasDoomCouncilMoreEquip()`（全装备）。
- `baseReward` 直接成为 `listReward`，与传送门详情 `UIPopupPortalDetails` 预览的是同一份。
- 深渊馈赠「奖励多多」额外件数 `rewardAddItemNum` 在基础奖励**之后**追加（追加内容为装备道具，与首件同规则、生成不出装备时兜底魔晶）。
- 再 `selectNumMax += rewardAddSelectNum`（「再来一瓶」），并钳制 `selectNumMax = Min(selectNumMax, listReward.Count - 1)`（首箱保底自动开启不占选择次数，可开宝箱数=总数-1）。

### 装备生成 CreateItemEquip
- 随机挑一个解锁生物 → 取该生物的随机装备道具（无道具则容错改生成魔晶）
- **正常模式**：品质 `rarityItem = fightTypeConquerInfo.reward_equip_rarity`，属性加点数量 `addAttribute = RarityInfoCfg.GetItemData(rarityItem).equip_attribute_add`（由稀有度配置表决定，征服表只控制出什么稀有度）；按 `createEquipDemonLordRate` 概率设为魔王专属 `ItemUserTypeEnum.DemonLord`
- **测试模式**：用 `testData.rarity / addAttribute / createEquipDemonLordRate`
- ⚠️ **道具稀有度白名单过滤（reward_rarity）**：现流程**先**算好目标 `rarityItem`，**再**按道具的 `ItemsInfoBean.IsMatchRewardRarity(rarityItem)` 过滤生物装备池——道具 `reward_rarity` 配了(如 `5,6`)就只在对应稀有度奖励里出现，空=全稀有度适配。过滤后池为空则回退发魔晶（与"无相关道具"一致）。字段/编辑器详见 [item-system](../item-system/SKILL.md)。这也是取随机道具的时机**从"先取件再定稀有度"调整为"先定稀有度再过滤取件"**的原因。
- ⚠️ **已解锁孕育职业可用性过滤（2026-10，推翻 2026-07"纯种族级门控"决议）**：**通用装备**（非魔王专属）在同一过滤循环里再经 `IsEquipUsableByAnyCreature(listUnlockGashaponCreature, itemInfo)` 过滤——道具必须至少能被一个「已解锁可孕育生物」`CanEquipItem`（装备类型+种族模组+武器类型三重匹配）才保留，否则剔除（过滤后为空回退魔晶）。判定集 = `UserUnlockBean.GetUnlockGashaponCreatureInfos()`：`creature_type==GashaponMachine(1)` 且职业研究 `unlock_id` 已解锁（与孕育池 `UIGashaponMachine.StartGashaponMachine` 同口径）。修复问题：人类装备开关解锁后掉出刀盾/大盾/长枪等**敌方专属武器皮肤**（对应生物是 `creature_type=2` 敌人、永远无法孕育，掉了无人能穿）。副作用：职业研究未解锁则其装备不掉（没解锁骷髅法师→不掉骷髅法杖）；一个可孕育职业都没解锁时通用装备全回退魔晶。魔王专属**不叠加**此过滤（仍只按魔王形态过滤）；取不到解锁数据时不过滤（容错保持旧行为）。
- ⚠️ **魔王专属可装备类型过滤**：掷出 `userType == DemonLord` 时，候选池在同一过滤循环里再经 `IsEquipTypeMatchForDemonLord` 过滤——用**魔王当前形态**（`userData.selfCreature.creatureInfo`，转生会换 creatureId 故按当前形态）的 `CanEquipItemType`(装备类型) + `CanEquipWeaponType`(武器类型, `equip_items_weapon_type=0`=全武器) 判定，魔王穿不上的类型(如骷髅魔王的武器)不会掉落；过滤后为空同样回退魔晶。**刻意不校验种族模组(creature_model_id)**：魔王专属呈现为「种族装备+魔王属性池」可跨模组掉落，且各模型掉落需研究解锁，强制模组匹配会让魔王自身模型未解锁时专属掉落静默归零。
- 末尾算好 `rarityItem/userType/addAttribute` 后收口到 `EquipUtil.CreateEquipItemForReward(id, rarityItem, userType, addAttribute)`（奖励场景封装，底层 `CreateEquipItem`：`new ItemBean(id, 1, rarityItem, userType)` → `InitRandomAttributeForCreate(addAttribute)`）——装备生成统一入口在 EquipUtil，NPC随机装备/GM测试走各自的场景封装。

### 魔晶生成 CreateItemCrystal
- 数量 `itemCrystalNum = fightTypeConquerInfo.GetRandomRewardCrystal()`（测试模式用 `testData.crystalNum` 固定值）
- `reward_crystal` 为 **string**：单值 `"200"` 按 200 固定发放；区间 `"100-200"` 在 [100,200] 闭区间随机（**无随机浮动**，200 就是 200；要浮动在 Excel 里自己配区间 `100-200`）。解析走 `FightTypeConquerInfoBeanPartial.ParseRandomRange`（与 `fight_num` 等区间字段同格式）
- `new ItemBean(ItemIdEnum.Crystal, itemCrystalNum)`

## 领奖界面交互（UIRewardSelect）

- `SetData(rewardSelectData, actionForEnd, isClearLastGame)` → **先 `UICommonMask` 淡入遮罩（`TimeMaskFadeIn`=0.3s）盖住屏幕**，遮罩完成后在回调里做全部重活：`WorldHandler.EnterRewardSelectScene(isClearLastGame)` 加载独立领奖场景 → `scenePrefab.InitRewardBox(listReward)` 实例化宝箱并**预热渲染 2 帧**（宝箱/道具/粒子激活但 Animator `speed=0` 停在 Show 第 0 帧，把 shader 编译/实时灯/粒子首次激活开销消化在遮罩下）→ （UI 保持隐藏）→ `EndMask`（`TimeMaskFadeOut`=0.4s）揭开 + 播音效 `sound_reward_6` + `PlayAllBoxShowAnim()` 统一播落地动画（各箱随机 0~0.2s 错峰，`Task.WhenAll` 等全部落地）→ 首箱保底自动开并等开箱播完后才 `SetActive(true)` 显示 UI。这套遮罩+预热流程是为了解决"进入领奖场景卡顿吃掉宝箱落地动画只剩尾帧"的问题，改进入口流程时不要拆掉遮罩或预热，否则卡顿会回归。
  - `isClearLastGame=true`：进入领奖场景前先 `gameLogic.ClearGame()` 卸载上一场战斗场景并清理战斗实体。**征服模式通关 BOSS 与挑战100勇士胜利进领奖都必须传 true**（两处 `ActionForUIFightSettlementNext` 均已传），否则战斗场景不会卸载，会与领奖场景叠加残留；独立测试(LauncherTest)无上一场战斗，保持默认 false。
  - 注意：结算流程里 `ClearGameForSimple()` 只清 AI/BUFF/在途弹道，**不卸载战斗场景**；战斗场景的卸载靠领奖入口的 `isClearLastGame` 或返回基地时的 `ClearWorldData`。
  - 宝箱落地动画链路：`RewardSelectBoxComponent.InitData` 只做数据初始化（图标/数量/藏道具藏箱子）→ `SetPrewarmActive(true)` 预热显隐 → `PlayShowAnim(delay)` 恢复 `speed=1` 播 Show（时长运行时从 Animator 读 `timeBoxShowAnim`）→ 播完放落地音 `sound_hit_6`。
  - **宝箱布局与镜头FOV自适应**：宝箱沿 X 轴居中排开，间距 `ScenePrefabForRewardSelect.SpacingBox=2.5`；宝箱>=6 个时默认镜头 FOV(60) 装不下两侧宝箱（只能看到一半），`InitRewardBox` 生成宝箱后调 `CameraHandler.RefreshRewardSelectCameraFov(halfWidth)` 按几何关系（横向半宽=间距×(n-1)/2+`PaddingBoxHalfWidth=1.0`，tan(hFov/2)=半宽/相机到箱排 z 距离≈6，tan(hFov/2)=tan(vFov/2)×aspect）放大垂直 FOV，只在默认不够装时才放大（遮罩盖住期间完成，玩家不可见）。
  - **首箱保底自动开**：`await PlayAllBoxShowAnim()` 全部落地完成后 `await AutoOpenFirstRewardBox()`——Idle 检查通过才 `await firstBox.OpenBox()` 等开箱动画播完（道具升起落定），随后 `GrantRewardItemToBackpack` 入账并展示道具详情；**不自增 `selectNum`**（保底赠送不占选择次数）。**UI 全程保持隐藏直到首箱开完才 `SetActive(true)` 显示**（此期间点击/跳过被 `activeSelf` 检查屏蔽），玩家在剩余宝箱按 `selectNumMax` 选择。**`isAutoOpenFirstBox=false`（挑战100勇士 3箱3抽）时跳过整个 AutoOpenFirstRewardBox**——无首箱保底、落地动画播完直接显示 UI 全手动开箱，且可开数=总箱数（不套用征服 `selectNumMax=Min(...,Count-1)` 的 -1 钳制，该钳制在 `GameFightLogicConquer` 内只对征服生效）。
- **宝箱输入**分为两条路径。两者均在领奖 UI 显示后生效。
  - 桌面默认由 `InputActionUIEnum.Click` 调用无参 `OnClickForSelectBox()`，使用 `RayUtil.RayToScreenPointForMousePosition`。
  - 安卓及开启触控预览的编辑器在 `Awake` 用 `AndroidHud.Button` 创建透明的 `RewardTouch`，放在现有 UI 后面。此时跳过 `InputActionUIEnum.Click` 分支，避免重复开箱。`AndroidTouchButton` 绑定单个触点并处理输入锁与中断。抬手仍命中该触摸层且整个手势离按下点的最大距离不超过 `Screen.height / 36f` 时，按抬手坐标调用 `RayUtil.RayToScreenPoint`。跳过按钮、对话框和遮罩优先处理输入。
- 两条路径共用 `OnClickForSelectBox(Vector2? touch)`。收起旧详情后向 `LayerInfo.Other` 层投射射线，命中宝箱后由 `scenePrefab.OpenRewardBox` 返回状态。
  - `0` 没有次数 → Toast 提示
  - `1` 打开宝箱 → `GrantRewardItemToBackpack(userData, itemData)` 入账 + `selectNum++` + 展示道具详情
- **入账统一入口 `GrantRewardItemToBackpack`**（2026-10-08 起，首箱保底与手动开箱共用）：`AddBackpackItem(itemData)` 后若入账道具是幻化药（`GetItemType()==ItemTypeEnum.TransformPotion`），附赠 1 瓶幻原药——走 id 版本 `AddBackpackItem((long)ItemIdEnum.RestorePotion, 1)`（可堆叠合并进既有道具堆，上限 num_max=99）+ Toast 61025「额外获得幻原药×1」；幻原药消耗对应走 `RemoveBackpackItem(itemData, 1)` 递减重载（item-system）。
  - `2` 已打开 → 仅展示道具详情
- 点击跳过 `OnClickForSkip`：若还有未选次数先弹确认框 → `OpenAllRewardBoxPreview()` 展示全部宝箱后回调 `actionForEnd`
- 结束开箱节奏（`ScenePrefabForRewardSelect.OpenAllRewardBoxPreview`）：未开的箱子第一个立即打开、之后每个间隔 0.5 秒连续打开（开火即忘，不等单个开箱动画播完，已开的箱子跳过不占间隔），全部触发后固定再等 1 秒才回调 `actionForEnd` 切换场景。间隔在 `OpenAllRewardBoxPreview` 内 `timeOpenInterval` 局部变量调整。
- 开箱粒子上色：宝箱道具下挂有 `Effect_Sparkle_1` 闪耀粒子（`RewardSelectBoxComponent` Awake 时缓存含其所有子粒子），开箱显示道具时（`OpenBoxBase` → `SetSparkleColorByRarity`）按道具稀有度设置粒子 `startColor`（取 `RarityInfo.ui_board_color_item`，与 `UIViewItem` 道具背景同口径，缺配置回退白色）。

## 战斗内水晶掉落（FightCreatureEntity.DropCrystal）

```
生物死亡 → DropCrystal(state)
  → 默认 dropCrystal = 1；按模式分流：
      Conquer          → dropCrystal = conquerFightData.fightTypeConquerInfo.drop_crystal
      ChallengeHundred → dropCrystal = 冻结行 fightTypeChallengeHundredInfo.drop_crystal（战斗数据/冻结行为空则保持默认 1）
      Infinite         → dropCrystal = infiniteFightData.fightTypeConquerInfo.drop_crystal（取同难度征服行，不随轮次变化；数据为空保持默认 1）
  → FightHandler.manager.GetFightDropCrystalBean(dropCrystal, pos)  (记录 dropperCreatureUUId)
  → lifeTime = FightDropCrystalBean.BASE_LIFE_TIME(30) + 研究加成     (魔晶掉落时长研究 DropCrystalLifeTime 每级+5秒)
  → FightHandler.CreateDropCrystal(fightDropCrystal)                (生成可拾取物)
  → 触发 EventsInfo.GameFightLogic_CreatureDeadDropCrystal          (BUFF 可监听追加掉落)
玩家拾取 → userData.AddCrystal(...) 直接入账
```

> 掉落水晶基础存在时长 = `FightDropCrystalBean.BASE_LIFE_TIME`(30秒)，`DropCrystal` 中显式叠加研究加成 `UserUnlockBean.GetUnlockDropCrystalAddLifeTime()`(强化研究 `UnlockEnum.DropCrystalLifeTime`=200200001，每级+5秒，满级6级+30秒)。显式赋值是为了避免对象池复用残留旧时长。

## 入账与存档链路

- 装备/普通道具：`UserDataBean.AddBackpackItem(itemData)`（特殊道具如水晶内部转 `AddCrystal`）
- 水晶：`UserDataBean.AddCrystal(num)`
- 声望（第二货币，与魔晶并列，终焉议会消耗）：`UserDataBean.AddReputation(long)`。**完整通关征服**（打完 BOSS、领奖结束 `ActionForUIRewardSelectEnd`）时由 `GameFightLogicConquer.AddReputationForConquerComplete` 按难度发放，受研究 `UnlockEnum.ConquerReputationReward` 门控：已解锁才 `AddReputation(conquerInfo.GetRewardReputation())`（声望值取征服难度表 `reward_reputation`；≤0 不发放）。在 `EndGameAndReturnToBase` 存档前发放，随存档落盘。声望系统本已存在，此处仅新增获取来源；研究节点见 [`research-system`](../research-system/SKILL.md)。**通关挑战100勇士**（领奖结束 `ActionForUIRewardSelectEnd`）同理由 `GameFightLogicChallengeHundred.AddReputationForChallengeHundredComplete` 发放，受研究 `UnlockEnum.ChallengeHundredReputationReward`(100200011，前置=征服声望研究+100勇士出现概率研究) 门控，声望值取挑战100勇士表逐难度对齐列 `reward_reputation`（`GetRewardReputation(冻结难度)`，当前值=难度等级）。无尽模式不发声望。
- 存档：征服模式统一在 `GameFightLogicConquer.EndGameAndReturnToBase`：
  1. `BuffHandler.manager.ClearAbyssalBlessing()` 清深渊馈赠（单局临时加成）
  2. `GameDataHandler.manager.SaveUserData()` 落盘
  3. `WorldHandler.EnterGameForBaseScene(userData)` 返回基地

## 配置依赖（FightTypeConquerInfoBean）

| 字段 | 含义 |
|------|------|
| `drop_crystal` | 敌人死亡掉落水晶数量（战斗内即时掉落） |
| `reward_crystal` | **string** BOSS 通关领奖魔晶：单值 `"200"` 固定 或 区间 `"100-200"` 随机（Excel 第2行类型行为 string） |
| `reward_equip_rarity` | 领奖装备品质（稀有度）——只决定出什么稀有度，属性加点数量见 `RarityInfo.equip_attribute_add` |
| `reward_exp` | 普通关卡胜利时给出战阵容生物的经验 |
| `reward_exp_boss` | BOSS 关卡胜利时给出战阵容生物的经验 |
| `reward_reputation` | **完整通关声望奖励**：打完 BOSS、领奖结束后按难度给玩家「声望(reputation)」，受研究 `UnlockEnum.ConquerReputationReward` 门控（world_id=1 各难度依次 1~10） |

### 配置依赖（FightTypeChallengeHundredInfoBean，挑战100勇士）

Excel 源表 `excel_fight_type_challenge_hundred_info[战斗-挑战100勇士].xlsx` → `FightTypeChallengeHundredInfo.txt`，取行=当前难度预生成的冻结行id（`GameWorldInfoRandomBean.GetChallengeHundredRandom(难度).challengeHundredRowId`）。与奖励相关的列：

| 字段 | 含义 |
|------|------|
| `drop_crystal` | **string 逐难度对齐**，敌人死亡掉落魔晶（战斗内即时掉落，`GetDropCrystal(冻结难度)` 取档） |
| `reward_crystal` | **string 逐难度对齐**：每档单值/区间 `x-y`，多档与难度列表等长逗号分隔（`GetRandomRewardCrystal(冻结难度)` 解析，走 `RandomUtil.GetRandomIntByRangeString`） |
| `reward_equip_rarity` | **string 逐难度对齐**，奖励装备稀有度（`GetRewardEquipRarity(冻结难度)` 取档；只决定稀有度，加点数量见 `RarityInfo.equip_attribute_add`） |
| `reward_exp` | **string 逐难度对齐**，胜利时给出战阵容每只生物的经验（`GetRewardExp(冻结难度)` 取档；失败不发） |
| `reward_reputation` | **string 逐难度对齐**，通关声望奖励：领奖结束按冻结难度发放（`GetRewardReputation(冻结难度)` 取档；≤0 不发放），受研究 `UnlockEnum.ChallengeHundredReputationReward`(100200011) 门控；当前值=难度等级（与征服 1~10 同口径）。**字段暂在 Partial**（仿 pre_data 先例，重新生成 Entity 后删除临时字段） |
| `challenge_type` | int，0=普通挑战；**1=BOSS挑战→通关宝箱奖励翻倍**：装备不可堆叠走件数 x2（3箱→6箱=6件装备），魔晶可堆叠走单箱数量 x2（仍3箱）；`IsBossChallenge()` 判定，`CreateRewardListForChallengeHundred(行, 冻结难度)` 内统一处理（含装备兜底魔晶也 x2） |

> 模式差异要点：**全手动开箱**（`isAutoOpenFirstBox=false`，无首箱保底）、可开宝箱数=奖励总数（`selectNumMax=listReward.Count`，普通 3 / BOSS 装备 6）、装备池空则全魔晶、**无成就/深渊馈赠**（`ActionForUIRewardSelectEnd` 发放通关声望(研究100200011门控)，随后 `EndGameAndReturnToBase` 里 `ConsumeCurrentPortalWorld()` 只移除该100勇士传送门世界、下次打开传送门UI补生成新世界后返回基地；不回满刷新次数、不全清地图）。逐难度对齐字段取值依据=传送门**所选/冻结的100勇士难度**（独立研究链，详情弹窗内可切换，默认最高已解锁），预览=实领。

## 征服关卡经验奖励（生物成长经验 levelExp）

> 注意：这是与上文"结算面板经验排行（`FightRecordsBean.exp`）"**完全不同**的另一套经验。结算面板那套统计经验链路仍未接通；本节是给生物**永久成长经验** `CreatureBean.levelExp` 的奖励。

- 征服模式**每关胜利**时，给本场出战阵容生物（`fightData.dlDefenseCreatureData.List`，存档对象引用）累加经验：普通关发 `reward_exp`、BOSS 关发 `reward_exp_boss`。
- 挂钩点：`GameFightLogicConquer.HandleForChangeGameStateSettlement` 中 `isWin` 分支 → `AddLevelExpForLineupCreature(fightDataForConquer, isBossFight)`。每关进入结算时仅触发一次，失败不发。
- 经验直接累加到 `CreatureBean.levelExp`，随 `EndGameAndReturnToBase → SaveUserData` 统一落盘。已满级生物（`IsMaxLevel()`）不再累加经验。
- **经验只是升级门槛，升级本身走"祭坛献祭"**：经验达标后由玩家在基地祭坛献祭祭品掷骰升级（成功才 `level++` 并加属性）。完整升级链路见 [`sacrifice-system`](../sacrifice-system/SKILL.md) Skill。

## 常见开发任务

### 调整 BOSS 通关奖励（装备品质/数量/魔晶）
- 改征服配置表 Excel 源表（`reward_equip_rarity` / `reward_crystal`），在 Unity 编辑器导出 JSON。**禁止只改 JSON**。`reward_crystal` 填文本：单值 `200`（固定）或 `100-200`（区间随机）。
- 调装备**属性加点数量**：改稀有度配置表 `excel_rarity_info` 的 `equip_attribute_add`（按稀有度，不在征服表里）。
- 改生成数量逻辑（几件装备/几个魔晶）：改 `RewardSelectBean` 的 `createItemNum` / `createEquipNum` 默认值，或 `PlanRewardSlotTypes` 的位置规划（保底装备位 + 装备池已解锁时随机 1 个魔晶位升级为装备位）。

### 深渊馈赠对领奖的加成（奖励多多 / 再来一瓶）
- 注入点在 `GameFightLogicConquer.ActionForUIFightSettlementNext`（BOSS 关分支）。因奖励改为传送门预生成、领奖即"消费"这份冻结奖励，注入方式与旧版不同：
  - **奖励多多（rewardAddItemNum）**：作为额外件数传给 `InitDataForReward(baseReward, fightTypeConquerInfo, rewardAddItemNum)`，在预生成基础奖励**之后**追加（追加内容为装备道具，与首件同规则、生成不出装备时兜底魔晶）。不再通过预生成前 `createItemNum +=` 实现。
  - **再来一瓶（rewardAddSelectNum）**：`InitDataForReward` **之后** `selectNumMax += rewardAddSelectNum`，并钳制 `selectNumMax = Min(selectNumMax, listReward.Count - 1)` 避免多余次数无箱可开（首箱保底自动开启不占选择次数）。
- 计数器 `rewardAddItemNum / rewardAddSelectNum` 挂在 `FightBeanForConquer`，由两个即时BUFF（`BuffEntityInstantRewardMoreItem` / `BuffEntityInstantRewardMoreSelect`）在选取馈赠时累加。完整机制见 [`abyssal-blessing-system`](../abyssal-blessing-system/SKILL.md) Skill「影响奖励系统的特殊馈赠」一节。

### 调整敌人掉落水晶数量
- 改征服配置 `drop_crystal`（Excel 源表）。

### 新增结算统计维度
1. `FightRecordsCreatureBean` 加字段 + 对应 `FightRecordsBean` 的写入方法
2. 在战斗逻辑/AI 中调用写入方法累计
3. 排序：`UIFightSettlement` 用单个 `OrderBtn` 打开 `UIDialogOrderFilter`（战斗区 `ContentData` 多选战斗维度+按选择顺序定优先级；**固定倒序高值在前，无正/倒序选项**；确认回传 `OrderFilterResultBean`，结算只取 `result.sortTypes`，名字/等级/稀有度筛选不适用）。新增统计维度时：在 `OrderFilterTypeEnum`（`GameStateEnum.cs`）加枚举值 → 弹窗预制体 `ContentData` 下加对应 `UIViewDialogOrderFilterItem` 实例 + `UIDialogOrderFilter` 的 `dataTypes` 数组与 `RegisterSortItem` 登记 → `UIViewDialogOrderFilterItem.GetFilterName` 加内联名文本 → `UIFightSettlement.GetOrderKeySelector` 加该维度排序键 → `ShowOrderFilterDialog` 的 `listFilterType` 放开该项 → `OnConfirmOrderFilter(OrderFilterResultBean result)` 取 `result.sortTypes` 调 `OrderListData(.., false)`。现开放：Damage(伤害50001)/Kill(击杀50002)/DamageReceived(承伤50004)/Exp(经验50003)。治疗(50007)/受疗(50008)目前只在 `UIViewFightSettlementItem` 以进度条展示，尚未接入排序。
4. `UIViewFightSettlementItem` 增加进度条展示

### 接通经验奖励（当前为预留死代码）
- `FightRecordsBean.AddCreatureExp` 与事件 `GameFightLogic_AddExp` 均无调用/触发方 → 结算"经验"维度恒为 0
- 接入：在生物击杀/战斗逻辑里调用 `AddCreatureExp(creatureId, exp)`，并 `TriggerEvent(GameFightLogic_AddExp, exp)`（后者现仅被 `GameHandler` 监听用于终焉议会 `DoomCouncilEntityMoreExp`）

### 测试领奖界面
用 `RewardSelectBean.InitData(null, new RewardSelectTestData(...))` 构造测试数据（此入口签名/行为不变），绕过战斗数据直接预览领奖界面（见 `test-system`）。

### 修改传送门预生成奖励 / 预览
- 奖励的预生成与冻结在 `GameWorldInfoBeanPartial.CreateDifficultyRandom`，存到 `GameWorldDifficultyRandomBean.listReward`（并记录 `rewardUnlockSign`）；取用走 `GameWorldInfoRandomBean.GetDifficultyReward(difficulty)`。生成调的就是本 Skill 的 `RewardSelectBean.CreateRewardListForConquer(conquerInfo)`。完整数据/流程归 [`conquer-system`](../conquer-system/SKILL.md)。
- **挑战100勇士同契约**：`GameWorldInfoRandomBean.SetRandomDataForChallengeHundred` 按 `1~已解锁最高100勇士难度` **逐难度预生成** 3 箱奖励到 `listChallengeHundredRandom`（每档含 `listRewardChallengeHundred` + `rewardUnlockSignChallengeHundred`），取用走 `GetChallengeHundredReward(difficultyLevel)`（未生成/装备池签名失效时按该难度重生成；**传送门创建后研究新解锁的难度由 `GetChallengeHundredRandom` 懒补齐**，补齐时同样调 `CreateRewardListForChallengeHundred`）；生成调 `RewardSelectBean.CreateRewardListForChallengeHundred(challengeHundredInfo, difficultyLevel)`；气泡预览全量 3 箱（非首箱），悬停非当前难度item时展示该档自己的奖励。
- **重新生成时机**：`listReward` 为空（老存档）或装备奖励池签名变化（`rewardUnlockSign != GetConquerEquipPoolSign()`，即解锁了新魔物掉落）时，`GetDifficultyReward` 会按 `FightTypeConquerInfo` 重新生成并刷新签名。
- 传送门详情 `UIPopupPortalDetails` 的"奖励道具"区**只展示这份预生成奖励的首箱保底位**（`listReward[0]` 组单件列表喂 `ui_UIViewItem` 模板缓存池），受"设施"研究门控 `UnlockEnum.PortalPreviewReward`(100300005)；无尽模式不展示奖励。门控与 UI 细节归 `conquer-system` / `research-system`。

## 关键文件

| 功能 | 路径 |
|------|------|
| 结算 UI | Assets/Scripts/Component/UI/Game/FightSettlement/UIFightSettlement.cs |
| 结算 UI 字段 | Assets/Scripts/Component/UI/Game/FightSettlement/UIFightSettlementComponent.cs |
| 结算单项 | Assets/Scripts/Component/UI/Game/FightSettlement/UIViewFightSettlementItem.cs |
| 结算进度条 | Assets/Scripts/Component/UI/Game/FightSettlement/UIViewFightSettlementItemProgress.cs |
| 领奖 UI | Assets/Scripts/Component/UI/Game/RewardSelect/UIRewardSelect.cs |
| 领奖 UI 字段 | Assets/Scripts/Component/UI/Game/RewardSelect/UIRewardSelectComponent.cs |
| 奖励数据/生成（单一真实源） | Assets/Scripts/Bean/Game/RewardSelectBean.cs |
| 传送门预生成奖励/取用 | Assets/Scripts/Bean/MVC/Game/GameWorldInfoBeanPartial.cs（CreateDifficultyRandom / GetDifficultyReward / GameWorldDifficultyRandomBean.listReward+rewardUnlockSign） |
| 战斗统计记录 | Assets/Scripts/Bean/Game/FightRecordsBean.cs |
| 掉落水晶实例 | Assets/Scripts/Bean/Game/FightDropCrystalBean.cs |
| 征服配置 Bean | Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBean.cs |
| 征服配置扩展 | Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBeanPartial.cs |
| 征服结算流程 | Assets/Scripts/Game/Logic/GameFightLogicConquer.cs |
| 议会结算流程 | Assets/Scripts/Game/Logic/GameFightLogicDoomCouncil.cs |
| 测试结算流程 | Assets/Scripts/Game/Logic/GameFightLogicTest.cs |
| 挑战100勇士结算流程 | Assets/Scripts/Game/Logic/GameFightLogicChallengeHundred.cs |
| 无尽结算流程 | Assets/Scripts/Game/Logic/GameFightLogicInfinite.cs（仅战绩排行榜，无宝箱/经验/声望/成就） |
| 挑战100勇士配置 Bean/扩展 | Assets/Scripts/Bean/MVC/Game/FightTypeChallengeHundredInfoBean.cs（禁改）/ FightTypeChallengeHundredInfoBeanPartial.cs |
| 无尽配置 Bean/扩展 | Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBean.cs（禁改）/ FightTypeInfiniteInfoBeanPartial.cs（逐轮强度倍率和 `fight_scene_id`，掉落与怪物池取同难度征服行） |
| 水晶掉落逻辑 | Assets/Scripts/Game/Fight/FightCreatureEntity.cs（DropCrystal） |
| 事件常量 | Assets/Scripts/Common/EventsInfo.cs（GameFightLogic_*） |
| 入账方法 | Assets/Scripts/Bean/MVC/UserDataBean.cs（AddBackpackItem/AddCrystal） |

## 约束与注意事项

- 结算面板 `UIFightSettlement` 只负责展示统计，**不要在此加发奖逻辑**；其 `OpenUI` 重写会调用 `AudioHandler.Instance.StopMusic()`，在结算界面打开时停止战斗音乐。
- 领奖只在两处触发：征服 BOSS 通关（`GameFightLogicConquer.ActionForUIFightSettlementNext` 的 `isWin && isBossFight` 分支）、挑战100勇士胜利（`GameFightLogicChallengeHundred.ActionForUIFightSettlementNext` 的 `isWin` 分支，3箱3抽全手动）；失败/征服非 BOSS 关/其他模式都不进领奖。
- 配置数据（奖励/掉落数量、品质）变更**必须改 Excel 源表**，再用 Unity 编辑器导出 JSON；仅改 JSON 会被下次导出覆盖。
- `FightTypeConquerInfoBean.cs` / `FightTypeChallengeHundredInfoBean.cs` 自动生成，**禁止直接修改**；扩展写到各自的 `*BeanPartial.cs`。
- 存档收口在 `EndGameAndReturnToBase`，先清深渊馈赠再保存 —— 不要在中途调 `ClearAbyssalBlessing`。
- BUFF 追加掉落逻辑（监听 `GameFightLogic_CreatureDeadDropCrystal`）属于 BUFF 系统，走 `buff-system`。
- 所有 C# 方法/属性需 `/// <summary>` 注释并用 `#region` 分类。

## 关联系统

- 传送门奖励预生成/冻结、传送门详情预览(UIPopupPortalDetails)、难度随机数据：`conquer-system`
- 设施研究门控（传送门预览各项解锁 `PortalPreview*`）、魔物掉落装备解锁(`EquipReward*`)：`research-system`
- 战斗整体流程/状态机：`game-fight-system`
- 深渊馈赠（关卡间 BUFF 选择，非物品奖励）：`abyssal-blessing-system`
- 装备/道具/背包：`item-system`
- 征服通关成就统计：`achievement-system`
- BUFF 追加掉落：`buff-system`
- 配置表 Excel：`excel-io`
- UI 通用约束：`ui-framework`
- 领奖界面测试：`test-system`
