---
name: game-buff
description: BUFF系统开发：属性/瞬时/条件/周期(无限)/周期(有限)5种BUFF实体类型 + 7种前置条件 + 5种堆叠策略；BuffEventDispatcher事件分发、ModifierPipeline属性修改管线、深渊馈赠等级替换。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/Scripts/Game/Buff/
  - Assets/Scripts/Game/Attribute/AttributeModifier.cs
  - Assets/Scripts/Component/Handler/BuffHandler.cs
  - Assets/Scripts/Component/Manager/BuffManager.cs
  - Assets/Scripts/Bean/Game/BuffBean.cs
  - Assets/Scripts/Utils/BuffUtil.cs
  - Assets/Scripts/Bean/Game/BuffEntityBean.cs
  - Assets/Scripts/Bean/MVC/Game/BuffInfoBean.cs
  - Assets/Scripts/Bean/MVC/Game/BuffInfoBeanPartial.cs
  - Assets/Scripts/Bean/MVC/Game/BuffPreInfoBean.cs
---

# BUFF 系统 (Buff System) 开发代理

你负责 `Assets/Scripts/Game/Buff/` 中的 BUFF 系统开发，包括属性管线、堆叠策略、事件分发与前置条件。

## 职责范围

### BUFF 实体类型体系
```
BuffBaseEntity                              # 抽象基类
├── BuffEntityAttribute                     # 属性BUFF（实现 IAttributeModifierSource）
│   ├── BuffEntityAttributeAttackTime       # 改攻击前摇/动画时间（独立通道，不走管线）
│   │   └── BuffEntityAttributeAttackTimeSingleTarget  # 单体定向攻速BUFF：随机锁定一只防守生物攻速翻倍(攻击时间×0.5)（曾用于馈赠「急性子」，现役无配置、机制留存）
│   ├── BuffEntityAttributeSingleTarget    # 单体定向属性BUFF：随机锁定一只防守生物 ATK/HP/DR 翻倍（曾用于馈赠「大力出奇迹/膘肥体壮/钢铁憨憨」，现役无配置、机制留存）
│   ├── BuffEntityAttributeDynamicRate     # 动态率属性BUFF基类：加成率运行时算(GetDynamicRate)非配置写死，仅走 PercentAdd
│   │   ├── BuffEntityAttributeScaleByDefenseCount  # 通用功能类：属性%随"当前场上存活防守魔物数N"缩放，率=(N-1)×每只率(曾用于馈赠「都是兄弟」，现役无配置、可复用)
│   │   ├── BuffEntityAttributeScaleByKillCount     # 通用功能类(兼 IBuffSingleTarget)：选取时随机锁定一只防守生物，属性%随"该只自身累计击杀敌人数"缩放，率=该只killNum×每只率(曾用于馈赠「杀红了眼」，现役无配置、可复用)
│   │   └── BuffEntityAttributeDecayByAllyCount     # 通用功能类：属性%随"当前场上存活防守魔物数N"反向衰减，率=基础率-每友方衰减率×(N-1)、下限0(trigger_value复用为衰减百分点:50=每友方-50%,因扭蛋isRandom整数化0.5会归零)；现役用于R稀有度BUFF「独行者A-D」(11001300001~04,各+ATK/ASPD/DR/HP 300%)
│   ├── BuffEntityAttributeMulti            # 多属性BUFF：一次随机率同时改多个属性(class_entity_data "ATK:1|HP:-1"=ATK+率/HP等量负率)，实现"一增益、对应属性等比减益"；扭蛋R级双刃(狂战士/快枪手/铜墙铁壁/大块头 A/B/C)。纯属性BUFF走烘焙路径
│   └── BuffEntityAttributeDurationByApplierATK  # 动态时长属性BUFF：持续时间=trigger_time+施加者实时ATK×0.1(常量DurationAddPerATK)，重写GetTriggerTimeForUpdate，离场/死亡沿用最后快照；烂泥史莱姆3003「粘液减速」1000200001(400001触碰挂MSPD-40%，基础1.1s+ATK加成)
├── BuffEntityBaseHPChange                  # 周期改血（按目标最大HP%）：value+目标最大HP×rate，正回负扣；子类Area=范围版；持续回血12000100001
├── BuffEntityBaseHPChangeByApplierATK      # 周期掉血（按施加者实时ATK）：伤害=施加者当前ATK×|rate|+value，施加者不在场/死亡跳过本次；火骷髅法师「烧伤」1000500001（攻击模式201003命中50%挂，3秒×3次，rate=-0.5）、毒液史莱姆3004「中毒」1000400001（400002触碰100%挂，1秒×10次，rate=-0.2=史莱姆ATK20%/跳）
├── BuffEntityInstant                       # 瞬时触发（SetData后isValid=false）
│   ├── BuffEntityInstantCloneDefenseCreature      # 深渊馈赠「增殖」
│   ├── BuffEntityInstantRewardMoreItem            # 深渊馈赠「奖励多多」
│   └── BuffEntityInstantRewardMoreSelect          # 深渊馈赠「再来一瓶」
├── BuffEntityConditional                   # 条件触发（UpdateBuffTime只增总时长）
│   ├── BuffEntityConditionalAttack         # 攻击/受击事件触发自定义 AttackMode
│   ├── BuffEntityConditionalAttackAgain    # 登记一次追加攻击，由 AI 在有合法目标时独立发射
│   ├── BuffEntityConditionalThorns         # 荆棘反伤(SSR稀有度「荆棘之躯」:受击时实际扣除的血甲×rate反弹给攻击者,上限自身当前HP;反伤走UnderAttack管线,重写EventForUnderAttack自做归属过滤)
│   ├── BuffEntityConditionalLifeSteal      # 伤害吸血(SSR稀有度「吸一吸」:自身造伤×rate转自身HP,走RegainHP正式治疗路径;BUFF来源伤害(反伤/再攻击)同样触发,AOE每目标各触发)
│   ├── BuffEntityConditionalInvincible     # 上场无敌(SSR稀有度「真男人」:挂上即无敌trigger_value秒(5~10)、color_body染金,到期清旗标移除;驱动FightCreatureBean.isInvincible,SetData/ClearData/UpdateBuffTime三处自理旗标与刷新颜色)
│   ├── BuffEntityConditionalShieldTransfer # 伤害转移护盾(大盾战士BOSS「援护护盾」2000700001:目标按比例承伤——受击时经 BuffBaseEntity.InterceptUnderAttack 通用钩子被 FightCreatureEntity.UnderAttack 在无敌/闪避/暴击前链式询问,按 damageTransferRate 拆分剩余伤害,转移部分改道给施加者(BOSS)走完整管线(暴击代受端单次判定、不吃命中DEBUFF、统计/跳字/击杀自然归属代受者),剩余部分目标自己继续结算(比例1=零承伤,现配0.5=只改道一半、目标自己吃一半);状态(代受者UUID=applierCreatureUUId、比例、泡泡)全部只存本类,生物数据上无标记,破碎后(StartBreak)当帧起拦截返回0;到期模式照Invincible(trigger_value=9秒);视觉=Effect_ShieldBubble_1罩体+能量连线合一预制（连线=子节点Line，EffectShieldBubble子功能统一驱动，enabledLink开关；目标胸口→BOSS胸口脉冲流向代受者）走战斗杂项预制通道(FightManager.GetFightPrefabCommon+dicPoolFightObj按路径分桶缓存池,回调须赋pathAsstes才能回池;非EffectBase不走GetEffect管线),挂目标子节点跟随罩体、连线两端点由BUFF每帧喂SetLinkEndpoints,受击同闪PlayHitFlash、存续期最后1/5才SetLifetimePercent渐进消融(上限AgingDissolveMax=0.5不裁没,起始点AgingStartPercent=0.8)、到期/施加者死亡PlayBreak(罩溶解推满+线淡出)后回池,外部清理(ClearData)直接回池;施加者死亡立即破碎目标当帧恢复承伤;堆叠必须配Ignore(Refresh不重置timeUpdateTotal会语义错误、多实例会让同一份伤害被重复分摊);class_entity_data="泡泡特效ID,基础半径[,伤害转移比例]"(半径×目标GetBodySizeScale,正球球心抬升半径高度贴地;第三项0~1可省略=1全额改道))
│   ├── BuffEntityConditionalAttribute      # 属性变化时触发
│   ├── BuffEntityConditionalDead           # 自身死亡结束时触发
│   ├── BuffEntityConditionalDeadAttack     # 死亡时以持有者攻击快照创建爆炸，伤害读取词条倍率
│   ├── BuffEntityConditionalDeadRebirth    # 死亡时重生（一次性，触发后自删、最多二连爆；落点=isPositionReleased?死亡地点:原格——冲锋自爆型死亡地点重生并立即再次冲锋；落点被占且非自身时放弃重生但BUFF照耗）
│   ├── BuffEntityConditionalDeadAreaHPChange / DeadAreaDRChange  # 以死者上限计量，为死亡点半径2内友军恢复10%～50%；统计归属真实受疗者
│   ├── BuffEntityConditionalDeadCreateCrystal                    # 死亡时必掉，配置 1～10 内独立随机魔晶价值
│   ├── BuffEntityConditionalAddDropCrystal                       # 死亡掉落水晶时叠加
│   ├── BuffEntityConditionalCreateCrystal                        # 生成水晶
│   └── BuffEntityConditionalDemonLordMPRegain                    # 给魔王(防守核心)回复魔力(SR稀有度「左膀右臂」击杀1个/「舍己为王」累计承伤100,回复trigger_value点(10~20),ChangeMP钳制上限+RefreshMPShow)
├── BuffEntityPeriodic                      # 周期性触发（无次数）
│   ├── BuffEntityPeriodicAttackAgain       # 周期性再攻击
│   ├── BuffEntityPeriodicAttackMultiInstant # 周期性多次瞬时攻击（深渊馈赠「闪电」落雷：BUFF只管触发→快照全场敌人→不放回抽N个主目标(一轮内主目标互不重复，敌人少于雷数只发同等数量；溅射不受限)→每道雷在可配置窗口内独立随机释放时刻并按时间排序，待发列表只存UUID、到点重新解析(死亡/失效跳过)，UpdateBuffTime用while补齐所有到期雷；每道雷=发射 AttackModeInstantAreaThunder，中心伤害=max(1,魔王实时ATK×trigger_value)且CRT=0，半径2、hit_max=0范围内全部命中，按距离从中心衰减至falloff_min倍(当前0.2=攻击力10%)保底1；class_entity_data="次数,攻击模块ID[,释放窗口秒数]"(默认0.5,当前均配0.5)；馈赠「闪电」3000300001~005 → 攻击模块300031~300035，等级只增加雷数）
│   ├── BuffEntityPeriodicAttackRoad       # 周期性随机道路冲撞（深渊馈赠「失控的矿车」：随机选 N 条道路各从最左端驶出 1 辆矿车沿路向右碾压；车数>路数时每路先各 1 辆、多出随机重复分配，同路第 2 辆起 0.5 秒间隔错开(UpdateBuffTime 驱动批次队列)；伤害=魔王实时ATK×trigger_value(当前0.5) 发车时注入、CRT=0，所有被撞目标固定同额（不递减）；class_entity_data="车数,攻击模块ID"；馈赠 2000003001~005 → BUFF 3000400001~005 → 5 级共用攻击模块 300041=AttackModeRangedPiercingRoad）
│   ├── BuffEntityPeriodicAttackBoomerang  # 周期性回旋镖（深渊馈赠「死亡回旋」：从魔王位置+CreatureInfo.attack_start_position偏移发射回旋镖，锁定点=目标位置(高度取魔王发射点高度)；不放回抽目标，一轮内多镖目标互不重复、敌人少于镖数只发同等数量；第1镖立即发射，后续0.2秒间隔队列发射；去返程每次命中均为固定注入伤害(当前=魔王攻击力×0.25)、不递减，越过目标一格后返回魔王身边；速度曲线=时间参数化：去程前半程全速后半程线性减速至0(折返点静止)、返程从0匀加速至ReturnMaxSpeedRate(1.5)倍；弹体自旋=-720度/秒绕Z轴(InitAttackModeShow写spinSpeed/spinAxis走DSP自旋子桶，每发随机相位)；class_entity_data="镖数,攻击模块ID"；馈赠 2000004001~005 → BUFF 3000500001~005 → 5 级共用攻击模块 300051=AttackModeRangedBoomerang）
│   ├── BuffEntityPeriodicAttackBounceAxe  # 周期性弹跳斧头（深渊馈赠「跳跳斧」：目标=随机一排的最远敌人(按 roadIndex 分组、同路 x 降序)，不放回抽取(随机路取最远,首目标互不重复,敌人少于斧数只扔同等数量)；第1斧立即+后续0.2秒间隔队列发射；伤害=魔王实时ATK×trigger_value 注入、CRT=0；弹跳/追踪/按初始伤害线性递减(每次减少`hit_decay_step`配置比例、最低`hit_min_rate`配置比例且至少1)由 AttackModeRangedArcBounce 处理，弹跳次数经 StartAttack 前写 bounceMax 注入；class_entity_data="斧数,攻击模块ID,弹跳次数"（现配各级=5：首发+弹跳5次=单把斧最多命中6个目标）；馈赠 2000005001~005 → BUFF 3000600001~005 → 5 级共用攻击模块 300061=AttackModeRangedArcBounce，弹跳半径配在其 collider_area_size 第1项）
│   ├── BuffEntityPeriodicAttackOrbit      # 常驻环绕书本（深渊馈赠「知识的力量」：随机选 1 只最前排(x 最大)存活魔物为宿主，环绕 N 本书(半径0.75、高度取魔王位置+攻击起始偏移、转速Lv1~5=0.6/1.2/1.8/2.4/3弧度/秒、均分角)；宿主死亡/有更前排魔物→改选(并列随机1只、并列不换防抖动)，无己方魔物→全销毁、有再生成；书本=常驻攻击模块 AttackModeOrbit 不自毁、触碰命中每只书对同一敌人0.5秒冷却、伤害=魔王实时ATK×trigger_value(0.4)命中瞬间取、CRT=0；关卡切换被回收→整套重建；trigger_time=9999 周期触发永不发生；class_entity_data="书本数,攻击模块ID,转速"；馈赠 2000006001~005 → BUFF 3000700001~005 → 5 级共用攻击模块 300071=AttackModeOrbit）
│   ├── BuffEntityPeriodicAttackRebound    # 常驻回弹菱块维持（深渊馈赠「回弹菱块」：每 trigger_time(1秒) 自检——本BUFF发射且仍存活(isValid)的菱块不足 class_entity_data[0] 颗即补足，满编无事；菱块=永久弹(不销毁、不累积、总数恒定=弹数)，关卡切换被 ClearAttackModePrefab 清掉后自动补回，升级替换/清空时 ClearData 销毁全部存量弹；发射=魔王位置+攻击起始偏移，前向锥 ±75° 随机角，无敌人也照常发射；伤害=魔王实时ATK×trigger_value(1)注入(保底1)、CRT=0；反弹(±5°偏转)/同目标1秒冷却由 AttackModeRangedRebound 处理，弹速按级配在攻击模块行 speed_move=4~8；class_entity_data="弹数,攻击模块ID"；馈赠 2000007001~005 → BUFF 3000800001~005 → 攻击模块 300081~300085=AttackModeRangedRebound，视觉 AttackModeVisual_Pingpang_1，图标 ui_abyssalblessing_pingpang）
│   ├── BuffEntityPeriodicAttackShockwave  # 周期性冲击波（深渊馈赠「第六次冲击」：每 trigger_time(10秒) 从魔王位置+CreatureInfo攻击起始偏移(+攻击模块start_pos_offset)处发出一道圆环冲击波 AttackModeShockwaveRing，半径扩张至覆盖整条道路(最大半径=道路右缘+余量−圆心x，攻击模块按当场路长计算)，扫到的敌人受伤害并被击退0.5(交 AI 击退意图 StartKnockback：方向固定 +x 沿道路向后推、固定0.2s推完、攻击循环打断、结束回闲置重索敌)；伤害=魔王实时ATK×trigger_value(0.1~0.3)发射时注入(保底1)、CRT=0，场上无敌人本轮不触发；class_entity_data="攻击模块ID"；馈赠 2000008001~005 → BUFF 3001100001~005 → 5 级共用攻击模块 300091=AttackModeShockwaveRing，视觉 Effect_Shockwave_1(1700001,配在攻击模块表300091 effect_hit列) 走 EffectHandler.ShowEnduringSingletonEffect(全局单例通道,SingletonEffectParam multiplier 同步半径/时长)，图标 ui_abyssalblessing_boom）
│   ├── BuffEntityPeriodicAttackFireBottle  # 周期地形火焰瓶（深渊馈赠「瓶装炼狱火」：每 trigger_time(10秒) 快照存活敌人不放回抽 N 个主目标(同轮不重复、敌人少于瓶数只丢同等数量)、第1瓶立即+0.2秒间隔连发；每瓶=发射 AttackModeRangedArcGround 抛物线飞向固定落点不追踪(飞行段弹体自旋-720°/s绕-Z轴)，落地燃放半径1.2地形火焰持续5秒每1秒跳伤；伤害=魔王实时ATK×trigger_value(0.2)、CRT=0、不递减(多片叠加多次跳伤)，无敌人不触发；class_entity_data="瓶数,攻击模块ID"；馈赠 2000009001~005 → BUFF 3001200001~005 → 共用攻击模块 300101=AttackModeRangedArcGround，视觉 AttackModeVisual_FireBottle_1+燃烧段 ShowEnduringSingletonEffect(effect_hit=1800001)(Effect_FloorFire_1)，图标 ui_abyssalblessing_fire）
│   └── BuffEntityPeriodicPickupCrystal     # 周期性拾取水晶
└── BuffEntityPecurrent                     # 周期性触发（有次数 = trigger_num）
```

### BUFF 前置条件
```
BuffBasePreEntity (含 BuffPreEventRole 用于事件归属过滤)
├── BuffPreEntityForAttackDamage           # 累计造成伤害   EventRole=Attacker
├── BuffPreEntityForUnderAttackDamage      # 累计受到伤害   EventRole=Attacked
├── BuffPreEntityForHPRateLess             # HP 低于百分比 EventRole=Attacked
├── BuffPreEntityForKillNum                # 击杀数量       EventRole=None
├── BuffPreEntityForRegainHPReceived       # 累计被治疗HP   EventRole=Attacked (走 RegainHP 事件)
├── BuffPreEntityForRegainHPCast           # 累计施放治疗HP EventRole=Attacker (走 RegainHP 事件)
└── BuffPreEntityForOnFieldTime            # 在场存活时间秒 EventRole=None (纯时间驱动,读timeUpdateTotal,仅Gaming状态累积)
```
> 时间驱动条件配套实体 `BuffEntityConditionalAttributeTime`(继承 BuffEntityConditionalAttribute)：UpdateBuffTime 未达标逐帧调 HandleForEvent 跨阈值刷属性；class_entity_events 留空。

### 扭蛋/稀有度 BUFF 分档规则（buff_type 11/12/13）
稀有度 BUFF 池按稀有度分三档，每档对「效果性质」有硬约束。`BuffUtil.CreateRandomRarityBuff` 按 `buff_type` 从完整奖池抽取，效果分档由配置指定。
```
R  (11) 纯属性 BUFF        —— 常驻数值加/减益、无触发条件；类 BuffEntityAttribute / 多属性双刃 BuffEntityAttributeMulti
                              可用属性 HP/DR/ATK/ASPD/MSPD/CRT/CDMG/EVA/RCD/CMP（CRT/EVA/CDMG rate走Flat；CDMG为暴击伤害倍率加成,基础1.5,如6001哥布林刺客经BUFF 2000500001 rate0.5→2.0=暴击伤害+100%；ASPD 的 rate 按 CreatureUtil.ASPD_POINT_PER_FREQUENCY_RATE 换算成点数走Flat(20点=100%攻速)，因生物基础ASPD恒为0、百分比通道恒无效；另有MP/MPR/MPF魔法向）
                              多属性双刃(BuffEntityAttributeMulti): class_entity_data "属性:倍率|属性:倍率"(如 ATK:1|HP:-1),各属性率=trigger_value_rate×倍率共享同一次随机(ATK+30%⇒HP-30%);纯属性→走烘焙,IsBuffEntityAttributeOnly 判定;id 段 11 0007~0010 0000X
                              注意:无 HPRegeneration 生命回复属性(实际枚举 index11=MPF魔法回复),游戏无被动回血刻
SR (12) 条件/周期被动触发   —— 累计伤害/受击/击杀/血量阈值/累计治疗/在场时间或按周期触发；
                              类 BuffEntityConditional*(非死亡,含时间驱动 BuffEntityConditionalAttributeTime)/Periodic*/Pecurrent，条件走 pre_info+BuffPreEntityFor*
SSR(13) 特殊类             —— 死亡重生/死亡反击/死亡区域治疗/克隆增殖/生成改变水晶掉落/荆棘反伤/伤害吸血/上场无敌等质变效果；
                              类 BuffEntityConditionalDead*/BuffEntityInstant*/BuffEntityConditionalThorns/LifeSteal/Invincible 等
高稀有度累积低档：SSR生物=R+SR+SSR各1、SR生物=R+SR各1（RandomRarityBuffForCreate 逐级授予）
```
> 详细分档表与设计自检见 buff-system SKILL「扭蛋/稀有度 BUFF 分档设计规则」，为单一真实源。

现役数值和追加攻击的战斗判定见 BUFF 系统指南的「稀有度 BUFF 生成工具」。低血量计算使用含独行者等动态加成的生命上限，并排除低血条件自身。手动撤下友军也刷新独行者。负 ASPD 保留至攻击频率公式。

- SSR「策反死者」（13001000001）通过 `BuffEntityConditionalSummonSkeletons` 处理持有者击杀事件，在败者所在路生成固定数量的友方骷髅战士。整批共用死者最终生命上限、攻击力和移速作为基础值，每只独立抽 X 轴出生偏移。
- SSR「震撼到场」（13001100001）通过 `BuffEntityConditionalDeploymentKnockback` 处理 `GameFightLogic_PutCard`，正前方同路三格内的敌人均使用该词条固定的击退距离。BUFF 事件分发的回调为 `EventForPlayerPutCard(UIViewCreatureCardItem)`。
- 两条的 `{Value}` 均为词条获得时抽定的 1～3，运行时读实例数值。震撼到场的固定前方范围走 `ApplyFixedEffectText` 的 `{ForwardRange}`。

### 堆叠策略 BuffStackMode (BuffInfoBean.stack_mode)
```
0 Refresh           刷新次数/计时+施加者，不叠层（默认）
1 Stack             stackCount+1（受 stack_max 限制），变化时刷属性
2 Independent       完全独立实例，分别计时（多源 DOT）
3 Ignore            完全忽略新BUFF
4 ReplaceStrongest  仅当新 trigger_value 更大时替换旧实例
```

### 属性修改管线 (AttributeModifier.cs)
```
ModifierChannel: Flat → PercentAdd → PercentMul → Override
公式: v = (base + flatSum) * (1 + pctAddSum) * pctMulProduct  (Override时强覆盖取最高priority)
IAttributeModifierSource: BUFF/装备/天赋等实现该接口参与管线
```

### 事件分发 (BuffEventBinding.cs)
```
BuffEventDispatcher.dicBindings  # 事件名 → IBuffEventBinding 字典
默认已注册:
  GameFightLogic_UnderAttack_Dead       → EventForUnderAttackDead
  GameFightLogic_UnderAttack            → EventForUnderAttack（含前置 EventRole 过滤）
  GameFightLogic_RegainHP               → EventForRegainHP（回血事件,借用FightUnderAttackBean;含前置 EventRole 过滤,仅真实回血>0派发）
  GameFightLogic_CreatureDeadDropCrystal→ EventForCreatureDeadDropCrystal
  GameFightLogic_CreatureDeadStart      → EventForCreatureDeadStart
  GameFightLogic_CreatureDeadEnd        → EventForCreatureDeadEnd
新增事件：dicBindings 加一行 + BuffBaseEntity 加 virtual 方法，无需改基类 switch
```

### 关键文件

| 文件 | 路径 |
|------|------|
| BUFF 基类 | Assets/Scripts/Game/Buff/BuffEntity/BuffBaseEntity.cs |
| 事件分发 | Assets/Scripts/Game/Buff/BuffEventBinding.cs（IBuffEventBinding 接口已抽到 Interface/） |
| 属性修改管线 | Assets/Scripts/Game/Attribute/AttributeModifier.cs（**通用属性管线，已移出 Buff/**；含 IAttributeModifierSource 接口，BUFF/装备/天赋共用，非 BUFF 专属） |
| BUFF接口 | Assets/Scripts/Game/Buff/Interface/（IBuffSingleTarget 单体定向 / IBuffEventBinding 事件绑定，均以 IBuff 打头） |
| HP/DR 共享基类 | Assets/Scripts/Game/Buff/BuffEntity/BuffEntityBase*Change*.cs |
| 前置条件基类 | Assets/Scripts/Game/Buff/BuffPre/BuffBasePreEntity.cs |
| BuffHandler | Assets/Scripts/Component/Handler/BuffHandler.cs |
| BuffManager | Assets/Scripts/Component/Manager/BuffManager.cs |
| BuffBean | Assets/Scripts/Bean/Game/BuffBean.cs（`CreateRandomWithFloor` 按强度继承并重随机，`ClassUtil.DeepCopy` 使用无参构造复制字段，JSON 反序列化使用带 ID 的构造） |
| 稀有度 BUFF 生成工具 | Assets/Scripts/Utils/BuffUtil.cs（`CreateRandomRarityBuff`/`CreateAscendRarityBuff`/`GetRarityBuffType`/`GetCreatureAscendBuffChances` 进阶概率展示） |
| BuffEntityBean | Assets/Scripts/Bean/Game/BuffEntityBean.cs |
| BuffInfoBean | Assets/Scripts/Bean/MVC/Game/BuffInfoBean.cs（自动生成，禁改） |
| BuffInfoBean 扩展 | Assets/Scripts/Bean/MVC/Game/BuffInfoBeanPartial.cs（含 BuffStackMode 枚举） |
| BUFF 快速配置编辑器 | Assets/Editor/BuffEditorWindow.cs（.List/.Edit/.Preview/.Save partial）+ Assets/Editor/BuffEditorSchema.cs；菜单 `游戏/BUFF快速编辑`，非 Play 直读 Excel、结构化填参、文案/数值预览、删除引用保护、保存后重导并核验 JSON。新增实体数据格式或特殊数值单位时同步维护 schema |

## 约束

- 新增 BUFF 类型选择正确的基类（Attribute/Instant/Conditional/Periodic/Pecurrent）
- 属性 BUFF 必须实现 `CollectModifiers`，由 `ModifierPipeline.Apply` 统一计算；不再直接累乘
- 属性类型使用 `CreatureAttributeTypeEnum` 枚举；`CRT`/`EVA`/`CDMG` 的 rate 走 Flat（其值本身是百分比/倍率加成）
- 前置条件以 `BuffPreEntityFor` 开头命名，**必须重写 `GetEventRole()`**，否则会被 UnderAttack 事件错误过滤
- 条件 BUFF 通过 `BuffInfoBean.class_entity_events` 声明事件名（必须在 `BuffEventDispatcher.dicBindings` 已注册）
- 事件订阅/注销由基类 `SetData`/`ClearData` 自动调用 `BuffEventDispatcher.Register/Unregister` 完成，子类不要手动订阅
- 修改 BUFF 配置字段时改 `BuffInfoBean.cs` 是禁止的（自动生成），所有扩展逻辑写在 `BuffInfoBeanPartial.cs`
- BUFF 池化复用：`ClearData` 内会注销事件并置空 `buffEntityData`；事件回调需用 `isValid` + null 守卫
- Instant 类型识别走 `BuffInfoBean.IsInstantBuffEntity()`（基于 Type 继承检查，按实例缓存），**不要用类名前缀判断**
- 深渊馈赠等级BUFF：通过 `buff_parent_id` + `buff_level` 实现替换升级；新增时 `BuffHandler.AddAbyssalBlessing` 会自动移除旧等级；**必须在防守核心创建后调用**（战斗中或 `GameFightLogic.PreGameForAfterCreateDefenseCore` 钩子），此前调用 `LogWarning` 跳过不添加
- 死亡流程：`RemoveFightCreatureBuffs` 前应先 `TriggerEvent(GameFightLogic_CreatureDeadEnd)`，让 `BuffEntityConditionalDead` 有机会完成触发。**事件顺序契约（2026-08 恢复的重要回归修复）**：`AIIntentCreatureDead.IntentUpdate` 现为**先 `TriggerEvent(GameFightLogic_CreatureDeadEnd)` 再 `RemoveFightCreatureEntity`**——2026-05-24 曾被误翻转为先移除，BUFF 先被 `RemoveFightCreatureBuffs` 清掉收不到事件，导致 BuffEntityConditionalDead 全系（DeadRebirth 重生/死亡爆发/死亡掉水晶/死亡范围伤害等）失效，本次已恢复事件先行；动态数量 BUFF（都是兄弟/独行者等按 IsDead() 过滤计数）不受影响
- DeadRebirth 重生（`BuffEntityConditionalDeadRebirth.cs`）：普通生物取原格，冲锋已释放占位时取死亡格。落点仍被其他生物占用时放弃。`DeadEnd` 先记录重生请求，`AIIntentCreatureDead` 在所有监听者结束后替换实体，旧 UUID 的 BUFF 在新实体挂载前清理。旧实体回收识别已有存活替换者，保留新实体其余 BUFF，卡片保持 Fighting。
- 重生卡片 CD 同步修复（既有 BUG 修复，改动在 `CreatureHandler`）：旧实体的 `RemoveFightCreatureEntity` 现在只在「场上已无该 UUID 存活实体」时才把卡片置 Rest 进 CD——重生替换场景新实体在场，卡片保持 Fighting 不进 CD，根治"重生后卡片照进CD、CD结束可再放同UUID生物导致 DictionaryList.Add 静默失败生成幽灵实体（不可命中/清场泄漏）"的缺陷
- BUFF 自然到期（`isValid=false`）由 `BuffHandler.UpdateForActivieBuffs` 移除时会触发 `Buff_FightCreatureChange`（参数为移除前取出的 applier/target UUID）→ `EventForBuffFightCreatureChange` 自动 `RefreshBaseAttribute()+RefreshBodyColor()`，无需 BUFF 自理视图刷新（2026-08 修复；此前到期静默移除导致减速/中毒变色永久残留）
- 添加 BUFF 必须经过 `BuffHandler.AddFightCreatureBuff`（处理 createRate、stacking、事件通知），不要直接写 `manager.dicFightCreatureBuffsActivie`
- 攻击时间修正走专用通道 `BuffHandler.ChangeAttackTimeDataForBuff`（看 `BuffEntityAttributeAttackTime`），不接入属性管线；该方法除生物自身战斗BUFF外，还扫描深渊馈赠池中实现 `IBuffSingleTarget` 的攻速BUFF，按锁定 `SingleTargetCreatureUUId` 单体生效
- 单体定向深渊馈赠（随机一只防守生物 ATK/HP/DR/攻速 翻倍）：`BuffEntityAttributeSingleTarget`/`BuffEntityAttributeAttackTimeSingleTarget` 实现 `IBuffSingleTarget`（`SetData` 随机锁定一只防守生物 UUID）；属性类在 `FightCreatureBean.CollectFromBuffList`、攻速类在 `ChangeAttackTimeDataForBuff` 按 `SingleTargetCreatureUUId` 过滤。**复制魔物(增殖 `BuffEntityInstantCloneDefenseCreature`)不继承单体定向**：克隆体是新 UUID 不匹配锁定 UUID，只继承全体性馈赠(靠 trigger_creature_type)。随机锁定走 `FightBean.GetRandomDefenseCreatureUUId()`(fightData 实例方法)；卡片展示用 `AbyssalBlessingUtil.IsAbyssalBlessingTargetCreature`(`Assets/Scripts/Utils/`) 统一判定口径。**只改运行时 dicAttribute/攻击时间，绝不改 `dlDefenseCreatureData` 里 CreatureBean 的 creatureAttribute（与存档共享引用，会污染存档）**。详见 abyssal-blessing-system SKILL
- 动态率属性BUFF（馈赠侧曾用于都是兄弟/杀红了眼、现役无配置；稀有度BUFF侧现役「独行者」）：抽象基类 `BuffEntityAttributeDynamicRate : BuffEntityAttribute` 重写 `CollectModifiers`+`ChangeData` 用 `GetDynamicRate()` 替代配置固定 `trigger_value_rate`（默认走 PercentAdd，用于 ATK/DR/HP；**ASPD 例外**=按 CreatureUtil.ASPD_POINT_PER_FREQUENCY_RATE 换算成点数走 Flat，与普通属性 BUFF 同口径）；子类为**通用功能类**（按缩放来源命名、不绑馈赠名，可被其它同功能馈赠复用）：`BuffEntityAttributeScaleByDefenseCount`(属性随"当前场上存活防守魔物数"缩放，rate=(N-1)×rate，曾用于都是兄弟) / `BuffEntityAttributeScaleByKillCount`(属性随"本局累计击杀数"缩放，rate=`fightRecordsData.totalKillNumForDef`×rate，曾用于杀红了眼) / `BuffEntityAttributeDecayByAllyCount`(属性随"当前场上存活防守魔物数"反向衰减，rate=基础率-每友方衰减率×(N-1)下限0，现役R稀有度BUFF「独行者A-D」11001300001~04；trigger_value 复用为衰减百分点50=每友方-50%，因 BuffBean isRandom 对 trigger_value 整数化 RoundToInt(0.5)=0 会丢衰减系数)。rate 变化需重算 `dicAttribute` 才生效（事件驱动）：防守魔物死亡由 `GameFightLogic.EventForGameFightLogicCreatureDeadStart` 立即广播 `RefreshAllDefenseCreatureAttribute()`，非防守单位保留 `DeadEnd` 重算，全部单位仍由 `DeadEnd` 安排结算检测。手动撤下防守魔物也会按守卫刷新；魔物放置/增殖由 `CreatureHandler.CreateDefenseCreatureEntity` 末尾**推送新事件** `EventsInfo.GameFightLogic_DefenseCreatureCreate`（参数 FightCreatureEntity）→ `GameFightLogic.EventForDefenseCreatureCreate` 监听后广播（CreatureHandler 只生成、推事件，重算职责归 GameFightLogic）。守卫**双路 O(1) 缓存 Or**：`BuffHandler.HasDynamicRateAbyssalBlessing()`（馈赠池含动态率BUFF，`AddAbyssalBlessing` 置位、`ClearAbyssalBlessing` 复位）`||` `BuffHandler.HasDynamicRateCreatureBuff()`（场上生物带动态率BUFF，`AddFightCreatureBuff` 经收口方法 `CreateFightCreatureBuffEntity` 置位、`ClearFightCreatureBuff` 复位；独行者等稀有度动态率BUFF走此路），任一为 true 即广播，避免普通对局开销。详见 abyssal-blessing-system SKILL
- `BuffHandler.AddAbyssalBlessing` 末尾 `TriggerEvent(Buff_AbyssalBlessingChange)`，由 `GameFightLogic.EventForAbyssalBlessingChange` 监听并刷新防守核心 + 全部防守生物 `RefreshBaseAttribute`（事件驱动，BuffHandler 不直接刷新）：属性类馈赠只有重算 `dicAttribute` 才生效，征服「普通关→普通关」走 `ContinueNextLevelInSameScene` 保留现场不重算，若馈赠变化时不刷新会出现「普通关选了不生效、切BOSS关重载场景才生效」的BUG。改动馈赠添加链路勿删此事件触发
- 稀有度 BUFF 由 `BuffUtil` 统一处理。孕育与升阶药水使用 `CreateRandomRarityBuff(rarityEnum)`，从 R/SR/SSR 对应的完整 `buff_type` 池等概率抽取。魔物进阶使用 `CreateAscendRarityBuff(newRarity, materials)`，按同 ID 在素材新档位槽的份数占比抽取，`BuffBean.CreateRandomWithFloor` 以同 ID 最强素材为保底重抽数值。进阶缺少可继承词条或升到 UR/L 时只提升稀有度。
- `BuffBean.CreateRandomWithFloor(id, floorValue, floorValueRate, createRate=1f)`：沿用扭蛋整数闭区间随机口径，但随机下限抬到 `max(配置min, floor)`，保证重随机结果强度不低于素材；单属性 RCD/CMP 减免使用素材率为上界（专供魔物进阶继承素材 BUFF 重随机）
- `BuffBean.GetMaxRollFlags()` 返回触发值、百分比和整条满值标志。区间沿用生成时的整数和整数百分点口径，实际抽取值按浮点容差直接比较。整条须至少一个有效随机字段且所有随机字段都命中。召唤冷却（RCD）和耗魔（CMP）的减免百分比取最小端点，其余取上限。详情仅对整条满值的稀有度词条启用特效。
