using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 打开第二关并进入 Play，供用户实时预览。
/// 延迟执行，避开 Unity 启动时的场景恢复覆盖。
/// </summary>
public static class Level2Preview
{
    public static void Run()
    {
        double start = EditorApplication.timeSinceStartup;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            if (EditorApplication.timeSinceStartup - start < 5.0)
                return;
            EditorApplication.update -= tick;
            EditorSceneManager.OpenScene("Assets/Scenes/level2.unity");
            EditorApplication.isPlaying = true;
            Debug.Log("[Level2Preview] level2.unity opened and Play started");
        };
        EditorApplication.update += tick;
    }
}
