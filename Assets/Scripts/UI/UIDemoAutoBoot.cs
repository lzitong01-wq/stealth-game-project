using UnityEngine;

/// <summary>
/// 任何场景点播放都能看到 UI：若场景里没有 UIDemoBuilder，自动创建一个。
/// 这样程序打开工程、随便进哪个场景点播放，都能立刻看到界面。
/// </summary>
public static class UIDemoAutoBoot
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (UIDemoBuilder.FindFirst<UIDemoBuilder>() != null) return;
        var go = new GameObject("UI Kit Demo");
        go.AddComponent<UIDemoBuilder>();
        Debug.Log("[UI Kit] 自动创建 Demo（场景里没有 UIDemoBuilder）");
    }
}
