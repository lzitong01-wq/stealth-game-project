using System.Collections;
using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 道具在场景中的实体（投掷物 / 布置陷阱）。
    /// 对应策划案 5.3 行为：「检测与敌人/场景的碰撞，播放对应动画」，
    /// 并完整驱动 6 状态流转：
    ///   - 投掷类：实体飞行中 → 实体碰撞后 → 已使用（回池）
    ///   - 布置类：已布置未使用 → 已布置已使用 → 已使用（回池）
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemEntity : MonoBehaviour
    {
        enum Mode
        {
            None,
            Thrown,
            Placed
        }

        public string PoolKey { get; private set; }
        public ItemState CurrentState { get; private set; } = ItemState.Unused;
        public ItemDefinition Definition { get; private set; }

        ItemEntityPool pool;
        ItemSystemController owner;
        int slotIndex;
        Mode mode;
        bool triggered;

        Vector3 flightStart;
        Vector3 flightTarget;
        float flightElapsed;
        float flightDuration;
        float flightArc;
        int obstacleMask;

        SphereCollider triggerVolume;
        Animator animator;
        Coroutine lingerRoutine;

        public void ResetForReuse(string key, ItemEntityPool ownerPool)
        {
            PoolKey = key;
            pool = ownerPool;
            mode = Mode.None;
            triggered = false;
            CurrentState = ItemState.Unused;
            flightElapsed = 0f;
            if (lingerRoutine != null)
            {
                StopCoroutine(lingerRoutine);
                lingerRoutine = null;
            }

            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (obstacleMask == 0)
                obstacleMask = LayerMask.GetMask(StealthLayers.Obstacle);
        }

        public void OnReleasedToPool()
        {
            if (lingerRoutine != null)
            {
                StopCoroutine(lingerRoutine);
                lingerRoutine = null;
            }
            mode = Mode.None;
            triggered = false;
        }

        /// <summary>
        /// 以抛物线投掷发射（实体飞行中）。
        /// </summary>
        public void Launch(ItemSystemController controller, ItemDefinition def, int sourceSlot,
            Vector3 startPos, Vector3 targetPos)
        {
            owner = controller;
            Definition = def;
            slotIndex = sourceSlot;
            mode = Mode.Thrown;
            triggered = false;

            flightStart = startPos;
            flightTarget = targetPos;
            flightElapsed = 0f;
            flightDuration = Mathf.Max(0.15f, def != null ? def.throwFlightTime : 0.42f);
            flightArc = def != null ? def.throwArcHeight : 1.15f;

            transform.position = startPos;
            EnsureTriggerVolume(false, 0.15f);
            UpdateRangeHalo(false, 0f);

            TransitionState(ItemState.EntityInFlight, startPos);
        }

        /// <summary>
        /// 布置到地面成为陷阱（已布置未使用）。
        /// </summary>
        public void PlaceAsTrap(ItemSystemController controller, ItemDefinition def, int sourceSlot, Vector3 groundPos)
        {
            owner = controller;
            Definition = def;
            slotIndex = sourceSlot;
            mode = Mode.Placed;
            triggered = false;

            transform.position = groundPos;
            float radius = def != null ? Mathf.Max(0.6f, def.effectRadius) : 1.5f;
            EnsureTriggerVolume(true, radius);
            UpdateRangeHalo(true, radius);

            TransitionState(ItemState.PlacedInactive, groundPos);
        }

        void Update()
        {
            if (triggered || Definition == null)
                return;

            if (mode == Mode.Thrown)
                TickFlight();
            else if (mode == Mode.Placed)
                TickTrapDetection();
        }

        void TickFlight()
        {
            Vector3 prevPos = transform.position;
            flightElapsed += Time.deltaTime;
            float u = Mathf.Clamp01(flightElapsed / flightDuration);

            Vector3 nextPos = Vector3.Lerp(flightStart, flightTarget, u);
            nextPos.y += Mathf.Sin(u * Mathf.PI) * flightArc;

            // 沿飞行轨迹检测障碍物与敌人碰撞（防高速穿模）
            Vector3 step = nextPos - prevPos;
            float dist = step.magnitude;
            if (dist > 0.001f)
            {
                Vector3 dir = step / dist;

                // 1. 优先检测是否命中敌人
                if (TryHitEnemyAlongSegment(prevPos, nextPos, out EnemyAgent hitEnemy, out Vector3 enemyHitPos))
                {
                    transform.position = enemyHitPos;
                    HandleThrownImpact(enemyHitPos, hitEnemy);
                    return;
                }

                // 2. 检测场景障碍物碰撞
                if (obstacleMask != 0 && Physics.SphereCast(prevPos, 0.09f, dir, out RaycastHit hit, dist, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    Vector3 impactPos = hit.point + hit.normal * 0.08f;
                    transform.position = impactPos;
                    HandleThrownImpact(impactPos, null);
                    return;
                }
            }

            transform.position = nextPos;
            transform.Rotate(new Vector3(360f, 240f, 0f) * Time.deltaTime, Space.Self);

            if (u >= 1f)
                HandleThrownImpact(flightTarget, null);
        }

        bool TryHitEnemyAlongSegment(Vector3 a, Vector3 b, out EnemyAgent hitEnemy, out Vector3 hitPoint)
        {
            hitEnemy = null;
            hitPoint = b;
            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;
                Vector3 center = enemy.transform.position + Vector3.up * 0.9f;
                Vector3 closest = ClosestPointOnSegment(a, b, center);
                if (Vector3.Distance(closest, center) <= 0.55f)
                {
                    hitEnemy = enemy;
                    hitPoint = closest;
                    return true;
                }
            }
            return false;
        }

        static Vector3 ClosestPointOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float sqr = ab.sqrMagnitude;
            if (sqr < 0.00001f)
                return a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / sqr);
            return a + ab * t;
        }

        void HandleThrownImpact(Vector3 hitPos, EnemyAgent directEnemy)
        {
            if (triggered)
                return;
            triggered = true;

            PlayHitAnimation();
            TransitionState(ItemState.EntityCollided, hitPos);

            int affected = ApplyImpactEffect(hitPos, directEnemy);
            owner?.NotifyEntityResolved(slotIndex, Definition, CurrentState, hitPos, affected);

            lingerRoutine = StartCoroutine(LingerThenRecycle());
        }

        void TickTrapDetection()
        {
            float radius = Mathf.Max(0.6f, Definition.effectRadius);
            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;

                Vector3 delta = enemy.transform.position - transform.position;
                delta.y = 0f;
                if (delta.magnitude <= radius)
                {
                    TriggerTrap(enemy);
                    return;
                }
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (triggered || mode != Mode.Placed || Definition == null)
                return;
            EnemyAgent enemy = other.GetComponentInParent<EnemyAgent>();
            if (enemy != null && !enemy.IsDead)
                TriggerTrap(enemy);
        }

        void TriggerTrap(EnemyAgent firstEnemy)
        {
            if (triggered)
                return;
            triggered = true;

            Vector3 pos = transform.position;
            PlayHitAnimation();
            TransitionState(ItemState.PlacedActivated, pos);

            int affected = ApplyImpactEffect(pos, firstEnemy);
            owner?.NotifyEntityResolved(slotIndex, Definition, CurrentState, pos, affected);

            lingerRoutine = StartCoroutine(LingerThenRecycle());
        }

        int ApplyImpactEffect(Vector3 center, EnemyAgent directEnemy)
        {
            int affected = 0;
            float radius = Mathf.Max(0.5f, Definition.effectRadius);

            // 可视范围波纹
            pool?.SpawnPulse(center, radius, Definition.tintColor, 0.55f);

            // 声音联动（直接发给团队 StealthNoise → EnemyAgent.OnNoise）
            if (Definition.emitLandingNoise)
                StealthNoise.Emit(center, Definition.landingNoiseKind, Definition.landingNoiseTracksPlayer, this);

            // 检查是否位于积水区（策划案 5.4.1：电水反应电死）
            ElectricWaterZone waterZone = FindOverlappingWater(center, radius);

            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                    continue;

                Vector3 flat = enemy.transform.position - center;
                flat.y = 0f;
                bool inRange = enemy == directEnemy || flat.magnitude <= radius;
                if (!inRange)
                    continue;

                switch (Definition.effectType)
                {
                    case ItemEffectType.Stun:
                        enemy.ApplyDisable(Definition.effectDuration, true);
                        if (enemy.IsStunned)
                            affected++;
                        break;

                    case ItemEffectType.Paralyze:
                        if (waterZone != null)
                        {
                            // 布置在积水区：自动通电并触发电水高额伤害！
                            waterZone.SetPowered(true);
                            enemy.TakeDamage(Mathf.Max(waterZone.damage, 100f), this);
                            affected++;
                        }
                        else
                        {
                            enemy.ApplyDisable(Definition.effectDuration, false);
                            if (Definition.effectValue > 0f)
                                enemy.TakeDamage(Definition.effectValue, this);
                            affected++;
                        }
                        break;

                    case ItemEffectType.Lure:
                        // 声音已通过 StealthNoise.Emit(ThrowLanding) 广播给所有听觉/视觉敌人
                        affected++;
                        break;
                }
            }

            return affected;
        }

        static ElectricWaterZone FindOverlappingWater(Vector3 center, float radius)
        {
            ElectricWaterZone[] zones = FindObjectsOfType<ElectricWaterZone>();
            for (int i = 0; i < zones.Length; i++)
            {
                ElectricWaterZone zone = zones[i];
                if (zone == null)
                    continue;
                Collider col = zone.GetComponent<Collider>();
                if (col != null)
                {
                    Vector3 closest = col.ClosestPoint(center);
                    if (Vector3.Distance(closest, center) <= radius + 0.35f)
                        return zone;
                }
                else if (Vector3.Distance(zone.transform.position, center) <= radius + 1.5f)
                {
                    return zone;
                }
            }
            return null;
        }

        void TransitionState(ItemState nextState, Vector3 pos)
        {
            ItemState prev = CurrentState;
            CurrentState = nextState;
            owner?.NotifyEntityStateChanged(slotIndex, Definition, prev, nextState, pos);
        }

        void EnsureTriggerVolume(bool enabledVolume, float radius)
        {
            if (triggerVolume == null)
                triggerVolume = GetComponent<SphereCollider>();
            if (triggerVolume == null)
                triggerVolume = gameObject.AddComponent<SphereCollider>();

            triggerVolume.isTrigger = true;
            triggerVolume.enabled = enabledVolume;
            float maxScale = Mathf.Max(0.01f, Mathf.Max(transform.localScale.x, transform.localScale.z));
            triggerVolume.radius = radius / maxScale;
        }

        void UpdateRangeHalo(bool show, float worldRadius)
        {
            Transform halo = transform.Find("RangeHalo");
            if (halo == null)
                return;
            halo.gameObject.SetActive(show);
            if (!show)
                return;

            float sx = Mathf.Max(0.01f, transform.localScale.x);
            float sz = Mathf.Max(0.01f, transform.localScale.z);
            halo.localScale = new Vector3((worldRadius * 2f) / sx, 0.08f, (worldRadius * 2f) / sz);
        }

        void PlayHitAnimation()
        {
            if (animator != null)
                animator.SetTrigger("Hit");
        }

        IEnumerator LingerThenRecycle()
        {
            float wait = Definition != null ? Mathf.Max(0.2f, Definition.entityLingerAfterHit) : 1.0f;
            yield return new WaitForSeconds(wait);
            TransitionState(ItemState.Used, transform.position);
            if (pool != null)
                pool.ReleaseEntity(this);
            else
                Destroy(gameObject);
        }

        void OnDrawGizmosSelected()
        {
            if (Definition == null)
                return;
            Gizmos.color = new Color(Definition.tintColor.r, Definition.tintColor.g, Definition.tintColor.b, 0.35f);
            Gizmos.DrawWireSphere(transform.position, Definition.effectRadius);
        }
    }
}
