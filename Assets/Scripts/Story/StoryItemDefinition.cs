using UnityEngine;

namespace StealthPrototype
{
    public enum StoryItemLayout
    {
        Badge,
        Note,
        Document
    }

    [CreateAssetMenu(menuName = "Stealth/Story Item", fileName = "StoryItem")]
    public class StoryItemDefinition : ScriptableObject
    {
        public string itemId = "item";
        public string title = "物品";
        [TextArea(3, 16)] public string body = "";
        public string meta = "";
        public Sprite image;
        public StoryItemLayout layout = StoryItemLayout.Badge;
    }
}
