using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 把临时玩家的动作翻译成正式声音事件。正式角色由队友在对应动作帧调用 StealthNoise.Emit。
    /// 稳定下蹲后的移动不发声。疾跑和翻越目前没有正式动画，这里只提供测试入口。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Stealth/Prototype Sense Adapter")]
    public class PrototypeSenseAdapter : MonoBehaviour
    {
        public PrototypePlayerController player;
        public float footstepInterval = 0.42f;
        public float sprintInterval = 0.28f;

        CharacterController body;
        float stepCooldown;

        void Awake()
        {
            if (player == null)
                player = GetComponent<PrototypePlayerController>();
            body = GetComponent<CharacterController>();
        }

        void LateUpdate()
        {
            if (player == null || player.IsDead)
                return;

            if (player.IsVaulting || player.IsCrouching || body == null)
                return;

            Vector3 velocity = body.velocity;
            velocity.y = 0f;
            if (velocity.sqrMagnitude < 0.35f)
                return;

            bool sprint = Input.GetKey(KeyCode.LeftShift);
            stepCooldown -= Time.deltaTime;
            if (stepCooldown > 0f)
                return;

            EmitLocomotionNoise(sprint);
            stepCooldown = sprint ? sprintInterval : footstepInterval;
        }

        public void EmitLocomotionNoise(bool sprint)
        {
            if (player == null || player.IsDead || player.IsVaulting || player.IsCrouching)
                return;
            StealthNoise.Emit(
                transform.position,
                sprint ? StealthNoiseKind.Sprint : StealthNoiseKind.Footstep,
                true,
                this);
        }
    }
}
