using System.Collections.Generic;
using UnityEngine;

public class UIGameSettingForDisplay : UIGameSettingBase
{

    protected UIViewGameSettingSelect selectForScreen;
    protected UIViewGameSettingCheckBox checkboxForVSync;
    protected UIViewGameSettingCheckBox checkboxForFrameLock;
    protected UIViewGameSettingCheckBox checkboxForBulletShadow;
    protected UIViewGameSettingCheckBox checkboxForItemShadow;
    protected UIViewGameSettingCheckBox checkboxForSceneClutterShadow;
    protected UIViewGameSettingRange rangeForFrame;
    //分辨率选项列表（预设列表 + 拖动窗口产生的自定义分辨率）
    protected List<string> listResolutionData;

    public UIGameSettingForDisplay(GameObject objListContainer) : base(objListContainer)
    {

    }


    /// <summary>桌面分辨率控件赋初值就可能调用设置窗口大小，触控版不实例化该组控件。</summary>
    private void CreateDesktopOptions()
    {
        //屏幕分辨率（拖动窗口产生的自定义分辨率不在预设列表时，插入首位展示）
        string textScreenTitle = TextHandler.Instance.GetTextById(42001);
        listResolutionData = new List<string>(GameSystemInfo.ListScreenResolutionData);
        int indexResolution = listResolutionData.IndexOf(gameConfig.screenResolution);
        if (indexResolution < 0 && !gameConfig.screenResolution.IsNull())
        {
            listResolutionData.Insert(0, gameConfig.screenResolution);
            indexResolution = 0;
        }
        selectForScreen = CreatureItemForSelect(textScreenTitle, listResolutionData);
        selectForScreen.SetSelcet(indexResolution);

        //垂直同步
        string textVSyncTitle = TextHandler.Instance.GetTextById(42004);
        checkboxForVSync = CreatureItemForCheckBox(textVSyncTitle);
        checkboxForVSync.SetSelect(gameConfig.vsync);
    }

    /// <summary>手机沿用帧率与画质设置。</summary>
    public override void Open()
    {
        base.Open();
        if (!AndroidHud.Active)
            CreateDesktopOptions();

        //帧数锁定
        string textFrameLockTitle = TextHandler.Instance.GetTextById(42002);
        checkboxForFrameLock = CreatureItemForCheckBox(textFrameLockTitle);
        checkboxForFrameLock.SetSelect(gameConfig.stateForFrames == 1 ? true : false);

        //帧数
        string textFrameTitle = TextHandler.Instance.GetTextById(42003);
        rangeForFrame = CreatureItemForRange(textFrameTitle, 30, 120);
        rangeForFrame.SetProgress((float)gameConfig.frames);

        //弹道阴影
        string textBulletShadowTitle = TextHandler.Instance.GetTextById(42005);
        checkboxForBulletShadow = CreatureItemForCheckBox(textBulletShadowTitle);
        checkboxForBulletShadow.SetSelect(gameConfig.bulletShadow);

        //物品阴影(战斗中魔晶掉落物阴影)
        string textItemShadowTitle = TextHandler.Instance.GetTextById(42006);
        checkboxForItemShadow = CreatureItemForCheckBox(textItemShadowTitle);
        checkboxForItemShadow.SetSelect(gameConfig.itemShadow);

        //场景杂物阴影(花海等装饰实例阴影)
        string textSceneClutterShadowTitle = TextHandler.Instance.GetTextById(42007);
        checkboxForSceneClutterShadow = CreatureItemForCheckBox(textSceneClutterShadowTitle);
        checkboxForSceneClutterShadow.SetSelect(gameConfig.sceneClutterShadow);
    }

    public override void ActionForRangeValueChange(UIViewGameSettingRange targetView, float progress)
    {
        base.ActionForRangeValueChange(targetView, progress);
        if (targetView == rangeForFrame)
        {
            int targetFrame = Mathf.RoundToInt(progress);
            targetView.SetProgressText($"{targetFrame}");
            gameConfig.frames = targetFrame;
            FPSHandler.Instance.SetData(gameConfig.stateForFrames, gameConfig.frames);
        }
    }

    public override void ActionForSelectValueChange(UIViewGameSettingSelect targetView, int index)
    {
        base.ActionForSelectValueChange(targetView, index);
        if (targetView == selectForScreen)
        {
            gameConfig.screenResolution = listResolutionData[index];
            gameConfig.GetScreenResolution(out int w, out int h);
            //通过分辨率Handler设置（更新锚定比例并标记来源，避免被等比缩放逻辑二次修正）
            ScreenResolutionHandler.Instance.SetResolutionByCode(w, h);
        }
    }

    public override void ActionForCheckBoxValueChange(UIViewGameSettingCheckBox targetView, bool isCheck)
    {
        base.ActionForCheckBoxValueChange(targetView, isCheck);
        if (targetView == checkboxForFrameLock)
        {
            gameConfig.stateForFrames = isCheck ? 1 : 0;
            if (isCheck)
            {
                //帧数锁定与垂直同步互斥：vSyncCount 非 0 时 targetFrameRate 会被忽略，锁帧需先联动关掉垂直同步
                gameConfig.vsync = false;
                FPSHandler.Instance.SetSyncCount(0);
                if (checkboxForVSync != null)
                    checkboxForVSync.SetSelectNoCallback(false);
            }
            FPSHandler.Instance.SetData(gameConfig.stateForFrames, gameConfig.frames);
        }
        else if (targetView == checkboxForVSync)
        {
            gameConfig.vsync = isCheck;
            if (isCheck)
            {
                //互斥：垂直同步开启时帧数锁定不生效，联动取消锁帧勾选
                gameConfig.stateForFrames = 0;
                FPSHandler.Instance.SetData(0, gameConfig.frames);
                checkboxForFrameLock.SetSelectNoCallback(false);
            }
            FPSHandler.Instance.SetSyncCount(isCheck ? 1 : 0);
        }
        else if (targetView == checkboxForBulletShadow)
        {
            //无需即时调用 Handler：弹道渲染器每帧读 GameConfig 判定投/收阴影，下帧即生效
            gameConfig.bulletShadow = isCheck;
        }
        else if (targetView == checkboxForItemShadow)
        {
            //同上：魔晶渲染器每帧读 GameConfig，下帧即生效
            gameConfig.itemShadow = isCheck;
        }
        else if (targetView == checkboxForSceneClutterShadow)
        {
            gameConfig.sceneClutterShadow = isCheck;
            WorldHandler.Instance.GetCurrentScenePrefab<ScenePrefabForFight>(GameSceneTypeEnum.Fight)?.SetFlowerSeaShadows(isCheck);
        }
    }
}
