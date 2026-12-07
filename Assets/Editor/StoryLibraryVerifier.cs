using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    [InitializeOnLoad]
    public static class StoryLibraryVerifier
    {
        const string KeyRun = "StoryLibrary.Run";
        const string KeyStage = "StoryLibrary.Stage";
        const string KeyPhase = "StoryLibrary.Phase";
        const string KeyStarted = "StoryLibrary.Started";
        const string KeyEvents = "StoryLibrary.Events";
        const string KeyFails = "StoryLibrary.Fails";
        const string KeyPost = "StoryLibrary.Post";
        const string ScenePath = "Assets/Scenes/EnemyTest_Office.unity";
        const string ConvPath = "Assets/Settings/Story/Conv_PanelTest.asset";
        const string EditedLine = "面板第一句已手改";

        static bool listening;

        static StoryLibraryVerifier()
        {
            EditorApplication.update += OnEditorUpdate;
        }

        public static void Run()
        {
            try
            {
                SessionState.SetBool(KeyRun, false);
                SessionState.SetBool(KeyPost, false);
                SessionState.SetInt(KeyFails, 0);
                SessionState.SetInt(KeyEvents, 0);
                SessionState.SetInt(KeyPhase, 0);
                SessionState.SetFloat(KeyStarted, (float)EditorApplication.timeSinceStartup);
                File.WriteAllText(ResultPath(), "");
                BackupScene();
                StorySceneBinder.RepairStoryAssets();
                CheckValidation();
                CreatePanelConversation();
                PlaceTestNpc();
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveOpenScenes();
                SessionState.SetBool(KeyRun, true);
                SessionState.SetString(KeyStage, "play");
                EditorApplication.isPlaying = true;
            }
            catch (System.Exception error)
            {
                Note("FAIL  准备阶段 " + error);
                RestoreScene();
                Note("RESULT FAIL");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }

        static void OnEditorUpdate()
        {
            if (!SessionState.GetBool(KeyRun, false))
                return;
            string stage = SessionState.GetString(KeyStage, "");
            if (stage == "play")
            {
                if (!EditorApplication.isPlaying)
                {
                    if (EditorApplication.timeSinceStartup - SessionState.GetFloat(KeyStarted, 0f) > 90d)
                    {
                        Note("FAIL  没有进入 Play");
                        FinishPost();
                    }

                    return;
                }

                try
                {
                    PlayStep();
                }
                catch (System.Exception error)
                {
                    Note("FAIL  " + error);
                    SessionState.SetString(KeyStage, "post");
                    EditorApplication.isPlaying = false;
                }

                return;
            }

            if (stage == "post" && !EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (SessionState.GetBool(KeyPost, false))
                    return;
                SessionState.SetBool(KeyPost, true);
                FinishPost();
            }
        }

        static void PlayStep()
        {
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(KeyStarted, 0f) > 90d)
            {
                Note("FAIL  Play 超时");
                SessionState.SetString(KeyStage, "post");
                EditorApplication.isPlaying = false;
                return;
            }

            OfficeSession session = Object.FindObjectOfType<OfficeSession>();
            StoryDirector director = StoryDirector.Active;
            PrototypePlayerController player = session != null ? session.player : null;
            GameObject npc = GameObject.Find("NPC_PanelTest");
            if (session == null || director == null || player == null || npc == null)
                return;

            if (!listening)
            {
                StoryDirector.DialogueCompleted += OnCompleted;
                listening = true;
            }

            int phase = SessionState.GetInt(KeyPhase, 0);
            switch (phase)
            {
                case 0:
                    Vector3 stand = npc.transform.position;
                    stand.y = 0.02f;
                    player.Teleport(stand, false);
                    SessionState.SetInt(KeyPhase, 1);
                    break;
                case 1:
                    session.PressInteract();
                    Expect(director.LineVisible && director.Body == "面板第一句" && director.Speaker == "测试员",
                        "按 E 播放第一句，实际「" + director.Speaker + " / " + director.Body + "」提示「" + session.Subtitle + "」");
                    SessionState.SetInt(KeyPhase, 2);
                    break;
                case 2:
                    director.PressContinue();
                    Expect(director.ItemVisible && !director.LineVisible && director.ItemTitle == "员工守则",
                        "第二步打开文档，标题「" + director.ItemTitle + "」");
                    SessionState.SetInt(KeyPhase, 3);
                    break;
                case 3:
                    director.PressCloseItem();
                    Expect(director.LineVisible && !director.ItemVisible && director.Body == "面板第二句",
                        "关闭文档后接到第二句，实际「" + director.Body + "」");
                    Expect(!director.IsCompleted("panel-test"), "文档后的第二句还不算整段完成");
                    SessionState.SetInt(KeyPhase, 4);
                    break;
                case 4:
                    director.PressContinue();
                    Expect(!director.LineVisible && director.IsCompleted("panel-test"), "正常结束后记录完成");
                    Expect(SessionState.GetInt(KeyEvents, 0) == 1, "发出一次 DialogueCompleted");
                    SessionState.SetString(KeyStage, "post");
                    EditorApplication.isPlaying = false;
                    break;
            }
        }

        static void OnCompleted(string id)
        {
            if (id == "panel-test")
                SessionState.SetInt(KeyEvents, SessionState.GetInt(KeyEvents, 0) + 1);
        }

        static void FinishPost()
        {
            try
            {
                string guideBefore = DumpConversation(AssetDatabase.LoadAssetAtPath<StoryConversation>("Assets/Settings/Story/Conv_Guide.asset"));
                string twinsBefore = DumpConversation(AssetDatabase.LoadAssetAtPath<StoryConversation>("Assets/Settings/Story/Conv_Twins.asset"));
                string handbookBefore = DumpItem(AssetDatabase.LoadAssetAtPath<StoryItemDefinition>("Assets/Settings/Story/Item_Handbook.asset"));
                string badgeBefore = DumpItem(AssetDatabase.LoadAssetAtPath<StoryItemDefinition>("Assets/Settings/Story/Item_Badge.asset"));
                string noteBefore = DumpItem(AssetDatabase.LoadAssetAtPath<StoryItemDefinition>("Assets/Settings/Story/Item_Note.asset"));
                string sceneBefore = HashFile(Absolute(ScenePath));

                StoryConversation test = AssetDatabase.LoadAssetAtPath<StoryConversation>(ConvPath);
                var so = new SerializedObject(test);
                so.FindProperty("nodes").GetArrayElementAtIndex(0).FindPropertyRelative("body").stringValue = EditedLine;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();

                StorySceneBinder.Bind();

                test = AssetDatabase.LoadAssetAtPath<StoryConversation>(ConvPath);
                string edited = test.nodes[0].body;
                Expect(edited == EditedLine, "重新绑定后手改台词仍是「" + edited + "」");
                Expect(DumpConversation(AssetDatabase.LoadAssetAtPath<StoryConversation>("Assets/Settings/Story/Conv_Guide.asset")) == guideBefore, "引导对话没有被 StoryTexts 覆盖");
                Expect(DumpConversation(AssetDatabase.LoadAssetAtPath<StoryConversation>("Assets/Settings/Story/Conv_Twins.asset")) == twinsBefore, "走廊对话没有被覆盖");
                Expect(DumpItem(AssetDatabase.LoadAssetAtPath<StoryItemDefinition>("Assets/Settings/Story/Item_Handbook.asset")) == handbookBefore, "员工守则正文没有被覆盖");
                Expect(DumpItem(AssetDatabase.LoadAssetAtPath<StoryItemDefinition>("Assets/Settings/Story/Item_Badge.asset")) == badgeBefore, "工牌没有被覆盖");
                Expect(DumpItem(AssetDatabase.LoadAssetAtPath<StoryItemDefinition>("Assets/Settings/Story/Item_Note.asset")) == noteBefore, "纸条没有被覆盖");
                Expect(HashFile(Absolute(ScenePath)) == sceneBefore, "重新绑定没有改写场景文件");

                StoryNpc guide = GameObject.Find("NPC_Guide") != null ? GameObject.Find("NPC_Guide").GetComponent<StoryNpc>() : null;
                Expect(guide != null && guide.conversation != null && guide.conversation.conversationId == "guide", "引导 NPC 仍绑定原来的对话");
                StoryNpc twin = GameObject.Find("NPC_Twin2") != null ? GameObject.Find("NPC_Twin2").GetComponent<StoryNpc>() : null;
                Expect(twin != null && twin.conversation != null && twin.conversation.conversationId == "twins", "走廊 NPC 仍绑定原来的对话");
            }
            catch (System.Exception error)
            {
                Note("FAIL  绑定复核 " + error);
            }
            finally
            {
                CleanupTestAsset();
                RestoreScene();
                SessionState.SetBool(KeyRun, false);
                int fails = SessionState.GetInt(KeyFails, 1);
                Note(fails == 0 ? "RESULT PASS" : "RESULT FAIL");
                if (Application.isBatchMode)
                    EditorApplication.Exit(fails == 0 ? 0 : 1);
            }
        }

        static void CheckValidation()
        {
            var broken = ScriptableObject.CreateInstance<StoryConversation>();
            var so = new SerializedObject(broken);
            so.FindProperty("conversationId").stringValue = "broken";
            so.FindProperty("startNodeId").stringValue = "missing";
            SerializedProperty nodes = so.FindProperty("nodes");
            nodes.arraySize = 2;
            SerializedProperty first = nodes.GetArrayElementAtIndex(0);
            first.FindPropertyRelative("nodeId").stringValue = "same";
            first.FindPropertyRelative("kind").enumValueIndex = (int)StoryNodeKind.ShowItem;
            first.FindPropertyRelative("nextNodeId").stringValue = "nowhere";
            first.FindPropertyRelative("item").objectReferenceValue = null;
            SerializedProperty second = nodes.GetArrayElementAtIndex(1);
            second.FindPropertyRelative("nodeId").stringValue = "same";
            second.FindPropertyRelative("kind").enumValueIndex = (int)StoryNodeKind.End;
            so.ApplyModifiedPropertiesWithoutUndo();
            var issues = StoryConversationEditor.CollectIssues(so);
            string joined = string.Join(" | ", issues.ToArray());
            Expect(joined.Contains("重复") && joined.Contains("起始节点") && joined.Contains("没有指定资源") && joined.Contains("下一节点无效"),
                "Inspector 能标出重复编号、无效下一节点、缺少文档和错误起始节点：" + joined);
            Object.DestroyImmediate(broken);
        }

        static void CreatePanelConversation()
        {
            if (AssetDatabase.LoadAssetAtPath<StoryConversation>(ConvPath) != null)
                AssetDatabase.DeleteAsset(ConvPath);
            var conversation = ScriptableObject.CreateInstance<StoryConversation>();
            AssetDatabase.CreateAsset(conversation, ConvPath);
            StoryItemDefinition handbook = AssetDatabase.LoadAssetAtPath<StoryItemDefinition>("Assets/Settings/Story/Item_Handbook.asset");
            if (handbook == null)
                throw new System.InvalidOperationException("缺少员工守则资源。");
            var so = new SerializedObject(conversation);
            so.FindProperty("conversationId").stringValue = "panel-test";
            so.FindProperty("startNodeId").stringValue = "a";
            SerializedProperty nodes = so.FindProperty("nodes");
            WriteNode(nodes, 0, "a", StoryNodeKind.Line, "测试员", "面板第一句", "b", null);
            WriteNode(nodes, 1, "b", StoryNodeKind.ShowItem, "", "", "c", handbook);
            WriteNode(nodes, 2, "c", StoryNodeKind.Line, "测试员", "面板第二句", "d", null);
            WriteNode(nodes, 3, "d", StoryNodeKind.End, "", "", "", null);
            so.ApplyModifiedPropertiesWithoutUndo();
            var issues = StoryConversationEditor.CollectIssues(so);
            if (issues.Count > 0)
                throw new System.InvalidOperationException(string.Join(" | ", issues.ToArray()));
            EditorUtility.SetDirty(conversation);
        }

        static void WriteNode(SerializedProperty nodes, int index, string id, StoryNodeKind kind, string speaker, string body, string next, StoryItemDefinition item)
        {
            while (nodes.arraySize <= index)
                nodes.arraySize++;
            SerializedProperty node = nodes.GetArrayElementAtIndex(index);
            node.FindPropertyRelative("nodeId").stringValue = id;
            node.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            node.FindPropertyRelative("speakerName").stringValue = speaker;
            node.FindPropertyRelative("body").stringValue = body;
            node.FindPropertyRelative("nextNodeId").stringValue = next;
            node.FindPropertyRelative("portrait").objectReferenceValue = null;
            node.FindPropertyRelative("item").objectReferenceValue = item;
        }

        static void PlaceTestNpc()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject characters = GameObject.Find("Characters");
            if (characters == null)
                throw new System.InvalidOperationException("场景里没有 Characters。");
            Transform existing = characters.transform.Find("NPC_PanelTest");
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "NPC_PanelTest";
            go.transform.SetParent(characters.transform, false);
            go.transform.localPosition = new Vector3(-18f, 0.87f, 6f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(0.42f, 0.85f, 0.42f);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
                Object.DestroyImmediate(collider);
            StoryNpc npc = go.AddComponent<StoryNpc>();
            var so = new SerializedObject(npc);
            so.FindProperty("conversation").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StoryConversation>(ConvPath);
            so.FindProperty("worldLabel").stringValue = "测试";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CleanupTestAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<StoryConversation>(ConvPath) != null)
                AssetDatabase.DeleteAsset(ConvPath);
            StoryDialogueCatalog catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(StoryDialogueCatalogEditor.CatalogPath);
            if (catalog == null || catalog.entries == null)
                return;
            bool changed = false;
            for (int i = catalog.entries.Count - 1; i >= 0; i--)
            {
                StoryDialogueEntry entry = catalog.entries[i];
                if (entry == null || entry.conversation == null || entry.conversation.conversationId == "panel-test")
                {
                    catalog.entries.RemoveAt(i);
                    changed = true;
                }
            }

            if (!changed)
                return;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        static string DumpConversation(StoryConversation conversation)
        {
            if (conversation == null)
                return "<missing>";
            var builder = new StringBuilder();
            builder.Append(conversation.conversationId).Append('|').Append(conversation.startNodeId);
            if (conversation.nodes == null)
                return builder.ToString();
            for (int i = 0; i < conversation.nodes.Count; i++)
            {
                StoryNode node = conversation.nodes[i];
                builder.Append('\n').Append(node.nodeId).Append('|').Append(node.kind).Append('|')
                    .Append(node.speakerName).Append('|').Append(node.body).Append('|').Append(node.nextNodeId).Append('|')
                    .Append(node.item != null ? node.item.itemId : "");
            }

            return builder.ToString();
        }

        static string DumpItem(StoryItemDefinition item)
        {
            if (item == null)
                return "<missing>";
            return item.itemId + "|" + item.title + "|" + item.body + "|" + item.meta + "|" + item.layout;
        }

        static void BackupScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BackupPath()));
            File.Copy(Absolute(ScenePath), BackupPath(), true);
        }

        static void RestoreScene()
        {
            if (!File.Exists(BackupPath()))
                return;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            File.Copy(BackupPath(), Absolute(ScenePath), true);
            File.Delete(BackupPath());
        }

        static string HashFile(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    builder.Append(hash[i].ToString("x2"));
                return builder.ToString();
            }
        }

        static void Expect(bool condition, string label)
        {
            Note((condition ? "PASS  " : "FAIL  ") + label);
            if (!condition)
                SessionState.SetInt(KeyFails, SessionState.GetInt(KeyFails, 0) + 1);
        }

        static void Note(string label)
        {
            File.AppendAllText(ResultPath(), label + "\n", Encoding.UTF8);
            Debug.Log(label);
        }

        static string ResultPath()
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), "story-library-result.txt");
        }

        static string BackupPath()
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp", "EnemyTest_Office.backup.unity");
        }

        static string Absolute(string assetPath)
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);
        }
    }
}
