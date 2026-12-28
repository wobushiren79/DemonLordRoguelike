using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BaseLauncher : BaseMonoBehaviour
{
    private void Start()
    {
        Launch();
        if (AndroidHud.Active)
            AndroidInputSetup.Install();
    }

    /// <summary>
    /// 启动
    /// </summary>
    public virtual void Launch()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // 横屏左右均可用，安卓不加载桌面外置 Mod。
        Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
#else
        //初始化所有Mod(必须在 TextHandler/任何Cfg首次访问前: Mod的JsonText(含多语言)合并依赖扫描结果)
        ModHandler.Instance.InitializeAllModsSync();
#endif
        //设置多语言
        TextHandler.Instance.InitData();
        //初始化图集
        IconHandler.Instance.InitData();
        //先清理一下内存
        SystemUtil.GCCollect();

        GameConfigBean gameConfig = GameDataHandler.Instance.manager.GetGameConfig();
        //初始化屏幕Handler（按配置统一设置窗口/全屏模式与分辨率，普通窗口支持自由拖动等比缩放）
#if !UNITY_ANDROID || UNITY_EDITOR
        ScreenResolutionHandler.Instance.InitData();
#endif
        //设置垂直同步与FPS（两者互斥，锁帧优先：vSyncCount 非 0 时 targetFrameRate 会被忽略；旧配置可能两项同开，此处强制修正；必须先设 vSync 再设帧率）
        if (gameConfig.stateForFrames == 1)
            gameConfig.vsync = false;
        FPSHandler.Instance.SetSyncCount(gameConfig.vsync ? 1 : 0);
        FPSHandler.Instance.SetData(gameConfig.stateForFrames, gameConfig.frames);
        //修改抗锯齿
        //CameraHandler.Instance.ChangeAntialiasing(gameConfig.GetAntialiasingMode(), gameConfig.antialiasingQualityLevel);
        //音效初始化
        AudioHandler.Instance.InitAudio();
        //成就系统初始化(事件注册)
        AchievementHandler.Instance.InitData();
    }
}
