---
name: fight-scene-integration
description: 将已有 Unity 场景预制体或建筑预制体接入魔王太嚣张的正式战斗场景。用户说「把这个 prefab 加进战斗场景」「给挑战、征服、无尽绑定或替换战斗地图」或要求修复已接入场景的道路、镜头、光照、屋檐闪烁和粒子比例时使用。覆盖 Addressables 登记、配置表导出、模式场地池、旧存档与画面验收。
watched_files:
  - Assets/LoadResources/FightScene/
  - Assets/LoadResources/Prefabs/Battlefield/Scene_HolyWarAftermath_1.prefab
  - Assets/LoadResources/Fbx/Building/Battlefield/
  - Assets/LoadResources/Textures/Building/HolyWarAftermath/
  - Assets/LoadResources/Materials/Building/HolyWarAftermath/
  - Assets/Shaders/Shader_HolyWarClouds_1.shader
  - Assets/Shaders/Shader_HolyWarBanner_1.shader
  - Assets/LoadResources/Prefabs/Theatre/Building_Theatre_PaperCastle_1.prefab
  - Assets/Shaders/Shader_PaperTheatreBatchLit_1.shader
  - Assets/LoadResources/Fbx/Building/Theatre/
  - Assets/LoadResources/Anim/Building/PaperCastleClouds_Hoist.anim
  - Assets/LoadResources/Prefabs/Ice/Scene_AntarcticIceFloe_1.prefab
  - Assets/LoadResources/Anim/Building/AntarcticDriftIce_Bob.anim
  - Assets/LoadResources/Fbx/Building/Ice/Scene_AntarcticIceFloe_1.fbx
  - Assets/LoadResources/Textures/Building/Ice/AntarcticIceFloe/
  - Assets/LoadResources/Materials/Building/AntarcticIceFloe/
  - Assets/Shaders/Shader_AntarcticAuroraCurtain_1.shader
  - Assets/Shaders/Shader_AntarcticSea_1.shader
  - Assets/Shaders/Shader_AntarcticAuroraSky_1.shader
  - Assets/Scenes/AntarcticIceFloe.unity
  - Assets/LoadResources/Prefabs/Swamp/Scene_DuskSwamp_1.prefab
  - Assets/LoadResources/Fbx/Building/Swamp/
  - Assets/LoadResources/Textures/Building/Swamp/DuskSwamp/
  - Assets/LoadResources/Materials/Building/DuskSwamp/
  - Assets/Shaders/Shader_DuskSwampWater_1.shader
  - Assets/Shaders/Shader_DuskSwampReeds_1.shader
  - Assets/Shaders/Shader_DuskSwampHeartwood_1.shader
  - Assets/Shaders/Shader_DuskSwampSky_1.shader
  - Assets/Scripts/Component/Game/Scene/DuskSwampReflection.cs
  - Assets/Scripts/Component/Game/Scene/DuskSwampCameraRenderer.cs
  - Assets/Scenes/DuskSwamp.unity
  - Assets/Settings/DuskSwampAtmosphere.asset
  - Assets/LoadResources/Prefabs/Beach/Scene_CoconutBeach_1.prefab
  - Assets/Scripts/Component/Game/Scene/SceneMeshAnimationBounds.cs
  - Assets/Scripts/Component/Game/Scene/CoconutBeachNightLighting.cs
  - Assets/LoadResources/Fbx/Building/Beach/Scene_CoconutBeach_1.fbx
  - Assets/LoadResources/Fbx/Building/Beach/CoconutBeach_ShoreProps_1.fbx
  - Assets/LoadResources/Fbx/Building/Beach/CoconutBeach_CombinedMeshes.asset
  - Assets/LoadResources/Materials/Building/CoconutBeach/
  - Assets/LoadResources/Textures/Building/Beach/CoconutBeach/
  - Assets/Shaders/Shader_CoconutBeachCloud_1.shader
  - Assets/Shaders/Shader_CoconutBeachPalm_1.shader
  - Assets/Shaders/Shader_CoconutBeachSand_1.shader
  - Assets/Shaders/Shader_CoconutBeachSky_1.shader
  - Assets/Shaders/Shader_CoconutBeachSurf_1.shader
  - Assets/LoadResources/Fbx/Building/Ship/SeadrakeGalleon_CombinedMeshes.asset
  - Assets/LoadResources/Fbx/Building/Ship/SeadrakeGalleon_WakeMeshes.asset
  - Assets/LoadResources/Fbx/Building/Ship/SeadrakeGalleon_StormOcean.asset
  - Assets/LoadResources/Materials/Building/SeadrakeGalleon/
  - Assets/LoadResources/Prefabs/Ship/Building_Ship_SeadrakeGalleon_1.prefab
  - Assets/Shaders/Shader_SeadrakeGalleonSea_1.shader
  - Assets/Shaders/Include/SeadrakeWater.hlsl
  - Assets/Shaders/Shader_SeadrakeGalleonWake_1.shader
  - Assets/Shaders/Shader_SeadrakeGalleonSky_1.shader
  - Assets/LoadResources/Prefabs/Wall/Building_Wall_HighlandRampart_1.prefab
  - Assets/LoadResources/Prefabs/Wall/HighlandRampart_WeatherVisuals.prefab
  - Assets/Settings/HighlandRampartOvercast.asset
  - Assets/FrameWork/Shader/URP/Shader_Puddle_1.shader
  - Assets/LoadResources/Fbx/Building/Wall/HighlandRampart_EdgeMeshes.asset
  - Assets/LoadResources/Materials/Building/HighlandRampart/
  - Assets/LoadResources/Textures/Building/Wall/skybox_highland_rampart.png
  - Assets/LoadResources/Textures/Building/Wall/highland_landscape_atlas.png
  - Assets/AddressableAssetsData/AssetGroups/Skybox.asset
  - Assets/LoadResources/Materials/Building/Mat_UndergroundPalaceFloor_1.mat
  - Assets/Shaders/Shader_UndergroundPalaceFloor_1.shader
  - Assets/LoadResources/Fbx/Building/Palace/Building_Palace_Emerald_Atlas/EmeraldPalace_BattleStoneFloor.asset
  - Assets/FrameWork/Scripts/Component/Other/PlanarReflection.cs
  - Assets/LoadResources/Prefabs/Town/Building_Town_CenterSquare_1.prefab
  - Assets/LoadResources/Prefabs/Town/Building_Town_CenterSquare_Editable_1.prefab
  - Assets/LoadResources/Prefabs/Town/Building_Town_CenterSquare_Optimized_1.prefab
  - Assets/LoadResources/Fbx/Building/Town/TownCenterSquare_Architecture.asset
  - Assets/LoadResources/Fbx/Building/Town/TownCenterSquare_Streets.asset
  - Assets/LoadResources/Fbx/Building/Town/TownCenterSquare_Shadows.asset
  - Assets/LoadResources/Fbx/Building/Town/TownCenterSquare_AdventurerProps.asset
  - Assets/LoadResources/Textures/Building/Town/town_center_square_prop_palette_1.asset
  - Assets/LoadResources/Textures/Building/Town/town_center_square_window_mask_1.asset
  - Assets/Settings/TownCenterSquareBattle.asset
  - Assets/Settings/TownCenterSquarePanorama.asset
  - Assets/Scenes/TownCenterSquare.unity
  - Assets/LoadResources/Fbx/Building/Town/TownCenterSquare_CombinedMeshes.asset
  - Assets/LoadResources/Materials/Building/TownCenterSquare/
  - Assets/LoadResources/Prefabs/Town/Building_Town_CastleMarketSquare_1.prefab
  - Assets/LoadResources/Fbx/Building/Town/CastleMarketSquare_CombinedMeshes.asset
  - Assets/LoadResources/Materials/Building/CastleMarketSquare/TownCanalWater.mat
  - Assets/AddressableAssetsData/AssetGroups/FightScene.asset
  - Assets/Data/Excel/excel_fight_scene[战斗场景].xlsx
  - Assets/Resources/JsonText/FightScene.txt
  - Assets/Data/Excel/excel_fight_type_infinite_info[战斗-无尽模式].xlsx
  - Assets/Resources/JsonText/FightTypeInfiniteInfo.txt
  - Assets/Scripts/Bean/Game/FightBeanForInfinite.cs
  - Assets/Scripts/Component/Handler/WorldHandler.cs
  - Assets/Scripts/Component/Manager/WorldManager.cs
---

# 预制场景接入战斗

## 1. 确认接入范围

场景导入沿用现有战斗镜头和游戏逻辑，通过场景资源、战斗预制体、Addressables 与场地配置完成接入。镜头和其他玩法代码改动以用户明确提出的需求为准。

1. 读项目 `CLAUDE.md`，确认源 prefab、目标模式、世界、难度及普通/BOSS 分支。区分「可从战斗测试工具加载」「加入现有场地池」「某模式专用」三种结果。终焉议会在 `WorldHandler` 走单独的 `LoadDoomCouncilScene`，先查实际入口。现有建筑已完成时，从它的正式 prefab 开始；还在参考图建模阶段时读 [场景制作流程](../blender-scene-from-reference/SKILL.md)。
2. 查源 prefab 的当前引用、模型依赖、地面高度、镜头可见范围，以及目标模式的道路数量和长度。先记录现有用户改动。编辑 Unity 序列化资源前，按 [连接流程](../unity-mcp-connection/SKILL.md) 确认实例和编辑器状态；通过 Unity 的 prefab/AssetDatabase API 修改并保存，回读确认。

3. **单张贴图缩小**。导入 3D 战斗场景前，先按材质与 UV 的实际用途区分独立贴图和图集。将多块纹理打包到同一张图供模型分区采样的图集（如 `embervault_pixel_atlas.png`）保留原始尺寸。独立贴图的源文件任一边超过 256 像素时，用项目的[像素图编辑器](../pixel-image-editor/SKILL.md)把宽高缩到原尺寸约 1/8。2048×2048 → 256×256，1024×1024 或 1028×1028 → 128×128，512×512 → 64×64。非方形贴图选接近目标且能保持原宽高比的网格档位。没有合适档位时先确认目标尺寸。仅盘点已有资源时，列出超限贴图的路径和尺寸，标明哪些是图集，待用户选定独立贴图后再处理。
   - 从 Unity 菜单 **Custom → 工具弹窗 → 像素图编辑器** 打开工具。步骤①载入源图并设置目标网格宽高，以磁盘源图尺寸计算目标。步骤②居中适配，选「最近邻颜色」，关闭「限制最终颜色数」，确认整张图没有裁切或补边后转换。步骤③以 **×1** 导出 PNG 并回读文件尺寸。
   - 替换已有 PNG 时保留路径和 .meta。用原材质复核透明度和数据通道，法线贴图保留 Normal map 导入类型。

## 2. 生成战斗 prefab 并登记

1. 按同类战斗 prefab 建立 `Assets/LoadResources/FightScene/FightScene_<主题>_<编号>.prefab`。把源建筑作为嵌套 prefab，用包装层处理朝向、等比缩放、位置、近景切口和该场地的灯光。检查预览专用相机、后处理、UI、灯光等是否会与运行时对象叠加。普通战斗默认使用游戏天空盒。源模型含预览用天空穹顶、球体或背景面片时，在战斗包装层移除或禁用这些对象，让镜头显示配置的天空盒。源模型确需修网格时，只改故障部位并保留原材质、UV 和法线。
   - **模型碰撞体**。移除战斗场景模型上的 `MeshCollider`，递归检查嵌套预制体和停用的子物体。源预制体由其他入口共用时，优先在战斗包装层保存移除组件的覆盖。保留有明确用途的碰撞体，例如独立道路预制体上的 `BoxCollider`。
2. 顺着 `WorldHandler.LoadFightScene` 核对运行时摆放。普通战斗会重设根的位置及旋转，根 Z 由 `-(sceneRoadNumMax - sceneRoadNum) / 2f` 偏移；需要保留的美术摆放写在子层。道路由运行时另外加载和缩放。普通战斗分支会确保根节点有 `ScenePrefabForFight` 并调用 `InitSceneData`，场景实例的动态表现统一挂在该组件；其 `enableSkyboxMotion` 默认关闭，只有天空石台等明确需要动态天空盒的预制体才启用并配置曝光/偏航速度。以实际道路格、生成点和地面高度检查覆盖范围、穿模、悬空及 Z-fighting；多种路数都要检查，包含可支持的最大路数。
3. 用 Unity API 把包装 prefab 登记到 Addressables 的 `FightScene` 组，地址使用项目完整资源路径（含 `.prefab`）。核对 GUID 与地址唯一且对应同一资产，嵌套建筑、网格、材质、贴图及特效依赖可解析。不要为了此类加载另加一个 Build Settings 场景。

4. 终焉议会及暴力说服复用 Common 组的 `DoomCouncilScene.prefab`。建筑挂在议会场景根节点下，随战斗分支的根变换定位。`ScenePrefabForDoomCouncil` 根据主相机位置隐藏近侧围墙，保留原有投影，东侧用低墙剖视。两种模式均保持关门，普通议会的 `Board` 限制角色走路和突进。`LoadDoomCouncilScene(forBattle: true)` 调用 `SetForBattle` 切换讲台墙剖视规则。大厅缩短时从门端调整，保留讲台与后墙的原有间距。暴力说服使用单路 7 格部署区，议员以世界 X=8.1 为出生中心（±0.25 随机偏移），从末格与关门之间入场。议会分支用 `MaterialPropertyBlock` 为地毯上方的棋盘指定酒红 `#621C2E`、暖铜 `#C29158` 与 `0.35` 不透明度。

## 3. 配表、绑定模式与兼容旧档

1. 读 [配置表读写](../excel-io/SKILL.md)。通过项目 `.claude/scripts/run-python.ps1` 使用 openpyxl 修改 `Assets/Data/Excel/excel_fight_scene[战斗场景].xlsx` 的 `FightScene` 工作表。检查已用 ID 与编号规则，新增行按 ID 升序。`name_res` 填 prefab 文件名（含扩展名），加载时与 `PathInfo.FightScenePrefabPath` 拼成完整 Addressables 地址。`skybox_mat` 优先选用 `Skybox` 组中已登记的 `Assets/FrameWork/Materials/Skybox/` 材质，按构图填写 `skybox_rotate`。现有材质无法满足明确的美术需求时，优先把新天空做成兼容旋转参数的天空盒材质并登记到同组。按画面需要配置环境光、雾、景深、道路颜色/透明度和 `Details` 变体。`camera_move_limit` 用 `x:min,max&z:min,max` 配置实际相机世界 X/Z 范围，可按轴省略；默认 X=3~8、Z=-4.5~-1，竞技场 50001 配 `z:-4,-1`。
2. 按入口更新目标场地配置，核对 `FightBean.fightSceneId` 最终取值。挑战100勇士的 `FightTypeChallengeHundredInfo.fight_scene_ids` 使用逗号，征服的 `FightTypeConquerInfo.fight_scene_ids` 和 `fight_scene_boss_ids` 使用 `&`。无尽用 `FightTypeInfiniteInfo.fight_scene_id` 按世界和难度指定单一 `FightScene` ID，0 或留空回退同难度征服 BOSS 场地。按 [传送门流程](../portal-system/SKILL.md) 核对专用场地只由目标正式战斗入口选用。
3. 检查已有传送门。城镇中心广场、城堡市集和高地城墙迁入独立号段后，[传送门存档](../portal-system/SKILL.md)和[战斗测试偏好](../test-system/SKILL.md#战斗场景测试-fightscenetest)在读取旧数据时共用 `FightSceneCfg.MigrateLegacySceneId`。`FightBeanForInfinite.InitData` 在进场时优先读取当前无尽场地，因此新旧无尽传送门均使用专属配置，旧冻结值仍可用于回退。征服只懒补缺失场地，挑战100勇士通过 `GetChallengeHundredFightSceneId` / `IsMatchFightScene` 在冻结场地已移出配置池时重选。核对征服首战和决战、无尽测试入口以及无尽传送门的进场结果。
4. 用项目 Unity 导出器同步本次改动的表到 `Assets/Resources/JsonText/`，包括模式表；通过 `ExcelUtil.ExcelToJsonItem(FileInfo, jsonFolderPath)` 定向导出时，实际回读 JSON，防止导出静默失败或拼错中文文件名。核对两端的行、字段类型和 ID 都一致，清理此次临时备份。只修改数据行时沿用已有 Bean。

## 4. 检查画面与控制

| 症状或检查点 | 做法 |
|---|---|
| 沙地、墙面有细亮线 | 先在同机位分别关道路渲染、可疑模型投影和主光阴影，找出是哪一层产生亮线。若来自装饰洞顶或岩肋的实时阴影缝，只关相关渲染器的 Cast Shadows，再调主光、补光与环境光；保留必要的场景和角色投影。 |
| 屋檐、砖面闪烁 | 检查同段内外表面、相邻段端面及双面材质。用网格平面与投影重叠验证共面，再收边或去掉重复面。保留镜头能看到的切口端面，验收缩进后有无明显缝隙。 |
| 火盆、壁炬需要动态火焰 | 先找已有 prefab，例如 `Effect_Fire_7`。需要替换模型火焰时，仅拆旧火焰与火星几何，保留火具、炭块和合适的灯光。按火具的实际锚点挂实例，并核对发射朝向。 |
| 粒子缩小后变细、变长或散开 | 读取实例最终 `lossyScale`，包含外层战斗 prefab 的缩放。对 `Effect_Fire_7` 的等比 `Hierarchy` 缩放，世界空间主火、火星和烟要用**共享原版值 × 最终比例**计算重力及速度上限；初速度已随层级缩放，局部空间 Glow 不做这项补偿。只覆盖各使用场景的实例，源建筑与战斗包装层比例不同时分别核对。用相同随机种子、相机和多个时间点对比；其它粒子先实测模块行为再确定缩放规则。 |
| 镜头到边界露出切口或模型背面 | 在 `FightScene.camera_move_limit` 按 `x:min,max&z:min,max` 配置实际相机世界范围，代码按跟随偏移换算锚点限位。开场及 WASD、鼠标拖拽共用 `ClampCameraTargetPosition`；只收窄目标场地，不写道路数特判。检查四周、切口以及近景遮挡。 |
| 光照或景深与预览不同 | 用运行时的环境光、道路材质参数、雾、镜头和 Volume 设置作对照。优先按场景配表调节；道路透明度来自 `road_alpha` 经 MaterialPropertyBlock 设置的 `_Alpha`，空值或 0 回退为 0.5。检查前后景层次以及全排单位、网格和技能提示的辨识度，退场后检查全局渲染设置是否还原。 |

## 5. 验收与交付

- **编辑模式**：回读 prefab、Addressables、Excel 和导出 JSON。核对目标模式/难度、普通及 BOSS 分支、有效与失效的旧冻结场地。检查依赖、相机锚点、边界画面和粒子表现。重新打开保存后的战斗 prefab，确认模型层级（含嵌套和停用子物体）中的 `MeshCollider` 数量为 0。用战斗机位确认天空盒在开阔处和镜头边界均可见，核对预览背景模型的显隐。如改了 C#，检查 Unity 编译与 Console。编辑模式截图或模拟要注明覆盖范围。
- **实际战斗**：按项目规则由用户手动 Play。给出可操作的复测路径，覆盖实际入口、新旧传送门、可支持的最大路数、镜头移动、放置及刷怪、退场重进。没有 Play 反馈时，把实际运行效果标为待验收。
- **收尾**：在 Unity 项目目录运行 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".claude/scripts/check-watched.ps1" -Json`，对未跟踪的新资源补查 `watched_files`，同步受影响的项目指南。说明新增场地 ID、绑定范围、实际通过的检查与待复测项。

需要查此次实际接入的参数、诊断过程或复测方法时，读 [Embervault 接入案例](references/embervault.md)。

## 圣战余烬 · 编辑器战斗测试

- 在 `TestScene` 打开 Launcher 的「战斗场景测试 → 普通模式 → 基础设置」，从「测试场景」选择 `[170001] 圣战余烬`。下拉列表已打开时可点刷新。「开始战斗测试」在手动进入 Play 后使用。
- 配置的 `name_res` 为 `EditorTests/FightScene_HolyWarAftermath_1.prefab`。战斗包装位于 `Assets/LoadResources/FightScene/EditorTests/`。在 Unity 编辑器的 Test 战斗中，`WorldHandler.LoadFightScene` 从该项目路径实例化。此场地不登记 Addressables，征服普通及 BOSS、挑战、无尽场地池均未引用。灰天天空盒沿用已登记的 `Skybox_4.mat`。
- 可编辑源工程为仓库根的 `资源/建筑/圣战余烬/Scene_HolyWarAftermath_1.blend`。两张场景图集和烟团贴图已打包。Blender 烟源使用内置粒子缓存，从预热后的第 244 帧打开。源 FBX 保留 614 个网格对象和 55 份网格。美术 prefab 位于 `Assets/LoadResources/Prefabs/Battlefield/`。两侧近景剑戟的露出高度约 0.93、0.85 米，后方兵器和旗帜缩至原尺寸的 50%–56%。教堂窗后有暗石内墙、侧墙与后殿，灰色天空墙向下延至 −40 米。
- 场景里的三根远烟柱使用 Unity `ParticleSystem`，共用 `cloud_2x2_soft_AB.mat`。每秒每处发射约 4 个烟团，先上升，再顺风偏移、膨胀并淡出，每处上限 72。`Windblown smoke` 老烟片在美术 prefab 中禁用，用其枢轴校准烟源。验收上升时在两个采样时刻按粒子随机种子匹配同一烟团，核对高度增量。
- 9 面立旗、近景剑戟上的两条绑带和倒地的残旗都随风摆动。Blender 的 `FlagWind` 点属性记录摆幅和从固定端到自由端的位置，Unity 将这两项烘入 Color32 的 R、G 通道。布面、包边和徽记共用权重，杆身、金属及绑结的摆幅为零。美术预制体使用 `HolyWarAftermath_BannerMeshes.asset` 的五种网格和 `HW_BannerWind.mat`。战斗分区中仅 `Ridge -2/-1/0/1`、`Far 0/2` 含立旗，按源物体变换、顶点位置与 UV0 匹配后写入权重，并给包围盒留出布尾摆动空间。验收时固定烟和云，对照两个风动时刻，检查差异只出现在布面。正式材质的 `_PreviewTime` 为 −1。
- 战斗平台的 18 个地面块共用连续平铺的俯视灰烬泥地图块。图集保留细碎灰粉、泥裂、浅印与四边衔接，检查时从战斗机位同时取近景和棋盘边缘。浅水两层沿用原网格，湿土与反光的透明度分别为 0.14、0.18，渲染队列依次为 2995、2996，先于棋盘绘制。
- 天幕的 `HW_Env_Clouds.mat` 使用 `Game/Scene/HolyWarClouds`。上层云纹随游戏时间向画面右侧平移，速度为每秒云带宽度的 0.006；首尾交叠过渡，地平线与低雾补底片使用固定 UV。云天图集底缘和补底色带须一起检查，避免横向重复的轮廓或竖向拉丝。验收时在临时渲染器的属性块将 `_PreviewTime` 分别设为 0、8 秒对照，正式材质设为 −1。Blender 源材质的云纹也随时间轴移动。
- `FightScene[170001]` 的 Gaussian 景深从相机深度 12.5 米开始，44 米达到最大半径 1.15。线性灰雾为 `#797B86`，范围 15–145 米。编辑器实拍用开启后处理和深度纹理的战斗机位，在固定云纹和烟团的情况下分别开关雾与景深，核对棋盘清晰、远丘与教堂逐渐变淡。
- 战斗包装将美术根沿 X 平移 5.5 米。400 件后排武器与旗帜、100 块中后景碎石复用 13 个专用低模；近景沿用完整网格。将后排组与全部碎石按深度和横向 12 米分区合并成 13 份单材质网格，共 46,108 个三角面。烘焙时使用相对战斗包装的世界变换，保留位置、法线、UV 与索引，关闭合并网格的 CPU 可读性和阴影投射。用相同机位、素材、阴影条件与逐件显示版本对照，再回读网格和材质。用显眼的纯色清屏检查天际线，覆盖一路和六路的镜头四角。
- 开场机位为 `(5.5, 3.5, -5)`，水平限位 `x:5.5,6.5&z:-5,-3.7`。十格六路棋盘位于平坦的泥地上方；一路时场景根随原战斗逻辑移至 Z=-2.5。环境光为 `#9698A5`，道路色为 `#464047`、`#958A85`，透明度 0.2。手动 Play 可复核首尾格落子、刷怪、烟柱和重开场地。

## 夜晚场景动态月光

- `Moonlight_Beam` 挂在各预制体的对应 `Details` 分支下，随 `details` 切换显隐。各实例共用 `Assets/LoadResources/Mesh/Mesh_ForestMoonlight_1.asset` 和 `Assets/Shaders/Shader_ForestMoonlight_1.shader`，月光材质按夜晚分支拆分并放在 `Assets/LoadResources/Materials/Scene/`：树林晴夜使用 `Mat_ForestMoonlight_1.mat`，树林雨夜使用 `Mat_ForestRainMoonlight_1.mat`，沙漠夜晚使用 `Mat_DesertMoonlight_1.mat`，平原夜晚使用 `Mat_PlainMoonlight_1.mat`，夜晚花海使用 `Mat_PlainFlowerSeaMoonlight_1.mat`，峡谷夜晚使用 `Mat_WildernessCanyonMoonlight_1.mat`。6 个夜晚场景 ID 均可独立调参，互不影响。一个 MeshRenderer 用四个三角形绘制空中柔边斜束和贴地柔光，顶点色 R 区分两部分。单 Pass URP Unlit 材质分别控制空中和地面的颜色及亮度，地面近似加色。
- 各场景材质的初始值均沿用树林手调参数。周期 4 秒，空中光束强度 0.35，地面柔光亮度 0.20。「光束收束强度」`_BeamTightness` 范围为 0–1，Shader 默认 0，材质使用 0.1，空中和地面的有效宽度约为原来的 91% 和 94%，保留横向柔边和峰值亮度。
- 透明物体按棋盘 2998、月光 2999、角色 3000 绘制。月光在棋盘之后混合，光色跨棋盘边界连续，角色在月光之上。共享 `MatFightSceneRoad` 只调整渲染队列及 `_QueueOffset`，棋盘颜色和透明度继续由场景配置驱动。
- 各分支的 Global Volume 使用优先级 10、权重 1，共用 `Assets/Settings/ForestNightColorProfile.asset`，调色参数见 [环境渲染指南](../../agents/system-volume.md#关键约定)。树林两个夜晚分支、沙漠夜晚及平原两个夜晚分支停用旧 `MoonShaft_1`，保留原方向灯、雾、雨效和水洼。峡谷保留方向灯、补光和原有雾配置，体积雾为空。
- 光束网格从上端到下端的水平偏航约为 132.59°。主方向灯沿用树林晴夜和雨夜的 135° 偏航。沙漠 `20002`、平原 `40002`、夜晚花海 `40004` 从 315° 转到 135°，保留 30° 俯角。峡谷 `70002` 的 `Moonlights/Moonlight` 从约 57.529° 转到 135°，保留约 48.234° 俯角及原阴影设置，继续使用原无影补光。

| FightScene ID | 预制体与分支 | `Moonlight_Beam` 局部位置 |
|---|---|---|
| 10002 树林夜晚 | `FightScene_Forest_1.prefab` · `Details/Night` | `(0,0,2.5)` |
| 10004 树林雨夜 | `FightScene_Forest_1.prefab` · `Details/NightRain` | `(0,0,2.5)` |
| 20002 沙漠夜晚 | `FightScene_Desert_1.prefab` · `Details/Night` | `(0,0.012,2.65)` |
| 40002 平原夜晚 | `FightScene_Plain_1.prefab` · `Details/Night` | `(1.35,0.015,2.6)` |
| 40004 夜晚花海 | `FightScene_Plain_1.prefab` · `Details/NightFlowerSea` | `(1.35,0.015,2.6)` |
| 70002 峡谷夜晚 | `FightScene_WildernessCanyon_1.prefab` · `Details/Night` | `(1,0.01,3)` |

平原的 `Details` 还有本地 X 偏移 `+0.85`。在 `TestScene` 的 `Launcher` 依次选择上述六个普通战斗测试，手动 Play 检查光束缓动、地面落点、棋盘与角色辨识度，确认树木、岩石或角色的阴影沿月光方向投射。拖动镜头复核遮挡和叠放，用较少路数确认地形偏移后的落点。`10004` 检查雨效、水洼和反射，`40004` 检查花海的色彩和可读性。切换白天分支时核对月光和调色随夜晚分支关闭。

## 平原场地布置

- `FightScene` ID `40001–40007` 共用 `FightScene_Plain_1.prefab`。地面、远山、树、岩石、草、特效与详情节点在根下沿 X 正方向偏移 `0.85`，使它们一起贴合地形。运行时道路按自身世界坐标生成。
- `InitFightSceneCamera(fightData)` 让平原原始开场目标取 X=5、Z=3，再经 `ClampCameraTargetPosition` 应用 `camera_move_limit`；默认配置下锚点保持 `(5,0,3)`，实际相机世界 X=5、Z=-5，整体画面相对默认 X=3 向左移 2 个场景单位。
- `Tree` 的 15 株近中景树和 `Ridge Tree Line` 的 139 株远树都嵌套深青绿版 `Building_Tree_2D_7_1`，使用独立材质 `Mat_Building_Tree_7_1` 和贴图 `tree_128_7_1.png`。原有 150 株在保留树脚位置的前提下等比放大 1.5 倍，另外在开场镜头左右边缘的道路外各补两株，沿纵深错开。`West Fill` 与 `East Fill` 和原林带前后交错，`Central Hill` 的 7 株树沿中央坡面分布，远树关闭投影。白天平原可见整条林带，其余变体使用各自配置的雾距。
- `Rock` 下的 18 个无碰撞实例使用 `Building_Rock_Plain_1–3`，其中 5 块大岩石和 2 组碎石分布在远坡，沿坡面微倾斜。源 OBJ 位于 `Assets/LoadResources/Fbx/Building/Rock/`，分别为贴地主岩、楔形小岩和碎石组，裸岩和苔藓各有一个材质槽。`Wild Grass` 将 351 张草卡烘焙到 `Mesh_Plain_WildGrass_1`，共用现有 `grass_1.png` 和 `FrameWork/URP/GrassWindSway`，在路边与坡上成簇分布。
- `Ground/Ground_1` 的显示表面由 `Mat_GroundTerrain_1` 按高度图在 GPU 位移。摆放景物时，以网格顶点采样 `TerrainHeightmap_2.png` 并在相应三角面内插值，再按预制体枢轴和材质偏移对齐树根、岩底和草卡两侧根脚。岩石最靠近道路的边界局部 Z 约 `7.80`，草簇布置在最大 6 路及出入口之外。
- 地表底图为 `ground_8_256x256.png`，使用偏青绿的连续短草，保留少量低对比的小露土擦痕。`_BaseMap` 平铺 `(12,-12)`、偏移 `(0.25,0.50)`。Unity 导入为 256×256，使用镜像环绕、三线性过滤、MipMap 和 8 倍各向异性。
- 四种平原变体（`40001–40004`）主光强度均为 `1.6`，阴影强度均为 `0.75`。白天色温为 `6500 K`、俯角为 `43°`；夜晚保留冷蓝月光与原有方向。地表材质的 `_BaseColor` 为 `(0.75, 0.74, 0.78, 1)`。白天道路色为 `#30481C` / `#57752E`，透明度为 `0.28`。夜晚道路色为 `#243B25` / `#4D6941`，透明度为 `0.29`。
- 四种平原变体均使用原景深 `Bokeh/180/12`。后续平原光照和地表调色沿用这组景深做对照。在 `TestScene` 的 `Launcher` 选普通战斗测试 `[40001] 平原_1`，用 6 路、长度 10 手动 Play，检查地表亮度、景深和棋盘格辨识度。
- 白天平原与白天花海（`40001/40003`）均使用线性雾 `#D4F0FF`（30–180）、环境光 `#A8B6C4`，体积雾为空。夜晚平原与夜晚花海（`40002/40004`）均使用线性雾 `#101A30`（20–60）、环境光 `#AABFE0`，体积雾均为空；不再使用旧夜晚花海/平原的 6–16 近距离雾与 `0.06` 体积雾。雾和环境光按 `FightScene` 行配置，共享 `ForestNightColorProfile` 不因平原单独修改。
- `Details/DayFlowerSea/FlowerSea` 与 `Details/NightFlowerSea/FlowerSea` 当前均使用「团簇分布」布置 40,000 朵花，`scaleRange` 为 `0.3–0.4`，团簇数分别为 450、446，世界半径随机区间均为 1.5–3，团心聚集程度 0.26，散花比例 15%；`gridCells` 在团簇模式下不生效。可通过 `FlowerSeaInstanceRenderer` 的「分布方式」切换随机抖动网格、均匀错列与团簇分布。
- 正式战斗每次进入时，`ScenePrefabForFight.InitSceneData` 会在 Details 激活前用独立 `System.Random` 重置所有花海的 `randomSeed`，并从各自 `atlasGrid`（当前为 8 列 × 4 排）中随机选择 1 排，将该排全部 8 格写入 `atlasSelectedCells`；每朵花再按现有逻辑从所选排的 8 个花型中随机。预制体原先固定选择最上/最下排只用于编辑器预览，运行时不得把该固定排当作随机池。分支随后由 `OnEnable` 自动生成一次，无需额外调用 `Generate()`。
- 花海真实投影由画质设置「场景杂物阴影」（UIText `42007`、`GameConfigBean.sceneClutterShadow`，默认关闭）控制。进场时无条件应用配置；切换时 `UIGameSettingForDisplay` 经 `WorldHandler.GetCurrentScenePrefab<ScenePrefabForFight>(Fight)` 调 `SetFlowerSeaShadows`，只修改所有花海的 `castShadows`，不重新 Generate、不改变随机结果。`shadowRadius` 保持组件原值；40,000 朵花开启全量投影仍有明显 GPU 成本，需手动 Play 实测。
- 白天花海的 `Details/DayFlowerSea/PetalDrift` 嵌套 `Effect_Leaves_1.prefab`，用于配置花瓣尺寸、发射范围和漂移速度。`ScenePrefabForFight.InitSceneData` 运行时将该实例复制到 `NightFlowerSea`，供夜晚和萤火虫同时播放。昼夜用同一份 `FlowerSeaPetalColors`，按各自选中的图集行设置粒子 `startColor`，在 Details 启用和粒子预热前生效。配色按 UV 自下而上依次为紫、米白、蓝、红。预热后以每秒 9 片循环发射，沿战场横向慢漂并渐隐。手动 Play 进入 `40003` 和 `40004`，检查开场花瓣和地面花色、夜晚花瓣与萤火虫的辨识度。

### 平原雨天分支

| FightScene ID | Details 子节点 | 场景 |
|---|---|---|
| `40005` | `DayRain` | 平原白天下雨 |
| `40006` | `DayFlowerSeaRain` | 平原白天花海下雨 |
| `40007` | `NightFlowerSeaRain` | 平原夜晚花海下雨 |

- 三个分支在预制体内默认停用，由 `FightScene.details` 选择启用。各自嵌套树林同款 `Effect_Weather_Rain_Hard_1`，保留雨滴涟漪，发射中心换算到预制体 X=5。环境音统一使用雨声 `2000002`。
- 白天两个雨天分支使用 `Skybox_4`、线性雾 `#9FB6C2`（18–80）、环境光 `#93A5B1`，方向灯强度为 `1.0`。雨夜沿用夜晚花海的 `Skybox_6`、雾距、月光、调色与萤火虫，环境光为 `#8A9CBD`。两个花海雨天分支各有 `PetalDrift`，花瓣随进场随机选定的花色染色。
- 每个雨天分支的 `Puddles` 复用树林昼夜对应的材质和 `PlanarReflection`，各含 4 个水坑。按地形网格及高度图采样，水坑覆盖范围内地面均为 Y=0。水面与反射平面同高 Y=0.02，沿用水洼着色器的涟漪和 ZWrite Off。白天两组的 `Puddle_3` 局部 Z 为 2.7，让两路与六路的棋盘内都能看到水坑。
- 世界 1 征服难度 7（`1000007`）的普通关场地池包含这三个 ID。在 `TestScene` 的 `Launcher` 选择普通战斗测试，分别手动 Play 检查雨效、水坑涟漪和花海辨识度。在白天 `Puddle_3` 或雨夜 `Puddle_1` 附近放置魔物，核对脚边倒影和棋盘可读性。切换雨天与晴天，检查反射跟随分支切换。

## 地下宫殿决战场地

- `FightScene` ID `30001` 使用 `FightScene_Palace_1.prefab`。`Ground/Ground_1` 的地砖原平面 Y 为 `-0.0001`，位于地毯与战斗棋盘下方。材质 `Mat_UndergroundPalaceFloor_1` 保留 `Mat_Ground_4` 的地砖贴图、平铺与光照设置，通过 `Shader_UndergroundPalaceFloor_1` 在 URP Lit 雾化前混入倒影。材质倒影强度为 0.82。
- `PlanarReflection` 使用地板渲染器的包围盒顶面作为镜面。地板在 Water 层，镜像相机使用 `URP-Performant-Renderer`，纹理高度 256，远裁剪 38，镜头静止时每秒最多刷新 12 次。所有场景的镜像相机均创建为独立物体，不继承接收水面或地面节点的缩放，禁用时由组件显式销毁。编辑模式出图可在临时实例上先生成镜像相机纹理，再渲染主镜头。场景内核对时可从 `TestScene` 选择 `[30001] 地下宫殿`。

## 玫瑰宫殿决战场地

- `FightScene` ID `30002`，Addressables 地址 `Assets/LoadResources/FightScene/FightScene_Palace_CrimsonCrown_1.prefab`。内嵌 `Building_Palace_CrimsonCrown_Cutaway_1`，子层位置 `(5.5, -0.0435, 4.72)`、Y 轴旋转 `180°`、缩放 `(0.68, 0.58, 0.58)`，保留战斗所需的横向间距。两侧柱心局部 X 为 `±10.17`，柱本地缩放 `(0.75, 1, 0.85)`，柱旗与柱身留约 `0.013` 战斗场景单位。用角色站姿约 1 单位校准家具，长椅、花盆和王座等比世界缩放分别为 `0.45`、`0.43`、`0.36`，对应长椅坐面高约 `0.41`、王座高约 `1.58`，王座底面贴台顶。
- 战斗版 12 座烛台共用 `Assets/LoadResources/Fbx/Building/Palace/CrimsonCrown_BattleCandelabrum.asset`。用图集 UV2 去掉原网格的 186 个火焰三角面，补同图集金色轴杆连接中间烛座。烛台等比世界缩放 `0.30`，烛芯高约 `0.69`，第二排局部 Z `8`，第三排仍落在台阶前平地。36 个烛芯各自嵌套 `Effect_Fire_7`，只开启主火和 Glow。火焰局部缩放 `0.19`，主火世界空间重力和速度上限按最终 `0.057` 比例补偿。其中 10 座带烛光。大厅 6 盏点光强度为 `1.02`、范围 `2.65`，王座台 4 盏为 `1.4`、范围 `3.15`，在地毯两侧和王座台形成局部暖光。
- 战斗平地的地毯保留红色织纹和两侧金边，移除中央花纹。`CrimsonCrown_BattleRoyalDais.asset` 把大厅局部高度 `0.074` 的两张地毯三角面分到独立材质槽，使用 `Mat_Building_Palace_CrimsonCrown_CombatCarpet_1` 和 `palace_crimson_crown_combat_carpet_1.png`。战斗包装层整体上移后，地毯世界 Y 约为 -0.00058，贴近魔物落子平面 Y=0，并低于棋盘格平面 Y=0.0001。两侧石砖保留原有高度差。台阶和王座台继续使用原渲染资源。战斗包装层以组件移除覆盖清理模型的 `MeshCollider`。
- 战斗预制体将暖色主光 `Warm evening key` 的世界欧拉角设为 `(48°, 28°, 0°)`。主光强度为 `0.58`，冷色补光强度为 `0.17`，让窗边、柱廊和大厅中轴保留明暗层次。参考森林白天场地，阴影朝棋盘深处投射。地毯已贴近落子平面时，用同一机位对比主光方向，区分地面落差与影子在画面中的分离。
- 世界 1 征服难度 2–10 的决战池包含玫瑰宫殿。场地选择列表使用 `FightScene.remark` 作为显示名。`30002` 使用 `Skybox_6`、环境光 `#776468`、道路透明度 `0.1`、景深 `Bokeh/280/12`，场地雾和体积雾留空。
- 已在编辑模式按战斗根节点偏移回读 2–6 路的地面和出生区，核对 8 面柱旗、王座底面、12 座烛台的连接件与 36 个火焰实例。实机验收可在 `TestScene` 的 `Launcher` 选战斗测试场景 `[30002]`，手动 Play 查看角色与王座比例、烛火、放置、出怪和镜头边界，再用新征服传送门验证最后一关切换。

## 城镇中心广场 BOSS 场地

- `FightScene` ID `100001` 沿用 `FightScene` 组中的 `Assets/LoadResources/FightScene/FightScene_TownCenterSquare_1.prefab`，GUID 为 `14fb7348b4577e8409dd2970bcdeadf3`。战斗根以单位变换嵌套 `Assets/LoadResources/Prefabs/Town/Building_Town_CenterSquare_Optimized_1.prefab`，根位置由 `WorldHandler` 按路数调整。喷泉中心在 `(5.5, -0.047, 10.65)`，西侧公会和东侧补给摊沿街摆放，罗盘 `Wayfinder Compass` 在战斗中关闭。
- `FightScene` 第 100001 条用 `TFF_Skybox_Sunset_01A.mat`、旋转 `0,0,0`、环境光 `#64749D`、线性雾 `#D79B91`（15.8–51）。保留道路透明度 `0.26`、默认镜头范围和 `Bokeh/240/12`。包装下的 `Town Twilight` 全局 Volume 仅叠加泛光、色彩调整、暗角和色调映射，优先级 10，使用 `Assets/Settings/TownCenterSquareBattle.asset`。战斗景深由游戏相机与配表控制。
- 正式展示场景 `Assets/Scenes/TownCenterSquare.unity` 共用优化版建筑，单独启用罗盘和 `Town Square Camera`，使用 `Assets/Settings/TownCenterSquarePanorama.asset` 的高斯景深。不要把展示相机或展示 Volume 带入战斗。
- `Building_Town_CenterSquare_Editable_1.prefab` 保留完整可编辑布局与 130 个可见网格渲染器，依赖原始 `Building_Town_CenterSquare_1.prefab` 和 `TownCenterSquare_CombinedMeshes.asset`，不引用战斗包装。基础建筑继续使用原 FBX 和 Blender 源工程，新增 18 件道具的独立源模型为仓库根 `资源/建筑/Building_Town_CenterSquare_AdventurerProps_1.glb`。
- 优化网格在 `Assets/LoadResources/Fbx/Building/Town/`，`TownCenterSquare_Architecture.asset` 和 `TownCenterSquare_Streets.asset` 按材质、街区合并并筛去采样视角不可见的建筑面，`TownCenterSquare_Shadows.asset` 存储按主光方向筛选的投影面，`TownCenterSquare_AdventurerProps.asset` 供独立道具使用。战斗中保留 44 个可见网格渲染器、15 个 ShadowsOnly 渲染器、11 盏灯和 27 个喷泉粒子系统。改动建筑、镜头范围或主光方向需以可编辑版重做受影响网格，核对正面、倒影和投影。仅修改可编辑版不会更新战斗。
- 三个水面均在 Water 层，使用 `FrameWork/URP/WaterSimple`。仅 `Canal water` 启用 `PlanarReflection`，引用自身 MeshRenderer，取水面包围盒顶面。镜像纹理高 192，静止时上限每秒 12 次，视锥外跳过。`URP-Performant-Renderer` 镜像相机的遮罩排除 Water、UI、Road 和 WaterReflectionDetail，远街细节及喷泉粒子仅在主画面可见。两层喷泉水面使用环境反射。
- 1920×1080、Ultra 编辑模式，六路开场用正式配置、棋盘和后处理实测 262 次 Draw Calls、238 批，模拟镜像刷新为 287 次、263 批。未计角色、战斗 UI 和技能特效。
- 城镇中心广场是世界 1 征服难度 1 的固定决战场地，也是难度 2–10 的候选场地。各档场地池见[征服模式](../conquer-system/SKILL.md)。新生成场地时等概率抽取并冻结，已有传送门沿用有效的 `bossFightSceneId`。
- 手动验收时，在 `TestScene` 的 `Launcher` 选「战斗场景测试 → 普通模式」及 `[100001] 城镇中心广场_BOSS`，以 6 路、长度 10 检查棋盘、落子、刷怪和镜头边界。在同一画质和机位记录静止及拖镜头时的 Batches，检查桥边倒影是否贴合水面，以及喷泉水波、高光与粒子是否照常显示。河道可见并刷新时，Frame Debugger 应只有河道的镜像相机。征服 BOSS 测试按对应难度的场地池抽取。

## 城堡市集普通测试场地

- `FightScene` ID `110001` 是「城堡市集」的独立号段起点。预制体在 Addressables 的 `FightScene` 组，独立地址为 `Assets/LoadResources/FightScene/FightScene_CastleMarketSquare_1.prefab`。通过普通战斗场景测试入口选用。
- 战斗包装内的模型根实例 `Castle Market Square` 局部位置为 `(5.5, -0.008, 5.74)`，等比缩放 `0.70`。广场圆环中心沿建筑纵向偏移 `-3.20`，6 路时对应棋盘中心 `(X=5.5, Z=3.5)`。切换为 2 至 5 路时，场景跟随棋盘的运行时纵向偏移，圆环始终与棋盘对中。
- 长椅和花坛均沿街移至源模型局部 `Y=-3.05`，花坛沿街缩至 `0.55` 倍，错开住宅门口，椅脚落在铺地上。战斗包装将两侧建筑和陈设再向外移。以街心为 X 原点，西、东中段住宅分别位于 `X=-16.15`、`+16.80`，两侧前排建筑距街心 `16.65`，长椅距街心 `10.15`，花坛和街灯距街心 `12.35`。街灯沿街坐标为 `2.60`，椅背与花坛之间的战斗世界横向净距为 `0.574` 米。
- 战斗包装将 590 个源 MeshRenderer 烘焙为 48 组合并网格，存于 `Assets/LoadResources/Fbx/Building/Town/CastleMarketSquare_CombinedMeshes.asset`。启用的 MeshRenderer 从 619 个降至 77 个。护城河 `Canal water` 使用 `FrameWork/URP/WaterSimple` 和 `PlanarReflection`，倒影强度为 `0.20`、扰动为 `0.036`、波高为 `0.09`，波纹世界尺度 `_EffectScale=2.8`，波形频率 `_WaveScale=3.8`。镜像纹理高 192 像素，静止镜头下每秒最多刷新 12 次。独立预览场景共用游戏天空材质 `Skybox_2`。
- 护城河在战斗场景中横向贯通约 108.8 米，宽约 3.25 米。水面世界 Y 为 `-0.568`，低于石岸顶约 0.56 米，镜像平面取水面渲染器上沿。河床和两岸石墙越过两侧街口，临河住宅的石基下接河床。调整河道几何时同步更新战斗包装内的城河、远景草地、广场铺装和两栋临河住宅这五组合批。用实际战斗预制体在左右极限机位检查水面与石岸是否连续。
- 手动验收时，在 `TestScene` 的 `Launcher` 选「战斗场景测试 → 普通模式 → [110001] 城堡市集」，道路长度设为 10，切换 6 路和 2 路检查圆环对中、两端落子和敌方入场。拖动镜头观察门前通道、椅背和花坛的间距，以及桥边水波和倒影。用 Frame Debugger 核对河面反射相机。

## 高地城墙普通测试场地

- 从 `TestScene` 的 `Launcher → 战斗场景测试 → 普通模式` 选用下列四个场地。它们共用 `FightScene` 组中的 `FightScene_HighlandRampart_1.prefab`，按表内 `details` 激活根节点 `Details` 下的同名子节点。可打开 `Assets/Scenes/HighlandRampart.unity` 查看默认晴天全景。

| FightScene ID | 天气分支 | 天空盒 | 火盆 | 环境音 ID |
|---|---|---|---|---|
| 120001 | 白天 `Day` | `Mat_HighlandRampart_Skybox` | 燃烧 | 0 |
| 120002 | 夜晚 `Night` | `Skybox_6` | 燃烧 | 2000001 |
| 120003 | 白天下雨 `DayRain` | `Skybox_4` | 熄灭 | 2000002 |
| 120004 | 夜晚下雨 `NightRain` | `Skybox_6` | 熄灭 | 2000002 |

- 战斗包装嵌套共用建筑 `Building_Wall_HighlandRampart_1` 并关闭两片预览天空网格。每个天气分支嵌套 `HighlandRampart_WeatherVisuals`，复用远峰、林地、林冠、两侧林坡和铁盆的原网格，按天气覆盖材质。包装内关闭源建筑的这五个渲染器和原火焰、点光，使活动分支独立控制其显示。晴天方向光 `Morning Sun` 随 `Day` 分支启停。
- 山林贴图按参考视点投影。战斗包装以六路开场相机 `(3, 3.5, -4.5)` 为中心，将远山、林地和树冠等比放远 2.3 倍。随后以场景根空间的 `Y=-1.1` 为基准，沿竖直方向将远山拉伸 1.55 倍、林地及树冠拉伸 1.30 倍，使山脚和林缘重叠。复测时将镜头推至单路右前角，观察城垛后树林纹理和山脚漏天，再对照六路开场的双峰轮廓。
- 以标准体型 2001 骷髅战士（待机约高 1.00 米）对照，建筑预制体的城垛、铺路石、东塔、旗杆和火盆按原模型的 74% 等比摆放。垛顶距棋盘约 0.97 米，塔楼石顶约 3.83 米。城垛与铺路石围绕建筑局部 `(5.5,-0.04,7.11)` 缩放，塔楼与火盆围绕 `(13.39,-0.04,7.11)` 缩放。地基保留走道纵深。`Curtain | Edge Masonry` 用原网格的同款砖补足左右两端及近侧铺地，覆盖 X=-18.5 至 30.5、铺地近沿 Z=-2.12。补前排时跳过原本藏在后墙下的窄收口砖。
- `HighlandRampart_EdgeMeshes.asset` 收录补边石材、林坡侧翼和带砂浆芯的地基。石材沿用原网格和 UV。矮墙内部 Z=7.60～7.64、Y=-0.10～0.373 的砂浆芯封住砖层竖缝，顶面低于垛口，合并在原地基渲染器中。林坡跟随 `Wooded ridges and sheltered central pastures`，从原林地左右各向内取 156 列，每隔 6 列采一条完整坡面，按每排边缘镜像延伸，保留坡度起伏和林地图集 UV。验收覆盖 1 至 6 路、镜头四角及移动途中。32:9 检查城墙两端、林坡外侧与画面底边，六路检查最后一排棋盘到后垛的净距。单路镜头移到 X=6.75、Z=-1 时检查矮墙中央的竖砖缝。
- 晴天和晴夜沿用宫殿的 `Effect_Fire_7`，从建筑局部 `(13.39,0.93,7.00)` 的炭床朝上发射，最终等比为 `0.2368`。主火、火星和烟的重力与限速按该比例从共享原值计算，主火材质变体 `Mat_HighlandRampart_BrazierFlame` 的软粒子淡出距离为 0.2368 米。暖色点光 `Brazier Glow` 的半径为 1.221 米。两个雨天分支停用整组火焰粒子与点光，把铁盆的 `Rampart_Embers` 槽替换为无自发光的 `Rampart_Charcoal`。
- 每个雨天分支的雨区为 48 × 9.3 米，每秒发射 315 颗雨粒子，`Rain Impact Plane` 位于局部 Y=-0.034。四片浅水和对应平面反射均在局部 Y=-0.023。昼雨和夜雨的水面材质分别设置 `_Opacity=0.32`、`0.37`。两种夜景沿用 `ForestNightColorProfile`，两种雨景使用 `HighlandRampartOvercast`，雨夜的阴雨调色权重为 0.72。
- 山体与林地共用 `highland_landscape_atlas.png`（1408×344）。图集上方是山体，下方是林地，每块四周留 4 像素延展边。两种材质通过贴图缩放和偏移分别取样；调整材质时同步 `_BaseMap` 和 `_MainTex` 的图集区域。
- 晴天棋盘颜色为 `#776955` 和 `#C4B091`，透明度为 `0.26`，环境光为 `#A3B0C4`。远山按 `Color:#BDCAD8&Start:20&End:440&Mode:Linear` 逐渐融入晨雾。晴天战斗景深为 `mode:Bokeh&length:160&aperture:12`，对焦距离随战斗相机取值。四个场地按各自行使用线性远雾，`volumetric_fog` 均设为 `Density:0`。切换晴天、雨夜、晴夜、昼雨并返回晴天，检查雨区和浅水随分支启停、雨中铁盆留有暗炭、放晴后火焰和暖光恢复。
- 独立场景的两台相机各自引用 `Assets/Settings/HighlandRampartPanoramaFocus.asset` 和 `HighlandRampartBattleFocus.asset`。全景对焦 15.8 米、215 mm，战斗机位对焦 8.73 米、160 mm，光圈均为 f/12。两台相机按各自的 Volume 层取样，场景雾参数与表内一致。手动 Play 时，以长度 10 分别检查 2 路、6 路的格位、核心与右端出生区，平移镜头检查墙砖清晰度、林地层次和峰顶轮廓。

## 翡翠宫殿决战场地

- `FightScene` ID `30004`，Addressables 地址 `Assets/LoadResources/FightScene/FightScene_Palace_Emerald_1.prefab`。战斗包装层嵌套 `Building_Palace_Emerald_1`，子层位置 `(5.5,-0.026,6.15)`、Y 轴旋转 `180°`、缩放 `(0.78,0.66,0.66)`。横向拓宽同时带动石墙与地基，给右侧 X=11.25–11.75 的出怪区留出间距。包装层停用屋顶、入口墙和原本位于部署区的两座前侧烛台。
- `Nave runner` 在战斗包装层局部 X 缩放为 `1.29`，毯面横跨 X=`0.8463–10.1537`，两侧离主柱基座各约 `0.1012`。10 格棋盘仍横跨 X=`0.5–10.5`，最外侧边缘跨到石砖上。毯面 Y 约为 `-0.00059`，运行时棋盘 Y 为 `0.0001`。6 路时台阶前缘 Z 约 `7.437`，在棋盘后沿 Z=`6.5` 之外。2–5 路沿用普通战斗的根节点 Z 偏移。
- 场地使用 `Skybox_6`、环境光 `#776468`、暖色主光与正面补光，棋盘浅金格 `#E0D4A0`、深绿灰格 `#344535`，透明度 `0.10`。景深沿用 `Bokeh/280/12`，使用默认镜头限位，场地雾与体积雾留空。
- 王座台只留一张居中王座。东西两翼侧廊的柱套与墙体退开共面接缝，拱肩与拱圈保留连续开口并去掉重叠面。镜头横移时检查画面左侧三处拱廊柱面。
- 建筑预制体使用一张 1024×1024 图集 `Assets/LoadResources/Textures/Building/Palace/palace_emerald_atlas_1.png` 和一个共享材质 `Assets/LoadResources/Materials/Building/Mat_Building_Palace_Emerald_Atlas_1.mat`。`Assets/Shaders/Shader_EmeraldPalaceAtlas_1.shader`（`Game/Scene/EmeraldPalaceAtlas`）保留各表面的平铺、底色、金属度、光滑度和自发光。建筑网格存放在 `Assets/LoadResources/Fbx/Building/Palace/Building_Palace_Emerald_Atlas/` 的 `Geometry_01.asset` 至 `Geometry_04.asset`。战斗包装层启用的 MeshRenderer 由 153 个减至 131 个。
- 原建筑预制体沿用既有 GUID、建筑层级和现存组件的本地 ID。战斗包装层通过嵌套覆盖控制布局、显隐、灯光和反射层。建筑模型移除了全部 60 个 `MeshCollider`，6 张长椅与王座使用原有 `BoxCollider`，战斗道路的 `BoxCollider` 由独立道路预制体提供。
- 战斗包装层停用大厅、入口、两翼和后殿原有的 23 个石砖渲染节点，在嵌套建筑的 `Floors and paving/Slate Floor Reflection` 使用烘焙后的 `EmeraldPalace_BattleStoneFloor.asset`。这个网格保留 5,516 个顶点、2,762 个三角面和图集 UV，使用一个子网格和一个材质槽。修改石砖源网格后，按上述范围重新合并，烘焙矩阵取目标节点的 `worldToLocalMatrix` 乘以源渲染器的 `localToWorldMatrix`。
- `PlanarReflection` 的 `waterRenderer` 指向同节点的 MeshRenderer，`waterLevelOffset` 为 0，镜面高度取节点世界 Y（战斗预制体中约为 `-0.022039`）。反射相机剔除 Water 层，地面出视锥时跳过渲染，静止镜头沿用每秒最多 12 次刷新。图集着色器在接收倒影的朝上表面采样纹理，地毯使用同一图集的布面参数，棋盘由战斗道路材质绘制。
- 翡翠宫殿用于世界 1 征服难度 4–10，决战池为 `30001&30002&100001&30004`。新传送门等概率抽取，已有传送门继续使用有效的冻结场地。手动验收从 `TestScene` 的 `Launcher` 选择「战斗场景测试 → 普通模式 → [30004] 翡翠宫殿_BOSS」，道路长度 10、数量 6，手动 Play 后点击「开始战斗测试」，检查棋盘、落子、刷怪和镜头移动，再以 2 路复核。

## 天空石台无尽场地

- `FightScene` ID `60001`，Addressables 地址 `Assets/LoadResources/FightScene/FightScene_SkywardTerrace_1.prefab`。世界 1 无尽难度 2–10 的 `fight_scene_id` 均为 `60001`，可从战斗模式编辑器的无尽页签调整。
- `Lights/Daylight Key` 使用纯白 `#FFFFFF`，主光强度为 `1.5`；`Sky Fill` 保持原冷色补光与 `0.22` 强度，不随主光修改。
- 用 `TestScene` 的 `Launcher` 选择无尽模式测试难度，手动 Play 检查场地加载、道路覆盖、放置和刷怪。正式入口可用已有无尽传送门验证进场场地，并用征服传送门确认普通关和决战仍从各自场地池选取。

## 荒野峡谷普通关场地

- `FightScene` ID `70001`（白天）和 `70002`（夜晚）共用 Addressables 地址 `Assets/LoadResources/FightScene/FightScene_WildernessCanyon_1.prefab`。内嵌 `Scene_WildernessCanyon_1`，子层平移 `(5.5, -0.005, 3.5)`，Y 轴旋转 `+5°`，使远处峡口对准道路中线。`Ground_Placement` 填补 `Ground_Arena` 的中央开口，保留地面渲染器，模型的 `MeshCollider` 由战斗包装层通过组件移除覆盖清理。
- 战斗包装层移除了嵌套模型的 `Sky_Dome`。白天配置 `details=Day`，由 `Details/Day/Lights` 提供暖主光和冷补光，使用 `Skybox_2`、环境光 `#8CA1AB`、线性雾 `#9EB5B3`（42–108），道路色为 `#7D7253` / `#B4A57B`。
- 夜晚配置 `details=Night`，由 `Details/Night/Moonlights` 提供冷色月光与补光。`Moonlight` 强度为 `0.4`，偏航为 135°，沿用约 48.234° 的俯角和原阴影设置。`Night Canyon Bounce` 保留原朝向及 `0.14` 强度，无阴影。夜晚使用 `Skybox_6`、环境光 `#879AC0`、线性雾 `#101A30`（30–95）及虫鸣 `2000001`。道路色为 `#5F5960` / `#938879`，体积雾和景深字段留空。两种变体的天空盒旋转均为 `-15,0,0`，道路透明度均为 `0.28`。
- `Ground_Arena` 和 `Ground_Placement` 共用战斗专用材质 `Mat_FightScene_WildernessCanyon_Sand_1`。`Shader_WildernessCanyonSand_1` 在 URP Lit 受光前用较粗的底色 mip 识别暗沟，提浅其低频底色，保留原砂粒、裂纹、平铺接缝和法线。崖壁投影仍由 Lit 处理。
- 白天与夜晚共用根节点 `Effect` 下的 `Effect_SandDust_1` 和 `Effect_Weather_Windlines_2`。沙粒位于 `(5.5, 1.5, 3.5)`，风线从 `(20, 3, 3.5)` 发射，沿用沙漠实例的旋转、半径和砂色覆盖，从右向左扫过战场。
- 草丛和碎石的位置修正在战斗预制体的嵌套实例上。用 `Ground_Arena` / `Ground_Placement` 三角面测草根和石底的地表高度，草根稍入地，碎石保留自然埋底。用道具网格顶点和面心检查崖壁及草与石的穿插，露出崖壁的道具就近挪到空砂地，复核 2–6 路的道路及出生区净空。
- 世界 1 征服难度 5（`1000005`）的普通关场地池包含夜晚 `70002`。新生成该难度场地时抽取并冻结，已有冻结场地继续使用。原场地已在编辑模式按 2–6 路及战斗根节点偏移采样道路和出生区。实机可在 `TestScene` 的 `Launcher` 中选择普通战斗测试 `[70002] 荒野峡谷_1_夜晚`，用 6 路、长度 10 检查月光、峡口轮廓、棋盘格、角色辨识度、镜头边界、放置和出怪。白天对照场景为 `[70001] 荒野峡谷_1`。

## 海龙号甲板普通测试场地

- 四种天气共用 `Assets/LoadResources/FightScene/FightScene_SeadrakeGalleon_1.prefab`。在 `TestScene → Launcher → 战斗场景测试 → 普通模式` 按 ID 选择。战斗加载时由 `FightScene.details` 切换同名子节点，共用船体、六路棋盘的布阵空间和镜头限位。

| ID | 天气 | Details 子节点 | 线性雾与起止距离 | 环境光 |
| --- | --- | --- | --- | --- |
| 80001 | 晴昼 | Day | #94B9CE，40–210 米 | #A8B6C4 |
| 80002 | 晴夜 | Night | #263650，40–210 米 | #8498BE |
| 80003 | 昼雨 | DayRain | #889CAB，34–205 米 | #93A5B1 |
| 80004 | 夜雨 | NightRain | #1C293D，30–195 米 | #71839D |

- 四行使用木棕 `#795C43` 和浅木色 `#C6A17A` 棋盘、透明度 `0.17`、海天交界距离雾、`volumetric_fog=Density:0` 与 `mode:Bokeh&length:168&aperture:18` 景深。四份专用天空材质以完整路径登记在 Skybox 组，原始朝向 `0,0,0`。晴昼沿用原晴空，晴夜使用夜空，昼雨与夜雨采用不同色调、曝光的云天，海水材质同步对应的天空立方体与反射色调。
- 两种夜景切换月光和船尾灯。两种雨景各有独立的甲板雨和外海雨区，甲板雨覆盖 14.80 × 7.45 米，与木面碰撞产生溅水和水圈。外海雨区从场景 Z=7.4 延伸到 30.4。两行环境音均为雨声 `2000002`。雨天三个合批甲板分别使用 `DeckWet`、`DeckLightWet`、`DeckDarkWet`，保留原木纹，各自光滑度为 0.64、0.60、0.67；切回晴天恢复原材质。各分支同一甲板网格只启用一个渲染器。
- 晴昼、昼雨和夜雨共用细分海面 `SeadrakeGalleon_StormOcean.asset`。海面材质和两舷浪花须配置相同的 `_StormSwell` 和 `_WaveSpeed`。晴昼取 0.36 米、0.65，雨天取 0.96 米、1.08。波峰法线、高光和浪尖随顶点一起运动。顶点色 R 在贴船区域为 26/255，向船外八米内渐变至全幅。两舷贴壳 `_CrestHeight` 为晴天 0.37 米、雨天 0.44 米。以正式网格采样 60 秒，外海峰谷总高差为晴昼约 0.74 米、雨天约 1.98 米，船边与浪花的动态高度插值误差分别小于 2 毫米和 5 毫米。
- 晴昼 `Ocean.mat` 和 `Wake.mat` 同时启用 `_SunlitClarity`。海面在队列 2970 读取 URP 的不透明颜色及深度，按沙底或船壳的实际深度估计折入水下的光程，沿视距逐渐恢复远海的吸光。反射仍采样 `Sky_Anime_03_Day_a`，折射跨过船舷时退回原像素。`Seabed` 的沙纹和较大尺度的水下焦散提供中景的通透感。晴夜及两种雨景的 `_SunlitClarity` 为 0。验收时固定正式战斗机位与浪相，对照沙底显隐，检查栏杆外的蓝色透水区、浅底光纹和天际线的过渡。
- 战斗包装内嵌 `Assets/LoadResources/Prefabs/Ship/Building_Ship_SeadrakeGalleon_1.prefab`，根位于局部 `(5.75, -0.004, 3.5)`，Y 轴旋转 180°，等比缩放 1.15。七个船上部件组在 FBX 局部 Y 轴的缩放为 0.8872166，战斗版四种天气的独立甲板组在场景 Z 轴的缩放为 0.7557771。战斗包装单独关闭预览天幕 `SkyBackdrop`。
- 两舷的 `SeadrakeGalleon_WakeMeshes.asset` 沿真实船壳截面铺设，每舷 131 个截面、横向 16 列。UV0 是从船首到船尾的弧长和从船壳到外海的横向坐标；顶点色的 R、B 标记静水线及其上方 0.46 世界米处的壳边，G 表示首尾进度，A 淡出两端。切线 xyz 是局部水平向外方向，右舷弧长错开 3.7 米。修改船宽或水线时重新测量截面，并为动态浪高、外卷距离预留网格包围盒。
- `Wake.mat` 在海面之后（队列 2975）绘制沿船壳抬升的水脊。来浪、拍壳、外卷和退水泡丝共用同一浪相。每舷另有 26 簇飞沫锚点，共用原子网格；飞沫的基础四边形须有实际面积，保留近镜头的 GPU 绘制；UV0.y 取 −1 至 −4 标记水滴四角，着色器沿镜头方向展开，在撞击峰值附近短暂抛起后落回。近舷与大海面共用 `SeadrakeWater.hlsl` 的折射、透光和天空反射；修改 `Ocean.mat` 的水色、反射立方体或波纹参数时，同步 `Wake.mat` 的对应参数。用战斗机位和另一舷斜视机位分时检查浪头遮住下层船板后，退浪能重新露出船板与清水。
- 合批根 `Battle combined hull` 的局部 Z 比例为 `0.7557771 / 1.15`。近舷 `Port` 的 16 根立柱、上下扶手及扶手金属条共 19 件，高度按原 FBX 的 55% 绕甲板面调整；对应合批网格同步降低。后续重新烘焙时，以合批根的局部空间收集源顶点，避免将船宽缩放应用两次。
- 战斗包装在船体下增加 `Battle combined hull`。将 136 个静态部件按共享材质、顶点通道和渲染状态烘焙到 `SeadrakeGalleon_CombinedMeshes.asset` 的 18 个子网格资产，每个 Mesh 只有一个子网格和一个材质槽。源部件在战斗实例中关闭渲染，展示场景继续使用原模型。改船模后按源路径清单同步烘焙，保留三角形、UV 和法线，并按相同机位对照甲板与阴影。晴昼的海面和两舷白浪各用一个无投影渲染器，远海浪尖由海面着色器绘制。计入沙底和各组甲板，晴昼战斗包装启用 22 个 MeshRenderer、22 个材质槽，其中 18 个材质槽可投影。早期尚未加入沙底时，同一开场机位在编辑模式隔离 Game 视图分组采样：空画面 6 批，原海船 1257 批，合批海船 126 批；扣除空画面后为 1251 → 120。该口径只含船及灯光，完整战斗应另在 Play 的相同路数和机位复测。
- 场地镜头限位为 `x:5.25,7.5&z:-5.5,-3.5`。默认开场相机位于世界坐标 (5.25, 3.5, -5)，看向 (5.25, 0, 3)。船体以场景局部 Z=3.5 为中线。中段 X=5.75 的扶手内缘净宽由 7.33 米增至 8.33 米，每舷各增加 0.50 米。从核心到出生区（X −0.45 至 12），随船形增加约 0.98–1.00 米。六路十格时，正式棋盘占世界 Z=0.5 至 6.5，最外两路的格心为 Z=1 和 6。在开场机位和镜头限位四角检查两侧最外一路角色的脚下。
- 场地可由普通测试工具直接选择。征服、无尽及挑战100勇士的现有场地池均未绑定这四个 ID。手动 Play 时选十格六路，确认首末格落子、右侧刷怪与镜头拖动，再用两路复查近侧船舷有无遮挡。相同机位轮换昼雨、雨夜、晴夜并回晴昼，核对雨声、落点、海浪抬落与晴天光照恢复。以同一路数、窗口尺寸和开场站位比较 Game 视图 Stats 的 Batches、Shadow casters。

## 纸城堡剧场普通测试场地

- `FightScene` 的 `130001`（纸城堡剧场·白天）和 `130002`（纸城堡剧场·夜晚）共用正式建筑 `Building_Theatre_PaperCastle_1.prefab` 和战斗预制体 `Assets/LoadResources/FightScene/FightScene_PaperCastleTheatre_1.prefab`。舞台、纸板城堡、树丛、观众长凳和古式射灯共用一套模型。两行的 `details` 分别填 `Day`、`Night`，由 `WorldHandler.HandleFightSceneDetails` 选择战斗根节点下的 `Details/Day` 或 `Details/Night`。
- 战斗变体按游戏镜头调整台面、纸板布景、幕布与悬灯的位置和比例。六路十格时，最近的纸板树丛距最后一排格缘约 0.48 米。两盏夜间射灯通过 ParentConstraint 跟随共用灯架。
- 白天的两朵纸云使用 `PaperCastleClouds_Hoist.anim`，挂在昼景吊架的 Animation 上。两朵云各用一个吊点，5.8 秒一圈，错开 2.15 弧度。战斗版的上下行程约 0.30 和 0.24 米。吊线下端跟着云，上端固定，同一朵云的 `Cord shadow caster` 共用吊线网格，只负责投影。原模型中实线向梁后延长 0.45 米、向云板内延长 0.06 米，影线分别延长 0.95 米和 0.13 米，两端在升降全程相接。
- 战斗台面贴着道路，台口上沿保持原位。观众席地板抬高 0.30 米，台裙绕台鼻收短，台面与观众席地面的净高由 0.85 米降至 0.55 米。观众席分两排，每排六张短凳，十二张均引用同一网格。每张长 1.61 米、深 0.26 米、高 0.27 米，中央过道宽 1.63 米。两侧扎幕后各接 18 米带立体褶纹的回折侧幕。台裙、侧台和观众席木地板延伸到幕布外侧，挡住超宽镜头下沿。复查时在一路和六路把镜头拖到四个角，分别检查 16:9 和 32:9 的幕布及台口边角。
- 战斗变体按静态部件与灯具转轴合并绘制，186 个源渲染器已烘焙为 `PaperCastleTheatre_CombinedMeshes.asset` 中的 24 份网格。共用建筑保留可编辑的原件。合批使用原贴图，逐面保留颜色、金属度与光滑度，分开绘制需独立运动的纸云、吊线、投影和灯火。正式工程不再提供专用 Editor 重建菜单；后续如需调整合批，按保存的源路径清单重新离线烘焙并回读。
- 1920×1080 编辑模式 Game 视图只加载正式战斗相机、场地、分支灯光和道路，空画面为 14 批。相同六路中央机位从白天 1170 批、夜晚 1221 批降至 99 和 83 批。新场地的一路及六路、中央及各拖动边界共 18 个机位样本为白天 95–100 批、夜晚 74–83 批。角色、HUD 及战斗特效的实际总数用相同路数在 Play 的 Stats 复测。
- 两个编号仅用于普通战斗场景测试。调整配置时，修改 `Assets/Data/Excel/excel_fight_scene[战斗场景].xlsx` 的 `FightScene` 工作表，导出至 `Assets/Resources/JsonText/FightScene.txt`。征服、无尽和挑战 100 勇士沿用各自的场地池。
- 打开 `TestScene`，在 `Launcher → 战斗场景测试 → 普通模式` 分别选择 `[130001] 纸城堡剧场·白天`、`[130002] 纸城堡剧场·夜晚`。手动 Play 后点击「开始战斗测试」，对照日月布景、两侧射灯与棋盘，再检查首末格部署及右侧刷怪。

## 椰影沙滩普通测试场地

- 在 `TestScene` 的 `Launcher → 战斗场景测试 → 普通模式` 选择 `[140001] 椰影沙滩` 或 `[140002] 椰影沙滩·夜晚`。测试下拉从 `FightScene` 全表读取，已打开的 Inspector 可点场景选择旁的刷新按钮。两个 ID 共用战斗预制体，分别选择 `Details/Day` 和 `Details/Night`。征服、无尽和挑战 100 勇士沿用各自原有的场景池。
- `FightScene` 组按完整路径登记 `Assets/LoadResources/FightScene/FightScene_CoconutBeach_1.prefab`。战斗预制体内嵌 `Assets/LoadResources/Prefabs/Beach/Scene_CoconutBeach_1.prefab`，美术子层位置为 `(5.5, -0.008, 1.8)`，三轴等比缩放 `0.78`。岸线在十格六路棋盘的后沿之外，左右两侧留出核心与刷怪区。
- 晴空材质 `Assets/LoadResources/Materials/Building/CoconutBeach/Mat_CoconutBeach_Skybox.mat` 登记在 `Skybox` 组，旋转 `0,0,0`。棋盘两色为 `#B48C67`、`#EFD5AD`，道路透明度 `0.22`，环境光 `#878C91`，体积雾 `Density:0`。摄像机移动范围为 `x:5.25,7&z:-5.5,-3`。
- 昼夜共用 `mode:Gaussian&start:18&end:65&radius:0.8`。沿相机深度方向从 18 米开始虚化远海，65 米达到最大半径。当前 HighFidelity 渲染器的 SSAO 读取深度法线预通道，沙面、海面和云片都提供 `DepthNormalsOnly`。海面的位移、飞沫裁切和云的漂移、透明裁切须与各自可见通道同步。用战斗机位固定浪相，对照开关景深的两帧，检查六排棋格与近岸泡沫的清晰度，以及远海反光和云的柔化。
- 战斗预制体根部的 `Shore dressing` 嵌套 `Assets/LoadResources/Fbx/Building/Beach/CoconutBeach_ShoreProps_1.fbx`。预制体实例仅启用三枚扇贝，右前方两枚，左前方一枚。漂流木、海蚀石及右侧海草在该实例中停用。`Fallen coconuts` 的三个落果取形自左侧老椰树。两组装饰均在昼夜分支外，随棋盘路数的场地偏移一起移动。Blender 源工程为仓库根的 `资源/建筑/Scene_CoconutBeach_1/CoconutBeach_ShoreProps_1.blend`。
- 月夜使用同目录、同组的 `Mat_CoconutBeach_NightSkybox.mat`。夜空材质的 `_NightAmount` 为 1，月亮方位角 9.5°、仰角 0.65°。环境光为 `#566680`，棋盘两色为 `#596987`、`#A6BDD0`，透明度为 0.26。`Details/Night` 提供月光和补光，`CoconutBeachNightLighting` 为共享模型的六个水面渲染器、沙面和四片云分别设置实例属性，退出夜晚时恢复进入前的属性。切换分支时核对月盘、海面银光与波沫、棋盘格线和前景植被。
- 六个海面网格共用 `Game/Scene/CoconutBeachSurf`。海面材质的 `_DetailMode` 为 0，飞沫为 1，两种远海反光为 2。默认速度下，每个 10.6 秒窗口生成一道大浪，其出现时刻、强弱和沿岸破碎位置随浪组变化。浪头从外海向岸推进，浪唇翻白后，薄沫在已经压低的水面上向岸铺展、碎裂、消失。两列小浪分别按 5.73、7.29 秒的间隔错开抵岸。`surf.png` 为 80×56，`sand.png` 为 80×80。
- 三棵椰树各自使用一个单材质网格。重烘时在本树的 `Canopy_01` 枢轴空间合并树干、果序、椰果和叶片。按原材质拆开共用顶点，`TEXCOORD3.xyz` 写入原材质的 sRGB 底色，`w` 为 0 表示叶片，1 表示树皮或果序，2 表示椰果。`Game/Scene/CoconutBeachPalm` 的 `_BEACH_TREE` 变体用原 UV0 和 `_BeachBarkMap` 采树皮；颜色、投影和深度通道都只弯曲叶片。叶根 0.09 米内固定，1.8 米处达到完整权重，默认叶尖摆幅 0.15 米。
- `Assets/LoadResources/Fbx/Building/Beach/CoconutBeach_CombinedMeshes.asset` 包含 34 个网格、4 个材质和一张 32×1 的 Point/sRGB 色板。每棵树、每簇草、每株莲座地被、每组碎砾、每枚贝壳与落果均保留独立 Transform 和渲染器。草、地被及地面装饰的 UV0 取原材质色在色板中的像素中心。调整几何或配色后按单个物件重烘，并逐件移动、隐藏检查相邻物件。12 簇沙丘草、7 株地被与 4 组碎砾接收阴影，关闭这些小物件的实时投影。三棵树、五枚贝壳与三个落果继续实时投影。
- 战斗预制体共启用 45 个 MeshRenderer，每个 1 个材质槽，几何合计 315,292 个三角形。1920×1080 编辑模式 Game 视图，相机位于 `(5.25,3.5,-5)`，朝向 `(5.25,0,3)`，垂直视野 50°。六路开场只渲染场景和灯光时，白天为 1,917 → 247 → 117 Batches，夜晚为 1,633 → 217 → 117。加入十格战斗棋盘、游戏相机后处理和场地高斯景深后，昼夜开场均为 147 批。一路及六路分别检查开场和镜头四角，共 20 组昼夜采样，场景与灯光为 62–120 批，含棋盘和后处理为 92–150 批。单位、UI 和技能特效在手动 Play 中另测。
- 12 簇沙丘草按离地高度弯曲，7 株莲座地被按距株心的距离轻摆，距根部 0.025 米内保持固定。五种 `Beach_grass_*` 材质的 `_WindAnchorMode` 为 1，摆幅 0.12 米；四种 `Beach_pea_*` 材质使用模式 2，摆幅 0.038 米。两组使用与椰叶共用的着色器及分支灯光。
- 美术预制体根部的 `SceneMeshAnimationBounds` 为顶点动画预留剔除边界。飞沫随浪头移出原网格范围，独立使用较宽的局部 Y 边界。替换模型后应复核椰叶、海面、飞沫和低矮植物四组渲染器引用及镜头边缘的显示。
- 四层远云由 `Game/Scene/CoconutBeachCloud` 驱动。共用美术 prefab 的云片局部 X 缩放为 FBX 原值的 48 倍，与材质 `_CloudStripScale=48` 配套。西主云、东主云、远西云、中央远云的 `_CloudSpeed` 依次为 0.017、0.014、0.013、0.012 个原云宽/秒，`_CloudSpacing` 依次为 4.5、5、11、18 个原云宽。云团沿世界 +X（战斗画面右侧）循环漂移。`cloud_east.png` 和 `cloud_west.png` 均为 40×11。
- 手动 Play 后点击「开始战斗测试」，以十格六路固定镜头观察两组大浪。跟踪同一道浪从外海到岸、碎沫消散后的水面，以及下一道浪出现的位置。以树干轮廓为参照观察椰叶和远云。再用十格一路和镜头移动边界复核首末格部署、出生区和两翼椰树遮挡。

## 南极浮冰普通测试场地

- 在 `TestScene` 的 `Launcher → 战斗场景测试 → 普通模式` 选择 `[150001] 南极浮冰`。已打开的 Inspector 可以点场景列表旁的刷新按钮。征服、无尽和挑战 100 勇士的正式场地池沿用各自的配置。
- 战斗预制体 `Assets/LoadResources/FightScene/FightScene_AntarcticIceFloe_1.prefab` 在 Addressables 的 `FightScene` 组按完整路径加载，内嵌 `Assets/LoadResources/Prefabs/Ice/Scene_AntarcticIceFloe_1.prefab`。独立展示场景为 `Assets/Scenes/AntarcticIceFloe.unity`，可编辑源工程在仓库根目录的 `资源/建筑/南极浮冰/南极浮冰.blend`。
- 战斗预制体停用模型的曲面天幕，通过 `Skybox` 组的 `Assets/LoadResources/Materials/Building/AntarcticIceFloe/Mat_AntarcticAurora_Skybox.mat` 绘制星空和极光。天空旋转为 `0,0,0`，材质的仰角偏移为 `-2°`，纵向比例为 `1`。星空固定，极光按 20 秒周期流动。光幕与星空贴图各为 128×53，海面波纹为 58×5，浮冰与远崖的两张图集保留原始尺寸。
- 棋盘两色为 `#386385` 和 `#8FB5C9`，透明度为 `0.21`。场地环境光为 `#8199B7`，体积雾为 `Density:0`。景深由本场 `depth_of_field` 的 `mode:Bokeh&length:180&aperture:14` 驱动，随战斗相机对焦棋盘中央约 8.73 米处，使远崖稍虚。镜头限位为 `x:5.5,6.5&z:-5,-3.7`，开场相机位于 `(5.5,3.5,-5)`。
- 主浮冰顶面在世界 Y=-0.008。编辑器独立预览按运行时偏移核对十格、一路至六路的整块棋盘，均有连续冰面。六路棋盘距断面最近约 0.33 米，核心和出怪区都有落脚空间。
- 右中部的 `Calved inlet` 连接两侧冰崖，顶缘留有约 0.56 米的浅凹。检查接缝时同时核对 Blender 网格端点和 `antarctic_ice_atlas.png` 上的竖向冰纹，从六路开场机位确认崖面一直延伸到水线。
- 水下的 `Seabed | shallow depth surface` 复用 `Southern Ocean | water channel` 的网格，沿世界 Y 下移 0.05 米，随远海坡度下沉。其不透明材质 `Mat_AntarcticIceFloe_Seabed` 提供 URP 深度与法线预通道，防止后排透明 Spine 角色在海面背景上读到远崖或天空的深度。复测时在第六路放骷髅，对照头骨、剑尖越过冰缘时的清晰度和远崖的虚化。
- 美术预制体在 `03 | Drift ice` 上自动播放循环动画 `AntarcticDriftIce_Bob`。十二块海冰分别沿竖直方向起伏，振幅约 4–9.5 厘米，周期为 4.8、6 或 8 秒，整组 24 秒回到起点。战斗冰台另属独立节点。编辑器采样时在该容器上调用 `clip.SampleAnimation`，从最高和最低帧检查每块浮冰与水线的交接。
- 手动 Play 后点击「开始战斗测试」，以十格六路检查冰面上的核心、首末格落子及右侧出怪。切换一路并把摄像机拖到四角，检查前沿、海面和远崖的层次，再观察一个完整极光周期的衔接。

## 暮光沼泽普通测试场地

- 在 `TestScene` 的 `Launcher → 战斗场景测试 → 普通模式` 选择 `[160001] 暮光沼泽`，点击「开始战斗测试」。场地列表已打开时可点旁边的刷新按钮。该 ID 仅登记在 `FightScene` 配置表，征服普通及 BOSS、挑战 100 勇士和无尽场地配置均未引用它。
- Addressables 的 `FightScene` 组按完整地址 `Assets/LoadResources/FightScene/FightScene_DuskSwamp_1.prefab` 加载包装预制体。它内嵌 `Assets/LoadResources/Prefabs/Swamp/Scene_DuskSwamp_1.prefab`，由 `Low evening sun` 提供低角度暖光。独立展示场景为 `Assets/Scenes/DuskSwamp.unity`，可编辑源工程在仓库根的 `资源/建筑/暮光沼泽/暮光沼泽.blend`。
- `Assets/LoadResources/Fbx/Building/Swamp/` 下的三组模型共用水岸坐标。空心柏树、悬垂苔须、盘根和右岸枯木来自 `SwampLandmarks.fbx`，`CypressHeartwood` 为老柏主干、东岸枯干和沉木三个木质网格共用。叶冠和垂苔使用 `CypressGrain` 原材质。`SwampBackwaters.fbx` 的 35 个岸岛、芦苇及灌丛物件沿用原有色板。美术 prefab 停用横跨场地的旧地形 `Outer floodplain - continuous distant ridgeline`。`Outer ridge` 和 `Mist bank` 分别退到西岸和东岸，并压低岸顶；`Heron island` 的地形、灌丛和芦苇一同移至东侧，让中央水道一直通往树根。香蒲、睡莲和沉木沿用 `DuskSwamp.fbx` 及 `marsh_plant_palette.png`。
- 三件木材的第二套 UV `BarkFlow` 顺着每根枝干的中心线累计长度，绕截面以整周期合拢。`CypressHeartwood` 用原 UV 的图集列选择树皮种类，再用 `BarkFlow` 从 `cypress_bark_periods.png` 采连续木纹。三件木材均显式提供第三套 UV `BarkTone`。老柏外层主干记录两种树皮之间的混色权重，枯木和沉木使用固定禁用值。枝端切面仍采 `cypress_grain_atlas.png`。木纹和法线在随模型移动的 0.034 米像素格中取样，受光明度归并为色阶。重导地标模型时保留这些 UV 层并关闭自动生成光照贴图 UV。近看东岸枯木向上弯的主枝和左侧横枝，木纹应能越过截面环。
- 美术 prefab 的 `Distant painted forest` 在局部 Z 为 36、61、88 米处分别摆放林缘、中层密林和地平线三张独立画片，高度分别为 6.65、9.25、6.4 米，可见根部与水面相接。三张林带的两翼补足 21:9 横移视野；画片宽约 116.77、187.20、297.53 米，中部树木的宽度和位置保持原有比例。中层 `forest_middle.png` 保留设计原画中远岸树冠、树干和林间冷雾的像素，树间橙天由场景天空透出。两侧林缘和远方林线分别使用 `forest_fringe.png`、`forest_horizon.png`。URP Unlit 材质开启双面和 0.30 透明裁剪，写入深度并关闭投影。移动相机时对照林窗、岸脚和倒影，尤其检查横移后水道尽头的天空。
- 两个模型中名称含 Cattails、Sedge、Reed beds 的 32 簇植物使用 `Game/Scene/DuskSwampReeds` 风动材质。顶点相对物件枢轴垂直高度的前 0.10 米固定，位移按高度平方增大，世界位置错开风的相位。颜色、阴影和深度通道使用相同的位移，镜面会拍到穗尖摆动。
- `Flooded battle lanes` 水面位于世界 Y=0.085，`DuskSwampReflection` 通过 `IFightRoadSurface` 将同一水面 Renderer 提供给正式棋盘。棋盘和选格碰撞面定位于 Y=0.086，生物落点仍为地面 Y=0。水面覆盖 X=−150 至 150、Z=−70 至 112 米，延伸到最远林带后方。11 片漂叶和 2 朵睡莲随水位上移 0.10 米。棋盘两色为 `#433F27`／`#9B905A`，透明度 `0.23`。不透明材质 `PeatWater` 使用 `Game/Scene/DuskSwampWater`，按世界坐标生成悬浮泥沙、缓流碎波和间歇性扩散环。高光随主光、视线及波面法线变化。
- 水面上的 `DuskSwampReflection` 继承框架 `PlanarReflection`。水面放在 Water 层，`waterRenderer` 指向本物件，取包围盒顶面为镜面；镜像相机遮罩排除 Water、UI、Road 和 WaterReflectionDetail。美术预制体仅将岸边低贡献的小物件放在 WaterReflectionDetail 层。主相机照常绘制，角色沿用原有阵营层。倒影通过接收器的 MaterialPropertyBlock 绑定到 `_WaterPlanarReflectionTex` 与 `_WaterPlanarReflectionActive`，采样时水平翻转。镜像相机使用 `URP-Performant-Renderer`，远裁剪 100，纹理高 384、宽随视口比例调整。运行时镜头移动立即更新，静止时最多每秒 15 次。编辑模式打开独立展示场景后，聚焦 Scene 视图可随该视图相机预览，回到 Game 视图时跟随展示相机。
- 美术预制体的 `DuskSwampCameraRenderer` 为主相机选取当前画质档已注册的 `URP-Performant-Renderer`。这套渲染器省去屏幕空间环境光遮蔽所需的深度法线预通道，并继续使用战斗相机的雾、景深和颜色设置。退出场景时恢复原相机渲染器。主要实时投影来自老柏树冠、树身和右岸枯木。模型源文件、各物件的 MeshFilter、枢轴和层级可单独复用。
- 倒影保留 28 个场景物件，包括主要树木、三层远林及近岸香蒲。六路开场的平面倒影仍会绘制两侧角色。Ultra 画质下，以战斗镜头在六种路数各取九个机位，用 `ProfilerRecorder` 统计主相机与镜像相机实际提交的 Batches。960×540 的空场和棋盘合计 106–144 批。六路四角另测两名骷髅为 124–150 批，八名为 141–168 批。战斗 HUD 和技能特效另计。
- 天空材质 `Assets/LoadResources/Materials/Building/DuskSwamp/Mat_DuskSwamp_Skybox.mat` 由 Addressables 的 `Skybox` 组加载。`Game/Scene/DuskSwampSky` 按天空方向生成冷灰青的天顶、琥珀色夕照与薄云，主相机和镜像相机共用这片天空。环境光为 `#99947F`。战斗配置在 12.5–108 米间渐入 `#849E9E` 线性距离雾；Gaussian 景深从 12.8 米开始，在 51 米处达到最大半径 1.3。独立展示场景在 RenderSettings 中配置同款雾，其相机开启后处理并使用 `Assets/Settings/DuskSwampAtmosphere.asset`。该 Profile 显式设置体积雾密度为零，与战斗行一致。
- 开场相机位于 `(5.5,3.5,-5)`，世界坐标限位为 `x:5.5,8&z:-5,-2.3`。手动 Play 分别用十格六路和十格一路，检查落子、刷怪及镜头四角处的树岸遮挡。沿 X、Z 移动镜头，观察左右两侧的树、角色及其水中倒影是否同侧运动，以及战斗格是否保持清晰。
