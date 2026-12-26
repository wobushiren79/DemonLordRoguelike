using DG.Tweening;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public partial class UIGashaponBreak : BaseUIComponent
{
    public List<UIViewGashaponBreakItemShow> listViewGashaponBreakItemShow;
    public GameObject objTargetEgg;
    public GashaponItemBean gashaponItemData;
    //UI状态 0:不可操作 1:展示 2:破碎 3:总览
    public int uiState = 0;

    private GTaskCancel flipCancel;
    private bool lockForFlip;

    #region 界面和交互
    /// <summary>打开破壳界面并监听重命名。</summary>
    public override void OpenUI()
    {
        base.OpenUI();
        this.RegisterEvent<CreatureBean>(EventsInfo.Creature_Rename, EventForCreatureRename);
    }

    /// <summary>
    /// 所有点击事件
    /// </summary>
    public override void OnClickForButton(Button viewButton)
    {
        base.OnClickForButton(viewButton);
        if (viewButton == ui_BtnBreak)
        {
            OnClickForBreak();
        }
        else if (viewButton == ui_BtnNext)
        {
            OnClickForNext();
        }
        else if (viewButton == ui_BtnReset)
        {
            OnClickForReset();
        }
        else if (viewButton == ui_BtnEnd)
        {
            OnClickForEnd();
        }
        else if (viewButton == ui_BtnShowAll)
        {
            OnClickForShowAll();
        }
        else if (viewButton == ui_BGClick)
        {
            switch (uiState)
            {
                case 1:
                    OnClickForBreak();
                    break;
                case 2:
                    OnClickForNext();
                    break;
            }
        }
    }

    /// <summary>停用时取消还未翻到的卡牌和音效。</summary>
    public override void OnDisable()
    {
        StopFlips();
        base.OnDisable();
    }

    /// <summary>切换状态前清理上一次展示。</summary>
    protected void InitForDefault()
    {
        StopFlips();
        ui_AllList.ShowObj(false);
        ui_BGClick.ShowObj(false);
        ui_UIShow.ShowObj(false);

        ui_BtnReset.ShowObj(false);
        ui_BtnNext.ShowObj(false);
        ui_BtnEnd.ShowObj(false);
        ui_BtnShowAll.ShowObj(false);
        ui_BtnBreak.ShowObj(false);
    }

    /// <summary>
    /// 初始化-不可操作
    /// </summary>
    public void InitForNone()
    {
        uiState = 0;
        InitForDefault();
        RefreshUILayout();
    }

    /// <summary>
    /// 初始化-可点击
    /// </summary>
    public void InitForShow(GameObject objTargetEgg, GashaponItemBean gashaponItemData)
    {
        InitForDefault();
        this.uiState = 1;
        this.objTargetEgg = objTargetEgg;
        this.gashaponItemData = gashaponItemData;
        ui_BGClick.ShowObj(true);
        ui_BtnBreak.ShowObj(true);

        //检测是否解锁跳过所有
        var userData = GameDataHandler.Instance.manager.GetUserData();
        var userUnlock = userData.GetUserUnlockData();
        if (userUnlock.CheckIsUnlock(UnlockEnum.GashaponShowAll))
        {
            ui_BtnShowAll.ShowObj(true);
        }
        RefreshUILayout();
    }

    /// <summary>在破壳闪光之后揭开单卡，详情和按钮跟随卡面出现。</summary>
    public void InitForBreak(GameObject objTargetEgg, GashaponItemBean gashaponItemData, bool full)
    {
        InitForNone();
        this.objTargetEgg = objTargetEgg;
        this.gashaponItemData = gashaponItemData;
        ui_UIShow.ShowObj(true);
        InitCardData();
        RefreshUILayout();

        var cell = ui_UIViewGashaponBreakItemShow;
        cell.ui_BtnRename.ShowObj(false);
        float delay = full ? 0.18f : 0.10f;
        var flip = CardFlipAnimation.Play(cell.ui_CreatureCardItem.rectTransform, delay, () =>
        {
            GashaponSounds.Reveal(full);
            cell.ui_BtnRename.ShowObj(true);
            ui_BtnNext.ShowObj(true);
            ui_BGClick.ShowObj(true);
            var unlocks = GameDataHandler.Instance.manager.GetUserData().GetUserUnlockData();
            ui_BtnShowAll.ShowObj(unlocks.CheckIsUnlock(UnlockEnum.GashaponShowAll));
            uiState = 2;
            RefreshUILayout();
        });
        var details = ui_ViewCreatureCardDetails;
        var fade = details.GetComponent<CanvasGroup>();
        if (fade == null) fade = details.gameObject.AddComponent<CanvasGroup>();
        fade.alpha = 0;
        var rect = details.rectTransform;
        Vector2 end = rect.anchoredPosition;
        rect.anchoredPosition = end + Vector2.right * 16;
        flip.Insert(delay + 0.13f, fade.DOFade(1, 0.15f));
        flip.Insert(delay + 0.13f, rect.DOAnchorPos(end, 0.15f).SetEase(Ease.OutCubic));
        flip.onKill += () =>
        {
            if (fade) fade.alpha = 1;
            if (rect) rect.anchoredPosition = end;
        };
        _ = WaitForFlips(flip);
    }

    /// <summary>复用原总览格子，按本批发放顺序每 0.19 秒翻开一张卡。</summary>
    public void InitForEnd(List<GashaponItemBean> listGashaponData)
    {
        InitForNone();
        gashaponItemData = null;
        ui_AllList.ShowObj(true);
        InitAllCardData(listGashaponData);
        RefreshUILayout();
        int count = listGashaponData.Count;
        Sequence last = null;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var cell = listViewGashaponBreakItemShow[index];
            cell.ui_BtnRename.ShowObj(false);
            float delay = 0.26f + index * 0.19f;
            last = CardFlipAnimation.Play(cell.ui_CreatureCardItem.rectTransform, delay, () =>
            {
                GashaponSounds.Flip(index, count);
                cell.ui_BtnRename.ShowObj(true);
            });
            last.InsertCallback(delay, () => GashaponSounds.Turn(index));
        }
        _ = WaitForFlips(last, true);
    }

    /// <summary>只在翻牌期间持有屏幕锁，最后一张落位后恢复原有交互。</summary>
    private async UniTaskVoid WaitForFlips(Sequence last, bool overview = false)
    {
        if (flipCancel == null) flipCancel = GTask.NewCancel(gameObject);
        else flipCancel.Reset();
        lockForFlip = true;
        UIHandler.Instance.ShowScreenLock();
        await GTask.WaitTween(last.SetRecyclable(false), flipCancel);
        if (overview)
        {
            uiState = 3;
            ui_BtnReset.ShowObj(true);
            ui_BtnEnd.ShowObj(true);
            RefreshUILayout();
        }
        UnlockFlips();
    }

    /// <summary>释放本界面持有的锁，不干扰其他来源的锁。</summary>
    private void UnlockFlips()
    {
        if (!lockForFlip) return;
        lockForFlip = false;
        UIHandler.Instance.HideScreenLock();
    }

    /// <summary>关闭或复用面板时还原卡背、卡面和输入。</summary>
    private void StopFlips()
    {
        flipCancel?.Cancel();
        UnlockFlips();
        StopCard(ui_UIViewGashaponBreakItemShow);
        if (listViewGashaponBreakItemShow != null)
            foreach (var cell in listViewGashaponBreakItemShow)
                StopCard(cell);
    }

    /// <summary>仅终止该卡的翻牌动画，保留其他组件的补间。</summary>
    private static void StopCard(UIViewGashaponBreakItemShow cell)
    {
        if (cell && cell.ui_CreatureCardItem)
            DOTween.Kill(cell.ui_CreatureCardItem.rectTransform, typeof(CardFlipAnimation));
    }
    #endregion

    #region 卡片数据
    /// <summary>
    /// 初始化卡片数据
    /// </summary>
    public void InitCardData()
    {
        ui_UIViewGashaponBreakItemShow.SetData(gashaponItemData.creatureData, CardUseStateEnum.ShowNoPopup);
        ui_ViewCreatureCardDetails.SetData(gashaponItemData.creatureData);
    }

    /// <summary>
    /// 初始化所有卡片数据
    /// </summary>
    public void InitAllCardData(List<GashaponItemBean> listGashaponData)
    {
        if (listViewGashaponBreakItemShow == null)
        {
            listViewGashaponBreakItemShow = new List<UIViewGashaponBreakItemShow>();
        }
        for (int i = 0; i < listViewGashaponBreakItemShow.Count; i++)
        {
            var itemShow = listViewGashaponBreakItemShow[i];
            itemShow.gameObject.SetActive(false);
        }
        for (int i = 0; i < listGashaponData.Count; i++)
        {
            GashaponItemBean itemData = listGashaponData[i];
            UIViewGashaponBreakItemShow itemShow = null;
            if (i < listViewGashaponBreakItemShow.Count)
            {
                itemShow = listViewGashaponBreakItemShow[i];
            }
            else
            {
                var targetObj = Instantiate(ui_AllList.gameObject, ui_UIViewGashaponBreakItemShow_Model.gameObject);
                itemShow = targetObj.GetComponent<UIViewGashaponBreakItemShow>();
                listViewGashaponBreakItemShow.Add(itemShow);
            }
            itemShow.gameObject.SetActive(true);
            itemShow.SetData(itemData.creatureData, CardUseStateEnum.Show);
        }
    }

    #endregion

    #region 操作和事件
    /// <summary>
    /// 点击破碎
    /// </summary>
    public void OnClickForBreak()
    {
        if (uiState != 1) return;
        //设置为不可操作
        InitForNone();
        //触发事件
        this.TriggerEvent(EventsInfo.GashaponMachine_ClickBreak, objTargetEgg, gashaponItemData);
    }

    /// <summary>
    /// 点击下一个
    /// </summary>
    public void OnClickForNext()
    {
        if (uiState != 2) return;
        //触发事件
        this.TriggerEvent(EventsInfo.GashaponMachine_ClickNext);
    }

    /// <summary>
    /// 点击重置
    /// </summary>
    public void OnClickForReset()
    {
        //触发事件
        this.TriggerEvent(EventsInfo.GashaponMachine_ClickReset);
    }

    /// <summary>
    /// 点击结束
    /// </summary>
    public void OnClickForEnd()
    {
        //触发事件
        this.TriggerEvent(EventsInfo.GashaponMachine_ClickEnd);
    }

    /// <summary>
    /// 点击显示所有
    /// </summary>
    public void OnClickForShowAll()
    {
        if (uiState != 1 && uiState != 2) return;
        InitForNone();
        //触发事件
        this.TriggerEvent(EventsInfo.GashaponMachine_ClickShowAll);
    }

    /// <summary>
    /// 刷新UI
    /// </summary>
    public void RefreshUILayout()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(ui_AllList);
        LayoutRebuilder.ForceRebuildLayoutImmediate(ui_UIBtn);
    }

    
    /// <summary>
    /// 事件-重命名
    /// </summary>
    /// <param name="creatureData"></param>
    public void EventForCreatureRename(CreatureBean creatureData)
    {
        if (uiState == 2 && gashaponItemData?.creatureData.creatureUUId == creatureData.creatureUUId)
        { 
            InitCardData();
        }
    }
    #endregion
}
