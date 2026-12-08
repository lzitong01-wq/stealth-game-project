using UnityEngine;
using PlayerMotion;
using StealthPrototype;
using Joint = PlayerMotion.Joint;

namespace StealthDemo
{
    /// <summary>
    /// 把动作系统接到 VoxelCharacter 的 Animator 上（替换 PlayerMotionBridge 的骨架输出）。
    ///
    /// 为什么另起一个组件而不是改 PlayerMotionBridge：
    ///   原来那套是「23 关节 FK → 12 关节 Transform」，Voxel 是蒙皮模型 + Animator，
    ///   两者输出模型完全不同。共用状态机（MotionSystem）、只换输出层，改动面最小。
    ///
    /// 状态机仍然是 6 态（Idle/Walk/Run/Crouch/Cover/Roll），映射关系：
    ///   Idle      → Walk 冻结帧（这套包没有独立 Idle，Crouch 才是蹲姿待机）
    ///   Walk      → Walk
    ///   Run       → Sprint
    ///   Crouch    → Crouch / CrouchWalk（看速度）
    ///   Cover     → Crouch（贴墙时保持蹲姿，视觉上就是贴着掩体）
    ///   Roll      → Crouch + 整体翻转（包里没有翻滚动画）
    ///
    /// 翻滚位移仍由这里走 CharacterController，和 PlayerMotionBridge 的做法一致。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Player Animator Bridge")]
    [DefaultExecutionOrder(-100)]
    public class PlayerAnimatorBridge : MonoBehaviour
    {
        [Header("引用")]
        public Animator animator;
        [Tooltip("绕这个节点做翻滚翻转，放在髋部高度，避免绕脚底转")]
        public Transform visualRoot;

        [Header("参数")]
        public MotionConfig config = new MotionConfig();
        public float hipHeight = 0.9f;
        [Tooltip("低于这个速度视为静止")]
        public float idleSpeed = 0.15f;

        [Header("翻滚视觉")]
        [Tooltip("绕身体中心翻滚，这个高度是身体中心离脚底的距离")]
        public float rollPivotHeight = 0.62f;
        [Tooltip("贴地补偿：真实蒙皮顶点旋转后仍会略微悬空，实测 -0.17 把中段最高 0.19m 压到贴地")]
        public float rollGroundOffset = -0.17f;
        [Tooltip("翻越时额外抬一点，避免团身从柜台台面里穿过去")]
        public float vaultGroundOffset = 0.06f;
        [Tooltip("CorrectedStances 的蹲伏/蹲走片段实测整体抬高 0.09~0.20m；按 CrouchAmount 下移 visualRoot 让脚贴地")]
        public float crouchGroundDrop = -0.15f;
        [Tooltip("自由翻滚（空格）的距离。1.4m 跨不过两个掩体之间的空隙，改为 2.8m")]
        public float rollDistance = 2.8f;
        public float rollDuration = 0.7f;

        [Header("投掷")]
        [Tooltip("扔杂物引开听觉敌人；落地只发 ThrowLanding 噪声，不跟踪玩家")]
        public KeyCode throwKey = KeyCode.Q;
        public float throwCooldown = 1.2f;
        public float throwRange = 4.5f;
        public float throwFlight = 0.45f;
        public float throwArc = 1.15f;

        // Stance direction is corrected in baked animation clips, not by twisting bones here.

        PrototypePlayerController player;
        CharacterController body;
        Camera viewCamera;

        readonly MotionRuntime runtime = MotionRuntime.Create(Vector3.zero);
        bool wasDead;

        Vector3 visualRootBasePos;
        Vector3[] childBasePos;
        bool rollPoseActive;
        bool wasRolling;
        float nextThrowTime;

        // 翻滚/翻越只有约 0.7 秒，期间复用一个 Mesh 采样真实蒙皮姿态；
        // 普通站立/蹲走不调用 BakeMesh，避免常态 CPU/GC 开销。
        Mesh rollProbeMesh;

        // 开始动作时的 visualRoot 高度：站立是 0.90，蹲姿已含 -0.15 贴地补偿。
        // 用它做插值起点，避免蹲姿起滚第一帧被拉回站立高度。
        float rollStartRootY;

        void OnEnable()
        {
            StealthSignals.PlayerHit += HandlePlayerHit;
        }

        void OnDisable()
        {
            StealthSignals.PlayerHit -= HandlePlayerHit;
        }

        void OnDestroy()
        {
            if (rollProbeMesh != null)
                Destroy(rollProbeMesh);
        }

        /// <summary>受击时播 Hit / CrouchHit。翻滚/翻越期间不抢姿态，避免站姿把人顶到天上。</summary>
        void HandlePlayerHit(StealthHitInfo hit)
        {
            if (animator == null || player == null || player.IsDead)
                return;
            if (runtime.State == MotionState.Roll || player.IsVaulting)
                return;
            animator.SetTrigger("Hit");
        }

        public MotionState State => runtime.State;
        public MotionRuntime Runtime => runtime;

        bool supportsDeathKind;

        void Awake()
        {
            player = GetComponentInParent<PrototypePlayerController>();
            body = GetComponentInParent<CharacterController>();
            viewCamera = player != null ? player.viewCamera : null;

            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
                supportsDeathKind = System.Array.Exists(animator.parameters,
                    p => p.name == "DeathKind" && p.type == AnimatorControllerParameterType.Int);
            if (visualRoot == null && animator != null) visualRoot = animator.transform;

            // 上一版可能把 speed 冻成 0 了，这里兜底恢复
            if (animator != null) animator.speed = 1f;

            // Animator owns the complete pose, including crouch and stand-up transitions.

            if (player != null)
            {
                config.walkSpeed = player.standSpeed;
                config.crouchSpeed = player.crouchSpeed;
                config.runSpeed = player.sprintSpeed;
            }
            config.turnSpeed = 720f;
            // 位移距离以这里的字段为准：场景里序列化的 MotionConfig 还是旧的 1.4m，
            // 只改默认值不会生效。
            config.rollDistance = rollDistance;
            config.rollDuration = rollDuration;

            // 旋转中心抬到髋部：模型整体下移同样的量，脚仍踩在地面。
            // 只做一次（避免重复 Awake 累积偏移），之后翻滚只改 rotation。
            if (visualRoot != null && Mathf.Abs(visualRoot.localPosition.y) < 0.001f)
            {
                visualRoot.localPosition = new Vector3(0f, hipHeight, 0f);
                for (int i = 0; i < visualRoot.childCount; i++)
                    visualRoot.GetChild(i).localPosition -= new Vector3(0f, hipHeight, 0f);
            }

            // 记下翻滚前的基准位置，翻滚时临时把旋转中心挪到身体中心，结束后原样还原。
            if (visualRoot != null)
            {
                visualRootBasePos = visualRoot.localPosition;
                rollStartRootY = visualRootBasePos.y;
                childBasePos = new Vector3[visualRoot.childCount];
                for (int i = 0; i < visualRoot.childCount; i++)
                    childBasePos[i] = visualRoot.GetChild(i).localPosition;
            }
        }

        void Update()
        {
            if (player == null) return;

            if (player.IsDead)
            {
                player.movementLocked = false;
                wasRolling = false;
                ApplyDead();
                wasDead = true;
                return;
            }

            // 复活（R 重开）：Death 层故意没有「播完回 Empty」的自动过渡（要保住倒地末帧），
            // 所以必须在这里手动把它踢回 Empty，否则整层 Override 会一直压着 Base，
            // 表现就是重开后人物永远趴在地上（踩过）。
            if (wasDead)
            {
                wasDead = false;
                if (animator != null)
                {
                    animator.SetBool("Dead", false);
                    int deathLayer = animator.GetLayerIndex("Death");
                    if (deathLayer >= 0) animator.Play("Empty", deathLayer, 0f);
                }
            }

            runtime.RootPos = player.transform.position;
            runtime.Facing = player.transform.eulerAngles.y;

            MotionInput input = BuildInput();
            MotionSystem.Step(runtime, input, Time.deltaTime, config);

            if (runtime.State == MotionState.Roll && body != null)
            {
                player.movementLocked = true;
                Vector3 delta = runtime.RootPos - player.transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 1e-8f) body.Move(delta);
            }
            else
            {
                player.movementLocked = false;
            }

            runtime.RootPos = player.transform.position;
            runtime.Facing = player.transform.eulerAngles.y;

            bool rolling = runtime.State == MotionState.Roll || player.IsVaulting;
            if (rolling && !wasRolling)
            {
                rollStartRootY = visualRoot != null ? visualRoot.localPosition.y : visualRootBasePos.y;
                ForceRollBasePose();
            }
            wasRolling = rolling;

            ApplyParams();
            HandleThrowInput();
        }

        MotionInput BuildInput()
        {
            float x = 0f, z = 0f;
            if (Input.GetKey(KeyCode.D)) x += 1f;
            if (Input.GetKey(KeyCode.A)) x -= 1f;
            if (Input.GetKey(KeyCode.W)) z += 1f;
            if (Input.GetKey(KeyCode.S)) z -= 1f;

#if UNITY_EDITOR
            // 编辑器测试钩子：只在设置了模拟输入时接管，正常用键盘时不受影响
            if (forcedMove.sqrMagnitude > 0.0001f) { x = forcedMove.x; z = forcedMove.y; }
#endif

            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;
            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam != null)
            {
                forward = cam.transform.forward; forward.y = 0f;
                right = cam.transform.right; right.y = 0f;
                if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
                if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
                forward.Normalize(); right.Normalize();
            }

            Vector3 world = right * x + forward * z;
            float mag = world.magnitude;
            if (mag > 1f) world /= mag;

            var input = MotionInput.None;
            input.MoveX = world.x;
            input.MoveZ = world.z;
            input.Crouch = player.IsCrouching;
            input.Sprint = Input.GetKey(KeyCode.LeftShift);
#if UNITY_EDITOR
            if (forceRollFrames > 0) { forceRollFrames--; input.RollPressed = true; }
            else input.RollPressed = Input.GetKeyDown(KeyCode.Space);
#else
            input.RollPressed = Input.GetKeyDown(KeyCode.Space);
#endif

            CoverInfo cover = ObstacleProbe.Query(
                player.transform.position,
                player.transform.eulerAngles.y,
                player.obstacleMask);
            input.CoverAvailable = cover.Available;
            input.CoverSide = cover.Side;
            input.CoverDistance = cover.Distance;
            input.CoverNormal = cover.Normal;
            input.CoverHeight = cover.Height;
            return input;
        }

#if UNITY_EDITOR
        int forceRollFrames;
        Vector2 forcedMove;
        public void EditorQueueRoll() { forceRollFrames = 1; }
        /// <summary>编辑器测试用：模拟 WASD 输入，不设则用真实键盘。</summary>
        public void EditorSetMove(Vector2 v) { forcedMove = v; }
#endif

        /// <summary>把状态机结果写进 Animator 参数。</summary>
        void ApplyParams()
        {
            if (animator == null) return;

            // 翻滚/翻越时必须强制用蹲姿：站立模型绕身体中心转一圈会变成直立空翻，
            // 头和脚还会扫到地面。强制 Crouch + Speed=0，让 Animator 切到蹲姿待机再转。
            bool rolling = runtime.State == MotionState.Roll || player.IsVaulting;
            bool crouched = rolling
                            || runtime.State == MotionState.Crouch
                            || runtime.State == MotionState.Cover
                            || runtime.CrouchAmount > 0.5f;

            float speed = rolling ? 0f : runtime.Speed;
            bool moving = speed > idleSpeed && runtime.State != MotionState.Cover;

            animator.SetFloat("Speed", moving ? speed : 0f);
            animator.SetBool("Crouch", crouched);
            animator.SetBool("Sprint", !rolling && runtime.State == MotionState.Run && moving);
            animator.SetBool("Dead", false);

            // 注意：绝对不能在这里设 animator.speed = 0 来做「静止帧」。
            // animator.speed 是全局的，会把整个状态机一起冻住，参数设了也不过渡（踩过这个坑）。
            // 站立静止由控制器里的 Idle 状态负责（它的 State.speed = 0，只冻自己）。
        }

        /// <summary>
        /// 翻滚/翻越开始瞬间把姿态抢回来：Action/Hit 层是 Override，
        /// 上一帧的投掷或受击如果还在播，会把蹲姿换成站姿，翻滚时就会穿地或像悬空。
        /// </summary>
        void ForceRollBasePose()
        {
            if (animator == null)
                return;

            animator.ResetTrigger("Throw");
            animator.ResetTrigger("Hit");
            animator.Play("Crouch", 0, 0f);

            int action = animator.GetLayerIndex("Action");
            if (action >= 0) animator.Play("Empty", action, 0f);
            int hit = animator.GetLayerIndex("Hit");
            if (hit >= 0) animator.Play("Empty", hit, 0f);
            int death = animator.GetLayerIndex("Death");
            if (death >= 0 && (player == null || !player.IsDead))
                animator.Play("Empty", death, 0f);
        }

        /// <summary>
        /// 翻滚视觉。包里没有翻滚动画，只有 13 段站/蹲/受击/死亡片段，
        /// 所以这里用「蹲姿 + 绕身体中心整周旋转」程序化补一个前滚翻。
        ///
        /// 必须放 LateUpdate：Animator 采样完再转，才不会被动画盖回去。
        /// 旋转中心从髋部（0.9m）临时降到身体中心（0.62m），否则头会扫到地面；
        /// 结束后把 VoxelVisual / VoxelCharacter 的位置原样还原。
        /// </summary>
        void LateUpdate()
        {
            if (visualRoot == null) return;

            if (player != null && player.IsDead)
            {
                ResetRollPose();
                return;
            }

            if (player != null && player.IsVaulting)
            {
                ApplyRollPose(player.VaultPose01, false, 1, vaultGroundOffset);
                return;
            }

            if (runtime.State == MotionState.Roll)
            {
                ApplyRollPose(Mathf.Clamp01(runtime.RollT), runtime.RollSideways, runtime.RollDir, rollGroundOffset);
                return;
            }

            ResetRollPose();
            ApplyCrouchGrounding();
        }

        void ApplyRollPose(float t, bool sideways, int dir, float groundOffset)
        {
            if (visualRoot == null || childBasePos == null)
                return;

            rollPoseActive = true;

            // 平滑起步/收尾，避免匀速旋转看起来像电风扇。
            // 根节点高度只做 0.04 秒过渡：0.12 秒会让人在起滚时离地 0.15m。
            float angle = player.IsVaulting ? 25f * t : 25f * Mathf.Sin(Mathf.PI * t);
            float blend = Mathf.Clamp01(t / 0.04f);
            float startY = rollStartRootY > 0.001f ? rollStartRootY : visualRootBasePos.y;
            float pivot = Mathf.Lerp(startY, rollPivotHeight, blend);

            // 先把模型根节点挪到临时旋转中心，再按当前动画姿态算真实蒙皮顶点。
            // 起点必须包含蹲姿贴地补偿，否则蹲着起滚第一帧会被拉回站立高度。
            for (int i = 0; i < visualRoot.childCount; i++)
            {
                Vector3 p = childBasePos[i];
                p.y += startY - pivot;
                visualRoot.GetChild(i).localPosition = p;
            }

            float signedAngle = sideways ? -0.5f * angle * dir : angle;
            float lowest = ComputeLowestRotatedY(signedAngle, sideways);
            float desiredRootY = Mathf.Max(0.05f, -lowest + groundOffset);
            float rootY = Mathf.Lerp(startY, desiredRootY, blend);
            visualRoot.localPosition = new Vector3(visualRootBasePos.x, rootY, visualRootBasePos.z);

            visualRoot.localRotation = sideways
                ? Quaternion.Euler(0f, 0f, signedAngle)
                : Quaternion.Euler(signedAngle, 0f, 0f);
        }

        /// <summary>
        /// 求当前姿态绕 visualRoot 旋转 theta 后的真实最低点。
        ///
        /// 这套模型的 Renderer.bounds 是 bind pose 的保守包围盒：蹲姿时它仍返回站姿高度，
        /// 用它算翻滚根节点会把人顶到空中。只有 BakeMesh 出来的顶点才是当前蒙皮姿态。
        /// BakeMesh 顶点在 mesh local space，且这些 SkinnedMeshRenderer 节点带 100 倍导入缩放；
        /// 所以先除以 localScale，再转到 visualRoot 局部空间，最后应用目标旋转。
        /// 只在翻滚/翻越的短动作里调用，普通移动不付这个开销。
        /// </summary>
        float ComputeLowestRotatedY(float angleDeg, bool aroundZ)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            Matrix4x4 worldToRoot = visualRoot.worldToLocalMatrix;
            float lowest = float.PositiveInfinity;
            if (rollProbeMesh == null)
                rollProbeMesh = new Mesh();

            foreach (Renderer r in visualRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled)
                    continue;

                Vector3 scale = r.transform.localScale;
                Matrix4x4 scaleFix = Matrix4x4.Scale(new Vector3(
                    1f / scale.x, 1f / scale.y, 1f / scale.z));

                SkinnedMeshRenderer skin = r as SkinnedMeshRenderer;
                if (skin != null)
                {
                    skin.BakeMesh(rollProbeMesh);
                    Matrix4x4 toRoot = worldToRoot * r.transform.localToWorldMatrix * scaleFix;
                    Vector3[] vertices = rollProbeMesh.vertices;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 local = toRoot.MultiplyPoint3x4(vertices[i]);
                        float rotatedY = aroundZ
                            ? local.x * s + local.y * c
                            : local.y * c - local.z * s;
                        if (rotatedY < lowest)
                            lowest = rotatedY;
                    }
                    continue;
                }

                MeshFilter filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;

                Matrix4x4 meshToRoot = worldToRoot * r.transform.localToWorldMatrix * scaleFix;
                Bounds b = filter.sharedMesh.bounds;
                Vector3 min = b.min;
                Vector3 max = b.max;
                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 vertex = new Vector3(
                        ix == 0 ? min.x : max.x,
                        iy == 0 ? min.y : max.y,
                        iz == 0 ? min.z : max.z);
                    Vector3 local = meshToRoot.MultiplyPoint3x4(vertex);
                    float rotatedY = aroundZ
                        ? local.x * s + local.y * c
                        : local.y * c - local.z * s;
                    if (rotatedY < lowest)
                        lowest = rotatedY;
                }
            }

            return float.IsPositiveInfinity(lowest) ? -rollPivotHeight : lowest;
        }

        void ResetRollPose()
        {
            // 每帧都把根节点放回基准高度：蹲姿贴地补偿会临时改 localPosition，
            // 如果这里提前 return，站立或复活后会残留上一次的下移。
            if (rollPoseActive && childBasePos != null)
            {
                for (int i = 0; i < visualRoot.childCount; i++)
                    visualRoot.GetChild(i).localPosition = childBasePos[i];
            }

            rollPoseActive = false;
            visualRoot.localPosition = visualRootBasePos;
            visualRoot.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// 蹲伏/蹲走动画的真实蒙皮顶点实测离地 0.09~0.20m，而 Renderer.bounds 仍按站姿
        /// 保守包围盒返回 -0.02m。这里只在非翻滚/非翻越/非死亡的普通蹲姿阶段下移视觉根节点。
        /// 用 CrouchAmount 过渡，避免站↔蹲切换时整个人瞬间跳一下。
        /// </summary>
        void ApplyCrouchGrounding()
        {
            float crouch = Mathf.Clamp01(runtime.CrouchAmount);
            if (crouch <= 0.0001f)
                return;

            visualRoot.localPosition = new Vector3(
                visualRootBasePos.x,
                visualRootBasePos.y + crouchGroundDrop * crouch,
                visualRootBasePos.z);
        }

        void HandleThrowInput()
        {
            if (player == null || player.IsDead || player.IsVaulting)
                return;
            if (runtime.State == MotionState.Roll)
                return;
            if (Input.GetKeyDown(throwKey))
                ThrowNow();
        }

        /// <summary>
        /// 扔一块杂物。落地只发 ThrowLanding 噪声（不跟踪玩家），
        /// 听觉敌人会去落点搜，而不是继续追人。动画用包里现成的 Throw/CrouchThrow。
        /// </summary>
        public bool ThrowNow()
        {
            if (player == null || player.IsDead || player.IsVaulting)
                return false;
            if (runtime.State == MotionState.Roll || Time.time < nextThrowTime)
                return false;

            nextThrowTime = Time.time + throwCooldown;
            if (animator != null)
                animator.SetTrigger("Throw");

            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            forward.Normalize();

            float startHeight = player.IsCrouching ? 0.8f : 1.25f;
            Vector3 start = player.transform.position + Vector3.up * startHeight + forward * 0.35f;
            Vector3 target = player.transform.position + forward * throwRange;
            target.y = player.transform.position.y + 0.08f;

            RaycastHit hit;
            if (Physics.Raycast(start, forward, out hit, throwRange, player.obstacleMask, QueryTriggerInteraction.Ignore))
                target = hit.point - forward * 0.12f;

            RaycastHit ground;
            if (Physics.Raycast(target + Vector3.up * 3f, Vector3.down, out ground, 6f, ~0, QueryTriggerInteraction.Ignore))
                target.y = ground.point.y + 0.08f;

            StartCoroutine(ThrowRoutine(start, target));
            return true;
        }

        System.Collections.IEnumerator ThrowRoutine(Vector3 start, Vector3 target)
        {
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "ThrownObject";
            Destroy(ball.GetComponent<Collider>());
            ball.transform.localScale = Vector3.one * 0.14f;
            Renderer renderer = ball.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = ThrowMaterial();

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(0.1f, throwFlight);
                float u = Mathf.Clamp01(t);
                Vector3 p = Vector3.Lerp(start, target, u);
                p.y += Mathf.Sin(u * Mathf.PI) * throwArc;
                ball.transform.position = p;
                yield return null;
            }

            ball.transform.position = target;
            StealthNoise.Emit(target, StealthNoiseKind.ThrowLanding, false, this);
            Destroy(ball);
        }

        static Material throwMaterial;

        static Material ThrowMaterial()
        {
            if (throwMaterial != null)
                return throwMaterial;
            throwMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.95f, 0.72f, 0.18f)
            };
            return throwMaterial;
        }

        /// <summary>死亡：交给 Death 层，按站/蹲 × 静止/移动选四段死亡片段之一，保持倒地末帧。</summary>
        void ApplyDead()
        {
            if (animator == null) return;
            animator.speed = 1f;
            animator.SetFloat("Speed", 0f);
            bool crouch = player != null && player.IsCrouching;
            bool moving = runtime.Speed > 0.2f;
            int kind = crouch ? (moving ? 3 : 2) : (moving ? 1 : 0);
            if (supportsDeathKind)
                animator.SetInteger("DeathKind", kind);
            animator.SetBool("Crouch", crouch);
            animator.SetBool("Dead", true);
        }

        /// <summary>受击时由外部触发（挂在 StealthSignals.PlayerHit 上时用）。</summary>
        public void TriggerHit()
        {
            if (animator != null) animator.SetTrigger("Hit");
        }
    }
}
