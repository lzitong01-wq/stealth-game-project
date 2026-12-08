using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    [InitializeOnLoad]
    public static class StoryNpcEditVerifier
    {
        const string KeyRun = "StoryNpcEdit.Run";
        const string KeyStage = "StoryNpcEdit.Stage";
        const string KeyPhase = "StoryNpcEdit.Phase";
        const string KeyStarted = "StoryNpcEdit.Started";
        const string KeyFails = "StoryNpcEdit.Fails";
        const string KeyPost = "StoryNpcEdit.Post";
        const string KeyOriginal = "StoryNpcEdit.Original";
        const string KeyEdited = "StoryNpcEdit.Edited";
        const string KeySecond = "StoryNpcEdit.Second";
        const string ScenePath = "Assets/Scenes/EnemyTest_Office.unity";
        const string GuidePath = "Assets/Settings/Story/Conv_Guide.asset";
        const string EditedLine = "验收改过的第一句";

        static bool listening;

        static StoryNpcEditVerifier()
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
                SessionState.SetInt(KeyPhase, 0);
                SessionState.SetFloat(KeyStarted, (float)EditorApplication.timeSinceStartup);
                File.WriteAllText(ResultPath(), "");
                StorySceneBinder.RepairStoryAssets();
                CheckUndoAndPrepare();
                BackupScene();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SessionState.SetBool(KeyRun, true);
                SessionState.SetString(KeyStage, "play");
                EditorApplication.isPlaying = true;
            }
            catch (System.Exception error)
            {
                Note("FAIL  准备阶段 " + error);
                RestoreLine();
                RestoreScene();
                Note("RESULT FAIL");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }

        static void CheckUndoAndPrepare()
        {
            StoryConversation guide = AssetDatabase.LoadAssetAtPath<StoryConversation>(GuidePath);
            if (guide == null)
                throw new System.InvalidOperationException("缺少 Conv_Guide。");
            string original = NodeBody(guide, "g1");
            string second = NodeBody(guide, "g3");
            if (string.IsNullOrEmpty(original) || string.IsNullOrEmpty(second))
                throw new System.InvalidOperationException("引导对话缺少 g1 或 g3。");
            SessionState.SetString(KeyOriginal, original);
            SessionState.SetString(KeyEdited, EditedLine);
            SessionState.SetString(KeySecond, second);

            var so = new SerializedObject(guide);
            SetNodeBody(so, "g1", EditedLine);
            so.ApplyModifiedProperties();
            Undo.PerformUndo();
            Expect(NodeBody(guide, "g1") == original, "撤销后第一句回到原文");
            Undo.PerformRedo();
            Expect(NodeBody(guide, "g1") == EditedLine, "重做后第一句是面板里改过的文字");
            AssetDatabase.SaveAssets();

            string twinsGuid = AssetDatabase.AssetPathToGUID("Assets/Settings/Story/Conv_Twins.asset");
            Expect(AssetDatabase.AssetPathToGUID(GuidePath) == "d94ad10dda4e06e4a8a51700370aac74", "Conv_Guide 的 GUID 未变");
            Expect(twinsGuid == "c5cc737eba2eef748a96b47a8c9e1600", "Conv_Twins 的 GUID 未变");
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
                    if (EditorApplication.timeSinceStartup - SessionState.GetFloat(KeyStarted, 0f) > 120d)
                    {
                        Note("FAIL  没有进入 Play");
                        SessionState.SetString(KeyStage, "post");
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
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(KeyStarted, 0f) > 120d)
            {
                Note("FAIL  Play 超时");
                SessionState.SetString(KeyStage, "post");
                EditorApplication.isPlaying = false;
                return;
            }

            OfficeSession session = Object.FindObjectOfType<OfficeSession>();
            StoryDirector director = StoryDirector.Active;
            PrototypePlayerController player = session != null ? session.player : null;
            GameObject npc = GameObject.Find("NPC_Guide");
            if (session == null || director == null || player == null || npc == null)
                return;
            if (!listening)
                listening = true;

            switch (SessionState.GetInt(KeyPhase, 0))
            {
                case 0:
                    Vector3 stand = npc.transform.position;
                    stand.y = 0.02f;
                    player.Teleport(stand, false);
                    SessionState.SetInt(KeyPhase, 1);
                    break;
                case 1:
                    session.PressInteract();
                    Expect(director.LineVisible && director.Body == EditedLine && director.Speaker == "引导",
                        "按 E 读到 Inspector 改过的第一句，实际「" + director.Body + "」");
                    SessionState.SetInt(KeyPhase, 2);
                    break;
                case 2:
                    director.PressContinue();
                    Expect(director.ItemVisible && director.ItemTitle == "员工守则", "继续后打开员工守则");
                    SessionState.SetInt(KeyPhase, 3);
                    break;
                case 3:
                    director.PressCloseItem();
                    Expect(director.LineVisible && director.Body == SessionState.GetString(KeySecond, ""),
                        "关闭守则后接到第二句，实际「" + director.Body + "」");
                    SessionState.SetString(KeyStage, "post");
                    EditorApplication.isPlaying = false;
                    break;
            }
        }

        static void FinishPost()
        {
            try
            {
                StorySceneBinder.Bind();
                StoryConversation guide = AssetDatabase.LoadAssetAtPath<StoryConversation>(GuidePath);
                Expect(NodeBody(guide, "g1") == EditedLine, "Bind Story Content 之后第一句仍是改过的文字");
                Expect(NodeBody(guide, "g3") == SessionState.GetString(KeySecond, ""), "第二句没有被绑定工具改掉");
                Expect(NodeIds(guide) == "g1,g2,g3,g4", "节点编号仍是 " + NodeIds(guide));
                StoryNpc npc = GameObject.Find("NPC_Guide") != null ? GameObject.Find("NPC_Guide").GetComponent<StoryNpc>() : null;
                Expect(npc != null && npc.conversation == guide, "引导 NPC 仍引用 Conv_Guide");
                StoryNpc twin2 = GameObject.Find("NPC_Twin2") != null ? GameObject.Find("NPC_Twin2").GetComponent<StoryNpc>() : null;
                StoryNpc twin3 = GameObject.Find("NPC_Twin3") != null ? GameObject.Find("NPC_Twin3").GetComponent<StoryNpc>() : null;
                Expect(twin2 != null && twin3 != null && twin2.conversation == twin3.conversation && twin2.conversation != null,
                    "NPC2 和 NPC3 仍共用同一段对白");
            }
            catch (System.Exception error)
            {
                Note("FAIL  绑定复核 " + error);
            }
            finally
            {
                RestoreLine();
                RestoreScene();
                SessionState.SetBool(KeyRun, false);
                int fails = SessionState.GetInt(KeyFails, 1);
                Note(fails == 0 ? "RESULT PASS" : "RESULT FAIL");
                if (Application.isBatchMode)
                    EditorApplication.Exit(fails == 0 ? 0 : 1);
            }
        }

        static void RestoreLine()
        {
            string original = SessionState.GetString(KeyOriginal, "");
            StoryConversation guide = AssetDatabase.LoadAssetAtPath<StoryConversation>(GuidePath);
            if (guide == null || string.IsNullOrEmpty(original) || NodeBody(guide, "g1") == original)
                return;
            var so = new SerializedObject(guide);
            SetNodeBody(so, "g1", original);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static void SetNodeBody(SerializedObject conversation, string nodeId, string body)
        {
            SerializedProperty nodes = conversation.FindProperty("nodes");
            for (int i = 0; i < nodes.arraySize; i++)
            {
                SerializedProperty node = nodes.GetArrayElementAtIndex(i);
                if (node.FindPropertyRelative("nodeId").stringValue != nodeId)
                    continue;
                node.FindPropertyRelative("body").stringValue = body;
                return;
            }

            throw new System.InvalidOperationException("找不到节点 " + nodeId);
        }

        static string NodeBody(StoryConversation conversation, string nodeId)
        {
            if (conversation == null || conversation.nodes == null)
                return "";
            for (int i = 0; i < conversation.nodes.Count; i++)
            {
                if (conversation.nodes[i] != null && conversation.nodes[i].nodeId == nodeId)
                    return conversation.nodes[i].body;
            }

            return "";
        }

        static string NodeIds(StoryConversation conversation)
        {
            if (conversation == null || conversation.nodes == null)
                return "";
            var builder = new StringBuilder();
            for (int i = 0; i < conversation.nodes.Count; i++)
            {
                if (i > 0)
                    builder.Append(',');
                builder.Append(conversation.nodes[i].nodeId);
            }

            return builder.ToString();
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
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), "story-npc-edit-result.txt");
        }

        static string BackupPath()
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp", "npc-edit-scene.backup.unity");
        }

        static string Absolute(string assetPath)
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);
        }
    }
}
