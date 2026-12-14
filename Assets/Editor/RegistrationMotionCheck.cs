using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using StealthDemo;
using StealthPrototype;
using System.Linq;
using Object=UnityEngine.Object;
public static class RegistrationMotionCheck {
 static Vector3 start;
 static float since;
 static int phase;
 static bool rolled;
 public static void Run(){
 EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
 SessionState.SetBool("RegistrationMotionQA",true);
 EditorApplication.isPlaying=true;
 }
 [InitializeOnLoadMethod] static void Register(){EditorApplication.update+=Tick;}
 static void Tick(){
 if(!SessionState.GetBool("RegistrationMotionQA",false)||!EditorApplication.isPlaying||Time.frameCount<4)return;
 try {
 var p=Object.FindObjectOfType<PrototypePlayerController>();
 var b=p.GetComponent<PlayerAnimatorBridge>();
 if(phase==0){
 Time.timeScale=1f;
 foreach(var guard in Object.FindObjectsOfType<EnemyAgent>())guard.enabled=false;
 var head=b.animator.GetComponentsInChildren<Renderer>().First(x=>x.name=="Head");
 var leg=b.animator.GetComponentsInChildren<Renderer>().First(x=>x.name=="LowerLeg_L");
 if(head.bounds.center.y<=leg.bounds.center.y+.25f)throw new System.Exception("Standing pose sideways");
 Debug.Log("REVIEW upright head above shin "+(head.bounds.center.y-leg.bounds.center.y));
 start=p.transform.position;b.EditorQueueRoll();phase++;since=Time.time;return;
 }
 if(phase==1){
 rolled |= b.State==PlayerMotion.MotionState.Roll;
 if(Time.time-since<1.3f)return;
 if(!rolled||Vector3.Distance(start,p.transform.position)<.4f)throw new System.Exception("Roll displacement failed");
 Debug.Log("REVIEW roll displacement "+Vector3.Distance(start,p.transform.position));
 foreach(var cover in Object.FindObjectsOfType<VaultCover>()){
 var c=cover.GetComponent<Collider>();if(!c)continue;
 foreach(var dir in new[]{Vector3.forward,Vector3.back,Vector3.left,Vector3.right}){
 var bounds=c.bounds;
 var test=bounds.center-dir*(Mathf.Abs(dir.x)*bounds.extents.x+Mathf.Abs(dir.z)*bounds.extents.z+.7f);
 test.y=2.3f;
 if(!NavMesh.SamplePosition(test,out var nav,.8f,NavMesh.AllAreas))continue;
 p.Teleport(nav.position,true);p.transform.rotation=Quaternion.LookRotation(dir);Physics.SyncTransforms();
 start=p.transform.position;
 if(!p.TryBeginVault())continue;
 phase++;since=Time.time;return;
 }}
 throw new System.Exception("No vault launch: "+p.VaultDebug);
 }
 if(phase==2){
 if(Time.time-since<2)return;
 if(p.IsVaulting||Vector3.Distance(start,p.transform.position)<1f)throw new System.Exception("Vault landing failed");
 Debug.Log("REVIEW vault crossed "+Vector3.Distance(start,p.transform.position));
 for(int i=0;i<10&&!p.IsDead;i++)p.ReceiveHit(new StealthHitInfo());
 if(!p.IsDead)throw new System.Exception("Death failed");
 phase++;since=Time.time;return;
 }
 if(Time.time-since<.5f)return;
 Object.FindObjectOfType<OfficeSession>().ResetLevel();
 if(p.IsDead||p.Health<=0)throw new System.Exception("Respawn failed");
 Debug.Log("REVIEW death and respawn passed");End(0);
 }catch(System.Exception ex){Debug.LogException(ex);End(1);}
 }
 static void End(int code){SessionState.SetBool("RegistrationMotionQA",false);EditorApplication.Exit(code);}
}
