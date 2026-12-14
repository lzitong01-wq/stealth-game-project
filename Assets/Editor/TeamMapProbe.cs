using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using System.IO;
using System.Text;
public static class TeamMapProbe {
 public static void Inspect(){
 var scene=EditorSceneManager.OpenScene("Assets/Scenes/Level1Team.unity");
 var sb=new StringBuilder();
 foreach(var root in scene.GetRootGameObjects()) foreach(var t in root.GetComponentsInChildren<Transform>(true)){
 if(t.parent!=null && t.parent.parent!=null && t.parent.parent.parent!=null && !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))continue;
 sb.AppendLine(t.name+" "+t.position.ToString("F1")+" parent "+(t.parent?t.parent.name:"-"));
 }
 var nav=NavMesh.CalculateTriangulation();
 sb.AppendLine("vertices "+nav.vertices.Length);
 foreach(var p in nav.vertices)sb.AppendLine("nav "+p.ToString("F1"));
 File.WriteAllText("Library/TeamMapProbe.txt",sb.ToString());
 }
}
