using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static AndroidHud;

/// <summary>精确部署时，在触点上方放大显示周围九格与选中格的状态。</summary>
public sealed class AndroidFightAim
{
    private readonly RectTransform root;
    private readonly Image panel;
    private readonly Image[] cells = new Image[9];
    private readonly Image valid, invalid;
    private readonly TextMeshProUGUI state;
    private GameObject preview;
    private float dp;
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

    #region 放大预览
    /// <summary>全部装饰关闭射线，手指抬起时仍可命中棋盘。</summary>
    public AndroidFightAim(RectTransform safeRoot)
    {
        root = safeRoot;
        panel = FramedPanel(root, "Precision", WindowFrame);
        for (int i = 0; i < cells.Length; i++)
            cells[i] = Panel(panel.transform, $"Cell{i}", Color.white);
        valid = Decoration(cells[4].transform, "CanDeploy", "ui_other_6");
        invalid = Decoration(cells[4].transform, "Blocked", "ui_other_3");
        valid.color = Color.black;
        state = Label(panel.transform, "Status", "", 30);
        state.enableAutoSizing = true;
        panel.gameObject.SetActive(false);
    }

    /// <summary>画布单位按横屏安全区换算。</summary>
    public void Layout(float scale)
    {
        dp = scale;
        Place(panel, Vector2.zero, Center, 0, 0, 118 * dp, 84 * dp);
        for (int i = 0; i < cells.Length; i++)
            Place(cells[i], Center, Center, (i % 3 - 1) * 33 * dp, (i / 3 - 1) * 17 * dp + 9 * dp, 30 * dp, 14 * dp);
        Place(state, Center, Center, 0, -26 * dp, 96 * dp, 20 * dp);
        state.fontSizeMin = 8 * dp;
        state.fontSizeMax = 12 * dp;
    }

    /// <summary>复用道路与水底高度规则。边界之外不吸附到上一次命中的格子。</summary>
    public static bool TryCell(GameFightLogic logic, Vector2 point, out Vector3Int cell, out float elevation)
    {
        cell = default;
        elevation = 0;
        var camera = CameraHandler.Instance.manager.mainCamera;
        if (camera == null)
            return false;
        RayUtil.RayToScreenPoint(point, 50, 1 << LayerInfo.Road, out bool found, out var hit, camera);
        if (!found || hit.collider == null)
            return false;
        elevation = hit.collider.transform.position.y - WorldManager.FightSceneRoadHeightY;
        cell = Vector3Int.RoundToInt(hit.point - Vector3.up * elevation);
        return Inside(logic.fightData, cell);
    }

    /// <summary>按当前关卡实际行列判断边界。</summary>
    private static bool Inside(FightBean data, Vector3Int cell)
    {
        return cell.x >= 1 && cell.x <= data.sceneRoadLength && cell.z >= 1 && cell.z <= data.sceneRoadNum;
    }

    /// <summary>预览与实际提交共用格位和费用规则，黑白勾叉标明能否放置，越界时隐藏。</summary>
    public void Show(GameFightLogic logic, Vector2 point)
    {
        if (!TryCell(logic, point, out var target, out _))
        {
            Hide();
            return;
        }
        Rect safe = Screen.safeArea;
        Vector2 local = (point - safe.min) * root.rect.width / Mathf.Max(1, safe.width);
        local.x = Mathf.Clamp(local.x, 60 * dp, root.rect.width - 60 * dp);
        local.y += local.y > root.rect.height - 116 * dp ? -74 * dp : 74 * dp;
        panel.rectTransform.anchoredPosition = local;
        panel.gameObject.SetActive(true);
        var data = logic.fightData;
        var creature = logic.selectCreatureCard.cardData.creatureData;
        int cost = logic.IsSkipPutCardMPCost() ? 0 : creature.GetAttributeInt(CreatureAttributeTypeEnum.CMP);
        bool lowMana = data.fightDefenseCoreCreature != null && data.fightDefenseCoreCreature.fightCreatureData.MPCurrent < cost;
        bool busy = data.CheckDefenseCreatureByPos(target);
        for (int i = 0; i < cells.Length; i++)
        {
            if (i == 4)
                continue;
            var pos = target + new Vector3Int(i % 3 - 1, 0, i / 3 - 1);
            cells[i].color = !Inside(data, pos) ? Color.clear : data.CheckDefenseCreatureByPos(pos)
                ? new Color32(55, 55, 55, 255) : new Color32(150, 150, 150, 255);
        }
        bool canDeploy = !busy && !lowMana;
        cells[4].color = canDeploy ? Color.white : Color.black;
        valid.enabled = canDeploy;
        invalid.enabled = !canDeploy;
        state.text = busy ? T("此格已有魔物", "Occupied") : lowMana ? TextHandler.Instance.GetTextById(50006)
            : T($"松手放置 · {cost} MP", $"Deploy · {cost} MP");
        if (preview == null)
            preview = CreatureHandler.Instance.manager.GetCreatureSelectPreview(creature);
        preview.transform.position = target;
        preview.SetActive(!busy);
    }

    /// <summary>取消预览时只隐藏共享预制，下一张牌由原管理器更新骨骼。</summary>
    public void Hide()
    {
        panel.gameObject.SetActive(false);
        if (preview != null)
            preview.SetActive(false);
        preview = null;
    }
    #endregion
}
