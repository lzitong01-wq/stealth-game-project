using System.Collections.Generic;
using System.IO;
using StealthPrototype;
using StealthPrototype.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace StealthPrototype.EditorTools
{
    public static class OfficeSceneBuilder
    {
        const string ScenePath = "Assets/Scenes/EnemyTest_Office.unity";
        const string NavPath = "Assets/NavMesh/OfficeNavMesh.asset";
        const string MaterialFolder = "Assets/Materials/Office";
        const string ProfileFolder = "Assets/Settings/Enemies";
        const string PrefabFolder = "Assets/Prefabs/Enemies";

        [MenuItem("Tools/Stealth Prototype/Build Office Scene")]
        public static void BuildFromMenu()
        {
            Build(true);
        }

        public static void Build(bool enterPlayChecks)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Office] 编辑器正在播放，跳过本次行政处场景生成。");
                return;
            }

            EnsureFolder("Assets/Materials");
            EnsureFolder(MaterialFolder);
            EnsureFolder("Assets/NavMesh");
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Settings");
            EnsureFolder(ProfileFolder);
            EnsureFolder("Assets/Prefabs");
            EnsureFolder(PrefabFolder);

            Scene active = EditorSceneManager.GetActiveScene();
            if (active.isDirty)
                EditorSceneManager.SaveScene(active);

            if (active.path == ScenePath)
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.LoadAssetAtPath<Object>(ScenePath) != null)
                AssetDatabase.DeleteAsset(ScenePath);

            EnemyProfile type1 = SaveProfile(ProfileFolder + "/EnemyType1.asset", CreateType1());
            EnemyProfile type2 = SaveProfile(ProfileFolder + "/EnemyType2.asset", CreateType2());

            int obstacle = StealthLayers.ObstacleIndex;
            int playerLayer = StealthLayers.PlayerIndex;
            int enemyLayer = StealthLayers.EnemyIndex;
            int obstacleMask = 1 << obstacle;

            Material blue = GetMaterial("BlueFloor", new Color(0.22f, 0.38f, 0.72f));
            Material red = GetMaterial("RedCarpet", new Color(0.55f, 0.16f, 0.16f));
            Material wall = GetMaterial("OfficeWall", new Color(0.78f, 0.78f, 0.74f));
            Material fade = FadeMaterial("FadeWall", new Color(0.78f, 0.78f, 0.74f, 0.22f));
            Material desk = GetMaterial("Desk", new Color(0.42f, 0.32f, 0.22f));
            Material counter = GetMaterial("Counter", new Color(0.5f, 0.34f, 0.2f));
            Material partition = GetMaterial("Partition", new Color(0.3f, 0.34f, 0.4f));
            Material vent = GetMaterial("Vent", new Color(0.25f, 0.28f, 0.3f));
            Material playerMat = GetMaterial("Player", new Color(0.18f, 0.42f, 0.95f));
            Material marker = GetMaterial("Marker", new Color(0.25f, 0.9f, 1f));
            Material point = GetMaterial("Patrol", new Color(0.95f, 0.78f, 0.18f));
            Material waterMat = FadeMaterial("Water", new Color(0.15f, 0.45f, 0.85f, 0.45f));
            Material prop = GetMaterial("Prop", new Color(0.85f, 0.72f, 0.25f));
            Material type1Mat = GetMaterial("Type1Body", type1.bodyColor);
            Material type2Mat = GetMaterial("Type2Body", type2.bodyColor);
            Material nose1 = GetMaterial("Type1Nose", new Color(0.55f, 0.85f, 1f));
            Material nose2 = GetMaterial("Type2Nose", new Color(0.96f, 0.86f, 0.18f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("OfficeRoot");
            var level = new GameObject("Level");
            var characters = new GameObject("Characters");
            var routes = new GameObject("Routes");
            var props = new GameObject("Props");
            var systems = new GameObject("Systems");
            level.transform.SetParent(root.transform, false);
            characters.transform.SetParent(root.transform, false);
            routes.transform.SetParent(root.transform, false);
            props.transform.SetParent(root.transform, false);
            systems.transform.SetParent(root.transform, false);

            var blocked = new List<Transform>();
            void Floor(string name, Vector3 pos, Vector3 scale, Material mat)
            {
                CreateBox(name, level.transform, pos, scale, mat, 0, true);
            }

            Transform Wall(string name, Vector3 pos, Vector3 scale, bool fadeWall = false)
            {
                GameObject go = CreateBox(name, level.transform, pos, scale, fadeWall ? fade : wall, obstacle, true);
                blocked.Add(go.transform);
                return go.transform;
            }

            Floor("BlueFloor", new Vector3(-13f, -0.1f, 0f), new Vector3(10f, 0.2f, 10f), blue);
            Floor("CorridorBlue", new Vector3(-4f, -0.1f, 0f), new Vector3(8f, 0.2f, 3.6f), blue);
            Floor("CorridorRed", new Vector3(1.6f, -0.1f, 0f), new Vector3(3.2f, 0.2f, 3.6f), red);
            Floor("RedFloor", new Vector3(12.6f, -0.1f, -0.5f), new Vector3(19.2f, 0.2f, 17f), red);
            Floor("BranchFloor", new Vector3(11f, -0.1f, 12.6f), new Vector3(10.4f, 0.2f, 9.2f), red);
            Floor("VentFloorNS", new Vector3(-12.7f, -0.1f, 7.3f), new Vector3(3.4f, 0.2f, 4.8f), vent);
            Floor("VentFloorEW", new Vector3(-3.2f, -0.1f, 12f), new Vector3(19.2f, 0.2f, 2.8f), vent);
            // 通风道 NS 与 EW 之间原来有 0.9m 没有地板/顶板，蹲着走过去会直接掉下去。
            Floor("VentFloorJoin", new Vector3(-12.7f, -0.1f, 10.15f), new Vector3(3.4f, 0.2f, 1.1f), vent);

            Wall("Fade_BlueWest", new Vector3(-18.2f, 1.3f, 0f), new Vector3(0.4f, 2.6f, 10.4f), true);
            Wall("Fade_BlueSouth", new Vector3(-13f, 1.3f, -5.2f), new Vector3(10.4f, 2.6f, 0.4f), true);
            Wall("BlueNorthLeft", new Vector3(-16.2f, 1.3f, 5.2f), new Vector3(4f, 2.6f, 0.4f));
            Wall("BlueNorthRight", new Vector3(-9.6f, 1.3f, 5.2f), new Vector3(3.2f, 2.6f, 0.4f));
            Wall("BlueEastNorth", new Vector3(-7.8f, 1.3f, 3.4f), new Vector3(0.4f, 2.6f, 3.6f));
            Wall("BlueEastSouth", new Vector3(-7.8f, 1.3f, -3.4f), new Vector3(0.4f, 2.6f, 3.6f));
            Wall("CorridorNorth", new Vector3(-2.5f, 1.3f, 2f), new Vector3(11f, 2.6f, 0.4f));
            Wall("Fade_CorridorSouth", new Vector3(-2.5f, 1.3f, -2f), new Vector3(11f, 2.6f, 0.4f), true);
            Wall("Fade_RedSouth", new Vector3(12.6f, 1.3f, -9.2f), new Vector3(19.6f, 2.6f, 0.4f), true);
            Wall("RedEast", new Vector3(22.4f, 1.3f, -0.5f), new Vector3(0.4f, 2.6f, 17.4f));
            // 红区西侧原来没有外墙，玩家可以从 x=3 的楼板边缘直接走进虚空。
            // 只封走廊开口（z ±1.8）以外的两段，走廊仍然连通。
            Wall("RedWestNorth", new Vector3(3f, 1.3f, 4.9f), new Vector3(0.4f, 2.6f, 6.2f));
            Wall("RedWestSouth", new Vector3(3f, 1.3f, -5.4f), new Vector3(0.4f, 2.6f, 7.2f));
            Wall("RedNorthLeft", new Vector3(5.6f, 1.3f, 8.15f), new Vector3(5.2f, 2.6f, 0.4f));
            Wall("RedNorthRight", new Vector3(18.2f, 1.3f, 8.15f), new Vector3(8.4f, 2.6f, 0.4f));
            Wall("BranchWestNorth", new Vector3(5.8f, 1.3f, 15.2f), new Vector3(0.4f, 2.6f, 4f));
            Wall("BranchWestSouth", new Vector3(5.8f, 1.3f, 9.6f), new Vector3(0.4f, 2.6f, 3.2f));
            Wall("BranchEast", new Vector3(16.2f, 1.3f, 12.6f), new Vector3(0.4f, 2.6f, 9.2f));
            Wall("BranchNorth", new Vector3(11f, 1.3f, 17.2f), new Vector3(10.4f, 2.6f, 0.4f));
            Transform door = Wall("BranchDoor", new Vector3(12f, 1.1f, 8.15f), new Vector3(2.2f, 2.2f, 0.35f));

            Transform ventCeilingA = Wall("VentCeilingNS", new Vector3(-12.7f, 1.38f, 7.3f), new Vector3(3.2f, 0.28f, 4.6f));
            Transform ventCeilingB = Wall("VentCeilingEW", new Vector3(-4.2f, 1.38f, 12f), new Vector3(16.4f, 0.28f, 2.6f));
            Wall("VentCeilingJoin", new Vector3(-12.7f, 1.38f, 10.15f), new Vector3(3.2f, 0.28f, 1.1f));
            Wall("VentWallALeft", new Vector3(-14.5f, 0.6f, 7.3f), new Vector3(0.3f, 1.2f, 4.6f));
            Wall("VentWallARight", new Vector3(-10.9f, 0.6f, 7.3f), new Vector3(0.3f, 1.2f, 4.6f));
            Wall("VentWallBSouth", new Vector3(-4.2f, 0.6f, 10.65f), new Vector3(16.4f, 1.2f, 0.3f));
            Wall("VentWallBNorth", new Vector3(-4.2f, 0.6f, 13.35f), new Vector3(16.4f, 1.2f, 0.3f));

            Transform deskA = Wall("DeskSW", new Vector3(8f, 0.45f, -4.2f), new Vector3(1.7f, 0.9f, 1.2f));
            Transform deskB = Wall("DeskSE", new Vector3(14.2f, 0.45f, -4.2f), new Vector3(1.7f, 0.9f, 1.2f));
            Transform deskC = Wall("DeskNW", new Vector3(8f, 0.45f, 4.6f), new Vector3(1.7f, 0.9f, 1.2f));
            Transform deskD = Wall("DeskNE", new Vector3(16.6f, 0.45f, 4.8f), new Vector3(1.7f, 0.9f, 1.2f));
            Transform counterGo = Wall("LowCounter", new Vector3(12f, 0.55f, 0f), new Vector3(2.3f, 1.1f, 0.95f));
            counterGo.gameObject.AddComponent<VaultCover>();
            // 柜台上方给一个常驻提示，玩家不用猜哪里能翻
            Label(level.transform, "蹲下 + E 翻越", new Vector3(12f, 1.8f, 0f), new Color(0.35f, 0.95f, 1f), 0.1f);
            Transform highWall = Wall("HighPartition", new Vector3(8.4f, 1.5f, 1.2f), new Vector3(0.45f, 3f, 3.4f));
            Wall("IntelWall", new Vector3(15.7f, 1.5f, 1.6f), new Vector3(0.4f, 3f, 8.2f));
            Wall("FarWall", new Vector3(19.4f, 1.5f, -6.4f), new Vector3(0.4f, 3f, 3.4f));
            Wall("Reception", new Vector3(-16f, 0.5f, 2.1f), new Vector3(2f, 1f, 0.7f));
            Wall("Workbench", new Vector3(10.4f, 0.45f, 14.6f), new Vector3(2.2f, 0.9f, 0.8f));

            GameObject waterGo = CreateBox("Water", level.transform, OfficeLayout.WaterCenter, new Vector3(2.2f, 0.25f, 2.2f), waterMat, 4, true);
            waterGo.GetComponent<Collider>().isTrigger = true;
            Rigidbody waterBody = waterGo.AddComponent<Rigidbody>();
            waterBody.isKinematic = true;
            waterBody.useGravity = false;

            Label(level.transform, "通风口 1", OfficeLayout.VentMouth + new Vector3(0f, 1.5f, -0.4f));
            Label(level.transform, "通风口 2", OfficeLayout.VentExit + new Vector3(0f, 1.5f, 0.8f));
            Label(level.transform, "公告", new Vector3(-16.2f, 1.7f, -4.7f));
            Label(level.transform, "撤离", OfficeLayout.ExitPoint + Vector3.up * 1.6f);
            Label(level.transform, "异常工位", OfficeLayout.Record + Vector3.up * 1.3f);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.transform.SetParent(root.transform, false);
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 7.2f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 120f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
            cameraGo.transform.rotation = Quaternion.Euler(35f, 45f, 0f);
            cameraGo.transform.position = OfficeLayout.PlayerSpawn + Vector3.up * 1.05f - cameraGo.transform.forward * 8f;
            cameraGo.AddComponent<AudioListener>();
            StealthFollowCamera follow = cameraGo.AddComponent<StealthFollowCamera>();
            follow.distance = 8f;
            follow.pitch = 35f;
            follow.yaw = 45f;
            follow.orthographicSize = 4.5f;

            var lightGo = new GameObject("Directional Light");
            lightGo.transform.SetParent(root.transform, false);
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.85f;
            sun.color = new Color(0.85f, 0.9f, 1f);
            sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(58f, -28f, 0f);
            Light cold = CreatePoint(root.transform, "ColdLight", new Vector3(-13f, 2.6f, 0f), new Color(0.75f, 0.85f, 1f), 2.2f);
            Light warm = CreatePoint(root.transform, "FaultLight", new Vector3(12f, 2.6f, 0f), new Color(1f, 0.45f, 0.3f), 1.6f);
            Light corridor = CreatePoint(root.transform, "CorridorLight", new Vector3(-2f, 2.4f, 0f), new Color(0.8f, 0.86f, 1f), 1.8f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.4f, 0.46f);

            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(characters.transform, false);
            playerGo.transform.position = OfficeLayout.PlayerSpawn;
            playerGo.layer = playerLayer;
            try { playerGo.tag = "Player"; } catch (UnityException) { }
            CharacterController controller = playerGo.AddComponent<CharacterController>();
            controller.radius = 0.32f;
            controller.height = 1.8f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            PrototypePlayerController player = playerGo.AddComponent<PrototypePlayerController>();
            player.maxHealth = 3f;
            player.sprintSpeed = 6.5f;
            playerGo.AddComponent<PrototypeSenseAdapter>();
            // 合并进来的动作系统：接管玩家骨架姿态（六态状态机 + 过渡），移动仍由上面的控制器负责
            playerGo.AddComponent<StealthDemo.PlayerMotionBridge>();
            playerGo.AddComponent<PlayerHealthBar>().player = player;
            GameObject playerBody = CreateBox("Body", playerGo.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.64f, 1.8f, 0.64f), playerMat, playerLayer, false);
            // 用胶囊替换盒子身体，碰撞仍由 CharacterController 负责。
            Object.DestroyImmediate(playerBody);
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
            vision.GetComponent<Renderer>().sharedMaterial = marker;
            player.body = capsule.transform;
            player.visionMarker = vision.transform;
            player.viewCamera = camera;
            camera.GetComponent<StealthFollowCamera>().target = player.transform;
            player.obstacleMask = obstacleMask;
            player.hitsToDie = 0;
            player.ApplyStance();
            AttachVisual(playerGo.transform, "Assets/Prefabs/LowPoly/PlayerVisual.prefab");

            GameObject type1Prefab = SaveEnemyPrefab("EnemyType1", type1, type1Mat, nose1, enemyLayer);
            GameObject type2Prefab = SaveEnemyPrefab("EnemyType2", type2, type2Mat, nose2, enemyLayer);
            EnemyLibrary library = SaveLibrary(type1, type1Prefab, type2, type2Prefab);

            Vector3[] hearRoute =
            {
                OfficeLayout.Type1Post,
                new Vector3(11.2f, 0.02f, 12f),
                new Vector3(11.2f, 0.02f, 14.4f)
            };
            float[] hearPause = { 3.2f, 0.8f, 0.8f };
            Vector3[] mainRoute =
            {
                OfficeLayout.Type2A,
                new Vector3(12f, 0.02f, 2.4f),
                new Vector3(9.2f, 0.02f, 2.4f),
                new Vector3(9.2f, 0.02f, -2.2f)
            };
            float[] mainPause = { 2.4f, 1.2f, 0.8f, 0.8f };
            Vector3[] sideRoute =
            {
                OfficeLayout.Type2B,
                new Vector3(17.2f, 0.02f, 3.2f),
                new Vector3(20.2f, 0.02f, 3.2f),
                new Vector3(20.2f, 0.02f, -1.2f)
            };
            float[] sidePause = { 2.2f, 0.8f, 0.8f, 0.8f };
            Vector3[] farRoute =
            {
                OfficeLayout.Type2C,
                new Vector3(21.2f, 0.02f, -5.6f)
            };
            float[] farPause = { 2f, 0.8f };

            EnemyAgent hearer = PlaceFromLibrary(library, 1, characters.transform, "T1-Vent", OfficeLayout.Type1Post, Vector3.left, hearRoute, hearPause, routes.transform, point, player);
            EnemyAgent main = PlaceFromLibrary(library, 2, characters.transform, "T2-Main", OfficeLayout.Type2A, Vector3.forward, mainRoute, mainPause, routes.transform, point, player);
            EnemyAgent side = PlaceFromLibrary(library, 2, characters.transform, "T2-Side", OfficeLayout.Type2B, Vector3.back, sideRoute, sidePause, routes.transform, point, player);
            EnemyAgent far = PlaceFromLibrary(library, 2, characters.transform, "T2-Far", OfficeLayout.Type2C, Vector3.left, farRoute, farPause, routes.transform, point, player);
            bool spawns = ExpectSpawn(hearer, 1, library, OfficeLayout.Type1Post, hearRoute, hearPause)
                && ExpectSpawn(main, 2, library, OfficeLayout.Type2A, mainRoute, mainPause)
                && ExpectSpawn(side, 2, library, OfficeLayout.Type2B, sideRoute, sidePause)
                && ExpectSpawn(far, 2, library, OfficeLayout.Type2C, farRoute, farPause);

            var sessionGo = systems;
            OfficeSession session = sessionGo.AddComponent<OfficeSession>();
            session.player = player;
            ItemSystemController itemSystem = sessionGo.AddComponent<ItemSystemController>();
            itemSystem.session = session;
            itemSystem.player = player;
            session.itemSystem = itemSystem;
            ItemBarHud itemBarHud = sessionGo.AddComponent<ItemBarHud>();
            itemBarHud.controller = itemSystem;
            ElectricWaterZone water = waterGo.AddComponent<ElectricWaterZone>();
            water.session = session;
            water.damage = 100f;
            session.water = water;
            OfficeDoor doorLogic = door.gameObject.AddComponent<OfficeDoor>();
            doorLogic.locked = true;
            doorLogic.blockers = new[] { door.GetComponent<Collider>() };
            doorLogic.visuals = new[] { door.GetComponent<Renderer>() };
            session.branchDoor = doorLogic;

            Prop(props.transform, "Bulletin", new Vector3(-16.2f, 1.15f, -4.94f), OfficeProp.Kind.Bulletin, session, doorLogic, water, prop);
            // 记录放在 DeskNE 桌面上（桌面 0.9m），原来 0.72m 会整个埋进桌子里
            Prop(props.transform, "Record", new Vector3(OfficeLayout.Record.x, 1.08f, 5.05f), OfficeProp.Kind.Record, session, doorLogic, water, prop);
            Prop(props.transform, "Exit", OfficeLayout.ExitPoint + Vector3.up * 0.2f, OfficeProp.Kind.Exit, session, doorLogic, water, prop);
            Prop(props.transform, "Bait", OfficeLayout.BaitSpot + Vector3.up * 0.2f, OfficeProp.Kind.Bait, session, doorLogic, water, prop);
            Prop(props.transform, "Talisman", new Vector3(11.3f, 1.08f, 14.6f), OfficeProp.Kind.Talisman, session, doorLogic, water, prop);
            Prop(props.transform, "Key", new Vector3(9.6f, 1.08f, 14.6f), OfficeProp.Kind.Key, session, doorLogic, water, prop);
            // 水闸贴到 FarWall 北面（墙面 z=-4.7），不再悬在 z=-3.8 的空中
            Prop(props.transform, "WaterSwitch", new Vector3(19.4f, 1f, -4.5f), OfficeProp.Kind.WaterSwitch, session, doorLogic, water, prop);
            Prop(props.transform, "DoorPrompt", new Vector3(12f, 1.2f, 7.4f), OfficeProp.Kind.Door, session, doorLogic, water, prop);
            // 策划案 6.2：欢迎区入口获得第一个可拾取道具（精神舒缓贴）；支线房补充漏电插线板（布置类）
            PickupProp(props.transform, "SanPatch", new Vector3(-11.2f, 0.35f, -2.5f), "san_patch", 1, "拾取精神舒缓贴", new Color(0.32f, 0.85f, 0.72f));
            PickupProp(props.transform, "ShockTrap", new Vector3(10.4f, 1.08f, 14.6f), "shock_trap", 1, "拾取漏电插线板", new Color(0.28f, 0.72f, 0.98f));

            OfficeDebugHud hud = systems.AddComponent<OfficeDebugHud>();
            hud.session = session;
            OfficeFlicker flicker = systems.AddComponent<OfficeFlicker>();
            flicker.session = session;
            flicker.lights = new[] { corridor, cold };
            systems.AddComponent<NavMeshDataHolder>();
            library.name = "EnemyLibrary";
            bool libraryReady = spawns && library.Find(1) != null && library.Find(2) != null;

            Physics.SyncTransforms();
            NavMeshData navData = Bake(level.transform, blocked.ToArray());
            if (AssetDatabase.LoadAssetAtPath<Object>(NavPath) != null)
                AssetDatabase.DeleteAsset(NavPath);
            AssetDatabase.CreateAsset(navData, NavPath);
            navData = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavPath);
            systems.GetComponent<NavMeshDataHolder>().data = navData;

            bool geometry = Validate(obstacleMask, ventCeilingA, ventCeilingB, counterGo, highWall);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddBuildScene(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Office] 已保存 " + ScenePath + " 几何自检=" + geometry + " 敌人出生自检=" + libraryReady
                + " 书桌=" + deskA.name + deskB.name + deskC.name + deskD.name
                + " 敌人=" + IdOf(hearer) + "," + IdOf(main) + "," + IdOf(side) + "," + IdOf(far));

            if (enterPlayChecks && geometry && libraryReady)
            {
                SessionState.SetBool(OfficePlaymodeValidator.KeyRun, true);
                EditorApplication.isPlaying = true;
            }
        }

        static bool Validate(int mask, Transform ceilingA, Transform ceilingB, Transform counter, Transform highWall)
        {
            bool ok = true;
            Vector3 stand = new Vector3(-12.7f, 0.02f, 7.2f);
            Vector3 crouch = stand;
            ok &= Expect(!Fits(stand, 1.8f, 0.28f), "站立不能进入通风道");
            ok &= Expect(Fits(crouch, 0.95f, 0.28f), "下蹲可以通过通风道");

            Vector3 eye = OfficeLayout.Type2A + Vector3.up * 1.32f + Vector3.forward * 0.15f;
            Vector3 enemyFeet = OfficeLayout.Type2A;
            ok &= Expect(StealthVision.Evaluate(Query(eye, Vector3.forward, enemyFeet, OfficeLayout.CounterSpot, OfficeLayout.CounterSpot + Vector3.up * 1.5f, mask)).reason == VisionBlockReason.Visible, "柜台前站立可见");
            ok &= Expect(StealthVision.Evaluate(Query(eye, Vector3.forward, enemyFeet, OfficeLayout.CounterSpot, OfficeLayout.CounterSpot + Vector3.up * 0.7f, mask)).reason == VisionBlockReason.Occluded, "柜台前下蹲被挡住");
            Vector3 hidden = new Vector3(6.4f, 0f, 1.2f);
            Vector3 wallEye = new Vector3(11.2f, 1.32f, 1.2f);
            ok &= Expect(StealthVision.Evaluate(Query(wallEye, Vector3.left, new Vector3(11.2f, 0f, 1.2f), hidden, hidden + Vector3.up * 1.5f, mask)).reason == VisionBlockReason.Occluded, "高隔断挡住站立");
            ok &= Expect(StealthVision.Evaluate(Query(wallEye, Vector3.left, new Vector3(11.2f, 0f, 1.2f), hidden, hidden + Vector3.up * 0.7f, mask)).reason == VisionBlockReason.Occluded, "高隔断挡住下蹲");

            float hear = Vector3.Distance(OfficeLayout.Type1Post, OfficeLayout.VentExit);
            float mouth = Vector3.Distance(OfficeLayout.Type1Post, OfficeLayout.VentMouth);
            ok &= Expect(hear < OfficeLayout.Type1HearRadius, "出口在听觉范围内 " + hear.ToString("0.00"));
            ok &= Expect(mouth > OfficeLayout.Type1HearRadius, "入口在听觉范围外 " + mouth.ToString("0.00"));
            float intel = Vector3.Distance(OfficeLayout.Type2A, OfficeLayout.Type2B);
            float outsider = Vector3.Distance(OfficeLayout.Type2A, OfficeLayout.Type2C);
            ok &= Expect(intel <= OfficeLayout.Type2IntelRadius, "侧道敌人在情报半径内 " + intel.ToString("0.00"));
            ok &= Expect(outsider > OfficeLayout.Type2IntelRadius, "对照敌人在情报半径外 " + outsider.ToString("0.00"));
            ok &= Expect(ceilingA != null && ceilingB != null && counter != null && highWall != null, "关键掩体已创建");
            return ok;
        }

        static VisionQuery Query(Vector3 eye, Vector3 forward, Vector3 selfFeet, Vector3 targetFeet, Vector3 targetPoint, int mask)
        {
            return new VisionQuery
            {
                eyePosition = eye,
                forward = forward,
                selfFlatPosition = selfFeet,
                targetFlatPosition = targetFeet,
                targetPoint = targetPoint,
                maxDistance = 8f,
                fullViewAngle = 90f,
                occlusionMask = mask
            };
        }

        static bool Fits(Vector3 feet, float height, float radius)
        {
            Vector3 bottom = feet + Vector3.up * (radius + 0.02f);
            Vector3 top = feet + Vector3.up * (height - radius);
            return !Physics.CheckCapsule(bottom, top, radius, 1 << StealthLayers.ObstacleIndex, QueryTriggerInteraction.Ignore);
        }

        static bool Expect(bool pass, string label)
        {
            Debug.Log((pass ? "[Office] PASS " : "[Office] FAIL ") + label);
            return pass;
        }

        static string IdOf(EnemyAgent agent)
        {
            return agent != null ? agent.instanceId : "缺失";
        }

        static EnemyAgent PlaceFromLibrary(EnemyLibrary library, int typeId, Transform parent, string id, Vector3 position, Vector3 forward, Vector3[] points, float[] pauses, Transform routes, Material pointMat, PrototypePlayerController player)
        {
            GameObject prefab = library != null ? library.PrefabFor(typeId) : null;
            if (prefab == null)
            {
                Debug.LogError("[Office] 敌人库没有类型 " + typeId + " 的预制体，无法生成 " + id);
                return null;
            }

            return PlaceEnemy(prefab, parent, id, position, forward, points, pauses, routes, pointMat, player);
        }

        static bool ExpectSpawn(EnemyAgent agent, int typeId, EnemyLibrary library, Vector3 spawn, Vector3[] points, float[] pauses)
        {
            if (agent == null)
                return Expect(false, "类型 " + typeId + " 没有生成");

            EnemyLibraryEntry entry = library.Find(typeId);
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(agent.gameObject);
            bool prefab = entry != null && source == entry.prefab;
            bool profile = agent.profile != null && entry != null && agent.profile == entry.profile && agent.TypeId == typeId;
            bool placed = (agent.transform.position - spawn).sqrMagnitude < 0.0001f;
            bool route = agent.waypoints != null && agent.waypoints.Length == points.Length && points.Length == pauses.Length;
            if (route)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    PatrolWaypoint waypoint = agent.waypoints[i];
                    Vector3 expected = points[i] + Vector3.up * 0.12f;
                    if (waypoint == null
                        || (waypoint.transform.position - expected).sqrMagnitude > 0.0001f
                        || Mathf.Abs(waypoint.pauseSeconds - pauses[i]) > 0.001f)
                    {
                        route = false;
                        break;
                    }
                }
            }

            bool id = !string.IsNullOrEmpty(agent.instanceId);
            return Expect(prefab && profile && placed && route && id,
                agent.instanceId + " 类型" + agent.TypeId
                + " 出生" + agent.transform.position.ToString("0.00")
                + " 路线" + (agent.waypoints != null ? agent.waypoints.Length : 0)
                + " 预制体=" + prefab + " 配置=" + profile + " 位置=" + placed + " 路线=" + route);
        }

        static EnemyAgent PlaceEnemy(GameObject prefab, Transform parent, string id, Vector3 position, Vector3 forward, Vector3[] points, float[] pauses, Transform routes, Material pointMat, PrototypePlayerController player)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = id;
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            EnemyAgent agent = instance.GetComponent<EnemyAgent>();
            agent.instanceId = id;
            agent.targetComponent = player;
            agent.waypoints = Points(routes, id, points, pauses, pointMat);
            agent.GetComponent<NavMeshAgent>().enabled = false;
            return agent;
        }

        static PatrolWaypoint[] Points(Transform parent, string id, Vector3[] points, float[] pauses, Material mat)
        {
            var result = new PatrolWaypoint[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = id + "_Point" + i;
                go.transform.SetParent(parent, false);
                go.transform.position = points[i] + Vector3.up * 0.12f;
                go.transform.localScale = Vector3.one * 0.22f;
                go.layer = 2;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = mat;
                PatrolWaypoint waypoint = go.AddComponent<PatrolWaypoint>();
                waypoint.pauseSeconds = pauses[i];
                result[i] = waypoint;
            }

            return result;
        }

        static GameObject SaveEnemyPrefab(string name, EnemyProfile profile, Material body, Material nose, int layer)
        {
            var root = new GameObject(name);
            root.layer = layer;
            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 1f, 0f);
            collider.height = 2f;
            collider.radius = 0.35f;
            NavMeshAgent nav = root.AddComponent<NavMeshAgent>();
            nav.enabled = false;
            Rigidbody bodyRb = root.AddComponent<Rigidbody>();
            bodyRb.isKinematic = true;
            bodyRb.useGravity = false;
            EnemyAgent agent = root.AddComponent<EnemyAgent>();
            agent.profile = profile;
            GameObject bodyGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyGo.name = "Body";
            bodyGo.transform.SetParent(root.transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 1f, 0f);
            bodyGo.transform.localScale = new Vector3(0.7f, 1f, 0.7f);
            bodyGo.layer = layer;
            Object.DestroyImmediate(bodyGo.GetComponent<Collider>());
            bodyGo.GetComponent<Renderer>().sharedMaterial = body;
            agent.bodyRenderer = bodyGo.GetComponent<Renderer>();
            var eye = new GameObject("Eye");
            eye.transform.SetParent(root.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.32f, 0.15f);
            agent.eyePoint = eye.transform;
            GameObject noseGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            noseGo.name = "Nose";
            noseGo.transform.SetParent(root.transform, false);
            noseGo.transform.localPosition = new Vector3(0f, 1.45f, 0.48f);
            noseGo.transform.localScale = new Vector3(0.16f, 0.12f, 0.32f);
            noseGo.layer = layer;
            Object.DestroyImmediate(noseGo.GetComponent<Collider>());
            noseGo.GetComponent<Renderer>().sharedMaterial = nose;
            AttachVisual(root.transform, "Assets/Prefabs/LowPoly/EnemyVisual.prefab");
            string path = PrefabFolder + "/" + name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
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

        static void Prop(Transform parent, string name, Vector3 position, OfficeProp.Kind kind, OfficeSession session, OfficeDoor door, ElectricWaterZone water, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = kind == OfficeProp.Kind.Bulletin ? new Vector3(1.1f, 0.8f, 0.08f) : Vector3.one * 0.35f;
            go.layer = 2;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            SphereCollider trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.9f;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            OfficeProp prop = go.AddComponent<OfficeProp>();
            prop.kind = kind;
            prop.session = session;
            prop.door = door;
            prop.water = water;
        }

        static Light CreatePoint(Transform parent, string name, Vector3 position, Color color, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = 9f;
            light.shadows = LightShadows.None;
            return light;
        }

        static void Label(Transform parent, string text, Vector3 position)
        {
            Label(parent, text, position, new Color(0.95f, 0.95f, 0.9f), 0.12f);
        }

        static void Label(Transform parent, string text, Vector3 position, Color color, float size)
        {
            var go = new GameObject(text);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            // 朝向交给 BillboardText 每帧跟相机；这里给个初始值避免首帧跳变。
            // 原来写死 Euler(35, 225, 0)，而相机 yaw 是 0，225° 正好把字转成背面（镜像）。
            go.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
            TextMesh mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.characterSize = size;
            mesh.fontSize = 48;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
                mesh.font = font;
            go.AddComponent<StealthPrototype.BillboardText>();
        }

        static void PickupProp(Transform parent, string name, Vector3 position, string itemId, int quantity, string prompt, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.30f;
            go.layer = 2;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            SphereCollider trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 1.0f;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                Material mat = new Material(Shader.Find("Standard"));
                mat.color = color;
                r.sharedMaterial = mat;
            }
            ItemPickupProp pickup = go.AddComponent<ItemPickupProp>();
            pickup.itemId = itemId;
            pickup.quantity = quantity;
            pickup.promptLabel = prompt;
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

        static NavMeshData Bake(Transform level, Transform[] notWalkable)
        {
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            for (int i = 0; i < notWalkable.Length; i++)
            {
                if (notWalkable[i] == null)
                    continue;
                markups.Add(new NavMeshBuildMarkup
                {
                    root = notWalkable[i],
                    overrideArea = true,
                    area = 1
                });
            }

            int mask = (1 << 0) | (1 << StealthLayers.ObstacleIndex);
            var bounds = new Bounds(new Vector3(4f, 0f, 4f), new Vector3(52f, 16f, 40f));
            NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.35f;
            settings.agentHeight = 1.6f;
            settings.agentSlope = 40f;
            settings.agentClimb = 0.25f;
            settings.minRegionArea = 0.5f;
            Debug.Log("[Office] 导航源数量 " + sources.Count);
            return NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        }

        static EnemyProfile CreateType1()
        {
            var profile = ScriptableObject.CreateInstance<EnemyProfile>();
            profile.typeId = 1;
            profile.displayName = "听觉哨卫";
            profile.sense = EnemySenseKind.Hearing;
            profile.hearRadius = OfficeLayout.Type1HearRadius;
            profile.canSendIntel = false;
            profile.canReceiveIntel = false;
            profile.investigateBait = true;
            profile.baitNoticeRadius = OfficeLayout.Type1HearRadius;
            profile.canBeAssassinated = false;
            profile.immuneToFlash = true;
            profile.maxHealth = 3f;
            profile.chaseSpeed = 3.8f;
            profile.patrolSpeed = 2f;
            profile.loseClueDuration = 10f;
            profile.confirmDelay = 3f;
            profile.attackRange = 1.7f;
            profile.attackWindup = 0.6f;
            profile.attackRecovery = 1.15f;
            profile.bodyColor = new Color(0.42f, 0.18f, 0.62f);
            return profile;
        }

        static EnemyProfile CreateType2()
        {
            var profile = ScriptableObject.CreateInstance<EnemyProfile>();
            profile.typeId = 2;
            profile.displayName = "巡逻员";
            profile.sense = EnemySenseKind.Vision;
            profile.viewDistance = 8f;
            profile.viewAngle = 90f;
            profile.immediateDistance = 2f;
            profile.confirmDelay = 3f;
            profile.lostToSearch = 6f;
            profile.loseClueDuration = 10f;
            profile.intelRadius = OfficeLayout.Type2IntelRadius;
            profile.canSendIntel = true;
            profile.canReceiveIntel = true;
            profile.joinChaseDistance = 4.5f;
            profile.investigateBait = true;
            profile.baitNoticeRadius = 8f;
            profile.canBeAssassinated = true;
            profile.immuneToFlash = false;
            profile.maxHealth = 3f;
            profile.bodyColor = new Color(0.78f, 0.16f, 0.14f);
            return profile;
        }

        static EnemyProfile SaveProfile(string path, EnemyProfile created)
        {
            EnemyProfile existing = AssetDatabase.LoadAssetAtPath<EnemyProfile>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(created, path);
                return created;
            }

            EditorUtility.CopySerialized(created, existing);
            Object.DestroyImmediate(created);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static EnemyLibrary SaveLibrary(EnemyProfile type1, GameObject type1Prefab, EnemyProfile type2, GameObject type2Prefab)
        {
            string path = ProfileFolder + "/EnemyLibrary.asset";
            EnemyLibrary library = AssetDatabase.LoadAssetAtPath<EnemyLibrary>(path);
            if (library == null)
            {
                if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
                    AssetDatabase.DeleteAsset(path);
                library = ScriptableObject.CreateInstance<EnemyLibrary>();
                AssetDatabase.CreateAsset(library, path);
            }

            if (library.entries == null)
                library.entries = new List<EnemyLibraryEntry>();
            library.entries.Clear();
            library.entries.Add(new EnemyLibraryEntry { typeId = 1, profile = type1, prefab = type1Prefab });
            library.entries.Add(new EnemyLibraryEntry { typeId = 2, profile = type2, prefab = type2Prefab });
            EditorUtility.SetDirty(library);
            Expect(library.PrefabFor(1) == type1Prefab && library.ProfileFor(1) == type1 && type1.typeId == 1, "敌人库类型1");
            Expect(library.PrefabFor(2) == type2Prefab && library.ProfileFor(2) == type2 && type2.typeId == 2, "敌人库类型2");
            return library;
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

        static Material FadeMaterial(string name, Color color)
        {
            Material material = GetMaterial(name, color);
            material.SetFloat("_Mode", 2f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
            material.SetOverrideTag("RenderType", "Transparent");
            material.color = color;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void AddBuildScene(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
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
    }

    [InitializeOnLoad]
    static class OfficeSceneBuildOnce
    {
        static OfficeSceneBuildOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Assets/Scenes/EnemyTest_Office.unity");
                string flag = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp/rebuild-office.txt");
                bool requested = File.Exists(flag);
                if (File.Exists(full) && !requested)
                    return;
                if (requested)
                    File.Delete(flag);
                OfficeSceneBuilder.Build(false);
            };
        }
    }
}
