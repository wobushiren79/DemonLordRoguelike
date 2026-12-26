---
name: aseprite-pixel-editor
description: Aseprite 源文件（.aseprite/.ase）检查、创建、像素修改、描边修复、精确换色、PNG 新图层、指定原图层 Cel 替换与导出流程。当用户要求修改外层“资源/生物”等目录中的 Aseprite 母版、给角色增加独立装备图层、替换指定部位装备、批量处理图层/帧或创建新的像素源文件时使用。只负责 Aseprite 美术源文件，不处理游戏装备配置或 Unity 关联。
metadata:
  watched_files:
    - .claude/scripts/run-aseprite.ps1
    - .claude/scripts/aseprite_tool.lua
    - .claude/scripts/test-aseprite-delivery.ps1
---

# Aseprite 像素源文件编辑

根据装备预览图新增整套装备、追加装备帧，或在认可版本上只修描边时，先读 [aseprite-equipment-from-preview](../aseprite-equipment-from-preview/SKILL.md) 与 [aseprite-equipment-artist](../../agents/aseprite-equipment-artist.md)。美术适配、改动范围和装备文件交付遵循上述指南。本文负责基础 Cel 工具。

单独替换披挂、袖甲或护腕时也按[披挂与双臂分层](../aseprite-equipment-from-preview/SKILL.md#披挂与双臂分层)选择已有目标层，并在合成预览中分别检查两臂抬起时的遮挡。

所有穿戴装备都按[遮挡处的分件完整性](../aseprite-equipment-from-preview/SKILL.md#遮挡处的分件完整性)补全被挡住的轮廓、内侧和包边。单层检查后，在预览副本隐藏身体、换身体和配件复查。即使只修一件，也不得沿当前身体剪影挖空后层。

## 逐件绘制与光影精修

有参考图的精修须先比对上一版，保留还原准确的原像素，以下绘制步骤只用于确有差异的部位。补色限定在原参考图对应部位、对应材质和相应明暗面，禁止全图匹色、擅改颜色及材质。穿戴装备按[保留已还原的部位与对应取色](../aseprite-equipment-from-preview/SKILL.md#保留已还原的部位与对应取色)记录来源、核对保留区并做三栏对照。

单件和批量使用同一标准。**禁止用通用绘制模板。** 不把上一件的轮廓、字符图、明暗蒙版或高光坐标换色套给下一件。禁止按统一的坐标、椭圆、距边距离或噪点公式铺明暗。可以共用笔刷和点线填色工具、坐标换算、读写、导出及检查脚本。每一处造型、色块的边界和落笔位置由当前件的参考、实体结构和材质决定。仅修局部时保留指定范围外的原像素。

1. **看原件。** 对齐本件参考、实际目标帧与透明分件。用原生 1× 找出最重要的两三处形状或材质特征，明确光从哪侧来、什么压住什么、哪些暗线要保留。重制时另留同一帧的修前合成。已认可的单件只用于对照完成度。
2. **先画体积。** 按真实轮廓、转折和遮挡，在所属 Cel 逐处画连贯的受光面、中间色与背光面。让亮面随曲面转向、在折面处截断。重叠处将接触阴影落到被压住的材质，补全遮住的部分。去掉纹样后仍应读得出主体的厚度与前后层次。
3. **再分材质。** 布料的亮褶沿受力点展开，褶谷随垂坠收窄。皮革高光沿弯曲处缩短，在关节和扣带下留暗面。甲片按各自朝向画硬反光，翻边下留投影。最后加纹样、扣饰和局部亮点，随底面转暗。保留有意的不对称、透光和开口，按[完美像素检查](#完美像素检查)收边。
4. **看保存结果。** 从重新打开的文件按实际层序导出，先在 1× 对照参考、修前和修后，再同取景、同底色最近邻放大 8×。透明分件另看深浅两底。检查亮面是否碎成噪点、暗部是否糊成一片、饰件是否盖掉体积、接缝是否漏底。若只能在放大图中读出关键形状，或缩回后立体感变弱，回到本件重画并重新验收。

## 多件素材逐件制作与验收

批量新制、重制或修改 Aseprite 素材，由当前助手独立完成，不调用子代理。按清单一次只处理一件；套装以一套为单位，A、B 两款分别验收。数量超过 16 套也沿用同一流程。

1. 打开当前件的选定原稿和实际目标帧，在角色原生网格确定应相连的衣片、开衩、遮挡和接缝。
2. 只制作当前件，按[逐件绘制与光影精修](#逐件绘制与光影精修)完成回读对照。前后裙片分别从腰部连接点追到下摆，区分被腿遮住的布与意外漏底。袖口、手腕和鞋口用对应身体层核对。穿戴装备还需分别抬臂，看披挂与随动件的遮挡。
3. 穿戴件逐帧完成[实穿错位检查](../aseprite-equipment-from-preview/SKILL.md#重制后的逐帧穿戴复查)。发现错位、断边、悬片、漏底或遮错层时，在当前件修复并重新导出，验收通过后才开始下一件。记录实际帧号与已检查的关键部位。文件哈希、像素计数和批次总览只用于辅助核对。

## 一、范围与现有资源

- 项目根目录下的相对源目录：`../资源/生物/`（即项目外层 `资源/生物`）。
- 已确认存在：人类、人类2、骷髅、牛头人、史莱姆、哥布林、魅魔、兽人等 `.aseprite`。
- 本 Skill **只处理 Aseprite 母版和预览导出**，不修改 ItemsInfo、CreatureModelInfo、Unity 图集、Spine 或游戏装备关联。
- 使用 Aseprite 官方 CLI + Lua，禁止用 Write/Edit 或自写二进制替换直接修改 `.aseprite`。

## 二、工具文件

- [.claude/scripts/run-aseprite.ps1](../../scripts/run-aseprite.ps1)：动态定位 Aseprite，依次检查 `ASEPRITE_EXE`、PATH、卸载注册表、Steam 主库与其他 Steam 库、常见安装目录；不写死盘符。通过输出管道等待 GUI 进程完整退出，调用返回后再检查输出文件。
- [.claude/scripts/aseprite_tool.lua](../../scripts/aseprite_tool.lua)：通用只读检查与非覆盖编辑操作。

所有命令从项目根目录执行，优先 PowerShell。标准调用形式：

```powershell
$runner = ".claude/scripts/run-aseprite.ps1"
$tool = ".claude/scripts/aseprite_tool.lua"
powershell.exe -NoProfile -File $runner -WhichOnly
```

`-WhichOnly` 只输出实际解析到的 `Aseprite.exe`。若自动定位失败，先让用户设置 `$env:ASEPRITE_EXE`，不要在文档或脚本里写死本机路径。

## 三、不可省略的安全规则

1. **原文件只读**：编辑统一输出到新的 `.aseprite`；`src` 与 `out` 相同会被脚本拒绝。
2. **默认不覆盖**：输出已存在时报错；只有用户明确允许覆盖中间产物时才传 `overwrite=true`，它仍不允许覆盖 `src`。
3. **先检查再修改**：先 `inspect` 记录尺寸、颜色模式、图层、帧、Cel、切片，再决定操作范围。
4. **编辑副本**：保存后重新 `inspect` 输出文件，并导出 PNG 做视觉核对；Aseprite 脚本异常也可能伴随退出码 0，必须同时检查预期输出与操作报告，不能仅凭退出码或 `ASEPRITE_TOOL_OK` 宣布图片正确。
5. **RGB 限制**：`create/recolor/add_layer` 当前只支持 RGB/RGBA。Indexed/Grayscale 只能 `inspect`；如需转换，必须在副本上另行确认颜色与调色板影响。
6. **坐标规则**：Cel Image 使用局部坐标；画布坐标需结合 `cel.position`。新增 PNG 的 `x/y` 是 Cel 在画布上的位置。
7. **动画规则**：未指定 `frames` 的换色会处理所有帧；链接 Cel 可能共享图像，动手前必须确认是同步修改还是断链后只改一帧。
8. **导出规则**：修改 `.aseprite` 不等于 PNG 已更新；需要预览时显式执行 Aseprite 原生 `--save-as` 导出。
9. **临时产物**：验证用的临时文件放 `$env:TEMP` 或明确的临时目录，验证后清理；通用脚本不能当临时脚本删除。

### 完美像素检查

每次使用 Aseprite 绘制或修复像素图时，都在原生网格检查线条、描边和接合处。用铅笔自由绘制时可启用工具栏的 Pixel-perfect 模式。Lua 用 `app.useTool` 模拟笔画时可显式设置 `freehandAlgorithm=1`。字符网格、逐坐标写入或导入 PNG 时直接核对实际落点。[Aseprite 铅笔工具设置](https://aseprite.org/docs/context-bar/#pixel-perfect-mode)，[Aseprite Lua `app.useTool`](https://aseprite.org/api/app#appusetool)。

- 沿原稿的受光方向和材质逐段选边色，在原生网格上把通常为一像素宽的外轮廓接成连续阶梯。亮侧沿用原包边或集中高光，背光侧沿用局部暗色。发光、虚化、碎裂等有意间断的边缘保留原效果。
- 将透明单层与实际合成对照，分清外轮廓、内折线和材质暗面。用相接材质已有的局部暗阶交代帽口内缘、衣褶转折或部件接缝，只在多叠一层的边线上逐格收薄。连片的深部阴影承担体积，保留其宽度与形状。
- 精修前对照选定参考与可用的修前版本，找出原有黑色或近黑色描边所界定的形体。例如领结下缘的短黑线交代领结压在胸前，甲沿下的暗线分开前后甲片。保留这些线的走向、必要的断续和对相邻色面的明暗反差，整理纹理时绕开它们。对疑似杂点的暗像素，在同坐标切换修前、修后的实际合成。若原生 1× 下两片黏在一起，或褶皱变平，按原色和原位置接回必要的线段。确认为杂点或意外重叠的像素才局部清理。
- **新画、沿用或补回的黑色及近黑色描边，每一段都要通过完美像素检查。** 在原生网格跟着线条逐格走一遍。单像素细边在转斜处检查多余的 L 形拐角、意外双厚、断点与孤点，并按轮廓坡度理顺相邻阶梯的步长。其他单像素细线和支架同样处理。对照原稿分开判断有意加粗的转折、尖角和连片的接触投影，保留它们交代形体所需的厚度。
- 去掉凸点、补齐断点或收薄暗边后，检查翼尖等细端是否连到主体、镂空是否保形、相邻图层是否在原锚点接合。用独立图层核对像素，再用实际合成检查遮挡与接缝。
- 将颜色调整和像素位置变化分开核对。对照原稿检查像素坐标、透明区域与实际轮廓，另看暗边宽度和色阶过渡。用 1× 看整体轮廓和线条是否清晰，用最近邻整数倍放大逐格检查转折、台阶和接合。

#### 保留原形的局部调色

- 用户只确认了新描边时，把确认的边线叠回原稿，保留它的走向和边色，内部以用户指定的原版本为准。只修描边时比较逐格差异，改动应落在指定边线和接缝内，Cel 坐标和透明轮廓与原稿一致。用户明确要求改形时，再按目标轮廓增减像素、调整剪影或开口。
- 用户同时要求收拢碎色时，先在原位标出亮面、暗面、纹样和材质交界。只把同一材质、同一明暗面里一两格来回跳色且不表示结构的像素并入相邻原色，沿原色面走向把相近色接成可读的连片，保留布褶、甲片朝向和原光源。细刺绣、铆钉、符文转角和原有高光即使只有一格，也按其作用保留。保持原明暗分区和纹样的位置、宽度与转折，避免整片重涂、锐化或沿色块新勾硬亮边。
- 在同一坐标切换原稿与修稿的透明单层，再看实际保存的原生 1× 合成和最近邻整数倍放大。先确认剪影、纹样位置与明暗分区重合，再逐处检查并色是否接回本材质、边线是否连续。整帧颜色数和孤点计数只能辅助定位。

## 四、操作 1：inspect 检查源文件

```powershell
$source = (Resolve-Path "../资源/生物/人类/人类.aseprite").Path
$report = Join-Path $env:TEMP "aseprite-inspect.json"
powershell.exe -NoProfile -File $runner -b `
  --script-param "op=inspect" `
  --script-param "src=$source" `
  --script-param "report=$report" `
  --script $tool
```

报告包含：画布宽高、`color_mode`、图层数量与名称、帧时长、每个 Cel 的帧号/图层/位置/尺寸、切片名称。未传 `report` 时 JSON 输出到控制台。

## 五、操作 2：create 创建 RGB 母版

输出目录必须已存在；默认创建一个全透明 Cel。

```powershell
$output = Join-Path $env:TEMP "aseprite-create.aseprite"
$createReport = Join-Path $env:TEMP "aseprite-create.json"
powershell.exe -NoProfile -File $runner -b `
  --script-param "op=create" `
  --script-param "out=$output" `
  --script-param "width=32" `
  --script-param "height=32" `
  --script-param "layer=Body" `
  --script-param "report=$createReport" `
  --script $tool
```

必填：`out/width/height`。可选：`layer`（默认 `Layer 1`）、`report`、`overwrite`。

## 六、操作 3：recolor 精确换色

```powershell
$recolored = Join-Path $env:TEMP "aseprite-recolor.aseprite"
$recolorReport = Join-Path $env:TEMP "aseprite-recolor.json"
powershell.exe -NoProfile -File $runner -b `
  --script-param "op=recolor" `
  --script-param "src=$source" `
  --script-param "out=$recolored" `
  --script-param "from=#112233FF" `
  --script-param "to=#445566FF" `
  --script-param "layer=Body" `
  --script-param "frames=1,2,3" `
  --script-param "report=$recolorReport" `
  --script $tool
```

- 颜色格式：`RRGGBB` 或 `RRGGBBAA`，`#` 可选；省略 alpha 时按 `FF`。
- `layer` 省略表示全部图层；`frames` 省略表示全部帧。
- 默认跳过直接标记为隐藏的图层；确需包含时传 `include_hidden=true`。
- 默认没有命中像素会报错，避免写错颜色后仍生成“成功”文件；确认需要空操作时才传 `allow_no_match=true`。
- 报告中的 `changed_pixels/changed_cels` 是实际修改数量，必须纳入验证。

## 七、操作 4：add_layer 从 PNG 新增独立图层

适合把已经绘制好的装备、武器或部件 PNG 加到母版，不直接画进身体层。

```powershell
$withLayer = Join-Path $env:TEMP "aseprite-layer.aseprite"
$layerReport = Join-Path $env:TEMP "aseprite-layer.json"
powershell.exe -NoProfile -File $runner -b `
  --script-param "op=add_layer" `
  --script-param "src=$source" `
  --script-param "out=$withLayer" `
  --script-param "png=$png" `
  --script-param "layer=Weapon_New" `
  --script-param "frame=1" `
  --script-param "x=0" `
  --script-param "y=0" `
  --script-param "report=$layerReport" `
  --script $tool
```

- 必填：`src/out/png/layer`。
- `frame` 默认 1，`x/y` 默认 0；PNG 与母版都必须是 RGB/RGBA。
- 当前每次新增一个顶层图层和一个 Cel；同名顶层图层会报错。默认位于栈顶，传 `after=现有图层名` 可插到该层之上，报告会记录 `after`。
- 打开并关闭临时 PNG Sprite 后必须执行 `app.activeSprite = sprite` 恢复母版，再进入事务；否则批处理可能中断且不生成输出。
- 多帧不同图片、链接 Cel、图层组内插入、像素矩阵绘制等需求，先扩展 Lua，不要用重复调用冒充已支持。

## 八、操作 5：set_cel 在原图层替换或补充 Cel

适合替换肩甲、胸带、腰布等已有装备，同时保留原图层顺序；目标层在该帧没有 Cel 时则新建。

```powershell
$withCel = Join-Path $env:TEMP "aseprite-cel.aseprite"
$celReport = Join-Path $env:TEMP "aseprite-cel.json"
powershell.exe -NoProfile -File $runner -b `
  --script-param "op=set_cel" `
  --script-param "src=$source" `
  --script-param "out=$withCel" `
  --script-param "png=$png" `
  --script-param "layer=Clothes_1_Body" `
  --script-param "frame=1" `
  --script-param "x=44" `
  --script-param "y=55" `
  --script-param "report=$celReport" `
  --script $tool
```

- 必填：`src/out/png/layer`；`frame` 默认 1。
- 已存在 Cel 时，`x/y` 默认沿用原位置；新建 Cel 时默认 0。报告用 `replaced_existing` 区分替换与新增。
- 每次只处理一个顶层图层的一帧。多帧装备可串联多个副本操作，但必须核对其他帧未因链接 Cel 被意外修改。

## 九、导出 PNG 预览

使用 Aseprite 原生 CLI，不在通用 Lua 里重复实现导出器：

```powershell
$preview = Join-Path $env:TEMP "aseprite-preview.png"
powershell.exe -NoProfile -File $runner -b `
  $withLayer --save-as $preview
```

动画可能输出多张带帧号的 PNG，应检查实际生成文件，不能假设只有 `$preview` 一张。

## 十、完成一次修改的验收清单

1. 原 `src` 的路径、时间戳和内容未被编辑流程覆盖。
2. 输出 `.aseprite` 能重新打开，`inspect` 的画布、颜色模式、图层和帧符合预期。
3. `recolor` 的修改像素数合理；`add_layer` 的图层名、帧号、PNG 尺寸和偏移合理。
4. PNG 预览中透明背景、边缘、颜色、遮挡、各帧位置正确。绘制或修复的像素通过[完美像素检查](#完美像素检查)。
5. Windows 正式文件完成[桌面账户交付验收](#桌面账户交付验收)后，清理临时预览、报告与测试母版。
6. 修改了 `run-aseprite.ps1` 或 `aseprite_tool.lua` 时，必须在同一任务同步更新本 Skill，并手动运行 `.claude/scripts/check-watched.ps1` 核对。

### 桌面账户交付验收

Windows 同卷移动可能把私有临时目录的访问权限一并带入正式目录。新增交付件时，在正式目标目录创建待发布副本，让文件继承该目录的权限，再改成正式文件名；替换已有文件时保留其原有访问权限。制作账户即使能回读，桌面用户仍可能遇到“拒绝访问”。

写回后、清理备份前，用正在运行资源管理器的 Windows 登录账户以普通权限运行[交付检查脚本](../../scripts/test-aseprite-delivery.ps1)。按本批交付清单传入每一个正式 Aseprite 的路径，以及应交付的每张参考和预览 PNG 路径。脚本用官方 Aseprite 回读帧与图层，并解码每张 PNG、通过资源管理器接口 `THUMBNAILONLY` 取得实际缩略图。记录账户、回读帧数、图层数和成功张数。

```powershell
& './.claude/scripts/test-aseprite-delivery.ps1' -SpritePath $formalSprites -PngPath $expectedPngs
```

仅交付 Aseprite 时可省略 `-PngPath`。发生访问拒绝时，对照同目录可读旧件的 ACL 和目标目录的继承设置，仅修复本批受影响的文件，再用桌面账户重验。

## 十一、后续扩展规则

- 新操作在 `aseprite_tool.lua` 增加独立函数与 `op` 分支，默认仍是非覆盖输出。
- 每种新操作至少验证：新建临时母版、执行操作、重新 inspect、导出预览、清理临时文件；还要用中文路径检查 JSON 报告仍是有效 UTF-8。
- 复杂像素绘制优先增加“从 PNG/像素矩阵生成 Cel”，不要把大量像素坐标塞进命令行。
- 优先保持图层名、分组、顺序、帧时长、切片不变；需求明确要求调整时才修改这些元数据。
- 官方参考：[Aseprite CLI](https://www.aseprite.org/docs/cli/)、[Lua API](https://www.aseprite.org/api/)。
