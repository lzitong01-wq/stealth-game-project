using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    public enum StoryNodeKind
    {
        Line,
        ShowItem,
        End
    }

    [Serializable]
    public class StoryNode
    {
        public string nodeId = "node";
        public StoryNodeKind kind = StoryNodeKind.Line;
        public string speakerName = "";
        [TextArea(2, 8)] public string body = "";
        public Sprite portrait;
        public string nextNodeId = "";
        public StoryItemDefinition item;
    }

    [CreateAssetMenu(menuName = "Stealth/Story Conversation", fileName = "StoryConversation")]
    public class StoryConversation : ScriptableObject
    {
        public string conversationId = "conversation";
        public string startNodeId = "start";
        public List<StoryNode> nodes = new List<StoryNode>();

        public StoryNode Find(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId) || nodes == null)
                return null;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] != null && nodes[i].nodeId == nodeId)
                    return nodes[i];
            }

            return null;
        }
    }
}
