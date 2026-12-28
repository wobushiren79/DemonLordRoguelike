---
name: test-system
description: Demon Lord Roguelike 游戏的测试系统开发指南。使用此SKILL当需要创建或修改测试工具、测试UI、测试编辑器扩展、测试数据等，包括战斗场景测试、卡片测试、基地测试、奖励选择测试、终焉议会测试、研究UI测试等。
watched_files:
  - Assets/Scripts/Game/Launcher/LauncherTest.cs
  - Assets/Editor/GameTestEditor.cs
  - Assets/Editor/GameTestEditorPartial.cs
  - Assets/Editor/GameTestEditorSceneEdit.cs
  - Assets/Scripts/Game/Logic/GameFightLogicTest.cs
  - Assets/Scripts/Bean/Game/FightBeanForTest.cs
  - Assets/FrameWork/Scripts/Component/UI/UITestConsole.cs
  - Assets/Scripts/Component/UI/Test/
  - Assets/Scripts/Component/UI/Game/BaseResearch/UIBaseResearchTest.cs
  - Assets/Scripts/Enums/GameStateEnum.cs
---

# 测试系统开发指南

## 核心概念

### 测试架构

```
LauncherTest                    - 测试启动器，初始化测试数据并提供测试入口
├── GameTestEditor              - Unity Inspector 扩展，可视化配置测试参数
├── GameFightLogicTest          - 测试战斗逻辑，支持循环重置
├── UITestConsole               - 游戏内日志控制台
└── 测试UI们
    ├── UITestBase              - GM工具面板(F12, 预制体版)
    ├── TestGameMasterGUI       - GM工具面板(F11, 纯IMGUI代码版, 不依赖预制; 含装备区/Mod道具区)
    ├── TestCreatureCardGUI     - 卡片编辑器(稀有度/等级/生物/NPC/颜色 + 图标/模型尺寸校准, 纯IMGUI代码版, 不依赖预制)
    ├── TestTransformPotionGUI  - Mod幻化药测试(四页签: 单个预览/小卡列表/大卡列表/场景列表, 分页网格批量展示+悬停滚轮缩放/拖拽位置+小卡/大卡列表项[详情]按钮打开游戏生物展示弹窗UIDialogCreatureShow看幻化形象与骨架全部动画[点动画名即播放],打开期间隐藏测试面板防遮挡,关闭自动恢复+场景列表Alt+滚轮或滑动条调亮度(show_brightness 域30%~200%,1=原亮度,<1调暗/>1调亮,亮原按钮回配置值)+「⇪粘贴剪贴板到全部场景项」一键把剪贴板world_data套用到当前筛选全部项(同MOD骨架大小相近免逐项粘贴,2026-10-08起)+测试场景下拉加载(基地+常规战斗场地的实际光照预览)+一键保存全部修改回Mod, 纯IMGUI代码版, 不依赖预制; 键值细节见 other-spine-mod skill)
    └── UIBaseResearchTest      - 研究节点坐标配置
```

> NPC 创建（外观/属性/装备配置）已迁移为非运行态编辑器工具 `游戏/NPC创建编辑`（`Assets/Editor/NpcCreateEditorWindow.cs`，见 editor-extension-system SKILL），测试模式的 UITestNpcCreate/TestNpcCreateGUI 已删除。

> **测试场景默认全开所有 Mod**：`LauncherTest.Launch()` 在 `base.Launch()` 前置 `ModHandler.Instance.manager.isForceAllModsEnabled = true`——`FilterEnabledMods` 跳过 `GameConfig.listModEnable` 过滤全量加载（仅内存不持久化，正式游戏与用户设置项不受影响），卡片/幻化药等全部测试入口默认可用所有 Mod，免逐一手动开启+重启（机制详见 mod-system skill「测试模式强制全开」）。

### 测试场景类型

```csharp
public enum TestSceneTypeEnum
{
    None = 0,
    NormalGame = 1,         // 正常游戏启动(走真实开始流程，免去切换 GameScene)
    FightSceneTest = 2,     // 战斗场景测试
    CardTest = 3,           // 卡片效果测试
    Base = 4,               // 基地测试
    RewardSelect = 5,       // 奖励选择
    DoomCouncil = 6,        // 终焉议会
    ResearchUI = 8,         // 研究UI
    AbyssalBlessing = 9,    // 深渊馈赠UI
    CreatureSacrifice = 10, // 生物献祭升级测试
    CreatureVat = 11,       // 魔物进阶(生物升阶容器)测试
    CreatureJuicer = 12,    // 魔汁机(魔物回收)测试
    EffectTest = 13,        // 粒子特效测试
    ConversationTest = 14,  // 对话系统测试
    StoryTest = 15,         // 故事演出测试
}
```

---

## 从 Inspector 一键启动

在 `TestScene` 选中启用的 `LauncherTest`，配置测试后直接点击对应按钮。编辑模式会自动进入 Play 并执行一次，已经在 Play 中则立即执行。单独点击 Unity 的 Play 仍只做初始化。底部「执行通用测试」没有实现，保持禁用。查看配置表、读档、清除故事数据、保存或还原场景等操作不会触发 Play。

- `GameTestEditor.StartTest` 记录点击时的测试类型、战斗子模式及按钮参数。需要下拉选择的配置记录实际行 ID、世界和难度等，献祭记录生物 UUID，切换存档槽位后须重新加载生物。卡片编辑器和幻化药、普通议会和全固定议员分别使用独立参数区分。
- 编辑模式把启动器 `GlobalObjectId` 和 `TestRequest` 写入 `SessionState`。域重载后由 `RestorePendingTest` 恢复，关闭域重载时沿用原请求。`TryRunPendingTest` 只在有请求时等待目标启动器 `didStart`，先清除请求再调用 `RunTest`。取消进入、退出 Play 或目标丢失时清理请求。执行不依赖 Inspector 保持选中。
- `CaptureFightSettings` 只捕获自定义战斗参数。运行后 `RunFightTest` 才通过 `GetTestData` 构建战斗数据。场景编辑的等待、拍照和退出清理由静态回调处理。Mod 幻化药沿用上次选择的索引（首次为无幻化），启动器加载 Mod 后按完整 ID 排序解析，Play 中可下拉更换。
- `EditorPrefs` 继续保存面板偏好。一次性启动请求不能写入长期偏好、场景或存档。

## 添加新的测试类型

### 1. 在枚举中添加类型

```csharp
// Assets/Scripts/Enums/GameStateEnum.cs
public enum TestSceneTypeEnum
{
    // ... 现有类型
    MyNewTest = 16,         // 示例，实际添加时取未占用值
}
```

### 2. 在编辑器中添加绘制方法

```csharp
// Assets/Editor/GameTestEditor.cs
public partial class GameTestEditor : Editor
{
    public override void OnInspectorGUI()
    {
        // ...
        switch (launcher.testSceneType)
        {
            // ... 现有分支
            case TestSceneTypeEnum.MyNewTest:
                DrawMyNewTest();
                break;
        }
        // ...
    }

    private void DrawMyNewTest()
    {
        showMyNewTest = EditorGUILayout.Foldout(showMyNewTest, "🆕 新测试", true);
        if (!showMyNewTest) return;

        EditorGUI.indentLevel++;
        EditorGUILayout.Space(5);

        GUI.backgroundColor = new Color(0.4f, 0.8f, 0.4f);
        if (GUILayout.Button("▶️ 开始新测试", GUILayout.Height(30)))
        {
            StartTest(new TestRequest { myParam = myTestParam });
        }
        GUI.backgroundColor = Color.white;

        // 参数配置
        EditorGUILayout.BeginVertical("box");
        myTestParam = EditorGUILayout.IntField(new GUIContent("测试参数", "参数说明"), myTestParam);
        EditorGUILayout.EndVertical();

        EditorGUI.indentLevel--;
        EditorGUILayout.Space(10);
    }
}
```

在 `TestRequest` 添加 `public int myParam;`，并在 `RunTest` 的 switch 中加入以下分支。无参数的按钮直接调用 `StartTest()`。按钮内先校验输入，依赖游戏环境的逻辑统一放入运行时分支。

```csharp
case TestSceneTypeEnum.MyNewTest:
    launcher.StartForMyNewTest(request.myParam);
    break;
```

### 3. 在 Partial 中添加参数和持久化

```csharp
// Assets/Editor/GameTestEditorPartial.cs
public partial class GameTestEditor
{
    // 新测试参数
    public int myTestParam = 0;
    private bool showMyNewTest = true;

    private void LoadAllPreferences()
    {
        // ...
        myTestParam = EditorPrefs.GetInt(PREFS_KEY_PREFIX + "myTestParam", 0);
        // ...
    }

    private void SaveAllPreferences()
    {
        // ...
        EditorPrefs.SetInt(PREFS_KEY_PREFIX + "myTestParam", myTestParam);
        // ...
    }
}
```

### 4. 在 LauncherTest 中添加入口方法

```csharp
// Assets/Scripts/Game/Launcher/LauncherTest.cs
public class LauncherTest : BaseLauncher
{
    /// <summary>
    /// 开始新测试
    /// </summary>
    public void StartForMyNewTest(int param)
    {
        ClearTestGUIs();//必须首行调用: 清理残留的纯GUI测试面板(粒子/卡片编辑器/GM GUI/幻化药), 切换模块防残留
        // 实现测试入口逻辑
        // 例如：打开UI、进入场景等
    }
}
```

---

## 创建新的测试 UI

### 继承 BaseUIComponent

```csharp
// Assets/Scripts/Component/UI/Test/UITestMyNew.cs
public partial class UITestMyNew : BaseUIComponent
{
    public override void OpenUI()
    {
        base.OpenUI();
        GameControlHandler.Instance.manager.EnableAllControl(false);
    }

    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        if (viewButton == ui_MyButton)
        {
            OnClickForMyAction();
        }
    }

    /// <summary>
    /// 设置测试数据
    /// </summary>
    public void SetData(MyTestData data)
    {
        // 初始化UI数据
    }
}
```

### 对应 Component 文件

```csharp
// Assets/Scripts/Component/UI/Test/UITestMyNewComponent.cs
public partial class UITestMyNew
{
    // 自动链接的UI控件
    protected Button ui_MyButton;
    protected InputField ui_MyInput;
}
```

---

## 常用测试数据初始化

### 创建测试生物

`UITestBase` 提供两个发生物按钮（逻辑见 `OnClickForAddAllCreature` / `OnClickForAddTestCreature`）：

- **添加所有生物** `ui_BtnAddAllCreature`：忽略输入框，遍历 `CreatureInfoCfg.GetAllData()` 全部生物各发 1 只，稀有度随机 1-6、等级固定 0，仅 `AddSkinForBase()`（**不授稀有度 BUFF**）。
- **添加测试生物** `ui_BtnAddTestCreature`：输入1=生物ID(必填)；输入2=稀有度1-6(空=随机)；输入3=等级(空=随机0-10)。生成后走**孕育同款随机稀有度 BUFF 逻辑** `CreatureBean.RandomRarityBuffForCreate()`（按稀有度逐级授予，存入 `dicRarityBuff`，与扭蛋同口径）。

```csharp
// 添加测试生物核心(OnClickForAddTestCreature)
// 稀有度: 输入2(夹紧1-6)或随机; 等级: 输入3(>=0)或随机0-10
CreatureBean creatureData = new CreatureBean(targetId);
creatureData.rarity = rarity;
creatureData.level = level;
creatureData.AddSkinForBase();
creatureData.RandomRarityBuffForCreate();   // 走孕育同款随机稀有度BUFF
userData.AddBackpackCreature(creatureData);
```

> 三个输入框提示**直接写死不走多语言**，由 `UITestBase.InitInputPlaceholder()` 在 `OpenUI` 设置；输入2/3 常驻显示，仅"添加测试生物"读取（其余功能只用输入1）。

### 添加用户资源

```csharp
UserDataBean userData = GameDataHandler.Instance.manager.GetUserData();

// 添加魔晶
userData.AddCrystal(99999);

// 添加声望
userData.AddReputation(1000);

// 添加道具(OnClickForAddItem)：输入空=遍历所有道具，输入=仅该道具ID；
// 按道具类型分流(AddItemByType)：装备每种稀有度(N~L 共6级)各一，走装备生成统一入口(EquipUtil 的 GM测试场景封装)；
// 非装备(幻化药/幻原药/魔汁/魔晶/肖像等，IsEquipType()=false)只生成1件(稀有度1、无随机属性，与征服奖励投放一致)
ItemsInfoBean itemInfo = ItemsInfoCfg.GetItemData(itemId);
if (itemInfo == null || !itemInfo.IsEquipType())
{
    userData.AddBackpackItem(new ItemBean(itemId, 1));
}
else
{
    for (int rarity = (int)RarityEnum.N; rarity <= (int)RarityEnum.L; rarity++)
    {
        ItemBean rewardItem = EquipUtil.CreateEquipItemForTest(itemId, rarity);
        userData.AddBackpackItem(rewardItem);
    }
}

// 添加生物
userData.AddBackpackCreature(creatureData);
userData.AddLineupCreature(lineupId, creatureData.creatureUUId);
```

### 解锁所有内容

```csharp
var userUnlockData = userData.GetUserUnlockData();
var allUnlockInfo = UnlockInfoCfg.GetAllArrayData();
allUnlockInfo.ForEach((index, value) =>
{
    var researchInfo = ResearchInfoCfg.GetItemDataByUnlockId(value.id);
    if (researchInfo == null)
    {
        userUnlockData.AddUnlock(value.id);
    }
    else
    {
        userUnlockData.AddUnlock(value.id, researchInfo.level_max);
    }
});
```

### 解锁所有世界难度（征服 + 无尽 + 100勇士）

`UITestBase` 的 `ui_BtnWorldDifHalf` / `ui_BtnWorldDif` 两个按钮分别解锁所有世界的「一半难度(向上取整)」/「全部难度」，逻辑见 `OnClickForUnlockWorldDifficulty(bool isHalf)`；`TestGameMasterGUI.UnlockWorldDifficulty` 同口径：

```csharp
// 难度 = conquerDifficultyMax(基础) + 已解锁难度研究个数(难度已拆为每难度独立节点, 起始id=unlock_id_conquer_difficulty_level)
int conquerDifficultyBase = userData.GetUserLimmitData().conquerDifficultyMax;
foreach (var itemData in GameWorldInfoCfg.GetAllData())
{
    long unlockId = itemData.Value.unlock_id_conquer_difficulty_level;      // 难度起始解锁ID, 为0跳过(无可解锁难度)
    int configDifficultyMax = FightTypeConquerInfoCfg.GetMaxLevel(itemData.Key); // 该世界配置最高难度
    int targetDifficulty = isHalf ? Mathf.CeilToInt(configDifficultyMax / 2f) : configDifficultyMax;
    int needUnlockLevel = targetDifficulty - conquerDifficultyBase;          // ≤0跳过(基础已覆盖)
    long infiniteUnlockId = itemData.Value.unlock_id_infinite;               // 无尽难度起始ID
    long challengeHundredUnlockId = itemData.Value.unlock_id_challenge_hundred; // 100勇士难度起始ID
    //难度研究已拆分为每难度独立节点(起始id起连续), 逐个解锁; 同步解锁无尽与100勇士同难度节点
    for (int i = 0; i < needUnlockLevel; i++)
    {
        userUnlockData.AddUnlock(unlockId + i);
        if (infiniteUnlockId != 0)
            userUnlockData.AddUnlock(infiniteUnlockId + i);
        if (challengeHundredUnlockId != 0)
            userUnlockData.AddUnlock(challengeHundredUnlockId + i);
    }
}
// 测试用: 100勇士出现概率/无尽出现概率/BOSS概率拉满, 便于刷出特殊模式
userUnlockData.AddUnlock((long)UnlockEnum.ChallengeHundredShowRate, 10);
userUnlockData.AddUnlock((long)UnlockEnum.InfiniteShowRate, 9);
userUnlockData.AddUnlock((long)UnlockEnum.ChallengeHundredBossRate, 4);
```

---

## GM GUI 面板 (F11, TestGameMasterGUI)

`TestGameMasterGUI`（`Assets/Scripts/Component/UI/Test/TestGameMasterGUI.cs`）——纯代码 IMGUI 版 GM 面板（不依赖预制），在**基地主页面按 F11 打开、再按 F11 关闭**（`TestGameMasterGUI.Toggle()`）。与 F12 的预制体版 `UITestBase` 功能完全对齐，显示与交互做了优化（分区/下拉/滑条/状态栏），道具区支持按ID/按类型选择双模式，新增装备区与 Mod 道具区。全部下拉(生物/稀有度/Mod/道具类型/道具/装备职业/装备类型/装备稀有度)互斥展开，开一个关其他。

### 打开方式与门控

- 入口在 `UIBaseMain.OnInputActionForStarted` 的 `InputActionUIEnum.F11` 分支，与 F12 同一开关 `ProjectConfigInfo.IsGMMode()` 门控（编辑器内恒可用；正式包由「打包游戏」工具的「开启 GM 模式」选项决定，见 editor-extension-system skill）。
- F11 动作绑定在 `GameInputActions.inputactions` 的 UI map（`<Keyboard>/f11`），wrapper `GameInputActions.cs` 由 ScriptedImporter 自动重新生成（改 .inputactions 后切回 Unity 自动重导）。
- 面板打开时 `EnableAllControl(false)` 防点透场景，销毁时 `SetBaseControl()` 恢复（与 UITestBase 退出语义一致）；已注册进 `LauncherTest.ClearTestGUIs()` 统一清理。

### 面板分区

| 分区 | 功能 |
|------|------|
| 资源 | 魔晶/声望：数量输入(空=999999) + 添加 |
| 道具 | 双模式切换：①按ID添加=道具ID输入(空=全部道具) + 添加，按类型分流(`AddItemByType`)：装备每种稀有度(N~L)各一（`EquipUtil.CreateEquipItemForTest`），非装备(幻化药等)仅1件无属性；②按类型选择=道具类型下拉(`EnsureItemTypeOptions` 懒加载, 按配置表实际出现的 item_type 分组, 中文名由 `GetItemTypeName` 写死映射, 兼容魔晶1000与Mod自定义类型)→该类型道具下拉(id+名字, 按id升序)→数量输入(空=1, 上限999) + 添加(`AddItemBySelection`)：装备每种稀有度各N件，非装备N件走 `AddBackpackItem(itemId, num)` 自动堆叠(魔晶经 `AddBackpackItemForSpecial` 转货币) |
| 装备 | 职业下拉(`EnsureEquipProfessionOptions` 懒加载, 仅 `creature_type==GashaponMachine` 抽卡职业 1001~7004)→装备类型下拉(`EnsureEquipTypeOptions` 按该职业 `equip_items_type` 重建, 仅帽/衣/裤/鞋/鼻环/戒指/武器)→稀有度下拉(1N~6L)→数量输入(空=1, 上限999)+添加(`AddEquip`)。候选池 `GetEquipRewardPool`=全装备表中「职业可装备(`CanEquipForCreature`: 类型+模组+武器类型) + 指定装备类型 + `reward_rarity` 白名单」；每件独立随机取池内一件，走 `EquipUtil.CreateEquipItemForReward`(属性条数=稀有度、加点数=`RarityInfoCfg.equip_attribute_add`，同通关奖励)；池为空报错不兜底魔晶 |
| 生物 | 添加所有生物；测试生物=生物下拉(懒加载 CreatureInfoCfg)+手动ID(合法优先) + 稀有度下拉(随机/1N~6L) + 等级(随机开关+0~10滑条)，走孕育同款随机稀有度BUFF |
| 解锁 | 解锁ID输入(空=全部，有研究配置按满级) + 世界难度解锁一半/全部（逻辑同 UITestBase） |
| Mod 道具 | Mod下拉 + 添加该 Mod 全部道具（装备每稀有度各一，非装备仅1件） |
| 状态栏 | 每次操作结果即时显示（成功绿/失败红，8秒隐藏），同步 LogUtil |

### Mod 道具区实现

- 候选列表：`ModHandler.Instance.manager.GetModJsonTextFileInfos("ItemsInfo")`（仅带道具配置且已分配 modId 的 Mod；BaseManager 无静态 Instance，须走 Handler 的 manager 属性），懒加载并统计各种数。
- 归属判定：道具 id 号段 `id / 10^14 == modId`（与 `BaseBean.CombineModId` 的 `modId:D5 + selfId:D14` 拼接规则一致），面板常量 `ModIdDivisor = 100000000000000L`。
- 添加：遍历 `ItemsInfoCfg.GetAllData()` 过滤号段，按道具类型分流(`AddItemByType`，装备每种稀有度(N~L)各一/非装备仅1件)入背包并 `SaveUserData()`。

---

## 测试模拟不落盘（通用机制）

**"读真实存档 → 内存模拟 → 不写回"是献祭升级测试、魔物进阶测试、魔汁机测试、故事演出测试、挑战100勇士测试、无尽模式测试、终焉议会测试共用的统一机制**，单一真实源是 `GameDataManager.isTestSimulation`：

- **单一开关**：`GameDataManager.isTestSimulation`（游戏层 partial）。为 `true` 时 `SaveUserData` **一律不落盘**（在 `SaveUserData(UserDataBean)` 入口统一 `return`），任何存档路径（含 UI 直接存档、结算存档、乃至进入基地时的附带存档）都自动跳过。
- **谁置位/复位**：`LauncherTest.StartForCreatureSacrificeTest` / `StartForCreatureVatTest` / `StartForCreatureJuicerTest` / `StartForStoryTest` / `StartForChallengeHundredTest` / `StartForInfiniteTest` 在 `SetUserData(真实存档)` 之后立即 `isTestSimulation = true`；`StartForDoomCouncil` / `StartForDoomCouncilAllFixed` 共同经 `PrepareDoomCouncilTestData` 完成同样的读档与置位。复位统一在 **`WorldHandler.EnterMainForBaseScene`**（`ClearUserData` 旁）`= false`——它是"回到真实主菜单"的唯一收口点（`LauncherGame.Launch` 启动、游戏内 `UIGameSystem` 返回主菜单、`StartForNormalGame` 都经它），随后读档/新建再 `EnterGameForBaseScene` 进正式游玩即恢复落盘。**测试入口走 `EnterGameForBaseScene`/`EnterGameForFightScene` 直接进场、不经 `EnterMainForBaseScene`**，故测试标记不会被误清；正式游戏则总会先过一次主菜单而复位。正式游戏流程永不置 true。
- **各功能不再各自判断**：`UICreatureVat` 的开始/完成存档、`CreatureSacrificeLogic` 的失败落盘与 `SaveAndEndGame` 都**直接调 `SaveUserData()`**（不再写 `if (!isTestMode)`），测试拦截统一在存档层完成。
- **献祭手动成功率**：`CreatureSacrificeLogic.StartSacrifice` 读全局 `isTestSimulation && useManualSuccessRate` 决定是否用手动值掷骰（原 `CreatureSacrificeBean.isTestMode` 已删除，仅保留献祭专属的 `useManualSuccessRate`/`manualSuccessRate`）。
- **好处**：既是"通用测试数据"，又比逐处 `if(!isTestMode)` 更稳——多一条存档路径也不会漏，还顺带堵住了模拟测试期间基地附带存档误写真实档的隐患。

## 战斗场景测试 (FightSceneTest)

`TestSceneTypeEnum.FightSceneTest` —— 自定义场景/敌人/BUFF/深渊馈赠的战斗测试（含普通模式、单体测试模式、征服模式BOSS关、挑战100勇士、无尽模式、场景编辑六个子模式，挑战100勇士见[挑战100勇士测试](#挑战100勇士测试-fightscenetest-子模式-challengehundred)章节，无尽模式见[无尽模式测试](#无尽模式测试-fightscenetest-子模式-infinite)章节，场景编辑见[场景编辑测试](#场景编辑测试-fightscenetest-子模式-sceneedit)章节）。

- **测试场景**：基础设置区的「测试场景」**下拉选择**（原手填「测试场景 ID」IntField 已改下拉），选项 `[id] 备注名`（FightScene.remark，空备注回退场景预制名 name_res），数据源 `FightSceneCfg.GetAllArrayData()`（`EnsureFightSceneOptions` 懒加载，按 id 排序）。首项固定「(手动输入)」占位——当前 `fightSceneId` 不在配置中时显示占位且**不覆盖原值**，选中有效项才覆盖；旁侧「🔄」清缓存 + `ClearCfgBaseStaticCache(typeof(FightSceneCfg))` 重建、「📂 场景表」打开 Excel；配置读取失败时回退手动 IntField + 警告。`fightSceneId` 默认 `10001`。`LoadFightSceneId` 优先读取 `GameTestEditor_fightSceneIdV3`。只有 V2 键时，将原测试场景 `99999` 转为 `1`，其余 ID 照原值读取。只有初版键时，先用 `FightSceneCfg.MigrateLegacySceneId` 转换三个独立号段，再转换测试场景编号。保存时写入 V3。`GetTestData()` 将选定 ID 存入 `fightData.fightSceneId`。
- **场景编辑的正式战斗标记**。仅在「场景编辑」下，场景名称末尾显示 `【已加入】` 或 `【未加入】`，手动输入占位保持原样。`GetOfficialFightSceneIds` 按场景 ID 汇总所有世界、难度的征服普通关和 BOSS 关（`fight_scene_ids`、`fight_scene_boss_ids` 用 `&` 分隔）、挑战 100 勇士（`fight_scene_ids` 用逗号分隔）和无尽（`fight_scene_id > 0`）。任一模式表读取不到时显示 `【状态未知】`。重导配置后在场景编辑中点「🔄」，同时刷新场景表和三张模式表。
- 编辑器中从普通模式的「测试场景」选择 `[170001] 圣战余烬`。`name_res` 中的 `EditorTests/` 子目录也用于重开和场景编辑写回。`WorldHandler.LoadFightScene` 在编辑器内的 Test 战斗中用 AssetDatabase 读取这个目录的预制体并实例化，未命中时走原有 Addressables 加载。幻化药面板只列常规场地。征服、挑战与无尽沿用各自的场地配置。
- **魔王(防守核心)生物**：由基础设置区的「魔王生物 ID」(`fightDefenseCoreId`，EditorPrefs 持久化，默认 `2001` 骷髅战士)决定，`GetTestData()` 用它构建 `fightData.fightDefenseCoreData`（原硬编码 2001 已改为该字段）。
- **魔王蓝量**：基础设置区的「魔王蓝量」(`fightDemonLordMP`，EditorPrefs 持久化 float，默认 `9999`)，`GetTestData()` 存入 `FightBeanForTest.testDemonLordMP`，由 `GameFightLogicTest.PreGameForAfterCreateDefenseCore()` 在防守核心创建后统一应用：设 `MPCurrent = testDemonLordMP`，并在配置 MP 上限不足时同步把 `dicAttribute[MP]` 提升到该值（否则 `ChangeMP` 消耗时会把超上限蓝量一次夹回配置上限）。应用在馈赠添加**之后**（AddAbyssalBlessing 触发的 RefreshBaseAttribute 会重算 dicAttribute，顺序颠倒会把上限提升冲掉；重开战斗走同一钩子故每场一致）。**MP 被「防守方固定属性」固定时蓝量设置让位**（固定值即上限，当前蓝量=固定值）。
- **重新挑战/重开**：测试模式支持 ESC 系统界面「重新挑战」（`IsCanRestartFight()=true`）；`CreateRestartFightData()` 从 `fightAttackDataRemark` 快照深拷贝还原进攻队列后复用同一 `fightData` 重开，结算界面「下一个」(`ActionForUIFightSettlementNext`) 已重构为走同一 `CreateRestartFightData` 路径（2026-10）。

### 防守方固定属性设置（基础值替换）

独立折叠区「🛡️ 防守方固定属性」（BUFF 设置区下方），逐行配置：属性下拉（全部 CreatureAttributeTypeEnum 除 None，选项 `HP(生命)` 中文名取 `CreatureAttributeTypeInfoCfg.GetAttributeTypeNameByEnum`，非运行态配置未加载时退化为纯枚举名）+ 固定值 FloatField；「➕ 添加」默认取第一个未占用属性、值沿用最后一行。字段 `fightFixedAttributes: List<FightFixedAttributeItem>`，EditorPrefs 持久化（attr 存 int + value 存 float）。

- **语义=基础值替换（非最终值锁定）**：`CreatureBean.dicFixedAttribute`（`CreatureBeanPartial.cs` 手写，`[JsonIgnore]+[NonSerialized]` 运行时字段不入存档）设置后，`GetAttribute` 该项**基础值**直接取固定值（跳过 creatureInfo/npcInfo 配置分支），角色加点/装备/自身BUFF/深渊馈赠等修正**仍在固定值上照常叠加**。注意区别于 `CreatureBean.FixedAttributeForCreate`——那是新建存档初始魔物的"固定**加点**"（写入 `creatureAttribute` 入存档），与本测试机制无关。
- **作用范围**：防守方卡片魔物、魔王核心，以及生成时未带固定基础值的克隆等单位。策反死者的召唤物在生成前已有生命上限、攻击力及移速快照，兜底事件跳过已有固定值的实例，保留继承结果。
- **链路**：`GetTestData()` 把列表转字典存入 `FightBeanForTest.dicTestDefenseFixedAttribute`（同一属性重复配置以最后一行为准），并给每张卡片生物 `itemData.dicFixedAttribute` 预设字典副本——卡片属性显示/召唤消耗 CMP/复活CD RCD 读 `CreatureBean.GetAttribute` 即时生效；放置上场后 `FightCreatureBean.RefreshBaseAttribute` 以固定基础值重算，战斗 BUFF/馈赠管线照常叠加。魔王核心由 `GameFightLogicTest.PreGameForAfterCreateDefenseCore()` 补设字典并重算属性（当前生命/护甲重置为固定后满值）。
- **克隆兜底**：战中克隆 BUFF（`BuffEntityInstantCloneDefenseCreature`）经 `ClassUtil.DeepCopy`(JsonUtility) 产出的生物数据会丢失 `dicFixedAttribute`（NonSerialized 不随深拷贝），`GameFightLogicTest.PreGame()` 注册 `GameFightLogic_DefenseCreatureCreate` 事件（`EventForDefenseCreatureCreateForFixedAttribute`）在放置时兜底补设并重算。

### ID 列表编辑（手动输入 + 下拉选择已有配置）

卡片生物 ID 与进攻生物 NPC ID 均为 **逐行列表编辑**：每行 = 序号 + 手动 ID 输入框(LongField) + 下拉选择(选中覆盖该行 ID) + 删除；底部「➕ 添加」(默认复制最后一行值)/「🗑️ 移除最后一个」。统一由 `DrawIdListWithDropdown(idList, 标签前缀, options, optionIds)` 绘制；下拉选项**首项固定为"(手动输入)"占位**——当前 ID 不在选项中时显示它且选中不改动 ID，避免手动值被误覆盖。

- **卡片生物 IDs**（基础设置区，`fightCardIds: List<long>`，旧版逗号分隔 string `fightCardId` 已废弃，EditorPrefs 旧 key 首次加载时一次性迁移后删除）：下拉选项 `[id] 中文名`，数据源 `CreatureInfoCfg.GetAllArrayData()` + 直读 `Language_CreatureInfo_cn.txt`（`EnsureFightCardCreatureOptions` 懒加载，「🔄 刷新列表」清缓存 + `ClearCfgBaseStaticCache(typeof(CreatureInfoCfg))`）。`GetTestData()` 按卡片数量循环取列表 id（空列表兜底 2002 防取模除零）；基地测试(Base)的「手下生物 IDs」与卡片测试的「生物 ID」均复用同一份 `fightCardIds` 与同一绘制方法 `DrawFightCardIdList(title)`。
- **进攻生物 IDs（NPCID）**（敌人设置区，`enemyIds: List<long>`）：下拉选项 `id  中文名`（**BOSS 前置 `[BOSS]` 标记**，判定取 `NpcInfoBean.IsBoss()`=备注 remark 含 boss 且不含否定标记「无boss」（不区分大小写），与征服 `enemy_boss_ids` 引用一致；不能用 `attack_mode_ext` 非空判定——牧师/勇者等非BOSS也配了额外技能），数据源 `NpcInfoCfg.GetAllArrayData()` + 直读 `Language_NpcInfo_cn.txt`（`EnsureFightEnemyNpcOptions` → 与对话测试共用构建方法 `BuildNpcOptions(withManualPlaceholder, out options, out ids)`，对话测试传 false 无占位项；BOSS 标记两处下拉都生效）。

### BUFF 测试设置

「进攻方 BUFF」「防守方 BUFF」「全局攻击 BUFF」共用 `FightBuffPicker`。点击「添加 BUFF…」或已有条目打开双栏弹窗。搜索匹配名称、ID、效果和备注，可按攻击模块、生物自带、深渊馈赠及 R/SR/SSR 筛选。左侧结果按 ID 排序，右侧预览完整说明、类别、ID、等级和独立的配置备注。点击「添加」或「替换」后立即保存，替换时保留原附加概率。同一组可添加多条并逐行移除。

`BuildFightBuffOptions` 从 `Language_BuffInfo_cn.txt` 分别读取名称与效果，中文翻译缺失时使用配置备注。预览按测试用配置值和 `BuffPreInfo` 前置阈值替换 `TextReplaceEnum` 占位符。策反死者的召唤数量、震撼到场的击退距离 `{Value}` 使用测试默认值，即当前配置上限 3。`BuffInfoBean.AddEventValueTextReplacements` 提供死亡税 `{ValueRange}`，`BuffInfoBean.ApplyFixedEffectText` 填入震撼到场的固定前方范围 `{ForwardRange}`。编辑态直读导出资源，运行态从 `BuffInfoCfg` 和 `BuffPreInfoCfg` 获取配置（含已载入 Mod）。导出后可点击「刷新列表」重建候选和预览。

三组选择沿用原 EditorPrefs 键，保留已保存的 BUFF ID 与全局攻击附加概率。移除一行会立即保存。暂时找不到配置的选项会标记并在开始测试时跳过。选中有效配置时，进攻方替换进攻生物的自身 BUFF，防守方替换测试卡片魔物的自身 BUFF，全局攻击替换攻击模块在命中时附加的 BUFF，新增行默认必定附加。战斗中克隆的防守卡片也会复制源卡片的测试自带 BUFF。清空该组后，新开测试恢复原配置。

### 深渊馈赠测试设置（下拉选择族 + 目标等级）

BUFF 设置区的「深渊馈赠」**不再是手填 ID 文本框**，而是逐行配置：馈赠族下拉（选项显示 `[id] [等级范围] 中文名 - 效果`，中文直读 `Language_AbyssalBlessingInfo_cn.txt`，不切 LanguageCfg 语言避免篡改运行中游戏语言）+ 目标等级（仅升级链族显示，Lv 夹紧 1~`GetFamilyMaxLevel`；`level=0` 可重复馈赠显示"(可重复)"无等级）。配置重导后点「🔄 刷新列表」重建下拉缓存。

```
GameTestEditor.DrawFightAbyssalBlessingSettings()            // 下拉+等级列表绘制
    │  EnsureAbyssalBlessingOptions()：族根(parent_id==0)按 id 排序建选项
    ▼ ▶️ 开始战斗测试
GameTestEditor.GetTestData()
    │  逐项解析"族根+等级"→目标行id（升级链走 AbyssalBlessingInfoCfg.GetItemDataByFamilyLevel）
    │  存入 FightBeanForTest.testAbyssalBlessingIds          // ⚠️ 不在此直接 Add（战斗未启动必空引用）
    ▼
GameFightLogicTest.PreGameForAfterCreateDefenseCore()        // 防守核心创建后的钩子
    │  ① BuffHandler.manager.ClearAbyssalBlessing()           // 清上一场遗留，防可重复馈赠跨场叠加
    │  ② 逐个 AddAbyssalBlessing(new AbyssalBlessingEntityBean(info))
```

- **时序铁律**：`BuffHandler.AddAbyssalBlessing` 以防守核心为 BUFF 目标，**必须在防守核心创建后调用**；此前调用会 `LogWarning` 跳过（曾在 `GetTestData()` 直接调导致 NullReferenceException）。测试模式统一走 `GameFightLogicTest.PreGameForAfterCreateDefenseCore`（基类 `GameFightLogic.PreGame` 在 `InitFightConstData()` 后调用的 virtual 钩子）。
- **重开语义**：测试战斗结算后「下一步」重进战斗仍走同一钩子（清理+重加），故每场战斗馈赠状态一致；同一族配多行时后添加替换先添加（同族升级替换机制，面板有提示）。
- **持久化**：`abyssalBlessingFightTestList`（族根 id 用 EditorPrefs **字符串**存储，避免 10 位 id 强转 int 溢出）+ `AbyssalBlessingFightTestItem{familyRootId, level}`。

## 卡片编辑器测试 (CardTest)

`TestSceneTypeEnum.CardTest` 面板（`GameTestEditor.DrawCardTest`）有两个入口：

- **🎛️ 卡片编辑器**：`LauncherTest.StartForCreatureCardEditor(creatureId, npcInfoId)`（沿用面板的生物/NPC ID 作初始值，creatureId>0 默认生物模式否则 NPC 模式）→ 纯代码 IMGUI 面板 `TestCreatureCardGUI`（不依赖预制，单例 `Instance` 防重复叠加）。图标/模型尺寸校准（小卡/大卡图标缩放与位置、场景模型 size_spine，写回 `excel_creature_model` 的 `ui_data_s`/`ui_data_b`/`size_spine`）也在本面板——原预制体版「显示卡片」`UITestCard` 已删除并入。
- **🧪 Mod幻化药测试**：面板下拉（`DrawTransformPotionTest`/`EnsureTransformPotionOptions`，仅 Play 模式构建候选，首项「无幻化(原形象)」+ 配置表全部幻化药 `item_type==TransformPotion(18)`，显示名=道具名[自ID]，选择索引 `transformPotionTestSelectIndex` EditorPrefs 持久化）→ `LauncherTest.StartForTransformPotionTest(itemId)` → 纯代码 IMGUI 面板 `TestTransformPotionGUI`：给基础生物(2001)设 `transformItemId` 后走真实卡片 SetData 链，**小卡=Chess 基础形象(世界/战斗/普通卡片)、大卡详情=Avator 高清形象(详情UI含自带 ui_data_b 尺寸)**，与魔物管理吃幻化药同显示路径；面板还展示所选药的 other_data 三段解析（chess/avator/uiData）与各 spine 资源在已加载 Mod 中的命中状态（`ModHandler.Instance.IsModAsset`，✓/✗ 便于排查 Mod 资源缺失）。

### 流程

```
GameTestEditor.DrawCardTest()                    // 「🎛️ 卡片编辑器」按钮
    ▼
LauncherTest.StartForCreatureCardEditor(creatureId, npcInfoId)
    │  ClearWorldData() → DoF Off → CameraHandler.InitData() → CloseAllUI() → 清旧面板
    ▼
TestCreatureCardGUI.Start()
    │  自建 ScreenSpaceOverlay Canvas(1920x1080 适配, sortingOrder=5000, 随面板销毁)
    │  → Resources.Load 实例化真实预制体 UIViewCreatureCardItem + UIViewCreatureCardDetails
    │  → NormalizeRoot 固化尺寸+居中锚点(防拉伸型根节点铺满Canvas)
    │  → CreateSceneSpineDisplay() 场景Spine展示(见下) → RefreshCards() → SyncCalibrationInputs()
    ▼
左侧面板 OnGUI: 来源切换(生物/NPC) + 下拉(懒加载 CreatureInfoCfg/NpcInfoCfg, id+名字) + 手动ID(long, 非空合法优先)
    │  稀有度下拉(RarityInfoCfg 全量行含999魔王配色档) + 等级滑条(0~10) + 缩放滑条(0.5~2) + 场景Spine开关
    │  + 图标/模型尺寸校准区(小卡/大卡图标缩放与X/Y + 模型大小size_spine, FloatEditState 滑条+文本双向同步)
    ▼
RefreshCards(): new CreatureBean(creatureId/npcInfo) → 覆写 rarity/level → AddSkinForBase()
    → 小卡 SetData(creature, ShowNoPopup)(禁用悬停弹窗) + 大卡 SetData(creature)
    → RefreshSceneSpine(creature) 刷新场景目标模型 → ApplyCustomColors()
    → 数据参数变更后 SyncCalibrationInputs() 读回新模型配置显示值, 再 ApplyIconCalibration() 应用校准(防旧值覆盖新模型)
```

### 场景Spine展示（大小对比）

卡片编辑器除小卡/大卡 UI 外，还在**世界空间**并排摆放两个场景 Spine 模型，方便对比生物在场景中的实际大小：

- **标准模型**（左）：固定 `CreatureBean(2001)` 骷髅战士 + `AddSkinForBase()`，作大小对比基准。
- **目标模型**（右）：当前选中生物，随 `RefreshCards` 一起刷新（换骨/换肤/重置缩放）。
- **创建链**：`new GameObject` → `SpineHandler.AddSkeletonAnimation(obj, creatureModel.res_name)` → `CreatureHandler.SetCreatureData(spine, creature)`（场景缩放 = `size_spine × GetBodySizeScale()`，与基地/战斗场景真实大小同口径）→ `PlayAnim(Idle)` 循环待机；两模型脚下踩 10x10 地平面（顶面 y=0，x=±1.1 并排）。
- **相机**：主相机 HideAllCM + 激活 + blend0 后摆到 `(0,3.6,-6)` LookAt `(0,2.9,0)` 侧视微俯视，把模型框到屏幕底部避开中间卡片（与特效测试同套镜头逻辑）。
- **面板区**：「场景Spine」开关（显隐根节点+地平面）+ 大小数值行（标准缩放 | 当前缩放 = 模型 size_spine × 体型倍率）。
- **清理**：`OnDestroy` 销毁场景根节点与地平面（相机不还原，与其它测试一致，切模块时由 `CameraHandler.InitData` 重置）。
- **注意**：NPC 的体型倍率在 `new CreatureBean(npcInfo)` 时按 `GetBodySizeRandomScale` 区间随机一次，故 NPC 模式下每次数据变更重建生物都会重掷体型——场景目标模型大小随之变化属预期（真实创建链行为）。

### 关键点

- **卡片预览与运行时测试**：`游戏/卡牌预览` 已支持在编辑模式预览真实大小卡、NPC、等级、稀有度和 BUFF 满值扫光，见 [编辑器扩展指南](../editor-extension-system/SKILL.md#卡牌预览-creaturecardpreviewwindow)。原 `TestCreatureCardGUI` 保留给完整运行时 `SetData`、场景模型对比与配置校准。编辑模式窗口仅绑定显示字段，属性按基础配置展示，不经过运行时属性管线。
- **自定义颜色（勾选后覆盖配置色实时预览）**：主板色(支持渐变) `GameUIUtil.SetGradientColor` 到小卡 `ui_CardBgBorad` + 大卡 `ui_CardBgBoard`/`ui_CardSceneBg`；副板色到小卡 `ui_IconContent` + 大卡 `ui_CardRate`；等级色直设两者 `ui_LevelText.color` 与 `ui_Name.color`，让名字和等级保持同色（均为 public 字段，无需改卡片视图代码）。每个颜色经 `ColorEditState`（颜色值+RGB/Hex文本框双向同步：滑条/调色盘/读配置→`SetColor` 全同步，RGB 文本输入→`ApplyRgbInput` 同步 Hex 保留原文，Hex 输入→`ApplyHexInput` 同步 RGB 保留原文）支持四种编辑方式：RGB 滑条 + RGB 数值输入(0~255) + Hex 输入 + 16 色调色盘点选（预设色与 NpcCreateEditorWindow 皮肤调色盘同一套，当前色块显示✔）。
- **变更检测**：数据指纹 `ComputeDataKey()`(来源/id/稀有度/等级) 变更才重建生物；颜色/缩放/校准变更仅轻量覆盖，不重建 Spine 防拖拽滑条时反复加载骨骼。
- **图标/模型尺寸校准**（原 UITestCard「显示卡片」并入）：`FloatEditState`（值+文本框双向同步，滑条拖动强制同步文本框、文本输入合法即应用，同 `ColorEditState` 模式）调小卡/大卡 `ui_Icon` 的 `localScale`/`rectTransform.anchoredPosition` 与场景模型 `size_spine`（`ApplyIconCalibration` 应用到卡片图标与目标模型，场景实际缩放=size_spine×体型倍率）；保存从**实际显示值**取数写回 `excel_creature_model[生物模型信息].xlsx`（CreatureModel sheet）的 `ui_data_s`/`ui_data_b`/`size_spine` + `ExcelToJsonItem` + 反射清 `CreatureModelCfg` 缓存立即生效（**注意是 `CreatureModelCfg`[尺寸表 fileName=CreatureModel]，不是名字相近的 `CreatureModelInfoCfg`[部件资源表 fileName=CreatureModelInfo]，清错缓存会导致保存后显示"还原"**；写盘有 try/catch 兜底，xlsx 被 Excel/WPS 占用时面板红字提示而非静默失败）。注意与旧 UITestCard 的口径差异：`size_spine` 只存模型倍率因子（旧版存的是含体型倍率的总缩放，普通生物体型恒 1 两者等价，NPC 新口径更正确）。
- **保存颜色到配置表**（`#if UNITY_EDITOR`）：`ExcelUtil.SetExcelData` 写回当前稀有度行 `ui_board_color`/`ui_board_other_color`（`excel_rarity_info[稀有度].xlsx`，RarityInfo sheet）与当前等级行 `level_color`（`excel_level_info[等级信息].xlsx`，LevelInfo sheet，仅 level>=1）→ `ExcelUtil.ExcelToJsonItem` 再生 JSON → 反射清 Cfg 的 `dicData`/`arrayData` 静态缓存立即生效（运行时程序集无法引用编辑器程序集的 `GameTestEditor.ClearCfgBaseStaticCache`，面板内就地反射实现）。
- **0 级无等级色配置**：`LevelInfoCfg.GetLevelColor(0)` 固定白色，等级色编辑器在 level=0 时禁用并提示。

## 献祭升级测试 (CreatureSacrifice)

`TestSceneTypeEnum.CreatureSacrifice` —— 读取某个**真实存档**的数据，对其中一只生物直接发起献祭升级，便于验证成功率公式/升级成长/保底等，且**不会把结果写回真实存档**（依赖上面的[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)）。

### 流程

```
GameTestEditor.DrawCreatureSacrificeTest()                     // Inspector 配置
    │  存档槽位(1~3，与游戏一致：UserData_1/2/3) → 「加载存档生物」→ LoadSacrificeTestCreatures()
    │      用 UserDataService.ChangeSlot(slot).Load(false) 读存档
    │      把背包生物列表(GetUserBackpackCreatureData().listBackpackCreature)填进目标生物下拉(uuid + 显示名)
    │  目标生物下拉 / 手动成功率开关 + 成功率 Slider(0~1)
    │  ▶️ 开始 → launcher.StartForCreatureSacrificeTest(slot, uuid, useManualRate, manualRate)
    ▼
LauncherTest.StartForCreatureSacrificeTest(...)                // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ① UserDataService 重新加载该槽位存档为 UserDataBean
    │  ② 按 uuid 在背包生物列表中定位目标生物(必须同一引用)
    │  ③ GameDataHandler.manager.SetUserData(userData) + isTestSimulation=true  // 存档替换为运行时数据并开测试模拟
    │  ④ 注册一次性 World_EnterGameForBaseScene 回调
    │  ⑤ WorldHandler.EnterGameForBaseScene(userData)   // 进入基地(含祭坛)
    ▼
回调触发(基地场景就绪) → 注销自身 → 构建 CreatureSacrificeBean{ targetCreature,
    useManualSuccessRate, manualSuccessRate } → GameHandler.StartCreatureSacrifice(bean)
```

### 关键点

- **使用存档真实数据**：献祭流程内所有数据都走 `GameDataHandler.manager.GetUserData()`，因此把存档 `SetUserData` 进运行时即可让祭品列表、保底、目标生物属性全部来自该存档。
- **目标生物同一引用**：`UICreatureSacrifice.InitCreaturekData` 用 `creatureData != targetCreature` 按引用排除目标，故 `StartForCreatureSacrificeTest` 必须从加载后的 `userData.GetUserBackpackCreatureData().listBackpackCreature` 中按 uuid 取出**同一引用**。
- **手动 vs 真实成功率**：`CreatureSacrificeBean` 保留 `useManualSuccessRate/manualSuccessRate`（`isTestMode` 已删，测试判定改读全局 `isTestSimulation`）；`CreatureSacrificeLogic.StartSacrifice` 在 `isTestSimulation && useManualSuccessRate` 时用手动值掷骰，否则走 `CreatureUtil.GetSacrificeSuccessRate` 公式。
- **不落盘**：由[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)统一保证；`CreatureSacrificeLogic` 的失败落盘与 `SaveAndEndGame` 直接调 `SaveUserData()`（测试模拟下自动 no-op），升级/祭品消耗只在内存生效，退出测试即丢弃。
- **场景依赖**：献祭需要基地场景的祭坛，故必须先 `EnterGameForBaseScene` 再发起；用一次性 `World_EnterGameForBaseScene` 事件等待场景就绪。

## 魔物进阶测试 (CreatureVat)

`TestSceneTypeEnum.CreatureVat` —— 读取某个**真实存档**的数据，覆盖「解锁的升阶容器(VAT)数量」与「魔晶加速等级」后进入基地，直接打开魔物进阶 UI(`UICreatureVat`)，便于验证进阶流程/加速/BUFF 增益等，且**全程内存模拟，不会写回真实存档**（依赖[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)）。

### 流程

```
GameTestEditor.DrawCreatureVatTest()                           // Inspector 配置
    │  存档槽位(1~3) / 解锁VAT数量 IntSlider(1~6) / 解锁加速等级 IntSlider(0~5)  // 均自由选择,拉满=全解锁(默认拉满)
    │  ▶️ 开始 → launcher.StartForCreatureVatTest(slot, vatNum, addProgressLevel)  // 直接传具体值
    ▼
LauncherTest.StartForCreatureVatTest(...)                      // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ① UserDataService 加载该槽位存档为 UserDataBean
    │  ② GameDataHandler.manager.SetUserData(userData) + isTestSimulation=true  // 存档替换为运行时数据并开测试模拟
    │  ③ 覆盖解锁(传入值按配置 level_max 钳制):AddUnlock(CreatureVat)
    │             + AddUnlock(CreatureVatAdd, 目标数量-基础creatureVatMax)
    │             + AddUnlock(CreatureVatAddProgress, 加速等级)  // 均按目标值覆盖,含降级/置0
    │  ④ 注册一次性 World_EnterGameForBaseScene 回调
    │  ⑤ WorldHandler.EnterGameForBaseScene(userData)
    ▼
回调触发(基地场景就绪) → 注销自身 → UIHandler.OpenUIAndCloseOther<UICreatureVat>()  // 不落盘由全局标记统一拦截
```

### 关键点

- **VAT数量 = 基础 `creatureVatMax`(默认1) + `CreatureVatAdd` 研究等级**，且受 `CheckIsUnlock(UnlockEnum.CreatureVat)` 门控。故测试须先 `AddUnlock(CreatureVat)`，再把 `CreatureVatAdd` 等级覆盖为 `目标数量 - creatureVatMax`。滑条拉满=全解锁，数量 = `creatureVatMax + CreatureVatAdd.level_max`(当前=1+5=6)。
- **加速等级 = `CreatureVatAddProgress` 研究等级**(0=锁定，隐藏加速按钮；等级=每次加速推进秒数)。滑条拉满=全解锁=该研究 `level_max`(当前=5)。传 0 即测试「加速未解锁」态。
- **自由选择而非勾选**：编辑器两项都是 `EditorGUILayout.IntSlider`（VAT 1~6、加速 0~5，默认取上限=全解锁），直接把**具体数值**传给 `LauncherTest`；`LauncherTest` 再用 `ResearchInfoCfg.GetItemDataByUnlockId(...).level_max` `Mathf.Clamp` 钳制，容错编辑器常量与配置的漂移。
- **不落盘(全程模拟)**：由[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)统一保证——`UICreatureVat` 的开始/完成进阶直接 `SaveUserData()`（测试模拟下自动 no-op），无需自身测试标记；被动 tick 与魔晶加速本就不存档。
- **无需选目标生物**：进阶目标/素材魔物都在 `UICreatureVat` 内选择，故编辑器只需选存档，不像献祭测试那样预加载生物下拉。

## 魔汁机测试 (CreatureJuicer)

`TestSceneTypeEnum.CreatureJuicer` —— 读取某个**真实存档**的数据，覆盖「魔汁机解锁 + 投入魔物可选上限」后进入基地，直接打开魔汁机 UI(`UICreatureJuicer`)，便于验证多选投入/上限门控/榨汁流程等，且**全程内存模拟，不会写回真实存档**（依赖[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)）。

### 流程

```
GameTestEditor.DrawCreatureJuicerTest()                        // Inspector 配置
    │  存档槽位(1~3) / 投入魔物上限 IntSlider(5~15)  // 自由选择,拉满=全解锁(默认拉满)
    │  ▶️ 开始 → launcher.StartForCreatureJuicerTest(slot, juicerCreatureMax)  // 直接传具体值
    ▼
LauncherTest.StartForCreatureJuicerTest(...)                   // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ① UserDataService 加载该槽位存档为 UserDataBean
    │  ② GameDataHandler.manager.SetUserData(userData) + isTestSimulation=true  // 存档替换为运行时数据并开测试模拟
    │  ③ 覆盖解锁(传入值按配置 level_max 钳制):AddUnlock(Juicer)
    │             + AddUnlock(JuicerNum, 目标上限-基础juicerCreatureMax)  // 按目标值覆盖,含降级/置0
    │             + AddUnlock(JuicerCrystalExp, 满级)  // 魔晶加减行可见(未解锁隐藏态需真实存档验证)
    │  ④ 注册一次性 World_EnterGameForBaseScene 回调
    │  ⑤ WorldHandler.EnterGameForBaseScene(userData)
    ▼
回调触发(基地场景就绪) → 注销自身 → UIHandler.OpenUIAndCloseOther<UICreatureJuicer>()
    │  actionForExit = 返回 UIBaseMain(与场景E键交互入口一致)  // 不落盘由全局标记统一拦截
```

### 关键点

- **投入上限 = 基础 `juicerCreatureMax`(默认5) + `JuicerNum` 研究等级**，运行时经 `UserUnlockBean.GetUnlockJuicerCreatureMax()` 读取。故测试须先 `AddUnlock(Juicer)`，再把 `JuicerNum` 等级覆盖为 `目标上限 - juicerCreatureMax`。滑条拉满=全解锁，上限 = 5 + `JuicerNum.level_max`(当前=5+10=15)。
- **自由选择而非勾选**：编辑器用 `EditorGUILayout.IntSlider`(5~15，默认取上限=全解锁）直接把**具体数值**传给 `LauncherTest`；`LauncherTest` 再用 `ResearchInfoCfg.GetItemDataByUnlockId(...).level_max` `Mathf.Clamp` 钳制，容错编辑器常量与配置的漂移（与魔物进阶测试同套路）。
- **退出落点**：测试入口注入 `actionForExit → UIBaseMain`，与场景 E 键交互(`ControlInteractionEnum.JuicerInteraction`)打开时的行为一致（进阶测试注入的是 UIBaseCore，两者入口语义不同）。
- **无需选目标生物**：投入魔物在 `UICreatureJuicer` 内多选（仅空闲且未上阵），故编辑器只需选存档，不像献祭测试那样预加载生物下拉。
- **不落盘(全程模拟)**：由[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)统一保证。

## 挑战100勇士测试 (FightSceneTest 子模式 ChallengeHundred)

`FightTestModeEnum.ChallengeHundred`（战斗场景测试的第 4 个子模式）—— **下拉选择 `FightTypeChallengeHundredInfo` 配置行 + 存档槽位**，手搓传送门随机数据（冻结该行）直接进入挑战100勇士战斗，**不走真实传送门的出现概率判定**；防守方使用所选存档的魔王+当前出战阵容，**全程测试模拟不落盘回真实存档**（依赖[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)）。

### 流程

```
GameTestEditor.DrawFightSceneTest()                        // 战斗测试模式选 ChallengeHundred 后走独立分支
    ▼ DrawFightSceneTestChallengeHundred()                 // 与征服BOSS关同级的独立简化配置区
    │  配置行下拉(EnsureChallengeHundredRowOptions 懒加载：FightTypeChallengeHundredInfoCfg.GetAllArrayData()
    │    按 id 排序，选项「[id] 难度:{difficulty_levels} 强度x{attack_intensity_baserate} {remark}」；
    │    「🔄 刷新列表」清选项缓存 + ClearCfgBaseStaticCache(typeof(FightTypeChallengeHundredInfoCfg))；
    │    「📂 配置表」打开 excel_fight_type_challenge_hundred_info[战斗-挑战100勇士].xlsx)
    │  存档槽位 IntPopup(0=当前测试数据 InitTestData 伪造数据,1~3=读 UserData_1/2/3 作为运行时数据)
    │  ▶️ 开始挑战100勇士测试 → launcher.StartForChallengeHundredTest(rowId, saveSlot)
    ▼
LauncherTest.StartForChallengeHundredTest(rowId, saveSlot = 0)   // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ⓪ ClearTestGUIs() 清理残留纯GUI测试面板(所有 StartFor* 入口统一收口)
    │  ① FightTypeChallengeHundredInfoCfg.GetItemData(rowId) 校验配置行存在(找不到 LogError 返回)
    │  ② saveSlot>0 时读档:UserDataService.ChangeSlot(saveSlot).Load(false) → SetUserData(献祭/故事测试同范式)
    │  ③ isTestSimulation = true   // 奖励结算/掉落入账等 SaveUserData 被 GameDataManager 统一拦截,测试数据不保存
    │  ④ 手搓 GameWorldInfoRandomBean: worldId=1、gameFightType=ChallengeHundred，
    │     调 SetRandomDataForChallengeHundred(challengeHundredInfo, 行难度首档) 逐难度预生成并默认进入该档(普通3箱/BOSS翻倍)
    │  ⑤ new FightBeanForChallengeHundred(gameWorldInfoRandomData)
    │     → InitData 从当前 UserData 取 selfCreature(防守核心)+GetLineupCreature(当前出战阵容)
    │  ⑥ WorldHandler.EnterGameForFightScene(fightData)
```

### 关键点

- **冻结链路即真实链路**：`SetRandomDataForChallengeHundred` 与真实传送门生成共用同一方法（逐难度预生成配置行 id/道路数/道路长度/3 箱奖励），测试额外传「配置行难度首档」作为默认难度（大于当前研究上限时仅生成测试数据），故测试进战斗所见强度/敌人构成/奖励与正式玩法一致；区别仅在世界来源是手搓而非传送门概率刷出。
- **存档意义=防守阵容**：`FightBeanForChallengeHundred.InitData()` 从当前 `UserData` 读 `selfCreature`（魔王防守核心）与 `GetLineupCreature(GetLineupFightIndex())`（当前出战阵容），故选 1~3 槽位即用该存档真实阵容测试；选 0 用 `InitTestData` 伪造数据（50 只随机生物满阵容）。
- **不落盘**：统一 `isTestSimulation = true`（无论槽位 0 还是 1~3），复位仍由 `WorldHandler.EnterMainForBaseScene` 收口。
- **rowId 来自配置表**：`excel_fight_type_challenge_hundred_info[战斗-挑战100勇士].xlsx`（一行=一个挑战配置，`difficulty_levels` 列声明该行可被哪些难度抽中）。
- **参数持久化**：`challengeHundredTestRowSelectIndex`/`challengeHundredTestSaveSlot`(0~3 钳制) EditorPrefs 持久化；选项缓存 `challengeHundredRowOptions`/`challengeHundredRowIds` 懒加载不持久化（均在 `GameTestEditorPartial`）。

## 无尽模式测试 (FightSceneTest 子模式 Infinite)

`FightTestModeEnum.Infinite`（战斗场景测试的第 5 个子模式）—— **下拉选择 `FightTypeInfiniteInfo` 配置行（一行=世界+难度）+ 存档槽位**，手搓传送门随机数据（冻结该世界+难度+道路）直接进入无尽战斗，**不走真实传送门的出现概率判定与无尽研究解锁判定**（可测未解锁难度）；防守方使用所选存档的魔王+当前出战阵容，**全程测试模拟不落盘回真实存档**（依赖[测试模拟不落盘通用机制](#测试模拟不落盘通用机制)）。

### 流程

```
GameTestEditor.DrawFightSceneTest()                        // 战斗测试模式选 Infinite 后走独立分支
    ▼ DrawFightSceneTestInfinite()                         // 与挑战100勇士同级的独立简化配置区
    │  配置行下拉(EnsureInfiniteRowOptions 懒加载：FightTypeInfiniteInfoCfg.GetAllArrayData()
    │    按 world_id→level 排序，选项「[world_id] 世界名 难度N (每轮强度x{round_intensity_addrate}) {remark}」，
    │    世界名直读 Language_GameWorldInfo_cn.txt(走通用 helper LoadLanguageForCn，不切 LanguageCfg 语言)；
    │    「🔄 刷新列表」清选项缓存 + ClearCfgBaseStaticCache(typeof(FightTypeInfiniteInfoCfg))；
    │    「📂 配置表」打开 excel_fight_type_infinite_info[战斗-无尽模式].xlsx)
    │  存档槽位 IntPopup(0=当前测试数据 InitTestData 伪造数据,1~3=读 UserData_1/2/3 作为运行时数据)
    │  ▶️ 开始无尽模式测试 → launcher.StartForInfiniteTest(worldId, level, saveSlot)
    ▼
LauncherTest.StartForInfiniteTest(worldId, difficultyLevel, saveSlot = 0)   // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ⓪ ClearTestGUIs() 清理残留纯GUI测试面板(所有 StartFor* 入口统一收口)
    │  ① 硬校验同难度征服行 FightTypeConquerInfoCfg.GetItemData(worldId, difficultyLevel)
    │     (无尽复用其怪物构成/数量/时长/道路区间, 缺失 LogError 返回)
    │  ② 软校验无尽行 FightTypeInfiniteInfoCfg.GetItemData(worldId, difficultyLevel)
    │     (缺失时 LogWarning，轮次强度倍率按 1 处理，场地回退到征服 BOSS 场地)
    │  ③ saveSlot>0 时读档:UserDataService.ChangeSlot(saveSlot).Load(false) → SetUserData(挑战100勇士测试同范式)
    │  ④ isTestSimulation = true   // 奖励结算/掉落入账等 SaveUserData 被 GameDataManager 统一拦截,测试数据不保存
    │  ⑤ 手搓 GameWorldInfoRandomBean: worldId/gameFightType=Infinite/difficultyLevel/
    │     roadNum/roadLength 复用同难度征服行 GetRandomRoadNum()/GetRandomRoadLength() 区间随出并冻结
    │     (不经 SetRandomDataForInfinite 的解锁判定, 可测未解锁难度)
    │  ⑥ new FightBeanForInfinite(gameWorldInfoRandomData)
    │     → InitData 从当前 UserData 取防守核心和出战阵容，优先取无尽行 fight_scene_id，填充第 1 轮进攻队列
    │  ⑦ WorldHandler.EnterGameForFightScene(fightData)
```

### 关键点

- **一行=世界+难度**：无尽配置行按 (world_id, level) 索引（难度 2~10，无尽无难度1），下拉选中一行即同时确定 worldId+difficultyLevel，故无需像征服BOSS关测试那样分手填世界 ID 与难度。
- **复用征服行是硬依赖**：`FightBeanForInfinite.InitData()` 必需同难度征服行（复用怪物构成/数量/时长/魔晶掉落），缺失直接 LogError 返回。无尽行提供 `round_intensity_addrate` 和 `fight_scene_id`。当前难度 2–10 均为天空石台 `60001`，未配置场地时回退到同难度征服 BOSS 场地。
- **存档意义=防守阵容**：`FightBeanForInfinite.InitData()` 从当前 `UserData` 读 `selfCreature`（魔王防守核心）与 `GetLineupCreature(GetLineupFightIndex())`（当前出战阵容），故选 1~3 槽位即用该存档真实阵容测试；选 0 用 `InitTestData` 伪造数据（50 只随机生物满阵容）。
- **冻结链路即真实链路**：测试手搓的 randomData 字段（worldId/difficultyLevel/roadNum/roadLength）与真实传送门 `SetRandomDataForInfinite` 的产出同口径（道路同样取自同难度征服行区间），故测试进战斗所见强度/敌人构成/配置场地与正式玩法一致；区别仅在世界来源是手搓而非传送门概率刷出、且可测未解锁难度。
- **不落盘**：统一 `isTestSimulation = true`（无论槽位 0 还是 1~3），复位仍由 `WorldHandler.EnterMainForBaseScene` 收口。
- **rowId 来自配置表**：`excel_fight_type_infinite_info[战斗-无尽模式].xlsx`（一行=一个世界的一个难度，`round_intensity_addrate` 列控制每轮强度递增倍率，`fight_scene_id` 配置专属场地）。
- **参数持久化**：`infiniteTestRowSelectIndex`/`infiniteTestSaveSlot`(0~3 钳制) EditorPrefs 持久化；选项缓存 `infiniteRowOptions`/`infiniteRowWorldIds`/`infiniteRowLevels` 懒加载不持久化（均在 `GameTestEditorPartial`）。

## 终焉议会测试 (DoomCouncil)

`TestSceneTypeEnum.DoomCouncil` —— **下拉选择议案 + 存档槽位**后直接进入指定议案的议会流程；议案下拉列出全部配置（不按研究解锁过滤），每项显示 `[id] 名称 - 内容`，可再用「查看所有固定议员」切换到全固定议员测试。选择真实存档时全程内存模拟，不写回真实存档。

### 流程

```
GameTestEditor.DrawDoomCouncilTest()
    │  EnsureDoomCouncilBillOptions：DoomCouncilInfoCfg 全量行按 id 排序
    │    名称/内容直读 Language_DoomCouncilInfo_cn.txt(name→content、details→content_1)
    │    不调用 LanguageCfg.ChangeLanguageData，避免篡改运行中游戏语言
    │  存档槽位 IntPopup(0=当前测试数据,1~3=读取 UserData_1/2/3)
    ▼ ▶️ 开始终焉议会 / ▶️ 查看所有固定议员
LauncherTest.StartForDoomCouncil(billId, saveSlot) / StartForDoomCouncilAllFixed(billId, saveSlot)
    │  PrepareDoomCouncilTestData：校验议案配置 → saveSlot>0 时读档 SetUserData
    │    → isTestSimulation=true(贿赂、好感、议案效果等 SaveUserData 均不落盘)
    ▼
new DoomCouncilBean(billId) → GameHandler.StartDoomCouncil
    (AllFixed 额外设 isTestAllFixedCouncilor=true)
```

### 关键点

- **刷新列表**：清空 `doomCouncilBillOptions`/`doomCouncilBillIds` 并 `ClearCfgBaseStaticCache(typeof(DoomCouncilInfoCfg))`，下次绘制重建；语言表每次重建时直读文件。
- **参数持久化**：`doomCouncilBillSelectIndex`/`doomCouncilTestSaveSlot`(0~3 钳制) 存 EditorPrefs；旧的手填 `doomCouncilBillId` 与「加载名字」已移除。
- **存档意义**：使用所选存档的魔王、魔物、背包、资源、解锁与固定议员好感等真实数据；空档/缺失档会 LogError 并阻止进入。槽位 0 沿用当前测试数据，两个入口也都开启 `isTestSimulation`。

## 场景编辑测试 (FightSceneTest 子模式 SceneEdit)

`FightTestModeEnum.SceneEdit`（战斗场景测试的第 6 个子模式）—— 配置与普通模式完全相同（测试生物/场景/敌人/BUFF/固定属性），开始测试后在**运行中编辑战斗场景**（Hierarchy 拖入新预制、移动/旋转/缩放原有物体），Inspector 会话区提供「💾 保存场景编辑」（写回场景预制资产）与「↩️ 还原场景」（回到开始测试时的样子）按钮。**纯编辑器侧实现**（`GameTestEditorSceneEdit.cs`，GameTestEditor 的 partial），不新增 LauncherTest 入口——开始按钮复用 `GetTestData()` + `StartForFightSceneTest`。

### 流程

```
GameTestEditor.DrawFightSceneTest()                        // 战斗测试模式选 SceneEdit(配置区同普通模式不早退)
    ▼ ▶️ 开始场景编辑测试
    │  GetTestData() + launcher.StartForFightSceneTest(fightData)   // 与普通模式同一入口
    │  BeginSceneEditSession()：清旧快照+清扫泄漏备份+记录旧场景引用(sceneEditPrevSceneObj)
    │    + sceneEditPendingSnapshot=true
    ▼
EditorApplication.update 轮询(OnSceneEditUpdate)
    │  等 战斗场景实例 != 旧场景(防拍到未卸载的旧场景) 且 防守核心已创建
    │  (此时场景位置/道路/Details 均已按配置处理完, 才是最终初始状态)
    ▼
CaptureSceneEditSnapshot(sceneObj)
    │  创建已禁用的隐藏临时根 → 在其下 Instantiate 整场景克隆
    │  快照根 SetActive(false) + HideAndDontSave → 脱离临时根，finally 销毁临时根
    │  记录场景预制路径 sceneEditPrefabPath(fightData.fightSceneId → FightSceneCfg.name_res)
    ▼
用户在 Hierarchy 编辑场景(拖入新预制/移动旋转缩放/删除/重命名)
    ▼
💾 保存场景编辑：ComputeSceneEditDiff(快照 vs 运行时场景) → 二次确认
    │  → PrefabUtility.LoadPrefabContents → ①按路径写 TRS ②新增预制 InstantiatePrefab 保链接
    │    (非预制物体整体克隆) → SaveAsPrefabAsset 写回预制资产 → 重新拍摄快照(存档点语义)
↩️ 还原场景：RestoreSceneEditLevel 按快照逐层恢复
    │  新加的删除、动过的回位(TRS+激活+顺序)、删掉的从备份克隆补回
```

### 关键点

- **改动匹配=「同名第N个」逐层匹配**：备份子物体按 名字+同名序号 匹配运行时子物体，定位路径形如 `/Details#0/Day#0/FlowerSea#0`；用户**重命名**原物体会被视为「删除+新增」（其变换修改丢失、按新增物体处理），属已知限制。
- **保存范围**：仅「新增预制/物体」+「原有物体的位置/旋转/缩放修改」。**不保存**：删除原物体（仅在确认框提示，需删请直接编辑预制）、激活状态（Details 显隐由场景配置 details 驱动）、组件参数修改。新增只收集**最外层**未匹配节点：预制实例走 `PrefabUtility.InstantiatePrefab` 保链接（来源=场景预制自身的套娃跳过）、非预制物体整体克隆（内部预制链接保留、组件当前值一并拷贝）。
- **道路排除**：`FightSceneRoad` 是战斗逻辑运行时动态加载进场景根的（WorldHandler.LoadFightScene），快照/保存/还原三环均按根层物体名跳过（实例名可能带 `(Clone)` 后缀）。
- **快照全程保持非激活**。首次与保存后的快照均在已禁用的临时父节点下克隆，再禁用快照根并脱离父节点，临时父节点在 finally 中销毁。克隆期间保持 activeInHierarchy=false，避免备份组件执行 OnEnable/OnDisable、抢占并清空正在使用的全局平面反射纹理。
- **还原即快照语义**：快照在开始测试场景就绪后拍摄；**保存成功后会重新拍摄快照**（存档点语义——还原回到最近保存的状态而非最初状态）。
- **重开战斗会重载场景**：结算后点「下一步」走 `EnterGameForFightScene` 重新实例化场景，**未保存的编辑全部丢失**（面板 HelpBox 已提示）；重开后新旧场景结构一致，旧快照仍可继续用于 diff/还原。
- **备份生命周期**：退出 Play 自动销毁（playModeStateChanged）；域重载丢引用后按名字后缀 `_SceneEditBackup` + HideAndDontSave 扫描清扫（下次开始时）；快照对象不参与存档/打包（HideAndDontSave）。
- **会话跨 Inspector 保留**：备份、等待标记、旧场景引用、预制路径、检测结果与回调注册标记均为 `static` 共享字段；在 Hierarchy 选择物体导致 `GameTestEditor` Inspector 切换/重建后，回到 LauncherTest 仍能读到同一会话，不会出现 Console 已拍摄而面板显示未拍摄。
- **无持久化参数**：会话状态(备份/路径/检测结果)静态共享但不存 EditorPrefs，`fightTestMode=SceneEdit` 本身随既有机制持久化。

## 粒子特效测试 (EffectTest)

`TestSceneTypeEnum.EffectTest` —— 纯代码 IMGUI 面板(`TestEffectGUI`，不依赖任何预制)，下拉选择特效 id 后点播放，在 10x10 平面(顶面高度0)上方 1 格随机位置、**按该特效在正式游戏里的执行方法**播放，方向可选(随机/左/右，按生产 attackDirection 方向语义传递)，用于快速验证 `excel_effect_info` 配置的粒子在真实调用路径下的表现。

### 流程

```
GameTestEditor.DrawEffectTest()                        // Inspector 一个「▶️ 开始粒子特效测试」按钮(无参数)
    ▼
LauncherTest.StartForEffectTest()                      // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ⓪ ClearTestGUIs() 清理残留测试GUI面板(所有测试入口统一收口, 见下方「清理」)
    │  ① ClearWorldData() 清场(场景/粒子/逻辑)
    │  ② SetDepthOfField(Off) + CameraHandler.InitData() 加载主相机
    │  ③ CloseAllUI()
    │  ④ new GameObject("EffectTestGUI").AddComponent<TestEffectGUI>()
    ▼
TestEffectGUI.Start()                                  // Assets/Scripts/Component/UI/Test/TestEffectGUI.cs
    │  ① GameObject.CreatePrimitive(Plane) 建 10x10 平面(原始体默认即10x10, 顶面高度0)
    │  ② HideAllCM+激活主相机+blend0(与卡片测试镜头同逻辑)后摆到俯视平面视角 (0,13,-11) LookAt 原点
    ▼
面板 OnGUI: 手动ID输入框(空=用下拉; 非法/配置不存在回退下拉并提示) + 下拉懒加载 EffectInfoCfg.GetAllArrayData()(id+remark 作显示名, 当前项✔高亮)
    │  信息行显示 show_type(一次性/持久) + res_name + 正式调用方法名
    ▼
「▶️ 随机位置播放」→ 按「播放次数」(输入N, 点击后 Update 每帧播1次共N帧——单例粒子一帧只能Play一次)
    逐帧按 id 分发到正式游戏对应执行方法(见下方映射表), 每次位置 = (Random.Range(-5,5), 1, Random.Range(-5,5))
    方向 = GetPlayDirection()(选择左/右, 随机则每次播放重新随机左右, 与生产 attackDirection.x>0?Right:Left 同源)
```

### 关键点

- **特效 id 是 long**：面板解析/存储一律 long，不用 int（同 NPC 创建 GUI 版议会 id 教训）。
- **播放次数与手动ID**：播放次数输入 N(上限999)，点击后由 `Update` 每帧播一次共 N 帧（单例粒子一帧只能 Play 一次）；手动ID输入非空且存在于配置表时优先于下拉选择，非法/不存在回退下拉并在面板提示。
- **方向选择(随机/左/右 Toolbar)**：`GetPlayDirection()` 解析为 `Direction2DEnum.Left/Right`（随机=每次播放重新随机，与生产 `attackDirection.x>0?Right:Left` 同源），再按生产通道各自的方向语义传递——命中特效 `SingletonEffectParam.direction`(纯PS粒子 transform X 镜像 / VFX {Direction} int 注入，同 `PlayEffectForHit`)、血/护盾 `attDirection` 向量(x 符号决定朝向)、拖尾铺点走向(随机=随机水平向)、兜底 `ShowEffect(..., direction)`；游戏粒子方向只用 Left/Right(Direction2DEnum.Up/Down 仅 UI 气泡用)，故选项不含上下。
- **按正式调用方法分发**（面板信息行会显示所选特效的正式调用方法名）：
  - 攻击命中粒子(effect_hit 引用：100001/200001/300001/300002/400001~3/500001/500002/500003/600001/700001/800001/800002/900001~3) → `ShowEnduringSingletonEffect(id, {targetPos, direction})`（同 `BaseAttackMode.PlayEffectForHit`）
  - 1200001 血 / 1300001 护盾 → `ShowBloodEffect` / `ShowShieldHitEffect`(位置+(0,0.5,0)，方向按选择)
  - 1400001 / 1500001 → `ShowCreatureAscendAddProgressEffect`(向上飞2格) / `ShowCreatureAscendCompleteEffect`(随机稀有度主色，位置+(0,1.2,0))
  - 1000001 / 1100001 → `ShowCreaturePlaceEffect(effectId, pos)`(全局单例通道，同生产)
  - 1600001 拖尾 → 非播放式：Register 测试桶→Begin→沿水平方向铺 30 点→Flush 一次喷发（生产为攻击弹道每帧喂点；方向按选择，随机=随机水平向）
  - 1700001 冲击波 → `ShowEnduringSingletonEffect` 按生产同公式换算半径/时长乘数(测试半径5/波速10)
  - 1800001 地面火焰 → `ShowEnduringSingletonEffect` 带燃烧时长(5s)
  - 兜底(配置新增未归类) → 通用 `ShowEffect(..., direction)`
- **持久型特效(show_type=1)走全局单例**：同一特效重复播放会移动原实例(如 900003 落雷/1800001 地面火焰)——这是游戏真实行为，面板提示行已说明。
- **播放高度**：播放位置 y 取 1（`PlayHeight` 常量）——平面顶面在 y=0，播放点抬高 1 格后粒子正好落在平面上；`ShowEffect` 内部还会对 targetPos 做 +0.002 微抬防 z-fighting。
- **清理**：`OnDestroy` 销毁平面并注销拖尾测试桶；切换测试模块与重复开始的旧面板清理由 `LauncherTest.ClearTestGUIs()` 统一收口——该helper销毁 `TestEffectGUI.Instance`/`TestCreatureCardGUI.Instance`/`TestGameMasterGUI.Instance`/`TestTransformPotionGUI.Instance` 四个纯GUI面板（前两个手工创建于常驻启动场景，`ClearWorldData`/`UnLoadAllScene` 卸载不到；GM GUI/幻化药面板虽创建于游戏场景会随场景卸载，仍统一登记清理），**每个 `StartFor*` 入口首行都必须调用**（新增测试入口时别忘了），否则切换模块后旧面板与其场景(如粒子测试平面)会残留。

## 对话系统测试 (ConversationTest)

`TestSceneTypeEnum.ConversationTest` —— 自由输入对话文本 + 指定说话 NPC，在测试场景直接打开对话界面(`UIGameConversation`)，验证逐字动画/说话音效/名字/头像显示，无需进入议会场景。

### 流程

```
GameTestEditor.DrawConversationTest()                        // Inspector 配置
    │  说话NPC: 下拉(懒加载 NpcInfoCfg.GetAllArrayData，选项"id+中文名"直读 Language_NpcInfo_cn.txt，
    │           不切 LanguageCfg 语言；name=0 随机议员显示"(随机议员)") + 手动 NPC ID(long，非0优先于下拉)
    │  对话文本: TextArea 自由输入(不走多语言)
    │  ▶️ 开始对话展示 → 校验NPC配置存在/文本非空 → launcher.StartForConversationTest(npcId, content)
    ▼
LauncherTest.StartForConversationTest(npcId, content)        // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ① NpcInfoCfg.GetItemData(npcId) 校验 + 空文本拦截
    │  ② ClearWorldData() + SetDepthOfField(Off) + CameraHandler.InitData()  // 与卡片/NPC/特效测试同套路
    │  ③ isTestSimulation = true   // 对话UI带贿赂入口(贿赂固定议员会SaveUserData)，防误写真实存档
    │  ④ new CreatureBean(npcInfo) 构建说话生物(NPC构造入口初始化皮肤/装备/名字，与议会交谈同一数据口径)
    │  ⑤ new GameObject 兜底 creatureObj(UI中仅贿赂特效定位用，测试场景无实体，防空引用)
    │  ⑥ OpenUIAndCloseOther<UIGameConversation>() → SetData(obj, creature, content, 结束回调=CloseUI)
```

### 关键点

- **结束回调=关闭自身**：测试无后续界面，文本动画播完再点背景 → `CloseUI()` 关闭对话；动画播放中点背景仍按原逻辑仅跳过动画显示全文。
- **下拉中文名直读语言表**：选项名字直读 `Language_NpcInfo_cn.txt`（走通用 helper `LoadLanguageForCn(fileName)`，深渊馈赠的 `LoadAbyssalBlessingLanguageForCn` 已改为调它），不切 LanguageCfg 避免篡改运行中游戏语言；配置重导后点「🔄 刷新列表」清选项缓存 + `ClearCfgBaseStaticCache(typeof(NpcInfoCfg))` 反射清 Cfg 的 dicData/arrayData 静态缓存（通用 helper，从深渊馈赠的 `ClearAbyssalBlessingInfoCfgCache` 提炼，后者改为调它再补清族根/等级缓存）。
- **参数持久化**：手动 NPC ID 用 EditorPrefs **字符串**存储（10 位 id 超 int 上限，同深渊馈赠列表教训）；对话文本/下拉索引常规持久化。

## 故事演出测试 (StoryTest)

`TestSceneTypeEnum.StoryTest` —— 下拉选择故事配置后直接播放指定故事演出(`StoryHandler.PlayStory`)，按故事 scene_type 自动进入对应场景（基地/战斗/终焉议会），验证演出步骤编排与触发效果，无需依赖真实触发条件。

### 流程

```
GameTestEditor.DrawStoryTest()                           // Inspector 配置
    │  foldout「📖 故事演出测试」+ 🔄刷新列表(清选项缓存+ClearCfgBaseStaticCache(typeof(StoryInfoCfg))) + 📂故事配置表
    │  故事下拉(EnsureStoryTestOptions 懒加载，选项 `[id] 名字 [触发类型/场景/条件]`，名字直读 Language_StoryInfo_cn.txt)
    │  + 手动故事ID(long，非0优先于下拉)
    │  + 存档槽位 IntPopup(0=当前测试数据 InitTestData 伪造数据,1~3=读取 UserData_1/2/3 作为运行时数据,测试模拟不写回)
    │  ▶️ 播放故事演出 → StartTest → RunTest → launcher.StartForStoryTest(request.storyId, request.saveSlot)
    ▼
LauncherTest.StartForStoryTest(storyId, saveSlot = 0)     // Assets/Scripts/Game/Launcher/LauncherTest.cs
    │  ⓪ saveSlot>0 时先读档:UserDataService.ChangeSlot(saveSlot).Load(false) → SetUserData(献祭测试同范式,全程内存模拟)
    │  ① isTestSimulation = true
    │  ② 按故事 scene_type 进场景：
    │     Base        → EnterGameForBaseScene + 一次性 World_EnterGameForBaseScene 回调
    │     Fight       → 内置默认测试战斗数据 BuildStoryTestFightData()(1路x10/2波1010010001/5张2002/核心2001/MP9999)
    │                 进战斗 + 一次性 UIFightMain_CardCreateAnimEnd 回调(卡片出现动画播完,与真实触发同钩点)
    │     DoomCouncil → StartDoomCouncil(议案1000000001) + _ = WaitForDoomCouncilThenPlayStory 轮询场景就绪+1s缓冲
    ▼
场景就绪 → StoryHandler.Instance.PlayStory(storyId)
```

### 关键点

- **一次性回调统一走 `RegisterStoryTestPlayCallback(eventName, storyId)`**：重复调用先清旧回调再注册，防多次触发。
- **测试场景 StoryHandler 不注册自动触发**：`StoryHandler.InitData` 仅 `LauncherGame.Launch` 与 `LauncherTest.StartForNormalGame`（正常启动游戏）调用，StoryTest 测试入口故直接 `PlayStory` 手动播放。
- **参数持久化**：`storyTestId` 用 EditorPrefs **字符串**存储（10 位 id 超 int 上限，同对话测试 NPC ID 教训）；`storyTestSelectIndex`/`storyTestSaveSlot`(0~3)/`storyTestClearSlot`(1~3) 常规持久化；选项缓存字段 `storyTestOptions`/`storyTestIds` + 清除区状态缓存 `storyTestClearStatus` + 已播故事下拉缓存 `storyTestRemoveOptions`/`storyTestRemoveIds`/`storyTestRemoveSelectIndex`（数据依赖型下拉，构建时从 0 重建，**不持久化**）+ 折叠 `showStoryTest` 均在 `GameTestEditorPartial`。

### 清除存档故事演出数据

`DrawStoryTest` 播放区下方的独立区块，用于**反复测试同一存档的真实故事触发**（正常进游戏后首次触发条件重新生效）。区内含两个子区：

**① 清除该存档全部**：
```
目标存档槽位 IntPopup(1~3,storyTestClearSlot,切换即清状态缓存+已播故事下拉缓存)
🔍 查询状态 → RefreshStoryClearStatus():new UserDataService(slot).LoadStoryData() 只读 UserStory 拆分档,显示已播数量,并同时重建已播故事下拉(BuildStoryRemoveOptions)
🗑️ 清除该存档的故事演出数据 → ClearStoryDataForSlot(slot):
    二次确认 → UserDataService.DeleteStoryData() 删 UserStory_{slot} 拆分档(主档/其它拆分档不动)
    → 若 Application.isPlaying 且当前 userData.saveIndex==slot:同步清内存 dicPlayedStory
      + StoryManager.setExhaustedCondition/exhaustedForStoryData(防后续写盘写回旧记录/触发被耗尽缓存短路)
    → 清除后自动刷新状态显示
```

**② 删除指定故事**（仅移除一条已播记录，其余保留）：
```
已播故事下拉(选项=「查询状态」时从 dicPlayedStory 构建的 id+中文名,下标 storyTestRemoveIndex 持久;无记录时显示提示)
🗑️ 删除指定的故事数据 → RemoveStoryDataForSlot(slot, storyId):
    二次确认 → UserDataService.RemoveStoryData(storyId) 读档→移除→写回(仅动 UserStory 拆分档)
    → 运行时内存同步:userData.GetUserStoryData().RemoveStoryPlayed(storyId) + 清 setExhaustedCondition/exhaustedForStoryData
    → 删除后自动刷新状态与下拉
```

## 正常游戏启动 (NormalGame)

`TestSceneTypeEnum.NormalGame` —— 在测试场景(TestScene)里直接走与正式 `LauncherGame` 完全一致的真实开始流程，免去每次手动切到 `GameScene` 再运行。

### 流程

```
GameTestEditor.DrawNormalGameTest()              // Inspector 一个「▶️ 正常启动游戏」按钮
    ▼
LauncherTest.StartForNormalGame()                // Assets/Scripts/Game/Launcher/LauncherTest.cs
    ▼
StoryHandler.InitData()                          // 与 LauncherGame.Launch() 对齐:注册故事演出自动触发(漏调则进档后引导演出永不触发)
    ▼
WorldHandler.EnterMainForBaseScene()             // 与 LauncherGame.Launch() 调用同一入口
    │  清理运行时数据/BUFF/UserData → 加载基地场景 → VolumeHandler 初始化
    ▼
打开主菜单 UIMainStart + 播放主界面音乐
```

### 关键点

- **复用正式入口**：直接调 `WorldHandler.Instance.EnterMainForBaseScene()`，和 [LauncherGame.cs](Assets/Scripts/Game/Launcher/LauncherGame.cs) 内的调用一致，不另写流程，避免测试与正式流程分叉。
- **InitTestData 会被清掉**：`LauncherTest.Launch()` 仍会执行 `InitTestData()` 预填测试数据，但 `EnterMainForBaseScene()` 内部 `GameDataHandler.ClearUserData()` 会清除它——这正是真实开始流程(从存档/新游戏进入)应有的行为。若某模式需保留测试数据，应改走 `EnterGameForBaseScene` 而非此模式。
- **无参数**：该模式无任何 Inspector 配置项，故 `GameTestEditorPartial` 仅新增折叠状态字段 `showNormalGameTest`，无需 EditorPrefs 持久化参数。

## 保存数据到 Excel

测试工具支持将调整后的数据直接写回 Excel 配置表（仅限 Editor 环境）。

```csharp
#if UNITY_EDITOR
List<ExcelChangeData> listData = new List<ExcelChangeData>
{
    new ExcelChangeData(id, "field_name", "value"),
    new ExcelChangeData(id, "field_name2", "value2"),
};
ExcelUtil.SetExcelData("Assets/Data/Excel/excel_xxx[xxx].xlsx", "SheetName", listData);
#endif
```

---

## 测试控制台使用

### 在游戏场景中查看日志

`UITestConsole` 会自动捕获所有 `Debug.Log` / `LogUtil.Log` 输出，按 `` ` `` 键（BackQuote）切换显示。

### 关键配置

| 字段 | 默认值 | 说明 |
|------|--------|------|
| `toggleKey` | `KeyCode.BackQuote` | 切换显示快捷键 |
| `shakeToOpen` | `true` | 是否支持摇一摇打开 |
| `shakeAcceleration` | `3f` | 摇一摇触发加速度阈值 |
| `restrictLogCount` | `false` | 是否限制日志数量 |
| `maxLogs` | `1000` | 最大日志数量 |

---

## 文件位置速查

| 功能 | 文件路径 |
|------|----------|
| 测试启动器 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（含 `ClearTestGUIs()` 纯GUI测试面板统一清理收口，所有 `StartFor*` 入口首行调用） |
| 测试编辑器 | `Assets/Editor/GameTestEditor.cs` + `GameTestEditorPartial.cs` |
| 场景编辑测试（战斗测试子模式 SceneEdit） | `Assets/Editor/GameTestEditorSceneEdit.cs`（GameTestEditor 的 partial：会话区 UI + 快照拍摄(HideAndDontSave 整场景克隆) + 改动检测(同名第N个逐层匹配) + 保存写回场景预制(LoadPrefabContents/InstantiatePrefab/SaveAsPrefabAsset) + 按快照还原；道路 FightSceneRoad 三环均排除；纯编辑器侧不新增 LauncherTest 入口） |
| 测试战斗逻辑 | `Assets/Scripts/Game/Logic/GameFightLogicTest.cs` |
| 测试战斗数据 | `Assets/Scripts/Bean/Game/FightBeanForTest.cs`（fightAttackDataRemark 进攻数据备份；testAbyssalBlessingIds 测试馈赠目标行id列表，由 GameFightLogicTest 在防守核心创建后统一添加；testDemonLordMP 测试魔王蓝量，由 GameFightLogicTest 统一应用并同步提升 MP 上限；dicTestDefenseFixedAttribute 测试防守方固定属性=基础值替换，作用于卡片魔物+魔王核心，MP 被固定时蓝量设置让位） |
| 测试控制台 | `Assets/FrameWork/Scripts/Component/UI/UITestConsole.cs` |
| 测试基础 UI | `Assets/Scripts/Component/UI/Test/UITestBase.cs` + `UITestBaseComponent.cs`（F12 预制体版 GM 面板） |
| GM GUI 面板 | `Assets/Scripts/Component/UI/Test/TestGameMasterGUI.cs`（F11 纯代码 IMGUI 版 GM 面板：`Toggle()` 开关；资源/道具/装备/生物/解锁/Mod 道具六分区+状态栏；道具区双模式=按ID添加(空=全部)/按类型选择(类型下拉按 item_type 分组→道具下拉→数量空=1上限999，装备每稀有度各N件/非装备N件堆叠)；装备区=职业(抽卡生物)→该职业可装备类型→稀有度(N~L)→数量，候选池按通关奖励规则(职业可装备+装备类型+reward_rarity 白名单)随机，`EquipUtil.CreateEquipItemForReward` 生成；打开时 `EnableAllControl(false)` 销毁时 `SetBaseControl()`；Mod 道具按 `id/10^14==modId` 号段过滤 ItemsInfoCfg；已注册进 `LauncherTest.ClearTestGUIs()`） |
| 卡片编辑器测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForCreatureCardEditor`） |
| 卡片编辑器测试面板 | `Assets/Scripts/Component/UI/Test/TestCreatureCardGUI.cs`（纯代码 IMGUI + 实例化真实卡片预制体 UIViewCreatureCardItem/UIViewCreatureCardDetails；稀有度/等级/生物/NPC 下拉+手动ID；场景Spine展示：世界空间并排标准模型(固定2001骷髅战士)+目标模型(缩放=size_spine×体型倍率,主相机侧视取景到屏幕底部,10x10地平面基准,面板带显隐开关与大小数值行; spine=根节点摆放+Renderer子节点承载缩放/位置, 与 SetCreatureData 的世界位置恒管理兼容)；图标/模型尺寸校准：小卡/大卡图标缩放与锚点位置+场景模型 size_spine(FloatEditState 滑条+文本双向同步)，保存写回 excel_creature_model 的 ui_data_s/ui_data_b/size_spine + ExcelToJsonItem + 反射清 Cfg 缓存（原 UITestCard「显示卡片」已删除并入）；自定义板色(渐变)/等级色：RGB滑条+RGB数值输入(0~255)+Hex输入+16色调色盘(ColorEditState 双向同步)；保存写回 excel_rarity_info/excel_level_info + ExcelToJsonItem + 反射清 Cfg 缓存） |
| Mod幻化药测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForTransformPotionTest`） + `Assets/Editor/GameTestEditor.cs`（`DrawTransformPotionTest`/`EnsureTransformPotionOptions` 下拉候选仅 Play 模式构建, 选择索引 EditorPrefs 持久化） |
| Mod幻化药测试面板 | `Assets/Scripts/Component/UI/Test/TestTransformPotionGUI.cs`（纯代码 IMGUI + 真实卡片预制体，**四个页签**：①单个预览=下拉选药(首项无幻化, item_type==TransformPotion(18) 过滤, 道具名[自ID])+**◀▶左右快速切换**(含无幻化项, 两端停住)+基础生物2001设 transformItemId 走真实 SetData 链(**BuildCreature 体型倍率恒钉1**——CreatureBean 构造时按 CreatureInfo.body_size 区间随机 roll 一次并缓存, 真实游戏个体体型差异与 world_data 倍率无关, 面板调参/对比需确定性基准, 2026-10-01起)(小卡=Chess/大卡=Avator高清)+场景并排左基础右幻化(世界空间, 主相机同卡片编辑器机位, 10x10地平面)+other_data 键值解析与 spine 资源 Mod 命中状态(IsModAsset ✓/✗)+三组文本框/滑动条调参；②小卡列表=列x行网格真实卡片(show_data)；③大卡列表=列x行网格真实详情卡**卡面模式**(SetData后隐藏属性/好感/装备/BUFF/MP/备注等详情区块, 只留底板+肖像+名字+稀有度+职业+等级; ui_show_data, 仅基础药无ui_show_res=详情UI回落show形象同样可调, 标签标注(无Avator), 2026-09-30起)；④场景列表=世界spine一排(world_data, **最左固定基础样板**=transformItemId=0 原形象每页常驻作对比基准, `editable=false` 不响应悬停调参、标签灰色无小按钮、不占「每页」数量, 2026-10-01起; **world 段可调性门控**: 无 show_res 的药 world_data 不被真实链[SetCreatureData hasTransform]消费——场景列表强制 `editable=false` 灰显标注「(无世界幻化)」+单个预览场景调参组禁用/悬停排除, 防"调参假象生效、保存后弹回", 2026-10-01起; **标签追加当前生效 world_data 值**(覆盖层优先的实际值 ×scale (x,y), 同骨架同参数必等大, 值不同即未保存覆盖差异, 2026-10-01起)+**调试读数行**(按钮行下方, 短格式: 实×实际Renderer缩放+皮肤名, 防相邻项重叠)+**「📋输出场景诊断到控制台」按钮**(逐项 dump 数据值/sceneBaseScale/期望与实际缩放/骨架资产名与实例ID与导入scale/皮肤/骨骼Scale/当前动画与轨道时间/坐标, 定位"数据同渲染异", 2026-10-01起))；列表分页◀▶+跳页+**Mod筛选**(全部/游戏本地/各已加载Mod)+**横竖个数与间距步进可调**(布局行, 持久化到项目内 `ProjectSettings/TestTransformPotionLayout.json` 随git全队共享), 网格整体右移避开左侧面板, 项下名字标签带●=未保存+**[还原]单段恢复配置/[0,0]位置归零/[复制][粘贴]参数快速套用(静态剪贴板, 带数据段标签 clipKind, 跨段粘贴拒绝并提示——show/ui_show=绝对UI缩放与坐标、world=相对倍率与世界坐标, 单位不同串段必错, 2026-10-01起)小按钮**+**[详情]按钮**(仅小卡/大卡列表项, 按钮行下方第二排居中, 与可否编辑无关)=按真实链 BuildCreature(transformItemId=该项药) 构建生物并打开游戏生物展示弹窗 `UIDialogCreatureShow` 查看幻化形象与骨架全部动画(点动画名即播放; **小卡列表=显示小卡本身的 Chess 基础形象(show 骨架)**——`DialogCreatureShowBean.isShowChessSpine=true` 时弹窗走 `GameUIUtil.SetCreatureUIForSimple` 而非默认的 `SetCreatureUIForDetails`, 2026-10-09起; 大卡列表=ui_show 高清形象, 无Avator自动回落show形象), 打开期间进入详情模式=隐藏覆盖层Canvas+OnGUI 整体跳过(覆盖层 sortingOrder=5000 且 IMGUI 恒渲染在最上层, 不隐藏会遮挡弹窗), 弹窗销毁回调(`DialogBean.actionDestoryAfter`)自动恢复, 面板销毁时顺带关闭残留弹窗; 大卡列表项的 `ui_IconBtn` 图标点击(原本也会开弹窗但不走详情模式会被遮挡)已禁用统一走[详情]按钮, 2026-10-09起, 场景列表页签另有「⇪粘贴剪贴板到全部场景项(当前筛选)」按钮=一键把剪贴板 world_data 套用到 Mod筛选后全部场景项(同MOD骨架大小相近免逐项粘贴; 无 show_res 项跳过防假脏数据; 只写覆盖层, 仍走「保存全部修改」统一写回, 2026-10-08起), 拖拽带4px阈值防误触。**悬停交互**(仅编辑器)：移到目标卡片/模型上滚轮等比改缩放(×1.05/格)+左键拖拽改位置(卡片按Canvas单位取整/场景按相机视场换算世界单位2位小数), 经 `TransformPotionUITestOverride` 覆盖层(被 `CreatureBeanPartial.GetTransformUIShowData/GetTransformShowData/GetTransformWorldData` 优先消费)实时生效, 键缺失时卡片段首次调整基线取卡片图标当前显示值防跳变(如仅基础药无 ui_show_data 键, 2026-09-30起), 拖拽期间只直改显示不打断动画；场景 spine=根节点摆放+Renderer子节点承载缩放/偏移(与游戏内实体一致, 配合 `CreatureHandler.SetCreatureData` 的 world_data 注入与位置恒管理)。底栏「保存全部修改(N)」批量写回=**按 modId 分组路由**（2026-09-24 起，modId→modName 经 `ModManager.GetModJsonTextFileInfos`）：EPPlus直写该Mod道具Excel(唯一真实源,一次写盘;路径约定 `GetModItemsExcelRelPath`——AeonsEchoSpine=历史文件名 `excel_mod_items_info[Mod道具信息].xlsx`,后续Mod=`excel_mod_items_info_{modName小写}[Mod道具信息-{modName}].xlsx`;会话每文件首写前自动备份到 MOD项目/ExcelBackup,滚动复用.bak.1~3只留最近3份)+直补MOD项目与主项目部署副本两处 `Mods/{modName}/JsonText/ItemsInfo.txt`+当前会话内存(只换 ui_show_data/show_data/world_data 三键——保存循环 `ParseTransformOtherData` 读出 `TransformOtherData` 结构体→直接改写三尺寸字段→`BuildOtherData` 整体拼回, ui_show_skin/idle_anim 等其余键天然保留、show_res 空时省略; 内置幻化药跳过计数, Mod项目根读EditorPrefs的ModBuildEditorWindow.ModProjectPath)；**保存加固**(2026-09-30)：Excel 写盘用项目标准的 `new ExcelPackage(FileInfo)` 模式——**严禁 `new FileStream + new ExcelPackage(fs)` 写模式**（本项目 EPPlus 版本下 Save() 无异常但文件完全未落盘, 已两次实证, 是"显示保存成功却被 export 覆盖"事故的根因; ExcelUtil.GetExcelPackage 的流模式仅用于 FileAccess.Read 读取）+ **写后回读校验**（比对每行 other_data, 不符即弹窗报错且保留覆盖层可重试）+ 写盘失败(如Excel/WPS 正打开该 xlsx)弹 `EditorUtility.DisplayDialog` 强提示防红字小字被忽略 + 「已保存0个」按红字错误处理防"绿勾0个"被误读为成功 + 未写盘成功的 Mod 组不同步内存且不清覆盖层(保留未保存修改供修复后重试)——保存后确认绿色「✓ 已保存N个(Excel✓+JsonText×2/2+当前会话✓)」且无弹窗才算真正落盘) |
| NPC 创建编辑（编辑器版，非运行态） | `Assets/Editor/NpcCreateEditorWindow.cs` + 5 个 partial（菜单 `游戏/NPC创建编辑`）：非运行态 NPC 创建/修改/删除工具（皮肤/调色/装备/随机池/属性 + Spine 双模型预览；Play 模式的 UITestNpcCreate/TestNpcCreateGUI 已删除并入本工具），另支持全字段编辑、新建（建议id+模板复制+中文名写语言表）与删除登记；编辑副本+JSON快照判脏，保存走 EPPlus 双表写回+ExcelToJsonItem 重导+清Cfg缓存；编辑器安全约束（禁止 new CreatureBean(npcInfo)、禁止 *_language、EditorUtility 弹窗）详见 editor-extension-system SKILL 的 NpcCreateEditorWindow 章节 |
| 研究 UI 测试 | `Assets/Scripts/Component/UI/Game/BaseResearch/UIBaseResearchTest.cs` |
| 终焉议会测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForDoomCouncil(billId, saveSlot = 0)` 正常随机议员；`StartForDoomCouncilAllFixed(billId, saveSlot = 0)` 直接载入所有固定议员；共用 `PrepareDoomCouncilTestData` 校验议案、按需读档并开启 `isTestSimulation`） |
| 终焉议会测试 UI | `Assets/Editor/GameTestEditor.cs`（`DrawDoomCouncilTest`/`EnsureDoomCouncilBillOptions`：议案下拉 `[id] 名称 - 内容` + 存档槽位 0~3 + 刷新列表/配置表 + 两个开始按钮） + `GameTestEditorPartial.cs`（`doomCouncilBillSelectIndex`/`doomCouncilTestSaveSlot` 持久化） |
| 献祭升级测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForCreatureSacrificeTest`） |
| 献祭升级测试 UI | `Assets/Editor/GameTestEditor.cs`（`DrawCreatureSacrificeTest`/`LoadSacrificeTestCreatures`） |
| 献祭测试数据字段 | `Assets/Scripts/Bean/Game/CreatureSacrificeBean.cs`（`useManualSuccessRate`/`manualSuccessRate`；`isTestMode` 已删，改读全局标记） |
| 测试模拟不落盘总开关 | `Assets/Scripts/Component/Manager/GameDataManager.cs`（`isTestSimulation` + `SaveUserData` 拦截） |
| 测试模拟标记复位点 | `Assets/Scripts/Component/Handler/WorldHandler.cs`（`EnterMainForBaseScene` 内 `isTestSimulation=false`） |
| 魔物进阶测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForCreatureVatTest`） |
| 魔物进阶测试 UI | `Assets/Editor/GameTestEditor.cs`（`DrawCreatureVatTest`） |
| 魔汁机测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForCreatureJuicerTest`） |
| 魔汁机测试 UI | `Assets/Editor/GameTestEditor.cs`（`DrawCreatureJuicerTest`） |
| 挑战100勇士测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForChallengeHundredTest(rowId, saveSlot = 0)`：校验 `FightTypeChallengeHundredInfoCfg` 配置行→saveSlot>0 读档 SetUserData→`isTestSimulation=true`→手搓 `GameWorldInfoRandomBean`(worldId=1/gameFightType=ChallengeHundred/`SetRandomDataForChallengeHundred(行, 行难度首档)` 逐难度预生成并默认进入该档)→`new FightBeanForChallengeHundred`(从当前 UserData 取魔王+出战阵容)→`EnterGameForFightScene`） |
| 挑战100勇士测试 UI | `Assets/Editor/GameTestEditor.cs`（FightSceneTest 子模式 `FightTestModeEnum.ChallengeHundred`：`DrawFightSceneTestChallengeHundred`/`EnsureChallengeHundredRowOptions` 配置行下拉+存档槽位 0~3） + `GameTestEditorPartial.cs`（challengeHundredTestRowSelectIndex/challengeHundredTestSaveSlot 持久化） |
| 无尽模式测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForInfiniteTest(worldId, difficultyLevel, saveSlot = 0)`：硬校验同难度征服行 `FightTypeConquerInfoCfg`+软校验无尽行 `FightTypeInfiniteInfoCfg`→saveSlot>0 读档 SetUserData→`isTestSimulation=true`→手搓 `GameWorldInfoRandomBean`(worldId/gameFightType=Infinite/difficultyLevel/roadNum/roadLength 复用同难度征服行区间,不经解锁判定)→`new FightBeanForInfinite`(从当前 UserData 取魔王+出战阵容，优先加载无尽行配置的场地)→`EnterGameForFightScene`） |
| 无尽模式测试 UI | `Assets/Editor/GameTestEditor.cs`（FightSceneTest 子模式 `FightTestModeEnum.Infinite`：`DrawFightSceneTestInfinite`/`EnsureInfiniteRowOptions` 配置行(世界+难度)下拉(世界名直读 Language_GameWorldInfo_cn.txt)+存档槽位 0~3） + `GameTestEditorPartial.cs`（infiniteTestRowSelectIndex/infiniteTestSaveSlot 持久化；infiniteRowOptions/infiniteRowWorldIds/infiniteRowLevels 缓存） |
| 正常游戏启动入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForNormalGame`） |
| 正常游戏启动 UI | `Assets/Editor/GameTestEditor.cs`（`DrawNormalGameTest`） |
| 粒子特效测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForEffectTest`） |
| 粒子特效测试 UI | `Assets/Editor/GameTestEditor.cs`（`DrawEffectTest`） |
| 粒子特效测试面板 | `Assets/Scripts/Component/UI/Test/TestEffectGUI.cs`（纯代码 IMGUI，无预制；手动ID输入+下拉 `EffectInfoCfg.GetAllArrayData` 懒加载 + 按 id 分发到正式游戏对应执行方法播放 + 播放次数经 Update 每帧1次分帧播放 + 方向选择(随机/左/右 Toolbar，按生产 attackDirection 语义传递)） |
| 对话系统测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForConversationTest`） |
| 对话系统测试 UI | `Assets/Editor/GameTestEditor.cs`（`DrawConversationTest`/`EnsureConversationTestNpcOptions`；通用 helper `LoadLanguageForCn`/`ClearCfgBaseStaticCache`） |
| 故事演出测试入口 | `Assets/Scripts/Game/Launcher/LauncherTest.cs`（`StartForStoryTest`/`RegisterStoryTestPlayCallback`/`BuildStoryTestFightData`） |
| 故事演出测试 UI | `Assets/Editor/GameTestEditor.cs`（`DrawStoryTest`/`EnsureStoryTestOptions`/`RefreshStoryClearStatus`/`BuildStoryRemoveOptions`/`ClearStoryDataForSlot`/`RemoveStoryDataForSlot`） + `GameTestEditorPartial.cs`（storyTestId 字符串持久化/storyTestSelectIndex/storyTestSaveSlot/storyTestClearSlot/storyTestOptions/storyTestIds/storyTestClearStatus/storyTestRemoveOptions/storyTestRemoveIds/storyTestRemoveSelectIndex(不持久化)/showStoryTest） |
| 测试场景 | `Assets/Scenes/TestScene.unity` |

---

## 注意事项

1. **Editor 依赖**: `GameTestEditor` 和 Excel 保存功能仅在 `UNITY_EDITOR` 下可用，打包后不会生效。
2. **运行时检查**　测试按钮统一经 `StartTest` 处理编辑模式和 Play 模式，避免在按钮上加 `&& Application.isPlaying` 导致编辑模式点击无响应。
3. **参数持久化**: 测试参数通过 `EditorPrefs` 保存，跨项目不会共享，重装 Unity 会丢失。
4. **战斗循环**: `GameFightLogicTest` 在结算后会自动重置进攻数据并重新开始，注意避免无限循环导致内存泄漏。
5. **日志性能**: 大量日志会影响性能，生产环境应禁用 `UITestConsole` 或设置 `restrictLogCount = true`。
