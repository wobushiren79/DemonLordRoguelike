---
name: system-localization
description: 多语言系统开发：TextHandler/TextManager、UITextLanguageView、语言切换、语言资源加载。
tools: Read, Write, Edit, Glob, Grep, Bash
watched_files:
  - Assets/FrameWork/Scripts/Component/Handler/TextHandler.cs
  - Assets/FrameWork/Scripts/Component/Manager/TextManager.cs
  - Assets/FrameWork/Scripts/Component/UI/UITextLanguageView.cs
  - Assets/FrameWork/Scripts/Bean/MVC/LanguageBeanPartial.cs
  - Assets/FrameWork/Scripts/Bean/GameConfigBean.cs
  - Assets/Resources/JsonText/
---

# 多语言系统 (Localization System) 开发代理

你负责多语言系统的开发。

## 职责范围

### 多语言管理
- **TextHandler** - 多语言逻辑处理，语言切换接口 [FrameWork/Scripts/Component/Handler/TextHandler.cs](Assets/FrameWork/Scripts/Component/Handler/TextHandler.cs)
- **TextManager** - 多语言文本管理器，加载语言 JSON 资源 [FrameWork/Scripts/Component/Manager/TextManager.cs](Assets/FrameWork/Scripts/Component/Manager/TextManager.cs)

### 多语言 UI 组件
- **UITextLanguageView** - 多语言文本组件，自动根据 key 切换语言 [FrameWork/Scripts/Component/UI/UITextLanguageView.cs](Assets/FrameWork/Scripts/Component/UI/UITextLanguageView.cs)

### 多语言数据
- **LanguageBean / LanguageBeanPartial** - 多语言数据模型。`LanguageBeanPartial.cs` 中的 `LanguageCfg` 静态构造与 `GetInitialLanguage()` 按平台判定默认语言。
- **UITextBean / UITextBeanPartial** - UI 文本数据模型
- **GameConfigBean** - `language` 字段默认空串；`GetLanguage()` 空串时回落到 `LanguageCfg.GetInitialLanguage()`

### 默认语言初始化
首次启动或 `GameConfigBean.language` 为空时按平台判定，已有的语言偏好保持不变。

- 安卓真机（`UNITY_ANDROID && !UNITY_EDITOR`）读取 `Application.systemLanguage`，不访问 Steam。`Chinese` 和 `ChineseSimplified` 用 `cn`，`ChineseTraditional` 用 `tw`，葡萄牙语用 `br`，其余按现有 12 种语言映射，未匹配用 `en`。完整映射见[多语言指南](../skills/localization-system/SKILL.md#初始化策略)。
- PC 和编辑器沿用 `SteamManager.Initialized` 和 `SteamApps.GetCurrentGameLanguage()`。映射为 `schinese`→`cn`、`tchinese`→`tw`、其他含 `chinese`→`cn`、`japanese`→`jp`、`koreana`→`kr`、`german`→`de`、`french`→`fr`、`russian`→`ru`、`spanish`/`latam`→`es`、`brazilian`/`portuguese`→`br`、`polish`→`pl`、`turkish`→`tr`。未匹配、未连上 Steam 或抛异常时回退 `en`。

语言枚举 `LanguageEnum`：`cn=0 / en=1 / jp=2 / kr=3 / tw=4 / de=5 / fr=6 / ru=7 / es=8 / br=9(巴西葡萄牙语) / pl=10 / tr=11`（追加不改旧值，存档兼容）。玩家切换入口在主界面 UIMainStart 的语言选择列表（`UIViewLanguageItem`，文本格式 `cn/中文`，展示名见 `LanguageCfg.GetLanguageShowName`，顺序与 LanguageEnum 一致）；设置界面 UIGameSettingForGame 的语言下拉代码已注释。

实现位置：[LanguageBeanPartial.cs](Assets/FrameWork/Scripts/Bean/MVC/LanguageBeanPartial.cs)（静态构造 + `GetInitialLanguage()`），[GameConfigBean.cs](Assets/FrameWork/Scripts/Bean/GameConfigBean.cs)（`GetLanguage()` 空串回退）。

> 注意：`LanguageBean.cs` 是自动生成的，`currentLanguage = ""` 不能直接改，必须用 `LanguageBeanPartial.cs` 的静态构造覆盖。

### 语言资源
- 存放路径：`Assets/Resources/JsonText/Language_UIText_*.txt`

魅魔的头饰、上装、下装和左手镰刀共 71 件，均按道具 ID 登记 12 语种名称。第 3 帧修女帽沿用 `40100001`。详见[魅魔配置](../skills/spine-unity-import/references/configuration.md#魅魔)。

牛头人道具名按道具 ID 登记在语言源表的 `ItemsInfo` 工作表，导出到 `Language_ItemsInfo_*.txt`，覆盖 12 语种。母版第 23 帧只有右臂袖片，未创建上装名称。对应号段见[牛头人配置](../skills/spine-unity-import/references/configuration.md#牛头人)。

兽人 60 件穿戴与武器在 `ItemsInfo` 按道具 ID 登记 12 语种名称。第 13 帧的右手武器独立显示为「赤甲武士刀」。编号见[兽人配置](../skills/spine-unity-import/references/configuration.md#兽人)。

### 数据流
```
TextManager 加载 Language_UIText_*.txt
    → LanguageBean / UITextBean 解析
    → UITextLanguageView 绑定 key
    → 语言切换时自动更新所有 UITextLanguageView
    → 触发 EventsInfo 语言变更事件
    → 各 UI 模块刷新显示文本
```

## 约束

- **真实源是 Excel，不是 `.txt`**：`Language_{CfgName}_{lang}.txt`（lang ∈ cn/en/jp/kr/tw/de/fr/ru/es/br/pl/tr）由 **`excel_language[多语言_FrameWork].xlsx` 中与 `{CfgName}` 同名工作表**导出（列 `id/content_{lang}/content_1_{lang}/remark`）。`Language_UIText_*` 同样来自 excel_language 的 `UIText` 工作表（导出器只对文件名含 `excel_language` 的工作簿生成 `Language_{sheet}_{lang}.txt`）；`excel_ui_text` 只是 UIText id 登记表（导出 `UIText.txt`+UITextBean），新增 UI 文本两处都要加行；UIText 工作表有重复的 `content_jp`~`content_ru` 列（历史遗留），新行两组填相同值。改文本**必须改对应 Excel 工作表**再导出——只改 `.txt` 会在下次导出被覆盖丢失
- 多语言 key 统一放在 Excel 中管理，通过 ExcelEditorWindow 导出
- 所有文本显示必须使用 UITextLanguageView 或通过 TextHandler 获取
- 新增文本 key 需在 Excel 配置中添加
- 语言切换触发全局事件，所有 UI 需响应刷新
- **「是魔王就挑战100勇士」模式名全语言用原名**：该模式(ChallengeHundred)翻译统一保留原名——`excel_language` 的 `ResearchInfo` 工作表 id=100300007 十二语言名字均保持「是魔王就挑战100勇士」（概率 `{Value}` 占位移至详情条目 900000022，研究气泡拼接显示，见下方「研究详情描述」条）；配套 UIText：416「是否接受100勇士的挑战？」（传送门进入确认文案，ChallengeHundred 分支用，征服仍用 401）/ 417「是魔王就挑战100勇士」（模式名，ChallengeHundred 传送门在基地地图上的显示名）/ 418「来袭魔物」（详情弹窗魔物列表标题，预留，当前代码未引用）
- **无尽模式(Infinite) 配套 UIText 条目**：419「是否开启{0}的无尽之战？」（传送门进入确认文案，无尽模式分支用；征服仍用 401、挑战100勇士用 416）/ 420「{0}·无尽」（无尽模式-世界名后缀，传送门在基地地图上的显示名按模式拼接）；沿用 416~418 的习惯全语言填中文（其余语言暂与中文同值）
- **传送门详情气泡「模式」行 UIText 条目**：421「模式」（行标题）/ 422「征服」（征服模式名）/ 423「无尽」（无尽模式名）；`UIPopupPortalDetails` 按战斗类型取内容（征服→422、无尽→423、挑战100勇士→417 复用），始终显示不受研究门控；421~423 已配齐 12 语言翻译（非中文占位）
- **重新挑战 UIText 条目（2026-10）**：49005「重新挑战」（ESC 系统界面按钮，预制体 BtnRestartFight 的 UITextLanguageView 绑定）/ 504「是否重新挑战？当前战斗进度将不会保留，战斗将从头开始。」（`UIGameSystem.OnClickForRestartFight` 确认弹窗，与 503 退出战斗确认同区段）；两 id 已配齐 12 语言翻译。按钮显隐按 `GameFightLogic.IsCanRestartFight()`（无尽/终焉议会不显示）
- **按键提示气泡 UIText 条目（2026-10）**：2000026~2000032 共 7 条（2000026 移动/2000027 移动镜头/2000028 互动/2000029 突进/2000030 0倍速/2000031 2倍速/2000032 加快进攻节奏），已配齐 12 语言翻译；用于 `UIViewPressControlForGameBase` 按键提示组各键悬浮气泡（`UIViewPressCommon.SetPopupTip`），id 常量 `TEXT_ID_*` 写在该视图内（基地 WASD=2000026/E=2000028/Space=2000029；战斗 WASD=2000027/F1=2000031/F2=2000032/Space=2000030）
- **GM 成长药水 UIText 条目（2026-10）**：61026~61029=+1/-1 升级/降级与升阶/降阶确认框，61030~61033=满级/最低级/最高品阶/最低品阶拦截，61034/61035=多级升级/降级确认框（含 `{1}` 档位占位）；12 语言均已配置。道具名在 `Language_ItemsInfo_*` id 200004~200007 与 200008~200025。
- **排序优先级条 UIText 条目（2026-11）**：2000033「排序优先级：{0}」（紧随 2000026~2000032 段位），`UIDialogOrderFilter.RefreshPriorityShow` 把已选排序键名称按优先级用 `>` 连接填入 `{0}`；12 语言均已配置，`excel_language` 的 UIText 与 `excel_ui_text` 两处均已加行，机制见 order-filter-system SKILL。
- **孕育失败 UIText 条目（2026-11-15）**　`2000034`「孕育失败，未消耗魔晶，请重试」，供孕育发奖失败后提示玩家使用。12 语言与 UIText 登记表均已同步。
- **画质设置「场景杂物阴影」（2026-11）**：UIText `42007`，由 `UIGameSettingForDisplay` 通过 `TextHandler.GetTextById` 使用；12 语言主文本均已配置，UIText 历史重复的 `content_jp`~`content_ru` 两组列填同值，`excel_language` 与 `excel_ui_text` 均已登记并导出。
- **系统界面退出确认（2026-11-14）**：UIText `505`「是否返回主界面？当前游戏进度将自动保存。」/ `506`「是否退出游戏？当前游戏进度将自动保存。」，分别供 `UIGameSystem.OnClickForBackMain` / `OnClickForExitGame` 的确认弹窗使用；12 语言均已配置，两个 Excel 源表与对应 JSON 均已同步。

## ⚠️ 一个多语言ID承载多条文本（content / content_1 / content_2）

**创建带多语言的配置表时必须遵守的核心规则。**

同一个多语言ID（多语言JSON里的一行）最多承载 3 条文本，由 `GetTextById(cfgName, id, contentIndex)` 的 `contentIndex` 选择：

| contentIndex | JSON字段 | 用途约定 |
|--------------|----------|----------|
| 0（默认） | `content`   | 名称 / 主文本 |
| 1 | `content_1` | 详情 / 描述 |
| 2 | `content_2` | 额外文本 |

- **名称与详情默认共用同一个ID**：配置表里 `name` 与 `details` 字段指向**同一个 ID**，名称读 `content`（index 0）、详情读 `content_1`（index 1）。多语言JSON一行即写全：`{"id":1000001001,"content":"增殖","content_1":"随机复制一个已有的魔物"}`。
- **标准范例**：深渊馈赠 `AbyssalBlessingInfo`（`Language_AbyssalBlessingInfo_*.txt`）；生物表 `CreatureInfo` 的 `details[language_1]` 列（2026-08 新增，textId=生物自身 id，文本在 excel_language CreatureInfo 工作表 `content_1_*` 12 语种列，仅 1001~7004 的 30 个生物配有攻击方式描述，`UIViewCreatureCardDetails.SetRenmark` 消费，空则隐藏说明区块）。
- **禁止**默认就把名称和详情拆成两个独立ID（如成就表早期写法 `4001001`=名称、`4001002`=详情）——浪费ID、割裂同一条目文本。仅当名称/详情需独立复用时才拆分。
- Bean 两个 `_language` 属性须传入**同一个 id 字段**，仅 `contentIndex` 不同：
  ```csharp
  public string name_language    => TextHandler.Instance.GetTextById(Cfg.fileName, name);      // content
  public string details_language => TextHandler.Instance.GetTextById(Cfg.fileName, name, 1);   // content_1（同一个 id）
  ```

## 占位符替换 GetTextReplace（通用动态文本）

> ⭐ **强约定**：多语言文本里嵌入运行时数值的场景**一律走本机制**，禁止 `string.Format("{0}")` 特判拼接、禁止把数值写死进静态文本；数值源须单一真实源（代码常量），UI 显示与实际逻辑引用同一常量（记忆：`feedback_text_replace_enum`）。

文本里用 `{枚举名}` 占位符（枚举为 `TextReplaceEnum`，如 `{Name}`/`{KillNum}`/`{Time_H}`/`{Percentage}`/`{Value}`），运行期用 `Dictionary<TextReplaceEnum,string>` 替换。两个重载，**区别关键**：

| 重载 | 取模板来源 | 用途 |
|------|-----------|------|
| `GetTextReplace(long id, dic)` | **只从 UIText 表**(`UITextCfg`) 按 id 取 | 通用 UI 文本 |
| `GetTextReplace(string originText, dic)` | 直接对传入字符串替换 | 模板来自**其他配置表**自有 Language 表时用：先 `GetTextById(cfgName,id,idx)` 取模板，再调本重载 |

```csharp
// 模板存于 AchievementInfo 表(非 UIText), 必须走 string 重载
// 取模板优先用框架自动生成的 _language 属性(带缓存), 别手写 GetTextById(fileName, id, idx)
string template = info.details_language; // = content_1, "累计击杀 {Name} 只生物"
var dic = new Dictionary<TextReplaceEnum, string> { { TextReplaceEnum.Name, "100" } };
string desc = TextHandler.Instance.GetTextReplace(template, dic); // "累计击杀 100 只生物"
```

- **同一模板套不同数值**：把"一个成就多个等级目标"做成一条带 `{Name}` 的模板，按级替换即可（成就系统正是此用法）；省去逐级建文本。
- 模板里写死的文案（数字、单位、"只生物"等）原样保留；字典给哪个键替换哪个占位符。
- **选键原则**：有语义占位优先语义占位（击杀 `{KillNum}`、秒 `{Time_S}`、效果百分比 `{Percentage}`、实际触发概率 `{TriggerChance}`），无合适语义用通用 `{Value}`，都不合适再在 `TextReplaceEnum` 追加新枚举（不改旧值）。BUFF 的 `{TriggerChance}` 读取 `trigger_chance`（0=必然触发，显示 100），与效果数值 `trigger_value_rate` 的 `{Percentage}` 不得混用。
- **孕育 BUFF 的追加占位符**　魂牵梦绕、折上折的主效果使用 `{Percentage}`，第二属性使用 `{PercentageSecondary}`。第二属性由同一次随机百分比乘以配置倍率后显示绝对值。死亡税的每次掉落价值区间 `{ValueRange}` 由 `BuffInfoBean.AddEventValueTextReplacements` 提供。策反死者的召唤数量和震撼到场的击退距离都使用 `{Value}`。卡片显示实例的固定值，进阶预览显示继承闭区间，战斗测试预览使用配置上限。震撼到场另用游戏层 `BuffInfoBean.ApplyFixedEffectText` 填入同路前方范围 `{ForwardRange}`，无需在框架 `TextReplaceEnum` 增加枚举。名称与详情共用 `BuffInfo` 的语言 ID，源表和导出覆盖 12 个语种。
- 范例：`UIViewBuffShowItem`（BUFF 描述 `content_language` + 多个占位符）、成就 `AchievementInfoBean.GetLevelDescription`、研究节点 `ResearchInfoBeanPartial.GetDetailsLanguageWithLevelDetail`（研究表 `details[language]` 列的详情模板如 `（距离{Value}）`，按待解锁等级动态填累计效果数值并拼在名字后，数值源 `UserUnlockBean` 的 static `Get*ForLevel` 方法）。详见 [localization-system] skill。
- 卡片短文案示例为「策反死者」和「震撼到场」。保留触发点、属性或站位限制，用短句表达效果，并以填入实际占位值后的文本校对长度。
- **研究详情描述（2026-10 新增）**：研究表 `details[language]` 列承载按级数值详情（取代旧的名字模板 `{Value}` 写法）；23 个 level_max>1 节点的详情语言条目在 `excel_language` ResearchInfo 工作表占号段 **900000001~900000023**（12 语言全翻译；SpaceDash 900000018/SpaceDashCD 900000019/挑战100勇士 900000022 三条由名字译文剪取迁移而来；魔汁机加魔晶 900000023「（每颗魔晶+{Value}经验）」）。**括号约定：cn/tw/jp 全角（）无前导空格，en/kr/de/fr/ru/es/br/pl/tr 半角() 带一个前导空格**——气泡将详情直接拼在名字后，分隔样式全由详情文本自带，新增详情条目必须遵守该约定
