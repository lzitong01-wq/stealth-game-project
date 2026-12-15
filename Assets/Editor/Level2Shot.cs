using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 渲染第二关的 3D 等距全览图与俯视图，包含所有房间/建筑/地形。
/// </summary>
public static class Level2Shot
{
    public static void Render()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/level2.unity");
        Physics.SyncTransforms();

        Vector3 center = new Vector3(74f, 3f, 44f);

        // 3D 等距全览（正交斜视，能看到建筑立体感与所有房间）
        SaveShot("level2-iso.png", center, Quaternion.Euler(38f, 45f, 0f), 112f, 1.6f, 1600, 1000);

        // 正俯视（平面布局，便于对照位置）
        SaveShot("level2-top3d.png", center, Quaternion.Euler(90f, 0f, 0f), 92f, 1.45f, 1500, 1034);

        Debug.Log("[Level2Shot] done: level2-iso.png + level2-top3d.png");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static void SaveShot(string file, Vector3 center, Quaternion rot, float size, float aspect, int w, int h)
    {
        var go = new GameObject("ShotCam");
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = size;
        cam.aspect = aspect;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
        go.transform.rotation = rot;
        go.transform.position = center - rot * Vector3.forward * 250f;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath, "../" + file), tex.EncodeToPNG());
        RenderTexture.active = old;
        cam.targetTexture = null;
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
    }
}
