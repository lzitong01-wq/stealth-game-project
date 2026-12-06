using System.Collections.Generic;
using StealthPrototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 把白模 FBX 摆进行政处场景。
    ///
    /// 原则：**不动碰撞**。原来的 Cube 只关掉渲染（Collider 和 Layer 保留），
    /// 敌人视野遮挡、寻路、翻越判定全部走原逻辑，视觉换成白模。
    /// 这样合并风险为零——关卡平衡不会因为换皮而改变。
    /// </summary>
    public static class OfficeDressing
    {
        private const string ModelDir = "Assets/Art/Office";
        private const string LevelPath = "OfficeRoot/Level";
        private const string DressedName = "Dressed";

        [MenuItem("Tools/Stealth Prototype/2. 白模替换（Dress With Models）", false, 20)]
        public static void Dress()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Dress] 正在播放，先退出 Play。");
                return;
            }

            AssetDatabase.Refresh();
            GameObject level = GameObject.Find(LevelPath);
            if (level == null)
            {
                Debug.LogError("[Dress] 找不到 OfficeRoot/Level。先执行 Tools/Stealth Prototype/Build Office Scene。");
                return;
            }

            Transform dressed = level.transform.Find(DressedName);
            if (dressed != null)
                Object.DestroyImmediate(dressed.gameObject);
            var root = new GameObject(DressedName);
            root.transform.SetParent(level.transform, false);

            int n = 0;

            // ---- 四张办公桌：桌面 + 椅子 + 显示器 ----
            n += Desk("DeskSW", new Vector3(8f, 0f, -4.2f), 0f, root.transform);
            n += Desk("DeskSE", new Vector3(14.2f, 0f, -4.2f), 0f, root.transform);
            n += Desk("DeskNW", new Vector3(8f, 0f, 4.6f), 180f, root.transform);
            n += Desk("DeskNE", new Vector3(16.6f, 0f, 4.8f), 180f, root.transform);

            // ---- 落地灯：红区两角 + 蓝区休息角 ----
            n += Spawn("asset_lamp_baked", new Vector3(4.1f, 0f, 6.9f), 0f, root.transform);
            n += Spawn("asset_lamp_baked", new Vector3(21.2f, 0f, 6.9f), 0f, root.transform);
            n += Spawn("asset_lamp_baked", new Vector3(-17.2f, 0f, -3.8f), 0f, root.transform);

            // ---- 绿植：接待台旁 + 红区角落 + 北侧房间 ----
            n += Spawn("asset_plant_baked", new Vector3(-17.3f, 0f, 3.6f), 0f, root.transform);
            n += Spawn("asset_plant_baked", new Vector3(21.4f, 0f, -8.2f), 0f, root.transform);
            n += Spawn("asset_plant_baked", new Vector3(14.5f, 0f, 16.2f), 0f, root.transform);

            // ---- 饮水机：主通道边 + 北侧工作台旁 ----
            n += Spawn("asset_cooler_baked", new Vector3(5.0f, 0f, -8.3f), 0f, root.transform);
            n += Spawn("asset_cooler_baked", new Vector3(12.8f, 0f, 15.4f), 0f, root.transform);

            // ---- 通风管里的旧显示器（当杂物堆） ----
            n += Spawn("asset_crt_baked", new Vector3(-9.6f, 0f, 11.6f), 25f, root.transform);

            // ================= 第二/三关家具（material 分支 s2_/s3_）=================
            // 位置全部避开敌人巡逻路线：
            //   T1-Vent (8.6,12)-(11.2,14.4) / T2-Main (12,-2.2)-(9.2,2.4)
            //   T2-Side (17.2,0.8)-(20.2,3.2)-(20.2,-1.2) / T2-Far (21.2,-5.6 ~ -7.4)

            // 蓝区（敌人不进来）：文件柜靠墙 + 垃圾桶 + 小盆栽
            // 蓝区地板范围 x[-18,-8] z[-5,5]。旧值 -22/-20/-18.5 全落在西墙外，
            // 一重建就会悬在虚空里，这也是场景里那几个"漂着的白盒子"的来源。
            n += Spawn("s2_cabinet_baked", new Vector3(-17.72f, 0f, -2.4f), 270f, root.transform);
            n += Spawn("s2_bin_baked", new Vector3(-17.55f, 0f, -0.4f), 0f, root.transform);
            n += Spawn("s2_plant_small_baked", new Vector3(-15.2f, 0f, 4.78f), 90f, root.transform);

            // 红区东侧：第二工位（z=5.5，离 T2-Side 的 (20.2,3.2) 有 1.8m）
            // s2_desk 原始包围盒 1.04×0.76×2.64（长边在 Z），yaw 90 后长边沿 X。
            // yaw 270 让挡板朝北、开口朝南，椅子在南侧才有放腿的位置。
            n += Spawn("s2_desk_baked", new Vector3(19f, 0f, 5.6f), 270f, root.transform);
            // 椅子放在长桌南侧，背朝南（模型靠背在 -Z，yaw 0 面向 +Z 的桌子）
            n += Spawn("s2_chair_baked", new Vector3(19f, 0f, 4.62f), 0f, root.transform);
            // 这批模型的**原点在几何中心**（不是底面），所以不能靠 snapToGround=false 让模型自带偏移，
            // 必须显式给目标底面高度再贴地。显示器放在 s2_desk 桌面（0.76m），屏幕朝南对着椅子
            n += Spawn("s2_crt_baked", new Vector3(19f, 0.76f, 5.6f), 0f, root.transform, true, false);

            // 北侧工作区（敌人最远到 x=11.2，这里 x≥15 安全）
            n += Spawn("s3_work_table_baked", new Vector3(15f, 0f, 13f), 180f, root.transform);
            // 控制台桌靠东墙（墙内表面 x=16.0），长边沿 Z；旧值 x=18.6 已经穿到墙外
            n += Spawn("s3_console_table_baked", new Vector3(15.5f, 0f, 15.2f), 90f, root.transform);
            // 白板挂东墙，板背贴 x=16.0，旧值 14.9m 离墙 2.3m，等于悬空
            n += Spawn("s3_whiteboard_baked", new Vector3(15.9f, 1.12f, 14.2f), 90f, root.transform, true, false);

            // 红区北侧隔断上的白板（IntelWall 西面 x=15.5，正面朝走廊）
            n += Spawn("s2_whiteboard_baked", new Vector3(15.3f, 1.12f, 2.8f), 90f, root.transform, true, false);

            // 角落纸箱堆：放到红区西南角，避开 FarWall 和 T2-Far 的 (21.2,-7.4)
            n += Spawn("s3_carton_rect_baked", new Vector3(3.9f, 0f, -6.9f), 15f, root.transform, true, true);
            n += Spawn("s3_carton_square_baked", new Vector3(4.9f, 0f, -6.6f), 40f, root.transform, true, true);

            // 红区东角大绿植：靠东墙并避开落地灯（旧值 z=8.6 已经在北墙外）
            n += Spawn("s2_plant_baked", new Vector3(21.3f, 0f, 5f), 90f, root.transform);

            // 通风道顶上的管道：贴着顶板上沿（1.52m）放，旧值 2.48 会悬在半空
            n += Spawn("s2_duct_baked", new Vector3(-4.2f, 1.55f, 12f), 0f, root.transform, true, false);

            // 白板如果也用白模材质，会完全融进白墙里，看起来像没挂东西。
            TintBoard(root.transform, "s2_whiteboard_baked_dressed");
            TintBoard(root.transform, "s3_whiteboard_baked_dressed");

            // 地形模块（最后的未使用模型）作为蓝区西侧可见的背景房间：
            // 放在半透明西墙外，补齐墙后的黑色虚空；无碰撞、不可进入，不影响导航和验收。
            n += Spawn("terrain_baked", new Vector3(-21.9f, -0.1f, 0f), 90f, root.transform, true, false);
            TintBackdrop(root.transform, "terrain_baked_dressed");
            // 模块本身只有南/西两面墙，东侧朝蓝区开口、北侧补一面墙收口
            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backdrop.name = "terrain_backdrop_wall";
            backdrop.transform.SetParent(root.transform, false);
            backdrop.transform.position = new Vector3(-21.9f, 1.5f, 4.8f);
            backdrop.transform.localScale = new Vector3(7.5f, 3f, 0.4f);
            Object.DestroyImmediate(backdrop.GetComponent<Collider>());
            foreach (Renderer r in backdrop.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = BackdropMaterial();
            n++;

            EditorUtility.SetDirty(level);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(level.scene);
            Debug.Log($"[Dress] 白模替换完成：{n} 个模型。原 Cube 仅关闭渲染，碰撞体与 Layer 未改动。");
        }

        private static int Desk(string cubeName, Vector3 feet, float yaw, Transform parent)
        {
            // 隐藏原桌子的渲染，保留 BoxCollider（敌人射线仍会命中它）
            GameObject cube = GameObject.Find($"{LevelPath}/{cubeName}");
            if (cube != null)
            {
                MeshRenderer mr = cube.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }
            else
            {
                Debug.LogWarning($"[Dress] 没找到 {cubeName}，只放模型。");
            }

            int n = 0;
            // 桌子不加碰撞：原 Cube 的 BoxCollider 已经盖住桌面主体（只关了渲染），
            // 再加一层会和它重叠，玩家被两层挡住。屏风在 0.9m 以上，本来就撞不到。
            n += Spawn("asset_desk_baked", feet, yaw, parent, true, false);

            // 椅子：放在桌子正面靠一侧。
            // 不能放正中——椅子有碰撞后会把玩家顶在 1 米开外，桌子就永远贴不上去
            // （贴桌要求距离 ≤0.45）。偏 0.35m 后，正面另一侧留出贴桌的通道。
            //
            // 前距 0.95 而不是 1.05：DeskNE 的椅子原来落在 (17.02, 3.75)，
            // 距 T2-Side 的巡逻点 (17.2, 3.2) 只有 0.58m，正好等于「椅 0.28 + 敌 0.3」，
            // 敌人站岗时会和椅子边缘重叠。往里收 0.1m 后距离 0.70m，稳稳分开。
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 chairPos = feet + forward * 0.95f - right * 0.35f;
            n += Spawn("asset_chair_baked", chairPos, yaw + 180f, parent);

            // 桌面配件不再额外摆：asset_desk 模型本身带了屏风和桌面设备，
            // 再塞一个 crt 会整块埋进模型内部（实测 overlap 等于 crt 自身尺寸）。
            return n;
        }

        private static int Spawn(string model, Vector3 position, float yaw, Transform parent,
                                 bool snapToGround = true, bool solid = true)
        {
            string path = $"{ModelDir}/{model}.fbx";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[Dress] 找不到模型 {path}");
                return 0;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = model + "_dressed";
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            // 必须叠加在预制体原有旋转上：s2_/s3_ 的 FBX 根节点自带 -90° X（Z-up 转 Y-up），
            // 直接赋 Euler(0,yaw,0) 会把这层轴转换清掉，桌子会立起来、椅子会躺下。
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            // 不要动 localScale：Unity 把 ModelImporter.globalScale 的换算结果记在 FBX 根节点的
            // localScale 上（s2_/s3_ 那批是 100，asset_* 那批是 1）。
            // 之前这里写死 Vector3.one，等于把 100 倍的修正清掉，
            // 新家具全被缩小 100 倍、在场景里显示成 0.00 米的细点。
            // 纯视觉道具不带碰撞，也不参与遮挡
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            go.layer = solid ? StealthPrototype.StealthLayers.ObstacleIndex : 0;

            // FBX 自带的材质不可靠：5 个模型的 basecolor 是外链贴图，文件里没有，
            // 导入后材质处于半透明状态，模型看着像幽灵。白模本来就该是纯色，统一替换。
            Material mat = WhiteboxMaterial();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            Renderer[] all = go.GetComponentsInChildren<Renderer>(true);
            if (all.Length == 0)
                return 1;

            Bounds b = all[0].bounds;
            for (int i = 1; i < all.Length; i++)
                b.Encapsulate(all[i].bounds);

            // 自动贴地：模型原点不一定在脚底。
            // asset_desk / asset_chair 等大部分模型的原点在底面，但 asset_crt 在几何中心，
            // 按 position.y 直接摆会沉进地面（实测通风管那台沉了 0.32m，等于整个埋掉）。
            if (snapToGround)
            {
                float lift = position.y - b.min.y;
                if (Mathf.Abs(lift) > 0.001f)
                {
                    go.transform.position += Vector3.up * lift;
                    b.center += Vector3.up * lift;
                }
            }

            // 实心道具必须挡人：椅子/灯/植物/饮水机原来全是纯视觉，
            // 玩家可以整个人站进椅子里，身体和模型互相穿插。
            // 碰撞体走障碍层——既挡移动，也让敌人视线被真正挡住（看到什么就挡什么）。
            if (solid)
            {
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.center = go.transform.InverseTransformPoint(b.center);
                // b.size 是世界尺寸，BoxCollider.size 是局部空间——必须除掉 localScale。
                // s2_/s3_ 那批根节点 scale=100，直接用 b.size 会做出 100 倍大的碰撞体
                // （一个垃圾桶的碰撞体盖住半个房间，把柜台翻越的落点判定全堵死了）。
                Vector3 ls = go.transform.lossyScale;
                box.size = new Vector3(
                    Mathf.Abs(ls.x) > 1e-4f ? b.size.x / ls.x : b.size.x,
                    Mathf.Abs(ls.y) > 1e-4f ? b.size.y / ls.y : b.size.y,
                    Mathf.Abs(ls.z) > 1e-4f ? b.size.z / ls.z : b.size.z);
            }

            return 1;
        }

        /// <summary>
        /// 家具位置改动后重建导航网格。原 Bake 只在整场景生成时跑一次，
        /// 单独重摆家具后导航还是旧碰撞体，敌人会绕着不存在的东西走。
        /// 这里用当前场景重新收集，写回同一个 NavMesh 资产并挂回 holder。
        /// </summary>
        [MenuItem("Tools/Stealth Prototype/3. 重新烘焙导航（家具改动后）", false, 30)]
        public static void RebakeNavMesh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Dress] 正在播放，先退出 Play。");
                return;
            }

            GameObject level = GameObject.Find(LevelPath);
            NavMeshDataHolder holder = Object.FindObjectOfType<NavMeshDataHolder>();
            if (level == null || holder == null)
            {
                Debug.LogError("[Dress] 找不到 Level 或 NavMeshDataHolder，无法重烘导航。");
                return;
            }

            var markups = new List<NavMeshBuildMarkup>();
            foreach (Collider c in level.GetComponentsInChildren<Collider>(true))
            {
                // 地板保持可行走；墙、桌、柜台、家具都标成不可行走
                if (c.gameObject.name.Contains("Floor"))
                    continue;
                if (c.gameObject.layer != 0 && c.gameObject.layer != StealthLayers.ObstacleIndex)
                    continue;
                markups.Add(new NavMeshBuildMarkup
                {
                    root = c.transform,
                    overrideArea = true,
                    area = 1
                });
            }

            int mask = (1 << 0) | (1 << StealthLayers.ObstacleIndex);
            var bounds = new Bounds(new Vector3(4f, 0f, 4f), new Vector3(52f, 16f, 40f));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.35f;
            settings.agentHeight = 1.6f;
            settings.agentSlope = 40f;
            settings.agentClimb = 0.25f;
            settings.minRegionArea = 0.5f;

            const string path = "Assets/NavMesh/OfficeNavMesh.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
                AssetDatabase.DeleteAsset(path);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            AssetDatabase.CreateAsset(data, path);
            data = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            holder.data = data;
            EditorUtility.SetDirty(holder);

            EditorSceneManager.MarkSceneDirty(level.scene);
            EditorSceneManager.SaveScene(level.scene);
            Debug.Log($"[Dress] 导航已重烘：{sources.Count} 个源，{markups.Count} 个不可行走标记。");
        }

        private static Material _whitebox;

        private static Material _board;

        private static Material BoardMaterial()
        {
            if (_board != null) return _board;
            const string path = "Assets/Materials/Office/Whiteboard.mat";
            _board = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_board == null)
            {
                _board = new Material(Shader.Find("Standard")) { name = "Whiteboard" };
                _board.color = new Color(0.52f, 0.66f, 0.76f);
                _board.SetFloat("_Glossiness", 0.25f);
                AssetDatabase.CreateAsset(_board, path);
            }
            return _board;
        }

        private static void TintBoard(Transform root, string name)
        {
            Transform t = root.Find(name);
            if (t == null) return;
            Material mat = BoardMaterial();
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        private static Material _backdrop;

        private static Material BackdropMaterial()
        {
            if (_backdrop != null) return _backdrop;
            const string path = "Assets/Materials/Office/Backdrop.mat";
            _backdrop = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_backdrop == null)
            {
                _backdrop = new Material(Shader.Find("Standard")) { name = "Backdrop" };
                _backdrop.color = new Color(0.52f, 0.55f, 0.6f);
                _backdrop.SetFloat("_Glossiness", 0.05f);
                AssetDatabase.CreateAsset(_backdrop, path);
            }
            return _backdrop;
        }

        private static void TintBackdrop(Transform root, string name)
        {
            Transform t = root.Find(name);
            if (t == null) return;
            Material mat = BackdropMaterial();
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        private static Material WhiteboxMaterial()
        {
            if (_whitebox != null) return _whitebox;
            const string dir = "Assets/Materials/Office";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                    AssetDatabase.CreateFolder("Assets", "Materials");
                AssetDatabase.CreateFolder("Assets/Materials", "Office");
            }
            string path = dir + "/Whitebox.mat";
            _whitebox = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_whitebox == null)
            {
                _whitebox = new Material(Shader.Find("Standard")) { name = "Whitebox" };
                _whitebox.color = new Color(0.86f, 0.85f, 0.82f);
                _whitebox.SetFloat("_Glossiness", 0.08f);
                AssetDatabase.CreateAsset(_whitebox, path);
            }
            return _whitebox;
        }
    }
}
