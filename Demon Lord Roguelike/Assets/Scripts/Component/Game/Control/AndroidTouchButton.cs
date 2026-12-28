using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Input System UI 模块派发的独立触点，同一控件从按下到松开只认一根手指。</summary>
public sealed class AndroidTouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IDragHandler
{
    public TextMeshProUGUI Label;
    public Image Background;
    public Sprite PressedSprite;
    public Action<PointerEventData> Down, Drag, Up;
    public Action Click, Canceled;
    private int? owner;

    #region 触点处理
    /// <summary>摇杆和手牌按各自阈值处理移动，关闭 EventSystem 的第二重阈值。</summary>
    public void OnInitializePotentialDrag(PointerEventData data)
    {
        data.useDragThreshold = false;
    }

    /// <summary>首次按压绑定指针，避免第二指覆盖第一指。</summary>
    public void OnPointerDown(PointerEventData data)
    {
        if (owner.HasValue || data.button != PointerEventData.InputButton.Left || !AndroidHud.CanInteract)
            return;
        owner = data.pointerId;
        if (PressedSprite != null)
            Background.overrideSprite = PressedSprite;
        Down?.Invoke(data);
    }

    /// <summary>允许拖出控件，滑过另一控件不会把触点移交给它。</summary>
    public void OnDrag(PointerEventData data)
    {
        if (owner == data.pointerId && AndroidHud.CanInteract)
            Drag?.Invoke(data);
    }

    /// <summary>抬起时先清理归属，回调可以安全切换界面。</summary>
    public void OnPointerUp(PointerEventData data)
    {
        if (owner != data.pointerId)
            return;
        if (!AndroidHud.CanInteract || AndroidHud.WasCanceled(data))
        {
            Cancel();
            return;
        }
        Release();
        bool inside = data.pointerCurrentRaycast.gameObject == gameObject;
        Up?.Invoke(data);
        if (inside && isActiveAndEnabled && AndroidHud.CanInteract)
            Click?.Invoke();
    }

    /// <summary>失焦或锁屏不会提交点击。</summary>
    private void Cancel()
    {
        if (!owner.HasValue)
            return;
        Release();
        Canceled?.Invoke();
    }

    /// <summary>触点释放后恢复选中或常态样式，透明手势层无需更改图片。</summary>
    private void Release()
    {
        owner = null;
        if (PressedSprite != null)
            Background.overrideSprite = null;
    }

    /// <summary>故事或弹窗可能在按住期间出现。</summary>
    private void Update()
    {
        if (owner.HasValue && !AndroidHud.CanInteract)
            Cancel();
    }

    /// <summary>隐藏时释放触点。</summary>
    private void OnDisable()
    {
        Cancel();
    }

    /// <summary>后台切换期间可能没有下一帧。</summary>
    private void OnApplicationPause(bool paused)
    {
        if (paused)
            Cancel();
    }

    /// <summary>系统浮窗打断时取消拖拽。</summary>
    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            Cancel();
    }
    #endregion
}
