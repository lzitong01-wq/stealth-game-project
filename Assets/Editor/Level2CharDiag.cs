using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>测量第二关玩家/敌人真实高度与动画状态，用于对齐关卡一的角色版本。</summary>
public static class Level2CharDiag
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/level2.unity");
        var player = Object.FindObjectOfType<StealthPrototype.PrototypePlayerController>();
        if (player != null)
        {
            var r = player.GetComponentsInChildren<Renderer>(true);
            Bounds b = r.Length > 0 ? r[0].bounds : new Bounds();
            foreach (var x in r) b.Encapsulate(x.bounds);
            var bridge = player.GetComponent<StealthDemo.PlayerAnimatorBridge>();
            Debug.Log("[L2Char] PLAYER pos=" + player.transform.position.ToString("0.00")
                + " height=" + b.size.y.ToString("0.00") + " standHeight=" + player.standHeight.ToString("0.00")
                + " bridge=" + (bridge != null ? "yes" : "NO"));
            if (bridge != null)
                Debug.Log("[L2Char] PLAYER bridge visualRoot=" + (bridge.visualRoot != null ? bridge.visualRoot.name : "null")
                    + " scale=" + (bridge.visualRoot != null ? bridge.visualRoot.localScale.ToString("0.000") : "-"));
        }
        else Debug.LogWarning("[L2Char] NO PLAYER");

        var agents = Object.FindObjectsOfType<StealthPrototype.EnemyAgent>();
        foreach (var a in agents)
        {
            var r = a.GetComponentsInChildren<Renderer>(true);
            Bounds b = r.Length > 0 ? r[0].bounds : new Bounds();
            foreach (var x in r) b.Encapsulate(x.bounds);
            Debug.Log("[L2Char] " + a.instanceId + " height=" + b.size.y.ToString("0.00"));
        }

        var session = Object.FindObjectOfType<StealthPrototype.OfficeSession>();
        Debug.Log("[L2Char] SESSION=" + (session != null ? "yes" : "NO")
            + " ITEMCTRL=" + (Object.FindObjectOfType<StealthPrototype.Items.ItemSystemController>() != null ? "yes" : "NO"));
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
