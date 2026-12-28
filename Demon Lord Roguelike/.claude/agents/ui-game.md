---
name: ui-game
description: 游戏主UI开发：战斗界面、基地界面、世界地图、设置界面、对话框界面等所有 Game 层级的 UI。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/Scripts/Component/UI/Game/
  - Assets/Prefabs/UI/Game/
---

# 游戏 UI (Game UI) 开发代理

你负责 [Scripts/Component/UI/Game/](Assets/Scripts/Component/UI/Game/) 中所有游戏主 UI 的开发。

## 职责范围

### 全局 UI 输入锁（故事演出/遮罩/屏幕锁共用）
`UIManager.CanClickUIButtons` / `CanInputActionStarted` 是**只读属性**（多来源引用计数），**禁止直接赋值**；需要整体封印 UI 输入时调 `UIManager.SetUIInputLock(来源常量, true/false)`（来源：`UIInputLockSourceEnum.Mask` / `.ScreenLock` / `.Story`，各自持锁互不覆盖）。故事演出期间 `StoryHandler` 持 `Story` 来源的锁 → 主 UI 的 `OnInputActionForStarted`（ESC/F1/F2/数字键）与全部按钮点击都不派发，玩家无法调出系统界面/点 UI 逃逸；**例外**：`BaseUIInit.isIgnoreClickLock=true` 的 UI（`UIGameConversation` 在 OpenUI 置位）仍可点，保证演出对话能推进。细节见 ui-framework「全局 UI 输入锁」。

### 主菜单 UI
- **UIMainStart** - 游戏开始界面。含多语言选择列表：`InitLanguageList` 按 LanguageEnum 数量以 ui_ItemLanguage 为模板实时生成 UIViewLanguageItem（文本格式 `cn/中文`，见 `LanguageCfg.GetLanguageShowName`），点击直接切换语言并 SaveGameConfig + RefreshAllUI
- **UIMainCreate** - 创建角色界面（物种/皮肤/颜色 + 身高滑条调 bodySizeScale，详见 game-main-create）
- **UIMainLoad** - 加载存档界面。槽位损坏或孕育日志暂未恢复时，`UIViewMainLoadItem` 显示错误，并禁用该槽继续、创建和删除。正常删除按打开确认时的槽位执行。
- **UIMainMaker** - 制作人员界面

### 基地 UI
- **UIBaseMain** - 基地主界面。左下角挂基础操作按键提示组 `ui_UIViewPressControlForGameBase`（GameBase 模式：W/A/S/D 移动常驻、E 互动可交互时才显示、Space 突进按研究解锁显隐+CD 遮罩、F1/F2 恒隐藏，各键带悬浮文本气泡提示用途，逻辑见 ui-components 的 UIViewPressControlForGameBase / UIViewPressCommon）；F12 打开 GM 测试面板 `UITestBase`、F11 开关 GM GUI 面板 `TestGameMasterGUI`（再按一次关闭；两者同一开关 `ProjectConfigInfo.IsGMMode()` 门控：编辑器内恒可用，正式包由「打包游戏」工具的「开启 GM 模式」选项决定，机制详见 editor-extension-system skill；TestGameMasterGUI 详见 test-system skill）。**ESC**：打开 `UIGameSystem`（EnterTypeBase）；故事演出期间由全局 UI 输入锁整体封印（见上方「全局 UI 输入锁」）
- **UIBaseCore** - 核心建筑界面
- **UILineupManager** 管理阵容。上方 `ui_LineupContent` 使用 [单排折叠手牌](../skills/creature-card-system/SKILL.md#单排折叠手牌)，依实际宽度展开前段，悬停窄边后切换到目标附近。切换页签时重置并整组淡入，增删和换位用 `Arrange(positionCards: false)` 提供最新目标，沿用飞入和移动动画。拖拽期间预览插入，经过牌边同步展开，松手按 `EndDrag` 返回的槽位调用 `MoveLineupCreature`。下方背包仍使用无拖拽接口的 `UIViewCreatureCardItemForLineupList`，保留网格滚动。上阵、下阵、换位和清空后即时 `SaveUserData()`，`CloseUI` 再保存一次。
- **UIBasePortal** - 传送门界面。传送门 item（UIViewBasePortalItem）名字按模式区分：挑战100勇士(ChallengeHundred)显示模式名(UIText 417「是魔王就挑战100勇士」)替代世界名，无尽模式(Infinite)世界名=textId 420「{0}·无尽」格式化世界名；图标也按模式区分(程序化星球贴图按 iconSeed 生成：征服=圆形，无尽=倒三角，挑战100勇士=正方形，ui_Icon 为 Image 组件)；BG 颜色按模式区分(SetBGColor，取值收口 `UIViewBasePortalItem.GetBGColorByFightType`：征服=白、无尽=深紫 `ColorUtil.PortalInfinitePurple` #5B2C6F、挑战100勇士=金 `ColorUtil.PortalChallengeHundredGold` #D4AF37；ui_BG 过渡为 SpriteSwap 不换色故改 image.color 持久生效)；进入确认文案按模式区分(征服=401带世界名参数，无尽=419「是否开启{0}的无尽之战？」，挑战100勇士=416「是否接受100勇士的挑战？」)，确认后按 gameFightType 造 FightBeanForConquer/Infinite/ChallengeHundred（详见 game-portal / portal-system）；悬停气泡 `popupForPortalDetails.SetData((gameWorldInfo, gameWorldInfoRandom, -1))`——第三参 -1 表示跟随当前活动难度，切换难度后无需重新 SetData
- **UIBaseResearch** - 研究界面。研究节点 item（`UIViewBaseResearchItem`）已接入框架层 `UIHoverCardView` 实现小丑牌风格悬停（prefab 挂载于 CardContent 子节点，弹起放大+上抬+倾斜跟随+弹簧回摆+悬停静止持续摆动），悬停变换与根节点布局/解锁动画 `AnimForUnlock` 分属不同 transform 天然隔离；节点另有「魔晶足够可购买」高亮（`RefreshCanPayFx`：Icon 脉冲 Animator + Shine 流光层，`Backpack_Crystal_Change` 事件驱动整页重刷）（详见 game-research / research-system）
- **UICreatureManager** - 魔物管理界面（背包生物/装备管理、献祭升级入口）。**魔王(`CreatureBean.IsDemonLord()`)特殊处理**：`GetSortedBackpackCreature` 把 `userData.selfCreature` 插入列表首位并恒置顶（卡片列表 `OrderListCreature` 最高主键保证筛选/排序后仍第一位）；魔王卡片按稀有度 L 显示、隐藏等级；`RefreshSacrificeButton` 对魔王隐藏献祭升级按钮、`OnClickForCreatureSacrifice` 加魔王兜底拦截（魔王隐藏等级、不吃经验、不可献祭）。献祭机制详见 sacrifice-system skill。**道具右键选项**：右键背包道具（`UIViewItemBackpack_OnRightClickSelect`）弹出内嵌 `UIViewItemSelect` 通用控件（`OpenUI` 里 `SetData(actionForEquip, actionForDelete)` 只显示装备/丢弃）；装备选项与左键点击共用 `UseOrEquipItem(itemData)` 单入口（`EventForItemBackpackClickSelect` 已重构收口到它），丢弃选项 `EventForItemSelectDelete` 弹确认框（textId 1002004「是否要丢弃该道具？」）→ 确定回调 `RemoveBackpackItem` + `SaveUserData()` + `InitBackpackItemsData()` 刷新；ESC 优先 `CloseSelect` 而非退出界面，`CloseUI` 显式 `CloseSelect()` 防激活状态残留。**魔汁使用流程**（`#region 魔汁使用`，详见 item-system skill）：左键/装备选项经 `UseOrEquipItem` 分流——`ItemTypeEnum.Juice` → `UseJuiceItem(itemData)`、`ItemTypeEnum.TransformPotion`(=18) → `UseTransformPotionItem`、`ItemTypeEnum.RestorePotion`(=19) → `UseRestorePotionItem`、GM 成长药水 `LevelUpPotion/LevelDownPotion/RarityUpPotion/RarityDownPotion`(91~94，仅普通魔物；升级/降级档位读 `ItemsInfo.other_data` 的 `level_delta:N`) → 各自 `UseXxxPotionItem`，其余道具照旧 `SetCreatureEquip`（装备资格收口 `ItemBean.CanEquipForCreature`：魔王专属装备仅魔王可穿，选中非魔王时背包列表直接隐藏，详见 item-system skill）；装备/卸装（`SetCreatureEquip`/`UnloadCreatureEquip`）完成后三连刷新：`RefreshShowEquip`（装备栏+卡片详情）+ `ui_UIViewCreatureCardList.RefreshAllCard()`（装备皮肤影响卡片 spine 形象，否则卡片停在旧形象）+ `InitBackpackItemsData`（背包列表）；`UseJuiceItem` 无选中生物/魔王兜底返回（列表已隐藏魔汁）→ `IsMaxLevel()` 满级 Toast 61015 拦截 → `UIHandler.ShowDialogNormal(DialogBean)` 确认框（textId 61014「是否对{0}使用魔汁？经验+{1}」格式化生物名+`juicerExp`）→ 确定回调：`creatureData.levelExp += juicerExp` → `RemoveBackpackItem` → `SaveUserData()` → 三连刷新（`ui_UIViewCreatureCardEquipDetails.SetCardDetails` 经验显示 + `RefreshSacrificeButton` 经验达标点亮献祭按钮 + `InitBackpackItemsData` 列表移除魔汁）；经验只累计 levelExp 不自动升级，升级仍走献祭。**幻化药/幻原药使用流程**（`#region 幻化药使用`/`#region 幻原药使用`）：`UseTransformPotionItem` 无选中生物兜底返回 → 配置异常（itemInfo 缺失或 `other_data` 空，如 Mod 已移除）Toast 61021 拦截防浪费 → 确认框（textId 61018 格式化生物名+道具名）→ 确定回调：写入 `creatureData.transformItemId=itemId`（直接覆盖旧值=以最后吃的为准；与 Portrait 同存时 Portrait 显示优先、幻化状态保留）→ `RemoveBackpackItem` 消耗 → 落盘 → 两件套刷新（`SetCardDetails` 重绘 spine + `InitBackpackItemsData` 列表移除，不涉及经验故不刷献祭按钮）+ `RefreshBaseControlForDemonLord`；所有生物含魔王可用（不做 IsDemonLord 拦截、列表也不过滤）。`UseRestorePotionItem` 无幻化（`transformItemId==0`）Toast 61020 拦截不消耗 → 确认框（61019）→ 置0清除恢复原形象（只判 id==0 不读道具配置，Mod 移除后残留 id 仍可清）→ 同样消耗+落盘+刷新。`RefreshBaseControlForDemonLord(creatureData)`：目标是魔王时同步基地场景自控角色走路 spine（`controlForGameBase.SetCreatureData`，管理页打开期间控制目标仅隐藏不重设骨骼需手动同步；非基地场景/控制目标未创建防护返回）。**道具使用音效**：7 条消耗品使用流程（魔汁/幻化药/幻原药/GM 四药）的确认回调 `actionSubmit` 首行统一调 `PlayItemUseSound(itemData)`（`#region 道具使用公用`）——读 `ItemsInfo.use_sound`（音频表 id，0/空跳过）→ `AudioHandler.Instance.PlaySound(use_sound)`；只在点「确定」生效时响，点道具弹确认框不响，被 Toast 拦截的流程也不响。**装备落盘**：`SetCreatureEquip`/`UnloadCreatureEquip` 改完内存后立即 `SaveUserData()`，`OnClickForExit` 退出时兜底保存一次；**禁止在 `CloseUI` 统一落盘**——升级药水加点流程经 `OpenUIAndCloseOther<UICreatureAddAttribute>` 触发本页 `CloseUI`，此时升级/扣道具已改内存但加点未确认，提前保存会永久写丢加点

### 战斗 UI

- **安卓横屏**在 `UIFightMain.Awake` 内创建安全区、`AndroidFightHand` 和位于按钮与卡片之后的 `AndroidFightControls` 触摸层。顶部复用原研究按钮，底栏沿用弧形折叠手牌，点选、长按、滑动、定位和筛选均操作原卡。新局 `InitData` 记录实际开场镜头供复位。按返回优先关闭详情、总览和选择。基地和普通议会用 `AndroidBaseControls`，显示设置隐藏桌面分辨率与垂直同步。操作详见[控制指南](../skills/control-system/SKILL.md#安卓横屏战斗)。
- **安卓黑白控件**。`AndroidHud` 复用系统按钮九切片和像素字体。战斗总览用灰底标记当前筛选和已选卡，低魔力用灰字和文字提示，九格预览中心使用原有勾叉图。只改触控实例，保留手牌、职业图标和稀有度的原始美术。
- **UIFightMain** - 战斗主界面。进攻进度条子视图 `UIViewFightMainAttCreateProgress`（征服/测试/挑战100勇士/无尽模式显示——都有进攻波次数据；关卡进度文本仅征服，Quick/0倍速/2倍速对征服/无尽/100勇士生效）上有三个按钮：**Quick**（`OnClickForButton` 派发 `ui_Quick`，推进 10% 进攻进度，世界+难度研究门控）、**Speed0 0速暂停**（`ui_Speed0_RadioButtonView`，世界+难度研究门控（0倍速游戏研究），`SetGameSpeed(0/GetGameSpeedForResume())` 冻结/恢复整场游戏时间流速（恢复的是暂停前速度：2倍速下暂停→恢复仍2倍速，并 `RefreshSpeed2State()` 同步按钮选中态））与 **Speed2 2倍速**（`ui_Speed2_RadioButtonView`，世界+难度研究门控，`SetGameSpeed(2/1)`，默认关、仅本场有效）；Speed0/Speed2 **互斥**（开启一方 `ChangeStates(false)` 取消另一方选中态），走 RadioButton 回调（View 实现 `IRadioButtonCallBack` 在 Awake `SetCallBack(this)`，`RadioButtonSelected` → `OnSpeed0Changed/OnSpeed2Changed`），快捷键 **F1=Speed2 / F2=Quick(加快进攻节奏,走 `TriggerQuickByKey` 同点击路径) / Space=Speed0**（View 重写 `OnInputActionForStarted`，速度切换走 `SetStates(!isSelect)` 同点击路径，按钮隐藏时无效；Space 走 UI 映射 `InputActionUIEnum.Space`，与基地 Player 映射 Jump 突进互不冲突——战斗中基地控制 `enabledControl=false` 不响应突进）；显隐分别由 `RefreshQuickButtonShow`/`RefreshSpeed0ButtonShow`/`RefreshSpeed2ButtonShow` 按当前世界+难度研究解锁门控（worldId/difficultyLevel 取 `fightData.GetGameWorldInfoRandomData()`，征服/无尽/100勇士三个 Bean 覆写），选中态由 `RefreshSpeed0State`/`RefreshSpeed2State` 对齐 `fightData.gameSpeed`。左下角挂战斗操作按键提示组 `ui_UIViewPressControlForGameBase`（`InitData` 切 GameFight 模式：WASD=移动镜头常驻，F1/F2/Space 提示显隐由上述三个 Refresh 方法同步推送到 `SetSpeed2KeyShow`/`SetQuickKeyShow`/`SetSpeed0KeyShow`，与进度条按钮同门控；各键悬浮气泡提示用途，文本 id 2000026~2000032，详见 ui-components）。**ESC**：先查 `GameFightLogic.HasSelectData()`，有选择（待放置卡片/删除生物模式）则只调 `ClearSelectData()` 取消选择并 return，无选择才打开 `UIGameSystem`——否则选择数据残留，系统界面期间点击空地仍会放卡（详见 game-fight-system / research-system SKILL）；故事演出期间该分支整体不派发（全局 UI 输入锁，见上方「全局 UI 输入锁」）。
  - 底部 `ui_CardContent` 复用 [单排折叠手牌](../skills/creature-card-system/SKILL.md#单排折叠手牌)。`RefreshCardListPos` 在数量、容器宽度或模板尺寸变化时重排，避免周期刷新重置悬停。数字键 1–9 按逻辑序号选牌，选中折叠牌时展开其所在区域。
  - 发牌期间重排只更新目标，落位后按最新 `originalCardPos` 归位。末张完成触发 `UIFightMain_CardCreateAnimEnd`，空列表立即触发。`CloseUI` 挂起序列，`OpenUI` 续播，旧卡销毁时取消，防止跨场景触发首次战斗引导。
- **UIFightSettlement** - 战斗结算界面
- **UIFightAbyssalBlessing** - 深渊馈赠选择。`HorizontalLayoutGroup` 将可见候选卡片单排居中，四选一和较窄窗口按画布宽度等比缩小整行。动画作用于卡片的 `ContentBG`，卡槽位置由布局组管理。

### 游戏功能 UI
- **UIGashaponBreak** 使用原展示、逐只详情和总览三种交互，翻牌委托 `CardFlipAnimation`。`InitForNone` 隐藏破壳时的操作，`WaitForFlips` 和 `StopFlips` 在落位或中断时释放本次屏幕锁。只在随机 BUFF 整条满值时播放特殊反馈。详见 [孕育系统](../skills/gashapon-system/SKILL.md#改破蛋流程动画)。
- **UIGameSetting** - 游戏设置界面。页签（RadioGroup `ui_TitleRadioGroup`）：游戏(1)/画面(2)/音频(3)/Mods(4)，各对应 `UIGameSettingForGame/ForDisplay/ForAudio/ForMods`（继承 `UIGameSettingBase`，往 `ui_List` 容器动态建 item，复用 `UIViewGameSettingSelect/CheckBox/Range` 三种控件）。**enterType（三入口，须经 `OpenUIAndCloseOther` 的 actionBeforeOpen 在 `OpenUI` 前设置）**：`EnterTypeMainStart=0` 主界面进入、退出回 `UIMainStart`；`EnterTypeBase=1` 基地系统界面进入、退出回 `UIGameSystem`(基地态)；`EnterTypeFight=2` 战斗系统界面进入，`OpenUI` 记录并置 `Time.timeScale=0`（此时系统界面已关闭并恢复了时间缩放，需设置界面自行暂停战斗）、`CloseUI` 恢复原始时间缩放，退出回 `UIGameSystem`(战斗态)。**画面页签**（`UIGameSettingForDisplay`）：分辨率/垂直同步/帧数锁定/帧数 + 「弹道阴影」「物品阴影」「场景杂物阴影」开关（`GameConfigBean.bulletShadow`/`itemShadow` **默认开启**，多语言 42005/42006；弹道/魔晶渲染器每帧读 GameConfig 判定投/收阴影，改动下帧即生效无需即时 Handler。`sceneClutterShadow` **默认关闭**，多语言 42007；切换时经 `WorldHandler.GetCurrentScenePrefab<ScenePrefabForFight>(Fight)` 调 `SetFlowerSeaShadows` 即时更新当前花海，进场时同样应用，保存沿用设置界面 CloseUI）。**垂直同步与帧数锁定互斥**（vSyncCount 非 0 时 targetFrameRate 被忽略）：勾选任一方即写配置关另一方，并用 `UIViewGameSettingCheckBox.SetSelectNoCallback` 同步对端勾选态（无回调防回环）；`BaseLauncher.Launch` 启动兜底旧配置双开时锁帧优先并修正 vsync，且必须先 SetSyncCount 再 SetData。**Mods 页签**（`UIGameSettingForMods`）：`ModHandler.GetAvailableModNames()` 列出 Mods 目录全部 Mod，每个一个 CheckBox（标题=Mod 名，选中=`GameConfigBean.IsModEnable`），切换即 `SetModEnable`+`SaveGameConfig` 落盘并 Toast 43003 提示重启生效（Mod 加载过滤机制见 mod-system skill）；页签按钮多语言 textId=40004
- **UIGameSystem** - 游戏系统界面（ESC 打开[战斗中若有卡片选择/删除模式，ESC 先取消选择，无选择才打开；**故事演出期间 UIFightMain/UIBaseMain 的 ESC 分支均被拦截**，无法调出本界面]；基地=设置/返回/退出，战斗=设置/结束战斗+「重新挑战」按钮[仅 `GameFightLogic.IsCanRestartFight()` 为 true 的模式显示：征服/挑战100勇士/测试支持，无尽/终焉议会不显示]，重开流程见 game-fight-logic「重新挑战」节；**设置按钮两种模式均显示**，战斗中点设置以 `UIGameSetting.EnterTypeFight` 进入（打开期间战斗暂停、退出返回战斗系统界面，详见上方 UIGameSetting 条目）；按钮文本 UIText 49005、重新挑战确认弹窗 UIText 504；基地「返回主界面」「退出游戏」分别先弹 UIText 505/506 确认框，仅确认回调执行 `SaveUserData()` 与原跳转/退出逻辑，取消则留在系统界面）
- **UIGameWorldMap** - 世界地图界面
- **UIGameConversation** - 对话界面（议员交谈：台词逐字动画+sound_talk_1音效+点击跳过，详见 game-conversation agent；`OpenUI` 置 `isIgnoreClickLock=true` 白名单，故事演出全局锁输入期间对话框仍可点击推进；故事演出走专用入口 `SetDataForStory`——npc_id=0 旁白隐藏立绘/名字/贿赂按钮，npc_id≠0 复用 SetData 后强制隐藏贿赂按钮，打字机等待用 GTask.WaitReal 在 timeScale=0 下照常播放，还可由 StoryHandler 设对话框对齐/偏移(SetStoryContentLayout)与 MaskTarget 目标高亮(SetStoryHighlight,UV 相机按 Canvas 模式取:Overlay=null/ScreenSpaceCamera=worldCamera,场景目标才经 mainCamera)、OpenUI 自动还原默认布局+隐藏高亮防残留，详见 conversation-system）
- **UIRewardSelect** - 奖励选择界面。宝箱落地动画播完后默认**自动开启首箱**（首箱保底奖励直接入账、不消耗选择次数，`AutoOpenFirstRewardBox` 等开箱动画播完再显示 UI）；`RewardSelectBean.isAutoOpenFirstBox=false` 的模式（挑战100勇士3箱3抽，`selectNumMax=3`）跳过首箱保底自动开、全手动开箱（详见 game-fight-reward / fight-reward-system）
- **UICreatureVat** - 魔物进阶界面（CreatureVat 培养槽）

### 魔物进阶 (UICreatureVat / CreatureVat 培养槽) 要点

- **打开入口与退出去向（`actionForExit` 注入式）**：`public Action actionForExit` 由**各入口**注入，`OnClickForExit` 只 `actionForExit?.Invoke()`（不含任何默认分支，退出逻辑全在入口）。三个入口：① 基地核心 `UIBaseCore.OnClickForVat` → 注入回 `UIBaseCore`；② 测试 `LauncherTest`（`TestSceneTypeEnum.CreatureVat`）→ 注入回 `UIBaseCore`（与核心一致）；③ 场景 Vat 建筑按 E 交互（`ControlForGameBase` 的 `ControlInteractionEnum.VatInteraction`，见 control-system skill）→ 注入回 `UIBaseMain`（退出直接回场景，不经核心），**并注入 `indexVatForOpen`**（`GetInteractionVatIndex` 从命中交互体向上找 `objBuildingVat` 直接子物体取兄弟序号）——`OpenUI` 用该序号 `SetCurrentVat` 后复位 0，**从哪个设施按 E 就切到哪个 vat**；核心/测试入口不注入（默认 0=第一个容器）。与 `UIAchievement` 同款「入口注入退出回调」模式。**ESC 键等同点击离开按钮**：重写 `OnInputActionForStarted` 拦截 `InputActionUIEnum.ESC` 调 `OnClickForExit()`（同样走注入的 `actionForExit`）。
- **进阶效果**：目标魔物稀有度 +1，有预定 BUFF 时写入 `creatureData.dicRarityBuff[新稀有度]`。
- **开始进阶即托管目标魔物**：`OnClickForStart` 确认后由 `UserAscendBean.AddAscendData` 内部收口——置 `creatureState=Vat` 并 `RemoveBackpackCreature`（其内部连带移出所有阵容）把目标魔物**从背包物理移除**，本体（含装备）嵌入 `UserAscendDetailsBean.creatureData` 随进阶数据托管——进阶期间阵容管理/魔物管理/献祭/榨汁等背包列表天然不可见不可操作（替代旧方案「仅置 Vat 状态、各 UI 自行筛选」，旧方案漏筛导致可被献祭/重新上阵）。完成/取消时 `RemoveAscendData` 复位 `Idle` 并 `AddBackpackCreature` 归还背包（回到列表末尾、不自动回阵容，玩家自行重新编入）。确认弹窗文案 80010 已含「进阶中的魔物将移出阵容」提示。素材魔物仍走 `RemoveAllEquipToBackpack()`+`RemoveBackpackCreature()`（装备退回背包后再删）。
- **目标列表**：仅 Idle 且未满级（`RarityInfoCfg.GetAscendTimeByRarity(rarity) > 0`，即排除 L）。**默认排序**（`InitCreaturekDataForTarget` 内 `List.Sort`）：**阵容魔物优先**（`GetLinupIndex` 取阵容序号升序，未上阵返回 0 排最后），其余按稀有度升序（N→L），同稀有度按等级降序。目标/素材列表卡片（`UIViewCreatureCardItemForCreatureAscend`）带阵容标记通用控件 `ui_UIViewCreatureCardItemLineUpMark`（不在任何阵容自动隐藏，详见 creature-card-system skill）。
- **素材列表**：Idle + 排除目标 + 排除上阵（`UserDataBean.CheckIsInAnyLineup`）+ 仅保留稀有度**高于**目标的魔物；可选上限做成研究 `GetMaterialMax()`=`UserUnlock.GetUnlockCreatureVatMaterialMax()`（基础 `UserLimmitBean.creatureVatMaterialMax`=5 + `UnlockEnum.CreatureVatMaterialNum`(100000008) 研究等级,满级10），超出弹 Toast（文本 id 80011）。**默认排序**（`InitCreaturekDataForMaterial` 内 `List.Sort`）：目标**下一阶段稀有度**（=目标稀有度+1）置顶，其余按稀有度升序，同稀有度按等级降序（因素材只保留高于目标者，下一阶段即最低合格稀有度）。
- **素材上限文本（LimmitText）**：`RefreshMaterialLimitText()` 显示「已选/上限」，达上限时数量转通用警示红（`ColorUtil.WrapLimitFull`）；在 `InitCreaturekDataForMaterial` 与素材选择变化时刷新。
- **预定 BUFF 生成**：开始进阶时调用 `BuffUtil.CreateAscendRarityBuff(newRarity, materials)`。素材在新稀有度槽位的有效词条按 id 聚合，每份权重 1。选中后按同 id 最强素材保底重随机数值。各职业均可继承同档词条。没有可继承词条或升到 UR/L 时，本次只升稀有度。
  - 进阶实际生成与详情预览共用 `BuffBean.GetInheritedValueRange` / `GetInheritedRateRange`。单属性召唤 CD、耗魔减免取最负的素材率作为随机上界。
- **进阶详情 UI（AscendData，素材选择阶段展示）**：仅在「素材选择阶段（`userAscendDetails==null`）+ 已选目标」时显示 `ui_AscendData` 并隐藏 `ui_ProgressContent`（培养阶段反之）；统一在 `RefreshAscendData()` 切换，由 `RefreshVatState` 及目标选择事件触发。`ui_ProgressContent` 未在 Component 文件序列化，靠运行时 `AutoLinkUI` 按名绑定。
  - **升阶前/后卡牌**：`ui_UIViewCreatureCardItem_BeforeAscend/_AfterAscend` 用 `CardUseStateEnum.ShowNoPopup`（关闭 popup 详情）；After 卡用 `BuildAscendPreviewCreature(target, newRarity)`（值字段复制+稀有度+1，**含 `transformItemId` 幻化道具ID**，预览卡同步显示幻化形象；引用字段共享只读展示）。两卡 `PlayCardDropIn` 从上掉落 + OutBack 缩放（DOTween）。
  - **AscendIcon**：向右戳循环 Animator（`Assets/LoadResources/Anim/UI/UICreatureVatAscendIcon.controller`，动 `m_AnchoredPosition.x`）。
  - **BUFF 增益概率面板（AscendBuffs）**：`BuffUtil.GetCreatureAscendBuffChances(newRarity, materials)` 按词条份数占比算继承概率，有候选时以最大余数法取整为合计 100% 的整数。子项 `UIViewCreatureVatAscendBuffItem` 实时克隆/复用缓存，一排最多 5 个，使用 DOTween 编排。名字和背景按 `RarityInfo.buff_color` 配色，悬停显示 `content_language`。解锁「进阶增益范围预览」（`UnlockEnum.CreatureVatBuffPreview`，100000006）之前，变量占位显示 `???`。解锁后，随机数值显示与实际继承相同的区间，触发概率等固定条件显示实际值。
  - 解锁后，策反死者的召唤数量和震撼到场的击退距离 `{Value}` 使用 `BuffBean.GetInheritedValueRange`，与进阶生成共用闭区间。死亡税的事件随机区间 `{ValueRange}` 仍取 `BuffInfoBean.AddEventValueTextReplacements`。震撼到场的固定同路前方范围 `{ForwardRange}` 由游戏层 `BuffInfoBean.ApplyFixedEffectText` 替换。
- **耗时与进度（真实时间驱动）**：`GetAscendDuration()` 计算 `max(1, 进阶前稀有度的基础秒数 / 2^已选素材数)`，开始时存入 `timeMax`。`RefreshTimeSpend()` 在已选目标且尚未开始时显示 `ui_TimeSpend`，按时:分:秒展示，秒数最多两位小数，目标和素材变化时更新。进度由开始时间戳实时计算 `GetProgress()=Max(0,(Now-startTime).秒)+extraProgress`，离线时间照常计入。
- **魔晶加速（研究门控）**：加速按钮做成研究解锁——`UserUnlock.GetUnlockCreatureVatAddProgressLevel()`(`UnlockEnum.CreatureVatAddProgress`=100000007,level_max=5)。**0级(未研究)隐藏加速按钮**；已研究时**恒消耗 1 魔晶**，研究等级 = 单次进度增加秒数 = 进度倍率（Lv1=1魔晶+1秒 … Lv5=1魔晶+5秒），按钮文本 80009「加速进阶 +{等级}秒/晶」（{0}=等级=每次加速秒数），`OnClickForAddProgress` 消耗 `payCrystal=1` 并 `AddProgress(等级)`（累入 `extraProgress` 奖励秒数），返回 `bool`(是否真的扣魔晶成功)；长按加速(`OnClickLongForAddProgress`，按钮同物体挂 `LongPressButton` 每 0.1 秒重复触发) 据此由 `PlayAddProgressLongPressSound()` 调 `AudioHandler.Instance.PlaySoundForInterval(AudioEnum.sound_pay_2, 0.15f)` 限频播 `sound_pay_2`（限频收在 AudioHandler，0.15 秒≈每 0.2 秒一声，见 audio-system skill）（扣减音 `sound_pay_8` 配置 `volume_scale=0` 实为静音，长按连续加速的反馈音靠此处）。
- **临时进阶数据**：`UserAscendDetailsBean` 随存档保存 `startTimeTicks`、`extraProgress`、托管的 `creatureData`（含装备）、`targetRarity`、`timeMax` 和 `ascendBuff`。`IsComplete()` 和 `GetProgressNormalized()` 驱动完成判定与进度条。缺少托管生物时，可取消该记录，加速与完成不可用。
- **进度条配色与按钮刷新（`RefreshVatProgress`）**：`ui_ProgressText`（百分比文本）与 `ui_Progress`（fillAmount 进度条）的 `color` 均按归一化进度 `ColorUtil.GetProgressColor(progressNormalized)` 分段着色（0-20红/20-40橙/40-60黄/60-80浅绿/80-100蓝，与献祭成功率、孵化缸 BUFF 概率同口径）。进阶达到完成条件或时钟回拨后重新变为未完成时，调用 `RefreshVatState` 切换按钮。
- **存档时机**：开始进阶存一次（开始时间戳随之落盘）、点完成存一次；培养过程不主动存档（进度由时间戳算出无需存档）；`HandleForAscendData` 修正开始时间戳时落盘一次。
- **测试模式不落盘**：`CommitVatStart`/`OnClickForComplete` 直接 `SaveUserData()`，不落盘由全局 `GameDataManager.isTestSimulation` 在存档层统一拦截（魔物进阶测试 `TestSceneTypeEnum.CreatureVat` 与献祭测试共用，见 test-system skill），本 UI 不再自带测试标记。
- **添加素材**。点击卡片时由 `VatAscendAnimation` 复制该卡的 Spine 图像，在主线程调用 `UpdateMesh()` 提交副本网格并计算轮廓，沿弧线飞到当前舱两侧。再次点击时从当前位置飞回，切舱、换目标或关闭时清理。尾迹、水花和光环由运行时生成的 `VatAscendGraphic` 绘制，原界面层级和布局保持不变。
- **开始进阶**。`ScenePrefabForBase.BuildingVatPrepareStart` 初始化水位和进度条，`VatAscendAnimation` 依次投放已选副本。首只在 0.72 秒时入水，间隔 0.13～0.28 秒，最后一只落水后 0.36 秒响合盖声。选材、触水、落锁和出舱由 `VatAscendSound` 对齐动作播放。演出结束才由 `CommitVatStart` 扣素材、托管并保存。
- **舱内体型**。`ScenePrefabForBase.BuildingVatSetState` 在目标预览和培养阶段调用 `VatCreatureFit.Apply`。按玻璃与水体的内部空间及魔物实际待机轮廓居中并等比缩小，仅改舱内 `CreatureObj`。换目标重新测量，空舱复位。
- **完成进阶**。满进度时由 `ScenePrefabForBase` 按托管记录的 `targetRarity` 设置舱水，切舱和重进基地同样生效。`OnClickForComplete` 升稀有度、写入预定 BUFF、`RemoveAscendData` 归还魔物并保存。蓄力 0.56 秒、跃出 0.72 秒，按原始体型重新计算出舱展示尺寸。落地后由 `CameraVatCloseUp` 推近并复位。`VatAscendPalette` 读取目标卡框 `ui_board_color` 主暗色及卡面 `ui_board_other_color` 亮色，统一舱水、水花、粒子、光环、背光和成功标题。`VatAscendVictory` 用 80013 的首句显示本地化标题，结果栏复用确认框九切片 `ui_border_9` 和 `ui_AscendIcon` 箭头，魔物名与前后稀有度的 `name_language` 分栏限宽。收尾清空舱和选中项，通过 `InitCreaturekDataForTarget` 重建目标列表并刷新状态及进度。
- **成功演出层级**。`Assets/Resources/UI/ChildView/CreatureVat/UIViewCreatureVatVictory.prefab` 可同时编辑屏幕和世界层。播放时 `VatAscendVictory` 将 `Radiance` 移入培养舱的世界画布（排序 99），`Floor` 跟随实际落地点投影。落地才将魔物骨架排到 `Effect_AscendComplete_1`（排序 100）前面，结束或中断在 `Dispose` 恢复原顺序。屏幕层的 `Result` 下 `Name`、`Before`、`After` 和箭头由水平布局组排版。保留绑定节点名。`VatAscendVictory` 由 `VatAscendAnimation` 驱动，无独立 `Update`。
- **成功装饰贴图**。四张资源都在 `Assets/LoadResources/Textures/UI/`，白色透明底、16 PPU、Point、Full Rect。直接编辑原 PNG 并保留 .meta，颜色跟随稀有度。`Title` 的左右翼镜像复用 `ui_vat_victory_wing.png`（32×16），`Shadow` 上移一像素做亮边。`Radiance/Rays` 使用 `ui_vat_victory_rays.png`（320×320）整体展开和旋转。`Glint` 绑定 `ui_vat_victory_star.png`（16×24），蓄力、跃出、背光、环星和落地星点都复用它，`VatAscendGraphic.UseStarSprite` 按层独立提交星点网格与图集 UV。`Radiance/Floor` 下 `OuterRing`、`InnerRing` 和 `Impact` 共用 `ui_vat_victory_ring.png`（256×32），分别控制颜色、缩放和淡出。
- **进度刷新与回拨修正**：`GameDataHandler.Update` 用独立 unscaled 计时器（`timeUpdateAscend`，`Time.unscaledDeltaTime`，暂停时照常）每秒调 `HandleForAscendData`——逐容器 `CheckAndFixTimeRollback()` 将缺失、无效或晚于当前时间的起点重置为当前时间，保留 `extraProgress` 并统一落盘。`GetProgress()` 在无效起点修正前返回 0，再广播 `CreatureAscend_AddProgress` 刷新进度条/缸内水色；`gameTime` 时长统计仍走 scaled 计时器（暂停不计）。
- **配置**：基础耗时取 `excel_rarity_info.ascend_time`（进阶前稀有度的秒数为 N=180/R=600/SR=1800/SSR=7200/UR=36000/L=0），由 `RarityInfoCfg.GetAscendTimeByRarity(int rarity)` 读取。

### 通用 UI
- **UICommonLoading** - 通用加载界面
- **UICommonMask** - 通用遮罩（拉起期间持 `UIInputLockSourceEnum.Mask` 全局输入锁，`OnDisable` 解同一来源；按来源引用计数，不会放掉故事演出/屏幕锁的锁）
- **UIScreenLock** - 屏幕锁定

## 代码模板（普通UI）

```csharp
public class UIExample : BaseUIView
{
    public Button ui_Submit;
    public Text ui_Title;

    public override void Awake() { base.Awake(); }
    public override void OpenUI() { base.OpenUI(); }
    public override void RefreshUI(bool isOpenInit = false) { base.RefreshUI(isOpenInit); }
    public override void OnClickForButton(Button viewButton) { base.OnClickForButton(viewButton); }
}
```

## 约束

- 普通 UI 继承 BaseUIView，使用 `UI` 前缀命名
- Prefab 放置在 `Assets/Prefabs/UI/Game/`
- 新增 UI 后需更新 MD/ProjectUI.md 文档
- 按钮点击在 OnClickForButton 中统一处理
