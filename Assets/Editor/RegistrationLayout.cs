using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.AI;
using StealthPrototype;
using StealthPrototype.Items;
using Object=UnityEngine.Object;

public static class RegistrationLayout
{
    public static void ApplyPickupCubes()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        var items=Object.FindObjectsOfType<ItemPickupProp>().Select(p=>p.transform)
            .Concat(Object.FindObjectsOfType<OfficeProp>().Where(p=>p.kind==OfficeProp.Kind.Key || p.kind==OfficeProp.Kind.Record).Select(p=>p.transform)).ToArray();
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mesh=cube.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(cube);
        foreach(var item in items){
            var filter=item.GetComponent<MeshFilter>();
            var bottom=item.GetComponent<Renderer>().bounds.min.y;
            filter.sharedMesh=mesh;
            item.localScale=Vector3.one*.40f;
            item.position+=Vector3.up*(bottom-item.GetComponent<Renderer>().bounds.min.y);
            var col=item.GetComponent<Collider>();
            if(!(col is BoxCollider)){
                Object.DestroyImmediate(col);
                item.gameObject.AddComponent<BoxCollider>().isTrigger=true;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Save failed");
        Debug.Log("Pickup cubes saved: "+items.Length);
    }
    public static void ApplyFacingAndPrompt()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        var session=Object.FindObjectOfType<OfficeSession>();
        var model=session.player.GetComponent<StealthDemo.PlayerAnimatorBridge>().animator.transform;
        model.localRotation=Quaternion.identity;
        PrefabUtility.RecordPrefabInstancePropertyModifications(model);
        var prompt=session.GetComponent<RegistrationActionPrompt>() ?? session.gameObject.AddComponent<RegistrationActionPrompt>();
        prompt.session=session;
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
    }
    public static void Apply()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        var player=Object.FindObjectOfType<PrototypePlayerController>();
        var cam=player.viewCamera ? player.viewCamera : Camera.main;
        player.viewCamera=cam;
        var follow=cam.GetComponent<StealthFollowCamera>();
        if(!follow) follow=cam.gameObject.AddComponent<StealthFollowCamera>();
        follow.target=player.transform;
        follow.pitch=32; follow.yaw=45; follow.distance=31; follow.orthographicSize=12;
        cam.orthographic=true; cam.orthographicSize=follow.orthographicSize;
        var rotation=Quaternion.Euler(follow.pitch,follow.yaw,0);
        cam.transform.SetPositionAndRotation(player.transform.position+Vector3.up*follow.lookHeight-rotation*Vector3.forward*follow.distance,rotation);
        var card=Object.FindObjectsOfType<OfficeProp>().Single(p=>p.kind==OfficeProp.Kind.Key);
        var desk=GameObject.Find("RoomH").GetComponentsInChildren<Transform>().Single(t=>t.name=="asset_workstation_baked");
        var position=desk.GetComponentsInChildren<Renderer>().Select(x=>x.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
        // Use the mesh surface so placement also works on desks with simplified physics colliders.
        var temp=desk.GetComponentsInChildren<MeshFilter>().Where(m=>m.sharedMesh).Select(m=>{
            var c=m.gameObject.AddComponent<MeshCollider>();c.sharedMesh=m.sharedMesh;return c;
        }).ToArray();
        Physics.SyncTransforms();
        var best=float.MaxValue;Vector3 top=default,approach=default;
        for(float x=position.min.x+.15f;x<position.max.x;x+=.12f)
        for(float z=position.min.z+.15f;z<position.max.z;z+=.12f){
            var ray=new Ray(new Vector3(x,position.max.y+1,z),Vector3.down);
            RaycastHit nearest=default;float depth=float.PositiveInfinity;
            foreach(var c in temp)if(c.Raycast(ray,out var hit,position.size.y+2)&&hit.distance<depth){nearest=hit;depth=hit.distance;}
            if(float.IsInfinity(depth)||nearest.normal.y<.9f)continue;
            var basePoint=new Vector3(x,1.9f,z);
            if(!NavMesh.SamplePosition(basePoint,out var nav,4,NavMesh.AllAreas))continue;
            var height=nearest.point.y-nav.position.y;
            if(height<.65f||height>3.0f)continue;
            float cost=Vector3.Distance(nav.position,basePoint)+Mathf.Abs(height-1.8f);
            if(cost>=best)continue;
            for(int i=0;i<24;i++){
                var edge=basePoint+Quaternion.Euler(0,15*i,0)*Vector3.forward*1.35f;
                if(!NavMesh.SamplePosition(edge,out var spot,.5f,NavMesh.AllAreas))continue;
                if(Physics.CheckCapsule(spot.position+Vector3.up*.4f,spot.position+Vector3.up*1.4f,.31f,~0,QueryTriggerInteraction.Ignore))continue;
                if(Vector3.Distance(spot.position+Vector3.up*player.standHeight*.75f,nearest.point+Vector3.up*.05f)>=OfficeSession.InteractRange)continue;
                top=nearest.point;approach=spot.position;best=cost;break;
            }
        }
        foreach(var c in temp)Object.DestroyImmediate(c);
        if(best==float.MaxValue)throw new Exception("No reachable desk surface");
        card.transform.position=top+Vector3.up*.05f;
        Debug.Log("LAYOUT card "+card.transform.position+" approach "+approach);
        var note=Object.FindObjectsOfType<RegistrationPoint>().Single(n=>n.name=="查看前室纸条");
        note.message="刷卡会响。前室的巡听员会循声过来。";
        var cooler=GameObject.Find("RoomC").GetComponentsInChildren<Transform>().First(t=>t.name=="asset_cooler_baked");
        var leak=GameObject.Find("饮水机漏水提示");
        if(!leak){leak=new GameObject("饮水机漏水提示");leak.transform.SetParent(cooler);}
        leak.transform.position=new Vector3(-13.6f,2.9f,9.0f);
        var hint=leak.GetComponent<RegistrationPoint>()??leak.AddComponent<RegistrationPoint>();
        hint.label="查看饮水机"; hint.message="地上有一小滩水。饮水机又漏了。";
        // A few furniture meshes are purely decorative. Supply physical surfaces where missing.
        int added=0;
        foreach(var room in new[]{"RoomC","RoomD","RoomE","RoomF","RoomG","RoomH","DataRoom"})
        foreach(Transform part in GameObject.Find(room).transform){
            if(!System.Text.RegularExpressions.Regex.IsMatch(part.name,"desk|cabinet|workstation|table|sofa|copier",System.Text.RegularExpressions.RegexOptions.IgnoreCase))continue;
            if(part.GetComponentsInChildren<Collider>().Any(c=>c.enabled&&!c.isTrigger))continue;
            foreach(var m in part.GetComponentsInChildren<MeshFilter>()){
                if(!m.sharedMesh)continue;
                var c=m.gameObject.AddComponent<MeshCollider>();c.sharedMesh=m.sharedMesh;
                m.gameObject.layer=StealthLayers.ObstacleIndex;added++;
            }
        }
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Save failed");
        Debug.Log("LAYOUT camera saved, furniture colliders added="+added);
    }
}
