using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using StealthPrototype;
using StealthPrototype.Items;
using Object = UnityEngine.Object;

public static class TeamRegistration
{
    const string Scene = "Assets/Scenes/Level1Team.unity";
    static Transform root;
    static Vector3 spawn;
    static Vector3 Walk(float x, float z)
    {
        if (!NavMesh.SamplePosition(new Vector3(x, 2.3f, z), out var hit, 5f, NavMesh.AllAreas))
            throw new Exception("No navigation at " + x + ", " + z);
        return hit.position;
    }
    static void Reach(Vector3 a, Vector3 b)
    {
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a,b,NavMesh.AllAreas,path) || path.status != NavMeshPathStatus.PathComplete)
            throw new Exception("Disconnected navigation: " + a + " to " + b);
    }
    static GameObject Prop(string label,float x,float z, Vector3 size,string mat,PrimitiveType shape=PrimitiveType.Cube)
    {
        var pos=Walk(x,z);
        Reach(spawn,pos);
        var obj=GameObject.CreatePrimitive(shape);
        obj.name=label;
        obj.transform.SetParent(root);
        obj.transform.position=pos+Vector3.up*0.55f;
        obj.transform.localScale=size;
        obj.GetComponent<Collider>().isTrigger=true;
        obj.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(mat);
        return obj;
    }
    const string Paper="Assets/Settings/Story/Pickup_Note.mat";
    const string Badge="Assets/Settings/Story/Pickup_Badge.mat";
    static void Pickup(string id,string label,float x,float z)
    {
        bool cup=id=="bait";
        var go=Prop(label,x,z,cup?new Vector3(.32f,.23f,.32f):new Vector3(.43f,.12f,.28f),
            id=="san_patch"?"Assets/Materials/Office/Pickups/Pickup_SanPatch.mat":cup?Paper:Badge,cup?PrimitiveType.Cylinder:PrimitiveType.Cube);
        var p=go.AddComponent<ItemPickupProp>();
        p.itemId=id;
        p.quantity=1;
        p.promptLabel="拾取"+label;
        p.showRulePopupOnFirstPickup=false;
    }
    static RegistrationPoint Note(string label,string message,float x,float z)
    {
        var p=Prop(label,x,z,new Vector3(.7f,.42f,.12f),Paper).AddComponent<RegistrationPoint>();
        p.label=label;
        p.message=message;
        return p;
    }
    static void Guard(int index,params float[] coords)
    {
        int type=index<6?1:2;
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/EnemyType"+type+".prefab");
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root);
        obj.name="E"+index;
        var agent=obj.GetComponent<EnemyAgent>();
        agent.instanceId=obj.name;
        agent.profile=AssetDatabase.LoadAssetAtPath<EnemyProfile>("Assets/Settings/Enemies/EnemyType"+type+".asset");
        var points=new PatrolWaypoint[coords.Length/2];
        for(int i=0;i<points.Length;i++)
        {
            var wp=new GameObject(obj.name+" 巡逻点 "+(i+1));
            wp.transform.SetParent(root);
            wp.transform.position=Walk(coords[2*i],coords[2*i+1]);
            points[i]=wp.AddComponent<PatrolWaypoint>();
        }
        for(int i=0;i<points.Length;i++) Reach(points[i].transform.position,points[(i+1)%points.Length].transform.position);
        agent.waypoints=points;
        obj.transform.position=points[0].transform.position;
        obj.transform.forward=points.Length>1?(points[1].transform.position-obj.transform.position).normalized:Vector3.right;
    }
    public static void Configure()
    {
        var scene=EditorSceneManager.OpenScene(Scene);
        if(GameObject.Find("行政补登记"))throw new Exception("Scene already configured");
        root=new GameObject("行政补登记").transform;
        var player=Object.FindObjectOfType<PrototypePlayerController>();
        spawn=Walk(player.transform.position.x,player.transform.position.z);
        foreach(var e in Object.FindObjectsOfType<EnemyAgent>()) Object.DestroyImmediate(e.gameObject);
        var followCam=Object.FindObjectsOfType<Camera>().First(c=>c.transform.parent);
        foreach(var cam in Object.FindObjectsOfType<Camera>()) if(cam!=followCam)cam.gameObject.SetActive(false);
        followCam.tag="MainCamera";
        player.viewCamera=followCam;
        var session=root.gameObject.AddComponent<OfficeSession>();
        session.player=player;
        Guard(0,-13,1,-3,1);
        Guard(1,7,4,33,4);
        Guard(2,39,-5,39,17);
        Guard(3,68,4);
        Guard(4,5,28,18,28,18,40,5,40);
        Guard(5,34,26,34,47);
        Guard(6,53,30,79,30);
        Guard(7,54,64,78,64);
        Pickup("bait","水杯",-12,4); Pickup("bait","水杯",-13,8);
        Pickup("bait","水杯",18,2); Pickup("bait","水杯",40,47);
        Pickup("bait","水杯",69,28); Pickup("bait","水杯",59,59);
        Pickup("talisman","暗杀 U 盘",-10,3); Pickup("talisman","暗杀 U 盘",31,8);
        Pickup("talisman","暗杀 U 盘",60,5); Pickup("talisman","暗杀 U 盘",42,41);
        Pickup("san_patch","精神舒缓贴",-14,7); Pickup("san_patch","精神舒缓贴",8,42);
        Pickup("san_patch","精神舒缓贴",40,49);
        var key=Prop("主管门禁卡",65,2,new Vector3(.55f,.09f,.32f),Badge).AddComponent<OfficeProp>();
        key.kind=OfficeProp.Kind.Key;
        Note("阅读考勤公告","行政通知：请于 9:00 前打卡，逾时请至档案室补登记。",-8,-1);
        Note("查看工位便签","主管把门禁卡留在工作台边。",36,6);
        Note("查看前室纸条","刷卡会响。",59,40);
        var gateSpot=Walk(57,44);
        var gate=Prop("档案室门",gateSpot.x,gateSpot.z,new Vector3(1,3,.3f),Badge);
        Physics.SyncTransforms();
        var origin=gateSpot+Vector3.up;
        if(!Physics.Raycast(origin,Vector3.left,out var left,30,~0,QueryTriggerInteraction.Ignore) ||
            !Physics.Raycast(origin,Vector3.right,out var right,30,~0,QueryTriggerInteraction.Ignore))throw new Exception("Missing archive door jamb");
        gate.transform.position=new Vector3((left.point.x+right.point.x)/2,gateSpot.y+1.5f,gateSpot.z);
        gate.transform.localScale=new Vector3(right.point.x-left.point.x,3,.3f);
        var door=gate.AddComponent<OfficeDoor>();
        var blocker=gate.GetComponent<Collider>();
        blocker.isTrigger=false;
        door.blockers=new[]{blocker};
        door.visuals=new[]{gate.GetComponent<Renderer>()};
        session.branchDoor=door;
        var reader=Note("刷门禁卡","滴。档案室门已打开。",gate.transform.position.x,gateSpot.z-1);
        reader.card=key;
        reader.gate=door;
        var record=Prop("行政补登记记录",72,67,new Vector3(.6f,.08f,.4f),Paper).AddComponent<OfficeProp>();
        record.kind=OfficeProp.Kind.Record;
        var exit=Prop("档案室出口",81,73,new Vector3(1.4f,1.1f,.15f),Badge).AddComponent<OfficeProp>();
        exit.kind=OfficeProp.Kind.Exit;
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Save failed");
        Debug.Log("TEAM CONFIG saved; gate "+gate.transform.position+" width "+gate.transform.localScale.x);
    }
    public static void Preview()
    {
        double opened=EditorApplication.timeSinceStartup;
        EditorApplication.CallbackFunction tick=null;
        tick=()=>{
            if(EditorApplication.timeSinceStartup-opened<6)return;
            EditorApplication.update-=tick;
            EditorSceneManager.OpenScene(Scene);
            EditorApplication.isPlaying=true;
        };
        EditorApplication.update+=tick;
    }
}
