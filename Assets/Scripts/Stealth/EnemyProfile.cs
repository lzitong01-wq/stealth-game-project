using UnityEngine;

namespace StealthPrototype
{
    public enum EnemySenseKind
    {
        Hearing,
        Vision
    }

    /// <summary>
    /// 同一类敌人共用的配置。血量、计时和线索记在每只敌人自己身上。
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Enemy Profile", fileName = "EnemyProfile")]
    public class EnemyProfile : ScriptableObject
    {
        public int typeId = 1;
        public string displayName = "类型1";
        public EnemySenseKind sense = EnemySenseKind.Hearing;

        [Header("感知")]
        public float hearRadius = 3.2f;
        public float viewDistance = 8f;
        public float viewAngle = 90f;
        public float immediateDistance = 2f;
        [Tooltip("隐形近距察觉半径（米）。会再乘敌人水平缩放；范围内非下蹲慢行会吸引注意力。")]
        public float proximityNoticeRadius = 7f;
        public float confirmDelay = 3f;
        public float lostToSearch = 6f;
        public float loseClueDuration = 10f;
        [Tooltip("收到共享情报后，在每个可到达搜索点停留的秒数。")]
        public float searchHold = 2f;

        [Header("移动与情报")]
        public float patrolSpeed = 2.1f;
        public float chaseSpeed = 3.6f;
        public float intelRadius = 8f;
        public bool canSendIntel;
        public bool canReceiveIntel;
        public float joinChaseDistance = 4.5f;
        public bool investigateBait = true;
        public float baitNoticeRadius = 8f;

        [Header("攻击")]
        public float attackRange = 1.8f;
        public float attackWindup = 0.6f;
        public float attackRecovery = 1.25f;
        public float attackDamage = 1f;

        [Header("生存与特殊")]
        public float maxHealth = 3f;
        public bool immuneToFlash;
        public float flashStunDuration = 2.5f;
        public float qteDebuffDuration = 2.5f;
        [Tooltip("类型 2 可以暗杀。类型 1 听觉哨卫不能暗杀。")]
        public bool canBeAssassinated;
        public float backstabRange = 1.55f;
        public float backstabRearAngle = 120f;
        public float backstabDamage = 100f;
        public Color bodyColor = new Color(0.45f, 0.18f, 0.55f);

        [Header("视野范围默认显示")]
        [Tooltip("视野/听觉范围默认颜色（当 EnemyAgent 勾选「使用 Profile 配色」时生效）")]
        public Color visionRangeColor = new Color(1f, 0.82f, 0.15f, 1f);
        [Range(0f, 1f)]
        [Tooltip("视野/听觉范围默认透明度")]
        public float visionRangeAlpha = 0.32f;
    }
}
