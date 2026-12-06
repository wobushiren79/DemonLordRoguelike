---
name: conquer-system
description: Demon Lord Roguelike 游戏的征服模式(Conquer)系统开发指南。使用此SKILL当需要创建或修改征服模式战斗流程、多关卡推进、BOSS关逻辑(enemy_boss_ids/attack_boss_num/UIDialogBossShow 特写)、普通敌人波次排程、关卡间深渊馈赠衔接、征服配置表(excel_fight_type_conquer_info)、关卡数/道路数/道路长度的随机区间(x 或 x-y)、难度等级、征服结算与奖励等，包括 GameFightLogicConquer、FightBeanForConquer、FightTypeConquerInfoBean(Partial)、GameWorldInfoRandomBean.SetRandomDataForConquer、FightModeEditorWindow(战斗模式编辑工具,征服页签=FightModeEditorTabConquer)。
watched_files:
  - Assets/Scripts/Game/Logic/GameFightLogicConquer.cs
  - Assets/Scripts/Bean/Game/FightBeanForConquer.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBeanPartial.cs
  - Assets/Scripts/Bean/MVC/Game/GameWorldInfoBeanPartial.cs
  - Assets/Scripts/Component/UI/Dialog/UIDialogBossShow.cs
  - Assets/Scripts/Bean/UI/DialogBossShowBean.cs
  - Assets/Editor/FightModeEditorWindow.cs
  - Assets/Editor/FightModeEditorTabConquer.cs
  - Assets/Editor/FightModeEditorTabInfinite.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBeanPartial.cs
  - Assets/Data/Excel/excel_fight_type_conquer_info[战斗-征服模式].xlsx
  - Assets/Resources/JsonText/FightTypeConquerInfo.txt
---

# 征服模式 (Conquer) 系统开发指南

## 核心概念

征服模式是游戏的主线 Roguelike 塔防战斗模式：一局由**多个连续关卡**组成，玩家防守魔王核心、布置防御生物抵挡一波波进攻敌人。

- **关卡推进**：`fightNum` 从 1 递增到 `figthNumMax`（最大关卡数，开局随机自 `fight_num` 区间）。
- 最后一关（`fightNum >= figthNumMax`）照常出 `enemy_ids` 普通敌人，并额外刷出本难度冻结阵容中的 BOSS。
- **关卡间深渊馈赠**：非 BOSS 关胜利后弹出 `UIFightAbyssalBlessing` 三选一（不重载场景、保留战场）；详见 `abyssal-blessing-system` skill。
- **失败 / 通关 BOSS**：弹出 `UIFightSettlement` 结算；通关 BOSS 再进 `UIRewardSelect` 领奖。

### 系统架构

```
GameWorldInfoRandomBean (GameWorldInfoBeanPartial)
    │  SetRandomDataForConquer：创建时把 1~已解锁最高难度逐档随机(roadNum/roadLength/fightNum)缓存到 listDifficultyRandom
    │  SetDifficultyLevel(level)：切换难度时把 roadNum/roadLength/fightNum 同步为该难度缓存值(气泡与战斗都读这些字段)
    ▼
FightBeanForConquer  (征服战斗运行时数据，继承 FightBean)
    │  持有 fightTypeConquerInfo、关卡进度、进攻队列、深渊馈赠
    ▼
GameFightLogicConquer (征服战斗逻辑，继承 GameFightLogic)
    │  状态流转、结算分流、关卡推进、各回调
    ▼
FightTypeConquerInfoBean / Cfg  (征服配置表，按 world_id + level 取行)
```

### 一局完整流程

```
入口(传送门/世界地图) new FightBeanForConquer(gameWorldInfoRandomData)
        │  InitData：取配置、设魔王核心、阵容防御生物、首关进攻数据
        ▼
WorldHandler.EnterGameForFightScene(fightData)  → GameFightLogicConquer 跑起来
        │
        ▼
  ┌──────────────── 每关 Gaming ────────────────┐
  │  普通敌人按 attack_show_time 内排程出怪       │
  │  BOSS 关：中后段额外刷 BOSS + 弹特写 UI       │
  └──────────────────────────────────────────────┘
        │  CheckGameEnd：队列空且无进攻生物 → 胜利；魔王死 → 失败
        ▼
   ChangeGameState(Settlement) → HandleForChangeGameStateSettlement
        │
        ├─ 失败 或 通关BOSS → ClearGameForSimple + UIFightSettlement
        │        └─ Next：通关BOSS→UIRewardSelect领奖→返回基地；失败→返回基地
        │
        └─ 非BOSS关胜利 → OpenAbyssalBlessingUI（不清场）
                 └─ 选择/跳过 → GoToNextLevel
                        ├─ 下一关是BOSS → StartNextGameForBoss（重载BOSS场景）
                        └─ 否则 → ContinueNextLevelInSameScene（同场景继续）
```

---

## FightTypeConquerInfo - 征服配置表

**Excel 源表**：`Assets/Data/Excel/excel_fight_type_conquer_info[战斗-征服模式].xlsx`（工作表 `FightTypeConquerInfo`，三行表头：字段名/类型/中文注释，数据从第 4 行起）
**导出 JSON**：`Assets/Resources/JsonText/FightTypeConquerInfo.txt`（派生产物，不可单独改）
**取行键**：`world_id` + `level`（`FightTypeConquerInfoCfg.GetItemData(worldId, difficultyLevel)`），一个世界的每个难度等级一行。

> **无尽模式（GameFightTypeEnum.Infinite）复用本表同难度行**：无尽模式的怪物池 `enemy_ids`/`enemy_boss_ids`、`attack_start_num`/`attack_show_time`/`attack_boss_num`、`drop_crystal`、`road_num`/`road_length` 均取同难度（world_id+level）征服行（经 `FightBeanForInfinite.fightTypeConquerInfo`）；无尽表 `excel_fight_type_infinite_info[战斗-无尽模式].xlsx` 独立配置 `round_intensity_addrate` 和 `fight_scene_id`。第 N 轮强度为征服行 `attack_intensity_baserate` × 无尽行 `round_intensity_addrate`^(N-1)。世界 1 难度 2–10 的无尽场地均为天空石台 `60001`。`CreateInfiniteDifficultyRandom` 仍按征服行预生成道路与备用场地，未配置无尽场地时经 `GetFightSceneId(D, true)` 沿用冻结的 BOSS 场地。

**普通关场地**。世界 1 的 `fight_scene_ids` 从难度 1 到 6 依次扩充。难度 1–3 依次加入树林白天 `10001`、沙漠白天 `20001` 和荒野峡谷白天 `70001`。难度 4 加入平原白天 `40001`，难度 5 加入平原白天花海 `40003`。难度 6–10 均包含树林、沙漠、平原、荒野峡谷的夜晚场地 `10002/20002/40002/70002`，以及平原夜晚花海 `40004`。难度 7（`1000007`）还包含树林雨天 `10003/10004` 和三个平原雨天变体 `40005–40007`。新传送门或首次生成某个难度时从对应池抽取并冻结。已有传送门沿用冻结场地，缺失的场地 ID 按当前池补齐。

**BOSS 决战场地**。世界 1 最后一关按难度读取 `fight_scene_boss_ids`。难度 1 为 `100001`（城镇中心广场），难度 2 为 `30002&100001`（加入玫瑰宫殿），难度 3 为 `30001&30002&100001`（加入地下宫殿），难度 4–10 为 `30001&30002&100001&30004`（加入翡翠宫殿）。创建传送门或首次生成某个难度时等概率抽取并冻结。`GetFightSceneId` 保留已有传送门的有效 `bossFightSceneId`，缺失值按当前场地池补齐。

### 字段一览

| 字段 | 类型 | 含义 |
|------|------|------|
| `id` | long | 编号（约定 `世界*1000000 + 难度`，如 1000001） |
| `world_id` | long | 世界 ID |
| `fight_scene_ids` | string | 普通关战斗场景列表（`&` 分割；传送门创建时按难度随机其一并冻结，见 `GameWorldInfoRandomBean.GetFightSceneId`） |
| `fight_scene_boss_ids` | string | BOSS 关战斗场景列表（`&` 分割；传送门创建时按难度随机其一并冻结） |
| `enemy_ids` | string | 普通敌人池 npcInfoId（`&` 分割） |
| `enemy_boss_ids` | string | **BOSS 敌人池** npcInfoId（`&` 分割） |
| `enemy_boss_fixed_ids` | string | 按世界和难度配置的固定 BOSS 候选 NPC ID，用 `&` 分隔。每个传送门从有效去重的候选中等概率选一只，可填池外的有效 `NpcInfo.id`。留空沿用原随机逻辑。 |
| `enemy_type_num` | string | **普通敌人种类数量**（2026-10 新增）：单值 `3` 或区间 `3-4`；**留空=整池全随机（原逻辑）**。配置后世界生成时从 `enemy_ids` 随机取 N 种不重复敌人并冻结，整个 run（含重新挑战）只用这批 |
| `enemy_boss_type_num` | string | **BOSS 种类数量**（2026-10 新增）：同 `enemy_type_num` 语义，池为 `enemy_boss_ids` |
| `attack_boss_num` | string | **BOSS 数量**，单值 `2` 或区间 `2-5`（空/0 = 不刷 BOSS） |
| `attack_start_num` | int | 第一关敌人数量 |
| `attack_show_time` | float | 单关进攻总时间(秒) |
| `attack_num_addrate` | float | 每关敌人数量倍率 |
| `attack_num_add` | int | 每关额外增加敌人数量 |
| `attack_intensity_baserate` | float | **基础强度倍率**（默认 1，0/不配按 1 处理；该难度**每关恒定生效**，第 1 关也乘；普通敌人与 BOSS 均适用） |
| `attack_intensity_addrate` | float | **每关强度倍率**（默认 1；如 1.1 则每关 HP/护甲/攻击力累计 ×1.1，第 N 关 = `rate^(N-1)`；**普通敌人与 BOSS 均适用**，BOSS 关 N = `figthNumMax`） |
| `fight_num` | string | **关卡总数**，单值或区间 `x-y`（开局随机） |
| `road_num` | string | **道路数量**，单值或区间 `x-y` |
| `road_length` | string | **道路长度**，单值或区间 `x-y` |
| `level` | int | 难度等级（与 world_id 联合作键） |
| `drop_crystal` | int | 敌人死亡掉落魔晶 |
| `reward_crystal` | string | **通关领奖魔晶**：单值 `200` 固定 或 区间 `100-200` 随机（与其它区间字段同 `x-y` 格式） |
| `reward_equip_rarity` | int | 奖励装备稀有度（只决定稀有度；属性加点数量见 `RarityInfo.equip_attribute_add`） |
| `reward_exp` | int | 普通关通关经验 |
| `reward_exp_boss` | int | BOSS 关通关经验 |
| `reward_reputation` | int | **通关声望奖励**：完整通关（打完 BOSS、领奖结束）按难度增加玩家「声望(reputation)」，需先解锁研究 `UnlockEnum.ConquerReputationReward`；world_id=1 的 10 个难度(level 1~10)依次填 1~10 |
| `remark` | string | 备注 |

### 区间字段约定（x 或 x-y）

`attack_boss_num` / `fight_num` / `road_num` / `road_length` / `reward_crystal` / `enemy_type_num` / `enemy_boss_type_num` 均为**字符串区间**（后两者留空=全随机，不按默认值处理）：
- 填单个数 `3` → 固定取 3
- 填区间 `2-5` → 闭区间 `[2,5]` 内随机一个整数

解析统一走 `FightTypeConquerInfoBean.ParseRandomRange(value, defaultValue)`（在 Partial 中；**2026-09 起改为转调框架工具 `RandomUtil.GetRandomIntByRangeString`，语义不变**——x 或 x-y 闭区间随机，该工具同时供挑战100勇士配置表 `FightTypeChallengeHundredInfoBeanPartial` 复用），封装为：

```csharp
fightTypeConquerInfo.GetRandomFightNum();   // 解析 fight_num
fightTypeConquerInfo.GetRandomRoadNum();    // 解析 road_num
fightTypeConquerInfo.GetRandomRoadLength(); // 解析 road_length
fightTypeConquerInfo.GetRandomBossNum();    // 解析 attack_boss_num（默认 0）
```

> ⚠️ 历史上 `fight_num`/`road_num`/`road_length` 曾是 `_min`/`_max` 两个 int 列，现已**合并为单个 string 区间列**，旧字段已不存在。

---

## FightTypeConquerInfoBean(Partial) - 配置 Bean

**文件**：
- `Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBean.cs`（**自动生成，禁改**，由 Excel `生成Entity` 产出）
- `Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBeanPartial.cs`（**手写扩展**，解析/随机逻辑都写这里）

### Partial 中的关键方法

```csharp
// 随机一个战斗场景（isBoss 决定取 fight_scene_boss_ids 还是 fight_scene_ids）
public long GetRandomFightScene(bool isBoss);

// 随机一个敌人 npcId（isBoss=false 取 enemy_ids；isBoss=true 取 enemy_boss_ids）
public long GetRandomEmenyId(bool isBoss);

// 敌人池数组（缓存，isBoss 决定 enemy_boss_ids / enemy_ids）
public long[] GetEnemyIdArray(bool isBoss);

// 敌人种类数量：解析 enemy_type_num / enemy_boss_type_num，未配置(留空)返回 0 = 整池全随机
public int GetRandomEnemyTypeNum(bool isBoss);

// 按配置随出敌人种类集合：未配置返回空列表(全随机)；配置后从池中随机取不重复的 N 种(N 由区间随机，超池取全池)
// 世界生成时调用一次并冻结进 GameWorldDifficultyRandomBean.listEnemyTypeId / listEnemyBossTypeId
public List<long> GetRandomEnemyTypeIdList(bool isBoss);

// 已冻结选择仍有效时保留，否则从候选中抽一只。无有效候选返回 0。
public long GetFixedBossId(long frozenFixedBossId = 0);

// 按 attack_boss_num 从冻结种类或整池随机取 NPC ID，保证所选固定 BOSS 出场。
// 世界生成时调用一次并冻结进 GameWorldDifficultyRandomBean.listEnemyBossSpawnId（战斗出怪 + 弹窗去重展示共用）
public List<long> GetRandomEnemyBossSpawnIdList(List<long> bossTypeIdList, long fixedBossId);
public static void EnsureFixedBossInSpawnList(List<long> bossSpawnIds, long fixedBossId);

// 本难度是否有有效的固定候选或大于 0 的随机 BOSS 数量上限。
public bool HasBossSpawn();

// 区间字段解析
public int GetRandomFightNum();
public int GetRandomRoadNum();
public int GetRandomRoadLength();
public int GetRandomBossNum();
// 转调 RandomUtil.GetRandomIntByRangeString（语义不变；供挑战100勇士表复用同一区间解析）
public static int ParseRandomRange(string value, int defaultValue = 0);

// 难度背景色：解析 bg_color(十六进制字符串如 "#2ECC71")为 Color，空/失败返回白色
// 用于传送门详情弹窗 UIViewDialogPortalDetailsItem.IconBG。bg_color 为难度表新增列，
// 新增列后需在 Unity 运行配置导出工具重新生成 Bean 才会有该字段
public UnityEngine.Color GetBGColor();

// 通关声望奖励：返回 reward_reputation 字段（完整通关后按难度发放的声望值）。
// reward_reputation 为难度表新增列，需在 Unity 重新导出 Bean 后才存在（仿照 GetBGColor 写法）
public int GetRewardReputation();
```

`FightTypeConquerInfoCfg.GetItemData(worldId, difficultyLevel)` 用 `world_id`+`level` 联合查行。
`FightTypeConquerInfoCfg.GetMaxLevel(worldId)` 返回该世界在配置表中存在的最高难度等级（无配置返回 0），用于传送门详情弹窗判断是否展示未解锁的「下一个难度」预览 item。

---

## FightBeanForConquer - 征服战斗运行时数据

**文件**：`Assets/Scripts/Bean/Game/FightBeanForConquer.cs`（继承 `FightBean`）

### 关卡判定

```csharp
public bool IsBossFight()      => figthNumMax > 0 && fightNum >= figthNumMax;       // 当前是最后一关
public bool IsNextBossFight()  => figthNumMax > 0 && fightNum + 1 >= figthNumMax;   // 下一关是最后一关
```

### 初始化（InitData）

- 取 `fightTypeConquerInfo`（按 worldId+difficultyLevel）
- `sceneRoadNum/Length` 来自 `gameWorldInfoRandomData`
- `figthNumMax = gameWorldInfoRandomData.fightNum`，`fightNum = 1`
- 设魔王核心 `fightDefenseCoreData`、收集**当前出战阵容**（`userData.GetLineupFightIndex()`，在传送门详情弹窗 UIDialogPortalDetails 中选择，替代旧写死第 1 套）的全部生物到 `dlDefenseCreatureData`（不再按 `== Idle` 过滤：进阶中的魔物在开始进阶时已被移出阵容，其余 Idle/Fight/Rest 残留状态都应参战；旧 Idle 过滤会误伤上一场残留状态的阵容生物、也会缩小深渊馈赠「复制魔物」的随机池）
- `fightSceneId = gameWorldInfoRandomData.GetFightSceneId(difficultyLevel, IsBossFight())`（读取传送门创建时冻结的普通关/BOSS关场景，同世界重进场地固定；**不再每次 `GetRandomFightScene` 重随**）
- `InitFightAttackData()` 生成首关进攻数据

### 进攻数据生成（InitFightAttackData）—— 含 BOSS 逻辑（重点）

普通波次与 BOSS 出怪先收集为**绝对时间事件**，统一排序后再转成带相对延迟的进攻队列：

1. **普通波次**（BOSS 关与非 BOSS 关一致）：数量 = `CalcCurrentEnemyNum()`（递推 `num = num*addrate + add`，首关 = `attack_start_num`）；把 `[0, attack_show_time]` 均分 `waveNum` 段，每段内随机一个出现时刻；敌人 **优先取本难度冻结的敌人种类**（`gameWorldInfoRandomData.GetDifficultyEnemyTypeIdList(difficultyLevel, false)`，配置 `enemy_type_num` 时非空），为空时回落 `enemy_ids` 整池随机（`GetRandomEmenyId(false)`）。每条普通出怪事件带上**强度倍率** `GetCurrentIntensityRate(fightNum)`（= `attack_intensity_baserate × attack_intensity_addrate^(fightNum-1)`，基础倍率每关恒定、第 1 关也生效），创建时作用到 HP/护甲/攻击力（见 `FightCreatureBean.intensityRate`）。
2. **BOSS 关额外出怪**（`AddBossSpawnEvents(spawnEvents, showTime, intensityRate, bossSpawnIdList)`）：
   - 数量与种类取本难度冻结的 BOSS 阵容 `gameWorldInfoRandomData.GetDifficultyEnemyBossSpawnIdList(difficultyLevel)`。阵容的每个元素对应一只 BOSS。若缺少有效的固定 BOSS，随机替换一个现有名额，空阵容则加入一只。
   - 出现时刻 = `Random.Range(showTime*0.5f, showTime*0.9f)`（进攻总时间**中后段 50%~90%**）
   - 多个 BOSS 在该时刻按 `0.3f` 依次错开入场
   - **首个 BOSS 事件携带全部 BOSS 的 npcId**（`bossShowNpcIds`），用于一次性弹 BOSS 特写 UI
   - 出场阵容一经世界生成即冻结：**重新挑战的 BOSS 数量与种类都一致**，且传送门弹窗按该阵容去重展示的种类 = 实际出场的种类
   - **BOSS 同样享受本关强度倍率** `intensityRate`（与普通敌人取同一 `GetCurrentIntensityRate(fightNum)`，BOSS 关 `fightNum = figthNumMax`），作用到 HP/护甲/攻击力
3. 所有事件按时间排序 → 转 `FightAttackDetailsBean(delay, npcId)` 入队，首个 BOSS 那条带 `bossShowNpcIds`。

> **`intensityRate` 只属于进攻敌人，防守生物/魔王不得继承**：该字段由 `FightCreatureBean.ResetData(float intensityRate = 1f)` 显式赋值（进入即先写倍率再 `RefreshBaseAttribute`，默认 1）；`SetData`（对象池取用入口）调无参重载复位，敌人创建由 `CreateAttackCreature` 传本关倍率。2026-11 修复的正是池残留：防守生物曾从池中继承敌人 ×2.5，BOSS 关重载 `ClearGame` 清池后重建全部退回 ×1，表现为「未出 BOSS 就突然防不住」。

> **强度倍率还叠加终焉议会议案**：`InitFightAttackData` 计算出 `GetCurrentIntensityRate(fightNum)` 后，再 `intensityRate *= userTempData.GetEnemyIntensityRate()`（连乘所有在列议案的 `GetEnemyIntensityRate`）。终焉议会「挑战更强/更弱的敌人」议案(`DoomCouncilEntityEnemyIntensity`, ×2/×0.5)即经此叠加，作用于**下一整场征服 run 所有关卡+BOSS**，run 结束时议案自身在 `TriggerGameFightLogicEndGame` 消耗移除。详见 doom-council-system。**终焉议会议案均不适用于挑战100勇士（有意设计）**：`EnemyIntensity`/`MoreEquip`/`MoreDemonLordEquip` 均以 `gameFightType == Conquer` 判等门控（MoreExp/MoreCrystal 经配置 `class_entity_data` 指向征服流程）——ChallengeHundred 强度由配置行 `attack_intensity_baserate` 自配、奖励由 `CreateRewardListForChallengeHundred` 自配。

### 关卡推进时的数据刷新

```csharp
// 重载场景进 BOSS 关用：保留场上防御生物快照、fightNum++、取冻结的BOSS场景、重算进攻数据
public void InitNextData();
// 同场景继续下一关用：不保留生物（仍在场）、fightNum++、重置进攻计时器、重算进攻数据
public void InitNextDataForContinue();
```

> **`InitNextData` 跳过冲锋自爆生物（isPositionReleased）**：遍历 `dlDefenseCreatureEntity` 保留场上生物时，`fightCreatureData.isPositionReleased == true` 的冲锋自爆型生物（如 6003 哥布林敢死队）**不带入场景重载**——其原占位格可能已被第二只魔物占用，重建会叠格。跳过的同时把 `creatureData.creatureState = CreatureStateEnum.Idle` + `RCDTimeUpdate = 0`（卡片直接回手、无复活 CD，场景重载后卡片按数据状态重建为可放）。同场景续关 `InitNextDataForContinue` 不做此过滤（冲锋者继续冲）。

---

## GameFightLogicConquer - 征服战斗逻辑

**文件**：`Assets/Scripts/Game/Logic/GameFightLogicConquer.cs`（继承 `GameFightLogic`）

### 结算分流（HandleForChangeGameStateSettlement）

```
胜利 → AddLevelExpForLineupCreature（普通关给 reward_exp，BOSS 关给 reward_exp_boss；满级/魔王 IsDemonLord 跳过不加经验）
失败 或 通关BOSS → ClearGameForSimple() + 打开 UIFightSettlement
非BOSS关胜利     → OpenAbyssalBlessingUI()（不清场，保留防御生物 / BUFF）
```

> `reward_exp` 只是给生物累加成长经验 `CreatureBean.levelExp`（满级不再加）；经验达标后的**升级走"祭坛献祭"**，见 [`sacrifice-system`](../sacrifice-system/SKILL.md) Skill。

> **通关 BOSS 领奖 = 消费预生成奖励（预览即实领）**：`ActionForUIFightSettlementNext` 取 `gameWorldInfoRandomData.GetDifficultyReward(difficultyLevel)` 作基础奖励，调 `RewardSelectBean.InitDataForReward(baseReward, fightTypeConquerInfo, rewardAddItemNum)`。深渊馈赠「奖励多多」的额外件数 `rewardAddItemNum`（装备道具，生成不出装备兜底魔晶）在预生成基础奖励**之后追加**；可选数量 `selectNumMax += rewardAddSelectNum` 并钳制到 `listReward.Count - 1`（首箱保底自动开启不占选择次数）。

### 关卡推进

```csharp
GoToNextLevel()
  ├─ IsNextBossFight() → StartNextGameForBoss()       // InitNextData + 清场 + Mask + 重载BOSS场景
  └─ else              → ContinueNextLevelInSameScene() // InitNextDataForContinue + 重开UIFightMain + 继续Gaming
```

### 主要回调

| 回调 | 时机 / 作用 |
|------|------------|
| `ActionForUIFightAbyssalBlessingSelect(info)` | 选了深渊馈赠 → `FightBeanForConquer.AddAbyssalBlessing` → `GoToNextLevel` |
| `ActionForUIFightAbyssalBlessingSkip()` | 跳过馈赠 → `GoToNextLevel` |
| `ActionForUIFightSettlementNext()` | 结算「下一步」：通关BOSS→**消费预生成奖励**（预览即实领）：取 `gameWorldInfoRandomData.GetDifficultyReward(difficultyLevel)` 作基础奖励，调 `RewardSelectBean.InitDataForReward(baseReward, fightTypeConquerInfo, rewardAddItemNum)` → `UIRewardSelect.SetData(..., isClearLastGame: true)`（进领奖前 `ClearGame` 卸载BOSS战斗场景，否则战斗场景会叠加残留在领奖场景上）；失败→`EndGameAndReturnToBase` |
| `ActionForUIRewardSelectEnd()` | 领奖结束（=完整通关）：触发 `Achievement_ConquerComplete`(worldId, 难度) + `AddReputationForConquerComplete(fightTypeConquerInfo)` 发放通关声望 → `EndGameAndReturnToBase`（存档前发放，随存档落盘） |

### 通关声望奖励（AddReputationForConquerComplete）

完整通关（`ActionForUIRewardSelectEnd` 领奖结束）时给玩家发放「声望(reputation)」：

```csharp
// 研究门控：先判断是否解锁「征服通关获得声望」研究，再按难度配置发声望
private void AddReputationForConquerComplete(FightTypeConquerInfoBean conquerInfo)
{
    if (!userData.GetUserUnlockData().CheckIsUnlock(UnlockEnum.ConquerReputationReward)) return;
    userData.AddReputation(conquerInfo.GetRewardReputation());   // 声望≤0 不发放
}
```

- 声望值 = `conquerInfo.GetRewardReputation()`（= 难度表 `reward_reputation` 列，world_id=1 各难度依次 1~10）。
- 在 `EndGameAndReturnToBase` **存档前**调用，随 `SaveUserData` 一起落盘。
- 声望系统（第二货币，与魔晶并列，终焉议会消耗它）本已存在于 `UserDataBean.reputation` + `AddReputation(long)`，本功能只是**新增一个获取来源**，未新建声望系统。
- 研究节点/解锁配置见 [`research-system`](../research-system/SKILL.md) 的「征服通关获得声望」节点（unlock_id 100200004，前置=终焉议会 DoomCouncil）。

### 返回基地（EndGameAndReturnToBase）

清深渊馈赠 → 还原阵容生物战斗状态(`RestoreDefenseCreatureFightState`) → `SaveUserData` → 回基地。

### 重新挑战（ESC 系统界面，2026-10 新增）

征服支持重新挑战（`IsCanRestartFight()=true`）：ESC 系统界面「重新挑战」确认后，以同一 `gameWorldInfoRandomData` 重建 `FightBeanForConquer` 从第 1 关重开（不回基地）；深渊馈赠、`rewardAddItemNum`/`rewardAddSelectNum`、馈赠刷新已用次数等 run 级数据随新 bean 归零重建。通用流程（清馈赠/还原阵容状态/落盘/重进场景）见 game-fight-system SKILL「重新挑战」节。

---

## BOSS 关特写 UI (UIDialogBossShow)

**文件**：`Assets/Scripts/Component/UI/Dialog/UIDialogBossShow.cs`、数据 `Assets/Scripts/Bean/UI/DialogBossShowBean.cs`（`List<long> npcIds`）

- BOSS 出怪时由 `GameFightLogic.UpdateGameForAttackCreate` 检测到出怪数据带 `bossShowNpcIds` → 调 `GameFightLogic.ShowBossDialog(ids)` → `UIHandler.Instance.ShowDialogBossShow(DialogBossShowBean)`。
- 特写 UI 内部会把 `Time.timeScale` 临时压到 `0.01`（慢镜头），淡入展示约 2 秒后淡出并自动 `DestroyDialog` 还原时间。
- BOSS 生物与普通进攻生物共用 `CreateAttackCreature`。BOSS 的 NPC ID 来自冻结阵容，击杀所有进攻生物后才能通关。

> 出怪→弹特写的钩子在基类 `GameFightLogic.UpdateGameForAttackCreate` / `ShowBossDialog`，模式无关；征服模式只负责往 `bossShowNpcIds` 填数据。

---

## 进入征服模式（入口）

```csharp
GameWorldInfoRandomBean gameWorldInfoRandomData = ...;        // 世界随机数据(含难度/道路/关卡数)
FightBeanForConquer fightData = new FightBeanForConquer(gameWorldInfoRandomData);
WorldHandler.Instance.EnterGameForFightScene(fightData);      // 加载场景并跑 GameFightLogicConquer
```

实际触发点：
- `Assets/Scripts/Component/UI/Game/BasePortal/UIViewBasePortalItem.cs`（基地传送门）
- `Assets/Scripts/Component/UI/Game/GameWorldMap/UIViewGameWorldMapPoint.cs`（世界地图节点）
- `Assets/Scripts/Game/Launcher/LauncherTest.cs`（测试直入）

### 随机数据 & 难度

- `GameWorldInfoRandomBean.SetRandomDataForConquer()`（`GameWorldInfoBeanPartial.cs`）：创建传送门时一次性把 `1~已解锁最高难度` 逐档用 `GetRandomRoadNum/RoadLength/FightNum` 随出，缓存进 `listDifficultyRandom`（每档一个 `GameWorldDifficultyRandomBean`），默认难度取已解锁最高。
- **敌人种类冻结（2026-10）**：`CreateDifficultyRandom` 逐档把 `enemy_type_num`/`enemy_boss_type_num` 随出的种类集合存进 `GameWorldDifficultyRandomBean.listEnemyTypeId`/`listEnemyBossTypeId`（未配置=空列表）；BOSS 另外冻结**出场阵容** `listEnemyBossSpawnId`（`attack_boss_num` 数量 × BOSS 种类一次随出，每个元素=一只 BOSS，见 `FightTypeConquerInfoBeanPartial.GetRandomEnemyBossSpawnIdList`）。取用统一走 `GameWorldInfoRandomBean.GetDifficultyEnemyTypeIdList(D, isBoss)` / `GetDifficultyEnemyBossSpawnIdList(D)`：**老存档字段为 null 时按配置懒补齐并写回**（这些字段**不要初始化为空列表**，否则无法区分「老存档未生成」与「未配置」）；非征服模式返回 null。战斗（`FightBeanForConquer`，普通用种类、BOSS 用出场阵容）与传送门弹窗（`UIDialogPortalDetails`，BOSS 展示 = 出场阵容去重后的种类）读同一份，保证「预览=实际出怪」，且重新挑战沿用同一批。**弹窗展示受设施研究 `UnlockEnum.PortalPreviewCreature`(100300011「进攻目标预览」，前置=奖励预览，1000 魔晶；100勇士与征服共用) 门控**——未解锁时整个敌人列表不显示（`FightBeanForConquer` 的出怪不受影响，只是不预览）。无尽模式复用同表行但不冻结/不使用（保持整池全随机）。
- `SetDifficultyLevel(level)`：切换/初始化难度时调用，把当前 `difficultyLevel` 及 `roadNum/roadLength/fightNum` 同步为该难度缓存的随机值——`FightBeanForConquer` 与传送门详情气泡 `UIPopupPortalDetails` 都直接读这些字段，故切换难度后必须同步才能反映新难度。
- 每档从固定 BOSS 候选中选一只并存入 `GameWorldDifficultyRandomBean.enemyBossFixedId`。候选内仍有效的选择继续沿用，旧档缺少选择或选择失效时重新抽取并补入既有阵容。其他名额照常从原池或冻结种类随机，也可能抽到其他候选。清空候选后，新阵容使用原随机规则，既有阵容继续冻结。世界 1 难度 2–10 的候选来自各档相对上一难度新增的 BOSS，难度 1 留空。
- `GetDifficultyRandom(level)`：取某难度缓存数据，缺失（老存档/仅预览的未解锁难度）时懒生成并缓存，保证同一难度数值稳定。气泡按各 item 自身难度取数。
- 难度解锁存档：`UserUnlockBean.GetUnlockGameWorldConquerDifficultyLevel`。

> **挑战100勇士旁路（ChallengeHundred）**：`SetGameFightTypeRandom(worldId, listExistWorld)` 在随机世界模式**之前**优先判定挑战100勇士出现概率（研究 `UnlockEnum.ChallengeHundredShowRate` 等级×10%；**全场只刷 1 个**——`listExistWorld` 已存在该模式则跳过判定，无尽同理）：上限取**独立难度链** `GetUnlockChallengeHundredDifficultyLevel(worldId)`，命中且有匹配配置行（`FightTypeChallengeHundredInfoCfg.GetRandomRow`）时，该传送门世界生成为 ChallengeHundred 并走 `SetRandomDataForChallengeHundred`——按 `1~最高已解锁` **逐难度预生成** `listChallengeHundredRandom`（每档冻结配置行 id/道路数长度/固定 `fightNum=1` 单关/3 箱奖励），默认难度=最高；`SetDifficultyLevel` 同步当前活动难度的 `challengeHundredRowId`。各档分别保存奖励列表和装备池签名，`GetChallengeHundredReward(difficultyLevel)` 在签名失效时重生成该档奖励。传送门生成后通过研究新解锁的难度由 `GetChallengeHundredRandom(difficultyLevel)` 首次访问时生成并冻结。传送门详情弹窗可切换100勇士难度（难度1默认可用），气泡/进入流程细节见 [`portal-system`](../portal-system/SKILL.md)。

#### 奖励预生成与冻结（预览即实领）

- **创建即冻结奖励**：`CreateDifficultyRandom` 生成每档 `GameWorldDifficultyRandomBean` 时，除 roadNum/roadLength/fightNum 外，**一并按难度预生成并冻结**该档的通关奖励列表 `listReward`，同时记录 `rewardUnlockSign`（= 生成那一刻的「装备奖励池解锁签名」）。传送门详情气泡展示的奖励就是这份预生成数据，**预览即实领**（领奖时直接消费这份冻结奖励，不再二次随机）。
- `GameWorldInfoRandomBean.GetDifficultyReward(difficulty)`：取该难度预生成奖励。**两种情况会重新生成并刷新签名**：① `listReward` 为空（老存档无此字段）；② 解锁了新魔物掉落致装备奖励池签名变化（`rewardUnlockSign != RewardSelectBean.GetConquerEquipPoolSign()`）。重新生成走 `RewardSelectBean.CreateRewardListForConquer(fightTypeConquerInfo)`。
- **解锁重生成机制**：魔物掉落装备需研究解锁（生物分支 `EquipReward*`）。解锁新魔物掉落后，`GetConquerEquipPoolSign()`（= 可生成装备的已解锁生物模型数量，见 `RewardSelectBean.GetUnlockCreatureModelIdsForEquip()`）变化 → 传送门预生成奖励在下次 `GetDifficultyReward` 时按新池重新生成。
- 奖励生成单一真实源是 `RewardSelectBean`（见 [`fight-reward-system`](../fight-reward-system/SKILL.md)）：`CreateRewardListForConquer(conquerInfo)` 静态产出 `List<ItemBean>`；私有 `CreateItemEquip/CreateItemCrystal` 现吃 `FightTypeConquerInfoBean`。
- **领奖时的议案干预**：`ActionForUIFightSettlementNext` 取 `baseReward` 后，若终焉议会「想要更多装备/魔王装备」议案在列（`UserTempBean.HasDoomCouncilMoreEquip()` / `HasDoomCouncilMoreDemonLordEquip()`，魔王优先），用 `RewardSelectBean.CreateRewardListForConquerAllEquip` 将基础奖励重生成全装备（仅实领替换、预览不同步；详见 [`doom-council-system`](../doom-council-system/SKILL.md)）。

#### 传送门详情气泡四项预览受「设施」研究门控

- `UIPopupPortalDetails`（`Assets/Scripts/Component/UI/Popup/UIPopupPortalDetails.cs`）展示四项预览 + 奖励道具，每项受对应「设施」研究节点解锁门控（`UserUnlock.CheckIsUnlock(UnlockEnum)`，未解锁则该详情项整行隐藏；奖励区不显示）：
  - **线路数(roadNum)** → `UnlockEnum.PortalPreviewRoadNum`(100300002)
  - **关卡数(fightNum)** → `UnlockEnum.PortalPreviewFightNum`(100300003)
  - **路径长度(roadLength)** → `UnlockEnum.PortalPreviewRoadLength`(100300004)，UI 文本 id 414
  - **奖励道具** → `UnlockEnum.PortalPreviewReward`(100300005)，按 `GetDifficultyReward` 预生成奖励实时生成
  - **名字行始终显示**（不门控）。**无尽模式不展示关卡数/路径长度/奖励**。
- 这四个 `UnlockEnum` 在 `excel_research_info` 新增 4 个设施节点（`research_type=1`，`unlock_id` 同上）+ `excel_unlock_info` + 多语言；详见 [`research-system`](../research-system/SKILL.md)。

---

## FightModeEditorWindow - 战斗模式编辑工具（原 FightTypeConquerEditorWindow）

**文件**：主窗口 `Assets/Editor/FightModeEditorWindow.cs`（菜单：游戏/战斗模式编辑，标题「战斗模式编辑工具」）＋ 征服页签 `Assets/Editor/FightModeEditorTabConquer.cs`。主窗口只负责页签栏（`GUILayout.Toolbar`，现有 征服模式/挑战100勇士/无尽模式 三页签）与持有各页签实例（切页签不丢状态），各模式页签继承 `FightModeEditorTabBase`（`Init()`/`OnGUI()`）自绘；**挑战100勇士页签见 `FightModeEditorTabChallengeHundred.cs`（portal-system skill）**，**无尽模式页签见 `FightModeEditorTabInfinite.cs`（编辑 `excel_fight_type_infinite_info`，行下拉+字段编辑+新增/删除行+保存+导出Json，详见 editor-extension-system skill）**。

以下为**征服页签**（FightModeEditorTabConquer）的编辑能力：

- 按世界和难度浏览配置。区间字段使用字符串输入框，格式说明放在提示文字中。敌人配置区依次显示「敌人列表」「Boss列表」「固定BOSS候选」「敌人种类数量」「Boss种类数量」和「Boss数量」。「固定BOSS候选」支持列表和文本编辑，逐行输入 ID 或按 NPC 名称下拉选择，也可点击相邻难度的对比格复制。
- **窗口布局**：顶部工具栏（刷新数据/导出 JSON/打开 4 张 Excel 表，toolbar 小按钮单行固定）＋ 选择区固定不滚动（世界 Popup ＋ 难度 1~10 页签 toggle ＋「加载数据」按钮；状态行显示当前编辑信息，选择已变更未加载/有未保存修改时橙色提示）＋ 中间编辑区滚动 ＋ 底部保存栏固定（保存按钮显示变更数、无变更禁用）。
- **ID 列表字段**（`fight_scene_ids`、`fight_scene_boss_ids`、`enemy_ids`、`enemy_boss_ids`、`enemy_boss_fixed_ids`）共用列表与文本编辑。列表中每行可手输 ID 或用 `DrawIdDropdown` 按名称选择。场景选项取自 FightScene，敌人选项取自 NpcInfo。文本模式可直接编辑 `&` 分隔的 ID。
- **前后难度对比**：编辑区每个数值字段一行七列——左=前3难度(`level-3~-1`，远→近)只读值 / 中=当前难度可编辑 / 右=后3难度(`level+1~+3`，近→远)只读值，与当前值不同的对比单元格会**高亮**，方便跨难度调数值；ID 列表字段的对比行与标量字段同一网格对齐，中间列放当前值名字摘要格，两侧单元格**显示解析后的具体名字**（`DrawIdListCompareCells`/`DrawIdListCompareCell`，名字以、连接+自动换行，tooltip 为每行 "id 名字" 完整列表，差异判定仍按原始 ID 串）。`LoadData` 中在同一 world 内一次遍历按难度偏移填充 `prevBeans[3]`(level-1~-3，索引0=最近)/`currentBean`/`nextBeans[3]`(level+1~+3)；对比值一律用 `GetFieldValueStr` 反射按字段名读取（只读展示，不参与保存）。
- **修改高亮**：当前值与加载时原始值（`originalBean` 深拷贝）不同的字段，编辑框淡黄底标记（`IsFieldModified` + `ModifiedBgColor`），保存栏与选择区同步显示变更数（`CountChanges`）。
- **参数可复制**：支持以下操作。① 点击任意对比单元格（`DrawCompareCell` 返回 bool，`DrawCompareCells` 一次画一侧3格并返回被点 Bean）把该字段对应难度的值复制到当前；② 编辑区顶部按难度排列的 6 个一键复制按钮（`CopyAllFrom` 反射整表覆盖，**跳过 id/world_id/level**）；③ 场景配置区「复制/粘贴」按钮整组复制 `fight_scene_ids` + `fight_scene_boss_ids`（`CopySceneConfig`/`PasteSceneConfig`），复制后切换其他难度加载并粘贴，来源世界/难度显示在按钮旁，粘贴可连续复用。④ BOSS 战斗场景列表首行的「复制/粘贴」单独操作 `fight_scene_boss_ids`，支持跨难度粘贴空列表。粘贴只改内存 `currentBean`，点「保存到Excel并生成Json」后写回。
- 「保存到Excel并生成Json」：用**反射按字段名**对比变更写回 Excel，并 `RegenerateJson` 重新导出 JSON（同样按字段名 + `Convert.ChangeType` 反射赋值）。
- 改字段结构（增删列）后需保证 Excel 表头与 Bean 字段名一致，否则反射赋值会跳过该列。

---

## 关键文件速查

| 功能 | 路径 |
|------|------|
| 征服战斗逻辑 | `Assets/Scripts/Game/Logic/GameFightLogicConquer.cs` |
| 征服战斗数据 | `Assets/Scripts/Bean/Game/FightBeanForConquer.cs` |
| 战斗基类 / 出怪钩子 | `Assets/Scripts/Game/Logic/GameFightLogic.cs`（UpdateGameForAttackCreate / ShowBossDialog） |
| 进攻队列数据 | `Assets/Scripts/Bean/Game/FightAttackBean.cs`（含 bossShowNpcIds） |
| 配置 Bean（禁改） | `Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBean.cs` |
| 配置 Bean 扩展 | `Assets/Scripts/Bean/MVC/Game/FightTypeConquerInfoBeanPartial.cs` |
| 随机数据生成 | `Assets/Scripts/Bean/MVC/Game/GameWorldInfoBeanPartial.cs`（SetRandomDataForConquer / CreateDifficultyRandom / GetDifficultyReward） |
| 奖励生成单一真实源 | `Assets/Scripts/Bean/Game/RewardSelectBean.cs`（CreateRewardListForConquer / InitDataForReward / GetConquerEquipPoolSign） |
| 传送门详情气泡（四项预览+奖励，研究门控） | `Assets/Scripts/Component/UI/Popup/UIPopupPortalDetails.cs` |
| BOSS 特写 UI | `Assets/Scripts/Component/UI/Dialog/UIDialogBossShow.cs` |
| BOSS 特写数据 | `Assets/Scripts/Bean/UI/DialogBossShowBean.cs` |
| Excel 源表 | `Assets/Data/Excel/excel_fight_type_conquer_info[战斗-征服模式].xlsx` |
| 导出 JSON | `Assets/Resources/JsonText/FightTypeConquerInfo.txt` |
| 无尽配置 Bean（禁改）/扩展 | `Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBean.cs` / `FightTypeInfiniteInfoBeanPartial.cs`（无尽逐轮强度倍率 `GetRoundIntensityRate` 和专属场地 `fight_scene_id`） |
| 配置编辑器 | `Assets/Editor/FightModeEditorWindow.cs`（主窗口）+ `Assets/Editor/FightModeEditorTabConquer.cs`（征服页签）+ `Assets/Editor/FightModeEditorTabInfinite.cs`（无尽页签） |
| 难度解锁存档 | `Assets/Scripts/Bean/Game/UserUnlockBean.cs`（GetUnlockGameWorldConquerDifficultyLevel） |

---

## 注意事项

1. **配置唯一真实源是 Excel**：任何数据变更必须改 `excel_fight_type_conquer_info`，再由 Unity 编辑器（ExcelEditorWindow 或 战斗模式编辑工具 FightModeEditorWindow 的征服页签）导出 JSON；只改 JSON 下次导出会被覆盖。
2. **Bean 自动生成禁改**：`FightTypeConquerInfoBean.cs` 改结构要改 Excel 表头后重新「生成Entity」；解析/辅助逻辑写到 `FightTypeConquerInfoBeanPartial.cs`。
3. **区间字段是字符串**：`attack_boss_num`/`fight_num`/`road_num`/`road_length` 用 `x` 或 `x-y`；统一走 `ParseRandomRange`，别再当 int 读。
4. BOSS 关照常从 `enemy_ids` 安排普通波次，并按冻结的 BOSS 阵容额外刷怪。
5. **BOSS 特写只弹一次**：仅「首个 BOSS 出怪事件」带 `bossShowNpcIds`；多 BOSS 不要每只都弹。
6. **关卡推进两条路**：下一关是 BOSS → 重载场景（`StartNextGameForBoss`/`InitNextData`）；否则同场景继续（`ContinueNextLevelInSameScene`/`InitNextDataForContinue`），后者**不要**重建卡片以免丢卡片状态。重载场景时 `isPositionReleased` 的冲锋自爆生物会被跳过不带入（防叠格），其卡片直接回手可再放。
7. **结算分流**：非 BOSS 关胜利只弹深渊馈赠、不清场；失败/通关 BOSS 才走 `UIFightSettlement` 完整结算。
8. **存盘前还原状态**：返回基地前必须 `RestoreDefenseCreatureFightState`，否则阵容生物中间状态写进存档会导致回基地「只剩 1 个」。
9. **敌人种类只认冻结数据**：`FightBeanForConquer` 出怪时禁止直接 `GetRandomEmenyId` 决定种类（那只在未配置时兜底），必须优先 `gameWorldInfoRandomData.GetDifficultyEnemyTypeIdList(D, isBoss)`，否则「世界生成时固定、重新挑战一致」会被破坏；新难度/老存档统一走该方法（内部懒补齐），不要自己 `list.Find`。

---

## 关联 Skill 与 Agent

- 传送门世界选择 / 进入 / 难度选择 / 详情气泡（进入征服的上游）：`game-portal` agent + `portal-system` skill
- 战斗逻辑基类 / 其他战斗模式：`game-fight-logic` agent + `game-fight-system` skill
- 关卡间深渊馈赠：`game-abyssal-blessing` agent + `abyssal-blessing-system` skill
- 战斗结算 / 通关领奖 / 掉落：`game-fight-reward` agent + `fight-reward-system` skill
- 进攻/防御生物、魔王核心：`game-creature` agent + `creature-system` skill
- 敌人 AI 行为：`game-ai` agent + `ai-system` skill
- BUFF / 属性管线：`game-buff` agent + `buff-system` skill
- 配置表 Excel 导入导出：`data-excel` agent + `excel-io` skill
- BOSS 特写等弹窗 UI：`ui-dialog` agent + `ui-framework` skill
- 成就统计（征服通关）：`game-achievement` agent + `achievement-system` skill
