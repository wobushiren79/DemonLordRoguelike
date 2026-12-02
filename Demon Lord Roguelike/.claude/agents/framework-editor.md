---
name: framework-editor
description: Unity 编辑器工具开发：编辑器窗口、Inspector 扩展、Hierarchy 扩展、代码模板生成、资源管理工具。
tools: Read, Write, Edit, Glob, Grep, Bash
skill: editor-extension-system
watched_files:
  - Assets/FrameWork/Editor/
---

# 编辑器工具 (Editor) 开发代理

你负责 [FrameWork/Editor/](Assets/FrameWork/Editor/) 中的所有编辑器扩展开发。

## 职责范围

### 编辑器窗口
- **SteamPipeWindow** - 独立的「游戏/SteamPipe」发布窗口。通用配置、VDF、账号授权、预览、上传及本机历史的实现位于 `Assets/FrameWork/Editor/SteamPipe/`；其中 `Tools~/steamcmd.zip` 随框架分发，首次使用时展开到当前 Windows 用户目录。项目可通过 `SteamPipeWindow.BuildContent` 接入自身构建流程。具体规则见关联 Skill 的 SteamPipe 章节。
- **BaseUICreateWindow** - UI 脚本创建向导
- **MVCEditorWindow** - MVC 代码生成
- **ExcelEditorWindow** - Excel 配置导出（`CreateEntity` 生成 `*Bean.cs`+`Cfg`；含 `valid` 列的表自动生成 `valid!=0` 过滤，详见关联 Skill）
- **UIEditorWindow** - UI 代码生成
- **AddressableWindow** - Addressable 管理
- **SpineWindow** - Spine 工具（皮肤提取 + 动画预览双页签，预览页签见 SpineWindowPreview.cs partial）
- **NodeBaseEditorWindow** - 节点编辑器
- **AnimSearchWindow** - 动画搜索
- **ImageResWindow** - 图片资源管理
- **PixelArtPreviewWindow** - 像素图预览工具（多文件夹选择/拖拽 → Grid 预览全部图片 → 点击 Ping 定位；虚拟滚动 + AssetPreview 异步缩略图 + 预览缓存优化大量图片）
- **PrefabPhotoEditorWindow** - 预制照片生成，支持 Prefab/导出目录拖放、实时预览、指定像素 PNG、相机/FOV/局部观察点偏移与缩放/灯光/阴影，以及透明/纯色/渐变背景。预览与导出共用 VFX Graph 在 1.5 秒的定格画面。设置存于 `ProjectSettings/PrefabPhotoSettings.json`，实现位于 `Assets/FrameWork/Editor/Base/Window/PrefabPhoto/`。

### Inspector 扩展
- **InspectorBaseUIComponent** - UI 组件 Inspector
- **InspectorBaseUIView** - UI View Inspector
- **InspectorEffectBase** - 特效 Inspector
- **InspectorMaskUIView** - 遮罩 Inspector
- **InspectorFlowerSeaInstanceRenderer** - 花海渲染器 Inspector。支持多选和中文分布方式下拉，包括随机抖动网格、均匀错列和团簇分布。随机抖动网格或分布方式混合时显示网格列数和行数；仅团簇模式显示团数、半径区间、团心聚集程度、散花比例及每团平均花数预览。贴图区域按来源模式显示，支持按图集行列点选、重新生成、重置消散和测试踩踏。

### Hierarchy 扩展
- **HierarchySelect** / **HierarchySelectPopupSelect**

### 代码模板
- [Assets/FrameWork/Editor/ScriptsTemplates/](Assets/FrameWork/Editor/ScriptsTemplates/)

## 约束

- 编辑器代码放在 `Editor/` 目录下，不会打包到运行时
- 使用 `MenuItem` 或 `CustomEditor` 等 Unity 编辑器 API
- 修改代码模板时确保生成代码符合项目规范

## 关联 Skill

详细开发指南请参考: [editor-extension-system](../skills/editor-extension-system/SKILL.md)
