using UnityEngine;

namespace StealthPrototype
{
    public enum VisionBlockReason
    {
        NoTarget,
        NotTargetable,
        OutOfRange,
        OutOfAngle,
        Occluded,
        Visible
    }

    public struct VisionQuery
    {
        public Vector3 eyePosition;
        public Vector3 forward;
        public Vector3 selfFlatPosition;
        public Vector3 targetFlatPosition;
        public Vector3 targetPoint;
        public float maxDistance;
        public float fullViewAngle;
        public LayerMask occlusionMask;
        public Transform ignoreSelfRoot;
        public Transform ignoreTargetRoot;
    }

    public struct VisionResult
    {
        public VisionBlockReason reason;
        public bool inRange;
        public bool inAngle;
        public bool blocked;
        public float flatDistance;
        public float angle;
        public Collider blocker;
        public Vector3 rayEnd;
        public bool rayHitObstacle;

        public static VisionResult None(VisionBlockReason reason)
        {
            return new VisionResult { reason = reason };
        }
    }

    /// <summary>
    /// 距离、扇形角度、眼部到主角连线掩体遮挡三项判定（对齐策划案 5.4 巡视射线）。
    /// 敌人判定、近战遮挡、视野锥截断与道具预览共用此射线检测，确保所见即所判且零 GC。
    /// </summary>
    public static class StealthVision
    {
        static readonly RaycastHit[] hitBuffer = new RaycastHit[32];

        /// <summary>
        /// 默认掩体遮挡层：同时包含 Obstacle 层与 Default 层（兼容未手动切层的墙体、门扇、掩体）。
        /// 自身、主角、触发器、地面拾取物与 NPC 会由射线过滤器自动忽略。
        /// </summary>
        public static int DefaultOcclusionMask => LayerMask.GetMask(StealthLayers.Obstacle, "Default");

        public static VisionResult Evaluate(VisionQuery query)
        {
            Vector3 forward = query.forward;
            forward.y = 0f;

            Vector3 toTarget = query.targetFlatPosition - query.selfFlatPosition;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;

            float angle = 0f;
            if (forward.sqrMagnitude > 0.0001f && distance > 0.001f)
                angle = Vector3.Angle(forward.normalized, toTarget / distance);

            bool inRange = distance <= query.maxDistance;
            bool inAngle = distance <= 0.001f || angle <= query.fullViewAngle * 0.5f;

            bool blocked = false;
            Collider blocker = null;
            Vector3 rayEnd = query.targetPoint;

            int mask = query.occlusionMask.value != 0 ? query.occlusionMask.value : DefaultOcclusionMask;
            if (IsSegmentBlocked(query.eyePosition, query.targetPoint, mask, query.ignoreSelfRoot, query.ignoreTargetRoot, out RaycastHit hit))
            {
                blocked = true;
                blocker = hit.collider;
                rayEnd = hit.point;
            }

            VisionBlockReason reason;
            if (!inRange)
                reason = VisionBlockReason.OutOfRange;
            else if (!inAngle)
                reason = VisionBlockReason.OutOfAngle;
            else if (blocked)
                reason = VisionBlockReason.Occluded;
            else
                reason = VisionBlockReason.Visible;

            return new VisionResult
            {
                reason = reason,
                inRange = inRange,
                inAngle = inAngle,
                blocked = blocked,
                flatDistance = distance,
                angle = angle,
                blocker = blocker,
                rayEnd = rayEnd,
                rayHitObstacle = blocked
            };
        }

        /// <summary>
        /// 检测两点之间连线是否被掩体/墙体遮挡（零 GC）。
        /// </summary>
        public static bool IsSegmentBlocked(
            Vector3 from,
            Vector3 to,
            LayerMask mask,
            Transform ignoreSelfRoot,
            Transform ignoreTargetRoot,
            out RaycastHit closestHit)
        {
            closestHit = default;
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist <= 0.05f)
                return false;
            return RaycastObstacle(from, delta / dist, dist, mask, ignoreSelfRoot, ignoreTargetRoot, out closestHit);
        }

        /// <summary>
        /// 沿指定方向投射掩体遮挡射线，自动过滤自身、目标、角色层与小型交互拾取物（零 GC）。
        /// </summary>
        public static bool RaycastObstacle(
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            LayerMask mask,
            Transform ignoreSelfRoot,
            Transform ignoreTargetRoot,
            out RaycastHit closestHit)
        {
            closestHit = default;
            if (maxDistance <= 0.01f)
                return false;

            int effectiveMask = mask.value != 0 ? mask.value : DefaultOcclusionMask;
            int count = Physics.RaycastNonAlloc(
                origin,
                direction,
                hitBuffer,
                maxDistance,
                effectiveMask,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hitBuffer[i];
                if (h.collider == null)
                    continue;
                if (h.distance >= bestDist)
                    continue;
                if (IsIgnoredOccluder(h.collider, ignoreSelfRoot, ignoreTargetRoot))
                    continue;

                bestDist = h.distance;
                closestHit = h;
                found = true;
            }

            return found;
        }

        static bool IsIgnoredOccluder(Collider col, Transform ignoreSelfRoot, Transform ignoreTargetRoot)
        {
            Transform tr = col.transform;
            if (ignoreSelfRoot != null && (tr == ignoreSelfRoot || tr.IsChildOf(ignoreSelfRoot)))
                return true;
            if (ignoreTargetRoot != null && (tr == ignoreTargetRoot || tr.IsChildOf(ignoreTargetRoot)))
                return true;

            int layer = col.gameObject.layer;
            if (layer == StealthLayers.PlayerIndex
                || layer == StealthLayers.EnemyIndex
                || layer == 2 // Ignore Raycast
                || layer == 4 // Water
                || layer == 5) // UI
                return true;

            // Default 层上的小型可拾取物/NPC 不应充当潜行掩体，但门扇/墙体/家具应阻挡视线
            if (layer == 0)
            {
                if (col.GetComponentInParent<Items.ItemPickupProp>() != null)
                    return true;
                if (col.GetComponentInParent<Items.ItemEntity>() != null)
                    return true;
                if (col.GetComponentInParent<StoryPickup>() != null)
                    return true;
                if (col.GetComponentInParent<StoryNpc>() != null)
                    return true;
                OfficeProp prop = col.GetComponentInParent<OfficeProp>();
                if (prop != null && prop.kind != OfficeProp.Kind.Door)
                    return true;
            }

            return false;
        }

        public static string Describe(VisionBlockReason reason)
        {
            switch (reason)
            {
                case VisionBlockReason.NoTarget: return "无目标";
                case VisionBlockReason.NotTargetable: return "目标不可侦测";
                case VisionBlockReason.OutOfRange: return "不可见：超出视距";
                case VisionBlockReason.OutOfAngle: return "不可见：超出视角";
                case VisionBlockReason.Occluded: return "不可见：被掩体遮挡";
                case VisionBlockReason.Visible: return "可见";
                default: return reason.ToString();
            }
        }
    }
}
