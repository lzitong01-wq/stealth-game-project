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
    /// 场景里的剧情拾取。第一次成功获得才显示「已获得」，之后只重读。
    /// </summary>
    public class StoryPickup : MonoBehaviour, IOfficeInteractable
    {
        public StoryItemDefinition item;

        public string Prompt => "E 拾取";

        public bool CanUse(OfficeSession current)
        {
            return item != null && isActiveAndEnabled;
        }

        public void Use(OfficeSession current)
        {
            StoryDirector director = StoryDirector.Active;
            if (director == null || item == null)
                return;
            director.PresentPickup(item);
        }
    }
}
