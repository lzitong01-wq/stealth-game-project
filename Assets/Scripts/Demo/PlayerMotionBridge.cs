using UnityEngine;
using PlayerMotion;
using StealthPrototype;
// UnityEngine 里也有个 Joint（物理铰链），和骨架的 Joint 枚举重名，这里显式指定
using Joint = PlayerMotion.Joint;

namespace StealthDemo
{
    /// <summary>
    /// 把 PlayerMotion 的动作系统（六态状态机）接到 30457 的低模骨架上。
    ///
    /// 分工：
    ///   · 移动 / 碰撞 / 蹲伏切换 / 翻越 / 受击 —— 全部用 PrototypePlayerController，未改动
    ///   · 噪声 —— 由 PrototypeSenseAdapter 按实际速度自动发，本组件不发
    ///   · 姿态 —— 本组件接管，停用原 LowPolyPoseDriver 的 Player 分支
    ///
    /// 骨架差异：我这套是 23 关节世界坐标 FK，他的是 12 关节层级 Transform。
    /// 映射时高度和角度按他的骨架比例缩放，避免腿悬空或拉长。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Player Motion Bridge")]
    // 必须早于 PrototypePlayerController：movementLocked 要在控制器 Move 之前设好，
    // 否则翻滚第一帧会「走路位移 + 翻滚位移」叠加。
    [DefaultExecutionOrder(-100)]
    public class PlayerMotionBridge : MonoBehaviour
    {
        [Header("动作参数")]
        public MotionConfig config = new MotionConfig();

        [Tooltip("为 false 时仍跑移动/翻滚逻辑，但不写白模关节（给 Voxel Animator 用）")]
        public bool driveVisualPose = true;

        [Header("骨架比例（对齐 30457 的低模白模）")]
        [Tooltip("站立时髋关节离地高度")]
        public float standHipHeight = 0.88f;
        [Tooltip("下蹲时髋关节离地高度")]
        public float crouchHipHeight = 0.46f;
        [Tooltip("我的髋角(蹲-60) → 他的髋角(蹲-78)")]
        public float hipAngleScale = 1.30f;
        [Tooltip("我的膝角(蹲100) → 他的膝角(蹲122)")]
        public float kneeAngleScale = 1.22f;
        [Tooltip("脊柱合计(蹲39) → 他的躯干(蹲26)")]
        public float torsoAngleScale = 0.67f;
        [Tooltip("颈部+头(蹲-34) → 他的头(蹲8，方向相反，取小系数)")]
        public float headAngleScale = 0.35f;
        [Tooltip("我的肘弯(Y) → 他的肘弯(X)")]
        public float elbowAngleScale = 0.45f;

        PrototypePlayerController player;
        CharacterController body;
        Camera viewCamera;

        Transform poseRoot, torso, head;
        Transform shoulderL, elbowL, shoulderR, elbowR;
        Transform hipL, kneeL, ankleL, hipR, kneeR, ankleR;

        readonly MotionRuntime runtime = MotionRuntime.Create(Vector3.zero);
        float fallStart = -1f;
        bool wasDead;

        public MotionState State => runtime.State;
        public MotionRuntime Runtime => runtime;

#if UNITY_EDITOR
        int forceRollFrames;

        /// <summary>编辑器验证用：让下一帧强制触发一次翻滚（不依赖真实按键）。</summary>
        public void EditorQueueRoll() { forceRollFrames = 1; }
#endif

        void Awake()
        {
            player = GetComponentInParent<PrototypePlayerController>();
            body = GetComponentInParent<CharacterController>();
            viewCamera = player != null ? player.viewCamera : null;

            poseRoot = FindJoint("PoseRoot");
            torso = FindJoint("TorsoPivot");
            head = FindJoint("HeadPivot");
            shoulderL = FindJoint("ShoulderL");
            elbowL = FindJoint("ElbowL");
            shoulderR = FindJoint("ShoulderR");
            elbowR = FindJoint("ElbowR");
            hipL = FindJoint("HipL");
            kneeL = FindJoint("KneeL");
            ankleL = FindJoint("AnkleL");
            hipR = FindJoint("HipR");
            kneeR = FindJoint("KneeR");
            ankleR = FindJoint("AnkleR");

            // 停用他原来的玩家姿态驱动，避免两套同时写同一批关节
            LowPolyPoseDriver[] drivers = GetComponentsInChildren<LowPolyPoseDriver>(true);
            for (int i = 0; i < drivers.Length; i++)
            {
                if (drivers[i] != null && drivers[i].role == LowPolyPoseDriver.Role.Player)
                    drivers[i].enabled = false;
            }

            // 动作速度对齐他的关卡节奏（巡逻 2.0 / 追击 3.6~3.8，玩家必须更快）
            if (player != null)
            {
                config.walkSpeed = player.standSpeed;
                config.crouchSpeed = player.crouchSpeed;
                config.runSpeed = player.sprintSpeed;
            }
            config.turnSpeed = 720f; // 转向交给 CharacterController，这里只影响姿态朝向
        }

        Transform FindJoint(string jointName)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i].name == jointName) return all[i];
            return null;
        }

        void Update()
        {
            if (player == null) return;

            // 死亡时不再推进状态机，同时把翻滚留下的位移锁清掉（否则重开后走不动）
            if (player.IsDead)
            {
                player.movementLocked = false;
                return;
            }

            // 动作层必须从玩家的真实位置起算：翻滚位移是「基于 RollT 的增量」，
            // 如果让它按自己累积的位置滚，会和 CharacterController 的实际位置越差越远。
            runtime.RootPos = player.transform.position;
            runtime.Facing = player.transform.eulerAngles.y;

            MotionInput input = BuildInput();
            MotionSystem.Step(runtime, input, Time.deltaTime, config);

            if (runtime.State == MotionState.Roll && body != null)
            {
                // 翻滚位移由动作层算（1.4m / 0.58s，起手快收尾缓），
                // 这里通过 CharacterController 施加，撞墙时自然被挡住。
                // 同时锁住控制器自己的走路位移，否则两股位移会叠加成双倍速度。
                player.movementLocked = true;
                Vector3 delta = runtime.RootPos - player.transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 1e-8f)
                    body.Move(delta);
            }
            else
            {
                player.movementLocked = false;
            }

            // 位置和朝向始终以控制器为准，姿态层不接管
            runtime.RootPos = player.transform.position;
            runtime.Facing = player.transform.eulerAngles.y;
        }

        MotionInput BuildInput()
        {
            float x = 0f, z = 0f;
            if (Input.GetKey(KeyCode.D)) x += 1f;
            if (Input.GetKey(KeyCode.A)) x -= 1f;
            if (Input.GetKey(KeyCode.W)) z += 1f;
            if (Input.GetKey(KeyCode.S)) z -= 1f;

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
            // 编辑器里允许程序化触发一次翻滚，供自动验收使用（发布构建不含这段）
            if (forceRollFrames > 0) { forceRollFrames--; input.RollPressed = true; }
            else input.RollPressed = Input.GetKeyDown(KeyCode.Space);
#else
            input.RollPressed = Input.GetKeyDown(KeyCode.Space);
#endif

            // 通用障碍物探针：墙、办公桌、矮柜台、隔断，只要在障碍层上就算掩体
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

        void LateUpdate()
        {
            if (player == null || !driveVisualPose) return;

            if (player.IsDead)
            {
                if (!wasDead) { fallStart = Time.time; wasDead = true; }
                PoseFall();
                return;
            }
            wasDead = false;

            if (player.IsVaulting)
            {
                PoseVault(player.VaultPose01);
                return;
            }

            PoseFromMotion();
        }

        void PoseFromMotion()
        {
            float crouch = runtime.CrouchAmount;

            // 根：高度用他的骨架常量；翻滚时绕髋部整体翻转（局部坐标，自动跟随朝向）
            if (poseRoot != null)
            {
                poseRoot.localPosition = new Vector3(0f, Mathf.Lerp(standHipHeight, crouchHipHeight, crouch), 0f);
                if (runtime.State == MotionState.Roll)
                {
                    float t = Mathf.Clamp01(runtime.RollT);
                    float a = 360f * PoseUtil.EaseInOut(t);
                    poseRoot.localRotation = runtime.RollSideways
                        ? Quaternion.Euler(0f, 0f, -a * runtime.RollDir)
                        : Quaternion.Euler(a, 0f, 0f);
                }
                else
                {
                    poseRoot.localRotation = Quaternion.identity;
                }
            }

            Vector3[] p = runtime.Pose;

            ApplyLeg(hipL, kneeL, ankleL,
                p[(int)Joint.HipL].x * hipAngleScale,
                p[(int)Joint.KneeL].x * kneeAngleScale);
            ApplyLeg(hipR, kneeR, ankleR,
                p[(int)Joint.HipR].x * hipAngleScale,
                p[(int)Joint.KneeR].x * kneeAngleScale);

            float spine = p[(int)Joint.Spine].x + p[(int)Joint.Chest].x;
            SetEuler(torso, new Vector3(spine * torsoAngleScale, 0f, 0f));

            float neck = p[(int)Joint.Neck].x + p[(int)Joint.Head].x;
            SetEuler(head, new Vector3(neck * headAngleScale, 0f, 0f));

            // 手臂：我的 down 是从 T-pose 起算的（站立 -74），他的骨架站立就是垂下（0），
            // 所以只取前后摆（X），外展用手臂贴身量补一点点。
            float splay = Mathf.Lerp(0f, 14f, crouch);
            SetEuler(shoulderL, new Vector3(p[(int)Joint.ShoulderL].x, 0f, splay));
            SetEuler(shoulderR, new Vector3(p[(int)Joint.ShoulderR].x, 0f, -splay));
            SetEuler(elbowL, new Vector3(p[(int)Joint.ElbowL].y * elbowAngleScale, 0f, 0f));
            SetEuler(elbowR, new Vector3(p[(int)Joint.ElbowR].y * elbowAngleScale, 0f, 0f));
        }

        void ApplyLeg(Transform hip, Transform knee, Transform ankle, float hipX, float kneeX)
        {
            if (hip != null) hip.localRotation = Quaternion.Euler(hipX, 0f, 0f);
            if (knee != null) knee.localRotation = Quaternion.Euler(kneeX, 0f, 0f);
            if (ankle != null) ankle.localRotation = Quaternion.Euler(-(hipX + kneeX), 0f, 0f);
        }

        /// <summary>翻越姿态：沿用他原来的曲线，保证和掩体判定一致。</summary>
        void PoseVault(float pose)
        {
            float crouch = 1f;
            float hip = Mathf.Lerp(0f, -78f, crouch);
            float knee = Mathf.Lerp(0f, 122f, crouch);
            float hipY = Mathf.Lerp(standHipHeight, crouchHipHeight + 0.18f * pose, crouch);

            if (poseRoot != null)
            {
                poseRoot.localPosition = new Vector3(0f, hipY, 0.12f * pose);
                poseRoot.localRotation = Quaternion.Euler(-18f * pose, 0f, 0f);
            }

            ApplyLeg(hipL, kneeL, ankleL, hip - 20f * pose, knee);
            ApplyLeg(hipR, kneeR, ankleR, hip + 10f * pose, knee * 0.8f);
            SetEuler(shoulderL, new Vector3(-70f * pose, 0f, 20f));
            SetEuler(shoulderR, new Vector3(-70f * pose, 0f, -20f));
            SetEuler(elbowL, new Vector3(-40f * pose, 0f, 0f));
            SetEuler(elbowR, new Vector3(-40f * pose, 0f, 0f));
            SetEuler(torso, new Vector3(30f * pose, 0f, 0f));
            SetEuler(head, new Vector3(-12f * pose, 0f, 0f));
        }

        /// <summary>倒地姿态：同样沿用他原来的曲线。</summary>
        void PoseFall()
        {
            const float duration = 1.15f;
            float t = Mathf.Clamp01((Time.time - fallStart) / duration);
            float eased = 1f - (1f - t) * (1f - t);

            if (poseRoot != null)
            {
                poseRoot.localPosition = new Vector3(0f, Mathf.Lerp(standHipHeight, 0.16f, eased), Mathf.Lerp(0f, -0.15f, eased));
                poseRoot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -88f, eased), 0f, 0f);
            }

            ApplyLeg(hipL, kneeL, ankleL, Mathf.Lerp(0f, -18f, eased), Mathf.Lerp(0f, 24f, eased));
            ApplyLeg(hipR, kneeR, ankleR, Mathf.Lerp(0f, 10f, eased), Mathf.Lerp(0f, 16f, eased));
            SetEuler(shoulderL, new Vector3(Mathf.Lerp(0f, -30f, eased), 0f, Mathf.Lerp(0f, 40f, eased)));
            SetEuler(shoulderR, new Vector3(Mathf.Lerp(0f, 20f, eased), 0f, Mathf.Lerp(0f, -55f, eased)));
            SetEuler(elbowL, new Vector3(Mathf.Lerp(0f, -20f, eased), 0f, 0f));
            SetEuler(elbowR, new Vector3(Mathf.Lerp(0f, -25f, eased), 0f, 0f));
            SetEuler(torso, new Vector3(Mathf.Lerp(0f, 12f, eased), 0f, 0f));
            SetEuler(head, new Vector3(Mathf.Lerp(0f, 24f, eased), 0f, 0f));
        }

        static void SetEuler(Transform joint, Vector3 euler)
        {
            if (joint != null) joint.localRotation = Quaternion.Euler(euler);
        }
    }
}
