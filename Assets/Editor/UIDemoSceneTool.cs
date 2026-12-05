using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 编辑器工具：把整套 UI 烘焙进当前场景，方便逐项查看/微调。
/// 不改运行时行为，纯属开发期便利。
/// </summary>
public static class UIDemoSceneTool
{
    [MenuItem("Tools/UI Kit/生成 Demo UI 到场景")]
    static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("UI Kit", "请先退出播放模式再生成。", "知道了");
            return;
        }

        var existing = UIDemoBuilder.FindFirst<UIDemoBuilder>();
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject("UI Kit Demo");
            go.AddComponent<UIDemoBuilder>();
        }

        var builder = go.GetComponent<UIDemoBuilder>();
        builder.autoBuildOnAwake = false;
        builder.Build();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[UI Kit] 已把 UI 烘焙进场景。层级在 UI Kit Demo / _Generated 下，可逐项查看。");
    }

    [MenuItem("Tools/UI Kit/打开 Demo 场景")]
    static void OpenDemo()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Demo.unity");
    }
}
