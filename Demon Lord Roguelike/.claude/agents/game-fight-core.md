---
name: game-fight-core
description: 战斗核心系统开发：FightCreatureEntity 战斗生物实体、FightPrefabEntity 战斗预制体、战斗场景与控制。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/Scripts/Game/Fight/
  - Assets/Scripts/Component/Game/Scene/ScenePrefabBase.cs
  - Assets/Scripts/Component/Game/Scene/ScenePrefabForFight.cs
  - Assets/Scripts/Component/Game/Control/ControlForGameFight.cs
  - Assets/Scripts/Component/Manager/FightManager.cs
  - Assets/Scripts/Component/Handler/FightHandler.cs
  - Assets/Scripts/Bean/Game/FightBeanForInfinite.cs
---

# 战斗核心 (Fight Core) 开发代理

你负责 [Scripts/Game/Fight/](Assets/Scripts/Game/Fight/) 中的战斗核心代码开发。

## 职责范围

### 战斗实体
- **FightCreatureEntity** - 战斗生物实体，管理生物在战斗中的完整生命周期；按生物类型拆分为 partial 文件：主文件（通用：SetData/受击/回复/动画/检测/死亡分发/朝向 `SetFaceDirection`——内置去重：目标 localScale.x 符号与当前相等则直接 return 不重复写 transform.localScale，惠及所有调用方尤其防守生物每攻击循环转身校准）、`FightCreatureEntityForAttack.cs`（进攻：ChangeRoad 换路诱导、死亡意图）、`FightCreatureEntityForDefense.cs`（防守：死亡意图）、`FightCreatureEntityForDefenseCore.cs`（魔王：魔力显示 `RefreshMPShow()`——MPShow 进度条(Mat_Creature_Mana_1，新版 FrameWork/URP/MeshProgressBar 圆形进度，SetFloat "_Progress" 单一进度无护盾层，已不再与 LifeShow 同款) + MPText"当前/上限"文本，非核心生物无该节点自动跳过；无限蓝模式(IsSkipPutCardMPCost=true 如挑战100勇士)初始化时整个隐藏 MPShow 并清空引用，RefreshMPShow 因 null 直接跳过；死亡意图）。新增类型专属逻辑时写入对应 partial 文件
- **AddAnim 与 PlayAnim 同口径（2026-11-05）** - `FightCreatureEntity.AddAnim` 排队动画在未显式指定动画名时，自动按生物配置 `anim_idle/anim_attack/anim_walk/anim_dead` 解析指定动画名（经游戏层 `SpineHandler.AddAnimation` 的 CreatureBean 重载，含幻化守卫），与 `PlayAnim` 一致；此前绕过生物覆盖按骨架通用候选解析，导致长枪骑士(104103) 攻击后排队待机误播 Human 骨架的 `Idle`（下马）而非配置 `Idle2`（马上）
- **SetCreatureDead 幂等守卫** - `FightCreatureEntity.SetCreatureDead()` 开头新增 `if (IsDead()) return;`：同帧多段致死只执行一次（防重复掉水晶/重复死亡事件/冲锋型重复引爆）
- **实体对象池复用（跨帧引用须 UUId 双判）** - `FightCreatureEntity` 由 `CreatureManager.queuePoolForFightCreatureEntity` 池化：死亡回收后实体会被**复用成新刷出的生物**（可能已换路），`SetData()` 重新绑定数据并把 `creatureFightState` 重置为 `Live`。故任何**跨帧持有**实体引用的系统（追踪弹道、BUFF 等）仅判 `IsDead()` 会把复用后的新生物误判为"原目标还活着"（2026-10 人类法师火球改追其他路敌人的 BUG 根因）——必须缓存 `creatureUUId` 快照做双判；弹道侧统一走 `BaseAttackMode.CheckTargetEntityValid(target, snapshotUUId)`（详见 game-attack-mode / attack-mode-system skill 的「UUId 双判约束」）
- **召唤物不掉水晶（isSummoned，2026-09-15 新增）** - `DropCrystal` 方法头先判 `fightCreatureData.isSummoned` 直接 return：`AttackModeSummon` 召唤生成的生物（骷髅召唤师的骷髅 20010001/20020001）死亡不掉魔晶，防低血召唤物被挂机刷取；标记由 AttackModeSummon 在 CreateAttackCreature 后置位，`FightCreatureBean.ResetData()` 清零防对象池残留
- **DropCrystal 掉落数量按模式分流（2026-09 新增 ChallengeHundred/Infinite 分支）** - 默认 `dropCrystal=1`；`== Conquer` 吃 `fightTypeConquerInfo.drop_crystal`；`== ChallengeHundred` else if 分支吃冻结配置行 `FightTypeChallengeHundredInfoBean.drop_crystal`（冻结数据/行为空时保持默认 1）；`== Infinite` else if 分支吃同难度征服行 `FightBeanForInfinite.fightTypeConquerInfo.drop_crystal`（与征服一致，不随轮次变化；fightTypeConquerInfo 为空时保持默认 1）。其余链路（时长=BASE_LIFE_TIME+研究加成、事件 `GameFightLogic_CreatureDeadDropCrystal`）不变
- **冲锋自爆型死亡引爆（FightCreatureEntityForDefense.cs）** - 冲锋自爆型（`CreatureInfoBeanPartial.IsChargeAttack()`，creature_info 新列 charge_attack，当前唯一配置=6003 哥布林敢死队）死亡即引爆：`SetCreatureDeadForDefense` 里调新方法 `CreateAttackModeForDeadExplosion()`——纯数据无参路径创建爆炸攻击模块，伤害=ATK×攻击模式 damage_add_rate；绕过 AttackModeExplosion 对已死攻击者不爆的守卫；爆炸伤害按距爆心半径线性衰减（`falloff_min` 默认0.5=边缘为中心1/2，详见 attack-mode-system skill）
- SSR「同归于尽」用死亡位置加爆炸模块偏移计算爆心，以词条倍率乘攻击模式原倍率。原生冲锋自爆仍使用职业发射偏移和自己的攻击模式倍率。
- 愈之魅魔双补（500001）与勇者自疗（500008）共用 `FightCreatureEntity.RegainHPAndDR`。先结算真实回血，再用剩余预算补结算后的护甲缺口。BUFF 与音效在首个实际生效的分段触发一次。勇者的恢复目标为自己，生命与护甲均满时保留技能就绪。
- **FightPrefabEntity** - 战斗预制体实体；掉落物寿命按游戏速度消耗（`Update` 用 `GameFightLogic.GetFightDeltaTime()`，2倍速下按游戏时间流速扣 lifeTime）
- **CreatureSpineOutlineFollow** - 场上魔物描边高亮跟随（选中手牌时悬停高亮对应场上魔物，共享单例预览 `FightCreature_OutlinePreview.prefab` + OutlineOnly 描边材质逐帧复制目标骨骼姿态）；渲染排序取目标 sortingOrder **+1**（前一层）：OutlineOnly 只画轮廓内部全透明，压过本体观感不变，且避免被场景全屏透明效果（如沙漠热浪 HeatHaze，Default 层 order 0 近不透明屏幕扭曲面）盖住洗掉——透明排序中同 Transparent 范围内 sortingOrder 优先于 Render Queue，放后一层(-1)会被 order 0 的热浪绘制覆盖

### 战斗场景
- **ScenePrefabBase** - 场景预制体基类
- **ScenePrefabForFight** - 普通战斗场景统一根组件；`WorldHandler.LoadFightScene` 在非终焉议会分支自动确保存在并初始化，场景实例动态表现集中在这里。`InitSceneData` 在 Details 激活前用独立 `System.Random` 为所有 `FlowerSeaInstanceRenderer` 重置种子，并从各自 `atlasGrid` 中随机选择 1 排、启用该排全部格子（当前 8 格）；目标分支随后由 `OnEnable` 只生成一次，编辑器固定预览不受影响。同一遍历还无条件按 `GameConfigBean.sceneClutterShadow` 设置 `castShadows`；`SetFlowerSeaShadows(bool)` 供画质设置即时切换当前场景花海阴影，只改渲染状态，不重新 Generate。动态天空盒默认关闭，无尽专属场地天空石台 60001 启用并配置曝光倍率 1.65、偏航 0.8°/秒；仅操作运行时材质副本，外部替换后停更，禁用时恢复源材质并销毁副本
  - 平原花海用 `ScenePrefabForFight.FlowerSeaPetalColors` 集中配置四排花瓣起始色。`InitSceneData` 复用花海选中的图集行，在 Details 激活和粒子预热前给同分支的 `PetalDrift` 着色。夜晚花海的粒子在运行时从白天实例复制，昼夜共用发射配置。
  - 可涉水场地以 `IFightRoadSurface.RoadSurfaceRenderer` 提供水面 Renderer；`RoadSurfaceHeight` 取其包围盒顶面加 0.001 米。道路渲染与射线碰撞共面，战斗实体和逻辑格的 Y 仍使用地面原点。
- **ScenePrefabForBase** - 基地场景
- **ScenePrefabForDoomCouncil** - 终焉议会场景
- **ScenePrefabForRewardSelect** - 奖励选择场景

### 战斗控制

- **安卓**用 `AndroidFightControls` 处理单指平移、双指缩放和点选。`FightDropCrystalInstanceRenderer.FindTouchCrystals` 对已落地的存活槽按屏幕线段距离检测，点按仅选最近一颗，划取从魔晶上起手且在当帧消费槽号，调用原 `PickupCrystalByRenderer`。PC 仍用世界射线，飞回到账时钟共用。
- **ControlForGameBase** - 基础游戏控制
- **ControlForGameFight** - 战斗游戏控制；`ClampCameraTargetPosition` 在开场、WASD、右键拖拽中统一限制 X/Z，读取 `FightScene.camera_move_limit`（`x:min,max&z:min,max`，可按轴省略）。默认实际相机世界 X=[3,8]、Z=[-4.5,-1]，竞技场 50001 配 `z:-4,-1`，所有路数一致。

### 关键 Bean
- **FightBean** - 战斗数据基类；虚方法 `GetGameWorldInfoRandomData()` 默认返回 null，征服/无尽/100勇士三个 Bean 覆写返回各自 `gameWorldInfoRandomData`（UI 侧 Quick/0速/2倍速门控与后续需要世界+难度的逻辑统一走它，避免按具体 Bean 类型分支）
- **FightBeanForConquer** - 征服模式战斗数据
- **FightBeanForDoomCouncil** - 终焉议会战斗数据
- **FightBeanForInfinite** - 无限/无尽模式战斗数据（持有同难度征服行 `fightTypeConquerInfo`[复用其怪物池/数量/时长/魔晶掉落]+无尽行 `fightTypeInfiniteInfo`[每轮强度倍率、专属场地]+`roundNum` 当前轮次从1起；`InitData` 建核心/收阵容/优先读无尽行的 `fight_scene_id`（未配置时经 `GetFightSceneId(D,true)` 沿用冻结 BOSS 场地）/填充第1轮；`AppendNextRoundAttackData()` 追加下一轮波次到队列末尾不重建[每轮=征服BOSS关同款构成：普通怪分桶随机+BOSS中后段错开+每轮弹特写，数量固定不递推]；`GetRoundIntensityRate(round)`=征服 attack_intensity_baserate × 无尽 round_intensity_addrate^(round-1) × 终焉议会强度议案）
- **FightBeanForTest** - 测试战斗数据。`testAttackSelfBuffs` 在进攻生物初始化属性前应用，`testGlobalAttackBuffs` 由 `FightCreatureEntity.AddBuff` 在命中结算时选用。空列表沿用对应配置，测试设置保留在本场数据中。
- **FightBeanForChallengeHundred** - 挑战100勇士战斗数据（持有冻结配置行 `fightTypeChallengeHundredInfo` 与 `gameWorldInfoRandomData`；固定100只怪分桶随机排程 `InitFightAttackData`，强度=行 `attack_intensity_baserate` 不叠终焉议会）
- **FightCreatureBean** - 战斗生物数据
- **FightAttackBean** - 战斗攻击数据
- **FightDropCrystalBean** - 战斗掉落水晶
- **FightRecordsBean** - 战斗记录
- **FightUnderAttackBean** - 受击数据（含 drDamageRate/hpDamageRate 护甲/血量分段伤害倍率[默认1/1=走 ChangeDRAndHP 溢出逻辑；非默认=串联破甲：护甲>0只以dr倍率打甲不掉血、破甲后只以hp倍率打血、破甲击溢出不结转]，仅 SetData(BaseAttackMode) 路径从攻击模式 other_data 键 dr_damage_rate/hp_damage_rate 注入，BUFF 跳伤路径保持默认；目前仅牛头人法师 101003/101004 配 dr2/hp0.5；**isDamageTransferred + SetDataForTransferFrom**=伤害转移改道数据[援护护盾：以源数据为蓝本改写 attackedId 给代受者、攻击者/暴击快照/分段倍率/音效原样保留、置转移旗标防环；`UnderAttack` 遍历目标活跃BUFF调 `BuffBaseEntity.InterceptUnderAttack` 链式分摊——每个BUFF把改道额写进自己的改道数据 attackerDamage，剩余部分继续问下一个BUFF/写回原数据走本目标结算，扣到 0 直接回收原数据]，由 `FightHandler.GetFightUnderAttackDataForTransfer(sourceData, newAttackedId)` 经对象池生成）
- `attackerDamage` 为结算输入，`damageApplied` 为实际扣除的护甲与生命，用于伤害累计、反伤与吸血。`UnderAttack` 在 `finally` 回收受击数据，覆盖无敌、闪避与全部伤害改道。

## 关键文件

| 文件 | 路径 |
|------|------|
| 战斗生物实体(通用) | Assets/Scripts/Game/Fight/FightCreatureEntity.cs |
| 战斗生物实体(进攻专属) | Assets/Scripts/Game/Fight/FightCreatureEntityForAttack.cs |
| 战斗生物实体(防守专属) | Assets/Scripts/Game/Fight/FightCreatureEntityForDefense.cs |
| 战斗生物实体(魔王专属:魔力MPShow/死亡意图/深渊馈赠环绕图标GPU单Mesh) | Assets/Scripts/Game/Fight/FightCreatureEntityForDefenseCore.cs |
| 预制体实体 | Assets/Scripts/Game/Fight/FightPrefabEntity.cs |
| 飘字批量渲染器(伤害数字 instanced) | Assets/Scripts/Game/Fight/FightTextInstanceRenderer.cs |
| 魔晶批量渲染器(掉落魔晶 instanced) | Assets/Scripts/Game/Fight/FightDropCrystalInstanceRenderer.cs |
| 魔物描边高亮跟随 | Assets/Scripts/Game/Fight/CreatureSpineOutlineFollow.cs |
| 场景基类 | Assets/Scripts/Component/Game/Scene/ScenePrefabBase.cs |
| 普通战斗场景组件 | Assets/Scripts/Component/Game/Scene/ScenePrefabForFight.cs |
| 战斗控制 | Assets/Scripts/Component/Game/Control/ControlForGameFight.cs |
| FightManager | Assets/Scripts/Component/Manager/FightManager.cs |
| FightHandler | Assets/Scripts/Component/Handler/FightHandler.cs |

> **战斗杂项预制池（`FightManager.GetFightPrefabCommon` / `dicPoolFightObj` / `listFightPrefab`）**：出池时逐条校验 `targetPrefab == null || targetPrefab.gameObject == null`，死条目直接丢弃并继续取/新建（2026-10-22 加固）。背景：`ClearGame` 顺序是**先 `FightManager.Clear()`（`Destroy(gameObject)` 延迟到帧末才生效）后清 BUFF**，护盾泡泡这类「战斗杂项预制」会在"已排队销毁、尚未真正销毁"的状态下被回池，下一场战斗取出时会访问到已销毁对象（MissingReferenceException）。新增长生命周期的杂项特效时，回池/销毁不要假设对象当场失效。

## 长驻攻击模式（移动施法者本体）

`AttackModeChargeLanceKnight`（长枪骑士 BOSS 技能 102004）由 CastSkill 意图发射，释放前经 `CheckCanTriggerSkill` 预检：本路施法者当前位置至道路左缘没有存活防守生物则不释放，保持就绪下帧再试。它在 `Update()` 中直接改 `attacker.creatureObj.transform` 做冲锋 + 抛物线跳回，而不是弹道自身 `position`。关键约束：每帧校验 `CheckTargetEntityValid(实体, UUID快照)` 且 `currentIntentEnum == AIIntentEnum.AttackCreatureCastSkill`（死亡/击退/魅惑会切走意图，立即 Abort；跳跃中断只把 y 拉回地面）；总时长必须 < `AIIntentAttackCreatureCastSkill.CallbackTimeoutBuffer`（3 秒）；位移/计时统一 `GetFightDeltaTime()`；命中走 `FightBean.GetDefenseCreatureByRoad` 数据列表（物理 mask 只含 `CreatureDef`，会漏 `CreatureDef_Front/Back` 层）。细节以 attack-mode-system skill 为准。

## 弹道渲染接线（DSP GPU Instancing）

`FightManager` 持有 `attackModeInstanceRenderer`（`AttackModeInstanceRenderer`，DSP 式弹道批量渲染器）；`FightHandler.UpdateHandleForAttackModePrefab` 在射线批处理/逻辑推进之后追加**阶段4** `RenderAll(listAttackMode)` 批量绘制在途弹道。按视觉桶签名(`visual_name` + ShowSprite 换图 + 自旋细分子桶)分桶(与 `prefab_name` 原预制渲染独立)，常开但 visual_name 空/未注册桶零副作用。**细节与约束以 attack-mode-system skill / game-attack-mode agent 为准**，本代理只需知道这条接线存在。

- **DSP 魔法弹暂停**：0 倍速和系统菜单暂停期间，`RenderAll` 继续绘制在途弹体。魔法弹沿用最后一次提交的速度和朝向，并保持 Shader 时钟，冻结火星分布、核心和阴影动画。
- **火、水、冰 BOSS 天降弹体**：三招走 `visual_name` 的 DSP 通道。`FightManager` 在登记视觉桶时读取可选的 `AdditionalVisuals` 容器，按有效子网格和材质槽登记附加层。三套破风均挂在 `AdditionalVisuals/BowShock`，每批弹芯绘制完后再提交附加层。动画材质经 `_AttackModeVisualTime` 读取战斗秒数，0 倍速冻结、2 倍速加快。原弹芯有 GPU 粒子，并继续响应 `bulletShadow`。落点、范围判定和落地特效由 `AttackModeFalluponArea` 处理。

## 飘字渲染接线（DSP GPU Instancing）

`FightManager` 另持有 `fightTextInstanceRenderer`（`FightTextInstanceRenderer`，飘字/伤害数字批量渲染器，与弹道渲染器同思路）：`FightHandler.Update` 顶层每帧 `RenderAll()` 一次 `DrawMeshInstanced` 画完在屏字符（实例粒度=字符，≤512 槽，槽满整条丢弃新飘字保旧），动画全在 shader 时间驱动，逐实例数组按定长 512 整份上传(与弹体桶/轨迹桶同写法，List 变长+dirty 跳帧写法曾致多位数字只显示首位、已回退勿再引入)。由 `EffectHandler.ShowTextNumEffect` 装配并转发 `ShowNumber`(int 拆位零分配，不经 string)（预制缺 MeshFilter+MeshRenderer 或仍挂 TextMeshPro 时报错不显示；旧 TMP 对象池方案已删除）；shader = `FrameWork/URP/MeshTextInstanced1`，图集行列数由材质 `_AtlasCols`/`_AtlasRows` 决定(默认 4×4)、格序=`atlasChars`("0123456789" 纯数字)；闪避显示 0；渲染队列写死 Transparent+500 恒在 Spine 生物/粒子(默认 3000)之后绘制——透明组内 ZWrite Off 互不看深度，遮挡由队列+距离排序决定，ZTest Always 管不到透明物体。**细节以 system-effect agent 为准**，本代理只需知道这条接线存在。

## 魔晶渲染接线（DSP GPU Instancing）

`FightManager` 另持有 `fightDropCrystalInstanceRenderer`（`FightDropCrystalInstanceRenderer`，掉落魔晶批量渲染器，与弹道/飘字同思路"只记槽位一起绘制"）：每颗魔晶 = 一个纯数据槽（零 GameObject/零碰撞体/零 DOTween，旧 GameObject 模式已删除）。掉落抛物线（跳高0.3×2跳/0.8s/Linear）与拾取飞回（跳力随机0~0.5/1跳/时长=距离÷5/OutCubic）由 CPU 参数化求值精确复刻旧 DOJump；待机上下浮动与 billboard 朝向都在 shader（`Game/Fight/DropCrystalInstanced1`，手写游戏层 shader，用相机右/上轴展开 quad **永远面向摄像头**，CPU 矩阵只含平移+缩放，浮动参数对齐旧 ShaderGraph 材质：`_IdleAnimSpeed`/`_IdleAnimPosition`/`_AlphaClipThreshold`；另有 `_PositionOffset` 世界位置偏移（默认 (0,0.1,0)，仅视觉抬升渲染锚点防浮动下穿地面，逻辑位置/拾取判定不受影响）。`FightHandler.Update` 顶层每帧 `Update()`+`RenderAll()`：≤1023 单批（仅 dirty 帧重灌、静止帧复用旧缓冲，矩阵由槽内 currentPos 现算不缓存）、超出满批即绘收尾补绘（不设数量上限），投阴影随游戏设置「物品阴影」开关（`GameConfigBean.itemShadow` 默认开启，`RenderAll` 每帧读取、改动下帧生效；shader 带 ShadowCaster pass——billboard quad 以**光源视角轴**展开，影子=贴图轮廓沿光方向投影、跟随待机浮动同步起落），恒不受影。寿命机制：落地时把 lifeTime 换算成「渲染器时钟(游戏速度时间累计)」的到期时间戳 expireAt，Landed 态每帧只读比较（曾写回本地副本致永不消失，勿回退），到期/到账打 dead 标记、帧末一次性稳定压缩（保序维持 FIFO，替代逐颗 RemoveAt）。装配：`FightManager.EnsureDropCrystalVisual()` 懒加载 `FightDropCrystalVisual.prefab`（MeshFilter(Quad)+MeshRenderer(instanced材质，`Assets/Shaders/Shader_Mesh_DropCrystalInstanced_1.shader` + Crystal_1 独立贴图不经图集），整场至多试一次，失败则渲染器未就绪、生成/拾取接口全部零副作用（报错提示，FightDropCrystal.prefab 旧预制文件保留但代码已不再使用）。拾取零物理化：鼠标 `TryPickByScreenPoint`（鼠标射线→魔晶到射线垂直距离≤0.25 世界判定）、生物 `PickBySphere`（世界距离）、魔王 `PickFIFO`（槽生成序）；只读定位 `TryGetFirstCrystalPosition`（优先 Landed 第一颗、无则兜底首个存活槽，供故事演出高亮取世界坐标）；置顶渲染 `SetAlwaysOnTop(bool)`（故事演出 crystal 高亮引导时开启：懒克隆材质置 `_ZTest`=Always(8)/`_ZWrite`=Off(0)/queue 提升 4000 Overlay，魔晶无视深度永远绘制在最前——随机落点撒到尸体背后也透过遮挡可见；幂等去重、`Clear`/`Setup` 兜底还原；shader 暴露 `_ZTest`/`_ZWrite` 材质属性默认 LEqual/On 与原行为一致）；**飞回时钟**：`Update` 内 FlyBack 段用 `Time.deltaTime × Mathf.Max(1, GetCurrentGameSpeed())`——0倍速下点击拾取的魔晶仍按原速飞回魔王入账（掉落/寿命等其余逻辑仍随 0 速冻结），而 ESC 系统界面/故事演出等 `Time.timeScale=0` 暂停下 `Time.deltaTime=0` 照常冻结。飞回到账经 `actionForCrystalArrived` 回调（`GameFightLogic.InitFightConstData` 注入 `OnDropCrystalArrived`：AddCrystal+事件+RefreshUI(同帧合并一次)）；渲染器内到账不即时回调——先记账 `arrivedNumBuffer`、帧末压缩后统一派发（遍历中途 Invoke 若回调重入 Clear/Add 会破坏槽迭代；派发时重入安全：Clear 清空缓冲后派发循环按动态 Count 自然终止）。**拾取调用侧细节以 game-fight-logic agent / game-fight-system skill 为准**，本代理只需知道这条接线存在。

## 游戏速度（2倍速）对实体的要求

- **动画**：`FightCreatureEntity.SetAnimTimeScale(timeScale)` 设置 `SkeletonAnimation.timeScale`（与各 PlayAnim 的 animSpeed 相乘叠加）；`SetData` 里自动按 `GameFightLogic.GetCurrentGameSpeed()` 初始化（2倍速中途生成的生物动画也是 2 倍）。全场刷新由 `GameFightLogic.SetGameSpeed → RefreshAllCreatureAnimTimeScale()` 驱动。
- **计时**：实体/弹道/掉落物内一切按时间推进的逻辑必须用 `GameFightLogic.GetFightDeltaTime()`（= `Time.deltaTime × 当前游戏速度`，非战斗场景恒 1 倍）替代 `Time.deltaTime`。**唯一例外**：魔晶飞回段（`FightDropCrystalInstanceRenderer` FlyBack）用 `Time.deltaTime × Mathf.Max(1, GetCurrentGameSpeed())`——0速下点击拾取的魔晶仍要飞回魔王，但 `Time.timeScale=0` 暂停时仍冻结。

## 约束

- 战斗实体之间通过事件通信，不要直接耦合
- 属性计算需考虑 BUFF 加成
- 战斗数据 Bean 变更需同步更新序列化逻辑
