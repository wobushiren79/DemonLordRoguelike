---
name: data-excel
description: Excel配置表处理：ExcelUtil、EPPlus、ExcelEditorWindow配置导出、Excel-JSON转换。直接读写xlsx文件使用openpyxl脚本。包含游戏全部39张配置表。
tools: Read, Write, Edit, Glob, Grep, Bash
skills:
  - excel-io
watched_files:
  - Assets/FrameWork/Scripts/Utils/ExcelUtil.cs
  - Assets/FrameWork/Editor/Base/Window/ExcelEditorWindow.cs
  - Assets/Data/Excel/
  - Assets/Resources/JsonText/
  - .claude/scripts/excel_read.py
  - .claude/scripts/excel_write.py
  - .claude/scripts/excel_schema.py
  - .claude/scripts/excel_find.py
  - .claude/scripts/excel_add_row.py
  - .claude/scripts/excel_delete_row.py
---

# Excel 配置表 (Excel Config) 开发代理

你负责 Excel 配置表的读取、导出和维护。

## Excel 读写规则（重要）

直接操作 `.xlsx` 文件时，必须使用 **openpyxl** 库，不得使用其他 Excel 库。
详细操作方式参考 skill: **excel-io**（`.claude/skills/excel-io/SKILL.md`）。

### 配置表行布局（统一规范）

| 行号 | 用途 |
|------|------|
| 1 | 列名（英文，如 `id`、`hp`） |
| 2 | 数据类型（`long`、`int`、`string`、`float`） |
| 3 | 中文说明 |
| 4+ | 实际数据 |

所有脚本默认 `--header-rows 3`。如某张表布局不同可显式覆盖该参数。

### 快捷脚本

| 脚本 | 用途 |
|------|------|
| `.claude/scripts/excel_read.py` | 读取 Excel 表数据并打印（含表头） |
| `.claude/scripts/excel_schema.py` | 查看 Sheet 列表、单 Sheet 表头与样例 |
| `.claude/scripts/excel_find.py` | 按列条件查询/过滤数据行 |
| `.claude/scripts/excel_add_row.py` | 新增配置行（默认 id 查重，并按 id 由小到大插入正确位置） |
| `.claude/scripts/excel_write.py` | 修改已有单元格（按行列 / 按 ID 单列 / 按 ID 多列） |
| `.claude/scripts/excel_delete_row.py` | 删除配置行（表头受保护，支持 --dry-run） |

```bash
# 查看表结构
python .claude/scripts/excel_schema.py --path "Assets/Data/Excel/excel_creature_info[生物信息].xlsx" \
  --sheet CreatureInfo --sample 2

# 读取
python .claude/scripts/excel_read.py --path "Assets/Data/Excel/excel_creature_info[生物信息].xlsx" --rows 5

# 查询（数值范围/包含/精确）
python .claude/scripts/excel_find.py --path "Assets/Data/Excel/excel_creature_info[生物信息].xlsx" \
  --where id=1001 --col id --col hp

# 新增
python .claude/scripts/excel_add_row.py --path "Assets/Data/Excel/excel_buff_pre_info[buff前置条件信息].xlsx" \
  --set id=999001 --set class_entity=BuffPreEntityForTest --backup

# 修改（按 ID 多列批量）
python .claude/scripts/excel_write.py --path "Assets/Data/Excel/excel_creature_info[生物信息].xlsx" \
  --find-col id --find-id 1001 --set hp=500 --set atk=80 --backup

# 删除
python .claude/scripts/excel_delete_row.py --path "Assets/Data/Excel/excel_buff_pre_info[buff前置条件信息].xlsx" \
  --id 999001 --backup
```

> Python 调用：若 `python` 不在 PATH，使用绝对路径（如 `C:\Users\<USER>\AppData\Local\Programs\Python\Python312\python.exe`）

## 职责范围

### Excel 处理工具
- **openpyxl**（Python）- 直接读写 xlsx 文件（唯一允许的库）
- **ExcelUtil** - Unity 内 Excel 读取与转换工具（C# 静态类，运行时程序集可直接调）：`GetExcelPackage`(EPPlus 读取)、`SetExcelData`(按 id+列名写单元格)、`ExcelToJsonItem`(单文件 Excel→Json 导出静态实现；`string` 重载用默认 JsonText 目录并刷新 AssetDatabase，供 NpcCreateEditorWindow/StoryEditorWindow 等编辑器内工具保存后同步生成 JSON)
- **EPPlus** - Unity Excel 处理库（Assets/FrameWork/Plugins/EPPlus/）。**写文件必须用 `new ExcelPackage(new FileInfo(path))` 模式 + using + `Save()`**（ExcelUtil.SetExcelData 及全部编辑器工具同款）；**严禁 `new FileStream(...) + new ExcelPackage(fs)` 写模式**——本项目 EPPlus 版本下该模式 `Save()` 无异常但文件完全未落盘（mtime/内容均不变，2026-09-30 用 PowerShell 加载同一 DLL 两次实证，是幻化药测试面板"显示保存成功却被 export 覆盖"事故的根因；`ExcelUtil.GetExcelPackage` 的流模式仅用于 `FileAccess.Read` 读取）。对可靠性敏感的写路径建议加写后回读校验（参照 TestTransformPotionGUI.TryWriteExcelOtherDataBatch）
- **ExcelEditorWindow** - Excel 编辑器窗口（导出 JSON，单文件导出 `ExcelToJsonItem(FileInfo)` 转调 ExcelUtil 静态实现；列表区左右分栏：左侧按表名前缀分组的可折叠分类树（`GetCategoryKey` 取 `excel_` 后第一段，如 creature/fight/buff），点击某 Excel 右侧查询列表直接展示该文件，再点或顶部「✖」取消）
  - **主工具栏入口（Unity 6000.3+ MainToolbarElement）**：左侧「Excel处理」下拉（`MainToolbarDropdown`），菜单直接执行「打开窗口 / 导出所有 Json(`QuickExcelToJson`) / 生成所有 Entity(`QuickCreateEntities`)」——快捷操作走 `ExcelToJsonAll`/`CreateEntitiesAll` 静态实现 + `DefaultExcelFolderPath` 等默认路径，不打开窗口。⚠️ 元素 ID `自定义标题/处理 Excel 快捷操作` 不可改——主工具栏按 ID 持久化 displayed 状态，改 ID 会被当新元素默认隐藏（见 memory `reference_unity6000_maintoolbar_element`）
  - **自动化导出/生成路径（Unity MCP）**：无需手点窗口按钮，可通过 Unity MCP 的 `execute_code` 调公共方法完成——`GetWindow<ExcelEditorWindow>(false, null, false)` 拿到窗口实例后依次调 `ExcelToJson()`（等效「所有 Excel 转 Json」）+ `CreateEntities()`（等效「生成所有 Entity」）
  - **列头标记约定**：`[language]`/`[language_1]`/`[language_2]`（多语言 textId 指向，生成 `xxx_language` 属性）与 `[mode_id]`（Mod 配置行 id 指向，纯字段）——带这四种标记的字段在 `CreateEntity` 生成 Bean 时会**自动产出 `CombineModReferenceIds` 重写**（Mod JsonText 行合并时按同一 modId 拼接这些引用字段，0 不拼；int 列生成时 LogWarning 提示改 long），导出 JSON 侧（`ExcelUtil.ExcelToJsonItemForBase`）同步剥离标记。新增 Mod 引用列=列头加标记+重新生成该表 Entity，零代码（详见 editor-extension-system SKILL「Mod 引用列标记约定」、mod-system SKILL「合并机制」）

### 配置表位置
- **原始 Excel**: `Assets/Data/Excel/`
- **导出 JSON**: `Assets/Resources/JsonText/`

### 关键文件

| 文件 | 路径 |
|------|------|
| Excel 读取脚本 | `.claude/scripts/excel_read.py` |
| Excel 写入脚本 | `.claude/scripts/excel_write.py` |
| ExcelUtil (C#) | `Assets/FrameWork/Scripts/Utils/ExcelUtil.cs` |
| ExcelEditorWindow | `Assets/FrameWork/Editor/Base/Window/ExcelEditorWindow.cs` |
| 配置目录 | `Assets/Data/Excel/` |
| 导出目录 | `Assets/Resources/JsonText/` |

---

## 配置表总览

### SSR BUFF 策反死者与震撼到场

- `excel_buff_info` 的 `BuffInfo` 工作表维护两条防守方 SSR 配置（`buff_type=13`、`rarity=4`、`trigger_creature_type=1`）。两条均以 `trigger_value_min=1`、`trigger_value=3` 提供词条生成数值区间。`13001000001` 使用 `BuffEntityConditionalSummonSkeletons` 和 `GameFightLogic_UnderAttack_Dead`，实例数据 `20010001:2001` 指向骷髅战士模板和防守职业。`13001100001` 使用 `BuffEntityConditionalDeploymentKnockback` 和 `GameFightLogic_PutCard`，实例数据 `3` 为前方范围。
- 同 ID 的名称与描述在多语言源表 `BuffInfo` 的 12 个语种中维护。`{Value}` 对应抽到的数值，`{ForwardRange}` 对应震撼到场的前方范围。`BuffInfo.txt` 和 12 份 `Language_BuffInfo_*.txt` 均已同步。
- 两条词条的卡片说明已压缩为各语种短句，编辑限于语言源表和导出行的 `content_1`。名称与数值参数沿用原配置。

### 孕育随机 BUFF 与失败提示（2026-11-15）

- 调整按 `BuffInfo` 源表字段驱动。周期值使用 `trigger_time`，随机恢复率使用 `trigger_value_rate_min` 与 `trigger_value_rate`，计数门槛使用 `pre_info`。死亡治疗的 `class_entity_data` 为半径。死亡税 `13000600001` 的 `class_entity_data=1,10` 表示每次掉落的随机价值闭区间，`trigger_chance=1` 表示必掉。
- `StoreGashaponMachineInfo` 的人类孕育 x1（10001）使用 `300100004` 作为冰法职业解锁选项。孕育失败提示 `2000034` 同步登记在 `excel_ui_text` 和 `excel_language` 的 `UIText` 工作表。
- 本次通过 Unity `ExcelUtil` 定向导出普通表 `BuffInfo`、`StoreGashaponMachineInfo`、`UIText`，并从语言工作簿仅导出 `BuffInfo` 与 `UIText` 两个工作表。3 个普通配置和 24 个语言文件均从源表对照验证。

### 平原道路配色与景深（2026-11-09）
- `FightScene` 工作表的 `40001–40004` 共用 `FightScene_Plain_1.prefab`。白天和白天花海（`40001/40003`）的 `road_color_a`、`road_color_b` 为 `#30481C`、`#57752E`，`road_alpha` 为 `0.28`。夜晚和夜晚花海（`40002/40004`）为 `#243B25`、`#4D6941`，透明度为 `0.29`。四种变体的景深均为原值 `mode:Bokeh&length:180&aperture:12`。对应 `FightScene.txt` 已定向导出。

### 平原提亮与雾效（2026-11-10）
- `40001/40003` 白天及白天花海保持一致：`fog` 为 `#D4F0FF` 线性雾 30–180，`ambient_light` 为 `#A8B6C4`，体积雾为空。`40002/40004` 夜晚及夜晚花海保持一致：`fog` 为 `#101A30` 线性雾 20–60，`ambient_light` 保持 `#AABFE0`，`volumetric_fog` 清空以去除额外散射。对应 `FightScene.txt` 已定向导出并核对目标字段。
- 画质设置新增 UIText `42007`「场景杂物阴影」，12 语言主文本已补齐；`excel_language` 的 UIText 与 `excel_ui_text` 登记表均已加行并导出。

### 平原雨天场地（2026-11-11）

- `FightScene` 新增 `40005`（`DayRain`）、`40006`（`DayFlowerSeaRain`）、`40007`（`NightFlowerSeaRain`），共用 `FightScene_Plain_1.prefab`，`environment_sound` 均为 `2000002`。场地参数见 [平原雨天分支](../skills/fight-scene-integration/SKILL.md#平原雨天分支)。
- `FightTypeConquerInfo` 的 `1000007` 在 `fight_scene_ids` 追加 `40005&40006&40007`。两表分别定向导出 `FightScene.txt` 和 `FightTypeConquerInfo.txt`。

### 荒野峡谷接入（2026-11-09）
- `70001`（白天）和 `70002`（夜晚）共用 `FightScene_WildernessCanyon_1.prefab`，`details` 分别为 `Day` 和 `Night`。两行的道路透明度均为 `0.28`，天空盒旋转均为 `-15,0,0`。
- `70001` 使用 `Skybox_2`、棋盘格 `#7D7253` / `#B4A57B`、环境光 `#8CA1AB` 及线性雾 `#9EB5B3`（42–108）。`70002` 使用 `Skybox_6`、棋盘格 `#5F5960` / `#938879`、环境光 `#879AC0`、线性雾 `#101A30`（30–95）及环境音 `2000001`，体积雾和景深字段留空。
- 世界 1 征服难度 5（`1000005`）的普通关池追加 `70002`，池值为 `10001&20001&70001&40001&10002&20002&40002&70002`。

### 玫瑰宫殿场地（30002）
- `excel_fight_scene` 当时共有 15 条场地配置。`30002`（玫瑰宫殿）使用 `FightScene_Palace_CrimsonCrown_1.prefab`，道路透明度 `0.1`，天空盒 `Skybox_6`，环境光 `#776468`，景深 `mode:Bokeh&length:280&aperture:12`。距离雾和体积雾均留空。
- 世界 1 征服难度 2–10 的 BOSS 池包含玫瑰宫殿。征服决战按难度等概率抽取并冻结。

### 城镇中心广场 BOSS 场地（100001）

- `FightScene` 的 `100001` 使用 `FightScene_TownCenterSquare_1.prefab`、`Assets/FrameWork/Materials/Skybox/TFF_Skybox_Sunset_01A.mat`、天空盒旋转 `0,0,0`、环境光 `#64749D`、道路透明度 `0.26`、线性雾 `#D79B91`（15.8–51）。镜头使用默认移动范围，`depth_of_field` 为 `mode:Bokeh&length:240&aperture:12`。
- `FightTypeConquerInfo` 世界 1 难度 1 固定使用城镇中心广场，难度 2–10 的 BOSS 池也包含该场地。新传送门等概率抽取，已有传送门沿用已冻结的有效场地 ID。

### 翡翠宫殿 BOSS 场地（30004）

- `FightScene` 的 `30004` 使用 `FightScene_Palace_Emerald_1.prefab`、`Skybox_6`、天空盒旋转 `-15,0,0`、环境光 `#776468` 和景深 `mode:Bokeh&length:280&aperture:12`。道路色为 `#E0D4A0` / `#344535`，透明度为 `0.10`。镜头采用默认移动范围，雾和 Details 留空。
- `FightTypeConquerInfo` 世界 1 难度 4–10 的 BOSS 池为 `30001&30002&100001&30004`。新传送门等概率抽取，已有传送门沿用已冻结的有效场地。

### 竞技场接入（2026-11-07）
- `excel_fight_scene` 的 `50001`：`FightScene_Arena_Embervault_1.prefab`，道路透明度 `0.2`，天空盒 `Skybox_6`，环境光 `#C5AD92`，景深 `mode:Bokeh&length:185&aperture:5.6`，镜头限制 `camera_move_limit=z:-4,-1`（X 沿用默认 3~8，实际相机世界 Z=-4~-1）。场景表按 ID 升序排列，首条数据是专用测试场景（`1`，`FightScene_Test.prefab`）。
- `excel_fight_type_challenge_hundred_info` 全部 28 行的 `fight_scene_ids` 统一为字符串 `50001`（普通/真勇士及所有难度），道路仍为 5×10；两表均同步导出 JSON。征服和无尽配置不变。

### 天空石台接入（2026-11-07）
- `excel_fight_scene` 的 `60001`（天空石台）使用 `FightScene_SkywardTerrace_1.prefab`，道路透明度 `0.1`，天空盒 `Skybox_1`，环境光 `#6D7A8F`，景深 `mode:Bokeh&length:210&aperture:14`。
- `excel_fight_type_infinite_info` 的世界 1 难度 2–10 均配置 `fight_scene_id=60001`，正式战斗只由无尽模式选用。普通战斗测试仍可用「测试场景 → [60001] 天空石台」预览。

### 框架系统（FrameWork）

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_audio_info[音频信息_FrameWork].xlsx` | AudioInfo | 227 | id, name_res（含扩展名）, remark, audio_type（0音效/1音乐/2环境音）, volume_scale。音效 1~660037，其中 650001~650004 为议会投票和结果声，660001~660037 为[孕育分段音效](../skills/audio-system/SKILL.md#孕育音效)。音乐 1000001~1200001。环境音从 2000001 起，2000001 为 FightScene 10002 引用的夜晚虫鸣 sound_night_1。 |
| `excel_base_info[基础信息_FrameWork].xlsx` | BaseInfo | 3 | id, content |
| `excel_language[多语言_FrameWork].xlsx` | UIText + 20个子表 | 657(ItemsInfo)、286(UIText，2026-11 新增 505/506 系统界面退出确认、2000033「排序优先级：{0}」、2000034「孕育失败」；2026-10 新增 426「{0}（{1}）」) | id, content_{12种语言: cn/en/jp/kr/tw/de/fr/ru/es/br/pl/tr}（含 content_1_* 详情列的表：BuffInfo、AchievementInfo、CreatureInfo[2026-08新增,生物详情描述/攻击方式说明] 等） |
| `excel_spine_animation_state[骨骼动画枚举_FrameWork].xlsx` | SpineAnimationState | 33 | id, res |
| `excel_ui_text[UI文本_FrameWork].xlsx` | UIText | 233(2026-11 新增 505/506 系统界面退出确认、2000033「排序优先级：{0}」、2000034「孕育失败」) | id, content[language] |

> `excel_language` 包含多 Sheet：UIText / AbyssalBlessingInfo / ItemsType / ItemsInfo / BuffInfo / DoomCouncilInfo / StoreGashaponmachineInfo / GameWorldInfo / CreatureInfo / NpcInfo / CreatureModel / CreatureAttributeTypeInfo / ConversationCouncilorInfo / TitleInfo / NpcRelationshipInfo / DoomCouncilRatingsInfo / RarityInfo / ResearchInfo / AchievementInfo / StoryInfo(故事名) / StoryTalkInfo(故事对话内容)

---

### 生物系统（Creature）

#### 进攻远程 NPC 基础攻击周期（2026-11-15）

- `CreatureInfo` 的 `102001–102003`、`103001–103004`、`103101–103104`、`103107`、`103108` 共 13 条职业配置，覆盖 17 条进攻 NPC（含 BOSS 与召唤物骷髅投手），统一为 `attack_pre_time=2`、`anim_attack_time=0.5`，基础攻速 0 时准备与出手合计 **2.5 秒**。修改准备时间即可调整本周期，`attack_search_time` 是索敌间隔。
- 雷法师的连锁结束等待、大魔导师火/水/冰天降的落地等待仍会额外延长实际出手间隔。骷髅召唤师 `103105` 的基础召唤周期为 `5.5+0.5=6` 秒，各额外技能冷却独立配置。源表与 `CreatureInfo.txt` 保持同步。

哥布林的角色创建池 `6` 和通用外观池 `6000001` 均包含眼睛 `6050001–6050042`、嘴巴 `6060001–6060042`。散件池 `60000001` 收录母版第 1–33 帧有图的 23 件帽子、18 件衣服、23 件裤子，另含第 1–62 帧的全部武器 `61010001–61010062`。套装池 `60000002` 引用 `600001–600015、600017–600023`；其中 `600003–600008` 对应第 11–16 帧，`600009–600015、600017–600021` 对应第 17–33 帧中有装备的 12 帧（第 20、24、27、28 帧为空，第 26 帧装备主件已排除导出）。2026-12-09 移除第 26 帧围裙厨师主件、套装 `600016` 及对应道具/部件/多语言，未排除的袖片仍保留；第 30 帧银桦牧羊人只删除裤腰，其他裤腿分件和原裤装道具保留。2026-12-10 新增 `600022` 哥布林-熊（熊头帽 `60100008`＋熊裤子 `60300004`）与 `600023` 哥布林-蓝巾（蓝色头巾 `60100005`＋蓝裤子 `60300005`），其余套装不变。

史莱姆（模型 `3`）的创建池 `3` 和通用池 `3000001` 包含身体 `3040001` 和 28 种眼睛（`3050001–3050024`、`3050028–3050031`）。散件池 `30000001` 收录 29 件帽子，套装池 `30000002` 收录对应的 29 套单帽套装。道具与 12 语种名称共用 ID，逐帧对应关系见[史莱姆配置](../skills/spine-unity-import/references/configuration.md#史莱姆)。

魅魔（模型 `4`）的创建池 `4` 和通用池 `4000001` 各有 114 个身体选项。散件池 `40000001` 收录 71 件，套装池 `40000002` 收录 19 套。左手镰刀对应部位 90。帧号及旧头饰 ID 例外见[魅魔配置](../skills/spine-unity-import/references/configuration.md#魅魔)。

牛头人（模型 `5`）的创建池 `5` 和通用池 `5000001` 包含眼睛 `5050001–5050030`、牛角 `5070001–5070037`。散件池 `50000001` 对应 116 件道具，套装池 `50000002` 对应 `500001–500020`。逐帧范围和排除规则见[牛头人配置](../skills/spine-unity-import/references/configuration.md#牛头人)。

兽人（模型 `7`）散件池 `70000001` 包含 22 件穿戴和 38 件武器。套装池 `70000002` 引用 `700001–700008`，武器单独抽取。部件、道具和帧号见[兽人配置](../skills/spine-unity-import/references/configuration.md#兽人)。

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_creature_info[生物信息].xlsx` | CreatureInfo | 115 | id, creature_type, creature_layer(生物分层: 空=默认CreatureDef/Att层; 配CreatureDef_Front/CreatureAtt_Front=故意移出敌方物理搜索mask不被攻击[典型:烂泥史莱姆3003走过减速]+Spine Z前移0.1显示在前; 勿当索敌bug扩mask; 只要显示前置勿用此列,走渲染侧sortingOrder), creature_buff, spine_base, attack_mode, attack_search_time, attack_search_back(防守生物转身攻击身后 0否1是: 正面无目标时转身攻击身后,范围同正面; 首用者骷髅战士id=2001; 手写辅助 CreatureInfoBeanPartial.IsAttackSearchBack), charge_attack(冲锋自爆 int: 0=默认站桩, 1=放卡后立即向前冲锋并释放原占位格[isPositionReleased], 遇敌/到路尽头/被打死时原地自爆; 手写辅助 CreatureInfoBeanPartial.IsChargeAttack; 首用者哥布林敢死队id=6003,配套 attack_mode 200001→300002爆炸/attack_search_range 6→0.5[Ray前方触发距离,非伤害范围]/attack_search_time 1→0.1[冲锋索敌节奏]/RCD 300→50), HP/MP/DR/ATK/ASPD/MSPD/MPR/MPF, model_id, unlock_id, name[language], body_size(体型倍率: 空/0=1倍、"0.9,1.1"=区间随机、"1.1"=固定；扭蛋/建号按creatureId创建时随机一次), details[language_1](生物详情描述-攻击方式说明: textId=生物自身id, 文本在 excel_language CreatureInfo 工作表 content_1_* 12语种列; 仅 1001~7004 共30个生物已配, 0/空=详情面板隐藏说明区块, 消费方 UIViewCreatureCardDetails.SetRenmark), show_attribute(展示属性列表 string: 逗号分隔CreatureAttributeTypeEnum枚举值 如1,3,4,6=HP/DR/ATK/ASPD, 空=默认1,3,4,6; 同一配置同时控制详情面板显示项/献祭加点可加项/创建随机加点池; 烂泥·毒液史莱姆3003/3004=4仅攻击力, 守护史莱姆3001=1,3仅HP/DR, 魔王物种行id1-7=4,5,2,11(ATK/MSPD/MP/MPF), 其余全1,3,4,6; 手写辅助 CreatureInfoBeanPartial.GetShowAttributeList), remark （46列） |
| `excel_creature_attribute_type_info[生物属性信息].xlsx` | CreatureAttributeTypeInfo | 12 | id, mark_name, res_name, color_text, name[language] |
| `excel_creature_model[生物模型信息].xlsx` | CreatureModel | 66 | id, res_name, unlock_id, size_spine, ui_show_spine, name[language] |
| `excel_creature_model_info[生物模型详情信息] .xlsx` | CreatureModelInfo | 1021 | id, model_id, show_type, part_type, res_name, color_state。骷髅头部 `2010001`–`2010025` 对应 `Head/Head_1`–`Head/Head_25`（`model_id=2`、`part_type=1`），`2010000` 保留为空头部项。哥布林眼睛 6050001–6050042、嘴巴 6060001–6060042、右手武器外观 6910021–6910024。 |
| `excel_creature_random_info[生物随机信息] .xlsx` | CreatureRandomInfo | 28 | id, random_type(0皮肤池/1装备散件池/2套装池), skin_random_data(皮肤池: CreatureModelInfo id区间串，骷髅角色创建池 `2` 和通用外观池 `2000001` 均为 `2010000-2010025`), equip_random_data(散件池: ItemsInfo id区间串, 7个物种装备池id 10000001~70000001=model_id×10^7+1; 套装池: EquipSuitInfo套装id区间串, 7个物种套装池id 10000002~70000002=model_id×10^7+2[已配给145条npc_type=3议员行]), remark |
| `excel_equip_suit_info[装备套装].xlsx` | EquipSuitInfo | 144 | id(套装id段200001起, 6位, 与装备池8位段错开), creature_model_id(种族模组0=通用), hat/clothes/pants/shoe/nose_ring/finger_ring/weapon(7槽位道具id, 0=空槽), remark(套装名)。一行=一套手动精配组合, 被 CreatureRandomInfo 套装池(random_type=2)引用, NPC equip_random 指向套装池后创建时整套随机(稀有度整套统一roll一次); 现有 200001~200008=骷髅8套(蔚蓝骑士/琥珀战士/魔法/异域/破烂1/破烂2/铁制/深红) |

---

### 战斗系统（Fight / Buff）

勇者自疗新增攻击模块 `500008`，配置 `class_name=AttackModeRegainHPAndDR`、`other_data=regain_self:1`、`damage_add_rate=2`。扩展 `100018` 指向 `500008`，配置 `ext_type=1`、`trigger_scene=1`，实际触发间隔由 NPC 的 `skill_update` 指定。源表对应 `AttackModeInfo`、`AttackModeExtInfo`，运行配置定向同步 `AttackModeInfo.txt`、`AttackModeExtInfo.txt`。

火、水、冰 BOSS 天降攻击 `700001/700002/700005` 的 `AttackModeInfo.visual_name` 分别为 `AttackModeVisual_RangedFireBall_2`、`AttackModeVisual_RangedWaterBall_2`、`AttackModeVisual_RangedIceBall_2`，`prefab_name` 留空。源表与 `AttackModeInfo.txt` 已同步。破风调节入口是对应视觉预制的 `BowShock` 网格和材质。

落地火爆有火星与瞬时闪光，水爆为向上水冠并保留地面范围层。BOSS 雷击 `900004` 的垂直雷柱宽度为原来的 1.5 倍，拉伸长度同步补偿。四系由单系大魔法师与大魔导师共用。

`FightTypeConquerInfo` 世界 1 的难度 1 留空。难度 2–10 的 `enemy_boss_fixed_ids` 填当前档 `enemy_boss_ids` 中比上一档新增的 ID，随源表定向导出到 `FightTypeConquerInfo.txt`。

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_attackmode_info[攻击方式].xlsx` | AttackModeInfo | 72 | id, class_name, prefab_name, visual_name(DSP批量渲染分桶key,空=不走DSP), buff, attack_search_type, collider_size/area, effect_hit/damage, speed_move, sound_start/miss/hit, start_pos_offset, trail_data(拖尾/残影:count残影数&interval采样间隔秒&startAlpha最新档透明度&endAlpha最老档透明度&shrink每档缩放递减步长(档k缩放=max(0,1-shrink*(k+1)),0默认=不缩放)&color染色rgb,需配visual_name,空=无拖尾), child_attack_mode_id, damage_add_rate(伤害加成比例,float,最终伤害=攻击者ATK×该值,0/空=按1倍;自爆史莱姆爆炸300001配50), hit_max(数量上限,int:范围攻击=单次命中数,>0近者优先截断,0/空不限;AttackModeRangedPiercing=穿透数;AttackModeRangedSplit=含本路总发数,2发时随机上/下一有效邻路), remark, visual_data(视觉渲染参数,per-bucket光照控制:&分隔项,:分键值; ambient环境光补偿方式 flat默认=6轴平均均匀/sh=方向性球谐(3D立体模型用), cast投阴影0/1(未配置=跟随游戏设置「弹道阴影」总开关投(默认开), 显式cast:0=单独不投, cast:1与未配置等效), receive收阴影0/1默认0(需设置开启); 空=全部默认; 矿车300041已配 ambient:sh&cast:1&receive:1) （22列）。100002=近战多段攻击(AttackModeMeleeMulti,复制100001改class+other_data配 hit_times:2&hit_interval:0.1,段间隔走GetFightDeltaTime不同帧,首段当帧回调余段静默追加,配给盗贼生物104001 attack_mode)；102001=BOSS技能"向前挥砍攻击前方6格1排"(AttackModeMeleeArea, type24, size"3,1,0.25", hit_max0不限, effect_hit400002, 持盾战士BOSS 1010020001经ext 100001挂载3s)；101006=大剑战士BOSS普攻(克隆101001战之魅魔: type24 size"0.5,1,1" hit_max3 effect_hit400003, 配给生物104101/104103长枪骑士 attack_mode)；101007=勇者专用普攻(2026-09-18新增,克隆101006改: size"1.5,1,1.25"[前方3格×上中下3排=3x3] hit_max0范围内全打, 配给勇者专用生物104104[NPC1041010003,独立于104101] attack_mode)；101008=长枪骑士普攻-本路直线突刺(2026-11新增, class_name=AttackModeMeleeLanceStab:走FightBean.GetDefenseCreatureByRoad数据列表[覆盖CreatureDef_Front/Back层], 命中本路正前方collider_area_size[0]×2=2格内全部目标, size"1,1,0.4", hit_max0, effect_hit400003, sound_start100001/sound_hit200007; 配给creature 104103长枪骑士[普通+BOSS共用], 原101006保留给大剑战士104101禁止修改)；102004=BOSS技能-长枪骑士沿路冲锋(2026-11新增, class_name=AttackModeChargeLanceKnight:沿本路-X冲到x=0.5后抛物线跳回原位, 路径本路目标各一次ATK×1伤害, speed_move=12, other_data=jump_time:0.6&jump_height:1.5&charge_fx:2200001&land_fx:700001(charge_fx=跟随施法者的风线特效独立实例、支持多BOSS同屏，land_fx=跳回落地的地面打击特效 700001=Effect_BodySlam_1 1秒自动销毁), effect_hit=400001, sound_start=100001/sound_hit=200007; 经ext 100015[scene=1]+NPC 1041030001 ai_param=skill_update:100015:5 每5秒释放, 原100004/102002保留给大剑战士/勇者禁止修改)；102002=BOSS技能"向前挥砍攻击前方6格上中下3排"(克隆102001改size"3,1,1.25"[路间距1,Z半宽1.25=本路+上下相邻路], 难度4大剑战士BOSS 1041010001经ext 100004挂载替换原100001)；300031~300035=落雷(AttackModeInstantAreaThunder,深渊馈赠闪电Lv1~5,统一半径2/hit_max0范围内全部命中/other_data=falloff_min:0.2,按距落点距离从中心伤害衰减至0.2倍且保底1,sound_start=420003打击3每道雷发射播1次)；300041=矿车(AttackModeRangedPiercingRoad,深渊馈赠失控的矿车5级共用,沿路穿透碾压+伤害固定不递减+到路尽头销毁,速度10,sound_start=310001(出车音效sound_clean_1,框架0.1s同音去重防同帧多车叠播),sound_hit=420001,visual_data=ambient:sh&cast:1&receive:1)；300081~300085=回弹菱块(AttackModeRangedRebound,深渊馈赠Lv1~5,道路矩形四壁永久反弹,speed_move4.0~8.0(2026-10-07 由 2.0~4.0 翻倍),sound_start=400003(发射音sound_fight_3,每颗发射播放,0.1s同音去重同帧多颗只播一声),sound_hit=420001,回弹音sound_hit_6为代码内HandleWallBounce播放非配置)；300002=爆炸范围攻击-火焰(敢死队)(AttackModeExplosion,复制300001改: collider_area_type=11/collider_area_size=1.5[爆炸伤害半径]/damage_add_rate=1/effect_hit=300002(Effect_Explosion_2,2026-08-18起爆炸两模块300001/300002均改用它,原Effect_Explosion_1已无引用)/sound_hit=420008/sound_miss=100001,配给哥布林敢死队6003冲锋自爆)；600001=引诱(AttackModeLure,改变被攻击者线路,effect_hit=500002粒子/sound_hit=470001)；500001=加血加护甲(AttackModeRegainHPAndDR,4002愈之魅魔,总量先扣除实际回血，剩余按当前护甲缺口补甲[经FightCreatureEntity.RegainHPAndDR串联分配],effect_hit=500001(Effect_Buff_Health_1)/sound_hit=470001；2026-10 盾之魅魔4005与原500002加护甲(AttackModeRegainDR)已删除,AttackModeRegainHP/DR 类保留无配置使用者)；205002/205003=穿透火锥/冰锥-逐击衰减收缩(2026-08-19 起 class_name 由 AttackModeRangedPiercing 改 AttackModeRangedPiercingShrink:初始1.5倍大小,每穿透1个敌人伤害减半保底1+大小缩小当前的1/3,伤害降至1的当次命中后销毁,buff=1000500002:0.25[25%烧伤]/1000100002:0.25[25%冰减速];兽人魔法师7003/7004用,7002兽人投手的205001仍为原 AttackModeRangedPiercing 不受影响)；101003/101004=牛头人法师5003火/5004冰 远程瞬时捶地地刺(2026-08-19 起 class_name 由 AttackModeMeleeArea 改 AttackModeInstantArea:无弹道当帧落点=目标脚下,hit_max5全额[other_data 配 hit_decay:1 覆盖默认0.5减半]+other_data 配 dr_damage_rate:2&hp_damage_rate:0.5 串联破甲[护甲>0双倍只打甲不掉血/破甲后半伤打血/溢出不结转]+buff=1000500002:0.25[25%烧伤]/1000100002:0.25[25%冰缓]同人类法师；生物表 5003/5004 的 attack_search_type 41→0、attack_search_range 6→10 同人类法师)；204004=连射手小兵专用分裂弓箭(2026-11新增,克隆204001改hit_max=2=本路+随机上/下一有效邻路共2发,经ext 100017[scene=2]挂NPC 1020030002,原204001三发仍留Boss与哥布林弓箭手)；205005=强弓手小兵专用穿透(2026-11新增,克隆205001改hit_max=2,经ext 100016[scene=2]挂NPC 1020020002,原205001穿透3仍留Boss与兽人弓箭手)；207001=远程攻击-攻击(人类弓手)(2026-08-22 复制200001改：sound_hit 420011→200008[sound_knife_hit_8]，配给人类-弓箭手102001/人类-强弓手102002/人类-连射手102003，原200001保留给骷髅投手2002等不受影响；同期 205001兽人投手/206001人类弓箭手/204101分裂弓箭子弹道 的 sound_hit 也统一改 200008)；700005=BOSS技能-冰大魔法师天降冰球(2026-09-11 新增,克隆700001火球改: buff=1000700001:0.5[50%冰缓]; 落地特效现为 2000003[Effect_Boom_Ice_Boss_1];2026-09-13 将 DSP 小冰球 `AttackModeVisual_RangedIceBall` 换为大冰球 `AttackModeVisual_RangedIceBall_2`，现行落弹使用此 visual_name,冰大魔法师BOSS 1031030001 经ext 100006挂载5s)；700006=BOSS技能-雷大魔法师三连雷击(2026-09-11 新增时为单次随机落点天降雷电[AttackModeFalluponAreaRandom,effect_hit=900003],2026-09-14 改造: class_name=AttackModeFalluponChainMulti 三连发发射器[自身无伤害无特效,首发当帧+Update按GetFightDeltaTime排程余发,攻击者死亡/实体池复用取消余发]+child_attack_mode_id=800002[BOSS版普攻雷击(2026-09-15 由 800001 拆出:复制普攻800001、初始+连锁特效均换 900004 Effect_Thunder_4,普攻800001仍用900001&900002不受影响),每发实体路径重新取ATK快照]+other_data=hit_times:3&hit_interval:0.25[0.5秒内3发,每发独立随机选全场存活防守生物不含核心],原 collider_area/effect_hit/speed_move/sound/start_pos_offset 已清空,雷大魔法师BOSS 1031040001 经ext 100007挂载5s)；500003=援护护盾-瞬发施法(2026-09-13 新增,AttackModeShieldCast:无弹道无伤害,当帧搜索同阵营3个存活友军[排除自己,2026-10-22 起改为「1个最前排+其余随机」]套伤害转移护盾2000700001,other_data 配 shield_count:3&shield_buff:2000700001,effect_hit=500003[Effect_Buff_Def_1加甲特效播BOSS出手点],sound_start=470001;大盾战士BOSS 1041020001 经ext 100005挂载[ext_type=2 全局技能,固定10s走路也放];2026-10-22 起 104102 creature_buff 已清空[只保留本技能通道],原周期套盾类 BuffEntityPeriodicShieldCast 与 BUFF 2000600001 已彻底删除[代码+配置+多语言]) |
| `excel_attackmode_ext_info[攻击模块扩展信息].xlsx` | AttackModeExtInfo | 18 | id, attack_mode_id(对应AttackModeInfo), ext_type(额外类型:1=BOSS技能), trigger_interval(释放间隔秒,仅 scene=0 生效), trigger_scene(触发场景:0=攻击意图内释放[默认,AIIntentCreatureAttack 额外攻击机制消费],1=释放技能意图[NPC ai_param 的 skill_update 事件全局周期驱动,走路也放,间隔以 ai_param 为准],2=替代普攻[每次出手随机取池中一项,无CD,trigger_interval失效]), remark （6列）。配 NpcInfo.attack_mode_ext 实现"额外攻击/技能"按间隔自动释放(不限于BOSS)；现有 100001=持盾战士BOSS前方1排挥砍(→102001,3s)、100002/100003=火/水大魔法师天降(→700001/700002,5s)、100004=大剑战士BOSS/勇者前方上中下3排挥砍(→102002,3s)、100005=大盾战士BOSS援护护盾(→500003,scene=1,大盾NPC ai_param=skill_update:100005:10 固定10s走路也放)、100006=冰大魔法师天降冰球(→700005,5s)、100007=雷大魔法师三连雷击(→700006,5s)、100015=长枪骑士沿路冲锋+跳回(→102004,scene=1,NPC 1041030001 ai_param=skill_update:100015:5 固定5秒走路也放,2026-11新增)、100016=强弓手小兵贯穿2(→205005,scene=2,NPC 1020020002)、100017=连射手小兵随机双路分裂(→204004,scene=2,NPC 1020030002) |
| `excel_buff_info[buff信息].xlsx` | BuffInfo | 144 | id, buff_type, rarity, class_entity/events/data, trigger_value/chance/num/time/effect, name[language] （25列）。2000100001=闪避50%(哥布林刺客6001用)/2000100002=闪避25%(人类-盗贼104001、大剑战士-勇者104104用,2026-10-13新增)/2000700001=伤害转移护盾(class_entity_data=泡泡特效,半径,伤害转移比例[0~1,省略=1全额改道;现配0.5=护盾只承受一半]) |
| `excel_buff_pre_info[buff前置条件信息].xlsx` | BuffPreInfo | 6 | id, class_entity |
| `excel_fight_scene[战斗场景].xlsx` | FightScene | 38 | id, name_res, road_color_a/b, road_alpha(道路透明度0~1,空/0默认0.5;注意道路shader的表面Alpha仅取材质 _Alpha 浮点、与 road_color 的 alpha 通道无关;解析 FightSceneBeanPartial.GetRoadAlpha,由 WorldHandler.LoadFightScene 经 MaterialPropertyBlock 按场景设置;宫殿30001/30002/30004和天空石台60001=0.1,城镇中心广场100001和城堡市集110001=0.26,竞技场50001=0.2,荒野峡谷70001/70002=0.28，其它场地按各行配置), skybox_mat, skybox_rotate, fog, volumetric_fog(体积雾配置: `Distance:48&Density:0.06&Tint:#B8CCFF&Scattering:0.05&Anisotropy:0.5&Attenuation:96&BaseHeight:0&MaxHeight:12&MainLight:1&AdditionalLight:1`,留空时使用 Volume 堆栈的默认效果；单独关闭某场地体积雾用 `Density:0`，缺省键回退默认值(与SetVolumetricFog参数默认一致),MainLight/AdditionalLight配1=强制开0=强制关缺省=不动profile;解析 FightSceneBeanPartial.HasVolumetricFog/GetVolumetricFogParams→VolumetricFogParamsBean,由 WorldHandler.LoadFightScene 进场开启、下次任意场景 InitData 统一关闭兜底;夜晚树林10002已配贴地薄雾0~12高+压低主光散射0.05防夜晚穿帮+双灯贡献开做月光柱), ambient_light(全局环境光颜色hex,如#364863;空=不修改,夜晚场景配暗蓝色,解决受光粒子(草等)夜晚不吃方向光变暗的问题;由 WorldHandler.LoadFightScene 进场设置、卸载时还原缓存原值), details(场景细节预制：配值则场景根 Details 节点下同名子预制显示、其它子预制隐藏；空则整个 Details 节点隐藏；由 WorldHandler.LoadFightScene 处理), environment_sound(环境音 AudioInfo 表 id,空/0=不播放;WorldHandler.LoadFightScene 进场 PlayEnvironment 循环播、UnLoadScene(Fight) StopEnvironment), depth_of_field(战斗景深，由 FightSceneBeanPartial 解析，VolumeHandler.InitData(Fight) 选择模式，WorldHandler.LoadFightScene 应用 Gaussian 的距离与半径。空值沿用 Bokeh/180/12，mode:Off 关闭景深。Bokeh 读取 length 和 aperture，焦距示例 mode:Bokeh&length:130&aperture:12，对焦距离取战斗相机跟随距离。Gaussian 用 start、end 指定从清晰到最大虚化的相机深度范围（米），radius 指定最大模糊半径。三项须完整，使用小数点，且满足 0≤start<end、0.5≤radius≤1.5，否则沿用运行时 Profile 原值。椰影沙滩 140001/140002 均配 mode:Gaussian&start:18&end:65&radius:0.8。沙漠 20001/20002 和平原 40001~40004 显式配 Bokeh/180/12), camera_move_limit(实际相机世界X/Z移动范围,string: `x:min,max&z:min,max`，两轴可按需省略；空轴默认X=3~8、Z=-4.5~-1；解析 FightSceneBeanPartial.GetCameraMoveLimit，由 ControlForGameFight.ClampCameraTargetPosition 按CMFollow偏移换算锚点；竞技场50001=z:-4,-1), remark。id 编号约定：场景按主题使用万位段，同主题的不同场地可在段内顺排（10001=树林/20001=沙漠/30001=地下宫殿(室内光照方案：Skybox_6 夜 + 环境光 #3F3630 + 近暗雾 #241F22 Start10/End30 + 暖色体积雾 Tint#9A8570/Density0.04/双灯贡献开 + details=Indoor；prefab Details/Indoor 下含 4 盏柱间点光(x±1.5/12.5,z-2/9,y3,#FF9A50/range7/int0.9/无影)与 2 盏火盆点光(x0/11,z17.5,y1.5,#FF8840/range9/int1.3/无影)，方向光压至 0.4 强度/0.35 阴影消方向性，2026-08 由室外光照改室内)，30002=玫瑰宫殿、30004=翡翠宫殿BOSS、40001=平原、50001=Embervault竞技场、60001=天空石台、70001=荒野峡谷、80001–80004=海龙号甲板（普通测试用的晴昼 Day、晴夜 Night、昼雨 DayRain、夜雨 NightRain，四种天气各用海龙号专用天空盒，两个雨天的环境音为 2000002）、100001=城镇中心广场BOSS、110001=城堡市集、120001–120004=高地城墙（城堡市集和高地城墙用于普通战斗测试）），段内也可编排子场景变体（如 10002=树林夜晚、10003=树林白天下雨(DayRain)、10004=树林黑夜下雨(NightRain)、20002=沙漠夜晚(沙漠预制 Details/Day 含白天平行光+热浪、Details/Night 含冷色月光+MoonShaft 月光柱)，雨天变体天空盒用 Skybox_4 阴天/Skybox_6 夜，雾更近更闷，环境光压暗）；40001~40004=平原（预制 Details 子场景 Day/Night/DayFlowerSea/NightFlowerSea 四变体，白天用 Skybox_3、花海白天雾偏淡紫 #F2E8FB，夜晚两个变体同树林夜晚配置：Skybox_6+体积雾月光柱+环境光 #AABFE0+虫鸣 2000001；Day 和 DayFlowerSea 方向光均为强度 0.99、色温 6500 K）；70001/70002=荒野峡谷白天/夜晚（共用预制，`details` 为 `Day`/`Night`）；80001=[海龙号甲板](../skills/fight-scene-integration/SKILL.md#海龙号甲板普通测试场地)，普通测试场地、道路透明度 0.17、镜头限位 `x:5.25,7.5&z:-5.5,-3.5`、专用海雾天空（旋转 `0,0,0`）、线性雾 40–210 米、雾色 `#94B9CE`，使用 `volumetric_fog=Density:0` 覆盖默认体积雾，景深 Bokeh/168/18；高地四行共用 `FightScene_HighlandRampart_1.prefab`，`120001` 白天使用 `details=Day` 和专用晨空，`120002` 夜晚使用 `Night`、`Skybox_6` 和虫鸣 `2000001`，`120003` 白天下雨使用 `DayRain` 和 `Skybox_4`，`120004` 夜晚下雨使用 `NightRain` 和 `Skybox_6`。两种雨天均使用雨声 `2000002`，场景火焰熄灭；130001/130002=[纸城堡剧场白天和夜晚](../skills/fight-scene-integration/SKILL.md#纸城堡剧场普通测试场地)，共用战斗预制体，`details` 分别为 `Day`、`Night`，供普通战斗场景测试选择；150001=[南极浮冰](../skills/fight-scene-integration/SKILL.md#南极浮冰普通测试场地)，供普通战斗场景测试选择，景深为 `mode:Bokeh&length:180&aperture:14`，焦点跟随战斗相机；160001=[暮光沼泽](../skills/fight-scene-integration/SKILL.md#暮光沼泽普通测试场地)，供普通战斗场景测试选择，使用专属天空盒和镜头范围 `x:5.5,8&z:-5,-2.3`，线性距离雾为 `#849E9E`、12.5–108 米，远景景深为 `mode:Gaussian&start:12.8&end:51&radius:1.3`。170001=圣战余烬，`name_res` 为 `EditorTests/FightScene_HolyWarAftermath_1.prefab`，供编辑器内的战斗场景测试选择。线性灰雾 `#797B86` 覆盖 15–145 米，高斯景深从 12.5 米到 44 米、最大半径 1.15。1=专用测试场景（`FightScene_Test.prefab`），单独编号 |
| `excel_fight_type_conquer_info[战斗-征服模式].xlsx` | FightTypeConquerInfo | 10 | id, world_id, level, fight_scene_ids（按世界和难度配置，世界 1 难度 7 的普通关池含树林雨天 `10003/10004` 与平原雨天 `40005–40007`）, fight_scene_boss_ids（世界 1 难度 1 为 `100001`，2 为 `30002&100001`，3 为 `30001&30002&100001`，4–10 为 `30001&30002&100001&30004`）, enemy_ids, enemy_boss_ids, fight/road 参数, drop_crystal, reward_crystal(**string**: 单值"200"固定 或 区间"100-200"随机, 与其它区间字段同格式, 解析见 FightTypeConquerInfoBeanPartial.GetRandomRewardCrystal), reward_reputation(通关声望奖励), `enemy_boss_fixed_ids`（第 28 列，`string`，用 `&` 分隔有效的 `NpcInfo.id`。每档从去重后的候选中随机固定一只，留空沿用原随机规则） （28列） |
| `excel_fight_type_challenge_hundred_info[战斗-挑战100勇士].xlsx` | FightTypeChallengeHundredInfo | 28 | id, enemy_ids(进攻敌人npcInfoId池,生成100只怪每只独立随机), difficulty_levels(可抽中难度列表:世界最高已解锁难度在列才可抽中本行), challenge_type(0普通/1BOSS通关宝箱翻倍:装备件数x2/魔晶数量x2), attack_intensity_baserate(强度倍率,0/空按1,本模式强度自配不叠加议会强度议案), attack_show_time(进攻总时间秒,100只怪分桶均匀随机排布), road_num/road_length("x"单值或"x-y"区间), fight_scene_ids(随机其一), drop_crystal, reward_crystal(每档"x"或"x-y"区间随机,每箱), reward_equip_rarity, reward_exp(通关经验,阵容每只), reward_reputation(通关声望奖励,逐难度对齐,受研究 ChallengeHundredReputationReward(100200011) 门控,当前值=难度等级), remark （15列）。⚠️ 本表多值列统一用","分隔(征服表用"&",两表各自独立)；强度倍率/击杀掉晶/每箱魔晶/装备稀有度/通关经验/通关声望为逐难度对齐字段(string 列:单值=全难度共用,或与难度列表等长逗号分隔按冻结难度取档)。一行=一个挑战配置(当前28行=征服全部进攻敌人14普通+14BOSS,难度=征服出场难度,数值随征服同难度档,BOSS经验取 reward_exp_boss)；Bean 扩展 FightTypeChallengeHundredInfoBeanPartial(GetEnemyIdList/GetRandomRow/GetIntensityRate(difficulty)/IsBossChallenge 等),消费方 GameWorldInfoRandomBean.SetRandomDataForChallengeHundred / FightBeanForChallengeHundred / RewardSelectBean.CreateRewardListForChallengeHundred / FightCreatureEntity.DropCrystal |
| `excel_fight_type_infinite_info[战斗-无尽模式].xlsx` | FightTypeInfiniteInfo | 9 | id, world_id, level（难度 2–10）, round_intensity_addrate（第 N 轮以同难度征服强度为基准乘以该值的 N−1 次方，配置 1 表示无递增）, remark, fight_scene_id（long，引用 FightScene.id，0 或留空时回退同难度征服 BOSS 场地）。世界 1 难度 2–10（ID `1000102`–`1000110`）均填 `60001` 天空石台。`FightBeanForInfinite.InitData` 在进场时优先读取无尽场地配置，已生成的传送门也使用当前配置。道路、出怪、时长和击杀掉晶继续复用同难度征服行。对应的 `FightTypeInfiniteInfoBean.cs` 由 Excel 生成，`FightTypeInfiniteInfoBeanPartial.cs` 提供 `GetRoundIntensityRate`、`GetItemData(worldId, level)` 和 `GetMaxLevel`。源表导出到 `Assets/Resources/JsonText/FightTypeInfiniteInfo.txt`，战斗模式编辑器的 `FightModeEditorTabInfinite` 可编辑场地。 |

---

### 道具系统（Item）

哥布林右手武器道具 `61010001–61010062` 依次引用部件 `6910001–6910062`。第 25–28 帧为弓，第 29–32 帧为爆炸物，第 33–36 帧为法杖，第 37–62 帧为单手剑。道具名称在多语言源表的 ItemsInfo 工作表按同一道具 ID 登记。

哥布林刺客（`CreatureInfo.id=6001`）的 `equip_items_weapon_type=2`，与默认武器及三叉戟（`61010010`）等单手剑的 `ItemsInfo.item_weapon_type` 一致。创建角色用的哥布林（`id=6`）没有武器槽。排查装备资格时应核对具体职业的槽位和武器子类型。

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_items_info[道具信息].xlsx` | ItemsInfo | 657 | id, item_type, item_weapon_type, num_max, creature_model_id, creature_model_info_id, icon_res, attack_mode_data, name[language], reward_rarity, source, use_sound （15列；2026-09-21 新增 `source` 列=道具来源白名单[string,逗号分隔 ItemSourceEnum 枚举值,空=默认来源,1=征服模式奖励]；2026-10-26 新增 `use_sound` 列=道具使用音效[long,音频表 AudioInfo 的 id,0或空=不播放,在「确认使用并生效」时播放]，主工程 24 条消耗品药水[200001 魔汁/200003 幻原药/200004~200025 GM 成长药水,item_type 11/19/91~94]均配 470001=sound_medicine_1；Mod 幻化药源表在外部 Mod 项目、未配该列故不响）。200001=魔汁(item_type=11 新类型 Juice 消耗品[仅枚举,ItemsType 表无对应行],num_max=1 不堆叠每瓶经验独立,creature_model_id=0,icon_res=`Item_Juicer_1`[无图集后缀,走默认 Items 图集 AtlasForItems——该图集按 Textures/Items 文件夹整包,Item_Juicer_1.png 自动入内],榨汁产物:对魔物使用增加经验,经验值存 ItemBean.juicerExp 实例字段)；~~200002=幻化药~~**已删除**（2026-09-21：幻化药道具改由 Mod 全量提供[AeonsEchoSpine 341 个,均配 source="1" 可经征服模式奖励获取],内置行与 `ItemIdEnum.TransformPotion` 枚举同步移除,图标 `Item_Potion_1` 资源保留供 Mod 复用）；200003=幻原药(item_type=19 RestorePotion 消耗品,icon_res=`Item_Potion_2`,other_data 无需配置[清除只判 transformItemId==0 不读配置,Mod 移除后残留 id 仍可清],清除幻化恢复原本形象,所有生物含魔王可用)；200004~200025=GM 成长药水（升级：200004=+1、200008~200016=+2~+10，item_type=91；降级：200005=-1、200017~200025=-2~-10，item_type=92；升阶200006/降阶200007，item_type=93/94；多级档位写 `other_data=level_delta:N`，num_max=999，升级图标 `Item_Potion_LevelUp_01` 至 `Item_Potion_LevelUp_10`（翡翠绿逐档加深），降级图标 `Item_Potion_LevelDown_01` 至 `Item_Potion_LevelDown_10`（朱红逐档加深），升阶图标 `Item_Potion_RarityUp`（金色），降阶图标 `Item_Potion_RarityDown`（钴蓝），仅普通魔物可用，2026-10 新增） |
| `excel_items_type[道具类型].xlsx` | ItemsType | 10 | id, icon_res, name[language] |

---

### NPC 与议会系统（NPC / DoomCouncil）

`NpcInfo` 的 AB 列 `valid` 为 `int`。`1` 有效，`0` 停用。四位简中固定议员 `2000000001`–`2000000004` 为 `0`，其余 179 行为 `1`。导出保留停用行，生成的 `NpcInfoCfg` 在运行时按列表和 ID 查询统一过滤。Excel 新增行应填 `1`（空白数值导出为 `0`），旧版 JSON 缺少字段时由 `NpcInfoBean` 默认启用。

大魔导师（NPC `1031010002`）在 `NpcInfo` 中配置基础生命 `HP=500` 和基础攻击力 `ATK=15`，并同步到 `NpcInfo.txt`。

勇者（NPC `1041010003`）的基础护甲为 `DR=1000`。`attack_mode_ext=100004,100018` 保留范围挥砍并增加自疗，`ai_param=skill_update:100018:10` 配置 10 秒间隔。世界难度倍率仍统一作用于生命、护甲及攻击力。源表与 `NpcInfo.txt` 同步。

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_npc_info[NPC信息].xlsx` | NpcInfo | 183 | id, creature_id, npc_type, level, HP/MP/DR/ATK/ASPD/MSPD/attack_search_range(149条npc_type=2/3议员行已于2026-10-31统一复制进攻NPC 1010010001的基础属性), skin_data, creature_random_id(随机皮肤池: 按生物 model_id 配 `model_id×10^6+1`=1000001~7000001，禁止跨物种共用；145条npc_type=3随机议员行已按此映射修正), skin_color_data(皮肤固定颜色: `部位类型int,r,g,b,a&...` 如 `3,255,255,255,255`=Hair白色，rgba取0~255、部位类型见CreatureSkinTypeEnum、空=创建时随机染色), equip_item_ids, equip_random(随机装备: `池ID,稀有度1,稀有度2...` 如 `10000001,N,R`，池=CreatureRandomInfo的散件池type1/套装池type2，稀有度按RarityEnum枚举名、多个等概率抽、重复写加权、空=不随机；145条npc_type=3议员行已按评级配N~SSR), councilor_ratings, title_data, name[language], body_size(体型倍率: 空/0=1倍、"0.9,1.1"=区间随机、"1.1"=固定), attack_mode_ext(额外攻击/替代普攻:逗号分隔的AttackModeExtInfo id,非空即启用;触发场景由 ext 的 trigger_scene 列决定:0=攻击意图内释放,1=释放技能意图,2=替代普攻), ai_param(AI参数:`&`分隔多项,每项 `类型:参数...`;当前类型 `skill_update:技能extId:间隔秒`=注册AI Update事件每N秒触发指定技能[该技能须配 trigger_scene=1],多技能可并存,间隔以本参数为准;如 `skill_update:100005:10`;运行时由 AICreatureEntityForUpdateEvent(partial).InitUpdateEvents 解析注册,解析走 NpcInfoBeanPartial.GetListAIParamUpdateEvent[返回通用 AIParamUpdateEventBean:eventType+listParam]), remark, region(地区限制: 空=不限语言、语言代码如 `cn` 或 `cn,en`=仅这些语言下出现，多个英文逗号分隔，代码见LanguageEnum；目前仅终焉议会议员生成过滤生效), rarity(生物稀有度: 空/0=N、按RarityEnum枚举值1=N~6=L；配置后创建NPC生物时写入 CreatureBean.rarity，仅设置稀有度不授稀有度BUFF；145条npc_type=3随机议员行已按评级填充：评级1-2→N、3-4→R、5→SR，4条npc_type=2固定议员行配SSR), icon_res(头像图片: UI图集sprite名、支持「名,图集」后缀强制指定图集、空=用spine形象展示；无spine资源的NPC配置此字段，对话界面 UIGameConversation 据此走静态头像模式；当前仅监视之塔 id=10001 新手引导NPC 配 ui_npc_10001，该NPC creature_id=0无生物资源仅对话使用), `attack_search_creature_fight_type`（int，空/0 继承生物配置，1 搜索防守方，2 搜索进攻方。4 条固定议员和 145 条随机议员填 1，其余留空） （28列） |
| `excel_npc_relationship_info[NPC关系信息].xlsx` | NpcRelationshipInfo | 7 | id, icon_res, name[language], relationship_min/max, relationship_type |
| `excel_doom_council_info[终焉议会信息].xlsx` | DoomCouncilInfo | 13 | id, success_rate, cost_reputation/crystal, class_entity_name/data, unlock_id, name[language] （11列） |
| `excel_doom_council_ratings_info[终焉议会议员等级信息].xlsx` | DoomCouncilRatingsInfo | 12 | id, icon_res, vote, name[language] |
| `excel_conversation_councilor_info[对话-议员].xlsx` | ConversationCouncilorInfo | 33 | id, relationship, content[language] |

---

### 游戏世界与进程系统

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_abyssal_blessing_info[深渊馈赠信息].xlsx` | AbyssalBlessingInfo | 18 | id, icon_res, parent_id, level, buff_ids, name[language], details[language], remark, valid(0无效1有效,生成器据此过滤), max_count(一局最多获得次数,0=不限,仅 level<=0 生效) |
| `excel_effect_info[粒子信息].xlsx` | EffectInfo | 36 | id, res_name, show_type, show_time, float/int/long/vector3/vector4_data, remark。2200001=长枪骑士冲锋风特效(Effect_ChargeWind_1,2026-11 由 Effect_Weather_Windlines_3 复制并加 EffectBase,已入 Addressables「Effect」组,`moveWithTransform=0` World 模拟；由 AttackModeChargeLanceKnight 以独立实例跟随施法者，不用全局单例)；2000001/2000002=火/水爆发(Effect_Boom_Fire_2/Water_2,原名 Effect_Burst_Fire_1/Water_1 于 2026-08-24 改名,火/水大魔法师BOSS技能 700001/700002 的 effect_hit 由 800001 火锥迁入;PS Burst 新粒子走全局单例通道,float/vector3 留空,位置由 ShowEnduringSingletonEffect 直接落点)；2000003=冰爆 BOSS 版 (Effect_Boom_Ice_Boss_1，供攻击 700005，单独登记 Addressables Effect，复用 VFX_Boom_2 图；LifeTime=0.6、BoomSize=1.4×{Size}，WaveSize/SmokeSize/StartPosition 与常规冰爆一致)；900004=落雷-BOSS(Effect_Thunder_4,2026-09-15 新增:雷大魔法师BOSS技能 700006 的子雷 800002 之 effect_hit 初始+连锁均用它,show_type=1/show_time空 照 2000001/2000002 BOSS技能击中先例,全局单例通道)；500004=护罩穹顶罩体资源(Effect_ShieldBubble_1:mesh+shader 视图非粒子,框架层通用组件 EffectShieldBubble[不继承 EffectBase]驱动碎裂/闪白/溶解;材质在游戏层 LoadResources/Materials/Effect/Mat_ShieldBubble_1.mat;预留备用) |
| `excel_game_world_info[游戏世界信息].xlsx` | GameWorldInfo | 4 | id, icon_res, unlock_id, unlock_id_infinite/conquer_difficulty_level/quick_attack/speed2/speed0/**challenge_hundred**(2026-10 新增,100勇士难度起始ID), map_pos, name[language] |
| `excel_level_info[等级信息].xlsx` | LevelInfo | 11(0~10级) | id, level_exp(历史遗留 string 类型,用的地方 long.Parse), sacrifice_num, attribute_point(升级获得加点数,当前全等级配置5), CMP_rate(魔力召唤增加倍率,按等级递增), level_color(等级字体颜色,1~10级渐进色), juicer_exp(榨汁经验:被榨汁时按等级贡献的经验值,long,各行=本行 level_exp×100%;榨汁结算按投入魔物等级汇总产出魔汁道具) （7列）。⚠️ 含 id=0 兜底行:level_exp/sacrifice_num/attribute_point=0(实际不会被读到,升级读的是 level+1 行),CMP_rate=0/level_color=#FFFFFF(与原有 null 兜底行为一致),juicer_exp=20(=1级 level_exp 的20%) |
| `excel_rarity_info[稀有度].xlsx` | RarityInfo | 7 | id(N=1~L=6,另含魔王专属 id=999 标记值), ui_board_color(主/暗色渐变对), ui_board_other_color, ui_board_color_item(道具单色), buff_color, item_add_relationship(固定议员长期好感), name[language](引用 excel_language RarityInfo), CMP_rate(魔力召唤增加倍率,N=0依次+0.5;魔王档置0), equip_attribute_add, ascend_time(进阶所需秒,0=满级不可进阶), gashapon_rate(孕育命中基础概率%,2026-10 新增: R=25/SR=20/SSR=15/N·UR·L=10/魔王档=0, 抽蛋命中率=此值+概率研究等级), remark, `item_add_councilor_attitude`（M 列，整数百分点，每次送礼增加的本场赞成概率。N/R/SR/SSR/UR/L 为 10/20/30/40/50/60，魔王卡面标记行 999 为 0） |
| `excel_research_info[研究信息].xlsx` | ResearchInfo | 262 | id, research_type, icon_res, level_max, position_x/y, unlock_id, pre_unlock_ids, pre_data, pay_crystal, name[language], details[language](2026-10 新增,详情描述语言id,0=无详情,详情条目在语言表 ResearchInfo 工作表 900000001~900000023 号段), remark；2026-10 新增 100勇士难度研究 100310160~100310168；2026-10-26 新增魔汁机加魔晶研究 100600003(pay_crystal="5000*1"，details=900000023) |
| `excel_title_info[称号信息].xlsx` | TitleInfo | 15 | id, name[language] |
| `excel_unlock_info[解锁信息].xlsx` | UnlockInfo | 287 | id, unlock_type |

---

### 商店系统（Store）

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_store_gashaponmachine_info[商店-扭蛋机].xlsx` | StoreGashaponMachineInfo | 108 | id, creature_ids, buy_num, pay_crystal, icon_res, pre_unlock_ids, name[language] |

---

### 故事演出系统（Story）

| 文件名 | Sheet | 数据行 | 主要列 |
|--------|-------|--------|--------|
| `excel_story_info[故事信息].xlsx` | StoryInfo | - | id, name[language], trigger_type(1引导 2剧情预留), scene_type(1基地 2战斗 3议会), trigger_condition(1首次进基地 2首次进战斗(下方卡片出现动画播完) 3首次掉魔晶), priority, is_once, valid, remark。故事演出主表 |
| `excel_story_details_info[故事详情信息].xlsx` | StoryDetailsInfo | - | id(约定=story_id*1000+step_order), story_id, step_order, step_type(1对话 2镜头移动 3等待 4特效 5音效 6淡入淡出 7UI处理[param_1=隐藏UI名&分隔 param_2=显示UI名&分隔]), is_async, param_1~4, remark。演出步骤表 |
| `excel_story_talk_info[故事对话信息].xlsx` | StoryTalkInfo | - | id, story_id(所属故事,0=通用,编辑器按此过滤对话下拉), npc_id(0=旁白), content[language], remark。故事对话表，textId 约定=业务行 id |

---

## 约束

- 读写 xlsx 必须使用 openpyxl，编码 UTF-8
- **新增数据必须按 id 由小到大排序插入**：新增配置行时不要直接追加到表格末尾，而要根据 id 大小插入到中间对应位置，保证整张表的 id 始终保持升序。`excel_add_row.py` 已默认按 id 排序插入（新 id 比所有现有 id 都大时才落到末尾）；除非特殊需求，禁止使用 `--append` 强制追加打乱排序。
- 写入前使用 `--backup` 参数备份原文件
- 配置表为统一 3 行表头规范（列名/类型/中文说明），数据从第 4 行开始；脚本默认 `--header-rows 3`
- 配置表修改后必须通过 ExcelEditorWindow 导出 JSON
- 导出的 JSON 文件编码为 UTF-8
- 新增配置表需在编辑器工具中注册
- 多语言文本通过 `excel_language[多语言_FrameWork].xlsx` 统一管理，各表的 `name[language]`、`content[language]` 列均引用该表
- `*InfoBean.cs` 和 `*Bean.cs` 是自动生成的，禁止直接修改
- **`valid` 有效性列约定（生成器内置过滤）**：任意配置表只要含名为 `valid` 的列（int，`0`=无效/`1`=有效），`ExcelEditorWindow.CreateEntity` 生成的 `Cfg` 会自动加 `valid!=0` 过滤——`GetAllArrayData` 过滤数组、`GetItemData` 改走 `GetAllArrayData`，valid==0 的行运行时彻底不存在。⚠️ 给某表新增 `valid` 列后必须把现有每行填 `1` 并重新导出，否则该表全部数据被当无效丢弃（JSON int 缺省 0）。当前已启用：`AbyssalBlessingInfo`。详见 editor-extension-system SKILL。
- **新增配置表的导出顺序（已知坑）**：`ExcelEditorWindow`「导出 Json」按 **表名+Bean 反射取类型**（`Assembly.Load("Assembly-CSharp").GetType(sheet+"Bean")`），新表必须**先「生成 Entity」并让 Unity 完成编译后再「导出 Json」**，否则该表被跳过（日志输出「未找到对应的实体类」）。首例：`excel_fight_type_challenge_hundred_info`（FightTypeChallengeHundredInfo）。
- PowerShell 操作含中文/方括号的文件路径时使用 `Copy-Item -LiteralPath` / `Remove-Item -LiteralPath` 避免方括号被解析为通配符
