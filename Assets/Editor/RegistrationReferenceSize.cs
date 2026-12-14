using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using StealthDemo;
using StealthPrototype;
using Object=UnityEngine.Object;

public static class RegistrationReferenceSize
{
    static float Height(Transform root)
    {
        var parts=root.GetComponentsInChildren<Renderer>().Where(r=>r.enabled &&
            (r is SkinnedMeshRenderer || r.GetComponent<MeshFilter>()) && !r.GetComponent<TextMesh>()).ToArray();
        return parts.Max(r=>r.bounds.max.y)-parts.Min(r=>r.bounds.min.y);
    }
    public static void Apply()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        var guards=Object.FindObjectsOfType<EnemyAgent>();
        var reference=guards.Single(g=>g.instanceId=="E0").GetComponentInChildren<LowPolyPoseDriver>().transform;
        float target=Height(reference);
        foreach(var guard in guards){
            var visual=guard.GetComponentInChildren<LowPolyPoseDriver>().transform;
            visual.localScale*=target/Height(visual);
            PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
        }
        var bridge=Object.FindObjectOfType<PlayerAnimatorBridge>();
        var animator=bridge.animator;
        var model=animator.transform;
        // Save the idle sample used by the controller as the editor preview pose.
        var controller=(UnityEditor.Animations.AnimatorController)animator.runtimeAnimatorController;
        var idle=controller.layers[0].stateMachine.defaultState;
        var clip=(AnimationClip)idle.motion;
        clip.SampleAnimation(model.gameObject,clip.length*idle.cycleOffset);
        foreach(var t in model.GetComponentsInChildren<Transform>())PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        model.localScale*=target/Height(model);
        PrefabUtility.RecordPrefabInstancePropertyModifications(model);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Save failed");
        scene=EditorSceneManager.OpenScene(scene.path);
        model=Object.FindObjectOfType<PlayerAnimatorBridge>().animator.transform;
        model.localScale*=target/Height(model);
        PrefabUtility.RecordPrefabInstancePropertyModifications(model);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Save failed");
        EditorSceneManager.OpenScene(scene.path);
        Debug.Log("REFERENCE edit target="+target+" player="+Height(Object.FindObjectOfType<PlayerAnimatorBridge>().animator.transform));
    }
}
