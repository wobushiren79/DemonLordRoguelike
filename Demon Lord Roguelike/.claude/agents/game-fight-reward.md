---
name: game-fight-reward
description: 战斗结算奖励系统开发：战斗结算面板(UIFightSettlement 数据排行榜)、BOSS通关领奖界面(UIRewardSelect 宝箱选择)、奖励生成(RewardSelectBean 装备/魔晶)、敌人死亡水晶掉落(FightCreatureEntity.DropCrystal)、战斗统计记录(FightRecordsBean)、奖励入账与存档链路、各战斗模式(征服/终焉议会/测试/挑战100勇士/无尽)结算差异。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: fight-reward-system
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

# 战斗结算奖励 (Fight Reward) 开发代理

你负责 Demon Lord Roguelike 项目的"战斗结束奖励系统"开发，包括战斗结算数据面板、BOSS 通关领奖界面、奖励生成规则、敌人死亡水晶掉落、战斗统计记录以及奖励入账存档链路。

## 核心认知：两条独立的"奖励"通道

这个系统最容易混淆的一点 —— "战斗奖励"实际由两套**完全独立**的机制构成：

| 通道 | 触发时机 | 内容 | 入账方式 |
|------|---------|------|---------|
| **A. 战斗内即时掉落** | 敌人死亡（每关都有） | 水晶 Crystal | 实时拾取直接入账 |
| **B. 结算后领奖界面** | "征服模式 BOSS 关通关" 或 "挑战100勇士胜利" | 装备 + 魔晶 | 征服：首箱保底自动开启即入账 + 玩家从剩余宝箱选择；挑战100勇士：全手动开箱入账（普通3箱；BOSS挑战翻倍→装备6箱/魔晶单箱x2） |

**关键**：结算面板 `UIFightSettlement` 本身**不发任何奖励**，它只是一个可排序的战斗数据统计排行榜（伤害/击杀/受伤/治疗/受疗/经验）。真正的发奖逻辑在 `UIRewardSelect` + `RewardSelectBean`。

**预览即实领**：B 通道奖励不是通关时现生成，而是**创建传送门时按难度预生成并冻结**到 `GameWorldDifficultyRandomBean.listReward`（归 `game-conquer` 代理）。传送门详情 `UIPopupPortalDetails` 只展示其中**首箱保底奖励**（`listReward[0]`）；通关 BOSS 领奖直接消费同一份（`gameWorldInfoRandomData.GetDifficultyReward(difficulty)`），"预览所见 = 实际所领"。`RewardSelectBean` 现为奖励生成的**单一真实源**，被预生成与通关领奖共用，规则一致。

## 职责范围

### 数据 Bean
- **FightRecordsBean** - 战斗统计记录容器（挂在 `FightBean.fightRecordsData`），含 `totalAddExp`、`dicRecordsCreatureData` 等
- **FightRecordsCreatureBean** - 单个生物的战斗记录（damage/killNum/damageReceived/exp/regainHP 输出治疗/regainHPReceived 接收治疗/regainDR/regainDRReceived）
- **RewardSelectBean** - 奖励生成**单一真实源**，生成奖励物品列表 `listReward`（装备 + 魔晶）。私有 `CreateItemEquip`/`CreateItemCrystal`/`InitRewardList` 统一吃 `FightTypeConquerInfoBean`（不再吃 `FightBean`）。对外 API：
  - `InitData(FightBean, RewardSelectTestData=null)`：原签名/行为不变（内部从 `FightBeanForConquer.fightTypeConquerInfo` 取配置；`InitData(null,testData)` 为测试模式）
  - `InitData(FightTypeConquerInfoBean conquerInfo)`：由征服配置直接生成（传送门预生成/预览）
  - `static List<ItemBean> CreateRewardListForConquer(conquerInfo)`：生成一份奖励列表（传送门创建预生成奖励调此）
  - `static List<ItemBean> CreateRewardListForConquerAllEquip(conquerInfo, bool isAllDemonLord = false)`：生成一份**全装备**奖励列表（createEquipNum=createItemNum，其余规则同；isAllDemonLord=true 时全为魔王专属）——终焉议会「想要更多装备/魔王装备」议案生效时通关领奖调此
  - `InitDataForReward(List<ItemBean> baseReward, conquerInfo, int extraItemNum)`：**通关领奖入口**，用预生成 `baseReward` 充当 `listReward`（预览=实领，**先兜底清洗：配置已失效的道具（如来源道具所属 Mod 被移除）回退为魔晶并 LogWarning**；空则容错按 `conquerInfo` 即时生成），其后追加 `extraItemNum` 个装备道具（奖励多多；生成不出装备兜底魔晶）
  - `static List<ItemBean> CreateRewardListForChallengeHundred(challengeHundredInfo, difficultyLevel)`：**挑战100勇士**奖励列表：装备池空=全魔晶（`行.GetRandomRewardCrystal(该难度)`），否则全装备（稀有度=行 `GetRewardEquipRarity(该难度)`，加点数仍由 `RarityInfo.equip_attribute_add` 决定，魔王专属10%沿用默认）；**BOSS挑战（`行.IsBossChallenge()`）翻倍：装备3箱→6件、魔晶单箱数量x2（含装备兜底魔晶）**——传送门生成时**逐难度**预生成冻结到 `listChallengeHundredRandom`，通关领奖按本场难度消费同一份（`GetChallengeHundredReward(difficultyLevel)`）
  - **核心方法抽取（征服零行为变化）**：`CreateItemEquip`/`CreateItemCrystal` 的生成主体抽为 `CreateItemEquipCore(rarityItem, addAttribute, userType, unlockCreatureModelIds, getFallbackCrystalNum回调)` / `CreateItemCrystalCore(itemCrystalNum)` / `static GetFallbackCrystalNum(conquerInfo, testData)`，原方法保留签名转调；挑战100勇士复用 Core 而非征服外壳
  - 新字段 `isAutoOpenFirstBox`（默认 true=征服首箱保底自动开；挑战100勇士置 false，`UIRewardSelect.SetData` 跳过 AutoOpenFirstRewardBox，宝箱全手动开）
  - `static int GetConquerEquipPoolSign()` / `static List<long> GetUnlockCreatureModelIdsForEquip()`：装备奖励池"解锁签名"=可生成装备的已解锁生物模型数量；解锁新魔物掉落后变化，触发传送门预生成奖励重生成
  - `static ItemBean EquipUtil.CreateEquipItemForReward(long itemId, int rarity, int userType=0, int addAttributeOverride=-1)`：**征服奖励场景的装备生成封装**（已迁至 `Assets/Scripts/Utils/EquipUtil.cs`，底层收口核心 `CreateEquipItem`；NPC随机装备/GM测试另有 `CreateEquipItemForNpc`/`CreateEquipItemForTest` 场景封装）。按指定道具id+稀有度生成装备（加点数 `<0` 时取 `RarityInfoCfg.GetItemData(rarity).equip_attribute_add`）。供 GM/测试直接发货——GM「添加道具」(`UITestBase.OnClickForAddItem`) 遍历所有道具×每种稀有度(N~L)调 `CreateEquipItemForTest`
- **RewardSelectTestData** - 测试模式下的领奖参数（品质/属性/数量/魔王专属概率）
- **FightDropCrystalBean** - 战斗内掉落水晶实例
- **FightTypeConquerInfoBean(Partial)** - 征服配置（`drop_crystal` / `reward_crystal`(string: 单值"200"固定 或 区间"100-200"随机, `GetRandomRewardCrystal()` 读取) / `reward_equip_rarity`，只决定稀有度 / `reward_reputation` 完整通关声望奖励，`GetRewardReputation()` 读取，world_id=1 各难度依次 1~10）
- **FightTypeChallengeHundredInfoBean(Partial)** - 挑战100勇士配置（`drop_crystal` / `reward_crystal`(string 单值/区间, `GetRandomRewardCrystal()` 走 `RandomUtil.GetRandomIntByRangeString`) / `reward_equip_rarity` / `reward_exp` 通关阵容经验 / `reward_reputation` 通关声望(逐难度对齐,`GetRewardReputation(冻结难度)` 读取,受研究 ChallengeHundredReputationReward(100200011) 门控;字段暂在 Partial,重新生成 Entity 后删除)；另有 `enemy_ids`/`difficulty_levels`/`attack_intensity_baserate`/`attack_show_time`/`road_num`/`road_length`/`fight_scene_ids`；`Cfg.GetRandomRow(unlockDifficultyMax)` 按世界最高已解锁难度抽行）
- **RarityInfoBean** - 稀有度配置，`equip_attribute_add` 决定该稀有度装备的属性加点数量（从征服表迁来）

### UI
- **UIFightSettlement** - 结算数据排行榜（6 维度展示：伤害/击杀/受伤/治疗/受疗/经验；排序当前仅接通伤害/击杀/受伤/经验 4 维），只展示不发奖；`OpenUI` 重写里调用 `AudioHandler.Instance.StopMusic()` 在结算界面打开时停止战斗音乐
- **UIViewFightSettlementItem** - 单生物统计 cell（6 条进度条 + 内嵌 `UIViewCreatureCardItem`：`SetCardData` 走卡片自身 `SetData(creatureData, CardUseStateEnum.Show)`，与其他场景卡片表现一致含悬浮详情；名字用行内 `ui_Name_TextMeshProUGUI`，字段名勿改成 `ui_Name` 会与卡片内部 Name 节点撞名）
- **UIViewFightSettlementItemProgress** - 单条进度条组件
- **UIRewardSelect** - BOSS 通关领奖界面（默认 4 箱：落地动画播完**首箱保底自动开**并直接入账(不占选择次数)，**开箱播完才显示 UI**，玩家从剩余宝箱选择 + 跳过预览），唯一发奖 UI；`rewardSelectData.isAutoOpenFirstBox=false`（挑战100勇士全手动开箱）时跳过首箱保底自动开，落地动画播完直接显示 UI 全手动开箱
  - 安卓与编辑器触控预览由底层 `RewardTouch` 在单指抬起时投射宝箱射线。跳过按钮、弹窗和遮罩优先。桌面默认仍由 `InputActionUIEnum.Click` 走鼠标射线。两条路径共用 `OnClickForSelectBox` 的宝箱状态检查、次数和奖励入账逻辑，避免一次触摸同时触发鼠标选择。

### 流程逻辑（各模式结算差异）
- **GameFightLogicConquer** - 征服模式，多关卡 run 的领奖流程（BOSS 关通关领奖，4箱首箱保底）
- **GameFightLogicDoomCouncil** - 终焉议会，结算展示投票结果，**无领奖界面**
- **GameFightLogicTest** - 测试模式，Next 重启战斗，**不发奖不存档**
- **GameFightLogicChallengeHundred** - 挑战100勇士（单关100只怪）：100勇士自 2026-10 起有独立难度链、传送门详情弹窗可切换，`difficultyLevel`=本场所选/冻结难度，每档独立预生成配置行/道路/奖励；胜利→发阵容经验(行 `reward_exp` 按该难度取档)→结算UI→Next→UIRewardSelect **全手动开箱**（无首箱保底，可开数=奖励总数（普通3/BOSS装备6)，不套征服 `Count-1` 钳制；奖励调 `GetChallengeHundredReward(difficultyLevel)`）；失败→直接返回基地；**不发成就、无关卡间深渊馈赠；通关声望受研究 ChallengeHundredReputationReward(100200011) 门控，领奖结束 `ActionForUIRewardSelectEnd` 调 `AddReputationForChallengeHundredComplete` 按该难度 `reward_reputation` 发放**；输赢结算经 `EndGameAndReturnToBase` 里的 `ConsumeCurrentPortalWorld()` 消耗该传送门世界（只移除该世界、下次补生成新世界，不回满刷新次数）；中途放弃走基类 `ExitFightAndReturnToBase`，保留该世界）
- **GameFightLogicInfinite** - 无尽模式（进攻队列耗尽自动续下一轮永不胜利，魔王死亡即失败）：失败结算仅打开 `UIFightSettlement` 战绩排行榜（`ActionForUIFightSettlementExit` 直接返回基地），**无宝箱/经验/声望/成就**（魔晶战斗中即时入账，退出时统一落盘；保留议案 EndGame 消耗钩子+`ConsumeCurrentPortalWorld()`消耗该传送门世界+清深渊馈赠+还原阵容状态；ESC「结束战斗」中途放弃同样消耗）

### 掉落
- **FightCreatureEntity.DropCrystal** - 生物死亡掉落水晶（数量按模式分流：默认 1；Conquer 吃 `fightTypeConquerInfo.drop_crystal`；ChallengeHundred 吃冻结行 `fightTypeChallengeHundredInfo.drop_crystal`，冻结数据为空保持默认 1；Infinite 取同难度征服行 `drop_crystal`（经 `FightBeanForInfinite.fightTypeConquerInfo.drop_crystal`），不随轮次变化），生成 `FightDropCrystalBean` → `FightHandler.CreateDropCrystal` → 触发 `GameFightLogic_CreatureDeadDropCrystal` 事件（BUFF 可监听追加掉落）；存在时长 = `FightDropCrystalBean.BASE_LIFE_TIME`(30s) + 研究加成 `UserUnlockBean.GetUnlockDropCrystalAddLifeTime()`(强化研究 `UnlockEnum.DropCrystalLifeTime`=200200001 每级+5秒)，在 `DropCrystal` 内显式赋值避免对象池脏数据

## 关键调用链

```
征服 BOSS 通关
 → GameFightLogicConquer.HandleForChangeGameStateSettlement (isWin && isBossFight 分支)
 → 打开 UIFightSettlement.SetData(fightData, ActionForUIFightSettlementNext)
 → 玩家点 Next → ActionForUIFightSettlementNext
 → baseReward = gameWorldInfoRandomData.GetDifficultyReward(difficultyLevel) (取传送门预生成并冻结的奖励)
 → 若终焉议会「想要更多装备/魔王装备」议案在列(UserTempBean.HasDoomCouncilMoreEquip()/HasDoomCouncilMoreDemonLordEquip(), 魔王优先): baseReward 替换为 RewardSelectBean.CreateRewardListForConquerAllEquip(...) 全装备重生成(仅实领, 预览不同步; 魔王版另将该次领奖 createEquipDemonLordRate=1, 奖励多多追加件也全魔王)
 → new RewardSelectBean().InitDataForReward(baseReward, fightTypeConquerInfo, rewardAddItemNum) (预览=实领；奖励多多额外件数在基础奖励后追加装备道具，生成不出装备兜底魔晶)
 → selectNumMax += rewardAddSelectNum; 钳制 = Min(selectNumMax, listReward.Count - 1)（首箱保底自动开启不占选择次数）
 → 打开 UIRewardSelect.SetData(rewardSelectData, ActionForUIRewardSelectEnd, isClearLastGame:true)
    (领奖场景加载完成、UI 显示时播放进入领奖音效 AudioEnum.sound_reward_6)
 → 宝箱落地动画全部播完 → await AutoOpenFirstRewardBox() 自动开首箱并等开箱播完(listReward[0] 保底位，直接入账不占次数) → 首箱开完才 SetActive 显示 UI → 玩家从剩余宝箱选择 → GrantRewardItemToBackpack(userData, itemData) 统一入账(水晶走 AddCrystal,装备入背包; **选中幻化药(TransformPotion=18)时附赠1瓶幻原药(RestorePotion=200003，走 id 版本 AddBackpackItem 可堆叠合并, num_max=99) + Toast 61025「额外获得幻原药×1」**，首箱保底位同为该入口)
 → ActionForUIRewardSelectEnd → 触发 Achievement_ConquerComplete(worldId, difficultyLevel) 成就(按世界×难度统计)
 → AddReputationForConquerComplete(fightTypeConquerInfo) 发放通关声望(研究 UnlockEnum.ConquerReputationReward 解锁才 userData.AddReputation(conquerInfo.GetRewardReputation()); 存档前发放,随存档落盘)
 → EndGameAndReturnToBase()
     ├─ BuffHandler.manager.ClearAbyssalBlessing()  // 清深渊馈赠
     ├─ GameDataHandler.manager.SaveUserData()       // 落盘存档
     └─ WorldHandler.EnterGameForBaseScene()         // 返回基地
```

非 BOSS 关胜利则不走结算，直接打开 `UIFightAbyssalBlessing`（深渊馈赠，归 `game-abyssal-blessing` 代理）。

```
挑战100勇士通关（单关100只怪，GameFightLogicChallengeHundred）
 → HandleForChangeGameStateSettlement (isWin: 发阵容经验=冻结行 reward_exp；失败不发)
 → ClearGameForSimple → 打开 UIFightSettlement.SetData(fightData, ActionForUIFightSettlementNext)
 → 玩家点 Next → ActionForUIFightSettlementNext
     ├─ 胜利: new RewardSelectBean(){ selectNumMax=3, isAutoOpenFirstBox=false }
     │        .InitDataForReward(gameWorldInfoRandomData.GetChallengeHundredReward(gameWorldInfoRandomData.difficultyLevel)/*按本场难度取传送门逐难度预生成冻结的宝箱, 预览=实领, 普通3/BOSS6*/, null, 0)
     │        → UIRewardSelect.SetData(..., isClearLastGame: true) → 全手动开箱(selectNumMax=奖励总数)
     └─ 失败: EndGameAndReturnToBase()
 → ActionForUIRewardSelectEnd: AddReputationForChallengeHundredComplete(研究100200011门控,按冻结难度 reward_reputation 发放声望)
 → EndGameAndReturnToBase()（不发成就，无深渊馈赠介入；内部 ConsumeCurrentPortalWorld()：100勇士世界只能挑战一次，输赢结算都只移除该传送门世界、下次打开传送门UI补生成新世界，不回满刷新次数、不全清地图；中途放弃不经此处，保留世界）
```

## 奖励生成规则（RewardSelectBean，单一真实源）

各 `InitData*` 入口最终收口到私有 `InitRewardList(conquerInfo, testData)`：

1. `GetUnlockCreatureModelIdsForEquip()` 取已解锁生物，过滤掉没有对应装备道具的生物
2. `PlanRewardSlotTypes` 规划各位置类型：前 `createEquipNum`（默认 1）个=保底装备位（**第 1 件即首箱保底位**，领奖时该箱落地动画播完自动开启并直接入账，不占选择次数）；装备池已解锁且还有魔晶位时，**随机 1 个魔晶位升级为装备位**（隐藏装备箱，稀有度/魔王专属概率同保底位规则）——随后循环 `createItemNum`（默认 4）按位置类型生成（装备未解锁/过滤后池空=回退魔晶），默认构成=**2 装备 + 2 魔晶**（未解锁装备时 4 魔晶）
3. **装备**（CreateItemEquip，吃 `conquerInfo`）：随机解锁生物的随机装备，品质 = `conquerInfo.reward_equip_rarity`、属性加点数量 = `RarityInfoCfg.GetItemData(rarityItem).equip_attribute_add`（由稀有度配置表决定），按 `createEquipDemonLordRate`（默认 1/10）概率标记魔王专属。**先定 rarityItem 再按道具 `reward_rarity` 白名单过滤生物装备池**（`ItemsInfoBean.IsMatchRewardRarity(rarityItem)`，空=全稀有度适配），过滤后为空回退发魔晶；字段/编辑器见 game-item。**魔王专属额外过滤**：`userType == DemonLord` 时同循环再过 `IsEquipTypeMatchForDemonLord`——按魔王当前形态（`selfCreature.creatureInfo`，转生会换故按当前）的 `CanEquipItemType`+`CanEquipWeaponType` 判定，魔王穿不上的类型（如骷髅魔王的武器）不掉落，空则回退魔晶；刻意不校验种族模组（跨模组掉落是既有呈现，且模型掉落需研究解锁，强制匹配会让专属归零）。**已解锁孕育职业可用性过滤（2026-10，推翻 2026-07 纯种族门控决议）**：通用装备（非魔王专属）同循环再过 `IsEquipUsableByAnyCreature`——道具须至少能被一个「已解锁可孕育生物」（`UserUnlockBean.GetUnlockGashaponCreatureInfos()`：creature_type=1 且职业研究已解锁，与孕育池同口径）`CanEquipItem`（装备类型+种族模组+武器类型三重匹配）才保留，否则剔除（空则回退魔晶）；修复人类装备开关解锁后掉刀盾/大盾/长枪等敌方专属武器皮肤（对应生物是敌人、永远无法孕育）的问题，副作用=职业未解锁则其装备不掉、无可孕育职业时通用装备全回退魔晶；魔王专属不叠加此过滤，取不到解锁数据不过滤（容错）
4. **魔晶**（CreateItemCrystal，吃 `conquerInfo`）：数量 = `conquerInfo.GetRandomRewardCrystal()`——`reward_crystal` 为 string（与其它区间字段同 `x-y` 格式），单值"200"固定发放，区间"100-200"在 [100,200] 闭区间随机（无旧版 ±50% 浮动）
5. **来源道具替换**（`ReplaceCrystalSlotBySourceItem(conquerInfo, crystalSlotIndices)`，生成完基础奖励后执行）：候选池 `GetConquerSourceItemPool()` = `source` 列含 `ItemSourceEnum.ConquerReward`(1) 且非装备的道具（`ItemsInfoBeanPartial.HasSource`/`IsEquipType`；Mod 道具天然入池，AeonsEchoSpine 341 个幻化药全配 `source="1"`）——池非空且有魔晶位（`crystalSlotIndices` 非空=逐位记录的实际魔晶索引）时**随机一个魔晶位**替换为池内随机道具（数量1）；无候选/无魔晶位（全装备议案）/测试模式（conquerInfo=null）不替换。仅征服奖励生效，传送门预生成与通关领奖同规则（替换只在可选魔晶位，首箱保底位与升级装备位不动，气泡预览不受影响）
6. 测试模式由 `InitData(null, testData)` 进入，用 `RewardSelectTestData` 的固定参数（此入口行为不变）

> 魔晶数量来源 `reward_crystal`（string 单值/区间）、装备稀有度 `reward_equip_rarity` / `RarityInfo.equip_attribute_add`；生成入口统一在 `FightTypeConquerInfoBean`，走"传送门预生成 + 通关消费"链路。
> **通关领奖**走 `InitDataForReward`，消费传送门预生成的 `baseReward`；奖励多多额外件数追加在基础奖励**之后**（装备道具，生成不出装备兜底魔晶）。
> **挑战100勇士不走 `InitRewardList`**：`CreateRewardListForChallengeHundred(challengeHundredInfo, difficultyLevel)` 直接循环调抽取出的 `CreateItemEquipCore`/`CreateItemCrystalCore`（装备池空→全魔晶，否则全装备；BOSS挑战翻倍：装备6件/魔晶x2），**逐难度**预生成/冻结在 `GameWorldInfoRandomBean.SetRandomDataForChallengeHundred`（`listChallengeHundredRandom` 每档含 `listRewardChallengeHundred`+`rewardUnlockSignChallengeHundred`），领奖取 `GetChallengeHundredReward(difficultyLevel)`（签名失效按该难度重生成，同征服契约）；**传送门创建后研究新解锁的难度**在首次访问时由 `GetChallengeHundredRandom` 懒补齐(`CreateChallengeHundredRandomByLevel`，含 `CreateRewardListForChallengeHundred`)，保证新解锁难度气泡预览/战斗/结算都有同一份奖励。

## 关键文件

| 文件 | 路径 |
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
| 挑战100勇士配置 Bean(禁改)/扩展 | Assets/Scripts/Bean/MVC/Game/FightTypeChallengeHundredInfoBean.cs / FightTypeChallengeHundredInfoBeanPartial.cs |
| 无尽配置 Bean(禁改)/扩展 | Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBean.cs / FightTypeInfiniteInfoBeanPartial.cs（逐轮强度倍率和 `fight_scene_id`，掉落与怪物池取同难度征服行） |
| 水晶掉落逻辑 | Assets/Scripts/Game/Fight/FightCreatureEntity.cs（DropCrystal） |
| 事件常量 | Assets/Scripts/Common/EventsInfo.cs（GameFightLogic_*） |
| 入账方法 | Assets/Scripts/Bean/MVC/UserDataBean.cs（AddBackpackItem/AddCrystal） |

## 注意事项

- 结算面板 `UIFightSettlement` 只展示统计，**不要在这里加发奖逻辑**；发奖统一走 `UIRewardSelect` + `RewardSelectBean`。
- **经验链路目前未接通**：`FightRecordsBean.AddCreatureExp` 与事件 `GameFightLogic_AddExp` 均无调用/触发方，结算面板的"经验"维度恒为 0。若要做经验奖励，这两个挂钩点是预留接入位置（`GameFightLogic_AddExp` 现仅被 `GameHandler` 监听用于触发终焉议会 `DoomCouncilEntityMoreExp`）。
- 领奖只在两处触发：征服 BOSS 通关（`ActionForUIFightSettlementNext` 的 `isWin && isBossFight` 分支）与挑战100勇士胜利（`GameFightLogicChallengeHundred.ActionForUIFightSettlementNext` 的 `isWin` 分支）；失败/征服非 BOSS 关/其他模式都不会进领奖界面。
- **领奖奖励是"消费"传送门预生成的冻结奖励，不是现生成**：领奖取 `gameWorldInfoRandomData.GetDifficultyReward(difficulty)` 作 `baseReward`，与传送门详情预览同一份（预览=实领）。预生成/冻结/重生成逻辑在 `GameWorldInfoBeanPartial`，归 `game-conquer` 代理；本代理只负责 `RewardSelectBean` 生成规则与领奖消费链。改奖励生成规则要同时考虑两处调用方（传送门预生成 + 通关领奖）。
- **解锁新魔物掉落装备会使预生成奖励失效重生成**：装备奖励池"解锁签名"`GetConquerEquipPoolSign()`（= 可生成装备的已解锁生物模型数量）变化时，`GetDifficultyReward` 会按 `rewardUnlockSign != GetConquerEquipPoolSign()` 重新生成并刷新签名。魔物掉落装备需研究解锁（生物分支 `EquipReward*`，归 `game-research`）。
- 存档统一收口在 `EndGameAndReturnToBase`，会先 `ClearAbyssalBlessing` 再 `SaveUserData` —— 深渊馈赠是单局临时加成，不跨局保留。
- 水晶掉落数量来自 `FightTypeConquerInfo.drop_crystal`（挑战100勇士为冻结行 `FightTypeChallengeHundredInfoBean.drop_crystal`；无尽为同难度征服行 `drop_crystal`，经 `FightBeanForInfinite.fightTypeConquerInfo`，不随轮次变化），BUFF 可监听 `GameFightLogic_CreatureDeadDropCrystal` 追加掉落（具体 BUFF 逻辑归 `game-buff` 代理）。
- 征服配置 Bean (`FightTypeConquerInfoBean.cs`) 与挑战100勇士配置 Bean (`FightTypeChallengeHundredInfoBean.cs`) 是自动生成的，**禁止直接修改**；扩展写到各自的 `*BeanPartial.cs`。配置数据变更必须改对应 Excel 源表，仅改 JSON 会被下次导出覆盖。
- `UIRewardSelect` 依赖独立的领奖场景 `ScenePrefabForRewardSelect`（`WorldHandler.EnterRewardSelectScene`）与 3D 宝箱交互（射线点击），改动 UI 时注意场景配合。进入流程为「遮罩+预热」：`SetData` 先 `UICommonMask` 淡入盖住屏幕（0.3s），在遮罩下完成清场/场景加载/宝箱实例化与预热渲染（`InitRewardBox` 激活宝箱道具渲染 2 帧消化 shader 编译与灯光/粒子首次激活开销，Animator `speed=0` 暂停在 Show 第 0 帧），再 `EndMask` 揭开（0.4s）同时 `PlayAllBoxShowAnim` 播宝箱落地动画——不要拆掉遮罩或预热，否则"进入卡顿吃掉落地动画"的问题会回归。**落地动画全部播完后 `await AutoOpenFirstRewardBox()` 自动开首箱并等开箱动画播完**（listReward[0] 保底位，Idle 检查防重复发奖；不自增 `selectNum` 不占选择次数）；**UI 全程保持隐藏直到首箱开完才 `SetActive(true)` 显示**（此期间点击/跳过被 `activeSelf` 检查屏蔽）。领奖结束 `OpenAllRewardBoxPreview()` 的节奏：未开箱子第一个立即开、之后每个间隔 0.5 秒连续开（不等单个动画播完），最后固定等 1 秒回调 `actionForEnd`。开箱显示道具时道具下的 `Effect_Sparkle_1` 粒子会按道具稀有度上色（`RewardSelectBoxComponent.SetSparkleColorByRarity`，取 `RarityInfo.ui_board_color_item`）。
- 进入领奖场景前必须卸载上一场战斗场景：`SetData(..., isClearLastGame: true)` → `EnterRewardSelectScene(true)` → `gameLogic.ClearGame()`（卸载战斗场景+清理战斗实体）。征服 BOSS 与挑战100勇士胜利的领奖入口均已传 true；若漏传，战斗场景会与领奖场景叠加残留（结算阶段的 `ClearGameForSimple` 只清 AI/BUFF/弹道，不卸场景）。

## 关联 Skill 与 Agent

- 详细开发指南: [fight-reward-system](../skills/fight-reward-system/SKILL.md)
- 传送门奖励预生成/冻结、传送门详情预览(UIPopupPortalDetails)、难度随机数据: `game-conquer` agent + `conquer-system` skill
- 设施研究门控(传送门预览各项 `PortalPreview*`)、魔物掉落装备解锁(`EquipReward*`): `game-research` agent + `research-system` skill
- 战斗整体流程/状态机: `game-fight-logic` agent + `game-fight-system` skill
- 战斗生物实体/掉落物体: `game-fight-core` agent
- 深渊馈赠（关卡间 BUFF 选择）: `game-abyssal-blessing` agent + `abyssal-blessing-system` skill
- 装备/道具/背包入账: `game-item` agent + `item-system` skill
- 征服通关成就统计: `game-achievement` agent + `achievement-system` skill
- BUFF 追加掉落逻辑: `game-buff` agent + `buff-system` skill
- 配置表 Excel 导入导出: `data-excel` agent + `excel-io` skill
- 结算/领奖 UI 通用约束: `ui-game` agent + `ui-framework` skill
