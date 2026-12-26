---
name: gashapon-system
description: Demon Lord Roguelike 游戏的孕育系统（又叫扭蛋系统 / Gashapon）开发指南。使用此SKILL当需要创建或修改孕育/扭蛋逻辑、扭蛋机商店、抽蛋随机生物、破蛋动画、稀有度随机、扭蛋配置表、孕育解锁条件、孕育UI等，包括 GashaponMachineLogic 扭蛋逻辑、GashaponMachineBean/GashaponItemBean 运行时数据、StoreGashaponMachineInfoBean 配置、UIGashaponMachine 扭蛋商店、UIGashaponBreak 破蛋界面、GashaponMachine_* 事件常量、UnlockEnum.GashaponMachine 解锁等。
watched_files:
  - Assets/Scripts/Game/Logic/GashaponMachineLogic.cs
  - Assets/Scripts/Game/Logic/GashaponEggView.cs
  - Assets/Scripts/Game/Logic/GashaponShell.cs
  - Assets/Scripts/Game/Logic/GashaponLight.cs
  - Assets/Resources/GashaponLight.shader
  - Assets/Resources/GashaponShard.shader
  - Assets/Scripts/Component/Game/Scene/ScenePrefabForBase.cs
  - Assets/Scripts/Common/GashaponSounds.cs
  - Assets/Scripts/Bean/Game/GashaponMachineBean.cs
  - Assets/Scripts/Bean/Game/GashaponItemBean.cs
  - Assets/Scripts/Bean/MVC/Game/StoreGashaponMachineInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/StoreGashaponMachineInfoBeanPartial.cs
  - Assets/Scripts/Component/UI/Game/GashaponMachine/
  - Assets/Scripts/Component/UI/Game/GashaponBreak/
  - Assets/Scripts/Component/UI/Common/Store/UIViewStoreItemPartialGashaponMatchine.cs
  - Assets/Resources/JsonText/StoreGashaponMachineInfo.txt
---

# 孕育系统（扭蛋系统 / Gashapon）开发指南

> **命名说明**：游戏内功能名为「孕育」，代码与配置中一律用 **Gashapon / 扭蛋机** 命名。本文「孕育」「扭蛋」指同一系统。

## 核心概念

玩家在基地的孕育界面花费**魔晶 (crystal)** 选择一种生物族群（人类/骷髅/史莱姆/魅魔/牛头人/哥布林/兽人）并购买 1/5/10 个「蛋」，整批魔物在演出前生成并入账（随机皮肤、属性和稀有度），画面逐蛋揭示已入账的结果。可消耗魔晶**重置**重新抽，或**结束**返回基地。

### 解锁前置
孕育系统需要解锁：`UnlockEnum.GashaponMachine = 100400000`。入口按钮在 `UIBaseCore`（`ui_ViewBaseCoreItemFunction_Gashapon`），未解锁时隐藏；点击 `OnClickForGashapon` → `OpenUIAndCloseOther<UIGashaponMachine>()`。各扭蛋商品本身还有独立的 `pre_unlock_ids` 前置解锁。

### 可抽职业速查（29 个）

7 族 29 个职业的攻击方式、基础属性（HP/护甲/攻击/CMP/RCD/索敌）、自带固有能力（暴击/闪避/暴击伤害）、元素异常概率，见 creature-system 技能的参考表 **[reference/gacha-creature-classes.md](../creature-system/reference/gacha-creature-classes.md)**。

- **职业差异不只在属性**：部分职业靠 `CreatureInfo.creature_buff` 出生自带 BUFF——6001 哥布林刺客（闪避 50%/暴击 50%/暴伤 200%）、2001 骷髅战士（闪避 20%）、1002 人类弓箭手 & 2002 骷髅投手（暴击 20%/暴伤 200%）、7001 兽人战士（HP<50% 狂暴 ATK+50%）。**CRT/EVA/CDMG 不在 `CreatureInfo` 属性列里**，基础值 `0/0/1.5`，全靠这类 BUFF。
- 骷髅族（2001~2004）全员 `attack_search_back=1`：正面无目标时可**转身攻击身后**。
- 元素异常概率配在 `excel_attackmode_info.buff`（格式 `BUFFID:创建概率`）：法师系 25%，骷髅法师（单体）50% 且用强化版 DEBUFF。

## 系统架构

```
UIGashaponMachine (BaseUIComponent)  扭蛋商店列表
    │  InitStoreListData(): 遍历配置, 按 pre_unlock_ids 过滤已解锁项
    │  点击购买 → 解析 creature_ids / 收集随机生物数据
    │            → StartGashaponMachine()
    │            → GameHandler.Instance.StartGashaponMachine(GashaponMachineBean)
    ▼
GameHandler.StartGashaponMachine(GashaponMachineBean)
    │  准备候选 GashaponMachineLogic → PreGame()
    ▼
GashaponMachineLogic (BaseGameLogic)   扭蛋玩法逻辑
    │  PreGame → TryCreateGashaponBatch() → TryCommitGashaponBatch()
    │           → 提交成功后设为活动逻辑 → BeginGashaponPresentation()
    │  StartGame → ProcessForShowEgg → ProcessForFocusEgg(聚焦第一个蛋)
    │  EventForEggBreak → GashaponEggView.Break → UIGashaponBreak.InitForBreak
    │  EventForNextEgg / EventForReset(再扣费重抽) / EventForEnd
    ▼
UIGashaponBreak (BaseUIComponent)   破蛋交互界面
    │  状态机: Show(待破) → Break(显示生物卡) → End(总览+重置/结束)
    │  按钮通过 GashaponMachine_* 事件回传给 Logic
    ▼
GashaponItemBean (单个蛋)
    │  creatureData: CreatureBean   isBreak: bool
    │  构造时 RandomSkill / RandomAttribute / RandomRarity
    │
UserDataService.TrySaveGashaponBatch()   // 恢复日志提交与回放
```

## 数据类型

孕育整批生成后由 `GameDataManager.TryCommitGashaponBatch` 提交魔晶、抽取计数与背包魔物。`UserDataService.TrySaveGashaponBatch` 原子写入同槽位 `GashaponPending_{slot}` 日志作为提交点，快照包括主档、背包生物和成就。读档或再次保存前幂等回放，三份文件完成后清除日志。日志写入前失败回滚本批内存，保存成功后才通知扣款并进入演出。

`UIGashaponMachine` 先验证商品索引和抽取候选，`PreGame` 处理余额、整批生成与入账，重置也走此入口。余额不足、生成失败或写入日志失败时保留当前界面。孕育失败提示为 UIText `2000034`。

`GameHandler.StartGashaponMachine` 先准备候选孕育逻辑，`PreGame` 只在整批成功提交后将它设为活动实例并播放破壳演出。首次失败继续保留基地逻辑，重置失败保留原批结果。

### 运行时数据（`Assets/Scripts/Bean/Game/`，非自动生成可直接改）
- **GashaponMachineBean** —— 本次抽蛋上下文
  - `gashaponNum` 蛋数量(=buy_num)、`payCrystal` 单次魔晶价(重置时复用)、`listCreatureRandomData` 可抽生物列表
  - `GashaponMachineCreatureStruct { creatureId; randomCreatureMode }` 单个可抽生物 + 随机皮肤映射
- **GashaponItemBean** —— 单个蛋
  - `creatureData: CreatureBean`、`isBreak: bool`
  - 构造 `GashaponItemBean(creatureId, gashaponMachineCreature)` 内部依次：`RandomSkill()` 随机皮肤 → `RandomAttribute()` 随机属性 → `RandomRarity()` 随机稀有度
  - **随机属性共用逻辑**：`RandomAttribute()` 委托 `CreatureBean.RandomAttributeForCreate(userData)`（位于 `CreatureBeanPartial.cs`，点数取 `UserLimmitBean.gashaponRandomAttributeNum`，基础值默认5，`<=0` 不加点；**随机池按 `creatureInfo.show_attribute` 配置过滤**——如烂泥/毒液史莱姆 3003/3004 池内只有 ATK，只会随机到攻击力，底层 `CreatureAttributeBean.AddRandomAttributeForCreate(addNum, pool)` 空池兜底默认 HP/DR/ATK/ASPD）
  - **初始魔物固定属性（不再随机）**：新建存档赠送的 3 个初始魔物（`UIMainCreate.OnClickForCreate`）改用 `CreatureBean.FixedAttributeForCreate(userData, attributeType)` —— 点数预算同样取 `UserLimmitBean.gashaponRandomAttributeNum`，但全部固定堆到单一属性：`NpcId1→HP`、`NpcId2→DR`、`NpcId3→ASPD`（底层 `CreatureAttributeBean.AddFixedAttributeForCreate`，单点增量复用 `CreatureUtil.GetAttributePointAddValue`：HP/DR 每点+10、ASPD 每点+1，故 5 点 = HP+50 / DR+50 / ASPD+5）；注意该场景存档尚未 `SetUserData`，需显式传入新建的 `UserDataBean`
  - **稀有度随机**：依次判定 UR→SSR→SR→R→N，每档由 `UnlockEnum.GashaponRarity*` / `GashaponRarity*Rate` 控制是否开放与成功率；命中后通过 `BuffTypeEnum.CreatureRarity*` 从对应 `buff_type`(11=R/12=SR/13=SSR) 的 BUFF 池随机抽 1 条叠加给生物（存入 `CreatureBean.dicRarityBuff`），高稀有度会叠加各低档各 1 条（如 SSR 给 R+SR+SSR 各 1）
  - **稀有度 BUFF 生成**。`RandomRarity()` 定好稀有度后调用 `CreatureBean.RandomRarityBuffForCreate()`（`CreatureBeanPartial.cs`）。从 R 档起逐级走 `BuffUtil.CreateRandomRarityBuff(rarityEnum)`，每档从完整 `buff_type` 池抽取一条并写入 `dicRarityBuff`。测试面板 `UITestBase.OnClickForAddTestCreature` 复用逐级发放，升阶药水复用单档随机。基地魔物进阶走 `BuffUtil.CreateAscendRarityBuff` 按素材继承。
  - **稀有度 BUFF 分档规则（buff_type 11/12/13）**。效果档位由配置指定，孕育按 `buff_type` 从完整奖池抽取。
    - **R(11)=纯属性 BUFF**：只做属性数值加/减益、常驻无触发。现池含 HP/DR/ATK 增益(+10~20%)、ASPD 攻速增益(+50~100%)、RCD 召唤CD减益、CMP 召唤魔力消耗减益(均 -25~50%，负 rate)；可扩展 MSPD/CRT/EVA（**无 HPRegeneration 生命回复属性**，实际枚举 index11=MPF 魔法回复、且游戏无被动回血刻）。类统一 `BuffEntityAttribute`。RCD/CMP 减益：RCD 走 `GetAttribute(RCD, true)`（含深渊馈赠按需叠加，原 GetRCD 已并入）、CMP 走 `GetAttribute(CMP)`（基础CMP×(1+等级/稀有度增加倍率)后再叠加BUFF；`GetAttributeInt(CMP)` 为 int 封装）。
    - **SR(12)=条件/周期被动触发 BUFF**：累计造成/受到伤害、击杀数、血量阈值或按周期触发后生效；类 `BuffEntityConditional*`(非死亡)/`Periodic*`/`Pecurrent`。
    - **SSR(13)=特殊类 BUFF**：死亡重生/死亡反击/死亡区域治疗/克隆增殖/生成改变水晶掉落等质变效果；类 `BuffEntityConditionalDead*`/`BuffEntityInstant*` 等。
    - 高稀有度累积低档：SSR 生物 = R+SR+SSR 各 1、SR 生物 = R+SR 各 1。新增稀有度 BUFF 需在 `excel_buff_info` + 多语言 `excel_language[BuffInfo]` 配表；R 属性类自动进池，SR/SSR 需配对应实体类。**完整分档表与设计自检见 buff-system SKILL「扭蛋/稀有度 BUFF 分档设计规则」（单一真实源）**
    - 所有职业均可获得周期和条件追加攻击词条。战斗排队时由 `BuffUtil.CanPerformBuffAttack` 检查攻击模块，跳过无有效攻击模块、冲锋自爆和主动自爆的魔物。
    - SSR 池共 11 条。「策反死者」的骷髅战士数量、「震撼到场」的击退格数均在孕育或进阶生成词条时抽定为 1～3，保存在各自的 `BuffBean.trigger_value`。战斗中按该数值触发，进阶按同词条最强素材保底。策反战士的三项继承属性在击杀时按死者最终值取样。

### 配置数据（`StoreGashaponMachineInfoBean`，自动生成 → 扩展写 Partial）
| 字段 | 含义 | 示例 |
|------|------|------|
| `id` | 配置 ID（编码规则见下） | 10001 |
| `creature_ids` | 可抽生物 ID 集合，逗号分隔、`-` 表区间 | `"1001-1004"` |
| `buy_num` | 购买/蛋数量 | 1 / 5 / 10 |
| `pay_crystal` | 消耗魔晶 | 20 / 100 / 200 |
| `icon_res` | 图标，支持 `图标名,图集类型` 跨图集（孕育图标在 Research 图集） | `"ui_research_36,Research"` |
| `pre_unlock_ids` | 解锁前置（格式见下） | `"300100000,300100001\|300100002\|..."` |
| `name` | 多语言文本 ID | 10001 |
| `name_language` | 运行时解析文本（`[JsonIgnore]`，自动取） | "人类x1" |
| `remark` | 备注 | "人类" |

- **BeanPartial**：`StoreGashaponMachineInfoBeanPartial.cs` —— `GetCreatureIds()` 用 `creature_ids.SplitForListLong(',', '-')` 把区间字符串解析为 `List<long>`（带缓存）
- **Cfg 访问类**：`StoreGashaponMachineInfoCfg : BaseCfg<long, ...>`，`fileName = "StoreGashaponMachineInfo"`；`GetItemData(id)` / `GetAllData()`

### ID 编码规则
- **种族混合扭蛋配置 ID** `X000N`：`X`=族群(1人类/2骷髅/3史莱姆/4魅魔/5牛头人/6哥布林/7兽人)，`N`=档位(1=x1, 2=x5, 3=x10)。例：`10001`=人类x1，`70003`=兽人x10
- **职业独立扭蛋配置 ID** `creatureId×10+档位`（5 位）：例 `10011/10012/10013`=人类战士(1001)x1/x5/x10，`70053`=兽人魔法师(冰)(7004)x10。`creature_ids` 只填单个职业 id，池内必中该职业
- **生物 ID 区间(creature_ids)**：人类 1001-1004、骷髅 2001-2004、史莱姆 3001-3004、魅魔 4001-4004（4005 盾之魅魔已于 2026-10 移除，愈之魅魔 4002 改血甲双补）、牛头人 5001-5004、哥布林 6001-6005、兽人 7001-7004
- **pre_unlock_ids 解锁表达式**：逗号 `,` 分隔的是 **AND** 条件组；竖线 `|` 分隔的是组内 **OR** 选项。例 `"A,B|C|D"` = `A 且 (B 或 C 或 D)`。判定走 `userUnlock.CheckIsUnlock(...)`
- 人类孕育 x1（`10001`）的人类冰法职业前置为 `300100004`，与其余三个职业为 OR。

### 职业独立扭蛋（29 职业 × 3 档 = 87 条）

每种可抽职业（29 种：7 族各 4~5 个职业）有独立的 x1/x5/x10 扭蛋，**必中该职业**（creature_ids 单职业），其余随机（皮肤/属性/稀有度）与混合抽同口径：

- **价格** = 该族混合抽对应档位 ×10（如人类战士 x1=200、x5=1000、x10=2000；骷髅战士 x1=100；史莱姆系 x5=2000、x10=4000）
- **解锁**：`pre_unlock_ids` = 对应职业扭蛋研究 unlock_id（`300X1NNND`，见 research-system SKILL「魔物分支-职业扭蛋研究」），研究解锁后商店项自动出现
- **图标**：复用职业图标 `class_icon_res`（`ui_class_N`，UI 图集）
- **统计**：批次入账时由 `GameDataManager.TryCommitGashaponBatch` 每只派发 `EventsInfo.Achievement_GashaponDraw(creatureId)`（混合与职业抽共用此路径，计数随本批一起提交），按职业累计进 `UserAchievementBean.gashaponCreatureDrawCount`，供研究 pre_data「职业抽出 99 只」条件（按职业 `GetGashaponCreatureDrawCount`）与成就类型5种族孕育成就（按种族汇总 `GetGashaponRaceDrawCount`）消费

## 配置表（Excel 是唯一真实源）

- **Excel 源表**：`Assets/Data/Excel/excel_store_gashaponmachine_info[商店-扭蛋机].xlsx`（工作表 `StoreGashaponMachineInfo`，数据从第 4 行起，前 3 行为表头/类型/注释）
- **派生 JSON**：`Assets/Resources/JsonText/StoreGashaponMachineInfo.txt`（由 `ExcelEditorWindow` 导出，理论可再生，改配置必须落到 Excel）
- 共 108 条：7 族群 × 3 档位混合抽（21 条）+ 29 职业 × 3 档位职业独立抽（87 条）

> 修改配置数据务必改 Excel；仅改 JSON 会在下次导出时被覆盖丢失。新增行按 id 升序插入。

## 事件常量 (EventsInfo.cs · #region 扭蛋机)

| 事件 | 触发 | 处理 |
|------|------|------|
| `GashaponMachine_ClickBreak` | UIGashaponBreak 破壳按钮 | Logic.EventForEggBreak |
| `GashaponMachine_ClickNext` | 下一个 | Logic.EventForNextEgg |
| `GashaponMachine_ClickReset` | 重置（再扣魔晶） | Logic.EventForReset |
| `GashaponMachine_ClickEnd` | 结束返回基地 | Logic.EventForEnd |
| `GashaponMachine_ClickShowAll` | 跳过逐个展示（需解锁 `GashaponShowAll`） | Logic.EventForShowAll 依次破开剩余的蛋并进入总览 |
| `Achievement_GashaponDraw` | 生成蛋入账时（`GameDataManager.TryCommitGashaponBatch` 循环，参数 long creatureId） | AchievementHandler 累计职业抽取统计（见 achievement-system） |

> UIGashaponBreak 还监听 `Creature_Rename`：当前展示生物被改名时刷新卡牌。

## 解锁枚举 (UnlockEnum · GameStateEnum.cs)

```
GashaponMachine        = 100400000   // 孕育主入口
GashaponShowAll        = 100400001   // 跳过逐个破壳
GashaponRarityR        = 100401000   GashaponRarityRRate   = 100401001
GashaponRaritySR       = 100402000   GashaponRaritySRRate  = 100402001
GashaponRaritySSR      = 100403000   GashaponRaritySSRRate = 100403001
GashaponRarityUR       = 100404000   GashaponRarityURRate  = 100404001
```
稀有度档位由研究系统解锁，`GashaponItemBean.RandomRarity()` 据此决定概率。每档命中率 = **稀有度配置表基础概率 `RarityInfo.gashapon_rate`（按档配置：R=25/SR=20/SSR=15，N/UR/L=10，魔王档=0；2026-10 起从写死 10% 改为按档配置） + 对应 `*Rate` 概率研究等级(每级+1%)**；即解锁档位即有该档基础概率，再靠概率研究节点叠加。公式已收口 `UserUnlockBean.GetGashaponRarityRateForLevel(rarity, level)`（抽取/展示/研究气泡详情三处共用，2026-10 起）。研究节点 `100401001`/`100402001`/`100403001`(R/SR/SSR 概率+1%) 的 `level_max` 均为 50，故 R/SR/SSR 满加成分别为 75%/70%/65%。改基础概率改 `excel_rarity_info` 的 `gashapon_rate` 列即可（Bean 字段暂手写于 `RarityInfoBeanPartial` 临时 region，重新生成 Entity 后删除）。

## 多语言

- 文件：`Assets/Resources/JsonText/Language_StoreGashaponmachineInfo_cn.txt` / `_en.txt`
- 文本 ID 段：`10001~10003`(人类) `20001~20003`(骷髅) … `70001~70003`(兽人)
- 取值：`TextHandler.Instance.GetTextById("StoreGashaponMachineInfo", name)`（即 `name_language`）
- 源表为 `excel_language[多语言_FrameWork].xlsx` 的 `StoreGashaponmachineInfo` 工作表

## UI 结构

```
UIGashaponMachine (BaseUIComponent)   孕育商店
    ├── ui_List (ScrollGridVertical)            // 已解锁扭蛋项列表
    │     └── tempCell = UIViewStoreItem        // 通用商店项, 扭蛋逻辑在 Partial
    ├── ui_ViewExit (Button)
    ├── ui_ViewBaseInfoContent (UIViewBaseInfoContent)
    └── ui_NullText (UITextLanguageView)

UIGashaponBreak (BaseUIComponent)     破蛋交互
    ├── ui_BtnBreak / ui_BtnNext / ui_BtnReset / ui_BtnEnd / ui_BtnShowAll
    ├── ui_UIViewGashaponBreakItemShow (UIViewGashaponBreakItemShow)  // 当前生物卡
    ├── ui_ViewCreatureCardDetails (UIViewCreatureCardDetails)
    └── ui_AllList (RectTransform)              // End 状态总览所有蛋
```

- **商店项复用**：`UIViewStoreItem` 是通用商店项，孕育专用逻辑写在 `UIViewStoreItemPartialGashaponMatchine.cs`（`SetData`→`SetName(name_language)`/`SetPrice(pay_crystal)`/`SetIcon(icon_res)`/`SetContentShow()`）。`SetIcon` 走 `IconHandler.SetUIIcon`，已支持 `图标名,图集类型` 跨图集加载
- **可抽生物概率弹窗**：`SetContentShow()` 给 `ui_ContentShow`（`PopupButtonCommonView`，悬浮触发 `PopupEnum.Text`）填入「每只可抽生物 + 各稀有度实际命中概率」文本，样式 `生物名:普通50% 稀有10%`，每个「稀有度名+百分比」整段用 TMP `<color>` 包裹（颜色取 `RarityInfo.ui_board_color` 的**主色**=逗号前首段，因该字段是「主色,暗色」渐变对）。概率来自 `GashaponItemBean.GetRarityProbabilityList()`：把顺序判定 UR→SSR→SR→R→N 换算成**真实命中概率**（普通 N=剩余补足，合计=1，仅已解锁档位+普通，顺序 普通→R→SR→SSR→UR）；与抽到哪只生物无关，所有生物共用同一份概率文本。**生物列表须与实际抽取一致**：跳过职业未解锁（`!userUnlock.CheckIsUnlock(creatureInfo.unlock_id)`）的生物——与 `UIGashaponMachine.StartGashaponMachine` 收集随机生物时同一过滤口径，否则会展示抽不到的生物
- **破蛋卡片**：`UIViewGashaponBreakItemShow.SetData(CreatureBean, CardUseStateEnum)`，`OnClickForRename` 打开重命名对话框

## 接入/修改流程

### 新增一个扭蛋族群或档位
1. **Excel**：`excel_store_gashaponmachine_info` 按 id 升序插入新行（creature_ids / buy_num / pay_crystal / icon_res / pre_unlock_ids / name）
2. **多语言**：`excel_language` 的 `StoreGashaponmachineInfo` 工作表加 name 文本（cn/en）
3. 在 Unity 运行 `ExcelEditorWindow` 导出，生成 `StoreGashaponMachineInfo.txt` 及对应 Language JSON
4. 如族群对应新生物，确保 `CreatureInfo` / `CreatureRandomInfo` 已配置（皮肤随机依赖 `creature_random_id`）
5. 如需新的研究解锁节点，配 `ResearchInfo` + `pre_unlock_ids`

### 改抽奖/稀有度逻辑
改 `GashaponItemBean`（RandomSkill/RandomAttribute/RandomRarity）与 `UnlockEnum.GashaponRarity*` 的关联。孕育的逐级发放走 `CreatureBean.RandomRarityBuffForCreate()`，单档完整奖池抽取走 `BuffUtil.CreateRandomRarityBuff`。
> 同一套 `GashaponRarity*`/`*Rate` 解锁门控还被**展示用**的 `GashaponItemBean.GetRarityProbabilityList()` 消费（孕育商店项概率弹窗）。概率数值已收口 `UserUnlockBean.GetGashaponRarityRateForLevel(rarity, level)`（= `RarityInfo.gashapon_rate` 基础概率 + 研究等级），`RandomRarity`(实际抽取) 与 `GetRarityProbabilityList`(展示概率) 均走该方法，改口径只改一处；改稀有度顺序/门控仍需两处同步，否则弹窗显示与真实概率不符。

### 改破蛋流程/动画
`GashaponMachineLogic` 只在整批入账后启动演出。保留原来的镜头、塔体、`Gashapon_1` 池、`Egg_1` 壳、`Renderer` 待机骨架和展示、下一个、跳过所有、再来一次、结束事件。

1. `ProcessForShowEgg` 用可取消的 GTask 按 0.2 秒间隔从核心吐出原模型。飞行 0.54 秒，落地回弹 0.11 秒，最后一颗落定后聚焦第一颗。花纹仅供展示。`ScenePrefabForBase.AnimForBuildingCoreSpit` 只对塔身 X、Y 轴做弹动，Z 轴保持不变，避免穿过塔口的独立折射面。仅在飞行时将蛋壳实例材质的绘制顺序放到折射面之后，触地即恢复。
2. `GashaponEggView.HasFullRoll` 只看本颗魔物的 `dicRarityBuff.Values`。任一条 `BuffBean.GetMaxRollFlags().isFullRoll` 才播一次特殊演出。整条必须有随机区间且所有随机字段都达到最优端点，冷却、耗魔取最大减免。固定能力、加点、稀有度本身和同批最高值均不触发。与详情行扫光同口径。
3. 普通蛋 0.31 秒内逐渐透光。满值在 0、0.34、0.61 秒裂响，0.87 秒收声，1.03 秒爆开。原模型须保留 Read/Write。`GashaponShell` 按网格邻接划分 30 片，裂缝和断口共用边界，单网格逐片运动。原场景的破壳 VFX 不再叠放。
   - 地面光和空中光共用 `Resources/GashaponLight.shader`。落地、蓄力和爆裂的贴地光圈按世界 XZ 平面生成，距基准面 0.008，朝向镜头的光斑在接近地面时衰减。
   - 碎片以根节点落点为地面，按旋转后每片最低顶点检测碰撞，回弹时向平放姿态翻转，第二次触地停稳后单独淡出。`Resources/GashaponShard.shader` 沿用原壳调色板和 UV，通过顶点透明度控制显隐。碎片动画最长 1.12 秒，独立于普通 0.48 秒、满值 0.78 秒的闪光，保持原翻牌和交互时机。
   - 原蛋使用已开启投影、接收阴影的 `ShaderEgg_1`，`GashaponEggView` 只压低实例材质的壳色和斑纹，透光使用原始斑纹色。裂纹阶段禁投影。破壳后 `GashaponShard.shader` 用同一色板并补足背光面环境光，按世界坐标采样主光阴影，`ShadowCaster` 用每片透明度在阴影图上抖动淡出。第二个子网格复用 `GashaponLight.shader` 的 `_ContactShadow` 在地面画软影，强度随最低壳角离地距离和透明度变化。
   - `GashaponShell.Burst(actor.transform)` 取魔物的实际骨架平面。Spine 透明材质不写深度，碎片共用顶点和三角形，按相机与碎片像素是否位于平面同侧分开绘制。顺序为贴地软影 2990、后方碎片 2999、魔物 3000、前方碎片 3010。后层材质禁用 `ShadowCaster`，前层投影覆盖完整壳片。
4. `EventForShowAll` 跳过详情，仅处理剩余的蛋。普通蛋预热 0.24 秒，按顺序至少间隔 0.14 秒爆开。满值保留蓄力，可与其他蛋并行。最后一颗爆开后 0.22 秒回到总览。
5. `UIGashaponBreak` 在魔物出场后启动[通用翻牌](../creature-card-system/SKILL.md#魔眼卡背和通用翻牌)，单张和总览均保留原有重命名。总览按 0.19 秒错开翻牌，正面到位逐张升调，十连独立十音阶。音效预热与播放见[孕育音效](../audio-system/SKILL.md#孕育音效)。关闭时 `StopFlips` 释放屏幕锁，重置和清场时 `StopPresentation` 取消等待、还原镜头噪声并回收材质与碎片。

## 数据流与存档

- **货币**：魔晶 `UserDataBean.crystal`；扣费 `userData.CheckHasCrystal(num, isHint:true, isAddCrystal:true)`（购买在 UIGashaponMachine，重置在 Logic.EventForReset）
- **入账**：`GameDataManager.TryCommitGashaponBatch` 同时提交本批魔物、魔晶费用和抽取统计，提交成功后播放破壳演出。
- **生物来源标记**：`CreatureTypeEnum.GashaponMachine = 1`

## 与其他系统的关系

- **生物系统**：`CreatureInfoCfg` / `CreatureRandomInfoCfg`（随机皮肤）/ `CreatureModelCfg`（Spine 模型尺寸）；`CreatureHandler.SetCreatureData` + `SpineHandler.PlayAnim` 展示
- **研究/解锁系统**：`UnlockEnum.GashaponMachine` 主入口 + `GashaponRarity*` 稀有度档位 + 每商品 `pre_unlock_ids` + 生物职业 `creatureInfo.unlock_id`
- **BUFF 系统**。稀有度 BUFF `BuffTypeEnum.CreatureRarity*` 存入 `CreatureBean.dicRarityBuff`，孕育通过 `RandomRarityBuffForCreate()` 逐档调用 `BuffUtil.CreateRandomRarityBuff`。进阶继承详见 buff-system。
- **商店 UI**：复用 `UIViewStoreItem`
- **存档系统**：`UserDataBean.AddBackpackCreature()` / `GetUserBackpackCreatureData().listBackpackCreature` + `GameDataManager.SaveUserData()`

## 注意事项

- **孕育 = 扭蛋**：代码/配置全部用 Gashapon 命名，UI 文案才叫「孕育」
- **发奖先于演出**：`TryCreateGashaponBatch` 整批生成，`GameDataManager.TryCommitGashaponBatch` 提交。破壳、下一个只展示结果，重置以同一批次提交路径再次孕育。
- **Bean 改写规则**：`StoreGashaponMachineInfoBean.cs` 自动生成，扩展写 `StoreGashaponMachineInfoBeanPartial.cs`；`GashaponMachineBean`/`GashaponItemBean` 是手写运行时类可直接改
- **配置改 Excel**：`excel_store_gashaponmachine_info` 是唯一真实源，只改 JSON 会被导出覆盖
- **图标跨图集**：`icon_res` 用 `ui_xxx,图集类型`（如 `,Research`）可从非 UI 图集加载，解析在 `IconHandler.ParseIconName`

## 参考文件

| 模块 | 路径 |
|------|------|
| 扭蛋逻辑 | `Assets/Scripts/Game/Logic/GashaponMachineLogic.cs` |
| 启动入口 | `Assets/Scripts/Component/Handler/GameHandler.cs`（`StartGashaponMachine`） |
| 抽蛋上下文 | `Assets/Scripts/Bean/Game/GashaponMachineBean.cs` |
| 单蛋数据 | `Assets/Scripts/Bean/Game/GashaponItemBean.cs` |
| 配置 Bean | `Assets/Scripts/Bean/MVC/Game/StoreGashaponMachineInfoBean.cs` |
| Bean 扩展 | `Assets/Scripts/Bean/MVC/Game/StoreGashaponMachineInfoBeanPartial.cs` |
| 扭蛋商店 UI | `Assets/Scripts/Component/UI/Game/GashaponMachine/` |
| 破蛋 UI | `Assets/Scripts/Component/UI/Game/GashaponBreak/` |
| 商店项扭蛋扩展 | `Assets/Scripts/Component/UI/Common/Store/UIViewStoreItemPartialGashaponMatchine.cs` |
| 配置 JSON | `Assets/Resources/JsonText/StoreGashaponMachineInfo.txt` |
| 多语言 JSON | `Assets/Resources/JsonText/Language_StoreGashaponmachineInfo_{cn,en}.txt` |
| Excel 源表 | `Assets/Data/Excel/excel_store_gashaponmachine_info[商店-扭蛋机].xlsx` |
