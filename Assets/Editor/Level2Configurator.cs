using System.Collections.Generic;
using System.IO;
using StealthPrototype;
using StealthPrototype.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 关卡2「加班夜」配置生成器。
/// 依据《关卡2_敌人与道具配置文档.docx》v1.0：
///  - 16 名敌人（V1–V10 视觉 / H1–H6 听觉），世界坐标路径、速度、初始朝向按 7.2 表。
///  - 37 件道具，世界坐标按 4.2 / 7.3 表，用仓库确定模型（USBDrive/Mug/Bandage/BadgeCard）。
///  - 玩家用关卡一同款 Player_Voxel（体型/动作一致）。
/// 敌人与玩家复用关卡一 prefab，保证模型与动画口径一致。
/// </summary>
public static class Level2Configurator
{
    const string ScenePath = "Assets/Scenes/level2.unity";
    const string VPrefab = "Assets/Prefabs/Enemies/EnemyType2.prefab"; // 视觉型 type2
    const string HPrefab = "Assets/Prefabs/Enemies/EnemyType1.prefab"; // 听觉型 type1
    const string PlayerPrefab = "Assets/Prefabs/Player/Player_Voxel.prefab";
    const string VProfile = "Assets/Settings/Enemies/EnemyType2.asset";
    const string HProfile = "Assets/Settings/Enemies/EnemyType1.asset";
    const string ModelDir = "Assets/Art/unity_fbx_ready/Prefabs/";
    const string ProfileDir = "Assets/Settings/Enemies/Level2";

    class EnemySpec
    {
        public string id;
        public bool visual;
        public float yaw;
        public float speed;
        public Vector2[] pts; // (x, z)
    }

    class ItemSpec
    {
        public string id;
        public string itemId;   // 道具库 id
        public string model;    // prefab/fbx 相对 ModelDir
        public string prompt;
        public float x, z, y;
        public float size;
    }

    static EnemySpec E(string id, bool v, float yaw, float speed, params float[] xz)
    {
        var pts = new Vector2[xz.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(xz[i * 2], xz[i * 2 + 1]);
        return new EnemySpec { id = id, visual = v, yaw = yaw, speed = speed, pts = pts };
    }

    static List<EnemySpec> Enemies()
    {
        return new List<EnemySpec>
        {
            E("V1", true, 180, 1.6f, -0.5f,9.3f, -0.5f,-6.4f),
            E("V2", true, 0,   1.8f, 48.2f,-15.6f, 48.2f,11.1f),
            E("V3", true, 90,  1.6f, 24.6f,14.3f, 51.2f,14.3f),
            E("H1", false,0,   1.4f, 24.6f,-1.0f, 51.2f,-1.0f),
            E("H2", false,0,   1.4f, 58.0f,-7.4f, 80.8f,-7.4f, 80.8f,0.4f, 94.6f,0.4f),
            E("V4", true, 180, 1.8f, 109.9f,13.9f, 109.9f,37.1f),
            E("H3", false,0,   1.2f, 105.3f,28.9f, 105.3f,21.0f),
            E("V5", true, 0,   1.8f, 92.7f,59.8f, 92.7f,100.8f),
            E("V6", true, 0,   1.8f, 144.8f,59.8f, 144.8f,100.0f),
            E("V7", true, 90,  1.8f, 103.9f,77.6f, 137.3f,77.6f),
            E("H4", false,0,   1.4f, 117.6f,91.2f, 117.6f,62.7f),
            E("V8", true, 180, 1.6f, 125.6f,50.6f, 140.2f,50.6f),
            E("V9", true, 0,   1.6f, 124.7f,23.5f, 138.4f,23.5f),
            E("H6", false,0,   1.2f, 145.5f,28.2f, 145.5f,21.0f),
            E("V10",true, 180, 1.6f, 137.1f,12.5f, 137.1f,-6.7f),
            E("H5", false,0,   1.2f, 130.9f,6.5f, 130.9f,-5.7f),
        };
    }

    static ItemSpec I(string id, string itemId, string model, string prompt, float x, float z, float y = 0.6f, float size = 0.3f)
    {
        return new ItemSpec { id = id, itemId = itemId, model = model, prompt = prompt, x = x, z = z, y = y, size = size };
    }

    static List<ItemSpec> Items()
    {
        const string usb = "USBDrive/USBDrive.fbx";
        const string mug = "Mug/Mug.fbx";
        const string ban = "Bandage/Bandage.prefab";
        const string card = "BadgeCard/BadgeCard.prefab";
        const string seal = "BadgeBody/BadgeBody.fbx"; // 复核章：工牌主体块状，近似印章
        const string usbId = "talisman";       // 一次性暗杀（效果=背后暗杀）
        const string mugId = "bait";           // 投掷诱饵（效果=声音吸引）
        const string sedId = "san_patch";      // 镇静剂（最接近的消耗品）
        const string noteId = "vision_scanner";// 纸条（信息/卡片类，可拾取）
        const string stampId = "flash";        // 复核章（目标物，可拾取）
        return new List<ItemSpec>
        {
            I("U1", usbId, usb, "拾取 U盘", -12.62f,-5.47f, 0.9f),
            I("水1", mugId, mug, "拾取水杯", -11.38f,5.92f, 0.8f),
            I("纸1", noteId, card, "拾取纸条", -6.04f,5.38f),
            I("水2", mugId, mug, "拾取水杯", 10.32f,-7.43f, 0.8f),
            I("纸2", noteId, card, "拾取纸条", 15.30f,-7.61f),
            I("U2", usbId, usb, "拾取 U盘", 28.11f,-14.55f, 0.9f),
            I("水3", mugId, mug, "拾取水杯", 34.51f,-3.87f, 0.8f),
            I("水4", mugId, mug, "拾取水杯", 23.49f,-6.36f, 0.8f),
            I("S1", sedId, ban, "拾取镇静剂", 24.55f,9.30f),
            I("纸3", noteId, card, "拾取纸条", 39.49f,11.44f, 0.8f),
            I("纸4", noteId, card, "拾取纸条", 37.54f,-17.04f, 0.8f),
            I("水5", mugId, mug, "拾取水杯", 56.92f,5.21f, 0.8f),
            I("水6", mugId, mug, "拾取水杯", 89.65f,-6.36f, 0.8f),
            I("纸5", noteId, card, "拾取纸条", 67.24f,3.07f),
            I("U3", usbId, usb, "拾取 U盘", 114.02f,50.94f, 0.9f),
            I("水7", mugId, mug, "拾取水杯", 116.69f,8.94f, 0.9f),
            I("S2", sedId, ban, "拾取镇静剂", 116.33f,14.64f),
            I("纸6", noteId, card, "拾取纸条", 102.10f,45.25f),
            I("U4", usbId, usb, "拾取 U盘", 118.47f,76.74f, 0.9f),
            I("U5", usbId, usb, "拾取 U盘", 142.66f,91.51f, 0.9f),
            I("水8", mugId, mug, "拾取水杯", 119.89f,104.68f, 0.9f),
            I("水9", mugId, mug, "拾取水杯", 95.70f,56.28f),
            I("S3", sedId, ban, "拾取镇静剂", 91.08f,82.62f),
            I("S4", sedId, ban, "拾取镇静剂", 146.93f,76.39f),
            I("纸7", noteId, card, "拾取纸条", 114.02f,104.15f, 0.9f),
            I("纸8", noteId, card, "拾取纸条", 92.85f,91.16f),
            I("纸9", noteId, card, "拾取纸条", 145.15f,55.57f),
            I("U6", usbId, usb, "拾取 U盘", 124.16f,41.51f, 0.9f),
            I("水10",mugId, mug, "拾取水杯", 137.14f,30.65f, 0.9f),
            I("S5", sedId, ban, "拾取镇静剂", 121.67f,44.18f),
            I("纸10",noteId, card, "拾取纸条", 144.44f,41.15f, 0.8f),
            I("纸11",noteId, card, "拾取纸条", 147.99f,33.50f),
            I("S6", sedId, ban, "拾取镇静剂", 133.59f,17.66f),
            I("纸12",noteId, card, "拾取纸条", 141.59f,9.30f, 0.8f),
            I("纸13",noteId, card, "拾取纸条", 151.02f,-7.78f),
            I("纸14",noteId, card, "拾取纸条", 123.80f,19.98f, 1.2f),
            // 复核章改为独立的 OfficeProp.Key 目标物（见 BuildFlowObjects），不入道具栏
        };
    }

    [MenuItem("Tools/Stealth Prototype/Configure Level2 (Document v1.0)")]
    public static void Configure()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);

        // 清理上次配置（幂等）
        foreach (var n in new[] { "L2_Enemies", "L2_Items", "L2_Waypoints", "L2_Player", "L2_Flow" })
        {
            var old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        var enemyRoot = new GameObject("L2_Enemies").transform;
        var wpRoot = new GameObject("L2_Waypoints").transform;
        var itemRoot = new GameObject("L2_Items").transform;

        // 玩家：A 区西南楼梯间出生点（用导航面校正）
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        if (playerPrefab == null) { Debug.LogError("[L2Cfg] missing player prefab"); return; }
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.name = "L2_Player";
        var ps = Snap(new Vector3(-13f, 0f, -6f));
        player.transform.position = ps;
        player.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // 面朝东，进楼
        var pctrl = player.GetComponent<PrototypePlayerController>();
        // 体型保持 prefab 原样（visualRoot 默认 1.0，Play 实测约 2.2m，与敌人 2.6m 协调）。
        // 不可放大 visualRoot：PlayerAnimatorBridge 的 hipHeight 等偏移按 scale=1 设计，放大会被复合放大。
        if (pctrl != null)
        {
            pctrl.standHeight = 1.8f;
            pctrl.maxHealth = 6f; // 受击 6 次死（红框在 3 次时出现，见 ItemBarHud）
        }

        // 敌人
        foreach (var e in Enemies())
        {
            string prefabPath = e.visual ? VPrefab : HPrefab;
            string baseProfile = e.visual ? VProfile : HProfile;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogWarning("[L2Cfg] missing enemy prefab " + prefabPath); continue; }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = e.id;
            go.transform.SetParent(enemyRoot, false);

            var first = Snap(new Vector3(e.pts[0].x, 0f, e.pts[0].y));
            go.transform.position = first;
            go.transform.rotation = Quaternion.Euler(0f, e.yaw, 0f);

            var agent = go.GetComponent<EnemyAgent>();
            if (agent == null) { Debug.LogWarning("[L2Cfg] no EnemyAgent on " + e.id); continue; }
            agent.instanceId = e.id;
            agent.profile = MakeProfile(baseProfile, e);

            // 巡逻点（y 由导航面校正）
            var wps = new List<PatrolWaypoint>();
            for (int i = 0; i < e.pts.Length; i++)
            {
                var wgo = new GameObject(e.id + "_P" + i);
                wgo.transform.SetParent(wpRoot, false);
                wgo.transform.position = Snap(new Vector3(e.pts[i].x, 0f, e.pts[i].y));
                var w = wgo.AddComponent<PatrolWaypoint>();
                w.pauseSeconds = e.visual ? 2f : 1.8f;
                wps.Add(w);
            }
            agent.waypoints = wps.ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(agent);

            // 敌人保持关卡一原始体型（胶囊守卫约 2.0m），不缩放根节点，
            // 避免连带缩放 CapsuleCollider / NavMeshAgent 半径导致寻路异常。
        }

        // 修复穿模：所有家具 FBX 的 addColliders=0，实例本身没有碰撞体，
        // 玩家/敌人能直接穿过机柜桌椅。先补碰撞体，再统一设 Obstacle 层。
        EnsureFurnitureColliders();
        AssignObstacleLayer();

        // 道具
        foreach (var it in Items())
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + it.model);
            if (model == null) { Debug.LogWarning("[L2Cfg] missing model " + it.model); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = "Item_" + it.id;
            go.transform.SetParent(itemRoot, false);
            var ground = Snap(new Vector3(it.x, 0f, it.z));
            go.transform.position = new Vector3(it.x, ground.y + it.y, it.z);
            FitSize(go, it.size);
            var prop = go.AddComponent<ItemPickupProp>();
            prop.itemId = it.itemId;
            prop.quantity = 1;
            prop.promptLabel = it.prompt;
            prop.showRulePopupOnFirstPickup = false;

            // 常驻视觉标记：道具模型本身很小(0.3m)，俯视镜头下几乎看不见。
            // 加一个发光底座+悬浮方块，玩家远远就能发现"这里能拾取"；拾取后随子 Renderer 一起隐藏。
            AddPickupBeacon(go.transform, ItemColor(it.itemId));
        }

        // 玩家视觉层保持 1.0：PlayerAnimatorBridge 的 hipHeight/内部偏移按 scale=1 设计，
        // 任何放大都会被复合放大（2.34 时 Play 实测 5.2m、脚底悬空；1.0 时 2.22m、贴地、与敌人 2.6m 协调）。
        var bridge = player.GetComponent<StealthDemo.PlayerAnimatorBridge>();
        var visual = bridge != null && bridge.animator != null ? bridge.animator.gameObject : player;
        visual.transform.localScale = Vector3.one;
        PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);
        Debug.Log("[L2Cfg] player visual scale -> 1.0 (animator-native, no compound scaling)");

        // 可玩会话：关卡一同款 Session（没有它点 Play 不会响应交互/拾取）
        BuildSession(pctrl);

        // 可玩相机：关卡一同款跟随相机（原相机 target 为空且不跟随，导致进 Play 看不到玩家）
        SetupCamera(player.transform);

        // 流程与氛围：封条门、F→G 门、复核章盖章、出口、黄色引导线、月光窗冷光
        BuildFlowObjects();

        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) { Debug.LogError("[L2Cfg] save failed"); return; }
        AssetDatabase.SaveAssets();
        Debug.Log("[L2Cfg] CONFIGURED: enemies=" + Enemies().Count + " items=" + Items().Count);
        Verify();
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    static EnemyProfile MakeProfile(string basePath, EnemySpec e)
    {
        string dir = ProfileDir;
        if (!AssetDatabase.IsValidFolder(dir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings/Enemies"))
                AssetDatabase.CreateFolder("Assets/Settings", "Enemies");
            AssetDatabase.CreateFolder("Assets/Settings/Enemies", "Level2");
        }
        string path = dir + "/" + e.id + ".asset";
        var baseP = AssetDatabase.LoadAssetAtPath<EnemyProfile>(basePath);
        var p = AssetDatabase.LoadAssetAtPath<EnemyProfile>(path);
        if (p == null)
        {
            p = Object.Instantiate(baseP);
            p.name = e.id;
            AssetDatabase.CreateAsset(p, path);
        }
        else
        {
            EditorUtility.CopySerialized(baseP, p);
            p.name = e.id;
        }
        p.patrolSpeed = e.speed;
        p.chaseSpeed = e.visual ? 3.6f : 3.2f;
        EditorUtility.SetDirty(p);
        return p;
    }

    static Vector3 Snap(Vector3 p)
    {
        // 场景地形块分布在不同高度（地面 y≈2.2，机柜区可到 y≈95）。
        // 从多个高度向下探测导航面；要求 x/z 命中点与原坐标接近，避免被吸到别的房间。
        for (float y = -2f; y <= 108f; y += 1f)
        {
            var probe = new Vector3(p.x, y, p.z);
            if (NavMesh.SamplePosition(probe, out var hit, 1.5f, NavMesh.AllAreas)
                && Mathf.Abs(hit.position.x - p.x) < 1.2f
                && Mathf.Abs(hit.position.z - p.z) < 1.2f)
                return hit.position; // 保留导航面真实高度，敌人贴地
        }
        // 放宽水平范围，取最近导航点兜底
        if (NavMesh.SamplePosition(new Vector3(p.x, 6f, p.z), out var near, 12f, NavMesh.AllAreas))
            return near.position;
        Debug.LogWarning("[L2Cfg] off-navmesh point " + p.ToString("0.0"));
        return p;
    }

    /// <summary>
    /// 按策划图接入流程与氛围物件：
    ///  - C 区封条门（x≈118.4,z≈1.9）永久上锁，封死抄近路
    ///  - F→G 正常门（x≈149.5,z≈20.2）可交互通行
    ///  - G 区复核章（值班台，OfficeProp.Key），拿章后 HasKey
    ///  - 东墙出口（x≈163.5,z≈-3.2）OfficeDoor 上锁+LevelTransitionPoint
    ///  - 黄色引导电缆（地面折线）、月光窗冷光（E 机房北墙）
    /// </summary>
    static void BuildFlowObjects()
    {
        var root = new GameObject("L2_Flow").transform;
        var sealMat = NewMat(new Color(0.85f, 0.2f, 0.2f), false);
        var doorMat = NewMat(new Color(0.3f, 0.55f, 0.75f), false);
        var goldMat = NewMat(new Color(1f, 0.85f, 0.25f), false);
        var guideMat = NewMat(new Color(1f, 0.82f, 0.15f), false);

        // ---- 复用场景原有的两个 door prefab 实例，不再新建（避免重复门/重复交互） ----
        // 封条门 x≈118.4/z≈1.9：永久上锁，玩家永远打不开，封死抄近路
        var sealDoor = FindDoorAt(118.4f, 1.9f);
        if (sealDoor != null) ConfigureDoor(sealDoor, true, sealMat);
        else Debug.LogWarning("[L2Cfg] 未找到原场景封条门 (118.4,1.9)");

        // F→G 门 x≈149.5/z≈20.2：可交互打开
        var fgDoor = FindDoorAt(149.5f, 20.2f);
        if (fgDoor != null) ConfigureDoor(fgDoor, false, doorMat);
        else Debug.LogWarning("[L2Cfg] 未找到原场景 F→G 门 (149.5,20.2)");

        // ---- G 区复核章：值班台目标物（贴真实地面） ----
        var stampGround = Snap(new Vector3(155.29f, 0f, -3.16f));
        var stamp = MakeBox(root, "复核章", new Vector3(155.29f, stampGround.y + 1.0f, -3.16f),
            new Vector3(0.35f, 0.25f, 0.35f), goldMat, false);
        var stampProp = stamp.AddComponent<OfficeProp>();
        stampProp.kind = OfficeProp.Kind.Record; // 拿取后置 HasRecord（出口撤离要求）

        // ---- 东墙出口：视觉门框 + LevelTransitionPoint（盖章后撤离，贴真实地面） ----
        var exitGround = Snap(new Vector3(163.5f, 0f, -3.2f));
        var exit = MakeBox(root, "东墙出口", new Vector3(163.5f, exitGround.y + 1.2f, -3.2f),
            new Vector3(0.2f, 2.4f, 2.2f), doorMat, true);
        var exitDoor = exit.AddComponent<OfficeDoor>();
        exitDoor.locked = false; // 出口门为视觉门框，通行由撤离点的 HasRecord 判定
        exitDoor.blockers = new[] { exit.GetComponent<Collider>() };
        exitDoor.visuals = new[] { exit.GetComponent<Renderer>() };
        var exitProp = exit.AddComponent<OfficeProp>();
        exitProp.kind = OfficeProp.Kind.Door;
        exitProp.door = exitDoor;
        // 出口撤离点（贴门内侧，拿到章 HasKey 触发 LevelTransitionPoint）
        var exitPoint = MakeBox(root, "出口撤离点", new Vector3(162.2f, exitGround.y + 0.6f, -3.2f),
            new Vector3(0.5f, 1.2f, 1.2f), goldMat, false);
        var exitPointProp = exitPoint.AddComponent<OfficeProp>();
        exitPointProp.kind = OfficeProp.Kind.LevelExit;
        var trans = exitPoint.AddComponent<LevelTransitionPoint>();
        trans.promptLabel = "盖章撤离（进入关卡3）";
        trans.nextSceneName = "Level1Team"; // 关卡3 未建，先指向已存在场景，避免报错
        trans.requireRecord = true; // 必须先拿复核章（HasRecord）才能撤离

        // ---- 黄色引导电缆：地面折线串联 A→B→C→D→E→F→G→出口 ----
        Vector3[] guidePath = {
            new Vector3(-13f,0.12f,-6f), new Vector3(24f,0.12f,-1f), new Vector3(58f,0.12f,0f),
            new Vector3(110f,0.12f,13f), new Vector3(110f,0.12f,37f), new Vector3(130f,0.12f,60f),
            new Vector3(140f,0.12f,50f), new Vector3(135f,0.12f,20f), new Vector3(160f,0.12f,-3f),
        };
        for (int i = 0; i < guidePath.Length - 1; i++)
            MakeGuideSegment(root, Grounded(guidePath[i]), Grounded(guidePath[i + 1]), guideMat);
        // 断在封条门处（承诺后收回）
        MakeGuideSegment(root, Grounded(new Vector3(94f,0f,0f)), Grounded(new Vector3(117f,0f,1.9f)), guideMat);

        // ---- 月光窗冷光：E 机房北墙 ----
        var lamp = new GameObject("月光窗冷光");
        lamp.transform.SetParent(root, false);
        lamp.transform.position = new Vector3(118f, 4.5f, 62f);
        var l = lamp.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.6f, 0.78f, 1f);
        l.intensity = 2.2f;
        l.range = 16f;
        l.shadows = LightShadows.Soft;

        Debug.Log("[L2Cfg] FLOW built: sealDoor/FGdoor/stamp/exit/guide/moonlight");
    }

    /// <summary>按世界坐标 x/z 找场景中原有的 door 实例（可能带 (1) 后缀）。</summary>
    static GameObject FindDoorAt(float x, float z)
    {
        GameObject best = null;
        float bestD = 2.5f;
        foreach (var d in Object.FindObjectsOfType<OfficeDoor>())
        {
            float dist = Vector2.Distance(new Vector2(d.transform.position.x, d.transform.position.z), new Vector2(x, z));
            if (dist < bestD) { bestD = dist; best = d.gameObject; }
        }
        // 原场景门可能还没挂 OfficeDoor：按名字 door 找
        if (best == null)
            foreach (var go in Object.FindObjectsOfType<GameObject>())
            {
                if (!go.name.StartsWith("door")) continue;
                float dist = Vector2.Distance(new Vector2(go.transform.position.x, go.transform.position.z), new Vector2(x, z));
                if (dist < bestD) { bestD = dist; best = go; }
            }
        return best;
    }

    /// <summary>给原有门挂 OfficeDoor/OfficeProp（幂等），设置上锁状态与阻挡/视觉体。</summary>
    static void ConfigureDoor(GameObject doorGo, bool locked, Material tint)
    {
        var door = doorGo.GetComponent<OfficeDoor>();
        if (door == null) door = doorGo.AddComponent<OfficeDoor>();
        door.locked = locked;
        var cols = doorGo.GetComponentsInChildren<Collider>();
        door.blockers = cols != null && cols.Length > 0 ? cols : new[] { doorGo.GetComponent<Collider>() };
        var rens = doorGo.GetComponentsInChildren<Renderer>();
        door.visuals = rens != null && rens.Length > 0 ? rens : new[] { doorGo.GetComponent<Renderer>() };
        // 封条门染红，明确"不可通行"
        if (locked && rens != null) foreach (var r in rens) if (r != null) r.sharedMaterial = tint;
        var prop = doorGo.GetComponent<OfficeProp>();
        if (prop == null) prop = doorGo.AddComponent<OfficeProp>();
        prop.kind = OfficeProp.Kind.Door;
        prop.door = door;
    }

    static Material NewMat(Color c, bool metallic)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        return m;
    }

    static GameObject MakeBox(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }
        return go;
    }

    /// <summary>道具按类型的醒目颜色。</summary>
    static Color ItemColor(string itemId)
    {
        switch (itemId)
        {
            case "talisman": return new Color(1f, 0.82f, 0.2f);   // U盘 金
            case "bait": return new Color(0.3f, 0.6f, 1f);         // 水杯 蓝
            case "san_patch": return new Color(0.3f, 1f, 0.5f);    // 镇静剂 绿
            case "vision_scanner": return new Color(0.9f, 0.9f, 0.95f); // 纸条 白
            case "flash": return new Color(1f, 0.45f, 0.15f);      // 复核章 橙
            default: return new Color(1f, 1f, 1f);
        }
    }

    /// <summary>给道具加常驻发光标记：地面底座圆环 + 悬浮发光方块（不参与碰撞，拾取后随子物体隐藏）。</summary>
    static void AddPickupBeacon(Transform parent, Color color)
    {
        var mat = new Material(Shader.Find("Unlit/Color"));
        mat.color = color;
        // 道具父物体被 FitSize 缩放过（fbx 可能 100x），标记必须用世界尺寸 = 局部尺寸/父缩放，
        // 否则会被放大成几十米的巨块。
        Vector3 ps = parent.lossyScale;
        float invX = Mathf.Approximately(ps.x, 0f) ? 1f : 1f / ps.x;
        float invY = Mathf.Approximately(ps.y, 0f) ? 1f : 1f / ps.y;
        float invZ = Mathf.Approximately(ps.z, 0f) ? 1f : 1f / ps.z;

        // 悬浮发光方块（在道具模型上方，最醒目），用 SetParent(worldPositionStays=true) 后设世界缩放
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "拾取标记";
        cube.transform.SetParent(parent, true);
        cube.transform.position = parent.position + Vector3.up * 0.95f;
        cube.transform.rotation = Quaternion.identity;
        cube.transform.localScale = new Vector3(0.42f * invX, 0.42f * invY, 0.42f * invZ);
        var col = cube.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        cube.GetComponent<Renderer>().sharedMaterial = mat;

        // 地面底座圆环（扁圆柱）
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "拾取底座";
        ring.transform.SetParent(parent, true);
        ring.transform.position = parent.position - Vector3.up * 0.35f;
        ring.transform.rotation = Quaternion.identity;
        ring.transform.localScale = new Vector3(0.7f * invX, 0.04f * invY, 0.7f * invZ);
        var col2 = ring.GetComponent<Collider>();
        if (col2 != null) Object.DestroyImmediate(col2);
        ring.GetComponent<Renderer>().sharedMaterial = mat;
    }

    /// <summary>把路径点贴到真实地面高度再加少量抬高（避免电缆埋地下）。</summary>
    static Vector3 Grounded(Vector3 p)
    {
        var g = Snap(new Vector3(p.x, 0f, p.z));
        return new Vector3(p.x, g.y + 0.12f, p.z);
    }

    static void MakeGuideSegment(Transform parent, Vector3 a, Vector3 b, Material mat)
    {
        var mid = (a + b) * 0.5f;
        var len = Vector3.Distance(a, b);
        var go = MakeBox(parent, "引导电缆", mid, new Vector3(0.12f, 0.03f, len), mat, false);
        go.transform.rotation = Quaternion.LookRotation(b - a, Vector3.up);
    }

    /// <summary>
    /// 把场景静态物件（房间/家具/墙体）的非 trigger 碰撞体设为 Obstacle 层，
    /// 让视觉遮挡与投掷障碍检测生效；跳过角色/敌人/道具/玩家。
    /// </summary>
    static void AssignObstacleLayer()
    {
        int obstacle = LayerMask.NameToLayer(StealthLayers.Obstacle);
        if (obstacle < 0) { Debug.LogWarning("[L2Cfg] no Obstacle layer"); return; }
        int n = 0;
        // 遍历场景所有非 trigger 碰撞体：含 5 个关卡根、独立机柜/家具实例、房间模板。
        // 跳过地面（导航烘焙用）、角色、道具、交互物。
        foreach (var c in Object.FindObjectsOfType<Collider>(true))
        {
            if (c.isTrigger) continue;
            var go = c.gameObject;
            // 角色 / 道具 / 交互流程物：跳过
            if (c.GetComponentInParent<EnemyAgent>() != null
                || c.GetComponentInParent<PrototypePlayerController>() != null
                || c.GetComponentInParent<ItemPickupProp>() != null
                || c.GetComponentInParent<OfficeSession>() != null) continue;
            if (go.name.StartsWith("L2_Flow") || go.transform.root.name.StartsWith("L2_Flow")) continue;
            // 地面保留默认层（NavMeshSurface 按碰撞体收集，且地面不需要遮挡判定）
            if (go.name.StartsWith("Ground")) continue;
            go.layer = obstacle;
            n++;
        }
        Debug.Log("[L2Cfg] obstacle colliders set=" + n);
    }

    /// <summary>
    /// 家具 FBX 导入时 addColliders=0，实例没有碰撞体 → 玩家/敌人穿过机柜桌椅。
    /// 给场景中"有 Renderer 但整棵树无非-trigger Collider"的静态家具补一个贴合 BoxCollider。
    /// 地面/角色/道具/交互物已有碰撞体或需保持无碰撞，均跳过。
    /// </summary>
    static void EnsureFurnitureColliders()
    {
        int added = 0;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            // 跳过动态/功能对象
            if (root.name.StartsWith("L2_") || root.name == "Session"
                || root.GetComponent<EnemyAgent>() != null
                || root.GetComponent<PrototypePlayerController>() != null
                || root.GetComponent<OfficeSession>() != null) continue;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) continue;

            // 已有非 trigger 碰撞体则跳过（地面、房间模板等）
            bool hasCollider = false;
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger) { hasCollider = true; break; }
            if (hasCollider) continue;

            // 计算整体包围盒（转 local 给 BoxCollider）
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            if (b.size.x < 0.05f || b.size.y < 0.05f || b.size.z < 0.05f) continue;

            var box = root.AddComponent<BoxCollider>();
            box.center = root.transform.InverseTransformPoint(b.center);
            box.size = new Vector3(
                b.size.x / Mathf.Max(0.001f, Mathf.Abs(root.transform.lossyScale.x)),
                b.size.y / Mathf.Max(0.001f, Mathf.Abs(root.transform.lossyScale.y)),
                b.size.z / Mathf.Max(0.001f, Mathf.Abs(root.transform.lossyScale.z)));
            root.layer = LayerMask.NameToLayer(StealthLayers.Obstacle); // 立即设层，遮挡判定生效
            added++;
        }
        Debug.Log("[L2Cfg] furniture colliders added=" + added);
    }

    /// <summary>把视觉层缩放到指定身高（取所有启用 Renderer 的合并 bounds）。</summary>
    static void FitHeight(GameObject go, float targetHeight)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float h = b.size.y;
        if (h <= 0.01f) return;
        go.transform.localScale *= targetHeight / h;
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        Debug.Log("[L2Cfg] fit " + go.name + " " + h.ToString("0.00") + " -> " + targetHeight.ToString("0.00"));
    }

    /// <summary>关卡一同款跟随相机：绑定玩家、正交跟随、解除原父节点。</summary>
    static void SetupCamera(Transform player)
    {
        var camGo = GameObject.Find("Main Camera");
        if (camGo == null) camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(null, true); // 解除缩放父节点
        camGo.transform.localScale = Vector3.one;
        var cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        // 关卡一最新版（RegistrationLayout.Apply）相机口径：拉远、更平，适配放大后的体型
        cam.orthographic = true;
        cam.orthographicSize = 12f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 300f;
        if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
        var follow = camGo.GetComponent<StealthFollowCamera>();
        if (follow == null) follow = camGo.AddComponent<StealthFollowCamera>();
        follow.target = player;
        follow.distance = 31f;
        follow.pitch = 32f;
        follow.yaw = 45f;
        follow.orthographicSize = 12f;
        follow.lookHeight = 1.05f;
        // 立即按新参数摆位，避免进 Play 首帧仍用旧位置
        var rot = Quaternion.Euler(follow.pitch, follow.yaw, 0f);
        camGo.transform.SetPositionAndRotation(
            player.position + Vector3.up * follow.lookHeight - rot * Vector3.forward * follow.distance, rot);
        // 玩家控制器也认这个相机
        var pctrl = player != null ? player.GetComponent<PrototypePlayerController>() : null;
        if (pctrl != null) pctrl.viewCamera = cam;
        Debug.Log("[L2Cfg] CAMERA bound to player");
    }

    /// <summary>关卡一同款会话：OfficeSession + ItemSystemController 互相绑定玩家。</summary>
    static void BuildSession(PrototypePlayerController player)
    {
        var old = GameObject.Find("Session");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("Session");
        var session = go.AddComponent<OfficeSession>();
        session.player = player;
        var items = go.AddComponent<ItemSystemController>();
        items.session = session;
        items.player = player;
        session.itemSystem = items;
        // 红框/道具 HUD：没有它受击红框不会出现，重开幂等补挂
        if (go.GetComponent<StealthPrototype.Items.ItemBarHud>() == null)
            go.AddComponent<StealthPrototype.Items.ItemBarHud>();
        Debug.Log("[L2Cfg] SESSION built");
    }

    static void FitSize(GameObject go, float target)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (maxDim <= 0.001f) return;
        go.transform.localScale *= target / maxDim;
    }

    [MenuItem("Tools/Stealth Prototype/Verify Level2 Config")]
    public static void Verify()
    {
        var agents = Object.FindObjectsOfType<EnemyAgent>();
        var picks = Object.FindObjectsOfType<ItemPickupProp>();
        int visual = 0, hearing = 0, wpBad = 0, wpTotal = 0;
        foreach (var a in agents)
        {
            bool v = a.profile != null && a.profile.sense == EnemySenseKind.Vision;
            if (v) visual++; else hearing++;
            if (a.waypoints == null) continue;
            foreach (var w in a.waypoints)
            {
                if (w == null) continue;
                wpTotal++;
                var p = w.transform.position;
                bool ok = false;
                for (float y = -2f; y <= 108f && !ok; y += 1f)
                {
                    var probe = new Vector3(p.x, y, p.z);
                    ok = NavMesh.SamplePosition(probe, out var hit, 1.5f, NavMesh.AllAreas)
                         && Mathf.Abs(hit.position.x - p.x) < 1.2f && Mathf.Abs(hit.position.z - p.z) < 1.2f;
                }
                if (!ok) { wpBad++; Debug.LogWarning("[L2Verify] OFF-NAV " + a.instanceId + " " + w.name + " " + p.ToString("0.0")); }
            }
        }
        Debug.Log("[L2Verify] enemies=" + agents.Length + " (V=" + visual + ",H=" + hearing + ")"
            + " pickups=" + picks.Length + " waypoints=" + wpTotal + " offNav=" + wpBad);
    }
}
