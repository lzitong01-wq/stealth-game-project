using UnityEngine;

namespace PlayerMotion
{
    /// <summary>
    /// 通用障碍物探针：墙、办公桌、矮柜台、隔断，只要在障碍层上就算掩体。
    ///
    /// 用胶囊重叠而不是射线：射线要么高度对不上（桌面 0.9m，射线 0.92m 正好擦过去），
    /// 要么得铺很多层。胶囊直接把「身体周围」的碰撞体捞出来，再用 ClosestPoint 算最近距离，
    /// 法线就是「障碍物 → 角色」，正好是 CoverNormal 要的语义。
    /// </summary>
    public static class ObstacleProbe
    {
        private const int MaxHits = 32;
        private static readonly Collider[] _hits = new Collider[MaxHits];

        /// <param name="feet">脚底世界坐标</param>
        /// <param name="facingDeg">当前朝向（度，绕 Y）</param>
        /// <param name="mask">障碍物层</param>
        /// <param name="range">最远判定距离（超过它就不算「贴着」）</param>
        /// <param name="bodyRadius">角色半径，决定胶囊胖瘦</param>
        public static CoverInfo Query(Vector3 feet, float facingDeg, LayerMask mask,
                                      float range = 1.25f, float bodyRadius = 0.32f)
        {
            var info = new CoverInfo
            {
                Available = false,
                Distance = 999f,
                Side = 1,
                Normal = new Vector3(-1f, 0f, 0f),
                Height = 1.65f
            };

            if (mask.value == 0)
                return info;

            // 上半身一段胶囊：能同时覆盖到矮柜台、桌面和墙面
            Vector3 bottom = feet + Vector3.up * 0.25f;
            Vector3 top = feet + Vector3.up * 1.35f;
            Vector3 center = feet + Vector3.up * 0.8f;

            int count = Physics.OverlapCapsuleNonAlloc(
                bottom, top, bodyRadius + range, _hits, mask, QueryTriggerInteraction.Ignore);

            float best = range;
            Vector3 bestNormal = Vector3.forward;
            float bestHeight = 1.65f;
            bool found = false;

            for (int i = 0; i < count; i++)
            {
                Collider col = _hits[i];
                if (col == null)
                    continue;

                Vector3 closest = col.ClosestPoint(center);
                Vector3 diff = center - closest;
                diff.y = 0f;
                float d = diff.magnitude;

                // d≈0 表示中心已经在碰撞体内部（贴身贴太紧），跳过避免除零
                if (d < 0.02f || d > range || d >= best)
                    continue;

                best = d;
                bestNormal = diff / d;
                bestHeight = col.bounds.max.y;
                found = true;
            }

            if (!found)
                return info;

            info.Available = true;
            info.Distance = best;
            info.Normal = bestNormal;
            info.Height = bestHeight;
            info.Side = (sbyte)(DotRight(bestNormal, facingDeg) > 0f ? -1 : 1);
            return info;
        }

        private static float DotRight(Vector3 normal, float facingDeg)
        {
            float yaw = facingDeg * Mathf.Deg2Rad;
            float rightX = Mathf.Cos(yaw);
            float rightZ = -Mathf.Sin(yaw);
            return normal.x * rightX + normal.z * rightZ;
        }
    }
}
