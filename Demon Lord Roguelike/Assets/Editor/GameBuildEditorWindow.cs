using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
#if UNITY_ANDROID
using System.Xml.Linq;
using UnityEditor.UnityLinker;
#endif

/// <summary>
/// 打包游戏工具窗口：打包前按勾选项执行资源生成（导出所有 Excel 为 Json/道具图标/皮肤图标/刷新图集，逻辑分别复用 ExcelEditorWindow 与 GameResourceEditor），随后执行 BuildPlayer 打包
/// </summary>
public class GameBuildEditorWindow : EditorWindow
{
    #region 字段

    /// <summary>打包路径的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyBuildPath = "GameBuildEditorWindow.BuildPath";
    /// <summary>APK 单独记录输出路径，避免混入桌面发布目录。</summary>
    private const string EditorPrefsKeyAndroidBuildPath = "GameBuildEditorWindow.AndroidBuildPath";
    /// <summary>记住切换到 Android 之前的平台，脚本重载后仍可切回。</summary>
    private const string PreviousTargetKey = "GameBuildEditorWindow.PreviousTarget";
    /// <summary>开发包的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyDevelopment = "GameBuildEditorWindow.Development";
    /// <summary>脚本调试的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyAllowDebugging = "GameBuildEditorWindow.AllowDebugging";
    /// <summary>连接 Profiler 的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyConnectProfiler = "GameBuildEditorWindow.ConnectProfiler";
    /// <summary>深度分析的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyDeepProfiling = "GameBuildEditorWindow.DeepProfiling";
    /// <summary>自动运行的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyAutoRun = "GameBuildEditorWindow.AutoRun";
    /// <summary>完成后打开输出目录的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyShowBuiltPlayer = "GameBuildEditorWindow.ShowBuiltPlayer";
    /// <summary>开启 GM 模式的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyEnableGMMode = "GameBuildEditorWindow.EnableGMMode";
    /// <summary>打包后复制 Mod 资源总开关的 EditorPrefs 键</summary>
    private const string EditorPrefsKeyCopyMods = "GameBuildEditorWindow.CopyMods";
    /// <summary>单个 Mod 是否复制的 EditorPrefs 键前缀（完整键 = 前缀 + Mod 名）</summary>
    private const string EditorPrefsKeyPrefixCopyMod = "GameBuildEditorWindow.CopyMod.";
    /// <summary>记录各项目已扫描的 Mod 名，以便重新打开窗口后仍能发现勾选但已移走的目录。</summary>
    private const string EditorPrefsKeyKnownMods = "GameBuildEditorWindow.KnownMods.";

    /// <summary>打包用的游戏场景（正式包固定从该场景出包，与 Build Settings 里的日常测试场景解耦）</summary>
    private const string GameScenePath = "Assets/Scenes/GameScene.unity";

    /// <summary>GM 模式开关写入的资源文件（打包前按选项写入 0/1，打包结束恢复 0）</summary>
    private const string GMModeAssetPath = "Assets/Resources/GMMode.txt";

    /// <summary>是否生成所有 Spine 道具图标</summary>
    private bool isGenItemIcons = true;

    /// <summary>是否导出一次所有 Excel 为 Json（配置表是 Excel 唯一真实源，打包前默认导出一次保证包内配置最新）</summary>
    private bool isExportAllJsons = true;

    /// <summary>是否生成所有 Spine 皮肤图标</summary>
    private bool isGenSkinIcons = true;

    /// <summary>是否刷新所有图集</summary>
    private bool isRefreshAtlases = true;

    /// <summary>打包输出目录</summary>
    private string buildPath;

    /// <summary>Android APK 输出目录。</summary>
    private string androidBuildPath;

    /// <summary>打包选项滚动位置。</summary>
    private Vector2 scrollPosition;

    /// <summary>是否开发包（Development Build）</summary>
    private bool isDevelopment;

    /// <summary>是否允许脚本调试（需勾选开发包）</summary>
    private bool isAllowDebugging;

    /// <summary>是否自动连接 Profiler（需勾选开发包）</summary>
    private bool isConnectProfiler;

    /// <summary>是否启用深度分析（需勾选开发包）</summary>
    private bool isDeepProfiling;

    /// <summary>打包完成后是否自动运行</summary>
    private bool isAutoRun;

    /// <summary>打包完成后是否打开输出目录</summary>
    private bool isShowBuiltPlayer = true;

    /// <summary>是否开启 GM 模式（勾选后正式包中按 F12 也能打开 GM 测试面板，默认关闭）</summary>
    private bool isEnableGMMode;

    /// <summary>打包成功后是否把勾选的 Mod 资源复制到输出目录的 Mods 下</summary>
    private bool isCopyMods;

    /// <summary>项目 Mods 目录下扫描到的 Mod 名列表</summary>
    private readonly List<string> listModNames = new List<string>();

    /// <summary>各 Mod 是否勾选复制（键 = Mod 名，新增 Mod 默认不勾选）</summary>
    private readonly Dictionary<string, bool> dictModSelection = new Dictionary<string, bool>();

    /// <summary>Mod 列表滚动位置</summary>
    private Vector2 scrollPosModList;

    #endregion

    #region 窗口入口

    /// <summary>向框架发布窗口提供本项目的构建流程。</summary>
    [InitializeOnLoadMethod]
    private static void RegisterSteamPipeBuild()
    {
        SteamPipeWindow.BuildContent = BuildSteamPipeContent;
    }

    /// <summary>按当前打包选项在空目录内构建 Steam 内容，构建或所选 Mod 复制失败时通知调用方。</summary>
    private static string BuildSteamPipeContent(string directory)
    {
        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
        if (target != BuildTarget.StandaloneWindows && target != BuildTarget.StandaloneWindows64)
            throw new BuildFailedException($"当前构建目标为 {target}，请先在 Unity 中切换到 Windows 桌面平台。");
        if (string.IsNullOrWhiteSpace(directory))
            throw new BuildFailedException("请指定 Steam 发布构建的空目录。");
        string outputDirectory = Path.GetFullPath(directory);
        if (File.Exists(outputDirectory) || (Directory.Exists(outputDirectory) && Directory.EnumerateFileSystemEntries(outputDirectory).Any()))
            throw new BuildFailedException($"Steam 发布构建需要独立的空目录：{outputDirectory}");

        var window = Resources.FindObjectsOfTypeAll<GameBuildEditorWindow>().FirstOrDefault();
        bool temporary = window == null;
        if (temporary)
            window = CreateInstance<GameBuildEditorWindow>();
        try
        {
            window.BuildGame(outputDirectory, true);
            return outputDirectory;
        }
        finally
        {
            if (temporary)
                DestroyImmediate(window);
        }
    }

    /// <summary>打开游戏打包工具。</summary>
    [MenuItem("游戏/打包游戏")]
    public static void ShowWindow()
    {
        GetWindow<GameBuildEditorWindow>("打包游戏", typeof(SceneView)).minSize = new Vector2(360, 480);
    }

    /// <summary>恢复各平台路径与共用的构建选项。</summary>
    private void OnEnable()
    {
        if (string.IsNullOrEmpty(buildPath))
        {
            buildPath = EditorPrefs.GetString(EditorPrefsKeyBuildPath, GetDefaultBuildPath());
        }
        if (string.IsNullOrEmpty(androidBuildPath))
            androidBuildPath = EditorPrefs.GetString(EditorPrefsKeyAndroidBuildPath, GetDefaultBuildPath(true));
        isDevelopment = EditorPrefs.GetBool(EditorPrefsKeyDevelopment, false);
        isAllowDebugging = EditorPrefs.GetBool(EditorPrefsKeyAllowDebugging, false);
        isConnectProfiler = EditorPrefs.GetBool(EditorPrefsKeyConnectProfiler, false);
        isDeepProfiling = EditorPrefs.GetBool(EditorPrefsKeyDeepProfiling, false);
        isAutoRun = EditorPrefs.GetBool(EditorPrefsKeyAutoRun, false);
        isShowBuiltPlayer = EditorPrefs.GetBool(EditorPrefsKeyShowBuiltPlayer, true);
        isEnableGMMode = EditorPrefs.GetBool(EditorPrefsKeyEnableGMMode, false);
        isCopyMods = EditorPrefs.GetBool(EditorPrefsKeyCopyMods, false);
        RefreshModList();
    }

    #endregion

    #region GUI绘制

    /// <summary>显示实际激活的平台，切换和打包分开执行，避免在旧平台脚本域中构建。</summary>
    private void OnGUI()
    {
        // 标题
        GUILayout.Space(12);
        GUIStyle titleStyle = new GUIStyle(EditorStyles.largeLabel)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 16
        };
        GUILayout.Label("打包游戏工具", titleStyle);
        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
        bool android = target == BuildTarget.Android;
        bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                    EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer;
        bool androidSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
        DrawPlatformSelector(target, busy, androidSupported);
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        GUILayout.Space(16);

        DrawSectionBox("打包前执行（复用 Excel处理 / 游戏资源处理 工具）", () =>
        {
            isExportAllJsons = EditorGUILayout.Toggle(new GUIContent("导出所有 Excel 为 Json", "调用 ExcelEditorWindow.QuickExcelToJson（默认路径，全量导出配置表 Json）"), isExportAllJsons);
            GUILayout.Space(4);
            isGenItemIcons = EditorGUILayout.Toggle(new GUIContent("生成所有 Spine 道具图标", "调用 GameResourceEditor.SpineAllItemInit"), isGenItemIcons);
            GUILayout.Space(4);
            isGenSkinIcons = EditorGUILayout.Toggle(new GUIContent("生成所有 Spine 皮肤图标", "调用 GameResourceEditor.SpineAllSkinInit"), isGenSkinIcons);
            GUILayout.Space(4);
            isRefreshAtlases = EditorGUILayout.Toggle(new GUIContent("刷新所有图集", "调用 GameResourceEditor.RefreshAllAtlases"), isRefreshAtlases);
        });

        GUILayout.Space(16);

        DrawSectionBox("打包选项", () =>
        {
            DrawOptionToggle("开发包（Development Build）", "勾选后可调试/分析，包体更大、性能更低", isDevelopment, EditorPrefsKeyDevelopment, v =>
            {
                isDevelopment = v;
                // 取消开发包时联动关闭依赖它的子选项
                if (!isDevelopment)
                {
                    isAllowDebugging = false;
                    isConnectProfiler = false;
                    isDeepProfiling = false;
                    EditorPrefs.SetBool(EditorPrefsKeyAllowDebugging, false);
                    EditorPrefs.SetBool(EditorPrefsKeyConnectProfiler, false);
                    EditorPrefs.SetBool(EditorPrefsKeyDeepProfiling, false);
                }
            });
            // 调试/分析类选项依赖开发包
            EditorGUI.BeginDisabledGroup(!isDevelopment);
            DrawOptionToggle("允许脚本调试", "BuildOptions.AllowDebugging", isAllowDebugging, EditorPrefsKeyAllowDebugging, v => isAllowDebugging = v);
            DrawOptionToggle("自动连接 Profiler", "BuildOptions.ConnectWithProfiler", isConnectProfiler, EditorPrefsKeyConnectProfiler, v => isConnectProfiler = v);
            DrawOptionToggle("深度分析（Deep Profiling）", "BuildOptions.EnableDeepProfilingSupport", isDeepProfiling, EditorPrefsKeyDeepProfiling, v => isDeepProfiling = v);
            EditorGUI.EndDisabledGroup();
            DrawOptionToggle("开启 GM 模式（F12 测试面板）", "勾选后正式包中按 F12 也能打开 GM 测试面板（默认关闭）", isEnableGMMode, EditorPrefsKeyEnableGMMode, v => isEnableGMMode = v);
            DrawOptionToggle("打包完成后自动运行", "BuildOptions.AutoRunPlayer", isAutoRun, EditorPrefsKeyAutoRun, v => isAutoRun = v);
            DrawOptionToggle("打包完成后打开输出目录", "BuildOptions.ShowBuiltPlayer", isShowBuiltPlayer, EditorPrefsKeyShowBuiltPlayer, v => isShowBuiltPlayer = v);
        });

        GUILayout.Space(16);

        if (!android)
            DrawModOptions();
        DrawOutputPath(android);
        EditorGUILayout.EndScrollView();

        DrawBuildButton(android, busy || (android && (!androidSupported || EditorUtility.scriptCompilationFailed)));
    }

    /// <summary>单独切换平台，Unity 完成重新导入与脚本编译后再由用户开始构建。</summary>
    private static void DrawPlatformSelector(BuildTarget target, bool busy, bool androidSupported)
    {
        bool android = target == BuildTarget.Android;
        BuildTarget next = android
            ? (BuildTarget)SessionState.GetInt(PreviousTargetKey, (int)BuildTarget.StandaloneWindows64)
            : BuildTarget.Android;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField($"当前平台：{target}", EditorStyles.boldLabel);
        EditorGUI.BeginDisabledGroup(busy || (!android && !androidSupported));
        if (GUILayout.Button(android ? $"切回 {next}" : "切换到 Android（APK）"))
        {
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(next);
            if (!BuildPipeline.IsBuildTargetSupported(group, next) || !EditorUserBuildSettings.SwitchActiveBuildTargetAsync(group, next))
            {
                EditorUtility.DisplayDialog("切换构建平台失败", $"无法切换到 {next}，请确认 Unity 已安装对应的构建模块。", "确定");
            }
            else if (!android)
            {
                SessionState.SetInt(PreviousTargetKey, (int)target);
                EnsureURPCompatibilityModeDefine(NamedBuildTarget.Android);
            }
        }
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.EndHorizontal();
        if (!androidSupported)
            EditorGUILayout.HelpBox("当前 Unity 缺少 Android Build Support。请在 Unity Hub 为此版本添加该模块、Android SDK & NDK Tools 和 OpenJDK，重启编辑器后再打包 APK。", MessageType.Warning);
        else if (android && EditorUtility.scriptCompilationFailed)
            EditorGUILayout.HelpBox("Android 脚本编译失败，请先处理 Console 中的错误或切回原平台。", MessageType.Error);
        else if (!android)
            EditorGUILayout.HelpBox("制作手机横屏版时，先切换到 Android，等资源导入和脚本编译完成后再点击打包。", MessageType.Info);
    }

    /// <summary>桌面平台的 Mod 拷贝选项不参与 APK 打包。</summary>
    private void DrawModOptions()
    {
        DrawSectionBox("Mod 资源复制", () =>
        {
            DrawOptionToggle("打包后复制 Mod 资源到输出目录", "打包成功后，把勾选的 Mod 从项目 Mods 目录复制到输出目录的 Mods 下（先删后拷，与项目内保持一致）", isCopyMods, EditorPrefsKeyCopyMods, v => isCopyMods = v);
            EditorGUI.BeginDisabledGroup(!isCopyMods);
            // 工具行：全选/全不选/刷新列表
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("全选", GUILayout.Width(50)))
            {
                SetAllModSelection(true);
            }
            if (GUILayout.Button("全不选", GUILayout.Width(60)))
            {
                SetAllModSelection(false);
            }
            if (GUILayout.Button("刷新列表", GUILayout.Width(70)))
            {
                RefreshModList();
            }
            EditorGUILayout.EndHorizontal();
            // Mod 勾选列表（新增 Mod 默认不勾选）
            if (listModNames.Count == 0)
            {
                EditorGUILayout.LabelField("（项目 Mods 目录下未找到任何 Mod）", EditorStyles.miniLabel);
            }
            else
            {
                scrollPosModList = EditorGUILayout.BeginScrollView(scrollPosModList, GUILayout.MaxHeight(150));
                foreach (var modName in listModNames)
                {
                    bool selected = dictModSelection.TryGetValue(modName, out bool value) && value;
                    bool newSelected = EditorGUILayout.ToggleLeft(modName, selected);
                    if (newSelected != selected)
                    {
                        dictModSelection[modName] = newSelected;
                        EditorPrefs.SetBool(EditorPrefsKeyPrefixCopyMod + modName, newSelected);
                    }
                }
                EditorGUILayout.EndScrollView();
            }
            EditorGUI.EndDisabledGroup();
        });

        GUILayout.Space(16);
    }

    /// <summary>桌面和 Android 分别选择输出目录，APK 另显示包名与文件名。</summary>
    private void DrawOutputPath(bool android)
    {
        DrawSectionBox(android ? "Android APK 输出" : "打包路径", () =>
        {
            string path = android ? androidBuildPath : buildPath;
            EditorGUILayout.BeginHorizontal();
            path = EditorGUILayout.TextField("输出目录", path);
            if (GUILayout.Button("浏览...", GUILayout.Width(60)))
            {
                string selectedPath = EditorUtility.OpenFolderPanel("选择打包输出目录", path, "");
                if (!string.IsNullOrEmpty(selectedPath))
                    path = selectedPath;
            }
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(path) || !Directory.Exists(path));
            if (GUILayout.Button("打开", GUILayout.Width(50)))
                EditorUtility.RevealInFinder(path);
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(4);
            if (GUILayout.Button(android ? "重置为默认路径（git 上级目录/DLR-Android）" : "重置为默认路径（git 上级目录/DLR）"))
                path = GetDefaultBuildPath(android);
            if (android)
            {
                androidBuildPath = path;
                EditorGUILayout.LabelField($"文件名：{PlayerSettings.productName}.apk");
                EditorGUILayout.LabelField($"包名：{GetAndroidPackageName()}");
                EditorGUILayout.HelpBox("左右横屏，仅在构建 APK 时使用新版 Input System，完成后恢复原输入设置。随包构建 Android Addressables，不复制桌面 Mod。签名和版本使用 Android Player Settings。", MessageType.Info);
            }
            else
                buildPath = path;
        });
    }

    /// <summary>使用当前平台的输出目录，异步切换或编译未完成时禁止打包。</summary>
    private void DrawBuildButton(bool android, bool disabled)
    {
        string outputDirectory = android ? androidBuildPath : buildPath;
        Color prev = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.20f, 0.75f, 0.35f);
        EditorGUI.BeginDisabledGroup(disabled || string.IsNullOrWhiteSpace(outputDirectory));
        if (GUILayout.Button(android ? "打包 Android APK（横屏）" : "开始打包", GUILayout.Height(40)))
        {
            try
            {
                BuildGame(outputDirectory, false);
            }
            catch (System.OperationCanceledException e)
            {
                LogUtil.Log(e.Message);
            }
            catch (BuildFailedException e)
            {
                Debug.LogError(e.Message);
            }
        }
        EditorGUI.EndDisabledGroup();
        GUI.backgroundColor = prev;
        GUILayout.Space(8);
    }

    /// <summary>
    /// 绘制一个打包选项开关：值变化时立即写入 EditorPrefs 持久化
    /// </summary>
    private void DrawOptionToggle(string label, string tooltip, bool value, string prefsKey, System.Action<bool> onChanged)
    {
        bool newValue = EditorGUILayout.Toggle(new GUIContent(label, tooltip), value);
        if (newValue != value)
        {
            onChanged?.Invoke(newValue);
            EditorPrefs.SetBool(prefsKey, newValue);
        }
    }

    /// <summary>
    /// 绘制分组框（与 GameResourceEditor 风格一致）
    /// </summary>
    private void DrawSectionBox(string header, System.Action content)
    {
        EditorGUILayout.BeginVertical(GUI.skin.box);
        {
            GUILayout.Space(8);

            GUIStyle headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                margin = new RectOffset(8, 8, 0, 4)
            };
            GUILayout.Label(header, headerStyle);

            GUILayout.Space(4);
            Rect lineRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.Height(1));
            EditorGUI.DrawRect(lineRect, new Color(0.3f, 0.3f, 0.3f, 0.4f));
            GUILayout.Space(6);

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            EditorGUILayout.BeginVertical();
            content?.Invoke();
            EditorGUILayout.EndVertical();
            GUILayout.Space(8);
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(8);
        }
        EditorGUILayout.EndVertical();
    }

    #endregion

    #region 路径

    /// <summary>
    /// 从 git 仓库根的上一级分别推导桌面和 Android 输出目录。
    /// </summary>
    private static string GetDefaultBuildPath(bool android = false)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        DirectoryInfo gitRoot = FindGitRoot(new DirectoryInfo(projectRoot));
        // 找不到 .git 时退化为项目根的上级目录
        string baseDir = gitRoot != null ? gitRoot.Parent.FullName : Directory.GetParent(projectRoot).FullName;
        return Path.Combine(baseDir, android ? "DLR-Android" : "DLR");
    }

    /// <summary>
    /// 从指定目录向上查找包含 .git 的目录（即 git 仓库根）
    /// </summary>
    private static DirectoryInfo FindGitRoot(DirectoryInfo dir)
    {
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, ".git")))
            {
                return dir;
            }
            dir = dir.Parent;
        }
        return null;
    }

    #endregion

    #region 打包逻辑

    /// <summary>
    /// 切换到游戏场景，按窗口选项构建到指定目录，并在构建结束或中止时恢复场景。
    /// </summary>
    private void BuildGame(string outputDirectory, bool forSteamPipe)
    {
        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
        if (target == BuildTarget.Android && !BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, target))
            throw new BuildFailedException("当前 Unity 尚未安装 Android Build Support，无法生成 APK。");
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || BuildPipeline.isBuildingPlayer)
            throw new BuildFailedException("请等待 Unity 完成编译、资源导入和其他构建后再打包。");

        // URP 兼容模式缺 URP_COMPATIBILITY_MODE 宏时打包必失败，先补宏；补宏会触发脚本重编译中断后续流程，需重编译完成后重新打包
        if (EnsureURPCompatibilityModeDefine(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target))))
        {
            const string message = "已自动为当前平台补充 URP_COMPATIBILITY_MODE 编译宏。请等待脚本重编译完成后重新打包。";
            if (!forSteamPipe)
                EditorUtility.DisplayDialog("打包游戏", message, "确定");
            throw new System.OperationCanceledException(message);
        }

        if (string.IsNullOrWhiteSpace(outputDirectory))
            throw new BuildFailedException("打包路径不能为空！");
        if (!forSteamPipe)
            EditorPrefs.SetString(target == BuildTarget.Android ? EditorPrefsKeyAndroidBuildPath : EditorPrefsKeyBuildPath, outputDirectory);

        // 打包前自动切到 Game 场景：正式包固定从 GameScene 出包，避免当前打开/Build Settings 里配置的是 TestScene 时打出测试包
        if (!File.Exists(GameScenePath))
            throw new BuildFailedException($"找不到游戏场景：{GameScenePath}，无法打包！");
        // 当前场景有未保存修改时询问是否保存，点取消则中止打包
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            throw new System.OperationCanceledException("已取消打包（场景存在未保存的修改）。");
        var previousScene = EditorSceneManager.GetActiveScene();
        if (previousScene.path == GameScenePath)
        {
            BuildGameContent(outputDirectory, forSteamPipe);
            return;
        }

        var setup = EditorSceneManager.GetSceneManagerSetup();
        // 无路径的临时场景无法由场景配置恢复，保留它们并临时激活游戏场景。
        bool keepScenesLoaded = string.IsNullOrEmpty(previousScene.path) || setup.Any(scene => string.IsNullOrEmpty(scene.path));
        var gameScene = EditorSceneManager.GetSceneByPath(GameScenePath);
        bool openAdditively = keepScenesLoaded && (!gameScene.IsValid() || !gameScene.isLoaded);
        try
        {
            LogUtil.Log($"打包前切换场景：{previousScene.path} -> {GameScenePath}");
            if (!keepScenesLoaded)
                EditorSceneManager.OpenScene(GameScenePath);
            else
            {
                if (openAdditively)
                    gameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
                if (!EditorSceneManager.SetActiveScene(gameScene))
                    throw new BuildFailedException($"无法激活游戏场景：{GameScenePath}");
            }
            BuildGameContent(outputDirectory, forSteamPipe);
        }
        finally
        {
            if (keepScenesLoaded)
            {
                // 构建可能卸载无路径的初始空场景，尤其是批处理首次打开工程时。
                if (previousScene.IsValid() && previousScene.isLoaded)
                    EditorSceneManager.SetActiveScene(previousScene);
                gameScene = EditorSceneManager.GetSceneByPath(GameScenePath);
                if (openAdditively && gameScene.IsValid() && gameScene.isLoaded && UnityEngine.SceneManagement.SceneManager.loadedSceneCount > 1)
                    EditorSceneManager.CloseScene(gameScene, !setup.Any(scene => scene.path == GameScenePath));
            }
            else
                EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
    }

    /// <summary>执行资源预处理、构建游戏并复制所选 Mod，发布流程仅在所有步骤成功后继续。</summary>
    private void BuildGameContent(string outputDirectory, bool forSteamPipe)
    {
        // 打包前资源生成（全部成功后再打包）
        if (isExportAllJsons)
        {
            LogUtil.Log("========== 打包前：导出所有 Excel 为 Json ==========");
            ExcelEditorWindow.QuickExcelToJson();
        }
        if (isGenItemIcons)
        {
            LogUtil.Log("========== 打包前：生成所有 Spine 道具图标 ==========");
            GameResourceEditor.SpineAllItemInit();
        }
        if (isGenSkinIcons)
        {
            LogUtil.Log("========== 打包前：生成所有 Spine 皮肤图标 ==========");
            GameResourceEditor.SpineAllSkinInit();
        }
        if (isRefreshAtlases)
        {
            LogUtil.Log("========== 打包前：刷新所有图集 ==========");
            GameResourceEditor.RefreshAllAtlases();
        }

        // 固定使用 Game 场景打包（不读 Build Settings 的场景列表，避免日常挂的 TestScene 混进正式包）
        string[] scenes = { GameScenePath };

        Directory.CreateDirectory(outputDirectory);

        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
        string locationPath = outputDirectory;
        // Windows 平台需要指定 exe 文件名
        if (target == BuildTarget.StandaloneWindows || target == BuildTarget.StandaloneWindows64)
        {
            locationPath = Path.Combine(outputDirectory, $"{PlayerSettings.productName}.exe");
        }
        else if (target == BuildTarget.Android)
        {
            locationPath = Path.Combine(outputDirectory, $"{PlayerSettings.productName}.apk");
        }

        // 按勾选项组装 BuildOptions
        BuildOptions buildOptions = BuildOptions.None;
        if (isDevelopment) buildOptions |= BuildOptions.Development;
        if (isAllowDebugging) buildOptions |= BuildOptions.AllowDebugging;
        if (isConnectProfiler) buildOptions |= BuildOptions.ConnectWithProfiler;
        if (isDeepProfiling) buildOptions |= BuildOptions.EnableDeepProfilingSupport;
        if (!forSteamPipe && isAutoRun) buildOptions |= BuildOptions.AutoRunPlayer;
        if (!forSteamPipe && isShowBuiltPlayer) buildOptions |= BuildOptions.ShowBuiltPlayer;

        LogUtil.Log($"========== 开始打包：{target} -> {locationPath}（Options: {buildOptions}，GM模式: {isEnableGMMode}） ==========");

        // 按 GM 选项写入运行时开关文件（打包结束恢复 0，避免残留影响日常开发出包）
        try
        {
            WriteGMModeConfig(isEnableGMMode);
            BuildReport report = target == BuildTarget.Android
                ? BuildAndroidApk(scenes, locationPath, buildOptions)
                : BuildPipeline.BuildPlayer(scenes, locationPath, target, buildOptions);

            if (report == null)
                throw new BuildFailedException($"Unity 没有返回 {target} 构建报告，请检查 Console。");
            if (report.summary.result == BuildResult.Succeeded)
            {
                if (target == BuildTarget.Android && !File.Exists(locationPath))
                    throw new BuildFailedException($"Unity 构建结束但未生成预期的 APK 文件：{locationPath}");
                LogUtil.Log($"========== 打包完成：{locationPath} ==========");
                // 普通打包保留既有的 Mod 警告行为，Steam 发布要求所选资源全部就绪。
                try
                {
                    if (target != BuildTarget.Android)
                        CopySelectedModsToBuild(outputDirectory, forSteamPipe);
                }
                catch (System.Exception e) when (!forSteamPipe)
                {
                    LogUtil.LogError($"[打包] 复制 Mod 资源失败：{e.Message}");
                }
                // 未勾选 ShowBuiltPlayer 时手动打开一次输出目录，保证用户总能找到产物
                if (!forSteamPipe && !isShowBuiltPlayer)
                {
                    EditorUtility.RevealInFinder(locationPath);
                }
            }
            else
            {
                throw new BuildFailedException($"打包未完成：{report.summary.result}，错误数 {report.summary.totalErrors}");
            }
        }
        finally
        {
            WriteGMModeConfig(false);
        }
    }

    /// <summary>
    /// 写入 GM 模式开关文件：打包前按选项写入 0/1 并强制同步导入，保证 BuildPlayer 读到最新值
    /// </summary>
    /// <param name="isEnable">是否开启 GM 模式</param>
    private static void WriteGMModeConfig(bool isEnable)
    {
        File.WriteAllText(GMModeAssetPath, isEnable ? "1" : "0");
        AssetDatabase.ImportAsset(GMModeAssetPath, ImportAssetOptions.ForceSynchronousImport);
    }

    /// <summary>
    /// 确保指定平台已添加 URP_COMPATIBILITY_MODE 编译宏（Unity 6.3 起 URP 兼容模式被打包校验拦截，缺失时 URPPreprocessBuild 直接抛 BuildFailedException）
    /// </summary>
    /// <returns>本次是否新补了宏（补宏会触发脚本重编译，调用方应中止本次打包并提示重新执行）</returns>
    private static bool EnsureURPCompatibilityModeDefine(NamedBuildTarget namedBuildTarget)
    {
        const string define = "URP_COMPATIBILITY_MODE";
        string defines = PlayerSettings.GetScriptingDefineSymbols(namedBuildTarget);
        // 按分号拆分精确匹配，防止误判同名前缀宏
        if (defines.Split(';').Any(d => d.Trim() == define))
        {
            return false;
        }
        PlayerSettings.SetScriptingDefineSymbols(namedBuildTarget, string.IsNullOrEmpty(defines) ? define : $"{defines};{define}");
        return true;
    }

    #endregion

    #region Android APK

    /// <summary>优先沿用项目包名，默认生成的标识含连字符等非法字符时使用本项目的测试包名。</summary>
    private static string GetAndroidPackageName()
    {
        string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        return !string.IsNullOrEmpty(identifier) && System.Text.RegularExpressions.Regex.IsMatch(identifier, @"\A[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+\z")
            ? identifier
            : "com.applecoffee.demonlordroguelike";
    }

    /// <summary>读取 Unity 当前构建配置实际使用的 PlayerSettings，兼容 Build Profile 的覆盖设置。</summary>
    private static SerializedProperty GetActiveInputHandler()
    {
        // Unity 6 未提供公开的输入后端属性，使用与 Android 构建检查相同的序列化对象。
        var getter = typeof(PlayerSettings).GetMethod("GetSerializedObject",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        if (getter?.Invoke(null, null) is not SerializedObject settings)
            throw new BuildFailedException("无法读取当前 Player Settings，已中止 Android 打包。");
        settings.Update();
        return settings.FindProperty("activeInputHandler")
            ?? throw new BuildFailedException("找不到 Active Input Handling 设置，已中止 Android 打包。");
    }

    /// <summary>只切换输入后端一项，重新读取确认写入生效。</summary>
    private static void SetActiveInputHandler(int value)
    {
        var property = GetActiveInputHandler();
        if (property.intValue == value)
            return;
        property.intValue = value;
        property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        if (GetActiveInputHandler().intValue != value)
            throw new BuildFailedException($"无法将 Active Input Handling 设为 {value}，请检查 Player Settings。");
    }

    /// <summary>使用单一 Input System 构建横屏 APK 和 Android 资源，结束后还原并保存编辑器设置。</summary>
    private static BuildReport BuildAndroidApk(string[] scenes, string locationPath, BuildOptions options)
    {
        var addressables = AddressableAssetSettingsDefaultObject.Settings;
        if (addressables == null)
            throw new BuildFailedException("找不到 Addressables 配置，已中止 Android 打包。");

        var buildAddressables = addressables.BuildAddressablesWithPlayerBuild;
        bool exportProject = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        bool appBundle = EditorUserBuildSettings.buildAppBundle;
        bool separateApks = PlayerSettings.Android.buildApkPerCpuArchitecture;
        bool splitBinary = PlayerSettings.Android.splitApplicationBinary;
        var orientation = PlayerSettings.defaultInterfaceOrientation;
        bool left = PlayerSettings.allowedAutorotateToLandscapeLeft;
        bool right = PlayerSettings.allowedAutorotateToLandscapeRight;
        bool portrait = PlayerSettings.allowedAutorotateToPortrait;
        bool upsideDown = PlayerSettings.allowedAutorotateToPortraitUpsideDown;
        string originalPackage = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        string package = GetAndroidPackageName();
        const int inputSystemOnly = 1;
        int originalInput = GetActiveInputHandler().intValue;
        try
        {
            SetActiveInputHandler(inputSystemOnly);
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;
            PlayerSettings.Android.splitApplicationBinary = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            if (package != originalPackage)
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, package);

            // 由 Addressables 的 Player 构建处理器使用本次 BuildPlayerOptions，避免复用其他平台的资源。
            addressables.BuildAddressablesWithPlayerBuild = AddressableAssetSettings.PlayerBuildOption.BuildWithPlayer;
            LogUtil.Log($"[Android] 横屏 APK，包名 {package}，版本 {PlayerSettings.bundleVersion}（{PlayerSettings.Android.bundleVersionCode}）");
            return BuildPipeline.BuildPlayer(scenes, locationPath, BuildTarget.Android, options);
        }
        finally
        {
            addressables.BuildAddressablesWithPlayerBuild = buildAddressables;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = exportProject;
            EditorUserBuildSettings.buildAppBundle = appBundle;
            PlayerSettings.Android.buildApkPerCpuArchitecture = separateApks;
            PlayerSettings.Android.splitApplicationBinary = splitBinary;
            PlayerSettings.defaultInterfaceOrientation = orientation;
            PlayerSettings.allowedAutorotateToPortrait = portrait;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = upsideDown;
            PlayerSettings.allowedAutorotateToLandscapeLeft = left;
            PlayerSettings.allowedAutorotateToLandscapeRight = right;
            if (package != originalPackage)
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, originalPackage);
            SetActiveInputHandler(originalInput);
            // BuildPlayer 会把临时值写到磁盘，退出或切回桌面前需要将恢复后的配置一并落盘。
            AssetDatabase.SaveAssets();
        }
    }

    #endregion

    #region Mod 资源复制

    /// <summary>
    /// 扫描项目根目录下的 Mods 文件夹，刷新可勾选 Mod 列表；勾选状态从 EditorPrefs 读取，新出现的 Mod 默认不勾选
    /// </summary>
    private void RefreshModList()
    {
        listModNames.Clear();
        dictModSelection.Clear();
        string modsRoot = GetProjectModsRootPath();
        if (Directory.Exists(modsRoot))
        {
            foreach (var dir in Directory.GetDirectories(modsRoot))
            {
                listModNames.Add(Path.GetFileName(dir));
            }
        }
        // 保留已勾选但被移走的目录，允许用户取消对应选项，并让发布构建报告缺失。
        string knownModsKey = $"{EditorPrefsKeyKnownMods}{modsRoot}";
        foreach (string name in EditorPrefs.GetString(knownModsKey, "").Split('\n'))
        {
            if (name.Length == 0 || name == "." || name == ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                continue;
            if (!listModNames.Contains(name) && EditorPrefs.GetBool($"{EditorPrefsKeyPrefixCopyMod}{name}", false))
                listModNames.Add(name);
        }
        listModNames.Sort();
        EditorPrefs.SetString(knownModsKey, string.Join("\n", listModNames));
        foreach (var modName in listModNames)
        {
            dictModSelection[modName] = EditorPrefs.GetBool(EditorPrefsKeyPrefixCopyMod + modName, false);
        }
    }

    /// <summary>
    /// 全选/全不选所有 Mod，并写入 EditorPrefs 持久化
    /// </summary>
    private void SetAllModSelection(bool isSelected)
    {
        foreach (var modName in listModNames)
        {
            dictModSelection[modName] = isSelected;
            EditorPrefs.SetBool(EditorPrefsKeyPrefixCopyMod + modName, isSelected);
        }
    }

    /// <summary>
    /// 获取项目内 Mods 根目录（与 Assets 同级，与 ModManager.GetModsRootPath 编辑器模式下一致）
    /// </summary>
    private static string GetProjectModsRootPath()
    {
        return Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Mods");
    }

    /// <summary>
    /// 打包成功后，把勾选的 Mod 目录复制到输出目录的 Mods 下（目标已存在时先删后拷，保证与项目内一致）
    /// </summary>
    private void CopySelectedModsToBuild(string outputDirectory, bool requireAll)
    {
        if (!isCopyMods)
            return;
        string sourceRoot = GetProjectModsRootPath();
        string targetRoot = Path.Combine(outputDirectory, "Mods");
        foreach (var modName in listModNames)
        {
            if (!dictModSelection.TryGetValue(modName, out bool selected) || !selected)
                continue;
            string sourceDir = Path.Combine(sourceRoot, modName);
            if (!Directory.Exists(sourceDir))
            {
                if (requireAll)
                    throw new BuildFailedException($"勾选的 Mod 目录不存在：{sourceDir}");
                LogUtil.LogWarning($"[打包] 勾选复制的 Mod 目录不存在，已跳过：{sourceDir}");
                continue;
            }
            string targetDir = Path.Combine(targetRoot, modName);
            if (Directory.Exists(targetDir))
            {
                Directory.Delete(targetDir, true);
            }
            CopyDirectory(sourceDir, targetDir);
            LogUtil.Log($"[打包] 已复制 Mod：{modName} -> {targetDir}");
        }
    }

    /// <summary>
    /// 递归复制目录（同名文件覆盖）
    /// </summary>
    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)), true);
        }
        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            CopyDirectory(dir, Path.Combine(targetDir, Path.GetFileName(dir)));
        }
    }

    #endregion
}

#if UNITY_ANDROID
/// <summary>为 Android 的 UnityLinker 保留游戏按配置名或枚举名反射创建的类型。</summary>
internal sealed class AndroidGameLinkerProcessor : IUnityLinkerProcessor
{
    #region Android 反射类型保护

    /// <summary>与其他插件的链接描述文件独立生成。</summary>
    public int callbackOrder => 0;

    /// <summary>从游戏运行时程序集收集各类实现，按名称排序，供本次 Android 构建使用。</summary>
    public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
    {
        if (data.target != BuildTarget.Android)
            return null;

        var roots = new[]
        {
            typeof(GameFightLogic), typeof(BuffBaseEntity), typeof(BuffBasePreEntity),
            typeof(BaseAttackMode), typeof(DoomCouncilBaseEntity), typeof(AIBaseIntent)
        };
        string assemblyName = typeof(GameFightLogic).Assembly.GetName().Name;
        var names = new SortedSet<string>(System.StringComparer.Ordinal);
        foreach (var root in roots)
        {
            names.Add(root.FullName);
            foreach (var type in TypeCache.GetTypesDerivedFrom(root, assemblyName))
            {
                if (!type.IsAbstract && !type.ContainsGenericParameters)
                    names.Add(type.FullName.Replace('+', '/'));
            }
        }

        var assembly = new XElement("assembly", new XAttribute("fullname", assemblyName));
        foreach (string name in names)
            assembly.Add(new XElement("type", new XAttribute("fullname", name), new XAttribute("preserve", "all")));

        string directory = Path.GetFullPath(Path.Combine("Library", "GameBuild", "Android"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "link.xml");
        new XElement("linker", assembly).Save(path);
        return path;
    }

    #endregion
}
#endif
