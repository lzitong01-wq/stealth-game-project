using System.Collections.Generic;
using System.IO;
using StealthPrototype;
using UnityEditor;
using UnityEngine;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// 给 unity_fbx_ready Prefab 接上障碍玩法：
    /// Obstacle 层 + BoxCollider（实心）/ MeshCollider（地形）/ VaultCover（可翻越矮桌）。
    /// 原则与 OfficeDressing 一致：模型负责皮，Collider + Layer 负责骨。
    /// </summary>
    public static class UnityFbxReadyObstacleBinder
    {
        public const string PrefabsFolder = UnityFbxReadyMaterialBinder.PrefabsFolder;
        public const string Root = UnityFbxReadyMaterialBinder.Root;
        const string FlagRelative = "Temp/bind-unity-fbx-ready-obstacles.txt";
        const string SceneFlagRelative = "Temp/bind-unity-fbx-ready-scene-obstacles.txt";

        enum PropKind
        {
            Solid,
            Vaultable,
            Decoration,
            Terrain
        }

        [MenuItem("Tools/Stealth Prototype/3. 配置障碍 Collider（unity_fbx_ready）", false, 30)]
        public static void BindFromMenu()
        {
            BindAll(true);
        }

        [MenuItem("Tools/Stealth Prototype/3b. 配置当前场景障碍 Collider", false, 31)]
        public static void BindActiveSceneFromMenu()
        {
            BindActiveScene(true);
        }

        public static string FlagFullPath =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, FlagRelative);

        public static string SceneFlagFullPath =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, SceneFlagRelative);

        public static void BindAll(bool logEach)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[ObstacleBind] 编辑器正在播放，跳过。");
                return;
            }

            if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            {
                Debug.LogError($"[ObstacleBind] 找不到 {PrefabsFolder}，先执行 Organize unity_fbx_ready。");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsFolder });
            int solid = 0, vault = 0, deco = 0, terrain = 0, fail = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                string baseName = Path.GetFileNameWithoutExtension(path);
                PropKind kind = Classify(baseName);

                // 优先用 parts/terrain 下的 FBX 重建，保证带材质的视觉 + 干净碰撞
                string fbxPath = FindFbxPath(baseName);
                GameObject source = fbxPath != null
                    ? AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath)
                    : AssetDatabase.LoadAssetAtPath<GameObject>(path);

                if (source == null)
                {
                    fail++;
                    Debug.LogWarning($"[ObstacleBind] 无法加载 {baseName}");
                    continue;
                }

                GameObject root = BuildConfiguredRoot(source, baseName, kind, logEach);
                if (root == null)
                {
                    fail++;
                    continue;
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);

                switch (kind)
                {
                    case PropKind.Solid: solid++; break;
                    case PropKind.Vaultable: vault++; break;
                    case PropKind.Decoration: deco++; break;
                    case PropKind.Terrain: terrain++; break;
                }

                if (logEach)
                    Debug.Log($"[ObstacleBind] {baseName} → {kind}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                $"[ObstacleBind] Prefab 完成：Solid {solid}，Vaultable {vault}，Decoration {deco}，Terrain {terrain}，失败 {fail}。");
        }

        public static void BindActiveScene(bool logEach)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[ObstacleBind] 编辑器正在播放，跳过。");
                return;
            }

            var roots = new List<GameObject>();
            for (int s = 0; s < UnityEngine.SceneManagement.SceneManager.sceneCount; s++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                scene.GetRootGameObjects(roots);
            }

            // 先收集再替换，避免遍历时改层级
            var candidates = new List<GameObject>();
            for (int i = 0; i < roots.Count; i++)
                CollectArtProps(roots[i].transform, candidates);

            int replaced = 0;
            int configured = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] == null) continue;
                int r = ReplaceOrConfigure(candidates[i], logEach);
                if (r == 1) replaced++;
                else if (r == 2) configured++;
            }

            if (replaced + configured > 0)
            {
                var active = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(active);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(active);
            }

            Debug.Log(
                $"[ObstacleBind] 当前场景：替换 FBX→Prefab {replaced}，就地补碰撞 {configured}。穿模原因通常是拖了 parts/*.fbx 而不是 Prefabs/。");
        }

        static void CollectArtProps(Transform t, List<GameObject> list)
        {
            string baseName = PropBaseName(t.name);
            if (LooksLikeArtProp(baseName))
            {
                list.Add(t.gameObject);
                return; // 不进子节点，避免拆开模型网格
            }

            for (int i = 0; i < t.childCount; i++)
                CollectArtProps(t.GetChild(i), list);
        }

        /// <returns>1=替换, 2=就地配置, 0=跳过</returns>
        static int ReplaceOrConfigure(GameObject go, bool logEach)
        {
            string baseName = PropBaseName(go.name);
            PropKind kind = Classify(baseName);
            string prefabPath = $"{PrefabsFolder}/{baseName}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            string sourcePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            bool fromFbx = !string.IsNullOrEmpty(sourcePath)
                           && sourcePath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);
            bool fromConfiguredPrefab = !string.IsNullOrEmpty(sourcePath)
                                        && sourcePath.StartsWith(PrefabsFolder, System.StringComparison.OrdinalIgnoreCase);

            // 场景里拖的是 FBX：没有 Obstacle/Collider → 换成 Prefabs/ 里配好的
            if (prefab != null && fromFbx)
            {
                ReplaceWithConfiguredPrefab(go, prefab, logEach);
                return 1;
            }

            // 已是配置 Prefab，但仍缺碰撞（旧实例）则就地补
            if (fromConfiguredPrefab || prefab == null)
            {
                bool hasSolidCollider = go.GetComponent<Collider>() != null;
                if (kind == PropKind.Decoration)
                    return 0;
                if (kind != PropKind.Decoration && hasSolidCollider
                    && go.layer == StealthLayers.ObstacleIndex && kind != PropKind.Terrain)
                    return 0;
                if (kind == PropKind.Terrain && hasSolidCollider)
                    return 0;
            }

            if (ConfigureExisting(go, kind, logEach))
                return 2;
            return 0;
        }

        static void ReplaceWithConfiguredPrefab(GameObject old, GameObject prefab, bool logEach)
        {
            Transform parent = old.transform.parent;
            int sibling = old.transform.GetSiblingIndex();
            Vector3 pos = old.transform.position;
            Quaternion rot = old.transform.rotation;
            Vector3 scale = old.transform.localScale;
            string keepName = old.name;
            var scene = old.scene;

            GameObject neu = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
            if (neu == null)
                neu = Object.Instantiate(prefab);

            neu.name = keepName;
            neu.transform.SetParent(parent, true);
            neu.transform.SetSiblingIndex(sibling);
            neu.transform.SetPositionAndRotation(pos, rot);
            neu.transform.localScale = scale;

            Object.DestroyImmediate(old);
            if (logEach)
                Debug.Log($"[ObstacleBind] 场景替换 FBX→Prefab：{keepName}");
        }

        static bool LooksLikeArtProp(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("_baked")
                   || n.StartsWith("asset_")
                   || n.StartsWith("s2_")
                   || n.StartsWith("s3_")
                   || n.StartsWith("carton_")
                   || n.StartsWith("terrain_");
        }

        static string PropBaseName(string name)
        {
            // Unity 复制后缀 " (1)" / " (2)"
            int idx = name.LastIndexOf(" (", System.StringComparison.Ordinal);
            if (idx > 0 && name.EndsWith(")", System.StringComparison.Ordinal))
            {
                string mid = name.Substring(idx + 2, name.Length - idx - 3);
                if (int.TryParse(mid, out _))
                    name = name.Substring(0, idx);
            }

            const string dressed = "_dressed";
            if (name.EndsWith(dressed))
                return name.Substring(0, name.Length - dressed.Length);
            return name;
        }

        // unity_fbx_ready 这批模型在 Prefab 里统一用 0.02（与 Organize 生成的实例一致）
        const float ArtPrefabScale = 0.02f;

        static GameObject BuildConfiguredRoot(GameObject source, string baseName, PropKind kind, bool logEach)
        {
            GameObject root = PrefabUtility.InstantiatePrefab(source) as GameObject;
            if (root == null)
                root = Object.Instantiate(source);
            root.name = baseName;

            if (PrefabUtility.IsPartOfPrefabInstance(root))
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Unpack 后常丢掉模型根缩放；这批资源统一 0.02（与 Organize 生成的 Prefab 一致）
            root.transform.localScale = Vector3.one * ArtPrefabScale;

            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            VaultCover oldVault = root.GetComponent<VaultCover>();
            if (oldVault != null)
                Object.DestroyImmediate(oldVault);

            Physics.SyncTransforms();
            ApplyPropSetup(root, kind, logEach);
            return root;
        }

        static bool ConfigureExisting(GameObject go, PropKind kind, bool logEach)
        {
            // 已有手工配置时仍重建碰撞，避免旧 MeshCollider / 错误 Layer
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                // 只清本物体树上的；子 Prefab 一并清掉，避免双层
                Object.DestroyImmediate(c);
            }

            VaultCover oldVault = go.GetComponent<VaultCover>();
            if (oldVault != null)
                Object.DestroyImmediate(oldVault);

            ApplyPropSetup(go, kind, logEach);
            EditorUtility.SetDirty(go);
            return true;
        }

        static void ApplyPropSetup(GameObject go, PropKind kind, bool logEach)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Debug.LogWarning($"[ObstacleBind] {go.name} 没有 Renderer，跳过碰撞。");
                go.layer = 0;
                return;
            }

            Bounds world = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                world.Encapsulate(renderers[i].bounds);

            switch (kind)
            {
                case PropKind.Decoration:
                    go.layer = 0;
                    SetLayerRecursively(go.transform, 0);
                    break;

                case PropKind.Terrain:
                    // 地形：MeshCollider 走路；Default 层，避免地面吃掉遮挡射线
                    go.layer = 0;
                    SetLayerRecursively(go.transform, 0);
                    MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
                    int meshes = 0;
                    for (int i = 0; i < filters.Length; i++)
                    {
                        if (filters[i].sharedMesh == null) continue;
                        MeshCollider mc = filters[i].gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = filters[i].sharedMesh;
                        mc.convex = false;
                        meshes++;
                    }
                    if (meshes == 0)
                    {
                        // 兜底 Box
                        BoxCollider box = go.AddComponent<BoxCollider>();
                        box.center = go.transform.InverseTransformPoint(world.center);
                        box.size = AbsSize(go.transform, world.size);
                    }
                    break;

                case PropKind.Vaultable:
                    go.layer = StealthLayers.ObstacleIndex;
                    SetLayerRecursively(go.transform, StealthLayers.ObstacleIndex);
                    AddBoundsBox(go, world);
                    if (go.GetComponent<VaultCover>() == null)
                        go.AddComponent<VaultCover>();
                    break;

                default: // Solid
                    go.layer = StealthLayers.ObstacleIndex;
                    SetLayerRecursively(go.transform, StealthLayers.ObstacleIndex);
                    AddBoundsBox(go, world);
                    break;
            }
        }

        static void AddBoundsBox(GameObject go, Bounds world)
        {
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(world.center);
            box.size = AbsSize(go.transform, world.size);
        }

        static Vector3 AbsSize(Transform t, Vector3 worldSize)
        {
            Vector3 lossy = t.lossyScale;
            float sx = Mathf.Abs(lossy.x) < 1e-5f ? 1f : Mathf.Abs(lossy.x);
            float sy = Mathf.Abs(lossy.y) < 1e-5f ? 1f : Mathf.Abs(lossy.y);
            float sz = Mathf.Abs(lossy.z) < 1e-5f ? 1f : Mathf.Abs(lossy.z);
            return new Vector3(
                Mathf.Abs(worldSize.x / sx),
                Mathf.Abs(worldSize.y / sy),
                Mathf.Abs(worldSize.z / sz));
        }

        static void SetLayerRecursively(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
                SetLayerRecursively(t.GetChild(i), layer);
        }

        static PropKind Classify(string name)
        {
            string n = name.ToLowerInvariant();

            if (n.Contains("terrain"))
                return PropKind.Terrain;

            // 挂钟：纯装饰，不挡路不挡视线
            if (n.Contains("clock"))
                return PropKind.Decoration;

            // 可翻越矮台 / 工作台 / 控制台桌
            if (n.Contains("work_table")
                || n.Contains("console_table")
                || n.Contains("lowcounter")
                || n.Contains("low_counter"))
                return PropKind.Vaultable;

            // 其余家具、纸箱、绿植、灯、柜等：实心障碍
            return PropKind.Solid;
        }

        static string FindFbxPath(string baseName)
        {
            string[] candidates =
            {
                $"{Root}/parts/{baseName}.fbx",
                $"{Root}/terrain/{baseName}.fbx",
                $"{Root}/{baseName}.fbx"
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(candidates[i]) != null)
                    return candidates[i];
            }

            string[] guids = AssetDatabase.FindAssets(baseName + " t:Model", new[] { Root });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (path.StartsWith(PrefabsFolder) || path.StartsWith(UnityFbxReadyMaterialBinder.MaterialsFolder))
                    continue;
                if (Path.GetFileNameWithoutExtension(path) == baseName)
                    return path;
            }
            return null;
        }
    }

    [InitializeOnLoad]
    static class UnityFbxReadyObstacleBindOnce
    {
        static UnityFbxReadyObstacleBindOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                string sceneFlag = UnityFbxReadyObstacleBinder.SceneFlagFullPath;
                if (File.Exists(sceneFlag))
                {
                    File.Delete(sceneFlag);
                    UnityFbxReadyObstacleBinder.BindActiveScene(true);
                    return;
                }

                string flag = UnityFbxReadyObstacleBinder.FlagFullPath;
                if (!File.Exists(flag))
                    return;
                File.Delete(flag);
                UnityFbxReadyObstacleBinder.BindAll(true);
            };
        }
    }
}
