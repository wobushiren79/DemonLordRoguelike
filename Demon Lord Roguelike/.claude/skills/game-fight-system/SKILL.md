---
name: game-fight-system
description: Demon Lord Roguelike 游戏的战斗系统(GameFight)开发指南。使用此SKILL当需要创建或修改战斗逻辑、战斗流程、战斗数据管理、战斗生物实体、战斗场景控制、战斗UI、战斗结算等，包括征服模式/无限模式/终焉议会/测试模式/挑战100勇士(ChallengeHundred)等战斗类型。注意：攻击弹道逻辑请使用 attack-mode-system skill，BUFF逻辑请使用 buff-system skill，AI逻辑请使用 ai-system skill。
watched_files:
  - Assets/Scripts/Game/Logic/
  - Assets/Scripts/Bean/Game/FightBean.cs
  - Assets/Scripts/Game/Fight/FightCreatureEntity.cs
  - Assets/Scripts/Game/Fight/FightCreatureEntityForAttack.cs
  - Assets/Scripts/Game/Fight/FightCreatureEntityForDefense.cs
  - Assets/Scripts/Game/Fight/FightCreatureEntityForDefenseCore.cs
  - Assets/Scripts/Game/Fight/FightPrefabEntity.cs
  - Assets/Scripts/Component/Handler/FightHandler.cs
  - Assets/Scripts/Component/Manager/FightManager.cs
  - Assets/Scripts/Component/Game/Control/ControlForGameFight.cs
  - Assets/Scripts/Component/UI/Game/FightMain/UIFightMain.cs
  - Assets/Scripts/Component/UI/Game/FightSettlement/UIFightSettlement.cs
  - Assets/Scripts/Component/Handler/CreatureHandler.cs
  - Assets/Scripts/Component/Manager/CreatureManager.cs
  - Assets/Scripts/Bean/Game/FightBeanForInfinite.cs
  - Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBeanPartial.cs
  - Assets/Editor/FightModeEditorTabInfinite.cs
  - Assets/Data/Excel/excel_fight_type_infinite_info[战斗-无尽模式].xlsx
  - Assets/Resources/JsonText/FightTypeInfiniteInfo.txt
---

# 战斗系统开发指南

## 核心架构

```
GameFightLogic          - 战斗逻辑基类（生命周期管理、场景加载、生物生成、游戏状态）
FightBean               - 战斗运行时数据（进攻/防守生物、核心生物、战斗记录）
FightCreatureEntity     - 战斗生物实体（Spine动画、受击/回复/死亡、血条、魔王魔力条MPShow）
                          按类型拆分partial：主文件通用 + ForAttack(进攻) + ForDefense(防守) + ForDefenseCore(魔王)
FightPrefabEntity       - 战斗预制实体（掉落魔力等场景物品；魔晶已改走 DSP 批量渲染，见「掉落水晶」节）
ScenePrefabForFight     - 普通战斗场景根组件（场景实例表现与生命周期；InitSceneData 在 Details 激活前随机花海种子和图集排、按 GameConfig 应用花海阴影；SetFlowerSeaShadows 供画质设置即时切换且不重新生成；动态天空盒默认关闭）
FightHandler            - 战斗处理器（攻击模块创建、预制管理、倒计时）
FightManager            - 战斗管理器（对象池：攻击模块、战斗预制、数据缓存）
ControlForGameFight     - 战斗场景输入控制
UIFightMain             - 战斗主界面
```

## 战斗类型体系

```
GameFightTypeEnum
├── Test            - 测试模式（GameFightLogicTest）
├── Infinite        - 无限模式（GameFightLogicInfinite）
├── Conquer         - 征服模式（GameFightLogicConquer）
├── DoomCouncil     - 终焉议会（GameFightLogicDoomCouncil）
└── ChallengeHundred - 是魔王就挑战100勇士（GameFightLogicChallengeHundred；枚举追加末尾保序列化兼容）
```

> **反射工厂自动接入**：`GameHandler.StartGameFight` 按 `"GameFightLogic" + gameFightType.GetEnumName()` 反射创建逻辑实例——新增模式只需「枚举末尾追加 + 新建同名 `GameFightLogic<枚举名>` 类」，工厂零改动。

> **挑战100勇士模式要点（ChallengeHundred，2026-09 新增；2026-10 独立难度）**：100勇士有独立难度链（`GetUnlockChallengeHundredDifficultyLevel`，难度1默认可用、2~10由研究解锁），传送门详情弹窗内可切换；`GameWorldInfoRandomBean.difficultyLevel`=所选/冻结的100勇士难度，每档预生成独立配置行/道路/奖励（`listChallengeHundredRandom`），通关领奖按本场难度取 `GetChallengeHundredReward(difficultyLevel)`。单关 100 只怪（`FightBeanForChallengeHundred.AttackCreatureNum=100`）在冻结配置行 `attack_show_time` 内分桶均匀随机出怪（每桶随机时刻，每只独立从行 `enemy_ids` 随机）；强度倍率=行 `GetIntensityRate(冻结难度)`（= `attack_intensity_baserate` 逐难度对齐取档，≤0按1；**不叠加终焉议会强度议案**，本模式强度自配）。道路数/长度/战斗场景/宝箱奖励在传送门生成时随出并冻结（预览=实领，场地同世界重新挑战固定，见 conquer-system / portal-system）。**challenge_type=1 为 BOSS挑战**：通关宝箱奖励翻倍（装备 3箱→6件、魔晶单箱数量 x2）。结算：胜利发阵容经验（行 `reward_exp` 按冻结难度取档）→ `UIFightSettlement` → Next → 全手动开箱（`isAutoOpenFirstBox=false`，无首箱保底，可开数=奖励总数：普通3/BOSS装备6）；失败直接返回基地；输赢结算消耗该传送门世界，**中途放弃保留世界**（不再重写 `ExitFightAndReturnToBase`，走基类退出）。**不发成就、无关卡间深渊馈赠；通关声望需解锁研究 `ChallengeHundredReputationReward`(100200011)，领奖结束按冻结难度 `reward_reputation`(逐难度对齐新列,当前值=难度等级) 发放**；魔王蓝量无限（重写 `IsSkipPutCardMPCost()=>true`，见「魔王魔力（MP）系统」）。配置表：`excel_fight_type_challenge_hundred_info[战斗-挑战100勇士].xlsx` → `FightTypeChallengeHundredInfoBean(Partial)`（一行一只怪，当前 28 行=征服全部进攻敌人 14普通+14BOSS；`reward_reputation` 字段暂在 Partial，重新生成 Entity 后删除）。

> **无尽/无限模式要点（Infinite，2026-09 重构）**：`FightBeanForInfinite` 持有同难度征服行 `fightTypeConquerInfo`（无尽复用其怪物池/数量/时长/魔晶掉落 `drop_crystal`）+ 无尽行 `fightTypeInfiniteInfo`（每轮强度倍率和专属场地，缺行时轮次乘区按 1 处理）+ `roundNum`（当前轮次从1起，无关卡语义，`figthNumMax=1`/`fightNum=1` 占位）。场地优先取无尽行 `fight_scene_id`，世界 1 难度 2–10 均为天空石台 `60001`。已有传送门进战斗时直接读取该配置，未配场地时经 `GetFightSceneId(difficultyLevel, true)` 沿用冻结的 BOSS 场地。**核心机制=进攻队列永不空，永不胜利**：基类虚钩子 `TryRefillNextAttackQueue()`（默认 false）两层接入 `UpdateGameForAttackCreate`/`QuickAdvanceAttackCreate`（①取波次返回 null 时先调它再重取；②每次出怪后队列已空立即补下一轮，消除队列真空窗口），无尽重写为 `AppendNextRoundAttackData()` 追加到队列末尾（不重建）并返 true；再加重写 `CheckGameEnd()` 屏蔽胜利判定只判魔王死亡——双重保险保证只有魔王死亡（失败）才结束。每轮构成=征服 BOSS 关同款：`attack_start_num` 只普通怪在 `attack_show_time` 内分桶随机 + `attack_boss_num` 只 BOSS 在 [50%,90%] 时刻错开 0.3s、首只携带 `bossShowNpcIds`（**每轮都弹 BOSS 特写**），数量固定不递推。强度=`GetRoundIntensityRate(round)`=征服行 `attack_intensity_baserate` × 无尽行 `round_intensity_addrate^(round-1)`（第1轮恒1）× 终焉议会强度议案。结算仅 `UIFightSettlement` 战绩排行榜，退出收尾（`ActionForUIFightSettlementExit`）：议案 EndGame 消耗钩子（`TriggerDoomCouncil(GameFightLogicEndGame)`，缺了会永久残留到后续战斗）→ **消耗该传送门世界 `ConsumeCurrentPortalWorld()`**（只移除这一条，下次打开传送门UI按缺口补生成新世界）→ `ClearAbyssalBlessing` → 还原阵容生物战斗状态 → `SaveUserData` → 回基地；**无经验/声望/成就/宝箱/领奖，不调 `RefillPortalRefreshNum`/`ClearPortalWorldInfoRandomData`**（那是"通关一次世界"语义，无尽无通关）。**中途放弃也消耗**：重写 `ExitFightAndReturnToBase()` 先消耗再造基类退出。配置表：`excel_fight_type_infinite_info[战斗-无尽模式].xlsx`（Sheet=FightTypeInfiniteInfo）→ `FightTypeInfiniteInfoBean(Partial)`：列 id/world_id/level（难度2~10，无难度1）/round_intensity_addrate/remark/`fight_scene_id`（long，0 或留空时回退），当前世界1难度2~10共9行（id 1000102~1000110，倍率 1.20→1.05 递减）；Partial：`Bean.GetRoundIntensityRate(round)`=倍率^(round-1)（非法≤0按1）、`Cfg.GetItemData(worldId, difficultyLevel)`/`Cfg.GetMaxLevel(worldId)`（供传送门详情弹窗展示未解锁预览）。编辑器=战斗模式编辑工具第三页签 `FightModeEditorTabInfinite`（行下拉+字段编辑+新增/删除/保存/导出Json，菜单：游戏/战斗模式编辑）。

## 战斗逻辑生命周期

同目录中，`GashaponMachineLogic` 的生成、入账及演出由[孕育系统](../gashapon-system/SKILL.md#改破蛋流程动画)独立管理。`GashaponEggView`、`GashaponShell`、`GashaponLight` 的补间和资源由该逻辑统一回收。

```csharp
public class GameFightLogic : BaseGameLogic
{
    // 1. 准备阶段：加载场景 -> 创建核心生物 -> (钩子:核心创建后) -> 开启控制 -> 打开UI -> StartGame
    //    -> 触发 EventsInfo.GameFightLogic_StartGame 事件(基类单点触发覆盖全部模式,无参数,通用挂钩;故事演出"首次进战斗"改挂卡片动画播完事件 UIFightMain_CardCreateAnimEnd)
    public override async void PreGame() { }
    
    // 2. 游戏更新：生物生成、生物更新、魔王魔力恢复、BUFF更新
    public override void UpdateGame() { }
    
    // 3. 游戏结束触发
    public override void EndGame() { }
    
    // 4. 清理：销毁生物、清理场景、回收资源(含战斗粒子 EffectHandler.ClearAllEffect() 统一入口=粒子实例+飘字+拖尾VFX——特效实例挂 DontDestroyOnLoad 的 EffectHandler 下,进奖励选择场景等不走 ClearWorldData 的路径必须显式清,否则残留播放)
    public override async Task ClearGame() { }
}
```

### 扩展战斗逻辑（以征服模式为例）

```csharp
public class GameFightLogicConquer : GameFightLogic
{
    // 加载场景后恢复上一关的防守生物
    public override async Task PreGameForAfterLoadFightScene() { }
    
    // 状态切换处理（重点：Settlement结算）
    public override void ChangeGameState(GameStateEnum gameState)
    {
        switch (gameState)
        {
            case GameStateEnum.Settlement:
                // 清理 -> 打开结算UI -> 下一关/深渊馈赠/返回基地
                break;
        }
    }
    
    // 开始下一关
    public void StartNextGame() { }
}
```

## 战斗数据结构

```csharp
public class FightBean
{
    public GameFightTypeEnum gameFightType;     // 战斗类型
    public float gameTime;                       // 游戏时间
    public float gameSpeed = 1;                  // 游戏速度
    public float gameSpeedBeforePause = 1;       // 0速暂停前的游戏速度（关闭0速时恢复到该速度）
    
    // 场景
    public int sceneRoadNum = 6;                 // 路线数量
    public int sceneRoadLength = 10;             // 路线长度
    
    // 进攻数据
    public FightAttackBean fightAttackData;
    
    // 防守数据
    public DictionaryList<string, CreatureBean> dlDefenseCreatureData;
    public DictionaryList<string, FightCreatureEntity> dlDefenseCreatureEntity;
    
    // 进攻实例
    public DictionaryList<string, FightCreatureEntity> dlAttackCreatureEntity;
    
    // 核心生物
    public FightCreatureBean fightDefenseCoreData;
    public FightCreatureEntity fightDefenseCoreCreature;
    
    // 战斗记录
    public FightRecordsBean fightRecordsData;
}
```

### 生物查询工具方法

```csharp
// 通过ID获取生物（自动判断进攻/防守/核心）
FightCreatureEntity creature = fightData.GetCreatureById(creatureUUID);

// 获取指定位置防守生物
FightCreatureEntity creature = fightData.GetDefenseCreatureByPos(pos);

// 获取某一路上的所有进攻/防守生物
List<FightCreatureEntity> list = fightData.GetAttackCreatureByRoad(roadIndex);
List<FightCreatureEntity> list = fightData.GetDefenseCreatureByRoad(roadIndex);

// 检测是否存在进攻生物
bool hasEnemy = fightData.CheckHasAttackCreature();

// 检测指定位置是否有防守生物
bool hasCreature = fightData.CheckDefenseCreatureByPos(pos);
```

> **占位释放语义（`FightCreatureBean.isPositionReleased`，2026-08 新增运行时字段）**：冲锋自爆型生物（`CreatureInfoBeanPartial.IsChargeAttack()`，当前唯一配置=6003 哥布林敢死队）冲锋开始置位，`ResetData` 清零防池化残留。`CheckDefenseCreatureByPos` / `GetDefenseCreatureByPos` 扫描时**跳过 isPositionReleased 实体**——冲锋离开原格后，原格可立即放第二只、删除模式点原格命中新生物。

## 战斗生物实体

### 创建与销毁

```csharp
// 创建进攻生物（由GameFightLogic定时生成）
CreatureHandler.Instance.CreateAttackCreature(attackDetailData, roadNum);

// 波次带生物快照时(FightAttackDetailsBean.creatureSnapshots 与 npcIds 按下标对应, 如终焉议会暴力说服的议员),
// 内部逐个走 CreateAttackCreature(npcId..., creatureSnapshot) 直接用快照 CreatureBean 创建(同皮肤/同装备/同属性), 否则按 npcId 重建

// 创建防守生物（先创建预览obj）
GameObject previewObj = CreatureHandler.Instance.CreateDefenseCreature(creatureData);

// 放置后创建实体
CreatureHandler.Instance.CreateDefenseCreatureEntity(previewObj, creatureData, position);

// 移除生物
CreatureHandler.Instance.RemoveFightCreatureEntity(entity, CreatureFightTypeEnum.FightDefense);
```

> **防守生物移除：按实例 + 卡片CD条件（2026-08 改动）**：`RemoveFightCreatureEntity` 防守分支移除改为**按实例**——新 `FightBean.RemoveDefenseCreature(FightCreatureEntity)`（`DictionaryList.RemoveByValue`）；`FightBean.RemoveDefenseCreatureByPos` **已删除**（按 positionCreate 首匹配会误删同格生物）。卡片进 Rest(CD) 的条件改为「场上已无该 UUID 存活实体」——DeadRebirth 重生替换场景新实体在场，卡片保持 Fighting 不进 CD；且 `CreateDefenseCreatureEntity` Add 前会预清理同 UUID 已死旧实体，防 `DictionaryList.Add` 静默失败生成幽灵实体（详见 creature-system SKILL / buff-system SKILL「死亡重生」）。

重生请求先在死亡事件中登记，所有监听者返回后由 `AIIntentCreatureDead` 完成同 UUID 替换。`CreatureHandler` 移除旧 BUFF 后创建新实例并重新挂载，旧尸体随后回收时保留新实体的 BUFF 和卡片 Fighting 状态。登场在 BUFF 挂载并重算后按最终上限填满血甲。

策反死者只生成防守骷髅战士。击杀事件在尸体回收前读取其生命上限、攻击力和移速最终值，本批共用这三项基础值，随后按防守方正常结算属性，不重复乘敌人强度倍率。骷髅通过 `CreateSummonedDefenseCreature` 加入防守实体列表，不进入卡片/阵容数据。生成时就在 `isPositionReleased` 状态，放牌和手动撤下的占位检查跳过它。走到路尽头、被击杀时沿普通防守死亡流程移除，`isSummoned` 会跳过魔晶掉落和卡片休整。

> **防守魔物/魔王核心的战斗幻化换骨（`GetFightCreatureObj` 新可选参数 `resNameOverride`）**：签名 `CreatureHandler.GetFightCreatureObj(long creatureId, CreatureFightTypeEnum creatureFightType, string resNameOverride = null)`——幻化状态传 `creatureData.GetTransformSpineRes()`，内部 `targetResName = resNameOverride.IsNull() ? creatureModel.res_name : resNameOverride`，新建（`AddSkeletonAnimation`）与池复用（`SetSkeletonDataAsset`）两处统一走 targetResName **整骨替换**（换骨架非换肤）。**传参规则**：`CreateDefenseCreature`（防守魔物）与 `CreateDefenseCoreCreature`（魔王核心）均传 `creatureData.GetTransformSpineRes()`（无幻化返回 null=原骨架，零副作用）；**进攻敌人（npcInfo 路径）不传**——敌人每场新建 Bean 永不幻化。**战斗换骨安全性结论**：幻化骨架不套原皮肤（无骨骼槽位依赖）、战斗动画由状态机驱动（无 `TrackEntry.Complete` 完成回调依赖）、目标骨架缺动画仅 LogError 不播不崩（游戏层 `SpineHandler.GetAnimNameAppoint` 幻化守卫返回 null 交框架按目标骨架实际动画列表解析（Idle 例外=幻化药 idle_anim 键配置的替代待机动画优先按名直播，2026-09-28 起，见 spine-system / mod-system SKILL）；幻化目标资源须含完整动画集（Idle/Walk/Attack/Dead，Idle 不标准时由 idle_anim 键替代）。幻化机制本体（`CreatureBean.transformItemId` 字段/解析入口/UI 展示漏斗）见 creature-system SKILL。

### 生物交互接口

```csharp
// partial 拆分：通用接口在主文件；RefreshMPShow 在 FightCreatureEntityForDefenseCore.cs；ChangeRoad 在 FightCreatureEntityForAttack.cs
public partial class FightCreatureEntity
{
    // 受到攻击（自动处理受击拦截:遍历目标活跃BUFF链式调 InterceptUnderAttack 分摊伤害[转移部分代受者代受、剩余部分本目标继续结算,先于一切——援护护盾现配0.5=只改道一半,改道部分不吃命中DEBUFF,改道数据isDamageTransferred防环,代受者已死则跳过该BUFF]、
    // 无敌拦截(isInvincible)、闪避、暴击、扣护甲、扣血、死亡检测；
    // 扣护甲/扣血默认走 ChangeDRAndHP 溢出逻辑，受击数据带 dr/hpDamageRate 分段倍率[≠1/1]时走串联破甲：
    // 护甲>0只以dr倍率打甲不掉血、破甲击溢出不结转，破甲后只以hp倍率打血，如牛头人法师101003/101004配dr2/hp0.5）
    public void UnderAttack(BaseAttackMode baseAttackMode);

    // 无伤害受击（纯DEBUFF触碰：只附加攻击模式携带的BUFF+播命中音，不掉血/不跳伤害数字/不播受击特效/不进伤害统计，无敌免疫；AttackModeOverlapNoDamage 专用，如烂泥史莱姆粘液减速）
    public void UnderAttackNoDamage(BaseAttackMode baseAttackMode);

    // 回复HP
    public void RegainHP(BaseAttackMode baseAttackMode);
    
    // 回复护甲（真实加甲>0 时播攻击模式配置的命中音效 sound_hit，加甲型 500002 配 sound_medicine_1=470001，与治疗一致）
    public void RegainDR(BaseAttackMode baseAttackMode);
    
    // 添加BUFF
    public void AddBuff(BaseAttackMode baseAttackMode);
    
    // 检测死亡
    public void CheckDead(Action noDead, Action dead);
    
    // 设置死亡
    public void SetCreatureDead();
    
    // 掉落水晶（方法头先判 FightCreatureBean.isSummoned——AttackModeSummon 召唤物被置位，死亡不掉魔晶防挂机刷取）
    public void DropCrystal(int state); // 0所有 1仅进攻 2仅防守
    
    // 是否死亡
    public bool IsDead();
    
    // 设置朝向（内置去重：目标 localScale.x 符号与当前相等则直接 return，不重复写 transform.localScale；翻转对 Spine localScale.x 取正负。惠及所有调用方，尤其防守生物每攻击循环转身校准）
    public void SetFaceDirection(Direction2DEnum direction);
    
    // 播放Spine动画
    public TrackEntry PlayAnim(SpineAnimationStateEnum anim, bool loop);
    
    // 刷新魔力显示（魔王核心专用：MPShow进度条 + MPText文本"当前/上限"，非核心生物无MPShow节点自动跳过）
    public void RefreshMPShow();
}
```

战斗测试的「全局攻击 BUFF」由 `FightCreatureEntity.AddBuff` 从当前 `FightBeanForTest.testGlobalAttackBuffs` 取用。测试列表为空时，命中仍读取攻击模块自身的 BUFF。从测试面板重开时沿用本场列表，新建测试战斗可重新选择。

勇者自疗（500008）把施法者本人交给 `FightCreatureEntity.RegainHPAndDR` 结算。单次预算为出手时战斗攻击力的 2 倍，先结算真实回血，再以剩余量补护甲。自疗使用 NPC 的 10 秒 `skill_update` 事件，满血且满甲时维持就绪等待下次预检。详见 [攻击模块系统](../attack-mode-system/SKILL.md#勇者自疗500008)。

## 魔王魔力(MP)系统

MP/MPF 两个属性**仅在战斗中有效**，挂在魔王（防守核心）身上：

```csharp
// 属性来源（excel_creature_info）：
// MP  = 魔力上限（魔王用来创建魔物的资源池）
// MPF = 魔力恢复速度（每秒恢复MPF点魔力）
// CMP = 创建该魔物需要消耗的魔力基础值（配在每个魔物的 CreatureInfo 上，原字段名 create_mp 已改名为 CMP）
//   实际召唤耗魔取 creature.GetAttributeInt(CreatureAttributeTypeEnum.CMP)（= 基础CMP×(1+等级/稀有度增加倍率)再经自身/稀有度BUFF修正，如扭蛋稀有度 CMP 减益），勿直接读 CMP 字段
//   等级/稀有度增加倍率求和见 CreatureBean.GetCreateMPAddRate()（LevelInfo.CMP_rate + RarityInfo.CMP_rate）

// 运行时数据（FightCreatureBean）：
public float MPCurrent;   // 当前魔力（战斗开始时默认满值，float用于累积每帧恢复量）
public void ChangeMP(float changeMP, out float leftMP, out float changeMPReal); // 限制在[0, MP上限]

// 注意：CreatureBean.GetAttribute 的 switch 已含 MP/CMP 分支（CreatureBean.cs 是 Bean/Game 下手写可改文件），
// 取魔力上限直接走 creature.GetAttribute(CreatureAttributeTypeEnum.MP)；
// FightCreatureBean.RefreshBaseAttribute 遍历全枚举走 GetAttribute 统一缓存进 dicAttribute。

// 研究加成（仅魔王）：已下沉到 CreatureBean.GetAttribute 的 MP/MPF 分支，
//   当 IsDemonLord() 时叠加研究值（战斗/基地魔物管理页面同一口径，FightCreatureBean 不再额外叠加）：
//   MP  += UserUnlockBean.GetUnlockDemonLordMPMaxAddValue()  (强化研究 UnlockEnum.DemonLordMPMax=200300001，每级+10，满级100级+1000)
//   MPF += UserUnlockBean.GetUnlockDemonLordMPFAddValue()    (强化研究 UnlockEnum.DemonLordMPF=200400001，每级+1/秒，满级100级+100/s)
//   普通生物 IsDemonLord()=false 不应用，避免影响非核心生物魔力数值。

// 恢复链路：GameFightLogic.UpdateGameForMPRecover(updateTime)
//   每帧给魔王核心恢复 MPF*updateTime 点魔力，然后 RefreshMPShow() 通知刷新显示
// 消耗链路：GameFightLogic.PutCard()
//   放置卡片时检查 MPCurrent >= GetAttributeInt(CMP)，不足则 Toast 提示"魔力不足"(UIText 50006)并取消放置；
//   足够则 ChangeMP(-GetAttributeInt(CMP)) 扣除并 RefreshMPShow()
//   无限蓝钩子：魔力不足检查与扣蓝两处均被 if (!isSkipMPCost) 包裹，isSkipMPCost 取自虚方法
//   IsSkipPutCardMPCost()（基类默认 false；挑战100勇士重写为 true=魔王蓝量无限）——无限蓝模式的唯一改动点
//   放置成功后播全局单例粒子：魔王处 EffectHandler.ShowCreaturePlaceEffect(effectManaId,pos)(消耗魔力 EffectInfo id=1000001) + 生成位置 ShowCreaturePlaceEffect(effectCreatureShowId,pos)(魔物登场 id=1100001)，再播 sound_btn_19
// 显示链路：魔王预制(FightCreature_DefCore_1)下 MPShow(MeshRenderer+Quad+Mat_Creature_Mana_1，新版 FrameWork/URP/MeshProgressBar 圆形进度材质，RefreshMPShow 里 SetFloat("_Progress",MP/MPMax) 单一进度、无护盾层)
//   + MPShow/MPText(TextMeshPro 显示"100/100"格式)；注意 MPShow 已不再与防守生物 LifeShow 同款材质
//   无限蓝模式(IsSkipPutCardMPCost=true 如挑战100勇士)：SetDataForDefenseCore 初始化时整个隐藏 MPShow 节点并清空
//   creatureMPShow/creatureMPText 引用，RefreshMPShow 因 creatureMPShow==null 直接跳过(每帧零开销)，蓝条与文本均不显示
// 渲染层级：MPText 用 Overlay 着色器材质(MatTMP_MPTextOverlay，TMP_SDF Overlay：ZTest Always + Overlay队列)，
//   不做深度测试，保证魔力文本始终画在不透明3D地面之上。
//   注意：标准 TMP_SDF 的 ZTest=LEqual 会被地面写入的深度缓冲遮挡，单靠 MeshRenderer.sortingOrder 压不过不透明地面（深度测试与排序无关）；
//   SetDataForDefenseCore 里仍设 sortingOrder=9999 仅作同队列内排序补充，真正不被遮挡靠的是 Overlay 材质。
```

## 战斗流程控制

### 游戏状态

```csharp
public enum GameStateEnum
{
    Pre,        // 准备中
    Gaming,     // 游戏中
    Settlement, // 结算中
    End         // 游戏结束
}
```

### 结算与胜利判定

```csharp
public virtual void CheckGameEnd()
{
    // 胜利条件：没有下一波敌人 且 场上无敌人
    if (fightData.fightAttackData.queueAttackDetails.Count == 0 
        && !fightData.CheckHasAttackCreature())
    {
        fightData.gameIsWin = true;
        ChangeGameState(GameStateEnum.Settlement);
    }
    
    // 失败条件：魔王（核心生物）死亡
    if (fightData.fightDefenseCoreCreature.IsDead())
    {
        fightData.gameIsWin = false;
        ChangeGameState(GameStateEnum.Settlement);
    }
}
```

> **调用时机注意**：`CheckGameEnd()` 由死亡结束事件（`GameFightLogic_CreatureDeadEnd`）**延迟一帧**触发（`CheckGameEndNextFrame()`，GTask.WaitFrame）。因为 BUFF 契约要求死亡事件先于 `RemoveFightCreatureEntity` 派发（见 `AIIntentCreatureDead`），同步检测会把"已死未移除"的怪误判为场上仍有敌人，导致胜利永不结算。

> **无尽模式特判（双重保险）**：无尽模式重写 `CheckGameEnd()` **屏蔽胜利判定**（永不胜利，只判魔王死亡失败），且重写 `TryRefillNextAttackQueue()` 使进攻队列恒非空（取波次 null 时 + 取出本轮最后一波后立即补下一轮，见 game-fight-logic agent「进攻刷怪」节）——上述"队列空+场上无敌"胜利分支结构性不可达，即使存在队列真空的极端时序也不会误触发胜利结算。

### 重新挑战（ESC 系统界面，2026-10 新增）

战斗中 ESC 打开 `UIGameSystem`（enterType=Fight），除「**设置**」「退出战斗」外还有「**重新挑战**」按钮：确认后放弃当前进度、以同一世界/同一配置从头重开（不回基地）。点「设置」进入 `UIGameSetting`（`EnterTypeFight`），打开期间由设置界面保持 `Time.timeScale=0` 暂停战斗，退出后返回战斗系统界面（系统界面已关闭并恢复了时间缩放，故由设置界面自行暂停，详见 ui-game agent「UIGameSetting」）。**注意 ESC 有选择时优先取消选择**（待放置卡片/删除生物模式，见下文「卡片操作流程」），无选择时才打开系统界面。

- **支持矩阵**（基类 `GameFightLogic.IsCanRestartFight()` virtual 默认 false）：**征服/挑战100勇士/测试**=支持；**无尽**=不支持（只能挑战一次，输赢/中途放弃后**该传送门世界即消耗**：`ConsumeCurrentPortalWorld()` 只移除这一条，下次打开传送门UI按缺口补生成新世界，不回满刷新次数）；**终焉议会**=不支持（暴力说服一次性，不允许重打刷赢）。
- **流程**（`GameFightLogic.RestartFight()`，仅 Gaming 状态生效）：确认弹窗（UIText 504）→ ShowMask → `ClearAbyssalBlessing`（重开=全新挑战不携带已选馈赠）→ `RestoreDefenseCreatureFightState` → `SaveUserData`（本场已入账魔晶/经验落盘）→ `EnterGameForFightScene(CreateRestartFightData())`（内部 ClearWorldData 走当前逻辑 ClearGame 完整清理再重开）。**议案 EndGame 消耗钩子不触发**（与中途退出同口径，议案延续到重开后的战斗）。
- **重建方式**：征服/挑战100勇士 = `new FightBeanForXxx(gameWorldInfoRandomData)`（传送门冻结数据重开：关卡回第1关、run 级累计归零）；测试 = 进攻队列从 `fightAttackDataRemark` 深拷贝还原后复用同一 fightData。
- **UI 侧**：`UIGameSystem.RefreshButtonShow` 按 `IsCanRestartFight()` 控制 `ui_BtnRestartFight` 显隐（预制体 BtnRestartFight 排在 BtnExitFight 之前），按钮文本 UIText 49005；设置按钮 `ui_BtnSetting` 战斗态也显示（与「结束战斗」并列，VerticalLayoutGroup 自动布局）。遮罩过渡期间的 ESC/点击由遮罩统一锁定（`UICommonMask` 拉起即 `SetUIInputLock(UIInputLockSourceEnum.Mask,true)`、隐藏即解同一来源，多来源引用计数互不覆盖，见 ui-framework SKILL「全局 UI 输入锁」），无需本流程单独锁输入。

## 战斗场景控制

可涉水场地以 `IFightRoadSurface` 提供棋盘表面。道路网格和射线碰撞体共用高度，实体位于战斗地面，避免角色随水位上浮。

`ControlForGameFight.ClampCameraTargetPosition` 统一处理开场和移镜的锚点 X/Z 限位。`FightScene.camera_move_limit` 用 `x:min,max&z:min,max` 配置实际相机世界范围，可按轴省略；默认 X=[3,8]、Z=[-4.5,-1]，竞技场 50001 配 `z:-4,-1`，不再按道路数量特判。

```csharp
public class ControlForGameFight : BaseControl
{
    // WASD/方向键：移动相机
    // 鼠标右键拖拽：移动相机
    // 鼠标左键：放置卡片 / 拾取水晶 / 确认删除
    // 鼠标右键：取消选择
}
```

### 卡片操作流程

```csharp
// 1. 点击卡片 -> GameFightLogic.SelectCard(cardView)
//    -> 创建预览生物跟随鼠标
// 2. 移动鼠标 -> 预览生物跟随，显示放置预览
// 3. 左键点击空地 -> GameFightLogic.PutCard()
//    -> 检测位置是否已有生物 -> 检测魔王魔力是否足够(GetAttributeInt(CMP) 不足则Toast"魔力不足")
//    -> 扣除魔力并刷新MPShow -> 创建实体 -> 触发事件
// 4. 右键 -> GameFightLogic.HasSelectData() 为真时 ClearSelectData() -> 取消选择(卡片/删除模式共用同一清空逻辑)
// 5. ESC -> 有选择时优先 GameFightLogic.ClearSelectData() 取消选择(不打开系统界面)；无选择时再按 ESC 才打开系统界面
```

### 删除生物流程

```csharp
// 1. 点击删除按钮 -> GameFightLogic.SelectCreatureDestroy()
//    -> 显示删除预览跟随鼠标
// 2. 左键点击生物 -> GameFightLogic.SelectCreatureDestoryHandle()
//    -> 移除该位置防守生物
// 3. 右键 -> 同卡片选择：GameFightLogic.HasSelectData() 为真时 ClearSelectData() -> 取消
// 4. ESC -> 同样优先取消删除模式(与卡片选择共用 ClearSelectData)
```

> **ESC 与选择状态（2026-10）**：`UIFightMain.OnInputActionForStarted` 收到 ESC 时先查 `GameFightLogic.HasSelectData()`（`selectCreature`/`selectCreatureCard`/`selectCreatureDestory` 任一非空），有选择则只 `ClearSelectData()` 取消选择并 return，无选择才 `OpenUIAndCloseOther<UIGameSystem>` 打开系统界面。若丢掉这个判断，选择数据会残留在 `GameFightLogic` 里——系统界面挡不住世界左键，点击空地仍会走 `PutCard()` 放卡，且回到战斗后卡片仍是选中态。
>
> **ESC 演出期拦截（2026-10-27）**：故事演出期间 `StoryHandler` 持 `UIManager` 的 `UIInputLockSourceEnum.Story` 输入锁（`CanInputActionStarted=false`），`OnInputActionForStarted` 整条派发链被 `BaseUIInit.CallBackForInputActionStarted` 门禁挡掉——UI 类无需各自判断。原因：演出只锁玩家控制、UI 输入仍通，ESC 会 `OpenUIAndCloseOther` 关掉演出对话 UI，使 `PlayTalkOnce` 永远等不到点击（演出卡死、isStoryPlaying 恒 true、后续引导全被丢弃）。锁为多来源引用计数，与遮罩/屏幕锁互不覆盖（见 ui-framework「全局 UI 输入锁」）。
>
> **CloseUI 挂起发牌动画（2026-10-27）**：`UIFightMain.CloseUI` 重写调 `PauseCardCreateAnim()`（逐卡 `UIViewCreatureCardItemForFightAnim.PauseAnimForCreate`，Pause 而非 Kill——`ClearAnim()` 的 `Complete()` 仍会触发 OnComplete 照样广播），`OpenUI` 调 `ResumeCardCreateAnim()` 续播。否则进战斗立刻 ESC 结束战斗时，被 `UIGameSystem` 时停冻结的发牌序列会在 `ClearWorldData` 恢复 timeScale 后继续跑完，在"正在切回基地"时广播 `UIFightMain_CardCreateAnimEnd`，误触发故事演出的"首次进战斗"引导（详见 story-system）。

## 战斗UI

### UIFightMain 核心职责

```csharp
public partial class UIFightMain : BaseUIComponent
{
    // 初始化：生成所有防守卡片、设置进攻进度条
    public void InitData();
    
    // 刷新：进攻进度、魔力值等
    public void RefreshUIData();
    
    // 事件监听
    // GameFightLogic_SelectCard      - 选中卡片
    // GameFightLogic_UnSelectCard    - 取消选择
    // GameFightLogic_PutCard         - 放置卡片

    // ESC：有选择(待放置卡片/删除生物模式, GameFightLogic.HasSelectData)时先取消选择；无选择才打开系统界面 UIGameSystem
    // 数字键 1-9：快捷选择对应卡片(再次按同键取消选中)

    // Quick(加快进攻节奏)按钮显隐：征服/无尽/100勇士且已解锁当前世界当前难度 Quick 研究才显示(取 fightData.GetGameWorldInfoRandomData())
    public void RefreshQuickButtonShow(GameFightLogic gameFightLogic);
    // 2倍速(Speed2)按钮显隐+选中态同步：征服/无尽/100勇士且已解锁当前世界当前难度 2倍速游戏 研究才显示
    public void RefreshSpeed2ButtonShow(GameFightLogic gameFightLogic);
    // 0速(Speed0)按钮显隐+选中态同步：征服/无尽/100勇士且已解锁当前世界当前难度 0倍速游戏 研究才显示
    public void RefreshSpeed0ButtonShow(GameFightLogic gameFightLogic);
}
```

> **底部卡片排布的窗口自适应（2026-10 调整）**：卡片位置由 `GetCardItemPos` 计算，可用宽基准直接取 **prefab 里 `ui_CardContent` 容器的运行时实际宽度**（`ui_CardContent.rect.width`——CardContent 是卡片实例化的父容器，横向拉伸锚点、宽度随画布变化；prefab 默认 `sizeDelta.x=-400` 即两侧各留 200 像素避开右下角删除按钮 `ui_BtnRemoveCreature` 遮挡）。**排布范围直接在 prefab 上调节 CardContent 的锚点/sizeDelta 即可，代码中无任何宽度比例常量**；仍禁止改用 `Screen.width` 物理像素（ScaleWithScreenSize 按宽匹配下单位不一致，分辨率/uiSize 变化会算错间距）。卡片本体不缩放，超宽时只压缩间距（间距<卡宽后左右叠压，右卡压左卡），整排总宽恒收敛在可用宽内。重排触发点：① 建卡/加卡（`SetCreatureCardList`/`AddCreatureCard`→`RefreshCardListPos`）；② `OnRectTransformDimensionsChange`（窗口拉伸/分辨率修改时 Unity 自动回调，编辑器与打包版均生效）；③ `RefreshUI` 兜底（覆盖 UI 关闭期间窗口变化，回调对隐藏物体不触发）。**重排前先比布局输入（2026-11-03 修复）**：`RefreshCardListPos` 缓存上次的卡片数量与 `ui_CardContent.rect.width`，两者都未变化直接跳过——魔晶到账（`GameFightLogic.OnDropCrystalArrived`）/刷怪（`CreatureHandler.CreateAttackCreature`）都会经 `UIHandler.RefreshUI` 周期性刷新 UIFightMain，无条件重排会把坐标写回原位、打断鼠标悬停时其它卡片的避让散开（症状：悬停选中卡约 1 秒后散开又被还原）。真正重排（数量/宽度变化）时若仍有卡片悬停，重排后调 `UIViewCreatureCardItemForFight.TriggerEventForSelectKeep()` 重新广播避让，按新位置恢复散开；`ClearCardList` 重置布局缓存。

### 进攻进度条 Quick(加快进攻节奏) 按钮

进攻进度条子视图 `UIViewFightMainAttCreateProgress`（征服/测试/挑战100勇士/无尽模式显示：显隐由 `UIFightMain.RefreshUIData` 拆分控制——关卡进度文本 `SetFightLevelShow` 仅征服模式，进度条 `SetAttCreateProgressShow` 在 `Conquer || Test || ChallengeHundred || Infinite` 时显示；含 `ui_CreateProgress`/`ui_CreateEnd`/`ui_Quick`）上的 **Quick 按钮**用于**加速进攻节奏**：

- **与世界+难度绑定的显隐**：`UIFightMain.RefreshUIData` → `RefreshQuickButtonShow`：**征服/无尽/100勇士模式**、且 `UserUnlockBean.CheckIsUnlockWorldQuickAttack(worldId, difficultyLevel)`（当前世界「当前难度」的「加快进攻节奏」研究已解锁）时才显示 Quick 按钮。worldId 与 difficultyLevel 取 `gameFightLogic.fightData.GetGameWorldInfoRandomData()`（`FightBean` 虚方法，三个世界模式 Bean 各自覆写返回 `gameWorldInfoRandomData`；无世界概念的模式返回 null 即隐藏）。Quick 研究已按难度拆分(难度1~10各一个)，研究节点/id 块约定见 [`research-system`](../research-system/SKILL.md) 世界分支。
- **点击逻辑**：`UIViewFightMainAttCreateProgress.OnClickForQuick` → 若 `GetAttackProgress()>=1` 直接 return（已到 100% 点击无效）；否则 `GameFightLogic.QuickAdvanceAttackCreate(0.1f)` 推进后 `SetProgress(newProgress, animTime:0.3f)` 平滑过渡（不瞬跳）。
- **`GameFightLogic.QuickAdvanceAttackCreate(advanceRate=0.1f)`**：立即向前推进「`fightAttackData.timeAttackTotal * advanceRate`（默认总进攻时长10%）」的时间，用与逐帧刷怪 `UpdateGameForAttackCreate` **同一套「累加达标即出下一波」步进语义**逐波消费推进时间，把这段时间本应生成的进攻波次全部立即 `CreateAttackCreature`（含 BOSS 特写 `ShowBossDialog`）；队列耗尽先对称调虚钩子 `TryRefillNextAttackQueue()`（基类默认 false；无尽重写为追加下一轮——无尽模式 Quick 现在正常显示，此钩子保证推进到本轮末尾时无缝续下一轮），仍无波次则停止，进度自然封顶 100%。返回推进后的最新进度(0~1)。无消耗、无冷却，仅上限封顶。

### 进攻进度条速度按钮（Speed0 0速暂停 / Speed2 2倍速）

`UIViewFightMainAttCreateProgress` 上有两个**互斥**的速度 RadioButton——**Speed0**（`ui_Speed0_RadioButtonView`/`ui_Speed0_Button`，0速=暂停）与 **Speed2**（`ui_Speed2_RadioButtonView`/`ui_Speed2_Button`，2倍速）：

- **显隐门控（两按钮同口径）**：Speed0 与 Speed2 均与世界+难度绑定——`UIFightMain.RefreshUIData` → `RefreshSpeed0ButtonShow` / `RefreshSpeed2ButtonShow`：**征服/无尽/100勇士模式**、且 `UserUnlockBean.CheckIsUnlockWorldSpeed0 / CheckIsUnlockWorldSpeed2(worldId, difficultyLevel)`（当前世界「当前难度」的「0倍速游戏」/「2倍速游戏」研究已解锁）时才显示，其他无世界概念的模式隐藏；worldId/difficultyLevel 取 `gameFightLogic.fightData.GetGameWorldInfoRandomData()`（三个世界模式 Bean 覆写返回各自随机数据）。显示时同步 `RefreshSpeed0State()/RefreshSpeed2State()` 把按钮选中态对齐 `fightData.gameSpeed`（BOSS关重载场景后选中态不丢失）。研究节点/id 块约定（nn=40~49 2倍速段 / nn=50~59 0倍速段）见 [`research-system`](../research-system/SKILL.md) 世界分支。
- **开关语义与互斥**：默认均不开启（每场新战斗 `fightData.gameSpeed=1`）；点击切换 0速/2倍/原速，速度挂在 `fightData` 上**仅本场战斗有效**（征服 run 内跨关卡保留，战斗结束随 fightData 销毁自然还原）。开启一方时若另一方处于选中态会被 `ChangeStates(false)` 取消（速度由开启方直接 SetGameSpeed，不走回调）。**关闭0速恢复的是暂停前速度**（`gameSpeedBeforePause` 记录，2倍速下暂停→恢复仍是2倍速），并同步 2倍速按钮选中态。
- **快捷键**：**F1=切换 Speed2，F2=加快进攻节奏（同点击 Quick，走 `TriggerQuickByKey` 校验 `ui_Quick` 可见才生效），Space=切换 Speed0**——由 View 重写 `OnInputActionForStarted` 处理（`InputActionUIEnum.F1/F2/Space`；Space 为 UI 映射新增动作，inputactions 绑定 `<Keyboard>/space`，与基地 Player 映射 Jump 突进互不冲突——战斗中基地控制 `enabledControl=false` 不响应突进，基地场景也无 UI 处理 Space 枚举），速度切换走与点击相同的 `SetStates(!isSelect)` 路径；按钮隐藏（未解锁研究/进度条视图隐藏）时对应快捷键无效。左下角按键提示组 `ui_UIViewPressControlForGameBase`（`UIFightMain.InitData` 切 GameFight 模式）同步提示 WASD(移动镜头)/F1(2倍速)/F2(加快进攻节奏)/Space(0倍速)，F1/F2/Space 提示显隐由 `RefreshSpeed2ButtonShow`/`RefreshQuickButtonShow`/`RefreshSpeed0ButtonShow` 同门控推送到 `SetSpeed2KeyShow`/`SetQuickKeyShow`/`SetSpeed0KeyShow`，各键悬浮气泡文本 id 2000026~2000032（详见 ui-components agent 的 UIViewPressControlForGameBase）。
- **点击链路**：`RadioButtonView` 自身回调（`UIViewFightMainAttCreateProgress : IRadioButtonCallBack`，Awake 里 `SetCallBack(this)`）→ `RadioButtonSelected` → `OnSpeed0Changed/OnSpeed2Changed(isOpen)` → `GameFightLogic.SetGameSpeed(...)`（Speed0: `isOpen ? GAME_SPEED_0X(0) : GetGameSpeedForResume()`（恢复暂停前速度）+ `RefreshSpeed2State()` 同步2倍速选中态；Speed2: `isOpen ? GAME_SPEED_2X(2) : 1`）。暂停前速度由 `SetGameSpeed` 在切入0速时写入 `fightData.gameSpeedBeforePause`。
- **变速原理（不是 TimeScale）**：`SetGameSpeed` 只改 `fightData.gameSpeed`（游戏时间流速），不改 `Time.timeScale`（TimeScale 保留给暂停/BOSS特写减速）；0速下一切走游戏速度的逻辑全部冻结（等效战斗暂停）。全场节奏一致靠两条路径：① `UpdateGame` 的 `updateTime = Time.deltaTime * fightData.gameSpeed`（刷怪/BUFF/魔王/RCD）；② 不经 UpdateGame 驱动的战斗系统（AI意图移动/攻击计时、弹道飞行、掉落物寿命）统一用 `GameFightLogic.GetFightDeltaTime()`（= `Time.deltaTime × GetCurrentGameSpeed()`，非战斗场景恒 1 倍）替代 `Time.deltaTime`。**新增战斗内按时间推进的逻辑时，必须用 `GetFightDeltaTime()` 而不是 `Time.deltaTime`**。**唯一例外**：魔晶飞回段（`FightDropCrystalInstanceRenderer` 的 FlyBack）用 `Time.deltaTime × Mathf.Max(1, GetCurrentGameSpeed())`——0倍速下点击拾取的魔晶仍按原速飞回魔王入账（其余掉落/寿命逻辑仍冻结），而 ESC 系统界面/故事演出等 `Time.timeScale=0` 的暂停下 `Time.deltaTime=0` 照常冻结。
- **动画同步**：`SetGameSpeed` 同时 `RefreshAllCreatureAnimTimeScale()` 给全部在场生物 `SetAnimTimeScale(gameSpeed)`（`SkeletonAnimation.timeScale`，与各 PlayAnim 的 animSpeed 相乘叠加；0速=动画定格）；新建生物在 `FightCreatureEntity.SetData` 里自动按当前游戏速度初始化，2倍速中途生成的生物动画也是 2 倍。

## 战斗预制管理

> 弹道(攻击模块)渲染：`FightManager.attackModeInstanceRenderer`（DSP 式 GPU Instancing 批量渲染器）在 `FightHandler.UpdateHandleForAttackModePrefab` 阶段4 `RenderAll` 批量绘制在途弹道，按 `visual_name` 分桶(与 `prefab_name` 原预制渲染独立)，常开但 visual_name 空/未注册桶零副作用。弹道位置真实源为 `BaseAttackMode.position`。`FightManager` 登记视觉桶时从预制根下可选的 `AdditionalVisuals` 容器登记附加层，跟随主弹体批次绘制。火、水、冰 BOSS 的破风均放在 `AdditionalVisuals/BowShock`。视觉预制只用于资源登记，不逐发实例化。**细节见 attack-mode-system skill**。

> 飘字(伤害数字)渲染：`FightManager.fightTextInstanceRenderer`（同思路的 DSP 式批量渲染器，实例粒度=字符）在 `FightHandler.Update` 顶层每帧 `RenderAll` 一次 `DrawMeshInstanced` 画完在屏飘字，动画全在 shader 时间驱动；由 `EffectHandler.ShowTextNumEffect` 装配转发。**细节见 system-effect agent**。

### 掉落水晶

> 魔晶渲染：`FightManager.fightDropCrystalInstanceRenderer`（DSP 式 GPU Instancing 批量渲染器，与弹道/飘字同思路）每颗魔晶=纯数据槽（零 GameObject/零碰撞体/零 DOTween，旧 GameObject 模式已删除），掉落/拾取抛物线 CPU 参数化复刻旧 DOJump，待机浮动与 billboard 朝向在 shader（`Game/Fight/DropCrystalInstanced1`，永远面向摄像头）；`FightHandler.Update` 每帧 `Update()`+`RenderAll()` 多批绘制（满 1023 即绘不设上限）；投阴影随游戏设置「物品阴影」开关（`GameConfigBean.itemShadow` 默认开，每帧读取；ShadowCaster pass 以光源轴展开 billboard）。**机制细节见 game-fight-core agent**。

```csharp
// 创建掉落
FightDropCrystalBean dropData = FightManager.Instance.GetFightDropCrystalBean(crystalNum, dropPos);
FightHandler.Instance.CreateDropCrystal(dropData);

// 拾取（鼠标点击或生物自动拾取）
GameFightLogic.Instance.PickupCrystalForMouse();   // 鼠标射线世界距离判定(命中播音效 sound_btn_15 id 15)
GameFightLogic.Instance.PickupCrystalForCreature(entity, pickupRadius);  // 世界距离判定,生物半径内全吸(如周期BUFF BuffEntityPeriodicPickupCrystal)
GameFightLogic.Instance.PickupCrystalForCoreAuto(count);   // 魔王自动拾取：按槽生成序 FIFO 取最先掉落 count 颗(强化 DemonLordAutoPickCrystal 间隔=11-等级秒 / DemonLordAutoPickCrystalNum 数量=1+等级)
//  驱动：游戏中 UpdateGameForDefenseCore 按研究间隔触发；结算/深渊馈赠选择期间(gameState=Settlement, GameHandler.Update 的 Settlement 分支驱动 BaseGameLogic.UpdateGameForSettlement 虚方法，GameFightLogic 重写)继续触发；
//  PickupCrystalByRenderer 的 gameState 校验放行 Gaming 与 Settlement 两态
// 拾取统一走 PickupCrystalByRenderer(index) 置 FlyBack 飞回收集点(核心)，到账由渲染器回调 OnDropCrystalArrived(InitFightConstData 注入)：
//   渲染器内到账先记账 arrivedNumBuffer、帧末压缩后统一派发(遍历中途不 Invoke,防回调重入 Clear/Add 破坏槽迭代)
//   播放入账音效 sound_pay_2(id 480002) → AddCrystal → 触发 GameFightLogic_DropAddCrystal → RefreshUI(同帧合并一次)
```

### 自定义战斗预制

```csharp
// 获取通用战斗预制（走 dicPoolFightObj 按路径分桶复用；出池会逐条校验 gameObject 是否已被销毁，
// 死条目直接丢弃重建——战斗结束时 Destroy 延迟到帧末，缓存期回池的条目可能已随场景/管理器销毁）
FightManager.Instance.GetFightPrefabCommon(assetsPath, (prefab) =>
{
    // 使用 prefab...
});

// 移除预制
FightHandler.Instance.RemoveFightPrefab(prefabEntity);
```

## 战斗事件列表

```csharp
EventsInfo.GameFightLogic_CreatureDeadStart     // 防守魔物进入死亡状态，即时重算动态人数
EventsInfo.GameFightLogic_CreatureDeadEnd       // 生物死亡结束，随后检查结算
EventsInfo.GameFightLogic_StartGame             // 战斗开始(PreGame末尾StartGame后由基类单点触发,覆盖征服/终焉议会/无限/测试全部模式;无参数,通用挂钩)
EventsInfo.UIFightMain_CardCreateAnimEnd        // 战斗主UI下方卡片出现动画播完(UIFightMain.ShowCardCreateAnim末卡落位广播,空卡列表立即广播;无参数,故事演出"首次进战斗"挂钩;仅 UI 打开期间会完成广播——CloseUI 挂起发牌序列)
EventsInfo.GameFightLogic_EndGame               // 战斗结束
EventsInfo.GameFightLogic_SelectCard            // 选中卡片
EventsInfo.GameFightLogic_UnSelectCard          // 取消选择卡片
EventsInfo.GameFightLogic_PutCard               // 放置卡片
EventsInfo.GameFightLogic_UnderAttack           // 受到攻击
EventsInfo.GameFightLogic_UnderAttack_Dead      // 受击死亡
EventsInfo.GameFightLogic_DropAddCrystal        // 掉落增加水晶
EventsInfo.GameFightLogic_CreatureDeadDropCrystal // 生物死亡掉落水晶
EventsInfo.GameFightLogic_CreatureChangeState   // 生物状态改变
EventsInfo.GameFightLogic_DefenseCreatureCreate // 新建防守魔物实体(参数 FightCreatureEntity；CreatureHandler.CreateDefenseCreatureEntity 生成后推送→GameFightLogic.EventForDefenseCreatureCreate 监听按需重算全体防守属性)
EventsInfo.Buff_FightCreatureChange             // 战斗生物BUFF改变
EventsInfo.Buff_AbyssalBlessingChange           // 深渊馈赠变化(GameFightLogic.EventForAbyssalBlessingChange 监听→刷新防守核心+全部防守生物属性 + 刷新魔王身边环绕图标 RefreshAbyssalBlessingOrbit)
```

> **防守属性重算入口 `GameFightLogic.RefreshAllDefenseCreatureAttribute()`**（public，刷新防守核心 + 全部防守魔物 `RefreshBaseAttribute`，由 `EventForAbyssalBlessingChange` 循环抽出）：供动态数值BUFF（加成率随场上魔物数/累计击杀数变化；馈赠侧曾用于都是兄弟/杀红了眼、现役无配置，稀有度BUFF侧现役「独行者」）在战况变化时重算。重算来源包括① 防守魔物的 `EventForGameFightLogicCreatureDeadStart`（死态已置位，立即重算）与非防守单位的 `EventForGameFightLogicCreatureDeadEnd`（供击杀数类使用，先于下一帧结算检测）；② `EventForDefenseCreatureCreate` 监听 `GameFightLogic_DefenseCreatureCreate`（放置/增殖新防守魔物后触发）；③ `SelectCreatureDestoryHandle` 手动撤下后。均按双路 O(1) 守卫 `BuffHandler.HasDynamicRateAbyssalBlessing() || HasDynamicRateCreatureBuff()`（馈赠侧/生物侧各一个缓存布尔，任一为 true 即广播）避免普通对局无谓开销。详见 abyssal-blessing-system / buff-system SKILL。
  - 手动撤下防守魔物也按双路动态 BUFF 守卫刷新剩余友军。刷新计算最终血甲上限，上限下降立即钳制当前值，再通过 `RefreshLifeBarProgress()` 更新血条。

## 常用代码模板

### 创建新战斗模式

```csharp
// 1. 继承 GameFightLogic
public class GameFightLogicCustom : GameFightLogic
{
    // 2. 重写准备阶段
    public override async Task PreGameForAfterLoadFightScene()
    {
        await base.PreGameForAfterLoadFightScene();
        // 自定义初始化...
    }

    // 2b. 准备阶段-防守核心创建之后(此时可安全操作以核心为目标的系统,如深渊馈赠)
    public override async Task PreGameForAfterCreateDefenseCore()
    {
        // 例：GameFightLogicTest 在此清理并添加测试深渊馈赠、应用测试防守方固定属性与测试魔王蓝量(MP 被固定时蓝量让位)
    }
    
    // 3. 重写状态切换
    public override void ChangeGameState(GameStateEnum gameState)
    {
        base.ChangeGameState(gameState);
        switch (gameState)
        {
            case GameStateEnum.Settlement:
                // 自定义结算逻辑...
                break;
        }
    }
    
    // 4. 重写胜利判定（如需）
    public override void CheckGameEnd()
    {
        // 自定义胜利/失败条件...
    }
}
```

> **PreGame 扩展钩子（按时序）**：`PreGameForAfterInitFightSceneCamera`（`InitFightSceneCamera(fightData)` 按场地配置设置开场镜头后）→ `PreGameForAfterLoadFightScene`（战斗场景加载后）→ `PreGameForAfterCreateDefenseCore`（防守核心创建/`InitFightConstData` 后、开启控制前）。需要以防守核心为操作目标（如 `BuffHandler.AddAbyssalBlessing`）时只能用最后一个钩子，更早调用会空引用/被跳过。

### 遍历场上所有生物

```csharp
var gameLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();

// 进攻生物
foreach (var creature in gameLogic.fightData.dlAttackCreatureEntity.List)
{
    if (creature == null || creature.IsDead()) continue;
    // 处理...
}

// 防守生物
foreach (var creature in gameLogic.fightData.dlDefenseCreatureEntity.List)
{
    if (creature == null || creature.IsDead()) continue;
    // 处理...
}

// 核心生物
var coreCreature = gameLogic.fightData.fightDefenseCoreCreature;
```

### 修改游戏速度

```csharp
var gameLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
gameLogic.SetGameSpeed(GameFightLogic.GAME_SPEED_2X);  // 2倍速（同步刷新全部在场生物动画速度）
gameLogic.SetGameSpeed(GameFightLogic.GAME_SPEED_0X);  // 0速暂停（自动记录暂停前速度=2）
gameLogic.SetGameSpeed(gameLogic.GetGameSpeedForResume()); // 恢复暂停前速度（2倍速）
gameLogic.SetGameSpeed(1.0f);                          // 正常速度
```

> **不要直接写 `fightData.gameSpeed`**：那只会缩放 `UpdateGame` 的 updateTime（刷怪/BUFF/魔王/RCD），不会同步生物 Spine 动画速度；`SetGameSpeed` 额外 `RefreshAllCreatureAnimTimeScale()`。AI意图/弹道/掉落物等不经 UpdateGame 驱动的系统统一读 `GameFightLogic.GetFightDeltaTime()`（非战斗场景恒返回 1 倍帧时间），新增战斗内计时逻辑一律用它替代 `Time.deltaTime`。**例外**：魔晶飞回段用 `Time.deltaTime × Mathf.Max(1, GetCurrentGameSpeed())`（0倍速仍飞回、TimeScale 暂停仍冻结）。速度挂在 fightData 上仅本场战斗有效。

## 文件位置速查

| 功能 | 文件路径 |
|------|----------|
| 战斗逻辑基类 | `Assets/Scripts/Game/Logic/GameFightLogic.cs` |
| 征服模式 | `Assets/Scripts/Game/Logic/GameFightLogicConquer.cs` |
| 无限模式 | `Assets/Scripts/Game/Logic/GameFightLogicInfinite.cs` |
| 终焉议会 | `Assets/Scripts/Game/Logic/GameFightLogicDoomCouncil.cs` |
| 测试模式 | `Assets/Scripts/Game/Logic/GameFightLogicTest.cs` |
| 挑战100勇士模式 | `Assets/Scripts/Game/Logic/GameFightLogicChallengeHundred.cs` |
| 战斗数据Bean | `Assets/Scripts/Bean/Game/FightBean.cs` |
| 普通战斗场景组件 | `Assets/Scripts/Component/Game/Scene/ScenePrefabForFight.cs` |
| 挑战100勇士战斗数据 | `Assets/Scripts/Bean/Game/FightBeanForChallengeHundred.cs` |
| 无尽模式战斗数据 | `Assets/Scripts/Bean/Game/FightBeanForInfinite.cs` |
| 无尽模式配置表Partial | `Assets/Scripts/Bean/MVC/Game/FightTypeInfiniteInfoBeanPartial.cs` |
| 战斗模式编辑工具-无尽页签 | `Assets/Editor/FightModeEditorTabInfinite.cs` |
| 战斗生物实体(通用) | `Assets/Scripts/Game/Fight/FightCreatureEntity.cs` |
| 战斗生物实体(进攻:换路诱导/死亡意图) | `Assets/Scripts/Game/Fight/FightCreatureEntityForAttack.cs` |
| 战斗生物实体(防守:死亡意图) | `Assets/Scripts/Game/Fight/FightCreatureEntityForDefense.cs` |
| 战斗生物实体(魔王:魔力MPShow/死亡意图/深渊馈赠环绕图标GPU单Mesh) | `Assets/Scripts/Game/Fight/FightCreatureEntityForDefenseCore.cs` |
| 战斗预制实体 | `Assets/Scripts/Game/Fight/FightPrefabEntity.cs` |
| 战斗处理器 | `Assets/Scripts/Component/Handler/FightHandler.cs` |
| 战斗管理器 | `Assets/Scripts/Component/Manager/FightManager.cs` |
| 战斗控制 | `Assets/Scripts/Component/Game/Control/ControlForGameFight.cs` |
| 战斗主UI | `Assets/Scripts/Component/UI/Game/FightMain/UIFightMain.cs` |
| 战斗结算UI | `Assets/Scripts/Component/UI/Game/FightSettlement/UIFightSettlement.cs` |
| 生物处理器 | `Assets/Scripts/Component/Handler/CreatureHandler.cs` |
| 生物管理器 | `Assets/Scripts/Component/Manager/CreatureManager.cs` |
