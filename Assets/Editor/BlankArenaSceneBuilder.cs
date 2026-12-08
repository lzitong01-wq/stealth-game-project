using System.IO;
using StealthDemo;
using StealthPrototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StealthPrototype.EditorTools
{
    /// <summary>
    /// 从零搭一张空白 2.5D 场景：地面 + 可操控玩家 + 与 EnemyTest_Office 同款斜俯视相机。
    /// </summary>
    public static class BlankArenaSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/BlankArena.unity";
        const string MaterialFolder = "Assets/Materials/Arena";
        const string FlagPathRelative = "Temp/rebuild-blank-arena.txt";

        static readonly Vector3 Spawn = new Vector3(0f, 0.02f, 0f);

        [MenuItem("Tools/Stealth Prototype/Build Blank Arena Scene")]
        public static void BuildFromMenu()
        {
            Build();
        }

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[BlankArena] 编辑器正在播放，跳过场景生成。");
                return;
            }

            EnsureFolder("Assets/Materials");
            EnsureFolder(MaterialFolder);
            EnsureFolder("Assets/Scenes");

            Scene active = EditorSceneManager.GetActiveScene();
            if (active.isDirty)
                EditorSceneManager.SaveScene(active);

            if (active.path == ScenePath)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.LoadAssetAtPath<Object>(ScenePath) != null)
                AssetDatabase.DeleteAsset(ScenePath);

            int playerLayer = StealthLayers.PlayerIndex;
            int obstacleLayer = StealthLayers.ObstacleIndex;
            int obstacleMask = 1 << obstacleLayer;

            Material floorMat = GetMaterial("ArenaFloor", new Color(0.28f, 0.42f, 0.36f));
            Material wallMat = GetMaterial("ArenaWall", new Color(0.72f, 0.74f, 0.7f));
            Material playerMat = GetMaterial("ArenaPlayer", new Color(0.18f, 0.42f, 0.95f));
            Material markerMat = GetMaterial("ArenaMarker", new Color(0.25f, 0.9f, 1f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("ArenaRoot");
            var level = new GameObject("Level");
            var characters = new GameObject("Characters");
            level.transform.SetParent(root.transform, false);
            characters.transform.SetParent(root.transform, false);

            CreateBox("Ground", level.transform, new Vector3(0f, -0.1f, 0f), new Vector3(24f, 0.2f, 24f), floorMat, 0, true);
            CreateBox("Wall_North", level.transform, new Vector3(0f, 1.3f, 12.1f), new Vector3(24.4f, 2.6f, 0.4f), wallMat, obstacleLayer, true);
            CreateBox("Wall_South", level.transform, new Vector3(0f, 1.3f, -12.1f), new Vector3(24.4f, 2.6f, 0.4f), wallMat, obstacleLayer, true);
            CreateBox("Wall_East", level.transform, new Vector3(12.1f, 1.3f, 0f), new Vector3(0.4f, 2.6f, 24f), wallMat, obstacleLayer, true);
            CreateBox("Wall_West", level.transform, new Vector3(-12.1f, 1.3f, 0f), new Vector3(0.4f, 2.6f, 24f), wallMat, obstacleLayer, true);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.transform.SetParent(root.transform, false);
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4.5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 120f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
            cameraGo.transform.rotation = Quaternion.Euler(35f, 45f, 0f);
            cameraGo.transform.position = Spawn + Vector3.up * 1.05f - cameraGo.transform.forward * 8f;
            cameraGo.AddComponent<AudioListener>();

            StealthFollowCamera follow = cameraGo.AddComponent<StealthFollowCamera>();
            follow.distance = 8f;
            follow.pitch = 35f;
            follow.yaw = 45f;
            follow.lookHeight = 1.05f;
            follow.orthographicSize = 4.5f;
            follow.followSharpness = 10f;

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(root.transform, false);
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.85f;
            sun.color = new Color(0.85f, 0.9f, 1f);
            sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(58f, -28f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.4f, 0.46f);

            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(characters.transform, false);
            playerGo.transform.position = Spawn;
            playerGo.layer = playerLayer;
            try { playerGo.tag = "Player"; } catch (UnityException) { }

            CharacterController controller = playerGo.AddComponent<CharacterController>();
            controller.radius = 0.32f;
            controller.height = 1.8f;
            controller.center = new Vector3(0f, 0.9f, 0f);

            PrototypePlayerController player = playerGo.AddComponent<PrototypePlayerController>();
            player.maxHealth = 3f;
            player.sprintSpeed = 6.5f;
            player.viewCamera = camera;
            player.obstacleMask = obstacleMask;
            player.hitsToDie = 0;

            playerGo.AddComponent<PrototypeSenseAdapter>();
            playerGo.AddComponent<PlayerMotionBridge>();
            playerGo.AddComponent<PlayerHealthBar>().player = player;

            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Body";
            capsule.transform.SetParent(playerGo.transform, false);
            capsule.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            capsule.transform.localScale = new Vector3(0.64f, 0.9f, 0.64f);
            capsule.layer = playerLayer;
            Object.DestroyImmediate(capsule.GetComponent<Collider>());
            capsule.GetComponent<Renderer>().sharedMaterial = playerMat;

            GameObject vision = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            vision.name = "VisionMarker";
            vision.transform.SetParent(playerGo.transform, false);
            vision.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            vision.transform.localScale = Vector3.one * 0.12f;
            vision.layer = 2;
            Object.DestroyImmediate(vision.GetComponent<Collider>());
            vision.GetComponent<Renderer>().sharedMaterial = markerMat;

            player.body = capsule.transform;
            player.visionMarker = vision.transform;
            player.ApplyStance();

            AttachVisual(playerGo.transform, "Assets/Prefabs/LowPoly/PlayerVisual.prefab");

            follow.target = player.transform;
            follow.Snap();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddBuildScene(ScenePath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log($"[BlankArena] 已生成场景：{ScenePath}（正交斜俯视 pitch=35 yaw=45 size=4.5）");
        }

        static void AttachVisual(Transform owner, string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || owner.Find("Visual") != null)
                return;
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, owner);
            visual.name = "Visual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            Transform body = owner.Find("Body");
            if (body != null)
            {
                Renderer renderer = body.GetComponent<Renderer>();
                if (renderer != null)
                    renderer.enabled = false;
            }
        }

        static GameObject CreateBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material, int layer, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            go.layer = layer;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static Material GetMaterial(string name, Color color)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Standard");
                material = new Material(shader != null ? shader : Shader.Find("Diffuse"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void AddBuildScene(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == path)
                    return;
            }

            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
                return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string folderName = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        public static string FlagFullPath =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, FlagPathRelative);
    }

    [InitializeOnLoad]
    static class BlankArenaBuildOnce
    {
        static BlankArenaBuildOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                string flag = BlankArenaSceneBuilder.FlagFullPath;
                if (!File.Exists(flag))
                    return;
                File.Delete(flag);
                BlankArenaSceneBuilder.Build();
            };
        }
    }
}
