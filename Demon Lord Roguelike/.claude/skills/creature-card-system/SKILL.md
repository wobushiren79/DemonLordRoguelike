---
name: creature-card-system
description: Demon Lord Roguelike 游戏的生物卡片(CreatureCard)系统开发指南。使用此SKILL当需要创建或修改生物卡片UI、卡片交互、卡片状态、卡片列表展示、卡片详情弹窗等，包括战斗卡片/阵容卡片/管理卡片/献祭卡片/进阶卡片等类型。
watched_files:
  - Assets/Scripts/Component/UI/Common/CreatureCard/
  - Assets/Scripts/Component/UI/Popup/UIPopupCreatureCardDetails.cs
  - Assets/Scripts/Bean/Game/CreatureCardItemBean.cs
  - Assets/Scripts/Enums/GameStateEnum.cs
  - Assets/Scripts/Common/EventsInfo.cs
  - Assets/Scripts/Bean/Game/CreatureBean.cs
  - Assets/Scripts/Utils/CreatureUtil.cs
  - Assets/Scripts/Utils/GameUIUtil.cs
  - Assets/Scripts/Game/Logic/GameFightLogic.cs
  - Assets/Scripts/Component/UI/Game/LineupManager/UILineupManager.cs
  - Assets/Scripts/Component/UI/Game/CreatureManager/UICreatureManager.cs
  - Assets/Scripts/Component/UI/Game/CreatureSacrifice/UICreatureSacrifice.cs
  - Assets/Scripts/Component/UI/Game/FightMain/UIFightMain.cs
  - Assets/Scripts/Component/UI/Game/FightMain/AndroidFightHand.cs
---

# 生物卡片系统开发指南

## 核心概念

### 生物卡片数据结构

```
CreatureCardItemBean     - 生物卡片运行时数据（包含生物数据、用途、状态、位置等）
CreatureBean             - 生物数据（包含属性、等级、稀有度、装备等）
```

### 卡片用途体系 (CardUseStateEnum)

卡片用途决定卡片在哪个场景使用以及交互行为：

| 枚举值 | 说明 |
|--------|------|
| `Show` | 展示（带详情气泡） |
| `ShowNoPopup` | 展示但不弹详情 |
| `Fight` | 战斗场景 |
| `Lineup` | 阵容行（阵容管理界面上方横排，拖拽换位） |
| `LineupBackpack` | 阵容背包（阵容管理界面的生物列表，不可拖拽） |
| `CreatureManager` | 魔物管理 |
| `CreatureSacrifice` | 魔物献祭 |
| `CreatureAscendTarget` | 魔物进阶-目标 |
| `CreatureAscendMaterial` | 魔物进阶-材料 |
| `SelectCreature` | 生物选择 |

### 卡片状态体系 (CardStateEnum)

卡片状态控制UI显示效果（遮罩、选中框、CD等）：

```
战斗状态
├── FightIdle = 101      // 待机（可点击选择）
├── FightSelect = 102    // 选中（显示选中框）
├── Fighting = 103       // 上场战斗中（显示遮罩）
└── FightRest = 104      // 休息CD中（显示遮罩+倒计时）

阵容状态
├── LineupNoSelect = 201 // 未选中
└── LineupSelect = 202   // 选中（显示遮罩）

管理状态
├── CreatureManagerNoSelect = 301
└── CreatureManagerSelect = 302（显示选中框）

献祭状态
├── CreatureSacrificeNoSelect = 401
└── CreatureSacrificeSelect = 402（显示选中框）

进阶状态
├── CreatureAscendNoSelect = 501
└── CreatureAscendSelect = 502（显示选中框）

选择状态
├── SelectCreatureNoSelect = 601
└── SelectCreatureSelect（显示选中框）
```

### 卡片类型继承体系

```
UIViewCreatureCardItem (基类)
├── UIViewCreatureCardItemForFight          // 战斗卡片（点选、快捷键、CD、场上描边）
├── UIViewCreatureCardItemForLineup         // 阵容行卡片（支持拖拽换位：IBeginDrag/IDrag/IEndDrag，仅用于阵容行，勿作列表cell）
├── UIViewCreatureCardItemForLineupList     // 阵容管理列表卡片（无拖拽接口，接管 LineupSelect/LineupNoSelect 遮罩；阵容管理生物列表的 tempCell）
├── UIViewCreatureCardItemForCreatureManager // 魔物管理卡片（含阵容标记）
├── UIViewCreatureCardItemForCreatureSacrifice // 献祭卡片
├── UIViewCreatureCardItemForCreatureAscend // 进阶卡片（含阵容标记）
└── UIViewCreatureCardItemForSelectCreature // 选择卡片

UIViewCreatureCardList       // 卡片列表（滚动网格）
UIViewCreatureCardDetails    // 卡片详情面板
UIPopupCreatureCardDetails   // 卡片详情弹窗
```

> **卡片出现动画两种形态（`UIViewCreatureCardItemAnim.cs` partial，序列均 `SetTarget(rectTransform)` 可被整体 DOKill）**：
> - **`AnimForCardShow`（战斗发牌）** 从目标下方 200 个 UI 单位错开弹入，缩放 1→1.15→1，起落各播 `sound_card_7` 和 `sound_card_1`。`AnimForCreateShow` 的序列由 `IsPlayingCreateAnim` 跟踪，包括错开延迟与暂停阶段。发牌中布局可以更新 `cardData.originalCardPos`，但不能覆盖位移起点或杀掉序列。完成时吸附到最新目标，`UIFightMain.ShowCardCreateAnim` 只在末张完成时广播 `UIFightMain_CardCreateAnimEnd`（空列表立即广播），供首次战斗引导使用。`CloseUI` 暂停、`OpenUI` 续播。销毁旧卡时 `OnDestroy` 取消未完成的发牌，避免跨场景触发引导。
> - **`AnimForCardShowByFadeScale`（阵容管理初始化/切换阵容专用，2026-10-20 新增）**：**原地**吸附目标位后 `startScale(0.85)` → `overshootScale(1.08)` → `1`（60%/40% 时长），同时经懒加 CanvasGroup 透明度 0→1 淡入；**完全没有位移**（旧走 `AnimForCardShow` 的 -200px 下方起点会正好压在阵容管理下方的背包列表上，且延迟期间停在那里等待，观感差）。音效时机与 `AnimForCardShow` 完全一致；`maxDelay` 参数给错开延迟封顶（传 `timeForLineupCardStaggerMax`，卡多时不会拖到最后）。
> - **共享设施**：`GetOrAddCanvasGroupForAnim()` 运行时懒加 CanvasGroup（保持默认 `blocksRaycasts=true`，不影响卡片点击）；`ResetCardAnimStateForReuse()` 杀 transform 与 CanvasGroup 上的残留 tween 并把 alpha/scale 回满（**不改坐标**，可在设置起始位置前调用）——入池、池复用、重新播动画、拖拽开始（`UIViewCreatureCardItemForLineup.OnBeginDrag`）前都必须调用，防止半透明/半缩放残留。**该机制已 `SetTarget`，快速切换阵容页签不会遗留旧动画/音效（2026-08 修复：无 SetTarget 的 Sequence 杀不掉导致切页签动画错乱、音效残留）。**

> **阵容行卡片 vs 阵容管理列表卡片（务必区分）**：阵容管理界面有两处卡片——上方**阵容行**用 `UIViewCreatureCardItemForLineup`（实现 `IBeginDrag/IDrag/IEndDrag`，横向拖拽换位，`UILineupManager.modelLineupItem`）；下方**生物列表**用 `UIViewCreatureCardItemForLineupList`（无拖拽接口，负责 `LineupSelect` 遮罩，`UILineupManager` 内列表的 `tempCell`）。**ScrollGrid 列表的 cell 绝不能带拖拽接口**：uGUI 拖拽事件只派发给射线命中链上第一个 `IDragHandler` 且不再向上冒泡，cell 若实现拖拽接口会截获事件，父级 ScrollRect 收不到 → 列表无法拖拽滚动（阵容管理列表曾因此坏过，2026-08 拆分修复）。

### 单排折叠手牌

战斗底栏 `UIFightMain` 和阵容上排 `UILineupManager` 各自持有一个 `CreatureCardHand`。两排独立保存展开范围，背包网格与其他卡片不绑定手牌。

- **展开张数**由 `Measure` 根据容器实际宽度、模板尺寸和总张数确定。先预留两端边距及每张折叠牌的窄边，再计算可完整展示的张数。初始化从首张展开，离开牌列保留当前范围。
- `Reveal` 让折叠牌**从命中侧向内展开**。命中右侧窄边时，目标成为展开区末张（`first = slot - visible + 1`）。命中左侧窄边时，目标成为首张（`first = slot`）。浏览已展开的牌时范围不动。战斗快捷键和阵容拖拽沿用同一规则。
- `Arrange` 负责**弧线布局和层级**。它沿浅抛物线定位，按切线倾斜，并补偿战斗牌底部轴心的偏移。`cardData.originalSibling` 记录从零开始的逻辑序号，`originalCardPos` 记录目标锚点坐标。展开牌在窄边上方，悬停牌或拖拽牌置顶。层级变化不影响快捷键、命中或存档顺序。卡面悬停交给内层 `UIHoverCardView`。存在折叠牌时，`BindHand` 将 `hoverScale` 设为 1，保留上抬，避免盖住相邻窄边。全部展开后恢复原缩放。
- **贴边过渡**使用 `SlideDuration`（0.15 秒）。`AnimateWidth` 与位移、旋转共用 `OutCubic` 缓动。展开时卡面从当前宽度横向恢复，折叠时先停绘 Spine，再收窄底板。未换槽的牌继续已有补间。
- **折叠牌停用 Spine**。对初始位于折叠区的牌，先调用 `SetHandFolded(true)` 再绑定数据。阵容复用已经折叠的牌时先覆盖旧数据，之后由 `Arrange` 决定是否展开。`SetCardIcon` 在折叠期间只记录最新生物，首次展开时补绘。`SetHandFolded(true)` 停用 `ui_IconContent` 整层，包括 Spine 和子网格，同时隐藏文字和职业图标。`Arrange` 只缩窄九宫格底板 `ui_CardBgBorad`，保留根节点与 `BtnSelect`。再次展开未换数据的牌可复用已有形象。战斗卡仍接收状态变化，折叠期间跳过倒计时绘制，展开按当前进度恢复遮罩、按键提示和馈赠。
- **射线按逻辑槽位命中**。`BindHand` 只让 `BtnSelect` 的目标图形接收射线，避免费用、按键和馈赠图标拦截点击。扩展原按钮的射线初筛范围后，`UIViewCreatureCardItem.IsRaycastLocationValid` 通过 `CreatureCardHand.IsHit` 按手牌坐标筛选唯一目标。`Aim` 沿弧线法线投影两次修正横坐标，再用 `GetSlotAt` 分别解析左右窄边和展开区。快捷键跨区选牌时 `RevealSelection` 清除旧悬停，待指针移动后再恢复命中。点击与详情气泡仍走原按钮。
- **扫牌与拖拽共用横向移动容错**。`WithinTolerance` 以最近一次实际换牌时的 `aimX` 为基准，用 `abs(content.lossyScale.x)` 将局部横向位移换算成屏幕像素。`MoveTolerancePixels` 默认为 3，存在窄边时取 `clamp(floor(牌边像素宽 × 0.9), 1, 3)`。即使超过阈值，指针投影仍需越过当前牌槽边界的小段缓冲才换牌。缓冲取容错距离的 42% 和窄边宽度的 20% 中较小者，全部展开时以整牌宽度代替窄边宽度。整个判定只看位移，无时间限制。

#### 战斗手牌触控

- 仅 `AndroidHud.Active`（安卓或手动开启的编辑器触控预览）让战斗底栏启用 `CreatureCardHand` 的 `touchLayout`。安全区两侧各留 85dp，整牌宽 52dp。触控布局限制大量折叠边的总宽，仍由同一个 `Measure`、`Arrange` 和 `SetHandFolded` 处理增殖、弧线、懒加载与发牌。阵容管理和普通桌面版继续使用原布局与按钮射线。
- `AndroidFightHand` 在原手牌容器上禁用鼠标射线，按下和抬手时用 `TouchSlot` 投影到逻辑槽位。轻点窄边翻一页，横滑按整牌宽度移动展开窗口。点按待命牌走原选择事件，再点同牌取消，点在场牌按 UUID 定位，点休整牌提示实际剩余秒数。发牌中的卡不能选。长按 0.36 秒显示原 `UIViewCreatureCardDetails`，松手或触控中断就收起，长按和横滑均不补发点击。
- 左侧阵容按钮在折叠时显示展开范围和总张数。总览按原卡顺序分页，可筛选全部、待命（含待放置）、战斗中、休整。打开期间不切换游戏速度，按住格位时暂缓筛选重排，抬手复核卡片与状态。总览只复用文字格与职业图标，读取原卡的 `CreateMP` 和 `RemainingRestTime`。增殖仍走 `UIFightMain.AddCreatureCard` 与 `SyncCreatureCardList`。
- 魔力不足时费用变灰，总览费用前加 `!`，选中后手牌上方保留名称和费用，并按魔力变化更新 50006 提示。总览的当前筛选和选中格以灰底白字突出。无限魔力模式的触控卡面和总览显示零消耗，实际放置校验与扣费继续由 `GameFightLogic` 负责。

#### 阵容拖拽与重排

`listShowCardLineup` 按数据槽位排序。`OnBeginDrag` 仅响应左键，取消本次点击、收起气泡并复位残余动画。用 `originalCardPos.x` 与按下位置计算抓取偏移，限制在左右各半张牌宽内，保证贴边动画中也可立即起拖。`BeginDrag` 记住源槽，`Drag` 按指针落点预览插入位置，经过窄边时展开目标区域。`GetPreviewSlot` 只预览源槽和目标槽之间的卡片移位，拖拽中不写入阵容。`OnEndDrag` 补取松手帧位置，管理器读取 `EndDrag` 返回的预览槽位。只有槽位改变时才调用 `MoveLineupCreature` 并保存，随后按槽位重排。不能从动画中的卡片坐标或渲染层级推算落点。

`AnimForAllLineupCardPosReset` 在 `SortShowCardLineupByPos` 后调用 `Arrange(positionCards: false)`，由既有动画控制位移。初始化和切换页签整组只播一次 `AnimForCardShowByFadeScale`。增删和换位只为实际位移的牌创建补间（阈值 0.1）。移动 0.2 秒，缩放脉冲 1→1.06→1 与移动同时完成。按离操作点的槽位距离每格延迟 0.04 秒，最多 0.5 秒。上阵先展开新卡所在范围，新卡零延迟飞入 0.3 秒。下阵在移除数据前记住原槽，拖拽以预览落点为操作点。没有位移时立即回调。

### 其他卡面显示规则

> **献祭卡片(`CreatureSacrifice*` 状态 / `UIViewCreatureCardItemForCreatureSacrifice`)的业务流程见 [`sacrifice-system`](../sacrifice-system/SKILL.md) Skill**：祭品选择、成功率公式、献祭升级、保底等机制都在那里；本 Skill 只负责献祭卡片的 UI 表现与状态。

> **献祭升级提示特效 `ui_SacrificeEffect`**（`UIViewCreatureCardItemComponent` 的 `Image` 字段，prefab `UIViewCreatureCardItem` 上挂，材质 `Mat_UIViewCreatureCardItem_Sacrifice.mat`）：`SetData` 内部调用 `SetSacrificeEffect(creatureData, cardUseState)` 控制显隐——**仅当 `cardUseState == CreatureManager` 且 已解锁祭坛(`UnlockEnum.Altar`) 且 `creatureData.CanUpLevel()`** 时显示，其它使用状态恒隐藏。此高亮亮起 ⇔ `UICreatureManager` 升级按钮"显示且未置灰"（按钮解锁祭坛且未满级才显示、`CanUpLevel()` 决定其置灰与否；满级时按钮隐藏、卡片高亮也因 `CanUpLevel()` 为 false 而隐藏），用于在魔物管理列表里高亮"可献祭升级"的生物。

> **阵容标记通用控件 `UIViewCreatureCardItemLineUpMark`**（2026-10 由魔物管理卡片专属逻辑抽出；独立 prefab `Assets/Resources/UI/Common/UIViewCreatureCardItemLineUpMark.prefab`：根节点默认 inactive，Image 黑底 0.8 + VerticalLayoutGroup + ContentSizeFitter 纵向自适应，子节点 `ui_CreatureLineUpMarkItem` 为 TMP 模板）：**接入方式**——以嵌套 prefab 实例挂到卡片 prefab 的 `CreatureCardItem/CardContent` 下（锚点居中、pivot(0.5,0)、anchoredPosition(12,-39)），卡片子类的 `*Component.cs` 声明 `ui_UIViewCreatureCardItemLineUpMark` 字段（**运行时 `AutoLinkUI` 按名字绑定，无需 prefab 序列化**），`SetData` override 末尾调 `ui_UIViewCreatureCardItemLineUpMark.SetData(creatureData)` 即可。**逻辑**——经 `UserDataBean.GetLineupIndexes(creatureUUId)`（返回生物所在的**全部**阵容序号列表，升序；区别于只取首个的 `GetLinupIndex`）逐行展示各阵容显示名（`GetLineupShowName`：自定义名优先，否则默认「阵容 {序号}」，一个生物可同时属于多套阵容）；**不在任何阵容（或传 null）时隐藏整个 Mark**。Item 数量用 `queuePoolMarkItem`/`listShowMarkItem` 池化增删（模板 Item 在 Awake 隐藏仅作实例化模型，池随控件实例被 ScrollGrid 复用而保留）；Mark 及其子元素在 Awake 统一 `raycastTarget = false`（与卡片其它遮罩元素一致，纯展示不挡卡片点击）。**当前使用方**：魔物管理卡片、进阶卡片。魔王从不入阵容，自然隐藏，无需特判。

> **卡面名字与等级同色**：小卡 `SetLevel` 与详情卡 `SetLevelData` 统一通过 `LevelInfoCfg.GetLevelColor(level)` 同时设置 `ui_Name` 和 `ui_LevelText`；详情卡 `ui_ClassName`（详情职业名）同用该等级色；魔王隐藏等级但名字仍按当前等级着色（0 级为白色），避免卡片复用时残留旧颜色。编辑模式卡牌预览与运行时卡片编辑器均同步此规则，自定义等级色也会覆盖名字。

## 创建/使用生物卡片

### 1. 基础卡片使用

```csharp
// 获取卡片组件并设置数据
UIViewCreatureCardItem cardItem = GetComponent<UIViewCreatureCardItem>();
cardItem.SetData(creatureData, CardUseStateEnum.Show);
// SetData 内部会自动填充卡片上的 MPText（SetCreateMP）：显示召唤该生物需要消耗的魔力 creatureData.GetAttributeInt(CreatureAttributeTypeEnum.CMP)
//（= 基础CMP×(1+等级/稀有度增加倍率) 再经自身/稀有度BUFF修正，如扭蛋 CMP 减益；卡片详情 UIViewCreatureCardDetails.SetMP 同此），
// 战斗中放置卡片时从魔王当前魔力(MPCurrent)中扣除，不足则 Toast"魔力不足"
```

> **卡片详情属性显示配置化 + 回复型显示**（`UIViewCreatureCardDetails.SetAttribute`）：按 `creatureInfo.GetShowAttributeList()`（`show_attribute` 列，逗号分隔枚举值，空=默认 `1,3,4,6`，见 creature-system）开关槽位——HP→Life/DR→Def/ATK→Atk/ASPD→Speed/MSPD→Speed/MP→MP/MPF→MPR 槽，未配置的属性隐藏（如烂泥/毒液史莱姆 3003/3004 配 `4` 只显示攻击力）；Speed 槽 ASPD/MSPD 共用（同时配置优先攻速），MPR(魔力回复%) 无槽位忽略；8 槽每次全部显式 SetActive 防池化残留，AttributeList 容器 GridLayoutGroup+ContentSizeFitter 自动收紧。其上回复型生物（攻击方式 class_name 为 `AttackModeRegain` 系，见 attack-mode-system）配置含 ATK 时不显攻击力条目 `ui_ViewCreatureCardItemAttribute_Atk`，按回复子类二选一改显：加血型（`creatureInfo.IsRegainHPAttackMode()`，`AttackModeRegainHP` 系，攻击模式 id=500001）显示治疗量条目 `ui_ViewCreatureCardItemAttribute_AddLife`，加护甲型（`IsRegainDRAttackMode()`，`AttackModeRegainDR` 系，id=500002）显示回甲量条目 `ui_ViewCreatureCardItemAttribute_AddDef`（值均 = 当前ATK×攻击模式 `GetDamageAddRate()`，与战斗实际恢复量口径一致）。魔王同样走配置（其物种行 id 1-7 配 `4,5,2,11` = ATK/MSPD/MP/MPF），无特判分支。所有属性值统一经 `SetAttributeText` 写入，赋值后立即 `UGUIUtil.RefreshUISize(text.transform.parent)` 强制重建文本父级 `TextBG` 布局，避免背景宽度停留在旧值。

#### 魔眼卡背和通用翻牌

`CardBackGraphic.Create(parent)` 创建铺满父级 `RectTransform` 的静态卡背，返回 `CardBackGraphic`。边框和双菱形按 146×220 设计尺寸绘制，中央魔眼通过 `IconHandler.SetUIIcon` 复用 UI 图集的 `ui_demon_eye`。编辑模式直接读取同一图标，方便单独预览。卡背忽略布局，不响应射线。单独创建时由调用方管理显隐和销毁。

`CardFlipAnimation.Play(cardItem.rectTransform, delay, onReveal)` 在 `SetData` 后调用。传入卡片根节点，保留外层卡槽和按钮的布局。延迟期间隐藏正面，卡背淡入上提，0.17 秒侧立换面，`RevealTime`（0.26 秒）触发一次 `onReveal`，`Duration`（0.38 秒）落位。时间均从延迟结束起算。连续翻牌由调用方安排各卡延迟和揭面音效。

保留返回的独立 `Sequence`，切页或回收前可调用 `Kill()` 或 `cardItem.rectTransform.DOKill()`。正常完成、中断、禁用时自动回收临时卡背并恢复正面，保留组件的 `OnKill` 回调。外部需要整批锁定输入时由界面统一调用 `UIHandler.ShowScreenLock/HideScreenLock`。

### 2. 战斗卡片使用

有水面高度的棋盘在可见水面拾取 X/Z 格。拖卡和落点预览使用生物地面高度，删除标记按水面高度显示。

撤下魔物后，`GameFightLogic.SelectCreatureDestoryHandle` 会按需刷新仍在场魔物的独行者属性。重生完成时原卡保持 Fighting。

```csharp
// 单卡绑定示例，index 为从零开始的阵容序号。整排由 UIFightMain 创建并调用 Arrange。
UIViewCreatureCardItemForFight fightCard = GetComponent<UIViewCreatureCardItemForFight>();
fightCard.SetHandFolded(cardHand.IsFolded(index));
fightCard.SetData(creatureData, CardUseStateEnum.Fight, index);

// 设置卡片状态
fightCard.SetCardState(CardStateEnum.FightSelect);   // 选中
fightCard.SetCardState(CardStateEnum.Fighting);      // 上场
fightCard.SetCardState(CardStateEnum.FightRest);     // 休息
```

### 3. 卡片列表使用

```csharp
// 设置列表数据
UIViewCreatureCardList cardList = GetComponent<UIViewCreatureCardList>();
List<CreatureBean> listCreature = GameDataHandler.Instance.manager.GetUserData().listCreature;
cardList.SetData(listCreature, CardUseStateEnum.CreatureManager, OnCellChange);

// 列表单元格变化回调
public void OnCellChange(int index, UIViewCreatureCardItem itemView, CreatureBean itemData)
{
    // 自定义处理，如设置选中状态
    if (selectCreatureId == itemData.creatureUUId)
    {
        itemView.SetCardState(CardStateEnum.CreatureManagerSelect);
    }
}

// 刷新指定卡片
cardList.RefreshCardByIndex(0);
cardList.RefreshCardByCreatureUUId("uuid_xxx");
cardList.RefreshAllCard();
```

### 4. 卡片详情面板

```csharp
// 设置详情数据
UIViewCreatureCardDetails details = GetComponent<UIViewCreatureCardDetails>();
details.SetData(creatureData);

// 设置详情面板方向（左/右弹出）
details.SetDetailsDirection(Direction2DEnum.Left);
details.SetDetailsDirection(Direction2DEnum.Right);

// 是否展示装备（默认true）
details.isShowEquipItem = false;
details.RefreshCard();
```

> **详情面板属性取值口径**：`UIViewCreatureCardDetails.SetData` 调 `SetAttribute()` 按 `show_attribute` 配置开关槽位（普通生物默认 HP/DR/ATK/ASPD，史莱姆 3003/3004 仅 ATK，回复型 ATK 槽换显 AddLife/AddDef，魔王物种行配 `4,5,2,11` 显示 ATK/MSPD/MP/MPF——**MSPD 与 ASPD 共用 Speed 槽位**，预制体中命名 MPR 的项实际显示魔力回复 MPF）。取值统一调 **`creatureData.GetAttribute(类型, includeAbyssalBlessing: true)`**——必须传第二参数 `true`，否则只算「基础值→加点→装备→自身/稀有度BUFF」，**漏算深渊馈赠全局池**（如「随机一只攻击力翻倍」单体定向馈赠生效后，详情面板攻击力不翻倍，与场上实际值不符）。`CreatureBean.GetAttribute(true)` 内部经 `GetAbyssalBlessingChangeAttribute` 叠加，且该方法用 `AbyssalBlessingUtil.IsAbyssalBlessingTargetCreature(buff, this, FightDefense)` 做「生物类型 + 单体定向 UUID + 仅属性/攻速BUFF」三连过滤，故只对被锁定的那只魔物翻倍、不会误加到所有卡。非战斗场景（基地/阵容/献祭等）馈赠池为空，传 `true` 无副作用。详见 abyssal-blessing-system「单体定向馈赠」。

> **详情面板「生物详情说明」区块（`ui_RenmarkText`/`ui_RenmarkTextContent`，2026-08 新增）**：`SetData` 在 `SetMP()` 之后调 `SetRenmark()`——文本取 `creatureInfo.details_language`（生物表 `details[language_1]` 列，textId=生物自身id，取语言表 `content_1` 语种列；仅 id 1001~7004 的 30 个可招募生物已配 12 语种攻击方式描述）。`details=0` 或当前语种文本为空时整个 `ui_RenmarkText` 容器 `SetActive(false)` 隐藏，由末位 `RefreshUILayout()` 统一重算面板高度；魔王等未配置生物自然隐藏，无需特判。

**满值 BUFF 描述**：`UIViewCreatureCardDetails.SetBuff()` 用 `dicRarityBuff.ContainsValue` 确认显示实例是否为稀有度词条并将 `isRarityBuff` 传给 `UIViewBuffShowItem.SetData()`。行组件为整条满值的稀有度词条应用扫光，并给对应的 `{Value}` 或 `{Percentage}` 随机数字加 `#FFD36C`。魔物自带种族 BUFF、固定数值词条和未满值词条用原样式。复用同一行时会恢复其原字体材质及横向映射。

**扫光材质**：`UIViewBuffShowItem` 使用 TMP 原生 `Face Texture` 和细金色 `Glow`，横向用 `TextureMappingOptions.Line`。负 `_FaceUVSpeedX` 让白亮芯从左向右约 0.6 秒扫过，带约 38% 行宽的金色拖尾，1.8 秒循环并随游戏时间缩放。`RGBAHalf` 贴图按实际字面底色补偿原生乘色。同源字体材质及底色共用全局运行时材质和贴图，最后一个使用过扫光的行销毁时释放。

`Assets/Resources/Materials/TMPBuffDescriptionGlow.mat` 是打包保留材质，固定包含原字体材质的 `UNDERLAY_ON` 与扫光的 `GLOW_ON` 组合。运行时仍从当前行的原字体材质创建副本，以沿用其字体图集和原始属性。

战斗测试的防守卡片通过同一个 `CreatureBean` 实例展示和放置，详情中的自带 BUFF 与召唤消耗一并读取该卡片的 `testSelfBuffs`，空列表时沿用职业配置。

**编辑模式验收**：从 `游戏/卡牌预览` 打开 [CreatureCardPreviewWindow](../editor-extension-system/SKILL.md#卡牌预览-creaturecardpreviewwindow)。窗口加载大小卡预制副本，手动装配显示数据与 Spine，不调用完整运行时 `SetData`。可切换生物、NPC、等级、稀有度并逐行设置词条。自动模式沿用稀有度与整条满值规则，强制开关仅供查看视觉效果。隐藏或清空词条后会恢复原字体材质和映射。战斗最终属性仍通过 Play 测试核对。

### 5. 创建新的卡片子类

继承 `UIViewCreatureCardItem` 并重写 `RefreshCardState`：

```csharp
// Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForXXX.cs
public partial class UIViewCreatureCardItemForXXX : UIViewCreatureCardItem
{
    public override void RefreshCardState(CardStateEnum cardState)
    {
        base.RefreshCardState(cardState);
        switch (cardState)
        {
            case CardStateEnum.XXXNoSelect:
                // 未选中状态UI
                break;
            case CardStateEnum.XXXSelect:
                // 选中状态UI（通常显示选中框）
                ui_SelectBg.gameObject.SetActive(true);
                break;
        }
    }
}
```

## 卡片事件系统

### 卡片相关事件

```csharp
// 战斗卡与阵容行卡均派发进入、离开事件。基类 OnPointerEnter 统一播放 sound_card_7。
EventsInfo.UIViewCreatureCardItem_OnPointerEnter
    // 参数: UIViewCreatureCardItem targetView

// 鼠标离开卡片
EventsInfo.UIViewCreatureCardItem_OnPointerExit
    // 参数: UIViewCreatureCardItem targetView

// 点击选择卡片
EventsInfo.UIViewCreatureCardItem_OnClickSelect
    // 参数: UIViewCreatureCardItem targetView
```

> **战斗与阵容悬停** 由各界面的进入和离开事件转交 [单排折叠手牌](#单排折叠手牌)。按槽位切换展开范围，取消旧的逐卡避让广播。

> **场上魔物描边高亮**：`UIViewCreatureCardItemForFight.OnPointerEnter`(override 基类，首行调 base 播悬停音效 `sound_card_7`) 末尾调 `ShowFieldCreatureOutline()` —— 若本卡对应魔物已上场(`fightData.GetCreatureById(uuid, FightDefense) != null`)，调 `CreatureHandler.ShowCreatureOutlinePreview(entity)` 给场上魔物套一圈亮蓝描边；`OnPointerExit` 调 `CreatureHandler.HideCreatureOutlinePreview()` 收起。描边实现见 creature-system / game-creature(共享单例预览预制 `FightCreature_OutlinePreview` + OutlineOnly 材质；平面 Spine 精灵固定法线导致 Rim 边缘光不可见，故改用描边)。

> **战斗卡片深渊馈赠展示** 折叠时隐藏容器并跳过图标刷新，展开时重新收集。`UIViewCreatureCardItemForFight` 上的 `ui_AbyssalBlessingContent`(GridLayout 容器) + `ui_AbyssalBlessingItem`(Image 模板，prefab 中默认隐藏) 用来展示「**实际作用在本魔物身上**」的深渊馈赠图标。`RefreshAbyssalBlessing()`(在 `SetData` 末尾及监听 `EventsInfo.Buff_AbyssalBlessingChange` 时调用) → 调 **`AbyssalBlessingUtil.CollectAbyssalBlessingEntityBean(creatureData, FightDefense, listAbyssalBlessingForCreature)`**(在 `Assets/Scripts/Utils/AbyssalBlessingUtil.cs`，收集逻辑已从 UI 层下沉至此)：遍历 `dicAbyssalBlessingBuffsActivie`，内部用 `IsAbyssalBlessingTargetCreature` 判定每个馈赠的任一 BUFF 是否真作用于本魔物——口径与属性管线(`FightCreatureBean.CollectFromBuffList`)/攻速管线一致：含**全体防守加成**（每张防守卡都显示一份）与**定向到本魔物**的馈赠（单体定向类，按锁定 UUID 精确匹配）；排除作用敌方/防守核心/掉落(钱多多)/奖励(奖励多多·再来一瓶)/复制(增殖)等不改本魔物数值的馈赠（⚠️ 现役 4 族馈赠均不改生物数值，当前卡面不会出现馈赠图标；历史会显示的例：强身健体/大力出奇迹等，2026-07 已删）。按收集个数用 `GetOrCreateAbyssalBlessingItem` 缓存池(`listAbyssalBlessingItem`)复用/克隆模板，`IconHandler.SetAbyssalBlessingIcon` 设图标，无馈赠时隐藏整个容器。卡片上魔物固定为 `FightDefense`。⚠️ **复制魔物(增殖)产生的克隆体是新 UUID，只会显示「全体防守馈赠」(靠 trigger_creature_type 自动生效)，不显示/不继承针对原魔物的单体定向馈赠**。深渊馈赠机制见 abyssal-blessing-system / game-abyssal-blessing。

> **动态属性馈赠天然被展示判定通过**：动态率馈赠 BUFF 继承 `BuffEntityAttribute`（即 `IAttributeModifierSource`），故 `IsAbyssalBlessingTargetCreature` 三连（属性BUFF + 生物类型 + 单体定向 UUID）自然放行，**无需改判定逻辑**。展示范围随作用范围：随魔物数缩放类（`trigger_creature_type=1` 作用全体防守，曾用于都是兄弟）与其它全体防守馈赠一样每张防守卡显示一份；随击杀数缩放类（兼实现 `IBuffSingleTarget`，曾用于杀红了眼）仅在选取时随机锁定的那只防守魔物卡上显示一份图标（按锁定 UUID 精确匹配）。卡片详情面板 `GetAttribute(true)` 同理天然叠加其动态率。（⚠️ 现役无动态率馈赠配置，机制留存。）

### 战斗卡片事件

```csharp
// 选中卡片
EventsInfo.GameFightLogic_SelectCard
    // 参数: UIViewCreatureCardItem targetView

// 取消选中卡片
EventsInfo.GameFightLogic_UnSelectCard
    // 参数: UIViewCreatureCardItem targetView

// 放置卡片（生物上场）
EventsInfo.GameFightLogic_PutCard
    // 参数: UIViewCreatureCardItem targetView

// 生物状态变化
EventsInfo.GameFightLogic_CreatureChangeState
    // 参数: string creatureUUID, CreatureStateEnum creatureState
```

### 事件监听示例

```csharp
// 在UI中注册卡片点击事件
this.RegisterEvent<UIViewCreatureCardItem>(
    EventsInfo.UIViewCreatureCardItem_OnClickSelect, 
    EventForCardClickSelect
);

public void EventForCardClickSelect(UIViewCreatureCardItem selectItemView)
{
    // 处理卡片点击逻辑
    CreatureBean creatureData = selectItemView.cardData.creatureData;
}
```

## 常用代码模板

### 设置生物图标

```csharp
// 简单图标（卡片内使用，定格待机动画第一帧——直接停 setup pose 会把动画内才隐藏的部件显示出来）
GameUIUtil.SetCreatureUIForSimple(ui_Icon, creatureData);

// 详情图标（带场景背景，循环播放待机动画）
GameUIUtil.SetCreatureUIForDetails(ui_Icon, ui_CardScene, creatureData);

// 自定义大小
GameUIUtil.SetCreatureUIForSimple(ui_Icon, creatureData, scale: 2);
```

> **图标形象来源（幻化/Portrait 优先级）**：两个接口底层都走 `CreatureHandler.SetCreatureData` 中枢——生物处于幻化状态（`CreatureBean.transformItemId≠0`，幻化药写入/幻原药清除，机制见 creature-system）时自动整骨替换为幻化资源并跳过原皮肤，卡片小图标/详情图标**无需任何特判**即显示幻化形象；详情图标（isUIShow=true）在幻化道具配了 avator 段（ui_show_spine 高清图）时自动改用高清资源，尺寸段（other_data 第3段 `scale;x,y`）替代原生物 `ui_data_b`；小图标在幻化道具配了 chess 小卡尺寸段（other_data 第4段 `scale;x,y`）时替代原生物 `ui_data_s`（`SetCreatureUIForSimple` 内部分支，scale 参数照常叠乘）。`SetCreatureUIForDetails` 的 Portrait 装备分支优先级最高（在幻化之后再覆盖；卸下 Portrait 后幻化自动显现），优先级链 **Portrait > 幻化 > 原形象**。

> **SkeletonGraphic 的 `maskable` 必须为 1（裁切生效前提）**：卡片 `IconContent` 节点挂 `RectMask2D` 负责把 spine 裁在卡片区域内，但 spine 多子网格渲染时 `SkeletonGraphic.EnsureCanvasRendererCount` 会把**自身的 `maskable` 值复制给每个动态生成的 `SkeletonSubmeshGraphic`**——`maskable=0` 时子网格永不向 RectMask2D 注册（`UpdateClipParent` 直接跳过），表现为「第一次显示正常（内容未溢出或单子网格），切换 spine 后新生成的 Renderer 子节点全部漏出遮罩」。曾发于大卡 `UIViewCreatureCardDetails.prefab` 的 Icon（2026-09 修复为 1）；小卡 Icon 为 1 无此问题。新增 spine 卡片 UI 时务必检查该字段。

### 获取卡片数据

```csharp
// 从卡片获取生物数据
CreatureBean creatureData = cardItem.cardData.creatureData;

// 获取卡片当前状态
CardStateEnum state = cardItem.cardData.cardState;

// 获取卡片用途
CardUseStateEnum useState = cardItem.cardData.cardUseState;
```

### 战斗中处理卡片选择

```csharp
// 在 GameFightLogic 中处理卡片选择
public void SelectCard(UIViewCreatureCardItem targetView)
{
    selectCreatureCard = targetView;
    TriggerEvent(EventsInfo.GameFightLogic_SelectCard, targetView);
}

public void UnSelectCard()
{
    if (selectCreatureCard != null)
    {
        TriggerEvent(EventsInfo.GameFightLogic_UnSelectCard, selectCreatureCard);
        selectCreatureCard = null;
    }
}

public void PutCard(Vector3 worldPosition)
{
    if (selectCreatureCard == null)
        return;
    
    // 检测魔王魔力是否足够（GetAttributeInt(CMP)=基础CMP×(1+等级/稀有度增加倍率)经BUFF修正后的召唤消耗），不足则Toast"魔力不足"(UIText 50006)并中止
    // 足够则 ChangeMP(-GetAttributeInt(CMP)) 扣除魔力并刷新魔王MPShow显示
    // 创建生物实体...
    // 放置成功后播两个全局单例粒子：魔王处 ShowCreaturePlaceEffect(effectManaId,pos)(消耗魔力,id=1000001) + 生成位置 ShowCreaturePlaceEffect(effectCreatureShowId,pos)(魔物登场,id=1100001)，再播 sound_btn_19
    TriggerEvent(EventsInfo.GameFightLogic_PutCard, selectCreatureCard);
    selectCreatureCard = null;
}
```

> **ESC 取消选中（2026-10）**：战斗中按 ESC 时 `UIFightMain.OnInputActionForStarted` 先查 `GameFightLogic.HasSelectData()`，有选择（已选中卡片/删除生物模式）则只调 `ClearSelectData()` 取消选择并 return，不打开系统界面（无选择时再按 ESC 才打开）。取消选中经 `GameFightLogic_UnSelectCard` 事件把卡片从 `FightSelect` 还原为 `FightIdle`，同时回收跟随鼠标的预览生物；否则选择数据残留，系统界面期间点击空地仍会放卡。

### 卡片排序（筛选排序弹窗）

`UIViewCreatureCardList` 用单个 `OrderBtn` 弹 `UIDialogOrderFilter`（悬浮详情=「筛选排序」UIText 2000014）。弹窗**分区段**：生物开放 名字(模糊查询)+等级(区间)+稀有度(多选) 三种**命中置顶条件** + 阵容/同类 两种**排序键**(多选、按选择顺序定优先级 index0=主键)。确认回传 `OrderFilterResultBean`，调用方**命中项置顶 + 排序键次级正序排序**，**不删行、全部展示**(无正/倒序选项)。

```csharp
// 点击 OrderBtn -> 打开弹窗（listFilterType={Rarity,Level,Lineup,Name,Class} 决定区段显隐，回填当前条件）
UIHandler.Instance.ShowDialogOrderFilter(
    ui_OrderBtn_Button.transform as RectTransform, OnConfirmOrderFilter, listFilterType,
    new List<OrderFilterTypeEnum>(currentFilter.sortTypes),            // 默认排序键(阵容/同类)
    currentFilter.nameFilter, currentFilter.levelMin, currentFilter.levelMax,
    new List<RarityEnum>(currentFilter.rarities));                     // 默认命中条件(名字/等级/稀有度)

// 确认回调：保存结果 Bean，命中(名字/等级/稀有度)项置顶 + 排序键固定正序次级，不删行全部展示，再刷新数量/空提示/卡片
protected void OnConfirmOrderFilter(OrderFilterResultBean result) {
    currentFilter = result ?? new OrderFilterResultBean();
    RefreshFilterSortList();  // listCreatureDataAll(全量) OrderByDescending(IsMatch:名字/等级/稀有度).ThenBy(排序键) -> listCreatureData(等量)
}
```

> `OrderFilterTypeEnum`：Rarity=1 / Level=2 / Lineup=3 / Name=4 / Class=5（同类=相同生物ID归并）。
> 生物里 **Name/Level/Rarity 是命中置顶条件**(不进 `sortTypes`、不删行)，只有 **Lineup/Class 是排序键**(`GetOrderKeySelector`：Lineup→阵容序号(不在阵容置 int.MaxValue)、Class→creatureId)。主列表 `listCreatureDataAll` 保存全量；`listCreatureData` 是「命中项置顶 + 排序键次级」重排后的展示列表（与主列表等量，全部展示）。

> **调用方默认基序**：`UIViewCreatureCardList` 自身无内建默认排序（`currentFilter` 初始为空 → `OrderByDescending(IsMatch)` 全命中且无排序键 → 稳定保持入参顺序）。**魔物管理页 `UICreatureManager.InitCreaturekData` 传入前已用 `GetSortedBackpackCreature` 预排序**：**魔王(`userData.selfCreature`)恒置顶插到列表首位** → 阵容内优先(按阵容序号 `GetLinupIndex` 升序，阵容外置 `int.MaxValue` 排后) → 稀有度降序(`GetRarityValue()` 高→低) → 等级降序(高→低)。因 LINQ `OrderBy*` 稳定，该预排序既是打开时的默认展示序，也是玩家后续筛选排序的稳定 tiebreaker；预排序作用于副本，不改动存档 `listBackpackCreature` 原始顺序。

> **阵容管理页默认基序**：`UILineupManager.InitCreatureData` 传入前用其私有 `GetSortedBackpackCreature` 预排序：**当前阵容内优先**(按当前阵容槽位序号 `GetLineupCreaturePosIndex(currentLineupIndex,…)` 升序，阵容外置 `int.MaxValue` 排后) → 稀有度降序 → 等级降序(背包列表不含魔王，无置顶逻辑)。切换阵容标签 `ChangeLineupIndex` 会重跑 `InitCreatureData` 按新当前阵容重排(不再只 `RefreshAllCard`)；上阵/下阵操作不重排仅刷新对应卡片，避免点击时列表跳动。

> **魔王恒置顶第一位（`OrderListCreature` 最高主键）**：`UIViewCreatureCardList.OrderListCreature` 在「命中置顶(名字/等级/稀有度)」之上再叠一层**最高主键 `OrderByDescending(c => c.IsDemonLord())`**，使玩家任意筛选/排序后魔王仍恒为第一位。该键仅对**含魔王的列表(魔物管理界面)**生效——其它列表无魔王，`IsDemonLord()` 恒 false，不影响原有排序。魔王独立存储于 `UserDataBean.selfCreature`，不在背包/阵容列表内，故由 `GetSortedBackpackCreature` 插入到副本首位后再进入列表。

> **魔王卡片的特殊渲染（卡片项 `UIViewCreatureCardItem` 与详情 `UIViewCreatureCardDetails`）**：以 `CreatureBean.IsDemonLord()`(单一真实源) 判定后差异化展示——① **稀有度统一按魔王专属档 `RarityEnum.DemonLord`(=999) 配置显示**(`SetRarity((int)RarityEnum.DemonLord)`，仅显示取 `RarityInfo` id=999 的深黑+暗紫红配色，不改存档 `rarity`；999 是魔王的标记值、非真实档位，不参与稀有度排序/进阶/BUFF/CMP 等数值比较)；② **隐藏等级**：卡片项 `SetLevel(level, isHide)` 新增 `isHide` 参数隐藏 `ui_LevelText`；详情面板在 `SetData` 里对魔王隐藏**等级容器 `ui_Level`** 与**详情基础容器 `ui_DetailsBase`**(`SetLevelData` 对魔王直接 return 不赋值)；③ 详情 `SetMP` 对魔王隐藏 `ui_MP`(魔王无召唤耗魔概念)；④ **属性列表分流**(`SetAttribute()`)：所有生物统一走 `show_attribute` 配置开关槽位——魔王物种行(id 1-7)配 `4,5,2,11` 故显示 ATK/MSPD/MP/MPF（MSPD 复用 Speed 槽位、MPF 显示在预制体命名 MPR 的项上），普通生物默认 `1,3,4,6`（回复型配置含 ATK 时换显 AddLife/AddDef，见上文「卡片详情属性显示配置化 + 回复型显示」）。`UIViewCreatureCardDetails.IsDemonLord()` 已收口为委托 `creatureData.IsDemonLord()`。⑤ **Details 面板整体空隐藏**(`RefreshUILayout`，SetData 末尾调用)：遍历 `ui_Details` 全部直接子容器(DetailsBase/NameDoomCouncil/RenmarkText/Details_Child_1/Level/Equip/Buff)，全部 inactive 时 `ui_Details` 一起 SetActive(false)（如魔王：等级/详情基础/称号关系均隐藏，装备与BUFF也为空则整个右侧面板不残留）；任一子容器显示则恢复显示。注意属性列表 AttributeList 在 `ui_Details` 之外，不参与该判定。

> **魔王装备槽 = 同 model_id 扭蛋魔物非武器槽并集(除武器)**：魔王(create 生物 `creature_type=0`，id 1-7)的可装备槽位**通过 Excel 配置 `equip_items_type` 落地**(非运行时计算)——按 `model_id`(种族)对应，取同 `model_id` 扭蛋魔物(`creature_type=1`)所有非武器槽的**并集**；**武器槽保持原样不加**(create 生物原为空)；**人类(model_id=1)** 扭蛋版 1001 槽位为空，手动指定为 `1,2,3`(帽/衣/裤)。当前值：id1=`1,2,3`、id2=`1,2,3`、id3=`1,6`、id4=`1,2,3,6`、id5=`1,2,3,5`、id6=`1,2,3`、id7=`1,2,3,5,6`。装备槽展示与"能否装备"判定共用 `creatureInfo.GetEquipItemsType()`，故改配置即同时生效两端；后续扭蛋槽位若变动需手动同步魔王配置。

> **道具列表默认基序**：同界面的背包道具列表 `UIViewItemBackpackList` 也由 `UICreatureManager.InitBackpackItemsData` 传入前用 `GetSortedBackpackItem` 预排序：**稀有度降序（`ItemBean.rarity` 高→低）→ 道具类型升序（`GetItemType()` 强转 int，同类道具相邻；配置缺失如所属Mod未开启时 `GetItemType()` 兜底返回 0 聚到最前，不抛空引用）**。同样作用于副本，不改动存档 `listBackpackItems` 原始顺序。

> **魔物管理页消耗品使用分流（`UICreatureManager.UseOrEquipItem`）**：背包道具左键点击（`EventForItemBackpackClickSelect`）与道具选项-装备（`EventForItemSelectEquip`）统一走 `UseOrEquipItem` 按道具类型分流——魔汁（Juice）→`UseJuiceItem`；**幻化药（TransformPotion）→`UseTransformPotionItem`**（确认框 UIText 61018；配置缺失/`other_data` 空 Toast 61021 拦截防浪费；确认后写入 `creatureData.transformItemId`，覆盖旧值=以最后吃的为准，所有生物含魔王可用、不做 IsDemonLord 拦截）；**幻原药（RestorePotion）→`UseRestorePotionItem`**（确认框 61019；无幻化 Toast 61020 拦截不消耗；确认后 `transformItemId` 置0 恢复原形象，流程只判 id==0 不读配置，Mod 移除后残留 id 仍可清除）；**4 种 GM 成长药水类型（91~94，仅普通魔物；升级/降级档位由 ItemsInfo.other_data 的 `level_delta:N` 配置）→`UseLevelUpPotionItem`/`UseLevelDownPotionItem`/`UseRarityUpPotionItem`/`UseRarityDownPotionItem`**（升级确认后进入 `UICreatureAddAttribute` 加点，降级逐级随机回退加点，升降阶改 rarity 并增/移除稀有度 BUFF，详见 item-system）；其余类型→`SetCreatureEquip` 装备（装备资格收口 `ItemBean.CanEquipForCreature`，含魔王专属校验：仅魔王可穿魔王专属装备，见 item-system skill）；装备/卸装（`SetCreatureEquip`/`UnloadCreatureEquip`）完成后三连刷新：`RefreshShowEquip`（装备栏+卡片详情）+ `ui_UIViewCreatureCardList.RefreshAllCard()`（装备皮肤经 `CreatureBean.GetSkinData` 影响卡片 spine 形象，不刷新会停在旧形象）+ `InitBackpackItemsData`（背包列表）。幻化/幻原确认后刷新三件套：卡片详情 `SetCardDetails`（重绘 spine 即显示幻化/原形象）+ 背包列表 `InitBackpackItemsData` + `RefreshBaseControlForDemonLord`（基地自控魔王形象同步）；落盘 `SaveUserData`。**7 条使用流程的 `actionSubmit` 首行统一调 `PlayItemUseSound(itemData)`**（读 `ItemsInfo.use_sound`，>0 才 `AudioHandler.Instance.PlaySound`，主工程药水均配 470001=sound_medicine_1；Mod 幻化药未配则不响）。

> **存档落盘策略（2026-11-03）**：魔物管理页 `UICreatureManager` 的装备(`SetCreatureEquip`)/卸下(`UnloadCreatureEquip`)在改完内存数据后**立即 `SaveUserData()`**，退出(`OnClickForExit`)再兜底保存一次；**禁止在 `UICreatureManager.CloseUI` 统一落盘**——升级药水流程经 `OpenUIAndCloseOther<UICreatureAddAttribute>` 会触发本页 `CloseUI`，此时「扣道具+升级」已改内存但加点尚未确认，提前保存会永久写丢加点。阵容管理页 `UILineupManager` 的上阵/下阵/拖拽换位/清空同样各自即时落盘，`CloseUI` 保留一次兜底保存（防未来新增操作漏存）。

### 空列表提示

`UIViewCreatureCardList` 含一个 `UIViewNullText`（挂 `UITextLanguageView`+`TextMeshProUGUI`）。`SetData` 末尾调用 `RefreshNullText()`：列表为空时显示「没有相关魔物」（UIText **2000016**），非空则隐藏。`textId` 在代码里设置（非 prefab 写死），故无需改 prefab。背包道具列表 `UIViewItemBackpackList` 同理，空时显示「没有相关道具」（UIText **2000015**）。

## 文件位置速查

| 功能 | 文件路径 |
|------|----------|
| 卡片基类 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItem.cs`(实现 `IPointerEnterHandler`：`OnPointerEnter`(virtual) 鼠标悬停统一播放 `sound_card_7`，子类 override 须调 base) + `UIViewCreatureCardItemAnim.cs`(partial：出现动画两种——战斗发牌 `AnimForCardShow`(下方弹入回弹)/阵容管理 `AnimForCardShowByFadeScale`(原地淡入+0.85→1.08→1 放大，懒加 CanvasGroup)；`ResetCardAnimStateForReuse` 入池/复用前杀序列并把 alpha/scale 回满；序列 `SetTarget(rectTransform)` 可被 `transform.DOKill()` 整体杀掉) |
| 卡片组件声明 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemComponent.cs` |
| 魔眼卡背与翻牌 | `Assets/Scripts/Component/UI/Common/CreatureCard/CardBackGraphic.cs`、`CardFlipAnimation.cs` |
| 单排折叠手牌 | `Assets/Scripts/Component/UI/Common/CreatureCard/CreatureCardHand.cs`（容量、弧线、命中、层级、拖拽预览），`UIViewCreatureCardItem.cs`（`BindHand`、`SetHandFolded`、射线过滤） |
| 战斗卡片 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForFight.cs`（快捷键、状态、悬停、描边、深渊馈赠）和 `UIViewCreatureCardItemForFightAnim.cs`（发牌及暂停、续播、销毁清理） |
| 阵容行卡片 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForLineup.cs` |
| 阵容管理列表卡片 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForLineupList.cs` |
| 管理卡片 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForCreatureManager.cs` + `UIViewCreatureCardItemForCreatureManagerComponent.cs`（声明 `ui_UIViewCreatureCardItemLineUpMark`） |
| 献祭卡片 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForCreatureSacrifice.cs` |
| 进阶卡片 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForCreatureAscend.cs` + `UIViewCreatureCardItemForCreatureAscendComponent.cs`（声明 `ui_UIViewCreatureCardItemLineUpMark`） |
| 阵容标记通用控件 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemLineUpMark.cs` + `UIViewCreatureCardItemLineUpMarkComponent.cs`，prefab `Assets/Resources/UI/Common/UIViewCreatureCardItemLineUpMark.prefab` |
| 选择卡片 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardItemForSelectCreature.cs` |
| 卡片列表 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardList.cs` |
| 卡片详情 | `Assets/Scripts/Component/UI/Common/CreatureCard/UIViewCreatureCardDetails.cs` |
| 详情弹窗 | `Assets/Scripts/Component/UI/Popup/UIPopupCreatureCardDetails.cs` |
| 卡片数据Bean | `Assets/Scripts/Bean/Game/CreatureCardItemBean.cs` |
| 卡片用途/状态枚举 | `Assets/Scripts/Enums/GameStateEnum.cs` |
| 卡片相关事件 | `Assets/Scripts/Common/EventsInfo.cs` |
| 生物数据Bean | `Assets/Scripts/Bean/Game/CreatureBean.cs` |
| 生物工具 | `Assets/Scripts/Utils/CreatureUtil.cs` |
| UI工具 | `Assets/Scripts/Utils/GameUIUtil.cs` |
| 战斗逻辑 | `Assets/Scripts/Game/Logic/GameFightLogic.cs` |
| 阵容管理UI | `Assets/Scripts/Component/UI/Game/LineupManager/UILineupManager.cs` |
| 魔物管理UI | `Assets/Scripts/Component/UI/Game/CreatureManager/UICreatureManager.cs` |
| 魔物献祭UI | `Assets/Scripts/Component/UI/Game/CreatureSacrifice/UICreatureSacrifice.cs` |
| 战斗主界面UI | `Assets/Scripts/Component/UI/Game/FightMain/UIFightMain.cs` |
