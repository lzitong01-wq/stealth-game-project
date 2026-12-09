using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using StealthPrototype;

namespace StealthPrototype.EditorTools
{
    /// <summary>
    /// 给所有场景补齐 OfficeSession + StoryDirector（已有则跳过）。
    /// </summary>
    public static class EnsureSceneSessionSetup
    {
        const string ThemePath = "Assets/Settings/Story/StoryUiTheme.asset";

        static readonly string[] ScenePaths =
        {
            "Assets/Scenes/StartScene.unity",
            "Assets/Scenes/StartScene2.unity",
            "Assets/Scenes/StartScene3.unity",
            "Assets/Scenes/LastScene.unity",
            "Assets/Scenes/BlankArena.unity",
            "Assets/Scenes/Level1.unity",
            "Assets/Scenes/Level1Team.unity",
            "Assets/Scenes/level2.unity",
            "Assets/Scenes/Demo.unity",
            "Assets/Scenes/MotionDebug.unity",
            "Assets/Scenes/EnemyTest_Office.unity",
            "Assets/Scenes/EnemyTest_Office 1.unity",
        };

        [MenuItem("Stealth/Ensure OfficeSession In All Scenes")]
        public static void Run()
        {
            StoryUiTheme theme = AssetDatabase.LoadAssetAtPath<StoryUiTheme>(ThemePath);
            var report = new List<string>();
            string activePath = SceneManager.GetActiveScene().path;

            try
            {
                for (int i = 0; i < ScenePaths.Length; i++)
                {
                    string path = ScenePaths[i];
                    if (!System.IO.File.Exists(path))
                    {
                        report.Add("跳过（不存在）: " + path);
                        continue;
                    }

                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    bool dirty = EnsureCurrentScene(theme, path, report);
                    if (dirty)
                        EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (!string.IsNullOrEmpty(activePath) && System.IO.File.Exists(activePath))
                    EditorSceneManager.OpenScene(activePath, OpenSceneMode.Single);
            }

            Debug.Log("[EnsureSceneSession]\n" + string.Join("\n", report));
            EditorUtility.DisplayDialog(
                "Ensure OfficeSession",
                "已处理 " + ScenePaths.Length + " 个场景。\n详情见 Console。",
                "OK");
        }

        static bool EnsureCurrentScene(StoryUiTheme theme, string path, List<string> report)
        {
            bool dirty = false;
            OfficeSession session = Object.FindObjectOfType<OfficeSession>();
            if (session == null)
            {
                GameObject go = new GameObject("OfficeSession");
                session = go.AddComponent<OfficeSession>();
                PrototypePlayerController player = Object.FindObjectOfType<PrototypePlayerController>();
                if (player != null)
                    session.player = player;
                dirty = true;
                report.Add("+" + path + " → OfficeSession");
            }
            else
            {
                if (session.player == null)
                {
                    PrototypePlayerController player = Object.FindObjectOfType<PrototypePlayerController>();
                    if (player != null)
                    {
                        session.player = player;
                        dirty = true;
                    }
                }
                report.Add("= " + path + " 已有 OfficeSession");
            }

            StoryDirector director = Object.FindObjectOfType<StoryDirector>();
            if (director == null)
            {
                GameObject go = new GameObject("StoryDirector");
                director = go.AddComponent<StoryDirector>();
                dirty = true;
                report.Add("+" + path + " → StoryDirector");
            }
            else
            {
                report.Add("= " + path + " 已有 StoryDirector");
            }

            if (director.session != session)
            {
                director.session = session;
                dirty = true;
            }

            if (director.theme == null && theme != null)
            {
                director.theme = theme;
                dirty = true;
            }

            return dirty;
        }
    }
}
