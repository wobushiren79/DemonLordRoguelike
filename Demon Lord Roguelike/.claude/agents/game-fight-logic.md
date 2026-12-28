---
name: game-fight-logic
description: 战斗游戏逻辑开发：各种战斗模式逻辑（征服、终焉议会、无限、测试、挑战100勇士），GameFightLogic 基类与子类。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/Scripts/Game/Logic/
  - Assets/Scripts/Game/Base/BaseGameLogic.cs
  - Assets/Scripts/Component/Handler/GameHandler.cs
  - Assets/Scripts/Component/Manager/GameManager.cs
  - Assets/Scripts/Bean/Game/FightBeanForInfinite.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBeanPartial.cs
---

# 战斗逻辑 (Fight Logic) 开发代理

你负责 [Scripts/Game/Logic/](Assets/Scripts/Game/Logic/) 中的战斗逻辑代码开发。

## 职责范围

### 战斗逻辑类
- **GameFightLogic** - 战斗逻辑基类，继承 BaseGameLogic
- **GameFightLogicConquer** - 征服模式战斗（支持重新挑战：以同一 `gameWorldInfoRandomData` 重建 `FightBeanForConquer`，关卡回第1关）
- **GameFightLogicDoomCouncil** - 终焉议会战斗（不支持重新挑战：暴力说服一次性）
- **GameFightLogicInfinite** - 无限/无尽模式战斗（不支持重新挑战：无尽世界只能挑战一次；`FightBeanForInfinite` 持有同难度征服行 `fightTypeConquerInfo`[复用其怪物池/数量/时长/魔晶掉落]+无尽行 `fightTypeInfiniteInfo`[每轮强度倍率、专属场地]+`roundNum`[从1起]；`InitData` 建核心/收阵容/优先读无尽行的 `fight_scene_id`（当前难度 2–10 均为天空石台 `60001`，未配置时经 `GetFightSceneId(difficultyLevel,true)` 沿用冻结 BOSS 场地）/填充第1轮；`AppendNextRoundAttackData()` 追加下一轮到队列末尾[不重建,每轮=征服BOSS关同款：普通怪 attack_show_time 内分桶随机 + BOSS [50%,90%] 错开0.3s + 首只携带 bossShowNpcIds 每轮弹特写，数量固定不递推]，`GetRoundIntensityRate(round)`=征服 attack_intensity_baserate × 无尽 round_intensity_addrate^(round-1) × 终焉议会强度议案。**永不胜利双重保险**：①重写 `TryRefillNextAttackQueue()`→追加下一轮返 true，基类两层接入[取波次 null 时 + 每次出怪后队列已空立即补]保证队列恒非空无真空窗口；②重写 `CheckGameEnd()` 屏蔽胜利判定只判魔王死亡。结算退出 `ActionForUIFightSettlementExit`：议案EndGame消耗钩子→**消耗该传送门世界 `ConsumeCurrentPortalWorld()`**→ClearAbyssalBlessing→还原阵容战斗状态→SaveUserData→回基地，无经验/声望/成就/宝箱/领奖[UIFightSettlement 仅战绩排行榜]；**中途放弃也消耗**：重写 `ExitFightAndReturnToBase()`（ESC→系统界面「结束战斗」）先 `ConsumeCurrentPortalWorld()` 再走基类；不调 RefillPortalRefreshNum/ClearPortalWorldInfoRandomData[不回满刷新次数、不全清地图]）
- **GameFightLogicTest** - 测试战斗（支持重新挑战：复用同一 fightData，进攻队列从 `fightAttackDataRemark` 快照深拷贝还原）
- **GameFightLogicChallengeHundred** - 是魔王就挑战100勇士（2026-10 起有独立难度链，`difficultyLevel`=本场所选/冻结的100勇士难度，每档独立预生成行/道路/奖励；支持重新挑战：以同一 `gameWorldInfoRandomData`[含冻结配置行/冻结奖励]重建；单关100只怪；胜→阵容经验+UIFightSettlement→3箱3抽全手动领奖（`GetChallengeHundredReward(difficultyLevel)`），败→返回基地；不发成就、无关卡间深渊馈赠，通关声望需解锁研究 ChallengeHundredReputationReward(100200011) 由 `AddReputationForChallengeHundredComplete` 按该难度 `reward_reputation` 发放；输赢结算经 `EndGameAndReturnToBase` 消耗该传送门世界，中途放弃走基类退出、保留世界；`IsSkipPutCardMPCost()=>true` 魔王蓝量无限）

### 游戏状态流转
```
PreGame → StartGame → UpdateGame → EndGame → ClearGame
```
> **结算/深渊馈赠暂停（gameState=Settlement）**：`GameHandler.Update` 在 Gaming 状态才驱动 `UpdateGame`（战斗整体冻结）；Settlement 状态改为驱动 `BaseGameLogic.UpdateGameForSettlement()`（基类 virtual 空实现，任何 GameLogic 可重写追加"暂停态仍需每帧推进"的轻量逻辑）。`GameFightLogic` 重写它：只推进魔王「自动拾取魔晶」（研究 DemonLordAutoPickCrystal），不做 MP 恢复等其它魔王逻辑——因为魔晶渲染器的掉落/寿命/飞回本就在 `FightHandler.Update` 每帧推进，拾取若冻结会导致场上魔晶白白过期。0 倍速暂停（gameSpeed=0）不在此列，仍整体冻结。
> **ClearGame 清理职责**：战斗数据/生物/弹道/AI/BUFF/战斗粒子(`EffectHandler.Instance.ClearAllEffect()`：实例+飘字+拖尾统一入口) + 卸载战斗场景。粒子必须显式清——特效实例挂在 DontDestroyOnLoad 的 EffectHandler 下，进奖励选择场景(`EnterRewardSelectScene(isClearLastGame)` 不走 ClearWorldData)时仍会残留播放（2026-08-30 修复补齐）。
> **战斗开始事件**：`PreGame()` 末尾 `StartGame()` 之后触发 `EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_StartGame)`——基类单点触发覆盖征服/终焉议会/无限/测试全部模式（子类只重写 PreGameForAfterXxx 钩子不重写 PreGame），无参数；通用挂钩（故事演出"首次进战斗"已改挂 `UIFightMain_CardCreateAnimEnd`——等 UIFightMain 下方卡片出现动画播完再触发，保证高亮手卡等目标已落位）。

### PreGame 扩展钩子（按时序，virtual 空实现供子类重写）
1. `PreGameForAfterInitFightSceneCamera` - 战斗镜头初始化后。`PreGame` 先将已选定场地的 `fightData` 传给 `InitFightSceneCamera`，再加载战斗场景。
2. `PreGameForAfterLoadFightScene` - 战斗场景加载后
3. `PreGameForAfterCreateDefenseCore` - 防守核心创建/`InitFightConstData` 后、开启控制前；**需要以防守核心为操作目标时（如 BuffHandler.AddAbyssalBlessing）只能用此钩子**（更早调用核心未创建会失败/被跳过）。例：`GameFightLogicTest` 在此清理并添加测试深渊馈赠、应用测试防守方固定属性(固定基础值给核心 creatureData.dicFixedAttribute 并重算)与测试魔王蓝量(MP 被固定属性设置时蓝量让位)

### 关键文件

| 文件 | 路径 |
|------|------|
| 战斗逻辑基类 | Assets/Scripts/Game/Logic/GameFightLogic.cs |
| 征服模式 | Assets/Scripts/Game/Logic/GameFightLogicConquer.cs |
| 终焉议会 | Assets/Scripts/Game/Logic/GameFightLogicDoomCouncil.cs |
| 无限模式 | Assets/Scripts/Game/Logic/GameFightLogicInfinite.cs |
| 测试模式 | Assets/Scripts/Game/Logic/GameFightLogicTest.cs |
| 挑战100勇士 | Assets/Scripts/Game/Logic/GameFightLogicChallengeHundred.cs |
| 挑战100勇士战斗数据 | Assets/Scripts/Bean/Game/FightBeanForChallengeHundred.cs |
| 无尽模式战斗数据 | Assets/Scripts/Bean/Game/FightBeanForInfinite.cs |
| 无尽模式配置表Partial | Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBeanPartial.cs |
| BaseGameLogic | Assets/Scripts/Game/Base/BaseGameLogic.cs |
| GameHandler | Assets/Scripts/Component/Handler/GameHandler.cs |
| GameManager | Assets/Scripts/Component/Manager/GameManager.cs |

### 选择/放卡状态（ESC 取消，2026-10）

- **安卓选格**由 `AndroidFightControls` 接收棋盘触点，`GameFightLogic.UpdateGameForSelectCreature` 跳过鼠标跟随。`SelectCard` 暂时隐藏待放实体，精确预览使用共享半透明模型。抬手时按道路碰撞和水面高度重算格子，拒绝越界。仅在 `PutCard` 原有占位、魔力和免耗判断通过后显示实体。撤下模式不切桌面光标，确认时复核原目标，再执行 `SelectCreatureDestoryHandle` 并退出选择。

涉水场地选格时保留 Road 命中点的 X/Z。拖卡和待放置生物沿战斗地面放置，删除图标叠在水面棋盘上。
- `HasSelectData()`（public）- 是否处于选择状态：`selectCreature`（待放置生物预览）/`selectCreatureCard`（选中卡片UI）/`selectCreatureDestory`（删除生物模式标记）任一非空即 true。
- `ClearSelectData(bool isDestroyImm=false)` - 取消全部选择：回收预览生物、广播 `GameFightLogic_UnSelectCard`（卡片回 `FightIdle`）、隐藏删除标记、退出删除模式时还原光标，最后置空三个选择字段；`UnSelectCard()`/`UnSelectCreatureDestroy()` 内部均走它。
- **统一判空入口**：`ControlForGameFight` 的拾水晶门禁（`HandleForClickDropUpdate`）、右键取消（`HandleForUseRUp`：有选择即 `ClearSelectData`）、`UpdateGameForSelectCreature` 的跟随更新判定、`UIFightMain` 的 ESC 分支均已改走 `HasSelectData()`。新增"是否有选择"判断一律复用它，别重复写三个字段判空；只有需要区分"卡片 / 删除模式"时（如 `HandleForUseLUp` 分派 `PutCard`/`SelectCreatureDestoryHandle`、`HandleForDeleteCreatureToggle` 只认删除模式）才单独判对应字段。
- **ESC 优先级**：`UIFightMain.OnInputActionForStarted`（故事演出期间整条派发链被 `UIManager` 的 `UIInputLockSourceEnum.Story` 输入锁挡掉）拦 `InputActionUIEnum.ESC` 时先查 `HasSelectData()`，有选择只 `ClearSelectData()` 取消选择并 return；无选择才 `OpenUIAndCloseOther<UIGameSystem>` 打开系统界面（再按一次 ESC 才是系统界面）。**不要去掉该判断**——否则选择数据残留，系统界面（timeScale=0）期间世界左键仍会落到 `PutCard()` 放卡，返回战斗后卡片也仍是选中态。

### 魔王魔力(MP)系统（仅战斗中有效）
- `UpdateGameForMPRecover(updateTime)` - 每帧给魔王核心恢复 MPF*updateTime 点魔力（MPF=每秒恢复量），并调用 `RefreshMPShow()` 通知刷新魔力显示
- `PutCard()` - 召唤耗魔取 `creatureData.GetAttributeInt(CreatureAttributeTypeEnum.CMP)`（= 基础CMP×(1+等级/稀有度增加倍率)经自身/稀有度BUFF修正，如扭蛋 CMP 减益；倍率求和见 `CreatureBean.GetCreateMPAddRate()`）；放置前检查魔王 `MPCurrent >= GetAttributeInt(CMP)`，不足则 Toast"魔力不足"(UIText 50006)；足够则 `ChangeMP(-GetAttributeInt(CMP))` 扣除并刷新显示。**无限蓝钩子**：魔力不足检查与扣蓝两处均被 `if (!isSkipMPCost)` 包裹，`isSkipMPCost` 取自虚方法 `IsSkipPutCardMPCost()`（基类默认 false；挑战100勇士重写为 true，魔王蓝量无限）——无限蓝模式的唯一改动点。放置成功后播放两个全局单例粒子：在魔王(防守核心)位置 `EffectHandler.ShowCreaturePlaceEffect(EffectHandler.Instance.manager.effectManaId, coreCreature.creatureObj.transform.position)`(消耗魔力,EffectInfo id=1000001 Effect_Mana_1)、在生成位置 `EffectHandler.ShowCreaturePlaceEffect(EffectHandler.Instance.manager.effectCreatureShowId, selectTargetPos)`(魔物登场,id=1100001 Effect_CreatureShow_1)，再播 `AudioEnum.sound_btn_19`（2026-08-16 起原 ShowManaEffect/ShowCreatureShowEffect 已合并为 ShowCreaturePlaceEffect，走全局单例通道）。复活CD判定走 `GetAttribute(CreatureAttributeTypeEnum.RCD, true)`（基础值creatureInfo.RCD→角色加点→装备→自身/稀有度RCD减益→再叠加深渊馈赠全局池；第二参 includeAbyssalBlessing=true 开启深渊馈赠按需叠加，逻辑统一在 CreatureBean.GetAttribute 内，原 GetRCD 已并入）

### 进攻刷怪 / Quick(加快进攻节奏)
- `UpdateGameForAttackCreate(updateTime)` - 逐帧累加，达标即出下一波：`fightAttackData.GetNextAttackDetailData()` 取波次 → 刷新间隔 `timeUpdateTargetForAttackCreate=timeNextAttack` → BOSS 首波 `ShowBossDialog` → `CreatureHandler.CreateAttackCreature`。**队列补充虚钩子 `TryRefillNextAttackQueue()`**（protected virtual，基类默认 false=不补充，维持征服等模式"无下一波即进攻结束"语义）两层接入，两处对称：①取波次返回 null（队列耗尽）时先调它，true 则重取一次；②每次 `CreateAttackCreature` 出怪后检查 `queueAttackDetails.Count==0` 立即调（取出本轮最后一波即当场补下一轮），消除"最后一次出怪到下次计时器达标"之间的队列真空窗口。无尽模式重写该钩子追加下一轮，配合其 `CheckGameEnd()` 重写（屏蔽胜利只判魔王死）构成双重保险。
- `QuickAdvanceAttackCreate(advanceRate=0.1f)`（public）- Quick 按钮调用：立即推进「`timeAttackTotal*advanceRate`(默认10%)」的时间，用与逐帧刷怪同一套步进语义**逐波消费**推进时间、把这段时间本应生成的波次全部立即生成；队列耗尽先对称调 `TryRefillNextAttackQueue()`（Quick 现在对无尽/100勇士也生效，无尽推进到本轮末尾时由此续下一轮），仍无波次则停止、进度封顶 100%；返回推进后的最新进度(0~1)。无消耗无冷却。Quick 按钮与世界绑定的显隐见 game-fight-system / research-system SKILL。

### 游戏速度（Speed0 0速暂停 / Speed2 2倍速）
- `UpdateGame` 的 `updateTime = Time.deltaTime * fightData.gameSpeed`——游戏时间流速倍率挂在 fightData 上（默认1，仅本场战斗有效，不改 Time.timeScale）；`gameSpeed=0` 即战斗暂停（一切走游戏速度的逻辑冻结）。
- `SetGameSpeed(float)`（public）- Speed0/Speed2 按钮入口：写 `fightData.gameSpeed` 并 `RefreshAllCreatureAnimTimeScale()` 给全部在场生物（防守核心+进攻/防守）`SetAnimTimeScale(gameSpeed)`（=`SkeletonAnimation.timeScale`，0=动画定格）；新建生物在 `FightCreatureEntity.SetData` 里按当前速度自动初始化。**切入0速前自动把当时速度记入 `fightData.gameSpeedBeforePause`**（已是0速不覆盖），关闭0速走 `GetGameSpeedForResume()` 恢复——2倍速下暂停、恢复仍是2倍速（2026-10-23）。
- `GetGameSpeedForResume()`（public）- 关闭0速时应恢复的速度（= `fightData.gameSpeedBeforePause`，无有效记录退回 1），保证 2倍速→0速暂停→恢复仍是 2倍速。
- `GetCurrentGameSpeed()`（static）- 当前战斗速度（非战斗逻辑/无 fightData 恒1）；`GetFightDeltaTime()`（static）= `Time.deltaTime × GetCurrentGameSpeed()`——**不经 UpdateGame 驱动的战斗系统（AI意图、弹道、掉落物寿命）统一用它替代 `Time.deltaTime`**，新增战斗内计时逻辑同此约定。常量 `GAME_SPEED_0X = 0`（Speed0 暂停，研究门控）、`GAME_SPEED_2X = 2`（Speed2 研究门控）；按钮显隐/互斥/快捷键(F1=Speed0/F2=Speed2)见 game-fight-system SKILL，Speed0/Speed2 研究门控见 research-system SKILL。

### 重新挑战（ESC 系统界面「重新挑战」按钮，2026-10 新增）
- `IsCanRestartFight()`（virtual，基类默认 false=不支持）——按钮显隐依据；`CreateRestartFightData()`（protected virtual，基类默认 null）——构建从头开始的全新战斗数据。支持矩阵：征服/挑战100勇士/测试=支持；无尽=不支持（只能挑战一次，输赢/中途放弃后**该传送门世界即消耗**：`ConsumeCurrentPortalWorld()` 只移除这一条，下次打开传送门UI按数量缺口补生成一个新世界，不回满刷新次数）；终焉议会=不支持（暴力说服一次性，不允许重打刷赢）。
- `RestartFight()`（public，UIGameSystem 确认弹窗后调用，仅 Gaming 状态生效）：ShowMask → `ClearAbyssalBlessing`（重开=全新挑战不携带已选馈赠）→ `RestoreDefenseCreatureFightState` → `SaveUserData`（本场已入账魔晶/经验落盘）→ `WorldHandler.EnterGameForFightScene(新数据)`（内部 ClearWorldData 走当前逻辑 ClearGame 完整清理再重开）。**议案 EndGame 消耗钩子不触发**（与 ExitFightAndReturnToBase 中途退出同口径，议案延续到重开后的战斗）。
- 各模式重建方式：征服/挑战100勇士 = `new FightBeanForXxx(gameWorldInfoRandomData)`（传送门冻结数据重开：关卡回第1关、馈赠/奖励累计/馈赠刷新次数等 run 级数据随新 bean 归零）；测试 = 进攻队列从 `fightAttackDataRemark` 深拷贝还原后复用同一 fightData（结算界面「下一个」已重构为走 `CreateRestartFightData` 同一路径）。
- UI 侧：`UIGameSystem.RefreshButtonShow` 按 `IsCanRestartFight()` 控制 `ui_BtnRestartFight` 显隐（预制体 BtnRestartFight 排在 BtnExitFight 之前，VerticalLayoutGroup 自动布局），确认弹窗文本 UIText 504、按钮文本 UIText 49005。遮罩过渡期间的 ESC/点击由遮罩统一锁定（`UICommonMask` 拉起即 `SetUIInputLock(UIInputLockSourceEnum.Mask,true)`、隐藏即解同一来源，多来源引用计数互不覆盖，见 ui-framework SKILL「全局 UI 输入锁」），无需本流程单独锁输入。

### 防守属性重算（深渊馈赠联动）
- `RefreshAllDefenseCreatureAttribute()`（public）- 刷新防守核心 + 全部防守魔物 `RefreshBaseAttribute`（由原 `EventForAbyssalBlessingChange` 的循环抽出，后者改为调它）。供动态数值BUFF（加成率随场上魔物数/累计击杀数变化；馈赠侧曾用于都是兄弟/杀红了眼、现役无配置，稀有度BUFF侧现役「独行者」）在战况变化时重算属性。
- 手动撤下防守魔物也按双路动态 BUFF 守卫刷新剩余友军。刷新计算最终血甲上限，上限下降立即钳制当前值，再通过 `RefreshLifeBarProgress()` 更新血条。
- `EventForAbyssalBlessingChange(AbyssalBlessingEntityBean)` - 监听 `EventsInfo.Buff_AbyssalBlessingChange`：① 调 `RefreshAllDefenseCreatureAttribute()` 重算属性；② 调 `fightDefenseCoreCreature.RefreshAbyssalBlessingOrbit()` 刷新魔王身边环绕的馈赠图标（全量对账增删，升级替换先删后加天然兼容）。环绕机制详见 FightCreatureEntityForDefenseCore.cs「魔王-深渊馈赠环绕图标(GPU单Mesh)」region。
- 防守魔物进入死亡状态时，由 `EventForGameFightLogicCreatureDeadStart` 立即按减少后的存活数重算，`DeadEnd` 跳过其重复重算。非防守单位保留 `EventForGameFightLogicCreatureDeadEnd` 中的重算（供击杀数类使用）。所有单位的 `DeadEnd` 仍安排下一帧检测结算。守卫用双路 O(1) 缓存：`HasDynamicRateAbyssalBlessing()`（馈赠侧，读 BuffManager 缓存布尔，在 AddAbyssalBlessing 选取动态率馈赠时单调置 true、ClearAbyssalBlessing 复位）`||` `HasDynamicRateCreatureBuff()`（生物侧，AddFightCreatureBuff 经 CreateFightCreatureBuffEntity 置位、ClearFightCreatureBuff 复位；R稀有度独行者走此路），避免普通对局开销，热路径不遍历池。
- `EventForDefenseCreatureCreate(FightCreatureEntity)` - 监听 `EventsInfo.GameFightLogic_DefenseCreatureCreate`（由 `CreatureHandler.CreateDefenseCreatureEntity` 生成新防守魔物后推送），按同一双路守卫广播 `RefreshAllDefenseCreatureAttribute()`，使随魔物数缩放/衰减类BUFF随放置/增殖魔物 N 变化即时生效。即 CreatureHandler 只负责生成、推事件，重算职责归 GameFightLogic。详见 abyssal-blessing-system / buff-system SKILL。

### 魔晶拾取链路（DSP 渲染器单一路径）
- 魔晶全程 DSP 批量渲染（`FightManager.fightDropCrystalInstanceRenderer`，每颗魔晶=纯数据槽，零 GameObject/零碰撞体/零 DOTween，旧 GameObject 模式已删除；渲染器机制见 game-fight-core agent）；渲染器未就绪（视觉预制缺失）时生成/拾取接口全部零副作用。
- 三个拾取入口：`PickupCrystalForMouse`（`TryPickByScreenPoint` 鼠标射线世界距离判定→命中播音效 sound_btn_15）、`PickupCrystalForCreature`（`PickBySphere` 世界距离判定，生物半径内全吸）、`PickupCrystalForCoreAuto(count)`（`PickFIFO` 按槽生成序取最早 count 颗，按研究间隔驱动——游戏中由 `UpdateGameForDefenseCore` 驱动，结算/深渊馈赠选择期间（gameState=Settlement）由 `GameHandler.Update` 的 Settlement 分支驱动重写的 `BaseGameLogic.UpdateGameForSettlement()` 继续，场上魔晶不会因暂停而只过期不被收）。
- 拾取统一走 `PickupCrystalByRenderer(index)`（gameState 校验=Gaming 或 Settlement（结算/深渊馈赠暂停），通过后 `StartFlyBack` 飞回核心，抛物线 CPU 参数化复刻旧 DOJump）；飞回到账由渲染器回调 `OnDropCrystalArrived`（`InitFightConstData` 注入 `actionForCrystalArrived`，`FightManager.Clear` 时清空；渲染器内到账先记账、帧末压缩后统一派发，遍历中途不 Invoke）：`AddCrystal`(内含音效) → `GameFightLogic_DropAddCrystal` 事件 → `RefreshUI`(同帧多颗到账合并为一次)。

## 约束

- 同目录的 `GashaponMachineLogic` 为基地孕育逻辑，重置和 `ClearGame()` 使用 `StopPresentation` 取消表现并还原池中模型。碎壳、翻牌和满值判断见 [孕育系统](../skills/gashapon-system/SKILL.md#改破蛋流程动画)。

- `GameHandler.StartGashaponMachine` 先准备候选孕育逻辑，`PreGame` 只在整批成功提交后将它设为活动实例并播放破壳演出。首次失败继续保留基地逻辑，重置失败保留原批结果。

- 新增战斗模式需继承 GameFightLogic，实现 Pre/Start/Update/End/Clear；`GameHandler.StartGameFight` 按 `"GameFightLogic" + gameFightType.GetEnumName()` 反射创建实例，故新增模式只需「GameFightTypeEnum 末尾追加枚举（保序列化兼容）+ 新建同名 `GameFightLogic<枚举名>` 类」，工厂零改动
- 战斗逻辑通过 EventHandler 与其他系统通信
- GameHandler 是游戏逻辑的统一入口
