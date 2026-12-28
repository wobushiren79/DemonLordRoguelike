using Spine.Unity;
using UnityEngine;

/// <summary>按舱内净空适配魔物。只在切换目标时测量，出舱期间由进阶动画接管根节点。</summary>
internal sealed class VatCreatureFit : MonoBehaviour
{
    #region 舱内姿态
    private Vector3 originalPosition, originalScale;
    private Bounds naturalBounds;
    private CreatureBean occupant;
    private Spine.Skeleton skeleton;
    private long transformItemId;
    private Vector3 childScale, childPosition;

    /// <summary>供出舱动画恢复原始比例。中心偏移及尺寸以舱的局部坐标表示，原点为 CreatureObj。</summary>
    internal static void GetNaturalPose(Transform hero, out Vector3 scale, out Vector3 centerOffset, out Vector3 size)
    {
        var fit = hero.GetComponent<VatCreatureFit>();
        scale = fit != null ? fit.originalScale : hero.localScale;
        centerOffset = fit != null ? fit.naturalBounds.center : Vector3.zero;
        size = fit != null ? fit.naturalBounds.size : Vector3.zero;
    }

    /// <summary>每只舱独立保存预制体姿态。空舱复原，进度刷新不重播待机或重复缩放。</summary>
    internal static void Apply(Transform hero, SkeletonAnimation actor, MeshRenderer water, CreatureBean creature)
    {
        var fit = hero.GetComponent<VatCreatureFit>();
        if (creature == null || actor == null || actor.skeleton == null)
        {
            if (fit != null)
            {
                hero.localScale = fit.originalScale;
                hero.localPosition = fit.originalPosition;
                fit.occupant = null;
                fit.skeleton = null;
                fit.naturalBounds = default;
            }
            return;
        }
        if (fit == null)
        {
            fit = hero.gameObject.AddComponent<VatCreatureFit>();
            fit.originalPosition = hero.localPosition;
            fit.originalScale = hero.localScale;
        }
        if (fit.occupant == creature && fit.skeleton == actor.skeleton && fit.transformItemId == creature.transformItemId
            && fit.childScale == actor.transform.localScale && fit.childPosition == actor.transform.localPosition)
            return;

        fit.occupant = creature;
        fit.skeleton = actor.skeleton;
        fit.transformItemId = creature.transformItemId;
        fit.childScale = actor.transform.localScale;
        fit.childPosition = actor.transform.localPosition;
        hero.localScale = fit.originalScale;
        hero.localPosition = fit.originalPosition;

        var idle = SpineHandler.Instance.PlayAnim(actor, SpineAnimationStateEnum.Idle, creature, true, 0f);
        actor.Update(0f);
        var bounds = MeasureIdle(actor.skeleton, idle?.Animation);
        fit.naturalBounds = ToVatSpace(hero.parent, actor.transform, bounds);
        fit.naturalBounds.center -= fit.originalPosition;
        if (fit.naturalBounds.size.x <= 0 || fit.naturalBounds.size.y <= 0) return;

        var room = GetChamber(hero.parent, water);
        if (room.size.x <= 0 || room.size.y <= 0) return;
        // 为玻璃内壁、舱盖下沿、注水弹动和蓄力形变留空，只缩小过大的魔物。
        float ratio = Mathf.Min(1f, Mathf.Min(0.84f * room.size.x / fit.naturalBounds.size.x,
            0.78f * room.size.y / fit.naturalBounds.size.y));
        Vector3 center = room.center;
        center.z = fit.originalPosition.z;
        hero.localScale = fit.originalScale * ratio;
        hero.localPosition = center - fit.naturalBounds.center * ratio;
    }
    #endregion

    #region 几何测量
    /// <summary>取玻璃和满水水体的交集。网格在预览时可能未激活，仍按模型局部边界计算。</summary>
    private static Bounds GetChamber(Transform vat, MeshRenderer water)
    {
        var cylinder = water.GetComponent<MeshFilter>()?.sharedMesh;
        var room = ToVatSpace(vat, water.transform, cylinder != null ? cylinder.bounds : water.localBounds);
        var glass = vat.Find("BuildingVat_1-Glass")?.GetComponentInChildren<MeshFilter>(true);
        if (glass == null || glass.sharedMesh == null) return room;
        var wall = ToVatSpace(vat, glass.transform, glass.sharedMesh.bounds);
        if (room.size.x <= 0 || room.size.y <= 0) return wall;
        Vector3 min = Vector3.Max(room.min, wall.min);
        Vector3 max = Vector3.Min(room.max, wall.max);
        if (max.x > min.x && max.y > min.y && max.z > min.z) room.SetMinMax(min, max);
        return room;
    }

    /// <summary>将局部包围盒转换到舱坐标，保留幻化模型的轴心偏移和独立缩放。</summary>
    private static Bounds ToVatSpace(Transform vat, Transform source, Bounds bounds)
    {
        Matrix4x4 matrix = vat.worldToLocalMatrix * source.localToWorldMatrix;
        var result = new Bounds(matrix.MultiplyPoint3x4(bounds.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
            result.Encapsulate(matrix.MultiplyPoint3x4(corner));
        }
        return result;
    }

    /// <summary>在独立骨架上采样一轮待机，合并实际皮肤裁剪后的轮廓，避免每帧追随动作改变比例。</summary>
    private static Bounds MeasureIdle(Spine.Skeleton source, Spine.Animation idle)
    {
        var pose = new Spine.Skeleton(source.Data)
        {
            Skin = source.Skin, ScaleX = source.ScaleX, ScaleY = source.ScaleY, X = source.X, Y = source.Y
        };
        var clipper = new Spine.SkeletonClipping();
        float[] vertices = null;
        Bounds envelope = default;
        int steps = idle != null && idle.Duration > 0 ? 12 : 0;
        for (int i = 0; i <= steps; i++)
        {
            pose.SetupPose();
            float time = steps > 0 ? idle.Duration * i / steps : 0f;
            idle?.Apply(pose, -1f, time, false, null, 1f, Spine.MixFrom.Setup, false, false, false);
            pose.UpdateWorldTransform(Spine.Physics.Reset);
            pose.GetBounds(out float x, out float y, out float w, out float h, ref vertices, clipper);
            if (!(w > 0 && h > 0) || float.IsInfinity(w) || float.IsInfinity(h)) continue;
            var frame = new Bounds(new Vector3(x + w * 0.5f, y + h * 0.5f), new Vector3(w, h));
            if (envelope.size.x == 0) envelope = frame;
            else envelope.Encapsulate(frame);
        }
        return envelope;
    }
    #endregion
}
