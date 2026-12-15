using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StealthDemo.EditorTools
{
    /// <summary>
    /// unity_fbx_ready 资源整理：
    /// - Materials/：同名材质（主贴图 = 模型旁同名 PNG）
    /// - Prefabs/：由 FBX 生成的预制体
    /// FBX/PNG 仍留在 parts/、terrain/
    /// </summary>
    public static class UnityFbxReadyMaterialBinder
    {
        public const string Root = "Assets/Art/unity_fbx_ready";
        public const string MaterialsFolder = Root + "/Materials";
        public const string PrefabsFolder = Root + "/Prefabs";
        const string FlagRelative = "Temp/bind-unity-fbx-ready-mats.txt";
        const string OrganizeFlagRelative = "Temp/organize-unity-fbx-ready.txt";

        static bool binding;

        [MenuItem("Tools/Stealth Prototype/Bind unity_fbx_ready Materials")]
        public static void BindFromMenu()
        {
            BindAll(true);
        }

        [MenuItem("Tools/Stealth Prototype/Organize unity_fbx_ready (Materials + Prefabs)")]
        public static void OrganizeFromMenu()
        {
            OrganizeAll(true);
        }

        public static void OrganizeAll(bool logEach)
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);
            BindAll(logEach);
            CreatePrefabs(logEach);
        }

        public static void BindAll(bool logEach)
        {
            if (binding)
                return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[unity_fbx_ready] 编辑器正在播放，跳过材质绑定。");
                return;
            }

            binding = true;
            try
            {
                EnsureFolder(MaterialsFolder);

                string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { Root });
                var fbxPaths = new List<string>();
                for (int i = 0; i < fbxGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(fbxGuids[i]);
                    if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                        continue;
                    // 不要把 Materials/Prefabs 里误扫进来
                    if (path.StartsWith(MaterialsFolder) || path.StartsWith(PrefabsFolder))
                        continue;
                    fbxPaths.Add(path);
                }

                // 把散落在模型旁的旧材质挪到 Materials/
                RelocateLooseMaterials(logEach);

                int ok = 0;
                var missing = new List<string>();
                var toReimport = new List<string>();

                AssetDatabase.StartAssetEditing();
                try
                {
                    for (int i = 0; i < fbxPaths.Count; i++)
                    {
                        string err = PreparePair(fbxPaths[i], out bool changed);
                        if (err != null)
                        {
                            missing.Add($"{fbxPaths[i]} → {err}");
                            continue;
                        }

                        ok++;
                        if (changed)
                            toReimport.Add(fbxPaths[i]);
                        if (logEach)
                            Debug.Log($"[unity_fbx_ready] 已配置材质 {fbxPaths[i]}");
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }

                AssetDatabase.SaveAssets();

                for (int i = 0; i < toReimport.Count; i++)
                    AssetDatabase.ImportAsset(toReimport[i], ImportAssetOptions.ForceUpdate);

                AssetDatabase.StartAssetEditing();
                try
                {
                    for (int i = 0; i < fbxPaths.Count; i++)
                    {
                        if (RemapFromEmbedded(fbxPaths[i]))
                            toReimport.Add(fbxPaths[i]);
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }

                var unique = new HashSet<string>(toReimport);
                foreach (string path in unique)
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log($"[unity_fbx_ready] 材质绑定完成：成功 {ok}/{fbxPaths.Count}，失败 {missing.Count} → {MaterialsFolder}");
                for (int i = 0; i < missing.Count; i++)
                    Debug.LogWarning("[unity_fbx_ready] " + missing[i]);
            }
            finally
            {
                binding = false;
            }
        }

        public static void CreatePrefabs(bool logEach)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[unity_fbx_ready] 编辑器正在播放，跳过 Prefab 生成。");
                return;
            }

            EnsureFolder(PrefabsFolder);

            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { Root });
            int ok = 0;
            int fail = 0;

            for (int i = 0; i < fbxGuids.Length; i++)
            {
                string fbxPath = AssetDatabase.GUIDToAssetPath(fbxGuids[i]);
                if (!fbxPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (fbxPath.StartsWith(MaterialsFolder) || fbxPath.StartsWith(PrefabsFolder))
                    continue;

                string baseName = Path.GetFileNameWithoutExtension(fbxPath);
                string prefabPath = $"{PrefabsFolder}/{baseName}.prefab";

                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (source == null)
                {
                    fail++;
                    Debug.LogWarning($"[unity_fbx_ready] 无法加载模型 {fbxPath}");
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
                if (instance == null)
                    instance = Object.Instantiate(source);
                instance.name = baseName;

                // 确保渲染器用 Materials/ 下的同名材质
                Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{baseName}.mat");
                if (mat != null)
                {
                    Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        Material[] shared = renderers[r].sharedMaterials;
                        for (int m = 0; m < shared.Length; m++)
                            shared[m] = mat;
                        renderers[r].sharedMaterials = shared;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Object.DestroyImmediate(instance);
                ok++;
                if (logEach)
                    Debug.Log($"[unity_fbx_ready] Prefab → {prefabPath}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[unity_fbx_ready] Prefab 生成完成：成功 {ok}，失败 {fail} → {PrefabsFolder}");
        }

        static void RelocateLooseMaterials(bool logEach)
        {
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { Root });
            for (int i = 0; i < matGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(matGuids[i]);
                if (!path.EndsWith(".mat", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (path.StartsWith(MaterialsFolder + "/"))
                    continue;

                string fileName = Path.GetFileName(path);
                string dest = $"{MaterialsFolder}/{fileName}";
                if (path == dest)
                    continue;

                string err = AssetDatabase.MoveAsset(path, dest);
                if (!string.IsNullOrEmpty(err))
                {
                    // 目标已存在则删源，保留 Materials 里那份
                    if (AssetDatabase.LoadAssetAtPath<Material>(dest) != null)
                    {
                        AssetDatabase.DeleteAsset(path);
                        if (logEach)
                            Debug.Log($"[unity_fbx_ready] 删除重复材质 {path}");
                    }
                    else
                    {
                        Debug.LogWarning($"[unity_fbx_ready] 移动材质失败 {path} → {dest}: {err}");
                    }
                }
                else if (logEach)
                {
                    Debug.Log($"[unity_fbx_ready] 材质归位 {dest}");
                }
            }
        }

        static string PreparePair(string fbxPath, out bool changed)
        {
            changed = false;
            string dir = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
            string baseName = Path.GetFileNameWithoutExtension(fbxPath);
            string pngPath = $"{dir}/{baseName}.png";
            string matPath = $"{MaterialsFolder}/{baseName}.mat";

            // 兼容旧位置
            string legacyMat = $"{dir}/{baseName}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null &&
                AssetDatabase.LoadAssetAtPath<Material>(legacyMat) != null)
            {
                string moveErr = AssetDatabase.MoveAsset(legacyMat, matPath);
                if (!string.IsNullOrEmpty(moveErr) && AssetDatabase.LoadAssetAtPath<Material>(matPath) == null)
                    return $"材质归位失败: {moveErr}";
                changed = true;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            if (albedo == null)
                return $"缺少同名贴图 {pngPath}";

            if (ConfigureTexture(pngPath))
                changed = true;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null)
                    shader = Shader.Find("Legacy Shaders/Diffuse");
                if (shader == null)
                    return "找不到 Standard/Diffuse 着色器";

                mat = new Material(shader) { name = baseName };
                AssetDatabase.CreateAsset(mat, matPath);
                changed = true;
            }

            bool matDirty = false;
            Shader standard = Shader.Find("Standard");
            if (standard != null && mat.shader != standard)
            {
                mat.shader = standard;
                matDirty = true;
            }
            if (mat.color != Color.white)
            {
                mat.color = Color.white;
                matDirty = true;
            }
            if (mat.mainTexture != albedo)
            {
                mat.mainTexture = albedo;
                matDirty = true;
            }
            if (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != albedo)
            {
                mat.SetTexture("_MainTex", albedo);
                matDirty = true;
            }
            if (mat.HasProperty("_Metallic") && !Mathf.Approximately(mat.GetFloat("_Metallic"), 0f))
            {
                mat.SetFloat("_Metallic", 0f);
                matDirty = true;
            }
            if (mat.HasProperty("_Glossiness") && !Mathf.Approximately(mat.GetFloat("_Glossiness"), 0.2f))
            {
                mat.SetFloat("_Glossiness", 0.2f);
                matDirty = true;
            }
            if (matDirty)
            {
                EditorUtility.SetDirty(mat);
                changed = true;
            }

            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
                return "不是 ModelImporter";

            bool importerDirty = false;
            if (importer.importAnimation)
            {
                importer.importAnimation = false;
                importerDirty = true;
            }
            if (importer.animationType != ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.None;
                importerDirty = true;
            }
            if (importer.importBlendShapes)
            {
                importer.importBlendShapes = false;
                importerDirty = true;
            }
            if (importer.importCameras)
            {
                importer.importCameras = false;
                importerDirty = true;
            }
            if (importer.importLights)
            {
                importer.importLights = false;
                importerDirty = true;
            }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importerDirty = true;
            }

            string[] candidateNames =
            {
                baseName + "_Unity",
                baseName,
                "Material",
                "No Name",
                "Lit",
                "Standard",
                "baked"
            };

            var map = importer.GetExternalObjectMap();
            for (int i = 0; i < candidateNames.Length; i++)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), candidateNames[i]);
                Object current;
                if (!map.TryGetValue(id, out current) || current != mat)
                {
                    importer.AddRemap(id, mat);
                    importerDirty = true;
                }
            }

            if (importerDirty)
            {
                EditorUtility.SetDirty(importer);
                changed = true;
            }

            return null;
        }

        static bool RemapFromEmbedded(string fbxPath)
        {
            string baseName = Path.GetFileNameWithoutExtension(fbxPath);
            string matPath = $"{MaterialsFolder}/{baseName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mat == null || importer == null)
                return false;

            bool dirty = false;
            var map = importer.GetExternalObjectMap();
            Object[] subs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < subs.Length; i++)
            {
                Material embedded = subs[i] as Material;
                if (embedded == null)
                    continue;

                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                Object current;
                if (!map.TryGetValue(id, out current) || current != mat)
                {
                    importer.AddRemap(id, mat);
                    dirty = true;
                }
            }

            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (root != null)
            {
                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Material[] mats = renderers[i].sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null)
                            continue;
                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), mats[m].name);
                        Object current;
                        if (!map.TryGetValue(id, out current) || current != mat)
                        {
                            importer.AddRemap(id, mat);
                            dirty = true;
                        }
                    }
                }
            }

            if (dirty)
                EditorUtility.SetDirty(importer);
            return dirty;
        }

        static bool ConfigureTexture(string pngPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (ti == null)
                return false;

            bool dirty = false;
            if (ti.textureType != TextureImporterType.Default)
            {
                ti.textureType = TextureImporterType.Default;
                dirty = true;
            }
            if (!ti.sRGBTexture)
            {
                ti.sRGBTexture = true;
                dirty = true;
            }
            if (ti.alphaIsTransparency)
            {
                ti.alphaIsTransparency = false;
                dirty = true;
            }
            if (ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                dirty = true;
            }
            if (ti.filterMode != FilterMode.Bilinear)
            {
                ti.filterMode = FilterMode.Bilinear;
                dirty = true;
            }
            if (ti.maxTextureSize < 2048)
            {
                ti.maxTextureSize = 2048;
                dirty = true;
            }

            if (dirty)
                EditorUtility.SetDirty(ti);
            return dirty;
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

        public static string OrganizeFlagFullPath =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, OrganizeFlagRelative);
    }

    public class UnityFbxReadyImportPostprocessor : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(UnityFbxReadyMaterialBinder.Root + "/"))
                return;
            if (path.StartsWith(UnityFbxReadyMaterialBinder.MaterialsFolder))
                return;
            if (path.StartsWith(UnityFbxReadyMaterialBinder.PrefabsFolder))
                return;
            if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                return;

            ModelImporter mi = assetImporter as ModelImporter;
            if (mi == null)
                return;

            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
        }

        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(UnityFbxReadyMaterialBinder.Root + "/"))
                return;
            if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                return;

            TextureImporter ti = assetImporter as TextureImporter;
            if (ti == null)
                return;

            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            if (ti.maxTextureSize < 2048)
                ti.maxTextureSize = 2048;
        }
    }

    [InitializeOnLoad]
    static class UnityFbxReadyMaterialBindOnce
    {
        static UnityFbxReadyMaterialBindOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                string sceneObstacleFlag = UnityFbxReadyObstacleBinder.SceneFlagFullPath;
                if (File.Exists(sceneObstacleFlag))
                {
                    File.Delete(sceneObstacleFlag);
                    UnityFbxReadyObstacleBinder.BindActiveScene(true);
                    return;
                }

                string obstacleFlag = UnityFbxReadyObstacleBinder.FlagFullPath;
                if (File.Exists(obstacleFlag))
                {
                    File.Delete(obstacleFlag);
                    UnityFbxReadyObstacleBinder.BindAll(true);
                    return;
                }

                string organizeFlag = UnityFbxReadyMaterialBinder.OrganizeFlagFullPath;
                if (File.Exists(organizeFlag))
                {
                    File.Delete(organizeFlag);
                    UnityFbxReadyMaterialBinder.OrganizeAll(true);
                    return;
                }

                string flag = UnityFbxReadyMaterialBinder.FlagFullPath;
                if (!File.Exists(flag))
                    return;
                File.Delete(flag);
                UnityFbxReadyMaterialBinder.BindAll(true);
            };
        }
    }
}
