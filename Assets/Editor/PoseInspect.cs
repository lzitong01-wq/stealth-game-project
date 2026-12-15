using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using StealthDemo;
using StealthPrototype;
using System.Linq;
using Object=UnityEngine.Object;
public static class PoseInspect {
 public static void Repair(){
 var scene=EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
 var bridge=Object.FindObjectOfType<PlayerAnimatorBridge>();
 var extra=bridge.visualRoot.Find("EnemyType1");
 if(extra && extra.GetComponent<EnemyAgent>() && !bridge.animator.transform.IsChildOf(extra))
     Object.DestroyImmediate(extra.gameObject);
 if(Object.FindObjectsOfType<EnemyAgent>().Length!=8)throw new System.Exception("Unexpected enemy count");
 EditorSceneManager.MarkSceneDirty(scene);
 if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Scene save failed");
 Debug.Log("REVIEW removed nested guard");
 }
 public static void Run(){
 EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity"); Sample("edit");
 SessionState.SetBool("InspectPoseNow",true); EditorApplication.isPlaying=true;
 }
 [InitializeOnLoadMethod] static void Setup(){EditorApplication.update+=Tick;}
 static void Tick(){
 if(!SessionState.GetBool("InspectPoseNow",false)||!EditorApplication.isPlaying||Time.frameCount<2)return;
 if(Time.frameCount==2||Time.frameCount%20==0) Sample("play");
 if(Time.realtimeSinceStartup<20 && Time.frameCount<450)return;
 Sample("end");
 var player=Object.FindObjectOfType<PlayerAnimatorBridge>();
 var points=new System.Collections.Generic.List<Vector3>();
 foreach(var skin in player.animator.GetComponentsInChildren<SkinnedMeshRenderer>().Where(x=>x.enabled)){
 points.Add(skin.bounds.min);
 points.Add(skin.bounds.max);
 }
 if(points.Count==0)throw new System.Exception("No visible player mesh");
 var guard=Object.FindObjectsOfType<EnemyAgent>().Single(e=>e.instanceId=="E0");
 var parts=guard.GetComponentInChildren<LowPolyPoseDriver>().GetComponentsInChildren<MeshRenderer>().Where(x=>x.enabled && x.GetComponent<MeshFilter>() && !x.GetComponent<TextMesh>()).ToArray();
 Debug.Log("PLAYHEIGHT player="+(points.Max(v=>v.y)-points.Min(v=>v.y))+" guard="+(parts.Max(x=>x.bounds.max.y)-parts.Min(x=>x.bounds.min.y))+" footOffset="+(points.Min(v=>v.y)-player.transform.position.y));
 var camera=Camera.main;
 var rt=RenderTexture.GetTemporary(960,540,24);
 camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
 var tex=new Texture2D(960,540);tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();
 System.IO.File.WriteAllBytes("Library/PoseActual.png",tex.EncodeToPNG());
 camera.targetTexture=null;RenderTexture.active=null;RenderTexture.ReleaseTemporary(rt);
 SessionState.SetBool("InspectPoseNow",false);EditorApplication.Exit(0);
 }
 static void Sample(string label){
 var b=Object.FindObjectOfType<PlayerAnimatorBridge>(); if(!b)return;
 var t=b.animator.transform;var bones=t.GetComponentsInChildren<Transform>();
 var h=bones.FirstOrDefault(x=>x.name=="Head");var k=bones.FirstOrDefault(x=>x.name=="LowerLeg_L");
 var p=b.GetComponentInParent<PrototypePlayerController>();
 var near=Object.FindObjectsOfType<EnemyAgent>().OrderBy(e=>Vector3.Distance(p.transform.position,e.transform.position)).First();
 if(label=="edit" || label=="end"){
 Debug.Log("INS enemies "+string.Join(" | ",Object.FindObjectsOfType<EnemyAgent>().Select(e=>e.instanceId+"="+AnimationUtility.CalculateTransformPath(e.transform,null))));
 Debug.Log("INS visual "+string.Join(" | ",t.GetComponentsInChildren<Renderer>().Where(x=>x.enabled).Select(x=>x.name+":"+x.bounds.size.ToString("F2"))));
 }
 Debug.Log("POSE "+label+" frame="+Time.frameCount+" hp="+p.Health+" dead="+p.IsDead+" head-knee="+(h.position-k.position)+" model="+t.eulerAngles+" nearest="+near.instanceId+" dist="+Vector3.Distance(p.transform.position,near.transform.position)+" anim="+(Application.isPlaying?string.Join(",",b.animator.GetCurrentAnimatorClipInfo(0).Select(c=>c.clip.name)):"edit"));
 }
}
