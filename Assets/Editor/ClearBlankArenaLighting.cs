using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    /// <summary>
    /// 清空 BlankArena 烘焙数据，强制 Progressive CPU，并可选立即重烘。
    /// </summary>
    public static class ClearBlankArenaLighting
    {
        const string ScenePath = "Assets/Scenes/BlankArena.unity";
        const string LightingSettingsPath = "Assets/Scenes/New Lighting Settings.lighting";
        const string FlagPath = "Temp/request-fix-lighting.flag";

        [InitializeOnLoadMethod]
        static void WatchFlag()
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(FlagPath))
                    Execute(bake: true, showDialog: false);
            };
            EditorApplication.update += PollFlag;
        }

        static double _nextPoll;
        static void PollFlag()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll)
                return;
            _nextPoll = EditorApplication.timeSinceStartup + 1.5;
            if (!File.Exists(FlagPath))
                return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            Execute(bake: true, showDialog: false);
        }

        [MenuItem("Tools/Stealth Prototype/Clear BlankArena Lighting Bake")]
        public static void Run() => Execute(bake: false, showDialog: false);

        [MenuItem("Tools/Stealth Prototype/Fix + Bake BlankArena Lighting")]
        public static void RunAndBake() => Execute(bake: true, showDialog: false);

        public static void Execute(bool bake, bool showDialog)
        {
            try
            {
                if (File.Exists(FlagPath))
                    File.Delete(FlagPath);
            }
            catch
            {
                // ignore lock races
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[ClearBake] 请先退出 Play。");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Iterative/Auto Generate 下脚本无法 Bake，必须 OnDemand
            Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;

            var lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            if (lighting != null)
            {
                var soLight = new SerializedObject(lighting);
                var workflow = soLight.FindProperty("m_GIWorkflowMode");
                if (workflow != null)
                {
                    workflow.intValue = 1; // OnDemand
                    soLight.ApplyModifiedPropertiesWithoutUndo();
                }

                // GPU bake 在本机经常被立刻 Cancel / 0 几何秒退；强制 CPU Progressive
                lighting.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
                lighting.bakedGI = true;
                lighting.realtimeGI = false;
                Lightmapping.lightingSettings = lighting;
                EditorUtility.SetDirty(lighting);
            }

            int resetScale = 0;
            int resetBounds = 0;
            int markedGi = 0;
            var giFlags = StaticEditorFlags.ContributeGI
                          | StaticEditorFlags.BatchingStatic
                          | StaticEditorFlags.OccludeeStatic
                          | StaticEditorFlags.OccluderStatic
                          | StaticEditorFlags.ReflectionProbeStatic;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!Mathf.Approximately(renderer.scaleInLightmap, 1f))
                    {
                        renderer.scaleInLightmap = 1f;
                        resetScale++;
                    }

                    var so = new SerializedObject(renderer);
                    var important = so.FindProperty("m_ImportantGI");
                    if (important != null && important.boolValue)
                    {
                        important.boolValue = false;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }

                    // 环境物体若没开 Contribute GI，却 Receive Lightmaps，会一直黑且 Progressive raw bake=0
                    var go = renderer.gameObject;
                    string n = go.name;
                    bool isDynamic = n.IndexOf("Player", System.StringComparison.OrdinalIgnoreCase) >= 0
                                     || n.IndexOf("Enemy", System.StringComparison.OrdinalIgnoreCase) >= 0
                                     || n.IndexOf("NPC", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isDynamic && go.GetComponent<Light>() == null && go.GetComponent<Camera>() == null)
                    {
                        var cur = GameObjectUtility.GetStaticEditorFlags(go);
                        if ((cur & StaticEditorFlags.ContributeGI) == 0)
                        {
                            GameObjectUtility.SetStaticEditorFlags(go, giFlags);
                            markedGi++;
                        }

                        // 无 UV2 时 Lightmaps 会空烘；先用 LightProbes 保证实时光/环境光可见
                        renderer.receiveGI = ReceiveGI.LightProbes;
                    }
                }

                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    var so = new SerializedObject(light);
                    var bounds = so.FindProperty("m_BoundingSphereOverride");
                    var use = so.FindProperty("m_UseBoundingSphereOverride");
                    if (bounds != null)
                    {
                        bounds.vector4Value = Vector4.zero;
                        resetBounds++;
                    }
                    if (use != null)
                        use.boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 清空坏的 LightingData，避免“只有某张桌子亮、其余黑”
            Lightmapping.Clear();
            Lightmapping.ClearLightingDataAsset();
            Lightmapping.lightingDataAsset = null;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[ClearBake] BlankArena 已清空。ScaleInLightmap重置={resetScale}, BoundingSphere复位={resetBounds}, 补ContributeGI={markedGi}, backend=ProgressiveCPU, bake={bake}");

            if (bake)
            {
                Lightmapping.bakeCompleted -= OnBakeCompleted;
                Lightmapping.bakeCompleted += OnBakeCompleted;
                if (!Lightmapping.BakeAsync())
                {
                    Debug.LogWarning("[ClearBake] BakeAsync 未能启动，尝试同步 Bake。");
                    Lightmapping.Bake();
                    OnBakeCompleted();
                }
                else
                {
                    Debug.Log("[ClearBake] 已开始 Progressive CPU 异步烘焙…");
                }
            }

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Clear BlankArena Bake",
                    bake
                        ? "已清空并启动 Progressive CPU 烘焙。请等 Lighting 窗口完成。"
                        : "已清空烘焙、复位灯光 BoundingSphere，并强制 Progressive CPU。\n可再点 Fix + Bake，或手动 Generate Lighting。",
                    "OK");
            }
        }

        static void OnBakeCompleted()
        {
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[ClearBake] 烘焙完成 isRunning={Lightmapping.isRunning} lightingData={(Lightmapping.lightingDataAsset != null ? Lightmapping.lightingDataAsset.name : "null")}");
        }
    }
}
