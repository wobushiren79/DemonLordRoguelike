---
name: ui-framework
description: Demon Lord Roguelike 游戏的UI框架开发指南。使用此SKILL当需要创建或修改UI界面、弹窗(Dialog)、气泡(Popup)、提示(Toast)等，包括UI脚本创建、UI管理、UI事件处理等。
watched_files:
  - Assets/FrameWork/Scripts/Base/BaseUIInit.cs
  - Assets/FrameWork/Scripts/Base/BaseUIView.cs
  - Assets/FrameWork/Scripts/Base/BaseUIComponent.cs
  - Assets/FrameWork/Scripts/Component/UI/DialogView.cs
  - Assets/FrameWork/Scripts/Component/UI/PopupShowView.cs
  - Assets/FrameWork/Scripts/Component/UI/ToastView.cs
  - Assets/FrameWork/Scripts/Component/Manager/UIManager.cs
  - Assets/FrameWork/Scripts/Component/Handler/UIHandler.cs
  - Assets/FrameWork/Scripts/Enums/BaseGameEnum.cs
  - Assets/FrameWork/Editor/Base/Window/BaseUICreateWindow.cs
  - Assets/FrameWork/Editor/ScriptsTemplates/
  - Assets/Scripts/Component/UI/Game/
  - Assets/Scripts/Component/UI/Dialog/
  - Assets/Scripts/Component/UI/Popup/
  - Assets/Scripts/Component/UI/Toast/
  - Assets/Scripts/Component/UI/Common/
  - Assets/Prefabs/UI/
---

# UI框架开发指南

> 📌 **关联文档**: `MD/ProjectUI.md` - 完整的UI清单和框架说明
> 
> ⚠️ **更新提示**: 新增UI后请同时更新本文档和 `MD/ProjectUI.md`

---

## 核心概念

### UI类型体系

```
UITypeEnum
├── UIBase = 0       // 普通UI（游戏主界面、功能界面）
├── Dialog = 1       // 弹窗（确认框、选择框）
├── Toast = 2        // 提示（浮动通知）
├── Popup = 3        // 气泡（悬浮详情）
├── Overlay = 4      // 遮罩（屏幕锁定、加载遮罩）
└── Model3D = 5      // 3D模型展示
```

### UI继承体系

```
BaseUIInit                              // UI初始化基类
│   - AutoLinkUI() 自动绑定UI控件
│   - RegisterButtons() 注册按钮点击
│   - OpenUI() / CloseUI() 打开/关闭
│   - 事件系统：RegisterEvent / TriggerEvent
│
├── BaseUIComponent                     // UI组件基类
│   │   - uiManager 引用
│   │   - uiCloseType 关闭类型 (Hide/Destory)
│   │
│   └── UIViewXXX (各类UI组件)
│
└── BaseUIView                          // UI视图基类
    │   - rectTransform 缓存
    │   - uiSizeOriginal 原始大小
    │
    ├── 普通UI (UIBaseMain, UIFightMain...)
    ├── DialogView                      // 弹窗基类
    ├── PopupShowView                   // 气泡基类
    └── ToastView                       // 提示基类
```

### 命名前缀规范

| 类型 | 前缀 | 示例 |
|------|------|------|
| 普通UI | `UI` | `UIBaseMain`, `UIFightMain` |
| 弹窗 | `UIDialog` | `UIDialogNormal`, `UIDialogSelect` |
| 气泡 | `UIPopup` | `UIPopupItemInfo` |
| 提示 | `UIToast` | `UIToastNormal` |
| 组件 | `UIView` | `UIViewCreatureCardItem` |

---

## 创建新UI

### 方式一：使用编辑器工具（推荐）

1. **打开UI创建工具**
   - 菜单：`框架/工具弹窗/UI脚本创建`
   - 或点击Toolbar上的`UI脚本创建`按钮

2. **选择脚本类型**
   - `UI 脚本` - 普通UI（继承BaseUIView）
   - `View 脚本` - UI组件（继承BaseUIComponent）
   - `Dialog 脚本` - 弹窗（继承DialogView）
   - `Popup 脚本` - 气泡（继承PopupShowView）
   - `Toast 脚本` - 提示（继承ToastView）
   - `Common 脚本` - 通用组件

3. **设置模块名和路径**
   - 模块名：用于生成子目录
   - 生成路径：脚本保存位置

4. **点击生成**
   - 自动生成脚本文件
   - 自动添加组件到Prefab

### 方式二：手动创建

#### 1. 创建普通UI

```csharp
// Assets/Scripts/Component/UI/Game/XXX/UIExample.cs
using UnityEngine;
using UnityEngine.UI;

public class UIExample : BaseUIView
{
    // UI控件（命名规范：ui_xxx）
    public Button ui_Submit;
    public Text ui_Title;
    public Image ui_Icon;
    
    // 数据
    private ExampleData data;

    public override void Awake()
    {
        base.Awake();
        // 初始化代码
    }

    public override void OpenUI()
    {
        base.OpenUI();
        // 打开时逻辑
    }

    public override void RefreshUI(bool isOpenInit = false)
    {
        base.RefreshUI(isOpenInit);
        // 刷新UI数据
        if (data == null) return;
        ui_Title.text = data.title;
    }

    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        if (viewButton == ui_Submit)
        {
            OnClickSubmit();
        }
    }

    public void SetData(ExampleData data)
    {
        this.data = data;
        RefreshUI();
    }

    private void OnClickSubmit()
    {
        // 按钮点击逻辑
        UIHandler.Instance.CloseUI<UIExample>();
    }
}
```

#### 2. 创建弹窗

```csharp
// Assets/Scripts/Component/UI/Dialog/UIDialogExample.cs
using UnityEngine;

public class UIDialogExample : DialogView
{
    // 自定义控件
    public InputField ui_Input;
    
    public override void SetData(DialogBean dialogData)
    {
        base.SetData(dialogData);
        // 自定义数据设置
        if (dialogData.customData is string text)
        {
            ui_Input.text = text;
        }
    }

    public override void SubmitOnClick()
    {
        // 获取输入值
        string inputValue = ui_Input.text;
        dialogData.actionSubmit?.Invoke(this, dialogData);
        if (dialogData.isDestroySubmit)
            DestroyDialog();
    }
}
```

#### 3. 创建气泡

```csharp
// Assets/Scripts/Component/UI/Popup/UIPopupExample.cs
using UnityEngine;

public class UIPopupExample : PopupShowView
{
    public Text ui_Content;
    
    public override void SetData(PopupBean popupData)
    {
        base.SetData(popupData);
        ui_Content.text = popupData.content;
    }
}
```

> **气泡默认带出现/消失动画**：`PopupShowView` 已内建 DOScale 弹出(0→1, OutBack)/缩回(→0, InBack)+可选淡出（代码 GetOrAdd CanvasGroup），`UIHandler.ShowPopup/HidePopup` 已收口走 `ShowWithAnim()`/`HideWithAnim()`，无需子类做任何事即获得动画。
>
> - **开关字段**：`isAnimForShow`/`isAnimForHide`/`isAnimWithFade`（默认均 true）、`animForShowDuration`=0.18、`animForHideDuration`=0.12；子类在 Awake 置 false 即回到旧瞬显瞬隐行为。
> - **virtual 方法**：`AnimForShow()`/`AnimForHide(Action onComplete)`/`ShowWithAnim()`/`HideWithAnim()`/`KillPopupAnim()`/`ResetPopupAnimState()`，可 override 定制动画。
> - **中断恢复**：隐藏动画播放中再次 `ShowWithAnim()` 会 Kill 隐藏 Tween 重播出现动画；`HideWithAnim()` 有 `isHidingForAnim` 防重入，播完才真正 `ShowObj(false)`。
> - 动画全部 `SetUpdate(Normal, true)` unscaled；只做 scale+fade 无位移（与 PopupShowView 每帧位置弹簧共存）；绕 pivot 角弹出=pivot 恒在靠鼠标一角即从指针处弹出。

#### 4. 创建View组件

```csharp
// Assets/Scripts/Component/UI/Common/XXX/UIViewExampleItem.cs
using UnityEngine;
using UnityEngine.UI;

public class UIViewExampleItem : BaseUIComponent
{
    public Image ui_Icon;
    public Text ui_Name;
    
    private ItemData itemData;

    public void SetData(ItemData data)
    {
        this.itemData = data;
        ui_Name.text = data.name;
        ui_Icon.sprite = data.icon;
    }
}
```

### 3. Prefab放置规范

| UI类型 | Prefab路径 | 命名规范 |
|--------|-----------|---------|
| 普通UI | `Assets/Prefabs/UI/Game/` | `UIExample` |
| 弹窗 | `Assets/Prefabs/UI/Dialog/` | `UIDialogExample` |
| 气泡 | `Assets/Prefabs/UI/Popup/` | `UIPopupExample` |
| 提示 | `Assets/Prefabs/UI/Toast/` | `UIToastExample` |

---

## UI管理器使用

### UIHandler 核心API

```csharp
// 单例访问
UIHandler.Instance

// ==================== 打开/关闭UI ====================

// 打开UI
UIHandler.Instance.OpenUI<UIExample>();

// 打开UI并设置数据
UIHandler.Instance.OpenUI<UIExample>((ui) =>
{
    ui.SetData(data);
});

// 打开UI并指定层级
UIHandler.Instance.OpenUI<UIExample>(layer: 1);

// 打开指定名称的UI(名字=类名=Resources/UI/预制体名;无缓存实例时按名字加载创建,无需泛型)
UIHandler.Instance.OpenUI("UIExample");

// 关闭UI
UIHandler.Instance.CloseUI<UIExample>();

// 关闭指定名称的UI
UIHandler.Instance.CloseUI("UIExample");

// 关闭所有UI
UIHandler.Instance.CloseAllUI();

// 打开UI并关闭其他
UIHandler.Instance.OpenUIAndCloseOther<UIExample>();

// ==================== 获取UI ====================

// 获取UI实例
UIExample ui = UIHandler.Instance.GetUI<UIExample>();

// 获取当前打开的UI
BaseUIComponent openUI = UIHandler.Instance.GetOpenUI();

// 获取当前打开UI的名称
string uiName = UIHandler.Instance.GetOpenUIName();

// ==================== 刷新UI ====================

// 刷新指定UI
UIHandler.Instance.RefreshUI<UIExample>();

// 刷新当前打开的UI
UIHandler.Instance.RefreshUI();

// 刷新所有UI
UIHandler.Instance.RefreshAllUI();

// ==================== 弹窗 ====================

// 显示普通弹窗
DialogBean dialogData = new DialogBean("标题", "内容", "确定", "取消");
dialogData.actionSubmit = (dialog, data) => { /* 确认操作 */ };
UIHandler.Instance.ShowDialog<UIDialogNormal>(dialogData);

// 显示选择弹窗
DialogBean selectData = new DialogBean(DialogEnum.Select, "选择", "选项1|选项2|选项3");
selectData.actionSubmit = (dialog, data) => 
{
    int selectedIndex = dialogData.selectIndex;
};
UIHandler.Instance.ShowDialog<UIDialogSelect>(selectData);

// 关闭所有弹窗
UIHandler.Instance.manager.CloseAllDialog();

// ==================== Toast提示 ====================

// 普通提示
UIHandler.Instance.ToastHint<UIToastNormal>("保存成功！");

// 带图标的提示
UIHandler.Instance.ToastHint<UIToastNormal>(iconSprite, "获得道具");

// 指定显示时间
UIHandler.Instance.ToastHint<UIToastNormal>("提示内容", 3f);

// ==================== 气泡Popup ====================

// 显示气泡（默认带出现动画：DOScale 弹出+淡出，经 PopupShowView.ShowWithAnim 收口）
PopupBean popupData = new PopupBean(PopupEnum.ItemInfo, targetTransform);
UIHandler.Instance.ShowPopup<UIPopupItemInfo>(popupData);

// 隐藏气泡（默认带消失动画，经 PopupShowView.HideWithAnim 收口）
UIHandler.Instance.HidePopup(PopupEnum.ItemInfo);

// ==================== 屏幕锁定 ====================

// 锁定屏幕（禁止点击）
UIHandler.Instance.ShowScreenLock();

// 解锁屏幕
UIHandler.Instance.HideScreenLock();
```

---

## ⚠️ 通用控件优先原则（强制约束）

**凡是有通用解决方案的 UI 需求，必须优先调用 UIHandler 上的现成方法，禁止在业务 UI 中自己造轮子。**

业务侧每次写"动画期间挂个 CanvasGroup 拦点击"、"自己拼一个确认框"、"自加 Toast Text"这类代码前，**先翻 UIHandler.cs 找现成方法**。

### 常见通用需求 → 框架方法对照表

| 业务需求 | ❌ 不要这样做 | ✅ 必须这样做 |
|---------|------------|------------|
| 动画 / 异步流程中阻挡点击 | 自挂 `CanvasGroup` + `interactable=false`、自加全屏 `Image(raycastTarget)`、自维护 isAnimating + 关闭按钮 interactable | `UIHandler.Instance.ShowScreenLock()` / `HideScreenLock()` |
| 普通提示信息 | 自写飘字、自做 Tween 隐藏 | `UIHandler.Instance.ToastHint<UIToastNormal>(content)` |
| 确认 / 选择 / 输入弹窗 | 自拼 UI + 按钮回调 | `UIHandler.Instance.ShowDialog<UIDialogNormal/UIDialogSelect/...>(dialogBean)` |
| 悬浮详情气泡 | 自加 Tooltip 子物体 + 跟随逻辑 | `UIHandler.Instance.ShowPopup<UIPopupXXX>(popupBean)` |
| 打开新 UI 并关掉当前所有 | 手动逐个 CloseUI 再 OpenUI | `UIHandler.Instance.OpenUIAndCloseOther<T>()` |
| 刷新所有打开 UI | 自维护刷新列表 | `UIHandler.Instance.RefreshAllUI()` |
| 关闭所有弹窗 | 自循环关 | `UIHandler.Instance.manager.CloseAllDialog()` |

### 判断流程

新代码遇到 UI 通用需求时：

1. **先查** `UIHandler.cs` 是否已有同类方法（关键字：`Show*` / `Hide*` / `Open*` / `Close*` / `Toast*` / `Popup*` / `Dialog*` / `ScreenLock`）。
2. **再查** `BaseUIView` / `BaseUIComponent` / `BaseUIInit` / `BaseUIManager` 基类是否已封装。
3. **都没有**再考虑业务侧实现 —— 若评估为"通用能力"，应**沉淀到 UIHandler / 基类**而非在业务 UI 内私有实现，并同步更新本文档的对照表。

### 典型案例：动画期间防止多次点击

❌ **错误做法**（自维护遮罩，散落各处难维护）：

```csharp
private CanvasGroup canvasGroup;

public void OnClickForSelect(...)
{
    if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    canvasGroup.interactable = false;
    selectedView.AnimForSelect(() =>
    {
        canvasGroup.interactable = true;
        actionForSelect?.Invoke(data);
    });
}
```

✅ **正确做法**（走框架统一通道）：

```csharp
public void OnClickForSelect(...)
{
    if (isAnimating) return;
    isAnimating = true;
    UIHandler.Instance.ShowScreenLock();

    selectedView.AnimForSelect(() =>
    {
        UIHandler.Instance.HideScreenLock();
        actionForSelect?.Invoke(data);
    });
}
```

`ShowScreenLock` 会同时：
- 拉起 Overlay 层的全透明 `UIScreenLock`（`raycastTarget=1`）拦截所有 UI 点击；
- 用 `UIManager.SetUIInputLock(UIInputLockSourceEnum.ScreenLock, true)` 锁住键盘 / 手柄输入；
- `HideScreenLock` 解掉同一来源。**比自挂 CanvasGroup 更彻底、可在跨 UI 流程中复用。**

> 配套保留 `bool isAnimating` 做"同帧重入"双保险（ShowScreenLock 是异步 OpenUI，本帧内仍可能被点到第二次）。

### 全局 UI 输入锁：多来源引用计数（2026-10-27 重构）

`UIManager` 的 `CanClickUIButtons` / `CanInputActionStarted` 已**改为只读属性**（`setUIInputLocker.Count == 0`），加解锁统一走：

```csharp
UIManager.SetUIInputLock(来源, isLock);   // 幂等;来源=UIInputLockSourceEnum(框架层 BaseGameEnum.cs)
```

| 来源常量 | 持有者 | 加锁时机 | 解锁时机 |
|---|---|---|---|
| `UIInputLockSourceEnum.Mask` | `UICommonMask` | `OpenUI` | `OnDisable` |
| `UIInputLockSourceEnum.ScreenLock` | `UIHandler.ShowScreenLock/HideScreenLock` | ShowScreenLock | HideScreenLock |
| `UIInputLockSourceEnum.Story` | `StoryHandler.SetUIInputLockForStory` | 演出开始 | 演出收尾 / 场景切换中断 |

枚举定义在框架层 `Assets/FrameWork/Scripts/Enums/BaseGameEnum.cs`（`None=0` 为非法值/直接忽略）；新增来源=枚举加值，无需改 UIManager。

**为什么要引用计数**：旧实现各处直接写 true/false，遮罩关闭会把故事演出/屏幕锁的锁一并放掉（演出 Fade 步骤就会踩到）；反之屏幕锁隐藏也会提前放行。现在各方只增删自己的来源，全局=集合为空才放行，顺序无关。

**白名单例外**：`BaseUIInit.isIgnoreClickLock`（`[NonSerialized]`，默认 false）为 true 的 UI 不受按钮点击锁限制——`UIGameConversation` 在 `OpenUI` 置 true，保证故事演出期间（全 UI 锁死）对话框仍能点击推进，否则 `PlayTalkOnce` 永远等不到点击。

**遮罩过渡期间的全局输入屏蔽**：`UICommonMask.OpenUI` 加 `Mask` 来源锁（`BaseUIInit` 的按钮注册与快捷键分发本就走这两个门禁，遮罩的 `raycastTarget` 只挡鼠标射线、挡不住键盘，加锁后键盘一路同步封死），`OnDisable` 解 `Mask` 来源——CloseUI/被 `OpenUIAndCloseOther` 关掉/销毁等一切隐藏路径都经 OnDisable 收口。因此场景切换/战斗重开/退出战斗等 `ShowMask` 过渡窗口无需各自再锁输入。

---

## UI生命周期与事件

### 生命周期方法

```csharp
public class UIExample : BaseUIView
{
    public override void Awake()
    {
        base.Awake();
        // 初始化：自动绑定UI控件、注册按钮
    }

    public override void OnEnable()
    {
        base.OnEnable();
        // UI启用时：注册输入事件
    }

    public override void OpenUI()
    {
        base.OpenUI();
        // 打开UI：显示、刷新、播放动画
    }

    public override void RefreshUI(bool isOpenInit = false)
    {
        base.RefreshUI(isOpenInit);
        // 刷新UI数据
    }

    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        // 处理按钮点击
    }

    public override void OnInputActionForStarted(InputActionUIEnum inputType, CallbackContext callback)
    {
        base.OnInputActionForStarted(inputType, callback);
        // 处理快捷键输入
    }

    public override void OnDisable()
    {
        base.OnDisable();
        // UI禁用时
    }

    public override void CloseUI()
    {
        base.CloseUI();
        // 关闭UI：隐藏、注销事件
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        // 销毁时：清理资源
    }
}
```

### UI事件系统

```csharp
// 注册事件
RegisterEvent(EventsInfo.XXX, OnEventTriggered);
RegisterEvent<int>(EventsInfo.XXX, OnEventWithParam);
RegisterEvent<int, string>(EventsInfo.XXX, OnEventWithParams);

// 触发事件
TriggerEvent(EventsInfo.XXX);
TriggerEvent(EventsInfo.XXX, data);

// 注销事件（通常不需要手动调用，CloseUI时自动注销）
UnRegisterAllEvent();
```

---

## 常用代码模板

### 带列表的UI

```csharp
public class UIExampleList : BaseUIView
{
    public ScrollGridVertical ui_List;
    public GameObject pf_Item;
    
    private List<Data> dataList;

    public override void OpenUI()
    {
        base.OpenUI();
        InitList();
    }

    private void InitList()
    {
        ui_List.SetData(dataList.Count, (index, objItem) =>
        {
            UIViewExampleItem item = objItem.GetComponent<UIViewExampleItem>();
            item.SetData(dataList[index]);
        });
    }
}
```

### 带Tab切换的UI

```csharp
public class UIExampleTab : BaseUIView
{
    public Button ui_Tab1;
    public Button ui_Tab2;
    public GameObject ui_Content1;
    public GameObject ui_Content2;
    
    private int currentTab = 0;

    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        if (viewButton == ui_Tab1) SwitchTab(0);
        if (viewButton == ui_Tab2) SwitchTab(1);
    }

    private void SwitchTab(int tabIndex)
    {
        currentTab = tabIndex;
        ui_Content1.SetActive(tabIndex == 0);
        ui_Content2.SetActive(tabIndex == 1);
    }
}
```

### 带确认关闭的UI

```csharp
public class UIExample : BaseUIView
{
    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        if (viewButton.name == "ui_Close")
        {
            ShowCloseConfirm();
        }
    }

    private void ShowCloseConfirm()
    {
        DialogBean dialog = new DialogBean("确认", "是否保存更改？", "保存", "不保存");
        dialog.actionSubmit = (d, data) => 
        {
            SaveAndClose();
        };
        dialog.actionCancel = (d, data) =>
        {
            UIHandler.Instance.CloseUI<UIExample>();
        };
        UIHandler.Instance.ShowDialog<UIDialogNormal>(dialog);
    }
}
```

### 多语言文本绑定

```csharp
public class UIExample : BaseUIView
{
    // 使用UITextLanguageView组件绑定文本key
    public UITextLanguageView ui_TitleText;
    
    public override void Awake()
    {
        base.Awake();
        // 或在代码中设置
        ui_TitleText.SetTextKey("UI_Example_Title");
    }
}
```

---

## 更新UI框架文档

### 何时更新

新增UI后必须同时更新：
1. **SKILL.md** - 添加代码模板和使用示例（如需要）
2. **MD/ProjectUI.md** - 添加UI清单条目

### 更新清单

- [ ] 在对应UI类型分类下添加新UI信息
- [ ] 更新目录结构
- [ ] 更新最后更新时间
- [ ] 更新更新记录表

---

## 文件位置速查

| 功能 | 文件路径 |
|------|----------|
| UI基类 | `Assets/FrameWork/Scripts/Base/BaseUIInit.cs` |
| UI视图基类 | `Assets/FrameWork/Scripts/Base/BaseUIView.cs` |
| UI组件基类 | `Assets/FrameWork/Scripts/Base/BaseUIComponent.cs` |
| 弹窗基类 | `Assets/FrameWork/Scripts/Component/UI/DialogView.cs` |
| 气泡基类 | `Assets/FrameWork/Scripts/Component/UI/PopupShowView.cs` |
| 提示基类 | `Assets/FrameWork/Scripts/Component/UI/ToastView.cs` |
| UI管理器 | `Assets/FrameWork/Scripts/Component/Manager/UIManager.cs` |
| UI处理器 | `Assets/FrameWork/Scripts/Component/Handler/UIHandler.cs` |
| UI类型枚举 | `Assets/FrameWork/Scripts/Enums/BaseGameEnum.cs` |
| UI编辑器 | `Assets/FrameWork/Editor/Base/Window/BaseUICreateWindow.cs` |
| UI脚本模板 | `Assets/FrameWork/Editor/ScriptsTemplates/` |
| 游戏UI目录 | `Assets/Scripts/Component/UI/Game/` |
| 弹窗目录 | `Assets/Scripts/Component/UI/Dialog/` |
| 气泡目录 | `Assets/Scripts/Component/UI/Popup/` |
| 提示目录 | `Assets/Scripts/Component/UI/Toast/` |
| 通用组件目录 | `Assets/Scripts/Component/UI/Common/` |
| Prefab目录 | `Assets/Prefabs/UI/` |
| 完整UI文档 | `MD/ProjectUI.md` |

---

## 相关事件

```csharp
// UI相关事件
EventsInfo.UI_Open                        // UI打开
EventsInfo.UI_Close                       // UI关闭
EventsInfo.UI_Refresh                     // UI刷新

// 弹窗相关
EventsInfo.Dialog_Show                    // 显示弹窗
EventsInfo.Dialog_Close                   // 关闭弹窗

// 背包相关
EventsInfo.Backpack_Item_Change           // 背包道具变化
EventsInfo.UIViewItemBackpack_OnClickSelect // 背包道具点击
EventsInfo.UIViewItemBackpack_OnRightClickSelect // 背包道具右键点击（弹 UIViewItemSelect 选项）

// 生物相关
EventsInfo.Creature_Select                // 选择生物
EventsInfo.Creature_Change                // 生物变化

// 语言切换
EventsInfo.Language_Change                // 语言切换
```

---

## 业务 UI 速记（按需补充，完整清单见 ProjectUI.md）

### UIViewMainLoadItem（存档列表）

- `SetData` 优先展示读档错误态，再区分空槽与可继续的存档。继续、创建和删除的点击处理按同一状态校验，错误记录即使没有存档 ID 也不可进入新建流程。删除确认保存打开对话框时的目标槽。

### UIFightAbyssalBlessing（深渊馈赠选择）

候选卡片由 `HorizontalLayoutGroup` 根据实际可见项单排居中。`FitCardRowToWidth` 按画布宽度缩放整行并预留卡面放大空间。卡面动画作用于 `ContentBG`，因此刷新候选数量或改变窗口尺寸时，布局组仍可调整卡槽位置。详见 `abyssal-blessing-system`。

### 战斗与阵容手牌

安卓及编辑器触控预览使用 `AndroidHud` 动态安全区。`AndroidInputSetup` 只在 UI 容器实例上替换点击动作，独立处理各指，保留 Point 和 ESC。底层场景触摸面在其他区域之后，按钮、手牌、总览、详情先接收射线。`AndroidTouchButton` 以 pointerId 区分触点并检查全局锁、弹窗和系统取消。战斗底栏 `AndroidFightHand` 与原始卡共用状态，`AndroidFightControls` 负责场景，`AndroidFightAim` 负责选格。战后宝箱用独立的底层点按区域，基地和普通议会用 `AndroidBaseControls`。

安卓 Player 的 UI 点击反馈监听 `leftClick.performed`，只处理触点按下，不重复执行按钮业务事件。气泡定位读取 `UIHandler.TouchPosition`，桌面和编辑器保持原鼠标处理。`AndroidHud.SetFrame` 通过 `IconHandler` 复用 UI 图集，普通按钮、按下、选中、总览面板依次用 `ui_border_2`、`ui_border_1`、`ui_border_3`、`ui_border_15`。灰底选中态配白字，纯手势区不创建标签，装饰不能抢射线。

`UIFightMain` 底栏和 `UILineupManager` 上排分别持有 `CreatureCardHand`。容器宽度和卡片模板决定展开容量，窄边悬停、完整牌点击与阵容拖拽共用同一套逻辑槽位。折叠牌从命中侧向内展开，已展开的牌保持当前范围。贴边展开时牌宽与位置同步过渡 0.15 秒，横向移动容错默认为 3 个屏幕像素，随窄边宽度限幅。`UIViewCreatureCardItem` 仅对绑定手牌的实例启用射线筛选，继续使用原按钮与气泡。折叠时停用 Spine 所在图像层，保留数据与事件。下方背包沿用 `ScrollGrid`。详见 [单排折叠手牌](../creature-card-system/SKILL.md#单排折叠手牌)。

### 通用卡背与翻牌

`CardBackGraphic.Create(parent)` 创建填满父矩形、忽略布局和射线的魔眼卡背。`CardFlipAnimation.Play(front, delay, onReveal)` 将已绑定数据的卡面从背面翻至正面。按需保留返回的 `Sequence`，中断时 `Kill()` 即可还原。详见 [通用翻牌](../creature-card-system/SKILL.md#魔眼卡背和通用翻牌)。

`UIGashaponBreak` 的单卡与总览复用此入口，按钮和音效由业务层控制。`WaitForFlips` 等待末张落位，`StopFlips` 在切换面板或禁用时取消队列并释放屏幕锁。

### UIViewBuffShowItem（满值 BUFF 描述）

双属性词条的 `{PercentageSecondary}` 使用实际第二属性倍率。`BuffInfoBean.AddEventValueTextReplacements` 填入死亡税每次掉落价值的 `{ValueRange}`。策反死者的召唤数量、震撼到场的击退距离以实例 `trigger_value` 填 `{Value}`。震撼到场的固定同路前方范围 `{ForwardRange}` 由游戏层 `BuffInfoBean.ApplyFixedEffectText` 填入。


由详情传入稀有度词条来源，行组件决定是否标金数字并应用 TMP 原生扫光。描述占位中 `{Percentage}`=roll后效果率，`{TriggerChance}`=实际触发概率（`trigger_chance`，0按必然触发显示100），两者不得混用。`SetData()` 切到普通词条时恢复实例自己的原材质和映射设置。扫光材质应用前配置 Glow，让 TMP 在赋值时计算字形留边。运行时贴图与材质按原材质及底色全局缓存，最后一个使用过扫光的行销毁时释放。判定和参数见 [creature-card-system](../creature-card-system/SKILL.md)。

编辑模式下的 `游戏/卡牌预览` 使用 `BuildDescriptionReplacements` 生成与游戏一致的描述参数。游戏从前置实体取类型，编辑器从前置配置解析类型。两边通过 `CreateBuffDescriptionShineStyle` 构造材质和贴图，各自管理缓存与释放。编辑器将副本的自动滚动速度设为 0，按窗口时间更新字面 UV 偏移，保证暂停时扫光也冻结。

### UIGameSystem（ESC 系统界面）

`Assets/Scripts/Component/UI/Game/GameSystem/UIGameSystem.cs` 基地模式的「返回主界面」与「退出游戏」分别由 `OnClickForBackMain` / `OnClickForExitGame` 先调用 `UIHandler.ShowDialogNormal`，使用 UIText 505 / 506；原 `SaveUserData()` 与跳转/退出逻辑只放在 `actionSubmit` 中，取消不执行退出。战斗模式的结束战斗 503、重新挑战 504 确认流程保持不变。

### UIGameSettingForDisplay（画质设置）

`Assets/Scripts/Component/UI/Game/GameSetting/UIGameSettingForDisplay.cs` 通过 `UIGameSettingBase.CreatureItemForCheckBox` 在共用 `ui_List` 动态创建开关，无需为新增条目修改设置 prefab。弹道/物品阴影使用 `GameConfigBean.bulletShadow/itemShadow`（默认开，UIText 42005/42006）；「场景杂物阴影」使用 `sceneClutterShadow`（默认关，UIText 42007），回调经 `WorldHandler.GetCurrentScenePrefab<ScenePrefabForFight>(Fight)` 调 `SetFlowerSeaShadows` 即时更新当前花海，进场时再次应用，保存沿用 `UIGameSetting.CloseUI → SaveGameConfig`。新增文本须同步 `excel_language` 的 UIText 与 `excel_ui_text` 登记表。

### UICreatureVat（魔物进阶 / CreatureVat 培养槽）

进阶实际生成与详情预览共用目标魔物过滤和 `BuffBean.GetInheritedValueRange` / `GetInheritedRateRange`。单属性召唤 CD、耗魔减免取最负的素材率作为随机上界，满减免不会洗弱。


`Assets/Scripts/Component/UI/Game/CreatureVat/UICreatureVat.cs`，魔物进阶主界面（升稀有度 + 授予稀有度 BUFF）：

- **打开时切到目标容器（`indexVatForOpen`）**：`OpenUI` 调 `SetCurrentVat(indexVatForOpen)` 后立即复位 0；仅场景 Vat 建筑按 E 交互入口注入（`ControlForGameBase.GetInteractionVatIndex` 从命中的 `VatInteraction` 交互体向上找 `objBuildingVat` 直接子物体取 `GetSiblingIndex()`，与 `UserAscendBean.GetAscendData(i)`/`SetCurrentVat(i)` 的容器索引同口径），从哪个设施按 E 就切到哪个 vat；基地核心/测试入口不注入，默认 0=第一个容器。**ESC 键退出**：重写 `OnInputActionForStarted` 拦截 `InputActionUIEnum.ESC` 调 `OnClickForExit()`，等同点击离开按钮（走入口注入的 `actionForExit`）。

- **进阶效果**：目标魔物稀有度 +1，有预定 BUFF 时写入 `creatureData.dicRarityBuff[新稀有度]`。
- **开始进阶即托管目标魔物**：`OnClickForStart` 确认后由 `UserAscendBean.AddAscendData` 内部收口——置 `creatureState=Vat`、`RemoveBackpackCreature`（连带移出所有阵容）把目标魔物**从背包物理移除**，本体（含装备）嵌入 `UserAscendDetailsBean.creatureData` 托管——进阶期间阵容/魔物管理/献祭/榨汁等背包列表天然不可见不可操作（替代旧方案「仅置 Vat 状态、各 UI 自行筛选」）。完成/取消时 `RemoveAscendData` 复位 `Idle` 并 `AddBackpackCreature` 归还背包（列表末尾、不自动回阵容）。确认弹窗文案 80010 含「进阶中的魔物将移出阵容」提示。
- **目标列表**：仅 Idle 且未满级（`RarityInfoCfg.GetAscendTimeByRarity(rarity) > 0`，排除 L）。**默认排序**（`InitCreaturekDataForTarget` 内 `List.Sort`）：**阵容魔物优先**（`GetLinupIndex` 阵容序号升序，未上阵返回 0 排最后），其余稀有度升序 N→L，同稀有度按等级降序。目标/素材列表卡片（`UIViewCreatureCardItemForCreatureAscend`）带阵容标记通用控件 `ui_UIViewCreatureCardItemLineUpMark`（不在任何阵容自动隐藏，详见 creature-card-system skill）。
- **素材列表**：Idle + 排除目标 + 排除上阵（`UserDataBean.CheckIsInAnyLineup`）+ 仅保留稀有度高于目标的魔物；可选上限做成研究 `GetUnlockCreatureVatMaterialMax()`=基础5(`UserLimmitBean.creatureVatMaterialMax`)+`UnlockEnum.CreatureVatMaterialNum`(100000008)等级(满级10)，超出弹 Toast（文本 id 80011）。`LimmitText` 经 `RefreshMaterialLimitText()` 显示「已选/上限」，满时数量转通用警示红 `ColorUtil.WrapLimitFull`。**默认排序**（`InitCreaturekDataForMaterial` 内 `List.Sort`）：目标下一阶段稀有度(=目标稀有度+1)置顶，其余稀有度升序，同稀有度等级降序。
- **预定 BUFF**：`BuffUtil.CreateAscendRarityBuff(newRarity, materials)` 按素材对应档位的有效 BUFF id 份数抽取，选中后按同 id 最强素材保底重随机数值，各职业使用同一套继承规则。没有可继承词条或升到 UR/L 时，本次只升稀有度。
- **耗时与进度（真实时间驱动）**：`GetAscendDuration()` 计算 `max(1, 进阶前稀有度的基础秒数 / 2^已选素材数)`，基础时间来自 `RarityInfoCfg.GetAscendTimeByRarity`。开始时把该时长存为 `timeMax`，已开始的进阶沿用存档值。进度由 `GetProgress()=Max(0,(Now-startTime).秒)+extraProgress` 实时计算，离线时间照常计入。`RefreshTimeSpend()` 在已选目标且尚未开始时显示 `ui_TimeSpend`，按时:分:秒展示，秒数最多两位小数，目标和素材变化时更新。
- **魔晶加速研究门控**：`GetUnlockCreatureVatAddProgressLevel()`(`UnlockEnum.CreatureVatAddProgress`=100000007,level_max=5) 0级隐藏加速按钮；已研究时**恒消耗1魔晶**，等级=奖励进度秒数=进度倍率(Lv N=1魔晶+N秒，累入 `extraProgress`)，按钮文本 80009「加速进阶 +{等级}秒/晶」。**长按加速音效**：`OnClickForAddProgress` 返回 `bool`(是否扣魔晶成功)，长按(`OnClickLongForAddProgress`，`LongPressButton` 每 0.1 秒重复触发) 据此由 `PlayAddProgressLongPressSound()` 调 `AudioHandler.Instance.PlaySoundForInterval(AudioEnum.sound_pay_2, 0.15f)` 限频播 `sound_pay_2`（限频收在 AudioHandler，0.15 秒≈每 0.2 秒一声，见 audio-system skill）（`sound_pay_8` 扣减音配置 `volume_scale=0` 静音，不指望它）。
- **临时进阶数据**：`UserAscendDetailsBean` 随存档保存 `startTimeTicks`、`extraProgress`、托管的 `creatureData`（含装备）、`targetRarity`、`timeMax` 和 `ascendBuff`。`IsComplete()` 和 `GetProgressNormalized()` 驱动完成判定与进度条。缺少托管生物时，可取消该记录，加速与完成不可用。
- **进度条配色与按钮刷新（`RefreshVatProgress`）**：`ui_ProgressText` 与 `ui_Progress`(fillAmount) 的 `color` 按归一化进度 `ColorUtil.GetProgressColor(progressNormalized)` 分段着色（与献祭成功率同口径）。当完成状态与「完成」按钮的显示状态不一致时，调用 `RefreshVatState`，覆盖达成条件和时钟回拨两种情况。
- **存档时机**：开始进阶存一次（开始时间戳随之落盘）、点完成存一次；培养过程不主动存档（进度由时间戳算出无需存档）；`GameDataHandler.HandleForAscendData`（独立 unscaled 计时器每秒驱动，暂停照常）将缺失、无效或晚于当前时间的起点重置为当前时间，保留魔晶加速进度，有修正时统一落盘一次，并广播 `CreatureAscend_AddProgress` 刷新。`GetProgress()` 在无效起点修正前返回 0。
- **测试模式不落盘**：上述两处直接 `SaveUserData()`，不落盘由全局 `GameDataManager.isTestSimulation`（存档层统一拦截）负责——魔物进阶测试（`TestSceneTypeEnum.CreatureVat`）与献祭测试共用该机制，见 test-system skill；本 UI 不再自带测试标记。
- **添加素材**。点击卡片时由 `VatAscendAnimation` 复制该卡的 Spine 图像，在主线程调用 `UpdateMesh()` 提交副本网格并计算轮廓，沿弧线飞到当前舱两侧。再次点击时从当前位置飞回，切舱、换目标或关闭时清理。尾迹、水花和光环由运行时生成的 `VatAscendGraphic` 绘制，原界面层级和布局保持不变。
- **开始进阶**。`ScenePrefabForBase.BuildingVatPrepareStart` 初始化水位和进度条，`VatAscendAnimation` 依次投放已选副本。首只在 0.72 秒时入水，间隔 0.13～0.28 秒，最后一只落水后 0.36 秒响合盖声。选材、触水、落锁和出舱由 `VatAscendSound` 对齐动作播放。演出结束才由 `CommitVatStart` 扣素材、托管并保存。
- **舱内体型**。`ScenePrefabForBase.BuildingVatSetState` 在目标预览和培养阶段调用 `VatCreatureFit.Apply`。按玻璃与水体的内部空间及魔物实际待机轮廓居中并等比缩小，仅改舱内 `CreatureObj`。换目标重新测量，空舱复位。
- **完成进阶**。满进度时由 `ScenePrefabForBase` 按托管记录的 `targetRarity` 设置舱水，切舱和重进基地同样生效。`OnClickForComplete` 升稀有度、写入预定 BUFF、`RemoveAscendData` 归还魔物并保存。蓄力 0.56 秒、跃出 0.72 秒，按原始体型重新计算出舱展示尺寸。落地后由 `CameraVatCloseUp` 推近并复位。`VatAscendPalette` 读取目标卡框 `ui_board_color` 主暗色及卡面 `ui_board_other_color` 亮色，统一舱水、水花、粒子、光环、背光和成功标题。`VatAscendVictory` 用 80013 的首句显示本地化标题，结果栏复用确认框九切片 `ui_border_9` 和 `ui_AscendIcon` 箭头，魔物名与前后稀有度的 `name_language` 分栏限宽。收尾清空舱和选中项，通过 `InitCreaturekDataForTarget` 重建目标列表并刷新状态及进度。
- **成功演出层级**。`Assets/Resources/UI/ChildView/CreatureVat/UIViewCreatureVatVictory.prefab` 可同时编辑屏幕和世界层。播放时 `VatAscendVictory` 将 `Radiance` 移入培养舱的世界画布（排序 99），`Floor` 跟随实际落地点投影。落地才将魔物骨架排到 `Effect_AscendComplete_1`（排序 100）前面，结束或中断在 `Dispose` 恢复原顺序。屏幕层的 `Result` 下 `Name`、`Before`、`After` 和箭头由水平布局组排版。保留绑定节点名。`VatAscendVictory` 由 `VatAscendAnimation` 驱动，无独立 `Update`。
- **成功装饰贴图**。四张资源都在 `Assets/LoadResources/Textures/UI/`，白色透明底、16 PPU、Point、Full Rect。直接编辑原 PNG 并保留 .meta，颜色跟随稀有度。`Title` 的左右翼镜像复用 `ui_vat_victory_wing.png`（32×16），`Shadow` 上移一像素做亮边。`Radiance/Rays` 使用 `ui_vat_victory_rays.png`（320×320）整体展开和旋转。`Glint` 绑定 `ui_vat_victory_star.png`（16×24），蓄力、跃出、背光、环星和落地星点都复用它，`VatAscendGraphic.UseStarSprite` 按层独立提交星点网格与图集 UV。`Radiance/Floor` 下 `OuterRing`、`InnerRing` 和 `Impact` 共用 `ui_vat_victory_ring.png`（256×32），分别控制颜色、缩放和淡出。
- **进阶详情 UI（AscendData）**：仅「素材选择阶段（`userAscendDetails==null`）+ 已选目标」时显示 `ui_AscendData`、隐藏 `ui_ProgressContent`（培养阶段反之），统一在 `RefreshAscendData()` 切换。`ui_ProgressContent` 未序列化进 Component，靠运行时 `AutoLinkUI` 按名绑定（同理 `ui_AscendIcon` 误绑 Image 也由 AutoLink 自愈到 Animator）。
  - 升阶前/后卡牌 `ui_UIViewCreatureCardItem_BeforeAscend/_AfterAscend` 用 `CardUseStateEnum.ShowNoPopup` 关 popup；After 卡走 `BuildAscendPreviewCreature(target,newRarity)`（稀有度+1、**含 `transformItemId`**，预览卡同步显示幻化形象；引用字段共享）；两卡 `PlayCardDropIn` 从上掉落+OutBack 缩放。
  - BUFF 增益面板 `ui_AscendBuffs`：`BuffUtil.GetCreatureAscendBuffChances(newRarity, materials)` 显示可继承词条及其份数占比，有候选时整数百分比合计 100%。子项 `UIViewCreatureVatAscendBuffItem` 实时克隆/复用缓存、一排≤5 个超出 y 轴下移，出现/消失/移动均 DOTween；`SetData(chance,rarity)` 名字+BG(`ui_BG_Image`)按稀有度配色(`RarityInfo.buff_color`)，BG(`ui_BG_PopupButtonCommonView`)悬浮提示 BUFF 内容(`content_language`)。未解锁「进阶增益范围预览」时占位数值显示 `???`。解锁后显示继承闭区间（包括策反死者、震撼到场的 `{Value}`）、实际触发概率和固定条件。`BuffInfoBean.AddEventValueTextReplacements` 提供死亡税 `{ValueRange}`，`BuffInfoBean.ApplyFixedEffectText` 填入震撼到场的固定范围 `{ForwardRange}`。AscendIcon 用向右戳循环 Animator。
- 详细 BUFF 生成规则见 [buff-system](../buff-system/SKILL.md) / [utils-system](../utils-system/SKILL.md)。

### UIDialogSelectCreature（魔物选择弹窗）

`EventForCardClickSelect` 维护按选择先后排序的 `listSelect`：点击已选魔物会取消选择；达到 `selectNumMax` 后点击未选魔物，先 `RemoveAt(0)` 取消最早选择的一只，再加入当前魔物，不再弹数量上限 Toast。

---

## 更新记录

| 日期 | 更新内容 | 更新人 |
|------|----------|--------|
| 2026-04-10 | 创建UI框架SKILL | - |
| 2026-05-26 | 新增"通用控件优先原则"章节，强制要求遮罩/弹窗/Toast/气泡等通用需求走 UIHandler 已有方法 | - |
| 2026-06-24 | 新增 UICreatureVat（魔物进阶/培养槽）业务 UI 速记：升稀有度+授予稀有度 BUFF、素材过滤、最多 5 只、耗时按稀有度、临时进阶数据随存档、被动进度 tick | - |
| 2026-06-27 | UICreatureVat 新增「进阶详情 UI」(AscendData)：素材选择阶段切 ProgressContent↔AscendData、升阶前/后卡牌掉落动画(ShowNoPopup)、AscendIcon 向右戳 Animator、BUFF 增益概率面板(子项 UIViewCreatureVatAscendBuffItem 池化+DOTween)；概率算法 BuffUtil.GetCreatureAscendBuffChances，结构体 CreatureAscendBuffChanceStruct/CreatureAscendMaterialBuffStruct 同放 Assets/Scripts/Struct/CreatureAscendStruct.cs | - |
| 2026-07-04 | UICreatureVat 完成进阶收尾补齐：① 修复完成后目标列表不刷新(重建 InitCreaturekDataForTarget 反映新稀有度)；② 新增进阶成功反馈——胜利音效 sound_win_1 + 容器庆祝粒子 EffectHandler.ShowCreatureAscendCompleteEffect(pos,rarityColor)——经 Unity MCP execute_code 新建专用 Effect_AscendComplete_1(ParticleSystem+软发光贴图+additive材质)并注册 Addressables(组 Effect),运行时按新稀有度 ui_board_color 上色(稀有度流光) + 成功 Toast(新增文本 id 80013) | - |
| 2026-07-21 | 进阶改为「生物数据托管」：AddAscendData 内置 Vat+RemoveBackpackCreature 把目标魔物从背包物理移除、本体(含装备)嵌入 UserAscendDetailsBean.creatureData，进阶期间各背包列表 UI 天然不可操作（修复旧「仅置状态+各 UI 自筛」漏筛导致的可被献祭/重新上阵）；RemoveAscendData 复位 Idle 并归还背包；ScenePrefabForBase.BuildingVatRefreshItemWithProgress 缸内展示与完成落地改直读 creatureData；OnClickForEnd 取消进阶后补齐重建目标列表(与完成收口一致,归还生物立即可再选) | - |
| 2026-10-06 | 修复 UICreatureVat 升阶后预览卡不显示幻化形象：BuildAscendPreviewCreature 补复制 transformItemId（卡牌图标经 SetCreatureData 按该字段整骨替换幻化 spine），吃过幻化药的目标魔物进阶前后两张卡均正确显示幻化效果 | - |
| 2026-10-07 | 修复场景按 E 打开 UICreatureVat 永远切到第一个 vat：新增 indexVatForOpen 注入字段（OpenUI 用其 SetCurrentVat 后复位 0），ControlForGameBase 新增 GetInteractionVatIndex 从命中交互体向上找 objBuildingVat 直接子物体取兄弟序号，从哪个设施按 E 就切到哪个 vat | - |
| 2026-10-09 | UICreatureVat 新增 ESC 键退出：重写 OnInputActionForStarted 拦截 InputActionUIEnum.ESC 调 OnClickForExit()，等同点击离开按钮（走入口注入的 actionForExit），与其他业务 UI 退出方式对齐 | - |
| 2026-10-10 | UICreatureVat 进阶 UI 优化：① 目标列表默认排序改为阵容魔物优先（GetLinupIndex 升序，未上阵排最后）→ 稀有度升序 → 等级降序；② 阵容标记抽成通用控件 UIViewCreatureCardItemLineUpMark（独立 prefab 嵌套进卡片，逻辑自管理卡片迁入），进阶卡片 UIViewCreatureCardItemForCreatureAscend 同步挂载（经 Unity MCP manage_prefabs 加嵌套实例，字段运行时 AutoLink 按名绑定） | - |
| 2026-08-21 | PopupShowView 内建出现/消失动画：开关字段 isAnimForShow/isAnimForHide/isAnimWithFade + virtual 方法 AnimForShow/AnimForHide/ShowWithAnim/HideWithAnim（DOScale 弹出/缩回+可选淡出，unscaled，中断恢复）；UIHandler.ShowPopup/HidePopup 收口走 ShowWithAnim/HideWithAnim，全部 7 个 UIPopup* 默认获得动画、调用方零改动 | - |
| 2026-10-20 | 修复 UILineupManager 阵容行卡片过多时超出 LineupContent 宽度：**卡片尺寸不变，只压缩间距**——`GetLineupItemWidth`=`clamp((内容区宽-单卡宽)/(卡片数-1), 0, 单卡宽)`，首卡左沿贴内容区左边界、末卡右沿贴右边界，卡片多时按间距叠压不溢出；`GetLineupPostion` 改以单卡宽/2 对齐，`GetLineupDropPosIndex` 用同一偏移与间距函数反解 | - |
| 2026-10-20 | UILineupManager 阵容卡片动画优化：① 切换阵容/初始化改用新 `AnimForCardShowByFadeScale` **原地淡入+放大**（0.85→1.08→1，经 `GetOrAddCanvasGroupForAnim` 懒加 CanvasGroup、blocksRaycasts 保持 true），不再从目标位下方 -200px 弹入、不再压在下方背包列表上；② 增删/拖拽重排**只给位置真正变化的卡**播移动+1.06 脉冲（位移判定阈值 0.1），移动时长普通卡 0.2s、上阵新卡 0.3s（`timeForLineupCardAddFly`），错开延迟=`min(|posIndex-focusPosIndex|×0.04, 0.5)`（下阵的 focus 须在 `RemoveLineupCreature` 前取、拖拽取落点槽位），未位移卡瞬间归位；③ `InitLineupData` 整组只播一次出现动画（旧实现逐卡 `AddLineupCard` 触发 N 次全量动画 O(N²)）；④ 新增 `ResetCardAnimStateForReuse` 统一复位 alpha/scale（入池/池复用/重播动画/拖拽开始前） | - |
| 2026-10-20 | 修复 UIFightMain 战斗卡片"只剩缩放、没有上移"：`RefreshUI`/`OnRectTransformDimensionsChange`（10-10 引入）会调 `RefreshCardListPos`→`RefreshCardPos` 直接写 `anchoredPosition`，而 `AnimForCardShow` 的 `DOLocalMove` 起点在 tween 真正启动（错开延迟结束）时才捕获——首次刷怪/魔晶到账触发的 `UIHandler.RefreshUI` 会把起点覆盖成目标位。现由 `UIViewCreatureCardItemForFightAnim.IsPlayingCreateAnim()`（`animForCreate.IsActive()`，含延迟阶段）门控：创建动画播放中 `RefreshCardPos` 只更新数据/层级/快捷键、不写坐标；`AnimForCardShow` 延迟结束回调里再吸附一次起点兜底 | - |
| 2026-10-20 | 修复 UIFightMain 战斗卡片悬停层级：① 原在 `OnPointerExit` 复原动画刚开始就 `SetSiblingIndex(originalSibling)`，此时卡片仍放大 1.6 倍（卡宽 100/间距 110，左右各溢出约 25px 压住邻居），右侧邻居绘制在其上，鼠标移回放大区域时射线命中邻居卡，本卡收不到 `OnPointerEnter` → 永不置顶；② 改成各卡等复原动画到点再还原后，多张卡同时复原时绝对序号 `SetSiblingIndex` 互相打乱，快速扫过再移出会整排层级长时间错乱。现统一 `RefreshAllCardLayerBySibling()` 整排按阵容序号升序 `SetAsLastSibling`、悬停卡最后追加（幂等）：进入即整排重排；离开时 `IsPointerOverAnyCard(eventData)`（读 `pointerCurrentRaycast` 判断是否离开整排卡片）为 false 则立即重排，否则等复原动画 OnComplete；`RefreshCardPos` 重排时悬停卡保持置顶 | - |
| 2026-10-27 | 修复"进战斗立刻 ESC 结束战斗、回基地后仍触发战斗引导"：① `UIFightMain.CloseUI` 重写调 `PauseCardCreateAnim()`（逐卡 `UIViewCreatureCardItemForFightAnim.PauseAnimForCreate`，Pause 而非 Kill——`ClearAnim()` 的 `Complete()` 仍触发 OnComplete 照样广播），`OpenUI` 调 `ResumeCardCreateAnim()` 续播，发牌序列不再在 UI 隐藏/跨场景后跑完并广播 `UIFightMain_CardCreateAnimEnd`；② `UIManager.CanClickUIButtons`/`CanInputActionStarted` 改为**只读属性 + 多来源引用计数**（`SetUIInputLock(UIInputLockSourceEnum.Mask/ScreenLock/Story, isLock)`，枚举定义在框架层 `BaseGameEnum.cs`），遮罩/屏幕锁/故事演出各自持锁互不覆盖（修旧实现"遮罩关闭把演出锁一并放掉"）；③ `BaseUIInit` 新增 `isIgnoreClickLock` 白名单，`UIGameConversation.OpenUI` 置位——故事演出锁住全部 UI 期间对话框仍可点击推进；④ `StoryHandler` 演出开始锁 `Story` 来源、收尾/场景中断解锁 | - |
| 2026-11-03 | 修复战斗卡片悬停散开约 1 秒又自动归位（鼠标未移开）：魔晶到账（`GameFightLogic.OnDropCrystalArrived`）/刷怪（`CreatureHandler.CreateAttackCreature`）都会调 `UIHandler.RefreshUI` → `UIFightMain.RefreshUI` → `RefreshCardListPos` → `RefreshCardPos` 无条件把 `anchoredPosition` 写回 `originalCardPos`，打断悬停避让。现 `RefreshCardListPos` 先比对缓存（卡片数量 + `ui_CardContent.rect.width`），未变化直接跳过；真正重排时若仍有悬停卡，重排后调 `UIViewCreatureCardItemForFight.TriggerEventForSelectKeep()` 按新位置重新广播避让恢复散开；`ClearCardList` 重置缓存 | - |
| 2026-12-26 | 新增通用魔眼卡背和翻牌，孕育单卡与总览共用。 | - |
| 2026-11-03 | 修复魔物管理/阵容管理关闭后装备与阵容不保存：① `UICreatureManager.SetCreatureEquip`/`UnloadCreatureEquip` 改完内存即时 `SaveUserData()`，`OnClickForExit` 退出时兜底保存；**`CloseUI` 不做统一落盘**（升级药水加点流程经 `OpenUIAndCloseOther<UICreatureAddAttribute>` 会触发本页 `CloseUI`，提前保存会写丢未确认加点）；② `UILineupManager` 上阵/下阵/拖拽换位/清空各自即时 `SaveUserData()`，`CloseUI` 保留兜底保存 | - |
| 2026-12-27 | 战斗底栏和阵容上排改用单排折叠布局。扫牌、拖拽和快捷键选牌从命中侧向内展开。阵容拖拽支持跨折叠区预览与换位。 | - |

---

*SKILL结束 - 完整UI清单请参考 [MD/ProjectUI.md](../../MD/ProjectUI.md)*
