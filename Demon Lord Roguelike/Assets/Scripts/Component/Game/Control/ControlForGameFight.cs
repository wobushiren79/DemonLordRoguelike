using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using static UnityEngine.InputSystem.InputAction;

public class ControlForGameFight : BaseControl
{
    [HideInInspector]
    public InputAction inputActionMove;
    //public InputAction inputActionMoveMouse;

    public InputAction inputActionUseL;
    public InputAction inputActionUseR;
    //删除生物模式开关(快捷键 C)，来源于 Player 输入映射的 "C" 动作
    public InputAction inputActionDeleteCreature;

    [Header("镜头移动速度")]
    public float speedForCameraMoveX = 5f;
    public float speedForCameraMoveZ = 5f;
    public bool isUserRClick = false;
    public bool isUserLClick = false;

    //是否正在拖拽摄像头
    public bool isDraggingCamera = false;
    protected float speedForDargCamera = 500f;

    private Vector3 dragCameraOrigin;

    public void Awake()
    {
        if (AndroidHud.Active)
            return;
        inputActionMove = InputHandler.Instance.manager.GetInputPlayerData(InputActionPlayerEnum.Move);
        //inputActionMoveMouse = InputHandler.Instance.manager.GetInputPlayerData(InputActionPlayerEnum.MoveMouse);

        inputActionUseL = InputHandler.Instance.manager.GetInputPlayerData(InputActionPlayerEnum.UseL);
        inputActionUseL.started += HandleForUseLDown;
        inputActionUseL.canceled += HandleForUseLUp;

        inputActionUseR = InputHandler.Instance.manager.GetInputPlayerData(InputActionPlayerEnum.UseR);
        inputActionUseR.started += HandleForUseRDown;
        inputActionUseR.canceled += HandleForUseRUp;

        //删除生物模式开关(C)，按下时触发(替代旧的 Input.GetKeyDown(KeyCode.C) 轮询)
        inputActionDeleteCreature = InputHandler.Instance.manager.GetInputPlayerData(InputActionPlayerEnum.C);
        inputActionDeleteCreature.started += HandleForDeleteCreatureToggle;
    }
    public void OnDestroy()
    {
        if (AndroidHud.Active)
            return;
        inputActionUseL.started -= HandleForUseLDown;
        inputActionUseL.canceled -= HandleForUseLUp;
        inputActionUseR.started -= HandleForUseRDown;
        inputActionUseR.canceled -= HandleForUseRUp;
        inputActionDeleteCreature.started -= HandleForDeleteCreatureToggle;
    }

    public void Update()
    {
        if (AndroidHud.Active)
            return;
        HandleForMoveMouseUpdate();
    }

    public void FixedUpdate()
    {
        if (AndroidHud.Active)
            return;
        HandleForMoveUpdate();
        HandleForClickDropUpdate();
    }

    public override void EnabledControl(bool enabled)
    {
        base.EnabledControl(enabled);
        if (!enabled)
            return;
        GameControlHandler.Instance.manager.controlTargetForEmpty.SetActive(true);
    }

    /// <summary>
    /// 移动处理
    /// </summary>
    public void HandleForMoveUpdate()
    {
        if (!enabledControl)
            return;
        Vector2 moveData = inputActionMove.ReadValue<Vector2>();
        if (moveData.x == 0 && moveData.y == 0)
        {

        }
        else
        {
            Vector3 targetMoveOffset = new Vector3(moveData.x * Time.deltaTime * speedForCameraMoveX, 0, moveData.y * Time.deltaTime * speedForCameraMoveZ);
            var targetMove = GameControlHandler.Instance.manager.controlTargetForEmpty;
            targetMove.transform.position = targetMove.transform.position + targetMoveOffset;
            ClampCameraPosition();
        }
    }

    /// <summary>
    /// 删除生物模式快捷键(C)处理：
    /// 按 C 快速启动删除生物功能；删除生物功能已启动时再次按 C 关闭。
    /// 由 Player 输入映射的 "C" 动作 started 回调驱动(替代旧的 Input.GetKeyDown(KeyCode.C) 轮询)。
    /// </summary>
    /// <param name="callback">输入回调上下文</param>
    public void HandleForDeleteCreatureToggle(CallbackContext callback)
    {
        if (!enabledControl)
            return;
        GameFightLogic gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        if (gameFightLogic == null)
            return;
        //已处于删除模式：再次按 C 关闭删除生物功能
        if (gameFightLogic.selectCreatureDestory != null)
        {
            gameFightLogic.UnSelectCreatureDestroy();
        }
        //未处于删除模式：按 C 启动删除生物功能
        else
        {
            gameFightLogic.SelectCreatureDestroy();
        }
    }

    /// <summary>
    /// 鼠标拖拽移动镜头：拖拽状态(isDraggingCamera)与起点(dragCameraOrigin)由鼠标右键 InputAction
    /// (UseR)在 HandleForUseRDown/Up 中维护；此处仅在拖拽中按鼠标位移驱动镜头(经 InputSystem 读取鼠标位置)。
    /// </summary>
    public void HandleForMoveMouseUpdate()
    {
        if (!enabledControl)
            return;
        if (isDraggingCamera && Mouse.current != null)
        {
            Vector3 mousePos = Mouse.current.position.ReadValue();
            Vector3 pos = Camera.main.ScreenToViewportPoint(mousePos - dragCameraOrigin);
            Vector3 targetMoveOffset = new Vector3(-pos.x * Time.deltaTime * speedForDargCamera, 0, -pos.y * Time.deltaTime * speedForDargCamera);

            var targetMove = GameControlHandler.Instance.manager.controlTargetForEmpty;
            targetMove.transform.position = targetMove.transform.position + targetMoveOffset;
            ClampCameraPosition();
            dragCameraOrigin = mousePos;
        }
    }

    #region 镜头限位

    /// <summary>战斗跟随相机的 Z 偏移，对应 CameraData/CMFollow.FollowOffset.z。</summary>
    private const float CM_FIGHT_FOLLOW_OFFSET_Z = -8f;

    /// <summary>
    /// 按当前战斗场景配置限制战斗镜头锚点的 X/Z 位置，供键盘移动和鼠标拖拽共用。
    /// </summary>
    public void ClampCameraPosition()
    {
        var targetMove = GameControlHandler.Instance.manager.controlTargetForEmpty;
        var fightData = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>()?.fightData;
        FightSceneBean fightScene = fightData != null && fightData.gameFightType != GameFightTypeEnum.DoomCouncil && fightData.fightSceneId > 0
            ? FightSceneCfg.GetItemData(fightData.fightSceneId)
            : null;
        targetMove.transform.position = ClampCameraTargetPosition(targetMove.transform.position, fightScene);
    }

    /// <summary>
    /// 按场景配置的实际相机世界 X/Z 范围限制镜头锚点位置，供开场和镜头移动共用。
    /// </summary>
    /// <param name="targetPosition">待限制的镜头锚点位置</param>
    /// <param name="fightScene">当前战斗场景配置，null 时使用默认范围</param>
    /// <returns>限制后的镜头锚点位置</returns>
    internal static Vector3 ClampCameraTargetPosition(Vector3 targetPosition, FightSceneBean fightScene)
    {
        FightSceneBean.GetCameraMoveLimit(fightScene, out Vector2 xLimit, out Vector2 zLimit);
        // CMFollow 的 X/Z 偏移为 0/-8，将实际相机世界范围换算成锚点范围。
        targetPosition.x = Mathf.Clamp(targetPosition.x, xLimit.x, xLimit.y);
        targetPosition.z = Mathf.Clamp(targetPosition.z, zLimit.x - CM_FIGHT_FOLLOW_OFFSET_Z, zLimit.y - CM_FIGHT_FOLLOW_OFFSET_Z);
        return targetPosition;
    }

    #endregion

    /// <summary>
    /// 点击拾取物品
    /// </summary>
    public void HandleForClickDropUpdate()
    {
        if (!enabledControl)
            return;
        GameFightLogic gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        if (gameFightLogic == null)
            return;
        if (CheckUtil.CheckIsPointerUI())
            return;
        //处于选择状态(待放置卡片/删除生物模式)时不拾取
        if (gameFightLogic.HasSelectData())
            return;
        float inputValue = inputActionUseL.ReadValue<float>();
        if (inputValue < 1)
            return;
        //拾取水晶
        gameFightLogic.PickupCrystalForMouse();
    }

    /// <summary>
    /// 鼠标左键确认-按下
    /// </summary>
    /// <param name="callback"></param>
    public void HandleForUseLDown(CallbackContext callback)
    {
        isUserLClick = true;
        if (!enabledControl)
            return;
    }

    /// <summary>
    /// 鼠标左键确认-抬起
    /// </summary>
    /// <param name="callback"></param>
    public void HandleForUseLUp(CallbackContext callback)
    {
        isUserLClick = false;
        if (!enabledControl)
            return;
        if (CheckUtil.CheckIsPointerUI())
            return;
        GameFightLogic gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        //如果有选择的物体 放置物体
        if (gameFightLogic.selectCreature != null)
        {
            //如果是选择的生物
            gameFightLogic.PutCard();
            return;
        }
        if (gameFightLogic.selectCreatureDestory != null)
        {
            //如果是选择的删除生物
            gameFightLogic.SelectCreatureDestoryHandle();
            return;
        }
    }

    /// <summary>
    /// 鼠标右键取消-按下
    /// </summary>
    /// <param name="callback"></param>
    public void HandleForUseRDown(CallbackContext callback)
    {
        isUserRClick = true;
        //仅鼠标右键触发镜头拖拽：记录拖拽起点并进入拖拽状态(替代旧的 Input.GetMouseButtonDown(1))
        if (callback.control != null && callback.control.device is Mouse && Mouse.current != null)
        {
            isDraggingCamera = true;
            dragCameraOrigin = Mouse.current.position.ReadValue();
        }
        if (!enabledControl)
            return;
    }

    /// <summary>
    /// 鼠标右键取消-抬起
    /// </summary>
    /// <param name="callback"></param>
    public void HandleForUseRUp(CallbackContext callback)
    {
        isUserRClick = false;
        //右键抬起：退出镜头拖拽状态(替代旧的 Input.GetMouseButtonUp(1))
        isDraggingCamera = false;
        if (!enabledControl)
            return;
        if (CheckUtil.CheckIsPointerUI())
            return;

        GameFightLogic gameFightLogic = GameHandler.Instance.manager.GetGameLogic<GameFightLogic>();
        //右键抬起取消当前选择(待放置卡片/删除生物模式，二者共用同一清空逻辑)
        if (gameFightLogic.HasSelectData())
        {
            gameFightLogic.ClearSelectData();
        }
    }
}
