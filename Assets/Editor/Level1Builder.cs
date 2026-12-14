using System.Collections.Generic;
using StealthPrototype;
using StealthPrototype.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 关卡 1「行政补登记」生成器：40x30m、7 个功能区、8 名敌人（6 视觉 + 2 听觉）、
    /// 道具与交互点按策划图布置；家具复用 unity_fbx_ready 美术资产。
    /// </summary>
    public static class Level1Builder
    {
        const string ScenePath = "Assets/Scenes/Level1.unity";
        const string FurnitureDir = "Assets/Art/unity_fbx_ready/Prefabs/";
        const string PlayerPrefab = "Assets/Prefabs/Player/Player_Voxel.prefab";
        const string Enemy1Prefab = "Assets/Prefabs/Enemies/EnemyType1.prefab";
        const string Enemy2Prefab = "Assets/Prefabs/Enemies/EnemyType2.prefab";
        const string Enemy1Profile = "Assets/Settings/Enemies/EnemyType1.asset";
        const string Enemy2Profile = "Assets/Settings/Enemies/EnemyType2.asset";

        static Material floorMat;
        static Material wallMat;
        static Material accentMat;

        [MenuItem("Tools/Stealth Prototype/Build Level1")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateMaterials();
            var level = new GameObject("Level1").transform;

            BuildShell(level);
            BuildPartitions(level);
            BuildFurniture(level);
            var player = BuildPlayer();
            BuildCamera(player);
            BuildEnemies();
            BuildItems();
            BuildInteractables(level);
            BuildSession(player);
            BuildNavMesh(level);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[Level1] SaveScene failed: " + ScenePath);
                return;
            }
            Debug.Log("[Level1] built and saved: " + ScenePath);
        }

        [MenuItem("Tools/Stealth Prototype/Preview Level1")]
        public static void Preview()
        {
            // 启动时 Unity 会先恢复上次场景（可能覆盖 OpenScene 结果），
            // 延迟到恢复流程结束后再打开 Level1 并进入 Play。
            double start = EditorApplication.timeSinceStartup;
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (EditorApplication.timeSinceStartup - start < 6.0)
                    return;
                EditorApplication.update -= tick;
                EditorSceneManager.OpenScene(ScenePath);
                EditorApplication.isPlaying = true;
            };
            EditorApplication.update += tick;
        }

        [MenuItem("Tools/Stealth Prototype/Verify Level1")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("[Verify] serializationMode=" + EditorSettings.serializationMode);
            foreach (var root in scene.GetRootGameObjects())
                Debug.Log("[Verify] root: " + root.name + " pos=" + root.transform.position.ToString("0.00"));
            var agents = Object.FindObjectsOfType<EnemyAgent>();
            Debug.Log("[Verify] EnemyAgent count=" + agents.Length);
            foreach (var a in agents)
                Debug.Log("[Verify] agent " + a.instanceId + " type=" + (a.profile != null ? a.profile.typeId : -1)
                    + " waypoints=" + (a.waypoints != null ? a.waypoints.Length : 0)
                    + " pos=" + a.transform.position.ToString("0.00"));
            var pickups = Object.FindObjectsOfType<ItemPickupProp>();
            Debug.Log("[Verify] pickups=" + pickups.Length);
            foreach (var p in pickups)
                Debug.Log("[Verify] pickup " + p.itemId + " pos=" + p.transform.position.ToString("0.00"));
            var props = Object.FindObjectsOfType<OfficeProp>();
            Debug.Log("[Verify] officeProps=" + props.Length);
            foreach (var p in props)
                Debug.Log("[Verify] prop " + p.kind + " pos=" + p.transform.position.ToString("0.00"));
            var surface = Object.FindObjectOfType<Unity.AI.Navigation.NavMeshSurface>();
            Debug.Log("[Verify] navSurface=" + (surface != null ? "yes" : "no")
                + " data=" + (surface != null && surface.navMeshData != null ? "yes" : "no"));
            var navData = surface != null ? surface.navMeshData : null;
            if (navData != null)
                Debug.Log("[Verify] navBounds=" + navData.sourceBounds.size.ToString("0.0"));
            var player = Object.FindObjectOfType<PrototypePlayerController>();
            Debug.Log("[Verify] player=" + (player != null ? player.transform.position.ToString("0.00") : "missing"));

            // 巡逻点必须在 NavMesh 可走区域，否则敌人会卡住或穿墙
            int bad = 0;
            foreach (var a in agents)
            {
                if (a.waypoints == null) continue;
                foreach (var w in a.waypoints)
                {
                    if (w == null) continue;
                    Vector3 p = w.transform.position;
                    bool on = UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 0.6f, UnityEngine.AI.NavMesh.AllAreas);
                    if (!on || Vector3.Distance(hit.position, p) > 0.6f)
                    {
                        bad++;
                        Debug.LogWarning("[Verify] OFF-NAVMESH " + a.instanceId + " " + w.name + " " + p.ToString("0.0"));
                    }
                }
            }
            Debug.Log("[Verify] waypoints off-navmesh=" + bad);

            // 人物真实高度（Renderer bounds），策划站高 1.8m
            if (player != null)
            {
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (var r in player.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled) continue;
                    minY = Mathf.Min(minY, r.bounds.min.y);
                    maxY = Mathf.Max(maxY, r.bounds.max.y);
                }
                Debug.Log("[Verify] playerBounds minY=" + minY.ToString("0.00") + " maxY=" + maxY.ToString("0.00")
                    + " height=" + (maxY - minY).ToString("0.00"));
            }
            AssetDatabase.ForceReserializeAssets(new[] { ScenePath }, ForceReserializeAssetsOptions.ReserializeAssets);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Verify] done");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        [MenuItem("Tools/Stealth Prototype/Apply Level1 Review Pass")]
        public static void ApplyReviewPass()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var wall = GameObject.Find("P_Office_N").transform;
            wall.position = new Vector3(29f, wall.position.y, 12f);
            wall.localScale = new Vector3(2f, wall.localScale.y, wall.localScale.z);
            var furniture = GameObject.Find("Furniture").transform;
            foreach (Transform t in furniture)
            {
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float height = t.name.Contains("cabinet") ? 1.8f : t.name.Contains("chair") ? 0.84f : t.name.Contains("desk") ? 0.9f : 0f;
                if (height > 0 && b.size.y > 0.01f) t.localScale *= height / b.size.y;
                int obstacle = LayerMask.NameToLayer(StealthLayers.Obstacle);
                if (obstacle >= 0) foreach (var c in t.GetComponentsInChildren<Collider>()) if (!c.isTrigger) c.gameObject.layer = obstacle;
            }
            foreach (var e in Object.FindObjectsOfType<EnemyAgent>())
            {
                var a = AssetDatabase.LoadAssetAtPath<EnemyProfile>(Enemy1Profile);
                var b = AssetDatabase.LoadAssetAtPath<EnemyProfile>(Enemy2Profile);
                var sense = e.instanceId == "E6" || e.instanceId == "E7" ? EnemySenseKind.Hearing : EnemySenseKind.Vision;
                e.profile = a.sense == sense ? a : b;
                PrefabUtility.RecordPrefabInstancePropertyModifications(e);
            }
            Physics.SyncTransforms();
            var surface = Object.FindObjectOfType<Unity.AI.Navigation.NavMeshSurface>();
            var baked = surface.navMeshData;
            surface.BuildNavMesh();
            if (baked != null && AssetDatabase.Contains(baked)) {
                EditorUtility.CopySerialized(surface.navMeshData, baked);
                surface.RemoveData(); surface.navMeshData = baked; surface.AddData(); EditorUtility.SetDirty(baked);
            } else AssetDatabase.CreateAsset(surface.navMeshData, AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/Level1/ReviewNav.asset"));
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.Exception("Level1 save failed");
            AssetDatabase.SaveAssets();
            var cam = new GameObject("Review Camera").AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 18; cam.aspect = 1.5f;
            cam.transform.position = new Vector3(20,48,6); cam.transform.LookAt(new Vector3(20,0,15));
            var rt = new RenderTexture(1500,1000,24); cam.targetTexture = rt; cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1500,1000,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,1500,1000),0,0); tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"../Level1-review.png"), tex.EncodeToPNG());
            RenderTexture.active = old; cam.targetTexture = null; Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }

        static void CreateMaterials()
        {
            floorMat = new Material(Shader.Find("Standard")) { color = new Color(0.72f, 0.42f, 0.42f) };
            wallMat = new Material(Shader.Find("Standard")) { color = new Color(0.82f, 0.82f, 0.80f) };
            accentMat = new Material(Shader.Find("Standard")) { color = new Color(0.55f, 0.62f, 0.68f) };
        }

        // ---------------- shell ----------------
        static void BuildShell(Transform root)
        {
            Box(root, "Floor", new Vector3(20f, -0.1f, 15f), new Vector3(40f, 0.2f, 30f), floorMat, false, false, true);
            Box(root, "Wall_S", new Vector3(20f, 1.5f, -0.15f), new Vector3(40.6f, 3f, 0.3f), wallMat, true);
            Box(root, "Wall_N", new Vector3(20f, 1.5f, 30.15f), new Vector3(40.6f, 3f, 0.3f), wallMat, true);
            Box(root, "Wall_W", new Vector3(-0.15f, 1.5f, 15f), new Vector3(0.3f, 3f, 30.6f), wallMat, true);
            Box(root, "Wall_E", new Vector3(40.15f, 1.5f, 15f), new Vector3(0.3f, 3f, 30.6f), wallMat, true);
        }

        // ---------------- partitions ----------------
        static void BuildPartitions(Transform root)
        {
            // 茶水间 | 会议室（x=10，z 0-20）
            WallX(root, "P_Tea_E_A", 10f, 0f, 5f);
            WallX(root, "P_Tea_E_B", 10f, 7f, 9f);
            WallZ(root, "P_Tea_N_A", 9f, 0f, 4f);
            WallZ(root, "P_Tea_N_B", 9f, 6f, 10f);
            // 会议室
            WallX(root, "P_Meet_E_A", 10f, 10f, 14f);
            WallX(root, "P_Meet_E_B", 10f, 16f, 20f);
            WallZ(root, "P_Meet_N", 20f, 0f, 10f);
            // 打印间
            WallZ(root, "P_Print_S_A", 22f, 10f, 13f);
            WallZ(root, "P_Print_S_B", 22f, 15f, 19f);
            WallX(root, "P_Print_E_A", 19f, 22f, 24f);
            WallX(root, "P_Print_E_B", 19f, 26f, 30f);
            // 档案室
            WallZ(root, "P_File_S_A", 22f, 19f, 22f);
            WallZ(root, "P_File_S_B", 22f, 24f, 30f);
            WallX(root, "P_File_E_A", 30f, 22f, 25f);
            WallX(root, "P_File_E_B", 30f, 27f, 30f);
            // 前室南墙
            WallZ(root, "P_Ante_S", 22f, 30f, 40f);
            // 休息室
            WallZ(root, "P_Lounge_S_A", 12f, 30f, 34f);
            WallZ(root, "P_Lounge_S_B", 12f, 36f, 40f);
            WallX(root, "P_Lounge_W_A", 30f, 12f, 16f);
            WallX(root, "P_Lounge_W_B", 30f, 18f, 22f);
            // 主办公室
            WallX(root, "P_Office_W_A", 28f, 0f, 5f);
            WallX(root, "P_Office_W_B", 28f, 7f, 12f);
            WallZ(root, "P_Office_N", 12f, 28f, 30f); // x=30..40 is shared with the lounge; preserve its doorway.
        }

        static void WallX(Transform root, string name, float x, float z0, float z1)
        {
            if (z1 - z0 < 0.05f) return;
            Box(root, name, new Vector3(x, 1.45f, (z0 + z1) * 0.5f),
                new Vector3(0.2f, 2.9f, z1 - z0), wallMat, true);
        }

        static void WallZ(Transform root, string name, float z, float x0, float x1)
        {
            if (x1 - x0 < 0.05f) return;
            Box(root, name, new Vector3((x0 + x1) * 0.5f, 1.45f, z),
                new Vector3(x1 - x0, 2.9f, 0.2f), wallMat, true);
        }

        // ---------------- furniture ----------------
        static void BuildFurniture(Transform root)
        {
            var furniture = new GameObject("Furniture").transform;
            furniture.SetParent(root, false);

            // 开放办公区：4 列 x 3 行工位
            float[] xs = { 13f, 17f, 21f, 25f };
            float[] zs = { 5f, 10f, 15f };
            foreach (float x in xs)
                foreach (float z in zs)
                {
                    Place(furniture, "asset_desk_baked", new Vector3(x, 0f, z), 0f);
                    Place(furniture, "s2_chair_baked", new Vector3(x, 0f, z - 0.85f), 180f);
                    Place(furniture, "asset_crt_baked", new Vector3(x, 0.76f, z + 0.45f), 0f);
                }

            // 会议室
            Place(furniture, "s3_work_table_baked", new Vector3(5f, 0f, 15f), 0f);
            for (int i = 0; i < 3; i++)
            {
                Place(furniture, "s2_chair_baked", new Vector3(3.5f + i * 1.6f, 0f, 13.6f), 180f);
                Place(furniture, "s2_chair_baked", new Vector3(3.5f + i * 1.6f, 0f, 16.4f), 0f);
            }
            Place(furniture, "s3_whiteboard_baked", new Vector3(2f, 1.2f, 19.7f), 0f);
            Place(furniture, "asset_plant_baked", new Vector3(9f, 0f, 10.5f), 0f);

            // 打印/复印间
            Place(furniture, "s2_cabinet_baked", new Vector3(11.2f, 0f, 24f), 90f);
            Place(furniture, "s2_cabinet_baked", new Vector3(11.2f, 0f, 27f), 90f);
            Place(furniture, "s3_carton_rect_baked", new Vector3(16f, 0f, 28.5f), 0f);
            Place(furniture, "s3_carton_square_baked", new Vector3(17.5f, 0f, 27.2f), 0f);
            Place(furniture, "s2_bin_baked", new Vector3(18f, 0f, 23f), 0f);

            // 档案室：两排文件柜（南排避开 x22-24 的门洞）
            for (int i = 0; i < 5; i++)
                Place(furniture, "s2_cabinet_baked", new Vector3(20.5f + i * 2f, 0f, 29f), 180f);
            Place(furniture, "s2_cabinet_baked", new Vector3(20.5f, 0f, 23f), 0f);
            Place(furniture, "s2_cabinet_baked", new Vector3(28.5f, 0f, 23f), 0f);
            Place(furniture, "s3_work_table_baked", new Vector3(26f, 0f, 26f), 90f);

            // 前室 / 接待
            Place(furniture, "s3_console_table_baked", new Vector3(34f, 0f, 25f), 0f);
            Place(furniture, "asset_plant_baked", new Vector3(38.5f, 0f, 29f), 0f);
            Place(furniture, "asset_plant_baked", new Vector3(31f, 0f, 29f), 0f);

            // 休息室
            Place(furniture, "s2_cabinet_baked", new Vector3(31f, 0f, 13f), 90f);
            Place(furniture, "s3_work_table_baked", new Vector3(36f, 0f, 17f), 0f);
            Place(furniture, "asset_cooler_baked", new Vector3(39f, 0f, 13f), 0f);
            Place(furniture, "asset_plant_baked", new Vector3(39f, 0f, 21f), 0f);

            // 主办公室
            Place(furniture, "s3_console_table_baked", new Vector3(34f, 0f, 6f), 0f);
            Place(furniture, "asset_chair_baked", new Vector3(34f, 0f, 4.6f), 0f);
            Place(furniture, "s3_whiteboard_baked", new Vector3(39.6f, 1.2f, 9f), 90f);
            Place(furniture, "s2_cabinet_baked", new Vector3(29f, 0f, 9f), 90f);
            Place(furniture, "asset_clock_baked", new Vector3(38f, 2.2f, 1.5f), 0f);

            // 茶水间 / 餐厅
            Place(furniture, "asset_cooler_baked", new Vector3(9f, 0f, 2f), 0f);
            Place(furniture, "s3_work_table_baked", new Vector3(4f, 0f, 4f), 0f);
            Place(furniture, "s2_chair_baked", new Vector3(3f, 0f, 3f), 0f);
            Place(furniture, "s2_chair_baked", new Vector3(5f, 0f, 3f), 0f);
            Place(furniture, "s2_cabinet_baked", new Vector3(1f, 0f, 7f), 90f);
            Place(furniture, "s2_bin_baked", new Vector3(9f, 0f, 8f), 0f);

            // 前台
            Place(furniture, "s3_console_table_baked", new Vector3(13f, 0f, 1.4f), 0f);
            Place(furniture, "asset_plant_baked", new Vector3(10.5f, 0f, 1.2f), 0f);
        }

        static void Place(Transform parent, string prefabName, Vector3 pos, float yaw)
        {
            string path = FurnitureDir + prefabName + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[Level1] missing prefab " + path);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            // 美术 FBX 实测桌子 2.56m / 椅子 1.68m，策划要求桌 0.9m / 椅 0.84m。
            // prefab 根自带极小缩放（把厘米级 BoxCollider 转成米），必须在其基础上乘 0.35，
            // 直接赋值 localScale 会把碰撞体撑到 60m 以上并污染 NavMesh。
            Vector3 s = go.transform.localScale;
            go.transform.localScale = new Vector3(s.x * 0.35f, s.y * 0.35f, s.z * 0.35f);
        }

        // ---------------- player & camera ----------------
        static PrototypePlayerController BuildPlayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "Player";
            go.transform.position = new Vector3(13f, 0.02f, 3f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            return go.GetComponent<PrototypePlayerController>();
        }

        static void BuildCamera(PrototypePlayerController player)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<StealthFollowCamera>();
            follow.target = player != null ? player.transform : null;
            follow.distance = 12f;
            follow.pitch = 55f;
            follow.yaw = 45f;
            follow.orthographicSize = 9f;

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        }

        // ---------------- enemies ----------------
        static void BuildEnemies()
        {
            var enemyRoot = new GameObject("Enemies").transform;

            // 巡逻点全部落在家具之间的通道上，避免路线穿过桌椅柜子。
            AddEnemy(enemyRoot, "E0", Enemy1Prefab, Enemy1Profile,
                new Vector2(2f, 1.5f), new Vector2(7.5f, 1.5f), new Vector2(7.5f, 6.5f));
            AddEnemy(enemyRoot, "E1", Enemy1Prefab, Enemy1Profile,
                new Vector2(11f, 7.5f), new Vector2(27f, 7.5f));
            AddEnemy(enemyRoot, "E2", Enemy1Prefab, Enemy1Profile,
                new Vector2(11f, 2f), new Vector2(11f, 18f));
            AddEnemy(enemyRoot, "E3", Enemy1Prefab, Enemy1Profile,
                new Vector2(12f, 12.5f), new Vector2(27f, 12.5f));
            AddEnemy(enemyRoot, "E4", Enemy1Prefab, Enemy1Profile,
                new Vector2(1.5f, 11.5f), new Vector2(8f, 11.5f));
            AddEnemy(enemyRoot, "E5", Enemy1Prefab, Enemy1Profile,
                new Vector2(36f, 6.5f), new Vector2(36f, 7.2f));
            AddEnemy(enemyRoot, "E6", Enemy2Prefab, Enemy2Profile,
                new Vector2(20f, 24.8f), new Vector2(28f, 24.8f));
            AddEnemy(enemyRoot, "E7", Enemy2Prefab, Enemy2Profile,
                new Vector2(32f, 27.5f), new Vector2(37f, 27.5f));
        }

        static void AddEnemy(Transform parent, string id, string prefabPath, string profilePath,
            Vector2 a, Vector2 b, Vector2? c = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var profile = AssetDatabase.LoadAssetAtPath<EnemyProfile>(profilePath);
            if (prefab == null || profile == null)
            {
                Debug.LogWarning("[Level1] missing enemy prefab/profile for " + id);
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = id;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(a.x, 0.02f, a.y);

            var agent = go.GetComponent<EnemyAgent>();
            if (agent == null) return;
            agent.profile = profile;
            agent.instanceId = id;

            var points = new List<PatrolWaypoint>();
            points.Add(Waypoint(parent, id + "_P0", new Vector3(a.x, 0.02f, a.y)));
            points.Add(Waypoint(parent, id + "_P1", new Vector3(b.x, 0.02f, b.y)));
            if (c.HasValue)
                points.Add(Waypoint(parent, id + "_P2", new Vector3(c.Value.x, 0.02f, c.Value.y)));
            else
                points.Add(Waypoint(parent, id + "_P2", new Vector3(a.x, 0.02f, a.y)));
            agent.waypoints = points.ToArray();
        }

        static PatrolWaypoint Waypoint(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.AddComponent<PatrolWaypoint>();
        }

        // ---------------- items ----------------
        static void BuildItems()
        {
            var itemRoot = new GameObject("Items").transform;

            Pickup(itemRoot, "Pickup_Bait_A", "bait", new Vector3(14f, 0.35f, 6f), new Color(0.45f, 0.55f, 0.65f));
            Pickup(itemRoot, "Pickup_Bait_B", "bait", new Vector3(6f, 0.35f, 5f), new Color(0.45f, 0.55f, 0.65f));
            Pickup(itemRoot, "Pickup_Flash", "flash", new Vector3(35f, 0.35f, 15f), new Color(0.95f, 0.85f, 0.35f));
            Pickup(itemRoot, "Pickup_Talisman", "talisman", new Vector3(25f, 0.35f, 27f), new Color(0.85f, 0.35f, 0.35f));
            Pickup(itemRoot, "Pickup_SanPatch_A", "san_patch", new Vector3(5f, 0.35f, 16f), new Color(0.35f, 0.85f, 0.55f));
            Pickup(itemRoot, "Pickup_SanPatch_B", "san_patch", new Vector3(35f, 0.35f, 8f), new Color(0.35f, 0.85f, 0.55f));
            Pickup(itemRoot, "Pickup_SanPatch_C", "san_patch", new Vector3(3f, 0.35f, 6f), new Color(0.35f, 0.85f, 0.55f));
            Pickup(itemRoot, "Pickup_ShockTrap", "shock_trap", new Vector3(13f, 0.35f, 26f), new Color(0.9f, 0.55f, 0.2f));
            Pickup(itemRoot, "Pickup_VisionScanner", "vision_scanner", new Vector3(13f, 0.35f, 2f), new Color(0.35f, 0.7f, 0.9f));
        }

        static void Pickup(Transform parent, string name, string itemId, Vector3 pos, Color color)
        {
            var go = Box(parent, name, pos, new Vector3(0.35f, 0.35f, 0.35f), NewColorMat(color), false, true);
            var prop = go.AddComponent<ItemPickupProp>();
            prop.itemId = itemId;
            prop.quantity = 1;
            prop.promptLabel = "拾取" + itemId;
            prop.showRulePopupOnFirstPickup = itemId == "talisman";
        }

        // ---------------- interactables ----------------
        static void BuildInteractables(Transform root)
        {
            var interactRoot = new GameObject("Interactables").transform;
            interactRoot.SetParent(root, false);

            var bulletin = Box(interactRoot, "Bulletin", new Vector3(13f, 1.3f, 1.8f),
                new Vector3(0.9f, 0.7f, 0.08f), accentMat, false, true);
            var bulletinProp = bulletin.AddComponent<OfficeProp>();
            bulletinProp.kind = OfficeProp.Kind.Bulletin;
            bulletin.AddComponent<BillboardText>();

            var waterSwitch = Box(interactRoot, "WaterSwitch", new Vector3(9.4f, 1.1f, 8.2f),
                new Vector3(0.3f, 0.4f, 0.3f), accentMat, false, true);
            var waterZone = interactRoot.gameObject.AddComponent<ElectricWaterZone>();
            var ws = waterSwitch.AddComponent<OfficeProp>();
            ws.kind = OfficeProp.Kind.WaterSwitch;
            ws.water = waterZone;

            var exit = Box(interactRoot, "Exit", new Vector3(12f, 0.6f, 0.6f),
                new Vector3(1.6f, 1.2f, 0.12f), NewColorMat(new Color(0.3f, 0.8f, 0.4f)), false, true);
            var exitProp = exit.AddComponent<OfficeProp>();
            exitProp.kind = OfficeProp.Kind.Exit;

            var key = Box(interactRoot, "Key", new Vector3(27f, 0.9f, 24.4f),
                new Vector3(0.18f, 0.06f, 0.32f), NewColorMat(new Color(0.95f, 0.8f, 0.3f)), false, true);
            var keyProp = key.AddComponent<OfficeProp>();
            keyProp.kind = OfficeProp.Kind.Key;

            var record = Box(interactRoot, "Record", new Vector3(36.4f, 0.95f, 8f),
                new Vector3(0.4f, 0.04f, 0.3f), NewColorMat(new Color(0.95f, 0.95f, 0.85f)), false, true);
            var recordProp = record.AddComponent<OfficeProp>();
            recordProp.kind = OfficeProp.Kind.Record;

            MakeDoor(interactRoot, "Door_Archive", new Vector3(30f, 1.2f, 26f), 90f, true, keyProp);
            MakeDoor(interactRoot, "Door_Office", new Vector3(28f, 1.2f, 6f), 90f, true, null);
        }

        static void MakeDoor(Transform parent, string name, Vector3 pos, float yaw, bool locked, OfficeProp keyProp)
        {
            var doorGo = Box(parent, name, pos, new Vector3(0.18f, 2.4f, 1.7f), accentMat, true);
            doorGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var door = doorGo.AddComponent<OfficeDoor>();
            door.locked = locked;
            var col = doorGo.GetComponent<Collider>();
            var rend = doorGo.GetComponent<Renderer>();
            door.blockers = col != null ? new Collider[] { col } : new Collider[0];
            door.visuals = rend != null ? new Renderer[] { rend } : new Renderer[0];
            if (keyProp != null)
                keyProp.door = door;

            var doorProp = doorGo.AddComponent<OfficeProp>();
            doorProp.kind = OfficeProp.Kind.Door;
            doorProp.door = door;
        }

        // ---------------- session ----------------
        static void BuildSession(PrototypePlayerController player)
        {
            var go = new GameObject("Session");
            var session = go.AddComponent<OfficeSession>();
            session.player = player;
            var items = go.AddComponent<ItemSystemController>();
            items.session = session;
            items.player = player;
            session.itemSystem = items;
        }

        static void BuildNavMesh(Transform level)
        {
            // Surface 必须挂在 Level1 本身，Children 才会收集场地/家具/交互物；
            // 挂在子对象上时 Children 是空集合，会烘出空 NavMesh。
            var surface = level.gameObject.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
            surface.collectObjects = Unity.AI.Navigation.CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~0;
            surface.BuildNavMesh();
            Debug.Log("[Level1] navmesh built");
        }

        // ---------------- helpers ----------------
        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat,
            bool obstacle, bool trigger = false, bool navStatic = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = mat;
            if (obstacle)
                go.layer = StealthLayers.ObstacleIndex;
            if (trigger)
            {
                var collider = go.GetComponent<Collider>();
                if (collider != null) collider.isTrigger = true;
            }
            if (obstacle || navStatic)
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.NavigationStatic);
            return go;
        }

        static Material NewColorMat(Color color)
        {
            return new Material(Shader.Find("Standard")) { color = color };
        }
    }
}
