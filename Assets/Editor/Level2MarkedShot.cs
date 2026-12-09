using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 渲染带标记的俯视图：红=视觉敌人(V)、紫=听觉敌人(H)、黄=U盘、蓝=水杯、绿=镇静剂、白=纸条、金星=复核章。
/// 标记仅用于截图核对，渲染后销毁，不改场景。
/// </summary>
public static class Level2MarkedShot
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/level2.unity");
        var marks = new GameObject("ShotMarks").transform;

        foreach (var a in Object.FindObjectsOfType<StealthPrototype.EnemyAgent>())
        {
            bool v = a.profile != null && a.profile.sense == StealthPrototype.EnemySenseKind.Vision;
            Color c = v ? new Color(1f, 0.2f, 0.2f) : new Color(0.7f, 0.35f, 1f);
            Disc(marks, a.transform.position, 1.3f, c, a.instanceId);
            // 巡逻路径线
            if (a.waypoints != null && a.waypoints.Length > 1)
                for (int i = 0; i < a.waypoints.Length; i++)
                    Line(marks, a.waypoints[i].transform.position,
                         a.waypoints[(i + 1) % a.waypoints.Length].transform.position, c);
        }

        foreach (var p in Object.FindObjectsOfType<StealthPrototype.Items.ItemPickupProp>())
        {
            Color c = Color.white;
            string id = p.itemId;
            if (id == "talisman") c = new Color(1f, 0.82f, 0.2f);       // U盘
            else if (id == "bait") c = new Color(0.3f, 0.6f, 1f);        // 水杯
            else if (id == "san_patch") c = new Color(0.3f, 1f, 0.5f);   // 镇静剂
            else if (id == "vision_scanner") c = new Color(0.85f, 0.85f, 0.9f); // 纸条
            else if (id == "flash") c = new Color(1f, 0.85f, 0.1f);      // 复核章
            Disc(marks, p.transform.position, 0.6f, c, "");
        }

        Physics.SyncTransforms();
        Vector3 center = new Vector3(74f, 3f, 44f);
        var go = new GameObject("ShotCam");
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 92f; cam.aspect = 1.45f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.position = center - go.transform.forward * 250f;
        int w = 1500, h = 1034;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt; cam.Render();
        var old = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath, "../level2-marked.png"), tex.EncodeToPNG());
        RenderTexture.active = old; cam.targetTexture = null;
        Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        Object.DestroyImmediate(marks.gameObject);
        Debug.Log("[L2Marked] level2-marked.png written");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void Disc(Transform parent, Vector3 pos, float size, Color color, string label)
    {
        var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        d.name = "M" + label;
        d.transform.SetParent(parent, false);
        d.transform.position = new Vector3(pos.x, pos.y + 3f, pos.z);
        d.transform.localScale = new Vector3(size, 0.05f, size);
        var col = d.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
        var mat = new Material(Shader.Find("Unlit/Color")); mat.color = color;
        d.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static void Line(Transform parent, Vector3 a, Vector3 b, Color color)
    {
        var go = new GameObject("L");
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, new Vector3(a.x, a.y + 3f, a.z));
        lr.SetPosition(1, new Vector3(b.x, b.y + 3f, b.z));
        lr.startWidth = lr.endWidth = 0.35f;
        var mat = new Material(Shader.Find("Unlit/Color")); mat.color = color;
        lr.sharedMaterial = mat;
    }
}
