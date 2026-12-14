using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using StealthDemo;
using StealthPrototype;
using Object = UnityEngine.Object;

public static class RegistrationBody
{
    // The prior 1.62 scale measured 3.597632 world units in the running idle pose.
    const float PlayerRatio = 1.62f * 1.72f / 3.597632f;
    const float GuardRatio = 1.8f * 1.3f;
    const string ScenePath = "Assets/Scenes/Level1Team.unity";

    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        Compare(true);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        EditorSceneManager.OpenScene(ScenePath);
        Compare(false);
        Debug.Log("Verified calibrated player scale and existing guard scale after reload.");
    }

    static void Compare(bool write)
    {
        var player = Object.FindObjectOfType<PlayerAnimatorBridge>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Player_Voxel.prefab");
        var model = player.animator.transform;
        var original = prefab.GetComponentInChildren<Animator>(true).transform;
        SetScale(model, original, PlayerRatio, write);
        var guards = Object.FindObjectsOfType<EnemyAgent>();
        foreach (var guard in guards)
        {
            var driver = guard.GetComponentInChildren<LowPolyPoseDriver>(true);
            if (driver)
            {
                var reference = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/LowPoly/EnemyVisual.prefab");
                SetScale(driver.transform, reference.transform, GuardRatio, write);
                continue;
            }
            foreach (Transform child in guard.transform)
            {
                if (!child.GetComponentInChildren<MeshRenderer>(true)) continue;
                var reference = PrefabUtility.GetCorrespondingObjectFromSource(child);
                SetScale(child, reference, GuardRatio, write);
                if (write)
                {
                    child.localPosition = GuardRatio * reference.localPosition;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(child);
                }
            }
        }
    }

    static void SetScale(Transform instance, Transform reference, float ratio, bool write)
    {
        var expected = reference.lossyScale * ratio;
        if (write)
        {
            var parent = instance.parent.lossyScale;
            instance.localScale = new Vector3(expected.x/parent.x, expected.y/parent.y, expected.z/parent.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
        }
        if ((instance.lossyScale - expected).magnitude > 0.0001f)
            throw new Exception("Scale mismatch: " + instance.name);
    }
}
