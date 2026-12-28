using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 战斗游戏逻辑基类
/// <para>承载一场战斗的完整生命周期：准备(PreGame 加载场景/魔王核心) → 每帧更新(UpdateGame 选择/进攻生成/生物CD/魔王) → 结束(EndGame) → 清理(ClearGame)。</para>
/// <para>同时负责防守卡片的选择/放置/删除、魔晶拾取、重新挑战、结束返回基地等战斗内交互；各战斗模式(征服/终焉议会/无限/测试)通过子类重写差异逻辑。</para>
/// </summary>
public class GameFightLogic : BaseGameLogic
{
    /// <summary>当前战斗的运行时数据（生物、波次、计时器、场景尺寸等）</summary>
    public FightBean fightData;

    /// <summary>删除模式下跟随鼠标的删除标记预制（非空表示处于删除生物模式）</summary>
    public GameObject selectCreatureDestory;
    /// <summary>当前选中、跟随鼠标待放置的防守生物预制</summary>
    public GameObject selectCreature;
    /// <summary>当前选中的防守生物卡片（UI）</summary>
    public UIViewCreatureCardItem selectCreatureCard;
    /// <summary>鼠标射线命中地面后吸附到的格子坐标（放置/删除的目标位置）</summary>
    public Vector3Int selectTargetPos;

    /// <summary>魔王自动拾取魔晶的计时器（累加 updateTime，达到间隔即触发一次拾取后扣减）</summary>
    private float demonLordPickCrystalTimer;
    /// <summary>魔王自动拾取魔晶的间隔(秒)缓存；-1 表示未解锁不拾取。战斗中研究不可变，故开战缓存一次避免每帧查表</summary>
    private float demonLordPickCrystalInterval = -1f;
    /// <summary>魔王每次自动拾取的魔晶数量缓存；同上开战缓存一次</summary>
    private int demonLordPickCrystalCount;

    /// <summary>魔晶飞回到账触发全UI刷新的帧号缓存（同帧多颗集中到账时合并为一次刷新；-1=本帧未刷新）</summary>
    private int lastCrystalArriveRefreshFrame = -1;

    #region  重写方法
    /// <summary>
    /// 准备游戏
    /// </summary>
    public override async void PreGame()
    {
        base.PreGame();
        //注册事件
        RegisterEvent<FightCreatureEntity>(EventsInfo.GameFightLogic_CreatureDeadStart, EventForGameFightLogicCreatureDeadStart);
        RegisterEvent<FightCreatureEntity>(EventsInfo.GameFightLogic_CreatureDeadEnd, EventForGameFightLogicCreatureDeadEnd);
        //新建防守魔物实体时按需重算全体防守属性（供动态属性馈赠"随场上魔物数量缩放"生效）
        RegisterEvent<FightCreatureEntity>(EventsInfo.GameFightLogic_DefenseCreatureCreate, EventForDefenseCreatureCreate);
        //发送事件通知
        RegisterEvent<string, string>(EventsInfo.Buff_FightCreatureChange, EventForBuffFightCreatureChange);
        //深渊馈赠变化时刷新受影响生物属性（防守核心 + 全部防守生物）
        RegisterEvent<AbyssalBlessingEntityBean>(EventsInfo.Buff_AbyssalBlessingChange, EventForAbyssalBlessingChange);

        //设置战斗场景视角
        await CameraHandler.Instance.InitFightSceneCamera(fightData);
        //设置战斗场景视角之后
        await PreGameForAfterInitFightSceneCamera();

        //加载战斗场景
        await WorldHandler.Instance.LoadFightScene(fightData);
        //加载战斗场景之后
        await PreGameForAfterLoadFightScene();

        //延迟0.1秒 防止一些镜头的1，2帧误差
        await new WaitForSeconds(0.1f);

        //加载核心（魔王）实例
        Vector3 creaturePos = new Vector3(0, 0, fightData.sceneRoadNum / 2f + 0.5f);
        var defCoreCreatureEntity = await CreatureHandler.Instance.CreateDefenseCoreCreature(fightData.fightDefenseCoreData.creatureData, creaturePos);
        //设置魔王核心
        fightData.fightDefenseCoreCreature = defCoreCreatureEntity;
        //初始化战斗常量数据(开战设定、整场不变的参数统一缓存,避免每帧查表)
        InitFightConstData();
        //准备游戏-防守核心创建之后(此时可安全操作以防守核心为目标的系统,如深渊馈赠)
        await PreGameForAfterCreateDefenseCore();
        //开启战斗控制
        GameControlHandler.Instance.SetFightControl();
        //关闭LoadingUI
        var uiFightMain = UIHandler.Instance.OpenUIAndCloseOther<UIFightMain>();
        uiFightMain.InitData();
        //开始游戏
        StartGame();
        //发送战斗开始事件（所有模式共用基类 PreGame，单点覆盖；故事演出"首次进战斗"改挂卡片动画播完事件 UIFightMain_CardCreateAnimEnd）
        EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_StartGame);
    }

    /// <summary>
    /// 准备游戏-设置战斗场景视角之后
    /// </summary>
    public virtual Task PreGameForAfterInitFightSceneCamera()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// 准备游戏-加载战斗场景之后
    /// </summary>
    public virtual Task PreGameForAfterLoadFightScene()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// 准备游戏-防守核心创建之后(此时可安全操作以防守核心为目标的系统,如深渊馈赠)
    /// </summary>
    public virtual Task PreGameForAfterCreateDefenseCore()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// 更新
    /// </summary>
    public override void UpdateGame()
    {
        base.UpdateGame();
        float updateTime = Time.deltaTime * fightData.gameSpeed;
        fightData.gameTime = fightData.gameTime + updateTime;
        UpdateGameForSelectCreature(updateTime);
        UpdateGameForAttackCreate(updateTime);
        UpdateGameForFightCreature(updateTime);
        UpdateGameForDefenseCore(updateTime);
        //更新BUFF
        BuffHandler.Instance.UpdateData(updateTime);
    }

    /// <summary>
    /// 结束游戏
    /// <para>触发 GameFightLogic_EndGame 事件并附带当前战斗类型，供各系统(结算/UI/存档等)响应战斗结束。</para>
    /// </summary>
    public override void EndGame()
    {
        base.EndGame();
        EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_EndGame, fightData.gameFightType);
    }

    /// <summary>
    /// 清理游戏
    /// </summary>
    public override async Task ClearGame()
    {
        await base.ClearGame();
        ClearSelectData(true);
        //清理战斗数据
        fightData.ClearEntity();
        //生物清理
        CreatureHandler.Instance.manager.Clear();
        //战场清理
        FightHandler.Instance.manager.Clear();
        //AI清理
        AIHandler.Instance.manager.Clear();
        //Buff清理
        BuffHandler.Instance.manager.ClearFightCreatureBuff();
        //战斗粒子清理(实例+飘字+拖尾):特效实例挂在 DontDestroyOnLoad 的 EffectHandler 下,不显式清则进奖励选择场景(EnterRewardSelectScene 不走 ClearWorldData)时残留播放
        EffectHandler.Instance.ClearAllEffect();
        //清理战斗场景
        await WorldHandler.Instance.UnLoadScene(GameSceneTypeEnum.Fight);
        //清理缓存
        System.GC.Collect();
    }
    #endregion

    #region 战斗常量数据
    /// <summary>
    /// 初始化战斗常量数据（开战设定、整场战斗恒定的参数统一在此缓存）
    /// <para>这类参数在战斗过程中不会变化（玩家战斗期间无法研究/改配置），故开战读一次缓存到字段，供每帧或热路径直接使用，避免反复查表/查字典。</para>
    /// <para>约定：后续任何"开战设定、之后恒定"的参数一律在本方法内初始化，不要散落到各处每帧读取。做成 virtual 便于各战斗模式子类追加自己的常量（override 时先调 base.InitFightConstData()）。</para>
    /// </summary>
    public virtual void InitFightConstData()
    {
        var userUnlock = GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData();
        //魔王自动拾取魔晶：拾取间隔(秒,-1=未解锁不拾取) 与 单次拾取数量，供 UpdateGameForDefenseCoreAutoPickCrystal 每帧直接用
        demonLordPickCrystalInterval = userUnlock.GetUnlockDemonLordAutoPickCrystalInterval();
        demonLordPickCrystalCount = userUnlock.GetUnlockDemonLordAutoPickCrystalCount();
        demonLordPickCrystalTimer = 0;
        //注入 DSP 魔晶渲染器的飞回到账回调(入账+事件+UI刷新)
        FightHandler.Instance.manager.fightDropCrystalInstanceRenderer.actionForCrystalArrived = OnDropCrystalArrived;
    }
    #endregion

    #region 游戏速度
    /// <summary>0速按钮开启时的游戏速度倍率（游戏时间流速归零=战斗暂停，一切走游戏速度的逻辑与生物动画全部冻结）</summary>
    public const float GAME_SPEED_0X = 0f;

    /// <summary>2倍速按钮开启时的游戏速度倍率</summary>
    public const float GAME_SPEED_2X = 2f;

    /// <summary>
    /// 获取当前战斗的游戏速度（非战斗逻辑或无战斗数据时恒为1）
    /// 供 AI意图/弹道/掉落物 等不经 GameFightLogic.UpdateGame 驱动、但需要跟随游戏速度的战斗系统读取。
    /// </summary>
    /// <returns>当前游戏速度倍率（1=原速, 2=2倍速）</returns>
    public static float GetCurrentGameSpeed()
    {
        var gameLogic = GameHandler.Instance.manager.gameLogic;
        if (gameLogic is GameFightLogic fightLogic && fightLogic.fightData != null)
            return fightLogic.fightData.gameSpeed;
        return 1f;
    }

    /// <summary>
    /// 获取按游戏速度缩放后的战斗帧时间（= Time.deltaTime × 当前游戏速度）
    /// 战斗内一切按「游戏时间流速」推进的系统统一用它替代 Time.deltaTime，使2倍速下全场节奏一致；
    /// 与 UpdateGame 的 updateTime 同源（Time.timeScale=0 暂停/BOSS特写减速时同样归零或减慢，互不冲突）。
    /// </summary>
    /// <returns>缩放后的帧时间（秒）</returns>
    public static float GetFightDeltaTime()
    {
        return Time.deltaTime * GetCurrentGameSpeed();
    }

    /// <summary>
    /// 设置游戏速度（Speed0 0速/Speed2 2倍速按钮开关）
    /// 只改游戏时间流速（fightData.gameSpeed），不改 Time.timeScale；速度随 fightData 仅存于本场战斗，战斗结束自然还原。
    /// 切入0速前自动记录当前速度，关闭0速时用 <see cref="GetGameSpeedForResume"/> 恢复到暂停前速度（2倍速下暂停，恢复仍是2倍速）。
    /// </summary>
    /// <param name="gameSpeed">目标游戏速度倍率（GAME_SPEED_0X=0速暂停, 1=原速, GAME_SPEED_2X=2倍速）</param>
    public void SetGameSpeed(float gameSpeed)
    {
        //切入0速前记录暂停前速度：关闭0速时恢复到该速度而非固定回原速
        if (gameSpeed <= GAME_SPEED_0X && fightData.gameSpeed > GAME_SPEED_0X)
            fightData.gameSpeedBeforePause = fightData.gameSpeed;
        fightData.gameSpeed = gameSpeed;
        //同步全部在场生物的动画播放速度，使动画节奏跟随游戏速度
        RefreshAllCreatureAnimTimeScale();
    }

    /// <summary>
    /// 获取关闭0速时应恢复的游戏速度（= 暂停前速度；无有效记录时退回原速1）
    /// </summary>
    /// <returns>恢复用游戏速度倍率（1=原速, 2=2倍速）</returns>
    public float GetGameSpeedForResume()
    {
        return fightData.gameSpeedBeforePause > GAME_SPEED_0X ? fightData.gameSpeedBeforePause : 1f;
    }

    /// <summary>
    /// 按当前游戏速度刷新全部在场生物（防守核心 + 进攻/防守生物）的动画播放速度
    /// </summary>
    protected void RefreshAllCreatureAnimTimeScale()
    {
        float gameSpeed = fightData.gameSpeed;
        var defenseCore = fightData.fightDefenseCoreCreature;
        if (defenseCore != null)
            defenseCore.SetAnimTimeScale(gameSpeed);
        var listAttack = fightData.dlAttackCreatureEntity?.List;
        if (listAttack != null)
        {
            for (int i = 0; i < listAttack.Count; i++)
                listAttack[i]?.SetAnimTimeScale(gameSpeed);
        }
        var listDefense = fightData.dlDefenseCreatureEntity?.List;
        if (listDefense != null)
        {
            for (int i = 0; i < listDefense.Count; i++)
                listDefense[i]?.SetAnimTimeScale(gameSpeed);
        }
    }
    #endregion

    #region 清理数据
    /// <summary>
    /// 先简单清理数据（AI和选择 防止执行）
    /// </summary>
    public void ClearGameForSimple()
    {
        ClearSelectData(true);
        //在途弹道清理：必须在 AI 清理之前，避免已发射弹道在 AI 回收后仍命中生物触发空引用死亡逻辑
        FightHandler.Instance.manager.ClearAttackModePrefab();
        //AI清理
        AIHandler.Instance.manager.Clear();
        //Buff清理
        BuffHandler.Instance.manager.ClearFightCreatureBuff();
    }

    /// <summary>
    /// 清理选择的数据
    /// </summary>
    public void ClearSelectData(bool isDestroyImm = false)
    {
        bool wasInDestroyMode = selectCreatureDestory != null;
        GameObject objSelectPreivew = CreatureHandler.Instance.manager.GetCreatureSelectPreview();
        objSelectPreivew.gameObject.SetActive(false);
        //回收生物预制
        if (selectCreature != null)
        {
            if (isDestroyImm)
            {
                GameObject.DestroyImmediate(selectCreature);
            }
            else
            {
                CreatureHandler.Instance.RemoveFightCreatureObj(selectCreature, CreatureFightTypeEnum.FightDefense);
            }
        }
        if (selectCreatureCard != null)
        {
            EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_UnSelectCard, selectCreatureCard);
        }
        if (selectCreatureDestory != null)
        {
            selectCreatureDestory.gameObject.SetActive(false);
        }

        selectCreature = null;
        selectCreatureDestory = null;
        selectCreatureCard = null;

        //退出删除模式时还原光标
        if (wasInDestroyMode && !AndroidHud.Active)
        {
            UIHandler.Instance.SetCursorDef();
        }
    }
    #endregion

    #region 更新
    /// <summary>
    /// 更新-选中物体跟随鼠标
    /// <para>当处于放置(selectCreature)或删除(selectCreatureDestory)模式时，向地面发射鼠标射线取命中点，</para>
    /// <para>将坐标钳制在战场范围内([1, sceneRoadLength] × [1, sceneRoadNum])，更新待放置生物/删除标记/落点预览的位置，并记录到 selectTargetPos。</para>
    /// </summary>
    public void UpdateGameForSelectCreature(float updateTime)
    {
        // 手机仅在棋盘触点有效时预览，禁止读取上一次鼠标位置。
        if (AndroidHud.Active)
            return;
        //如果有选中的物体
        if (HasSelectData())
        {
            RayUtil.RayToScreenPointForMousePosition(50, 1 << LayerInfo.Road, out bool isCollider, out RaycastHit hit);
            if (isCollider && hit.collider != null)
            {
                Vector3 hitPoint = hit.point;
                // 在水面棋盘上选格，生物预览和最终落点共用水底的地面高度。
                float roadElevation = hit.collider.transform.position.y - WorldManager.FightSceneRoadHeightY;
                hitPoint.y -= roadElevation;

                if (hitPoint.x < 1) hitPoint.x = 1;
                if (hitPoint.x > fightData.sceneRoadLength) hitPoint.x = fightData.sceneRoadLength;
                if (hitPoint.z > fightData.sceneRoadNum) hitPoint.z = fightData.sceneRoadNum;
                if (hitPoint.z < 1) hitPoint.z = 1;
                Vector3Int targetPos = Vector3Int.RoundToInt(hitPoint);
                //如果选择的生物
                if (selectCreature != null)
                {
                    selectCreature.transform.position = hitPoint;
                    GameObject objSelectPreivew = CreatureHandler.Instance.manager.GetCreatureSelectPreview(selectCreatureCard.cardData.creatureData);
                    objSelectPreivew.gameObject.SetActive(true);
                    objSelectPreivew.transform.position = targetPos;
                }
                //如果选择的是删除生物
                if (selectCreatureDestory != null)
                {
                    selectCreatureDestory.transform.position = (Vector3)targetPos + Vector3.up * roadElevation;
                }
                selectTargetPos = targetPos;
            }
        }
    }

    /// <summary>
    /// 进攻队列耗尽时尝试补充下一轮进攻
    /// 无尽模式重写: 追加下一轮波次, 保证队列永不空(胜利判定"队列空+场上无敌"永不满足, 只有魔王死亡才结束);
    /// 默认 false=不补充, 维持征服等模式"无下一波即进攻结束"的语义
    /// </summary>
    /// <returns>true=已补充新波次(调用方应重新取下一波); false=无补充</returns>
    protected virtual bool TryRefillNextAttackQueue()
    {
        return false;
    }

    /// <summary>
    /// 更新-进攻方刷怪
    /// <para>按波次计时器累加，到达目标间隔后取下一波进攻明细：无下一波则不再生成；</para>
    /// <para>否则刷新下次生成间隔(timeNextAttack)，若该波携带 bossShowNpcIds 则弹出BOSS特写UI，最后按明细在场景道路上生成进攻生物。</para>
    /// </summary>
    public void UpdateGameForAttackCreate(float updateTime)
    {
        fightData.timeUpdateForAttackCreate += updateTime;
        if (fightData.timeUpdateForAttackCreate > fightData.timeUpdateTargetForAttackCreate)
        {
            fightData.timeUpdateForAttackCreate = 0;
            //生成一次生物
            var attackDetailsData = fightData.fightAttackData.GetNextAttackDetailData();
            if (attackDetailsData == null)
            {
                //队列耗尽: 给无尽等模式一个补充下一轮的机会(同帧同调用栈 refill, 保证帧边界上队列恒非空, CheckGameEnd 胜利分支结构性不可达)
                if (TryRefillNextAttackQueue())
                    attackDetailsData = fightData.fightAttackData.GetNextAttackDetailData();
                if (attackDetailsData == null)
                {
                    return;
                }
            }
            fightData.timeUpdateTargetForAttackCreate = attackDetailsData.timeNextAttack;
            //BOSS出现：弹出BOSS特写UI(仅BOSS首波携带 bossShowNpcIds)
            if (attackDetailsData.bossShowNpcIds != null && attackDetailsData.bossShowNpcIds.Count > 0)
            {
                ShowBossDialog(attackDetailsData.bossShowNpcIds);
            }
            CreatureHandler.Instance.CreateAttackCreature(attackDetailsData, fightData.sceneRoadNum);
            //本轮最后一波已取出: 给无尽等模式一个立即补充下一轮的机会, 保证队列在帧边界恒非空(无"队列真空"窗口, 节奏连贯)
            if (fightData.fightAttackData.queueAttackDetails.Count == 0)
                TryRefillNextAttackQueue();
        }
    }

    /// <summary>
    /// 快速推进进攻进度（Quick 按钮）
    /// <para>立即向前推进「总进攻时长 * advanceRate（默认10%）」的时间，并把这段时间内本应生成的进攻波次全部立即生成；</para>
    /// <para>与逐帧刷怪同一套「累加达标即出下一波」步进语义逐波消费推进时间，保证跳跃后正常刷怪状态延续正确；</para>
    /// <para>进攻已到末尾(无剩余波次)则不再推进，进度自然封顶在 100%。返回推进后的最新进攻进度(0~1)。</para>
    /// </summary>
    /// <param name="advanceRate">本次推进占总进攻时长的比例，默认 0.1（10%）</param>
    /// <returns>推进后的最新进攻进度(0~1)</returns>
    public float QuickAdvanceAttackCreate(float advanceRate = 0.1f)
    {
        var fightAttackData = fightData.fightAttackData;
        if (fightAttackData.timeAttackTotal <= 0)
            return fightAttackData.GetAttackProgress();
        //本次要推进的时间 = 总进攻时长 * 比例
        float advanceTime = fightAttackData.timeAttackTotal * advanceRate;
        //逐波消费推进时间：直到消费完，或队列耗尽（进攻到末尾）
        while (advanceTime > 0)
        {
            //距离下一波触发还需的时间
            float needTime = fightData.timeUpdateTargetForAttackCreate - fightData.timeUpdateForAttackCreate;
            //不足以触发下一波：累加剩余时间后结束
            if (advanceTime < needTime)
            {
                fightData.timeUpdateForAttackCreate += advanceTime;
                break;
            }
            //消费到本波触发点并出下一波
            advanceTime -= needTime;
            fightData.timeUpdateForAttackCreate = 0;
            var attackDetailsData = fightAttackData.GetNextAttackDetailData();
            //队列耗尽: 给无尽等模式一个补充下一轮的机会(Quick对无尽隐藏, 此为防御性对称接入), 仍无波次则进攻已到末尾
            if (attackDetailsData == null && TryRefillNextAttackQueue())
                attackDetailsData = fightAttackData.GetNextAttackDetailData();
            if (attackDetailsData == null)
                break;
            fightData.timeUpdateTargetForAttackCreate = attackDetailsData.timeNextAttack;
            //BOSS出现：弹出BOSS特写UI(仅BOSS首波携带 bossShowNpcIds)
            if (attackDetailsData.bossShowNpcIds != null && attackDetailsData.bossShowNpcIds.Count > 0)
                ShowBossDialog(attackDetailsData.bossShowNpcIds);
            CreatureHandler.Instance.CreateAttackCreature(attackDetailsData, fightData.sceneRoadNum);
            //本轮最后一波已取出: 给无尽等模式一个立即补充下一轮的机会(与 UpdateGameForAttackCreate 对称)
            if (fightAttackData.queueAttackDetails.Count == 0)
                TryRefillNextAttackQueue();
        }
        return fightAttackData.GetAttackProgress();
    }

    /// <summary>
    /// 更新-战斗生物的 BUFF 与复活CD
    /// <para>按固定间隔(timeUpdateTargetForFightCreature)批量驱动：逐个调用进攻/防守生物实体的 Update 推进其 BUFF 计时；</para>
    /// <para>并处理处于休整(Rest)状态防守生物数据的复活CD(RCD)，到达复活CD后切回待机(Idle)并触发状态改变事件。</para>
    /// </summary>
    public void UpdateGameForFightCreature(float updateTime)
    {
        fightData.timeUpdateForFightCreature += updateTime;
        if (fightData.timeUpdateForFightCreature > fightData.timeUpdateTargetForFightCreature)
        {
            fightData.timeUpdateForFightCreature = 0;
            var allAttackCreature = fightData.dlAttackCreatureEntity;
            //处理进攻生物的buff
            for (int i = 0; i < allAttackCreature.List.Count; i++)
            {
                var itemCreature = allAttackCreature.List[i];
                if (itemCreature == null)
                    continue;
                itemCreature.Update(fightData.timeUpdateTargetForFightCreature);
            }
            //处理防守生物的buff
            var allDefenseCreature = fightData.dlDefenseCreatureEntity;
            for (int i = 0; i < allDefenseCreature.List.Count; i++)
            {
                var itemCreature = allDefenseCreature.List[i];
                if (itemCreature == null)
                    continue;
                itemCreature.Update(fightData.timeUpdateTargetForFightCreature);
            }

            //处理CD
            var allDefenseCreatureData = fightData.dlDefenseCreatureData;
            for (int i = 0; i < allDefenseCreatureData.List.Count; i++)
            {
                var itemCreatureData = allDefenseCreatureData.List[i];
                if (itemCreatureData.creatureState == CreatureStateEnum.Rest)
                {
                    itemCreatureData.RCDTimeUpdate += fightData.timeUpdateTargetForFightCreature;
                    if (itemCreatureData.RCDTimeUpdate > itemCreatureData.GetAttribute(CreatureAttributeTypeEnum.RCD, true))
                    {
                        itemCreatureData.RCDTimeUpdate = 0;
                        itemCreatureData.creatureState = CreatureStateEnum.Idle;
                        EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_CreatureChangeState, itemCreatureData.creatureUUId, CreatureStateEnum.Idle);
                    }
                }
            }
        }
    }

    /// <summary>
    /// 更新-魔王（防守核心）每帧逻辑
    /// <para>魔王的所有 Update 操作统一放在此方法内。</para>
    /// <para>当前包含：①魔力恢复（MP/MPF仅战斗中有效）——MPF=魔力恢复速度（每秒恢复MPF点魔力），恢复上限为魔王的魔力上限MP；每帧恢复后通知魔王预制下的MPShow刷新显示（与防守生物的LifeShow一样的通知方式）。②自动拾取魔晶（研究 DemonLordAutoPickCrystal 解锁后按间隔把场上魔晶吸到魔王身上）。</para>
    /// </summary>
    public void UpdateGameForDefenseCore(float updateTime)
    {
        var coreCreature = fightData.fightDefenseCoreCreature;
        if (coreCreature == null || coreCreature.IsDead())
            return;
        var coreCreatureData = coreCreature.fightCreatureData;
        //每秒恢复MPF点魔力
        float attributeMPF = coreCreatureData.GetAttribute(CreatureAttributeTypeEnum.MPF);
        if (attributeMPF > 0)
        {
            coreCreatureData.ChangeMP(attributeMPF * updateTime, out _, out _);
        }
        //通知更新魔力显示
        coreCreature.RefreshMPShow();
        //魔王自动拾取魔晶
        UpdateGameForDefenseCoreAutoPickCrystal(updateTime);
    }

    /// <summary>
    /// 更新-魔王自动拾取魔晶
    /// <para>直接用开战缓存的间隔/数量（InitFightConstData 缓存）：未解锁(间隔<=0)直接返回；否则累加 updateTime，到达间隔即拾取一批场上魔晶并扣减一个间隔（保留超出的余量，避免高速时丢帧）。本方法每帧只做一次浮点比较+累加，无字典查询。</para>
    /// </summary>
    private void UpdateGameForDefenseCoreAutoPickCrystal(float updateTime)
    {
        //未解锁不拾取（缓存值,无每帧查表）
        if (demonLordPickCrystalInterval <= 0)
            return;
        demonLordPickCrystalTimer += updateTime;
        if (demonLordPickCrystalTimer >= demonLordPickCrystalInterval)
        {
            demonLordPickCrystalTimer -= demonLordPickCrystalInterval;
            PickupCrystalForCoreAuto(demonLordPickCrystalCount);
        }
    }

    /// <summary>
    /// 更新-结算/深渊馈赠选择暂停期间的自动拾取魔晶（重写 BaseGameLogic 同名虚方法）
    /// <para>此时 gameState=Settlement，GameHandler 不再驱动 UpdateGame（战斗整体冻结），但魔王「自动拾取魔晶」研究仍要生效：
    /// 魔晶渲染器的掉落/寿命/飞回本就在 FightHandler 每帧推进，若拾取也冻结，场上魔晶只会白白过期消失。</para>
    /// <para>只推进自动拾取这一件事（不做 MP 恢复等其它魔王逻辑），时间源与游戏中同口径（Time.deltaTime × 游戏速度）。</para>
    /// </summary>
    public override void UpdateGameForSettlement()
    {
        if (fightData == null)
            return;
        var coreCreature = fightData.fightDefenseCoreCreature;
        //魔王(防守核心)不存在/已死亡/预制已清理时不拾取
        if (coreCreature == null || coreCreature.IsDead() || coreCreature.creatureObj == null)
            return;
        UpdateGameForDefenseCoreAutoPickCrystal(Time.deltaTime * fightData.gameSpeed);
    }
    #endregion

    #region 选择
    /// <summary>
    /// 当前是否处于选择状态(已选中待放置的卡片 / 删除生物模式)。
    /// 供 ESC 等取消操作判断：有选择时优先取消选择，无选择时才执行其它行为(如打开系统界面)。
    /// </summary>
    /// <returns>true=存在可取消的选择</returns>
    public bool HasSelectData()
    {
        return selectCreature != null || selectCreatureCard != null || selectCreatureDestory != null;
    }

    /// <summary>
    /// 选择了删除生物
    /// </summary>
    public void SelectCreatureDestroy()
    {
        //先取消所有选择
        ClearSelectData();
        //设置选择的预制
        selectCreatureDestory = CreatureHandler.Instance.manager.GetCreatureSelectDestroy();
        selectCreatureDestory.gameObject.SetActive(!AndroidHud.Active);
        if (AndroidHud.Active)
            return;
        //切换鼠标光标为删除图标
        UIHandler.Instance.SetCursorByIconName(SpriteAtlasTypeEnum.UI, "ui_dead_2", pixelScale: 5);
    }

    /// <summary>
    /// 处理删除生物(仅限于防守)
    /// </summary>
    public void SelectCreatureDestoryHandle()
    {
        var targetCreature = fightData.GetDefenseCreatureByPos(selectTargetPos);
        //如果没有这个生物 或者这个生物正在死亡 则无法处理
        if (targetCreature == null || targetCreature.IsDead())
            return;
        CreatureHandler.Instance.RemoveFightCreatureEntity(targetCreature, CreatureFightTypeEnum.FightDefense);
        if (BuffHandler.Instance.HasDynamicRateAbyssalBlessing() || BuffHandler.Instance.HasDynamicRateCreatureBuff())
        {
            RefreshAllDefenseCreatureAttribute();
        }
        //清除魔物时随机播放一个清扫音效
        AudioHandler.Instance.PlaySoundRandom(AudioEnum.sound_clean_1, AudioEnum.sound_clean_2);
    }

    /// <summary>
    /// 选择了一张防御卡
    /// </summary>
    public void SelectCard(UIViewCreatureCardItem targetView)
    {
        //先取消所有选择
        ClearSelectData();
        selectCreatureCard = targetView;
        selectCreature = CreatureHandler.Instance.CreateDefenseCreature(targetView.cardData.creatureData);
        if (AndroidHud.Active)
            selectCreature.SetActive(false);
        //选择魔物卡牌时播放卡片音效(音量放大 1.5 倍由配置表 volume_scale 控制)
        AudioHandler.Instance.PlaySound(AudioEnum.sound_card_1);
        EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_SelectCard, selectCreatureCard);
    }

    /// <summary>
    /// 取消选择了一张卡
    /// </summary>
    public void UnSelectCard()
    {
        ClearSelectData();
    }

    /// <summary>
    /// 取消选择删除生物
    /// </summary>
    public void UnSelectCreatureDestroy()
    {
        ClearSelectData();
    }

    /// <summary>
    /// 放置卡片
    /// </summary>
    public void PutCard()
    {
        if (selectCreature == null)
            return;
        bool checkPosHasCreature = fightData.CheckDefenseCreatureByPos(selectTargetPos);
        if (checkPosHasCreature)
        {
            //已经有生物了
            return;
        }
        //无限蓝模式(如挑战100勇士)跳过魔力检查与扣蓝
        bool isSkipMPCost = IsSkipPutCardMPCost();
        //检测魔王的魔力是否足够创建该魔物（GetAttribute(CMP)=基础CMP×(1+等级/稀有度增加倍率) 再经自身/稀有度BUFF修正后的召唤魔力消耗）
        int createMP = selectCreatureCard.cardData.creatureData.GetAttributeInt(CreatureAttributeTypeEnum.CMP);
        var coreCreature = fightData.fightDefenseCoreCreature;
        if (!isSkipMPCost && coreCreature != null && coreCreature.fightCreatureData.MPCurrent < createMP)
        {
            //魔力不足
            UIHandler.Instance.ToastHintText(TextHandler.Instance.GetTextById(50006));
            return;
        }
        //扣除创建消耗的魔力 并通知更新魔力显示
        if (!isSkipMPCost && coreCreature != null && createMP > 0)
        {
            coreCreature.fightCreatureData.ChangeMP(-createMP, out _, out _);
            coreCreature.RefreshMPShow();
        }
        //设置生物进入战斗状态
        selectCreatureCard.cardData.creatureData.creatureState = CreatureStateEnum.Fight;
        //创建战斗生物数据
        if (AndroidHud.Active)
            selectCreature.SetActive(true);
        CreatureHandler.Instance.CreateDefenseCreatureEntity(selectCreature, selectCreatureCard.cardData.creatureData, selectTargetPos);
        //放置魔物特效：魔王(防守核心)处播放消耗魔力粒子
        if (coreCreature != null && coreCreature.creatureObj != null)
            EffectHandler.Instance.ShowCreaturePlaceEffect(EffectHandler.Instance.manager.effectManaId, coreCreature.creatureObj.transform.position);
        //放置魔物特效：生成位置播放魔物登场粒子
        EffectHandler.Instance.ShowCreaturePlaceEffect(EffectHandler.Instance.manager.effectCreatureShowId, selectTargetPos);
        //放置魔物成功时播放按钮音效
        AudioHandler.Instance.PlaySound(AudioEnum.sound_btn_19);
        selectCreature = null;
        EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_PutCard, selectCreatureCard);
        ClearSelectData();
    }

    /// <summary>
    /// 放卡是否跳过魔力消耗(默认false; 无限蓝模式如挑战100勇士重写为true,跳过魔力不足检查与扣蓝)
    /// </summary>
    /// <returns>true=放卡不耗蓝</returns>
    public virtual bool IsSkipPutCardMPCost()
    {
        return false;
    }
    #endregion

    #region 检测
    /// <summary>
    /// 检测游戏是否结束
    /// <para>胜利条件：再无下一波敌人且场上无进攻生物(gameIsWin=true)；失败条件：魔王(防守核心)死亡(gameIsWin=false)。</para>
    /// <para>任一满足即切换到结算状态(Settlement)。已处于结算/结束状态时直接返回，避免重复触发 ChangeGameState。</para>
    /// </summary>
    public virtual void CheckGameEnd()
    {
        //已进入结算/结束状态时不再重复检测，防止 ChangeGameState 被反复触发
        if (gameState == GameStateEnum.Settlement || gameState == GameStateEnum.End)
            return;

        bool isEnd = false;
        //如果已经没有下一波敌人 并且场上没有敌人
        if (fightData.fightAttackData.queueAttackDetails.Count == 0 && !fightData.CheckHasAttackCreature())
        {
            isEnd = true;
            fightData.gameIsWin = true;
        }
        //如果魔王死了
        if (fightData.fightDefenseCoreCreature.IsDead())
        {
            isEnd = true;
            fightData.gameIsWin = false;
        }
        //有是否结束
        if (isEnd)
        {
            //进入结算状态
            ChangeGameState(GameStateEnum.Settlement);
        }
    }
    #endregion

    #region 事件
    /// <summary>
    /// 防守魔物进入死亡状态后，立即按减少后的存活数量刷新动态属性。
    /// </summary>
    public void EventForGameFightLogicCreatureDeadStart(FightCreatureEntity fightCreatureEntity)
    {
        if (fightCreatureEntity.fightCreatureData.creatureFightType == CreatureFightTypeEnum.FightDefense
            && (BuffHandler.Instance.HasDynamicRateAbyssalBlessing() || BuffHandler.Instance.HasDynamicRateCreatureBuff()))
        {
            RefreshAllDefenseCreatureAttribute();
        }
    }

    /// <summary>
    /// 角色死亡收尾，刷新敌人击杀相关动态属性，并在实体移除后检测战斗结束。
    /// </summary>
    public void EventForGameFightLogicCreatureDeadEnd(FightCreatureEntity fightCreatureEntity)
    {
        //防守魔物死亡已在开始事件刷新，保留其余单位原有的死亡收尾刷新时机。
        if (fightCreatureEntity.fightCreatureData.creatureFightType != CreatureFightTypeEnum.FightDefense
            && (BuffHandler.Instance.HasDynamicRateAbyssalBlessing() || BuffHandler.Instance.HasDynamicRateCreatureBuff()))
        {
            RefreshAllDefenseCreatureAttribute();
        }
        //延迟一帧再检测结束：死亡结束事件先于实体移除触发(BUFF契约,见AIIntentCreatureDead),同步检测时刚死实体尚未移出进攻列表,
        //会被误判为"场上仍有敌人",导致最后一只怪死亡时胜利永不结算(结算UI/深渊馈赠UI均不弹出)
        _ = CheckGameEndNextFrame();
    }

    /// <summary>
    /// 下一帧检测游戏是否结束（等死亡实体完成列表移除；发射即忘,多只怪同帧死亡的重复调用由 CheckGameEnd 的结算/结束状态守卫兜底）
    /// </summary>
    private async UniTaskVoid CheckGameEndNextFrame()
    {
        await GTask.WaitFrame();
        CheckGameEnd();
    }

    /// <summary>
    /// 新建防守魔物实体：动态属性BUFF"随场上魔物数量缩放"(如都是兄弟/独行者)时，重算全体防守魔物属性使已在场魔物的加成随 N 变化即时生效
    /// </summary>
    /// <param name="fightCreatureEntity">新建的防守魔物实体(仅作事件参数)</param>
    public void EventForDefenseCreatureCreate(FightCreatureEntity fightCreatureEntity)
    {
        if (BuffHandler.Instance.HasDynamicRateAbyssalBlessing() || BuffHandler.Instance.HasDynamicRateCreatureBuff())
        {
            RefreshAllDefenseCreatureAttribute();
        }
    }

    /// <summary>
    /// 战斗生物BUFF改变
    /// </summary>
    /// <param name="applierCreatureId">释放BUFF者</param>
    /// <param name="targetCreatureId">作用对象</param>
    public void EventForBuffFightCreatureChange(string applierCreatureId, string targetCreatureId)
    {
        //刷新一下生物属性
        if (fightData != null)
        {
            FightCreatureEntity fightCreatureEntity = fightData.GetCreatureById(targetCreatureId);
            if (fightCreatureEntity ==null )
            {
                LogUtil.LogError($"EventForBuffFightCreatureChange 没有找到生物 targetCreatureId:{targetCreatureId}");
                return;
            }
            fightCreatureEntity.fightCreatureData.RefreshBaseAttribute();
            fightCreatureEntity.RefreshLifeBarProgress();
            //属性重算会重置colorBodyCurrent，需同步刷新到Spine（BUFF到期移除后中毒/减速变色才能还原）
            fightCreatureEntity.RefreshBodyColor();
        }
    }

    /// <summary>
    /// 深渊馈赠变化（增加/升级替换）
    /// <para>属性类馈赠BUFF（含「随机一只防守魔物属性翻倍」单体定向类）只有在 RefreshBaseAttribute 时才会被算进 dicAttribute。
    /// 征服模式「普通关卡→普通关卡」保留现场不重载场景、不会自然重算属性，故此处收到馈赠变化事件后立即刷新已在场的
    /// 防守核心与全部普通防守生物，使加成当场生效（否则要等切BOSS关重载场景才生效）。</para>
    /// </summary>
    /// <param name="abyssalBlessingEntity">发生变化的深渊馈赠实例（仅作事件参数，刷新与具体哪条馈赠无关）</param>
    public void EventForAbyssalBlessingChange(AbyssalBlessingEntityBean abyssalBlessingEntity)
    {
        RefreshAllDefenseCreatureAttribute();
        //刷新魔王身边环绕的深渊馈赠图标（全量对账增删；馈赠变化同帧内先移除旧级再新增新级，此处拿到的是最终状态）
        fightData?.fightDefenseCoreCreature?.RefreshAbyssalBlessingOrbit();
    }

    /// <summary>
    /// 重算防守核心 + 全部在场普通防守生物的属性(RefreshBaseAttribute)。
    /// <para>供以下场景使用：① 深渊馈赠变化(EventForAbyssalBlessingChange)；② 动态属性BUFF(都是兄弟/杀红了眼/独行者)下魔物增减、敌人击杀导致加成数值变化时即时生效。</para>
    /// </summary>
    public void RefreshAllDefenseCreatureAttribute()
    {
        if (fightData == null)
            return;
        //防守核心
        var defenseCore = fightData.fightDefenseCoreCreature;
        if (defenseCore != null && defenseCore.fightCreatureData != null && !defenseCore.IsDead())
        {
            defenseCore.fightCreatureData.RefreshBaseAttribute();
            defenseCore.RefreshLifeBarProgress();
        }
        //全部普通防守生物
        var listDefenseCreatureEntity = fightData.dlDefenseCreatureEntity?.List;
        if (listDefenseCreatureEntity == null)
            return;
        for (int i = 0; i < listDefenseCreatureEntity.Count; i++)
        {
            var creatureEntity = listDefenseCreatureEntity[i];
            if (creatureEntity == null || creatureEntity.fightCreatureData == null || creatureEntity.IsDead())
                continue;
            creatureEntity.fightCreatureData.RefreshBaseAttribute();
            creatureEntity.RefreshLifeBarProgress();
        }
    }
    #endregion

    #region 重新挑战
    /// <summary>
    /// 当前战斗是否支持重新挑战（系统界面「重新挑战」按钮显隐依据）
    /// 默认不支持；支持的模式重写为 true 并实现 <see cref="CreateRestartFightData"/>。
    /// 无尽模式(只能挑战一次,无论输赢/中途放弃挑战后该传送门世界即消耗)与终焉议会(暴力说服一次性)明确不支持。
    /// </summary>
    /// <returns>true=支持重新挑战</returns>
    public virtual bool IsCanRestartFight()
    {
        return false;
    }

    /// <summary>
    /// 构建重新挑战用的全新战斗数据（支持重开的子类重写；返回 null 表示不支持）
    /// </summary>
    /// <returns>从头开始挑战的战斗数据</returns>
    protected virtual FightBean CreateRestartFightData()
    {
        return null;
    }

    /// <summary>
    /// 重新挑战：放弃当前战斗进度，以同一世界/同一配置从头重新进入战斗场景（不返回基地）
    /// <para>由系统界面(UIGameSystem)的「重新挑战」按钮触发，仅游戏中(Gaming)状态可触发。</para>
    /// <para>重开=全新挑战：清理深渊馈赠、还原阵容生物战斗状态、本场已入账的魔晶/经验先落盘再重开；</para>
    /// <para>终焉议会 EndGame 消耗型议案在此不消耗（与 ExitFightAndReturnToBase 中途退出同口径，议案延续到重开后的战斗）。</para>
    /// </summary>
    public void RestartFight()
    {
        //仅支持重开的模式且游戏中状态可触发
        if (!IsCanRestartFight() || gameState != GameStateEnum.Gaming)
            return;
        FightBean restartFightData = CreateRestartFightData();
        if (restartFightData == null)
            return;
        UIHandler.Instance.ShowMask(1, null, () =>
        {
            //清理深渊馈赠数据(重开=全新挑战, 不携带本场已选馈赠)
            BuffHandler.Instance.manager.ClearAbyssalBlessing();
            //还原阵容生物战斗状态(Fight/Rest → Idle)，新战斗重新读取阵容时卡片全部从头开始
            RestoreDefenseCreatureFightState();
            //保存用户数据(本场已拾取魔晶/已发经验等即时入账数据统一落盘)
            GameDataHandler.Instance.manager.SaveUserData();
            //重新进入战斗场景(内部 ClearWorldData 会走当前逻辑的 ClearGame 完整清理, 再按新数据重开)
            WorldHandler.Instance.EnterGameForFightScene(restartFightData);
        }, false);
    }
    #endregion

    #region 传送门世界消耗
    /// <summary>
    /// 消耗本场战斗对应的传送门世界（无尽=输赢或中途放弃均消耗；挑战100勇士=仅输赢结算后消耗，中途放弃保留世界）
    /// <para>仅从传送门随机数据中移除该世界，不回满刷新次数；下次打开传送门UI时 InitMap 按数量缺口自动补生成一个新世界，其余世界保持不变。</para>
    /// <para>征服模式不走此方法（征服=通关全换地图 + 回满刷新次数）。</para>
    /// </summary>
    /// <returns>true=已从传送门列表中移除该世界</returns>
    protected bool ConsumeCurrentPortalWorld()
    {
        GameWorldInfoRandomBean worldRandom = fightData?.GetGameWorldInfoRandomData();
        if (worldRandom == null)
            return false;
        return GameDataHandler.Instance.manager.GetUserData().GetUserTempData().RemovePortalWorldInfoRandomData(worldRandom);
    }
    #endregion

    #region 工具

    /// <summary>
    /// 弹出BOSS特写UI
    /// 在BOSS出现时展示一组BOSS的特写(UIDialogBossShow 内部会短暂放慢时间并自动关闭)
    /// </summary>
    /// <param name="bossNpcIds">本次出现的所有BOSS的npcId</param>
    protected void ShowBossDialog(List<long> bossNpcIds)
    {
        if (bossNpcIds == null || bossNpcIds.Count == 0)
            return;
        DialogBossShowBean dialogBossShowData = new DialogBossShowBean();
        dialogBossShowData.npcIds = bossNpcIds;
        UIHandler.Instance.ShowDialogBossShow(dialogBossShowData);
    }

    /// <summary>
    /// 结束当前战斗并返回基地
    /// <para>由系统界面(UIGameSystem)的"结束战斗"按钮触发，主动放弃当前战斗回到基地。</para>
    /// <para>存盘前清理深渊馈赠、还原阵容生物战斗状态，避免中间状态写入存档。</para>
    /// </summary>
    public virtual void ExitFightAndReturnToBase()
    {
        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        UIHandler.Instance.ShowMask(1, null, () =>
        {
            //清理深渊馈赠数据
            BuffHandler.Instance.manager.ClearAbyssalBlessing();
            //存盘前还原阵容生物战斗状态(Fight/Rest → Idle)，避免中间状态写入存档导致阵容只剩1个
            RestoreDefenseCreatureFightState();
            //保存用户数据
            GameDataHandler.Instance.manager.SaveUserData();
            //返回基地
            WorldHandler.Instance.EnterGameForBaseScene(userData);
        }, false);
    }

    /// <summary>
    /// 还原我方出战阵容生物的战斗运行时状态
    /// <para>fightData.dlDefenseCreatureData 内为与玩家存档共享引用的生物 Bean，战斗中其 creatureState 会被改成 Fight/Rest 等中间状态。</para>
    /// <para>必须在战斗结束 SaveUserData() 之前调用，把状态归位到待机(Idle)，否则中间状态会被写进存档，导致回基地后阵容生物按 Idle 过滤后"只剩 1 个"。</para>
    /// </summary>
    protected void RestoreDefenseCreatureFightState()
    {
        var listDefenseCreatureData = fightData?.dlDefenseCreatureData?.List;
        if (listDefenseCreatureData == null)
            return;
        for (int i = 0; i < listDefenseCreatureData.Count; i++)
        {
            listDefenseCreatureData[i]?.ClearFightTempData();
        }
    }

    /// <summary>
    /// 通过鼠标拾取魔晶(屏幕空间距离判定,零物理碰撞)
    /// </summary>
    public void PickupCrystalForMouse()
    {
        var crystalRenderer = FightHandler.Instance.manager.fightDropCrystalInstanceRenderer;
        if (!crystalRenderer.IsReady || Mouse.current == null)
            return;
        if (crystalRenderer.TryPickByScreenPoint(Mouse.current.position.ReadValue(), out int crystalIndex))
        {
            //手动点击拾取魔晶时播放点击音效(音量放大 1.5 倍由配置表 volume_scale 控制)
            AudioHandler.Instance.PlaySound(AudioEnum.sound_btn_15);
            PickupCrystalByRenderer(crystalIndex);
        }
    }

    /// <summary>
    /// 通过生物拾取魔晶(生物半径内全部吸起,世界距离判定)
    /// </summary>
    public void PickupCrystalForCreature(FightCreatureEntity fightCreatureEntity, float pickupRadius)
    {
        //如果该生物已经死亡
        if (fightCreatureEntity == null || fightCreatureEntity.IsDead())
        {
            return;
        }
        var crystalRenderer = FightHandler.Instance.manager.fightDropCrystalInstanceRenderer;
        if (!crystalRenderer.IsReady)
            return;
        var pickedList = crystalRenderer.PickBySphere(fightCreatureEntity.creatureObj.transform.position, pickupRadius);
        for (int i = 0; i < pickedList.Count; i++)
        {
            PickupCrystalByRenderer(pickedList[i]);
        }
    }

    /// <summary>
    /// 魔王自动拾取魔晶（按场上掉落顺序 FIFO 取最先掉落的若干颗，由 UpdateGameForDefenseCore 按研究间隔驱动）
    /// </summary>
    /// <param name="count">本次拾取的魔晶颗数（来自研究 DemonLordAutoPickCrystalNum，基础 1）</param>
    public void PickupCrystalForCoreAuto(int count)
    {
        if (count <= 0)
            return;
        var crystalRenderer = FightHandler.Instance.manager.fightDropCrystalInstanceRenderer;
        if (!crystalRenderer.IsReady)
            return;
        var pickedList = crystalRenderer.PickFIFO(count);
        for (int i = 0; i < pickedList.Count; i++)
        {
            PickupCrystalByRenderer(pickedList[i]);
        }
    }

    /// <summary>
    /// 拾取一颗魔晶：置 FlyBack 态飞回魔王核心，到账后由渲染器回调 <see cref="OnDropCrystalArrived"/> 入账。
    /// </summary>
    /// <param name="crystalIndex">拾取查询返回的槽下标(仅当帧有效)</param>
    public void PickupCrystalByRenderer(int crystalIndex)
    {
        //游戏中或结算暂停(结算界面/深渊馈赠选择)期间可拾取；其它状态不拾取
        if (gameState != GameStateEnum.Gaming && gameState != GameStateEnum.Settlement)
            return;
        Vector3 corePos = fightData.fightDefenseCoreCreature.creatureObj.transform.position;
        FightHandler.Instance.manager.fightDropCrystalInstanceRenderer.StartFlyBack(crystalIndex, corePos);
    }

    /// <summary>
    /// 魔晶飞回到账：入账 + 事件通知 + 刷新 UI(由 InitFightConstData 注入渲染器 actionForCrystalArrived)
    /// <para>同帧多颗集中到账(范围拾取批量飞回)时全 UI 刷新按帧合并为一次,避免逐颗重复 RefreshUI。</para>
    /// </summary>
    private void OnDropCrystalArrived(int crystalNum)
    {
        //魔晶回到收集点后入账,入账音效由 AddCrystal 内部统一播放
        UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();
        userData.AddCrystal(crystalNum);
        //事件通知
        EventHandler.Instance.TriggerEvent(EventsInfo.GameFightLogic_DropAddCrystal, crystalNum);
        //刷新所有打开的UI(同帧多颗到账合并为一次)
        if (lastCrystalArriveRefreshFrame != Time.frameCount)
        {
            lastCrystalArriveRefreshFrame = Time.frameCount;
            UIHandler.Instance.RefreshUI();
        }
    }
    #endregion
}
