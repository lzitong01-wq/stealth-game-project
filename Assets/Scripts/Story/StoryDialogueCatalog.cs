using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    [Serializable]
    public class StoryDialogueEntry
    {
        public string label = "";
        public StoryConversation conversation;
        [TextArea(1, 3)] public string note = "";
    }

    [CreateAssetMenu(menuName = "Stealth/Story Dialogue Catalog", fileName = "StoryDialogueCatalog")]
    public class StoryDialogueCatalog : ScriptableObject
    {
        public List<StoryDialogueEntry> entries = new List<StoryDialogueEntry>();
    }
}
