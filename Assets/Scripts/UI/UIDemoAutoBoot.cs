using UnityEngine;

/// <summary>
/// 旧 UI Demo 的自动启动已隔离。
/// 关卡使用独立的剧情界面，进场景时不再盖上这套对话框。
/// 需要单独看 Demo 时，把 EnableAutoBoot 设为 true。
/// </summary>
public static class UIDemoAutoBoot
{
    public static bool EnableAutoBoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!EnableAutoBoot)
            return;
        if (UIDemoBuilder.FindFirst<UIDemoBuilder>() != null)
            return;
        var go = new GameObject("UI Kit Demo");
        go.AddComponent<UIDemoBuilder>();
        Debug.Log("[UI Kit] 自动创建 Demo（场景里没有 UIDemoBuilder）");
    }
}
