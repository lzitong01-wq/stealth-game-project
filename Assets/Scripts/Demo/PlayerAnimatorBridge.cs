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

        [Header("蹲伏姿态补偿")]
        [Tooltip("Crouch 动画的躯干实测后仰 30°，叠加这个角度把它拉成前倾。0 = 用动画原样")]
        public float crouchLeanAngle = 50f;
        [Tooltip("头抬起比例：躯干前倾后把脖子反向抬回来，避免只看到头顶")]
        public float crouchHeadRaise = 0.45f;

        Transform bodyBone;
        Transform headBone;

        PrototypePlayerController player;
        CharacterController body;
        Camera viewCamera;

        readonly MotionRuntime runtime = MotionRuntime.Create(Vector3.zero);
        bool wasDead;

        public MotionState State => runtime.State;
        public MotionRuntime Runtime => runtime;

        void Awake()
        {
            player = GetComponentInParent<PrototypePlayerController>();
            body = GetComponentInParent<CharacterController>();
            viewCamera = player != null ? player.viewCamera : null;

            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (visualRoot == null && animator != null) visualRoot = animator.transform;

            // 上一版可能把 speed 冻成 0 了，这里兜底恢复
            if (animator != null) animator.speed = 1f;

            // 蹲伏补偿需要的骨骼在 LateUpdate 里延迟查找：
            // Awake 阶段 Animator 还没采样，骨骼全在 bind pose（y≈0.02），按高度区分不出来。

            if (player != null)
            {
                config.walkSpeed = player.standSpeed;
                config.crouchSpeed = player.crouchSpeed;
                config.runSpeed = player.sprintSpeed;
            }
            config.turnSpeed = 720f;

            // 旋转中心抬到髋部：模型整体下移同样的量，脚仍踩在地面。
            // 只做一次（避免重复 Awake 累积偏移），之后翻滚只改 rotation。
            if (visualRoot != null && Mathf.Abs(visualRoot.localPosition.y) < 0.001f)
            {
                visualRoot.localPosition = new Vector3(0f, hipHeight, 0f);
                for (int i = 0; i < visualRoot.childCount; i++)
                    visualRoot.GetChild(i).localPosition -= new Vector3(0f, hipHeight, 0f);
            }
        }

        void Update()
        {
            if (player == null) return;

            if (player.IsDead)
            {
                player.movementLocked = false;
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

            ApplyParams();
            ApplyRollVisual();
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

        /// <summary>
        /// 蹲伏姿态补偿。Crouch 动画的躯干实测是 -30°（后仰），像坐在椅子上往后靠，
        /// 不符合真实蹲伏（上身前倾、膝盖前屈、头抬起看前方）。
        /// 这里在 Animator 采样之后，绕角色自身的右轴给躯干补一个前倾，
        /// 再把头反向抬回来，避免前倾后只看到头顶。
        ///
        /// 必须放 LateUpdate：Animator 在 Update 阶段采样，之后再覆盖才不会被盖回去。
        /// </summary>
        void LateUpdate()
        {
            if (player == null) return;

            // 第一帧动画采样之后才能按高度认出真骨骼（bind pose 下全挤在 y≈0.02）
            if (bodyBone == null)
            {
                FindStanceBones();
                if (bodyBone == null) return;
            }

            float crouch = runtime.State == MotionState.Crouch ? runtime.CrouchAmount : 0f;
            if (crouch < 0.01f) return;

            float lean = crouchLeanAngle * crouch;
            Vector3 axis = player.transform.right;
            bodyBone.rotation = Quaternion.AngleAxis(lean, axis) * bodyBone.rotation;
            if (headBone != null)
                headBone.rotation = Quaternion.AngleAxis(-lean * crouchHeadRaise, axis) * headBone.rotation;
        }

        /// <summary>
        /// 找出真正的躯干和头骨骼。FBX 里同名节点有两套：
        /// 一套是 MC_Rig 外面的占位（始终 y≈0.02），一套是 MC_Rig/Root 下面的真骨骼。
        /// 用高度区分最稳，不依赖层级路径。
        /// </summary>
        void FindStanceBones()
        {
            if (animator == null) return;
            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Body" && t.position.y > 0.3f) bodyBone = t;
                else if (t.name == "Head" && t.position.y > 0.3f) headBone = t;
            }
        }

        /// <summary>把状态机结果写进 Animator 参数。</summary>
        void ApplyParams()
        {
            if (animator == null) return;

            bool crouched = runtime.State == MotionState.Crouch
                            || runtime.State == MotionState.Cover
                            || (runtime.State == MotionState.Roll && runtime.CrouchAmount > 0.5f)
                            || runtime.CrouchAmount > 0.5f;

            float speed = runtime.Speed;
            bool moving = speed > idleSpeed && runtime.State != MotionState.Cover;

            animator.SetFloat("Speed", moving ? speed : 0f);
            animator.SetBool("Crouch", crouched);
            animator.SetBool("Sprint", runtime.State == MotionState.Run && moving);
            animator.SetBool("Dead", false);

            // 注意：绝对不能在这里设 animator.speed = 0 来做「静止帧」。
            // animator.speed 是全局的，会把整个状态机一起冻住，参数设了也不过渡（踩过这个坑）。
            // 站立静止由控制器里的 Idle 状态负责（它的 State.speed = 0，只冻自己）。
        }

        /// <summary>
        /// 翻滚的视觉表现。
        ///
        /// 不做 360° 空翻：Voxel 的 Crouch 是蹲姿不是团身，整个人绕髋转一圈看着像
        /// 直立翻跟头，非常出戏。这里改成「低姿滑铲」——前倾到 25° 再回正，
        /// 位移仍然由动作层给（1.4m / 0.58s），观感是贴着地面窜出去。
        /// </summary>
        void ApplyRollVisual()
        {
            if (visualRoot == null) return;

            if (runtime.State == MotionState.Roll)
            {
                float t = Mathf.Clamp01(runtime.RollT);
                float lean = 25f * Mathf.Sin(t * Mathf.PI);     // 0 → 25° → 0
                if (runtime.RollSideways)
                    visualRoot.localRotation = Quaternion.Euler(0f, 0f, -lean * runtime.RollDir * 0.5f);
                else
                    visualRoot.localRotation = Quaternion.Euler(lean, 0f, 0f);
            }
            else
            {
                visualRoot.localRotation = Quaternion.identity;
            }
        }

        /// <summary>死亡：交给 Death 层，保持倒地末帧。</summary>
        void ApplyDead()
        {
            if (animator == null) return;
            animator.speed = 1f;
            animator.SetFloat("Speed", 0f);
            animator.SetBool("Crouch", player != null && player.IsCrouching);
            animator.SetBool("Dead", true);
        }

        /// <summary>受击时由外部触发（挂在 StealthSignals.PlayerHit 上时用）。</summary>
        public void TriggerHit()
        {
            if (animator != null) animator.SetTrigger("Hit");
        }
    }
}
