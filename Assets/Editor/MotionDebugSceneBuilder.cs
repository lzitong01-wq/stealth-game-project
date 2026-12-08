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
    /// 动作调试场景：空地板 + 少量掩体 + 现有角色系统 + test 同款斜俯视相机。
    /// 用于测走/跑/蹲/翻滚/翻越，不带敌人。
    /// </summary>
    public static class MotionDebugSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MotionDebug.unity";
        const string MaterialFolder = "Assets/Materials/MotionDebug";
        const string FlagRelative = "Temp/rebuild-motion-debug.txt";

        static readonly Vector3 Spawn = new Vector3(0f, 0.02f, 0f);

        [MenuItem("Tools/Stealth Prototype/Build Motion Debug Scene")]
        public static void BuildFromMenu()
        {
            Build();
        }

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MotionDebug] 编辑器正在播放，跳过场景生成。");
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

            Material floorMat = GetMaterial("DebugFloor", new Color(0.32f, 0.36f, 0.4f));
            Material wallMat = GetMaterial("DebugWall", new Color(0.7f, 0.72f, 0.68f));
            Material highMat = GetMaterial("DebugHighCover", new Color(0.35f, 0.4f, 0.48f));
            Material lowMat = GetMaterial("DebugLowCover", new Color(0.5f, 0.36f, 0.22f));
            Material playerMat = GetMaterial("DebugPlayer", new Color(0.18f, 0.42f, 0.95f));
            Material markerMat = GetMaterial("DebugMarker", new Color(0.25f, 0.9f, 1f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("MotionDebugRoot");
            var level = new GameObject("Level");
            var characters = new GameObject("Characters");
            level.transform.SetParent(root.transform, false);
            characters.transform.SetParent(root.transform, false);

            // 开阔地板，方便测移动与翻滚
            CreateBox("Ground", level.transform, new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 30f), floorMat, 0, true);
            CreateBox("Wall_North", level.transform, new Vector3(0f, 1.3f, 15.1f), new Vector3(30.4f, 2.6f, 0.4f), wallMat, obstacleLayer, true);
            CreateBox("Wall_South", level.transform, new Vector3(0f, 1.3f, -15.1f), new Vector3(30.4f, 2.6f, 0.4f), wallMat, obstacleLayer, true);
            CreateBox("Wall_East", level.transform, new Vector3(15.1f, 1.3f, 0f), new Vector3(0.4f, 2.6f, 30f), wallMat, obstacleLayer, true);
            CreateBox("Wall_West", level.transform, new Vector3(-15.1f, 1.3f, 0f), new Vector3(0.4f, 2.6f, 30f), wallMat, obstacleLayer, true);

            // 高掩体：贴墙侧翻
            CreateBox("HighCover", level.transform, new Vector3(4f, 1.5f, 2f), new Vector3(0.45f, 3f, 4f), highMat, obstacleLayer, true);
            // 矮柜台：蹲下 E 翻越
            GameObject low = CreateBox("LowCounter", level.transform, new Vector3(-3f, 0.55f, 1.5f), new Vector3(2.3f, 1.1f, 0.95f), lowMat, obstacleLayer, true);
            low.AddComponent<VaultCover>();

            Label(level.transform, "WASD移动 Shift跑 Ctrl蹲 Space滚 E翻越", new Vector3(0f, 2.2f, -4f));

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
            sun.intensity = 0.9f;
            sun.color = new Color(0.85f, 0.9f, 1f);
            sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(58f, -28f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.42f, 0.48f);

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
            Debug.Log($"[MotionDebug] 已生成场景：{ScenePath}（动作调试用，含高掩体/矮柜台）");
        }

        static void Label(Transform parent, string text, Vector3 position)
        {
            var go = new GameObject("Hint");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
            TextMesh mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.characterSize = 0.1f;
            mesh.fontSize = 48;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = new Color(0.95f, 0.95f, 0.9f);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
                mesh.font = font;
            go.AddComponent<BillboardText>();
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
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, FlagRelative);
    }

    [InitializeOnLoad]
    static class MotionDebugBuildOnce
    {
        static MotionDebugBuildOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                string flag = MotionDebugSceneBuilder.FlagFullPath;
                if (!File.Exists(flag))
                    return;
                File.Delete(flag);
                MotionDebugSceneBuilder.Build();
            };
        }
    }
}
