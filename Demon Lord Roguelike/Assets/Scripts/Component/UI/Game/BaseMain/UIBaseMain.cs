using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class UIBaseMain : BaseUIComponent
{
    #region 场景操作
    /// <summary>开启基地角色与镜头控制，触控平台挂接安全区操作层。</summary>
    public override void OpenUI()
    {
        base.OpenUI();
        //开启控制
        GameControlHandler.Instance.SetBaseControl();
        //开启摄像头
        CameraHandler.Instance.SetCameraForControl(CinemachineCameraEnum.Base);
        if (AndroidHud.Active)
            AndroidBaseControls.Bind(this, ui_ViewBaseInfoContent, ui_UIViewPressControlForGameBase, OpenMenu);
    }

    /// <summary>
    /// 输入响应(F12/F11 GM 面板、ESC 打开系统界面;故事演出期间由 StoryHandler 关闭 CanInputActionStarted 总开关,本方法整体不派发)
    /// </summary>
    public override void OnInputActionForStarted(InputActionUIEnum inputType, InputAction.CallbackContext callback)
    {
        base.OnInputActionForStarted(inputType, callback);
        if (inputType == InputActionUIEnum.F12)
        {
            // GM 测试面板（编辑器内恒可用；正式包由打包工具的「开启 GM 模式」选项决定）
            if (ProjectConfigInfo.IsGMMode())
            {
                UIHandler.Instance.OpenUIAndCloseOther<UITestBase>();
            }
        }
        else if (inputType == InputActionUIEnum.F11)
        {
            // GM GUI 面板（F11 开关，再按一次关闭；与 F12 同一 GM 开关门控）
            if (ProjectConfigInfo.IsGMMode())
            {
                TestGameMasterGUI.Toggle();
            }
        }
        else if (inputType == InputActionUIEnum.ESC)
        {
            OpenMenu();
        }
    }

    /// <summary>触屏菜单与 ESC 共用基地系统页入口和返回路径。</summary>
    private void OpenMenu()
    {
        UIHandler.Instance.OpenUIAndCloseOther<UIGameSystem>((ui) => ui.enterType = UIGameSystem.EnterTypeBase);
    }
    #endregion

    public override void RefreshUI(bool isOpenInit = false)
    {
        base.RefreshUI(isOpenInit);
        RefreshUIData();
    }

    /// <summary>
    /// 刷新UI数据
    /// </summary>
    public void RefreshUIData()
    {

    }
}
