using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using StealthDemo;
using StealthPrototype;
using StealthPrototype.Items;
using Object = UnityEngine.Object;

public static class RegistrationScale
{
    static Bounds Measure(Transform visual)
    {
        var parts = visual.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        var bounds = parts[0].bounds;
        foreach (var part in parts) bounds.Encapsulate(part.bounds);
        return bounds;
    }

    static void Fit(Transform visual, float floor)
    {
        visual.localScale *= 1.72f / Measure(visual).size.y;
        visual.position += Vector3.up * (floor - Measure(visual).min.y);
        PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
        Debug.Log("REG_HEIGHT " + visual.name + " " + Measure(visual).size.y);
    }

    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
        var session = Object.FindObjectOfType<OfficeSession>();
        var player = session.player;
        var bridge = player.GetComponent<PlayerAnimatorBridge>();
        Fit(bridge.animator.transform, player.transform.position.y);
        player.standHeight = 1.72f;
        foreach (var enemy in Object.FindObjectsOfType<EnemyAgent>())
            Fit(enemy.GetComponentInChildren<LowPolyPoseDriver>().transform, enemy.transform.position.y);

        var inventory = session.GetComponent<ItemSystemController>();
        if (!inventory) inventory = session.gameObject.AddComponent<ItemSystemController>();
        inventory.startingItems.Clear();
        inventory.session = session;
        inventory.player = player;
        session.itemSystem = inventory;

        var key = Object.FindObjectsOfType<OfficeProp>().Single(p => p.kind == OfficeProp.Kind.Key);
        var desk = GameObject.Find("RoomH").GetComponentsInChildren<Transform>().First(t => t.name == "asset_workstation_baked");
        var mesh = Measure(desk);
        // Place the card on a horizontal desk surface close to a walkable edge.
        float best = float.MaxValue;
        Vector3 bestPoint = key.transform.position;
        for(float x=mesh.min.x+.15f;x<mesh.max.x;x+=.2f)
        for(float z=mesh.min.z+.15f;z<mesh.max.z;z+=.2f)
        {
            if(!Physics.Raycast(new Vector3(x,mesh.max.y+1,z),Vector3.down,out var hit,mesh.size.y+1,~0,QueryTriggerInteraction.Ignore))continue;
            if(!hit.transform.IsChildOf(desk)||hit.normal.y<.9f)continue;
            if(!NavMesh.SamplePosition(new Vector3(x,desk.position.y,z),out var nav,3,NavMesh.AllAreas))continue;
            float distance=Vector3.Distance(hit.point,nav.position);
            if(distance>1.65f||hit.point.y-nav.position.y<.5f||distance>=best)continue;
            best=distance;
            bestPoint=hit.point+Vector3.up*.055f;
        }
        key.transform.position=bestPoint;
        Debug.Log("REG_CARD reach="+best+" pos="+bestPoint);
        if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Scene save failed");
    }
}
