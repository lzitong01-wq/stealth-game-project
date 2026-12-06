using UnityEngine;
using UnityEngine.Events;

namespace StealthPrototype
{
    /// <summary>
    /// 临时玩家。移动、蹲伏、翻越矮掩体，并接收受击。
    /// 敌人只通过 IStealthTarget 读取位置和检测点。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [AddComponentMenu("Stealth/Prototype Player")]
    public class PrototypePlayerController : MonoBehaviour, IStealthTarget
    {
        enum VaultMotion
        {
            None,
            Windup,
            Cross,
            Recover
        }

        [Header("移动")]
        public float standSpeed = 5f;
        public float crouchSpeed = 2.5f;
        [Tooltip("按住左 Shift 移动时的速度。合并动作系统后新增，原临时玩家不加速。")]
        public float sprintSpeed = 6.5f;
        public float gravity = -24f;
        public Camera viewCamera;

        /// <summary>
        /// 位移锁。动作层接管位移时（翻滚中）由 PlayerMotionBridge 临时打开，
        /// 避免「翻滚位移 + 走路位移」叠加成双倍速度。
        /// 默认 false，原逻辑完全不受影响。
        /// </summary>
        [System.NonSerialized]
        public bool movementLocked;

        [Header("体型")]
        public float standHeight = 1.8f;
        public float crouchHeight = 0.95f;
        public float bodyRadius = 0.32f;

        [Header("视线检测点（离地高度）")]
        public float standVisionHeight = 1.5f;
        public float crouchVisionHeight = 0.7f;

        [Header("站起时头顶检测")]
        public LayerMask obstacleMask;

        [Header("翻越")]
        public float vaultStickDistance = 1.2f;
        public float vaultFaceAngle = 55f;
        public float vaultWindup = 0.28f;
        public float vaultCross = 0.78f;
        public float vaultRecover = 0.32f;
        [Tooltip("越过掩体后继续前滚的距离。原值只落在掩体背面 0.6m，跨不过两个掩体之间的空隙。")]
        public float vaultExitDistance = 1f;

        [Header("受击")]
        [Tooltip("累计受击达到这个次数后死亡。0 表示只播放受击，不进入死亡。maxHealth 大于 0 时改用血量。")]
        public int hitsToDie;
        [Tooltip("大于 0 时启用血量。行政处测试关为 3。")]
        public float maxHealth;
        public UnityEvent onHit;

        public Transform body;
        public Transform visionMarker;

        public bool IsCrouching => crouching;
        public bool IsDead => dead;
        public bool IsVaulting => vaultMotion != VaultMotion.None;
        public bool HeadBlocked => Time.time < headBlockedUntil;
        public bool UsesHealth => maxHealth > 0.01f;
        public float Health { get; private set; }
        public string VaultPrompt { get; private set; }
        public string VaultDebug { get; private set; }
        public float VaultPose01 { get; private set; }
        /// <summary>翻越过程中的前滚进度 0→1，给动画层做整周翻滚。</summary>
        public float VaultRoll01 { get; private set; }
        public Vector3 WorldPosition => transform.position;
        public Vector3 VisionPoint => transform.position + Vector3.up * (crouching ? crouchVisionHeight : standVisionHeight);
        public bool IsTargetable => !dead && isActiveAndEnabled && gameObject.activeInHierarchy;

        CharacterController controller;
        Vector3 spawnPosition;
        Quaternion spawnRotation;
        float verticalVelocity;
        float headBlockedUntil;
        bool crouching;
        bool sprinting;
        bool spawnSaved;
        bool dead;
        int hitsTaken;
        VaultMotion vaultMotion;
        float vaultTimer;
        Vector3 vaultStart;
        Vector3 vaultEnd;
        float vaultPeak;
        Vector3 vaultTravel;
        bool vaultSoundSent;
        VaultCover activeCover;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (obstacleMask.value == 0)
                obstacleMask = LayerMask.GetMask(StealthLayers.Obstacle);
            Health = maxHealth;
        }

        void OnEnable()
        {
            StealthTargetRegistry.Register(this);
        }

        void OnDisable()
        {
            StealthTargetRegistry.Unregister(this);
        }

        void Start()
        {
            if (viewCamera == null)
                viewCamera = Camera.main;
            CaptureSpawn();
            Health = maxHealth;
            ApplyStance();
        }

        void Update()
        {
            if (controller == null || !controller.enabled && !IsVaulting)
            {
                if (dead)
                    return;
            }

            if (dead)
                return;

            if (IsVaulting)
            {
                TickVault();
                VaultPrompt = "";
                if (visionMarker != null)
                    visionMarker.position = VisionPoint;
                return;
            }

            RefreshVaultPrompt();
            ReadCrouch();
            Vector3 planar = ReadPlanarMove();
            sprinting = !crouching && planar.sqrMagnitude > 0.0025f && Input.GetKey(KeyCode.LeftShift);

            if (controller.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move((planar * CurrentSpeed + Vector3.up * verticalVelocity) * Time.deltaTime);

            if (planar.sqrMagnitude > 0.0025f)
            {
                Quaternion look = Quaternion.LookRotation(planar, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 14f * Time.deltaTime);
            }

            if (visionMarker != null)
                visionMarker.position = VisionPoint;
        }

        float CurrentSpeed => movementLocked ? 0f : (crouching ? crouchSpeed : (sprinting ? sprintSpeed : standSpeed));

        void ReadCrouch()
        {
            if (!Input.GetKeyDown(KeyCode.LeftControl))
                return;

            if (crouching)
            {
                if (!HasHeadroom())
                {
                    headBlockedUntil = Time.time + 1.2f;
                    return;
                }

                crouching = false;
            }
            else
            {
                BeginCrouch();
                return;
            }

            ApplyStance();
        }

        public void BeginCrouch()
        {
            if (dead || IsVaulting || crouching)
                return;
            crouching = true;
            ApplyStance();
            StealthNoise.Emit(transform.position, StealthNoiseKind.CrouchStart, true, this);
        }

        Vector3 ReadPlanarMove()
        {
            float x = 0f;
            float y = 0f;
            if (Input.GetKey(KeyCode.D)) x += 1f;
            if (Input.GetKey(KeyCode.A)) x -= 1f;
            if (Input.GetKey(KeyCode.W)) y += 1f;
            if (Input.GetKey(KeyCode.S)) y -= 1f;

            Vector2 input = new Vector2(x, y);
            if (input.sqrMagnitude > 1f)
                input.Normalize();
            if (input.sqrMagnitude < 0.0001f)
                return Vector3.zero;

            Vector3 screenRight = Vector3.right;
            Vector3 screenUp = Vector3.forward;
            if (viewCamera != null)
            {
                screenRight = viewCamera.transform.right;
                screenRight.y = 0f;
                screenUp = viewCamera.transform.forward;
                screenUp.y = 0f;
            }

            if (screenRight.sqrMagnitude < 0.0001f)
                screenRight = Vector3.right;
            if (screenUp.sqrMagnitude < 0.0001f)
                screenUp = Vector3.forward;

            screenRight.Normalize();
            screenUp.Normalize();
            return screenRight * input.x + screenUp * input.y;
        }

        public void ApplyStance()
        {
            if (controller == null)
                controller = GetComponent<CharacterController>();

            float height = crouching ? crouchHeight : standHeight;
            float minHeight = bodyRadius * 2f + 0.02f;
            if (height < minHeight)
                height = minHeight;

            controller.radius = bodyRadius;
            controller.height = height;
            controller.center = new Vector3(0f, height * 0.5f, 0f);
            controller.stepOffset = 0.2f;
            controller.slopeLimit = 50f;

            if (body != null)
            {
                float meshRadius = 0.5f;
                float meshHeight = 2f;
                body.localScale = new Vector3(bodyRadius / meshRadius, height / meshHeight, bodyRadius / meshRadius);
                body.localPosition = new Vector3(0f, height * 0.5f, 0f);
            }

            if (visionMarker != null)
                visionMarker.position = VisionPoint;
        }

        public bool HasHeadroom()
        {
            float radius = bodyRadius * 0.9f;
            Vector3 bottom = transform.position + Vector3.up * (radius + 0.05f);
            Vector3 top = transform.position + Vector3.up * (standHeight - radius);
            if (top.y <= bottom.y + 0.01f)
                return true;

            return !Physics.CheckCapsule(bottom, top, radius, obstacleMask, QueryTriggerInteraction.Ignore);
        }

        void RefreshVaultPrompt()
        {
            VaultPrompt = "";
            if (TryPlanVault(out _, out _))
            {
                VaultPrompt = "E 翻越";
                return;
            }

            // 站着靠近柜台时也给一句提示，否则玩家根本不知道这里能翻。
            // 真正执行仍然要求蹲姿（潜行规则），提示只负责把位置和方法说清楚。
            if (!crouching && NearVaultCover())
                VaultPrompt = "Ctrl 蹲下后可翻越";
        }

        bool NearVaultCover()
        {
            VaultCover[] covers = FindObjectsOfType<VaultCover>();
            for (int i = 0; i < covers.Length; i++)
            {
                Collider hull = covers[i] != null ? covers[i].GetComponent<Collider>() : null;
                if (hull == null)
                    continue;

                Vector3 point = hull.bounds.ClosestPoint(transform.position);
                Vector3 to = point - transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance > vaultStickDistance + 1f)
                    continue;

                Vector3 forward = transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f)
                    forward = Vector3.forward;
                forward.Normalize();
                Vector3 face = distance > 0.05f ? to / distance : forward;
                if (Vector3.Angle(forward, face) <= vaultFaceAngle)
                    return true;
            }

            return false;
        }

        public bool TryBeginVault()
        {
            if (dead || IsVaulting)
                return false;
            if (!TryPlanVault(out VaultCover cover, out Vector3 landing))
                return false;

            Collider hull = cover.GetComponent<Collider>();
            Vector3 center = hull != null ? hull.bounds.center : cover.transform.position;
            Vector3 travel = landing - transform.position;
            travel.y = 0f;
            if (travel.sqrMagnitude < 0.0001f)
                return false;

            activeCover = cover;
            vaultStart = transform.position;
            vaultEnd = landing;
            vaultTravel = travel.normalized;
            float top = hull != null ? hull.bounds.max.y : cover.transform.position.y + 0.5f;
            // 翻滚要整个人从掩体上方过去，脚底必须高过台面，不能只抬 0.35m 让小腿穿进去。
            vaultPeak = Mathf.Max(vaultStart.y + 0.35f, top + 0.05f);
            vaultMotion = VaultMotion.Windup;
            vaultTimer = 0f;
            vaultSoundSent = false;
            VaultPose01 = 0f;
            VaultRoll01 = 0f;
            VaultPrompt = "";
            if (controller != null)
                controller.enabled = false;
            return true;
        }

        bool TryPlanVault(out VaultCover cover, out Vector3 landing)
        {
            cover = null;
            landing = transform.position;
            if (!crouching)
            {
                VaultDebug = "未下蹲";
                return false;
            }

            VaultCover[] covers = FindObjectsOfType<VaultCover>();
            float best = vaultStickDistance;
            Vector3 bestDir = transform.forward;
            Collider bestHull = null;
            string skip = "数量 " + covers.Length;
            for (int i = 0; i < covers.Length; i++)
            {
                Collider hull = covers[i].GetComponent<Collider>();
                if (hull == null)
                {
                    skip = covers[i].name + " 没有碰撞体";
                    continue;
                }

                Bounds bounds = hull.bounds;
                Vector3 point = bounds.ClosestPoint(transform.position);
                Vector3 to = point - transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                Vector3 face = distance > 0.05f ? to / distance : transform.forward;
                face.y = 0f;
                Vector3 forward = transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f)
                    forward = Vector3.forward;
                forward.Normalize();
                if (face.sqrMagnitude < 0.0001f)
                    face = forward;
                else
                    face.Normalize();
                float angle = Vector3.Angle(forward, face);
                skip = covers[i].name + " 距离 " + distance.ToString("0.00")
                    + " 角度 " + angle.ToString("0")
                    + " 朝向 " + forward.ToString("0.00")
                    + " 范围 " + bounds.center.ToString("0.0");
                if (distance > best)
                    continue;
                if (angle > vaultFaceAngle)
                    continue;
                best = distance;
                cover = covers[i];
                bestDir = face;
                bestHull = hull;
            }

            if (cover == null || bestHull == null)
            {
                VaultDebug = "没有可翻越柜台，" + skip;
                return false;
            }

            // 落点优先取「越过掩体后再前滚一段」，这样能跨过两个掩体之间的空隙。
            // 如果后面被墙/家具堵住，再逐级缩短，保证贴墙的柜台也还能翻。
            float[] extras = { vaultExitDistance, vaultExitDistance * 0.55f, 0.25f };
            string lastFail = "";
            bool planned = false;
            for (int i = 0; i < extras.Length; i++)
            {
                Vector3 candidate = LandingPast(bestHull, bestDir, extras[i]);
                if (!TrySnapGround(ref candidate))
                {
                    lastFail = "落点没有地面 " + candidate.ToString("0.00");
                    continue;
                }

                if (CrouchBlocked(candidate, bestHull))
                {
                    lastFail = "落点蹲不下去 " + candidate.ToString("0.00");
                    continue;
                }

                if (PathBlocked(transform.position, candidate, vaultPeakFor(bestHull), bestHull))
                {
                    lastFail = "跨越路径被挡住 " + candidate.ToString("0.00");
                    continue;
                }

                landing = candidate;
                planned = true;
                VaultDebug = "可以翻越（前滚 " + extras[i].ToString("0.00") + "m）";
                break;
            }

            if (!planned)
            {
                VaultDebug = lastFail;
                return false;
            }

            return true;
        }

        Vector3 LandingPast(Collider hull, Vector3 direction, float extra)
        {
            Bounds bounds = hull.bounds;
            float span = Mathf.Abs(direction.x) * bounds.extents.x + Mathf.Abs(direction.z) * bounds.extents.z;
            Vector3 exit = bounds.center + direction * (span + 0.02f);
            exit.y = transform.position.y;
            return exit + direction * (bodyRadius + 0.28f + extra);
        }

        float vaultPeakFor(Collider hull)
        {
            return Mathf.Max(transform.position.y + 0.35f, hull.bounds.max.y + 0.05f);
        }

        bool TrySnapGround(ref Vector3 feet)
        {
            Vector3 origin = feet + Vector3.up * 1.6f;
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.collider != null && hit.collider.GetComponentInParent<VaultCover>() != null)
                return false;
            feet.y = hit.point.y;
            return feet.y < transform.position.y + 0.4f && feet.y > transform.position.y - 1.2f;
        }

        bool CrouchBlocked(Vector3 feet, Collider ignore)
        {
            return CapsuleHits(feet, ignore);
        }

        bool PathBlocked(Vector3 from, Vector3 to, float peak, Collider ignore)
        {
            for (int i = 1; i <= 4; i++)
            {
                float u = i / 4f;
                Vector3 point = Vector3.Lerp(from, to, u);
                point.y = Mathf.Max(peak + 0.55f, Mathf.Lerp(from.y, to.y, u));
                if (CapsuleHits(point, ignore))
                    return true;
            }

            return false;
        }

        bool CapsuleHits(Vector3 feet, Collider ignore)
        {
            float radius = bodyRadius * 0.86f;
            float height = crouchHeight;
            Vector3 bottom = feet + Vector3.up * (radius + 0.08f);
            Vector3 top = feet + Vector3.up * Mathf.Max(height - radius, radius + 0.05f);
            Collider[] hits = Physics.OverlapCapsule(bottom, top, radius, obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null || hits[i] == ignore)
                    continue;
                if (hits[i].transform == transform || hits[i].transform.IsChildOf(transform))
                    continue;
                if (ignore != null && (hits[i].transform == ignore.transform || hits[i].transform.IsChildOf(ignore.transform)))
                    continue;
                return true;
            }

            return false;
        }

        void TickVault()
        {
            vaultTimer += Time.deltaTime;
            Vector3 face = vaultTravel;
            face.y = 0f;
            if (face.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);

            if (vaultMotion == VaultMotion.Windup)
            {
                VaultPose01 = Mathf.Clamp01(vaultTimer / Mathf.Max(0.05f, vaultWindup)) * 0.35f;
                VaultRoll01 = 0f;
                if (vaultTimer < vaultWindup)
                    return;
                if (!TryPlanVault(out VaultCover cover, out Vector3 landing) || cover != activeCover)
                {
                    AbortVault();
                    return;
                }

                vaultEnd = landing;
                vaultMotion = VaultMotion.Cross;
                vaultTimer = 0f;
                if (!vaultSoundSent)
                {
                    vaultSoundSent = true;
                    Vector3 noise = activeCover != null ? activeCover.transform.position : vaultEnd;
                    StealthNoise.Emit(noise, StealthNoiseKind.Vault, true, this);
                }

                return;
            }

            if (vaultMotion == VaultMotion.Cross)
            {
                float u = Mathf.Clamp01(vaultTimer / Mathf.Max(0.05f, vaultCross));
                float shaped = u * u * (3f - 2f * u);
                Vector3 point = Vector3.Lerp(vaultStart, vaultEnd, shaped);
                // 旧正弦弧线要到中段才升到最高，前半段人还在台面高度时会从柜台里穿过去。
                // 改成「快速抬到台面以上 → 保持 → 末段降落」，前滚一开始就能越过台沿。
                float liftIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shaped / 0.18f));
                float liftOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((shaped - 0.82f) / 0.18f));
                float lift = liftIn * liftOut;
                point.y = Mathf.Lerp(vaultStart.y, vaultEnd.y, shaped)
                          + lift * Mathf.Max(0.15f, vaultPeak - vaultStart.y);
                transform.position = point;
                VaultPose01 = Mathf.Sin(shaped * Mathf.PI);
                VaultRoll01 = shaped;
                if (u < 1f)
                    return;
                transform.position = vaultEnd;
                crouching = true;
                vaultMotion = VaultMotion.Recover;
                vaultTimer = 0f;
                VaultPose01 = 0.2f;
                VaultRoll01 = 1f;
                return;
            }

            VaultPose01 = Mathf.Lerp(0.2f, 0f, Mathf.Clamp01(vaultTimer / Mathf.Max(0.05f, vaultRecover)));
            VaultRoll01 = 1f;
            if (vaultTimer < vaultRecover)
                return;
            FinishVault();
        }

        void FinishVault()
        {
            vaultMotion = VaultMotion.None;
            VaultPose01 = 0f;
            VaultRoll01 = 0f;
            crouching = true;
            transform.position = vaultEnd;
            ApplyStance();
            if (controller != null)
                controller.enabled = true;
            activeCover = null;
        }

        void AbortVault()
        {
            vaultMotion = VaultMotion.None;
            VaultPose01 = 0f;
            VaultRoll01 = 0f;
            if (CapsuleHits(transform.position, null))
            {
                if (!CapsuleHits(vaultStart, null))
                    transform.position = vaultStart;
                else if (!CapsuleHits(vaultEnd, null))
                    transform.position = vaultEnd;
            }

            crouching = true;
            ApplyStance();
            if (controller != null && !dead)
                controller.enabled = true;
            activeCover = null;
        }

        public void ReceiveHit(StealthHitInfo hit)
        {
            if (dead)
                return;

            if (IsVaulting)
                AbortVault();

            if (UsesHealth)
            {
                float loss = hit.amount > 0f ? hit.amount : 1f;
                Health = Mathf.Max(0f, Health - loss);
                if (Health <= 0f)
                {
                    Die(hit);
                    return;
                }

                onHit?.Invoke();
                StealthSignals.RaisePlayerHit(hit);
                return;
            }

            hitsTaken++;
            if (hitsToDie > 0 && hitsTaken >= hitsToDie)
            {
                Die(hit);
                return;
            }

            onHit?.Invoke();
            StealthSignals.RaisePlayerHit(hit);
        }

        /// <summary>
        /// 恢复主角状态（供「精神舒缓贴」等 SAN 回复道具调用；策划案 5.2）。
        /// 返回 true 表示实际产生了恢复，满状态或已死亡时返回 false。
        /// </summary>
        public bool Heal(float amount)
        {
            if (dead || amount <= 0f)
                return false;

            if (UsesHealth)
            {
                if (Health >= maxHealth - 0.001f)
                    return false;
                Health = Mathf.Min(maxHealth, Health + amount);
                return true;
            }

            if (hitsTaken <= 0)
                return false;
            hitsTaken = Mathf.Max(0, hitsTaken - Mathf.CeilToInt(amount));
            return true;
        }

        void Die(StealthHitInfo hit)
        {
            dead = true;
            Health = 0f;
            verticalVelocity = 0f;
            vaultMotion = VaultMotion.None;
            VaultPose01 = 0f;
            VaultRoll01 = 0f;
            VaultPrompt = "";
            if (controller != null)
                controller.enabled = false;

            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null)
                    enemies[i].NotifyTargetLost();
            }

            StealthSignals.RaisePlayerHit(hit);
        }

        public void CaptureSpawn()
        {
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            spawnSaved = true;
        }

        public void ResetState()
        {
            if (!spawnSaved)
                CaptureSpawn();

            dead = false;
            hitsTaken = 0;
            Health = maxHealth;
            crouching = false;
            verticalVelocity = 0f;
            headBlockedUntil = 0f;
            // 翻滚中被打死时动作层已经把位移锁打开了，重开必须清掉，否则新一局不能移动。
            movementLocked = false;
            vaultMotion = VaultMotion.None;
            VaultPose01 = 0f;
            VaultRoll01 = 0f;
            VaultPrompt = "";
            activeCover = null;
            ApplyStance();
            if (controller != null && controller.enabled)
                controller.enabled = false;
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
            controller.enabled = true;
            if (visionMarker != null)
                visionMarker.position = VisionPoint;
        }

        public void Teleport(Vector3 feetPosition, bool crouch)
        {
            if (IsVaulting)
                AbortVault();
            crouching = crouch;
            verticalVelocity = 0f;
            ApplyStance();
            controller.enabled = false;
            transform.position = feetPosition;
            controller.enabled = true;
            if (visionMarker != null)
                visionMarker.position = VisionPoint;
        }

        void OnDrawGizmos()
        {
            Vector3 point = Application.isPlaying
                ? VisionPoint
                : transform.position + Vector3.up * standVisionHeight;
            Gizmos.color = crouching ? new Color(0.2f, 0.9f, 0.85f, 0.95f) : new Color(0.35f, 0.75f, 1f, 0.95f);
            Gizmos.DrawWireSphere(point, 0.12f);
            Gizmos.DrawLine(transform.position, point);
        }
    }
}
