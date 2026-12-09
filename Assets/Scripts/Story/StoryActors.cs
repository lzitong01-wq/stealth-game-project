using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 可对话 NPC。进入现有 E 键候选，不单独抢按键。
    /// </summary>
    public class StoryNpc : MonoBehaviour, IOfficeInteractable
    {
        public StoryConversation conversation;
        public string worldLabel = "NPC";
        public Color labelColor = new Color(0.85f, 0.88f, 0.9f, 1f);

        public string Prompt => "E 对话";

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

        void Start()
        {
            StealthNameplate.Ensure(transform, worldLabel, new Vector3(0f, 1.85f, 0f), labelColor);
        }
    }

    /// <summary>
    /// 场景里的剧情拾取。打开一次后消失，R 重置时回来。
    /// </summary>
    public class StoryPickup : MonoBehaviour, IOfficeInteractable
    {
        public StoryItemDefinition item;
        bool consumed;

        public string Prompt => consumed ? "" : "E 拾取";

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
