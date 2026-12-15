using System.Collections;
using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 门禁读卡器交互点（关卡1第4间「档案室前室」的 D9 门）。
    /// 引导原则（修正说明 v2.0）：不弹窗、不加箭头，用红灯呼吸 + 低鸣 + 刷卡声表达状态。
    ///  - 锁着：红灯 0.25Hz 慢呼吸（视觉："这是刷卡门"）
    ///  - 无卡点按：两声低鸣（4m，不惊动 5m 外的 E6），门不动
    ///  - 持卡刷卡：一声「滴」（6m）+ 绿灯 + 门扇旋开（OfficeDoor 已有旋转开门）
    /// </summary>
    public class RegistrationPoint : MonoBehaviour, IOfficeInteractable
    {
        public string label;
        [TextArea] public string message;
        public OfficeDoor gate;
        public OfficeProp card;
        [Tooltip("可弹出阅读的纸条/便签（StoryItemDefinition）；仅非门禁交互点使用，为空时退回字幕。")]
        public StoryItemDefinition popup;

        [Header("门禁表现（修正说明 v2.0）")]
        [Tooltip("读卡器 LED 渲染体；空则自动找名字含 LED/light/indicator 的子物体。")]
        public Renderer ledRenderer;
        [Tooltip("锁定时 LED 呼吸频率（Hz）。文档要求 0.25。")]
        public float lockedPulseHz = 0.25f;
        [Tooltip("锁定红灯 / 成功绿灯。")]
        public Color lockedColor = new Color(1f, 0.12f, 0.10f);
        public Color unlockedColor = new Color(0.15f, 1f, 0.35f);
        [Tooltip("无卡拒绝双低鸣的传播半径（m）。文档要求 4。")]
        public float rejectNoiseRadius = 4f;
        [Tooltip("刷卡成功「滴」声的传播半径（m）。文档要求 6。")]
        public float swipeNoiseRadius = 6f;

        Material ledInstance;
        bool unlockedOnce;
        float flashUntil;

        public string Prompt
        {
            get
            {
                if (gate == null)
                    return label;
                if (!gate.IsLocked)
                    return "";
                return string.IsNullOrEmpty(label) ? "刷门禁卡" : label;
            }
        }

        public bool CanUse(OfficeSession session)
        {
            // 便签类（无 gate）：始终可看。门禁读卡器：仅门锁着时可刷。
            if (gate == null)
                return true;
            return gate.IsLocked;
        }

        void Awake()
        {
            ResolveGateAndCard();
            if (ledRenderer == null)
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("led") || n.Contains("light") || n.Contains("indicator") || n.Contains("lamp"))
                    {
                        ledRenderer = r;
                        break;
                    }
                }
            }
            if (ledRenderer != null)
                ledInstance = ledRenderer.material; // 实例材质做呼吸，避免改共享材质
        }

        void ResolveGateAndCard()
        {
            if (gate == null)
            {
                OfficeSession session = FindObjectOfType<OfficeSession>();
                if (session != null && session.branchDoor != null)
                    gate = session.branchDoor;
            }

            if (gate == null && IsCardReaderLabel())
            {
                OfficeDoor[] doors = FindObjectsOfType<OfficeDoor>();
                float best = float.MaxValue;
                for (int i = 0; i < doors.Length; i++)
                {
                    if (doors[i] == null || !doors[i].IsLocked)
                        continue;
                    float d = Vector3.Distance(transform.position, doors[i].transform.position);
                    if (d < best)
                    {
                        best = d;
                        gate = doors[i];
                    }
                }
            }

            if (card == null)
            {
                OfficeProp[] props = FindObjectsOfType<OfficeProp>();
                for (int i = 0; i < props.Length; i++)
                {
                    if (props[i] != null && props[i].kind == OfficeProp.Kind.Key)
                    {
                        card = props[i];
                        break;
                    }
                }
            }
        }

        bool IsCardReaderLabel()
        {
            if (string.IsNullOrEmpty(label))
                return false;
            return label.IndexOf("门禁", System.StringComparison.Ordinal) >= 0
                   || label.IndexOf("刷卡", System.StringComparison.Ordinal) >= 0;
        }

        void OnDestroy()
        {
            if (ledInstance != null)
                Destroy(ledInstance);
        }

        void Update()
        {
            if (ledInstance == null)
                return;

            bool locked = gate == null || gate.IsLocked;
            if (locked)
            {
                // 无卡点按后 0.25s 内保持全亮红（否则下一帧就被呼吸覆盖，玩家看不到「闪一下」）
                if (Time.time < flashUntil)
                {
                    ledInstance.color = lockedColor;
                    return;
                }
                float pulse = 0.56f + 0.44f * Mathf.Sin(Time.time * lockedPulseHz * Mathf.PI * 2f);
                ledInstance.color = lockedColor * Mathf.Clamp01(pulse);
            }
            else if (!unlockedOnce)
            {
                unlockedOnce = true;
                ledInstance.color = unlockedColor;
            }
        }

        /// <summary>第二声低鸣：错开 0.16s，形成清晰的「两声」。</summary>
        IEnumerator SecondRejectBeep()
        {
            float t = 0f;
            while (t < 0.16f)
            {
                t += Time.deltaTime;
                if (!isActiveAndEnabled) yield break;
                yield return null;
            }
            StealthNoise.Emit(transform.position, StealthNoiseKind.DoorSwipe, false, this, rejectNoiseRadius);
        }

        public void Use(OfficeSession session)
        {
            ResolveGateAndCard();

            // 无门的便签/纸条：优先纸页弹窗，否则字幕
            if (gate == null)
            {
                if (popup != null && StoryDirector.Active != null && StoryDirector.Active.PresentPickup(popup))
                    return;
                session?.Say(message, 4f);
                return;
            }

            bool hasCard = (session != null && session.HasKey) || (card != null && card.consumed);
            if (!hasCard)
            {
                // 无卡：两声低鸣 4m，红灯闪一下，门不动
                flashUntil = Time.time + 0.25f;
                if (ledInstance != null)
                    ledInstance.color = lockedColor;
                StealthNoise.Emit(transform.position, StealthNoiseKind.DoorSwipe, false, this, rejectNoiseRadius);
                if (isActiveAndEnabled)
                    StartCoroutine(SecondRejectBeep());
                else
                    StealthNoise.Emit(transform.position, StealthNoiseKind.DoorSwipe, false, this, rejectNoiseRadius);
                session?.Say("读卡器亮着红灯。（需要门禁卡）", 2f);
                return;
            }

            // 持卡：一声「滴」6m + 绿灯 + 门开
            gate.Unlock();
            StealthNoise.Emit(transform.position, StealthNoiseKind.DoorSwipe, false, this, swipeNoiseRadius);
            if (ledInstance != null)
                ledInstance.color = unlockedColor;
            session?.Say(string.IsNullOrEmpty(message) ? "滴。门已打开。" : message, 4f);
        }
    }
}
