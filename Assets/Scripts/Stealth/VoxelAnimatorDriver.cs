using PlayerMotion;
using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 把现有角色系统状态同步到 VoxelCharacter Animator。
    /// 玩法仍由 PrototypePlayerController / PlayerMotionBridge 负责，本组件只写动画参数。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Voxel Animator Driver")]
    [DefaultExecutionOrder(100)]
    public class VoxelAnimatorDriver : MonoBehaviour
    {
        public const string Speed = "Speed";
        public const string Crouch = "Crouch";
        public const string Sprint = "Sprint";
        public const string ThrowTrig = "Throw";
        public const string HitTrig = "Hit";
        public const string RollTrig = "Roll";
        public const string Dead = "Dead";

        [Tooltip("留空则在自身/子物体上找 Animator")]
        public Animator animator;
        [Tooltip("留空则在父级找 PrototypePlayerController")]
        public PrototypePlayerController player;
        [Tooltip("Voxel 外观根；留空则用 Animator 所在物体")]
        public Transform visualRoot;
        [Tooltip("水平速度低于此值视为静止")]
        public float moveThreshold = 0.1f;
        [Tooltip("关闭白模关节写入，但保留 Bridge 的翻滚位移逻辑")]
        public bool disableMotionBridgePose = true;
        [Tooltip("启用后隐藏 LowPoly Visual，只显示 Voxel")]
        public bool hideLowPolyVisual = true;
        [Header("贴地")]
        public bool snapFeetToGround = true;
        public float groundBias = 0.02f;
        public float snapSharpness = 30.0f;

        CharacterController body;
        bool wasDead;
        bool wasRolling;
        float lastHealth = -1f;
        StealthDemo.PlayerMotionBridge bridge;
        float currentYOffset;

        void Awake()
        {
            if (player == null)
                player = GetComponentInParent<PrototypePlayerController>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);
            if (visualRoot == null && animator != null)
                visualRoot = animator.transform;
            if (player != null)
                body = player.GetComponent<CharacterController>();

            bridge = GetComponentInParent<StealthDemo.PlayerMotionBridge>();
            if (bridge == null && player != null)
                bridge = player.GetComponent<StealthDemo.PlayerMotionBridge>();

            // 只关姿态写入，翻滚位移仍要跑
            if (disableMotionBridgePose && bridge != null)
            {
                bridge.enabled = true;
                bridge.driveVisualPose = false;
            }

            if (hideLowPolyVisual && player != null)
            {
                Transform visual = player.transform.Find("Visual");
                if (visual != null)
                    visual.gameObject.SetActive(false);
            }

            if (player != null)
            {
                lastHealth = player.Health;
                player.onHit.AddListener(OnPlayerHit);
            }
        }

        void OnDestroy()
        {
            if (player != null)
                player.onHit.RemoveListener(OnPlayerHit);
        }

        void Update()
        {
            if (animator == null || player == null)
                return;

            float speed = ReadPlanarSpeed();
            bool crouch = player.IsCrouching;
            bool sprint = !crouch && speed > moveThreshold && Input.GetKey(KeyCode.LeftShift);

            animator.SetFloat(Speed, speed);
            animator.SetBool(Crouch, crouch);
            animator.SetBool(Sprint, sprint);

            bool dead = player.IsDead;
            animator.SetBool(Dead, dead);
            if (dead && !wasDead)
                animator.SetTrigger(HitTrig);
            wasDead = dead;

            if (!dead && lastHealth >= 0f && player.Health < lastHealth - 0.01f)
                animator.SetTrigger(HitTrig);
            lastHealth = player.Health;

            // Space 翻滚：跟 Bridge 状态机同步
            bool rolling = bridge != null && bridge.State == MotionState.Roll;
            if (rolling && !wasRolling && !dead)
                animator.SetTrigger(RollTrig);
            wasRolling = rolling;
        }

        void LateUpdate()
        {
            if (!snapFeetToGround || player == null)
                return;
            if (visualRoot == null && animator != null)
                visualRoot = animator.transform;
            if (visualRoot == null)
                return;

            Vector3 local = visualRoot.localPosition;
            local.y = 0f;
            visualRoot.localPosition = local;

            float minY = float.PositiveInfinity;
            Renderer[] renderers = visualRoot.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || !renderers[i].enabled || !renderers[i].gameObject.activeInHierarchy)
                    continue;
                float y = renderers[i].bounds.min.y;
                if (y < minY)
                    minY = y;
            }

            if (float.IsInfinity(minY))
                return;

            float groundY = player.transform.position.y;
            float targetOffset = (groundY - minY) - groundBias;

            if (snapSharpness <= 0.01f)
                currentYOffset = targetOffset;
            else
            {
                float t = 1f - Mathf.Exp(-snapSharpness * Time.deltaTime);
                currentYOffset = Mathf.Lerp(currentYOffset, targetOffset, t);
            }

            local.y = currentYOffset;
            visualRoot.localPosition = local;
        }

        void OnPlayerHit()
        {
            if (animator == null || player == null || player.IsDead)
                return;
            animator.SetTrigger(HitTrig);
        }

        public void TriggerThrow()
        {
            if (animator != null && player != null && !player.IsDead)
                animator.SetTrigger(ThrowTrig);
        }

        float ReadPlanarSpeed()
        {
            if (body != null)
            {
                Vector3 v = body.velocity;
                v.y = 0f;
                float mag = v.magnitude;
                if (mag > 0.01f)
                    return mag;
            }

            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.S))
            {
                if (player.IsCrouching) return player.crouchSpeed;
                if (Input.GetKey(KeyCode.LeftShift)) return player.sprintSpeed;
                return player.standSpeed;
            }
            return 0f;
        }
    }
}
