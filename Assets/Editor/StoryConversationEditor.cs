using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    [CustomEditor(typeof(StoryConversation))]
    public class StoryConversationEditor : UnityEditor.Editor
    {
        static readonly string[] KindLabels = { "普通对白", "显示文档／物品", "正常结束" };

        SerializedProperty conversationId;
        SerializedProperty startNodeId;
        SerializedProperty nodes;
        ReorderableList list;

        void OnEnable()
        {
            conversationId = serializedObject.FindProperty("conversationId");
            startNodeId = serializedObject.FindProperty("startNodeId");
            nodes = serializedObject.FindProperty("nodes");
            list = new ReorderableList(serializedObject, nodes, true, true, true, true);
            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "节点");
            list.elementHeightCallback = index => ElementHeight();
            list.drawElementCallback = DrawElement;
            list.onAddCallback = AddNode;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("在 Project 里用 Create / Stealth / Story Conversation 新建对白。场景里的 NPC 引用这份资源即可，不必改脚本。", MessageType.Info);
            EditorGUILayout.PropertyField(conversationId, new GUIContent("对话编号"));
            EditorGUILayout.PropertyField(startNodeId, new GUIContent("起始节点"));
            DrawStartPopup();
            list.DoLayoutList();
            serializedObject.ApplyModifiedProperties();
            DrawIssues(CollectIssues(serializedObject));
        }

        public static List<string> CollectIssues(SerializedObject conversation)
        {
            var issues = new List<string>();
            SerializedProperty nodes = conversation.FindProperty("nodes");
            SerializedProperty start = conversation.FindProperty("startNodeId");
            if (nodes == null)
                return issues;

            var ids = new List<string>();
            var seen = new HashSet<string>();
            var duplicates = new HashSet<string>();
            for (int i = 0; i < nodes.arraySize; i++)
            {
                string id = nodes.GetArrayElementAtIndex(i).FindPropertyRelative("nodeId").stringValue ?? "";
                ids.Add(id);
                if (string.IsNullOrEmpty(id))
                {
                    issues.Add("第 " + (i + 1) + " 个节点没有编号。");
                    continue;
                }

                if (!seen.Add(id))
                    duplicates.Add(id);
            }

            foreach (string id in duplicates)
                issues.Add("节点编号重复：" + id);

            string startId = start != null ? start.stringValue : "";
            if (string.IsNullOrEmpty(startId) || !seen.Contains(startId))
                issues.Add("起始节点没有指向现有编号。");

            var idSet = new HashSet<string>(seen);
            for (int i = 0; i < nodes.arraySize; i++)
            {
                SerializedProperty node = nodes.GetArrayElementAtIndex(i);
                string id = node.FindPropertyRelative("nodeId").stringValue;
                var kind = (StoryNodeKind)node.FindPropertyRelative("kind").enumValueIndex;
                if (kind == StoryNodeKind.ShowItem && node.FindPropertyRelative("item").objectReferenceValue == null)
                    issues.Add("节点 " + id + " 要显示文档或物品，但没有指定资源。");
                if (kind == StoryNodeKind.End)
                    continue;
                string next = node.FindPropertyRelative("nextNodeId").stringValue;
                if (string.IsNullOrEmpty(next) || !idSet.Contains(next))
                    issues.Add("节点 " + id + " 的下一节点无效。");
            }

            return issues;
        }

        static void DrawIssues(List<string> issues)
        {
            for (int i = 0; i < issues.Count; i++)
                EditorGUILayout.HelpBox(issues[i], MessageType.Warning);
        }

        void DrawStartPopup()
        {
            string[] ids = NodeIds();
            if (ids.Length == 0)
                return;
            int current = System.Array.IndexOf(ids, startNodeId.stringValue);
            EditorGUI.BeginChangeCheck();
            int picked = EditorGUILayout.Popup("选择起始节点", Mathf.Max(current, 0), ids);
            if (EditorGUI.EndChangeCheck() && picked >= 0 && picked < ids.Length)
                startNodeId.stringValue = ids[picked];
        }

        void DrawElement(Rect rect, int index, bool active, bool focused)
        {
            SerializedProperty node = nodes.GetArrayElementAtIndex(index);
            float y = rect.y + 2f;
            DrawRow(ref y, rect, node.FindPropertyRelative("nodeId"), "节点编号");
            DrawKind(ref y, rect, node.FindPropertyRelative("kind"));
            DrawRow(ref y, rect, node.FindPropertyRelative("speakerName"), "说话人");
            DrawBody(ref y, rect, node.FindPropertyRelative("body"));
            DrawRow(ref y, rect, node.FindPropertyRelative("portrait"), "立绘");
            DrawNext(ref y, rect, node.FindPropertyRelative("nextNodeId"));
            DrawRow(ref y, rect, node.FindPropertyRelative("item"), "文档或物品");
        }

        static float ElementHeight()
        {
            float line = EditorGUIUtility.singleLineHeight;
            float gap = 3f;
            float body = line * 3f;
            return 8f + body + 6f * (line + gap);
        }

        static void DrawKind(ref float y, Rect rect, SerializedProperty kind)
        {
            var row = Row(ref y, rect);
            kind.enumValueIndex = EditorGUI.Popup(row, "类型", kind.enumValueIndex, KindLabels);
        }

        void DrawNext(ref float y, Rect rect, SerializedProperty next)
        {
            var row = Row(ref y, rect);
            string[] ids = NodeIds();
            float popupWidth = Mathf.Min(160f, row.width * 0.38f);
            var text = row;
            text.width = Mathf.Max(40f, row.width - popupWidth - 4f);
            EditorGUI.PropertyField(text, next, new GUIContent("下一节点"));
            if (ids.Length == 0)
                return;
            var popup = row;
            popup.x = text.xMax + 4f;
            popup.width = row.xMax - popup.x;
            int current = System.Array.IndexOf(ids, next.stringValue);
            EditorGUI.BeginChangeCheck();
            int picked = EditorGUI.Popup(popup, Mathf.Max(current, 0), ids);
            if (EditorGUI.EndChangeCheck() && picked >= 0 && picked < ids.Length)
                next.stringValue = ids[picked];
        }

        static void DrawBody(ref float y, Rect rect, SerializedProperty body)
        {
            float height = EditorGUIUtility.singleLineHeight * 3f;
            var row = new Rect(rect.x, y, rect.width, height);
            y += height + 3f;
            EditorGUI.PropertyField(row, body, new GUIContent("正文"));
        }

        static void DrawRow(ref float y, Rect rect, SerializedProperty property, string label)
        {
            EditorGUI.PropertyField(Row(ref y, rect), property, new GUIContent(label));
        }

        static Rect Row(ref float y, Rect rect)
        {
            var row = new Rect(rect.x, y, rect.width, EditorGUIUtility.singleLineHeight);
            y += EditorGUIUtility.singleLineHeight + 3f;
            return row;
        }

        void AddNode(ReorderableList source)
        {
            int index = nodes.arraySize;
            nodes.arraySize++;
            SerializedProperty node = nodes.GetArrayElementAtIndex(index);
            node.FindPropertyRelative("nodeId").stringValue = FreshId();
            node.FindPropertyRelative("kind").enumValueIndex = (int)StoryNodeKind.Line;
            node.FindPropertyRelative("speakerName").stringValue = "";
            node.FindPropertyRelative("body").stringValue = "";
            node.FindPropertyRelative("nextNodeId").stringValue = "";
            node.FindPropertyRelative("portrait").objectReferenceValue = null;
            node.FindPropertyRelative("item").objectReferenceValue = null;
        }

        string FreshId()
        {
            var used = new HashSet<string>(NodeIds());
            for (int i = 1; i < 1000; i++)
            {
                string id = "n" + i;
                if (!used.Contains(id))
                    return id;
            }

            return "n" + nodes.arraySize;
        }

        string[] NodeIds()
        {
            var ids = new List<string>();
            for (int i = 0; i < nodes.arraySize; i++)
            {
                string id = nodes.GetArrayElementAtIndex(i).FindPropertyRelative("nodeId").stringValue;
                if (!string.IsNullOrEmpty(id))
                    ids.Add(id);
            }

            return ids.ToArray();
        }
    }

    [CustomEditor(typeof(StoryDialogueCatalog))]
    public class StoryDialogueCatalogEditor : UnityEditor.Editor
    {
        public const string CatalogPath = "Assets/Settings/Story/StoryDialogueCatalog.asset";

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox("这里集中列出 Assets/Settings/Story/ 里的对白。每一段仍是单独的 StoryConversation，NPC 直接引用那段资源。", MessageType.Info);
            if (GUILayout.Button("收集本目录里的新对话"))
            {
                CollectMissing((StoryDialogueCatalog)target);
                serializedObject.Update();
            }

            EditorGUILayout.PropertyField(serializedObject.FindProperty("entries"), new GUIContent("对话目录"), true);
            serializedObject.ApplyModifiedProperties();
        }

        [MenuItem("Tools/Stealth Prototype/Refresh Dialogue Catalog")]
        public static void RefreshMenu()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                AssetDatabase.CreateFolder("Assets", "Settings");
            if (!AssetDatabase.IsValidFolder("Assets/Settings/Story"))
                AssetDatabase.CreateFolder("Assets/Settings", "Story");
            StoryDialogueCatalog catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<StoryDialogueCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            int added = CollectMissing(catalog);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(catalog);
            Debug.Log(added > 0 ? "对话目录新增 " + added + " 段。" : "对话目录已是最新，没有改动已有条目。");
        }

        public static int CollectMissing(StoryDialogueCatalog catalog, params StoryConversation[] extra)
        {
            if (catalog == null)
                return 0;
            var so = new SerializedObject(catalog);
            SerializedProperty entries = so.FindProperty("entries");
            int added = 0;
            if (extra != null)
            {
                for (int i = 0; i < extra.Length; i++)
                    added += AddIfMissing(entries, extra[i]);
            }

            string[] guids = AssetDatabase.FindAssets("t:StoryConversation", new[] { "Assets/Settings/Story" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var conversation = AssetDatabase.LoadAssetAtPath<StoryConversation>(path);
                added += AddIfMissing(entries, conversation);
            }

            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
            }

            return added;
        }

        static int AddIfMissing(SerializedProperty entries, StoryConversation conversation)
        {
            if (conversation == null || Contains(entries, conversation))
                return 0;
            int index = entries.arraySize;
            entries.arraySize++;
            SerializedProperty entry = entries.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("label").stringValue = string.IsNullOrEmpty(conversation.conversationId)
                ? conversation.name
                : conversation.conversationId;
            entry.FindPropertyRelative("conversation").objectReferenceValue = conversation;
            entry.FindPropertyRelative("note").stringValue = "";
            return 1;
        }

        static bool Contains(SerializedProperty entries, StoryConversation conversation)
        {
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("conversation").objectReferenceValue == conversation)
                    return true;
            }

            return false;
        }
    }

    [CustomEditor(typeof(StoryNpc))]
    public class StoryNpcEditor : UnityEditor.Editor
    {
        UnityEditor.Editor conversationEditor;
        StoryConversation editing;

        void OnDisable()
        {
            if (conversationEditor != null)
                DestroyImmediate(conversationEditor);
            conversationEditor = null;
            editing = null;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty conversation = serializedObject.FindProperty("conversation");
            EditorGUILayout.PropertyField(conversation, new GUIContent("对话资源"));
            DrawCatalogPopup(conversation);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("worldLabel"), new GUIContent("头顶名字"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("labelColor"), new GUIContent("名字颜色"));
            serializedObject.ApplyModifiedProperties();

            if (targets.Length != 1)
                return;
            var current = conversation.objectReferenceValue as StoryConversation;
            if (current == null)
            {
                EditorGUILayout.HelpBox("这个 NPC 还没有对白。把一份 StoryConversation 拖到「对话资源」，或用 Create / Stealth / Story Conversation 新建后再指定。", MessageType.Warning);
                return;
            }

            DrawSharedWarning(current);
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("对白", EditorStyles.boldLabel);
            if (conversationEditor == null || editing != current)
            {
                if (conversationEditor != null)
                    DestroyImmediate(conversationEditor);
                conversationEditor = CreateEditor(current);
                editing = current;
            }

            conversationEditor.OnInspectorGUI();
        }

        void DrawSharedWarning(StoryConversation conversation)
        {
            var names = new List<string>();
            StoryNpc[] npcs = Resources.FindObjectsOfTypeAll<StoryNpc>();
            for (int i = 0; i < npcs.Length; i++)
            {
                StoryNpc npc = npcs[i];
                if (npc == null || npc == target || npc.conversation != conversation)
                    continue;
                if (!npc.gameObject.scene.IsValid())
                    continue;
                names.Add(npc.gameObject.name);
            }

            if (names.Count == 0)
                return;
            EditorGUILayout.HelpBox(string.Join("、", names.ToArray()) + " 与当前 NPC 共用「" + conversation.name + "」。这里的修改会同时改掉它们的对白。", MessageType.Warning);
        }

        static void DrawCatalogPopup(SerializedProperty conversation)
        {
            StoryDialogueCatalog catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(StoryDialogueCatalogEditor.CatalogPath);
            if (catalog == null || catalog.entries == null || catalog.entries.Count == 0)
            {
                EditorGUILayout.HelpBox("对话目录还没有条目。可执行 Tools/Stealth Prototype/Refresh Dialogue Catalog。", MessageType.Info);
                return;
            }

            var labels = new List<string>();
            var conversations = new List<StoryConversation>();
            for (int i = 0; i < catalog.entries.Count; i++)
            {
                StoryDialogueEntry entry = catalog.entries[i];
                if (entry == null || entry.conversation == null)
                    continue;
                string label = string.IsNullOrEmpty(entry.label) ? entry.conversation.name : entry.label;
                labels.Add(label);
                conversations.Add(entry.conversation);
            }

            if (labels.Count == 0)
                return;
            int current = conversations.IndexOf(conversation.objectReferenceValue as StoryConversation);
            EditorGUI.BeginChangeCheck();
            int picked = EditorGUILayout.Popup("从对话目录指定", Mathf.Max(current, 0), labels.ToArray());
            if (EditorGUI.EndChangeCheck() && picked >= 0 && picked < conversations.Count)
                conversation.objectReferenceValue = conversations[picked];
        }
    }
}
