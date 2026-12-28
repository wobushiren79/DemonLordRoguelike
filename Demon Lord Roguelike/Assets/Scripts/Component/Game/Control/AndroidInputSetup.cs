using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>仅为当前手机 UI 容器启用独立的多点点击，保留项目原有导航、返回键和玩家操作映射。</summary>
[DisallowMultipleComponent]
public sealed class AndroidInputSetup : MonoBehaviour
{
    private InputActionAsset touchActions;
    private InputActionReference touchClick;

    #region 输入模块
    /// <summary>在界面容器创建后绑定，切换场景时不重复挂载。</summary>
    public static void Install()
    {
        var container = UIHandler.Instance.manager.objUIContainer;
        if (container != null && !container.TryGetComponent<AndroidInputSetup>(out _))
            container.AddComponent<AndroidInputSetup>();
    }

    /// <summary>只替换实例上的点击动作，避免 Button 类型合并多个手指，不写入共享输入资产。</summary>
    private void Awake()
    {
        foreach (var scaler in GetComponentsInChildren<CanvasScaler>(true))
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var module = GetComponentInChildren<InputSystemUIInputModule>(true);
        if (module == null || module.leftClick?.action?.type == InputActionType.PassThrough)
            return;
        touchActions = ScriptableObject.CreateInstance<InputActionAsset>();
        var map = touchActions.AddActionMap("Touch");
        var press = map.AddAction("Click", InputActionType.PassThrough, "<Touchscreen>/touch*/press");
#if UNITY_EDITOR
        press.AddBinding("<Mouse>/leftButton");
#endif
        touchClick = InputActionReference.Create(press);
        module.leftClick = touchClick;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private InputAction clickAction;

    /// <summary>监听 UI 模块实际使用的点击动作，兼容已有的多指动作，不改变动作启用状态。</summary>
    private void OnEnable()
    {
        clickAction = GetComponentInChildren<InputSystemUIInputModule>(true)?.leftClick?.action;
        if (clickAction != null)
            clickAction.performed += OnTouchClick;
    }

    /// <summary>仅按下时分发通用点击反馈，移动、松手或取消不重复播放。</summary>
    private static void OnTouchClick(InputAction.CallbackContext context)
    {
        if (context.control.parent is UnityEngine.InputSystem.Controls.TouchControl touch &&
            touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began)
            UIHandler.Instance.HandleForTouchPress(touch);
    }

    /// <summary>容器禁用时解除订阅，防止再次启用或切换场景后重复反馈。</summary>
    private void OnDisable()
    {
        if (clickAction != null)
            clickAction.performed -= OnTouchClick;
        clickAction = null;
    }
#endif

    /// <summary>动作与容器同生命周期，不留跨场景静态引用。</summary>
    private void OnDestroy()
    {
        if (touchActions == null)
            return;
        touchActions.Disable();
        Destroy(touchClick);
        Destroy(touchActions);
    }
    #endregion
}
