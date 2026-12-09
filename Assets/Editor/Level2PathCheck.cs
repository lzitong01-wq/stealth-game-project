using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 验证每个敌人相邻巡逻点之间的整段路径在同一导航连通面上（不能跨墙/穿模）。
/// 用 NavMesh.CalculatePath 检查完整路径状态；分段采样每个采样点到最近导航面的距离。
/// </summary>
public static class Level2PathCheck
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/level2.unity");
        var agents = Object.FindObjectsOfType<StealthPrototype.EnemyAgent>();
        int bad = 0, segs = 0;
        foreach (var a in agents)
        {
            if (a.waypoints == null || a.waypoints.Length < 2) continue;
            for (int i = 0; i < a.waypoints.Length; i++)
            {
                var from = a.waypoints[i].transform.position;
                var to = a.waypoints[(i + 1) % a.waypoints.Length].transform.position;
                segs++;
                var path = new NavMeshPath();
                bool ok = NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path);
                bool complete = ok && path.status == NavMeshPathStatus.PathComplete;
                // 采样中间点是否贴导航面
                float worst = 0f;
                var corners = path.corners;
                for (int s = 1; s < corners.Length; s++)
                {
                    float dist = Vector3.Distance(corners[s - 1], corners[s]);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 1f));
                    for (int k = 0; k < steps; k++)
                    {
                        var p = Vector3.Lerp(corners[s - 1], corners[s], k / (float)steps);
                        bool on = false;
                        for (float y = -2f; y <= 108f && !on; y += 2f)
                            on = NavMesh.SamplePosition(p, out var hit, 1.2f, NavMesh.AllAreas)
                                 && Mathf.Abs(hit.position.x - p.x) < 1.0f && Mathf.Abs(hit.position.z - p.z) < 1.0f;
                        if (!on) worst++;
                    }
                }
                if (!complete || worst > 0)
                {
                    bad++;
                    Debug.LogWarning("[L2Path] " + a.instanceId + " seg" + i + " status=" + path.status + " offSamples=" + worst
                        + " from=" + from.ToString("0.0") + " to=" + to.ToString("0.0"));
                }
            }
        }
        Debug.Log("[L2Path] segments=" + segs + " bad=" + bad);
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
