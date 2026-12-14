using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using StealthDemo;
using Object=UnityEngine.Object;

public static class RegistrationStance
{
    public static void Apply()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        var bridge=Object.FindObjectOfType<PlayerAnimatorBridge>();
        var sample=Object.Instantiate(bridge.animator.gameObject);
        var animator=sample.GetComponent<Animator>();
        animator.enabled=false;
        var controller=(AnimatorController)bridge.animator.runtimeAnimatorController;
        var states=controller.layers[0].stateMachine.states.Select(s=>s.state).ToArray();
        foreach(var name in new[]{"Walk","Crouch","CrouchWalk","StandUp"})
        {
            var state=states.Single(s=>s.name==name);
            var old=(AnimationClip)state.motion;
            var original=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UnityPackage/Animations/"+name+".fbx")
                .OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview"));
            foreach(var clip in new[]{old,original})
            {
                clip.SampleAnimation(sample,clip.length*.5f);
                var rig=sample.transform.Find("MC_Rig/Root");
                var hip=rig.Find("UpperLeg_L");
                var knee=hip.Find("LowerLeg_L");
                var chest=rig.Find("Body");
                var head=chest.Find("Head");
                Debug.Log("STANCE "+name+" "+AssetDatabase.GetAssetPath(clip)+" knee="+sample.transform.InverseTransformVector(knee.position-hip.position).ToString("F3")+" neck="+sample.transform.InverseTransformVector(head.position-chest.position).ToString("F3"));
            }
            if(name!="Walk"){
                if(name=="Crouch"){
                    state.motion=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UnityPackage/Animations/CrouchWalk.fbx")
                        .OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview"));
                    state.speed=0f;
                    state.cycleOffset=.5f;
                }else state.motion=original;
                EditorUtility.SetDirty(state);
            }
        }
        Object.DestroyImmediate(sample);
        AssetDatabase.SaveAssets();
    }
}
