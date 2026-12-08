using UnityEngine;

namespace StealthPrototype.Items
{
    /// <summary>
    /// 单个道具的静态配置。与团队 EnemyProfile 同构，可在 Inspector 创建资产，
    /// 也可由 ItemCatalog.CreateRuntimeDefaults() 自动生成兜底配置。
    /// </summary>
    [CreateAssetMenu(menuName = "Stealth/Item Definition", fileName = "ItemDefinition")]
    public class ItemDefinition : ScriptableObject
    {
        [Header("基本信息")]
        public string itemId = "bait";
        public string displayName = "投掷诱饵";
        [Tooltip("未配置图标时在槽位中显示的 2 字简标")]
        public string shortBadge = "诱饵";
        public Sprite icon;

        [Header("规则怪谈文案（拾取弹窗与说明）")]
        [TextArea(2, 5)]
        public string ruleDescription = "";
        public string useToast = "";
        public string effectToast = "";

        [Header("类型与堆叠")]
        public ItemUsageType usageType = ItemUsageType.Throwable;
        public ItemEffectType effectType = ItemEffectType.Lure;
        public int maxStack = 3;
        public float cooldown = 0.6f;
        [Tooltip("被发现进入警觉/确认时是否可用于慢动作 QTE 脱身干扰")]
        public bool supportsQte;

        [Header("作用范围 / 判定体积")]
        public float effectRadius = 4.0f;
        [Tooltip("锥形判定的半角（度），强光类使用，如 35° 表示总张角 70°")]
        public float coneHalfAngle = 35f;
        public float effectDuration = 2.5f;
        [Tooltip("伤害值（触电/暗杀）或回复量（精神舒缓贴）")]
        public float effectValue = 1f;

        [Header("投掷 / 布置参数")]
        public float throwDistance = 4.6f;
        public float throwFlightTime = 0.45f;
        public float throwArcHeight = 1.15f;
        public float placeForwardDistance = 1.35f;
        public float entityLingerAfterHit = 1.2f;

        [Header("声音联动（接入 StealthNoise）")]
        public bool emitUseNoise = true;
        public StealthNoiseKind useNoiseKind = StealthNoiseKind.ItemUse;
        public bool useNoiseTracksPlayer = true;

        public bool emitLandingNoise = true;
        public StealthNoiseKind landingNoiseKind = StealthNoiseKind.ThrowLanding;
        public bool landingNoiseTracksPlayer;

        [Header("视觉与动画")]
        public Color tintColor = new Color(0.95f, 0.72f, 0.22f, 1f);
        [Tooltip("可选自定义预制体；为空时由对象池自动生成白模占位实体")]
        public GameObject entityPrefab;
        [Tooltip("使用时向玩家 Animator 发送的 Trigger，例如 Throw")]
        public string animatorTrigger = "";
    }
}
