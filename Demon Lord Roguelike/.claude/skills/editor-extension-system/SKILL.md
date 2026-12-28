---
name: editor-extension-system
description: Demon Lord Roguelike 游戏的编辑器扩展系统开发指南。使用此SKILL当需要创建或修改Unity编辑器工具、代码生成器、配置表导出工具、Inspector扩展等，包括ExcelEditorWindow、MVCEditorWindow、BaseUICreateWindow、GameTestEditor、SpineWindow、Inspector扩展、Hierarchy扩展、节点编辑器等。
watched_files:
  - Assets/FrameWork/Editor/
  - Assets/Editor/
  - Assets/FrameWork/Editor/Base/Window/
  - Assets/FrameWork/Editor/ScriptsTemplates/
  - Assets/Editor/GameTestEditor.cs
  - Assets/Editor/GameTestEditorPartial.cs
---

# 编辑器扩展系统开发指南

## 核心概念

项目提供丰富的编辑器扩展工具，覆盖代码生成、配置管理、资源管理、美术工具、测试工具等。

### 编辑器工具体系

```
EditorWindow (Unity)
├── ExcelEditorWindow              # Excel 配置导出
├── BuffEditorWindow               # BUFF 三栏快速配置、文案/数值预览与保存核验
├── MVCEditorWindow                # MVC 代码生成
├── UIEditorWindow                 # UI 代码生成
├── BaseUICreateWindow             # UI 脚本创建向导
├── AddressableWindow              # Addressable 管理
├── SpineWindow(+SpineWindowPreview partial)  # Spine 工具（皮肤提取 + 动画预览页签，预览可绕过官方版本兼容检查并自由搭配皮肤）
├── NodeBaseEditorWindow           # 节点编辑器
├── SearchEditorWindow             # 资源引用查找器（多目标GUID文本匹配：右键 Assets/查找引用 支持多选自动开查，结果按目标→类型两级分组，目标区支持多资源拖拽）
├── AnimSearchWindow               # 动画搜索
├── ImageResWindow                 # 图片资源窗口
├── CubemapGeneratorWindow         # Cubemap 生成器
├── FBXEditorWindow                # FBX 编辑器
├── SkinMeshEditorWindow           # 皮肤网格编辑器
├── ProjectAssetCollectorWindow    # 项目资源收集器
├── PixelArtPreviewWindow          # 像素图预览工具（多文件夹拖拽→Grid预览→点击Ping定位；虚拟滚动+AssetPreview异步缩略图）
├── PrefabPhotoEditorWindow        # 预制照片生成（实时预览/指定像素PNG/相机灯光/透明纯色渐变背景/项目共享配置）
├── PixelImageEditorWindow         # 像素图编辑器（手动采样、智能检测、Sprite Fusion 网格校正、限色和透明 PNG 导出）
├── StyleBaseWindow                # 样式基础窗口
├── GameTestEditor                 # 游戏测试编辑器 (Inspector扩展)
├── GameBuildEditorWindow          # 打包游戏工具 (打包前资源生成(复用 ExcelEditorWindow/GameResourceEditor) + BuildPlayer)
├── SteamPipeWindow                # 游戏/SteamPipe：本机账号、Depot 配置、预览、上传和历史
├── ModBuildEditorWindow           # Mod构建工具 (批量模式构建MOD项目 + 导出JsonText + 移动到本项目Mods)
├── GameResourceEditor(+Spine/Atlas/Common partial)  # 游戏资源处理 (Spine/图集/通用 三板块页签)
├── SkinRandomEditorWindow         # 皮肤/装备/套装随机池配置 (CreatureRandomInfo 三模式: 皮肤池编辑skin_random_data/装备池·套装池编辑equip_random_data, 双列表点选增删, 写回Excel+同步JSON)
├── CreatureModelInfoEditorWindow(+Preview partial)  # 物种身体部件编辑 (物种/部位联动筛选 + 部件图标与全参数虚拟表格 + 行尾color_state编辑 + 右侧同物种部件组合/逐部件调色/亮度滑条Spine动画预览, Excel写回+JSON校验)
├── ItemRarityConfigEditorWindow   # 道具稀有度配置 (ItemsInfo.reward_rarity: 逐件/套装统一两模式, 六档白名单+混合态, Excel写回+定向同步JSON)
├── CreatureCardPreviewWindow      # 卡牌预览（正式大小卡预制、NPC 外观、稀有度、等级、BUFF 与扫光，编辑模式只读）
├── ItemPreviewEditorWindow        # 道具预览 (类型/物种/武器子类型筛选 + 七槽搭配 + 具体 CreatureInfo Spine 全动画预览, 非Play只读)
├── EquipSuitEditorWindow          # 装备套装配置 (EquipSuitInfo 套装表: 物种下拉+7槽位点选填入+新建/删除套装, 单EPPlus会话写回+同步JSON)
├── FightSceneEditorWindow         # 战斗场景配置 (excel_fight_scene: 预制/道路色/天空盒/雾/环境光/细节预制直观编辑, 保存写回Excel+再生JSON, Play时实时应用到当前战斗场景)
├── FightModeEditorWindow(+TabConquer/TabChallengeHundred/TabInfinite)  # 战斗模式编辑工具 (征服模式/挑战100勇士/无尽模式三页签: 征服页签=前后难度对比列/ID列表名字下拉/场景配置整组复制粘贴及 BOSS 场景列表单独复制粘贴（均可跨难度）/敌人种类数量字符串字段(enemy_type_num/enemy_boss_type_num)/新增删除行; 无尽页签=编辑 excel_fight_type_infinite_info, 行下拉显示世界中文名(直读 GameWorldInfo.txt+Language_GameWorldInfo_cn.txt,不走TextHandler)+字段编辑（含指向 FightScene 的战斗场地 ID，0 时沿用冻结的 BOSS 场地）+新增/删除行+保存+导出Json, 复用挑战100勇士页签的 EPPlus 按id整行覆写模式; 均写回Excel+重导JSON)
├── StoryEditorWindow              # 故事演出编辑 (StoryInfo/StoryDetailsInfo/StoryTalkInfo 三表+excel_language 对应 sheet: 三栏布局故事列表/字段/步骤编排+对话内联编辑, 4个xlsx各单EPPlus会话写回+重导JSON)
├── DoomCouncilEditorWindow(+TabBill/TabRatings)  # 终焉议会编辑 (excel_doom_council_info 议案/excel_doom_council_ratings_info 议员评级 两页签: 左列表右编辑, 泛型基类 DoomCouncilEditorTabBase<T> 封装EPPlus读表/变更对比淡黄高亮/SetExcelData写回+ExcelToJsonItem重导JSON; 议案页签=解锁ID下拉(直读UnlockInfo.txt)/效果实体类9选1下拉/class_entity_data按实体显示参数提示/文本ID中文预览(直读Language_*_cn.txt))
├── NpcCreateEditorWindow          # NPC创建编辑 (excel_npc_info 业务配置 + 语言表中文名: 三栏布局 列表/字段+外观/Spine双模型预览, 非运行态版 NPC创建GUI)
└── PixelDaEditorWindow            # PixelDa 像素美术生成 (AI 文生图/图编辑/图生视频/抽帧/音乐)
```

---

## Excel 配置导出 (ExcelEditorWindow)

**文件**: `Assets/FrameWork/Editor/Base/Window/ExcelEditorWindow.cs`

### 功能

- Excel 配置表 → JSON 文件导出
- 多语言文本导出
- 支持增量导出

### 窗口布局（列表区左右分栏）

- **左侧分类树**（`DrawCategoryTree`）：全量 `.xlsx` 按表名前缀分组的可折叠列表——分组键=去 `excel_` 前缀与 `[...]` 后缀后第一段下划线前的单词（`GetCategoryKey`，如 `excel_creature_info` → `creature`），类别按字母序、组内按文件名排序；折叠状态存 `dicCategoryFoldout`，跨刷新保留；宽度按折叠头+全部文件显示名（无论折叠状态）**字符单位估算**（`MeasureTextUnits`：CJK/全角=2 单位、其余=1，`RecalcCategoryTreeWidth` = maxUnits×7+46 clamp 在 `CategoryTreeMinWidth=180` ~ `CategoryTreeMaxWidth=420`；刷新置脏标记触发重算，`float.IsNaN || <=1` 兜底重建后字段丢初始值与非法值，且 BeginVertical Width+MinWidth+MaxWidth 三重锁定、内层 ScrollView 不传宽度 option 靠 ExpandWidth 填满）。**宽度可拖拽微调**：分类树与右侧列表之间有 6px 可拖拽分隔条（`DrawCategorySplitter`，MouseDown/Drag/Up + `e.delta.x` 增量调宽 + `AddCursorRect(SplitResizeLeftRight)`，clamp 同上；点刷新后重新按内容自适应）。⚠️ **不要用 `GUIStyle.CalcSize` 算宽度**：裸 `new GUIStyle()`（font=null）上它会返回 **NaN**，而 `Mathf.Max/Clamp` 遇 NaN 直接传播 NaN（NaN 比较恒 false），最终 `GUILayout.Width(NaN)` 被 GUILayout **静默忽略**、布局退回自然宽度（症状：面板宽度=最长折叠头宽度，折叠时很窄、展开后被内容撑宽，极具迷惑性）。视觉：面板 `categoryPanelStyle` 主题适配纯色背景、折叠头 `categoryHeaderStyle` 加粗主题色、文件项 `categoryItemStyle` 无边框 label 风格（类 Project 侧栏，hover 淡色高亮）、选中项 `categoryItemSelectedStyle` 蓝底白字。
- **右侧查询列表**：保持原逻辑（搜索框按文件名/工作表名过滤 + 最近 10 条/全部切换 + 修改时间倒序）。
- **点击联动**：点左侧某个 Excel → `selectedExcelPath` 记录完整路径，右侧列表直接只展示该文件（选中优先于搜索/显示模式）；再点已选中项或顶部「✖ 取消选择」按钮恢复查询列表。选中文件被删除/重命名时刷新自动清除选中态。
- 样式注意（两条血泪教训）：
  1. `GUI.skin`/`GUIStyle` 只能在 `OnGUI` 内访问，`InitializeStyles` 由 `OnGUI` 首帧懒加载（**禁止在 `OnEnable` 调用**，会抛 `ArgumentException: You can only call GUI functions from inside OnGUI`）。
  2. **EditorWindow 重建/domain reload 后私有实例字段状态不可信**（不走构造函数，字段丢初始值恢复类型默认值——bool 守卫可能失真、float 宽度可能变 0、新增样式字段必为 null）：样式初始化守卫统一用**字段判空**（`NeedsStyleInit()` 逐个查 null），不用 bool 标记；依赖初始值的字段（如自适应宽度）绘制时加 `<=1` 兜底自愈，否则会出现 `GUILayout.Button(text, null)` 抛 NRE + `Invalid GUILayout state`、或布局塌缩。

### 打开方式

```
菜单: 框架/工具弹窗/处理 Excel
主工具栏(Unity 6000.3+): 左侧「Excel处理」下拉（MainToolbarDropdown，元素ID「自定义标题/处理 Excel 快捷操作」不可改，改 ID 会被当新元素默认隐藏）
```

**工具栏下拉菜单**（快捷操作不开窗口直接执行，走 `DefaultExcelFolderPath` 等静态默认路径）：

- 打开 Excel 处理窗口
- 导出所有 Json → `QuickExcelToJson()` → `ExcelToJsonAll(excelFolder, jsonFolder)` 静态实现
- 生成所有 Entity → `QuickCreateEntities()` → `CreateEntitiesAll(excelFolder, entityDir, entityDirFramework)` 静态实现（`CreateEntitiesItem`/`CreateEntityPartial`/`CreateEntity` 均有带输出目录参数的静态重载，窗口实例方法只是转发）

### 使用流程

```
1. 编辑 Assets/Data/Excel/*.xlsx
2. 打开 ExcelEditorWindow
3. 选择需要导出的 Sheet
4. 点击导出，生成 JSON 到 Resources/JsonText/
```

### Mod 引用列标记约定（[language]/[mode_id] → 自动生成 CombineModId 拼接）

`CreateEntity` 生成 `*Bean.cs` 时，凡列头带 **`[language]`/`[language_1]`/`[language_2]`（多语言 textId 指向）或 `[mode_id]`（Mod 配置行 id 指向）** 标记的字段（剥离标记后的字段名，long/int 类型），会在 Bean 末尾自动生成 `CombineModReferenceIds(int modId)` 重写：该行来自 Mod JsonText 时（`BaseCfg.GetInitDataForMods` 先拼 `id` 再调本钩子），这些字段按同一 modId 拼接（`if (field > 0) field = XxxCfg.CombineModId(modId, field);`，0=无引用约定不拼接），指向 Mod 自带配置/语言表的同自ID 行。

- **新增需要拼接的引用列 = Excel 列头加标记 + 重新生成该表 Entity**，零代码；不要在 *BeanPartial.cs 手写该重写（特殊手写 Bean 无 Excel 表时除外）。
- int 列拼接结果会溢出 long 量级（`modId*10^14+自ID`），生成时 LogWarning 提示改 long。
- 导出 JSON 侧（`ExcelUtil.ExcelToJsonItemForBase`）同样剥离这四种标记，JSON 键始终是干净字段名。
- 典型实例：ItemsInfo 的 `name[language]` 列 → Mod 道具名指向 Mod 自带 `Language_ItemsInfo_{lang}.txt` 同自ID 行（详见 mod-system / aeonsecho-spine-mod Skill）。

### `valid` 有效性列约定（生成器内置过滤）
`CreateEntity` 生成 `*Bean.cs` 时会检测工作表是否存在列名为 **`valid`** 的字段（`cellName.Equals("valid")` → `hasValid`）。**只有含该列的表**才会在生成的 `Cfg` 里附带过滤逻辑，其它表生成结果完全不变（按需启用、对存量表零影响）。

约定语义：`valid` 为 `int`，**0=无效（不进入运行时列表），1=有效**。`hasValid` 为真时生成器会：

- `GetAllArrayData()`：`GetInitData` 后追加 `arrayData = System.Array.FindAll(arrayData, itemData => itemData.valid != 0);`，过滤后再缓存。
- `GetItemData(key)`：改走 `InitData(GetAllArrayData())`（而非直接 `GetInitData`），使字典/单点查询都复用同一份已过滤数据 —— 即无效行 `GetItemData(无效id)` 也返回 `null`，运行时彻底不存在。

注意点：

- **默认值坑**：JSON 反序列化 `int` 缺省为 `0`=无效。给某表新增 `valid` 列后，必须把现有每行填 `1` 并重新导出 JSON，否则该表全部数据消失。
- **链式 parent_id**：若某表用 `parent_id` 串等级链（如深渊馈赠），把链中间某级标 0 会令该级 `GetItemData` 返回 null、链从此断开 —— 通常标无效即意图弃用该族，符合预期。
- 首个启用该约定的表：`AbyssalBlessingInfo`（深渊馈赠，valid==0 不进入征服关卡间候选池）。

---

## MVC 代码生成 (MVCEditorWindow)

**文件**: `Assets/FrameWork/Editor/Base/Window/MVCEditorWindow.cs`

### 功能

- 根据配置表自动生成 Bean + Service 代码
- 支持字段类型映射
- 自动生成多语言 Property

### 使用流程

```
1. 配置 Excel 表结构（定义字段名和类型）
2. 打开 MVCEditorWindow
3. 选择目标 Excel
4. 配置命名空间和类名
5. 点击生成 → 生成 Bean 类、Service 类
```

### 生成的代码示例

```csharp
// 自动生成的 Bean
[Serializable]
public partial class MyFeatureInfoBean : BaseBean
{
    public long name;           // 名称文本ID
    public long value;          // 数值
    public string class_name;   // 类名

    [JsonIgnore]
    public string name_language
    {
        get { return TextHandler.Instance.GetTextById("MyFeatureInfo", name); }
    }
}

// 自动生成的 Cfg
public partial class MyFeatureInfoCfg : BaseCfg<long, MyFeatureInfoBean>
{
    public static string fileName = "MyFeatureInfo";
    protected static Dictionary<long, MyFeatureInfoBean> dicData = null;

    public static MyFeatureInfoBean GetItemData(long key)
    {
        if (dicData == null)
        {
            MyFeatureInfoBean[] arrayData = GetInitData(fileName);
            InitData(arrayData);
        }
        return GetItemData(key, dicData);
    }

    public static void InitData(MyFeatureInfoBean[] arrayData)
    {
        dicData = new Dictionary<long, MyFeatureInfoBean>();
        for (int i = 0; i < arrayData.Length; i++)
        {
            var itemData = arrayData[i];
            dicData.Add(itemData.id, itemData);
        }
    }
}
```

---

## UI 脚本创建工具 (BaseUICreateWindow)

**文件**: `Assets/FrameWork/Editor/Base/Window/BaseUICreateWindow.cs`

### 功能

- 根据 Prefab 自动生成 UI 脚本
- 支持多种 UI 类型（UI/Dialog/Popup/Toast/View/Common）
- 自动添加脚本组件到 Prefab

### 打开方式

```
菜单: 框架/工具弹窗/UI脚本创建
Toolbar: UI脚本创建 按钮
```

### 脚本模板

| 模板文件 | 生成类型 |
|---------|---------|
| `UI_BaseUI.txt` | 普通 UI（继承 BaseUIView） |
| `UI_BaseUIView.txt` | View 组件（继承 BaseUIComponent） |
| `UI_BaseUIDialog.txt` | 弹窗（继承 DialogView） |
| `UI_BaseUIPopup.txt` | 气泡（继承 PopupShowView） |
| `UI_BaseUIToast.txt` | 提示（继承 ToastView） |

### 使用流程

```
1. 创建 UI Prefab（GameObject 名 = 类名）
2. 在 Prefab 子物体中命名控件（ui_xxx 前缀）
3. 打开 BaseUICreateWindow
4. 拖入 Prefab，选择脚本类型和模块名
5. 点击生成 → 自动创建脚本 + 添加到 Prefab
```

---

## 游戏测试编辑器 (GameTestEditor)

**文件**: `Assets/Editor/GameTestEditor.cs` + `GameTestEditorPartial.cs` + `GameTestEditorSceneEdit.cs`(场景编辑子模式 partial)

### 功能

- Inspector 中配置测试参数
- 战斗测试的三组 BUFF 共用 `FightBuffPicker`（`PopupWindowContent`）。弹窗按名称、ID、效果或备注搜索，可按类别筛选并在右侧预览。确认回调立即写入原 EditorPrefs 并刷新 Inspector，逐行替换时保留全局攻击附加概率。
- `GameTestEditorPartial.GetFightBuffTextReplacements` 使用配置上限填写策反死者的召唤数量和震撼到场的击退距离 `{Value}`，对应测试中的默认固定值。死亡税 `{ValueRange}` 由 `BuffInfoBean.AddEventValueTextReplacements` 提供。震撼到场的固定前方范围 `{ForwardRange}` 由 `BuffInfoBean.ApplyFixedEffectText` 填入预览。
- 编辑模式点击对应测试按钮会进入 Play，等待所选 `LauncherTest` 执行 Start 后自动启动一次。Play 中点击仍直接执行。普通 Play 无待执行请求时只做初始化。
- 启动按钮调用 `StartTest`，把参数放入 `TestRequest`，由 `RunTest` 分发。`SessionState` 暂存启动器标识和参数，执行前、取消或退出时清除。战斗、献祭、幻化药等入口的处理见[一键启动流程](../test-system/SKILL.md#从-inspector-一键启动)。
- 参数持久化使用 EditorPrefs。战斗测试的场景选择保存到 `GameTestEditor_fightSceneIdV3`，V2 与初版键的转换见[战斗场景测试](../test-system/SKILL.md#战斗场景测试-fightscenetest)。
- 「场景编辑」的「测试场景」下拉框在名称后标明是否已加入正式战斗，依据征服普通关与 BOSS 关、挑战 100 勇士和无尽的场景配置。切换到普通或单体测试时恢复原名称。场景编辑中的「🔄」同时清除场景表和三张模式表缓存。
- 场景编辑会话状态（快照/等待标记/预制路径/检测结果/回调注册标记）使用 `static` 跨 Inspector 实例共享，避免 Hierarchy 选物导致 Inspector 重建后会话显示丢失
- 场景编辑首次快照与保存后快照均在已禁用的隐藏临时父节点下克隆。快照根设为非激活并标记 HideAndDontSave 后脱离父节点，临时父节点由 finally 销毁。克隆全程保持 activeInHierarchy=false，避免备份触发 OnEnable/OnDisable 并覆盖当前场景的全局平面反射。

### Inspector 面板结构

```
LauncherTest (Inspector)
├── Test Scene Type 下拉选择
├── ──── 根据类型显示对应参数 ────
├── NormalGame: 正常游戏启动（走真实开始流程）
├── FightSceneTest: 战斗参数配置（6 个子模式 FightTestModeEnum：Normal 普通/ConquerBoss 征服BOSS关/SingleUnit 单体/ChallengeHundred 挑战100勇士/Infinite 无尽模式/SceneEdit 场景编辑[开始后可在运行中编辑战斗场景,Inspector 会话区提供保存场景编辑(写回场景预制)/还原场景按钮,实现见 GameTestEditorSceneEdit.cs partial]，挑战100勇士/无尽为「配置行下拉+存档槽位 0~3」独立配置区；基础设置区「测试场景」已改 FightSceneCfg 下拉([id]备注名,首项"(手动输入)"占位,+🔄刷新/📂场景表,配置缺失回退手填 ID)，详见 test-system skill）
├── CardTest: 卡片测试参数（两个启动按钮：🎛️ 卡片编辑器 StartForCreatureCardEditor 纯代码GUI实时预览稀有度/等级/颜色 + 图标/模型尺寸校准(原「显示卡片」UITestCard 已删除并入) / 🧪 Mod幻化药测试 StartForTransformPotionTest 下拉选药实时显示展示效果，详见 test-system skill）
├── Base: 基地测试参数
├── RewardSelect: 奖励选择参数
├── DoomCouncil: 终焉议会参数（议案下拉 `[id] 名称 - 内容`[全量配置,直读中文语言表,不按解锁过滤] + 存档槽位 0~3[读档测试模拟不写回] + 刷新列表/配置表；两个启动按钮：开始终焉议会 StartForDoomCouncil / 查看所有固定议员 StartForDoomCouncilAllFixed）
├── ResearchUI: 研究UI参数
├── AbyssalBlessing: 深渊馈赠UI参数
├── CreatureSacrifice: 献祭升级测试参数
├── CreatureVat: 魔物进阶测试参数（选存档 + 解锁VAT数量/加速等级）
├── CreatureJuicer: 魔汁机测试参数（选存档 + 投入魔物上限滑条 5~15）
├── EffectTest: 粒子特效测试（▶️ 开始粒子特效测试按钮，打开纯代码 IMGUI 面板 TestEffectGUI）
├── ConversationTest: 对话系统测试（说话NPC下拉/手动ID + 自由文本 TextArea + ▶️ 开始对话展示）
├── StoryTest: 故事演出测试（故事下拉/手动ID + 存档槽位 + ▶️ 播放故事演出；另有「清除存档故事演出数据」区块：选槽位1~3 → 查询已播数量 → 删整个 UserStory 拆分档；「删除指定故事」子区：查询状态后从已播记录下拉选单个故事 → 仅移除该条记录其余保留）
└── 各类型的启动按钮在编辑模式和 Play 中均可用，未配置内容的通用测试按钮禁用
```

### 添加新测试类型

参见 [test-system skill](../test-system/SKILL.md#添加新的测试类型) 中的详细步骤。

---

## 游戏资源处理 (GameResourceEditor)

**文件**: `Assets/Editor/GameResourceEditor.cs` + `GameResourceEditor.Spine.cs` / `GameResourceEditor.Atlas.cs` / `GameResourceEditor.Common.cs`（按板块拆 partial），**菜单**: `游戏/游戏资源处理`，**主工具栏**: 左侧「游戏资源处理」按钮（`MainToolbarButton` 直接开窗，元素 ID `自定义标题/游戏资源处理` 不可改）

### 功能

- 三板块页签（`GUILayout.Toolbar` 切换）：
  - **Spine**：批量生成道具图标（皮肤名筛选 `Clothes,Pants,Weapon,Shoes,Hat,Mask,NoseRing,Arrow` → `Textures/Items` + 重打 `AtlasForItems`）/ 皮肤图标（筛选 `Eye,Head,Mouth,Body,Hair,Horn,Wing` → `Textures/Skins` + 重打 `AtlasForSkins`）；**两类图标导出 PPU 均固定 16**——`IconPixelsPerUnit`，经 `SpineWindow.ExtractSkinTextures`/`ExtractAndSaveTextures`/`SaveRegionTexture` 的可选参数 `pixelsPerUnit`（默认 100，SpineWindow 自身提取入口仍 100）透传；「修正所有图标 PPU 为 16」按钮（`FixAllIconsPixelsPerUnit` 幂等：遍历 `Textures/Items` + `Textures/Skins` 所有贴图 TextureImporter 改 PPU 为 16 + 重打 `AtlasForItems`/`AtlasForSkins`，PPU 打包时烘进图集所以必须重打，单目录逻辑在私有 `FixIconsPixelsPerUnit`）；指定 SkeletonDataAsset 单独导出（未选中时按钮置灰）。提取实现复用框架层 `SpineWindow.ExtractSkinTextures`（输入固定 `Assets/LoadResources/Spine/Creature`）。**Spine 资源导入**：导入项列表（目标目录=外部美术目录绝对路径如 `../资源/生物/人类` + 导入目录=项目内 `Assets/` 相对路径如 `Assets/LoadResources/Spine/Creature/Human`，浏览选择或拖拽文件夹到目录行（拖文件则取所在目录），改动即写入 EditorPrefs `GameResourceEditor.SpineImportEntries` 持久化（注意：必须先赋值写回 entry 再保存，否则序列化的是旧值；另带「保存配置」手动保存按钮）），以导入目录顶层文件为准回查目标目录、同名 `.atlas.txt`/`.json`/`.png` 覆盖复制（导入目录没有的文件不复制），支持单条导入/全部导入，完成后 `AssetDatabase.Refresh`。
  - **图集**：重打 `Assets/LoadResources/Textures/SpriteAtlas` 下所有 SpriteAtlas（`SpriteAtlasUtility.PackAtlases`）。
  - **通用**：一键生成所有资源（道具图标 → 皮肤图标 → 刷新图集）。
- public static 方法（`SpineAllItemInit`/`SpineAllSkinInit`/`SpineSelectedItemInit`/`SpineSelectedSkinInit`/`RefreshAllAtlases`/`GenerateAllResources`/`ImportSpineResources`/`FixAllIconsPixelsPerUnit`）供 `GameBuildEditorWindow` 打包前流程直接复用。

---

## 打包游戏工具 (GameBuildEditorWindow)

**文件**: `Assets/Editor/GameBuildEditorWindow.cs`，**菜单**: `游戏/打包游戏`

### 功能

- 打包前 4 个可勾选步骤（默认全勾选）：导出所有 Excel 为 Json / 生成所有 Spine 道具图标 / 生成所有 Spine 皮肤图标 / 刷新所有图集 —— 前者复用 `ExcelEditorWindow.QuickExcelToJson`（为此从 private 改为 public static，默认路径全量导出），后三者复用 `GameResourceEditor` 的 public static 方法（`SpineAllItemInit`/`SpineAllSkinInit`/`RefreshAllAtlases`）。
- 打包选项（均经 EditorPrefs 持久化）：开发包(Development)、允许脚本调试(AllowDebugging)、自动连接 Profiler(ConnectWithProfiler)、深度分析(EnableDeepProfilingSupport)、开启 GM 模式(默认关闭)、完成后自动运行(AutoRunPlayer)、完成后打开输出目录(ShowBuiltPlayer)。调试/Profiler/深度分析三个子选项依赖开发包，取消开发包时联动关闭并置灰。
- **GM 模式开关**：「开启 GM 模式」勾选后，正式包中按 F12 也能打开 GM 测试面板（UITestBase）。实现=打包前 `WriteGMModeConfig(选项值)` 把 0/1 写入 `Assets/Resources/GMMode.txt` 并 `AssetDatabase.ImportAsset` 强制同步导入（不走编译宏，避免触发全量重编译），`BuildPlayer` 后 `finally` 中恢复写 0 防残留；运行时 `ProjectConfigInfo.IsGMMode()` 判定（编辑器内恒 true，正式包 `Resources.Load<TextAsset>("GMMode")` 读缓存），判定入口在 `UIBaseMain.OnInputActionForStarted` 的 F12 分支。仓库内 GMMode.txt 固定为 0。
- **Mod 资源复制**（2026-10-05 起）：「打包后复制 Mod 资源到输出目录」总开关（EditorPrefs `GameBuildEditorWindow.CopyMods`，默认关）+ 项目根 `Mods/` 子目录勾选列表（每个 Mod 单独持久化 `GameBuildEditorWindow.CopyMod.{Mod名}`，**新 Mod 默认不勾选**；全选/全不选/刷新列表按钮，滚动区展示）。打包成功后 `CopySelectedModsToBuild` 把勾选的 `Mods/<Mod名>` 从项目根复制到 `<输出目录>/Mods/<Mod名>`（先删后拷保证与项目内一致；目标=运行时 `ModManager.GetModsRootPath` 打包后的解析位置，即与 `GameName_Data` 同级的 Mods）。未勾选的已有目录不动。
- 桌面包默认输出到 git 仓库根上级目录的 `DLR/`，Android 默认输出到同级的 `DLR-Android/`。从 `Application.dataPath` 向上找 `.git`，找不到时退回到项目根的上级目录。两个路径可分别浏览、打开和重置，打包时分别写入 EditorPrefs 的 `GameBuildEditorWindow.BuildPath` 和 `GameBuildEditorWindow.AndroidBuildPath`。
- **Android 横屏 APK**　先点「切换到 Android（APK）」。需要当前 Unity 版本的 Android Build Support、Android SDK & NDK Tools 和 OpenJDK。缺少构建模块时窗口提示安装方法。切换使用 `SwitchActiveBuildTargetAsync`，为 Android 补齐 `URP_COMPATIBILITY_MODE`，等资源导入和脚本编译结束后再点「打包 Android APK（横屏）」。窗口记录本次编辑器会话的原平台，完成后可手动切回。没有平台记录时默认切回 Windows 64 位。
- `BuildAndroidApk` 与桌面共用正式 GameScene、预处理、GM 和开发选项。它临时设置 Addressables 为 `BuildWithPlayer`，由构建处理器为 Android 重建资源，限制为左右横屏，关闭导出 Gradle 项目、AAB、按 CPU 拆包及 OBB，输出单个 `<产品名>.apk`。签名、版本和有效包名沿用 Android Player Settings。包名为空或格式不合规时临时使用 `com.applecoffee.demonlordroguelike`，可在输出区预览。临时设置在 `finally` 中恢复。APK 不复制桌面 Mod，SteamPipe 仍只接受 Windows 目标。
- **Android 输入与依赖**。项目直接依赖 `com.unity.nuget.newtonsoft-json` 3.2.2，避免再次安装 `jillejr.newtonsoft.json-for-unity` 导致重复程序集。Unity 6 在构建时读取当前 Player Settings 的 `activeInputHandler`，`BuildAndroidApk` 临时改为 1（Input System），成功、失败或取消后在 `finally` 恢复原值，再用 `AssetDatabase.SaveAssets` 保存。仅改内存会把构建时写入磁盘的临时输入和横屏设置留在工程中。桌面构建、切换平台与编辑器预览不切换输入后端。升级 Unity 时复查内部 `PlayerSettings.GetSerializedObject`、Android Player 编译宏和构建后设置。
- **恢复临时场景**。构建可能卸载启动时的无路径空场景。恢复前检查原场景仍有效且已加载，按路径重新获取正式场景，只有仍有其他已加载场景时才关闭临时加开的正式场景。
- **Android 反射类型保护**　同文件的 `AndroidGameLinkerProcessor` 只在 Android 目标编译。它通过 `IUnityLinkerProcessor` 在 `Library/GameBuild/Android/link.xml` 生成额外的裁剪规则，使用 `TypeCache` 收集游戏运行时程序集里的 `GameFightLogic`、`BuffBaseEntity`、`BuffBasePreEntity`、`BaseAttackMode`、`DoomCouncilBaseEntity`、`AIBaseIntent` 及其可实例化的派生类，保留按名称反射创建的类型和成员。新增同类实现会自动收录。新增其他通过字符串实例化的基类时同步检查 `roots`。此流程不修改全局裁剪等级或桌面构建。
- 「开始打包」：先 `EnsureURPCompatibilityModeDefine` 确保当前平台带 `URP_COMPATIBILITY_MODE` 编译宏（Unity 6.3 起 URP 兼容模式被打包校验拦截，缺宏直接 BuildFailedException；缺宏时自动补宏并弹窗提示——补宏触发脚本重编译会中断本次打包，重编译完成后需重新点击「开始打包」）→ 自动切换到 `Assets/Scenes/GameScene.unity`（未保存修改弹保存提示、取消则中止；打包完成后自动切回原场景）→ 执行勾选步骤 → **固定只用 GameScene 打包**（不读 Build Settings 场景列表，避免日常挂的 TestScene 混进正式包）→ 按勾选项组装 `BuildOptions` → `BuildPipeline.BuildPlayer` 打到 `activeBuildTarget`（Windows 平台自动追加 `PlayerSettings.productName + ".exe"`），成功后打开产物目录（勾选 ShowBuiltPlayer 时由 Unity 打开，否则手动 `RevealInFinder`）。

---

## SteamPipe 发布窗口

入口为 `游戏/SteamPipe`，框架代码在 `Assets/FrameWork/Editor/SteamPipe/`。游戏项目通过 `GameBuildEditorWindow.RegisterSteamPipeBuild` 注册可选的 `SteamPipeWindow.BuildContent` 回调。独立窗口既能上传经过测试的现有目录，也能调用该回调在全新的 `%LOCALAPPDATA%/UnitySteamPipeBuilds/<项目标识>/<本次构建>/` 构建 Windows 玩家包。发布构建复用项目预处理、GM、开发包与 Mod 选项，所选 Mod 缺少或复制失败即中止上传。

- **账号与工具**　Windows 默认使用框架内置的 SteamCMD。首次执行任务时，运行器在持有安装锁后校验 `Editor/SteamPipe/Tools~/steamcmd.zip` 的 SHA-256，并将启动器解压到 `%LOCALAPPDATA%/UnitySteamPipe/SteamCMD/`。后续启动复用本机安装，Valve 在此更新组件和保存设备授权。也可选择仓库外已有的 `steamcmd.exe`，或点「恢复内置」。首次登录由官方终端接收密码与 Steam Guard。移除账号记录仅修改窗口的本机配置。
- **更新内置启动器**　从 Valve 获取 Windows 原始 ZIP，核对解压后可执行文件的 Valve 数字签名，再更新框架子模块中的 ZIP 和 `SteamPipeBundledTool.ArchiveSha256`。Unity 忽略 `Tools~/`，随框架同步的是压缩包；本机安装目录始终留在工作树外。[Valve 官方下载](https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip)
- **游戏与 Depot**　按项目管理命名配置、App ID、多 Depot、映射、递归、排除规则、安装脚本及文件属性。可以导入含内联或独立 Depot 的 AppBuild VDF。每次运行在本机任务目录生成自己的 VDF。导入时遇到无法表达的规则会报告具体字段。
- **预览和上传**　官方 Preview 在任务的 `SteamOutput/` 生成清单。仅上传会创建 Build；按配置启用 SetLive 时可上线到已有测试分支。默认分支请通过窗口的 Steamworks 版本页入口操作。
- **存储和记录**　工具路径与账号名单保存在 `%LOCALAPPDATA%/UnitySteamPipe/`，每个项目按路径摘要区分配置、任务历史、日志及上传缓存。历史支持浏览清单、复制 Build ID、恢复原配置再试。构建、登录和模拟数据验证时均不得将密码、验证码、SteamCMD 会话文件或用户发布配置写进 Unity 资源和 Git。

## Mod 构建工具 (ModBuildEditorWindow)

**文件**: `Assets/Editor/ModBuildEditorWindow.cs`，**菜单**: `游戏/Mod构建工具`

### 功能

只打开主项目即可完成 MOD 项目的构建与部署（无需人工打开 MOD 项目编辑器）：

- **Mod 选择器（下拉直选，2026-09-27 起）**：自动扫描 MOD 项目合成已知 Mod 列表——`Mods/*` 产物目录（含 catalog.bin 标「已构建」，否则「未构建」）∪ `Assets/Editor/**/*ModBuilder.cs` 构建器脚本（约定命名，**未构建过也可选中构建**）；选中即填入 Mod 名称（只读）与构建方法（约定 `{Mod名}ModBuilder.BuildMod`；手改后**按 Mod 名单独持久化** `ModBuildEditorWindow.BuildMethod.{Mod名}`，改回约定值即恢复推导）。**窗口重开/刷新恢复选中态时同步重载按 Mod 构建方法**（收口在 `SyncSelectionFromModName`，2026-09-30 修复——此前只恢复选中不加载方法，方法字段停留在全局键旧值/默认值，导致「下拉选 A Mod、实际 -executeMethod 建 B Mod」：OtherSpine 修复资源后一键构建实建 AeonsEchoSpine、旧产物被重新部署，表现为"构建了但改动没生效"；选中态下方法字段编辑即时持久化，重载不会丢输入）。末尾项「＋新建 Mod（手动输入）」=手动模式：名称手输、构建方法随名自动推导（手改脱离，写全局旧键）。状态行显示 产物✔/✗·构建器✔/✗·已部署主项目✔/✗；「刷新」重扫，构建完成与部署完成亦自动重扫（新 Mod 构建一次后即入列可直接选中再构建）。
- **操作区按流程分组（2026-09-27 起）**：一键流程（⚡=①成功(exit=0)后自动接②）→ 分步·构建（①）→ 分步·配置（⓪/③，秒级）→ 分步·部署（②）；按钮编号 ⓪①②③ 保持不变。
- **⓪ 仅导出配置（Excel→JsonText，秒级）**：跑主项目 `run-python.ps1` + 生成脚本 `export`（不带 --deploy-main）重建 JsonText 后，**只把 JsonText 目录覆盖拷贝**到本项目 `Mods/<Mod名>/JsonText`——不批量构建、不动 bundle/catalog，改 Excel 数据（道具参数/改名）后的快速同步通道；进程调用统一收口在 `RunPythonGenScript(scriptArgs, actionDesc)`（同步 180s 超时，输出写状态日志，**stdout/stderr 按 UTF-8 解码**——python 侧经 run-python.ps1 输出 UTF-8(PYTHONUTF8=1)，默认 ANSI(GBK) 解码会乱码）。**生成脚本路径按 Mod 名自动推导**（`GetGenScriptPath`：`.claude/scripts/gen_{modName去Spine后缀小写}_spine_mod.py`，2026-09-24 起——AeonsEchoSpine→gen_aeonsecho_spine_mod.py、ArkReSpine→gen_arkre_spine_mod.py、NikkeSpine→gen_nikke_spine_mod.py、BrownDustSpine→gen_browndust_spine_mod.py）。
- **① 构建 Mod 资源**：用批量模式（`-batchmode -projectPath <MOD项目> -executeMethod <构建方法> -quit -logFile <临时日志>`）调起 MOD 项目自己的 Unity 执行静态构建方法（如 `AeonsEchoSpineModBuilder.BuildMod`，产物 bundle+catalog）；异步等待（`EditorApplication.update` 轮询进程，**界面进度条**=按上次同 Mod 耗时渐近估算（约 74%@估计耗时、96% 触顶，成功耗时按 Mod 存 EditorPrefs `...LastBuildSeconds.{Mod名}` 供下次估算）+ 增量读构建日志里程碑跳档（`分组条目同步完成`→8% / `自动导出+部署完成`→97% / `构建完成`→99%（不顶满：构建器打印后批量 Unity 还有退出收尾，真正 100% 由进程退出设置，防显示 100% 却还在构建，2026-09-28 调整），FileShare.ReadWrite 共享读；启动前先删固定路径旧日志、readPos 取当前长度兜底，防新 Unity 启动窗口期误读旧日志的「构建完成：」把只升不降的进度顶满 100%，2026-09-28 修复），可取消），完成后读日志尾部判定成败。MOD 项目被其他 Unity 实例打开时前置拦截（`Temp/UnityLockfile` 以独占打开探测进程占用：被占用才拦截，崩溃/强杀残留的锁文件自动清理后继续——2026-10-01 起，此前仅凭文件存在拦截会把残留误判为占用）；选中的 Mod 缺构建器脚本时先警告（方法可能不存在）；**已有 Mod 的构建方法偏离约定推导值时构建前日志强提示**（防「选 A 建 B」，2026-09-30 起）。
- **② 导出配置 + 整体移动 Mod（含资源包）**：优先跑主项目 `run-python.ps1` + 生成脚本 `export --deploy-main`（脚本路径同 ⓪ 的 Mod 名推导；重新导出 JsonText 再整体覆盖到本项目 `Mods/`，导出逻辑单一真实源在 python 脚本）；脚本缺失时退化为纯目录拷贝（先删旧目录再递归复制，要求产物含 catalog.bin）。
- **③ 仅移动 JsonText（不导出，秒级）**：不跑导出，纯把 MOD 项目侧 `Mods/<Mod名>/JsonText` 覆盖拷贝到本项目（`CopyJsonTextToMainProject`，先删旧目录防残留失效行）——已导出过、只想快速同步配置时用；⓪（导出+同步 JsonText）共用该拷贝方法。
- **配置项**（均 EditorPrefs 持久化）：Mod 项目路径、Mod 名称（默认 AeonsEchoSpine）、构建方法（手动模式全局键 `ModBuildEditorWindow.BuildMethod`，默认值按当前 Mod 名推导而非写死——2026-09-30 起；选中已有 Mod 时按 `...BuildMethod.{Mod名}` 单独存）、Unity.exe 覆盖路径。
- **Unity.exe 自动定位**：手动覆盖 → MOD 项目 `ProjectVersion.txt` 版本与当前编辑器一致时用 `EditorApplication.applicationPath` → Hub 标准路径 `C:/Program Files/Unity/Hub/Editor/<version>/Editor/Unity.exe` → 失败提示手动指定。
- 批量模式补充：MOD 项目侧的构建方法若内部依赖 EditorPrefs（如自动导出部署的主项目路径），批量进程与交互编辑器共享同用户 EditorPrefs 注册表，设置一次即生效。

---

## BUFF 快速编辑 (BuffEditorWindow)

**文件**: `Assets/Editor/BuffEditorWindow.cs` + `.List/.Edit/.Preview/.Save` 4 个 partial + `BuffEditorSchema.cs`，**菜单**: `游戏/BUFF快速编辑`

非 Play 的三栏 BUFF 配置工作台，直读 `excel_buff_info[buff信息].xlsx`、`excel_buff_pre_info[buff前置条件信息].xlsx` 和语言 Excel 的 `BuffInfo` sheet，不经过运行时 Handler 或旧 JSON 预览：

- **左栏导航**：名称/ID/描述/备注搜索，类型、稀有度、实体类筛选，仅未保存/仅有问题过滤；固定行高虚拟列表。列表项用背景按钮 + 三条独立 GUI.Label 分绘名称、效果摘要与 ID/类型，不要用单行 Button 绘制多行文本，避免内容被裁切。效果摘要复用正式中文描述并替换占位符，稀有度随机词条显示整数/整数百分点上下限区间，悬浮显示完整描述。多条编辑副本跨选择保留，支持新建、复制、暂存删除和单项还原。
- **中栏结构化编辑**：实体类从 `BuffBaseEntity` 所在程序集反射发现，事件从 `BuffEventDispatcher.dicBindings` 反射读取；`BuffEditorSchema` 按实体集中定义数值单位、机制提示、默认事件和 `class_entity_data` 格式。单属性/多属性、周期攻击组合参数、护盾、死亡税、策反死者、震撼到场等使用中文专用控件，未知实体保留原始文本入口。
- **数值口径**：百分比默认以 `%` 输入再存小数；稀有度随机词条沿用整数/整数百分点闭区间。ASPD 仍填攻速百分比，攻击时间倍率、独行者衰减百分点和周期攻击伤害倍率分别显示。前置条件可增删并序列化为 `id:value&`。
- **右栏预览**：稀有度颜色、图标、身体颜色、目标、事件、触发和堆叠摘要；中文描述实时替换 `{Value}/{Percentage}/{PercentageSecondary}/{TriggerChance}/{Time_S}`、前置 token、`{ValueRange}`、`{ForwardRange}`，未解析 token 标黄。支持上限/下限/自定义取值与数值试算；单属性复用 `BuffEntityAttribute.ChangeData`，多属性用全新编辑副本调用 `BuffEntityAttributeMulti.ChangeDataForConfig`，动态率和特殊机制不伪造静态结果。
- **保存闭环**：错误阻断、警告确认；删除检查 `CreatureInfo.creature_buff`、`AttackModeInfo.buff/other_data(shield_buff)`、`AbyssalBlessingInfo.buff_ids` 和旧版父链。两个 Excel 先探测占用，各自单 EPPlus 会话写回；数字保持数值类型，新增按 ID 升序插入，删除降序，复制新建可继承模板其他语言。保存后 `ExcelUtil.ExcelToJsonItem` 重导业务表和语言表，回读 `BuffInfo.txt/Language_BuffInfo_cn.txt` 逐字段核验，再清 Cfg 缓存；失败时保留编辑状态并区分 Excel 写入与 JSON 同步阶段。
- **编辑器安全**：禁止 `TextHandler.Instance`、`BuffHandler.Instance`、`*_language` 和非 Play 下 `new BuffBean(id)`；路径由 `Application.dataPath` 推导。栏宽用 EditorPrefs 保存，样式只在 OnGUI 初始化。工具不自动进入 Play。

---

## 皮肤/装备/套装随机池配置 (SkinRandomEditorWindow)

**文件**: `Assets/Editor/SkinRandomEditorWindow.cs`，**菜单**: `游戏/皮肤随机池配置`

### 功能

可视化编辑 `excel_creature_random_info[生物随机信息] .xlsx`（注意文件名含空格）的随机池（工作表 `CreatureRandomInfo`），按 `random_type` 列分三种模式（池下拉标签带 [皮肤]/[装备]/[套装] 前缀）：

- **皮肤池(random_type=0)**：编辑 `skin_random_data` 列（随机皮肤池，池内为 CreatureModelInfo id）。
- **装备池(random_type=1)**：编辑 `equip_random_data` 列（随机装备池，池内为 ItemsInfo 道具id）；右侧候选直读 `excel_items_info[道具信息].xlsx` 的装备类型道具（帽/衣/裤/鞋/鼻环/戒指/武器，`EquipItemTypes` 集合），按道具 `creature_model_id` 推导池物种（0=通用装备不参与推导、始终可见），筛选下拉为道具类型；装备图标按 `icon_res` 从 `AtlasForItems.spriteatlas` 取 sprite（`GUI.DrawTextureWithTexCoords` 按 textureRect 绘制）。
- **套装池(random_type=2)**：编辑 `equip_random_data` 列（套装池，池内为 EquipSuitInfo 套装id，多套等概率整套随机）；右侧候选直读 `excel_equip_suit_info[装备套装].xlsx`（`SuitInfoItem`：id/物种/件数/备注），按套装 `creature_model_id` 推导池物种（0=通用套装始终可见），左列表按物种分组；套装内容本身由 `EquipSuitEditorWindow` 编辑（本窗口只管池组合）。

### 皮肤池模式要点

- **随机池下拉**（`id | remark`）+ 当前池具体内容展示（压缩串只读 TextArea + 部件总数/覆盖部位/无效ID 统计）。
- **左列表 = 已加入随机的皮肤**：按部位(`CreatureSkinTypeEnum`)分组排序，逐行「移除」；池中悬空 ID（模型表不存在）红色标记排在最后。**右列表 = 未加入随机的皮肤**：**按池内已有部件的物种自动限定**（选了人类池只列人类皮肤，空池不限定，无物种下拉），支持部位/搜索(id/res_name/remark) 筛选，逐行「加入」；另有「全部移除」「加入全部(筛选结果)」批量按钮。
- **装备/武器类部位（统一维护在 `ExcludePartTypes` 列表：鼻环9/帽子50/衣服51/裤子52/鞋53/腰带54/手套55/武器线80/武器左右手90-91/武器双手92 Weapon_LR）双列表均不展示**——此类皮肤由装备道具驱动换皮（鼻环虽在枚举身体段，但道具表 item_type=5 经 `creature_model_info_id` 对接）；池内已有的装备部件数据保留不删，仅隐藏并在左列表头提示数量。新增装备类部位直接往 `ExcludePartTypes` 加，`IsEquipPart` 统一判定。
- **每行带皮肤图标**：命名约定 `{CreatureModel.mark_name}_Atlas_{CreatureModelInfo.res_name 的 / 换成 _}`（与 NpcCreateEditorWindow 取图同约定），图标是 `GameResourceEditor.SpineAllSkinInit` 抽取到 `Assets/LoadResources/Textures/Skins/` 的产物，懒加载+缓存，缺失时灰块占位（缺图标可跑「生成所有 Spine 皮肤图标」补齐）。
- 多池切换编辑不丢变更（每池独立 `skinSet`/`equipSet` + `originalData`/`originalEquipData` 对比出 dirty，`IsPoolDirty` 按池类型比对对应集合），刷新前有未保存变更确认。
- **保存**：把 ID 集合升序压缩为区间串（连续段 `a-b`，逗号连接，与表内原有书写格式一致）→ 按池类型写回 `skin_random_data`/`equip_random_data` 列（`ExcelUtil.SetExcelData`；套装池与装备池同写 `equip_random_data`）→ `ExcelUtil.ExcelToJsonItem` 整体再生 `CreatureRandomInfo.txt`（该 Excel 仅单表，再生安全）→ `AssetDatabase.Refresh`。解析与运行时 `SplitForListLong(',', '-')` 同规则。部件全集直读 `excel_creature_model_info[生物模型详情信息] .xlsx`（不经 JSON 保证最新），物种名/mark_name 取自 `excel_creature_model[生物模型信息].xlsx`。

---

## 物种身体部件编辑 (CreatureModelInfoEditorWindow)

**文件**: `Assets/Editor/CreatureModelInfoEditorWindow.cs` + `.Preview.cs`（Spine 预览 partial），**菜单**: `游戏/物种身体部件编辑`

### 功能

直读 `excel_creature_model_info[生物模型详情信息] .xlsx`（工作表 `CreatureModelInfo`）与 `excel_creature_model[生物模型信息].xlsx`，按物种、该物种已有的身体部位联动筛选，并支持 ID/资源名/备注搜索。逐行显示 32×32 部件图标，并完整展示 `id/model_id/show_type/part_type/res_name/remark/color_state`，行尾可直接切换 `color_state`：0=不可设置颜色、1=可设置不透明颜色、2=可设置透明颜色。

- **部件图标**：沿用 `{CreatureModel.mark_name}_Atlas_{res_name 的 / 换成 _}` 命名，依次查找 `Assets/LoadResources/Textures/Skins/`（身体皮肤）、`Assets/LoadResources/Textures/Items/`（装备和武器）及项目内精确同名贴图；懒加载并按图标名缓存，缺失时显示 `?` 占位，悬浮提示预期图标名和通过「游戏/游戏资源处理」补齐的方法。
- **表格显示**：固定表头随列表水平滚动同步，GUI.ScrollView 只绘制可视行；未保存行黄色高亮并显示圆点，筛选切换不会丢失其他行的编辑状态，刷新前确认丢弃。当前调色目标行蓝色高亮，其余组合部件行青色高亮；组合部件有未保存修改时保留黄色左条。
- **同物种组合**：点击部件加入组合，不同部位叠加、同部位替换并保留该部位预览色；切换物种自动清空旧组合。`selectedPreviewPartIds` 按 `part_type` 存部件 ID，`selectedPreviewRowId` 只表示当前调色目标。右侧组合清单支持切换调色目标、逐项移除和清空；源表刷新剔除失效 ID 及不再同物种的部件。
- **右侧 Spine 预览**：参考 `ItemPreviewEditorWindow.Preview.cs`，以「物种基础 Base 皮肤 + 当前同物种部件组合」合成外观，直接消费窗口从 Excel 读取的 `res_name`，不依赖待导出的新增部件已进入 Cfg。物种资源路径和 `size_spine` 同样直读模型 Excel；同物种切换只刷新皮肤并保留 TrackTime/动画/镜头，跨物种重建骨架并重新取景。
- **逐部件调色**：`previewPartColors` 按部位保存预览色，`color_state=0` 禁止调色、`1` 调 RGB 且强制 alpha=1、`2` 调 RGBA 并额外显示透明度滑条；按运行时同规则取 `res_name` 末段作为 Slot 名 `SetColor`，颜色变化即时重跑皮肤/颜色应用，支持一键重置白色。颜色仅用于预览，不写回 Excel/JSON；行尾修改已组合部件的 `color_state` 也会立即刷新预览。
- **预览亮度**：播放控制区提供 `0~2` 倍亮度滑条，默认 `1`，值存 EditorPrefs `CreatureModelInfoEditorWindow.PreviewBrightness`。按 `SkeletonDataAsset.atlasAssets` 权威材质清单克隆普通页材质，启用 `_COLOR_ADJUST` 并设置 `_Brightness`，经 `SkeletonRenderer.CustomMaterialOverride` 只覆盖当前预览实例；跳过 `-Multiply/-Screen` 混合页和无 `_Brightness` 属性材质，不改共享原材质。Dispose 时销毁全部克隆并清空覆盖状态，切换物种后按当前亮度重建。
- **预览驱动与控制**：`PreviewRenderUtility + EditorInstantiation.InstantiateSkeletonAnimation + HideAndDontSave + Layer30 + AddSingleGO`，保持 Renderer 启用，编辑器 Update 手动 `Update(dt)+Renderer.LateUpdate()`；默认静态 `SpineAnimationStateCfg.CheckSpineAnim` 匹配 Idle，支持全部原始动画、播放/暂停/停止/循环/速度/进度、滚轮缩放、拖拽平移、重置视角和手动重建。缺失基础皮肤或选中皮肤只显示非阻断警告；OnDisable 与 Play 状态变化释放预览，返回编辑态后 Layout 自愈。
- **编辑器安全**：物种名直读 Excel，部位中文名使用窗口内枚举映射，不调用 `TextHandler` 或 `*_language`，避免非 Play 模式创建运行时单例。
- **保存**：先探测 Excel 文件占用 → 单 EPPlus 会话按 ID 定位并以 int 数值写入 `color_state` → `ExcelUtil.ExcelToJsonItem` 重导 `CreatureModelInfo.txt` → 逐条反序列化校验新值 → 清理 `CreatureModelInfoCfg` 的 `dicData/arrayData/dicDetailsModelInfo` 缓存。JSON 校验失败时保留未保存状态，并明确提示 Excel 已写入但同步未完成。

---

## 道具稀有度配置 (ItemRarityConfigEditorWindow)

**文件**: `Assets/Editor/ItemRarityConfigEditorWindow.cs`，**菜单**: `游戏/道具稀有度配置`

### 功能

可视化编辑 `excel_items_info[道具信息].xlsx` 的 `ItemsInfo.reward_rarity`（奖励可出稀有度白名单，不是运行时 `ItemBean.rarity`）：N/R/SR/SSR/UR/L 六档勾选，空集合=全稀有度适配。支持名字/类型/物种/稀有度筛选、统计及固定行高虚拟列表；保存用 `ExcelUtil.SetExcelData` 写回 Excel，再由 `PatchJsonRewardRarity` 按 ID 只补丁 `ItemsInfo.txt` 的 `reward_rarity`，不整表重导、不触碰其他字段。

- **武器类型联动筛选**：道具类型选中「武器」时显示额外武器类型下拉，读取 `ItemsInfo.item_weapon_type`，仅列出当前物种筛选范围内已有的武器类型；切换物种后重建选项，切到非武器类型自动清除子筛选。该筛选同时作用于列表与稀有度统计。
- **逐件模式（默认）**：`allRows` 直读道具 Excel，每件一行，`originalRarity` 与规范化后的 `raritySet` 对比确定保存变更。
- **套装统一设置**：在统计条开启后每套一行、散件仍逐件显示。`LoadSuitsFromExcel` 直读 `EquipSuitInfo` 七槽位，`SuitDisplayRow` 引用 `allRows` 中的有效成员；窗口刷新时重建引用。名字筛选匹配套装名或成员名，类型/物种/稀有度按套装及成员匹配，武器类型按套内武器成员匹配；此模式稀有度统计按套装/散件显示行各计一次。
- **套装行交互**：全部成员图标按槽位顺序同排绘制（单个图标悬浮显示装备名/ID）+ 套装名/ID/物种/成员数，悬浮套装名查看成员清单。每档独立计算全选/全不选/混合状态，部分成员勾选时按钮文字带“?”标识，点击后全部勾选该档；其余点击仅同步当前档，「清空」同步清空整套。切换开关、筛选和重绘不修改数据。
- **共享成员**：同一道具属于多套时出现在各套装行中并共享同一份 `ItemRow`，编辑后联动显示；`SaveData` 始终遍历唯一的 `allRows`，不会重复写同一道具。套装表缺失/读取失败时回退为全散件显示，不影响逐件模式。

---

## 卡牌预览 (CreatureCardPreviewWindow)

菜单 `游戏/卡牌预览`。主窗口在 `Assets/Editor/CreatureCardPreviewWindow.cs`，另有 `.Preview`、`.Binding`、`.Spine`、`.Buffs` 四个 partial。窗口只读已导出的配置，不写回预制、存档或配置表。需要运行时属性、幻化或尺寸保存时仍使用原有 Play 模式卡片测试。

- 按名称、ID、职业或备注查找有模型的生物和有效 NPC。选择角色恢复该角色的默认值。可覆盖名称、等级 0～10、N 至 L 和魔王配色。普通属性取基础配置，召唤消耗含等级与稀有度倍率，未计入装备、BUFF、研究和战斗加成。
- 采用 `PreviewRenderUtility` 的独立场景，世界空间 Canvas 挂正式 `UIViewCreatureCardItem` 与 `UIViewCreatureCardDetails` 副本。当前 URP 下相机须用 `CameraType.Game` 才能画出 UGUI，保留禁用状态，显式渲染到带模板缓冲的 RenderTexture。Canvas 保留 TexCoord1；布局重算后按卡面和侧栏实际边界取景。保存预制后按依赖哈希更新副本。
- 临时生物走无参构造和编辑器 NPC 注入，直读中文语言表，不调用完整卡牌 `SetData`。两张卡共用同次装配的外观，名字与等级共用 `LevelInfoCfg.GetLevelColor` 的颜色，改词条或稀有度不重抽。小卡取待机首帧，大卡由窗口驱动 Spine 4.3 动画与网格。关闭、重载和进入 Play 前释放预览。
- 词条数量按详情预制槽位限制。支持职业自带或稀有度来源、搜索添加和替换、随机生成、单条和批量最优、清空及恢复职业配置。自动模式复用 `BuffBean.GetMaxRollFlags()`，强制开关只改变视觉。预览与游戏共用 `UIViewBuffShowItem` 的描述参数和扫光材质生成方法，使用独立材质和窗口时间推进贴图偏移。
- 显示数值滑块前检查文案是否引用对应的随机参数。固定文案可用强制开启查看数字标金与扫光。拖动时间条会暂停播放并对齐待机动画和扫光相位。滚轮缩放，拖动平移，双击恢复取景。

## 道具预览 (ItemPreviewEditorWindow)

**文件**: `Assets/Editor/ItemPreviewEditorWindow.cs` + 3 个 partial（`.Items/.Creature/.Preview`），**菜单**: `游戏/道具预览`

非运行态、只读的道具外观验收窗口，不写 Excel/JSON/存档，不需要 UI prefab、场景或 LauncherTest 入口。三栏分别为道具筛选列表、详情与七槽搭配、具体生物 Spine 与动画。

- **筛选与详情**：名称/ID/备注搜索，类型、物种、武器子类型组合筛选；支持包含通用、仅当前生物可装备、仅已选、隐藏无外观。列表按固定行高虚拟化；图标兼容 `icon_res="图标名,图集类型"`、图集 UV、独立贴图回退、缺图占位及 `icon_rotate_z`。非装备显示大图标和关键配置，不进入 Spine 搭配。
- **具体生物与真实资格**：左侧物种筛选和右侧预览目标分离；预览目标为具体 `CreatureInfo`，用 `ItemsInfoBean.CanEquipForCreature` 同时校验槽位、物种模组与武器子类型。专属道具自动寻找同物种可装备生物，通用道具优先当前物种；切换后剔除不兼容搭配并一次性提示。
- **名称与 ID 分行显示**。虚拟列表每行占 56 点，整行按钮取消 `miniButton` 的固定单行高度，第一行显示名称，第二行显示 ID、类型与物种。滚动区绘制完再处理点击，避免「仅看已选」状态下卸装改变正在遍历的列表。当前搭配使用两个独立标签，名称可换行。
- **七槽搭配**：帽/衣/裤/鞋/鼻环/戒指/武器按 `ItemTypeEnum` 槽位多选，同槽后选替换，支持逐槽卸下、清空与复制 `Slot:ItemId`。筛选、预览生物、搭配及动画设置经 EditorPrefs 恢复，long ID 用字符串保存。
- **编辑器安全装配**：禁止 `new CreatureBean(creatureId)` 与 `*_language`/运行时 Handler；使用无参 `CreatureBean` 手动设置 ID、固定 UUID、体型区间中值，`AddSkinForBase → ChangeEquip → GetSkinData` 复用帽子隐藏头发、基础武器替换等真实规则。基础皮肤关闭随机颜色覆盖，避免刷新抖动。
- **无外观隔离**：`creature_model_info_id=0` 或部件缺失项可留在 UI 搭配清单检查，但不注入临时生物，避免 ID 0 错误日志及无外观武器/帽子误抑制默认外观。
- **Spine 预览**：移植 NPC 创建编辑的 `PreviewRenderUtility + EditorInstantiation + HideAndDontSave + Layer30 + AddSingleGO` 和编辑器 Update/LateUpdate 驱动，使用纯 Spine `FindSkin/AddSkin/SetSkin/SetupPoseSlots` 合成。换装备保留动作、TrackTime 与镜头，换模型才重建并重取景。
- **动画与生命周期**：枚举最终骨架全部原始动画，静态 `SpineAnimationStateCfg.CheckSpineAnim` 选 Idle；支持播放/暂停/停止/循环/速度/进度/缩放/平移。OnDisable 与 Play 状态变化 Dispose，退出 Play 或域重载后 Layout 自愈。Mod 骨架不主动加载，AssetDatabase 读不到时明确提示。

---

## 装备套装配置 (EquipSuitEditorWindow)

**文件**: `Assets/Editor/EquipSuitEditorWindow.cs`，**菜单**: `游戏/装备套装配置`

### 功能

可视化编辑 `excel_equip_suit_info[装备套装].xlsx`（工作表 `EquipSuitInfo`）：一行=一套手动搭配的装备套装，供 `CreatureRandomInfo` 套装池（random_type=2）引用参与 NPC 整套随机（解决散件池衣裤不搭问题）。

- **表结构**：`id`、`creature_model_id`（种族模组，0=通用）、7 槽位列 `hat/clothes/pants/shoe/nose_ring/finger_ring/weapon`（道具ID，0=空槽）、`remark`（套装名）。
- **顶部套装选择**：种族筛选下拉（全部种族 + `modelIdValues` 的通用/官方物种）过滤套装下拉（`id | 物种 | 备注`），标题显示筛选数量；`filteredSuits` 与 `suitLabels` 对齐，`selectSuitIndex` 始终指向 `allSuits`，筛选后自动选中首个匹配套装。新建套装或修改当前套装物种时自动切回全部种族，避免当前套装立即被筛掉。
- **左侧套装编辑区**：物种下拉（`modelIdValues`：0=通用 + 官方物种，只列 remark 非空且 id<100000 的，Mod 物种不进下拉）+ 备注输入 + 7 槽位行（槽位名/图标/id/备注 + 「选择」「清空」）；当前挑选槽位 `currentPickSlot` 高亮（▶ 前缀）；**物种不匹配的件红色警告**（道具与套装物种均非 0 且不一致时——运行时 `EquipSuitInfoBean.CanEquipFor` 会把整套剔除候选）；悬空 ID（道具表不存在）红色标记。
- **右侧候选装备列表**：按当前槽位 `item_type` + 套装物种过滤（通用装备 0 始终可见、套装为通用 0 时不限物种）+ 搜索（id/icon_res/remark），点「填入」写入当前槽位；装备图标按 `icon_res` 从 `AtlasForItems.spriteatlas` 取 sprite（与 SkinRandomEditorWindow 同绘制法）。
- **新建/删除**：新建经工具栏「新id」输入框指定 id（默认建议当前 max+1、起始段 200001，可手改；校验正整数且未占用，默认通用物种，标 `[新]` 前缀）；删除即时从列表移除并记录 `deletedIds`（新建未保存的直接丢弃），保存时才物理删行。
- **保存**：删除（按 id 定位行、行号降序 `DeleteRow` 防漂移）+ 修改（按 id 定位行逐列覆写）+ 新增（末尾追加）统一在**一个 EPPlus 会话**完成（数字列写数值类型，**不走 `ExcelUtil.SetExcelData`**——它把值当 string 写入会把 long 列变文本）→ `ExcelUtil.ExcelToJsonItem` 再生 `EquipSuitInfo.txt`（**依赖 `EquipSuitInfoBean` 已由 ExcelEditorWindow 生成**，否则反射找不到实体类报错）→ 刷新各套装快照（`CommitSnapshot`）。
- **脏检查**：每套装 `Snapshot()`（物种|备注|各槽位道具拼串）对比 `originalSnapshot`，`isNew` 恒脏；刷新/关闭前有未保存变更确认。

---

## 战斗场景配置 (FightSceneEditorWindow)

**文件**: `Assets/Editor/FightSceneEditorWindow.cs`，**菜单**: `游戏/战斗场景配置`

### 功能

可视化编辑 `excel_fight_scene[战斗场景].xlsx`（工作表 `FightScene`）的每行场景参数，并支持 **Play 模式下实时应用到当前战斗场景**看效果：

- **场景下拉**（`id | remark`）+ 直读 Excel（`ExcelUtil.GetExcelPackage` EPPlus，不经 JSON 保证最新；前 3 行元数据、第 4 行起数据，按第 1 行字段名建列索引）。
- **直观编辑**：场景预制体（ObjectField↔`name_res` 纯文件名，目录 `PathInfo.FightScenePrefabPath`）、道路颜色 A/B（ColorField↔hex）、天空盒（Material ObjectField↔路径 + `skybox_rotate` Vector3）、雾（Toggle+颜色+Start/End，模式固定 Linear）、环境光（Toggle+颜色↔`ambient_light` hex）、细节预制（`details` 文本+Day/Night/清空快捷钮）、备注。
- **fog 字符串互转**：读取复用运行时 `FightSceneBean.GetFogParams` 解析（单一逻辑源），保存拼装 `Color:#xxx&Start:x&End:x&Mode:Linear`（浮点用 InvariantCulture 防文化差异）。
- **保存**：`ExcelUtil.SetExcelData`（按 id 定位行、字段名定位列，本表编辑列全为 string 正好适用）→ `ExcelUtil.ExcelToJsonItem` 再生 `FightScene.txt` → `AssetDatabase.Refresh`；每行 `Snapshot()` 快照做 dirty 检测，切换/刷新前有未保存确认。
- **运行时应用**（`ApplyToRuntimeScene`，仅 Play 且 `WorldHandler.Instance.GetCurrentScene(GameSceneTypeEnum.Fight)` 非空时可用）：雾走 `VolumeHandler.SetFog/SetFogActive`；环境光直设 `RenderSettings.ambientLight`（未配置则不动）；天空盒设 `RenderSettings.skybox` + `_RotateX/Y/Z`；道路颜色找场景子物体里材质带 `_ColorA/_ColorB` 的 MeshRenderer 写 sharedMaterial；细节预制按 `details` 同名切换 Details 子物体（与 `WorldHandler.HandleFightSceneDetails` 同逻辑）。「实时应用」Toggle 开启时字段改动（EditorGUI change check）即自动应用；退出 Play 后 RenderSettings 随场景快照还原，无污染。

---

## 征服模式配置（FightModeEditorTabConquer）

菜单 `游戏/战斗模式编辑` 的「征服模式」页签按世界和难度加载配置。「敌人配置」的「Boss列表」下方可编辑固定 BOSS 候选（`enemy_boss_fixed_ids`）。列表模式支持手输 NPC ID 或按 NPC 名字下拉选择，文本模式接受 `&` 分隔的 NPC ID，也可点击邻近难度的对比值复制整组候选。清空候选列表后沿用原随机逻辑。保存时写回 `FightTypeConquerInfo` 源表并重导 JSON。

## 故事演出编辑 (StoryEditorWindow)

**文件**: `Assets/Editor/StoryEditorWindow.cs`，**菜单**: `游戏/故事演出编辑`

### 功能

可视化编辑故事演出配置三表（StoryInfo/StoryDetailsInfo/StoryTalkInfo）+ `excel_language` 对应 sheet。骨架照抄 `FightModeEditorTabConquer`（战斗模式编辑工具征服页签，原 FightTypeConquerEditorWindow），增删行照 `EquipSuitEditorWindow`。

- **四栏布局**：故事列表（搜索/新增/删除——删除级联删步骤并提示孤儿对话）｜故事字段（名字中文直接编辑写回语言表 content_cn）｜步骤编排（foldout 列表/step_type EnumPopup/is_async/**➕行前插入**/↑↓移/末尾添加，按类型动态参数标签；Talk 步骤只做引用选择+只读预览 + 对话框对齐下拉/偏移X-Y/目标高亮开关+目标下拉/形状下拉(方形/圆形)+尺寸倍率(param_2=对齐[|高亮[|形状[|倍率]]]组合、param_3/4=偏移，空=默认下对齐不高亮)）｜对话列表（本故事+通用对话统一 CRUD：npc 下拉/中文/备注/删除(被引用时提示并自动移除引用)/新增自动绑定当前故事且 id=story_id*1000+号段内序号、上限999句超出报错）。三个固定栏的栏间分隔条可拖拽调宽、双击复位默认宽；步骤栏为弹性栏自动占满剩余宽度（DrawSplitter/HandleSplitterDrag，各栏有最小宽保护）。
- **步骤与对话分离**：对话 CRUD 全在对话列表面板，步骤编排只负责下拉引用；对话下拉按 StoryTalkInfo.story_id 过滤只显示当前故事（+story_id=0 通用），可手输 ID 跨故事引用。
- **保存**：Validate（场景-条件一致性/参数合法性/对话存在性，错误阻断、警告可过）→ 4 个 xlsx 各自单 EPPlus 会话写回（删除降序 DeleteRow/修改/新增）→ `ExcelUtil.ExcelToJsonItem`×4 重导 JSON → `AssetDatabase.Refresh` → 提交快照。

---

## NPC 创建编辑 (NpcCreateEditorWindow)

**文件**: `Assets/Editor/NpcCreateEditorWindow.cs` + 5 个 partial（`.List/.Edit/.Appearance/.Preview/.Save`），**菜单**: `游戏/NPC创建编辑`

### 功能

非运行态的 NPC 创建/修改/删除工具（Play 模式的 UITestNpcCreate/TestNpcCreateGUI 已删除并入本工具），提供 NPC 创建 GUI（外观皮肤/逐部位调色/装备/随机池/属性编辑 + Spine 实时预览），将编辑字段写回 `excel_npc_info[NPC信息].xlsx` 的 NpcInfo 工作表，中文名写回 `excel_language[多语言_FrameWork].xlsx` 的 NpcInfo 工作表 `content_cn`（**textId 约定==NPC id**）。

- **三栏布局**（分隔条拖拽/双击复位照搬 StoryEditorWindow）：左栏 NPC 列表（搜索/npc_type/稀有度筛选/排序 + 新建[建议id+模板复制+中文名]/删除登记；**BOSS 项标注 `[BOSS]` 前缀**——判定源=全部征服配置 `FightTypeConquerInfo.enemy_boss_ids` 解析出的 npcId 集合 setBossNpcIds，ReloadAllCfg 时随 `FightTypeConquerInfoCfg` 缓存清理一并重建）｜中栏 上区基础字段+属性、下区外观编辑（随机皮肤池/固定皮肤按部位/逐部位调色RGB(A)+16色预设盘/随机装备池+稀有度勾选/固定装备按槽位，皮肤装备候选面板作为中右之间的第4栏带图集图标）｜右栏 Spine 预览（参考模型生物2001+目标双模型、动画列表/播放控制/滚轮缩放拖拽平移）。
- **编辑副本+快照判脏**：选中 NPC 时 JSON 深拷贝出 editingNpcInfo（**绝不直改 Cfg 缓存 Bean**），外观编辑即时写回副本字符串字段（skin_data/equip_item_ids/SetSkinColorData/SetEquipRandom），脏判定=JsonConvert 序列化比对；切换/新建/刷新前三选（保存/放弃/取消）。删除仅内存登记 deletedNpcIds，保存时双表 DeleteRow（行号降序）。
- **索敌目标**：属性区下拉编辑 `attack_search_creature_fight_type`（0 继承职业、1 防守方、2 进攻方、99 防守核心）。普通索敌仅匹配 1 和 2。模板复制随 Bean 深拷贝带上该值，保存时由 `WriteNpcRow` 按列名写回。
- **NPC 有效性**：基础字段区的「有效」开关写回 `NpcInfo.valid`（`1` 有效，`0` 停用）。编辑器直接读取内置 `NpcInfo.txt` 的完整记录，列表给停用项标注 `[已停用]`，停用行仍可编辑和参与 ID 查重。新建项（包括按模板创建）默认有效，写回 Excel 前再次检查新 ID，避免覆盖配置表中已存在的记录。运行时 `NpcInfoCfg` 应用生成器的 `valid` 过滤。
- **保存**：ValidateAll（creature_id/随机池/装备/皮肤/额外技能存在性+body_size解析，错误阻断警告可过）→ 变更摘要确认 → File.Open 探测 Excel 占用（ExcelToJsonItem 对占用文件静默跳过，不探测会有「保存成功但 JSON 没更新」隐性事故）→ 双表各单 EPPlus 会话写回 → `ExcelUtil.ExcelToJsonItem`×2 重导 JSON → 反射清 Cfg 静态缓存（dicData/arrayData，拷贝自 GameTestEditor.ClearCfgBaseStaticCache；外加 ItemsInfoCfg.dicDataForCreatureModel / CreatureModelInfoCfg.dicDetailsModelInfo / SpineAnimationStateCfg.dicSpineAnimData 三个 public 静态缓存）。

### 编辑器安全铁律（本窗口强制，其他编辑器工具同样适用）

1. **禁止 `new CreatureBean(npcInfo)`/`new CreatureBean(creatureId)`**：`SetData` 内部读 `name_language` → `TextHandler.Instance` → `BaseSingletonMonoBehaviour.Instance` 在非 Play 模式会 `new GameObject("TextHandler")` **污染当前场景**；一律 `new CreatureBean()` 无参构造后手动装配字段（Preview partial 的 `BuildCreatureForEditor`），并经 `CreatureNpcBean.SetNpcInfoForEditor`（`#if UNITY_EDITOR`）注入编辑副本绕过 npcInfo 的 Cfg 懒加载。
2. **禁止读任何 Bean 的 `*_language` 属性**（同地雷1）；中文名一律直读 `Assets/Resources/JsonText/Language_{表}_cn.txt`（不切 `LanguageCfg.ChangeLanguageData`，避免篡改运行中游戏语言）。
3. **禁止 `GetAttributeInt` 等战斗属性链路**（碰 GameDataHandler/BuffHandler 单例）；属性展示直接用配置原始字段。
4. **禁止 `UIHandler.Instance` 弹窗**，统一 `EditorUtility.DisplayDialog`/`DisplayDialogComplex`。
5. `CreatureBean.InitSkin/InitEquip/InitRandomEquip/GetSkinData/ChangeSkinColor` 已核实为纯 Cfg+数据链路，编辑器可直接调用。

### Spine 编辑器预览（拷贝改造自 SpineWindowPreview，非复用）

PreviewRenderUtility + `EditorInstantiation.InstantiateSkeletonAnimation`（HideAndDontSave+layer30+AddSingleGO）+ EditorApplication.update 手动驱动 `Update(dt)`+`Renderer.LateUpdate()`，Repaint 时 BeginPreview/Render/EndPreview。SkeletonDataAsset 由 `CreatureModelCfg.GetItemData(model_id).res_name`（资源全路径）经 `AssetDatabase.LoadAssetAtPath` 直读（`Mod/` 开头的 Mod 资源读不到，HelpBox 兜底）。皮肤应用为 SpineHandler.ChangeSkeletonSkin 的等价纯 Spine API 重写（FindSkin→组合Skin→SetSkin→SetupPoseSlots→按皮肤名末段取 slot 染色）。动画名解析用 `SpineAnimationStateCfg.CheckSpineAnim` 静态方法绕开 SpineHandler 单例。域重载后 OnGUI 检测实例销毁自动 RebuildPreview；进 Play 模式 DisposePreview。

---

## 研究模块编辑 (ResearchEditorWindow)

**文件**: `Assets/Editor/ResearchEditorWindow.cs`，**菜单**: `游戏/研究模块编辑`

### 功能

可视化编辑研究节点树：顶部类型 Tab（设施/强化/魔物/世界）→ 中间可拖动画布（节点+前置连线+网格）→ 下方选中研究全字段编辑区（ResearchInfo 字段 + 多语言 cn/en + 对应 UnlockInfo）。数据源为 JSON（`ResearchInfo.txt`/`UnlockInfo.txt`/`Language_ResearchInfo_cn|en.txt`），保存时 diff 快照写回 Excel（`excel_research_info`/`excel_unlock_info`/`excel_language` 的 ResearchInfo 工作表）并再生 JSON。

- **画布坐标**：世界坐标 Y 向上、屏幕 Y 向下，`WorldToScreen`/`ScreenToWorld` 负责翻转；连线用 Cohen–Sutherland 裁剪到画布内（`GUI.BeginClip` 裁不住 Handles/GL）。
- **普通模式交互**：左键点节点=选中+拖动改 `position_x/y`（松手取整）；左键空白/右键/中键=平移；滚轮=以鼠标为中心缩放。
- **框选模式**（工具栏「框选」开关，开启时多一条框选工具条）：左键拖空白画框选矩形（节点中心落入即选中，按住 Shift 追加；<4px 视为单击单选）；点在已选中节点上=整组拖拽（`dragStartPositions` 记录各节点起始坐标，松手统一取整）；工具条支持清空选择、输入整体偏移 X/Y 点「应用偏移」批量移动（取整）。多选节点绿色高亮（单选橙色），切 Tab/关框选时清空选择。注意：工具条里窄宽度（<150px）的带 label 字段（`EditorGUILayout.FloatField("X", ...)`）必须临时收窄 `EditorGUIUtility.labelWidth`（如 12px，用后还原），否则 label 按默认 ~150px 吃掉全部输入区导致无法输入。
- **编辑区**：research_type/icon_res(带图集子 Sprite 预览)/level_max/position/unlock_id/pre_unlock_ids/pay_crystal/name/remark + 多语言 + UnlockInfo；「还原选中研究」按快照回滚单条。
- **保存**：`ChangeSet` 按 id 分组逐字段写 Excel（已有行更新、未命中末尾新建），多语言写 `excel_language` 的 ResearchInfo 工作表（id/content_cn/content_en 列），JSON 全量重写后 `AssetDatabase.Refresh` 并重建快照。

---

## Inspector 扩展

### InspectorBaseUIComponent

**文件**: `Assets/FrameWork/Editor/Base/Inspector/InspectorBaseUIComponent.cs`

自动显示和绑定 `ui_` 前缀的控件：
- 支持 Text, Button, Image, Slider 等常用组件
- 支持自定义组件类型
- 缺失控件高亮提示

### InspectorBaseUIView

**文件**: `Assets/FrameWork/Editor/Base/Inspector/InspectorBaseUIView.cs`

BaseUIView 的 Inspector 扩展，显示 UI 层级和动画信息。

### InspectorEffectBase / InspectorMaskUIView

特效和遮罩的 Inspector 扩展。

### InspectorFlowerSeaInstanceRenderer

**文件**: `Assets/FrameWork/Editor/Base/Inspector/InspectorFlowerSeaInstanceRenderer.cs`

花海渲染器（`FlowerSeaInstanceRenderer`，见 framework-core-system）的 Inspector 扩展：
- `fieldContents` 为字段提供中文标签和悬停提示。中文枚举下拉通过 `EditorGUI.BeginProperty` 和 `EditorGUI.Popup` 保留多选混合值与预制体覆盖显示，并由 `DrawHeaderFor` 补画 `[Header]` 分组。
- 「分布方式」对应 `distributionMode`，提供随机抖动网格、均匀错列和团簇分布。随机抖动网格或多选时分布方式不一致会显示「抖动网格」，以便调节 `gridCells` 的列数和行数。
- 仅团簇模式由 `DrawClusterFields` 显示 `clusterCount`（团数）、`clusterRadiusRange`（世界半径区间）、`clusterCenterBias`（向心聚集）、`clusterScatterRatio`（散花比例）；主循环通过 `clusterFieldNames` 跳过这些字段，单选时另显示团内/散花数量和每团平均花数预览。
- 贴图区按 `textureMode` 条件显示（图集模式只画图集字段 / 单图模式只画单图字段）：主循环 `GetIterator` 跳过贴图字段，绘制到 `textureMode` 时插入条件块；地形区同理按 `heightMode` 条件显示（射线模式 / 高度图模式字段组）
- 图集模式关闭「使用图集全部格子」时，`DrawAtlasCellGrid` 按列数和行数绘制点选网格，顶行对应贴图最上行。网格提供全选、清空和空选警告，选中的格子排序后写回 `atlasSelectedCells`。多选或格子总数超过 256 时显示序列化列表。
- 底部「重新生成花海 / 重置全部消散 / 测试踩踏(r=2)」按钮 + 状态行（花朵总数/已消散数）

---

## Hierarchy 扩展

### HierarchySelect

**文件**: `Assets/FrameWork/Editor/Base/Hierarchy/HierarchySelect.cs`

Hierarchy 窗口中显示额外信息（如组件图标、状态标识等）。

### HierarchySelectPopupSelect

Popup 类型的 Hierarchy 扩展。

---

## 节点编辑器 (NodeBaseEditorWindow)

**文件**: `Assets/FrameWork/Editor/Base/NodeEditor/NodeBaseEditorWindow.cs`

基于节点的可视化编辑器基类，可用于：
- 对话系统编辑
- AI 行为树编辑
- 技能序列编辑

---

## PixelDa 像素美术生成 (PixelDaEditorWindow)

**菜单**: `框架/AI/像素图生成`

**目录**: `Assets/FrameWork/Editor/Base/Window/PixelDa/`（纯 C# 实现，复刻开源工具 dada-x/pixelda 的全部功能，无 Python 依赖）

| 文件 | 职责 |
|------|------|
| `PixelDaEditorWindow.cs` | 主窗口：文生图/图编辑/图生视频/视频抽帧/音乐/历史/设置 七个页签 |
| `PixelDaCore.cs` | `PixelDaConfig`(EditorPrefs 持久化：双提供商 Key/端点/模型) + `PixelDaDispatcher`(后台任务回主线程) |
| `PixelDaApi.cs` | HttpClient 直连豆包(Ark)/通义(DashScope) REST：文生图、图编辑、图生视频(异步轮询)、音乐 ABC |
| `PixelDaImageUtil.cs` | 纯色背景剔除(洪水填充)、精灵表横向合成、PNG 读写 |
| `PixelDaFrameUtil.cs` | 调系统 ffmpeg 按均匀时间戳抽帧、zip 打包 |
| `PixelDaMusicUtil.cs` | ABC 记谱解析 → 方波(chiptune)合成 WAV/AudioClip |

### 功能与提供商

- 支持**豆包**(`doubao-seedream-4-0`/`seedance`/`seed-1-6`) 与**通义**(`wan2.5-t2i`/`wanx2.1-imageedit`/`wan2.5-i2v`/`qwen-plus`)，设置页填各自 API Key 并可切换。
- 端点 URL 与模型名在「设置→高级」可改（防官方接口变动写死失效）。
- 输出统一存 `Assets/Out/PixelDa/<images|videos|frames|sprites|music|zips>/`，自动 `AssetDatabase.Refresh` 导入工程。

### 与原工具的纯 C# 实现差异

- **去背景**为「纯色背景剔除」(采样四角主色 + 阈值 + 边缘洪水填充)，适配纯色背景像素图，非原工具的 rembg/u2net AI 抠图。
- **抽帧**依赖系统 ffmpeg（设置页可配路径），非原工具的 OpenCV。
- **音乐**用方波合成 ABC 记谱模拟 8-bit chiptune（实现常见 ABC 子集），非原工具的 music21+8bit 音色库渲染。

> 该工具有专属开发文档：[pixelda](../pixelda/SKILL.md) skill 与 [pixelda](../../agents/pixelda.md) agent，详细功能/接口/线程模型见其中。

---

## 预制照片生成 (PrefabPhotoEditorWindow)

**菜单**: `框架/工具弹窗/预制照片生成`

**目录**: `Assets/FrameWork/Editor/Base/Window/PrefabPhoto/`

| 文件 | 职责 |
|------|------|
| `PrefabPhotoEditorWindow.cs` | 主窗口、Prefab/目录拖放、参数设置、实时预览、覆盖确认与 PNG 导出 |
| `PrefabPhotoSettings.cs` | 配置默认值、GUID+路径恢复、项目相对路径转换、`ProjectSettings/PrefabPhotoSettings.json` 读写 |
| `PrefabPhotoRenderer.cs` | 独立预览实例、VFX 定格取样、八角点自动取景、相机/灯光、RT 回读与背景合成 |

- 输出宽高默认 1024×1024，支持 1~8192 单边像素；窗口预览最高 512px，正式导出始终按目标尺寸重新拍摄。
- 相机支持俯仰/偏航/滚转、FOV 和取景缩放（UI 0.05~3，数值越小越近）；方向光、环境光与阴影均可调。背景支持透明、纯色和任意方向线性渐变。
- 偏移方式支持「局部观察点」与「整体平移」：局部模式以整体中心计算距离，偏移只改变观察目标，相机原地转向并保留滚转，可配合缩放拍摄局部；整体平移保留旧行为。零偏移时两种模式的相机位置、旋转、裁剪与构图一致。
- 配置在设置变化时写入项目内 UTF-8 JSON，不使用 EditorPrefs；Prefab 优先按 GUID 恢复，路径作为跨工程回退。项目内导出目录保持相对路径，默认 `Assets/Out/PrefabPhotos`。
- 在未激活的 `HideAndDontSave` 预览容器中实例化 Prefab，再禁用副本内的 Camera、Light、Animator、Animation 和 MonoBehaviour，使游戏逻辑在拍摄期间保持关闭。
- 拍摄静态模型时直接取景。若副本含活动的 `VisualEffect`，工具按固定步长模拟到 1.5 秒并暂停。编辑器完成这次模拟更新后，窗口生成预览并开放导出。两者使用同一份已定格的粒子状态，导出时按目标像素尺寸重新渲染。
- URP 拍摄固定 `SolidColor + Color.clear`、关闭后处理与 MSAA。当前管线在 Preview Camera + 自定义 RT + 4× MSAA 下会输出空图，不要随意恢复 MSAA；绑定自有 RT 后必须重设 `rect=(0,0,1,1)`、`pixelRect=输出尺寸` 和 `aspect`，否则 PRU 会沿用按窗口缩小的视口，只渲染左下角小区域。透明、纯色和渐变背景已通过实际 PNG 验证。
- 定格取样针对 VFX Graph 的 `VisualEffect`。运行时动画、传统 `ParticleSystem`、屏幕抓取 Shader，以及跳过 Preview Camera 的自定义 SRP 批渲染效果，需按各自的驱动和渲染方式另行处理。

---

## 创建新的编辑器窗口

### 继承 EditorWindow 创建编辑器工具

```csharp
// Assets/FrameWork/Editor/Base/Window/MyEditorWindow.cs
public class MyEditorWindow : EditorWindow
{
    [MenuItem("框架/工具弹窗/我的工具")]
    public static void ShowWindow()
    {
        var window = GetWindow<MyEditorWindow>("我的工具");
        window.minSize = new Vector2(400, 300);
        window.Show();
    }

    private string inputData = "";
    private Vector2 scrollPos;

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("配置区域", EditorStyles.boldLabel);

        inputData = EditorGUILayout.TextField("输入数据", inputData);

        EditorGUILayout.Space(10);

        if (GUILayout.Button("执行操作", GUILayout.Height(30)))
        {
            ExecuteOperation();
        }

        EditorGUILayout.EndVertical();
        EditorGUILayout.EndScrollView();
    }

    private void ExecuteOperation()
    {
        // 编辑器逻辑
        EditorUtility.DisplayDialog("结果", $"处理完成: {inputData}", "确定");
    }
}
```

### 继承 Editor 创建 Inspector 扩展

```csharp
// Assets/FrameWork/Editor/Base/Inspector/InspectorMyComponent.cs
[CustomEditor(typeof(MyComponent))]
public class InspectorMyComponent : Editor
{
    private SerializedProperty propSpeed;
    private SerializedProperty propName;

    private void OnEnable()
    {
        propSpeed = serializedObject.FindProperty("speed");
        propName = serializedObject.FindProperty("displayName");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(propSpeed);
        EditorGUILayout.PropertyField(propName);

        EditorGUILayout.Space(10);

        if (GUILayout.Button("快速配置"))
        {
            propSpeed.floatValue = 10f;
            propName.stringValue = "Default";
        }

        serializedObject.ApplyModifiedProperties();
    }
}
```

---

## 脚本模板系统

**路径**: `Assets/FrameWork/Editor/ScriptsTemplates/`

| 模板文件 | 用途 |
|---------|------|
| `Excel_Bean.txt` | Excel 配置 Bean 模板 |
| `Excel_Cfg.txt` | Excel 配置管理类模板 |
| `Excel_LanguageEntity.txt` | 多语言实体 Bean 模板 |
| `UI_BaseUI.txt` | 普通 UI 脚本模板 |
| `UI_BaseUIView.txt` | View 组件脚本模板 |
| `UI_BaseUIDialog.txt` | 弹窗脚本模板 |
| `UI_BaseUIPopup.txt` | 气泡脚本模板 |
| `UI_BaseUIToast.txt` | 提示脚本模板 |
| `Service_Base.txt` | 数据服务模板 |

---

## 文件位置速查

| 功能 | 文件路径 |
|------|----------|
| 框架编辑器根目录 | `Assets/FrameWork/Editor/` |
| 编辑器窗口 | `Assets/FrameWork/Editor/Base/Window/` |
| Inspector 扩展 | `Assets/FrameWork/Editor/Base/Inspector/` |
| Hierarchy 扩展 | `Assets/FrameWork/Editor/Base/Hierarchy/` |
| 节点编辑器 | `Assets/FrameWork/Editor/Base/NodeEditor/` |
| 脚本模板 | `Assets/FrameWork/Editor/ScriptsTemplates/` |
| 编辑器工具类 | `Assets/FrameWork/Editor/Base/Utils/` |
| AssetBundle 工具 | `Assets/FrameWork/Editor/AssetBundles/` |
| Steam SDK 安装、设置与构建脚本 | `Assets/FrameWork/Plugins/Steamworks.NET/Editor/`（随 SDK 发行包更新） |
| 项目编辑器 | `Assets/Editor/` |
| PixelDa 像素生成工具 | `Assets/FrameWork/Editor/Base/Window/PixelDa/` |
| 预制照片生成工具 | `Assets/FrameWork/Editor/Base/Window/PrefabPhoto/`；共享配置 `ProjectSettings/PrefabPhotoSettings.json` |
| 像素图编辑器及 Sprite Fusion 网格校正 | `Assets/FrameWork/Editor/Base/Window/PixelImageEditorWindow*.cs` · [工具指南](../pixel-image-editor/SKILL.md) |
| 游戏测试编辑器 | `Assets/Editor/GameTestEditor.cs` + `GameTestEditorPartial.cs` + `GameTestEditorSceneEdit.cs`(场景编辑子模式) |
| 打包游戏工具 | `Assets/Editor/GameBuildEditorWindow.cs` |
| Mod构建工具 | `Assets/Editor/ModBuildEditorWindow.cs` |
| 皮肤/装备/套装随机池配置 | `Assets/Editor/SkinRandomEditorWindow.cs` |
| 物种身体部件编辑 | `Assets/Editor/CreatureModelInfoEditorWindow.cs` + `.Preview.cs`，菜单 `游戏/物种身体部件编辑`；物种/部位联动筛选、部件图标与全参数虚拟表格、行尾颜色状态编辑、右侧同物种部件组合、逐部件调色与亮度滑条 Spine 动画预览及保存校验 |
| 道具稀有度配置 | `Assets/Editor/ItemRarityConfigEditorWindow.cs` |
| 卡牌预览 | `Assets/Editor/CreatureCardPreviewWindow.cs` 与同名 partial，菜单 `游戏/卡牌预览`，编辑模式预览大小卡和 BUFF |
| 道具预览 | `Assets/Editor/ItemPreviewEditorWindow.cs` + `.Items/.Creature/.Preview` 3 个 partial，菜单 `游戏/道具预览`；非 Play 只读、七槽搭配、具体生物 Spine 全动画 |
| 装备套装配置 | `Assets/Editor/EquipSuitEditorWindow.cs` |
| 战斗场景配置 | `Assets/Editor/FightSceneEditorWindow.cs` |
| 战斗模式编辑工具 | `Assets/Editor/FightModeEditorWindow.cs` + `FightModeEditorTabConquer.cs`（征服页签）+ `FightModeEditorTabChallengeHundred.cs`（挑战100勇士页签）+ `FightModeEditorTabInfinite.cs`（无尽页签，编辑 `excel_fight_type_infinite_info`） |
| 故事演出编辑 | `Assets/Editor/StoryEditorWindow.cs` |
| BUFF 快速编辑 | `Assets/Editor/BuffEditorWindow.cs` + `.List/.Edit/.Preview/.Save` + `BuffEditorSchema.cs`，菜单 `游戏/BUFF快速编辑`；三栏结构化配置、文案/数值预览、多行编辑、引用保护与 Excel/JSON 核验 |
| 终焉议会编辑 | `Assets/Editor/DoomCouncilEditorWindow.cs`（含泛型页签基类 `DoomCouncilEditorTabBase<T>`）+ `DoomCouncilEditorTabBill.cs`（议案页签，编辑 `excel_doom_council_info`）+ `DoomCouncilEditorTabRatings.cs`（议员评级页签，编辑 `excel_doom_council_ratings_info`），菜单 `游戏/终焉议会编辑` |
| NPC 创建编辑 | `Assets/Editor/NpcCreateEditorWindow.cs` + 5 个 partial（.List/.Edit/.Appearance/.Preview/.Save） |
| 研究模块编辑 | `Assets/Editor/ResearchEditorWindow.cs` |
| Excel 配置目录 | `Assets/Data/Excel/` |

---

## 注意事项

1. **Editor 代码隔离**: 编辑器代码必须放在 `Editor/` 目录下，打包时不会包含。
2. **UNITY_EDITOR 宏**: 运行时引用的编辑器代码需要 `#if UNITY_EDITOR` 包裹。
3. **EditorPrefs 持久化**: 编辑器中的参数使用 EditorPrefs 保存，跨会话有效。
4. **Application.isPlaying 检查**: 编辑器按钮的操作如果需要在运行时执行，需检查 `Application.isPlaying`。
5. **MenuItem 路径**: 菜单项路径格式为 `框架/分类/功能名`。
6. **Prefab 修改**: 编辑器代码修改 Prefab 后需要调用 `EditorUtility.SetDirty()` 或 `PrefabUtility.SavePrefabAsset()`。
