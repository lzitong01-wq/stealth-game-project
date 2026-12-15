using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 打开第一关（Level1Team）并进入 Play，供用户实时预览关卡1的门禁/钥匙引导。
/// 延迟执行，避开 Unity 启动时的场景恢复覆盖。
/// </summary>
public static class Level1Preview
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
            EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
            EditorApplication.isPlaying = true;
            Debug.Log("[Level1Preview] Level1Team.unity opened and Play started");
        };
        EditorApplication.update += tick;
    }
}
