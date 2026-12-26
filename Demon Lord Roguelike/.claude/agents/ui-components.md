---
name: ui-components
description: UI通用组件开发：ScrollGrid、SelectView、CartogramBarView、ProgressView、DropdownView、RadioButton等框架层UI组件。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/FrameWork/Scripts/Component/UI/
  - Assets/Scripts/Component/UI/Common/
---

# UI 通用组件 (UI Components) 开发代理

你负责框架层 [FrameWork/Scripts/Component/UI/](Assets/FrameWork/Scripts/Component/UI/) 和游戏层 [Scripts/Component/UI/Common/](Assets/Scripts/Component/UI/Common/) 中的通用 UI 组件开发。

## 职责范围

### 框架层 UI 组件
- **ScrollGrid** - 滚动网格（Horizontal/Vertical/Cell/BaseContent）。`SetCellCount` 重建时「保持位置」（offsetMin 按旧 offsetMax 换算滚动偏移不变），重建后已主动补一次 `OnValueChange` 复用校正——否则 content 位置不变时 ScrollRect 不再派发 onValueChanged，新 cell 全停在顶部导致视野处列表空白（UIAchievement 切页签空白即此坑）；`AddCellListener` 应在 Awake 只注册一次，放 Refresh 里会随每次刷新重复累积
- **ScrollGrid 两套对齐正交**：`crossAlign`（0=Start/1=Center/2=End，已被 prefab 序列化，**禁止改 int 值**）对齐「整块网格」在交叉轴上的位置；`lastRowAlign`（`ScrollGridLastRowAlign`：0=Start 靠左/1=Center 居中/2=End 靠右）只控制「数据末行不满时」末行元素在整行槽位内的对齐（cellCount 不是每行槽位数整数倍才有空闲槽，纵向=col、横向=allCol）。末行偏移 = 空槽宽度按对齐方式分配（Start=0、Center=空槽总宽/2、End=空槽总宽；Center 且空槽数为奇数时是半格偏移，**不落在格子线上**），由 `CellUpdate` 按行号统一施加。**`ScrollGridCell.layoutPosition` 存「不含末行偏移的规范位置」**：滚动复用搬移（`OnValueChange`）与行列反算（`CellUpdate` 反算 x/y）一律只用它，视觉上的 `anchoredPosition3D` 带偏移，直接反算会把偏移 ceil 成多一列导致 index 错位
- **SelectView / SelectColorView** - 选择器 / 颜色选择器
- **CartogramBarView / CartogramBarForItem / CartogramBaseView** - 柱状图组件
- **ProgressView** - 进度条
- **DropdownView** - 下拉框
- **RadioButtonView / RadioGroupView** - 单选按钮 / 组
- **ButtonExtendView** - 扩展按钮
- **LongPressButton** - 长按按钮
- **LineView** - 连线组件
- **UITextLanguageView** - 多语言文本组件
- **DialogView** - 弹窗基类
- **PopupShowView / PopupShowCommonView** - 气泡基类（已内建出现/消失动画：开关字段 `isAnimForShow`/`isAnimForHide`/`isAnimWithFade` + virtual 方法 `AnimForShow()`/`AnimForHide(onComplete)`/`ShowWithAnim()`/`HideWithAnim()`，DOScale 弹出/缩回+可选淡出，全部 unscaled；子类可在 Awake 置开关=false 或 override 定制；UIHandler.ShowPopup/HidePopup 已收口走 ShowWithAnim/HideWithAnim）
- **PopupButtonView / PopupButtonCommonView** - 气泡按钮（PopupButtonCommonView 另支持右键：`AddListenerForRightClick(Action<PopupButtonCommonView>)` 订阅，其 `OnPointerClick` 仅转发右键——Button 只响应左键，且点击事件冒泡到 Button 所在物体即被吞掉，**右键必须与 Button 同物体接收**，挂根节点的 `IPointerClickHandler` 收不到）
- **ToastView** - 提示基类
- **MsgView** - 消息视图
- **AudioView / ButtonAudio** - 音频控制组件
- **CursorView** - 光标组件
- **UIHoverCardView** - 小丑牌(Balatro)风格通用悬停组件（继承 BaseUIView，实现 IPointerEnter/Exit/MoveHandler）：鼠标进入弹起放大(OutBack 回弹)+上抬，光标在卡面内移动时卡牌朝光标方向 3D 倾斜(视差跟随)，倾斜由欠阻尼弹簧驱动(与 PopupShowView 位置弹簧同款半隐式积分写法，unscaledDeltaTime)故快速划过会甩动、松手回摆，悬停静止期间叠加双轴错相持续摆动(悬空摇晃感, 渐入渐出)，移出还原(OutQuad)。参数：`targetTransform`(空=自身)、`hoverScale`、`scaleDuration`、`hoverLiftOffset`(zero=不上抬)、`maxTiltAngle`(0=纯缩放)、`tiltFollowSpeed`、`tiltOvershoot`、`idleSwayAngle`(悬停持续摆动幅度,0=无)、`idleSwayFrequency`(摆动频率)、`isListenPointer`(关闭后仅外部驱动)。API：`PlayEnterAnim()`/`PlayExitAnim()`/`KillHoverAnim()`(OnDisable/OnDestroy 自动调)/`SetHoverSuppressed(bool)`(其他动画独占目标变换时抑制)/`RefreshOriginalTransform()`(外部永久改变换后重缓存；`Awake`+`Start` 自动各缓存一次，Start 重缓存保证拿到布局/SetData 后的真实静止态)。事件沿射线接收层向上冒泡，可挂 item 根节点；若目标物体的位置/缩放由外部布局管理（如研究树 SetPosition），应新建子节点挂本组件驱动子节点，与布局隔离。大列表性能设计：刻意不调基类Awake(无ui_字段无需反射链接、不注册按钮避免与宿主View重复注册点击)、`RegisterInputAction`/`UnRegisterInputAction`重写为空(不响应UI快捷键，避免每实例订阅全部输入动作导致每次按键向所有实例扇出协程)、父Canvas缓存(指针移动高频触发不再沿层级查找)
- **MaskUIView** - UI 遮罩
- **BaseEffectView** - 特效视图基类
- **SecretCode** - 秘钥输入

### 游戏层通用组件 (Common)
- **魔眼卡背与翻牌** 用 `CardBackGraphic.Create(parent)` 创建静态卡背，用 `CardFlipAnimation.Play(front, delay, onReveal)` 翻到现有卡面。延迟后 0.26 秒揭面、0.38 秒落位，可通过返回序列的 `Kill()` 还原。见 [通用翻牌](../skills/creature-card-system/SKILL.md#魔眼卡背和通用翻牌)。
- **UIViewItemBackpack / UIViewItemBackpackList** - 背包相关（`FilterItems` 过滤规则：`itemData.CanEquipForCreature(creatureData)`（含魔王专属校验：选中非魔王生物时魔王专属装备直接隐藏）或（普通魔物成长消耗品：`Juice`/4 种 GM 药水 `LevelUpPotion`/`LevelDownPotion`/`RarityUpPotion`/`RarityDownPotion` 且 `!creatureData.IsDemonLord()`）或 `GetItemType()==TransformPotion`(=18) 或 `GetItemType()==RestorePotion`(=19)——选中魔王时魔汁与 GM 成长药水在管理页列表隐藏、普通魔物可见；幻化药/幻原药不带 IsDemonLord 排除（所有生物含魔王可见可用）；`creatureData==null` 如 UIDialogSelectItem 经 `AddValidItems` 显示全部配置有效道具（配置缺失的失效道具——如所属Mod未开启——所有分支统一隐藏不展示，数据保留待Mod重开恢复）。右键经 `ui_UIViewItem` 的 PopupButtonCommonView 转发（Awake 里 `AddListenerForRightClick`）触发 `UIViewItemBackpack_OnRightClickSelect`，左键仍走 `UIViewItemBackpack_OnClickSelect`）
- **UIViewItemSelect** - 道具选项通用控件（`Common/ItemSelect/`：送礼/丢弃/装备三按钮，`SetData` 传回调即显示、为空隐藏；`ShowSelect(itemData, targetTF)` 定位到目标道具弹出；点背景/选项均关闭，点选项先关闭再 `Action<ItemBean>` 回调，业务归使用方。使用方：UIDialogSelectItem 按 Bean 回调显隐、UICreatureManager 右键弹装备+丢弃）
- **UIViewItem** - 道具项基类（`Common/Item/`，字段 itemData + SetData/SetIcon/SetNum/SetItemBG/SetItemPopup；**SetData 同引用也必刷数量**：消耗品栈消耗后 Bean 引用不变而 itemNum 变化，旧「同引用整段 return」会让数量停在旧值；现 SetNum 每次必调，图标/背景/弹窗仅换道具时刷）
- **UIViewItemEquip** - 装备项
- **UIViewCreatureCardItem / List / Details** - 生物卡片（基类实现 `IPointerEnterHandler`：鼠标悬停统一播放 `sound_card_7`（`OnPointerEnter` virtual，子类 override 须调 base；`UIViewCreatureCardItem_OnPointerEnter/OnPointerExit` 事件由战斗卡片 ForFight 与阵容行卡片 ForLineup 派发——后者只派事件、自身不动层级，由 UILineupManager 统一处理：悬停置顶/离开按槽位还原/拖拽中锁定，层级规则详见 creature-card-system）。战斗卡片 `UIViewCreatureCardItemForFight` 含 `ui_AbyssalBlessingContent`(GridLayout)+`ui_AbyssalBlessingItem`(Image 模板)：`RefreshAbyssalBlessing` 遍历 `dicAbyssalBlessingBuffsActivie`，用 `AbyssalBlessingUtil.IsAbyssalBlessingTargetCreature(...,FightDefense)` 取「实际作用于本魔物」的馈赠——含全体防守加成与定向到本魔物的(单体定向类，按锁定 UUID 匹配)，排除敌方/核心/掉落/奖励/复制类；克隆体(增殖)只显示全体馈赠不显示单体定向；按个数动态克隆 Item 图标(缓存池复用)，并监听 `Buff_AbyssalBlessingChange` 刷新。⚠️ 现役 4 族馈赠均不改生物数值，当前卡面不会出现馈赠图标）。**魔王(`CreatureBean.IsDemonLord()`)特殊渲染**：卡片项/详情稀有度统一按魔王专属档 `RarityEnum.DemonLord`(=999) 显示（取 `RarityInfo` id=999 深黑+暗紫红配色；999 为魔王标记值非真实档位，不参与排序/进阶/BUFF/CMP 等数值比较）、隐藏等级(`SetLevel(level,isHide)` / `SetLevelData` 隐藏等级与经验条)、详情隐藏召唤耗魔 `ui_MP`；魔王在魔物管理列表恒置顶第一位（`UIViewCreatureCardList.OrderListCreature` 加最高主键 `OrderByDescending(IsDemonLord)`）。**阵容卡片拆分**：阵容行卡片 `UIViewCreatureCardItemForLineup`（带 IBeginDrag/IDrag/IEndDrag 拖拽换位，仅用于阵容行）与阵容管理列表卡片 `UIViewCreatureCardItemForLineupList`（无拖拽接口，接管 LineupSelect 遮罩，作列表 tempCell）——ScrollGrid 列表 cell 若带拖拽接口会截获 uGUI 拖拽事件（不再冒泡给父级 ScrollRect）导致列表无法拖拽滚动，故列表/阵容行分两类。阵容标记通用控件 `UIViewCreatureCardItemLineUpMark`（独立 prefab，嵌套进卡片 prefab 的 `CreatureCardItem/CardContent` 下；卡片子类 `*Component.cs` 声明 `ui_UIViewCreatureCardItemLineUpMark` 字段由运行时 AutoLink 按名绑定，`SetData` 末尾调其 `SetData(creatureData)`）：按 `UserDataBean.GetLineupIndexes` 逐行显示所在阵容名（多阵容按 `ui_CreatureLineUpMarkItem` 模板克隆+池化），不在任何阵容则隐藏整个标记；当前使用方：魔物管理卡片、进阶卡片）。**阵容行卡片过多时 `UILineupManager.GetLineupItemWidth` 压缩间距把整行限制在 LineupContent 内，卡片尺寸不变**（布局规则详见 creature-card-system）。**卡片出现动画两种**（`UIViewCreatureCardItemAnim.cs`）：战斗发牌 `AnimForCardShow`（下方弹入）与阵容管理 `AnimForCardShowByFadeScale`（原地淡入 + 0.85→1.08→1 放大，经 `GetOrAddCanvasGroupForAnim` 运行时懒加 CanvasGroup、保持 blocksRaycasts=true）；`ResetCardAnimStateForReuse` 杀残留 tween 并把 alpha/scale 回满（不改坐标），入池/池复用/重播动画/拖拽开始前统一调用；战斗卡的 `RefreshCardPos` 在创建动画播放中（`IsPlayingCreateAnim`）**不写坐标**，否则会把弹入动画的起点覆盖成目标位（DOTween 位移起点在 tween 真正启动时才捕获，延迟期间被写会导致只剩缩放、没有上移）。**创建动画可挂起/续播（2026-10-27）**：`PauseAnimForCreate`/`ResumeAnimForCreate`（Pause/Play `animForCreate`）供 `UIFightMain.CloseUI`/`OpenUI` 调用——战斗主 UI 关闭时挂起未播完的发牌序列，避免其在 UI 隐藏后继续跑完并广播 `UIFightMain_CardCreateAnimEnd`（故事演出"首次进战斗"引导的触发点，跨场景迟到达会在基地误触发）。**战斗卡悬停层级（2026-10-20 修复）**：`OnPointerEnter` 置顶并放大到 1.6 倍；`OnPointerExit` 不能立即还原（复原期间卡片仍放大，提前降层会被右侧邻居卡遮住并抢走 uGUI 射线悬停，鼠标移回放大区域时本卡收不到 `OnPointerEnter`），也不能各卡各自 `SetSiblingIndex(originalSibling)`（多卡同时复原时绝对序号会互相打乱）。统一走 `RefreshAllCardLayerBySibling()` 整排按阵容序号升序 `SetAsLastSibling`、悬停卡最后追加：进入立即整排重排；离开时若 `IsPointerOverAnyCard(eventData)` 判定指针已不在任何卡上则立即重排，否则等复原动画 OnComplete 再重排；重排（`RefreshCardPos`）时悬停中的卡保持置顶（详见 creature-card-system）。**悬停避让与布局缓存（2026-11-03 修复）**：`IsPointerHovered` 只读属性 + `TriggerEventForSelectKeep()`（`OnPointerEnter` 与重排后共用的避让广播入口）对外暴露给 UIFightMain；其布局重排仅在卡片数量/`CardContent` 宽度变化时执行，避免魔晶到账/刷怪等周期性 RefreshUI 把悬停散开的卡片强行归位（详见 game-fight-system）。**卡面配色**：小卡 `SetLevel` 与详情卡 `SetLevelData` 通过 `LevelInfoCfg.GetLevelColor` 让名字和等级共用等级色；魔王隐藏等级时名字仍按当前等级着色，避免复用残留。**详情属性布局**：`UIViewCreatureCardDetails.SetAttributeText` 统一写入属性值，并在赋值后立即刷新文本父级 `TextBG` 布局，保证背景宽度跟随最新文本。
- **UIViewBasePortalItem** - 传送门项
- **UIViewBaseResearchItem** - 研究项
- **UIViewStoreItem** - 商店道具项（孕育扩展 `UIViewStoreItemPartialGashaponMatchine`：`ui_ContentShow`(PopupButtonCommonView+PopupEnum.Text) 悬浮弹窗列出可抽生物及各稀有度实际命中概率，稀有度文本按 `RarityInfo.ui_board_color` 主色着色；概率来自 `GashaponItemBean.GetRarityProbabilityList()`；生物列表跳过职业未解锁(`creatureInfo.unlock_id`)者，与 `UIGashaponMachine.StartGashaponMachine` 抽取过滤口径一致）
- **UIViewBuffShowItem** - Buff 展示项（名字栏 `ui_BuffName` 显示效果详情 `content_language` 并在最前拼接 `> ` 前缀、按稀有度 `buff_color` 着色；悬浮弹窗改为显示 BUFF 名字 `name_language`；详情按 `TextReplaceEnum` 替换占位：`{Percentage}`=roll后效果率、`{TriggerChance}`=实际触发概率(trigger_chance,0按必然显示100)、`{Time_S}`=trigger_time、`{Value}`=roll后trigger_value + 前置条件参数）
  - 双属性词条的 `{PercentageSecondary}` 使用实际第二属性倍率。死亡税的 `{ValueRange}` 取当前配置，由 `BuffInfoBean.AddEventValueTextReplacements` 填入。策反死者的召唤数量和震撼到场的击退距离以实例 `trigger_value` 填 `{Value}`。震撼到场的固定同路前方范围 `{ForwardRange}` 由游戏层 `BuffInfoBean.ApplyFixedEffectText` 填入。
  - 卡片详情的 `SetBuff()` 仅按 `dicRarityBuff` 的实例归属传入 `isRarityBuff`。`UIViewBuffShowItem.SetData()` 负责整条满值判定、随机数字标金和 TMP 原生扫光（白亮芯、金色拖尾、细金色 `Glow`）。种族自带和普通词条采用原样式。扫光材质与贴图按原材质和字面底色全局共用，最后一个使用过扫光的行销毁时释放。原材质及文字映射由行实例保存，在复用为普通词条时恢复。
  - `BuildDescriptionReplacements` 统一构建描述参数，调用方传入前置条件类型解析方法和数值标金标记。`CreateBuffDescriptionShineStyle` 创建扫光材质与贴图，由调用方管理生命周期。非 Play 的 `游戏/卡牌预览` 复用这两个方法，单独缓存预览资源，避免修改运行时缓存。
- **UIViewColorShow** - 颜色展示
- **UIViewAbyssalBlessingInfoContent** - 深渊祝福内容
- **UIViewBaseInfoContent** - 基础信息内容
- **UIViewPressCommon** - 通用按键提示（单键）：`SetData(KeyCode/string)` 设键名（`GetKeyDisplayName` 数字键去 Alpha/Keypad 前缀、功能键给短别名）、`HideForNoKey()` 标记无有效键恒隐藏；显隐统一受游戏设置「按键提示显示」(`GameConfigBean.pressKeyTipShow`) 门控（Awake 注册 `GameSetting_PressKeyTipShowChange`，`RefreshShow` 无有效键或开关关闭时隐藏）；`SetMaskCD(remainingCD,totalCD)` 控制子节点 `MaskCD`(Image，Filled/Radial360、黑 60% 遮罩、预制默认隐藏) 冷却中按 剩余/总时长 径向填充、结束隐藏（`isMaskCDShowing` 缓存避免每帧 SetActive）；`SetPopupTip(tipText)` 悬浮提示——懒挂载 `PopupButtonCommonView`（GetComponent 兜底 AddComponent，不改预制体），悬停按键弹 `PopupEnum.Text` 文本气泡说明该键用途，传空清数据不弹
- **UIViewPressControlForGameBase** - 场景操作按键提示组（`UIBaseMain`/`UIDoomCouncilMain`/`UIFightMain` 子视图，子项 W/A/S/D/E/Space/F1/F2 均为 UIViewPressCommon）：双模式 `ShowModeEnum`（默认 GameBase，战斗由 `UIFightMain.InitData` 调 `SetShowMode(GameFight)` 切换，Awake 默认按基地模式初始化）——**GameBase**（基地/终焉议会）：W/A/S/D 移动常驻；E 互动键仅 `ControlForGameBase.IsInteractionShowing` 为真时显示（Update 轮询、变更才切换）；Space 突进键按研究 `UnlockEnum.SpaceDash` 解锁显隐（注册 `User_AddUnlock` 实时刷新），冷却中经 `SetMaskCD` 展示 CD 遮罩（剩余读 `ControlForGameBase.DashCdRemain`，总时长实时读 `UserUnlockBean.GetUnlockSpaceDashCD()`）；F1/F2 恒隐藏。**GameFight**（战斗）：W/A/S/D 常驻（移动镜头），E 恒隐藏不轮询、无突进 CD；F1=2倍速/F2=加快进攻节奏/Space=0倍速默认隐藏，显隐由 `UIFightMain` 三个 Refresh 方法按世界+难度研究门控推送到 `SetSpeed2KeyShow/SetQuickKeyShow/SetSpeed0KeyShow`（与进度条按钮同门控）。每键悬浮提示文案随模式切换（文本 id 常量 TEXT_ID_*：基地 WASD=移动/E=互动/Space=突进；战斗 WASD=移动镜头/F1=2倍速/F2=加快进攻节奏/Space=0倍速，UIText 2000026~2000032）；整体显隐随各子项受「按键提示显示」设置门控

## 约束

- 框架层组件放在 FrameWork/Scripts/Component/UI/
- 游戏层组件放在 Scripts/Component/UI/Common/
- 通用组件继承 BaseUIComponent，使用 `UIView` 前缀命名
- 组件功能保持单一职责，可复用
