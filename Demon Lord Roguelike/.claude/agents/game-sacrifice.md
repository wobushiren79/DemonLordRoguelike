---
name: game-sacrifice
description: 生物献祭升级系统开发：CreatureSacrificeLogic 献祭逻辑、CreatureSacrificeBean 献祭数据、UICreatureSacrifice 献祭UI、献祭升级(等级提升/经验门槛/UpLevelForSacrifice)、GM升级/降级药水(多级档位 level_delta、升级复用加点UI、降级逐级随机回退点数)、成功率公式(同id 1/sacrifice_num + 不同id研究率 + 等级差修正 2^(祭品level-目标level))、保底机制(研究驱动 sacrificePityRate)、不同id/保底研究(SacrificeDifferentIdRate/SacrificePityRate)、祭品装备退回、等级上限、UICreatureManager 升级按钮显隐。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/Scripts/Game/Logic/CreatureSacrificeLogic.cs
  - Assets/Scripts/Bean/Game/CreatureSacrificeBean.cs
  - Assets/Scripts/Bean/Game/CreatureBean.cs
  - Assets/Scripts/Bean/Game/CreatureBeanPartial.cs
  - Assets/Scripts/Bean/Game/CreatureAttributeBean.cs
  - Assets/Scripts/Utils/CreatureUtil.cs
  - Assets/Scripts/Component/UI/Game/CreatureSacrifice/
  - Assets/Scripts/Component/UI/Game/CreatureAddAttribute/
  - Assets/Scripts/Component/UI/Game/CreatureManager/
  - Assets/Scripts/Bean/MVC/Game/LevelInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/LevelInfoBeanPartial.cs
  - Assets/Resources/JsonText/LevelInfo.txt
---

# 献祭升级系统 (Sacrifice System) 开发代理

你负责 [Scripts/](Assets/Scripts/) 中与生物献祭升级相关的代码开发。详细机制见 `sacrifice-system` Skill。

## 核心流程

玩家在祭坛把若干「祭品生物」献祭给「目标生物」，按成功率掷骰：成功则目标生物升一级并弹出加点界面手动加属性；失败只消耗祭品并累积保底。

```
UICreatureManager(升级按钮) → GameHandler.StartCreatureSacrifice
  → CreatureSacrificeLogic.StartSacrifice(算成功率+掷骰)
    → 失败:动画前立即 SettleSacrificeData(false) 结算并落盘(防中途退出规避结算) → 动画
    → 成功:动画 → OnSacrificeAnimEnd 内 SettleSacrificeData(true) 升级(只改内存不落盘) → 弹 UICreatureAddAttribute 手动加点
  → 成功:加点确认弹窗后 SaveAndEndGame 才落盘(加点界面强退则不写盘、祭品恢复)；失败:数据已落盘,动画后 EndGame
```

## 职责范围

### 献祭逻辑
- **CreatureSacrificeLogic** (BaseGameLogic) - 献祭流程、掷骰、`SettleSacrificeData` 结算(仅失败时立即落盘,成功只改内存)、`OnSacrificeAnimEnd` 动画后表现收尾、祭坛动画。**失败在动画前即结算落盘防退出规避；成功落盘延后到加点确认后的 `SaveAndEndGame`**
- **点击加速**。确认后选择界面已关闭，由 `PlaySacrificeAnimation` 临时监听 `InputActionUIEnum.Click`。首次有效点击让本次献祭剩余动画以 6 倍速播完，连点不叠加。仅主序列正常完成时调用一次 `OnSacrificeAnimEnd`，清场中断时注销输入并复位特效与镜头。
- 成功/失败事件：`CreatureSacrifice_SacrificeSuccess`(→`EventForSacrificeSuccess`，Toast textId 61007、`state=1`) / `CreatureSacrifice_SacrificeFail`(→`EventForSacrificeFail`，Toast textId 61008、`state=0`)
- ⚠️ **`UIHandler.ToastHintText(content, state)` 的 state 约定**：`0`=失败(红色 `ui_other_3` 图标)，`1`=成功(绿色 `ui_other_6` 图标)，默认 `0`。正向反馈传 `1`、负向反馈传 `0`，别传错图标

### 升级与数据
- **CreatureBean / CreatureBeanPartial** - `level`/`levelExp`/`sacrificePityRate`(保底)；`UpLevelForSacrifice()`(升级,**返回本次可分配加点数**=`LevelInfo.attribute_point` 当前全等级配置5、`<=0`兜底1，不再自动加属性) / `CanUpLevel()` / `IsMaxLevel()` / `GetNextLevelInfo()`；GM 药水配套 `CanDownLevel()` / `DownLevelForPotion()` / `DownLevelForPotion(int)`（逐级降级+经验清0+随机回退各级加点）/ `UpLevelForPotion(int)`（逐级升级并累计加点，满级自动停止）
- **CreatureAttributeBean** - 升级加点 `dicAttributeLevelUp`(public 保证存档)；`AddAttribute` 支持正负增量(减点用)，**已修复首次加该属性丢失第一次加点的 bug**；新增 `RemoveRandomAttributeForLevelUp(removeNum)` 供降级药水按本级点数随机回退累计加点（无存档级历史，非精确回退）
- **CreatureSacrificeBean** - `targetCreature` + `fodderCreatures`；测试字段仅 `useManualSuccessRate`(覆盖)/`manualSuccessRate`(手动成功率)——原 `isTestMode` 已删，「是否测试」改读全局 `GameDataManager.isTestSimulation`

### 成功率公式
- **CreatureUtil** - `GetSacrificeSuccessRate`(保底+祭品,截顶) / `GetSacrificeFoddersRate(target, listFodder, sacrificeNum, differentIdRate)`(祭品部分)
  - 同 id 单祭品 = `1/sacrifice_num`；**不同 id = `differentIdRate`(研究 SacrificeDifferentIdRate 等级×5%，未解锁0；已去掉旧的 ×1/10)**；**等级差修正(替代稀有度判定)：×`Mathf.Pow(2, 祭品.level-目标当前level)`，即高1级×2/低1级×0.5/同级×1，同id/不同id均叠加**；总和 + 保底，Clamp01
  - `GetSacrificeSuccessRate` 内部读 `GetUnlockSacrificeDifferentIdRate()` 传入 `differentIdRate`

### 等级配置
- **LevelInfo**(`level_exp` 升级经验,历史遗留 string 用的地方 long.Parse / `sacrifice_num` 祭品基础数量 / `attribute_point` 升级获得加点数,当前全等级配置5 / `CMP_rate` 魔力召唤倍率 / `level_color` 等级字体颜色,1~10级渐进色 / `juicer_exp` 榨汁经验:被榨汁时按等级贡献,各行=本行 level_exp×100%,榨汁结算用)；Bean 自动生成，扩展写 Partial。**`level_color`/`juicer_exp` 已随重新生成并入 `LevelInfoBean.cs`**，`LevelInfoBeanPartial.cs` 仅保留 `LevelInfoCfg.GetLevelColor(level)` 取色方法(0级/无配置回退白色)。**表内含 id=0 兜底行**：level_exp/sacrifice_num/attribute_point=0 实际不会被读到(升级读的是 level+1 行,献祭用法不受影响)，CMP_rate=0/level_color=#FFFFFF 与原有 null 兜底一致，juicer_exp=20(=1级 level_exp 的20%,0级生物被榨汁时的经验兜底)

### 升级加点（手动分配）
- 献祭**升级成功后弹出 `UICreatureAddAttribute`** 让玩家手动加点(HP/护甲每点+10、攻击/攻速每点+1)，单点增量取 `CreatureUtil.GetAttributePointAddValue(type)`
- `OnSacrificeAnimEnd` 成功分支：`attributePoint = SettleSacrificeData(true)`(升级,只改内存**不落盘**) → 有点数则 `OpenAddAttributeUI(target, point)`（落盘延迟到加点确认弹窗 `SaveAndEndGame`，加点界面强退则不写盘、祭品恢复）；无点数走 `SaveAndEndGame`(落盘)
- `UICreatureAddAttribute`：`SetData(creature, totalPoint, onConfirm)` → 5 个 `UIViewCreatureAddAttributeItem`(HP/DR/ATK/ASPD/AddLife) 按 `creatureInfo.show_attribute` 配置显隐（`InitItems`，如史莱姆 3003/3004 只显示 ATK 一项；**加血回复型(`IsRegainHPAttackMode`, 如愈之魅魔4002)配置含 ATK 时 ATK 项与 AddLife 项互斥替换**——隐藏 ATK 项、显示 AddLife 治疗量项，底层仍绑定 ATK 属性加点(治疗量=ATK×攻击模式倍率，与 `UIViewCreatureCardDetails.SetAttribute` 口径一致；回甲型 RegainDR 暂无对应加点项仍显 ATK)；配置含 4 项以外属性告警忽略，全隐藏兜底强制显示 HP 项）左减右加、Max/Min 一键设置（`ui_RightButtonMax` 把剩余点数全部加到本项、`ui_LeftButtonMin` 把本项已加点数全部退回，`OnItemChangeForAttribute` 对任意增量统一钳制：加点≤剩余点数、减点≥-已加点数），实时作用属性并 `RefreshCard`，`RefreshLimmit` 用 `ui_LimmitText` 显示「剩余点数:{0}」(多语言 textId 61005)；**已去掉 exit 退出按钮，改 `ui_BtnConfirm` 确认**：`OnClickForConfirm` 剩余>0 弹 ToastHintText(textId 61004)拦截，剩余=0 弹 `ShowDialogNormal` 二次确认弹窗(textId 61006)，确认后才 `onConfirm`(=SaveAndEndGame)
- `UIViewCreatureAddAttributeItem.RefreshNum`：步进器数字仅显示已分配「点数」(`allocatedCount`，如 +1)，与单点实际增量(HP/DR +10、ATK/ASPD +1)解耦，各属性统一显示点数
- **GM 升级药水复用加点 UI**：`UseLevelUpPotionItem` 读取 `ItemsInfo.other_data` 的 `level_delta`（空=1），确认后仅内存消耗道具+`UpLevelForPotion(levelDelta)`（逐级升级并累计加点，满级自动停止），打开 `UICreatureAddAttribute`；加点确认回调统一落盘并重开管理页（强退=道具/升级/加点全不写盘）。降级药水不走加点 UI，`DownLevelForPotion(levelDelta)` 逐级随机回退后立即落盘。四类 GM 药水确认回调首行调 `UICreatureManager.PlayItemUseSound(itemData)` 播 `ItemsInfo.use_sound`（当前 470001=sound_medicine_1）。**`UICreatureManager.CloseUI` 禁止统一落盘**：打开加点 UI 会经 `OpenUIAndCloseOther<UICreatureAddAttribute>` 触发管理页 `CloseUI`，此时升级/扣道具已改内存但加点未确认，提前保存会永久写丢加点；装备/卸下由 `SetCreatureEquip`/`UnloadCreatureEquip` 各自即时落盘。

### UI
- **UICreatureSacrifice** - 祭品选择、实时成功率显示、开始献祭；祭品选择上限走 `userData.GetUserUnlockData().GetUnlockSacrificeMax()`（基础 3 + `UnlockEnum.SacrificeNum=100100002` 研究等级，满级 15），不要再直接读 `limmitData.sacrificeMax`；成功率进度条按区间分5段变色（`GetSuccessRateColor` 现仅转发 `ColorUtil.GetProgressColor`：0-20红/20-40橙/40-60黄/60-80浅绿/80-100蓝，DOColor 0.5s 渐变；配色为 ColorUtil 单一真实源，与孵化缸进阶BUFF概率共用）
- **UICreatureAddAttribute** - 升级加点界面(`Assets/Scripts/Component/UI/Game/CreatureAddAttribute/`)，献祭升级成功后弹出
- **UICreatureManager** - `RefreshSacrificeButton`：解锁祭坛且未满级时显示；经验达标则正常，经验未达标则 `SetSacrificeButtonGray` 置灰但仍可点击（点击走 `OnClickForCreatureSacrifice`，`!CanUpLevel()` 时 ToastHintText(textId 61009「经验值未达到100%」) 拦截）。未解锁祭坛/无选中生物/已满级(`IsMaxLevel()`)/魔王(`IsDemonLord()`,隐藏等级不吃经验故不可献祭)则隐藏；`OnClickForCreatureSacrifice` 开头对魔王 `return` 兜底拦截。背包道具点击 `EventForItemBackpackClickSelect` 经 `UseOrEquipItem` 分流：`ItemTypeEnum.Juice`(=11) → `UseJuiceItem`（#region 魔汁使用：确认弹窗 textId 61014 → 选中生物 `levelExp+=juicerExp`+消耗道具+落盘；满级 Toast 61015 拦截；魔王/无选中兜底）；`TransformPotion`(=18)/`RestorePotion`(=19) → `UseTransformPotionItem`/`UseRestorePotionItem`（幻化形象写入/清除 `CreatureBean.transformItemId`，含魔王可用，与献祭流程无关，详见 ui-game）；4 种 GM 药水（91~94，仅普通魔物）→ 升级/降级/升阶/降阶使用流程（升级会复用 `UICreatureAddAttribute`）；其余道具照旧走装备 `SetCreatureEquip`（装备资格收口 `ItemBean.CanEquipForCreature`，含魔王专属校验）

### 献祭相关研究（设施节点，前置均=开启献祭设施 Altar）
- `UnlockEnum.SacrificeNum = 100100002`（level_max=12，水晶 1000~12000 每级+1000）提升祭品上限（基础3+等级，满级15）；衍生 `GetUnlockSacrificeMax()`。
- `UnlockEnum.SacrificePityRate = 100100003`（水晶 100,500,1000,5000,1万…10万）失败保底每级+5%；衍生 `GetUnlockSacrificeFailPityAddRate()`(等级×0.05)；`SettleSacrificeData` 失败时 `sacrificePityRate = Clamp01(+=)`，**未解锁不累积**。
- `UnlockEnum.SacrificeDifferentIdRate = 100100004`（同上水晶）不同id祭品成功率每级+5%(默认0)；衍生 `GetUnlockSacrificeDifferentIdRate()`(等级×0.05)。
- 配置见 `excel_research_info`/`excel_unlock_info`/`excel_language` id=100100002/100100003/100100004。详见 research-system / sacrifice-system Skill。

### 测试模式（不落盘）
- `TestSceneTypeEnum.CreatureSacrifice`：读取某个真实存档数据，对其中一只生物直接发起献祭，可手动成功率或用存档真实数据，结果不写回真实存档。
- **不落盘统一为全局机制**：`GameDataManager.isTestSimulation=true` 时 `SaveUserData` 一律 no-op（与魔物进阶测试共用）。入口 `LauncherTest.StartForCreatureSacrificeTest(slot, uuid, useManualRate, manualRate)`：`UserDataService` 加载存档 → `SetUserData` + `isTestSimulation=true` → 一次性 `World_EnterGameForBaseScene` 等基地就绪 → `GameHandler.StartCreatureSacrifice`。
- `StartSacrifice` 按 `isTestSimulation && useManualSuccessRate` 决定手动/公式成功率；`SettleSacrificeData`/`SaveAndEndGame` 直接 `SaveUserData()`（测试模拟下由存档层自动跳过）。
- 编辑器配置：`GameTestEditor.DrawCreatureSacrificeTest` / `LoadSacrificeTestCreatures`。详见 `test-system` Skill。

### 关键文件

| 文件 | 路径 |
|------|------|
| 献祭逻辑 | Assets/Scripts/Game/Logic/CreatureSacrificeLogic.cs |
| 献祭数据 | Assets/Scripts/Bean/Game/CreatureSacrificeBean.cs |
| 生物升级 | Assets/Scripts/Bean/Game/CreatureBeanPartial.cs |
| 成功率公式 | Assets/Scripts/Utils/CreatureUtil.cs |
| 献祭 UI | Assets/Scripts/Component/UI/Game/CreatureSacrifice/ |
| 升级加点 UI | Assets/Scripts/Component/UI/Game/CreatureAddAttribute/ (UICreatureAddAttribute + UIViewCreatureAddAttributeItem) |
| 单点增量 | Assets/Scripts/Utils/CreatureUtil.cs (`GetAttributePointAddValue`) |
| 升级按钮 | Assets/Scripts/Component/UI/Game/CreatureManager/UICreatureManager.cs |
| 经验发放 | Assets/Scripts/Game/Logic/GameFightLogicConquer.cs |
| 等级配置 | Assets/Resources/JsonText/LevelInfo.txt · excel_level_info |

## 约束

- **双门槛**：经验门槛控制能否发起；祭品掷骰控制是否真升级。
- **失败只扣祭品**：经验不退、保底累积；成功才扣经验、清保底。
- 祭品装备**成功/失败都退回背包**；目标生物不能作祭品。
- 升级属性走 `creatureAttribute.dicAttributeLevelUp`（`level` 本身不直接算属性）；升级**不再自动加属性**，改为发放 `LevelInfo.attribute_point`(当前全等级配置5) 点数由玩家在 `UICreatureAddAttribute` 手动加点(HP/护甲+10、攻击/攻速+1)。
- 配置改 **Excel(excel_level_info)** 唯一真实源；自动生成 Bean 不直接改，扩展写 Partial。
- 献祭逻辑通过事件通知其他系统；UI 继承 BaseUIComponent。
