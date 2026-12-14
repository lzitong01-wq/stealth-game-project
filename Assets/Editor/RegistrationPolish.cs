using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using StealthDemo;
using StealthPrototype;
using StealthPrototype.Items;
using Object = UnityEngine.Object;

public static class RegistrationPolish
{
    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        var bridge = Object.FindObjectOfType<PlayerAnimatorBridge>();
        var model = bridge.animator.transform;
        if (bridge.visualRoot == model)
        {
            var pivot = new GameObject("VoxelVisual Pivot").transform;
            pivot.SetParent(bridge.transform, false);
            pivot.localPosition = Vector3.up * bridge.hipHeight;
            PrefabUtility.UnpackPrefabInstance(bridge.gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            model.SetParent(pivot, true);
            model.localRotation = Quaternion.Euler(0,180,0);
            bridge.visualRoot = pivot;
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach(var r in renderers) bounds.Encapsulate(r.bounds);
            float factor = 1.95f / bounds.size.y;
            model.localScale *= factor;
            model.localPosition += Vector3.up * (bridge.transform.position.y - renderers.Min(r=>r.bounds.min.y));
            Debug.Log("REG visual height "+bounds.size.y+" -> "+(bounds.size.y*factor));
        }
        var controller=(AnimatorController)bridge.animator.runtimeAnimatorController;
        foreach(var layer in controller.layers)
        foreach(var child in layer.stateMachine.states)
        {
            var state=child.state;
            var key=state.name=="Idle"?"Walk":state.name;
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Art/UnityPackage/CorrectedStances/"+key+".anim");
            if(!clip)
                clip=AssetDatabase.LoadAllAssetsAtPath("Assets/Art/UnityPackage/Animations/"+key+".fbx").OfType<AnimationClip>().FirstOrDefault(c=>!c.name.StartsWith("__preview"));
            if(clip) {state.motion=clip; EditorUtility.SetDirty(state);}
        }
        foreach(var enemy in Object.FindObjectsOfType<EnemyAgent>())
        {
            bool hearing=enemy.instanceId=="E6" || enemy.instanceId=="E7";
            enemy.profile=AssetDatabase.LoadAssetAtPath<EnemyProfile>("Assets/Settings/Enemies/EnemyType"+(hearing?"1":"2")+".asset");
            if(!enemy.GetComponentInChildren<LowPolyPoseDriver>())
            {
                foreach(var renderer in enemy.GetComponentsInChildren<Renderer>()) {renderer.enabled=false; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);}
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/LowPoly/EnemyVisual.prefab");
                var visual=(GameObject)PrefabUtility.InstantiatePrefab(prefab,enemy.transform);
                enemy.bodyRenderer=visual.GetComponentsInChildren<Renderer>().First(r=>r.name=="Torso");
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(enemy);
        }
        var covers=GameObject.Find("RoomD").GetComponentsInChildren<Collider>().Where(c=>!c.isTrigger && c.bounds.size.y<3 && c.bounds.size.y>.5f && (c.name.Contains("desk") || (c.transform.parent && c.transform.parent.name.Contains("desk")))).ToArray();
        foreach(var c in covers) if(!c.GetComponent<VaultCover>()) c.gameObject.AddComponent<VaultCover>();
        Debug.Log("REG cover colliders "+covers.Length);
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Save failed");
        AssetDatabase.SaveAssets();
    }
    public static void Check()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        SessionState.SetBool("RegistrationCheck",true);
        EditorApplication.isPlaying=true;
    }
    [InitializeOnLoadMethod]
    static void Register(){EditorApplication.update+=CheckWhenReady;}
    static void CheckWhenReady()
    {
        if(!SessionState.GetBool("RegistrationCheck",false) || !EditorApplication.isPlaying || Time.timeSinceLevelLoad<3)return;
        SessionState.SetBool("RegistrationCheck",false);
        try
        {
            var session=Object.FindObjectOfType<OfficeSession>();
            var reader=Object.FindObjectsOfType<RegistrationPoint>().Single(p=>p.gate);
            System.Action<MonoBehaviour> interact = target => {
                if(target==reader.card){
                    bool reached=false;
                    for(int i=0;i<24 && !reached;i++){
                        var offset=Quaternion.Euler(0,i*15,0)*Vector3.forward*1.35f;
                        var feet=target.transform.position+offset; feet.y=1.82f;
                        if(!NavMesh.SamplePosition(feet,out var hit,.5f,NavMesh.AllAreas))continue;
                        if(Physics.CheckCapsule(hit.position+Vector3.up*.4f,hit.position+Vector3.up*1.4f,.31f,~0,QueryTriggerInteraction.Ignore))continue;
                        session.player.Teleport(hit.position,false);
                        reached=session.FindNearestInteractable()==(IOfficeInteractable)target;
                    }
                    if(!reached)throw new Exception("Card unreachable from desk edge");
                }else session.player.Teleport(target.transform.position,false);
                if(session.FindNearestInteractable() != (IOfficeInteractable)target) throw new Exception("Interaction focus "+target.name);
                session.PressInteract();
            };
            interact(reader);
            if(!reader.gate.IsLocked) throw new Exception("Gate opened without card");
            interact(reader.card); interact(reader);
            if(reader.gate.IsLocked)throw new Exception("Reader failed");
            foreach(var item in Object.FindObjectsOfType<ItemPickupProp>())
            {
                session.itemSystem.ResetInventory();
                interact(item);
                if(item.CanUse(session))throw new Exception("Pickup failed "+item.itemId);
            }
            var props=Object.FindObjectsOfType<OfficeProp>();
            interact(props.Single(p=>p.kind==OfficeProp.Kind.Record));
            interact(props.Single(p=>p.kind==OfficeProp.Kind.Exit));
            if(!session.Escaped)throw new Exception("Exit failed");
            session.ResetLevel();
            if(!reader.gate.IsLocked || reader.card.consumed || session.Escaped)throw new Exception("Reset failed");
            foreach(var e in Object.FindObjectsOfType<EnemyAgent>())
            {
                var nav=e.GetComponent<NavMeshAgent>();
                if(!nav.isOnNavMesh || !e.GetComponentInChildren<LowPolyPoseDriver>())throw new Exception(e.name);
                for(int i=0;i<e.waypoints.Length;i++)
                {
                    var path=new NavMeshPath();
                    if(!NavMesh.CalculatePath(e.waypoints[i].transform.position,e.waypoints[(i+1)%e.waypoints.Length].transform.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)throw new Exception("Patrol "+e.name);
                }
            }
            Debug.Log("REG PASS gate pickups record exit reset patrols");
            EditorApplication.Exit(0);
        }
        catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
    }
}
