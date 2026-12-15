using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 可对话 NPC。进入现有 E 键候选，不单独抢按键。
    /// 靠近：白边高亮 + 头顶「按 E 交互」按钮；远离时不显示名字。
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
                InteractPrompt,
                ResolvePromptLocalOffset(),
                labelColor);
            nameplate.SetVisible(false);
            RefreshPrompt(force: true);
        }

        void LateUpdate()
        {
            RefreshPrompt(force: false);
        }

        Vector3 ResolvePromptLocalOffset()
        {
            if (TryGetVisualBounds(out Bounds bounds))
            {
                Vector3 world = bounds.center + Vector3.up * (bounds.extents.y + 0.25f);
                return transform.InverseTransformPoint(world);
            }

            return new Vector3(0f, promptHeight, 0f);
        }

        bool TryGetVisualBounds(out Bounds bounds)
        {
            bounds = new Bounds();
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled)
                    continue;
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                    bounds.Encapsulate(renderer.bounds);
            }

            return any;
        }

        void EnsureCollider()
        {
            // 根节点常与 FBX 子物体错位：碰撞体对齐可见模型，避免交互点落在空地/地下。
            if (TryGetVisualBounds(out Bounds bounds))
            {
                CapsuleCollider capsule = GetComponent<CapsuleCollider>();
                if (capsule == null)
                    capsule = gameObject.AddComponent<CapsuleCollider>();
                capsule.isTrigger = true;
                capsule.center = transform.InverseTransformPoint(bounds.center);
                float sy = Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.y));
                float sxz = Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z)));
                capsule.height = Mathf.Max(0.8f, bounds.size.y / sy);
                capsule.radius = Mathf.Max(0.35f, Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.35f / sxz);
                return;
            }

            if (GetComponentInChildren<Collider>() != null)
                return;

            CapsuleCollider fallback = gameObject.AddComponent<CapsuleCollider>();
            fallback.height = 1.8f;
            fallback.radius = 0.35f;
            fallback.center = new Vector3(0f, 0.9f, 0f);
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
                nameplate.SetVisible(false);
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
