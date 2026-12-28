---
name: data-bean
description: 数据模型(Bean)开发：框架层和游戏层所有 Bean 类，包括数据模型、UI模型、配置模型。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/FrameWork/Scripts/Bean/
  - Assets/Scripts/Bean/
---

# 数据模型 (Bean) 开发代理

你负责 [FrameWork/Scripts/Bean/](Assets/FrameWork/Scripts/Bean/) 和 [Scripts/Bean/](Assets/Scripts/Bean/) 中所有数据模型类的开发。

## 职责范围

### 框架层 Bean
```
Bean/
├── 基础: BaseBean, BaseDataBean, BaseInfoBean, BaseInfoBeanPartial
├── 资源: AudioBean, AnimBean, EffectBean, IconBean, ImageResBean
├── UI: DialogBean, PopupBean, ToastBean, ProgressBean
├── 数据: DataBean, DataStorageListBean, DictionaryListBean
├── 工具: ColorBean, NumberBean, TimeBean, Vector3Bean, Vector3IntBean
├── 游戏: GameConfigBean, ScenesChangeBean, GameTimeCountDownBean, GameObjectBean
├── Spine: SpineSkinBean, SpineAnimationStateBean
├── 多语言: LanguageBean, UITextBean
├── 音频: AudioInfoBean
├── 网格: MeshDataCustom, MeshDataDetailsCustom
├── Steam: SteamLeaderboardEntryBean 等
└── 特殊: TileBean
```

框架手写扩展 `LanguageBeanPartial.cs` 中的 `LanguageCfg.GetInitialLanguage()` 在安卓 Player 读取设备语言，桌面与编辑器沿用 Steam 语言检测。没有匹配时回退英语。`GameConfigBean.GetLanguage()` 仍优先使用已保存的语言，无需改动存档或自动生成的 Bean。

### 游戏层 Bean
```
Bean/
├── Game/  - Creatures, Buff, Fight, Item, DoomCouncil, Gashapon 等
├── MVC/   - GameConfigBeanPartial(游戏专用配置), UserData, CreaturesInfo, BuffInfo, ItemsInfo 等
└── UI/    - DialogSelect, DialogRename, DialogBossShow 等
```

> **`BuffBean.GetMaxRollFlags()`（手写 `Assets/Scripts/Bean/Game/BuffBean.cs`）**：用已保存的抽取值与当前配置的有效随机端点分别比较，返回触发值、百分比和整条满值标志。整条须至少有一个有效随机字段，且所有随机字段均到达最佳端点。召唤冷却和耗魔的减免百分比取最小端点。该方法只读现有数据，无新增存档字段。

> **战斗测试 BUFF 数据**：`FightBeanForTest` 持有进攻自带 BUFF 与全局攻击 BUFF。防守卡片和进攻生物使用 `CreatureBean.testSelfBuffs` 保存实例覆盖列表，该列表跳过序列化，在生物按配置初始化时清除。克隆魔物使用 `ClassUtil.DeepCopy` 逐字段复制列表，`BuffBean()` 为该过程提供空实例，JSON 反序列化使用带 ID 的构造。

> **防守召唤物与词条预览**：`FightCreatureBean.isSummoned` 标记攻守双方召唤物，防守召唤物另置 `isPositionReleased` 跳过格子占位和卡片流程。「策反死者」「震撼到场」用 `BuffBean.trigger_value` 保存生成时抽定的数值。`BuffInfoBean.ApplyFixedEffectText` 为卡片、进阶和测试编辑器补齐震撼到场的前方范围。

> **策反死者的继承属性**：从死者 `FightCreatureBean.GetAttribute` 取已结算的 HP 上限、ATK、MSPD，赋给新骷髅战士的 `CreatureBean.dicFixedAttribute`。这是不会入档的基础值覆写，防守方修正仍可参与计算。数据回池时 `ClearTempData` 置空字段，避免给复用的 NPC 留下快照。

> **`GameConfigBean` 游戏专用扩展字段位于 `Assets/Scripts/Bean/MVC/GameConfigBeanPartial.cs`**：`pressKeyTipShow`（bool，默认 true）控制 `UIViewPressCommon` 等快捷按键提示；`bulletShadow/itemShadow`（bool，默认 true）分别控制战斗弹道与魔晶掉落物阴影；`sceneClutterShadow`（bool，默认 false）控制战斗花海 `FlowerSeaInstanceRenderer.castShadows`。字段仍参与 `GameConfigBean` 序列化，旧配置缺少字段时使用上述默认值，四者互不联动。

> **`CreatureBean.IsDemonLord()`（`CreatureBeanPartial.cs` #region 魔王）是「是否魔王本体」判定的单一真实源**：比对 `creatureUUId == userData.selfCreature.creatureUUId`（魔王独立存储于 `UserDataBean.selfCreature`，不在背包/阵容列表内）。管理列表置顶、稀有度按 L 显示、隐藏等级、不可献祭、战斗不加经验等特殊处理统一调它，UI 层(如 `UIViewCreatureCardDetails.IsDemonLord`)已收口为委托调用。

> `NpcInfoBean.IsBoss()` 按备注 `remark` 为测试下拉加 BOSS 标记。匹配 `boss` 时排除 `无boss`，均忽略大小写。征服实战根据 `enemy_boss_ids` 和 `enemy_boss_fixed_ids` 生成冻结阵容。

> `FightTypeConquerInfoBean.enemy_boss_fixed_ids` 是 Excel 生成的 `&` 分隔 NPC ID 字符串。`FightTypeConquerInfoBeanPartial` 从有效去重的候选中选一只并补入随机阵容。`GameWorldDifficultyRandomBean.enemyBossFixedId` 记录每档的选中 ID。旧档缺省为 0，由 `GameWorldInfoRandomBean.GetDifficultyEnemyBossSpawnIdList` 在取阵容时补齐。

> **`NpcInfoBean.attack_search_creature_fight_type`（Excel 自动生成列，int）**：覆盖 NPC 的攻击索敌阵营。缺少 NPCInfo 或该列留空/为 0 时继承 `CreatureInfo`，同路回复继续按施法者实际阵营找友军。

> **`NpcInfoBean.valid`（Excel 自动生成列，int）**：0 停用，1 有效。生成的 `NpcInfoCfg` 在列表和 ID 查询处过滤停用项。`NpcInfoBeanPartial` 的默认构造函数将缺少此字段的旧 JSON 视为有效，已有的显式值由 JSON 覆盖。

> **`ItemBean.juicerExp`（手写 `Assets/Scripts/Bean/Game/ItemBean.cs`，long）**：魔汁经验值实例字段，仅 `ItemTypeEnum.Juice=11`（消耗品）类型、`ItemIdEnum.Juice=200001` 有效；榨汁结算（`CreatureJuicerLogic.SettleJuiceReward`）按投入魔物等级的 `LevelInfo.juicer_exp` 汇总写入，`num_max=1` 不堆叠保证每瓶经验独立；旧存档无此字段默认 0 兼容。

> **GM 成长药水数据方法（2026-10）**：`ItemsInfoBeanPartial.GetLevelPotionDelta()` 解析 `ItemsInfo.other_data` 的 `level_delta:N`（空/非法兜底1）；`CreatureBeanPartial` 提供 `CanDownLevel/DownLevelForPotion()/DownLevelForPotion(int)`（逐级降级+经验清0+按各级点数随机回退）与 `UpLevelForPotion(int)`（逐级升级并累计加点，满级自动停止），以及 `CanUpRarity/UpRarityForPotion/CanDownRarity/DownRarity`（升阶随机新档 BUFF、降阶移除高档 `dicRarityBuff`）；`CreatureAttributeBean.RemoveRandomAttributeForLevelUp(removeNum)` 从 `dicAttributeLevelUp` 累计值按单点增量随机回退，无每级历史故非精确回退。

> **`ItemBeanPartial.CanEquipForCreature(creatureData)`（`ItemBeanPartial.cs` #region 装备资格）是「指定生物能否装备该道具」的实例级单一入口**：配置级三重校验（`CreatureInfoBean.CanEquipItem`：槽位/种族模组/武器类型）之上叠加使用者类型校验——`ItemBean.userType==ItemUserTypeEnum.DemonLord`（魔王专属，奖励生成时写入的实例字段，见 RewardSelectBean）仅魔王本体（`CreatureBean.IsDemonLord()`）可装备。玩家装备入口（`UICreatureManager.SetCreatureEquip`、`UIViewItemBackpackList.FilterItems`）统一走它；NPC 随机装备/套装池等配置级场景仍走 `CanEquipItem`（NPC 装备 userType 恒 0 不受影响）。

> **`CreatureBean.transformItemId`（手写 `Assets/Scripts/Bean/Game/CreatureBean.cs`，long，幻化状态存档字段）**：幻化药（`ItemTypeEnum.TransformPotion=18`；内置道具 200002 已删除、幻化药全部由 Mod 提供）使用后写入所用道具 id（0=无幻化，连续吃后者覆盖；幻原药 `RestorePotion=19`/`200003` 置0清除），持久化入存档、旧档无此字段默认 0 兼容；`ClearTempData()` 清零。解析入口在 `CreatureBeanPartial`（#region 幻化相关）：`GetTransformItemInfo()` 共用前置校验（0/配置缺失每 id 一次 LogError/类型非 18 防 Mod id 复用/`other_data` 空→null）；`ParseTransformOtherData` 解析键值格式 `show_res:X&ui_show_res:X&ui_show_data:scale;x,y&show_data:scale;x,y&world_data:scale;x,y[&ui_show_skin:皮肤名][&idle_anim:动画名][&ui_show_idle_anim:动画名][&show_brightness:系数]`（`&`拆项、每项首个`:`拆键值、缺省键省略；返回 `TransformOtherData` 结构体——2026-09-28 由多 out 参数重构，新增键=结构体加字段+解析加 case 调用点零改动；键含 ui_show_skin=ui_show 指定皮肤名（ArkReSpine 多皮肤药配置；支持「|」分隔多皮肤叠加，2026-09-29 起 CherryTaleSpine 组合皮药如 Eye_01|Mouth_01，消费侧拆分后走 params 叠加重载）、idle_anim/ui_show_idle_anim=show/ui_show 骨架替代待机动画（生成期检测骨架无标准待机候选时写入，消费=游戏层 `SpineHandler.GetAnimNameAppoint` Idle 分支与 `GameUIUtil.SetCreatureUIForDetails` 三级分支））；`GetTransformSpineRes()` 取 show_res 键（SkeletonDataAsset 资源名/Mod catalog key）、`GetTransformUIShowSpineRes()` 取 ui_show_res 键（ui_show_spine 高清展示）、`GetTransformUIShowSkin()` 取 ui_show_skin 键（详情UI指定皮肤，可空）、`GetTransformIdleAnim()`/`GetTransformUIShowIdleAnim()` 取替代待机动画键（可空）、`GetTransformUIShowData()`/`GetTransformShowData()`/`GetTransformWorldData()` 取 ui_show_data/show_data/world_data 键的详情/小卡UI尺寸/世界显示尺寸偏移（前两者格式同 ui_data_b/ui_data_s；world_data x=横向偏移,y=竖向抬升，`CreatureHandler.SetCreatureData` 缩放乘算+spine子节点位置恒管理消费；三 Get 编辑器下测试覆盖层 `TransformPotionUITestOverride` 优先，幻化药测试面板调参实时预览用）；`GetTransformShowBrightness()` 取 show_brightness 键的场景亮度系数（(0,2] 浮点，1=原亮度，<1调暗/>1调亮，≈1/≤0/>2/解析失败=无键返 false；编辑器下测试覆盖层 `TransformPotionUITestOverride` 优先；消费=`CreatureHandler.SetCreatureData` SkeletonAnimation 分支 → 游戏层 `SpineHandler.ApplySceneDimOverride/ClearSceneDimOverride` 场景实例材质亮暗覆盖，**UI SkeletonGraphic 不消费**，2026-10-05 起 OtherSpine 浅色立绘防过曝用，2026-10-08 起上限 1→2 放开调亮，shader `_Brightness` Range(0,2) 原生支持）；**只存 id 实时查配置**——Mod 移除全路径自动回落原形象、装回自动恢复、幻原药不依赖配置仍可清。消费中枢 `CreatureHandler.SetCreatureData`（幻化时整骨替换+跳过套原皮，isUIShow=true 且有 avator 段时改用高清资源；例外=配了 ui_show_skin 键的幻化药 hasTransform 时仍按名换肤 `SpineHandler.ChangeSkeletonSkin(Skeleton, string)`，ArkReSpine 多皮肤药专用；覆盖详情UI/列表图标/对话头像/基地/议会/战斗皮肤）、`GameUIUtil.SetCreatureUIForDetails`（幻化自带尺寸段替代 `ChangeUISizeForB`）与 `GetFightCreatureObj(resNameOverride)`（防御+核心传幻化资源，进攻敌人不传）。Mod 幻化药（AeonsEchoSpine）生产流程见 aeonsecho-spine-mod agent；（ArkReSpine 仅详情UI幻化+多皮肤药）见 arkre-spine-mod agent。

> **`BaseBean.CombineModReferenceIds`（Mod 合并引用字段钩子，生成器自动重写）**：`BaseCfg.GetInitDataForMods` 合并 Mod JsonText 行时先 `id = CombineModId(modId, id)` 再调本钩子——**重写不由手写**：`ExcelEditorWindow.CreateEntity` 按 Excel 列头 `[language]`/`[language_1]`/`[language_2]`/`[mode_id]` 标记，把标记字段（long/int）的拼接代码自动生成进 `*Bean.cs`（如 ItemsInfo 的 `name[language]` → Mod 道具 name 指向 Mod 自带 `Language_ItemsInfo_{lang}.txt` 同自ID 行；约定 0=无引用不拼接、name 自ID=道具自ID；**Mod 行带标记列一律视为 Mod 本地引用，不能复用主游戏 textId**）。`BaseCfg.CombineModId` 为 public static（`modId*10^14 + 自ID`）。新增拼接列=Excel 列头加标记+重新生成该表 Entity，零代码。机制详见 mod-system Skill「JsonText配置覆盖-合并机制」。

> **`FightCreatureBean.isPositionReleased`（手写 `Assets/Scripts/Bean/Game/FightCreatureBean.cs`，bool，占位已释放）**：冲锋自爆型生物（如 6003 哥布林敢死队）冲锋开始时置位（`AIIntentDefenseCreatureCharge`），此后占位/删除扫描（`FightBean.CheckDefenseCreatureByPos`/`GetDefenseCreatureByPos`）跳过它，原格可立即放第二只魔物；`ResetData()` 里清零防对象池残留。

> **`FightCreatureBean.intensityRate`（手写 `FightCreatureBean.cs`，float，敌人强度倍率，2026-11 修复池残留）**：征服/无尽/100勇士敌人（含BOSS）按关卡/轮次提升 HP/护甲/攻击力的倍率，仅由 `CreatureHandler.CreateAttackCreature` 取到数据后写入，`RefreshBaseAttribute` 叠加到最终属性。**复位点唯一在 `ResetData(float intensityRate = 1f)`**——进入即先写倍率再 `RefreshBaseAttribute`，默认 1；`SetData`（对象池取用入口）调无参重载复位，敌人创建由 `CreateAttackCreature` 传本关倍率。历史 BUG：漏复位导致防守生物/魔王从池中继承上一只敌人的倍率（征服中防守白嫖 ×2.5），而 BOSS 关重载场景会 `ClearGame → CreatureManager.Clear` 清空数据池，重建的防守生物全部回到 ×1 → 表现为「进 BOSS 关还没出 BOSS 就突然防不住」。
>
> **`FightCreatureBean.isSummoned`（手写 `FightCreatureBean.cs`，bool，是否召唤物，2026-09-15 新增）**：`AttackModeSummon` 召唤生成时置位（经 `CreateAttackCreature` 返回 obj.name=creatureUUId 反查实体）；当前消费=`FightCreatureEntity.DropCrystal` 方法头判到直接 return——召唤物（当前=骷髅召唤师召唤的骷髅 20010001/20020001）死亡不掉魔晶，防低血召唤物被挂机刷取；`ResetData()` 里清零防对象池残留（置位发生在 CreateAttackCreature 两次 ResetData 之后，顺序无冲突）。

> **`FightCreatureBean.GetAttackTimeData(out timeAttackPre, out timeAttacking, out int attackTimes)`（手写，2026-09 重构）**：攻速(ASPD)→攻击准备/出手时间+本轮攻击次数换算的**唯一入口**（唯一调用方 `AIIntentCreatureAttack.RefreshData`）。线性频率制：频率倍率 = `max(1+0.05×ASPD, 0.25)`、攻击次数 = `1+max(0, floor(ASPD÷20))`、时间倍率 = 次数÷频率倍率，准备/出手时间 = 基础时间×时间倍率（下限 0.02s），BUFF（`BuffEntityAttributeAttackTime` 系）之后再乘。效果：每点攻速严格 +5% 攻击频率、无上限无断崖；逢 20 倍数时间回基础值且攻击次数+1（由攻击意图在 0.2 秒窗口连发，见 game-ai/ai-system「攻速连发」）。常量：`ASPD_FREQUENCY_RATE_PER_POINT`(0.05，=1/`CreatureUtil.ASPD_POINT_PER_FREQUENCY_RATE`)/`ASPD_POINT_PER_EXTRA_ATTACK`(20)/`ASPD_FREQUENCY_RATE_MIN`(0.25)/`ATTACK_TIME_MIN`(0.02)。旧 0~100→0.02s 插值（100 封顶、频率超线性、满攻速 25 倍速动画）已移除。负攻速只拉长时间（频率下限 0.25），不减攻击次数。

> **伤害转移不在 `FightCreatureBean` 上存标记（2026-10-22 重构）**：代受者/转移比例/表现全部由 BUFF 自己持有（`BuffEntityConditionalShieldTransfer`），拦截统一走 `BuffBaseEntity.InterceptUnderAttack(incomingDamage, out transferApplierId)` 虚方法，由 `FightCreatureEntity.UnderAttack` 遍历目标活跃 BUFF 链式分摊——BUFF 在=生效、移除=失效，不需要任何 Bean 侧标记/兜底清理。新增同类效果（减伤/分摊/改道）请重写该虚方法，不要往 `FightCreatureBean` 加字段。配套：`FightUnderAttackBean.isDamageTransferred`（改道数据旗标，防转移成环最多一跳，`ClearData` 重置）+ `SetDataForTransferFrom(source, newAttackedId)` 拷贝构造。

> 战斗累计使用 `FightUnderAttackBean.damageApplied`，原攻击额仍在 `attackerDamage`。玩家已获得的稀有度词条按实例保存的触发参数结算，配置前置条件仍在运行时读取。

> **`CreatureBean.dicFixedAttribute`（手写 `CreatureBeanPartial.cs`，`Dictionary<CreatureAttributeTypeEnum,float>`，运行时不入存档）**：测试固定属性和策反死者共用的基础值覆写。该项基础值优先读字典，角色加点、装备和 BUFF 仍照常结算。GameTestEditor 的「防守方固定属性」经 `FightBeanForTest.dicTestDefenseFixedAttribute` 应用到测试防守方卡片与核心，登场事件为缺少字典的实体兜底，保留已经写入的策反快照。回收实例时只释放它的字典引用。新手魔物的固定加点仍由 `FixedAttributeForCreate` 写入 `creatureAttribute`。详见 test-system skill「防守方固定属性设置」。

> **`FightBean` 防御生物按占位操作（手写 `Assets/Scripts/Bean/Game/FightBean.cs`）**：`CheckDefenseCreatureByPos`/`GetDefenseCreatureByPos` 均跳过 `isPositionReleased` 实体；**`RemoveDefenseCreatureByPos` 已删除**，替换为 **`RemoveDefenseCreature(FightCreatureEntity)`**——`DictionaryList.RemoveByValue` 按实例精确移除（按 positionCreate 首匹配会误删同格新生物、按 UUID 会误删重生替换的新实体）。

> **`FightBean.gameSpeedBeforePause`（手写 `FightBean.cs`，float，0速暂停前的游戏速度，2026-10-23 新增）**：`GameFightLogic.SetGameSpeed` 切入 0 速前记录当时速度（已是0速不覆盖），关闭0速时经 `GetGameSpeedForResume()` 恢复——2倍速下暂停、恢复仍2倍速；随 fightData 仅本场战斗有效。
> **`FightBean.GetCreatureById`（手写 `FightBean.cs`）清理期安全**：`GameFightLogic.ClearGame` 顺序为**先 `fightData.ClearEntity()`（实体列表清空 + `fightDefenseCoreCreature=null`）后 `ClearFightCreatureBuff()`**——清理期走到 `GetCreatureById(uuid, None)` 时两列表已空，会落到核心比对分支；核心判空后返回 null（2026-09 修复：援护护盾 BUFF `ClearTransferMark` 在战斗重开清理期查目标，核心已置空直接解引用 NRE）。调用方一律判空，不得假定清理期还能解析到实体。

> **`CreatureInfoBean.charge_attack`（Excel 自动生成列，int）**：冲锋自爆开关（0=默认站桩，1=放卡后立即向前冲锋并释放原占位格，遇敌/到路尽头/被打死时原地自爆）；配套手写解析 `CreatureInfoBeanPartial.IsChargeAttack()`。

> **`CreatureInfoBean.details`（Excel 自动生成列 `details[language_1]`，long）**：生物详情描述（攻击方式说明）文本 id，值=生物自身 id；配套自动属性 `details_language`（`GetTextById(CreatureInfoCfg.fileName, details, 1)` 取语言表 content_1 语种列，带 LanguageCache）。仅 id 1001~7004 的 30 个生物已配 12 语种；0/空=详情面板隐藏说明区块。消费方：`UIViewCreatureCardDetails.SetRenmark`。

> **`CreatureInfoBean.show_attribute`（Excel 自动生成列，string）**：展示属性列表，逗号分隔 `CreatureAttributeTypeEnum` 枚举值（如 `1,3,4,6`=HP/DR/ATK/ASPD）；**同一配置同时控制三处**——卡片详情面板显示项（`UIViewCreatureCardDetails.SetAttribute`）、献祭加点界面可加项（`UICreatureAddAttribute.InitItems`）、创建随机加点池（`CreatureAttributeBean.AddRandomAttributeForCreate`）。配套手写解析 `CreatureInfoBeanPartial.GetShowAttributeList()`（懒解析缓存，空/解析失败兜底默认 HP/DR/ATK/ASPD）。当前配置：烂泥/毒液史莱姆（3003/3004）配 `4`（仅攻击力）、守护史莱姆（3001）配 `1,3`（仅 HP/DR，无攻击模式纯肉盾）、魔王物种行（id 1-7，creature_type=0 创建角色）配 `4,5,2,11`（ATK/MSPD/MP/MPF），其余全配 `1,3,4,6`。

> **`CreatureNpcBean.SetNpcInfoForEditor`（手写 `Assets/Scripts/Bean/Game/CreatureNpcBean.cs`，`#if UNITY_EDITOR` 编辑器专用）**：注入 npcInfo 编辑副本，供 NPC创建编辑器窗口（`游戏/NPC创建编辑`）预览未保存/编辑中的 NPC——`npcInfo` getter 懒查 `NpcInfoCfg.GetItemData(npcId)`，未保存的新 id 会 LogError 返回 null，已有 id 返回的是 Cfg 缓存原值而非编辑副本，编辑器装配 CreatureBean 预览时必须注入。

> **`UserStoryBean`（手写 `Assets/Scripts/Bean/Game/UserStoryBean.cs`，仿 UserUnlockBean 拆档模式）**：用户故事演出数据存档——`dicPlayedStory`（`Dictionary<long,long>`，key=StoryInfo.id、value=播放完成时间戳 Ticks；字典而非列表，事件多了查询仍 O(1)）+ `IsStoryPlayed/MarkStoryPlayed/GetDicPlayedStory` 懒加载；已拆分为独立存档 `UserStory_{slot}`（`UserDataService` 加载/保存/删除时与 UserUnlock 等同管线注入落盘），经 `UserDataBean.userStoryData`（[JsonIgnore]）+ `GetUserStoryData()` 访问（故事演出系统 story-system 使用）。

> **`UserAscendDetailsBean` 进阶计时**（手写 `Assets/Scripts/Bean/Game/UserAscendBean.cs`）：开始时写入本地 `startTimeTicks` 并托管 `creatureData`。有效进度由实际经过的秒数（负值按 0）加上 `extraProgress` 算出，暂停和离线期间照常计时。无效起点在修正前显示 0 进度；`GameDataHandler.HandleForAscendData` 每秒调用 `CheckAndFixTimeRollback()`，发现无效或晚于当前时间的起点会重置为当前时间、保留魔晶加速秒数并存档。完成与进度条统一读取 `IsComplete()` / `GetProgressNormalized()`，缺少托管生物时无法完成。

> **`FightTypeChallengeHundredInfoBean` / `FightTypeChallengeHundredInfoBeanPartial`（2026-09 新增自动生成对，Bean 禁改）**：`excel_fight_type_challenge_hundred_info[战斗-挑战100勇士]` 配置对（一行=一个挑战配置、`difficulty_levels` 声明适配难度可多选，当前 28 行=征服全部进攻敌人 14普通+14BOSS；本表多值列统一 `,` 分隔，与征服表 `&` 各自独立）。Partial 手写扩展：`GetEnemyIdList`/`GetRandomEnemyId`（enemy_ids 池，生成 100 只怪每只独立随机）、`GetDifficultyLevelList`/`IsMatchDifficulty`（世界最高已解锁难度在 difficulty_levels 列内才可抽中本行）、`GetRandomFightScene`/`GetRandomRoadNum`/`GetRandomRoadLength`（后两者走框架层 `RandomUtil.GetRandomIntByRangeString` 解析 "x" 或 "x-y" 区间——**该方法为本次新增，位于 git submodule `Assets/FrameWork` 内，改动在子模块内提交**）、`IsBossChallenge`（challenge_type==1，BOSS 挑战通关宝箱奖励翻倍）、**逐难度对齐取值**（强度/掉晶/箱晶/稀有度/经验/声望六列为 string：单值=全难度共用，或与难度列表等长逗号分隔、按冻结难度取对齐档，不在列钳到最近档）：`GetIntensityRate(difficulty)`（≤0 按 1）/`GetDropCrystal(difficulty)`/`GetRewardExp(difficulty)`/`GetRewardEquipRarity(difficulty)`（≤0 按 1）/`GetRandomRewardCrystal(difficulty)`（对齐档元素仍 x 或 x-y）/`GetRewardReputation(difficulty)`（通关声望，≤0 不发放，受研究 ChallengeHundredReputationReward(100200011) 门控；**`reward_reputation` 字段暂在 Partial**——仿 pre_data 先例，重新生成 Entity 后删除临时字段）；Cfg 扩展 `GetMatchRows(unlockDifficultyMax)`/`GetRandomRow(unlockDifficultyMax, bossRate)`（**两段随机**：先按 bossRate 百分数判定普通/BOSS，再在命中类型行内等概率随机，命中类型无匹配落回另一类型，全无匹配返回 null，调用方落回原随机）/`GetMaxDifficultyLevel()`（2026-10 新增：扫描全部行 `difficulty_levels` 取最高，供传送门详情弹窗未解锁预览）。

> **`FightBeanForChallengeHundred`（手写 `Assets/Scripts/Bean/Game/FightBeanForChallengeHundred.cs`，FightBean 子类）**：挑战100勇士战斗数据——冻结配置行 `fightTypeChallengeHundredInfo`（由 `gameWorldInfoRandomData.challengeHundredRowId` 取回）、`gameWorldInfoRandomData`、常量 `AttackCreatureNum=100`、固定单关（`figthNumMax=1`）；`InitData` 读冻结道路数量/长度与冻结战斗场景（`gameWorldInfoRandomData.GetFightSceneId(difficultyLevel, false)`，同世界重新挑战场地固定）；`InitFightAttackData` 把 100 只怪在 `attack_show_time` 内**分桶均匀随机**排程（每桶随机一个时刻、每只独立抽 enemy_ids、携带配置行强度倍率 `intensityRate`——本模式强度自配，不叠加终焉议会强度议案）。与 `FightBeanForConquer`/`FightBeanForInfinite` 一样覆写 `FightBean.GetGameWorldInfoRandomData()` 返回本 Bean 的 `gameWorldInfoRandomData`（UI 侧 Quick/0速/2倍速门控统一取该虚方法）。

> **`GameWorldInfoRandomBean` 挑战100勇士字段（手写于 `Assets/Scripts/Bean/MVC/Game/GameWorldInfoBeanPartial.cs`，2026-10 独立难度）**：`listChallengeHundredRandom`（`List<GameWorldChallengeHundredRandomBean>`：逐难度预生成的配置行 id/道路/战斗场景/3箱奖励/奖励签名，1~已解锁最高100勇士难度）/ `challengeHundredRowId`（**当前活动难度**的冻结配置行 id，0=未冻结）。奖励列表和装备池签名随各难度数据保存。生成入口 `SetGameFightTypeRandom` 头部按 `UserUnlockBean.GetUnlockChallengeHundredShowRate()` 概率判定（上限取 `GetUnlockChallengeHundredDifficultyLevel`，命中但当前最高已解锁100勇士难度无匹配配置行则落回原随机）；命中后抽配置行**两段判定**——先按 `GetUnlockChallengeHundredBossRate()`（基础10+研究 `ChallengeHundredBossRate`(100300009)等级×10，满级4级=50）判定普通/BOSS，再在命中类型行内等概率随机。`SetRandomDataForChallengeHundred` 按难度逐档预生成（最高难度用传入行）并 `SetDifficultyLevel(最高)`；`SetDifficultyLevel` 的 ChallengeHundred 分支同步活动字段；`GetChallengeHundredRandom(D)`/`GetChallengeHundredReward(D)`/`IsChallengeHundredBossChallenge(D)` 按难度取数据（列表缺该档且已解锁时由 `CreateChallengeHundredRandomByLevel` 懒补齐并冻结，修复研究新解锁难度后气泡无奖励/切难度不生效）。无尽侧对应 `GetInfiniteDifficultyRandom(D)`（只补道路数据）。

> **`RewardSelectBean` 挑战100勇士改造（手写 `Assets/Scripts/Bean/Game/RewardSelectBean.cs`）**：新增 `isAutoOpenFirstBox` 字段（默认 true=征服行为：首箱保底自动开不占次数；false=手动开全部箱——挑战100勇士 3箱3抽用，`GameFightLogicChallengeHundred` 通关领奖时置 false）与静态 `CreateRewardListForChallengeHundred(challengeHundredInfo, difficultyLevel)`（固定 3 箱：装备池空→3 箱全魔晶，否则 3 箱全装备、稀有度/魔晶按该难度取档）；原 `CreateItemEquip`/`CreateItemCrystal` 拆出核心方法 `CreateItemEquipCore`（稀有度/加点数/使用者类型已确定，生成不出装备时按 `getFallbackCrystalNum` 回调兜底魔晶）/`CreateItemCrystalCore`（数量已确定）供征服与挑战100勇士两模式复用。

> **`RewardSelectBean` 来源道具替换（2026-09-21，手写同上文件）**：`InitRewardList` 生成完基础奖励后调 `ReplaceCrystalSlotBySourceItem(conquerInfo, crystalSlotIndices)`——候选池 `GetConquerSourceItemPool()`=道具表 `source` 列含 `ItemSourceEnum.ConquerReward`(1) 且非装备的道具（`ItemsInfoBeanPartial.GetSourceList`/`HasSource`/`IsEquipType` 辅助，Mod 道具天然入池），池非空且有魔晶位时随机一个魔晶位替换为池内随机道具（数量1）；无候选/无魔晶位/测试模式不替换。`InitDataForReward` 采用预生成 baseReward 时先兜底清洗：配置已失效的道具（如来源道具所属 Mod 被移除）回退魔晶并 LogWarning。

> **`RewardSelectBean` 装备位规划（2026-09-22，手写同上文件）**：`InitRewardList` 先经 `PlanRewardSlotTypes(unlockCreatureModelIds)` 规划各位置类型——前 `createEquipNum`（默认1）个为保底装备位（首箱必得），装备池非空且还有魔晶位时**随机 1 个魔晶位升级为装备位**（隐藏装备箱，稀有度/魔王专属概率同保底位规则）；默认构成=**2 装备 + 2 魔晶**（装备池为空时 4 魔晶）。魔晶位索引随生成逐位记录到 `crystalSlotIndices`，`ReplaceCrystalSlotBySourceItem` 改吃该索引列表（不再按 `[createEquipNum, createItemNum)` 区间推算），保证来源道具只替换真实魔晶位。

> **`AttackModeInfoBeanPartial.GetLanceChargeConfig(out jumpTime, out jumpHeight, out chargeFxId, out landFxId)`（手写 Partial，2026-11 新增）**：解析攻击模块 `other_data` 的 `jump_time`/`jump_height`/`charge_fx`/`land_fx` 键（懒解析缓存；jumpTime 钳 0.2~0.8s、jumpHeight 钳 0~5、特效 id 0=不播放），供 `AttackModeChargeLanceKnight`（长枪骑士 BOSS 技能 102004）使用；与 `GetShieldCastConfig`/`GetSummonConfig`/`GetMultiHitConfig` 同套路。Bean 自动生成文件禁改，扩展只写 Partial。

> `FightSceneBean.IsEditorBattleTestScene()` 按 `name_res` 的直属目录 `EditorTests` 识别编辑器专用战斗场地，供测试加载和场景预览筛选使用。

> **场景改号**。手写分部 `FightSceneCfg.MigrateLegacySceneId` 供旧数据读取入口使用，映射 `30003 → 100001`、`30005 → 110001`、`30006 → 120001`。新存档和当前配置直接使用各自的场景 ID。

> **`FightSceneBean.depth_of_field`** 是 Excel 字符串列。手写分部的 `GetDepthOfFieldParams` 解析模式和 Bokeh 参数，空值对应 Bokeh、180 mm、光圈 12。`TryGetGaussianDepthOfField(out start, out end, out radius)` 为 Gaussian 读取远景起止深度（米）和最大模糊半径。椰影沙滩 140001/140002 共用 `mode:Gaussian&start:18&end:65&radius:0.8`。数值按 `InvariantCulture` 解析，须为有限值并满足 `0 ≤ start < end`、`0.5 ≤ radius ≤ 1.5`。仅当三项均有效时，场景加载才覆盖运行时 Volume 的 Gaussian 参数。

> **`FightSceneBean.camera_move_limit`（Excel 自动生成列，string）**：实际相机世界 X/Z 移动范围，格式 `x:min,max&z:min,max`，两轴均可省略。手写静态入口 `FightSceneBeanPartial.GetCameraMoveLimit(fightScene, out xLimit, out zLimit)` 统一处理 null/空配置/单轴缺失与非法值回退，默认 X=(3,8)、Z=(-4.5,-1)；竞技场 50001 配 `z:-4,-1`。`ControlForGameFight.ClampCameraTargetPosition` 按 CMFollow 偏移 X=0、Z=-8 换算成锚点限位，开场与移动共用。

> **`FightTypeInfiniteInfoBean.fight_scene_id`（Excel 自动生成列，long）** 指向 `FightScene.id`。`FightBeanForInfinite.InitData` 优先使用正数场地 ID，缺少配置或 ID 为非正数时才读取传送门原有的征服 BOSS 场地。世界 1 难度 2–10 均配置为天空石台 `60001`。

> `FightBeanForDoomCouncil` 在单路 7 格的战斗中为议员创建普通进攻波次。用 `FightAttackDetailsBean.npcCreatePosX` 按议员指定出生中心（世界 X=8.1），`CreatureHandler` 加上 ±0.25 的随机偏移后仍位于末格与关门之间。

### Bean 命名规范
> **挑战100勇士场地兼容（2026-11-07）**：`FightTypeChallengeHundredInfoBeanPartial.IsMatchFightScene(sceneId)` 复用逗号分隔场景池缓存校验正数 ID；`GameWorldInfoRandomBean.GetChallengeHundredFightSceneId` 对缺失/已移出配置池的旧场景重新选择并写回，仅迁移场地，不重建难度/道路/敌人配置/奖励快照。当前全部挑战行的场地为 50001（Embervault 竞技场）。

- 基础 Bean 后缀：`Bean`
- 部分数据 Bean：`BeanPartial`
- 配置数据 Bean：`InfoBean`

> **`AttackModeInfoBeanPartial.IsRegainSelf()`**：缓存 `other_data` 中的 `regain_self:1`。血甲回复模块用它确定是否只回复施法者，未配置时沿用传入的目标。勇者的自疗模块 `500008` 启用此配置。

## 约束

- Bean 类保持纯数据结构，不包含业务逻辑
- 需要序列化的 Bean 使用 `[Serializable]` 标记
- Bean 字段使用公共属性或字段，便于 JSON 序列化
- 按文件头的 `AUTO-GENERATED-DO-NOT-EDIT` 标记识别生成文件。带标记的配置 Bean 在对应的 Partial 扩展，手写运行时 Bean 可直接维护
