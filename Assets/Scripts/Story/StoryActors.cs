using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 可对话 NPC。进入现有 E 键候选，不单独抢按键。
    /// 靠近：白边高亮 + 头顶「按 E 交互」。
    /// </summary>
    public class StoryNpc : MonoBehaviour, IOfficeInteractable
    {
        public StoryConversation conversation;
        public string worldLabel = "NPC";
        public Color labelColor = new Color(0.85f, 0.88f, 0.9f, 1f);
        [Tooltip("头顶提示相对根节点的高度偏移")]
        public float promptHeight = 1.85f;

        const string InteractPrompt = "按 E 交互";

        StealthNameplate nameplate;
        PrototypePlayerController player;
        bool nearShown;

        public string Prompt => "交互";

        public bool CanUse(OfficeSession current)
        {
            return conversation != null && isActiveAndEnabled;
        }

        public void Use(OfficeSession current)
        {
            StoryDirector director = StoryDirector.Active;
            if (director == null || conversation == null)
                return;
            director.BeginConversation(conversation);
        }

        void Awake()
        {
            EnsureCollider();
            EnsureWhiteHighlight();
        }

        void Start()
        {
            nameplate = StealthNameplate.Ensure(
                transform,
                worldLabel,
                new Vector3(0f, promptHeight, 0f),
                labelColor);
            RefreshPrompt(force: true);
        }

        void LateUpdate()
        {
            RefreshPrompt(force: false);
        }

        void EnsureCollider()
        {
            if (GetComponentInChildren<Collider>() != null)
                return;

            CapsuleCollider capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.35f;
            capsule.center = new Vector3(0f, 0.9f, 0f);
        }

        void EnsureWhiteHighlight()
        {
            Items.PickupProximityHighlight highlight = GetComponent<Items.PickupProximityHighlight>();
            if (highlight == null)
                highlight = gameObject.AddComponent<Items.PickupProximityHighlight>();
            highlight.outlineColor = Color.white;
            highlight.outlineWidth = 0.025f;
            highlight.highlightRange = OfficeSession.NpcInteractRange + 0.4f;
        }

        void RefreshPrompt(bool force)
        {
            if (nameplate == null)
                return;

            bool near = CanUse(null) && IsPlayerNear();
            if (!force && near == nearShown)
            {
                if (near)
                    nameplate.SetText(InteractPrompt);
                return;
            }

            nearShown = near;
            if (near)
            {
                nameplate.SetText(InteractPrompt);
                nameplate.SetVisible(true);
            }
            else
            {
                nameplate.SetText(worldLabel);
                nameplate.SetVisible(!string.IsNullOrEmpty(worldLabel));
            }
        }

        bool IsPlayerNear()
        {
            if (player == null)
                player = FindObjectOfType<PrototypePlayerController>();
            if (player == null || player.IsDead)
                return false;
            if (StoryDirector.BlocksWorldUse)
                return false;

            float distance = OfficeSession.InteractDistance(player.transform.position, this);
            return distance <= OfficeSession.NpcInteractRange;
        }
    }

    /// <summary>
    /// 场景里的剧情拾取。打开一次后消失，R 重置时回来。
    /// </summary>
    public class StoryPickup : MonoBehaviour, IOfficeInteractable
    {
        public StoryItemDefinition item;
        bool consumed;

        public string Prompt => consumed ? "" : "拾取";

        void Awake()
        {
            if (GetComponent<Items.PickupProximityHighlight>() == null)
                gameObject.AddComponent<Items.PickupProximityHighlight>();
        }

        public bool CanUse(OfficeSession current)
        {
            return item != null && isActiveAndEnabled && !consumed;
        }

        public void Use(OfficeSession current)
        {
            if (consumed || item == null)
                return;
            StoryDirector director = StoryDirector.Active;
            if (director == null || !director.PresentPickup(item))
                return;
            consumed = true;
            SetVisible(false);
        }

        public void ResetProp()
        {
            consumed = false;
            SetVisible(true);
        }

        void SetVisible(bool visible)
        {
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
                renderer.enabled = visible;
            Collider collider = GetComponent<Collider>();
            if (collider != null)
                collider.enabled = visible;
        }
    }
}
